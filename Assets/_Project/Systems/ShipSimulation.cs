namespace Ship.Systems
{
    /// Owns the systems and the power -> oxygen -> souls wiring. With a ShipMap +
    /// SpreadingFault (slice 2), faulted zones gnaw their housed system and a
    /// faulted cryo room jeopardizes souls directly. Tick(dt) advances one step.
    public sealed class ShipSimulation
    {
        public ShipSystem Reactor { get; }
        public ShipSystem LifeSupport { get; }
        public CryoBay CryoBay { get; }

        public float Power { get; private set; }
        public float Oxygen { get; private set; }

        readonly IFaultDriver _faultDriver;
        readonly float _oxygenConsumptionPerSecond;
        readonly ShipMap _map;
        readonly SpreadingFault _fault;
        readonly float _systemFaultDecayPerSecond;
        float _elapsed;

        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f,
            ShipMap map = null, SpreadingFault fault = null, float systemFaultDecayPerSecond = 0f)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            _map = map;
            _fault = fault;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;
            Oxygen = Clamp01(startingOxygen);
        }

        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor : LifeSupport;

        // --- Spreading-fault API (no-ops when no fault configured) ---
        public void SeedFault(ZoneId zone) => _fault?.Seed(zone);
        public void PurgeTick(ZoneId zone, float dt) => _fault?.PurgeTick(zone, dt);
        public bool IsZoneFaulted(ZoneId zone) => _fault != null && _fault.IsFaulted(zone);
        public int FaultedZoneCount => _fault?.FaultedCount ?? 0;
        public bool IsFaultExtinguished => _fault == null || _fault.IsExtinguished;

        public void Tick(float dt)
        {
            _elapsed += dt;
            _faultDriver?.Apply(this, _elapsed, dt);

            if (_fault != null && _map != null)
            {
                _fault.Tick(_map, dt);
                foreach (var zone in _map.AllZones)
                {
                    if (!_fault.IsFaulted(zone)) continue;
                    var sysId = _map.SystemAt(zone);
                    if (sysId.HasValue) SystemFor(sysId.Value).ApplyDamage(_systemFaultDecayPerSecond * dt);
                }
            }

            Reactor.Decay(dt);
            LifeSupport.Decay(dt);

            Power = Reactor.UngatedOutput;

            float powerSatisfaction = LifeSupport.Config.PowerDemand <= 0f
                ? 1f
                : Clamp01(Power / LifeSupport.Config.PowerDemand);
            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;

            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            CryoBay.Tick(Oxygen, dt, cryoHazard);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
