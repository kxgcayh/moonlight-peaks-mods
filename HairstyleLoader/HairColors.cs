using System;
using System.Collections.Generic;
using UnityEngine;

namespace HairstyleLoader;

// A Hair Color choice. Target is the color the hair's average vertex color becomes; null keeps
// the model's own colors. The shading between light and dark strands is kept.
internal sealed class HairColor
{
    public HairColor(string key, string label, Color? target)
    {
        Key = key;
        Label = label;
        Target = target;
    }

    public string Key { get; }
    public string Label { get; }
    public Color? Target { get; }
}

internal static class HairColors
{
    private const int MaxColors = 16;

    // Used when pack.json lists no colors.
    private static readonly (string Name, string Hex)[] Defaults =
    {
        ("Black", "#1E1A1C"), ("Dark Brown", "#4A2F22"), ("Chestnut", "#7A4A2C"),
        ("Auburn", "#8C3A22"), ("Blonde", "#D2AE6E"), ("Silver", "#C4C4CC"),
    };

    public static IReadOnlyList<HairColor> Parse(Plugin.ColorEntry[]? entries, Action<string> warn)
    {
        var result = new List<HairColor> { new("original", "Original", null) };
        var keys = new HashSet<string>(StringComparer.Ordinal) { "original" };
        if (entries == null || entries.Length == 0)
        {
            foreach (var (name, hex) in Defaults)
                if (ColorUtility.TryParseHtmlString(hex, out Color color) && keys.Add(Key(null, name)))
                    result.Add(new HairColor(Key(null, name), name, color));
            return result;
        }

        foreach (Plugin.ColorEntry entry in entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.name))
            {
                warn("Skipped a hair color without a name.");
                continue;
            }
            string name = entry.name.Trim();
            if (!ColorUtility.TryParseHtmlString(entry.color?.Trim() ?? "", out Color color) || !entry.color!.Trim().StartsWith("#"))
            {
                warn($"Skipped hair color '{name}': color must be a hex code such as #8C3A22.");
                continue;
            }
            string key = Key(entry.id, name);
            if (!keys.Add(key))
            {
                warn($"Skipped hair color '{name}': its id or name is used twice.");
                continue;
            }
            if (result.Count > MaxColors)
            {
                warn($"Skipped hair color '{name}': a pack can have at most {MaxColors} colors.");
                continue;
            }
            result.Add(new HairColor(key, name, color));
        }
        return result;
    }

    private static string Key(string? id, string name) =>
        (string.IsNullOrWhiteSpace(id) ? name : id!).Trim().ToLowerInvariant();

    // The material tint that turns the model's average color into the target color.
    // Material colors are given in sRGB, so in linear projects the ratio is converted to gamma.
    public static Color Tint(Color average, Color target)
    {
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        Color goal = linear ? target.linear : target;
        Color ratio = new(
            Mathf.Min(64f, goal.r / Mathf.Max(.005f, average.r)),
            Mathf.Min(64f, goal.g / Mathf.Max(.005f, average.g)),
            Mathf.Min(64f, goal.b / Mathf.Max(.005f, average.b)), 1f);
        return linear ? ratio.gamma : ratio;
    }

    // The swatch players see next to the choice, in sRGB.
    public static Color Swatch(Color average, Color? target) =>
        target ?? (QualitySettings.activeColorSpace == ColorSpace.Linear ? average.gamma : average);
}
