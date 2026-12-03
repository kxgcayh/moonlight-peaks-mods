# Player Body Loader

A BepInEx plugin that changes the player character's body shape in Moonlight Peaks. A body shape comes as a "pack". The loader swaps the player's meshes for the pack's in gameplay, character creation and the wardrobe. Skin color, outfits and the rest of the customization still work as usual.

Player Body Loader doesn't change anything by itself. [LeanBody](../LeanBody/README.md) is the first pack made for it.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. In `<GameDir>/BepInEx/plugins/`, create a folder named `PlayerBodyLoader`.
2. Put `PlayerBodyLoader.dll` in it.
3. Create a `Packs` folder next to the DLL.
4. Put each body pack in its own folder inside `Packs`. Follow the pack's own install steps.

When you're done, it should look like this:

```
BepInEx/
└── plugins/
    └── PlayerBodyLoader/
        ├── PlayerBodyLoader.dll
        └── Packs/
            └── LeanBody/
                └── body.bundle
```

### Choose a body

Only one pack is active at a time.

1. Start the game once and quit. This creates `<GameDir>/BepInEx/config/com.kxgcayh.moonlightpeaks.playerbodyloader.cfg`.
2. Open that file and set `Pack` to the pack's folder name:

   ```ini
   [Body]
   Pack = LeanBody
   ```

3. Start the game again. The config is only read at startup.

### Uninstall

- To go back to the game's own body, leave `Pack` empty and restart.
- To remove everything, delete the `PlayerBodyLoader` folder.

### If the body doesn't change

Open `<GameDir>/BepInEx/LogOutput.log` and search for `Player Body Loader`:

- `Loaded 'LeanBody' with ... body meshes and ... outfit refits.` means the pack was read.
- `Applied ... body meshes and ... outfit refits to ...` appears each time the player or a preview is updated.
- `Player body pack skipped.` means the pack couldn't load. The rest of the line says why, for example a misspelled folder name or a missing `body.bundle`.
- `Skipped ... mesh ...` means one body part or outfit in the pack doesn't fit the game's character. The game's own mesh stays for that part.

## For pack creators

A pack is a folder with one file, `body.bundle`: a Unity AssetBundle holding replacement meshes. Packs made for an older version as a single `.bundle` file directly in `Packs/` still load.

### Body parts

Name each Mesh asset after the part it replaces. The loader matches the name of the Mesh asset, not the object:

| Part | Mesh names |
| --- | --- |
| Head and eyes | `V3Head`, `V3Eye_L`, `V3Eye_R` |
| Torso | `V3Body`, `V3Hips` |
| Arms and hands | `V3Arm_L`, `V3Arm_R`, `V3Hand_L`, `V3Hand_R` |
| Legs and feet | `V3Leg_L`, `V3Leg_R`, `V3Foot_L`, `V3Foot_R` |

A pack can replace one part or all of them. Each replacement must keep the original's:

- bind poses, bone count and bone order, skinned in the part's local space
- submesh count
- UV layout, if the part uses the game's textures

The loader skips any part that doesn't match. A changed shape can make the game's clothes clip; fix that with outfit refits.

### Outfit refits

To make a piece of clothing fit the new body, add a reshaped copy of its mesh to the bundle named `Outfit__<original mesh name>`. The same rules apply: same bind poses, bone order and submesh count as the original. The clothing keeps its materials and colors. Refits also apply when outfits change in the wardrobe preview.

To find the original mesh names, set `LogOutfitMeshes = true` (below), restart, and put the outfit on. The names appear in the log.

### Building the bundle

1. Import your meshes into Unity 6000.3.24f1, the game's version. Turn on **Read/Write Enabled** in the import settings.
2. Build an AssetBundle for the platform you play on (macOS or Windows) and name it `body.bundle`.
3. Install it as a pack, restart, and check the log as described in [If the body doesn't change](#if-the-body-doesnt-change).
4. Test in gameplay, character creation and the wardrobe, and after returning from a transformation.

[LeanBody](../LeanBody/README.md#for-creators-rebuild-the-pack) is a finished example with its build scripts.

### Debug settings

These go in the `[Authoring]` section of the config file. Restart after changing them.

| Setting | Default | What it does |
| --- | --- | --- |
| `LogOutfitMeshes` | `false` | Logs the mesh name of every outfit piece the player wears |
| `TraceHead` | `false` | Logs head and eye changes on the player and previews, and which refits were applied, so you can tell the game's changes from the loader's |

## For developers

Run from the `mods` folder:

```sh
dotnet build PlayerBodyLoader/MoonlightPeaks.PlayerBodyLoader.csproj -c Release
```

`<GameDir>` comes from `GameDir.local.props`; see the [mods README](../README.md). The build doesn't install itself: copy `PlayerBodyLoader/bin/Release/netstandard2.1/PlayerBodyLoader.dll` to `<GameDir>/BepInEx/plugins/PlayerBodyLoader/` and restart the game.

## Status

- Tested on macOS with LeanBody in gameplay, character creation and the wardrobe.
- Not yet tested: Windows.
