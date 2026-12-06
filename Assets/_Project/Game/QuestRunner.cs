using System.Collections.Generic;
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Session host: the AI handing out quests. Owns the QuestManager, the Inventory, and a
    /// QuestDirector (the campaign sequence). On load it offers the first quest with the AI's line;
    /// each time the current quest completes it advances the director and offers the next. It LISTENS
    /// to world event channels (Soap) raised by emitters — never polls. Pickups feed the inventory;
    /// zone/repair events feed the quest manager. Emitters only announce; this host connects the dots.
    public sealed class QuestRunner : MonoBehaviour
    {
        [Header("Campaign — quests the AI hands out, in order")]
        [SerializeField] List<Quest> campaign = new List<Quest>();
        [TextArea] [SerializeField] string finishedLine = "That's the worst of it. We're still here — and that's the job now.";

        [Header("Refs")]
        [SerializeField] ShipSimulationHost simHost; // reads ship state (not the player) when priming

        [Header("World event channels (raised by emitters / inventory)")]
        [SerializeField] ScriptableEventItemStack inventoryChanged;
        [SerializeField] ScriptableEventZoneId zoneEntered;
        [SerializeField] ScriptableEventShipSystemId systemRestored;
        [SerializeField] ScriptableEventStoryBeat storyBeat;

        readonly QuestManager _manager = new QuestManager();
        readonly List<string> _log = new List<string>();
        // Local mirror of the player's inventory, built from the channel — so we can prime a newly
        // offered quest and draw the HUD without holding a reference to the player's inventory.
        readonly Dictionary<ItemDefinition, int> _heldItems = new Dictionary<ItemDefinition, int>();
        readonly List<StoryBeat> _beats = new List<StoryBeat>(); // beats that have happened, for priming
        QuestDirector _director;
        QuestProgress _current;
        string _line;

        /// Progress on the quest currently handed out; null once the campaign is finished.
        public QuestProgress CurrentProgress => _current;
        Vector2 _scroll;

        void Awake() => _director = new QuestDirector(campaign);

        void OnEnable()
        {
            if (inventoryChanged != null) inventoryChanged.OnRaised += OnInventoryChanged;
            if (zoneEntered != null) zoneEntered.OnRaised += OnZoneEntered;
            if (systemRestored != null) systemRestored.OnRaised += OnSystemRestored;
            if (storyBeat != null) storyBeat.OnRaised += OnStoryBeat;
        }

        void OnDisable()
        {
            if (inventoryChanged != null) inventoryChanged.OnRaised -= OnInventoryChanged;
            if (zoneEntered != null) zoneEntered.OnRaised -= OnZoneEntered;
            if (systemRestored != null) systemRestored.OnRaised -= OnSystemRestored;
            if (storyBeat != null) storyBeat.OnRaised -= OnStoryBeat;
        }

        void Start() => OfferNext();

        /// Hand out the next quest in the campaign, with the AI's line. Ends with the finished line.
        void OfferNext()
        {
            var quest = _director.Advance();
            if (quest == null) { _current = null; Say(finishedLine); return; }
            _current = _manager.StartQuest(quest);
            Say(string.IsNullOrEmpty(quest.offerLine) ? "New objective: " + Title(quest) : quest.offerLine);
            PrimeCurrentState();
        }

        /// Replay the current world state into the manager so an objective the player already satisfied
        /// out of order (e.g. repaired a system before its quest was handed out) latches immediately,
        /// instead of waiting for a fresh event that may never come again. Completing it here cascades
        /// through Submit -> OfferNext, so a fully-out-of-order campaign still resolves.
        void PrimeCurrentState()
        {
            if (simHost != null && simHost.Simulation != null)
            {
                foreach (var s in simHost.Simulation.Systems)
                    Submit(QuestEvent.SystemCondition(s.Id, s.Condition));
                Submit(QuestEvent.ZoneEntered(simHost.CurrentZone));
            }
            foreach (var kv in _heldItems)
                Submit(QuestEvent.InventoryChanged(kv.Key, kv.Value));
            for (int i = 0; i < _beats.Count; i++)
                Submit(QuestEvent.StoryBeatReached(_beats[i]));
        }

        // --- world events in (emitters announce; we translate to quest events) ---
        void OnZoneEntered(ZoneId zone) => Submit(QuestEvent.ZoneEntered(zone));
        void OnSystemRestored(ShipSystemId sys) => Submit(QuestEvent.SystemCondition(sys, 1f));
        void OnStoryBeat(StoryBeat beat)
        {
            if (!_beats.Contains(beat)) _beats.Add(beat);
            Submit(QuestEvent.StoryBeatReached(beat));
        }
        void OnInventoryChanged(ItemStack s)
        {
            _heldItems[s.item] = s.total;
            Submit(QuestEvent.InventoryChanged(s.item, s.total));
        }

        void Submit(QuestEvent e)
        {
            var update = _manager.Handle(e);
            foreach (var o in update.ObjectivesCompleted) Log("done: " + o.Objective.Description);
            // When the campaign's current quest completes, the AI hands out the next.
            foreach (var q in update.QuestsCompleted)
            {
                Log("COMPLETE: " + Title(q));
                if (q == _director.Current) OfferNext();
            }
        }

        void Say(string line) { _line = line; Log("SHIP: " + line); }

        void Log(string line)
        {
            _log.Add(line);
            if (_log.Count > 50) _log.RemoveAt(0);
            Debug.Log("[QuestRunner] " + line);
        }

        static string Title(Quest q) => string.IsNullOrEmpty(q.questName) ? q.name : q.questName;

        // --- HUD ---
        void OnGUI()
        {
            GUI.skin.label.richText = true;

            // Quest tracker (top-left)
            // Only what is still to do: finished quests drop off the list.
            GUILayout.BeginArea(new Rect(12, 12, 360, 260));
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<b>OBJECTIVES</b>");
            if (_current == null) GUILayout.Label("   <i>(none)</i>");
            foreach (var progress in _manager.Active)
            {
                if (progress.IsComplete) continue;
                string state = progress.IsComplete ? "<color=#7CFC7C>COMPLETE</color>" : progress.State.ToString();
                GUILayout.Label($"• <b>{Title(progress.Quest)}</b> — {state}");
                for (int i = 0; i < progress.Quest.objectives.Count; i++)
                {
                    string mark = progress.IsObjectiveComplete(i) ? "<color=#7CFC7C>[x]</color>" : "[ ]";
                    var obj = progress.Quest.objectives[i];
                    GUILayout.Label($"     {mark} {(obj != null ? obj.Description : "<null>")}");
                }
            }
            GUILayout.Space(6);
            GUILayout.Label("<b>INVENTORY</b>");
            if (_heldItems.Count == 0) GUILayout.Label("   <i>(empty)</i>");
            else foreach (var kv in _heldItems) if (kv.Value > 0) GUILayout.Label($"   {kv.Key.Label} x{kv.Value}");
            GUILayout.EndVertical();
            GUILayout.EndArea();

            // AI line (bottom-center subtitle)
            if (!string.IsNullOrEmpty(_line))
            {
                float w = 720f, h = 76f;
                var rect = new Rect((Screen.width - w) / 2f, Screen.height - h - 24f, w, h);
                GUI.Box(rect, GUIContent.none);
                var style = new GUIStyle(GUI.skin.label)
                { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
                GUI.Label(rect, "<b>SHIP:</b>  " + _line, style);
            }
        }

#if UNITY_EDITOR
        // Test/wiring hooks so we can drive the host without the player rig.
        public void DebugEnterZone(ZoneId zone) => OnZoneEntered(zone);
        public void DebugRestore(ShipSystemId sys) => OnSystemRestored(sys);
        public string DebugLine => _line;
        public Quest DebugCurrentCampaignQuest => _director != null ? _director.Current : null;
#endif
    }
}
