using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoonlightPeaks.BahasaIndonesia
{
    /// <summary>
    /// Reads translation packs. Each pack is a folder with:
    /// - pack.json: {"id","name","version","priority","gameVersion","style"} (optional). A pack with a "style"
    ///   (e.g. "Jaksel") loads only when General.Style selects it; a pack without one always loads.
    /// - any *.json, in any subfolder: {"key": "teks"}. The shipped packs use one folder per category and one file
    ///   per character, quest or festival (dailyconversation/hosutae.json); the loader does not depend on that layout.
    /// - _source-hashes.json (optional, any folder): {"key": "&lt;sha1 of the English text, first 12 hex&gt;"}, so a line
    ///   whose English changed in a game update can be detected. Files starting with "_" are metadata, not text.
    /// Packs apply in ascending priority, so a higher priority overrides a lower one.
    /// </summary>
    internal static class PackLoader
    {
        internal sealed class Pack
        {
            public string Id = "";
            public string Version = "";
            public string GameVersion = "";
            public int Priority;
            public string Style = "";
            public string Folder = "";
        }

        internal sealed class Entry
        {
            public string Text = "";
            public string? SourceHash;
            public string PackId = "";
        }

        public static List<Pack> LoadedPacks { get; } = new List<Pack>();

        public const string StandardStyle = "Standard";

        /// <summary>Style names declared by the packs in the folder, for the config's list of choices.</summary>
        public static List<string> FindStyles(string packsFolder)
        {
            if (!Directory.Exists(packsFolder)) return new List<string>();
            return Directory.GetDirectories(packsFolder)
                .Select(d => ReadManifest(d).Style)
                .Where(s => s.Length > 0 && !s.Equals(StandardStyle, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();
        }

        public static Dictionary<string, Entry> Load(string packsFolder, string style)
        {
            var result = new Dictionary<string, Entry>(StringComparer.Ordinal);
            LoadedPacks.Clear();
            if (!Directory.Exists(packsFolder))
            {
                BahasaIndonesiaPlugin.Logger.LogWarning($"Packs folder not found: {packsFolder}");
                return result;
            }

            foreach (var dir in Directory.GetDirectories(packsFolder))
            {
                var pack = ReadManifest(dir);
                if (pack.Style.Length > 0 && !pack.Style.Equals(style, StringComparison.OrdinalIgnoreCase))
                {
                    BahasaIndonesiaPlugin.Logger.LogInfo($"Pack '{pack.Id}' (style {pack.Style}) skipped: General.Style is {style}.");
                    continue;
                }
                LoadedPacks.Add(pack);
            }

            foreach (var pack in LoadedPacks.OrderBy(p => p.Priority).ThenBy(p => p.Id, StringComparer.Ordinal))
            {
                var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var file in Directory.GetFiles(pack.Folder, "_source-hashes.json", SearchOption.AllDirectories)
                             .OrderBy(f => f, StringComparer.Ordinal))
                {
                    var map = ReadMap(file);
                    if (map == null) continue;
                    foreach (var kv in map) hashes[kv.Key] = kv.Value;
                }
                int count = 0;
                foreach (var file in Directory.GetFiles(pack.Folder, "*.json", SearchOption.AllDirectories)
                             .Where(IsTextFile)
                             .OrderBy(f => f, StringComparer.Ordinal))
                {
                    var map = ReadMap(file);
                    if (map == null) continue;
                    foreach (var kv in map)
                    {
                        if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                        hashes.TryGetValue(kv.Key, out var hash);
                        result[kv.Key] = new Entry { Text = kv.Value, SourceHash = hash, PackId = pack.Id };
                        count++;
                    }
                }
                BahasaIndonesiaPlugin.Logger.LogInfo(
                    $"Pack '{pack.Id}' v{pack.Version} (priority {pack.Priority}): {count} string(s), {hashes.Count} source hash(es).");
            }
            return result;
        }

        private static bool IsTextFile(string path)
        {
            var name = Path.GetFileName(path);
            return !name.Equals("pack.json", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("_", StringComparison.Ordinal);
        }

        private static Dictionary<string, string>? ReadMap(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(file));
            }
            catch (Exception e)
            {
                BahasaIndonesiaPlugin.Logger.LogError($"Could not read {file}: {e.Message}");
                return null;
            }
        }

        private static Pack ReadManifest(string dir)
        {
            var pack = new Pack { Id = Path.GetFileName(dir), Folder = dir };
            var manifest = Path.Combine(dir, "pack.json");
            if (!File.Exists(manifest)) return pack;
            try
            {
                var o = JObject.Parse(File.ReadAllText(manifest));
                pack.Id = (string?)o["id"] ?? pack.Id;
                pack.Version = (string?)o["version"] ?? "";
                pack.GameVersion = (string?)o["gameVersion"] ?? "";
                pack.Priority = (int?)o["priority"] ?? 0;
                pack.Style = ((string?)o["style"] ?? "").Trim();
            }
            catch (Exception e)
            {
                BahasaIndonesiaPlugin.Logger.LogError($"Could not read {manifest}: {e.Message}");
            }
            return pack;
        }
    }
}
