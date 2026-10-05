using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationThermalTests
    {
        [Test]
        public void Cooling_shares_the_reactor_budget_with_life_support()
        {
            // 80W supply vs 60 + 40 = 100W demand -> 0.8 satisfaction -> cooling runs at 80%.
            var sim = new SimBuilder { ReactorMaxOutput = 80f }.Build();
            sim.Tick(0.1f);
            Assert.AreEqual(0.8f, sim.Grid.Satisfaction, 1e-5);
            Assert.AreEqual(80f, sim.CoolingCapacity, 1e-3);
        }

        [Test]
        public void Overheated_reactor_throttles_power()
        {
            var sim = new SimBuilder { ReactorMaxOutput = 80f, CoolingCondition = 0f }.Build();
            SimBuilder.Advance(sim, 2f); // hot enough to throttle, well short of meltdown (10s)
            Assert.Greater(sim.Thermal.ReactorTemp, 0.7f);
            Assert.Less(sim.Power, 80f);
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Starving_cryo_of_cooling_overheats_it_and_loses_souls()
        {
            var sim = new SimBuilder().Build();
            sim.Thermal.ReactorShare = 1f; // all cooling to the reactor
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.Thermal.CryoOverheating);
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }
    }
}
