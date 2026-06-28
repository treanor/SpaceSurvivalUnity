using UnityEngine;
using Obvious.Soap;

namespace Ship
{
    /// Soap event channel: "an item was picked up". Emitters Raise it; the QuestRunner listens.
    [CreateAssetMenu(fileName = "event_item_pickup", menuName = "Ship/Events/Item Pickup")]
    public class ScriptableEventItemDefinition : ScriptableEvent<ItemDefinition> { }
}
