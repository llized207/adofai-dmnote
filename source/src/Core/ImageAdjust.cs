// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 스프라이트 이미지 보정 (이 모드 전용): 모서리 라운딩, 밝기·대비·채도·색조, 좌우/상하 반전.
    /// 텍스처를 구울 때 한 번만 계산해서 매 프레임 비용은 없어요. 투명도는 그릴 때 곱해요 (Alpha).
    /// </summary>
    public sealed class ImageAdjust
    {
        public float Radius;                                   // px (보이는 이미지 기준)
        public float Brightness = 1, Contrast = 1, Saturation = 1, Alpha = 1;
        public float Hue;                                      // 도
        public bool FlipX, FlipY;

        public static ImageAdjust Parse(Dictionary<string, object> el)
        {
            return new ImageAdjust
            {
                Radius = Math.Max(0, J.Num(el, "imageRadius", 0)),
                Brightness = Pct(el, "imageBrightness"),
                Contrast = Pct(el, "imageContrast"),
                Saturation = Pct(el, "imageSaturation"),
                Alpha = Math.Min(1, Pct(el, "imageOpacity")),
                Hue = J.Num(el, "imageHue", 0),
                FlipX = J.Bool(el, "imageFlipX", false),
                FlipY = J.Bool(el, "imageFlipY", false),
            };
        }

        static float Pct(Dictionary<string, object> el, string key) { return Math.Max(0, Math.Min(2, J.Num(el, key, 100) / 100f)); }

        bool ColorChanged { get { return Brightness != 1 || Contrast != 1 || Saturation != 1 || Hue % 360 != 0; } }

        /// <summary>텍스처를 다시 구워야 하는 설정인가 (투명도는 빼요).</summary>
        public bool Bakes { get { return Radius > 0 || FlipX || FlipY || ColorChanged; } }

        /// <summary>캐시 키 뒤에 붙일 글자. radiusTex = 텍스처 픽셀로 바꾼 라운딩.</summary>
        public string Key(float radiusTex)
        {
            if (!Bakes) return "";
            return string.Format(CultureInfo.InvariantCulture, "|adj{0:0.##},{1},{2},{3},{4},{5}{6}",
                radiusTex, Brightness, Contrast, Saturation, Hue, FlipX ? "x" : "", FlipY ? "y" : "");
        }

        /// <summary>premultiplied 캔버스를 그 자리에서 고쳐요. 순서: 반전 → 색 (CSS filter와 같은 식) → 라운딩.</summary>
        public void Apply(Canvas c, float radiusTex)
        {
            int w = c.W, h = c.H;
            var p = c.Px;
            if (FlipX)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w / 2; x++) Swap(p, (y * w + x) * 4, (y * w + w - 1 - x) * 4);
            if (FlipY)
                for (int y = 0; y < h / 2; y++)
                    for (int x = 0; x < w; x++) Swap(p, (y * w + x) * 4, ((h - 1 - y) * w + x) * 4);

            if (ColorChanged)
            {
                float s = Saturation;
                double rad = Hue * Math.PI / 180.0;
                float cs = (float)Math.Cos(rad), sn = (float)Math.Sin(rad);
                // hue-rotate 행렬 (CSS Filter Effects)
                float h0 = 0.213f + cs * 0.787f - sn * 0.213f, h1 = 0.715f - cs * 0.715f - sn * 0.715f, h2 = 0.072f - cs * 0.072f + sn * 0.928f;
                float h3 = 0.213f - cs * 0.213f + sn * 0.143f, h4 = 0.715f + cs * 0.285f + sn * 0.140f, h5 = 0.072f - cs * 0.072f - sn * 0.283f;
                float h6 = 0.213f - cs * 0.213f - sn * 0.787f, h7 = 0.715f - cs * 0.715f + sn * 0.715f, h8 = 0.072f + cs * 0.928f + sn * 0.072f;
                bool hue = Hue % 360 != 0;
                for (int i = 0; i < p.Length; i += 4)
                {
                    float a = p[i + 3];
                    if (a <= 1e-5f) continue;
                    float r = Clamp(p[i] / a * Brightness), g = Clamp(p[i + 1] / a * Brightness), b = Clamp(p[i + 2] / a * Brightness);
                    if (Contrast != 1)
                    {
                        r = Clamp((r - 0.5f) * Contrast + 0.5f); g = Clamp((g - 0.5f) * Contrast + 0.5f); b = Clamp((b - 0.5f) * Contrast + 0.5f);
                    }
                    if (s != 1)
                    {
                        float l = 0.213f * r + 0.715f * g + 0.072f * b;
                        r = Clamp(l + (r - l) * s); g = Clamp(l + (g - l) * s); b = Clamp(l + (b - l) * s);
                    }
                    if (hue)
                    {
                        float nr = h0 * r + h1 * g + h2 * b, ng = h3 * r + h4 * g + h5 * b, nb = h6 * r + h7 * g + h8 * b;
                        r = Clamp(nr); g = Clamp(ng); b = Clamp(nb);
                    }
                    p[i] = r * a; p[i + 1] = g * a; p[i + 2] = b * a;
                }
            }

            float radius = Math.Min(radiusTex, Math.Min(w, h) / 2f);
            if (radius > 0)
            {
                int n = (int)Math.Ceiling(radius);
                for (int y = 0; y < Math.Min(n, h); y++)
                    for (int x = 0; x < Math.Min(n, w); x++)
                    {
                        float dx = radius - (x + 0.5f), dy = radius - (y + 0.5f);
                        if (dx <= 0 || dy <= 0) continue;
                        float cov = Clamp(radius - (float)Math.Sqrt(dx * dx + dy * dy) + 0.5f);
                        if (cov >= 1) continue;
                        // 네 모서리 (작은 이미지에서 겹치는 가운데 줄은 한 번만)
                        Mul(p, (y * w + x) * 4, cov);
                        if (w - 1 - x != x) Mul(p, (y * w + w - 1 - x) * 4, cov);
                        if (h - 1 - y != y)
                        {
                            Mul(p, ((h - 1 - y) * w + x) * 4, cov);
                            if (w - 1 - x != x) Mul(p, ((h - 1 - y) * w + w - 1 - x) * 4, cov);
                        }
                    }
            }
        }

        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static void Mul(float[] p, int i, float k) { p[i] *= k; p[i + 1] *= k; p[i + 2] *= k; p[i + 3] *= k; }
        static void Swap(float[] p, int i, int j) { for (int k = 0; k < 4; k++) { float t = p[i + k]; p[i + k] = p[j + k]; p[j + k] = t; } }
    }
}
