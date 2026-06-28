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

        [Test]
        public void Overheating_loses_souls_independent_of_oxygen()
        {
            var bay = new CryoBay(10, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f, overheatSecondsPerSoul: 1f);
            // oxygen healthy (1.0), but overheating -> souls still lost at 1/sec
            bay.Tick(1f, 1f, zoneHazard: false, overheating: true);
            Assert.AreEqual(9, bay.SoulsRemaining);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Not_overheating_preserves_souls()
        {
            var bay = new CryoBay(10, 0.3f, 2f, overheatSecondsPerSoul: 1f);
            bay.Tick(1f, 5f, zoneHazard: false, overheating: false);
            Assert.AreEqual(10, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }
    }
}
