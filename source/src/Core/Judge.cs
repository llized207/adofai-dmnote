// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>얼불춤 판정 → 눌린 키 색. 초정확 하양(키마다 끌 수 있어요), 정확 초록, 빠름·느림 노랑, 빠름!·느림! 주황, 너무 빠름·너무 느림 빨강, 과부하·놓침 보라.</summary>
    public static class Judge
    {
        public const int Good = 0, Near = 1, Far = 2, Bad = 3, Fail = 4, Exact = 5, Count = 6;

        public static readonly RGBA[] Colors =
        {
            // 얼불춤 판정 막대와 같은 색 (보라는 막대에 없어서 따로)
            Css.Rgba(95, 255, 78, 1), Css.Rgba(252, 255, 77, 1), Css.Rgba(255, 111, 77, 1), Css.Rgba(255, 0, 0, 1), Css.Rgba(218, 89, 255, 1),
            Css.Rgba(255, 255, 255, 1), // 초정확
        };

        /// <summary>게임의 HitMargin 이름 → 색 번호. 번호는 게임 버전마다 달라서 이름으로 봐요. 키와 상관없는 것(자동·미드스핀)은 -1.</summary>
        public static int KindOf(string margin)
        {
            switch (margin)
            {
                case "XPerfect": return Exact;
                case "Perfect": case "PerfectMinus": case "PerfectPlus": return Good;
                case "EarlyPerfect": case "LatePerfect": return Near;
                case "VeryEarly": case "VeryLate": return Far;
                case "TooEarly": case "TooLate": return Bad;
                case "FailOverload": case "FailMiss": case "Multipress": case "OverPress": return Fail;
                default: return -1;
            }
        }
    }

    /// <summary>
    /// 게임이 '눌린 키 개수만큼' 쌓아 두고 하나씩 판정하는 줄(keyTimes)과 같은 순서로, 어느 키였는지를 쌓아 둬요.
    /// </summary>
    public sealed class JudgeQueue
    {
        readonly List<string[]> q = new List<string[]>();
        public int Count { get { return q.Count; } }

        /// <summary>게임 줄의 길이에 맞춰요. 넘치면 앞에서 버리고, 모자라면 앞에 '모름'(null)을 넣어요.</summary>
        public void Fit(int n)
        {
            if (q.Count > n) q.RemoveRange(0, q.Count - n);
            while (q.Count < n) q.Insert(0, null);
        }

        public void Add(string[] labels) { q.Add(labels); }
        public string[] Peek() { return q.Count > 0 ? q[0] : null; }
        public void Pop() { if (q.Count > 0) q.RemoveAt(0); }
    }
}
