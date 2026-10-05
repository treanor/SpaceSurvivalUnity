namespace Ship.Systems.Tests
{
    /// Test-only: builds a complete, healthy ShipSimulation; override any field before Build().
    /// Defaults are balanced so a nominal ship is stable: reactor heat (0.01 x 100) equals its
    /// cooling share (0.02 x 100 x 0.5), and life support (0.2 split over 4 zones) out-produces
    /// per-zone consumption (0.02).
    /// Model fields are instances, not factories: use one builder per Build() — two sims from the same builder share models.
    public sealed class SimBuilder
    {
        public static readonly ZoneId[] AllZones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        public float ReactorMaxOutput = 100f, ReactorCondition = 1f;
        public float LifeSupportMaxOutput = 0.2f, LifeSupportDemand = 60f, LifeSupportCondition = 1f;
        public float CoolingMaxOutput = 100f, CoolingDemand = 40f, CoolingCondition = 1f;
        public float FaultDecayPerSecond = 0.3f;

        public ReactorModel ReactorControl = new ReactorModel(0.1f, 0.95f, 10f);
        public ThermalModel Thermal = new ThermalModel(0.01f, 0.02f, 0.1f, 0.7f, 0.2f, 0.5f);
        public AtmosphereModel Atmosphere = new AtmosphereModel(AllZones, 1f, 1f, 0.02f, 0.02f, 0.4f, 0.6f, 0.02f, 0.5f, 1f);
        public CryoBay Cryo = new CryoBay(50, 2f, 1f, 1f);
        public ShipMap Map = ShipMap.Default();
        public SpreadingFault Fault = new SpreadingFault(2f, 3f);

        public ShipSystems BuildSystems() => new ShipSystems(new[]
        {
            new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(ReactorMaxOutput, 0f, 0f, 0.5f), ReactorCondition),
            new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(LifeSupportMaxOutput, LifeSupportDemand, 0f, 0.5f), LifeSupportCondition),
            new ShipSystem(ShipSystemId.Cooling, new ShipSystemConfig(CoolingMaxOutput, CoolingDemand, 0f, 0.5f), CoolingCondition),
        });

        public ShipSimulation Build() => new ShipSimulation(
            BuildSystems(), ReactorControl, Thermal, Atmosphere, Cryo, ZoneId.CryoBay, Map, Fault, FaultDecayPerSecond);

        public static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }
    }
}
