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

The host tracks limited ammo and supported loot boxes. Inventories stay separate. The add-on also adjusts enemy targeting, grab releases, gate timing and attachments on moving platforms. Some objects can still drift or remain local.

## Install on every PC

Target build **27525408** · Steam · Windows x64 or Proton · BepInEx 5

1. Close the game. Use a clean mod profile and back up your saves. Keep other co-op mods and older patched DLLs out of this profile.
2. Install [BepInExPack](https://thunderstore.io/c/white-knuckle/p/BepInEx/BepInExPack/). For a manual Proton install, use `WINEDLLOVERRIDES="winhttp=n,b" %command%` in Steam launch options.
3. Download [Multi-Knuckles v1.0d](https://github.com/briliuriabreal-afk/Multi-Knuckles/releases/tag/v1.0d) separately. Copy its **plugins** contents into the active profile’s **BepInEx/plugins**. Rename **WKMultiPlayerMod.dll** to **WKMultiPlayerMod.dll.original** before launching. Keep the companion files alongside it.
4. Install this package in the same profile. For manual installation, merge its **plugins** and **patchers** directories into **BepInEx**. To build from source, see [BUILD.md](BUILD.md).
5. Start from Steam. On first launch the preloader checks the original file and creates a patched copy locally. If the menu is missing, check the exact filename, version and BepInEx logs.

## Save and resume

The host uses a disk at an in-game terminal. Wait for **Disk / players saved** to confirm each active player before quitting. Spectators do not save. With the same Steam accounts and host, regroup in the lobby and select **Continue**. **Start Game** begins a new run.

Each player should back up `WhiteKnuckleCoop/<Steam ID>/` beside the game's `Player.log`. Joining from a solo run with **F9** leaves it without saving.

## Update or uninstall

Close the game. Remove only the generated `WKMultiPlayerMod.dll` and its `.knucklepanel` stamp. For updates, replace both add-on DLLs and launch again. To uninstall, remove `KnucklePreloader.dll` and `KnucklePanel.dll`, then rename the original file back to `WKMultiPlayerMod.dll`.

For bug reports, include game and mod versions, host or guest role, steps to reproduce and relevant log lines. Redact Steam IDs and local paths.

Unofficial community project by [tsukifumineko](https://github.com/tsukifumineko). White Knuckle belongs to Dark Machine Games. This package contains only the add-on and requires the separate dependency listed above.
