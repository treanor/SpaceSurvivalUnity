using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Ship;

namespace Ship.Game.Tests
{
    public class QuestDirectorTests
    {
        static Quest Q(string id)
        {
            var q = ScriptableObject.CreateInstance<Quest>();
            q.questID = id; q.questName = id;
            return q;
        }

        [Test]
        public void Current_IsNull_BeforeFirstAdvance()
        {
            var d = new QuestDirector(new List<Quest> { Q("a") });
            Assert.IsNull(d.Current);
            Assert.IsFalse(d.IsFinished);
        }

        [Test]
        public void Advance_HandsOutQuests_InOrder_ThenFinishes()
        {
            var a = Q("a"); var b = Q("b"); var c = Q("c");
            var d = new QuestDirector(new List<Quest> { a, b, c });

            Assert.AreSame(a, d.Advance());
            Assert.AreSame(b, d.Advance());
            Assert.AreSame(c, d.Advance());

            Assert.IsNull(d.Advance(), "Past the end returns null");
            Assert.IsTrue(d.IsFinished);
        }

        [Test]
        public void EmptyCampaign_FinishesImmediately()
        {
            var d = new QuestDirector(new List<Quest>());
            Assert.IsNull(d.Advance());
            Assert.IsTrue(d.IsFinished);
        }

        [Test]
        public void NullCampaign_IsSafe()
        {
            var d = new QuestDirector(null);
            Assert.IsNull(d.Advance());
            Assert.IsTrue(d.IsFinished);
        }
    }
}
