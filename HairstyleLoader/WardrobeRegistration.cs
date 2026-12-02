using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace HairstyleLoader;

internal sealed class WardrobeRegistration : IDisposable
{
    private const string Id = "com.kxgcayh.moonlightpeaks.hairstyleloader.wardrobe";
    private const string HairCategory = "CustomizationCategory_Character_HairStyle";
    private static readonly FieldInfo RegistryField = AccessTools.Field(typeof(Asset), "assetsDict");
    private static readonly FieldInfo AddonField = AccessTools.Field(typeof(ItemAsset), "<CustomizationAddon>k__BackingField");
    private static readonly FieldInfo ReferenceField = AccessTools.Field(typeof(CustomizationItemAddon), "<CustomizationAssetReference>k__BackingField");
    private static readonly FieldInfo NameField = AccessTools.Field(typeof(ItemAsset), "<LocalizedName>k__BackingField");
    private static readonly FieldInfo SpriteField = AccessTools.Field(typeof(ItemAsset), "<SpriteReference>k__BackingField");
    private static readonly FieldInfo RenderField = AccessTools.Field(typeof(ItemAsset), "<RenderReference>k__BackingField");
    private static readonly FieldInfo RequiredItemsField = AccessTools.Field(typeof(CustomizationItemAddon), "<AnyRequiredAppliedItemAssets>k__BackingField");
    private static readonly FieldInfo RequiredBundlesField = AccessTools.Field(typeof(CustomizationItemAddon), "<AnyRequiredAppliedItemBundles>k__BackingField");
    private static readonly FieldInfo ColorsField = AccessTools.Field(typeof(ItemAsset), "<VariantPreviewColors>k__BackingField");
    private static WardrobeRegistration? current;

    private readonly Harmony harmony = new(Id);
    private readonly IReadOnlyDictionary<Guid, Plugin.LoadedStyle> packs;
    private readonly ManualLogSource log;
    private readonly Dictionary<SerializedGuid, ItemAsset> registered = new();
    private readonly HashSet<string> rigReports = new(StringComparer.Ordinal);
    private readonly ResourceLocationMap locations = new(Id);
    private readonly PrefabProvider provider = new();
    private readonly GameObject templates;

    public WardrobeRegistration(IReadOnlyDictionary<Guid, Plugin.LoadedStyle> packs, ManualLogSource log)
    {
        this.packs = packs;
        this.log = log;
        templates = new GameObject("Hairstyle Loader prefab templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        current = this;
        try
        {
            harmony.Patch(AccessTools.Method(typeof(Asset), "HandleLoadedAsset"),
                postfix: new HarmonyMethod(typeof(WardrobeRegistration), nameof(OnAssetLoaded)));
            harmony.Patch(AccessTools.Method(typeof(WardrobeCustomizationScreen), "Show",
                    new[] { typeof(List<ItemAsset>), typeof(CustomizationUIConfigAsset) }),
                prefix: new HarmonyMethod(typeof(WardrobeRegistration), nameof(AddHairstyles)));
            harmony.Patch(AccessTools.Method(typeof(MenuCharacterCustomizationScreen), "Show",
                    new[] { typeof(List<ItemAsset>), typeof(List<ItemAsset>) }),
                prefix: new HarmonyMethod(typeof(WardrobeRegistration), nameof(AddHairstyles)));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static bool IsStockHair(ItemAsset item)
    {
        if (item == null)
            return false;
        var addon = item.CustomizationAddon;
        return addon != null && !addon.IsNoneOption &&
            addon.CategoryAsset != null && addon.CategoryAsset.name == HairCategory;
    }

    private static void OnAssetLoaded(UnityEngine.Object __0)
    {
        if (current is not { } active || __0 is not ItemAsset item)
            return;
        if (active.colorTemplate == null && IsHairColor(item))
        {
            active.colorTemplate = item;
            active.RegisterColors();
        }
        if (active.hairStyles.Count == 0 && IsStockHair(item))
            active.Register(item);
    }

    private static void AddHairstyles(ref List<ItemAsset> __0)
    {
        if (current is not { } active || __0 == null)
            return;

        if (active.registered.Count == 0 && __0.FirstOrDefault(IsStockHair) is { } template)
            active.Register(template);

        if (active.colorTemplate == null)
            active.colorTemplate = __0.FirstOrDefault(IsHairColor);
        active.RegisterColors();
        if (active.registered.Count == 0)
            return;

        var options = new List<ItemAsset>(active.registered.Values);
        options.AddRange(__0.Where(item => item == null || !active.registered.ContainsKey(item.SerializedGuid)));
        __0 = options;
    }

    private readonly Dictionary<Guid, ItemAsset> hairStyles = new();
    private ItemAsset? colorTemplate;
    private bool colorsRegistered;
    private bool locatorRegistered;
    private bool attempted;
    private void Register(ItemAsset template)
    {
        if (attempted)
            return;
        attempted = true;
        try
        {
            var registry = (Dictionary<SerializedGuid, IAsset>)RegistryField.GetValue(null);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            Addressables.AddResourceLocator(locations);
            locatorRegistered = true;
            foreach (var entry in packs)
            {
                var guid = SerializedGuid.FromGuid(entry.Key);
                if (registry.ContainsKey(guid))
                {
                    log.LogWarning($"Skipped hairstyle '{entry.Value.DisplayName}': game asset ID collision.");
                    continue;
                }
                try
                {
                    RegisterPack(registry, template, entry, guid);
                }
                catch (Exception error)
                {
                    log.LogError($"Skipped hairstyle '{entry.Value.DisplayName}': {error}");
                }
            }
            RegisterColors();
        }
        catch (Exception error)
        {
            log.LogError($"Wardrobe registration failed: {error}");
        }
    }

    private void RegisterPack(Dictionary<SerializedGuid, IAsset> registry, ItemAsset template,
        KeyValuePair<Guid, Plugin.LoadedStyle> entry, SerializedGuid guid)
    {
        string key = entry.Key.ToString("N");
        GameObject prefab = UnityEngine.Object.Instantiate(entry.Value.Prefab, templates.transform, false);
        prefab.SetActive(true);
        if (!prefab.TryGetComponent<CustomizationView>(out _))
            prefab.AddComponent<CustomizationView>();

        var rig = prefab.AddComponent<HairRigModifier>();
        rig.StyleName = entry.Value.DisplayName;
        rig.StyleKey = key;
        HairRigModifier.SettingsByStyle[key] = entry.Value.Rig;
        prefab.AddComponent<HairColorSurface>().StyleKey = key;
        ItemAsset item = RegisterOption(registry, template, prefab, guid, key, entry.Value.DisplayName, null, null);
        if (entry.Value.Icon is { } icon)
        {
            using var hash = SHA256.Create();
            string iconKey = new Guid(hash.ComputeHash(Encoding.UTF8.GetBytes($"{key}/icon"))
                .Take(16).ToArray()).ToString("N");
            provider.Icons.Add(iconKey, icon);
            locations.Add(iconKey, new ResourceLocationBase(iconKey, iconKey, provider.ProviderId, typeof(Sprite)));
            SpriteField.SetValue(item, new AssetReferenceSprite(iconKey));
            RenderField.SetValue(item, new AssetReferenceSprite(iconKey));
        }
        hairStyles.Add(entry.Key, item);
        log.LogInfo($"Registered wardrobe hairstyle '{entry.Value.DisplayName}' ({entry.Key}).");
    }

    internal static void ReportRig(string styleName, string result, bool warning)
    {
        string message = $"Hair rig for '{styleName}': {result}";
        if (current is not { } active || !active.rigReports.Add(message))
            return;
        if (warning)
            active.log.LogWarning(message);
        else
            active.log.LogInfo(message);
    }

    private static bool IsHairColor(ItemAsset item) =>
        item != null && item.CustomizationAddon != null &&
        item.CustomizationAddon.CategoryAsset != null &&
        item.CustomizationAddon.CategoryAsset.IsColorCategory &&
        (item.CustomizationAddon.CategoryAsset.name == "CustomizationCategory_Character_HairColor" ||
         item.name.StartsWith("Item_Customization_Character_HairColor_", StringComparison.Ordinal));

    private void RegisterColors()
    {
        if (colorsRegistered || colorTemplate == null || hairStyles.Count == 0)
            return;
        colorsRegistered = true;
        var registry = (Dictionary<SerializedGuid, IAsset>)RegistryField.GetValue(null);
        using var hash = SHA256.Create();
        foreach (var style in hairStyles)
        {
            Color average = packs[style.Key].Prefab.TryGetComponent(out MeshPackResources resources)
                ? resources.AverageColor : Color.white;
            foreach (var color in packs[style.Key].Colors)
            {
                try
                {
                    byte[] bytes = hash.ComputeHash(Encoding.UTF8.GetBytes($"{style.Key:N}/hair-color/{color.Key}"));
                    Guid id = new(bytes.Take(16).ToArray());
                    var guid = SerializedGuid.FromGuid(id);
                    if (registry.ContainsKey(guid))
                        continue;
                    var prefab = new GameObject(color.Label);
                    prefab.transform.SetParent(templates.transform, false);
                    prefab.AddComponent<CustomizationView>();
                    var modifier = prefab.AddComponent<HairColorModifier>();
                    modifier.StyleKey = style.Key.ToString("N");
                    modifier.Tint = color.Target is { } target ? HairColors.Tint(average, target) : Color.white;
                    RegisterOption(registry, colorTemplate, prefab, guid, id.ToString("N"), color.Label,
                        style.Value, HairColors.Swatch(average, color.Target));
                }
                catch (Exception error)
                {
                    log.LogWarning($"Could not register hair color '{color.Label}': {error}");
                }
            }
        }
    }

    private ItemAsset RegisterOption(Dictionary<SerializedGuid, IAsset> registry, ItemAsset template,
        GameObject prefab, SerializedGuid guid, string key, string label, ItemAsset? requiredStyle, Color? swatch)
    {
        var item = UnityEngine.Object.Instantiate(template);
        var addon = UnityEngine.Object.Instantiate(template.CustomizationAddon);
        item.name = $"Item_Customization_Character_{(requiredStyle == null ? "Hair" : "HairColor")}_Mod_{key}";
        item.SerializedGuid = guid;
        var display = new SinglelineLocalizedText();
        display.SetDraft(label);
        NameField.SetValue(item, display);
        ReferenceField.SetValue(addon, new AssetReference(key));
        if (requiredStyle != null)
        {
            RequiredItemsField.SetValue(addon, new List<ItemAsset> { requiredStyle });
            RequiredBundlesField.SetValue(addon, new List<ItemBundleAsset>());
            ColorsField.SetValue(item, new List<Color> { swatch!.Value });
        }
        AddonField.SetValue(item, addon);
        provider.Prefabs.Add(key, prefab);
        locations.Add(key, new ResourceLocationBase(key, key, provider.ProviderId, typeof(GameObject)));
        registry.Add(guid, item);
        registered.Add(guid, item);
        return item;
    }

    public void Dispose()
    {
        harmony.UnpatchSelf();
        if (current == this)
            current = null;
        if (locatorRegistered)
        {
            Addressables.RemoveResourceLocator(locations);
            Addressables.ResourceManager.ResourceProviders.Remove(provider);
        }

        if (RegistryField?.GetValue(null) is Dictionary<SerializedGuid, IAsset> registry)
        {
            foreach (var entry in registered)
            {
                if (registry.TryGetValue(entry.Key, out IAsset value) && ReferenceEquals(entry.Value, value))
                    registry.Remove(entry.Key);
                UnityEngine.Object.Destroy(entry.Value.CustomizationAddon);
                UnityEngine.Object.Destroy(entry.Value);
            }
        }
        UnityEngine.Object.Destroy(templates);
    }

    private sealed class PrefabProvider : ResourceProviderBase
    {
        public readonly Dictionary<string, GameObject> Prefabs = new();
        public readonly Dictionary<string, Sprite> Icons = new();

        public override void Provide(ProvideHandle handle)
        {
            if (Icons.TryGetValue(handle.Location.InternalId, out Sprite icon))
            {
                handle.Complete(icon, true, null);
                return;
            }
            bool found = Prefabs.TryGetValue(handle.Location.InternalId, out GameObject prefab);
            handle.Complete(prefab, found, found ? null : new KeyNotFoundException(handle.Location.InternalId));
        }
    }
}
