namespace Ship.Systems
{
    /// A bank of sleepers. Souls are lost when oxygen stays below threshold past
    /// the tolerance window, OR (slice 2) when a fault occupies the cryo room,
    /// which kills at a direct rate regardless of oxygen.
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        readonly float _oxygenThreshold;
        readonly float _secondsPerSoulLost;
        readonly float _zoneHazardSecondsPerSoul;
        float _starveTimer;
        float _hazardTimer;

        public CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost,
            float zoneHazardSecondsPerSoul = 1f)
        {
            SoulsTotal = soulsTotal;
            _oxygenThreshold = oxygenThreshold;
            _secondsPerSoulLost = secondsPerSoulLost;
            _zoneHazardSecondsPerSoul = zoneHazardSecondsPerSoul;
        }

        public void Tick(float oxygen, float dt, bool zoneHazard = false)
        {
            if (oxygen >= _oxygenThreshold) _starveTimer = 0f;
            else
            {
                _starveTimer += dt;
                while (_starveTimer >= _secondsPerSoulLost && SoulsLost < SoulsTotal)
                {
                    SoulsLost++;
                    _starveTimer -= _secondsPerSoulLost;
                }
            }

            if (zoneHazard)
            {
                _hazardTimer += dt;
                while (_hazardTimer >= _zoneHazardSecondsPerSoul && SoulsLost < SoulsTotal)
                {
                    SoulsLost++;
                    _hazardTimer -= _zoneHazardSecondsPerSoul;
                }
            }
            else _hazardTimer = 0f;

            if (SoulsLost >= SoulsTotal) { _starveTimer = 0f; _hazardTimer = 0f; }
            AtRisk = (oxygen < _oxygenThreshold) || zoneHazard;
        }
    }
}
