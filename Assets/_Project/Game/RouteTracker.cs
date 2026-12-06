using System.Collections.Generic;
using UnityEngine;

namespace Ship
{
    /// Follows one traveller along an ordered list of stops and says which stop to head for next.
    /// It starts at the stop nearest the traveller, moves on when they come within reach of the
    /// current stop (or any later one, if they took a short cut) or get past it, and never goes back.
    /// A held stop is one with something to do there: the route can't start beyond it, skip it, or
    /// leave it until it is released. The last stop stays current: the objective decides when the
    /// route is over.
    public sealed class RouteTracker
    {
        readonly IReadOnlyList<Vector3> _stops;
        readonly bool[] _held;
        readonly float _reachSquared;

        public int Index { get; private set; }
        public bool HasStops => _stops.Count > 0;
        public Vector3 Current => _stops[Index];

        public RouteTracker(IReadOnlyList<Vector3> stops, float reachRadius, Vector3 from, IReadOnlyList<bool> held = null)
        {
            _stops = stops ?? new Vector3[0];
            _held = new bool[_stops.Count];
            for (int i = 0; held != null && i < _held.Length && i < held.Count; i++) _held[i] = held[i];
            _reachSquared = reachRadius * reachRadius;
            float best = float.PositiveInfinity;
            int limit = Limit();
            for (int i = 0; i <= limit; i++)
            {
                float d = (_stops[i] - from).sqrMagnitude;
                if (d < best) { best = d; Index = i; }
            }
            Advance(from);
        }

        public void Advance(Vector3 position)
        {
            for (int i = Limit(); i >= Index; i--)
            {
                if ((_stops[i] - position).sqrMagnitude > _reachSquared) continue;
                Index = _held[i] ? i : Mathf.Min(i + 1, _stops.Count - 1);
                return;
            }
            // Passed the current stop without touching it: already closer to the next one than this stop is.
            while (Index < _stops.Count - 1 && !_held[Index]
                && (_stops[Index + 1] - position).sqrMagnitude < (_stops[Index + 1] - _stops[Index]).sqrMagnitude)
                Index++;
        }

        /// What was to be done at a stop is done (whether or not the route had got there yet).
        public void Release(int stop)
        {
            if (stop < 0 || stop >= _held.Length || !_held[stop]) return;
            _held[stop] = false;
            if (stop == Index) Index = Mathf.Min(Index + 1, _stops.Count - 1);
        }

        // The furthest stop the route may be at right now: the first held stop from here on, or the end.
        int Limit()
        {
            for (int i = Index; i < _stops.Count; i++) if (_held[i]) return i;
            return _stops.Count - 1;
        }
    }
}
