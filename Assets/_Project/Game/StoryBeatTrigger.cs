using UnityEngine;

namespace Ship
{
    /// Story emitter for places: a trigger volume that announces its beat the first time the player
    /// enters. Knows nothing about quests.
    [RequireComponent(typeof(Collider))]
    public sealed class StoryBeatTrigger : MonoBehaviour
    {
        [SerializeField] StoryBeat beat;
        [SerializeField] ScriptableEventStoryBeat reached;
        [SerializeField] string playerTag = "Player";

        bool _done;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_done || !other.CompareTag(playerTag)) return;
            if (reached == null || beat == null) { Debug.LogWarning($"[StoryBeatTrigger] {name} is missing its beat or channel.", this); return; }
            _done = true;
            reached.Raise(beat);
        }
    }
}
