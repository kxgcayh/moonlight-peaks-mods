# Hairstyle Loader

A BepInEx plugin that adds new hairstyles to Moonlight Peaks. Each hairstyle is a small "pack" folder. Installed packs appear in the **Hairstyle** list in character creation and the in-game wardrobe, next to the game's own styles.

Hairstyle Loader doesn't add any hairstyles by itself. [Wolf Cut](../WolfCutHair/README.md) is the first pack made for it.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. In `<GameDir>/BepInEx/plugins/`, create a folder named `HairstyleLoader`.
2. Put `HairstyleLoader.dll` in it.
3. Create a `Packs` folder next to the DLL.
4. Put each hairstyle pack in its own folder inside `Packs`. Follow the pack's own install steps.

When you're done, it should look like this:

```
BepInEx/
└── plugins/
    └── HairstyleLoader/
        ├── HairstyleLoader.dll
        └── Packs/
            ├── WolfCut/
            │   ├── pack.json
            │   ├── hair.mesh
            │   └── icon.png
            └── AnotherStyle/
                └── ...
```

The DLL must stay in the `HairstyleLoader` folder: it looks for `Packs` next to itself.

### Use it in game

1. Start (or restart) the game. Packs are only read at startup.
2. Open **Hairstyle** in character creation or the wardrobe. New styles appear before the game's own styles.
3. After picking a new style, choose a **Hair Color**: **Original** (the pack's own colors) or one of the colors the pack offers.

### Uninstall

- To remove one hairstyle, delete its folder in `Packs`.
- To remove everything, delete the `HairstyleLoader` folder.

Removing a hairstyle your character is wearing hasn't been tested yet. Switch to a game hairstyle and save before you remove it.

### If a hairstyle doesn't show up

Open `<GameDir>/BepInEx/LogOutput.log` and search for `Hairstyle Loader`. A broken pack is skipped with a line like `Skipped hairstyle pack 'WolfCut': ...` that says what's wrong. The other packs still load.

## For pack creators

A pack is a folder with these files:

| File | Required | What it is |
| --- | --- | --- |
| `pack.json` | Yes | The pack's name, ID and Hair Colors |
| `hair.mesh` | Yes | The hairstyle model |
| `icon.png` | No | Square thumbnail with a transparent background, up to 2 MB |

The Blender add-on below writes all three for you. Making them by hand or from a terminal is covered after it, in [Command line and file reference](#command-line-and-file-reference).

### The Blender add-on

The easiest way to make a pack is the **MoonlightPeaks Hairstyle Pack** add-on for [Blender](https://www.blender.org/download/) 4.2 or newer (tested with 5.3). It writes `pack.json`, `hair.mesh` and `icon.png` for you, with no terminal.

**Install it (once):**

1. Download the add-on zip for your computer from the Hairstyle Loader release: `hairstyle_pack-<version>-macos_arm64.zip` (Apple Silicon Mac), `-macos_x64` (Intel Mac), `-windows_x64` or `-linux_x64`. Don't unzip it.
2. In Blender, open **Edit > Preferences > Get Extensions**, click the **⌄** menu at the top right, choose **Install from Disk…**, and pick the zip.
3. Optional: in the add-on's preferences, set **Packs folder** to the game's `BepInEx/plugins/HairstyleLoader/Packs` folder. Exports then install straight into the game.

**Make a hairstyle:**

1. Open a new Blender file and press **N** in the 3D Viewport. Open the **Hairstyle** tab.
2. Click **Add Head and Starter Hair**. You get a wireframe **reference head** and a **Hair** collection with a starter cap.
3. Model your hair in the **Hair** collection, around the head (see [Modelling tips](#modelling-tips)). Delete or reshape the starter cap.
4. Optional, under **Fit**: **Cover Ears** pushes hair out from under the ears, and **Add Nape Shell** adds a smooth layer at the back so no scalp shows between locks. Use each once; **Ctrl+Z** undoes them.
5. Under **Pack**, enter the **Name** players see. An **ID** is created on the first export. Keep it: the game uses it to remember the hairstyle in saves.
6. Optional: add **Hair Colors** with **+**. Each has a name and a color. Leave the list empty to give players the default colors.
7. Optional, under **Movement**: turn **Sway** off for short hair or buns, or tune how much the hair moves (see [How hair movement works](#how-hair-movement-works)).
8. Click **Export Pack**. It writes a folder named after the hairstyle into the Packs folder, with the icon. Restart the game and [test it](#testing-your-pack).

The settings are saved in your `.blend` file, so later exports update the same pack. Export refuses if another pack in the Packs folder already has the same ID, for example after copying a `.blend`. Click the refresh button next to **ID** to give a new hairstyle its own ID.

### Modelling tips

- **Size and direction:** Z is up and the face looks toward −Y, as with the reference head. One Blender unit is one game unit. The head spans about z 0.72–1.31 and x ±0.35 including the ears.
- **Pieces:** use as many meshes as you like (up to 256, each up to 100,000 vertices). Every mesh in the Hair collection is exported, hidden ones too, with modifiers applied. Keep helpers in other collections.
- **Colors:** every mesh needs a color attribute, painted the way the hair should look with **Original** (strand gradients, darker roots, highlights). The active attribute is exported. Players' Hair Color choices recolor it but keep that shading.
- **Fit:** check the hairline, temples, and back of the neck from several angles, and leave room around the collar and shoulders for long hair. Compare with a game hairstyle in game.
- **Movement:** long hair sways with the idle animation by itself, and the add-on's **Movement** settings tune it. See [How hair movement works](#how-hair-movement-works).

[Wolf Cut](../WolfCutHair/README.md#for-creators-change-the-hairstyle) is a finished example. Its `.blend` already has its pack settings, so **Export Pack** rebuilds it.

### Icon style

The add-on makes `icon.png` when you export (**Make icon**, with the camera **Angle** and **Height**), in the game's icon style and on a painted bare purple head, so you don't need any game files. To paint an icon by hand instead, match that style.

The game's own hairstyle icons are hand-painted, not screenshots or renders, and all 40 share one look:

- **Size:** 256×253 pixels, PNG with a transparent background. Any square-ish size works, but this matches the game.
- **Hair color:** paint the hair in the shared copper-brown, whatever color the style really is. The game's icons don't change color with the Hair Color option. Roughly: shadow `#7c4a3e`, mid `#9c6a5c`, light `#b88273`, highlight `#d4a698`.
- **Shading:** a few flat tone bands with glossy streaks, not smooth gradients.
- **Outline:** dark brown (about `#6c3c30`), 2–3 px around the outside, with thinner lines between locks.
- **Head:** the hair sits on a bare, translucent purple head with faint stars, seen from the front-side and slightly above. The head should stay clearly visible.
- **Framing:** a bust shot. Long hair is cut off around the chin line, so the head and crown fill the tile.

### Testing your pack

1. Install it under `Packs/` and restart the game.
2. Select it in **Hairstyle** and check the thumbnail, the color options, the scalp fit, and clipping while the character stands idle and turns.
3. In `BepInEx/LogOutput.log`, look for `Loaded mesh hairstyle '<name>'` and `Registered wardrobe hairstyle '<name>'`. The `bound ... meshes` line ends with `sway=hair_ponytail chains` when the sway is active. A line saying `using static hair because ...` means the hair won't follow animation, and the line gives the reason.
4. On a test save, check that you can equip the style, switch back to a game hairstyle, and reload the save with your style equipped.

### Publishing

Share the pack folder and list Hairstyle Loader as a requirement. Keep the same `id` in every update.

## Command line and file reference

You don't need this section if you use the add-on.

### `pack.json`

```json
{
  "format": 1,
  "id": "35e517d0-9742-4657-82bd-6d0f6bda1a0a",
  "displayName": "Example Hair",
  "colors": [
    { "name": "Auburn", "color": "#8C3A22" },
    { "name": "Platinum", "color": "#E3DCCB" }
  ]
}
```

| Field | What to put |
| --- | --- |
| `format` | Always `1` |
| `id` | A new random UUID for your hairstyle. Generate one with `uuidgen` in a terminal or any online UUID generator. **Never change it after release**: the game uses it to keep track of the hairstyle. |
| `displayName` | The name players see |
| `colors` | Optional. The **Hair Color** choices for this style, up to 15, listed after **Original**. Without it, players get Black, Dark Brown, Chestnut, Auburn, Blonde and Silver. |
| `rig` | Optional. How the hair moves; see [Movement settings](#movement-settings). Without it, long hair sways the way Wolf Cut does. |

Each color has:

- `name`: the label players see.
- `color`: a hex code such as `#8C3A22`. The hair's overall color becomes this color; the light and dark strands painted in the model keep their contrast. Use a fairly mid-tone color; it's the average, not the highlight.
- `id` (optional): keeps players' choice when you rename a color later. Without it the name is the ID, so **renaming a color resets it** for players who picked it.

Older packs may also have a `prefab` field. It's ignored.

### Command line

For scripting or batch builds, [`kit/`](kit/) has the same steps as scripts:

| File | What it does |
| --- | --- |
| `export_hair_mesh.py` | Writes `hair.mesh` from a collection |
| `hair_tools.py` | `--cover-ears` and `--nape-shell`, like the Fit buttons |
| `render_icon.py`, `compose_icon.py` | Make `icon.png` (see [Making the icon](#making-the-icon)) |
| `hairstyle_pack/` | The add-on's source. `template.blend` inside it is the starting file. |

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend --python-exit-code 1 \
  --python kit/hair_tools.py -- --collection Hair --cover-ears --nape-shell --save
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend --python-exit-code 1 \
  --python kit/export_hair_mesh.py -- --collection Hair --output MyHair/hair.mesh
```

`hair_tools.py` changes your model, so save a copy first and run each option once. With the command line you write `pack.json` yourself (see [`pack.json`](#packjson)).

### Making the icon

The add-on makes the icon when you export. From the command line instead: install Pillow once (`python3 -m pip install pillow`), then render and compose:

```sh
mkdir -p icon-work
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend \
  --python kit/render_icon.py -- --collection Hair --out "$PWD/icon-work"
python3 kit/compose_icon.py icon-work MyHair/icon.png
```

To compare with the game's own icons, export one (for example `Icon_Hair_14`) with an asset viewer such as [AssetStudio](https://github.com/Perfare/AssetStudio), and add its path as a third argument to `compose_icon.py`. It then writes `icon-work/preview.png` with both side by side. Don't put the game's files in your pack.

`render_icon.py` takes `--yaw` (camera angle around the head, default `-60`) and `--pitch` (degrees above eye level, default `12`). `--head-radius`, `--head-y` and `--head-z` place the hidden head the hair sits on; the defaults match the template's head. Colors, outline thickness and the head's look are at the top of `hairstyle_pack/icon_render.py` and `icon_compose.py`.

### How hair movement works

There's no hair physics in Moonlight Peaks. The sway you see on long hair while a character idles (the "breathing" motion) is animation:

- The character skeleton has 16 hair bones: `hair.x`, `hair_2.x`, `hair_bun.l/.r`, `hair_bun_2.l/.r`, and a chain `hair_ponytail`, `hair_ponytail_2` … `hair_ponytail_5` on each side (`.l` and `.r`).
- The player's idle animations move all 16 bones a little. A hairstyle sways if its mesh is attached (skinned) to those bones, and stays rigid if it's only attached to the head.
- The game's long hairstyles use the ponytail chains. Each chain starts behind the crown, rises slightly, then hangs down the back of the head to the shoulders through bones 3, 4 and 5.

What Hairstyle Loader does with this:

- **The crown follows the head.** Below the back of the crown, each vertex follows the ponytail chain on its own side, blended between bones 3, 4 and 5 by height.
- **The amount depends on position.** Locks at the back follow the chain fully. Face-framing locks at the front follow about half as much, so they don't swing across the face. Locks on the center line are shared between both chains.
- **Head, neck and upper back are measured.** Hair above the neck follows the head, then blends to the neck and upper back. Where those hand-overs happen is taken from the character's skeleton, so the hair stays matched to the body.
- **The binding happens in game.** You don't add bones or weights in Blender, so `hair.mesh` stays a plain mesh.
- **There's a fallback.** If a character's skeleton lacks the chains, the hair falls back to a rigid head, neck and upper-back binding, and the log says `no hair_ponytail chains, so no sway` (or `sway off in pack.json`).

#### Movement settings

Set these in the add-on's **Movement** panel, or as a `rig` block in `pack.json`. Every value is optional; out-of-range values are clamped and logged.

```json
"rig": { "sway": true, "swayAmount": 1, "frontLocks": 0.45, "swayStart": 0.10 }
```

| Setting | Default | What it does |
| --- | --- | --- |
| `sway` | `true` | `false` keeps the whole style rigid on the head and neck. Use it for short hair, buns and updos. |
| `swayAmount` | `1` | How strongly hanging hair follows the sway, from `0` to `1`. |
| `frontLocks` | `0.45` | How much face-framing locks at the front follow, compared with hair at the back, from `0` to `1`. |
| `swayStart` | `0.10` | Where sway begins, in game units above the back of the crown (from `-0.5` to `0.5`). Lower values keep more of the upper hair still. The hair sways fully 0.25 below this point. |

Styles shaped very differently from Wolf Cut, such as side ponytails, may still need their own weights. The logic is in [`HairRigModifier.cs`](HairRigModifier.cs).

## For developers

Run from the `mods` folder:

```sh
dotnet build HairstyleLoader
```

This builds `HairstyleLoader.dll` and copies it to `<GameDir>/BepInEx/plugins/HairstyleLoader/`. `<GameDir>` comes from `GameDir.local.props`; see the [mods README](../README.md). Restart the game to load the new build.

To build the Blender add-on zips (one per platform, with Pillow bundled) into `kit/dist/`:

```sh
bash HairstyleLoader/kit/build_addon.sh
```

Attach them to each release. `kit/dist/` and the downloaded wheels are gitignored.

How colors are drawn: URP Lit, the game's shader, ignores vertex colors. So `MeshPack.cs` gives every triangle its own 2×2 block in a half-float texture holding its three vertex colors, and the triangle's UVs sample that block. Bilinear filtering then reproduces the vertex color blend exactly, with no custom shader. A Hair Color choice tints the material by `target ÷ average vertex color` (see `HairColors.cs`).

## Status

- Tested on macOS with Wolf Cut: it appears in the list, equips, all 45 pieces follow the character's animation, and the long locks sway while idle.
- Reloading a save keeps a pack hairstyle equipped (tested with Wolf Cut).
- Exact vertex colors, the default Hair Colors and the colors listed in `pack.json` all work (tested with Wolf Cut, 10 colors).
- Not yet tested: removing a pack that's in use, and Windows.
