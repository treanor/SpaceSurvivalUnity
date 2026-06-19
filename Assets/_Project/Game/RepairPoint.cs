using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Player-facing repair panel for one system. Routes hold-to-repair into
    /// the backing ShipSystem on the host's simulation.
    public sealed class RepairPoint : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ShipSystemId system;

        public ShipSystemId System => system;
        public float Condition => host.SystemFor(system).Condition;
        public void RepairTick(float dt) => host.SystemFor(system).Repair(dt);
    }
}
