using System;
using System.Collections.Generic;
using System.IO;

namespace OptInGenderCreation
{
    public enum ItemStyle
    {
        Unisex = 0,
        Male = 1,
        Female = 2
    }

    /// <summary>Where a style came from, written to the catalog file for review.</summary>
    public enum StyleSource
    {
        Exact,
        Token,
        Category,
        Default
    }

    /// <summary>
    /// Style table loaded from styles.tsv (next to the DLL) and the user override file in BepInEx/config.
    /// Exact item names win over token rules; token rules match whole '_'-separated words.
    /// </summary>
    public static class StyleRules
    {
        public const string TokenPrefix = "token:";

        private static readonly Dictionary<string, ItemStyle> exact = new Dictionary<string, ItemStyle>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<KeyValuePair<string, ItemStyle>> tokens = new List<KeyValuePair<string, ItemStyle>>();

        // Categories whose items get a style. Everything else (colors, eyes, skin) is left alone.
        private static readonly string[] StyledCategories =
        {
            "HairStyle", "ClothesTopStyle", "ClothesBottomStyle", "ClothesSetStyle", "ShoesStyle", "AccessoryStyle", "BeardStyle"
        };

        public static int ExactCount => exact.Count;
        public static int TokenCount => tokens.Count;

        public static void Load(params string[] paths)
        {
            exact.Clear();
            tokens.Clear();
            foreach (var path in paths)
            {
                if (!File.Exists(path)) continue;
                int lineNo = 0;
                foreach (var raw in File.ReadAllLines(path))
                {
                    lineNo++;
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    var cols = line.Split('\t');
                    if (cols.Length < 2 || !Enum.TryParse(cols[1].Trim(), true, out ItemStyle style))
                    {
                        Plugin.Log?.LogWarning($"{Path.GetFileName(path)}:{lineNo}: expected '<key>\\t<Male|Female|Unisex>', got '{line}'.");
                        continue;
                    }
                    var key = cols[0].Trim();
                    if (key.StartsWith(TokenPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        var word = key.Substring(TokenPrefix.Length);
                        // A later line for the same token replaces the earlier one in place, keeping its priority.
                        int idx = tokens.FindIndex(t => string.Equals(t.Key, word, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0) tokens[idx] = new KeyValuePair<string, ItemStyle>(word, style);
                        else tokens.Add(new KeyValuePair<string, ItemStyle>(word, style));
                    }
                    else
                    {
                        exact[key] = style;
                    }
                }
            }
        }

        public static bool IsStyledCategory(string categoryName)
        {
            if (string.IsNullOrEmpty(categoryName)) return false;
            foreach (var c in StyledCategories)
            {
                if (categoryName.EndsWith(c, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static ItemStyle Resolve(string itemName, string categoryName, out StyleSource source)
        {
            if (exact.TryGetValue(itemName, out var style))
            {
                source = StyleSource.Exact;
                return style;
            }

            var words = itemName.Split('_');
            foreach (var rule in tokens)
            {
                foreach (var w in words)
                {
                    if (string.Equals(w, rule.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        source = StyleSource.Token;
                        return rule.Value;
                    }
                }
            }

            if (categoryName.EndsWith("BeardStyle", StringComparison.OrdinalIgnoreCase))
            {
                source = StyleSource.Category;
                return ItemStyle.Male;
            }

            source = StyleSource.Default;
            return ItemStyle.Unisex;
        }
    }
}
