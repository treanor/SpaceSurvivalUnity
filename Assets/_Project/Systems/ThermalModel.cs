namespace Ship.Systems
{
    /// Heat dynamics for the reactor and cryo, fed by one contended cooling pool.
    /// ReactorShare allocates cooling capacity between reactor (overheat -> throttle)
    /// and cryo (overheat -> soul loss). No Unity dependency.
    public sealed class ThermalModel
    {
        readonly float _reactorHeatPerOutput;
        readonly float _coolingPerCapacity;
        readonly float _cryoHeatLoad;
        readonly float _throttleStartTemp;
        readonly float _throttleFloor;
        readonly float _cryoOverheatThreshold;

        public float ReactorTemp { get; private set; }
        public float CryoTemp { get; private set; }
        public float ReactorThrottle { get; private set; } = 1f;

        float _reactorShare = 0.5f;
        public float ReactorShare { get => _reactorShare; set => _reactorShare = Clamp01(value); }

        public bool CryoOverheating => CryoTemp >= _cryoOverheatThreshold;

        public ThermalModel(float reactorHeatPerOutput, float coolingPerCapacity, float cryoHeatLoad,
            float throttleStartTemp, float throttleFloor, float cryoOverheatThreshold)
        {
            _reactorHeatPerOutput = reactorHeatPerOutput;
            _coolingPerCapacity = coolingPerCapacity;
            _cryoHeatLoad = cryoHeatLoad;
            _throttleStartTemp = throttleStartTemp;
            _throttleFloor = throttleFloor;
            _cryoOverheatThreshold = cryoOverheatThreshold;
        }

        public void Tick(float reactorOutput, float coolingCapacity, float dt)
        {
            float toReactor = coolingCapacity * _reactorShare;
            float toCryo = coolingCapacity * (1f - _reactorShare);

            ReactorTemp = Clamp01(ReactorTemp + (_reactorHeatPerOutput * reactorOutput - _coolingPerCapacity * toReactor) * dt);
            CryoTemp = Clamp01(CryoTemp + (_cryoHeatLoad - _coolingPerCapacity * toCryo) * dt);
            ReactorThrottle = ComputeThrottle(ReactorTemp);
        }

        float ComputeThrottle(float temp)
        {
            if (temp <= _throttleStartTemp || _throttleStartTemp >= 1f) return 1f;
            float t = Clamp01((temp - _throttleStartTemp) / (1f - _throttleStartTemp));
            return 1f + (_throttleFloor - 1f) * t;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
