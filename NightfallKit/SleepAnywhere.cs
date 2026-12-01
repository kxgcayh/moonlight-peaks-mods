using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Chicken.Utilities;
using HarmonyLib;
using UnityEngine;

namespace MoonlightPeaks.NightfallKit
{
    /// <summary>
    /// Teleport home and sleep, from anywhere. Every step is the game's own mechanism:
    ///  1. if away from home, GameSwitchRoomState moves you to your house (as SwitchRoomNode does);
    ///  2. your coffin's ResolveInteraction starts Sleep_Director (prompt, daily update, the game's own save, wake-up);
    ///  3. after waking, a native speech prompt asks "Teleport back to {place}?" and, on Yes, switches room again.
    /// It never saves by itself; the only save is Sleep_Director's SaveGameNode, the game's designed save point.
    /// </summary>
    public class SleepAnywhere : MonoBehaviour
    {
        private const string Section = "Sleep Anywhere";
        private const string Blocker = "NightfallKit.Sleep";

        internal static ManualLogSource Log = null!;
        internal static SleepAnywhere Instance = null!;
        private static readonly FieldInfo? EventAssetField = AccessTools.Field(typeof(PlayerCoffin), "eventAsset");

        private ConfigEntry<bool> _sleepNow = null!;
        private ConfigEntry<KeyboardShortcut> _key = null!;
        private ConfigEntry<bool> _offerReturn = null!;
        private ConfigEntry<bool> _batTransition = null!;
        private bool _requested;

        // Remembered while visiting the house (every morning starts there).
        private static RoomAsset? _homeRoom;
        private static SerializedGuid _coffinGuid;
        private static bool _haveCoffin;
        private static Vector3 _coffinSpotPos;
        private static Vector3 _coffinSpotDir;
        private static bool _haveCoffinSpot;
        private static RoomAsset? _lastOutsideRoom;
        private static Vector3 _lastOutsidePos;
        private static Vector3 _lastOutsideDir;

        /// <summary>Where to offer the return trip after waking; null when the sleep started at home.</summary>
        public static RoomAsset? ReturnTarget { get; private set; }
        internal static Vector3 ReturnPos { get; private set; }
        internal static Vector3 ReturnDir { get; private set; }

        /// <summary>
        /// The moving character body. PlayerView's own transform is a root that stays at the origin;
        /// the game moves PlayerView.Character (DirectorWakeUpState sets entityCharacter.transform).
        /// </summary>
        private static Transform? PlayerBody() =>
            PlayerView.Exists && PlayerView.Instance.Character != null ? PlayerView.Instance.Character.transform : null;
        public static string State { get; private set; } = "idle";

        internal void Init(ConfigFile config, ManualLogSource log)
        {
            Log = log;
            Instance = this;
            _sleepNow = config.Bind(Section, "SleepNow", false,
                "Turn on, then close the pause menu: you go home and get into your coffin, as if you walked there. " +
                "The game asks Sleep or Stay up, then saves and starts the next day as usual. Switches itself off.");
            _batTransition = config.Bind(Section, "BatTransition", true,
                "Turn into a bat before teleporting and back after arriving, even if you have not unlocked bat form yet. " +
                "Only the look: your forms inventory is not changed.");
            _offerReturn = config.Bind(Section, "OfferReturn", true,
                "After waking, ask whether to teleport back to the spot where you were. Works indoors and outdoors.");
            _key = config.Bind(Section, "Shortcut", new KeyboardShortcut(KeyCode.F5),
                "Key that does the same as SleepNow (works without Mod Menu). Set to None to disable. Note: Quick Save also uses F5 by default.");
            _sleepNow.SettingChanged += (_, _) => { if (_sleepNow.Value) { _requested = true; _sleepNow.Value = false; } };
        }

        private void Update()
        {
            if (Time.frameCount % 15 == 0) Remember();
            ReturnPrompt.Tick();
            if (_key.Value.MainKey != KeyCode.None && _key.Value.IsDown()) _requested = true;
            if (!_requested) return;
            var reason = WhyNot();
            if (reason == "paused") return; // a request from the pause menu waits until play resumes
            _requested = false;
            if (reason != null) { Notify($"Nightfall Kit: {Capitalize(reason)}."); return; }
            TrySleep(out _);
        }

        private static void Remember()
        {
            if (GamePersistence.Instance == null || !Room.Exists || Room.Instance.RoomAsset == null) return;
            var room = Room.Instance.RoomAsset;
            if (room.RoomType == RoomType.Outside)
            {
                _lastOutsideRoom = room;
                var body = PlayerBody();
                if (body != null) { _lastOutsidePos = body.position; _lastOutsideDir = body.forward; }
            }

            // Only indoor coffins count: the game refuses to sleep outdoors ("I prefer sleeping indoors").
            if (room.RoomType == RoomType.Outside || !Ready()) return;
            var lastGuid = GamePersistence.Instance.Player.LastSleptCoffinGuid;
            var coffins = UnityEngine.Object.FindObjectsByType<PlayerCoffin>(FindObjectsSortMode.None);
            if (coffins.Length == 0 && room == _homeRoom)
            {
                _haveCoffin = false; // the coffin was picked up or moved out of this room
                _haveCoffinSpot = false;
                return;
            }
            var coffin = coffins.FirstOrDefault(c => c.GridObjectPersistence != null && c.GridObjectPersistence.Guid.Equals(lastGuid))
                         ?? coffins.FirstOrDefault();
            if (coffin == null || coffin.GridObjectPersistence == null) return;
            _coffinGuid = coffin.GridObjectPersistence.Guid;
            _homeRoom = room;
            _haveCoffin = true;
            // DirectorWakeUpState ends with the player at StepOutLocation, facing RiseLocation.forward.
            var spot = coffin.StepOutLocation != null ? coffin.StepOutLocation : coffin.RiseLocation;
            if (spot != null)
            {
                _coffinSpotPos = spot.position;
                _coffinSpotDir = (coffin.RiseLocation != null ? coffin.RiseLocation : spot).forward;
                _haveCoffinSpot = true;
            }
        }

        /// <summary>Why sleeping is not possible right now, or null. "paused" means retry when play resumes.</summary>
        public static string? WhyNot()
        {
            if (GamePersistence.Instance == null) return "no save is loaded";
            var app = AppGameStateMachine.Instance;
            if (app == null || !app.IsFullyInitialized) return "the game is still loading";
            if (DayProgresser.Exists && DayProgresser.Instance.IsGamePaused) return "paused";
            if (State != "idle") return "already " + State;
            if (GameDirectorStateMachine.IsActive) return "an event or cutscene is running";
            var blockers = AccessTools.Field(typeof(GamePersistence), "saveBlockers")?.GetValue(null) as IList;
            if (blockers != null && blockers.Count > 0) return "busy (" + string.Join(", ", blockers.Cast<object>()) + ")";
            if (!_haveCoffin || _homeRoom == null) return "no placed coffin seen yet (place your coffin indoors and visit it once)";
            if (!CoffinPlaced())
            {
                _haveCoffin = false;
                _haveCoffinSpot = false;
                return "your coffin is not placed (it may be in your inventory). Place it indoors and visit it once";
            }
            return null;
        }

        /// <summary>
        /// Whether the remembered coffin is still a placed grid object in some room's save data.
        /// Picking it up removes it from RoomPersistence.GridObjects; placing it again gives it a new guid.
        /// </summary>
        private static bool CoffinPlaced()
        {
            try
            {
                foreach (var room in GamePersistence.Instance.Rooms)
                    if (room?.GridObjects != null && room.GridObjects.TryGetByGuid(_coffinGuid, out _)) return true;
                return false;
            }
            catch (Exception e)
            {
                Log.LogWarning($"Could not check the coffin in the save data: {e.Message}");
                return true; // do not block on a lookup failure; SleepRoutine still checks the scene
            }
        }

        /// <summary>Shows a message in the game's notification feed (bottom corner), and logs it.</summary>
        internal static void Notify(string text)
        {
            Log.LogInfo(text);
            try
            {
                if (NotificationScreen.Instance != null)
                    NotificationScreen.Instance.QueueNotification(new NotificationWidget.Data { Text = text });
            }
            catch (Exception e) { Log.LogWarning($"Could not show notification: {e.Message}"); }
        }

        /// <summary>Starts the trip home and the coffin's sleep sequence. Public for the dev test driver.</summary>
        public static bool TrySleep(out string result)
        {
            var reason = WhyNot();
            if (reason != null && reason != "paused") { result = reason; return false; }

            var here = Room.Instance.RoomAsset;
            if (here == _homeRoom)
            {
                ReturnTarget = null;
                result = "at home";
                Instance.StartCoroutine(Instance.SleepRoutine());
            }
            else
            {
                // Return to the exact spot, indoors or out. Without a body position, fall back to the last outdoor spot.
                var body = PlayerBody();
                if (body != null) { ReturnTarget = here; ReturnPos = body.position; ReturnDir = body.forward; }
                else { ReturnTarget = _lastOutsideRoom; ReturnPos = _lastOutsidePos; ReturnDir = _lastOutsideDir; }
                result = $"going home from {here.name}";
                if (ReturnTarget == null && Instance._offerReturn.Value)
                    Notify("Nightfall Kit: No spot to return to from here; the return trip will not be offered.");
                Instance.StartCoroutine(Instance.GoHomeThenSleep());
            }
            Log.LogInfo($"Nightfall Kit: {result} (return target: {(ReturnTarget != null ? ReturnTarget.name : "none")}).");
            return true;
        }

        private IEnumerator GoHomeThenSleep()
        {
            State = "going home";
            // Arrive beside the coffin (its StepOutLocation), placed the way DirectorWakeUpState places you at RiseLocation.
            yield return MoveTo(_homeRoom!, null, default, standAtCoffin: true);
            if (!Room.Exists || Room.Instance.RoomAsset != _homeRoom) { Log.LogWarning("Could not reach home."); State = "idle"; yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            yield return SleepRoutine();
        }

        private IEnumerator SleepRoutine()
        {
            State = "sleeping";
            var coffin = UnityEngine.Object.FindObjectsByType<PlayerCoffin>(FindObjectsSortMode.None)
                .FirstOrDefault(c => c.GridObjectPersistence != null && c.GridObjectPersistence.Guid.Equals(_coffinGuid));
            if (coffin == null)
            {
                // Rare: the save data said it was placed but the scene has none. Don't strand the player.
                State = "idle";
                _haveCoffin = false;
                Notify("Nightfall Kit: Your coffin is not here. Place it indoors and visit it once.");
                if (ReturnTarget != null && _offerReturn.Value && Ready())
                {
                    try { ReturnPrompt.Open(ReturnTarget); }
                    catch (Exception e) { Log.LogError($"Could not show the return question: {e}"); }
                }
                yield break;
            }

            int dayBefore = GamePersistence.Instance.Time.TotalDay;
            coffin.ResolveInteraction(null!); // same call as interacting with the coffin
            // Wait for Sleep_Director to start and finish (whether the player chose Sleep or Stay up).
            float start = Time.realtimeSinceStartup;
            while (!GameDirectorStateMachine.IsActive && Time.realtimeSinceStartup - start < 5f) yield return null;
            while (!(Ready() && !GameDirectorStateMachine.IsActive)) yield return new WaitForSecondsRealtime(0.25f);
            yield return new WaitForSecondsRealtime(1f);

            bool slept = GamePersistence.Instance.Time.TotalDay != dayBefore;
            Log.LogInfo(slept ? "Woke up after sleeping." : "Stayed up.");
            State = "idle";
            if (ReturnTarget != null && _offerReturn.Value && Ready())
            {
                try { ReturnPrompt.Open(ReturnTarget); }
                catch (Exception e) { Log.LogError($"Could not show the return question: {e}"); }
            }
        }

        /// <summary>
        /// Switches room with GameSwitchRoomState and spawns the player at the given position, or beside the coffin
        /// (its StepOutLocation, remembered from the last house visit). TeleportToNode.TeleportToRoom is not used:
        /// for a room other than the current one it only moves the player's persistence, so the scene never changes.
        /// </summary>
        internal static IEnumerator MoveTo(RoomAsset room, Vector3? position, Vector3 facing, bool standAtCoffin = false)
        {
            if (standAtCoffin && _haveCoffinSpot) { position = _coffinSpotPos; facing = _coffinSpotDir; }
            var bat = Instance._batTransition.Value ? BatTransition.Begin() : null;
            if (bat != null) yield return new WaitForSecondsRealtime(BatTransition.EnterSeconds);
            SwitchRoom(room, position);
            yield return null;
            float start = Time.realtimeSinceStartup;
            while ((InRoomSwitch() || !Room.Exists || Room.Instance.RoomAsset != room || !PlayerView.Exists) && Time.realtimeSinceStartup - start < 60f)
                yield return new WaitForSecondsRealtime(0.1f);
            if (InRoomSwitch() || !Room.Exists || Room.Instance.RoomAsset != room || !PlayerView.Exists)
            {
                Log.LogWarning($"Room switch to {room.name} did not finish.");
                bat?.End();
                yield break;
            }

            // GameSwitchRoomState already spawned the player at the position (CharacterMover.Teleport on load).
            // Correct it with the same call if it landed elsewhere, then face the stored direction as
            // DirectorWakeUpState does (Rotator.LookAtDirection, instant).
            var character = PlayerView.Instance.Character;
            if (position.HasValue && character != null)
            {
                var body = character.transform;
                if (Vector3.Distance(body.position, position.Value) > 1f)
                {
                    Log.LogWarning($"Spawned at {body.position}, expected {position.Value}; teleporting the player.");
                    PlayerView.Instance.Mover.Teleport(position.Value, false, false);
                }
                if (facing.sqrMagnitude > 0.001f)
                {
                    try { character.Rotator.LookAtDirection(facing, (EntityCharacter.LookAtUseCase)1, (LookAtType)2, 0f, true, null!, (CharacterRotator.RotateType)1); }
                    catch (Exception e) { Log.LogWarning($"Could not turn the player: {e.Message}"); }
                }
            }
            var at = character != null ? character.transform.position : Vector3.zero;
            Log.LogInfo($"Arrived in {room.name} at {at}{(position.HasValue ? $" (target {position.Value})" : "")}{(standAtCoffin ? " beside the coffin" : "")}.");
            start = Time.realtimeSinceStartup;
            while (!Ready() && Time.realtimeSinceStartup - start < 30f) yield return new WaitForSecondsRealtime(0.25f);

            // Left from a room without bat form (e.g. the house): turn into a bat on arrival instead, if allowed here.
            if (bat == null && Instance._batTransition.Value)
            {
                bat = BatTransition.Begin();
                if (bat != null) yield return new WaitForSecondsRealtime(BatTransition.EnterSeconds);
            }

            // Land as a bat, then change back (the form's exit particles), before anything else (e.g. the sleep save) runs.
            if (bat != null)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                bat.End();
                yield return new WaitForSecondsRealtime(BatTransition.ExitSeconds);
            }
        }

        private static bool InRoomSwitch() =>
            AppGameStateMachine.Instance != null && AppGameStateMachine.Instance.CurrentState is GameSwitchRoomState;

        private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        internal static bool Ready()
        {
            var app = AppGameStateMachine.Instance;
            var blockers = AccessTools.Field(typeof(GamePersistence), "saveBlockers")?.GetValue(null) as IList;
            return app != null && app.IsFullyInitialized && Room.Exists && Room.Instance.RoomAsset != null
                   && (blockers == null || blockers.Count == 0);
        }

        /// <summary>
        /// The game's own room switch, configured as SwitchRoomNode does (dispatchRoomEnterEvent false, markEntered true).
        /// No onDone is passed: with none, SwitchRoutine ends by going to GameDefaultState and PlayerDefaultState itself,
        /// and leaving the state removes the "Room Switch" save blocker. (An onDone must do that transition, or the
        /// state and blocker stay forever.) With a position, TeleportPlayer makes the load spawn the player there.
        /// </summary>
        internal static void SwitchRoom(RoomAsset room, Vector3? position)
        {
            var config = new GameSwitchRoomState.Config(room, true, true, false, false, true);
            if (position.HasValue)
            {
                config.TeleportPlayer = true;
                config.PlayerTargetRoomPosition = position.Value;
            }
            var gotoState = typeof(StateMachine).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .First(m => m.Name == "GotoState" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                .MakeGenericMethod(typeof(GameSwitchRoomState));
            gotoState.Invoke(AppGameStateMachine.Instance, new object[] { new object[] { config } });
        }

        internal static void PauseClock(bool on)
        {
            if (!DayProgresser.Exists) return;
            if (on) DayProgresser.Instance.AddDayTimeBlocker(Blocker);
            else DayProgresser.Instance.RemoveDayTimeBlocker(Blocker);
        }
    }

    /// <summary>"Teleport back to {place}?" shown in the game's own speech prompt, outside any Director graph.</summary>
    public static class ReturnPrompt
    {
        public static bool IsOpen { get; private set; }
        private static RoomAsset? _target;
        private static Action<PromptOptionEntryData>? _handler;
        private static float _openedAt;

        internal static void Open(RoomAsset target)
        {
            var screen = SpeechScreen.Instance;
            if (screen == null) return;
            _target = target;
            string place = SafeName(target);
            var speaker = AddressableLibrary<AssetLibrary>.Instance.NarratorEntity;
            // injectionCollections must be an empty array: TextUtility.ProcessInjections iterates it without a null check.
            var entry = new SpeechEntry(speaker, $"Teleport back to {place}?", SpeechEntry.NameLabelBehaviour.Default,
                false, null!, null!, null!, Array.Empty<Director.Core.SpeechInjectionCollection>());
            var options = new List<PromptOptionEntryData>
            {
                new PromptOptionEntryData("yes", "Yes", true, null!, false),
                new PromptOptionEntryData("no", "No", true, null!, true),
            };
            screen.Show();
            screen.ShowPrompts(entry, options);
            _handler = Answer;
            screen.PromptWidget.OnPromptClicked.AddListener(_handler);
            SleepAnywhere.PauseClock(true);
            LockPlayer(true);
            IsOpen = true;
            _openedAt = Time.realtimeSinceStartup;
            SleepAnywhere.Log.LogInfo($"Asked: teleport back to {place} ({target.name})?");
        }

        /// <summary>Answers the open prompt. Public for the dev test driver.</summary>
        public static void Answer(bool yes) => Answer(new PromptOptionEntryData(yes ? "yes" : "no", yes ? "Yes" : "No", true, null!, !yes));

        private static void Answer(PromptOptionEntryData option)
        {
            if (!IsOpen) return;
            Close();
            bool yes = option.Data as string == "yes";
            SleepAnywhere.Log.LogInfo($"Return answer: {(yes ? "Yes" : "No")}.");
            if (yes && _target != null)
                SleepAnywhere.Instance.StartCoroutine(SleepAnywhere.MoveTo(_target, SleepAnywhere.ReturnPos, SleepAnywhere.ReturnDir));
        }

        internal static void Tick()
        {
            if (!IsOpen) return;
            // Escape / cancel means No, as in the game's own prompts.
            if (Time.realtimeSinceStartup - _openedAt > 0.3f && InputUtility.GetCancelInputDown(true)) Answer(false);
        }

        private static void Close()
        {
            IsOpen = false;
            var screen = SpeechScreen.Instance;
            if (screen != null)
            {
                if (_handler != null) screen.PromptWidget.OnPromptClicked.RemoveListener(_handler);
                screen.Hide(false);
            }
            _handler = null;
            SleepAnywhere.PauseClock(false);
            LockPlayer(false);
        }

        /// <summary>
        /// Holds the player in PlayerDirectorState, the state GameDirectorStateMachine uses for its own dialogue
        /// prompts (no walking, no interacting, no pickups), and returns to PlayerDefaultState afterwards.
        /// </summary>
        private static void LockPlayer(bool on)
        {
            try
            {
                if (!PlayerView.Exists || PlayerView.Instance.StateMachine == null) return;
                var machine = PlayerView.Instance.StateMachine;
                if (on) GotoPlayerState(machine, typeof(PlayerDirectorState));
                else if (machine.CurrentState is PlayerDirectorState) GotoPlayerState(machine, typeof(PlayerDefaultState));
            }
            catch (Exception e) { SleepAnywhere.Log.LogWarning($"Could not {(on ? "lock" : "unlock")} the player: {e.Message}"); }
        }

        private static void GotoPlayerState(StateMachine machine, Type state) =>
            typeof(StateMachine).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .First(m => m.Name == "GotoState" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                .MakeGenericMethod(state)
                .Invoke(machine, new object[] { Array.Empty<object>() });

        private static string SafeName(RoomAsset room)
        {
            try { var n = room.GetRoomName(false); if (!string.IsNullOrWhiteSpace(n)) return n; } catch { }
            return room.name.Replace("Room_Exterior_", "").Replace("Room_Interior_", "");
        }
    }
}
