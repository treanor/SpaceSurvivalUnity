namespace Ship.Systems
{
    /// The suit thruster's charge, measured in seconds of burn. Burn() grants only as much time as is
    /// left, so the last burn before empty is shortened instead of overdrawn. No Unity dependency.
    public sealed class SuitThruster
    {
        const float MinSeconds = 0.01f;

        public float CapacitySeconds { get; }
        public float Seconds { get; private set; }
        public float Fraction => Seconds / CapacitySeconds;
        public bool IsEmpty => Seconds <= 0f;

        public SuitThruster(float capacitySeconds)
        {
            CapacitySeconds = capacitySeconds < MinSeconds ? MinSeconds : capacitySeconds;
            Seconds = CapacitySeconds;
        }

        /// Ask to burn for dt seconds; returns the seconds actually granted (0 when empty).
        public float Burn(float dt)
        {
            if (dt <= 0f) return 0f;
            float granted = dt < Seconds ? dt : Seconds;
            Seconds -= granted;
            return granted;
        }

        public void Refill(float seconds)
        {
            if (seconds <= 0f) return;
            float next = Seconds + seconds;
            Seconds = next > CapacitySeconds ? CapacitySeconds : next;
        }

        public void RefillFull() => Seconds = CapacitySeconds;
    }
}
