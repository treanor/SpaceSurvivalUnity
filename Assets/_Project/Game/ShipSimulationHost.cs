using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Owns the engine-free ShipSimulation, ticks it, and publishes snapshot
    /// values into Soap variables for the HUD and (later) diegetic UI.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Definitions")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Tuning")]
        [SerializeField, Min(0f)] float oxygenConsumptionPerSecond = 0.1f;
        [SerializeField] ShipSystemId scriptedFaultTarget = ShipSystemId.LifeSupport;
        [SerializeField, Min(0f)] float scriptedFaultTime = 20f;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] FloatVariable oxygen;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }

        void Awake()
        {
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig());
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig());
            var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost);
            var driver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay, driver, oxygenConsumptionPerSecond);
        }

        void Update()
        {
            Simulation.Tick(Time.deltaTime);
            if (power) power.Value = Simulation.Power;
            if (oxygen) oxygen.Value = Simulation.Oxygen;
            if (soulsRemaining) soulsRemaining.Value = Simulation.CryoBay.SoulsRemaining;
        }

        public ShipSystem SystemFor(ShipSystemId id) => Simulation.SystemFor(id);
    }
}
