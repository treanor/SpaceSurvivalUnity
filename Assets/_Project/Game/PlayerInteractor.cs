using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship
{
    /// First-person interact. Holding Interact while aiming at a RepairPoint
    /// repairs that system; otherwise, if standing in a faulted zone, it purges
    /// the fault there (exposure-gated by the host).
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] InputActionReference interactAction;
        [SerializeField] ShipSimulationHost host;

        public RepairPoint Current { get; private set; }
        public bool Repairing { get; private set; }
        public bool Purging { get; private set; }

        void OnEnable() { if (interactAction) interactAction.action.Enable(); }
        void OnDisable() { if (interactAction) interactAction.action.Disable(); }

        void Update()
        {
            Current = Raycast();
            bool held = interactAction && interactAction.action.IsPressed();

            Repairing = Current != null && held;
            if (Repairing) Current.RepairTick(Time.deltaTime);

            Purging = false;
            if (held && !Repairing && host != null)
            {
                int before = host.Simulation != null ? host.Simulation.FaultedZoneCount : 0;
                host.TryPurgeCurrentZone(Time.deltaTime);
                Purging = before > 0 && !host.IsOverwhelmed;
            }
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
