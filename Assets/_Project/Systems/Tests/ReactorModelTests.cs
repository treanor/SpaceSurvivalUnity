using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ReactorModelTests
    {
        static ReactorModel Make(float meltdownSeconds = 1f) => new ReactorModel(0.1f, 0.95f, meltdownSeconds);

        [Test]
        public void OutputSetpoint_defaults_to_one_and_clamps_to_idle_floor_and_one()
        {
            var m = Make();
            Assert.AreEqual(1f, m.OutputSetpoint, 1e-4);
            m.OutputSetpoint = 2f;
            Assert.AreEqual(1f, m.OutputSetpoint, 1e-4);
            m.OutputSetpoint = -1f;
            Assert.AreEqual(0.1f, m.OutputSetpoint, 1e-4); // idleFloor
        }

        [Test]
        public void Meltdown_accrues_only_at_or_above_temp_and_fires_at_seconds()
        {
            var m = Make(1f); // 1s of >= 0.95 temp -> meltdown
            m.Tick(0.9f, 0.5f); // below threshold
            Assert.IsFalse(m.IsCritical);
            Assert.AreEqual(0f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
            m.Tick(0.95f, 0.5f); // at threshold
            Assert.IsTrue(m.IsCritical);
            Assert.AreEqual(0.5f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
            m.Tick(0.95f, 0.5f); // reaches 1.0s
            Assert.IsTrue(m.HasMeltedDown);
        }

        [Test]
        public void Meltdown_timer_resets_when_temp_drops()
        {
            var m = Make(2f);
            m.Tick(1f, 1f);
            Assert.Greater(m.MeltdownProgress, 0f);
            m.Tick(0.5f, 1f); // cooled below threshold before meltdown
            Assert.AreEqual(0f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
        }

        [Test]
        public void HasMeltedDown_is_latched()
        {
            var m = Make(1f);
            m.Tick(1f, 1f);
            Assert.IsTrue(m.HasMeltedDown);
            m.Tick(0f, 1f); // temp drops, but meltdown is permanent
            Assert.IsTrue(m.HasMeltedDown);
        }
    }
}
