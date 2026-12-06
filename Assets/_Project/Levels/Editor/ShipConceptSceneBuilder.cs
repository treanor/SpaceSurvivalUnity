using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ship.Player;
using Ship.Player.EditorTools;

namespace Ship.Levels.EditorTools
{
    /// Builds a walk-around greybox of the redesigned ship, to judge its layout on foot. It follows the
    /// deck plans: the big spaces first (four sleeper bays, the holds, the lander hangar, the engine room
    /// and reactor hall), then the rooms that serve them packed round on numbered decks, with a passage
    /// port and starboard, stairs at each bulkhead and a tram tube along the main deck. No gameplay, no
    /// air clock: gravity is on and everything is lit. Stern is z = 0, bow is +z, port is -x. Deck 4 is
    /// the main deck (floor y = 0); deck 1 is the top and deck 7 the bottom, 5 m apart.
    public static class ShipConceptSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/ShipConcept.unity";
        public static string BuildStamp = "", Report = "";

        const float W = Greybox.Wall;
        const float Z = 320f; // where the forward hull starts: its plan is drawn from its own aft end
        static float F(int deck) => (4 - deck) * 5f; // a deck's floor; rooms are 4 m high

        sealed class Room
        {
            public string Name, Label, Group;
            public Vector3 Min, Max;
            public Material Mat;
            public bool NoSign;         // no floating label (it would hang in the way)
            public float? ShellFloor;   // for a box shell: ignore the part of this room below this height
            public Transform Built;
            public readonly List<Opening> Openings = new List<Opening>();
            public Vector3 Centre => (Min + Max) / 2f;
            public Vector3 Size => Max - Min;
        }

        struct Crossing { public int Axis; public float U, V, Wd, Ht; public Room Lo, Hi; }
        struct Hole { public string Group; public Face Face; public float U0, U1, V0, V1; }

        static readonly List<Room> _rooms = new List<Room>();
        static readonly List<Room> _stairs = new List<Room>();
        static readonly HashSet<Room> _reversed = new HashSet<Room>();
        static readonly List<Crossing> _crossings = new List<Crossing>();
        static readonly List<Hole> _holes = new List<Hole>();
        static Transform _world;

        static Room R(string name, string group, float x0, float x1, float y0, float y1, float z0, float z1, Material mat, string label = null)
        {
            var room = new Room { Name = name, Group = group, Mat = mat, Label = label ?? name.ToUpperInvariant(), Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1) };
            _rooms.Add(room);
            return room;
        }

        /// The same room on the port (-1) or starboard (+1) side: inboard and outboard are distances from the centreline.
        static Room Side(string name, string group, float side, float inboard, float outboard, float y0, float y1, float z0, float z1, Material mat, string label = null)
            => side > 0f ? R(name, group, inboard, outboard, y0, y1, z0, z1, mat, label) : R(name, group, -outboard, -inboard, y0, y1, z0, z1, mat, label);

        /// A room given by its outline on the deck plan, where neighbours share a line: the walls sit on
        /// the lines, so the interior is half a metre in from each. It runs from the floor of its bottom
        /// deck to the ceiling of its top deck.
        static Room P(string name, string group, float x0, float x1, int top, int bottom, float z0, float z1, Material mat, string label = null)
            => R(name, group, x0 + W, x1 - W, F(bottom), F(top) + 4f, z0 + W, z1 - W, mat, label);

        static Room PS(string name, string group, float side, float inboard, float outboard, int top, int bottom, float z0, float z1, Material mat, string label = null)
            => side > 0f ? P(name, group, inboard, outboard, top, bottom, z0, z1, mat, label) : P(name, group, -outboard, -inboard, top, bottom, z0, z1, mat, label);

        /// A stairwell: a ramp up one deck (5 m) in a well 13 m long and two decks tall. It rises toward
        /// the bow, or toward the stern when reversed.
        static Room Stair(string name, string group, float x0, float x1, float lowFloor, float z0, Material mat, bool reverse = false)
        {
            var stair = R(name, group, x0, x1, lowFloor, lowFloor + 9f, z0, z0 + 13f, mat, "STAIRS");
            _stairs.Add(stair);
            if (reverse) _reversed.Add(stair);
            return stair;
        }

        /// A stair core beside a fore-aft passage, from the top deck down to the bottom one. Flights
        /// alternate sides of the passage (outboard, then inboard and reversed), so each flight ends
        /// opposite the start of the next: a switchback stair. Plan x is the inboard edge of each well.
        static void Stairs(string name, string group, float side, float outboardWell, float inboardWell, float z0, int top, int bottom, Room[] passage, Material mat)
        {
            for (int d = top; d < bottom; d++)
            {
                bool outboard = d % 2 == 1;
                float edge = outboard ? outboardWell : inboardWell;
                float x0 = side > 0f ? edge + W : -(edge + 4f) + W;
                var well = Stair(name + " " + d + "-" + (d + 1), group, x0, x0 + 3f, F(d + 1), z0 + W, mat, !outboard);
                Connect(well, passage[d + 1], 1.8f, 3f, well.Min.z + (outboard ? 1f : 12f));
                Connect(well, passage[d], 1.8f, 3f, well.Min.z + (outboard ? 12f : 1f));
            }
        }

        /// Cuts a doorway between two rooms that share a wall (interiors two wall thicknesses apart).
        /// 'along' places the door's centre along the wall's first axis (z for side walls, x otherwise).
        /// A sill lifts the opening off the floor: a window, not a door.
        static void Connect(Room a, Room b, float width = 3f, float height = 3f, float? along = null, float sill = 0f)
        {
            for (int k = 0; k < 3; k++)
            {
                Room lo, hi;
                if (Mathf.Abs(b.Min[k] - a.Max[k] - 2f * W) < 0.01f) { lo = a; hi = b; }
                else if (Mathf.Abs(a.Min[k] - b.Max[k] - 2f * W) < 0.01f) { lo = b; hi = a; }
                else continue;
                int u = k == 0 ? 2 : 0, v = k == 1 ? 2 : 1;
                Vector3 oMin = Vector3.Max(a.Min, b.Min), oMax = Vector3.Min(a.Max, b.Max);
                float ou = oMax[u] - oMin[u], ov = oMax[v] - oMin[v];
                if (ou < 1.5f || ov < 1.5f) continue;
                float w = Mathf.Min(width, ou - 0.5f), h = Mathf.Min(height, ov - 0.5f - sill);
                float cu = Mathf.Clamp(along ?? (oMin[u] + oMax[u]) / 2f, oMin[u] + w / 2f, oMax[u] - w / 2f);
                float cv = k == 1 ? (oMin[v] + oMax[v]) / 2f : oMin[v] + sill + h / 2f;
                lo.Openings.Add(new Opening((Face)(k * 2 + 1), w, h, cu - lo.Centre[u], cv - lo.Centre[v]));
                hi.Openings.Add(new Opening((Face)(k * 2), w, h, cu - hi.Centre[u], cv - hi.Centre[v]));
                if (lo.Group != hi.Group) _crossings.Add(new Crossing { Axis = k, U = cu, V = cv, Wd = w, Ht = h, Lo = lo, Hi = hi });
                return;
            }
            throw new System.InvalidOperationException($"{a.Name} and {b.Name} don't share a wall; can't connect them.");
        }

        [MenuItem("Ship/Build Ship Concept Scene (walk-around)")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Greybox.DarkAmbient();
            _rooms.Clear(); _stairs.Clear(); _reversed.Clear(); _crossings.Clear(); _holes.Clear();
            _world = new GameObject("Ship (concept)").transform;

            Material hull = Greybox.Mat("Dark_Gray_Prototype"), pale = Greybox.Mat("Light_Gray_Prototype"),
                red = Greybox.Mat("Red_Prototype"), blue = Greybox.Mat("Blue_Prototype"), violet = Greybox.Mat("Violet_Prototype"),
                green = Greybox.Mat("Green_Prototype"), orange = Greybox.Mat("Orange_Prototype"), grey = Greybox.Mat("Gray_Prototype"),
                yellow = Greybox.Mat("Yellow_Prototype"), white = Greybox.Mat("White_Prototype");
            float[] sides = { -1f, 1f };
            string Sd(float s) => s < 0f ? "port" : "starboard";

            // ================= AFT HULL: decks 3 to 7 =================
            // ---- 1 DRIVE: the engine room is one space five decks tall, with a gantry at main-deck level ----
            const string D = "Drive", E = "Engineering";
            var engineRoom = P("Engine room", D, -30, 30, 3, 7, 6, 54, hull);
            var pumps = P("Propellant pumps", D, -24, 24, 7, 7, 54, 62, blue);
            var driveControl = P("Drive control", D, -8, 8, 4, 4, 54, 62, pale);
            var aftCross4 = P("Drive cross passage", E, -34, 34, 4, 4, 62, 66, hull, "DRIVE ACCESS");
            var aftCross7 = P("Drive lower cross passage", E, -24, 24, 7, 7, 62, 66, hull, "DRIVE ACCESS");
            Connect(pumps, engineRoom, 4f, 3f); Connect(pumps, aftCross7, 4f, 3f);
            Connect(driveControl, engineRoom, 3f, 3f); Connect(driveControl, aftCross4);
            foreach (float s in sides)
            {
                var sidePassage = PS("Engine room " + Sd(s) + " passage", D, s, 30, 34, 4, 4, 6, 62, hull, "ENGINE ROOM PASSAGE");
                Connect(sidePassage, engineRoom, 3f, 3f, 16f); Connect(sidePassage, engineRoom, 3f, 3f, 44f);
                Connect(sidePassage, aftCross4);
            }

            // ---- 2 ENGINEERING: the reactor hall in the middle, a passage each side on every deck, plant outboard ----
            var reactorHall = P("Reactor hall", E, -16, 16, 3, 7, 84, 118, red);
            var gravity = P("Gravity plant", E, -12, 12, 4, 4, 66, 84, blue);
            Connect(gravity, aftCross4, 4f, 3f);
            var tubeSpine = R("Tram tube (spine)", null, -2.5f, 2.5f, 0f, 4f, 118.5f, Z - W, hull, "TRAM TUBE");
            Connect(tubeSpine, reactorHall, 4f, 3.5f);
            foreach (float s in sides)
            {
                var passage = new Room[8];
                for (int d = 4; d <= 7; d++) passage[d] = PS("Engineering " + Sd(s) + " passage, deck " + d, E, s, 16, 20, d, d, 66, 130, hull, "ENGINEERING · DECK " + d);
                Stairs("Engineering " + Sd(s) + " stairs", E, s, 20, 12, 68, 4, 7, passage, hull);
                Connect(passage[4], aftCross4); Connect(passage[7], aftCross7);
                Connect(passage[4], reactorHall, 3f, 3f); Connect(passage[7], reactorHall, 3f, 3f);
                var lobby = PS("Engineering station " + Sd(s), E, s, 3, 16, 4, 4, 118, 130, green, "TRAM · ENGINEERING");
                Connect(lobby, tubeSpine, 6f, 3.5f, 124f); Connect(lobby, passage[4]);
                (string, float, float, Material)[] main = s < 0f
                    ? new[] { ("Reactor control", 66f, 82f, pale), ("Switchgear", 82f, 106f, yellow), ("Battery hall", 106f, 130f, yellow) }
                    : new[] { ("Engineering airlock and suits", 66f, 82f, orange), ("Coolant plant", 82f, 106f, blue), ("Engineering workshop", 106f, 130f, grey) };
                foreach (var (name, z0, z1, mat) in main) Connect(PS(name, E, s, 20, 32, 4, 4, z0, z1, mat), passage[4]);
                Connect(PS(s < 0f ? "Coolant pumps" : "Engineering stores", E, s, 20, 32, 7, 7, 82, 130, s < 0f ? blue : grey), passage[7]);
            }

            // ================= FORWARD HULL: decks 1 to 7 =================
            // ---- The main deck's spine: the tram tube on the centreline with a passage each side ----
            const string G = "Cargo", C = "Cryo core", H = "Habitat", M = "Command", T = "Bridge tower";
            var tube = R("Tram tube", G, -2.5f, 2.5f, 0f, 4f, Z + W, Z + 288f - W, hull, "TRAM TUBE");
            Connect(tubeSpine, tube, 4f, 3.5f);
            Room[] inner = new Room[2];
            for (int i = 0; i < 2; i++)
            {
                inner[i] = PS("Main deck " + Sd(sides[i]) + " passage", G, sides[i], 3, 7, 4, 4, Z, Z + 220, hull, "MAIN DECK PASSAGE");
                foreach (float at in new[] { 8f, 134f, 190f }) Connect(inner[i], tube, 6f, 3.5f, Z + at); // tram stops
            }

            // ---- 4 CARGO: holds five decks tall under the lander hangar ----
            var hangar = P("Lander hangar", G, -21, 21, 1, 2, Z + 4, Z + 92, pale);
            var vehicles = P("Vehicle bay", G, -21, 21, 2, 2, Z + 92, Z + 104, grey);
            var hangarAft = P("Hangar aft passage", G, -21, 21, 2, 2, Z, Z + 4, hull, "HANGAR DECK");
            var trunk = R("Service trunk (cargo)", G, -2.5f, 2.5f, F(5), F(5) + 2.5f, Z + W, Z + 104f - W, grey, "SERVICE TRUNK");
            Connect(hangarAft, hangar, 4f, 3f); Connect(hangar, vehicles, 8f, 3.5f);
            var holds = new List<Room>();
            var hangarPassage = new Room[2];
            for (int i = 0; i < 2; i++)
            {
                float s = sides[i];
                var hold1 = PS("Hold 1 " + Sd(s), G, s, 7, 37, 3, 7, Z + 4, Z + 54, grey);
                var hold2 = PS("Hold 2 " + Sd(s), G, s, 7, 37, 3, 7, Z + 54, Z + 104, grey);
                holds.Add(hold1); holds.Add(hold2);
                Connect(hold1, hold2, 6f, 4f);
                Connect(inner[i], hold1, 3f, 3f); Connect(inner[i], hold2, 3f, 3f); // onto each hold's gantry
                hangarPassage[i] = PS("Hangar deck " + Sd(s) + " passage", G, s, 21, 25, 2, 2, Z, Z + 104, hull, "HANGAR DECK");
                Connect(hangarPassage[i], hangarAft); Connect(hangarPassage[i], hangar, 4f, 3f, Z + 30f); Connect(hangarPassage[i], hangar, 4f, 3f, Z + 70f);
                (string, float, float, Material)[] rooms = s < 0f
                    ? new[] { ("Hangar control", 4f, 20f, pale), ("Lander workshop", 20f, 48f, grey), ("Fuel store", 48f, 68f, orange), ("Hangar parts store", 68f, 88f, grey), ("Hangar airlock and suits", 88f, 104f, orange) }
                    : new[] { ("EVA prep", 4f, 20f, orange), ("Colony stores", 20f, 56f, grey), ("Seed vault", 56f, 76f, green), ("Hangar door gear", 76f, 104f, blue) };
                foreach (var (name, z0, z1, mat) in rooms) Connect(PS(name, G, s, 25, 37, 2, 2, Z + z0, Z + z1, mat), hangarPassage[i]);
            }

            // ---- 5 CRYO CORE: four sleeper bays, two above the main deck and two below, each three decks tall ----
            var cryo = new[] { new Room[8], new Room[8] };          // outer passages, by side and deck
            var cross = new[] { new Room[8], new Room[8], new Room[8] }; // aft, mid and fore cross passages, by deck
            float[] crossZ = { 104f, 160f, 216f };
            string[] crossName = { "aft", "mid", "fore" };
            for (int d = 1; d <= 7; d++)
            {
                for (int i = 0; i < 2; i++) cryo[i][d] = PS("Cryo " + Sd(sides[i]) + " passage, deck " + d, C, sides[i], 21, 25, d, d, Z + 104, Z + 220, hull, "CRYO CORE · DECK " + d);
                for (int c = 0; c < 3; c++)
                {
                    if (d == 4)
                    {
                        // On the main deck the tram and its passages run through the middle.
                        for (int i = 0; i < 2; i++)
                        {
                            var half = PS("Cryo " + crossName[c] + " cross passage " + Sd(sides[i]) + ", deck 4", C, sides[i], 7, 21, 4, 4, Z + crossZ[c], Z + crossZ[c] + 4, hull, "CROSS PASSAGE");
                            Connect(half, inner[i]); Connect(half, cryo[i][4]);
                            if (i == 1) cross[c][4] = half;
                        }
                        continue;
                    }
                    cross[c][d] = P("Cryo " + crossName[c] + " cross passage, deck " + d, C, -21, 21, d, d, Z + crossZ[c], Z + crossZ[c] + 4, hull, "CROSS PASSAGE");
                    Connect(cross[c][d], cryo[0][d]); Connect(cross[c][d], cryo[1][d]);
                }
            }
            Connect(cryo[0][2], hangarPassage[0]); Connect(cryo[1][2], hangarPassage[1]);
            Connect(cross[0][2], vehicles, 4f, 3f);
            Connect(cross[0][5], trunk, 2f, 2f);
            Connect(cross[0][7], holds[1], 4f, 3f, -14f); Connect(cross[0][7], holds[3], 4f, 3f, 14f);
            var bays = new List<Room>();
            for (int b = 0; b < 4; b++)
            {
                int top = b < 2 ? 1 : 5, half = b % 2; // A and B above, C and D below; A and C aft
                var bay = P("Sleeper bay " + "ABCD"[b], C, -14, 14, top, top + 2, Z + (half == 0 ? 108 : 164), Z + (half == 0 ? 160 : 216), hull, "SLEEPER BAY " + "ABCD"[b] + " · 1,500");
                bays.Add(bay);
                for (int d = top; d <= top + 2; d++) { Connect(cross[half][d], bay, 3f, 3f); Connect(cross[half + 1][d], bay, 3f, 3f); }
            }
            for (int i = 0; i < 2; i++)
            {
                float s = sides[i];
                Stairs("Cryo aft " + Sd(s) + " stairs", C, s, 25, 17, Z + 110, 1, 7, cryo[i], hull);
                Stairs("Cryo fore " + Sd(s) + " stairs", C, s, 25, 17, Z + 200, 1, 7, cryo[i], hull);
                // The service crawlway runs beside the lower bays, under the main deck.
                for (int h = 0; h < 2; h++)
                {
                    float z0 = Z + (h == 0 ? 108 : 164), x0 = s > 0f ? 14.5f : -16.5f;
                    var crawl = R("Cryo crawlway " + Sd(s) + (h == 0 ? " aft" : " fore"), C, x0, x0 + 2f, F(5), F(5) + 2.5f, z0 + W, z0 + 52f - W, grey, "SERVICE CRAWLWAY");
                    Connect(crawl, cross[h][5], 1.5f, 2f); Connect(crawl, cross[h + 1][5], 1.5f, 2f);
                }
            }
            // Between the upper and lower bays, on the main deck: what wakes the sleepers and keeps them cold.
            (string, float, float, float, Material)[] between =
            {
                ("Revival bay", -1f, 108f, 126f, pale), ("Revival ward", -1f, 126f, 144f, pale), ("Medical bay", -1f, 144f, 160f, white),
                ("Cryo monitoring", -1f, 164f, 180f, pale), ("Backup life support", -1f, 180f, 198f, green), ("Cryo parts store", -1f, 198f, 216f, grey),
                ("Cryo coolant plant 1", 1f, 108f, 132f, blue), ("Cryo workshop", 1f, 132f, 160f, grey), ("Cryo coolant plant 2", 1f, 164f, 188f, blue), ("Suit store", 1f, 188f, 216f, orange),
            };
            Room revival = null;
            foreach (var (name, s, z0, z1, mat) in between)
            {
                var room = PS(name, C, s, 7, 17, 4, 4, Z + z0, Z + z1, mat);
                Connect(room, inner[s < 0f ? 0 : 1]);
                if (name == "Revival bay") revival = room;
            }
            // Outboard of the passages, on every deck: the plant and stores that serve the bays.
            void Outboard(int deck, float s, float z0, float z1, string name, Material mat, int top = 0)
            {
                var room = PS(name + " (deck " + deck + " " + Sd(s) + ")", C, s, 25, 37, top == 0 ? deck : top, deck, Z + z0, Z + z1, mat, name.ToUpperInvariant());
                Connect(room, cryo[s < 0f ? 0 : 1][deck]);
            }
            const float P_ = -1f, S_ = 1f, a0 = 124f, a1 = 142f, a2 = 160f, b0 = 164f, b1 = 182f, b2 = 200f;
            Outboard(1, P_, a0, a2, "Air tanks", blue); Outboard(1, P_, b0, b2, "Water tanks", blue); Outboard(1, S_, a0, a2, "Water tanks", blue); Outboard(1, S_, b0, b2, "Filter store", grey);
            Outboard(2, P_, a0, a2, "Hydroponics 1", green); Outboard(2, P_, b0, b2, "Hydroponics 2", green); Outboard(2, S_, a0, a2, "Hydroponics 3", green); Outboard(2, S_, b0, b2, "Nursery", green);
            Outboard(3, P_, a0, a2, "Scrubber hall", green); Outboard(3, P_, b0, b2, "Parts store", grey); Outboard(3, S_, a0, a2, "Workshop", grey); Outboard(3, S_, b0, b2, "Cryo airlock and suits", orange);
            Outboard(4, P_, a0, a1, "Water plant", blue); Outboard(4, P_, a1, a2, "Recycling", blue);
            Outboard(4, S_, a0, a1, "Cryo switchgear", yellow); Outboard(4, S_, a1, a2, "Cryo battery hall", yellow); Outboard(4, S_, b0, b2, "Air tanks", blue);
            Outboard(5, P_, a0, a1, "Cryo pumps", blue); Outboard(5, P_, a1, a2, "Filter store", grey); Outboard(5, P_, b0, b2, "Main life support", green, 4);
            Outboard(5, S_, a0, a1, "Aux reactor", red); Outboard(5, S_, a1, a2, "Aux control", pale); Outboard(5, S_, b0, b2, "Water tanks", blue);
            Outboard(6, P_, a0, a2, "Coolant store", blue); Outboard(6, P_, b0, b2, "General stores", grey); Outboard(6, S_, a0, a2, "General stores", grey); Outboard(6, S_, b0, b2, "Machine room", yellow);
            Outboard(7, P_, a0, a2, "Water tanks", blue); Outboard(7, P_, b0, b2, "Water tanks", blue); Outboard(7, S_, a0, a2, "Water tanks", blue); Outboard(7, S_, b0, b2, "Waste tanks", grey);

            // ---- 6 HABITAT: decks 3 to 5. Cabins outboard, the mess and commons on the main deck, a garden on top ----
            var hab = new[] { new Room[8], new Room[8] };
            var cmdCross = new Room[8];
            var cmdCrossPort4 = (Room)null;
            for (int d = 3; d <= 5; d++)
            {
                if (d == 4)
                {
                    cmdCross[4] = PS("Command cross passage starboard, deck 4", M, 1f, 3, 22, 4, 4, Z + 268, Z + 272, hull, "COMMAND");
                    cmdCrossPort4 = PS("Command cross passage port, deck 4", M, -1f, 3, 22, 4, 4, Z + 268, Z + 272, hull, "COMMAND");
                }
                else cmdCross[d] = P("Command cross passage, deck " + d, M, -22, 22, d, d, Z + 268, Z + 272, hull, "COMMAND");
                for (int i = 0; i < 2; i++)
                {
                    float s = sides[i];
                    hab[i][d] = PS("Habitat " + Sd(s) + " passage, deck " + d, H, s, 14, 18, d, d, Z + 220, Z + 268, hull, "HABITAT · DECK " + d);
                    Connect(hab[i][d], d == 4 && i == 1 ? cross[2][4] : d == 4 ? FindRoom("Cryo fore cross passage port, deck 4") : cross[2][d]);
                    Connect(hab[i][d], d == 4 && i == 0 ? cmdCrossPort4 : cmdCross[d]);
                    if (d == 3) continue;
                    for (int n = 0; n < 8; n++)
                        Connect(PS("Cabin " + d + (s < 0f ? "P" : "S") + (n + 1), H, s, 18, 26, d, d, Z + 236 + n * 4, Z + 240 + n * 4, grey, "CABIN"), hab[i][d], 1.8f, 3f);
                }
            }
            for (int i = 0; i < 2; i++) Stairs("Habitat " + Sd(sides[i]) + " stairs", H, sides[i], 18, 10, Z + 222, 3, 5, hab[i], hull);
            for (int n = 0; n < 4; n++) Connect(P("Officer cabin " + (n + 1), H, -26, -18, 3, 3, Z + 236 + n * 8, Z + 244 + n * 8, grey, "OFFICER CABIN"), hab[0][3], 1.8f, 3f);
            Connect(P("Lounge", H, 18, 26, 3, 3, Z + 236, Z + 252, pale), hab[1][3]);
            Connect(P("Study", H, 18, 26, 3, 3, Z + 252, Z + 268, pale), hab[1][3]);
            var arboretum = R("Arboretum", H, -13.5f, 13.5f, F(3), F(3) + 8f, Z + 236.5f, Z + 267.5f, green);
            Connect(arboretum, hab[0][3], 4f, 3f); Connect(arboretum, hab[1][3], 4f, 3f);
            var mess = P("Mess", H, -14, -3, 4, 4, Z + 236, Z + 256, pale);
            var galley = P("Galley", H, -14, -3, 4, 4, Z + 256, Z + 268, white);
            var commons = P("Commons", H, 3, 14, 4, 4, Z + 236, Z + 252, pale);
            var gym = P("Gym", H, 3, 14, 4, 4, Z + 252, Z + 268, grey);
            Connect(mess, hab[0][4]); Connect(galley, hab[0][4]); Connect(mess, galley, 2f, 3f); Connect(commons, hab[1][4]); Connect(gym, hab[1][4]);
            for (int i = 0; i < 2; i++)
            {
                var lobby = PS("Habitat station " + Sd(sides[i]), H, sides[i], 3, 10, 4, 4, Z + 220, Z + 236, green, "TRAM · HABITAT");
                Connect(lobby, tube, 6f, 3.5f); Connect(lobby, inner[i]); Connect(lobby, i == 0 ? mess : commons);
            }
            Connect(P("Habitat life support", H, -14, 0, 5, 5, Z + 236, Z + 268, green), hab[0][5]);
            Connect(P("Habitat stores", H, 0, 14, 5, 5, Z + 236, Z + 268, grey), hab[1][5]);

            // ---- 7 COMMAND: decks 3 to 5, with the bridge in an island on the roof ----
            var cmd = new[] { new Room[8], new Room[8] };
            for (int i = 0; i < 2; i++)
            {
                float s = sides[i];
                for (int d = 3; d <= 5; d++)
                {
                    cmd[i][d] = PS("Command " + Sd(s) + " passage, deck " + d, M, s, 10, 14, d, d, Z + 272, Z + 304, hull, "COMMAND · DECK " + d);
                    Connect(cmd[i][d], d == 4 && i == 0 ? cmdCrossPort4 : cmdCross[d]);
                }
                Stairs("Command " + Sd(s) + " stairs", M, s, 14, 6, Z + 288, 3, 5, cmd[i], hull);
                var lobby = PS("Command station " + Sd(s), M, s, 3, 10, 4, 4, Z + 272, Z + 288, green, "TRAM · COMMAND");
                Connect(lobby, tube, 6f, 3.5f); Connect(lobby, cmd[i][4]);
            }
            var commandCryo = P("Command cryo", M, -22, -14, 4, 4, Z + 272, Z + 288, violet);
            var operations = P("Operations", M, -6, 6, 4, 4, Z + 288, Z + 304, pale);
            var aiCore = P("AI core", M, -10, 10, 5, 5, Z + 272, Z + 288, blue);
            var briefing = P("Briefing room", M, -10, -2, 3, 3, Z + 272, Z + 300, pale);
            var chart = P("Chart room", M, 2, 10, 3, 3, Z + 272, Z + 300, pale);
            Connect(commandCryo, cmd[0][4]); Connect(P("Ready room", M, 14, 22, 4, 4, Z + 272, Z + 288, pale), cmd[1][4]);
            Connect(tube, operations, 4f, 3f);
            Connect(aiCore, cmd[0][5]); Connect(aiCore, cmd[1][5]); Connect(aiCore, P("AI cooling", M, -6, 6, 5, 5, Z + 288, Z + 304, blue));
            Connect(P("Battery room", M, -22, -14, 5, 5, Z + 272, Z + 288, yellow), cmd[0][5]); Connect(P("Data store", M, 14, 22, 5, 5, Z + 272, Z + 288, grey), cmd[1][5]);
            Connect(P("Captain's cabin", M, -22, -14, 3, 3, Z + 272, Z + 288, grey), cmd[0][3]); Connect(P("Comms and sensors", M, 14, 22, 3, 3, Z + 272, Z + 288, blue), cmd[1][3]);
            Connect(briefing, cmd[0][3]); Connect(chart, cmd[1][3]);
            var towerStair = Stair("Bridge stairs", T, -1.5f, 1.5f, F(3), Z + 284.5f, hull);
            towerStair.ShellFloor = F(2) - W; // the island's shell starts at the hull's roof
            var bridge = R("Bridge", T, -8.5f, 8.5f, F(2), F(2) + 4f, Z + 298.5f, Z + 313.5f, pale);
            Connect(towerStair, chart, 1.8f, 3f, towerStair.Min.z + 1f);
            Connect(towerStair, bridge, 1.8f, 3f);
            bridge.Openings.Add(new Opening(Face.PosZ, 14f, 2.5f, 0f, 0f)); // the bridge window
            _holes.Add(new Hole { Group = T, Face = Face.PosZ, U0 = -7f, U1 = 7f, V0 = F(2) + 0.75f, V1 = F(2) + 3.25f });
            _holes.Add(new Hole { Group = T, Face = Face.NegY, U0 = -2f, U1 = 2f, V0 = Z + 284f, V1 = Z + 298f }); // the bridge stairs come up through the island's floor

            Report = CheckOverlaps() + "; " + CheckHull();
            BuildRooms();
            BuildStairs(grey);
            BuildShells(hull, T);
            BuildHull(hull);
            BuildExterior(hull, orange, blue, grey);

            // ---- Dressing: just enough to read what each space is ----
            GameObject Deck(string name, Room room, float x, float z, float sizeX, float sizeZ, float height, string standsFor)
                => OnFloor(name, room, x, z, new Vector3(sizeX, 0.4f, sizeZ), grey, standsFor, GreyboxKind.Structure, height - 0.4f);
            for (int i = -1; i <= 1; i++) OnFloor("Engine " + (i + 2), engineRoom, i * 19f, -2f, new Vector3(12f, 12f, 40f), orange, "main engine");
            foreach (float s in sides) Deck("Engine room gantry", engineRoom, s * 27.5f, 0f, 4f, 47f, 15f, "gantry at main-deck level");
            Deck("Engine room gantry", engineRoom, 0f, 22f, 59f, 3f, 15f, "gantry at main-deck level");
            OnFloor("Reactor", reactorHall, 0f, 0f, new Vector3(12f, 19f, 12f), orange, "main reactor");
            OnFloor("Reactor plinth", reactorHall, 0f, 0f, new Vector3(18f, 0.6f, 18f), grey, "reactor plinth");
            foreach (float s in sides)
            {
                Deck("Reactor hall gantry", reactorHall, s * 14f, 0f, 3f, 33f, 15f, "gantry at main-deck level");
                Deck("Reactor hall gantry", reactorHall, 0f, s * 15f, 25f, 3f, 15f, "gantry at main-deck level");
            }
            foreach (var hold in holds)
            {
                float s = hold.Centre.x > 0f ? 1f : -1f;
                Deck("Hold gantry", hold, -s * 12.5f, 0f, 4f, 49f, 15f, "loading gantry at main-deck level");
                for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++)
                    OnFloor("Cargo stack " + i + j, hold, s * (-3f + j * 11f), -18f + i * 12f, new Vector3(8f, 8f + ((i + j) % 3) * 5f, 9f), (i + j) % 2 == 0 ? orange : blue, "colony cargo");
            }
            for (int i = 0; i < 4; i++) OnFloor("Lander " + (i + 1), hangar, i % 2 == 0 ? -9f : 9f, i < 2 ? -20f : 20f, new Vector3(10f, 6f, 28f), grey, "colony lander");
            foreach (var bay in bays)
            {
                // Racks stand in blocks down each side, leaving a nave open the full height of the bay.
                foreach (float x in new[] { -11.5f, -7.5f, 7.5f, 11.5f }) foreach (float z in new[] { -15f, 0f, 15f })
                    OnFloor("Pod rack", bay, x, z, new Vector3(2f, 13.6f, 13f), violet, "rack of sleeper pods, three decks tall");
                foreach (float level in new[] { 5f, 10f })
                {
                    foreach (float s in sides) Deck("Gallery", bay, 0f, s * 24f, 27f, 3f, level, "gallery across the end of the bay");
                    Deck("Gallery", bay, 0f, 0f, 3f, 45f, level, "gallery along the middle of the bay");
                }
            }
            for (int i = 0; i < 6; i++) OnFloor("Revival pod " + (i + 1), revival, 2.5f, -6.5f + i * 2.6f, new Vector3(2.6f, 1.2f, 1.2f), violet, "revival pod");
            foreach (var room in _rooms)
            {
                Vector3 size = room.Size;
                if (room.Label.StartsWith("HYDROPONICS") || room.Label == "NURSERY") foreach (float x in new[] { -2.8f, 2.8f }) OnFloor("Grow rack", room, x, 0f, new Vector3(2.4f, 3f, size.z - 6f), green, "hydroponic racks");
                if (room.Label.EndsWith("TANKS")) for (int i = 0; i < 3; i++) OnFloor("Tank " + (i + 1), room, 1.5f, (i - 1) * size.z / 3f, new Vector3(size.x - 5f, 3.4f, size.z / 3f - 3f), blue, "tank");
                if (room.Label == "CABIN" || room.Label == "OFFICER CABIN") OnFloor("Bunk", room, room.Centre.x > 0f ? 2f : -2f, -0.9f, new Vector3(2.2f, 0.6f, 1f), pale, "bunk");
                if (room.Label.Contains("SWITCHGEAR") || room.Label.Contains("BATTERY")) for (int i = 0; i < 3; i++) OnFloor("Cabinet " + (i + 1), room, room.Centre.x > 0f ? 3.5f : -3.5f, (i - 1) * size.z / 3.4f, new Vector3(1.2f, 3.4f, size.z / 4.5f), grey, "equipment cabinets");
            }
            for (int i = 0; i < 3; i++) OnFloor("Mess table " + (i + 1), mess, 0f, -6f + i * 6f, new Vector3(6f, 0.9f, 1.6f), white, "mess table");
            for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) OnFloor("Tree", arboretum, -8f + i * 8f, -11f + j * 7.4f, new Vector3(1f, 6f, 1f), green, "tree");
            OnFloor("AI core stack", aiCore, 0f, 0f, new Vector3(8f, 3.6f, 6f), blue, "the ship's mind");
            OnFloor("Schematic table", operations, 0f, 0f, new Vector3(5f, 1f, 3.5f), blue, "ship schematic table");
            OnFloor("Helm", bridge, 0f, 6.4f, new Vector3(10f, 0.9f, 0.6f), white, "helm consoles");
            OnFloor("Captain's chair", bridge, 0f, 2f, new Vector3(1.2f, 1.6f, 1.2f), grey, "captain's chair");
            var window = Greybox.Box("Bridge window glass", bridge.Built, new Vector3(0f, 0f, bridge.Size.z / 2f + 0.25f), new Vector3(14f, 2.5f, 0.1f), blue, default, GreyboxKind.Fixture, "bridge window glass (invisible until there is art)");
            window.GetComponent<Renderer>().enabled = false;
            for (int i = 0; i < 4; i++) OnFloor("Command pod " + (i + 1), commandCryo, 0f, -4.5f + i * 3f, new Vector3(2.6f, 1.2f, 1.2f), violet, "command crew cryo pod");

            SalvageRunSceneBuilder.HullSun();

            // ---- The walker: gravity on, no air clock ----
            var player = Greybox.Player(new Vector3(revival.Centre.x, 1.7f, revival.Centre.z), out _);
            var survey = new SerializedObject(player.GetComponent<SurveyMode>());
            survey.FindProperty("startWalking").boolValue = true;
            survey.FindProperty("outsideViewpoint").vector3Value = new Vector3(-300f, 150f, 820f);
            survey.ApplyModifiedPropertiesWithoutUndo();

            var places = new List<ShipPlace>();
            foreach (var room in _rooms) places.Add(new ShipPlace { name = room.Label, centre = room.Centre, size = room.Size });
            var decks = new List<DeckLevel> { new DeckLevel { name = "BELOW DECKS", floor = -1000f } };
            for (int d = 7; d >= 1; d--) decks.Add(new DeckLevel { name = d == 4 ? "DECK 4 (MAIN)" : "DECK " + d, floor = F(d) - 0.6f });
            decks.Add(new DeckLevel { name = "ABOVE DECKS", floor = F(1) + 4.6f });
            new GameObject("Wayfinding").AddComponent<LocationReadout>().SetPlaces(places, decks.ToArray());

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[ShipConceptSceneBuilder] Built " + ScenePath + " | " + Report); BuildStamp = "C1796510146451";
        }

        static Room FindRoom(string name)
        {
            foreach (var room in _rooms) if (room.Name == name) return room;
            throw new System.InvalidOperationException("No room called " + name);
        }

        static string CheckOverlaps()
        {
            var problems = new List<string>();
            var wall = Vector3.one * W;
            const float eps = 0.01f;
            for (int i = 0; i < _rooms.Count; i++)
                for (int j = i + 1; j < _rooms.Count; j++)
                {
                    Vector3 aMin = _rooms[i].Min - wall, aMax = _rooms[i].Max + wall, bMin = _rooms[j].Min - wall, bMax = _rooms[j].Max + wall;
                    if (aMin.x < bMax.x - eps && bMin.x < aMax.x - eps && aMin.y < bMax.y - eps && bMin.y < aMax.y - eps && aMin.z < bMax.z - eps && bMin.z < aMax.z - eps)
                        problems.Add(_rooms[i].Name + " overlaps " + _rooms[j].Name);
                }
            return problems.Count == 0 ? _rooms.Count + " compartments, none overlapping" : problems.Count + " layout problems: " + string.Join("; ", problems);
        }

        static void BuildRooms()
        {
            var warm = new Color(1f, 0.93f, 0.8f);
            var sections = new Dictionary<string, Transform>();
            foreach (var spec in _rooms)
            {
                string group = spec.Group ?? "Spine";
                if (!sections.TryGetValue(group, out var parent))
                {
                    parent = new GameObject(group).transform;
                    parent.SetParent(_world, false);
                    sections[group] = parent;
                }
                Vector3 size = spec.Size;
                var room = Greybox.Compartment(spec.Name, parent, spec.Centre, size, spec.Mat, spec.Openings.ToArray());
                spec.Built = room;

                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.z >= size.y ? 2 : 1;
                float length = size[axis], widest = Mathf.Max(size.x, size.y, size.z);
                float narrow = Mathf.Min(size[(axis + 1) % 3], size[(axis + 2) % 3]);
                int count = Mathf.Clamp(Mathf.RoundToInt(length / 16f), 1, 16);
                float intensity = narrow <= 6f ? 6f : widest <= 30f ? 30f : 110f;
                float range = Mathf.Min(length / count * 0.8f + narrow * 0.6f + 4f, 50f);
                float lift = axis == 1 ? 0f : Mathf.Min(1.5f, size.y / 2f - 0.5f);
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector3(0f, lift, 0f);
                    p[axis] = -length / 2f + length * (i + 0.5f) / count;
                    Greybox.Lamp(room, p, range, intensity, warm);
                }
                if (spec.NoSign) continue;
                bool big = Mathf.Min(size.x, size.z) > 20f;
                Greybox.Label(spec.Label, room, new Vector3(0f, Mathf.Min(size.y / 2f - 0.8f, 1.2f + (big ? 3f : 0f)), 0f), big ? 0.3f : 0.12f, Color.white, 60f,
                    size / 2f + new Vector3(4f, 1f, 4f));
            }
        }

        /// The ramp and top landing in each stairwell. The ramp rises 5 m over 9 m toward the bow.
        static void BuildStairs(Material mat)
        {
            const float run = 9f, rise = 5f, thick = 0.4f;
            float angle = Mathf.Atan2(rise, run), len = Mathf.Sqrt(run * run + rise * rise);
            foreach (var stair in _stairs)
            {
                float w = stair.Size.x, floor = -stair.Size.y / 2f, z0 = -stair.Size.z / 2f;
                float dir = _reversed.Contains(stair) ? -1f : 1f; // which way it climbs
                var mid = new Vector3(0f, floor + rise / 2f, dir * (z0 + 2f + run / 2f));
                var normal = new Vector3(0f, Mathf.Cos(angle), -dir * Mathf.Sin(angle));
                Greybox.Box("Stair ramp", stair.Built, mid - normal * (thick / 2f), new Vector3(w, thick, len), mat, new Vector3(-dir * angle * Mathf.Rad2Deg, 0f, 0f),
                    GreyboxKind.Structure, "stairs");
                Greybox.Box("Stair landing", stair.Built, new Vector3(0f, floor + rise - thick / 2f, dir * (z0 + 12f)), new Vector3(w, thick, 2f), mat, default,
                    GreyboxKind.Structure, "stair landing");
            }
        }

        /// A box shell hugging one section's rooms (the bridge tower, which stands on the hull), holed
        /// wherever a doorway, the bridge window or a stairwell passes through it.
        static void BuildShells(Material mat, string only)
        {
            var root = new GameObject("Hull shells").transform;
            root.SetParent(_world, false);
            var groups = new List<string>();
            groups.Add(only);
            for (int g = 0; g < groups.Count; g++)
            {
                Vector3 min = Vector3.one * float.PositiveInfinity, max = Vector3.one * float.NegativeInfinity;
                foreach (var room in _rooms)
                {
                    if (room.Group != groups[g]) continue;
                    var low = room.Min - Vector3.one * W;
                    if (room.ShellFloor.HasValue) low.y = room.ShellFloor.Value;
                    min = Vector3.Min(min, low);
                    max = Vector3.Max(max, room.Max + Vector3.one * W);
                }
                // The shell's slab straddles the outer face of the outermost walls, so it never shows inside a room.
                float inset = 0.25f - g * 0.01f;
                Vector3 centre = (min + max) / 2f, size = max - min - Vector3.one * (2f * inset);
                var openings = new List<Opening>();
                foreach (var c in _crossings)
                {
                    int k = c.Axis, u = k == 0 ? 2 : 0, v = k == 1 ? 2 : 1;
                    if (c.Lo.Group == groups[g] && Mathf.Abs(c.Lo.Max[k] + W - max[k]) < 0.01f)
                        openings.Add(new Opening((Face)(k * 2 + 1), c.Wd, c.Ht, c.U - centre[u], c.V - centre[v]));
                    if (c.Hi.Group == groups[g] && Mathf.Abs(c.Hi.Min[k] - W - min[k]) < 0.01f)
                        openings.Add(new Opening((Face)(k * 2), c.Wd, c.Ht, c.U - centre[u], c.V - centre[v]));
                }
                foreach (var h in _holes)
                {
                    if (h.Group != groups[g]) continue;
                    int k = (int)h.Face / 2, u = k == 0 ? 2 : 0, v = k == 1 ? 2 : 1;
                    openings.Add(new Opening(h.Face, h.U1 - h.U0, h.V1 - h.V0, (h.U0 + h.U1) / 2f - centre[u], (h.V0 + h.V1) / 2f - centre[v]));
                }
                var shell = Greybox.Compartment("Shell: " + groups[g], root, centre, size, mat, openings.ToArray());
                foreach (var part in shell.GetComponentsInChildren<GreyboxPart>()) Greybox.Mark(part.transform, GreyboxKind.Hull, "outer hull of the " + groups[g].ToLowerInvariant() + " section");
                foreach (var r in shell.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = SalvageRunSceneBuilder.DefaultLayer | SalvageRunSceneBuilder.HullLayer;
            }
        }

        /// What you only see from outside: engine bells, the spine's open frame, tanks, radiators, landers, the shield.
        static void BuildExterior(Material hull, Material orange, Material blue, Material grey)
        {
            var root = new GameObject("Exterior").transform;
            root.SetParent(_world, false);
            GameObject Part(string name, Vector3 centre, Vector3 size, Material mat, string standsFor)
                => Greybox.Box(name, root, centre, size, mat, default, GreyboxKind.Hull, standsFor);

            for (int i = -1; i <= 1; i++) Part("Engine bell " + (i + 2), new Vector3(i * 19f, -3f, -15f), new Vector3(16f, 16f, 26f), hull, "engine bell");

            const float spineY = 2f, z0 = 130.4f, z1 = 316f;
            foreach (float x in new[] { -8f, 8f }) foreach (float y in new[] { -8f, 8f })
                Part("Spine longeron", new Vector3(x, spineY + y, (z0 + z1) / 2f), new Vector3(1f, 1f, z1 - z0), grey, "spine truss");
            for (float z = z0 + 6f; z <= z1; z += 20f)
            {
                foreach (float x in new[] { -8f, 8f }) Part("Spine frame", new Vector3(x, spineY, z), new Vector3(1f, 16f, 1f), grey, "spine truss frame");
                foreach (float y in new[] { -8f, 8f }) Part("Spine frame", new Vector3(0f, spineY + y, z), new Vector3(16f, 1f, 1f), grey, "spine truss frame");
            }
            foreach (float x in new[] { -58f, 58f }) Part("Radiator", new Vector3(x, spineY, 175f), new Vector3(100f, 1f, 70f), blue, "radiator panel");
            foreach (float y in new[] { -58f, 58f }) Part("Radiator", new Vector3(0f, spineY + y, 175f), new Vector3(1f, 100f, 70f), blue, "radiator panel");
            foreach (var at in new[] { new Vector2(-30f, 0f), new Vector2(30f, 0f), new Vector2(0f, -30f), new Vector2(0f, 30f) })
            {
                var tank = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                tank.name = "Propellant tank";
                tank.transform.SetParent(root, false);
                tank.transform.localPosition = new Vector3(at.x, spineY + at.y, 262f);
                tank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tank.transform.localScale = new Vector3(34f, 28f, 34f);
                tank.isStatic = true;
                tank.GetComponent<MeshRenderer>().sharedMaterial = orange;
                Greybox.Mark(tank.transform, GreyboxKind.Hull, "propellant tank");
            }
            // Frames standing proud of the plating along the main body, and the hangar's roof doors.
            for (float z = Z + 8f; z < Z + 220f; z += 16f)
            {
                foreach (float y in new[] { -18.2f, 22.2f }) Part("Hull frame", new Vector3(0f, y, z), new Vector3(72f, 1.2f, 1.5f), grey, "hull frame");
                foreach (float x in new[] { -40.2f, 40.2f }) Part("Hull frame", new Vector3(x, 2f, z), new Vector3(1.2f, 32f, 1.5f), grey, "hull frame");
            }
            foreach (float x in new[] { -9f, 9f }) Part("Hangar roof door", new Vector3(x, 22.3f, Z + 48f), new Vector3(17f, 0.6f, 76f), blue, "hangar roof door");
            Part("Arboretum dome", new Vector3(0f, 15.2f, Z + 252f), new Vector3(24f, 1.6f, 28f), blue, "glazed roof over the arboretum");
            Part("Debris shield", new Vector3(0f, -3f, Z + 348f), new Vector3(100f, 16f, 3f), hull, "debris shield (the bridge looks out over its top edge)");
            Part("Shield strut", new Vector3(0f, 0f, Z + 340f), new Vector3(2f, 2f, 16f), grey, "shield strut");

            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = SalvageRunSceneBuilder.DefaultLayer | SalvageRunSceneBuilder.HullLayer;
        }

        // ---- The hull: two plated bodies (aft of the spine and forward of it), each an octagon lofted
        //      through stations. It is drawn round the rooms with only the skin tanks between. ----
        readonly struct Station
        {
            public readonly float Z, HalfWidth, HalfHeight, Chamfer, Y;
            public Station(float z, float halfWidth, float halfHeight, float chamfer, float y) { Z = z; HalfWidth = halfWidth; HalfHeight = halfHeight; Chamfer = chamfer; Y = y; }
            public Vector3[] Ring()
            {
                float w = HalfWidth, h = HalfHeight, c = Chamfer;
                return new[]
                {
                    new Vector3(-(w - c), Y + h, Z), new Vector3(w - c, Y + h, Z), new Vector3(w, Y + h - c, Z), new Vector3(w, Y - h + c, Z),
                    new Vector3(w - c, Y - h, Z), new Vector3(-(w - c), Y - h, Z), new Vector3(-w, Y - h + c, Z), new Vector3(-w, Y + h - c, Z),
                };
            }
        }

        const float Plating = 0.3f;
        static readonly Station[] AftBody =
        {
            new Station(-2f, 30f, 11f, 4f, -3f), new Station(5f, 36f, 15f, 5f, -3f), new Station(130.4f, 36f, 15f, 5f, -3f), // drive and engineering, decks 3 to 7
        };
        static readonly Station[] ForeBody =
        {
            new Station(Z - 4f, 30f, 14f, 4f, 2f), new Station(Z - 0.4f, 40f, 20f, 4f, 2f), new Station(Z + 220.3f, 40f, 20f, 4f, 2f), // cargo and cryo core, decks 1 to 7
            new Station(Z + 221.5f, 30f, 10.25f, 3f, 4.25f), new Station(Z + 268.3f, 30f, 10.25f, 3f, 4.25f),                        // habitat, decks 3 to 5 and the garden's roof
            new Station(Z + 269.5f, 25.5f, 8f, 2.5f, 2f), new Station(Z + 304.5f, 25.5f, 8f, 2.5f, 2f),                              // command, decks 3 to 5
            new Station(Z + 332f, 6f, 3f, 1.5f, 0f),                                                                                 // prow
        };

        static void BuildHull(Material mat)
        {
            var root = new GameObject("Hull").transform;
            root.SetParent(_world, false);
            // Where the tram tube passes through the end of a body.
            var tubeHole = new Rect(-3.2f, -0.7f, 6.4f, 5.4f);
            Body(root, "Aft hull", AftBody, mat, null, tubeHole, null);
            // The bridge stairs come up through the hull's roof over the command section.
            Body(root, "Fore hull", ForeBody, mat, tubeHole, null, new Rect(-2f, Z + 284f, 4f, 14f));
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = SalvageRunSceneBuilder.DefaultLayer | SalvageRunSceneBuilder.HullLayer;
        }

        static void Body(Transform root, string name, Station[] stations, Material mat, Rect? aftHole, Rect? foreHole, Rect? roofHole)
        {
            var parent = new GameObject(name).transform;
            parent.SetParent(root, false);
            for (int i = 0; i + 1 < stations.Length; i++)
            {
                Vector3[] a = stations[i].Ring(), b = stations[i + 1].Ring();
                var axis = new Vector3(0f, (stations[i].Y + stations[i + 1].Y) / 2f, (stations[i].Z + stations[i + 1].Z) / 2f);
                for (int e = 0; e < 8; e++)
                {
                    var outline = new List<Vector3> { a[e], a[(e + 1) % 8], b[(e + 1) % 8], b[e] };
                    var normal = Vector3.Cross(outline[1] - outline[0], outline[3] - outline[0]).normalized;
                    var mid = (outline[0] + outline[1] + outline[2] + outline[3]) / 4f;
                    if (Vector3.Dot(normal, mid - axis) < 0f) normal = -normal;
                    bool holed = e == 0 && roofHole.HasValue && roofHole.Value.yMin >= stations[i].Z && roofHole.Value.yMax <= stations[i + 1].Z;
                    if (holed) HoledPlate(name + " plate", parent, outline, normal, mat, 0, roofHole.Value.xMin, roofHole.Value.xMax, 2, roofHole.Value.yMin, roofHole.Value.yMax);
                    else Greybox.Plate(name + " plate", parent, outline.ToArray(), normal, Plating, mat, GreyboxKind.Hull, "hull plating");
                }
            }
            Cap(parent, name + " aft end", stations[0], Vector3.back, mat, aftHole);
            Cap(parent, name + " fore end", stations[stations.Length - 1], Vector3.forward, mat, foreHole);
        }

        static void Cap(Transform parent, string name, Station station, Vector3 outward, Material mat, Rect? hole)
        {
            var outline = new List<Vector3>(station.Ring());
            if (hole.HasValue) HoledPlate(name, parent, outline, outward, mat, 0, hole.Value.xMin, hole.Value.xMax, 1, hole.Value.yMin, hole.Value.yMax);
            else Greybox.Plate(name, parent, outline.ToArray(), outward, Plating, mat, GreyboxKind.Hull, "hull plating");
        }

        /// A plate with a rectangular hole (given on two axes): four convex pieces round the hole.
        static void HoledPlate(string name, Transform parent, List<Vector3> outline, Vector3 outward, Material mat,
            int axisU, float u0, float u1, int axisV, float v0, float v1)
        {
            void Emit(List<Vector3> piece)
            {
                if (piece.Count < 3) return;
                float area = 0f;
                for (int i = 1; i + 1 < piece.Count; i++) area += Vector3.Cross(piece[i] - piece[0], piece[i + 1] - piece[0]).magnitude / 2f;
                if (area > 0.05f) Greybox.Plate(name, parent, piece.ToArray(), outward, Plating, mat, GreyboxKind.Hull, "hull plating");
            }
            Emit(Clip(outline, axisU, u0, true));
            Emit(Clip(outline, axisU, u1, false));
            var middle = Clip(Clip(outline, axisU, u0, false), axisU, u1, true);
            Emit(Clip(middle, axisV, v0, true));
            Emit(Clip(middle, axisV, v1, false));
        }

        /// The part of a convex polygon on one side of an axis-aligned plane.
        static List<Vector3> Clip(List<Vector3> poly, int axis, float value, bool keepBelow)
        {
            var result = new List<Vector3>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
                bool inA = keepBelow ? a[axis] <= value : a[axis] >= value, inB = keepBelow ? b[axis] <= value : b[axis] >= value;
                if (inA) result.Add(a);
                if (inA != inB) result.Add(Vector3.Lerp(a, b, (value - a[axis]) / (b[axis] - a[axis])));
            }
            return result;
        }

        /// Every room (walls included) must lie inside the hull's plating. The spine has no hull, and the
        /// bridge tower stands on top of it.
        static string CheckHull()
        {
            var problems = new List<string>();
            foreach (var room in _rooms)
            {
                if (room.Group == null || room.Group == "Bridge tower") continue;
                Vector3 min = room.Min - Vector3.one * W, max = room.Max + Vector3.one * W;
                bool ok = true;
                for (int i = 0; i < 8 && ok; i++)
                    ok = InsideHull(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
                if (!ok) problems.Add(room.Name);
            }
            return problems.Count == 0 ? "all inside the hull" : problems.Count + " poke through the hull: " + string.Join(", ", problems);
        }

        static bool InsideHull(Vector3 p)
        {
            foreach (var body in new[] { AftBody, ForeBody })
                for (int i = 0; i + 1 < body.Length; i++)
                {
                    if (p.z < body[i].Z || p.z > body[i + 1].Z) continue;
                    float t = Mathf.InverseLerp(body[i].Z, body[i + 1].Z, p.z);
                    float w = Mathf.Lerp(body[i].HalfWidth, body[i + 1].HalfWidth, t) - Plating, h = Mathf.Lerp(body[i].HalfHeight, body[i + 1].HalfHeight, t) - Plating;
                    float c = Mathf.Lerp(body[i].Chamfer, body[i + 1].Chamfer, t), y = Mathf.Lerp(body[i].Y, body[i + 1].Y, t);
                    float dx = w - Mathf.Abs(p.x), dy = h - Mathf.Abs(p.y - y);
                    if (dx >= -0.001f && dy >= -0.001f && dx + dy >= c - 0.001f) return true;
                }
            return false;
        }

        static GameObject OnFloor(string name, Room room, float x, float z, Vector3 size, Material mat, string standsFor,
            GreyboxKind kind = GreyboxKind.Prop, float lift = 0f)
            => Greybox.Box(name, room.Built, new Vector3(x, -room.Size.y / 2f + size.y / 2f + lift, z), size, mat, default, kind, standsFor);
    }
}
