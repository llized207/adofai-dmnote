// ADOFAI KeyViewer - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 화면 글자 번역. 코드 안의 문구는 한국어 그대로 두고, 그릴 때 현재 언어로 바꿔요.
    /// T(한국어) = 같은 문구가 번역표에 있으면 그 언어로, 없으면 그대로.
    /// F(한국어 서식, 값…) = 서식을 번역한 뒤 값을 채워요 ("{0}개를 복사했어요" 같은 문구).
    /// 번역표는 tools/loc.tsv.
    /// </summary>
    public static class Loc
    {
        public const int Ko = 0, En = 1, Zh = 2, Ja = 3;
        /// <summary>언어 이름 (각 언어로).</summary>
        public static readonly string[] Names = { "한국어", "English", "中文", "日本語" };

        static int lang;
        /// <summary>바뀔 때마다 늘어나요. 글꼴·글자 스타일 캐시가 이걸 보고 다시 만들어요.</summary>
        public static int Version;

        public static int Lang
        {
            get { return lang; }
            set { if (value < 0 || value > 3) value = 0; if (value != lang) { lang = value; Version++; } }
        }

        static Dictionary<string, string[]> map;

        static void Load()
        {
            var m = new Dictionary<string, string[]>(LocData.Rows.Length);
            foreach (var r in LocData.Rows) m[r[0]] = r;
            map = m;
        }

        /// <summary>글 속의 단축키 이름을 사용자가 바꾼 것으로 (안 바꿨으면 null).</summary>
        public static System.Func<string, string> Keys;

        public static string T(string ko)
        {
            if (string.IsNullOrEmpty(ko)) return ko;
            string s = lang == 0 ? ko : Find(ko);
            return Keys == null ? s : Keys(s);
        }

        static string Find(string ko)
        {
            if (map == null) Load();
            string[] r;
            return map.TryGetValue(ko, out r) ? r[lang] : ko;
        }

        public static string F(string ko, params object[] args)
        {
            return string.Format(T(ko), args);
        }

        /// <summary>시스템 언어로 처음 언어 정하기.</summary>
        public static int FromSystem(string systemLanguage)
        {
            switch (systemLanguage)
            {
                case "Korean": return Ko;
                case "Japanese": return Ja;
                case "Chinese": case "ChineseSimplified": case "ChineseTraditional": return Zh;
                default: return En;
            }
        }
    }
}
