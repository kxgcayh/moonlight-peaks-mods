using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace MoonlightPeaks.BahasaIndonesia
{
    /// <summary>
    /// Builds the Bahasa Indonesia LanguageAsset at boot and registers it where the game looks for languages:
    /// the Asset registry (so the saved AssetRef resolves), LocalizationLibrary's language cache, and the
    /// Settings language list.
    ///
    /// Game updates: every step is checked, and a failure undoes the visible steps so the game stays in a
    /// working English state. Pack lines whose English source changed, or whose tokens no longer match, show
    /// English instead.
    /// </summary>
    internal static class LanguageRegistrar
    {
        // Fixed so a saved language choice keeps pointing at this asset across launches.
        private const string LanguageGuid = "6b1d3f0e-9a2c-4c71-8e55-2f4a9d7c1b3e";

        private static LanguageAsset? _language;
        private static TranslationCollectionAsset? _collection;
        private static readonly List<Action> Undo = new List<Action>();

        internal static bool IsOurs(LanguageAsset asset) => _language != null && ReferenceEquals(asset, _language);

        internal static void AttachCollection()
        {
            if (_language != null && _collection != null && _language.TranslationCollection != _collection)
                AccessTools.PropertySetter(typeof(LanguageAsset), nameof(LanguageAsset.TranslationCollection))
                    .Invoke(_language, new object[] { _collection });
        }

        internal static void Register()
        {
            if (_language != null) return;
            if (!BahasaIndonesiaPlugin.KeepTranslationPatchesApplied)
            {
                Fail("the translation lifecycle patches did not apply (the game code changed)");
                return;
            }
            try
            {
                if (!AddressableLibrary<LocalizationLibrary>.Exists) { Fail("LocalizationLibrary is not loaded"); return; }
                var english = AddressableLibrary<LocalizationLibrary>.Instance.DefaultLanguage;
                if (english == null) { Fail("no default language found"); return; }

                var official = LocalizationLibrary.LanguageAssets.FirstOrDefault(l =>
                    l != null && (string.Equals(l.LanguageCode, "id", StringComparison.OrdinalIgnoreCase) ||
                                  (l.CultureCode ?? "").StartsWith("id", StringComparison.OrdinalIgnoreCase)));
                if (official != null)
                {
                    BahasaIndonesiaPlugin.Logger.LogWarning(
                        $"The game already has an Indonesian language ({official.name}); the mod's language is not added.");
                    return;
                }

                bool englishWasLoaded = english.TranslationCollection != null;
                if (!englishWasLoaded) english.LoadTranslations();
                var englishText = english.TranslationCollection?.Translations;
                if (englishText == null || englishText.Count == 0) { Fail("English translations could not be loaded"); return; }

                var packs = PackLoader.Load(BahasaIndonesiaPlugin.ResolvePacksFolder(), BahasaIndonesiaPlugin.Style.Value);
                WarnOnVersionMismatch();
                var applied = Validate(englishText, packs, out var stats);
                if (BahasaIndonesiaPlugin.DumpSource.Value) Dump(englishText, packs, stats);

                _collection = BuildCollection(english.TranslationCollection!, englishText, applied);
                _language = BuildLanguage(english);
                AttachCollection();
                if (!englishWasLoaded) english.UnloadTranslations();

                Step("asset registry", () => RegisterAsset(_language));
                Step("language list", () => AddToLanguageCache(_language));
                Step("Settings list", () => AddToSettingsList(english, _language));
                if (BahasaIndonesiaPlugin.SimulateRegistrationFailure.Value)
                    Step("simulated failure", () => throw new InvalidOperationException("Debug.SimulateRegistrationFailure is on"));
                SelfTest(applied);

                BahasaIndonesiaPlugin.Logger.LogInfo(
                    $"Bahasa Indonesia registered: {applied.Count}/{englishText.Count} string(s) translated. {stats}");
            }
            catch (Exception e)
            {
                Rollback();
                Fail(e.Message);
                var guid = SerializedGuid.FromString(LanguageGuid);
                BahasaIndonesiaPlugin.Logger.LogInfo(
                    "Rolled back. Language list has ours: " +
                    LocalizationLibrary.LanguageAssets.Any(l => l != null && l.SerializedGuid == guid) +
                    "; asset registry has ours: " + (Asset.Get<LanguageAsset>(guid) != null));
            }
        }

        private static void Fail(string why) =>
            BahasaIndonesiaPlugin.Logger.LogError($"Bahasa Indonesia not added: {why}. The game stays in its own languages.");

        private static void Step(string name, Action action)
        {
            try { action(); }
            catch (Exception e) { throw new InvalidOperationException($"step '{name}' failed: {e.Message}", e); }
        }

        private static void Rollback()
        {
            for (int i = Undo.Count - 1; i >= 0; i--)
            {
                try { Undo[i](); }
                catch (Exception e) { BahasaIndonesiaPlugin.Logger.LogWarning($"Undo step failed: {e.Message}"); }
            }
            Undo.Clear();
            if (_language != null)
            {
                // Detach the text so nothing that still holds the asset can show it.
                try
                {
                    AccessTools.PropertySetter(typeof(LanguageAsset), nameof(LanguageAsset.TranslationCollection))
                        .Invoke(_language, new object?[] { null });
                }
                catch (Exception e) { BahasaIndonesiaPlugin.Logger.LogWarning($"Could not detach translations: {e.Message}"); }
            }
            _language = null;
            _collection = null;
        }

        // Confirm the asset resolves by GUID and carries our text. (Translate() can't be used here: the game
        // only loads the current language, and ours isn't current at boot.)
        private static void SelfTest(Dictionary<string, string> applied)
        {
            var lang = _language!;
            if (lang.TranslationCollection != _collection)
                throw new InvalidOperationException("self-test: translations not attached");
            if (applied.Count > 0)
            {
                var sample = applied.First();
                if (!lang.TranslationCollection!.Translations.TryGetValue(sample.Key, out var got) || got != sample.Value)
                    throw new InvalidOperationException($"self-test: '{sample.Key}' does not hold the pack text");
            }
            if (!LocalizationLibrary.LanguageAssets.Contains(lang))
                throw new InvalidOperationException("self-test: language missing from the language list");
        }

        internal sealed class Stats
        {
            public int Ok, SourceChanged, TokensDiffer, NotInGame;
            public List<string> ChangedKeys = new List<string>();
            public List<string> BrokenKeys = new List<string>();
            public List<string> StaleKeys = new List<string>();
            public override string ToString() =>
                $"Skipped (shown in English): {SourceChanged} with changed English, {TokensDiffer} with changed placeholders; " +
                $"{NotInGame} pack key(s) no longer in the game.";
        }

        private static Dictionary<string, string> Validate(IDictionary<string, string> englishText,
            Dictionary<string, PackLoader.Entry> packs, out Stats stats)
        {
            stats = new Stats();
            var useChanged = BahasaIndonesiaPlugin.UseOutdatedTranslations.Value;
            var applied = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in packs)
            {
                if (!englishText.TryGetValue(kv.Key, out var english)) { stats.NotInGame++; stats.StaleKeys.Add(kv.Key); continue; }
                switch (TextGuard.Check(english, kv.Value))
                {
                    case TextGuard.Verdict.SourceChanged when !useChanged:
                        stats.SourceChanged++; stats.ChangedKeys.Add(kv.Key); continue;
                    case TextGuard.Verdict.TokensDiffer:
                        stats.TokensDiffer++; stats.BrokenKeys.Add(kv.Key); continue;
                }
                stats.Ok++;
                applied[kv.Key] = kv.Value.Text;
            }
            if (stats.SourceChanged + stats.TokensDiffer + stats.NotInGame > 0)
                BahasaIndonesiaPlugin.Logger.LogWarning(
                    "Some translations no longer match this game version and show English. " + stats +
                    " Enable Debug.DumpSource for the key list.");
            return applied;
        }

        private static void WarnOnVersionMismatch()
        {
            foreach (var pack in PackLoader.LoadedPacks.Where(p => p.GameVersion.Length > 0 && p.GameVersion != Application.version))
                BahasaIndonesiaPlugin.Logger.LogWarning(
                    $"Pack '{pack.Id}' was made for game {pack.GameVersion}; this is {Application.version}. " +
                    "Changed lines fall back to English.");
        }

        // Start from a copy of the English collection so untranslated keys show English directly,
        // instead of going through Translate()'s fallback, which logs a warning per lookup.
        private static TranslationCollectionAsset BuildCollection(
            TranslationCollectionAsset englishCollection, IDictionary<string, string> englishText,
            Dictionary<string, string> applied)
        {
            var collection = UnityEngine.Object.Instantiate(englishCollection);
            collection.name = "TranslationCollection_BahasaIndonesia";
            UnityEngine.Object.DontDestroyOnLoad(collection);
            var text = collection.Translations;
            if (text.Count < englishText.Count)
                foreach (var kv in englishText) text[kv.Key] = kv.Value;
            foreach (var kv in applied) text[kv.Key] = kv.Value;
            return collection;
        }

        private static LanguageAsset BuildLanguage(LanguageAsset english)
        {
            var language = UnityEngine.Object.Instantiate(english);
            language.name = "Language_BahasaIndonesia";
            UnityEngine.Object.DontDestroyOnLoad(language);
            language.SerializedGuid = SerializedGuid.FromString(LanguageGuid);

            var name = new SinglelineLocalizedText();
            name.SetDraft("Bahasa Indonesia");

            var t = Traverse.Create(language);
            Set(t.Property("LanguageCode"), "id");
            Set(t.Property("CultureCode"), "id-ID");
            Set(t.Property("SwitchLanguageCode"), "id");
            Set(t.Property("LanguageName"), name);
            Set(t.Property("IsLoadedByDefault"), false);
            Set(t.Property("TranslationCollectionReference"), null);
            t.Field("cultureInfo").SetValue(null);
            t.Field("translationCollectionHandle").SetValue(null);
            return language;
        }

        private static void Set(Traverse member, object? value)
        {
            if (!member.PropertyExists() && !member.FieldExists())
                throw new MissingMemberException("LanguageAsset member is gone (game update?)");
            member.SetValue(value);
        }

        private static void RegisterAsset(LanguageAsset language)
        {
            var handle = AccessTools.Method(typeof(Asset), "HandleLoadedAsset")
                         ?? throw new MissingMethodException("Asset.HandleLoadedAsset");
            handle.Invoke(null, new object[] { language });
            // Undo matters: a saved language choice resolves through this registry, so a leftover entry would
            // bring back a half-registered language on the next lookup.
            Undo.Add(() => UnregisterAsset(language));
            if (Asset.Get<LanguageAsset>(language.SerializedGuid) != language)
                throw new InvalidOperationException("the asset registry did not accept the language");
        }

        private static void UnregisterAsset(LanguageAsset language)
        {
            var t = Traverse.Create(typeof(Asset));
            if (t.Field("assetsDict").GetValue() is System.Collections.IDictionary dict) dict.Remove(language.SerializedGuid);
            if (t.Field("assetsList").GetValue() is System.Collections.IList list) list.Remove(language);
            var set = t.Field("assetsSet").GetValue();
            set?.GetType().GetMethod("Remove")?.Invoke(set, new object[] { language });
        }

        private static void AddToLanguageCache(LanguageAsset language)
        {
            // get_LanguageAssets caches Asset.GetAll<LanguageAsset>() on first use.
            var list = LocalizationLibrary.LanguageAssets as List<LanguageAsset>
                       ?? Traverse.Create(typeof(LocalizationLibrary)).Field("languageAssetsCache").GetValue<List<LanguageAsset>>()
                       ?? throw new MissingFieldException("LocalizationLibrary.languageAssetsCache");
            if (list.Contains(language)) return;
            list.Add(language);
            Undo.Add(() => list.Remove(language));
        }

        private static void AddToSettingsList(LanguageAsset english, LanguageAsset language)
        {
            if (!AddressableLibrary<AppSettingsLibrary>.Exists)
                throw new InvalidOperationException("AppSettingsLibrary is not loaded");
            var container = AddressableLibrary<AppSettingsLibrary>.Instance.Language;
            var settings = Traverse.Create(container).Field("settings")
                               .GetValue<List<AppSettingsLibrary.AppSetting<LanguageAsset>>>()
                           ?? throw new MissingFieldException("AppSettingsContainer.settings");
            if (settings.Any(s => s.Value == language)) return;

            var template = settings.FirstOrDefault(s => s.Value == english) ?? settings.FirstOrDefault();
            var entry = new AppSettingsLibrary.AppSetting<LanguageAsset>
            {
                Value = language,
                Name = language.LanguageName,
                IsAvailableDirectorVariable = template?.IsAvailableDirectorVariable!,
            };
            settings.Add(entry);
            Undo.Add(() => settings.Remove(entry));
        }

        // Translator aid: English source, plus keys the packs miss, keys whose English changed, and stale keys.
        private static void Dump(IDictionary<string, string> englishText, Dictionary<string, PackLoader.Entry> packs, Stats stats)
        {
            try
            {
                var work = Path.Combine(BahasaIndonesiaPlugin.PluginFolder, "work");
                Directory.CreateDirectory(work);

                var source = new SortedDictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in englishText) source[kv.Key] = kv.Value;
                File.WriteAllText(Path.Combine(work, "source.en.json"), JsonConvert.SerializeObject(source, Formatting.Indented));

                var missing = source.Keys.Count(k => !packs.ContainsKey(k));
                var lines = new List<string>
                {
                    $"Game version: {Application.version}",
                    $"English keys: {source.Count}",
                    $"Translated and current: {stats.Ok}",
                    $"Missing: {missing}",
                    $"English changed since translation: {stats.SourceChanged}",
                    $"Placeholders changed: {stats.TokensDiffer}",
                    $"In packs, not in game: {stats.NotInGame}",
                    "", "# English changed",
                };
                lines.AddRange(stats.ChangedKeys.OrderBy(k => k, StringComparer.Ordinal));
                lines.Add(""); lines.Add("# Placeholders changed");
                lines.AddRange(stats.BrokenKeys.OrderBy(k => k, StringComparer.Ordinal));
                lines.Add(""); lines.Add("# Not in game");
                lines.AddRange(stats.StaleKeys.OrderBy(k => k, StringComparer.Ordinal));
                File.WriteAllLines(Path.Combine(work, "coverage.txt"), lines);
                BahasaIndonesiaPlugin.Logger.LogInfo($"Wrote English source ({source.Count} keys) and coverage report to {work}");
            }
            catch (Exception e)
            {
                BahasaIndonesiaPlugin.Logger.LogError($"Could not write dump: {e.Message}");
            }
        }
    }
}
