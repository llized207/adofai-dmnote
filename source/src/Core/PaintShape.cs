// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    public struct PaintStop { public float P; public byte R, G, B; }

    /// <summary>그림판 도형: 네모·세모·별·다각형·N각별 + 모서리마다 라운딩. 값은 안 바뀌고, 고칠 때마다 새로 만들어요.</summary>
    public sealed class PaintShape
    {
        public readonly string Kind;          // rect, triangle, star, poly (5각형부터)
        public readonly int N;                // 각의 수 (별은 뾰족한 끝의 수)
        public const int MinN = 3, MaxN = 50;
        public readonly float X, Y, W, H;
        public readonly float[] Round;        // 모서리마다 0~1 (1 = 옆 모서리와의 가운데까지)
        public readonly byte R, G, B;
        public PaintStop[] Stops { get; private set; } // 그라데이션 (P 순서대로, 2개 이상). null이면 단색
        public float Angle { get; private set; }       // CSS처럼: 0 위로, 90 오른쪽, 180 아래로

        public PaintShape(string kind, float x, float y, float w, float h, float[] round, byte r, byte g, byte b, int n = 0)
        {
            Kind = kind == "triangle" || kind == "star" || kind == "poly" ? kind : "rect";
            N = n <= 0 ? 5 : Math.Max(MinN, Math.Min(MaxN, n));
            if (Kind == "poly" && N < 5) Kind = N == 3 ? "triangle" : "rect";
            if (Kind == "triangle") N = 3; else if (Kind == "rect") N = 4;
            X = x; Y = y; W = Math.Max(1, w); H = Math.Max(1, h); R = r; G = g; B = b;
            Round = new float[Kind == "star" ? N * 2 : N];
            if (round != null) for (int i = 0; i < Round.Length && i < round.Length; i++) Round[i] = Math.Max(0, Math.Min(1, round[i]));
        }

        PaintShape Same(PaintShape from) { Stops = from.Stops; Angle = from.Angle; return this; }

        /// <summary>그라데이션 넣기 (stops가 null이면 단색으로).</summary>
        public PaintShape Gradient(PaintStop[] stops, float angle)
        {
            var s = (PaintShape)MemberwiseClone();
            s.Stops = stops != null && stops.Length >= 2 ? stops : null;
            s.Angle = angle;
            return s;
        }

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
            };
        }

        /// <summary>각의 수 바꾸기. 별은 N각별, 나머지는 N각형. 라운딩은 모두 같았으면 그대로, 따로 줬으면 0부터.</summary>
        public PaintShape Sides(int n)
        {
            float v = Round[0];
            foreach (var q in Round) if (q != v) { v = 0; break; }
            return new PaintShape(Kind == "star" ? "star" : "poly", X, Y, W, H, null, R, G, B, n).Same(this).Rounded(v, null);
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

        public PaintShape Box(float x, float y, float w, float h) { return new PaintShape(Kind, x, y, w, h, Round, R, G, B, N).Same(this); }
        public PaintShape Color(byte r, byte g, byte b) { return new PaintShape(Kind, X, Y, W, H, Round, r, g, b, N).Same(this); }
        /// <summary>고른 모서리만 (비었으면 전부) 라운딩.</summary>
        public PaintShape Rounded(float v, ICollection<int> only)
        {
            var q = (float[])Round.Clone();
            for (int i = 0; i < q.Length; i++) if (only == null || only.Count == 0 || only.Contains(i)) q[i] = v;
            return new PaintShape(Kind, X, Y, W, H, q, R, G, B, N).Same(this);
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
