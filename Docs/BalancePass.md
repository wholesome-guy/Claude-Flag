# Balance pass: decisions and status (27 Dec 2026)

The spec below is the designer's. These are the calls made when it was built, and how it maps to the code.

## Decisions
- **Patrols spawn lazily**: a leg's patrol (up to 3 ships) turns up when a captain comes within 600 m, paid from the ambient budget, and goes home once every captain is 800 m past it. Before, all patrols were spawned when the route was laid out.
- **Hard cap of 30 enemy ships afloat**, on top of the budgets, to protect the frame rate.
- **Mortar counts at 0.5** in loadout DPS (`mortarWeight`): shells miss far more than balls.
- **Hit cap only for damage from enemies and bosses.** Rocks, weather, your own barrels and friendly fire stay uncapped. The cap is per hit, so a full broadside can still deal more.
- **Splash wakes one standby ship per blast**; direct hits and fire always promote.
- **Standby tell**: half sail plus an amber diamond over the mast, sent to every machine (ShipTelegraph events 225/226). There's no pennant art.
- **Gentle (tutorial) mode is kept** on top of the new scaling.
- **Ram +1 and trick +1 add together**; Penguin/Dolphin ×0.7 everywhere.
- **Merchants, the treasure galleon, monster bosses, the ghost lead, forts, Tortuga and the prize are free**: they are the target itself, not its guards.
- **Q1**: anti-sandbagging floor on, `progressPerTarget = 0.10`.
- **Q2**: plateau Shape stays 0.86 until the run logs say otherwise.
- **Q3**: a disconnected captain is left out of the crew size (neither sunk nor escaped).
- **Q4**: no mid-run joining (rooms lock at Set Sail), so no grace period.
- **Q5**: difficulty is not shown to players.

## Where it lives
- `Run/Balance/BalanceConfig.cs` and `Resources/BalanceConfig.asset`: every constant. Edit the asset to tune.
- `Run/Balance/CrewValue.cs`: CV, G, Shape, gates, HULL_SCALE and DMG_SCALE, tokens and budgets.
- `Run/Balance/Threat.cs`: costs, unlocked nations and sizes, filling a target's template from its budget.
- `Combat/AttackDirector.cs` plus the Standby state in `EnemyShipAI`.
- `Run/Balance/TrinketBreak.cs`: breaking rules, with `SelfTest()` (passes).
- `Run/Balance/BalanceOverlay.cs`: F6 overlay, F7/F8 step forced G, F9 back to the crew's G (editor and dev builds), and the CSV run log in `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Jackdaw/BalanceLogs/`.
- The Playground panel's old MISSION button now cycles forced G.

## Known gaps
- ~~Solo at the peak has a target budget of 12, so a fleet lead tops out at Large.~~ Fixed 27 Dec: solo, once flagships are unlocked, a fleet lead has a `soloFlagshipChance` (0.5) of taking `soloLeadShare` (0.75) of the budget instead of half, so about half of solo peak fleets are a flagship plus one or two small escorts (`Threat.Fill`).
- On the host, a remote captain's loadout DPS uses the host's copy of their loadout. Measured DPS covers any gap.
- Co-op is untested.

---

# JACKDAW balance pass: crew value, threat budget and attack director

Spec for implementation. Written 27 Dec 2026 against the balance reference read from the code on 26 Dec 2026. File:line refs come from that reference and are under `Assets/Naval/Scripts/`. Confirm them before editing, because they may have drifted.

Units: every number in this spec is a **code value** (the UI shows hull, damage and XP ×10, `UI/Num.cs:12`).

---

## 0. Goals and non-goals

**Goals**
1. One number, **crew value (CV)**, is the single source of truth for difficulty. Every enemy stat, every spawn count, the number of attackers, kill XP and trinket breaking derive from it, or from the sub-values it is built from.
2. Difficulty follows this shape as the crew grows stronger: **learn → ramp up → peak → relief → plateau**.
3. The player always feels upgrades: enemies close only part of the gap the crew gains.
4. No more "too many ships at once": an **attack director** limits how many ships may attack each captain. The rest wait in standby.
5. Co-op scales properly, and a weak captain in a strong crew is protected.
6. Trinket breaking is fair: it depends on the share of the crew lost and on how far the run got.

**Non-goals (this pass)**
- Retuning individual cards and trinkets (caps, stacking). Listed as follow-ups in section 11.
- Changing nation tactics, AI steering or weapon behaviour, except where this spec adds the standby state.

---

## 1. What gets removed

| Remove | Where | Replaced by |
|---|---|---|
| Mission toughness (hull ×(1 + 0.2 per mission), uncapped) | `RunDirector.cs:808` | Enemy hull from crew DPS (section 4) |
| Infamy hull bonus (+2% per sink, up to +90%) | infamy code + tooltip | Enemy hull from crew DPS |
| Infamy accuracy and reload (spread ×0.45, wild 35%→8%, reload ×0.75) | `EnemyShipAI` | Accuracy from the curve (section 4.4) |
| Pack size by run time (1-2 … 4 ships, Medium chance = minutes/10) | `RunDirector` roaming packs | Threat budget (section 5) |
| Hard-coded counts per source (patrols 6-9 per leg, raiders every 30 s, siege waves, pursuer table) | `RunDirector` | Threat budget |
| 18-alive cap (packs only) | `RunDirector` | Threat budget, applied to **every** source |
| Mission-number gates (Medium from M2, Large/Flagship from M3/M4, monsters from M3) | `RunDirector.cs:306` and target builders | Curve-phase gates (section 3.3) |
| `Combat/EnemySpawner.cs` | dead code | Delete |

Keep the infamy **counter** for stats and UI if you like, but it must not touch any enemy value.

---

## 2. Crew value

### 2.1 Per-captain inputs

Computed for every captain who is **afloat and connected**. Sunk or disconnected captains are excluded.

**DPS (hybrid)**

```
loadoutDPS = broadsideDPS + mortarDPS
  broadsideDPS = gunsPerSide × ballDamage × staticDamageMult / broadsideReload
  mortarDPS    = shells × shellDamage × staticDamageMult / mortarReload      (0 if no mortar)

  staticDamageMult = every always-on damage multiplier (levels, Heavy Shot, Powder Horn,
                     Poseidon's Trident, Black Spot, Glass Cannon, Magpie's Hoard …).
                     Crits count as expected value: × (1 + critChance × 2).
                     EXCLUDE conditional bonuses (night, storm, chased, below-30%, range-based,
                     frenzy, Proud Colours, War Chest) — the measured part catches those.
  Swivels, chase guns, barrels, ram, serpent, Kite Rig: NOT in loadoutDPS (by design).

measuredDPS = damage this captain dealt to enemies in the last 90 combat-seconds
              ÷ combat-seconds in that window
  combat-second  = a second where the captain dealt or took damage in the last 5 s
  needs ≥ 20 combat-seconds in the window, otherwise measuredDPS = 0
  counts ALL damage sources (incl. barrels, ram, serpent, Kite Rig, thorns, Fire)
  clamp: measuredDPS ≤ 3 × loadoutDPS   (stops one Kite Rig landing spiking the value)

DPS = max(loadoutDPS, measuredDPS)
```

Reference: a starting Sloop has `5 × 9 / 3.2 = 14.06` DPS. That is `DPS_REF`.

**Effective hull**

```
EHP = maxHull / staticDamageTakenMult
  staticDamageTakenMult = always-on damage-taken multipliers (Iron Bands, Ballast Stones,
                          Iron Rivets, Black Spot ×1.2 …). Exclude night/chased/below-35%.
```

Reference: a starting Sloop has `EHP_REF = 220`.

Use **max** hull, never current hull. Current hull would make enemies weaker when the crew is hurt, which the crew could exploit, and difficulty would jump around during fights.

**Trinket score**

```
trinketScore = Σ over worn trinkets, counting each stacked copy:
                 Epic = 1, Legendary = 2, Common/Rare = 0
```

Fixed at Set Sail, because trinkets only apply at Set Sail.

**Normalised per captain**

```
Dn = DPS / DPS_REF
Hn = EHP / EHP_REF
Pn = sqrt(Dn × Hn)          // this captain's power
```

Level is **not** an input. Levels already add +4% damage and +2% hull, and level-up cards show up in DPS and EHP. Counting level as well would count the same thing twice.

### 2.2 Crew aggregate

Averages hide a weak captain, and enemies attack the nearest captain. So every crew figure blends the mean with the minimum:

```
crew(X) = 0.6 × mean(X over captains afloat) + 0.4 × min(X over captains afloat)

crewDn    = crew(Dn)
crewHn    = crew(Hn)
crewTrink = mean(trinketScore)                   // mean only; it is a small nudge
```

### 2.3 Crew value

```
CV = sqrt(crewDn × crewHn) × (1 + 0.03 × min(crewTrink, 5))     // trinket nudge ≤ +15%
```

A fresh solo Sloop with no Epic or Legendary trinkets has **CV = 1.0**.

### 2.4 Progress (the curve's x-axis)

Missions have no progress meter, so the curve runs along the crew's growth:

```
G = highest CV reached this run      // ratchet: never goes down
```

- The ratchet stops a captain sinking (which drops the crew's min) or a quiet spell from rewinding the curve.
- The trinket nudge counts here too, so a crew sailing out with strong trinkets starts a little further along the curve. That is the "strong trinkets make it a bit harder" rule.
- Optional anti-sandbagging floor (**off by default**, see open question Q1): `G = max(G, 1 + PROGRESS_PER_TARGET × targetsCleared)`.

### 2.5 Update rules

| What | When |
|---|---|
| CV, crewDn, crewHn | Recompute every **5 s** on the host |
| G | Update straight after CV |
| Enemy hull, damage, accuracy | Read **once, when the ship spawns**; never changed on a live ship |
| Attack tokens | Read by the attack director every tick (section 6) |
| Crew size N | Captains afloat and connected, re-read every 5 s |

The host is authoritative. Clients don't need CV except for an optional debug overlay (section 10).

---

## 3. The curve

### 3.1 Shape(G)

Piecewise linear, with every point in `BalanceConfig`:

| Phase | G | Shape |
|---|---|---|
| Learn | 1.0 | 0.30 |
| Learn ends | 1.4 | 0.40 |
| Ramp up | 2.2 | 0.75 |
| Peak | 3.0 | 1.00 |
| Relief | 3.6 | 0.82 |
| Plateau | ≥ 4.0 | 0.86 (flat from here on) |

These G breakpoints are **first guesses**. Rough sanity check: a Frigate around level 10 with two Heavy Shots and one Quick Hands sits at about Dn 6, Hn 2.5, so G ≈ 3.9. Tune them with the telemetry in section 10.

### 3.2 What Shape controls

Shape decides **how many** ships come, **which kinds**, and **how sharp** they are. It never touches hull or damage; those come from crew DPS and crew hull (section 4). Keeping the two apart stops a double ramp.

### 3.3 Phase gates (replace the mission-number gates)

| Unlock | When Shape ≥ |
|---|---|
| Medium ships | 0.40 |
| Large ships | 0.60 |
| Flagships (Fleet lead, Ghost lead, pursuers) | 0.85, or once G has passed the peak |
| Ram nations (Rhino, Elephant, Whale, Narwhal) | 0.45 |
| Close-range trick nations (Dragon, Scorpion, Crab, Pufferfish, Peacock, Sabertooth) | 0.55 |
| Targets: Escort, Tortuga, Ghost | 0.45 |
| Targets: Leviathan, Giant Whale, Kraken | 0.70 |

"Once G has passed the peak" means `G ≥ 3.0`. After the peak, Shape falls back to 0.82-0.86, so without this rule flagships would disappear again. Gates that have unlocked **stay unlocked** for the rest of the run.

The target **type** is still picked at random from the unlocked set, with the current relative weights (`RunDirector.cs:306`).

---

## 4. Enemy stats

### 4.1 Hull: from crew DPS

```
enemyHull = baseHull[size] × nationHP × HULL_SCALE
HULL_SCALE = clamp(crewDn ^ 0.7, 1.0, 12.0)
```

The 0.7 exponent means the crew keeps part of every damage upgrade. A crew whose damage doubles kills enemies about 1.23× faster.

### 4.2 Damage: from crew hull

```
enemyDamage = baseDamage × nationDmg × DMG_SCALE      // every source: balls, mortars, barrels,
DMG_SCALE   = clamp(crewHn ^ 0.6, 1.0, 6.0)           // rams (rate), claws, breath, spikes,
                                                      // spout, bites, slams, Peacock burst
```

Flagship ×1.4 damage stays on top.

**Single-hit cap** (fixes the near one-shots):
- No single enemy hit may deal more than **35%** of the struck captain's max hull.
- Telegraphed big hits (Leviathan bite, whale leap slam, rise from below, full-sprint Narwhal ram, Kraken grab total) are capped at **60%**.
- Apply the cap where damage is dealt, after every multiplier.

### 4.3 Bosses and structures

| Thing | Hull |
|---|---|
| Sea-monster boss | `900 × nationMult × HULL_SCALE × BOSS_CREW[N]` |
| Fort | `600 × HULL_SCALE × BOSS_CREW[N]` |
| Tortuga (ally) | `2600 × DMG_SCALE × ALLY_CREW[N]` |
| Escort prize (ally) | `Merchant Large × 1.6 × DMG_SCALE × ALLY_CREW[N]` |

`BOSS_CREW = [1.0, 1.6, 2.1, 2.6]` for N = 1-4: a single target takes fire from every captain. `ALLY_CREW = [1.0, 1.2, 1.4, 1.6]`: allies are attacked by a budget that grows with crew size.

The ally's hull now grows with **enemy damage**, so allies no longer get fragile late in a run (reference §8.12).

Also fix the friendly-fire bug: player shots and splash must not damage Tortuga (team 0).

### 4.4 Accuracy and reload: from Shape

Replaces infamy. Interpolate on Shape from 0.30 to 1.00, and clamp:

| Stat | Shape 0.30 | Shape 1.00 |
|---|---|---|
| Wild-volley chance | 35% | 15% |
| Spread multiplier | ×1.00 | ×0.60 |
| Reload multiplier | ×1.00 | ×0.85 |
| Extra-weapon roll chance multiplier | ×0.50 | ×1.00 |

After the peak these fall back a little along with Shape. That is intended: it is part of the relief.

---

## 5. Threat budget (spawning)

Every enemy ship has a **threat cost**. Spawning is limited by budget, not by per-source counts.

### 5.1 Costs

| Size | Cost |
|---|---|
| Small | 1 |
| Medium | 2 |
| Large | 4 |
| Flagship | 8 |

Modifiers (they add together; round to the nearest 0.5):
- Ram, Lance or Breach nations: **+1**
- Close-range trick nations (section 3.3 list): **+1**
- Penguin and Dolphin: **×0.7** per ship (they come in groups)
- Merchant: **×0.5**
- Rivals at monster or ghost targets: full cost, charged to the target budget

### 5.2 Budgets

```
tokensSolo  = AttackTokens(Shape)                      // section 6.1, solo value
CREW_FACTOR = [1.0, 1.7, 2.3, 2.8]                     // N = 1..4

targetBudget  = max(3, 1.5 × tokensSolo × CREW_FACTOR[N])
ambientBudget =        1.0 × tokensSolo × CREW_FACTOR[N]
```

- **Target budget:** builds the target's own ships when the target spawns (convoy guards, fleet, cove ambushers, ghost escorts, rivals, escort guards, Fort escort ships).
  - Each target keeps its **template** (for example "Fleet = 1 lead + mediums + smalls"). The director fills the template from the budget: pick the lead as the largest unlocked size costing at most 50% of the budget, then fill the rest with escorts.
  - Monster and Ghost targets: the boss is free; rivals get 50% of the target budget.
  - Tortuga: siege waves are paid from the **target budget**, 25% of it per wave, 5 waves.
- **Ambient budget:** every other source (patrols, roaming packs, pursuers, escort raiders) draws from one shared pool.
  - A source may spawn a ship only if `aliveAmbientThreat + cost ≤ ambientBudget`.
  - Sources keep their **cadence** (packs every 40 s, raiders every 30 s while towing, pursuers 10 s after a target is cleared) but spawn only what the budget allows. If the budget is short, the spawn is skipped. It is never queued.
  - **Order of priority** when several sources fire at once: pursuers > escort raiders > roaming packs > patrols.

### 5.3 Clean-up

- Patrols of a leg that the crew has passed by more than 800 m, and that are not active attackers, **despawn** and refund their cost. They are currently never cleaned up.
- Any ambient ship more than 1,200 m from every captain for 20 s despawns and refunds its cost.
- The haven-lock rule for pursuers stays: the haven stays locked while pursuers are alive.

### 5.4 Worked budgets

| Situation | Shape | tokensSolo | Target budget | Ambient budget |
|---|---|---|---|---|
| Fresh solo | 0.30 | 2 | 3 | 2 |
| Solo, ramp | 0.75 | 6 | 9 | 6 |
| Solo, peak | 1.00 | 8 | 12 | 8 |
| 4 players, peak | 1.00 | 8 | 33.6 | 22.4 |
| 4 players, plateau | 0.86 | 7 | 29.4 | 19.6 |

---

## 6. Attack director

New: `Combat/AttackDirector.cs`, host only.

### 6.1 Attack tokens per captain

```
AttackTokens(Shape) = round(2 + 6 × (Shape − 0.30) / 0.70)        // 2 at learn, 8 at peak

tokens_i = round( AttackTokens(Shape) × clamp(Pn_i / crewPn, 0.6, 1.2) )
           min 1
  crewPn = crew(Pn)  (section 2.2 blend)
```

- A captain much weaker than the crew gets **fewer** attackers, down to 60%. A stronger one gets up to 120%. This protects the new player sailing with a carry.
- Each active attacker uses tokens equal to its **threat cost** (section 5.1). One Large (4) uses as many tokens as four Smalls.
- Bosses use **no** tokens and are always active. While a boss is engaging a captain, that captain's tokens are **halved** (rounded up) for other ships.

### 6.2 Ship states

| State | Behaviour |
|---|---|
| **Patrol** | Current patrol behaviour: wander within 160 m of its guard point at half sail |
| **Standby** | Has noticed a captain but has no token. Holds **220-320 m** from the nearest captain, sails parallel at half sail, never fires any weapon (broadside, swivel, chase guns, mortar, barrels), never rams, and uses no tricks. Visual tell: a pennant or flag change, plus no red lane warning |
| **Active** | Current combat AI against its assigned captain |

### 6.3 Tick (every 1.0 s)

```
for each captain c (afloat):
    candidates = enemies whose engage range (current per-type ranges) reaches c
                 and whose assigned target is c (nearest-captain rule unchanged)
    keep all currently Active ships on c (respect MIN_ACTIVE_TIME)
    while freeTokens(c) > 0:
        pick next candidate in Standby/Patrol by priority:
            1. ships the captain damaged in the last 10 s
            2. lowest distance
            3. lowest cost
        if cost ≤ freeTokens(c): promote to Active (assign c)
        else: try the next candidate (a smaller ship may still fit)
    any remaining candidates → Standby
```

### 6.4 Player hits a standby ship

1. The hit ship is **promoted to Active on that captain at once**. This is self-defence and ignores tokens.
2. If the captain is now over its tokens, **demote** one active ship to Standby. Pick the one that:
   - has gone longest without firing, and has not fired for at least **6 s**;
   - is not mid-charge, mid-ram, or mid-telegraph (has no warning disc or lane showing);
   - is not a boss and is not the promoted ship.
3. If no ship can be demoted, allow **overflow** of up to +1 ship (or +2 at Shape ≥ 0.85) until the next tick, which demotes as soon as a ship is eligible.
4. A ship promoted this way stays Active for at least `MIN_ACTIVE_TIME`.

### 6.5 Anti-flicker rules

| Constant | Value | Meaning |
|---|---|---|
| `MIN_ACTIVE_TIME` | 10 s | An active ship can't be demoted for this long (except when its captain sinks) |
| `PROMOTE_COOLDOWN` | 8 s | The director won't re-promote a demoted ship this soon. A player hit still promotes |
| `FIRST_SHOT_DELAY` | 1.5 s | A newly Active ship can't fire for this long, giving the player time to read it |

### 6.6 Special cases

- **Ally targets (Tortuga, escort prize):** separate token pool = `0.75 × AttackTokens(Shape) × CREW_FACTOR[N]`. Besiegers and raiders that target the ally use this pool, not the captains'.
- **Rivals:** while fighting the boss they are outside the system. When they turn on a captain (130 m rule), they join the candidates like any other ship.
- **Pursuers:** keep their 5,000 m hunt range but follow tokens. A pursuer without a token shadows the crew in Standby at 220-320 m. The haven stays locked while any pursuer is alive, Active or not.
- **Captain sinks:** their active ships are released. Next tick they are re-assigned to the nearest captain as candidates, so they don't all pile on at once.
- **Merchant, Octopus, Pufferfish:** their flee and retreat logic overrides the director while it runs.
- **Tutorial:** Shape is forced to 0.20 and tokens to 1.

---

## 7. XP

### 7.1 Kill XP: from the enemy's actual toughness

```
killXP = baseXP[size] × (nationHP × HULL_SCALE) ^ 0.8 × weaponBonus × merchantMult
  baseXP: Small 50, Medium 95, Large 170, Flagship 420   (unchanged)
  weaponBonus = 1 + 0.12 per extra weapon type           (unchanged)
  merchantMult = 0.7                                     (unchanged)
```

- Fixes "a Whale is worth the same as a Penguin" (reference §8.8): the nation's hull now counts.
- Bosses: `420 × (bossNationMult × HULL_SCALE) ^ 0.8`. A Leviathan (×4.5) is now worth about 3.3× a flagship at the same HULL_SCALE.
- Remove mission toughness and infamy from the XP formula.
- Co-op sharing is unchanged: the killer gets 100%, other captains afloat 30%, kills by the environment 50% each.

### 7.2 Target rewards

```
Tortuga saved = 220 × DMG_SCALE ^ 0.8
Prize delivered = 180 × DMG_SCALE ^ 0.8
```

These replace "× toughness".

### 7.3 Level curve

Unchanged in this pass (`Run/Captain.cs:61`). Kill XP now grows with the crew's damage, so levels will come faster mid-run. Check the telemetry (section 10) before retuning.

---

## 8. Trinket breaking

Rolled once in `RunDirector.End` (`:460-512`), by the host. The rule that every survivor gets a copy of every surviving trinket stays.

### 8.1 Inputs

```
N0            = crew size at Set Sail
sunk          = captains who sank (a disconnect counts as sunk; see Q3)
share         = sunk / N0
targetsCleared = targets beaten this run
effort        = max(0.40, 1 / (1 + 0.15 × targetsCleared))
                // 0 cleared ×1.00, 2 → ×0.77, 4 → ×0.63, 6 → ×0.53, 10+ → ×0.40
```

### 8.2 Rules

| Outcome | Rule |
|---|---|
| Escaped, nobody sunk | Nothing breaks (unchanged) |
| Escaped, some sunk | Each found trinket breaks with chance `BREAK_LINE(share) × effort` |
| Everyone sunk (or a solo captain sinks) | `breakCount = fairRound(found × 0.5 × effort)`; at least 1 trinket is always **kept** if any were found |

```
BREAK_LINE(share): straight lines through (0, 0%), (1/4, 10%), (1/3, 15%), (1/2, 25%),
                   (2/3, 32%), (3/4, 35%), (1, 45%)    // same as today

fairRound(x) = floor(x) + (random < frac(x) ? 1 : 0)
               // replaces "rounded up", which is harsh on small hauls
```

- Which trinkets break when everyone sinks: pick at random, but **Legendary last**. Break Commons first, then Rares, then Epics, then Legendaries.
- Solo is no longer all-or-nothing in practice: a solo captain who cleared 6 targets and sank loses about 26% of their finds rather than 50%.
- The escape bonus (+1, and +1 per 40 cargo) and the cargo rules are unchanged.
- Results screen: show the break chance that applied and the "effort" saving, for example "Deep run: −47% breakage".

---

## 9. `BalanceConfig`

Put every constant in one ScriptableObject, `Run/BalanceConfig.asset`, so tuning never needs a code change:

```
DPS_REF 14.06, EHP_REF 220
CREW_MEAN_WEIGHT 0.6, CREW_MIN_WEIGHT 0.4
TRINKET_NUDGE 0.03, TRINKET_NUDGE_CAP 5
SHAPE_POINTS [(1.0,.30),(1.4,.40),(2.2,.75),(3.0,1.0),(3.6,.82),(4.0,.86)]
PROGRESS_PER_TARGET 0 (off)
HULL_EXP 0.7, HULL_SCALE_MAX 12
DMG_EXP 0.6, DMG_SCALE_MAX 6
HIT_CAP 0.35, TELEGRAPHED_HIT_CAP 0.60
BOSS_CREW [1,1.6,2.1,2.6], ALLY_CREW [1,1.2,1.4,1.6], CREW_FACTOR [1,1.7,2.3,2.8]
COSTS Small 1, Medium 2, Large 4, Flagship 8; ram +1; trick +1; pack ×0.7; merchant ×0.5
TARGET_BUDGET_MULT 1.5, TARGET_BUDGET_MIN 3, AMBIENT_BUDGET_MULT 1.0
TOKENS_MIN 2, TOKENS_PEAK 8, TOKEN_POWER_CLAMP [0.6,1.2], ALLY_TOKEN_MULT 0.75
STANDBY_RING [220,320]
MIN_ACTIVE_TIME 10, PROMOTE_COOLDOWN 8, FIRST_SHOT_DELAY 1.5, DEMOTE_MIN_IDLE 6
MEASURED_WINDOW 90, MEASURED_MIN 20, MEASURED_CLAMP 3
PHASE_GATES (section 3.3)
ACCURACY table (section 4.4)
XP_EXP 0.8
EFFORT_PER_TARGET 0.15, EFFORT_FLOOR 0.40
```

---

## 10. Debugging and telemetry (required)

1. **Debug overlay** (dev builds, toggle key): CV, G, phase name, Shape, crewDn, crewHn, HULL_SCALE, DMG_SCALE, tokens per captain (used/total), alive target threat and ambient threat against their budgets, plus a coloured ring around each enemy: red = Active, amber = Standby, grey = Patrol.
2. **Run log** (CSV per run, written by the host): every 30 s, and at every target cleared, record time, N, CV, G, Shape, crewDn, crewHn, the per-captain Pn, alive threat, active attacker count, damage taken per captain, and deaths.
3. **Dev command** to force G (for example `balance.setG 3.0`) so each phase can be playtested quickly.

The Shape breakpoints and exponents can only be tuned well with real runs, so section 10 matters as much as the formulas.

---

## 11. Implementation order

1. `BalanceConfig` + `CrewValue` service (sections 2 and 9) + debug overlay. No behaviour change yet; just check the numbers.
2. Enemy hull and damage scaling, single-hit caps, accuracy from Shape. Remove toughness and infamy effects.
3. Threat costs + target and ambient budgets. Remove per-source counts, the 18 cap and run-time pack scaling. Add the despawn clean-up.
4. Attack director + Standby state in `EnemyShipAI` (no firing, ring-holding, visual tell).
5. XP changes.
6. Trinket breaking changes + results-screen text.
7. Run log, then a playtest pass at forced G = 1.0, 2.2, 3.0 and 4.5, solo and with 4 players.

**Acceptance checks**
- A fresh solo Sloop at G = 1.0 never has more than 2 tokens of attackers on it, and never meets rams or trick nations.
- No hit ever takes more than 35% of max hull (60% for telegraphed hits).
- With 4 players at the peak, no single captain has more active attack cost on them than their tokens + overflow.
- Hitting a standby ship makes it Active within one tick, and the captain's token total returns to its limit by the next eligible demotion.
- Tortuga can't be damaged by players.
- Trinket breaking matches the section 8 table in unit tests for N = 1-4, with 0, 3 and 10 targets cleared.

**Follow-ups, not in this pass** (from reference §8): trinket copies getting around card caps; the ten uncapped cards; Kite Rig and Diving Bell being drafted again and again, and Kite Rig's flat 3,000 hit; Shark's charge having no ram; swivels having no warning; the small text mismatches.

---

## 12. Open questions for the designer

- **Q1. Sandbagging.** A crew that never upgrades stays in "learn" for ever. Turn on `PROGRESS_PER_TARGET` (for example 0.15 per target cleared) as a floor for G?
- **Q2. Plateau height.** Plateau Shape 0.86 is a guess. Should the late game sit closer to the peak (about 0.95) or to the ramp (about 0.75)?
- **Q3. Disconnects.** This spec counts a captain who disconnects mid-run as sunk for trinket breaking. Should a disconnect count as escaped instead, or be dropped from the crew size?
- **Q4. Rejoin.** If players can join mid-run, their CV counts from their first 5 s tick. Should a new joiner get a grace period with half tokens?
- **Q5. Showing difficulty.** Should players see the phase (for example a "Seas: Rough" indicator), or keep it hidden?
