using UnityEngine;

namespace Ship
{
    /// Stub pickup that proves the Press verb: logs + destroys itself. Real inventory
    /// arrives with the supply-chain system later.
    public sealed class PickupPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemName = "Power Cell";

        public string Prompt => $"Pick up {itemName}";
        public bool CanInteract => true;
        public InteractionKind Kind => InteractionKind.Press;
        public void Interact(float dt)
        {
            Debug.Log($"[Pickup] {itemName}");
            Destroy(gameObject);
        }
    }
}
