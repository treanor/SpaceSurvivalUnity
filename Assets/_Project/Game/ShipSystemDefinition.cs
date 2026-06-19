using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/System Definition", fileName = "ShipSystemDefinition")]
    public sealed class ShipSystemDefinition : ScriptableObject
    {
        [Min(0f)] public float maxOutput = 100f;
        [Min(0f)] public float powerDemand = 0f;
        [Min(0f)] public float decayPerSecond = 0f;
        [Min(0f)] public float repairPerSecond = 0.5f;

        public ShipSystemConfig ToConfig() =>
            new ShipSystemConfig(maxOutput, powerDemand, decayPerSecond, repairPerSecond);
    }
}
