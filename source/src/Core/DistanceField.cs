// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>덮인 정도(0~1) 그림에서 픽셀마다 모양 가장자리까지의 바깥쪽 거리 (px). 반투명 가장자리까지 계산해서 매끈해요.</summary>
    public static class DistanceField
    {
        /// <summary>sy: 세로 1px의 길이 (가로·세로 배율이 다를 때). max보다 멀면 max. 안쪽은 0 이하.</summary>
        public static float[] Outside(float[] a, int w, int h, float sy, float max)
        {
            const float Inf = 1e12f, Min = 0.2f; // Min: 거의 안 보이는 픽셀은 그림으로 안 봐요
            var d = new float[w * h]; var from = new int[w * h]; // 세로로 가장 가까운 그림 픽셀까지의 거리²와 그 줄
            // 세로: 그림이 있다/없다뿐이라 위에서 한 번, 아래에서 한 번 훑으면 돼요 (거리가 같으면 위쪽 것)
            float s2 = sy * sy;
            Work.Rows(w, h * 3, (c0, c1) =>
            {
                for (int x = c0; x < c1; x++) from[x] = a[x] >= Min ? 0 : -1;
                for (int y = 1; y < h; y++)
                    for (int x = c0, m = y * w + c0; x < c1; x++, m++) from[m] = a[m] >= Min ? y : from[m - w];
                for (int y = h - 2; y >= 0; y--)
                    for (int x = c0, m = y * w + c0; x < c1; x++, m++)
                    {
                        int dn = from[m + w];
                        if (dn > y && (from[m] < 0 || dn - y < y - from[m])) from[m] = dn;
                    }
                for (int y = 0; y < h; y++)
                    for (int x = c0, m = y * w + c0; x < c1; x++, m++) { if (from[m] < 0) d[m] = Inf; else { float q = y - from[m]; d[m] = q * q * s2; } }
            });
            float far = (max + 1) * (max + 1);
            Work.Rows(h, w * 6, (r0, r1) =>
            {
                var f = new float[w]; var o = new float[w]; var v = new int[w]; var z = new float[w + 1]; var at = new int[w];
            for (int y = r0; y < r1; y++)
            {
                Array.Copy(d, y * w, f, 0, w);
                bool any = Edt(f, o, at, v, z, w, 1, Inf);
                for (int x = 0, m = y * w; x < w; x++, m++)
                {
                    if (!any || o[x] >= far) { d[m] = max; continue; }
                    // 가까운 그림 픽셀 둘레에서 실제 가장자리(덮인 정도만큼 안팎)까지의 거리
                    if (a[m] >= 1) { d[m] = -0.5f; continue; }
                    int qx = at[x], qy = from[y * w + qx];
                    float best = float.MaxValue;
                    for (int v0 = Math.Max(0, qy - 1); v0 <= Math.Min(h - 1, qy + 1); v0++)
                        for (int u0 = Math.Max(0, qx - 1); u0 <= Math.Min(w - 1, qx + 1); u0++)
                        {
                            float c = a[v0 * w + u0];
                            if (c < 0.02f) continue;
                            float dx = x - u0, dy = (y - v0) * sy, e = (float)Math.Sqrt(dx * dx + dy * dy) - (c - 0.5f);
                            if (e < best) best = e;
                        }
                    d[m] = Math.Min(max, best);
                }
            }
            });
            return d;
        }

        /// <summary>한 줄의 제곱 거리 변환 (Felzenszwalb·Huttenlocher). at = 가장 가까운 칸. 줄이 비었으면 false.</summary>
        static bool Edt(float[] f, float[] o, int[] at, int[] v, float[] z, int n, float s2, float inf)
        {
            int k = -1;
            for (int q = 0; q < n; q++)
            {
                if (f[q] >= inf) continue;
                float s = 0;
                while (k >= 0)
                {
                    int p = v[k];
                    s = (float)(((double)f[q] - f[p]) / s2 + ((double)q * q - (double)p * p)) / (2f * (q - p));
                    if (s > z[k]) break;
                    k--;
                }
                k++;
                v[k] = q;
                z[k] = k == 0 ? float.NegativeInfinity : s;
            }
            if (k < 0) return false;
            z[k + 1] = float.PositiveInfinity;
            for (int q = 0, i = 0; q < n; q++)
            {
                while (z[i + 1] < q) i++;
                float dq = q - v[i];
                o[q] = dq * dq * s2 + f[v[i]];
                at[q] = v[i];
            }
            return true;
        }
    }
}
