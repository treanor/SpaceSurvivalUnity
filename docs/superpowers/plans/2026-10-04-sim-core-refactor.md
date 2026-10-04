# Sim Core Refactor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the opt-in/nullable `ShipSimulation` with an always-complete core (registry + power grid + required models), delete the legacy slice generations, and slim the host — without changing the behaviour of the two live scenes.

**Architecture:** `Ship.Systems` stays engine-free. `ShipSimulation` becomes a fixed-order orchestrator over required parts (`ShipSystems`, `PowerGrid`, `ReactorModel`, `ThermalModel`, `AtmosphereModel`, `CryoBay`, `ShipMap`, `SpreadingFault`), exposed directly. `ShipSimulationHost` only builds it from definition assets and ticks it. Game-layer callers read `host.Simulation.<Part>`.

**Tech Stack:** Unity 6 (6000.6.4f1), C# ~9, Unity Test Framework (EditMode / NUnit), driven through MCP for Unity.

**Spec:** `docs/superpowers/specs/2026-10-04-sim-core-refactor-design.md`

## Global Constraints

- `Ship.Systems` has `noEngineReferences: true` — no `UnityEngine` in it. Game logic in plain C#; MonoBehaviours are thin seams.
- After any script create/edit/delete: refresh, then `read_console` must show a clean compile (poll `editor_state` until not compiling) before running tests or using new types.
- Run EditMode tests with `mcp__UnityMCP__run_tests` (mode `EditMode`), poll `get_test_job`. **Every task ends with the whole suite green.**
- Delete Unity assets **with their `.meta`**. Commit `.meta` files alongside assets. Never commit `.csproj`/`.slnx`.
- Do **not** stage the pre-existing, unrelated working-tree changes (Unity 6000.6 upgrade: `Packages/*`, `ProjectSettings/*`, reserialized vendor `.meta`/`.mat` files). Stage only paths this plan touches (`git add <paths>`, never `git add -A`).
- Renaming a serialized field loses scene wiring. **Keep existing `ShipSimulationHost` field names** (`reactor`, `lifeSupport`, `cryoBay`, `coolingDef`, `thermalDef`, `reactorDef`, `atmosphereDef`, `spreadingFault`, `exposureDef`, `reactorStartCondition`, `lifeSupportStartCondition`, `coolingStartCondition`, `enableEntropy`, `power`, `soulsRemaining`).
- In MonoBehaviours, null-check Unity objects with `!= null` / implicit bool, never `?.`.
- MCP play mode does not pump frames on its own; to advance frames from `execute_code`, call `UnityEditor.EditorApplication.QueuePlayerLoopUpdate()` repeatedly. `execute_code` is C# 6 CodeDom: fully-qualify types (no `using`), no `in`-param locals by value.
- Commit message trailer: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

---

## File Structure

**Delete**
- `Assets/_Project/Scenes/Slice1.unity`, `Slice2.unity`, `Slice3.unity`
- `Assets/_Project/AI/` (whole folder: `Ship.AI` asmdef, `MissionDirector`, `DirectorCommand`, `DirectorState`, `ShipSnapshot`, `Tests/`) + `AI.meta`
- `Assets/_Project/Game/MissionDirectorHost.cs`, `DirectorHud.cs`, `WaypointMarker.cs`, `SliceOutcome.cs`, `DebugHud.cs`, `RepairPoint.cs`
- `Assets/_Project/Data/SpreadingFaultSlice3.asset`, `Data/WaypointMarker.mat`, `Data/Soap/ShipOxygen.asset`
- `Assets/_Project/Systems/IFaultDriver.cs`, `Systems/ScriptedFaultDriver.cs`

**Create (`Ship.Systems`)**
- `Systems/ShipSystems.cs` — id → system registry
- `Systems/PowerGrid.cs` — `PowerGrid` + `PowerConsumer`
- `Systems/Tests/ShipSystemsTests.cs`, `Systems/Tests/PowerGridTests.cs`
- `Systems/Tests/SimBuilder.cs` — test-only default-sim builder

**Modify (`Ship.Systems`)**
- `Systems/ShipSystem.cs` — add `Restore()`
- `Systems/ShipSimulation.cs` — rewrite (required parts, fixed tick order)
- `Systems/CryoBay.cs` — boolean breathability input, `DeathClock`
- Tests rewritten: `ShipSimulationTests`, `ShipSimulationFaultTests`, `ShipSimulationReactorTests`, `ShipSimulationThermalTests`, `ShipSimulationAtmosphereTests`, `CryoBayTests`, `CryoBayHazardTests`, `ShipSystemTests` (add Restore tests)

**Modify (`Ship.Game`)**
- `Game/Ship.Game.asmdef` — drop `Ship.AI` reference
- `Game/ShipSimulationHost.cs` — rewrite (build + tick only)
- `Game/SystemsTestBench.cs`, `PlayerInteractor.cs`, `InstallPoint.cs`, `FabricatorPoint.cs`, `QuestRunner.cs`, `CryoBayDefinition.cs`
- Scenes: `TestLevel.unity` (wire fault/exposure defs, fabricator threshold), `SystemsTest.unity` (re-save)

**Docs**
- `CLAUDE.md` (editor version, Starter Assets imported, assemblies)

---

### Task 1: Tag the baseline and delete the legacy generations

**Files:**
- Delete: everything under **Delete** above **except** `IFaultDriver.cs` / `ScriptedFaultDriver.cs` (still used by `ShipSimulation` until Task 4)
- Modify: `Assets/_Project/Game/Ship.Game.asmdef`

**Interfaces:**
- Consumes: nothing
- Produces: a codebase without `Ship.AI`, slice scenes, or slice-only components. Live scenes (`SystemsTest`, `TestLevel`, `QuestTest`, `CryoBay_Greybox`) untouched.

- [ ] **Step 1: Tag the baseline**

```bash
git tag pre-sim-refactor 551949d
git tag --list pre-sim-refactor
```
Expected: `pre-sim-refactor`. (551949d = main with the spec; code identical to a2d7e43.)

- [ ] **Step 2: Confirm the slice-only components are not used by live scenes/prefabs**

```bash
cd Assets/_Project
for f in Game/MissionDirectorHost Game/DirectorHud Game/WaypointMarker Game/SliceOutcome Game/DebugHud Game/RepairPoint; do
  g=$(grep guid $f.cs.meta | awk '{print $2}'); echo "$f: $(grep -rl $g --include=*.unity --include=*.prefab --include=*.asset . | grep -v 'Scenes/Slice' | tr '\n' ' ')"
done
for a in Data/SpreadingFaultSlice3.asset Data/WaypointMarker.mat Data/Soap/ShipOxygen.asset; do
  g=$(grep guid $a.meta | awk '{print $2}'); echo "$a: $(grep -rl $g --include=*.unity --include=*.prefab --include=*.asset . | grep -v 'Scenes/Slice' | tr '\n' ' ')"
done
```
Expected: every line ends with nothing after the colon. If anything is listed, STOP and report it.

- [ ] **Step 3: Delete the files (with metas)**

```bash
cd Assets/_Project
git rm -r -q AI AI.meta \
  Scenes/Slice1.unity Scenes/Slice1.unity.meta Scenes/Slice2.unity Scenes/Slice2.unity.meta Scenes/Slice3.unity Scenes/Slice3.unity.meta \
  Game/MissionDirectorHost.cs Game/MissionDirectorHost.cs.meta Game/DirectorHud.cs Game/DirectorHud.cs.meta \
  Game/WaypointMarker.cs Game/WaypointMarker.cs.meta Game/SliceOutcome.cs Game/SliceOutcome.cs.meta \
  Game/DebugHud.cs Game/DebugHud.cs.meta Game/RepairPoint.cs Game/RepairPoint.cs.meta \
  Data/SpreadingFaultSlice3.asset Data/SpreadingFaultSlice3.asset.meta Data/WaypointMarker.mat Data/WaypointMarker.mat.meta \
  Data/Soap/ShipOxygen.asset Data/Soap/ShipOxygen.asset.meta
```

- [ ] **Step 4: Drop the `Ship.AI` reference**

In `Assets/_Project/Game/Ship.Game.asmdef`, change
```json
"references": ["Ship.Systems", "Ship.AI", "Obvious.Soap", "Unity.InputSystem"],
```
to
```json
"references": ["Ship.Systems", "Obvious.Soap", "Unity.InputSystem"],
```

- [ ] **Step 5: Refresh and compile**

`mcp__UnityMCP__refresh_unity` (or `execute_code`: `UnityEditor.AssetDatabase.Refresh();`), poll until not compiling, `read_console` (errors). Expected: no compile errors. Note: `ShipSimulationHost.oxygen` is now an unassigned field in live scenes (already `{fileID: 0}` there) — fine, removed in Task 4.

- [ ] **Step 6: Run all EditMode tests**

`run_tests` EditMode → `get_test_job`. Expected: all pass; the 8 `Ship.AI.Tests` are gone.

- [ ] **Step 7: Commit**

```bash
git add Assets/_Project/Game/Ship.Game.asmdef
git commit -m "chore: delete legacy slice scenes, parked MissionDirector (Ship.AI), slice-only components

Tagged pre-sim-refactor first; everything is recoverable from that tag.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
(The `git rm` in Step 3 already staged the deletions.)

---

### Task 2: `ShipSystem.Restore()` and the `ShipSystems` registry

**Files:**
- Modify: `Assets/_Project/Systems/ShipSystem.cs`
- Create: `Assets/_Project/Systems/ShipSystems.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSystemTests.cs` (append), `Assets/_Project/Systems/Tests/ShipSystemsTests.cs` (new)

**Interfaces:**
- Produces:
  - `void ShipSystem.Restore()` — `Condition = 1`; no-op when `Disabled`.
  - `sealed class ShipSystems : IEnumerable<ShipSystem>` with `ShipSystems(IEnumerable<ShipSystem>)` (throws `ArgumentNullException` on null sequence, `ArgumentException` on null element or duplicate `Id`), `int Count`, `ShipSystem this[ShipSystemId]` (throws `KeyNotFoundException`), `bool TryGet(ShipSystemId, out ShipSystem)`, `bool Contains(ShipSystemId)`. Enumerates in registration order.

- [ ] **Step 1: Write the failing tests**

Append inside the `ShipSystemTests` class in `Systems/Tests/ShipSystemTests.cs`:

```csharp
        [Test]
        public void Restore_brings_condition_to_full()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg, 0.2f);
            s.Restore();
            Assert.AreEqual(1f, s.Condition, 1e-6);
        }

        [Test]
        public void Restore_is_noop_when_disabled()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Disable();
            s.Restore();
            Assert.AreEqual(0f, s.Condition, 1e-6);
            Assert.IsFalse(s.IsOnline);
        }
```

Create `Systems/Tests/ShipSystemsTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSystemsTests
    {
        static ShipSystem Sys(ShipSystemId id) => new ShipSystem(id, new ShipSystemConfig(100f, 0f, 0f, 0.5f));

        [Test]
        public void Indexer_returns_the_registered_system()
        {
            var reactor = Sys(ShipSystemId.Reactor);
            var life = Sys(ShipSystemId.LifeSupport);
            var systems = new ShipSystems(new[] { reactor, life });
            Assert.AreSame(reactor, systems[ShipSystemId.Reactor]);
            Assert.AreSame(life, systems[ShipSystemId.LifeSupport]);
            Assert.AreEqual(2, systems.Count);
        }

        [Test]
        public void Indexer_throws_for_unregistered_id()
        {
            var systems = new ShipSystems(new[] { Sys(ShipSystemId.Reactor) });
            Assert.Throws<KeyNotFoundException>(() => { var _ = systems[ShipSystemId.Cooling]; });
        }

        [Test]
        public void TryGet_and_Contains_report_missing_without_throwing()
        {
            var systems = new ShipSystems(new[] { Sys(ShipSystemId.Reactor) });
            Assert.IsFalse(systems.TryGet(ShipSystemId.Cooling, out var s));
            Assert.IsNull(s);
            Assert.IsFalse(systems.Contains(ShipSystemId.Cooling));
            Assert.IsTrue(systems.Contains(ShipSystemId.Reactor));
        }

        [Test]
        public void Duplicate_id_throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new ShipSystems(new[] { Sys(ShipSystemId.Reactor), Sys(ShipSystemId.Reactor) }));
        }

        [Test]
        public void Null_element_or_sequence_throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ShipSystems(null));
            Assert.Throws<ArgumentException>(() => new ShipSystems(new ShipSystem[] { null }));
        }

        [Test]
        public void Enumerates_in_registration_order()
        {
            var a = Sys(ShipSystemId.Cooling);
            var b = Sys(ShipSystemId.Reactor);
            var systems = new ShipSystems(new[] { a, b });
            CollectionAssert.AreEqual(new[] { a, b }, systems.ToArray());
        }
    }
}
```

- [ ] **Step 2: Refresh, confirm compile fails**

`read_console` → expected errors: `ShipSystem` has no `Restore`; type `ShipSystems` not found.

- [ ] **Step 3: Implement**

In `Systems/ShipSystem.cs`, after the `Repair` line add:

```csharp
        /// Bring the system fully online at once (e.g. a part was installed). No-op if Disabled.
        public void Restore() { if (Disabled) return; Condition = 1f; }
```

Create `Systems/ShipSystems.cs`:

```csharp
using System;
using System.Collections;
using System.Collections.Generic;

namespace Ship.Systems
{
    /// The ship's systems keyed by id. Looking up an id that isn't registered throws — a missing
    /// system is a wiring bug, never a silent fallback. Enumerates in registration order.
    public sealed class ShipSystems : IEnumerable<ShipSystem>
    {
        readonly List<ShipSystem> _ordered = new List<ShipSystem>();
        readonly Dictionary<ShipSystemId, ShipSystem> _byId = new Dictionary<ShipSystemId, ShipSystem>();

        public ShipSystems(IEnumerable<ShipSystem> systems)
        {
            if (systems == null) throw new ArgumentNullException(nameof(systems));
            foreach (var s in systems)
            {
                if (s == null) throw new ArgumentException("Null system in registry.", nameof(systems));
                if (_byId.ContainsKey(s.Id)) throw new ArgumentException($"Duplicate system id {s.Id}.", nameof(systems));
                _byId.Add(s.Id, s);
                _ordered.Add(s);
            }
        }

        public int Count => _ordered.Count;

        public ShipSystem this[ShipSystemId id] =>
            _byId.TryGetValue(id, out var s) ? s : throw new KeyNotFoundException($"No system registered for {id}.");

        public bool TryGet(ShipSystemId id, out ShipSystem system) => _byId.TryGetValue(id, out system);
        public bool Contains(ShipSystemId id) => _byId.ContainsKey(id);

        public IEnumerator<ShipSystem> GetEnumerator() => _ordered.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
```

- [ ] **Step 4: Refresh, compile clean, run all EditMode tests**

Expected: all pass (new: 2 Restore + 6 registry).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ShipSystem.cs Assets/_Project/Systems/ShipSystems.cs Assets/_Project/Systems/ShipSystems.cs.meta \
        Assets/_Project/Systems/Tests/ShipSystemTests.cs Assets/_Project/Systems/Tests/ShipSystemsTests.cs Assets/_Project/Systems/Tests/ShipSystemsTests.cs.meta
git commit -m "feat(sim): ShipSystems registry (loud on unknown id) + ShipSystem.Restore()

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: `PowerGrid` with proportional allocation

**Files:**
- Create: `Assets/_Project/Systems/PowerGrid.cs`
- Test: `Assets/_Project/Systems/Tests/PowerGridTests.cs`

**Interfaces:**
- Produces:
  - `sealed class PowerGrid`: `float Supply`, `float TotalDemand`, `float Satisfaction` (starts `1` with no consumers), `IReadOnlyList<PowerConsumer> Consumers`, `PowerConsumer AddConsumer(string name, float demand)`, `void RemoveConsumer(PowerConsumer)`, `void SetSupply(float supply)` (negative → 0).
  - `sealed class PowerConsumer`: `string Name`, `float Demand { get; set; }` (negative → 0, updates grid totals), `float Satisfaction`, `bool IsPowered(float threshold)`.
  - Rule: `Satisfaction = TotalDemand <= 0 ? 1 : Clamp01(Supply / TotalDemand)`; every consumer's `Satisfaction` equals the grid's.
- Note: `SetSupply` is public (spec said internal) so tests in the separate test assembly can drive it; `ShipSimulation` is its only production caller.

- [ ] **Step 1: Write the failing tests**

Create `Systems/Tests/PowerGridTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class PowerGridTests
    {
        [Test]
        public void Empty_grid_is_fully_satisfied()
        {
            var grid = new PowerGrid();
            grid.SetSupply(0f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            Assert.AreEqual(0f, grid.TotalDemand, 1e-6);
        }

        [Test]
        public void Shortfall_is_shared_proportionally()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 60f);
            var b = grid.AddConsumer("B", 40f);
            grid.SetSupply(80f);
            Assert.AreEqual(100f, grid.TotalDemand, 1e-4);
            Assert.AreEqual(0.8f, grid.Satisfaction, 1e-5);
            Assert.AreEqual(0.8f, a.Satisfaction, 1e-5);
            Assert.AreEqual(0.8f, b.Satisfaction, 1e-5);
        }

        [Test]
        public void Surplus_clamps_to_full()
        {
            var grid = new PowerGrid();
            grid.AddConsumer("A", 10f);
            grid.SetSupply(1000f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void Changing_demand_updates_satisfaction_immediately()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 50f);
            grid.SetSupply(50f);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            a.Demand = 100f;
            Assert.AreEqual(0.5f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void Removing_a_consumer_frees_its_share()
        {
            var grid = new PowerGrid();
            grid.AddConsumer("A", 50f);
            var b = grid.AddConsumer("B", 50f);
            grid.SetSupply(50f);
            Assert.AreEqual(0.5f, grid.Satisfaction, 1e-6);
            grid.RemoveConsumer(b);
            Assert.AreEqual(1f, grid.Satisfaction, 1e-6);
            Assert.AreEqual(1, grid.Consumers.Count);
        }

        [Test]
        public void Negative_demand_and_supply_clamp_to_zero()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", -5f);
            Assert.AreEqual(0f, a.Demand, 1e-6);
            a.Demand = 10f;
            grid.SetSupply(-3f);
            Assert.AreEqual(0f, grid.Supply, 1e-6);
            Assert.AreEqual(0f, grid.Satisfaction, 1e-6);
        }

        [Test]
        public void IsPowered_compares_against_threshold()
        {
            var grid = new PowerGrid();
            var a = grid.AddConsumer("A", 100f);
            grid.SetSupply(75f);
            Assert.IsTrue(a.IsPowered(0.75f));
            Assert.IsFalse(a.IsPowered(0.76f));
        }
    }
}
```

- [ ] **Step 2: Refresh, confirm compile fails** (`PowerGrid` not found).

- [ ] **Step 3: Implement**

Create `Systems/PowerGrid.cs`:

```csharp
using System.Collections.Generic;

namespace Ship.Systems
{
    /// Reactor output shared across consumers. Allocation is proportional (brownout): when supply
    /// can't meet total demand, every consumer gets the same fraction. Consumers hold a handle and
    /// read their own Satisfaction, so a later priority scheme can differ per consumer without
    /// changing callers. No Unity dependency.
    public sealed class PowerGrid
    {
        readonly List<PowerConsumer> _consumers = new List<PowerConsumer>();

        public float Supply { get; private set; }
        public float TotalDemand { get; private set; }
        public float Satisfaction { get; private set; } = 1f;
        public IReadOnlyList<PowerConsumer> Consumers => _consumers;

        public PowerConsumer AddConsumer(string name, float demand)
        {
            var c = new PowerConsumer(this, name, demand);
            _consumers.Add(c);
            Recompute();
            return c;
        }

        public void RemoveConsumer(PowerConsumer consumer)
        {
            if (consumer != null && _consumers.Remove(consumer)) Recompute();
        }

        /// Set this tick's available supply (the sim calls this once per tick from reactor output).
        public void SetSupply(float supply)
        {
            Supply = supply < 0f ? 0f : supply;
            Recompute();
        }

        internal void Recompute()
        {
            float total = 0f;
            foreach (var c in _consumers) total += c.Demand;
            TotalDemand = total;
            Satisfaction = total <= 0f ? 1f : Clamp01(Supply / total);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// A handle on the grid for one consumer: its demand, and how much of it is being met.
    public sealed class PowerConsumer
    {
        readonly PowerGrid _grid;
        float _demand;

        internal PowerConsumer(PowerGrid grid, string name, float demand)
        {
            _grid = grid;
            Name = name;
            _demand = demand < 0f ? 0f : demand;
        }

        public string Name { get; }

        public float Demand
        {
            get => _demand;
            set { _demand = value < 0f ? 0f : value; _grid.Recompute(); }
        }

        public float Satisfaction => _grid.Satisfaction;
        public bool IsPowered(float threshold) => Satisfaction >= threshold;
    }
}
```

- [ ] **Step 4: Refresh, compile clean, run all EditMode tests** — all pass (7 new).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/PowerGrid.cs Assets/_Project/Systems/PowerGrid.cs.meta \
        Assets/_Project/Systems/Tests/PowerGridTests.cs Assets/_Project/Systems/Tests/PowerGridTests.cs.meta
git commit -m "feat(sim): PowerGrid — proportional brownout with consumer handles

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: Required-parts `ShipSimulation`, slim host, all call sites

This is one atomic API change: the sim constructor, the host, and every Game-layer caller must change together or the project won't compile (and Unity won't run tests with compile errors anywhere).

**Files:**
- Create: `Assets/_Project/Systems/Tests/SimBuilder.cs`
- Rewrite: `Assets/_Project/Systems/ShipSimulation.cs`, `Assets/_Project/Game/ShipSimulationHost.cs`, `Assets/_Project/Game/SystemsTestBench.cs`
- Rewrite tests: `Systems/Tests/ShipSimulationTests.cs`, `ShipSimulationFaultTests.cs`, `ShipSimulationReactorTests.cs`, `ShipSimulationThermalTests.cs`, `ShipSimulationAtmosphereTests.cs`
- Delete: `Assets/_Project/Systems/IFaultDriver.cs`, `Assets/_Project/Systems/ScriptedFaultDriver.cs` (+ metas)
- Modify: `Game/PlayerInteractor.cs`, `Game/InstallPoint.cs`, `Game/FabricatorPoint.cs`, `Game/QuestRunner.cs`
- Scene: `Scenes/TestLevel.unity`, `Scenes/SystemsTest.unity`

**Interfaces:**
- Consumes: `ShipSystems`, `ShipSystem.Restore()` (Task 2); `PowerGrid`, `PowerConsumer` (Task 3). `CryoBay` keeps its **current** signature in this task: `CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost, float zoneHazardSecondsPerSoul = 1f, float overheatSecondsPerSoul = 1f)` and `Tick(float oxygen, float dt, bool zoneHazard = false, bool overheating = false)`.
- Produces:
  - `ShipSimulation(ShipSystems systems, ReactorModel reactorControl, ThermalModel thermal, AtmosphereModel atmosphere, CryoBay cryo, ZoneId cryoZone, ShipMap map, SpreadingFault fault, float systemFaultDecayPerSecond)` — null part → `ArgumentNullException`; missing Reactor/LifeSupport/Cooling → `KeyNotFoundException`.
  - Properties: `ShipSystems Systems`, `PowerGrid Grid`, `ReactorModel ReactorControl`, `ThermalModel Thermal`, `AtmosphereModel Atmosphere`, `CryoBay Cryo`, `ZoneId CryoZone`, `ShipMap Map`, `SpreadingFault Fault`, `float Power`, `float CoolingCapacity`; `void Tick(float dt)`.
  - `ShipSimulationHost`: `ShipSimulation Simulation`, `PlayerExposure Exposure`, `ZoneId CurrentZone { get; set; }`, `void TryPurgeCurrentZone(float dt)`. Nothing else public.
  - Test helper `Ship.Systems.Tests.SimBuilder` (public fields + `Build()`, `BuildSystems()`, static `Advance(sim, seconds, dt = 0.1f)`, static `AllZones`).

- [ ] **Step 1: Create the test builder**

Create `Systems/Tests/SimBuilder.cs`:

```csharp
namespace Ship.Systems.Tests
{
    /// Test-only: builds a complete, healthy ShipSimulation; override any field before Build().
    /// Defaults are balanced so a nominal ship is stable: reactor heat (0.01 x 100) equals its
    /// cooling share (0.02 x 100 x 0.5), and life support (0.2 split over 4 zones) out-produces
    /// per-zone consumption (0.02).
    public sealed class SimBuilder
    {
        public static readonly ZoneId[] AllZones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        public float ReactorMaxOutput = 100f, ReactorCondition = 1f;
        public float LifeSupportMaxOutput = 0.2f, LifeSupportDemand = 60f, LifeSupportCondition = 1f;
        public float CoolingMaxOutput = 100f, CoolingDemand = 40f, CoolingCondition = 1f;
        public float FaultDecayPerSecond = 0.3f;

        public ReactorModel ReactorControl = new ReactorModel(0.1f, 0.95f, 10f);
        public ThermalModel Thermal = new ThermalModel(0.01f, 0.02f, 0.1f, 0.7f, 0.2f, 0.5f);
        public AtmosphereModel Atmosphere = new AtmosphereModel(AllZones, 1f, 1f, 0.02f, 0.02f, 0.4f, 0.6f, 0.02f, 0.5f, 1f);
        public CryoBay Cryo = new CryoBay(50, 0.3f, 2f, 1f, 1f);
        public ShipMap Map = ShipMap.Default();
        public SpreadingFault Fault = new SpreadingFault(2f, 3f);

        public ShipSystems BuildSystems() => new ShipSystems(new[]
        {
            new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(ReactorMaxOutput, 0f, 0f, 0.5f), ReactorCondition),
            new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(LifeSupportMaxOutput, LifeSupportDemand, 0f, 0.5f), LifeSupportCondition),
            new ShipSystem(ShipSystemId.Cooling, new ShipSystemConfig(CoolingMaxOutput, CoolingDemand, 0f, 0.5f), CoolingCondition),
        });

        public ShipSimulation Build() => new ShipSimulation(
            BuildSystems(), ReactorControl, Thermal, Atmosphere, Cryo, ZoneId.CryoBay, Map, Fault, FaultDecayPerSecond);

        public static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }
    }
}
```

- [ ] **Step 2: Rewrite the five sim test files**

`Systems/Tests/ShipSimulationTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationTests
    {
        [Test]
        public void Nominal_ship_holds_breathable_air_and_souls()
        {
            var sim = new SimBuilder().Build();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Life_support_tripped_fouls_air_and_souls_die()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.LifeSupport].Trip();
            SimBuilder.Advance(sim, 60f);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }

        [Test]
        public void Reactor_tripped_starves_the_grid_and_fouls_air()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.Reactor].Trip();
            SimBuilder.Advance(sim, 60f);
            Assert.AreEqual(0f, sim.Power, 1e-6);
            Assert.AreEqual(0f, sim.Grid.Satisfaction, 1e-6);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
        }

        [Test]
        public void Restoring_life_support_in_time_prevents_soul_loss()
        {
            var sim = new SimBuilder().Build();
            sim.Systems[ShipSystemId.LifeSupport].Trip();
            SimBuilder.Advance(sim, 5f);
            sim.Systems[ShipSystemId.LifeSupport].Restore();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
        }

        [Test]
        public void Ctor_rejects_a_missing_part()
        {
            Assert.Throws<ArgumentNullException>(() => new SimBuilder { Thermal = null }.Build());
            Assert.Throws<ArgumentNullException>(() => new SimBuilder { Fault = null }.Build());
        }

        [Test]
        public void Ctor_requires_the_core_systems()
        {
            var b = new SimBuilder();
            var onlyTwo = new ShipSystems(new[]
            {
                new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f)),
                new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f)),
            });
            Assert.Throws<KeyNotFoundException>(() => new ShipSimulation(
                onlyTwo, b.ReactorControl, b.Thermal, b.Atmosphere, b.Cryo, ZoneId.CryoBay, b.Map, b.Fault, 0f));
        }

        [Test]
        public void Core_consumers_are_registered_on_the_grid()
        {
            var sim = new SimBuilder().Build();
            Assert.AreEqual(2, sim.Grid.Consumers.Count);
            Assert.AreEqual(100f, sim.Grid.TotalDemand, 1e-4); // life support 60 + cooling 40
        }
    }
}
```

`Systems/Tests/ShipSimulationFaultTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationFaultTests
    {
        [Test]
        public void Faulted_reactor_zone_degrades_reactor_and_power()
        {
            var sim = new SimBuilder().Build();
            sim.Fault.Seed(ZoneId.Reactor);
            SimBuilder.Advance(sim, 20f);
            Assert.Less(sim.Systems[ShipSystemId.Reactor].Condition, 0.5f);
            Assert.Less(sim.Power, 50f);
        }

        [Test]
        public void Faulted_cryo_zone_kills_souls_while_air_is_fine()
        {
            var sim = new SimBuilder().Build();
            sim.Fault.Seed(ZoneId.CryoBay);
            SimBuilder.Advance(sim, 2.5f);                       // before spread reaches a system zone
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);            // the room hazard is killing them
        }

        [Test]
        public void Purging_a_faulted_zone_halts_its_damage()
        {
            // Slow spread (never within this test) and gentle decay so the system still has
            // condition left to lose — the old version passed trivially at Condition 0.
            var sim = new SimBuilder { Fault = new SpreadingFault(100f, 3f), FaultDecayPerSecond = 0.05f }.Build();
            sim.Fault.Seed(ZoneId.LifeSupport);
            SimBuilder.Advance(sim, 1f);
            for (int i = 0; i < 40; i++) { sim.Fault.PurgeTick(ZoneId.LifeSupport, 0.1f); sim.Tick(0.1f); }
            Assert.IsFalse(sim.Fault.IsFaulted(ZoneId.LifeSupport));
            float after = sim.Systems[ShipSystemId.LifeSupport].Condition;
            Assert.Greater(after, 0f);
            SimBuilder.Advance(sim, 3f);
            Assert.AreEqual(after, sim.Systems[ShipSystemId.LifeSupport].Condition, 1e-4);
        }
    }
}
```

`Systems/Tests/ShipSimulationReactorTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationReactorTests
    {
        [Test]
        public void Higher_setpoint_makes_more_power_and_more_heat()
        {
            // cooling offline so heat differences aren't absorbed
            var hi = new SimBuilder { CoolingCondition = 0f }.Build();
            var lo = new SimBuilder { CoolingCondition = 0f }.Build();
            hi.ReactorControl.OutputSetpoint = 1.0f;
            lo.ReactorControl.OutputSetpoint = 0.3f;
            hi.Tick(0.1f); lo.Tick(0.1f);
            Assert.AreEqual(100f, hi.Power, 1e-3);
            Assert.AreEqual(30f, lo.Power, 1e-3);
            Assert.Greater(hi.Thermal.ReactorTemp, lo.Thermal.ReactorTemp);
        }

        [Test]
        public void Sustained_overheat_melts_down_and_kills_power()
        {
            var sim = new SimBuilder { CoolingCondition = 0f, ReactorControl = new ReactorModel(0.1f, 0.95f, 0.5f) }.Build();
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
            Assert.AreEqual(0f, sim.Power, 1e-3);
        }

        [Test]
        public void Melted_down_reactor_cannot_be_repaired_or_restored()
        {
            var sim = new SimBuilder { CoolingCondition = 0f, ReactorControl = new ReactorModel(0.1f, 0.95f, 0.5f) }.Build();
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
            var reactor = sim.Systems[ShipSystemId.Reactor];
            reactor.Repair(100f);
            reactor.Restore();
            sim.Tick(0.1f);
            Assert.AreEqual(0f, sim.Power, 1e-3);
            Assert.IsFalse(reactor.IsOnline);
        }
    }
}
```

`Systems/Tests/ShipSimulationThermalTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationThermalTests
    {
        [Test]
        public void Cooling_shares_the_reactor_budget_with_life_support()
        {
            // 80W supply vs 60 + 40 = 100W demand -> 0.8 satisfaction -> cooling runs at 80%.
            var sim = new SimBuilder { ReactorMaxOutput = 80f }.Build();
            sim.Tick(0.1f);
            Assert.AreEqual(0.8f, sim.Grid.Satisfaction, 1e-5);
            Assert.AreEqual(80f, sim.CoolingCapacity, 1e-3);
        }

        [Test]
        public void Overheated_reactor_throttles_power()
        {
            var sim = new SimBuilder { ReactorMaxOutput = 80f, CoolingCondition = 0f }.Build();
            SimBuilder.Advance(sim, 2f); // hot enough to throttle, well short of meltdown (10s)
            Assert.Greater(sim.Thermal.ReactorTemp, 0.7f);
            Assert.Less(sim.Power, 80f);
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Starving_cryo_of_cooling_overheats_it_and_loses_souls()
        {
            var sim = new SimBuilder().Build();
            sim.Thermal.ReactorShare = 1f; // all cooling to the reactor
            SimBuilder.Advance(sim, 20f);
            Assert.IsTrue(sim.Thermal.CryoOverheating);
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }
    }
}
```

`Systems/Tests/ShipSimulationAtmosphereTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationAtmosphereTests
    {
        [Test]
        public void Cryo_dies_from_high_co2_at_healthy_o2()
        {
            // scrub 0 + CO2 production -> CO2 climbs; generation high -> O2 stays high.
            var atmo = new AtmosphereModel(new[] { ZoneId.CryoBay, ZoneId.Corridor },
                1f, 0f, 0f, 0.2f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            var sim = new SimBuilder { Atmosphere = atmo }.Build();
            SimBuilder.Advance(sim, 30f);
            Assert.Greater(sim.Atmosphere.O2(ZoneId.CryoBay), 0.5f);
            Assert.IsFalse(sim.Atmosphere.Breathable(ZoneId.CryoBay));
            Assert.Less(sim.Cryo.SoulsRemaining, 50);
        }

        [Test]
        public void Scene_lifesupport_output_sustains_breathable_atmosphere_at_full_power()
        {
            // Regression for the "oxygen keeps falling" tuning bug: the real LifeSupport asset outputs
            // 0.2 split across 4 zones; Atmosphere.asset gen/scrub (1.0) must hold a fully-powered,
            // all-maintained ship breathable. SimBuilder defaults ARE those asset values.
            var sim = new SimBuilder().Build();
            SimBuilder.Advance(sim, 60f);
            Assert.IsTrue(sim.Atmosphere.Breathable(ZoneId.CryoBay), "cryo zone must stay breathable at full power");
            Assert.AreEqual(50, sim.Cryo.SoulsRemaining);
        }
    }
}
```

- [ ] **Step 3: Rewrite `ShipSimulation` and delete the fault-driver files**

```bash
cd Assets/_Project
git rm -q Systems/IFaultDriver.cs Systems/IFaultDriver.cs.meta Systems/ScriptedFaultDriver.cs Systems/ScriptedFaultDriver.cs.meta
```

Replace `Systems/ShipSimulation.cs` entirely:

```csharp
using System;

namespace Ship.Systems
{
    /// The whole ship, ticked in one fixed causal order:
    /// fault -> decay -> reactor/grid -> thermal -> meltdown -> atmosphere -> cryo.
    /// Every part is required — nothing is optional, so nothing needs a null check. Callers read and
    /// drive the parts directly (Grid, Thermal, Atmosphere, ReactorControl, Fault, Cryo, Systems).
    public sealed class ShipSimulation
    {
        public ShipSystems Systems { get; }
        public PowerGrid Grid { get; } = new PowerGrid();
        public ReactorModel ReactorControl { get; }
        public ThermalModel Thermal { get; }
        public AtmosphereModel Atmosphere { get; }
        public CryoBay Cryo { get; }
        public ZoneId CryoZone { get; }
        public ShipMap Map { get; }
        public SpreadingFault Fault { get; }

        /// Reactor output this tick (after setpoint and thermal throttle) = grid supply.
        public float Power { get; private set; }
        /// Cooling actually delivered this tick (cooling output x its power satisfaction).
        public float CoolingCapacity { get; private set; }

        readonly ShipSystem _reactor, _lifeSupport, _cooling;
        readonly PowerConsumer _lifeSupportPower, _coolingPower;
        readonly float _systemFaultDecayPerSecond;

        public ShipSimulation(
            ShipSystems systems, ReactorModel reactorControl, ThermalModel thermal, AtmosphereModel atmosphere,
            CryoBay cryo, ZoneId cryoZone, ShipMap map, SpreadingFault fault, float systemFaultDecayPerSecond)
        {
            Systems = systems ?? throw new ArgumentNullException(nameof(systems));
            ReactorControl = reactorControl ?? throw new ArgumentNullException(nameof(reactorControl));
            Thermal = thermal ?? throw new ArgumentNullException(nameof(thermal));
            Atmosphere = atmosphere ?? throw new ArgumentNullException(nameof(atmosphere));
            Cryo = cryo ?? throw new ArgumentNullException(nameof(cryo));
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Fault = fault ?? throw new ArgumentNullException(nameof(fault));
            CryoZone = cryoZone;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;

            _reactor = systems[ShipSystemId.Reactor];
            _lifeSupport = systems[ShipSystemId.LifeSupport];
            _cooling = systems[ShipSystemId.Cooling];

            _lifeSupportPower = Grid.AddConsumer("Life Support", _lifeSupport.Config.PowerDemand);
            _coolingPower = Grid.AddConsumer("Cooling", _cooling.Config.PowerDemand);
        }

        public void Tick(float dt)
        {
            // 1. The fault spreads; faulted zones gnaw at the system they house.
            Fault.Tick(Map, dt);
            foreach (var zone in Map.AllZones)
            {
                if (!Fault.IsFaulted(zone)) continue;
                var sysId = Map.SystemAt(zone);
                if (sysId.HasValue && Systems.TryGet(sysId.Value, out var housed))
                    housed.ApplyDamage(_systemFaultDecayPerSecond * dt);
            }

            // 2. Entropy.
            foreach (var s in Systems) s.Decay(dt);

            // 3. Reactor output feeds the grid.
            Power = _reactor.UngatedOutput * ReactorControl.OutputSetpoint * Thermal.ReactorThrottle;
            Grid.SetSupply(Power);

            // 4. Heat.
            CoolingCapacity = _cooling.UngatedOutput * _coolingPower.Satisfaction;
            Thermal.Tick(Power, CoolingCapacity, dt);

            // 5. Meltdown is terminal for the reactor.
            ReactorControl.Tick(Thermal.ReactorTemp, dt);
            if (ReactorControl.HasMeltedDown) _reactor.Disable();

            // 6. Air.
            Atmosphere.Tick(_lifeSupport.UngatedOutput * _lifeSupportPower.Satisfaction, dt);

            // 7. Sleepers.
            Cryo.Tick(Atmosphere.Breathable(CryoZone) ? 1f : 0f, dt, Fault.IsFaulted(CryoZone), Thermal.CryoOverheating);
        }
    }
}
```

(Step 7's `? 1f : 0f` is exactly today's atmosphere-path behaviour; Task 5 replaces it with a bool.)

- [ ] **Step 4: Rewrite `ShipSimulationHost`**

Replace `Game/ShipSimulationHost.cs` entirely (field names unchanged so scene wiring survives):

```csharp
using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Builds the engine-free ShipSimulation from definition assets, ticks it, and publishes a few
    /// readouts to Soap. Every definition is required; if one is missing it logs which and disables
    /// itself rather than running a half-built ship. Callers use Simulation's parts directly.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] ShipSystemDefinition coolingDef;
        [SerializeField, Range(0f, 1f)] float reactorStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float lifeSupportStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float coolingStartCondition = 1f;
        [SerializeField] bool enableEntropy = true; // system decay over time

        [Header("Models")]
        [SerializeField] ReactorDefinition reactorDef;
        [SerializeField] ThermalDefinition thermalDef;
        [SerializeField] AtmosphereDefinition atmosphereDef;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Spreading fault")]
        [SerializeField] SpreadingFaultDefinition spreadingFault;
        [SerializeField] PlayerExposureDefinition exposureDef;
        [Tooltip("Seed the fault automatically at the definition's seedZone after seedDelay. Off = only seeded by code/bench.")]
        [SerializeField] bool autoSeedFault;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }
        public PlayerExposure Exposure { get; private set; }
        public ZoneId CurrentZone { get; set; } = ZoneId.Corridor;

        bool _seeded;

        void Awake()
        {
            if (!HasAllDefinitions()) { enabled = false; return; }

            var systems = new ShipSystems(new[]
            {
                new ShipSystem(ShipSystemId.Reactor, Config(reactor), reactorStartCondition),
                new ShipSystem(ShipSystemId.LifeSupport, Config(lifeSupport), lifeSupportStartCondition),
                new ShipSystem(ShipSystemId.Cooling, Config(coolingDef), coolingStartCondition),
            });

            var reactorControl = new ReactorModel(reactorDef.idleFloor, reactorDef.meltdownTemp, reactorDef.meltdownSeconds);
            var thermal = new ThermalModel(thermalDef.reactorHeatPerOutput, thermalDef.coolingPerCapacity,
                thermalDef.cryoHeatLoad, thermalDef.throttleStartTemp, thermalDef.throttleFloor,
                thermalDef.cryoOverheatThreshold);
            var atmosphere = new AtmosphereModel(atmosphereDef.managedZones,
                atmosphereDef.o2GenPerOutput, atmosphereDef.scrubPerOutput,
                atmosphereDef.o2ConsumptionPerZone, atmosphereDef.co2ProductionPerZone,
                atmosphereDef.o2Threshold, atmosphereDef.co2ToxicThreshold,
                atmosphereDef.reserveRefillRate, atmosphereDef.reserveFloodAmount,
                atmosphereDef.startingReserve);
            var cryo = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost,
                spreadingFault.cryoZoneSoulHazardSecondsPerSoul, thermalDef.cryoOverheatSecondsPerSoul);
            var fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);

            Simulation = new ShipSimulation(systems, reactorControl, thermal, atmosphere, cryo, ZoneId.CryoBay,
                ShipMap.Default(), fault, spreadingFault.systemFaultDecayPerSecond);
            Exposure = new PlayerExposure(exposureDef.riseRate, exposureDef.ventRate);
        }

        bool HasAllDefinitions()
        {
            bool ok = true;
            void Need(Object o, string field)
            {
                if (o != null) return;
                Debug.LogError($"[ShipSimulationHost] '{field}' is not assigned on {name}; simulation disabled.", this);
                ok = false;
            }
            Need(reactor, nameof(reactor));
            Need(lifeSupport, nameof(lifeSupport));
            Need(coolingDef, nameof(coolingDef));
            Need(reactorDef, nameof(reactorDef));
            Need(thermalDef, nameof(thermalDef));
            Need(atmosphereDef, nameof(atmosphereDef));
            Need(cryoBay, nameof(cryoBay));
            Need(spreadingFault, nameof(spreadingFault));
            Need(exposureDef, nameof(exposureDef));
            return ok;
        }

        ShipSystemConfig Config(ShipSystemDefinition def)
        {
            var c = def.ToConfig();
            return enableEntropy ? c : new ShipSystemConfig(c.MaxOutput, c.PowerDemand, 0f, c.RepairPerSecond);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (autoSeedFault && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
            {
                Simulation.Fault.Seed(spreadingFault.seedZone);
                _seeded = true;
            }

            Simulation.Tick(dt);
            Exposure.Tick(Simulation.Fault.IsFaulted(CurrentZone), dt);

            if (power) power.Value = Simulation.Power;
            if (soulsRemaining) soulsRemaining.Value = Simulation.Cryo.SoulsRemaining;
        }

        /// Purge the player's current zone, unless the player is overwhelmed by exposure.
        public void TryPurgeCurrentZone(float dt)
        {
            if (Simulation == null || Exposure.IsOverwhelmed) return;
            Simulation.Fault.PurgeTick(CurrentZone, dt);
        }
    }
}
```

- [ ] **Step 5: Rewrite `SystemsTestBench`**

Replace `Game/SystemsTestBench.cs` entirely:

```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// One scene to exercise the whole ship simulation by hand: every system as a row with fail/repair,
    /// plus the reactor, grid, atmosphere, thermal and fault controls, and a "player" you move between
    /// zones to watch exposure. No player, no art — a workbench. Systems rows come from the registry,
    /// so a new system shows up here automatically. Runs in Play mode.
    public sealed class SystemsTestBench : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;

        static readonly ZoneId[] Zones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        void OnGUI()
        {
            if (!host || host.Simulation == null)
            {
                GUI.Box(new Rect(10, 10, 320, 40), "Enter Play mode to drive the systems.");
                return;
            }
            var sim = host.Simulation;

            GUILayout.BeginArea(new Rect(10, 10, 470, 600), GUI.skin.box);
            GUILayout.Label("SHIP SYSTEMS — TEST BENCH");
            GUILayout.Space(6);

            GUILayout.Label("— SYSTEMS —");
            foreach (var s in sim.Systems) SystemRow(s);
            GUILayout.Space(4);

            GUILayout.Label("— REACTOR / GRID —");
            var rc = sim.ReactorControl;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Setpoint: {rc.OutputSetpoint:P0}", GUILayout.Width(220));
            if (GUILayout.Button("- ", GUILayout.Width(40))) rc.OutputSetpoint -= 0.1f;
            if (GUILayout.Button(" +", GUILayout.Width(40))) rc.OutputSetpoint += 0.1f;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Meltdown: {rc.MeltdownProgress:P0}   {(rc.HasMeltedDown ? "*** MELTED DOWN ***" : "")}");
            GUILayout.Label($"Power {sim.Power:0} / demand {sim.Grid.TotalDemand:0}   satisfaction {sim.Grid.Satisfaction:P0}");
            GUILayout.Space(8);

            GUILayout.Label("— CRYO —");
            GUILayout.Label($"Souls {sim.Cryo.SoulsRemaining}/{sim.Cryo.SoulsTotal}   {(sim.Cryo.AtRisk ? "AT RISK" : "stable")}");
            GUILayout.Space(8);

            GUILayout.Label("— ATMOSPHERE —");
            var atmo = sim.Atmosphere;
            GUILayout.Label($"O2 reserve: {atmo.O2Reserve:P0}");
            foreach (var z in atmo.Zones)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{z}: O2 {atmo.O2(z):P0}  CO2 {atmo.CO2(z):P0}  {(atmo.Breathable(z) ? "OK" : "FOUL")}", GUILayout.Width(280));
                bool m = atmo.IsMaintained(z);
                if (GUILayout.Button(m ? "maintained" : "OFF", GUILayout.Width(90))) atmo.SetMaintained(z, !m);
                if (GUILayout.Button("flood", GUILayout.Width(60))) atmo.FloodZone(z);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);

            GUILayout.Label("— THERMAL / COOLING —");
            var th = sim.Thermal;
            GUILayout.Label($"Cooling capacity : {sim.CoolingCapacity:0}");
            GUILayout.Label($"Reactor temp : {th.ReactorTemp:P0}   throttle {th.ReactorThrottle:P0}");
            GUILayout.Label($"Cryo temp    : {th.CryoTemp:P0}   {(th.CryoOverheating ? "OVERHEATING" : "")}");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Cooling to: reactor {th.ReactorShare:P0} / cryo {(1f - th.ReactorShare):P0}", GUILayout.Width(280));
            if (GUILayout.Button("<< reactor", GUILayout.Width(95))) th.ReactorShare += 0.1f;
            if (GUILayout.Button("cryo >>", GUILayout.Width(95))) th.ReactorShare -= 0.1f;
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            GUILayout.Label("— SPREADING FAULT —");
            foreach (var z in Zones)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{z}{(sim.Fault.IsFaulted(z) ? "  [FAULT]" : "")}", GUILayout.Width(200));
                if (GUILayout.Button("Seed", GUILayout.Width(70))) sim.Fault.Seed(z);
                if (GUILayout.RepeatButton("Purge (hold)", GUILayout.Width(150))) sim.Fault.PurgeTick(z, Time.deltaTime);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"Faulted zones: {sim.Fault.FaultedCount}   Extinguished: {sim.Fault.IsExtinguished}");
            GUILayout.Space(8);

            GUILayout.Label("— PLAYER POSITION (exposure) —");
            var ex = host.Exposure;
            GUILayout.Label($"In zone: {host.CurrentZone}   Exposure {ex.Value:P0}   {(ex.IsOverwhelmed ? "OVERWHELMED" : "")}");
            GUILayout.BeginHorizontal();
            foreach (var z in Zones)
                if (GUILayout.Button(z.ToString(), GUILayout.Width(110))) host.CurrentZone = z;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        static void SystemRow(ShipSystem s)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{s.Id}: {s.Condition:P0}  {(s.IsOnline ? "ONLINE" : "OFFLINE")}", GUILayout.Width(230));
            if (GUILayout.Button("Fail", GUILayout.Width(70))) s.Trip();
            if (GUILayout.Button("Restore", GUILayout.Width(90))) s.Restore();
            GUILayout.EndHorizontal();
        }
    }
}
```

(Setpoint/share writes rely on the models' own clamps — `ReactorModel` clamps to `[idleFloor,1]`, `ThermalModel` to `[0,1]` — which also fixes the old "bench shows 0% while model floors at 10%" nit.)

- [ ] **Step 6: Update the remaining Game call sites**

`Game/PlayerInteractor.cs` — replace the purge block at the end of `Update()`:

```csharp
            Purging = false;
            bool held = action != null && action.IsPressed();
            if (held && Current == null && host != null && host.Simulation != null)
            {
                int before = host.Simulation.Fault.FaultedCount;
                host.TryPurgeCurrentZone(Time.deltaTime);
                Purging = before > 0 && !host.Exposure.IsOverwhelmed;
            }
```
and change the class doc's last sentence to: `Holding while NOT aimed at an interactable purges the current zone if it is faulted.`

`Game/InstallPoint.cs` — replace the body after `_done = true;` in `Interact`:

```csharp
            _done = true;
            if (host != null && host.Simulation != null && host.Simulation.Systems.TryGet(system, out var s))
                s.Restore(); // bring it fully online in the sim
            if (installed != null) installed.Raise(system); // tell the AI / quests
```

`Game/FabricatorPoint.cs` — replace the `Powered` property (temporary; Task 6 moves it onto the grid):

```csharp
        bool Powered =>
            host != null && host.Simulation != null
            && host.Simulation.Systems.TryGet(powerSystem, out var s)
            && s.Condition >= powerThreshold;
```

`Game/QuestRunner.cs` — replace the `simHost` block in `PrimeCurrentState()`:

```csharp
            if (simHost != null && simHost.Simulation != null)
            {
                foreach (var s in simHost.Simulation.Systems)
                    Submit(QuestEvent.SystemCondition(s.Id, s.Condition));
                Submit(QuestEvent.ZoneEntered(simHost.CurrentZone));
            }
```

- [ ] **Step 7: Refresh, compile clean**

`read_console` errors → expected none. If any file still references `SystemFor`, `HasThermal`, `HasAtmosphere`, `HasReactorModel`, `SpreadingMode`, `IsOverwhelmed` on the host, `Oxygen`, or `CryoBay` (as a sim property), fix it:

```bash
grep -rnE "SystemFor|HasThermal|HasAtmosphere|HasReactorModel|SpreadingMode|host\.IsOverwhelmed|ExposureValue|sim\.Oxygen|\.CryoBay\.|IFaultDriver|ScriptedFaultDriver" Assets/_Project --include=*.cs
```
Expected: no output.

- [ ] **Step 8: Run all EditMode tests** — all pass.

- [ ] **Step 9: Wire the TestLevel host and re-save both scenes**

`TestLevel`'s host has `spreadingFault` and `exposureDef` unassigned; the host now requires them. Open `Assets/_Project/Scenes/TestLevel.unity` (`manage_scene` load), and via `execute_code`:

```csharp
var host = UnityEngine.Object.FindFirstObjectByType<Ship.ShipSimulationHost>();
var so = new UnityEditor.SerializedObject(host);
so.FindProperty("spreadingFault").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/_Project/Data/SpreadingFault.asset");
so.FindProperty("exposureDef").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/_Project/Data/PlayerExposure.asset");
so.FindProperty("autoSeedFault").boolValue = false;
so.ApplyModifiedProperties();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(host.gameObject.scene);
return host.name;
```

Then load `SystemsTest.unity`, run the same snippet **without** the two asset assignments (only `autoSeedFault = false`, mark dirty, save) so removed fields are dropped from the YAML. Verify:

```bash
grep -E "^  (spreadingFault|exposureDef|autoSeedFault|enableFault|enableCooling|externalSeed|oxygen):" Assets/_Project/Scenes/TestLevel.unity Assets/_Project/Scenes/SystemsTest.unity
```
Expected: `spreadingFault`/`exposureDef` assigned (non-zero fileID) and `autoSeedFault: 0` in both; no `enableFault`/`enableCooling`/`externalSeed`/`oxygen` lines.

- [ ] **Step 10: Smoke both scenes in Play mode**

For each of `SystemsTest` and `TestLevel`: enter play mode (`manage_editor` play), pump ~120 frames (`execute_code` looping `UnityEditor.EditorApplication.QueuePlayerLoopUpdate()`), then `execute_code`:

```csharp
var h = UnityEngine.Object.FindFirstObjectByType<Ship.ShipSimulationHost>();
var s = h.Simulation;
return s == null ? "NULL SIM" :
  $"power={s.Power} sat={s.Grid.Satisfaction} rTemp={s.Thermal.ReactorTemp} souls={s.Cryo.SoulsRemaining} cryoOK={s.Atmosphere.Breathable(Ship.Systems.ZoneId.CryoBay)} faulted={s.Fault.FaultedCount}";
```
Expected: sim not null; `SystemsTest` power=100 sat=1; `TestLevel` power=50 sat=0.5 (reactor starts at 0.5); souls=50; faulted=0. `read_console` → no errors. Exit play mode.

- [ ] **Step 11: Commit**

```bash
git add Assets/_Project/Systems/ShipSimulation.cs Assets/_Project/Systems/Tests/SimBuilder.cs Assets/_Project/Systems/Tests/SimBuilder.cs.meta \
        Assets/_Project/Systems/Tests/ShipSimulationTests.cs Assets/_Project/Systems/Tests/ShipSimulationFaultTests.cs \
        Assets/_Project/Systems/Tests/ShipSimulationReactorTests.cs Assets/_Project/Systems/Tests/ShipSimulationThermalTests.cs \
        Assets/_Project/Systems/Tests/ShipSimulationAtmosphereTests.cs \
        Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/SystemsTestBench.cs Assets/_Project/Game/PlayerInteractor.cs \
        Assets/_Project/Game/InstallPoint.cs Assets/_Project/Game/FabricatorPoint.cs Assets/_Project/Game/QuestRunner.cs \
        Assets/_Project/Scenes/TestLevel.unity Assets/_Project/Scenes/SystemsTest.unity
git commit -m "refactor(sim): required-parts ShipSimulation + PowerGrid; slim host; callers use parts directly

Drops the opt-in/nullable models, legacy single-oxygen path and scripted fault driver.
Host only builds + ticks; SystemFor replaced by the ShipSystems registry; InstallPoint uses Restore().

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: `CryoBay` takes a breathability bool; one death-clock helper

**Files:**
- Modify: `Assets/_Project/Systems/CryoBay.cs`, `Assets/_Project/Systems/ShipSimulation.cs` (step 7 line), `Assets/_Project/Systems/Tests/SimBuilder.cs` (Cryo default), `Assets/_Project/Game/ShipSimulationHost.cs` (CryoBay construction), `Assets/_Project/Game/CryoBayDefinition.cs`
- Test: `Assets/_Project/Systems/Tests/CryoBayTests.cs`, `Assets/_Project/Systems/Tests/CryoBayHazardTests.cs` (rewrite both)

**Interfaces:**
- Consumes: `ShipSimulation` (Task 4).
- Produces: `CryoBay(int soulsTotal, float unbreathableSecondsPerSoul, float zoneHazardSecondsPerSoul, float overheatSecondsPerSoul)`; `void Tick(bool breathable, bool zoneHazard, bool overheating, float dt)`; unchanged `SoulsTotal`, `SoulsLost`, `SoulsRemaining`, `AtRisk`. `CryoBayDefinition` loses `oxygenThreshold`.

- [ ] **Step 1: Rewrite the tests**

`Systems/Tests/CryoBayTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class CryoBayTests
    {
        static CryoBay Bay(int souls = 50, float unbreathable = 2f, float hazard = 1f, float overheat = 1f) =>
            new CryoBay(souls, unbreathable, hazard, overheat);

        [Test]
        public void Breathable_air_loses_no_souls()
        {
            var bay = Bay();
            for (int i = 0; i < 100; i++) bay.Tick(true, false, false, 0.1f);
            Assert.AreEqual(50, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void Unbreathable_air_loses_souls_over_time()
        {
            var bay = Bay();
            for (int i = 0; i < 100; i++) bay.Tick(false, false, false, 0.1f); // 10s at 2s/soul
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Recovering_air_resets_the_tolerance_window()
        {
            var bay = Bay();
            for (int i = 0; i < 15; i++) bay.Tick(false, false, false, 0.1f); // 1.5s, none lost
            Assert.AreEqual(0, bay.SoulsLost);
            bay.Tick(true, false, false, 0.1f);                                // recover -> reset
            for (int i = 0; i < 15; i++) bay.Tick(false, false, false, 0.1f); // 1.5s again
            Assert.AreEqual(0, bay.SoulsLost);
        }

        [Test]
        public void Souls_clamp_at_zero()
        {
            var bay = Bay(souls: 3, unbreathable: 1f);
            for (int i = 0; i < 1000; i++) bay.Tick(false, true, true, 0.1f); // every cause at once
            Assert.AreEqual(0, bay.SoulsRemaining);
            Assert.AreEqual(3, bay.SoulsLost);
        }

        [Test]
        public void Overheating_loses_souls_with_breathable_air()
        {
            var bay = Bay(souls: 10);
            bay.Tick(true, false, true, 1f);
            Assert.AreEqual(9, bay.SoulsRemaining);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Not_overheating_preserves_souls()
        {
            var bay = Bay(souls: 10);
            bay.Tick(true, false, false, 5f);
            Assert.AreEqual(10, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void Causes_stack()
        {
            var bay = Bay(souls: 10, unbreathable: 1f, hazard: 1f, overheat: 1f);
            bay.Tick(false, true, true, 1f); // one soul from each cause
            Assert.AreEqual(3, bay.SoulsLost);
        }
    }
}
```

`Systems/Tests/CryoBayHazardTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class CryoBayHazardTests
    {
        [Test]
        public void Zone_hazard_loses_souls_even_with_breathable_air()
        {
            var bay = new CryoBay(50, 2f, 1f, 1f);
            for (int i = 0; i < 50; i++) bay.Tick(true, true, false, 0.1f); // 5s of hazard
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void ApplyDamage_lowers_system_condition_and_clamps_at_zero()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            s.ApplyDamage(0.4f);
            Assert.AreEqual(0.6f, s.Condition, 0.001f);
            s.ApplyDamage(5f);
            Assert.AreEqual(0f, s.Condition, 0.001f);
        }
    }
}
```

In `Systems/Tests/SimBuilder.cs` change the Cryo default to:
```csharp
        public CryoBay Cryo = new CryoBay(50, 2f, 1f, 1f);
```

- [ ] **Step 2: Refresh, confirm compile fails** (no matching `CryoBay` ctor / `Tick` overload).

- [ ] **Step 3: Implement**

Replace `Systems/CryoBay.cs` entirely:

```csharp
namespace Ship.Systems
{
    /// A bank of sleepers. Souls die from three independent causes, each on its own clock:
    /// unbreathable air, the fault occupying the cryo room, and overheating. A clock runs only while
    /// its cause is active and resets the moment it clears (a tolerance window, not a debt).
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        DeathClock _unbreathable, _hazard, _overheat;

        public CryoBay(int soulsTotal, float unbreathableSecondsPerSoul, float zoneHazardSecondsPerSoul,
            float overheatSecondsPerSoul)
        {
            SoulsTotal = soulsTotal < 0 ? 0 : soulsTotal;
            _unbreathable = new DeathClock(unbreathableSecondsPerSoul);
            _hazard = new DeathClock(zoneHazardSecondsPerSoul);
            _overheat = new DeathClock(overheatSecondsPerSoul);
        }

        public void Tick(bool breathable, bool zoneHazard, bool overheating, float dt)
        {
            Kill(_unbreathable.Advance(!breathable, dt));
            Kill(_hazard.Advance(zoneHazard, dt));
            Kill(_overheat.Advance(overheating, dt));

            if (SoulsLost >= SoulsTotal) { _unbreathable.Reset(); _hazard.Reset(); _overheat.Reset(); }
            AtRisk = !breathable || zoneHazard || overheating;
        }

        void Kill(int souls)
        {
            SoulsLost += souls;
            if (SoulsLost > SoulsTotal) SoulsLost = SoulsTotal;
        }

        /// Accumulates time while a cause is active; each full interval costs one soul.
        struct DeathClock
        {
            const float MinSecondsPerSoul = 0.01f; // guards a zero/negative interval from looping forever
            readonly float _secondsPerSoul;
            float _timer;

            public DeathClock(float secondsPerSoul)
            {
                _secondsPerSoul = secondsPerSoul < MinSecondsPerSoul ? MinSecondsPerSoul : secondsPerSoul;
                _timer = 0f;
            }

            public int Advance(bool active, float dt)
            {
                if (!active) { _timer = 0f; return 0; }
                _timer += dt;
                int souls = 0;
                while (_timer >= _secondsPerSoul) { _timer -= _secondsPerSoul; souls++; }
                return souls;
            }

            public void Reset() => _timer = 0f;
        }
    }
}
```

(`DeathClock` fields are deliberately not `readonly` on `CryoBay` — they're mutable structs updated in place.)

In `Systems/ShipSimulation.cs`, step 7 becomes:
```csharp
            // 7. Sleepers.
            Cryo.Tick(Atmosphere.Breathable(CryoZone), Fault.IsFaulted(CryoZone), Thermal.CryoOverheating, dt);
```

In `Game/ShipSimulationHost.cs`, the CryoBay construction becomes:
```csharp
            var cryo = new CryoBay(cryoBay.soulsTotal, cryoBay.secondsPerSoulLost,
                spreadingFault.cryoZoneSoulHazardSecondsPerSoul, thermalDef.cryoOverheatSecondsPerSoul);
```

Replace `Game/CryoBayDefinition.cs` entirely:
```csharp
using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Cryo Bay Definition", fileName = "CryoBayDefinition")]
    public sealed class CryoBayDefinition : ScriptableObject
    {
        [Min(1)] public int soulsTotal = 50;
        [Tooltip("Seconds of unbreathable air per soul lost.")]
        [Min(0.1f)] public float secondsPerSoulLost = 2f;
    }
}
```

- [ ] **Step 4: Refresh, compile clean, run all EditMode tests** — all pass.

- [ ] **Step 5: Drop the dead field from the asset**

`execute_code`:
```csharp
var a = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/_Project/Data/CryoBayA.asset");
UnityEditor.EditorUtility.SetDirty(a);
UnityEditor.AssetDatabase.SaveAssets();
return a.name;
```
Then `grep oxygenThreshold Assets/_Project/Data/CryoBayA.asset` → expected: no output.

- [ ] **Step 6: Commit**

```bash
git add Assets/_Project/Systems/CryoBay.cs Assets/_Project/Systems/ShipSimulation.cs Assets/_Project/Systems/Tests/SimBuilder.cs \
        Assets/_Project/Systems/Tests/CryoBayTests.cs Assets/_Project/Systems/Tests/CryoBayHazardTests.cs \
        Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/CryoBayDefinition.cs Assets/_Project/Data/CryoBayA.asset
git commit -m "refactor(cryo): CryoBay takes breathability as a bool; one DeathClock for all three causes

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: Fabricator draws from the power grid

**Files:**
- Modify: `Assets/_Project/Game/FabricatorPoint.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationGridTests.cs` (new — locks the TestLevel tuning)
- Scene: `Assets/_Project/Scenes/TestLevel.unity` (fabricator `powerThreshold`)

**Interfaces:**
- Consumes: `ShipSimulation.Grid`, `PowerGrid.AddConsumer/RemoveConsumer`, `PowerConsumer.IsPowered` (Tasks 3–4); `SimBuilder` (Task 4/5).
- Produces: `FabricatorPoint` fields `recipe`, `host`, `powerDemand` (default 0), `powerThreshold` (default 0.75). `powerSystem` removed.

**Tuning rationale (TestLevel, real asset values):** demand = life support 60 + cooling 40 = 100. Reactor starts at 0.5 → supply 50 → satisfaction **0.5** before the power cell is installed; after install supply 100 → **1.0**. A threshold of **0.75** gates cleanly between the two. Fabricator `powerDemand` stays **0**: `ThermalModel` has no passive dissipation (known deferred issue), so at full load the reactor sits exactly at heat balance (0.003×100 heat = 0.006×50 cooling share); any steady extra demand lowers grid satisfaction → less cooling → the reactor heats without bound and melts down (demand 10 → +0.027/s, meltdown in ~50s). Raise it only after the dissipation fix.

- [ ] **Step 1: Write the failing test (TestLevel tuning lock)**

Create `Systems/Tests/ShipSimulationGridTests.cs`:

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    /// Locks the TestLevel power-gating tuning with the real asset values
    /// (Reactor/LifeSupport/Cooling/Thermal/ReactorModelTuning/Atmosphere/CryoBayA .asset).
    public sealed class ShipSimulationGridTests
    {
        const float FabricatorThreshold = 0.75f;

        static SimBuilder TestLevel() => new SimBuilder
        {
            ReactorMaxOutput = 100f, ReactorCondition = 0.5f,
            LifeSupportMaxOutput = 0.2f, LifeSupportDemand = 60f, LifeSupportCondition = 0.5f,
            CoolingMaxOutput = 100f, CoolingDemand = 40f, CoolingCondition = 1f,
            Thermal = new ThermalModel(0.003f, 0.006f, 0.05f, 0.7f, 0.2f, 0.7f),
            ReactorControl = new ReactorModel(0.1f, 0.95f, 10f),
        };

        [Test]
        public void Fabricator_is_unpowered_before_the_reactor_is_restored()
        {
            var sim = TestLevel().Build();
            var fab = sim.Grid.AddConsumer("Fabricator", 0f);
            SimBuilder.Advance(sim, 5f);
            Assert.AreEqual(0.5f, sim.Grid.Satisfaction, 1e-3);
            Assert.IsFalse(fab.IsPowered(FabricatorThreshold));
        }

        [Test]
        public void Fabricator_is_powered_after_restore_and_reactor_stays_safe()
        {
            var sim = TestLevel().Build();
            var fab = sim.Grid.AddConsumer("Fabricator", 0f);
            SimBuilder.Advance(sim, 5f);
            sim.Systems[ShipSystemId.Reactor].Restore(); // the power-cell install
            SimBuilder.Advance(sim, 120f);
            Assert.IsTrue(fab.IsPowered(FabricatorThreshold));
            Assert.Less(sim.Thermal.ReactorTemp, 0.7f, "reactor must not creep toward throttle/meltdown");
            Assert.IsFalse(sim.ReactorControl.HasMeltedDown);
        }

        [Test]
        public void Extra_steady_demand_melts_the_reactor_without_dissipation()
        {
            // Documents WHY fabricator powerDemand is 0 until ThermalModel gets passive dissipation.
            var sim = TestLevel().Build();
            sim.Grid.AddConsumer("Fabricator", 10f);
            sim.Systems[ShipSystemId.Reactor].Restore();
            SimBuilder.Advance(sim, 120f);
            Assert.IsTrue(sim.ReactorControl.HasMeltedDown);
        }
    }
}
```

- [ ] **Step 2: Run the tests**

These exercise only existing sim code, so they should **pass** immediately — they lock tuning rather than drive new sim code. If `Fabricator_is_powered_after_restore_and_reactor_stays_safe` or `Extra_steady_demand_melts_the_reactor_without_dissipation` fails, STOP: the rationale above is wrong for the real values; report the observed `ReactorTemp`/`Satisfaction` instead of retuning silently. Cross-check the values against the assets:
```bash
cd Assets/_Project/Data && grep -hE "maxOutput|powerDemand|reactorHeat|coolingPer|cryoHeat|throttle|cryoOverheatThreshold|idleFloor|meltdown" Reactor.asset LifeSupport.asset Cooling.asset Thermal.asset ReactorModelTuning.asset
grep -E "(reactor|lifeSupport|cooling)StartCondition" ../Scenes/TestLevel.unity
```

- [ ] **Step 3: Move `FabricatorPoint` onto the grid**

Replace `Game/FabricatorPoint.cs` entirely:

```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// A fabrication machine: turns raw materials into a named part — but only when the grid feeds it.
    /// It registers as a consumer on the ship's power grid and runs when its satisfaction meets the
    /// threshold, so it comes alive once the reactor's restored. Press to fabricate: consumes the
    /// recipe's inputs from the actor's inventory and produces the output. The middle of the supply
    /// chain: scavenge → FABRICATE → install. Reads the actor's inventory — never holds the player.
    public sealed class FabricatorPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] FabricationRecipe recipe;
        [SerializeField] ShipSimulationHost host;
        [Tooltip("Steady draw on the grid. Keep 0 until ThermalModel has passive dissipation — any steady " +
                 "extra load past the reactor's heat balance melts it down.")]
        [SerializeField, Min(0f)] float powerDemand = 0f;
        [SerializeField, Range(0f, 1f)] float powerThreshold = 0.75f;

        PowerConsumer _power;

        // Start, not OnEnable: the host builds the sim in its Awake, and every Awake runs before any Start.
        void Start()
        {
            if (host != null && host.Simulation != null)
                _power = host.Simulation.Grid.AddConsumer(name, powerDemand);
        }

        void OnDestroy()
        {
            if (_power != null && host != null && host.Simulation != null)
                host.Simulation.Grid.RemoveConsumer(_power);
        }

        bool Powered => _power != null && _power.IsPowered(powerThreshold);

        bool HasInputs(IInteractor actor)
            => recipe != null && recipe.input != null && actor != null && actor.Inventory != null
               && actor.Inventory.Count(recipe.input) >= recipe.inputCount;

        public InteractionKind Kind => InteractionKind.Press;
        public bool CanInteract(IInteractor actor) => recipe != null && recipe.output != null && Powered && HasInputs(actor);

        public string GetPrompt(IInteractor actor)
        {
            if (recipe == null || recipe.output == null) return "Fabricator";
            if (!Powered) return "Fabricator — no power";
            if (!HasInputs(actor)) return $"Need: {recipe.inputCount} {recipe.input.Label}";
            return $"Fabricate {recipe.output.Label}";
        }

        public void Interact(IInteractor actor, float dt)
        {
            if (!CanInteract(actor)) return;
            if (!actor.Inventory.Remove(recipe.input, recipe.inputCount)) return; // consume raw materials
            actor.Inventory.Add(recipe.output, recipe.outputCount);                // produce the part
        }
    }
}
```

- [ ] **Step 4: Refresh, compile clean; set the scene threshold**

The scene still serializes `powerThreshold: 0.9`. Load `TestLevel.unity`, `execute_code`:

```csharp
var fab = UnityEngine.Object.FindFirstObjectByType<Ship.FabricatorPoint>();
var so = new UnityEditor.SerializedObject(fab);
so.FindProperty("powerThreshold").floatValue = 0.75f;
so.FindProperty("powerDemand").floatValue = 0f;
so.ApplyModifiedProperties();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(fab.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(fab.gameObject.scene);
return fab.name;
```
Verify: `grep -E "powerThreshold|powerDemand|powerSystem" Assets/_Project/Scenes/TestLevel.unity` → `powerThreshold: 0.75`, `powerDemand: 0`, no `powerSystem`.

- [ ] **Step 5: Run all EditMode tests** — all pass.

- [ ] **Step 6: In-scene check (real scene, real values)**

Play `TestLevel`, pump ~60 frames, then `execute_code`:
```csharp
var fab = UnityEngine.Object.FindFirstObjectByType<Ship.FabricatorPoint>();
var h = UnityEngine.Object.FindFirstObjectByType<Ship.ShipSimulationHost>();
string before = fab.GetPrompt(null);
h.Simulation.Systems[Ship.Systems.ShipSystemId.Reactor].Restore();
for (int i = 0; i < 30; i++) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
return before + " || sat=" + h.Simulation.Grid.Satisfaction;
```
then (separate call, after frames have pumped):
```csharp
var fab = UnityEngine.Object.FindFirstObjectByType<Ship.FabricatorPoint>();
var h = UnityEngine.Object.FindFirstObjectByType<Ship.ShipSimulationHost>();
return fab.GetPrompt(null) + " || sat=" + h.Simulation.Grid.Satisfaction;
```
Expected: first `before` = `Fabricator — no power`; second prompt = `Need: <n> <Scrap label>` with `sat=1`. `read_console` clean. Exit play mode.

- [ ] **Step 7: Commit**

```bash
git add Assets/_Project/Game/FabricatorPoint.cs Assets/_Project/Scenes/TestLevel.unity \
        Assets/_Project/Systems/Tests/ShipSimulationGridTests.cs Assets/_Project/Systems/Tests/ShipSimulationGridTests.cs.meta
git commit -m "feat(game): fabricator is a power-grid consumer (gates on satisfaction, not reactor condition)

TestLevel: threshold 0.75 (0.5 before reactor install, 1.0 after); demand 0 until thermal
dissipation exists — tests lock both the gating and the meltdown hazard of extra load.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: Final verification and docs

**Files:**
- Modify: `CLAUDE.md`

**Interfaces:**
- Consumes: everything above.
- Produces: verified, documented end state.

- [ ] **Step 1: Success-criteria greps**

```bash
grep -rnE "SystemFor|IFaultDriver|ScriptedFaultDriver|Ship\.AI|MissionDirector|Repair\(9999|sim\.Oxygen|\.Oxygen\b|HasThermal|HasAtmosphere|HasReactorModel|oxygenThreshold" Assets/_Project --include=*.cs --include=*.asmdef --include=*.unity --include=*.asset
grep -nE "!= null \?|_thermal|_atmosphere|_reactorModel" Assets/_Project/Systems/ShipSimulation.cs
```
Expected: both print nothing.

- [ ] **Step 2: Full EditMode run** — all green; record the count.

- [ ] **Step 3: Full TestLevel play-through (real loop)**

In Play mode on `TestLevel`, drive the 4-quest campaign through the real interaction path (Starter Assets player + `PlayerInteractor`): pick up the power cell → install at reactor → pick up scrap → fabricate the air filter → install at life support. If driving the player via MCP is impractical, ask the user to play it and report. Expected: each quest completes in order, the final AI line shows, fabricator shows "no power" until the reactor install, console has no errors.

- [ ] **Step 4: SystemsTest bench pass**

In Play mode on `SystemsTest`, via `execute_code` exercise each control path the bench uses: setpoint ±, `Thermal.ReactorShare` ±, `Atmosphere.SetMaintained`/`FloodZone`, `Systems[..].Trip()/Restore()`, `Fault.Seed`/`PurgeTick`, `host.CurrentZone`. Expected: values move as labelled; no exceptions in console.

- [ ] **Step 5: "Add a 5th system" walkthrough**

Write (in the final review notes, not code) the exact touch list for a hypothetical `Hull` system: `ShipSystemId` enum value · a `HullModel` file · one entry in the host's `ShipSystems` array (+ its definition field) · one line in `ShipSimulation.Tick` (+ a grid consumer if it draws power) · a bench row appears automatically. Confirm nothing else would need editing; if something would, report it.

- [ ] **Step 6: Update `CLAUDE.md`**

- "Unity 6 (6000.4.2f1) / URP 17.4" → "Unity 6 (6000.6.4f1) / URP 17.6".
- Replace the **Not yet imported** Starter Assets paragraph with: `**Starter Assets – FirstPerson** is imported (deprecated upstream; used only for the greybox player — to be replaced by our own walk + 0-g controller).`
- Under **Assembly definitions**, add: `Current assemblies: Ship.Systems (engine-free sim), Ship.Game (MonoBehaviour seams, quests, interaction), each with an EditMode test asmdef.`

- [ ] **Step 7: Commit**

```bash
git add CLAUDE.md
git commit -m "docs: CLAUDE.md — editor/URP versions, Starter Assets status, current assemblies

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
