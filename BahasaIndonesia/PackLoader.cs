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
    /// - pack.json: {"id","name","version","priority","gameVersion"} (optional)
    /// - any *.json: {"key": "teks"}
    /// - _source-hashes.json (optional): {"key": "&lt;sha1 of the English text, first 12 hex&gt;"}, so a line whose
    ///   English changed in a game update can be detected. Files starting with "_" are metadata, not text.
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
            public string Folder = "";
        }

        internal sealed class Entry
        {
            public string Text = "";
            public string? SourceHash;
            public string PackId = "";
        }

        public static List<Pack> LoadedPacks { get; } = new List<Pack>();

        public static Dictionary<string, Entry> Load(string packsFolder)
        {
            var result = new Dictionary<string, Entry>(StringComparer.Ordinal);
            LoadedPacks.Clear();
            if (!Directory.Exists(packsFolder))
            {
                BahasaIndonesiaPlugin.Logger.LogWarning($"Packs folder not found: {packsFolder}");
                return result;
            }

            foreach (var dir in Directory.GetDirectories(packsFolder))
                LoadedPacks.Add(ReadManifest(dir));

            foreach (var pack in LoadedPacks.OrderBy(p => p.Priority).ThenBy(p => p.Id, StringComparer.Ordinal))
            {
                var hashes = ReadMap(Path.Combine(pack.Folder, "_source-hashes.json")) ?? new Dictionary<string, string>();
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
            }
            catch (Exception e)
            {
                BahasaIndonesiaPlugin.Logger.LogError($"Could not read {manifest}: {e.Message}");
            }
            return pack;
        }
    }
}
