# Slice 3 — The AI Director — Design

> **Status:** approved design · **Date:** 2026-06-20 · **Branch (planned):** `slice-3-ai-director` · **Depends on:** Slices 1 & 2 (merged to `main`)

## 1. Why this slice

Slices 1 (systems loop) and 2 (spreading fault) proved their *models* but slice 2's feel-pass flopped — a correct mechanic in a contextless greybox feels confusing and pointless. The project's hard-won lesson: **never feel-pass a mechanic naked; only inside a thin contextual scenario = objective + AI + realistic pace.**

This slice builds that wrapper. The **AI director** is the missing context: a voice that tells you what's wrong, why it matters, and where to go. It turns slices 1+2 into a guided, playable scenario with a start and a win — and becomes the **test harness for fun** that every future system (0-g, cooling, scavenge…) plugs into so it can be feel-tested the day it's built.

It needs **no new traversal**: it drives the existing grounded Starter Assets FP player on the existing greybox. 0-g can come later without blocking.

Maps to GDD §5 (the AI *is* the campaign: "limited access → you restore a system → it assesses what it can now see → it opens the next objective") and §14 (next recommended slice).

## 2. Scope

**In:** an engine-free objective state machine (the director) with a hybrid brain, an authored 4-beat scenario over slices 1+2, text-only AI dialogue (subtitles), an objective HUD line, and a greybox waypoint marker. A new `Slice3.unity` scene wires it together and is the feel-pass target.

**Out (deferred):** voice audio / VO, a real map UI, SO-authored beat data, branching dialogue, 0-g movement, any new ship system. Art/audio is a later pass per greybox-first discipline.

## 3. The hybrid brain

**Authored arc + honest detection + one reactive interrupt.**

- The arc is an **ordered beat sequence** (designed shape, a real beginning→middle→end).
- Each beat **completes by reading real sim state** (a predicate over a snapshot), never a scripted timer or a "done" button — so the director never lies about ship state.
- The **spreading fault is the acute beat**, and the director **causes** it (a beat `onEnter` command seeds the fault) rather than a blind background timer — so the scenario's spike lands where the design wants it.
- Pace stays **slow** (entropy is the grind) except the fault spike, per the tuning lesson. Slice tuning numbers may be cranked for test speed but the shipped scene runs slow.

## 4. The authored arc (4 beats)

| # | Beat | Objective text (HUD) | `onEnter` command | Completion predicate (from snapshot) |
|---|------|----------------------|-------------------|--------------------------------------|
| 1 | **Wake & restore power** | "Restore the reactor — Engineering" | none | `Reactor.Condition ≥ 0.9` |
| 2 | **Stabilize life support** | "Restore life support — O₂" | none | `LifeSupport.Condition ≥ 0.9` **and** `Oxygen ≥ 0.9` (recovering) |
| 3 | **Contain the fault** *(acute)* | "Contain the fault — Zone B" | `SeedFault(seedZone)` | `IsFaultExtinguished` (after the fault actually appeared) |
| 4 | **Resolution** | "Systems nominal" | none | terminal — emits the slice win |

Each beat carries **dialogue lines** delivered on entry (and optionally a line on completion). The AI's register is GDD §5: calm, capable, mission-first. Tone shifts on beat 3 (the acute event) and softens on beat 4.

Beat ordering teaches the dependency chain *power → life support → cryo* in the order the GDD wants, with the one acute moment in the middle.

## 5. Architecture

Follows the established slice pattern: engine-free model in its own asmdef, thin MonoBehaviour seam in `Ship.Game`, Soap as the presentation channel.

```
Ship.Game  ──▶  Ship.AI  ──▶  Ship.Systems
(seams)         (director)     (sim model)
```

### 5.1 `Ship.AI` asmdef (engine-free; references `Ship.Systems`)

- **`ShipSnapshot`** — a `readonly struct` summarizing what the director is allowed to see each tick: `Power`, `Oxygen`, `ReactorCondition`, `LifeSupportCondition`, `FaultedZoneCount`, `IsFaultExtinguished`, `CurrentZone`, `SoulsRemaining`. Built by the host from `ShipSimulation`; the director never touches the sim directly.

- **`DirectorCommand`** — closed enum-like value: `None` | `SeedFault(ZoneId)`. The director's only way to affect the world; the host executes it.

- **`DirectorState`** — what `Tick` returns: `CurrentBeat` (index/id), `ObjectiveText`, `Target` (a zone or system the waypoint points at), `NewLines` (dialogue lines emitted *this tick*, usually only on beat transitions), `Command`, and `IsComplete` (beat 4 reached).

- **`MissionDirector`** — the brain. Holds the authored beat list. `Tick(ShipSnapshot, dt) → DirectorState`: evaluates the current beat's completion predicate; on completion advances the beat, fires the next beat's `onEnter` command, and queues its dialogue lines. Pure, deterministic, **the priority unit-test target.**

- **Beats authored in code** — each beat is `{ ObjectiveText, Target, OnEnterCommand, OnEnterLines, CompletionPredicate(snapshot) }`. A SO-driven beat editor is a deliberate later YAGNI; for 4 beats with logic predicates, code is simpler and honest.

### 5.2 `Ship.Game` seam

- **`MissionDirectorHost`** (MonoBehaviour) — references `ShipSimulationHost`. Each `Update`: builds a `ShipSnapshot` from `host.Simulation` (+ `host.CurrentZone`), calls `director.Tick`, applies the returned `Command` (e.g. `host.Simulation.SeedFault(zone)`), and publishes presentation via Soap:
  - objective text → a `StringVariable` (or scriptable event) the HUD reads,
  - new dialogue lines → pushed to a subtitle queue (Soap event carrying the line),
  - waypoint target → a variable/event the marker reads.
- This **replaces the host's timer-based seed** in `Slice3.unity` (the director owns seeding now). `ShipSimulationHost`'s existing timer-seed path is left intact for `Slice1`/`Slice2` — gated so the director-driven scene doesn't double-seed (e.g. director scene leaves `seedDelay` unset / a flag suppresses the host timer).

- **Subtitle UI** — a minimal bottom-screen text element that dequeues AI lines one at a time (auto-advance after a dwell, or click to advance). Extends the existing debug HUD; no art.

- **Objective HUD line** — a persistent top-corner string driven by `ObjectiveText`.

- **Waypoint marker** — a billboarded primitive/arrow over the current `Target`'s world object (the relevant `RepairPoint` / `ZoneVolume`), toggling as beats complete. Greybox-only stand-in for a map.

### 5.3 Win/lose

Reuse the `SliceOutcome` pattern. The director reaching beat 4 (`IsComplete`) is the **Held/win** signal for this scene; bay-empty stays the **Failed** path. Either fold the director-complete check into `SliceOutcome` or have `MissionDirectorHost` drive a slice-win the same way. Souls held = the score, per GDD §9.

## 6. Testing

Per CLAUDE.md, the engine-free model is the priority target. `Ship.AI.Tests` asmdef:

- Beat 1 stays active until `ReactorCondition ≥ 0.9`, then advances.
- Beat 2 requires **both** life-support condition and oxygen-recovered predicates.
- Entering beat 3 emits exactly one `SeedFault` command (and only once).
- Beat 3 completes only after the fault *appeared and then* extinguished (mirror `SliceOutcome._everFaulted` guard so a pre-seed `IsFaultExtinguished` can't skip it).
- The arc reaches `IsComplete` exactly once, in order, with no skipped beats.
- Dialogue lines are emitted on transition, not re-emitted every tick.

MonoBehaviour seams (`MissionDirectorHost`, subtitle UI, waypoint) are thin and verified by the live feel-pass of `Slice3.unity`, not unit tests.

## 7. Feel-pass (the point of the slice)

`Slice3.unity`: grounded FP player on the existing greybox, the four beats playable start→win, the AI talking you through each, objective + waypoint always answering "what / why / where." Slow pace except the fault spike. This is the first slice that should feel like *a game* rather than a mechanic demo — the bar is "did the AI make me always know what to do," the exact gap from slice 2.

## 8. Out-of-scope notes / future hooks

- The `ShipSnapshot` → `MissionDirector` → `DirectorState` shape generalizes: more systems = more snapshot fields + more beats; the reactive layer can later surface the *most urgent* problem between authored beats (GDD's fuller AI).
- Beats move to SO assets when a designer (you) wants to author arcs without code.
- Dialogue lines become VO line *ids* when audio lands; the subtitle system stays as the caption layer.
