using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationAtmosphereTests
    {
        static readonly ZoneId[] Zones = { ZoneId.CryoBay, ZoneId.Corridor };
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static CryoBay Bay() => new CryoBay(50, 0.3f, 2f);

        // scrub 0 + co2 production -> CO2 climbs; gen large -> O2 stays high. Cryo dies from CO2.
        static AtmosphereModel ToxicCo2() =>
            new AtmosphereModel(Zones, 1f, 0f, 0f, 0.2f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);

        [Test]
        public void Cryo_dies_from_high_co2_at_healthy_o2()
        {
            var atmo = ToxicCo2();
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f,
                cooling: null, thermal: null, reactorModel: null, atmosphere: atmo);
            for (int i = 0; i < 300; i++) sim.Tick(0.1f);
            Assert.Greater(sim.ZoneO2(ZoneId.CryoBay), 0.5f);      // O2 fine
            Assert.IsFalse(sim.ZoneBreathable(ZoneId.CryoBay));    // CO2 toxic
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);           // souls lost via the breathability path
        }

        [Test]
        public void HasAtmosphere_and_legacy_oxygen_mirrors_cryo_zone()
        {
            var atmo = new AtmosphereModel(Zones, 0.02f, 0.02f, 0.05f, 0.05f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f,
                cooling: null, thermal: null, reactorModel: null, atmosphere: atmo);
            sim.Tick(0.1f);
            Assert.IsTrue(sim.HasAtmosphere);
            Assert.AreEqual(sim.ZoneO2(ZoneId.CryoBay), sim.Oxygen, 1e-5); // Oxygen mirrors cryo zone O2
        }

        [Test]
        public void Without_atmosphere_oxygen_path_is_unchanged()
        {
            // life support produces O2 at the rate UngatedOutput * satisfaction - consumption (old path)
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0.1f);
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasAtmosphere);
            Assert.AreEqual(1f, sim.Oxygen, 1e-4); // started 1, production >> consumption -> clamped at 1
        }
    }
}
