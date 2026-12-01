using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using MK.Glow.URP;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MoonlightPeaks.GraphicsTweaks
{
    /// <summary>
    /// Automated check that the tweaks apply exactly once per evaluation in the current room.
    /// For each case it compares the stack value before and after Apply on every frame:
    /// after must equal before plus the offset, and before must not jump between frames
    /// (a jump means an offset survived into the next frame and is accumulating).
    /// Entry point for the dev automation plugin: <c>SelfTest.Run(label)</c> (coroutine), then <see cref="LastPassed"/>.
    /// </summary>
    public static class SelfTest
    {
        private static readonly string[] Names = { "exposure", "contrast", "saturation", "temperature", "tint", "glow", "vignette" };
        private const int SettleFrames = 15, SampleFrames = 60;

        public static bool Running { get; private set; }
        public static bool LastPassed { get; private set; }

        private static readonly List<(float[] pre, float[] post)> Samples = new();
        private static readonly HashSet<string> OtherCameras = new();
        private static Camera? _rendering;

        // URP evaluates volumes per camera right after beginCameraRendering. Several cameras can share the
        // default stack (one with no volumes in its mask sees defaults), so only the main camera is sampled.
        private static void OnBeginCamera(ScriptableRenderContext _, Camera camera) => _rendering = camera;

        internal static bool IsSampledCamera()
        {
            var main = Camera.main;
            if (main == null || _rendering == null || _rendering == main) return true;
            OtherCameras.Add(_rendering.name);
            return false;
        }

        internal static float[] Read(VolumeStack stack)
        {
            var ca = stack.GetComponent<ColorAdjustments>();
            var wb = stack.GetComponent<WhiteBalance>();
            var mk = stack.GetComponent<MKGlow>();
            var vg = stack.GetComponent<UnityEngine.Rendering.Universal.Vignette>();
            return new[]
            {
                ca != null ? ca.postExposure.value : 0f, ca != null ? ca.contrast.value : 0f, ca != null ? ca.saturation.value : 0f,
                wb != null ? wb.temperature.value : 0f, wb != null ? wb.tint.value : 0f,
                mk != null ? mk.bloomIntensity.value : 0f, vg != null ? vg.intensity.value : 0f,
            };
        }

        internal static void Record(float[] pre, float[] post)
        {
            if (Samples.Count < SampleFrames * 4) Samples.Add((pre, post));
        }

        private static float[] Expected(float[] pre, Look look, bool enabled)
        {
            if (!enabled) return pre;
            float C(float v) => Mathf.Clamp(v, -100f, 100f);
            return new[]
            {
                pre[0] + look.Exposure, C(pre[1] + look.Contrast), C(pre[2] + look.Saturation),
                C(pre[3] + look.Temperature), C(pre[4] + look.Tint),
                Mathf.Approximately(look.Glow, 1f) ? pre[5] : pre[5] * look.Glow,
                Mathf.Clamp01(pre[6] + look.Vignette),
            };
        }

        public static IEnumerator Run(string label)
        {
            if (Running) yield break;
            Running = true;
            var log = GraphicsTweaksPlugin.Logger;
            var saved = Snapshot();
            int passed = 0, total = 0;

            var cases = new List<(string name, Action set)>
            {
                ("Enabled=off", () => GraphicsTweaksPlugin.Enabled.Value = false),
            };
            foreach (Preset p in Enum.GetValues(typeof(Preset)))
            {
                if (p == Preset.Custom) continue;
                var preset = p;
                cases.Add(($"Preset={preset}", () => { GraphicsTweaksPlugin.Enabled.Value = true; GraphicsTweaksPlugin.ActivePreset.Value = preset; }));
            }
            // Large offsets make an accumulation bug obvious within a few frames.
            cases.Add(("Custom-strong", () =>
            {
                GraphicsTweaksPlugin.Enabled.Value = true;
                GraphicsTweaksPlugin.Exposure.Value = 0.8f; GraphicsTweaksPlugin.Contrast.Value = 30f;
                GraphicsTweaksPlugin.Saturation.Value = -40f; GraphicsTweaksPlugin.Temperature.Value = 25f;
                GraphicsTweaksPlugin.Tint.Value = -25f; GraphicsTweaksPlugin.GlowMultiplier.Value = 2f;
                GraphicsTweaksPlugin.Vignette.Value = 0.3f;
            }));

            log.LogInfo($"SELFTEST {label} START ({cases.Count} cases, main camera '{(Camera.main != null ? Camera.main.name : "none")}')");
            OtherCameras.Clear();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            try
            {
                foreach (var (name, set) in cases)
                {
                    set();
                    for (int i = 0; i < SettleFrames; i++) yield return null;
                    Samples.Clear();
                    for (int i = 0; i < SampleFrames; i++) yield return null;

                    total++;
                    var result = Check(GraphicsTweaksPlugin.Enabled.Value, Look.Current(), out var detail);
                    if (result) passed++;
                    log.Log(result ? BepInEx.Logging.LogLevel.Info : BepInEx.Logging.LogLevel.Warning,
                        $"SELFTEST {label} case={name} {(result ? "PASS" : "FAIL")} {detail}");
                }
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                Restore(saved);
                Running = false;
            }
            if (OtherCameras.Count > 0)
                log.LogInfo($"SELFTEST {label} other cameras evaluating the default stack (not sampled): {string.Join(", ", OtherCameras)}");

            LastPassed = passed == total;
            log.LogInfo($"SELFTEST {label} RESULT {(LastPassed ? "PASS" : "FAIL")} {passed}/{total}");
        }

        private static bool Check(bool enabled, Look look, out string detail)
        {
            if (Samples.Count < 10) { detail = $"only {Samples.Count} samples (is the camera rendering?)"; return false; }

            var problems = new List<string>();
            float[] maxErr = new float[Names.Length], maxJump = new float[Names.Length];
            for (int f = 0; f < Samples.Count; f++)
            {
                var (pre, post) = Samples[f];
                var expected = Expected(pre, look, enabled);
                for (int i = 0; i < Names.Length; i++)
                {
                    maxErr[i] = Mathf.Max(maxErr[i], Mathf.Abs(post[i] - expected[i]));
                    if (f > 0) maxJump[i] = Mathf.Max(maxJump[i], Mathf.Abs(pre[i] - Samples[f - 1].pre[i]));
                }
            }
            // Day/night blending moves values slowly; an accumulating offset moves them by the offset every frame.
            for (int i = 0; i < Names.Length; i++)
            {
                float tol = i == 0 || i >= 5 ? 0.01f : 0.05f;
                float jumpTol = i == 0 || i >= 5 ? 0.02f : 0.5f;
                if (maxErr[i] > tol) problems.Add($"{Names[i]} off by {maxErr[i]:0.###}");
                if (maxJump[i] > jumpTol) problems.Add($"{Names[i]} game value jumps {maxJump[i]:0.###}/frame (accumulating?)");
            }

            var last = Samples[Samples.Count - 1];
            var sb = new StringBuilder($"samples={Samples.Count}");
            for (int i = 0; i < Names.Length; i++) sb.Append($" {Names[i]}={last.pre[i]:0.##}->{last.post[i]:0.##}");
            if (problems.Count > 0) sb.Append(" | ").Append(string.Join("; ", problems));
            detail = sb.ToString();
            return problems.Count == 0;
        }

        private static object[] Snapshot() => new object[]
        {
            GraphicsTweaksPlugin.Enabled.Value, GraphicsTweaksPlugin.ActivePreset.Value,
            GraphicsTweaksPlugin.Exposure.Value, GraphicsTweaksPlugin.Contrast.Value, GraphicsTweaksPlugin.Saturation.Value,
            GraphicsTweaksPlugin.Temperature.Value, GraphicsTweaksPlugin.Tint.Value, GraphicsTweaksPlugin.GlowMultiplier.Value,
            GraphicsTweaksPlugin.Vignette.Value, GraphicsTweaksPlugin.Tonemap.Value,
        };

        private static void Restore(object[] s)
        {
            GraphicsTweaksPlugin.Exposure.Value = (float)s[2];
            GraphicsTweaksPlugin.Contrast.Value = (float)s[3];
            GraphicsTweaksPlugin.Saturation.Value = (float)s[4];
            GraphicsTweaksPlugin.Temperature.Value = (float)s[5];
            GraphicsTweaksPlugin.Tint.Value = (float)s[6];
            GraphicsTweaksPlugin.GlowMultiplier.Value = (float)s[7];
            GraphicsTweaksPlugin.Vignette.Value = (float)s[8];
            GraphicsTweaksPlugin.Tonemap.Value = (TonemapOverride)s[9];
            // Sliders now match the saved values, so the preset re-detects; set it explicitly in case it was Custom.
            GraphicsTweaksPlugin.ActivePreset.Value = (Preset)s[1];
            GraphicsTweaksPlugin.Enabled.Value = (bool)s[0];
        }
    }
}
