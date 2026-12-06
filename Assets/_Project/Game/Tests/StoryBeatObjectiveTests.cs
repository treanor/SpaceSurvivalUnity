using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Ship;
using Ship.Systems;

namespace Ship.Game.Tests
{
    public class StoryBeatObjectiveTests
    {
        static Quest QuestWith(params QuestObjective[] objectives)
        {
            var q = ScriptableObject.CreateInstance<Quest>();
            q.objectives = new List<QuestObjective>(objectives);
            return q;
        }

        [Test]
        public void CompletesOnItsOwnBeat_AndOnNoOther()
        {
            var bridge = ScriptableObject.CreateInstance<StoryBeat>();
            var helm = ScriptableObject.CreateInstance<StoryBeat>();
            var mgr = new QuestManager();
            var quest = QuestWith(new StoryBeatObjective(bridge));
            mgr.StartQuest(quest);

            Assert.IsFalse(mgr.Handle(QuestEvent.StoryBeatReached(helm)).AnyChange, "a different beat");
            Assert.IsFalse(mgr.Handle(QuestEvent.ZoneEntered(ZoneId.Corridor)).AnyChange, "a different kind of event");

            var result = mgr.Handle(QuestEvent.StoryBeatReached(bridge));
            Assert.AreEqual(1, result.QuestsCompleted.Count);
            Assert.AreSame(quest, result.QuestsCompleted[0]);
        }

        [Test]
        public void WithNoBeatAssigned_NeverCompletes()
        {
            var mgr = new QuestManager();
            mgr.StartQuest(QuestWith(new StoryBeatObjective()));
            Assert.IsFalse(mgr.Handle(QuestEvent.StoryBeatReached(null)).AnyChange);
        }
    }
}
