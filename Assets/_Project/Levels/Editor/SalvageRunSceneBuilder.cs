using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ship.Player;
using Ship.Player.EditorTools;
using Ship.Systems;

namespace Ship.Levels.EditorTools
{
    /// Builds the playable level: the whole ship in greybox, hull and interior, with one working section
    /// (midships) that carries the scavenge -> fabricate -> install loop on the suit's air clock. There,
    /// only the revival bay holds air at the start; restoring the auxiliary reactor and then life support
    /// brings air (and light) back compartment by compartment. Everything else is airless layout to
    /// explore and iterate on (F1 in play: survey mode).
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
        public static string BuildStamp = "";
        const float Deck = -3f; // height of the main deck's floor, the same the whole length of the ship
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
            var storyBeat = Ensure<ScriptableEventStoryBeat>("Events/Event_StoryBeat.asset");
            StoryBeat beatBridge = Ensure<StoryBeat>("Story/Beat_ReachedBridge.asset"), beatCommandCryo = Ensure<StoryBeat>("Story/Beat_FoundCommandCryo.asset"),
                beatHelm = Ensure<StoryBeat>("Story/Beat_TookTheHelm.asset"), beatSchematic = Ensure<StoryBeat>("Story/Beat_ReadTheSchematic.asset");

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

            // The opening: an automated revival notice sends you the length of the ship to the bridge. The
            // ship's mind only wakes when you take the helm, and the ship's clock only starts once you have
            // read the schematic as captain (see StartSimulationOnBeat below).
            var campaign = new[]
            {
                QuestAsset("Q_Open1_Bridge", "open_bridge", "Report to the Bridge",
                    "EMERGENCY REVIVAL COMPLETE. Engineer: report to the bridge and wake the command crew. Follow the keel " +
                    "forward to the bow, then take the lift up. Your suit holds half a minute of air. Lit compartments still hold pressure.",
                    new StoryBeatObjective(beatBridge, "Reach the bridge: forward along the keel, then up the lift")),
                QuestAsset("Q_Open2_CommandCrew", "open_command_crew", "Wake the Command Crew",
                    "BRIDGE. Command crew cryo is through the port door. Begin command crew revival.",
                    new StoryBeatObjective(beatCommandCryo, "Go to the command cryo, port of the bridge")),
                QuestAsset("Q_Open3_Helm", "open_helm", "Take the Helm",
                    "COMMAND CRYO: NO LIFE SIGNS. Four pods, four lost. Revival is not possible. Go to the helm and request command authority.",
                    new StoryBeatObjective(beatHelm, "Use the helm on the bridge")),
                QuestAsset("Q_Open4_Captain", "open_captain", "Captain",
                    "There you are. I am what is left of this ship's mind. The command crew are dead, and the charter gives command to the " +
                    "senior crew member awake. That is you. Congratulations, Captain. Go down to operations and look at the schematic table.",
                    new StoryBeatObjective(beatSchematic, "Read the schematic table in operations, below the bridge")),
                QuestAsset("Q_Salvage1_Cell", "salvage_cell", "Salvage a Power Cell",
                    "This is your ship. Most of her is dark, and the sleepers are running out of air. Start midships, where you woke: that bay " +
                    "holds the last good air there. A power cell is in the midships hold, forward of it along the keel, first door to starboard.",
                    new SalvageObjective(powerCell, 1, "Take the power cell from the midships hold")),
                QuestAsset("Q_Salvage2_Reactor", "salvage_reactor", "Restart the Reactor",
                    "Good. The auxiliary reactor is back aft, across the keel from the bay you woke in, port side. " +
                    "Fit the cell before the sleepers' air goes bad.",
                    new RestoreObjective(ShipSystemId.Reactor, 0.9f, "Install the power cell in the reactor")),
                QuestAsset("Q_Salvage3_Filter", "salvage_filter", "Fabricate an Air Filter",
                    "Power is back. I'm pushing air into the forward compartments; give it twenty seconds. Life support " +
                    "needs a filter before I can reach the rest. The workshop is down the cross passage just aft of the hold, " +
                    "starboard side. It wants two pieces of scrap: one down the lift shaft across the keel from the hold, " +
                    "one in the breached compartment at the end of that passage. Mind the hole.",
                    new SalvageObjective(airFilter, 1, "Fabricate an air filter (needs 2 scrap)")),
                QuestAsset("Q_Salvage4_LifeSupport", "salvage_life_support", "Restore Life Support",
                    "That will do. Backup life support is across the keel from the hold, port side. Fit the filter.",
                    new RestoreObjective(ShipSystemId.LifeSupport, 0.9f, "Install the filter in life support")),
            };
            AssetDatabase.SaveAssets();

            var runner = systems.AddComponent<QuestRunner>();
            Set(runner,
                ("finishedLine", "Air is returning to every compartment that can still hold it. That is one section of a very large ship. Catch your breath."),
                ("simHost", host),
                ("inventoryChanged", inventoryChanged),
                ("zoneEntered", zoneEntered),
                ("systemRestored", systemRestored),
                ("storyBeat", storyBeat));
            SetArray(runner, "campaign", campaign);

            // The sim is built but held still until the captain has read the schematic.
            host.enabled = false;
            Set(systems.AddComponent<StartSimulationOnBeat>(), ("host", host), ("beat", beatSchematic), ("channel", storyBeat));

            Set(systems.AddComponent<ShipStatusHud>(), ("host", host));

            // --- The ship, bow toward +z, port toward -x, deck "down" toward -y. The interior is fitted to the
            //     hull (ShipHull): one main deck at y = Deck, built to be walked under gravity, with a keel
            //     corridor as the spine and nothing in its way. Every compartment opens off the keel or off a
            //     cross passage that runs from the keel to the hull; compartments fill each section out to
            //     the hull's inner face. The midbody is twelve bays, one per hull frame. Under the deck a
            //     service trunk follows the keel, with crawlways out to wing crawlways along each flank.
            //     Only midships (bays 5 and 6) is wired to the sim; the rest is airless greybox. ---
            _host = host;
            _rooms.Clear();
            _hullOpenings.Clear();
            _airlocks = 0;
            _world = new GameObject("Ship").transform;
            Greybox.Mark(_world, GreyboxKind.Compartment, "the whole ship");
            Material hull = Greybox.Mat("Dark_Gray_Prototype"), pale = Greybox.Mat("Light_Gray_Prototype"),
                red = Greybox.Mat("Red_Prototype"), blue = Greybox.Mat("Blue_Prototype"), violet = Greybox.Mat("Violet_Prototype"),
                green = Greybox.Mat("Green_Prototype"), orange = Greybox.Mat("Orange_Prototype"), grey = Greybox.Mat("Gray_Prototype"),
                yellow = Greybox.Mat("Yellow_Prototype"), white = Greybox.Mat("White_Prototype");
            _passageMat = hull; _airlockMat = orange;
            const float D = Deck, P = -1f, S = 1f;

            // 1 DRIVE (the engine block)
            Section("1 Drive");
            var driveHall = Span("Drive hall", -36, 36, D, 29, -391, -335, hull, "DRIVE HALL");
            var pumps = Side("Propellant pumps", P, 37, 50, D, 5, -391, -335, orange, "PROPELLANT PUMPS");
            var injectors = Side("Injector bay", S, 37, 50, D, 5, -391, -363, orange, "INJECTOR BAY");
            var driveControl = Side("Drive control", S, 37, 50, D, 3, -362, -335, white, "DRIVE CONTROL");
            var keelD = Span("Keel D", -3, 3, D, 3, -334, -312, hull, "KEEL · DRIVE");
            var fuelFeed = Side("Fuel feed", P, 4, 50, D, 5, -334, -323, orange, "FUEL FEED");
            var driveStores = Side("Drive stores", S, 4, 50, D, 3, -334, -323, grey, "DRIVE STORES");
            Connect(driveHall, pumps, 4f, 4f); Connect(driveHall, injectors); Connect(driveHall, driveControl);
            Connect(driveHall, keelD, 5f, 5f); Connect(keelD, fuelFeed); Connect(keelD, driveStores);

            // 2 ENGINEERING (the waist, where the radiators are)
            Section("2 Engineering");
            var keelE2 = Span("Keel E2", -3, 3, D, 3, -311, -267, hull, "KEEL · REACTOR");
            var keelE1 = Span("Keel E1", -3, 3, D, 3, -266, -208, hull, "KEEL · ENGINEERING");
            var trunkE = Span("Service trunk E", -2, 2, TrunkLow, TrunkHigh, -322, -208, hull, "SERVICE TRUNK");
            var mainReactor = Side("Main reactor", P, 4, 34, D, 20, -309, -277, red, "MAIN REACTOR · COLD");
            var reactorControl = Side("Reactor control", S, 4, 18, D, 3, -309, -294, white, "REACTOR CONTROL");
            var engWorkshop = Side("Engineering workshop", S, 4, 18, D, 3, -293, -277, blue, "ENGINEERING WORKSHOP");
            var coolant = Side("Coolant plant", S, 19, 34, D, 9, -309, -277, blue, "COOLANT PLANT");
            var passES = Passage("Passage E starboard", keelE2, S, -276, 34, true, "RADIATOR ACCESS");
            Passage("Passage E port", keelE2, P, -276, 34, true, "RADIATOR ACCESS");
            var gravityPlant = Side("Gravity plant", P, 4, 34, D, 13, -271, -245, violet, "GRAVITY PLANT · OFFLINE");
            var switchroom = Side("Main switchroom", P, 4, 34, D, 3, -244, -223, yellow, "MAIN SWITCHROOM");
            var radiatorPumps = Side("Radiator pumps", S, 4, 34, D, 9, -271, -248, blue, "RADIATOR PUMPS");
            var engStores = Side("Engineering stores", S, 4, 34, D, 3, -247, -223, grey, "ENGINEERING STORES");
            Connect(keelD, keelE2, 5f, 5f); Connect(keelE2, keelE1, 5f, 5f);
            Connect(keelE2, mainReactor, 4f, 4f); Connect(keelE2, reactorControl); Connect(keelE2, engWorkshop); Connect(passES, coolant);
            Connect(keelE1, gravityPlant, 4f, 4f); Connect(keelE1, switchroom); Connect(keelE1, radiatorPumps); Connect(keelE1, engStores);
            Connect(keelE2, trunkE, 1.5f, 1.5f); Connect(keelE1, trunkE, 1.5f, 1.5f);

            // The midbody's spine: twelve keel bays, the service trunk under them, and a wing crawlway
            // along each flank.
            Section("3 Midbody keel and crawlways");
            _trunk = Span("Service trunk M", -2, 2, TrunkLow, TrunkHigh, BayAft(0), BayFore(11), hull, "SERVICE TRUNK");
            _wingPort = Side("Wing crawlway port", P, 59.5f, 62, TrunkLow, TrunkHigh, BayAft(0), BayFore(11), hull, "WING CRAWLWAY");
            _wingStarboard = Side("Wing crawlway starboard", S, 59.5f, 62, TrunkLow, TrunkHigh, BayAft(0), BayFore(11), hull, "WING CRAWLWAY");
            Connect(trunkE, _trunk, 2f, 2f);
            string[] keelNames = { "CRYO D", "HOLDS", "HOLDS", "CRYO C", "COLONY STORES", "MIDSHIPS", "MIDSHIPS", "CRYO A", "HYDROPONICS", "HYDROPONICS", "LIFE SUPPORT", "WATER" };
            var keel = new RoomSpec[12];
            for (int k = 0; k < 12; k++)
            {
                keel[k] = Span("Keel M" + k, -3, 3, D, 3, BayAft(k), BayFore(k), hull, "KEEL · " + keelNames[k],
                    k == 5 ? ZoneId.Reactor : k == 6 ? ZoneId.Corridor : (ZoneId?)null);
                Connect(k == 0 ? keelE1 : keel[k - 1], keel[k], 5f, 5f);
                if (k % 2 == 0 || k == 5) Connect(keel[k], _trunk, 1.5f, 1.5f); // access hatch in the deck
            }
            var banks = new List<RoomSpec>();
            var wards = new List<RoomSpec>();

            // 4 AFT MIDBODY: one cryo bank, the colony's holds, another bank, the colony's stores. The four
            //   banks are spread along the ship on alternate sides so no one hit takes all the sleepers.
            //   People thaw in place and recover in the ward next door: 4 wards x 20 beds.
            Section("4 Aft midbody");
            CryoSite("D", keel[0], P, banks, wards, pale, white);
            var pass0 = MidPassage("Passage 0 starboard", keel[0], S, 0, true, "AIRLOCK ACCESS");
            var cargoControl = Side("Cargo control", S, 9, 20, D, 3, BayAft(0) + 5f, BayFore(0), blue, "CARGO CONTROL");
            var liftAft = LiftCore("Lift shaft A", S, 0);
            var liftAftMachinery = Side("Lift machinery A", S, 4, 8, D, 1, BayAft(0) + 10f, BayFore(0), grey, "LIFT MACHINERY");
            Connect(keel[0], liftAft); Connect(keel[0], liftAftMachinery, 2f, 3f);
            var fabrication = Side("Colony fabrication", S, 21, 62, D, 9, BayAft(0) + 5f, BayFore(0), blue, "COLONY FABRICATION");
            Connect(pass0, cargoControl); Connect(pass0, fabrication, 4f, 4f);
            var hold1 = Side("Cargo hold 1", P, 4, 62, D, 21, BayAft(1), BayFore(2), hull, "CARGO HOLD 1 · COLONY STORES");
            var hold2 = Side("Cargo hold 2", S, 4, 62, D, 21, BayAft(1), BayFore(2), hull, "CARGO HOLD 2 · COLONY STORES");
            Connect(keel[1], hold1, 5f, 5f); Connect(keel[2], hold1, 5f, 5f); Connect(keel[1], hold2, 5f, 5f); Connect(keel[2], hold2, 5f, 5f);
            HullDoor(hold1, -170f, -141f, -1f, 15f); // the outer cargo door, open to space
            var vehicleBay = Side("Vehicle bay", P, 4, 62, D, 13, BayAft(3), BayFore(3), grey, "COLONY VEHICLES");
            Connect(keel[3], vehicleBay, 5f, 5f);
            CryoSite("C", keel[3], S, banks, wards, pale, white);
            var pass4 = MidPassage("Passage 4 port", keel[4], P, 4, true, "AIRLOCK ACCESS");
            var seedVault = Side("Seed vault", P, 4, 30, D, 3, BayAft(4) + 5f, BayFore(4), green, "SEED VAULT");
            var colonyStores = Side("Colony stores", P, 31, 62, D, 9, BayAft(4) + 5f, BayFore(4), grey, "COLONY STORES");
            var cryoPlant = Side("Cryo coolant plant", S, 4, 62, D, 9, BayAft(4), BayFore(4), blue, "CRYO COOLANT PLANT");
            Connect(keel[4], seedVault); Connect(pass4, colonyStores, 4f, 4f); Connect(keel[4], cryoPlant, 4f, 4f);

            // 5 MIDSHIPS: where you wake, and the one section that works. Its reactor and life support are
            //   the local backups; the main plants are aft and forward. The revival bay here is the small
            //   emergency one, for waking a few crew mid-voyage; it is why you woke here and not in a ward.
            Section("5 Midships");
            float a5 = BayAft(5), f5 = BayFore(5), a6 = BayAft(6), f6 = BayFore(6);
            var pass5S = MidPassage("Passage 5 starboard", keel[5], S, 5, true, "AIRLOCK ACCESS");
            var pass5P = MidPassage("Passage 5 port", keel[5], P, 5, false, null);
            var revival = Side("Revival bay", S, 4, 18, D, 3, f5 - 15f, f5, pale, "EMERGENCY REVIVAL", ZoneId.CryoBay);
            var revivalMed = Side("Revival med bay", S, 19, 33, D, 3, f5 - 15f, f5, white, "EMERGENCY MED BAY", ZoneId.CryoBay);
            var cryoMonitor = Side("Cryo monitoring", S, 4, 33, D, 3, a5 + 5f, f5 - 16f, pale, "CRYO MONITORING");
            var evaPrep = Side("EVA prep", S, 34, 62, D, 3, a5 + 5f, f5, orange, "EVA PREP + SUIT STORES");
            var auxReactor = Side("Aux reactor", P, 4, 18, D, 3, f5 - 15f, f5, red, "AUX REACTOR", ZoneId.Reactor);
            var midSwitchroom = Side("Midships switchroom", P, 4, 18, D, 3, a5 + 5f, f5 - 16f, yellow, "MIDSHIPS SWITCHROOM");
            var batteryHall = Side("Battery hall", P, 19, 62, D, 9, a5 + 5f, f5, yellow, "BATTERY HALL");
            Connect(keel[5], revival); Connect(revival, revivalMed); Connect(keel[5], cryoMonitor); Connect(pass5S, evaPrep, 4f, 3f);
            Connect(keel[5], auxReactor); Connect(keel[5], midSwitchroom); Connect(pass5P, batteryHall, 4f, 4f);

            var pass6S = MidPassage("Passage 6 starboard", keel[6], S, 6, false, null, ZoneId.Corridor);
            var pass6P = MidPassage("Passage 6 port", keel[6], P, 6, true, "AIRLOCK ACCESS");
            var hold = Side("Midships hold", S, 4, 30, D, 13, a6 + 5f, f6, hull, "MIDSHIPS HOLD", ZoneId.Corridor);
            var workshop = Side("Workshop", S, 31, 45, D, 3, a6 + 5f, a6 + 19f, blue, "WORKSHOP", ZoneId.Corridor);
            var breach = Side("Breached compartment", S, 46, 62, D, 3, a6 + 5f, a6 + 19f, violet, "BREACH").Breach();
            var partsStore = Side("Parts store", S, 31, 62, D, 3, a6 + 20f, f6, grey, "PARTS STORE", ZoneId.Corridor);
            var lifeSupport = Side("Backup life support", P, 4, 18, D, 3, a6 + 5f, a6 + 19f, green, "BACKUP LIFE SUPPORT", ZoneId.LifeSupport);
            var filterStore = Side("Filter store", P, 9, 18, D, 3, a6 + 20f, f6, grey, "FILTER STORE", ZoneId.LifeSupport);
            var shaftM = Span("Lift shaft M", -8, -4, LowerFloor, UpperFloor + 4f, a6 + 20f, a6 + 24f, hull, "LIFT", ZoneId.LifeSupport);
            var liftMachinery = Side("Lift machinery", P, 4, 8, D, 1, a6 + 25f, f6, grey, "LIFT MACHINERY");
            var atmosphereTanks = Side("Atmosphere tanks", P, 19, 62, D, 9, a6 + 5f, f6, green, "ATMOSPHERE TANKS");
            Connect(keel[6], hold); Connect(pass6S, workshop); Connect(pass6S, breach); Connect(workshop, partsStore);
            Connect(keel[6], lifeSupport); Connect(lifeSupport, filterStore); Connect(keel[6], shaftM);
            Connect(keel[6], liftMachinery, 2f, 3f); Connect(pass6P, atmosphereTanks, 4f, 4f);
            HullDoor(breach, a6 + 7.5f, a6 + 16.5f, -2.5f, 2.5f); // the hole

            // 6 FORWARD MIDBODY: a cryo bank, water, the gardens, the main air plant, the last bank
            Section("6 Forward midbody");
            CryoSite("A", keel[7], P, banks, wards, pale, white);
            var waterStores = Side("Water stores", S, 4, 62, D, 13, BayAft(7), BayFore(7), blue, "WATER STORES");
            var hydro1 = Side("Hydroponics 1", P, 4, 62, D, 9, BayAft(8), BayFore(9), green, "HYDROPONICS 1");
            var hydro2 = Side("Hydroponics 2", S, 4, 62, D, 9, BayAft(8), BayFore(9), green, "HYDROPONICS 2");
            var mainLifeSupport = Side("Main life support", P, 4, 62, D, 9, BayAft(10), BayFore(10), green, "MAIN LIFE SUPPORT · OFFLINE");
            CryoSite("B", keel[10], S, banks, wards, pale, white);
            MidPassage("Passage 11 port", keel[11], P, 11, true, "AIRLOCK ACCESS");
            var pass11S = MidPassage("Passage 11 starboard", keel[11], S, 11, true, "AIRLOCK ACCESS");
            var water = Side("Water reclamation", P, 4, 62, D, 5, BayAft(11) + 5f, BayFore(11), blue, "WATER RECLAMATION");
            var recycling = Side("Recycling plant", S, 9, 62, D, 5, BayAft(11) + 5f, BayFore(11), grey, "RECYCLING PLANT");
            var liftFore = LiftCore("Lift shaft F", S, 11);
            var liftForeMachinery = Side("Lift machinery F", S, 4, 8, D, 1, BayAft(11) + 10f, BayFore(11), grey, "LIFT MACHINERY");
            Connect(keel[11], liftFore); Connect(keel[11], liftForeMachinery, 2f, 3f);
            Connect(keel[7], waterStores, 4f, 4f);
            Connect(keel[8], hydro1, 4f, 4f); Connect(keel[9], hydro1, 4f, 4f); Connect(keel[8], hydro2, 4f, 4f); Connect(keel[9], hydro2, 4f, 4f);
            Connect(keel[10], mainLifeSupport, 4f, 4f); Connect(keel[11], water, 4f, 4f); Connect(pass11S, recycling, 4f, 4f);

            // 7 HABITAT (the neck)
            Section("7 Habitat");
            var keelQ1 = Span("Keel Q1", -3, 3, D, 3, 212, 256, hull, "KEEL · HABITAT");
            var keelQ2 = Span("Keel Q2", -3, 3, D, 3, 257, 293, hull, "KEEL · CREW");
            var trunkQ = Span("Service trunk Q", -2, 2, TrunkLow, TrunkHigh, 212, 293, hull, "SERVICE TRUNK");
            var mess = Side("Mess", P, 4, 32, D, 5, 227, 256, orange, "MESS + COMMONS");
            var medical = Side("Medical bay", S, 4, 32, D, 3, 227, 256, white, "MEDICAL");
            var passQP = Passage("Passage Q port", keelQ2, P, 257, 32, false, "CREW QUARTERS");
            var passQS = Passage("Passage Q starboard", keelQ2, S, 257, 32, false, "LABS");
            var quarters = Span("Quarters corridor", -20, -16, D, 1, 262, 291, hull, null);
            var lab1 = Side("Lab 1", S, 4, 17, D, 3, 262, 276, violet, "LAB 1");
            var stores = Side("Stores", S, 4, 17, D, 3, 277, 291, grey, "STORES");
            var lab2 = Side("Lab 2", S, 18, 32, D, 3, 262, 291, violet, "LAB 2");
            Connect(keel[11], keelQ1, 5f, 5f); Connect(keelQ1, keelQ2, 5f, 5f); Connect(_trunk, trunkQ, 2f, 2f);
            Connect(keelQ1, trunkQ, 1.5f, 1.5f); Connect(keelQ2, trunkQ, 1.5f, 1.5f);
            Connect(keelQ1, mess, 4f, 3f); Connect(keelQ1, medical); Connect(passQP, quarters);
            Connect(keelQ2, lab1); Connect(keelQ2, stores); Connect(passQS, lab2);
            float[] cabinZ = { 262, 268, 269, 275, 276, 282, 283, 291 };
            for (int i = 0; i < 4; i++)
            {
                Connect(quarters, Span("Cabin " + (i + 1), -32, -21, D, 1, cabinZ[i * 2], cabinZ[i * 2 + 1], grey, "CABIN " + (i + 1)), 2f, 3f);
                Connect(quarters, Span("Cabin " + (i + 5), -15, -4, D, 1, cabinZ[i * 2], cabinZ[i * 2 + 1], grey, "CABIN " + (i + 5)), 2f, 3f);
            }

            // 8 COMMAND (the collar and the bridge tower above it): a lift from the keel goes up to the bridge
            Section("8 Command");
            var keelK1 = Span("Keel K1", -3, 3, D, 3, 294, 319, hull, "KEEL · COMMAND");
            var trunkK = Span("Service trunk K", -2, 2, TrunkLow, TrunkHigh, 294, 319, hull, "SERVICE TRUNK");
            var aiCore = Side("AI core", P, 4, 24, D, 7, 301, 319, blue, "AI CORE");
            var aiCooling = Side("AI core cooling", P, 25, 36, D, 3, 301, 319, blue, "CORE COOLING");
            Passage("Passage K starboard", keelK1, S, 301, 36, true, "AIRLOCK ACCESS");
            var comms = Side("Comms and sensors", S, 4, 36, D, 3, 306, 319, violet, "COMMS + SENSORS");
            var operations = Span("Operations room", -14, 14, D, 5, 320, 339, pale, "OPERATIONS");
            var officers = Side("Officers' quarters", P, 15, 36, D, 3, 320, 339, grey, "OFFICERS' QUARTERS");
            var gigBay = Side("Gig bay", S, 15, 36, D, 7, 320, 339, orange, "CAPTAIN'S GIG");
            const float T0 = 32f, T1 = 36.5f; // the tower deck
            var liftB = Span("Lift shaft B", -2, 2, 4, 31, 307, 311, hull, "LIFT · BRIDGE");
            var towerLobby = Span("Tower lobby", -8, 8, T0, T1, 305, 314, hull, "BRIDGE LOBBY");
            var lockers = Side("Command lockers", P, 9, 19, T0, T1, 305, 314, grey, "COMMAND LOCKERS");
            var briefing = Side("Briefing room", S, 9, 19, T0, T1, 305, 314, blue, "BRIEFING");
            var bridge = Span("Bridge", -8, 8, T0, T1, 315, 335, pale, "BRIDGE");
            var commandCryo = Side("Command cryo", P, 9, 19, T0, T1, 315, 335, violet, "COMMAND CRYO").Breach();
            var readyRoom = Side("Ready room", S, 9, 19, T0, T1, 315, 335, grey, "CAPTAIN'S READY ROOM");
            Connect(keelQ2, keelK1, 5f, 5f); Connect(trunkQ, trunkK, 2f, 2f); Connect(keelK1, trunkK, 1.5f, 1.5f);
            Connect(keelK1, aiCore); Connect(aiCore, aiCooling); Connect(keelK1, comms);
            Connect(keelK1, operations, 4f, 4f); Connect(operations, officers); Connect(operations, gigBay, 4f, 4f);
            HullDoor(gigBay, 324f, 335f, -2f, 5f); // the gig's docking door
            Connect(keelK1, liftB); Connect(liftB, towerLobby);
            _hullOpenings.Add(new ShipHull.Opening(ShipHull.Surface.Top, 306.5f, 311.5f, -2.5f, 2.5f)); // the lift, up through the collar
            Connect(towerLobby, lockers); Connect(towerLobby, briefing); Connect(towerLobby, bridge, 4f, 3f);
            Connect(bridge, commandCryo); Connect(bridge, readyRoom);
            // The bridge window, looking forward over the prow
            bridge.Openings.Add(new Opening(Face.PosZ, 14f, 3f, 0f, 0.25f));
            _hullOpenings.Add(new ShipHull.Opening(ShipHull.Surface.TowerFore, -7f, 7f, 33f, 36f));
            // What killed the command crew: the tower's port side is torn open
            commandCryo.Openings.Add(new Opening(Face.NegX, 9f, 3.5f, -0.5f, 0f));
            _hullOpenings.Add(new ShipHull.Opening(ShipHull.Surface.TowerPort, 320f, 329f, 32.5f, 36f));

            // 9 THE MIDBODY'S OTHER DECKS. Above the main deck's rooms is air handling, up to the height of
            //   the tall halls; above that the upper deck: the lander hangar and the mothballed habitat the
            //   colonists wake into at arrival. Below the crawl spaces is the lower deck: tanks, heavy colony
            //   cargo and machinery either side of a pipe gallery. Three lifts join the decks.
            Section("9 Midbody air handling");
            RoomSpec[] lifts = { liftAft, null, null, null, null, null, shaftM, null, null, null, null, liftFore };
            var plenums = new Dictionary<(int, float), List<RoomSpec>>();
            var mainDeck = _rooms.ToArray();
            for (int k = 0; k < 12; k++)
                foreach (float side in new[] { P, S })
                {
                    float top = D;
                    foreach (var r in mainDeck)
                        if (Mathf.Approximately(r.Min.y, D) && r.Centre.x * side > 3.5f && r.Max.z > BayAft(k) && r.Min.z < BayFore(k))
                            top = Mathf.Max(top, r.Max.y);
                    if (top > 15f) continue; // a tall hall already reaches the upper deck
                    plenums[(k, side)] = BaySide("Air handling " + k + SideName(side), side, 62f, top + 1f, UpperFloor - 1f, k, grey, "AIR HANDLING", null, true);
                }
            var spine = Span("Service spine", -3, 3, 4, UpperFloor - 1f, BayAft(0), BayFore(11), hull, "SERVICE SPINE");
            Connect(keel[1], spine, 1.5f, 1.5f); Connect(keel[9], spine, 1.5f, 1.5f);

            Section("10 Upper deck");
            var hangar = Span("Lander hangar", -46, 46, UpperFloor, 38, BayAft(2), BayFore(5), hull, "LANDER HANGAR");
            var launchControl = Side("Launch control", S, 47, 54, UpperFloor, 30, BayAft(2), BayFore(5), white, "LAUNCH CONTROL");
            var landerStores = Side("Lander stores", P, 47, 54, UpperFloor, 30, BayAft(2), BayFore(5), grey, "LANDER STORES");
            Connect(hangar, launchControl, 4f, 3f); Connect(hangar, landerStores, 4f, 3f);
            string[] upperNames = { "DORMITORY 1", "DORMITORY 2", null, null, null, null, "DORMITORY 3", "DORMITORY 4", "DORMITORY 5", "DORMITORY 6", "ARRIVAL COMMONS", "ARRIVAL CLINIC + SCHOOL" };
            var upperKeel = new RoomSpec[12];
            var dormitories = new List<RoomSpec>();
            for (int k = 0; k < 12; k++)
            {
                bool inHangar = k >= 2 && k <= 5;
                if (!inHangar)
                {
                    upperKeel[k] = Span("Upper keel " + k, -3, 3, UpperFloor, UpperFloor + 4f, BayAft(k), BayFore(k), hull, "UPPER KEEL · ARRIVAL HABITAT");
                    if (lifts[k] != null) Connect(upperKeel[k], lifts[k]);
                }
                foreach (float side in new[] { P, S })
                {
                    plenums.TryGetValue((k, side), out var below);
                    if (inHangar)
                    {
                        if (below != null) foreach (var plenum in below) Connect(hangar, plenum, 1.5f, 1.5f);
                        continue;
                    }
                    var rooms = BaySide("Arrival habitat " + k + SideName(side), side, 54f, UpperFloor, 30f, k, k == 10 ? orange : k == 11 ? white : pale,
                        upperNames[k] + " · MOTHBALLED", upperKeel[k]);
                    if (k != 10 && k != 11) dormitories.AddRange(rooms);
                    for (int i = 0; below != null && i < rooms.Count; i++) Connect(rooms[i], below[i], 1.5f, 1.5f); // hatch down to the air handling
                }
            }
            Connect(upperKeel[0], upperKeel[1], 5f, 4f); Connect(upperKeel[1], hangar, 5f, 4f); Connect(hangar, upperKeel[6], 5f, 4f);
            for (int k = 7; k < 12; k++) Connect(upperKeel[k - 1], upperKeel[k], 5f, 4f);
            Connect(spine, upperKeel[1], 1.5f, 1.5f); Connect(spine, upperKeel[9], 1.5f, 1.5f);

            Section("11 Lower deck");
            string[] lowerNames = { "PROPELLANT TANKS", "HEAVY CARGO · PREFAB HABITATS", "HEAVY CARGO · PREFAB HABITATS", "HEAVY CARGO · COLONY REACTORS",
                "HEAVY CARGO · MINING PLANT", "PUMP HALL", "WASTE PROCESSING", "WATER TANKS", "NUTRIENT TANKS", "NUTRIENT TANKS", "AIR RESERVE TANKS", "WATER TANKS" };
            var lowerKeel = new RoomSpec[12];
            var lowerHalls = new List<RoomSpec>();
            var heavyCargo = new List<RoomSpec>();
            RoomSpec lowerBay = null;
            for (int k = 0; k < 12; k++)
            {
                lowerKeel[k] = Span("Lower keel " + k, -3, 3, LowerFloor, LowerCeiling, BayAft(k), BayFore(k), hull, "LOWER KEEL · PIPE GALLERY",
                    k == 6 ? ZoneId.LifeSupport : (ZoneId?)null);
                if (k > 0) Connect(lowerKeel[k - 1], lowerKeel[k], 5f, 5f);
                if (k % 2 == 1) Connect(_trunk, lowerKeel[k], 1.5f, 1.5f); // hatch down from the service trunk
                if (lifts[k] != null) Connect(lowerKeel[k], lifts[k]);
                foreach (float side in new[] { P, S })
                {
                    var tank = Side("Wing tank " + k + SideName(side), side, 47, 62, -18.5f, LowerCeiling, BayAft(k), BayFore(k), blue, "WING TANK").Unlit();
                    Connect(side > 0f ? _wingStarboard : _wingPort, tank, 1.5f, 1.5f); // reached from the wing crawlway
                    List<RoomSpec> halls;
                    if (k == 6 && side == S)
                    {
                        // The lower bay of the midships quest sits against the pipe gallery here.
                        lowerBay = Span("Lower bay", 4, 16, LowerFloor, LowerFloor + 6f, a6 + 16f, a6 + 28f, hull, "LOWER BAY", ZoneId.LifeSupport);
                        var beyond = Side("Lower hall 6 starboard", S, 17, 46, LowerFloor, LowerCeiling, a6, f6, grey, lowerNames[k]);
                        Connect(lowerKeel[k], lowerBay); Connect(lowerBay, beyond);
                        halls = new List<RoomSpec> { beyond };
                    }
                    else halls = BaySide("Lower hall " + k + SideName(side), side, 46f, LowerFloor, LowerCeiling, k, k >= 1 && k <= 4 ? grey : blue, lowerNames[k], lowerKeel[k]);
                    (k >= 1 && k <= 4 ? heavyCargo : lowerHalls).AddRange(halls);
                }
            }

            // 12 THE ENDS: what fills the rest of the hull outside the midbody.
            Section("12 Drive decks");
            var driveGallery = Span("Lower drive gallery", -3, 3, -26, -4, -391, -323, hull, "LOWER DRIVE GALLERY");
            var propTankP = Side("Propellant tank port", P, 4, 36, -26, -4, -391, -323, pale, "MAIN PROPELLANT TANK").Unlit();
            var propTankS = Side("Propellant tank starboard", S, 4, 36, -26, -4, -391, -323, pale, "MAIN PROPELLANT TANK").Unlit();
            var feedP = Side("Propellant feed port", P, 37, 50, -12.5f, -4, -391, -323, orange, "PROPELLANT FEED").Unlit();
            var feedS = Side("Propellant feed starboard", S, 37, 50, -12.5f, -4, -391, -323, orange, "PROPELLANT FEED").Unlit();
            var driveUpper = Span("Engine coolant headers", -36, 36, 30, 42, -391, -335, blue, "ENGINE COOLANT HEADERS");
            var sideTankP = Side("Reaction mass tank port", P, 37, 50, 6, 28, -391, -335, pale, "REACTION MASS TANK").Unlit();
            var sideTankS = Side("Reaction mass tank starboard", S, 37, 50, 6, 28, -391, -335, pale, "REACTION MASS TANK").Unlit();
            var thrustFrame = Span("Thrust structure", -50, 50, 6, 28, -334, -323, grey, "THRUST STRUCTURE").Unlit();
            Connect(keelD, driveGallery, 1.5f, 1.5f); Connect(driveGallery, trunkE, 2f, 2f); // the trunk now reaches the drive
            Connect(driveGallery, propTankP, 4f, 4f); Connect(driveGallery, propTankS, 4f, 4f);
            Connect(pumps, feedP, 1.5f, 1.5f); Connect(injectors, feedS, 1.5f, 1.5f);
            Connect(driveHall, driveUpper, 3f, 3f); Connect(driveHall, sideTankP, 3f, 3f); Connect(driveHall, sideTankS, 3f, 3f);
            Connect(fuelFeed, thrustFrame, 1.5f, 1.5f);

            Section("13 Engineering decks");
            var sump = Span("Coolant sump", -24, 24, -14, LowerCeiling, -309, -223, blue, "COOLANT SUMP + PIPE DECK");
            var headersP = Side("Radiator headers port", P, 4, 34, 14, 20, -271, -223, blue, "RADIATOR HEADERS");
            var headersS = Side("Radiator headers starboard", S, 4, 34, 10, 20, -309, -223, blue, "RADIATOR HEADERS");
            Connect(trunkE, sump, 1.5f, 1.5f); Connect(gravityPlant, headersP, 1.5f, 1.5f); Connect(coolant, headersS, 1.5f, 1.5f);

            Section("14 Habitat decks");
            var ladderQ = Span("Ladderway Q", -2, 2, 4, 5, 240, 244, hull, null).Unlit();
            var upperCrew = Span("Upper crew corridor", -3, 3, 6, 10, 227, 291, hull, "CREW DECK 2");
            var gym = Side("Gymnasium", P, 4, 32, 6, 10, 227, 258, orange, "GYMNASIUM");
            var crewCabins = Side("Crew cabins 2", P, 4, 32, 6, 10, 259, 291, grey, "CREW CABINS");
            var recreation = Side("Recreation", S, 4, 32, 6, 10, 227, 258, violet, "RECREATION");
            var laundry = Side("Laundry and stores", S, 4, 32, 6, 10, 259, 291, grey, "LAUNDRY + STORES");
            var arboretum = Span("Arboretum", -24, 24, 11, 27, 227, 291, green, "ARBORETUM");
            var neckTanks = Span("Neck tanks", -23, 23, -12, LowerCeiling, 227, 291, blue, "POTABLE WATER TANKS").Unlit();
            Connect(keelQ1, ladderQ, 1.5f, 1.5f); Connect(ladderQ, upperCrew, 1.5f, 1.5f);
            Connect(upperCrew, gym); Connect(upperCrew, crewCabins); Connect(upperCrew, recreation); Connect(upperCrew, laundry);
            Connect(upperCrew, arboretum, 2f, 2f); Connect(trunkQ, neckTanks, 1.5f, 1.5f);

            Section("15 Command decks and the prow");
            var astrogation = Span("Astrogation", -36, -3, 8, 19, 301, 339, violet, "ASTROGATION");
            var sensorProcessing = Span("Sensor processing", 3, 36, 8, 19, 301, 339, violet, "SENSOR PROCESSING");
            var forwardTanks = Span("Forward tanks", -24, 24, -13, LowerCeiling, 301, 339, blue, "FORWARD TRIM TANKS").Unlit();
            var prowCrawl = Span("Prow crawlway", -1.5f, 1.5f, D, -0.5f, 340, 364, hull, "PROW CRAWLWAY");
            var sensorBay = Span("Sensor array bay", -6, 6, D, 3, 365, 378, violet, "FORWARD SENSOR ARRAY");
            Connect(liftB, astrogation); Connect(liftB, sensorProcessing); Connect(trunkK, forwardTanks, 1.5f, 1.5f);
            Connect(operations, prowCrawl, 2f, 2f); Connect(prowCrawl, sensorBay, 2f, 2f);

            // Hatches down into the wing crawlways from the rooms along each flank.
            var flankRooms = new List<RoomSpec>(wards) { evaPrep, fabrication, colonyStores, batteryHall, atmosphereTanks, hold1, hold2, hydro1, hydro2,
                mainLifeSupport, water, recycling, vehicleBay, cryoPlant, waterStores };
            foreach (var room in flankRooms) Connect(room, room.Centre.x > 0f ? _wingStarboard : _wingPort, 1.5f, 1.5f);

            // Air pockets on the way to the bridge: sections whose bulkheads held.
            foreach (var pocket in new[] { keel[8], keel[10], keelQ1, briefing }) pocket.Pocket();

            FitReport = CheckFit();
            BuildRooms();

            BeatOnEnter(bridge, beatBridge, storyBeat);
            BeatOnEnter(commandCryo, beatCommandCryo, storyBeat);

            // The outer hull, with real openings where airlocks, the cargo door and the breaches meet it.
            // A sun lights the hull and nothing else, so the interior stays dark.
            var hullRoot = ShipHull.Build(_world, _hullOpenings);
            foreach (var r in hullRoot.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = DefaultLayer | HullLayer;
            HullSun();

            // --- Dressing: enough shapes to read each space and to have something to grab. ---
            // Drive and engineering
            for (int i = -1; i <= 1; i++)
            {
                OnFloor("Engine " + (i + 2), driveHall, i * 22f, -6f, new Vector3(14f, 14f, 40f), orange, "main engine", lift: 3f);
                OnFloor("Propellant pump " + (i + 2), pumps, 0f, i * 16f, new Vector3(6f, 6f, 8f), pale, "propellant pump");
                OnFloor("Coolant tank " + (i + 2), coolant, 2f, i * 9f, new Vector3(6f, 9f, 6f), pale, "coolant tank");
                OnFloor("Radiator pump " + (i + 2), radiatorPumps, 4f, i * 7f, new Vector3(5f, 5f, 5f), pale, "radiator coolant pump");
            }
            OnFloor("Injector", injectors, 0f, 0f, new Vector3(6f, 6f, 14f), pale, "fuel injector assembly");
            Console("Drive console", driveControl, 5.9f, 0f, 4f, white, "drive control console");
            for (int i = -2; i <= 2; i++)
            {
                OnFloor("Feed tank " + (i + 3), fuelFeed, i * 8f - 3f, 0f, new Vector3(5f, 6f, 6f), pale, "fuel feed tank");
                OnFloor("Drive shelf " + (i + 3), driveStores, i * 6f + 6f, 0f, new Vector3(1f, 4f, 7f), grey, "storage shelving", GreyboxKind.Fixture);
                OnFloor("Stores shelf " + (i + 3), engStores, i * 4f + 4f, 0f, new Vector3(1f, 4f, 16f), grey, "storage shelving", GreyboxKind.Fixture);
                OnFloor("Breaker cabinet " + (i + 3), switchroom, -14.3f, i * 3.6f, new Vector3(1f, 4f, 2.5f), grey, "breaker cabinet", GreyboxKind.Fixture);
            }
            OnFloor("Reactor core", mainReactor, -2f, 0f, new Vector3(8f, 20f, 8f), orange, "main reactor core", lift: 1f);
            OnFloor("Core gantry low", mainReactor, -2f, 0f, new Vector3(14f, 0.4f, 14f), grey, "reactor gantry", lift: 7f);
            OnFloor("Core gantry high", mainReactor, -2f, 0f, new Vector3(14f, 0.4f, 14f), grey, "reactor gantry", lift: 14f);
            Console("Reactor control console", reactorControl, 6.4f, 0f, 5f, white, "reactor control console");
            OnFloor("Workbench", engWorkshop, 0f, 7.2f, new Vector3(6f, 1f, 1.2f), grey, "engineering workbench", GreyboxKind.Fixture);
            OnFloor("Gravity generator", gravityPlant, -3f, 0f, new Vector3(10f, 10f, 10f), white, "artificial gravity generator (to be repaired)", lift: 1f);
            OnFloor("Field coil aft", gravityPlant, -3f, -9f, new Vector3(3f, 13f, 3f), orange, "gravity field coil");
            OnFloor("Field coil fore", gravityPlant, -3f, 9f, new Vector3(3f, 13f, 3f), orange, "gravity field coil");
            Console("Gravity plant console", gravityPlant, 14.4f, 9f, 3f, white, "gravity plant console");

            // Holds: colony containers in rows three high, with an aisle in from each keel door
            foreach (var cargo in new[] { hold1, hold2 })
            {
                int n = 0;
                for (int row = 0; row < 15; row++)
                {
                    float z = -31.5f + row * 4.5f;
                    if (Mathf.Abs(Mathf.Abs(z) - 17.5f) < 3.5f) continue; // the aisles
                    foreach (float x in new[] { -20f, -7f, 7f, 20f })
                        for (int level = 0; level < 3; level++)
                        {
                            n++;
                            if (level > 0 && n % 5 == 2) continue; // uneven stack heights
                            OnFloor("Container " + n, cargo, x, z, new Vector3(11f, 3f, 3f),
                                n % 3 == 0 ? orange : n % 3 == 1 ? grey : blue, "colony cargo container", lift: level * 3f);
                        }
                }
            }
            Console("Cargo console", cargoControl, 4.9f, 0f, 3f, white, "cargo control console");
            for (int i = -1; i <= 1; i++)
            {
                OnFloor("Fabricator line " + (i + 2), fabrication, i * 12f, 2f, new Vector3(8f, 6f, 8f), pale, "colony fabrication line");
                OnFloor("Rover " + (i + 2), vehicleBay, i * 20f, -9f, new Vector3(8f, 4f, 5f), orange, "colony rover");
                OnFloor("Rover " + (i + 5), vehicleBay, i * 20f, 9f, new Vector3(8f, 4f, 5f), orange, "colony rover");
                OnFloor("Stores stack " + (i + 2), colonyStores, i * 9f, 4f, new Vector3(3f, 6f, 11f), grey, "colony stores");
                OnFloor("Cryo compressor " + (i + 2), cryoPlant, i * 16f, 9f, new Vector3(8f, 5f, 6f), pale, "cryo coolant compressor");
                OnFloor("Cryo coolant tank " + (i + 2), cryoPlant, i * 16f, -8f, new Vector3(8f, 9f, 8f), white, "cryo coolant tank");
            }
            for (int i = 0; i < 5; i++)
                OnFloor("Seed rack " + (i + 1), seedVault, -8f + i * 4f, 2f, new Vector3(1f, 4f, 18f), green, "seed and embryo storage rack", GreyboxKind.Fixture);

            // Cryo banks: three tiers of seven double rows of pods two high, split by a cross-aisle in line
            // with the doors. About 40 pods a half-row: roughly 1,700 a bank, room for the 6,000.
            foreach (var bank in banks)
                for (int tier = 0; tier < 3; tier++)
                    foreach (float z in new[] { -9.5f, 9.5f })
                    {
                        if (tier > 0)
                            OnFloor("Tier " + (tier + 1) + " deck", bank, 0f, z, new Vector3(42f, 0.3f, 14f), grey, "cryo bank mezzanine deck",
                                GreyboxKind.Structure, tier * 7f - 0.3f);
                        for (int row = 0; row < 7; row++)
                            OnFloor("Pod row", bank, -18f + row * 6f, z, new Vector3(3f, 5f, 14f), white,
                                "double row of cryo pods, two high (about 40)", lift: tier * 7f);
                    }
            foreach (var ward in wards)
            {
                for (int i = 0; i < 11; i++)
                {
                    float z = -14f + i * 2.8f;
                    if (Mathf.Abs(z) < 2.5f) continue; // keep the way in from the bank clear
                    OnFloor("Recovery bed", ward, -4f, z, new Vector3(2.4f, 0.9f, 1.2f), pale, "post-revival recovery bed", GreyboxKind.Fixture);
                    OnFloor("Recovery bed", ward, 4f, z, new Vector3(2.4f, 0.9f, 1.2f), pale, "post-revival recovery bed", GreyboxKind.Fixture);
                }
                Console("Ward station", ward, 0f, 16.1f, 4f, white, "revival ward nurses' station");
            }

            // Water, gardens, air
            for (int i = 0; i < 4; i++)
            {
                OnFloor("Water tank " + (i + 1), waterStores, -21f + i * 14f, -9f, new Vector3(10f, 12f, 10f), pale, "water tank");
                OnFloor("Water tank " + (i + 5), waterStores, -21f + i * 14f, 9f, new Vector3(10f, 12f, 10f), pale, "water tank");
                OnFloor("Reclamation tank " + (i + 1), water, -21f + i * 14f, 5f, new Vector3(6f, 4f, 10f), pale, "water reclamation tank");
                OnFloor("Recycler " + (i + 1), recycling, -21f + i * 14f, 5f, new Vector3(6f, 4f, 8f), orange, "recycling line");
                OnFloor("Air tank " + (i + 1), atmosphereTanks, -15f + i * 10f, 3f, new Vector3(6f, 9f, 6f), pale, "reserve atmosphere tank");
                OnFloor("Battery rack " + (i + 1), batteryHall, -15f + i * 10f, 3f, new Vector3(4f, 8f, 12f), grey, "battery rack");
                OnFloor("Suit rack " + (i + 1), evaPrep, -6f + i * 4f, 5f, new Vector3(1f, 2.4f, 6f), grey, "EVA suit rack", GreyboxKind.Fixture);
            }
            foreach (var gallery in new[] { hydro1, hydro2 })
                for (int row = 0; row < 13; row++)
                {
                    float z = -30f + row * 5f;
                    if (Mathf.Abs(Mathf.Abs(z) - 17.5f) < 3.5f) continue; // the aisles in from the keel
                    OnFloor("Grow bed", gallery, 0f, z, new Vector3(48f, 1.2f, 3f), yellow, "hydroponic grow bed");
                    OnFloor("Grow bed upper", gallery, 0f, z, new Vector3(48f, 1.2f, 3f), yellow, "hydroponic grow bed", lift: 6f);
                }
            for (int i = 0; i < 6; i++)
                OnFloor("Scrubber tower " + (i + 1), mainLifeSupport, -20f + i * 8f, -9f, new Vector3(4f, 9f, 4f), pale, "CO2 scrubber tower");
            for (int i = -1; i <= 1; i++)
                OnFloor("Oxygen tank " + (i + 2), mainLifeSupport, i * 15f, 9f, new Vector3(10f, 5f, 4f), blue, "oxygen tank");
            Console("Main life support console", mainLifeSupport, 28.4f, 6f, 3f, white, "main life support console");

            // Habitat
            for (int i = 0; i < 5; i++)
                OnFloor("Med bed " + (i + 1), medical, 8f, -11f + i * 5.5f, new Vector3(3f, 0.9f, 2f), pale, "medical bed", GreyboxKind.Fixture);
            for (int i = -1; i <= 1; i++)
                OnFloor("Mess table " + (i + 2), mess, -3f, i * 9f, new Vector3(12f, 0.9f, 2f), grey, "mess table", GreyboxKind.Fixture);
            OnFloor("Lab bench 1", lab1, 4f, 0f, new Vector3(2f, 1f, 9f), grey, "lab bench", GreyboxKind.Fixture);
            OnFloor("Lab bench 2", lab2, 4f, 3f, new Vector3(2f, 1f, 16f), grey, "lab bench", GreyboxKind.Fixture);
            for (int i = 0; i < 4; i++)
                OnFloor("Stores shelf " + (i + 1), stores, -1f + i * 2.2f, 0f, new Vector3(1f, 4f, 9f), grey, "storage shelving", GreyboxKind.Fixture);

            // Command
            OnFloor("AI core column", aiCore, -2f, 0f, new Vector3(4f, 9.5f, 4f), white, "the ship AI's core");
            OnFloor("Core chiller", aiCooling, 0f, 0f, new Vector3(4f, 4f, 10f), pale, "AI core chiller");
            Console("Comms console", comms, 0f, 5.9f, 10f, white, "comms and sensor consoles");
            var schematicTable = OnFloor("Schematic table", operations, 0f, 0f, new Vector3(5f, 1f, 3.5f), blue, "ship schematic table (home base)", GreyboxKind.Fixture);
            Set(schematicTable.AddComponent<StoryBeatConsole>(), ("beat", beatSchematic), ("used", storyBeat),
                ("prompt", "Read the ship schematic"), ("usedPrompt", "Ship schematic"));
            foreach (float x in new[] { -7f, 7f })
                OnFloor("Operations consoles", operations, x, 8.9f, new Vector3(8f, 1.4f, 0.6f), white, "operations consoles", GreyboxKind.Fixture);
            // The ends
            foreach (var tank in new[] { propTankP, propTankS })
                foreach (float z in new[] { -17f, 17f })
                    OnFloor("Propellant tank", tank, 1f, z, new Vector3(24f, 18f, 28f), white, "main propellant tank");
            OnFloor("Coolant header", driveUpper, 0f, 0f, new Vector3(60f, 4f, 6f), pale, "engine coolant header");
            OnFloor("Sump tank aft", sump, 0f, -22f, new Vector3(30f, 4f, 24f), pale, "coolant sump tank");
            OnFloor("Sump tank fore", sump, 0f, 22f, new Vector3(30f, 4f, 24f), pale, "coolant sump tank");
            OnFloor("Radiator header pipe", headersP, -2f, 0f, new Vector3(26f, 2f, 2f), orange, "coolant line to the port radiators", GreyboxKind.Fixture, 1f);
            OnFloor("Radiator header pipe", headersS, 2f, 0f, new Vector3(26f, 2f, 2f), orange, "coolant line to the starboard radiators", GreyboxKind.Fixture, 1f);
            for (int i = 0; i < 6; i++)
                OnFloor("Tree bed " + (i + 1), arboretum, i % 2 == 0 ? -12f : 12f, -24f + (i / 2) * 24f, new Vector3(14f, 8f, 14f), yellow, "planted bed with trees");
            OnFloor("Astrogation table", astrogation, -4f, 0f, new Vector3(6f, 1f, 6f), blue, "astrogation plot table", GreyboxKind.Fixture);
            OnFloor("Sensor racks", sensorProcessing, 4f, 0f, new Vector3(4f, 6f, 20f), grey, "sensor processing racks");
            OnFloor("Sensor array", sensorBay, 0f, 2f, new Vector3(6f, 4f, 6f), white, "forward sensor array (to be serviced)");
            for (int i = 0; i < 4; i++)
                OnFloor("Officer's bunk " + (i + 1), officers, -8f, -6.6f + i * 4.4f, new Vector3(2.4f, 0.9f, 1.2f), pale, "officer's bunk", GreyboxKind.Fixture);
            OnFloor("Captain's gig", gigBay, 2f, 1.5f, new Vector3(8f, 4f, 12f), white, "the captain's gig (small craft)", lift: 1f);
            var helm = OnFloor("Helm", bridge, 0f, 8.6f, new Vector3(10f, 0.9f, 0.6f), white, "helm consoles", GreyboxKind.Fixture);
            Set(helm.AddComponent<StoryBeatConsole>(), ("beat", beatHelm), ("used", storyBeat),
                ("prompt", "Request command authority"), ("usedPrompt", "Helm: command accepted"));
            OnFloor("Captain's chair", bridge, 0f, 3f, new Vector3(1.2f, 1.6f, 1.2f), grey, "captain's chair", GreyboxKind.Fixture);
            OnFloor("Briefing table", briefing, 0f, 0f, new Vector3(3f, 0.9f, 5f), grey, "briefing table", GreyboxKind.Fixture);
            var glass = Greybox.Box("Bridge window glass", bridge.Built, new Vector3(0f, 0.25f, bridge.Size.z / 2f + 0.25f), new Vector3(14f, 3f, 0.1f), blue,
                default, GreyboxKind.Fixture, "bridge window glass (invisible until there is art)");
            glass.GetComponent<Renderer>().enabled = false; // it still stops you
            for (int i = 0; i < 4; i++)
                Prop("Command pod " + (i + 1), commandCryo, new Vector3(2f - (i % 2) * 3f, -1.5f + (i / 2) * 2.5f, -3.5f + i * 2.3f), new Vector3(1.2f, 1.2f, 2.6f),
                    white, "destroyed command-crew cryo pod", GreyboxKind.Prop, new Vector3(15f * i, 20f + 25f * i, 10f * i));
            Greybox.Lamp(commandCryo.Built, new Vector3(-11f, 4f, 0f), 40f, 220f, new Color(1f, 0.97f, 0.9f)).name = "Sunlight";
            OnFloor("Ready room desk", readyRoom, 2f, 0f, new Vector3(1.5f, 1f, 4f), grey, "captain's desk", GreyboxKind.Fixture);

            // Upper deck: landers, bunk blocks; lower deck: tanks and heavy cargo either side of the way in
            foreach (float x in new[] { -24f, 24f })
                foreach (float z in new[] { -52.5f, -17.5f, 17.5f, 52.5f })
                    OnFloor("Lander", hangar, x, z, new Vector3(16f, 8f, 24f), white, "colony lander", lift: 1f);
            Console("Launch console", launchControl, 2.9f, 0f, 8f, white, "launch control consoles");
            foreach (var room in dormitories)
                foreach (float sign in new[] { -1f, 1f })
                    OnFloor("Bunk block", room, 0f, sign * room.Size.z / 4f, new Vector3(room.Size.x - 10f, 6f, room.Size.z / 2f - 5f), pale, "three tiers of bunks (mothballed)");
            foreach (var room in lowerHalls)
                foreach (float sign in new[] { -1f, 1f })
                    OnFloor("Tank", room, 0f, sign * room.Size.z / 4f, new Vector3(room.Size.x - 10f, 18f, room.Size.z / 2f - 5f), pale, "bulk tank");
            foreach (var room in heavyCargo)
                foreach (float sign in new[] { -1f, 1f })
                    OnFloor("Heavy cargo", room, 0f, sign * room.Size.z / 4f, new Vector3(room.Size.x - 12f, 12f, room.Size.z / 2f - 6f), orange, "heavy colony cargo");
            foreach (var list in plenums.Values)
                foreach (var room in list)
                    OnFloor("Main duct", room, 0f, 0f, new Vector3(room.Size.x - 4f, 3f, 3f), pale, "air handling duct", GreyboxKind.Fixture, 1f);
            OnFloor("Lift winch A", liftAftMachinery, 0f, 2f, new Vector3(2f, 2f, 3f), orange, "lift winch");
            OnFloor("Lift winch F", liftForeMachinery, 0f, 2f, new Vector3(2f, 2f, 3f), orange, "lift winch");
            Prop("Pipe run", spine, new Vector3(2.7f, 0f, 0f), new Vector3(0.3f, 0.3f, spine.Size.z), orange, "service pipe run", GreyboxKind.Fixture);
            foreach (var gallery in lowerKeel)
                Prop("Pipe run", gallery, new Vector3(2.5f, 4f, 0f), new Vector3(0.6f, 0.6f, gallery.Size.z), orange, "main pipe run", GreyboxKind.Fixture);

            // Crawl spaces: a pipe run to follow
            foreach (var crawl in new[] { trunkE, _trunk, trunkQ, trunkK, _wingPort, _wingStarboard })
                Prop("Pipe run", crawl, new Vector3(crawl.Size.x / 2f - 0.3f, 0.8f, 0f), new Vector3(0.3f, 0.3f, crawl.Size.z), orange, "service pipe run", GreyboxKind.Fixture);

            // Midships: the working section's own dressing, pickups and consoles.
            Transform holdT = hold.Built, breachT = breach.Built, lowerT = lowerBay.Built;
            Greybox.Lamp(breachT, new Vector3(14f, 6f, 3f), 40f, 220f, new Color(1f, 0.97f, 0.9f)).name = "Sunlight";
            Greybox.Box("Crate A", holdT, new Vector3(-7f, -6.5f, -5f), new Vector3(3f, 3f, 3f), grey);
            Greybox.Box("Crate B", holdT, new Vector3(-3.8f, -6.5f, -5.5f), new Vector3(3f, 3f, 3f), grey, new Vector3(0f, 20f, 0f));
            Greybox.Box("Crate C", holdT, new Vector3(-5.5f, -3.5f, -5.5f), new Vector3(3f, 3f, 3f), grey, new Vector3(0f, -12f, 0f));
            Greybox.Box("Crate D", holdT, new Vector3(6f, -6.5f, 6f), new Vector3(3f, 3f, 3f), grey, new Vector3(0f, 35f, 0f));
            Greybox.Box("Crate E", holdT, new Vector3(4f, 1f, -3f), new Vector3(3f, 3f, 3f), grey, new Vector3(25f, 10f, 15f)); // adrift
            Greybox.Box("Gantry low", holdT, new Vector3(0f, -2.5f, 6f), new Vector3(26f, 0.4f, 0.4f), orange);
            Greybox.Box("Gantry high", holdT, new Vector3(0f, 4f, -5f), new Vector3(26f, 0.4f, 0.4f), orange);
            Greybox.Box("Gantry post", holdT, new Vector3(-3f, 0f, 6f), new Vector3(0.4f, 16f, 0.4f), orange);
            Greybox.Box("Wreckage 1", breachT, new Vector3(4f, 1f, -2f), new Vector3(0.5f, 0.5f, 7f), orange, new Vector3(10f, 30f, 0f));
            Greybox.Box("Wreckage 2", breachT, new Vector3(6f, -2f, 3f), new Vector3(5f, 0.4f, 3f), hull, new Vector3(20f, 40f, 15f));
            Greybox.Box("Lower crate", lowerT, new Vector3(-3f, -1.5f, 3f), new Vector3(3f, 3f, 3f), grey, new Vector3(0f, 15f, 0f));

            var cellPickup = Pickup("Power cell", holdT, new Vector3(-7f, -4.3f, -5f), powerCell, pickedUp, yellow);
            var scrapLower = Pickup("Scrap 1", lowerT, new Vector3(-3f, 0.7f, 3f), scrap, pickedUp, yellow);
            var scrapBreach = Pickup("Scrap 2", breachT, new Vector3(-3.5f, 0.5f, 1f), scrap, pickedUp, yellow);

            // Placeholder wayfinding, until the ship has guide lights and signs: a HUD marker that leads
            // stop by stop to the current objective, and a line saying where you are.
            RouteStop Stop(string label, float x, float y, float z) => new RouteStop { label = label, position = new Vector3(x, y, z) };
            // A stop at something to take: the marker stays on it until it has been taken.
            RouteStop Take(string label, GameObject pickup) => new RouteStop { label = label, position = pickup.transform.position, until = pickup };
            QuestRoute Route(Quest quest, params RouteStop[] stops) => new QuestRoute { quest = quest, stops = stops };
            float pocket8 = keel[8].Centre.z, pocket10 = keel[10].Centre.z, pocketQ = keelQ1.Centre.z, liftZ = liftB.Centre.z;
            systems.AddComponent<RouteGuide>().SetRoutes(runner, new[]
            {
                Route(campaign[0], Stop("KEEL", 0f, 0f, revival.Centre.z), Stop("AIR POCKET", 0f, 0f, pocket8), Stop("AIR POCKET", 0f, 0f, pocket10),
                    Stop("AIR POCKET", 0f, 0f, pocketQ), Stop("LIFT: GO UP", 0f, 0f, liftZ), Stop("TOP OF LIFT", 0f, 33.5f, liftZ),
                    Stop("BRIDGE", 0f, 33.5f, bridge.Min.z + 3f)),
                Route(campaign[1], Stop("COMMAND CRYO", commandCryo.Centre.x, 33.5f, commandCryo.Centre.z)),
                Route(campaign[2], Stop("HELM", 0f, 33f, bridge.Max.z - 3f)),
                Route(campaign[3], Stop("LIFT: GO DOWN", 0f, 33.5f, liftZ), Stop("BOTTOM OF LIFT", 0f, 0f, liftZ),
                    Stop("OPERATIONS", 0f, 0f, operations.Min.z + 2f), Stop("SCHEMATIC TABLE", 0f, -1.5f, operations.Centre.z)),
                Route(campaign[4], Stop("AIR POCKET", 0f, 0f, pocketQ), Stop("AIR POCKET", 0f, 0f, pocket10), Stop("AIR POCKET", 0f, 0f, pocket8),
                    Stop("MIDSHIPS HOLD", 0f, 0f, hold.Centre.z), Take("POWER CELL", cellPickup)),
                Route(campaign[5], Stop("AUX REACTOR", 0f, 0f, auxReactor.Centre.z), Stop("REACTOR CONSOLE", -17.4f, -2.3f, -8f)),
                Route(campaign[6], Stop("LIFT: GO DOWN", -3.5f, 0f, shaftM.Centre.z), Take("SCRAP 1 OF 2", scrapLower),
                    Stop("CROSS PASSAGE", 0f, 0f, pass6S.Centre.z), Take("SCRAP 2 OF 2", scrapBreach), Stop("FABRICATOR", 44.4f, -2.3f, 12.5f)),
                Route(campaign[7], Stop("LIFE SUPPORT", 0f, 0f, lifeSupport.Centre.z), Stop("LIFE SUPPORT CONSOLE", -17.4f, -2.3f, 12.5f)),
            });
            var places = new List<ShipPlace>();
            foreach (var room in _rooms)
                places.Add(new ShipPlace { name = (room.Label ?? room.Name.ToUpperInvariant()).Replace("\n", " "), centre = room.Centre, size = room.Size });
            systems.AddComponent<LocationReadout>().SetPlaces(places, new[]
            {
                new DeckLevel { name = "LOWER DECK", floor = -1000f }, new DeckLevel { name = "UNDER DECK", floor = LowerCeiling - 0.1f },
                new DeckLevel { name = "MAIN DECK", floor = Deck - 0.6f }, new DeckLevel { name = "MID LEVEL", floor = 3.5f },
                new DeckLevel { name = "UPPER DECK", floor = UpperFloor - 1f }, new DeckLevel { name = "TOWER DECK", floor = T0 - 1f },
            });

            foreach (float x in new[] { -3f, 3f })
                foreach (float z in new[] { -5.5f, 5.5f })
                    OnFloor("Revival pod", revival, x, z, new Vector3(2.6f, 1.2f, 1.2f), white, "emergency revival pod", GreyboxKind.Fixture);
            for (int i = 0; i < 4; i++)
                OnFloor("Recovery bed " + (i + 1), revivalMed, -4.5f + i * 3f, 5.8f, new Vector3(1.2f, 0.9f, 2.4f), pale, "post-revival recovery bed", GreyboxKind.Fixture);
            OnFloor("Thaw cradle", revivalMed, 3f, -4.5f, new Vector3(3f, 1.2f, 1.4f), blue, "thaw cradle for a pod brought from the banks", GreyboxKind.Fixture);
            Console("Revival med console", revivalMed, 6.4f, -3f, 3f, white, "revival medical console");
            Console("Cryo monitoring console", cryoMonitor, 0f, -5.9f, 6f, white, "cryo monitoring console");
            for (int i = -1; i <= 1; i++)
                OnFloor("Breaker cabinet " + (i + 2), midSwitchroom, -6.3f, i * 3.5f, new Vector3(1f, 4f, 2.5f), grey, "breaker cabinet", GreyboxKind.Fixture);
            for (int i = 0; i < 4; i++)
                OnFloor("Parts shelf " + (i + 1), partsStore, -6f + i * 5f, 2f, new Vector3(1f, 4f, 8f), grey, "storage shelving", GreyboxKind.Fixture);
            OnFloor("Filter crates", filterStore, -2f, 3f, new Vector3(3f, 3f, 5f), grey, "spare filter crates");
            OnFloor("Lift winch", liftMachinery, 0f, 2f, new Vector3(2f, 2f, 3f), orange, "lift winch");

            var reactorConsole = Console("Reactor console", auxReactor, -6.4f, 0f, 1.4f, white, "auxiliary reactor console");
            Set(reactorConsole.AddComponent<InstallPoint>(),
                ("requiredItem", powerCell), ("system", (int)ShipSystemId.Reactor), ("host", host), ("installed", systemRestored));

            var fabricator = Console("Fabricator", workshop, 6.4f, 0f, 1.4f, white, "fabricator");
            Set(fabricator.AddComponent<FabricatorPoint>(),
                ("recipe", Asset<FabricationRecipe>("Recipes/Recipe_AirFilter.asset")), ("host", host),
                ("powerDemand", 0f), ("powerThreshold", 0.75f));

            var lifeSupportConsole = Console("Life support console", lifeSupport, -6.4f, 0f, 1.4f, white, "backup life support console");
            Set(lifeSupportConsole.AddComponent<InstallPoint>(),
                ("requiredItem", airFilter), ("system", (int)ShipSystemId.LifeSupport), ("host", host), ("installed", systemRestored));

            // --- The player: the zero-g rig plus hands (inventory + interaction) ---
            var player = Greybox.Player(revival.Centre, out var camera); // you wake in the emergency revival bay
            Set(player.AddComponent<PlayerInventory>(), ("itemPickedUp", pickedUp), ("inventoryChanged", inventoryChanged));
            var interactor = player.AddComponent<PlayerInteractor>();
            Set(interactor, ("playerCamera", camera), ("reach", 3f), ("interactAction", Greybox.Action("Interact")), ("host", host));
            Set(player.AddComponent<InteractionPromptHud>(), ("interactor", interactor));

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SalvageRunSceneBuilder] Built " + ScenePath); BuildStamp = "X1796494661617";
        }

        internal const uint DefaultLayer = 1u, HullLayer = 2u; // rendering layers: lamps light Default, the sun lights Hull

        /// Sunlight that falls only on the hull's rendering layer.
        internal static void HullSun()
        {
            OnlyHull(HullLight("Sun (hull only)", 1.4f, new Color(1f, 0.96f, 0.9f), new Vector3(38f, 140f, 0f), "the local star"));
            OnlyHull(HullLight("Starlight fill (hull only)", 0.3f, new Color(0.6f, 0.7f, 1f), new Vector3(-25f, -50f, 0f), "starlight, so the dark side isn't black"));
        }

        static void OnlyHull(Light sun)
        {
            var dataType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
            if (dataType == null) { Debug.LogError("[SalvageRunSceneBuilder] URP light data type not found; the sun will light everything."); return; }
            var data = sun.GetComponent(dataType);
            if (data == null) data = sun.gameObject.AddComponent(dataType);
            var so = new SerializedObject(data);
            var mask = so.FindProperty("m_RenderingLayersMask");
            var bits = mask != null ? mask.FindPropertyRelative("m_Bits") : null;
            if (bits == null) { Debug.LogError("[SalvageRunSceneBuilder] URP light rendering-layer field not found; the sun will light everything."); return; }
            bits.uintValue = HullLayer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Light HullLight(string name, float intensity, Color colour, Vector3 euler, string standsFor)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(euler);
            Greybox.Mark(light, GreyboxKind.Light, standsFor);
            return light;
        }

        const float TrunkLow = -6.5f, TrunkHigh = -4f; // the crawl spaces under the main deck
        const float UpperFloor = 22f;                  // the midbody's upper deck, above the tall halls
        const float LowerFloor = -34f, LowerCeiling = -7.5f; // the midbody's lower deck, under the crawl spaces

        static string SideName(float side) => side > 0f ? " starboard" : " port";

        /// Where a lift core starts along the ship in a midbody bay on this side (NaN: none there).
        static float LiftAt(int bay, float side)
            => (bay == 0 || bay == 11) && side > 0f ? BayAft(bay) + 5f : bay == 6 && side < 0f ? BayAft(6) + 20f : float.NaN;

        /// A lift core: a shaft against the keel from the lower deck to the upper deck.
        static RoomSpec LiftCore(string name, float side, int bay)
            => Side(name, side, 4f, 8f, LowerFloor, UpperFloor + 4f, LiftAt(bay, side), LiftAt(bay, side) + 4f, _passageMat, "LIFT");

        /// A compartment filling one side of a midbody bay from the keel outboard, on a deck other than the
        /// main one. Where a lift core stands in the bay it is built as the parts fore and aft of the core.
        static List<RoomSpec> BaySide(string name, float side, float outboard, float y0, float y1, int bay, Material mat, string label,
            RoomSpec keel, bool unlit = false)
        {
            float aft = BayAft(bay), fore = BayFore(bay), lift = LiftAt(bay, side);
            var spans = new List<(float z0, float z1)>();
            if (float.IsNaN(lift)) spans.Add((aft, fore));
            else
            {
                if (lift - 1f - aft >= 6f) spans.Add((aft, lift - 1f));
                if (fore - (lift + 5f) >= 6f) spans.Add((lift + 5f, fore));
            }
            var rooms = new List<RoomSpec>();
            foreach (var (z0, z1) in spans)
            {
                var room = Side(name + (spans.Count > 1 ? " " + (char)('a' + rooms.Count) : ""), side, 4f, outboard, y0, y1, z0, z1, mat, label);
                if (unlit) room.Unlit();
                if (keel != null) Connect(keel, room, 4f, 4f);
                rooms.Add(room);
            }
            return rooms;
        }
        public static string FitReport = "";
        static readonly List<ShipHull.Opening> _hullOpenings = new List<ShipHull.Opening>();
        static RoomSpec _trunk, _wingPort, _wingStarboard;
        static Material _passageMat, _airlockMat;
        static int _airlocks;

        /// The midbody is twelve bays, one between each pair of hull frames.
        static float BayAft(int k) => k == 0 ? -207f : -207.5f + 35f * k;
        static float BayFore(int k) => k == 11 ? 211f : -173.5f + 35f * k;

        /// A compartment on one side of the keel (side -1 port, +1 starboard), from inboard to outboard.
        static RoomSpec Side(string name, float side, float inboard, float outboard, float y0, float y1, float z0, float z1,
            Material mat, string label, ZoneId? zone = null)
            => side > 0f ? Span(name, inboard, outboard, y0, y1, z0, z1, mat, label, zone)
                         : Span(name, -outboard, -inboard, y0, y1, z0, z1, mat, label, zone);

        /// A cross passage from the keel out to the hull (whose flush half-width is given), four metres
        /// along the ship from z0; optionally ending in an airlock with a door through the hull.
        static RoomSpec Passage(string name, RoomSpec keel, float side, float z0, float halfWidth, bool airlock, string label, ZoneId? zone = null)
        {
            var passage = Side(name, side, 4f, airlock ? halfWidth - 6f : halfWidth, Deck, 1f, z0, z0 + 4f, _passageMat, label, zone);
            Connect(keel, passage);
            if (airlock)
            {
                var chamber = Side("Airlock " + _airlocks, side, halfWidth - 5f, halfWidth, Deck, 1f, z0, z0 + 4f, _airlockMat, "AIRLOCK " + _airlocks);
                _airlocks++;
                Connect(passage, chamber);
                HullDoor(chamber, z0 + 0.5f, z0 + 3.5f, Deck, 0f);
                _lastAirlock = chamber;
            }
            return passage;
        }

        static RoomSpec _lastAirlock;

        /// A cross passage at the aft edge of a midbody bay, with a crawlway under it joining the service
        /// trunk to that side's wing crawlway, and hatches down from the passage and its airlock.
        static RoomSpec MidPassage(string name, RoomSpec keel, float side, int bay, bool airlock, string label, ZoneId? zone = null)
        {
            float z0 = BayAft(bay);
            var passage = Passage(name, keel, side, z0, 62f, airlock, label, zone);
            var wing = side > 0f ? _wingStarboard : _wingPort;
            var crawl = Side(name + " crawlway", side, 3f, 58.5f, TrunkLow, TrunkHigh, z0, z0 + 4f, _passageMat, "CRAWLWAY");
            Connect(_trunk, crawl, 2f, 2f);
            Connect(crawl, wing, 2f, 2f);
            Connect(passage, crawl, 1.5f, 1.5f);
            if (airlock) Connect(_lastAirlock, wing, 1.5f, 1.5f);
            return passage;
        }

        /// One of the four cryo sites: a bank of pods filling most of a bay on one side, with its revival
        /// ward outboard against the hull.
        static void CryoSite(string letter, RoomSpec keel, float side, List<RoomSpec> banks, List<RoomSpec> wards, Material bankMat, Material wardMat)
        {
            var bank = Side("Cryo bank " + letter, side, 4f, 48f, Deck, 18f, keel.Min.z, keel.Max.z, bankMat, "CRYO BANK " + letter + " · 1,500");
            var ward = Side("Revival ward " + letter, side, 49f, 62f, Deck, 3f, keel.Min.z, keel.Max.z, wardMat, "REVIVAL WARD " + letter);
            Connect(keel, bank, 4f, 4f);
            Connect(bank, ward, 4f, 3f);
            banks.Add(bank);
            wards.Add(ward);
        }

        /// An opening through a compartment's outboard wall and the hull beyond it, given in ship coordinates.
        static void HullDoor(RoomSpec room, float zMin, float zMax, float yMin, float yMax)
        {
            bool port = room.Centre.x < 0f;
            room.Openings.Add(new Opening(port ? Face.NegX : Face.PosX, zMax - zMin, yMax - yMin,
                (zMin + zMax) / 2f - room.Centre.z, (yMin + yMax) / 2f - room.Centre.y));
            _hullOpenings.Add(new ShipHull.Opening(port, zMin, zMax, yMin, yMax));
        }

        /// Checks the layout against the hull and against itself: every compartment (with its walls) inside
        /// the hull's inner face, and no two compartments sharing space.
        static string CheckFit()
        {
            var problems = new List<string>();
            var wall = Vector3.one * Greybox.Wall;
            const float eps = 0.01f;
            for (int i = 0; i < _rooms.Count; i++)
            {
                Vector3 aMin = _rooms[i].Min - wall, aMax = _rooms[i].Max + wall;
                if (!ShipHull.Holds(aMin, aMax)) problems.Add(_rooms[i].Name + " pokes through the hull");
                for (int j = i + 1; j < _rooms.Count; j++)
                {
                    Vector3 bMin = _rooms[j].Min - wall, bMax = _rooms[j].Max + wall;
                    if (aMin.x < bMax.x - eps && bMin.x < aMax.x - eps && aMin.y < bMax.y - eps && bMin.y < aMax.y - eps
                        && aMin.z < bMax.z - eps && bMin.z < aMax.z - eps)
                        problems.Add(_rooms[i].Name + " overlaps " + _rooms[j].Name);
                }
            }
            string result = problems.Count == 0
                ? _rooms.Count + " compartments: all inside the hull, none overlapping"
                : problems.Count + " layout problems: " + string.Join("; ", problems);
            if (problems.Count > 0) Debug.LogWarning("[SalvageRunSceneBuilder] " + result); else Debug.Log("[SalvageRunSceneBuilder] " + result);
            return result;
        }

        static Transform _world, _section;
        static ShipSimulationHost _host;
        static readonly List<RoomSpec> _rooms = new List<RoomSpec>();

        /// One compartment, described by the corners of its interior, before it is built.
        sealed class RoomSpec
        {
            public string Name, Label;
            public Vector3 Min, Max;
            public Material Mat;
            public ZoneId? Zone;      // null = not wired to the sim: no air
            public bool Breached;     // open to space: no lamps, red label
            public Transform Parent, Built;
            public readonly List<Opening> Openings = new List<Opening>();
            public Vector3 Centre => (Min + Max) / 2f;
            public Vector3 Size => Max - Min;
            public bool Dark;         // no lamps of its own: tanks and ducts
            public RoomSpec Breach() { Breached = true; return this; }
            public bool HasAir;       // an air pocket: always breathable, lit, not wired to the sim
            public RoomSpec Unlit() { Dark = true; return this; }
            public RoomSpec Pocket() { HasAir = true; return this; }
        }

        static void Section(string name)
        {
            _section = new GameObject(name).transform;
            _section.SetParent(_world, false);
        }

        static RoomSpec Span(string name, float x0, float x1, float y0, float y1, float z0, float z1,
            Material mat, string label, ZoneId? zone = null)
        {
            var room = new RoomSpec
            {
                Name = name, Label = label, Mat = mat, Zone = zone, Parent = _section,
                Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1),
            };
            _rooms.Add(room);
            return room;
        }

        /// Cuts a doorway between two compartments that share a bulkhead (interiors exactly two wall
        /// thicknesses apart on one axis, overlapping on the other two). Anything else is a layout mistake.
        static void Connect(RoomSpec a, RoomSpec b, float width = 3f, float height = 3f)
        {
            for (int k = 0; k < 3; k++)
            {
                RoomSpec lo, hi;
                if (Mathf.Abs(b.Min[k] - a.Max[k] - 2f * Greybox.Wall) < 0.01f) { lo = a; hi = b; }
                else if (Mathf.Abs(a.Min[k] - b.Max[k] - 2f * Greybox.Wall) < 0.01f) { lo = b; hi = a; }
                else continue;
                // In-plane axes, matching Opening: X walls (z, y), Y walls (x, z), Z walls (x, y).
                int u = k == 0 ? 2 : 0, v = k == 1 ? 2 : 1;
                Vector3 oMin = Vector3.Max(a.Min, b.Min), oMax = Vector3.Min(a.Max, b.Max);
                float ou = oMax[u] - oMin[u], ov = oMax[v] - oMin[v];
                if (ou < 1.5f || ov < 1.5f) continue;
                float w = Mathf.Min(width, ou - 0.5f), h = Mathf.Min(height, ov - 0.5f);
                // Doors in side walls sit on the floor (of whichever room's floor is higher), so the deck can
                // be walked; hatches in floors and ceilings are centred.
                float cu = (oMin[u] + oMax[u]) / 2f, cv = k == 1 ? (oMin[v] + oMax[v]) / 2f : oMin[v] + h / 2f;
                lo.Openings.Add(new Opening((Face)(k * 2 + 1), w, h, cu - lo.Centre[u], cv - lo.Centre[v]));
                hi.Openings.Add(new Opening((Face)(k * 2), w, h, cu - hi.Centre[u], cv - hi.Centre[v]));
                return;
            }
            throw new System.InvalidOperationException($"{a.Name} and {b.Name} don't share a bulkhead; can't connect them.");
        }

        /// Builds every compartment declared so far: walls and doorways, lamps, a label, and (if it belongs
        /// to an atmosphere zone) air that follows the ship sim. Compartments with no zone get dim red
        /// emergency lamps; breached ones get none.
        static void BuildRooms()
        {
            var warm = new Color(1f, 0.93f, 0.8f);
            var emergency = new Color(1f, 0.12f, 0.08f);
            foreach (var spec in _rooms)
            {
                Vector3 size = spec.Size;
                var room = Greybox.Compartment(spec.Name, spec.Parent, spec.Centre, size, spec.Mat, spec.Openings.ToArray());
                spec.Built = room;

                var lamps = new List<Object>();
                if (!spec.Breached && !spec.Dark)
                {
                    int axis = size.x >= size.y && size.x >= size.z ? 0 : size.z >= size.y ? 2 : 1;
                    float length = size[axis], widest = Mathf.Max(size.x, size.y, size.z);
                    float narrow = Mathf.Min(size[(axis + 1) % 3], size[(axis + 2) % 3]);
                    int count = Mathf.Clamp(Mathf.RoundToInt(length / 14f), 1, 4);
                    float intensity = widest <= 16f ? (narrow <= 4.5f ? 4f : 8f) : widest <= 30f ? 45f : 120f;
                    float range = Mathf.Min(length / count * 0.8f + narrow * 0.5f + 4f, 45f);
                    float lift = axis == 1 ? 0f : Mathf.Min(1.5f, size.y / 2f - 0.5f);
                    for (int i = 0; i < count; i++)
                    {
                        var p = new Vector3(0f, lift, 0f);
                        p[axis] = -length / 2f + length * (i + 0.5f) / count;
                        lamps.Add(spec.Zone.HasValue || spec.HasAir
                            ? Greybox.Lamp(room, p, range, intensity, warm)
                            : Greybox.Lamp(room, p, range, intensity * 0.25f, emergency));
                    }
                }

                if (spec.Zone.HasValue)
                {
                    var air = Greybox.Air(room, size);
                    var link = air.AddComponent<ZoneAtmosphere>();
                    Set(link, ("host", _host), ("zone", (int)spec.Zone.Value));
                    SetArray(link, "lamps", lamps);
                }
                else if (spec.HasAir) Greybox.Air(room, size);
                if (spec.Label != null)
                {
                    bool big = Mathf.Min(size.x, size.z) > 20f; // a hall, not a long corridor
                    var colour = spec.Breached ? new Color(1f, 0.35f, 0.3f) : spec.Zone.HasValue || spec.HasAir ? Color.white : new Color(0.6f, 0.75f, 0.9f);
                    Greybox.Label(spec.Label, room, new Vector3(0f, size.y / 2f - 0.8f, 0f), big ? 0.3f : 0.12f, colour, big ? 140f : 60f,
                        size / 2f + new Vector3(4f, 1f, 4f)); // read it from inside, or from just outside its door
                }
            }
        }

        /// A placeholder object inside a compartment, positioned relative to its centre.
        static void Prop(string name, RoomSpec room, Vector3 localPosition, Vector3 size, Material mat, string standsFor,
            GreyboxKind kind = GreyboxKind.Prop, Vector3 euler = default)
            => Greybox.Box(name, room.Built, localPosition, size, mat, euler, kind, standsFor);

        /// A placeholder standing on a compartment's floor (plus an optional lift), at x and z from its centre.
        static GameObject OnFloor(string name, RoomSpec room, float x, float z, Vector3 size, Material mat, string standsFor,
            GreyboxKind kind = GreyboxKind.Prop, float lift = 0f)
            => Greybox.Box(name, room.Built, new Vector3(x, -room.Size.y / 2f + size.y / 2f + lift, z), size, mat, default, kind, standsFor);

        /// A console against a wall: thin toward whichever wall (port/starboard or fore/aft) it is nearest.
        static GameObject Console(string name, RoomSpec room, float x, float z, float length, Material mat, string standsFor)
        {
            bool onSideWall = room.Size.x / 2f - Mathf.Abs(x) < room.Size.z / 2f - Mathf.Abs(z);
            var size = onSideWall ? new Vector3(0.6f, 1.4f, length) : new Vector3(length, 1.4f, 0.6f);
            return OnFloor(name, room, x, z, size, mat, standsFor, GreyboxKind.Fixture);
        }

        /// Announces a story beat the first time the player enters a compartment.
        static void BeatOnEnter(RoomSpec room, StoryBeat beat, ScriptableEventStoryBeat channel)
        {
            var go = new GameObject("Story beat: " + beat.name) { layer = 2 }; // Ignore Raycast: it must not block the hands
            go.transform.SetParent(room.Built, false);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = room.Size - Vector3.one;
            Set(go.AddComponent<StoryBeatTrigger>(), ("beat", beat), ("reached", channel));
        }

        /// Loads an asset under Data, creating it (and its folder) if it isn't there yet.
        static T Ensure<T>(string pathUnderData) where T : ScriptableObject
        {
            string path = Data + pathUnderData;
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), System.IO.Path.GetFileName(folder));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static GameObject Pickup(string name, Transform parent, Vector3 position, ItemDefinition item,
            ScriptableEventItemDefinition channel, Material mat)
        {
            var go = Greybox.Box(name, parent, position, Vector3.one * 0.45f, mat, new Vector3(20f, 35f, 10f));
            go.isStatic = false; // it is destroyed when taken
            Set(go.AddComponent<PickupPoint>(), ("item", item), ("pickedUp", channel));
            return go;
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
