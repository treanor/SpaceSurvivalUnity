using System.Collections.Generic;

namespace Ship
{
    /// Owns runtime quest progress. Hands out quests, and reacts to world events: on each event it
    /// re-checks only the not-yet-done objectives that *react* to that event, latches the satisfied
    /// ones (so momentary objectives like "reach X" stay done), and completes a quest when all its
    /// objectives have latched. No heartbeat — it never polls; it only handles events that arrive.
    /// Plain C#: no scene dependency, unit-testable. A host subscribes to Soap channels (interaction
    /// completions, zone triggers, sim state changes) and forwards each as a QuestEvent.
    public sealed class QuestManager
    {
        readonly List<QuestProgress> _active = new List<QuestProgress>();
        public IReadOnlyList<QuestProgress> Active => _active;

        /// Begin tracking a quest. A quest already active is returned unchanged (no duplicate).
        public QuestProgress StartQuest(Quest quest)
        {
            var existing = Find(quest);
            if (existing != null) return existing;
            var progress = new QuestProgress(quest);
            _active.Add(progress);
            return progress;
        }

        public bool IsActive(Quest quest) => Find(quest) != null;

        /// Dispatch a world event to the active quests. Reports what *newly* completed (each objective
        /// and quest exactly once) for the host to react to — dialogue, unlocks, HUD toasts.
        public QuestUpdate Handle(in QuestEvent e)
        {
            List<QuestObjectiveRef> completedObjectives = null;
            List<Quest> completedQuests = null;

            foreach (var progress in _active)
            {
                if (progress.IsComplete) continue;

                var objectives = progress.Quest.objectives;
                bool allDone = true;
                for (int i = 0; i < objectives.Count; i++)
                {
                    if (progress.IsObjectiveComplete(i)) continue;

                    if (objectives[i] != null && objectives[i].IsSatisfiedBy(e))
                    {
                        if (progress.LatchObjective(i))
                            (completedObjectives ??= new List<QuestObjectiveRef>())
                                .Add(new QuestObjectiveRef(progress.Quest, i));
                    }
                    else
                    {
                        allDone = false;
                    }
                }

                if (allDone && objectives.Count > 0)
                {
                    progress.MarkComplete();
                    (completedQuests ??= new List<Quest>()).Add(progress.Quest);
                }
            }

            return new QuestUpdate(
                completedObjectives ?? EmptyObjectives,
                completedQuests ?? EmptyQuests);
        }

        QuestProgress Find(Quest quest)
        {
            foreach (var progress in _active)
                if (progress.Quest == quest) return progress;
            return null;
        }

        static readonly IReadOnlyList<QuestObjectiveRef> EmptyObjectives = new QuestObjectiveRef[0];
        static readonly IReadOnlyList<Quest> EmptyQuests = new Quest[0];
    }

    /// A reference to a specific objective within a quest (index into Quest.objectives).
    public readonly struct QuestObjectiveRef
    {
        public readonly Quest Quest;
        public readonly int Index;
        public QuestObjectiveRef(Quest quest, int index) { Quest = quest; Index = index; }
        public QuestObjective Objective => Quest.objectives[Index];
    }

    /// What newly completed in response to a QuestManager.Handle — for the host to react to.
    public readonly struct QuestUpdate
    {
        public readonly IReadOnlyList<QuestObjectiveRef> ObjectivesCompleted;
        public readonly IReadOnlyList<Quest> QuestsCompleted;

        public QuestUpdate(IReadOnlyList<QuestObjectiveRef> objectives, IReadOnlyList<Quest> quests)
        {
            ObjectivesCompleted = objectives;
            QuestsCompleted = quests;
        }

        public bool AnyChange => ObjectivesCompleted.Count > 0 || QuestsCompleted.Count > 0;
    }
}
