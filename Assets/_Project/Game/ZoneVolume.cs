using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Trigger volume tagging a region of the ship with a ZoneId. Entering it as
    /// the player sets the host's CurrentZone.
    [RequireComponent(typeof(Collider))]
    public sealed class ZoneVolume : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ZoneId zone;

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c) c.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (host && other.CompareTag("Player")) host.CurrentZone = zone;
        }
    }
}
