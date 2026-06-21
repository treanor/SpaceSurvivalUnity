using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Thermal Definition", fileName = "ThermalDefinition")]
    public sealed class ThermalDefinition : ScriptableObject
    {
        [Min(0f)] public float reactorHeatPerOutput = 0.003f;
        [Min(0f)] public float coolingPerCapacity = 0.006f;
        [Min(0f)] public float cryoHeatLoad = 0.05f;
        [Range(0f, 1f)] public float throttleStartTemp = 0.7f;
        [Range(0f, 1f)] public float throttleFloor = 0.2f;
        [Range(0f, 1f)] public float cryoOverheatThreshold = 0.7f;
        [Min(0.1f)] public float cryoOverheatSecondsPerSoul = 3f;
    }
}
