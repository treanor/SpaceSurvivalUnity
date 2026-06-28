namespace Ship.Systems
{
    /// Reactor behaviour on top of the generic ShipSystem: a player output setpoint
    /// (higher = more power AND more heat, feeding ThermalModel) and a meltdown that
    /// latches when reactor temp stays at/above meltdownTemp for meltdownSeconds.
    /// No Unity dependency.
    public sealed class ReactorModel
    {
        readonly float _idleFloor;
        readonly float _meltdownTemp;
        readonly float _meltdownSeconds;
        float _meltdownTimer;

        float _outputSetpoint = 1f;
        public float OutputSetpoint { get => _outputSetpoint; set => _outputSetpoint = Clamp(value, _idleFloor, 1f); }

        public float MeltdownProgress { get; private set; }
        public bool IsCritical { get; private set; }
        public bool HasMeltedDown { get; private set; }

        public ReactorModel(float idleFloor, float meltdownTemp, float meltdownSeconds)
        {
            _idleFloor = idleFloor;
            _meltdownTemp = meltdownTemp;
            _meltdownSeconds = meltdownSeconds;
        }

        public void Tick(float reactorTemp, float dt)
        {
            IsCritical = reactorTemp >= _meltdownTemp;
            if (IsCritical)
            {
                _meltdownTimer += dt;
                if (_meltdownTimer >= _meltdownSeconds) HasMeltedDown = true;
            }
            else _meltdownTimer = 0f;

            MeltdownProgress = _meltdownSeconds <= 0f
                ? (IsCritical ? 1f : 0f)
                : Clamp01(_meltdownTimer / _meltdownSeconds);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
