using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ship
{
    /// A named, box-shaped part of the ship.
    [Serializable]
    public struct ShipPlace
    {
        public string name;
        public Vector3 centre;
        public Vector3 size;
    }

    /// A deck, by the height of its floor.
    [Serializable]
    public struct DeckLevel
    {
        public string name;
        public float floor;
    }

    /// Answers "where am I?" from a list of places. Ship convention: bow is +z, port is -x, up is +y.
    public static class ShipPlaces
    {
        /// The smallest place containing the point (a room inside a hall wins), or -1 if none does.
        public static int Find(IReadOnlyList<ShipPlace> places, Vector3 point)
        {
            int found = -1;
            float smallest = float.PositiveInfinity;
            for (int i = 0; i < places.Count; i++)
            {
                Vector3 d = point - places[i].centre, half = places[i].size / 2f;
                if (Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y || Mathf.Abs(d.z) > half.z) continue;
                float volume = places[i].size.x * places[i].size.y * places[i].size.z;
                if (volume < smallest) { smallest = volume; found = i; }
            }
            return found;
        }

        /// The highest deck whose floor is at or below the height, or null below them all.
        public static string Deck(IReadOnlyList<DeckLevel> decks, float height)
        {
            string name = null;
            float best = float.NegativeInfinity;
            for (int i = 0; i < decks.Count; i++)
                if (decks[i].floor <= height && decks[i].floor > best) { best = decks[i].floor; name = decks[i].name; }
            return name;
        }

        /// Which way a direction points, in ship terms.
        public static string Facing(Vector3 forward)
        {
            float x = Mathf.Abs(forward.x), y = Mathf.Abs(forward.y), z = Mathf.Abs(forward.z);
            if (z >= x && z >= y) return forward.z >= 0f ? "FORE" : "AFT";
            if (x >= y) return forward.x >= 0f ? "STARBOARD" : "PORT";
            return forward.y >= 0f ? "UP" : "DOWN";
        }
    }
}
