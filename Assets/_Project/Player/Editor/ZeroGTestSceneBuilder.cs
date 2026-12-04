using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ship.Player.EditorTools
{
    /// Builds the zero-g test scene from scratch: two rooms with air, an airless gap between them with
    /// a slab blocking the straight line, and a few girders to catch on the way round. Re-run it to
    /// regenerate the scene after changing the layout here.
    public static class ZeroGTestSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/ZeroGTest.unity";

        [MenuItem("Ship/Build Zero-G Test Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Greybox.SpaceLighting();

            var world = new GameObject("World").transform;
            var interior = new Vector3(8f, 6f, 8f);
            Greybox.Room("Room A (start)", world, new Vector3(0f, 0f, 0f), interior, 0f, Greybox.Mat("Light_Gray_Prototype"));
            Greybox.Room("Room B (goal)", world, new Vector3(0f, 0f, 70f), interior, 180f, Greybox.Mat("Green_Prototype"));

            var gap = new GameObject("Gap").transform;
            gap.SetParent(world);
            var orange = Greybox.Mat("Orange_Prototype");
            Greybox.Box("Slab", gap, new Vector3(0f, 0f, 35f), new Vector3(16f, 16f, 1f), Greybox.Mat("Dark_Gray_Prototype"));
            Greybox.Box("Girder 1", gap, new Vector3(10f, 3f, 20f), new Vector3(0.5f, 0.5f, 8f), orange);
            Greybox.Box("Girder 2", gap, new Vector3(11f, 2f, 48f), new Vector3(0.5f, 0.5f, 8f), orange);
            Greybox.Box("Girder 3", gap, new Vector3(-11f, -2f, 22f), new Vector3(0.5f, 8f, 0.5f), orange);
            Greybox.Box("Girder 4", gap, new Vector3(-10f, 1f, 50f), new Vector3(8f, 0.5f, 0.5f), orange);
            Greybox.Box("Hull", gap, new Vector3(0f, -14f, 35f), new Vector3(40f, 1f, 110f), Greybox.Mat("Ground/Gray_Ground_Prototype"));

            Greybox.Player(Vector3.zero, out _);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[ZeroGTestSceneBuilder] Built " + ScenePath);
        }
    }
}
