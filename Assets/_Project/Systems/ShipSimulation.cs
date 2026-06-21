namespace Ship.Systems
{
    /// Owns the systems and the power -> oxygen -> souls wiring. With a ShipMap +
    /// SpreadingFault (slice 2), faulted zones gnaw their housed system and a
    /// faulted cryo room jeopardizes souls directly. Tick(dt) advances one step.
    /// Cooling and thermal are opt-in trailing params; when both are null the Tick
    /// path is byte-for-byte equivalent to the pre-thermal behaviour.
    public sealed class ShipSimulation
    {
        public ShipSystem Reactor { get; }
        public ShipSystem LifeSupport { get; }
        public CryoBay CryoBay { get; }

        public float Power { get; private set; }
        /// Legacy single-oxygen readout. With NO atmosphere it is the integrated ship O2.
        /// With an AtmosphereModel it MIRRORS the cryo zone's O2 — an equilibrium value, NOT a
        /// "fully restored" signal. Do not gate progression on `Oxygen >= X` under atmosphere;
        /// use ZoneBreathable(ZoneId.CryoBay) instead. (See MissionDirector beat-1 caveat.)
        public float Oxygen { get; private set; }

        public float CoolingCapacity { get; private set; }
        public bool HasThermal => _thermal != null;
        public float ReactorTemp => _thermal != null ? _thermal.ReactorTemp : 0f;
        public float CryoTemp => _thermal != null ? _thermal.CryoTemp : 0f;
        public bool CryoOverheating => _thermal != null && _thermal.CryoOverheating;
        public float ReactorThrottle => _thermal != null ? _thermal.ReactorThrottle : 1f;
        public float ReactorShare
        {
            get => _thermal != null ? _thermal.ReactorShare : 0.5f;
            set { if (_thermal != null) _thermal.ReactorShare = value; }
        }

        public bool HasReactorModel => _reactorModel != null;
        public float MeltdownProgress => _reactorModel != null ? _reactorModel.MeltdownProgress : 0f;
        public bool HasReactorMeltedDown => _reactorModel != null && _reactorModel.HasMeltedDown;
        public float OutputSetpoint
        {
            get => _reactorModel != null ? _reactorModel.OutputSetpoint : 1f;
            set { if (_reactorModel != null) _reactorModel.OutputSetpoint = value; }
        }

        public bool HasAtmosphere => _atmosphere != null;
        public float ZoneO2(ZoneId z) => _atmosphere != null ? _atmosphere.O2(z) : Oxygen;
        public float ZoneCO2(ZoneId z) => _atmosphere != null ? _atmosphere.CO2(z) : 0f;
        public bool ZoneBreathable(ZoneId z) => _atmosphere == null || _atmosphere.Breathable(z);
        public bool ZoneMaintained(ZoneId z) => _atmosphere != null && _atmosphere.IsMaintained(z);
        public void SetZoneMaintained(ZoneId z, bool on) { if (_atmosphere != null) _atmosphere.SetMaintained(z, on); }
        public float O2Reserve => _atmosphere != null ? _atmosphere.O2Reserve : 0f;
        public void FloodZone(ZoneId z) { if (_atmosphere != null) _atmosphere.FloodZone(z); }

        readonly IFaultDriver _faultDriver;
        readonly float _oxygenConsumptionPerSecond;
        readonly ShipMap _map;
        readonly SpreadingFault _fault;
        readonly float _systemFaultDecayPerSecond;
        readonly ShipSystem _cooling;
        readonly ThermalModel _thermal;
        readonly ReactorModel _reactorModel;
        readonly AtmosphereModel _atmosphere;
        float _elapsed;

        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f,
            ShipMap map = null, SpreadingFault fault = null, float systemFaultDecayPerSecond = 0f,
            ShipSystem cooling = null, ThermalModel thermal = null, ReactorModel reactorModel = null,
            AtmosphereModel atmosphere = null)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            _map = map;
            _fault = fault;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;
            _cooling = cooling;
            _thermal = thermal;
            _reactorModel = reactorModel;
            _atmosphere = atmosphere;
            Oxygen = Clamp01(startingOxygen);
        }

        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor :
            id == ShipSystemId.Cooling ? _cooling :
            LifeSupport;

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
            _cooling?.Decay(dt);

            float setpoint = _reactorModel != null ? _reactorModel.OutputSetpoint : 1f;
            float throttle = _thermal != null ? _thermal.ReactorThrottle : 1f;
            float effectiveReactorOutput = Reactor.UngatedOutput * setpoint * throttle;
            Power = effectiveReactorOutput;

            float totalPowerDemand = LifeSupport.Config.PowerDemand + (_cooling != null ? _cooling.Config.PowerDemand : 0f);
            float powerSatisfaction = totalPowerDemand <= 0f ? 1f : Clamp01(Power / totalPowerDemand);

            CoolingCapacity = (_cooling != null ? _cooling.UngatedOutput : 0f) * powerSatisfaction;
            _thermal?.Tick(effectiveReactorOutput, CoolingCapacity, dt);

            if (_reactorModel != null)
            {
                _reactorModel.Tick(ReactorTemp, dt);
                if (_reactorModel.HasMeltedDown) Reactor.Disable();
            }

            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            bool overheating = _thermal != null && _thermal.CryoOverheating;

            if (_atmosphere != null)
            {
                float lifeSupportOutput = LifeSupport.UngatedOutput * powerSatisfaction;
                _atmosphere.Tick(lifeSupportOutput, dt);
                Oxygen = _atmosphere.O2(ZoneId.CryoBay); // legacy mirror
                float cryoSignal = _atmosphere.Breathable(ZoneId.CryoBay) ? 1f : 0f;
                CryoBay.Tick(cryoSignal, dt, cryoHazard, overheating);
            }
            else
            {
                float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;
                Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);
                CryoBay.Tick(Oxygen, dt, cryoHazard, overheating);
            }
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
