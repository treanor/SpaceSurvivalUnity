using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Zone emitter (the "doorway's doorbell"). A trigger volume that announces when the player enters
    /// its zone. Place one per zone. Knows nothing about quests — it just rings the bell.
    [RequireComponent(typeof(Collider))]
    public sealed class WorldZoneTrigger : MonoBehaviour
    {
        [SerializeField] ZoneId zone;
        [SerializeField] ScriptableEventZoneId entered;
        [SerializeField] string playerTag = "Player";

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            if (entered != null) entered.Raise(zone);
            else Debug.LogWarning($"[WorldZoneTrigger] {name} has no zone event channel assigned.");
        }
    }
}
