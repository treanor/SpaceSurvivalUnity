using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Ship.Systems;

namespace Ship
{
    /// Dev harness for the quest + inventory systems. Shows active quests + objective progress and the
    /// current inventory (IMGUI), and drives the event-driven QuestManager by hand: [R] assigns a random
    /// quest, the system/zone buttons fire sample world events, and the item buttons add to a REAL
    /// Inventory whose Changed event is forwarded to the manager. No tick — the manager only reacts to
    /// events; Update only reads the keyboard.
    public sealed class QuestTestBench : MonoBehaviour
    {
        [SerializeField] List<Quest> questPool = new List<Quest>();
        [SerializeField] List<ItemDefinition> itemPool = new List<ItemDefinition>();

        readonly QuestManager _manager = new QuestManager();
        readonly Inventory _inventory = new Inventory();
        readonly List<string> _log = new List<string>();
        Vector2 _scroll;

        void Awake() { _inventory.Changed += OnInventoryChanged; }
        void OnDestroy() { _inventory.Changed -= OnInventoryChanged; }

        void OnInventoryChanged(ItemDefinition item, int newTotal)
            => Submit(QuestEvent.InventoryChanged(item, newTotal), $"hold {item.Label} x{newTotal}");

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) AssignRandomQuest();
        }

        void AssignRandomQuest()
        {
            if (questPool == null || questPool.Count == 0) { Log("Pool is empty — no quests to assign."); return; }
            var quest = questPool[Random.Range(0, questPool.Count)];
            var progress = _manager.StartQuest(quest);
            Log($"Assigned: {Title(quest)}  ({progress.ObjectiveCount} objective(s))");
        }

        void Submit(QuestEvent e, string label)
        {
            var update = _manager.Handle(e);
            foreach (var o in update.ObjectivesCompleted) Log($"  done: {o.Objective.Description}");
            foreach (var q in update.QuestsCompleted) Log($"COMPLETE: {Title(q)}");
            if (!update.AnyChange) Log($"  (no quest cared about: {label})");
        }

        // ---- UI ----

        void OnGUI()
        {
            GUI.skin.label.richText = true;
            GUILayout.BeginArea(new Rect(12, 12, 440, Screen.height - 24), GUI.skin.box);

            GUILayout.Label("<b>QUEST TEST BENCH</b>   <i>[R] assign random quest</i>");
            GUILayout.Space(4);

            GUILayout.Label("<b>Active quests</b>");
            if (_manager.Active.Count == 0)
                GUILayout.Label("   <i>(none — press R or the button below)</i>");
            foreach (var progress in _manager.Active)
            {
                var quest = progress.Quest;
                string state = progress.IsComplete ? "<color=#7CFC7C>COMPLETE</color>" : progress.State.ToString();
                GUILayout.Label($"• <b>{Title(quest)}</b> — {state}");
                for (int i = 0; i < quest.objectives.Count; i++)
                {
                    string mark = progress.IsObjectiveComplete(i) ? "<color=#7CFC7C>[x]</color>" : "[ ]";
                    string desc = quest.objectives[i] != null ? quest.objectives[i].Description : "<null>";
                    GUILayout.Label($"     {mark} {desc}");
                }
            }

            GUILayout.Space(8);
            if (GUILayout.Button("Assign Random Quest")) AssignRandomQuest();

            GUILayout.Space(8);
            GUILayout.Label("<b>Inventory</b>");
            if (_inventory.Counts.Count == 0) GUILayout.Label("   <i>(empty)</i>");
            foreach (var kv in _inventory.Counts) GUILayout.Label($"   {kv.Key.Label} x{kv.Value}");
            if (itemPool != null && itemPool.Count > 0)
            {
                GUILayout.Label("Pick up →");
                GUILayout.BeginHorizontal();
                foreach (var item in itemPool)
                    if (item != null && GUILayout.Button("+" + item.Label)) _inventory.Add(item, 1);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(8);
            GUILayout.Label("<b>Fire world events</b>");
            GUILayout.Label("Repair system →");
            GUILayout.BeginHorizontal();
            foreach (ShipSystemId sys in new[] { ShipSystemId.Reactor, ShipSystemId.Cooling, ShipSystemId.LifeSupport })
                if (GUILayout.Button(sys.ToString())) Submit(QuestEvent.SystemCondition(sys, 1f), $"repair {sys}");
            GUILayout.EndHorizontal();

            GUILayout.Label("Enter zone →");
            GUILayout.BeginHorizontal();
            foreach (ZoneId z in new[] { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor })
                if (GUILayout.Button(z.ToString())) Submit(QuestEvent.ZoneEntered(z), $"enter {z}");
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("<b>Log</b>");
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(140));
            for (int i = _log.Count - 1; i >= 0; i--) GUILayout.Label(_log[i]);
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        void Log(string line)
        {
            _log.Add(line);
            if (_log.Count > 50) _log.RemoveAt(0);
            Debug.Log($"[QuestBench] {line}");
        }

        static string Title(Quest q) => string.IsNullOrEmpty(q.questName) ? q.name : q.questName;

#if UNITY_EDITOR
        // Convenience: auto-fill the pools from all assets so the scene "just works".
        void Reset() => AutoPopulate();
        void OnValidate()
        {
            if (questPool == null || questPool.Count == 0) PopulateQuests();
            if (itemPool == null || itemPool.Count == 0) PopulateItems();
        }

        void AutoPopulate() { PopulateQuests(); PopulateItems(); }

        void PopulateQuests()
        {
            questPool = new List<Quest>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Quest"))
                questPool.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<Quest>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
        }

        void PopulateItems()
        {
            itemPool = new List<ItemDefinition>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:ItemDefinition"))
                itemPool.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
        }
#endif
    }
}
