namespace Ship.Systems
{
    /// Something that knows whether the air in a place can be breathed right now.
    public interface IAirSource
    {
        bool Breathable { get; }
    }
}
