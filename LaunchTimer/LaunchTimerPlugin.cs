using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Chicken.Utilities;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MoonlightPeaks.LaunchTimer
{
    /// <summary>
    /// Records a timestamped timeline of the game's startup (Unity log lines, state machine
    /// transitions, scene loads, long frames) and writes it to BepInEx/LaunchTimer/latest.log.
    /// Observation only: it changes nothing in the game.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class LaunchTimerPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.moonlightpeaks.launchtimer";
        public const string PluginName = "Launch Timer";
        public const string PluginVersion = "0.3.0";

        internal static new ManualLogSource Logger { get; private set; } = null!;

        private static ConfigEntry<float> _stopAfterSaveLoad = null!;
        private static ConfigEntry<float> _maxRecordSeconds = null!;
        private static ConfigEntry<float> _hitchSeconds = null!;

        private struct Event
        {
            public double Time;
            public string Kind;
            public string Text;
        }

        private static readonly object Gate = new object();
        private static readonly List<Event> Events = new List<Event>();
        private static readonly Dictionary<State, double> ActiveSince = new Dictionary<State, double>();
        private static readonly Stopwatch Clock = new Stopwatch();
        private static double _engineOffset;   // Time.realtimeSinceStartup when the plugin loaded
        private static double? _processToEngine; // seconds between process start and engine start
        private static double? _stopAt;
        private static bool _recording;
        private static bool _written;
        private static bool _splashDone;

        private Harmony? _harmony;

        /// <summary>Seconds since Unity engine start, safe from any thread.</summary>
        private static double Now => _engineOffset + Clock.Elapsed.TotalSeconds;

        private void Awake()
        {
            Logger = base.Logger;
            var enabled = Config.Bind("General", "Enabled", true, "Record a startup timeline to BepInEx/LaunchTimer/latest.log.");
            _stopAfterSaveLoad = Config.Bind("General", "StopSecondsAfterSaveLoad", 20f,
                "Keep recording this many seconds after a save starts loading, then write the report.");
            _maxRecordSeconds = Config.Bind("General", "MaxRecordSeconds", 600f,
                "Write the report after this many seconds since engine start even if no save was loaded.");
            _hitchSeconds = Config.Bind("General", "HitchThresholdSeconds", 0.25f,
                "Frames longer than this are recorded as hitches (main thread blocked).");
            var ignore = Config.Bind("General", "IgnoreStatePrefixes", "Critter,Creature,Fish",
                "Comma-separated state class name prefixes to leave out of the timeline (animal AI noise).");
            var timed = Config.Bind("General", "TimedMethods",
                "FileSystemPersistenceService.InitializeAsync,FileSystemPersistenceService.LoadOrCreateGlobalPersistenceAsync," +
                "FileSystemPersistenceService.LoadAllGameMetaPersistencesAsync,StandaloneFileSystemService.ReadFile," +
                "StandaloneFileSystemService.WriteLastSuccessfulFile,AppInitializeState.InitializeDirectors",
                "Comma-separated Type.Method list. Each call's synchronous duration is recorded (async work after the first await is not included).");
            if (!enabled.Value) return;
            _ignorePrefixes = Split(ignore.Value);

            _engineOffset = Time.realtimeSinceStartup;
            Clock.Start();
            try
            {
                var sinceProcessStart = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds;
                _processToEngine = sinceProcessStart - _engineOffset;
            }
            catch (Exception) { /* StartTime is not available on every Mono build */ }

            _recording = true;
            Add("PLUGIN", $"{PluginName} loaded (BepInEx chainloader)");
            _splashDone = UnityEngine.Rendering.SplashScreen.isFinished;
            Add("SPLASH", _splashDone ? "not playing at plugin load" : "playing at plugin load");
            Application.logMessageReceivedThreaded += OnLog;
            SceneManager.sceneLoaded += OnSceneLoaded;

            _harmony = new Harmony(PluginGuid);
            _harmony.Patch(AccessTools.Method(typeof(State), "Activate", new[] { typeof(StateData) }),
                prefix: new HarmonyMethod(typeof(LaunchTimerPlugin), nameof(ActivatePrefix)));
            _harmony.Patch(AccessTools.Method(typeof(State), "Deactivate", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(LaunchTimerPlugin), nameof(DeactivatePrefix)));
            PatchTimed(Split(timed.Value));

            Logger.LogInfo($"{PluginName} v{PluginVersion} recording startup.");
        }

        private void Update()
        {
            if (!_recording) return;
            if (!_splashDone && UnityEngine.Rendering.SplashScreen.isFinished) { _splashDone = true; Add("SPLASH", "finished"); }
            var dt = Time.unscaledDeltaTime;
            if (dt >= _hitchSeconds.Value) Add("HITCH", $"frame took {dt:0.000}s");

            var now = Now;
            if ((_stopAt.HasValue && now >= _stopAt.Value) || now >= _maxRecordSeconds.Value) Finish("recording window ended");
        }

        private void OnApplicationQuit() => Finish("game quit");

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _harmony?.UnpatchSelf();
        }

        private static void Add(string kind, string text)
        {
            if (!_recording) return;
            lock (Gate) Events.Add(new Event { Time = Now, Kind = kind, Text = text });
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(message)) return;
            var line = message.Split('\n')[0].Trim();
            if (line.Length > 160) line = line.Substring(0, 157) + "...";
            Add(type == LogType.Log ? "LOG" : type.ToString().ToUpperInvariant(), line);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Add("SCENE", $"{scene.name} ({mode})");

        private static string[] _ignorePrefixes = new string[0];

        private static string[] Split(string list) =>
            list.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

        private static bool Ignored(string stateName) => _ignorePrefixes.Any(p => stateName.StartsWith(p));

        private void PatchTimed(string[] entries)
        {
            var prefix = new HarmonyMethod(typeof(LaunchTimerPlugin), nameof(TimedPrefix));
            var postfix = new HarmonyMethod(typeof(LaunchTimerPlugin), nameof(TimedPostfix));
            foreach (var entry in entries)
            {
                var dot = entry.LastIndexOf('.');
                var type = dot > 0 ? AccessTools.TypeByName(entry.Substring(0, dot)) : null;
                var methods = type == null ? new List<System.Reflection.MethodInfo>()
                    : AccessTools.GetDeclaredMethods(type).Where(m => m.Name == entry.Substring(dot + 1) && !m.IsGenericMethodDefinition && !m.IsAbstract).ToList();
                if (methods.Count == 0) { Logger.LogWarning($"TimedMethods: '{entry}' not found."); continue; }
                foreach (var m in methods)
                {
                    try { _harmony!.Patch(m, prefix: prefix, postfix: postfix); }
                    catch (Exception ex) { Logger.LogWarning($"TimedMethods: could not patch '{entry}': {ex.Message}"); }
                }
            }
        }

        private static void TimedPrefix(out double __state) => __state = Now;

        private static void TimedPostfix(System.Reflection.MethodBase __originalMethod, double __state)
        {
            var took = Now - __state;
            if (_recording && took >= 0.001)
                lock (Gate) Events.Add(new Event { Time = __state, Kind = "CALL", Text = $"{__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} took {took:0.000}s" });
        }

        private static void ActivatePrefix(State __instance)
        {
            if (!_recording) return;
            var name = __instance.GetType().Name;
            if (Ignored(name)) return;
            lock (Gate) ActiveSince[__instance] = Now;
            Add("ENTER", name);
            if (name == "AppLoadGameState" && !_stopAt.HasValue) _stopAt = Now + _stopAfterSaveLoad.Value;
        }

        private static void DeactivatePrefix(State __instance)
        {
            if (!_recording || Ignored(__instance.GetType().Name)) return;
            double? since = null;
            lock (Gate)
            {
                if (ActiveSince.TryGetValue(__instance, out var t)) { since = t; ActiveSince.Remove(__instance); }
            }
            Add("EXIT", since.HasValue ? $"{__instance.GetType().Name} after {Now - since.Value:0.000}s" : __instance.GetType().Name);
        }

        private static void Finish(string reason)
        {
            if (_written) return;
            Add("END", reason);
            _recording = false;
            _written = true;

            List<Event> events;
            lock (Gate) events = Events.OrderBy(e => e.Time).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"{PluginName} v{PluginVersion} - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine("Times are seconds since Unity engine start.");
            sb.AppendLine(_processToEngine.HasValue
                ? $"Process start -> engine start: {_processToEngine.Value:0.000}s (macOS launch, doorstop, BepInEx preloader)"
                : "Process start -> engine start: unknown");
            sb.AppendLine();

            sb.AppendLine("Milestones");
            Milestone(sb, events, "Plugins loaded", e => e.Kind == "PLUGIN");
            Milestone(sb, events, "Splash finished", e => e.Kind == "SPLASH" && e.Text == "finished");
            Milestone(sb, events, "Boot services start", e => e.Text.StartsWith("[Boot]"));
            Milestone(sb, events, "App initialize", e => e.Kind == "ENTER" && e.Text == "AppInitializeState");
            Milestone(sb, events, "Waiting on ItemBundle/Addressables", e => e.Text.Contains("Waiting for ItemBundle"));
            Milestone(sb, events, "Main menu", e => e.Kind == "ENTER" && e.Text == "MenuMainState");
            Milestone(sb, events, "Save load starts", e => e.Kind == "ENTER" && e.Text == "AppLoadGameState");
            Milestone(sb, events, "In game", e => e.Kind == "ENTER" && e.Text == "AppGameStateMachine");
            sb.AppendLine();

            sb.AppendLine("Largest gaps (nothing recorded between these events)");
            var gaps = new List<(double gap, Event from, Event to)>();
            for (var i = 1; i < events.Count; i++) gaps.Add((events[i].Time - events[i - 1].Time, events[i - 1], events[i]));
            foreach (var g in gaps.OrderByDescending(g => g.gap).Take(12))
                sb.AppendLine($"  {g.gap,7:0.000}s  at {g.from.Time,8:0.000}  after [{g.from.Kind}] {g.from.Text}\n" +
                              $"{"",28}before [{g.to.Kind}] {g.to.Text}");
            sb.AppendLine();

            sb.AppendLine("Timeline");
            foreach (var e in events) sb.AppendLine($"  {e.Time,8:0.000}  {e.Kind,-7} {e.Text}");

            try
            {
                var dir = Path.Combine(Paths.BepInExRootPath, "LaunchTimer");
                Directory.CreateDirectory(dir);
                var latest = Path.Combine(dir, "latest.log");
                if (File.Exists(latest)) File.Copy(latest, Path.Combine(dir, "previous.log"), true);
                File.WriteAllText(latest, sb.ToString());
                var menu = events.FirstOrDefault(e => e.Kind == "ENTER" && e.Text == "MenuMainState");
                Logger.LogInfo(menu.Kind != null
                    ? $"Main menu reached at {menu.Time:0.000}s after engine start. Report: {latest}"
                    : $"Report written: {latest}");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not write launch report: {ex.Message}");
            }
        }

        private static void Milestone(StringBuilder sb, List<Event> events, string label, Func<Event, bool> match)
        {
            var hit = events.FirstOrDefault(e => e.Kind != null && match(e));
            sb.AppendLine(hit.Kind != null ? $"  {hit.Time,8:0.000}  {label}" : $"  {"-",8}  {label} (not reached)");
        }
    }
}
