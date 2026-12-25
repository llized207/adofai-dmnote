// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>붓 굵기 미리보기: 한 번 콕 찍었을 때의 점 (PaintDoc.Line과 같은 번짐) + 어떤 배경에서도 보이는 얇은 테두리.</summary>
    public static class BrushDot
    {
        /// <summary>점의 반지름이 r(px)일 때 필요한 그림 한 변.</summary>
        public static int Side(float r) { return (int)Math.Ceiling(r * 2) + 8; }

        /// <summary>n×n RGBA (알파는 안 곱한 값). square: 네모 칸 (픽셀 찍기).</summary>
        public static byte[] Render(int n, float r, float hard, RGBA c, bool square)
        {
            var px = new byte[n * n * 4];
            r = Math.Max(0.5f, r); hard = square ? 1 : Math.Max(0, Math.Min(1, hard));
            float edge = Math.Max(1f, r * (1 - hard)), outer = r + 0.5f, mid = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Math.Abs(x + 0.5f - mid), dy = Math.Abs(y + 0.5f - mid);
                    float d = square ? Math.Max(dx, dy) : (float)Math.Sqrt(dx * dx + dy * dy);
                    float a = Math.Max(0, Math.Min(1, (outer - d) / edge));
                    if (edge > 1.01f) a = a * a * (3 - 2 * a);
                    a *= c.A;
                    // 테두리: 안쪽 흰 줄, 바깥 검은 줄 (1px씩)
                    float w = Cover(d, r + 1) * 0.9f, b = Cover(d, r + 2) * 0.6f;
                    float ra = w + b * (1 - w), rc = ra > 0 ? w / ra : 0;
                    float o = a + ra * (1 - a);
                    if (o <= 0) continue;
                    int i = (y * n + x) * 4;
                    px[i] = B((c.R * a + rc * ra * (1 - a)) / o); px[i + 1] = B((c.G * a + rc * ra * (1 - a)) / o); px[i + 2] = B((c.B * a + rc * ra * (1 - a)) / o); px[i + 3] = B(o);
                }
            return px;
        }

        static float Cover(float d, float at) { return Math.Max(0, 1 - Math.Abs(d - at)); }
        static byte B(float v) { return (byte)(Math.Max(0, Math.Min(1, v)) * 255 + 0.5f); }
    }
}
