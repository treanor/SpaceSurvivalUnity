using Ship.Systems;

namespace Ship.AI
{
    /// The read-only view of ship state the director is allowed to see each tick.
    /// Built by the host from ShipSimulation; the director never touches the sim.
    public readonly struct ShipSnapshot
    {
        public readonly float Power;
        public readonly float Oxygen;
        public readonly float ReactorCondition;
        public readonly float LifeSupportCondition;
        public readonly int FaultedZoneCount;
        public readonly bool IsFaultExtinguished;
        public readonly ZoneId CurrentZone;
        public readonly int SoulsRemaining;

        public ShipSnapshot(
            float power, float oxygen, float reactorCondition, float lifeSupportCondition,
            int faultedZoneCount, bool isFaultExtinguished, ZoneId currentZone, int soulsRemaining)
        {
            Power = power;
            Oxygen = oxygen;
            ReactorCondition = reactorCondition;
            LifeSupportCondition = lifeSupportCondition;
            FaultedZoneCount = faultedZoneCount;
            IsFaultExtinguished = isFaultExtinguished;
            CurrentZone = currentZone;
            SoulsRemaining = soulsRemaining;
        }
    }
}
