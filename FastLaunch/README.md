# Fast Launch

> AI-generated mod. See the [AI disclosure](../README.md#ai-disclosure).

Download: [Nexus Mods, mod 158](https://www.nexusmods.com/moonlightpeaks/mods/158).

Shortens the way from launch to your save.

- **Skip "press any key"**: the title screen leaves as soon as the startup fade from black has finished (about 1 s, at most 2 s), exactly as if you had pressed a key (same code path as vanilla input). Leaving earlier overlaps two fades and leaves the menu background dimmed. Also applies when you quit to the title.

- **Skip the splash screen**: stops Unity's startup splash (studio and publisher logos). Plugins load before the splash starts drawing and the main thread is then blocked until it ends, so a background thread calls `SplashScreen.Stop(StopImmediate)` every 50 ms for the first 12 s. Saves about 7 s.

Config `BepInEx/config/com.moonlightpeaks.fastlaunch.cfg`: `General.SkipPressAnyKey = true`, `General.SkipSplash = true`.

Build and deploy with `dotnet build FastLaunch`. Restart the game after building.

## Changelog

- **0.3.0** (first release): skip the splash screen and the "press any key" title screen.
