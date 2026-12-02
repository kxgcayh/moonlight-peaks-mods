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
| `pack.json` | Yes | The pack's name and ID (see below) |
| `hair.mesh` | Yes | The hairstyle model, written by the Blender exporter in `kit/` |
| `icon.png` | No | Square thumbnail with a transparent background, up to 2 MB |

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

Each color has:

- `name`: the label players see.
- `color`: a hex code such as `#8C3A22`. The hair's overall color becomes this color; the light and dark strands painted in the model keep their contrast. Use a fairly mid-tone color; it's the average, not the highlight.
- `id` (optional): keeps players' choice when you rename a color later. Without it the name is the ID, so **renaming a color resets it** for players who picked it.

Older packs may also have a `prefab` field. It's ignored.

### The creator kit

Everything you need besides Blender is in [`kit/`](kit/). Copy the folder wherever you work.

| File | What it's for |
| --- | --- |
| `template.blend` | A starting file: a **Hair** collection with a starter cap to reshape or replace, and a **Reference (not exported)** collection with a wireframe of the player's head |
| `export_hair_mesh.py` | Writes `hair.mesh` from a collection |
| `hair_tools.py` | Optional fitting helpers: push hair out from under the ears, and add an underlayer at the nape |
| `render_icon.py`, `compose_icon.py` | Make `icon.png` in the game's style (see [Making the icon](#making-the-icon)) |

### Making the model

You need [Blender](https://www.blender.org/download/) (tested with 5.3). The commands are for macOS; on Windows, run `blender.exe` from Blender's install folder instead.

**1. Start from the template.** Copy `kit/template.blend`, rename it, and open it. Model your hair in the **Hair** collection, around the reference head:

- **Pieces:** use as many meshes as you like (up to 256, each up to 100,000 vertices). Every mesh in **Hair** is exported, hidden ones too, with modifiers applied. Keep helpers in other collections.
- **Orientation and size:** Z is up and the face looks toward −Y, as in the template. One Blender unit is one game unit. The head spans about z 0.72–1.31 and x ±0.35 including the ears.
- **Colors:** every mesh needs a color attribute, painted the way the hair should look with **Original** (strand gradients, darker roots, highlights). The active attribute is exported. Players' Hair Color choices recolor it but keep that shading.

**2. Optional: fit helpers.** If side hair runs through the ears, or scalp shows between locks at the back, `hair_tools.py` can fix it. Save a copy first, because the changes are made in your model:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend --python-exit-code 1 \
  --python kit/hair_tools.py -- --collection Hair --cover-ears --nape-shell --save
```

Use either option on its own if you only need one, and run each only once. `--cover-ears` lifts hair over the ears, as with an ear-covering cut. `--nape-shell` adds a smooth layer behind the ears and at the nape, colored from the nearest hair, like the layer under the game's long hairstyles. Open the file afterwards and check it.

**3. Export.**

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend --python-exit-code 1 \
  --python kit/export_hair_mesh.py -- --collection Hair --output MyHair/hair.mesh
```

It prints how many meshes and vertices it wrote. Put `hair.mesh` next to your `pack.json`, install the folder under `Packs/`, and [test it](#testing-your-pack).

[Wolf Cut](../WolfCutHair/README.md#for-creators-change-the-hairstyle) is a finished example made with this kit. Also keep in mind:

- **Fit:** use the reference head, and compare with a game hairstyle in game. Check the hairline, temples, and back of the neck from several angles, and leave room around the collar and shoulders for long hair.
- **Movement:** the loader makes long hair sway with the idle animation by itself. See [How hair movement works](#how-hair-movement-works).

### Icon style

The game's own hairstyle icons are hand-painted, not screenshots or renders, and all 40 share one look. To make your icon blend in:

- **Size:** 256×253 pixels, PNG with a transparent background. Any square-ish size works, but this matches the game.
- **Hair color:** paint the hair in the shared copper-brown, whatever color the style really is. The game's icons don't change color with the Hair Color option. Roughly: shadow `#7c4a3e`, mid `#9c6a5c`, light `#b88273`, highlight `#d4a698`.
- **Shading:** a few flat tone bands with glossy streaks, not smooth gradients.
- **Outline:** dark brown (about `#6c3c30`), 2–3 px around the outside, with thinner lines between locks.
- **Head:** the hair sits on a bare, translucent purple head with faint stars, seen from the front-side and slightly above. The head should stay clearly visible.
- **Framing:** a bust shot. Long hair is cut off around the chin line, so the head and crown fill the tile.

### Making the icon

The kit renders the hair in the style above and places it on a painted bare purple head like the game's. You don't need any game files. You can also paint the icon by hand.

**1. Install Pillow** (a Python image library), once: `python3 -m pip install pillow`.

**2. Render and compose:**

```sh
mkdir -p icon-work
/Applications/Blender.app/Contents/MacOS/Blender --background my-hair.blend \
  --python kit/render_icon.py -- --collection Hair --out "$PWD/icon-work"
python3 kit/compose_icon.py icon-work MyHair/icon.png
```

To compare with the game's own icons, export one (for example `Icon_Hair_14`) with an asset viewer such as [AssetStudio](https://github.com/Perfare/AssetStudio), and add its path as a third argument to `compose_icon.py`. It then writes `icon-work/preview.png` with both side by side. Don't put the game's files in your pack.

**3. Adjust if needed.** `render_icon.py` takes `--yaw` (camera angle around the head, default `-60`) and `--pitch` (degrees above eye level, default `12`). `--head-radius`, `--head-y` and `--head-z` place the hidden head the hair sits on; the defaults match the template's head. Colors, outline thickness and the head's look are at the top of the two scripts.

### How hair movement works

There's no hair physics in Moonlight Peaks. The sway you see on long hair while a character idles (the "breathing" motion) is animation:

- The character skeleton has 16 hair bones: `hair.x`, `hair_2.x`, `hair_bun.l/.r`, `hair_bun_2.l/.r`, and a chain `hair_ponytail`, `hair_ponytail_2` … `hair_ponytail_5` on each side (`.l` and `.r`).
- The player's idle animations move all 16 bones a little. A hairstyle sways if its mesh is attached (skinned) to those bones, and stays rigid if it's only attached to the head.
- The game's long hairstyles use the ponytail chains. Each chain starts behind the crown, rises slightly, then hangs down the back of the head to the shoulders through bones 3, 4 and 5.

What Hairstyle Loader does with this:

- **The crown follows the head.** Below the back of the crown, each vertex follows the ponytail chain on its own side, blended between bones 3, 4 and 5 by height.
- **The amount depends on position.** Locks at the back follow the chain fully. Face-framing locks at the front follow about half as much, so they don't swing across the face. Locks on the center line are shared between both chains.
- **The binding happens in game.** You don't add bones or weights in Blender, so `hair.mesh` stays a plain mesh.
- **There's a fallback.** If a character's skeleton lacks the chains, the hair falls back to a rigid head, neck and upper-back binding, and the log says `no hair_ponytail chains, so no sway`.

Styles shaped very differently from Wolf Cut, for example side ponytails or buns, may need different weights. The logic is in [`HairRigModifier.cs`](HairRigModifier.cs).

### Testing your pack

1. Install it under `Packs/` and restart the game.
2. Select it in **Hairstyle** and check the thumbnail, the color options, the scalp fit, and clipping while the character stands idle and turns.
3. In `BepInEx/LogOutput.log`, look for `Loaded mesh hairstyle '<name>'` and `Registered wardrobe hairstyle '<name>'`. The `bound ... meshes` line ends with `sway=hair_ponytail chains` when the sway is active. A line saying `using static hair because ...` means the hair won't follow animation, and the line gives the reason.
4. On a test save, check that you can equip the style, switch back to a game hairstyle, and reload the save with your style equipped.

### Publishing

Share the pack folder and list Hairstyle Loader as a requirement. Keep the same `id` in every update.

## For developers

Run from the `mods` folder:

```sh
dotnet build HairstyleLoader
```

This builds `HairstyleLoader.dll` and copies it to `<GameDir>/BepInEx/plugins/HairstyleLoader/`. `<GameDir>` comes from `GameDir.local.props`; see the [mods README](../README.md). Restart the game to load the new build.

How colors are drawn: URP Lit, the game's shader, ignores vertex colors. So `MeshPack.cs` gives every triangle its own 2×2 block in a half-float texture holding its three vertex colors, and the triangle's UVs sample that block. Bilinear filtering then reproduces the vertex color blend exactly, with no custom shader. A Hair Color choice tints the material by `target ÷ average vertex color` (see `HairColors.cs`).

## Status

- Tested on macOS with Wolf Cut: it appears in the list, equips, all 45 pieces follow the character's animation, and the long locks sway while idle.
- Reloading a save keeps a pack hairstyle equipped (tested with Wolf Cut).
- Exact vertex colors, the default Hair Colors and the colors listed in `pack.json` all work (tested with Wolf Cut, 10 colors).
- Not yet tested: removing a pack that's in use, and Windows.
