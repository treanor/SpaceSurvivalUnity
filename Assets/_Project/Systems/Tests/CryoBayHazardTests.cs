using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class CryoBayHazardTests
    {
        [Test]
        public void Zone_hazard_loses_souls_even_with_breathable_air()
        {
            var bay = new CryoBay(50, 2f, 1f, 1f);
            for (int i = 0; i < 50; i++) bay.Tick(true, true, false, 0.1f); // 5s of hazard
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void ApplyDamage_lowers_system_condition_and_clamps_at_zero()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            s.ApplyDamage(0.4f);
            Assert.AreEqual(0.6f, s.Condition, 0.001f);
            s.ApplyDamage(5f);
            Assert.AreEqual(0f, s.Condition, 0.001f);
        }
    }
}
