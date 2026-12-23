// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 스프라이트 이미지 보정 (이 모드 전용): 모서리 라운딩, 밝기·대비·채도·색조, 좌우/상하 반전, 그림 모양을 따라가는 외곽선.
    /// 텍스처를 구울 때 한 번만 계산해서 매 프레임 비용은 없어요. 투명도는 그릴 때 곱해요 (Alpha).
    /// </summary>
    public sealed class ImageAdjust
    {
        public float Radius;                                   // px (보이는 이미지 기준)
        public float Brightness = 1, Contrast = 1, Saturation = 1, Alpha = 1;
        public float Hue;                                      // 도
        public bool FlipX, FlipY;
        public float OutlineW;                                 // px (보이는 이미지 기준, 바깥쪽으로)
        public RGBA OutlineColor = RGBA.White;
        public Gradient OutlineGradient;                       // 있으면 단색 대신
        string outlineKey = "";

        public static ImageAdjust Parse(Dictionary<string, object> el)
        {
            var a = new ImageAdjust
            {
                Radius = Math.Max(0, J.Num(el, "imageRadius", 0)),
                Brightness = Pct(el, "imageBrightness"),
                Contrast = Pct(el, "imageContrast"),
                Saturation = Pct(el, "imageSaturation"),
                Alpha = Math.Min(1, Pct(el, "imageOpacity")),
                Hue = J.Num(el, "imageHue", 0),
                FlipX = J.Bool(el, "imageFlipX", false),
                FlipY = J.Bool(el, "imageFlipY", false),
                OutlineW = Math.Max(0, Math.Min(100, J.Num(el, "imageOutlineWidth", 0))),
                OutlineColor = Css.ParseOr(J.Str(el, "imageOutlineColor"), RGBA.White),
            };
            if (a.OutlineW > 0)
            {
                var g = Gradient.Parse(J.Raw(el, "imageOutlineGradient"));
                if (g != null && g.Stops.Count >= 2) a.OutlineGradient = g;
                var c = a.OutlineColor;
                a.outlineKey = string.Format(CultureInfo.InvariantCulture, "{0:0.####},{1:0.####},{2:0.####},{3:0.####}", c.R, c.G, c.B, c.A);
                if (a.OutlineGradient != null)
                {
                    a.outlineKey = "g" + g.Angle.ToString(CultureInfo.InvariantCulture);
                    foreach (var s in g.Stops) a.outlineKey += string.Format(CultureInfo.InvariantCulture, ";{0:0.####}:{1:0.####},{2:0.####},{3:0.####},{4:0.####}", s.Pos, s.Color.R, s.Color.G, s.Color.B, s.Color.A);
                }
            }
            return a;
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

        /// <summary>외곽선 캐시 키. rx, ry = 텍스처 픽셀로 바꾼 두께.</summary>
        public string OutlineKey(float rx, float ry)
        {
            return OutlineW > 0 ? string.Format(CultureInfo.InvariantCulture, "|ol{0:0.##},{1:0.##},{2}", rx, ry, outlineKey) : "";
        }

        /// <summary>
        /// 그림 모양을 따라 바깥으로 외곽선을 두른 새 캔버스 (사방으로 padX, padY만큼 커져요).
        /// 픽셀마다 그림까지의 거리를 정확히 구해서 (거리 변환) 두께 안쪽을 칠하고 그 위에 그림을 얹어요.
        /// </summary>
        public Canvas Outline(Canvas src, float rx, float ry, int padX, int padY)
        {
            int w = src.W + padX * 2, h = src.H + padY * 2;
            var c = new Canvas(w, h);
            const float Inf = 1e12f, Min = 0.2f; // Min: 거의 안 보이는 픽셀은 그림으로 안 봐요
            var d = new float[w * h]; var from = new int[w * h]; // 세로로 가장 가까운 그림 픽셀까지의 거리²와 그 줄
            for (int i = 0; i < d.Length; i++) d[i] = Inf;
            for (int y = 0; y < src.H; y++)
                for (int x = 0; x < src.W; x++)
                    if (src.Px[(y * src.W + x) * 4 + 3] >= Min) d[(y + padY) * w + x + padX] = 0;
            int n = Math.Max(w, h);
            var f = new float[n]; var o = new float[n]; var v = new int[n]; var z = new float[n + 1]; var at = new int[n];
            float sy = ry > 0 ? rx / ry : 1; // 가로·세로 배율이 다르면 세로 거리를 맞춰요
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++) f[y] = d[y * w + x];
                if (!Edt(f, o, at, v, z, h, sy * sy, Inf)) continue;
                for (int y = 0; y < h; y++) { d[y * w + x] = o[y]; from[y * w + x] = at[y]; }
            }
            var solid = PRGBA.From(OutlineColor);
            var lut = OutlineGradient != null ? new PRGBA[1025] : null;
            if (lut != null) for (int i = 0; i <= 1024; i++) lut[i] = OutlineGradient.Sample(i / 1024f);
            float far = (rx + 2) * (rx + 2), near = Math.Max(0, rx - 2); near *= near;
            for (int y = 0; y < h; y++)
            {
                Array.Copy(d, y * w, f, 0, w);
                bool any = Edt(f, o, at, v, z, w, 1, Inf);
                int iy = y - padY;
                for (int x = 0, i = y * w * 4; x < w; x++, i += 4)
                {
                    if (any && o[x] < far)
                    {
                        float cov = 1;
                        if (o[x] > near)
                        {
                            // 끝부분만 정밀하게: 가까운 그림 픽셀 둘레에서 실제 가장자리(덮인 정도만큼 안팎)까지의 거리
                            int qx = at[x], qy = from[y * w + qx];
                            float best = float.MaxValue;
                            for (int v0 = Math.Max(padY, qy - 1); v0 <= Math.Min(padY + src.H - 1, qy + 1); v0++)
                                for (int u0 = Math.Max(padX, qx - 1); u0 <= Math.Min(padX + src.W - 1, qx + 1); u0++)
                                {
                                    float a = src.Px[((v0 - padY) * src.W + u0 - padX) * 4 + 3];
                                    if (a < 0.02f) continue;
                                    float dx = x - u0, dy = (y - v0) * sy, e = (float)Math.Sqrt(dx * dx + dy * dy) - (a - 0.5f);
                                    if (e < best) best = e;
                                }
                            cov = Clamp(rx + 0.5f - best);
                        }
                        if (cov > 0)
                        {
                            var q = lut != null ? lut[(int)(OutlineGradient.T(x + 0.5f, y + 0.5f, w, h) * 1024 + 0.5f)] : solid;
                            c.Px[i] = q.R * cov; c.Px[i + 1] = q.G * cov; c.Px[i + 2] = q.B * cov; c.Px[i + 3] = q.A * cov;
                        }
                    }
                    int ix = x - padX;
                    if (ix < 0 || iy < 0 || ix >= src.W || iy >= src.H) continue;
                    int s = (iy * src.W + ix) * 4;
                    float k = 1 - src.Px[s + 3];
                    for (int j = 0; j < 4; j++) c.Px[i + j] = src.Px[s + j] + c.Px[i + j] * k;
                }
            }
            return c;
        }

        /// <summary>한 줄의 제곱 거리 변환 (Felzenszwalb·Huttenlocher). at = 가장 가까운 칸. 줄이 비었으면 false.</summary>
        static bool Edt(float[] f, float[] o, int[] at, int[] v, float[] z, int n, float s2, float inf)
        {
            int k = -1;
            for (int q = 0; q < n; q++)
            {
                if (f[q] >= inf) continue;
                float s = 0;
                while (k >= 0)
                {
                    int p = v[k];
                    s = (float)(((double)f[q] - f[p]) / s2 + ((double)q * q - (double)p * p)) / (2f * (q - p));
                    if (s > z[k]) break;
                    k--;
                }
                k++;
                v[k] = q;
                z[k] = k == 0 ? float.NegativeInfinity : s;
            }
            if (k < 0) return false;
            z[k + 1] = float.PositiveInfinity;
            for (int q = 0, i = 0; q < n; q++)
            {
                while (z[i + 1] < q) i++;
                float dq = q - v[i];
                o[q] = dq * dq * s2 + f[v[i]];
                at[q] = v[i];
            }
            return true;
        }

        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static void Mul(float[] p, int i, float k) { p[i] *= k; p[i + 1] *= k; p[i + 2] *= k; p[i + 3] *= k; }
        static void Swap(float[] p, int i, int j) { for (int k = 0; k < 4; k++) { float t = p[i + k]; p[i + k] = p[j + k]; p[j + k] = t; } }
    }
}
