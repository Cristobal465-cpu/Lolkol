using System;
using UnityEngine;

namespace Nocturne;

internal static class MobileTextInput
{
    private static readonly bool IsAndroid =
        !System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
            System.Runtime.InteropServices.OSPlatform.Windows);

    private static TouchScreenKeyboard _kb;
    private static string _owner;
    private static bool _kbOk = true;
    private static bool _statusOk = true;

    internal static bool IsActive(string id) => _kb != null && _owner == id;

    internal static void Open(string id, string current)
    {
        if (!IsAndroid || !_kbOk) return;
        if (_kb != null && _owner == id) return;

        try
        {
            _kb = TouchScreenKeyboard.Open(current ?? string.Empty, TouchScreenKeyboardType.Default);
            _owner = id;
        }
        catch
        {
            _kbOk = false;
            _kb = null;
            _owner = null;
        }
    }

    internal static void Close(string id = null)
    {
        if (id != null && _owner != id) return;
        if (_kb != null)
        {
            try { _kb.active = false; } catch { }
        }
        _kb = null;
        _owner = null;
    }

    // Sincroniza el texto del teclado Android con la variable del menú.
    // Devuelve true si el texto cambió este frame.
    internal static bool Poll(string id, ref string value, int maxLen = 120)
    {
        if (_kb == null || _owner != id) return false;

        bool changed = false;
        try
        {
            string txt = _kb.text ?? string.Empty;
            if (maxLen > 0 && txt.Length > maxLen)
                txt = txt.Substring(0, maxLen);

            if (!string.Equals(value, txt, StringComparison.Ordinal))
            {
                value = txt;
                changed = true;
            }
        }
        catch
        {
            Close(id);
            return false;
        }

        if (_statusOk)
        {
            try
            {
                if (_kb.status != TouchScreenKeyboard.Status.Visible)
                    Close(id);
            }
            catch
            {
                _statusOk = false;
            }
        }
        else
        {
            try
            {
                if (!_kb.active) Close(id);
            }
            catch
            {
                Close(id);
            }
        }

        return changed;
    }
}
