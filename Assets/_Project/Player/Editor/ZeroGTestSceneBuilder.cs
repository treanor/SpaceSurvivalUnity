using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship.Player.EditorTools
{
    /// Builds the zero-g test scene from scratch: two rooms with air, an airless gap between them with
    /// a slab blocking the straight line, and a few girders to catch on the way round. Re-run it to
    /// regenerate the scene after changing the layout here.
    public static class ZeroGTestSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/ZeroGTest.unity";
        const string Mats = "Assets/Scalable Grid Prototype Materials/Materials/";
        const string InputActions = "Assets/InputSystem_Actions.inputactions";
        const float Wall = 0.5f;

        [MenuItem("Ship/Build Zero-G Test Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var grey = Mat("Light_Gray_Prototype");
            var dark = Mat("Dark_Gray_Prototype");
            var orange = Mat("Orange_Prototype");
            var green = Mat("Green_Prototype");
            var hull = Mat("Ground/Gray_Ground_Prototype");

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.14f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(35f, -40f, 0f);

            var world = new GameObject("World").transform;
            var interior = new Vector3(8f, 6f, 8f);
            Room("Room A (start)", world, new Vector3(0f, 0f, 0f), interior, +1, grey);
            Room("Room B (goal)", world, new Vector3(0f, 0f, 70f), interior, -1, green);

            var gap = new GameObject("Gap").transform;
            gap.SetParent(world);
            Box("Slab", gap, new Vector3(0f, 0f, 35f), new Vector3(16f, 16f, 1f), dark);
            Box("Girder 1", gap, new Vector3(10f, 3f, 20f), new Vector3(0.5f, 0.5f, 8f), orange);
            Box("Girder 2", gap, new Vector3(11f, 2f, 48f), new Vector3(0.5f, 0.5f, 8f), orange);
            Box("Girder 3", gap, new Vector3(-11f, -2f, 22f), new Vector3(0.5f, 8f, 0.5f), orange);
            Box("Girder 4", gap, new Vector3(-10f, 1f, 50f), new Vector3(8f, 0.5f, 0.5f), orange);
            Box("Hull", gap, new Vector3(0f, -14f, 35f), new Vector3(40f, 1f, 110f), hull);

            BuildPlayer(new Vector3(0f, 0f, 0f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[ZeroGTestSceneBuilder] Built " + ScenePath);
        }

        /// A hollow box room with a 3x3 doorway in the wall facing doorSign along z, filled with air.
        static void Room(string name, Transform parent, Vector3 centre, Vector3 size, int doorSign, Material mat)
        {
            var room = new GameObject(name).transform;
            room.SetParent(parent);
            room.position = centre;
            float w = size.x, h = size.y, d = size.z, t = Wall;
            const float doorW = 3f, doorH = 3f;

            Box("Floor", room, centre + new Vector3(0f, -(h + t) / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), mat);
            Box("Ceiling", room, centre + new Vector3(0f, (h + t) / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), mat);
            Box("Wall -X", room, centre + new Vector3(-(w + t) / 2f, 0f, 0f), new Vector3(t, h, d + 2f * t), mat);
            Box("Wall +X", room, centre + new Vector3((w + t) / 2f, 0f, 0f), new Vector3(t, h, d + 2f * t), mat);
            Box("Back wall", room, centre + new Vector3(0f, 0f, -doorSign * (d + t) / 2f), new Vector3(w, h, t), mat);

            float z = doorSign * (d + t) / 2f;
            float sideW = (w - doorW) / 2f, capH = (h - doorH) / 2f;
            Box("Door wall L", room, centre + new Vector3(-(doorW + sideW) / 2f, 0f, z), new Vector3(sideW, h, t), mat);
            Box("Door wall R", room, centre + new Vector3((doorW + sideW) / 2f, 0f, z), new Vector3(sideW, h, t), mat);
            Box("Door wall top", room, centre + new Vector3(0f, (doorH + capH) / 2f, z), new Vector3(doorW, capH, t), mat);
            Box("Door wall bottom", room, centre + new Vector3(0f, -(doorH + capH) / 2f, z), new Vector3(doorW, capH, t), mat);

            var air = new GameObject("Air");
            air.transform.SetParent(room);
            air.transform.position = centre;
            var trigger = air.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = size;
            air.AddComponent<AirVolume>();

            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(room);
            lamp.transform.position = centre + new Vector3(0f, h / 2f - 0.8f, 0f);
            lamp.type = LightType.Point;
            lamp.range = 14f;
            lamp.intensity = 6f;
            lamp.color = new Color(1f, 0.93f, 0.8f);
        }

        static void BuildPlayer(Vector3 position)
        {
            var player = new GameObject("Player") { tag = "Player" };
            player.transform.position = position;
            player.AddComponent<Rigidbody>().useGravity = false;
            player.AddComponent<SphereCollider>().radius = 0.4f;

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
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
        }

        static InputActionReference Action(string name)
        {
            var reference = AssetDatabase.LoadAllAssetsAtPath(InputActions).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.actionMap.name == "Player" && r.action.name == name);
            if (reference == null) Debug.LogError($"[ZeroGTestSceneBuilder] No Player/{name} action in {InputActions}.");
            return reference;
        }

        static Material Mat(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
            if (mat == null) Debug.LogError($"[ZeroGTestSceneBuilder] Missing material {name}.");
            return mat;
        }

        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.isStatic = true;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
