# Opt-In Gender Creation

> AI-generated mod. See the [AI disclosure](../README.md#ai-disclosure).

**Opt-In Gender Creation** is a character creation style filter for *Moonlight Peaks* v1.3.9. A selector at the top left of the screen offers `Default`, `Male`, and `Female`. These are appearance presets, not a gender field saved to the character.

## Features
- **Default**: Leaves the game's item lists and randomizer unchanged.
- **Male / Female**: Each list shows items of the selected style first, then unisex items. Opposite-style items are hidden, or kept at the end and faded with `OppositeStyles = ShowDimmed`. Facial hair counts as a Male style.
- **Randomizer**: Selecting a mode re-randomizes the preview, and `R` randomizes, from matching and unisex items only.
- **Selector**: Three pointed purple banners at the top left of Character Creation, styled like the bottom-left action controls. One mode is active at a time.
- **Safe fallback**: If a mode would leave a category with no items, that category keeps its items.

## Style table
Every hair, top, bottom, outfit, shoe, accessory, and beard item in v1.3.9 (370 items) is classified by name in `styles.tsv`, installed next to the DLL. Examples: skirts, crop tops, dresses, and the Aphrodite/Hera/Nyx/Selene chitons are Female; the Ares/Hades/Poseidon/Monk chitons, the Dracula suit, and beards are Male; t-shirts, hoodies, sweaters, pants, overalls, robes, and accessories are Unisex. NPC signature items follow the NPC.

Items not listed by name fall back to `token:` keyword rules, which match whole `_`-separated words (so `Tie` does not match `Tied`), then to Unisex.

To reclassify an item without rebuilding, add a line to `BepInEx/config/OptInGenderCreation.styles.tsv` (created on first launch):

```
Item_Customization_Character_Set_Yoga_Suit_Black	Unisex
```

After opening Character Creation once, `BepInEx/config/OptInGenderCreation.catalog.tsv` lists every item with its resolved style and where the style came from (`Exact`, `Token`, `Category`, `Default`).

## Configuration (`BepInEx/config/com.moonlightpeaks.mod.optingendercreation.cfg`)
- `DefaultGenderMode`: Initial mode on opening character creation (`Default`, `Male`, `Female`). Default: `Default`.
- `IncludeUnisex`: Show unisex items in Male and Female modes. When off, they are treated like opposite-style items. Default: `true`.
- `OppositeStyles`: `Hide` removes opposite-style items; `ShowDimmed` keeps them at the end of each list, faded. Default: `Hide`.
- `SortMatchingFirst`: List the selected style first, then unisex, then the rest. Default: `true`.
- `WriteCatalog`: Write `OptInGenderCreation.catalog.tsv` for reviewing classifications. Default: `true`.

## Install
Copy `OptInGenderCreation.dll` and `styles.tsv` into `BepInEx/plugins/OptInGenderCreation/`.
