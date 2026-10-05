using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationAtmosphereTests
    {
        [Test]
        public void Cryo_dies_from_high_co2_at_healthy_o2()
        {
            // scrub 0 + CO2 production -> CO2 climbs; generation high -> O2 stays high.
            var atmo = new AtmosphereModel(new[] { ZoneId.CryoBay, ZoneId.Corridor },
                1f, 0f, 0f, 0.2f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            var sim = new SimBuilder { Atmosphere = atmo }.Build();
            SimBuilder.Advance(sim, 30f);
            Assert.Greater(sim.Atmosphere.O2(ZoneId.CryoBay), 0.5f);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }

        [Test]
        public void Scene_lifesupport_output_sustains_breathable_atmosphere_at_full_power()
        {
            // Regression for the "oxygen keeps falling" tuning bug: the real LifeSupport asset outputs
            // 0.2 split across 4 zones; Atmosphere.asset gen/scrub (1.0) must hold a fully-powered,
            // all-maintained ship breathable. SimBuilder defaults ARE those asset values.
            var sim = new SimBuilder().Build();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay), "cryo zone must stay breathable at full power");
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
        }
    }
}
