// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>화면에서 가져온 큰 그림을 보이는 크기에 가깝게 빨리 줄여요 (n × n칸 평균).</summary>
    public static unsafe class PixelShrink
    {
        /// <summary>
        /// 몇 분의 1로 줄일지. mon: 모니터 크기, want: 모니터 전체를 그릴 때의 화면 크기. 보이는 크기보다 작아지지는 않게 골라요.
        /// </summary>
        public static int Factor(int monW, int monH, float wantW, float wantH)
        {
            if (monW <= 0 || monH <= 0 || wantW <= 0 && wantH <= 0) return 1;
            float k = Math.Max(wantW / monW, wantH / monH); // 화면에서 1 : k
            int n = (int)Math.Floor(1 / Math.Max(k, 0.001f) + 0.02f);
            return Math.Max(1, Math.Min(n, Math.Max(1, Math.Min(monW, monH) / 16)));
        }

        /// <summary>src: BGRX, 윗줄부터 (한 줄 stride 바이트). dst: BGRA (알파 255), 아랫줄부터 = Unity 텍스처 순서. dw·dh = 원본 / n.</summary>
        public static void Run(byte* src, int stride, int n, byte* dst, int dw, int dh)
        {
            if (n <= 1)
            {
                for (int y = 0; y < dh; y++)
                {
                    uint* s = (uint*)(src + (long)y * stride), d = (uint*)dst + (long)(dh - 1 - y) * dw;
                    for (int x = 0; x < dw; x++) d[x] = s[x] | 0xFF000000u;
                }
                return;
            }
            // 많이 줄일 땐 띄엄띄엄 읽어도 충분히 매끈해요 (한 칸에 4 ~ 16번)
            int step = n < 4 ? 1 : n < 8 ? 2 : n / 4, per = (n + step - 1) / step;
            uint total = (uint)(per * per), mul = (65536 + total / 2) / total;
            for (int y = 0; y < dh; y++)
            {
                byte* row = src + (long)y * n * stride;
                uint* d = (uint*)dst + (long)(dh - 1 - y) * dw;
                for (int x = 0; x < dw; x++)
                {
                    uint rb = 0, g = 0; // rb: 파랑은 아래 16비트, 빨강은 위 16비트
                    byte* p = row + (long)x * n * 4;
                    for (int j = 0; j < per; j++, p += (long)step * stride)
                    {
                        uint* q = (uint*)p;
                        for (int i = 0; i < per; i++, q += step) { uint v = *q; rb += v & 0xFF00FFu; g += (v >> 8) & 0xFF; }
                    }
                    uint b = ((rb & 0xFFFF) * mul + 32768) >> 16, r = ((rb >> 16) * mul + 32768) >> 16;
                    g = (g * mul + 32768) >> 16;
                    if (r > 255) r = 255; if (g > 255) g = 255; if (b > 255) b = 255;
                    d[x] = 0xFF000000u | r << 16 | g << 8 | b;
                }
            }
        }
    }
}
