# Playtest report: 24 Dec 2026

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
