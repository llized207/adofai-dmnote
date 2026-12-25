// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>글리프 한 개 비트맵 (알파 0~255, 위쪽 줄부터).</summary>
    public sealed class GlyphBitmap
    {
        public int W, H;
        public byte[] A;
        public int Left;   // 펜 위치에서 왼쪽 끝까지 (px)
        public int Top;    // 기준선에서 위쪽 끝까지 (px, 위가 +)
        public float Advance; // px
    }

    /// <summary>윤곽선 → 안티에일리어싱 비트맵 (면적 누적 방식, 0이 아니면 채움).</summary>
    /// <summary>색 글리프 그림 (곧은 RGBA, 0행 = 위).</summary>
    public sealed class ColorBitmap
    {
        public int W, H, Left, Top;
        public byte[] Rgba;
        public float Advance;
    }

    public static class GlyphRaster
    {
        /// <summary>COLR 겹 글리프를 색칠해 겹쳐요 (아래 겹부터).</summary>
        public static ColorBitmap RenderColor(OutlineFont f, int gid, float sizePx, List<int> layers, List<uint> colors)
        {
            var res = new ColorBitmap { Advance = f.Advance(gid) * sizePx / f.UnitsPerEm, Rgba = new byte[0] };
            var bms = new GlyphBitmap[layers.Count];
            int minL = int.MaxValue, maxR = int.MinValue, maxT = int.MinValue, minB = int.MaxValue;
            for (int i = 0; i < layers.Count; i++)
            {
                var bm = Render(f, layers[i], sizePx, false);
                bms[i] = bm;
                if (bm.W <= 0 || bm.H <= 0) continue;
                minL = Math.Min(minL, bm.Left); maxR = Math.Max(maxR, bm.Left + bm.W);
                maxT = Math.Max(maxT, bm.Top); minB = Math.Min(minB, bm.Top - bm.H);
            }
            if (minL == int.MaxValue) return res;
            int W = maxR - minL, H = maxT - minB;
            var acc = new float[W * H * 4]; // 미리 곱한 RGBA
            for (int i = 0; i < layers.Count; i++)
            {
                var bm = bms[i];
                if (bm.W <= 0 || bm.H <= 0) continue;
                uint c = colors[i];
                float cr = (c >> 24) / 255f, cg = ((c >> 16) & 255) / 255f, cb = ((c >> 8) & 255) / 255f, ca = (c & 255) / 255f;
                int ox = bm.Left - minL, oy = maxT - bm.Top;
                for (int y = 0; y < bm.H; y++)
                    for (int x = 0; x < bm.W; x++)
                    {
                        float a = bm.A[y * bm.W + x] / 255f * ca;
                        if (a <= 0) continue;
                        int o = ((oy + y) * W + ox + x) * 4;
                        float inv = 1 - a;
                        acc[o] = cr * a + acc[o] * inv; acc[o + 1] = cg * a + acc[o + 1] * inv;
                        acc[o + 2] = cb * a + acc[o + 2] * inv; acc[o + 3] = a + acc[o + 3] * inv;
                    }
            }
            var px = new byte[W * H * 4];
            for (int i = 0; i < W * H; i++)
            {
                float a = acc[i * 4 + 3];
                if (a <= 0) continue;
                px[i * 4] = (byte)Math.Min(255, (int)(acc[i * 4] / a * 255 + 0.5f));
                px[i * 4 + 1] = (byte)Math.Min(255, (int)(acc[i * 4 + 1] / a * 255 + 0.5f));
                px[i * 4 + 2] = (byte)Math.Min(255, (int)(acc[i * 4 + 2] / a * 255 + 0.5f));
                px[i * 4 + 3] = (byte)Math.Min(255, (int)(a * 255 + 0.5f));
            }
            res.W = W; res.H = H; res.Left = minL; res.Top = maxT; res.Rgba = px;
            return res;
        }

        sealed class Flat : OutlineFont.ISink
        {
            public readonly List<float> Pts = new List<float>(); // x0,y0,x1,y1 선분
            public float Scale, Tol = 0.25f;
            float sx, sy, cx, cy; bool has;
            public void MoveTo(float x, float y) { Close(); sx = cx = x * Scale; sy = cy = -y * Scale; has = true; }
            public void LineTo(float x, float y) { Seg(x * Scale, -y * Scale); }
            void Seg(float x, float y) { if (!has) { sx = cx = x; sy = cy = y; has = true; return; } Pts.Add(cx); Pts.Add(cy); Pts.Add(x); Pts.Add(y); cx = x; cy = y; }
            public void QuadTo(float qx, float qy, float x, float y)
            {
                float x0 = cx, y0 = cy, x1 = qx * Scale, y1 = -qy * Scale, x2 = x * Scale, y2 = -y * Scale;
                float dd = Math.Abs(x0 - 2 * x1 + x2) + Math.Abs(y0 - 2 * y1 + y2);
                int n = Math.Max(1, Math.Min(64, (int)Math.Ceiling(Math.Sqrt(dd / Tol))));
                for (int i = 1; i <= n; i++)
                {
                    float t = (float)i / n, u = 1 - t;
                    Seg(u * u * x0 + 2 * u * t * x1 + t * t * x2, u * u * y0 + 2 * u * t * y1 + t * t * y2);
                }
            }
            public void CubicTo(float ax, float ay, float bx, float by, float x, float y)
            {
                float x0 = cx, y0 = cy, x1 = ax * Scale, y1 = -ay * Scale, x2 = bx * Scale, y2 = -by * Scale, x3 = x * Scale, y3 = -y * Scale;
                float dd = Math.Max(Math.Abs(x0 - 2 * x1 + x2) + Math.Abs(y0 - 2 * y1 + y2), Math.Abs(x1 - 2 * x2 + x3) + Math.Abs(y1 - 2 * y2 + y3));
                int n = Math.Max(1, Math.Min(96, (int)Math.Ceiling(Math.Sqrt(dd * 0.75f / Tol))));
                for (int i = 1; i <= n; i++)
                {
                    float t = (float)i / n, u = 1 - t;
                    Seg(u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3,
                        u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3);
                }
            }
            public void Close() { if (has && (cx != sx || cy != sy)) { Pts.Add(cx); Pts.Add(cy); Pts.Add(sx); Pts.Add(sy); } has = false; }
        }

        /// <summary>sizePx: 글꼴 크기(em) 픽셀. bold: 가짜 굵게 (가로로 몇 px 넓혀요).</summary>
        public static GlyphBitmap Render(OutlineFont f, int gid, float sizePx, bool bold)
        {
            float scale = sizePx / f.UnitsPerEm;
            int emb = bold ? Math.Max(1, (int)Math.Round(sizePx / 20f)) : 0;
            var g = new GlyphBitmap { Advance = f.Advance(gid) * scale + emb };
            var fl = new Flat { Scale = scale };
            f.Outline(gid, fl);
            fl.Close();
            var p = fl.Pts;
            if (p.Count == 0) { g.W = 0; g.H = 0; g.A = new byte[0]; return g; }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < p.Count; i += 2)
            {
                if (p[i] < minX) minX = p[i]; if (p[i] > maxX) maxX = p[i];
                if (p[i + 1] < minY) minY = p[i + 1]; if (p[i + 1] > maxY) maxY = p[i + 1];
            }
            int x0 = (int)Math.Floor(minX), y0 = (int)Math.Floor(minY);
            int w = (int)Math.Ceiling(maxX) - x0 + 2, h = (int)Math.Ceiling(maxY) - y0 + 1;
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) { g.A = new byte[0]; return g; }
            var acc = new float[w * h + 4];
            for (int i = 0; i < p.Count; i += 4)
                Line(acc, w, h, p[i] - x0, p[i + 1] - y0, p[i + 2] - x0, p[i + 3] - y0);
            int ow = w + emb;
            var a = new byte[ow * h];
            for (int y = 0; y < h; y++)
            {
                float s = 0;
                for (int x = 0; x < w; x++)
                {
                    s += acc[y * w + x];
                    float v = Math.Abs(s); if (v > 1) v = 1;
                    a[y * ow + x] = (byte)(v * 255 + 0.5f);
                }
            }
            if (emb > 0)
                for (int y = 0; y < h; y++)
                    for (int x = ow - 1; x >= 0; x--)
                    {
                        byte m = 0;
                        for (int k = 0; k <= emb; k++) { int xx = x - k; if (xx >= 0 && xx < w && a[y * ow + xx] > m) m = a[y * ow + xx]; }
                        a[y * ow + x] = m;
                    }
            g.W = ow; g.H = h; g.A = a; g.Left = x0; g.Top = -y0;
            return g;
        }

        /// <summary>글자 테두리: 모양을 r px 넓혀요. ring: 글자가 있던 곳은 비워요 (반투명한 글자 뒤로 비치지 않게).</summary>
        public static GlyphBitmap Grow(GlyphBitmap g, float r, bool ring)
        {
            if (r <= 0 || g.W == 0 || g.H == 0) return g;
            int pad = (int)Math.Ceiling(r) + 1, w = g.W + pad * 2, h = g.H + pad * 2;
            var a = new float[w * h];
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++) a[(y + pad) * w + x + pad] = g.A[y * g.W + x] / 255f;
            var d = DistanceField.Outside(a, w, h, 1, r + 1);
            var o = new byte[w * h];
            for (int i = 0; i < o.Length; i++)
            {
                float v = Math.Max(a[i], Math.Max(0, Math.Min(1, r + 0.5f - d[i])));
                if (ring) v *= 1 - a[i];
                o[i] = (byte)(v * 255 + 0.5f);
            }
            return new GlyphBitmap { W = w, H = h, A = o, Left = g.Left - pad, Top = g.Top + pad, Advance = g.Advance };
        }

        /// <summary>가우스 흐림 (상자 흐림 3번). 가장자리는 넓혀요. sigma: px.</summary>
        public static GlyphBitmap Blur(GlyphBitmap g, float sigma)
        {
            if (sigma < 0.3f || g.W == 0 || g.H == 0) return g;
            int pad = (int)Math.Ceiling(sigma * 3);
            int w = g.W + pad * 2, h = g.H + pad * 2;
            var a = new float[w * h];
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++) a[(y + pad) * w + x + pad] = g.A[y * g.W + x];
            // 상자 크기: 표준 공식 (3번 반복 → 가우스)
            double wIdeal = Math.Sqrt(12 * sigma * sigma / 3 + 1);
            int wl = (int)Math.Floor(wIdeal); if (wl % 2 == 0) wl--;
            int wu = wl + 2;
            double mIdeal = (12 * sigma * sigma - 3 * wl * wl - 4 * 3 * wl - 3 * 3) / (-4.0 * wl - 4);
            int m = (int)Math.Round(mIdeal);
            var tmp = new float[w * h];
            for (int i = 0; i < 3; i++)
            {
                int r = ((i < m ? wl : wu) - 1) / 2;
                if (r <= 0) continue;
                BoxH(a, tmp, w, h, r); BoxV(tmp, a, w, h, r);
            }
            var o = new byte[w * h];
            for (int i = 0; i < o.Length; i++) { float v = a[i]; o[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v + 0.5f); }
            return new GlyphBitmap { W = w, H = h, A = o, Left = g.Left - pad, Top = g.Top + pad, Advance = g.Advance };
        }

        internal static void BoxH(float[] s, float[] d, int w, int h, int r)
        {
            float inv = 1f / (r + r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float acc = 0;
                for (int x = -r; x <= r; x++) if (x >= 0 && x < w) acc += s[row + x];
                for (int x = 0; x < w; x++)
                {
                    d[row + x] = acc * inv;
                    int xa = x + r + 1, xr = x - r;
                    if (xa < w) acc += s[row + xa];
                    if (xr >= 0) acc -= s[row + xr];
                }
            }
        }

        internal static void BoxV(float[] s, float[] d, int w, int h, int r)
        {
            float inv = 1f / (r + r + 1);
            for (int x = 0; x < w; x++)
            {
                float acc = 0;
                for (int y = -r; y <= r; y++) if (y >= 0 && y < h) acc += s[y * w + x];
                for (int y = 0; y < h; y++)
                {
                    d[y * w + x] = acc * inv;
                    int ya = y + r + 1, yr = y - r;
                    if (ya < h) acc += s[ya * w + x];
                    if (yr >= 0) acc -= s[yr * w + x];
                }
            }
        }

        // font-rs 방식 선분 누적
        static void Line(float[] a, int w, int h, float px0, float py0, float px1, float py1)
        {
            if (py0 == py1) return;
            float dir;
            if (py0 < py1) dir = 1; else { dir = -1; float t = px0; px0 = px1; px1 = t; t = py0; py0 = py1; py1 = t; }
            float dxdy = (px1 - px0) / (py1 - py0);
            float x = px0;
            int ys = (int)Math.Max(0, Math.Floor(py0));
            if (py0 < 0) x -= py0 * dxdy;
            int ye = Math.Min(h, (int)Math.Ceiling(py1));
            for (int y = ys; y < ye; y++)
            {
                int ls = y * w;
                float dy = Math.Min(y + 1, py1) - Math.Max(y, py0);
                float xn = x + dxdy * dy;
                float d = dy * dir;
                float xa = x < xn ? x : xn, xb = x < xn ? xn : x;
                float xaf = (float)Math.Floor(xa); int xai = (int)xaf;
                float xbc = (float)Math.Ceiling(xb); int xbi = (int)xbc;
                if (xai < 0) xai = 0;
                if (xbi <= xai + 1)
                {
                    float xmf = 0.5f * (x + xn) - xaf;
                    int i = ls + xai;
                    if (i >= 0 && i + 1 < a.Length) { a[i] += d - d * xmf; a[i + 1] += d * xmf; }
                }
                else
                {
                    float s = 1f / (xb - xa);
                    float x0f = xa - xaf;
                    float a0 = 0.5f * s * (1 - x0f) * (1 - x0f);
                    float x1f = xb - xbc + 1;
                    float am = 0.5f * s * x1f * x1f;
                    int i0 = ls + xai;
                    if (i0 < 0 || ls + xbi >= a.Length) { x = xn; continue; }
                    a[i0] += d * a0;
                    if (xbi == xai + 2) a[i0 + 1] += d * (1 - a0 - am);
                    else
                    {
                        float a1 = s * (1.5f - x0f);
                        a[i0 + 1] += d * (a1 - a0);
                        for (int xi = xai + 2; xi < xbi - 1; xi++) a[ls + xi] += d * s;
                        float a2 = a1 + (xbi - xai - 3) * s;
                        a[ls + xbi - 1] += d * (1 - a2 - am);
                    }
                    a[ls + xbi] += d * am;
                }
                x = xn;
            }
        }
    }
}
