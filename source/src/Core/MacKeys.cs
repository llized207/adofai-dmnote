// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일의 키 이름 규칙은 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote) src-tauri/src/keyboard/daemon/macos.rs 를 참고했어요. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>맥 키 번호(kVK_*) ↔ Unity KeyCode 번호 ↔ DM Note 키 이름. 윈도우에서 만든 프리셋도 그대로 쓰게 이름은 같아요.</summary>
    public static class MacKeys
    {
        public sealed class Key
        {
            public int Code;         // 맥 키 번호
            public int[] Unity;      // KeyCode 값들
            public string[] Labels;
            public ulong Bit, Any;   // 누르고 있는지 플래그로만 알 수 있는 키 (Shift·Ctrl·Option·Command): 좌우 비트, 공통 비트
        }

        public static readonly List<Key> All = new List<Key>();
        static readonly Dictionary<int, int> byCode = new Dictionary<int, int>();
        public const int CapsLock = 57;

        static void Add(int code, uint vk, params int[] unity) { Put(code, KeyLabels.Build(vk, 0, 0), 0, 0, unity); }
        static void Mod(int code, uint vk, ulong bit, ulong any, params int[] unity) { Put(code, KeyLabels.Build(vk, 0, 0), bit, any, unity); }
        static void Put(int code, string[] labels, ulong bit, ulong any, int[] unity)
        {
            byCode[code] = All.Count;
            All.Add(new Key { Code = code, Unity = unity, Labels = labels, Bit = bit, Any = any });
        }

        static MacKeys()
        {
            // 글자 (자판 자리 기준이라 한글 입력 상태와 상관없어요)
            const string letters = "ASDFHGZXCV";
            for (int i = 0; i < letters.Length; i++) Add(i, letters[i], letters[i] + 32);
            var more = new Dictionary<int, char> { { 11, 'B' }, { 12, 'Q' }, { 13, 'W' }, { 14, 'E' }, { 15, 'R' }, { 16, 'Y' }, { 17, 'T' }, { 31, 'O' }, { 32, 'U' }, { 34, 'I' }, { 35, 'P' }, { 37, 'L' }, { 38, 'J' }, { 40, 'K' }, { 45, 'N' }, { 46, 'M' } };
            foreach (var kv in more) Add(kv.Key, kv.Value, kv.Value + 32);
            int[] digits = { 29, 18, 19, 20, 21, 23, 22, 26, 28, 25 }; for (int i = 0; i < 10; i++) Add(digits[i], (uint)(0x30 + i), 48 + i);
            // 기호
            Add(24, 187, 61); Add(27, 189, 45); Add(33, 0xDB, 91); Add(30, 0xDD, 93); Add(41, 0xBA, 59); Add(39, 0xDE, 39);
            Add(42, 0xDC, 92); Add(43, 0xBC, 44); Add(47, 0xBE, 46); Add(44, 0xBF, 47); Add(50, 0xC0, 96);
            // 기능 키
            Put(36, new[] { "RETURN" }, 0, 0, new[] { 13 }); Add(48, 0x09, 9); Add(49, 0x20, 32); Add(51, 0x08, 8); Add(53, 0x1B, 27);
            Add(123, 0x25, 276); Add(124, 0x27, 275); Add(125, 0x28, 274); Add(126, 0x26, 273);
            Add(114, 0x2D, 277, 315); Add(115, 0x24, 278); Add(116, 0x21, 280); Add(117, 0x2E, 127); Add(119, 0x23, 279); Add(121, 0x22, 281);
            int[] f = { 122, 120, 99, 118, 96, 97, 98, 100, 101, 109, 103, 111, 105, 107, 113 };
            for (int i = 0; i < f.Length; i++) Add(f[i], (uint)(0x70 + i), 282 + i);
            int[] far = { 106, 64, 79, 80, 90 }; for (int i = 0; i < far.Length; i++) Add(far[i], (uint)(0x7F + i)); // F16~F20: Unity엔 없어요
            // 넘패드
            int[] pad = { 82, 83, 84, 85, 86, 87, 88, 89, 91, 92 }; for (int i = 0; i < 10; i++) Add(pad[i], (uint)(0x60 + i), 256 + i);
            Add(65, 0x6E, 266); Add(67, 0x6A, 268); Add(69, 0x6B, 270); Add(75, 0x6F, 267); Add(78, 0x6D, 269); Add(71, 0x90, 300, 12);
            Put(76, new[] { "NUMPAD RETURN" }, 0, 0, new[] { 271 });
            // 같이 누르는 키 (Command = 윈도우 키 자리 이름)
            Mod(56, 0xA0, 0x2, 0x20000, 304); Mod(60, 0xA1, 0x4, 0x20000, 303);
            Mod(59, 0xA2, 0x1, 0x40000, 306); Mod(62, 0xA3, 0x2000, 0x40000, 305);
            Mod(58, 0xA4, 0x20, 0x80000, 308); Mod(61, 0xA5, 0x40, 0x80000, 307);
            Mod(55, 0x5B, 0x8, 0x100000, 310, 311); Mod(54, 0x5C, 0x10, 0x100000, 309, 312);
            Add(CapsLock, 0x14, 301);
            Put(63, new[] { "FN" }, 0x800000, 0x800000, new int[0]);
        }

        /// <summary>All에서의 자리 (모르는 키면 -1).</summary>
        public static int IndexOf(long code) { int i; return code >= 0 && code < 256 && byCode.TryGetValue((int)code, out i) ? i : -1; }

        /// <summary>플래그가 바뀌었다는 이벤트에서: 이 키가 지금 눌렸는지. 좌우 비트가 없는 키보드(리매퍼 등)면 뒤집어요.</summary>
        public static bool ModifierDown(Key k, ulong flags, bool was)
        {
            const ulong sides = 0x1 | 0x2 | 0x4 | 0x8 | 0x10 | 0x20 | 0x40 | 0x2000;
            if ((flags & k.Any) == 0) return false;
            if (k.Bit == k.Any || (flags & sides) != 0) return (flags & k.Bit) != 0;
            return !was;
        }
    }

    /// <summary>osascript(AppleScript)로 맥 파일 창을 띄우는 글.</summary>
    public static class MacScript
    {
        public static string Quote(string s)
        {
            var sb = new System.Text.StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n' || c == '\r' || c == '\0') sb.Append(' ');
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        /// <summary>파일 고르기 / 저장할 곳 고르기. 취소하면 아무것도 안 찍어요. dir는 있는 폴더일 때만 넘겨 주세요.</summary>
        public static string Dialog(bool save, string title, string dir, string name, string[] types)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("try\nactivate\nend try\ntry\nset f to choose file ").Append(save ? "name " : "").Append("with prompt ").Append(Quote(title));
            if (save && !string.IsNullOrEmpty(name)) sb.Append(" default name ").Append(Quote(name));
            if (!save && types != null && types.Length > 0)
            {
                sb.Append(" of type {");
                for (int i = 0; i < types.Length; i++) sb.Append(i > 0 ? ", " : "").Append(Quote(types[i]));
                sb.Append('}');
            }
            if (!string.IsNullOrEmpty(dir)) sb.Append(" default location (POSIX file ").Append(Quote(dir)).Append(" as alias)");
            return sb.Append("\nreturn POSIX path of f\non error number n\nif n is not -128 then error number n\nend try\n").ToString();
        }

        /// <summary>윈도우 필터 글("이미지 (*.png;*.jpg)\0*.png;*.jpg\0모든 파일…")의 첫 확장자들. 맥이 모를 수 있는 형식이 섞였으면 null (다 고를 수 있게).</summary>
        public static string[] Types(string filter)
        {
            var parts = (filter ?? "").Split('\0'); if (parts.Length < 2) return null;
            var l = new List<string>();
            foreach (var p in parts[1].Split(';'))
            {
                string e = p.Trim().TrimStart('*').TrimStart('.').ToLowerInvariant();
                if (Array.IndexOf(new[] { "png", "jpg", "jpeg", "gif", "webp" }, e) < 0) return null;
                l.Add(e);
            }
            return l.ToArray();
        }
    }
}
