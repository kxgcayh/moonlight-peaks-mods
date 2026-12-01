using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MoonlightPeaks.BahasaIndonesia
{
    /// <summary>
    /// Adds "Bahasa Indonesia" to the game's language list and fills it from translation packs
    /// in BepInEx/plugins/BahasaIndonesia/packs/&lt;pack&gt;/*.json.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class BahasaIndonesiaPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.moonlightpeaks.bahasaindonesia";
        public const string PluginName = "Bahasa Indonesia";
        public const string PluginVersion = "0.1.0";

        internal static new ManualLogSource Logger { get; private set; } = null!;
        internal static string PluginFolder { get; private set; } = null!;

        public static ConfigEntry<string> PacksFolder { get; private set; } = null!;
        public static ConfigEntry<string> Style { get; private set; } = null!;
        public static ConfigEntry<bool> DumpSource { get; private set; } = null!;
        public static ConfigEntry<bool> UseOutdatedTranslations { get; private set; } = null!;
        public static ConfigEntry<bool> SimulateRegistrationFailure { get; private set; } = null!;

        /// <summary>Both translation lifecycle patches applied; without them our text would be dropped at runtime.</summary>
        internal static bool KeepTranslationPatchesApplied { get; private set; }

        private Harmony? _harmony;

        private void Awake()
        {
            Logger = base.Logger;
            PluginFolder = Path.Combine(Paths.PluginPath, "BahasaIndonesia");

            PacksFolder = Config.Bind(
                "General", "PacksFolder", Path.Combine("BahasaIndonesia", "packs"),
                "Folder with translation packs (<pack>/*.json), relative to BepInEx/plugins (or absolute).");
            // Choices come from the "style" of the installed packs (e.g. Jaksel), so a new style needs no code change.
            var styles = new System.Collections.Generic.List<string> { PackLoader.StandardStyle };
            styles.AddRange(PackLoader.FindStyles(ResolvePacksFolder()));
            Style = Config.Bind(
                "General", "Style", PackLoader.StandardStyle,
                new ConfigDescription(
                    "Translation style. Standard: the base translation only. Other styles (e.g. Jaksel) add their pack " +
                    "on top; lines it doesn't cover stay Standard. Restart the game after changing it.",
                    new AcceptableValueList<string>(styles.ToArray())));
            UseOutdatedTranslations = Config.Bind(
                "General", "UseOutdatedTranslations", false,
                "After a game update, keep showing translations whose English text has changed. " +
                "Off: those lines show English until the pack is updated. Lines with changed placeholders always show English.");
            DumpSource = Config.Bind(
                "Debug", "DumpSource", false,
                "Write the game's English text and a coverage report to BahasaIndonesia/work/ at startup. " +
                "For translators only; the dump is game text and must not be redistributed.");

            SimulateRegistrationFailure = Config.Bind(
                "Debug", "SimulateRegistrationFailure", false,
                "Testing only: fail the last registration step to check that the mod undoes itself and the game stays in English.");

            _harmony = new Harmony(PluginGuid);
            KeepTranslationPatchesApplied =
                PatchSafely(typeof(Patches.KeepTranslationsLoaded)) & PatchSafely(typeof(Patches.KeepTranslationsOnUnload));
            if (!PatchSafely(typeof(Patches.RegisterAfterLocalizationInit)))
                Logger.LogError("Bahasa Indonesia not added: the boot hook did not apply (the game code changed).");

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        internal static string ResolvePacksFolder()
        {
            var folder = PacksFolder.Value;
            return Path.GetFullPath(Path.IsPathRooted(folder) ? folder : Path.Combine(Paths.PluginPath, folder));
        }

        // One failing patch must not stop the others or the plugin from loading.
        private bool PatchSafely(System.Type patch)
        {
            try { _harmony!.CreateClassProcessor(patch).Patch(); return true; }
            catch (System.Exception e) { Logger.LogError($"Could not apply {patch.Name}: {e.Message}"); return false; }
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();
    }
}
