# Playtest report: 24–25 Dec 2026

## Part 1: live bot playtest (25 Dec, after the driver update)

The bot played 2 voyages at 2.5× speed inside the 20-minute safety limit. Each voyage alternated policy: run 1 was greedy, run 2 cautious. Both ended at target 3. Run 1 was abandoned at 25 game minutes, and run 2 was stopped by the 20-minute wall-clock limit.

The session ran cleanly: no Unity errors, Play mode exited on its own, and trinkets were restored byte for byte. Logs are in `Logs/Playtest/` (`bot.log`, `run_1.json`, `run_2.json`).

An earlier attempt is kept as `stuck_run_1.json`. That one turned to fight every ship within 260 m, so it spent 6 minutes sinking 27 wave ships without ever reaching the target. I fixed the bot to fight only at the target or when a ship comes within 130 m.

Times are game seconds.

| | Run 1 (greedy) | Run 2 (cautious) |
|---|---|---|
| Result | abandoned at 1500 s | stopped at 1177 s |
| Targets beaten | 2 (at 318 s, 796 s) | 2 (at 214 s, 487 s) |
| Target 1: travel / fight | 279 s / 39 s (Convoy) | 177 s / 37 s (Fleet) |
| Target 2: travel / fight | 232 s / 241 s (Convoy) | 121 s / 146 s (Convoy) |
| Target 3 | never reached | never reached |
| Combat share | 78% | 82% |
| Longest quiet stretch | **6.8 s** | **12.3 s** |
| Longest single fight | 93 s | 245 s |
| Below 35% hull / below 15% | 60 s / 12 s | 27 s / 0 s |
| Lowest point | 23% at 213 s (level 8) | 23% at 203 s (level 8) |
| Damage dealt / taken | 39,363 / 1,529 | 35,923 / 1,402 |
| Ships sunk | 160 | 141 |
| Final level | 21 | 20 |
| First level / first combat | 0 s (Tarnished Medal) / 14 s | 0 s / 15 s |
| XP from combat / sailing | 83% / 17% | 86% / 14% |
| Trims perfect / good / luffed | 194 / 3 / 0 | 150 / 2 / 0 |
| Upgrade moments (empty) | 16 (0) | 15 (0) |
| Wait from level-up to choosing | 32 s per level | 28 s per level |

### What the live run showed that the model missed

1. **The clock beats the haven.** The haven opens after 3 targets, and overtime starts at 600 s. Real targets take 214–475 s each, travel included. Both runs had 2 targets when overtime hit. After that, hunters arrive every 30 s, and the trip to target 3 never finished in 9–15 more game minutes. **In practice the haven never opens.**
   - This is the single biggest problem.
   - **Decision (25 Dec): there is no run clock at all.** The 10 minutes only described an ideal run. Overtime and hunters are removed; the haven still opens after 3 targets.
2. **The game gets easy after about level 10.** The only real danger in either run was the first target fight, around 200 s at level 8 (23% hull both times). After New Hull plus Gun Crew, the ship sat at 90–100% hull while sinking a medium ship every 10–15 s.
   - Stat cards stack multiplicatively. Run 2 took **Quick Hands 5 times** (fire rate ×2.25). Run 1 took **Heavy Shot 6 times** (damage ×3).
   - Enemies only scale with target number, not time or level. So the friction you want disappears halfway through.
3. **Overtime was an XP farm, not a threat.** About 3/4 of all kills (118 of 160, and 102 of 141) were medium warships, mostly overtime hunters (2 every 30 s). That pushed the bot to level 20+ instead of home. Removed along with the clock.
4. **There is no downtime after the opening.** The longest quiet stretch in a 20–25 minute voyage was **12 s**. The model said the same thing, and the live run confirms it.
5. **Perfect trims are nearly free.** The window is 0.8 s, from 0.1 s before the peak to 0.1 s after it. Even with 0.18–0.7 s human reaction time, the bot hit 344 perfect trims to 5 good.
   - A real person is less attentive than a bot, so their rate will be lower. Still, the window could tighten to about 0.6 s, so "perfect" means something.
6. **Cards are good early and stale late.** From level ~17, offers are mostly Sail Master, Long Mortar, Sharp Rudder, Grappling Hooks, Spotter and Fair Winds. The strong pool runs out, and the bot "picks the least bad".
7. **Ships wedged between rocks** (seen several times while watching; the clearest case, run 1 at about 850–1500 s: speed 0, full sail, 5 obstacles within 110 m, stuck for about 10 minutes).
   - Cause: at full sail the hull kept driving into the rock and the mesh contact stopped it turning; there is no reverse. Rock clusters left hull-sized pockets, and features from different routes could land a crack apart. **Fixed**, see below.

### Tuned after the live run

- **Heavy Shot and Quick Hands stop being offered after about 4 stacks** (damage ×2, reload ×0.53). This is a small change that takes the edge off the runaway, and it compiled clean.
- **No run clock.** Overtime, hunters and the "out of time" banner are removed.
- **Ships can't wedge on rocks.** Touching a rock cuts drive to 3 m/s, pushes the hull away and allows the full turn rate, for players, AI and co-op alike.
- **Safer rock layouts.** Reefs are packed into one lump (no pockets). Gates leave a 17–29 m clear gap. Every feature, wreck and island keeps 35 m of open water from anything already placed, including earlier routes.
- **Bot:** backs away from the nearest obstacle after 2.5 s stuck, and logs stuck events, stuck time and time aground.
- The earlier tunings stay as they are: waves grow every 3 minutes, the first card comes at 30 s, and the dead cards are rarer.

### Recommended next changes (your call)

1. **Re-run the bot** to measure the new rules: no clock, rock fixes, stack caps. It now records time stuck and time aground.
2. **Scale enemies with the run, not just the target number**, so the friction lasts past level 10 now that overtime is gone.
3. **Calm water for 25 s after each target, with no waves.** This gives the relax beat that is missing (finding 4).
4. **A perfect trim window of 0.6 s.** And sailing XP that grows with the run, so it stays relevant.
5. **Late-game cards.** Duo cards and a reroll earned from perfect trims fix the stale late offers (finding 6).

---

# Part 2: the mathematical playtest (24 Dec)

## How this test was run, and its limits

The plan was a live playtest. An autopilot (`Assets/Naval/Scripts/Run/PlaytestBot.cs`) would sail, fight, trim gusts and pick cards like a reasonable player, and time everything.

The bot is written and its code matches the game's API. But **Unity froze during the compile that added it.** The editor process stopped responding, every one of its 223 threads was waiting, it used no CPU, and it ignored both the MCP bridge and window messages. I did not force-quit an editor I hadn't started, since it may hold unsaved work. So no live runs happened.

Instead I did what you also asked for: **played it mathematically.** `Tools/Playtest/runsim.py` replays a run in 0.25 s steps, using the game's own numbers:

- hull stats, enemy HP per size and navy, Toughness;
- spawn lists, wave timer and growth;
- XP curve and kill XP;
- gust timings and trim XP;
- the upgrade timer and the exact card weights and conditions.

It ran 1,500 runs per policy:

- **Cautious:** head home as soon as the haven opens after 3 targets.
- **Greedy:** raid 5 targets first.

**What is real and what is a guess.** Everything that comes from code is exact. Five things are guesses about human play, and the absolute numbers depend on them:

- player hit rate: 65%
- enemy volley hit rate: 18%, plus 35% wild volleys
- share of time a broadside faces an enemy: 70%
- enemies firing at you at once: 3
- how fast wave ships close while you fight: 30% of your speed

I calibrated these until the results looked plausible. Even so, the model is harsher than real play. It doesn't sail away from waves cleverly, and it fights everything in range. **Trust the comparisons and the code-only numbers. Don't trust the absolute escape rates.**

## The numbers

These are medians from 1,500 runs per policy, in game seconds. The "Now" column is the current values; "Tuned" is after the changes below.

| | Now (cautious) | Tuned (cautious) | Now (greedy) | Tuned (greedy) |
|---|---|---|---|---|
| Escape rate | 13% | **40%** | 6% | **19%** |
| Run length | 14.3 min | 16.2 min | 14.8 min | 19.4 min |
| Targets beaten (mean) | 1.5 | 2.3 | 1.8 | 2.9 |
| Time per target | 243 s | 205 s | 238 s | 206 s |
| Time sailing (not fighting) | 80 s | 119 s | 79 s | 121 s |
| Time in combat | 89% of the run | 87% | 90% | 88% |
| Longest single fight | 9.3 min | 7.5 min | 9.4 min | 8.9 min |
| Quiet time (no enemy within 400 m) | 40 s, all at the start | same | same | same |
| Time below 35% hull | 132 s | 92 s | 139 s | 119 s |
| Time below 15% hull | 44 s | **17 s** | 46 s | 35 s |
| First combat | 68 s | 68 s | 68 s | 68 s |
| First level ready | 24 s | 25 s | 24 s | 25 s |
| First card in hand | 45 s | **30 s** | 45 s | 30 s |
| Cards picked per run | 15 | 16 | 16 | 18 |
| Upgrade moments with no level ready | 2.3 | 2.9 | 2.4 | 3.2 |
| Wait from level-up to choosing | 29 s per level | 29 s | 30 s | 30 s |
| XP from combat vs sailing skill | 89% / 11% | 89% / 11% | 90% / 10% | 91% / 9% |
| Runs that upgraded the hull | 85% | 89% | 85% | 90% |

**Levels arrive at** 24 s, 62 s, 94 s, 120 s, 154 s, 193 s, 238 s and 294 s. That's a level about every 35 s early on. Cards only come every 60 s, so a level-up usually sits banked for about half a minute.

### The one number that matters most: wave pressure

This is exact arithmetic from `SpawnWave`, not a guess. It's the enemy hull that waves add per second, compared with how much a sloop can sink.

| Minute | Old waves | Tuned waves |
|---|---|---|
| 0–1 | 5 hp/s | 5 hp/s |
| 2–3 | 9–10 hp/s | 5.5 hp/s |
| 4–5 | **15 hp/s** | 10 hp/s |
| 6–7 | 21–22 hp/s | 15–16 hp/s |
| 8+ | 26 hp/s | 17–21 hp/s |

The sloop's ceiling is 14 hp/s, and that needs every ball to hit, all the time. Realistically it's about 5 hp/s, or about 8 hp/s with Gun Crew.

**With the old values, by minute 4 the sea was adding ships faster than a perfect player could sink them.** Waves are meant to be outrun (sloop 16 m/s vs. pursuers ~14 m/s). But every target fight forces you to stop, so the target fights grew into 4-minute brawls.

## How it feels

These are read from the numbers and from my own earlier sessions sailing it.

- **The opening is good.** There are 68 s of open water before the first fight: you trim gusts, level up at 24 s and spot dolphins. That's the "calm" beat the research says you need. But it is the *only* calm in the run. After it, the model never spends 8 seconds in a row without an enemy within 400 m.
- **The middle has no breathing room.** Combat is 87–90% of the run. Targets take 3.5–4 minutes because waves keep joining. Your attention span is fine with intensity, but this is a wall, not a rhythm. Left 4 Dead's director, Dome Keeper and Brotato all build in a relax beat after a peak. You only get one at the start, plus 5 seconds after each target.
- **Health is tense in a good way, until it isn't.** About 2 minutes per run below 35% hull is good friction: it's where Oak Planking and the Carpenter earn their place. But 45 s below 15% (old values) means a long "about to sink" stretch with nothing to do about it.
- **Levels feel fast, and cards feel slow.** You level about every 35 s, but you only choose every 60 s, so the "LEVEL UP" moment goes flat. You wait about 30 s to spend it. The first card arrived at 45 s even though the level was ready at 24 s.
- **Sailing skill is a nice side dish but not a meal.** Trims give about 11% of all XP. That's enough to feel, but in fights you skip a third of gusts, so the skill fades exactly when the game gets loud.

## The cards: are they what you need?

**Pick rate** means: when the card was offered, how often a sensible player took it. It's measured over about 23,000 simulated offers.

| Card | Pick rate | Verdict |
|---|---|---|
| Gun Crew (autobroadside) | 99% | Must-pick. Frees you to steer and trim. Fine as the run's first big moment. |
| New Hull | 91% | Must-pick from level 3. A great "number goes up" moment (more guns, hull and hold, a full rebuild). |
| Mortar Crew | 86% | Strong. Only appears after New Hull. |
| Bow Gunners | 73% | Good. |
| Quick Hands, Heavy Shot | 55–71% | Solid filler. Never exciting. |
| Oak Planking, Carpenter | 42–56% | **Exactly right.** Picked when hurt, skipped when healthy. This is what a situational card should look like. |
| Extra Guns | 47% | Fine. |
| Swivel Gunners | 38% | Fine. |
| Fire Shot | 26–29% | Weak. 15% more damage over time doesn't compete. |
| Fair Winds | 19–21% | Situational: it helps you outrun waves, but players don't see that. |
| Deep Hold | 27–38% | Only matters when the hold is full. |
| Spotter | 11–15% | Weak. You must aim to mark, which crews then ignore once dead. |
| Sail Master | 7–10% | Weak, in a game where you'd want sailing to be the skill. |
| Iron Ram / Spiked Ram | 3–9% | Almost never taken. The ram doesn't fit a broadside game unless it gets a payoff. |
| Swivel Mounts, Chase Guns, Deck Mortar (manual versions) | 1–4% | **Dead.** They compete with their own automatic versions and with steering. |
| Sharp Rudder, Grappling Hooks, Long Glass, Long Mortar | 0–1% | **Dead.** |

About 7 of the 24 cards are "dead" in most offers. A whole offer of three dead cards is rare (0.4–0.6 per run). But an offer with only one live card is common, and that turns a choice into "click the obvious one".

## What I tuned (small, safe, reversible)

1. **Waves grow every 3 minutes instead of every 2.** The maximum per wave is now 4 (was 5), and medium ships phase in over 10 minutes (was 8). This is in `RunDirector.SpawnWave`.
   - Model result: escape rate ×3, time per target −16%, time at critical hull −60%.
   - Overtime hunters are unchanged, so the clock still bites.
2. **First upgrade moment at 30 s (was 45 s).** This is in `UpgradeDirector.firstMomentAfter` and the scene value. The research is clear that a build must start in the first 30–45 s. You still choose once a minute after that, as you asked earlier.
3. **The three dead-weight cards show up less.** Grappling Hooks, Sharp Rudder and Deep Hold now have weight 0.6 instead of 1, so live cards fill more of each offer.

All three are uncommitted. **Unity hasn't compiled them yet.** It was frozen the whole time. The edits are small and use existing names only.

> Note: I edited `firstMomentAfter` in `NavalCombat.unity` while the editor held the scene. If Unity saves the scene from memory, it may put 45 back. If so, set it to 30 in the inspector (UpgradeDirector).

## Research in one breath

Sources: Vampire Survivors, Brotato, Dome Keeper, Left 4 Dead, Risk of Rain 2, Slay the Spire, Hades, Halls of Torment, Balatro.

- **Reward rhythm.** The genre gives a small reward every 15–25 s and a real choice every ~60 s. You already have the 60 s choice. You lack the in-between trickle.
- **Peak → relax.** Every good one schedules a rest after the peak. Brotato has an untimed shop after each wave. Left 4 Dead's director goes quiet after a peak. Dome Keeper uses calm mining on a soft clock.
- **Cards.** Offer 3 (you do). Skips, rerolls and banishes should be *earned*, not free. Track pick rate per card, as Slay the Spire's devs did (done above). Use synergy keystones that appear when you own two parts (Hades duos). Commons should be additive, and ×multipliers only rare.
- **Thresholds beat percentages.** +20% damage only *feels* like something when it changes "3 volleys to sink a sloop" into "2".
- **Friction is fine if it is readable.** Show what's coming: Brotato shows the elite waves ahead of time.

## Suggestions, ordered by size

**Tiny (an hour each)**
1. **Calm water after each target.** After a target is beaten, hold waves for 25 s and give a fat gust (double trim XP). It's the relax beat you're missing, and it makes "target beaten" feel like a breath.
2. **Bank the level-up as a visible "card ready" pip** next to the timer, and show the countdown to the next upgrade moment. The 30 s wait then becomes anticipation instead of something you forget.
3. **Merge manual guns into their crew cards.** Drop Swivel Mounts, Chase Guns and Deck Mortar from offers once the matching crew card exists. Or drop them entirely: four dead cards gone.
4. **Make Fair Winds read as "outrun waves"**, e.g. "+8% speed — pursuers fall behind".

**Small (an afternoon)**
5. **A reroll you earn by sailing.** Every 3 perfect trims gives one *Fresh Wind* token, and you spend it to reroll an offer. That fixes dead offers *and* makes sailing skill matter in fights.
6. **Ram with a payoff.** Ramming a ship below 30% hull sinks it outright and gives double loot. That makes it a finisher, not a weapon.
7. **Threshold card text.** Show "Heavy Shot: sloops now sink in 3 broadsides (was 4)". That's the cheapest number-go-up trick there is.

**Medium (a day or two)**
8. **Elite target on the chart.** One of the 3 targets is marked elite: tougher, with a guaranteed New Hull or rare card. It's risk you can plan for.
9. **Duo cards.** For example, Fire Shot + Heavy Shot unlocks *Hellfire Broadside*, and Gun Crew + Spotter unlocks *Disciplined Fire*. These appear only once you own both parts. They give runs a goal past "take Gun Crew".
10. **Push-your-luck haven.** Once it opens, each extra target beaten adds +50% trinkets, but you lose half if you sink. The greedy policy got 19% escapes vs 40% for cautious, so that's already a real gamble. It just needs to pay.
11. **Port Ledger meta.** Spend trinkets on small permanent bonuses (+1 reroll, +5% hull), with a "next unlock" bar. Every run pays something.

## To run the live bot when Unity is back

1. Restart Unity. It will compile `PlaytestBot.cs` and the tunings.
2. Back up trinkets: PlayerPrefs `PirateRun.Trinkets`. Runs add trinkets, so restore it afterwards.
3. Enter Play mode and call `Naval.PlaytestBot.Begin(4, 2.5f)`. It plays 4 runs at 2.5× speed, alternating cautious and greedy, and writes `Logs/Playtest/run_N.json`. Each file has timers, XP by source, every card offer with its scores and the pick, mission times, and health samples every 5 s.
4. To rerun the model: `python Tools/Playtest/runsim.py 1500 now` (or `tuned`). The calibration guesses can be overridden with the environment variables `ACC`, `HIT`, `ARC`, `SH` and `CL`.

# Part 3: live run with infamy, blessings and the new cards (2026-12-25)

3 voyages at 2.5× speed; the 20-minute hard limit stopped the 3rd. Logs: `Logs/Playtest/run_1..3.json`, `bot.log`.

| Run | Policy | Result | Game time | Targets | Level | Sunk (HUD) | Hull <40% |
|---|---|---|---|---|---|---|---|
| 1 | greedy | gave up (too long) | 1500 s | 1 | 20 | 102 | 29 s |
| 2 | cautious | **sunk** | 769 s | 2 | 15 | 66 | 41 s |
| 3 | greedy | stopped by time limit | 365 s | 1 | 11 | 33 | 0 s |

- **Infamy works as a clock without a clock.** Run 2 was comfortable up to about 40 kills (infamy 65%), then
  hull swung 100% → 55% → 0 and the ship sank at 66 kills with infamy maxed. That is the curve we want.
  Run 1 still survived at 100 kills, because a level-20 greedy ship outscales it; a second slope after
  60 kills (or bigger packs) would close that gap.
- **Targets are still slow for the bot:** 1 target in 1500 s in run 1. It spends the time fighting packs
  instead of finishing the target. That is mostly the bot, but worth watching with a real player.
- **Blessings:** 11 across ~32 upgrade moments (about 34%, as expected with 20% base and a lucky trinket
  or two). 10 of 11 were "enemies on your stern": the chase check counted any enemy behind within 220 m,
  forts and passed ships included. **Fixed:** a chaser must now be an enemy ship within 150 m, astern,
  heading our way and not falling behind. Low-hull and outnumbered blessings now get their turn.
- **New cards picked:** Plunderer 3, Iron Bands 3, Running Wind 2, Salvager 1, Last Stand 1.
  Copper Sheathing and Lucky Coin were never picked (offered rarely and scored low by the bot).
- **Rocks:** 4–16 unstick events a run, 5–19 s aground in total. Better than before, not zero.
- **Known bot bug:** in run 1 its own sunk/damage counters stopped at 21 while the HUD reached 102,
  so run 1's damage numbers are unreliable. Runs 2 and 3 agree with the HUD.
- The golden wind change was not checked by eye; the bot can't judge looks. Please look at it at the helm.
