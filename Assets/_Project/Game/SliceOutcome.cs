using UnityEngine;

namespace Ship
{
    /// Slice-1 resolution: fail if the bay empties, "held" if you survive the window.
    public sealed class SliceOutcome : MonoBehaviour
    {
        public enum State { Running, Failed, Held }

        [SerializeField] ShipSimulationHost host;
        [SerializeField, Min(1f)] float holdSeconds = 300f;

        public State Current { get; private set; } = State.Running;
        float _t;

        void Update()
        {
            if (Current != State.Running) return;
            _t += Time.deltaTime;
            if (host.Simulation.CryoBay.SoulsRemaining <= 0) Current = State.Failed;
            else if (_t >= holdSeconds) Current = State.Held;
            if (Current != State.Running)
                Debug.Log($"[Slice1] {Current} at {_t:0}s, souls {host.Simulation.CryoBay.SoulsRemaining}");
        }
    }
}
