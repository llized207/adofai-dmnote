// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Threading;

namespace DMNoteKeyViewer.Core
{
    /// <summary>여러 작업을 CPU 코어 여러 개로 나눠 하고 다 끝날 때까지 기다려요. 부른 스레드도 같이 일해요.</summary>
    public static class Work
    {
        /// <summary>동시에 일할 스레드 수 (곡을 치는 중이면 줄여요).</summary>
        public static volatile int Threads = Math.Max(1, Math.Min(8, Environment.ProcessorCount - 1));

        static int extra; // 지금 돌고 있는 도우미 스레드 수 (겹쳐 불러도 모두 합쳐 Threads개까지)

        sealed class Batch
        {
            public List<Action> Jobs;
            public int Next = -1, Helpers;
            public Exception Err;
            public readonly object Gate = new object();

            public void Loop(bool owner)
            {
                while (Err == null)
                {
                    // 남은 일이 있고 노는 코어가 있으면 도우미를 더 불러요 (다른 일이 먼저 끝나면 여기로 모여요)
                    if (owner) TryHelp();
                    int i = Interlocked.Increment(ref Next);
                    if (i >= Jobs.Count) return;
                    try { Jobs[i](); } catch (Exception e) { Interlocked.CompareExchange(ref Err, e, null); }
                }
            }

            void TryHelp()
            {
                while (Jobs.Count - 1 - Volatile.Read(ref Next) > 1)
                {
                    if (Interlocked.Increment(ref extra) > Threads - 1) { Interlocked.Decrement(ref extra); return; }
                    lock (Gate) Helpers++;
                    try { new Thread(Help) { IsBackground = true, Name = "DMNoteKeyViewer.Work" }.Start(); }
                    catch (Exception) { Done(); return; }
                }
            }

            void Help() { try { Loop(false); } finally { Done(); } }

            void Done()
            {
                Interlocked.Decrement(ref extra);
                lock (Gate) { Helpers--; Monitor.PulseAll(Gate); }
            }

            public void Wait() { lock (Gate) while (Helpers > 0) Monitor.Wait(Gate); }
        }

        /// <summary>0~n줄을 코어 수만큼 나눠 해요 (각 줄이 서로 상관없을 때). cost: 한 줄의 대략 픽셀 수. 작은 일은 그냥 바로.</summary>
        public static void Rows(int n, int cost, Action<int, int> fn)
        {
            int k = (int)Math.Min(Math.Min(Threads, n), (long)n * cost / 40000);
            if (k <= 1) { if (n > 0) fn(0, n); return; }
            var jobs = new List<Action>(k);
            for (int i = 0; i < k; i++) { int a = (int)((long)n * i / k), b = (int)((long)n * (i + 1) / k); jobs.Add(() => fn(a, b)); }
            Run(jobs);
        }

        public static void Run(List<Action> jobs)
        {
            var b = new Batch { Jobs = jobs };
            b.Loop(true);
            b.Wait();
            if (b.Err != null) throw new Exception(b.Err.Message, b.Err);
        }
    }
}
