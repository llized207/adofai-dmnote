// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 누끼 따기용 신경망을 돌리는 계산기. 정사각형 RGB → 같은 크기의 "물체일 확률".
    ///  - 기본: U²-Net p (cutout.bin, 모드에 들어 있음, 320×320, 가중치 float16)
    ///  - 고급: ISNet anime (따로 받는 cutout-pro.bin, 1024×1024, 가중치 int8). 둘 다 Apache-2.0.
    /// 모델 파일은 tools/cutnet.py가 만들어요: 계산 순서 + 가중치.
    /// 쓰는 계산: 3×3·1×1 합성곱(간격 1·2·4·8), 절반 줄이기, 부드럽게 늘리기, 더하기, 잇기, 시그모이드.
    /// </summary>
    public sealed class CutNet
    {
        /// <summary>입력 한 변.</summary>
        public readonly int Size;
        /// <summary>고급 모델 (입력을 0~1 그대로 넣어요).</summary>
        public readonly bool Pro;

        sealed class Op
        {
            public int Kind, C, H, W, K, Dil, CIn, Stride = 1; public bool Relu;
            public int Out; public int[] In;
            public float[] Wt, Bias;
            public byte[] Raw; public float[] Scale; // 고급: 가중치 int8 × 채널 배율 (쓸 때 풀어서 메모리를 아껴요)
            public float At(int i) { return Raw != null ? (sbyte)Raw[i] * Scale[i / (CIn * K * K)] : Wt[i]; }
        }
        readonly Op[] ops; readonly int[] lastUse; readonly int tensors;

        public CutNet(byte[] file)
        {
            var r = new BinaryReader(new MemoryStream(file));
            if (file.Length < 10 || r.ReadUInt32() != 0x4E43564B) throw new FormatException("cutout.bin");
            int ver = r.ReadUInt16(); if (ver != 1 && ver != 2) throw new FormatException("cutout.bin");
            Pro = ver == 2; Size = Pro ? r.ReadUInt16() : 320;
            tensors = r.ReadUInt16(); ops = new Op[r.ReadUInt16()]; lastUse = new int[tensors];
            for (int i = 0; i < ops.Length; i++)
            {
                var o = new Op { Kind = r.ReadByte(), In = new int[1] };
                o.In[0] = r.ReadUInt16(); o.Out = r.ReadUInt16(); o.C = r.ReadUInt16(); o.H = r.ReadUInt16(); o.W = r.ReadUInt16();
                if (o.Kind == 1)
                {
                    o.K = r.ReadByte(); o.Dil = r.ReadByte(); o.Relu = r.ReadByte() != 0; o.CIn = r.ReadUInt16();
                    int n = o.C * o.CIn * o.K * o.K;
                    if (Pro)
                    {
                        o.Stride = r.ReadByte(); o.Scale = new float[o.C]; for (int k = 0; k < o.C; k++) o.Scale[k] = r.ReadSingle();
                        o.Raw = r.ReadBytes(n); if (o.Raw.Length != n) throw new FormatException("cutout.bin");
                    }
                    else
                    {
                        var h = r.ReadBytes(n * 2); o.Wt = new float[n];
                        for (int k = 0; k < n; k++) o.Wt[k] = Half(h[k * 2] | h[k * 2 + 1] << 8);
                    }
                    o.Bias = new float[o.C]; for (int k = 0; k < o.C; k++) o.Bias[k] = r.ReadSingle();
                }
                else if (o.Kind == 4) o.In = new[] { o.In[0], (int)r.ReadUInt16() };
                else if (o.Kind == 5) { o.In = new int[r.ReadByte()]; for (int k = 0; k < o.In.Length; k++) o.In[k] = r.ReadUInt16(); }
                foreach (int t in o.In) lastUse[t] = i;
                ops[i] = o;
            }
        }

        static float Half(int h)
        {
            int e = h >> 10 & 31, m = h & 1023; float s = (h & 0x8000) != 0 ? -1 : 1;
            return e == 0 ? s * m * 5.9604645e-8f : s * (float)Math.Pow(2, e - 15) * (1 + m / 1024f);
        }

        /// <summary>계산에 쓰는 큰 메모리. 끝나면 바로 돌려줘요 (C# 배열로 하면 게임이 꺼질 때까지 수백 MB를 쥐고 있어요).</summary>
        sealed unsafe class Buf : IDisposable
        {
            public float* P; public readonly int N;
            public Buf(int n) { N = n; P = (float*)Marshal.AllocHGlobal((IntPtr)((long)n * 4)); }
            public void Dispose() { if (P != null) { Marshal.FreeHGlobal((IntPtr)P); P = null; } }
        }

        /// <summary>input: 3×Size×Size (채널 먼저). progress: 0~1. null을 돌려주면 그만둔 것.</summary>
        public unsafe float[] Run(float[] input, Action<float> progress = null, Func<bool> stop = null)
        {
            var t = new Buf[tensors];
            try
            {
                t[0] = new Buf(input.Length); Marshal.Copy(input, 0, (IntPtr)t[0].P, input.Length);
                double total = 0, done = 0; foreach (var o in ops) total += Cost(o);
                for (int i = 0; i < ops.Length; i++)
                {
                    if (stop != null && stop()) return null;
                    var o = ops[i]; int n = o.C * o.H * o.W;
                    var d = t[o.Out] = new Buf(n); var a = t[o.In[0]];
                    float* dst = d.P, src = a.P;
                    switch (o.Kind)
                    {
                        case 1: if (o.K == 1) Conv1(o, a, d); else if (o.Stride == 2) Conv2(o, a, d); else Wino(o, a, d); break;
                        case 2: MaxPool(o, a, d); break;
                        case 3: Resize(o, a, d); break;
                        case 4: { float* b = t[o.In[1]].P; for (int k = 0; k < n; k++) dst[k] = src[k] + b[k]; break; }
                        case 5: foreach (int q in o.In) { Buffer.MemoryCopy(t[q].P, dst, (long)t[q].N * 4, (long)t[q].N * 4); dst += t[q].N; } break;
                        case 6: for (int k = 0; k < n; k++) dst[k] = 1f / (1f + (float)Math.Exp(-src[k])); break;
                    }
                    foreach (int q in o.In) if (lastUse[q] == i && t[q] != null) { t[q].Dispose(); t[q] = null; }
                    done += Cost(o); if (progress != null) progress((float)(done / total));
                }
                var last = t[ops[ops.Length - 1].Out]; var r = new float[last.N];
                Marshal.Copy((IntPtr)last.P, r, 0, r.Length);
                return r;
            }
            finally { foreach (var b in t) if (b != null) b.Dispose(); }
        }

        static double Cost(Op o) { return o.Kind == 1 ? (double)o.C * o.H * o.W * o.CIn * o.K * o.K : o.C * (double)o.H * o.W * 4; }

        // ── 합성곱 ──
        // 3×3은 Winograd F(4×4, 3×3)로: 16칸을 144번 대신 36번 곱해요. 간격(dilation) d는 d×d개의 성긴 격자로 나눠 똑같이.
        static unsafe void Conv1(Op o, Buf A, Buf D)
        {
            int n = o.H * o.W;
            Work.Rows(o.C, n * o.CIn, (c0, c1) =>
            {
                float* src = A.P, dst = D.P;
                for (int c = c0; c < c1; c++)
                {
                    int d = c * n; for (int k = 0; k < n; k++) dst[d + k] = o.Bias[c];
                    for (int ci = 0; ci < o.CIn; ci++) { float w = o.At(c * o.CIn + ci); int s = ci * n; for (int k = 0; k < n; k++) dst[d + k] += w * src[s + k]; }
                    if (o.Relu) for (int k = 0; k < n; k++) if (dst[d + k] < 0) dst[d + k] = 0;
                }
            });
        }

        /// <summary>3×3, 두 칸씩 (고급 모델의 첫 층).</summary>
        static unsafe void Conv2(Op o, Buf A, Buf D)
        {
            int W = o.W, H = o.H, sw = W * 2, sh = H * 2;
            Work.Rows(o.C, W * H * o.CIn * 9, (c0, c1) =>
            {
                float* src = A.P, dst = D.P;
                for (int c = c0; c < c1; c++)
                {
                    int d = c * W * H; for (int k = 0; k < W * H; k++) dst[d + k] = o.Bias[c];
                    for (int ci = 0; ci < o.CIn; ci++)
                        for (int ky = 0; ky < 3; ky++) for (int kx = 0; kx < 3; kx++)
                        {
                            float w = o.At(((c * o.CIn + ci) * 3 + ky) * 3 + kx);
                            for (int y = 0; y < H; y++)
                            {
                                int yy = y * 2 + ky - 1; if (yy < 0 || yy >= sh) continue;
                                int s = (ci * sh + yy) * sw + kx - 1, t = d + y * W;
                                for (int x = kx == 0 ? 1 : 0; x < W; x++) { if (x * 2 + kx - 1 >= sw) break; dst[t + x] += w * src[s + x * 2]; }
                            }
                        }
                    if (o.Relu) for (int k = d; k < d + W * H; k++) if (dst[k] < 0) dst[k] = 0;
                }
            });
        }

        /// <summary>가중치를 36칸으로 미리 바꿔요: [36][C][CIn].</summary>
        static unsafe Buf Kernel(Op o)
        {
            var g = new Buf(36 * o.C * o.CIn);
            Work.Rows(o.C, o.CIn * 100, (c0, c1) =>
            {
            float* tmp = stackalloc float[18];
            for (int i = c0 * o.CIn; i < c1 * o.CIn; i++)
            {
                for (int x = 0; x < 3; x++) K1(o.At(i * 9 + x), o.At(i * 9 + 3 + x), o.At(i * 9 + 6 + x), tmp, x, 3);
                for (int y = 0; y < 6; y++) K1(tmp[y * 3], tmp[y * 3 + 1], tmp[y * 3 + 2], g.P, y * 6 * o.C * o.CIn + i, o.C * o.CIn);
            }
            });
            return g;
        }
        static unsafe void K1(float a, float b, float c, float* r, int at, int st)
        {
            r[at] = a / 4;
            r[at + st] = -(a + b + c) / 6;
            r[at + st * 2] = (-a + b - c) / 6;
            r[at + st * 3] = a / 24 + b / 12 + c / 6;
            r[at + st * 4] = a / 24 - b / 12 + c / 6;
            r[at + st * 5] = c;
        }

        static unsafe void Wino(Op o, Buf A, Buf D)
        {
            int d = o.Dil, W = o.W, H = o.H, ci = o.CIn, co = o.C;
            using (var ker = Kernel(o))
            {
            // 성긴 격자마다 4×4 조각들. 조각 줄 단위로 나눠 여러 코어가 해요
            var rows = new List<int[]>(); // 격자 시작 y, 조각 줄
            for (int oy = 0; oy < Math.Min(d, H); oy++) { int gh = (H - oy + d - 1) / d; for (int ty = 0; ty * 4 < gh; ty++) rows.Add(new[] { oy, ty }); }
            Work.Rows(rows.Count, W * 4 * ci * co / 4, (r0, r1) =>
            {
                // 조각을 여러 줄 모아서: V[36][ci][조각], M[36][co][조각] (작은 층은 한 줄이 너무 짧아서 묶을수록 빨라요)
                int rowT = 0; for (int ox = 0; ox < Math.Min(d, W); ox++) rowT += ((W - ox + d - 1) / d + 3) / 4;
                int batch = Math.Max(1, Math.Min(r1 - r0, 128 / rowT)), maxT = (rowT * batch + 3) & ~3;
                float* pp = stackalloc float[36], qp = stackalloc float[36];
                using (var V = new Buf(36 * ci * maxT)) using (var M = new Buf(36 * co * maxT))
                fixed (float* bias = o.Bias)
                {
                    float* sp = A.P, dp = D.P, vp = V.P, mp = M.P, kp = ker.P;
                    for (int rb = r0; rb < r1; rb += batch)
                    {
                        int re = Math.Min(r1, rb + batch), T = 0;
                        for (int ri = rb; ri < re; ri++)
                        {
                            int oy = rows[ri][0], ty = rows[ri][1];
                            for (int ox = 0; ox < Math.Min(d, W); ox++)
                            {
                                int gw = (W - ox + d - 1) / d;
                                for (int tx = 0; tx * 4 < gw; tx++, T++)
                                {
                                    int xa = ox + (tx * 4 - 1) * d, ya = oy + (ty * 4 - 1) * d;
                                    bool inside = xa >= 0 && ya >= 0 && xa + 5 * d < W && ya + 5 * d < H;
                                    for (int c = 0; c < ci; c++)
                                    {
                                        float* s = sp + c * W * H;
                                        if (inside)
                                            for (int y = 0; y < 6; y++)
                                            {
                                                float* s1 = s + (ya + y * d) * W + xa, p1 = pp + y * 6;
                                                p1[0] = s1[0]; p1[1] = s1[d]; p1[2] = s1[2 * d]; p1[3] = s1[3 * d]; p1[4] = s1[4 * d]; p1[5] = s1[5 * d];
                                            }
                                        else
                                            for (int y = 0; y < 6; y++)
                                            {
                                                int yy = ya + y * d;
                                                for (int x = 0; x < 6; x++) { int xx = xa + x * d; pp[y * 6 + x] = yy < 0 || yy >= H || xx < 0 || xx >= W ? 0f : s[yy * W + xx]; }
                                            }
                                        for (int x = 0; x < 6; x++) In1(pp + x, 6, qp + x, 6);
                                        for (int y = 0; y < 6; y++) In1(qp + y * 6, 1, pp + y * 6, 1);
                                        float* v = vp + c * maxT + T; int st = ci * maxT;
                                        for (int k = 0; k < 36; k++) v[k * st] = pp[k];
                                    }
                                }
                            }
                        }
                        for (int k = 0; k < 36; k++) Mul(kp + k * co * ci, vp + k * ci * maxT, mp + k * co * maxT, ci, co, maxT, (T + 3) & ~3);
                        T = 0;
                        for (int ri = rb; ri < re; ri++)
                        {
                            int oy = rows[ri][0], ty = rows[ri][1];
                            for (int ox = 0; ox < Math.Min(d, W); ox++)
                            {
                                int gw = (W - ox + d - 1) / d;
                                for (int tx = 0; tx * 4 < gw; tx++, T++)
                                    for (int c = 0; c < co; c++)
                                    {
                                        float* m = mp + c * maxT + T; int st = co * maxT;
                                        for (int k = 0; k < 36; k++) pp[k] = m[k * st];
                                        for (int x = 0; x < 6; x++) Out1(pp + x, 6, qp + x, 6);
                                        for (int y = 0; y < 4; y++) Out1(qp + y * 6, 1, pp + y * 4, 1);
                                        float* o1 = dp + c * W * H; float bb = bias[c];
                                        for (int y = 0; y < 4; y++)
                                        {
                                            int yy = oy + (ty * 4 + y) * d; if (yy >= H) break;
                                            for (int x = 0; x < 4; x++)
                                            {
                                                int xx = ox + (tx * 4 + x) * d; if (xx >= W) break;
                                                float z = pp[y * 4 + x] + bb;
                                                o1[yy * W + xx] = o.Relu && z < 0 ? 0 : z;
                                            }
                                        }
                                    }
                            }
                        }
                    }
                }
            });
            }
        }

        /// <summary>m[c][t] = Σ w[c][i]·v[i][t]. 대부분의 시간이 여기서 들어요. T는 4의 배수.</summary>
        static unsafe void Mul(float* w, float* v, float* m, int ci, int co, int st, int T)
        {
            for (int c = 0; c < co; c++, w += ci, m += st)
            {
                for (int t = 0; t < T; t++) m[t] = 0;
                int i = 0;
                for (; i + 4 <= ci; i += 4)
                {
                    float w0 = w[i], w1 = w[i + 1], w2 = w[i + 2], w3 = w[i + 3];
                    float* a = v + i * st, b = a + st, e = b + st, f = e + st, r = m, end = m + T;
                    while (r < end)
                    {
                        r[0] += w0 * a[0] + w1 * b[0] + w2 * e[0] + w3 * f[0];
                        r[1] += w0 * a[1] + w1 * b[1] + w2 * e[1] + w3 * f[1];
                        r[2] += w0 * a[2] + w1 * b[2] + w2 * e[2] + w3 * f[2];
                        r[3] += w0 * a[3] + w1 * b[3] + w2 * e[3] + w3 * f[3];
                        r += 4; a += 4; b += 4; e += 4; f += 4;
                    }
                }
                for (; i < ci; i++) { float w0 = w[i]; float* a = v + i * st; for (int t = 0; t < T; t++) m[t] += w0 * a[t]; }
            }
        }

        static unsafe void In1(float* s, int a, float* d, int b)
        {
            float s0 = s[0], s1 = s[a], s2 = s[2 * a], s3 = s[3 * a], s4 = s[4 * a], s5 = s[5 * a];
            d[0] = 4 * s0 - 5 * s2 + s4;
            float p = s4 - 4 * s2, q = s3 - 4 * s1;
            d[b] = p + q; d[2 * b] = p - q;
            p = s4 - s2; q = 2 * (s3 - s1);
            d[3 * b] = p + q; d[4 * b] = p - q;
            d[5 * b] = 4 * s1 - 5 * s3 + s5;
        }

        static unsafe void Out1(float* s, int a, float* d, int b)
        {
            float s0 = s[0], p = s[a] + s[2 * a], m = s[a] - s[2 * a], q = s[3 * a] + s[4 * a], n = s[3 * a] - s[4 * a], s5 = s[5 * a];
            d[0] = s0 + p + q; d[b] = m + 2 * n; d[2 * b] = p + 4 * q; d[3 * b] = m + 8 * n + s5;
        }

        // ── 줄이기·늘리기 ──
        static unsafe void MaxPool(Op o, Buf A, Buf D)
        {
            int W = o.W, H = o.H, sw = Side(A, o.C), sh = sw;
            Work.Rows(o.C, W * H * 2, (c0, c1) =>
            {
                float* s = A.P, d = D.P;
                for (int c = c0; c < c1; c++)
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            int i = c * sw * sh + y * 2 * sw + x * 2; bool r = x * 2 + 1 < sw, b = y * 2 + 1 < sh;
                            float v = s[i]; if (r && s[i + 1] > v) v = s[i + 1];
                            if (b) { if (s[i + sw] > v) v = s[i + sw]; if (r && s[i + sw + 1] > v) v = s[i + sw + 1]; }
                            d[c * W * H + y * W + x] = v;
                        }
            });
        }
        // 정사각형 입력만 써서 한 변의 길이는 크기로 알아요
        static int Side(Buf s, int c) { return (int)Math.Round(Math.Sqrt(s.N / c)); }

        static unsafe void Resize(Op o, Buf A, Buf D)
        {
            int W = o.W, H = o.H, sw = Side(A, o.C), sh = sw;
            Work.Rows(o.C, W * H * 2, (c0, c1) =>
            {
                float* s = A.P, d = D.P;
                for (int c = c0; c < c1; c++)
                    for (int y = 0; y < H; y++)
                    {
                        float fy = Math.Max(0, Math.Min(sh - 1, (y + 0.5f) * sh / H - 0.5f)); int y0 = (int)fy, y1 = Math.Min(sh - 1, y0 + 1); fy -= y0;
                        int a = c * sw * sh + y0 * sw, b = c * sw * sh + y1 * sw, t = c * W * H + y * W;
                        for (int x = 0; x < W; x++)
                        {
                            float fx = Math.Max(0, Math.Min(sw - 1, (x + 0.5f) * sw / W - 0.5f)); int x0 = (int)fx, x1 = Math.Min(sw - 1, x0 + 1); fx -= x0;
                            d[t + x] = (s[a + x0] * (1 - fx) + s[a + x1] * fx) * (1 - fy) + (s[b + x0] * (1 - fx) + s[b + x1] * fx) * fy;
                        }
                    }
            });
        }
    }
}
