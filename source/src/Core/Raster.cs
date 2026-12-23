// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>디코드된 이미지 (straight RGBA, 첫 줄 = 위).</summary>
    public sealed class Img
    {
        public int W, H;
        public byte[] Rgba;
        /// <summary>움직이는 이미지(GIF·WebP)면 프레임들 (첫 프레임 = 이 Img 내용), 아니면 null.</summary>
        public Img[] Frames;
        public int[] Delays;
        public int TotalMs;
        public bool Animated { get { return Frames != null && Frames.Length > 1 && TotalMs > 0; } }

        /// <summary>ms 시점의 프레임 번호 (계속 반복).</summary>
        public static int FrameIndex(int[] delays, int total, double ms)
        {
            if (delays == null || delays.Length <= 1 || total <= 0) return 0;
            double t = ms % total; if (t < 0) t += total;
            for (int i = 0; i < delays.Length; i++) { t -= delays[i]; if (t < 0) return i; }
            return delays.Length - 1;
        }

        /// <summary>쌍선형 샘플, premultiplied 결과. 범위 밖은 투명.</summary>
        public PRGBA Sample(float u, float v)
        {
            float x = u * W - 0.5f, y = v * H - 0.5f;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            PRGBA a = Px(x0, y0), b = Px(x0 + 1, y0), c = Px(x0, y0 + 1), d = Px(x0 + 1, y0 + 1);
            return PRGBA.Lerp(PRGBA.Lerp(a, b, fx), PRGBA.Lerp(c, d, fx), fy);
        }

        /// <summary>tw×th 로 다시 뽑아요. 줄일 땐 칸 평균, 키울 땐 쌍선형.</summary>
        public Canvas Resample(int tw, int th)
        {
            tw = Math.Max(1, tw); th = Math.Max(1, th);
            var c = new Canvas(tw, th);
            float fx = (float)W / tw, fy = (float)H / th;
            if (fx <= 1.01f && fy <= 1.01f)
            {
                for (int y = 0; y < th; y++)
                    for (int x = 0; x < tw; x++)
                        c.Set(x, y, Sample((x + 0.5f) / tw, (y + 0.5f) / th));
                return c;
            }
            for (int y = 0; y < th; y++)
            {
                int y0 = (int)(y * fy), y1 = Math.Max(y0 + 1, Math.Min(H, (int)Math.Ceiling((y + 1) * fy)));
                for (int x = 0; x < tw; x++)
                {
                    int x0 = (int)(x * fx), x1 = Math.Max(x0 + 1, Math.Min(W, (int)Math.Ceiling((x + 1) * fx)));
                    float r = 0, g = 0, b = 0, a = 0; int n = 0;
                    for (int yy = y0; yy < y1; yy++)
                        for (int xx = x0; xx < x1; xx++)
                        {
                            var p = Px(xx, yy);
                            r += p.R; g += p.G; b += p.B; a += p.A; n++;
                        }
                    c.Set(x, y, new PRGBA(r / n, g / n, b / n, a / n));
                }
            }
            return c;
        }

        PRGBA Px(int x, int y)
        {
            // 가장자리는 늘려서 (경계 안쪽만 칠하므로 바깥은 마스크가 처리)
            if (x < 0) x = 0; else if (x >= W) x = W - 1;
            if (y < 0) y = 0; else if (y >= H) y = H - 1;
            int i = (y * W + x) * 4;
            float a = Rgba[i + 3] / 255f;
            return new PRGBA(Rgba[i] / 255f * a, Rgba[i + 1] / 255f * a, Rgba[i + 2] / 255f * a, a);
        }
    }

    /// <summary>premultiplied float RGBA 캔버스. 첫 줄 = 위.</summary>
    public sealed class Canvas
    {
        public readonly int W, H;
        public float[] Px;
        /// <summary>텍스처로 바꾼 뒤: 크기만 남기고 픽셀은 놓아줘요.</summary>
        public void Release() { Px = null; }

        public Canvas(int w, int h)
        {
            W = Math.Max(1, w);
            H = Math.Max(1, h);
            Px = new float[W * H * 4];
        }

        public void Over(int x, int y, PRGBA c, float cov)
        {
            if (cov <= 0) return;
            float r = c.R * cov, g = c.G * cov, b = c.B * cov, a = c.A * cov;
            if (a <= 0 && r <= 0 && g <= 0 && b <= 0) return;
            int i = (y * W + x) * 4;
            float k = 1f - a;
            Px[i] = r + Px[i] * k;
            Px[i + 1] = g + Px[i + 1] * k;
            Px[i + 2] = b + Px[i + 2] * k;
            Px[i + 3] = a + Px[i + 3] * k;
        }

        /// <summary>위아래를 뒤집은 복사본.</summary>
        public Canvas FlippedY()
        {
            var c = new Canvas(W, H);
            int row = W * 4;
            for (int y = 0; y < H; y++) Array.Copy(Px, y * row, c.Px, (H - 1 - y) * row, row);
            return c;
        }

        public void Set(int x, int y, PRGBA c)
        {
            int i = (y * W + x) * 4;
            Px[i] = c.R; Px[i + 1] = c.G; Px[i + 2] = c.B; Px[i + 3] = c.A;
        }

        /// <summary>
        /// straight RGBA 바이트로 바꿔요. 투명한 곳의 색은 이웃 색으로 채워서(번짐) 쌍선형 필터에서 검은 테두리가 안 생기게 해요.
        /// flipY = true 이면 첫 줄이 아래 (Unity 텍스처 순서).
        /// </summary>
        public byte[] ToRgba32(bool flipY)
        {
            int n = W * H;
            var rgb = new float[n * 3];
            var alpha = new float[n];
            var known = new bool[n];
            for (int p = 0; p < n; p++)
            {
                float a = Px[p * 4 + 3];
                alpha[p] = a;
                if (a > 1e-4f)
                {
                    rgb[p * 3] = Px[p * 4] / a;
                    rgb[p * 3 + 1] = Px[p * 4 + 1] / a;
                    rgb[p * 3 + 2] = Px[p * 4 + 2] / a;
                    known[p] = true;
                }
            }
            // 2번 번지기
            for (int pass = 0; pass < 2; pass++)
            {
                var add = new bool[n];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int p = y * W + x;
                        if (known[p]) continue;
                        float r = 0, g = 0, b = 0; int cnt = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                                int q = yy * W + xx;
                                if (!known[q]) continue;
                                r += rgb[q * 3]; g += rgb[q * 3 + 1]; b += rgb[q * 3 + 2]; cnt++;
                            }
                        if (cnt > 0)
                        {
                            rgb[p * 3] = r / cnt; rgb[p * 3 + 1] = g / cnt; rgb[p * 3 + 2] = b / cnt;
                            add[p] = true;
                        }
                    }
                for (int p = 0; p < n; p++) if (add[p]) known[p] = true;
            }
            var outb = new byte[n * 4];
            for (int y = 0; y < H; y++)
            {
                int oy = flipY ? H - 1 - y : y;
                for (int x = 0; x < W; x++)
                {
                    int p = y * W + x, o = (oy * W + x) * 4;
                    outb[o] = ToByte(rgb[p * 3]);
                    outb[o + 1] = ToByte(rgb[p * 3 + 1]);
                    outb[o + 2] = ToByte(rgb[p * 3 + 2]);
                    outb[o + 3] = ToByte(alpha[p]);
                }
            }
            return outb;
        }

        static byte ToByte(float v)
        {
            int i = (int)Math.Round(v * 255f);
            return (byte)(i < 0 ? 0 : (i > 255 ? 255 : i));
        }
    }

    public static class Sdf
    {
        /// <summary>둥근 사각형 [x0,x0+w]×[y0,y0+h], 반경 r 의 부호 거리 (안쪽 음수).</summary>
        public static float RoundRect(float px, float py, float x0, float y0, float w, float h, float r)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            r = Math.Max(0, Math.Min(r, Math.Min(hw, hh)));
            float qx = Math.Abs(px - (x0 + hw)) - (hw - r);
            float qy = Math.Abs(py - (y0 + hh)) - (hh - r);
            float ox = Math.Max(qx, 0), oy = Math.Max(qy, 0);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0) - r;
        }

        /// <summary>거리(캔버스 px)를 1px 안티앨리어싱 덮임 정도로.</summary>
        public static float Cov(float d) { return d >= 0.5f ? 0 : (d <= -0.5f ? 1 : 0.5f - d); }

        /// <summary>가우스로 흐린 가장자리 덮임 (CSS box-shadow 근사). sigma = blur/2.</summary>
        public static float Blurred(float d, float sigma)
        {
            if (sigma <= 0.01f) return Cov(d);
            return 0.5f * Erfc(d / (sigma * 1.41421356f));
        }

        static float Erfc(float x)
        {
            // Abramowitz-Stegun 7.1.26
            double z = Math.Abs(x);
            double t = 1.0 / (1.0 + 0.3275911 * z);
            double y = 1.0 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-z * z);
            double erf = x >= 0 ? y : -y;
            return (float)(1.0 - erf);
        }
    }
}
