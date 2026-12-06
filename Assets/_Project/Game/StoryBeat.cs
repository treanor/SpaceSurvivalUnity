using UnityEngine;

namespace Ship
{
    /// A named moment in the story that the world can announce: reaching the bridge, finding the
    /// command crew dead, taking the helm. The asset is its identity; quests wait on it by reference.
    [CreateAssetMenu(fileName = "Beat", menuName = "Ship/Story Beat")]
    public sealed class StoryBeat : ScriptableObject
    {
        [SerializeField] string label;
        public string Label => string.IsNullOrEmpty(label) ? name : label;
    }
}
