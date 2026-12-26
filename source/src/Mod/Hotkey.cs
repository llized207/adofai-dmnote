// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>"Ctrl+Shift+F9" 같은 단축키 (설정에 글자로 저장).</summary>
    public struct Hotkey
    {
        public KeyCode Key; public bool Ctrl, Shift, Alt;

        /// <summary>글자 → 단축키. 모르는 키면 false.</summary>
        public static bool TryParse(string s, out Hotkey h)
        {
            h = new Hotkey();
            if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split('+');
            KeyCode k = KeyCode.None;
            foreach (var raw in parts)
            {
                string p = raw.Trim();
                if (p.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) h.Ctrl = true;
                else if (p.Equals("Shift", StringComparison.OrdinalIgnoreCase)) h.Shift = true;
                else if (p.Equals("Alt", StringComparison.OrdinalIgnoreCase)) h.Alt = true;
                else { try { k = (KeyCode)Enum.Parse(typeof(KeyCode), p, true); } catch (Exception) { } }
            }
            h.Key = k;
            return k != KeyCode.None;
        }

        public bool Same(Hotkey o) { return Key == o.Key && Ctrl == o.Ctrl && Shift == o.Shift && Alt == o.Alt; }

        public override string ToString()
        {
            string s = "";
            if (Ctrl) s += "Ctrl+";
            if (Shift) s += "Shift+";
            if (Alt) s += "Alt+";
            return s + Key;
        }

        /// <summary>화면에 보여줄 이름 (← [ Enter 처럼 알아보기 쉽게).</summary>
        public string Show()
        {
            string s = ToString(), k = Key.ToString();
            return s.Substring(0, s.Length - k.Length) + Nice(k);
        }

        static string Nice(string k)
        {
            switch (k)
            {
                case "LeftArrow": return "←"; case "RightArrow": return "→"; case "UpArrow": return "↑"; case "DownArrow": return "↓";
                case "LeftBracket": return "["; case "RightBracket": return "]"; case "Return": return "Enter"; case "KeypadEnter": return "Num Enter"; case "Escape": return "Esc";
                case "Minus": return "-"; case "Equals": return "="; case "Comma": return ","; case "Period": return "."; case "Slash": return "/"; case "Backslash": return "\\"; case "Semicolon": return ";"; case "Quote": return "'"; case "BackQuote": return "`";
            }
            if (k.Length == 6 && k.StartsWith("Alpha", StringComparison.Ordinal)) return k.Substring(5);
            if (k.Length == 7 && k.StartsWith("Keypad", StringComparison.Ordinal)) return "Num " + k.Substring(6);
            return k;
        }

        static bool CtrlHeld { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Plat.Mac && (Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand)); } }
        static bool ShiftHeld { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        static bool AltHeld { get { return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt); } }

        /// <summary>Update에서: 이번 프레임에 눌렸는지.</summary>
        public bool DownNow() { return Key != KeyCode.None && Input.GetKeyDown(Key) && CtrlHeld == Ctrl && ShiftHeld == Shift && AltHeld == Alt; }

        /// <summary>OnGUI 키 이벤트가 이 단축키인지.</summary>
        public bool Matches(Event e)
        {
            return e.type == EventType.KeyDown && e.keyCode == Key && (e.control || e.command) == Ctrl && e.shift == Shift && e.alt == Alt;
        }

        public static bool IsModifier(KeyCode k)
        {
            return k == KeyCode.LeftControl || k == KeyCode.RightControl || k == KeyCode.LeftShift || k == KeyCode.RightShift
                || k == KeyCode.LeftAlt || k == KeyCode.RightAlt || k == KeyCode.LeftCommand || k == KeyCode.RightCommand || k == KeyCode.None;
        }
    }
}
