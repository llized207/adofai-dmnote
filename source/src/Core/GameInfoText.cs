// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 게임 정보 칸(정확도·진행도·BPM·콤보·시간·피치·FPS·판정 개수)의 종류와 글자 만들기. 값은 Mod 쪽 GameInfo가 게임에서 읽어 넣어요.
    /// 프리셋에는 통계 칸에 info를 더해서 저장해요 (이 모드 전용. statType은 kps로 둬서 DM Note에서는 KPS 칸으로 보여요).
    /// </summary>
    public sealed class GameInfoText
    {
        public const int XAcc = 0, Acc = 1, Progress = 2, TileBpm = 3, NowBpm = 4, Combo = 5, Range = 6, MusicTime = 7, MapTime = 8, Pitch = 9, Fps = 10, MapKps = 11, MaxXAcc = 12, Judge0 = 13, Count = 22;

        /// <summary>프리셋에 쓰는 이름. 판정은 과부하부터 놓침까지 얼불춤 결과 화면 순서로.</summary>
        public static readonly string[] Keys = { "xacc", "acc", "progress", "tileBpm", "nowBpm", "combo", "range", "musicTime", "mapTime", "pitch", "fps", "mapKps", "maxXacc", "jFailOverload", "jTooEarly", "jVeryEarly", "jEarlyPerfect", "jPerfect", "jLatePerfect", "jVeryLate", "jTooLate", "jFailMiss" };
        static readonly string[] Labels = { "X-Acc", "Acc", "Progress", "TBPM", "CBPM", "Combo", "Progress", "Music", "Map", "Pitch", "FPS", "KPS", "Max X-Acc", "", "", "", "", "", "", "", "", "" };
        static readonly string[] Samples = { "98.76%", "99.12%", "50.00%", "180", "360", "123", "30.00% - 50.00%", "1:23 / 2:34", "1:20 / 2:30", "100%", "240", "6", "99.50%", "0", "1", "2", "13", "456", "12", "3", "1", "0" };

        /// <summary>편집 창에서 부르는 이름.</summary>
        public static readonly string[] Names = { "X-정확도", "정확도", "진행도", "타일 BPM", "지금 BPM", "콤보", "진행도 (시작 - 지금)", "음악 시간", "맵 시간", "피치", "FPS", "맵 KPS", "최대 X-정확도", "과부하", "너무 빠름", "빠름!", "빠름", "정확", "느림", "느림!", "너무 느림", "놓침" };

        static readonly Dictionary<string, int> byKey = Index();
        static Dictionary<string, int> Index() { var d = new Dictionary<string, int>(); for (int i = 0; i < Count; i++) d[Keys[i]] = i; return d; }

        /// <summary>이 통계 칸이 보여주는 게임 정보 번호. 보통 통계 칸이면 -1.</summary>
        public static int KindOf(object raw) { return Find(J.Str(raw, "info")); }
        public static int Find(string key) { int i; return key != null && byKey.TryGetValue(key, out i) ? i : -1; }

        public static string Label(int kind) { return Labels[kind]; }
        public static string Sample(int kind) { return Samples[kind]; }

        /// <summary>100%일 때 숫자 색 (fullColor). 안 정했으면 null.</summary>
        public static RGBA? FullColor(object raw) { string c = J.Str(raw, "fullColor"); return string.IsNullOrEmpty(c) ? (RGBA?)null : Css.ParseOr(c, Gold); }
        public static readonly RGBA Gold = Css.Rgba(255, 218, 0, 1);
        public static string FullSample(int kind) { return kind == Range ? "30.00% - 100.00%" : "100.00%"; }

        /// <summary>판정 칸의 숫자 색 (키 판정 색과 같은 색).</summary>
        public static RGBA Color(int kind) { return kind < Judge0 ? RGBA.White : Judge.Colors[Judge.KindOf(kind == Judge0 + 4 ? "Perfect" : Keys[kind].Substring(1))]; }

        // ── 지금 값 ──
        /// <summary>100%가 있는 값인지 (100%일 때 색을 따로 정할 수 있어요).</summary>
        public static bool HasFull(int kind) { return kind == XAcc || kind == Acc || kind == Progress || kind == Range || kind == MaxXAcc; }
        /// <summary>지금 100% 이상인지.</summary>
        public bool Full(int kind) { return kind == Range ? last[kind] != long.MinValue && last[kind] % 100000 >= 10000 : HasFull(kind) && last[kind] >= 10000; }

        readonly string[] text = new string[Count]; readonly long[] last = new long[Count];

        public GameInfoText() { Clear(); }

        /// <summary>플레이 중이 아닐 때.</summary>
        public void Clear() { for (int i = 0; i < Count; i++) { text[i] = "-"; last[i] = long.MinValue; } }
        public string Text(int kind) { return text[kind]; }

        /// <summary>글자는 보이는 숫자가 바뀔 때만 새로 만들어요.</summary>
        void Put(int kind, long n, string format, double div)
        {
            if (last[kind] == n) return;
            last[kind] = n; text[kind] = (n / div).ToString(format, CultureInfo.InvariantCulture);
        }

        public void Number(int kind, int n) { Put(kind, n, "0", 1); }

        /// <summary>0~1 → 0.00%. 아직 한 번도 안 쳤을 때(숫자가 아님)는 100%. 정확도는 100%를 넘을 수도 있어요.</summary>
        public void Percent(int kind, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) v = 1;
            Put(kind, (long)Math.Round(Math.Max(0, v) * 10000, MidpointRounding.AwayFromZero), "0.00'%'", 100);
        }

        public void Bpm(int kind, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0 || v > 1e9) return;
            Put(kind, (long)Math.Round(v * 100, MidpointRounding.AwayFromZero), "0.##", 100);
        }

        /// <summary>'시작 - 지금' (둘 다 0~1). 처음부터 시작했으면 지금 값만.</summary>
        public void FromTo(int kind, double from, double to)
        {
            long a = (long)Math.Round(from * 10000, MidpointRounding.AwayFromZero), b = (long)Math.Round(to * 10000, MidpointRounding.AwayFromZero), n = a * 100000 + b;
            if (last[kind] == n) return;
            last[kind] = n; text[kind] = a > 0 ? Pct(a) + " - " + Pct(b) : Pct(b);
        }

        static string Pct(long n) { return (n / 100.0).ToString("0.00'%'", CultureInfo.InvariantCulture); }

        /// <summary>'지금 / 전체' (초).</summary>
        public void Time(int kind, double now, double all)
        {
            long a = Sec(now), b = Sec(all), n = a * 1000000 + b;
            if (last[kind] == n) return;
            last[kind] = n; text[kind] = Clock(a) + " / " + Clock(b);
        }

        static long Sec(double s) { return double.IsNaN(s) || s <= 0 ? 0 : (long)Math.Min(359999, s); }
        public static string Clock(long s) { return s >= 3600 ? s / 3600 + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00") : s / 60 + ":" + (s % 60).ToString("00"); }

        /// <summary>1 → 100%. 소수는 있을 때만 (112.5%).</summary>
        public void Ratio(int kind, double v) { if (!double.IsNaN(v) && v >= 0 && v < 1e6) Put(kind, (long)Math.Round(v * 1000, MidpointRounding.AwayFromZero), "0.#'%'", 10); }

        /// <summary>첫 타일 0% ~ 마지막 타일 100%.</summary>
        public static double ProgressOf(int tile, int tiles) { return tiles < 2 ? 0 : Math.Max(0, Math.Min(1, tile / (double)(tiles - 1))); }
    }

    /// <summary>콤보: 이어서 '정확'하게 친 수. 게임이 쌓아 둔 판정 기록에서 새로 늘어난 것만 봐요 (체크포인트로 돌아가면 줄어들어서 처음부터 다시).</summary>
    public sealed class ComboCounter
    {
        object list; int seen;
        public int Value { get; private set; }

        /// <summary>1 이어짐, 0 상관없음, -1 끊김.</summary>
        public static int Effect(string margin)
        {
            switch (margin)
            {
                case "Perfect": case "PerfectMinus": case "XPerfect": case "PerfectPlus": case "Auto": return 1;
                case "Midspin": case "Multipress": return 0;
                default: return -1;
            }
        }

        /// <summary>owner: 기록 목록 (바뀌면 새 판), n: 개수, effect: i번째 판정이 콤보에 주는 영향.</summary>
        public void Update(object owner, int n, Func<int, int> effect)
        {
            if (ReferenceEquals(owner, list) && n == seen) return;
            if (!ReferenceEquals(owner, list) || n < seen)
            {
                int c = 0;
                for (int i = n - 1; i >= 0; i--) { int k = effect(i); if (k < 0) break; c += k; }
                Value = c;
            }
            else for (int i = seen; i < n; i++) { int k = effect(i); if (k < 0) Value = 0; else Value += k; }
            list = owner; seen = n;
        }

        public void Reset() { list = null; seen = 0; Value = 0; }
    }
}
