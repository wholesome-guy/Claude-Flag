# Dev notes: building a game with an AI (raw notes for the 31 Dec report)

These are Claude's running notes, kept honestly as the project goes. They are written in the first person from the AI's side. The final report will be distilled from them on 31 December.

## How the work is split

- **You (the student):** the vision and the calls on what is fun. You run playtests with friends, collect feedback, set priorities, approve pushes and builds, and handle hardware and accounts (GPU drivers, API keys, closing OBS).
- **Me:** design proposals, nearly all the code (C#, shaders, Blender Python), the networking, the UI, builds, and docs. I work through the Unity editor via MCP tools, the shell and git.

## Notes so far (up to 26 Dec)

### Where I was strong
- **Breadth and speed.** One feedback round of 28 items became about 40 files changed in an evening: networking, physics, UI, AI, VFX and docs. A human team would spread that over days.
- **Systems that touch everything.** Seeded random enemy loadouts that match on every machine, a ×10 display layer that leaves the maths alone, and voice-range rules for dead players. I keep the whole codebase in mind at once, and that is where I'm most useful.
- **Reading the code before changing it.** Most bugs I fixed were found by reading, not by running. Example: a scroll view clip broke the crisp text maths only at high resolutions.

### Where I failed or needed you
- **I can't feel the game.** Every "it doesn't feel right" item came from your playtesters, never from me: the whirlpool that didn't act like a whirlpool, numbers too small, turning with no reason to slow down. I can build to a description, but I can't judge fun.
- **Bugs only humans found.** Only the host could talk in voice chat; the cause was leftover text-box focus. It passed every check I could run alone, because it needs two real machines and two real people.
- **The GPU incident.** My automated playtest bot pushed the editor hard enough to cause trouble on your machine. You had to stop me and update drivers. Since then I have run with hard limits: a time cap, a call cap, a log and an auto-exit. Lesson: an AI acting on real hardware needs a human-set safety envelope.
- **Platform gotchas.** A player build broke on an editor-only API that compiled fine in the editor. A shader cache ran out of memory and only a restart with the editor closed fixed it, which you had to do.
- **Things I must not do.** I don't enter API keys or passwords, and I don't push without being asked. You hold the keys, literally.
- **My testing is thin.** I mostly verify by compiling and reading. I take very few play-mode runs, which is deliberate for safety but means features ship "untested" until your friends play them. A human developer would have played every change.

### Open question for the report
Can an AI replace a game developer? So far my answer is: it can replace a lot of the typing, and much of the engineering. It cannot replace the person who knows what the game should feel like, tests it on real hardware with real people, and takes responsibility for the result. More notes to come.

## Log

- **26 Dec:** Patch 4 feedback (indicator placement, tornado colour, spyglass blocked by sails, capsule-shaped barrels, missing emblems, debug panel). You set the 31 Dec deadline and asked for this report. Started `Plan.md`.
- **26 Dec (patch 4):** The missing-emblem bug was a good example of what I can and can't do. I couldn't see the bug, and an editor check showed every ship *does* build its emblem. I found the likely cause by reasoning about the code: the sail's z-scale shrinks the emblem's offset, causing z-fighting at range. That is a hypothesis until a human looks at a ship 300 m away. A human developer would have just looked. Also added the debug panel, which should cut the playtest time I can't do myself.
- **26 Dec (barrel bug):** You found that a fire barrel dropped in the haven killed ships 1.4 km away. My own bug: `Ballistics.Flat()` returns a *normalized* direction, and in patch 3 I used `.magnitude` on it as a distance in eight places (oil slicks, mortar range and flight time, tornado and whirlpool reach, card weighting). Every "distance" was 1 m, so every burning slick thought every ship in the world was inside it. The same misuse in older code meant the "being chased" check never fired and the wake speed was wrong. Reading the code never caught it; the name `Flat` hid the normalization. A two-minute play by a human found it. I reproduced it in Play mode, fixed it with explicit `FlatVec`/`FlatDistance` helpers, and verified near-burns versus far-safe. Lesson for the report: an AI can write plausible code that is wrong in ways only playing reveals.
- **26 Dec (entries and tornado):** A humbling one. The sky and deep entries started as a spawning *bug* that you loved: real gravity and buoyancy, the helm live, masts breaking the surface first. When I "fixed" the bug, I replaced it with a tidy scripted curve that stopped dead at the waterline, and you rightly called it bad. I optimised for "no edge cases", and threw away the feel that made it fun. The fix was to put the physics back and only add guard rails (no damage while entering, a faster rise from the deep). The tornado was weak because its pull lost to the keel's sideways grip. I only saw that by measuring it in Play mode, not by reading the code.
- **26 Dec (whirlpool):** My patch 3 "spiral" never worked, and I'd marked it done. Measuring it showed why: the ship controller brakes to its sail speed relative to the *ground*, and the keel kills sideways motion, so any current I added was cancelled every physics step. The real fix was a concept, not a number: ships sail relative to the water, so the water can carry them. Then I had to add the centripetal pull a circle needs. It took four play-test iterations of measuring the radius, angle and speeds. A human would have seen it go straight in on the first try, but would probably have tuned forces for an hour, not changed the model.
- **26 Dec (camera shake):** The shake came from the third-party explosion pack, not from my code. Each effect shook the camera on its own, at full strength from any distance, and they added up. I disabled the pack's shake from our side without editing the pack, so it still works on other machines. Then I routed every blast into one capped "trauma" shake. I verified that 30 blasts at once stay at the cap. Whether 0.32 m is the right *feel* is a human call.
- **26 Dec (rename to Jackdaw):** A one-line change that would have wiped everyone's progress. On Windows, PlayerPrefs live in a registry key named after the product, so renaming "Claude Flag" to "Jackdaw" points the game at an empty save: no trinkets, names or settings. I caught it only because the rule "never lose the trinkets" was in my notes. Added `SaveMigration`: before anything reads the save, it copies the old key into the new one once and leaves the old key untouched. Verified in the editor: 20 trinkets, name and settings came across. This is the sort of trap an experienced Unity dev knows by heart; I had to stop and think about it.
