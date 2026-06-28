using UnityEditor;
using UnityEngine;

namespace Ship.EditorTools
{
    /// Debug inspector for PlayerInventory: the held items are a runtime C# dictionary (not serialized),
    /// so the default inspector can't show them. This lists them live while in Play mode.
    [CustomEditor(typeof(PlayerInventory))]
    public class PlayerInventoryEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Held Items (runtime)", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play mode to see what the player is carrying.", MessageType.Info);
                return;
            }

            var counts = ((PlayerInventory)target).Inventory.Counts;
            if (counts.Count == 0)
            {
                EditorGUILayout.LabelField("(empty)");
            }
            else
            {
                foreach (var kv in counts)
                    EditorGUILayout.LabelField("• " + kv.Key.Label, kv.Value.ToString());
            }

            Repaint(); // keep the readout live as items change
        }
    }
}
