using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class CryoBayHazardTests
    {
        [Test]
        public void ZoneHazard_LosesSouls_EvenWithOxygenNominal()
        {
            var bay = new CryoBay(50, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f);
            for (int i = 0; i < 50; i++) bay.Tick(1f, 0.1f, zoneHazard: true); // 5s, O2 fine
            Assert.AreEqual(5, bay.SoulsLost); // one per second of hazard
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void ApplyDamage_LowersSystemCondition_ClampsAtZero()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            s.ApplyDamage(0.4f);
            Assert.AreEqual(0.6f, s.Condition, 0.001f);
            s.ApplyDamage(5f);
            Assert.AreEqual(0f, s.Condition, 0.001f);
        }
    }
}
