using Ship.Systems;

namespace Ship
{
    /// A world event the quest system reacts to. Tagged struct (Unity's C# has no native
    /// discriminated unions): Type says which payload fields are meaningful. Built via factories.
    /// Emitted by interactions (a repair completing, a pickup), by zone triggers, or by the sim
    /// itself (a system crossing a threshold from cascading recovery) — the quest system never polls.
    public readonly struct QuestEvent
    {
        public enum Kind { SystemCondition, ZoneEntered, InventoryChanged, StoryBeat }

        public readonly Kind Type;
        public readonly ShipSystemId System;   // SystemCondition
        public readonly float Condition;       // SystemCondition
        public readonly ZoneId Zone;           // ZoneEntered
        public readonly ItemDefinition Item;   // InventoryChanged
        public readonly int Count;             // InventoryChanged
        public readonly StoryBeat Beat;        // StoryBeat

        QuestEvent(Kind type, ShipSystemId system, float condition, ZoneId zone, ItemDefinition item, int count, StoryBeat beat = null)
        {
            Type = type; System = system; Condition = condition; Zone = zone; Item = item; Count = count; Beat = beat;
        }

        /// A story beat happened: the player reached a place or used something that matters to the plot.
        public static QuestEvent StoryBeatReached(StoryBeat beat)
            => new QuestEvent(Kind.StoryBeat, default, 0f, default, null, 0, beat);

        /// A system's condition is now `condition` (a repair completed, or the sim recalculated it).
        public static QuestEvent SystemCondition(ShipSystemId system, float condition)
            => new QuestEvent(Kind.SystemCondition, system, condition, default, null, 0);

        /// The player entered a zone.
        public static QuestEvent ZoneEntered(ZoneId zone)
            => new QuestEvent(Kind.ZoneEntered, default, 0f, zone, null, 0);

        /// The player now holds `count` of `item`.
        public static QuestEvent InventoryChanged(ItemDefinition item, int count)
            => new QuestEvent(Kind.InventoryChanged, default, 0f, default, item, count);
    }
}
