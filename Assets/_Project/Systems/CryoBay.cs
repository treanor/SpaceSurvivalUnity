namespace Ship.Systems
{
    /// A bank of sleepers. Souls die from three independent causes, each on its own clock:
    /// unbreathable air, the fault occupying the cryo room, and overheating. A clock runs only while
    /// its cause is active and resets the moment it clears (a tolerance window, not a debt).
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        DeathClock _unbreathable, _hazard, _overheat;

        public CryoBay(int soulsTotal, float unbreathableSecondsPerSoul, float zoneHazardSecondsPerSoul,
            float overheatSecondsPerSoul)
        {
            SoulsTotal = soulsTotal < 0 ? 0 : soulsTotal;
            _unbreathable = new DeathClock(unbreathableSecondsPerSoul);
            _hazard = new DeathClock(zoneHazardSecondsPerSoul);
            _overheat = new DeathClock(overheatSecondsPerSoul);
        }

        public void Tick(bool breathable, bool zoneHazard, bool overheating, float dt)
        {
            Kill(_unbreathable.Advance(!breathable, dt));
            Kill(_hazard.Advance(zoneHazard, dt));
            Kill(_overheat.Advance(overheating, dt));

            if (SoulsLost >= SoulsTotal) { _unbreathable.Reset(); _hazard.Reset(); _overheat.Reset(); }
            AtRisk = !breathable || zoneHazard || overheating;
        }

        void Kill(int souls)
        {
            SoulsLost += souls;
            if (SoulsLost > SoulsTotal) SoulsLost = SoulsTotal;
        }

        /// Accumulates time while a cause is active; each full interval costs one soul.
        struct DeathClock
        {
            const float MinSecondsPerSoul = 0.01f; // guards a zero/negative interval from looping forever
            readonly float _secondsPerSoul;
            float _timer;

            public DeathClock(float secondsPerSoul)
            {
                _secondsPerSoul = secondsPerSoul < MinSecondsPerSoul ? MinSecondsPerSoul : secondsPerSoul;
                _timer = 0f;
            }

            public int Advance(bool active, float dt)
            {
                if (!active) { _timer = 0f; return 0; }
                _timer += dt;
                int souls = 0;
                while (_timer >= _secondsPerSoul) { _timer -= _secondsPerSoul; souls++; }
                return souls;
            }

            public void Reset() => _timer = 0f;
        }
    }
}
