using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MK.Glow.URP;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MoonlightPeaks.GraphicsTweaks
{
    public enum TonemapOverride { Game, None, Neutral, ACES }

    public enum Preset { Original, MoonlitVillage, Lanternlight, PaintedPastels, Custom }

    /// <summary>A set of offsets applied on top of the game's evaluated post-processing.</summary>
    internal readonly struct Look
    {
        public readonly float Exposure, Contrast, Saturation, Temperature, Tint, Glow, Vignette;
        public readonly TonemapOverride Tonemap;

        public Look(float exposure = 0, float contrast = 0, float saturation = 0, float temperature = 0,
            float tint = 0, float glow = 1, float vignette = 0, TonemapOverride tonemap = TonemapOverride.Game)
        {
            Exposure = exposure; Contrast = contrast; Saturation = saturation; Temperature = temperature;
            Tint = tint; Glow = glow; Vignette = vignette; Tonemap = tonemap;
        }

        /// <summary>Slider values for a named preset. Custom has none; it means the sliders match no preset.</summary>
        public static Look For(Preset preset) => preset switch
        {
            Preset.MoonlitVillage => new Look(exposure: 0.08f, contrast: 2, saturation: 2, tint: -3, vignette: -0.04f),
            Preset.Lanternlight => new Look(exposure: 0.04f, saturation: 3, temperature: 6, tint: -4, glow: 1.12f),
            Preset.PaintedPastels => new Look(exposure: 0.10f, contrast: -4, saturation: -5, tint: -2, glow: 0.88f, vignette: -0.06f),
            // Not `new Look()`: a struct's parameterless constructor zeroes every field, including Glow (×0 = no glow).
            _ => new Look(glow: 1f),
        };

        /// <summary>The look the sliders describe. The preset only writes the sliders; it adds nothing itself.</summary>
        public static Look Current() => new Look(
            GraphicsTweaksPlugin.Exposure.Value, GraphicsTweaksPlugin.Contrast.Value,
            GraphicsTweaksPlugin.Saturation.Value, GraphicsTweaksPlugin.Temperature.Value,
            GraphicsTweaksPlugin.Tint.Value, GraphicsTweaksPlugin.GlowMultiplier.Value,
            GraphicsTweaksPlugin.Vignette.Value, GraphicsTweaksPlugin.Tonemap.Value);

        // Menu sliders and the config file round floats, so compare with a small tolerance.
        public bool Matches(Look o) =>
            Near(Exposure, o.Exposure) && Near(Contrast, o.Contrast) && Near(Saturation, o.Saturation) &&
            Near(Temperature, o.Temperature) && Near(Tint, o.Tint) && Near(Glow, o.Glow) &&
            Near(Vignette, o.Vignette) && Tonemap == o.Tonemap;

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.005f;

        /// <summary>The first named preset the sliders match, or Custom.</summary>
        public static Preset Detect()
        {
            var current = Current();
            foreach (Preset p in Enum.GetValues(typeof(Preset)))
                if (p != Preset.Custom && current.Matches(For(p))) return p;
            return Preset.Custom;
        }
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(ModMenuGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class GraphicsTweaksPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.moonlightpeaks.graphicstweaks";
        public const string PluginName = "Graphics Tweaks";
        public const string PluginVersion = "0.5.1";
        public const string ModMenuGuid = "elsia.modmenu";
        private const Preset DefaultPreset = Preset.MoonlitVillage;

        internal static new ManualLogSource Logger { get; private set; } = null!;

        internal static ConfigEntry<bool> Enabled = null!;
        internal static ConfigEntry<Preset> ActivePreset = null!;
        internal static ConfigEntry<float> Exposure = null!;
        internal static ConfigEntry<float> Contrast = null!;
        internal static ConfigEntry<float> Saturation = null!;
        internal static ConfigEntry<float> Temperature = null!;
        internal static ConfigEntry<float> Tint = null!;
        internal static ConfigEntry<float> GlowMultiplier = null!;
        internal static ConfigEntry<float> Vignette = null!;
        internal static ConfigEntry<TonemapOverride> Tonemap = null!;
        internal static ConfigEntry<bool> LogValues = null!;

        private Harmony? _harmony;
        private bool _syncing;

        private void Awake()
        {
            Logger = base.Logger;
            // Slider defaults equal the default preset, so Mod Menu's "Reset to defaults" lands on a named preset.
            var d = Look.For(DefaultPreset);

            Enabled = Config.Bind("General", "Enabled", true,
                "Apply the tweaks. Turn off to compare with the game's own look.");
            ActivePreset = Config.Bind("General", "Preset", DefaultPreset,
                "Choosing a preset sets the Color and Effects sliders. Changing a slider switches this to the matching preset, or Custom. Original leaves the game's look unchanged.");

            Exposure = Config.Bind("Color", "Exposure", d.Exposure, Range(-2f, 2f,
                "Brightness offset in EV stops."));
            Contrast = Config.Bind("Color", "Contrast", d.Contrast, Range(-50f, 50f,
                "Contrast offset."));
            Saturation = Config.Bind("Color", "Saturation", d.Saturation, Range(-50f, 50f,
                "Saturation offset."));
            Temperature = Config.Bind("Color", "Temperature", d.Temperature, Range(-50f, 50f,
                "White balance: negative is cooler (blue), positive is warmer (yellow)."));
            Tint = Config.Bind("Color", "Tint", d.Tint, Range(-50f, 50f,
                "White balance: negative is green, positive is magenta."));

            GlowMultiplier = Config.Bind("Effects", "GlowMultiplier", d.Glow, Range(0f, 3f,
                "Scales the glow. 0 turns glow off."));
            Vignette = Config.Bind("Effects", "Vignette", d.Vignette, Range(-1f, 0.6f,
                "Vignette offset (darker screen edges)."));
            Tonemap = Config.Bind("Effects", "Tonemapping", d.Tonemap,
                "Game keeps the game's tonemapping. None, Neutral or ACES replaces it.");

            LogValues = Config.Bind("Debug", "LogValues", false,
                "Log the main camera's evaluated post-processing at startup and after settings changes.");

            // A named preset in the file defines the sliders; Custom keeps them and shows a preset they happen to match.
            if (ActivePreset.Value == Preset.Custom) SyncPresetFromSliders();
            else ApplyPresetToSliders();

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(GraphicsTweaksPlugin).Assembly);
            RenderPipelineManager.beginCameraRendering += StackTweaks.BeginCameraRendering;
            RenderPipelineManager.endCameraRendering += StackTweaks.EndCameraRendering;
            Config.SettingChanged += OnSettingChanged;
            StackTweaks.SetDumpPending(LogValues.Value);
            Logger.LogInfo($"{PluginName} {PluginVersion} loaded (preset {ActivePreset.Value}, tweaks {(Enabled.Value ? "on" : "off")}).");
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (_syncing) return;
            if (e.ChangedSetting == ActivePreset) ApplyPresetToSliders();
            else if (IsLookSetting(e.ChangedSetting)) SyncPresetFromSliders();
            StackTweaks.RequestReset();
            StackTweaks.SetDumpPending(LogValues.Value);
        }

        private static bool IsLookSetting(ConfigEntryBase entry) =>
            entry == Exposure || entry == Contrast || entry == Saturation || entry == Temperature ||
            entry == Tint || entry == GlowMultiplier || entry == Vignette || entry == Tonemap;

        private void ApplyPresetToSliders()
        {
            if (ActivePreset.Value == Preset.Custom) return;
            var look = Look.For(ActivePreset.Value);
            _syncing = true;
            try
            {
                Exposure.Value = look.Exposure;
                Contrast.Value = look.Contrast;
                Saturation.Value = look.Saturation;
                Temperature.Value = look.Temperature;
                Tint.Value = look.Tint;
                GlowMultiplier.Value = look.Glow;
                Vignette.Value = look.Vignette;
                Tonemap.Value = look.Tonemap;
            }
            finally { _syncing = false; }
        }

        private void SyncPresetFromSliders()
        {
            var detected = Look.Detect();
            if (ActivePreset.Value == detected) return;
            _syncing = true;
            try { ActivePreset.Value = detected; }
            finally { _syncing = false; }
        }

        private void OnDestroy()
        {
            Config.SettingChanged -= OnSettingChanged;
            RenderPipelineManager.beginCameraRendering -= StackTweaks.BeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= StackTweaks.EndCameraRendering;
            StackTweaks.SetDumpPending(false);
            StackTweaks.RequestReset();
            _harmony?.UnpatchSelf();
        }

        private static ConfigDescription Range(float min, float max, string text) =>
            new ConfigDescription(text, new AcceptableValueRange<float>(min, max));
    }

    /// <summary>
    /// Adjusts the evaluated volume stack after URP blends the game's volumes each frame, so the game's
    /// day/night weight animation (LightingController) keeps working and the tweaks act as offsets.
    /// </summary>
    internal static class StackTweaks
    {
        // VolumeManager.Update returns early without ReplaceData when no volumes exist and the stack
        // was already reset; applying then would stack offsets on last frame's result.
        private static VolumeStack? _freshStack;
        private static readonly List<WeakReference<VolumeStack>> Seen = new();
        private static readonly FieldInfo? RequiresReset = AccessTools.Field(typeof(VolumeStack), "requiresReset");
        private static readonly FieldInfo? RequiresResetAll = AccessTools.Field(typeof(VolumeStack), "requiresResetForAllProperties");
        private static Camera? _renderingCamera;
        private static bool _dumpPending;

        internal static void BeginCameraRendering(ScriptableRenderContext _, Camera camera) => _renderingCamera = camera;

        internal static void EndCameraRendering(ScriptableRenderContext _, Camera camera)
        {
            if (_renderingCamera == camera) _renderingCamera = null;
        }

        internal static void SetDumpPending(bool pending) => _dumpPending = pending;

        internal static void MarkFresh(VolumeStack stack) => _freshStack = stack;

        internal static void ApplyIfFresh(VolumeStack stack)
        {
            if (!ReferenceEquals(_freshStack, stack)) return;
            _freshStack = null;
            Track(stack);
            Camera? camera = _renderingCamera;
            bool isMainCamera = (SelfTest.Running || _dumpPending) && camera != null && camera == Camera.main;
            if (SelfTest.Running && camera != null && !isMainCamera) SelfTest.RecordOtherCamera(camera);
            bool sample = SelfTest.Running && isMainCamera;
            float[]? pre = sample ? SelfTest.Read(stack) : null;

            if (GraphicsTweaksPlugin.Enabled.Value)
            {
                try { Apply(stack); }
                catch (Exception e) { GraphicsTweaksPlugin.Logger.LogError($"Applying tweaks failed: {e}"); }
            }

            if (pre != null) SelfTest.Record(pre, SelfTest.Read(stack));
            if (_dumpPending && isMainCamera && camera != null)
            {
                _dumpPending = false;
                Dump(camera, stack);
            }
        }

        /// <summary>Forces the next Update to rebuild each stack, so changed settings show even without volumes.</summary>
        internal static void RequestReset()
        {
            if (RequiresReset == null) return;
            foreach (var weak in Seen)
                if (weak.TryGetTarget(out var stack))
                {
                    RequiresReset.SetValue(stack, true);
                    RequiresResetAll?.SetValue(stack, true);
                }
        }

        private static void Track(VolumeStack stack)
        {
            Seen.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in Seen)
                if (w.TryGetTarget(out var s) && ReferenceEquals(s, stack)) return;
            Seen.Add(new WeakReference<VolumeStack>(stack));
        }

        private static void Apply(VolumeStack stack)
        {
            var look = Look.Current();
            var color = stack.GetComponent<ColorAdjustments>();
            if (color != null)
            {
                Add(color.postExposure, look.Exposure);
                Add(color.contrast, look.Contrast);
                Add(color.saturation, look.Saturation);
            }

            var white = stack.GetComponent<WhiteBalance>();
            if (white != null)
            {
                Add(white.temperature, look.Temperature);
                Add(white.tint, look.Tint);
            }

            float glow = look.Glow;
            if (!Mathf.Approximately(glow, 1f))
            {
                var mk = stack.GetComponent<MKGlow>();
                if (mk != null) Set(mk.bloomIntensity, mk.bloomIntensity.value * glow);
                var bloom = stack.GetComponent<Bloom>();
                if (bloom != null) Set(bloom.intensity, bloom.intensity.value * glow);
            }

            var vignette = stack.GetComponent<UnityEngine.Rendering.Universal.Vignette>();
            if (vignette != null)
                Set(vignette.intensity, Mathf.Clamp01(vignette.intensity.value + look.Vignette));

            var mode = look.Tonemap;
            if (mode != TonemapOverride.Game)
            {
                var tonemapping = stack.GetComponent<Tonemapping>();
                if (tonemapping != null)
                    Set(tonemapping.mode, mode switch
                    {
                        TonemapOverride.Neutral => TonemappingMode.Neutral,
                        TonemapOverride.ACES => TonemappingMode.ACES,
                        _ => TonemappingMode.None,
                    });
            }
        }

        // Unity 6 ReplaceData resets only stack parameters whose overrideState is true. A parameter no game
        // volume overrides (e.g. interior saturation) would otherwise keep last frame's edit and the offset
        // would accumulate every frame. Marking it overridden makes the next ReplaceData reset it.
        private static void Add(VolumeParameter<float> p, float delta)
        {
            if (delta == 0f) return;
            Set(p, p.value + delta);
        }

        private static void Set<T>(VolumeParameter<T> p, T value)
        {
            p.overrideState = true;
            p.value = value;
        }

        private static void Dump(Camera camera, VolumeStack stack)
        {
            var sb = new StringBuilder($"Graphics tweaks dump (preset {GraphicsTweaksPlugin.ActivePreset.Value}, tweaks {(GraphicsTweaksPlugin.Enabled.Value ? "on" : "off")})\n");
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
            {
                sb.AppendLine($"Camera '{camera.name}': postProcessing={data.renderPostProcessing}, hdr={camera.allowHDR}, volumeMask={data.volumeLayerMask.value}");
            }

            foreach (var volume in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                var profile = volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
                sb.Append($"Volume '{volume.name}' enabled={volume.enabled} global={volume.isGlobal} priority={volume.priority} weight={volume.weight:0.###} profile='{(profile != null ? profile.name : "none")}'");
                if (profile != null)
                {
                    sb.Append(" overrides=[");
                    foreach (var c in profile.components)
                        sb.Append(c.active ? c.GetType().Name + " " : "(" + c.GetType().Name + ") ");
                    sb.Append(']');
                }
                sb.AppendLine();
            }

            var ca = stack.GetComponent<ColorAdjustments>();
            var wb = stack.GetComponent<WhiteBalance>();
            var mk = stack.GetComponent<MKGlow>();
            var bl = stack.GetComponent<Bloom>();
            var vg = stack.GetComponent<UnityEngine.Rendering.Universal.Vignette>();
            var tm = stack.GetComponent<Tonemapping>();
            sb.AppendLine($"Final stack for '{camera.name}':");
            if (ca != null) sb.AppendLine($"  ColorAdjustments exposure={ca.postExposure.value:0.##} contrast={ca.contrast.value:0.#} saturation={ca.saturation.value:0.#} filter={ca.colorFilter.value}");
            if (wb != null) sb.AppendLine($"  WhiteBalance temperature={wb.temperature.value:0.#} tint={wb.tint.value:0.#}");
            if (mk != null) sb.AppendLine($"  MKGlow intensity={mk.bloomIntensity.value:0.###}");
            if (bl != null) sb.AppendLine($"  Bloom intensity={bl.intensity.value:0.###} threshold={bl.threshold.value:0.##}");
            if (vg != null) sb.AppendLine($"  Vignette intensity={vg.intensity.value:0.##}");
            if (tm != null) sb.AppendLine($"  Tonemapping mode={tm.mode.value}");

            GraphicsTweaksPlugin.Logger.LogInfo(sb.ToString());
        }
    }

    [HarmonyPatch(typeof(VolumeManager), "ReplaceData")]
    internal static class ReplaceDataPatch
    {
        private static void Postfix(VolumeStack stack) => StackTweaks.MarkFresh(stack);
    }

    [HarmonyPatch(typeof(VolumeManager), nameof(VolumeManager.Update),
        new[] { typeof(VolumeStack), typeof(Transform), typeof(LayerMask) })]
    internal static class VolumeUpdatePatch
    {
        private static void Postfix(VolumeStack stack) => StackTweaks.ApplyIfFresh(stack);
    }
}
