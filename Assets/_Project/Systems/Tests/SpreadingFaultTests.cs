using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class SpreadingFaultTests
    {
        static readonly ShipMap Map = ShipMap.Default();

        [Test]
        public void Seed_OnlyThatZoneFaulted_BeforeInterval()
        {
            var f = new SpreadingFault(spreadInterval: 2f, purgeDuration: 3f);
            f.Seed(ZoneId.Reactor);
            for (int i = 0; i < 15; i++) f.Tick(Map, 0.1f); // 1.5s < 2s
            Assert.AreEqual(1, f.FaultedCount);
            Assert.IsTrue(f.IsFaulted(ZoneId.Reactor));
        }

        [Test]
        public void Spreads_ToAdjacent_NotToNonAdjacent()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.Reactor);
            for (int i = 0; i < 25; i++) f.Tick(Map, 0.1f); // 2.5s
            Assert.IsTrue(f.IsFaulted(ZoneId.Corridor));      // reactor's neighbor
            Assert.IsFalse(f.IsFaulted(ZoneId.LifeSupport));  // not adjacent to reactor
        }

        [Test]
        public void Purge_ClearsZone()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.LifeSupport);
            for (int i = 0; i < 40; i++) f.PurgeTick(ZoneId.LifeSupport, 0.1f); // 4s > 3s
            Assert.IsFalse(f.IsFaulted(ZoneId.LifeSupport));
            Assert.IsTrue(f.IsExtinguished);
        }

        [Test]
        public void ClearedZone_CanBeReinfected_FromFaultedNeighbor()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.Reactor);
            f.Seed(ZoneId.Corridor);
            for (int i = 0; i < 40; i++) f.PurgeTick(ZoneId.Corridor, 0.1f); // clear corridor
            Assert.IsFalse(f.IsFaulted(ZoneId.Corridor));
            for (int i = 0; i < 25; i++) f.Tick(Map, 0.1f);                  // reactor re-infects corridor
            Assert.IsTrue(f.IsFaulted(ZoneId.Corridor));
        }
    }
}
