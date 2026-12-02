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
| `blender/` | The Blender model `wolf-cut.blend`, plus `wolf-cut-authoring.blend` and `fit_tools.py` (the shape before fitting, and the one-off fit; only needed to redo the fit) |
| `build/` | Temporary files the steps below create. Safe to delete. |

### What you need

- [Blender](https://www.blender.org/download/) (tested with 5.3)
- The **MoonlightPeaks Hairstyle Pack** add-on for Blender (see [The Blender add-on](../HairstyleLoader/README.md#the-blender-add-on)), or a terminal for the command-line route.

### Step 1: Edit the hair in Blender

Open `blender/wolf-cut.blend` in Blender. What you see is the hairstyle's in-game shape and position:

- **Loose wolf cut** collection: the 44 hair pieces plus the **Nape shell**, the smooth underlayer behind the ears and at the nape. The shell keeps scalp from showing between the locks, like the continuous layer under the game's own long hairstyles. Everything in this collection is exported.
- **Reference (not exported)** collection: a low-poly wireframe of the player's head, built from measurements of the game's head. Use it to check fit, the ears and the nape while you edit.

Keep the side layers outside the ears. Longer wolf cuts cover the ears, and so do the game's own long hairstyles. Keep every piece in **Loose wolf cut** with its **Hair Gradient** color attribute; the exporter needs a color attribute on every piece. Colors and lighting still differ in game, because the game recolors the hair (see [Hair Color](#use-it-in-game)).

The model was fitted to the player once: `fit_tools.py` reshaped it, then the kit's `hair_tools.py --cover-ears --nape-shell` lifted it over the ears and added the shell. The shape before fitting is `wolf-cut-authoring.blend`. You don't need either for normal edits.

### Step 2: Export

**With the add-on:** in the 3D Viewport press **N**, open the **Hairstyle** tab, and click **Export Pack**. `wolf-cut.blend` already holds the pack settings: the name, the ID and the 9 Hair Colors. It writes `WolfCut/` (with `pack.json`, `hair.mesh` and `icon.png`) into your Packs folder. To update this repository's copy, set **Packs folder** to `WolfCutHair` and rename the exported `WolfCut` folder to `pack`, or copy the three files over.

**From a terminal** (only `hair.mesh`), in this repository's `mods` folder:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background WolfCutHair/blender/wolf-cut.blend \
  --python-exit-code 1 --python HairstyleLoader/kit/export_hair_mesh.py -- \
  --collection "Loose wolf cut" --output "$PWD/WolfCutHair/pack/hair.mesh"
```

It should print `Wrote 45 meshes, ... vertices` (44 pieces plus the nape shell).

### Step 3: Test

Install the pack as described in [Install](#install), restart the game, and check it.

### Optional: make the icon

The add-on's **Export Pack** makes the icon too. From a terminal instead (see [Making the icon](../HairstyleLoader/README.md#making-the-icon)), run from this mod's folder (`WolfCutHair`):

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background blender/wolf-cut.blend \
  --python ../HairstyleLoader/kit/render_icon.py -- --collection "Loose wolf cut" --out "$PWD/build/icon"
python3 ../HairstyleLoader/kit/compose_icon.py build/icon pack/icon.png
```

Don't change the `id` in `pack/pack.json`. The game uses it to remember which hairstyle a save has equipped.

## Status

- Tested on macOS. Windows is untested.
- The hair follows head and body animation.
- Reloading a save with Wolf Cut equipped keeps the hairstyle.
- The ears stay covered and no scalp shows at the back or behind the ears (checked in game after the ear lift and nape shell).
- Not yet checked: fit with every body preset and outfit, and removing the pack after saving with it equipped.
