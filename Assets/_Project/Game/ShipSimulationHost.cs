using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Owns the engine-free ShipSimulation + PlayerExposure, ticks them, and
    /// publishes snapshots into Soap variables. If a SpreadingFaultDefinition is
    /// assigned it runs the slice-2 spreading fault; otherwise it falls back to
    /// the slice-1 scripted fault, so Slice1.unity keeps working unchanged.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Definitions")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Tuning")]
        [SerializeField, Min(0f)] float oxygenConsumptionPerSecond = 0.1f;

        [Header("Mechanics toggles (off = parked for later; default on)")]
        [SerializeField] bool enableEntropy = true; // system decay over time
        [SerializeField] bool enableFault = true;   // the spreading/scripted fault + exposure

        [Header("Thermal / Cooling (optional)")]
        [SerializeField] bool enableCooling;
        [SerializeField] ShipSystemDefinition coolingDef;
        [SerializeField] ThermalDefinition thermalDef;
        [SerializeField, Range(0f, 1f)] float coolingStartCondition = 1f;

        [Header("Slice 3 director hooks (defaults preserve slice 1/2 behaviour)")]
        [SerializeField, Range(0f, 1f)] float reactorStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float lifeSupportStartCondition = 1f;
        [SerializeField] bool externalSeed; // when true, the director seeds the fault, not the timer

        [Header("Slice 1 scripted fault (used only if no spreading fault)")]
        [SerializeField] ShipSystemId scriptedFaultTarget = ShipSystemId.LifeSupport;
        [SerializeField, Min(0f)] float scriptedFaultTime = 20f;

        [Header("Atmosphere / Life Support (optional)")]
        [SerializeField] bool enableAtmosphere;
        [SerializeField] AtmosphereDefinition atmosphereDef;

        [Header("Reactor model (optional)")]
        [SerializeField] bool enableReactorModel;
        [SerializeField] ReactorDefinition reactorDef;

        [Header("Slice 2 spreading fault (optional)")]
        [SerializeField] SpreadingFaultDefinition spreadingFault;
        [SerializeField] PlayerExposureDefinition exposureDef;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] FloatVariable oxygen;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }
        public PlayerExposure Exposure { get; private set; }
        public ZoneId CurrentZone { get; set; } = ZoneId.Corridor;
        public float ExposureValue => Exposure != null ? Exposure.Value : 0f;
        public bool IsOverwhelmed => Exposure != null && Exposure.IsOverwhelmed;
        public bool SpreadingMode => enableFault && spreadingFault != null;
        public float ReactorTemp => Simulation != null ? Simulation.ReactorTemp : 0f;
        public float CryoTemp => Simulation != null ? Simulation.CryoTemp : 0f;
        public bool CryoOverheating => Simulation != null && Simulation.CryoOverheating;
        public float CoolingCapacity => Simulation != null ? Simulation.CoolingCapacity : 0f;
        public float ReactorThrottle => Simulation != null ? Simulation.ReactorThrottle : 1f;
        public bool HasThermal => Simulation != null && Simulation.HasThermal;
        public float ReactorShare
        {
            get => Simulation != null ? Simulation.ReactorShare : 0.5f;
            set { if (Simulation != null) Simulation.ReactorShare = value; }
        }

        public bool HasAtmosphere => Simulation != null && Simulation.HasAtmosphere;
        public float ZoneO2(ZoneId z) => Simulation != null ? Simulation.ZoneO2(z) : 0f;
        public float ZoneCO2(ZoneId z) => Simulation != null ? Simulation.ZoneCO2(z) : 0f;
        public bool ZoneBreathable(ZoneId z) => Simulation == null || Simulation.ZoneBreathable(z);
        public bool ZoneMaintained(ZoneId z) => Simulation != null && Simulation.ZoneMaintained(z);
        public void SetZoneMaintained(ZoneId z, bool on) { if (Simulation != null) Simulation.SetZoneMaintained(z, on); }
        public float O2Reserve => Simulation != null ? Simulation.O2Reserve : 0f;
        public void FloodZone(ZoneId z) { if (Simulation != null) Simulation.FloodZone(z); }

        public bool HasReactorModel => Simulation != null && Simulation.HasReactorModel;
        public float MeltdownProgress => Simulation != null ? Simulation.MeltdownProgress : 0f;
        public bool HasReactorMeltedDown => Simulation != null && Simulation.HasReactorMeltedDown;
        public float OutputSetpoint
        {
            get => Simulation != null ? Simulation.OutputSetpoint : 1f;
            set { if (Simulation != null) Simulation.OutputSetpoint = value; }
        }

        bool _seeded;

        void Awake()
        {
            var reactorConfig = reactor.ToConfig();
            var lifeSupportConfig = lifeSupport.ToConfig();
            if (!enableEntropy)
            {
                reactorConfig = WithoutDecay(reactorConfig);
                lifeSupportConfig = WithoutDecay(lifeSupportConfig);
            }
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactorConfig, reactorStartCondition);
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupportConfig, lifeSupportStartCondition);

            ShipSystem coolingSystem = null;
            ThermalModel thermal = null;
            float overheatSecondsPerSoul = 1f;
            if (enableCooling && coolingDef != null && thermalDef != null)
            {
                var coolingConfig = coolingDef.ToConfig();
                if (!enableEntropy) coolingConfig = WithoutDecay(coolingConfig);
                coolingSystem = new ShipSystem(ShipSystemId.Cooling, coolingConfig, coolingStartCondition);
                thermal = new ThermalModel(thermalDef.reactorHeatPerOutput, thermalDef.coolingPerCapacity,
                    thermalDef.cryoHeatLoad, thermalDef.throttleStartTemp, thermalDef.throttleFloor,
                    thermalDef.cryoOverheatThreshold);
                overheatSecondsPerSoul = thermalDef.cryoOverheatSecondsPerSoul;
            }

            ReactorModel reactorModel = null;
            if (enableReactorModel && reactorDef != null)
                reactorModel = new ReactorModel(reactorDef.idleFloor, reactorDef.meltdownTemp, reactorDef.meltdownSeconds);

            AtmosphereModel atmosphere = null;
            if (enableAtmosphere && atmosphereDef != null)
                atmosphere = new AtmosphereModel(atmosphereDef.managedZones,
                    atmosphereDef.o2GenPerOutput, atmosphereDef.scrubPerOutput,
                    atmosphereDef.o2ConsumptionPerZone, atmosphereDef.co2ProductionPerZone,
                    atmosphereDef.o2Threshold, atmosphereDef.co2ToxicThreshold,
                    atmosphereDef.reserveRefillRate, atmosphereDef.reserveFloodAmount,
                    atmosphereDef.startingReserve);

            IFaultDriver faultDriver = null;
            ShipMap map = null;
            SpreadingFault fault = null;
            float systemFaultDecay = 0f;
            float zoneHazardSecs = 1f;
            if (enableFault && spreadingFault != null)
            {
                fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);
                map = ShipMap.Default();
                systemFaultDecay = spreadingFault.systemFaultDecayPerSecond;
                zoneHazardSecs = spreadingFault.cryoZoneSoulHazardSecondsPerSoul;
                Exposure = new PlayerExposure(
                    exposureDef ? exposureDef.riseRate : 0.4f,
                    exposureDef ? exposureDef.ventRate : 0.6f);
            }
            else if (enableFault)
            {
                faultDriver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
            }

            var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost,
                zoneHazardSecs, overheatSecondsPerSoul);
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                faultDriver: faultDriver, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                startingOxygen: 1f, map: map, fault: fault, systemFaultDecayPerSecond: systemFaultDecay,
                cooling: coolingSystem, thermal: thermal, reactorModel: reactorModel, atmosphere: atmosphere);
        }

        static ShipSystemConfig WithoutDecay(ShipSystemConfig c) =>
            new ShipSystemConfig(c.MaxOutput, c.PowerDemand, 0f, c.RepairPerSecond);

        void Update()
        {
            float dt = Time.deltaTime;

            if (SpreadingMode && !externalSeed && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
            {
                Simulation.SeedFault(spreadingFault.seedZone);
                _seeded = true;
            }

            Simulation.Tick(dt);

            if (Exposure != null)
                Exposure.Tick(Simulation.IsZoneFaulted(CurrentZone), dt);

            if (power) power.Value = Simulation.Power;
            if (oxygen) oxygen.Value = Simulation.Oxygen;
            if (soulsRemaining) soulsRemaining.Value = Simulation.CryoBay.SoulsRemaining;
        }

        public ShipSystem SystemFor(ShipSystemId id) => Simulation.SystemFor(id);

        /// Purge the player's current zone if it's faulted and the player isn't overwhelmed.
        public void TryPurgeCurrentZone(float dt)
        {
            if (Exposure != null && Exposure.IsOverwhelmed) return;
            if (Simulation.IsZoneFaulted(CurrentZone))
                Simulation.PurgeTick(CurrentZone, dt);
        }
    }
}
