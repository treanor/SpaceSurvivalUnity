using NUnit.Framework;
using UnityEngine;
using Ship;

namespace Ship.Game.Tests
{
    public class WayfindingTests
    {
        static readonly Vector3[] Keel = { new Vector3(0, 0, 0), new Vector3(0, 0, 50), new Vector3(0, 0, 100) };

        [Test]
        public void Route_StartsAtNearestStop_AndMovesOnWhenReached()
        {
            var route = new RouteTracker(Keel, 5f, new Vector3(0, 0, 40));
            Assert.AreEqual(1, route.Index, "nearest stop");
            route.Advance(new Vector3(0, 0, 47));
            Assert.AreEqual(2, route.Index, "reached stop 1, on to stop 2");
        }

        [Test]
        public void Route_SkipsAhead_NeverGoesBack_AndHoldsTheLastStop()
        {
            var route = new RouteTracker(Keel, 5f, new Vector3(0, 0, -20));
            Assert.AreEqual(0, route.Index);
            route.Advance(new Vector3(0, 0, 52)); // took a short cut past stop 0
            Assert.AreEqual(2, route.Index);
            route.Advance(new Vector3(0, 0, 0));
            Assert.AreEqual(2, route.Index, "going back does not rewind");
            route.Advance(new Vector3(0, 0, 100));
            Assert.AreEqual(2, route.Index, "the last stop stays current");
        }

        [Test]
        public void Route_MovesOn_WhenAStopIsPassedWithoutBeingTouched()
        {
            var route = new RouteTracker(Keel, 5f, new Vector3(0, 0, -20));
            route.Advance(new Vector3(20, 0, 30)); // wide of stop 0, but beyond it
            Assert.AreEqual(1, route.Index);
        }

        [Test]
        public void HeldStop_CannotBeSkipped_AndHoldsUntilReleased()
        {
            var held = new[] { false, true, false };
            var route = new RouteTracker(Keel, 5f, new Vector3(0, 0, 98), held); // nearest is stop 2, beyond the held one
            Assert.AreEqual(1, route.Index, "cannot start beyond a held stop");
            route.Advance(new Vector3(0, 0, 50));
            Assert.AreEqual(1, route.Index, "standing on it is not enough");
            route.Advance(new Vector3(0, 0, 100));
            Assert.AreEqual(1, route.Index, "nor is going on without it");
            route.Release(1);
            Assert.AreEqual(2, route.Index);
        }

        [Test]
        public void HeldStop_ReleasedEarly_IsJustAStop()
        {
            var route = new RouteTracker(Keel, 5f, new Vector3(0, 0, -20), new[] { false, true, false });
            route.Release(1);
            Assert.AreEqual(0, route.Index);
            route.Advance(new Vector3(0, 0, 52));
            Assert.AreEqual(2, route.Index);
        }

        [Test]
        public void Route_WithNoStops_HasNone()
        {
            Assert.IsFalse(new RouteTracker(new Vector3[0], 5f, Vector3.zero).HasStops);
        }

        [Test]
        public void Places_FindTheSmallestContaining_OrNone()
        {
            var places = new[]
            {
                new ShipPlace { name = "hall", centre = Vector3.zero, size = new Vector3(40, 10, 40) },
                new ShipPlace { name = "booth", centre = new Vector3(5, 0, 5), size = new Vector3(4, 4, 4) },
            };
            Assert.AreEqual(1, ShipPlaces.Find(places, new Vector3(5, 0, 5)));
            Assert.AreEqual(0, ShipPlaces.Find(places, new Vector3(-10, 0, 0)));
            Assert.AreEqual(-1, ShipPlaces.Find(places, new Vector3(0, 50, 0)));
        }

        [Test]
        public void Deck_IsTheHighestFloorAtOrBelow()
        {
            var decks = new[] { new DeckLevel { name = "main", floor = -3 }, new DeckLevel { name = "upper", floor = 22 } };
            Assert.AreEqual("main", ShipPlaces.Deck(decks, 0f));
            Assert.AreEqual("upper", ShipPlaces.Deck(decks, 25f));
            Assert.IsNull(ShipPlaces.Deck(decks, -10f));
        }

        [Test]
        public void Facing_UsesShipTerms()
        {
            Assert.AreEqual("FORE", ShipPlaces.Facing(Vector3.forward));
            Assert.AreEqual("AFT", ShipPlaces.Facing(Vector3.back));
            Assert.AreEqual("PORT", ShipPlaces.Facing(Vector3.left));
            Assert.AreEqual("STARBOARD", ShipPlaces.Facing(Vector3.right));
            Assert.AreEqual("DOWN", ShipPlaces.Facing(new Vector3(0.1f, -1f, 0.2f)));
        }
    }
}
