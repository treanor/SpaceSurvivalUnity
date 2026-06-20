using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Spreading Fault Definition", fileName = "SpreadingFaultDefinition")]
    public sealed class SpreadingFaultDefinition : ScriptableObject
    {
        [Min(0.1f)] public float spreadInterval = 6f;
        [Min(0.1f)] public float purgeDuration = 4f;
        public ZoneId seedZone = ZoneId.Reactor;
        [Min(0f)] public float seedDelay = 6f;
        [Min(0f)] public float systemFaultDecayPerSecond = 0.15f;
        [Min(0.1f)] public float cryoZoneSoulHazardSecondsPerSoul = 1.5f;
    }
}
