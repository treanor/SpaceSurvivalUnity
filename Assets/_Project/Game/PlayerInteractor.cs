using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship
{
    /// First-person interact. Raycasts for an IInteractable under the reticle and fires its verb,
    /// passing itself (the actor) so the target can read what the player carries. Holding while NOT
    /// aimed at an interactable purges the current faulted zone (parked while the fault is disabled).
    public sealed class PlayerInteractor : MonoBehaviour, IInteractor
    {
        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] InputActionReference interactAction;
        [SerializeField] ShipSimulationHost host;
        [SerializeField] PlayerInventory playerInventory;

        public IInteractable Current { get; private set; }
        public bool Purging { get; private set; }

        // The actor's context handed to interactables.
        public Inventory Inventory => playerInventory != null ? playerInventory.Inventory : null;

        void Awake() { if (playerInventory == null) playerInventory = GetComponent<PlayerInventory>(); }
        void OnEnable() { if (interactAction) interactAction.action.Enable(); }
        void OnDisable() { if (interactAction) interactAction.action.Disable(); }

        void Update()
        {
            Current = Raycast();
            var action = interactAction != null ? interactAction.action : null;

            if (Current != null && action != null && Current.CanInteract(this))
            {
                if (Current.Kind == InteractionKind.Hold && action.IsPressed())
                    Current.Interact(this, Time.deltaTime);
                else if (Current.Kind == InteractionKind.Press && action.WasPressedThisFrame())
                    Current.Interact(this, Time.deltaTime);
            }

            Purging = false;
            bool held = action != null && action.IsPressed();
            if (held && Current == null && host != null)
            {
                int before = host.Simulation != null ? host.Simulation.FaultedZoneCount : 0;
                host.TryPurgeCurrentZone(Time.deltaTime);
                Purging = before > 0 && !host.IsOverwhelmed;
            }
        }

        IInteractable Raycast()
        {
            if (!playerCamera) return null;
            var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            return Physics.Raycast(ray, out var hit, reach)
                ? hit.collider.GetComponentInParent<IInteractable>()
                : null;
        }
    }
}
