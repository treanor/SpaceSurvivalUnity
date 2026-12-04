using UnityEngine;

namespace Ship.Player
{
    /// The maths of weightless movement, kept free of any scene object so it can be unit-tested.
    public static class ZeroGMotion
    {
        /// Launch speed for a push-off charged for chargeSeconds: a tap gives minSpeed, a full charge maxSpeed.
        public static float PushSpeed(float chargeSeconds, float minSpeed, float maxSpeed, float fullChargeSeconds)
        {
            if (maxSpeed < minSpeed) maxSpeed = minSpeed;
            float t = fullChargeSeconds <= 0f ? 1f : Mathf.Clamp01(chargeSeconds / fullChargeSeconds);
            return Mathf.Lerp(minSpeed, maxSpeed, t);
        }

        /// The direction a push-off actually sends you: where you look, unless that points into the
        /// surface you are holding, in which case you slide along it (or straight off it).
        public static Vector3 PushDirection(Vector3 look, Vector3 surfaceNormal)
        {
            if (Vector3.Dot(look, surfaceNormal) >= 0f) return look.normalized;
            var along = Vector3.ProjectOnPlane(look, surfaceNormal);
            return along.sqrMagnitude < 1e-4f ? surfaceNormal.normalized : along.normalized;
        }

        /// Velocity after thrusting along direction for dt. The thruster can steer and brake at any
        /// speed, but cannot make you faster than maxSpeed (a faster push-off keeps the speed it had).
        public static Vector3 Thrust(Vector3 velocity, Vector3 direction, float accel, float maxSpeed, float dt)
        {
            if (dt <= 0f || direction.sqrMagnitude < 1e-6f) return velocity;
            var next = velocity + direction.normalized * (accel * dt);
            float cap = Mathf.Max(velocity.magnitude, maxSpeed);
            return next.magnitude > cap ? next.normalized * cap : next;
        }

        /// Slight exponential bleed-off of drift speed (a comfort aid, not physics).
        public static Vector3 Damp(Vector3 velocity, float dampingPerSecond, float dt)
        {
            if (dampingPerSecond <= 0f || dt <= 0f) return velocity;
            return velocity * Mathf.Exp(-dampingPerSecond * dt);
        }
    }
}
