using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationFaultTests
    {
        [Test]
        public void Faulted_reactor_zone_degrades_reactor_and_power()
        {
            var sim = new SimBuilder().Build();
            sim.Fault.Seed(ZoneId.Reactor);
            SimBuilder.Advance(sim, 20f);
            Assert.Less(sim.Systems[ShipSystemId.Reactor].Condition, 0.5f);
            Assert.Less(sim.Power, 50f);
        }

        [Test]
        public void Faulted_cryo_zone_kills_souls_while_air_is_fine()
        {
            var sim = new SimBuilder().Build();
            sim.Fault.Seed(ZoneId.CryoBay);
            SimBuilder.Advance(sim, 2.5f);                       // before spread reaches a system zone
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);            // the room hazard is killing them
        }

        [Test]
        public void Purging_a_faulted_zone_halts_its_damage()
        {
            // Slow spread (never within this test) and gentle decay so the system still has
            // condition left to lose — the old version passed trivially at Condition 0.
            var sim = new SimBuilder { Fault = new SpreadingFault(100f, 3f), FaultDecayPerSecond = 0.05f }.Build();
            sim.Fault.Seed(ZoneId.LifeSupport);
            SimBuilder.Advance(sim, 1f);
            for (int i = 0; i < 40; i++) { sim.Fault.PurgeTick(ZoneId.LifeSupport, 0.1f); sim.Tick(0.1f); }
            Assert.IsFalse(sim.Fault.IsFaulted(ZoneId.LifeSupport));
            float after = sim.Systems[ShipSystemId.LifeSupport].Condition;
            Assert.Greater(after, 0f);
            SimBuilder.Advance(sim, 3f);
            Assert.AreEqual(after, sim.Systems[ShipSystemId.LifeSupport].Condition, 1e-4);
        }
    }
}
