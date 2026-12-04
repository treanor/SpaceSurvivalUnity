using System;

namespace Ship.Systems
{
    /// The whole ship, ticked in one fixed causal order:
    /// fault -> decay -> reactor/grid -> thermal -> meltdown -> atmosphere -> cryo.
    /// Every part is required — nothing is optional, so nothing needs a null check. Callers read and
    /// drive the parts directly (Grid, Thermal, Atmosphere, ReactorControl, Fault, Cryo, Systems).
    public sealed class ShipSimulation
    {
        public ShipSystems Systems { get; }
        public PowerGrid Grid { get; } = new PowerGrid();
        public ReactorModel ReactorControl { get; }
        public ThermalModel Thermal { get; }
        public AtmosphereModel Atmosphere { get; }
        public CryoBay Cryo { get; }
        public ZoneId CryoZone { get; }
        public ShipMap Map { get; }
        public SpreadingFault Fault { get; }

        /// Reactor output this tick (after setpoint and thermal throttle) = grid supply.
        public float Power { get; private set; }
        /// Cooling actually delivered this tick (cooling output x its power satisfaction).
        public float CoolingCapacity { get; private set; }
        /// Life-support output actually delivered this tick (its output x its power satisfaction).
        public float LifeSupportOutput { get; private set; }

        readonly ShipSystem _reactor, _lifeSupport, _cooling;
        readonly PowerConsumer _lifeSupportPower, _coolingPower;
        readonly float _systemFaultDecayPerSecond;

        public ShipSimulation(
            ShipSystems systems, ReactorModel reactorControl, ThermalModel thermal, AtmosphereModel atmosphere,
            CryoBay cryo, ZoneId cryoZone, ShipMap map, SpreadingFault fault, float systemFaultDecayPerSecond)
        {
            Systems = systems ?? throw new ArgumentNullException(nameof(systems));
            ReactorControl = reactorControl ?? throw new ArgumentNullException(nameof(reactorControl));
            Thermal = thermal ?? throw new ArgumentNullException(nameof(thermal));
            Atmosphere = atmosphere ?? throw new ArgumentNullException(nameof(atmosphere));
            Cryo = cryo ?? throw new ArgumentNullException(nameof(cryo));
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Fault = fault ?? throw new ArgumentNullException(nameof(fault));
            CryoZone = cryoZone;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;

            _reactor = systems[ShipSystemId.Reactor];
            _lifeSupport = systems[ShipSystemId.LifeSupport];
            _cooling = systems[ShipSystemId.Cooling];

            _lifeSupportPower = Grid.AddConsumer("Life Support", _lifeSupport.Config.PowerDemand);
            _coolingPower = Grid.AddConsumer("Cooling", _cooling.Config.PowerDemand);
        }

        public void Tick(float dt)
        {
            // 1. The fault spreads; faulted zones gnaw at the system they house.
            Fault.Tick(Map, dt);
            foreach (var zone in Map.AllZones)
            {
                if (!Fault.IsFaulted(zone)) continue;
                var sysId = Map.SystemAt(zone);
                if (sysId.HasValue) Systems[sysId.Value].ApplyDamage(_systemFaultDecayPerSecond * dt); // map naming an unregistered system is a wiring bug: fail loud
            }

            // 2. Entropy.
            foreach (var s in Systems) s.Decay(dt);

            // 3. Reactor output feeds the grid.
            Power = _reactor.UngatedOutput * ReactorControl.OutputSetpoint * Thermal.ReactorThrottle;
            Grid.SetSupply(Power);

            // 4. Heat.
            CoolingCapacity = _cooling.UngatedOutput * _coolingPower.Satisfaction;
            Thermal.Tick(Power, CoolingCapacity, dt);

            // 5. Meltdown is terminal for the reactor.
            ReactorControl.Tick(Thermal.ReactorTemp, dt);
            if (ReactorControl.HasMeltedDown) _reactor.Disable();

            // 6. Air.
            LifeSupportOutput = _lifeSupport.UngatedOutput * _lifeSupportPower.Satisfaction;
            Atmosphere.Tick(LifeSupportOutput, dt);

            // 7. Sleepers.
            Cryo.Tick(Atmosphere.Breathable(CryoZone), Fault.IsFaulted(CryoZone), Thermal.CryoOverheating, dt);
        }
    }
}
