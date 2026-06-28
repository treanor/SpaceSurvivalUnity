using System;
using System.Collections.Generic;

namespace Ship
{
    /// The player's held items: a simple item -> count bag. Plain C#, unit-testable. Raises
    /// Changed(item, newTotal) whenever a count changes, so a host can forward it (e.g. as a
    /// QuestEvent) without the inventory knowing quests exist. No slots, weight, or stacking limits —
    /// add those only when a feature needs them.
    public sealed class Inventory
    {
        readonly Dictionary<ItemDefinition, int> _counts = new Dictionary<ItemDefinition, int>();

        /// Raised after a count changes: (item, new total held).
        public event Action<ItemDefinition, int> Changed;

        public IReadOnlyDictionary<ItemDefinition, int> Counts => _counts;

        public int Count(ItemDefinition item)
            => item != null && _counts.TryGetValue(item, out var n) ? n : 0;

        public void Add(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0) return;
            int total = Count(item) + amount;
            _counts[item] = total;
            Changed?.Invoke(item, total);
        }

        /// Remove up to `amount`. Returns false (and changes nothing) if fewer than `amount` are held.
        public bool Remove(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            int total = Count(item);
            if (total < amount) return false;
            total -= amount;
            if (total == 0) _counts.Remove(item); else _counts[item] = total;
            Changed?.Invoke(item, total);
            return true;
        }
    }
}
