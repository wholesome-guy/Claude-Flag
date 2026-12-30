# Pirate roguelike — game design

Working notes for the game built on the `naval-combat` prototype. Names are placeholders.

## Pitch

A co-op pirate roguelike for 1–4 captains. Each run, the crew sails out and raids one target
after another, never turning back, until they escape into a haven or go down fighting. Levels earned during the run
upgrade your ship; trinkets earned from the run upgrade your captain permanently.

Two builds from one codebase:

- **Web (itch.io):** single-player.
- **Download (PC):** multiplayer with room hosting, up to 4 players. We also try multiplayer in the
  web build; if it doesn't hold up, multiplayer becomes download-only.

## The run

1. **Start.** Pick trinkets to equip, then set sail. In multiplayer the host opens a room,
   up to 3 others join, and the host starts the run. There is no sailing back here.
2. **Target after target.** Target 1 is marked; beat it and target 2 is marked further on, and so
   on, each a little tougher. Sailing between them is a skill section that earns XP. Targets are:
   - merchant convoy
   - military fleet
   - naval fort on an island
3. **The haven opens.** After a set number of targets (3 for now) a haven opens near the last
   target beaten, and moves up after each one after that. Sail into it to escape and end the run,
   or keep raiding for more trinkets. Hunters chasing you keep it shut until they're sunk.
4. **End of run.**
   - **Escape:** at least one captain reaches the haven. The more captains escape, the better the
     chance the run's trinkets come back intact rather than broken.
   - **All sunk:** every captain goes down. Half the trinkets found this run are lost.
   - Because dying costs half, players are expected to escape early rather than push their luck.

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
- Sometimes, unseen, one card is chosen for your situation (low hull, chased, outnumbered). It is never marked.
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

- Open sea with islands, rocks, a starting harbour, a haven that opens late, and random target locations.
- Gerstner waves are on and scale with the weather.
- Dynamic weather: day and night, clear, windy, rain, storm and hurricane. Storms open whirlpools
  that pull ships in and hurt anything in the core.
- Stylised look: ink outlines, a painted toon sky and a banded toon sea.
- Sea: long swells under the wind waves, so there are many sizes of wave at once. Calm seas are
  smaller now and storms bigger.
- Rogue waves (`RogueWave`): a single huge crest (7–14 m) rolls in from far out at the player,
  avoiding islands, with spray blowing off its lip. Take it on the bow and you ride over it;
  take it side-on and it breaks over the deck once for heavy damage. They are rare in clear weather
  and common in hurricanes. The host spawns them; clients replay them.
- Shipwrecks: one or two per route, run aground on a reef. They're solid and count as rocks.
- Atmosphere (`SeaAtmosphere`, local only): banks of mist drift low over the water, a little in
  clear weather and thick in rain and storms. Big islands sit on the horizon beyond the fog as hazy
  silhouettes (`Naval/Horizon` shader) and are recycled ahead as you sail.
- Sea life (`SeaLife`, local only): dolphin pods race alongside a moving ship and leap; whales
  cruise farther out, blow, dive with their flukes up and sometimes breach in a huge splash.
- Audio (`AudioDirector`): sea, wind and rain ambience mixed by the weather. Music clips dropped into
  `Resources/Audio/Music/{Calm,Battle,Storm,Haven}` play and cross-fade by mood (battle when
  enemies are within ~260 m). Clips in `Resources/Audio/Sfx/<Kind>` replace the synthesised effects.
- Imported packs: `Resources/AssetLibrary.asset` lists the clips and effect prefabs the game uses,
  built from the Asset Store packs by **Naval → Rebuild Asset Library**
  (`Assets/Naval/Editor/AssetLibraryBuilder.cs`, where every choice is written down). It uses the
  Pirate Music Pack (tracks sorted by energy: 2, 6, 8 battle; 3, 6 storm; 1, 4, 5, 7 calm; 5, 7
  haven), Nature Sound FX (sea, rain, thunder), Vefects Wind (wind loop and the gust whoosh),
  Shooting Sound and Free Sound Effects Pack (cannons, explosions, hits), Small Sound Kit (splashes),
  and Cartoon FX Remaster Free (explosions, muzzle fire, water splashes, hit smoke, ship fire).
  Without the packs, everything falls back to the effects built in code.
- Sea life splashes are soft and mostly silent; a whoosh plays when the golden trim window opens.

## Art

- No Asset Store models: models are made in Blender (sound, music and particle effects do come from
  free Asset Store packs, see World): ships for each hull tier, captains, forts,
  islands, rocks, flags for each nation.
- Ships are a kit of Blender parts on top of the procedural hull, so every hull tier and upgrade
  still works. `Tools/Blender/ship_kit.py` builds the kit headless and exports
  `Assets/Naval/Resources/ShipKit/ShipKit.fbx`:
  `blender --background --factory-startup --python Tools/Blender/ship_kit.py -- Assets/Naval/Resources/ShipKit/ShipKit.fbx`
  - Parts: cannon on carriage, gunport with lid, stern castle (gallery windows, quarter galleries),
    forecastle, crow's nest, yard, mast, wheel, stern lantern, railing post, rhino ram, captain.
  - Navy identity: figurehead (player serpent, Eagle, Lion, merchant scroll; Rhino has its ram) and
    an emblem on every lowest sail (skull, eagle, lion, rhino, coin), bent over the sail's billow.
  - Material slots (hull, trim, iron, glow, ...) take the ship's own colours, so one kit serves all navies.
  - Parts are authored in Unity axes; the script converts them. If the kit is missing, ShipBuilder
    falls back to primitives.
- World kit: `Tools/Blender/world_kit.py` exports `Assets/Naval/Resources/WorldKit/WorldKit.fbx`
  (three faceted rocks, three island shapes, two palms, a bush, the haven lighthouse, fort walls,
  gatehouse, gun towers and keep). WorldProps picks a random variant from the shared seed, so
  host and clients still build the same world. Fort guns reuse the ship cannon. It also has three
  horizon islands (unit size, scaled up to mountains), a shipwreck, and whale and dolphin bodies
  with separate tails, so the tails can beat. Shared Blender
  helpers live in `Tools/Blender/kit_common.py`.
- Sail trim cue: wind ribbons (curving particle trails) turn gold for the perfect window, and a second stream blows past
  the captain at the helm (only during gusts), so the player can trim without looking up.

## Technical direction

- One codebase. Multiplayer code is left out of the web build with a build-time switch.
- Gameplay is written from the start so the game's state has one owner (the host) and players only
  send input. Single-player is the same game with one captain, so multiplayer is not a rewrite.
- Multiplayer stack: Netcode for GameObjects 2.x (not 3.x, which pulls in Entities), direct connect
  room codes through Unity Relay, direct IP for LAN.

## Multiplayer (first pass, `multiplayer` branch)

Up to 4 captains, joining by room code (Unity Relay) or by IP on a LAN. Netcode for GameObjects 2.14
(transport and custom messages only, no NetworkObjects) plus the Multiplayer Services package for
Relay. Code lives in `Assets/Naval/Scripts/Net/`.

- **Proximity voice chat:** hold V to talk, B changes your voice. Crewmates hear you from your ship,
  fading out by 280 m; the host only passes your voice on to those in range. Voices: Captain (deep,
  gruff), Old Salt (gravelly, a rum wobble), Parrot (squawk), Plain. The voice is changed on the
  speaker's machine (pitch shift, growl, soft clipping, warm lows, rolled-off highs, a small wooden
  room), packed as 4-bit ADPCM at 16 kHz (about 8 KB/s a speaker) on its own unreliable channel.
  The microphone opens only while V is held. Offline, V plays your pirate voice back to you.
  Name tags glow gold with a pulsing dot while that crewmate speaks.

- **How to play:** in the haven, type a name and press HOST ROOM. A 6-letter room code shows in the
  crew panel (with a COPY button); friends type it into the Join field and press JOIN. No port
  forwarding needed. HOST LAN hosts on this machine's IP instead (port 7777, UDP); friends type the IP.
  The Join field takes either: anything with a dot or colon is treated as an IP.
  Joining only works in the haven, before the host sets sail. Only the host can set sail and sail again.
- **Relay:** players sign in anonymously to Unity Services the first time they host or join a room.
  The project is linked to Unity Cloud (project "Claude Flag"); Relay's free tier covers testing.
  Web builds use secure websockets for Relay; desktop uses DTLS.
- **Who owns what:** the host runs the whole game (enemies, loot, damage, XP, weather, the run).
  Each client steers and fires its own ship and sends its position 20 times a second; the host sends
  everyone else's position 15 times a second and the run state 4 times a second. Remote ships are
  shown 0.15 s behind and blended between reports.
- **World:** rocks, islands, forts, enemies, crates and whirlpools are sent as "build this with seed
  N", so every machine builds the same shapes.
- **Shots:** every shot is sent as an event. A client's shots are only visual on the client; the host
  fires the same shot and applies the damage.
- **Cards:** at the upgrade moment each captain picks their own card; the slow-down lasts until
  everyone has picked (or the auto-pick runs out).
- **Trinkets:** each captain wears their own player's trinkets. At the end each player's own save
  gets the trinkets found.
- **Testing from a build:** `PirateRun.exe -room` (host a room; the code is written to the log as
  `[Net] Room open: CODE`), `-host` (LAN), `-join CODE` or `-join 192.168.1.5`, `-name Anne` (also
  keeps two copies on one PC signed in as different players), `-port 7777`, `-autosail 2` (host sets
  sail by itself once 2 captains are in).

Known gaps:
- No Lobby yet, so there's no list of open rooms to browse: you share the code yourself.
- No joining mid-run. A player who drops out is removed and the run carries on.
- Fire on burning ships isn't shown on clients. Ramming another player's ship pushes against a
  frozen copy of it, so rams between players feel stiff.
- The host's clock drives waves; clients match it, but a long lag spike can put them briefly out of step.

## Build order

1. **Single-player core loop (web).** Run flow (start, chained targets, haven escape), loot, XP, the
   slow-down card pick, hull tiers, enemy nations, a fort on an island, trinkets saved between runs.
   Placeholder art.
2. **Blender art.** Replace placeholders with modelled ships, forts and islands.
3. **Multiplayer.** Room hosting for up to 4 players; test on web, fall back to download-only.

## Built so far (stage 1, first pass)

- Run flow: start screen (wear trinkets, set sail), chained targets, haven escape, results.
- First target 1.5 km from the start, random bearing. Beat it and the next target is marked 1.1 km
  further on, a little tougher each time. Tune with `RunDirector.targetDistance` and `nextMissionDistance`.
- After `havenOpensAfter` (3) targets a haven opens 650 m off to the side of the last target, and
  moves up after each target after that. Reaching it ends the run for that captain.
- Beating a target sends hunters after you (bounty hunters or a navy); an open haven stays locked
  until they're sunk.
- Route: single rocks, packed reefs and "gates" (17-29 m clear gap), two side islands, enemy patrols.
  Every feature keeps at least 35 m of open water from anything already in the sea, so no cracks to wedge in.
- Touching a rock eases the hull off it (drive cut to 3 m/s, a push away, full turn rate), so ships slide off instead of getting stuck.
- Encounters: merchant convoy with escorts, navy fleet, fort on an island.
- XP: kills (killer full, rest of crew 30%), loot pickups, close shaves past rocks, sail trim (Space as a gust fills the sails).
- Upgrade moment every 60 s (first at 30 s): slow motion, pick 1 of 3 cards (31 cards), auto-pick after 25 s.
- Goddess's blessing: at each pick there is a chance (20% + luck%) that one card is swapped for one that fits
  the moment: hull under 40% offers Oak Planking / Carpenter / Iron Bands; a ship on your stern (a Rhino
  ram especially) offers Running Wind / Fair Winds; 3+ enemies near offers crews, Fire Shot, Iron Bands;
  a full hold offers a bigger hold; rocks near offers Copper Sheathing. Nothing marks that card: it should
  feel like luck, and reading the cards to find what you need is the player's job.
- A picked card spins and zooms up into the sky (about 1 s, real time).
- Luck comes from the Lucky Coin card and the Sea Goddess Idol / Mermaid's Scale trinkets.
- Infamy: every ship sunk makes the navies tougher, up to 60 kills: +2% hull per kill (up to +120%),
  aim error down to 45%, wild volleys rarer, reload 25% faster. Forts scale the same way.
- Newer cards: Iron Bands (less damage taken), Plunderer (heal on kill), Copper Sheathing (rocks hurt
  less, more close-shave XP), Running Wind (faster when chased), Last Stand (under 35% hull: faster
  reload, less damage), Salvager (cargo gives XP and repairs), Lucky Coin (+luck).
- Hulls: Sloop (5 guns a side), Brig (7, swivels), Frigate (9, swivels, chase guns, mortar).
- Navies: Eagle flanks to the stern, Lion charges then duels close, Rhino rams and circles back,
  merchants flee.
- Cargo never slows the ship. A sunk captain's cargo floats free. Holds: Sloop 100, Brig 130, Frigate 160.
- Loot is pulled in from about 45 m (Grappling Hooks card: +60%); no need to line the ship up.
- Auto-fire crew cards: Gun Crew (broadsides), Bow Gunners, Swivel Gunners, Mortar Crew fire by
  themselves at enemies in their arc.
- Roaming packs of enemy ships turn up every 40 s, one more ship every 3 minutes, at most 4 a pack (capped at 18 afloat).
- XP curve: 40, 63, 96, 139, 192... per level.
- Friendly fire between pirates is on; enemy navies don't hit each other.
- Trinkets: 16 kinds (new: Sea Goddess Idol, Mermaid's Scale, Captain's Logbook for a 4th card, Barnacled Bell,
  Kraken Tooth, Iron Rivets), up to 3 worn, saved in PlayerPrefs. 1 per target beaten; escaping adds 1, plus
  1 per 40 cargo brought in. On escape each breaks with chance 1 - escaped/total captains. If every
  captain sinks, half (rounded up) are lost. Worn trinkets are never lost.
- Aiming a crewed gun takes it over: the crew leaves that gun to you until you stop aiming, and keeps firing the others. A note names the gun and who has it: LEFT BROADSIDE: CAPTAIN FREE AIM, then LEFT BROADSIDE: CREW AUTO FIRE.
- Upgrade cards include auto-fire crews and a Spotter (aim at a ship to mark it for the crews).
- Floating damage numbers for damage dealt and taken.
- Water effects: every hull throws spray off both sides of the bow, a sheet of water when the bow
  plunges into a wave, a mist at speed, and a lacy foam wake that spreads in a V and rides the waves.
  Splashes are a crown of droplets, a broken spray column, mist and a ring of foam. Rogue waves break
  along the crest: droplets off the lip, spindrift blown back, foam down the face.
- Other effects: gold glints and a flash on level-up, a glint burst on loot, a foam boil and floating
  planks where a ship goes down.
- Sound: music at 0.8 (battle 0.95). Level-up chime, card pick and whoosh, loot chest, sparkle, sinking
  thud and gurgle, a roar for rogue waves, sails snapping full on a good trim (and a hull creak), fire
  crackle on burning ships, and water rushing along your own hull with speed.
- No run clock: a voyage lasts as long as the captain takes. The haven opens after 3 targets.
  Pressure comes from roaming packs (every 40 s, growing every 3 minutes) and avengers after each target.

Not built yet: hard-manoeuvre XP, multiplayer, Blender art.

## Realistic look (removed in patch 3)

A second, realistic look for the ships, sea and sky existed, chosen per player in Settings. Playtesters found the game more fun in the toon look, so patch 3 removed it: the setting, its code paths, the textured kit, sun shafts and colour grading. It is still in git history before patch 3 part 2. The toon captain keeps the skinned rig (`CaptainRig`, low-poly pirate pack) that was built for it.

## Patch 3 systems

Feedback history is in `PlaytestFeedback.md`.

- **Ship card** (bottom left): a top-down hull silhouette filled red by hull health, with gun badges where the guns sit. Each badge shows its own reload, and the current weapon has a gold ring.
- **Ammunition wheel**: hold R, point the mouse, let go. Chase guns on top, mortar right, barrels at the bottom, swivels left; one slice per kind you carry, and weapons you don't have aren't shown. Nothing needs to be aimed first. Playing alone the sea slows to a quarter speed while it's up; in co-op it doesn't.
- **Barrels**: look astern and press LMB; the ammunition wheel picks the type. Fire (standard), fragment (Nail Kegs) and oil (Oil Casks). Barrels float as mines for 25 s. Oil slicks cut a ship's grip and turning and make it spin; fire lights slicks.
- **Mortar**: 380 m range with high arcs. Aiming zooms into a spyglass view. Shrapnel Shells burst in the air.
- **Sails and turning**: furled sails turn up to 1.9× faster.
- **Weather**: whirlpools drag ships in a downward spiral. Waterspouts (tornadoes) wander across the route and pull, lift and fling ships. Rogue waves are about twice as common.
- **Enemies**: ten animal nations with their own emblems, hull shapes, stats and tactics. Every enemy rolls extra weapons (swivels, mortar, chase guns, barrels) from a seeded roll. Infamy reaches full at 45 kills.
- **Numbers**: everything shown ×10, purely display (`Num`). Levels add +4% damage and +2% hull. XP is linear after level 10, and kill XP scales with how hard the ship was.
- **Trinkets**: tiers (common 60, rare 28, epic 10, legendary 2.5 weight). Up to 3 worn copies stack. Break chance scales with the share of the crew lost: none if everyone escapes.
- **Starts**: line abreast 50 m apart, assigned by the host. 15% of runs drop from 500 m up or rise from 500 m down.
- **Voice**: push to talk or open mic. Sunk or escaped captains talk to everyone. A crew list shows signal bars.

## Menus and tutorial

- Title screen (`RunHUD.DrawTitle`): shows once per launch over the live harbour. Set Out, Tutorial, Settings and Quit (no Quit in web builds). The game is called "JACKDAW" (`RunHUD.GameTitle`), after the ship that inspired it. No trinket count or tutorial hint at the bottom. A generated title painting was tried and dropped (it looked too AI-made); `Resources/UI/TitleArt`, if ever added, is still drawn behind the menu.
- Settings are reachable everywhere: the title screen, a Settings button at the top of the haven, and the Esc menu at sea (`GameSettings.Overlay`). They hold master and music volume, mouse sensitivity, push to talk or open mic, quality level and windowed or fullscreen (`GameSettings`, PlayerPrefs `PirateRun.Settings.*`).
- Safe haven: two tabs. **Equipment** has the three worn slots, then the whole trinket collection as cards with picture, name and effect (unfound ones locked, copies counted). **Crew** has room hosting, LAN and voice keys. Tutorial and Set Sail sit at the bottom. The haven no longer lists controls.
- Chain length (`RunDirector.chainLength`): the most targets in one run. After the last one no new target is marked, the haven opens and the objective points there. 0 means endless (the normal run).
- Trinket pictures: `Resources/TrinketIcons/<id>` (for example `compass.png`). A trinket without one shows a coloured badge with its initials (`TrinketIcons`).
- Esc menu at sea (`PauseMenu`): Resume, Settings, a way out, Quit. Alone the game pauses; in a crew it doesn't. The way out: alone, Abandon Voyage (back to the haven, the voyage's finds are lost) or End Tutorial; a crewmate, Leave the Crew (the rest sail on); the host, End Game for Everyone, which drops every crewmate back to their own harbour with a notice ("The host ended the game"). Risky buttons need a second click.
- Spectating: three seconds after your ship sinks (or once you've escaped) the camera shows exactly what a crewmate still at sea is seeing (each player's camera pose is sent with their ship state and relayed by the host, `Msg.Views`); the mouse can't turn it. A / D switch between crewmates.
- Upgrade moments: for the last 5 real seconds before a moment (when anyone has a level to spend) the sea eases into slow motion and the countdown turns into a big gold "UPGRADE INCOMING - HOLD FIRE", so nobody is mid-broadside when the cards appear; cards also ignore clicks and keys for 0.7 s after they show. Players who've picked see who the crew is still waiting for, by name, with a rotating jab ("Bob is asking the parrot for advice"). Spectators hear the whole crew's voices at full volume.
- Proximity voice: full volume within 120 m, fading to silence at 600 m (was 25 m and 280 m), boosted through a soft limiter, with a Crew voices slider up to 200%.
- Crewmates get an edge marker in their flag colour whenever they are off screen or more than 220 m away. Name tags sit just over the captain's hat; enemy health bars sit a little over halfway up each ship's masts.
- XP and levels pop up over your captain like damage numbers ("+25 XP", merged when several land at once, and a big "LEVEL 5!" with a rising bell arpeggio, `Sfx.Kind.Fanfare`).
- XP gauge (`XpGauge`, bottom right in its own square box; the sail card and kill counter are top left): a brass pressure gauge, 108 across and clear of the box frame (the needle reaches across the ticks with a dark outline so it reads in front of them), with the old level badge in its lower gap: the brass gear with the number in gold, always turning slowly and faster while levels wait. No XP numbers (the dial says it all). Gained XP flies from the captain into the dial as sparks; the needle (on a spring) moves only as they land, with a ghost mark ahead of it. From 78% the dial glows, the needle trembles and steam leaks. At full the needle pins for 0.3 s, then the valve blows, and only then come the LEVEL pop, fanfare and ship glints (`Captain.HudLevelFx` hands those to the HUD). Banked levels show as face-down cards in the box's corner. Rotated drawing uses its own matrix: `GUIUtility.RotateAroundPivot` ignores the UI scale and turns about the wrong point away from the top-left corner.
- Stats panel (`StatsPanel`, left side, only while cards are up): hull, speed, turning and cargo; each gun's damage, reload and whether the crew or you fire it; the ram; one-use specials and summons; passive traits. Hovering a card applies it to a copy of the loadout (`ShipLoadout.Clone`) and shows the difference in green. Numbers come from `Captain.StatsFor`, which mirrors `ApplyLoadout` (reloads leave out moment-to-moment effects like Last Stand).
- Trim gusts sound continuous (`GustAudio`): a looping wind bed swells and rises in pitch with each gust, and during the golden window it climbs higher and wind chimes ring over it.
- Tutorial (`Tutorial`): one short, gentle single-player voyage: a chain of one target, then a single small hunter, then the haven. No roaming packs and no patrols along the route. The convoy (one merchant and one small escort) is held back (`RunDirector.holdEncounter`) and only arrives, 450 m ahead, when the "sink the convoy" step starts, after the guns have been taught. For the swivel and mortar steps two harmless practice hulks (`RunDirector.SpawnDummy`, `EnemyShipAI.dummy`: they never move or fire) appear ahead, labelled PRACTICE TARGET, and each step needs a real hit with that gun (or gives up after 75 seconds). Enemies in the tutorial (`RunDirector.gentle`) have 60% health, aim worse and reload slower. The tutorial ship gets a swivel gun and a mortar fitted so every gun can be taught. Ten steps: sails, steer, aim, fire, swivel (hit a target), mortar (hit a target), trim, sink the convoy, hunters, escape. The hunters card waits until the hunter turns up and explains that it locks the haven until it is sunk. Each step pauses the game on a card that shows the controls as pictures (a WASD cluster, a mouse with the buttons lit, a space bar, a marker ring), a two-word title and a few words of hint; pressing the key or clicking resumes, and a small reminder stays below the HUD's top-centre stack until the player has done it. A step whose gun is missing is skipped. Short pop-ups with key pictures cover upgrade cards and cargo when they first happen. End Tutorial and the results screen go back to the haven.
- Generated art: free, from Cloudflare Workers AI (FLUX.1 schnell for icons, FLUX.2 klein for the title, inside the 10,000 Neurons a day free tier). `Tools/ImageGen/cf_generate.py` reads the prompts in `Tools/ImageGen/art.json` and the `CF_ACCOUNT_ID` / `CF_API_TOKEN` environment variables, and saves raw images to `Tools/ImageGen/out` (not in git). `Naval/Import Generated Art` cuts out the icons' flat backgrounds, scales them to 256 px and writes `Resources/TrinketIcons/<id>.png`, `Resources/GunIcons/<id>.png` (from `gun_<id>`), `Resources/CardIcons/<id>.png` (from `card_<id>`), and `Resources/UI/TitleArt.png` only if a title painting was generated (`title` argument). Gun pictures sit on the ship card; card pictures sit at the top of each level-up card.
- Ship card art: the "Steampunk UI" Asset Store pack (Gentleland), in `Assets/ThirdParty/SteampunkUI` (not in git). `Naval/Rebuild Asset Library` puts four of its sprites in the library (card backing, copper frame, brass gauge, needle). The pack also frames every `UIKit.Panel` (copper border around the dark fill), draws `UIKit.Button` (brass-capped plates, copper for the main button) and the level-up cards. `UIKit.NineSlice` draws a sprite using its import border. Without the pack, the plain look is drawn instead.

## Addiction and the ending (decided 29 Dec)

**Cards revealed one by one.** Every level-up card has a rarity: common x1, rare x1.3, epic x1.7, legendary x2.2 (the same card, stronger). Cards come up face down with a glow in their rarity colour (grey, blue, purple, gold), then flip one at a time, each flip a note higher. Rare cards get a bigger sting and a small shake, legendaries the full burst. About 5% of revealed cards crack and upgrade one rarity on the spot. About 0.25 s a card; late in a run commons flip fast and only rare or better get the full show; a click skips. Solo adds the reveal to the slowdown; co-op fits it inside the timer.

**Number go up.**
- Pickup sounds climb a note with each pickup in quick succession and reset after a short gap.
- Repeated hits on one ship merge into one number that keeps climbing and swelling.
- Kill streak: kills close together build a capped multiplier on XP and goods ("x5 PLUNDER STREAK"); it breaks if you stop.
- End-of-run screen counts up every stat, stamps NEW BEST on records and shows the nearest leaderboard rank ("3 kills from #12").
- Loot pulls towards you from further away; cargo holds are 10x bigger.

**The Great War (the final mission).** The first time difficulty reaches its plateau (around 30-35 min) a banner and countdown announce the war: pirates against the nations. Every nation's flagship comes with its army, in waves, sized by crew count, with a cap on ships afloat (lower on Low detail). NPC pirate ships fight on your side. Win and choose: sail home to the haven (the run counts as a victory) or press on into endless mode, which keeps climbing.

**Notoriety.** Each war won adds +1 Notoriety, saved between voyages; future voyages start harder. Shown in the haven and on the leaderboard.

**Fleet Support** (trinket, only from winning the war, never breaks). Once per voyage, a group of pirate ships comes to help you and leaves when its timer runs out. More copies make the pirates stronger and better armed.

## Open questions

- Whether cargo is lost when you sink (for now it floats free).
- What cargo is for beyond extra trinkets on escape.
- Exact trinket-breaking odds per number of captains escaped.
- Nation names.
