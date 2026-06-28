using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Reactor Definition", fileName = "ReactorDefinition")]
    public sealed class ReactorDefinition : ScriptableObject
    {
        [Range(0f, 1f)] public float idleFloor = 0.1f;
        [Range(0f, 1f)] public float meltdownTemp = 0.95f;
        [Min(0.1f)] public float meltdownSeconds = 10f;
    }
}
