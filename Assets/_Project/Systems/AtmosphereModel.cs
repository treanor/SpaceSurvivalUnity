using System.Collections.Generic;

namespace Ship.Systems
{
    /// Per-zone two-gas atmosphere. Life Support output is split across the zones the
    /// player chooses to MAINTAIN; each maintained zone gets a share that generates O2
    /// and scrubs CO2. Unmaintained zones lose O2 and build CO2. A zone is breathable
    /// only when O2 is strictly above the O2 threshold AND CO2 is strictly below the
    /// toxic threshold. O2/CO2 are accumulated in double to avoid float32 drift over
    /// many ticks; accessors return float. No Unity dependency.
    public sealed class AtmosphereModel
    {
        readonly ZoneId[] _zones;
        // Internal accumulation in double to avoid float32 drift over many ticks.
        readonly Dictionary<ZoneId, double> _o2 = new Dictionary<ZoneId, double>();
        readonly Dictionary<ZoneId, double> _co2 = new Dictionary<ZoneId, double>();
        readonly Dictionary<ZoneId, bool> _maintain = new Dictionary<ZoneId, bool>();

        readonly float _o2GenPerOutput, _scrubPerOutput, _o2ConsumptionPerZone, _co2ProductionPerZone;
        readonly float _o2Threshold, _co2ToxicThreshold, _reserveRefillRate, _reserveFloodAmount;

        public float O2Reserve { get; private set; }
        public IReadOnlyList<ZoneId> Zones => _zones;

        public AtmosphereModel(IReadOnlyList<ZoneId> zones,
            float o2GenPerOutput, float scrubPerOutput, float o2ConsumptionPerZone, float co2ProductionPerZone,
            float o2Threshold, float co2ToxicThreshold, float reserveRefillRate, float reserveFloodAmount,
            float startingReserve = 1f)
        {
            _zones = new ZoneId[zones.Count];
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                _zones[i] = z;
                _o2[z] = 1.0; _co2[z] = 0.0; _maintain[z] = true;
            }
            _o2GenPerOutput = o2GenPerOutput;
            _scrubPerOutput = scrubPerOutput;
            _o2ConsumptionPerZone = o2ConsumptionPerZone;
            _co2ProductionPerZone = co2ProductionPerZone;
            _o2Threshold = o2Threshold;
            _co2ToxicThreshold = co2ToxicThreshold;
            _reserveRefillRate = reserveRefillRate;
            _reserveFloodAmount = reserveFloodAmount;
            O2Reserve = Clamp01(startingReserve);
        }

        public float O2(ZoneId z) => (float)(_o2.TryGetValue(z, out var v) ? v : 0.0);
        public float CO2(ZoneId z) => (float)(_co2.TryGetValue(z, out var v) ? v : 1.0);
        // A zone is breathable when O2 >= threshold AND CO2 <= threshold (boundary belongs to "safe").
        public bool Breathable(ZoneId z) => O2(z) >= _o2Threshold && CO2(z) <= _co2ToxicThreshold;
        public bool IsMaintained(ZoneId z) => _maintain.TryGetValue(z, out var v) && v;
        public void SetMaintained(ZoneId z, bool on) { if (_maintain.ContainsKey(z)) _maintain[z] = on; }

        public void Tick(float lifeSupportOutput, float dt)
        {
            int maintainedCount = 0;
            for (int i = 0; i < _zones.Length; i++) if (_maintain[_zones[i]]) maintainedCount++;
            float share = maintainedCount > 0 ? lifeSupportOutput / maintainedCount : 0f;

            for (int i = 0; i < _zones.Length; i++)
            {
                var z = _zones[i];
                bool m = _maintain[z];
                float o2In = m ? share * _o2GenPerOutput : 0f;
                float scrubIn = m ? share * _scrubPerOutput : 0f;
                _o2[z] = Clamp01d(_o2[z] + (o2In - _o2ConsumptionPerZone) * (double)dt);
                _co2[z] = Clamp01d(_co2[z] + (_co2ProductionPerZone - scrubIn) * (double)dt);
            }

            if (lifeSupportOutput > 0f)
                O2Reserve = Clamp01(O2Reserve + _reserveRefillRate * dt);
        }

        /// Decompress a zone: its air is gone at once (a breach, or a section never repressurised).
        public void Vent(ZoneId z)
        {
            if (!_o2.ContainsKey(z)) return;
            _o2[z] = 0.0;
            _co2[z] = 0.0;
        }

        /// Let the ship choose which zones to maintain: as many as the output can keep GAINING air
        /// (each by at least minNetGainPerZone per second), taken in priority order. The first zone is
        /// always maintained, even when the output can't sustain it. Zones not listed are not maintained.
        public void RouteByPriority(IReadOnlyList<ZoneId> priority, float lifeSupportOutput, float minNetGainPerZone)
        {
            if (priority == null || priority.Count == 0) return;
            int count = 1;
            for (int n = priority.Count; n > 1; n--)
            {
                if (lifeSupportOutput / n * _o2GenPerOutput - _o2ConsumptionPerZone >= minNetGainPerZone) { count = n; break; }
            }
            for (int i = 0; i < _zones.Length; i++) _maintain[_zones[i]] = false;
            for (int i = 0; i < count; i++)
                if (_maintain.ContainsKey(priority[i])) _maintain[priority[i]] = true;
        }

        public void FloodZone(ZoneId z)
        {
            if (!_o2.ContainsKey(z)) return;
            float amt = O2Reserve < _reserveFloodAmount ? O2Reserve : _reserveFloodAmount;
            _o2[z] = Clamp01d(_o2[z] + amt);
            O2Reserve -= amt;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static double Clamp01d(double v) => v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
    }
}
