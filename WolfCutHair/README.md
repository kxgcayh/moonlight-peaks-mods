# Wolf Cut

A new hairstyle for Moonlight Peaks: a long wolf cut with swept bangs, loose face-framing locks, side layers that fall over the ears, a tapered back, and a navy-to-teal gradient.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks
- [Hairstyle Loader](../HairstyleLoader/README.md) installed

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. Open `<GameDir>/BepInEx/plugins/HairstyleLoader/`.
2. Create a folder named `Packs` if it doesn't exist, then a folder named `WolfCut` inside it.
3. Copy the three files from this mod's `pack` folder into `WolfCut`. Copy the files, not the `pack` folder itself.

When you're done, it should look like this:

```
BepInEx/
└── plugins/
    └── HairstyleLoader/
        ├── HairstyleLoader.dll
        └── Packs/
            └── WolfCut/
                ├── pack.json
                ├── hair.mesh
                └── icon.png
```

### Use it in game

1. Start (or restart) the game.
2. Open **Hairstyle** in character creation or in the wardrobe.
3. Pick the copper Wolf Cut thumbnail near the top of the list.
4. Choose a **Hair Color**: **Original** (the navy-to-teal gradient), **Midnight Blue**, **Violet**, **Teal**, **Black**, **Dark Brown**, **Chestnut**, **Auburn**, **Blonde** or **Silver**. The thumbnail always stays copper; that's expected.

### Uninstall

Delete the `WolfCut` folder.

## For creators: change the hairstyle

Only needed if you want to edit the hair shape. Players can skip this section.

### What's in this folder

| Folder | Contents |
| --- | --- |
| `pack/` | The finished files players install |
| `blender/` | The Blender model `wolf-cut.blend` and `rebuild_sides.py`, which makes its side and back layers and front locks. `wolf-cut-authoring.blend` and `fit_tools.py` are the shape before the first fit, kept for reference |
| `build/` | Temporary files the steps below create. Safe to delete. |

### What you need

- [Blender](https://www.blender.org/download/) (tested with 5.3)
- The **MoonlightPeaks Hairstyle Pack** add-on for Blender (see [The Blender add-on](../HairstyleLoader/README.md#the-blender-add-on)), or a terminal for the command-line route.

### Step 1: Edit the hair in Blender

Open `blender/wolf-cut.blend` in Blender. What you see is the hairstyle's in-game shape and position:

- **Loose wolf cut** collection: 46 pieces. The crown and fringe are the original locks. The **Side layer** is a smooth, rounded cap around the head, with **Cap lock** pieces of uneven length over it. **Tail lock** and **Nape wisp** pieces hang from the narrow neck to past the shoulders, and **Cheek**, **Jaw** and **Long face lock** pieces frame the face. Everything in this collection is exported.
- **Reference (not exported)** collection: a low-poly wireframe of the player's head, built from measurements of the game's head. Use it to check fit, the ears and the nape while you edit.

Keep the side layers outside the ears. Longer wolf cuts cover the ears, and so do the game's own long hairstyles. Keep every piece in **Loose wolf cut** with its **Hair Gradient** color attribute; the exporter needs a color attribute on every piece. Colors and lighting still differ in game, because the game recolors the hair (see [Hair Color](#use-it-in-game)).

The sides, back and front locks come from `rebuild_sides.py`. Running it again replaces hand edits to those pieces, and leaves the crown and fringe alone.

### Step 2: Export

**With the add-on:** in the 3D Viewport press **N**, open the **Hairstyle** tab, and click **Export Pack**. `wolf-cut.blend` already holds the pack settings: the name, the ID and the 9 Hair Colors. It writes `WolfCut/` (with `pack.json` and `hair.mesh`) into your Packs folder. To update this repository's copy, set **Packs folder** to `WolfCutHair` and rename the exported `WolfCut` folder to `pack`, or copy the two files over.

**From a terminal** (only `hair.mesh`), in this repository's `mods` folder:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background WolfCutHair/blender/wolf-cut.blend \
  --python-exit-code 1 --python HairstyleLoader/kit/export_hair_mesh.py -- \
  --collection "Loose wolf cut" --output "$PWD/WolfCutHair/pack/hair.mesh"
```

It should print `Wrote 46 meshes, 45583 vertices`.

### Step 3: Test

Install the pack as described in [Install](#install), restart the game, and check it.

### Optional: make the icon

`pack/icon.png` is painted to match the game's icons, so **Make icon** is off in `wolf-cut.blend`; the add-on would replace it with a simpler one. To redo it, run from the `mods` folder (needs Python with Pillow and NumPy):

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background WolfCutHair/blender/wolf-cut.blend --python-exit-code 1 \
  --python WolfCutHair/blender/rebuild_sides.py -- --icon "$PWD/WolfCutHair/build/passes"
python3 HairPackTools/paint_icon.py WolfCutHair/build/passes WolfCutHair/pack/icon.png
```

Don't change the `id` in `pack/pack.json`. The game uses it to remember which hairstyle a save has equipped.

## Status

- Tested on macOS. Windows is untested.
- The hair follows head and body animation.
- Reloading a save with Wolf Cut equipped keeps the hairstyle.
- Rebuilt after 0.1.0: the sides, back, face-framing locks and icon. In Blender checks no scalp shows and the hair clears a test dress. This version is not yet checked in game, including how the longer tail moves and whether it clips capes or high collars.
- Not yet checked: fit with every body preset and outfit, and removing the pack after saving with it equipped.
