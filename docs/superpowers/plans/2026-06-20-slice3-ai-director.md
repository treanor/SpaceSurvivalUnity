# Slice 3 — The AI Director — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An engine-free objective state machine (the "AI director") that drives slices 1+2 as a guided, voiced, 4-beat scenario with a real start→win, playable in a new `Slice3.unity`.

**Architecture:** A pure-C# `MissionDirector` in a new engine-free `Ship.AI` asmdef holds an authored 4-beat arc; each beat completes by reading a `ShipSnapshot` of real sim state (never a timer/button), and the director *causes* the acute fault via a `SeedFault` command on the fault beat's entry. A thin `MissionDirectorHost` MonoBehaviour in `Ship.Game` builds the snapshot from `ShipSimulationHost`, ticks the director, applies the command, and exposes objective/subtitle/waypoint state for greybox presentation to read directly.

**Tech Stack:** Unity 6 (6000.4.2f1), C# (~9), Unity Test Framework (EditMode/NUnit), Obvious Soap (existing), driven through MCP for Unity.

## Global Constraints

- Engine-free game logic lives in plain C# under its own asmdef; MonoBehaviours are thin seams. (`Ship.AI` references only `Ship.Systems`; depend graph stays `Ship.Game → Ship.AI → Ship.Systems`, one-directional.)
- The plain-C# model is the priority unit-test target; MonoBehaviour seams are verified by compile + the live feel-pass, not unit tests.
- No new traversal/interaction code — the director only *observes* outcomes of the existing `PlayerInteractor` repair/purge and `ZoneVolume` current-zone tracking.
- Greybox-first: no art/audio. AI "voice" is text subtitles; objective is a HUD string; waypoint is a primitive marker.
- Pace stays slow except the fault spike (entropy is the grind). Tuning numbers may be cranked for test speed only.
- Backward compatibility: `Slice1.unity` and `Slice2.unity` must keep working unchanged (25/25 EditMode tests stay green). New serialized fields default to current behaviour.
- After any script create/edit, check `read_console` for clean compile before using new types; poll `editor_state.isCompiling` for domain-reload completion. Paths under `Assets/`, forward slashes. Commit `.meta` files alongside assets.
- Branch: `slice-3-ai-director` (already created off `main`; spec already committed there).

---

## File Structure

**New (`Ship.AI`, engine-free):**
- `Assets/_Project/AI/Ship.AI.asmdef` — references `Ship.Systems`.
- `Assets/_Project/AI/ShipSnapshot.cs` — read-only struct: what the director may see each tick.
- `Assets/_Project/AI/DirectorCommand.cs` — `DirectorCommandKind` enum + `DirectorCommand` struct (`None` | `SeedFault(zone)`).
- `Assets/_Project/AI/DirectorState.cs` — what `MissionDirector.Tick` returns.
- `Assets/_Project/AI/MissionDirector.cs` — the brain: authored beats + `Tick`.
- `Assets/_Project/AI/Tests/Ship.AI.Tests.asmdef` — references `Ship.AI`, `Ship.Systems`.
- `Assets/_Project/AI/Tests/MissionDirectorTests.cs` — the unit suite.

**Modified (`Ship.Game`):**
- `Assets/_Project/Game/Ship.Game.asmdef` — add `Ship.AI` reference.
- `Assets/_Project/Game/ShipSimulationHost.cs` — add `externalSeed` flag + degraded start-condition fields (defaults preserve current behaviour).
- `Assets/_Project/Game/SliceOutcome.cs` — optional director-complete → `Held`.

**New (`Ship.Game`, thin seams):**
- `Assets/_Project/Game/MissionDirectorHost.cs` — ticks the director, applies command, exposes objective/subtitles/target.
- `Assets/_Project/Game/DirectorHud.cs` — IMGUI objective line + subtitle queue.
- `Assets/_Project/Game/WaypointMarker.cs` — enables a primitive marker over the target zone's transform.

**New scene:**
- `Assets/_Project/Scenes/Slice3.unity` (+ `.meta`).

---

## Task 1: `Ship.AI` assembly + value types

Establishes the engine-free assembly and the three value types the director and host exchange. Reviewer gate: assemblies compile, types construct, depend graph correct.

**Files:**
- Create: `Assets/_Project/AI/Ship.AI.asmdef`
- Create: `Assets/_Project/AI/ShipSnapshot.cs`
- Create: `Assets/_Project/AI/DirectorCommand.cs`
- Create: `Assets/_Project/AI/DirectorState.cs`
- Create: `Assets/_Project/AI/Tests/Ship.AI.Tests.asmdef`
- Test: `Assets/_Project/AI/Tests/MissionDirectorTests.cs` (created here with one construction test; expanded in Task 2)

**Interfaces:**
- Produces:
  - `Ship.AI.ShipSnapshot` — `readonly struct`, ctor `(float power, float oxygen, float reactorCondition, float lifeSupportCondition, int faultedZoneCount, bool isFaultExtinguished, Ship.Systems.ZoneId currentZone, int soulsRemaining)`; public readonly fields of the same names (PascalCase): `Power, Oxygen, ReactorCondition, LifeSupportCondition, FaultedZoneCount, IsFaultExtinguished, CurrentZone, SoulsRemaining`.
  - `Ship.AI.DirectorCommandKind` — `enum { None, SeedFault }`.
  - `Ship.AI.DirectorCommand` — `readonly struct`; fields `DirectorCommandKind Kind`, `Ship.Systems.ZoneId Zone`; `static readonly DirectorCommand None`; `static DirectorCommand SeedFault(Ship.Systems.ZoneId zone)`.
  - `Ship.AI.DirectorState` — `readonly struct`; ctor `(int currentBeat, string objectiveText, bool hasTarget, Ship.Systems.ZoneId target, string[] newLines, DirectorCommand command, bool isComplete)`; public readonly fields `CurrentBeat, ObjectiveText, HasTarget, Target, NewLines, Command, IsComplete`.

- [ ] **Step 1: Create the `Ship.AI` asmdef**

Create `Assets/_Project/AI/Ship.AI.asmdef`:

```json
{
  "name": "Ship.AI",
  "rootNamespace": "Ship.AI",
  "references": ["Ship.Systems"],
  "autoReferenced": true
}
```

- [ ] **Step 2: Create `ShipSnapshot.cs`**

```csharp
using Ship.Systems;

namespace Ship.AI
{
    /// The read-only view of ship state the director is allowed to see each tick.
    /// Built by the host from ShipSimulation; the director never touches the sim.
    public readonly struct ShipSnapshot
    {
        public readonly float Power;
        public readonly float Oxygen;
        public readonly float ReactorCondition;
        public readonly float LifeSupportCondition;
        public readonly int FaultedZoneCount;
        public readonly bool IsFaultExtinguished;
        public readonly ZoneId CurrentZone;
        public readonly int SoulsRemaining;

        public ShipSnapshot(
            float power, float oxygen, float reactorCondition, float lifeSupportCondition,
            int faultedZoneCount, bool isFaultExtinguished, ZoneId currentZone, int soulsRemaining)
        {
            Power = power;
            Oxygen = oxygen;
            ReactorCondition = reactorCondition;
            LifeSupportCondition = lifeSupportCondition;
            FaultedZoneCount = faultedZoneCount;
            IsFaultExtinguished = isFaultExtinguished;
            CurrentZone = currentZone;
            SoulsRemaining = soulsRemaining;
        }
    }
}
```

- [ ] **Step 3: Create `DirectorCommand.cs`**

```csharp
using Ship.Systems;

namespace Ship.AI
{
    public enum DirectorCommandKind { None, SeedFault }

    /// The director's only way to affect the world. The host executes it.
    public readonly struct DirectorCommand
    {
        public readonly DirectorCommandKind Kind;
        public readonly ZoneId Zone;

        DirectorCommand(DirectorCommandKind kind, ZoneId zone)
        {
            Kind = kind;
            Zone = zone;
        }

        public static readonly DirectorCommand None = new DirectorCommand(DirectorCommandKind.None, default);
        public static DirectorCommand SeedFault(ZoneId zone) => new DirectorCommand(DirectorCommandKind.SeedFault, zone);
    }
}
```

- [ ] **Step 4: Create `DirectorState.cs`**

```csharp
using Ship.Systems;

namespace Ship.AI
{
    /// What MissionDirector.Tick returns each tick. NewLines is empty except on a
    /// beat transition (and the very first tick), so subtitles aren't re-emitted.
    public readonly struct DirectorState
    {
        public readonly int CurrentBeat;
        public readonly string ObjectiveText;
        public readonly bool HasTarget;
        public readonly ZoneId Target;
        public readonly string[] NewLines;
        public readonly DirectorCommand Command;
        public readonly bool IsComplete;

        public DirectorState(
            int currentBeat, string objectiveText, bool hasTarget, ZoneId target,
            string[] newLines, DirectorCommand command, bool isComplete)
        {
            CurrentBeat = currentBeat;
            ObjectiveText = objectiveText;
            HasTarget = hasTarget;
            Target = target;
            NewLines = newLines;
            Command = command;
            IsComplete = isComplete;
        }
    }
}
```

- [ ] **Step 5: Create the test asmdef** `Assets/_Project/AI/Tests/Ship.AI.Tests.asmdef`

```json
{
  "name": "Ship.AI.Tests",
  "rootNamespace": "Ship.AI.Tests",
  "references": ["Ship.AI", "Ship.Systems", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
  "includePlatforms": ["Editor"],
  "overrideReferences": true,
  "precompiledReferences": ["nunit.framework.dll"],
  "autoReferenced": false,
  "defineConstraints": ["UNITY_INCLUDE_TESTS"]
}
```

- [ ] **Step 6: Write a construction test** in `Assets/_Project/AI/Tests/MissionDirectorTests.cs`

```csharp
using NUnit.Framework;
using Ship.Systems;

namespace Ship.AI.Tests
{
    public sealed class MissionDirectorTests
    {
        static ShipSnapshot Snap(
            float reactor = 0f, float lifeSupport = 0f, float oxygen = 1f,
            int faulted = 0, bool extinguished = true,
            ZoneId zone = ZoneId.Reactor, int souls = 100, float power = 0f) =>
            new ShipSnapshot(power, oxygen, reactor, lifeSupport, faulted, extinguished, zone, souls);

        [Test]
        public void Snapshot_exposes_its_fields()
        {
            var s = Snap(reactor: 0.5f, souls: 42);
            Assert.AreEqual(0.5f, s.ReactorCondition, 1e-4);
            Assert.AreEqual(42, s.SoulsRemaining);
        }
    }
}
```

- [ ] **Step 7: Compile + run the test via MCP**

Refresh Unity, wait for `editor_state.isCompiling == false`, check `read_console` (filter Error) is clean. Run EditMode tests (`run_tests` testMode `EditMode`, poll `get_test_job`).
Expected: compile clean; `Snapshot_exposes_its_fields` PASS; existing 25 still green (26 total).

- [ ] **Step 8: Commit**

```bash
git add Assets/_Project/AI
git commit -m "feat(ai): Ship.AI assembly + director value types (ShipSnapshot/Command/State)"
```

---

## Task 2: `MissionDirector` — the hybrid brain

The authored 4-beat arc with honest, snapshot-driven completion and the fault-seed command. This is the priority unit-test target; build it test-first.

**Files:**
- Create: `Assets/_Project/AI/MissionDirector.cs`
- Test: `Assets/_Project/AI/Tests/MissionDirectorTests.cs` (expand)

**Interfaces:**
- Consumes: `ShipSnapshot`, `DirectorCommand`, `DirectorState`, `Ship.Systems.ZoneId`.
- Produces: `Ship.AI.MissionDirector` — `sealed class`; ctor `MissionDirector(ZoneId faultSeedZone)`; method `DirectorState Tick(ShipSnapshot snapshot, float dt)`. Beats are 0-indexed: 0 = restore reactor, 1 = stabilize life support, 2 = contain fault (seeds on entry), 3 = resolution (terminal, `IsComplete == true`). Completion threshold constant `0.9f`.

- [ ] **Step 1: Write the failing tests** — append to `MissionDirectorTests.cs` (inside the class, after the existing test):

```csharp
        [Test]
        public void FirstTick_enters_beat0_with_objective_and_lines()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            var st = d.Tick(Snap(), 0.1f);
            Assert.AreEqual(0, st.CurrentBeat);
            StringAssert.Contains("reactor", st.ObjectiveText.ToLowerInvariant());
            Assert.IsTrue(st.HasTarget);
            Assert.AreEqual(ZoneId.Reactor, st.Target);
            Assert.Greater(st.NewLines.Length, 0, "beat 0 lines should be emitted on entry");
            Assert.AreEqual(DirectorCommandKind.None, st.Command.Kind);
            Assert.IsFalse(st.IsComplete);
        }

        [Test]
        public void Beat0_holds_until_reactor_restored()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            var st = d.Tick(Snap(reactor: 0.5f), 0.1f);
            Assert.AreEqual(0, st.CurrentBeat);
            Assert.AreEqual(0, st.NewLines.Length, "no transition, no new lines");
        }

        [Test]
        public void Beat0_advances_to_lifesupport_when_reactor_restored()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            var st = d.Tick(Snap(reactor: 0.95f), 0.1f);
            Assert.AreEqual(1, st.CurrentBeat);
            StringAssert.Contains("life support", st.ObjectiveText.ToLowerInvariant());
            Assert.AreEqual(ZoneId.LifeSupport, st.Target);
            Assert.Greater(st.NewLines.Length, 0);
        }

        [Test]
        public void Beat1_requires_both_lifesupport_and_oxygen()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);                       // -> beat 1
            var hold = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.5f), 0.1f);
            Assert.AreEqual(1, hold.CurrentBeat, "low oxygen must hold beat 1");
            var go = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f);
            Assert.AreEqual(2, go.CurrentBeat);
        }

        [Test]
        public void Entering_fault_beat_emits_seedfault_once()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);                       // -> beat 1
            var enter = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f); // -> beat 2
            Assert.AreEqual(2, enter.CurrentBeat);
            Assert.AreEqual(DirectorCommandKind.SeedFault, enter.Command.Kind);
            Assert.AreEqual(ZoneId.Corridor, enter.Command.Zone);
            var next = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 1, extinguished: false), 0.1f);
            Assert.AreEqual(DirectorCommandKind.None, next.Command.Kind, "seed only once");
        }

        [Test]
        public void Fault_beat_completes_only_after_fault_appeared_then_cleared()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);
            d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f); // -> beat 2, seeds
            // Pre-seed snapshot is trivially "extinguished" — must NOT complete.
            var premature = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(2, premature.CurrentBeat);
            // Fault appears, then is cleared.
            d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 2, extinguished: false), 0.1f);
            var cleared = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(3, cleared.CurrentBeat);
            Assert.IsTrue(cleared.IsComplete);
        }

        [Test]
        public void Full_arc_runs_in_order_and_completes_once()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            Assert.AreEqual(0, d.Tick(Snap(reactor: 0f), 0.1f).CurrentBeat);
            Assert.AreEqual(1, d.Tick(Snap(reactor: 0.95f), 0.1f).CurrentBeat);
            Assert.AreEqual(2, d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f).CurrentBeat);
            d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 1, extinguished: false), 0.1f);
            var done = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(3, done.CurrentBeat);
            Assert.IsTrue(done.IsComplete);
            Assert.IsFalse(done.HasTarget, "resolution beat has no waypoint");
            // Terminal stays put and stops emitting.
            var after = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f), 0.1f);
            Assert.AreEqual(3, after.CurrentBeat);
            Assert.AreEqual(0, after.NewLines.Length);
        }
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests via MCP `run_tests`.
Expected: FAIL — `MissionDirector` does not exist (compile error in the test asmdef).

- [ ] **Step 3: Implement `MissionDirector.cs`**

```csharp
using System;
using Ship.Systems;

namespace Ship.AI
{
    /// Hybrid brain: an authored beat sequence whose beats complete by reading real
    /// sim state (never a timer/button), with the spreading fault as an acute beat the
    /// director itself seeds. Beats: 0 reactor, 1 life support, 2 contain fault, 3 resolution.
    public sealed class MissionDirector
    {
        const float Restored = 0.9f;

        sealed class Beat
        {
            public string ObjectiveText;
            public bool HasTarget;
            public ZoneId Target;
            public DirectorCommand OnEnter;
            public string[] OnEnterLines;
            public Func<ShipSnapshot, bool> Predicate; // null => terminal
            public bool RequiresFaultCleared;          // AND with "fault appeared since entry"
        }

        readonly Beat[] _beats;
        int _index;
        bool _started;
        bool _faultEverSeen;

        public MissionDirector(ZoneId faultSeedZone)
        {
            _beats = new[]
            {
                new Beat
                {
                    ObjectiveText = "Restore the reactor — Engineering",
                    HasTarget = true, Target = ZoneId.Reactor,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "You're awake. Good. I'm the ship — what's left of me.",
                        "The reactor's failed. Nothing else lives without it. Get to Engineering and bring it back.",
                    },
                    Predicate = s => s.ReactorCondition >= Restored,
                },
                new Beat
                {
                    ObjectiveText = "Restore life support — O₂",
                    HasTarget = true, Target = ZoneId.LifeSupport,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "Power's flowing. I can see a little more of the ship now.",
                        "Life support is starving — the sleepers breathe through it. Restore it before their air runs out.",
                    },
                    Predicate = s => s.LifeSupportCondition >= Restored && s.Oxygen >= Restored,
                },
                new Beat
                {
                    ObjectiveText = "Contain the fault",
                    HasTarget = true, Target = faultSeedZone,
                    OnEnter = DirectorCommand.SeedFault(faultSeedZone),
                    OnEnterLines = new[]
                    {
                        "...That's not in my fault library.",
                        "Something's spreading through the conduits — toward the cryo bay. Contain it. Don't linger in it.",
                    },
                    Predicate = s => s.IsFaultExtinguished,
                    RequiresFaultCleared = true,
                },
                new Beat
                {
                    ObjectiveText = "Systems nominal",
                    HasTarget = false, Target = default,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "It's out. The sleepers are stable.",
                        "We held. Not everyone — but more than none. That's the job now.",
                    },
                    Predicate = null, // terminal
                },
            };
        }

        bool IsLast(int i) => i == _beats.Length - 1;

        bool BeatComplete(Beat b, ShipSnapshot s)
        {
            if (b.Predicate == null) return false;
            bool pred = b.Predicate(s);
            return b.RequiresFaultCleared ? (_faultEverSeen && pred) : pred;
        }

        public DirectorState Tick(ShipSnapshot snapshot, float dt)
        {
            string[] lines = Array.Empty<string>();
            var command = DirectorCommand.None;

            if (!_started)
            {
                _started = true;
                lines = _beats[0].OnEnterLines;
                command = _beats[0].OnEnter;
                if (_beats[0].RequiresFaultCleared && snapshot.FaultedZoneCount > 0) _faultEverSeen = true;
            }
            else
            {
                var beat = _beats[_index];
                if (beat.RequiresFaultCleared && snapshot.FaultedZoneCount > 0) _faultEverSeen = true;

                if (!IsLast(_index) && BeatComplete(beat, snapshot))
                {
                    _index++;
                    var entered = _beats[_index];
                    lines = entered.OnEnterLines;
                    command = entered.OnEnter;
                    _faultEverSeen = entered.RequiresFaultCleared && snapshot.FaultedZoneCount > 0;
                }
            }

            var cur = _beats[_index];
            return new DirectorState(
                currentBeat: _index,
                objectiveText: cur.ObjectiveText,
                hasTarget: cur.HasTarget,
                target: cur.Target,
                newLines: lines,
                command: command,
                isComplete: IsLast(_index));
        }
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests via MCP `run_tests`; poll `get_test_job`.
Expected: all `MissionDirectorTests` PASS; total green count now 33 (25 prior + 8 new).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/AI/MissionDirector.cs Assets/_Project/AI/Tests/MissionDirectorTests.cs
git commit -m "feat(ai): MissionDirector 4-beat hybrid arc, snapshot-driven, fault-seeding (8 tests)"
```

---

## Task 3: Host seam — `MissionDirectorHost` + `ShipSimulationHost` knobs

Wire the director into the running sim: build the snapshot, tick, apply the seed command, expose objective/subtitles/target. Add the two `ShipSimulationHost` knobs Slice3 needs (degraded starts, suppress auto-seed) with defaults that leave Slice1/Slice2 untouched. Thin seams — verified by compile, not unit tests.

**Files:**
- Modify: `Assets/_Project/Game/Ship.Game.asmdef`
- Modify: `Assets/_Project/Game/ShipSimulationHost.cs`
- Create: `Assets/_Project/Game/MissionDirectorHost.cs`

**Interfaces:**
- Consumes: `Ship.AI.MissionDirector`, `ShipSnapshot`, `DirectorCommandKind`; `ShipSimulationHost.Simulation` (`Power, Oxygen, Reactor.Condition, LifeSupport.Condition, FaultedZoneCount, IsFaultExtinguished, SeedFault(zone), CryoBay.SoulsRemaining`), `ShipSimulationHost.CurrentZone`.
- Produces: `Ship.MissionDirectorHost` — MonoBehaviour; public read props `string CurrentObjective`, `bool HasTarget`, `ZoneId Target`, `bool IsComplete`, `System.Collections.Generic.Queue<string> Subtitles`.

- [ ] **Step 1: Add the `Ship.AI` reference to `Ship.Game.asmdef`**

Replace the `references` array so it reads:

```json
{
  "name": "Ship.Game",
  "rootNamespace": "Ship",
  "references": ["Ship.Systems", "Ship.AI", "Obvious.Soap", "Unity.InputSystem"],
  "autoReferenced": true
}
```

- [ ] **Step 2: Add degraded-start + external-seed knobs to `ShipSimulationHost.cs`**

Add these serialized fields in the existing `[Header("Tuning")]` area (after `oxygenConsumptionPerSecond`):

```csharp
        [Header("Slice 3 director hooks (defaults preserve slice 1/2 behaviour)")]
        [SerializeField, Range(0f, 1f)] float reactorStartCondition = 1f;
        [SerializeField, Range(0f, 1f)] float lifeSupportStartCondition = 1f;
        [SerializeField] bool externalSeed; // when true, the director seeds the fault, not the timer
```

In `Awake()`, pass the starting conditions into BOTH `ShipSystem` constructions. Change:

```csharp
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig());
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig());
```

to:

```csharp
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig(), reactorStartCondition);
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig(), lifeSupportStartCondition);
```

In `Update()`, guard the timer-seed so the director can own seeding. Change:

```csharp
            if (spreadingFault != null && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
```

to:

```csharp
            if (spreadingFault != null && !externalSeed && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
```

- [ ] **Step 3: Create `MissionDirectorHost.cs`**

```csharp
using System.Collections.Generic;
using UnityEngine;
using Ship.Systems;
using Ship.AI;

namespace Ship
{
    /// Thin seam: each frame builds a ShipSnapshot from the running sim, ticks the
    /// MissionDirector, applies its command (seeding the fault), and exposes
    /// objective/subtitle/waypoint state for greybox presentation to read directly.
    public sealed class MissionDirectorHost : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ZoneId faultSeedZone = ZoneId.Corridor;

        MissionDirector _director;
        readonly Queue<string> _subtitles = new Queue<string>();

        public string CurrentObjective { get; private set; } = "";
        public bool HasTarget { get; private set; }
        public ZoneId Target { get; private set; }
        public bool IsComplete { get; private set; }
        public Queue<string> Subtitles => _subtitles;

        void Awake() => _director = new MissionDirector(faultSeedZone);

        void Update()
        {
            if (host == null || host.Simulation == null) return;
            var sim = host.Simulation;

            var snapshot = new ShipSnapshot(
                sim.Power, sim.Oxygen,
                sim.Reactor.Condition, sim.LifeSupport.Condition,
                sim.FaultedZoneCount, sim.IsFaultExtinguished,
                host.CurrentZone, sim.CryoBay.SoulsRemaining);

            var state = _director.Tick(snapshot, Time.deltaTime);

            CurrentObjective = state.ObjectiveText;
            HasTarget = state.HasTarget;
            Target = state.Target;
            IsComplete = state.IsComplete;

            if (state.NewLines != null)
                foreach (var line in state.NewLines) _subtitles.Enqueue(line);

            if (state.Command.Kind == DirectorCommandKind.SeedFault)
                sim.SeedFault(state.Command.Zone);
        }
    }
}
```

- [ ] **Step 4: Compile-verify via MCP**

Refresh Unity, wait for `editor_state.isCompiling == false`, check `read_console` (Error filter) is clean. Run EditMode tests.
Expected: compile clean; 33/33 still green (no logic changed in the engine-free model; Slice1/2 defaults unchanged).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Game/Ship.Game.asmdef Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/MissionDirectorHost.cs
git commit -m "feat(game): MissionDirectorHost seam + ShipSimulationHost degraded-start/external-seed knobs"
```

---

## Task 4: Greybox presentation — objective HUD, subtitles, waypoint

The "what / why / where" layer, all IMGUI/primitive, reading the host directly (mirroring how `DebugHud` reads `ShipSimulationHost` — no new Soap string assets at greybox scale). Verified by compile; exercised in the Task 5 smoke-test.

**Files:**
- Create: `Assets/_Project/Game/DirectorHud.cs`
- Create: `Assets/_Project/Game/WaypointMarker.cs`

**Interfaces:**
- Consumes: `MissionDirectorHost` (`CurrentObjective`, `Subtitles`, `IsComplete`, `HasTarget`, `Target`); `Ship.Systems.ZoneId`.
- Produces: `Ship.DirectorHud`, `Ship.WaypointMarker` (MonoBehaviours; no public API consumed elsewhere).

- [ ] **Step 1: Create `DirectorHud.cs`** — objective line (top-centre) + one subtitle at a time (bottom), dequeued on a dwell timer.

```csharp
using UnityEngine;

namespace Ship
{
    /// Throwaway IMGUI: current objective top-centre, AI subtitles one-at-a-time
    /// at the bottom. Replaced by diegetic UI + VO later.
    public sealed class DirectorHud : MonoBehaviour
    {
        [SerializeField] MissionDirectorHost director;
        [SerializeField, Min(1f)] float secondsPerLine = 4f;

        string _line = "";
        float _lineTimer;

        void Update()
        {
            if (director == null) return;
            _lineTimer -= Time.deltaTime;
            if (_lineTimer <= 0f && director.Subtitles.Count > 0)
            {
                _line = director.Subtitles.Dequeue();
                _lineTimer = secondsPerLine;
            }
            else if (_lineTimer <= 0f)
            {
                _line = "";
            }
        }

        void OnGUI()
        {
            if (director == null) return;

            var objective = director.IsComplete ? "MISSION COMPLETE — souls held" : director.CurrentObjective;
            var objStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2f - 220f, 12f, 440f, 30f), $"OBJECTIVE:  {objective}", objStyle);

            if (!string.IsNullOrEmpty(_line))
            {
                var subStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                GUI.Box(new Rect(Screen.width / 2f - 320f, Screen.height - 90f, 640f, 60f), $"AI:  {_line}", subStyle);
            }
        }
    }
}
```

- [ ] **Step 2: Create `WaypointMarker.cs`** — maps each `ZoneId` to a marker `Transform`; shows the one for the current `Target`, hides all when there's no target.

```csharp
using System;
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Greybox waypoint: a serialized ZoneId -> marker map. Enables the marker for the
    /// director's current Target, hides the rest. Stand-in for a real map.
    public sealed class WaypointMarker : MonoBehaviour
    {
        [Serializable]
        public struct ZoneMarker
        {
            public ZoneId zone;
            public GameObject marker;
        }

        [SerializeField] MissionDirectorHost director;
        [SerializeField] ZoneMarker[] markers;

        void Update()
        {
            if (director == null) return;
            bool show = director.HasTarget;
            var target = director.Target;

            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i].marker == null) continue;
                bool active = show && markers[i].zone == target;
                if (markers[i].marker.activeSelf != active) markers[i].marker.SetActive(active);
            }
        }
    }
}
```

- [ ] **Step 3: Compile-verify via MCP**

Refresh Unity, wait for compile, `read_console` (Error) clean. Run EditMode tests.
Expected: compile clean; 33/33 green.

- [ ] **Step 4: Commit**

```bash
git add Assets/_Project/Game/DirectorHud.cs Assets/_Project/Game/WaypointMarker.cs
git commit -m "feat(game): greybox director presentation — objective HUD, subtitles, waypoint marker"
```

---

## Task 5: `Slice3.unity` scene + win-on-complete + live smoke-test

Assemble the playable scene (built through MCP, mirroring how `Slice2.unity` was built), wire the director-complete win into `SliceOutcome`, and feel-pass the full arc start→win. This is the slice's payoff.

**Files:**
- Modify: `Assets/_Project/Game/SliceOutcome.cs`
- Create: `Assets/_Project/Scenes/Slice3.unity` (+ `.meta`)

**Interfaces:**
- Consumes: `MissionDirectorHost.IsComplete`.

- [ ] **Step 1: Add director-complete → `Held` to `SliceOutcome.cs`**

Add a serialized field near the existing `host` field:

```csharp
        [SerializeField] MissionDirectorHost director;
```

In `Update()`, add a director branch BEFORE the `host.SpreadingMode` branch so a director-driven scene resolves on the arc, not the raw fault-clear grace. Change the decision chain from:

```csharp
            if (host.Simulation.CryoBay.SoulsRemaining <= 0)
            {
                Current = State.Failed;
            }
            else if (host.SpreadingMode)
```

to:

```csharp
            if (host.Simulation.CryoBay.SoulsRemaining <= 0)
            {
                Current = State.Failed;
            }
            else if (director != null)
            {
                if (director.IsComplete) Current = State.Held;
            }
            else if (host.SpreadingMode)
```

(Existing `else if (_t >= holdSeconds)` tail stays. When `director` is unassigned — Slice1/Slice2 — behaviour is unchanged.)

- [ ] **Step 2: Compile-verify via MCP**

Refresh Unity, wait for compile, `read_console` (Error) clean. Run EditMode tests.
Expected: compile clean; 33/33 green.

- [ ] **Step 3: Build `Slice3.unity` through MCP**

Start from a copy of `Slice2.unity`'s structure (greybox geometry, grid materials, `ZoneVolume`s for Reactor/LifeSupport/CryoBay/Corridor, the Starter Assets FP player, `RepairPoint`s for reactor + life support, the `ShipSimulationHost`, `PlayerInteractor`, `DebugHud`, Soap variable assets, a Camera + Directional Light). Then:

1. Create the scene (`manage_scene` create/save at `Assets/_Project/Scenes/Slice3.unity`) — or duplicate `Slice2.unity` via `manage_asset` and rename. Ensure Camera + Directional Light present.
2. On the `ShipSimulationHost`: assign the existing `SpreadingFaultDefinition` + `PlayerExposureDefinition` (spreading mode on); set `reactorStartCondition ≈ 0.15`, `lifeSupportStartCondition ≈ 0.2` (degraded so beats 1–2 require real repair); tick `externalSeed = true`.
3. Add a `MissionDirectorHost` GameObject; assign `host` = the `ShipSimulationHost`; set `faultSeedZone` to a zone adjacent to CryoBay in `ShipMap.Default()` (so it spreads toward cryo) — e.g. `Corridor`.
4. Add `DirectorHud` (assign `director`) and `WaypointMarker` (assign `director`; build four simple marker GameObjects — e.g. emissive primitives floating over the Reactor, LifeSupport, Corridor, CryoBay volumes — and map each to its `ZoneId`).
5. On `SliceOutcome`: assign `host` and the new `director` field.
6. Tune for a slow feel-pass: entropy decay slow; only the fault is acute (per the tuning lesson). Keep `oxygenConsumptionPerSecond` modest so beat 2's `Oxygen ≥ 0.9` is reachable after repair but not instant.
7. Save the scene; commit `.meta` files.

- [ ] **Step 4: Live smoke-test (enter Play via MCP `manage_editor`)**

Drive Play mode and confirm the arc, watching `read_console` for the `[Slice]` log and HUD state:

- Beat 0: objective shows "Restore the reactor", AI lines appear, waypoint over the reactor; repairing the reactor to ≥90% advances to beat 1.
- Beat 1: objective "Restore life support", waypoint moves; oxygen recovers as life support is repaired; both ≥90% advances to beat 2.
- Beat 2: AI tone-shift lines; the fault SEEDS on entry (not before — verify it didn't seed during beats 0–1); waypoint points at the faulted zone; standing in the fault raises exposure; hold-to-purge clears it.
- Beat 3 + win: once the fault is extinguished, objective flips to "MISSION COMPLETE", `SliceOutcome` logs `Held`, souls > 0.
- Negative check: confirm the fault never seeded before beat 2 (externalSeed suppressed the timer).

Fix any wiring/tuning issues and re-test until the full arc plays start→win. (If a bug is in the engine-free director, add a failing unit test in `MissionDirectorTests.cs` first, then fix — don't patch logic blind in the scene.)

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Game/SliceOutcome.cs Assets/_Project/Scenes/Slice3.unity Assets/_Project/Scenes/Slice3.unity.meta
git commit -m "feat(scene): Slice3 AI-director scene — 4-beat arc playable start->win, smoke-tested"
```

- [ ] **Step 6: Update the progress ledger**

Append a Slice-3 section to `.git/sdd/progress.md` recording task completion, the final EditMode count (33), and `AWAITING: user feel-pass of Slice3.unity`. Commit it.

---

## Self-Review

**Spec coverage:**
- §1 why / §7 feel-pass → Task 5 live smoke-test (the "did the AI make me always know what to do" bar). ✓
- §3 hybrid brain (authored + honest detection + director-caused fault) → Task 2 `MissionDirector`. ✓
- §4 4-beat arc (objectives, onEnter command, predicates incl. the `_everFaulted`-style guard) → Task 2 beats + tests. ✓
- §5.1 `Ship.AI` value types + director → Tasks 1–2. ✓
- §5.2 host seam, command application, replaced timer-seed, degraded starts → Task 3. ✓ (Deviation: presentation reads the host directly rather than via new Soap string assets — matches `DebugHud`'s existing pattern, less asset wiring at greybox scale; noted in Task 4.)
- §5.2 subtitle UI, objective line, waypoint marker → Task 4. ✓
- §5.3 win via `SliceOutcome` → Task 5 Step 1. ✓
- §6 unit tests (all listed cases) → Task 2 Step 1 covers each: beat advance, both-predicate beat 1, seed-once, appeared-then-cleared guard, in-order completion, lines-not-re-emitted. ✓
- §2 out-of-scope (no VO, no map UI, no SO beats, no 0-g) → respected; no task adds them. ✓

**Placeholder scan:** No TBD/TODO; every code step shows full code; every Run step states expected output. ✓

**Type consistency:** `ShipSnapshot` field names match between Task 1 definition and Task 2/3 use (`ReactorCondition`, `LifeSupportCondition`, `FaultedZoneCount`, `IsFaultExtinguished`, `CurrentZone`, `SoulsRemaining`, `Power`, `Oxygen`). `DirectorState` fields (`CurrentBeat`, `ObjectiveText`, `HasTarget`, `Target`, `NewLines`, `Command`, `IsComplete`) consistent across Tasks 2–5. `DirectorCommandKind.SeedFault` / `DirectorCommand.SeedFault(zone)` / `.Kind` / `.Zone` consistent. `MissionDirectorHost` public props (`CurrentObjective`, `Subtitles`, `HasTarget`, `Target`, `IsComplete`) match their consumers in Tasks 4–5. Beat indices (0 reactor → 3 resolution) consistent between code and tests. ✓
