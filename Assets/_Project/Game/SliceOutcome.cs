using UnityEngine;

namespace Ship
{
    /// Slice resolution: fail if the bay empties; held if you survive the window
    /// OR (slice 2) extinguish the spreading fault and keep it out briefly.
    public sealed class SliceOutcome : MonoBehaviour
    {
        public enum State { Running, Failed, Held }

        [SerializeField] ShipSimulationHost host;
        [SerializeField] MissionDirectorHost director;
        [SerializeField, Min(1f)] float holdSeconds = 300f;
        [SerializeField, Min(0f)] float faultClearGraceSeconds = 5f;

        public State Current { get; private set; } = State.Running;
        float _t;
        float _clear;
        bool _everFaulted;

        void Update()
        {
            if (Current != State.Running) return;
            _t += Time.deltaTime;

            if (host.Simulation.CryoBay.SoulsRemaining <= 0)
            {
                Current = State.Failed;
            }
            else if (director != null)
            {
                if (director.IsComplete) Current = State.Held;
            }
            else if (host.SpreadingMode)
            {
                // Only a fault that actually appeared and was then cleared counts as a win —
                // before seeding, IsFaultExtinguished is trivially true.
                if (host.Simulation.FaultedZoneCount > 0) _everFaulted = true;
                if (_everFaulted)
                {
                    _clear = host.Simulation.IsFaultExtinguished ? _clear + Time.deltaTime : 0f;
                    if (_clear >= faultClearGraceSeconds) Current = State.Held;
                }
            }
            else if (_t >= holdSeconds)
            {
                Current = State.Held;
            }

            if (Current != State.Running)
                Debug.Log($"[Slice] {Current} at {_t:0}s, souls {host.Simulation.CryoBay.SoulsRemaining}");
        }
    }
}
