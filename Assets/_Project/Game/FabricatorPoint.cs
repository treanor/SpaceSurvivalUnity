using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// A fabrication machine: turns raw materials into a named part — but only when powered. Press to
    /// fabricate: it consumes the recipe's inputs from the actor's inventory and produces the output.
    /// Power-gated against a system (the grid competes for power), so it only runs once the reactor's
    /// restored. The middle of the supply chain: scavenge → FABRICATE → install. Reads the actor's
    /// inventory — never holds a reference to the player.
    public sealed class FabricatorPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] FabricationRecipe recipe;
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ShipSystemId powerSystem = ShipSystemId.Reactor;
        [SerializeField, Range(0f, 1f)] float powerThreshold = 0.9f;

        bool Powered
        {
            get
            {
                if (host == null) return false;
                var s = host.SystemFor(powerSystem);
                return s != null && s.Condition >= powerThreshold;
            }
        }

        bool HasInputs(IInteractor actor)
            => recipe != null && recipe.input != null && actor != null && actor.Inventory != null
               && actor.Inventory.Count(recipe.input) >= recipe.inputCount;

        public InteractionKind Kind => InteractionKind.Press;
        public bool CanInteract(IInteractor actor) => recipe != null && recipe.output != null && Powered && HasInputs(actor);

        public string GetPrompt(IInteractor actor)
        {
            if (recipe == null || recipe.output == null) return "Fabricator";
            if (!Powered) return "Fabricator — no power";
            if (!HasInputs(actor)) return $"Need: {recipe.inputCount} {recipe.input.Label}";
            return $"Fabricate {recipe.output.Label}";
        }

        public void Interact(IInteractor actor, float dt)
        {
            if (!CanInteract(actor)) return;
            if (!actor.Inventory.Remove(recipe.input, recipe.inputCount)) return; // consume raw materials
            actor.Inventory.Add(recipe.output, recipe.outputCount);                // produce the part
        }
    }
}
