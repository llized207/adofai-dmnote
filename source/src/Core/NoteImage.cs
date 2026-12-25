// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 노트에 넣은 이미지 (이 모드 전용). 키 하나에: noteImage (이미지), noteImageMode (one / repeat / stretch),
    /// noteImageSize (노트 너비의 %), noteImageOpacity (%), noteImageBar (노트 색도 같이).
    /// </summary>
    public sealed class NoteImage
    {
        /// <summary>One: 노트마다 한 장이 통째로. Repeat: 노트 길이만큼 이어 붙이기. Stretch: 노트 길이에 맞춰 늘리기.</summary>
        public enum How { One, Repeat, Stretch }

        public EmbeddedResource Res;
        public How Mode;
        public float Size = 1, Alpha = 1;
        /// <summary>노트 색도 같이. 한 장이면 그림 뒤로 따라오는 막대, 나머지는 그림 밑에 까는 색.</summary>
        public bool Bar = true;
        /// <summary>높이 / 너비 (이미지를 푼 뒤에 채워요).</summary>
        public float Aspect = 1;

        /// <summary>이미지가 없거나 못 찾으면 null.</summary>
        public static NoteImage Parse(Dictionary<string, object> r, Preset p)
        {
            var res = p.ResolveImage(J.Str(r, "noteImage"));
            if (res == null) return null;
            string m = J.Str(r, "noteImageMode", "one");
            return new NoteImage
            {
                Res = res,
                Mode = m == "repeat" ? How.Repeat : m == "stretch" ? How.Stretch : How.One,
                Size = Math.Max(10, Math.Min(1000, J.Num(r, "noteImageSize", 100))) / 100f,
                Alpha = Css.Clamp01(J.Num(r, "noteImageOpacity", 100) / 100f),
                Bar = J.Bool(r, "noteImageBar", true),
            };
        }

        public float PicW(float noteW) { return noteW * Size; }
        public float PicH(float noteW) { return noteW * Size * Aspect; }
        /// <summary>노트가 다 지나간 뒤에도 그림이 남아 있는 길이.</summary>
        public float Tail(float noteW) { return Mode == How.One ? PicH(noteW) : 0; }
    }

    /// <summary>텍스처를 입힌 사각형들 (꼭짓점 4개씩: 왼위·오위·오아래·왼아래). 좌표는 그림 상자 안 원래 px, V는 아래가 0.</summary>
    public sealed class QuadMesh
    {
        public float[] X = new float[32], Y = new float[32], U = new float[32], V = new float[32], A = new float[32];
        public int Count;
        /// <summary>돌리지 않았을 때 화면 픽셀에 딱 맞출 왼쪽·오른쪽 끝. Cover면 바깥 픽셀까지 넓혀요 (노트 막대와 같은 규칙).</summary>
        public float Left, Right; public bool Cover;

        public void Clear() { Count = 0; }

        public void Add(float x, float y, float u, float v, float a)
        {
            if (Count >= X.Length)
            {
                int n = X.Length * 2;
                Array.Resize(ref X, n); Array.Resize(ref Y, n); Array.Resize(ref U, n); Array.Resize(ref V, n); Array.Resize(ref A, n);
            }
            X[Count] = x; Y[Count] = y; U[Count] = u; V[Count] = v; A[Count] = a; Count++;
        }
    }

    /// <summary>
    /// 노트 이미지의 사각형 만들기. s = 트랙 시작선에서 잰 거리 (위로 갈수록 커요), 화면 y = H - s.
    /// 페이드는 꼭짓점 투명도로 해서, 페이드가 꺾이는 곳마다 잘라요.
    /// </summary>
    public static class NoteImageMesh
    {
        const int Max = 64;
        [ThreadStatic] static float[] cut;

        /// <summary>그림 한 장: 아래 끝이 bottom, 크기 w × h, 가로 가운데가 노트 가운데. 트랙(0~H) 밖은 잘라요.</summary>
        public static void One(QuadMesh m, float noteW, float H, float bottom, float w, float h, float alpha, float fade)
        {
            float hi = Math.Min(H, bottom + h), lo = Math.Max(0, bottom);
            if (hi - lo <= 0.01f || h <= 0) return;
            float x0 = (noteW - w) / 2, x1 = x0 + w;
            int n = FadeCuts(lo, hi, H, fade, 0);
            n = Finish(n, lo, hi);
            for (int i = 0; i + 1 < n; i++)
            {
                float a = cut[i], b = cut[i + 1];
                Quad(m, x0, x1, H - a, x0, x1, H - b, 0, 1, (a - bottom) / h, 0, 1, (b - bottom) / h, alpha * NoteBaker.Fade(a, H, fade), alpha * NoteBaker.Fade(b, H, fade));
            }
        }

        /// <summary>노트 모양(둥근 모서리)대로 채우기의 값들.</summary>
        public struct Shape
        {
            public float W, H, Lo, Hi;      // 노트 너비, 트랙 길이, 보이는 구간 (s)
            public float Rx, Ry;            // 모서리 반지름 (짧은 노트는 세로만 눌려요)
            public float Ix, Iy;            // 테두리만큼 안쪽으로
            public float U0, Du, V0, Dv;    // u = U0 + x·Du, v = V0 + s·Dv
            public float Alpha, Fade, Px;   // Px: 화면 픽셀 하나의 크기 (모서리를 매끈하게)
        }

        public static void Fill(QuadMesh m, ref Shape p)
        {
            float top = p.Hi - p.Iy, bot = p.Lo + p.Iy, xl = p.Ix, xr = p.W - p.Ix;
            if (top - bot <= 0.01f || xr - xl <= 0.01f) return;
            float rx = Math.Min(p.Rx, (xr - xl) / 2), ry = Math.Min(p.Ry, (top - bot) / 2);
            bool round = rx > p.Px * 0.5f && ry > p.Px * 0.5f;
            int n = 0, seg = 0;
            if (cut == null) cut = new float[Max];
            if (round)
            {
                seg = Math.Max(2, Math.Min(10, (int)Math.Ceiling(1.11 * Math.Sqrt(Math.Max(rx, ry) / p.Px)))); // 원에서 0.25px 안쪽으로만 벗어나게
                for (int i = 1; i <= seg; i++)
                {
                    float d = ry * (1 - (float)Math.Cos(Math.PI / 2 * i / seg)); // 끝에서 잰 깊이
                    cut[n++] = top - d; cut[n++] = bot + d;
                }
            }
            n = FadeCuts(bot, top, p.H, p.Fade, n);
            n = Finish(n, bot, top);
            for (int i = 0; i + 1 < n; i++)
            {
                float a = cut[i], b = cut[i + 1]; // a가 위
                float ea = round ? Inset(a, top, bot, rx, ry) : 0, eb = round ? Inset(b, top, bot, rx, ry) : 0;
                float va = p.V0 + a * p.Dv, vb = p.V0 + b * p.Dv, fa = p.Alpha * NoteBaker.Fade(a, p.H, p.Fade), fb = p.Alpha * NoteBaker.Fade(b, p.H, p.Fade);
                float l0 = xl + ea, r0 = xr - ea, l1 = xl + eb, r1 = xr - eb;
                Quad(m, l0, r0, p.H - a, l1, r1, p.H - b, p.U0 + l0 * p.Du, p.U0 + r0 * p.Du, va, p.U0 + l1 * p.Du, p.U0 + r1 * p.Du, vb, fa, fb);
                if (!round) continue;
                float mid = (a + b) / 2;
                bool up = mid > top - ry, down = mid < bot + ry;
                if (!up && !down) continue;
                // 둥근 모서리 바깥으로 1px쯤 옅어지는 띠 (계단 현상 줄이기)
                float f = p.Px * 0.75f, nax, nay, nbx, nby;
                Normal(ea, a, up ? top : bot, rx, ry, out nax, out nay); Normal(eb, b, up ? top : bot, rx, ry, out nbx, out nby);
                // 곧은 변과 만나는 곳에서는 띠가 없어지게 (변 밖으로 삐져나오지 않게)
                float sy = up ? 1 : -1, ga = f * Math.Min(1, 3 * nax * nay), gb = f * Math.Min(1, 3 * nbx * nby), oa = a + nay * ga * sy, ob = b + nby * gb * sy;
                Side(m, ref p, l0, a, l1, b, l0 - nax * ga, oa, l1 - nbx * gb, ob, fa, fb);
                Side(m, ref p, r0, a, r1, b, r0 + nax * ga, oa, r1 + nbx * gb, ob, fa, fb);
            }
        }

        /// <summary>모서리 띠 한 조각: 안쪽 (x0,s0)-(x1,s1)은 진하게, 바깥 (ox0,os0)-(ox1,os1)은 투명.</summary>
        static void Side(QuadMesh m, ref Shape p, float x0, float s0, float x1, float s1, float ox0, float os0, float ox1, float os1, float a0, float a1)
        {
            m.Add(x0, p.H - s0, p.U0 + x0 * p.Du, p.V0 + s0 * p.Dv, a0);
            m.Add(ox0, p.H - os0, p.U0 + ox0 * p.Du, p.V0 + os0 * p.Dv, 0);
            m.Add(ox1, p.H - os1, p.U0 + ox1 * p.Du, p.V0 + os1 * p.Dv, 0);
            m.Add(x1, p.H - s1, p.U0 + x1 * p.Du, p.V0 + s1 * p.Dv, a1);
        }

        /// <summary>위쪽 줄 (l0~r0, y0)과 아래쪽 줄 (l1~r1, y1) 사이.</summary>
        static void Quad(QuadMesh m, float l0, float r0, float y0, float l1, float r1, float y1, float ul0, float ur0, float v0, float ul1, float ur1, float v1, float a0, float a1)
        {
            m.Add(l0, y0, ul0, v0, a0); m.Add(r0, y0, ur0, v0, a0); m.Add(r1, y1, ur1, v1, a1); m.Add(l1, y1, ul1, v1, a1);
        }

        /// <summary>그 높이에서 옆이 들어간 정도 (타원 모서리).</summary>
        static float Inset(float s, float top, float bot, float rx, float ry)
        {
            float d = Math.Min(top - s, s - bot);
            if (d >= ry) return 0;
            float q = 1 - Math.Max(0, d) / ry;
            return rx * (1 - (float)Math.Sqrt(Math.Max(0, 1 - q * q)));
        }

        /// <summary>타원 모서리의 바깥 방향 (nx: 옆으로, ny: 끝 쪽으로).</summary>
        static void Normal(float inset, float s, float end, float rx, float ry, out float nx, out float ny)
        {
            float sx = (1 - inset / rx) / rx, sy = Math.Max(0, 1 - Math.Abs(end - s) / ry) / ry;
            float k = (float)Math.Sqrt(sx * sx + sy * sy);
            if (k <= 1e-6f) { nx = 1; ny = 0; return; }
            nx = sx / k; ny = sy / k;
        }

        /// <summary>페이드가 꺾이는 곳 (lo~hi 안쪽만).</summary>
        static int FadeCuts(float lo, float hi, float H, float fade, int n)
        {
            if (cut == null) cut = new float[Max];
            if (fade <= 0) return n;
            float bottom = (float)Math.Floor(fade / 1024f), top = fade - bottom * 1024f;
            if (top > 0) n = Put(H - top, lo, hi, n);
            if (bottom > 0) n = Put(bottom, lo, hi, n);
            if (top > 0 && bottom > 0 && H - top < bottom) n = Put(H * bottom / (top + bottom), lo, hi, n); // 두 페이드가 만나는 곳
            return n;
        }

        static int Put(float s, float lo, float hi, int n) { if (s > lo && s < hi && n < Max) cut[n++] = s; return n; }

        /// <summary>양 끝을 더하고 큰 것부터 줄 세워요 (겹치는 것은 빼고).</summary>
        static int Finish(int n, float lo, float hi)
        {
            if (n > Max - 2) n = Max - 2;
            cut[n++] = hi; cut[n++] = lo;
            for (int i = 1; i < n; i++)
            {
                float v = cut[i]; int j = i - 1;
                while (j >= 0 && cut[j] < v) { cut[j + 1] = cut[j]; j--; }
                cut[j + 1] = v;
            }
            int k = 1;
            for (int i = 1; i < n; i++) if (cut[k - 1] - cut[i] > 1e-3f) cut[k++] = cut[i];
            return k;
        }
    }
}
