using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSystemTests
    {
        static ShipSystemConfig Cfg => new ShipSystemConfig(100f, 0f, 0.1f, 0.5f);

        [Test]
        public void FullCondition_IsOnline_FullOutput()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            Assert.IsTrue(s.IsOnline);
            Assert.AreEqual(100f, s.UngatedOutput, 0.001f);
        }

        [Test]
        public void Trip_GoesOffline_ZeroOutput()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Trip();
            Assert.IsFalse(s.IsOnline);
            Assert.AreEqual(0f, s.UngatedOutput, 0.001f);
        }

        [Test]
        public void Repair_RaisesCondition_ClampsAtOne()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Trip();
            s.Repair(1f);
            Assert.AreEqual(0.5f, s.Condition, 0.001f);
            s.Repair(10f);
            Assert.AreEqual(1f, s.Condition, 0.001f);
        }

        [Test]
        public void Decay_LowersCondition_ClampsAtZero()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Decay(100f);
            Assert.AreEqual(0f, s.Condition, 0.001f);
            Assert.IsFalse(s.IsOnline);
        }

        [Test]
        public void Disabled_system_ignores_repair()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
            s.Disable();
            Assert.IsTrue(s.Disabled);
            Assert.AreEqual(0f, s.Condition, 1e-4);
            s.Repair(100f);
            Assert.AreEqual(0f, s.Condition, 1e-4); // repair is a no-op
            Assert.IsFalse(s.IsOnline);
        }

        [Test]
        public void Restore_brings_condition_to_full()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg, 0.2f);
            s.Restore();
            Assert.AreEqual(1f, s.Condition, 1e-6);
        }

        [Test]
        public void Restore_is_noop_when_disabled()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Disable();
            s.Restore();
            Assert.AreEqual(0f, s.Condition, 1e-6);
            Assert.IsFalse(s.IsOnline);
        }
    }
}
