using UnityEngine;
using Ship.Systems;

namespace Ship.Player
{
    /// Marks a region where there may be air to breathe. If something on the same object knows the
    /// state of the air (an IAirSource), the volume follows it; on its own it always has air.
    [RequireComponent(typeof(Collider))]
    public sealed class AirVolume : MonoBehaviour
    {
        [Tooltip("Where a suffocated player is put back. Empty = this volume's centre.")]
        [SerializeField] Transform respawnPoint;

        IAirSource _source;

        public bool Breathable => _source == null || _source.Breathable;
        public Vector3 RespawnPosition => respawnPoint != null ? respawnPoint.position : transform.position;

        void Awake() => _source = GetComponent<IAirSource>();

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }
    }
}
