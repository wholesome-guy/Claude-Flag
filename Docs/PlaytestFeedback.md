# Playtest feedback log

Every piece of friend-playtest feedback so far, what was done about it, and where it stands. Newest patch first. "Untested" means it compiles and was built, but nobody has played it in co-op yet.

## Patch 11 feedback (27 Dec 2026, solo)

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | Kraken should pull you 5 m down | The grab steers the ship to 5 m below its float line, measured from the sea surface (5.0 m in the editor) | Done |
| 2 | Tortuga stops before it descends | The dive moves it by hand: constant speed and heading, depth falling in a straight line, nose tipped 9 degrees | Done |
| 3 | Too much red when many ships attack | Settings: Attack warnings ON/OFF. "Too many ships attack at once" is on the plan for the balance pass | Done / Balance |
| 4 | Icons still missing | Kite Rig, Diving Bell and the conch generated and imported | Done |
| 5 | Whale lost its underwater attack | Restored: it hunts you from below, a circle warns for 1.2 s, then it bursts up under the ship. It takes turns with the leap | Done |
| 6 | Playground "Sail again" goes to Set Out | Now "Back to playground": the title screen with the playground panel open | Done |
| 7 | Whale passing through ships feels bad | Solid again. Ships it hits are pushed clear, never driven deep, with a short no-collision fallback if still pinned | Done, needs your feel check |
| 8 | Distant islands pop in and out | Horizon islands fade into the fog at both ends and drift with the camera | Done |

## Patch 10 feedback (27 Dec 2026, solo)

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | Monster and ghost targets: no enemies spawning at the site; enemies on the way and two navy ships at the site; monsters and ghosts hurt navy ships too | No reinforcement waves within 700 m of a monster or ghost target; two navy ships are already fighting the monster (or the ghosts) when you arrive. Monsters and ghosts are their own team, so shots go both ways; the whale's leap, the Leviathan's bite and the kraken's tentacles go for navy ships too | Done, seen in editor; co-op untested |
| 2 | Tortuga should sail forward while you escort it, and dive slowly while moving | Swims on the voyage's heading at about 5.5 m/s with a lazy meander, turning away from land; the dive takes 26 s, nose down, still swimming | Done, seen in editor |
| 3 | Giant whale ignored me with sails furled | Its ram AI turned away when close, and its breach overshot a still ship. Replaced by an aimed leap (item 4) that leads moving ships and lands on still ones | Done, seen in editor |
| 4 | Kraken attack looks like tickling: grab from all sides and pull under, tentacle slams; whale leaps at you like a mortar shell | Kraken grab: four tentacles rise round the hull, wrap it and drag it down for 4 s (damage over time), then let go. Slam: rears 30 m and whips down. Whale: a high arc onto where your ship will be, with a red circle for the whole flight; it passes through ships in the air so it can't lock onto a hull | Done, seen in editor; co-op untested |
| 5 | Damage, XP and SUNK text too cartoonish: no outline, flatter colours | Outline, bevel and tilt removed; soft shadow only; muted parchment, rust and slate colours. Font still to come from you | Done, not yet seen in game |
| 6 | Settings: can't see which option is on (push to talk / open mic, windowed / fullscreen) | The active option has a gold frame, the other is dimmed (also the quality buttons) | Done, not yet seen in game |
| 7 | Telegraph enemy attacks: red lanes for broadsides and chase guns, a growing red circle round barrels, the ram path, monster attacks | Red lanes on the water 1 s before a broadside and 0.7 s before chase guns; ram path while a ship charges; blast-sized disc round enemy barrels that brightens as a ship nears or the fuse runs out; discs for the Leviathan's bite, the kraken's slam and grab, and the whale's landing. Sent to every crewmate | Lanes, barrel and kraken discs seen in editor; co-op untested |
| 8 | Aim lines: one thin, transparent curved sheet instead of tubes; same for chase guns | Every gun's flight path joined into one feathered sheet; a single gun or the mortar gets a thin ribbon. Its own commit, easy to revert | Done, seen in editor |
| 9 | New models first: Moby Dick whale, dangerous kraken, wise old Tortuga with an ancient citadel, wooden crates | Two helper agents from your references: scarred pale whale with jaw, teeth and harpoons; armoured spiked kraken with glowing eyes and beak; mossy stone turtle with a mountain, a pale domed citadel and waterfalls; plank crates with battens and nails | Done, seen in editor |

## Patch 5 (26 Dec 2026)

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | Hull card damage fills from the top | Red now rises from the stern | Done, verified in editor |
| 2 | Upgrade timer and level text too big, overlapping the frame | Smaller label and time, taller panel; XP panel re-laid out with a gear level badge | Done, verified in editor |
| 3 | Black cut lines across the buttons | Nine-slice cells now snap to whole screen pixels, so no gaps between slices | Done, verified in editor (2x capture) |
| 4 | SET SAIL looks preselected, rectangular, no hover or press animation | Every button uses the same Steampunk plate; the main one only has gold text. Buttons grow 5% on hover and shrink 3% when pressed, eased | Done, verified in editor |
| 5 | END TUTORIAL from the title goes to the set-sail screen | Remembers where the tutorial started; from the title it goes back to the title (button and pause note say so) | Done, verified in editor |
| 6 | Bright gold level circle and hazard warning don't match the Steampunk look | Level badge is a brass gear; hazard warning, pills and bars use the pack's plates and bars | Done, verified in editor |
| 8 | Hull card ship silhouette is boring | New top-down ship from the reference: pointed bow, bowsprit, straight sides, square stern, planks, deck breaks, grating, mast rings | Done, verified in editor |
| 9 | Gauges for everything, or no gauge on the hull | Tried both with screenshots; you chose no gauges. Gauges removed, then the hull bar too: the red in the ship is the hull meter. The card and ship are bigger | Done, verified in editor |
| 10 | "< TITLE" button | Now "TITLE" | Done |
| 7 | Graph out the codebase (graphify) | Installed; code graph of `Assets/Naval` and `Tools`, hooked into Claude Code | Done |
| 11 | SET OUT has gold lines at the plate's ends; make it white, gold on hover | The gold inner outline is gone; every button has cream text that turns gold on hover | Done, verified in editor |

## Patch 4 (26 Dec 2026)

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | Sail/speed indicator to the right, ship card stays left | New bottom-right card with just the sail setting and pips (no speed, no control hints) | Done, untested |
| 2 | Tornadoes too grey | Funnel now white spray fading to sea-blue | Done, untested |
| 3 | Mortar spyglass blocked by own sails | Spyglass eye rises above the masthead (mast height + 5 m) and clips rigging within 6 m of the lens | Done, untested |
| 4 | Barrels look like capsules | Real barrel model: bulging staves, iron hoops, a band in the barrel's type colour (fire red, nails grey, oil black). Used in flight, floating and on deck | Done, untested |
| 5 | Some ships have no sail emblem | Emblems sat a few cm off the cloth, and that gap shrank as sails eased, so they z-fought and vanished at range. Each emblem layer is now kept a fixed distance off the sail | Done, untested |
| 6 | Debug panel for faster playtests | F3 panel: cheats, weapons, cards, trinkets, world | Done |
| 7 | Kill counter top-left | Ships you sank yourself, beside the level badge | Done, untested |
| 9 | Tornado does nothing; it should lift and throw you | Pull strong enough to beat the keel. In the core the ship is caught, carried 2.8 s round and up the funnel to about 42 m, then thrown out along the spin at 34 m/s. Big splash on landing | Done, verified in editor |
| 10 | Sky and deep entries feel bad since they were scripted | Back to real physics like the original bug: helm live, the ship plunges in and bobs up on its own buoyancy, or rises masts-first from the deep (helped up to 26 m/s until the last 45 m). Can't be hurt until settled. Debug panel: DROP FROM SKY / RISE FROM DEEP / TORNADO ON ME | Done, verified in editor |
| 11 | Deep rise too slow; aim for about 15 s | Boost up to 52 m/s until the last 35 m: surfaces in about 15 s from 500 m | Done, verified in editor |
| 12 | Whirlpool sucks ships straight in, no spiral | Ships now sail *relative to moving water* (new water-current input for sails, keel and turning). The whirlpool sets a fast round current with slow inflow, plus the pull a circle needs: about half a lap per 13 s while tightening and sinking down the funnel. The core grinds the hull, then spits the ship out after 4 s | Done, verified in editor |
| 13 | Too much camera shake when bombarded from all sides | The Cartoon FX explosions each shook the camera at full strength from any distance, and the shakes stacked. Their own shake is now off. Every blast feeds one shared shake that fades with distance (none past 110 m), adds less as it builds up and is capped at 0.32 m and 1.4° | Done, verified in editor |
| 8 | BUG: barrels hurt every ship on the map | A direction helper was used as a distance (always 1 m), so burning slicks lit every ship everywhere. Fixed in 8 places, including mortar range/flight, tornado and whirlpool reach, and the never-firing "chased" check | Fixed, verified in editor |

## Patch 3 (25 Dec 2026)

Commits `b74091d` (part 1) and the part 2 commit after it.

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | A sunk (spectating) teammate should talk to everyone, not by proximity | Captains who are sunk or escaped are heard by everyone at full volume, and hear everyone (`VoiceChat.InRange`, `VoicePlayer`) | Done, untested |
| 2 | Push to talk and always-on options | Settings → Voice chat: PUSH TO TALK / OPEN MIC. Open mic uses a noise gate (RMS 0.018, 0.5 s hold) | Done, untested |
| 3 | Teammate names top-left with signal bars instead of highlighting name tags | Crew list under the captain panel: flag colour, name, speaker icon while talking, 3/2/1/0 bars for >50% / >20% / in range / out of range | Done, untested |
| 4 | Enemies use mortars and swivels | Enemies roll extra weapons and use them: swivels close in, chase volleys, mortars with a red landing ring, barrels astern | Done |
| 5 | Barrels: look astern + LMB; fire, fragment, oil | Every hull has a barrel rack. Fire is standard; the Nail Kegs and Oil Casks cards add fragment and oil. R cycles. Barrels float as mines; oil slicks make ships skid and spin, and fire lights them | Done |
| 6 | Whirlpool should drag you in a downward spiral you fight out of | Whirlpools now match the ship's velocity to a spiral (spin grows to the core), pull it down and heel it in. Full sail can escape from the rim, not from the core | Done, needs feel test |
| 7 | Ships should turn faster with sails furled | Up to 1.9× turn rate with sails furled, 1.35× at half sail | Done |
| 8 | Tornadoes; more big waves | Waterspouts in windy weather and storms: they wander across your path, pull ships in, spin and lift them, then fling them out. Rogue waves about twice as often, up to 3 at once | Done, needs feel test |
| 9 | XP multiplier cards | Study the Charts (+20% XP), Bounty Hunter (+35% kill XP), Old Salt (+40% XP, level 6) | Done |
| 10 | Levels after 10 too slow; hard ships should pay more | XP curve goes linear after level 10. Kill XP scales with hull size, toughness, infamy and extra weapons | Done |
| 11 | Health bar as a top-down ship, transparent black filled with red | Bottom-left ship card: hull silhouette in black, red fills from the stern, a white damage trail | Done |
| 12 | Gun icons on the ship card | Cannons port and starboard with counts, chase gun at the bow, mortar in the middle, swivels at the four corners, barrels at the stern with the loaded type | Done |
| 13 | Card bottom-left; move cooldown onto the icons | Each icon shows its own reload; the current weapon has a gold ring. The old weapon strip is gone | Done |
| 14 | Numbers feel too small | All shown numbers ×10 (display only), damage numbers count up and merge for 0.6 s, and level scaling adds +4% damage and +2% hull per level | Done |
| 15 | Upgrade ease-in 5 s → 3 s | 3 s | Done |
| 16 | Scrap the realistic look | Removed: the setting, the code paths, the textures, the realistic kit, sun shafts and grading | Done |
| 17 | More ship variety: ten animal nations | Crocodile, Bear, Deer, Tortoise, Cat, Crane, Leopard, Spider, Elephant, Giraffe. Each has colours, a procedural emblem, hull proportions, stats and a tactic (ambush, snipe, circle, trap…) | Done |
| 18 | Random weapons per enemy; accuracy grows with kills | Weapons rolled per ship (seeded, so every player sees the same ship). Infamy reaches full at 45 kills and also sharpens swivel, mortar and chase reloads | Done |
| 19 | Trinket breaking by how many died | 0% if everyone escapes; 10% / 25% / 35% per trinket at 1 / 2 / 3 of 4 lost, scaled by crew size; half are lost if all sink | Done, untested |
| 20 | Spawns broken (5 km away, in the sky, on the sea floor) | The host assigns a line abreast 50 m apart. 15% of runs get a cool entry: everyone drops from 500 m or rises from 500 m deep | Done, untested |
| 21 | Equipment tab still broken at 2560×1600 | It was resolution related: crisp text was drawn in the wrong place inside a scroll view. The collection now pages by row | Done |
| 22 | Do duplicate cards/trinkets stack? | Cards: yes, multiplicatively, up to each card's cap. Trinkets: they did not; now up to 3 worn copies stack | Answered / done |
| 23 | Trinket tiers | Common, Rare, Epic, Legendary, with weighted drops and coloured outlines | Done |
| 24 | More target types beyond convoy/fleet/fort | Concepts only, see below | Suggested |
| 25 | Mortar airburst card | Shrapnel Shells (level 4): shells burst over the target into 9 fragments, ring ×1.8 | Done |
| 26 | Mortar arc too low | 4.2–6.8 s flights, much higher arcs | Done |
| 27 | Spyglass mortar aiming | Holding aim zooms the camera (FOV 36 → 11 with range) behind a brass lens with the impact ring | Done |
| 28 | More mortar range | 380 m (was about 180 m) | Done |
| C1 | Ships that fly briefly and dive to escape | Concept only, see below | Suggested |

### Concepts to discuss

**New targets (item 24):**
- **Treasure fleet in a storm.** A slow galleon follows a fixed route through a storm cell; you have until it leaves the storm. Weather becomes the timer.
- **Bounty hunt.** A named rival captain with a trait (fire-proof, fast, rams) who flees and calls help when hurt. They escape if you lose them in fog.
- **Sea fort siege by mortar.** Forts only take real damage from mortars; cannon ships defend them. This makes the spyglass the main tool.
- **Smuggler's cove.** Ships hide among rocks and ambush; barrels and oil are strong in narrow water.
- **Escort a prize.** Tow a captured merchant to a marker while waves attack it. It's co-op friendly: one tows, the others guard.
- **Leviathan.** A sea creature that dives and surfaces; hit the weak spot only when it breaches. Rare, a boss for later runs.
- **Ghost ship at night.** Only visible in lightning or close up, so you aim by sound and flashes.

**Flying and diving ships (C1):**
- One rare relic per run, such as a "Storm Kite" or a "Diving Bell", gives one active use with a long cooldown.
- **Flight:** the ship lifts about 20 m for 4 s, out of whirlpools and over rams, and lands with a splash that pushes nearby ships. It can't fire while airborne.
- **Dive:** the ship drops under for 3 s and can't be targeted. It surfaces with a wake that hurts small ships.
- It is an escape button, not a combat mode. Keep the cooldown at 60 s or more so it saves you once a fight.

## Patch 2 (24–25 Dec 2026)

Commits `0d457b6`, `de20bed`, `52064a5`.

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | A tester picked an upgrade by accident | The last real seconds before an upgrade ease into slow motion with an UPGRADE INCOMING – HOLD FIRE countdown; cards ignore input for 0.7 s | Done (now 3 s, patch 3) |
| 2 | Show who is still choosing, so others can tease them | Players who are done see the names still choosing | Done |
| 3 | Spectators shouldn't rotate the view | Spectators see exactly the watched player's camera; mouse locked | Done |
| 4 | Trinket text not centred in worn slots | Centred | Done |
| 5 | Only the host could talk | Push to talk was blocked by leftover text-box focus; fixed | Done |

## Patch 1 (24 Dec 2026)

Commit `591cb40`.

| # | Feedback | What was done | Status |
|---|---|---|---|
| 1 | Proximity voice too quiet | Full volume to 120 m, soft-limited boost, Crew voices slider to 200% | Done |
| 2 | Proximity range too short | 600 m | Done |
| 3 | Hard to find teammates | Edge-of-screen markers in each crewmate's flag colour | Done |
| 4 | Name tags and enemy health bars too high | Name tags at the captain's head; enemy bars sized to each ship | Done |
| 5 | Tutorial too hard | Two-ship convoy, held back until the guns are taught | Done |
| 6 | Tutorial doesn't teach swivel or mortar | Harmless practice hulks that the swivel and mortar must hit | Done |
| 7 | Settings everywhere | Title screen, the haven (button) and the Esc menu at sea | Done |
| 8 | Golden wind sound cuts out | Continuous gust wind with a rising pitch and wind chimes in the golden window | Done |
| 9 | Show level-ups like damage numbers, with a sound | XP and level pop-ups over the captain with a level-up arpeggio | Done |
| 10 | Spectating and quitting mid-game (top priority) | Spectate a crewmate (A/D) after sinking or escaping. The Esc menu has abandon, leave crew, end game for everyone (host) and quit; crewmates are told when the host ends the game | Done |

## Before the friend playtests

Earlier solo feedback and bot playtests are in `PlaytestReport.md`. The changes from them were: no run clock, a gentler tutorial with keyboard prompts, crisp UI text with no hover highlight, and Settings moved out of the haven (later restored).
