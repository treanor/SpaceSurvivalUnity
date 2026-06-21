# Life Support — AtmosphereModel — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Bring Life Support up to the cooling/reactor standard — an engine-free `AtmosphereModel` (per-zone O₂ + CO₂, contended maintain-distribution, emergency reserve), integrated opt-in so cryo depends on its zone's *breathability* instead of a single global oxygen number.

**Architecture:** Pure-C# `AtmosphereModel` in `Ship.Systems` owns per-zone two-gas air; `ShipSimulation` composes it as a trailing **opt-in** param (null → today's single-`Oxygen` path). When on, the sim feeds life-support output to the atmosphere and passes the cryo zone's breathable state into `CryoBay.Tick` as a 1/0 oxygen signal (no `CryoBay` change). Game-layer SO + host + bench are thin seams. This is sub-project B of the Reactor+LifeSupport spec.

**Tech Stack:** Unity 6 (6000.4.2f1), C# (~9), Unity Test Framework (EditMode/NUnit), driven through MCP for Unity.

## Global Constraints

- Engine-free game logic in `Ship.Systems` (no `UnityEngine`); MonoBehaviours are thin seams.
- The model is the priority unit-test target; seams verified by compile + the live bench.
- **Opt-in:** with `atmosphere == null`, `ShipSimulation.Tick` keeps the existing `Oxygen += (production − consumption)·dt` path and the existing cryo O₂-starve trigger — byte-for-byte identical to today. The existing 57 EditMode tests MUST stay green.
- New serialized fields default to current behavior (`enableAtmosphere` defaults false → other scenes unchanged).
- All gas levels (`O2`, `CO2`), `O2Reserve` in `[0..1]`. A zone is **breathable** ⇔ `O2 ≥ o2Threshold` **and** `CO2 ≤ co2ToxicThreshold`.
- Cryo zone = `ZoneId.CryoBay`. When atmosphere is on, the legacy `Oxygen` readout mirrors the cryo zone's O₂.
- After any script create/edit, check `read_console` for a clean compile; poll `editor_state.isCompiling`. Paths under `Assets/`, forward slashes. Commit `.meta` files.
- One Unity instance: `SpaceSurvivalUnity@11e642b7`. Run EditMode tests via `run_tests` (poll `get_test_job`).

---

## File Structure

**New (`Ship.Systems`):**
- `Assets/_Project/Systems/AtmosphereModel.cs`
- `Assets/_Project/Systems/Tests/AtmosphereModelTests.cs`
- `Assets/_Project/Systems/Tests/ShipSimulationAtmosphereTests.cs`

**Modified (`Ship.Systems`):**
- `Assets/_Project/Systems/ShipSimulation.cs` — opt-in `atmosphere`: feed output, cryo breathability, readouts.

**New (`Ship.Game`):**
- `Assets/_Project/Game/AtmosphereDefinition.cs` — SO tuning + managed zones.

**Modified (`Ship.Game`):**
- `Assets/_Project/Game/ShipSimulationHost.cs` — `enableAtmosphere` + `atmosphereDef` + pass-throughs + construction.
- `Assets/_Project/Game/SystemsTestBench.cs` — per-zone O₂/CO₂ + maintain toggles + reserve + flood buttons.

**New assets / scene wiring (Task 4):**
- `Assets/_Project/Data/Atmosphere.asset` (+meta) — `AtmosphereDefinition`.
- Enable atmosphere on `SystemsTest.unity` + `TestLevel.unity`.

---

## Task 1: `AtmosphereModel` (engine-free)

TDD; the priority test target. The biggest model in the sim.

**Files:**
- Create: `Assets/_Project/Systems/AtmosphereModel.cs`
- Test: `Assets/_Project/Systems/Tests/AtmosphereModelTests.cs`

**Interfaces:**
- Produces: `Ship.Systems.AtmosphereModel` — `sealed class`. Ctor `(System.Collections.Generic.IReadOnlyList<ZoneId> zones, float o2GenPerOutput, float scrubPerOutput, float o2ConsumptionPerZone, float co2ProductionPerZone, float o2Threshold, float co2ToxicThreshold, float reserveRefillRate, float reserveFloodAmount, float startingReserve = 1f)`. Members: `float O2Reserve {get}`, `IReadOnlyList<ZoneId> Zones {get}`, `float O2(ZoneId)`, `float CO2(ZoneId)`, `bool Breathable(ZoneId)`, `bool IsMaintained(ZoneId)`, `void SetMaintained(ZoneId, bool)`, `void Tick(float lifeSupportOutput, float dt)`, `void FloodZone(ZoneId)`. On construction each zone starts `O2=1, CO2=0, Maintained=true`.

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/AtmosphereModelTests.cs`

```csharp
using NUnit.Framework;
using System.Collections.Generic;

namespace Ship.Systems.Tests
{
    public sealed class AtmosphereModelTests
    {
        static readonly ZoneId[] TwoZones = { ZoneId.CryoBay, ZoneId.Corridor };

        // gen 0.02/out, scrub 0.02/out, consume 0.05/s, co2 produce 0.05/s, o2thr 0.5, co2thr 0.5, refill 0.1, flood 0.5
        static AtmosphereModel Make(float startingReserve = 1f) =>
            new AtmosphereModel(TwoZones, 0.02f, 0.02f, 0.05f, 0.05f, 0.5f, 0.5f, 0.1f, 0.5f, startingReserve);

        [Test]
        public void Starts_full_and_breathable()
        {
            var a = Make();
            Assert.AreEqual(1f, a.O2(ZoneId.CryoBay), 1e-4);
            Assert.AreEqual(0f, a.CO2(ZoneId.CryoBay), 1e-4);
            Assert.IsTrue(a.Breathable(ZoneId.CryoBay));
            Assert.IsTrue(a.IsMaintained(ZoneId.CryoBay));
        }

        [Test]
        public void Unmaintained_zone_loses_o2_and_builds_co2()
        {
            var a = Make();
            a.SetMaintained(ZoneId.Corridor, false);
            for (int i = 0; i < 100; i++) a.Tick(100f, 0.1f); // plenty of output, but corridor excluded
            Assert.Less(a.O2(ZoneId.Corridor), 1f);   // no gen, only consumption
            Assert.Greater(a.CO2(ZoneId.Corridor), 0f); // no scrub, only production
            Assert.IsFalse(a.Breathable(ZoneId.Corridor));
        }

        [Test]
        public void Maintained_zone_holds_breathable_with_enough_output()
        {
            var a = Make();
            for (int i = 0; i < 100; i++) a.Tick(100f, 0.1f); // ample output to both zones
            Assert.IsTrue(a.Breathable(ZoneId.CryoBay));
        }

        [Test]
        public void Output_splits_equally_across_maintained_zones()
        {
            var a = Make();
            // both maintained -> symmetric; after a tick both zones identical
            a.Tick(10f, 0.1f);
            Assert.AreEqual(a.O2(ZoneId.CryoBay), a.O2(ZoneId.Corridor), 1e-5);
            Assert.AreEqual(a.CO2(ZoneId.CryoBay), a.CO2(ZoneId.Corridor), 1e-5);
        }

        [Test]
        public void High_co2_makes_a_zone_unbreathable_even_at_good_o2()
        {
            // scrub 0 so CO2 climbs; gen huge so O2 stays pinned high
            var a = new AtmosphereModel(TwoZones, 1f, 0f, 0f, 0.1f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            for (int i = 0; i < 100; i++) a.Tick(100f, 0.1f);
            Assert.AreEqual(1f, a.O2(ZoneId.CryoBay), 1e-4);   // O2 healthy
            Assert.Greater(a.CO2(ZoneId.CryoBay), 0.5f);        // CO2 toxic
            Assert.IsFalse(a.Breathable(ZoneId.CryoBay));       // unbreathable from CO2 alone
        }

        [Test]
        public void FloodZone_raises_o2_and_drains_reserve()
        {
            var a = Make(1f);
            a.SetMaintained(ZoneId.CryoBay, false);
            for (int i = 0; i < 60; i++) a.Tick(0f, 0.1f); // deplete cryo O2 (no output)
            float before = a.O2(ZoneId.CryoBay);
            float reserveBefore = a.O2Reserve;
            a.FloodZone(ZoneId.CryoBay);
            Assert.Greater(a.O2(ZoneId.CryoBay), before);
            Assert.Less(a.O2Reserve, reserveBefore);
        }

        [Test]
        public void FloodZone_cannot_spend_more_than_reserve()
        {
            var a = Make(0.2f); // reserve 0.2 < floodAmount 0.5
            a.SetMaintained(ZoneId.CryoBay, false);
            for (int i = 0; i < 60; i++) a.Tick(0f, 0.1f);
            a.FloodZone(ZoneId.CryoBay);
            Assert.AreEqual(0f, a.O2Reserve, 1e-4); // drained to zero, not negative
        }

        [Test]
        public void Reserve_refills_while_output_flows()
        {
            var a = Make(0f); // empty reserve
            a.Tick(50f, 0.1f); // output flowing
            Assert.Greater(a.O2Reserve, 0f);
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests via MCP `run_tests`. Expected: FAIL — `AtmosphereModel` does not exist (compile error).

- [ ] **Step 3: Implement `AtmosphereModel.cs`**

```csharp
using System.Collections.Generic;

namespace Ship.Systems
{
    /// Per-zone two-gas atmosphere. Life Support output is split across the zones the
    /// player chooses to MAINTAIN; each maintained zone gets a share that generates O2
    /// and scrubs CO2. Unmaintained zones lose O2 and build CO2. A zone is breathable
    /// only when O2 is high AND CO2 is low. An emergency reserve can flood a zone fast.
    /// No Unity dependency.
    public sealed class AtmosphereModel
    {
        readonly ZoneId[] _zones;
        readonly Dictionary<ZoneId, float> _o2 = new Dictionary<ZoneId, float>();
        readonly Dictionary<ZoneId, float> _co2 = new Dictionary<ZoneId, float>();
        readonly Dictionary<ZoneId, bool> _maintain = new Dictionary<ZoneId, bool>();

        readonly float _o2GenPerOutput, _scrubPerOutput, _o2ConsumptionPerZone, _co2ProductionPerZone;
        readonly float _o2Threshold, _co2ToxicThreshold, _reserveRefillRate, _reserveFloodAmount;

        public float O2Reserve { get; private set; }
        public IReadOnlyList<ZoneId> Zones => _zones;

        public AtmosphereModel(IReadOnlyList<ZoneId> zones,
            float o2GenPerOutput, float scrubPerOutput, float o2ConsumptionPerZone, float co2ProductionPerZone,
            float o2Threshold, float co2ToxicThreshold, float reserveRefillRate, float reserveFloodAmount,
            float startingReserve = 1f)
        {
            _zones = new ZoneId[zones.Count];
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                _zones[i] = z;
                _o2[z] = 1f; _co2[z] = 0f; _maintain[z] = true;
            }
            _o2GenPerOutput = o2GenPerOutput;
            _scrubPerOutput = scrubPerOutput;
            _o2ConsumptionPerZone = o2ConsumptionPerZone;
            _co2ProductionPerZone = co2ProductionPerZone;
            _o2Threshold = o2Threshold;
            _co2ToxicThreshold = co2ToxicThreshold;
            _reserveRefillRate = reserveRefillRate;
            _reserveFloodAmount = reserveFloodAmount;
            O2Reserve = Clamp01(startingReserve);
        }

        public float O2(ZoneId z) => _o2.TryGetValue(z, out var v) ? v : 0f;
        public float CO2(ZoneId z) => _co2.TryGetValue(z, out var v) ? v : 1f;
        public bool Breathable(ZoneId z) => O2(z) >= _o2Threshold && CO2(z) <= _co2ToxicThreshold;
        public bool IsMaintained(ZoneId z) => _maintain.TryGetValue(z, out var v) && v;
        public void SetMaintained(ZoneId z, bool on) { if (_maintain.ContainsKey(z)) _maintain[z] = on; }

        public void Tick(float lifeSupportOutput, float dt)
        {
            int maintainedCount = 0;
            for (int i = 0; i < _zones.Length; i++) if (_maintain[_zones[i]]) maintainedCount++;
            float share = maintainedCount > 0 ? lifeSupportOutput / maintainedCount : 0f;

            for (int i = 0; i < _zones.Length; i++)
            {
                var z = _zones[i];
                bool m = _maintain[z];
                float o2In = m ? share * _o2GenPerOutput : 0f;
                float scrubIn = m ? share * _scrubPerOutput : 0f;
                _o2[z] = Clamp01(_o2[z] + (o2In - _o2ConsumptionPerZone) * dt);
                _co2[z] = Clamp01(_co2[z] + (_co2ProductionPerZone - scrubIn) * dt);
            }

            if (lifeSupportOutput > 0f)
                O2Reserve = Clamp01(O2Reserve + _reserveRefillRate * dt);
        }

        public void FloodZone(ZoneId z)
        {
            if (!_o2.ContainsKey(z)) return;
            float amt = O2Reserve < _reserveFloodAmount ? O2Reserve : _reserveFloodAmount;
            _o2[z] = Clamp01(_o2[z] + amt);
            O2Reserve -= amt;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests. Expected: all `AtmosphereModelTests` PASS; total 57 + 8 = 65.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/AtmosphereModel.cs Assets/_Project/Systems/Tests/AtmosphereModelTests.cs
git commit -m "feat(sim): AtmosphereModel — per-zone O2/CO2, maintain-distribution, reserve (8 tests)"
```

---

## Task 2: `ShipSimulation` atmosphere integration (opt-in)

Feed life-support output to the atmosphere; cryo depends on its zone's breathability. Off by default → existing tests untouched.

**Files:**
- Modify: `Assets/_Project/Systems/ShipSimulation.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationAtmosphereTests.cs` (new)

**Interfaces:**
- Consumes: `AtmosphereModel`, `CryoBay.Tick(oxygen, dt, zoneHazard, overheating)`.
- Produces: `ShipSimulation` ctor gains a trailing optional param `AtmosphereModel atmosphere = null` (after `reactorModel`). New members: `bool HasAtmosphere`, `float ZoneO2(ZoneId)`, `float ZoneCO2(ZoneId)`, `bool ZoneBreathable(ZoneId)`, `bool ZoneMaintained(ZoneId)`, `void SetZoneMaintained(ZoneId, bool)`, `float O2Reserve`, `void FloodZone(ZoneId)`.

- [ ] **Step 1: Write the failing tests** — `Assets/_Project/Systems/Tests/ShipSimulationAtmosphereTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ShipSimulationAtmosphereTests
    {
        static readonly ZoneId[] Zones = { ZoneId.CryoBay, ZoneId.Corridor };
        static ShipSystem Reactor() => new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static ShipSystem Life() => new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(100f, 0f, 0f, 0.5f), 1f);
        static CryoBay Bay() => new CryoBay(50, 0.3f, 2f);

        // scrub 0 + co2 production -> CO2 climbs; gen large -> O2 stays high. Cryo dies from CO2.
        static AtmosphereModel ToxicCo2() =>
            new AtmosphereModel(Zones, 1f, 0f, 0f, 0.2f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);

        [Test]
        public void Cryo_dies_from_high_co2_at_healthy_o2()
        {
            var atmo = ToxicCo2();
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f,
                cooling: null, thermal: null, reactorModel: null, atmosphere: atmo);
            for (int i = 0; i < 300; i++) sim.Tick(0.1f);
            Assert.Greater(sim.ZoneO2(ZoneId.CryoBay), 0.5f);      // O2 fine
            Assert.IsFalse(sim.ZoneBreathable(ZoneId.CryoBay));    // CO2 toxic
            Assert.Less(sim.CryoBay.SoulsRemaining, 50);           // souls lost via the breathability path
        }

        [Test]
        public void HasAtmosphere_and_legacy_oxygen_mirrors_cryo_zone()
        {
            var atmo = new AtmosphereModel(Zones, 0.02f, 0.02f, 0.05f, 0.05f, 0.5f, 0.5f, 0.1f, 0.5f, 1f);
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0f,
                cooling: null, thermal: null, reactorModel: null, atmosphere: atmo);
            sim.Tick(0.1f);
            Assert.IsTrue(sim.HasAtmosphere);
            Assert.AreEqual(sim.ZoneO2(ZoneId.CryoBay), sim.Oxygen, 1e-5); // Oxygen mirrors cryo zone O2
        }

        [Test]
        public void Without_atmosphere_oxygen_path_is_unchanged()
        {
            // life support produces O2 at the rate UngatedOutput * satisfaction - consumption (old path)
            var sim = new ShipSimulation(Reactor(), Life(), Bay(), null, 0.1f);
            sim.Tick(0.1f);
            Assert.IsFalse(sim.HasAtmosphere);
            Assert.AreEqual(1f, sim.Oxygen, 1e-4); // started 1, production >> consumption -> clamped at 1
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run EditMode tests. Expected: FAIL — `ShipSimulation` has no `atmosphere` param / members (compile error).

- [ ] **Step 3: Modify `ShipSimulation.cs`**

Add the field next to `_reactorModel`:
```csharp
        readonly AtmosphereModel _atmosphere;
```

Add the trailing ctor param (after `ReactorModel reactorModel = null`) and store it. Change the signature line:
```csharp
            ShipSystem cooling = null, ThermalModel thermal = null, ReactorModel reactorModel = null,
            AtmosphereModel atmosphere = null)
```
and in the body, after `_reactorModel = reactorModel;`:
```csharp
            _atmosphere = atmosphere;
```

Add readouts (near the other readouts):
```csharp
        public bool HasAtmosphere => _atmosphere != null;
        public float ZoneO2(ZoneId z) => _atmosphere != null ? _atmosphere.O2(z) : Oxygen;
        public float ZoneCO2(ZoneId z) => _atmosphere != null ? _atmosphere.CO2(z) : 0f;
        public bool ZoneBreathable(ZoneId z) => _atmosphere == null || _atmosphere.Breathable(z);
        public bool ZoneMaintained(ZoneId z) => _atmosphere != null && _atmosphere.IsMaintained(z);
        public void SetZoneMaintained(ZoneId z, bool on) { if (_atmosphere != null) _atmosphere.SetMaintained(z, on); }
        public float O2Reserve => _atmosphere != null ? _atmosphere.O2Reserve : 0f;
        public void FloodZone(ZoneId z) { if (_atmosphere != null) _atmosphere.FloodZone(z); }
```

In `Tick`, replace the oxygen-production-through-`CryoBay.Tick` block. Find:
```csharp
            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;
            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            bool overheating = _thermal != null && _thermal.CryoOverheating;
            CryoBay.Tick(Oxygen, dt, cryoHazard, overheating);
```
and replace with:
```csharp
            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            bool overheating = _thermal != null && _thermal.CryoOverheating;

            if (_atmosphere != null)
            {
                float lifeSupportOutput = LifeSupport.UngatedOutput * powerSatisfaction;
                _atmosphere.Tick(lifeSupportOutput, dt);
                Oxygen = _atmosphere.O2(ZoneId.CryoBay); // legacy mirror
                float cryoSignal = _atmosphere.Breathable(ZoneId.CryoBay) ? 1f : 0f;
                CryoBay.Tick(cryoSignal, dt, cryoHazard, overheating);
            }
            else
            {
                float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;
                Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);
                CryoBay.Tick(Oxygen, dt, cryoHazard, overheating);
            }
```

(With `_atmosphere == null`: the `else` branch is exactly the previous code — identical behavior. The `cryoHazard`/`overheating` locals just moved a few lines up.)

- [ ] **Step 4: Run the tests to verify they pass**

Run EditMode tests. Expected: `ShipSimulationAtmosphereTests` PASS; all existing ShipSimulation tests (incl. fault/thermal/reactor) still PASS (no-atmosphere path unchanged); total 65 + 3 = 68.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Systems/ShipSimulation.cs Assets/_Project/Systems/Tests/ShipSimulationAtmosphereTests.cs
git commit -m "feat(sim): ShipSimulation atmosphere integration — cryo breathability (opt-in, 3 tests)"
```

---

## Task 3: Game layer — `AtmosphereDefinition` SO + host wiring + bench

Thin seams; verified by compile + suite staying green.

**Files:**
- Create: `Assets/_Project/Game/AtmosphereDefinition.cs`
- Modify: `Assets/_Project/Game/ShipSimulationHost.cs`
- Modify: `Assets/_Project/Game/SystemsTestBench.cs`

**Interfaces:**
- Produces: `Ship.AtmosphereDefinition` SO. `ShipSimulationHost` new serialized `enableAtmosphere`, `atmosphereDef`; new pass-throughs `HasAtmosphere`, `ZoneO2(ZoneId)`, `ZoneCO2(ZoneId)`, `ZoneBreathable(ZoneId)`, `ZoneMaintained(ZoneId)`, `SetZoneMaintained(ZoneId,bool)`, `O2Reserve`, `FloodZone(ZoneId)`.

- [ ] **Step 1: Create `AtmosphereDefinition.cs`**

```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Atmosphere Definition", fileName = "AtmosphereDefinition")]
    public sealed class AtmosphereDefinition : ScriptableObject
    {
        public ZoneId[] managedZones = { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };
        [Min(0f)] public float o2GenPerOutput = 0.02f;
        [Min(0f)] public float scrubPerOutput = 0.02f;
        [Min(0f)] public float o2ConsumptionPerZone = 0.02f;
        [Min(0f)] public float co2ProductionPerZone = 0.02f;
        [Range(0f, 1f)] public float o2Threshold = 0.4f;
        [Range(0f, 1f)] public float co2ToxicThreshold = 0.6f;
        [Min(0f)] public float reserveRefillRate = 0.02f;
        [Range(0f, 1f)] public float reserveFloodAmount = 0.5f;
        [Range(0f, 1f)] public float startingReserve = 1f;
    }
}
```

- [ ] **Step 2: Wire the atmosphere into `ShipSimulationHost.cs`**

Add serialized fields after the `Reactor model` block:
```csharp
        [Header("Atmosphere / Life Support (optional)")]
        [SerializeField] bool enableAtmosphere;
        [SerializeField] AtmosphereDefinition atmosphereDef;
```

In `Awake()`, build the atmosphere alongside the other optional models (after the `reactorModel` local, before the fault block):
```csharp
            AtmosphereModel atmosphere = null;
            if (enableAtmosphere && atmosphereDef != null)
                atmosphere = new AtmosphereModel(atmosphereDef.managedZones,
                    atmosphereDef.o2GenPerOutput, atmosphereDef.scrubPerOutput,
                    atmosphereDef.o2ConsumptionPerZone, atmosphereDef.co2ProductionPerZone,
                    atmosphereDef.o2Threshold, atmosphereDef.co2ToxicThreshold,
                    atmosphereDef.reserveRefillRate, atmosphereDef.reserveFloodAmount,
                    atmosphereDef.startingReserve);
```

Pass it into the `ShipSimulation` construction — add the trailing arg to the existing call:
```csharp
            Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                faultDriver: faultDriver, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                startingOxygen: 1f, map: map, fault: fault, systemFaultDecayPerSecond: systemFaultDecay,
                cooling: coolingSystem, thermal: thermal, reactorModel: reactorModel, atmosphere: atmosphere);
```

Add pass-throughs (next to the reactor/thermal pass-throughs):
```csharp
        public bool HasAtmosphere => Simulation != null && Simulation.HasAtmosphere;
        public float ZoneO2(ZoneId z) => Simulation != null ? Simulation.ZoneO2(z) : 0f;
        public float ZoneCO2(ZoneId z) => Simulation != null ? Simulation.ZoneCO2(z) : 0f;
        public bool ZoneBreathable(ZoneId z) => Simulation == null || Simulation.ZoneBreathable(z);
        public bool ZoneMaintained(ZoneId z) => Simulation != null && Simulation.ZoneMaintained(z);
        public void SetZoneMaintained(ZoneId z, bool on) { if (Simulation != null) Simulation.SetZoneMaintained(z, on); }
        public float O2Reserve => Simulation != null ? Simulation.O2Reserve : 0f;
        public void FloodZone(ZoneId z) { if (Simulation != null) Simulation.FloodZone(z); }
```

- [ ] **Step 3: Add the atmosphere section to `SystemsTestBench.cs`**

In `OnGUI`, replace the `— CRYO —` section's single souls line area by inserting an atmosphere block right after the CRYO section. Find:
```csharp
            GUILayout.Label("— CRYO —");
            GUILayout.Label($"Souls {sim.CryoBay.SoulsRemaining}/{sim.CryoBay.SoulsTotal}   {(sim.CryoBay.AtRisk ? "AT RISK" : "stable")}");
            GUILayout.Space(8);
```
and insert AFTER it:
```csharp
            GUILayout.Label("— LIFE SUPPORT / ATMOSPHERE —");
            if (host.HasAtmosphere)
            {
                GUILayout.Label($"O2 reserve: {host.O2Reserve:P0}");
                foreach (var z in Zones)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{z}: O2 {host.ZoneO2(z):P0}  CO2 {host.ZoneCO2(z):P0}  {(host.ZoneBreathable(z) ? "OK" : "FOUL")}", GUILayout.Width(280));
                    bool m = host.ZoneMaintained(z);
                    if (GUILayout.Button(m ? "maintained" : "OFF", GUILayout.Width(90))) host.SetZoneMaintained(z, !m);
                    if (GUILayout.Button("flood", GUILayout.Width(60))) host.FloodZone(z);
                    GUILayout.EndHorizontal();
                }
            }
            else GUILayout.Label("(atmosphere not enabled on host)");
            GUILayout.Space(8);
```

(`Zones` is the existing `static readonly ZoneId[]` field already in the bench.)

- [ ] **Step 4: Compile-verify via MCP**

Refresh Unity, wait for `editor_state.isCompiling == false`, `read_console` (Error) clean. Run EditMode tests.
Expected: compile clean; 68/68 green (`enableAtmosphere` defaults false → existing scenes unchanged).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Game/AtmosphereDefinition.cs Assets/_Project/Game/ShipSimulationHost.cs Assets/_Project/Game/SystemsTestBench.cs
git commit -m "feat(game): AtmosphereDefinition + host atmosphere wiring + bench per-zone O2/CO2/maintain/flood"
```

---

## Task 4: Asset + scene wiring + smoke-test

**Files:**
- Create: `Assets/_Project/Data/Atmosphere.asset` (+meta)
- Modify (via MCP): `Assets/_Project/Scenes/SystemsTest.unity`, `Assets/_Project/Scenes/TestLevel.unity`

- [ ] **Step 1: Create the asset via MCP `execute_code`**

```csharp
var ad = UnityEngine.ScriptableObject.CreateInstance<Ship.AtmosphereDefinition>();
ad.managedZones = new Ship.Systems.ZoneId[] { Ship.Systems.ZoneId.Reactor, Ship.Systems.ZoneId.LifeSupport, Ship.Systems.ZoneId.CryoBay, Ship.Systems.ZoneId.Corridor };
ad.o2GenPerOutput = 0.02f; ad.scrubPerOutput = 0.02f; ad.o2ConsumptionPerZone = 0.02f; ad.co2ProductionPerZone = 0.02f;
ad.o2Threshold = 0.4f; ad.co2ToxicThreshold = 0.6f; ad.reserveRefillRate = 0.02f; ad.reserveFloodAmount = 0.5f; ad.startingReserve = 1f;
UnityEditor.AssetDatabase.CreateAsset(ad, "Assets/_Project/Data/Atmosphere.asset");
UnityEditor.AssetDatabase.SaveAssets();
return "created Atmosphere.asset";
```

- [ ] **Step 2: Enable atmosphere on both scene hosts via MCP `execute_code`**

Ensure the editor is NOT in Play mode first (`manage_editor` stop). For each of `SystemsTest.unity` and `TestLevel.unity`: open it, find the `ShipSimulationHost`, set `enableAtmosphere=true`, assign `atmosphereDef`=Atmosphere.asset, `MarkSceneDirty`, `SaveScene`. Example for one scene:
```csharp
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/SystemsTest.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
var host = UnityEngine.Object.FindObjectOfType<Ship.ShipSimulationHost>();
var so = new UnityEditor.SerializedObject(host);
so.FindProperty("enableAtmosphere").boolValue = true;
so.FindProperty("atmosphereDef").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<Ship.AtmosphereDefinition>("Assets/_Project/Data/Atmosphere.asset");
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
return "SystemsTest atmosphere=" + so.FindProperty("enableAtmosphere").boolValue + " saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
```

- [ ] **Step 3: Deterministic smoke-test via MCP `execute_code`**

Construct the sim with reactor(100/0/0/0.5), life(100/0/0/0.5), an `AtmosphereModel` over all 4 zones from the Atmosphere.asset values, cryo(50,0.3,2). Assert/print: (a) with all zones maintained and ample life-support output, every zone stays breathable over ~30s; (b) set the CryoBay zone **unmaintained** → its O₂ falls and CO₂ rises until `ZoneBreathable(CryoBay)` is false and `CryoBay.SoulsRemaining` drops; (c) re-maintain CryoBay and `FloodZone(CryoBay)` → its O₂ jumps and `O2Reserve` drops. Print the trajectory. Expected: all three; no exceptions.

- [ ] **Step 4: Live bench check (optional, user-facing)**

Enter Play on `SystemsTest.unity`; the bench shows per-zone O₂/CO₂, breathable flags, maintain toggles, the O₂ reserve, and flood buttons. Toggle a zone off → watch it go FOUL; flood it → watch it recover. Stop Play.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Data/Atmosphere.asset Assets/_Project/Data/Atmosphere.asset.meta Assets/_Project/Scenes/SystemsTest.unity Assets/_Project/Scenes/TestLevel.unity
git commit -m "feat(scene): enable atmosphere in SystemsTest + TestLevel; tuning asset; smoke-tested"
```

- [ ] **Step 6: Update the progress ledger**

Append a Life Support section to `.git/sdd/progress.md` (tasks complete, final EditMode count 68, atmosphere wired in both scenes, `AWAITING: user feel-pass`). Commit it.

---

## Self-Review

**Spec coverage (Life Support sub-project, §3):**
- §3.1/§3.2 per-zone two-gas, maintain-distribution, breathable, reserve, flood (`AtmosphereModel`) → Task 1. ✓
- §3.3 opt-in integration: feed output, cryo depends on its zone's breathability (1/0 signal, no CryoBay change), legacy `Oxygen` mirrors cryo zone, null = unchanged → Task 2. ✓
- §3.4 `AtmosphereDefinition`, host wiring, bench per-zone O₂/CO₂ + maintain + reserve + flood → Task 3. ✓
- §3.5 tests: O₂ gen/consume, CO₂ produce/scrub, breathable-needs-both, unmaintained degrades, equal split, flood raises + drains, reserve refills; ShipSimulation cryo-dies-from-CO₂ + no-atmosphere baseline → Tasks 1–2. ✓
- §4 opt-in/off-by-default, existing tests green → enforced in each task's counts + the no-atmosphere baseline (Task 2 Step 1). ✓
- §5 hull/hydroponics/per-zone-future are out of scope and not built. ✓

**Placeholder scan:** No TBD/TODO; every code step has full code; every run step states expected output and the running count (57→65→68). ✓

**Type consistency:** `AtmosphereModel` ctor/members identical across Tasks 1–3. `ShipSimulation` trailing param `atmosphere = null` and readouts (`HasAtmosphere`, `ZoneO2`, `ZoneCO2`, `ZoneBreathable`, `ZoneMaintained`, `SetZoneMaintained`, `O2Reserve`, `FloodZone`) consistent across Tasks 2–3. Host serialized names (`enableAtmosphere`, `atmosphereDef`) consistent between Task 3 and Task 4. `AtmosphereDefinition` fields consistent between Task 3 and Task 4's asset. The cryo-breathability 1/0 signal into the unchanged `CryoBay.Tick(oxygen,…)` is consistent with `CryoBay`'s existing `oxygen >= threshold` gate (1 ≥ 0.3 → fine; 0 < 0.3 → starve). ✓
