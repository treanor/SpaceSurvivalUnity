using NUnit.Framework;
using UnityEngine;

namespace Ship.Player.Tests
{
    public class ZeroGMotionTests
    {
        [Test]
        public void PushSpeed_scales_from_min_at_a_tap_to_max_at_full_charge_and_clamps()
        {
            Assert.AreEqual(1.5f, ZeroGMotion.PushSpeed(0f, 1.5f, 6f, 1f), 1e-5f);
            Assert.AreEqual(3.75f, ZeroGMotion.PushSpeed(0.5f, 1.5f, 6f, 1f), 1e-5f);
            Assert.AreEqual(6f, ZeroGMotion.PushSpeed(1f, 1.5f, 6f, 1f), 1e-5f);
            Assert.AreEqual(6f, ZeroGMotion.PushSpeed(9f, 1.5f, 6f, 1f), 1e-5f);
        }

        [Test]
        public void PushDirection_follows_the_look_when_it_points_away_from_the_surface()
        {
            var dir = ZeroGMotion.PushDirection(new Vector3(0f, 1f, 1f), Vector3.up);
            Assert.AreEqual(1f, dir.magnitude, 1e-5f);
            Assert.Greater(dir.y, 0f);
            Assert.Greater(dir.z, 0f);
        }

        [Test]
        public void PushDirection_slides_along_the_surface_when_looking_into_it()
        {
            var dir = ZeroGMotion.PushDirection(new Vector3(0f, -1f, 1f), Vector3.up);
            Assert.AreEqual(0f, dir.y, 1e-5f);
            Assert.AreEqual(1f, dir.z, 1e-5f);
        }

        [Test]
        public void PushDirection_goes_straight_off_the_surface_when_looking_straight_into_it()
        {
            var dir = ZeroGMotion.PushDirection(Vector3.down, Vector3.up);
            Assert.AreEqual(Vector3.up, dir);
        }

        [Test]
        public void Thrust_accelerates_from_rest_along_the_direction()
        {
            var v = ZeroGMotion.Thrust(Vector3.zero, Vector3.forward * 5f, accel: 2f, maxSpeed: 3f, dt: 0.5f);
            Assert.AreEqual(new Vector3(0f, 0f, 1f), v);
        }

        [Test]
        public void Thrust_cannot_exceed_max_speed()
        {
            var v = Vector3.zero;
            for (int i = 0; i < 1000; i++) v = ZeroGMotion.Thrust(v, Vector3.forward, 2f, 3f, 0.02f);
            Assert.AreEqual(3f, v.magnitude, 1e-3f);
        }

        [Test]
        public void Thrust_cannot_add_speed_to_a_faster_push_but_can_brake_it()
        {
            var fast = Vector3.forward * 6f;
            var boosted = ZeroGMotion.Thrust(fast, Vector3.forward, 2f, 3f, 0.5f);
            Assert.AreEqual(6f, boosted.magnitude, 1e-4f);
            var braked = ZeroGMotion.Thrust(fast, Vector3.back, 2f, 3f, 0.5f);
            Assert.AreEqual(5f, braked.magnitude, 1e-4f);
        }

        [Test]
        public void Thrust_can_steer_a_fast_drift_without_speeding_it_up()
        {
            var steered = ZeroGMotion.Thrust(Vector3.forward * 6f, Vector3.right, 2f, 3f, 0.5f);
            Assert.AreEqual(6f, steered.magnitude, 1e-4f);
            Assert.Greater(steered.x, 0f);
        }

        [Test]
        public void Damp_bleeds_speed_and_zero_damping_changes_nothing()
        {
            var v = Vector3.forward * 4f;
            Assert.Less(ZeroGMotion.Damp(v, 0.1f, 1f).magnitude, 4f);
            Assert.AreEqual(v, ZeroGMotion.Damp(v, 0f, 1f));
        }
    }
}
