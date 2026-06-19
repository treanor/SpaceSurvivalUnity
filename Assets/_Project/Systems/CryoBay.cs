namespace Ship.Systems
{
    /// A bank of sleepers. Souls are lost only after oxygen stays below the
    /// threshold long enough to exhaust the tolerance window.
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        readonly float _oxygenThreshold;
        readonly float _secondsPerSoulLost;
        float _starveTimer;

        public CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost)
        {
            SoulsTotal = soulsTotal;
            _oxygenThreshold = oxygenThreshold;
            _secondsPerSoulLost = secondsPerSoulLost;
        }

        public void Tick(float oxygen, float dt)
        {
            if (oxygen >= _oxygenThreshold)
            {
                AtRisk = false;
                _starveTimer = 0f;
                return;
            }

            AtRisk = true;
            _starveTimer += dt;
            while (_starveTimer >= _secondsPerSoulLost && SoulsLost < SoulsTotal)
            {
                SoulsLost++;
                _starveTimer -= _secondsPerSoulLost;
            }
            if (SoulsLost >= SoulsTotal) _starveTimer = 0f;
        }
    }
}
