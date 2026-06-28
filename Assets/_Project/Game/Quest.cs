using UnityEngine;
using System.Collections.Generic;

namespace Ship
{
    /// Authored definition of a quest (immutable content). Runtime progress — which objectives
    /// are done this playthrough, the quest's state — is owned by the quest manager, NOT stored here.
    [CreateAssetMenu(fileName = "Quest", menuName = "Scriptable Objects/Quest")]
    public class Quest : ScriptableObject
    {
        public string questID;
        public string questName;
        [TextArea] public string questDescription;

        /// The AI's line when it hands this quest out (its "voice"). Shown by the QuestRunner.
        [TextArea] public string offerLine;

        /// Typed objectives, authored inline. SerializeReference = polymorphic (Restore/Reach/Salvage/...).
        [SerializeReference] public List<QuestObjective> objectives = new List<QuestObjective>();
    }
}
