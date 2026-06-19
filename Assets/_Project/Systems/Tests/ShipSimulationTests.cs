using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSimulationTests
    {
        static ShipSimulation MakeSim(IFaultDriver driver)
        {
            var reactor = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            var life = new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f));
            var bay = new CryoBay(50, 0.3f, 2f);
            return new ShipSimulation(reactor, life, bay, driver, oxygenConsumptionPerSecond: 0.1f, startingOxygen: 1f);
        }

        static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }

        [Test]
        public void NominalShip_HoldsOxygenAndSouls()
        {
            var sim = MakeSim(null);
            Advance(sim, 60f);
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
        }

        [Test]
        public void LifeSupportTrips_OxygenDrains_SoulsBeginToDie()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.LifeSupport, 0f));
            Advance(sim, 30f);
            Assert.Less(sim.Oxygen, 0.3f);
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);
        }

        [Test]
        public void ReactorTrips_CascadesThroughLifeSupport_DrainsOxygen()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.Reactor, 0f));
            Advance(sim, 30f);
            Assert.Less(sim.Oxygen, 0.3f);
        }

        [Test]
        public void RepairingLifeSupportInTime_PreventsSoulLoss()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.LifeSupport, 0f));
            Advance(sim, 3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
            for (int i = 0; i < 20; i++) { sim.LifeSupport.Repair(0.1f); sim.Tick(0.1f); }
            Advance(sim, 20f);
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
        }
    }
}
