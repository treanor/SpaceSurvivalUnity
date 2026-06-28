namespace Ship
{
    public enum InteractionKind { Press, Hold }

    /// A thing the player can look at and act on. The acting interactor is passed in so the
    /// interactable can read what the actor carries — it never holds a reference to the player.
    public interface IInteractable
    {
        InteractionKind Kind { get; }
        string GetPrompt(IInteractor actor);
        bool CanInteract(IInteractor actor);
        void Interact(IInteractor actor, float dt); // Hold: every frame held. Press: once on tap.
    }
}
