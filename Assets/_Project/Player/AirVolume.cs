using UnityEngine;

namespace Ship.Player
{
    /// Marks a region as breathable air. A pure marker: the suit notices it, it does nothing itself.
    [RequireComponent(typeof(Collider))]
    public sealed class AirVolume : MonoBehaviour
    {
        [Tooltip("Where a suffocated player is put back. Empty = this volume's centre.")]
        [SerializeField] Transform respawnPoint;

        public Vector3 RespawnPosition => respawnPoint != null ? respawnPoint.position : transform.position;

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }
    }
}
