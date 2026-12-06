# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## The game

**Working title: TBD.** A single-player **colony-ship systems-survival** game in **Unity 6 (6000.6.4f1)** / **URP 17.6**.

**Premise:** You're an engineer woken mid-voyage to repair a failing generation ship. The catastrophe that crippled it also killed the command crew, so you inherit the captain's chair — and must keep the ship alive, contain a spreading fault, and deliver as many of the thousands sleeping in cryo as you can to the destination. *You won't save everyone; the game is how many.*

**Design pillars:**
1. **The ship is the world** — embodied, on foot, you can't be everywhere at once.
2. **Interconnected systems survival** — power → life support → hydroponics → cryo; diagnose → repair → optimize → prevent collapse; entropy never stops.
3. **A spreading fault** — a moving hazard you contain and outrun. No combat, no enemies.
4. **Triage under scarcity** — you choose who lives; *souls saved* is the score (a spectrum, not win/lose).
5. **Restore-and-reveal** — bringing a section back online unlocks capability *and* story.
6. **The clock** — a finite journey (ETA to arrival), compounding difficulty, a real ending; the mystery is threaded through the voyage.

**Personal stats:** only **O₂/atmosphere**, derived from local ship state (depowered/breached/fault sections are dangerous to *you* — traversal pressure). No hunger/thirst/sleep bars. Sanity stays **diegetic** (delivered through what you see/hear and the story), never a meter.

**Build approach:** vertical slices, **greybox-first** — prove a loop is fun with primitives + grid materials before committing any art. **Slice 1** = the core loop with two interconnected systems: **Reactor (power) → Life Support (O₂) → one Cryo Bay (souls)**, all plain C# + Soap, debug gauges, zero art. Full design specs live in `docs/superpowers/specs/`.

## Where things stand

**Read [docs/ship-design/HANDOFF.md](docs/ship-design/HANDOFF.md) first.** The ship's layout is being redesigned. The playable level (`SalvageRun`) is still on the old layout; the new layout exists as a walk-around scene (`ShipConcept`) awaiting review, and gameplay has not been ported to it. The handoff note has the agreed design, the deck plans and the open items. The game's vision is in [docs/GDD.md](docs/GDD.md).

The editor is driven with the **Unity CLI** (`unity --no-banner command ...` from the repo root); the MCP section below is older guidance.

## Working through Unity MCP

This project is intended to be driven through **MCP for Unity** (tools prefixed `mcp__UnityMCP__*`, plus the `unity-mcp-skill`). Prefer driving the editor through MCP over editing serialized assets by hand:

- **Read editor state via resources** (`editor_state`, `project_info`, `instances`, etc.) before mutating; **use tools** (`manage_gameobject`, `manage_scene`, `manage_asset`, `manage_material`, `execute_code`, etc.) for changes.
- **After creating/editing scripts, call `read_console`** to confirm compilation succeeded before using the new types. Poll `editor_state.is_compiling` to know when domain reload finishes.
- New scripts go under `Assets/` (paths relative to `Assets/`, forward slashes).
- New scenes should include a Camera and a Directional Light.

## Vendored frameworks (use these before rolling your own)

- **Obvious Soap** (`Assets/Obvious/`, asmdef `Obvious.Soap`) — ScriptableObject architecture for **decoupled data, events, and variables**. The primary cross-system communication channel: prefer Soap `ScriptableVariable`/`ScriptableEvent` assets over singletons or direct references. Docs: https://obvious-game.gitbook.io/soap.
- **ProBuilder** (`com.unity.probuilder`) — in-engine greyboxing; the main level-building tool until art lands. Use `manage_probuilder` over raw primitives for editable geometry.
- **Cinemachine** (`com.unity.cinemachine`, 3.x) — cameras.
- **DOTween Pro** (`Assets/Plugins/Demigiant/`) — tweening / UI & feedback juice.
- **Unity Input System** (`com.unity.inputsystem`) — use the new Input System, not legacy `Input`. Project actions: `Assets/InputSystem_Actions.inputactions`.
- **Scalable Grid Prototype Materials** (`Assets/Scalable Grid Prototype Materials/`) — greybox grid materials so scale reads clearly.

**Starter Assets – FirstPerson** is imported (deprecated upstream; used only for the greybox player — to be replaced by our own walk + 0-g controller).

## Assembly definitions

Game code lives under `Assets/_Project/<System>/`, **each system in its own asmdef**, root namespace TBD (placeholder `Ship.*` — e.g. `Ship.Systems`, `Ship.Player`). A new asmdef must explicitly reference what it uses (`Obvious.Soap`, `Unity.InputSystem`, sibling assemblies). Keep the dependency graph one-directional and honest. Vendored Soap carries its own asmdef.

Current assemblies: Ship.Systems (engine-free sim), Ship.Game (MonoBehaviour seams, quests, interaction), Ship.Game.Editor (inspector tooling), Ship.Player (0-g controller, suit air clock), Ship.Player.Editor (greybox kit for code-built scenes), Ship.Levels.Editor (level builders that combine Game and Player), plus an EditMode test asmdef for Systems, Game and Player.

## Coding guidelines

Patterns the project commits to — apply by default:

- **Logic in plain C#; MonoBehaviours are thin seams.** Put game logic in plain C# classes/structs with no scene dependency (the systems sim, the entropy/decay model, the fault spread) so it is unit-testable; MonoBehaviours just read input, compose those classes, and apply results. Data lives in ScriptableObjects — reference SO assets, don't instantiate them (except deliberate mutable runtime copies); an SO's asset reference is its identity.
- **Make illegal states unreachable through the API.** Unity's serializer hands you default/null/partial data, so you can't make states unrepresentable in the *type* — instead types own their invariants and expose no way to construct a bad one (a `ShipSystem` never desyncs its state; gauges clamp). Validate/normalize serialized data at the boundary (`OnValidate`, clamping, asserts). Take cheap type-level wins: enums over bool-pairs, value objects, newtype ids.
- **SOLID as defaults, not ceremony.** SRP (the logic-vs-seam split) and DIP (depend on interfaces / Soap event channels) are everyday. Add OCP/LSP swap-interfaces only when a real second case appears; don't pre-abstract.
- **Decoupling channel:** Soap `ScriptableEvent`/`ScriptableVariable` for cross-system or designer-facing wiring; plain C# events for in-process logic that must stay engine-free and testable.
- **No native discriminated unions** (Unity is ~C# 9). For closed runtime state with variant data, use a tagged `readonly struct` (private ctor + factory methods) in hot paths; use a `[SerializeReference]` closed class hierarchy for designer-authored, union-like data.

## Testing

The **Unity Test Framework** is installed. Run tests via the Test Runner window or through MCP with `mcp__UnityMCP__run_tests` (poll with `get_test_job`). Place EditMode/PlayMode tests in their own asmdef-scoped test folders. The plain-C# systems sim is the priority target for unit tests.

## Version control

Git with **Git LFS** ([.gitattributes](.gitattributes)) tracking binary assets (textures, audio, models, fonts, DLLs) and Unity smart-merge (`unityyamlmerge`) for YAML assets. [.gitignore](.gitignore) excludes generated folders (`Library/`, `Temp/`, `Logs/`, `UserSettings/`, `obj/`) and IDE/solution files (`*.csproj`, `*.sln`, `*.slnx`). **Do not commit the generated `.csproj`/`.slnx` files** — Unity regenerates them. Commit `.meta` files alongside every asset.
