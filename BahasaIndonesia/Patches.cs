using HarmonyLib;

namespace MoonlightPeaks.BahasaIndonesia.Patches
{
    /// <summary>
    /// Boot runs Asset.LoadAllAsync, then LoadLibrariesAsync, then LocalizationService.Initialize.
    /// AppSettingsLibrary.Initialize (which restores the saved language) runs later, so registering here
    /// lets a saved Indonesian choice resolve on the next launch.
    /// </summary>
    [HarmonyPatch(typeof(LocalizationService), nameof(LocalizationService.Initialize))]
    internal static class RegisterAfterLocalizationInit
    {
        private static void Postfix() => LanguageRegistrar.Register();
    }

    /// <summary>Our language has no Addressables reference; serve the collection we built.</summary>
    [HarmonyPatch(typeof(LanguageAsset), nameof(LanguageAsset.LoadTranslations))]
    internal static class KeepTranslationsLoaded
    {
        private static bool Prefix(LanguageAsset __instance, ref bool __result)
        {
            if (!LanguageRegistrar.IsOurs(__instance)) return true;
            LanguageRegistrar.AttachCollection();
            __result = true;
            return false;
        }
    }

    /// <summary>UnloadTranslations nulls TranslationCollection; ours lives in memory, so keep it.</summary>
    [HarmonyPatch(typeof(LanguageAsset), nameof(LanguageAsset.UnloadTranslations))]
    internal static class KeepTranslationsOnUnload
    {
        private static bool Prefix(LanguageAsset __instance) => !LanguageRegistrar.IsOurs(__instance);
    }
}
