using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Greybox ship readout (top-right): souls still alive, whether the sleepers' air is holding, and
    /// the condition of each system. The stakes, visible while you work.
    public sealed class ShipStatusHud : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;

        void OnGUI()
        {
            if (host == null || host.Simulation == null) return;
            var sim = host.Simulation;
            var label = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };

            float w = 250f, x = Screen.width - w - 20f, y = 12f;
            GUILayout.BeginArea(new Rect(x, y, w, 60f + 22f * sim.Systems.Count), GUI.skin.box);
            string souls = $"<b>SOULS</b>  {sim.Cryo.SoulsRemaining} / {sim.Cryo.SoulsTotal}";
            if (sim.Cryo.SoulsRemaining > 0 && sim.Cryo.AtRisk) souls += "   <color=#FF4030><b>DYING</b></color>";
            GUILayout.Label(souls, label);
            bool air = sim.Atmosphere.Breathable(sim.CryoZone);
            GUILayout.Label($"Cryo air  {(air ? "<color=#7CFC7C>holding</color>" : "<color=#FF4030>foul</color>")}  ({sim.Atmosphere.O2(sim.CryoZone):P0} O2)", label);
            foreach (var s in sim.Systems)
                GUILayout.Label($"{s.Id}  {s.Condition:P0}", label);
            GUILayout.EndArea();
        }
    }
}
