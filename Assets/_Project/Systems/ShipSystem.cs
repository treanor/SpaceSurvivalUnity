namespace Ship.Systems
{
    /// A repairable subsystem. Condition in [0,1] is the single source of truth;
    /// "online" is derived, so the object can never be in a desynced state.
    public sealed class ShipSystem
    {
        public ShipSystemId Id { get; }
        public ShipSystemConfig Config { get; }
        public float Condition { get; private set; }

        public ShipSystem(ShipSystemId id, ShipSystemConfig config, float startingCondition = 1f)
        {
            Id = id;
            Config = config;
            Condition = Clamp01(startingCondition);
        }

        public bool IsOnline => Condition > 0f;
        public bool Disabled { get; private set; }
        public float UngatedOutput => Config.MaxOutput * Condition;

        public void Trip() => Condition = 0f;
        public void Decay(float dt) => Condition = Clamp01(Condition - Config.DecayPerSecond * dt);
        public void Repair(float dt) { if (Disabled) return; Condition = Clamp01(Condition + Config.RepairPerSecond * dt); }

        /// Bring the system fully online at once (e.g. a part was installed). No-op if Disabled.
        public void Restore() { if (Disabled) return; Condition = 1f; }

        /// Permanently destroy this system (e.g. reactor meltdown). Pins Condition to 0
        /// and makes Repair a no-op — unlike Trip(), this cannot be repaired back.
        public void Disable() { Disabled = true; Condition = 0f; }

        /// Absolute condition loss (e.g. a fault gnawing at the system this tick).
        public void ApplyDamage(float amount) => Condition = Clamp01(Condition - amount);

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
