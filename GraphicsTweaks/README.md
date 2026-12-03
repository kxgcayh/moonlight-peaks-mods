# Graphics Tweaks

Adjusts Moonlight Peaks' post-processing: brightness, contrast, saturation, white balance, glow, vignette and tonemapping. The tweaks are offsets on top of the game's own look, so the day/night color shift keeps working.

Status: in development.

## Requirements

- BepInEx 5
- Optional: [Mod Menu](https://www.nexusmods.com/moonlightpeaks/mods/102) (`elsia.modmenu`) for in-game controls.

## Use

With Mod Menu installed, pause the game and choose **Mods → Graphics Tweaks**. Changes apply right away.

To configure the mod by file, launch the game once to generate `BepInEx/config/com.moonlightpeaks.graphicstweaks.cfg`, then quit before editing it. A named `Preset` sets the slider values on launch. Set `Preset = Custom` to use the slider values you enter in the file.

- **Enabled**: turn off to compare with the game's own look.
- **Preset**: choosing one sets the Color and Effects sliders to its values. Changing any slider switches Preset to the preset those values match, or to **Custom** if they match none. Choosing Custom keeps the current sliders.

| Preset | Exposure | Contrast | Saturation | Temperature | Tint | Glow | Vignette | Look |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| `Original` | 0 | 0 | 0 | 0 | 0 | ×1.00 | 0 | The game's own look |
| `MoonlitVillage` (default) | +0.08 | +2 | +2 | 0 | −3 | ×1.00 | −0.04 | A small lift and lighter corners keep paths readable while preserving the lavender palette |
| `Lanternlight` | +0.04 | 0 | +3 | +6 | −4 | ×1.12 | 0 | A touch of warmth and more glow bring out the village's lamps and windows |
| `PaintedPastels` | +0.10 | −4 | −5 | 0 | −2 | ×0.88 | −0.06 | Softer contrast, muted color and gentler bloom emphasize the hand-painted palette |
| `Custom` | your values | | | | | | | Shown when the sliders match no preset |

All presets keep Tonemapping at `Game`. Mod Menu shows Preset and the sliders on separate pages, so each page shows the current values when you open it.

| Section | Setting | Default | Range | Effect |
| --- | --- | --- | --- | --- |
| General | `Enabled` | `true` | | Apply the tweaks |
| General | `Preset` | `MoonlitVillage` | Original, MoonlitVillage, Lanternlight, PaintedPastels, Custom | Sets the sliders |
| Color | `Exposure` | `0.08` | -2 to 2 | Brightness offset in EV stops |
| Color | `Contrast` | `2` | -50 to 50 | Contrast offset |
| Color | `Saturation` | `2` | -50 to 50 | Saturation offset |
| Color | `Temperature` | `0` | -50 to 50 | Cooler (−) or warmer (+) |
| Color | `Tint` | `-3` | -50 to 50 | Green (−) or magenta (+) |
| Effects | `GlowMultiplier` | `1` | 0 to 3 | Multiplies the glow; 0 turns it off |
| Effects | `Vignette` | `-0.04` | -1 to 0.6 | Vignette offset |
| Effects | `Tonemapping` | `Game` | Game, None, Neutral, ACES | Keep or replace the game's tonemapping |
| Debug | `LogValues` | `false` | | Log the scene volumes and the main camera’s final values at startup and after settings changes |

Slider defaults equal the default preset, so Mod Menu's **Reset to defaults** returns to MoonlitVillage. Settings are stored in `BepInEx/config/com.moonlightpeaks.graphicstweaks.cfg`. Tweaks don't show during the star-gazing minigame, which turns post-processing off.

## How it works

URP blends the game's volumes into a `VolumeStack` each frame in `VolumeManager.Update`. The game's `LightingController` animates the day and night volume weights, so a competing override volume would freeze the time-of-day look. Instead, Harmony postfixes `VolumeManager.ReplaceData` (marks the stack as freshly reset) and `VolumeManager.Update` (applies the offsets once per fresh evaluation).

## Build

```sh
dotnet build GraphicsTweaks/MoonlightPeaks.GraphicsTweaks.csproj
```

The build copies `MoonlightPeaks.GraphicsTweaks.dll` into `BepInEx/plugins/`.
