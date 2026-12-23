// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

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
            int x1 = x0 + 1, y1 = y0 + 1;
            if (x0 < 0) x0 = 0; else if (x0 >= W) x0 = W - 1;
            if (x1 < 0) x1 = 0; else if (x1 >= W) x1 = W - 1;
            if (y0 < 0) y0 = 0; else if (y0 >= H) y0 = H - 1;
            if (y1 < 0) y1 = 0; else if (y1 >= H) y1 = H - 1;
            var d = Rgba; var t = To1;
            int ia = (y0 * W + x0) * 4, ib = (y0 * W + x1) * 4, ic = (y1 * W + x0) * 4, id = (y1 * W + x1) * 4;
            float aa = t[d[ia + 3]], ba = t[d[ib + 3]], ca = t[d[ic + 3]], da = t[d[id + 3]];
            if (aa == 0 && ba == 0 && ca == 0 && da == 0) return new PRGBA(0, 0, 0, 0);
            return new PRGBA(
                Mix(t[d[ia]] * aa, t[d[ib]] * ba, t[d[ic]] * ca, t[d[id]] * da, fx, fy),
                Mix(t[d[ia + 1]] * aa, t[d[ib + 1]] * ba, t[d[ic + 1]] * ca, t[d[id + 1]] * da, fx, fy),
                Mix(t[d[ia + 2]] * aa, t[d[ib + 2]] * ba, t[d[ic + 2]] * ca, t[d[id + 2]] * da, fx, fy),
                Mix(aa, ba, ca, da, fx, fy));
        }

        static float Mix(float a, float b, float c, float d, float fx, float fy)
        {
            float p = a + (b - a) * fx, q = c + (d - c) * fx;
            return p + (q - p) * fy;
        }

        /// <summary>바이트 → 0~1.</summary>
        static readonly float[] To1 = MakeTo1();
        static float[] MakeTo1() { var t = new float[256]; for (int i = 0; i < 256; i++) t[i] = i / 255f; return t; }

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
            var d = Rgba; var t1 = To1;
            for (int y = 0; y < th; y++)
            {
                int y0 = (int)(y * fy), y1 = Math.Max(y0 + 1, Math.Min(H, (int)Math.Ceiling((y + 1) * fy)));
                for (int x = 0; x < tw; x++)
                {
                    int x0 = (int)(x * fx), x1 = Math.Max(x0 + 1, Math.Min(W, (int)Math.Ceiling((x + 1) * fx)));
                    float r = 0, g = 0, b = 0, a = 0; int n = 0;
                    for (int yy = y0; yy < y1; yy++)
                    {
                        int q = (yy * W + x0) * 4;
                        for (int xx = x0; xx < x1; xx++, q += 4)
                        {
                            float al = t1[d[q + 3]];
                            n++;
                            if (al == 0) continue;
                            r += t1[d[q]] * al; g += t1[d[q + 1]] * al; b += t1[d[q + 2]] * al; a += al;
                        }
                    }
                    if (a > 0) c.Set(x, y, new PRGBA(r / n, g / n, b / n, a / n));
                }
            }
            return c;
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
            var px = Px;
            var outb = new byte[n * 4];
            var known = new bool[n];
            // 줄마다 색이 있는 범위 (빈 곳은 통째로 건너뛰려고)
            var lo = new int[H]; var hi = new int[H];
            int holes = 0;
            for (int y = 0; y < H; y++)
            {
                lo[y] = W; hi[y] = -1;
                int o = (flipY ? H - 1 - y : y) * W * 4;
                for (int x = 0, p = y * W; x < W; x++, p++, o += 4)
                {
                    int i = p * 4;
                    float a = px[i + 3];
                    if (a <= 1e-4f) { holes++; continue; } // 투명: 0 (아래에서 이웃 색으로 채워요)
                    float r = px[i] / a, g = px[i + 1] / a, b = px[i + 2] / a;
                    known[p] = true;
                    if (x < lo[y]) lo[y] = x;
                    hi[y] = x;
                    outb[o] = ToByte(r); outb[o + 1] = ToByte(g); outb[o + 2] = ToByte(b); outb[o + 3] = ToByte(a);
                }
            }
            if (holes == 0 || holes == n) return outb;
            // 2번 번지기: 색이 있는 곳 바로 옆 (1칸 → 2칸)의 투명한 픽셀만
            var fill = new Dictionary<int, float[]>();
            var addP = new List<int>(); var addC = new List<float[]>();
            for (int pass = 0; pass < 2; pass++)
            {
                addP.Clear(); addC.Clear();
                for (int y = 0; y < H; y++)
                {
                    int x0 = W, x1 = -1;
                    for (int yy = Math.Max(0, y - 1); yy <= y + 1 && yy < H; yy++) { if (lo[yy] < x0) x0 = lo[yy]; if (hi[yy] > x1) x1 = hi[yy]; }
                    if (x1 < 0) continue;
                    x0 = Math.Max(0, x0 - 1); x1 = Math.Min(W - 1, x1 + 1);
                    for (int x = x0; x <= x1; x++)
                    {
                        int p = y * W + x;
                        if (known[p]) continue;
                        float r = 0, g = 0, b = 0; int cnt = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int yy = y + dy;
                            if (yy < 0 || yy >= H) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx;
                                if (xx < 0 || xx >= W) continue;
                                int q = yy * W + xx;
                                if (!known[q]) continue;
                                float[] c;
                                if (pass > 0 && fill.TryGetValue(q, out c)) { r += c[0]; g += c[1]; b += c[2]; }
                                else { int i = q * 4; float a = px[i + 3]; r += px[i] / a; g += px[i + 1] / a; b += px[i + 2] / a; }
                                cnt++;
                            }
                        }
                        if (cnt > 0) { addP.Add(p); addC.Add(new[] { r / cnt, g / cnt, b / cnt }); }
                    }
                }
                for (int k = 0; k < addP.Count; k++)
                {
                    int p = addP[k], y = p / W, x = p - y * W, o = ((flipY ? H - 1 - y : y) * W + x) * 4;
                    var c = addC[k];
                    known[p] = true;
                    if (pass == 0) fill[p] = c;
                    if (x < lo[y]) lo[y] = x;
                    if (x > hi[y]) hi[y] = x;
                    outb[o] = ToByte(c[0]); outb[o + 1] = ToByte(c[1]); outb[o + 2] = ToByte(c[2]);
                    outb[o + 3] = ToByte(px[p * 4 + 3]);
                }
            }
            return outb;
        }

        static byte ToByte(float v)
        {
            // Math.Round(v * 255) 와 같아요 (딱 절반이면 짝수로)
            double x = v * 255f;
            if (!(x > 0)) return 0;
            if (x >= 255) return 255;
            double y = x + 0.5;
            int i = (int)y;
            if (i == y && (i & 1) == 1) i--;
            return (byte)i;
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
