using UnityEngine;

namespace Ship
{
    /// Greybox look-at prompt: a centre reticle + the current interactable's prompt.
    public sealed class InteractionPromptHud : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;

        void OnGUI()
        {
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Box(new Rect(cx - 3f, cy - 3f, 6f, 6f), GUIContent.none); // reticle

            if (interactor == null) return;
            var target = interactor.Current;
            if (target == null || !target.CanInteract) return;

            string verb = target.Kind == InteractionKind.Hold ? "[hold E]" : "[E]";
            var style = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(cx - 160f, cy + 16f, 320f, 28f), $"{target.Prompt}   {verb}", style);
        }
    }
}
