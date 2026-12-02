# Security and privacy

This page covers the mods published on Nexus Mods:

- [FastLaunch](https://www.nexusmods.com/moonlightpeaks/mods/158)
- [NightfallKit](https://www.nexusmods.com/moonlightpeaks/mods/159)
- [PortraitPackLoader](https://www.nexusmods.com/moonlightpeaks/mods/157)

Other folders in this repository are in development or are local tools, and this page makes no promises about them.

## What they do not do

- They make **no network connections**: no web requests, no sockets, no telemetry or analytics.
- They start **no other programs**.
- They load **no code from downloaded or embedded bytes**.
- They read **no registry keys or environment variables**.
- They modify **no game files on disk**. Patches are applied in memory at runtime through BepInEx + Harmony.

Each release ships only the mod's own DLL and its own content files. You can build the same DLL from the source in this repository.

## Files they write

Besides its BepInEx config file in `BepInEx/config/`, each mod writes only these files:

- **FastLaunch:** nothing.
- **NightfallKit:** save backups in `BepInEx/NightfallKit/SaveBackups/`.
- **PortraitPackLoader:** a key dump, `DetectedPortraitKeys.txt`, next to the portrait packs folder.

## Not released: GameBridge

[`GameBridge`](./GameBridge/) is a development tool and is never published. It opens a Unix socket that only your user account can connect to, for local debugging tools. It is not reachable over the network.

## Reporting a problem

If you find code that contradicts this page, or think a release does something it shouldn't, open an issue on GitHub with the mod name, version and what you observed.
