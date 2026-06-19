using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Cryo Bay Definition", fileName = "CryoBayDefinition")]
    public sealed class CryoBayDefinition : ScriptableObject
    {
        [Min(1)] public int soulsTotal = 50;
        [Range(0f, 1f)] public float oxygenThreshold = 0.3f;
        [Min(0.1f)] public float secondsPerSoulLost = 2f;
    }
}
