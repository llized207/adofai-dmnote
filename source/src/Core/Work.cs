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

        public static void Run(List<Action> jobs)
        {
            int n = Math.Min(Threads, jobs.Count);
            int next = -1;
            Exception err = null;
            ThreadStart loop = () =>
            {
                while (err == null)
                {
                    int i = Interlocked.Increment(ref next);
                    if (i >= jobs.Count) return;
                    try { jobs[i](); } catch (Exception e) { Interlocked.CompareExchange(ref err, e, null); }
                }
            };
            var ts = new List<Thread>();
            for (int i = 1; i < n; i++)
            {
                var t = new Thread(loop) { IsBackground = true, Name = "DMNoteKeyViewer.Work" };
                t.Start();
                ts.Add(t);
            }
            loop();
            foreach (var t in ts) t.Join();
            if (err != null) throw new Exception(err.Message, err);
        }
    }
}
