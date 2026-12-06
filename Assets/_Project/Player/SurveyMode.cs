using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship.Player
{
    /// A development aid for looking round the greybox ship. F1 toggles unlimited air and a much faster
    /// thruster and push-off. F2 jumps to a viewpoint outside the hull (turning survey mode on), and
    /// back to where you were. F3 toggles walking under gravity. Not part of the game.
    [RequireComponent(typeof(ZeroGController), typeof(SuitLifeSupport))]
    public sealed class SurveyMode : MonoBehaviour
    {
        [SerializeField, Min(1f)] float speedScale = 5f;
        [SerializeField, Min(1f)] float outsideSpeedScale = 20f;
        [SerializeField] Vector3 outsideViewpoint = new Vector3(-260f, 130f, 520f);
        [Tooltip("Start under gravity with unlimited air: for scenes that are only there to be walked round.")]
        [SerializeField] bool startWalking;

        public bool On { get; private set; }
        public bool Outside { get; private set; }

        Vector3 _cameFrom;

        void Start() { if (startWalking) SetWalking(true); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) Set(!On);
            if (kb.f2Key.wasPressedThisFrame) GoOutside(!Outside);
            if (kb.f3Key.wasPressedThisFrame) SetWalking(!Walking);
        }

        public void Set(bool on)
        {
            On = on;
            GetComponent<ZeroGController>().SpeedScale = !on ? 1f : Outside ? outsideSpeedScale : speedScale;
            GetComponent<SuitLifeSupport>().Unlimited = on;
        }

        public bool Walking => GetComponent<ZeroGController>().Walking;

        /// Walking under gravity, with unlimited air so you can look round at leisure.
        public void SetWalking(bool walking)
        {
            if (walking && Outside) return; // nothing to stand on out there
            GetComponent<ZeroGController>().Walking = walking;
            GetComponent<SuitLifeSupport>().Unlimited = walking || On;
        }

        public void GoOutside(bool outside)
        {
            var controller = GetComponent<ZeroGController>();
            if (outside) controller.Walking = false;
            if (outside) _cameFrom = transform.position;
            Outside = outside;
            controller.Teleport(outside ? outsideViewpoint : _cameFrom);
            Set(outside || On);
        }
    }
}
