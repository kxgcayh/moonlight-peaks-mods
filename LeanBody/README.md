# LeanBody

A slimmer body shape for the player in Moonlight Peaks: a narrower waist, broader shoulders and slimmer legs. The head, hands and feet stay the same as the game's, and so do animations.

LeanBody is a pack for [Player Body Loader](../PlayerBodyLoader/README.md). It also includes refitted versions of the tops, bottoms, full outfits and some gloves and wristbands, so they fit the new shape.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks
- [Player Body Loader](../PlayerBodyLoader/README.md) installed
- `body.bundle` for LeanBody. The pack is made from the game's own meshes, so it isn't included in this repository; it has to be built from your own copy of the game (see [For creators](#for-creators-rebuild-the-pack)).

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. Open `<GameDir>/BepInEx/plugins/PlayerBodyLoader/`.
2. Create a folder named `Packs` if it doesn't exist, then a folder named `LeanBody` inside it.
3. Put `body.bundle` in `LeanBody`.
4. In `<GameDir>/BepInEx/config/com.kxgcayh.moonlightpeaks.playerbodyloader.cfg`, set:

   ```ini
   [Body]
   Pack = LeanBody
   ```

5. Restart the game.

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

### Uninstall

Set `Pack` back to empty, or delete the `LeanBody` folder, and restart.

### Known issues

- **Bracelet Both 01** looks too big around the forearm. Its dark sleeve and gold rings were left loose so they don't cut into the arm or fingerless gloves.
- The **black crop top** and two bracelets use the game's original shape, because the refitted versions showed artifacts in character creation.
- Clothing without a refit uses its original shape and may clip.

## For creators: rebuild the pack

The build reads the body and clothing meshes from your installed game, reshapes them, and packs them with Unity. Nothing in the game folder is changed.

### What's in this folder

| File | What it does |
| --- | --- |
| `tools/build.py` | Runs the whole build and prints where the bundle is |
| `tools/extract_body.py` | Reads the body and clothing meshes from the game into `body.json` |
| `tools/wardrobe.py` | Finds which meshes each top, bottom, outfit, glove and wristband uses |
| `tools/game_assets.py` | Finds and opens the game's asset bundles |
| `tools/BuildLeanBody.cs`, `tools/CrewNeckTee.cs` | The Unity side: reshapes the meshes, builds the bundle and checks it |
| `pack/` | Where a finished `body.bundle` goes. Gitignored, never committed. |
| `build/` | Created by the build. Gitignored, safe to delete. |

### What you need

- A Mac with the game installed. The scripts read the meshes from the macOS version of the game.
- [Unity](https://unity.com/releases/editor/archive) 6000.3.24f1, the game's version. For Windows bundles, also add **Windows Build Support (Mono)** to it in Unity Hub (**Installs** → 6000.3.24f1 → **Add modules**).
- Python 3.10 or newer

Set up Python once, from this repository's `mods` folder:

```sh
python3 -m venv LeanBody/.venv
LeanBody/.venv/bin/pip install -r LeanBody/tools/requirements.txt
```

### Build

From the `mods` folder:

```sh
LeanBody/.venv/bin/python -B LeanBody/tools/build.py --batch \
  --unity "/Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity" \
  --game "/path/to/Moonlight Peaks"
```

`--game` is the game folder, the one with `Moonlight Peaks.app` in it. You can set `MP_GAME_DIR` instead.

The bundle is for macOS unless you add `--target windows`. A bundle only loads on the platform it was built for, so Windows players need one built with `--target windows`. The body is the same on both, so you can build both from the Mac version of the game. If Windows Build Support isn't installed, the build stops and says so instead of making a macOS bundle.

The first run scans all the game's bundles, which takes several minutes. Later runs reuse the scan from `build/cache/`. After a game update, delete `build/cache/` so it scans again.

When it's done it prints:

- `Validated 75 LeanBody meshes for StandaloneOSX: ...` (or `StandaloneWindows64`): Unity reopened the finished bundle and checked every mesh against the game's original (vertex count, triangles, material slots and all 203 bind poses).
- `Bundle:` the path of `lean-body.bundle`. Rename it to `body.bundle` and [install it](#install).
- `Coverage:` a `coverage.json` listing every clothing item, which meshes were refitted, and which were skipped and why.

Each run gets its own folder in `build/`, so a new build never overwrites an older one.

### Test builds

Without `--batch`, the build includes only the body and three test garments: `GenericCropTop01`, `GenericPants11` and `VampireCloakTop01`. Add `--outfit GenericPants11` (or one of the others) to build the body with just that garment.

### Notes

- The scripts look up meshes by bundle file names from the inspected game build. If a game update renames those bundles, the build stops with an error, and the names at the top of `extract_body.py` need updating.
- The black crop top and two bracelets keep their original meshes on purpose (`ORIGINAL_PREVIEW_MESHES` in `wardrobe.py`). `coverage.json` lists them as skipped.
- The fingerless gloves have shorter forearms so they clear the slimmer arms and wrist cuffs. Their fingertips stay in place, and a stray piece the game's mesh has at the waist is removed.
- In `body.json`, each clothing mesh has a `fit` that tells the Unity side how to reshape it: `top`, `bottom`, `drape`, `hand`, `fingerless`, `armBand` or `bracelet`.

## Status

- Tested on macOS: six body meshes and 69 clothing refits load and apply.
- Not yet tested: Windows. The build can make a Windows bundle (`--target windows`), but it hasn't been tried in the Windows game.
