using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Install gate: a console that won't activate until the actor carries a required item. Until then
    /// the prompt reads "Need: X"; once they hold it, "Install X". Interacting consumes the item from
    /// the actor, brings the system online, and announces it. The repair is a payoff for *acquisition*.
    /// Reads the actor's inventory — never holds a reference to the player.
    public sealed class InstallPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] ItemDefinition requiredItem;
        [SerializeField] ShipSystemId system;
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ScriptableEventShipSystemId installed;

        bool _done;

        bool HasItem(IInteractor actor)
            => actor != null && actor.Inventory != null && requiredItem != null
               && actor.Inventory.Count(requiredItem) >= 1;

        public InteractionKind Kind => InteractionKind.Press;
        public bool CanInteract(IInteractor actor) => !_done && HasItem(actor);

        public string GetPrompt(IInteractor actor)
        {
            if (_done) return $"{system} online";
            if (requiredItem == null) return "Install";
            return HasItem(actor) ? $"Install {requiredItem.Label}" : $"Need: {requiredItem.Label}";
        }

        public void Interact(IInteractor actor, float dt)
        {
            if (_done || !HasItem(actor)) return;
            if (!actor.Inventory.Remove(requiredItem, 1)) return; // consume the part
            _done = true;
            if (host != null)
            {
                var s = host.SystemFor(system);
                if (s != null) s.Repair(9999f); // bring it fully online in the sim
            }
            if (installed != null) installed.Raise(system); // tell the AI / quests
        }
    }
}
