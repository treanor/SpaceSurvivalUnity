using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship.Player.EditorTools
{
    /// Which wall of a compartment. In-plane coordinates for openings: X walls use (z, y),
    /// Y walls (floor/ceiling) use (x, z), Z walls use (x, y).
    public enum Face { NegX, PosX, NegY, PosY, NegZ, PosZ }

    /// A rectangular hole in one wall of a compartment (at most one per wall).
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

        /// A static cube. Centre and rotation are local to the parent.
        public static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material mat,
            Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.isStatic = true;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// A hollow box: six walls outside the given interior, each with at most one rectangular opening.
        /// An opening as large as its wall leaves that wall out. Two compartments whose walls touch, with
        /// matching openings, make a doorway one metre deep.
        public static Transform Compartment(string name, Transform parent, Vector3 centre, Vector3 interior,
            Material mat, params Opening[] openings)
        {
            var room = new GameObject(name).transform;
            room.SetParent(parent, false);
            room.localPosition = centre;
            foreach (Face face in System.Enum.GetValues(typeof(Face)))
            {
                Opening? opening = null;
                foreach (var o in openings) if (o.Face == face) opening = o;
                BuildWall(room, face, interior, mat, opening);
            }
            return room;
        }

        static void BuildWall(Transform room, Face face, Vector3 interior, Material mat, Opening? opening)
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
                Box("Wall " + face + suffix, room, c, s, mat);
            }

            float U = span.x / 2f, V = span.y / 2f;
            if (opening == null) { Piece("", -U, U, -V, V); return; }
            var o = opening.Value;
            float ou0 = Mathf.Max(-U, o.Offset.x - o.Size.x / 2f), ou1 = Mathf.Min(U, o.Offset.x + o.Size.x / 2f);
            float ov0 = Mathf.Max(-V, o.Offset.y - o.Size.y / 2f), ov1 = Mathf.Min(V, o.Offset.y + o.Size.y / 2f);
            Piece(" a", -U, ou0, -V, V);
            Piece(" b", ou1, U, -V, V);
            Piece(" c", ou0, ou1, -V, ov0);
            Piece(" d", ou0, ou1, ov1, V);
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
            return lamp;
        }

        /// World-space text that turns to face the camera in play. It draws through walls, so a room's
        /// label doubles as a beacon you can steer by from anywhere.
        public static void Label(string text, Transform parent, Vector3 localPosition, float characterSize, Color colour)
        {
            var go = new GameObject("Label: " + text);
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
            go.AddComponent<FaceCamera>();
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
            camera.farClipPlane = 500f;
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
