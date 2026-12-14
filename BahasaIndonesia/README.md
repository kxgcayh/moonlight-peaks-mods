# Bahasa Indonesia

> AI-generated mod. See the [AI disclosure](../README.md#ai-disclosure).

Adds **Bahasa Indonesia** as a language in Settings and loads Indonesian translation packs. It is a hub: the base-game translation is one pack, and further packs (fixes, or text from other mods later) can be added as folders without code changes. Status: in development, not released.

## Install

Copy the `BahasaIndonesia` folder into `BepInEx/plugins/`, so you have:

```text
BepInEx/plugins/BahasaIndonesia/MoonlightPeaks.BahasaIndonesia.dll
BepInEx/plugins/BahasaIndonesia/packs/base-game/pack.json
BepInEx/plugins/BahasaIndonesia/packs/base-game/<category>/*.json
BepInEx/plugins/BahasaIndonesia/packs/jaksel/...   (optional slang style, see General.Style)
```

Start the game and pick **Bahasa Indonesia** under Settings > Gameplay > Language. Text that isn't translated yet shows in English. On a system set to Indonesian (`id-ID`), the game may pick it automatically on first launch.

## Packs

Each folder under `packs/` is one pack:
- `pack.json`: `{"id", "name", "version", "priority", "gameVersion", "style"}`. Packs apply in ascending priority; a higher priority overrides a lower one for the same key. A pack with a `style` loads only when `General.Style` selects it; a pack without one always loads.
- Any other `*.json`, in any subfolder: `{"<localization key>": "teks"}`.
- `_source-hashes.json` (optional, in any folder): a short hash of the English text each line was translated from. Files starting with `_` are metadata, not text.

The shipped packs are split by key: large categories get a folder with one file per character, quest or festival (`dailyconversation/hosutae.json`, `quest/familyreunion.json`), and the rest go to `ui/<prefix>.json` (`ui/menu.json`). Each folder has its own `_source-hashes.json`. The translation tools write this layout; the mod reads any layout.

Packs contain only Indonesian text keyed by the game's localization keys, never the game's English text.

## After a game update

The mod checks every line against the game's current English at startup:
- New keys show English until a pack translates them.
- A line whose English changed since it was translated shows English (set `General.UseOutdatedTranslations = true` to keep the old translation instead).
- A line whose placeholders or tags (`{Player}`, `<name>`) no longer match always shows English, so text never breaks.
- A pack made for another game version logs a warning.
- If the game's localization code changed so the mod can't register the language safely (a patch fails to apply or a registration step fails), it undoes its steps and logs an error; the game keeps working in its own languages. A saved Indonesian choice then falls back to the system language or English.
- If the game adds an official Indonesian language, the mod doesn't add a second one.

`BepInEx/LogOutput.log` lists how many lines were skipped and why; `Debug.DumpSource` writes the key lists to `work/coverage.txt`.

## Config

`BepInEx/config/com.moonlightpeaks.bahasaindonesia.cfg`:
- `General.PacksFolder`: pack folder, relative to `BepInEx/plugins` (default `BahasaIndonesia/packs`).
- `General.Style` (default `Standard`): `Standard` uses the base translation only. `Jaksel` adds the South Jakarta slang pack (`packs/jaksel`) for dialogue; other text stays standard. The choices come from the installed packs' `style` fields. Restart the game after changing it.
- `General.UseOutdatedTranslations` (default `false`): keep translations whose English source changed in a game update.
- `Debug.DumpSource` (default `false`): writes the game's English text to `BahasaIndonesia/work/source.en.json` plus a `coverage.txt` report. For translators only; don't redistribute the dump.

## How it works

At boot, after `LocalizationService.Initialize`, the mod copies the English `LanguageAsset`, gives it a fixed GUID and the code `id`/`id-ID`, and attaches a copy of the English translations with the pack text applied on top. It registers the copy in the asset registry (so the saved choice restores), in `LocalizationLibrary`'s language list, and in the Settings language list. Harmony prefixes on `LanguageAsset.LoadTranslations` / `UnloadTranslations` keep the in-memory translations attached.

## Translating

Style rules:
- Address the player as **kamu**.
- Keep character, place and creature names, and game-specific terms (Nokturna, Hellkitten); translate generic words.
- Keep `{tokens}`, `<tags>`, input icons and line breaks exactly as in English.
- Keep the cozy tone: warm, everyday Indonesian over formal or textbook wording. See `tools/translation/TRANSLATION-GUIDE.md` in the workspace for the full rules.
- Casual characters speak casually (nggak, udah, aja, banget, makasih). Formal or archaic characters keep their register: Death, the gods, the Love Demon, Dragan, Orlock, Vlad, Laveau and Viktor. UI text stays formal.

The base pack has had a full cozy style pass. To revise existing lines, use `mp_translate.py split --revise` and `cozy_review.py` (described in the guide).

## Build

```sh
dotnet build BahasaIndonesia/MoonlightPeaks.BahasaIndonesia.csproj -c Release
```

The build copies the DLL and `packs/` to `<GameDir>/BepInEx/plugins/BahasaIndonesia/`.
