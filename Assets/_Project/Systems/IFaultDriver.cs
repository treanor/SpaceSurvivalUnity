namespace Ship.Systems
{
    /// Decides what fails and when. Slice 1 uses a scripted driver; later
    /// slices swap in the spreading-fault driver without touching the sim.
    public interface IFaultDriver
    {
        void Apply(ShipSimulation sim, float elapsed, float dt);
    }
}
