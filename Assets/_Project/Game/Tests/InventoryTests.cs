using NUnit.Framework;
using UnityEngine;
using Ship;

namespace Ship.Game.Tests
{
    public class InventoryTests
    {
        static ItemDefinition Item(string id)
        {
            var i = ScriptableObject.CreateInstance<ItemDefinition>();
            i.itemID = id;
            return i;
        }

        [Test]
        public void Add_IncrementsCount_AndRaisesChangedWithNewTotal()
        {
            var scrap = Item("scrap");
            var inv = new Inventory();
            ItemDefinition raisedItem = null;
            int raisedTotal = -1;
            inv.Changed += (it, n) => { raisedItem = it; raisedTotal = n; };

            inv.Add(scrap, 2);
            Assert.AreEqual(2, inv.Count(scrap));
            Assert.AreSame(scrap, raisedItem);
            Assert.AreEqual(2, raisedTotal);

            inv.Add(scrap);
            Assert.AreEqual(3, inv.Count(scrap));
            Assert.AreEqual(3, raisedTotal);
        }

        [Test]
        public void Count_IsZero_ForUnheldItem()
        {
            var inv = new Inventory();
            Assert.AreEqual(0, inv.Count(Item("unknown")));
        }

        [Test]
        public void Remove_FailsAndChangesNothing_WhenInsufficient()
        {
            var scrap = Item("scrap");
            var inv = new Inventory();
            inv.Add(scrap, 1);

            Assert.IsFalse(inv.Remove(scrap, 2));
            Assert.AreEqual(1, inv.Count(scrap));
        }

        [Test]
        public void Remove_DecrementsAndDropsKeyAtZero()
        {
            var scrap = Item("scrap");
            var inv = new Inventory();
            inv.Add(scrap, 2);

            Assert.IsTrue(inv.Remove(scrap, 2));
            Assert.AreEqual(0, inv.Count(scrap));
            Assert.IsFalse(inv.Counts.ContainsKey(scrap), "Zero-count items should not linger as keys");
        }

        [Test]
        public void IgnoresNullAndNonPositiveAmounts()
        {
            var inv = new Inventory();
            inv.Add(null, 5);
            inv.Add(Item("x"), 0);
            inv.Add(Item("y"), -3);
            Assert.AreEqual(0, inv.Counts.Count);
        }
    }
}
