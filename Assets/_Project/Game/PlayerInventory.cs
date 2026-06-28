using UnityEngine;

namespace Ship
{
    /// The player's held items as a scene component: holds the plain-C# Inventory model, feeds it from
    /// the pickup channel, and announces every change on the inventory-changed channel so observers
    /// (the QuestRunner) can react without holding a reference to the player. Install consoles read the
    /// inventory through the interactor, not from here.
    public sealed class PlayerInventory : MonoBehaviour
    {
        [SerializeField] ScriptableEventItemDefinition itemPickedUp;
        [SerializeField] ScriptableEventItemStack inventoryChanged;

        readonly Inventory _inventory = new Inventory();
        public Inventory Inventory => _inventory;

        void OnEnable()
        {
            if (itemPickedUp != null) itemPickedUp.OnRaised += OnPickup;
            _inventory.Changed += OnChanged;
        }

        void OnDisable()
        {
            if (itemPickedUp != null) itemPickedUp.OnRaised -= OnPickup;
            _inventory.Changed -= OnChanged;
        }

        void OnPickup(ItemDefinition item) => _inventory.Add(item, 1);

        void OnChanged(ItemDefinition item, int total)
        {
            if (inventoryChanged != null) inventoryChanged.Raise(new ItemStack(item, total));
        }
    }
}
