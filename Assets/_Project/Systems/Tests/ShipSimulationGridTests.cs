using NUnit.Framework;

namespace Ship.Systems.Tests
{
    /// Locks the TestLevel power-gating tuning with the real asset values
    /// (Reactor/LifeSupport/Cooling/Thermal/ReactorModelTuning/Atmosphere/CryoBayA .asset).
    public sealed class ShipSimulationGridTests
    {
        const float FabricatorThreshold = 0.75f;

        static SimBuilder TestLevel() => new SimBuilder
        {
            ReactorMaxOutput = 100f, ReactorCondition = 0.5f,
            LifeSupportMaxOutput = 0.2f, LifeSupportDemand = 60f, LifeSupportCondition = 0.5f,
            CoolingMaxOutput = 100f, CoolingDemand = 40f, CoolingCondition = 1f,
            Thermal = new ThermalModel(0.003f, 0.006f, 0.05f, 0.7f, 0.2f, 0.7f),
            ReactorControl = new ReactorModel(0.1f, 0.95f, 10f),
        };

        [Test]
        public void Fabricator_is_unpowered_before_the_reactor_is_restored()
        {
            var sim = TestLevel().Build();
            var fab = sim.Grid.AddConsumer("Fabricator", 0f);
            SimBuilder.Advance(sim, 5f);
            Assert.AreEqual(0.5f, sim.Grid.Satisfaction, 1e-3);
            Assert.IsFalse(fab.IsPowered(FabricatorThreshold));
        }

        [Test]
        public void Fabricator_is_powered_after_restore_and_reactor_stays_safe()
        {
            var sim = TestLevel().Build();
            var fab = sim.Grid.AddConsumer("Fabricator", 0f);
            SimBuilder.Advance(sim, 5f);
            sim.Systems[ShipSystemId.Reactor].Restore(); // the power-cell install
            SimBuilder.Advance(sim, 120f);
            Assert.IsTrue(fab.IsPowered(FabricatorThreshold));
            Assert.Less(sim.Thermal.ReactorTemp, 0.7f, "reactor must not creep toward throttle/meltdown");
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Extra_steady_demand_melts_the_reactor_without_dissipation()
        {
            // Documents WHY fabricator powerDemand is 0 until ThermalModel gets passive dissipation.
            var sim = TestLevel().Build();
            sim.Grid.AddConsumer("Fabricator", 10f);
            sim.Systems[ShipSystemId.Reactor].Restore();
            SimBuilder.Advance(sim, 120f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
        }
    }
}
