using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationTests
    {
        [Test]
        public void Nominal_ship_holds_breathable_air_and_souls()
        {
            var sim = new SimBuilder().Build();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Life_support_tripped_fouls_air_and_souls_die()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.LifeSupport].Trip();
            SimBuilder.Advance(sim, 60f);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }

        [Test]
        public void Reactor_tripped_starves_the_grid_and_fouls_air()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.Reactor].Trip();
            SimBuilder.Advance(sim, 60f);
            Assert.AreEqual(0f, sim.Power, 1e-6);
            Assert.AreEqual(0f, sim.Grid.Satisfaction, 1e-6);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
        }

        [Test]
        public void Restoring_life_support_in_time_prevents_soul_loss()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.LifeSupport].Trip();
            SimBuilder.Advance(sim, 5f);
            sim.Systems[ShipSystemId.LifeSupport].Restore();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
        }

        [Test]
        public void Ctor_rejects_a_missing_part()
        {
            Assert.Throws<ArgumentNullException>(() => new SimBuilder { Thermal = null }.Build());
            Assert.Throws<ArgumentNullException>(() => new SimBuilder { Fault = null }.Build());
        }

        [Test]
        public void Ctor_requires_the_core_systems()
        {
            var b = new SimBuilder();
            var onlyTwo = new ShipSystems(new[]
            {
                new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f)),
                new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f)),
            });
            Assert.Throws<KeyNotFoundException>(() => new ShipSimulation(
                onlyTwo, b.ReactorControl, b.Thermal, b.Atmosphere, b.Cryo, ZoneId.CryoBay, b.Map, b.Fault, 0f));
        }

        [Test]
        public void Core_consumers_are_registered_on_the_grid()
        {
            var sim = new SimBuilder().Build();
            Assert.AreEqual(2, sim.Grid.Consumers.Count);
            Assert.AreEqual(100f, sim.Grid.TotalDemand, 1e-4); // life support 60 + cooling 40
        }
    }
}
