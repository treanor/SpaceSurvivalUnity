using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class PlayerExposureTests
    {
        [Test]
        public void RisesInFault_CapsAtOne_Overwhelmed()
        {
            var e = new PlayerExposure(riseRate: 0.5f, ventRate: 0.5f);
            for (int i = 0; i < 30; i++) e.Tick(true, 0.1f); // 3s * 0.5 = 1.5 -> clamps 1
            Assert.AreEqual(1f, e.Value, 0.001f);
            Assert.IsTrue(e.IsOverwhelmed);
        }

        [Test]
        public void VentsWhenClean_DownToZero()
        {
            var e = new PlayerExposure(0.5f, 0.5f);
            for (int i = 0; i < 30; i++) e.Tick(true, 0.1f);   // max it
            for (int i = 0; i < 30; i++) e.Tick(false, 0.1f);  // vent
            Assert.AreEqual(0f, e.Value, 0.001f);
            Assert.IsFalse(e.IsOverwhelmed);
        }
    }
}
