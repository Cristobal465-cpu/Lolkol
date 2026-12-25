using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Nocturne;

public sealed class NocturneGuiHost : MonoBehaviour
{
    // Si nocturne_gui_chk.txt se queda en WARM-ENTER de alguno, ponlo en false.
    private const bool WarmIcons = true;
    private const bool WarmStyle = true;
    private const bool WarmMenuBg = true;

    private struct DrawEntry
    {
        public string Name;
        public Action Fn;
    }

    private DrawEntry[] _draw;
    private int[] _errs;
    private bool[] _seen;
    private float _bindNext;
    private bool _chkCleared;
    private readonly HashSet<string> _warmLogged = new HashSet<string>();

    // Sonda temporal
    private bool _evLogged;
    private bool _repLogged;

    private const float WarmDelay = 3f;
    private const float WarmGap = 0.05f;
    private const float SlowFrame = 0.033f;
    private const float StopWaiting = 10f;

    private float _warmAt = -1f;
    private float _warmNext;
    private bool _iconsDone;
    private bool _styleDone;
    private bool _bgDone;
    private bool _warmed;

    private void Awake()
    {
        useGUILayout = false;
        ChkClear();
        Chk("HOST-AWAKE");
    }

    private void ChkClear()
    {
        if (_chkCleared) return;
        _chkCleared = true;
        try
        {
            string path = Path.Combine(Paths.BepInExRootPath, "nocturne_gui_chk.txt");
            File.WriteAllText(path, string.Empty);
        }
        catch { }
    }

    private static void Chk(string msg)
    {
        try
        {
            string path = Path.Combine(Paths.BepInExRootPath, "nocturne_gui_chk.txt");
            File.AppendAllText(path, msg + Environment.NewLine);
        }
        catch { }
    }

    private void Update()
    {
        if (_warmed || NocturneGate.Tripped) return;
        if (_warmAt < 0f)
        {
            _warmAt = Time.unscaledTime + WarmDelay;
            return;
        }

        float now = Time.unscaledTime;
        if (now < _warmAt || now < _warmNext)
            return;
        if (Time.unscaledDeltaTime > SlowFrame && now < _warmAt + StopWaiting)
            return;

        _warmNext = now + WarmGap;

        if (WarmIcons && !_iconsDone)
        {
            if (SafeWarm("Icons", NocturneIcons.WarmStep)) return;
            _iconsDone = true;
        }
        if (WarmStyle && !_styleDone)
        {
            if (SafeWarm("Style", NocturneStyle.WarmStep)) return;
            _styleDone = true;
        }
        if (WarmMenuBg && !_bgDone)
        {
            if (SafeWarm("MenuBg", NocturneMenuBg.WarmStep)) return;
            _bgDone = true;
        }

        _warmed = true;
        Chk("WARM-ALL-DONE");
    }

    private bool SafeWarm(string name, Func<bool> step)
    {
        bool first = _warmLogged.Add(name);
        if (first) Chk($"WARM-ENTER {name}");
        try
        {
            bool more = step();
            if (first) Chk($"WARM-OK {name} more={more}");
            return more;
        }
        catch (Exception e)
        {
            Chk($"WARM-ERR {name}: {e.GetType().Name}: {e.Message}");
            NocturnePlugin.Logger.LogWarning($"[Warm] {name} failed: {e}");
            return false;
        }
    }

    private T SafeGet<T>(bool log) where T : Component
    {
        string typeName = typeof(T).Name;
        if (log) Chk($"GET-ENTER {typeName}");
        try
        {
            T comp = GetComponent<T>();
            if (log) Chk($"GET-OK {typeName} refNull={ReferenceEquals(comp, null)}");
            return comp;
        }
        catch (Exception e)
        {
            Chk($"GET-ERR {typeName}: {e.GetType().Name}: {e.Message}");
            NocturnePlugin.Logger.LogWarning($"[GUI] GetComponent<{typeName}> failed: {e}");
            return null;
        }
    }

    private static void SafeAdd(List<DrawEntry> order, string name, Func<Action> getter, bool log)
    {
        if (log) Chk($"ADD-ENTER {name}");
        try
        {
            Action fn = getter();
            if (fn != null)
                order.Add(new DrawEntry { Name = name, Fn = fn });
            if (log) Chk($"ADD-OK {name} has={fn != null}");
        }
        catch (Exception e)
        {
            Chk($"BIND-ERR {name}: {e.GetType().Name}: {e.Message}");
            NocturnePlugin.Logger.LogWarning($"[GUI] Bind {name} failed: {e}");
        }
    }

    private void Bind()
    {
        if (this == null || gameObject == null) return;
        if (_draw != null && Time.unscaledTime < _bindNext) return;

        bool firstBind = _draw == null;
        if (firstBind) Chk("BIND-ENTER");

        try
        {
            var menu = SafeGet<NocturneMenu>(firstBind);
            var tracers = SafeGet<NocturneTracers>(firstBind);
            var over = SafeGet<NocturneOverheadChat>(firstBind);
            var radar = SafeGet<NocturneRadar>(firstBind);
            var radial = SafeGet<NocturneRadial>(firstBind);
            var log = SafeGet<NocturneEventLog>(firstBind);
            var replay = SafeGet<NocturneReplay>(firstBind);
            var chat = SafeGet<NocturneChatWindow>(firstBind);
            var btn = SafeGet<NocturneMenuButton>(firstBind);

            if (firstBind) Chk("BIND-BEFORE-COMPLETE");
            bool complete = menu != null && tracers != null && over != null && radar != null
                && radial != null && log != null && replay != null && chat != null && btn != null;
            _bindNext = complete ? float.PositiveInfinity : Time.unscaledTime + 3f;

            var order = new List<DrawEntry>(16);
            if (firstBind) Chk($"BIND-BEFORE-ADD complete={complete}");
            SafeAdd(order, "ActiveHud.Drag", () => ActiveHud.Drag, firstBind);
            SafeAdd(order, "RangeRings.Draw", () => RangeRings.Draw, firstBind);
            if (menu != null) SafeAdd(order, "NocturneMenu.DrawGui", () => menu.DrawGui, firstBind);
            if (tracers != null) SafeAdd(order, "NocturneTracers.DrawGui", () => tracers.DrawGui, firstBind);
            SafeAdd(order, "ViperTimers.Draw", () => ViperTimers.Draw, firstBind);
            SafeAdd(order, "ActiveHud.Draw", () => ActiveHud.Draw, firstBind);
            if (over != null) SafeAdd(order, "NocturneOverheadChat.DrawGui", () => over.DrawGui, firstBind);
            if (radar != null) SafeAdd(order, "NocturneRadar.DrawGui", () => radar.DrawGui, firstBind);
            if (radial != null) SafeAdd(order, "NocturneRadial.DrawGui", () => radial.DrawGui, firstBind);
            if (log != null) SafeAdd(order, "NocturneEventLog.DrawGui", () => log.DrawGui, firstBind);
            if (replay != null) SafeAdd(order, "NocturneReplay.DrawGui", () => replay.DrawGui, firstBind);
            if (chat != null) SafeAdd(order, "NocturneChatWindow.DrawGui", () => chat.DrawGui, firstBind);
            SafeAdd(order, "NocturneToast.Draw", () => NocturneToast.Draw, firstBind);
            SafeAdd(order, "NotifyBell.Draw", () => NotifyBell.Draw, firstBind);
            if (btn != null) SafeAdd(order, "NocturneMenuButton.DrawGui", () => btn.DrawGui, firstBind);
            SafeAdd(order, "CompatAlert.Draw", () => CompatAlert.Draw, firstBind);

            if (firstBind) Chk($"BIND-BEFORE-TOARRAY count={order.Count}");
            DrawEntry[] next = order.ToArray();
            int[] errors = new int[next.Length];
            bool[] seen = new bool[next.Length];

            if (_draw != null && _errs != null && _seen != null)
            {
                for (int i = 0; i < next.Length; i++)
                {
                    for (int j = 0; j < _draw.Length; j++)
                    {
                        if (next[i].Fn == _draw[j].Fn)
                        {
                            errors[i] = _errs[j];
                            seen[i] = _seen[j];
                            break;
                        }
                    }
                }
            }

            if (firstBind) Chk("BIND-BEFORE-COMMIT");
            _draw = next;
            _errs = errors;
            _seen = seen;

            if (firstBind) Chk($"BIND-OK count={next.Length} complete={complete} menu={(menu != null)} btn={(btn != null)}");
        }
        catch (Exception e)
        {
            _bindNext = Time.unscaledTime + 3f;
            Chk($"BIND-FATAL: {e.GetType().Name}: {e.Message}");
            NocturnePlugin.Logger.LogWarning($"[GUI] Bind failed: {e}");
        }
    }

    public void OnGUI()
    {
        if (NocturneGate.Tripped || this == null || gameObject == null) return;

        Event ev = Event.current;
        if (ev == null) return;

        EventType et = ev.type;
        if (!_evLogged)
        {
            _evLogged = true;
            Chk($"FIRST-EV {et}");
        }

        if (et != EventType.Repaint && et != EventType.MouseDown && et != EventType.MouseUp
            && et != EventType.MouseDrag && et != EventType.ScrollWheel && et != EventType.KeyDown)
            return;

        Bind();
        if (_draw == null || _draw.Length == 0) return;

        Matrix4x4 m = GUI.matrix;
        Color c;
        try
        {
            NocturneStyle.BeginPass();
            c = NocturneStyle.Tint;
        }
        catch (Exception e)
        {
            Chk($"STYLE-BEGIN-ERR: {e.GetType().Name}: {e.Message}");
            return;
        }

        // Sonda temporal: comprueba si llegan eventos Repaint y si IMGUI dibuja
        if (et == EventType.Repaint)
        {
            try
            {
                if (!_repLogged)
                {
                    _repLogged = true;
                    bool btnCfg = NocturneConfig.MenuButton != null && NocturneConfig.MenuButton.Value;
                    Chk($"REPAINT skin={(GUI.skin != null)} label={(GUI.skin != null && GUI.skin.label != null)} " +
                        $"col={GUI.color} res={Screen.width}x{Screen.height} " +
                        $"btnCfg={btnCfg} hud={HudManager.InstanceExists} rebind={NocturneMenu.Rebinding} open={NocturneMenu.Opened}");
                }
                NocturneStyle.Tint = Ui.C(1f, 1f, 1f, 1f);
                NocturneStyle.Fill(Ui.R(40f, 40f, 180f, 80f), Ui.C(1f, 0f, 0f, 1f));
            }
            catch (Exception e)
            {
                Chk($"PROBE-ERR: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                NocturneStyle.Restore(c);
            }
        }

        for (int i = 0; i < _draw.Length; i++)
        {
            bool first = !_seen[i];
            if (first)
            {
                _seen[i] = true;
                Chk($"GUI-ENTER {_draw[i].Name}");
            }

            try
            {
                _draw[i].Fn();
                if (first) Chk($"GUI-OK {_draw[i].Name}");
            }
            catch (Exception e)
            {
                if (e.GetType().FullName == "UnityEngine.ExitGUIException")
                    throw;
                if (_errs[i] == 0) Chk($"GUI-ERR {_draw[i].Name}: {e.GetType().Name}: {e.Message}");
                int count = _errs[i];
                if (count < int.MaxValue)
                    count = ++_errs[i];
                if ((count & (count - 1)) == 0)
                    NocturnePlugin.Logger.LogWarning($"[GUI] {_draw[i].Name} failed ({count}): {e}");
            }
            finally
            {
                try
                {
                    GUI.matrix = m;
                    NocturneStyle.Lazy = false;
                    NocturneStyle.ClipH = -1f;
                    NocturneStyle.Flush();
                    NocturneStyle.Restore(c);
                    NocturneStyle.ResetMouse();
                }
                catch (Exception e)
                {
                    if (first) Chk($"FLUSH-ERR {_draw[i].Name}: {e.GetType().Name}: {e.Message}");
                }
            }
        }
    }
}
