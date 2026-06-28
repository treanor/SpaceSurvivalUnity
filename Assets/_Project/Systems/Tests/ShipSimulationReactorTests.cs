using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationReactorTests
    {
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f), 1f);
        static ThermalModel Thermal() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);
        static CryoBay Bay() => new CryoBay(50, 0.3f, 2f);

        static ShipSimulation Sim(ReactorModel rm, ThermalModel th = null) =>
            new ShipSimulation(Reactor(), Life(), Bay(), null, 0f, 1f,
                cooling: null, thermal: th, reactorModel: rm);

        [Test]
        public void Higher_setpoint_makes_more_power_and_more_heat()
        {
            var hi = Sim(new ReactorModel(0.1f, 0.95f, 10f), Thermal());
            var lo = Sim(new ReactorModel(0.1f, 0.95f, 10f), Thermal());
            hi.OutputSetpoint = 1.0f;
            lo.OutputSetpoint = 0.3f;
            hi.Tick(0.1f); lo.Tick(0.1f);
            Assert.Greater(hi.Power, lo.Power);             // 100 vs 30
            Assert.Greater(hi.ReactorTemp, lo.ReactorTemp); // more output -> more heat
        }

        [Test]
        public void Sustained_overheat_melts_down_and_trips_reactor()
        {
            // no cooling -> reactor pins hot; small meltdownSeconds
            var sim = Sim(new ReactorModel(0.1f, 0.95f, 0.5f), Thermal());
            sim.OutputSetpoint = 1.0f;
            for (int i = 0; i < 200; i++) sim.Tick(0.1f);
            Assert.IsTrue(sim.HasReactorMeltedDown);
            Assert.AreEqual(0f, sim.Power, 1e-3); // reactor tripped -> no power
        }

        [Test]
        public void Without_reactor_model_power_is_full_and_no_meltdown()
        {
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f); // no reactorModel
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasReactorModel);
            Assert.IsFalse(sim.HasReactorMeltedDown);
            Assert.AreEqual(100f, sim.Power, 1e-3);
        }

        [Test]
        public void Melted_down_reactor_cannot_be_repaired_back()
        {
            var sim = Sim(new ReactorModel(0.1f, 0.95f, 0.5f), Thermal());
            sim.OutputSetpoint = 1.0f;
            for (int i = 0; i < 200; i++) sim.Tick(0.1f); // overheat -> meltdown
            Assert.IsTrue(sim.HasReactorMeltedDown);
            sim.Reactor.Repair(100f);   // player holds Repair on the dead reactor
            sim.Tick(0.1f);
            Assert.AreEqual(0f, sim.Power, 1e-3);       // still no power
            Assert.IsFalse(sim.Reactor.IsOnline);       // stays offline
        }
    }
}
