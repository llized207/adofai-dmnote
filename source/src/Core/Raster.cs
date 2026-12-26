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

        /// <summary>
        /// 줄여 그릴 때 쓰는 작은 그림들 (절반씩, 최대 max단계. 원본은 빼고).
        /// 유니티에 만들어 달라고 하면 안 채워진 회색으로 남아 그림이 뿌옇게 비치는 일이 있어서 직접 만들어요.
        /// </summary>
        public static byte[][] Halves(byte[] px, int w, int h, int max)
        {
            var o = new List<byte[]>();
            while (o.Count < max && (w > 1 || h > 1))
            {
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2), dx = w > 1 ? 4 : 0, dy = h > 1 ? w * 4 : 0; var d = new byte[nw * nh * 4];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int a = ((h > 1 ? y * 2 : 0) * w + (w > 1 ? x * 2 : 0)) * 4, b = a + dx, c = a + dy, e = c + dx, q = (y * nw + x) * 4;
                        int wa = px[a + 3], wb = px[b + 3], wc = px[c + 3], we = px[e + 3], sum = wa + wb + wc + we;
                        d[q + 3] = (byte)((sum + 2) / 4);
                        if (sum == 0) { wa = wb = wc = we = 1; sum = 4; } // 다 투명해도 색은 이어 둬요
                        for (int k = 0; k < 3; k++) d[q + k] = (byte)((px[a + k] * wa + px[b + k] * wb + px[c + k] * wc + px[e + k] * we + sum / 2) / sum);
                    }
                o.Add(d); px = d; w = nw; h = nh;
            }
            return o.ToArray();
        }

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

        /// <summary>tw×th 로 다시 뽑아요. 줄일 땐 넓이만큼 섞는 3차 곡선, 키울 땐 쌍선형.</summary>
        public Canvas Resample(int tw, int th)
        {
            tw = Math.Max(1, tw); th = Math.Max(1, th);
            var c = new Canvas(tw, th);
            float fx = (float)W / tw, fy = (float)H / th;
            if (fx <= 1.01f && fy <= 1.01f)
            {
                // Sample과 같은 계산. 가로 자리는 줄마다 같아서 미리 구해 둬요
                var ax = new int[tw]; var bx = new int[tw]; var kx = new float[tw];
                for (int x = 0; x < tw; x++) Edge((x + 0.5f) / tw, W, out ax[x], out bx[x], out kx[x]);
                Work.Rows(th, tw * 4, (r0, r1) =>
                {
                    var d0 = Rgba; var t = To1; var px = c.Px;
                    for (int y = r0; y < r1; y++)
                    {
                        int ay, by; float fv;
                        Edge((y + 0.5f) / th, H, out ay, out by, out fv);
                        int o = y * tw * 4, ra = ay * W, rb = by * W;
                        for (int x = 0; x < tw; x++, o += 4)
                        {
                            int ia = (ra + ax[x]) * 4, ib = (ra + bx[x]) * 4, ic = (rb + ax[x]) * 4, id = (rb + bx[x]) * 4;
                            byte a0 = d0[ia + 3], a1 = d0[ib + 3], a2 = d0[ic + 3], a3 = d0[id + 3];
                            if ((a0 | a1 | a2 | a3) == 0) continue;
                            float aa = t[a0], ba = t[a1], ca = t[a2], da = t[a3], fu = kx[x];
                            px[o] = Mix(t[d0[ia]] * aa, t[d0[ib]] * ba, t[d0[ic]] * ca, t[d0[id]] * da, fu, fv);
                            px[o + 1] = Mix(t[d0[ia + 1]] * aa, t[d0[ib + 1]] * ba, t[d0[ic + 1]] * ca, t[d0[id + 1]] * da, fu, fv);
                            px[o + 2] = Mix(t[d0[ia + 2]] * aa, t[d0[ib + 2]] * ba, t[d0[ic + 2]] * ca, t[d0[id + 2]] * da, fu, fv);
                            px[o + 3] = Mix(aa, ba, ca, da, fu, fv);
                        }
                    }
                });
                return c;
            }
            return Layer(tw, th, fx, 0.5f * fx - 0.5f, fy, 0.5f * fy - 0.5f);
        }

        /// <summary>
        /// 이미지를 cw×ch 캔버스에 놓은 그림. 캔버스 픽셀 (x, y)의 가운데 = 원본 픽셀 자리 (x·ax + bx, y·ay + by).
        /// 줄이기는 원본 픽셀을 넓이만큼 고르게 섞는 3차 곡선 (칸 평균보다 또렷하고 자글거리지 않아요), 늘리기는 쌍선형.
        /// 많이 줄일 땐 먼저 정수 칸 평균으로 줄여 놓고 (한 번만) 거기서 뽑아서 빨라요.
        /// </summary>
        public unsafe Canvas Layer(int cw, int ch, float ax, float bx, float ay, float by)
        {
            int bw = ax >= 3 ? (int)(ax / 1.5f) : 1, bh = ay >= 3 ? (int)(ay / 1.5f) : 1;
            if (bw > 1 || bh > 1) return Boxed(bw, bh).Layer(cw, ch, ax / bw, (bx + 0.5f) / bw - 0.5f, ay / bh, (by + 0.5f) / bh - 0.5f);
            var c = new Canvas(cw, ch);
            // 이미지가 걸치는 캔버스 칸만
            int x0 = Math.Max(0, (int)Math.Ceiling((-1.5f - bx) / ax)), x1 = Math.Min(cw, (int)Math.Floor((W + 0.5f - bx) / ax) + 1);
            int y0 = Math.Max(0, (int)Math.Ceiling((-1.5f - by) / ay)), y1 = Math.Min(ch, (int)Math.Floor((H + 0.5f - by) / ay) + 1);
            int tw = x1 - x0, th = y1 - y0;
            if (tw <= 0 || th <= 0) return c;
            int nx, ny; int[] sx, sy;
            var kwx = Kernel(W, tw, ax, bx + x0 * ax, 1 / 255f, out nx, out sx); var kwy = Kernel(H, th, ay, by + y0 * ay, 1, out ny, out sy);
            bool solid = Solid();
            Work.Rows(th, (int)Math.Min(1 << 24, (long)tw * nx * Math.Max(1f, ay) + tw * ny), (r0, r1) =>
            {
                int len = tw * 4;
                var ring = new float[ny * len]; var at = new int[ny]; for (int k = 0; k < ny; k++) at[k] = -1; // 가로로 줄여 둔 원본 줄들 (세로로 쓸 만큼만)
                var acc = new float[len];
                fixed (byte* src = Rgba) fixed (float* kx = kwx, ky = kwy, rp = ring, sum = acc, dst = c.Px, t1 = To1) fixed (int* st = sx)
                    for (int y = r0; y < r1; y++)
                    {
                        for (int o = 0; o < len; o++) sum[o] = 0;
                        for (int k = 0; k < ny; k++)
                        {
                            float wy = ky[y * ny + k];
                            if (wy == 0) continue;
                            int yy = sy[y] + k, slot = yy % ny; float* row = rp + slot * len;
                            if (at[slot] != yy)
                            {
                                at[slot] = yy; byte* line = src + (long)yy * W * 4; float* w = kx; float* o = row;
                                for (int x = 0; x < tw; x++, o += 4, w += nx)
                                {
                                    float r = 0, g = 0, b = 0, a = 0; byte* q = line + st[x] * 4;
                                    if (solid)
                                    {
                                        for (int m = 0; m < nx; m++, q += 4) { float kw = w[m]; r += q[0] * kw; g += q[1] * kw; b += q[2] * kw; }
                                        a = 1;
                                    }
                                    else
                                        for (int m = 0; m < nx; m++, q += 4)
                                        {
                                            if (q[3] == 0) continue;
                                            float kw = w[m] * t1[q[3]];
                                            r += q[0] * kw; g += q[1] * kw; b += q[2] * kw; a += kw * 255f;
                                        }
                                    o[0] = r; o[1] = g; o[2] = b; o[3] = a;
                                }
                            }
                            for (int o = 0; o < len; o++) sum[o] += row[o] * wy;
                        }
                        float* p = dst + ((long)(y0 + y) * cw + x0) * 4;
                        for (int o = 0; o < len; o += 4, p += 4)
                        {
                            float a = sum[o + 3];
                            if (a <= 0.002f) continue;
                            if (a > 1) a = 1;
                            p[0] = In(sum[o], a); p[1] = In(sum[o + 1], a); p[2] = In(sum[o + 2], a); p[3] = a;
                        }
                    }
            });
            return c;
        }

        int solidIs = -1; // 투명한 점이 하나도 없는지 (한 번만 세요)
        unsafe bool Solid()
        {
            if (solidIs < 0)
            {
                bool ok = true; int n = W * H;
                fixed (byte* p = Rgba) for (int i = 0; i < n && ok; i++) ok = p[i * 4 + 3] == 255;
                solidIs = ok ? 1 : 0;
            }
            return solidIs == 1;
        }

        Img boxed; int boxW, boxH;

        /// <summary>bw×bh 픽셀씩 평균 낸 이미지 (마지막에 만든 것 하나는 들고 있어요: 크기를 조금씩 바꿀 때 다시 안 만들게).</summary>
        unsafe Img Boxed(int bw, int bh)
        {
            lock (this)
            {
                if (boxed != null && boxW == bw && boxH == bh) return boxed;
                int tw = (W + bw - 1) / bw, th = (H + bh - 1) / bh; bool solid = Solid();
                var r = new Img { W = tw, H = th, Rgba = new byte[tw * th * 4] };
                Work.Rows(th, W * bh / 2, (r0, r1) =>
                {
                    var acc = new int[tw * 5];
                    fixed (byte* src = Rgba, dst = r.Rgba) fixed (int* sum = acc)
                        for (int y = r0; y < r1; y++)
                        {
                            for (int i = 0; i < tw * 5; i++) sum[i] = 0;
                            int ye = Math.Min(H, (y + 1) * bh);
                            for (int yy = y * bh; yy < ye; yy++)
                            {
                                byte* q = src + (long)yy * W * 4; int* s = sum;
                                for (int x = 0; x < W; s += 5)
                                {
                                    int xe = Math.Min(W, x + bw), sr = 0, sg = 0, sb = 0, sa = 0; s[4] += xe - x;
                                    if (solid) for (; x < xe; x++, q += 4) { sr += q[0]; sg += q[1]; sb += q[2]; }
                                    else for (; x < xe; x++, q += 4) { int a = q[3]; if (a == 0) continue; sr += (q[0] * a + 127) / 255; sg += (q[1] * a + 127) / 255; sb += (q[2] * a + 127) / 255; sa += a; }
                                    s[0] += sr; s[1] += sg; s[2] += sb; s[3] += sa;
                                }
                            }
                            byte* p = dst + (long)y * tw * 4; int* t = sum;
                            for (int x = 0; x < tw; x++, p += 4, t += 5)
                            {
                                int n = t[4];
                                if (solid) { p[0] = (byte)((t[0] + n / 2) / n); p[1] = (byte)((t[1] + n / 2) / n); p[2] = (byte)((t[2] + n / 2) / n); p[3] = 255; continue; }
                                int a = t[3];
                                if (a == 0) continue;
                                p[0] = (byte)Math.Min(255, (t[0] * 255L + a / 2) / a); p[1] = (byte)Math.Min(255, (t[1] * 255L + a / 2) / a); p[2] = (byte)Math.Min(255, (t[2] * 255L + a / 2) / a);
                                p[3] = (byte)((a + n / 2) / n);
                            }
                        }
                });
                boxed = r; boxW = bw; boxH = bh;
                return r;
            }
        }

        static float In(float v, float a) { return v < 0 ? 0 : v > a ? a : v; }

        /// <summary>한 방향의 섞는 비율: t칸, 칸 i의 가운데 = 원본 자리 i·f + b (칸마다 taps개, start부터). 늘리는 방향이면 쌍선형.</summary>
        static float[] Kernel(int n, int t, float f, float b, float mul, out int taps, out int[] start)
        {
            bool up = f <= 1.01f; float sc = up ? 1 : f, sup = up ? 1 : 2 * f;
            taps = Math.Min(n, (int)Math.Ceiling(sup * 2) + 1); start = new int[t];
            var k = new float[t * taps];
            for (int i = 0; i < t; i++)
            {
                float c = i * f + b, sum = 0; c = Math.Max(0, Math.Min(n - 1, c)); int s = Math.Max(0, Math.Min(n - taps, (int)Math.Ceiling(c - sup)));
                start[i] = s;
                for (int m = 0; m < taps; m++)
                {
                    float x = Math.Abs(s + m - c) / sc, w = up ? Math.Max(0, 1 - x) : Cubic(x);
                    k[i * taps + m] = w; sum += w;
                }
                if (Math.Abs(sum) > 1e-6f) for (int m = 0; m < taps; m++) k[i * taps + m] *= mul / sum;
            }
            return k;
        }

        // ── 키 이미지: 보이는 크기로 미리 줄여 두기 ──
        List<Img> fits; bool sharp;

        /// <summary>화면에 w×h 픽셀로 보일 이미지. 원본이 더 크면 그 크기로 곱게 줄인 것 (같은 크기는 한 번만 만들어요).</summary>
        public Img Fit(float w, float h)
        {
            int tw = Math.Max(1, Math.Min(W, (int)Math.Ceiling(w - 0.01f))), th = Math.Max(1, Math.Min(H, (int)Math.Ceiling(h - 0.01f)));
            if (W <= tw * 1.02f && H <= th * 1.02f) return this;
            lock (this)
            {
                if (fits == null) fits = new List<Img>();
                foreach (var q in fits) if (q.W == tw && q.H == th) return q;
                var r = new Img { W = tw, H = th, Rgba = Bytes(Resample(tw, th)), sharp = true };
                if (fits.Count >= 4) fits.RemoveAt(0);
                fits.Add(r);
                return r;
            }
        }

        static byte[] Bytes(Canvas c) { var b = c.ToRgba32(false); c.Release(); return b; }

        public void Unfit() { lock (this) { fits = null; boxed = null; } }

        /// <summary>(u, v) 자리의 색. 크기에 맞춰 줄인 이미지면 반 픽셀 어긋나도 안 흐려지게 3차 곡선으로.</summary>
        public PRGBA At(float u, float v)
        {
            if (!sharp) return Sample(u, v);
            float x = u * W - 0.5f, y = v * H - 0.5f; int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); float fx = x - x0, fy = y - y0;
            float r = 0, g = 0, b = 0, a = 0; var t = To1; var d = Rgba;
            for (int j = -1; j <= 2; j++)
            {
                float wy = Cubic(j - fy); int yy = Math.Max(0, Math.Min(H - 1, y0 + j)) * W;
                for (int i = -1; i <= 2; i++)
                {
                    int q = (yy + Math.Max(0, Math.Min(W - 1, x0 + i))) * 4; float w = wy * Cubic(i - fx) * t[d[q + 3]];
                    r += t[d[q]] * w; g += t[d[q + 1]] * w; b += t[d[q + 2]] * w; a += w;
                }
            }
            if (a <= 0.002f) return new PRGBA(0, 0, 0, 0);
            if (a > 1) a = 1;
            return new PRGBA(In(r, a), In(g, a), In(b, a), a);
        }

        static float Cubic(float x) { x = Math.Abs(x); return x < 1 ? (1.5f * x - 2.5f) * x * x + 1 : x < 2 ? ((-0.5f * x + 2.5f) * x - 4) * x + 2 : 0; }

        static void Edge(float u, int n, out int a, out int b, out float f)
        {
            float x = u * n - 0.5f;
            a = (int)Math.Floor(x); f = x - a; b = a + 1;
            if (a < 0) a = 0; else if (a >= n) a = n - 1;
            if (b < 0) b = 0; else if (b >= n) b = n - 1;
        }
    }

    /// <summary>premultiplied float RGBA 캔버스. 첫 줄 = 위.</summary>
    public sealed class Canvas
    {
        public readonly int W, H;
        public float[] Px;
        /// <summary>텍스처로 바꿀 때: 이어 붙일 수 있게 / 작게 줄여 그려도 안 자글거리게.</summary>
        public bool Repeat, Mips;
        /// <summary>그림이 든 것: 작게 그려도 깨끗하게 단계별로 줄인 것까지 만들어 둬요 (편집 창에서 축소해서 볼 때).</summary>
        public bool Fine;

        /// <summary>w×h로 줄인 것 (절반쯤). 넓이만큼 섞어요.</summary>
        public unsafe Canvas Half(int w, int h)
        {
            var c = new Canvas(w, h); int nx, ny; int[] sx, sy;
            var kx = Boxes(W, w, out nx, out sx); var ky = Boxes(H, h, out ny, out sy);
            Work.Rows(h, w * nx * ny, (r0, r1) =>
            {
                fixed (float* src = Px, dst = c.Px, wx = kx)
                    for (int y = r0; y < r1; y++)
                    {
                        float* o = dst + (long)y * w * 4;
                        for (int j = 0; j < ny; j++)
                        {
                            float wy = ky[y * ny + j];
                            if (wy == 0) continue;
                            float* row = src + (long)(sy[y] + j) * W * 4; float* p = o; float* k = wx;
                            for (int x = 0; x < w; x++, p += 4, k += nx)
                            {
                                float* q = row + sx[x] * 4;
                                for (int i = 0; i < nx; i++, q += 4) { float f = k[i] * wy; p[0] += q[0] * f; p[1] += q[1] * f; p[2] += q[2] * f; p[3] += q[3] * f; }
                            }
                        }
                    }
            });
            return c;
        }

        /// <summary>n칸 → t칸으로 넓이만큼 나눠 갖는 비율.</summary>
        static float[] Boxes(int n, int t, out int taps, out int[] start)
        {
            float f = (float)n / t; taps = Math.Min(n, n % t == 0 ? n / t : (int)Math.Ceiling(f) + 1); start = new int[t]; var k = new float[t * taps];
            for (int i = 0; i < t; i++)
            {
                float a = i * f, b = Math.Min(n, a + f), sum = 0; int s = start[i] = Math.Min(n - taps, (int)(a + 1e-4f));
                for (int m = 0; m < taps; m++) { float w = Math.Max(0, Math.Min(b, s + m + 1) - Math.Max(a, s + m)); k[i * taps + m] = w; sum += w; }
                for (int m = 0; m < taps; m++) k[i * taps + m] /= sum;
            }
            return k;
        }

        /// <summary>다 쓴 뒤: 크기만 남기고 픽셀 배열은 다른 굽기가 다시 써요.</summary>
        public void Release() { var p = Px; Px = null; Pool.Return(p); }

        public Canvas(int w, int h)
        {
            W = Math.Max(1, w);
            H = Math.Max(1, h);
            Px = Pool.Rent(W * H * 4); // (길이는 더 클 수 있어요)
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

        public PRGBA At(int x, int y) { int i = (y * W + x) * 4; return new PRGBA(Px[i], Px[i + 1], Px[i + 2], Px[i + 3]); }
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
            Work.Rows(H, W * 2, (r0, r1) =>
            {
            int none = 0;
            for (int y = r0; y < r1; y++)
            {
                lo[y] = W; hi[y] = -1;
                int o = (flipY ? H - 1 - y : y) * W * 4;
                for (int x = 0, p = y * W; x < W; x++, p++, o += 4)
                {
                    int i = p * 4;
                    float a = px[i + 3];
                    if (a <= 1e-4f) { none++; continue; } // 투명: 0 (아래에서 이웃 색으로 채워요)
                    float r = px[i] / a, g = px[i + 1] / a, b = px[i + 2] / a;
                    known[p] = true;
                    if (x < lo[y]) lo[y] = x;
                    hi[y] = x;
                    outb[o] = ToByte(r); outb[o + 1] = ToByte(g); outb[o + 2] = ToByte(b); outb[o + 3] = ToByte(a);
                }
            }
            System.Threading.Interlocked.Add(ref holes, none);
            });
            if (holes == 0 || holes == n) return outb;
            // 2번 번지기: 색이 있는 곳 바로 옆 (1칸 → 2칸)의 투명한 픽셀만
            int[] fill = null; var fillC = new List<float>(); // 첫 번째에 채운 픽셀 → 색이 있는 자리 (+1)
            var addP = new List<int>(); var addC = new List<float>();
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
                                int c;
                                if (pass > 0 && (c = fill[q]) > 0) { r += fillC[c - 1]; g += fillC[c]; b += fillC[c + 1]; }
                                else { int i = q * 4; float a = px[i + 3]; r += px[i] / a; g += px[i + 1] / a; b += px[i + 2] / a; }
                                cnt++;
                            }
                        }
                        if (cnt > 0) { addP.Add(p); addC.Add(r / cnt); addC.Add(g / cnt); addC.Add(b / cnt); }
                    }
                }
                if (pass == 0) { fill = new int[n]; fillC.AddRange(addC); }
                for (int k = 0; k < addP.Count; k++)
                {
                    int p = addP[k], y = p / W, x = p - y * W, o = ((flipY ? H - 1 - y : y) * W + x) * 4;
                    known[p] = true;
                    if (pass == 0) fill[p] = k * 3 + 1;
                    if (x < lo[y]) lo[y] = x;
                    if (x > hi[y]) hi[y] = x;
                    outb[o] = ToByte(addC[k * 3]); outb[o + 1] = ToByte(addC[k * 3 + 1]); outb[o + 2] = ToByte(addC[k * 3 + 2]);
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
