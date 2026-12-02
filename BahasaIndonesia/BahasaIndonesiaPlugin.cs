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

            // Mod Menu shows the ModMenu.Label/Section tags; the config keys stay English so existing .cfg files keep working.
            PacksFolder = Config.Bind(
                "General", "PacksFolder", Path.Combine("BahasaIndonesia", "packs"),
                Menu("Folder berisi paket terjemahan (<paket>/*.json), relatif terhadap BepInEx/plugins (atau path absolut).",
                    "Folder paket terjemahan", "Umum"));
            // Choices come from the "style" of the installed packs (e.g. Jaksel), so a new style needs no code change.
            var styles = new System.Collections.Generic.List<string> { PackLoader.StandardStyle };
            styles.AddRange(PackLoader.FindStyles(ResolvePacksFolder()));
            Style = Config.Bind(
                "General", "Style", PackLoader.StandardStyle,
                Menu("Gaya terjemahan. Standard: hanya terjemahan dasar. Gaya lain (mis. Jaksel) menambahkan paketnya " +
                    "di atas terjemahan dasar; baris yang tidak tercakup tetap Standard. Mulai ulang game setelah mengubahnya.",
                    "Gaya bahasa", "Umum", new AcceptableValueList<string>(styles.ToArray())));
            UseOutdatedTranslations = Config.Bind(
                "General", "UseOutdatedTranslations", false,
                Menu("Setelah game diperbarui, tetap tampilkan terjemahan yang teks Inggrisnya sudah berubah. " +
                    "Mati: baris tersebut tampil dalam bahasa Inggris sampai paket diperbarui. " +
                    "Baris yang placeholder-nya berubah selalu tampil dalam bahasa Inggris.",
                    "Pakai terjemahan lama", "Umum"));
            DumpSource = Config.Bind(
                "Debug", "DumpSource", false,
                Menu("Tulis teks bahasa Inggris game dan laporan cakupan ke BahasaIndonesia/work/ saat game dimulai. " +
                    "Khusus penerjemah; hasilnya adalah teks game dan tidak boleh disebarluaskan.",
                    "Ekspor teks sumber", "Debug"));

            SimulateRegistrationFailure = Config.Bind(
                "Debug", "SimulateRegistrationFailure", false,
                Menu("Khusus pengujian: gagalkan langkah registrasi terakhir untuk memastikan mod membatalkan dirinya " +
                    "dan game tetap berbahasa Inggris.",
                    "Simulasikan registrasi gagal", "Debug"));

            _harmony = new Harmony(PluginGuid);
            KeepTranslationPatchesApplied =
                PatchSafely(typeof(Patches.KeepTranslationsLoaded)) & PatchSafely(typeof(Patches.KeepTranslationsOnUnload));
            if (!PatchSafely(typeof(Patches.RegisterAfterLocalizationInit)))
                Logger.LogError("Bahasa Indonesia not added: the boot hook did not apply (the game code changed).");

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private static ConfigDescription Menu(string description, string label, string section,
            AcceptableValueBase? values = null) =>
            new ConfigDescription(description, values, "ModMenu.Label=" + label, "ModMenu.Section=" + section);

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
