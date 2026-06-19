namespace Ship.Systems
{
    /// Trips a single system once, at a fixed time. Deterministic.
    public sealed class ScriptedFaultDriver : IFaultDriver
    {
        readonly ShipSystemId _target;
        readonly float _tripAt;
        bool _tripped;

        public ScriptedFaultDriver(ShipSystemId target, float tripAt)
        {
            _target = target;
            _tripAt = tripAt;
        }

        public void Apply(ShipSimulation sim, float elapsed, float dt)
        {
            if (_tripped || elapsed < _tripAt) return;
            sim.SystemFor(_target).Trip();
            _tripped = true;
        }
    }
}
