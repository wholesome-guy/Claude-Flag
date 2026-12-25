# Playtesting with a friend

How to give a friend the game and sail together. You'll need about 10 minutes the first time.

## 1. Make the build (you)

A Windows build is already made in `Builds/PirateRun/`. To make a fresh one after changes:

1. In Unity: **File → Build Profiles**, pick **Windows**, check that `Scenes/NavalCombat` is the only
   scene ticked, then **Build** and choose the `Builds/PirateRun` folder.
2. Wait for it to finish (a few minutes). The folder holds `ClaudeFlag.exe`, `ClaudeFlag_Data`,
   `UnityPlayer.dll` and a few more files. **All of them are needed**: the .exe alone won't run.

## 2. Send it

1. Right-click the `PirateRun` folder → **Compress to → ZIP file**.
2. Send the zip by Google Drive, OneDrive, WeTransfer or Discord (Discord's limit may be too small;
   check the zip's size first). Don't send the `Builds` folder's `..._BurstDebugInformation_DoNotShip`
   folder if one is there: it isn't needed.
3. Your friend unzips it anywhere (not inside the zip preview: **Extract all** first) and runs
   `ClaudeFlag.exe`.

**Windows SmartScreen** will say "Windows protected your PC" because the game isn't signed. That's
normal for a home-made build: **More info → Run anyway**. The firewall may ask to allow network
access: allow it on **private** networks (and public if you're on a hotspot), or joining fails.

## 3. Play together

Both of you start the game. You'll be in the **haven** (the start screen).

**Over the internet (normal case):**
1. Both type a name.
2. You press **HOST ROOM**. A 6-letter room code appears in the crew panel; press **COPY** and send it.
3. Your friend types the code in the **Join** field and presses **JOIN**.
4. When their name shows in your crew panel, you press **Set sail**. Only the host can set sail.
   Nobody can join after that, so make sure everyone's in first.

The first time each of you hosts or joins, the game signs in to Unity's services anonymously. That
needs a working internet connection and takes a few seconds.

**Same Wi-Fi / same house:** you can press **HOST LAN** instead and your friend types the IP address
shown. Use this if the room code ever fails.

## 4. Controls

| Key | What it does |
|---|---|
| W / S | Raise / lower sails |
| A / D | Steer |
| Right mouse (hold) | Aim the broadside |
| Left mouse | Fire |
| Space | Trim the sails when a gust hits (perfect timing = speed boost) |
| F / Q | Swivel guns / mortar, once you have those cards |
| 1–4 or click | Pick a card at a level-up |
| **V (hold)** | **Talk** to crewmates near your ship |
| **B** | **Change your pirate voice** (Captain, Old Salt, Parrot, Plain) |
| H | Help |

Voice chat uses your default microphone. Headphones help, otherwise your speakers can echo into
the mic. Crewmates hear you from your ship, fading out by about 280 m.

## 5. If something goes wrong

| Problem | Try |
|---|---|
| "Windows protected your PC" | More info → Run anyway |
| Friend can't join with the code | Check you're both still in the haven (no joining mid-voyage). Host a new room and send the new code. |
| Joining hangs on "Connecting" | Firewall: allow ClaudeFlag.exe. Or use HOST LAN on the same network. |
| No voice | Check the right mic is the Windows default (Settings → System → Sound → Input). Hold V while talking. |
| The game runs badly | It opens at 1024×768 in a window. Alt+Enter toggles fullscreen. Close OBS or other heavy apps. |
| It crashed | Send me `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Claude Flag\Player.log` |

## 6. What to watch for (for the playtest notes)

- Does the voice chat sound like pirates, and is it clear? Any lag or crackle?
- Do the two ships look smooth on each other's screens, or jumpy?
- Is the first target too hard or too easy with two of you?
- Do the cards still feel like luck?
- Anything that made you laugh, or swear.
