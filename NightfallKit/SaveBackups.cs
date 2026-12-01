using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MoonlightPeaks.NightfallKit
{
    /// <summary>
    /// Automatic save backups. Never writes a game save: it only copies the files the game itself wrote,
    /// and restores a chosen backup at the next launch, before any save is loaded.
    /// </summary>
    public class SaveBackups : MonoBehaviour
    {
        public const string None = "None";
        private const string BackupSection = "Save Backups";
        private const string RestoreSection = "Save Restore";

        internal static ManualLogSource Log = null!;
        internal static SaveBackups Instance = null!;

        internal ConfigEntry<int> KeepPerSave = null!;
        internal ConfigEntry<bool> BackupNow = null!;
        internal ConfigEntry<string> RestoreOnNextLaunch = null!;

        internal string CryptRoot = "";
        private readonly Dictionary<string, float> _pending = new();
        private static readonly object PendingLock = new();

        internal void Init(ConfigFile config, ManualLogSource log)
        {
            Log = log;
            Instance = this;
            CryptRoot = Path.Combine(Paths.BepInExRootPath, "NightfallKit", "SaveBackups");
            MigrateFromSaveCrypt();
            Directory.CreateDirectory(CryptRoot);

            KeepPerSave = config.Bind(BackupSection, "KeepPerSave", 15,
                new ConfigDescription("Backups kept for each save; older ones are deleted.", new AcceptableValueRange<int>(3, 100)));
            BackupNow = config.Bind(BackupSection, "BackupNow", false,
                "Turn on to back up every save right now. It switches itself off again.");

            // Restore happens here, at startup, before the game lists or loads any save.
            var restore = config.Bind(RestoreSection, "RestoreOnNextLaunch", None, "");
            if (restore.Value != None) RestoreAtStartup(restore);

            var choices = new List<string> { None };
            choices.AddRange(Crypt.List(CryptRoot).Take(25).Select(b => b.Label));
            config.Remove(restore.Definition);
            RestoreOnNextLaunch = config.Bind(RestoreSection, "RestoreOnNextLaunch", None, new ConfigDescription(
                "Pick a backup, then quit and start the game again. It is restored before any save loads; " +
                "the current files are backed up first. Newest first.", new AcceptableValueList<string>(choices.ToArray())));

            BackupNow.SettingChanged += (_, _) =>
            {
                if (!BackupNow.Value) return;
                foreach (var dir in Crypt.SaveDirectories()) Crypt.Backup(dir, "manual", CryptRoot, KeepPerSave.Value);
                BackupNow.Value = false;
            };

            int made = 0;
            foreach (var dir in Crypt.SaveDirectories())
                if (Crypt.Backup(dir, "launch", CryptRoot, KeepPerSave.Value)) made++;
            Log.LogInfo($"Save backups: {made} new launch backup(s) in {CryptRoot}.");
        }

        /// <summary>
        /// One-time move of backups made by the standalone Save Crypt mod (BepInEx/SaveCrypt), so its
        /// backups stay restorable. Only runs when the new folder does not exist yet.
        /// </summary>
        private void MigrateFromSaveCrypt()
        {
            var old = Path.Combine(Paths.BepInExRootPath, "SaveCrypt");
            if (!Directory.Exists(old) || Directory.Exists(CryptRoot)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CryptRoot)!);
                Directory.Move(old, CryptRoot);
                Log.LogInfo($"Moved Save Crypt backups from {old} to {CryptRoot}.");
            }
            catch (Exception e) { Log.LogWarning($"Could not move Save Crypt backups from {old}: {e.Message}"); }
        }

        private void RestoreAtStartup(ConfigEntry<string> restore)
        {
            var choice = restore.Value;
            restore.Value = None;
            var backup = Crypt.List(CryptRoot).FirstOrDefault(b => b.Label == choice);
            if (backup == null) { Log.LogWarning($"Restore skipped: backup '{choice}' not found."); return; }

            var target = Crypt.SaveDirectories().FirstOrDefault(d => Path.GetFileName(d) == backup.SaveGuid);
            if (target == null) { Log.LogWarning($"Restore skipped: save folder {backup.SaveGuid} no longer exists."); return; }

            Crypt.Backup(target, "pre-restore", CryptRoot, int.MaxValue);
            foreach (var file in Directory.GetFiles(backup.Path))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("GameData", StringComparison.Ordinal) || name.StartsWith("GameMetaData", StringComparison.Ordinal))
                    File.Copy(file, Path.Combine(target, name), true);
            }
            Log.LogInfo($"Restored '{backup.Label}' into {target}.");
        }

        /// <summary>Called for every file the game writes; a save write schedules a backup once both files are done.</summary>
        internal static void OnGameWrite(string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (dir == null || Path.GetFileName(Path.GetDirectoryName(dir) ?? "") != "Saves") return;
            if (!Path.GetFileName(path).StartsWith("Game", StringComparison.Ordinal)) return;
            lock (PendingLock) Instance._pending[dir] = Time.realtimeSinceStartup + 3f;
        }

        private void Update()
        {
            List<string>? due = null;
            lock (PendingLock)
            {
                foreach (var kv in _pending)
                    if (Time.realtimeSinceStartup >= kv.Value) (due ??= new List<string>()).Add(kv.Key);
                if (due != null) foreach (var d in due) _pending.Remove(d);
            }
            if (due != null)
                foreach (var dir in due) Crypt.Backup(dir, "game-save", CryptRoot, KeepPerSave.Value);
        }
    }

    [HarmonyPatch(typeof(StandaloneFileSystemService), nameof(StandaloneFileSystemService.WriteFile))]
    internal static class WriteFilePatch
    {
        private static void Postfix(string filePath)
        {
            try { SaveBackups.OnGameWrite(filePath); }
            catch (Exception e) { SaveBackups.Log.LogWarning($"Could not schedule backup: {e.Message}"); }
        }
    }

    internal sealed class BackupInfo
    {
        public string SaveGuid = "", Path = "", Label = "";
        public DateTime Time;
    }

    internal static class Crypt
    {
        private static readonly Regex CharacterRx = new("^Character:\\s*(.+)$", RegexOptions.Multiline);

        /// <summary>Save folders: persistentDataPath/&lt;user&gt;/Saves/&lt;guid&gt;/ containing GameData.json.</summary>
        public static IEnumerable<string> SaveDirectories()
        {
            var root = Application.persistentDataPath;
            if (!Directory.Exists(root)) yield break;
            foreach (var saves in Directory.GetDirectories(root, "Saves", SearchOption.AllDirectories))
                foreach (var dir in Directory.GetDirectories(saves))
                    if (File.Exists(Path.Combine(dir, "GameData.json"))) yield return dir;
        }

        /// <summary>Copies the save folder unless the newest backup already has identical GameData.json. Returns true if a backup was made.</summary>
        public static bool Backup(string saveDir, string reason, string cryptRoot, int keep)
        {
            try
            {
                var guid = Path.GetFileName(saveDir);
                var gameData = Path.Combine(saveDir, "GameData.json");
                if (!File.Exists(gameData)) return false;
                var hash = Hash(gameData);

                var saveRoot = Path.Combine(cryptRoot, guid);
                Directory.CreateDirectory(saveRoot);
                var newest = Directory.GetDirectories(saveRoot).OrderByDescending(d => d, StringComparer.Ordinal).FirstOrDefault();
                if (newest != null && reason != "pre-restore" && File.Exists(Path.Combine(newest, "GameData.json"))
                    && Hash(Path.Combine(newest, "GameData.json")) == hash)
                    return false;

                var meta = ReadMeta(Path.Combine(saveDir, "GameMetaData.json"));
                var name = $"{DateTime.Now:yyyyMMdd-HHmmss}_{reason}{meta}";
                var target = Path.Combine(saveRoot, name);
                Directory.CreateDirectory(target);
                foreach (var file in Directory.GetFiles(saveDir))
                    if (!Path.GetFileName(file).StartsWith(".", StringComparison.Ordinal))
                        File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);

                Prune(saveRoot, keep);
                SaveBackups.Log.LogInfo($"Backed up save {guid.Substring(0, 8)} ({reason}) -> {name}");
                return true;
            }
            catch (Exception e)
            {
                SaveBackups.Log.LogError($"Backup of {saveDir} failed: {e.Message}");
                return false;
            }
        }

        public static List<BackupInfo> List(string cryptRoot)
        {
            var result = new List<BackupInfo>();
            if (!Directory.Exists(cryptRoot)) return result;
            foreach (var saveRoot in Directory.GetDirectories(cryptRoot))
            {
                var guid = Path.GetFileName(saveRoot);
                foreach (var dir in Directory.GetDirectories(saveRoot))
                {
                    var n = Path.GetFileName(dir);
                    if (!DateTime.TryParseExact(n.Length >= 15 ? n.Substring(0, 15) : n, "yyyyMMdd-HHmmss", null,
                            System.Globalization.DateTimeStyles.None, out var t)) continue;
                    result.Add(new BackupInfo
                    {
                        SaveGuid = guid, Path = dir, Time = t,
                        Label = $"{guid.Substring(0, Math.Min(8, guid.Length))} {t:yyyy-MM-dd HH:mm:ss} {n.Substring(16).Replace('_', ' ')}".Trim(),
                    });
                }
            }
            return result.OrderByDescending(b => b.Time).ToList();
        }

        private static void Prune(string saveRoot, int keep)
        {
            var dirs = Directory.GetDirectories(saveRoot).OrderByDescending(d => d, StringComparer.Ordinal).ToList();
            foreach (var old in dirs.Skip(keep)) Directory.Delete(old, true);
        }

        // GameMetaData.json is compressed binary; the readable character name comes from the Save Info sidecar if present.
        private static string ReadMeta(string metaPath)
        {
            try
            {
                var info = Path.Combine(Path.GetDirectoryName(metaPath) ?? "", "save_info.txt");
                if (!File.Exists(info)) return "";
                var m = CharacterRx.Match(File.ReadAllText(info));
                return m.Success ? "_" + Safe(m.Groups[1].Value) : "";
            }
            catch { return ""; }
        }

        private static string Safe(string s) => new string(s.Where(c => char.IsLetterOrDigit(c)).Take(16).ToArray());

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(stream));
        }
    }
}
