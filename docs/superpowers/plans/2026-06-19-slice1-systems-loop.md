# Slice 1 — Core Systems Loop Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the embodied core loop — walk to a failing ship system, repair it, and keep cryo souls alive as power → oxygen → life cascades — in greybox with a debug HUD.

**Architecture:** All game logic lives in an engine-free plain-C# `ShipSimulation` (asmdef `Ship.Systems`, unit-tested with the Unity Test Framework). Unity MonoBehaviours (`Ship.Game`) are thin seams that tick the sim, publish snapshots into Soap variables, drive a throwaway IMGUI HUD, and route first-person interaction into `ShipSystem.Repair`.

**Tech Stack:** Unity 6000.4.2f1, URP 17.4, C# (~9), Unity Test Framework (NUnit EditMode), Obvious Soap, Unity Input System, Starter Assets (First Person).

## Global Constraints

- Unity editor version: **6000.4.2f1**; render pipeline: **URP 17.4**.
- **`Ship.Systems` asmdef has NO engine references** (`"noEngineReferences": true`) — pure C#, no `UnityEngine` usage. All sim logic and entropy math live here.
- **Each system in its own asmdef**; dependencies one-directional: `Ship.Game → Ship.Systems`, never the reverse.
- **Cross-system / UI communication via Soap** `ScriptableVariable`s; in-process sim logic stays plain C# events/values.
- **Make illegal states unreachable through the API**: `Condition` clamps to [0,1]; "online" is derived, never a separate flag; souls clamp at 0.
- **TDD**: write the failing test first. Tests are NUnit `[Test]` EditMode, run via **Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All**, or MCP `run_tests(mode="EditMode")`.
- Paths under `Assets/` use forward slashes. Commit `.meta` files alongside every asset. Do not commit generated `.csproj`/`.slnx`.

## File Structure

```
Assets/_Project/
  Systems/
    Ship.Systems.asmdef            engine-free model + entropy + wiring
    ShipSystemId.cs                enum { Reactor, LifeSupport }
    ShipSystemConfig.cs            immutable tuning struct
    ShipSystem.cs                  repairable subsystem (Condition is source of truth)
    CryoBay.cs                     soul-loss model under low oxygen
    IFaultDriver.cs                seam: what fails and when
    ScriptedFaultDriver.cs         slice-1 deterministic trip
    ShipSimulation.cs              power → oxygen → souls wiring; Tick(dt)
    Tests/
      Ship.Systems.Tests.asmdef    EditMode test asmdef
      ShipSystemTests.cs
      CryoBayTests.cs
      ShipSimulationTests.cs
  Game/
    Ship.Game.asmdef               Unity seams (refs Ship.Systems, Obvious.Soap, Unity.InputSystem)
    ShipSystemDefinition.cs        SO → ShipSystemConfig
    CryoBayDefinition.cs           SO bay tuning
    ShipSimulationHost.cs          owns + ticks the sim, publishes Soap vars
    RepairPoint.cs                 per-panel repair target
    PlayerInteractor.cs            first-person raycast + hold-to-repair
    DebugHud.cs                    throwaway IMGUI readout
    SliceOutcome.cs                fail (souls=0) / held (survive window)
  Data/
    Reactor.asset  LifeSupport.asset  CryoBayA.asset
    Soap/ ShipPower.asset  ShipOxygen.asset  ShipSoulsRemaining.asset
  Scenes/
    Slice1.unity
```

---

### Task 1: Engine-free model — `ShipSystem`

**Files:**
- Create: `Assets/_Project/Systems/Ship.Systems.asmdef`
- Create: `Assets/_Project/Systems/Tests/Ship.Systems.Tests.asmdef`
- Create: `Assets/_Project/Systems/ShipSystemId.cs`, `ShipSystemConfig.cs`, `ShipSystem.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSystemTests.cs`

**Interfaces:**
- Produces: `enum ShipSystemId { Reactor, LifeSupport }`; `readonly struct ShipSystemConfig(float maxOutput, float powerDemand, float decayPerSecond, float repairPerSecond)`; `class ShipSystem` with `ShipSystemId Id`, `ShipSystemConfig Config`, `float Condition`, `bool IsOnline`, `float UngatedOutput`, `void Trip()`, `void Decay(float dt)`, `void Repair(float dt)`.

- [ ] **Step 1: Create the two asmdefs**

`Ship.Systems.asmdef`:
```json
{
  "name": "Ship.Systems",
  "rootNamespace": "Ship.Systems",
  "references": [],
  "autoReferenced": true,
  "noEngineReferences": true
}
```

`Tests/Ship.Systems.Tests.asmdef`:
```json
{
  "name": "Ship.Systems.Tests",
  "rootNamespace": "Ship.Systems.Tests",
  "references": ["Ship.Systems", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
  "includePlatforms": ["Editor"],
  "overrideReferences": true,
  "precompiledReferences": ["nunit.framework.dll"],
  "autoReferenced": false,
  "defineConstraints": ["UNITY_INCLUDE_TESTS"]
}
```

- [ ] **Step 2: Write the failing test** — `ShipSystemTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSystemTests
    {
        static ShipSystemConfig Cfg => new ShipSystemConfig(100f, 0f, 0.1f, 0.5f);

        [Test]
        public void FullCondition_IsOnline_FullOutput()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            Assert.IsTrue(s.IsOnline);
            Assert.AreEqual(100f, s.UngatedOutput, 0.001f);
        }

        [Test]
        public void Trip_GoesOffline_ZeroOutput()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Trip();
            Assert.IsFalse(s.IsOnline);
            Assert.AreEqual(0f, s.UngatedOutput, 0.001f);
        }

        [Test]
        public void Repair_RaisesCondition_ClampsAtOne()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Trip();
            s.Repair(1f);
            Assert.AreEqual(0.5f, s.Condition, 0.001f);
            s.Repair(10f);
            Assert.AreEqual(1f, s.Condition, 0.001f);
        }

        [Test]
        public void Decay_LowersCondition_ClampsAtZero()
        {
            var s = new ShipSystem(ShipSystemId.Reactor, Cfg);
            s.Decay(100f);
            Assert.AreEqual(0f, s.Condition, 0.001f);
            Assert.IsFalse(s.IsOnline);
        }
    }
}
```

- [ ] **Step 3: Verify red** — create `ShipSystemId.cs` and `ShipSystemConfig.cs` (below), but leave `ShipSystem` methods stubbed (`Trip` empty, `Repair`/`Decay` no-ops, `Condition` always 1) so it compiles. Run EditMode tests → `Trip`/`Repair`/`Decay` tests FAIL.

- [ ] **Step 4: Write the implementation**

`ShipSystemId.cs`:
```csharp
namespace Ship.Systems
{
    public enum ShipSystemId { Reactor, LifeSupport }
}
```

`ShipSystemConfig.cs`:
```csharp
namespace Ship.Systems
{
    /// Immutable tuning for a repairable system. No Unity dependency.
    public readonly struct ShipSystemConfig
    {
        public readonly float MaxOutput;
        public readonly float PowerDemand;
        public readonly float DecayPerSecond;
        public readonly float RepairPerSecond;

        public ShipSystemConfig(float maxOutput, float powerDemand, float decayPerSecond, float repairPerSecond)
        {
            MaxOutput = maxOutput;
            PowerDemand = powerDemand;
            DecayPerSecond = decayPerSecond;
            RepairPerSecond = repairPerSecond;
        }
    }
}
```

`ShipSystem.cs`:
```csharp
namespace Ship.Systems
{
    /// A repairable subsystem. Condition in [0,1] is the single source of truth;
    /// "online" is derived, so the object can never be in a desynced state.
    public sealed class ShipSystem
    {
        public ShipSystemId Id { get; }
        public ShipSystemConfig Config { get; }
        public float Condition { get; private set; }

        public ShipSystem(ShipSystemId id, ShipSystemConfig config, float startingCondition = 1f)
        {
            Id = id;
            Config = config;
            Condition = Clamp01(startingCondition);
        }

        public bool IsOnline => Condition > 0f;
        public float UngatedOutput => Config.MaxOutput * Condition;

        public void Trip() => Condition = 0f;
        public void Decay(float dt) => Condition = Clamp01(Condition - Config.DecayPerSecond * dt);
        public void Repair(float dt) => Condition = Clamp01(Condition + Config.RepairPerSecond * dt);

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

- [ ] **Step 5: Verify green** — wait for compile (console clean), run EditMode tests → all 4 PASS.

- [ ] **Step 6: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): ShipSystem condition/repair/decay model + tests"
```

---

### Task 2: `CryoBay` soul-loss model

**Files:**
- Create: `Assets/_Project/Systems/CryoBay.cs`
- Test: `Assets/_Project/Systems/Tests/CryoBayTests.cs`

**Interfaces:**
- Produces: `class CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost)` with `int SoulsTotal`, `int SoulsLost`, `int SoulsRemaining`, `bool AtRisk`, `void Tick(float oxygen, float dt)`.

- [ ] **Step 1: Write the failing test** — `CryoBayTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class CryoBayTests
    {
        [Test]
        public void OxygenAboveThreshold_NoLoss()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 100; i++) bay.Tick(0.9f, 0.1f);
            Assert.AreEqual(50, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }

        [Test]
        public void OxygenBelowThreshold_LosesOverTime()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 100; i++) bay.Tick(0.1f, 0.1f); // 10s under -> 5 souls
            Assert.AreEqual(5, bay.SoulsLost);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void RecoveringOxygen_ResetsToleranceWindow()
        {
            var bay = new CryoBay(50, 0.3f, 2f);
            for (int i = 0; i < 15; i++) bay.Tick(0.1f, 0.1f); // 1.5s under, none lost
            Assert.AreEqual(0, bay.SoulsLost);
            bay.Tick(0.9f, 0.1f);                               // recover -> reset
            for (int i = 0; i < 15; i++) bay.Tick(0.1f, 0.1f); // 1.5s again, still none
            Assert.AreEqual(0, bay.SoulsLost);
        }

        [Test]
        public void SoulsClampAtZero()
        {
            var bay = new CryoBay(3, 0.3f, 1f);
            for (int i = 0; i < 1000; i++) bay.Tick(0f, 0.1f);
            Assert.AreEqual(0, bay.SoulsRemaining);
        }
    }
}
```

- [ ] **Step 2: Verify red** — run EditMode tests → FAIL with "CryoBay not found" (compile error is expected red here).

- [ ] **Step 3: Write the implementation** — `CryoBay.cs`

```csharp
namespace Ship.Systems
{
    /// A bank of sleepers. Souls are lost only after oxygen stays below the
    /// threshold long enough to exhaust the tolerance window.
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        readonly float _oxygenThreshold;
        readonly float _secondsPerSoulLost;
        float _starveTimer;

        public CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost)
        {
            SoulsTotal = soulsTotal;
            _oxygenThreshold = oxygenThreshold;
            _secondsPerSoulLost = secondsPerSoulLost;
        }

        public void Tick(float oxygen, float dt)
        {
            if (oxygen >= _oxygenThreshold)
            {
                AtRisk = false;
                _starveTimer = 0f;
                return;
            }

            AtRisk = true;
            _starveTimer += dt;
            while (_starveTimer >= _secondsPerSoulLost && SoulsLost < SoulsTotal)
            {
                SoulsLost++;
                _starveTimer -= _secondsPerSoulLost;
            }
            if (SoulsLost >= SoulsTotal) _starveTimer = 0f;
        }
    }
}
```

- [ ] **Step 4: Verify green** — run EditMode tests → all PASS.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): CryoBay soul-loss-under-low-oxygen model + tests"
```

---

### Task 3: `ShipSimulation` + fault drivers (the wiring)

**Files:**
- Create: `Assets/_Project/Systems/IFaultDriver.cs`, `ScriptedFaultDriver.cs`, `ShipSimulation.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationTests.cs`

**Interfaces:**
- Consumes: `ShipSystem`, `CryoBay`, `ShipSystemId`, `ShipSystemConfig` (Tasks 1–2).
- Produces: `interface IFaultDriver { void Apply(ShipSimulation sim, float elapsed, float dt); }`; `class ScriptedFaultDriver(ShipSystemId target, float tripAt)`; `class ShipSimulation(ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay, IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f)` with `ShipSystem Reactor`, `ShipSystem LifeSupport`, `CryoBay CryoBay`, `float Power`, `float Oxygen`, `ShipSystem SystemFor(ShipSystemId id)`, `void Tick(float dt)`.

- [ ] **Step 1: Write the failing test** — `ShipSimulationTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSimulationTests
    {
        static ShipSimulation MakeSim(IFaultDriver driver)
        {
            var reactor = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            var life = new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f));
            var bay = new CryoBay(50, 0.3f, 2f);
            return new ShipSimulation(reactor, life, bay, driver, oxygenConsumptionPerSecond: 0.1f, startingOxygen: 1f);
        }

        static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }

        [Test]
        public void NominalShip_HoldsOxygenAndSouls()
        {
            var sim = MakeSim(null);
            Advance(sim, 60f);
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
        }

        [Test]
        public void LifeSupportTrips_OxygenDrains_SoulsBeginToDie()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.LifeSupport, 0f));
            Advance(sim, 30f);
            Assert.Less(sim.Oxygen, 0.3f);
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);
        }

        [Test]
        public void ReactorTrips_CascadesThroughLifeSupport_DrainsOxygen()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.Reactor, 0f));
            Advance(sim, 30f);
            Assert.Less(sim.Oxygen, 0.3f);
        }

        [Test]
        public void RepairingLifeSupportInTime_PreventsSoulLoss()
        {
            var sim = MakeSim(new ScriptedFaultDriver(ShipSystemId.LifeSupport, 0f));
            Advance(sim, 3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
            for (int i = 0; i < 20; i++) { sim.LifeSupport.Repair(0.1f); sim.Tick(0.1f); }
            Advance(sim, 20f);
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);
            Assert.AreEqual(50, sim.CryoBay.SoulsRemaining);
        }
    }
}
```

- [ ] **Step 2: Verify red** — run EditMode tests → FAIL (types missing).

- [ ] **Step 3: Write the implementation**

`IFaultDriver.cs`:
```csharp
namespace Ship.Systems
{
    /// Decides what fails and when. Slice 1 uses a scripted driver; later
    /// slices swap in the spreading-fault driver without touching the sim.
    public interface IFaultDriver
    {
        void Apply(ShipSimulation sim, float elapsed, float dt);
    }
}
```

`ScriptedFaultDriver.cs`:
```csharp
namespace Ship.Systems
{
    /// Trips a single system once, at a fixed time. Deterministic.
    public sealed class ScriptedFaultDriver : IFaultDriver
    {
        readonly ShipSystemId _target;
        readonly float _tripAt;
        bool _tripped;

        public ScriptedFaultDriver(ShipSystemId target, float tripAt)
        {
            _target = target;
            _tripAt = tripAt;
        }

        public void Apply(ShipSimulation sim, float elapsed, float dt)
        {
            if (_tripped || elapsed < _tripAt) return;
            sim.SystemFor(_target).Trip();
            _tripped = true;
        }
    }
}
```

`ShipSimulation.cs`:
```csharp
namespace Ship.Systems
{
    /// Owns the systems and the power -> oxygen -> souls wiring. All slice-1
    /// game logic lives here; Tick(dt) advances the whole ship one step.
    public sealed class ShipSimulation
    {
        public ShipSystem Reactor { get; }
        public ShipSystem LifeSupport { get; }
        public CryoBay CryoBay { get; }

        public float Power { get; private set; }
        public float Oxygen { get; private set; }

        readonly IFaultDriver _faultDriver;
        readonly float _oxygenConsumptionPerSecond;
        float _elapsed;

        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            Oxygen = Clamp01(startingOxygen);
        }

        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor : LifeSupport;

        public void Tick(float dt)
        {
            _elapsed += dt;
            _faultDriver?.Apply(this, _elapsed, dt);

            Reactor.Decay(dt);
            LifeSupport.Decay(dt);

            Power = Reactor.UngatedOutput;

            float powerSatisfaction = LifeSupport.Config.PowerDemand <= 0f
                ? 1f
                : Clamp01(Power / LifeSupport.Config.PowerDemand);
            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;

            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            CryoBay.Tick(Oxygen, dt);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

- [ ] **Step 4: Verify green** — run EditMode tests → all PASS (whole suite green).

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): ShipSimulation power->oxygen->souls wiring + fault drivers + tests"
```

---

### Task 4: ScriptableObject definitions + data assets + Soap variables

**Files:**
- Create: `Assets/_Project/Game/Ship.Game.asmdef`, `ShipSystemDefinition.cs`, `CryoBayDefinition.cs`
- Create (editor): `Assets/_Project/Data/Reactor.asset`, `LifeSupport.asset`, `CryoBayA.asset`
- Create (editor): `Assets/_Project/Data/Soap/ShipPower.asset`, `ShipOxygen.asset` (FloatVariable), `ShipSoulsRemaining.asset` (IntVariable)

**Interfaces:**
- Produces: `class ShipSystemDefinition : ScriptableObject` with float fields + `ShipSystemConfig ToConfig()`; `class CryoBayDefinition : ScriptableObject` with `int soulsTotal`, `float oxygenThreshold`, `float secondsPerSoulLost`.

- [ ] **Step 1: Create `Ship.Game.asmdef`**
```json
{
  "name": "Ship.Game",
  "rootNamespace": "Ship",
  "references": ["Ship.Systems", "Obvious.Soap", "Unity.InputSystem"],
  "autoReferenced": true
}
```

- [ ] **Step 2: Write `ShipSystemDefinition.cs`**
```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/System Definition", fileName = "ShipSystemDefinition")]
    public sealed class ShipSystemDefinition : ScriptableObject
    {
        [Min(0f)] public float maxOutput = 100f;
        [Min(0f)] public float powerDemand = 0f;
        [Min(0f)] public float decayPerSecond = 0f;
        [Min(0f)] public float repairPerSecond = 0.5f;

        public ShipSystemConfig ToConfig() =>
            new ShipSystemConfig(maxOutput, powerDemand, decayPerSecond, repairPerSecond);
    }
}
```

- [ ] **Step 3: Write `CryoBayDefinition.cs`**
```csharp
using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Cryo Bay Definition", fileName = "CryoBayDefinition")]
    public sealed class CryoBayDefinition : ScriptableObject
    {
        [Min(1)] public int soulsTotal = 50;
        [Range(0f, 1f)] public float oxygenThreshold = 0.3f;
        [Min(0.1f)] public float secondsPerSoulLost = 2f;
    }
}
```

- [ ] **Step 4: Wait for compile, console clean.** Then create the data assets (Project window ▸ Create ▸ Ship, or MCP `manage_scriptable_object`):
  - `Reactor.asset`: maxOutput 100, powerDemand 0, decayPerSecond 0, repairPerSecond 0.5
  - `LifeSupport.asset`: maxOutput 0.2, powerDemand 60, decayPerSecond 0, repairPerSecond 0.5
  - `CryoBayA.asset`: soulsTotal 50, oxygenThreshold 0.3, secondsPerSoulLost 2
  - Soap vars (Create ▸ Soap ▸ Variables, or the Soap window): `ShipPower` (FloatVariable), `ShipOxygen` (FloatVariable), `ShipSoulsRemaining` (IntVariable).

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Game Assets/_Project/Data
git commit -m "feat(game): ship/cryo SO definitions + data assets + Soap variables"
```

---

### Task 5: `ShipSimulationHost` + `DebugHud` (watch it run, no player)

**Files:**
- Create: `Assets/_Project/Game/ShipSimulationHost.cs`, `DebugHud.cs`
- Create (editor): `Assets/_Project/Scenes/Slice1.unity`

**Interfaces:**
- Consumes: `ShipSystemDefinition`, `CryoBayDefinition`, `ShipSimulation`, Soap `FloatVariable`/`IntVariable`.
- Produces: `class ShipSimulationHost : MonoBehaviour` with `ShipSimulation Simulation`, `ShipSystem SystemFor(ShipSystemId id)`.

- [ ] **Step 1: Write `ShipSimulationHost.cs`**
```csharp
using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Owns the engine-free ShipSimulation, ticks it, and publishes snapshot
    /// values into Soap variables for the HUD and (later) diegetic UI.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Definitions")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Tuning")]
        [SerializeField, Min(0f)] float oxygenConsumptionPerSecond = 0.1f;
        [SerializeField] ShipSystemId scriptedFaultTarget = ShipSystemId.LifeSupport;
        [SerializeField, Min(0f)] float scriptedFaultTime = 20f;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] FloatVariable oxygen;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }

        void Awake()
        {
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig());
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig());
            var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost);
            var driver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay, driver, oxygenConsumptionPerSecond);
        }

        void Update()
        {
            Simulation.Tick(Time.deltaTime);
            if (power) power.Value = Simulation.Power;
            if (oxygen) oxygen.Value = Simulation.Oxygen;
            if (soulsRemaining) soulsRemaining.Value = Simulation.CryoBay.SoulsRemaining;
        }

        public ShipSystem SystemFor(ShipSystemId id) => Simulation.SystemFor(id);
    }
}
```

- [ ] **Step 2: Write `DebugHud.cs`**
```csharp
using UnityEngine;

namespace Ship
{
    /// Throwaway IMGUI readout of ship state. Replaced by diegetic panels later.
    public sealed class DebugHud : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] PlayerInteractor interactor; // optional until Task 7

        void OnGUI()
        {
            if (!host || host.Simulation == null) return;
            var sim = host.Simulation;
            GUILayout.BeginArea(new Rect(10, 10, 340, 130), GUI.skin.box);
            GUILayout.Label($"POWER     {sim.Power:0}   reactor {sim.Reactor.Condition:P0}");
            GUILayout.Label($"OXYGEN    {sim.Oxygen:P0}");
            GUILayout.Label($"LIFE SUP  {sim.LifeSupport.Condition:P0}  {(sim.LifeSupport.IsOnline ? "ONLINE" : "OFFLINE")}");
            GUILayout.Label($"SOULS     {sim.CryoBay.SoulsRemaining}/{sim.CryoBay.SoulsTotal}  {(sim.CryoBay.AtRisk ? "AT RISK" : "stable")}");
            if (interactor && interactor.Current != null)
                GUILayout.Label($"[hold] repairing {interactor.Current.System}: {interactor.Current.Condition:P0}");
            GUILayout.EndArea();
        }
    }
}
```
> Note: `PlayerInteractor` does not exist until Task 7. To compile Task 5 alone, temporarily comment the `interactor` field + its two lines, or do Tasks 5–7 before first Play. (Re-enable when Task 7 lands.)

- [ ] **Step 3: Build the scene** — create `Slice1.unity` (Camera + Directional Light). Add an empty `ShipSimulation` GameObject with `ShipSimulationHost` + `DebugHud`. Assign the three definition assets, the three Soap vars, set `scriptedFaultTime = 8`. (MCP: `manage_scene`, `manage_gameobject`, `manage_components`.)

- [ ] **Step 4: Verify** — enter Play. HUD shows POWER 100, OXYGEN ~100%. At t≈8s Life Support trips OFFLINE; oxygen falls; near 30% SOULS starts dropping and shows AT RISK. Exit Play.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Game Assets/_Project/Scenes
git commit -m "feat(game): ShipSimulationHost + DebugHud; Slice1 scene runs the loop headless"
```

---

### Task 6: Greybox the ship + repair panels

**Files:**
- Modify (editor): `Assets/_Project/Scenes/Slice1.unity`

- [ ] **Step 1: Greybox a small ship** — using ProBuilder or scaled cubes, build a floor + three small rooms/alcoves connected by a corridor (reuse the grid prototype materials for scale). Keep it minimal — enough that the three systems are a short walk apart, not instant. Add box colliders so the player can't clip through walls.

- [ ] **Step 2: Add three panel objects** — a cube "panel" in each room named `Panel_Reactor`, `Panel_LifeSupport`, `Panel_CryoBayA`, each with a `BoxCollider`. Tint them distinctly (grid mats) so they read.

- [ ] **Step 3: Verify** — Scene view / a positioned screenshot shows three reachable rooms with a panel each. Sim still runs (Task 5 HUD unaffected).

- [ ] **Step 4: Commit**
```bash
git add Assets/_Project/Scenes
git commit -m "feat(scene): greybox slice-1 ship with three system panels"
```

---

### Task 7: First-person player + repair interaction

**Files:**
- Import: Starter Assets — First Person (via Package Manager / My Assets), into `Assets/StarterAssets/`
- Create: `Assets/_Project/Game/RepairPoint.cs`, `PlayerInteractor.cs`
- Modify (editor): `Assets/_Project/Scenes/Slice1.unity`

**Interfaces:**
- Consumes: `ShipSimulationHost`, `ShipSystemId`.
- Produces: `class RepairPoint : MonoBehaviour` with `ShipSystemId System`, `float Condition`, `void RepairTick(float dt)`; `class PlayerInteractor : MonoBehaviour` with `RepairPoint Current`, `bool Repairing`.

- [ ] **Step 1: Write `RepairPoint.cs`**
```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Player-facing repair panel for one system. Routes hold-to-repair into
    /// the backing ShipSystem on the host's simulation.
    public sealed class RepairPoint : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ShipSystemId system;

        public ShipSystemId System => system;
        public float Condition => host.SystemFor(system).Condition;
        public void RepairTick(float dt) => host.SystemFor(system).Repair(dt);
    }
}
```

- [ ] **Step 2: Write `PlayerInteractor.cs`**
```csharp
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship
{
    /// First-person interact: raycast forward; while the Interact action is
    /// held and a RepairPoint is in the reticle, repair it.
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] InputActionReference interactAction;

        public RepairPoint Current { get; private set; }
        public bool Repairing { get; private set; }

        void OnEnable() { if (interactAction) interactAction.action.Enable(); }
        void OnDisable() { if (interactAction) interactAction.action.Disable(); }

        void Update()
        {
            Current = Raycast();
            bool held = interactAction && interactAction.action.IsPressed();
            Repairing = Current != null && held;
            if (Repairing) Current.RepairTick(Time.deltaTime);
        }

        RepairPoint Raycast()
        {
            if (!playerCamera) return null;
            var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            return Physics.Raycast(ray, out var hit, reach)
                ? hit.collider.GetComponentInParent<RepairPoint>()
                : null;
        }
    }
}
```

- [ ] **Step 3: Wire the scene** — drop the Starter Assets **First Person** player prefab into a room; remove any duplicate AudioListener/Camera conflicts with the scene camera (keep the player's). Add `PlayerInteractor` to the player; assign its `playerCamera` (the FP camera) and `interactAction` = `InputSystem_Actions` ▸ Player ▸ **Interact**. Add a `RepairPoint` to each `Panel_*`, assign `host` + the matching `ShipSystemId`. Re-enable the `interactor` field/lines in `DebugHud` and assign it.

- [ ] **Step 4: Verify (feel-pass core)** — enter Play. Walk to the Life Support panel; at t≈8s it trips; hold **Interact** facing the panel → its Condition climbs back to 100%, oxygen recovers, souls hold. Walking away mid-repair stops progress (you must be present). This is the slice's core loop — confirm it *feels* like something.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project Assets/StarterAssets
git commit -m "feat(game): first-person repair interaction (RepairPoint + PlayerInteractor)"
```

---

### Task 8: Slice outcome + feel-pass

**Files:**
- Create: `Assets/_Project/Game/SliceOutcome.cs`
- Modify (editor): `Assets/_Project/Scenes/Slice1.unity`

**Interfaces:**
- Consumes: `ShipSimulationHost`.
- Produces: `class SliceOutcome : MonoBehaviour` with `enum State { Running, Failed, Held }` and `State Current`.

- [ ] **Step 1: Write `SliceOutcome.cs`**
```csharp
using UnityEngine;

namespace Ship
{
    /// Slice-1 resolution: fail if the bay empties, "held" if you survive the window.
    public sealed class SliceOutcome : MonoBehaviour
    {
        public enum State { Running, Failed, Held }

        [SerializeField] ShipSimulationHost host;
        [SerializeField, Min(1f)] float holdSeconds = 300f;

        public State Current { get; private set; } = State.Running;
        float _t;

        void Update()
        {
            if (Current != State.Running) return;
            _t += Time.deltaTime;
            if (host.Simulation.CryoBay.SoulsRemaining <= 0) Current = State.Failed;
            else if (_t >= holdSeconds) Current = State.Held;
            if (Current != State.Running)
                Debug.Log($"[Slice1] {Current} at {_t:0}s, souls {host.Simulation.CryoBay.SoulsRemaining}");
        }
    }
}
```

- [ ] **Step 2: Wire + extend the HUD** — add `SliceOutcome` to the `ShipSimulation` object (assign `host`, set `holdSeconds` low for testing, e.g. 60). Add one line to `DebugHud.OnGUI` after the souls label: `if (outcome) GUILayout.Label($"STATUS {outcome.Current}");` with a `[SerializeField] SliceOutcome outcome;` field; assign it.

- [ ] **Step 3: Verify both outcomes** — (a) ignore the fault → souls reach 0 → STATUS Failed logged. (b) repair in time and keep souls > 0 for the window → STATUS Held logged.

- [ ] **Step 4: Feel-pass with the user** — tune `scriptedFaultTime`, `oxygenConsumptionPerSecond`, `repairPerSecond`, `secondsPerSoulLost`, room distances until the trip→scramble→repair beat is tense but fair. Numbers are data; no code change.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project
git commit -m "feat(game): slice-1 fail/held outcome + feel-pass tuning"
```

---

## Self-review (done)

- **Spec coverage:** embodiment (Task 7), interconnection power→O₂→souls (Task 3), stakes/souls (Tasks 2,5,7), entropy/fault (Task 3 driver, Task 5 trip), repair loop (Task 7), debug HUD (Task 5), resolvable outcome (Task 8), greybox ship (Task 6), data-driven tuning (Task 4). All covered.
- **Placeholders:** none — every code step has complete code; tuning numbers are explicit values, not "TBD".
- **Type consistency:** `ShipSystem`, `CryoBay`, `ShipSimulation`, `ShipSystemId`, `ShipSystemConfig`, `ShipSimulationHost.SystemFor`, `RepairPoint.RepairTick`/`Condition`/`System`, `PlayerInteractor.Current`/`Repairing` are used identically across tasks.
- **Known ordering note:** `DebugHud` references `PlayerInteractor` (Task 7) — flagged inline in Task 5 to comment-out until Task 7, or do 5–7 before first Play.
