using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class SuitOxygenTests
    {
        [Test]
        public void Starts_full()
        {
            var o2 = new SuitOxygen(30f, 5f);
            Assert.AreEqual(30f, o2.Seconds);
            Assert.AreEqual(1f, o2.Fraction);
            Assert.IsFalse(o2.IsDepleted);
        }

        [Test]
        public void Drains_one_second_per_second_in_vacuum()
        {
            var o2 = new SuitOxygen(30f, 5f);
            o2.Tick(breathable: false, dt: 12f);
            Assert.AreEqual(18f, o2.Seconds, 1e-4f);
        }

        [Test]
        public void Depletes_at_zero_and_never_goes_negative()
        {
            var o2 = new SuitOxygen(30f, 5f);
            o2.Tick(false, 100f);
            Assert.AreEqual(0f, o2.Seconds);
            Assert.IsTrue(o2.IsDepleted);
        }

        [Test]
        public void Refills_to_full_over_the_refill_time_in_air_and_clamps()
        {
            var o2 = new SuitOxygen(30f, 5f);
            o2.Tick(false, 30f);
            o2.Tick(true, 2.5f);
            Assert.AreEqual(15f, o2.Seconds, 1e-3f);
            o2.Tick(true, 10f);
            Assert.AreEqual(30f, o2.Seconds);
        }

        [Test]
        public void Refill_restores_capacity_at_once()
        {
            var o2 = new SuitOxygen(30f, 5f);
            o2.Tick(false, 30f);
            o2.Refill();
            Assert.AreEqual(1f, o2.Fraction);
        }

        [Test]
        public void Non_positive_dt_and_bad_config_are_harmless()
        {
            var o2 = new SuitOxygen(0f, 0f);
            Assert.Greater(o2.CapacitySeconds, 0f);
            Assert.IsFalse(float.IsNaN(o2.Fraction));
            var normal = new SuitOxygen(30f, 5f);
            normal.Tick(false, 0f);
            normal.Tick(false, -3f);
            Assert.AreEqual(30f, normal.Seconds);
        }
    }
}
