using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// A fabrication machine: turns raw materials into a named part — but only when the grid feeds it.
    /// It registers as a consumer on the ship's power grid and runs when its satisfaction meets the
    /// threshold, so it comes alive once the reactor's restored. Press to fabricate: consumes the
    /// recipe's inputs from the actor's inventory and produces the output. The middle of the supply
    /// chain: scavenge → FABRICATE → install. Reads the actor's inventory — never holds the player.
    public sealed class FabricatorPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] FabricationRecipe recipe;
        [SerializeField] ShipSimulationHost host;
        [Tooltip("Steady draw on the grid. Keep 0 until ThermalModel has passive dissipation — any extra demand " +
                 "browns out cooling's share of the grid, and the reactor overheats to meltdown.")]
        [SerializeField, Min(0f)] float powerDemand = 0f;
        [SerializeField, Range(0f, 1f)] float powerThreshold = 0.75f;

        PowerConsumer _power;

        // Start, not OnEnable: the host builds the sim in its Awake, and every Awake runs before any Start.
        void Start()
        {
            if (host != null && host.Simulation != null)
                _power = host.Simulation.Grid.AddConsumer(name, powerDemand);
        }

        void OnDestroy()
        {
            if (_power != null && host != null && host.Simulation != null)
                host.Simulation.Grid.RemoveConsumer(_power);
        }

        bool Powered => _power != null && _power.IsPowered(powerThreshold);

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
