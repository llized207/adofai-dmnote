// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>칸보다 긴 글자를 끝에 …를 붙여 줄여요.</summary>
    public static class TextCut
    {
        /// <summary>max에 들어가는 가장 긴 앞부분 + "…". 다 들어가면 그대로. width: 글자 너비 재기.</summary>
        public static string Fit(string text, float max, Func<string, float> width)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (text.IndexOf('\n') >= 0) text = text.Replace("\r", "").Replace('\n', ' ');
            if (width(text) <= max) return text;
            int lo = 0, hi = text.Length - 1;
            while (lo < hi)
            {
                int m = (lo + hi + 1) / 2;
                if (width(Cut(text, m)) <= max) lo = m; else hi = m - 1;
            }
            return Cut(text, lo);
        }

        static string Cut(string s, int n)
        {
            if (n > 0 && char.IsHighSurrogate(s[n - 1])) n--; // 이모지를 반으로 자르지 않게
            return s.Substring(0, n).TrimEnd() + "…";
        }
    }
}
