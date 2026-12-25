// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 여러 개를 골라 간격을 줄 때의 배치. 줄과 칸을 알아보고 가로·세로 간격을 똑같이 맞춰요 (음수면 겹쳐요).
    /// 처음 모양을 기억해 두고 늘 거기서 다시 계산해서, 많이 겹쳤다가 되돌려도 줄이 안 섞여요.
    /// </summary>
    public sealed class GapLayout
    {
        readonly int n;
        readonly float[][] pos, size;      // [축][번호]
        readonly int[] leader;             // 겹쳐 있어서 같이 움직일 것 (-1 없음, -2 배경이라 그대로)
        readonly bool[] byTrack = new bool[2];
        readonly int[][] track = new int[2][];
        readonly int[] tracks = new int[2];
        readonly bool line; readonly int lineAxis; // 줄을 못 알아보면 한 줄로

        public GapLayout(float[] x, float[] y, float[] w, float[] h, bool[] key)
        {
            n = x.Length;
            pos = new[] { (float[])x.Clone(), (float[])y.Clone() };
            size = new[] { (float[])w.Clone(), (float[])h.Clone() };
            leader = new int[n];
            int free = 0;
            for (int i = 0; i < n; i++)
            {
                // 키 위의 글자·그림은 키를 따라가고, 키 여러 개에 걸친 배경은 그대로 둬요
                leader[i] = -1;
                for (int j = 0; j < n; j++)
                    if (j != i && Before(j, i, key) && Over(0, i, j) > 0.5f && Over(1, i, j) > 0.5f)
                        leader[i] = leader[i] == -1 ? j : key[i] == key[j] ? (Before(j, leader[i], key) ? j : leader[i]) : -2;
                if (leader[i] == -1) free++;
            }
            if (free < 2)
            {
                line = true;
                float lx = float.MaxValue, hx = float.MinValue, ly = lx, hy = hx;
                for (int i = 0; i < n; i++) { leader[i] = -1; float cx = Mid(0, i), cy = Mid(1, i); lx = Math.Min(lx, cx); hx = Math.Max(hx, cx); ly = Math.Min(ly, cy); hy = Math.Max(hy, cy); }
                lineAxis = hx - lx >= hy - ly ? 0 : 1;
                return;
            }
            var ok = new[] { Split(0), Split(1) };
            bool full = ok[0] && ok[1] && tracks[0] * tracks[1] == free;
            for (int a = 0; a < 2; a++) byTrack[a] = ok[a] && !(full && SameSize(a)); // 꽉 찬 격자면 하나하나 딱 맞게, 빈 칸이 있으면 칸을 지키게
        }

        float Mid(int a, int i) { return pos[a][i] + size[a][i] / 2; }

        bool Before(int i, int j, bool[] key)
        {
            if (key[i] != key[j]) return key[i];
            float p = size[0][i] * size[1][i], q = size[0][j] * size[1][j];
            return p != q ? p > q : i < j;
        }

        /// <summary>한 축에서 겹친 정도 (작은 쪽 크기 대비).</summary>
        float Over(int a, int i, int j)
        {
            float o = Math.Min(pos[a][i] + size[a][i], pos[a][j] + size[a][j]) - Math.Max(pos[a][i], pos[a][j]);
            return o / Math.Max(0.01f, Math.Min(size[a][i], size[a][j]));
        }

        /// <summary>한 축을 칸(가로)·줄(세로)로 나눠요. 엇갈린 배열이라 못 나누면 false.</summary>
        bool Split(int a)
        {
            var t = track[a] = new int[n];
            for (int i = 0; i < n; i++) t[i] = i;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                    if (leader[i] == -1 && leader[j] == -1 && t[i] != t[j] && Over(a, i, j) > 0.5f)
                    {
                        int from = t[i], to = t[j];
                        for (int k = 0; k < n; k++) if (t[k] == from) t[k] = to;
                    }
            var ids = new List<int>();
            for (int i = 0; i < n; i++) if (leader[i] == -1 && !ids.Contains(t[i])) ids.Add(t[i]);
            var min = new Dictionary<int, float>();
            foreach (int id in ids) { float lo = float.MaxValue; for (int i = 0; i < n; i++) if (leader[i] == -1 && t[i] == id) lo = Math.Min(lo, Mid(a, i)); min[id] = lo; }
            ids.Sort((p, q) => min[p].CompareTo(min[q]));
            for (int i = 0; i < n; i++) t[i] = leader[i] == -1 ? ids.IndexOf(t[i]) : -1;
            tracks[a] = ids.Count;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                {
                    if (t[i] < 0 || t[j] < 0) continue;
                    bool side = Over(1 - a, i, j) > 0.3f; // 나란히 있는지
                    if (t[i] == t[j] ? side : !side && Over(a, i, j) > 0.15f) return false; // 나란한데 같은 칸이거나, 다른 줄끼리 어긋나게 걸침
                }
            return true;
        }

        bool SameSize(int a)
        {
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                    if (track[a][i] >= 0 && track[a][i] == track[a][j] && Math.Abs(size[a][i] - size[a][j]) > 1) return false;
            return true;
        }

        void TrackSpan(int a, int t, out float lo, out float hi)
        {
            lo = float.MaxValue; hi = float.MinValue;
            for (int i = 0; i < n; i++) if (track[a][i] == t) { lo = Math.Min(lo, pos[a][i]); hi = Math.Max(hi, pos[a][i] + size[a][i]); }
        }

        List<int> Order(int a)
        {
            var l = new List<int>();
            for (int i = 0; i < n; i++) if (leader[i] == -1) l.Add(i);
            l.Sort((p, q) => { int c = Mid(a, p).CompareTo(Mid(a, q)); return c != 0 ? c : p.CompareTo(q); });
            return l;
        }

        bool Side(int a, int i, int j) { return line || Over(1 - a, i, j) > 0.3f; }

        /// <summary>ord[q]가 ord[p]의 바로 앞(왼쪽·위)인지. 사이에 다른 것이 끼어 있으면 아니에요.</summary>
        bool Next(int a, List<int> ord, int q, int p)
        {
            if (!Side(a, ord[q], ord[p])) return false;
            for (int k = q + 1; k < p; k++) if (Side(a, ord[q], ord[k]) && Side(a, ord[k], ord[p])) return false;
            return true;
        }

        /// <summary>간격을 준 자리. 왼쪽 위에 있는 것은 그대로 있어요.</summary>
        public void Place(float gap, float[] outX, float[] outY)
        {
            var o = new[] { outX, outY };
            for (int a = 0; a < 2; a++)
            {
                Array.Copy(pos[a], o[a], n);
                if (line && a != lineAxis) continue;
                if (!line && byTrack[a])
                {
                    float at = 0;
                    for (int t = 0; t < tracks[a]; t++)
                    {
                        float lo, hi; TrackSpan(a, t, out lo, out hi);
                        if (t == 0) at = lo;
                        for (int i = 0; i < n; i++) if (track[a][i] == t) o[a][i] = pos[a][i] - lo + at;
                        at += hi - lo + gap;
                    }
                }
                else
                {
                    var ord = Order(a);
                    for (int p = 0; p < ord.Count; p++)
                    {
                        float end = float.MinValue;
                        for (int q = 0; q < p; q++) if (Next(a, ord, q, p)) end = Math.Max(end, o[a][ord[q]] + size[a][ord[q]]);
                        if (end > float.MinValue) o[a][ord[p]] = end + gap;
                    }
                }
            }
            for (int i = 0; i < n; i++)
            {
                if (leader[i] < 0) continue;
                int l = i; while (leader[l] >= 0) l = leader[l];
                for (int a = 0; a < 2; a++) o[a][i] = pos[a][i] + o[a][l] - pos[a][l];
            }
        }

        /// <summary>처음 모양의 간격. 서로 다르면 NaN.</summary>
        public float Current()
        {
            float g = float.NaN;
            for (int a = 0; a < 2; a++)
            {
                if (line && a != lineAxis) continue;
                if (!line && byTrack[a])
                {
                    float lo, hi, end = 0;
                    for (int t = 0; t < tracks[a]; t++)
                    {
                        TrackSpan(a, t, out lo, out hi);
                        if (t > 0 && !Same(ref g, lo - end)) return float.NaN;
                        end = hi;
                    }
                    continue;
                }
                var ord = Order(a);
                for (int p = 0; p < ord.Count; p++)
                {
                    float end = float.MinValue;
                    for (int q = 0; q < p; q++) if (Next(a, ord, q, p)) end = Math.Max(end, pos[a][ord[q]] + size[a][ord[q]]);
                    if (end > float.MinValue && !Same(ref g, pos[a][ord[p]] - end)) return float.NaN;
                }
            }
            return g;
        }

        static bool Same(ref float g, float d)
        {
            if (float.IsNaN(g)) { g = d; return true; }
            return Math.Abs(d - g) <= 0.5f;
        }
    }
}
