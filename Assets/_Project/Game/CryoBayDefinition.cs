using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Cryo Bay Definition", fileName = "CryoBayDefinition")]
    public sealed class CryoBayDefinition : ScriptableObject
    {
        [Min(1)] public int soulsTotal = 50;
        [Tooltip("Seconds of unbreathable air per soul lost.")]
        [Min(0.1f)] public float secondsPerSoulLost = 2f;
    }
}
