using System;
using System.Collections.Generic;
using UnityEngine;
using Ship.Systems;

namespace Ship.Player
{
    /// The suit's air clock. Outside an AirVolume the suit's oxygen drains; inside one it refills, and
    /// so does the thruster. Running out puts you back in the last air you were in and counts a death.
    [RequireComponent(typeof(ZeroGController))]
    public sealed class SuitLifeSupport : MonoBehaviour
    {
        [SerializeField, Min(1f)] float oxygenSeconds = 35f;
        [Tooltip("Seconds in breathable air to refill the suit from empty.")]
        [SerializeField, Min(0.1f)] float oxygenRefillSeconds = 4f;
        [Tooltip("Seconds in breathable air to recharge the thruster from empty.")]
        [SerializeField, Min(0.1f)] float thrusterRefillSeconds = 4f;

        public SuitOxygen Oxygen { get; private set; }
        public bool InAir { get; private set; }
        public int Deaths { get; private set; }
        /// Development aid (survey mode): the suit and thruster never run down.
        public bool Unlimited { get; set; }
        /// Seconds since the last death; infinity if there hasn't been one.
        public float SecondsSinceDeath => Deaths == 0 ? float.PositiveInfinity : Time.time - _lastDeathTime;
        public event Action Died;

        readonly HashSet<AirVolume> _air = new HashSet<AirVolume>(); // volumes we are inside, breathable or not
        ZeroGController _controller;
        Vector3 _respawn;
        float _lastDeathTime;

        void Awake()
        {
            _controller = GetComponent<ZeroGController>();
            Oxygen = new SuitOxygen(oxygenSeconds, oxygenRefillSeconds);
            _respawn = transform.position;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out AirVolume air)) _air.Add(air);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent(out AirVolume air)) _air.Remove(air);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Being inside a volume isn't enough: its air has to be breathable right now.
            InAir = false;
            foreach (var air in _air)
            {
                if (air == null || !air.Breathable) continue;
                InAir = true;
                _respawn = air.RespawnPosition; // the last good air is where a suffocated player returns
                break;
            }

            if (Unlimited)
            {
                Oxygen.Refill();
                _controller.Thruster.RefillFull();
                return;
            }

            Oxygen.Tick(InAir, dt);
            if (InAir)
            {
                var thruster = _controller.Thruster;
                thruster.Refill(thruster.CapacitySeconds / thrusterRefillSeconds * dt);
            }
            if (Oxygen.IsDepleted) Die();
        }

        void Die()
        {
            Deaths++;
            _lastDeathTime = Time.time;
            Oxygen.Refill();
            _controller.Thruster.RefillFull();
            _controller.Teleport(_respawn);
            Died?.Invoke();
        }
    }
}
