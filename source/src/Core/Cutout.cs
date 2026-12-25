// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 누끼 따기: 배경을 투명하게.
    ///  - AI: 작은 신경망(CutNet)이 물체를 찾고, 원본 그림의 경계에 맞춰 다듬어요 (사진·복잡한 배경).
    ///  - 배경색: 테두리에서 이어진 같은 색을 지워요 (단색 배경 그림·로고. 경계가 정확해요).
    /// 결과는 "남기는 정도"(0~1) 지도. Apply가 알파로 바꾸고 경계에 묻은 배경색을 빼요.
    /// </summary>
    public static class Cutout
    {
        /// <summary>그림이 있는 네모만 잘라서 계산해요 (둘레의 빈 여유 때문에 결과가 달라지지 않게). 바깥은 0. fn: (px, w, h, 왼쪽, 위).</summary>
        public static float[] Tight(byte[] px, int w, int h, Func<byte[], int, int, int, int, float[]> fn)
        {
            byte[] c; int[] b = Crop(px, w, h, out c);
            if (b == null) return fn(px, w, h, 0, 0);
            int cw = b[2] - b[0], ch = b[3] - b[1]; var a = fn(c, cw, ch, b[0], b[1]); if (a == null) return null;
            var o = new float[w * h]; for (int y = 0; y < ch; y++) Array.Copy(a, y * cw, o, (b[1] + y) * w + b[0], cw);
            return o;
        }

        /// <summary>비어 있지 않은 네모. 전체거나 다 비었으면 null.</summary>
        static int[] Crop(byte[] px, int w, int h, out byte[] c)
        {
            int x0 = w, y0 = h, x1 = 0, y1 = 0; c = null;
            for (int y = 0, i = 3; y < h; y++) for (int x = 0; x < w; x++, i += 4) if (px[i] >= 8) { if (x < x0) x0 = x; if (x >= x1) x1 = x + 1; if (y < y0) y0 = y; y1 = y + 1; }
            if (x1 <= x0 || x0 == 0 && y0 == 0 && x1 == w && y1 == h) return null;
            int cw = x1 - x0; c = new byte[cw * (y1 - y0) * 4];
            for (int y = y0; y < y1; y++) Buffer.BlockCopy(px, (y * w + x0) * 4, c, (y - y0) * cw * 4, cw * 4);
            return new[] { x0, y0, x1, y1 };
        }

        // ── AI ──
        /// <summary>물체일 확률 (W×H, 경계는 그림에 맞춰 다듬은 것). 그만두면 null.</summary>
        public static float[] Ai(CutNet net, byte[] px, int w, int h, Action<float> progress, Func<bool> stop)
        {
            int S = net.Size;
            var small = Shrink(px, w, h, S, S);
            float top = 1e-6f; foreach (float v in small) if (v > top) top = v;
            var input = new float[3 * S * S];
            float[] mean = { 0.485f, 0.456f, 0.406f }, std = { 0.229f, 0.224f, 0.225f };
            for (int c = 0; c < 3; c++) for (int i = 0; i < S * S; i++) input[c * S * S + i] = net.Pro ? small[i * 3 + c] : (small[i * 3 + c] / top - mean[c]) / std[c];
            var m = net.Run(input, p => { if (progress != null) progress(p * 0.95f); }, stop);
            if (m == null) return null;
            if (net.Pro) return Scale(m, S, S, w, h); // 고급 모델은 경계까지 정확해서 다듬으면 오히려 번져요
            float lo = 1, hi = 0; foreach (float v in m) { if (v < lo) lo = v; if (v > hi) hi = v; }
            if (hi - lo > 1e-4f && hi > 0.2f) for (int i = 0; i < m.Length; i++) m[i] = (m[i] - lo) / (hi - lo); // (물체가 거의 없으면 그대로)
            return Refine(px, w, h, m, S, S, 0);
        }

        /// <summary>rw×rh RGB(0~1)로 줄이기 (칸 평균). 투명한 곳은 회색 위에.</summary>
        internal static float[] Shrink(byte[] px, int w, int h, int rw, int rh)
        {
            var d = new float[rw * rh * 3];
            Work.Rows(rh, Math.Max(rw, w * h / rh), (r0, r1) =>
            {
                for (int y = r0; y < r1; y++)
                {
                    float fy0 = (float)y * h / rh, fy1 = (float)(y + 1) * h / rh;
                    if (fy1 - fy0 < 1) { float m = (fy0 + fy1) / 2; fy0 = m - 0.5f; fy1 = m + 0.5f; }
                    for (int x = 0; x < rw; x++)
                    {
                        float fx0 = (float)x * w / rw, fx1 = (float)(x + 1) * w / rw;
                        if (fx1 - fx0 < 1) { float m = (fx0 + fx1) / 2; fx0 = m - 0.5f; fx1 = m + 0.5f; }
                        float r = 0, g = 0, b = 0, n = 0;
                        for (int sy = (int)Math.Floor(fy0); sy < fy1; sy++)
                            for (int sx = (int)Math.Floor(fx0); sx < fx1; sx++)
                            {
                                float k = (Math.Min(fy1, sy + 1) - Math.Max(fy0, sy)) * (Math.Min(fx1, sx + 1) - Math.Max(fx0, sx));
                                if (k <= 0) continue;
                                int i = (Math.Max(0, Math.Min(h - 1, sy)) * w + Math.Max(0, Math.Min(w - 1, sx))) * 4;
                                float a = px[i + 3] / 255f, z = 127.5f * (1 - a);
                                r += k * (px[i] * a + z); g += k * (px[i + 1] * a + z); b += k * (px[i + 2] * a + z); n += k;
                            }
                        int o = (y * rw + x) * 3; n *= 255; d[o] = r / n; d[o + 1] = g / n; d[o + 2] = b / n;
                    }
                }
            });
            return d;
        }

        /// <summary>
        /// 거친 지도(sw×sh)를 그림의 색 경계에 맞춰요 (색 guided filter: 작은 크기에서 "색 → 값" 식을 구하고 원래 크기의 색에 적용).
        /// </summary>
        internal static float[] Refine(byte[] px, int w, int h, float[] m, int sw, int sh, int radius)
        {
            float k = Math.Min(1f, 640f / Math.Max(w, h));
            int gw = Math.Max(1, (int)Math.Round(w * k)), gh = Math.Max(1, (int)Math.Round(h * k)), n = gw * gh;
            var I = Shrink(px, w, h, gw, gh);
            var p = Scale(m, sw, sh, gw, gh);
            int r = radius > 0 ? radius : Math.Max(2, Math.Max(gw, gh) / 80);
            // 채널별 평균·공분산
            var src = new float[13][];
            for (int i = 0; i < 13; i++) src[i] = new float[n];
            for (int i = 0; i < n; i++)
            {
                float R = I[i * 3], G = I[i * 3 + 1], B = I[i * 3 + 2], q = p[i];
                src[0][i] = R; src[1][i] = G; src[2][i] = B; src[3][i] = q;
                src[4][i] = R * q; src[5][i] = G * q; src[6][i] = B * q;
                src[7][i] = R * R; src[8][i] = R * G; src[9][i] = R * B; src[10][i] = G * G; src[11][i] = G * B; src[12][i] = B * B;
            }
            var jobs = new List<Action>(); for (int i = 0; i < 13; i++) { int at = i; jobs.Add(() => Box(src[at], gw, gh, r)); }
            Work.Run(jobs);
            var co = new float[4][]; for (int i = 0; i < 4; i++) co[i] = new float[n];
            const float eps = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float R = src[0][i], G = src[1][i], B = src[2][i], q = src[3][i];
                float cr = src[4][i] - R * q, cg = src[5][i] - G * q, cb = src[6][i] - B * q;
                double a = src[7][i] - R * R + eps, b = src[8][i] - R * G, c = src[9][i] - R * B, d = src[10][i] - G * G + eps, e = src[11][i] - G * B, f = src[12][i] - B * B + eps;
                double A = d * f - e * e, Bb = c * e - b * f, C = b * e - c * d, det = a * A + b * Bb + c * C;
                if (Math.Abs(det) < 1e-18) { co[3][i] = q; continue; }
                double D = a * f - c * c, E = b * c - a * e, F = a * d - b * b;
                float x = (float)((A * cr + Bb * cg + C * cb) / det), y = (float)((Bb * cr + D * cg + E * cb) / det), z = (float)((C * cr + E * cg + F * cb) / det);
                co[0][i] = x; co[1][i] = y; co[2][i] = z; co[3][i] = q - x * R - y * G - z * B;
            }
            jobs.Clear(); for (int i = 0; i < 4; i++) { int at = i; jobs.Add(() => Box(co[at], gw, gh, r)); }
            Work.Run(jobs);
            var o = new float[w * h];
            Work.Rows(h, w * 8, (y0, y1) =>
            {
                for (int y = y0; y < y1; y++)
                {
                    float fy = Math.Max(0, Math.Min(gh - 1, (y + 0.5f) * gh / h - 0.5f)); int ya = (int)fy, yb = Math.Min(gh - 1, ya + 1); fy -= ya;
                    for (int x = 0; x < w; x++)
                    {
                        float fx = Math.Max(0, Math.Min(gw - 1, (x + 0.5f) * gw / w - 0.5f)); int xa = (int)fx, xb = Math.Min(gw - 1, xa + 1); fx -= xa;
                        float w0 = (1 - fx) * (1 - fy), w1 = fx * (1 - fy), w2 = (1 - fx) * fy, w3 = fx * fy;
                        int i0 = ya * gw + xa, i1 = ya * gw + xb, i2 = yb * gw + xa, i3 = yb * gw + xb, i = (y * w + x) * 4;
                        float al = px[i + 3] / 255f, zz = 0.5f * (1 - al), v = co[3][i0] * w0 + co[3][i1] * w1 + co[3][i2] * w2 + co[3][i3] * w3;
                        for (int c = 0; c < 3; c++) v += (co[c][i0] * w0 + co[c][i1] * w1 + co[c][i2] * w2 + co[c][i3] * w3) * (px[i + c] / 255f * al + zz);
                        o[y * w + x] = v < 0 ? 0 : v > 1 ? 1 : v;
                    }
                }
            });
            return o;
        }

        internal static float[] Scale(float[] s, int sw, int sh, int w, int h)
        {
            var d = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float fy = Math.Max(0, Math.Min(sh - 1, (y + 0.5f) * sh / h - 0.5f)); int y0 = (int)fy, y1 = Math.Min(sh - 1, y0 + 1); fy -= y0;
                for (int x = 0; x < w; x++)
                {
                    float fx = Math.Max(0, Math.Min(sw - 1, (x + 0.5f) * sw / w - 0.5f)); int x0 = (int)fx, x1 = Math.Min(sw - 1, x0 + 1); fx -= x0;
                    d[y * w + x] = (s[y0 * sw + x0] * (1 - fx) + s[y0 * sw + x1] * fx) * (1 - fy) + (s[y1 * sw + x0] * (1 - fx) + s[y1 * sw + x1] * fx) * fy;
                }
            }
            return d;
        }

        /// <summary>(2r+1)² 평균 (가장자리는 있는 것만).</summary>
        static void Box(float[] a, int w, int h, int r)
        {
            var t = new float[Math.Max(w, h)];
            for (int y = 0; y < h; y++) Line(a, y * w, 1, w, r, t);
            for (int x = 0; x < w; x++) Line(a, x, w, h, r, t);
        }
        static void Line(float[] a, int at, int st, int n, int r, float[] t)
        {
            double sum = 0; int cnt = 0;
            for (int i = 0; i < Math.Min(r, n); i++) { sum += a[at + i * st]; cnt++; }
            for (int i = 0; i < n; i++)
            {
                if (i + r < n) { sum += a[at + (i + r) * st]; cnt++; }
                if (i - r - 1 >= 0) { sum -= a[at + (i - r - 1) * st]; cnt--; }
                t[i] = (float)(sum / cnt);
            }
            for (int i = 0; i < n; i++) a[at + i * st] = t[i];
        }

        // ── 배경색 ──
        /// <summary>그림 테두리가 거의 한 색이면 그 색 (단색 배경). 아니면 null.</summary>
        public static byte[] FlatEdge(byte[] px, int w, int h)
        {
            byte[] tight; var tb = Crop(px, w, h, out tight); if (tb != null) { px = tight; w = tb[2] - tb[0]; h = tb[3] - tb[1]; }
            var hist = new Dictionary<int, int[]>(); int n = 0;
            Action<int, int> add = (x, y) =>
            {
                int i = (y * w + x) * 4; if (px[i + 3] < 128) return;
                n++; int key = px[i] >> 4 << 8 | px[i + 1] >> 4 << 4 | px[i + 2] >> 4; int[] c;
                if (!hist.TryGetValue(key, out c)) hist[key] = c = new int[4];
                c[0]++; c[1] += px[i]; c[2] += px[i + 1]; c[3] += px[i + 2];
            };
            for (int x = 0; x < w; x++) { add(x, 0); add(x, h - 1); }
            for (int y = 1; y < h - 1; y++) { add(0, y); add(w - 1, y); }
            if (n < (w + h) / 2) return null; // 테두리가 이미 투명
            int[] best = null; foreach (var c in hist.Values) if (best == null || c[0] > best[0]) best = c;
            var bg = new[] { (byte)(best[1] / best[0]), (byte)(best[2] / best[0]), (byte)(best[3] / best[0]) };
            int near = 0;
            Action<int, int> cnt = (x, y) => { int i = (y * w + x) * 4; if (px[i + 3] >= 128 && Dist(px, i, bg) < 0.06f) near++; };
            for (int x = 0; x < w; x++) { cnt(x, 0); cnt(x, h - 1); }
            for (int y = 1; y < h - 1; y++) { cnt(0, y); cnt(w - 1, y); }
            return near >= n * 0.8 ? bg : null; // 물체가 테두리에 조금 걸쳐도 돼요
        }

        static float Dist(byte[] px, int i, byte[] c)
        {
            int r = Math.Abs(px[i] - c[0]), g = Math.Abs(px[i + 1] - c[1]), b = Math.Abs(px[i + 2] - c[2]);
            return Math.Max(r, Math.Max(g, b)) / 255f;
        }

        /// <summary>
        /// 배경색 지우기. seedX/Y가 0 이상이면 그 자리에서, 아니면 테두리에서 시작해 이어진 비슷한 색을 지워요.
        /// tol 0~1: 비슷하다고 볼 정도. holes: 테두리와 안 이어진 안쪽의 같은 색도.
        /// </summary>
        public static float[] Flood(byte[] px, int w, int h, byte[] bg, float tol, int seedX, int seedY, bool holes)
        {
            int n = w * h; tol = Math.Max(0.004f, tol);
            var mark = new byte[n]; // 1 = 배경
            var st = new Stack<int>();
            Action<int> push = i => { if (mark[i] == 0 && (px[i * 4 + 3] < 8 || Dist(px, i * 4, bg) <= tol)) { mark[i] = 1; st.Push(i); } };
            Action run = () =>
            {
                while (st.Count > 0)
                {
                    int i = st.Pop(), x = i % w;
                    if (x > 0) push(i - 1); if (x < w - 1) push(i + 1); if (i >= w) push(i - w); if (i < n - w) push(i + w);
                }
            };
            if (seedX >= 0) push(seedY * w + seedX);
            else
            {
                for (int x = 0; x < w; x++) { push(x); push(n - w + x); }
                for (int y = 0; y < h; y++) { push(y * w); push(y * w + w - 1); }
            }
            run();
            if (holes) for (int i = 0; i < n; i++) if (mark[i] == 0 && Dist(px, i * 4, bg) <= tol) mark[i] = 1;
            // 경계 두 픽셀: 배경색이 섞인 만큼 투명하게
            var o = new float[n];
            Work.Rows(h, w * 3, (y0, y1) =>
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (mark[i] != 0) continue;
                        o[i] = 1;
                        bool near = false; float far = 0;
                        for (int dy = -2; dy <= 2; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx;
                                if (mark[j] != 0) near = true; else { float t = Dist(px, j * 4, bg); if (t > far) far = t; }
                            }
                        if (near && far > 0.02f) o[i] = Math.Max(0.02f, Math.Min(1, Dist(px, i * 4, bg) / (far * 0.92f)));
                    }
            });
            return o;
        }

        // ── 적용 ──
        /// <summary>
        /// 이미 딴 그림을 이어서 고치기: 지워진 곳의 색을 원본에서 되찾은 그림(base)과 지금 남기는 정도(a).
        /// orig이 그림과 어긋나면(레이어를 옮겼을 때) 안 써요.
        /// </summary>
        public static byte[] Uncut(byte[] px, byte[] orig, out float[] a)
        {
            int n = px.Length / 4; var b = (byte[])px.Clone(); a = new float[n];
            if (orig != null && orig.Length == px.Length)
            {
                int same = 0, seen = 0;
                for (int i = 0; i < px.Length; i += 4 * 7) if (px[i + 3] == 255) { seen++; if (Math.Abs(px[i] - orig[i]) + Math.Abs(px[i + 1] - orig[i + 1]) + Math.Abs(px[i + 2] - orig[i + 2]) < 24) same++; }
                if (same < seen * 0.5) orig = null;
            }
            else orig = null;
            bool hid = false; if (orig == null) for (int i = 0; i < px.Length && !hid; i += 4) hid = px[i + 3] == 0 && (px[i] | px[i + 1] | px[i + 2]) != 0;
            for (int i = 0, p = 0; i < n; i++, p += 4)
            {
                a[i] = 1; int k = px[p + 3]; if (k == 255) continue;
                if (orig != null && orig[p + 3] > k) { b[p] = orig[p]; b[p + 1] = orig[p + 1]; b[p + 2] = orig[p + 2]; b[p + 3] = orig[p + 3]; a[i] = k / (float)orig[p + 3]; }
                else if (orig == null && hid) { b[p + 3] = 255; a[i] = k / 255f; } // 이번에 지운 곳은 색이 남아 있어요
            }
            return b;
        }

        /// <summary>AI 지도 → 남기는 정도. range -1~1: 남기는 범위 (+면 더). fill: 물체 안쪽에 난 구멍 메우기.</summary>
        public static float[] Alpha(float[] mask, int w, int h, float range, bool fill)
        {
            var a = new float[mask.Length]; float mid = 0.5f - range * 0.42f;
            for (int i = 0; i < a.Length; i++)
            {
                float t = (mask[i] - mid) / 0.3f + 0.5f; t = t < 0 ? 0 : t > 1 ? 1 : t;
                a[i] = t * t * (3 - 2 * t);
            }
            if (fill) Fill(a, w, h);
            Specks(a, w, h);
            return a;
        }

        /// <summary>남기는 정도대로 배경을 지운 그림. 경계에 묻은 배경색도 빼요 (bg: 단색 배경의 색, 모르면 null).</summary>
        public static byte[] Apply(byte[] px, int w, int h, float[] a, byte[] bg)
        {
            var o = (byte[])px.Clone(); bool hard = bg != null;
            Work.Rows(h, w * 2, (y0, y1) =>
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x, p = i * 4; float k = a[i];
                        if (k >= 0.996f) continue;
                        o[p + 3] = (byte)(px[p + 3] * k + 0.5f);
                        if (k <= 0.004f) { o[p + 3] = 0; continue; }
                        if (hard)
                        {
                            // 섞인 배경색을 정확히 빼요: 색 = (보이는 색 - 배경 × (1-k)) / k
                            for (int c = 0; c < 3; c++) { float v = (px[p + c] - bg[c] * (1 - k)) / k; o[p + c] = (byte)Math.Max(0, Math.Min(255, v + 0.5f)); }
                            continue;
                        }
                        // 가까운 안쪽(확실한 물체) 색으로 바꿔서 배경색 테두리가 안 남게
                        float r = 0, g = 0, b = 0, s = 0;
                        for (int rad = 2; rad <= 6 && s < 0.5f; rad += 2)
                        {
                            r = g = b = s = 0;
                            for (int dy = -rad; dy <= rad; dy++)
                                for (int dx = -rad; dx <= rad; dx++)
                                {
                                    int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                    int j = yy * w + xx; if (a[j] < 0.95f) continue;
                                    float f = 1f / (1 + dx * dx + dy * dy) * (px[j * 4 + 3] / 255f);
                                    r += px[j * 4] * f; g += px[j * 4 + 1] * f; b += px[j * 4 + 2] * f; s += f;
                                }
                        }
                        if (s < 1e-3f) continue;
                        float t2 = 1 - k; // 옅을수록 안쪽 색으로
                        o[p] = (byte)(px[p] * k + r / s * t2 + 0.5f); o[p + 1] = (byte)(px[p + 1] * k + g / s * t2 + 0.5f); o[p + 2] = (byte)(px[p + 2] * k + b / s * t2 + 0.5f);
                    }
            });
            return o;
        }

        /// <summary>테두리와 이어지지 않은 빈 곳을 메워요 (AI가 흰 옷·흰 털을 배경으로 본 곳).</summary>
        static void Fill(float[] a, int w, int h)
        {
            int n = w * h; var open = new bool[n]; var st = new Stack<int>();
            Action<int> push = i => { if (!open[i] && a[i] < 0.6f) { open[i] = true; st.Push(i); } };
            for (int x = 0; x < w; x++) { push(x); push(n - w + x); }
            for (int y = 0; y < h; y++) { push(y * w); push(y * w + w - 1); }
            while (st.Count > 0)
            {
                int i = st.Pop(), x = i % w;
                if (x > 0) push(i - 1); if (x < w - 1) push(i + 1); if (i >= w) push(i - w); if (i < n - w) push(i + w);
            }
            for (int i = 0; i < n; i++) if (!open[i] && a[i] < 0.6f) a[i] = 1;
        }

        /// <summary>지도에서 지워지는 비율 (0~1). 이미 투명한 곳은 빼고 세요.</summary>
        public static float Removed(byte[] px, float[] mask)
        {
            long n = 0; double k = 0; for (int i = 0; i < mask.Length; i++) if (px[i * 4 + 3] >= 8) { n++; k += 1 - mask[i]; }
            return n == 0 ? 0 : (float)(k / n);
        }

        /// <summary>큰 덩어리에서 떨어진 작은 부스러기는 지우고, 안쪽의 작은 구멍은 메워요.</summary>
        static void Specks(float[] a, int w, int h)
        {
            int n = w * h; var seen = new byte[n]; var parts = new List<int[]>(); var q = new List<int>(); int big = 0;
            for (int kind = 1; kind <= 2; kind++) // 1 물체, 2 배경
                for (int s = 0; s < n; s++)
                {
                    if (seen[s] != 0 || (a[s] > 0.05f) != (kind == 1)) continue;
                    q.Clear(); q.Add(s); seen[s] = 1; bool edge = false;
                    for (int c = 0; c < q.Count; c++)
                    {
                        int i = q[c], x = i % w; if (x == 0 || x == w - 1 || i < w || i >= n - w) edge = true;
                        for (int k = 0; k < 4; k++)
                        {
                            if (k == 0 && x == 0 || k == 1 && x == w - 1 || k == 2 && i < w || k == 3 && i >= n - w) continue;
                            int j = k == 0 ? i - 1 : k == 1 ? i + 1 : k == 2 ? i - w : i + w;
                            if (seen[j] == 0 && (a[j] > 0.05f) == (kind == 1)) { seen[j] = 1; q.Add(j); }
                        }
                    }
                    if (kind == 1) { if (q.Count > big) big = q.Count; parts.Add(q.ToArray()); }
                    else if (!edge && q.Count < n / 20000 + 4) foreach (int i in q) a[i] = 1;
                }
            foreach (var p in parts) if (p.Length < big / 200) foreach (int i in p) a[i] = 0;
        }
    }
}
