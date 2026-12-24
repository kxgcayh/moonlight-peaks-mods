# High Ponytail

A new hairstyle for Moonlight Peaks: hair pulled up into a long, full high ponytail, with a choppy fringe, two face-framing locks, a gold tie and a near-black to deep red gradient.

## For players

### Requirements

- [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) installed for Moonlight Peaks
- [Hairstyle Loader](../HairstyleLoader/README.md) installed

`<GameDir>` below means the Moonlight Peaks game folder, the one that contains the `BepInEx` folder.

### Install

1. Open `<GameDir>/BepInEx/plugins/HairstyleLoader/`.
2. Create a folder named `Packs` if it doesn't exist, then a folder named `HighPonytail` inside it.
3. Copy the three files from this mod's `pack` folder into `HighPonytail`. Copy the files, not the `pack` folder itself.

When you're done, it should look like this:

```
BepInEx/
└── plugins/
    └── HairstyleLoader/
        ├── HairstyleLoader.dll
        └── Packs/
            └── HighPonytail/
                ├── pack.json
                ├── hair.mesh
                └── icon.png
```

### Use it in game

1. Start (or restart) the game.
2. Open **Hairstyle** in character creation or in the wardrobe.
3. Pick the copper High Ponytail thumbnail near the top of the list.
4. Choose a **Hair Color**: **Original** (the near-black to deep red gradient), **Black**, **Dark Brown**, **Chestnut**, **Auburn**, **Blonde**, **Silver**, **Midnight Blue**, **Violet** or **Rose**. The thumbnail always stays copper; that's expected.

### Uninstall

Delete the `HighPonytail` folder.

## For creators: change the hairstyle

Only needed if you want to edit the hair shape. Players can skip this section.

| Folder | Contents |
| --- | --- |
| `pack/` | The finished files players install |
| `blender/` | `build_hair.py`, which makes the hairstyle, and the model it saves, `high-ponytail.blend` |
| `build/` | Temporary files the steps below create. Safe to delete. |

You need [Blender](https://www.blender.org/download/) (tested with 5.3). The icon also needs Python with Pillow and NumPy. The scripts use [`HairPackTools`](../HairPackTools/) and [`HairstyleLoader`](../HairstyleLoader/), so keep the three folders side by side.

The hair behind the ears is one smooth surface up to the tie. The tail is 12 separate locks.

### Rebuild the model

Change `build_hair.py`, then run from the `mods` folder:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background HairstyleLoader/kit/hairstyle_pack/template.blend \
  --python-exit-code 1 --python HighPonytailHair/blender/build_hair.py --
```

It should print `BUILT High Ponytail: 24 meshes, 30768 vertices`, and it writes `high-ponytail.blend`, `hair.mesh` and `pack.json`. This replaces hand edits in `high-ponytail.blend`.

To edit by hand instead, open `high-ponytail.blend`, change the pieces in the **High Ponytail** collection and use the add-on's **Export Pack** (see [The Blender add-on](../HairstyleLoader/README.md#the-blender-add-on)). Don't run the script afterwards.

### Rebuild the icon

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background HairstyleLoader/kit/hairstyle_pack/template.blend \
  --python-exit-code 1 --python HighPonytailHair/blender/build_hair.py -- --icon "$PWD/HighPonytailHair/build/passes"
python3 HairPackTools/paint_icon.py HighPonytailHair/build/passes HighPonytailHair/pack/icon.png
```

The icon shows a shorter tail, so the whole style fits.

Don't change the pack ID. The game uses it to remember which hairstyle a save has equipped.

## Status

- 0.1.0 was released on [Nexus Mods](https://www.nexusmods.com/moonlightpeaks/mods/166) on 2026-12-25.
- Tested in game 1.3.9 on macOS: it loads and equips. Windows is untested.
- In Blender checks no scalp shows and the tail clears a test dress. Capes and high collars have not been checked one by one.
