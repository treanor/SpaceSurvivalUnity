using UnityEngine;

namespace Ship
{
    /// A fabrication recipe: consume `inputCount` of `input`, produce `outputCount` of `output`.
    /// Authored asset. Single-input for now — add a list when a recipe actually needs more.
    [CreateAssetMenu(fileName = "Recipe", menuName = "Scriptable Objects/Fabrication Recipe")]
    public class FabricationRecipe : ScriptableObject
    {
        public ItemDefinition input;
        public int inputCount = 1;
        public ItemDefinition output;
        public int outputCount = 1;
    }
}
