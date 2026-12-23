// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>그림판 도형: 네모·세모·별 + 모서리마다 라운딩. 값은 안 바뀌고, 고칠 때마다 새로 만들어요.</summary>
    public sealed class PaintShape
    {
        public readonly string Kind;          // rect, triangle, star
        public readonly float X, Y, W, H;
        public readonly float[] Round;        // 모서리마다 0~1 (1 = 옆 모서리와의 가운데까지)
        public readonly byte R, G, B;

        public PaintShape(string kind, float x, float y, float w, float h, float[] round, byte r, byte g, byte b)
        {
            Kind = kind == "triangle" || kind == "star" ? kind : "rect";
            X = x; Y = y; W = Math.Max(1, w); H = Math.Max(1, h); R = r; G = g; B = b;
            Round = new float[Count(Kind)];
            if (round != null) for (int i = 0; i < Round.Length && i < round.Length; i++) Round[i] = Math.Max(0, Math.Min(1, round[i]));
        }

        public static int Count(string kind) { return kind == "triangle" ? 3 : kind == "star" ? 10 : 4; }

        public PaintShape Box(float x, float y, float w, float h) { return new PaintShape(Kind, x, y, w, h, Round, R, G, B); }
        public PaintShape Color(byte r, byte g, byte b) { return new PaintShape(Kind, X, Y, W, H, Round, r, g, b); }
        /// <summary>고른 모서리만 (비었으면 전부) 라운딩.</summary>
        public PaintShape Rounded(float v, ICollection<int> only)
        {
            var q = (float[])Round.Clone();
            for (int i = 0; i < q.Length; i++) if (only == null || only.Count == 0 || only.Contains(i)) q[i] = v;
            return new PaintShape(Kind, X, Y, W, H, q, R, G, B);
        }

        /// <summary>모양의 점들. mids를 주면 모서리마다 (꼭짓점 x,y, 보이는 모서리 가운데 x,y)도 담아요.</summary>
        public List<float> Points(List<float> mids = null)
        {
            var p = PaintDoc.Shape(Kind, X, Y, W, H);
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
