using NUnit.Framework;
using System.Collections.Generic;

namespace Ship.Systems.Tests
{
    public sealed class AtmosphereModelTests
    {
        static readonly ZoneId[] TwoZones = { ZoneId.CryoBay, ZoneId.Corridor };

        // gen 0.02/out, scrub 0.02/out, consume 0.05/s, co2 produce 0.05/s, o2thr 0.5, co2thr 0.5, refill 0.1, flood 0.5
        static AtmosphereModel Make(float startingReserve = 1f) =>
            new AtmosphereModel(TwoZones, 0.02f, 0.02f, 0.05f, 0.05f, 0.5f, 0.5f, 0.1f, 0.5f, startingReserve);

        [Test]
        public void Starts_full_and_breathable()
        {
            var a = Make();
            Assert.AreEqual(1f, a.O2(ZoneId.CryoBay), 1e-4);
            Assert.AreEqual(0f, a.CO2(ZoneId.CryoBay), 1e-4);
            Assert.IsTrue(a.Breathable(ZoneId.CryoBay));
            Assert.IsTrue(a.IsMaintained(ZoneId.CryoBay));
        }

        [Test]
        public void Unmaintained_zone_loses_o2_and_builds_co2()
        {
            var a = Make();
            a.SetMaintained(ZoneId.Corridor, false);
            for (int i = 0; i < 120; i++) a.Tick(100f, 0.1f); // unmaintained: O2 -> 0.4, CO2 -> 0.6, clearly unbreathable
            Assert.Less(a.O2(ZoneId.Corridor), 1f);   // no gen, only consumption
            Assert.Greater(a.CO2(ZoneId.Corridor), 0f); // no scrub, only production
            Assert.IsFalse(a.Breathable(ZoneId.Corridor));
        }

        [Test]
        public void Maintained_zone_holds_breathable_with_enough_output()
        {
            var a = Make();
            for (int i = 0; i < 100; i++) a.Tick(100f, 0.1f); // ample output to both zones
            Assert.IsTrue(a.Breathable(ZoneId.CryoBay));
        }

        [Test]
        public void Output_splits_equally_across_maintained_zones()
        {
            var a = Make();
            // both maintained -> symmetric; after a tick both zones identical
            a.Tick(10f, 0.1f);
            Assert.AreEqual(a.O2(ZoneId.CryoBay), a.O2(ZoneId.Corridor), 1e-5);
            Assert.AreEqual(a.CO2(ZoneId.CryoBay), a.CO2(ZoneId.Corridor), 1e-5);
        }

        [Test]
        public void High_co2_makes_a_zone_unbreathable_even_at_good_o2()
        {
            // scrub 0 so CO2 climbs; gen huge so O2 stays pinned high
            var a = new AtmosphereModel(TwoZones, 1f, 0f, 0f, 0.1f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            for (int i = 0; i < 100; i++) a.Tick(100f, 0.1f);
            Assert.AreEqual(1f, a.O2(ZoneId.CryoBay), 1e-4);   // O2 healthy
            Assert.Greater(a.CO2(ZoneId.CryoBay), 0.5f);        // CO2 toxic
            Assert.IsFalse(a.Breathable(ZoneId.CryoBay));       // unbreathable from CO2 alone
        }

        [Test]
        public void FloodZone_raises_o2_and_drains_reserve()
        {
            var a = Make(1f);
            a.SetMaintained(ZoneId.CryoBay, false);
            for (int i = 0; i < 60; i++) a.Tick(0f, 0.1f); // deplete cryo O2 (no output)
            float before = a.O2(ZoneId.CryoBay);
            float reserveBefore = a.O2Reserve;
            a.FloodZone(ZoneId.CryoBay);
            Assert.Greater(a.O2(ZoneId.CryoBay), before);
            Assert.Less(a.O2Reserve, reserveBefore);
        }

        [Test]
        public void FloodZone_cannot_spend_more_than_reserve()
        {
            var a = Make(0.2f); // reserve 0.2 < floodAmount 0.5
            a.SetMaintained(ZoneId.CryoBay, false);
            for (int i = 0; i < 60; i++) a.Tick(0f, 0.1f);
            a.FloodZone(ZoneId.CryoBay);
            Assert.AreEqual(0f, a.O2Reserve, 1e-4); // drained to zero, not negative
        }

        [Test]
        public void Reserve_refills_while_output_flows()
        {
            var a = Make(0f); // empty reserve
            a.Tick(50f, 0.1f); // output flowing
            Assert.Greater(a.O2Reserve, 0f);
        }
    }
}
