# Reactor Model Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Bring the Reactor up to the cooling standard — an engine-free `ReactorModel` adding a player **output setpoint** (power↔heat tension feeding the existing `ThermalModel`) and a **meltdown** (sustained max temp → reactor trips offline), integrated opt-in.

**Architecture:** Pure-C# `ReactorModel` in `Ship.Systems` owns the setpoint + meltdown timer; `ShipSimulation` composes it as a trailing **opt-in** param (null → today's behavior). Game-layer SO + host + bench are thin seams. This is sub-project A of the Reactor+LifeSupport spec; Life Support is a separate later plan.

**Tech Stack:** Unity 6 (6000.4.2f1), C# (~9), Unity Test Framework (EditMode/NUnit), driven through MCP for Unity.

## Global Constraints

- Engine-free game logic in `Ship.Systems` (no `UnityEngine`); MonoBehaviours are thin seams.
- The model is the priority unit-test target; seams verified by compile + the live bench.
- **Opt-in:** with `reactorModel == null`, `ShipSimulation.Tick` is byte-for-byte identical to today (setpoint effectively 1, no meltdown, no trip). The existing 48 EditMode tests MUST stay green.
- New serialized fields default to current behavior (`enableReactorModel` defaults false → other scenes unchanged).
- `OutputSetpoint`, `MeltdownProgress` in `[0..1]`; setpoint clamped to `[idleFloor, 1]`.
- Meltdown is **terminal for the reactor**: once `HasMeltedDown`, `ShipSimulation` trips the reactor every tick (Condition stays 0) — it cannot be repaired back. The downstream power-loss cascade IS the catastrophe (no special soul-kill).
- After any script create/edit, check `read_console` for a clean compile; poll `editor_state.isCompiling` for domain-reload completion. Paths under `Assets/`, forward slashes. Commit `.meta` files.
- One Unity instance: `SpaceSurvivalUnity@11e642b7`. Run EditMode tests via `run_tests` (poll `get_test_job`).

---

## File Structure

**New (`Ship.Systems`):**
- `Assets/_Project/Systems/ReactorModel.cs`
- `Assets/_Project/Systems/Tests/ReactorModelTests.cs`
- `Assets/_Project/Systems/Tests/ShipSimulationReactorTests.cs`

**Modified (`Ship.Systems`):**
- `Assets/_Project/Systems/ShipSimulation.cs` — opt-in `reactorModel`: setpoint in the output calc + meltdown trip.

**New (`Ship.Game`):**
- `Assets/_Project/Game/ReactorDefinition.cs` — SO tuning for `ReactorModel`.

**Modified (`Ship.Game`):**
- `Assets/_Project/Game/ShipSimulationHost.cs` — `enableReactorModel` + `reactorDef` + pass-throughs + construction.
- `Assets/_Project/Game/SystemsTestBench.cs` — reactor setpoint control + meltdown readout.

**New assets / scene wiring (Task 4):**
- `Assets/_Project/Data/ReactorModelTuning.asset` (+meta) — `ReactorDefinition`.
- Enable the reactor model on `SystemsTest.unity` + `TestLevel.unity`.

---

## Task 1: `ReactorModel` (engine-free)

TDD; the priority test target.

**Files:**
- Create: `Assets/_Project/Systems/ReactorModel.cs`
- Test: `Assets/_Project/Systems/Tests/ReactorModelTests.cs`

**Interfaces:**
- Produces: `Ship.Systems.ReactorModel` — `sealed class`. Ctor `(float idleFloor, float meltdownTemp, float meltdownSeconds)`. Props: `float OutputSetpoint {get;set}` (clamped `[idleFloor,1]`, default 1), `float MeltdownProgress {get}`, `bool IsCritical {get}`, `bool HasMeltedDown {get}`. Method `void Tick(float reactorTemp, float dt)`.

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/ReactorModelTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ReactorModelTests
    {
        static ReactorModel Make(float meltdownSeconds = 1f) => new ReactorModel(0.1f, 0.95f, meltdownSeconds);

        [Test]
        public void OutputSetpoint_defaults_to_one_and_clamps_to_idle_floor_and_one()
        {
            var m = Make();
            Assert.AreEqual(1f, m.OutputSetpoint, 1e-4);
            m.OutputSetpoint = 2f;
            Assert.AreEqual(1f, m.OutputSetpoint, 1e-4);
            m.OutputSetpoint = -1f;
            Assert.AreEqual(0.1f, m.OutputSetpoint, 1e-4); // idleFloor
        }

        [Test]
        public void Meltdown_accrues_only_at_or_above_temp_and_fires_at_seconds()
        {
            var m = Make(1f); // 1s of >= 0.95 temp -> meltdown
            m.Tick(0.9f, 0.5f); // below threshold
            Assert.IsFalse(m.IsCritical);
            Assert.AreEqual(0f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
            m.Tick(0.95f, 0.5f); // at threshold
            Assert.IsTrue(m.IsCritical);
            Assert.AreEqual(0.5f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
            m.Tick(0.95f, 0.5f); // reaches 1.0s
            Assert.IsTrue(m.HasMeltedDown);
        }

        [Test]
        public void Meltdown_timer_resets_when_temp_drops()
        {
            var m = Make(2f);
            m.Tick(1f, 1f);
            Assert.Greater(m.MeltdownProgress, 0f);
            m.Tick(0.5f, 1f); // cooled below threshold before meltdown
            Assert.AreEqual(0f, m.MeltdownProgress, 1e-4);
            Assert.IsFalse(m.HasMeltedDown);
        }

        [Test]
        public void HasMeltedDown_is_latched()
        {
            var m = Make(1f);
            m.Tick(1f, 1f);
            Assert.IsTrue(m.HasMeltedDown);
            m.Tick(0f, 1f); // temp drops, but meltdown is permanent
            Assert.IsTrue(m.HasMeltedDown);
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests via MCP `run_tests`. Expected: FAIL — `ReactorModel` does not exist (compile error in the test asmdef).

- [ ] **Step 3: Implement `ReactorModel.cs`**

```csharp
namespace Ship.Systems
{
    /// Reactor behaviour on top of the generic ShipSystem: a player output setpoint
    /// (higher = more power AND more heat, feeding ThermalModel) and a meltdown that
    /// latches when reactor temp stays at/above meltdownTemp for meltdownSeconds.
    /// No Unity dependency.
    public sealed class ReactorModel
    {
        readonly float _idleFloor;
        readonly float _meltdownTemp;
        readonly float _meltdownSeconds;
        float _meltdownTimer;

        float _outputSetpoint = 1f;
        public float OutputSetpoint { get => _outputSetpoint; set => _outputSetpoint = Clamp(value, _idleFloor, 1f); }

        public float MeltdownProgress { get; private set; }
        public bool IsCritical { get; private set; }
        public bool HasMeltedDown { get; private set; }

        public ReactorModel(float idleFloor, float meltdownTemp, float meltdownSeconds)
        {
            _idleFloor = idleFloor;
            _meltdownTemp = meltdownTemp;
            _meltdownSeconds = meltdownSeconds;
        }

        public void Tick(float reactorTemp, float dt)
        {
            IsCritical = reactorTemp >= _meltdownTemp;
            if (IsCritical)
            {
                _meltdownTimer += dt;
                if (_meltdownTimer >= _meltdownSeconds) HasMeltedDown = true;
            }
            else _meltdownTimer = 0f;

            MeltdownProgress = _meltdownSeconds <= 0f
                ? (IsCritical ? 1f : 0f)
                : Clamp01(_meltdownTimer / _meltdownSeconds);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests. Expected: all `ReactorModelTests` PASS; total 48 + 4 = 52.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ReactorModel.cs Assets/_Project/Systems/Tests/ReactorModelTests.cs
git commit -m "feat(sim): ReactorModel — output setpoint + latching meltdown (4 tests)"
```

---

## Task 2: `ShipSimulation` reactor integration (opt-in)

Setpoint scales output (more power + more heat); meltdown trips the reactor. Off by default → existing tests untouched.

**Files:**
- Modify: `Assets/_Project/Systems/ShipSimulation.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationReactorTests.cs` (new)

**Interfaces:**
- Consumes: `ReactorModel`, `ThermalModel`, `ShipSystem.Trip()`/`UngatedOutput`.
- Produces: `ShipSimulation` ctor gains a trailing optional param `ReactorModel reactorModel = null` (after `thermal`). New members: `bool HasReactorModel`, `float MeltdownProgress`, `bool HasReactorMeltedDown`, `float OutputSetpoint {get;set}`.

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/ShipSimulationReactorTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationReactorTests
    {
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f), 1f);
        static ThermalModel Thermal() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);
        static CryoBay Bay() => new CryoBay(50, 0.3f, 2f);

        static ShipSimulation Sim(ReactorModel rm, ThermalModel th = null) =>
            new ShipSimulation(Reactor(), Life(), Bay(), null, 0f, 1f,
                cooling: null, thermal: th, reactorModel: rm);

        [Test]
        public void Higher_setpoint_makes_more_power_and_more_heat()
        {
            var hi = Sim(new ReactorModel(0.1f, 0.95f, 10f), Thermal());
            var lo = Sim(new ReactorModel(0.1f, 0.95f, 10f), Thermal());
            hi.OutputSetpoint = 1.0f;
            lo.OutputSetpoint = 0.3f;
            hi.Tick(0.1f); lo.Tick(0.1f);
            Assert.Greater(hi.Power, lo.Power);             // 100 vs 30
            Assert.Greater(hi.ReactorTemp, lo.ReactorTemp); // more output -> more heat
        }

        [Test]
        public void Sustained_overheat_melts_down_and_trips_reactor()
        {
            // no cooling -> reactor pins hot; small meltdownSeconds
            var sim = Sim(new ReactorModel(0.1f, 0.95f, 0.5f), Thermal());
            sim.OutputSetpoint = 1.0f;
            for (int i = 0; i < 200; i++) sim.Tick(0.1f);
            Assert.IsTrue(sim.HasReactorMeltedDown);
            Assert.AreEqual(0f, sim.Power, 1e-3); // reactor tripped -> no power
        }

        [Test]
        public void Without_reactor_model_power_is_full_and_no_meltdown()
        {
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f); // no reactorModel
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasReactorModel);
            Assert.IsFalse(sim.HasReactorMeltedDown);
            Assert.AreEqual(100f, sim.Power, 1e-3);
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests. Expected: FAIL — `ShipSimulation` has no `reactorModel` param / reactor members (compile error).

- [ ] **Step 3: Modify `ShipSimulation.cs`**

Add the field next to `_thermal`:
```csharp
        readonly ReactorModel _reactorModel;
```

Add the trailing ctor param (after `ThermalModel thermal = null`) and store it. Change the signature + assignment:
```csharp
            ShipSystem cooling = null, ThermalModel thermal = null, ReactorModel reactorModel = null)
```
and in the body, after `_thermal = thermal;`:
```csharp
            _reactorModel = reactorModel;
```

Add readouts (next to the other thermal readouts):
```csharp
        public bool HasReactorModel => _reactorModel != null;
        public float MeltdownProgress => _reactorModel != null ? _reactorModel.MeltdownProgress : 0f;
        public bool HasReactorMeltedDown => _reactorModel != null && _reactorModel.HasMeltedDown;
        public float OutputSetpoint
        {
            get => _reactorModel != null ? _reactorModel.OutputSetpoint : 1f;
            set { if (_reactorModel != null) _reactorModel.OutputSetpoint = value; }
        }
```

In `Tick`, change the output calc to apply the setpoint. Replace:
```csharp
            float throttle = _thermal != null ? _thermal.ReactorThrottle : 1f;
            float effectiveReactorOutput = Reactor.UngatedOutput * throttle;
            Power = effectiveReactorOutput;
```
with:
```csharp
            float setpoint = _reactorModel != null ? _reactorModel.OutputSetpoint : 1f;
            float throttle = _thermal != null ? _thermal.ReactorThrottle : 1f;
            float effectiveReactorOutput = Reactor.UngatedOutput * setpoint * throttle;
            Power = effectiveReactorOutput;
```

Then, immediately after the `_thermal?.Tick(effectiveReactorOutput, CoolingCapacity, dt);` line, add the meltdown tick + trip:
```csharp
            if (_reactorModel != null)
            {
                _reactorModel.Tick(ReactorTemp, dt);
                if (_reactorModel.HasMeltedDown) Reactor.Trip();
            }
```

(With `_reactorModel == null`: `setpoint = 1`, no meltdown block → `effectiveReactorOutput = Reactor.UngatedOutput * 1 * throttle` — identical to before.)

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests. Expected: `ShipSimulationReactorTests` PASS; existing `ShipSimulationTests`/`ShipSimulationFaultTests`/`ShipSimulationThermalTests` still PASS (no-reactor-model path unchanged); total 52 + 3 = 55.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ShipSimulation.cs Assets/_Project/Systems/Tests/ShipSimulationReactorTests.cs
git commit -m "feat(sim): ShipSimulation reactor setpoint + meltdown trip (opt-in, 3 tests)"
```

---

## Task 3: Game layer — `ReactorDefinition` SO + host wiring + bench

Thin seams; verified by compile + suite staying green.

**Files:**
- Create: `Assets/_Project/Game/ReactorDefinition.cs`
- Modify: `Assets/_Project/Game/ShipSimulationHost.cs`
- Modify: `Assets/_Project/Game/SystemsTestBench.cs`

**Interfaces:**
- Produces: `Ship.ReactorDefinition` SO. `ShipSimulationHost` new serialized `enableReactorModel`, `reactorDef`; new pass-throughs `OutputSetpoint {get;set}`, `MeltdownProgress`, `HasReactorMeltedDown`, `HasReactorModel`.

- [ ] **Step 1: Create `ReactorDefinition.cs`**

```csharp
using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Reactor Definition", fileName = "ReactorDefinition")]
    public sealed class ReactorDefinition : ScriptableObject
    {
        [Range(0f, 1f)] public float idleFloor = 0.1f;
        [Range(0f, 1f)] public float meltdownTemp = 0.95f;
        [Min(0.1f)] public float meltdownSeconds = 10f;
    }
}
```

- [ ] **Step 2: Wire the reactor model into `ShipSimulationHost.cs`**

Add serialized fields after the `Thermal / Cooling` block:
```csharp
        [Header("Reactor model (optional)")]
        [SerializeField] bool enableReactorModel;
        [SerializeField] ReactorDefinition reactorDef;
```

In `Awake()`, build the reactor model alongside the cooling/thermal locals. After the cooling `if (enableCooling …)` block and before the fault block, add:
```csharp
            ReactorModel reactorModel = null;
            if (enableReactorModel && reactorDef != null)
                reactorModel = new ReactorModel(reactorDef.idleFloor, reactorDef.meltdownTemp, reactorDef.meltdownSeconds);
```

Pass it into the `ShipSimulation` construction — add the trailing arg to the existing call:
```csharp
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                faultDriver: faultDriver, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                startingOxygen: 1f, map: map, fault: fault, systemFaultDecayPerSecond: systemFaultDecay,
                cooling: coolingSystem, thermal: thermal, reactorModel: reactorModel);
```

Add pass-throughs (next to the thermal pass-throughs):
```csharp
        public bool HasReactorModel => Simulation != null && Simulation.HasReactorModel;
        public float MeltdownProgress => Simulation != null ? Simulation.MeltdownProgress : 0f;
        public bool HasReactorMeltedDown => Simulation != null && Simulation.HasReactorMeltedDown;
        public float OutputSetpoint
        {
            get => Simulation != null ? Simulation.OutputSetpoint : 1f;
            set { if (Simulation != null) Simulation.OutputSetpoint = value; }
        }
```

- [ ] **Step 3: Add the reactor controls to `SystemsTestBench.cs`**

In `OnGUI`, replace the existing reactor system row block. Find:
```csharp
            GUILayout.Label("— SYSTEMS —");
            SystemRow("Reactor", sim.Reactor);
            SystemRow("Life Support", sim.LifeSupport);
```
and insert the reactor-model controls right after `SystemRow("Reactor", sim.Reactor);`:
```csharp
            GUILayout.Label("— SYSTEMS —");
            SystemRow("Reactor", sim.Reactor);
            if (host.HasReactorModel)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Reactor setpoint: {host.OutputSetpoint:P0}", GUILayout.Width(220));
                if (GUILayout.Button("- ", GUILayout.Width(40))) host.OutputSetpoint = Mathf.Clamp01(host.OutputSetpoint - 0.1f);
                if (GUILayout.Button(" +", GUILayout.Width(40))) host.OutputSetpoint = Mathf.Clamp01(host.OutputSetpoint + 0.1f);
                GUILayout.EndHorizontal();
                GUILayout.Label($"Meltdown: {host.MeltdownProgress:P0}   {(host.HasReactorMeltedDown ? "*** MELTED DOWN ***" : "")}");
            }
            SystemRow("Life Support", sim.LifeSupport);
```

- [ ] **Step 4: Compile-verify via MCP**

Refresh Unity, wait for `editor_state.isCompiling == false`, `read_console` (Error) clean. Run EditMode tests.
Expected: compile clean; 55/55 green (`enableReactorModel` defaults false → existing scenes unchanged).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Game/ReactorDefinition.cs Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/SystemsTestBench.cs
git commit -m "feat(game): ReactorDefinition + host reactor-model wiring + bench setpoint/meltdown"
```

---

## Task 4: Asset + scene wiring + smoke-test

**Files:**
- Create: `Assets/_Project/Data/ReactorModelTuning.asset` (+meta)
- Modify (via MCP): `Assets/_Project/Scenes/SystemsTest.unity`, `Assets/_Project/Scenes/TestLevel.unity`

- [ ] **Step 1: Create the asset via MCP `execute_code`**

```csharp
var rd = UnityEngine.ScriptableObject.CreateInstance<Ship.ReactorDefinition>();
rd.idleFloor = 0.1f; rd.meltdownTemp = 0.95f; rd.meltdownSeconds = 10f;
UnityEditor.AssetDatabase.CreateAsset(rd, "Assets/_Project/Data/ReactorModelTuning.asset");
UnityEditor.AssetDatabase.SaveAssets();
return "created ReactorModelTuning.asset";
```

- [ ] **Step 2: Enable the reactor model on both scene hosts via MCP `execute_code`**

Ensure the editor is NOT in Play mode first (`manage_editor` stop). For each of `SystemsTest.unity` and `TestLevel.unity`: open it, find the `ShipSimulationHost`, set `enableReactorModel=true`, assign `reactorDef`=ReactorModelTuning.asset, `MarkSceneDirty`, `SaveScene`. Example for one scene:
```csharp
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/SystemsTest.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
var host = UnityEngine.Object.FindObjectOfType<Ship.ShipSimulationHost>();
var so = new UnityEditor.SerializedObject(host);
so.FindProperty("enableReactorModel").boolValue = true;
so.FindProperty("reactorDef").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<Ship.ReactorDefinition>("Assets/_Project/Data/ReactorModelTuning.asset");
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
return "SystemsTest reactorModel=" + so.FindProperty("enableReactorModel").boolValue + " saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
```

- [ ] **Step 3: Deterministic smoke-test via MCP `execute_code`**

Construct the sim with reactor(100/0/0/0.5), life(0.2/60/0/0.5), cooling(100/40/0/0.5) from the cooling asset values, a `ThermalModel` (0.003,0.006,0.05,0.7,0.2,0.7), a `ReactorModel`(0.1,0.95,10), cryo(50,0.3,2). Assert/print: (a) at setpoint 1.0 with healthy cooling, the reactor runs without melting down over ~30s; (b) `Trip()` the cooling and hold setpoint 1.0 → `ReactorTemp` climbs to ≥0.95, `MeltdownProgress` rises, and after ~10s of critical temp `HasReactorMeltedDown` is true and `Power` collapses to 0; (c) lowering `OutputSetpoint` to the idle floor produces less `Power` and lower `ReactorTemp` than setpoint 1.0. Print the trajectory. Expected: all three; no exceptions.

- [ ] **Step 4: Live bench check (optional, user-facing)**

Enter Play on `SystemsTest.unity`; the bench shows the reactor **setpoint** control + **meltdown** readout. Crank setpoint up, fail cooling, watch temp climb → throttle → meltdown. Stop Play.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Data/ReactorModelTuning.asset Assets/_Project/Data/ReactorModelTuning.asset.meta Assets/_Project/Scenes/SystemsTest.unity Assets/_Project/Scenes/TestLevel.unity
git commit -m "feat(scene): enable reactor model in SystemsTest + TestLevel; tuning asset; smoke-tested"
```

- [ ] **Step 6: Update the progress ledger**

Append a Reactor section to `.git/sdd/progress.md` (tasks complete, final EditMode count 55, reactor model wired in both scenes, `AWAITING: user feel-pass`). Commit it.

---

## Self-Review

**Spec coverage (Reactor sub-project, §2):**
- §2.1/§2.2 output setpoint + meltdown (`ReactorModel`) → Task 1. ✓
- §2.3 opt-in integration (setpoint scales output, meltdown trips reactor, readouts, null = unchanged) → Task 2. ✓
- §2.4 `ReactorDefinition`, host wiring, bench setpoint + meltdown → Task 3. ✓
- §2.5 tests: meltdown timer/threshold/reset/latch, setpoint clamp, setpoint→power+heat, overheat→meltdown→trip, no-model baseline → Tasks 1–2. ✓
- §4 opt-in/off-by-default, 48 tests green → enforced in each task's expected counts + the no-model baseline (Task 2 Step 1). ✓
- Life Support (§3) is explicitly a separate later plan — not in scope here. ✓

**Placeholder scan:** No TBD/TODO; every code step has full code; every run step states expected output and the running count (48→52→55). ✓

**Type consistency:** `ReactorModel` ctor/members identical across Tasks 1–3. `ShipSimulation` trailing param `reactorModel = null` and readouts (`HasReactorModel`, `MeltdownProgress`, `HasReactorMeltedDown`, `OutputSetpoint`) consistent across Tasks 2–3. Host serialized names (`enableReactorModel`, `reactorDef`) consistent between Task 3 and Task 4. `ReactorDefinition` fields (`idleFloor`, `meltdownTemp`, `meltdownSeconds`) consistent between Task 3 and Task 4's asset. ✓
