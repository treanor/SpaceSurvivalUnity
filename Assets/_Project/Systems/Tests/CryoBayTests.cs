using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class CryoBayTests
    {
        [Test]
        public void OxygenAboveThreshold_NoLoss()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 100; i++) bay.Tick(0.9f, 0.1f);
            Assert.AreEqual(50, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void OxygenBelowThreshold_LosesOverTime()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 100; i++) bay.Tick(0.1f, 0.1f); // 10s under -> 5 souls
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void RecoveringOxygen_ResetsToleranceWindow()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 15; i++) bay.Tick(0.1f, 0.1f); // 1.5s under, none lost
            Assert.AreEqual(0, bay.SoulsLost);
            bay.Tick(0.9f, 0.1f);                               // recover -> reset
            for (int i = 0; i < 15; i++) bay.Tick(0.1f, 0.1f); // 1.5s again, still none
            Assert.AreEqual(0, bay.SoulsLost);
        }

        [Test]
        public void SoulsClampAtZero()
        {
            var bay = new CryoBay(3, 0.3f, 1f);
            for (int i = 0; i < 1000; i++) bay.Tick(0f, 0.1f);
            Assert.AreEqual(0, bay.SoulsRemaining);
        }
    }
}
