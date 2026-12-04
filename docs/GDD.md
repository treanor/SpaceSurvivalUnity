# Colony Ship Survival — Game Design Document

> **Working title:** TBD · **Status:** living vision draft · **Last updated:** 2026-12-04 · **Engine:** Unity 6 (6000.6.11f1), URP · **Project:** `C:/Repos/SpaceSurvivalUnity`

This is the vision doc. It defines *what the game is* and the discipline that keeps it solo-buildable. Individual systems are built as vertical slices, each with its own spec → plan → implementation cycle (see §14).

---

## 1. High Concept

**You wake alone on a colony ship that has stopped dead in the dark — 6,000 sleepers aboard, the crew gone, and the only way home is to bring her back to life and get her moving again. Save as many as you can. You won't save them all.**

A first-person systems-survival game aboard a crippled generation ship, gone dark and adrift after an unknown disaster. The ship's wounded AI thaws you — an engineer among the 6,000 sleepers — to pull her back from the brink. You set out to reach the command crew, find them dead, and inherit command. Floating through dark, vacuum-choked decks in zero gravity, you restore power, life support, propulsion, and fabrication — tracing broken lines, patching holed compartments, and drawing on the colony's own cargo for the parts you need, racing the sleepers' borrowed time and a spreading fault — to **relight the engines, resume the voyage, and deliver as many of the 6,000 to the new world as you can.** *The game is how many.*

**In one line:** *Space Engineers'* rules meet *Hardspace: Shipbreaker's* hands-on feel, aboard a failing colony ship. A **job sim with tension** — one hand-built ship with a story, **not a sandbox**.

## 2. Design Pillars

1. **The ship is the world** — embodied, mostly in 0-g; a vast hulk you reclaim wedge by wedge, never all of it.
2. **Restore-and-reveal** — the AI's limited access and the ship's disarray gate everything; bringing systems online *is* the progression and *is* the story.
3. **Hands-on engineering** — the ship's systems are networks you can see and trace: ducts, conduits, valves, breakers, running through real compartments. Diagnose → patch, isolate, or reroute → test. A spreading fault as a moving threat. No combat.
4. **The supply chain, paid for by the colony** — parts come from scavenging the wreck and from the colony's own cargo, made into specific parts at story-gated machines. Every part you take is one the colony lands without. *(Leaning this way; see §15.)*
5. **Triage under scarcity** — 6,000 souls; *souls-saved* is the score, a spectrum not win/lose. You choose who lives.
6. **Isolation** — alone but for an AI voice; dread delivered diegetically, not through meters.

## 3. Premise & Opening

**Setting.** The colony ship *(name TBD)* was bound on a one-way voyage to a habitable world, carrying ~6,000 colonists in cryostasis, a small command crew, and the ship's AI. An **unknown disaster** — its cause hidden from you *and* the AI — has crippled her and **brought her to a dead stop**: power is out across most decks, whole sections are depressurized or sealed, artificial gravity is off, the engines are cold, and a spreading fault is loose in the systems.

**You.** *(Name/role TBD)* — a colonist with an engineering background, asleep among the 6,000. Not crew. Thawed because the ship needs hands it doesn't have.

**Who woke you — the AI.** Cryo is one of the few subsystems it can still touch (it can keep the sleepers frozen and revive one); nearly everything else is dark to it. So it wakes the most useful sleeper it can — you — and becomes your voice and guide. This doubles as the in-fiction reason the AI is so limited: it has *eyes and a voice but no hands and no reach*, which is exactly why it needs you.

**The opening — playable and diegetic, no cutscene.** You come to in a cryo bay in zero-g, the AI's voice your first contact. A short guided stretch teaches the core verbs — float/handhold movement, your O₂ clock, basic interaction — as the AI sends you toward the command deck to wake the officers who *should* be handling this. **The route is the tutorial:** a dark, partly-vacuum span of damaged ship that introduces traversal hazards and the restore-to-proceed loop in miniature. You reach command — and the crew are dead. *How* they died is the thread you pull for the rest of the game. With no one above you, the AI formally hands you command. **That hand-off is the true start:** from here the AI sets objectives and you bring the ship back. *(Why diegetic, not cinematic: the whole game's power is being there, alone. Cutting to a movie breaks it.)*

## 4. The Ship — making ~50 decks feel huge without building 50

**Form.** A **central keel / transit spine** running the ship's length, with **decks stacked along it** and **modules branching off** (cryo banks, hydroponics, engineering, medical, fabrication, command…). "~50 decks" is the *felt* verticality of that spine. Gravity is **off ship-wide** since the disaster — **0-g is the baseline everywhere** — and returns **per section** as you restore it, via **grav-plating** (not a spinning ring: cheaper to build, and it lets gravity come back as a granular reward).

**Three tiers of space — this is how it stays solo-buildable:**
- **Hero zones (hand-built, ~6–10):** cryo bay, command, reactor/engineering, life support, hydroponics, fabrication, medical, bridge, the drive. Where the main jobs live.
- **Connective tissue (modular kit):** corridors, junctions, shafts, crawlspaces — one reusable kit, recombined to link hero zones and sell distance.
- **Side spaces (optional, built from the same kit):** crew quarters, labs, storerooms, small cargo bays off the main route. A few per section, not a ship's worth. See *Exploration* below.
- **Felt-but-unbuilt (set dressing):** the other ~40 decks — seen through windows, across vacuum gaps, down dead lift shafts, on the AI's deck map, named in objectives and logs — but never entered. **This is where "50 decks" actually lives:** silhouette, signage, reference.

**The disarray *is* the gate.** Every space you can't reach has an in-world reason — no power, hull breach/vacuum, collapse, emergency bulkheads, fault infestation, AI-lock. You never hit an invisible wall; you hit a **dead lift** or a **vacuum-choked hall**, and *that obstacle is the reason you'll come back* once you've restored what clears it.

**Restore-and-reveal = the map physically opening.** Progression *is* the navigable footprint growing: restore a deck's power → its lift runs → a new hero zone opens; repressurize a corridor → a shortcut appears; the AI's map fills in as it regains sensors. The ship feels vast because you spend the whole game reaching *more* of it — never all of it. *(Mechanically this is slice-2's zone graph scaled up: a graph of gated routes, the AI walking you along whatever's currently open.)*

**Home base: the bridge.** You end the opening there and the AI has just made you captain; it is the one place the story says is yours. Nothing is built by the player. It is where you **breathe and resupply** (the first reliable air, suit refill), **see the ship** (a schematic table showing what is sealed, powered, and broken, filling in as the AI regains sensors — also the main way the player reads the networks, §8), **take jobs** (the AI's list of what is wrong and what it is costing in sleepers), **keep and improve your kit** (parts storage, a bench for tool and suit upgrades), **see the score** (sleepers still alive), and **save**. It starts dark and half-dead and visibly comes back as the ship does, so the base itself shows your progress. **Outposts:** each restored section gains a small safe pocket with air and a locker, so the game is not a commute from the bridge.

**Exploration — a small part of the game, on purpose.** There is a whole ship here and some of it should be yours to poke into. Side spaces are **optional**, and **getting in is the puzzle**: some need a tool you don't have yet, some need air or power brought to them, some open only from outside. They pay out in **spare parts, tool and suit upgrades, shortcuts, and the crew's story** told through what they left behind. Your air clock makes every detour a gamble. Exploring also serves the engineering: it is how you find the alternate route for a line, or the part you need without touching colony cargo. **Scope guard:** every side space costs build time, so budget a few per section.

**Build discipline.** One modular kit for tissue + a few bespoke hero spaces; greybox first, art last. We never owe the player a finished Deck 27 — only a *believable dead* Deck 27 they can see but not reach.

## 5. The Ship AI

**Role — the AI *is* the campaign.** It's your only voice, your guide, your gatekeeper, and the engine of structure:

> *limited access → you restore a system → it regains sensors/control there → it assesses what it can now see → it opens the next objective.*

That's the campaign skeleton — what keeps a 50-deck derelict from being 50 decks of confusion.

**What it can and can't do.** Eyes and a voice; no hands, almost no reach. It can still run **cryo** and talk to you, but the disaster locked it out of nearly everything else. It *can't* fix the ship — **you're its hands.** As you restore power and data links, its map fills in, its sensors return, and it can do more (diagnose remotely, open doors, run a fabricator you've powered). **Its capability growing is a second progression track running alongside the ship's.**

**Character.** Calm, capable, genuinely trying to save the colony — but **mission-first**, bound by directives that value the 6,000 as a *mission* over any individual. Not a buddy, not a villain. When triage comes, it's the cold utilitarian voice — *"Reroute power from Cryo Bay C; its occupants are already lost"* — and **you** decide whether to agree. That friction between its arithmetic and your humanity is the emotional spine of the souls-saved pillar.

**Arc — earned ambiguity, not a twist.** The AI is honestly trying to help and *doesn't fully know what happened either* (it was locked out when the disaster hit). The unease comes from its directives sometimes overriding your wishes — not a secret evil. The real mystery stays *what happened to the ship and crew*, which **you** uncover. It stays a companion you lean on even as you chafe against it; the darkness comes from what you discover, never an evil-AI gotcha.

## 6. Movement & Traversal

**0-g is the baseline** — gravity's off ship-wide, so weightlessness is the signature feel.

**Core model: handhold push-off + a limited suit thruster.**
- **Primary — grab-and-push:** push off surfaces, grab rails/handholds/edges, drift across open volumes. Tactile, readable, physical — and tense, because a bad push sends you drifting.
- **Backup — a small suit thruster** with limited charge, for crossing gaps, correcting drift, and EVA. Limited fuel keeps it from becoming free-flight, and keeps the tension.
- **Comfort:** slight velocity damping, a consistent visual "up" via lighting/signage, optional vignette — first-person 0-g needs these or it's nauseating.

**Air is the clock.** Most of the ship is vacuum or depressurized, so your **suit O₂ is a hard timer** out there. You push from one breathable pocket to the next, refill at O₂ sources, and a long crossing becomes a held breath. Your air is, literally, a readout of how much ship you've reclaimed.

**EVA is just 0-g in vacuum.** Going hull-side to bypass a collapsed shaft or reach a sealed bay uses the *same* movement — now with no air, a tether, and the void as backdrop. No separate system; same verbs, higher stakes. *(Fully plausible because the ship is stopped — §3.)*

**Tethers & recovery.** A reelable tether for EVA and risky crossings — anchor, drift out, reel back if you misjudge. Safety net and tension dial in one.

**Restoring gravity flips the mode.** Restore a section's grav-plating and it gets a local "down" — you **walk** (the grounded controller we already have). The game runs **two movement modes — 0-g float (to build) and grounded walk (have)** — switching at section thresholds. Reclaiming gravity is a felt reward.

**Navigation is the puzzle.** Blocked routes, dead lifts, vacuum gaps, fault-infested halls — getting *to* the repair is half the game. 0-g lets you bypass; the AI points the way; the open footprint grows as you restore.

## 7. Core Loop

**The nested loops:**
- **Micro (minutes) — one job:** AI flags a symptom (*"Deck 4 aft has no air"*) → navigate to it (0-g, gated, air-clock) → **trace the line** to find what's actually wrong → **choose the fix** (patch it, isolate it, reroute around it, run a temporary line) → **get the part** → **do the work by hand, with tools** → test it and watch the section come back.
- **Meso (a session) — restore a system/section:** several repairs + a power/parts dependency chain bring a whole system or deck back, **unlocking** the next area, capability, or AI sensor.
- **Macro (the campaign) — bring the ship back and get her moving** (the three-act arc, §10).

**The supply chain (where factory-lite lives):**

> *scavenge raw materials → fabricate the specific part → install it → restore the thing that opens the next area.*

- **Scavenge:** strip materials and loose components from the dead ship — wrecked panels, cells, caches. Carried in a **limited inventory**, so you plan trips.
- **Colony cargo:** the holds carry everything needed to found a colony. It is the richest source of parts aboard, and **every item you take is one the colony lands without.** Reaching it is an engineering job in itself: the holds are unpowered, airless, sealed, or only reachable from outside. *(Leaning this way; see §15.)*
- **Fabricate:** a few **story-gated machines** (Fabricator, Chem Synth, Electronics bench) turn raw materials into **specific named parts**. **They run on power** — so fabrication competes with life support for the grid, and a brownout stalls a build. Unlocking and powering each machine is a progression beat.
- **Install:** parts **gate** repairs — you need the *right part in hand*; diagnosis (your tools + the AI) tells you which.

**A stock of damage, not a treadmill.** The disaster left a large, fixed amount of damage to work through, and a fixed section stays fixed. New damage arrives as **events with a visible cause** — the spreading fault reaching somewhere, a decompression, your own mistake — never as wear on a timer. *(Constant random breakage was considered and dropped: good on paper, annoying in play.)* The pressure is the sleepers in broken sections, who are on borrowed time until you get there.

**Repair depth: the work is the game.** This reverses the earlier "keep the fix simple" rule. The depth is doing what an engineer would do: following a duct to the break, deciding whether to patch or bypass, closing the right valve before opening a line, sealing a room before pressurising it. Carelessness with pressure and power is punished. **Scope guard:** no free cutting and no destructible-everything. Damage is hand-placed — damage points, panels, and line segments you patch, replace, or reconnect — and each section should pose a different *kind* of problem.

**Already proven:** the systems model (power → life support → cryo), the spreading fault, 0-g movement on the air clock, and scavenge → fabricate → install. **Not yet proven:** the hands-on repair work itself.

## 8. Ship Systems & Survival

**The ship is one interconnected machine** — systems feed each other, so failures cascade and every fix has knock-ons.

**Core systems & what they feed:**
- **Reactor / Power** — the root; feeds everything. The grid is the scarce resource you're always budgeting. Must reach *full output* to support a restart.
- **Thermal / Cooling** — keeps the reactor from overheating *and* the cryo banks cold. Too little cooling kills both the reactor and the sleepers.
- **Life Support** — O₂ / atmosphere / temperature for breathable zones and cryo.
- **Cryo** — the 6,000 pods. The stakes. Needs power + cooling + atmosphere; lose any and souls start dying.
- **Hull / Pressurization** — what's vacuum vs. breathable; sealing breaches + life support reopens air-safe routes.
- **Comms / Sensors** — the **AI's reach** (its capability track, §5).
- **Grav-plating** — per-section gravity (movement reward, §6).
- **Propulsion / Drive** — the engines that stopped. Restoring them to relaunch is the campaign's climax (§10).
- **Hydroponics / Water** — food/water for the colony's *arrival*, and plants double as atmosphere scrubbing. **Not** a personal hunger chore.
- **Fabrication** — the factory-lite machines; power-hungry (§7).

**Dependency web (sketch):** Reactor → (Life Support, Cooling, Grav, Comms, Fabrication, Cryo, Drive); Cooling → (Reactor, Cryo); Life Support + Hull → breathable zones; Cryo souls ← Power + Cooling + Atmosphere; Comms → AI reach; Drive ← full Reactor output. Restore upstream to enable downstream; a brownout ripples everywhere.

**Personal survival = a readout of the ship's, not a second economy.** The **only** personal meter is **O₂** (your suit clock in dead zones, §6). **No** hunger/thirst/sleep/sanity bars — your air and food come *from* the ship, so the survival you manage *is* the ship's. Sanity/dread stays **diegetic**.

**Ongoing pressure:** the damage not yet fixed, the sleepers it endangers, and the **spreading fault** (slice 2). Not timer-based wear (§7).

**Simulation: rules you can see and predict.** Air, power, and coolant are **networks**: a source, lines through real compartments, junctions (valves, breakers), and the rooms they serve. A room holds air only if it is sealed; a line delivers only if it is connected; a consumer runs only if the grid can feed it. A reroute through a smaller line carries less, so something else goes short — that is where triage comes from, without invented rules. The player should always be able to answer *why* by following the line. Favour legible yes/no rules over finely balanced numbers; **not** a fluid/thermodynamics sim.

## 9. Stakes & Scoring

**The score is souls.** ~6,000 colonists in cryo; how many reach the new world alive is the only number that matters. It's a **spectrum, not pass/fail** — every run lands between "total loss" and "almost everyone," and *almost everyone* is the ceiling. **You will not save them all.** The game is *how many*.

**Losses are permanent and chunky.** Souls sit in **cryo bays of N pods** (slice-1's model). When a bay fails — power lost, cooling gone, atmosphere breached, fault overrun — those souls are **gone for good.** That irreversibility is what gives triage its weight.

**Triage is the hard choice.** When power or time can't cover everything, you pick which bay lives — the AI is the cold arithmetic in your ear while **you** decide. The drama isn't a fail screen; it's the running tally of who you couldn't reach in time.

**Player death — diegetic and on-theme.** You're one of the 6,000. If you die, the AI **thaws another sleeper to continue** — ship progress persists, but **that's one more colonist spent**, subtracted from the very number you're protecting (possibly an escalating cost). Death isn't a reload; it's a *cost paid in souls*, wiring your own survival straight into the score.

**Win / lose shape.** A finite campaign: bring the ship back and **get her moving again with as many souls as possible.** Relaunch is the finish line; arrival is the epilogue (the rest of the voyage narrated, survivors tallied). "Lose" is the floor of the spectrum (colony dead, or the sleepers spent to nothing). "Win" is relaunch with souls aboard; *how many* is your grade.

## 10. Progression & Unlocks

**Five tracks advance in parallel — no XP, no skill tree, all diegetic:**
1. **Ship systems online** — power → cooling → life support → comms → grav → fabrication → propulsion. Each restored system is a permanent gain *and* the prerequisite for the next.
2. **The map / footprint** — restoring systems opens areas. The navigable ship grows; the headline progression.
3. **The AI's reach** — restoring comms/sensors expands what it can see and do.
4. **Your kit** — suit and tools improve (bigger O₂ reserve, better thruster, cutting torch, salvage tool). **Mostly fabricated**, some **scavenged**. Each tool unlocks new traversal or repairs.
5. **The truth** — what happened, revealed through logs, the AI's returning data, and what you find (earned ambiguity, §5).

**Gating = readable dependency chains.** Everything's locked behind an in-world prerequisite: *to reach Deck 31 you need the lift → the lift needs power → the breaker needs a part → the part needs the Fabricator → the Fabricator needs power + materials.* Progression is untangling these; the AI points you at the next link.

**The three-act arc:**
1. **Stabilize** — stop the bleeding: power, cooling, life support; keep the cryo bays alive. (Desperate, dark, 0-g, the AI half-blind.)
2. **Restore** — bring back what a restart needs: reactor to full output, the drive, navigation, hull integrity. (Momentum: systems return, gravity comes back to sections, the AI sees more, the mystery deepens, the fault keeps pressing.)
3. **Relaunch** — relight the engines and resume the voyage. The climax (likely a final triage/decision); an epilogue tallies who survives the rest of the trip.

**The clock — soft, not a stopwatch.** With no ETA until you're moving, the pressure is **attrition in the dark**: souls trickle away the longer sections stay broken, so dawdling *costs* — but you can't fail by idling a few minutes. Faster restoration = more saved.

## 11. Threats & Tension

**No combat, no enemies.** The antagonist is the dying ship. Danger is **environmental and systemic** — nothing to fight, only conditions to survive, contain, and outrun.

**The threat layers:**
- **The spreading fault (signature hazard, slice 2).** A creeping systems fault that propagates conduit-to-conduit, zone-to-zone — degrading what it touches and dangerous to be near (the exposure mechanic). You contain and outrun it; you never "kill" it. It *presents* as a technical cascade — but **its origin is the central mystery** (grounded presentation, uncanny source): it spreads *against* power flow, reaches *toward* the living, started with no trigger, isn't in the AI's fault library, and is worst where the crew died. The game never shows a cause; you and the AI keep rationalizing it. *(Tweakable as we go.)*
- **The environment.** Vacuum (your O₂ clock), extreme cold, heat & fire (pressurized zones), radiation (a breached core), live electrical faults, and **0-g physical hazards** — drifting debris, structural collapse, explosive decompression.
- **The ship's own decline.** Cascading failures, brownouts, a reactor edging toward meltdown — the consequences of damage not yet fixed, and of your own mistakes.
- **Traversal jeopardy.** Running out of air mid-crossing, a mis-thrust into a hazard, a tether you must trust, getting stranded where the AI can't reach you.

**Tension without combat** comes from **time, scarcity, irreversibility, and isolation.** The horror is that the ship is trying to die and take 6,000 people with it — and you can only be in one place at once.

## 12. Tone, Setting & References

**Tone — atmospheric dread, not a horror game.** Lonely, melancholy, quietly tense, occasionally awed by the scale and the void. The register is **competence under catastrophe**: an engineer solving problems in the dark, where the fear comes from *time, scarcity, isolation, and the uncanny* — never from things jumping out.

**Setting / aesthetic — used-future, industrial, cathedral-scale.** A **utilitarian generation ark** — riveted, patched, lived-in, now dark, frozen, adrift. Cryo bays are vast cathedrals of pods; engineering is grease and conduit; crew quarters hold the small human debris of interrupted lives. The power is the contrast — intimate human detail against a cold dead hulk the size of a city. (Used-future also hides modularity under grime, so it's far more buildable than pristine sci-fi.)

**Audio is half the game.** The ship's groan and tick, the hum of a system you just brought back, distant alarms, the AI's measured voice — and the dead silence of vacuum.

**Touchstones:** *Space Engineers* (the rules — sealed rooms hold air, lines must connect, power has a budget, repairs need parts — without the free building); *SOMA* (closest — grounded dread, ambiguous machine mind, ideas over jump-scares); *Hardspace: Shipbreaker* (the feel — 0-g, hands-on tool work, careful procedure; it takes ships apart, this puts one back together); *Alien: Isolation* minus the alien (used-future derelict, tension from dark and systems); *Tacoma* (a station told through its absent crew); *The Martian* (the competence fantasy); *Aniara* (the melancholy of a ship adrift).

**Emotional throughline:** competence and care against entropy and the dark — one person trying to carry 6,000 sleepers home, knowing the number won't be all of them.

## 13. Scope Discipline — how we stay solo-buildable

The guardrails, in one place. Every "big" feeling is achieved by **gating, atmosphere, and reuse — not content volume.**

- **Felt-not-built ship (§4):** ~6–10 hand-built hero zones + a modular kit for tissue and a few optional side spaces per section + ~40 decks as unenterable set dressing. We never build a deck we can't justify the player reaching.
- **Restore-and-reveal as content management:** the navigable footprint grows slowly and is always gated by an in-world reason, so we only ever expose what we've built.
- **No combat:** the single biggest scope saver — no weapons, enemies, AI opponents, or balancing.
- **One personal stat (O₂):** survival is a readout of the ship's state, not a second economy of bars to babysit.
- **Factory-lite, not a factory game:** a few fixed machines making named parts; no automation, logistics, or throughput.
- **Not a sandbox:** one hand-built ship. No free building, no free cutting; damage and repairs are authored (§7).
- **Reuse what fits of the proven core:** the reactor, thermal, cryo, and fault models carry over. Air and power distribution move from "one number per zone" to networks (§8), which is a rebuild of those two parts.
- **Two movement modes, both built in greybox:** grounded walking (Starter Assets FP) and the 0-g float controller.
- **The AI buys structure cheaply:** a voice + a state machine solves navigation, pacing, and "what do I do next" across a huge ship — far cheaper than environmental wayfinding for 50 decks.
- **Greybox geometry is cheap; designed jobs and art are not.** Layout is generated by code-built scene builders, so the whole ship can be blocked out and iterated quickly. What stays expensive: designing what is broken in each space and how it is fixed, tool feel, playtesting, and eventually art. Budget those, not rooms.
- **Greybox-first, art/audio/diegetic-UI last:** prove the loop in boxes with a debug HUD; commit to art only after the feel is right.
- **Vertical slices:** every mechanic is proven cheap before it gets breadth (§14).

## 14. Roadmap

The game is built as **vertical slices** — each a thin, real, *kept* layer that the next widens. Each gets its own brainstorm → spec → plan → build cycle.

**Done:**
- **Slice 1 — Systems loop:** reactor → power → life support → O₂ → cryo souls, hold-to-repair, debug HUD. Engine-free `Ship.Systems` model, unit-tested.
- **Slice 2 — The spreading fault:** spreads across a zone graph, degrades systems, endangers the cryo room, dangerous to stand in. Simulated and tested; **not yet in the playable level.**
- **Cooling/thermal, reactor and atmosphere models; the AI's quest runner; inventory, pickup, fabricate, install.**
- **0-g movement + suit O₂ clock** — push-off, grab, limited thruster.
- **One playable greybox level (`SalvageRun`)** — a ship-interior section where air and light return compartment by compartment as you restore the reactor and life support. The repair itself is still a stand-in ("carry part to box, press a button").

**Planned (rough order — each a future slice, sequence subject to change):**
- **The opening sequence** — wake → cross to the bridge → the command crew's pods destroyed → the AI promotes you. Small, and it gives everything after it a reason.
- **One network, one tool, one break** — the test of the hands-on direction: a traceable air line in the existing level with one break and two ways to fix it. If tracing and fixing is fun here, widen it; if not, rethink before rebuilding the sim.
- **Sealed rooms + hull patching** — a room holds air only if sealed.
- **Power as a network** — conduits, breakers, a budget.
- **The bridge as home base** — schematic table, job list, storage, bench, save; then outposts in restored sections.
- **Side spaces** — the first few optional compartments, to test whether exploring pays off.
- **Colony cargo** — holds as an access problem and a cost.
- **EVA** — the hull as the way round a blown passage + tethers.
- **Triage** — multiple cryo bays; the souls-saved choices.
- **Navigation & gating** — locked routes, restore-to-open, the map filling in.
- **Gravity restore** — per-section grav-plating; the 0-g ↔ grounded mode switch.
- **Player death = sleeper-replacement** — death as a soul-cost.
- **Relaunch climax + scoring/epilogue** — the three-act payoff.
- **Diegetic UI, art pass, audio** — once the loops are proven.

*Next recommended slice:* **the opening sequence**, then **one network, one tool, one break**.

## 15. Open Questions

- **Colony cargo as the main source of parts** — leaning yes, not committed. If yes: what makes getting at it a challenge rather than "open a box"?
- **The tool set** — which few tools carry the hands-on work (patch/weld, cut, connect a line, a tracer/scanner)? Tool feel is the hard, slow part of this direction and nothing is built yet.
- **How the player reads a network** — visible colour-coded runs in the world, a schematic at consoles, or both.
- **How much new damage happens during play** — the fault and player mistakes only, or scripted events too.
- **How much of the current sim survives** — see §13.
- **A maintenance pod** — a small craft for EVA that acts as a mobile base on the hull. Appealing, but a second vehicle to build; parked.
