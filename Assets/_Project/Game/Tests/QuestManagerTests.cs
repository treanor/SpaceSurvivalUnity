using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Ship;
using Ship.Systems;

namespace Ship.Game.Tests
{
    public class QuestManagerTests
    {
        static Quest QuestWith(params QuestObjective[] objectives)
        {
            var q = ScriptableObject.CreateInstance<Quest>();
            q.questID = "test";
            q.objectives = new List<QuestObjective>(objectives);
            return q;
        }

        [Test]
        public void RestoreObjective_CompletesQuest_WhenSystemReachesThreshold()
        {
            var quest = QuestWith(new RestoreObjective(ShipSystemId.Cooling, 0.9f));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            Assert.IsFalse(mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Cooling, 0.5f)).AnyChange,
                "Below threshold should not complete");

            var result = mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Cooling, 0.95f));

            Assert.AreEqual(1, result.QuestsCompleted.Count);
            Assert.AreSame(quest, result.QuestsCompleted[0]);
            Assert.IsTrue(mgr.Active[0].IsComplete);
        }

        [Test]
        public void IrrelevantEvent_IsIgnored()
        {
            var quest = QuestWith(new RestoreObjective(ShipSystemId.Cooling, 0.9f));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            // Wrong system, and a wholly different event kind — neither touches this objective.
            Assert.IsFalse(mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Reactor, 1f)).AnyChange);
            Assert.IsFalse(mgr.Handle(QuestEvent.ZoneEntered(ZoneId.Corridor)).AnyChange);
        }

        [Test]
        public void Objective_Latches_StaysCompleteAfterPlayerLeaves()
        {
            // A Reach is momentary: entered once, done forever.
            var quest = QuestWith(new ReachObjective(ZoneId.CryoBay));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            Assert.AreEqual(1, mgr.Handle(QuestEvent.ZoneEntered(ZoneId.CryoBay)).QuestsCompleted.Count);

            // Player walks elsewhere — no un-completion, and the stray event changes nothing.
            Assert.IsFalse(mgr.Handle(QuestEvent.ZoneEntered(ZoneId.Corridor)).AnyChange);
            Assert.IsTrue(mgr.Active[0].IsComplete);
        }

        [Test]
        public void MultiObjective_CompletesOnlyWhenAllSatisfied_InAnyOrder()
        {
            var quest = QuestWith(
                new RestoreObjective(ShipSystemId.Reactor, 0.9f),
                new ReachObjective(ZoneId.Reactor));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            // Restore satisfied first: objective latches, quest not complete yet.
            var r1 = mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Reactor, 0.95f));
            Assert.AreEqual(1, r1.ObjectivesCompleted.Count);
            Assert.AreEqual(0, r1.QuestsCompleted.Count);

            // Then reach: quest completes.
            var r2 = mgr.Handle(QuestEvent.ZoneEntered(ZoneId.Reactor));
            Assert.AreEqual(1, r2.ObjectivesCompleted.Count);
            Assert.AreEqual(1, r2.QuestsCompleted.Count);
        }

        [Test]
        public void Completion_IsReportedExactlyOnce()
        {
            var quest = QuestWith(new RestoreObjective(ShipSystemId.Cooling, 0.9f));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            Assert.IsTrue(mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Cooling, 1f)).AnyChange,
                "First satisfying event reports completion");
            Assert.IsFalse(mgr.Handle(QuestEvent.SystemCondition(ShipSystemId.Cooling, 1f)).AnyChange,
                "A repeat event reports nothing new");
        }

        [Test]
        public void StartQuest_IsIdempotent()
        {
            var quest = QuestWith(new ReachObjective(ZoneId.CryoBay));
            var mgr = new QuestManager();
            var a = mgr.StartQuest(quest);
            var b = mgr.StartQuest(quest);

            Assert.AreSame(a, b);
            Assert.AreEqual(1, mgr.Active.Count);
        }

        [Test]
        public void SalvageObjective_CompletesWhenInventoryReachesCount()
        {
            var scrap = ScriptableObject.CreateInstance<ItemDefinition>();
            scrap.itemID = "scrap";
            var quest = QuestWith(new SalvageObjective(scrap, 3));
            var mgr = new QuestManager();
            mgr.StartQuest(quest);

            Assert.IsFalse(mgr.Handle(QuestEvent.InventoryChanged(scrap, 2)).AnyChange, "2 of 3 is not enough");
            Assert.AreEqual(1, mgr.Handle(QuestEvent.InventoryChanged(scrap, 3)).QuestsCompleted.Count);
        }
    }
}
