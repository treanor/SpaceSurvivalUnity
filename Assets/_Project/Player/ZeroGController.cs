using UnityEngine;
using UnityEngine.InputSystem;
using Ship.Systems;

namespace Ship.Player
{
    public enum ZeroGState { Drifting, Gripping }

    /// One frame of what the player is asking for, however it was read.
    public struct ZeroGInput
    {
        public Vector2 Move;
        public bool Grab, Push, Descend;
    }

    /// First-person weightless movement. You are either DRIFTING (coasting; the suit thruster nudges
    /// you while it has charge) or GRIPPING a surface (hold grab near anything solid: you stop, can
    /// crawl along it, and can charge a push-off that launches you where you look).
    /// A thin seam: input and physics here, the maths in ZeroGMotion, the charge in SuitThruster.
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class ZeroGController : MonoBehaviour
    {
        [Header("Refs")]
        [Tooltip("The camera transform. It carries all look rotation; the body itself never rotates.")]
        [SerializeField] Transform view;
        [SerializeField] InputActionReference moveAction;
        [SerializeField] InputActionReference lookAction;
        [Tooltip("Hold near a surface to grip it.")]
        [SerializeField] InputActionReference grabAction;
        [Tooltip("Gripping: hold to charge a push-off, release to launch. Drifting: thrust up.")]
        [SerializeField] InputActionReference pushAction;
        [Tooltip("Drifting: thrust down.")]
        [SerializeField] InputActionReference descendAction;

        [Header("Look")]
        [SerializeField, Min(0.01f)] float lookSensitivity = 0.12f; // degrees per pixel of mouse travel

        [Header("Grip and crawl")]
        [Tooltip("How far from the body's centre a surface can be and still be grabbed.")]
        [SerializeField, Min(0.5f)] float grabReach = 1.3f;
        [Tooltip("Distance from the surface the body settles at while gripping.")]
        [SerializeField, Min(0.45f)] float holdDistance = 0.6f;
        [SerializeField, Min(0f)] float crawlSpeed = 1.5f;

        [Header("Push-off")]
        [SerializeField, Min(0f)] float minPushSpeed = 1.5f;
        [SerializeField, Min(0f)] float maxPushSpeed = 6f;
        [SerializeField, Min(0.05f)] float fullChargeSeconds = 1f;

        [Header("Thruster")]
        [SerializeField, Min(0f)] float thrusterAccel = 1.5f;
        [SerializeField, Min(0f)] float thrusterMaxSpeed = 3f;
        [SerializeField, Min(0.1f)] float thrusterSeconds = 8f;

        [Header("Walking (a test aid: pretend the gravity plant works)")]
        [SerializeField, Min(0f)] float walkSpeed = 4.5f;
        [SerializeField, Min(1f)] float sprintMultiplier = 2.5f;
        [SerializeField, Min(0.5f)] float eyeHeight = 1.7f;
        [SerializeField, Min(0f)] float jumpSpeed = 4.5f;
        [SerializeField, Min(0f)] float gravity = 9.81f;

        [Header("Drift")]
        [SerializeField, Min(0f)] float dampingPerSecond = 0.03f;

        public ZeroGState State { get; private set; } = ZeroGState.Drifting;
        public SuitThruster Thruster { get; private set; }
        /// A surface is within reach right now.
        public bool SurfaceInReach { get; private set; }
        public bool IsThrusting { get; private set; }
        public float PushCharge01 => Mathf.Clamp01(_chargeSeconds / fullChargeSeconds);
        public float Speed => _body != null ? _body.linearVelocity.magnitude : 0f;
        /// Multiplies thruster and push-off speed. 1 in play; survey mode raises it.
        public float SpeedScale { get; set; } = 1f;
        /// Test aid: walk under gravity instead of floating. Move to walk, grab to run, push to jump.
        public bool Walking
        {
            get => _walking;
            set { _walking = value; Release(); }
        }
        public bool Grounded { get; private set; }
        bool _walking;

        Rigidbody _body;
        SphereCollider _collider;
        readonly Collider[] _nearby = new Collider[16];

        float _yaw, _pitch;
        Vector2 _move;
        float _vertical;
        bool _grabHeld;
        bool _needFreshGrab;   // after a push-off, grab must be released and pressed again
        float _chargeSeconds;
        bool _launchRequested;

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<SphereCollider>();

            // The controller owns these; a hand-edited Rigidbody can't put it in a state it doesn't expect.
            _body.useGravity = false;
            _body.linearDamping = 0f;
            _body.angularDamping = 0f;
            _body.freezeRotation = true;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _collider.material = new PhysicsMaterial("ZeroGBody")
            {
                bounciness = 0.25f, dynamicFriction = 0f, staticFriction = 0f,
                bounceCombine = PhysicsMaterialCombine.Maximum, frictionCombine = PhysicsMaterialCombine.Minimum,
            };

            Thruster = new SuitThruster(thrusterSeconds);
            if (view != null)
            {
                var e = view.localEulerAngles;
                _yaw = e.y;
                _pitch = e.x > 180f ? e.x - 360f : e.x;
            }
        }

        void OnValidate()
        {
            if (maxPushSpeed < minPushSpeed) maxPushSpeed = minPushSpeed;
            if (grabReach < holdDistance + 0.1f) grabReach = holdDistance + 0.1f;
        }

        void OnEnable()
        {
            Enable(moveAction); Enable(lookAction); Enable(grabAction); Enable(pushAction); Enable(descendAction);
            Cursor.lockState = CursorLockMode.Locked;
        }

        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        static void Enable(InputActionReference r) { if (r != null) r.action.Enable(); }
        static bool Pressed(InputActionReference r) => r != null && r.action.IsPressed();

        void Update()
        {
            UpdateCursorLock();
            Look();

            var input = ReadInput();
#if UNITY_EDITOR
            if (DebugInput.HasValue) input = DebugInput.Value;
#endif
            _move = input.Move;
            _vertical = (input.Push ? 1f : 0f) - (input.Descend ? 1f : 0f);
            _grabHeld = input.Grab;

            if (State == ZeroGState.Gripping)
            {
                if (input.Push) _chargeSeconds += Time.deltaTime;
                else if (_chargeSeconds > 0f) _launchRequested = true; // released after charging
            }
            else _chargeSeconds = 0f;
        }

        ZeroGInput ReadInput() => new ZeroGInput
        {
            Move = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero,
            Grab = Pressed(grabAction),
            Push = Pressed(pushAction),
            Descend = Pressed(descendAction),
        };

#if UNITY_EDITOR
        /// Editor-only: drive the controller without a device (automation; the editor drops device
        /// input while the Game view is unfocused). Null = read the real input actions.
        public ZeroGInput? DebugInput { get; set; }
#endif

        void UpdateCursorLock()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        }

        void Look()
        {
            if (view == null || lookAction == null || Cursor.lockState != CursorLockMode.Locked) return;
            var delta = lookAction.action.ReadValue<Vector2>() * lookSensitivity;
            _yaw += delta.x;
            _pitch = Mathf.Clamp(_pitch - delta.y, -89f, 89f);
            view.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        void FixedUpdate()
        {
            if (_walking) { Walk(); return; }

            bool surface = TryFindSurface(out var normal, out float distance);
            SurfaceInReach = surface;
            IsThrusting = false;

            if (State == ZeroGState.Gripping)
            {
                // A charging push keeps the grip by itself, and a launch wins over letting go, so
                // releasing grab and push together (or grab first) still launches.
                bool holding = _grabHeld || _chargeSeconds > 0f;
                if (!surface) Release();
                else if (_launchRequested) PushOff(normal);
                else if (!holding) Release();
                else Crawl(normal, distance);
            }
            else if (_grabHeld && !_needFreshGrab && surface)
            {
                State = ZeroGState.Gripping;
                _body.linearVelocity = Vector3.zero;
            }
            else Drift();

            if (!_grabHeld) _needFreshGrab = false;
            _launchRequested = false;
        }

        /// Walking: the body is the head; a cast straight down holds it at eye height above the floor.
        void Walk()
        {
            SurfaceInReach = false;
            IsThrusting = false;
            var forward = Vector3.ProjectOnPlane(ViewForward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(ViewRight, Vector3.up).normalized;
            var wish = Vector3.ClampMagnitude(right * _move.x + forward * _move.y, 1f) * (walkSpeed * (_grabHeld ? sprintMultiplier : 1f));

            float vy = _body.linearVelocity.y;
            float probe = _collider.radius * 0.9f;
            Grounded = Physics.SphereCast(_body.position, probe, Vector3.down, out var hit, eyeHeight - probe + 0.25f, ~0, QueryTriggerInteraction.Ignore);
            if (Grounded && vy <= 0.1f)
            {
                vy = (eyeHeight - (hit.distance + probe)) * 12f; // ease to standing height: steps up and down small ledges
                if (_vertical > 0f) vy = jumpSpeed;
            }
            else vy -= gravity * Time.fixedDeltaTime;
            _body.linearVelocity = new Vector3(wish.x, vy, wish.z);
        }

        void Crawl(Vector3 normal, float distance)
        {
            var wish = ViewRight * _move.x + ViewForward * _move.y;
            wish = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(wish, normal), 1f);
            var settle = -normal * ((distance - holdDistance) * 4f); // ease to arm's length from the surface
            _body.linearVelocity = wish * crawlSpeed + settle;
        }

        void PushOff(Vector3 normal)
        {
            float speed = ZeroGMotion.PushSpeed(_chargeSeconds, minPushSpeed, maxPushSpeed, fullChargeSeconds);
            _body.linearVelocity = ZeroGMotion.PushDirection(ViewForward, normal) * (speed * SpeedScale);
            Release();
            _needFreshGrab = true;
        }

        void Drift()
        {
            var v = _body.linearVelocity;
            var wish = ViewRight * _move.x + ViewForward * _move.y + ViewUp * _vertical;
            if (wish.sqrMagnitude > 1e-4f)
            {
                float burn = Thruster.Burn(Time.fixedDeltaTime);
                if (burn > 0f)
                {
                    v = ZeroGMotion.Thrust(v, wish, thrusterAccel * SpeedScale, thrusterMaxSpeed * SpeedScale, burn);
                    IsThrusting = true;
                }
            }
            _body.linearVelocity = ZeroGMotion.Damp(v, dampingPerSecond, Time.fixedDeltaTime);
        }

        void Release()
        {
            State = ZeroGState.Drifting;
            _chargeSeconds = 0f;
        }

        /// Nearest solid surface point within reach of the body's centre.
        bool TryFindSurface(out Vector3 normal, out float distance)
        {
            normal = Vector3.up;
            distance = float.MaxValue;
            var pos = _body.position;
            int n = Physics.OverlapSphereNonAlloc(pos, grabReach, _nearby, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _nearby[i];
                if (c == _collider) continue;
                if (c is MeshCollider mesh && !mesh.convex) continue; // ClosestPoint needs a convex shape
                var offset = pos - c.ClosestPoint(pos);
                float d = offset.magnitude;
                if (d < 1e-4f || d >= distance) continue; // d ~ 0: we're inside it, no usable normal
                distance = d;
                normal = offset / d;
            }
            return distance <= grabReach;
        }

        Vector3 ViewForward => view != null ? view.forward : transform.forward;
        Vector3 ViewRight => view != null ? view.right : transform.right;
        Vector3 ViewUp => view != null ? view.up : transform.up;

        /// Move the body somewhere and leave it at rest, not gripping (used on respawn).
        public void Teleport(Vector3 position)
        {
            Release();
            _needFreshGrab = true;
            _body.position = position;
            transform.position = position;
            _body.linearVelocity = Vector3.zero;
        }
    }
}
