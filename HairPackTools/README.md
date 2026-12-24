# Hair Pack Tools

Scripts shared by the hairstyle packs in this repository ([Side Braid](../SideBraidHair/), [High Ponytail](../HighPonytailHair/) and [Wolf Cut](../WolfCutHair/)). This is not a mod: players don't need it.

| File | What it does |
| --- | --- |
| `hair_shapes.py` | Locks, smooth shells around the ears, ties and scalp for hairstyles built by a script, plus saving the `.blend` and the pack. Used by Side Braid and High Ponytail |
| `icon_passes.py` | Renders the images the painter needs from a hair collection. Used by all three |
| `paint_icon.py` | Paints `icon.png` from those images, in the style of the game's icons and with the head in the same position. Needs Python with Pillow and NumPy |

Each hairstyle's README has the commands. To make your own hairstyle without scripts, use the add-on in [Hairstyle Loader](../HairstyleLoader/README.md#the-blender-add-on).

`paint_icon.py` prints a warning when hair is cut off by the edge of the icon. It draws strand lines only on smooth shells it knows by name; add a new shell's name to `shells` in the script.
