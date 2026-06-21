using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// One scene to exercise the whole ship simulation by hand: every system shown
    /// as a gauge with buttons to stress it (fail/repair, seed/purge the fault, move
    /// the "player" between zones to watch exposure). No player, no art — a workbench.
    /// New systems get a row here as they come online. Runs in Play mode.
    public sealed class SystemsTestBench : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;

        static readonly ZoneId[] Zones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        void OnGUI()
        {
            if (!host || host.Simulation == null)
            {
                GUI.Box(new Rect(10, 10, 320, 40), "Enter Play mode to drive the systems.");
                return;
            }
            var sim = host.Simulation;

            GUILayout.BeginArea(new Rect(10, 10, 470, 560), GUI.skin.box);
            GUILayout.Label("SHIP SYSTEMS — TEST BENCH");
            GUILayout.Space(6);

            GUILayout.Label("— SYSTEMS —");
            SystemRow("Reactor", sim.Reactor);
            if (host.HasReactorModel)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Reactor setpoint: {host.OutputSetpoint:P0}", GUILayout.Width(220));
                if (GUILayout.Button("- ", GUILayout.Width(40))) host.OutputSetpoint = Mathf.Clamp01(host.OutputSetpoint - 0.1f);
                if (GUILayout.Button(" +", GUILayout.Width(40))) host.OutputSetpoint = Mathf.Clamp01(host.OutputSetpoint + 0.1f);
                GUILayout.EndHorizontal();
                GUILayout.Label($"Meltdown: {host.MeltdownProgress:P0}   {(host.HasReactorMeltedDown ? "*** MELTED DOWN ***" : "")}");
            }
            SystemRow("Life Support", sim.LifeSupport);
            GUILayout.Space(4);
            GUILayout.Label($"Power output : {sim.Power:0}");
            GUILayout.Label($"Oxygen       : {sim.Oxygen:P0}");
            GUILayout.Space(8);

            GUILayout.Label("— CRYO —");
            GUILayout.Label($"Souls {sim.CryoBay.SoulsRemaining}/{sim.CryoBay.SoulsTotal}   {(sim.CryoBay.AtRisk ? "AT RISK" : "stable")}");
            GUILayout.Space(8);

            GUILayout.Label("— LIFE SUPPORT / ATMOSPHERE —");
            if (host.HasAtmosphere)
            {
                GUILayout.Label($"O2 reserve: {host.O2Reserve:P0}");
                foreach (var z in Zones)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{z}: O2 {host.ZoneO2(z):P0}  CO2 {host.ZoneCO2(z):P0}  {(host.ZoneBreathable(z) ? "OK" : "FOUL")}", GUILayout.Width(280));
                    bool m = host.ZoneMaintained(z);
                    if (GUILayout.Button(m ? "maintained" : "OFF", GUILayout.Width(90))) host.SetZoneMaintained(z, !m);
                    if (GUILayout.Button("flood", GUILayout.Width(60))) host.FloodZone(z);
                    GUILayout.EndHorizontal();
                }
            }
            else GUILayout.Label("(atmosphere not enabled on host)");
            GUILayout.Space(8);

            GUILayout.Label("— THERMAL / COOLING —");
            if (host.HasThermal)
            {
                SystemRow("Cooling", sim.SystemFor(ShipSystemId.Cooling));
                GUILayout.Label($"Cooling capacity : {host.CoolingCapacity:0}");
                GUILayout.Label($"Reactor temp : {host.ReactorTemp:P0}   throttle {host.ReactorThrottle:P0}");
                GUILayout.Label($"Cryo temp    : {host.CryoTemp:P0}   {(host.CryoOverheating ? "OVERHEATING" : "")}");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Cooling to: reactor {host.ReactorShare:P0} / cryo {(1f - host.ReactorShare):P0}", GUILayout.Width(280));
                if (GUILayout.Button("<< reactor", GUILayout.Width(95))) host.ReactorShare = Mathf.Clamp01(host.ReactorShare + 0.1f);
                if (GUILayout.Button("cryo >>", GUILayout.Width(95))) host.ReactorShare = Mathf.Clamp01(host.ReactorShare - 0.1f);
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("(cooling not enabled on host)");
            GUILayout.Space(8);

            GUILayout.Label("— SPREADING FAULT —");
            if (host.SpreadingMode)
            {
                foreach (var z in Zones)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{z}{(sim.IsZoneFaulted(z) ? "  [FAULT]" : "")}", GUILayout.Width(200));
                    if (GUILayout.Button("Seed", GUILayout.Width(70))) sim.SeedFault(z);
                    if (GUILayout.RepeatButton("Purge (hold)", GUILayout.Width(150))) sim.PurgeTick(z, Time.deltaTime);
                    GUILayout.EndHorizontal();
                }
                GUILayout.Label($"Faulted zones: {sim.FaultedZoneCount}   Extinguished: {sim.IsFaultExtinguished}");
            }
            else GUILayout.Label("(fault parked — re-enable on the host's 'enableFault')");
            GUILayout.Space(8);

            GUILayout.Label("— PLAYER POSITION (exposure) —");
            GUILayout.Label($"In zone: {host.CurrentZone}   Exposure {host.ExposureValue:P0}   {(host.IsOverwhelmed ? "OVERWHELMED" : "")}");
            GUILayout.BeginHorizontal();
            foreach (var z in Zones)
                if (GUILayout.Button(z.ToString(), GUILayout.Width(110))) host.CurrentZone = z;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        void SystemRow(string label, ShipSystem s)
        {
            if (s == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {s.Condition:P0}  {(s.IsOnline ? "ONLINE" : "OFFLINE")}", GUILayout.Width(230));
            if (GUILayout.Button("Fail", GUILayout.Width(70))) s.Trip();
            if (GUILayout.Button("Repair", GUILayout.Width(90))) s.Repair(100f);
            GUILayout.EndHorizontal();
        }
    }
}
