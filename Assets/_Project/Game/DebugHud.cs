using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Throwaway IMGUI readout of ship state. Replaced by diegetic panels later.
    public sealed class DebugHud : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] SliceOutcome outcome;

        static readonly ZoneId[] Zones =
            { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        void OnGUI()
        {
            if (!host || host.Simulation == null) return;
            var sim = host.Simulation;

            GUILayout.BeginArea(new Rect(10, 10, 380, 230), GUI.skin.box);
            GUILayout.Label($"POWER     {sim.Power:0}   reactor {sim.Reactor.Condition:P0}");
            GUILayout.Label($"OXYGEN    {sim.Oxygen:P0}");
            GUILayout.Label($"LIFE SUP  {sim.LifeSupport.Condition:P0}  {(sim.LifeSupport.IsOnline ? "ONLINE" : "OFFLINE")}");
            GUILayout.Label($"SOULS     {sim.CryoBay.SoulsRemaining}/{sim.CryoBay.SoulsTotal}  {(sim.CryoBay.AtRisk ? "AT RISK" : "stable")}");

            if (host.SpreadingMode)
            {
                string zones = "";
                foreach (var z in Zones)
                    zones += $"{z}{(sim.IsZoneFaulted(z) ? "[FAULT]" : "")}  ";
                GUILayout.Label($"FAULT     {sim.FaultedZoneCount} zone(s): {zones}");
                GUILayout.Label($"YOU IN    {host.CurrentZone}");
                GUILayout.Label($"EXPOSURE  {host.ExposureValue:P0}  {(host.IsOverwhelmed ? "OVERWHELMED — fall back!" : "")}");
            }

            if (interactor && interactor.Purging) GUILayout.Label("[hold] PURGING zone...");
            else if (interactor && interactor.Current != null)
                GUILayout.Label($"[hold] repairing {interactor.Current.System}: {interactor.Current.Condition:P0}");
            if (outcome) GUILayout.Label($"STATUS    {outcome.Current}");
            GUILayout.EndArea();
        }
    }
}
