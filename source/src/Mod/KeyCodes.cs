// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>키뷰어 키 이름 → 유니티 키 (판정 색에서 게임이 센 키와 맞춰 볼 때).</summary>
    public static class KeyCodes
    {
        static readonly Dictionary<string, KeyCode> Named = new Dictionary<string, KeyCode>
        {
            { "LEFT ALT", KeyCode.LeftAlt }, { "RIGHT ALT", KeyCode.RightAlt }, { "21", KeyCode.RightAlt },
            { "LEFT SHIFT", KeyCode.LeftShift }, { "RIGHT SHIFT", KeyCode.RightShift },
            { "LEFT CTRL", KeyCode.LeftControl }, { "RIGHT CTRL", KeyCode.RightControl }, { "25", KeyCode.RightControl },
            { "BACKSPACE", KeyCode.Backspace }, { "TAB", KeyCode.Tab }, { "RETURN", KeyCode.Return }, { "NUMPAD RETURN", KeyCode.KeypadEnter },
            { "ESCAPE", KeyCode.Escape }, { "SPACE", KeyCode.Space }, { "PAGE UP", KeyCode.PageUp }, { "PAGE DOWN", KeyCode.PageDown },
            { "HOME", KeyCode.Home }, { "END", KeyCode.End }, { "LEFT ARROW", KeyCode.LeftArrow }, { "UP ARROW", KeyCode.UpArrow },
            { "RIGHT ARROW", KeyCode.RightArrow }, { "DOWN ARROW", KeyCode.DownArrow }, { "PRINT SCREEN", KeyCode.Print },
            { "INS", KeyCode.Insert }, { "DELETE", KeyCode.Delete }, { "91", KeyCode.LeftWindows }, { "LEFT WINDOWS", KeyCode.LeftWindows },
            { "92", KeyCode.RightWindows }, { "RIGHT WINDOWS", KeyCode.RightWindows }, { "COMMA", KeyCode.Comma }, { "DOT", KeyCode.Period },
            { "PERIOD", KeyCode.Period }, { "FORWARD SLASH", KeyCode.Slash }, { "SEMICOLON", KeyCode.Semicolon }, { "QUOTE", KeyCode.Quote },
            { "SQUARE BRACKET OPEN", KeyCode.LeftBracket }, { "BACKSLASH", KeyCode.Backslash }, { "SQUARE BRACKET CLOSE", KeyCode.RightBracket },
            { "SECTION", KeyCode.BackQuote }, { "GRAVE", KeyCode.BackQuote }, { "NUMPAD PLUS", KeyCode.KeypadPlus }, { "NUMPAD MINUS", KeyCode.KeypadMinus },
            { "NUMPAD DELETE", KeyCode.KeypadPeriod }, { "DECIMAL", KeyCode.KeypadPeriod }, { "NUMPAD DIVIDE", KeyCode.KeypadDivide },
            { "NUMPAD MULTIPLY", KeyCode.KeypadMultiply }, { "NUM LOCK", KeyCode.Numlock }, { "SCROLL LOCK", KeyCode.ScrollLock },
            { "CAPS LOCK", KeyCode.CapsLock }, { "EQUALS", KeyCode.Equals }, { "MINUS", KeyCode.Minus }, { "CONTEXT MENU", KeyCode.Menu },
            { "PAUSE", KeyCode.Pause }, { "MOUSE1", KeyCode.Mouse0 }, { "MOUSE2", KeyCode.Mouse1 }, { "MOUSE3", KeyCode.Mouse2 },
            { "MOUSE4", KeyCode.Mouse3 }, { "MOUSE5", KeyCode.Mouse4 },
        };

        public static bool ToUnity(string label, out KeyCode k)
        {
            k = KeyCode.None;
            if (string.IsNullOrEmpty(label)) return false;
            if (Plat.Mac && (label == "91" || label == "LEFT WINDOWS")) { k = KeyCode.LeftCommand; return true; }
            if (Plat.Mac && (label == "92" || label == "RIGHT WINDOWS")) { k = KeyCode.RightCommand; return true; }
            if (Named.TryGetValue(label, out k)) return true;
            if (label.Length == 1 && label[0] >= 'A' && label[0] <= 'Z') { k = (KeyCode)((int)KeyCode.A + (label[0] - 'A')); return true; }
            if (label.Length == 1 && label[0] >= '0' && label[0] <= '9') { k = (KeyCode)((int)KeyCode.Alpha0 + (label[0] - '0')); return true; }
            if (label.StartsWith("NUMPAD ", StringComparison.Ordinal) && label.Length == 8 && char.IsDigit(label[7])) { k = (KeyCode)((int)KeyCode.Keypad0 + (label[7] - '0')); return true; }
            int f;
            if (label.Length >= 2 && label[0] == 'F' && int.TryParse(label.Substring(1), out f) && f >= 1 && f <= 15) { k = (KeyCode)((int)KeyCode.F1 + f - 1); return true; }
            return false;
        }
    }
}
