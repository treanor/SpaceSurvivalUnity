using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Player-facing repair console for one system. Implements IInteractable (hold-to-repair).
    public sealed class RepairPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ShipSystemId system;

        public ShipSystemId System => system;
        public float Condition => host.SystemFor(system).Condition;
        public void RepairTick(float dt) => host.SystemFor(system).Repair(dt);

        public string Prompt => $"Repair {system}";
        public bool CanInteract
        {
            get
            {
                if (host == null) return false;
                var s = host.SystemFor(system);
                return s != null && s.Condition < 1f && !s.Disabled;
            }
        }
        public InteractionKind Kind => InteractionKind.Hold;
        public void Interact(float dt) => RepairTick(dt);
    }
}
