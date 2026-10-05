using System;
using System.Collections;
using System.Collections.Generic;

namespace Ship.Systems
{
    /// The ship's systems keyed by id. Looking up an id that isn't registered throws — a missing
    /// system is a wiring bug, never a silent fallback. Enumerates in registration order.
    public sealed class ShipSystems : IEnumerable<ShipSystem>
    {
        readonly List<ShipSystem> _ordered = new List<ShipSystem>();
        readonly Dictionary<ShipSystemId, ShipSystem> _byId = new Dictionary<ShipSystemId, ShipSystem>();

        public ShipSystems(IEnumerable<ShipSystem> systems)
        {
            if (systems == null) throw new ArgumentNullException(nameof(systems));
            foreach (var s in systems)
            {
                if (s == null) throw new ArgumentException("Null system in registry.", nameof(systems));
                if (_byId.ContainsKey(s.Id)) throw new ArgumentException($"Duplicate system id {s.Id}.", nameof(systems));
                _byId.Add(s.Id, s);
                _ordered.Add(s);
            }
        }

        public int Count => _ordered.Count;

        public ShipSystem this[ShipSystemId id] =>
            _byId.TryGetValue(id, out var s) ? s : throw new KeyNotFoundException($"No system registered for {id}.");

        public bool TryGet(ShipSystemId id, out ShipSystem system) => _byId.TryGetValue(id, out system);
        public bool Contains(ShipSystemId id) => _byId.ContainsKey(id);

        public IEnumerator<ShipSystem> GetEnumerator() => _ordered.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
