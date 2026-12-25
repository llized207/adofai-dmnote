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

        static string lastS, lastS2; static Hotkey lastH, lastH2;

        /// <summary>같은 글자면 다시 풀지 않아요 (매 프레임 불러서). 단축키 두 개(편집·숨기기)를 번갈아 불러도 되게 두 칸.</summary>
        public static Hotkey Parse(string s)
        {
            if (s != null && ReferenceEquals(s, lastS)) return lastH;
            if (s != null && ReferenceEquals(s, lastS2)) return lastH2;
            lastS2 = lastS; lastH2 = lastH;
            lastH = ParseNow(s); lastS = s;
            return lastH;
        }

        static Hotkey ParseNow(string s)
        {
            var h = new Hotkey { Key = KeyCode.F9 };
            if (string.IsNullOrEmpty(s)) return h;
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
            if (k != KeyCode.None) h.Key = k;
            return h;
        }

        public override string ToString()
        {
            string s = "";
            if (Ctrl) s += "Ctrl+";
            if (Shift) s += "Shift+";
            if (Alt) s += "Alt+";
            return s + Key;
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
