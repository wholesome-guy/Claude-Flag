# JACKDAW balance reference (current numbers, before the balance pass)

Read from the code on 26 Dec 2026. Nothing was changed. File:line refs are under `Assets/Naval/Scripts/`.

**Display scale:** the game shows hull, damage and XP **10× larger** than the code (`UI/Num.cs:12`). A code value of 220 hull appears as **2,200**. Tables below give code values, with the shown value in brackets where it helps.

## 1. How enemy ships spawn

`Combat/EnemySpawner.cs` is **unused** (dead code). Every ship comes through `RunDirector.SpawnShip`.

### Multipliers that affect spawns
| Multiplier | What it does |
|---|---|
| **Mission number** (toughness) | Hull ×(1 + 0.2 per mission): M1 1.0, M3 1.4, M6 2.0, M10 2.8. **No cap** (`RunDirector.cs:808`) |
| **Infamy** (ships sunk this run) | Hull +2% per ship sunk, up to **+90%** at 45. Also improves their aim and reload up to: spread ×0.45, wild volleys 35% → 8%, reload ×0.75 (mortar ×0.7). Counts every enemy death, even ones a monster or rival sank. The tooltip wrongly says +120% |
| **Run time** (minutes) | Roaming pack size and how often they are Medium (see below) |
| **Missions completed** | Pursuer group size, and flagships in pursuers |
| **Nation** | Hull, speed, guns, tactic (section 2). Penguin and Dolphin packs get +2 ships |
| **Flagship** | Damage per ball ×1.4, reload ×0.85, every extra weapon its nation can carry |
| **Tutorial** | Hull ×0.6, aim ×1.8 worse, reload ×1.5 slower, no packs |
| **Playground, monster or ghost target** | No patrols, packs, rivals or pursuers |
| **Player count (co-op)** | **No effect at all** on count, hull or damage |
| **Weather / storm** | No effect on spawns |
| **Enemy damage** | **Never scales** with mission or infamy; only the flagship ×1.4 |

### Sources of enemy ships
| Source | When | How many | Cap? |
|---|---|---|---|
| **Patrols** | Laid along each leg at 30%, 55% and 80% of the way | 3 groups of 2-3 (Small, Small or Medium, +Small; 3 per group from M2) = **6-9 per leg**. Never cleaned up | No |
| **Roaming packs** | Every **40 s**, from 40 s after setting sail. Skipped within 700 m of a ghost or monster target | 0-3 min: 1-2 ships; 3-6 min: 2-3; 6-9 min: 3-4; 9+ min: 4. Medium chance = minutes/10 (100% from 10 min). Never Large. Spawn 260-340 m behind you | Only source that checks the **18 alive** cap |
| **Pursuers** (avengers) | 10 s after each target is cleared; the haven stays locked while they live | ≤1 done: 2 Small; 2: Small + Medium; 3: 2 Medium; 4+: +1 Large (35% flagship from 6). Hunt from 5,000 m | Max 6 alive |
| **Escort raiders** | First at 15 s, then every **30 s** while towing | 2 ships (3 from M3; the first is Medium from M3) | **No** |
| **Tortuga siege** | On arrival, then at 22, 46, 70 and 94 s | 3 (4 from M3) on arrival, then 2 (3 from M3) each wave. First ship Medium (Large from M3) | No |
| **Rivals** | At monster and ghost targets | 2 ships (Large + Medium from M3); fight the boss, turn on you within 130 m | No |
| **Target ships** | At the target | See below | No |

### Which target you get (`RunDirector.cs:306`)
| Target | M1 | M2 | M3+ |
|---|---|---|---|
| Convoy, Fleet, Fort, Treasure, Cove | 20% each | 11.3% each | 8.5% each |
| Ghost fleet | 0 | 11.3% | 8.5% |
| Escort | 0 | 18% | 13.5% |
| Tortuga | 0 | 14% | 10.5% |
| Leviathan, Giant Whale, Kraken | 0 | 0 | 8.3% each |

Note: the existing **Fort** target (a gun fort to sink, 600 hull, 6 guns) is still in the game. What we cut was the separate "mortar fort siege" idea.

### Ships at each target
| Target | Ships |
|---|---|
| Convoy | 3 merchants (Large, Medium, Small) + 3 navy guards |
| Fleet | Lead (Flagship from M4, 50% at M3, else Large), 2 Medium, 1-2 Small |
| Treasure | Merchant flagship + 2 guards; **150 s** storm timer |
| Cove | 4-5 ambushers among rocks |
| Fort | Fort (600 × toughness × infamy) + 2 ships |
| Ghost | Ghost lead (Flagship from M3) + 2 Medium + 2 rivals |
| Monster | 1 boss + 2 rivals |
| Escort | Prize (Merchant Large, hull ×1.6 × toughness) + 3 guards |
| Tortuga | Turtle 2,600 × toughness hull + siege waves for 110 s |

**Biggest finding:** there is **no limit on how many ships may attack one player**. Every ship in range targets the nearest captain. Only roaming packs check the 18-ship cap; patrols, raiders, siege waves, rivals and pursuers ignore it. This is the "too many ships at once" from Playtest 11.

## 2. Enemy AI and the behaviour of each nation

### Shared behaviour (`Combat/EnemyShipAI.cs`)
- **Patrol:** wanders within 160 m of its guard point at half sail.
- **Targeting:** every 1.5 s it picks the nearest captain within its engage range: 280 by default, 450 for roaming waves, 400 for raiders, 300 for besiegers and rivals, 5,000 for pursuers. Once committed, it chases to 1.4× that range.
- **Steering:** keeps 45 m from other ships and steers round rocks. Rammers don't avoid their target.
- **Broadside:** fires when you are 25-210 m away and within 22° of its beam.
  - Reload 7 s (×0.9-1.2). A red lane warning shows 1.0 s before the volley.
  - 3° spread. 35% of volleys are "wild" (3× spread, bad lead).
- **No shared retreat at low health:** enemies fight to the death, apart from the Merchant, the Octopus and the Pufferfish.
- **Enemies have no hull regen.**

### Enemy hulls (`Ship/ShipFactory.cs`)
| Size | Base hull | Guns per side | Top speed | Turn |
|---|---|---|---|---|
| Small | 120 (1,200) | 4 | 14.1 m/s | 21°/s |
| Medium | 190 (1,900) | 6 | 13.2 | 17.5 |
| Large | 300 (3,000) | 8 | 12.3 | 14 |
| Flagship | 900 (9,000) | 12 | 11.1 | 11.2 |

- Hull is then × the nation's HP multiplier × mission toughness (+20% per mission) × infamy (+2% per ship you've sunk, up to +90% at 45 sunk).
- **Flagships:**
  - damage ×1.4 and reload ×0.85
  - every extra weapon their nation can carry
  - tricks ×1.6

### Extra weapons (rolled at spawn; Small ×0.7, Large ×1.3, Flagship ×10)
| Weapon | Damage | Reload | Range |
|---|---|---|---|
| Swivel | 5 (50) | 2.6 s | under 110 m |
| Chase guns (2) | 6 (60) each | 5 s | under 230 m, ahead; 0.7 s warning |
| Mortar | 12 (120), radius 9 m | 11 s | 60-300 m, deliberately poor lead |
| Barrels | 16 (160) | 9 s | under 110 m, behind; fire, fragment or oil |

**Rams** do closing speed × 11 per m/s (15 for Elephant and Whale, 19 for Narwhal). Only Ram, Lance and Breach ships carry one.

### Per nation
"Dmg" is per cannonball, in code (shown) units. Unless listed, a nation keeps the defaults: preferred range 80 m, reload 7 s.

| Nation | Tactic | HP× | Speed× | Dmg | Special |
|---|---|---|---|---|---|
| Eagle | **Stern:** swings behind you, avoids your broadside arc, circles at 85 m | 1.0 | 0.88 | 5.5 (55) | |
| Lion | **Duel:** full sail straight at you, then circles broadside at 50 m; reload 6 s | 1.3 | 0.88 | 6 (60) | |
| Rhino | **Ram:** charges your predicted position (1.0 s ram warning), peels off for 5-7 s, comes again | 1.15 | 0.95 | 4 (40) | Ram 11/(m/s) |
| Merchant | **Flee:** runs at full sail, half the guns | 0.75 | 0.75 | 3 (30) | |
| Crocodile | **Ambush:** waits broadside-on with sails furled until you are within 130 m, then duels | 1.1 | 0.84 | 6 (60) | |
| Bear | **Duel** | 1.5 | 0.72 | 8.1 (81) | Hardest-hitting guns |
| Deer | **Stern** | 0.8 | 0.99 | 5.5 (55) | |
| Tortoise | **Snipe:** holds 120-240 m, backs off if you close | 1.8 | 0.55 | 5 (50) | 90% mortar chance |
| Cat | **Circle** at 70 m; reload 5.5 s | 0.95 | 0.92 | 4.5 (45) | 85% swivel chance |
| Crane | **Snipe** | 0.9 | 0.84 | 5 (50) | Mortar 70%, chase guns 80% |
| Leopard | **Stern** | 0.9 | 0.97 | 5.5 (55) | |
| Spider | **Trap:** sails to 120 m ahead of your bow and crosses your path | 0.95 | 0.92 | 4 (40) | Always carries barrels |
| Elephant | **Ram** | 1.4 | 0.86 | 4 (40) | Ram 15/(m/s) |
| Giraffe | **Snipe** | 1.0 | 0.84 | 5 (50) | 95% chase guns |
| Scorpion | **Sting:** keeps its stern to you at 120 m | 1.1 | 0.88 | 4.5 (45) | Always a mortar (14, reload 6 s); claws 45 (450) within 3.5 m of your hull, every 1.4 s |
| Peacock | **Dazzle:** circles at 75 m; reload 5 s | 0.85 | 0.92 | 4 (40) | When hit (9 s cooldown): 4 swivel shots of 14 (140) at everyone within 110 m |
| Crab | **Pinch:** duels at 28 m | 1.6 | 0.70 | 5.5 (55) | Claws 45 (450), like the Scorpion |
| Shark | **Hunt:** goes for the pirate with the lowest hull % within 480 m; charges below 50% | 1.0 | 1.04 | 5 (50) | The charge has **no ram fitted**, so it does no ram damage |
| Dragon | **Burn:** duels at 55 m; every ball sets fires (4 dps for 6 s) | 1.3 | 0.84 | 4.5 (45) | Fire breath within 30 m: 28 (280) every 0.5 s for 3 s of each 8 s = 56 dps |
| Penguin | **Pack:** sails in formation, then the flock fires together; waves get +2 ships | 0.7 | 0.95 | 3.5 (35) | Synchronised volleys |
| Whale | **Breach:** ram logic | 2.2 | 0.71 | 5 (50) | Ram 15/(m/s); spout every 6-9 s shoves you, 60 (600) within 12 m |
| Dolphin | **Skirmish:** circles fast at 50-120 m, weaving | 0.75 | **1.14** | 3.5 (35) | Fastest nation; 90% swivels |
| Narwhal | **Lance:** backs off to about 260 m, then sprints at ×1.45 speed | 1.15 | 1.0 | 4 (40) | Ram 19/(m/s): about 410 (4,100) at full sprint, nearly 2× your starting hull |
| Sabertooth | **Pounce:** lurks, can't fire until you pass it, then sprints ×1.35 for 9 s | 1.2 | 0.97 | 6.5 (65) | |
| Octopus | **Ink:** snipes at 90 m; retreats for 6 s after losing 12% hull | 1.1 | 0.88 | 4.5 (45) | Ink cloud is visual only |
| Pufferfish | **Puff:** duels at 45 m | 1.3 | 0.75 | 5 (50) | Below 50% hull it takes ×0.67 damage; spikes 35 (350) within 4 m |

Non-nations: Ghost HP ×1.3 (circles); Leviathan ×4.5; Giant Whale ×6; Kraken ×4; Tortuga 2,600 (26,000) × toughness.

## 3. XP curve

**XP to the next level** (`Run/Captain.cs:61`): levels 1-10 use 40 + 18(L-1) + 5(L-1)²; from level 11 it is 607 + 60(L-10). Shown values are ×10.

| Level | XP to next | Total to reach the next level |
|---|---|---|
| 1 | 40 | 40 |
| 2 | 63 | 103 |
| 3 | 96 | 199 |
| 4 | 139 | 338 |
| 5 | 192 | 530 |
| 6 | 255 | 785 |
| 7 | 328 | 1,113 |
| 8 | 411 | 1,524 |
| 9 | 504 | 2,028 |
| 10 | 607 | 2,635 |
| 11 | 667 | 3,302 |
| 12 | 727 | 4,029 |
| 13 | 787 | 4,816 |
| 14 | 847 | 5,663 |
| 15 | 907 | 6,570 |

**Where XP comes from**
- **Kills:** Small 50, Medium 95, Large 170, Flagship 420.
  - Merchant ×0.7.
  - × mission toughness × infamy.
  - × (1 + 0.12 per extra weapon type).
  - The nation's own HP multiplier doesn't count, so a Whale (×2.2 hull) is worth the same as a Penguin (×0.7). Sea-monster bosses give normal flagship XP.
- **Targets:** Tortuga saved 220 × toughness plus a full heal; prize delivered 180 × toughness.
- **Loot:** 3 XP per cargo unit (9 with Salvager).
- **Sailing:** perfect trim 15, good trim 5, close shave past a rock 8-30.
- **Co-op:** the killer gets 100% and every other captain still afloat gets 30%. If a rival navy, monster or rock made the kill, everyone gets 50%, solo too.

**What a level gives:** +4% gun damage, +2% max hull (not a heal), and 1 card pick. Picks wait for the next upgrade moment (30 s into sailing, then every 60 s). There are no rerolls.

## 4. How enemies attack the player

See section 2 for each nation's guns and tricks. In short:
- **Broadsides** at 25-210 m with a 1.0 s red lane warning.
- **Chase guns** ahead, **swivels** close, **mortars** at 60-300 m, **barrels** dropped behind them.
- **Rams** from Rhino, Elephant, Whale and Narwhal. Ram damage = closing speed × rate.
- **Close-range tricks:** dragon breath, claws, spikes, spout, Peacock burst.
- Each infamy point makes them more accurate and faster to reload. At full infamy (45 ships sunk): spread ×0.45, wild volleys 35% → 8%, reload ×0.75.


### Bosses
Boss hull = 900 × the nation's multiplier × toughness × infamy. Bosses are immune while more than 5 m under the surface.

| Boss | Hull at M3, no infamy | Attacks |
|---|---|---|
| Leviathan | 5,670 (56,700) | Dives for 9 s (immune), surfaces for 8 s. **Bite 240 (2,400)** within 14 m on surfacing; 18 m warning disc. Ram 22/(m/s) |
| Giant Whale | 7,560 (75,600) | Spout every 6-9 s, 50 (500) within 14 m. **Leap slam 220 (2,200)** within 30 m, with a red disc for the whole flight. **Rise from below 120 (1,200)** within 22 m, 1.2 s warning. Ram 26/(m/s) |
| Kraken | 5,040 (50,400) | Tentacle every ~4.2 s (faster when hurt), reach 170 m, 2.1 s warning. **Slam 95 (950)** and holds you 3 s. **Grab** (35%): 133 (1,330) over 4 s, dragged under. Ink dive at 67% and 34% hull. Only the head can be hurt |
| Ghost fleet | Ghost ships ×1.3 hull | Normal guns; visible only within 150 m or in lightning |
| Fort | 600 × scaling | 6 guns, 8 (80) each, every ~5 s, range 280 m, no warning |

**Hits that nearly one-shot a starting Sloop (220):** Leviathan bite 240, whale slam 220, a full-sprint Narwhal ram (about 410). Dragon breath kills a Sloop in about 4 s.

## 5. Player stats at the start

The run starts on a **Sloop** (`Run/ShipLoadout.cs:19`). Shown values in brackets.

| Stat | Value |
|---|---|
| Hull | 220 (2,200), +2% per level |
| Regen | 4/s (40/s), only after 6 s without a hit (full again in about 55 s) |
| Speed | half sail 8.5 m/s, full sail 16 m/s; perfect trim ×1.3 for 5 s |
| Turn | 30°/s (faster with sails furled) |
| Cargo | 100 |
| Broadside | 5 guns a side, 9 (90) per ball, reload 3.2 s, 80 m/s |
| Barrels | fire barrels, 18 (180), reload 6 s |
| Swivels, chase guns, mortar | not fitted (cards, or the Brig and Frigate) |
| Ram | not fitted (needs the Iron Ram card or the Old Hook trinket) |
| Lives | none: the run ends 4 s after every captain sinks |
| Healing between targets | none; the next target comes 5 s after the last falls |

**Upgraded hulls (New Hull card)**
- **Brig:** 340 (3,400) hull, 7 guns a side, swivels.
- **Frigate:** 480 (4,800) hull, 9 guns a side, swivels, chase guns and a mortar.

**Player Sloop against a Small enemy at mission 1**
- Hull: 220 for you against 84-180 for them, and they have no regen.
- Broadside: 14 dps for you against about 3-4 dps for theirs.
- Handling: you are faster and turn better than almost every nation.

So early danger comes from **numbers, rams and tricks**, not from their guns.

## 6. Trinkets (54)

Defined in `Run/Trinkets.cs:29-95`. Each one changes `ShipLoadout` fields once, at Set Sail.

**Slots and stacking**
- 3 base slots, hard cap 6. Bags add slots, and a bag can always be put on even when the slots are full.
- Copies stack: a worn trinket applies once per copy owned, up to 3 times, multiplicatively. Extra bag copies don't add slots, but their other effects do stack.

**Earning trinkets** (`RunDirector.End`, `Run/RunDirector.cs:460-512`)
- Trinkets are rolled **once, at the end of the run**, for the whole crew:
  - 1 per target beaten;
  - on escape, +1, plus 1 per 40 cargo brought home by the captains who escaped.
- Tier odds: Common 60, Rare 28, Epic 10, Legendary 2.5 (out of 100.5).

**When trinkets break**
- **Trinkets you already own or wear are never lost.** Only the newly found ones can break.
- **The run ends when no captain is still at sea:** every captain has either escaped to the haven or sunk.
  - If **at least one** captain escaped, the run counts as **escaped** for the whole crew.
  - If **nobody** escaped (everyone sunk), it counts as **lost** after 4 s.
- **Escaped, nobody sunk:** every trinket found survives.
- **Escaped, some crewmates sunk:** each trinket found has its own break chance, set by the **share** of the crew that sank (a straight line between these points):

  | Share of crew sunk | Break chance per trinket | Example |
  |---|---|---|
  | 0 | 0% | |
  | 1/4 | 10% | 1 of 4 |
  | 1/3 | 15% | 1 of 3 |
  | 1/2 | 25% | 1 of 2, or 2 of 4 |
  | 2/3 | about 32% | 2 of 3 |
  | 3/4 | 35% | 3 of 4 |

  The chance would reach 45% with everyone sunk, but then nobody escaped, so the "everyone sunk" rule below applies instead. A crew of 2 losing 1 has the same odds as a crew of 4 losing 2.
- **Everyone sunk:** exactly half the trinkets found (rounded up) break; the rest are kept. There is no escape bonus or cargo trinkets, and all cargo is lost (no goods for the shop).
- **Solo:** escaping keeps every trinket found; sinking breaks half of them. There is no in-between.

**How it works in co-op**
- **One shared roll for the crew.** The host rolls the trinkets and the breaks, then sends the result. **Every player gets a copy of every surviving trinket**, so the whole crew finds the same set (`NetWriteResults` / `NetReadResults`, `:1224-1240`).
- **A captain who sank still gets the trinkets** if any crewmate escaped. Their sinking only raises the break chance for everyone.
- **Cargo:** only captains who escaped count toward the bonus trinkets and the goods. A sunk captain's cargo is scattered as crates at sea.
- **Crew size** is counted when the crew sets sail. With more players, each loss is a smaller share, so it costs less: 1 of 4 lost is 10%, but 1 of 2 lost is 25%.
- Not checked in code: how a crewmate who disconnects mid-run is counted.

**Haven shop**
- Cargo you bring home opens as 1 crate per 10 cargo, rounded up. Crate weights: Wood 30, Metal 22, Cloth 22, Spices 14, Gold 8, Gems 4.
- 6 items, restocked after every escape: 1 Epic or Legendary, 2 Rare, 3 Common or Rare.
- Prices: Common 10 A + 6 B; Rare 14 A + 8 B + 6 Spices; Epic 16 A + 10 Spices + 6 Gold; Legendary 12 Spices + 10 Gold + 5 Gems. A and B are Wood, Metal or Cloth.

| # | Trinket | Tier | Effect | Notes |
|---|---|---|---|---|
| 1 | Lucky Compass | C | Raid target distance ×0.85 | Never stacks; only the host's counts |
| 2 | Gunner's Earring | C | Reload ×0.9 | |
| 3 | Carved Figurehead | C | Hull ×1.15 | |
| 4 | Sea Glass Charm | C | Cargo +20 | |
| 5 | Storm Feather | C | Speed ×1.06 | |
| 6 | Barnacled Bell | C | Rock damage ×0.5 | |
| 7 | Iron Rivets | C | Damage taken ×0.92 | |
| 8 | Brass Anchor | C | Turn ×1.1 | |
| 9 | Powder Horn | R | Damage ×1.1 | |
| 10 | Rum Flask | R | Regen +20/s | Out of combat only (6 s after the last hit) |
| 11 | Weathered Sextant | R | Sailing-skill XP ×1.25 | |
| 12 | Old Hook | R | Ram fitted | Copies wasted; blocks the Iron Ram card |
| 13 | Mermaid's Scale | R | Luck +10, speed ×1.05 | |
| 14 | Kraken Tooth | R | Heal 3% hull per kill | |
| 15 | Cursed Doubloon | R | XP ×1.15 | |
| 16 | Admiral's Spyglass | R | Mortar range ×1.25 | Useless without a mortar |
| 17 | Powder Keg | R | Barrel damage ×1.3 | |
| 18 | Tarnished Medal | E | +1 level at sail | Never stacks |
| 19 | Sea Goddess Idol | E | Luck +20 | |
| 20 | Captain's Logbook | E | +1 card offered | ×3 = 6 cards, but keys only pick 1-4 |
| 21 | Gold-Beaked Parrot | E | Kill XP ×1.3 | |
| 22 | Poseidon's Trident | L | Damage ×1.25, reload ×0.9 | |
| 23 | Davy Jones' Heart | L | Hull ×1.3, regen +40/s | Regen out of combat only |
| 24 | Pirate King's Crown | L | XP ×1.4, luck +20 | |
| 25 | Ditty Bag | C | +2 slots, hull ×0.9 | |
| 26 | Storm Glass | C | +10% speed in rain or worse | |
| 27 | Ghost Lantern | C | Damage taken at night ×0.85 | |
| 28 | Sailcloth Patch | C | Regen +15/s below 50% hull | Works in combat |
| 29 | Flint and Steel | C | Damage vs burning ×1.15 | |
| 30 | Chum Bucket | C | 6 s frenzy after a kill, +15% speed | |
| 31 | Conch Horn | C | +5% damage aura (150 m) | All drums together capped at +30% |
| 32 | Gull Feather | C | Auto-fire range ×1.2 | |
| 33 | Bone Dice | C | Crit chance +4% (×3 damage) | |
| 34 | Bandolier | R | +2 slots | Strictly better than Ditty Bag |
| 35 | The Black Spot | R | Damage ×1.3, damage taken ×1.2 | |
| 36 | Shark Tooth Necklace | R | ×1.4 vs targets below 30% | |
| 37 | Lucky Eyepatch | R | Crit chance +8% | |
| 38 | Urchin Spines | R | Thorns +15% | |
| 39 | Leech Jar | R | Lifesteal +4% | |
| 40 | Captain's Pipe | R | Damage taken while chased ×0.8 | |
| 41 | Barometer | R | Storm damage ×1.15, storm regen +10/s | |
| 42 | Heavy Purse | R | +5 cargo per kill | |
| 43 | Slow Match | R | Barrel reload ×0.75, barrel damage ×1.15 | |
| 44 | Bombardier's Quadrant | R | +1 mortar shell, radius ×1.15 | Shells capped at 4 |
| 45 | Captain's Sea Chest | E | +3 slots, hull ×1.1 | |
| 46 | Selkie Pelt | E | Blocks a hit every 25 s (×0.75 if already set) | Floor 5 s |
| 47 | Phoenix Feather | E | Survive a killing blow at 40% hull | Copies wasted; blocks Second Wind |
| 48 | Witch's Knot | E | Speed ×1.2, turn ×1.15, hull ×0.75 | |
| 49 | Moon Pearl | E | Night damage ×1.25, night regen +20/s | |
| 50 | Serpent Egg | E | Helper serpent at half strength (250 per strike, every 10 s) | Blocks the Helper Leviathan card |
| 51 | Magpie's Hoard | L | +2 slots, +4% damage per different trinket worn | Up to +72% |
| 52 | Leviathan Pearl | L | Serpent strikes twice as often (half strength if none) | |
| 53 | Blackbeard's Fuse | L | Barrel damage ×1.4, throw ×2, barrel reload ×0.7 | Throw capped at 3 |
| 54 | Golden Chronometer | L | Reload ×0.85, 8 s frenzy after a kill, frenzy reload ×0.7 | |

17 Common, 20 Rare, 10 Epic, 7 Legendary.

## 7. Upgrade cards (80)

Defined in `Run/UpgradeCards.cs:21-453`.

**How cards are offered**
- The first upgrade moment comes 30 s into sailing, then one every 60 s. The sea slows to 0.15× while choosing, and a random card is picked after 25 s.
- Only captains with a level waiting pick: one card per level, with a fresh offer for each extra level.
- 3 cards are offered (+1 per Logbook).
- There are no rarity tiers. Each card has a weight (default 1.0), and a card must meet its minimum level and its own cap to be offered.
- **Blessing:** chance 20% + luck/100. It swaps one card for what you need right now:
  - hull below 40%: Oak Planking, Ship's Surgeon, Ship's Carpenter or Iron Bands
  - chased: Running Wind, Fair Winds or Cornered
  - 3 or more enemies within 300 m: Gun Crew, Mortar Crew, Fire Shot, Helper Leviathan or Iron Bands
  - hold 80% full: Deep Hold
  - storm: Storm Rider or Rain Catchers
  - night: Night Raiders
  - rocks within 60 m: Copper Sheathing
  - otherwise, with no Gun Crew yet: Gun Crew
- **Luck does nothing except this blessing chance.**

"Max" is the number of times the card can be taken; "∞" means there is no cap.

### Guns, auto-crews and targeting
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Extra Guns | 1.2 | 1 | +1 cannon per side | 2-3 (by hull) |
| Gun Crew | 1.8 | 1 | Broadsides fire themselves | 1 |
| Bow Gunners | 1.4 | 1 | Adds chase guns that fire themselves | 1 |
| Swivel Gunners | 1.4 | 1 | Adds swivels that fire themselves | 1 |
| Mortar Crew | 1.2 | 4 | Adds a mortar that fires itself | 1 |
| Spotter | 1.5 | 1 | Auto-crews spot at 260 m (needs an auto-crew) | 1 |
| Long Glass | 1.0 | 1 | Spot range ×1.4 (needs Spotter) | ∞ |
| Heavy Shot | 1.0 | 1 | Damage ×1.2 | 4 |
| Quick Hands | 1.0 | 1 | Reload ×0.85 | 4 |
| Fire Shot | 0.8 | 2 | Balls and shells set ships on fire | 1 |
| Swivel Mounts | 1.0 | 1 | Fits swivels (Sloop) | 1 |
| Chase Guns | 1.0 | 2 | Fits chase guns | 1 |
| Long Swivels | 1.0 | 2 | Swivel range ×1.4 | 2 |
| Double Load | 1.0 | 2 | +20% chance of a second ball | 3 |
| Long Barrels | 1.0 | 1 | Shot speed ×1.2 | 2 |
| Heated Shot | 1.0 | 3 | ×1.35 vs burning ships (needs Fire Shot) | 2 |
| Marksman | 1.0 | 2 | ×1.3 at over 150 m | 2 |
| Point Blank | 1.0 | 1 | ×1.3 within 60 m | 2 |
| Coup de Grace | 1.0 | 3 | ×1.5 vs targets below 30% | 2 |
| Lucky Shot | 1.0 | 2 | Crit chance +10% (×3 damage) | 3 |
| Crow's Nest | 0.8 | 1 | Auto-fire range ×1.3 | 2 |
| Glass Cannon | 0.8 | 4 | Damage ×1.35, hull ×0.8 | 2 |

### Mortar
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Deck Mortar | 1.0 | 4 | Fits a mortar (not on a Sloop) | 1 |
| Long Mortar | 1.0 | 1 | Range ×1.35 (base 380 m) | ∞ |
| Shrapnel Shells | 1.2 | 4 | Cluster shells | 1 |
| Big Shells | 1.0 | 4 | Radius ×1.4 | 2 |
| Extra Shell | 0.8 | 5 | +1 shell | 2 |
| Mortar Drill | 1.0 | 4 | Mortar reload ×0.7 | 2 |

### Ram and barrels
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Iron Ram | 1.0 | 1 | Fits a ram | 1 |
| Spiked Ram | 1.0 | 1 | Ram damage ×1.4 | ∞ |
| Fire Ram | 1.0 | 2 | Rammed ships catch fire | 1 |
| Ram and Reload | 1.0 | 2 | Ramming reloads every gun | 1 |
| Nail Kegs | 1.1 | 1 | Adds fragment barrels | 1 |
| Oil Casks | 1.1 | 2 | Adds oil barrels | 1 |
| Powder Monkeys | 1.0 | 3 | 2 barrels per drop, barrel reload ×0.7 | 1 |
| Black Powder | 1.0 | 1 | Barrel damage ×1.4 | 3 |
| Cask Toss | 1.0 | 1 | Throw distance ×2 | 1 |

### Hull, speed and defence
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| New Hull | 1.4 | 3 | Sloop → Brig → Frigate, full heal | 2 |
| Oak Planking | 1.0 | 1 | Hull ×1.2, full heal | ∞ |
| Fair Winds | 1.0 | 1 | Speed ×1.08 | ∞ |
| Sharp Rudder | 0.6 | 1 | Turn ×1.15 | ∞ |
| Ship's Carpenter | 1.0 | 1 | Regen +30/s, only 6 s after the last hit | ∞ |
| Deep Hold | 0.6 | 1 | Cargo +30 | ∞ |
| Iron Bands | 1.1 | 1 | Damage taken ×0.88 | 3 (shared with Ballast) |
| Ballast Stones | 1.0 | 1 | Damage taken ×0.85, speed ×0.94 | shared cap |
| Copper Sheathing | 1.0 | 1 | Rock damage ×0.25, close-shave XP ×1.5 | 1 |
| Last Stand | 1.0 | 3 | Below 35% hull: reload ×0.65, damage taken ×0.85 | 1 |
| Studding Sails | 1.0 | 1 | Speed ×1.12, turn ×0.92 | about 5 |
| Spiked Hull | 1.0 | 3 | Thorns +25% | 2 |
| Bilge Leeches | 1.0 | 3 | Lifesteal +5% | 3 |
| Weather Eye | 1.0 | 2 | Dodge +12% | 3 |
| Sea Ward | 0.8 | 4 | Blocks a hit every 20 s | 1 |
| Dead Man's Chest | 0.7 | 3 | On sinking, 1,500 damage within 45 m | 1 |
| Second Wind | 0.8 | 6 | Survive a killing blow at 25% hull | 1 |

### Situational damage
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Running Wind | 1.0 | 1 | +20% speed while chased | 1 |
| Storm Rider | 1.0 | 1 | Storm: +15% speed, damage ×1.2 | 2 |
| Rain Catchers | 1.0 | 1 | Storm regen +30/s, works in combat | 1 |
| Night Raiders | 1.0 | 1 | Night: damage ×1.25, damage taken ×0.9 | 2 |
| Proud Colours | 1.0 | 1 | Damage ×1.2 while hull is above 90% | 2 |
| Cornered | 1.0 | 1 | Damage taken while chased ×0.75 | 2 |
| Stern Gunners | 1.0 | 2 | Reload while chased ×0.75 | 2 |
| Bloodlust | 1.0 | 2 | For 8 s after a kill: reload ×0.7, +15% speed | 2 |
| Gust Gunners | 1.0 | 1 | A perfect trim reloads the broadsides | 1 |
| Powder Wind | 1.0 | 1 | Damage ×1.2 during a trim boost | 2 |
| Sail Master | 1.0 | 1 | Trim window ×1.35, boost ×1.15 | ∞ |

### XP, loot and economy
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Grappling Hooks | 0.6 | 1 | Loot pull radius ×1.6 (base 45 m) | ∞ |
| Plunderer | 1.0 | 1 | Heal 6% hull per kill | 2 |
| Salvager | 1.0 | 1 | Loot gives 3× XP and heals 3% hull per unit | 1 |
| Quick Study | 1.1 | 1 | XP ×1.2 | 3 |
| Bounty Hunter | 1.0 | 2 | Kill XP ×1.35 | 3 |
| Wise Old Salt | 0.7 | 6 | XP ×1.4 | shares the XP cap |
| Lucky Coin | 0.8 | 1 | Luck +15 | 3 |
| Cargo Net | 1.0 | 1 | +8 cargo per kill | 2 |
| War Chest | 1.0 | 3 | +10% damage per 25 cargo held, up to +60% | 1 |

### Crew auras
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| War Drums | 1.0 | 1 | +10% damage within 150 m (all drums capped at +30%) | 2 |
| Ship's Surgeon | 1.0 | 2 | +15/s regen within 120 m, works in combat | 2 |

### Abilities and the serpent
| Card | Wt | Min Lv | Effect | Max |
|---|---|---|---|---|
| Kite Rig | 1.1 | 2 | Press E: rise to 20 m for 4 s, land for up to 3,000 damage within 32 m (not scaled by level or damage) | Can come again after use |
| Diving Bell | 1.1 | 2 | Press E: dive 26 m for 5 s, fully immune | Can come again after use |
| Helper Leviathan | 0.9 | 5 | Every 10 s the serpent strikes the nearest enemy within 170 m for 500 (scaled by level) | 1 |
| Leviathan's Hunger | 1.0 | 6 | Serpent rate ×1.5 and strength ×1.5 | 2 |

## 8. Likely balance problems (for discussion, nothing changed)

**Enemy pressure**
1. **No cap on attackers per player**, and most spawn sources ignore the 18-ship cap. Patrols are re-laid every leg and never removed.
2. **Pack size follows total run time**, not the mission. Packs keep coming during Fort, Convoy, Escort and Tortuga fights.
3. **Co-op doesn't scale anything.** Enemies just pile onto the nearest captain.
4. **Late game = sponges.** Enemy hull grows without limit (+20% per mission × up to +90% infamy, about 5.3× by mission 10), but their damage never grows. Meanwhile the player's damage multiplies freely (below), which is why the late game felt easy.

**Player power**

5. **The starting player out-guns an equal enemy about 4 to 1**, and has more hull, regen and speed. Early danger is numbers, rams and tricks.
6. **Trinket copies get around the card caps.**
   - Damage can reach about ×5.8 before levels.
   - Reload can fall below ×0.03 when every reload bonus is active at once.
   - Crit chance can reach 66%.
   - Execute damage can reach ×6.2.
   - Thorns can reach 95% and lifesteal 27%.
   - All damage bonuses multiply together.
7. **Ten cards have no cap:** Oak Planking, Fair Winds, Sharp Rudder, Ship's Carpenter, Deep Hold, Grappling Hooks, Sail Master, Spiked Ram, Long Mortar and Long Glass. Oak Planking (+20% hull and a full heal) is the strongest of these.

**XP and economy**

8. **Kill XP ignores a nation's hull multiplier.** A Whale ship (×2.2 hull) is worth the same as a Penguin (×0.7). Bosses give only normal flagship XP.
9. **Luck only affects the blessing chance** (useless above 80). Lucky Coin oversells it.

**Bugs and mismatches**

10. **Shark's charge does no ram damage** (no ram fitted).
11. **Players can damage Tortuga** with stray shots and splash (friendly fire on team 0).
12. Tortuga and the escort prize scale with the mission but not with infamy, so late in a run they get fragile relative to their attackers.
13. **Swivels have no warning**, and they are the most frequent enemy shot.
14. **Rams, bites and slams near one-shot a starting Sloop** (see Bosses).
15. **Kite Rig and Diving Bell can be drafted again and again.** Kite Rig's 3,000 landing hit doesn't scale.
16. **Small mismatches:**
    - Bandolier is strictly better than Ditty Bag.
    - Logbook ×3 offers 6 cards, but only keys 1-4 pick them.
    - Rum Flask and Davy Jones' Heart regen only out of combat, but their text doesn't say so.
    - The infamy tooltip says +120% hull; the code gives +90%.
    - Ability text says F; the key is E.

## 9. Difficulty bump after the 27 Dec playtest (solo + 2-player co-op)

Feedback: "too easy, dying was rare", "enemy accuracy needs a little bump", "enemies feel like they have one attack". Aim: about +10-20% pressure from Ramp up on, Learn left gentle. Values live in `Run/Balance/BalanceConfig.cs` **and** `Resources/BalanceConfig.asset` (the asset wins when it exists, so both were changed).

### Why enemies seemed to have one attack
- Every ship has one tactic, set by its nation (`Ship/ShipFactory.cs`), and all ships of one target are one nation. In practice the broadside is the attack for most of them.
- Extra weapons (swivel, chase guns, mortar, barrels) were rolled at **×0.5** while learning, and Small ships roll at ×0.7 more, so ~35% of the nation's chance. A Small Lion ship had about 10% swivels, 9% chase guns, 4% barrels and no mortar, so about 80% of early ships had broadsides only.
- Ram nations unlocked at Shape 0.45 and trick nations at 0.55, so the first ~10 minutes were all broadside nations.
- `Threat.PickNavy` was plain random, so the same nation (same tactic) could come twice in a row.
- A ship's guns fired whenever each was loaded, with nothing steering it to alternate.

### What changed

| Number | Before | After | Effect |
|---|---|---|---|
| `tokensPeak` | 8 | 9 | Attackers per captain: Shape 0.68 5→6, Plateau (0.86) 7→8, Peak 8→9. Budgets follow (×1.5 target, ×1 ambient), so ~12% more ships late. Learn still 2 tokens. |
| `spreadMul` (Shape 0.30 → 1.00) | 1 → 0.6 | 1 → 0.52 | Learn unchanged; Plateau spread ×0.68→×0.62, Peak ×0.6→×0.52. |
| `wildVolley` (wild-volley chance) | 0.35 → 0.15 | 0.35 → 0.12 | Learn unchanged; Plateau 19%→17%, Peak 15%→12%. |
| Volley lead (`EnemyShipAI.Volley`, aimed volleys) | ×0.7-1.1 | ×0.78-1.1 | Less under-leading of a moving ship (mean 0.90→0.94). All phases. |
| `extraWeaponMul` | 0.5 → 1 | 0.75 → 1.1 | More ships carry a second weapon early; slightly more late. |
| `gateRamNations` | 0.45 | 0.40 | Rams join as soon as Learn ends (G 1.4). |
| `gateTrickNations` | 0.55 | 0.48 | Trick nations join a little earlier in Ramp up. |
| `crewFactor` (N = 1..4) | 1, 1.7, 2.3, 2.8 | 1, 1.85, 2.45, 2.95 | Co-op budgets +9% for 2 players. |
| `progressPerTarget` | 0.10 | 0.15 | G floor per target cleared. 3 targets: 1.30→1.45 (out of Learn); 9 targets: 1.90→2.35. Mainly speeds up co-op, whose curve barely moved. Solo G is usually above the floor anyway. |

New behaviour, not a single number:
- **Nation rotation** (`Run/Balance/Threat.cs`, `PickNavy`): never one of the last 3 nations picked while others are unlocked.
- **Attack rotation** (`Combat/EnemyShipAI.cs`, `RotateAfterBroadside`): after a broadside, the ship's other weapons reload sooner, by up to 40% of their reload but never within 1.2 s. The opposite broadside waits at least 2.5 s. The next shot is more often a different weapon. Ships with extras fire them somewhat more often, which adds a little pressure.

### Co-op note from the logs
In all three co-op runs the client captain's `Dn` stayed at exactly 1.00 (a fresh sloop's DPS) for 30 minutes, apart from short measured-DPS spikes. Their `Hn` did rise. The host most likely never sees the client's gun upgrades and levels in `LoadoutDps`. That pulls the 0.6 mean + 0.4 min blend down, so co-op spent ~16 min in Learn and never got past Shape 0.68. The client also got fewer tokens (`tokenPowerClamp`). The `progressPerTarget` change only softens this. The real fix is syncing the client's loadout or weapons to the host (Net/Captain code).

Not yet playtested.
