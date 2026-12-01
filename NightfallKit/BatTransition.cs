using System;
using System.Linq;
using UnityEngine;

namespace MoonlightPeaks.NightfallKit
{
    /// <summary>
    /// Bat form as a teleport effect: equip the Bat_Form item before the room switch and change back after arriving.
    /// Uses the game's own form switch (GameInventory.TryGrabItem with checkInventory=false, the same call GrabTool
    /// makes for a tool type's BorrowTool), so it works before bat form is unlocked and plays the form's own
    /// enter/exit particles. Only PlayerPersistence.GrabbedItemEntry changes, and End() restores it.
    /// </summary>
    internal sealed class BatTransition
    {
        public const float EnterSeconds = 0.9f;
        public const float ExitSeconds = 0.7f;
        // RoomFeatureType flag that allows bat form: GameSwitchRoomState drops a grabbed bat when the target room lacks it.
        private const int BatFormAllowedFeature = 256;

        private readonly ItemEntry _previous;
        private bool _ended;

        private BatTransition(ItemEntry previous) => _previous = previous;

        /// <summary>Turns the player into a bat. Returns null (and changes nothing) when that is not possible here.</summary>
        public static BatTransition? Begin()
        {
            try
            {
                if (GamePersistence.Instance == null || GameInventory.Instance == null || !PlayerView.Exists || !Room.Exists)
                {
                    SleepAnywhere.Log.LogInfo("Bat transition skipped: game not ready.");
                    return null;
                }
                var room = Room.Instance.RoomAsset;
                if (room == null || !room.FeatureType.HasFlag((RoomFeatureType)BatFormAllowedFeature))
                {
                    SleepAnywhere.Log.LogInfo($"Bat transition skipped: {(room != null ? room.name : "this room")} does not allow bat form.");
                    return null;
                }
                if (GameInventory.GrabbedToolAddon is BatToolAsset)
                {
                    SleepAnywhere.Log.LogInfo("Bat transition skipped: already a bat.");
                    return null;
                }

                var batForm = FindBatForm();
                if (batForm == null) { SleepAnywhere.Log.LogWarning("Bat transition skipped: Bat_Form item not found."); return null; }

                var previous = GamePersistence.Instance.Player.GrabbedItemEntry;
                if (!GameInventory.Instance.TryGrabItem(batForm, default(ItemQualityLevel), false, false))
                {
                    SleepAnywhere.Log.LogInfo("Bat transition skipped: the game refused bat form here.");
                    return null;
                }
                SleepAnywhere.Log.LogInfo($"Bat transition: turned into a bat ({batForm.name}).");
                return new BatTransition(previous);
            }
            catch (Exception e)
            {
                SleepAnywhere.Log.LogWarning($"Bat transition skipped: {e.Message}");
                return null;
            }
        }

        /// <summary>Changes back: re-grabs what the player held before, or nothing. Safe to call more than once.</summary>
        public void End()
        {
            if (_ended) return;
            _ended = true;
            try
            {
                if (GameInventory.Instance == null || !PlayerView.Exists) return;
                var prevAsset = _previous.ItemAsset;
                if (prevAsset != null && !FormHelper.IsFormToolItem(prevAsset)
                    && GameInventory.Instance.TryGrabItem(_previous, false, true))
                {
                    SleepAnywhere.Log.LogInfo($"Bat transition: changed back, holding {prevAsset.name} again.");
                    return;
                }
                if (GameInventory.GrabbedToolAddon is BatToolAsset || GameInventory.GrabbedItemAsset != null)
                    GameInventory.Instance.GrabNone(false);
                SleepAnywhere.Log.LogInfo("Bat transition: changed back.");
            }
            catch (Exception e) { SleepAnywhere.Log.LogWarning($"Could not change back from bat form: {e.Message}"); }
        }

        /// <summary>Bat_Form: the Bat tool type's BorrowTool, else the player's own, else any loaded item with a bat addon.</summary>
        private static ItemAsset? FindBatForm()
        {
            static bool IsBat(ItemAsset? a) => a != null && a.ToolAddon is BatToolAsset;

            var borrow = ToolTypeLibrary.Instance != null && ToolTypeLibrary.Instance.Bat != null ? ToolTypeLibrary.Instance.Bat.BorrowTool : null;
            if (IsBat(borrow)) return borrow;

            var owned = GameInventory.Instance.Forms?.Slots?.Select(s => s.IsEmpty ? null : s.ItemAsset).FirstOrDefault(IsBat);
            if (owned != null) return owned;

            return Resources.FindObjectsOfTypeAll<ItemAsset>().Where(IsBat)
                .OrderBy(a => a.name == "Bat_Form" ? 0 : 1).FirstOrDefault();
        }
    }
}
