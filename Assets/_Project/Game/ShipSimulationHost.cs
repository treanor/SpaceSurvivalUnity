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

        [Header("Slice 3 director hooks (defaults preserve slice 1/2 behaviour)")]
        [SerializeField, Range(0f, 1f)] float reactorStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float lifeSupportStartCondition = 1f;
        [SerializeField] bool externalSeed; // when true, the director seeds the fault, not the timer

        [Header("Slice 1 scripted fault (used only if no spreading fault)")]
        [SerializeField] ShipSystemId scriptedFaultTarget = ShipSystemId.LifeSupport;
        [SerializeField, Min(0f)] float scriptedFaultTime = 20f;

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
        public bool SpreadingMode => spreadingFault != null;

        bool _seeded;

        void Awake()
        {
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig(), reactorStartCondition);
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig(), lifeSupportStartCondition);

            if (spreadingFault != null)
            {
                var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold,
                    cryoBay.secondsPerSoulLost, spreadingFault.cryoZoneSoulHazardSecondsPerSoul);
                var fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);
                Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                    faultDriver: null, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                    startingOxygen: 1f, map: ShipMap.Default(), fault: fault,
                    systemFaultDecayPerSecond: spreadingFault.systemFaultDecayPerSecond);
                Exposure = new PlayerExposure(
                    exposureDef ? exposureDef.riseRate : 0.4f,
                    exposureDef ? exposureDef.ventRate : 0.6f);
            }
            else
            {
                var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost);
                var driver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
                Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay, driver, oxygenConsumptionPerSecond);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (spreadingFault != null && !externalSeed && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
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
