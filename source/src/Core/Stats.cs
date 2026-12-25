// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>카운터(숫자) 설정. DM Note normalizeCounterSettings 와 같은 기본값.</summary>
    public sealed class CounterSettings
    {
        public bool Enabled = true;
        public string Placement = "inside";   // inside / outside
        public string Align = "bottom";       // top / bottom / left / right
        public string AlignMode = "center";   // center / between
        public string Side;                   // 이름·숫자를 붙일 쪽 (이 모드 전용: counter.alignSide = left / right). 없으면 AlignMode대로
        public RGBA FillIdle = Css.Rgba(237, 238, 242, 0.78f);
        public RGBA FillActive = Css.Rgba(20, 20, 24, 0.9f);
        public float Gap = 4;
        public float FontSize = 11;
        public string FontFamily;
        public bool Bold;
        public bool Italic;
        public bool AnimEnabled;
        public ShadowSpec Shadow;  // 숫자 그림자 (이 모드 전용: counter.textShadow)
        public LineSpec Line;      // 숫자 테두리 (이 모드 전용: counter.textOutline)
        public Easing AnimEase = Easing.Parse("cubic-bezier(0.25, 0.46, 0.45, 0.94)");
        public float AnimScale = 1.1f;
        public float AnimMs = 300;

        /// <summary>눌렀을 때 카운터 설정 (이 모드 전용: counter.active에 다른 값만). 없으면 null.</summary>
        public static CounterSettings ParseActive(object o)
        {
            var m = Merged(o);
            return m != null ? Parse(m) : null;
        }

        /// <summary>counter에 counter.active를 덮어쓴 사본. 따로 정한 게 없으면 null.</summary>
        public static Dictionary<string, object> Merged(object o)
        {
            var d = o as Dictionary<string, object>;
            var a = J.Obj(d, "active");
            if (a == null || a.Count == 0) return null;
            var m = new Dictionary<string, object>(d);
            foreach (var kv in a) m[kv.Key] = kv.Value;
            return m;
        }

        public static CounterSettings Parse(object o)
        {
            var c = new CounterSettings();
            if (!(o is Dictionary<string, object>)) return c;
            c.Enabled = J.Bool(o, "enabled", true);
            c.Placement = J.Str(o, "placement", "inside");
            c.Align = J.Str(o, "align", "bottom");
            c.AlignMode = J.Str(o, "alignMode", "center");
            c.Side = J.Str(o, "alignSide"); if (c.Side != "left" && c.Side != "right") c.Side = null;
            var fill = J.Raw(o, "fill");
            c.FillIdle = Css.ParseOr(J.Str(fill, "idle"), c.FillIdle);
            c.FillActive = Css.ParseOr(J.Str(fill, "active"), c.FillActive);
            var gi = Gradient.Parse(J.Raw(o, "fillIdleGradient"));
            if (gi != null) c.FillIdle = gi.Average();
            var ga = Gradient.Parse(J.Raw(o, "fillActiveGradient"));
            if (ga != null) c.FillActive = ga.Average();
            double? gap = J.NumOpt(o, "gap");
            if (gap.HasValue) c.Gap = (float)gap.Value; // 마이너스도 돼요 (글자와 숫자를 겹치게)
            c.FontSize = J.Num(o, "fontSize", 11);
            c.FontFamily = J.Str(o, "fontFamily");
            if (string.IsNullOrEmpty(c.FontFamily)) c.FontFamily = null;
            // 굵기: fontBold 없이 fontWeight 700 이면 예전 형식 (400 + 굵게)
            bool? fb = J.BoolOpt(o, "fontBold");
            double? fw = J.NumOpt(o, "fontWeight");
            float weight = fw.HasValue ? (float)fw.Value : 500;
            bool bold = fb ?? (fw.HasValue && Math.Abs(fw.Value - 700) < 0.5);
            if (!fb.HasValue && fw.HasValue && Math.Abs(fw.Value - 700) < 0.5) weight = 400;
            c.Bold = weight + (bold ? 300 : 0) >= 600;
            c.Italic = J.Bool(o, "fontItalic", false);
            bool sp;
            c.Shadow = KeyStyle.ParseShadow(J.Raw(o, "textShadow"), out sp);
            c.Line = LineSpec.Parse(J.Raw(o, "textOutline"));
            var an = J.Raw(o, "animation");
            if (an != null)
            {
                c.AnimEnabled = J.Bool(an, "enabled", false);
                var bz = J.Arr(an, "bezier");
                if (bz != null && bz.Count == 4)
                {
                    var v = new string[4];
                    for (int i = 0; i < 4; i++) v[i] = Convert.ToString(bz[i], System.Globalization.CultureInfo.InvariantCulture);
                    c.AnimEase = Easing.Parse("cubic-bezier(" + string.Join(",", v) + ")");
                }
                c.AnimScale = J.Num(an, "scale", 1.1f);
                c.AnimMs = Math.Max(1, Math.Min(5000, J.Num(an, "durationMs", 300)));
            }
            return c;
        }
    }

    /// <summary>KPS·AVG·MAX·Total. DM Note keyStatsService 와 같은 계산.</summary>
    public sealed class StatsTracker
    {
        readonly Queue<double> presses = new Queue<double>();
        double nextSample = -1;
        long kpsSum;
        int kpsCount;
        public int Kps, KpsMax, KpsAvg;
        public int Total;

        /// <summary>키 이름별 누른 횟수 (지금 탭). Total = 합.</summary>
        public readonly Dictionary<string, int> KeyCounts = new Dictionary<string, int>();

        public void Press(double t) { presses.Enqueue(t); }

        public void CountKey(string name)
        {
            int n;
            KeyCounts.TryGetValue(name, out n);
            KeyCounts[name] = n + 1;
            if (Total < int.MaxValue) Total++;
            Dirty = true;
        }

        /// <summary>직접 적을 수 있는 가장 큰 횟수.</summary>
        public const int MaxSet = 99999999;

        public int CountOf(string name)
        {
            int n;
            return name != null && KeyCounts.TryGetValue(name, out n) ? n : 0;
        }

        /// <summary>키 하나의 누른 횟수를 직접 정해요. Total은 다시 더해요.</summary>
        public void SetCount(string name, int n)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (n <= 0) KeyCounts.Remove(name); else KeyCounts[name] = Math.Min(n, MaxSet);
            SumTotal();
            Dirty = true;
        }

        void SumTotal()
        {
            long t = 0;
            foreach (var v in KeyCounts.Values) t += v;
            Total = (int)Math.Min(int.MaxValue, t);
        }

        /// <summary>적은 글자를 횟수로 ("12,345"도 돼요). 숫자가 아니면 -1, 너무 크면 MaxSet.</summary>
        public static int ParseCount(string s)
        {
            long n = 0; int digits = 0;
            foreach (char c in s ?? "")
            {
                if (c == ',' || c == ' ') continue;
                if (c < '0' || c > '9') return -1;
                n = Math.Min(MaxSet, n * 10 + (c - '0')); digits++;
            }
            return digits == 0 ? -1 : (int)n;
        }

        /// <summary>게임 정보 칸의 글자들 (정확도·BPM 등). 게임에 하나뿐인 값이라 모든 키뷰어가 같이 써요.</summary>
        public static readonly GameInfoText Info = new GameInfoText();

        public bool Dirty;

        public void LoadCounts(Dictionary<string, int> counts)
        {
            KeyCounts.Clear();
            Total = 0;
            if (counts == null) return;
            foreach (var kv in counts) KeyCounts[kv.Key] = kv.Value;
            SumTotal();
        }

        public void ResetAll()
        {
            KeyCounts.Clear();
            Total = 0;
            presses.Clear();
            kpsSum = 0; kpsCount = 0; KpsMax = 0; KpsAvg = 0; Kps = 0;
            Dirty = true;
        }

        public void Tick(double now)
        {
            while (presses.Count > 0 && presses.Peek() < now - 1.0) presses.Dequeue();
            Kps = presses.Count;
            if (nextSample < 0) nextSample = now;
            // 0.05초마다 표본 (AVG·MAX)
            int guard = 0;
            while (now >= nextSample && guard++ < 100)
            {
                nextSample += 0.05;
                if (Kps > KpsMax) KpsMax = Kps;
                if (Kps > 0) { kpsSum += Kps; kpsCount++; }
            }
            if (guard >= 100) nextSample = now + 0.05;
            KpsAvg = kpsCount > 0 ? (int)Math.Round((double)kpsSum / kpsCount, MidpointRounding.AwayFromZero) : 0;
        }

        public int Value(string statType)
        {
            switch (statType)
            {
                case "kpsAvg": return KpsAvg;
                case "kpsMax": return KpsMax;
                case "total": return Total;
                default: return Kps;
            }
        }

        public static string Label(string statType)
        {
            switch (statType)
            {
                case "kpsAvg": return "AVG";
                case "kpsMax": return "MAX";
                case "total": return "Total";
                default: return "KPS";
            }
        }
    }
}
