using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Player-facing repair console for one system (hold-to-repair). Announces "restored" once when it
    /// reaches full. Doesn't read the actor.
    public sealed class RepairPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ShipSystemId system;
        [SerializeField] ScriptableEventShipSystemId restored; // announced once when fully repaired

        bool _announced;

        public ShipSystemId System => system;
        public float Condition => host.SystemFor(system).Condition;
        public void RepairTick(float dt) => host.SystemFor(system).Repair(dt);

        public InteractionKind Kind => InteractionKind.Hold;
        public string GetPrompt(IInteractor actor) => $"Repair {system}";

        public bool CanInteract(IInteractor actor)
        {
            if (host == null) return false;
            var s = host.SystemFor(system);
            return s != null && s.Condition < 1f && !s.Disabled;
        }

        public void Interact(IInteractor actor, float dt)
        {
            RepairTick(dt);
            // Ring the "system restored" bell once, the moment it reaches full.
            if (!_announced && Condition >= 1f)
            {
                _announced = true;
                if (restored != null) restored.Raise(system);
            }
        }
    }
}
