using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationThermalTests
    {
        // Reactor output 80 < (life demand 60 + cooling demand 40 = 100), so adding
        // cooling drops power-satisfaction and reduces O2 production below consumption.
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(80f, 0f, 0f, 0.5f), 1f);
        // Full-output reactor for tests that check Power == reactor MaxOutput exactly.
        static ShipSystem Reactor100() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f), 1f);
        static ShipSystem Cooling(float cond) => new ShipSystem(ShipSystemId.Cooling, new ShipSystemConfig(100f, 40f, 0f, 0.5f), cond);
        static ThermalModel Thermal() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);

        [Test]
        public void Cooling_draws_from_shared_power_budget_reducing_oxygen_vs_baseline()
        {
            // Reactor 80W, life demands 60W (satisfaction 1.0), life+cooling demands 100W (satisfaction 0.8).
            // With consumption 0.18/s and production 0.16/s (cool) vs 0.2/s (base), coolSim oxygen falls.
            const float consumption = 0.18f;
            var baseSim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, consumption);
            var coolSim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, consumption,
                cooling: Cooling(1f), thermal: Thermal());
            for (int i = 0; i < 10; i++) { baseSim.Tick(0.1f); coolSim.Tick(0.1f); }
            Assert.Greater(baseSim.Oxygen, coolSim.Oxygen, "shared budget should starve O2 when cooling also draws");
        }

        [Test]
        public void Overheated_reactor_throttles_power()
        {
            // cooling failed (condition 0) -> no cooling -> reactor overheats -> throttle cuts Power
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: Cooling(0f), thermal: Thermal());
            for (int i = 0; i < 200; i++) sim.Tick(0.1f); // reactor runs hot with no cooling
            Assert.Greater(sim.ReactorTemp, 0.7f);
            Assert.Less(sim.Power, 80f, "throttle should cut power below the reactor's full 80W output");
        }

        [Test]
        public void Starving_cryo_cooling_share_overheats_cryo_and_loses_souls()
        {
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: Cooling(1f), thermal: Thermal());
            sim.ReactorShare = 1f; // all cooling to reactor, none to cryo
            for (int i = 0; i < 200; i++) sim.Tick(0.1f);
            Assert.IsTrue(sim.CryoOverheating);
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);
        }

        [Test]
        public void SystemFor_returns_cooling_when_configured()
        {
            var cool = Cooling(1f);
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: cool, thermal: Thermal());
            Assert.AreSame(cool, sim.SystemFor(ShipSystemId.Cooling));
            Assert.IsTrue(sim.HasThermal);
        }

        [Test]
        public void Without_cooling_oxygen_path_is_unchanged()
        {
            // no cooling/thermal: HasThermal false, temps 0, power = full reactor output (100W)
            var sim = new ShipSimulation(Reactor100(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f);
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasThermal);
            Assert.AreEqual(0f, sim.ReactorTemp, 1e-4);
            Assert.AreEqual(100f, sim.Power, 1e-3);
        }
    }
}
