# JACKDAW: plan to 31 December 2026

**Deadline: Thursday 31 Dec 2026.** The goal is a complete, stable, production-quality co-op build with minimal bugs.

Tick items as they land: `[x]` means done, compiled and committed. Each item notes what still needs a co-op playtest. Feedback history is in `PlaytestFeedback.md`, and AI-development notes for the final report are in `DevNotes.md`.

## Your direction (27 Dec)

Features first, then one balance pass over everything, then performance. Co-op playtests wait for your friends (tomorrow at the earliest). The new monsters and the towing are **not** stretch goals: they go in the game.

| Day | Focus |
|---|---|
| Sun 27 | Ship redesigns (helper agent), juicy damage and XP numbers, cargo materials, start the giant whale |
| Mon 28 | Giant whale and kraken bosses, towing with your Verlet rope and a chain link, escort target. Co-op playtest if your friends can |
| Tue 29 | Tortuga turtle. Feature freeze at end of day |
| Wed 30 | Balance pass over everything, performance and optimisation run, fix crashes and blockers |
| Thu 31 | Co-op run with your friends, final build and zip, the end-of-project report |

## PRIORITY (you)

1. [x] **Balance pass** (system built 27 Dec, see `Docs/BalancePass.md`: crew value, curve, threat budget, attack director, hit caps, XP, trinket breaking; card and trinket numbers are follow-ups; co-op untested) over the whole game: enemy counts and fire rates (too many ships attack at once, from Playtest 11), boss health and damage, card and trinket numbers, XP curve, the too-easy late game, and the new nation tactics in real fights
2. [x] **"Number go up" feeling, polish and game juice** (done, you 30 Dec): rewards that visibly count up (XP, level, loot, goods), satisfying hit and sink feedback, screen shake, hit-stop, sound stings and UI pops, so every gain feels big. Your list (27 Dec, evening):
   - [x] **Crate opening animation** (reworked to your design, 27 Dec): one big crate, the real loot-crate model rendered into the results window, drops in at 45° facing left. A crowbar prises the lid in two heaves, then it bursts open and white-gold light pours out. Each kind of goods rises out of it big, with its name and a count-up, then shrinks and flies to its small slot in the goods row. Lost runs open the crate too, with only the trinkets. A click (or Space/Enter) skips to the end. Seen frame by frame in Play mode
   - [x] **Trinket breaking animation** (reworked): each trinket rises big with a glow and rays in its tier colour. A broken one shakes and jagged cracks spread across it; the reveal freezes for a beat (hit-stop), then it shatters into nine spinning shards with a red flash, the window and camera jolt, and the greyed, cracked remains fly to the list. Names in the list use the tier colours. The crate is hollow inside (plank walls, a glowing gold hoard) and opened by a proper red crowbar. Seen frame by frame in Play mode; the sounds are the existing wood/loot/fanfare ones
   - [x] **Record-hit slow-mo** (`HitCam`): first at 1,000 shown, then every +1,000 (`recordHitFirst`/`recordHitStep` in BalanceConfig); time slows to 0.2, the camera orbits the ship you hit with a NEW RECORD HIT banner, then snaps back. Setting: Cinematic hits ON/OFF (Controls). **Co-op:** the record is the crew's; the host spots it, slows everyone's game and every player sees the shot with the hitter's name under the number. The host's setting decides the slow-down, and each player's own setting decides their camera swing. Solo checked in Play mode; co-op playtested 28 Dec
   - [x] **Last-hit freeze frame**: the killing blow on a target's last ship freezes for 0.14 s, then a slow orbit of the wreck (not escort or Tortuga). In co-op everyone sees it with a FINAL BLOW banner and the name of the player who landed it. Same setting. Co-op playtested 28 Dec
   - [x] **XP gauge** (27 Dec, night): the XP bar is now a brass pressure gauge with the level in it. XP flies from the captain into the dial as gold sparks and moves the needle only when it lands (the needle is on a spring). A pale ghost mark shows where it's heading, past 78% the dial glows, the needle trembles and steam leaks. It sits bottom right in its own 150 square box, the dial clear of the frame, with the old turning gear level badge inside it and no XP numbers or text (your call, 27 Dec); the sail card and kill counter moved top left. The ticks were off centre because Unity's RotateAroundPivot ignores the UI scale; fixed there and in the LEVEL burst rays. At full it pins and rattles for 0.3 s, then the valve blows (flash, steam burst, fanfare, LEVEL pop, ship glints). Banked levels wait in the corner as face-down cards. Solo cards now wait 1.1 s (was 0.6) so the burst reads first. Seen in Play mode solo; the sounds weren't checked by ear; co-op untested
   - [x] **Stats panel on card picks** (27 Dec, night): down the left while cards are up. Hull (max hull, repairs, damage taken, top speed, turning, cargo), every gun with its icon, damage, reload and a CREW or HAND tag, the ram, one-use specials (Kite Rig, Diving Bell, summons with uses left) and passive traits (crits, double shot, lifesteal, auras, luck...). Hovering a card previews it: changed values show old → new in green, new rows say NEW, a new hull shows Sloop → Brig. Sits between the sail card and ship card, or takes the full height if it's long; hidden if the screen is too narrow. Seen in Play mode solo with Bow Gunners, Extra Guns and New Hull; co-op untested
   - [x] **XP gauge in the Steampunk pack's own art** (kept, your call 28 Dec) (27 Dec, overnight, its own commit so it reverts cleanly): the pack's brass gauge (glass face, gears and pipe, `Steampunk_UI_Loading_Bars_3`) and its gold needle (`_10`) replace the drawn dial; the ticks, gear badge, sparks, steam and burst are unchanged. Kept

## Overnight 29-30 Dec: addiction pass and the ending (design in `GameDesign.md`)

- [x] Loot pulls from further away; cargo holds x10
- [x] Pickup sounds that climb in pitch
- [x] Stacking damage numbers (one number per ship that keeps climbing)
- [x] Kill streak counter with a capped XP and goods multiplier
- [x] Card rarity (x1 / x1.3 / x1.7 / x2.2) and cards revealed one by one, with the 5% upgrade on the spot
- [x] End-of-run screen: count-up, NEW BEST stamps, nearest leaderboard rank
- [x] The Great War: pirates vs the nations at the plateau, then sail home or endless; Notoriety saved between voyages
- [x] Fleet Support trinket: only from winning the war, once per voyage, stronger with copies, never breaks
- [x] Red sky during the Great War battle
- [x] Played: the war start to finish by hand, co-op war, pickup pitch and stacking numbers seen in a real fight **Done (30 Dec, you).**

## Rebalance from the 28 Dec solo run log (`run_20261228_154911.csv`)

56 min solo, 30 targets, level 163, escaped, never sunk. Player damage (Dn) reached x760 a fresh sloop; enemy hull capped at x12 from 33 min; enemy damage only x2.6 at 40 min, and from 36 to 54 min the player took about 700 damage in total. Levels came every 10 s at the end. One New Hull pick jumped G 2.4 -> 3.6, so the peak (Shape 1.0) was never played.

- [x] Level curve: past level 30 each level costs +3 x (level-30)^2 more XP (`Captain.XPFor`)
- [x] Level damage: +4% a level to 30, then +2% (`Captain.LevelDamageMul`)
- [x] Kill XP exponent 0.8 -> 0.5 (it fed hull scale back into levels)
- [x] Enemy hull cap 12 -> 40; enemy damage exponent 0.6 -> 0.75, cap 6 -> 10
- [x] G climbs at most 0.6 a minute (`gRisePerMin`), so the peak can't be skipped
- [x] Plateau climbs again: Shape 0.93 at G 8, 1.00 at G 14 (more attackers, bigger budgets late)
- [x] **Balance pass done (30 Dec, you).** Was: compiled only (dotnet, 0 errors). Needs a fresh run log to check: level at 30/45 min, damage taken late, time per target, first death

## Features to build now

- [x] Damage and XP numbers: bigger, stylised, with game juice (pop, punch, colour by size, crits in gold). Bebas Neue with outline and bevel, arc and tilt, gold/orange/red by size, CRIT and SUNK! tags, LEVEL burst with rays
- [x] Cargo is opened in the haven: metal, wood, spices, gold, gems, cloth. Trade them for trinkets in the shop (cosmetics later if the game catches on). New SHOP tab with 6 trinkets that restock after each run; buying is untested
- [x] Remove the gold counter from the haven tab after a run (it does nothing). Replaced by the goods you opened
- [x] Giant whale boss (like the serpent Leviathan: a body made in code that follows a hidden ship). Sperm whale that spouts, sounds deep and breaches under you, with a slam on landing. Played alone; damage numbers untuned; co-op playtested 28 Dec
- [x] Kraken boss: tentacles rise beside your hull, slam the deck and hold you, ink cloud and dive at 2/3 and 1/3 health. Co-op playtested 28 Dec
- [x] Towing system: your Verlet rope simulation, with a simple metal chain link for each rope segment. 25 interlocking iron links that float at the surface; the prize steers after your stern and you sail at 78% speed while towing. Co-op playtested 28 Dec
- [x] Escort target: tow a captured merchant prize home while enemies try to cut it loose. Raiders come every 30 s, hold alongside and cut the chain in 4 s; re-hook by sailing to its bow. Delivered: 14+ crates and XP. Co-op playtested 28 Dec
- [x] Tortuga: a giant turtle with an ancient castle on its back; protect it from other navies until it sinks deep enough to dive away. Navies lay siege and fire at it; hold out 110 s; it dives, drops 20+ crates, gives XP and repairs every hull. Played alone; co-op untested
- [x] Ship redesigns (to be done with Opus 5.6 if possible; a free 3D generator was also considered):
  - [x] Eagle: better wings, and an eagle beak at the bow
  - [x] Merchant: deck props (barrels of goods, crates); it looks empty
  - [x] Crocodile: shorter, wider face
  - [x] Bear and Elephant: menacing and dangerous, not cute
  - [x] Giraffe: spots on the neck
  - [x] Whale: the bow reads as an oval, not a whale
  - [x] Leviathan: the body is good; the face is too blocky
- [x] **Solo and co-op split** (your idea, 27 Dec): solo has no upgrade timer, so a level-up's card choice comes at once; co-op keeps the timer. Solo: the sea eases into slow motion for 0.6 s after the level-up, then the cards show; the NEXT UPGRADE countdown is hidden. Compiled, not played
- [x] **Flagships for solo**: at the peak a solo target budget is 12 and a lead may cost at most half (6), so solo fleets topped out at a Large lead (a flagship costs 8). Chosen: a mix of the first two options. Solo, once flagships are unlocked, each fleet has a 50% chance that its lead may take 75% of the budget (9, so ram flagships fit too); the escorts get what's left. Tunable as `soloFlagshipChance` and `soloLeadShare` in BalanceConfig. Pursuers are unaffected (the solo ambient budget of 8 is too small). Compiled, not played
- [x] **Covered by the 30 Dec balance pass (you).** Card and trinket retune (caps, stacking, Kite Rig, Diving Bell): balance-pass follow-ups. **28 Dec:** your 79-min solo run (`BalanceLogs/run_20261228_004505.csv`) showed the late game breaking: damage rating 25x at 38 min, 132x at 40 min, ~1,100x at the end, while enemies hit their caps (hull x12, damage x6) and you took ~650 damage in the last 40 min. Waiting on one more run with the new logging, then rebalance enemies, cards and trinkets from it
- [x] **Run log records the build** (28 Dec): trinkets worn at the start, every card offered and picked (with level), every summon, and damage dealt and taken by source (cannon, mortar, swivel, fire, barrel, thorns, ram, summon, helper serpent, kraken slam/grab...) at each target and at the end. Compiled; not yet seen in a run. Co-op: a client's own hits show as "co-op client"
- [x] **Kraken stays brutal early** (your call, 28 Dec): it attacks constantly and can't be beaten without another sea creature, and you like that it forces a plan. Don't soften it in the rebalance
- [x] **Online kills leaderboard** (28 Dec): Unity Leaderboards (`kills` in the Unity Cloud dashboard: highest first, best score kept, so one row per player). Each captain sends their own kills when a run ends (not the tutorial or playground, not 0 kills), with the run length and name. Haven LEADERBOARD tab: top 100 (rank, captain, kills, run length), your best pinned on top; title screen: HIGHEST KILLS under the menu; a run that makes the top 100 gets a "YOU MADE THE LEADERBOARD!" banner and fanfare. Tested in Play mode against the live service (submit, load, tab, title, banner). A test entry "Claude test", 1 kill, is on the board under your editor's player: your first real run replaces it, or use Reset Leaderboard. Not tested: a real run's end, co-op clients, a built player **29 Dec: real run end, co-op clients and a built player all checked.**
- [x] **Leaderboard: two boards, kills and kills per minute** (28 Dec): the `kills` board stays, and a second board `kills_per_min` (made in the dashboard) ranks by kills per minute, for runs of 3+ minutes. Every run goes to `kills`; runs of 3+ minutes also go to `kills_per_min`. The haven LEADERBOARD tab has a KILLS and a KILLS / MIN sub-tab, each with its own table, your best pinned and its own scroll; the title still shows HIGHEST KILLS; the banner lists each board the run placed on. Also fixed: rows drew outside the panel (scroll view clip vs. crisp text), and solo runs were sent as "Captain" instead of your saved name (your own row now shows your current name). Tested in Play mode: both tabs draw inside the panel, the kills board loads, the new board answers (empty). Not tested: submitting a real run to both boards, co-op, a built player **29 Dec: real run end, co-op clients and a built player all checked.**
- [ ] Music (optional): what we have is good. Search for or generate music and let you hear it first
- [x] **Model library for an art review** (27 Dec): `Naval > Model Library > Open (Play)` opens `Assets/Scenes/ModelLibrary.unity` (a copy of the game scene: same sun, sky, fog, sea and post-processing, with the weather held on a calm day) and shows all 97 models one at a time, built by the game's own code: 3 player hulls, the captain, 27 nations and ghosts (each Small/Medium/Large/Flagship), the 4 bosses and Moby Dick, islands, haven, fort, rock, wreck, beacon, crate, barrels, shot, sea life and every ship-kit and world-kit part. Orbit, pan and zoom; time of day, weather, sea on/off, calm/waves and "all fittings" buttons. Per model: PERFECT / NEEDS REWORK, "what's bad", "what could be better", reference photos (JPG/PNG, added from disk, shown as thumbnails, removable). Notes save as you type to `ModelReview/notes.json` (photos copied to `ModelReview/images/`). EXPORT BRIEF writes `ModelReview/Export/ModelReworkBrief_<date>/` (brief.md, brief.json, images, a capture of each model) plus a zip, to hand to Claude. All 97 models checked built and visible in Play mode by a self-check sweep; the review itself is yours
- [x] **Model library as its own app** (27 Dec): `Naval > Model Library > Build Standalone` builds `Builds/ModelLibrary/ModelLibrary.exe` (261 MB), so the review needs no editor. Notes are shared with the editor through `review_root.txt` next to the exe, which points at the project's `ModelReview/`. In the app, ADD PHOTO opens the Windows file dialog (several photos at once) and OPEN FOLDER opens the export in Explorer. Checked: launches cleanly, no errors in the log, the first model renders in the game's sea and light
- [x] **Model review** (you): go through the library and export the brief; the rework comes after **Done (29 Dec, your playtests).**

### Your list (27 Dec, evening)

- [x] **Kite Rig: shoot from the sky.** The aim view was pinned to sea level; it now rises with the ship. Guns already fired in the air. The leap lasts 6 s (was 4) to give time for a broadside. Compiled, not played
- [x] **Leviathan cards become one-time abilities.** Leviathan's Call (6 strikes) and Leviathan's Hunger (bigger, 10 strikes), with a horn. The Serpent Egg and Leviathan Pearl trinkets keep the passive helper. New `Summons` system: cards and trinkets give charges, E uses the picked one, Tab switches; a bar along the bottom shows them
- [x] **Helper sea monster cards: Moby Dick, kraken and ghost ship**, as cards and as trinkets (Moby's Harpoon, Kraken Idol, Drowned Lantern; one charge a voyage). The sounds are synthesised placeholders (`Tools/Audio/make_summon_sfx.py`): **listen and swap if they're weak**. All seen working in Play mode alone; co-op untested
- [x] **Zeus's Prayer**: 8 bolts on the nearest enemies (card, and the Thunderstone trinket). Seen in Play mode
- [x] **More cards and trinkets, with icons**: 6 cards (Sea Dog's Grit, Privateer's Charter, Thunder Guns, Iron Hide, Gale Force, Blood Tide) and 4 plain trinkets (Tin Whistle, Tarred Rope, Powder Pouch, Albatross Feather), plus the summon ones. Numbers are first guesses
- [x] **Trinket list sorted by rarity**: Common at the top, Legendary at the bottom
- [x] **HUD icons**: skull and crossbones for kills, a crate for cargo (Cloudflare). Seen in Play mode
- [x] **Remove the Attack warnings setting**: now that the attack director stops enemies all attacking at once, the warnings are always on

## Model rework (your review, 27 Dec)

From the Model Library brief (`ModelReview/Export/ModelReworkBrief_2026-12-27_2333.zip`): 97 models, 41 to rework, 56 perfect. Captures and reference photos are in the zip. Deck kit, sea monsters, world, clean-up and damage variants done 27-28 Dec. Dropped barrels stay coloured (your call, 28 Dec). Left: your second look, now on hold (see Clean-up).

**Full redo with Opus 5.6 (started 28 Dec)**: every model in one style, detailed and freshly designed; old models only set size, gun positions and hitboxes. Reviewed by you after each batch.
- [x] Batch 1, shared ship parts (all 30 ships): lapped plank hull with painted bulwark, wales and gilded bolts; carved stern gallery with lit windows; new forecastle, masts, yards, crow's nest, sewn sails, cannons, gunports, wheel, lanterns, stairs, hatch, anchors and rope ladders. Gun, drop point and collider positions identical on 124 ship variants. 24-ship battle 4.68 to 4.76 ms (RTX 5090 laptop). Awaiting your look
- [x] Batch 2: player's sea serpent figurehead, Eagle, Lion, Rhino and Merchant carvings, new sail emblems for every nation, and three detail levels (Low, Medium, High) in one style. Gun, drop point and collider positions identical at all three
- [x] Batch 3: the other nations' carvings and the Ghost Fleet, 128 sculpted pieces at three detail levels. Gun, drop point and collider positions identical at all three; not yet seen in a real run
- [x] Batch 4: crates, barrels, shipwreck, rocks, palms, trees and islands at three detail levels (haven town and fort keep their design, now with Medium and Low versions). Solid shapes unchanged and the same at every level
- [x] Batch 5: Leviathan (sculpted head, spiny back sail, plates, tail), dolphin and small whale at three detail levels. Kraken, Tortuga, Giant Whale, Moby Dick and the captain held up next to the new models and are unchanged
- [x] Detail setting in the settings menu (Low, Medium, High): same style, different detail. Ships average 48k, 93k and 165k triangles (targets 49k, 85k, 161k; Medium is 9% over because more cuts would show). Ships already sailing rebuild at once; islands change from the next voyage
- [x] Model Library shows every model at all three levels (buttons, or keys 1, 2, 3), in the editor and in the rebuilt `Builds/ModelLibrary/ModelLibrary.exe`. Lit windows checked in that build
- [x] Bug review of the new models, with fixes: stale references after a ship rebuilds, ghost materials that were never freed, a glow that builds would have lost
- [x] Optimisation: ships build about 40% faster at every level (High 62.8 to 36.5 ms) and Low and Medium draw fewer shadows. **No measurable frame-rate gain on the RTX 5090 laptop**: a 24-ship battle stays around 5 ms at every level
- [x] White glows on the horizon (28 Dec): a bug in the new islands from batch 4, fixed. No bad pixels left in any direction from the start of a voyage
- [x] FPS counter (your idea, 28 Dec): top left, beside the kill count, on every screen. Settings > Graphics turns it on or off; off by default
- [x] Kraken attacks no longer chain (your note, 28 Dec): the next attack waits until the last one is over, then rests 2.5 to 4 s, a little less when it's hurt. A released ship gets about 5 to 7 s to sail clear before the next slam. Not played yet
- [x] Your look at all of it, then a full run, a co-op game and a weaker PC: none of these has been tried with the new models **Done (29 Dec, your playtests).**

**Deck kit (shared by every ship, so fix it once in `ShipBuilder.cs` and it fixes the 3 player hulls and 24 navies)**
- [x] **Mortar**: new Blender model (`Mortar` in ShipKit): timber bed, stepped cheeks with iron straps and bolts, gold trunnion rings, banded barrel with a fat lip and a hollow bore
- [x] **Mortar placement**: mid-deck on the centreline of every ship, halfway between two masts so it never clips one (your call after seeing it on the bow, which got too crowded). Sized to the ship. The Scorpion still fires from its stinger
- [x] **Swivel gun**: new Blender model (`SwivelGun`) after your reference: flared muzzle, strapped wooden stock, flintlock, curved grip, yoke and post. Moved just inside the rails so it fires over them
- [x] **Deck barrels**: all wood, iron hoops kept, no coloured band
- [x] **Deck barrels float on some navies**: they now stand on the quarterdeck whatever its height (it ignored each nation's castle height)
- [x] **Bear navy**: same cause; its barrels were sunk into the tall castle
- [x] Checked in editor renders: 3 player hulls and all 27 catalogue navies as Brigs, plus a few Sloops, Frigates and flagships. Tortoise shares these parts, so it changed too. Not played, mortar aim from the new spot and frame rate not tested. Still hidden by the animal bodies: the mortar under Tortoise's shell, the stern barrels on Spider and Octopus, the chase cannons on Whale

**Dropped barrels**
- [x] ~~Fire, Shrapnel and Oil barrels share one colour~~: they keep their own colours so they read apart (your call, 28 Dec)

**Sea monsters**
- [x] **Giant Whale boss** (`WhaleBoss.cs`): the head is bulgy, like a beluga; make it one smooth line with the body, like a sperm whale. Bigger whale fins. Keep the scars, weapons and barnacles (you love those). Done: one smooth head-to-tail loft, big paddle fins that move, wider flukes
- [x] **Moby Dick summon** (`Summons.cs` WhaleStrike.BuildWhite): "this is no whale". Build it from the Giant Whale model instead, smaller, with some detail taken off. Done: shares the boss model, at 58% scale in white

**World**
- [x] **Haven island** (`WorldProps.cs` Haven()): too empty. Make it a pirate bay: harbour with docked ships, shops, a tavern. Done: `PirateBay.cs` (quay, tavern, two shops, crane, piers, a moored brig and sloop, rowing boats, houses). The quay, piers and moored ships are solid. Untested: enemy ships steering round it in a long run
- [x] **Fort island** (`WorldProps.cs` FortIsland(), `Fort.cs`): looks like a Disney castle. Give it a military naval feel: low thick walls and bastions with cannons and mortars. Done: six walls, six arrowhead bastions (the same six guns fire), a blockhouse with a signal mast. The five yard mortars and the casemate guns are for show. The hitbox is 12 m high instead of 18, to match the lower walls

**Clean-up**
- [x] Remove the unused `Captain` model from `ShipKit.fbx` (`Tools/Blender/ship_kit.py`); the captain at the helm is the LowPolyPirate prefab
- [x] Remove the unused FortBastion, FortGate, FortKeep and FortWall from `WorldKit.fbx` (`Tools/Blender/world_kit.py`). **Check first:** the brief lists them as used by Fort island; remove them only once the new fort no longer needs them
- [x] Re-capture the changed models in the Model Library and review them again. **On hold (28 Dec):** you had Opus 5.6 generate the new models and they look good, maybe too good, out of place next to the rest. You'll check them in a run; if they don't fit, the whole model library may be redone by Opus 5.6 so everything matches **Done (29 Dec, your playtests).**

**Damage variants (your note, 27 Dec)**

The damaged look (`ShipDamageVisuals.cs`: 4 stages at 25/50/75/90% hull lost, with shot holes, scorch, torn sails, broken rails, snapped topmasts, a list and smoke at the last stage) barely shows in the game camera. It needs to be obvious at a glance that a ship is hurt.
- [x] Look at each stage from the real game camera, at battle distance, and note what can't be seen
- [x] Bigger, darker shot holes and scorch, with splintered planks that stick out past the hull outline
- [x] Smoke from stage 2 (thin), thicker and darker at 3 and 4; small fires on deck at stage 4
- [x] Sails visibly shredded and hanging loose; a stronger list at stages 3 and 4, and lower in the water
- [x] Darken or char the hull colour as health drops, so it reads even at long range
- [x] Debris and loose planks floating behind a badly hurt ship
- [x] Check it on big ships and within the frame budget: Rhino flagship looked right; 24-ship battle 4.93 ms (203 fps) against 4.54 ms (220 fps) before this work, and 5.31 ms (188 fps) with all 24 at stage 3-4 (`Naval/Stress Test (battered fleet)`)
- [x] Check it with two real machines in co-op. It uses only the health the host sends, and setting a ship's health through that same call worked, but two connected players were not tried **Done (29 Dec, your playtests).**

## Release

- [x] Co-op playtest of everything marked "untested": new bosses (whale, kraken), towing, escort and cinematic hits done 28 Dec. Still to do: patch 3 items, the bug-review fixes, Tortuga, damage stages **Done (29 Dec, your playtests).**
- [x] Balance pass: done 30 Dec (you)
- [x] Performance and optimisation run (26 Dec): `Naval/Stress Test`, 24-ship battle went from 80 to about 150-158 fps and from 9,290 to 1,200-2,050 draw calls. Not yet measured: 4 real players, storm with tornadoes **29 Dec:** stable 60 fps on Low on a 128 MB ARM GPU
- [x] Joining and quitting: by design there are no late joiners. If a crewmate fails to connect after the host sets sail, the run goes on without them. If the host quits, everyone is sent back
- [x] Patch 4 visual check: done, everything looks good (you, 27 Dec)
- [x] Final name: JACKDAW, after the ship that inspired the game. Title screen tidied (no trinket count or tutorial hint)
- [ ] Final build and zip, tested on a clean PC
- [ ] **Web build for itch.io, solo only** (30 Dec): `Naval/Build/Web (itch.io)` makes `Builds/Jackdaw-Web.zip` (gzip with decompression fallback, since itch.io sends no compression headers). The web build has no Crew tab, no voice settings or V/B keys, no microphone code, and starts on Low effects or below. Co-op stays in the download: a browser pauses a hidden tab, so a host switching tabs would freeze the crew, and the web has no mic or direct IP. Built (113 MB, 1280x720) and checked in a browser: title, Haven, settings, leaderboard sign-in and a voyage. Upload to itch.io is yours (Kind: HTML, viewport 1280x720, fullscreen button on). Rebuilt 30 Dec, afternoon, with the red kraken (112 MB): a voyage and a kraken fight checked in a browser, no console errors. Rebuilt 30 Dec, evening, with the ammunition wheel (112 MB, commit b04e46c): title, Haven, leaderboard, a voyage and the wheel checked in a browser
- [x] Patch 31 playtest zip (`Builds/Jackdaw_Playtest_Patch31.zip`, 147 MB, from commit 818d91a: red kraken and Kraken's Pact arms): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 33 zip (`Builds/Jackdaw_Playtest_Patch33.zip`, 147 MB, from commit b04e46c: ammunition wheel, aiming takes a gun from its crew): release build, launches cleanly (18 s, no game errors in the log). Final candidate until the co-op feedback is in. Co-op protocol still 26
- [x] ~~README for testers~~: not needed (you, 27 Dec)
- [ ] **Launch plan (you, 30 Dec):** a video about making the game; the solo web build free on itch.io. If the video reaches 5k views and the itch page gets decent plays, co-op goes on Steam at 3 or 5 euros with a full AI disclaimer. If not, co-op goes on itch.io for 1 euro
- [x] Final speech for the video (`Docs/FinalSpeech.md`), and a video of it (`Builds/Speech/Jackdaw_Final_Thoughts.mp4`; voice: Draco, your pick, by `Tools/Speech/speak_cf.py`, video by `Tools/Speech/make_speech_video.py`)
- [x] One-shot prompt that asks Claude Code to rebuild the whole game (`Docs/OneShotPrompt.md`). Not tried yet
- [ ] **Android build, solo** (after the co-op run and the final builds; not bound by the deadline; on its own branch `android`). Unity's Android tools are already installed. Steps:
  - [x] Touch controls (`TouchControls.cs`), tested in Unity with simulated fingers, not on a phone yet
  - [x] HUD, cards, haven and settings sized for a phone, clear of the notch; text readable at arm's length; tutorial pictures show touch instead of keys (all its touch lessons played through with simulated fingers)
  - [x] Solo only, like the web build (no Crew tab, voice or microphone); effects start on Potato; app name, icon and package id (`com.wholesomeguy.jackdaw`; it can't change once the game is on a store)
  - [x] `Naval/Build/Android (APK)` menu item that switches the editor to Android first (shader stripping, as with the web build)
  - [ ] Test on your phone (OnePlus Nord 5): frame rate, heat, touch feel, saves. Installed 30 Dec; steady 60 fps on HIGH over a minute of play, no errors, phone cool. Still open: big fights, a long session's heat, touch feel, saves; frame limit NONE still gives 60
  - [x] **Your touch layout (30 Dec):** joystick bottom left; drag anywhere else on the screen to turn the camera; shoot button bottom right; aim button at its top left, with a setting for HOLD or LOCK (press once to keep aiming, again to stop; the button is highlighted while locked); ammunition button right below the aim button; broadsides, chase guns and barrels picked by where the camera looks, as on Windows; the mortar and swivel icons on the ship health card are the buttons for those two guns; cards picked by touch; double tap to trim; tap an ability to use it. Push the stick up or down for the sails. To pick after trying them on the phone (Settings > Controls): the ammunition button as HOLD WHEEL or TAP WHEEL, aim as LOCK or HOLD
  - [x] **Your mobile HUD (30 Dec):** ship health card to the centre; XP gauge top right; cargo count below the kill count; message feed stays where it is; abilities beside the health card in a vertical queue, or in a horizontal queue under it: screenshots of both, then you pick. Built. **You picked the row under the card (30 Dec)**, now the default; beside it is still in Settings > Controls. Shots: `Docs/Screenshots/Android_Abilities_Under.png` and `Android_Abilities_Beside.png`. The feed now sits under the XP gauge, which took its corner, and there is a menu button beside the gauge
  - [x] **Your phone feedback, round 1 (30 Dec):**
    - [x] All menus bigger, with phone layouts of their own: settings, haven, shop, leaderboard, pause, level-up cards and results. The ship's stats moved from the card screen to YOUR SHIP in the pause menu, since a phone has no room for both
    - [x] Username: typing works and the name is kept after closing the game (checked on your phone, 31 Dec)
    - [x] Health card top left; kill count beside the XP gauge; cargo under the kill count, as a whole percentage; streak below it; haven line and messages under the gauge
    - [x] AIM on HOLD: no FIRE button; hold to aim, let go to fire
    - [x] Setting to turn the message feed off (Gameplay; on Windows too)
    - [x] Trinkets, shop and leaderboard scroll with the finger and glide on
  - [x] **Your phone feedback, round 2 (31 Dec):**
    - [x] Pinch to zoom; the view starts twice as far back, and the phone remembers the distance you choose
    - [x] New defaults: AIM on HOLD, AMMO on HOLD WHEEL, message feed off (on Windows the feed stays on)
    - [x] AIM moved in from the corner, left of where AMMO was, with AMMO above it and a bit to the left; joystick a little to the right
    - [x] Ship card, XP gauge and their boxes about a sixth smaller, so the sea gets more of the screen
- [ ] **Ads in the Android build, for some revenue** (your idea, 30 Dec; after the build plays well on your phone). Both are optional rewarded videos: the player chooses to watch, and nothing interrupts play
  - [ ] **Save the run:** when your ship sinks, offer an ad to carry on with the same run. To decide: how many times a run (suggestion: once), how much hull you come back with, and whether saved runs count on the leaderboard
  - [ ] **The parrot:** once in a while a parrot sits on top of the shop and offers an ad for one trinket from it. To decide: the reward (a trinket or something else), how often it comes, and which rarities it can give
  - [ ] Needs from you: an ad network account (AdMob, Unity LevelPlay or similar) and its ids. Needs building: the consent prompt for players in the EU, a fallback when no ad is available or the phone is offline, and test ads until release
- [ ] **Ammunition wheel** (30 Dec, merged into `main`): hold R to pick ammo for any weapon without aiming it. Built, checked with scripted input, and it feels good by hand (you, 30 Dec); merged the same evening, your call; still to do: one co-op check

## Earlier "should have" items

- [x] Generated art (Cloudflare Workers AI): 24 trinket icons, 7 gun icons, 39 card pictures (the title painting was dropped: it looked too AI; the title shows the live harbour again)
- [x] Ship health card redone with the Steampunk UI pack: copper frame, brass hull gauge with a needle, gun pictures
- [x] Steampunk restyle: copper-framed panels across the HUD and menus, brass-capped buttons, copper main button, copper level-up cards; smaller hull card and gauge
- [x] Cargo decided (27 Dec): opened in the haven as trade materials (see above)
- [x] Watch the Lion and Rhino tactics in real fights (part of the balance pass). The new animal tactics were watched 28 Dec **Done (29 Dec, your playtests).**

## Future features (after 31 Dec, or if time allows)

### New targets
- Treasure galleon in a storm: catch it before it sails out of the storm, so the weather is the timer
- Bounty hunt: a named rival captain with a trait (fireproof, fast, or rams) who runs and calls for help when hurt
- Smuggler's cove: ambushes among rocks, where barrels and oil are strongest
- Escort a prize: one player tows a captured merchant ship while the others guard it
- Leviathan: a sea creature you can only hit when it surfaces; a rare boss for later runs
- Ghost ship at night: visible only up close or in lightning


### Other
- Lobby browser to see open rooms (today you share a room code)
- More crew outfits from the pirate pack (deckhand, shirtless) for crew on deck
- Funny idea (you, 27 Dec): ragdoll crew, thrown around the deck by hits and blasts

## Co-op playtest feedback, 2 players (27 Dec, patch 12)

Five helper agents in parallel, each on its own files; I did the mission ladder, a co-op balance bug, the PDF and the Play-mode check.
- [x] Esc steps back one level in every menu (playground panel, settings, confirm, haven tabs, haven to title)
- [x] Stats panel shows in solo, co-op and the tutorial (it was hidden when the cards came within its width, on 16:10 screens); rows measure their text, so 1080p no longer garbles specials and traits
- [x] Text overlaps: a shared top-centre stack (objective, tutorial reminder, cinematic caption, hazard warning, waiting-for, sinking) plus feed, markers, BOOST pill, voice pill, results panel fixes
- [x] Escaped panel: break-chance line no longer overlaps; long trinket names no longer run under their text
- [x] Taunt chooser in the upgrade moment uses the plain box, not the riveted frame
- [x] Voice chat first: sounds duck while a crewmate talks; sea, gulls and wind drop in combat and come back in calm sailing (new `AudioMix`). Voice quality: removed double limiting, anti-alias filter before downsampling, softer leveller, click-free gaps
- [x] Cinematic hits: 2 s ease into slow motion, camera glides out to the hit ship, holds, glides back, time eases back. No cuts
- [x] Battle damage: four stages at 25/50/75/90% hull lost (holes, scorches, torn sails, broken rails, snapped topmasts, fallen spar, smoke, list). Checked in Play mode on the player ship
- [x] Difficulty a little up (+20% from Ramp up on, Learn unchanged): accuracy, extra weapons earlier, rams and trick nations earlier, more attackers, 2-player budget +9%. Enemies alternate weapons after a broadside; a nation doesn't repeat within 3 picks
- [x] Co-op bug found in your logs: the host rated a client's damage as a fresh sloop all run (remote copies have no guns), which kept co-op in the easy phase. Fixed
- [x] Missions: target 1 convoy or fleet; 2 cove, treasure, fort or ghost; 3 Tortuga, a sea monster, treasure or escort; then random, never XX or XYX
- [x] Crew-manned guns: you can't aim (or hand-fire) a gun your crew mans while it has an enemy in range; "Crew will handle the broadsides" (chase guns, mortar, swivel gun) shows at the top centre with the hazard warnings (stacked under them). With nothing in the crew's range you aim as usual. Checked in Play mode
- [x] Crew-manned guns, changed 30 Dec (replaces the line above): aiming a crewed gun makes it yours, the crew works the rest and takes it back when you let go. The "Crew will handle" warning is gone (branch `ammo-wheel`)
- [x] `Docs/Glossary.pdf`: dark picture glossary of the screens and objects and their names (`Tools/Glossary`)
- [x] Patch 12 playtest zip built (`Builds/Jackdaw_Playtest_Patch12.zip`, 123 MB, from commit 099bd53): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 13 fixes: stats panel text was missing below the guns at 1080p (a layout-unit clip hid screen-resolution text); tutorial mortar step needs a real hand-fired shell, and the next card waits until you leave the spyglass
- [x] Patch 13 playtest zip built (`Builds/Jackdaw_Playtest_Patch13.zip`, 122 MB, from commit eec4855): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 14: a failed mission (galleon escaped, prize sunk, Tortuga fallen) shows a crimson MISSION FAILED box with the reason, not "grab the loot"; the failure log line is red and the LOOT marker is gone
- [x] Patch 14: timed objectives (treasure, escort, Tortuga) stay on screen steadily instead of blinking; the countdown (or distance) sits in its own box under the text
- [x] Patch 14: Tortuga lists onto its side and drops its head as it sinks (it only sank before)
- [x] Patch 14: the co-op upgrade timer is an antique stopwatch in the copper-riveted card; the hand starts at 12 and makes one full turn, sweeping a crimson wedge (`Resources/UI/Stopwatch.png`, `Tools/ImageGen/make_stopwatch.py`)
- [x] Patch 14: company WholesomeGuy&Co (save migration extended so PlayerPrefs carry over), Unity logo off, the JACKDAW logo on the splash, new app icon (jackdaw head-on over a top-down galleon, `Art/AppIcon`)
- [x] Patch 14: Playground hidden; Ctrl+Shift+D on the title screen toggles developer mode (remembered), which shows the PLAYGROUND button
- [x] Patch 14: trinket and card rebalance; monster summons about 25-35% weaker, monster trinkets no longer stack, the young serpent strikes every 16 s (was 10) and the Pearl makes it 1.5x (was 2x)
- [x] Patch 14 playtest zip built (`Builds/Jackdaw_Playtest_Patch14.zip`, 124 MB, from commit ee70b45): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 14b: app icon removed (you'll make it); splash logo is a plain white silhouette
- [x] Patch 14b: mission timer box smaller, seconds only, no hull %; the stopwatch is smaller and sits left of the XP gauge, bottom edges aligned, with no 5-1 countdown
- [x] Patch 14b: Tortuga hull 2600 -> 1600; besiegers and the prize's raiders shoot their ally and only turn on a pirate who hits them (for 15 s)
- [x] Patch 14b: failing a mission costs the crew 25% damage for 5 minutes (a pill counts it down)
- [x] Patch 14b: splash logo smaller; timer box a little bigger so its text fits; HOLD FIRE warning removed; the stopwatch (crown and all) fits inside its copper frame
- [x] Patch 14b: between missions the line reads "Target beaten! Grab the Loot" after a win and nothing after a failure (no "next target coming up")
- [x] Patch 14c: stopwatch a little bigger (96 -> 106 px); the failed-mission damage penalty is gone again; no whirlpool/waterspout warning banner; Tortuga holds 120 s and its hull is 1600 -> 500
- [x] Patch 15 playtest zip built (`Builds/Jackdaw_Playtest_Patch15.zip`, 123 MB, from commit 81f41f2: model rework, Steampunk XP gauge): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 17 playtest zip built (`Builds/Jackdaw_Playtest_Patch17.zip`, 143 MB, from commit 6646fb7: kraken cooldown, FPS counter, horizon glow fix): release build, launches cleanly (15 s, no errors in the log)
- [x] Sail trim: perfect x2 (was x1.3), good x1.5 (was x1.12), luffed unchanged (x0.85). Gust Gunners now keys off x1.9 so only a perfect reloads the broadsides
- [x] Title screen: a fully upgraded frigate (12 guns a side, chase, swivels, mortar, barrels, ram, your colours) sails a wide circle 6 km out on empty sea, filmed by a 55 s dolly loop (wake, taffrail, between the masts, top-down, port quarter); weather and day cycle unchanged. Checked in Play mode, handover on SET OUT clean
- [x] Patch 18 playtest zip built (`Builds/Jackdaw_Playtest_Patch18.zip`, 143 MB, from commit e65827a: trim x2/x1.5, title showcase frigate): release build, launches cleanly (15 s, no errors in the log)
- [x] Bug: in windy weather and storms the guns silently refused to fire in deep wave troughs while the aim plane showed them loaded ("dived under" was measured from sea level, troughs reach 4-5 m). Now measured from the local sea surface
- [x] Settings > Aim guide: PLANE (default, the see-through sheet) or LINES (a white line per gun with a 3 m circle where each ball lands). Both checked in Play mode
- [x] Aim plane tore into long stretched triangles, mostly in wave troughs: neighbouring guns were matched by share of their own flight, so a ball hitting the slope ahead after a few metres was joined to one flying 150 m. Now matched by flight time, and the sheet stops between two guns once either ball is down. Max triangle edge in storm waves: 8.8 m over 5,500 frames
- [x] Helper serpent body stretched across the sea: the body tube ran through segments still under water, which stayed where the last strike left them. Every segment now follows the path (under water too). Max gap between segments over 815 strike frames: 2.7 m
- [x] Naval forts fire their five yard mortars, two at most per volley; the next volley waits for those shells to land (red warning rings as usual). Measured: never more than 2 shells in the air, 7 in 40 s
- [x] Patch 19 playtest zip built (`Builds/Jackdaw_Playtest_Patch19.zip`, 143 MB, from commit fbc3cd0: trough firing fix, aim guide setting, aim sheet and serpent fixes, fort mortars): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 20 playtest build (`Builds/Jackdaw_Patch20/`, folder only, no zip as asked; 314 MB, from commit 567537c: kills and kills-per-minute leaderboard tabs, row and name fixes): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 21 playtest zip (`Builds/Jackdaw_Playtest_Patch21.zip`, 143 MB, from commit d8f0d7a: rebalance from the 28 Dec run log, slower late levels, tougher late enemies, no skipped peak): release build, launches cleanly (15 s, no errors in the log)
- [x] Playtest 28 Dec (co-op with a friend): the crewmate stayed on "Waiting for the host to set sail" in both directions. Not reproduced on one PC (LAN, two copies: the client sails). Hardened: the client now leaves the haven even if fitting out a ship fails, and if the host is at sea while it's still in the haven (Sail message lost) it sails anyway; mismatched builds are turned away on joining ("you're on a different version"); join, refusal and sail are now written to Player.log
- [x] Title screen: the online "highest kills" record is gone (it showed the world #1, not you). Your captain's name sits top right; it's used for rooms and for solo runs on the leaderboard (the name box left the Crew tab)
- [x] Level-up: the ship card on the bottom left now draws behind the stats and cards. Picking a card no longer reads past the end of the offer (the ArgumentOutOfRange in old logs)
- [x] Tutorial: flat calm sea, clear skies, no whirlpools, tornadoes or rogue waves, no rocks, wrecks or islands; a see-through blue border round the practice waters that eases the ship back; two small warships instead of the merchant convoy (and warship practice targets); three shots each for broadsides, swivel and mortar (count on the reminder); the TRIM step is now GOLDEN WIND (wait for gold, then Space); slower pacing between steps. Checked in Play mode: waves off, weather clear, 2 navy sloops, border visible
- [x] Crash in the tutorial's crate opening on a Snapdragon X laptop (Adreno, 128 MB): the crate's render texture no longer uses MSAA on GPUs with under 1 GB of their own memory. Cause not confirmed (no crash log from that PC)
- [x] Patch 22 playtest zip (`Builds/Jackdaw_Playtest_Patch22.zip`, 143 MB, from commit d536c08: co-op sail backstop and version check, title name box, level-up card order, calm bordered tutorial, crate MSAA off on weak GPUs): release build, launches cleanly (15 s, no errors in the log). Both captains need this build: older builds are now turned away on joining
- [x] Level-up: the ship card is dimmed behind the same black tint as the XP gauge. The stats panel is pinned under the top row and grows downward (it used to re-centre and slide down under the ship card). Checked with a screenshot
- [x] Tutorial rewritten as one lesson per control, with every other input locked (`Tutorial.Allows`): W twice, S twice (the ship stops and stays furled until the guns are done), hold A for a quarter turn and D back (the bar is the turn, no degrees shown), look left and right, a broadside target to starboard (3 shots), one to port that floats 14 m up for the first shot (aim higher) then sinks to the waterline (2 shots), two close swivel targets, a far mortar target. Each lesson's targets are removed when it ends. Then W again, golden wind, warships, hunters, haven. Stepped through in Play mode (targets spawn where planned and are cleared; sails stay furled until SET SAIL); not played with real input
- [x] Tutorial border no longer shows through the sails: its own shader (`Naval/Border`, normal depth test) instead of the aim line's see-through one. Checked beside the border with sails up
- [x] Settings > USER: captain's name box (moved off the title screen) and your own best kills and kills per minute from the online boards, with rank. Settings opens on it at first launch. The name goes to the Unity player name (spaces as underscores, e.g. Captain_Palak), so every PC and the dashboard show the same name; in game it shows with spaces and no #tag. Not yet seen on a second PC
- [x] Patch 23 playtest zip (`Builds/Jackdaw_Playtest_Patch23.zip`, 143 MB, from commit 3b073d2: guided tutorial with locked controls, border depth fix, dimmed ship card, top-anchored stats panel, Settings > USER with synced names): release build, launches cleanly (15 s, no errors in the log)
- [x] Settings split into tabs: USER, AUDIO, GRAPHICS, CONTROLS (mouse sensitivity and every key, in two columns), GAMEPLAY (aim guide, cinematic hits). Same window height on every tab. Checked with screenshots
- [x] First launch no longer opens Settings by itself. Until a username has been typed once, a blinking yellow diamond sits on the Settings buttons (title, haven, pause menu), the USER tab and the Username row ("Captain's name" renamed). Checked on the title screen
- [x] "YOU MADE THE LEADERBOARD!" is drawn by the results screen itself, after the crate and trinkets, so it's always in front. Checked over a results window
- [x] Summoned Leviathan stretched across the sea: the summon's strike (separate from the helper card's) still skipped placing segments under water, so they stayed at the world origin. It now places every segment on the same extended path as the helper. First frame: no segment at the origin, largest gap 1.8 m
- [x] Key list: the "Astern" key cap (not a real key) is now "LMB  while looking back: drop a barrel". The in-game help card (H) is gone: the keys are listed in Settings > Controls only
- [x] Patch 24 playtest zip (`Builds/Jackdaw_Playtest_Patch24.zip`, 143 MB, from commit 02b44c6: settings tabs with the key list, username hint diamonds, leaderboard banner in front, summoned serpent stretch fix, help card removed): release build, launches cleanly (15 s, no errors in the log)
- [x] Patch 25 playtest zip (`Builds/Jackdaw_Playtest_Patch25.zip`, 146 MB, from commit c9ac4c7: card rarity and reveal, kill streaks, results count-up, the Great War with red sky and Fleet Support, seven new weapons, text that fits its boxes): release build, launches cleanly (15 s, no errors in the log). Co-op protocol 25: both captains need this build
- [x] Patch 26 playtest zip (`Builds/Jackdaw_Playtest_Patch26.zip`, 147 MB, from commit b5e228e: skull-and-sword card backs with a gold border, a slower card reveal, auto-pick counting from the last flip): release build, launches cleanly (15 s, no errors in the log). Co-op protocol still 25, so Patch 25 and 26 captains can sail together
- [x] Patch 27 playtest zip (`Builds/Jackdaw_Playtest_Patch27.zip`, from commit 896ed0d: the 16-item list from your fresh-start run prep plus the Playground speed fix): release build, launches cleanly (15 s, no errors in the log). Co-op protocol still 25
- [x] Patch 28 playtest zip (`Builds/Jackdaw_Playtest_Patch28.zip`, from commit d700d30: HUD layer order, R on crew-manned guns, barrel note, harpoon card text): release build, launches cleanly (15 s, no errors in the log). Co-op protocol still 25
- [x] Patch 29 (from the 58-min run log): two Leviathans took 17 and 14 min, the war came at 49 min (level 28), then levels 27 to 52 in the last 8 min. Monster hull now follows crew damage one to one at a quarter of the old base (about 6 min a fight; a fresh Leviathan 1,013 hull, was 4,050), each sea monster once a voyage; kill XP follows G (the crew's progress, rate-limited) instead of enemy hull, which broke the loop; XP curve about a third lower (level 30 at 16.7k XP, was 25.6k); war at 24 min at the plateau or 27 min regardless; war enemies x1.5 hull, damage and numbers; card offers never repeat a card from the last two offers (XXY and XYX, the rule targets follow) and always hold one weapon while any are left; the Leviathan is hit on its visible body (18 hitboxes), not the hidden straight hull. Checked in Play mode: the hitboxes, the monster hull, 30 rolls with no repeats and a weapon each. Not yet played: the 35-min run length, the war difficulty, Kraken and Whale fight lengths
- [x] Patch 29 playtest zip (`Builds/Jackdaw_Playtest_Patch29.zip`, 144 MB, from commit 9def319: monster hull, XP from G, war at 24-27 min, no-repeat cards with a weapon each, Leviathan body hitboxes): release build, launches cleanly (15 s, no errors in the log)
- [x] Snapdragon crash on entering the haven (her Patch 29 Player.log): the results crate camera got 4x MSAA because her Adreno X1-45 reports 7,989 MB of shared memory, and URP failed to create its multisampled depth/colour copies every frame until the game died. Qualcomm GPUs now get no MSAA and the crate camera asks URP for no extra textures. Patch 29b zip (`Builds/Jackdaw_Playtest_Patch29b.zip`, 144 MB, commit f342a1c) launches cleanly here; not yet tried on her laptop
- [x] Patch 29b co-op test: the Snapdragon laptop no longer crashes, and joining works both ways. The host's card picker showed only its title: holding a Fleet Support charge made the stats panel read past its 6 summon icons (Fleet is the 7th) and throw every frame (92,404 times in the log). Fleet now has an icon, the list is guarded, and a stats-panel fault can no longer hide the cards. Patch 29c zip (`Builds/Jackdaw_Playtest_Patch29c.zip`, 144 MB) launches cleanly; the picker with a Fleet charge not yet seen on screen
- [x] Co-op fix needs a two-PC test over a room code; the crate crash needs her Player.log / crash folder, or an ARM64 build to test **Done (29 Dec, your playtests).**
- [x] Trim x2 untested in a real run: speed may break the balance or make rocks too hard to dodge. Title camera untested on other screen sizes and on Low detail **Done (29 Dec, your playtests).**
- [x] Patch 14 untested in a real run: rebalance feel, MISSION FAILED for escort and Tortuga (only the treasure failure was seen), stopwatch warning state **Done (29 Dec, your playtests).**
- [x] Play-tested only: stats panel, cards and pause menu on screen, damage stages. Not yet seen: audio mix, voice, overlaps in a fight, Esc paths, difficulty. Co-op untested **Done (29 Dec, your playtests).**

## Playtest 11 feedback (27 Dec)

- [x] Kraken grab drags the ship 5 m under (measured: 5.0 m)
- [x] Tortuga dive is a straight line: keeps swimming at 4.5 m/s and sinks at a steady 1.3 m/s, with no pause
- [x] Settings: Attack warnings ON/OFF (under Controls, saved)
- [x] Missing icons: Kite Rig, Diving Bell and the conch
- [x] Whale: the underwater hunt and rise is back, taking turns with the leap
- [x] Whale hull is solid again. A ship it hits is pushed out sideways and can't be driven deep; if one is still pinned after 2.5 s, the two stop colliding for 2 s
- [x] Playground: the results button is "Back to playground" and opens the title with the playground panel
- [x] Far horizon islands fade into the fog instead of popping, and drift with the camera so you rarely close on them
- [x] Playground: sea monster and ghost targets come with no other ships (no patrols, waves, rival navies or avengers; leftovers cleared)
- [x] Balance: **too many ships attack at once and overwhelm the player** (attack director, 27 Dec) (raider and siege-wave rates, how many ships may fire at one player at a time)
- [x] Co-op check of all of the above **Done (29 Dec, your playtests).**

## Playtest 10 feedback (27 Dec)

- [x] Monster and ghost targets: no waves at the site, two navy ships already fighting there, monsters and ghosts hurt navies (team 2)
- [x] Tortuga swims forward while you escort it, and dives slowly while still swimming
- [x] Giant whale: aimed mortar-style leap (also fixes it ignoring a ship with sails furled)
- [x] Kraken: four-tentacle grab that drags the ship under, and a harder slam
- [x] Flat damage, XP and SUNK text (no outline, muted colours). Waiting on your font
- [x] Settings: the active option is framed in gold
- [x] Attack telegraphs on the water: broadsides, chase guns, rams, barrels, Leviathan, kraken and whale
- [x] Aim preview as one see-through sheet (its own commit, to revert if you don't like it)
- [x] New models: Moby Dick whale, dangerous kraken, wise Tortuga with an ancient citadel, wooden crates
- [x] Co-op check of all of the above **Done (29 Dec, your playtests).**

## Overnight 26-27 Dec (big task)

- [x] 12 new animal nations, each with its own hull shape, carved ornaments, sail cut, mast count, emblem and tactic: Scorpion, Peacock, Crab, Shark, Dragon, Penguin, Whale, Dolphin, Narwhal, Sabertooth, Octopus, Pufferfish (26 nations in all)
- [x] Nation tricks: dragon fire breath, whale spout, octopus ink, pufferfish puff, peacock swivel burst, crab and scorpion pincers
- [x] A flagship (great galleon) for every nation: leads fleets from mission 3, rarely hunts you late
- [x] Islands: six shapes (blob, long, crescent, lobed, chain, cliff), dense procedural forest, enemies steer round each lobe
- [x] Kite Rig (leap) and Diving Bell (dive) ability cards: press E, once a voyage (moved off F on 27 Dec; F stays the swivel gun)
- [x] 54 trinkets (bags and chests add slots, up to 6) and 80 cards, including Helper Leviathan
- [x] Heavy splash for the sky drop (CC0 recordings, pitched down, with a deep boom layered under)
- [x] Icons for the new trinkets and cards: 68 generated on your Workers Paid plan and imported. The conch is still missing (Cloudflare's filter wrongly calls every conch prompt NSFW); its fallback shows
- [x] New targets: treasure galleon in a storm (the storm is the 150 s clock), smuggler's cove (rocks and ambushers), ghost fleet at night (seen only close up or in lightning), the Leviathan (rare boss from target 3: dives, chases, surfaces with a bite, only hurt when up)
- [x] ~~Mortar fort siege~~: cut, off the table (you). Escort and Tortuga are built
- [x] Watch every new nation in a real fight (28 Dec)
- [x] Co-op shoves: the Leviathan's bite now shoves every player (each machine shoves its own ship); a client's Kite Rig landing shoves enemies through the host
- [x] Patch 7 feedback: heavy splash approved; wind chimes drop to a third in a fight and swell back after; dragon fire only burns where the flames reach (~30 m, was 70); burning ships catch fire in 2-4 spots across the deck; PLAYGROUND on the title screen (F3 panel anywhere, only in the playground) with a TARGETS tab: pick the target type, the warships' nation and the mission, then sail or swap the current target
- [x] Patch 8 feedback: whale spout shoves twice as hard (and further) and throws a tall column of water; deck fires sit on the deck; Kite Rig / Diving Bell are used up after one use (the card can come again); target ships carry a gold TARGET marker; both Leviathans have one continuous serpent body instead of spheres
- [x] Whale bow redesign (moved to "Ship redesigns" above)

## Next: more sea monsters and targets (your list, 27 Dec)

Ghost fleet and Leviathan played well; these build on them. No longer stretch goals: see "Features to build now" above.
- [x] Giant whale: a sea-monster boss like the Leviathan (rams, breaches, spouts that throw ships)
- [x] Kraken: tentacles that rise around and grab ships, an ink cloud, only the head can be hurt
- [x] Towing system, and an escort target: tow a captured merchant prize home while enemies try to cut it loose
- [x] Tortuga (built 27 Dec, see above)
- [x] Sheets of every nation at every size: `Docs/Screenshots/nations/`
- [x] Patch 6 playtest zip built (`Builds/Jackdaw_Playtest_Patch6.zip`, 118 MB)

## Bug review to zero and the Potato setting (29 Dec, night)

You asked for bug reviews until none were confirmed, and a pass so the game runs on the weakest PCs. Nine rounds of review agents, each from a new angle (file by file, co-op flows, object lifecycle, cards against their text, bosses in co-op, repeats of every bug pattern already found, audio and saves, physics, line by line through the biggest files). I checked every finding in the code before fixing it, and a separate agent reviewed each round's fixes. Found per round: 21, 9, 7, 2, 6, 4, 1, 1, **0**. About 50 fixed in all, three of them mistakes in my own earlier fixes, caught by those reviews.
- [x] Co-op: a client's dodge, ward, Second Wind and crit effects never showed; the host waited only for a client's first card in an upgrade moment; a level gained just before a moment was skipped; a client leaving mid-pick held the sea in slow motion for 45 s; a refused player got the run's traffic (and could be sailed off) and their voice was relayed; JOIN/HOST finishing after a solo SET SAIL
- [x] Co-op: everything that "leads" a moving ship read zero speed for co-op copies (enemy broadsides, swivels, mortars, ram runs, whale leaps, forts, a client's own crews, ram damage). One helper, `Health.Velocity`, now used everywhere
- [x] Captains safe in the haven were still targeted by whirlpools, waterspouts, rogue waves, the Leviathan's bite, peacock bursts and whale spouts
- [x] Waterspouts did a fifth of their damage to captains (every captain counted as a flying Kite Rig above 12 m)
- [x] Cards and trinkets: rare Sea Ward was weaker, and Legendary could switch the ward off; thorns got crits and damage perks; Gust Gunners fired on good trims with five Sail Masters; Lucky Compass only worked when the host wore it; Carronades missing from the stats panel and the co-op difficulty rating; harpoon + chain shot pinned a ship at 20% speed for as long as broadsides kept hitting
- [x] Shark ships stuck as "telegraphing" (never stood down); allies chose targets by what the host's camera saw; Tortuga, allies and the prize counted as enemy kills; a whale sunk mid-leap still slammed for 220; bosses killed mid-dive dropped like stones; fire lit on dived ships; crews aimed at the Leviathan's hidden hull; raiders shelled a sunk prize for 18 s
- [x] UI: edge arrows for things behind you pointed the wrong way; the results animations spun about the wrong point at any resolution but 900 high; END TUTORIAL didn't work on most cards; W/S changed sails while typing a name in the Esc menu; the username box couldn't be typed into at sea; the Esc menu open during a disconnect locked the mouse in the haven; WINDOWED made a window as big as the screen
- [x] Smaller: the war's difficulty rose mid-voyage when won; war XP still followed damage; the war's red sky carried into the next haven; client saw "ROGUE WAVE!" twice; battle damage marks jumped around at each stage; spyglass stuck on while spectating; record-hit banner number; texts for Rum Flask, Davy Jones' Heart, the loss screen and the shop
- [x] **Potato PCs.** New Settings > Graphics > **Effects: POTATO / LOW / MEDIUM / HIGH**, picked from the hardware on first launch (Intel HD/UHD, Qualcomm, 2 cores or under 4.5 GB: Potato; Iris Xe, AMD integrated, 4 cores: Low). Potato draws at 60% resolution with no ambient occlusion, ink outline, bloom/colour grading or anti-aliasing, short hard one-cascade shadows, a fifth of the ocean grid, a quarter of the rain and less spray; High is exactly as before. Detail (models) now defaults to match. **Frame limit** (VSYNC default, 30, 60, NONE): the game was uncapped, which makes laptops run hot and throttle. Ship buoyancy is cheaper (co-op copies skip it, far ships sample the sea once). A slow frame no longer runs up to 16 physics steps to catch up (max 0.1 s)
- [x] Checked in Play mode (30 Dec, you): Settings > Graphics (Effects and Frame limit, switching mid-voyage), the look of POTATO, a waterspout catching you, edge arrows behind you, the results crate animation, and a co-op session (protocol is now 26, so both players need this build)
- [ ] Not changed: the haven island differs slightly per machine (cosmetic); bought-in effects that might read the opaque texture lose it on Potato/Low

## Bug review: damage that doesn't match what you see (27 Dec)

You found the crab biting from far away; three review agents then swept every damage source.
- [x] Crab and scorpion claws measured to your ship's centre (14 m, 22 m on flagships): now to your hull (3.5 m)
- [x] Leviathan bite: 45 m from the centre, before the breach was visible, and a bite on spawn. Now 14 m to the hull, on the breach
- [x] Whale spout damage at about 36-54 m and pufferfish spikes with an 8 m gap: hull-to-hull now (the whale's long shove stays)
- [x] Kite Rig landing hit enemies 55 m away for 80+: now 32 m to the hull, fading to 0
- [x] Dropped barrels hit twice; splash used the first collider found, not the nearest; oil fire measured to centres and didn't shrink with the flames
- [x] Co-op: fire now synced (new Ignite message) and burns only on the host, in half-second ticks; shrapnel falls the same on every machine; a client's ram shoves the enemy
- [x] Fire ticks no longer use up the ward, dodge, thorns or crits; diving or leaping ships can't trigger them
- [x] Guns don't fire while dived; crews, the swivel lock and the helper serpent skip dived, entering or hidden (ghost) ships
- [x] A ship sinking mid-leap no longer lands; dragon and crab keep finding your hull after a refit
- [ ] Not changed (by design or low value): enemy balls pass through other enemies' hulls; the host trusts co-op clients' damage numbers
- [x] Play-tested: crab claws only. Everything else is compiled, not tested, and co-op is untested **Done (29 Dec, your playtests).**

## Second bug review and optimisation pass (27 Dec)

Four review agents read every runtime script; I checked each finding before fixing it, and a fifth agent reviewed my own diff.
- [x] Co-op: client captains took no damage from waterspouts, whirlpools or rogue waves (only the host dealt it, and the host can't move a client's ship). New `Health.HazardDamage`: each machine hurts the ships it simulates, a client's trickle is sent about 4 times a second
- [x] Co-op: "being chased" never worked for clients (it read the velocity of puppet ships, always zero), so Running Wind, Stern Gunners, Gale Force and the chase blessing were dead for them; the host also mis-read clients' speed for Cornered and Captain's Pipe
- [x] Second Wind was spent on hits the 35% hit cap would have made survivable
- [x] Co-op: a client picking a card when the run ended kept the picker open over the results
- [x] Captains who had escaped to the haven still pulled in drifting loot crates
- [x] Clicks went through the Esc menu (picking a card while paused), the haven Settings window (dragging the music slider took a trinket off) and the debug panel (could hit TITLE). New `UIKit.SwallowPointer` makes them modal
- [x] Solo: keys 1-4 picked cards behind the Esc menu, and the 25 s auto-pick ran on while paused. My first fix also froze the clock online, which the self-review caught (it would have held the crew in slow motion); now solo only
- [x] Closing the Esc menu with Esc could leave the mouse unlocked (no mouse look until you clicked)
- [x] Kraken: one big hit from above 2/3 to below 1/3 health lost the second ink and dive
- [x] A hull upgrade or flag recolour left the old gun muzzles and drop points on the ship for the rest of the run
- [x] Editor only: animal sail emblems (Crocodile, Bear...) vanished from the second Play session on (cached meshes destroyed between sessions)
- [ ] Not changed: the forced difficulty (F7/F8, debug) carries into the next voyage, which looks like a tuning convenience; the haven voice hint was dropped on purpose on 25 Dec
- [x] Speed: the 24-ship stress battle went from **181 to 220 fps**, calm sea from **334 to 357 fps** (same seed, RTX 5090 laptop). Found with a new A/B step in the stress test (`Naval/Stress Test (with A-B timing)` switches each script type off for 1.5 s and compares): the ship wakes cost 1.1 ms a frame re-seating foam on the waves. Foam now rides 60 times a second close up and 20 far off, not every frame, with the wave fades worked out once per ship. IMGUI's unused Layout pass is off in all 9 HUD scripts
- [x] Patch 11 playtest zip built (`Builds/Jackdaw_Playtest_Patch11.zip`, 122 MB, from commit e780162): release build, launches cleanly. Co-op playtest with friends next
- [ ] HUD speed-up running in a separate session on its own branch; merge and measure after the playtest
- [ ] Next if more speed is wanted: the two HUDs (about 0.3-0.4 ms each), emblem renderers (288 in a big battle, would need a shader change). Co-op untested; foam and HUD checked by eye in Play mode, the menu fixes compiled, not clicked through

## Whole-codebase bug review and optimisation (26 Dec)

Six review agents read the whole codebase; two more then reviewed my own fixes.
- [x] About 40 findings checked; every confirmed one fixed (one dismissed: EnemySpawner is unused code)
- [x] Second review of my own changes found 4 more bugs I had introduced or missed, all fixed: an empty hull-collider cache made new ships immune to area damage; enemies kept chasing captains who had escaped to the haven; debug fast-forward took bigger physics steps; small ghost ships lost their green glow after the mesh merge
- [x] Ships' static parts merged into one or two meshes (about 160 renderers per ship before); emblems and the wheel are hidden at long range
- [x] Less garbage per frame (80 KB to 18 KB in battle); visual effects follow the waves you actually see at range
- [x] Play-tested only by the stress harness (single player, god mode). Co-op and the bug fixes are compiled, not played **Done (29 Dec, your playtests).**

## Done

- [x] Patch 1 feedback (10 items): commit `591cb40`
- [x] Patch 2 feedback (5 items): `0d457b6`, `de20bed`, `52064a5`
- [x] Patch 3 feedback (28 items): `b74091d`, `5ff589f`
