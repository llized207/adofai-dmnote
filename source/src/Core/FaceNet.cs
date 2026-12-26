// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 웹캠 얼굴 추적: MediaPipe의 얼굴 찾기·얼굴 점 모델(Apache-2.0, data/facenet.bin)을 직접 돌려요. 인터넷도 다른 프로그램도 안 써요.
    /// 뒤에서 도는 스레드 하나에서만 쓰세요 (안쪽 버퍼를 계속 다시 써요).
    /// </summary>
    public sealed unsafe class FaceNet
    {
        // ── 신경망 돌리기 ──
        sealed class Op { public int Kind, A, B, O, K, S; public bool Same; public float[] W, Bias; }

        sealed class Net
        {
            public int[][] Dim; public float[][] T; public Op[] Ops; public int In; public int[] Out;

            public void Run()
            {
                foreach (var o in Ops)
                {
                    int[] a = Dim[o.A], d = Dim[o.O];
                    fixed (float* x = T[o.A], y = T[o.O])
                        switch (o.Kind)
                        {
                            case 1: fixed (float* w = o.W, b = o.Bias) if (o.K == 1) Point(x, y, w, b, a[0] * a[1], a[2], d[2]); else Conv(x, y, w, b, a, d, o); break;
                            case 2: fixed (float* w = o.W, b = o.Bias) Depth(x, y, w, b, a, d, o); break;
                            case 3:
                                {
                                    int ch = d[2], n = d[0] * d[1];
                                    fixed (float* w = o.W) { float* p = x, q = y; for (int i = 0; i < n; i++) for (int c = 0; c < ch; c++) { float v = *p++; *q++ = v >= 0 ? v : v * w[c]; } }
                                    break;
                                }
                            case 4: { int n = T[o.O].Length; fixed (float* z = T[o.B]) for (int i = 0; i < n; i++) y[i] = x[i] + z[i]; break; }
                            case 5: Pool(x, y, a, d); break;
                            case 6:
                                {
                                    int n = d[0] * d[1], c0 = a[2], c1 = d[2];
                                    for (int i = 0; i < n; i++) { float* p = x + i * c0, q = y + i * c1; int c = 0; for (; c < c0; c++) q[c] = p[c]; for (; c < c1; c++) q[c] = 0; }
                                    break;
                                }
                            default:
                                Array.Copy(T[o.A], T[o.O], T[o.A].Length);
                                if (o.B != o.A) Array.Copy(T[o.B], 0, T[o.O], T[o.A].Length, T[o.B].Length);
                                break;
                        }
                }
            }

            static void Point(float* x, float* y, float* w, float* bias, int n, int ci, int co)
            {
                for (int i = 0; i < n; i++, x += ci)
                {
                    float* k = w; int o = 0;
                    for (; o + 4 <= co; o += 4, k += ci * 4)
                    {
                        float s0 = bias[o], s1 = bias[o + 1], s2 = bias[o + 2], s3 = bias[o + 3]; float* k1 = k + ci, k2 = k1 + ci, k3 = k2 + ci;
                        for (int c = 0; c < ci; c++) { float v = x[c]; s0 += v * k[c]; s1 += v * k1[c]; s2 += v * k2[c]; s3 += v * k3[c]; }
                        y[0] = s0; y[1] = s1; y[2] = s2; y[3] = s3; y += 4;
                    }
                    for (; o < co; o++, k += ci) { float s = bias[o]; for (int c = 0; c < ci; c++) s += x[c] * k[c]; *y++ = s; }
                }
            }

            static int Before(int n, int m, int k, int s, bool same) { return same ? Math.Max(0, (m - 1) * s + k - n) / 2 : 0; }

            static void Conv(float* x, float* y, float* w, float* bias, int[] a, int[] d, Op op)
            {
                int k = op.K, s = op.S, ci = a[2], co = d[2], py = Before(a[0], d[0], k, s, op.Same), px = Before(a[1], d[1], k, s, op.Same);
                for (int j = 0; j < d[0]; j++)
                    for (int i = 0; i < d[1]; i++)
                    {
                        int y0 = j * s - py, x0 = i * s - px, ja = Math.Max(0, -y0), jb = Math.Min(k, a[0] - y0), ia = Math.Max(0, -x0), ib = Math.Min(k, a[1] - x0), n = (ib - ia) * ci;
                        float* ker = w;
                        for (int o = 0; o < co; o++, ker += k * k * ci)
                        {
                            float sum = bias[o];
                            for (int jj = ja; jj < jb; jj++) { float* p = x + ((y0 + jj) * a[1] + x0 + ia) * ci, q = ker + (jj * k + ia) * ci; for (int c = 0; c < n; c++) sum += p[c] * q[c]; }
                            *y++ = sum;
                        }
                    }
            }

            static void Depth(float* x, float* y, float* w, float* bias, int[] a, int[] d, Op op)
            {
                int k = op.K, s = op.S, ch = a[2], row = a[1] * ch, py = Before(a[0], d[0], k, s, op.Same), px = Before(a[1], d[1], k, s, op.Same);
                for (int j = 0; j < d[0]; j++)
                    for (int i = 0; i < d[1]; i++, y += ch)
                    {
                        int y0 = j * s - py, x0 = i * s - px;
                        if (k == 3 && y0 >= 0 && x0 >= 0 && y0 + 3 <= a[0] && x0 + 3 <= a[1])
                        {
                            float* p = x + y0 * row + x0 * ch, q = p + row, r = q + row; int c2 = ch * 2;
                            float* w1 = w + ch * 3, w2 = w + ch * 6;
                            for (int c = 0; c < ch; c++)
                                y[c] = bias[c] + p[c] * w[c] + p[c + ch] * w[c + ch] + p[c + c2] * w[c + c2] + q[c] * w1[c] + q[c + ch] * w1[c + ch] + q[c + c2] * w1[c + c2] + r[c] * w2[c] + r[c + ch] * w2[c + ch] + r[c + c2] * w2[c + c2];
                            continue;
                        }
                        for (int c = 0; c < ch; c++) y[c] = bias[c];
                        for (int jj = Math.Max(0, -y0); jj < k && y0 + jj < a[0]; jj++)
                            for (int ii = Math.Max(0, -x0); ii < k && x0 + ii < a[1]; ii++)
                            {
                                float* p = x + (y0 + jj) * row + (x0 + ii) * ch, q = w + (jj * k + ii) * ch;
                                for (int c = 0; c < ch; c++) y[c] += p[c] * q[c];
                            }
                    }
            }

            static void Pool(float* x, float* y, int[] a, int[] d)
            {
                int ch = a[2], row = a[1] * ch;
                for (int j = 0; j < d[0]; j++)
                    for (int i = 0; i < d[1]; i++)
                    {
                        float* p = x + j * 2 * row + i * 2 * ch, q = p + row;
                        for (int c = 0; c < ch; c++) { float m = p[c], v = p[c + ch]; if (v > m) m = v; v = q[c]; if (v > m) m = v; v = q[c + ch]; if (v > m) m = v; *y++ = m; }
                    }
            }
        }

        readonly Net find, mesh;

        /// <summary>data/facenet.bin 읽기 (만드는 건 tools/make_facenet.py). 모양이 다르면 예외.</summary>
        public FaceNet(byte[] d)
        {
            if (d.Length < 8 || d[0] != 'F' || d[1] != 'N' || d[2] != '0' || d[3] != '1') throw new FormatException("facenet.bin");
            int p = 4; find = Read(d, ref p); mesh = Read(d, ref p);
        }

        static Net Read(byte[] d, ref int p)
        {
            int at = p; Func<int> i = () => { int v = BitConverter.ToInt32(d, at); at += 4; return v; };
            Func<int, float[]> w = c => { var r = new float[c]; for (int k = 0; k < c; k++, at += 2) r[k] = Half(d[at] | d[at + 1] << 8); return r; };
            var n = new Net { Dim = new int[i()][] }; n.T = new float[n.Dim.Length][];
            for (int k = 0; k < n.Dim.Length; k++) { n.Dim[k] = new[] { i(), i(), i() }; n.T[k] = new float[n.Dim[k][0] * n.Dim[k][1] * n.Dim[k][2]]; }
            n.Ops = new Op[i()];
            for (int k = 0; k < n.Ops.Length; k++)
            {
                var o = n.Ops[k] = new Op { Kind = i(), A = i() };
                if (o.Kind == 4 || o.Kind == 7) o.B = i();
                o.O = i(); int ci = n.Dim[o.A][2], co = n.Dim[o.O][2];
                if (o.Kind <= 2) { o.K = i(); o.S = i(); o.Same = i() != 0; o.W = w(o.K * o.K * ci * (o.Kind == 1 ? co : 1)); o.Bias = w(co); }
                else if (o.Kind == 3) o.W = w(co);
            }
            n.In = i(); n.Out = new int[i()]; for (int k = 0; k < n.Out.Length; k++) n.Out[k] = i();
            p = at; return n;
        }

        static float Half(int h)
        {
            int e = h >> 10 & 31, m = h & 1023; float s = (h & 0x8000) != 0 ? -1 : 1;
            return e == 0 ? s * m / 16777216f : s * (1 + m / 1024f) * (float)Math.Pow(2, e - 15);
        }

        // ── 얼굴 찾기 → 얼굴 점 468개 ──
        /// <summary>얼굴 점 (x, y가 번갈아, 그림 px). Track이 참일 때만 맞아요.</summary>
        public readonly float[] Points = new float[468 * 2];
        /// <summary>얼굴일 가능성 (0~1).</summary>
        public float Score;
        bool have; float cx, cy, size, rot; // 다음에 볼 네모 (가운데, 한 변, 기울기)

        public void Reset() { have = false; }

        /// <summary>RGBA 그림 한 장에서 얼굴 점을 찾아요. up = 첫 줄이 그림의 맨 위. 못 찾으면 false.</summary>
        public bool Track(byte[] px, int w, int h, bool up)
        {
            bool fresh = !have;
            if (!have && !Find(px, w, h, up)) return false;
            if (!Mesh(px, w, h, up)) { have = false; if (fresh) return false; return Find(px, w, h, up) && Mesh(px, w, h, up) || (have = false); }
            return true;
        }

        static float Sig(float v) { return 1 / (1 + (float)Math.Exp(-Math.Max(-60, Math.Min(60, v)))); }

        bool Find(byte[] px, int w, int h, bool up)
        {
            float side = Math.Max(w, h);
            Crop(px, w, h, up, w / 2f, h / 2f, side, 0, find.T[find.In], 128, 2, -1);
            find.Run();
            float[] box = find.T[find.Out[0]], sc = find.T[find.Out[1]]; int best = -1; float top = 0; // 로짓 0 = 0.5
            for (int i = 0; i < 896; i++) if (sc[i] > top) { top = sc[i]; best = i; }
            if (best < 0) return false;
            // 자리표: 16×16 칸에 2개씩, 8×8 칸에 6개씩
            float ax, ay;
            if (best < 512) { int c = best / 2; ax = (c % 16 + .5f) / 16; ay = (c / 16 + .5f) / 16; } else { int c = (best - 512) / 6; ax = (c % 8 + .5f) / 8; ay = (c / 8 + .5f) / 8; }
            int o = best * 16; float sx = w / 2f - side / 2, sy = h / 2f - side / 2;
            cx = (box[o] / 128 + ax) * side + sx; cy = (box[o + 1] / 128 + ay) * side + sy;
            size = Math.Max(box[o + 2], box[o + 3]) / 128 * side * 1.5f;
            rot = (float)Math.Atan2(box[o + 7] - box[o + 5], box[o + 6] - box[o + 4]);
            return have = size > 8;
        }

        bool Mesh(byte[] px, int w, int h, bool up)
        {
            Crop(px, w, h, up, cx, cy, size, rot, mesh.T[mesh.In], 192, 1, 0);
            mesh.Run();
            Score = Sig(mesh.T[mesh.Out[1]][0]);
            if (!(Score >= .5f)) return false;
            var l = mesh.T[mesh.Out[0]]; float c = (float)Math.Cos(rot) * size / 192, s = (float)Math.Sin(rot) * size / 192;
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            for (int i = 0; i < 468; i++)
            {
                float u = l[i * 3] - 96, v = l[i * 3 + 1] - 96, x = cx + u * c - v * s, y = cy + u * s + v * c;
                Points[i * 2] = x; Points[i * 2 + 1] = y;
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
            }
            cx = (x0 + x1) / 2; cy = (y0 + y1) / 2; size = Math.Max(x1 - x0, y1 - y0) * 1.5f;
            rot = (float)Math.Atan2(Points[263 * 2 + 1] - Points[33 * 2 + 1], Points[263 * 2] - Points[33 * 2]);
            return size > 8;
        }

        /// <summary>기울어진 네모를 n×n으로 떠서 신경망에 넣어요 (밖은 검정).</summary>
        static void Crop(byte[] px, int w, int h, bool up, float cx, float cy, float side, float rot, float[] to, int n, float mul, float add)
        {
            float k = side / n, c = (float)Math.Cos(rot) * k, s = (float)Math.Sin(rot) * k; float m = mul / 255f;
            fixed (byte* src = px) fixed (float* dst = to)
            {
                float* q = dst;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++, q += 3)
                    {
                        float u = i + .5f - n / 2f, v = j + .5f - n / 2f, x = cx + u * c - v * s - .5f, y = cy + u * s + v * c - .5f;
                        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); float fx = x - x0, fy = y - y0, r = 0, g = 0, b = 0;
                        for (int t = 0; t < 4; t++)
                        {
                            int X = x0 + (t & 1), Y = y0 + (t >> 1); if (X < 0 || Y < 0 || X >= w || Y >= h) continue;
                            float z = ((t & 1) != 0 ? fx : 1 - fx) * (t > 1 ? fy : 1 - fy); byte* p = src + ((up ? Y : h - 1 - Y) * w + X) * 4;
                            r += p[0] * z; g += p[1] * z; b += p[2] * z;
                        }
                        q[0] = r * m + add; q[1] = g * m + add; q[2] = b * m + add;
                    }
            }
        }

        // ── 얼굴 점 → 표정 숫자 ──
        public struct Face { public float Yaw, Pitch, Roll, Eye, Mouth; }

        float D(int a, int b) { float x = Points[a * 2] - Points[b * 2], y = Points[a * 2 + 1] - Points[b * 2 + 1]; return (float)Math.Sqrt(x * x + y * y); }

        /// <summary>지금 얼굴 점에서 잰 값 (보정 전).</summary>
        public Face Measure()
        {
            var p = Points; float w = Math.Max(1, D(234, 454)), hgt = Math.Max(1, D(10, 152)), mx = (p[234 * 2] + p[454 * 2]) / 2, my = (p[33 * 2 + 1] + p[263 * 2 + 1]) / 2;
            return new Face
            {
                Yaw = (p[2] - mx) / w, Pitch = (p[3] - my) / hgt, Roll = (float)Math.Atan2(p[263 * 2 + 1] - p[33 * 2 + 1], p[263 * 2] - p[33 * 2]),
                Eye = (D(159, 145) / Math.Max(1, D(33, 133)) + D(386, 374) / Math.Max(1, D(263, 362))) / 2, Mouth = D(13, 14) / hgt,
            };
        }

        /// <summary>정면일 때(zero)와 비교해 캐릭터가 쓸 값으로 바꿔요.</summary>
        public static Face Relative(Face r, Face zero)
        {
            return new Face
            {
                Yaw = C(-(r.Yaw - zero.Yaw) * 4.5f, -1, 1), Pitch = C((r.Pitch - zero.Pitch) * 9, -1, 1), Roll = C(-(r.Roll - zero.Roll), -.35f, .35f),
                Eye = C((r.Eye / Math.Max(.02f, zero.Eye) - .5f) / .32f, 0, 1), Mouth = C((r.Mouth - .015f) * 8, 0, 1),
            };
        }
        static float C(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
    }
}
