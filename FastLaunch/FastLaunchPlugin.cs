using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MoonlightPeaks.FastLaunch
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class FastLaunchPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.moonlightpeaks.fastlaunch";
        public const string PluginName = "Fast Launch";
        public const string PluginVersion = "0.3.0";

        internal static new ManualLogSource Logger { get; private set; } = null!;
        internal static ConfigEntry<bool> SkipPressAnyKey { get; private set; } = null!;
        internal static ConfigEntry<bool> SkipSplash { get; private set; } = null!;

        private Harmony? _harmony;

        private void Awake()
        {
            Logger = base.Logger;
            SkipPressAnyKey = Config.Bind("General", "SkipPressAnyKey", true,
                "Leave the \"press any key\" title screen as soon as it appears, as if a key was pressed.");

            SkipSplash = Config.Bind("General", "SkipSplash", true,
                "Stop Unity's startup splash screen (logos) as soon as BepInEx loads plugins.");
            if (SkipSplash.Value) StartSplashStopper();

            _harmony = new Harmony(PluginGuid);
            PatchSafely(typeof(SkipPressAnyKeyPatch));
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        /// <summary>
        /// Plugins load before the splash starts drawing, so a single Stop() here is a no-op, and the main
        /// thread then stays blocked while the logos play and the first scene loads. Like the common
        /// BeforeSplashScreen + Task.Run skip, call Stop() from a background thread, repeating until
        /// the splash has had time to start.
        /// </summary>
        private static void StartSplashStopper()
        {
            var thread = new System.Threading.Thread(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var calls = 0;
                try
                {
                    while (clock.Elapsed.TotalSeconds < 12)
                    {
                        UnityEngine.Rendering.SplashScreen.Stop(UnityEngine.Rendering.SplashScreen.StopBehavior.StopImmediate);
                        calls++;
                        System.Threading.Thread.Sleep(50);
                    }
                    Logger.LogInfo($"Splash stopper finished ({calls} stop calls).");
                }
                catch (System.Exception ex)
                {
                    Logger.LogWarning($"Splash stopper failed after {calls} calls: {ex.Message}");
                }
            }) { IsBackground = true, Name = "FastLaunch splash stopper" };
            thread.Start();
        }

        // A failing patch (e.g. after a game update renames the target) must not stop the splash skip.
        private void PatchSafely(System.Type patch)
        {
            try { _harmony!.CreateClassProcessor(patch).Patch(); }
            catch (System.Exception e) { Logger.LogError($"Could not apply {patch.Name}: {e.Message}"); }
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();
    }

    /// <summary>
    /// Vanilla <c>MenuIntroState.OnActiveUpdate</c> waits for <c>IntroScreen.ContinueTextShowDelay</c>
    /// and then for any key, mouse or controller button; on input it sets <c>isLeavingState</c> and calls
    /// <c>IntroScreen.Hide(false)</c>, whose hide-complete signal continues the menu state queue.
    /// This prefix does the same as soon as the screen is showing.
    /// </summary>
    [HarmonyPatch(typeof(MenuIntroState), "OnActiveUpdate")]
    internal static class SkipPressAnyKeyPatch
    {
        private static readonly AccessTools.FieldRef<MenuIntroState, bool> IsLeavingState =
            AccessTools.FieldRefAccess<MenuIntroState, bool>("isLeavingState");

        private static MenuIntroState? _seen;
        private static float _seenAt;

        private static bool Prefix(MenuIntroState __instance)
        {
            if (!FastLaunchPlugin.SkipPressAnyKey.Value || IsLeavingState(__instance)) return true;

            var screen = IntroScreen.Instance;
            if (screen == null || !screen.IsShowing) return true;

            // AppMenuStateMachine starts a 1 s TransitionScreen fade-out right before this state. Vanilla never
            // leaves this screen before that fade ends; wait for it (at most 2 s) so MenuMainState sees the
            // same overlay state as in vanilla.
            if (_seen != __instance) { _seen = __instance; _seenAt = UnityEngine.Time.unscaledTime; }
            var alpha = Overlay.Alpha();
            if (alpha > 0.01f && UnityEngine.Time.unscaledTime - _seenAt < 2f) return true;

            IsLeavingState(__instance) = true;
            screen.Hide(false);
            FastLaunchPlugin.Logger.LogInfo($"Skipped the press-any-key screen after {UnityEngine.Time.unscaledTime - _seenAt:0.00}s (overlay alpha {alpha:0.00}).");
            return false;
        }
    }

    internal static class Overlay
    {
        private static readonly System.Reflection.FieldInfo? ImageField =
            AccessTools.Field(typeof(BaseFadeScreen<TransitionScreen>), "overlayImage");

        public static float Alpha()
        {
            var t = TransitionScreen.Instance;
            if (t == null || ImageField == null) return -1f;
            return ImageField.GetValue(t) is UnityEngine.UI.Graphic g ? g.color.a : -1f;
        }
    }
}
