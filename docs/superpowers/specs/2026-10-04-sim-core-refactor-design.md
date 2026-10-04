# Sim Core Refactor — Design

**Date:** 2026-10-04 · **Status:** approved (design), awaiting spec review

## Why

`ShipSimulation` grew by making every new system *optional* so the old slice scenes kept running byte-for-byte. Result: a 13-parameter constructor, `_x != null ? … : default` on every member, two oxygen code paths, and every member mirrored again as a pass-through in `ShipSimulationHost`. Each new system costs ~10 null-guarded members in two places — it will not survive the ~10 systems in GDD §8.

Smaller defects found in review, fixed here because they sit in the same code:

- `SystemFor` is a ternary chain that falls through to `LifeSupport` — a new `ShipSystemId` silently returns the wrong system (`QuestRunner.PrimeCurrentState` iterates the whole enum, so it would hit this immediately).
- `InstallPoint` calls `Repair(9999f)` — abusing a per-second rate as "restore fully".
- `FabricatorPoint` gates on reactor *condition*, bypassing the modelled power (setpoint, throttle, grid demand).
- `CryoBay.Tick(oxygen, …)` receives a 1/0 breathability signal under atmosphere — the parameter lies. Three copy-pasted death-timer loops.

## Goal

After this refactor, adding a system = one model class + its line in the tick order + a registry entry. Every model always exists; nothing is optional.

## Non-goals

New systems · multiple cryo bays · priority/breaker power allocation · thermal dissipation (`-k·temp`) fix · moving HUDs off IMGUI · wiring the spreading fault into `TestLevel` · gameplay retuning beyond what keeps `TestLevel`'s loop working.

## Decisions

1. **Delete the legacy generations** (user-approved). Tag `pre-sim-refactor` at the current `main` first; git keeps everything.
2. **Proportional power grid** (today's brownout behaviour), made explicit and open to new consumers. Priorities/breakers later, when triage gameplay needs them.
3. **Fixed orchestrator, not a plug-in pipeline.** `ShipSimulation` keeps one explicit tick order; the inter-system causality (heat → meltdown → reactor disabled) is the design and should be readable in one method. Revisit a generic `ISubsystem` pipeline around system 6+ if this strains.

## 1. Deletions

| Remove | Reason |
|---|---|
| `Scenes/Slice1.unity`, `Slice2.unity`, `Slice3.unity` | Superseded by `SystemsTest` + `TestLevel` |
| `Data/SpreadingFaultSlice3.asset` (and any other asset referenced only by slice scenes) | Slice-only tuning |
| `Systems/IFaultDriver.cs`, `Systems/ScriptedFaultDriver.cs` | Slice-1 scripted fault |
| Legacy oxygen path: `ShipSimulation.Oxygen`, `oxygenConsumptionPerSecond`, `startingOxygen` | Atmosphere is the only O₂ model |
| `AI/` — `Ship.AI` asmdef, `MissionDirector`, `DirectorCommand/State`, `ShipSnapshot`, tests | Parked; `QuestRunner`/`QuestDirector` is the live "AI hands out work" path |
| `Game/MissionDirectorHost`, `DirectorHud`, `WaypointMarker`, `SliceOutcome`, `DebugHud`, `RepairPoint` | Used only by slice scenes. `RepairPoint` is the hold-to-repair placeholder the design rejects; install is the real verb |
| `Ship.AI` reference in `Ship.Game.asmdef` | Assembly gone |
| `oxygen` Soap `FloatVariable` asset, if nothing else references it | Output removed from host |

Kept: `SpreadingFault`, `ShipMap`, `PlayerExposure` (design pillar), `CryoPodField`/`CryoPodBank` (cryo greybox; untouched).

## 2. New `Ship.Systems` pieces

### `ShipSystems` — registry

```csharp
public sealed class ShipSystems : IEnumerable<ShipSystem>
{
    public ShipSystems(IEnumerable<ShipSystem> systems); // throws ArgumentException on duplicate Id
    public ShipSystem this[ShipSystemId id] { get; }     // throws KeyNotFoundException on unknown id
    public bool TryGet(ShipSystemId id, out ShipSystem system);
    public bool Contains(ShipSystemId id);
}
```

Replaces `SystemFor`. Unknown ids fail loudly. Callers that iterate (`QuestRunner.PrimeCurrentState`) iterate the registry, not the enum.

### `PowerGrid` — proportional allocation

```csharp
public sealed class PowerGrid
{
    public float Supply { get; }          // set by ShipSimulation each tick
    public float TotalDemand { get; }
    public float Satisfaction { get; }    // TotalDemand <= 0 ? 1 : Clamp01(Supply / TotalDemand)
    public PowerConsumer AddConsumer(string name, float demand);
    public void RemoveConsumer(PowerConsumer c);
    public void SetSupply(float supply);   // recomputes Satisfaction; only ShipSimulation calls it (public for tests)
}

public sealed class PowerConsumer
{
    public string Name { get; }
    public float Demand { get; set; }     // clamped >= 0; changing it updates grid totals
    public float Satisfaction { get; }    // == grid.Satisfaction (proportional: everyone equal)
    public bool IsPowered(float threshold) => Satisfaction >= threshold;
}
```

- `ShipSimulation` registers Life Support and Cooling from their `ShipSystemConfig.PowerDemand`.
- Game-layer machines register themselves (`host.Simulation.Grid.AddConsumer(...)` in `Start` — after the host's `Awake` built the sim — and remove in `OnDestroy`).
- Ordering: the sim sets supply then reads satisfaction in the same tick for its own consumers; external consumers read the latest computed value (≤ one tick stale — acceptable).
- `Satisfaction` is a single grid-wide number today because allocation is proportional; the per-consumer accessor exists so priority allocation can later change it without touching callers.

### `ShipSystem.Restore()`

Sets `Condition = 1`; no-op if `Disabled`. `InstallPoint` uses it instead of `Repair(9999f)`.

## 3. Reshaped `ShipSimulation`

```csharp
public ShipSimulation(
    ShipSystems systems,            // must contain Reactor, LifeSupport, Cooling (ctor validates)
    ReactorModel reactorControl,
    ThermalModel thermal,
    AtmosphereModel atmosphere,
    CryoBay cryo, ZoneId cryoZone,
    ShipMap map,
    SpreadingFault fault,
    float systemFaultDecayPerSecond);
```

All arguments required; null → `ArgumentNullException`. Exposed directly (no forwarding members):

`Systems`, `Grid`, `ReactorControl`, `Thermal`, `Atmosphere`, `Cryo`, `Map`, `Fault`, plus computed per-tick readouts `Power` and `CoolingCapacity`.

**Tick order** (unchanged semantics vs. today's all-enabled path):

1. Fault spreads; faulted zones damage their housed system.
2. All systems decay.
3. Reactor output = `Reactor.UngatedOutput × ReactorControl.OutputSetpoint × Thermal.ReactorThrottle` → `Power`; `Grid.SetSupply(Power)`.
4. `CoolingCapacity = Cooling.UngatedOutput × coolingConsumer.Satisfaction`; `Thermal.Tick(...)`.
5. `ReactorControl.Tick(Thermal.ReactorTemp)`; on meltdown → `Reactor.Disable()`.
6. `Atmosphere.Tick(LifeSupport.UngatedOutput × lifeSupportConsumer.Satisfaction)`.
7. `Cryo.Tick(Atmosphere.Breathable(cryoZone), Fault.IsFaulted(cryoZone), Thermal.CryoOverheating, dt)`.

The fault is always present; it is inert until something calls `Fault.Seed(zone)`.

## 4. `CryoBay` cleanup

- Signature: `Tick(bool breathable, bool zoneHazard, bool overheating, float dt)`.
- Constructor drops `oxygenThreshold`; `CryoBayDefinition.oxygenThreshold` removed.
- The three death timers become one private `DeathClock` struct (`Advance(bool active, float dt, float secondsPerSoul) → int soulsToKill`); behaviour identical (timer resets when inactive; carry-over remainder; stops at `SoulsTotal`).
- `AtRisk = !breathable || zoneHazard || overheating`.

## 5. `ShipSimulationHost` slimmed

- Required definitions: reactor, life support, cooling (`ShipSystemDefinition`), `CryoBayDefinition`, `ThermalDefinition`, `ReactorDefinition`, `AtmosphereDefinition`, `SpreadingFaultDefinition`, `PlayerExposureDefinition`. In `Awake`, any missing one → `Debug.LogError` naming the field, component disables itself (no half-built sim).
- Inspector knobs kept: `enableEntropy`; start condition per system; `autoSeedFault` (default **false**) + uses the fault definition's `seedZone`/`seedDelay`.
- Removed: `enableFault`, `enableCooling`, `enableAtmosphere`, `enableReactorModel`, `externalSeed`, scripted-fault fields, `oxygenConsumptionPerSecond`, the `oxygen` Soap output, every forwarding property/method.
- Public surface: `Simulation`, `Exposure`, `CurrentZone`, `TryPurgeCurrentZone(dt)` (genuine host logic: composes exposure + fault).
- Soap outputs kept: `power`, `soulsRemaining`.

## 6. Game-layer call sites

| File | Change |
|---|---|
| `SystemsTestBench` | Reads `host.Simulation.{Thermal,Atmosphere,ReactorControl,Fault,Systems,Grid}` directly; drops `HasX` branches |
| `PlayerInteractor` | Uses `host.Exposure` / `host.TryPurgeCurrentZone`; no `SpreadingMode` |
| `InstallPoint` | `host.Simulation.Systems[system].Restore()` |
| `FabricatorPoint` | Registers a `PowerConsumer` (`powerDemand` field, **0** in TestLevel until thermal dissipation exists — extra steady load melts the reactor); prompt "no power" when `!consumer.IsPowered(powerThreshold)` (TestLevel 0.75: satisfaction 0.5 before reactor install, 1.0 after); drops `powerSystem` |
| `QuestRunner` | Primes by iterating `simHost.Simulation.Systems` |
| `ShipSystemDefinition`, `CryoBayDefinition`, others | Remove dead fields only |

## 7. Testing & verification

**EditMode (Unity Test Framework):**
- Add `Systems/Tests/SimBuilder.cs` — a test-only builder producing a fully-populated default `ShipSimulation` with fluent overrides (`.WithReactor(...)`, `.WithThermal(...)`…). All `ShipSimulation*Tests` move onto it.
- Delete tests of the legacy oxygen path and the scripted fault driver. Delete `Ship.AI.Tests`.
- New: `PowerGridTests` (proportional satisfaction, zero demand → 1, add/remove/demand change updates totals, negative demand clamps), `ShipSystemsTests` (lookup, unknown throws, duplicate throws), `ShipSystem.Restore` (restores; no-op when disabled), `CryoBay` breathable-signal tests (rewrite of existing oxygen-threshold tests), `ShipSimulation` ctor null-guard test.
- Keep the scene-tuning regression test (`Scene_lifesupport_output_sustains_breathable_atmosphere_at_full_power`) green on real asset values.
- All tests green before any scene work is called done.

**In-scene (via Unity MCP, real scene values — not hand-fed inputs):**
- `SystemsTest`: every bench control still works (setpoint, cooling share, maintain/flood, fail/repair, fault seed/purge).
- `TestLevel`: the 4-quest loop plays start → finish. The fabricator reads **"no power" before** the power cell is installed and **powers after**, under the scene's actual reactor start condition and demands. Retune `powerDemand`/`powerThreshold` if needed to get that, and record the values chosen.
- Console clean (no errors/missing-reference warnings) in both scenes.

## Success criteria

- `ShipSimulation` has no nullable model fields and no `HasX` members; the host has no forwarding members.
- No reference to `SystemFor`, `IFaultDriver`, `Ship.AI`, `Repair(9999`, or `ShipSimulation.Oxygen` remains.
- Test suite green; both scenes verified as above.
- Adding a hypothetical 5th system touches: one new model file, `ShipSystemId`, the registry construction, and one line in `Tick` — confirmed by a short walkthrough in the final review.
