using System.Collections.Generic;
using UnityEngine;
using Ship.Systems;
using Ship.AI;

namespace Ship
{
    /// Thin seam: each frame builds a ShipSnapshot from the running sim, ticks the
    /// MissionDirector, applies its command (seeding the fault), and exposes
    /// objective/subtitle/waypoint state for greybox presentation to read directly.
    public sealed class MissionDirectorHost : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ZoneId faultSeedZone = ZoneId.Corridor;

        MissionDirector _director;
        readonly Queue<string> _subtitles = new Queue<string>();

        public string CurrentObjective { get; private set; } = "";
        public bool HasTarget { get; private set; }
        public ZoneId Target { get; private set; }
        public bool IsComplete { get; private set; }
        public Queue<string> Subtitles => _subtitles;

        void Awake() => _director = new MissionDirector(faultSeedZone);

        void Update()
        {
            if (host == null || host.Simulation == null) return;
            var sim = host.Simulation;

            var snapshot = new ShipSnapshot(
                sim.Power, sim.Oxygen,
                sim.Reactor.Condition, sim.LifeSupport.Condition,
                sim.FaultedZoneCount, sim.IsFaultExtinguished,
                host.CurrentZone, sim.CryoBay.SoulsRemaining);

            var state = _director.Tick(snapshot, Time.deltaTime);

            CurrentObjective = state.ObjectiveText;
            HasTarget = state.HasTarget;
            Target = state.Target;
            IsComplete = state.IsComplete;

            if (state.NewLines != null)
                foreach (var line in state.NewLines) _subtitles.Enqueue(line);

            if (state.Command.Kind == DirectorCommandKind.SeedFault)
                sim.SeedFault(state.Command.Zone);
        }
    }
}
