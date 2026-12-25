// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 기능 검색. 띄어쓰기·대소문자를 안 가리고, 한글은 자판 누르는 순서(자모)로 견줘서 적는 도중에도 바로 찾아요
    /// (ㄹ → 라 → 랑 → 라우 어디서든 '라운딩'). 자음만 적으면 초성으로 봐요.
    /// </summary>
    public static class Finder
    {
        const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        static readonly string[] Vowels = { "ㅏ", "ㅐ", "ㅑ", "ㅒ", "ㅓ", "ㅔ", "ㅕ", "ㅖ", "ㅗ", "ㅗㅏ", "ㅗㅐ", "ㅗㅣ", "ㅛ", "ㅜ", "ㅜㅓ", "ㅜㅔ", "ㅜㅣ", "ㅠ", "ㅡ", "ㅡㅣ", "ㅣ" };
        static readonly string[] Finals = { "", "ㄱ", "ㄲ", "ㄱㅅ", "ㄴ", "ㄴㅈ", "ㄴㅎ", "ㄷ", "ㄹ", "ㄹㄱ", "ㄹㅁ", "ㄹㅂ", "ㄹㅅ", "ㄹㅌ", "ㄹㅍ", "ㄹㅎ", "ㅁ", "ㅂ", "ㅂㅅ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
        const string Pairs = "ㄳㄱㅅㄵㄴㅈㄶㄴㅎㄺㄹㄱㄻㄹㅁㄼㄹㅂㄽㄹㅅㄾㄹㅌㄿㄹㅍㅀㄹㅎㅄㅂㅅ"; // 입력기가 자음 둘을 하나로 합친 것

        /// <summary>글자와 숫자만, 소문자로. 겹자음(ㄺ)은 둘로 풀어요.</summary>
        public static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (!char.IsLetterOrDigit(c)) continue;
                int p = c >= 'ㄳ' && c <= 'ㅄ' ? Pairs.IndexOf(c) : -1;
                if (p >= 0 && p % 3 == 0) sb.Append(Pairs, p + 1, 2); else sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>검색어를 띄어쓰기로 나눠요. 빈 검색어면 비어 있어요.</summary>
        public static string[] Words(string query)
        {
            var l = new List<string>();
            foreach (var w in (query ?? "").Split(' ', '\t', '　')) { string n = Norm(w); if (n.Length > 0) l.Add(n); }
            return l.ToArray();
        }

        static bool IsInitial(char c) { return Initials.IndexOf(c) >= 0; }

        /// <summary>자음 하나만 적은 것인지.</summary>
        public static bool OneInitial(string[] words) { return words.Length == 1 && words[0].Length == 1 && IsInitial(words[0][0]); }

        static string Keys(char c)
        {
            if (c < '가' || c > '힣') return c.ToString();
            int i = c - '가';
            return Initials[i / 588] + Vowels[i % 588 / 28] + Finals[i % 28];
        }

        static bool At(string[] text, int i, string word)
        {
            int k = 0; bool skip = false; // k: 지금 글자 안에서 몇 번째 자모까지 맞았는지
            foreach (char c in word)
            {
                bool lone = IsInitial(c);
                if (skip || lone && k > 0) { i++; k = 0; skip = false; } // 초성은 글자의 처음에서만
                foreach (char q in Keys(c))
                {
                    if (i < text.Length && k == text[i].Length) { i++; k = 0; }
                    if (i >= text.Length || text[i][k] != q) return false;
                    k++;
                }
                if (lone) skip = true;
            }
            return true;
        }

        static int Rank(string label, string word)
        {
            var text = new List<string>(); var starts = new List<bool>(); bool gap = true;
            foreach (char c in label ?? "")
            {
                if (!char.IsLetterOrDigit(c)) { gap = true; continue; }
                text.Add(Keys(char.ToLowerInvariant(c))); starts.Add(gap); gap = false;
            }
            var t = text.ToArray(); int best = -1;
            for (int i = 0; i < t.Length; i++)
                if (At(t, i, word)) { int r = i == 0 ? 0 : starts[i] ? 1 : 2; if (best < 0 || r < best) best = r; }
            return best;
        }

        /// <summary>이름이 얼마나 잘 맞는지: 0 이름의 처음, 1 낱말의 처음, 2 중간, -1 안 맞음. 여러 낱말이면 가장 안 맞는 것 기준.</summary>
        public static int Rank(string[] words, string label)
        {
            int worst = words.Length > 0 ? 0 : -1;
            foreach (var w in words) { int r = Rank(label, w); if (r < 0) return -1; if (r > worst) worst = r; }
            return worst;
        }

        /// <summary>낱말이 모두 texts 어딘가에 있는지.</summary>
        public static bool Match(string[] words, IEnumerable<string> texts)
        {
            foreach (var w in words)
            {
                bool hit = false;
                foreach (var s in texts) if (Rank(s, w) >= 0) { hit = true; break; }
                if (!hit) return false;
            }
            return words.Length > 0;
        }
    }
}
