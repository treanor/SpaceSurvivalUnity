using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Soap event channel: "a system was restored". Repair consoles Raise it; the QuestRunner listens.
    [CreateAssetMenu(fileName = "event_system_restored", menuName = "Ship/Events/System Restored")]
    public class ScriptableEventShipSystemId : ScriptableEvent<ShipSystemId> { }
}
