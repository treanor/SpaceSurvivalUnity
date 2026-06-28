namespace Ship
{
    /// Runtime progress for one active quest. References the immutable Quest definition and owns
    /// this playthrough's latched objective-completion and quest state. The asset is never mutated.
    public sealed class QuestProgress
    {
        public Quest Quest { get; }
        public QuestState State { get; private set; }

        readonly bool[] _objectiveDone;

        public QuestProgress(Quest quest)
        {
            Quest = quest;
            int count = quest.objectives != null ? quest.objectives.Count : 0;
            _objectiveDone = new bool[count];
            // A quest with no objectives can never be completed by evaluation; treat it as done up front.
            State = count == 0 ? QuestState.Completed : QuestState.InProgress;
        }

        public int ObjectiveCount => _objectiveDone.Length;
        public bool IsObjectiveComplete(int index) => _objectiveDone[index];
        public bool IsComplete => State == QuestState.Completed;

        /// Latch an objective complete. Returns true only on the call that newly completes it.
        internal bool LatchObjective(int index)
        {
            if (_objectiveDone[index]) return false;
            _objectiveDone[index] = true;
            return true;
        }

        internal void MarkComplete() => State = QuestState.Completed;
    }
}
