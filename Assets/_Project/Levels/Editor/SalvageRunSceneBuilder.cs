using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ship.Player.EditorTools;
using Ship.Systems;

namespace Ship.Levels.EditorTools
{
    /// Builds the Salvage Run scene: the scavenge -> fabricate -> install loop in zero-g, on the suit's
    /// air clock. Four rooms with air around an airless void with a wreck in the middle. You float out
    /// for a power cell, restart the reactor, find scrap, fabricate a filter and fit it to life support.
    /// This builder is the source of truth for the scene AND its quest assets: re-running overwrites both.
    public static class SalvageRunSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/SalvageRun.unity";
        const string Data = "Assets/_Project/Data/";
        const string QuestFolder = "SalvageRun";

        static readonly Vector3 RoomSize = new Vector3(8f, 6f, 8f);

        // Pacing (first guesses). With the reactor at half power, life support at this condition lets the
        // sleepers' air sink slowly: about four minutes before it turns foul, then one soul every
        // SecondsPerSoulLost. Restoring the reactor turns the air around; the filter finishes the job.
        const float LifeSupportStartCondition = 0.7f;
        const int Souls = 50;
        const float SecondsPerSoulLost = 6f;

        [MenuItem("Ship/Build Salvage Run Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Greybox.SpaceLighting();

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
                ("reactorStartCondition", 0.5f),
                ("lifeSupportStartCondition", LifeSupportStartCondition),
                ("coolingStartCondition", 1f),
                ("enableEntropy", false),
                ("reactorDef", Asset<ReactorDefinition>("ReactorModelTuning.asset")),
                ("thermalDef", Asset<ThermalDefinition>("Thermal.asset")),
                ("atmosphereDef", Asset<AtmosphereDefinition>("Atmosphere.asset")),
                ("cryoBay", CryoBayAsset()),
                ("spreadingFault", Asset<SpreadingFaultDefinition>("SpreadingFault.asset")),
                ("exposureDef", Asset<PlayerExposureDefinition>("PlayerExposure.asset")),
                ("autoSeedFault", false));

            var campaign = new[]
            {
                QuestAsset("Q_Salvage1_Cell", "salvage_cell", "Salvage a Power Cell",
                    "You're awake. I'm what's left of this ship's mind, and I have no hands. The reactor is dead. " +
                    "There's a power cell in the wreckage straight out from your door. Go and get it.",
                    new SalvageObjective(powerCell, 1, "Take the power cell from the wreckage")),
                QuestAsset("Q_Salvage2_Reactor", "salvage_reactor", "Restart the Reactor",
                    "Good. The reactor is the red room, on your left as you left the cryo bay. " +
                    "Fit the cell before the sleepers' air goes bad.",
                    new RestoreObjective(ShipSystemId.Reactor, 0.9f, "Install the power cell in the reactor")),
                QuestAsset("Q_Salvage3_Filter", "salvage_filter", "Fabricate an Air Filter",
                    "Power is back, and the workshop with it: the blue room, straight across. Life support needs " +
                    "a filter. There are two pieces of scrap out there. Bring them to the fabricator.",
                    new SalvageObjective(airFilter, 1, "Fabricate an air filter (needs 2 scrap)")),
                QuestAsset("Q_Salvage4_LifeSupport", "salvage_life_support", "Restore Life Support",
                    "That will do. Life support is the green room at the far end. Fit the filter.",
                    new RestoreObjective(ShipSystemId.LifeSupport, 0.9f, "Install the filter in life support")),
            };
            AssetDatabase.SaveAssets();

            var runner = systems.AddComponent<QuestRunner>();
            Set(runner,
                ("finishedLine", "The air is holding. That is four rooms of a very large ship. Catch your breath."),
                ("simHost", host),
                ("inventoryChanged", inventoryChanged),
                ("zoneEntered", zoneEntered),
                ("systemRestored", systemRestored));
            SetArray(runner, "campaign", campaign);

            Set(systems.AddComponent<ShipStatusHud>(), ("host", host));

            // --- The level: four rooms with air round a void, a wreck in the middle ---
            var world = new GameObject("World").transform;
            var cryo = Greybox.Room("Cryo bay (start)", world, new Vector3(0f, 0f, 0f), RoomSize, 0f, Greybox.Mat("Light_Gray_Prototype"));
            var reactor = Greybox.Room("Reactor", world, new Vector3(-36f, 0f, 40f), RoomSize, 90f, Greybox.Mat("Red_Prototype"));
            var workshop = Greybox.Room("Workshop", world, new Vector3(36f, 0f, 40f), RoomSize, -90f, Greybox.Mat("Blue_Prototype"));
            var lifeSupport = Greybox.Room("Life support", world, new Vector3(0f, 0f, 80f), RoomSize, 180f, Greybox.Mat("Green_Prototype"));
            DoorLabel(cryo, "CRYO");
            DoorLabel(reactor, "REACTOR");
            DoorLabel(workshop, "WORKSHOP");
            DoorLabel(lifeSupport, "LIFE SUPPORT");

            var dark = Greybox.Mat("Dark_Gray_Prototype");
            var orange = Greybox.Mat("Orange_Prototype");
            var debris = new GameObject("Void").transform;
            debris.SetParent(world);
            Greybox.Box("Wreck slab", debris, new Vector3(0f, -1f, 41f), new Vector3(10f, 1f, 6f), dark, new Vector3(12f, 25f, 8f));
            Greybox.Box("Wreck spar", debris, new Vector3(1f, 0.5f, 41f), new Vector3(0.5f, 9f, 0.5f), orange, new Vector3(0f, 0f, 20f));
            Greybox.Box("Wreck beam", debris, new Vector3(-1f, 1.5f, 43f), new Vector3(12f, 0.5f, 0.5f), orange, new Vector3(0f, 35f, 0f));
            Greybox.Box("Girder NW", debris, new Vector3(-18f, 4f, 62f), new Vector3(0.5f, 0.5f, 8f), orange, new Vector3(0f, 40f, 0f));
            Greybox.Box("Girder SE", debris, new Vector3(20f, -4f, 18f), new Vector3(8f, 0.5f, 0.5f), orange, new Vector3(0f, 30f, 0f));
            Greybox.Box("Girder NE", debris, new Vector3(19f, 3f, 62f), new Vector3(0.5f, 8f, 0.5f), orange);
            Greybox.Box("Girder SW", debris, new Vector3(-19f, -3f, 19f), new Vector3(0.5f, 0.5f, 8f), orange, new Vector3(0f, -35f, 0f));
            Greybox.Box("Hull", debris, new Vector3(0f, -16f, 40f), new Vector3(120f, 1f, 130f), Greybox.Mat("Ground/Gray_Ground_Prototype"));

            var yellow = Greybox.Mat("Yellow_Prototype");
            Pickup("Power cell", debris, new Vector3(0.6f, 0.9f, 37.2f), powerCell, pickedUp, yellow);
            Pickup("Scrap 1", debris, new Vector3(-18f, 4.9f, 62f), scrap, pickedUp, yellow);
            Pickup("Scrap 2", debris, new Vector3(20f, -3.1f, 18f), scrap, pickedUp, yellow);

            var console = Greybox.Mat("White_Prototype");
            var consoleAt = new Vector3(0f, 0f, -RoomSize.z / 2f + 0.6f); // against the back wall, facing the door
            var consoleSize = new Vector3(1.4f, 1.4f, 0.6f);

            var reactorConsole = Greybox.Box("Reactor console", reactor, consoleAt, consoleSize, console);
            Set(reactorConsole.AddComponent<InstallPoint>(),
                ("requiredItem", powerCell), ("system", (int)ShipSystemId.Reactor), ("host", host), ("installed", systemRestored));

            var fabricator = Greybox.Box("Fabricator", workshop, consoleAt, consoleSize, console);
            Set(fabricator.AddComponent<FabricatorPoint>(),
                ("recipe", Asset<FabricationRecipe>("Recipes/Recipe_AirFilter.asset")), ("host", host),
                ("powerDemand", 0f), ("powerThreshold", 0.75f));

            var lifeSupportConsole = Greybox.Box("Life support console", lifeSupport, consoleAt, consoleSize, console);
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

        /// A room's name floating above its roof.
        static void DoorLabel(Transform room, string text)
            => Greybox.Label(text, room, new Vector3(0f, RoomSize.y / 2f + 2f, 0f), 0.3f, Color.white);

        static void Pickup(string name, Transform parent, Vector3 position, ItemDefinition item,
            ScriptableEventItemDefinition channel, Material mat)
        {
            var go = Greybox.Box(name, parent, position, Vector3.one * 0.45f, mat, new Vector3(20f, 35f, 10f));
            go.isStatic = false; // it is destroyed when taken
            Set(go.AddComponent<PickupPoint>(), ("item", item), ("pickedUp", channel));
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
