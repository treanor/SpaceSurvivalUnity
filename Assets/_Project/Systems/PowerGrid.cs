using System.Collections.Generic;

namespace Ship.Systems
{
    /// Reactor output shared across consumers. Allocation is proportional (brownout): when supply
    /// can't meet total demand, every consumer gets the same fraction. Consumers hold a handle and
    /// read their own Satisfaction, so a later priority scheme can differ per consumer without
    /// changing callers. No Unity dependency.
    public sealed class PowerGrid
    {
        readonly List<PowerConsumer> _consumers = new List<PowerConsumer>();

        public float Supply { get; private set; }
        public float TotalDemand { get; private set; }
        public float Satisfaction { get; private set; } = 1f;
        public IReadOnlyList<PowerConsumer> Consumers => _consumers;

        public PowerConsumer AddConsumer(string name, float demand)
        {
            var c = new PowerConsumer(this, name, demand);
            _consumers.Add(c);
            Recompute();
            return c;
        }

        public void RemoveConsumer(PowerConsumer consumer)
        {
            if (consumer != null && _consumers.Remove(consumer)) Recompute();
        }

        /// Set this tick's available supply (the sim calls this once per tick from reactor output).
        public void SetSupply(float supply)
        {
            Supply = supply < 0f ? 0f : supply;
            Recompute();
        }

        internal void Recompute()
        {
            float total = 0f;
            foreach (var c in _consumers) total += c.Demand;
            TotalDemand = total;
            Satisfaction = total <= 0f ? 1f : Clamp01(Supply / total);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// A handle on the grid for one consumer: its demand, and how much of it is being met.
    public sealed class PowerConsumer
    {
        readonly PowerGrid _grid;
        float _demand;

        internal PowerConsumer(PowerGrid grid, string name, float demand)
        {
            _grid = grid;
            Name = name;
            _demand = demand < 0f ? 0f : demand;
        }

        public string Name { get; }

        public float Demand
        {
            get => _demand;
            set { _demand = value < 0f ? 0f : value; _grid.Recompute(); }
        }

        public float Satisfaction => _grid.Satisfaction;
        public bool IsPowered(float threshold) => Satisfaction >= threshold;
    }
}
