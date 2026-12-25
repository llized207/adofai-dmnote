// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 스프라이트 이미지 보정 (이 모드 전용): 모서리 라운딩, 밝기·대비·채도·색조, 좌우/상하 반전, 그림 모양을 따라가는 외곽선과 그림자.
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
        public ShadowSpec Shadow;                              // 그림 모양 그대로의 그림자 (imageShadow). 외곽선까지 포함한 모양이에요
        string outlineKey = "", shadowKey = "";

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
                a.outlineKey = PaintKey(a.OutlineColor, a.OutlineGradient);
            }
            bool sp; var sh = KeyStyle.ParseShadow(J.Raw(el, "imageShadow"), out sp);
            if (sh != null && (sh.Gradient != null || sh.Color.A > 0))
            {
                sh.OffsetX = Math.Max(-500, Math.Min(500, sh.OffsetX)); sh.OffsetY = Math.Max(-500, Math.Min(500, sh.OffsetY)); sh.Blur = Math.Min(200, sh.Blur);
                a.Shadow = sh; a.shadowKey = PaintKey(sh.Color, sh.Gradient);
            }
            return a;
        }

        static string PaintKey(RGBA c, Gradient g)
        {
            if (g == null) return string.Format(CultureInfo.InvariantCulture, "{0:0.####},{1:0.####},{2:0.####},{3:0.####}", c.R, c.G, c.B, c.A);
            string k = "g" + g.Angle.ToString(CultureInfo.InvariantCulture);
            foreach (var s in g.Stops) k += string.Format(CultureInfo.InvariantCulture, ";{0:0.####}:{1:0.####},{2:0.####},{3:0.####},{4:0.####}", s.Pos, s.Color.R, s.Color.G, s.Color.B, s.Color.A);
            return k;
        }

        /// <summary>그림 바깥에 뭔가 두르는지 (외곽선·그림자). 그러면 텍스처가 그림보다 커져요.</summary>
        public bool Around { get { return OutlineW > 0 || Shadow != null; } }

        /// <summary>텍스처가 그림보다 커지는 만큼 (왼·위·오른·아래, 텍스처 픽셀). kx, ky = 보이는 1px이 텍스처로 몇 픽셀인지.</summary>
        public int[] Pads(float kx, float ky)
        {
            int ox = OutlineW > 0 ? (int)Math.Ceiling(OutlineW * kx) + 1 : 0, oy = OutlineW > 0 ? (int)Math.Ceiling(OutlineW * ky) + 1 : 0;
            var p = new[] { ox, oy, ox, oy };
            if (Shadow == null) return p;
            var s = ShadowPads(kx, ky);
            for (int i = 0; i < 4; i++) p[i] += s[i];
            return p;
        }

        int[] ShadowPads(float kx, float ky)
        {
            float ex = Shadow.Blur * 1.5f * kx + 1, ey = Shadow.Blur * 1.5f * ky + 1, dx = Shadow.OffsetX * kx, dy = Shadow.OffsetY * ky;
            return new[] { Up0(ex - dx), Up0(ey - dy), Up0(ex + dx), Up0(ey + dy) };
        }

        static int Up0(float v) { return Math.Max(0, (int)Math.Ceiling(v)); }

        /// <summary>외곽선 → 그림자 순서로 두른 새 캔버스. 크기는 Pads만큼 커져요.</summary>
        public Canvas Surround(Canvas c, float kx, float ky)
        {
            if (OutlineW > 0) c = Outline(c, OutlineW * kx, OutlineW * ky, (int)Math.Ceiling(OutlineW * kx) + 1, (int)Math.Ceiling(OutlineW * ky) + 1);
            return Shadow != null ? DropShadow(c, kx, ky) : c;
        }

        /// <summary>두른 것의 캐시 키.</summary>
        public string AroundKey(float kx, float ky)
        {
            string k = OutlineKey(OutlineW * kx, OutlineW * ky);
            if (Shadow != null) k += string.Format(CultureInfo.InvariantCulture, "|sh{0:0.##},{1:0.##},{2:0.##},{3:0.##},{4}", Shadow.OffsetX * kx, Shadow.OffsetY * ky, Shadow.Blur * kx, Shadow.Blur * ky, shadowKey);
            return k;
        }

        /// <summary>
        /// 그림의 투명도를 흐리고 밀어서 그림 밑에 깔아요. 많이 흐릴 때는 작게 줄여서 흐린 뒤 늘려요 (눈에 안 띄고 훨씬 빨라요).
        /// </summary>
        Canvas DropShadow(Canvas src, float kx, float ky)
        {
            float sx = Shadow.Blur * 0.5f * kx, sy = Shadow.Blur * 0.5f * ky, dx = Shadow.OffsetX * kx, dy = Shadow.OffsetY * ky;
            var pad = ShadowPads(kx, ky); int L = pad[0], T = pad[1], w = src.W + L + pad[2], h = src.H + T + pad[3];
            int f = Math.Max(1, Math.Min(16, (int)(Math.Min(sx, sy) / 2)));
            int gx = (int)Math.Ceiling(sx * 3 / f) + 2, gy = (int)Math.Ceiling(sy * 3 / f) + 2; // 줄인 칸의 여백
            int gw = (src.W + f - 1) / f + gx * 2, gh = (src.H + f - 1) / f + gy * 2;
            var a = new float[gw * gh]; float inv = 1f / (f * f);
            Work.Rows(gh - gy * 2, gw * f * 2, (r0, r1) =>
            {
                for (int j = r0; j < r1; j++)
                    for (int y = j * f; y < Math.Min(src.H, j * f + f); y++)
                        for (int x = 0, i = (y * src.W) * 4 + 3, o = (j + gy) * gw + gx; x < src.W; x++, i += 4) a[o + x / f] += src.Px[i] * inv;
            });
            var tmp = new float[a.Length];
            foreach (int r in Boxes(sx / f)) if (r > 0) { GlyphRaster.BoxH(a, tmp, gw, gh, r); var q = a; a = tmp; tmp = q; }
            foreach (int r in Boxes(sy / f)) if (r > 0) { GlyphRaster.BoxV(a, tmp, gw, gh, r); var q = a; a = tmp; tmp = q; }
            var al = a; var gr = Shadow.Gradient; var solid = PRGBA.From(Shadow.Color);
            var lut = gr != null ? new PRGBA[1025] : null;
            if (lut != null) { for (int i = 0; i <= 1024; i++) lut[i] = gr.Sample(i / 1024f); gr.T(0, 0, w, h); }
            var c = new Canvas(w, h);
            Work.Rows(h, w * 3, (r0, r1) =>
            {
                for (int y = r0; y < r1; y++)
                {
                    float v = y + 0.5f - T - dy, fy = v / f + gy - 0.5f; int y0 = (int)Math.Floor(fy); float ty = fy - y0; int iy = y - T;
                    bool row = y0 >= 0 && y0 + 1 < gh;
                    for (int x = 0, i = y * w * 4; x < w; x++, i += 4)
                    {
                        float u = x + 0.5f - L - dx, fx = u / f + gx - 0.5f; int x0 = (int)Math.Floor(fx);
                        if (row && x0 >= 0 && x0 + 1 < gw)
                        {
                            float tx = fx - x0; int p = y0 * gw + x0;
                            float cov = Clamp((al[p] * (1 - tx) + al[p + 1] * tx) * (1 - ty) + (al[p + gw] * (1 - tx) + al[p + gw + 1] * tx) * ty);
                            if (cov > 0)
                            {
                                var q = lut != null ? lut[(int)(gr.T(u, v, src.W, src.H) * 1024 + 0.5f)] : solid;
                                c.Px[i] = q.R * cov; c.Px[i + 1] = q.G * cov; c.Px[i + 2] = q.B * cov; c.Px[i + 3] = q.A * cov;
                            }
                        }
                        int ix = x - L;
                        if (ix < 0 || iy < 0 || ix >= src.W || iy >= src.H) continue;
                        int s = (iy * src.W + ix) * 4; float k = 1 - src.Px[s + 3];
                        for (int j = 0; j < 4; j++) c.Px[i + j] = src.Px[s + j] + c.Px[i + j] * k;
                    }
                }
            });
            return c;
        }

        /// <summary>가우스 흐림을 대신할 상자 흐림 3번의 반지름.</summary>
        static int[] Boxes(float sigma)
        {
            var o = new int[3];
            if (sigma < 0.3f) return o;
            int wl = (int)Math.Floor(Math.Sqrt(4 * sigma * sigma + 1)); if (wl % 2 == 0) wl--;
            int m = (int)Math.Round((12 * sigma * sigma - 3 * wl * wl - 12 * wl - 9) / (-4.0 * wl - 4));
            for (int i = 0; i < 3; i++) o[i] = ((i < m ? wl : wl + 2) - 1) / 2;
            return o;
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
            var al = new float[w * h];
            for (int y = 0; y < src.H; y++)
                for (int x = 0; x < src.W; x++) al[(y + padY) * w + x + padX] = src.Px[(y * src.W + x) * 4 + 3];
            var dist = DistanceField.Outside(al, w, h, ry > 0 ? rx / ry : 1, rx + 1); // 가로·세로 배율이 다르면 세로 거리를 맞춰요
            var solid = PRGBA.From(OutlineColor);
            var lut = OutlineGradient != null ? new PRGBA[1025] : null;
            if (lut != null) for (int i = 0; i <= 1024; i++) lut[i] = OutlineGradient.Sample(i / 1024f);
            if (OutlineGradient != null) OutlineGradient.T(0, 0, w, h); // 각도 계산을 미리
            Work.Rows(h, w * 2, (r0, r1) => {
            for (int y = r0; y < r1; y++)
            {
                int iy = y - padY;
                for (int x = 0, i = y * w * 4; x < w; x++, i += 4)
                {
                    float cov = Clamp(rx + 0.5f - dist[y * w + x]);
                    if (cov > 0)
                    {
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
            });
            return c;
        }

        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static void Mul(float[] p, int i, float k) { p[i] *= k; p[i + 1] *= k; p[i + 2] *= k; p[i + 3] *= k; }
        static void Swap(float[] p, int i, int j) { for (int k = 0; k < 4; k++) { float t = p[i + k]; p[i + k] = p[j + k]; p[j + k] = t; } }
    }
}
