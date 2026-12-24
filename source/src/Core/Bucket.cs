// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>페인트 통: 누른 곳과 비슷한 색으로 이어진 곳을 한 번에 채워요.</summary>
    public static class Bucket
    {
        /// <summary>
        /// 누른 곳과 비슷한 색인 곳. joined: 이어진 곳만. diff: 자리마다 누른 색과의 차이 (0~255), lim: 같은 곳으로 본 차이.
        /// </summary>
        static bool[] Find(byte[] see, int W, int H, int x, int y, float tol, bool joined, out Func<int, int> diffOut, out int limOut)
        {
            int s = (y * W + x) * 4, a0 = see[s + 3], r0 = see[s] * a0 / 255, g0 = see[s + 1] * a0 / 255, b0 = see[s + 2] * a0 / 255;
            // 차이: 투명도를 곱한 색끼리 (투명한 곳은 색이 뭐든 같아요)
            Func<int, int> diff = i =>
            {
                i *= 4; int a = see[i + 3];
                int d = Math.Abs(a - a0), e = Math.Abs(see[i] * a / 255 - r0), f = Math.Abs(see[i + 1] * a / 255 - g0), g = Math.Abs(see[i + 2] * a / 255 - b0);
                return Math.Max(Math.Max(d, e), Math.Max(f, g));
            };
            int lim = (int)(tol * 255 + 0.5f), n = W * H;
            var hit = new bool[n];
            if (!joined) Work.Rows(H, W * 4, (y0, y1) => { for (int i = y0 * W; i < y1 * W; i++) hit[i] = diff(i) <= lim; });
            else
            {
                var st = new int[1024]; int top = 0; st[top++] = y * W + x;
                while (top > 0)
                {
                    int i = st[--top]; if (hit[i]) continue;
                    int row = i / W * W, l = i, r = i;
                    while (l > row && !hit[l - 1] && diff(l - 1) <= lim) l--;
                    while (r < row + W - 1 && !hit[r + 1] && diff(r + 1) <= lim) r++;
                    for (int k = l; k <= r; k++) hit[k] = true;
                    if (top + (r - l + 4) * 2 > st.Length) Array.Resize(ref st, Math.Max(st.Length * 2, top + (r - l + 4) * 2));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int q = row + side * W; if (q < 0 || q >= n) continue;
                        bool run = false;
                        for (int k = l - row; k <= r - row; k++)
                        {
                            bool ok = !hit[q + k] && diff(q + k) <= lim;
                            if (ok && !run) st[top++] = q + k;
                            run = ok;
                        }
                    }
                }
            }
            diffOut = diff; limOut = lim;
            return hit;
        }

        /// <summary>누른 곳과 이어진 그림 한 덩어리 (색은 상관없이, 투명한 곳에서 끊겨요). 빈 곳이면 null.</summary>
        public static bool[] Blob(byte[] px, int W, int H, int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || px[(y * W + x) * 4 + 3] == 0) return null;
            var hit = new bool[W * H]; var st = new Stack<int>(); st.Push(y * W + x); hit[y * W + x] = true;
            while (st.Count > 0)
            {
                int i = st.Pop(), cx = i % W, cy = i / W;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int qx = cx + dx, qy = cy + dy, q = qy * W + qx;
                    if (qx < 0 || qy < 0 || qx >= W || qy >= H || hit[q] || px[q * 4 + 3] == 0) continue;
                    hit[q] = true; st.Push(q);
                }
            }
            return hit;
        }

        /// <summary>요술봉: 비슷한 색으로 이어진 곳. 옅은 가장자리 한두 칸까지 넣어요 (옮긴 뒤에 테두리가 남지 않게). 그림 밖이면 null.</summary>
        public static bool[] Region(byte[] see, int W, int H, int x, int y, float tol, bool joined)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return null;
            Func<int, int> d; int lim; var hit = Find(see, W, H, x, y, tol, joined, out d, out lim);
            for (int pass = 0; pass < 2; pass++)
            {
                var add = new List<int>();
                for (int i = 0; i < hit.Length; i++)
                {
                    int a = see[i * 4 + 3], xx = i % W;
                    if (hit[i] || a == 0 || a == 255) continue;
                    if (xx > 0 && hit[i - 1] || xx < W - 1 && hit[i + 1] || i >= W && hit[i - W] || i < hit.Length - W && hit[i + W]) add.Add(i);
                }
                foreach (int i in add) hit[i] = true;
            }
            return hit;
        }

        /// <summary>
        /// px: 칠할 레이어, see: 경계를 볼 그림 (보통 합친 그림). tol 0~1: 얼마나 다른 색까지 같은 곳으로 볼지.
        /// joined: 이어진 곳만 (아니면 그림 전체의 비슷한 색). 새 그림을 돌려줘요. 누른 곳이 그림 밖이면 null.
        /// </summary>
        public static byte[] Fill(byte[] px, byte[] see, int W, int H, int x, int y, RGBA c, float opacity, float tol, bool joined)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return null;
            Func<int, int> diff; int lim; var hit = Find(see, W, H, x, y, tol, joined, out diff, out lim);

            var o = (byte[])px.Clone();
            float op = Math.Max(0, Math.Min(1, opacity * c.A));
            float cr = c.R * 255, cg = c.G * 255, cb = c.B * 255;
            Work.Rows(H, W * 4, (y0, y1) =>
            {
                for (int yy = y0; yy < y1; yy++) for (int xx = 0; xx < W; xx++)
                {
                    int i = yy * W + xx;
                    if (hit[i]) { Over(o, i * 4, cr, cg, cb, op); continue; }
                    // 경계 한두 칸: 매끈한 선 가장자리의 옅은 칸이 안 칠해져 하얗게 남지 않게
                    int near = 0;
                    for (int dy = -2; dy <= 2 && near != 2; dy++) for (int dx = -2; dx <= 2; dx++)
                    {
                        int qx = xx + dx, qy = yy + dy;
                        if (qx < 0 || qy < 0 || qx >= W || qy >= H || dx * dx + dy * dy > 4 || !hit[qy * W + qx]) continue;
                        if (dx * dx + dy * dy <= 2) { near = 2; break; }
                        near = 1;
                    }
                    if (near == 0) continue;
                    int k = i * 4, a = o[k + 3];
                    if (see[k + 3] < 255) { if (a < 255) Under(o, k, cr, cg, cb, op); } // 옅은 선 뒤로 깔아요
                    else if (near == 2)
                    {
                        float t = 1 - (diff(i) - lim) / (float)(lim + 48); // 불투명한 그림: 비슷할수록 진하게
                        if (t > 0) Over(o, k, cr, cg, cb, op * t);
                    }
                }
            });
            return o;
        }

        static void Over(byte[] o, int k, float r, float g, float b, float op) { Mix(o, k, r, g, b, op, o[k], o[k + 1], o[k + 2], o[k + 3] / 255f, op); }
        static void Under(byte[] o, int k, float r, float g, float b, float op) { float a = o[k + 3] / 255f; Mix(o, k, o[k], o[k + 1], o[k + 2], a, r, g, b, op, a); }

        /// <summary>위(색, wa)를 아래(색, wb) 위에.</summary>
        static void Mix(byte[] o, int k, float r1, float g1, float b1, float wa, float r2, float g2, float b2, float wb, float cover)
        {
            wb *= 1 - cover; float s = wa + wb;
            if (s <= 0) return;
            o[k] = B((r1 * wa + r2 * wb) / s); o[k + 1] = B((g1 * wa + g2 * wb) / s); o[k + 2] = B((b1 * wa + b2 * wb) / s); o[k + 3] = B(s * 255);
        }

        static byte B(float v) { return (byte)Math.Max(0, Math.Min(255, v + 0.5f)); }
    }
}
