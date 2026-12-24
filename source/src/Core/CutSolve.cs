// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 격자 그래프의 최소 자르기 (Boykov-Kolmogorov 방식). 칸마다 "물체 쪽/배경 쪽" 점수와
    /// 이웃 칸을 떼어 놓는 값(색이 비슷하면 비싸요)을 주면, 값이 가장 싼 경계를 찾아요.
    /// </summary>
    public sealed class GridCut
    {
        readonly int n;
        readonly float[] cap;  // [칸*8 + 방향] 남은 용량
        readonly float[] tr;   // + 물체 쪽, - 배경 쪽
        readonly byte[] tree;  // 0 없음, 1 물체, 2 배경
        readonly sbyte[] par;  // 부모 방향 0~7, -1 끝점, -2 없음
        readonly int[] stamp, dist; int time;
        readonly bool[] queued; readonly Queue<int> active = new Queue<int>(); readonly Queue<int> orphan = new Queue<int>();
        readonly int[] step;
        static readonly int[] DX = { 1, 0, 1, -1, -1, 0, -1, 1 }, DY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        public GridCut(int w, int h)
        {
            n = w * h;
            cap = new float[n * 8]; tr = new float[n]; tree = new byte[n]; par = new sbyte[n]; stamp = new int[n]; dist = new int[n]; queued = new bool[n];
            step = new int[8]; for (int d = 0; d < 8; d++) step[d] = DY[d] * w + DX[d];
        }

        /// <summary>v > 0: 물체일수록, v < 0: 배경일수록.</summary>
        public void Side(int i, float v) { tr[i] = v; }
        /// <summary>d는 0~3 (오른쪽, 아래, 오른쪽 아래, 왼쪽 아래). 이웃이 격자 안에 있을 때만 부르세요.</summary>
        public void Link(int i, int d, float v) { cap[i * 8 + d] = v; cap[(i + step[d]) * 8 + d + 4] = v; }

        void Activate(int i) { if (!queued[i]) { queued[i] = true; active.Enqueue(i); } }

        public bool[] Solve(Func<bool> stop)
        {
            for (int i = 0; i < n; i++)
            {
                par[i] = -2;
                if (tr[i] == 0) continue;
                tree[i] = tr[i] > 0 ? (byte)1 : (byte)2; par[i] = -1; dist[i] = 1; Activate(i);
            }
            int cur = -1, tick = 0;
            while (true)
            {
                if (cur < 0 || tree[cur] == 0)
                {
                    cur = -1;
                    while (active.Count > 0) { int q = active.Dequeue(); queued[q] = false; if (tree[q] != 0) { cur = q; break; } }
                    if (cur < 0) break;
                }
                if ((++tick & 1023) == 0 && stop != null && stop()) return null;
                // 자라기
                int a = -1, b = -1, ad = 0; bool src = tree[cur] == 1;
                for (int d = 0; d < 8; d++)
                {
                    int e = cur * 8 + d, j = cur + step[d];
                    if (cap[e] <= 0 && (j < 0 || j >= n)) continue;
                    if (j < 0 || j >= n) continue;
                    float c = src ? cap[e] : cap[j * 8 + (d ^ 4)];
                    if (c <= 0) continue;
                    if (tree[j] == 0) { tree[j] = tree[cur]; par[j] = (sbyte)(d ^ 4); stamp[j] = stamp[cur]; dist[j] = dist[cur] + 1; Activate(j); }
                    else if (tree[j] != tree[cur]) { if (src) { a = cur; b = j; ad = d; } else { a = j; b = cur; ad = d ^ 4; } break; }
                    else if (stamp[j] <= stamp[cur] && dist[j] > dist[cur] + 1) { par[j] = (sbyte)(d ^ 4); stamp[j] = stamp[cur]; dist[j] = dist[cur] + 1; }
                }
                if (a < 0) { cur = -1; continue; }
                time++;
                Augment(a, b, ad);
                while (orphan.Count > 0) Adopt(orphan.Dequeue());
            }
            var r = new bool[n];
            for (int i = 0; i < n; i++) r[i] = tree[i] == 1;
            return r;
        }

        void Augment(int a, int b, int d)
        {
            float f = cap[a * 8 + d]; int i = a;
            for (; par[i] >= 0; i += step[par[i]]) { int p = i + step[par[i]]; f = Math.Min(f, cap[p * 8 + (par[i] ^ 4)]); }
            f = Math.Min(f, tr[i]);
            for (i = b; par[i] >= 0; i += step[par[i]]) f = Math.Min(f, cap[i * 8 + par[i]]);
            f = Math.Min(f, -tr[i]);
            cap[a * 8 + d] -= f; cap[b * 8 + (d ^ 4)] += f;
            for (i = a; par[i] >= 0;)
            {
                int pd = par[i], p = i + step[pd];
                cap[i * 8 + pd] += f;
                if ((cap[p * 8 + (pd ^ 4)] -= f) <= 1e-6f) { cap[p * 8 + (pd ^ 4)] = 0; par[i] = -2; orphan.Enqueue(i); }
                i = p;
            }
            if ((tr[i] -= f) <= 1e-6f) { tr[i] = 0; par[i] = -2; orphan.Enqueue(i); }
            for (i = b; par[i] >= 0;)
            {
                int pd = par[i], p = i + step[pd];
                cap[p * 8 + (pd ^ 4)] += f;
                if ((cap[i * 8 + pd] -= f) <= 1e-6f) { cap[i * 8 + pd] = 0; par[i] = -2; orphan.Enqueue(i); }
                i = p;
            }
            if ((tr[i] += f) >= -1e-6f) { tr[i] = 0; par[i] = -2; orphan.Enqueue(i); }
        }

        /// <summary>끊긴 칸에 새 부모 찾기. 없으면 자식도 끊고 풀어 줘요.</summary>
        void Adopt(int i)
        {
            bool src = tree[i] == 1; int best = -1, bd = int.MaxValue;
            for (int d = 0; d < 8; d++)
            {
                int j = i + step[d]; if (j < 0 || j >= n || tree[j] != tree[i]) continue;
                if ((src ? cap[j * 8 + (d ^ 4)] : cap[i * 8 + d]) <= 0) continue;
                // 끝점까지 이어지는지
                int k = j, len = 0;
                while (true)
                {
                    if (stamp[k] == time) { len += dist[k]; break; }
                    int p = par[k]; len++;
                    if (p == -1) { stamp[k] = time; dist[k] = 1; break; }
                    if (p == -2) { len = int.MaxValue; break; }
                    k += step[p];
                }
                if (len == int.MaxValue) continue;
                if (len < bd) { bd = len; best = d; }
                for (k = j; stamp[k] != time; k += step[par[k]]) { stamp[k] = time; dist[k] = len--; }
            }
            if (best >= 0) { par[i] = (sbyte)best; stamp[i] = time; dist[i] = bd + 1; return; }
            stamp[i] = 0;
            for (int d = 0; d < 8; d++)
            {
                int j = i + step[d]; if (j < 0 || j >= n || tree[j] != tree[i]) continue;
                if ((src ? cap[j * 8 + (d ^ 4)] : cap[i * 8 + d]) > 0) Activate(j);
                if (par[j] >= 0 && j + step[par[j]] == i) { par[j] = -2; orphan.Enqueue(j); }
            }
            tree[i] = 0;
        }
    }
}
