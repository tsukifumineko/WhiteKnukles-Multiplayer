# WhiteKnukles-Multiplayer

**English** · [Русский](README.ru.md) · [Report a bug](https://github.com/tsukifumineko/WhiteKnukles-Multiplayer/issues)

An experimental Steam co-op add-on for **White Knuckle**. Get your group into a campaign, customize your climber and pick up the run again from a disk checkpoint.

> **Before a long run**, test saving and loading together. Each player needs their own local checkpoint. Keep backups. Network recovery and moving objects still need multiplayer testing.

## Play together

| In the game | What to do |
| --- | --- |
| Main menu | Select **Multiplayer** or press **F8**. |
| Host | Choose **Create Lobby**, then **Invite via Steam**. You can also share the lobby ID. |
| Guest | Accept the invite or enter the ID and choose **Join Lobby**. |
| Campaign | Wait until everyone appears in the lobby. The host selects **Start Game**. Late arrivals spectate. |
| Appearance | Pick a preset or import a static OBJ up to 4 MB. Everyone needs the same file to see a custom model. |

The host tracks limited ammo and supported loot boxes. Inventories stay separate. The add-on also adjusts enemy targeting, grab releases, gate timing and rotating platforms. Some objects can still drift or remain local.

## Install on every PC

**Version 5.0.0** · Steam · Windows x64 or Proton · White Knuckle build 27525408

1. Close the game and open **White Knuckle** in r2modman or Thunderstore Mod Manager. Use a fresh profile, especially if you previously installed version 4. Remove any manual installation from the game directory first. Back up your saves and models.
2. Select [**Install with Mod Manager**](https://thunderstore.io/c/white-knuckle/p/tsukifumineko/WhiteKnukles_Multiplayer/) and accept dependencies. The manager installs **BepInExPack** and [Simple Multi Player](https://thunderstore.io/c/white-knuckle/p/WK_Simple_Multi/Simple_Multi_Player/) automatically. No separate downloads, file renaming or preloader patching.
3. Choose **Start modded**. Use the same profile versions on every PC. If Multiplayer is missing, check the profile's BepInEx log and confirm that all three packages are enabled.

## Save and resume

The host uses a disk at an in-game terminal. Wait for **Disk / players saved** to confirm each active player before quitting. Spectators do not save. With the same Steam accounts and host, regroup in the lobby and select **Continue**. **Start Game** begins a new run.

Each player should back up `WhiteKnuckleCoop/<Steam ID>/` beside the game's `Player.log`. Joining from a solo run with **F9** leaves it without saving.

## Update or uninstall

Manage updates and removal in your mod manager. Disable Simple Multi Player too if you no longer want multiplayer.

For bug reports, include game and mod versions, host or guest role, steps to reproduce and relevant log lines. Redact Steam IDs and local paths.

Unofficial community project by [tsukifumineko](https://github.com/tsukifumineko). White Knuckle belongs to Dark Machine Games.
