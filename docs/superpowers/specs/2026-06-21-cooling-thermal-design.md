# Thermal / Cooling — Design

> **Status:** approved design · **Date:** 2026-06-21 · **System #2 of the ship sim.** Builds on the engine-free `Ship.Systems` model.

## 1. Why

Cooling is the first system that makes the dependency *web* real (GDD §8: "keeps the reactor from overheating *and* the cryo banks cold. Too little cooling kills both"). It couples to the reactor in a feedback loop and gives cryo a second way to die — turning three independent gauges into an interconnected machine. It is also the first taste of **triage under scarcity** (pillar 4): one cooling pool, two demands, you choose.

## 2. Scope

**In:** an engine-free `ThermalModel`; the cooling unit as a `ShipSystem` (`ShipSystemId.Cooling`); contended cooling capacity with a player-set allocation valve; graded reactor overheat throttle; a heat-based cryo soul-loss path; a shared power budget across life support + cooling; SO definitions + host wiring + test-bench surfacing (cooling row, temp gauges, allocation valve).

**Out (deferred):** hard meltdown / catastrophic loss event (graded throttle only for now); in-world valve console (bench control for now); cooling for any system other than reactor + cryo. All thermal additions to `ShipSimulation` are **opt-in (off by default)** so the existing 33 EditMode tests and slice behavior are untouched.

## 3. The model (engine-free)

### 3.1 `ThermalModel` (new — the priority test target)

Owns the heat dynamics; no Unity dependency.

State:
- `float ReactorTemp` [0..1] (read-only)
- `float CryoTemp` [0..1] (read-only)
- `float ReactorShare` [0..1] (get/set — the player's allocation valve; default 0.5)
- `float ReactorThrottle` [0..1] (read-only — graded, 1.0 when cool)
- `bool CryoOverheating` (read-only — `CryoTemp >= cryoOverheatThreshold`)

Immutable tuning (ctor): `reactorHeatPerOutput`, `coolingPerCapacity`, `cryoHeatLoad`, `throttleStartTemp`, `throttleFloor`, `cryoOverheatThreshold`.

`void Tick(float reactorOutput, float coolingCapacity, float dt)`:
```
toReactor = coolingCapacity * ReactorShare
toCryo    = coolingCapacity * (1 - ReactorShare)
ReactorTemp = clamp01(ReactorTemp + (reactorHeatPerOutput * reactorOutput - coolingPerCapacity * toReactor) * dt)
CryoTemp    = clamp01(CryoTemp    + (cryoHeatLoad                         - coolingPerCapacity * toCryo)    * dt)
ReactorThrottle = (ReactorTemp <= throttleStartTemp)
    ? 1
    : lerp(1, throttleFloor, clamp01((ReactorTemp - throttleStartTemp) / (1 - throttleStartTemp)))
```
`CryoOverheating => CryoTemp >= cryoOverheatThreshold`.

Throttle uses the temp from the **previous** `Tick` when `ShipSimulation` reads it (one-tick lag), avoiding a within-tick fixpoint. Documented, intentional.

### 3.2 Cooling unit = `ShipSystem`

Reuse `ShipSystem` with a new `ShipSystemId.Cooling`. Its `Config`: `maxOutput` = cooling capacity, `powerDemand` > 0 (draws grid), plus decay/repair. No new class. `SystemFor(id)` extends to three systems.

### 3.3 `CryoBay` — third soul-loss path

Add an `overheating` path mirroring the existing fault zone-hazard:
- ctor gains `float overheatSecondsPerSoul = 1f`.
- `Tick(float oxygen, float dt, bool zoneHazard = false, bool overheating = false)`: when `overheating`, accrue an overheat timer and lose a soul per `overheatSecondsPerSoul`, independent of oxygen (same shape as the zone-hazard loop). `AtRisk` becomes true when starving **or** zone-hazarded **or** overheating.

Souls now die from O₂ starvation **or** heat. Existing call sites pass `overheating: false` → unchanged.

### 3.4 `ShipSimulation` — integration (opt-in)

New optional ctor params (default null/off): `ShipSystem cooling`, `ThermalModel thermal`. New readouts: `ReactorTemp`, `CryoTemp`, `ReactorShare` (get/set), `CryoOverheating`, `HasThermal`, and `CoolingCapacity`.

Per-`Tick` sequence (additions in **bold**, all gated on `thermal`/`cooling` non-null):
1. fault/decay as today; **`cooling?.Decay(dt)`**.
2. **shared power budget:** `totalDemand = LifeSupport.PowerDemand + (cooling?.PowerDemand ?? 0)`; `satisfaction = totalDemand <= 0 ? 1 : clamp01(Power / totalDemand)`. (No cooling → identical to today.)
3. **reactor throttle:** `effectiveReactorOutput = Reactor.UngatedOutput * (thermal?.ReactorThrottle ?? 1)`; `Power = effectiveReactorOutput`.
4. **cooling capacity:** `CoolingCapacity = (cooling?.UngatedOutput ?? 0) * satisfaction`.
5. **`thermal?.Tick(effectiveReactorOutput, CoolingCapacity, dt)`** — updates temps + throttle for next tick.
6. `oxygenProduction = LifeSupport.UngatedOutput * satisfaction` (now shares the budget with cooling).
7. `CryoBay.Tick(Oxygen, dt, faultHazard, thermal?.CryoOverheating ?? false)`.

The loop: overheat → throttle → less power → cooling **and** O₂ both starve (shared budget) → reactor heats more. Recoverable by restoring cooling/condition. The cryo side: starve its cooling share → `CryoTemp` rises → souls lost by heat.

## 4. Game layer (thin seams)

- **`ThermalDefinition`** SO — the `ThermalModel` tuning (the six ctor params + `cryoOverheatSecondsPerSoul` for the bay). The cooling unit reuses **`ShipSystemDefinition`**.
- **`ShipSimulationHost`** — add `enableCooling` toggle + serialized `coolingDef` (ShipSystemDefinition) + `thermalDef`. When enabled, construct the cooling `ShipSystem` + `ThermalModel` and pass them in; build the `CryoBay` with `overheatSecondsPerSoul` from `thermalDef`. Expose pass-throughs (`ReactorTemp`, `CryoTemp`, `ReactorShare` get/set, `CryoOverheating`, cooling system). Default off → slice scenes unchanged.
- **`SystemsTestBench`** — add a **Cooling** row (Fail/Repair), **Reactor Temp** + **Cryo Temp** gauges, a **Cooling capacity** readout, and an **allocation valve** (e.g. `< reactor | cryo >` buttons or a slider that sets `ReactorShare`). Show throttle % and a "CRYO OVERHEATING" flag.

## 5. Testing

`Ship.Systems.Tests` (engine-free, priority):
- **`ThermalModel`:** reactor temp rises with output and no cooling; falls when cooled; `ReactorShare` splits capacity (share=1 cools only reactor, cryo heats; share=0 the reverse); throttle is 1.0 below `throttleStartTemp` and ramps to `throttleFloor` at temp 1.0; `CryoOverheating` flips at threshold.
- **`CryoBay`:** overheating loses souls at `overheatSecondsPerSoul` independent of oxygen; `overheating:false` preserves current behavior; `AtRisk` reflects overheating.
- **`ShipSimulation`:** shared power budget reduces life-support O₂ when cooling draws (vs. no-cooling baseline); reactor throttle cuts `Power` when `ReactorTemp` is high; starving cryo's cooling share drives `CryoOverheating` → souls lost. All thermal tests construct with cooling/thermal supplied; a no-cooling test proves the opt-in leaves the old path identical.

Seams (host, bench) verified by compile + the live bench, not unit tests. Target: existing 33 stay green; new `ThermalModel`/`CryoBay`/`ShipSimulation` tests added on top.

## 6. Out-of-scope notes / future hooks

- Hard meltdown (sustained `ReactorTemp == 1` for N seconds → catastrophic loss) drops in later as an escalation on top of the throttle.
- The allocation valve becomes an in-world console when we embody cooling.
- Cooling demand can later extend to other heat-producing systems (fabrication, drive) as they come online.
