using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Atmosphere Definition", fileName = "AtmosphereDefinition")]
    public sealed class AtmosphereDefinition : ScriptableObject
    {
        public ZoneId[] managedZones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };
        [Min(0f)] public float o2GenPerOutput = 0.02f;
        [Min(0f)] public float scrubPerOutput = 0.02f;
        [Min(0f)] public float o2ConsumptionPerZone = 0.02f;
        [Min(0f)] public float co2ProductionPerZone = 0.02f;
        [Range(0f, 1f)] public float o2Threshold = 0.4f;
        [Range(0f, 1f)] public float co2ToxicThreshold = 0.6f;
        [Min(0f)] public float reserveRefillRate = 0.02f;
        [Range(0f, 1f)] public float reserveFloodAmount = 0.5f;
        [Range(0f, 1f)] public float startingReserve = 1f;
    }
}
