namespace Ship.Systems
{
    /// Immutable tuning for a repairable system. No Unity dependency.
    public readonly struct ShipSystemConfig
    {
        public readonly float MaxOutput;
        public readonly float PowerDemand;
        public readonly float DecayPerSecond;
        public readonly float RepairPerSecond;

        public ShipSystemConfig(float maxOutput, float powerDemand, float decayPerSecond, float repairPerSecond)
        {
            MaxOutput = maxOutput;
            PowerDemand = powerDemand;
            DecayPerSecond = decayPerSecond;
            RepairPerSecond = repairPerSecond;
        }
    }
}
