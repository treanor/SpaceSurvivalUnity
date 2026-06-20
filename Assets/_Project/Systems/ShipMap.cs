using System.Collections.Generic;

namespace Ship.Systems
{
    /// Static topology: which zones border which, and which system each houses.
    public sealed class ShipMap
    {
        readonly Dictionary<ZoneId, List<ZoneId>> _neighbors;
        readonly Dictionary<ZoneId, ShipSystemId?> _systemAt;

        public ShipMap(Dictionary<ZoneId, List<ZoneId>> neighbors, Dictionary<ZoneId, ShipSystemId?> systemAt)
        {
            _neighbors = neighbors;
            _systemAt = systemAt;
        }

        public IReadOnlyList<ZoneId> Neighbors(ZoneId z) =>
            _neighbors.TryGetValue(z, out var list) ? list : (IReadOnlyList<ZoneId>)System.Array.Empty<ZoneId>();

        public bool AreAdjacent(ZoneId a, ZoneId b) =>
            _neighbors.TryGetValue(a, out var list) && list.Contains(b);

        public ShipSystemId? SystemAt(ZoneId z) =>
            _systemAt.TryGetValue(z, out var s) ? s : null;

        public IEnumerable<ZoneId> AllZones => _neighbors.Keys;

        public static ShipMap Default()
        {
            var n = new Dictionary<ZoneId, List<ZoneId>>
            {
                { ZoneId.Reactor,     new List<ZoneId> { ZoneId.Corridor } },
                { ZoneId.Corridor,    new List<ZoneId> { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay } },
                { ZoneId.LifeSupport, new List<ZoneId> { ZoneId.Corridor } },
                { ZoneId.CryoBay,     new List<ZoneId> { ZoneId.Corridor } },
            };
            var s = new Dictionary<ZoneId, ShipSystemId?>
            {
                { ZoneId.Reactor,     ShipSystemId.Reactor },
                { ZoneId.Corridor,    null },
                { ZoneId.LifeSupport, ShipSystemId.LifeSupport },
                { ZoneId.CryoBay,     null },
            };
            return new ShipMap(n, s);
        }
    }
}
