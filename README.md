# WhiteKnukles-Multiplayer

**English** · [Русский](README.ru.md) · [Report a bug](https://github.com/tsukifumineko/WhiteKnukles-Multiplayer/issues)

**6.0.1 · Standalone Steam co-op for White Knuckle**

Open **Multiplayer** directly below **Play**. Invite friends, choose a climber and start a campaign together. The menu uses the game's own typefaces. Steam handles the lobby and peer connections. BepInEx is the only mod dependency.

> **Experimental release.** Everyone must run the same version. Test a checkpoint together before a long climb and keep backups. Each player needs a local copy. Version 6 cannot connect to versions 4 or 5.

## Play together

| In the game | What to do |
| --- | --- |
| Main menu | Select **Multiplayer** or press **F8**. |
| Host | Choose **Create Lobby**, then **Invite via Steam**. You can also share the lobby ID. |
| Guest | Accept the invite or enter the ID and choose **Join Lobby**. |
| Campaign | Wait until everyone appears in the lobby. The host selects **Start Game**. Late arrivals spectate. |
| Appearance | Pick a preset or import a static OBJ up to 4 MB. Everyone needs the same file to see a custom model. |

## What syncs

Players exchange body and hand positions, appearance and knockout state. The host tracks supported ammo stations and loot boxes. Recognized world items send pickup and drop events. Inventory contents remain personal. Simultaneous pickups, generated items and moving platforms can still diverge. Enemy targeting and rescue events are experimental. Enemy movement, damage and physics are not fully synchronized.

## Install on every PC

Target game build **27525408** · Steam · Windows x64 or Proton

1. Close the game. Use a fresh profile in r2modman or Thunderstore Mod Manager. Keep your old profile for rollback. Remove manual copies from the game directory before using a manager.
2. Select [**Install with Mod Manager**](https://thunderstore.io/c/white-knuckle/p/tsukifumineko/WhiteKnukles_Multiplayer/) and accept BepInExPack. Choose **Start modded**.
3. For manual installation instead, install **BepInEx 5 x64** and copy only `plugins/KnucklePanel.dll` into `BepInEx/plugins/`. On Proton, use `WINEDLLOVERRIDES="winhttp=n,b" %command%` if needed.

Do not enable Simple Multi Player, Multi-Knuckles or the old KnucklePreloader alongside version 6. If the menu is missing, check `BepInEx/LogOutput.log` for **WhiteKnukles Multiplayer 6.0.1**. Press **F8** from the main menu as a fallback.

## Save and resume

The host uses a disk at an in-game terminal. Wait for **Disk / players saved** to confirm each active player before quitting. Spectators do not save. With the same Steam accounts and host, regroup in the lobby and select **Continue**. **Start Game** begins a new run.

Each player should back up `WhiteKnuckleCoop/<Steam ID>/` beside the game's `Player.log`. Joining from a solo run with **F9** leaves it without saving.

## Rollback and removal

Switch to your previous profile or choose the desired release from [Versions](https://thunderstore.io/c/white-knuckle/p/tsukifumineko/WhiteKnukles_Multiplayer/versions). Follow that version's instructions. Back up saves before switching. For manual removal, close the game and move KnucklePanel.dll outside BepInEx/plugins.

For bug reports, include game and mod versions, host or guest role, steps to reproduce and relevant log lines. Redact Steam IDs and local paths.

Unofficial community project by [tsukifumineko](https://github.com/tsukifumineko). White Knuckle belongs to Dark Machine Games.
