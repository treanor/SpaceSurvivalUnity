using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class SuitThrusterTests
    {
        [Test]
        public void Burn_grants_the_requested_time_while_charge_remains()
        {
            var t = new SuitThruster(8f);
            Assert.AreEqual(2f, t.Burn(2f));
            Assert.AreEqual(6f, t.Seconds, 1e-5f);
        }

        [Test]
        public void Last_burn_is_shortened_then_empty_grants_nothing()
        {
            var t = new SuitThruster(1f);
            Assert.AreEqual(1f, t.Burn(5f));
            Assert.IsTrue(t.IsEmpty);
            Assert.AreEqual(0f, t.Burn(1f));
        }

        [Test]
        public void Refill_adds_charge_and_clamps_at_capacity()
        {
            var t = new SuitThruster(8f);
            t.Burn(8f);
            t.Refill(3f);
            Assert.AreEqual(3f, t.Seconds, 1e-5f);
            t.Refill(100f);
            Assert.AreEqual(1f, t.Fraction);
        }

        [Test]
        public void Non_positive_amounts_change_nothing()
        {
            var t = new SuitThruster(8f);
            Assert.AreEqual(0f, t.Burn(-1f));
            t.Refill(-1f);
            Assert.AreEqual(8f, t.Seconds);
        }
    }
}
