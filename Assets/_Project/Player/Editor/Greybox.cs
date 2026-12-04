using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship.Player.EditorTools
{
    /// Shared pieces for the code-built greybox scenes: boxes, air-filled rooms, the zero-g player,
    /// labels and the harsh space lighting. Scene builders compose these.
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

        /// Black sky, dim flat ambient, one hard sun.
        public static void SpaceLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.14f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(35f, -40f, 0f);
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

        /// A hollow box room filled with air, with a 3x3 doorway in its local +z wall. Yaw turns the
        /// whole room, so yaw 180 puts the door on -z. Returns the room root; children use local coords.
        public static Transform Room(string name, Transform parent, Vector3 centre, Vector3 size, float yaw, Material mat)
        {
            var room = new GameObject(name).transform;
            room.SetParent(parent, false);
            room.localPosition = centre;
            room.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float w = size.x, h = size.y, d = size.z, t = Wall;
            const float doorW = 3f, doorH = 3f;

            Box("Floor", room, new Vector3(0f, -(h + t) / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), mat);
            Box("Ceiling", room, new Vector3(0f, (h + t) / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), mat);
            Box("Wall -X", room, new Vector3(-(w + t) / 2f, 0f, 0f), new Vector3(t, h, d + 2f * t), mat);
            Box("Wall +X", room, new Vector3((w + t) / 2f, 0f, 0f), new Vector3(t, h, d + 2f * t), mat);
            Box("Back wall", room, new Vector3(0f, 0f, -(d + t) / 2f), new Vector3(w, h, t), mat);

            float z = (d + t) / 2f;
            float sideW = (w - doorW) / 2f, capH = (h - doorH) / 2f;
            Box("Door wall L", room, new Vector3(-(doorW + sideW) / 2f, 0f, z), new Vector3(sideW, h, t), mat);
            Box("Door wall R", room, new Vector3((doorW + sideW) / 2f, 0f, z), new Vector3(sideW, h, t), mat);
            Box("Door wall top", room, new Vector3(0f, (doorH + capH) / 2f, z), new Vector3(doorW, capH, t), mat);
            Box("Door wall bottom", room, new Vector3(0f, -(doorH + capH) / 2f, z), new Vector3(doorW, capH, t), mat);

            var air = new GameObject("Air");
            air.transform.SetParent(room, false);
            var trigger = air.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = size;
            air.AddComponent<AirVolume>();

            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(room, false);
            lamp.transform.localPosition = new Vector3(0f, h / 2f - 0.8f, 0f);
            lamp.type = LightType.Point;
            lamp.range = 14f;
            lamp.intensity = 6f;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            return room;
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

        /// The zero-g player: body, camera, controller, suit and suit HUD, with input wired.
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
