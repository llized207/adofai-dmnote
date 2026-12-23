// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>T: 투명한 정도 (0 = 불투명). 그림판 도형은 안 쓰고 텍스트만 써요.</summary>
    public struct PaintStop { public float P; public byte R, G, B, T; }

    /// <summary>색 하나 또는 그라데이션. 값은 안 바뀌어요.</summary>
    public sealed class PaintFill
    {
        public readonly byte R, G, B, T;
        public readonly PaintStop[] Stops; // P 순서대로, 2개 이상. null이면 단색
        public readonly float Angle;       // CSS처럼: 0 위로, 90 오른쪽, 180 아래로

        public PaintFill(byte r, byte g, byte b, PaintStop[] stops = null, float angle = 0, byte t = 0)
        {
            R = r; G = g; B = b; T = t; Angle = angle;
            Stops = stops != null && stops.Length >= 2 ? stops : null;
        }
        public PaintFill Color(byte r, byte g, byte b) { return new PaintFill(r, g, b, Stops, Angle); }
        public PaintFill Gradient(PaintStop[] stops, float angle) { return new PaintFill(R, G, B, stops, angle, T); }
        public PaintFill Faded(float o)
        {
            Func<byte, byte> f = t => (byte)(255 - (255 - t) * o + 0.5f);
            PaintStop[] st = null;
            if (Stops != null) { st = (PaintStop[])Stops.Clone(); for (int i = 0; i < st.Length; i++) st[i].T = f(st[i].T); }
            return new PaintFill(R, G, B, st, Angle, f(T));
        }
        public bool Same(PaintFill o)
        {
            if ((Stops == null) != (o.Stops == null)) return false;
            if (Stops == null) return R == o.R && G == o.G && B == o.B && T == o.T;
            if (Angle != o.Angle || Stops.Length != o.Stops.Length) return false;
            for (int i = 0; i < Stops.Length; i++) { var a = Stops[i]; var b = o.Stops[i]; if (a.P != b.P || a.R != b.R || a.G != b.G || a.B != b.B || a.T != b.T) return false; }
            return true;
        }
        public bool SeeThrough { get { if (Stops == null) return T > 0; foreach (var s in Stops) if (s.T > 0) return true; return false; } }

        public static PaintStop At(PaintStop[] st, float t)
        {
            int i = 0;
            while (i < st.Length - 1 && t > st[i + 1].P) i++;
            if (t <= st[0].P) i = 0;
            var a = st[i]; var b = st[Math.Min(i + 1, st.Length - 1)];
            float d = b.P - a.P, k = d > 1e-6f ? Math.Max(0, Math.Min(1, (t - a.P) / d)) : t > a.P ? 1 : 0;
            return new PaintStop
            {
                P = t, R = (byte)(a.R + (b.R - a.R) * k + 0.5f), G = (byte)(a.G + (b.G - a.G) * k + 0.5f), B = (byte)(a.B + (b.B - a.B) * k + 0.5f),
                T = (byte)(a.T + (b.T - a.T) * k + 0.5f),
            };
        }
    }

    /// <summary>그림판 도형: 네모·세모·별·다각형·N각별 + 모서리마다 라운딩 + 외각선·그림자. 값은 안 바뀌고, 고칠 때마다 새로 만들어요.</summary>
    public sealed partial class PaintShape
    {
        public string Kind { get; private set; }          // rect, triangle, star, poly (5각형부터)
        public int N { get; private set; }                // 각의 수 (별은 뾰족한 끝의 수)
        public const int MinN = 3, MaxN = 50;
        public float X { get; private set; }
        public float Y { get; private set; }
        public float W { get; private set; }
        public float H { get; private set; }
        public float[] Round { get; private set; }        // 모서리마다 0~1 (1 = 옆 모서리와의 가운데까지)
        public PaintFill Fill { get; private set; }
        public bool NoFill { get; private set; }          // 속이 빈 도형 (외각선만)
        // 외각선: 도형 안쪽으로 LineW px (0 = 없음)
        public PaintFill Line { get; private set; }
        public float LineW { get; private set; }
        // 그림자 (ShadowA 0 = 없음)
        public PaintFill Shadow { get; private set; }
        public float ShadowA { get; private set; }
        public float ShadowBlur { get; private set; }
        public int ShadowX { get; private set; }
        public int ShadowY { get; private set; }

        public byte R { get { return Fill.R; } }
        public byte G { get { return Fill.G; } }
        public byte B { get { return Fill.B; } }
        public PaintStop[] Stops { get { return Fill.Stops; } }
        public float Angle { get { return Fill.Angle; } }

        public PaintShape(string kind, float x, float y, float w, float h, float[] round, byte r, byte g, byte b, int n = 0)
        {
            Kind = kind == "triangle" || kind == "star" || kind == "poly" ? kind : "rect";
            N = n <= 0 ? 5 : Math.Max(MinN, Math.Min(MaxN, n));
            if (Kind == "poly" && N < 5) Kind = N == 3 ? "triangle" : "rect";
            if (Kind == "triangle") N = 3; else if (Kind == "rect") N = 4;
            X = x; Y = y; W = Math.Max(1, w); H = Math.Max(1, h);
            Fill = new PaintFill(r, g, b); Line = new PaintFill(255, 255, 255); Shadow = new PaintFill(0, 0, 0);
            Round = new float[Kind == "star" ? N * 2 : N];
            if (round != null) for (int i = 0; i < Round.Length && i < round.Length; i++) Round[i] = Math.Max(0, Math.Min(1, round[i]));
        }

        /// <summary>자리(정수 px)만 다르고 모양은 똑같은지.</summary>
        public bool SameLook(PaintShape o)
        {
            float dx = X - o.X, dy = Y - o.Y;
            return Kind == o.Kind && N == o.N && W == o.W && H == o.H && Round == o.Round && Fill == o.Fill && NoFill == o.NoFill && Line == o.Line && LineW == o.LineW
                && Shadow == o.Shadow && ShadowA == o.ShadowA && ShadowBlur == o.ShadowBlur && ShadowX == o.ShadowX && ShadowY == o.ShadowY
                && u == o.u && lay == o.lay && parts == o.parts && Size == o.Size && Math.Abs(dx - Math.Round(dx)) < 1e-4 && Math.Abs(dy - Math.Round(dy)) < 1e-4
                && Math.Floor(X) - Math.Floor(o.X) == Math.Round(dx) && Math.Floor(Y) - Math.Floor(o.Y) == Math.Round(dy);
        }

        PaintShape Copy() { return (PaintShape)MemberwiseClone(); }

        public PaintShape Box(float x, float y, float w, float h) { var s = Copy(); if (s.Text != null) { s.X = x; s.Y = y; return s; } s.X = x; s.Y = y; s.W = Math.Max(1, w); s.H = Math.Max(1, h); return s; }
        public PaintShape Color(byte r, byte g, byte b) { return With(0, Fill.Color(r, g, b)); }
        public PaintShape Gradient(PaintStop[] stops, float angle) { return With(0, Fill.Gradient(stops, angle)); }

        /// <summary>칠하는 곳: 0 채우기, 1 외각선, 2 그림자.</summary>
        public PaintFill Part(int i) { return i == 1 ? Line : i == 2 ? Shadow : Fill; }
        public PaintShape With(int i, PaintFill f) { if (parts != null) return Each(p => p.With(i, f)); var s = Copy(); if (i == 1) s.Line = f; else if (i == 2) s.Shadow = f; else s.Fill = f; return s; }
        public PaintShape Outline(float w, bool noFill) { if (parts != null) return Each(p => p.Outline(w, noFill)); var s = Copy(); s.LineW = Math.Max(0, w); s.NoFill = noFill; return s; }
        public PaintShape Shade(float a, float blur, int x, int y)
        {
            if (parts != null) return Each(p => p.Shade(a, blur, x, y));
            var s = Copy();
            s.ShadowA = Math.Max(0, Math.Min(1, a)); s.ShadowBlur = Math.Max(0, Math.Min(200, blur)); s.ShadowX = x; s.ShadowY = y;
            return s;
        }

        /// <summary>고른 모서리만 (비었으면 전부) 라운딩.</summary>
        public PaintShape Rounded(float v, ICollection<int> only)
        {
            var s = Copy();
            s.Round = (float[])Round.Clone();
            for (int i = 0; i < s.Round.Length; i++) if (only == null || only.Count == 0 || only.Contains(i)) s.Round[i] = v;
            return s;
        }

        /// <summary>각의 수 바꾸기. 별은 N각별, 나머지는 N각형. 라운딩은 모두 같았으면 그대로, 따로 줬으면 0부터.</summary>
        public PaintShape Sides(int n)
        {
            float v = Round[0];
            foreach (var q in Round) if (q != v) { v = 0; break; }
            var t = new PaintShape(Kind == "star" ? "star" : "poly", X, Y, W, H, null, 0, 0, 0, n);
            var s = Copy();
            s.Kind = t.Kind; s.N = t.N; s.Round = t.Round;
            return s.Rounded(v, null);
        }

        List<float> Raw()
        {
            if (Kind != "poly" && (Kind != "star" || N == 5)) return PaintDoc.Shape(Kind, X, Y, W, H);
            // 상자에 꽉 차는 원 위에 (상자가 정사각형이면 정다각형). 별·홀수는 뾰족한 쪽이, 짝수 다각형은 평평한 쪽이 위
            var p = new List<float>();
            bool star = Kind == "star";
            double dip = N == 3 ? 0.3 : N == 4 ? 0.38 : 0.5;
            int c = star ? N * 2 : N;
            for (int i = 0; i < c; i++)
            {
                double a = Math.PI * 2 * i / c - Math.PI / 2 + (!star && N % 2 == 0 ? Math.PI / N : 0), r = star && i % 2 == 1 ? dip : 1;
                p.Add((float)(X + W * (0.5 + 0.5 * r * Math.Cos(a)))); p.Add((float)(Y + H * (0.5 + 0.5 * r * Math.Sin(a))));
            }
            return p;
        }

        /// <summary>모양의 점들. mids를 주면 모서리마다 (꼭짓점 x,y, 보이는 모서리 가운데 x,y)도 담아요.</summary>
        public List<float> Points(List<float> mids = null)
        {
            var p = Raw();
            var o = new List<float>();
            int n = p.Count / 2;
            for (int i = 0; i < n; i++)
            {
                double vx = p[i * 2], vy = p[i * 2 + 1];
                int a = (i + n - 1) % n, b = (i + 1) % n;
                double ax = p[a * 2] - vx, ay = p[a * 2 + 1] - vy, bx = p[b * 2] - vx, by = p[b * 2 + 1] - vy;
                double la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by);
                double d = Round[i] * Math.Min(la, lb) / 2; // 꼭짓점에서 둥글기가 시작되는 곳까지
                double mx = vx, my = vy;
                if (d < 0.01) { o.Add((float)vx); o.Add((float)vy); }
                else
                {
                    ax /= la; ay /= la; bx /= lb; by /= lb;
                    double half = Math.Acos(Math.Max(-1, Math.Min(1, ax * bx + ay * by))) / 2;
                    double sx = ax + bx, sy = ay + by, sl = Math.Sqrt(sx * sx + sy * sy);
                    if (sl < 1e-6 || half < 1e-4) { o.Add((float)vx); o.Add((float)vy); }
                    else
                    {
                        double r = d * Math.Tan(half), cx = vx + sx / sl * d / Math.Cos(half), cy = vy + sy / sl * d / Math.Cos(half);
                        double qx = vx + ax * d - cx, qy = vy + ay * d - cy, ex = vx + bx * d - cx, ey = vy + by * d - cy;
                        double sweep = (Math.PI - 2 * half) * (qx * ey - qy * ex < 0 ? -1 : 1);
                        int steps = Math.Max(2, Math.Min(96, (int)Math.Ceiling(Math.Abs(sweep) * Math.Sqrt(r) * 1.6)));
                        for (int k = 0; k <= steps; k++)
                        {
                            double t = sweep * k / steps, c = Math.Cos(t), s = Math.Sin(t);
                            o.Add((float)(cx + qx * c - qy * s)); o.Add((float)(cy + qx * s + qy * c));
                        }
                        mx = cx - sx / sl * r; my = cy - sy / sl * r;
                    }
                }
                if (mids != null) { mids.Add((float)vx); mids.Add((float)vy); mids.Add((float)mx); mids.Add((float)my); }
            }
            return o;
        }
    }
}
