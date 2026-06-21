using Ship.Systems;

namespace Ship.AI
{
    /// What MissionDirector.Tick returns each tick. NewLines is empty except on a
    /// beat transition (and the very first tick), so subtitles aren't re-emitted.
    public readonly struct DirectorState
    {
        public readonly int CurrentBeat;
        public readonly string ObjectiveText;
        public readonly bool HasTarget;
        public readonly ZoneId Target;
        public readonly string[] NewLines;
        public readonly DirectorCommand Command;
        public readonly bool IsComplete;

        public DirectorState(
            int currentBeat, string objectiveText, bool hasTarget, ZoneId target,
            string[] newLines, DirectorCommand command, bool isComplete)
        {
            CurrentBeat = currentBeat;
            ObjectiveText = objectiveText;
            HasTarget = hasTarget;
            Target = target;
            NewLines = newLines;
            Command = command;
            IsComplete = isComplete;
        }
    }
}
