using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace HairstyleLoader;

[BepInPlugin("com.kxgcayh.moonlightpeaks.hairstyleloader", "Hairstyle Loader", "0.2.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private readonly Dictionary<Guid, LoadedStyle> styles = new();
    private WardrobeRegistration? wardrobe;

    private void Awake()
    {
        string packsRoot = Path.Combine(Path.GetDirectoryName(Info.Location)!, "Packs");
        if (!Directory.Exists(packsRoot))
            return;

        try
        {
            string[] directories = Directory.GetDirectories(packsRoot);
            Array.Sort(directories, StringComparer.Ordinal);
            foreach (string directory in directories)
            {
                try
                {
                    LoadPack(directory);
                }
                catch (Exception error)
                {
                    Logger.LogWarning($"Skipped hairstyle pack '{Path.GetFileName(directory)}': {error.Message}");
                }
            }
            if (styles.Count > 0)
                wardrobe = new WardrobeRegistration(styles, Logger);
        }
        catch (IOException error)
        {
            Logger.LogWarning($"Unable to list hairstyle packs: {error.Message}");
        }
        catch (UnauthorizedAccessException error)
        {
            Logger.LogWarning($"Unable to list hairstyle packs: {error.Message}");
        }
    }

    private void LoadPack(string directory)
    {
        var manifest = Newtonsoft.Json.JsonConvert.DeserializeObject<PackManifest>(File.ReadAllText(Path.Combine(directory, "pack.json")));
        if (manifest == null || manifest.format != 1 ||
            !Guid.TryParseExact(manifest.id, "D", out Guid id) || id == Guid.Empty ||
            string.IsNullOrWhiteSpace(manifest.displayName))
            throw new InvalidDataException("Expected a version 1 manifest with an ID and a display name.");

        if (styles.ContainsKey(id))
            throw new InvalidDataException($"Duplicate hairstyle ID {id}.");

        string meshPath = Path.Combine(directory, "hair.mesh");
        if (!File.Exists(meshPath))
            throw new InvalidDataException("The pack has no hair.mesh.");
        var colors = HairColors.Parse(manifest.colors,
            message => Logger.LogWarning($"{manifest.displayName.Trim()}: {message}"));
        var rig = (manifest.rig ?? new RigSettings()).Checked(
            message => Logger.LogWarning($"{manifest.displayName.Trim()}: {message}"));
        styles.Add(id, new LoadedStyle(manifest.displayName.Trim(), MeshPack.Load(meshPath, manifest.displayName),
            LoadIcon(directory), colors, rig));
        Logger.LogInfo($"Loaded mesh hairstyle '{manifest.displayName}' ({id}) with {colors.Count} hair colors" +
            (manifest.rig == null ? "." : rig.sway
                ? $"; rig swayAmount={rig.swayAmount}, frontLocks={rig.frontLocks}, swayStart={rig.swayStart}."
                : "; sway off."));
    }

    private Sprite? LoadIcon(string directory)
    {
        var file = new FileInfo(Path.Combine(directory, "icon.png"));
        if (!file.Exists)
            return null;

        Texture2D? texture = null;
        try
        {
            if (file.Length > 2 * 1024 * 1024)
                throw new InvalidDataException("icon.png exceeds 2 MB.");
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(file.FullName), true))
                throw new InvalidDataException("Could not decode icon.png.");
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        }
        catch (Exception error)
        {
            if (texture != null)
                Destroy(texture);
            Logger.LogWarning($"Skipped hairstyle icon '{Path.GetFileName(directory)}': {error.Message}");
            return null;
        }
    }

    private void OnDestroy()
    {
        wardrobe?.Dispose();
        foreach (LoadedStyle style in styles.Values)
        {
            if (style.Icon != null)
            {
                Destroy(style.Icon.texture);
                Destroy(style.Icon);
            }
            Destroy(style.Prefab);
        }
        styles.Clear();
    }

    [Serializable]
    private sealed class PackManifest
    {
        public int format = 0;
        public string id = "";
        public string displayName = "";
        public ColorEntry[] colors = Array.Empty<ColorEntry>();
        public RigSettings? rig = null;
    }

    [Serializable]
    internal sealed class ColorEntry
    {
        public string name = "";
        public string color = "";
        public string id = "";
    }

    internal sealed class LoadedStyle
    {
        public LoadedStyle(string displayName, GameObject prefab, Sprite? icon, IReadOnlyList<HairColor> colors,
            RigSettings rig)
        {
            Rig = rig;
            Colors = colors;
            DisplayName = displayName;
            Prefab = prefab;
            Icon = icon;
        }

        public string DisplayName { get; }
        public GameObject Prefab { get; }
        public Sprite? Icon { get; }
        public IReadOnlyList<HairColor> Colors { get; }
        public RigSettings Rig { get; }
    }
}
