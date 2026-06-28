# Thermal / Cooling Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a contended cooling system — an engine-free `ThermalModel` + a cooling `ShipSystem` — that couples the reactor (graded overheat throttle) and cryo (heat soul-loss) through one allocatable cooling pool, surfaced on the test bench.

**Architecture:** Pure-C# `ThermalModel` in `Ship.Systems` owns heat dynamics; the cooling unit reuses `ShipSystem` (new `ShipSystemId.Cooling`); `ShipSimulation` composes them as **opt-in** params (off by default) so existing behavior and the 33 EditMode tests are untouched. Game-layer SO + host + bench are thin seams.

**Tech Stack:** Unity 6 (6000.4.2f1), C# (~9), Unity Test Framework (EditMode/NUnit), driven through MCP for Unity.

## Global Constraints

- Engine-free game logic in `Ship.Systems` (no `UnityEngine`); MonoBehaviours are thin seams. Depend graph one-directional.
- The engine-free model is the priority unit-test target; seams verified by compile + the live bench.
- **All thermal/cooling additions to `ShipSimulation` and `CryoBay` are opt-in:** when `cooling`/`thermal` are null and `overheating` is false, behavior is byte-for-byte identical to today. The existing 33 EditMode tests MUST stay green.
- New serialized fields default to current behavior (`enableCooling` defaults false → slice scenes and `SystemsTest`/`TestLevel` unchanged until wired).
- `ReactorTemp`, `CryoTemp` are in `[0..1]`; `ReactorShare`, `ReactorThrottle` in `[0..1]`.
- After any script create/edit, check `read_console` for a clean compile before using new types; poll `editor_state.isCompiling` for domain-reload completion. Paths under `Assets/`, forward slashes. Commit `.meta` files alongside assets.
- One Unity instance: `SpaceSurvivalUnity@11e642b7`. Run EditMode tests via `run_tests` (poll `get_test_job`).

---

## File Structure

**New (`Ship.Systems`, engine-free):**
- `Assets/_Project/Systems/ThermalModel.cs` — heat dynamics + allocation + throttle.
- `Assets/_Project/Systems/Tests/ThermalModelTests.cs`
- `Assets/_Project/Systems/Tests/ShipSimulationThermalTests.cs`

**Modified (`Ship.Systems`):**
- `Assets/_Project/Systems/ShipSystemId.cs` — add `Cooling`.
- `Assets/_Project/Systems/CryoBay.cs` — overheating soul-loss path.
- `Assets/_Project/Systems/ShipSimulation.cs` — opt-in cooling + thermal integration.
- `Assets/_Project/Systems/Tests/CryoBayTests.cs` — overheating tests.

**New (`Ship.Game`):**
- `Assets/_Project/Game/ThermalDefinition.cs` — SO tuning for `ThermalModel`.

**Modified (`Ship.Game`):**
- `Assets/_Project/Game/ShipSimulationHost.cs` — `enableCooling` + cooling/thermal defs + pass-throughs.
- `Assets/_Project/Game/SystemsTestBench.cs` — cooling row, temp gauges, allocation valve.

**New assets / scene wiring (Task 5):**
- `Assets/_Project/Data/Cooling.asset` (+meta) — `ShipSystemDefinition` for the cooling unit.
- `Assets/_Project/Data/Thermal.asset` (+meta) — `ThermalDefinition`.
- Enable cooling on `SystemsTest.unity` (and `TestLevel.unity`) hosts.

---

## Task 1: `ThermalModel` (engine-free)

The heat brain. TDD; the priority test target.

**Files:**
- Create: `Assets/_Project/Systems/ThermalModel.cs`
- Test: `Assets/_Project/Systems/Tests/ThermalModelTests.cs`

**Interfaces:**
- Produces: `Ship.Systems.ThermalModel` — `sealed class`. Ctor `(float reactorHeatPerOutput, float coolingPerCapacity, float cryoHeatLoad, float throttleStartTemp, float throttleFloor, float cryoOverheatThreshold)`. Props: `float ReactorTemp {get}`, `float CryoTemp {get}`, `float ReactorThrottle {get}` (starts 1), `float ReactorShare {get;set}` (clamped [0..1], default 0.5), `bool CryoOverheating {get}`. Method `void Tick(float reactorOutput, float coolingCapacity, float dt)`.

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/ThermalModelTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ThermalModelTests
    {
        // heat=0.01/out, cool=0.01/cap, cryoLoad=0.1, throttleStart=0.7, floor=0.2, cryoThresh=0.5
        static ThermalModel Make() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);

        [Test]
        public void Reactor_heats_with_output_when_uncooled()
        {
            var m = Make();
            m.Tick(100f, 0f, 0.1f); // 0.01*100*0.1 = 0.1
            Assert.AreEqual(0.1f, m.ReactorTemp, 1e-4);
        }

        [Test]
        public void Cooling_reduces_reactor_temp()
        {
            var m = Make();
            for (int i = 0; i < 5; i++) m.Tick(100f, 0f, 0.1f); // warm to 0.5
            float hot = m.ReactorTemp;
            m.ReactorShare = 1f;
            m.Tick(0f, 100f, 0.1f); // all cooling to reactor, no output
            Assert.Less(m.ReactorTemp, hot);
        }

        [Test]
        public void ReactorShare_one_cools_reactor_only_so_cryo_heats()
        {
            var m = Make();
            m.ReactorShare = 1f;
            m.Tick(0f, 100f, 0.1f);
            Assert.AreEqual(0f, m.ReactorTemp, 1e-4);   // reactor: no output, fully cooled
            Assert.Greater(m.CryoTemp, 0f);             // cryo: got no cooling, heat load warms it
        }

        [Test]
        public void ReactorShare_zero_cools_cryo_only()
        {
            var m = Make();
            m.ReactorShare = 0f;
            m.Tick(50f, 100f, 0.1f); // cryo gets all 100 cooling -> stays 0; reactor uncooled -> heats
            Assert.AreEqual(0f, m.CryoTemp, 1e-4);
            Assert.Greater(m.ReactorTemp, 0f);
        }

        [Test]
        public void Throttle_is_full_below_start_and_floors_at_max_temp()
        {
            var m = Make();
            Assert.AreEqual(1f, m.ReactorThrottle, 1e-4); // cold
            for (int i = 0; i < 20; i++) m.Tick(100f, 0f, 0.1f); // drive temp to 1.0
            Assert.AreEqual(1f, m.ReactorTemp, 1e-4);
            Assert.AreEqual(0.2f, m.ReactorThrottle, 1e-3); // floor
        }

        [Test]
        public void Throttle_ramps_between_start_and_max()
        {
            var m = Make();
            // temp 0.85 -> t=(0.85-0.7)/0.3=0.5 -> lerp(1,0.2,0.5)=0.6
            for (int i = 0; i < 85; i++) m.Tick(10f, 0f, 0.1f); // 0.01*10*0.1=0.01 per tick * 85 = 0.85
            Assert.AreEqual(0.85f, m.ReactorTemp, 1e-2);
            Assert.AreEqual(0.6f, m.ReactorThrottle, 0.05f);
        }

        [Test]
        public void CryoOverheating_flips_at_threshold()
        {
            var m = Make();
            Assert.IsFalse(m.CryoOverheating);
            m.ReactorShare = 1f; // starve cryo
            for (int i = 0; i < 60; i++) m.Tick(0f, 0f, 0.1f); // cryoLoad 0.1*0.1=0.01/tick -> 0.6 > 0.5
            Assert.IsTrue(m.CryoOverheating);
        }

        [Test]
        public void ReactorShare_is_clamped()
        {
            var m = Make();
            m.ReactorShare = 5f;  Assert.AreEqual(1f, m.ReactorShare, 1e-4);
            m.ReactorShare = -2f; Assert.AreEqual(0f, m.ReactorShare, 1e-4);
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests via MCP `run_tests`.
Expected: FAIL — `ThermalModel` does not exist (compile error in the test asmdef).

- [ ] **Step 3: Implement `ThermalModel.cs`**

```csharp
namespace Ship.Systems
{
    /// Heat dynamics for the reactor and cryo, fed by one contended cooling pool.
    /// ReactorShare allocates cooling capacity between reactor (overheat -> throttle)
    /// and cryo (overheat -> soul loss). No Unity dependency.
    public sealed class ThermalModel
    {
        readonly float _reactorHeatPerOutput;
        readonly float _coolingPerCapacity;
        readonly float _cryoHeatLoad;
        readonly float _throttleStartTemp;
        readonly float _throttleFloor;
        readonly float _cryoOverheatThreshold;

        public float ReactorTemp { get; private set; }
        public float CryoTemp { get; private set; }
        public float ReactorThrottle { get; private set; } = 1f;

        float _reactorShare = 0.5f;
        public float ReactorShare { get => _reactorShare; set => _reactorShare = Clamp01(value); }

        public bool CryoOverheating => CryoTemp >= _cryoOverheatThreshold;

        public ThermalModel(float reactorHeatPerOutput, float coolingPerCapacity, float cryoHeatLoad,
            float throttleStartTemp, float throttleFloor, float cryoOverheatThreshold)
        {
            _reactorHeatPerOutput = reactorHeatPerOutput;
            _coolingPerCapacity = coolingPerCapacity;
            _cryoHeatLoad = cryoHeatLoad;
            _throttleStartTemp = throttleStartTemp;
            _throttleFloor = throttleFloor;
            _cryoOverheatThreshold = cryoOverheatThreshold;
        }

        public void Tick(float reactorOutput, float coolingCapacity, float dt)
        {
            float toReactor = coolingCapacity * _reactorShare;
            float toCryo = coolingCapacity * (1f - _reactorShare);

            ReactorTemp = Clamp01(ReactorTemp + (_reactorHeatPerOutput * reactorOutput - _coolingPerCapacity * toReactor) * dt);
            CryoTemp = Clamp01(CryoTemp + (_cryoHeatLoad - _coolingPerCapacity * toCryo) * dt);
            ReactorThrottle = ComputeThrottle(ReactorTemp);
        }

        float ComputeThrottle(float temp)
        {
            if (temp <= _throttleStartTemp || _throttleStartTemp >= 1f) return 1f;
            float t = Clamp01((temp - _throttleStartTemp) / (1f - _throttleStartTemp));
            return 1f + (_throttleFloor - 1f) * t;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests via MCP `run_tests`; poll `get_test_job`.
Expected: all `ThermalModelTests` PASS; total green count 33 + 8 = 41.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ThermalModel.cs Assets/_Project/Systems/Tests/ThermalModelTests.cs
git commit -m "feat(sim): ThermalModel — contended cooling, reactor throttle, cryo overheat (8 tests)"
```

---

## Task 2: `ShipSystemId.Cooling` + `CryoBay` overheating path

Add the Cooling id and a third soul-loss path on the bay, mirroring the existing zone-hazard loop.

**Files:**
- Modify: `Assets/_Project/Systems/ShipSystemId.cs`
- Modify: `Assets/_Project/Systems/CryoBay.cs`
- Test: `Assets/_Project/Systems/Tests/CryoBayTests.cs`

**Interfaces:**
- Produces: `ShipSystemId` now `{ Reactor, LifeSupport, Cooling }`. `CryoBay` ctor gains a 5th param `float overheatSecondsPerSoul = 1f`; `CryoBay.Tick` gains a 4th param `bool overheating = false`.

- [ ] **Step 1: Add `Cooling` to the enum** — `ShipSystemId.cs`

```csharp
namespace Ship.Systems
{
    public enum ShipSystemId { Reactor, LifeSupport, Cooling }
}
```

- [ ] **Step 2: Write the failing tests** — append to `Assets/_Project/Systems/Tests/CryoBayTests.cs` (inside the test class)

```csharp
        [Test]
        public void Overheating_loses_souls_independent_of_oxygen()
        {
            var bay = new CryoBay(10, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f, overheatSecondsPerSoul: 1f);
            // oxygen healthy (1.0), but overheating -> souls still lost at 1/sec
            bay.Tick(1f, 1f, zoneHazard: false, overheating: true);
            Assert.AreEqual(9, bay.SoulsRemaining);
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void Not_overheating_preserves_souls()
        {
            var bay = new CryoBay(10, 0.3f, 2f, overheatSecondsPerSoul: 1f);
            bay.Tick(1f, 5f, zoneHazard: false, overheating: false);
            Assert.AreEqual(10, bay.SoulsRemaining);
            Assert.IsFalse(bay.AtRisk);
        }
```

(Note the existing `CryoBay` ctor already takes `zoneHazardSecondsPerSoul` as a named optional; the new `overheatSecondsPerSoul` follows it.)

- [ ] **Step 3: Run the tests to verify they fail**

Run EditMode tests. Expected: FAIL — `CryoBay.Tick`/ctor have no `overheating`/`overheatSecondsPerSoul` parameters (compile error).

- [ ] **Step 4: Modify `CryoBay.cs`**

Add the field next to `_zoneHazardSecondsPerSoul`/`_hazardTimer`:
```csharp
        readonly float _overheatSecondsPerSoul;
        float _overheatTimer;
```

Change the constructor to accept and store it:
```csharp
        public CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost,
            float zoneHazardSecondsPerSoul = 1f, float overheatSecondsPerSoul = 1f)
        {
            SoulsTotal = soulsTotal;
            _oxygenThreshold = oxygenThreshold;
            _secondsPerSoulLost = secondsPerSoulLost;
            _zoneHazardSecondsPerSoul = zoneHazardSecondsPerSoul;
            _overheatSecondsPerSoul = overheatSecondsPerSoul;
        }
```

Change `Tick` to take `overheating` and add the loss loop (after the existing `zoneHazard` block, before the `SoulsLost >= SoulsTotal` reset):
```csharp
        public void Tick(float oxygen, float dt, bool zoneHazard = false, bool overheating = false)
        {
            if (oxygen >= _oxygenThreshold) _starveTimer = 0f;
            else
            {
                _starveTimer += dt;
                while (_starveTimer >= _secondsPerSoulLost && SoulsLost < SoulsTotal)
                {
                    SoulsLost++;
                    _starveTimer -= _secondsPerSoulLost;
                }
            }

            if (zoneHazard)
            {
                _hazardTimer += dt;
                while (_hazardTimer >= _zoneHazardSecondsPerSoul && SoulsLost < SoulsTotal)
                {
                    SoulsLost++;
                    _hazardTimer -= _zoneHazardSecondsPerSoul;
                }
            }
            else _hazardTimer = 0f;

            if (overheating)
            {
                _overheatTimer += dt;
                while (_overheatTimer >= _overheatSecondsPerSoul && SoulsLost < SoulsTotal)
                {
                    SoulsLost++;
                    _overheatTimer -= _overheatSecondsPerSoul;
                }
            }
            else _overheatTimer = 0f;

            if (SoulsLost >= SoulsTotal) { _starveTimer = 0f; _hazardTimer = 0f; _overheatTimer = 0f; }
            AtRisk = (oxygen < _oxygenThreshold) || zoneHazard || overheating;
        }
```

- [ ] **Step 5: Run the tests to verify they pass**

Run EditMode tests. Expected: new CryoBay tests PASS; the existing CryoBay/CryoBayHazard tests still PASS (they call `Tick` with `overheating` defaulting false); total 43.

- [ ] **Step 6: Commit**

```bash
git add Assets/_Project/Systems/ShipSystemId.cs Assets/_Project/Systems/CryoBay.cs Assets/_Project/Systems/Tests/CryoBayTests.cs
git commit -m "feat(sim): ShipSystemId.Cooling + CryoBay heat soul-loss path (2 tests)"
```

---

## Task 3: `ShipSimulation` cooling + thermal integration (opt-in)

Compose cooling + thermal: shared power budget, reactor throttle, cryo overheat routing, `SystemFor(Cooling)`, readouts. Off by default → existing tests untouched.

**Files:**
- Modify: `Assets/_Project/Systems/ShipSimulation.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationThermalTests.cs` (new)

**Interfaces:**
- Consumes: `ThermalModel`, `ShipSystem` (Cooling), `CryoBay.Tick(oxygen,dt,zoneHazard,overheating)`.
- Produces: `ShipSimulation` ctor gains two trailing optional params `ShipSystem cooling = null, ThermalModel thermal = null`. New members: `float ReactorTemp`, `float CryoTemp`, `bool CryoOverheating`, `float CoolingCapacity` (all read-only), `bool HasThermal`, `float ReactorShare {get;set}`. `SystemFor(ShipSystemId.Cooling)` returns the cooling system (or null if none).

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/ShipSimulationThermalTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationThermalTests
    {
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f), 1f);
        static ShipSystem Cooling(float cond) => new ShipSystem(ShipSystemId.Cooling, new ShipSystemConfig(100f, 40f, 0f, 0.5f), cond);
        static ThermalModel Thermal() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);

        [Test]
        public void Cooling_draws_from_shared_power_budget_reducing_oxygen_vs_baseline()
        {
            // baseline: no cooling
            var baseSim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f);
            // with cooling drawing 40 power on top of life's 60
            var coolSim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: Cooling(1f), thermal: Thermal());
            for (int i = 0; i < 10; i++) { baseSim.Tick(0.1f); coolSim.Tick(0.1f); }
            Assert.Greater(baseSim.Oxygen, coolSim.Oxygen, "shared budget should starve O2 when cooling also draws");
        }

        [Test]
        public void Overheated_reactor_throttles_power()
        {
            // cooling failed (condition 0) -> no cooling -> reactor overheats -> throttle cuts Power
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: Cooling(0f), thermal: Thermal());
            for (int i = 0; i < 200; i++) sim.Tick(0.1f); // reactor runs hot with no cooling
            Assert.Greater(sim.ReactorTemp, 0.7f);
            Assert.Less(sim.Power, 100f, "throttle should reduce power below full reactor output");
        }

        [Test]
        public void Starving_cryo_cooling_share_overheats_cryo_and_loses_souls()
        {
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: Cooling(1f), thermal: Thermal());
            sim.ReactorShare = 1f; // all cooling to reactor, none to cryo
            for (int i = 0; i < 200; i++) sim.Tick(0.1f);
            Assert.IsTrue(sim.CryoOverheating);
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);
        }

        [Test]
        public void SystemFor_returns_cooling_when_configured()
        {
            var cool = Cooling(1f);
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f,
                cooling: cool, thermal: Thermal());
            Assert.AreSame(cool, sim.SystemFor(ShipSystemId.Cooling));
            Assert.IsTrue(sim.HasThermal);
        }

        [Test]
        public void Without_cooling_oxygen_path_is_unchanged()
        {
            // no cooling/thermal: HasThermal false, temps 0, power = full reactor output
            var sim = new ShipSimulation(Reactor(), Life(), new CryoBay(50, 0.3f, 2f), null, 0f);
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasThermal);
            Assert.AreEqual(0f, sim.ReactorTemp, 1e-4);
            Assert.AreEqual(100f, sim.Power, 1e-3);
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests. Expected: FAIL — `ShipSimulation` ctor has no `cooling`/`thermal` params and no thermal members (compile error).

- [ ] **Step 3: Modify `ShipSimulation.cs`**

Add fields (next to `_fault` etc.):
```csharp
        readonly ShipSystem _cooling;
        readonly ThermalModel _thermal;
```

Extend the constructor signature and assignments — add the two trailing params and store them:
```csharp
        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f,
            ShipMap map = null, SpreadingFault fault = null, float systemFaultDecayPerSecond = 0f,
            ShipSystem cooling = null, ThermalModel thermal = null)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            _map = map;
            _fault = fault;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;
            _cooling = cooling;
            _thermal = thermal;
            Oxygen = Clamp01(startingOxygen);
        }
```

Add readouts (near `Power`/`Oxygen`):
```csharp
        public float CoolingCapacity { get; private set; }
        public bool HasThermal => _thermal != null;
        public float ReactorTemp => _thermal != null ? _thermal.ReactorTemp : 0f;
        public float CryoTemp => _thermal != null ? _thermal.CryoTemp : 0f;
        public bool CryoOverheating => _thermal != null && _thermal.CryoOverheating;
        public float ReactorShare
        {
            get => _thermal != null ? _thermal.ReactorShare : 0.5f;
            set { if (_thermal != null) _thermal.ReactorShare = value; }
        }
```

Replace `SystemFor`:
```csharp
        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor :
            id == ShipSystemId.Cooling ? _cooling :
            LifeSupport;
```

Rewrite the body of `Tick` from the `Reactor.Decay(dt);` line through the `CryoBay.Tick(...)` line (keep the elapsed/faultDriver/fault-damage block above it exactly as-is):
```csharp
            Reactor.Decay(dt);
            LifeSupport.Decay(dt);
            _cooling?.Decay(dt);

            float throttle = _thermal != null ? _thermal.ReactorThrottle : 1f;
            float effectiveReactorOutput = Reactor.UngatedOutput * throttle;
            Power = effectiveReactorOutput;

            float totalPowerDemand = LifeSupport.Config.PowerDemand + (_cooling != null ? _cooling.Config.PowerDemand : 0f);
            float powerSatisfaction = totalPowerDemand <= 0f ? 1f : Clamp01(Power / totalPowerDemand);

            CoolingCapacity = (_cooling != null ? _cooling.UngatedOutput : 0f) * powerSatisfaction;
            _thermal?.Tick(effectiveReactorOutput, CoolingCapacity, dt);

            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;
            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            bool overheating = _thermal != null && _thermal.CryoOverheating;
            CryoBay.Tick(Oxygen, dt, cryoHazard, overheating);
```

(Behavior with `_cooling == null && _thermal == null`: `throttle=1`, `totalPowerDemand=LifeSupport.PowerDemand`, `CoolingCapacity=0`, `overheating=false` — identical to the previous `Power = Reactor.UngatedOutput` path.)

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests. Expected: `ShipSimulationThermalTests` PASS; existing `ShipSimulationTests`/`ShipSimulationFaultTests` still PASS (no-cooling path unchanged); total 48.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ShipSimulation.cs Assets/_Project/Systems/Tests/ShipSimulationThermalTests.cs
git commit -m "feat(sim): ShipSimulation cooling+thermal integration (opt-in, 5 tests)"
```

---

## Task 4: Game layer — `ThermalDefinition` SO + host wiring + bench UI

Thin seams. Verified by compile + the existing suite staying green (no engine-free logic changed).

**Files:**
- Create: `Assets/_Project/Game/ThermalDefinition.cs`
- Modify: `Assets/_Project/Game/ShipSimulationHost.cs`
- Modify: `Assets/_Project/Game/SystemsTestBench.cs`

**Interfaces:**
- Produces: `Ship.ThermalDefinition` SO. `ShipSimulationHost` new serialized fields `enableCooling`, `coolingDef` (`ShipSystemDefinition`), `thermalDef` (`ThermalDefinition`), `coolingStartCondition`; new pass-throughs `ReactorTemp`, `CryoTemp`, `CryoOverheating`, `CoolingCapacity`, `HasThermal`, `ReactorShare {get;set}`.

- [ ] **Step 1: Create `ThermalDefinition.cs`**

```csharp
using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Thermal Definition", fileName = "ThermalDefinition")]
    public sealed class ThermalDefinition : ScriptableObject
    {
        [Min(0f)] public float reactorHeatPerOutput = 0.003f;
        [Min(0f)] public float coolingPerCapacity = 0.006f;
        [Min(0f)] public float cryoHeatLoad = 0.05f;
        [Range(0f, 1f)] public float throttleStartTemp = 0.7f;
        [Range(0f, 1f)] public float throttleFloor = 0.2f;
        [Range(0f, 1f)] public float cryoOverheatThreshold = 0.7f;
        [Min(0.1f)] public float cryoOverheatSecondsPerSoul = 3f;
    }
}
```

- [ ] **Step 2: Wire cooling into `ShipSimulationHost.cs`**

Add serialized fields after the `Mechanics toggles` block:
```csharp
        [Header("Thermal / Cooling (optional)")]
        [SerializeField] bool enableCooling;
        [SerializeField] ShipSystemDefinition coolingDef;
        [SerializeField] ThermalDefinition thermalDef;
        [SerializeField, Range(0f, 1f)] float coolingStartCondition = 1f;
```

Replace the entire `Awake()` body with this single-construction version (folds the existing fault branches into locals and threads cooling/thermal — behavior identical when `enableCooling` is false and fault toggles hold their prior values):
```csharp
        void Awake()
        {
            var reactorConfig = reactor.ToConfig();
            var lifeSupportConfig = lifeSupport.ToConfig();
            if (!enableEntropy)
            {
                reactorConfig = WithoutDecay(reactorConfig);
                lifeSupportConfig = WithoutDecay(lifeSupportConfig);
            }
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactorConfig, reactorStartCondition);
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupportConfig, lifeSupportStartCondition);

            ShipSystem coolingSystem = null;
            ThermalModel thermal = null;
            float overheatSecondsPerSoul = 1f;
            if (enableCooling && coolingDef != null && thermalDef != null)
            {
                var coolingConfig = coolingDef.ToConfig();
                if (!enableEntropy) coolingConfig = WithoutDecay(coolingConfig);
                coolingSystem = new ShipSystem(ShipSystemId.Cooling, coolingConfig, coolingStartCondition);
                thermal = new ThermalModel(thermalDef.reactorHeatPerOutput, thermalDef.coolingPerCapacity,
                    thermalDef.cryoHeatLoad, thermalDef.throttleStartTemp, thermalDef.throttleFloor,
                    thermalDef.cryoOverheatThreshold);
                overheatSecondsPerSoul = thermalDef.cryoOverheatSecondsPerSoul;
            }

            IFaultDriver faultDriver = null;
            ShipMap map = null;
            SpreadingFault fault = null;
            float systemFaultDecay = 0f;
            float zoneHazardSecs = 1f;
            if (enableFault && spreadingFault != null)
            {
                fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);
                map = ShipMap.Default();
                systemFaultDecay = spreadingFault.systemFaultDecayPerSecond;
                zoneHazardSecs = spreadingFault.cryoZoneSoulHazardSecondsPerSoul;
                Exposure = new PlayerExposure(
                    exposureDef ? exposureDef.riseRate : 0.4f,
                    exposureDef ? exposureDef.ventRate : 0.6f);
            }
            else if (enableFault)
            {
                faultDriver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
            }

            var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost,
                zoneHazardSecs, overheatSecondsPerSoul);
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                faultDriver: faultDriver, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                startingOxygen: 1f, map: map, fault: fault, systemFaultDecayPerSecond: systemFaultDecay,
                cooling: coolingSystem, thermal: thermal);
        }
```

Add pass-throughs (next to `ExposureValue`/`SpreadingMode`):
```csharp
        public float ReactorTemp => Simulation != null ? Simulation.ReactorTemp : 0f;
        public float CryoTemp => Simulation != null ? Simulation.CryoTemp : 0f;
        public bool CryoOverheating => Simulation != null && Simulation.CryoOverheating;
        public float CoolingCapacity => Simulation != null ? Simulation.CoolingCapacity : 0f;
        public bool HasThermal => Simulation != null && Simulation.HasThermal;
        public float ReactorShare
        {
            get => Simulation != null ? Simulation.ReactorShare : 0.5f;
            set { if (Simulation != null) Simulation.ReactorShare = value; }
        }
```

- [ ] **Step 3: Add the cooling section to `SystemsTestBench.cs`**

Insert this block in `OnGUI` after the `— CRYO —` section and before the `— SPREADING FAULT —` section:
```csharp
            GUILayout.Label("— THERMAL / COOLING —");
            if (host.HasThermal)
            {
                SystemRow("Cooling", sim.SystemFor(ShipSystemId.Cooling));
                GUILayout.Label($"Cooling capacity : {host.CoolingCapacity:0}");
                GUILayout.Label($"Reactor temp : {host.ReactorTemp:P0}   throttle {(host.ReactorTemp > 0f ? "" : "")}");
                GUILayout.Label($"Cryo temp    : {host.CryoTemp:P0}   {(host.CryoOverheating ? "OVERHEATING" : "")}");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Cooling to: reactor {host.ReactorShare:P0} / cryo {(1f - host.ReactorShare):P0}", GUILayout.Width(280));
                if (GUILayout.Button("<< reactor", GUILayout.Width(95))) host.ReactorShare = Mathf.Clamp01(host.ReactorShare + 0.1f);
                if (GUILayout.Button("cryo >>", GUILayout.Width(95))) host.ReactorShare = Mathf.Clamp01(host.ReactorShare - 0.1f);
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("(cooling not enabled on host)");
            GUILayout.Space(8);
```

(`Mathf` and `ShipSystemId` are already available — the file uses `UnityEngine` and `Ship.Systems`.)

- [ ] **Step 4: Compile-verify via MCP**

Refresh Unity, wait for `editor_state.isCompiling == false`, `read_console` (Error) clean. Run EditMode tests.
Expected: compile clean; 48/48 green (no engine-free logic changed; `enableCooling` defaults false so existing scenes are unchanged).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Game/ThermalDefinition.cs Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/SystemsTestBench.cs
git commit -m "feat(game): ThermalDefinition + host cooling wiring + bench cooling/temps/valve"
```

---

## Task 5: Data assets + enable cooling in the scenes + smoke-test

Create the tuning assets, turn cooling on in `SystemsTest.unity` and `TestLevel.unity`, and verify the loop live.

**Files:**
- Create: `Assets/_Project/Data/Cooling.asset` (+meta), `Assets/_Project/Data/Thermal.asset` (+meta)
- Modify (via MCP): `Assets/_Project/Scenes/SystemsTest.unity`, `Assets/_Project/Scenes/TestLevel.unity`

- [ ] **Step 1: Create the assets via MCP `execute_code`**

```csharp
var cooling = UnityEngine.ScriptableObject.CreateInstance<Ship.ShipSystemDefinition>();
cooling.maxOutput = 100f; cooling.powerDemand = 40f; cooling.decayPerSecond = 0f; cooling.repairPerSecond = 0.5f;
UnityEditor.AssetDatabase.CreateAsset(cooling, "Assets/_Project/Data/Cooling.asset");

var thermal = UnityEngine.ScriptableObject.CreateInstance<Ship.ThermalDefinition>();
thermal.reactorHeatPerOutput = 0.003f; thermal.coolingPerCapacity = 0.006f; thermal.cryoHeatLoad = 0.05f;
thermal.throttleStartTemp = 0.7f; thermal.throttleFloor = 0.2f; thermal.cryoOverheatThreshold = 0.7f;
thermal.cryoOverheatSecondsPerSoul = 3f;
UnityEditor.AssetDatabase.CreateAsset(thermal, "Assets/_Project/Data/Thermal.asset");
UnityEditor.AssetDatabase.SaveAssets();
return "created Cooling.asset + Thermal.asset";
```

- [ ] **Step 2: Enable cooling on both scene hosts via MCP `execute_code`**

For each scene path in `["Assets/_Project/Scenes/SystemsTest.unity", "Assets/_Project/Scenes/TestLevel.unity"]`: open it, find the `ShipSimulationHost`, set `enableCooling=true`, assign `coolingDef`=Cooling.asset and `thermalDef`=Thermal.asset, `MarkSceneDirty`, `SaveScene`. (Ensure the editor is NOT in Play mode first — `manage_editor` stop.) Example for one scene:
```csharp
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/SystemsTest.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
var host = UnityEngine.Object.FindObjectOfType<Ship.ShipSimulationHost>();
var so = new UnityEditor.SerializedObject(host);
so.FindProperty("enableCooling").boolValue = true;
so.FindProperty("coolingDef").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<Ship.ShipSystemDefinition>("Assets/_Project/Data/Cooling.asset");
so.FindProperty("thermalDef").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<Ship.ThermalDefinition>("Assets/_Project/Data/Thermal.asset");
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
return "SystemsTest cooling=" + so.FindProperty("enableCooling").boolValue + " saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
```

- [ ] **Step 3: Smoke-test the loop via MCP `execute_code`** (engine-free, deterministic — same pattern used to validate earlier systems)

Construct the sim exactly as the host does (reactor 100/0/0/0.5, life 0.2/60/0/0.5, cooling 100/40/0/0.5, thermal from Thermal.asset values, cryo 50/0.3/2) and assert: (a) at `ReactorShare=0.5` with all systems healthy, `ReactorTemp` stabilizes (does not pin at 1); (b) failing cooling (`Trip`) drives `ReactorTemp` up and `Power` below 100 (throttle); (c) `ReactorShare=1` overheats cryo and loses souls. Print the trajectory. Expected: matches the three behaviors; no exceptions.

- [ ] **Step 4: Live bench check (optional, user-facing)**

Enter Play on `SystemsTest.unity`; the bench shows the Cooling row, reactor/cryo temps, capacity, and the allocation valve. Fail cooling → watch reactor temp climb and throttle bite; slide the valve to cryo-starve → watch "OVERHEATING" and souls tick down. Stop Play.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Data/Cooling.asset Assets/_Project/Data/Cooling.asset.meta Assets/_Project/Data/Thermal.asset Assets/_Project/Data/Thermal.asset.meta Assets/_Project/Scenes/SystemsTest.unity Assets/_Project/Scenes/TestLevel.unity
git commit -m "feat(scene): enable cooling in SystemsTest + TestLevel; tuning assets; smoke-tested"
```

- [ ] **Step 6: Update the progress ledger**

Append a Cooling section to `.git/sdd/progress.md` (tasks complete, final EditMode count 48, cooling wired in both scenes, `AWAITING: user feel-pass of cooling`). Commit it.

---

## Self-Review

**Spec coverage:**
- §3.1 `ThermalModel` (temps, share, throttle, overheating) → Task 1. ✓
- §3.2 cooling unit = `ShipSystem` + `ShipSystemId.Cooling` + `SystemFor` → Tasks 2 (enum) + 3 (SystemFor). ✓
- §3.3 `CryoBay` overheating third path → Task 2. ✓
- §3.4 `ShipSimulation` opt-in: shared power budget, throttle loop, cooling capacity, cryo overheat routing, readouts → Task 3. ✓
- §4 `ThermalDefinition`, host `enableCooling`/defs/pass-throughs, bench cooling row + temps + valve → Task 4. ✓
- §5 tests: ThermalModel isolation, CryoBay overheating, ShipSimulation shared-budget/throttle/overheat + no-cooling baseline → Tasks 1–3. ✓
- §2 opt-in/off-by-default & 33 tests green → enforced in every task's expected counts and the no-cooling baseline test (Task 3 Step 1). ✓
- §2 out-of-scope (meltdown, in-world valve) → not built. ✓

**Placeholder scan:** No TBD/TODO; every code step has full code; every run step states expected output and the running test count (33→41→43→48). ✓

**Type consistency:** `ThermalModel` ctor/members identical across Tasks 1, 3, 4. `CryoBay` ctor `(…, zoneHazardSecondsPerSoul=1f, overheatSecondsPerSoul=1f)` and `Tick(oxygen,dt,zoneHazard=false,overheating=false)` consistent across Tasks 2–3 and the host (Task 4). `ShipSimulation` trailing params `cooling=null, thermal=null` and readouts (`ReactorTemp/CryoTemp/CryoOverheating/CoolingCapacity/HasThermal/ReactorShare`) consistent across Tasks 3–4. `ShipSystemId.Cooling` used in Tasks 2–4. Host serialized names (`enableCooling`, `coolingDef`, `thermalDef`, `coolingStartCondition`) consistent between Task 4 and Task 5 wiring. ✓
