using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Player Exposure Definition", fileName = "PlayerExposureDefinition")]
    public sealed class PlayerExposureDefinition : ScriptableObject
    {
        [Min(0f)] public float riseRate = 0.4f;  // exposure/sec while in a faulted zone
        [Min(0f)] public float ventRate = 0.6f;  // exposure/sec while in a clean zone
    }
}
