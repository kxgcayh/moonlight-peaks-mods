using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace PlayerBodyLoader;

[BepInPlugin(PluginId, "Player Body Loader", "0.2.1")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string PluginId = "com.kxgcayh.moonlightpeaks.playerbodyloader";
    private const string OutfitPrefix = "Outfit__";
    private static readonly HashSet<string> BodyParts = new(StringComparer.Ordinal)
    {
        "V3Head", "V3Body", "V3Hips", "V3Arm_L", "V3Arm_R", "V3Hand_L", "V3Hand_R",
        "V3Leg_L", "V3Leg_R", "V3Foot_L", "V3Foot_R", "V3Eye_L", "V3Eye_R"
    };

    private static Plugin? active;
    private readonly Dictionary<string, Mesh> replacements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Mesh> outfits = new(StringComparer.Ordinal);
    private readonly Dictionary<SkinnedMeshRenderer, (Mesh Mesh, Bounds Bounds, Mesh Replacement)> originals = new();
    private readonly HashSet<SkinnedMeshRenderer> inspectedRenderers = new();
    private readonly HashSet<string> loggedOutfits = new(StringComparer.Ordinal);
    private readonly HashSet<BodyViewAsset> previews = new();
    private readonly HashSet<BodyViewAsset> dirtyPreviews = new();
    private AssetBundle? bundle;
    private Harmony? harmony;
    private BodyViewAsset? playerBody;
    private float nextPlayerCheck;
    private bool playerDirty;
    private bool logOutfits;
    private HeadTrace? headTrace;

    private void Awake()
    {
        string pack = Config.Bind("Body", "Pack", "", "Folder name in Packs, or empty to use the vanilla body. Restart to apply changes.").Value.Trim();
        logOutfits = Config.Bind("Authoring", "LogOutfitMeshes", false,
            "Log skinned outfit mesh names on player bodies to help build outfit refits.").Value;
        if (Config.Bind("Authoring", "TraceHead", false,
                "Log player and preview head renderer state changes and applied refits.").Value)
            headTrace = new HeadTrace(message => Logger.LogInfo(message));
        if (pack.Length == 0)
            return;

        try
        {
            if (pack is "." or ".." || pack.Contains('/') || pack.Contains('\\') || Path.GetFileName(pack) != pack)
                throw new InvalidDataException("Pack must be a folder name or legacy bundle filename inside Packs.");

            string path = Path.Combine(Path.GetDirectoryName(Info.Location)!, "Packs", pack);
            if (Directory.Exists(path))
                path = Path.Combine(path, "body.bundle");
            if (!File.Exists(path))
                throw new FileNotFoundException($"Body pack '{pack}' is missing its bundle.");

            bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
                throw new InvalidDataException($"Could not open '{pack}' as an AssetBundle for this platform.");

            foreach (Mesh mesh in bundle.LoadAllAssets<Mesh>())
            {
                if (BodyParts.Contains(mesh.name) && !replacements.TryAdd(mesh.name, mesh))
                    throw new InvalidDataException($"Duplicate mesh '{mesh.name}' in '{pack}'.");
                if (mesh.name.StartsWith(OutfitPrefix, StringComparison.Ordinal) &&
                    (mesh.name.Length == OutfitPrefix.Length ||
                     !outfits.TryAdd(mesh.name.Substring(OutfitPrefix.Length), mesh)))
                    throw new InvalidDataException($"Invalid or duplicate outfit mesh '{mesh.name}' in '{pack}'.");
            }

            if (replacements.Count == 0)
                throw new InvalidDataException($"'{pack}' contains no recognized body meshes.");
        }
        catch (Exception error)
        {
            replacements.Clear();
            outfits.Clear();
            if (bundle != null)
                bundle.Unload(true);
            bundle = null;
            Logger.LogWarning($"Player body pack skipped. {error.Message}");
            return;
        }

        harmony = new Harmony(PluginId);
        foreach (Type patch in new[] { typeof(PreviewPatch), typeof(OutfitPatch) })
        {
            try
            {
                harmony.CreateClassProcessor(patch).Patch();
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Customization hook {patch.Name} unavailable. {error.Message}");
            }
        }
        active = this;
        Logger.LogInfo($"Loaded '{pack}' with {replacements.Count} body meshes and {outfits.Count} outfit refits.");
        if (headTrace != null)
            Logger.LogInfo("Head diagnostics enabled for the player and customization previews.");
    }

    private void Update()
    {
        if (active != this || Time.unscaledTime < nextPlayerCheck)
            return;

        nextPlayerCheck = Time.unscaledTime + 0.25f;
        BodyViewAsset? body = PlayerView.Exists && PlayerView.Instance.Customization != null
            ? PlayerView.Instance.Customization.BodyView
            : null;
        bool bodyChanged = body != playerBody;
        playerBody = body;
        if (body != null && (bodyChanged || playerDirty))
            Apply(body, "player");
        else if (body != null)
            headTrace?.Observe(body, "player idle");
        playerDirty = false;

        foreach (var preview in dirtyPreviews)
        {
            if (preview != null)
                Apply(preview, "customization preview");
        }
        dirtyPreviews.Clear();
        previews.RemoveWhere(preview => !preview);
        if (headTrace != null)
        {
            foreach (var preview in previews)
            {
                if (preview.gameObject.activeInHierarchy)
                    headTrace.Observe(preview, "customization preview idle");
            }
            headTrace.Prune();
        }
    }

    private void Apply(BodyViewAsset body, string target)
    {
        foreach (var renderer in new List<SkinnedMeshRenderer>(originals.Keys))
        {
            if (!renderer)
                originals.Remove(renderer!);
        }

        inspectedRenderers.RemoveWhere(renderer => !renderer);
        var renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        bool humanoid = Array.Exists(renderers, IsBasePart);
        if (!humanoid)
            return;

        headTrace?.Observe(body, $"{target} before refits", renderers);
        List<string>? swaps = headTrace == null ? null : new List<string>();
        Transform? rootBone = body.RootSkinnedMeshRenderer?.rootBone;
        int swappedBody = 0;
        int swappedOutfits = 0;
        foreach (var renderer in renderers)
        {
            Mesh original = renderer.sharedMesh;
            if (original == null)
                continue;

            bool basePart = IsBasePart(renderer);
            if (!basePart && (rootBone == null || renderer.rootBone != rootBone))
                continue;
            if (!basePart && logOutfits && !original.name.StartsWith(OutfitPrefix, StringComparison.Ordinal) &&
                loggedOutfits.Add(original.name))
                Logger.LogInfo($"Player wearable mesh '{original.name}' (renderer '{renderer.name}').");

            if (!(basePart ? replacements : outfits).TryGetValue(basePart ? renderer.name : original.name,
                    out Mesh replacement) || original == replacement)
                continue;

            if (!Compatible(renderer, original, replacement))
            {
                if (inspectedRenderers.Add(renderer))
                    Logger.LogWarning($"Skipped {target} mesh '{renderer.name}'. Expected matching bind poses, bone count and submeshes.");
                continue;
            }

            originals[renderer] = (original, renderer.localBounds, replacement);
            Bounds bounds = renderer.localBounds;
            bounds.Encapsulate(replacement.bounds);
            renderer.sharedMesh = replacement;
            renderer.localBounds = bounds;
            swaps?.Add($"{renderer.name} ({original.name} -> {replacement.name})");
            if (basePart)
                swappedBody++;
            else
                swappedOutfits++;
        }

        if (swappedBody + swappedOutfits != 0)
            Logger.LogInfo($"Applied {swappedBody} body meshes and {swappedOutfits} outfit refits to {target}.");
        if (headTrace != null)
        {
            if (swaps!.Count != 0)
                Logger.LogInfo($"Head trace frame {Time.frameCount}, body {body.GetInstanceID()}, {target} swaps: {string.Join(", ", swaps)}");
            headTrace.Observe(body, $"{target} after refits", renderers);
        }
    }

    private static bool IsBasePart(SkinnedMeshRenderer renderer) =>
        renderer.transform.parent != null && renderer.transform.parent.name == "V3BaseBody" &&
        BodyParts.Contains(renderer.name);

    private void QueueWearableRefresh(CustomizationTarget target)
    {
        if (outfits.Count == 0 && !logOutfits && headTrace == null)
            return;
        if (playerBody != null && playerBody.Customizer == target.Customizer)
        {
            headTrace?.Observe(playerBody, $"player after game target '{target.name}'");
            playerDirty = true;
        }
        foreach (var preview in previews)
        {
            if (preview != null && preview.Customizer == target.Customizer)
            {
                headTrace?.Observe(preview, $"customization preview after game target '{target.name}'");
                dirtyPreviews.Add(preview);
            }
        }
    }

    private static bool Compatible(SkinnedMeshRenderer renderer, Mesh original, Mesh replacement)
    {
        if (replacement.vertexCount == 0 || replacement.subMeshCount != original.subMeshCount)
            return false;

        Matrix4x4[] expected = original.bindposes;
        Matrix4x4[] actual = replacement.bindposes;
        if (actual.Length == 0 || actual.Length != expected.Length || actual.Length != renderer.bones.Length)
            return false;

        for (int bone = 0; bone < expected.Length; bone++)
        {
            for (int value = 0; value < 16; value++)
            {
                if (!(Mathf.Abs(actual[bone][value] - expected[bone][value]) <= 0.001f))
                    return false;
            }
        }

        return true;
    }

    private void OnDestroy()
    {
        if (active == this)
            active = null;
        harmony?.UnpatchSelf();

        foreach (var entry in originals)
        {
            if (entry.Key != null && entry.Key.sharedMesh == entry.Value.Replacement)
            {
                entry.Key.sharedMesh = entry.Value.Mesh;
                entry.Key.localBounds = entry.Value.Bounds;
            }
        }

        if (bundle != null)
            bundle.Unload(true);
    }

    [HarmonyPatch(typeof(CustomizationCharacterPreview), nameof(CustomizationCharacterPreview.Setup))]
    private static class PreviewPatch
    {
        private static void Postfix(Action onSetup, BodyViewAsset ___bodyView)
        {
            if (active != null && ___bodyView != null &&
                onSetup?.Target is CharacterCreatorCustomizeState or GamePlayerCustomizationState)
            {
                active.previews.Add(___bodyView);
                active.dirtyPreviews.Add(___bodyView);
            }
        }
    }

    [HarmonyPatch(typeof(CustomizationTarget), "ApplyModifiers")]
    private static class OutfitPatch
    {
        private static void Postfix(CustomizationTarget __instance)
        {
            active?.QueueWearableRefresh(__instance);
        }
    }
}
