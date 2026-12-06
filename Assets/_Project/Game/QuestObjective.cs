using System;
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// One checkpoint of a quest. The *type* is the verb (restore / reach / salvage), and each type
    /// carries exactly its own data and knows which event satisfies it — so illegal combinations
    /// (a Reach with a stray count) can't be expressed. No stored isCompleted: the manager reacts to
    /// events, asks objectives IsSatisfiedBy(event), and owns latching + progress.
    ///
    /// Authored inline in a Quest via [SerializeReference] (a closed serializable hierarchy, per
    /// CLAUDE.md). Plain [Serializable] classes, so IsSatisfiedBy is unit-testable. The parameterless
    /// ctor is for the inspector/serializer; the others are for code + tests.
    [Serializable]
    public abstract class QuestObjective
    {
        [SerializeField] string description;
        public string Description => description;

        protected QuestObjective() { }
        protected QuestObjective(string description) { this.description = description; }

        /// Optional waypoint for the HUD/AI. Null = no fixed location.
        public virtual ZoneId? Target => null;

        /// True if this event satisfies the objective. The manager latches on the first true.
        public abstract bool IsSatisfiedBy(in QuestEvent e);
    }

    /// Satisfied when a system's condition is restored to (>=) a threshold.
    [Serializable]
    public sealed class RestoreObjective : QuestObjective
    {
        [SerializeField] ShipSystemId system;
        [Range(0f, 1f)] [SerializeField] float threshold = 0.9f;

        public RestoreObjective() { }
        public RestoreObjective(ShipSystemId system, float threshold = 0.9f, string description = null)
            : base(description) { this.system = system; this.threshold = threshold; }

        public override bool IsSatisfiedBy(in QuestEvent e)
            => e.Type == QuestEvent.Kind.SystemCondition && e.System == system && e.Condition >= threshold;
    }

    /// Satisfied when the player enters a target zone.
    [Serializable]
    public sealed class ReachObjective : QuestObjective
    {
        [SerializeField] ZoneId zone;

        public ReachObjective() { }
        public ReachObjective(ZoneId zone, string description = null)
            : base(description) { this.zone = zone; }

        public override ZoneId? Target => zone;

        public override bool IsSatisfiedBy(in QuestEvent e)
            => e.Type == QuestEvent.Kind.ZoneEntered && e.Zone == zone;
    }

    /// Satisfied when a story beat happens (the player reaches a place or uses something).
    [Serializable]
    public sealed class StoryBeatObjective : QuestObjective
    {
        [SerializeField] StoryBeat beat;

        public StoryBeatObjective() { }
        public StoryBeatObjective(StoryBeat beat, string description = null)
            : base(description) { this.beat = beat; }

        public override bool IsSatisfiedBy(in QuestEvent e)
            => e.Type == QuestEvent.Kind.StoryBeat && beat != null && e.Beat == beat;
    }

    /// Satisfied when the player holds at least `count` of an item.
    [Serializable]
    public sealed class SalvageObjective : QuestObjective
    {
        [SerializeField] ItemDefinition item;
        [SerializeField] int count = 1;

        public SalvageObjective() { }
        public SalvageObjective(ItemDefinition item, int count = 1, string description = null)
            : base(description) { this.item = item; this.count = count; }

        public override bool IsSatisfiedBy(in QuestEvent e)
            => e.Type == QuestEvent.Kind.InventoryChanged && e.Item == item && e.Count >= count;
    }
}
