# Reactor & Life Support — Real Models — Design

> **Status:** approved design · **Date:** 2026-06-21 · **Systems #1 and #3**, brought up to the cooling standard (own model class + behavior + tests + tuning). Two sub-projects in one spec; **Reactor first**, then Life Support (each gets its own implementation plan).

## 1. Why

Reactor and Life Support currently function only as generic `ShipSystem` stubs (`output = maxOutput × condition`) wired by hand in `ShipSimulation`. Cooling set the bar: a dedicated engine-free model with real behavior, its own SO tuning, and unit tests. This brings the two core systems up to that bar so the power→O₂→souls chain is made of real systems, not numbers.

Both follow the cooling pattern: **engine-free model + opt-in integration into `ShipSimulation` (off by default so existing behavior and the 48 EditMode tests are untouched) + SO tuning + host/bench surfacing.**

---

## 2. Reactor (sub-project A — build first)

### 2.1 Identity
Beyond "produce power," the reactor gets two things the generic stub lacks:

1. **Output setpoint** — the player dials how hard to run it, `idleFloor..1` (fraction of max). Higher setpoint = more power produced *and* more heat generated (it feeds the existing `ThermalModel.reactorOutput`). This is the **power-vs-heat tension**: crank it for more power to run cooling/life-support/(later) fabrication/drive, but heat climbs and cooling must keep up or the throttle bites. Default setpoint = 1.0 (preserves today's always-full behavior).
2. **Meltdown** — completes the overheat stakes deferred from cooling. When `ReactorTemp` stays at/above `meltdownTemp` for `meltdownSeconds`, the reactor **melts down**: it trips offline (`Condition → 0`). No special soul-kill needed — losing the reactor cascades through the whole web (no power → no cooling → no O₂ → cryo dies), which *is* the catastrophe, emergently.

Condition/repair still apply: a damaged reactor caps achievable output (`UngatedOutput = maxOutput × condition`), and the setpoint scales that.

### 2.2 `ReactorModel` (engine-free)
- State: `float OutputSetpoint {get;set}` (clamped `[idleFloor, 1]`, default 1), `float MeltdownProgress {get}` (`[0..1]`), `bool IsCritical {get}` (temp ≥ meltdownTemp this tick), `bool HasMeltedDown {get}`.
- Ctor tuning: `idleFloor`, `meltdownTemp`, `meltdownSeconds`.
- `void Tick(float reactorTemp, float dt)`: if `reactorTemp >= meltdownTemp` accrue a meltdown timer (→ `HasMeltedDown` at `meltdownSeconds`, `MeltdownProgress = timer/meltdownSeconds`); else reset the timer. Idempotent once `HasMeltedDown`.

### 2.3 Integration into `ShipSimulation` (opt-in: `reactorModel = null` → today's behavior)
In `Tick`, gated on `_reactorModel != null`:
- `demandedOutput = Reactor.UngatedOutput × _reactorModel.OutputSetpoint` (when null, setpoint is effectively 1).
- `effectiveReactorOutput = demandedOutput × throttle` (existing `ThermalModel` throttle still applies on top).
- After `_thermal.Tick(...)` updates `ReactorTemp`: `_reactorModel.Tick(ReactorTemp, dt)`; if `HasMeltedDown` and reactor not already tripped → `Reactor.Trip()`.
- Readouts: `OutputSetpoint {get;set}` pass-through, `MeltdownProgress`, `HasMeltedDown`, `HasReactorModel`.

With `reactorModel == null`: `demandedOutput = Reactor.UngatedOutput × 1`, no meltdown — byte-for-byte identical to today.

### 2.4 SO + host + bench
- **`ReactorDefinition`** SO: `idleFloor`, `meltdownTemp`, `meltdownSeconds`.
- Host: `enableReactorModel` toggle + `reactorDef`; construct `ReactorModel` and pass it in; pass-throughs.
- Bench: an **output setpoint** control (`- / +` to set `OutputSetpoint`), a **meltdown progress** readout, and a `MELTDOWN` flag. Watch: dial the setpoint up → reactor temp climbs (via cooling) → throttle, then meltdown if cooling can't hold.

### 2.5 Reactor tests (engine-free, priority)
`ReactorModel`: meltdown timer accrues only at/above `meltdownTemp`, fires at `meltdownSeconds`, resets when temp drops; `OutputSetpoint` clamps to `[idleFloor,1]`. `ShipSimulation`: higher setpoint → more `Power` *and* more heat (higher `ReactorTemp` after ticks) than a low setpoint; sustained overheat → `HasMeltedDown` and `Power == 0` (reactor tripped); a no-reactor-model baseline proving `Power` unchanged.

---

## 3. Life Support — `AtmosphereModel` (sub-project B — build after Reactor)

### 3.1 Identity — per-zone, two-gas, buffered, contended
Life Support stops being a single O₂ number and becomes a real atmosphere:

- **Per-zone air (reuses the existing zone graph):** each managed zone tracks **O₂** and **CO₂** levels (`[0..1]`), each buffered by the zone's air volume so they move **gradually** (a slow clock, not an instant cliff).
- **Two jobs:** Life Support (the powered `ShipSystem`, on the shared grid) both **generates O₂** and **scrubs CO₂**. A zone is **breathable** ⇔ `O₂ ≥ o2Threshold` **and** `CO₂ ≤ co2ToxicThreshold`. Lose Life Support → O₂ falls *and* CO₂ rises (two-sided failure).
- **Contended distribution (the cooling-style decision):** when output can't keep every zone breathable, the player picks which zones to **maintain**; maintained zones split the output, unmaintained zones go foul. Keep cryo + your work area alive, let dead sections rot.
- **Emergency O₂ reserve:** a tappable tank to flood one zone fast when caught short; refills slowly while Life Support produces output.

### 3.2 `AtmosphereModel` (engine-free)
- Constructed over a set of zones (from `ShipMap.AllZones` or a passed list).
- State per zone: `float O2(zone)`, `float CO2(zone)`, `bool Maintain(zone) {get;set}` (player toggle), `bool Breathable(zone) {get}`. Plus `float O2Reserve` (`[0..1]`).
- Ctor tuning: `o2GenPerOutput`, `scrubPerOutput`, `o2ConsumptionPerZone`, `co2ProductionPerZone`, `o2Threshold`, `co2ToxicThreshold`, `reserveRefillRate`, `reserveFloodAmount`.
- `void Tick(float lifeSupportOutput, float dt)`: split output equally across maintained zones; per zone update `O2 += (share·o2GenPerOutput − o2ConsumptionPerZone)·dt`, `CO2 += (co2ProductionPerZone − share·scrubPerOutput)·dt`, both clamped; refill `O2Reserve` slowly while output flows.
- `void FloodZone(ZoneId zone)`: dump `reserveFloodAmount` from `O2Reserve` into that zone's O₂.

### 3.3 Integration into `ShipSimulation` (opt-in: `atmosphere = null` → today's single-`Oxygen` path)
- When configured: `lifeSupportOutput = LifeSupport.UngatedOutput × powerSatisfaction` feeds `atmosphere.Tick(...)` instead of the single-`Oxygen` update. The legacy `Oxygen` property mirrors the **cryo zone's** O₂ for back-compat readers.
- **Cryo** now depends on its zone's **breathability** (low O₂ **or** high CO₂) rather than the global `Oxygen`: the sim passes "cryo zone not breathable" into `CryoBay.Tick`'s starve trigger (overheating + fault paths unchanged).
- Readouts: `O2(zone)`, `CO2(zone)`, `Breathable(zone)`, `Maintain(zone){get;set}`, `O2Reserve`, `HasAtmosphere`.
- With `atmosphere == null`: the existing `Oxygen += (production − consumption)·dt` path and cryo O₂-starve path run exactly as today.

### 3.4 SO + host + bench
- **`AtmosphereDefinition`** SO: the ctor tuning fields above + the list of managed zones.
- Host: `enableAtmosphere` toggle + `atmosphereDef`; construct `AtmosphereModel`; pass-throughs.
- Bench: per-zone **O₂ / CO₂** gauges + **breathable** flag + a **Maintain** toggle per zone, an **O₂ reserve** readout + a **Flood** button per zone.

### 3.5 Life Support tests (engine-free, priority)
`AtmosphereModel`: O₂ rises with output and falls with consumption; CO₂ rises without scrub and falls with it; a zone is breathable only when both gates pass; unmaintained zones degrade while maintained ones hold; splitting output across N maintained zones gives each `1/N`; `FloodZone` raises a zone's O₂ and drains the reserve; reserve refills while output flows. `ShipSimulation`: cryo dies when its zone goes un-breathable via **high CO₂ at healthy O₂** (proving the new path); a no-atmosphere baseline proving the old `Oxygen` path is unchanged.

---

## 4. Build order & scope
1. **Reactor** (moderate) — fewer ripples; pairs immediately with the cooling already built. Its own plan, built/reviewed/merged first.
2. **Life Support / Atmosphere** (large — reworks the single-`Oxygen` path into per-zone atmosphere; the biggest model yet). Its own plan after Reactor.

Both opt-in/off-by-default; the 48 existing EditMode tests stay green; each adds its model + integration + a no-model baseline test.

## 5. Out-of-scope / future hooks
- **Hull** later adds a per-zone "breached → venting" input to `AtmosphereModel` (no redesign — it's already per-zone).
- **Hydroponics** later boosts CO₂ scrubbing / O₂ generation (plants as atmosphere processing).
- Meltdown as an explicit campaign-ending / mass-casualty event (beyond the emergent power-loss cascade) lands with the scoring/relaunch system.
- Reactor fuel / startup sequence: deliberately omitted (YAGNI).
