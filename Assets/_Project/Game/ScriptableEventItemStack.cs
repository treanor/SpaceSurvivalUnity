using UnityEngine;
using Obvious.Soap;

namespace Ship
{
    /// An item + the player's new total of it — the payload of the inventory-changed channel.
    [System.Serializable]
    public struct ItemStack
    {
        public ItemDefinition item;
        public int total;
        public ItemStack(ItemDefinition item, int total) { this.item = item; this.total = total; }
    }

    /// Soap channel: "the player's count of an item changed." PlayerInventory raises it; the
    /// QuestRunner listens — so the quest layer never holds a reference to the player's inventory.
    [CreateAssetMenu(fileName = "event_inventory_changed", menuName = "Ship/Events/Inventory Changed")]
    public class ScriptableEventItemStack : ScriptableEvent<ItemStack> { }
}
