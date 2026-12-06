using UnityEngine;
using Obvious.Soap;

namespace Ship
{
    /// Soap event channel: "this story beat just happened". Emitters Raise it; the QuestRunner listens.
    [CreateAssetMenu(fileName = "event_story_beat", menuName = "Ship/Events/Story Beat")]
    public class ScriptableEventStoryBeat : ScriptableEvent<StoryBeat> { }
}
