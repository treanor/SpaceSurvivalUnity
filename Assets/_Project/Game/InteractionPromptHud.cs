using UnityEngine;

namespace Ship
{
    /// Greybox look-at prompt: a centre reticle + the current interactable's prompt. The prompt shows
    /// whenever you're aimed at an interactable (so "Need: Power Cell" displays before you can act);
    /// the [E]/[hold E] verb hint only appears when you can actually interact.
    public sealed class InteractionPromptHud : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;

        void OnGUI()
        {
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Box(new Rect(cx - 3f, cy - 3f, 6f, 6f), GUIContent.none); // reticle

            if (interactor == null) return;
            var target = interactor.Current;
            if (target == null) return;

            string prompt = target.GetPrompt(interactor);
            if (string.IsNullOrEmpty(prompt)) return;

            string verb = target.CanInteract(interactor)
                ? (target.Kind == InteractionKind.Hold ? "   [hold E]" : "   [E]")
                : "";
            var style = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(cx - 180f, cy + 16f, 360f, 28f), prompt + verb, style);
        }
    }
}
