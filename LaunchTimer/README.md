# Launch Timer

> AI-generated mod. See the [AI disclosure](../README.md#ai-disclosure).

Measures where game startup time goes. Observation only: it changes nothing in the game.

From plugin load until 20 seconds after a save starts loading (or 600 seconds, or quitting), it records:

- every Unity log line (first line only), with a timestamp;
- every `Chicken.Utilities.State` enter and exit, with how long the state was active;
- scene loads;
- frames longer than 0.25 seconds (main thread blocked).

The report goes to `<GameDir>/BepInEx/LaunchTimer/latest.log` (the previous run is kept as `previous.log`). It lists milestones (boot, app initialize, main menu, save load), the 12 largest gaps between recorded events, and the full timeline. Times are seconds since Unity engine start; the header also gives the time from process start to engine start when Mono reports it.

It also times specific methods (`CALL` lines, synchronous part only), set in `TimedMethods` as `Type.Method` entries. The default list covers the save system startup and `AppInitializeState.InitializeDirectors`. States whose class name starts with an entry in `IgnoreStatePrefixes` (default `Critter,Creature,Fish`) are left out.

Config `BepInEx/config/com.moonlightpeaks.launchtimer.cfg`: `Enabled`, `StopSecondsAfterSaveLoad`, `MaxRecordSeconds`, `HitchThresholdSeconds`, `IgnoreStatePrefixes`, `TimedMethods`.

Build and deploy with `dotnet build LaunchTimer`. Restart the game after building.
