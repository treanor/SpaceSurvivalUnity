using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class CryoBayTests
    {
        static CryoBay Bay(int souls = 50, float unbreathable = 2f, float hazard = 1f, float overheat = 1f) =>
            new CryoBay(souls, unbreathable, hazard, overheat);

        [Test]
        public void Breathable_air_loses_no_souls()
        {
            var bay = Bay();
            for (int i = 0; i < 100; i++) bay.Tick(true, false, false, 0.1f);
            Assert.AreEqual(50, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void Unbreathable_air_loses_souls_over_time()
        {
            var bay = Bay();
            for (int i = 0; i < 100; i++) bay.Tick(false, false, false, 0.1f); // 10s at 2s/soul
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Recovering_air_resets_the_tolerance_window()
        {
            var bay = Bay();
            for (int i = 0; i < 15; i++) bay.Tick(false, false, false, 0.1f); // 1.5s, none lost
            Assert.AreEqual(0, bay.SoulsLost);
            bay.Tick(true, false, false, 0.1f);                                // recover -> reset
            for (int i = 0; i < 15; i++) bay.Tick(false, false, false, 0.1f); // 1.5s again
            Assert.AreEqual(0, bay.SoulsLost);
        }

        [Test]
        public void Souls_clamp_at_zero()
        {
            var bay = Bay(souls: 3, unbreathable: 1f);
            for (int i = 0; i < 1000; i++) bay.Tick(false, true, true, 0.1f); // every cause at once
            Assert.AreEqual(0, bay.SoulsRemaining);
            Assert.AreEqual(3, bay.SoulsLost);
        }

        [Test]
        public void Overheating_loses_souls_with_breathable_air()
        {
            var bay = Bay(souls: 10);
            bay.Tick(true, false, true, 1f);
            Assert.AreEqual(9, bay.SoulsRemaining);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Not_overheating_preserves_souls()
        {
            var bay = Bay(souls: 10);
            bay.Tick(true, false, false, 5f);
            Assert.AreEqual(10, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void Causes_stack()
        {
            var bay = Bay(souls: 10, unbreathable: 1f, hazard: 1f, overheat: 1f);
            bay.Tick(false, true, true, 1f); // one soul from each cause
            Assert.AreEqual(3, bay.SoulsLost);
        }
    }
}
