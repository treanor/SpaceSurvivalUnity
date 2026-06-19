using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship
{
    /// First-person interact: raycast forward; while the Interact action is
    /// held and a RepairPoint is in the reticle, repair it.
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] InputActionReference interactAction;

        public RepairPoint Current { get; private set; }
        public bool Repairing { get; private set; }

        void OnEnable() { if (interactAction) interactAction.action.Enable(); }
        void OnDisable() { if (interactAction) interactAction.action.Disable(); }

        void Update()
        {
            Current = Raycast();
            bool held = interactAction && interactAction.action.IsPressed();
            Repairing = Current != null && held;
            if (Repairing) Current.RepairTick(Time.deltaTime);
        }

        RepairPoint Raycast()
        {
            if (!playerCamera) return null;
            var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            return Physics.Raycast(ray, out var hit, reach)
                ? hit.collider.GetComponentInParent<RepairPoint>()
                : null;
        }
    }
}
