using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using HarmonyLib;
using InnerNet;
using TMPro;
using UnityEngine;

namespace Nocturne;

public sealed class NocturneHud : MonoBehaviour
{
    private const float LobbyLifetime = 10f * 60f;
    private const float Refresh = 0.25f;

    internal static int CurrentFps = 60;
    internal static float Now;
    internal static int Steps;

    private int _frames;
    private float _accum;

    private static int _lobbyGameId = -1;
    private static float _lobbyStart = -1f;
    private static int _lastFpsApplied = int.MinValue;
    private static bool _vSyncApplied;

    private static bool IsMobile =>
        Application.isMobilePlatform
        || Application.platform == RuntimePlatform.Android
        || Application.platform == RuntimePlatform.IPhonePlayer;

    public void Update()
    {
        Now = Time.unscaledTime;
        _frames++;
        _accum += Ui.Max(Time.unscaledDeltaTime, 0f);
        if (_accum >= Refresh)
        {
            CurrentFps = Ui.Clamp(Ui.RoundToInt(_frames / Ui.Max(_accum, 0.0001f)), 1, 999);
            _frames = 0;
            _accum = 0f;
        }

        HudDiag.RunFrame();
    }

    public void FixedUpdate()
    {
        Steps++;
        HudDiag.RunTicks();
    }

    internal static void LogTrackerError(string msg) => HudDiag.LogTrackerErr(msg);

    private static class HudDiag
    {
        private struct Step
        {
            public string Name;
            public Action Fn;
        }

        private static bool _cleared;
        private static bool _skipLoaded;
        private static readonly HashSet<string> _skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static Step[] _frameSteps;
        private static bool[] _frameSeen;
        private static int[] _frameErrs;
        private static bool _frameInitErr;

        private static Step[] _tickSteps;
        private static bool[] _tickSeen;
        private static int[] _tickErrs;
        private static bool _tickInitErr;

        private static readonly HashSet<string> _trackerMarks = new HashSet<string>();
        private static bool _trackerErrLogged;

        private static string ChkPath => Path.Combine(Paths.BepInExRootPath, "nocturne_hud_chk.txt");
        private static string SkipPath => Path.Combine(Paths.BepInExRootPath, "nocturne_hud_skip.txt");

        internal static void EnsureReady()
        {
            if (!_cleared)
            {
                _cleared = true;
                try { File.WriteAllText(ChkPath, string.Empty); } catch { }
                Chk("HUD-INIT");
            }
            if (!_skipLoaded)
            {
                _skipLoaded = true;
                try
                {
                    if (File.Exists(SkipPath))
                    {
                        string[] lines = File.ReadAllLines(SkipPath);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string s = lines[i].Trim();
                            if (s.Length > 0 && !s.StartsWith("#"))
                                _skip.Add(s);
                        }
                        if (_skip.Count > 0)
                            Chk("SKIP-LOADED count=" + _skip.Count);
                    }
                }
                catch { }
            }
        }

        internal static void Chk(string msg)
        {
            try { File.AppendAllText(ChkPath, msg + Environment.NewLine); } catch { }
        }

        internal static void MarkTrackerOnce(string tag)
        {
            EnsureReady();
            if (_trackerMarks.Add(tag))
                Chk("TRACKER " + tag);
        }

        internal static void LogTrackerErr(string msg)
        {
            EnsureReady();
            if (_trackerErrLogged) return;
            _trackerErrLogged = true;
            Chk("TRACKER-ERR " + msg);
            NocturnePlugin.Logger.LogWarning("[PingTracker] " + msg);
        }

        private static void InitFrame()
        {
            if (_frameSteps != null) return;
            _frameSteps = new[]
            {
                new Step { Name = "MainThread.Drain", Fn = MainThread.Drain },
                new Step { Name = "Keys", Fn = Keys },
                new Step { Name = "NocturnePet.Tick", Fn = NocturnePet.Tick },
                new Step { Name = "QuickRejoin.Tick", Fn = QuickRejoin.Tick },
                new Step { Name = "ServerPicker.Tick", Fn = ServerPicker.Tick },
            };
            _frameSeen = new bool[_frameSteps.Length];
            _frameErrs = new int[_frameSteps.Length];
        }

        private static void InitTicks()
        {
            if (_tickSteps != null) return;
            _tickSteps = new[]
            {
                new Step { Name = "NocturneGate.Tick", Fn = NocturneGate.Tick },
                new Step { Name = "ModHandshake.Tick", Fn = ModHandshake.Tick },
                new Step { Name = "LockFps", Fn = LockFps },
                new Step { Name = "VisualAssist.TickHud", Fn = Patches.VisualAssist.TickHud },
                new Step { Name = "KillTick", Fn = KillTick },
                new Step { Name = "NocturneInvisible.Tick", Fn = NocturneInvisible.Tick },
                new Step { Name = "LobbyPhantom.Tick", Fn = LobbyPhantom.Tick },
                new Step { Name = "Corpses.Tick", Fn = Corpses.Tick },
                new Step { Name = "NocturneVentTp.AutoTick", Fn = NocturneVentTp.AutoTick },
                new Step { Name = "NocturneVentTp.EnforceVentMode", Fn = NocturneVentTp.EnforceVentMode },
                new Step { Name = "NocturneShield.Tick", Fn = NocturneShield.Tick },
                new Step { Name = "NocturneVentKick.Tick", Fn = NocturneVentKick.Tick },
                new Step { Name = "NocturneJail.Tick", Fn = NocturneJail.Tick },
                new Step { Name = "NocturneColorAll.Tick", Fn = NocturneColorAll.Tick },
                new Step { Name = "OutfitCycler.Tick", Fn = OutfitCycler.Tick },
                new Step { Name = "NocturneColorReservations.RetrySave", Fn = NocturneColorReservations.RetrySave },
                new Step { Name = "Platform.Tick", Fn = Platform.Tick },
                new Step { Name = "TaskDrain.Tick", Fn = TaskDrain.Tick },
                new Step { Name = "NocturneMeetingTools.Tick", Fn = NocturneMeetingTools.Tick },
                new Step { Name = "VoteSpam.Tick", Fn = VoteSpam.Tick },
                new Step { Name = "SmokeSpam.Tick", Fn = SmokeSpam.Tick },
                new Step { Name = "LobbyHistory.Tick", Fn = LobbyHistory.Tick },
                new Step { Name = "Dleks.Sync", Fn = Dleks.Sync },
                new Step { Name = "NocturneXmas.Tick", Fn = NocturneXmas.Tick },
                new Step { Name = "GhostStart.Tick", Fn = Patches.GhostStart.Tick },
                new Step { Name = "NocturneForceRoles.TickGhosts", Fn = NocturneForceRoles.TickGhosts },
                new Step { Name = "CooldownLock.Tick", Fn = CooldownLock.Tick },
                new Step { Name = "NocturneAnimations.Tick", Fn = NocturneAnimations.Tick },
                new Step { Name = "SyncGuard.Tick", Fn = SyncGuard.Tick },
                new Step { Name = "NocturneRemoteLife.Tick", Fn = NocturneRemoteLife.Tick },
            };
            _tickSeen = new bool[_tickSteps.Length];
            _tickErrs = new int[_tickSteps.Length];
        }

        internal static void RunFrame()
        {
            EnsureReady();
            try { InitFrame(); }
            catch (Exception e)
            {
                if (!_frameInitErr)
                {
                    _frameInitErr = true;
                    Chk($"FRAME-INIT-ERR: {e.GetType().Name}: {e.Message}");
                    NocturnePlugin.Logger.LogWarning($"[Update] InitFrame failed: {e}");
                }
                return;
            }
            RunList("Update", _frameSteps, _frameSeen, _frameErrs);
        }

        internal static void RunTicks()
        {
            EnsureReady();
            try { InitTicks(); }
            catch (Exception e)
            {
                if (!_tickInitErr)
                {
                    _tickInitErr = true;
                    Chk($"TICK-INIT-ERR: {e.GetType().Name}: {e.Message}");
                    NocturnePlugin.Logger.LogWarning($"[Tick] InitTicks failed: {e}");
                }
                return;
            }
            RunList("Tick", _tickSteps, _tickSeen, _tickErrs);
        }

        private static void RunList(string tag, Step[] steps, bool[] seen, int[] errs)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                string name = steps[i].Name;
                if (_skip.Contains(name))
                {
                    if (!seen[i])
                    {
                        seen[i] = true;
                        Chk($"SKIP   [{tag}] {name}");
                    }
                    continue;
                }

                bool first = !seen[i];
                if (first)
                {
                    seen[i] = true;
                    Chk($"ENTER  [{tag}] {name}");
                }

                try
                {
                    steps[i].Fn();
                    if (first) Chk($"OK     [{tag}] {name}");
                }
                catch (Exception e)
                {
                    if (first) Chk($"ERR    [{tag}] {name}: {e.GetType().Name}: {e.Message}");
                    int count = errs[i];
                    if (count < int.MaxValue)
                        count = ++errs[i];
                    if ((count & (count - 1)) == 0)
                        NocturnePlugin.Logger.LogWarning($"[{tag}] {name} failed ({count}): {e}");
                }
            }
        }
    }

    private static void Keys()
    {
        if (NocturneKeys.Down(NocturneConfig.CopyCodeKey))
            CopyLobbyCode();

        if (NocturneKeys.Down(NocturneConfig.EndMatchKey))
            TryEndMatch();

        if (!NocturneMenu.Rebinding)
        {
            if (NocturneKeys.Down(NocturneConfig.GodModeKey))
            {
                NocturneConfig.GodMode.Value = !NocturneConfig.GodMode.Value;
                NocturneToast.Push("God Mode", NocturneConfig.GodMode.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.PhantomKey))
                LobbyPhantom.Vanish();
            if (NocturneKeys.Down(NocturneConfig.CorpseKey))
                Corpses.Drop();
            if (NocturneKeys.Down(NocturneConfig.MirageKey))
            {
                NocturneConfig.LagComp.Value = !NocturneConfig.LagComp.Value;
                NocturneToast.Push(NocturneText.T("Мираж", "Mirage"), NocturneConfig.LagComp.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.MeetingRoamKey))
                NocturneToast.Push(NocturneText.T("Собрание", "Meeting"), NocturneMeetingRoam.Roam(), 2.5f, NocturneNotifyKind.Info);
            if (NocturneKeys.Down(NocturneConfig.VentKickSelectKey))
                NocturneVentKick.SelectAll();
            if (NocturneKeys.Down(NocturneConfig.VentKickKey))
                NocturneToast.Push(NocturneText.T("Вент кик", "Vent kick"), NocturneVentKick.KickSelected(), 2.4f, NocturneNotifyKind.Info);
            if (NocturneKeys.Down(NocturneConfig.SabotageKey))
                NocturneSabotage.All();
            if (NocturneKeys.Down(NocturneConfig.DoorsKey))
                NocturneDoors.CloseAll();
            if (NocturneKeys.Down(NocturneConfig.InvisibleKey))
            {
                NocturneConfig.Invisible.Value = !NocturneConfig.Invisible.Value;
                NocturneToast.Push(NocturneText.T("Невидимость", "Invisibility"), NocturneConfig.Invisible.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.NoClipKey))
            {
                NocturneConfig.VisualNoClip.Value = !NocturneConfig.VisualNoClip.Value;
                NocturneToast.Push(NocturneText.T("Ноклип", "No-clip"), NocturneConfig.VisualNoClip.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.ZoomKey))
            {
                NocturneConfig.VisualCameraZoom.Value = !NocturneConfig.VisualCameraZoom.Value;
                NocturneToast.Push(NocturneText.T("Зум", "Zoom"), NocturneConfig.VisualCameraZoom.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.EventConsoleKey))
            {
                NocturneConfig.EventConsole.Value = !NocturneConfig.EventConsole.Value;
                NocturneToast.Push(NocturneText.T("Консоль событий", "Event console"), NocturneConfig.EventConsole.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.ChatWindowKey))
                NocturneConfig.ChatWindow.Value = !NocturneConfig.ChatWindow.Value;
            if (NocturneKeys.Down(NocturneConfig.OpenChatKey))
                ToggleGameChat();
            if (NocturneKeys.Down(NocturneConfig.ChatSpamKey))
            {
                NocturneChatSender.Spamming = !NocturneChatSender.Spamming;
                NocturneToast.Push(NocturneText.T("Спам чата", "Chat spam"), NocturneChatSender.Spamming ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.GhostNowKey))
                NocturneToast.Push(NocturneText.T("Суицид", "Suicide"), Patches.GhostStart.Now(), 2.5f, NocturneNotifyKind.Warning);
            if (NocturneKeys.Down(NocturneConfig.VentTpKey))
            {
                string vr = NocturneVentTp.SendMarked();
                if (vr.Length > 0)
                    NocturneToast.Push(NocturneText.T("Вент-ТП", "Vent TP"), vr, 2.2f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.VentCycleKey))
                NocturneToast.Push(NocturneText.T("Люк", "Vent"), NocturneVentTp.CycleVent(1), 1.5f, NocturneNotifyKind.Info);
            if (NocturneKeys.Down(NocturneConfig.GhostKey))
            {
                NocturneConfig.GhostAfterStart.Value = !NocturneConfig.GhostAfterStart.Value;
                if (NocturneConfig.GhostAfterStart.Value)
                    NocturneConfig.GameMaster.Value = false;
                NocturneToast.Push(NocturneText.T("Призрак после старта", "Ghost after start"), NocturneConfig.GhostAfterStart.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.SeeGhostsKey))
            {
                NocturneConfig.SeeGhosts.Value = !NocturneConfig.SeeGhosts.Value;
                NocturneToast.Push(NocturneText.T("Видеть призраков", "See ghosts"), NocturneConfig.SeeGhosts.Value ? NocturneText.T("Вкл", "On") : NocturneText.T("Выкл", "Off"), 1.5f, NocturneNotifyKind.Info);
            }
            if (NocturneKeys.Down(NocturneConfig.SpawnLobbyKey))
                NocturneToast.Push(NocturneText.T("Лобби", "Lobby"), NocturneLobbyTools.CreateLobby(), 2.5f, NocturneNotifyKind.Success);
            if (NocturneKeys.Down(NocturneConfig.DespawnLobbyKey))
                NocturneToast.Push(NocturneText.T("Лобби", "Lobby"), NocturneLobbyTools.DestroyLobby(), 2.5f, NocturneNotifyKind.Warning);
            if (NocturneKeys.Down(NocturneConfig.LeaveLobbyKey))
                NocturneLobbyTools.RequestLeave();
            if (NocturneKeys.Down(NocturneConfig.QuickExitKey))
                QuickRejoin.Leave();
            if (NocturneKeys.Down(NocturneConfig.ReconnectKey))
                QuickRejoin.Reconnect();
            if (NocturneKeys.Down(NocturneConfig.RejoinLastKey))
                QuickRejoin.Back();

            if (NocturneKeys.Down(NocturneConfig.FunEggKey))
                FunKey(NocturneLobbyPranks.MassMorphToEgg());
            if (NocturneKeys.Down(NocturneConfig.FunMorphKey))
                FunKey(NocturneLobbyPranks.MorphAllIntoSelected());
            if (NocturneKeys.Down(NocturneConfig.FunRainbowKey))
                FunKey(NocturneLobbyPranks.ToggleRainbow());
            if (NocturneKeys.Down(NocturneConfig.FunSkinCycleKey))
                FunKey(NocturneLobbyPranks.ToggleSkinCycle());
            if (NocturneKeys.Down(NocturneConfig.FunBeatKey))
                FunKey(NocturneLobbyPranks.ToggleSync());
            if (NocturneKeys.Down(NocturneConfig.FunSizeKey))
                FunKey(NocturneLobbyPranks.CycleScale());
            if (NocturneKeys.Down(NocturneConfig.FunMotionKey))
                FunKey(NocturneLobbyPranks.CycleSpin());
            if (NocturneKeys.Down(NocturneConfig.FunAnimKey))
                FunKey(NocturneLobbyPranks.CycleAnim());
            if (NocturneKeys.Down(NocturneConfig.FunResetKey))
                FunKey(NocturneLobbyPranks.ResetAppearance());
        }

        if (!NocturneMenu.Rebinding && MeetingHud.Instance != null)
        {
            if (NocturneKeys.Down(NocturneConfig.CloseVotingKey))
                NocturneToast.Push(NocturneText.T("Голосование", "Voting"), NocturneMeetingTools.CloseVoting(), 2f, NocturneNotifyKind.Info);
            if (NocturneKeys.Down(NocturneConfig.CloseMeetingKey))
                NocturneToast.Push(NocturneText.T("Собрание", "Meeting"), NocturneMeetingTools.CloseMeeting(), 2f, NocturneNotifyKind.Info);
        }
    }

    private static void LockFps()
    {
        if (NocturneConfig.FpsLock30 == null || NocturneConfig.FpsCap == null)
            return;

        int fps = NocturneConfig.FpsLock30.Value ? 30 : (NocturneConfig.FpsCap.Value >= 300 ? -1 : NocturneConfig.FpsCap.Value);

        if (!IsMobile)
        {
            try
            {
                if (QualitySettings.vSyncCount != 0 || QualitySettings.maxQueuedFrames != 2)
                {
                    QualitySettings.vSyncCount = 0;
                    QualitySettings.maxQueuedFrames = 2;
                }
            }
            catch { }
        }
        else if (!_vSyncApplied)
        {
            _vSyncApplied = true;
            try
            {
                if (QualitySettings.vSyncCount != 0)
                    QualitySettings.vSyncCount = 0;
            }
            catch { }
        }

        if (_lastFpsApplied != fps || Application.targetFrameRate != fps)
        {
            try
            {
                Application.targetFrameRate = fps;
                _lastFpsApplied = fps;
            }
            catch (Exception e)
            {
                _lastFpsApplied = fps;
                NocturnePlugin.Logger.LogWarning($"[NocturneHud] targetFrameRate failed: {e.Message}");
            }
        }
    }

    private static void KillTick()
    {
        if (NocturneConfig.KillTimers != null && NocturneConfig.KillTimers.Value && ShipStatus.Instance != null && MeetingHud.Instance == null)
            Patches.KillTimers.Tick(Time.fixedDeltaTime);
    }

    private static void TryEndMatch()
    {
        if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost)
            return;
        if (ShipStatus.Instance == null || LobbyBehaviour.Instance != null || GameManager.Instance == null)
            return;
        GameOverReason reason = GameManager.Instance.IsHideAndSeek()
            ? GameOverReason.HideAndSeek_CrewmatesByTimer
            : GameOverReason.CrewmatesByTask;
            GameManager.Instance.RpcEndGame(reason, false);
    }

    private static void FunKey(string msg) => NocturneToast.Push(NocturneText.T("Фан", "Fun"), msg, 2.5f, NocturneNotifyKind.Info);

    private static string _lastTracker;
    private static int _apId;
    private static Vector3 _apEdge;

    private static void LowerTracker(PingTracker tracker)
    {
        AspectPosition ap = tracker.GetComponent<AspectPosition>();
        if (ap == null)
            return;
        int id = ap.GetInstanceID();
        if (id != _apId)
        {
            _apId = id;
            _apEdge = ap.DistanceFromEdge;
        }
        Vector3 want = _apEdge;
        want.y = _apEdge.y * 0.75f;
        want.x = _apEdge.x + 0.13f;
        if ((ap.DistanceFromEdge - want).sqrMagnitude > 1e-6f)
        {
            ap.DistanceFromEdge = want;
            ap.AdjustPosition();
        }
    }

    private static int _trackerStep = int.MinValue;
    private static PingTracker _trackerSeen;
    private static int _shadeId;
    private static bool _shadeOn;

    private static void Shade(TMP_Text t)
    {
        if (t == null || IsMobile || NocturneConfig.TrackerShade == null)
            return;

        bool want = NocturneConfig.TrackerShade.Value && !NocturneConfig.Vanilla;
        int id = t.GetInstanceID();
        bool fresh = id != _shadeId;
        if (!fresh && want == _shadeOn)
            return;

        _shadeId = id;
        _shadeOn = want;
        if (fresh && !want)
            return;

        try
        {
            Material m = t.fontMaterial;
            bool has = m != null && m.HasProperty("_UnderlayColor");
            if (has)
            {
                if (want)
                {
                    m.SetColor("_UnderlayColor", Ui.C(0f, 0f, 0f, 0.8f));
                    m.SetFloat("_UnderlayOffsetX", 0.35f);
                    m.SetFloat("_UnderlayOffsetY", -0.35f);
                    m.SetFloat("_UnderlayDilate", 0.15f);
                    m.SetFloat("_UnderlaySoftness", 0.55f);
                    m.EnableKeyword("UNDERLAY_ON");
                }
                else
                    m.DisableKeyword("UNDERLAY_ON");

                t.fontMaterial = m;
                t.UpdateMeshPadding();
            }
        }
        catch (Exception e)
        {
            HudDiag.LogTrackerErr("Shade failed: " + e.GetType().Name + ": " + e.Message);
        }
    }

    internal static void RenderTracker(PingTracker tracker)
    {
        if (tracker == null || tracker.text == null)
            return;

        int step = (int)(Time.unscaledTime * GradSpeed);
        if (step == _trackerStep && ReferenceEquals(tracker, _trackerSeen))
            return;

        _trackerStep = step;
        _trackerSeen = tracker;

        HudDiag.MarkTrackerOnce("ENTER LowerTracker");
        LowerTracker(tracker);
        HudDiag.MarkTrackerOnce("ENTER Shade");
        Shade(tracker.text);

        int ping = 0;
        if (AmongUsClient.Instance != null)
            ping = AmongUsClient.Instance.Ping;

        HudDiag.MarkTrackerOnce("ENTER BuildLine");
        string text = BuildLine(ping);

        if (text == _lastTracker)
            return;
        _lastTracker = text;

        TMP_Text t = tracker.text;
        t.richText = true;
        t.enableWordWrapping = false;
        t.alignment = TextAlignmentOptions.Center;
        t.lineSpacing = -6f;
        t.overflowMode = TextOverflowModes.Overflow;
        t.text = text;
        HudDiag.MarkTrackerOnce("OK");
    }

    private const int GradSteps = 32;
    private const float GradSpeed = 12f;

    private const string Brand = "NocturneMenu";

    private static readonly string[] _hot = new string[GradSteps];
    private static readonly string[] _dim = new string[GradSteps];
    private static readonly string[] _brand = new string[GradSteps];
    private static readonly string[] _ver = new string[GradSteps];
    private static readonly string[] _by = new string[GradSteps];
    private static readonly string[] _ping = new string[GradSteps];
    private static readonly string[] _ms = new string[GradSteps];
    private static readonly string[] _fps = new string[GradSteps];
    private static readonly string[] _lob = new string[GradSteps];
    private static readonly string[] _hostLbl = new string[GradSteps];
    private static string _gradLob;
    private static readonly List<string> _segs = new List<string>(5);
    private static Color _gradKey;
    private static bool _gradReady;

    private static int Wrap(int i) => (i % GradSteps + GradSteps) % GradSteps;

    internal static string Title()
    {
        Gradient();
        return _brand[Wrap((int)(Time.unscaledTime * GradSpeed))];
    }

    internal static string StampLine()
    {
        Gradient();
        int i = Wrap((int)(Time.unscaledTime * GradSpeed));
        return "<b>" + _brand[i] + "</b> " + _ver[i] + " " + _by[i];
    }

    private static string Tint(StringBuilder sb, string text, int p, int at, bool hot)
    {
        string[] src = hot ? _hot : _dim;
        sb.Clear();
        for (int c = 0; c < text.Length; c++)
            sb.Append("<color=#").Append(src[Wrap(p - (at + c))]).Append('>').Append(text[c]).Append("</color>");
        return sb.ToString();
    }

    private static void Gradient()
    {
        Color a = NocturneStyle.Current.Accent;
        string lob = NocturneText.T("Лобби:", "Lobby:");
        if (_gradReady && a == _gradKey && lob == _gradLob)
            return;

        _gradKey = a;
        _gradLob = lob;
        _gradReady = true;
        Color.RGBToHSV(a, out float h, out float s, out float v);

        s = Ui.Max(s, 0.72f);
        v = Ui.Max(v, 0.88f);

        for (int i = 0; i < GradSteps; i++)
        {
            float t = i / (float)GradSteps;
            float w = 0.5f + 0.5f * Ui.Sin(t * Mathf.PI * 2f);
            float spark = w * w * w * w * w * w;
            float deep = Ui.Pow(1f - w, 3f);

            float hh = Ui.Repeat(h + Ui.Lerp(-0.06f, 0.06f, w), 1f);
            float ss = Ui.Clamp01(Ui.Lerp(Ui.Lerp(s, 1f, deep * 0.35f), s * 0.5f, spark));
            float vv = Ui.Clamp01(Ui.Lerp(Ui.Lerp(v, v * 0.78f, deep), 1f, spark));

            _hot[i] = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(hh, ss, vv));
            _dim[i] = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(hh, Ui.Clamp01(ss * 0.94f), Ui.Clamp01(vv * 0.58f)));
        }

        var sb = new StringBuilder(64);
        for (int p = 0; p < GradSteps; p++)
        {
            _brand[p] = Tint(sb, Brand, p, 0, true);
            _ver[p] = Tint(sb, "v" + NocturnePlugin.PluginVersion, p, 13, false);
            _by[p] = Tint(sb, "by Kawasaki", p, 20, false);
            _ping[p] = Tint(sb, "PING", p, 35, false);
            _ms[p] = Tint(sb, "ms", p, 43, false);
            _fps[p] = Tint(sb, "FPS", p, 49, false);
            _lob[p] = Tint(sb, lob, p, 58, false);
            _hostLbl[p] = Tint(sb, NocturneText.T("Хост:", "Host:"), p, 68, false);
        }
    }

    private static string BuildLine(int ping)
    {
        const string Div = " <color=#FFFFFF>•</color> ";
        Gradient();

        int p = (int)(Time.unscaledTime * GradSpeed);
        _segs.Clear();

        int i = Wrap(p);

        _segs.Add($"<b>{_brand[i]}</b> {_ver[i]} {_by[i]}");
        _segs.Add($"{_ping[i]} <mspace=0.56em><b><color=#FFFFFF>{ping,3}</color></b></mspace> {_ms[i]}");

        if (NocturneConfig.ShowFps != null && NocturneConfig.ShowFps.Value)
            _segs.Add($"{_fps[i]} <mspace=0.56em><b><color=#FFFFFF>{CurrentFps,3}</color></b></mspace>");

        if (NocturneConfig.ShowLobbyTimer != null && NocturneConfig.ShowLobbyTimer.Value && TryLobbyTimer(out int remaining))
        {
            string value = $"{remaining / 60}:{remaining % 60:00}";
            _segs.Add($"{_lob[i]} <mspace=0.56em><b><color=#FFFFFF>{value}</color></b></mspace>");
        }

        if (NocturneConfig.ShowHostLine != null && NocturneConfig.ShowHostLine.Value && ShipStatus.Instance != null && LobbyBehaviour.Instance == null)
        {
            string host = HostName();
            if (host.Length > 0)
                _segs.Add($"{_hostLbl[i]} <color=#{_hot[Wrap(p - 63)]}>{host}</color>");
        }

        return "<size=74%>" + string.Join(Div, _segs) + "</size>";
    }

    private static void ToggleGameChat()
    {
        HudManager hud = HudManager.Instance;
        ChatController chat = hud != null ? hud.Chat : null;
        if (chat == null)
            return;
        if (chat.IsOpenOrOpening)
            chat.Close();
        else
        {
            chat.gameObject.SetActive(true);
            chat.SetVisible(true);
            chat.Toggle();
        }
    }

    private static string _hostC = string.Empty;
    private static float _hostAt = -99f;

    private static string HostName()
    {
        float now = Time.unscaledTime;
        if (now - _hostAt < 1f)
            return _hostC;
        _hostAt = now;

        InnerNetClient net = AmongUsClient.Instance;
        if (net == null)
            return _hostC = string.Empty;
        ClientData host = net.GetHost();
        string raw = host != null ? host.PlayerName : null;
        if (string.IsNullOrWhiteSpace(raw) && host != null && host.Character != null && host.Character.Data != null)
            raw = host.Character.Data.PlayerName;
        if (string.IsNullOrWhiteSpace(raw))
            return _hostC = string.Empty;

        string clean = NocturneNameColor.Strip(raw).Trim();
        if (clean.Length > 16)
            clean = clean.Substring(0, 15) + "…";
        return _hostC = net.AmHost ? clean + NocturneText.T(" (Вы)", " (You)") : clean;
    }

    private static bool TryLobbyTimer(out int remaining)
    {
        remaining = 0;
        if (LobbyBehaviour.Instance == null || AmongUsClient.Instance == null)
        {
            _lobbyStart = -1f;
            _lobbyGameId = -1;
            return false;
        }

        if (LobbyTimerExtension.TryRemaining(out remaining)) return true;

        int gid = AmongUsClient.Instance.GameId;
        if (_lobbyStart < 0f || gid != _lobbyGameId)
        {
            _lobbyGameId = gid;
            _lobbyStart = Time.realtimeSinceStartup;
        }

        remaining = Ui.Max(0, Ui.CeilToInt(LobbyLifetime - (Time.realtimeSinceStartup - _lobbyStart)));
        return true;
    }

    private static void CopyLobbyCode()
    {
        if (AmongUsClient.Instance == null)
            return;
        int id = AmongUsClient.Instance.GameId;
        string code = GameCode.IntToGameName(id);
        if (string.IsNullOrEmpty(code))
        {
            NocturneToast.Push(NocturneText.T("Код лобби недоступен", "Lobby code unavailable"));
            return;
        }

        GUIUtility.systemCopyBuffer = code;
        NocturneToast.Push(NocturneText.T($"Код скопирован: <b>{code}</b>", $"Code copied: <b>{code}</b>"));
    }
}

[HarmonyPatch(typeof(PingTracker), nameof(PingTracker.Update))]
internal static class NocturnePingTrackerPatch
{
    private static bool _errLogged;

    public static bool Prefix(PingTracker __instance)
    {
        if (__instance == null)
            return true;
        try
        {
            NocturneHud.RenderTracker(__instance);
            return false;
        }
        catch (Exception e)
        {
            if (!_errLogged)
            {
                _errLogged = true;
                NocturneHud.LogTrackerError(e.GetType().Name + ": " + e.Message);
            }
            return true;
        }
    }
}
