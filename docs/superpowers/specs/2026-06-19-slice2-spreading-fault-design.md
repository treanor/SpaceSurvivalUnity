# Slice 2 — The Spreading Fault

- **Date:** 2026-06-19
- **Status:** Draft for review
- **Project:** Colony-ship systems-survival (working title TBD)
- **Builds on:** Slice 1 (`Ship.Systems` model + `Slice1.unity`)

## Goal

Add the signature moving hazard: a fault that **spreads across the ship's zones**, **degrades the systems it occupies** (feeding the slice-1 power→O₂→souls cascade), and is **dangerous to stand in** — contained by traveling in and **holding to purge** in exposure-gated bursts. Prove the pillar-3 tension: *multiple fronts, one of you, and the zone you must enter to fix it is the one trying to push you out.*

## The proof

1. **Spread** — the fault propagates zone→zone over time across a graph.
2. **Systems coupling** — faulted zones degrade their housed system → the existing cascade.
3. **Personal hazard** — Exposure forces in/out bursts (no camping in the fault).
4. **Containment** — hold-to-purge clears a zone; multiple fronts can outrun one player.
5. **Resolution** — extinguish the fault (win) vs souls → 0 (lose).

## In scope

- A **zone graph** over the slice-1 ship: `Reactor ↔ Corridor ↔ {LifeSupport, CryoBay}`, with the system each zone houses.
- **`SpreadingFault`**: a seeded zone, timed spread to adjacent zones, per-zone purge progress.
- **Zone→system damage**: a faulted zone applies extra decay to its housed system; a faulted Cryo zone applies **direct soul jeopardy** (so defending the bay's *room* matters, not just its O₂).
- **`PlayerExposure`**: rises while the player's current zone is faulted, vents in a clean zone, caps → purge interrupted / forced fallback (a soft "out", **not** death).
- **Purge interaction**: hold-to-purge the player's current faulted zone, exposure-gated; reuses the slice-1 interact muscle.
- **`ZoneVolume`** trigger seams reporting the player's current zone to the host.
- **HUD**: faulted zones + Exposure meter, plus the existing gauges.
- **Win-lite** (fault extinguished — zero faulted zones) / **lose-lite** (souls 0, existing).

## Out of scope (later slices — deferred, not cut)

**Bulkhead doors** as a *second* containment verb (close a door to wall off spread) — the natural slice-3 layer once the spread feels right. Also: the fault's origin mystery/narrative, multiple simultaneous faults, hull damage / player **death**, art, audio, real UI. Personal Exposure here is a soft forced-out, never a health/death system.

## Model (engine-free, `Ship.Systems`, unit-tested)

- **`ZoneId`** enum `{ Reactor, LifeSupport, CryoBay, Corridor }`.
- **`ShipMap`** — adjacency (zone ↔ neighbors) + `ShipSystemId? SystemAt(ZoneId)` (Reactor/LifeSupport zones house their system; CryoBay/Corridor house none). Immutable, built once.
- **`SpreadingFault`** — holds faulted zones + per-zone spread/purge timers.
  - `Seed(ZoneId)` — start the fault in a zone.
  - `Tick(ShipMap map, float dt)` — each faulted zone accrues dwell; once dwell ≥ `spreadInterval`, it infects a not-yet-faulted neighbor.
  - `PurgeTick(ZoneId, float dt)` — accrues purge progress on a faulted zone; at ≥ `purgeDuration` the zone is cleared.
  - Queries: `IsFaulted(ZoneId)`, `FaultedCount`, `IsExtinguished`.
  - A cleared zone can be **re-infected** by a still-faulted neighbor (so you must clear the frontier, not just any zone).
- **`PlayerExposure`** — float `0..1`. `Tick(bool inFaultedZone, float dt)`: `+= riseRate` if in fault else `-= ventRate`; clamps; `IsOverwhelmed => value >= 1`.
- **`CryoBay`** gains an optional hazard input: `Tick(float oxygen, float dt, bool zoneHazard = false)` — when `zoneHazard`, accrue soul damage at a direct rate regardless of oxygen. Default `false` keeps slice-1 behavior and tests intact.

## Integration into `ShipSimulation`

`ShipSimulation` gains (nullable) `ShipMap` + `SpreadingFault`. When present, `Tick(dt)`:
1. `fault.Tick(map, dt)` — advance the spread.
2. For each faulted zone with a housed system, apply extra fault-decay to that `ShipSystem` (on top of baseline decay).
3. Compute oxygen as today (power→O₂), then `cryoBay.Tick(oxygen, dt, zoneHazard: fault.IsFaulted(CryoBay))`.
4. Expose `IsZoneFaulted(ZoneId)`, `FaultedCount`, `IsFaultExtinguished` for HUD/exposure.
5. `PurgeTick(ZoneId, dt)` — forwards to `fault.PurgeTick`.

`PlayerExposure` stays **outside** the ship sim (it's a player concern): the Unity host advances it each frame with `exposure.Tick(sim.IsZoneFaulted(currentZone), dt)`. The slice-1 `IFaultDriver`/`ScriptedFaultDriver` remain for back-compat but are unused by the Slice 2 scene (the spreading fault is the fault source).

## Unity seams (thin MonoBehaviours)

- **`ZoneVolume`** — a trigger collider per zone carrying a `ZoneId`; on player enter/exit it sets the host's `CurrentZone`. Corridor is the default/clean zone.
- **`ShipSimulationHost`** — owns the `ShipMap` + `SpreadingFault` + `PlayerExposure`, seeds the fault, advances exposure from `CurrentZone`, publishes faulted-zone + exposure state into Soap variables.
- **`PlayerInteractor`** — while Interact is held, the player is in a faulted zone, and not overwhelmed → call `host.PurgeCurrentZone(dt)`.
- **`DebugHud`** — adds: per-zone faulted state, `FaultedCount`, Exposure meter (and "OVERWHELMED — fall back" when capped).

## Data / config

A `SpreadingFaultDefinition` SO: `spreadInterval`, `purgeDuration`, `seedZone`, `seedDelay`, `systemFaultDecayPerSecond`, `cryoZoneSoulHazardPerSecond`. A `PlayerExposureDefinition` SO: `riseRate`, `ventRate`. Tuning is data, not code.

## Failure / success

- **Win-lite:** `IsFaultExtinguished` (all zones purged, none re-infected) for a short hold → `SliceOutcome.Held`.
- **Lose-lite:** souls reach 0 → `SliceOutcome.Failed` (existing).

## Testing (EditMode, `Ship.Systems.Tests`)

- `ShipMap`: adjacency is symmetric; `SystemAt` returns the right system per zone.
- `SpreadingFault`: seeds one zone; after `spreadInterval` infects an adjacent zone; never infects a non-adjacent zone directly; `PurgeTick` clears a zone after `purgeDuration`; a cleared zone re-infects from a faulted neighbor.
- `PlayerExposure`: rises in fault, vents when clean, clamps 0..1, `IsOverwhelmed` at cap.
- `ShipSimulation` integration: faulted Reactor zone → power falls → O₂ cascade; faulted Cryo zone → souls take direct jeopardy even with O₂ nominal; purging the Life-Support zone halts its decay.
- Deterministic given fixed config + `dt`.

## Build order

1. `ZoneId` + `ShipMap` (+ tests).
2. `SpreadingFault` seed/spread/purge/re-infect (+ tests).
3. `PlayerExposure` (+ tests).
4. `CryoBay` hazard input + `ShipSimulation` integration (map/fault wiring, zone→system decay, cryo hazard, `PurgeTick`) (+ integration tests).
5. SO definitions + assets; host owns map/fault/exposure, seeds fault, publishes Soap vars.
6. `ZoneVolume` triggers over the 4 zones; wire `CurrentZone`; purge in `PlayerInteractor`; exposure update.
7. HUD: faulted zones + Exposure. Feel-pass: tune spread vs purge vs exposure until "outrun it on multiple fronts" is tense but winnable.

## Open question

- Purge model is **hold-to-clear a whole zone** (duration-based). If the feel wants it, a later tweak could make purge **knock back intensity** gradually (partial progress persists) rather than all-or-nothing — flagged for the feel-pass, not built up front.
