using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace MoonlightPeaks.NightfallKit
{
    /// <summary>
    /// Nightfall Kit: night-end helpers that only use the game's own save point.
    ///  - Sleep Anywhere: go home, sleep in your coffin, then optionally teleport back (formerly Pocket Coffin).
    ///  - Save Backups: copy every save the game writes, and restore a chosen backup at launch (formerly Save Crypt).
    /// Neither feature writes a game save by itself.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("elsia.modmenu", BepInDependency.DependencyFlags.SoftDependency)]
    public class NightfallKitPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.moonlightpeaks.nightfallkit";
        public const string PluginName = "Nightfall Kit";
        public const string PluginVersion = "0.1.0";

        private static readonly string[] ReplacedPlugins = { "com.moonlightpeaks.pocketcoffin", "com.moonlightpeaks.savecrypt" };

        private void Awake()
        {
            foreach (var guid in ReplacedPlugins)
                if (Chainloader.PluginInfos.TryGetValue(guid, out var old))
                    Logger.LogWarning($"{old.Metadata.Name} is still installed ({old.Location}). Nightfall Kit replaces it; delete that DLL.");

            // Backups first: a restore must happen before the game reads any save.
            gameObject.AddComponent<SaveBackups>().Init(Config, Logger);
            gameObject.AddComponent<SleepAnywhere>().Init(Config, Logger);
            var harmony = new Harmony(PluginGuid);
            PatchSafely(harmony, typeof(WriteFilePatch));
            PatchSafely(harmony, typeof(FreezeWhilePrompting));
            Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
        }

        // One failing patch (e.g. after a game update) must not stop the others or the plugin from loading.
        private void PatchSafely(Harmony harmony, System.Type patch)
        {
            try { harmony.CreateClassProcessor(patch).Patch(); }
            catch (System.Exception e) { Logger.LogError($"Could not apply {patch.Name}: {e.Message}"); }
        }
    }
}
