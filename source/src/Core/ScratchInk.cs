// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>스크래치 붓의 색: 까만 종이 밑의 색처럼 자리마다 색이 정해져 있어요. 씨앗(seed)이 같으면 늘 같은 색이에요.</summary>
    public sealed class ScratchInk
    {
        readonly int seed, style; readonly float size, turn;

        /// <summary>style: 0 무지개 1 파스텔 2 알록달록. size: 색 하나의 크기 (이미지 px).</summary>
        public ScratchInk(int seed, float size, int style)
        {
            this.seed = seed; this.size = Math.Max(2, size); this.style = style; turn = Rnd(7, 13, 5);
        }

        /// <summary>칸마다 0~1.</summary>
        float Rnd(int x, int y, int k)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + k * 1274126177 + seed * 69069);
                h = (h ^ h >> 15) * 2246822519u; h = (h ^ h >> 13) * 3266489917u; h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        float Noise(float x, float y, int k)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); float u = x - ix, v = y - iy;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            float a = Rnd(ix, iy, k), b = Rnd(ix + 1, iy, k), c = Rnd(ix, iy + 1, k), d = Rnd(ix + 1, iy + 1, k);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        public void At(int px, int py, out float r, out float g, out float b)
        {
            float x = (px + 0.5f) / size, y = (py + 0.5f) / size, hue, sat = 0.85f, val = 1;
            if (style == 2)
            {
                // 가장 가까운 점의 색 (조각조각)
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), bx = 0, by = 0; float best = float.MaxValue;
                for (int j = iy - 1; j <= iy + 1; j++)
                    for (int i = ix - 1; i <= ix + 1; i++)
                    {
                        float dx = i + Rnd(i, j, 1) - x, dy = j + Rnd(i, j, 2) - y, d = dx * dx + dy * dy;
                        if (d < best) { best = d; bx = i; by = j; }
                    }
                hue = Rnd(bx, by, 3); sat = 0.6f + 0.35f * Rnd(bx, by, 4);
            }
            else
            {
                hue = turn + 2.2f * Noise(x * 0.5f, y * 0.5f, 1) + 0.35f * Noise(x * 1.3f, y * 1.3f, 2);
                if (style == 1) sat = 0.42f;
            }
            hue -= (float)Math.Floor(hue);
            float h6 = hue * 6; int s = (int)h6 % 6; float f = h6 - (int)h6, p = val * (1 - sat), q = val * (1 - sat * f), t = val * (1 - sat * (1 - f));
            if (s == 0) { r = val; g = t; b = p; } else if (s == 1) { r = q; g = val; b = p; } else if (s == 2) { r = p; g = val; b = t; }
            else if (s == 3) { r = p; g = q; b = val; } else if (s == 4) { r = t; g = p; b = val; } else { r = val; g = p; b = q; }
            r *= 255; g *= 255; b *= 255;
        }
    }
}
