# JACKDAW: plan to 31 December 2026

**Deadline: Thursday 31 Dec 2026.** The goal is a complete, stable, production-quality co-op build with minimal bugs.

Tick items as they land: `[x]` means done, compiled and committed. Each item notes what still needs a co-op playtest. Feedback history is in `PlaytestFeedback.md`, and AI-development notes for the final report are in `DevNotes.md`.

## Schedule

| Day | Focus |
|---|---|
| Sat 26 | Patch 4 feedback, debug panel, this plan |
| Sun 27 | Playtest Patch 4 with the debug panel; fix bugs; balance pass |
| Mon 28 | Content: one or two new target types, music and sound pass, title and menus polish |
| Tue 29 | Feature freeze at end of day. Bug hunt, performance, co-op edge cases (join, leave, host quit) |
| Wed 30 | Release candidate build; full co-op playtest; fix only crashes and blockers |
| Thu 31 | Final build, zip, README, the end-of-project report |

## Patch 4 feedback (26 Dec)

- [x] Sail and speed indicator on the right; ship card stays left
- [x] Tornadoes whiter and bluish, not grey
- [x] Mortar spyglass not blocked by sails (camera raised above the rig)
- [x] Thrown barrels look like barrels, not capsules
- [x] Every ship has a sail emblem (some had none)
- [x] Debug panel (F3): god mode, one-shot, repair, levels and XP, upgrade moment now, any card, weapons and hull, any trinket, weather, hazards, enemy spawns, sink nearby, teleport, game speed
- [x] Sail card trimmed: no knots, no control hints, no turn multiplier
- [x] Kill counter top-left
- [x] BUG: barrels hurt every ship on the map (direction used as a distance in 8 places)
- [x] Tornado catches, lifts and throws ships
- [x] Sky and deep entries back to real physics; deep rise in about 15 s; debug buttons to test them
- [x] Whirlpool spirals ships down instead of sucking them straight in
- [x] Camera shake capped when bombarded
- [x] Playtest zip: `Builds/Jackdaw_Playtest_Patch5.zip` (patch 4 fixes, Jackdaw rename, generated icons, Steampunk UI)

## Patch 5 feedback (26 Dec)

- [x] Hull damage fills from the stern; new top-down ship silhouette on the hull card
- [x] HUD text fits its frames (upgrade timer, XP, cargo, sail)
- [x] No seam lines in buttons; all buttons the same plate with hover and press animation
- [x] END TUTORIAL returns to where it started (title or haven)
- [x] Gear level badge, Steampunk hazard warning, pills and bars
- [x] "TITLE" button
- [x] No gauges and no hull bar: bigger hull card and ship; the red fill is the meter
- [x] Buttons: no gold side lines; cream text, gold on hover
- [x] graphify code graph for Claude Code
- [ ] Playtest patch 4 visually: emblems at range, barrel model, spyglass height on big ships, sail card position

## Must have before release

- [ ] Co-op playtest of everything in patch 3 that is marked "untested" in `PlaytestFeedback.md`: dead-talk voice, open mic, signal bars, trinket break odds, spawns and dramatic entries, whirlpool and tornado feel, oil barrels, enemy mortar rings
- [ ] Balance pass after level 20: the late game was too easy in bot runs (ships stop being a threat once infamy maxes out). Keep enemies scaling after 45 kills, or send bigger packs
- [ ] Late-joiner and host-quit edge cases checked again with 3–4 players
- [ ] Performance check with 4 players in a storm with tornadoes (frame time, no garbage spikes)
- [x] Final name: JACKDAW, after the ship that inspired the game. Title screen tidied (no trinket count or tutorial hint)
- [ ] README for testers: controls, how to host or join, known issues
- [ ] Final build and zip, tested on a clean PC

## Should have

- [ ] One or two new target types (choose from the ideas below). The bounty hunt or mortar fort siege fit the current systems best
- [x] Generated art (Cloudflare Workers AI): 24 trinket icons, 7 gun icons, 39 card pictures (the title painting was dropped: it looked too AI; the title shows the live harbour again)
- [x] Ship health card redone with the Steampunk UI pack: copper frame, brass hull gauge with a needle, gun pictures
- [x] Steampunk restyle: copper-framed panels across the HUD and menus, brass-capped buttons, copper main button, copper level-up cards; smaller hull card and gauge
- [ ] Critical hits with big gold numbers (skipped in patch 3 because clients can't see crits without a network message change)
- [ ] Decide what cargo is for beyond extra trinkets on escape; decide whether cargo is lost when you sink
- [ ] Music pass: combat versus sailing layers
- [ ] Watch the Lion and Rhino tactics, and the new animal tactics, in real fights

## Future features (after 31 Dec, or if time allows)

### New targets
- Treasure galleon in a storm: catch it before it sails out of the storm, so the weather is the timer
- Bounty hunt: a named rival captain with a trait (fireproof, fast, or rams) who runs and calls for help when hurt
- Mortar fort siege: only mortars really hurt the fort, which makes the spyglass the main tool
- Smuggler's cove: ambushes among rocks, where barrels and oil are strongest
- Escort a prize: one player tows a captured merchant ship while the others guard it
- Leviathan: a sea creature you can only hit when it surfaces; a rare boss for later runs
- Ghost ship at night: visible only up close or in lightning


### Other
- Lobby browser to see open rooms (today you share a room code)
- More crew outfits from the pirate pack (deckhand, shirtless) for crew on deck

## Overnight 26-27 Dec (big task)

- [x] 12 new animal nations, each with its own hull shape, carved ornaments, sail cut, mast count, emblem and tactic: Scorpion, Peacock, Crab, Shark, Dragon, Penguin, Whale, Dolphin, Narwhal, Sabertooth, Octopus, Pufferfish (26 nations in all)
- [x] Nation tricks: dragon fire breath, whale spout, octopus ink, pufferfish puff, peacock swivel burst, crab and scorpion pincers
- [x] A flagship (great galleon) for every nation: leads fleets from mission 3, rarely hunts you late
- [x] Islands: six shapes (blob, long, crescent, lobed, chain, cliff), dense procedural forest, enemies steer round each lobe
- [x] Kite Rig (leap) and Diving Bell (dive) ability cards: press E, once a voyage (moved off F on 27 Dec; F stays the swivel gun)
- [x] 54 trinkets (bags and chests add slots, up to 6) and 80 cards, including Helper Leviathan
- [x] Heavy splash for the sky drop (CC0 recordings, pitched down, with a deep boom layered under)
- [ ] Icons for the 30 new trinkets and 41 new cards (Cloudflare free quota ran out; fallbacks show)
- [x] New targets: treasure galleon in a storm (the storm is the 150 s clock), smuggler's cove (rocks and ambushers), ghost fleet at night (seen only close up or in lightning), the Leviathan (rare boss from target 3: dives, chases, surfaces with a bite, only hurt when up)
- [ ] Cut for now, to discuss: escort a prize (needs towing), mortar fort siege (needs per-weapon damage on the host), Tortuga the turtle (new creature with its own AI)
- [ ] Watch every new nation in a real fight; tune numbers
- [x] Co-op shoves: the Leviathan's bite now shoves every player (each machine shoves its own ship); a client's Kite Rig landing shoves enemies through the host
- [x] Patch 7 feedback: heavy splash approved; wind chimes drop to a third in a fight and swell back after; dragon fire only burns where the flames reach (~30 m, was 70); burning ships catch fire in 2-4 spots across the deck; PLAYGROUND on the title screen (F3 panel anywhere, only in the playground) with a TARGETS tab: pick the target type, the warships' nation and the mission, then sail or swap the current target
- [x] Patch 8 feedback: whale spout shoves twice as hard (and further) and throws a tall column of water; deck fires sit on the deck; Kite Rig / Diving Bell are used up after one use (the card can come again); target ships carry a gold TARGET marker; both Leviathans have one continuous serpent body instead of spheres
- [ ] Whale bow redesign (reads as one big oval)

## Next: more sea monsters and targets (your list, 27 Dec)

Ghost fleet and Leviathan played well; these build on them. Not started; after the freeze they are stretch goals.
- [ ] Giant whale: a sea-monster boss like the Leviathan (rams, breaches, spouts that throw ships)
- [ ] Kraken: tentacles that rise around and grab ships, an ink cloud, only the head can be hurt
- [ ] Towing system, and an escort target: tow a captured merchant prize home while enemies try to cut it loose
- [ ] Tortuga: a giant turtle with an ancient castle on its back; protect it from other navies until it sinks deep enough to dive away
- [x] Sheets of every nation at every size: `Docs/Screenshots/nations/`
- [x] Patch 6 playtest zip built (`Builds/Jackdaw_Playtest_Patch6.zip`, 118 MB)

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
- [ ] Play-tested: crab claws only. Everything else is compiled, not tested, and co-op is untested

## Done

- [x] Patch 1 feedback (10 items): commit `591cb40`
- [x] Patch 2 feedback (5 items): `0d457b6`, `de20bed`, `52064a5`
- [x] Patch 3 feedback (28 items): `b74091d`, `5ff589f`
