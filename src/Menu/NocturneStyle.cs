using System.Collections.Generic;
using UnityEngine;

namespace Nocturne;

internal sealed class NocturnePalette
{
    internal NocturnePalette(string id, string name, Color window, Color panel, Color accent, Color accentSoft,
        Color button, Color buttonHover, Color text, Color muted, Color accent2)
    {
        Id = id;
        Name = name;
        Window = window;
        Panel = panel;
        Accent = accent;
        Accent2 = accent2;
        AccentSoft = accentSoft;
        Button = button;
        ButtonHover = buttonHover;
        Text = text;
        Muted = muted;
    }

    internal string Id { get; }
    internal string Name { get; }
    internal Color Window { get; }
    internal Color Panel { get; }
    internal Color Accent { get; }
    internal Color Accent2 { get; }
    internal Color AccentSoft { get; }
    internal Color Button { get; }
    internal Color ButtonHover { get; }
    internal Color Text { get; }
    internal Color Muted { get; }
}

internal static class NocturneStyle
{
    private struct CornerSet
    {
        public GUIStyle TL;
        public GUIStyle TR;
        public GUIStyle BL;
        public GUIStyle BR;
    }

    private static Color Soft(Color a) => Ui.C(a.r * 0.34f, a.g * 0.34f, a.b * 0.34f, 1f);

    internal static Color Shift(Color a)
    {
        PlayerGfx.Hsv(a, out float h, out float s, out float v);
        return PlayerGfx.FromHsv(h < 0.5f ? h - 0.065f : h + 0.06f, s, v);
    }

    private static NocturnePalette Theme(string name, Color accent) =>
        new NocturnePalette(name.ToLowerInvariant(), name, Rgb(13, 13, 13), Rgb(21, 21, 21), accent, Soft(accent),
            Rgb(31, 31, 31), Rgb(46, 46, 46), Rgb(237, 237, 236), Rgb(143, 143, 141), Shift(accent));

    private static readonly NocturnePalette[] Themes =
    {
        Theme("Orange", Rgb(255, 143, 36)),
        Theme("Amber", Rgb(255, 176, 40)),
        Theme("Gold", Rgb(240, 205, 60)),
        Theme("Yellow", Rgb(235, 225, 72)),
        Theme("Lime", Rgb(178, 222, 60)),
        Theme("Green", Rgb(74, 201, 110)),
        Theme("Emerald", Rgb(45, 208, 140)),
        Theme("Mint", Rgb(120, 232, 182)),
        Theme("Teal", Rgb(40, 200, 182)),
        Theme("Cyan", Rgb(44, 206, 200)),
        Theme("Aqua", Rgb(60, 220, 236)),
        Theme("Sky", Rgb(82, 182, 255)),
        Theme("Blue", Rgb(74, 150, 255)),
        Theme("Indigo", Rgb(104, 98, 255)),
        Theme("Violet", Rgb(160, 110, 255)),
        Theme("Purple", Rgb(192, 100, 255)),
        Theme("Magenta", Rgb(236, 82, 232)),
        Theme("Pink", Rgb(255, 94, 168)),
        Theme("Rose", Rgb(255, 112, 142)),
        Theme("Red", Rgb(242, 32, 38)),
        Theme("Crimson", Rgb(226, 46, 82)),
        Theme("Coral", Rgb(255, 120, 92)),
        Theme("Slate", Rgb(122, 152, 208)),
        Theme("Silver", Rgb(212, 216, 224)),
    };

    private static Texture2D _white;
    private static GUIStyle _fill;
    private static GUIStyle _texStyle;
    private static readonly Dictionary<int, Texture2D> RoundedTex = new Dictionary<int, Texture2D>();
    private static readonly Dictionary<int, GUIStyle> RoundedStyles = new Dictionary<int, GUIStyle>();
    private static readonly Dictionary<int, CornerSet> FillCorners = new Dictionary<int, CornerSet>();
    private static readonly Dictionary<int, CornerSet> StrokeCorners = new Dictionary<int, CornerSet>();

    private static bool _roLeft = true;
    private static bool _roRight = true;
    private static bool _roTop = true;
    private static bool _roBottom = true;

    internal static int ThemeCount => Themes.Length;
    internal static NocturnePalette ThemeAt(int i) => Themes[Ui.Clamp(i, 0, Themes.Length - 1)];

    private static NocturnePalette _custom;
    private static float _customH = -1f, _customS = -1f, _customV = -1f;

    private static NocturnePalette _wall;
    private static Color _wallKey;

    private static NocturnePalette _resolved;
    private static int _resolvedPass = -1;

    internal static NocturnePalette Current
    {
        get
        {
            if (_resolved != null && _pass == _resolvedPass)
                return _resolved;

            _resolvedPass = _pass;
            _resolved = Resolve();
            return _resolved;
        }
    }

    private static NocturnePalette Resolve()
    {
        if (NocturneConfig.AccentFromBg.Value && NocturneMenuBg.Tone(out Color tone))
        {
            if (_wall == null || !Ui.Same(tone, _wallKey))
            {
                _wallKey = tone;
                _wall = Theme("Picture", tone);
            }
            return _wall;
        }

        if (!NocturneConfig.AccentCustom.Value)
            return ThemeAt(NocturneConfig.ThemeIndex.Value);

        float h = Ui.Clamp01(NocturneConfig.AccentHue.Value);
        float s = Ui.Clamp01(NocturneConfig.AccentSat.Value);
        float v = Ui.Clamp(NocturneConfig.AccentVal.Value, 0.35f, 1f);

        if (_custom == null || h != _customH || s != _customS || v != _customV)
        {
            _customH = h;
            _customS = s;
            _customV = v;
            _custom = Theme("Custom", Color.HSVToRGB(h, s, v));
        }
        return _custom;
    }

    private static Texture2D _hueBar;

    internal static Texture2D HueBar
    {
        get
        {
            if (_hueBar != null)
                return _hueBar;

            _hueBar = new Texture2D(256, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int i = 0; i < 256; i++)
                _hueBar.SetPixel(i, 0, Color.HSVToRGB(i / 255f, 0.62f, 0.98f));
            _hueBar.Apply();
            return _hueBar;
        }
    }

    private static GUIStyle _hueStyle;

    internal static void DrawHueBar(Rect r)
    {
        if (Off(r))
            return;
        if (_hueStyle == null)
        {
            _hueStyle = new GUIStyle();
            _hueStyle.normal.background = HueBar;
        }

        Color prev = _tint;
        Use(Ui.C(1f, 1f, 1f, prev.a));
        GUI.Box(r, Blank, _hueStyle);
        Done(prev);
    }

    internal static Texture2D White
    {
        get
        {
            if (_white == null)
                _white = Solid(Ui.White);
            return _white;
        }
    }

    internal static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static GUIStyle EnsureFill()
    {
        if (_fill == null)
        {
            _fill = new GUIStyle();
            _fill.normal.background = White;
        }
        return _fill;
    }

    internal static void ClampWindow(ref Rect win, float sw, float sh, float minW, float minH)
    {
        win.m_Width = Ui.Clamp(win.m_Width, minW, sw);
        win.m_Height = Ui.Clamp(win.m_Height, minH, sh);
        win.m_XMin = Ui.Clamp(win.m_XMin, 0f, sw - win.m_Width);
        win.m_YMin = Ui.Clamp(win.m_YMin, 0f, sh - win.m_Height);
    }

    internal static bool Painting = true;
    private static GUIContent _blank;

    internal static GUIContent Blank => _blank ??= GUIContent.none;

    internal static float ClipH = -1f;
    private const float ClipPad = 40f;

    internal static bool Off(Rect r) =>
        ClipH >= 0f && (r.m_YMin + r.m_Height < -ClipPad || r.m_YMin > ClipH + ClipPad);

    internal static Event Ev;

    private static Vector2 _mouse = Ui.V(-1f, -1f);
    private static Vector2 _rootMouse = Ui.V(-1f, -1f);

    internal static Vector2 Mouse => _mouse;

    internal static void Sync()
    {
        if (Ev != null)
            _mouse = Ev.mousePosition;
    }

    internal static void ResetMouse() => _mouse = _rootMouse;

    private static Color _tint = Ui.White;
    private static Color _applied = Ui.White;

    internal static bool Lazy;

    internal static Color Tint
    {
        get => _tint;
        set
        {
            _tint = value;
            _applied = value;
            GUI.color = value;
        }
    }

    internal static void Use(Color c)
    {
        if (!Lazy)
        {
            Tint = c;
            return;
        }
        if (!Ui.Same(_applied, c))
        {
            _applied = c;
            GUI.color = c;
        }
    }

    internal static void Done(Color prev)
    {
        if (!Lazy)
            Tint = prev;
    }

    internal static void Flush()
    {
        if (!Ui.Same(_applied, _tint))
        {
            _applied = _tint;
            GUI.color = _tint;
        }
    }

    internal static void Restore(Color c)
    {
        if (_tint.r != c.r || _tint.g != c.g || _tint.b != c.b || _tint.a != c.a)
            Tint = c;
    }

    internal static bool Is(EventType t) => EvType == t && Ev != null && Ev.type == t;

    internal static EventType EvType = EventType.Repaint;
    internal static float Now;
    internal static float Dt;

    private static int _pass;

    internal static int Pass => _pass;

    internal static void BeginPass()
    {
        _pass++;
        Now = Time.unscaledTime;
        Dt = Ui.Min(Time.unscaledDeltaTime, 0.05f);
        NocturneText.Refresh();

        _tint = GUI.color;
        _applied = _tint;

        Event e = Event.current;
        Ev = e;
        if (e == null)
        {
            EvType = EventType.Repaint;
            Painting = true;
            _mouse = Ui.V(-1f, -1f);
            _rootMouse = _mouse;
            return;
        }
        EvType = e.type;
        Painting = EvType == EventType.Repaint;
        _mouse = e.mousePosition;
        _rootMouse = _mouse;
    }

    internal static void Fill(Rect r, Color c)
    {
        if (!Painting)
            return;
        if (Off(r))
            return;

        Color prev = _tint;
        if (c.a * prev.a < 0.004f)
            return;
        Use(Ui.C(c.r, c.g, c.b, c.a * prev.a));
        GUI.Box(r, Blank, EnsureFill());
        Done(prev);
    }

    internal static void FillRaw(Rect r)
    {
        Flush();
        GUI.Box(r, Blank, EnsureFill());
    }

    internal static bool Lite;

    internal static void FillRounded(Rect r, Color c, int radius)
    {
        if (!Painting) return;
        if (Lite)
        {
            Fill(r, c);
            return;
        }
        if (Off(r)) return;
        float w = r.m_Width;
        float h = r.m_Height;
        if (w <= 0f || h <= 0f) return;

        Color prev = _tint;
        if (c.a * prev.a < 0.004f) return;

        int rad = Ui.Clamp(radius, 0, 40);
        int maxRad = Ui.FloorToInt(Ui.Min(w, h) * 0.5f);
        if (rad > maxRad) rad = maxRad;
        if (rad < 2)
        {
            Fill(r, c);
            return;
        }

        CornerSet cs = GetFillCorners(rad);
        GUIStyle fill = EnsureFill();
        float x = r.m_XMin;
        float y = r.m_YMin;
        float rf = rad;
        float innerW = w - rf * 2f;
        float innerH = h - rf * 2f;

        Use(Ui.C(c.r, c.g, c.b, c.a * prev.a));
        GUI.Box(Ui.R(x, y, rf, rf), Blank, cs.TL);
        GUI.Box(Ui.R(x + w - rf, y, rf, rf), Blank, cs.TR);
        GUI.Box(Ui.R(x, y + h - rf, rf, rf), Blank, cs.BL);
        GUI.Box(Ui.R(x + w - rf, y + h - rf, rf, rf), Blank, cs.BR);
        if (innerW > 0f)
        {
            GUI.Box(Ui.R(x + rf, y, innerW, rf), Blank, fill);
            GUI.Box(Ui.R(x + rf, y + h - rf, innerW, rf), Blank, fill);
        }
        if (innerH > 0f)
            GUI.Box(Ui.R(x, y + rf, w, innerH), Blank, fill);
        Done(prev);
    }

    private static readonly int[] WarmRadii = { 16, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
    private static int _warmAt;

    internal static bool WarmStep()
    {
        while (_warmAt < WarmRadii.Length)
        {
            int r = Ui.Clamp(WarmRadii[_warmAt], 2, 40);
            _warmAt++;
            if (FillCorners.ContainsKey(r)) continue;
            GetFillCorners(r);
            return true;
        }
        return false;
    }

    private static CornerSet GetFillCorners(int radius)
    {
        if (FillCorners.TryGetValue(radius, out CornerSet cs)
            && cs.TL != null && cs.TR != null && cs.BL != null && cs.BR != null)
            return cs;

        cs = new CornerSet
        {
            TL = BuildCornerStyle(radius, 0, false, false, true),
            TR = BuildCornerStyle(radius, 0, false, true, true),
            BL = BuildCornerStyle(radius, 0, false, false, false),
            BR = BuildCornerStyle(radius, 0, false, true, false),
        };
        FillCorners[radius] = cs;
        return cs;
    }

    private static CornerSet GetStrokeCorners(int radius, int thickness)
    {
        int key = radius * 16 + thickness;
        if (StrokeCorners.TryGetValue(key, out CornerSet cs)
            && cs.TL != null && cs.TR != null && cs.BL != null && cs.BR != null)
            return cs;

        cs = new CornerSet
        {
            TL = BuildCornerStyle(radius, thickness, true, false, true),
            TR = BuildCornerStyle(radius, thickness, true, true, true),
            BL = BuildCornerStyle(radius, thickness, true, false, false),
            BR = BuildCornerStyle(radius, thickness, true, true, false),
        };
        StrokeCorners[key] = cs;
        return cs;
    }

    private static GUIStyle BuildCornerStyle(int radius, int thickness, bool stroke, bool right, bool top)
    {
        var t = new Texture2D(radius, radius, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var px = new Color32[radius * radius];
        float cx = right ? 0f : radius;
        float cy = top ? 0f : radius;
        float midR = radius - thickness * 0.5f;
        float halfW = thickness * 0.5f;

        for (int y = 0; y < radius; y++)
        {
            float dy = y + 0.5f - cy;
            float dy2 = dy * dy;
            for (int x = 0; x < radius; x++)
            {
                float dx = x + 0.5f - cx;
                float dist = Ui.Sqrt(dx * dx + dy2);
                float a = stroke
                    ? Ui.Clamp01(halfW + 0.5f - Ui.Abs(dist - midR))
                    : Ui.Clamp01(radius - dist + 0.5f);
                px[y * radius + x] = new Color32(255, 255, 255, (byte)Ui.RoundToInt(a * 255f));
            }
        }

        t.SetPixels32(px);
        t.Apply();

        var s = new GUIStyle();
        s.normal.background = t;
        return s;
    }

    internal static GUIStyle RoundedStyle(int radius)
    {
        radius = Ui.Clamp(radius, 2, 40);
        if (RoundedStyles.TryGetValue(radius, out GUIStyle s) && s != null)
            return s;

        s = new GUIStyle();
        s.normal.background = RoundedTexture(radius);
        RoundedStyles[radius] = s;
        return s;
    }

    private static Texture2D RoundedTexture(int radius)
    {
        if (RoundedTex.TryGetValue(radius, out Texture2D t) && t != null)
            return t;

        int size = radius * 2 + 2;
        t = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float sx = x + 0.5f;
                float sy = y + 0.5f;
                float dx = sx < radius ? radius - sx : (sx > size - radius ? sx - (size - radius) : 0f);
                float dy = sy < radius ? radius - sy : (sy > size - radius ? sy - (size - radius) : 0f);
                float dist = Ui.Sqrt(dx * dx + dy * dy);
                float a = Ui.Clamp01(radius - dist + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Ui.RoundToInt(a * 255f));
            }
        }

        t.SetPixels32(px);
        t.Apply();
        RoundedTex[radius] = t;
        return t;
    }

    internal static void StrokeRounded(Rect r, Color c, int radius, int thickness)
    {
        if (!Painting)
            return;
        if (Lite)
        {
            Fill(Ui.R(r.m_XMin, r.m_YMin, r.m_Width, 1f), c);
            Fill(Ui.R(r.m_XMin, Ui.Bottom(r) - 1f, r.m_Width, 1f), c);
            Fill(Ui.R(r.m_XMin, r.m_YMin, 1f, r.m_Height), c);
            Fill(Ui.R(Ui.Right(r) - 1f, r.m_YMin, 1f, r.m_Height), c);
            return;
        }
        if (Off(r))
            return;
        float w = r.m_Width;
        float h = r.m_Height;
        if (w <= 0f || h <= 0f)
            return;

        Color prev = _tint;
        if (c.a * prev.a < 0.004f)
            return;

        int rad = Ui.Clamp(radius, 0, 40);
        int maxRad = Ui.FloorToInt(Ui.Min(w, h) * 0.5f);
        if (rad > maxRad) rad = maxRad;
        int thick = Ui.Clamp(thickness, 1, 6);

        if (rad < 3)
        {
            float tf0 = Ui.Min(thick, Ui.Min(w, h) * 0.5f);
            GUIStyle fill0 = EnsureFill();
            Use(Ui.C(c.r, c.g, c.b, c.a * prev.a));
            GUI.Box(Ui.R(r.m_XMin, r.m_YMin, w, tf0), Blank, fill0);
            GUI.Box(Ui.R(r.m_XMin, r.m_YMin + h - tf0, w, tf0), Blank, fill0);
            float midH0 = h - tf0 * 2f;
            if (midH0 > 0f)
            {
                GUI.Box(Ui.R(r.m_XMin, r.m_YMin + tf0, tf0, midH0), Blank, fill0);
                GUI.Box(Ui.R(r.m_XMin + w - tf0, r.m_YMin + tf0, tf0, midH0), Blank, fill0);
            }
            Done(prev);
            return;
        }

        if (thick > rad) thick = rad;
        CornerSet cs = GetStrokeCorners(rad, thick);
        GUIStyle fill = EnsureFill();
        float x = r.m_XMin;
        float y = r.m_YMin;
        float rf = rad;
        float tf = thick;
        float innerW = w - rf * 2f;
        float innerH = h - rf * 2f;

        Use(Ui.C(c.r, c.g, c.b, c.a * prev.a));
        GUI.Box(Ui.R(x, y, rf, rf), Blank, cs.TL);
        GUI.Box(Ui.R(x + w - rf, y, rf, rf), Blank, cs.TR);
        GUI.Box(Ui.R(x, y + h - rf, rf, rf), Blank, cs.BL);
        GUI.Box(Ui.R(x + w - rf, y + h - rf, rf, rf), Blank, cs.BR);
        if (innerW > 0f)
        {
            GUI.Box(Ui.R(x + rf, y, innerW, tf), Blank, fill);
            GUI.Box(Ui.R(x + rf, y + h - tf, innerW, tf), Blank, fill);
        }
        if (innerH > 0f)
        {
            GUI.Box(Ui.R(x, y + rf, tf, innerH), Blank, fill);
            GUI.Box(Ui.R(x + w - tf, y + rf, tf, innerH), Blank, fill);
        }
        Done(prev);
    }

    private static Texture2D _glowTex;
    private static GUIStyle _glowStyle;

    internal static void Glow(Rect r, Color c)
    {
        if (Lite)
            return;
        if (Off(r))
            return;
        if (_glowTex == null)
            _glowTex = BuildGlow(96);
        if (_glowStyle == null)
        {
            _glowStyle = new GUIStyle();
            _glowStyle.normal.background = _glowTex;
        }
        Color prev = _tint;
        if (c.a * prev.a < 0.004f)
            return;
        Use(Ui.C(c.r, c.g, c.b, c.a * prev.a));
        GUI.Box(r, Blank, _glowStyle);
        Done(prev);
    }

    internal static void DrawTex(Rect r, Texture2D tex)
    {
        if (tex == null || !Painting)
            return;
        if (Off(r))
            return;
        if (_texStyle == null)
            _texStyle = new GUIStyle();
        _texStyle.normal.background = tex;
        Color prev = _tint;
        Use(Ui.C(1f, 1f, 1f, prev.a));
        GUI.Box(r, Blank, _texStyle);
        Done(prev);
    }

     internal static GUIStyle BuildGradient(int h, Color top, Color bottom, int radius)
    {
        h = Ui.Max(1, h);
        var t = new Texture2D(1, h, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var px = new Color32[h];
        for (int y = 0; y < h; y++)
        {
            Color row = Ui.Mix(top, bottom, (float)(h - 1 - y) / Ui.Max(1, h - 1));
            px[y] = Ui.C(row.r, row.g, row.b, 1f);
        }

        t.SetPixels32(px);
        t.Apply();

        var s = new GUIStyle();
        s.normal.background = t;
        return s;
    }

    internal static Texture2D BuildVFade(int h, Color color, float topAlpha, float bottomAlpha)
    {
        var t = new Texture2D(1, h, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[h];
        for (int y = 0; y < h; y++)
        {
            float a = Ui.Lerp(topAlpha, bottomAlpha, (float)y / Ui.Max(1, h - 1));
            px[y] = Ui.C(color.r, color.g, color.b, a);
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    internal static Texture2D BuildDisc(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        float cc = (size - 1) * 0.5f, rad = cc - 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cc, dy = y - cc;
                float a = Ui.Clamp01(rad - Ui.Sqrt(dx * dx + dy * dy) + 0.75f);
                px[y * size + x] = Ui.C(1f, 1f, 1f, a);
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    internal static Texture2D BuildGlow(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        float cc = (size - 1) * 0.5f, rad = cc;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cc, dy = y - cc;
                float a = Ui.Clamp01(1f - Ui.Sqrt(dx * dx + dy * dy) / rad);
                a = a * a * a;
                px[y * size + x] = Ui.C(1f, 1f, 1f, a);
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    internal static RectOffset Offset(int l, int r, int t, int b)
    {
        var o = new RectOffset();
        if (_roLeft) { try { o.left = l; } catch { _roLeft = false; } }
        if (_roRight) { try { o.right = r; } catch { _roRight = false; } }
        if (_roTop) { try { o.top = t; } catch { _roTop = false; } }
        if (_roBottom) { try { o.bottom = b; } catch { _roBottom = false; } }
        return o;
    }

    private static Color Rgb(byte r, byte g, byte b) => Ui.C(r / 255f, g / 255f, b / 255f, 1f);
}
