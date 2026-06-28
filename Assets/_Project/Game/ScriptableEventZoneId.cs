using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Soap event channel: "the player entered a zone". Zone triggers Raise it; the QuestRunner listens.
    [CreateAssetMenu(fileName = "event_zone_entered", menuName = "Ship/Events/Zone Entered")]
    public class ScriptableEventZoneId : ScriptableEvent<ZoneId> { }
}
