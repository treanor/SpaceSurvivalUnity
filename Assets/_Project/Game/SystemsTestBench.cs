using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// One scene to exercise the whole ship simulation by hand: every system as a row with fail/repair,
    /// plus the reactor, grid, atmosphere, thermal and fault controls, and a "player" you move between
    /// zones to watch exposure. No player, no art — a workbench. Systems rows come from the registry,
    /// so a new system shows up here automatically. Runs in Play mode.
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

            GUILayout.BeginArea(new Rect(10, 10, 470, 600), GUI.skin.box);
            GUILayout.Label("SHIP SYSTEMS — TEST BENCH");
            GUILayout.Space(6);

            GUILayout.Label("— SYSTEMS —");
            foreach (var s in sim.Systems) SystemRow(s);
            GUILayout.Space(4);

            GUILayout.Label("— REACTOR / GRID —");
            var rc = sim.ReactorControl;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Setpoint: {rc.OutputSetpoint:P0}", GUILayout.Width(220));
            if (GUILayout.Button("- ", GUILayout.Width(40))) rc.OutputSetpoint -= 0.1f;
            if (GUILayout.Button(" +", GUILayout.Width(40))) rc.OutputSetpoint += 0.1f;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Meltdown: {rc.MeltdownProgress:P0}   {(rc.HasMeltedDown ? "*** MELTED DOWN ***" : "")}");
            GUILayout.Label($"Power {sim.Power:0} / demand {sim.Grid.TotalDemand:0}   satisfaction {sim.Grid.Satisfaction:P0}");
            GUILayout.Space(8);

            GUILayout.Label("— CRYO —");
            GUILayout.Label($"Souls {sim.Cryo.SoulsRemaining}/{sim.Cryo.SoulsTotal}   {(sim.Cryo.AtRisk ? "AT RISK" : "stable")}");
            GUILayout.Space(8);

            GUILayout.Label("— ATMOSPHERE —");
            var atmo = sim.Atmosphere;
            GUILayout.Label($"O2 reserve: {atmo.O2Reserve:P0}");
            foreach (var z in atmo.Zones)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{z}: O2 {atmo.O2(z):P0}  CO2 {atmo.CO2(z):P0}  {(atmo.Breathable(z) ? "OK" : "FOUL")}", GUILayout.Width(280));
                bool m = atmo.IsMaintained(z);
                if (GUILayout.Button(m ? "maintained" : "OFF", GUILayout.Width(90))) atmo.SetMaintained(z, !m);
                if (GUILayout.Button("flood", GUILayout.Width(60))) atmo.FloodZone(z);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);

            GUILayout.Label("— THERMAL / COOLING —");
            var th = sim.Thermal;
            GUILayout.Label($"Cooling capacity : {sim.CoolingCapacity:0}");
            GUILayout.Label($"Reactor temp : {th.ReactorTemp:P0}   throttle {th.ReactorThrottle:P0}");
            GUILayout.Label($"Cryo temp    : {th.CryoTemp:P0}   {(th.CryoOverheating ? "OVERHEATING" : "")}");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Cooling to: reactor {th.ReactorShare:P0} / cryo {(1f - th.ReactorShare):P0}", GUILayout.Width(280));
            if (GUILayout.Button("<< reactor", GUILayout.Width(95))) th.ReactorShare += 0.1f;
            if (GUILayout.Button("cryo >>", GUILayout.Width(95))) th.ReactorShare -= 0.1f;
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            GUILayout.Label("— SPREADING FAULT —");
            foreach (var z in Zones)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{z}{(sim.Fault.IsFaulted(z) ? "  [FAULT]" : "")}", GUILayout.Width(200));
                if (GUILayout.Button("Seed", GUILayout.Width(70))) sim.Fault.Seed(z);
                if (GUILayout.RepeatButton("Purge (hold)", GUILayout.Width(150))) sim.Fault.PurgeTick(z, Time.deltaTime);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"Faulted zones: {sim.Fault.FaultedCount}   Extinguished: {sim.Fault.IsExtinguished}");
            GUILayout.Space(8);

            GUILayout.Label("— PLAYER POSITION (exposure) —");
            var ex = host.Exposure;
            GUILayout.Label($"In zone: {host.CurrentZone}   Exposure {ex.Value:P0}   {(ex.IsOverwhelmed ? "OVERWHELMED" : "")}");
            GUILayout.BeginHorizontal();
            foreach (var z in Zones)
                if (GUILayout.Button(z.ToString(), GUILayout.Width(110))) host.CurrentZone = z;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        static void SystemRow(ShipSystem s)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{s.Id}: {s.Condition:P0}  {(s.IsOnline ? "ONLINE" : "OFFLINE")}", GUILayout.Width(230));
            if (GUILayout.Button("Fail", GUILayout.Width(70))) s.Trip();
            if (GUILayout.Button("Restore", GUILayout.Width(90))) s.Restore();
            GUILayout.EndHorizontal();
        }
    }
}
