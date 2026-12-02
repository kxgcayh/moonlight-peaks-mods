using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OptInGenderCreation
{
    public enum OppositeStyleMode
    {
        Hide = 0,
        ShowDimmed = 1
    }

    /// <summary>Sorts and filters customization lists for the selected mode.</summary>
    public static class StyleFilter
    {
        private enum Rank
        {
            Match = 0,
            Neutral = 1,
            Other = 2
        }

        public static GenderMode CurrentMode =>
            UI.GenderSelectorWidget.Instance?.CurrentMode ?? Plugin.DefaultGenderMode.Value;

        public static string CategoryName(ItemAsset item)
        {
            try
            {
                var addon = item.CustomizationAddon;
                if (addon == null) return string.Empty;
                var cat = addon.CategoryAsset;
                return cat == null ? string.Empty : cat.name;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool IsNone(ItemAsset item)
        {
            try
            {
                var addon = item.CustomizationAddon;
                return addon != null && addon.IsNoneOption;
            }
            catch
            {
                return false;
            }
        }

        private static Rank RankOf(ItemAsset item, GenderMode mode)
        {
            if (IsNone(item)) return Rank.Neutral;
            string cat = CategoryName(item);
            if (!StyleRules.IsStyledCategory(cat)) return Rank.Neutral;

            var style = StyleRules.Resolve(item.name, cat, out _);
            if (style == ItemStyle.Unisex) return Plugin.IncludeUnisex.Value ? Rank.Neutral : Rank.Other;
            bool match = (mode == GenderMode.Male && style == ItemStyle.Male) || (mode == GenderMode.Female && style == ItemStyle.Female);
            return match ? Rank.Match : Rank.Other;
        }

        /// <summary>True when the item is shown only because OppositeStyles is ShowDimmed.</summary>
        public static bool IsDimmed(ItemAsset? item)
        {
            if (item == null) return false;
            var mode = CurrentMode;
            if (mode == GenderMode.Default || Plugin.OppositeStyles.Value != OppositeStyleMode.ShowDimmed) return false;
            return RankOf(item, mode) == Rank.Other;
        }

        /// <summary>
        /// Returns the list for the given mode: matching styles first (if SortMatchingFirst), then unisex,
        /// then the rest (only when ShowDimmed, or for the randomizer never). A styled category that would
        /// end up empty keeps its items so the game always has something to show or pick.
        /// </summary>
        public static List<ItemAsset> Arrange(List<ItemAsset> items, GenderMode mode, bool forRandomizer)
        {
            if (mode == GenderMode.Default) return items;

            bool keepOther = !forRandomizer && Plugin.OppositeStyles.Value == OppositeStyleMode.ShowDimmed;
            bool sort = !forRandomizer && Plugin.SortMatchingFirst.Value;

            var ranked = new List<KeyValuePair<ItemAsset, Rank>>(items.Count);
            var categoryHasVisible = new Dictionary<string, bool>();
            foreach (var item in items)
            {
                if (item == null) continue;
                var rank = RankOf(item, mode);
                ranked.Add(new KeyValuePair<ItemAsset, Rank>(item, rank));

                string cat = CategoryName(item);
                bool visible = rank != Rank.Other && !IsNone(item);
                categoryHasVisible.TryGetValue(cat, out bool had);
                categoryHasVisible[cat] = had || visible;
            }

            IEnumerable<KeyValuePair<ItemAsset, Rank>> result = ranked.Where(p =>
                p.Value != Rank.Other || keepOther || !categoryHasVisible[CategoryName(p.Key)]);

            // OrderBy is stable, so the game's own order holds inside each rank.
            if (sort) result = result.OrderBy(p => (int)p.Value);

            return result.Select(p => p.Key).ToList();
        }

        private static bool catalogWritten;

        /// <summary>Writes every styled item seen in character creation with its resolved style, once per game run.</summary>
        public static void WriteCatalog(List<ItemAsset> items)
        {
            if (catalogWritten || !Plugin.WriteCatalog.Value || items == null) return;
            catalogWritten = true;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# Items seen in Character Creation. Copy a line to OptInGenderCreation.styles.tsv and change its style to reclassify it.");
                sb.AppendLine("# item\tstyle\tsource\tcategory");
                var rows = items
                    .Where(i => i != null && !IsNone(i) && StyleRules.IsStyledCategory(CategoryName(i)))
                    .Select(i =>
                    {
                        string cat = CategoryName(i);
                        var style = StyleRules.Resolve(i.name, cat, out var source);
                        return new { i.name, style, source, cat };
                    })
                    .OrderBy(r => r.cat, StringComparer.Ordinal)
                    .ThenBy(r => r.name, StringComparer.Ordinal);
                int unlisted = 0;
                foreach (var r in rows)
                {
                    sb.Append(r.name).Append('\t').Append(r.style).Append('\t').Append(r.source).Append('\t').AppendLine(r.cat);
                    if (r.source != StyleSource.Exact) unlisted++;
                }
                File.WriteAllText(Plugin.CatalogPath, sb.ToString());
                Plugin.Log?.LogInfo($"Wrote {Plugin.CatalogPath} ({unlisted} item(s) not listed by name in styles.tsv).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Could not write catalog: {ex.Message}");
            }
        }
    }
}
