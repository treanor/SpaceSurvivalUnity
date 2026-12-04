using UnityEngine;

namespace Ship.Player
{
    public enum GreyboxKind { Compartment, Structure, Prop, Fixture, Light, Label, Hull }

    /// Marks an object as placeholder greybox, so it can be found when it is time to replace it with art.
    /// Every object the greybox kit creates carries one. Find them with Ship > Greybox in the menu, or by
    /// searching the Hierarchy for "t:GreyboxPart".
    public sealed class GreyboxPart : MonoBehaviour
    {
        public GreyboxKind kind;
        [Tooltip("What this stands in for, if it isn't obvious from the name.")]
        public string standsFor;
    }
}
