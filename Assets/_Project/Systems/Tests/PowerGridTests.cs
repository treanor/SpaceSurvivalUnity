using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class PowerGridTests
    {
        [Test]
        public void Empty_grid_is_fully_satisfied()
        {
            var grid = new PowerGrid();
            grid.SetSupply(0f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            Assert.AreEqual(0f, grid.TotalDemand, 1e-6);
        }

        [Test]
        public void Shortfall_is_shared_proportionally()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 60f);
            var b = grid.AddConsumer("B", 40f);
            grid.SetSupply(80f);
            Assert.AreEqual(100f, grid.TotalDemand, 1e-4);
            Assert.AreEqual(0.8f, grid.Satisfaction, 1e-5);
            Assert.AreEqual(0.8f, a.Satisfaction, 1e-5);
            Assert.AreEqual(0.8f, b.Satisfaction, 1e-5);
        }

        [Test]
        public void Surplus_clamps_to_full()
        {
            var grid = new PowerGrid();
            grid.AddConsumer("A", 10f);
            grid.SetSupply(1000f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void Changing_demand_updates_satisfaction_immediately()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 50f);
            grid.SetSupply(50f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            a.Demand = 100f;
            Assert.AreEqual(0.5f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void Removing_a_consumer_frees_its_share()
        {
            var grid = new PowerGrid();
            grid.AddConsumer("A", 50f);
            var b = grid.AddConsumer("B", 50f);
            grid.SetSupply(50f);
            Assert.AreEqual(0.5f, grid.Satisfaction, 1e-6);
            grid.RemoveConsumer(b);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            Assert.AreEqual(1, grid.Consumers.Count);
        }

        [Test]
        public void Negative_demand_and_supply_clamp_to_zero()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", -5f);
            Assert.AreEqual(0f, a.Demand, 1e-6);
            a.Demand = 10f;
            grid.SetSupply(-3f);
            Assert.AreEqual(0f, grid.Supply, 1e-6);
            Assert.AreEqual(0f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void IsPowered_compares_against_threshold()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 100f);
            grid.SetSupply(75f);
            Assert.IsTrue(a.IsPowered(0.75f));
            Assert.IsFalse(a.IsPowered(0.76f));
        }
    }
}
