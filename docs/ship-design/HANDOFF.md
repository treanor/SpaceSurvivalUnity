# Ship redesign: where things stand

Written 2026-12-06 as a handoff. Read this before working on the ship's layout or the level.

## Two scenes, two ships

| Scene | What it is | Built by |
|---|---|---|
| `Assets/_Project/Scenes/SalvageRun.unity` | The playable level, on the **old** ship layout. Has the opening sequence, the salvage quests, wayfinding and the air clock. | `SalvageRunSceneBuilder` (menu: Ship) |
| `Assets/_Project/Scenes/ShipConcept.unity` | A walk-around of the **new** ship layout. No gameplay, gravity on, unlimited air. Not in build settings. | `ShipConceptSceneBuilder` (menu: Ship ▸ Build Ship Concept Scene) |

Both scenes are generated. The builders are the source of truth: change the builder and rebuild, don't hand-edit the scene.

## Why the ship was redesigned

Playing the old level raised two objections: air "pockets" in a vacuum corridor felt wrong, and the layout was one straight keel corridor with rooms hung off it, which doesn't read as a ship anyone would build. Later attempts were rejected as "slapping boxes together" and for having a hull padded bigger than its contents.

The agreed approach, taken from how real ships are laid out (reference: an aircraft-carrier cutaway):

1. **Mission spaces first.** Sleeper bays, cargo holds and the lander hangar get the best positions and set the ship's size.
2. **Rooms sized by use.** Cabins are small, hydroponics are long halls, switchgear is narrow. No uniform grid of cells.
3. **Heavy and dangerous aft.** Drive and reactor sit behind an open spine, with propellant and radiators between them and the people.
4. **Protective layers.** Sleepers in the middle, water round them (water, not propellant), passages, support rooms, tanks in the skin.
5. **No single point of failure.** A passage port and starboard, stairs at each bulkhead, more than one way through every section.
6. **Hull last, no padding.** The hull is drawn round the contents. Space that isn't a room is a tank or machine the player never enters; it only has to look like something is there.

## The agreed design

- **Crew and sleepers:** 40 waking crew, 6,000 sleepers in four sealed bays of 1,500.
- **Size:** about 650 m. Forward hull 80 m wide, 40 m tall, 332 m long.
- **Decks:** numbered 1 (top) to 7, 5 m apart. Deck 4 is the main deck, and the tram runs along its centreline. Cargo and cryo use decks 1–7, habitat and command 3–5, the aft hull 3–7. The bridge is an island on the roof.
- **Sections, stern to bow:** drive, engineering, spine (open truss with radiators and propellant tanks), cargo and landers, cryo core, habitat, command.
- **Sleeper bays:** each three decks tall with galleries. A and B above the main deck, C and D below; revival, medical and the cryo plant are on the main deck between them.

Drawings in this folder:

- `ship_cutaway.png` — first cutaway, superseded (nine decks, too big). Kept for the idea.
- `deck_plans_1.png`, `deck_plans_2.png` — the plans the scene was built from (`.svg` sources alongside).
- `built_outside.png`, `built_sleeper_bay.png` — the scene as built.

## How the built scene differs from the plans

- Sleeper bays came out 51 × 27 × 14 m; the water jacket and bay ends moved so doors and stairs line up.
- Holds fill the width of the cargo section. The ways past them are beside the tram, along the hangar deck (deck 2), or the service trunk (deck 5).
- Stairs are ramps, in switchback pairs either side of a passage.
- Main life support is two decks tall and entered from deck 5 only.
- Outboard rooms on decks 1, 6 and 7 of the cryo core are generic tanks and stores.

## Open items

- **Not yet reviewed by the user.** The new scene was built and smoke-tested (about twenty routes walked in play mode) but the user has not given feedback on it.
- No railings on gantries or galleries; you can walk off the edge.
- The forward hull is still a plain block from outside.
- Whether the holds should give up 3 m each side for outer passages.
- Crawlways are entered from deck 5 passages; there are no floor hatches (a walking player can't climb out of one yet).
- The suit panel says "VACUUM" in the walk-around scene.
- **Gameplay has not been ported.** The opening sequence, quests, wayfinding routes and air all still live on the old ship in `SalvageRun`. Moving them to the new layout is the next large job, once the layout is approved.
- Air: the old level's air pockets are to be replaced (air stations short-term, sealed sections long-term).
- Wayfinding: the HUD marker and location line are placeholders. The user wants guide lights and signs long-term.

## Working notes

- Drive the editor with the Unity CLI from the repo root (`unity --no-banner command <name> --result-only`), not MCP. `eval` has a 5 s main-thread limit, so a scene build may report a timeout and still finish; check the builder's `BuildStamp`.
- Each builder writes a `Report` string (overlap check, and for the concept scene a check that every room is inside the hull).
- In the concept builder, rooms are given by their outline on the plan (`P(...)`): neighbours share a line, and walls sit on the lines.
- Don't add scenes without asking. Don't commit or push unless asked.
