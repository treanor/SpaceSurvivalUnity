using UnityEngine;

namespace Ship.Player
{
    /// Keeps a world-space label turned toward the main camera, so it reads from any side.
    public sealed class FaceCamera : MonoBehaviour
    {
        Camera _camera;

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) transform.rotation = _camera.transform.rotation;
        }
    }
}
