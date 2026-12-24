// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 손으로 알려 주는 누끼: 둘러 그린 선(Outline)과 남길 곳·지울 곳 칠하기(Stroke).
    /// 색 분포(물체/배경)와 색 경계를 보고 GridCut으로 가장 그럴듯한 경계를 찾은 뒤, 원래 크기의 그림에 맞춰 다듬어요.
    /// 결과는 모두 "남기는 정도"(0~1, W×H).
    /// </summary>
    public static class CutHint
    {
        // ── 색 분포: RGB 16×16×16 칸 ──
        sealed class Colors
        {
            const int N = 16; float[] h = new float[N * N * N]; float sum;
            public void Add(float r, float g, float b, float k)
            {
                // 가까운 8칸에 나눠 담아요
                r = r * N - 0.5f; g = g * N - 0.5f; b = b * N - 0.5f; int x = (int)Math.Floor(r), y = (int)Math.Floor(g), z = (int)Math.Floor(b); r -= x; g -= y; b -= z;
                for (int i = 0; i < 8; i++)
                {
                    int X = C(x + (i & 1)), Y = C(y + (i >> 1 & 1)), Z = C(z + (i >> 2));
                    h[(X * N + Y) * N + Z] += k * ((i & 1) == 0 ? 1 - r : r) * ((i >> 1 & 1) == 0 ? 1 - g : g) * ((i >> 2) == 0 ? 1 - b : b);
                }
                sum += k;
            }
            static int C(int v) { return v < 0 ? 0 : v >= N ? N - 1 : v; }
            public bool Any { get { return sum > 0.5f; } }
            public void Done()
            {
                foreach (int st in new[] { 1, N, N * N })
                {
                    var o = new float[h.Length];
                    for (int i = 0; i < h.Length; i++) { int c = i / st % N; o[i] = h[i] * 0.6f + (c > 0 ? h[i - st] : h[i]) * 0.2f + (c < N - 1 ? h[i + st] : h[i]) * 0.2f; }
                    h = o;
                }
                float s = Math.Max(1e-6f, sum); for (int i = 0; i < h.Length; i++) h[i] /= s;
            }
            public float At(float r, float g, float b) { return h[(C((int)(r * N)) * N + C((int)(g * N))) * N + C((int)(b * N))]; }
        }

        /// <summary>작게 줄인 창: 색 + 창 자리.</summary>
        sealed class Win { public int X, Y, W, H, w, h; public float K; public float[] Rgb; public byte[] Px; }

        static Win Window(byte[] px, int W, int H, float x0, float y0, float x1, float y1, int side)
        {
            var o = new Win { X = Math.Max(0, (int)Math.Floor(x0)), Y = Math.Max(0, (int)Math.Floor(y0)) };
            o.W = Math.Min(W, (int)Math.Ceiling(x1)) - o.X; o.H = Math.Min(H, (int)Math.Ceiling(y1)) - o.Y;
            if (o.W < 2 || o.H < 2) return null;
            o.Px = new byte[o.W * o.H * 4];
            for (int y = 0; y < o.H; y++) Buffer.BlockCopy(px, ((o.Y + y) * W + o.X) * 4, o.Px, y * o.W * 4, o.W * 4);
            float k = Math.Min(1f, (float)side / Math.Max(o.W, o.H));
            o.w = Math.Max(2, (int)Math.Round(o.W * k)); o.h = Math.Max(2, (int)Math.Round(o.H * k)); o.K = k;
            o.Rgb = Cutout.Shrink(o.Px, o.W, o.H, o.w, o.h);
            return o;
        }

        /// <summary>창 크기 지도를 작은 크기로 (칸 평균).</summary>
        static float[] Down(float[] s, int W, int H, int w, int h)
        {
            if (w == W && h == H) return (float[])s.Clone();
            var d = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int x0 = x * W / w, x1 = Math.Max(x0 + 1, (x + 1) * W / w), y0 = y * H / h, y1 = Math.Max(y0 + 1, (y + 1) * H / h);
                    float a = 0; for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) a += s[j * W + i];
                    d[y * w + x] = a / ((x1 - x0) * (y1 - y0));
                }
            return d;
        }

        /// <summary>true 칸까지의 거리 (칸 단위, 대각선 1.4).</summary>
        static float[] Far(Func<int, bool> on, int w, int h)
        {
            var d = new float[w * h];
            for (int i = 0; i < d.Length; i++) d[i] = on(i) ? 0 : 1e6f;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; float v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + 1); if (y > 0) { v = Math.Min(v, d[i - w] + 1); if (x > 0) v = Math.Min(v, d[i - w - 1] + 1.414f); if (x < w - 1) v = Math.Min(v, d[i - w + 1] + 1.414f); }
                    d[i] = v;
                }
            for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x; float v = d[i];
                    if (x < w - 1) v = Math.Min(v, d[i + 1] + 1); if (y < h - 1) { v = Math.Min(v, d[i + w] + 1); if (x < w - 1) v = Math.Min(v, d[i + w + 1] + 1.414f); if (x > 0) v = Math.Min(v, d[i + w - 1] + 1.414f); }
                    d[i] = v;
                }
            return d;
        }

        const float Hard = 1e4f;

        /// <summary>side: 물체일수록 +. link: 경계를 만드는 값의 크기.</summary>
        static bool[] Cut(Win g, float[] side, float link, Func<bool> stop)
        {
            int w = g.w, h = g.h; var I = g.Rgb;
            var c = new GridCut(w, h);
            int[] dx = { 1, 0, 1, -1 }, dy = { 0, 1, 1, 1 };
            // 그림 전체의 평균 색 차이에 맞춰 "경계"로 볼 정도를 정해요
            double sum = 0; int cnt = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x + 1 < w; x++) { sum += D2(I, y * w + x, y * w + x + 1); cnt++; }
            float beta = (float)(1 / Math.Max(2e-4, 2 * sum / Math.Max(1, cnt)));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; c.Side(i, side[i]);
                    for (int d = 0; d < 4; d++)
                    {
                        int X = x + dx[d], Y = y + dy[d]; if (X < 0 || X >= w || Y >= h) continue;
                        c.Link(i, d, link * (d < 2 ? 1f : 0.707f) * (0.02f + (float)Math.Exp(-beta * D2(I, i, Y * w + X))));
                    }
                }
            return c.Solve(stop);
        }
        static float D2(float[] I, int a, int b) { a *= 3; b *= 3; float r = I[a] - I[b], g = I[a + 1] - I[b + 1], z = I[a + 2] - I[b + 2]; return r * r + g * g + z * z; }

        static float Ratio(Colors f, Colors b, float[] I, int i)
        {
            float p = f.At(I[i * 3], I[i * 3 + 1], I[i * 3 + 2]) + 2e-5f, q = b.At(I[i * 3], I[i * 3 + 1], I[i * 3 + 2]) + 2e-5f;
            return Math.Max(-4, Math.Min(4, (float)Math.Log(p / q)));
        }

        /// <summary>작은 크기의 판정을 창 크기로 키우며 경계만 그림에 맞춰 다듬어요.</summary>
        static float[] Up(Win g, bool[] fg, float[] edge = null)
        {
            var m = new float[g.w * g.h]; for (int i = 0; i < m.Length; i++) m[i] = fg[i] ? 1 : 0;
            var big = Cutout.Scale(m, g.w, g.h, g.W, g.H);
            float r = Math.Max(2.5f, 2.2f / g.K);
            var fine = edge ?? Cutout.Refine(g.Px, g.W, g.H, m, g.w, g.h, Math.Max(2, (int)Math.Round(3f / Math.Max(g.K, 0.25f) * Math.Min(1f, 640f / Math.Max(g.W, g.H)))));
            // 경계에서 먼 곳은 판정 그대로, 경계 둘레만 다듬은 값
            var dist = Far(i => { int x = i % g.w, y = i / g.w; bool v = fg[i]; return x + 1 < g.w && fg[i + 1] != v || y + 1 < g.h && fg[i + g.w] != v || x > 0 && fg[i - 1] != v || y > 0 && fg[i - g.w] != v; }, g.w, g.h);
            var far = Cutout.Scale(dist, g.w, g.h, g.W, g.H);
            for (int i = 0; i < big.Length; i++)
            {
                float t = Math.Max(0, Math.Min(1, (far[i] / g.K - r) / r));
                float f = fine[i];
                if (edge == null) { f = Math.Max(0, Math.Min(1, (f - 0.5f) / 0.45f + 0.5f)); f = f * f * (3 - 2 * f); }
                big[i] = f * (1 - t) + (big[i] >= 0.5f ? 1 : 0) * t;
            }
            return big;
        }

        // ── 둘러 그리기 ──
        /// <summary>
        /// 선 안쪽에서 물체의 경계를 찾아요. 대충 그려도 돼요: 선 밖은 배경, 안쪽은 AI와 색으로 판단.
        /// ai: 전에 구한 AI 판단이 있으면 다시 써요 (없으면 채워 줘요).
        /// pro: 고급 AI로 구한 것 (판단과 경계를 더 믿어요). range -1~1: 남기는 범위. fill: 물체로 둘러싸인 안쪽은 남기기. 그만두면 null.
        /// </summary>
        public static float[] Outline(CutNet net, byte[] px, int W, int H, List<float> poly, float range, bool fill, bool pro, ref float[] ai, Action<float> progress, Func<bool> stop)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i + 1 < poly.Count; i += 2) { x0 = Math.Min(x0, poly[i]); x1 = Math.Max(x1, poly[i]); y0 = Math.Min(y0, poly[i + 1]); y1 = Math.Max(y1, poly[i + 1]); }
            float size = Math.Max(x1 - x0, y1 - y0), pad = size * 0.12f + 8;
            var g = Window(px, W, H, x0 - pad, y0 - pad, x1 + pad, y1 + pad, 440);
            var o = new float[W * H];
            if (g == null) return o;
            if (ai == null || ai.Length != g.W * g.H) { ai = Cutout.Ai(net, g.Px, g.W, g.H, p => { if (progress != null) progress(p * 0.9f); }, stop); if (ai == null) return null; }
            var full = ai; var see = Down(full, g.W, g.H, g.w, g.h);
            var pts = new List<float>(poly.Count); for (int i = 0; i + 1 < poly.Count; i += 2) { pts.Add((poly[i] - g.X) * g.w / g.W); pts.Add((poly[i + 1] - g.Y) * g.h / g.H); }
            var cov = PaintDoc.Cover(pts, 0, 0, g.w, g.h, 4);
            int n = g.w * g.h; float sz = size * g.K, slack = Math.Max(1.5f, sz * 0.012f); // 선을 살짝 안쪽으로 그은 것까지는 봐줘요
            var inn = Far(i => cov[i] < 0.5f, g.w, g.h); var outd = Far(i => cov[i] >= 0.5f, g.w, g.h);
            // AI가 선 안에서 뭔가를 찾았을 때만 믿어요
            double aiIn = 0, aiN = 0; for (int i = 0; i < n; i++) if (cov[i] >= 0.5f) { aiIn += see[i]; aiN++; }
            bool trust = aiN > 0 && aiIn / aiN > 0.15;
            var prior = new float[n];
            for (int i = 0; i < n; i++)
            {
                float deep = Math.Min(1, inn[i] / Math.Max(3, sz * 0.08f)); // 선에서 깊이 들어갈수록 물체
                float p = -0.4f + 2.4f * deep;
                if (trust) p = p * (pro ? 0.5f : 0.8f) + (see[i] - 0.42f) * (pro ? 8f : 4f);
                prior[i] = p + range * 3;
            }
            bool[] fg = null; var side = new float[n];
            for (int round = 0; round < 3; round++)
            {
                var F = new Colors(); var B = new Colors(); var I = g.Rgb;
                for (int i = 0; i < n; i++)
                {
                    int t = i * 3;
                    if (outd[i] > slack) B.Add(I[t], I[t + 1], I[t + 2], 1);
                    else if (round == 0 ? prior[i] > 0.9f : fg[i]) F.Add(I[t], I[t + 1], I[t + 2], 1);
                    else if (round > 0 || prior[i] < -0.8f) B.Add(I[t], I[t + 1], I[t + 2], 1);
                }
                F.Done(); B.Done(); bool both = F.Any && B.Any;
                for (int i = 0; i < n; i++) side[i] = outd[i] > slack ? -Hard : prior[i] + (both ? Ratio(F, B, g.Rgb, i) * 0.8f : 0);
                fg = Cut(g, side, 5f, stop);
                if (fg == null) return null;
            }
            if (fill)
            {
                // 테두리와 이어지지 않은 빈 곳은 안쪽
                var seen = new bool[n]; var now = fg;
                for (int i = 0; i < n; i++) if ((i < g.w || i >= n - g.w || i % g.w == 0 || i % g.w == g.w - 1) && !fg[i] && !seen[i]) Group(fg, seen, i, g.w, g.h, k => !now[k]);
                for (int i = 0; i < n; i++) if (!seen[i]) fg[i] = true;
            }
            Tidy(fg, g.w, g.h);
            var up = Up(g, fg, pro && trust ? full : null);
            for (int y = 0; y < g.H; y++) Buffer.BlockCopy(up, y * g.W * 4, o, ((g.Y + y) * W + g.X) * 4, g.W * 4);
            if (progress != null) progress(1);
            return o;
        }

        /// <summary>떨어진 부스러기와 작은 구멍 없애기.</summary>
        static void Tidy(bool[] fg, int w, int h)
        {
            var seen = new bool[fg.Length]; var parts = new List<List<int>>(); int big = 0;
            for (int s = 0; s < fg.Length; s++)
            {
                if (seen[s]) continue;
                bool v = fg[s]; var q = Group(fg, seen, s, w, h, i => fg[i] == v);
                if (v) { parts.Add(q); big = Math.Max(big, q.Count); }
                else if (q.Count < fg.Length / 1500 + 6) foreach (int i in q) fg[i] = true;
            }
            foreach (var p in parts) if (p.Count < big / 50) foreach (int i in p) fg[i] = false;
        }

        static List<int> Group(bool[] fg, bool[] seen, int s, int w, int h, Func<int, bool> ok)
        {
            var q = new List<int> { s }; seen[s] = true;
            for (int c = 0; c < q.Count; c++)
            {
                int i = q[c], x = i % w;
                for (int k = 0; k < 4; k++)
                {
                    if (k == 0 && x == 0 || k == 1 && x == w - 1 || k == 2 && i < w || k == 3 && i >= fg.Length - w) continue;
                    int j = k == 0 ? i - 1 : k == 1 ? i + 1 : k == 2 ? i - w : i + w;
                    if (!seen[j] && ok(j)) { seen[j] = true; q.Add(j); }
                }
            }
            return q;
        }

        // ── 칠하기 ──
        /// <summary>
        /// 칠한 곳을 남기거나(keep) 지우고, 이어진 비슷한 곳까지 넓혀요. a: 지금 남기는 정도. spread 0~1: 넓히는 정도 (0 = 칠한 곳만).
        /// 바뀌는 곳은 붓 자국에서 이어진 데뿐이에요.
        /// </summary>
        public static float[] Stroke(byte[] px, float[] a, int W, int H, List<float> pts, float radius, bool keep, float spread, Func<bool> stop)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i + 1 < pts.Count; i += 2) { x0 = Math.Min(x0, pts[i]); x1 = Math.Max(x1, pts[i]); y0 = Math.Min(y0, pts[i + 1]); y1 = Math.Max(y1, pts[i + 1]); }
            float reach = spread <= 0.005f ? 0 : radius * (1 + spread * 5) + spread * 0.30f * Math.Max(W, H), pad = radius + reach + 3;
            var o = (float[])a.Clone();
            var g = Window(px, W, H, x0 - pad, y0 - pad, x1 + pad, y1 + pad, 440);
            if (g == null) return o;
            // 붓 자국 (창 크기, 가장자리 매끈하게)
            var hit = new float[g.W * g.H];
            for (int i = 0; i + 1 < pts.Count; i += 2)
            {
                int j = Math.Min(pts.Count - 2, i + 2);
                float ax = pts[i] - g.X, ay = pts[i + 1] - g.Y, bx = pts[j] - g.X, by = pts[j + 1] - g.Y, vx = bx - ax, vy = by - ay, L = vx * vx + vy * vy;
                int sx = Math.Max(0, (int)(Math.Min(ax, bx) - radius - 1)), ex = Math.Min(g.W, (int)(Math.Max(ax, bx) + radius + 2)), sy = Math.Max(0, (int)(Math.Min(ay, by) - radius - 1)), ey = Math.Min(g.H, (int)(Math.Max(ay, by) + radius + 2));
                for (int y = sy; y < ey; y++)
                    for (int x = sx; x < ex; x++)
                    {
                        float qx = x + 0.5f - ax, qy = y + 0.5f - ay, t = L > 0 ? Math.Max(0, Math.Min(1, (qx * vx + qy * vy) / L)) : 0;
                        qx -= vx * t; qy -= vy * t; float c = radius + 0.5f - (float)Math.Sqrt(qx * qx + qy * qy);
                        if (c > hit[y * g.W + x]) hit[y * g.W + x] = Math.Min(1, c);
                    }
            }
            float to = keep ? 1 : 0;
            if (reach > 0)
            {
                var now = new float[g.W * g.H]; for (int y = 0; y < g.H; y++) Buffer.BlockCopy(a, ((g.Y + y) * W + g.X) * 4, now, y * g.W * 4, g.W * 4);
                var cur = Down(now, g.W, g.H, g.w, g.h); var pen = Down(hit, g.W, g.H, g.w, g.h);
                int n = g.w * g.h; float R = reach * g.K; var I = g.Rgb;
                var dist = Far(i => pen[i] >= 0.5f, g.w, g.h);
                // 칠한 색 ↔ 반대쪽 색
                var A = new Colors(); var Z = new Colors(); float inked = 0;
                for (int i = 0; i < n; i++) if (pen[i] >= 0.5f) inked++;
                if (inked < 1) { int best = 0; for (int i = 1; i < n; i++) if (pen[i] > pen[best]) best = i; pen[best] = 1; }
                for (int i = 0; i < n; i++)
                {
                    int t = i * 3;
                    if (pen[i] >= 0.5f) A.Add(I[t], I[t + 1], I[t + 2], 1);
                    else if (cur[i] >= 0.5f != keep && dist[i] > 2) Z.Add(I[t], I[t + 1], I[t + 2], 1);
                }
                A.Done(); Z.Done(); bool both = A.Any && Z.Any;
                var side = new float[n]; float sg = keep ? 1 : -1;
                for (int i = 0; i < n; i++)
                {
                    if (pen[i] >= 0.5f) { side[i] = sg * Hard; continue; }
                    bool f = cur[i] >= 0.5f;
                    if (f == keep || dist[i] >= R) { side[i] = f ? Hard : -Hard; continue; } // 이미 그런 곳 · 먼 곳은 그대로
                    float near = 1 - dist[i] / R; // 붓 자국 가까울수록 바뀌기 쉽게
                    side[i] = sg * ((both ? Ratio(A, Z, I, i) : 0) + 2.2f * near - 1.6f);
                }
                var r = Cut(g, side, 5f, stop);
                if (r == null) return null;
                // 붓 자국에서 이어진 변화만
                var chg = new bool[n]; for (int i = 0; i < n; i++) chg[i] = r[i] == keep && (cur[i] >= 0.5f) != keep;
                var seen = new bool[n]; var ok = new bool[n];
                for (int i = 0; i < n; i++) if (pen[i] >= 0.5f && !seen[i]) foreach (int j in Group(chg, seen, i, g.w, g.h, k => chg[k] || pen[k] >= 0.5f)) ok[j] = true;
                bool any = false; for (int i = 0; i < n; i++) if (chg[i] && ok[i]) any = true;
                if (any)
                {
                    var lab = new bool[n]; for (int i = 0; i < n; i++) lab[i] = ok[i] && chg[i] ? keep : cur[i] >= 0.5f;
                    var up = Up(g, lab);
                    // 바뀐 곳과 그 둘레만 새 값으로 (다른 경계는 건드리지 않아요)
                    var zone = Cutout.Scale(Far(i => ok[i] && chg[i], g.w, g.h), g.w, g.h, g.W, g.H);
                    for (int y = 0; y < g.H; y++)
                        for (int x = 0; x < g.W; x++)
                        {
                            int i = y * g.W + x, t = (g.Y + y) * W + g.X + x; float k = Math.Max(0, Math.Min(1, 3 - zone[i]));
                            float v = o[t] * (1 - k) + up[i] * k;
                            o[t] = keep ? Math.Max(o[t], v) : Math.Min(o[t], v);
                        }
                }
            }
            for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++) { int t = (g.Y + y) * W + g.X + x; float k = hit[y * g.W + x]; o[t] = o[t] * (1 - k) + to * k; }
            return o;
        }
    }
}
