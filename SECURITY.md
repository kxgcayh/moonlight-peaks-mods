# Security and privacy

## What the released mods do not do

Every mod published on Nexus Mods from this repository:

- makes **no network connections**: no web requests, no sockets, no telemetry or analytics;
- starts **no other programs**;
- loads **no code from downloaded or embedded bytes**;
- reads **no registry keys or environment variables**;
- modifies **no game files on disk**: patches are applied in memory at runtime through BepInEx + Harmony.

Each release ships only the mod's own DLL and its own content files. You can build the same DLL from the source in this repository.

## Files the mods write

Besides its BepInEx config file in `BepInEx/config/`, each mod writes only these files:

| Mod | Writes | When |
| --- | --- | --- |
| BahasaIndonesia | `BepInEx/plugins/BahasaIndonesia/work/` | Only when `Debug.DumpSource` is on |
| LaunchTimer | `BepInEx/LaunchTimer/latest.log` | Every launch |
| NightfallKit | `BepInEx/NightfallKit/SaveBackups/` | Save backups |
| OptInGenderCreation | `BepInEx/config/OptInGenderCreation.*.tsv` | Style list and catalog |
| PortraitPackLoader | `DetectedPortraitKeys.txt` next to the portrait packs folder | Key dump |
| SaveInfo | `save_info.txt` in each game save folder | When a save is loaded; it never overwrites a file it did not create |
| FastLaunch, GraphicsTweaks, HairstyleLoader, SkipIntro, WolfCutHair | nothing | |

## Not released: GameBridge

[`GameBridge`](./GameBridge/) is a development tool and is never published on Nexus. It opens a Unix socket at `/tmp/moonlight-gamebridge-<uid>/bridge.sock` (folder mode `0700`, socket mode `0600`, so only your user account can connect) and answers two requests, `state` and `screenshot`, for the local game-observer MCP. It is not reachable over the network. Don't install it unless you use that tooling.

## HairstyleLoader creator kit

The Blender add-on in `HairstyleLoader/kit/` runs only inside Blender. When exporting, it starts a headless copy of your own Blender (`bpy.app.binary_path`) on a temporary copy of the `.blend` file, then deletes the copy. `build_addon.sh` downloads Pillow 13.0.0 from PyPI at build time; the add-on itself makes no network requests.

## Reporting a problem

If you find code that contradicts this page, or think a release does something it shouldn't, open an issue on GitHub with the mod name, version and what you observed.
