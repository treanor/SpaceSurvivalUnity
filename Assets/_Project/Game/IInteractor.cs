namespace Ship
{
    /// Whoever is performing an interaction (the player). Interactables receive this when looked at or
    /// used, so they can read the actor's context — what they're carrying — instead of holding a
    /// standing reference to the player. Grow it (tools, position, etc.) when an interactable needs more.
    public interface IInteractor
    {
        Inventory Inventory { get; }
    }
}
