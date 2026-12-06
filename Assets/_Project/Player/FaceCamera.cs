using UnityEngine;

namespace Ship.Player
{
    /// Keeps a world-space label turned toward the main camera, so it reads from any side, and hides
    /// it beyond a distance (or outside a box around its compartment) so a big level isn't a wall of text.
    public sealed class FaceCamera : MonoBehaviour
    {
        [SerializeField, Min(0f)] float maxDistance = 60f; // 0 = always shown
        [Tooltip("If set, the label shows only while the camera is inside this box around the parent (half extents), whatever the distance.")]
        [SerializeField] Vector3 showWithin;

        Camera _camera;
        Renderer _renderer;

        void Awake() => _renderer = GetComponent<Renderer>();

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if (_renderer == null) return;
            if (showWithin != Vector3.zero && transform.parent != null)
            {
                Vector3 d = _camera.transform.position - transform.parent.position;
                _renderer.enabled = Mathf.Abs(d.x) <= showWithin.x && Mathf.Abs(d.y) <= showWithin.y && Mathf.Abs(d.z) <= showWithin.z;
            }
            else if (maxDistance > 0f)
                _renderer.enabled = (transform.position - _camera.transform.position).sqrMagnitude <= maxDistance * maxDistance;
        }
    }
}
