// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 버츄얼: 웹페이지로 만든 2D 모델(.html)을 브라우저 없이 움직여요.
    /// 페이지 안의 부품 그림(머리·몸·뒷머리·눈동자·턱 가리개)을 꺼내서, 페이지와 같은 식으로 그물을 비틀고 눈·입을 그려요.
    /// 여기서는 움직임 계산과 삼각형까지만 만들고, 화면에 그리는 건 PuppetManager가 해요.
    /// </summary>
    public sealed class Puppet
    {
        public const int Head = 0, Fill = 1, Body = 2, Chin = 3, White = 4, IrisL = 5, IrisR = 6, Textures = 7;

        /// <summary>한 번에 그리는 삼각형 묶음. 좌표는 모델 그림 px (위가 0), uv도 위가 0.</summary>
        public sealed class Mesh
        {
            public int Tex;
            public float[] P = new float[0], Uv = new float[0]; public uint[] C = new uint[0]; public int NV; // C: 0xAABBGGRR
            public int[] T = new int[0]; public int NT;
            public bool Grid; // 칸 수가 안 바뀌는 그물 (꼭짓점 자리만 바뀌어요)

            internal void Clear() { NV = NT = 0; }
            internal int V(float x, float y, uint c, float u = 0, float v = 0)
            {
                if (NV == C.Length) { int n = Math.Max(64, NV * 2); Array.Resize(ref P, n * 2); Array.Resize(ref Uv, n * 2); Array.Resize(ref C, n); }
                P[NV * 2] = x; P[NV * 2 + 1] = y; Uv[NV * 2] = u; Uv[NV * 2 + 1] = v; C[NV] = c;
                return NV++;
            }
            internal void Tri(int a, int b, int c)
            {
                if (NT + 3 > T.Length) Array.Resize(ref T, Math.Max(192, T.Length * 2));
                T[NT++] = a; T[NT++] = b; T[NT++] = c;
            }
            internal void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        }

        /// <summary>화면에 담는 곳: 전신, 상반신, 얼굴.</summary>
        public struct View { public float X0, Y0, X1, Y1; public float W { get { return X1 - X0; } } public float H { get { return Y1 - Y0; } } }
        public static View ViewOf(string name)
        {
            switch (name)
            {
                case "bust": return new View { X0 = 130, X1 = 890, Y0 = 95, Y1 = 900 };
                case "head": return new View { X0 = 145, X1 = 875, Y0 = 100, Y1 = 715 };
                default: return new View { X0 = 130, X1 = 890, Y0 = 95, Y1 = 1470 };
            }
        }

        struct Face { public float Open, Lift, Smile, Cat, Mouth, Blush, Ear, Iris; }
        static Face FaceOf(string n)
        {
            switch (n)
            {
                case "smile": return new Face { Smile = 1, Cat = 1, Blush = .6f, Iris = 1 };
                case "wow": return new Face { Open = 1, Lift = 1, Mouth = .55f, Ear = -.5f, Iris = .82f };
                case "sleepy": return new Face { Open = .45f, Ear = .7f, Iris = 1 };
                case "shy": return new Face { Open = .8f, Cat = 1, Blush = 1, Ear = .9f, Iris = 1 };
                default: return new Face { Open = 1, Iris = 1 };
            }
        }

        /// <summary>밖에서 넣어 주는 것: 표정, 바라볼 곳(마우스), 웹캠 얼굴, 목소리 크기.</summary>
        public struct Input
        {
            public string Face;
            public bool Follow; public float X, Y;                       // 마우스 (-1~1)
            public bool Track; public float Yaw, Pitch, Roll, Eye, Mouth; // 웹캠 얼굴
            public float Voice;                                          // 0~1
        }

        // ── 부품 ──
        public readonly Img[] Tex = new Img[Textures];

        /// <summary>이 파일이 읽을 수 있는 버츄얼인지 (부품 여섯 개가 다 들어 있는 페이지).</summary>
        public static Dictionary<string, byte[]> Parts(string html)
        {
            var r = new Dictionary<string, byte[]>();
            foreach (var n in new[] { "head", "body", "fill", "il", "ir", "mask" })
            {
                int at = 0; string found = null;
                foreach (var key in new[] { "\"" + n + "\": \"data:image/", "\"" + n + "\":\"data:image/" })
                    if ((at = html.IndexOf(key, StringComparison.Ordinal)) >= 0) { found = key; break; }
                if (found == null) return null;
                int s = html.IndexOf("base64,", at, StringComparison.Ordinal), e = s < 0 ? -1 : html.IndexOf('"', s);
                if (e < 0) return null;
                try { r[n] = Convert.FromBase64String(html.Substring(s + 7, e - s - 7)); } catch (FormatException) { return null; }
            }
            return r;
        }

        /// <summary>html → 부품 그림. 모양이 다르면 null.</summary>
        public static Puppet Load(string html, Func<byte[], Img> decode)
        {
            var parts = Parts(html);
            if (parts == null) return null;
            var p = new Puppet(); Img mask = null;
            foreach (var kv in parts)
            {
                var im = decode(kv.Value);
                if (im == null) return null;
                switch (kv.Key) { case "head": p.Tex[Head] = im; break; case "body": p.Tex[Body] = im; break; case "fill": p.Tex[Fill] = im; break; case "il": p.Tex[IrisL] = im; break; case "ir": p.Tex[IrisR] = im; break; default: mask = im; break; }
            }
            var h = p.Tex[Head];
            if (h.W != 1024 || h.H != 704 || mask.W != 1024 || mask.H != 704 || p.Tex[Body].W != 1024 || p.Tex[Body].H != 1536) return null; // 눈·입 자리가 이 크기에 맞춰져 있어요
            // 턱: 머리 그림에서 가리개 안쪽만 (몸 위에 한 번 더 그려요)
            var chin = new Img { W = h.W, H = h.H, Rgba = (byte[])h.Rgba.Clone() };
            for (int i = 3; i < chin.Rgba.Length; i += 4) chin.Rgba[i] = (byte)(chin.Rgba[i] * mask.Rgba[i] / 255);
            p.Tex[Chin] = chin;
            p.Tex[White] = new Img { W = 1, H = 1, Rgba = new byte[] { 255, 255, 255, 255 } };
            p.grids = new[] { p.MakeGrid(Head, 64, 44, 704), p.MakeGrid(Fill, 64, 44, 704), p.MakeGrid(Body, 32, 48, 1536), p.MakeGrid(Chin, 64, 44, 704) };
            p.Draw = new List<Mesh>(p.grids) { p.under, p.irisL, p.irisR, p.over };
            foreach (int t in new[] { Head, Fill, Body, Chin, IrisL, IrisR }) Bleed(p.Tex[t]);
            return p;
        }

        /// <summary>투명한 곳에 옆 색을 번지게 해 둬요 (줄여 그릴 때 가장자리에 엉뚱한 색이 안 섞이게).</summary>
        static void Bleed(Img im)
        {
            int w = im.W, h = im.H; var d = im.Rgba; var q = new int[w * h]; int n = 0; var seen = new bool[w * h];
            for (int i = 0; i < w * h; i++) if (d[i * 4 + 3] > 8) { seen[i] = true; q[n++] = i; }
            for (int k = 0; k < n; k++)
            {
                int i = q[k], x = i % w, y = i / w;
                for (int s = 0; s < 4; s++)
                {
                    int nx = x + (s == 0 ? 1 : s == 1 ? -1 : 0), ny = y + (s == 2 ? 1 : s == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx; if (seen[j]) continue;
                    seen[j] = true; q[n++] = j;
                    d[j * 4] = d[i * 4]; d[j * 4 + 1] = d[i * 4 + 1]; d[j * 4 + 2] = d[i * 4 + 2];
                }
            }
        }

        // ── 움직임 (페이지의 step과 같은 식) ──
        float open = 1, lift, smile, cat, mouth, blush, earP, iris = 1, gx, gy, baseOpen = 1;
        float eyeT = 1, lx, ly, lz, hairX, hairV, hairY, skX, skV, px, ear0, ear1, breath, lean;
        double blinkAt = 2, blinkT = -9; readonly double[] twitch = { 3, 5 }; double clock; bool started;
        readonly Random rnd = new Random();

        static float Ease(float a, float b, float r, float dt) { return a + (b - a) * (1 - (float)Math.Exp(-r * dt)); }
        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }

        /// <summary>dt초만큼 움직여요.</summary>
        public void Step(float dt, Input n)
        {
            dt = Clamp(dt, .001f, .04f); clock += dt; double t = clock; float ft = (float)(t % 100000);
            var f = FaceOf(n.Face); float tx, ty, tz;
            if (n.Track) { tx = n.Yaw; ty = n.Pitch; tz = n.Roll; }
            else if (n.Follow) { tx = Clamp(n.X, -1, 1); ty = Clamp(n.Y, -1, 1); tz = tx * .075f; }
            else { tx = Sin(ft * .5f) * .4f + Sin(ft * .23f + 1) * .25f; ty = Sin(ft * .37f) * .25f; tz = Sin(ft * .42f) * .05f; }
            lx = Ease(lx, tx, 7, dt); ly = Ease(ly, ty, 7, dt); lz = Ease(lz, tz, 7, dt);
            gx = Ease(gx, Clamp(tx * 1.15f, -1, 1), 14, dt); gy = Ease(gy, Clamp(ty * 1.1f, -1, 1), 14, dt);
            // 깜빡임
            if (t > blinkAt) { blinkT = t; blinkAt = t + (rnd.NextDouble() < .18 ? .32 : 2 + rnd.NextDouble() * 3.5); }
            double b = (t - blinkT) / .2; float bl = b < 1 ? (float)Math.Sin(Math.PI * b) : 0;
            lift = Ease(lift, f.Lift, 12, dt); smile = Ease(smile, f.Smile, 12, dt); cat = Ease(cat, f.Cat, 12, dt); blush = Ease(blush, f.Blush, 12, dt); earP = Ease(earP, f.Ear, 12, dt); iris = Ease(iris, f.Iris, 12, dt);
            baseOpen = Ease(baseOpen, f.Open, 16, dt); eyeT = Ease(eyeT, n.Track ? n.Eye : 1, 30, dt); open = baseOpen * (n.Track ? eyeT : 1 - bl);
            mouth = Ease(mouth, Math.Max(f.Mouth, Math.Max(n.Track ? n.Mouth : 0, n.Voice)), 24, dt);
            // 머리카락·치마: 스프링
            float now = lx * 30 + lz * 420; if (!started) { started = true; px = now; }
            float vx = (now - px) / dt; px = now;
            float wind = Sin(ft * 1.3f) * 2.2f + Sin(ft * 2.1f) * 1.1f;
            hairV += (-70 * (hairX - wind) - 7 * hairV - vx * 2.2f) * dt; hairX = Clamp(hairX + hairV * dt, -26, 26); hairY = hairX * .12f;
            skV += (-60 * skX - 6 * skV - vx * .5f) * dt; skX = Clamp(skX + skV * dt, -9, 9);
            for (int i = 0; i < 2; i++)
            {
                if (t > twitch[i] + .45) twitch[i] = t + 2.5 + rnd.NextDouble() * 6;
                float q = (float)(t - twitch[i]), e = earP * .75f + (q > 0 ? Sin(q * 28) * (float)Math.Exp(-q * 7) * .5f : 0);
                if (i == 0) ear0 = e; else ear1 = e;
            }
            breath = .5f + .5f * Sin(ft * 1.9f); lean = lx * 7;
        }

        static float Sin(float v) { return (float)Math.Sin(v); }

        /// <summary>시험용: 자세를 그대로 정해요.</summary>
        public void Pose(float x, float y, float z, float hair, float skirt, float e0, float e1, float br, float op, float li, float sm, float ca, float mo, float bl, float ir, float gX, float gY)
        {
            lx = x; ly = y; lz = z; hairX = hair; hairY = hair * .12f; skX = skirt; ear0 = e0; ear1 = e1; breath = br; lean = x * 7;
            open = op; lift = li; smile = sm; cat = ca; mouth = mo; blush = bl; iris = ir; gx = gX; gy = gY;
        }

        // ── 그물 ──
        Mesh[] grids; readonly Dictionary<Mesh, float[]> rest = new Dictionary<Mesh, float[]>(); // 그물마다 꼭짓점의 원래 자리와 미리 계산한 비율
        readonly Mesh under = new Mesh { Tex = White }, irisL = new Mesh { Tex = IrisL }, irisR = new Mesh { Tex = IrisR }, over = new Mesh { Tex = White };
        /// <summary>그리는 순서대로.</summary>
        public List<Mesh> Draw;

        const int Stride = 9;

        Mesh MakeGrid(int tex, int nx, int ny, float h)
        {
            var m = new Mesh { Tex = tex, Grid = true }; var im = Tex[tex]; var at = new int[(nx + 1) * (ny + 1)];
            for (int i = 0; i < at.Length; i++) at[i] = -1;
            Func<int, int, int> vert = (i, j) => { int k = j * (nx + 1) + i; if (at[k] < 0) at[k] = m.V(0, 0, 0xFFFFFFFF, (float)i / nx, (float)j / ny); return at[k]; };
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    // 다 투명한 칸은 빼요
                    int x0 = Math.Max(0, i * im.W / nx - 2), x1 = Math.Min(im.W, (i + 1) * im.W / nx + 2), y0 = Math.Max(0, j * im.H / ny - 2), y1 = Math.Min(im.H, (j + 1) * im.H / ny + 2);
                    bool any = false;
                    for (int y = y0; y < y1 && !any; y++) for (int x = x0; x < x1; x++) if (im.Rgba[(y * im.W + x) * 4 + 3] != 0) { any = true; break; }
                    if (any) m.Quad(vert(i, j), vert(i + 1, j), vert(i + 1, j + 1), vert(i, j + 1));
                }
            var r = new float[m.NV * Stride];
            for (int k = 0; k < m.NV; k++) { float x = m.Uv[k * 2] * 1024, y = m.Uv[k * 2 + 1] * h; if (tex == Body) BodyWeights(x, y, r, k * Stride); else HeadWeights(x, y, r, k * Stride); }
            rest[m] = r;
            return m;
        }

        static float Step(float a, float b, float v) { float t = Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

        static void HeadWeights(float x, float y, float[] r, int o)
        {
            float u = (x - 500) / 215, v = (y - 490) / 190, d = (float)Math.Exp(-u * u - v * v), back = Step(330, 140, y), c = x - 505;
            r[o] = x; r[o + 1] = y;
            r[o + 2] = 24 * d - 6 - 8 * back;                                  // 고개 좌우
            r[o + 3] = c * c * .00004f * Math.Sign(c);                         // 고개 좌우 (바깥쪽이 눌리게)
            r[o + 4] = 17 * d - 3 + 7 * back;                                  // 고개 위아래
            float side = Step(120, 215, Math.Abs(c)), low = Step(430, 690, y);
            r[o + 5] = side * low * low + .8f * Step(255, 180, x) * Step(330, 480, y) * Step(560, 490, y); // 머리카락 옆으로
            r[o + 6] = side * low * Math.Sign(c);                              // 머리카락 위아래
            r[o + 7] = Clamp((325 - y) / 195, 0, 1) * Step(75, 250, Math.Abs(x - 518)); // 귀
            r[o + 8] = x < 518 ? -1 : 1;
        }

        static void BodyWeights(float x, float y, float[] r, int o)
        {
            r[o] = x; r[o + 1] = y; r[o + 2] = Step(1150, 640, y);
            r[o + 3] = (x - 505) * .018f * Step(1000, 860, y) * Step(620, 760, y);
            r[o + 4] = Step(960, 1065, y) * Step(1110, 1070, y) * Step(60, 170, Math.Abs(x - 505));
        }

        float cs = 1, sn;

        void HeadAt(float[] r, int o, float[] p, int k)
        {
            float x = r[o] + lx * r[o + 2] - lx * Math.Abs(lx) * r[o + 3] + hairX * r[o + 5], y = r[o + 1] + ly * r[o + 4] + hairY * r[o + 6];
            float e = r[o + 7] * (r[o + 8] < 0 ? ear0 : ear1);
            x += e * r[o + 8] * 24; y += e * 26;
            x -= 505; y -= 628;
            p[k] = 505 + cs * x - sn * y + lean; p[k + 1] = 628 + sn * x + cs * y - breath * 5;
        }

        readonly float[] one = new float[Stride];

        /// <summary>눈·입처럼 그때그때 만드는 꼭짓점도 머리와 같이 움직이게.</summary>
        void Bend(Mesh m) { for (int i = 0; i < m.NV; i++) { HeadWeights(m.P[i * 2], m.P[i * 2 + 1], one, 0); HeadAt(one, 0, m.P, i * 2); } }

        /// <summary>지금 자세로 삼각형을 다시 만들어요 (Draw에 결과).</summary>
        public void Build()
        {
            cs = (float)Math.Cos(lz); sn = (float)Math.Sin(lz);
            foreach (var m in grids)
            {
                var r = rest[m];
                if (m.Tex != Body) { for (int i = 0; i < m.NV; i++) HeadAt(r, i * Stride, m.P, i * 2); continue; }
                for (int i = 0, o = 0; i < m.NV; i++, o += Stride) { m.P[i * 2] = r[o] + lean * r[o + 2] + breath * r[o + 3] + skX * r[o + 4]; m.P[i * 2 + 1] = r[o + 1] - breath * 5 * r[o + 2]; }
            }
            under.Clear(); irisL.Clear(); irisR.Clear(); over.Clear();
            if (blush > .02f) { Glow(376, 580, 32); Glow(594, 581, 30); }
            Eye(0, irisL); Eye(1, irisR); Lips();
            Bend(under); Bend(irisL); Bend(irisR); Bend(over);
        }

        static uint Rgb(int r, int g, int b, float a = 1) { return (uint)(Clamp(a, 0, 1) * 255 + .5f) << 24 | (uint)b << 16 | (uint)g << 8 | (uint)r; }

        /// <summary>볼터치: 가운데에서 바깥으로 옅어지는 납작한 원.</summary>
        void Glow(float x, float y, float rx)
        {
            const int N = 28; uint c = Rgb(255, 120, 135, .5f * blush), z = Rgb(255, 120, 135, 0); int m = under.V(x, y, c), a = 0, b = 0;
            for (int i = 0; i <= N; i++)
            {
                double t = i * 2 * Math.PI / N; float co = (float)Math.Cos(t), si = (float)Math.Sin(t) * .6f;
                int p = under.V(x + co * 4, y + si * 4, c), q = under.V(x + co * rx, y + si * rx, z);
                if (i > 0) { under.Tri(m, a, p); under.Quad(a, b, q, p); }
                a = p; b = q;
            }
        }

        // ── 눈 ── 세로로 얇게 나눈 띠마다 보이는 위아래를 계산해서 오려 내요 (속눈썹 아래, 머리카락 선 안쪽만)
        static readonly float[] EyeX = { 404, 591 }, EyeA = { 321, 541 }, EyeB = { 454, 662 };
        static float Lerp(float x, float x0, float y0, float x1, float y1) { return y0 + (x - x0) / (x1 - x0) * (y1 - y0); }

        /// <summary>이 눈이 보일 수 있는 아래 끝 (밖이면 음수).</summary>
        static float EyeBottom(int i, float x)
        {
            if (i == 1) return x < 530 || x > 629 ? -1 : 590;
            if (x < 332 || x > 470) return -1;
            return Math.Min(590, x < 334 ? Lerp(x, 332, 466, 334, 515) : x < 343 ? Lerp(x, 334, 515, 343, 562) : Lerp(x, 343, 562, 470, 600));
        }

        /// <summary>흰자의 위아래. 왼쪽 눈은 얼굴선까지 이어진 조각을 더해요.</summary>
        static bool WhiteSpan(int i, float x, out float a, out float b)
        {
            a = 1e9f; b = -1e9f; float k = (x - EyeX[i]) / 44;
            if (k > -1 && k < 1) { float h = 57 * (float)Math.Sqrt(1 - k * k); a = 518 - h; b = 518 + h; }
            if (i == 0 && x >= 330 && x <= 404)
            {
                float y;
                if (x < 343) y = Lerp(x, 330, 466, 343, 558);
                else
                {
                    // (404,575) → (365,572) → (343,558) 곡선에서 x가 되는 곳
                    double A = 404 - 730 + 343, B = 2 * (365 - 404), C = 404 - x, t = Math.Abs(A) < 1e-6 ? -C / B : (-B - Math.Sqrt(Math.Max(0, B * B - 4 * A * C))) / (2 * A);
                    t = Math.Max(0, Math.Min(1, t)); y = (float)((1 - t) * (1 - t) * 575 + 2 * t * (1 - t) * 572 + t * t * 558);
                }
                a = Math.Min(a, 466); b = Math.Max(b, y);
            }
            return b > a;
        }

        readonly float[] cut = new float[96];

        void Eye(int i, Mesh ball)
        {
            float close = 1 - open, top = 494 - 13 * lift + close * 46, bow = close * 11 - smile * 30;
            float x0 = EyeA[i] + close * 8, x1 = EyeB[i] - close * 8, yy = top + smile * 12;
            if (open > .06f)
            {
                // 띠를 나누는 자리: 고르게 + 모양이 꺾이는 곳
                float ix = EyeX[i] + gx * (i == 0 ? 8 : 6) - (i == 0 ? 0 : 2) * Math.Max(0, gx) - 46 * iris, iw = 92 * iris, iy = 520 + gy * 7 - 58 * iris, ih = 116 * iris;
                int n = 0;
                for (int k = 0; k <= 56; k++) cut[n++] = x0 + (x1 - x0) * k / 56;
                foreach (float q in new[] { i == 0 ? 332f : 530f, i == 0 ? 334f : 629f, 343f, 404f, EyeX[i] - 43.99f, EyeX[i] + 43.99f, EyeX[i] - 42, EyeX[i] + 42, ix, ix + iw }) if (q > x0 && q < x1) cut[n++] = q;
                Array.Sort(cut, 0, n);
                int wa = -1, wb = -1, ia = -1, ib = -1;
                for (int k = 0; k < n; k++)
                {
                    float x = cut[k], u = (x - x0) / (x1 - x0), t = yy + 4 * bow * u * (1 - u), bot = EyeBottom(i, x), a, b;
                    int p = -1, q = -1;
                    if (WhiteSpan(i, x, out a, out b)) { a = Math.Max(Math.Max(a, 466), t); b = Math.Min(b, bot); if (b > a) { p = under.V(x, a, Rgb(255, 253, 255)); q = under.V(x, b, Rgb(255, 253, 255)); } }
                    if (p >= 0 && wa >= 0) under.Quad(wa, p, q, wb);
                    wa = p; wb = q; p = q = -1;
                    if (x >= ix - .001f && x <= ix + iw + .001f)
                    {
                        a = Math.Max(Math.Max(iy, 466), t); b = Math.Min(iy + ih, bot);
                        if (b > a) { float iu = (x - ix) / iw; p = ball.V(x, a, 0xFFFFFFFF, iu, (a - iy) / ih); q = ball.V(x, b, 0xFFFFFFFF, iu, (b - iy) / ih); }
                    }
                    if (p >= 0 && ia >= 0) ball.Quad(ia, p, q, ib);
                    ia = p; ib = q;
                }
            }
            // 속눈썹: 두 곡선 사이를 칠하고 두께만큼 넓혀요
            float w = (9 - close) / 2, th = 5 - close * 1.5f, c1 = bow * 2 - th * 1.6f, c2 = bow * 2 + th * 1.6f; uint ink = Rgb(18, 6, 14); int la = -1, lb = -1;
            for (int k = 0; k <= 32; k++)
            {
                float u = k / 32f, x = x0 + (x1 - x0) * u, s1 = 2 * (1 - 2 * u) * c1 / (x1 - x0), s2 = 2 * (1 - 2 * u) * c2 / (x1 - x0);
                int p = over.V(x, yy + 2 * u * (1 - u) * c1 - w * (float)Math.Sqrt(1 + s1 * s1), ink), q = over.V(x, yy + 2 * u * (1 - u) * c2 + w * (float)Math.Sqrt(1 + s2 * s2), ink);
                if (k > 0) over.Quad(la, p, q, lb);
                la = p; lb = q;
            }
            Dot(over, x0, yy, w, w, ink); Dot(over, x1, yy, w, w, ink);
        }

        static void Dot(Mesh m, float x, float y, float rx, float ry, uint c)
        {
            int n = 20, o = m.V(x, y, c), a = 0;
            for (int i = 0; i <= n; i++) { double t = i * 2 * Math.PI / n; int p = m.V(x + (float)Math.Cos(t) * rx, y + (float)Math.Sin(t) * ry, c); if (i > 0) m.Tri(o, a, p); a = p; }
        }

        // ── 입 ──
        readonly List<float> path = new List<float>();

        void Lips()
        {
            const float mx = 495, my = 576; float m = mouth;
            if (m > .05f)
            {
                float w = 5 + m * 8, h = 2 + m * 17, ty = my + h * .78f, tw = w * .75f, tr = h * .38f; const int N = 24;
                uint red = Rgb(201, 96, 108), pink = Rgb(255, 158, 163); int a = -1, b = -1, ta = -1, tb = -1; path.Clear();
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k <= N; k++)
                    {
                        // 아랫입술 곡선을 따라가며 (왼쪽 → 오른쪽) 위아래를 이어요
                        float t = 1 - (float)k / N, r = 1 - t, x = mx + w * (r * r * r + 3 * r * r * t - 3 * r * t * t - t * t * t), lo = my - 3 + (h + 3) * 3 * t * r, u = (x - mx + w) / (2 * w), hi = my - 3 - 6 * u * (1 - u);
                        if (pass == 0)
                        {
                            int p = over.V(x, hi, red), q = over.V(x, lo, red); if (k > 0) over.Quad(a, p, q, b); a = p; b = q;
                            path.Add(x); path.Add(lo);
                            continue;
                        }
                        float e = (x - mx) / tw; int tp = -1, tq = -1;
                        if (e > -1 && e < 1) { float s = tr * (float)Math.Sqrt(1 - e * e), y0 = Math.Max(ty - s, hi), y1 = Math.Min(ty + s, lo); if (y1 > y0) { tp = over.V(x, y0, pink); tq = over.V(x, y1, pink); } }
                        if (tp >= 0 && ta >= 0) over.Quad(ta, tp, tq, tb); ta = tp; tb = tq;
                    }
                for (int k = 11; k >= 1; k--) { float u = k / 12f; path.Add(mx - w + 2 * w * u); path.Add(my - 3 - 6 * u * (1 - u)); }
                path.Add(path[0]); path.Add(path[1]);
                Line(3, Rgb(74, 31, 44));
            }
            else if (cat > .5f)
            {
                path.Clear();
                for (int k = 0; k <= 10; k++) Curve(mx - 13, my - 3, mx - 7, my + 6, mx, my - 2, k / 10f);
                for (int k = 1; k <= 10; k++) Curve(mx, my - 2, mx + 7, my + 6, mx + 13, my - 3, k / 10f);
                Line(3.2f, Rgb(90, 42, 56));
            }
            else Dot(over, mx, my, 4.6f, 3, Rgb(254, 188, 188));
        }

        void Curve(float ax, float ay, float bx, float by, float cx, float cy, float t) { float r = 1 - t; path.Add(r * r * ax + 2 * r * t * bx + t * t * cx); path.Add(r * r * ay + 2 * r * t * by + t * t * cy); }

        /// <summary>path를 따라가는 둥근 선.</summary>
        void Line(float width, uint c)
        {
            float w = width / 2;
            for (int i = 0; i + 1 < path.Count; i += 2)
            {
                float x = path[i], y = path[i + 1]; Dot(over, x, y, w, w, c);
                if (i + 3 >= path.Count) break;
                float dx = path[i + 2] - x, dy = path[i + 3] - y, l = (float)Math.Sqrt(dx * dx + dy * dy); if (l < 1e-4f) continue;
                float nx = -dy / l * w, ny = dx / l * w;
                over.Quad(over.V(x + nx, y + ny, c), over.V(x + dx + nx, y + dy + ny, c), over.V(x + dx - nx, y + dy - ny, c), over.V(x - nx, y - ny, c));
            }
        }
    }
}
