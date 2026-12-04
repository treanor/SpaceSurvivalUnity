using UnityEngine;

namespace Ship.Player
{
    /// Keeps a world-space label turned toward the main camera, so it reads from any side, and hides
    /// it beyond a distance so a big level isn't a wall of text.
    public sealed class FaceCamera : MonoBehaviour
    {
        [SerializeField, Min(0f)] float maxDistance = 60f; // 0 = always shown

        Camera _camera;
        Renderer _renderer;

        void Awake() => _renderer = GetComponent<Renderer>();

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if (_renderer != null && maxDistance > 0f)
                _renderer.enabled = (transform.position - _camera.transform.position).sqrMagnitude <= maxDistance * maxDistance;
        }
    }
}
