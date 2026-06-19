namespace Ship.Systems
{
    /// Owns the systems and the power -> oxygen -> souls wiring. All slice-1
    /// game logic lives here; Tick(dt) advances the whole ship one step.
    public sealed class ShipSimulation
    {
        public ShipSystem Reactor { get; }
        public ShipSystem LifeSupport { get; }
        public CryoBay CryoBay { get; }

        public float Power { get; private set; }
        public float Oxygen { get; private set; }

        readonly IFaultDriver _faultDriver;
        readonly float _oxygenConsumptionPerSecond;
        float _elapsed;

        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            Oxygen = Clamp01(startingOxygen);
        }

        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor : LifeSupport;

        public void Tick(float dt)
        {
            _elapsed += dt;
            _faultDriver?.Apply(this, _elapsed, dt);

            Reactor.Decay(dt);
            LifeSupport.Decay(dt);

            Power = Reactor.UngatedOutput;

            float powerSatisfaction = LifeSupport.Config.PowerDemand <= 0f
                ? 1f
                : Clamp01(Power / LifeSupport.Config.PowerDemand);
            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;

            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            CryoBay.Tick(Oxygen, dt);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
