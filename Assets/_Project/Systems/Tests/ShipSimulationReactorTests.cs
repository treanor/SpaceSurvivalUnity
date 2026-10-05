using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationReactorTests
    {
        [Test]
        public void Higher_setpoint_makes_more_power_and_more_heat()
        {
            // cooling offline so heat differences aren't absorbed
            var hi = new SimBuilder { CoolingCondition = 0f }.Build();
            var lo = new SimBuilder { CoolingCondition = 0f }.Build();
            hi.ReactorControl.OutputSetpoint = 1.0f;
            lo.ReactorControl.OutputSetpoint = 0.3f;
            hi.Tick(0.1f); lo.Tick(0.1f);
            Assert.AreEqual(100f, hi.Power, 1e-3);
            Assert.AreEqual(30f, lo.Power, 1e-3);
            Assert.Greater(hi.Thermal.ReactorTemp, lo.Thermal.ReactorTemp);
        }

        [Test]
        public void Sustained_overheat_melts_down_and_kills_power()
        {
            var sim = new SimBuilder { CoolingCondition = 0f, ReactorControl = new ReactorModel(0.1f, 0.95f, 0.5f) }.Build();
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
            Assert.AreEqual(0f, sim.Power, 1e-3);
        }

        [Test]
        public void Melted_down_reactor_cannot_be_repaired_or_restored()
        {
            var sim = new SimBuilder { CoolingCondition = 0f, ReactorControl = new ReactorModel(0.1f, 0.95f, 0.5f) }.Build();
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
            var reactor = sim.Systems[ShipSystemId.Reactor];
            reactor.Repair(100f);
            reactor.Restore();
            sim.Tick(0.1f);
            Assert.AreEqual(0f, sim.Power, 1e-3);
            Assert.IsFalse(reactor.IsOnline);
        }
    }
}
