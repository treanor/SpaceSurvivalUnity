using System.Collections.Generic;
using UnityEngine;
using Ship.Player;
using Ship.Player.EditorTools;

namespace Ship.Levels.EditorTools
{
    /// The ship's outer hull, in greybox: an eight-sided shell lofted through a list of cross-sections
    /// from stern to bow, with engines, radiators, frames and a bridge tower. It is drawn first and the
    /// interior is fitted to it afterwards, so for now the interior may poke through.
    public static class ShipHull
    {
        /// One cross-section: an octagon (a box with its corners cut) centred on (X, Y) at Z.
        public readonly struct Station
        {
            public readonly float Z, HalfWidth, HalfHeight, Chamfer, X, Y;
            public Station(float z, float halfWidth, float halfHeight, float chamfer, float y = CentreY, float x = 0f)
            { Z = z; HalfWidth = halfWidth; HalfHeight = halfHeight; Chamfer = chamfer; X = x; Y = y; }

            public Vector3[] Ring()
            {
                float w = HalfWidth, h = HalfHeight, c = Chamfer;
                return new[]
                {
                    new Vector3(X + (w - c), Y + h, Z), new Vector3(X - (w - c), Y + h, Z),   // top
                    new Vector3(X - w, Y + (h - c), Z), new Vector3(X - w, Y - (h - c), Z),   // port side
                    new Vector3(X - (w - c), Y - h, Z), new Vector3(X + (w - c), Y - h, Z),   // bottom
                    new Vector3(X + w, Y - (h - c), Z), new Vector3(X + w, Y + (h - c), Z),   // starboard side
                };
            }
        }

        /// The flat parts of the hull an opening can be cut through.
        public enum Surface { Port, Starboard, Top, TowerPort, TowerStarboard, TowerFore, TowerTop }

        /// A rectangular opening in the hull: an airlock door, a cargo door, a breach, a window, a lift.
        /// Its area is in ship coordinates: (z, y) on the flanks and the tower's sides, (z, x) on the top,
        /// (x, y) on the tower's forward face.
        public readonly struct Opening
        {
            public readonly Surface Surface;
            public readonly Rect Area;
            public Opening(Surface surface, float uMin, float uMax, float vMin, float vMax)
            { Surface = surface; Area = Rect.MinMaxRect(uMin, vMin, uMax, vMax); }
            public Opening(bool port, float zMin, float zMax, float yMin, float yMax)
                : this(port ? Surface.Port : Surface.Starboard, zMin, zMax, yMin, yMax) { }
        }

        // The bridge tower: a box standing on the command collar, holding the bridge.
        public const float TowerHalfWidth = 21f, TowerBase = 31f, TowerTop = 38.5f, TowerAft = 303f, TowerFore = 337f;

        public const float CentreY = 8f;     // the hull's centreline height; the main deck is at -3
        public const float Thickness = 1.5f; // compartments are built flush to its inside face
        static readonly string[] Facets = { "top", "top port", "port", "bottom port", "bottom", "bottom starboard", "starboard", "top starboard" };

        /// Stern to bow. Two stations close together make a shoulder between sections.
        static readonly Station[] MainHull =
        {
            new Station(-402f, 44f, 30f, 14f),   // engine block, aft face
            new Station(-392f, 52f, 36f, 14f),
            new Station(-322f, 52f, 36f, 14f),
            new Station(-310f, 36f, 24f, 10f),   // engineering waist, where the radiators are
            new Station(-222f, 36f, 24f, 10f),
            new Station(-208f, 64f, MidHalfHeight, 16f, MidY),   // midbody: holds, cryo, hydroponics
            new Station(212f, 64f, MidHalfHeight, 16f, MidY),
            new Station(226f, 34f, 22f, 9f),     // neck: habitat
            new Station(292f, 34f, 22f, 9f),
            new Station(300f, 38f, 23f, 10f),    // command collar
            new Station(340f, 38f, 23f, 10f),
            new Station(382f, 14f, 9f, 4f, 4f),  // prow
        };

        const float MidbodyAft = -208f, MidbodyFore = 212f, FrameSpacing = 35f;
        // The midbody is deeper than the rest: it has to hold the lower decks under midships.
        const float MidY = 2f, MidHalfHeight = 38f;

        public static Transform Build(Transform parent, IReadOnlyList<Opening> openings = null)
        {
            _openings = openings ?? new Opening[0];
            var hull = new GameObject("Hull").transform;
            hull.SetParent(parent, false);
            Greybox.Mark(hull, GreyboxKind.Hull, "the ship's outer hull");
            Material plating = Greybox.Mat("Dark_Gray_Prototype"), frames = Greybox.Mat("Gray_Prototype"),
                hot = Greybox.Mat("Orange_Prototype"), pale = Greybox.Mat("Light_Gray_Prototype"), glass = Greybox.Mat("Blue_Prototype");

            // The shell, with the long midbody cut into bays by frames.
            var shell = Group("Shell", hull);
            var stations = new List<Station>();
            foreach (var s in MainHull)
            {
                if (stations.Count > 0 && Mathf.Approximately(stations[stations.Count - 1].Z, MidbodyAft) && Mathf.Approximately(s.Z, MidbodyFore))
                    for (float z = MidbodyAft + FrameSpacing; z < MidbodyFore - 1f; z += FrameSpacing)
                        stations.Add(new Station(z, s.HalfWidth, s.HalfHeight, s.Chamfer, s.Y));
                stations.Add(s);
            }
            Loft("Hull", shell, stations, plating, true, true, Thickness, true);

            var frameGroup = Group("Frames", hull);
            for (float z = MidbodyAft; z <= MidbodyFore + 1f; z += FrameSpacing)
                Loft("Frame", frameGroup, new[] { new Station(z - 1.2f, 66f, MidHalfHeight + 2f, 16.8f, MidY), new Station(z + 1.2f, 66f, MidHalfHeight + 2f, 16.8f, MidY) }, frames, false, false, 2.6f);
            Loft("Waist collar aft", frameGroup, new[] { new Station(-309f, 38f, 26f, 10.8f), new Station(-305f, 38f, 26f, 10.8f) }, frames, false, false, 2.6f);
            Loft("Waist collar fore", frameGroup, new[] { new Station(-227f, 38f, 26f, 10.8f), new Station(-223f, 38f, 26f, 10.8f) }, frames, false, false, 2.6f);
            Loft("Neck collar", frameGroup, new[] { new Station(257f, 36f, 24f, 9.8f), new Station(261f, 36f, 24f, 9.8f) }, frames, false, false, 2.6f);

            // Engines: one large bell on the centreline and four around it.
            var engines = Group("Engines", hull);
            Bell(engines, 0f, CentreY, 13f, 20f, hot);
            foreach (float x in new[] { -30f, 30f })
                foreach (float y in new[] { CentreY - 18f, CentreY + 18f })
                    Bell(engines, x, y, 8f, 13f, hot);

            // Radiators: four big panels standing off the engineering waist.
            var radiators = Group("Radiators", hull);
            foreach (float side in new[] { -1f, 1f })
                foreach (float up in new[] { -1f, 1f })
                {
                    var centre = new Vector3(side * 78f, CentreY + up * 22f, -266f);
                    Greybox.Box("Radiator", radiators, centre, new Vector3(80f, 1.2f, 70f), hot, new Vector3(0f, 0f, side * up * 22f), GreyboxKind.Hull, "radiator panel");
                    Greybox.Box("Radiator boom", radiators, new Vector3(side * 42f, CentreY + up * 8f, -266f), new Vector3(16f, 2f, 3f), frames, new Vector3(0f, 0f, side * up * 22f), GreyboxKind.Hull, "radiator boom");
                }

            foreach (float side in new[] { -1f, 1f })
                foreach (float up in new[] { -1f, 1f })
                    Greybox.Box("Coolant line", radiators, new Vector3(side * 42f, CentreY + up * 9.4f, -263f), new Vector3(16f, 0.6f, 0.6f), hot,
                        new Vector3(0f, 0f, side * up * 22f), GreyboxKind.Hull, "coolant line from the radiator headers to a panel");

            // Spine, keel and superstructure.
            var upper = Group("Superstructure", hull);
            Greybox.Box("Dorsal spine", upper, new Vector3(0f, MidY + MidHalfHeight + 1.5f, 2f), new Vector3(14f, 5f, 412f), frames, default, GreyboxKind.Hull, "dorsal service spine");
            Greybox.Box("Ventral keel", upper, new Vector3(0f, MidY - MidHalfHeight - 2f, 2f), new Vector3(9f, 6f, 380f), frames, default, GreyboxKind.Hull, "ventral keel");
            Tower(upper, plating, glass);
            Greybox.Box("Sensor mast", upper, new Vector3(0f, CentreY + 38f, 306f), new Vector3(1.2f, 16f, 1.2f), frames, default, GreyboxKind.Hull, "sensor mast");
            Greybox.Box("Comms dish", upper, new Vector3(0f, CentreY + 46f, 306f), new Vector3(16f, 1f, 16f), pale, new Vector3(35f, 0f, 0f), GreyboxKind.Hull, "comms dish");
            Greybox.Box("Debris shield", upper, new Vector3(0f, 4f, 384f), new Vector3(36f, 26f, 1.5f), frames, default, GreyboxKind.Hull, "bow debris shield");
            Greybox.Box("Bow probe", upper, new Vector3(0f, 4f, 402f), new Vector3(1.2f, 1.2f, 40f), frames, default, GreyboxKind.Hull, "bow sensor probe");

            // The lander hangar's roof doors, shut: two rows either side of the spine over bays 2 to 5.
            for (int bay = 2; bay <= 5; bay++)
                foreach (float x in new[] { -27f, 27f })
                    Greybox.Box("Hangar roof door", upper, new Vector3(x, MidY + MidHalfHeight + 0.2f, MidbodyAft + FrameSpacing * (bay + 0.5f)),
                        new Vector3(34f, 0.5f, 28f), pale, default, GreyboxKind.Hull, "lander hangar roof door");

            // The starboard cargo door, shut. The port one stands open: it is a real opening in the hull.
            Greybox.Box("Cargo door starboard", upper, new Vector3(64.2f, 7f, -155.5f), new Vector3(1f, 16f, 29f), pale, default, GreyboxKind.Hull, "outer cargo door");
            return hull;
        }

        /// A flank or top plate that an opening passes through is built as the pieces around the opening.
        /// Only flat, axis-aligned plates can be cut; returns false if this one isn't, or has no openings.
        static bool CutFacet(string name, Transform parent, Vector3[] quad, int facet, Vector3 outward, float thickness, Material mat)
        {
            float zMin = Mathf.Min(quad[0].z, quad[2].z), zMax = Mathf.Max(quad[0].z, quad[2].z);
            if (facet == 2 || facet == 6)
            {
                float x = quad[0].x;
                foreach (var q in quad) if (Mathf.Abs(q.x - x) > 0.01f) return false;
                return CutPlate(name, parent, facet == 2 ? Surface.Port : Surface.Starboard, (u, v) => new Vector3(x, v, u),
                    zMin, zMax, Mathf.Min(quad[0].y, quad[1].y), Mathf.Max(quad[0].y, quad[1].y), outward, thickness, mat, false);
            }
            if (facet == 0)
            {
                float y = quad[0].y;
                foreach (var q in quad) if (Mathf.Abs(q.y - y) > 0.01f) return false;
                if (Mathf.Abs(quad[0].x - quad[3].x) > 0.01f || Mathf.Abs(quad[1].x - quad[2].x) > 0.01f) return false;
                return CutPlate(name, parent, Surface.Top, (u, v) => new Vector3(v, y, u),
                    zMin, zMax, Mathf.Min(quad[0].x, quad[1].x), Mathf.Max(quad[0].x, quad[1].x), outward, thickness, mat, false);
            }
            return false;
        }

        /// Builds a flat rectangular plate as the pieces left around this surface's openings. With no
        /// openings it builds nothing and returns false, unless always is set (then: one whole plate).
        static bool CutPlate(string name, Transform parent, Surface surface, System.Func<float, float, Vector3> at,
            float uMin, float uMax, float vMin, float vMax, Vector3 outward, float thickness, Material mat, bool always)
        {
            var holes = new List<Rect>();
            foreach (var o in _openings)
                if (o.Surface == surface && o.Area.xMax > uMin && o.Area.xMin < uMax && o.Area.yMax > vMin && o.Area.yMin < vMax)
                    holes.Add(Rect.MinMaxRect(Mathf.Max(o.Area.xMin, uMin), Mathf.Max(o.Area.yMin, vMin), Mathf.Min(o.Area.xMax, uMax), Mathf.Min(o.Area.yMax, vMax)));
            if (holes.Count == 0 && !always) return false;

            var us = new List<float> { uMin, uMax };
            var vs = new List<float> { vMin, vMax };
            foreach (var r in holes) { us.Add(r.xMin); us.Add(r.xMax); vs.Add(r.yMin); vs.Add(r.yMax); }
            us.Sort(); vs.Sort();
            int n = 0;
            for (int ui = 0; ui + 1 < us.Count; ui++)
            {
                if (us[ui + 1] - us[ui] < 0.01f) continue;
                float uMid = (us[ui] + us[ui + 1]) / 2f;
                int runStart = -1;
                for (int vi = 0; vi < vs.Count; vi++)
                {
                    bool last = vi + 1 >= vs.Count;
                    if (!last && vs[vi + 1] - vs[vi] < 0.01f) continue;
                    bool solid = !last && !holes.Exists(r => r.Contains(new Vector2(uMid, (vs[vi] + vs[vi + 1]) / 2f)));
                    if (solid && runStart < 0) runStart = vi;
                    if (!solid && runStart >= 0)
                    {
                        float v0 = vs[runStart], v1 = vs[vi], u0 = us[ui], u1 = us[ui + 1];
                        Greybox.Plate($"{name} {n++}", parent, new[] { at(u0, v0), at(u0, v1), at(u1, v1), at(u1, v0) }, outward, thickness, mat, GreyboxKind.Hull, "hull plating");
                        runStart = -1;
                    }
                }
            }
            return true;
        }

        /// The bridge tower's shell: five flat faces, cut for the bridge window and the breach.
        static void Tower(Transform parent, Material plating, Material trim)
        {
            float w = TowerHalfWidth, y0 = TowerBase - 1f, y1 = TowerTop, z0 = TowerAft, z1 = TowerFore;
            CutPlate("Bridge tower top", parent, Surface.TowerTop, (u, v) => new Vector3(v, y1, u), z0, z1, -w, w, Vector3.up, Thickness, plating, true);
            CutPlate("Bridge tower port", parent, Surface.TowerPort, (u, v) => new Vector3(-w, v, u), z0, z1, y0, y1, Vector3.left, Thickness, plating, true);
            CutPlate("Bridge tower starboard", parent, Surface.TowerStarboard, (u, v) => new Vector3(w, v, u), z0, z1, y0, y1, Vector3.right, Thickness, plating, true);
            CutPlate("Bridge tower aft", parent, Surface.TowerTop, (u, v) => new Vector3(u, v, z0), -w, w, y0, y1, Vector3.back, Thickness, plating, true);
            CutPlate("Bridge tower fore", parent, Surface.TowerFore, (u, v) => new Vector3(u, v, z1), -w, w, y0, y1, Vector3.forward, Thickness, plating, true);
            foreach (var o in _openings)
            {
                if (o.Surface != Surface.TowerFore) continue;
                Greybox.Box("Bridge window sill", parent, new Vector3(o.Area.center.x, o.Area.yMin - 0.3f, z1 + 0.2f), new Vector3(o.Area.width + 1f, 0.6f, 0.6f), trim, default, GreyboxKind.Hull, "bridge window frame");
                Greybox.Box("Bridge window head", parent, new Vector3(o.Area.center.x, o.Area.yMax + 0.3f, z1 + 0.2f), new Vector3(o.Area.width + 1f, 0.6f, 0.6f), trim, default, GreyboxKind.Hull, "bridge window frame");
                for (int i = 1; i < 4; i++)
                    Greybox.Box("Bridge window mullion", parent, new Vector3(o.Area.xMin + o.Area.width * i / 4f, o.Area.center.y, z1 - Thickness / 2f),
                        new Vector3(0.3f, o.Area.height, 0.3f), trim, default, GreyboxKind.Hull, "bridge window frame");
            }
        }

        /// True if a box (a compartment with its walls) lies wholly inside the hull's inner face.
        public static bool Holds(Vector3 min, Vector3 max)
        {
            var zs = new List<float> { min.z, max.z };
            foreach (var s in MainHull) if (s.Z > min.z && s.Z < max.z) zs.Add(s.Z);
            foreach (float z in zs)
                foreach (float x in new[] { min.x, max.x })
                    foreach (float y in new[] { min.y, max.y })
                        if (!Inside(x, y, z)) return false;
            return true;
        }

        static bool Inside(float x, float y, float z)
        {
            const float slack = 0.01f;
            if (z >= TowerAft + Thickness - slack && z <= TowerFore - Thickness + slack && Mathf.Abs(x) <= TowerHalfWidth - Thickness + slack
                && y >= TowerBase - Thickness - slack && y <= TowerTop - Thickness + slack) return true;
            for (int i = 0; i + 1 < MainHull.Length; i++)
            {
                Station a = MainHull[i], b = MainHull[i + 1];
                if (z < a.Z || z > b.Z) continue;
                float t = Mathf.InverseLerp(a.Z, b.Z, z);
                float w = Mathf.Lerp(a.HalfWidth, b.HalfWidth, t), h = Mathf.Lerp(a.HalfHeight, b.HalfHeight, t), c = Mathf.Lerp(a.Chamfer, b.Chamfer, t);
                float dx = Mathf.Abs(x - Mathf.Lerp(a.X, b.X, t)), dy = Mathf.Abs(y - Mathf.Lerp(a.Y, b.Y, t));
                if (dx <= w - Thickness + slack && dy <= h - Thickness + slack && dx + dy <= w + h - c - Thickness * 1.4143f + slack) return true;
            }
            return false;
        }

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static void Bell(Transform parent, float x, float y, float throat, float mouth, Material mat)
            => Loft("Engine bell", parent, new[]
            {
                new Station(-440f, mouth, mouth, mouth * 0.4f, y, x),
                new Station(-402f, throat, throat, throat * 0.4f, y, x),
            }, mat, false, true, 1f);

        /// Plates between each pair of cross-sections, and optionally a flat cap at either end.
        static IReadOnlyList<Opening> _openings = new Opening[0];

        static void Loft(string name, Transform parent, IReadOnlyList<Station> stations, Material mat, bool capAft, bool capFore,
            float thickness = Thickness, bool cutOpenings = false)
        {
            for (int s = 0; s + 1 < stations.Count; s++)
            {
                Vector3[] a = stations[s].Ring(), b = stations[s + 1].Ring();
                var axis = new Vector3((stations[s].X + stations[s + 1].X) / 2f, (stations[s].Y + stations[s + 1].Y) / 2f, (stations[s].Z + stations[s + 1].Z) / 2f);
                for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) % 8;
                    var quad = new[] { a[i], a[j], b[j], b[i] };
                    var mid = (a[i] + a[j] + b[j] + b[i]) / 4f;
                    string plateName = $"{name} {stations[s].Z:0} {Facets[i]}";
                    if (cutOpenings && CutFacet(plateName, parent, quad, i, mid - axis, thickness, mat)) continue;
                    Greybox.Plate(plateName, parent, quad, mid - axis, thickness, mat, GreyboxKind.Hull, "hull plating");
                }
            }
            if (capAft) Greybox.Plate(name + " aft cap", parent, stations[0].Ring(), Vector3.back, thickness, mat, GreyboxKind.Hull, "hull plating");
            if (capFore) Greybox.Plate(name + " fore cap", parent, stations[stations.Count - 1].Ring(), Vector3.forward, thickness, mat, GreyboxKind.Hull, "hull plating");
        }
    }
}
