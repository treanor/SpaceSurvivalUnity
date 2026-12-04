using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ship.Player.EditorTools;
using Ship.Systems;

namespace Ship.Levels.EditorTools
{
    /// Builds the Salvage Run scene: the scavenge -> fabricate -> install loop in zero-g, on the suit's
    /// air clock, inside one section of the ship. Only the cryo bay holds air at the start; restoring
    /// the reactor and then life support brings air (and light) back compartment by compartment.
    /// This builder is the source of truth for the scene AND its quest assets: re-running overwrites both.
    public static class SalvageRunSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/SalvageRun.unity";
        const string Data = "Assets/_Project/Data/";
        const string QuestFolder = "SalvageRun";

        // Pacing (first guesses). With the reactor barely turning over, life support can't quite hold even
        // the cryo bay: its air sinks for about five minutes before turning foul, then one soul is lost
        // every SecondsPerSoulLost. Restoring the reactor gives life support enough for three zones (the
        // forward compartments fill in about twenty seconds); the filter brings it to full and reaches the rest.
        const float ReactorStartCondition = 0.175f;
        const float LifeSupportStartCondition = 0.5f;
        const int Souls = 50;
        const float SecondsPerSoulLost = 6f;
        // Looser breathability limits than the shared asset, so a zone the ship starts feeding becomes
        // breathable in about twenty seconds instead of thirty (and the cryo bay lasts about five minutes).
        const float O2Threshold = 0.25f;
        const float Co2ToxicThreshold = 0.75f;

        [MenuItem("Ship/Build Salvage Run Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Greybox.DarkAmbient();

            var powerCell = Asset<ItemDefinition>("Items/PowerCell.asset");
            var scrap = Asset<ItemDefinition>("Items/Scrap.asset");
            var airFilter = Asset<ItemDefinition>("Items/AirFilter.asset");
            var pickedUp = Asset<ScriptableEventItemDefinition>("Events/Event_ItemPickup.asset");
            var inventoryChanged = Asset<ScriptableEventItemStack>("Events/Event_InventoryChanged.asset");
            var zoneEntered = Asset<ScriptableEventZoneId>("Events/Event_ZoneEntered.asset");
            var systemRestored = Asset<ScriptableEventShipSystemId>("Events/Event_SystemRestored.asset");

            // --- The ship sim and the AI's campaign ---
            var systems = new GameObject("Systems");
            var host = systems.AddComponent<ShipSimulationHost>();
            Set(host,
                ("reactor", Asset<ShipSystemDefinition>("Reactor.asset")),
                ("lifeSupport", Asset<ShipSystemDefinition>("LifeSupport.asset")),
                ("coolingDef", Asset<ShipSystemDefinition>("Cooling.asset")),
                ("reactorStartCondition", ReactorStartCondition),
                ("lifeSupportStartCondition", LifeSupportStartCondition),
                ("coolingStartCondition", 1f),
                ("enableEntropy", false),
                ("reactorDef", Asset<ReactorDefinition>("ReactorModelTuning.asset")),
                ("thermalDef", Asset<ThermalDefinition>("Thermal.asset")),
                ("atmosphereDef", AtmosphereAsset()),
                ("cryoBay", CryoBayAsset()),
                ("spreadingFault", Asset<SpreadingFaultDefinition>("SpreadingFault.asset")),
                ("exposureDef", Asset<PlayerExposureDefinition>("PlayerExposure.asset")),
                ("autoSeedFault", false),
                ("airMinNetGain", 0.01f));
            // Everything but the cryo bay starts decompressed; the ship gives air to zones in this order
            // as life support can afford them.
            SetInts(host, "ventedAtStart", (int)ZoneId.Reactor, (int)ZoneId.Corridor, (int)ZoneId.LifeSupport);
            SetInts(host, "airPriority", (int)ZoneId.CryoBay, (int)ZoneId.Reactor, (int)ZoneId.Corridor, (int)ZoneId.LifeSupport);

            var campaign = new[]
            {
                QuestAsset("Q_Salvage1_Cell", "salvage_cell", "Salvage a Power Cell",
                    "You're awake. I'm what's left of this ship's mind, and I have no hands. Only this bay still holds " +
                    "air, and it's thinning. There's a power cell in the cargo hold, straight down the corridor. " +
                    "Your suit carries half a minute of air. Come back here to breathe.",
                    new SalvageObjective(powerCell, 1, "Take the power cell from the cargo hold")),
                QuestAsset("Q_Salvage2_Reactor", "salvage_reactor", "Restart the Reactor",
                    "Good. The reactor room is off the corridor between here and the hold, port side. " +
                    "Fit the cell before the sleepers' air goes bad.",
                    new RestoreObjective(ShipSystemId.Reactor, 0.9f, "Install the power cell in the reactor")),
                QuestAsset("Q_Salvage3_Filter", "salvage_filter", "Fabricate an Air Filter",
                    "Power is back. I'm pushing air into the forward compartments; give it twenty seconds. Life support " +
                    "needs a filter before I can reach the rest. The workshop is past the hold, starboard side. It " +
                    "wants two pieces of scrap: one down the lift shaft, one in the breached compartment. Mind the hole.",
                    new SalvageObjective(airFilter, 1, "Fabricate an air filter (needs 2 scrap)")),
                QuestAsset("Q_Salvage4_LifeSupport", "salvage_life_support", "Restore Life Support",
                    "That will do. Life support is at the far end of the corridor. Fit the filter.",
                    new RestoreObjective(ShipSystemId.LifeSupport, 0.9f, "Install the filter in life support")),
            };
            AssetDatabase.SaveAssets();

            var runner = systems.AddComponent<QuestRunner>();
            Set(runner,
                ("finishedLine", "Air is returning to every compartment that can still hold it. That is one section of a very large ship. Catch your breath."),
                ("simHost", host),
                ("inventoryChanged", inventoryChanged),
                ("zoneEntered", zoneEntered),
                ("systemRestored", systemRestored));
            SetArray(runner, "campaign", campaign);

            Set(systems.AddComponent<ShipStatusHud>(), ("host", host));

            // --- The level: one section of the ship. A spine corridor runs forward (+z) from the cryo bay
            //     through the cargo hold to life support; the reactor, workshop and a breached compartment
            //     open off it, and a dead lift shaft drops to a lower bay. ---
            _world = new GameObject("Ship").transform;
            _host = host;
            var hull = Greybox.Mat("Dark_Gray_Prototype");
            var door = new Vector2(3f, 3f);

            Section("Cryo bay", new Vector3(0f, 0f, 0f), new Vector3(10f, 6f, 10f), Greybox.Mat("Light_Gray_Prototype"),
                ZoneId.CryoBay, "CRYO", new[] { Vector3.zero }, 8f,
                new Opening(Face.PosZ));

            Section("Spine fore", new Vector3(0f, 0f, 14f), new Vector3(4f, 4f, 16f), hull,
                ZoneId.Reactor, null, new[] { new Vector3(0f, 1.5f, -4f), new Vector3(0f, 1.5f, 4f) }, 4f,
                new Opening(Face.NegZ), new Opening(Face.PosZ), new Opening(Face.NegX));

            var reactor = Section("Reactor room", new Vector3(-8f, 0f, 14f), new Vector3(10f, 6f, 10f), Greybox.Mat("Red_Prototype"),
                ZoneId.Reactor, "REACTOR", new[] { Vector3.zero }, 8f,
                new Opening(Face.PosX));

            var hold = Section("Cargo hold", new Vector3(0f, 0f, 35f), new Vector3(24f, 16f, 24f), hull,
                ZoneId.Corridor, "CARGO HOLD", new[] { new Vector3(-6f, 5f, 0f), new Vector3(6f, 5f, 0f) }, 45f,
                new Opening(Face.NegZ), new Opening(Face.PosZ));

            Section("Spine aft", new Vector3(0f, 0f, 56f), new Vector3(4f, 4f, 16f), hull,
                ZoneId.Corridor, null, new[] { new Vector3(0f, 1.5f, -4f), new Vector3(0f, 1.5f, 4f) }, 4f,
                new Opening(Face.NegZ), new Opening(Face.PosZ), new Opening(Face.PosX), new Opening(Face.NegX), new Opening(Face.NegY));

            var workshop = Section("Workshop", new Vector3(8f, 0f, 56f), new Vector3(10f, 6f, 10f), Greybox.Mat("Blue_Prototype"),
                ZoneId.Corridor, "WORKSHOP", new[] { Vector3.zero }, 8f,
                new Opening(Face.NegX));

            // Breached: its outer wall is mostly gone, it never holds air, and the only light is from outside.
            var breach = Section("Breached compartment", new Vector3(-8f, 0f, 56f), new Vector3(10f, 6f, 10f), Greybox.Mat("Violet_Prototype"),
                null, "BREACH", new Vector3[0], 0f,
                new Opening(Face.PosX), new Opening(Face.NegX, 9f, 5f));
            Greybox.Lamp(breach, new Vector3(-16f, 6f, 3f), 40f, 220f, new Color(1f, 0.97f, 0.9f)).name = "Sunlight";

            Section("Lift shaft", new Vector3(0f, -13f, 56f), new Vector3(4f, 20f, 4f), hull,
                ZoneId.LifeSupport, null, new[] { new Vector3(1.5f, 5f, 0f), new Vector3(1.5f, -5f, 0f) }, 4f,
                new Opening(Face.PosY), new Opening(Face.NegY));

            var lowerBay = Section("Lower bay", new Vector3(0f, -27f, 56f), new Vector3(12f, 6f, 12f), hull,
                ZoneId.LifeSupport, "LOWER BAY", new[] { Vector3.zero }, 10f,
                new Opening(Face.PosY));

            var lifeSupport = Section("Life support", new Vector3(0f, 0f, 70f), new Vector3(10f, 6f, 10f), Greybox.Mat("Green_Prototype"),
                ZoneId.LifeSupport, "LIFE SUPPORT", new[] { Vector3.zero }, 8f,
                new Opening(Face.NegZ));

            // Things to catch and hide behind in the hold, and wreckage outside the breach.
            var orange = Greybox.Mat("Orange_Prototype");
            var crate = Greybox.Mat("Gray_Prototype");
            Greybox.Box("Crate A", hold, new Vector3(4f, -6.5f, -1f), new Vector3(3f, 3f, 3f), crate);
            Greybox.Box("Crate B", hold, new Vector3(7.2f, -6.5f, -1.5f), new Vector3(3f, 3f, 3f), crate, new Vector3(0f, 20f, 0f));
            Greybox.Box("Crate C", hold, new Vector3(5.5f, -3.5f, -1.5f), new Vector3(3f, 3f, 3f), crate, new Vector3(0f, -12f, 0f));
            Greybox.Box("Crate D", hold, new Vector3(-7f, -6.5f, 5f), new Vector3(3f, 3f, 3f), crate, new Vector3(0f, 35f, 0f));
            Greybox.Box("Crate E", hold, new Vector3(-6f, 1f, -3f), new Vector3(3f, 3f, 3f), crate, new Vector3(25f, 10f, 15f)); // adrift
            Greybox.Box("Gantry low", hold, new Vector3(0f, -2.5f, 6f), new Vector3(24f, 0.4f, 0.4f), orange);
            Greybox.Box("Gantry high", hold, new Vector3(0f, 4f, -5f), new Vector3(24f, 0.4f, 0.4f), orange);
            Greybox.Box("Gantry post", hold, new Vector3(-3f, 0f, 6f), new Vector3(0.4f, 16f, 0.4f), orange);
            Greybox.Box("Wreckage 1", breach, new Vector3(-9f, 1f, -2f), new Vector3(0.5f, 0.5f, 7f), orange, new Vector3(10f, 30f, 0f));
            Greybox.Box("Wreckage 2", breach, new Vector3(-12f, -2f, 3f), new Vector3(5f, 0.4f, 3f), hull, new Vector3(20f, 40f, 15f));
            Greybox.Box("Lower crate", lowerBay, new Vector3(4f, -1.5f, 3f), new Vector3(3f, 3f, 3f), crate, new Vector3(0f, 15f, 0f));

            var yellow = Greybox.Mat("Yellow_Prototype");
            Pickup("Power cell", hold, new Vector3(4f, -4.3f, -1f), powerCell, pickedUp, yellow);
            Pickup("Scrap 1", lowerBay, new Vector3(4f, 0.7f, 3f), scrap, pickedUp, yellow);
            Pickup("Scrap 2", breach, new Vector3(-3.5f, 0.5f, 1f), scrap, pickedUp, yellow);

            var console = Greybox.Mat("White_Prototype");
            var reactorConsole = Greybox.Box("Reactor console", reactor, new Vector3(-4.4f, 0f, 0f), new Vector3(0.6f, 1.4f, 1.4f), console);
            Set(reactorConsole.AddComponent<InstallPoint>(),
                ("requiredItem", powerCell), ("system", (int)ShipSystemId.Reactor), ("host", host), ("installed", systemRestored));

            var fabricator = Greybox.Box("Fabricator", workshop, new Vector3(4.4f, 0f, 0f), new Vector3(0.6f, 1.4f, 1.4f), console);
            Set(fabricator.AddComponent<FabricatorPoint>(),
                ("recipe", Asset<FabricationRecipe>("Recipes/Recipe_AirFilter.asset")), ("host", host),
                ("powerDemand", 0f), ("powerThreshold", 0.75f));

            var lifeSupportConsole = Greybox.Box("Life support console", lifeSupport, new Vector3(0f, 0f, 4.4f), new Vector3(1.4f, 1.4f, 0.6f), console);
            Set(lifeSupportConsole.AddComponent<InstallPoint>(),
                ("requiredItem", airFilter), ("system", (int)ShipSystemId.LifeSupport), ("host", host), ("installed", systemRestored));

            // --- The player: the zero-g rig plus hands (inventory + interaction) ---
            var player = Greybox.Player(Vector3.zero, out var camera);
            Set(player.AddComponent<PlayerInventory>(), ("itemPickedUp", pickedUp), ("inventoryChanged", inventoryChanged));
            var interactor = player.AddComponent<PlayerInteractor>();
            Set(interactor, ("playerCamera", camera), ("reach", 3f), ("interactAction", Greybox.Action("Interact")), ("host", host));
            Set(player.AddComponent<InteractionPromptHud>(), ("interactor", interactor));

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SalvageRunSceneBuilder] Built " + ScenePath);
        }

        static Transform _world;
        static ShipSimulationHost _host;

        /// One compartment of the ship: walls with doorways, lamps, a label, and (if it belongs to an
        /// atmosphere zone) air that follows the ship sim. A null zone means it never holds air.
        static Transform Section(string name, Vector3 centre, Vector3 interior, Material mat, ZoneId? zone,
            string label, Vector3[] lampPositions, float lampIntensity, params Opening[] openings)
        {
            var room = Greybox.Compartment(name, _world, centre, interior, mat, openings);
            float range = Mathf.Max(interior.x, interior.y, interior.z) * 0.8f + 4f;
            var lamps = new List<Object>();
            foreach (var p in lampPositions)
                lamps.Add(Greybox.Lamp(room, p, range, lampIntensity, new Color(1f, 0.93f, 0.8f)));

            if (zone.HasValue)
            {
                var air = Greybox.Air(room, interior);
                var link = air.AddComponent<ZoneAtmosphere>();
                Set(link, ("host", _host), ("zone", (int)zone.Value));
                SetArray(link, "lamps", lamps);
            }
            if (label != null)
                Greybox.Label(label, room, new Vector3(0f, interior.y / 2f - 0.8f, 0f), 0.12f, zone.HasValue ? Color.white : new Color(1f, 0.35f, 0.3f));
            return room;
        }

        static void Pickup(string name, Transform parent, Vector3 position, ItemDefinition item,
            ScriptableEventItemDefinition channel, Material mat)
        {
            var go = Greybox.Box(name, parent, position, Vector3.one * 0.45f, mat, new Vector3(20f, 35f, 10f));
            go.isStatic = false; // it is destroyed when taken
            Set(go.AddComponent<PickupPoint>(), ("item", item), ("pickedUp", channel));
        }

        /// This level's own atmosphere tuning: the shared asset's rates with this level's thresholds.
        static AtmosphereDefinition AtmosphereAsset()
        {
            const string path = Data + "Atmosphere_SalvageRun.asset";
            var atmosphere = AssetDatabase.LoadAssetAtPath<AtmosphereDefinition>(path);
            if (atmosphere == null)
            {
                atmosphere = ScriptableObject.CreateInstance<AtmosphereDefinition>();
                AssetDatabase.CreateAsset(atmosphere, path);
            }
            EditorUtility.CopySerialized(Asset<AtmosphereDefinition>("Atmosphere.asset"), atmosphere);
            atmosphere.o2Threshold = O2Threshold;
            atmosphere.co2ToxicThreshold = Co2ToxicThreshold;
            EditorUtility.SetDirty(atmosphere);
            return atmosphere;
        }

        /// This level's own cryo bay tuning, so its pacing doesn't change the shared test-speed asset.
        static CryoBayDefinition CryoBayAsset()
        {
            const string path = Data + "CryoBay_SalvageRun.asset";
            var bay = AssetDatabase.LoadAssetAtPath<CryoBayDefinition>(path);
            if (bay == null)
            {
                bay = ScriptableObject.CreateInstance<CryoBayDefinition>();
                AssetDatabase.CreateAsset(bay, path);
            }
            bay.soulsTotal = Souls;
            bay.secondsPerSoulLost = SecondsPerSoulLost;
            EditorUtility.SetDirty(bay);
            return bay;
        }

        static Quest QuestAsset(string file, string id, string title, string offerLine, QuestObjective objective)
        {
            string folder = Data + "Quests/" + QuestFolder;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Data + "Quests", QuestFolder);
            string path = folder + "/" + file + ".asset";
            var quest = AssetDatabase.LoadAssetAtPath<Quest>(path);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<Quest>();
                AssetDatabase.CreateAsset(quest, path);
            }
            quest.questID = id;
            quest.questName = title;
            quest.questDescription = title;
            quest.offerLine = offerLine;
            quest.objectives = new List<QuestObjective> { objective };
            EditorUtility.SetDirty(quest);
            return quest;
        }

        static T Asset<T>(string pathUnderData) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Data + pathUnderData);
            if (asset == null) Debug.LogError($"[SalvageRunSceneBuilder] Missing {typeof(T).Name} at {Data + pathUnderData}.");
            return asset;
        }

        /// Assign serialized fields by name. A wrong name is a builder bug, so it fails loudly.
        static void Set(Object target, params (string name, object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var p = so.FindProperty(name);
                if (p == null) throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{name}'.");
                switch (value)
                {
                    case float f: p.floatValue = f; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case string s: p.stringValue = s; break;
                    case Object o: p.objectReferenceValue = o; break;
                    case null: throw new System.ArgumentException($"Null value for {target.GetType().Name}.{name} (missing asset?).");
                    default: throw new System.ArgumentException($"Unsupported value type {value.GetType().Name} for '{name}'.");
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetInts(Object target, string name, params int[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(name);
            if (p == null) throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{name}'.");
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).intValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object target, string name, IReadOnlyList<Object> items)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(name);
            if (p == null) throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{name}'.");
            p.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
