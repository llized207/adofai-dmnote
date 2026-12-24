// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 누끼 따기용 작은 신경망(U²-Net p, Apache-2.0)을 돌리는 계산기. 320×320 RGB → 320×320 "물체일 확률".
    /// 모델 파일(cutout.bin)은 tools/cutnet.py가 만들어요: 계산 순서 + 가중치(float16).
    /// 쓰는 계산: 3×3·1×1 합성곱(간격 1·2·4·8), 절반 줄이기, 부드럽게 늘리기, 더하기, 잇기, 시그모이드.
    /// </summary>
    public sealed class CutNet
    {
        public const int Size = 320;

        sealed class Op
        {
            public int Kind, C, H, W, K, Dil, CIn; public bool Relu;
            public int Out; public int[] In;
            public float[] Wt, Bias;
        }
        readonly Op[] ops; readonly int[] lastUse; readonly int tensors;

        public CutNet(byte[] file)
        {
            var r = new BinaryReader(new MemoryStream(file));
            if (file.Length < 10 || r.ReadUInt32() != 0x4E43564B || r.ReadUInt16() != 1) throw new FormatException("cutout.bin");
            tensors = r.ReadUInt16(); ops = new Op[r.ReadUInt16()]; lastUse = new int[tensors];
            for (int i = 0; i < ops.Length; i++)
            {
                var o = new Op { Kind = r.ReadByte(), In = new int[1] };
                o.In[0] = r.ReadUInt16(); o.Out = r.ReadUInt16(); o.C = r.ReadUInt16(); o.H = r.ReadUInt16(); o.W = r.ReadUInt16();
                if (o.Kind == 1)
                {
                    o.K = r.ReadByte(); o.Dil = r.ReadByte(); o.Relu = r.ReadByte() != 0; o.CIn = r.ReadUInt16();
                    int n = o.C * o.CIn * o.K * o.K;
                    var h = r.ReadBytes(n * 2); o.Wt = new float[n];
                    for (int k = 0; k < n; k++) o.Wt[k] = Half(h[k * 2] | h[k * 2 + 1] << 8);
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

        /// <summary>input: 3×320×320 (채널 먼저, 정규화된 값). progress: 0~1. null을 돌려주면 그만둔 것.</summary>
        public float[] Run(float[] input, Action<float> progress = null, Func<bool> stop = null)
        {
            var t = new float[tensors][]; t[0] = input;
            var pool = new Dictionary<int, Stack<float[]>>(); // 다 쓴 배열은 다시 써요
            double total = 0, done = 0; foreach (var o in ops) total += Cost(o);
            for (int i = 0; i < ops.Length; i++)
            {
                if (stop != null && stop()) return null;
                var o = ops[i]; int n = o.C * o.H * o.W;
                Stack<float[]> free;
                var dst = pool.TryGetValue(n, out free) && free.Count > 0 ? free.Pop() : new float[n];
                var a = t[o.In[0]];
                switch (o.Kind)
                {
                    case 1: Conv(o, a, dst); break;
                    case 2: MaxPool(o, a, dst); break;
                    case 3: Resize(o, a, dst); break;
                    case 4: { var b = t[o.In[1]]; for (int k = 0; k < n; k++) dst[k] = a[k] + b[k]; break; }
                    case 5: { int at = 0; foreach (int s in o.In) { int len = SizeOf(s); Buffer.BlockCopy(t[s], 0, dst, at * 4, len * 4); at += len; } break; }
                    case 6: for (int k = 0; k < n; k++) dst[k] = 1f / (1f + (float)Math.Exp(-a[k])); break;
                }
                t[o.Out] = dst;
                foreach (int s in o.In)
                    if (lastUse[s] == i && s != 0 && t[s] != null)
                    {
                        if (!pool.TryGetValue(t[s].Length, out free)) pool[t[s].Length] = free = new Stack<float[]>();
                        free.Push(t[s]); t[s] = null;
                    }
                done += Cost(o); if (progress != null) progress((float)(done / total));
            }
            return t[ops[ops.Length - 1].Out];
        }

        static double Cost(Op o) { return o.Kind == 1 ? (double)o.C * o.H * o.W * o.CIn * o.K * o.K : 0; }
        int SizeOf(int tensor) { foreach (var o in ops) if (o.Out == tensor) return o.C * o.H * o.W; return 0; }

        // ── 합성곱 ──
        // 3×3은 Winograd F(4×4, 3×3)로: 16칸을 144번 대신 36번 곱해요. 간격(dilation) d는 d×d개의 성긴 격자로 나눠 똑같이.
        static void Conv(Op o, float[] src, float[] dst)
        {
            if (o.K == 1) { Conv1(o, src, dst); return; }
            Wino(o, src, dst);
        }

        static void Conv1(Op o, float[] src, float[] dst)
        {
            int n = o.H * o.W;
            Work.Rows(o.C, n * o.CIn, (c0, c1) =>
            {
                for (int c = c0; c < c1; c++)
                {
                    int d = c * n; for (int k = 0; k < n; k++) dst[d + k] = o.Bias[c];
                    for (int ci = 0; ci < o.CIn; ci++) { float w = o.Wt[c * o.CIn + ci]; int s = ci * n; for (int k = 0; k < n; k++) dst[d + k] += w * src[s + k]; }
                    if (o.Relu) for (int k = 0; k < n; k++) if (dst[d + k] < 0) dst[d + k] = 0;
                }
            });
        }

        /// <summary>가중치를 36칸으로 미리 바꿔요: [36][C][CIn].</summary>
        static float[] Kernel(Op o)
        {
            var g = new float[36 * o.C * o.CIn];
            var tmp = new float[18];
            for (int i = 0; i < o.C * o.CIn; i++)
            {
                for (int x = 0; x < 3; x++) K1(o.Wt[i * 9 + x], o.Wt[i * 9 + 3 + x], o.Wt[i * 9 + 6 + x], tmp, x, 3);
                for (int y = 0; y < 6; y++) K1(tmp[y * 3], tmp[y * 3 + 1], tmp[y * 3 + 2], g, y * 6 * o.C * o.CIn + i, o.C * o.CIn);
            }
            return g;
        }
        static void K1(float a, float b, float c, float[] r, int at, int st)
        {
            r[at] = a / 4;
            r[at + st] = -(a + b + c) / 6;
            r[at + st * 2] = (-a + b - c) / 6;
            r[at + st * 3] = a / 24 + b / 12 + c / 6;
            r[at + st * 4] = a / 24 - b / 12 + c / 6;
            r[at + st * 5] = c;
        }

        static unsafe void Wino(Op o, float[] src, float[] dst)
        {
            int d = o.Dil, W = o.W, H = o.H, ci = o.CIn, co = o.C;
            var ker = Kernel(o);
            // 성긴 격자마다 4×4 조각들. 조각 줄 단위로 나눠 여러 코어가 해요
            var rows = new List<int[]>(); // 격자 시작 y, 조각 줄
            for (int oy = 0; oy < Math.Min(d, H); oy++) { int gh = (H - oy + d - 1) / d; for (int ty = 0; ty * 4 < gh; ty++) rows.Add(new[] { oy, ty }); }
            Work.Rows(rows.Count, W * 4 * ci * co / 4, (r0, r1) =>
            {
                // 가로로 한 줄 전체 조각을 모아서: V[36][ci][조각], M[36][co][조각]
                int maxT = 0; for (int ox = 0; ox < Math.Min(d, W); ox++) maxT += ((W - ox + d - 1) / d + 3) / 4;
                var V = new float[36 * ci * maxT]; var M = new float[co * maxT * 36];
                var p = new float[36]; var q = new float[36];
                fixed (float* sp = src, dp = dst, vp = V, mp = M, kp = ker, pp = p, qp = q, bias = o.Bias)
                    for (int ri = r0; ri < r1; ri++)
                    {
                        int oy = rows[ri][0], ty = rows[ri][1];
                        int T = 0;
                        for (int ox = 0; ox < Math.Min(d, W); ox++)
                        {
                            int gw = (W - ox + d - 1) / d;
                            for (int tx = 0; tx * 4 < gw; tx++, T++)
                                for (int c = 0; c < ci; c++)
                                {
                                    float* s = sp + c * W * H;
                                    for (int y = 0; y < 6; y++)
                                    {
                                        int yy = oy + (ty * 4 + y - 1) * d;
                                        for (int x = 0; x < 6; x++)
                                        {
                                            int xx = ox + (tx * 4 + x - 1) * d;
                                            pp[y * 6 + x] = yy < 0 || yy >= H || xx < 0 || xx >= W ? 0f : s[yy * W + xx];
                                        }
                                    }
                                    for (int x = 0; x < 6; x++) In1(pp + x, 6, qp + x, 6);
                                    for (int y = 0; y < 6; y++) In1(qp + y * 6, 1, pp + y * 6, 1);
                                    float* v = vp + c * maxT + T; int st = ci * maxT;
                                    for (int k = 0; k < 36; k++) v[k * st] = pp[k];
                                }
                        }
                        for (int k = 0; k < 36; k++)
                        {
                            float* kk = kp + k * co * ci, vv = vp + k * ci * maxT, mm = mp + k * co * maxT;
                            for (int c = 0; c < co; c++)
                            {
                                float* m = mm + c * maxT; float* w = kk + c * ci;
                                for (int t = 0; t < T; t++) m[t] = 0;
                                int i = 0;
                                for (; i + 4 <= ci; i += 4)
                                {
                                    float w0 = w[i], w1 = w[i + 1], w2 = w[i + 2], w3 = w[i + 3];
                                    float* a = vv + i * maxT, b = a + maxT, e = b + maxT, f = e + maxT;
                                    for (int t = 0; t < T; t++) m[t] += w0 * a[t] + w1 * b[t] + w2 * e[t] + w3 * f[t];
                                }
                                for (; i < ci; i++) { float w0 = w[i]; float* a = vv + i * maxT; for (int t = 0; t < T; t++) m[t] += w0 * a[t]; }
                            }
                        }
                        T = 0;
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
            });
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
        static void MaxPool(Op o, float[] s, float[] d)
        {
            int W = o.W, H = o.H, sw = Side(s, o.C), sh = sw;
            for (int c = 0; c < o.C; c++)
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = c * sw * sh + y * 2 * sw + x * 2; bool r = x * 2 + 1 < sw, b = y * 2 + 1 < sh;
                        float v = s[i]; if (r && s[i + 1] > v) v = s[i + 1];
                        if (b) { if (s[i + sw] > v) v = s[i + sw]; if (r && s[i + sw + 1] > v) v = s[i + sw + 1]; }
                        d[c * W * H + y * W + x] = v;
                    }
        }
        // 정사각형 입력(320×320)만 써서 한 변의 길이는 배열 크기로 알아요
        static int Side(float[] s, int c) { return (int)Math.Round(Math.Sqrt(s.Length / c)); }

        static void Resize(Op o, float[] s, float[] d)
        {
            int W = o.W, H = o.H, sw = Side(s, o.C), sh = sw;
            Work.Rows(o.C, W * H * 2, (c0, c1) =>
            {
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
