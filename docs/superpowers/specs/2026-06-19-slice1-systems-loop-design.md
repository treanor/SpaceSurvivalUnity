# Slice 1 — Core Systems Loop (Reactor → Life Support → Cryo)

- **Date:** 2026-06-19
- **Status:** Draft for review
- **Project:** Colony-ship systems-survival (working title TBD)

## Goal

Prove the core feel in one vertical slice: **an embodied engineer keeps interconnected ship systems alive under entropy, with cryo lives as the stakes.** If walking to a failing system, repairing it, and watching a downstream consequence tick is tense and satisfying with *boxes and debug text*, the game works. Everything else is content on top.

## The proof — what this slice must demonstrate

1. **Embodiment** — you are physically present (first person); you must travel to a system to act on it.
2. **Interconnection** — systems depend on each other; an upstream failure causes a downstream problem.
3. **Stakes** — failure costs *lives* (souls), shown as a number you watch fall.
4. **Entropy / pressure** — something degrades on its own, forcing action.
5. **The repair loop** — diagnose → repair → recover, at a cost (time + presence).

## In scope

- First-person movement in a greybox ship (Starter Assets **First Person** controller — user-imported).
- Three systems with live state: **Reactor**, **Life Support**, **Cryo Bay A**.
- The interconnection: Reactor produces **power** → Life Support consumes power to maintain **O₂** → Cryo Bay A's **souls** survive only while O₂ ≥ threshold.
- One entropy driver: a system **trips offline** (and/or drifts down) on a timer.
- **Repair interaction:** walk to a system's panel, hold to repair (timed), system recovers.
- **Debug HUD:** IMGUI gauges for power, O₂, souls remaining / at-risk, and per-system state.
- **Resolvable outcome:** if Cryo Bay A souls reach 0 → slice "fails"; surviving a target window (≈5 min) with souls > 0 → slice "held."

## Out of scope (later slices)

The spreading fault, triage *choices* (multiple bays competing for power), hydroponics/food, O₂-as-personal-traversal-pressure, narrative/logs, the bridge console, the campaign clock, save/load, art, audio, real UI.

## Systems model (plain C#, engine-free, unit-tested)

Lives in asmdef **`Ship.Systems`**, no `UnityEngine` dependency.

- **`ShipSystem`** — one subsystem. Holds `Id`, `IsOnline`, `Condition` (0..1), `Output`, `Demand`. Methods own the invariants: `Condition` clamps 0..1; an offline system produces 0; there is no public way to construct a desynced state. *(Make illegal states unreachable through the API.)*
- **`ShipSimulation`** — owns the systems and the dependency wiring. `Tick(float dt)` advances the whole model each step:
  1. Reactor produces `power = f(condition, online)`.
  2. Life Support draws power; its effective O₂ output scales with `powerSatisfied × condition`.
  3. `CryoBay` accumulates "soul damage" while `o2 < threshold`, converting to souls lost past a tolerance window.
  4. Entropy: condition / online state degrades per the fault driver.
- **`IFaultDriver`** — seam for *what causes failures*. Slice-1 impl: **`ScriptedFaultDriver`** (trip system X at t = …). Swappable later for the spreading-fault driver without touching the sim.
- The sim exposes **read-only snapshots** (power, o2, souls remaining / at-risk, per-system state) — no mutable internals leak out.

*Rationale: all the interesting logic is in `ShipSimulation`, testable with no scene. MonoBehaviours are thin seams.*

## Unity seams (thin MonoBehaviours)

- **`ShipSimulationHost`** — owns a `ShipSimulation`, calls `Tick(Time.deltaTime)`, and pushes snapshot values into Soap `ScriptableVariable`s (`FloatVariable Power`, `FloatVariable Oxygen`, `IntVariable SoulsRemaining`, …) so UI/feedback are decoupled from the sim.
- **`RepairPoint`** — on each system's panel object; first-person ray/proximity + hold-input → calls `system.Repair()` on the model. Exposes in-range / repairing / done for feedback.
- **`DebugHud`** — IMGUI reading the Soap variables (or a snapshot) to draw gauges + system states.

## Data / config

A **`ShipSystemDefinition`** ScriptableObject per system (base output, power demand, repair time, decay rate, O₂ threshold, bay soul count) so tuning is data, not code. Three SO assets: `Reactor`, `LifeSupport`, `CryoBayA`.

## Failure / success

- **Lose-lite:** Cryo Bay A souls hit 0 → fail state (log + reset).
- **Win-lite:** survive the target window with souls > 0 → "held."
- Both are placeholders that make the loop *resolvable*; real campaign framing comes later.

## Testing

EditMode tests on `ShipSimulation` (asmdef **`Ship.Systems.Tests`**):

- Reactor offline → power = 0 → O₂ decays → souls eventually lost.
- Repairing Life Support restores O₂ *before* soul loss if done in time.
- Soul loss occurs only past the tolerance window; souls clamp at 0.
- Deterministic given a fixed `IFaultDriver` and `dt`.

## Build order

1. `Ship.Systems` model + `ScriptedFaultDriver` + EditMode tests (red → green, no scene).
2. `ShipSystemDefinition` SO + three assets.
3. `ShipSimulationHost` + Soap variables; `DebugHud` to watch it run with no player.
4. Greybox the three system "panels" into the ship scene (ProBuilder / primitives).
5. First-person controller in; `RepairPoint` interaction.
6. Wire fail / hold conditions; feel-pass with the user.

## Open questions

- **Repair model:** specced as **hold-to-fix** (committal, simple) for slice 1. A **diagnose-then-act** version (read symptoms, pick the right action) is a natural slice-2 deepening — confirm hold-to-fix is fine to start.
- Repair-window length and soul counts are placeholders to tune in the feel-pass.
