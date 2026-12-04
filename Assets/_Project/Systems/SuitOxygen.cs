namespace Ship.Systems
{
    /// The suit's air, measured in seconds of breathing. Drains in real time wherever the air isn't
    /// breathable and refills in breathable air. Always within [0, capacity]. No Unity dependency.
    public sealed class SuitOxygen
    {
        const float MinSeconds = 0.01f; // guards a zero/negative capacity or refill time from the serializer

        readonly float _refillPerSecond;

        public float CapacitySeconds { get; }
        public float Seconds { get; private set; }
        public float Fraction => Seconds / CapacitySeconds;
        public bool IsDepleted => Seconds <= 0f;

        public SuitOxygen(float capacitySeconds, float refillSecondsToFull)
        {
            CapacitySeconds = capacitySeconds < MinSeconds ? MinSeconds : capacitySeconds;
            _refillPerSecond = CapacitySeconds / (refillSecondsToFull < MinSeconds ? MinSeconds : refillSecondsToFull);
            Seconds = CapacitySeconds;
        }

        public void Tick(bool breathable, float dt)
        {
            if (dt <= 0f) return;
            float next = Seconds + (breathable ? _refillPerSecond : -1f) * dt;
            Seconds = next < 0f ? 0f : (next > CapacitySeconds ? CapacitySeconds : next);
        }

        public void Refill() => Seconds = CapacitySeconds;
    }
}
