# Slice 2 — The Spreading Fault Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a fault that spreads across the ship's zones, degrades the systems it occupies (feeding the slice-1 cascade) and jeopardizes the cryo room directly, and is dangerous to stand in — contained by hold-to-purge in exposure-gated bursts.

**Architecture:** New engine-free types in `Ship.Systems` (`ZoneId`, `ShipMap`, `SpreadingFault`, `PlayerExposure`) plus small additions to slice-1 types (`ShipSystem.ApplyDamage`, `CryoBay` zone-hazard input, `ShipSimulation` optional map+fault wiring). Unity seams add `ZoneVolume` triggers, spreading-fault mode on `ShipSimulationHost`, purge in `PlayerInteractor`, and exposure/zone readouts in `DebugHud`. New `Slice2.unity` scene; `Slice1.unity` stays untouched.

**Tech Stack:** Unity 6000.4.2f1, URP 17.4, C# (~9), Unity Test Framework (NUnit EditMode), Obvious Soap, Unity Input System, Starter Assets (First Person).

## Global Constraints

- Unity **6000.4.2f1** / URP 17.4.
- **`Ship.Systems` asmdef stays engine-free** (`noEngineReferences: true`) — no `UnityEngine`. BCL collections (`Dictionary`, `HashSet`, `List`) are fine.
- **Each system in its own asmdef**; dependency direction `Ship.Game → Ship.Systems` only.
- **Make illegal states unreachable**: `Condition`/`Exposure` clamp to [0,1]; souls clamp at 0; a cleared zone leaves no stale dwell/purge state.
- **Backward compatibility:** changes to slice-1 files (`ShipSystem`, `CryoBay`, `ShipSimulation`, `ShipSimulationHost`, `DebugHud`) must keep the existing 12 tests green and `Slice1.unity` working. Achieve this with optional params / nullable fields, not signature breaks.
- **TDD**: failing test first. EditMode NUnit, run via **Test Runner ▸ EditMode ▸ Run All** or MCP `run_tests(mode="EditMode", assembly_names=["Ship.Systems.Tests"])`. Float-time tests must **overshoot** thresholds (avoid `30*0.1 < 3.0` flakiness).
- Forward slashes under `Assets/`. Commit `.meta` files. Don't commit generated `.csproj`/`.slnx`.

## File Structure

```
Assets/_Project/
  Systems/
    ZoneId.cs                NEW  enum { Reactor, LifeSupport, CryoBay, Corridor }
    ShipMap.cs               NEW  zone adjacency + system-at-zone
    SpreadingFault.cs        NEW  seed/spread/purge/re-infect
    PlayerExposure.cs        NEW  0..1 exposure meter
    ShipSystem.cs            MOD  + ApplyDamage(amount)
    CryoBay.cs               MOD  + zoneHazard input
    ShipSimulation.cs        MOD  + optional ShipMap/SpreadingFault wiring
    Tests/
      ShipMapTests.cs            NEW
      SpreadingFaultTests.cs     NEW
      PlayerExposureTests.cs     NEW
      CryoBayHazardTests.cs      NEW
      ShipSimulationFaultTests.cs NEW
  Game/
    SpreadingFaultDefinition.cs  NEW  SO
    PlayerExposureDefinition.cs  NEW  SO
    ZoneVolume.cs                NEW  trigger → host.CurrentZone
    ShipSimulationHost.cs        MOD  spreading-fault mode + exposure + purge
    PlayerInteractor.cs          MOD  + purge current zone
    DebugHud.cs                  MOD  + faulted zones + exposure
  Data/
    SpreadingFault.asset         NEW  SpreadingFaultDefinition
    PlayerExposure.asset         NEW  PlayerExposureDefinition
  Scenes/
    Slice2.unity                 NEW  (Slice1 + zone volumes + fault config)
```

---

### Task 1: `ZoneId` + `ShipMap`

**Files:**
- Create: `Assets/_Project/Systems/ZoneId.cs`, `Assets/_Project/Systems/ShipMap.cs`
- Test: `Assets/_Project/Systems/Tests/ShipMapTests.cs`

**Interfaces:**
- Produces: `enum ZoneId { Reactor, LifeSupport, CryoBay, Corridor }`; `class ShipMap` with `IReadOnlyList<ZoneId> Neighbors(ZoneId)`, `bool AreAdjacent(ZoneId,ZoneId)`, `ShipSystemId? SystemAt(ZoneId)`, `IEnumerable<ZoneId> AllZones`, `static ShipMap Default()`.

- [ ] **Step 1: Write the failing test** — `ShipMapTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipMapTests
    {
        [Test]
        public void Adjacency_IsSymmetric_AndCorridorIsHub()
        {
            var m = ShipMap.Default();
            Assert.IsTrue(m.AreAdjacent(ZoneId.Reactor, ZoneId.Corridor));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.Reactor));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.LifeSupport));
            Assert.IsTrue(m.AreAdjacent(ZoneId.Corridor, ZoneId.CryoBay));
            Assert.IsFalse(m.AreAdjacent(ZoneId.Reactor, ZoneId.LifeSupport));
        }

        [Test]
        public void SystemAt_MapsRoomsToSystems()
        {
            var m = ShipMap.Default();
            Assert.AreEqual(ShipSystemId.Reactor, m.SystemAt(ZoneId.Reactor));
            Assert.AreEqual(ShipSystemId.LifeSupport, m.SystemAt(ZoneId.LifeSupport));
            Assert.IsNull(m.SystemAt(ZoneId.CryoBay));
            Assert.IsNull(m.SystemAt(ZoneId.Corridor));
        }
    }
}
```

- [ ] **Step 2: Verify red** — run EditMode tests → FAIL (types missing).

- [ ] **Step 3: Write implementation**

`ZoneId.cs`:
```csharp
namespace Ship.Systems
{
    public enum ZoneId { Reactor, LifeSupport, CryoBay, Corridor }
}
```

`ShipMap.cs`:
```csharp
using System.Collections.Generic;

namespace Ship.Systems
{
    /// Static topology: which zones border which, and which system each houses.
    public sealed class ShipMap
    {
        readonly Dictionary<ZoneId, List<ZoneId>> _neighbors;
        readonly Dictionary<ZoneId, ShipSystemId?> _systemAt;

        public ShipMap(Dictionary<ZoneId, List<ZoneId>> neighbors, Dictionary<ZoneId, ShipSystemId?> systemAt)
        {
            _neighbors = neighbors;
            _systemAt = systemAt;
        }

        public IReadOnlyList<ZoneId> Neighbors(ZoneId z) =>
            _neighbors.TryGetValue(z, out var list) ? list : (IReadOnlyList<ZoneId>)System.Array.Empty<ZoneId>();

        public bool AreAdjacent(ZoneId a, ZoneId b) =>
            _neighbors.TryGetValue(a, out var list) && list.Contains(b);

        public ShipSystemId? SystemAt(ZoneId z) =>
            _systemAt.TryGetValue(z, out var s) ? s : null;

        public IEnumerable<ZoneId> AllZones => _neighbors.Keys;

        public static ShipMap Default()
        {
            var n = new Dictionary<ZoneId, List<ZoneId>>
            {
                { ZoneId.Reactor,     new List<ZoneId> { ZoneId.Corridor } },
                { ZoneId.Corridor,    new List<ZoneId> { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay } },
                { ZoneId.LifeSupport, new List<ZoneId> { ZoneId.Corridor } },
                { ZoneId.CryoBay,     new List<ZoneId> { ZoneId.Corridor } },
            };
            var s = new Dictionary<ZoneId, ShipSystemId?>
            {
                { ZoneId.Reactor,     ShipSystemId.Reactor },
                { ZoneId.Corridor,    null },
                { ZoneId.LifeSupport, ShipSystemId.LifeSupport },
                { ZoneId.CryoBay,     null },
            };
            return new ShipMap(n, s);
        }
    }
}
```

- [ ] **Step 4: Verify green** — run EditMode tests → all PASS.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): ZoneId + ShipMap (zone adjacency, system-at-zone) + tests"
```

---

### Task 2: `SpreadingFault`

**Files:**
- Create: `Assets/_Project/Systems/SpreadingFault.cs`
- Test: `Assets/_Project/Systems/Tests/SpreadingFaultTests.cs`

**Interfaces:**
- Consumes: `ZoneId`, `ShipMap` (Task 1).
- Produces: `class SpreadingFault(float spreadInterval, float purgeDuration)` with `void Seed(ZoneId)`, `void Tick(ShipMap, float dt)`, `void PurgeTick(ZoneId, float dt)`, `bool IsFaulted(ZoneId)`, `int FaultedCount`, `bool IsExtinguished`.

- [ ] **Step 1: Write the failing test** — `SpreadingFaultTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class SpreadingFaultTests
    {
        static readonly ShipMap Map = ShipMap.Default();

        [Test]
        public void Seed_OnlyThatZoneFaulted_BeforeInterval()
        {
            var f = new SpreadingFault(spreadInterval: 2f, purgeDuration: 3f);
            f.Seed(ZoneId.Reactor);
            for (int i = 0; i < 15; i++) f.Tick(Map, 0.1f); // 1.5s < 2s
            Assert.AreEqual(1, f.FaultedCount);
            Assert.IsTrue(f.IsFaulted(ZoneId.Reactor));
        }

        [Test]
        public void Spreads_ToAdjacent_NotToNonAdjacent()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.Reactor);
            for (int i = 0; i < 25; i++) f.Tick(Map, 0.1f); // 2.5s
            Assert.IsTrue(f.IsFaulted(ZoneId.Corridor));      // reactor's neighbor
            Assert.IsFalse(f.IsFaulted(ZoneId.LifeSupport));  // not adjacent to reactor
        }

        [Test]
        public void Purge_ClearsZone()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.LifeSupport);
            for (int i = 0; i < 40; i++) f.PurgeTick(ZoneId.LifeSupport, 0.1f); // 4s > 3s
            Assert.IsFalse(f.IsFaulted(ZoneId.LifeSupport));
            Assert.IsTrue(f.IsExtinguished);
        }

        [Test]
        public void ClearedZone_CanBeReinfected_FromFaultedNeighbor()
        {
            var f = new SpreadingFault(2f, 3f);
            f.Seed(ZoneId.Reactor);
            f.Seed(ZoneId.Corridor);
            for (int i = 0; i < 40; i++) f.PurgeTick(ZoneId.Corridor, 0.1f); // clear corridor
            Assert.IsFalse(f.IsFaulted(ZoneId.Corridor));
            for (int i = 0; i < 25; i++) f.Tick(Map, 0.1f);                  // reactor re-infects corridor
            Assert.IsTrue(f.IsFaulted(ZoneId.Corridor));
        }
    }
}
```

- [ ] **Step 2: Verify red** — run → FAIL (type missing).

- [ ] **Step 3: Write implementation** — `SpreadingFault.cs`

```csharp
using System.Collections.Generic;

namespace Ship.Systems
{
    /// A fault occupying a set of zones. A faulted zone accrues dwell and infects
    /// a not-yet-faulted neighbor after spreadInterval. PurgeTick accrues purge
    /// progress (persists across bursts) and clears the zone at purgeDuration.
    /// A cleared zone leaves no stale state and can be re-infected by a neighbor.
    public sealed class SpreadingFault
    {
        readonly float _spreadInterval;
        readonly float _purgeDuration;
        readonly HashSet<ZoneId> _faulted = new HashSet<ZoneId>();
        readonly Dictionary<ZoneId, float> _dwell = new Dictionary<ZoneId, float>();
        readonly Dictionary<ZoneId, float> _purge = new Dictionary<ZoneId, float>();

        public SpreadingFault(float spreadInterval, float purgeDuration)
        {
            _spreadInterval = spreadInterval;
            _purgeDuration = purgeDuration;
        }

        public bool IsFaulted(ZoneId z) => _faulted.Contains(z);
        public int FaultedCount => _faulted.Count;
        public bool IsExtinguished => _faulted.Count == 0;

        public void Seed(ZoneId z)
        {
            if (_faulted.Add(z)) { _dwell[z] = 0f; _purge[z] = 0f; }
        }

        public void Tick(ShipMap map, float dt)
        {
            var toInfect = new List<ZoneId>();
            foreach (var z in new List<ZoneId>(_faulted))
            {
                _dwell[z] += dt;
                if (_dwell[z] >= _spreadInterval)
                {
                    _dwell[z] = 0f;
                    foreach (var nb in map.Neighbors(z))
                        if (!_faulted.Contains(nb)) { toInfect.Add(nb); break; }
                }
            }
            foreach (var z in toInfect) Seed(z);
        }

        public void PurgeTick(ZoneId z, float dt)
        {
            if (!_faulted.Contains(z)) return;
            _purge[z] = (_purge.TryGetValue(z, out var p) ? p : 0f) + dt;
            if (_purge[z] >= _purgeDuration) Clear(z);
        }

        void Clear(ZoneId z)
        {
            _faulted.Remove(z);
            _dwell.Remove(z);
            _purge.Remove(z);
        }
    }
}
```

- [ ] **Step 4: Verify green** — run → all PASS.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): SpreadingFault seed/spread/purge/re-infect + tests"
```

---

### Task 3: `PlayerExposure`

**Files:**
- Create: `Assets/_Project/Systems/PlayerExposure.cs`
- Test: `Assets/_Project/Systems/Tests/PlayerExposureTests.cs`

**Interfaces:**
- Produces: `class PlayerExposure(float riseRate, float ventRate)` with `float Value`, `bool IsOverwhelmed`, `void Tick(bool inFaultedZone, float dt)`.

- [ ] **Step 1: Write the failing test** — `PlayerExposureTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class PlayerExposureTests
    {
        [Test]
        public void RisesInFault_CapsAtOne_Overwhelmed()
        {
            var e = new PlayerExposure(riseRate: 0.5f, ventRate: 0.5f);
            for (int i = 0; i < 30; i++) e.Tick(true, 0.1f); // 3s * 0.5 = 1.5 -> clamps 1
            Assert.AreEqual(1f, e.Value, 0.001f);
            Assert.IsTrue(e.IsOverwhelmed);
        }

        [Test]
        public void VentsWhenClean_DownToZero()
        {
            var e = new PlayerExposure(0.5f, 0.5f);
            for (int i = 0; i < 30; i++) e.Tick(true, 0.1f);   // max it
            for (int i = 0; i < 30; i++) e.Tick(false, 0.1f);  // vent
            Assert.AreEqual(0f, e.Value, 0.001f);
            Assert.IsFalse(e.IsOverwhelmed);
        }
    }
}
```

- [ ] **Step 2: Verify red** — run → FAIL.

- [ ] **Step 3: Write implementation** — `PlayerExposure.cs`

```csharp
namespace Ship.Systems
{
    /// Player's exposure to the fault, 0..1. Rises in a faulted zone, vents in a
    /// clean one. At 1 the player is overwhelmed and must fall back.
    public sealed class PlayerExposure
    {
        readonly float _riseRate;
        readonly float _ventRate;

        public float Value { get; private set; }
        public bool IsOverwhelmed => Value >= 1f;

        public PlayerExposure(float riseRate, float ventRate)
        {
            _riseRate = riseRate;
            _ventRate = ventRate;
        }

        public void Tick(bool inFaultedZone, float dt)
        {
            Value += (inFaultedZone ? _riseRate : -_ventRate) * dt;
            if (Value < 0f) Value = 0f;
            if (Value > 1f) Value = 1f;
        }
    }
}
```

- [ ] **Step 4: Verify green** — run → PASS.

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): PlayerExposure rise/vent/overwhelmed model + tests"
```

---

### Task 4: `ShipSystem.ApplyDamage` + `CryoBay` zone hazard

**Files:**
- Modify: `Assets/_Project/Systems/ShipSystem.cs` (add `ApplyDamage`)
- Modify: `Assets/_Project/Systems/CryoBay.cs` (add `zoneHazard` input)
- Test: `Assets/_Project/Systems/Tests/CryoBayHazardTests.cs`

**Interfaces:**
- Produces: `ShipSystem.ApplyDamage(float amount)`; `CryoBay.Tick(float oxygen, float dt, bool zoneHazard = false)` and ctor `CryoBay(int, float, float, float zoneHazardSecondsPerSoul = 1f)`.

- [ ] **Step 1: Write the failing test** — `CryoBayHazardTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class CryoBayHazardTests
    {
        [Test]
        public void ZoneHazard_LosesSouls_EvenWithOxygenNominal()
        {
            var bay = new CryoBay(50, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f);
            for (int i = 0; i < 50; i++) bay.Tick(1f, 0.1f, zoneHazard: true); // 5s, O2 fine
            Assert.AreEqual(5, bay.SoulsLost); // one per second of hazard
            Assert.IsTrue(bay.AtRisk);
        }

        [Test]
        public void ApplyDamage_LowersSystemCondition_ClampsAtZero()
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

- [ ] **Step 2: Verify red** — run → FAIL (`ApplyDamage` / hazard overload missing).

- [ ] **Step 3: Write implementation** — replace `ShipSystem.cs` entirely:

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

        /// Absolute condition loss (e.g. a fault gnawing at the system this tick).
        public void ApplyDamage(float amount) => Condition = Clamp01(Condition - amount);

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

Then replace `CryoBay.cs` entirely:

```csharp
namespace Ship.Systems
{
    /// A bank of sleepers. Souls are lost when oxygen stays below threshold past
    /// the tolerance window, OR (slice 2) when a fault occupies the cryo room,
    /// which kills at a direct rate regardless of oxygen.
    public sealed class CryoBay
    {
        public int SoulsTotal { get; }
        public int SoulsLost { get; private set; }
        public int SoulsRemaining => SoulsTotal - SoulsLost;
        public bool AtRisk { get; private set; }

        readonly float _oxygenThreshold;
        readonly float _secondsPerSoulLost;
        readonly float _zoneHazardSecondsPerSoul;
        float _starveTimer;
        float _hazardTimer;

        public CryoBay(int soulsTotal, float oxygenThreshold, float secondsPerSoulLost,
            float zoneHazardSecondsPerSoul = 1f)
        {
            SoulsTotal = soulsTotal;
            _oxygenThreshold = oxygenThreshold;
            _secondsPerSoulLost = secondsPerSoulLost;
            _zoneHazardSecondsPerSoul = zoneHazardSecondsPerSoul;
        }

        public void Tick(float oxygen, float dt, bool zoneHazard = false)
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

            if (SoulsLost >= SoulsTotal) { _starveTimer = 0f; _hazardTimer = 0f; }
            AtRisk = (oxygen < _oxygenThreshold) || zoneHazard;
        }
    }
}
```

- [ ] **Step 4: Verify green** — run → all PASS, **including the slice-1 `CryoBayTests` and `ShipSimulationTests`** (optional params keep them valid).

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): ShipSystem.ApplyDamage + CryoBay direct zone hazard + tests"
```

---

### Task 5: `ShipSimulation` fault wiring

**Files:**
- Modify: `Assets/_Project/Systems/ShipSimulation.cs`
- Test: `Assets/_Project/Systems/Tests/ShipSimulationFaultTests.cs`

**Interfaces:**
- Consumes: `ShipMap`, `SpreadingFault`, `ZoneId` (Tasks 1–2), `ShipSystem.ApplyDamage`, `CryoBay.Tick(...,zoneHazard)` (Task 4).
- Produces: new optional ctor params `ShipMap map = null, SpreadingFault fault = null, float systemFaultDecayPerSecond = 0f`; methods `void SeedFault(ZoneId)`, `void PurgeTick(ZoneId, float dt)`, `bool IsZoneFaulted(ZoneId)`, `int FaultedZoneCount`, `bool IsFaultExtinguished`.

- [ ] **Step 1: Write the failing test** — `ShipSimulationFaultTests.cs`

```csharp
using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public class ShipSimulationFaultTests
    {
        static ShipSimulation MakeFaultSim()
        {
            var reactor = new ShipSystem(ShipSystemId.Reactor, new ShipSystemConfig(100f, 0f, 0f, 0.5f));
            var life = new ShipSystem(ShipSystemId.LifeSupport, new ShipSystemConfig(0.2f, 60f, 0f, 0.5f));
            var bay = new CryoBay(50, 0.3f, 2f, zoneHazardSecondsPerSoul: 1f);
            var fault = new SpreadingFault(spreadInterval: 2f, purgeDuration: 3f);
            return new ShipSimulation(reactor, life, bay, faultDriver: null,
                oxygenConsumptionPerSecond: 0.1f, startingOxygen: 1f,
                map: ShipMap.Default(), fault: fault, systemFaultDecayPerSecond: 0.3f);
        }

        static void Advance(ShipSimulation sim, float seconds, float dt = 0.1f)
        {
            int steps = (int)(seconds / dt);
            for (int i = 0; i < steps; i++) sim.Tick(dt);
        }

        [Test]
        public void FaultedReactorZone_DropsPower_CascadesToOxygen()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.Reactor);
            Advance(sim, 20f);
            Assert.Less(sim.Reactor.Condition, 0.5f);
            Assert.Less(sim.Oxygen, 0.3f);
        }

        [Test]
        public void FaultedCryoZone_LosesSouls_WhileOxygenStillNominal()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.CryoBay);
            Advance(sim, 2.5f);                       // before spread reaches a system zone
            Assert.GreaterOrEqual(sim.Oxygen, 0.3f);  // O2 still fine
            Assert.Less(sim.CryoBay.SoulsRemaining, 50); // but souls dying from the room hazard
        }

        [Test]
        public void PurgingFaultedZone_HaltsItsDamage()
        {
            var sim = MakeFaultSim();
            sim.SeedFault(ZoneId.LifeSupport);
            Advance(sim, 1f);
            for (int i = 0; i < 40; i++) { sim.PurgeTick(ZoneId.LifeSupport, 0.1f); sim.Tick(0.1f); }
            Assert.IsFalse(sim.IsZoneFaulted(ZoneId.LifeSupport));
            float after = sim.LifeSupport.Condition;
            Advance(sim, 3f);
            Assert.AreEqual(after, sim.LifeSupport.Condition, 0.0001f); // no further fault decay
        }
    }
}
```

- [ ] **Step 2: Verify red** — run → FAIL (new ctor params / methods missing).

- [ ] **Step 3: Write implementation** — replace `ShipSimulation.cs` entirely:

```csharp
namespace Ship.Systems
{
    /// Owns the systems and the power -> oxygen -> souls wiring. With a ShipMap +
    /// SpreadingFault (slice 2), faulted zones gnaw their housed system and a
    /// faulted cryo room jeopardizes souls directly. Tick(dt) advances one step.
    public sealed class ShipSimulation
    {
        public ShipSystem Reactor { get; }
        public ShipSystem LifeSupport { get; }
        public CryoBay CryoBay { get; }

        public float Power { get; private set; }
        public float Oxygen { get; private set; }

        readonly IFaultDriver _faultDriver;
        readonly float _oxygenConsumptionPerSecond;
        readonly ShipMap _map;
        readonly SpreadingFault _fault;
        readonly float _systemFaultDecayPerSecond;
        float _elapsed;

        public ShipSimulation(
            ShipSystem reactor, ShipSystem lifeSupport, CryoBay cryoBay,
            IFaultDriver faultDriver, float oxygenConsumptionPerSecond, float startingOxygen = 1f,
            ShipMap map = null, SpreadingFault fault = null, float systemFaultDecayPerSecond = 0f)
        {
            Reactor = reactor;
            LifeSupport = lifeSupport;
            CryoBay = cryoBay;
            _faultDriver = faultDriver;
            _oxygenConsumptionPerSecond = oxygenConsumptionPerSecond;
            _map = map;
            _fault = fault;
            _systemFaultDecayPerSecond = systemFaultDecayPerSecond;
            Oxygen = Clamp01(startingOxygen);
        }

        public ShipSystem SystemFor(ShipSystemId id) =>
            id == ShipSystemId.Reactor ? Reactor : LifeSupport;

        // --- Spreading-fault API (no-ops when no fault configured) ---
        public void SeedFault(ZoneId zone) => _fault?.Seed(zone);
        public void PurgeTick(ZoneId zone, float dt) => _fault?.PurgeTick(zone, dt);
        public bool IsZoneFaulted(ZoneId zone) => _fault != null && _fault.IsFaulted(zone);
        public int FaultedZoneCount => _fault?.FaultedCount ?? 0;
        public bool IsFaultExtinguished => _fault == null || _fault.IsExtinguished;

        public void Tick(float dt)
        {
            _elapsed += dt;
            _faultDriver?.Apply(this, _elapsed, dt);

            if (_fault != null && _map != null)
            {
                _fault.Tick(_map, dt);
                foreach (var zone in _map.AllZones)
                {
                    if (!_fault.IsFaulted(zone)) continue;
                    var sysId = _map.SystemAt(zone);
                    if (sysId.HasValue) SystemFor(sysId.Value).ApplyDamage(_systemFaultDecayPerSecond * dt);
                }
            }

            Reactor.Decay(dt);
            LifeSupport.Decay(dt);

            Power = Reactor.UngatedOutput;

            float powerSatisfaction = LifeSupport.Config.PowerDemand <= 0f
                ? 1f
                : Clamp01(Power / LifeSupport.Config.PowerDemand);
            float oxygenProduction = LifeSupport.UngatedOutput * powerSatisfaction;

            Oxygen = Clamp01(Oxygen + (oxygenProduction - _oxygenConsumptionPerSecond) * dt);

            bool cryoHazard = _fault != null && _fault.IsFaulted(ZoneId.CryoBay);
            CryoBay.Tick(Oxygen, dt, cryoHazard);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
```

- [ ] **Step 4: Verify green** — run → all PASS (new fault tests + the original 12).

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Systems
git commit -m "feat(systems): ShipSimulation spreading-fault wiring (zone decay, cryo hazard, purge) + tests"
```

---

### Task 6: Definition SOs + data assets

**Files:**
- Create: `Assets/_Project/Game/SpreadingFaultDefinition.cs`, `Assets/_Project/Game/PlayerExposureDefinition.cs`
- Create (editor): `Assets/_Project/Data/SpreadingFault.asset`, `Assets/_Project/Data/PlayerExposure.asset`

**Interfaces:**
- Produces: `SpreadingFaultDefinition` (fields below); `PlayerExposureDefinition` (`riseRate`, `ventRate`).

- [ ] **Step 1: Write `SpreadingFaultDefinition.cs`**
```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Spreading Fault Definition", fileName = "SpreadingFaultDefinition")]
    public sealed class SpreadingFaultDefinition : ScriptableObject
    {
        [Min(0.1f)] public float spreadInterval = 6f;
        [Min(0.1f)] public float purgeDuration = 4f;
        public ZoneId seedZone = ZoneId.Reactor;
        [Min(0f)] public float seedDelay = 6f;
        [Min(0f)] public float systemFaultDecayPerSecond = 0.15f;
        [Min(0.1f)] public float cryoZoneSoulHazardSecondsPerSoul = 1.5f;
    }
}
```

- [ ] **Step 2: Write `PlayerExposureDefinition.cs`**
```csharp
using UnityEngine;

namespace Ship
{
    [CreateAssetMenu(menuName = "Ship/Player Exposure Definition", fileName = "PlayerExposureDefinition")]
    public sealed class PlayerExposureDefinition : ScriptableObject
    {
        [Min(0f)] public float riseRate = 0.4f;  // exposure/sec while in a faulted zone
        [Min(0f)] public float ventRate = 0.6f;  // exposure/sec while in a clean zone
    }
}
```

- [ ] **Step 3: Wait for compile (console clean), then create the data assets** (Project ▸ Create ▸ Ship, or MCP `manage_scriptable_object`):
  - `Assets/_Project/Data/SpreadingFault.asset` (`Ship.SpreadingFaultDefinition`) — defaults are intentional starting values; leave as-is.
  - `Assets/_Project/Data/PlayerExposure.asset` (`Ship.PlayerExposureDefinition`) — defaults as-is.

- [ ] **Step 4: Commit**
```bash
git add Assets/_Project/Game Assets/_Project/Data
git commit -m "feat(game): spreading-fault + exposure SO definitions and data assets"
```

---

### Task 7: Host spreading-fault mode + `ZoneVolume` + purge

**Files:**
- Create: `Assets/_Project/Game/ZoneVolume.cs`
- Modify: `Assets/_Project/Game/ShipSimulationHost.cs`
- Modify: `Assets/_Project/Game/PlayerInteractor.cs`

**Interfaces:**
- Produces: `ShipSimulationHost.CurrentZone` (get/set `ZoneId`), `ShipSimulationHost.Exposure` (float 0..1), `ShipSimulationHost.IsOverwhelmed`, `ShipSimulationHost.TryPurgeCurrentZone(float dt)`, plus existing `Simulation`. `ZoneVolume` sets `CurrentZone` on player enter.
- Consumes: `SpreadingFaultDefinition`, `PlayerExposureDefinition`, `ShipMap`, `SpreadingFault`, `PlayerExposure`, `ZoneId`.

- [ ] **Step 1: Replace `ShipSimulationHost.cs` entirely**
```csharp
using UnityEngine;
using Obvious.Soap;
using Ship.Systems;

namespace Ship
{
    /// Owns the engine-free ShipSimulation + PlayerExposure, ticks them, and
    /// publishes snapshots into Soap variables. If a SpreadingFaultDefinition is
    /// assigned it runs the slice-2 spreading fault; otherwise it falls back to
    /// the slice-1 scripted fault, so Slice1.unity keeps working unchanged.
    public sealed class ShipSimulationHost : MonoBehaviour
    {
        [Header("Definitions")]
        [SerializeField] ShipSystemDefinition reactor;
        [SerializeField] ShipSystemDefinition lifeSupport;
        [SerializeField] CryoBayDefinition cryoBay;

        [Header("Tuning")]
        [SerializeField, Min(0f)] float oxygenConsumptionPerSecond = 0.1f;

        [Header("Slice 1 scripted fault (used only if no spreading fault)")]
        [SerializeField] ShipSystemId scriptedFaultTarget = ShipSystemId.LifeSupport;
        [SerializeField, Min(0f)] float scriptedFaultTime = 20f;

        [Header("Slice 2 spreading fault (optional)")]
        [SerializeField] SpreadingFaultDefinition spreadingFault;
        [SerializeField] PlayerExposureDefinition exposureDef;

        [Header("Soap outputs")]
        [SerializeField] FloatVariable power;
        [SerializeField] FloatVariable oxygen;
        [SerializeField] IntVariable soulsRemaining;

        public ShipSimulation Simulation { get; private set; }
        public PlayerExposure Exposure { get; private set; }
        public ZoneId CurrentZone { get; set; } = ZoneId.Corridor;
        public float ExposureValue => Exposure != null ? Exposure.Value : 0f;
        public bool IsOverwhelmed => Exposure != null && Exposure.IsOverwhelmed;
        public bool SpreadingMode => spreadingFault != null;

        bool _seeded;

        void Awake()
        {
            var reactorSystem = new ShipSystem(ShipSystemId.Reactor, reactor.ToConfig());
            var lifeSupportSystem = new ShipSystem(ShipSystemId.LifeSupport, lifeSupport.ToConfig());

            if (spreadingFault != null)
            {
                var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold,
                    cryoBay.secondsPerSoulLost, spreadingFault.cryoZoneSoulHazardSecondsPerSoul);
                var fault = new SpreadingFault(spreadingFault.spreadInterval, spreadingFault.purgeDuration);
                Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay,
                    faultDriver: null, oxygenConsumptionPerSecond: oxygenConsumptionPerSecond,
                    startingOxygen: 1f, map: ShipMap.Default(), fault: fault,
                    systemFaultDecayPerSecond: spreadingFault.systemFaultDecayPerSecond);
                Exposure = new PlayerExposure(
                    exposureDef ? exposureDef.riseRate : 0.4f,
                    exposureDef ? exposureDef.ventRate : 0.6f);
            }
            else
            {
                var bay = new CryoBay(cryoBay.soulsTotal, cryoBay.oxygenThreshold, cryoBay.secondsPerSoulLost);
                var driver = new ScriptedFaultDriver(scriptedFaultTarget, scriptedFaultTime);
                Simulation = new ShipSimulation(reactorSystem, lifeSupportSystem, bay, driver, oxygenConsumptionPerSecond);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (spreadingFault != null && !_seeded && Time.timeSinceLevelLoad >= spreadingFault.seedDelay)
            {
                Simulation.SeedFault(spreadingFault.seedZone);
                _seeded = true;
            }

            Simulation.Tick(dt);

            if (Exposure != null)
                Exposure.Tick(Simulation.IsZoneFaulted(CurrentZone), dt);

            if (power) power.Value = Simulation.Power;
            if (oxygen) oxygen.Value = Simulation.Oxygen;
            if (soulsRemaining) soulsRemaining.Value = Simulation.CryoBay.SoulsRemaining;
        }

        public ShipSystem SystemFor(ShipSystemId id) => Simulation.SystemFor(id);

        /// Purge the player's current zone if it's faulted and the player isn't overwhelmed.
        public void TryPurgeCurrentZone(float dt)
        {
            if (Exposure != null && Exposure.IsOverwhelmed) return;
            if (Simulation.IsZoneFaulted(CurrentZone))
                Simulation.PurgeTick(CurrentZone, dt);
        }
    }
}
```

- [ ] **Step 2: Write `ZoneVolume.cs`**
```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Trigger volume tagging a region of the ship with a ZoneId. Entering it as
    /// the player sets the host's CurrentZone.
    [RequireComponent(typeof(Collider))]
    public sealed class ZoneVolume : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] ZoneId zone;

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c) c.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (host && other.CompareTag("Player")) host.CurrentZone = zone;
        }
    }
}
```

- [ ] **Step 3: Replace `PlayerInteractor.cs` entirely** (adds zone purge alongside panel repair)
```csharp
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ship
{
    /// First-person interact. Holding Interact while aiming at a RepairPoint
    /// repairs that system; otherwise, if standing in a faulted zone, it purges
    /// the fault there (exposure-gated by the host).
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] InputActionReference interactAction;
        [SerializeField] ShipSimulationHost host;

        public RepairPoint Current { get; private set; }
        public bool Repairing { get; private set; }
        public bool Purging { get; private set; }

        void OnEnable() { if (interactAction) interactAction.action.Enable(); }
        void OnDisable() { if (interactAction) interactAction.action.Disable(); }

        void Update()
        {
            Current = Raycast();
            bool held = interactAction && interactAction.action.IsPressed();

            Repairing = Current != null && held;
            if (Repairing) Current.RepairTick(Time.deltaTime);

            Purging = false;
            if (held && !Repairing && host != null)
            {
                int before = host.Simulation != null ? host.Simulation.FaultedZoneCount : 0;
                host.TryPurgeCurrentZone(Time.deltaTime);
                Purging = before > 0 && !host.IsOverwhelmed;
            }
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

- [ ] **Step 4: Compile & verify** — wait for compile, `read_console` clean. Run EditMode tests → still 12+ green (no engine-free logic changed here). No play test yet (scene wiring is Task 9).

- [ ] **Step 5: Commit**
```bash
git add Assets/_Project/Game
git commit -m "feat(game): host spreading-fault mode, ZoneVolume, purge in interactor"
```

---

### Task 8: HUD — faulted zones + exposure

**Files:**
- Modify: `Assets/_Project/Game/DebugHud.cs`

**Interfaces:**
- Consumes: `ShipSimulationHost` (`Simulation`, `CurrentZone`, `ExposureValue`, `IsOverwhelmed`, `SpreadingMode`), `PlayerInteractor`, `SliceOutcome`, `ZoneId`.

- [ ] **Step 1: Replace `DebugHud.cs` entirely**
```csharp
using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Throwaway IMGUI readout of ship state. Replaced by diegetic panels later.
    public sealed class DebugHud : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] SliceOutcome outcome;

        static readonly ZoneId[] Zones =
            { ZoneId.Reactor, ZoneId.LifeSupport, ZoneId.CryoBay, ZoneId.Corridor };

        void OnGUI()
        {
            if (!host || host.Simulation == null) return;
            var sim = host.Simulation;

            GUILayout.BeginArea(new Rect(10, 10, 380, 230), GUI.skin.box);
            GUILayout.Label($"POWER     {sim.Power:0}   reactor {sim.Reactor.Condition:P0}");
            GUILayout.Label($"OXYGEN    {sim.Oxygen:P0}");
            GUILayout.Label($"LIFE SUP  {sim.LifeSupport.Condition:P0}  {(sim.LifeSupport.IsOnline ? "ONLINE" : "OFFLINE")}");
            GUILayout.Label($"SOULS     {sim.CryoBay.SoulsRemaining}/{sim.CryoBay.SoulsTotal}  {(sim.CryoBay.AtRisk ? "AT RISK" : "stable")}");

            if (host.SpreadingMode)
            {
                string zones = "";
                foreach (var z in Zones)
                    zones += $"{z}{(sim.IsZoneFaulted(z) ? "[FAULT]" : "")}  ";
                GUILayout.Label($"FAULT     {sim.FaultedZoneCount} zone(s): {zones}");
                GUILayout.Label($"YOU IN    {host.CurrentZone}");
                GUILayout.Label($"EXPOSURE  {host.ExposureValue:P0}  {(host.IsOverwhelmed ? "OVERWHELMED — fall back!" : "")}");
            }

            if (interactor && interactor.Purging) GUILayout.Label("[hold] PURGING zone...");
            else if (interactor && interactor.Current != null)
                GUILayout.Label($"[hold] repairing {interactor.Current.System}: {interactor.Current.Condition:P0}");
            if (outcome) GUILayout.Label($"STATUS    {outcome.Current}");
            GUILayout.EndArea();
        }
    }
}
```

- [ ] **Step 2: Compile & verify** — wait for compile, `read_console` clean.

- [ ] **Step 3: Commit**
```bash
git add Assets/_Project/Game
git commit -m "feat(game): debug HUD shows faulted zones + exposure"
```

---

### Task 9: `Slice2.unity` scene + feel-pass

**Files:**
- Create (editor): `Assets/_Project/Scenes/Slice2.unity`
- Modify: `Assets/_Project/Game/SliceOutcome.cs` (win on fault extinguished)

**Interfaces:**
- Consumes: everything above.

- [ ] **Step 1: Extend `SliceOutcome.cs`** to win when the fault is out (replace entirely)
```csharp
using UnityEngine;

namespace Ship
{
    /// Slice resolution: fail if the bay empties; held if you survive the window
    /// OR (slice 2) extinguish the spreading fault and keep it out briefly.
    public sealed class SliceOutcome : MonoBehaviour
    {
        public enum State { Running, Failed, Held }

        [SerializeField] ShipSimulationHost host;
        [SerializeField, Min(1f)] float holdSeconds = 300f;
        [SerializeField, Min(0f)] float faultClearGraceSeconds = 5f;

        public State Current { get; private set; } = State.Running;
        float _t;
        float _clear;

        void Update()
        {
            if (Current != State.Running) return;
            _t += Time.deltaTime;

            if (host.Simulation.CryoBay.SoulsRemaining <= 0) { Current = State.Failed; }
            else if (host.SpreadingMode)
            {
                _clear = host.Simulation.IsFaultExtinguished ? _clear + Time.deltaTime : 0f;
                if (_clear >= faultClearGraceSeconds) Current = State.Held;
            }
            else if (_t >= holdSeconds) Current = State.Held;

            if (Current != State.Running)
                Debug.Log($"[Slice] {Current} at {_t:0}s, souls {host.Simulation.CryoBay.SoulsRemaining}");
        }
    }
}
```

- [ ] **Step 2: Create `Slice2.unity` from `Slice1`** — MCP `execute_code`: open `Slice1.unity`, save it as `Assets/_Project/Scenes/Slice2.unity`, so it inherits the greybox, player, host, panels, HUD. (`EditorSceneManager.OpenScene(slice1)` then `SaveScene(scene, slice2Path)`.)

- [ ] **Step 3: Assign the fault on the host** — on the `ShipSimulation` object's `ShipSimulationHost`, set `spreadingFault` = `Data/SpreadingFault.asset` and `exposureDef` = `Data/PlayerExposure.asset`. (This flips it into spreading-fault mode; the scripted-fault fields are ignored.) Assign `host` on the existing `PlayerInteractor`, and `outcome.faultClearGraceSeconds` as desired.

- [ ] **Step 4: Add four `ZoneVolume` triggers** covering the three rooms + corridor. For each: an empty GameObject with a `BoxCollider` (`isTrigger = true`) sized over the zone, plus a `ZoneVolume` with `host` assigned and the matching `ZoneId`:
  - `Zone_Reactor` over the left room (x ≈ -9, covers x ∈ [-13,-4.5]).
  - `Zone_LifeSupport` over the right room (x ≈ 9, covers x ∈ [4.5,13]).
  - `Zone_CryoBay` over the center-back room (x ∈ [-4.5,4.5], z ∈ [1,4.5]).
  - `Zone_Corridor` over the front walkway (z ∈ [-4.5,1]) — the default clean/vent zone.
  Confirm the player capsule is tagged `Player` (Starter Assets sets this).

- [ ] **Step 5: Play-test (the feel-pass).** Enter Play. After `seedDelay`, the fault appears in the reactor room (HUD: `FAULT 1 zone(s)`), spreads down the corridor toward the other rooms, degrading systems and (if it reaches cryo) killing souls directly. Walk into a faulted zone, **hold Interact** to purge — watch Exposure climb; before it caps, fall back to the corridor to vent, then return. Goal: clear all zones (`STATUS Held`) before souls hit 0 (`STATUS Failed`).

- [ ] **Step 6: Tune** (data only, no code): `spreadInterval`, `purgeDuration`, `systemFaultDecayPerSecond`, `cryoZoneSoulHazardSecondsPerSoul`, `seedDelay`/`seedZone` on `SpreadingFault.asset`; `riseRate`/`ventRate` on `PlayerExposure.asset`. Target: the fault outruns you on multiple fronts but is winnable with smart routing and burst-purging.

- [ ] **Step 7: Commit**
```bash
git add Assets/_Project
git commit -m "feat(scene): Slice2 spreading-fault scene + zone volumes + win-on-extinguish"
```

---

## Self-review (done)

- **Spec coverage:** zone graph (Task 1), spread model (Task 2), exposure (Task 3), zone→system + cryo-room damage (Tasks 4–5), purge + exposure gating (Tasks 5,7), ZoneVolume current-zone (Task 7), HUD faulted-zones+exposure (Task 8), win/lose (Task 9), data-driven tuning (Task 6). Bulkheads correctly absent (deferred). All covered.
- **Backward-compat:** `CryoBay`/`ShipSimulation` use optional params; `ShipSimulationHost` keeps a scripted-fault fallback path so `Slice1.unity` is unaffected. Slice-1's 12 tests remain valid (verified by re-run in Tasks 4–5).
- **Placeholder scan:** none — full code per step; tuning values are explicit defaults, flagged as feel-pass knobs, not "TBD".
- **Type consistency:** `ShipMap.SystemAt`/`Neighbors`/`AreAdjacent`, `SpreadingFault.Seed/Tick/PurgeTick/IsFaulted/FaultedCount/IsExtinguished`, `PlayerExposure.Tick/Value/IsOverwhelmed`, `ShipSimulation.SeedFault/PurgeTick/IsZoneFaulted/FaultedZoneCount/IsFaultExtinguished`, `ShipSimulationHost.CurrentZone/Exposure/ExposureValue/IsOverwhelmed/SpreadingMode/TryPurgeCurrentZone` are used identically across tasks.
