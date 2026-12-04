using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Builds the engine-free ShipSimulation from definition assets, ticks it, and publishes a few
    /// readouts to Soap. Every definition is required; if one is missing it logs which and disables
    /// itself rather than running a half-built ship. Callers use Simulation's parts directly.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] ShipSystemDefinition coolingDef;
        [SerializeField, Range(0f, 1f)] float reactorStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float lifeSupportStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float coolingStartCondition = 1f;
        [SerializeField] bool enableEntropy = true; // system decay over time

        [Header("Models")]
        [SerializeField] ReactorDefinition reactorDef;
        [SerializeField] ThermalDefinition thermalDef;
        [SerializeField] AtmosphereDefinition atmosphereDef;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Atmosphere at start / routing")]
        [Tooltip("Zones with no air at the start (decompressed).")]
        [SerializeField] ZoneId[] ventedAtStart = new ZoneId[0];
        [Tooltip("If set, the ship routes air by priority: it maintains as many of these zones, in order, as life " +
                 "support can keep gaining air. Empty = every zone is maintained unless switched off by hand.")]
        [SerializeField] ZoneId[] airPriority = new ZoneId[0];
        [Tooltip("O2 per second a zone must still gain for the ship to take it on.")]
        [SerializeField, Min(0f)] float airMinNetGain = 0.01f;

        [Header("Spreading fault")]
        [SerializeField] SpreadingFaultDefinition spreadingFault;
        [SerializeField] PlayerExposureDefinition exposureDef;
        [Tooltip("Seed the fault automatically at the definition's seedZone after seedDelay. Off = only seeded by code/bench.")]
        [SerializeField] bool autoSeedFault;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }
        public PlayerExposure Exposure { get; private set; }
        public ZoneId CurrentZone { get; set; } = ZoneId.Corridor;

        bool _seeded;

        void Awake()
        {
            if (!HasAllDefinitions()) { enabled = false; return; }

            var systems = new ShipSystems(new[]
            {
                new ShipSystem(ShipSystemId.Reactor, Config(reactor), reactorStartCondition),
                new ShipSystem(ShipSystemId.LifeSupport, Config(lifeSupport), lifeSupportStartCondition),
                new ShipSystem(ShipSystemId.Cooling, Config(coolingDef), coolingStartCondition),
            });

            var reactorControl = new ReactorModel(reactorDef.idleFloor, reactorDef.meltdownTemp, reactorDef.meltdownSeconds);
            var thermal = new ThermalModel(thermalDef.reactorHeatPerOutput, thermalDef.coolingPerCapacity,
                thermalDef.cryoHeatLoad, thermalDef.throttleStartTemp, thermalDef.throttleFloor,
                thermalDef.cryoOverheatThreshold);
            var atmosphere = new AtmosphereModel(atmosphereDef.managedZones,
                atmosphereDef.o2GenPerOutput, atmosphereDef.scrubPerOutput,
                atmosphereDef.o2ConsumptionPerZone, atmosphereDef.co2ProductionPerZone,
                atmosphereDef.o2Threshold, atmosphereDef.co2ToxicThreshold,
                atmosphereDef.reserveRefillRate, atmosphereDef.reserveFloodAmount,
                atmosphereDef.startingReserve);
            var cryo = new CryoBay(cryoBay.soulsTotal, cryoBay.secondsPerSoulLost,
                spreadingFault.cryoZoneSoulHazardSecondsPerSoul, thermalDef.cryoOverheatSecondsPerSoul);
            var fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);

            Simulation = new ShipSimulation(systems, reactorControl, thermal, atmosphere, cryo, ZoneId.CryoBay,
                ShipMap.Default(), fault, spreadingFault.systemFaultDecayPerSecond);
            Exposure = new PlayerExposure(exposureDef.riseRate, exposureDef.ventRate);

            foreach (var zone in ventedAtStart) atmosphere.Vent(zone);
            RouteAir();
        }

        void RouteAir()
        {
            if (airPriority.Length > 0)
                Simulation.Atmosphere.RouteByPriority(airPriority, Simulation.LifeSupportOutput, airMinNetGain);
        }

        bool HasAllDefinitions()
        {
            bool ok = true;
            void Need(Object o, string field)
            {
                if (o != null) return;
                Debug.LogError($"[ShipSimulationHost] '{field}' is not assigned on {name}; simulation disabled.", this);
                ok = false;
            }
            Need(reactor, nameof(reactor));
            Need(lifeSupport, nameof(lifeSupport));
            Need(coolingDef, nameof(coolingDef));
            Need(reactorDef, nameof(reactorDef));
            Need(thermalDef, nameof(thermalDef));
            Need(atmosphereDef, nameof(atmosphereDef));
            Need(cryoBay, nameof(cryoBay));
            Need(spreadingFault, nameof(spreadingFault));
            Need(exposureDef, nameof(exposureDef));
            return ok;
        }

        ShipSystemConfig Config(ShipSystemDefinition def)
        {
            var c = def.ToConfig();
            return enableEntropy ? c : new ShipSystemConfig(c.MaxOutput, c.PowerDemand, 0f, c.RepairPerSecond);
        }

        void Update()
        {
            if (Simulation == null) { enabled = false; return; } // re-enabled after a failed Awake: stay off
            float dt = Time.deltaTime;

            if (autoSeedFault && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
            {
                Simulation.Fault.Seed(spreadingFault.seedZone);
                _seeded = true;
            }

            RouteAir();
            Simulation.Tick(dt);
            Exposure.Tick(Simulation.Fault.IsFaulted(CurrentZone), dt);

            if (power) power.Value = Simulation.Power;
            if (soulsRemaining) soulsRemaining.Value = Simulation.Cryo.SoulsRemaining;
        }

        /// Purge the player's current zone, unless the player is overwhelmed by exposure.
        public void TryPurgeCurrentZone(float dt)
        {
            if (Simulation == null || Exposure.IsOverwhelmed) return;
            Simulation.Fault.PurgeTick(CurrentZone, dt);
        }
    }
}
