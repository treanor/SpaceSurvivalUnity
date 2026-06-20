using System.Collections.Generic;

namespace Ship.Systems
{
    /// A fault occupying a set of zones. A faulted zone accrues dwell and infects
    /// a not-yet-faulted neighbor after spreadInterval. PurgeTick accrues purge
    /// progress (persists across bursts) and clears the zone at purgeDuration.
    /// A cleared zone leaves no stale state and can be re-infected by a neighbor.
    public sealed class SpreadingFault
    {
        readonly float _spreadInterval;
        readonly float _purgeDuration;
        readonly HashSet<ZoneId> _faulted = new HashSet<ZoneId>();
        readonly Dictionary<ZoneId, float> _dwell = new Dictionary<ZoneId, float>();
        readonly Dictionary<ZoneId, float> _purge = new Dictionary<ZoneId, float>();

        public SpreadingFault(float spreadInterval, float purgeDuration)
        {
            _spreadInterval = spreadInterval;
            _purgeDuration = purgeDuration;
        }

        public bool IsFaulted(ZoneId z) => _faulted.Contains(z);
        public int FaultedCount => _faulted.Count;
        public bool IsExtinguished => _faulted.Count == 0;

        public void Seed(ZoneId z)
        {
            if (_faulted.Add(z)) { _dwell[z] = 0f; _purge[z] = 0f; }
        }

        public void Tick(ShipMap map, float dt)
        {
            var toInfect = new List<ZoneId>();
            foreach (var z in new List<ZoneId>(_faulted))
            {
                _dwell[z] += dt;
                if (_dwell[z] >= _spreadInterval)
                {
                    _dwell[z] = 0f;
                    foreach (var nb in map.Neighbors(z))
                        if (!_faulted.Contains(nb)) { toInfect.Add(nb); break; }
                }
            }
            foreach (var z in toInfect) Seed(z);
        }

        public void PurgeTick(ZoneId z, float dt)
        {
            if (!_faulted.Contains(z)) return;
            _purge[z] = (_purge.TryGetValue(z, out var p) ? p : 0f) + dt;
            if (_purge[z] >= _purgeDuration) Clear(z);
        }

        void Clear(ZoneId z)
        {
            _faulted.Remove(z);
            _dwell.Remove(z);
            _purge.Remove(z);
        }
    }
}
