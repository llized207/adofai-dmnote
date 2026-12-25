// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 굽는 동안 쓰는 큰 배열 돌려쓰기. 키를 다시 구울 때마다 몇십 MB씩 새로 만들면
    /// 메모리 정리(GC)가 자주 돌아서 편집 중에 화면이 멈칫해요. 다 굽고 편집도 안 하면 Clear로 놓아줘요.
    /// </summary>
    public static class Pool
    {
        static readonly Dictionary<int, Stack<float[]>> free = new Dictionary<int, Stack<float[]>>();
        static long held; const long Max = 24L * 1024 * 1024; // float 수 (96MB)
        const int Small = 4096;

        /// <summary>2의 거듭제곱 사이를 4칸으로 나눈 크기로 올려요 (크기가 조금 달라도 다시 쓰게).</summary>
        static int Size(int n) { int p = Small; while (p < n && p < 1 << 29) p <<= 1; int q = p >> 3; return q == 0 || p < n ? n : (n + q - 1) / q * q; }

        /// <summary>0으로 채운, n칸 이상인 배열.</summary>
        public static float[] Rent(int n)
        {
            if (n < Small) return new float[n];
            int s = Size(n); float[] a = null;
            lock (free) { Stack<float[]> l; if (free.TryGetValue(s, out l) && l.Count > 0) { a = l.Pop(); held -= s; } }
            if (a == null) return new float[s];
            Array.Clear(a, 0, a.Length);
            return a;
        }

        public static void Return(float[] a)
        {
            if (a == null || a.Length < Small || Size(a.Length) != a.Length) return;
            lock (free)
            {
                if (held + a.Length > Max) return;
                Stack<float[]> l;
                if (!free.TryGetValue(a.Length, out l)) free[a.Length] = l = new Stack<float[]>();
                l.Push(a); held += a.Length;
            }
        }

        public static void Clear() { lock (free) { free.Clear(); held = 0; } }
    }
}
