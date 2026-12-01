# Nightfall Kit

> AI-generated mod. See the [AI disclosure](../README.md#ai-disclosure).

Download: [Nexus Mods, mod 159](https://www.nexusmods.com/moonlightpeaks/mods/159).

Night-end helpers that only use the game's own save point. Neither feature writes a game save by itself.

## Sleep Anywhere

Press **F5** (or turn on `SleepNow` in Mod Menu and close the pause menu): you go home and get into your coffin, as if you had walked there. The game asks Sleep or Stay up, then saves and starts the next day as usual.

- Every step is the game's own mechanism: `GameSwitchRoomState` moves you home, the coffin's `ResolveInteraction` starts `Sleep_Director` (prompt, daily update, the game's own save, wake-up).
- **Bat transition** (default on): you turn into a bat before the teleport and back after arriving, even before bat form is unlocked. Only the look; your forms inventory is unchanged. Skipped in rooms that don't allow bat form.
- **Return trip** (default on): after waking, a speech prompt asks "Teleport back to {place}?" and returns you to the exact spot, indoors or outdoors. While it is open you cannot walk or interact.
- Needs a coffin placed indoors that you have visited once this session. Refused during events and cutscenes, while loading, or while the game blocks saving; the reason shows in the notification feed.

## Save Backups

- Copies each save folder at launch and every time the game writes a save (skipped when `GameData.json` is unchanged). Backups go to `BepInEx/NightfallKit/SaveBackups/<save guid>/<timestamp>_<reason>[_<character>]/`.
- Keeps `KeepPerSave` backups per save (default 15).
- **Restore**: pick a backup in `RestoreOnNextLaunch`, quit and start the game again. It is restored before any save loads, and the current files are backed up first (`pre-restore`).
- Moves backups from the older standalone Save Crypt (`BepInEx/SaveCrypt`) once, and warns if Pocket Coffin or Save Crypt is still installed.

## Config

`BepInEx/config/com.moonlightpeaks.nightfallkit.cfg`, also shown in [Mod Menu](https://www.nexusmods.com/moonlightpeaks/mods/102) (optional):

| Section | Key | Default |
| --- | --- | --- |
| Sleep Anywhere | `SleepNow` | `false` (switches itself off) |
| Sleep Anywhere | `Shortcut` | `F5` (`None` disables) |
| Sleep Anywhere | `BatTransition` | `true` |
| Sleep Anywhere | `OfferReturn` | `true` |
| Save Backups | `KeepPerSave` | `15` (3-100) |
| Save Backups | `BackupNow` | `false` (switches itself off) |
| Save Restore | `RestoreOnNextLaunch` | `None` (newest 25 backups listed) |

QuickSave also defaults to F5; change one of the two shortcuts if you use both.

Build and deploy with `dotnet build NightfallKit`. Restart the game after building.

## Changelog

- **Unreleased**: the return prompt now locks the player (no walking or interacting) the way game dialogue does; return trips from indoor places go back to that exact indoor spot instead of the last outdoor one.
- **0.1.0** (first release): Sleep Anywhere (F5, bat transition, return trip) and Save Backups (automatic backups, restore at launch). Replaces Pocket Coffin and Save Crypt.
