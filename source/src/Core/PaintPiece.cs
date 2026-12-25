// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>그림에서 떼어 낸 조각. 원본을 들고 있어서 여러 번 줄였다 키워도 처음 것에서 다시 뽑아요.</summary>
    public sealed class PaintPiece
    {
        public readonly int W, H;
        public readonly bool Any; // 그림이 있는지
        readonly byte[] px; readonly bool[] mask;

        public PaintPiece(byte[] src, int sw, bool[] sel, int[] box)
        {
            W = box[2] - box[0]; H = box[3] - box[1];
            px = new byte[W * H * 4]; mask = new bool[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = (y + box[1]) * sw + x + box[0], o = y * W + x;
                    if (!sel[i]) continue;
                    mask[o] = true;
                    if (src[i * 4 + 3] == 0) continue;
                    Any = true; Buffer.BlockCopy(src, i * 4, px, o * 4, 4);
                }
        }

        /// <summary>그림 전체를 조각으로. 긴 쪽이 max보다 크면 줄여요.</summary>
        public static PaintPiece Whole(byte[] rgba, int w, int h, int max)
        {
            var all = new bool[w * h]; for (int i = 0; i < all.Length; i++) all[i] = true;
            var p = new PaintPiece(rgba, w, all, new[] { 0, 0, w, h });
            int big = Math.Max(w, h); if (big <= max) return p;
            int nw = Math.Max(1, (int)((long)w * max / big)), nh = Math.Max(1, (int)((long)h * max / big));
            return Whole(p.DrawFull(new[] { 0, 0, nw, nh }, nw, nh, false), nw, nh, max);
        }

        /// <summary>w×h 그림을 캔버스 가운데에. 캔버스보다 크면 비율대로 줄이고, 작으면 원래 크기로.</summary>
        public static int[] FitBox(int w, int h, int cw, int ch)
        {
            double k = Math.Min(1, Math.Min((double)cw / w, (double)ch / h));
            int nw = Math.Max(1, Math.Min(cw, (int)Math.Round(w * k))), nh = Math.Max(1, Math.Min(ch, (int)Math.Round(h * k)));
            int x = (cw - nw) / 2, y = (ch - nh) / 2;
            return new[] { x, y, x + nw, y + nh };
        }

        /// <summary>한 축에서 놓을 칸마다 볼 원본 칸들과 무게. 줄일 땐 넓이만큼, 키울 땐 양옆을 섞어요.</summary>
        static void Axis(int n, int to, int from, int count, bool crisp, out int[] at, out float[][] wt)
        {
            at = new int[count]; wt = new float[count][];
            double f = (double)n / to;
            for (int i = 0; i < count; i++)
            {
                double c = (from + i + 0.5) * f;
                if (crisp || n == to) { at[i] = Math.Max(0, Math.Min(n - 1, (int)Math.Floor(c))); wt[i] = new[] { 1f }; continue; }
                if (f > 1)
                {
                    double a = (from + i) * f, b = a + f; int i0 = Math.Max(0, (int)Math.Floor(a)), i1 = Math.Min(n, (int)Math.Ceiling(b - 1e-9));
                    if (i1 <= i0) { i0 = Math.Min(i0, n - 1); i1 = i0 + 1; }
                    var w = new float[i1 - i0]; float s = 0;
                    for (int k = 0; k < w.Length; k++) { w[k] = (float)Math.Max(1e-9, Math.Min(b, i0 + k + 1) - Math.Max(a, i0 + k)); s += w[k]; }
                    for (int k = 0; k < w.Length; k++) w[k] /= s;
                    at[i] = i0; wt[i] = w; continue;
                }
                double u = Math.Max(0, Math.Min(n - 1, c - 0.5)); int j = (int)u; float t = (float)(u - j);
                at[i] = j; wt[i] = t <= 0 || j + 1 >= n ? new[] { 1f } : new[] { 1 - t, t };
            }
        }

        /// <summary>box(캔버스 밖으로 나가도 돼요)에 맞춰 뽑은 것 중 캔버스 안쪽만. clip = 그 네모, 비었으면 null.</summary>
        public byte[] Draw(int[] box, int cw, int ch, bool crisp, out int[] clip)
        {
            int tw = Math.Max(1, box[2] - box[0]), th = Math.Max(1, box[3] - box[1]);
            clip = Clip(box, cw, ch);
            int w = clip[2] - clip[0], h = clip[3] - clip[1];
            if (w <= 0 || h <= 0) return null;
            int[] ax, ay; float[][] wx, wy;
            Axis(W, tw, clip[0] - box[0], w, crisp, out ax, out wx);
            Axis(H, th, clip[1] - box[1], h, crisp, out ay, out wy);
            var r = new byte[w * h * 4];
            int y0 = ay[0], y1 = ay[h - 1] + wy[h - 1].Length;
            // 가로 먼저 (알파를 곱한 채로), 그다음 세로
            var mid = new float[w * (y1 - y0) * 4];
            Work.Rows(y1 - y0, w * 8 * Math.Max(1, W / tw), (r0, r1) =>
            {
                for (int y = r0; y < r1; y++)
                    for (int x = 0, o = y * w * 4; x < w; x++, o += 4)
                    {
                        int q = ((y + y0) * W + ax[x]) * 4; var wt = wx[x]; float cr = 0, cg = 0, cb = 0, ca = 0;
                        for (int k = 0; k < wt.Length; k++, q += 4)
                        {
                            float a = px[q + 3] * wt[k]; if (a == 0) continue;
                            cr += px[q] * a; cg += px[q + 1] * a; cb += px[q + 2] * a; ca += a;
                        }
                        mid[o] = cr; mid[o + 1] = cg; mid[o + 2] = cb; mid[o + 3] = ca;
                    }
            });
            Work.Rows(h, w * 8 * Math.Max(1, H / th), (r0, r1) =>
            {
                for (int y = r0; y < r1; y++)
                    for (int x = 0, o = y * w * 4; x < w; x++, o += 4)
                    {
                        int q = ((ay[y] - y0) * w + x) * 4; var wt = wy[y]; float cr = 0, cg = 0, cb = 0, ca = 0;
                        for (int k = 0; k < wt.Length; k++, q += w * 4) { float s = wt[k]; cr += mid[q] * s; cg += mid[q + 1] * s; cb += mid[q + 2] * s; ca += mid[q + 3] * s; }
                        int al = (int)(ca + 0.5f); if (al <= 0) continue;
                        r[o] = B(cr / ca); r[o + 1] = B(cg / ca); r[o + 2] = B(cb / ca); r[o + 3] = (byte)Math.Min(255, al);
                    }
            });
            return r;
        }

        /// <summary>캔버스 크기 그대로 뽑아요 (밖은 투명).</summary>
        public byte[] DrawFull(int[] box, int cw, int ch, bool crisp)
        {
            var r = new byte[cw * ch * 4]; int[] c; var d = Draw(box, cw, ch, crisp, out c);
            if (d == null) return r;
            int w = c[2] - c[0];
            for (int y = c[1]; y < c[3]; y++) Buffer.BlockCopy(d, (y - c[1]) * w * 4, r, (y * cw + c[0]) * 4, w * 4);
            return r;
        }

        static byte B(float v) { return (byte)Math.Min(255, v + 0.5f); }

        public static int[] Clip(int[] b, int cw, int ch) { return new[] { Math.Max(0, b[0]), Math.Max(0, b[1]), Math.Min(cw, b[2]), Math.Min(ch, b[3]) }; }

        /// <summary>같은 자리의 고른 곳 (번진 가장자리까지).</summary>
        public bool[] Mask(int[] box, int cw, int ch, bool crisp)
        {
            var m = new bool[cw * ch]; int[] c; var d = Draw(box, cw, ch, crisp, out c);
            if (d == null) return m;
            int tw = Math.Max(1, box[2] - box[0]), th = Math.Max(1, box[3] - box[1]), w = c[2] - c[0];
            for (int y = c[1]; y < c[3]; y++)
            {
                int sy = Math.Min(H - 1, (int)((y - box[1] + 0.5) * H / th));
                for (int x = c[0]; x < c[2]; x++)
                    m[y * cw + x] = mask[sy * W + Math.Min(W - 1, (int)((x - box[0] + 0.5) * W / tw))] || d[((y - c[1]) * w + x - c[0]) * 4 + 3] != 0;
            }
            return m;
        }
    }
}
