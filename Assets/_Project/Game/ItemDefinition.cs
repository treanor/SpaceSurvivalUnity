using UnityEngine;

namespace Ship
{
    /// An item the player can hold — a raw material to scavenge, or a fabricated part. The asset
    /// reference IS its identity: compare ItemDefinitions by reference, never by id. itemID and
    /// displayName are for save files and UI, not for equality. Kept minimal; add category/icon when
    /// something actually needs them.
    [CreateAssetMenu(fileName = "Item", menuName = "Scriptable Objects/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        public string itemID;
        public string displayName;

        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;
    }
}
