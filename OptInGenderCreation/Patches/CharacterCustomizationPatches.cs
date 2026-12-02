using System;
using System.Collections.Generic;
using Chicken.UI;
using HarmonyLib;
using OptInGenderCreation.UI;
using TMPro;
using UnityEngine;

namespace OptInGenderCreation.Patches
{
    [HarmonyPatch]
    public static class CharacterCustomizationPatches
    {
        private static GenderSelectorWidget? selectorWidget;

        [HarmonyPatch(typeof(MenuCharacterCustomizationScreen), "OnInitialize")]
        [HarmonyPostfix]
        public static void OnInitialize_Postfix(MenuCharacterCustomizationScreen __instance)
        {
            try
            {
                if (__instance == null) return;
                var trav = Traverse.Create(__instance);

                var startGameButton = trav.Field("startGameButton").GetValue<AnimatedButton>();
                TMP_Text? fontTemplate = startGameButton != null ? startGameButton.GetComponentInChildren<TMP_Text>(true) : null;

                // Instantiate Checkbox List at Top-Left of screen root
                GameObject widgetObj = new GameObject("GenderSelectorCheckboxList");
                selectorWidget = widgetObj.AddComponent<GenderSelectorWidget>();
                selectorWidget.Initialize(Plugin.DefaultGenderMode.Value, __instance.transform, fontTemplate);
                selectorWidget.OnGenderChanged += (mode) => HandleGenderChanged(__instance, mode);

                Plugin.Log?.LogInfo("Opt-In Gender Creation checkbox list initialized at top-left screen.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to initialize GenderSelectorWidget: {ex}");
            }
        }

        private static void HandleGenderChanged(MenuCharacterCustomizationScreen screen, GenderMode mode)
        {
            try
            {
                if (screen == null) return;
                var trav = Traverse.Create(screen);

                var preview = CharacterCustomizer.Instance?.CharacterPreview;
                var config = CustomizationLibrary.Instance?.MenuUIConfig;

                // 1. Immediately re-randomize preview to adapt to newly selected gender
                if (preview != null && config != null)
                {
                    preview.Randomize(config);
                }

                // 2. If currently viewing customization tabs, refresh active list
                var customizationTabContainer = trav.Field("customizationTabContainer").GetValue<GameObject>();
                var categoryListWidget = trav.Field("categoryListWidget").GetValue<CustomizationCategoryListWidget>();
                var customizationAssets = trav.Field("customizationAssets").GetValue<List<ItemAsset>>();
                var bumperMenuWidget = trav.Field("bumperMenuWidget").GetValue<BumperMenuWidget>();

                if (customizationTabContainer != null && customizationTabContainer.activeInHierarchy && categoryListWidget != null)
                {
                    int selectedTabIdx = bumperMenuWidget != null ? bumperMenuWidget.SelectedIndex : 1;
                    if (config != null && config.Tabs != null && selectedTabIdx >= 0 && selectedTabIdx < config.Tabs.Count)
                    {
                        var tab = config.Tabs[selectedTabIdx];
                        if (preview != null && customizationAssets != null)
                        {
                            trav.Method("SetupCategoryListWidget", tab, categoryListWidget, preview, customizationAssets).GetValue();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Error during HandleGenderChanged: {ex}");
            }
        }

        // SetupCategoryListWidget(Tab, CustomizationCategoryListWidget, CustomizationCharacterPreview, List<ItemAsset>).
        // The category widget later sorts only by IsNoneOption and fallback membership (stable), so this order holds.
        [HarmonyPatch(typeof(MenuCharacterCustomizationScreen), "SetupCategoryListWidget")]
        [HarmonyPrefix]
        public static void SetupCategoryListWidget_Prefix(ref List<ItemAsset> customizations)
        {
            try
            {
                if (customizations == null) return;
                StyleFilter.WriteCatalog(customizations);
                customizations = StyleFilter.Arrange(customizations, StyleFilter.CurrentMode, forRandomizer: false);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Error in SetupCategoryListWidget_Prefix: {ex}");
            }
        }

        // GetRandomCharacterCustomizationAssets(List<ItemAsset> availableCustomizations, CustomizationUIConfigAsset configAsset)
        [HarmonyPatch(typeof(CustomizationLibrary), "GetRandomCharacterCustomizationAssets")]
        [HarmonyPrefix]
        public static void GetRandomCharacterCustomizationAssets_Prefix(ref List<ItemAsset> availableCustomizations)
        {
            try
            {
                if (availableCustomizations == null) return;
                availableCustomizations = StyleFilter.Arrange(availableCustomizations, StyleFilter.CurrentMode, forRandomizer: true);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Error in GetRandomCharacterCustomizationAssets_Prefix: {ex}");
            }
        }

        // Fades opposite-style options when OppositeStyles = ShowDimmed. Only the item icon is faded, so the
        // widget's own selection/animation visuals are untouched. Pooled widgets are reset to full opacity.
        [HarmonyPatch(typeof(CustomizationOptionListWidget), "OnSetup")]
        [HarmonyPostfix]
        public static void OptionWidget_OnSetup_Postfix(CustomizationOptionListWidget __instance)
        {
            try
            {
                var trav = Traverse.Create(__instance);
                var data = trav.Property("Data").GetValue<CustomizationOptionListWidget.ItemData>();
                if (data == null) return;

                var info = trav.Field("itemInfoWidget").GetValue<ItemInfoWidget>();
                GameObject target = info != null ? info.gameObject : __instance.gameObject;

                bool dim = StyleFilter.IsDimmed(data.ItemAsset);
                var group = target.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    if (!dim) return;
                    group = target.AddComponent<CanvasGroup>();
                }
                group.alpha = dim ? DimmedAlpha : 1f;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Error in OptionWidget_OnSetup_Postfix: {ex}");
            }
        }

        private const float DimmedAlpha = 0.35f;
    }
}
