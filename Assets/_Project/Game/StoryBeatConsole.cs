using UnityEngine;

namespace Ship
{
    /// Story emitter for things you use: a console that announces its beat the first time it is used.
    public sealed class StoryBeatConsole : MonoBehaviour, IInteractable
    {
        [SerializeField] StoryBeat beat;
        [SerializeField] ScriptableEventStoryBeat used;
        [SerializeField] string prompt = "Use";
        [SerializeField] string usedPrompt = "Standing by";

        bool _done;

        public InteractionKind Kind => InteractionKind.Press;
        public bool CanInteract(IInteractor actor) => !_done && beat != null && used != null;
        public string GetPrompt(IInteractor actor) => _done ? usedPrompt : prompt;

        public void Interact(IInteractor actor, float dt)
        {
            if (!CanInteract(actor)) return;
            _done = true;
            used.Raise(beat);
        }
    }
}
