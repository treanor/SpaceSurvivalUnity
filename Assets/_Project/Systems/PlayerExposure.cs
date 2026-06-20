namespace Ship.Systems
{
    /// Player's exposure to the fault, 0..1. Rises in a faulted zone, vents in a
    /// clean one. At 1 the player is overwhelmed and must fall back.
    public sealed class PlayerExposure
    {
        readonly float _riseRate;
        readonly float _ventRate;

        public float Value { get; private set; }
        public bool IsOverwhelmed => Value >= 1f;

        public PlayerExposure(float riseRate, float ventRate)
        {
            _riseRate = riseRate;
            _ventRate = ventRate;
        }

        public void Tick(bool inFaultedZone, float dt)
        {
            Value += (inFaultedZone ? _riseRate : -_ventRate) * dt;
            if (Value < 0f) Value = 0f;
            if (Value > 1f) Value = 1f;
        }
    }
}
