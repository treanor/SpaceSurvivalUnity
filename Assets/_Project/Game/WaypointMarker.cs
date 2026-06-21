using System;
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Greybox waypoint: a serialized ZoneId -> marker map. Enables the marker for the
    /// director's current Target, hides the rest. Stand-in for a real map.
    public sealed class WaypointMarker : MonoBehaviour
    {
        [Serializable]
        public struct ZoneMarker
        {
            public ZoneId zone;
            public GameObject marker;
        }

        [SerializeField] MissionDirectorHost director;
        [SerializeField] ZoneMarker[] markers;

        void Update()
        {
            if (director == null) return;
            bool show = director.HasTarget;
            var target = director.Target;

            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i].marker == null) continue;
                bool active = show && markers[i].zone == target;
                if (markers[i].marker.activeSelf != active) markers[i].marker.SetActive(active);
            }
        }
    }
}
