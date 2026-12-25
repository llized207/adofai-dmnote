// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>기능 검색: 띄어쓰기·대소문자를 안 가리고, 초성(ㅌㄷㄹ)으로도 찾아요.</summary>
    public static class Finder
    {
        const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

        public static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        /// <summary>검색어를 띄어쓰기로 나눠요. 빈 검색어면 비어 있어요.</summary>
        public static string[] Words(string query)
        {
            var l = new List<string>();
            foreach (var w in (query ?? "").Split(' ', '\t', '　')) { string n = Norm(w); if (n.Length > 0) l.Add(n); }
            return l.ToArray();
        }

        static bool Same(char have, char want)
        {
            if (have == want) return true;
            int i = Initials.IndexOf(want);
            return i >= 0 && have >= '가' && have <= '힣' && (have - '가') / 588 == i;
        }

        static bool Has(string text, string word)
        {
            for (int i = 0; i + word.Length <= text.Length; i++)
            {
                int k = 0;
                while (k < word.Length && Same(text[i + k], word[k])) k++;
                if (k == word.Length) return true;
            }
            return false;
        }

        /// <summary>낱말이 모두 texts 어딘가에 있는지. 붙여 쓴 것도 이어서 찾아요 (테두리두께 = 테두리 두께).</summary>
        public static bool Match(string[] words, IEnumerable<string> texts)
        {
            var t = new List<string>();
            foreach (var s in texts) t.Add(Norm(s));
            foreach (var w in words)
            {
                bool hit = false;
                foreach (var s in t) if (Has(s, w)) { hit = true; break; }
                if (!hit) return false;
            }
            return words.Length > 0;
        }
    }
}
