using UnityEngine;

namespace Ship
{
    /// Pickup emitter (the "scrap pile's doorbell"). On interact it announces the item on the pickup
    /// channel and removes itself. Doesn't read the actor — it just rings the bell; the listener adds
    /// it to inventory.
    public sealed class PickupPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] ItemDefinition item;
        [SerializeField] ScriptableEventItemDefinition pickedUp;

        public InteractionKind Kind => InteractionKind.Press;
        public bool CanInteract(IInteractor actor) => item != null;
        public string GetPrompt(IInteractor actor) => item != null ? $"Pick up {item.Label}" : "Pick up";

        public void Interact(IInteractor actor, float dt)
        {
            if (pickedUp != null) pickedUp.Raise(item);
            else Debug.LogWarning($"[PickupPoint] {name} has no pickup event channel assigned.");
            Destroy(gameObject);
        }
    }
}
