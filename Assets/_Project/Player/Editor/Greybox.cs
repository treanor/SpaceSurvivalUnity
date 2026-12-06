using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship.Player.EditorTools
{
    /// Which wall of a compartment. In-plane coordinates for openings: X walls use (z, y),
    /// Y walls (floor/ceiling) use (x, z), Z walls use (x, y).
    public enum Face { NegX, PosX, NegY, PosY, NegZ, PosZ }

    /// A rectangular hole in one wall of a compartment. A wall can have several, side by side.
    public readonly struct Opening
    {
        public readonly Face Face;
        public readonly Vector2 Offset;
        public readonly Vector2 Size;

        public Opening(Face face, float width = 3f, float height = 3f, float offsetU = 0f, float offsetV = 0f)
        {
            Face = face;
            Size = new Vector2(width, height);
            Offset = new Vector2(offsetU, offsetV);
        }
    }

    /// Shared pieces for the code-built greybox scenes: boxes, hollow compartments with doorways, air,
    /// lamps, labels and the zero-g player. Scene builders compose these.
    public static class Greybox
    {
        public const float Wall = 0.5f;
        const string Mats = "Assets/Scalable Grid Prototype Materials/Materials/";
        const string InputActions = "Assets/InputSystem_Actions.inputactions";

        public static Material Mat(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
            if (mat == null) Debug.LogError($"[Greybox] Missing material {name}.");
            return mat;
        }

        /// A Player-map action from the project's input actions asset.
        public static InputActionReference Action(string name)
        {
            var reference = AssetDatabase.LoadAllAssetsAtPath(InputActions).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.actionMap.name == "Player" && r.action.name == name);
            if (reference == null) Debug.LogError($"[Greybox] No Player/{name} action in {InputActions}.");
            return reference;
        }

        /// Black sky and almost no ambient light: inside a dead ship, only lamps light anything.
        public static void DarkAmbient()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.05f);
        }

        /// Marks an object as placeholder greybox (see GreyboxPart).
        public static T Mark<T>(T component, GreyboxKind kind, string standsFor = "") where T : Component
        {
            var part = component.gameObject.GetComponent<GreyboxPart>();
            if (part == null) part = component.gameObject.AddComponent<GreyboxPart>();
            part.kind = kind;
            part.standsFor = standsFor;
            return component;
        }

        /// A static cube. Centre and rotation are local to the parent.
        public static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material mat,
            Vector3 euler = default, GreyboxKind kind = GreyboxKind.Prop, string standsFor = "")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.isStatic = true;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Mark(go.transform, kind, standsFor);
            return go;
        }

        /// A hollow box: six walls outside the given interior, each with any number of rectangular openings
        /// (side by side along the wall's first in-plane axis). Two compartments whose walls touch, with
        /// matching openings, make a doorway one metre deep.
        public static Transform Compartment(string name, Transform parent, Vector3 centre, Vector3 interior,
            Material mat, params Opening[] openings)
        {
            var room = new GameObject(name).transform;
            room.SetParent(parent, false);
            room.localPosition = centre;
            Mark(room, GreyboxKind.Compartment);
            foreach (Face face in System.Enum.GetValues(typeof(Face)))
                BuildWall(room, face, interior, mat, openings.Where(o => o.Face == face).OrderBy(o => o.Offset.x).ToList());
            return room;
        }

        static void BuildWall(Transform room, Face face, Vector3 interior, Material mat, System.Collections.Generic.List<Opening> openings)
        {
            float w = interior.x, h = interior.y, d = interior.z, t = Wall;
            int axis = (int)face / 2;                    // 0 = x, 1 = y, 2 = z
            float sign = (int)face % 2 == 0 ? -1f : 1f;
            // The wall's size along its two in-plane axes (u, v). Floors and ceilings overlap the side
            // walls and the side walls overlap the end walls, so the corners are closed.
            Vector2 span = axis == 0 ? new Vector2(d + 2f * t, h)
                         : axis == 1 ? new Vector2(w + 2f * t, d + 2f * t)
                         : new Vector2(w, h);
            float along = sign * ((axis == 0 ? w : axis == 1 ? h : d) / 2f + t / 2f);

            void Piece(string suffix, float u0, float u1, float v0, float v1)
            {
                float su = u1 - u0, sv = v1 - v0;
                if (su < 0.01f || sv < 0.01f) return;
                float cu = (u0 + u1) / 2f, cv = (v0 + v1) / 2f;
                Vector3 c, s;
                if (axis == 0) { c = new Vector3(along, cv, cu); s = new Vector3(t, sv, su); }
                else if (axis == 1) { c = new Vector3(cu, along, cv); s = new Vector3(su, t, sv); }
                else { c = new Vector3(cu, cv, along); s = new Vector3(su, sv, t); }
                Box("Wall " + face + suffix, room, c, s, mat, default, GreyboxKind.Structure);
            }

            // Cut the wall into a grid along every opening edge, then keep the cells no opening covers,
            // merging neighbours along v so a plain stretch of wall is one box.
            float U = span.x / 2f, V = span.y / 2f;
            var rects = openings.Select(o => new Rect(
                Mathf.Max(-U, o.Offset.x - o.Size.x / 2f), Mathf.Max(-V, o.Offset.y - o.Size.y / 2f), 0f, 0f)
            {
                xMax = Mathf.Min(U, o.Offset.x + o.Size.x / 2f), yMax = Mathf.Min(V, o.Offset.y + o.Size.y / 2f),
            }).ToList();
            var us = rects.SelectMany(r => new[] { r.xMin, r.xMax }).Append(-U).Append(U).Distinct().OrderBy(x => x).ToList();
            var vs = rects.SelectMany(r => new[] { r.yMin, r.yMax }).Append(-V).Append(V).Distinct().OrderBy(x => x).ToList();
            int n = 0;
            for (int i = 0; i + 1 < us.Count; i++)
            {
                float uMid = (us[i] + us[i + 1]) / 2f;
                int runStart = -1;
                for (int j = 0; j + 1 <= vs.Count; j++)
                {
                    bool solid = j + 1 < vs.Count && !rects.Any(r => r.Contains(new Vector2(uMid, (vs[j] + vs[j + 1]) / 2f)));
                    if (solid && runStart < 0) runStart = j;
                    if (!solid && runStart >= 0)
                    {
                        Piece(openings.Count == 0 ? "" : " " + (n++), us[i], us[i + 1], vs[runStart], vs[j]);
                        runStart = -1;
                    }
                }
            }
        }

        /// A flat convex slab: the outline (a planar polygon, any winding) pushed inward by a thickness.
        /// Used for hull plating. The collider is convex, so the zero-g controller can grab it.
        public static GameObject Plate(string name, Transform parent, Vector3[] outline, Vector3 outward, float thickness,
            Material mat, GreyboxKind kind = GreyboxKind.Hull, string standsFor = "")
        {
            int n = outline.Length;
            var centre = Vector3.zero;
            foreach (var p in outline) centre += p;
            centre /= n;
            var normal = Vector3.Cross(outline[1] - outline[0], outline[2] - outline[0]).normalized;
            if (Vector3.Dot(normal, outward) < 0f) normal = -normal;

            var outer = outline.Select(p => p - centre).ToArray();
            var inner = outer.Select(p => p - normal * thickness).ToArray();
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            void Face(Vector3[] poly, Vector3 faceNormal)
            {
                // Unity's front faces wind clockwise: cross(v1 - v0, v2 - v0) must point along the normal.
                if (Vector3.Dot(Vector3.Cross(poly[1] - poly[0], poly[2] - poly[0]), faceNormal) < 0f) poly = poly.Reverse().ToArray();
                var t1 = Vector3.Cross(faceNormal, Mathf.Abs(faceNormal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                var t2 = Vector3.Cross(faceNormal, t1);
                int start = verts.Count;
                foreach (var p in poly)
                {
                    verts.Add(p);
                    normals.Add(faceNormal);
                    uvs.Add(new Vector2(Vector3.Dot(p + centre, t1), Vector3.Dot(p + centre, t2)));
                }
                for (int i = 1; i + 1 < poly.Length; i++) { tris.Add(start); tris.Add(start + i); tris.Add(start + i + 1); }
            }

            Face(outer, normal);
            Face(inner, -normal);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var edgeMid = (outer[i] + outer[j]) / 2f;
                var side = Vector3.Cross(outer[j] - outer[i], normal).normalized;
                if (Vector3.Dot(side, edgeMid) < 0f) side = -side; // away from the slab's middle
                Face(new[] { outer[i], outer[j], inner[j], inner[i] }, side);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (mat != null) renderer.sharedMaterial = mat;
            var collider = go.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
            Mark(go.transform, kind, standsFor);
            return go;
        }

        /// A trigger marking where air can be, covering a compartment's interior and its doorways.
        public static GameObject Air(Transform room, Vector3 interior)
        {
            var air = new GameObject("Air");
            air.transform.SetParent(room, false);
            var trigger = air.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = interior + Vector3.one * (2f * Wall);
            air.AddComponent<AirVolume>();
            return air;
        }

        public static Light Lamp(Transform parent, Vector3 localPosition, float range, float intensity, Color colour)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPosition;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.color = colour;
            Mark(lamp, GreyboxKind.Light);
            return lamp;
        }

        /// World-space text that turns to face the camera in play. It draws through walls, so a room's
        /// label doubles as a beacon you can steer by from anywhere.
        public static void Label(string text, Transform parent, Vector3 localPosition, float characterSize, Color colour,
            float maxDistance = 60f, Vector3 showWithin = default)
        {
            var go = new GameObject("Label: " + text.Replace("\n", " "));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = font;
            mesh.fontSize = 64;
            mesh.characterSize = characterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = colour;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            var face = new SerializedObject(go.AddComponent<FaceCamera>());
            face.FindProperty("maxDistance").floatValue = maxDistance;
            face.FindProperty("showWithin").vector3Value = showWithin;
            face.ApplyModifiedPropertiesWithoutUndo();
            Mark(go.transform, GreyboxKind.Label);
        }

        /// The zero-g player: body, camera with a suit lamp, controller, suit and suit HUD, input wired.
        public static GameObject Player(Vector3 position, out Camera camera)
        {
            var player = new GameObject("Player") { tag = "Player" };
            player.transform.position = position;
            player.AddComponent<Rigidbody>().useGravity = false;
            player.AddComponent<SphereCollider>().radius = 0.4f;

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camera = camGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 4000f; // far enough to see the whole ship from outside
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();

            var suitLamp = new GameObject("Suit lamp").AddComponent<Light>();
            suitLamp.transform.SetParent(camGo.transform, false);
            suitLamp.type = LightType.Spot;
            suitLamp.spotAngle = 75f;
            suitLamp.innerSpotAngle = 40f;
            suitLamp.range = 40f;
            suitLamp.intensity = 60f;
            suitLamp.color = new Color(0.9f, 0.95f, 1f);

            var controller = player.AddComponent<ZeroGController>();
            player.AddComponent<SuitLifeSupport>();
            player.AddComponent<SurveyMode>();
            player.AddComponent<ZeroGHud>();

            var so = new SerializedObject(controller);
            so.FindProperty("view").objectReferenceValue = camGo.transform;
            so.FindProperty("moveAction").objectReferenceValue = Action("Move");
            so.FindProperty("lookAction").objectReferenceValue = Action("Look");
            so.FindProperty("grabAction").objectReferenceValue = Action("Sprint");
            so.FindProperty("pushAction").objectReferenceValue = Action("Jump");
            so.FindProperty("descendAction").objectReferenceValue = Action("Crouch");
            so.ApplyModifiedPropertiesWithoutUndo();
            return player;
        }
    }
}
