using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipMapTests
    {
        [Test]
        public void Adjacency_IsSymmetric_AndCorridorIsHub()
        {
            var m = ShipMap.Default();
            Assert.IsTrue(m.AreAdjacent(ZoneId.Reactor, ZoneId.Corridor));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.Reactor));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.LifeSupport));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.CryoBay));
            Assert.IsFalse(m.AreAdjacent(ZoneId.Reactor, ZoneId.LifeSupport));
        }

        [Test]
        public void SystemAt_MapsRoomsToSystems()
        {
            var m = ShipMap.Default();
            Assert.AreEqual(ShipSystemId.Reactor, m.SystemAt(ZoneId.Reactor));
            Assert.AreEqual(ShipSystemId.LifeSupport, m.SystemAt(ZoneId.LifeSupport));
            Assert.IsNull(m.SystemAt(ZoneId.CryoBay));
            Assert.IsNull(m.SystemAt(ZoneId.Corridor));
        }
    }
}
