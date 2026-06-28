using System.Collections.Generic;

namespace Ship
{
    /// The AI's campaign sequencer: an ordered list of quests it hands out one at a time. Plain C#,
    /// unit-testable. The QuestRunner asks it what to offer (on start, and each time the current quest
    /// completes). Linear for now — prerequisites/branching can replace the index later without
    /// touching callers.
    public sealed class QuestDirector
    {
        readonly IReadOnlyList<Quest> _campaign;
        int _index = -1;

        public QuestDirector(IReadOnlyList<Quest> campaign)
            => _campaign = campaign ?? new List<Quest>();

        /// The quest currently being handed out, or null before the first Advance / after the end.
        public Quest Current => (_index >= 0 && _index < _campaign.Count) ? _campaign[_index] : null;

        /// True once the campaign has been advanced past its last quest.
        public bool IsFinished => _index >= _campaign.Count;

        /// Advance to and return the next quest, or null when the campaign is finished.
        public Quest Advance()
        {
            if (_index < _campaign.Count) _index++;
            return Current;
        }
    }
}
