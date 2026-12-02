using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace OptInGenderCreation
{
    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin? Instance { get; private set; }
        public static ManualLogSource? Log { get; private set; }

        public static ConfigEntry<GenderMode> DefaultGenderMode { get; private set; } = null!;
        public static ConfigEntry<bool> IncludeUnisex { get; private set; } = null!;
        public static ConfigEntry<OppositeStyleMode> OppositeStyles { get; private set; } = null!;
        public static ConfigEntry<bool> SortMatchingFirst { get; private set; } = null!;
        public static ConfigEntry<bool> WriteCatalog { get; private set; } = null!;

        public static string StylesPath => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? Paths.PluginPath, "styles.tsv");
        public static string UserStylesPath => Path.Combine(Paths.ConfigPath, "OptInGenderCreation.styles.tsv");
        public static string CatalogPath => Path.Combine(Paths.ConfigPath, "OptInGenderCreation.catalog.tsv");

        private Harmony? harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            DefaultGenderMode = Config.Bind("General", "DefaultGenderMode", GenderMode.Default,
                "Initial mode when opening Character Creation (Default, Male, Female).");

            IncludeUnisex = Config.Bind("Filtering", "IncludeUnisex", true,
                "Show unisex items (t-shirts, hoodies, pants, accessories, unisex hairstyles) in Male and Female modes. When off, they are treated like opposite-style items.");

            OppositeStyles = Config.Bind("Filtering", "OppositeStyles", OppositeStyleMode.Hide,
                "Hide: opposite-style items are removed from the lists. ShowDimmed: they stay at the end of each list, faded. The randomizer never picks them.");

            SortMatchingFirst = Config.Bind("Filtering", "SortMatchingFirst", true,
                "List items of the selected style first, then unisex items, then (with ShowDimmed) the rest.");

            WriteCatalog = Config.Bind("Debug", "WriteCatalog", true,
                "Write BepInEx/config/OptInGenderCreation.catalog.tsv listing every item and its resolved style, for reviewing classifications.");

            EnsureUserStylesFile();
            StyleRules.Load(StylesPath, UserStylesPath);
            Log.LogInfo($"Loaded {StyleRules.ExactCount} item rule(s) and {StyleRules.TokenCount} keyword rule(s).");
            if (StyleRules.ExactCount == 0)
            {
                Log.LogWarning($"styles.tsv not found at {StylesPath}; only keyword rules from the override file apply.");
            }

            harmony = new Harmony(PluginInfo.PLUGIN_GUID);
            harmony.PatchAll();

            Log.LogInfo($"{PluginInfo.PLUGIN_NAME} v{PluginInfo.PLUGIN_VERSION} loaded.");
        }

        private static void EnsureUserStylesFile()
        {
            try
            {
                if (File.Exists(UserStylesPath)) return;
                File.WriteAllText(UserStylesPath,
                    "# Your own style overrides for Opt-In Gender Creation. Lines here replace the mod's styles.tsv.\n" +
                    "# Format: <item name or token:Word><TAB><Male|Female|Unisex>\n" +
                    "# Item names are listed in OptInGenderCreation.catalog.tsv after opening Character Creation once.\n" +
                    "# Example:\n" +
                    "# Item_Customization_Character_Set_Yoga_Suit_Black\tUnisex\n");
            }
            catch (System.Exception ex)
            {
                Log?.LogWarning($"Could not create {UserStylesPath}: {ex.Message}");
            }
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
        }
    }

    public static class PluginInfo
    {
        public const string PLUGIN_GUID = "com.moonlightpeaks.mod.optingendercreation";
        public const string PLUGIN_NAME = "Opt-In Gender Creation";
        public const string PLUGIN_VERSION = "1.1.0";
    }
}
