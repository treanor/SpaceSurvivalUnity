using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class AtmosphereRoutingTests
    {
        static readonly ZoneId[] Zones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };
        static readonly ZoneId[] Priority = { ZoneId.CryoBay, ZoneId.Reactor, ZoneId.Corridor, ZoneId.LifeSupport };

        // gen 1 per unit of output, each zone consumes 0.02/s.
        static AtmosphereModel Model() => new AtmosphereModel(Zones,
            o2GenPerOutput: 1f, scrubPerOutput: 1f, o2ConsumptionPerZone: 0.02f, co2ProductionPerZone: 0.02f,
            o2Threshold: 0.4f, co2ToxicThreshold: 0.6f, reserveRefillRate: 0f, reserveFloodAmount: 0.5f);

        static int Maintained(AtmosphereModel m)
        {
            int n = 0;
            foreach (var z in Zones) if (m.IsMaintained(z)) n++;
            return n;
        }

        [Test]
        public void Vent_empties_a_zone_at_once_and_it_stops_being_breathable()
        {
            var m = Model();
            m.Vent(ZoneId.Corridor);
            Assert.AreEqual(0f, m.O2(ZoneId.Corridor));
            Assert.IsFalse(m.Breathable(ZoneId.Corridor));
            Assert.IsTrue(m.Breathable(ZoneId.CryoBay));
        }

        [Test]
        public void A_vented_zone_refills_once_maintained_with_enough_output()
        {
            var m = Model();
            m.Vent(ZoneId.Corridor);
            for (int i = 0; i < 200; i++) m.Tick(lifeSupportOutput: 0.2f, dt: 0.1f); // 0.05/zone in, 0.02 out, for 20 s
            Assert.IsTrue(m.Breathable(ZoneId.Corridor));
        }

        [Test]
        public void Routing_always_keeps_the_first_priority_even_when_output_cannot_sustain_it()
        {
            var m = Model();
            m.RouteByPriority(Priority, lifeSupportOutput: 0.0175f, minNetGainPerZone: 0.01f);
            Assert.AreEqual(1, Maintained(m));
            Assert.IsTrue(m.IsMaintained(ZoneId.CryoBay));
        }

        [Test]
        public void Routing_takes_as_many_zones_in_order_as_can_keep_gaining_air()
        {
            var m = Model();
            m.RouteByPriority(Priority, 0.1f, 0.01f); // 3 zones: 0.0333 - 0.02 >= 0.01; 4 zones: 0.025 - 0.02 is not
            Assert.AreEqual(3, Maintained(m));
            Assert.IsTrue(m.IsMaintained(ZoneId.CryoBay));
            Assert.IsTrue(m.IsMaintained(ZoneId.Reactor));
            Assert.IsTrue(m.IsMaintained(ZoneId.Corridor));
            Assert.IsFalse(m.IsMaintained(ZoneId.LifeSupport));
        }

        [Test]
        public void Routing_maintains_everything_at_full_output_and_drops_back_when_output_falls()
        {
            var m = Model();
            m.RouteByPriority(Priority, 0.2f, 0.01f);
            Assert.AreEqual(4, Maintained(m));
            m.RouteByPriority(Priority, 0.0f, 0.01f);
            Assert.AreEqual(1, Maintained(m));
        }

        [Test]
        public void Zones_left_out_of_the_priority_list_are_not_maintained()
        {
            var m = Model();
            m.RouteByPriority(new[] { ZoneId.CryoBay, ZoneId.Reactor }, 1f, 0.01f);
            Assert.IsFalse(m.IsMaintained(ZoneId.Corridor));
            Assert.IsFalse(m.IsMaintained(ZoneId.LifeSupport));
        }

        [Test]
        public void An_empty_priority_list_changes_nothing()
        {
            var m = Model();
            m.SetMaintained(ZoneId.Corridor, false);
            m.RouteByPriority(new ZoneId[0], 1f, 0.01f);
            Assert.IsFalse(m.IsMaintained(ZoneId.Corridor));
            Assert.IsTrue(m.IsMaintained(ZoneId.CryoBay));
        }
    }
}
