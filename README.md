# Moonlight Peaks Mods

BepInEx + Harmony mods for *Moonlight Peaks*. Each folder is one mod; projects target `netstandard2.1`. GameBridge, SaveInfo and SkipIntro copy the built DLL into `BepInEx/plugins/` after build.

## AI disclosure

These mods are AI-generated. AI coding agents (Claude Code, Codex) write the code; I direct the work, review the changes and test each mod in-game before release.

- **No game files are modified on disk.** Mods patch the game at runtime through BepInEx + Harmony.
- **No network access.** No mod makes web requests or sends data anywhere. `GameBridge` is a dev tool that is never published: it only listens on a local Unix socket that only your user account can access. See [`SECURITY.md`](./SECURITY.md) for what each mod reads and writes.
- **No game assets are redistributed.** Game assemblies were inspected locally to find the types and methods to patch. This repository contains only original source code and docs.

Found a bug or conflict with another mod? Open an issue on GitHub.

## Set the game path

`Directory.Build.props` defines `GameDir` for every project from the gitignored `GameDir.local.props`.

To set it:

```sh
cp GameDir.local.props.example GameDir.local.props   # then edit the path
```

`GameDir.local.props` is gitignored. Alternatives: `dotnet build -p:GameDir="/path/to/Moonlight Peaks"`, or rely on the default Steam location.

## Build

```sh
dotnet build SkipIntro/MoonlightPeaks.SkipIntro.csproj
```

## Mods

| Mod | Description |
| --- | --- |
| [`BahasaIndonesia`](./BahasaIndonesia/) | Adds Bahasa Indonesia to the language menu and loads Indonesian translation packs (in development) |
| [`FastLaunch`](./FastLaunch/) | Skips the startup logo splash and the "press any key" title screen ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/158)) |
| [`GraphicsTweaks`](./GraphicsTweaks/) | Color, white balance, glow, vignette and tonemapping presets on top of the game's day/night post-processing; configured through Mod Menu (in development) |
| [`GameBridge`](./GameBridge/) | **Dev tool, never released.** Local Unix-socket bridge read by the game-observer MCP for debugging |
| [`NightfallKit`](./NightfallKit/) | Sleep in your coffin from anywhere (go home, sleep, optionally teleport back, with a bat-form transition) and automatic save backups with restore at launch. Never saves outside the game's night-end sequence ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/159)) |
| [`HairstyleLoader`](./HairstyleLoader/) | Adds new hairstyles from pack folders to character creation and the wardrobe, with Hair Colors and idle sway; includes a Blender add-on for making packs ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/160)) |
| [`HairPackTools`](./HairPackTools/) | **Not a mod.** Scripts shared by the hairstyle packs: building hair in Blender and painting icons in the game's style |
| [`HighPonytailHair`](./HighPonytailHair/) | High Ponytail, a long, full ponytail with a near-black to deep red gradient. A Hairstyle Loader pack ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/166)) |
| [`LeanBody`](./LeanBody/) | Slimmer player body (narrower waist, broader shoulders, slimmer legs) with refitted outfits. A Player Body Loader pack, built locally from your own game files (in development) |
| [`LaunchTimer`](./LaunchTimer/) | Records a timestamped startup timeline to find what slows game launch |
| [`PlayerBodyLoader`](./PlayerBodyLoader/) | Loads body packs that change the player's body shape and refit clothing to match, in gameplay, character creation and the wardrobe (in development) |
| [`PortraitPackLoader`](./PortraitPackLoader/) | Loads Serena-format portrait packs (Serena's Portrait Replacer replacement) ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/157)) |
| [`OptInGenderCreation`](./OptInGenderCreation/) | Character creation style filter |
| [`SaveInfo`](./SaveInfo/) | Save file info plugin |
| [`SideBraidHair`](./SideBraidHair/) | Side Braid, a thick braid over the left shoulder with a plum-to-pink gradient. A Hairstyle Loader pack ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/165)) |
| [`SkipIntro`](./SkipIntro/) | Skips the intro sequence |
| [`WolfCutHair`](./WolfCutHair/) | Wolf Cut, a long layered hairstyle with a navy-to-teal gradient. A Hairstyle Loader pack ([Nexus](https://www.nexusmods.com/moonlightpeaks/mods/161)) |

Only original mods are tracked. Third-party mods kept here for reference are gitignored.
