# Side Braid

A new hairstyle for Moonlight Peaks: hair swept back into a thick braid that rests over the character's left shoulder, with a side-swept fringe, loose face-framing locks, a gold tie and a plum-to-pink gradient.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks
- [Hairstyle Loader](../HairstyleLoader/README.md) installed

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. Open `<GameDir>/BepInEx/plugins/HairstyleLoader/`.
2. Create a folder named `Packs` if it doesn't exist, then a folder named `SideBraid` inside it.
3. Copy the three files from this mod's `pack` folder into `SideBraid`. Copy the files, not the `pack` folder itself.

When you're done, it should look like this:

```
BepInEx/
└── plugins/
    └── HairstyleLoader/
        ├── HairstyleLoader.dll
        └── Packs/
            └── SideBraid/
                ├── pack.json
                ├── hair.mesh
                └── icon.png
```

### Use it in game

1. Start (or restart) the game.
2. Open **Hairstyle** in character creation or in the wardrobe.
3. Pick the copper Side Braid thumbnail near the top of the list.
4. Choose a **Hair Color**: **Original** (the plum-to-pink gradient), **Black**, **Dark Brown**, **Chestnut**, **Auburn**, **Blonde**, **Silver**, **Midnight Blue**, **Violet** or **Rose**. The thumbnail always stays copper; that's expected.

### Uninstall

Delete the `SideBraid` folder.

## For creators: change the hairstyle

Only needed if you want to edit the hair shape. Players can skip this section.

| Folder | Contents |
| --- | --- |
| `pack/` | The finished files players install |
| `blender/` | `build_hair.py`, which makes the hairstyle, and the model it saves, `side-braid.blend` |
| `build/` | Temporary files the steps below create. Safe to delete. |

You need [Blender](https://www.blender.org/download/) (tested with 5.3). The icon also needs Python with Pillow and NumPy. The scripts use [`HairPackTools`](../HairPackTools/) and [`HairstyleLoader`](../HairstyleLoader/), so keep the three folders side by side.

The script models the braid on the character's right and mirrors the whole style to the left when it saves. Keep the braid close to the body and short: the hair mostly follows the head, so a braid that is long or far out floats away from the chest when the head moves.

### Rebuild the model

Change `build_hair.py`, then run from the `mods` folder:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background HairstyleLoader/kit/hairstyle_pack/template.blend \
  --python-exit-code 1 --python SideBraidHair/blender/build_hair.py --
```

It should print `BUILT Side Braid: 20 meshes, 34389 vertices`, and it writes `side-braid.blend`, `hair.mesh` and `pack.json`. This replaces hand edits in `side-braid.blend`.

To edit by hand instead, open `side-braid.blend`, change the pieces in the **Side Braid** collection and use the add-on's **Export Pack** (see [The Blender add-on](../HairstyleLoader/README.md#the-blender-add-on)). Don't run the script afterwards.

### Rebuild the icon

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background HairstyleLoader/kit/hairstyle_pack/template.blend \
  --python-exit-code 1 --python SideBraidHair/blender/build_hair.py -- --icon "$PWD/SideBraidHair/build/passes"
python3 HairPackTools/paint_icon.py SideBraidHair/build/passes SideBraidHair/pack/icon.png
```

The icon shows a shorter braid, on the character's right. The game draws hair icons from that side, so a braid on the left would be hidden.

Don't change the pack ID. The game uses it to remember which hairstyle a save has equipped.

## Status

- 0.1.0 was released on [Nexus Mods](https://www.nexusmods.com/moonlightpeaks/mods/165) on 2026-12-25.
- Tested in game 1.3.9 on macOS: it loads and equips, and the braid rests over the left shoulder. Windows is untested.
- In Blender checks no scalp shows and the braid clears a test dress. Other outfits, capes and high collars have not been checked one by one.
