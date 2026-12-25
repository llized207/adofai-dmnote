// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// Windows 가상 키(VK) → DM Note 키 이름(라벨). DM Note src-tauri/src/keyboard/labels.rs 와 같은 규칙.
    /// </summary>
    public static class KeyLabels
    {
        private const uint LLKHF_EXTENDED = 0x01;
        private static readonly Dictionary<uint, string[]> VkMap = BuildVkMap();

        private static Dictionary<uint, string[]> BuildVkMap()
        {
            var m = new Dictionary<uint, string[]>();
            for (uint c = 0x41; c <= 0x5A; c++) m[c] = new[] { ((char)c).ToString() };
            for (uint c = 0x30; c <= 0x39; c++) m[c] = new[] { ((char)c).ToString() };
            for (uint c = 0x60; c <= 0x69; c++) m[c] = new[] { "NUMPAD " + (c - 0x60) };
            for (uint c = 0x70; c <= 0x87; c++) m[c] = new[] { "F" + (c - 0x6F) };
            m[0xA4] = new[] { "LEFT ALT" };
            m[0xA0] = new[] { "LEFT SHIFT" };
            m[0xA1] = new[] { "RIGHT SHIFT" };
            m[0xA2] = new[] { "LEFT CTRL" };
            m[0xA3] = new[] { "25", "RIGHT CTRL" };
            m[0x08] = new[] { "BACKSPACE" };
            m[0x09] = new[] { "TAB" };
            m[0x0D] = new[] { "RETURN", "NUMPAD RETURN" };
            m[0x1B] = new[] { "ESCAPE" };
            m[0x20] = new[] { "SPACE" };
            m[0x21] = new[] { "PAGE UP" };
            m[0x22] = new[] { "PAGE DOWN" };
            m[0x24] = new[] { "HOME" };
            m[0x23] = new[] { "END" };
            m[0x25] = new[] { "LEFT ARROW" };
            m[0x26] = new[] { "UP ARROW" };
            m[0x27] = new[] { "RIGHT ARROW" };
            m[0x28] = new[] { "DOWN ARROW" };
            m[0x2A] = new[] { "PRINT" };
            m[0x2C] = new[] { "PRINT SCREEN" };
            m[0x2D] = new[] { "INS" };
            m[0x2E] = new[] { "DELETE" };
            m[0x5B] = new[] { "91", "LEFT WINDOWS" };
            m[0x5C] = new[] { "92", "RIGHT WINDOWS" };
            m[0xBC] = new[] { "COMMA" };
            m[0xBE] = new[] { "DOT", "PERIOD" };
            m[0xBF] = new[] { "FORWARD SLASH", "/" };
            m[0xBA] = new[] { "SEMICOLON" };
            m[0xDE] = new[] { "QUOTE" };
            m[0xDB] = new[] { "SQUARE BRACKET OPEN" };
            m[0xDC] = new[] { "BACKSLASH" };
            m[0xDD] = new[] { "SQUARE BRACKET CLOSE" };
            m[0xC0] = new[] { "SECTION", "GRAVE" };
            m[0x6B] = new[] { "NUMPAD PLUS", "+" };
            m[0x6D] = new[] { "NUMPAD MINUS", "-" };
            m[0x6E] = new[] { "NUMPAD DELETE", "DECIMAL" };
            m[0x6F] = new[] { "NUMPAD DIVIDE", "/" };
            m[0x6A] = new[] { "NUMPAD MULTIPLY", "*" };
            m[0x6C] = new[] { "NUMPAD SEPARATOR" };
            m[0x90] = new[] { "NUM LOCK" };
            m[0x91] = new[] { "SCROLL LOCK" };
            m[0x14] = new[] { "CAPS LOCK" };
            m[187] = new[] { "EQUALS", "=" };
            m[189] = new[] { "MINUS", "-" };
            m[93] = new[] { "CONTEXT MENU", "APPS" };
            m[19] = new[] { "PAUSE" };
            return m;
        }

        /// <summary>DM Note는 다른 프로그램이 보낸(주입된) Shift와 가짜 Shift(스캔코드 554)를 무시해요.</summary>
        public static bool ShouldSkip(uint vk, uint scan, bool injected)
        {
            bool isShift = vk == 0x10 || vk == 0xA0 || vk == 0xA1;
            if (!isShift) return false;
            return injected || scan == 554;
        }

        /// <summary>저수준 키보드 훅 이벤트 하나의 라벨 목록 (대문자).</summary>
        public static string[] Build(uint vk, uint scan, uint flags)
        {
            // 오른쪽 Alt / 한영
            if (vk == 0xA5 || vk == 0x15) return new[] { "21", "RIGHT ALT" };

            string numpad = NumpadOverride(scan, flags);
            if (numpad != null) return new[] { numpad };

            string[] labels;
            if (VkMap.TryGetValue(vk, out labels)) return labels;
            return new[] { vk.ToString() };
        }

        private static string NumpadOverride(uint scan, uint flags)
        {
            string label;
            switch (scan)
            {
                case 82: label = "NUMPAD 0"; break;
                case 79: label = "NUMPAD 1"; break;
                case 80: label = "NUMPAD 2"; break;
                case 81: label = "NUMPAD 3"; break;
                case 75: label = "NUMPAD 4"; break;
                case 76: label = "NUMPAD 5"; break;
                case 77: label = "NUMPAD 6"; break;
                case 71: label = "NUMPAD 7"; break;
                case 72: label = "NUMPAD 8"; break;
                case 73: label = "NUMPAD 9"; break;
                case 28: label = "NUMPAD RETURN"; break;
                case 83: label = "NUMPAD DELETE"; break;
                default: return null;
            }
            bool ext = (flags & LLKHF_EXTENDED) != 0;
            if (scan == 28) return ext ? label : null;
            return ext ? null : label;
        }

        /// <summary>폴링(GetAsyncKeyState) 방식에서 쓸 VK 목록 → 라벨. 스캔코드가 없어서 넘패드 구분은 VK로만 해요.</summary>
        public static string[] ForPolledVk(uint vk)
        {
            switch (vk)
            {
                case 1: return new[] { "MOUSE1" };
                case 2: return new[] { "MOUSE2" };
                case 4: return new[] { "MOUSE3" };
                case 5: return new[] { "MOUSE4" };
                case 6: return new[] { "MOUSE5" };
                // 일반 Shift/Ctrl/Alt(0x10~0x12)는 좌우 구분 VK로만 봐요
                case 0x10: case 0x11: case 0x12: return null;
            }
            return Build(vk, 0, 0);
        }

        // ── 표시명 (DM Note src/renderer/utils/input/KeyMaps.ts displayName) ──
        private static readonly Dictionary<string, string> DisplayMap = BuildDisplay();

        private static Dictionary<string, string> BuildDisplay()
        {
            var d = new Dictionary<string, string>();
            d["LEFT SHIFT"] = "LShift"; d["RIGHT SHIFT"] = "RShift";
            d["LEFT CTRL"] = "LCtrl"; d["25"] = "RCtrl";
            d["LEFT ALT"] = "LAlt"; d["21"] = "RAlt";
            d["SPACE"] = "Space"; d["RETURN"] = "Enter"; d["TAB"] = "Tab";
            d["BACKSPACE"] = "Back"; d["CAPS LOCK"] = "Caps";
            d["91"] = "LWin"; d["92"] = "RWin"; d["FN"] = "Fn";
            d["UP ARROW"] = "↑"; d["DOWN ARROW"] = "↓"; d["LEFT ARROW"] = "←"; d["RIGHT ARROW"] = "→";
            d["MINUS"] = "-"; d["EQUALS"] = "=";
            d["SQUARE BRACKET OPEN"] = "["; d["SQUARE BRACKET CLOSE"] = "]";
            d["SEMICOLON"] = ";"; d["QUOTE"] = "'"; d["SECTION"] = "`"; d["BACKSLASH"] = "\\";
            d["COMMA"] = ","; d["DOT"] = "."; d["FORWARD SLASH"] = "/";
            for (int i = 0; i <= 9; i++) d["NUMPAD " + i] = "Num" + i;
            d["NUMPAD MULTIPLY"] = "Num*"; d["NUMPAD PLUS"] = "Num+"; d["NUMPAD MINUS"] = "Num-";
            d["NUMPAD DELETE"] = "Num."; d["NUMPAD DIVIDE"] = "Num/"; d["NUMPAD RETURN"] = "NEnt";
            d["ESCAPE"] = "Esc"; d["PRINT SCREEN"] = "PrtSc"; d["SCROLL LOCK"] = "ScrLk";
            d["19"] = "Pause"; d["INS"] = "Ins"; d["HOME"] = "Home"; d["PAGE UP"] = "PgUp";
            d["DELETE"] = "Del"; d["END"] = "End"; d["PAGE DOWN"] = "PgDn"; d["CONTEXT MENU"] = "Menu";
            d["MOUSE1"] = "Mouse Left"; d["MOUSE2"] = "Mouse Right"; d["MOUSE3"] = "Mouse Middle";
            d["MOUSE4"] = "Mouse 4"; d["MOUSE5"] = "Mouse 5";
            d["WHEELUP"] = "Wheel Up"; d["WHEELDOWN"] = "Wheel Down";
            d["WHEELLEFT"] = "Wheel Left"; d["WHEELRIGHT"] = "Wheel Right";
            return d;
        }

        /// <summary>맥이면 윈도우 키 자리를 Command로 보여줘요.</summary>
        public static bool Mac;

        public static string Display(string globalKey)
        {
            string s;
            if (Mac && (globalKey == "91" || globalKey == "92")) return globalKey == "91" ? "LCmd" : "RCmd";
            if (globalKey != null && DisplayMap.TryGetValue(globalKey, out s)) return s;
            return globalKey ?? "";
        }

        public static string DisplayFor(KeyElement k)
        {
            if (k.Names.Count == 0) return "";
            if (k.Names.Count == 1) return Display(k.Names[0]);
            var parts = new string[k.Names.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = Display(k.Names[i]);
            return string.Join("/", parts);
        }
    }
}
