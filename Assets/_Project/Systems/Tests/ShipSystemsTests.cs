using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSystemsTests
    {
        static ShipSystem Sys(ShipSystemId id) => new ShipSystem(id, new ShipSystemConfig(100f, 0f, 0f, 0.5f));

        [Test]
        public void Indexer_returns_the_registered_system()
        {
            var reactor = Sys(ShipSystemId.Reactor);
            var life = Sys(ShipSystemId.LifeSupport);
            var systems = new ShipSystems(new[] { reactor, life });
            Assert.AreSame(reactor, systems[ShipSystemId.Reactor]);
            Assert.AreSame(life, systems[ShipSystemId.LifeSupport]);
            Assert.AreEqual(2, systems.Count);
        }

        [Test]
        public void Indexer_throws_for_unregistered_id()
        {
            var systems = new ShipSystems(new[] { Sys(ShipSystemId.Reactor) });
            Assert.Throws<KeyNotFoundException>(() => { var _ = systems[ShipSystemId.Cooling]; });
        }

        [Test]
        public void TryGet_and_Contains_report_missing_without_throwing()
        {
            var systems = new ShipSystems(new[] { Sys(ShipSystemId.Reactor) });
            Assert.IsFalse(systems.TryGet(ShipSystemId.Cooling, out var s));
            Assert.IsNull(s);
            Assert.IsFalse(systems.Contains(ShipSystemId.Cooling));
            Assert.IsTrue(systems.Contains(ShipSystemId.Reactor));
        }

        [Test]
        public void Duplicate_id_throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new ShipSystems(new[] { Sys(ShipSystemId.Reactor), Sys(ShipSystemId.Reactor) }));
        }

        [Test]
        public void Null_element_or_sequence_throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ShipSystems(null));
            Assert.Throws<ArgumentException>(() => new ShipSystems(new ShipSystem[] { null }));
        }

        [Test]
        public void Enumerates_in_registration_order()
        {
            var a = Sys(ShipSystemId.Cooling);
            var b = Sys(ShipSystemId.Reactor);
            var systems = new ShipSystems(new[] { a, b });
            CollectionAssert.AreEqual(new[] { a, b }, systems.ToArray());
        }
    }
}
