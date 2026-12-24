# Pirate roguelike — game design

Working notes for the game built on the `naval-combat` prototype. Names are placeholders.

## Pitch

A co-op pirate roguelike for 1–4 captains. Each run, the crew sails out from a safe haven,
raids a random target for money and cargo, and races home. Levels earned during the run
upgrade your ship; trinkets earned from the run upgrade your captain permanently.

Two builds from one codebase:

- **Web (itch.io):** single-player.
- **Download (PC):** multiplayer with room hosting, up to 4 players. We also try multiplayer in the
  web build; if it doesn't hold up, multiplayer becomes download-only.

## The run (15 minutes max)

1. **Safe haven.** Pick trinkets to equip, then set sail. In multiplayer the host opens a room,
   up to 3 others join, and the host starts the run.
2. **Outbound voyage (about 5 minutes).** Sailing is a skill section, and it earns XP:
   - well-timed speed boosts (catching a gust or wave at the right moment)
   - narrow misses on rocks
   - hard manoeuvres, riding massive waves
3. **The target.** A random location, one of:
   - merchant convoy
   - military fleet
   - naval fort on an island
   Goal: steal money and cargo.
4. **Return voyage.** Sail back to the safe haven with the loot, through the same kinds of hazards.
5. **End of run.**
   - **Win:** at least one captain makes it back. The more captains return, the better the chance
     that the run's trinkets come back intact rather than broken.
   - **Lose:** every captain is sunk.

## Players

- All players are pirates. Every player is a captain with their own ship.
- Co-op against the AI, **with friendly fire on**.
- A sunk captain floats as a wreck and spectates for the rest of the run.

## Progression

### During a run: XP, levels and cards

- XP is shared with the team, with limits, so nobody falls far behind. Whoever gets the kill gets
  a lot more.
- XP also comes from sailing skill (see the outbound voyage).
- **Upgrade moment:** every minute the game slows down, and anyone with enough XP to level
  up picks 1 of 3 random cards. In multiplayer this happens for everyone at the same time.
- Card examples: ram, more cannons, fire shot, longer mortar range, swivel guns, faster reload,
  sail speed, hull strength. Leveling up also expands which cards can be offered.
- **Hulls:** everyone starts on a tiny ship. "New hull" cards grow it through the run.
  - Tiny: about 10 cannons.
  - Medium: more cannons and swivel guns.
  - Large: mortar and everything else.
  - Ram builds are possible at any size.

### Between runs: trinkets

- Each run awards trinkets: permanent upgrades you equip on your captain.
- Trinkets can come back broken (see End of run).

## Enemies

Rival navies, each with its own flag and behaviour (names to be decided):

| Flag | Behaviour |
|---|---|
| Eagle | Sneaky. Tries to get behind you and attack from the stern. |
| Lion | Attacks head-on. |
| Rhino | Rams you, a lot. |

Enemy ships come in the same size classes as players: small, cannon-heavy, swivel and mortar
ships, ram ships. Naval forts sit on islands.

## World

- Open sea with islands, rocks, a safe haven and random target locations.
- Big waves come back as a hazard; the Gerstner ocean is still in the project, currently switched off.

## Art

- No Asset Store art. Models are made in Blender: ships for each hull tier, captains, forts,
  islands, rocks, flags for each nation.
- Until then, gameplay uses the current procedural ships.

## Technical direction

- One codebase. Multiplayer code is left out of the web build with a build-time switch.
- Gameplay is written from the start so the game's state has one owner (the host) and players only
  send input. Single-player is the same game with one captain, so multiplayer is not a rewrite.
- Planned multiplayer stack: Netcode for GameObjects, with Unity Relay and Lobby for room hosting.
  Direct connection works for LAN and testing.

## Build order

1. **Single-player core loop (web).** Run flow (haven, voyage, target, return), loot, XP, the
   slow-down card pick, hull tiers, enemy nations, a fort on an island, trinkets saved between runs.
   Placeholder art.
2. **Blender art.** Replace placeholders with modelled ships, forts and islands.
3. **Multiplayer.** Room hosting for up to 4 players; test on web, fall back to download-only.

## Built so far (stage 1, first pass)

- Run flow: haven screen (wear trinkets, set sail), outbound voyage, raid, return, results.
- First target 1.5 km from the haven, random bearing. Beat it and the next target is marked 1.1 km
  further on, a little tougher each time; sail home whenever you like to bank the cargo.
  Tune with `RunDirector.targetDistance` and `nextMissionDistance`.
- Beating a target sends hunters after you (bounty hunters or a navy); the haven stays locked until
  they're sunk.
- Route: rock singles, clusters and narrow "gates", two side islands, two enemy patrols.
- Encounters: merchant convoy with escorts, navy fleet, fort on an island.
- XP: kills (killer full, rest of crew 30%), loot pickups, close shaves past rocks, sail trim (Space as a gust fills the sails).
- Upgrade moment every 60 s (first at 45 s): slow motion, pick 1 of 3 cards (17 cards), auto-pick after 25 s.
- Hulls: Sloop (5 guns a side), Brig (7, swivels), Frigate (9, swivels, chase guns, mortar).
- Navies: Eagle flanks to the stern, Lion charges then duels close, Rhino rams and circles back,
  merchants flee.
- Cargo never slows the ship. A sunk captain's cargo floats free.
- Loot is pulled in from about 45 m (Grappling Hooks card: +60%); no need to line the ship up.
- Auto-fire crew cards: Gun Crew (broadsides), Bow Gunners, Swivel Gunners, Mortar Crew fire by
  themselves at enemies in their arc.
- Roaming packs of enemy ships turn up every 40 s, growing with run time (capped at 18 afloat).
- XP curve: 40, 63, 96, 139, 192... per level.
- Friendly fire between pirates is on; enemy navies don't hit each other.
- Trinkets: 10 kinds, up to 3 worn, saved in PlayerPrefs. On a win: 1 trinket, +1 for a hold at least
  60% full, +1 for each target beaten. On a loss, nothing new and nothing worn is lost.
- Overtime: after 10 minutes, hunter pairs spawn behind you every 30 s.

Not built yet: big waves as a hazard, hard-manoeuvre XP, multiplayer, Blender art.

## Open questions

- Whether cargo is lost when you sink (for now it floats free).
- Exact trinket-breaking odds per number of captains returned.
- Nation names.
