using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSimulationFaultTests
    {
        static ShipSimulation MakeFaultSim()
        {
            var reactor = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            var life = new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f));
            var bay = new CryoBay(50, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f);
            var fault = new SpreadingFault(spreadInterval: 2f, purgeDuration: 3f);
            return new ShipSimulation(reactor, life, bay, faultDriver: null,
                oxygenConsumptionPerSecond: 0.1f, startingOxygen: 1f,
                map: ShipMap.Default(), fault: fault, systemFaultDecayPerSecond: 0.3f);
        }

        static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }

        [Test]
        public void FaultedReactorZone_DropsPower_CascadesToOxygen()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.Reactor);
            Advance(sim, 20f);
            Assert.Less(sim.Reactor.Condition, 0.5f);
            Assert.Less(sim.Oxygen, 0.3f);
        }

        [Test]
        public void FaultedCryoZone_LosesSouls_WhileOxygenStillNominal()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.CryoBay);
            Advance(sim, 2.5f);                       // before spread reaches a system zone
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);  // O2 still fine
            Assert.Less(sim.CryoBay.SoulsRemaining, 50); // but souls dying from the room hazard
        }

        [Test]
        public void PurgingFaultedZone_HaltsItsDamage()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.LifeSupport);
            Advance(sim, 1f);
            for (int i = 0; i < 40; i++) { sim.PurgeTick(ZoneId.LifeSupport, 0.1f); sim.Tick(0.1f); }
            Assert.IsFalse(sim.IsZoneFaulted(ZoneId.LifeSupport));
            float after = sim.LifeSupport.Condition;
            Advance(sim, 3f);
            Assert.AreEqual(after, sim.LifeSupport.Condition, 0.0001f); // no further fault decay
        }
    }
}
