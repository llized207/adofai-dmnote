// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;

namespace DMNoteKeyViewer
{
    /// <summary>이 모드가 프레임마다 쓰는 시간 (설정 화면에 보여줘요).</summary>
    public static class Perf
    {
        static long frameTicks;
        static int frame = -1;
        public static double AvgMs, PeakMs;
        public static int DrawCalls;
        static double peakDecayAt;

        public static long Now() { return Stopwatch.GetTimestamp(); }

        public static void Add(long start)
        {
            int f = UnityEngine.Time.frameCount;
            if (f != frame)
            {
                if (frame >= 0)
                {
                    double ms = frameTicks * 1000.0 / Stopwatch.Frequency;
                    AvgMs = AvgMs * 0.97 + ms * 0.03;
                    double t = UnityEngine.Time.unscaledTime;
                    if (ms > PeakMs || t > peakDecayAt) { PeakMs = ms; peakDecayAt = t + 3; }
                }
                frame = f; frameTicks = 0;
            }
            frameTicks += Stopwatch.GetTimestamp() - start;
        }
    }
}
