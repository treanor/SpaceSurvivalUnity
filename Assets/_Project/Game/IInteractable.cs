namespace Ship
{
    public enum InteractionKind { Press, Hold }

    /// A thing the player can look at and act on. Implementers expose a prompt,
    /// whether they're currently usable, and how the verb fires (tap vs hold).
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        InteractionKind Kind { get; }
        void Interact(float dt); // Hold: called every frame held. Press: called once on tap.
    }
}
