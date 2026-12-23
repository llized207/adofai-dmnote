// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>텍스트에 쓸 글꼴. Weight는 그 파일의 실제 굵기. Pending이면 아직 받는 중 (임시 글꼴).</summary>
    public sealed class TextFace { public OutlineFont Font; public int Weight = 400; public bool Pending; }

    /// <summary>글자 배치 (찌그러뜨리기 전). 왼쪽 위가 0,0.</summary>
    public sealed class TextLayout
    {
        /// <summary>글꼴 찾기 (모드 쪽에서 넣어요): 이름, 굵기 → 글꼴. 글꼴에 없는 글자는 Fallback에서.</summary>
        public static Func<string, int, TextFace> Faces;
        public static Func<int, OutlineFont> Fallback;
        /// <summary>글꼴을 새로 받으면 올라가요 (받는 중이던 글자를 다시 배치).</summary>
        public static Func<int> FontVersion;

        public struct Ch { public int At, Len, Line; public float X0, X1; } // At: 문자열 안 자리
        public readonly List<Ch> Chars = new List<Ch>();
        public readonly List<float> Segs = new List<float>(); // x0,y0,x1,y1 선분
        public float W, H, LineH;
        public float L, T, R, B; // 글자가 실제로 차지하는 네모 (위아래 빈 줄 높이 빼고). 모서리 손잡이가 여기에 붙어요
        public float Embolden;   // 글꼴에 없는 굵기를 채우려고 사방으로 넓힐 px (음수면 얇게)
        public bool Pending; public int Version;

        sealed class Flat : OutlineFont.ISink
        {
            public List<float> Pts; public float S, Ox, Oy;
            const float Tol = 0.08f;
            float sx, sy, cx, cy; bool has;
            float X(float x) { return x * S + Ox; }
            float Y(float y) { return Oy - y * S; }
            public void MoveTo(float x, float y) { Close(); sx = cx = X(x); sy = cy = Y(y); has = true; }
            public void LineTo(float x, float y) { Seg(X(x), Y(y)); }
            void Seg(float x, float y)
            {
                if (!has) { sx = cx = x; sy = cy = y; has = true; return; }
                Pts.Add(cx); Pts.Add(cy); Pts.Add(x); Pts.Add(y); cx = x; cy = y;
            }
            public void QuadTo(float qx, float qy, float x, float y)
            {
                float x0 = cx, y0 = cy, x1 = X(qx), y1 = Y(qy), x2 = X(x), y2 = Y(y);
                float dd = Math.Abs(x0 - 2 * x1 + x2) + Math.Abs(y0 - 2 * y1 + y2);
                int n = Math.Max(1, Math.Min(48, (int)Math.Ceiling(Math.Sqrt(dd / (4 * Tol)))));
                for (int i = 1; i <= n; i++) { float t = (float)i / n, u = 1 - t; Seg(u * u * x0 + 2 * u * t * x1 + t * t * x2, u * u * y0 + 2 * u * t * y1 + t * t * y2); }
            }
            public void CubicTo(float ax, float ay, float bx, float by, float x, float y)
            {
                float x0 = cx, y0 = cy, x1 = X(ax), y1 = Y(ay), x2 = X(bx), y2 = Y(by), x3 = X(x), y3 = Y(y);
                float dd = Math.Max(Math.Abs(x0 - 2 * x1 + x2) + Math.Abs(y0 - 2 * y1 + y2), Math.Abs(x1 - 2 * x2 + x3) + Math.Abs(y1 - 2 * y2 + y3));
                int n = Math.Max(1, Math.Min(64, (int)Math.Ceiling(Math.Sqrt(dd * 0.75f / Tol))));
                for (int i = 1; i <= n; i++)
                {
                    float t = (float)i / n, u = 1 - t;
                    Seg(u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3, u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3);
                }
            }
            public void Close() { if (has && (cx != sx || cy != sy)) { Pts.Add(cx); Pts.Add(cy); Pts.Add(sx); Pts.Add(sy); } has = false; }
        }

        /// <summary>spacing: 글자 사이에 더할 간격 (글자 크기의 %).</summary>
        public static TextLayout Build(string text, string font, int weight, float size, float spacing)
        {
            var l = new TextLayout();
            var face = Faces != null ? Faces(font, weight) : null;
            l.Version = FontVersion != null ? FontVersion() : 0;
            l.Pending = face == null || face.Pending;
            var f = face != null ? face.Font : null;
            if (f == null && Fallback != null) f = Fallback('A');
            // 굵기 100 차이 ≈ 획 한쪽으로 글자 크기의 1% (Pretendard 기준)
            l.Embolden = face != null && face.Font != null ? (weight - face.Weight) / 100f * 0.01f * size : 0;
            float asc = f != null ? f.Ascender / (float)f.UnitsPerEm : 0.8f, desc = f != null ? -f.Descender / (float)f.UnitsPerEm : 0.2f;
            l.LineH = (asc + desc) * size;
            float gap = spacing / 100f * size, pen = 0;
            int line = 0; bool first = true;
            var sink = new Flat { Pts = l.Segs };
            for (int i = 0; i < text.Length;)
            {
                int at = i, cp = text[i++];
                if (char.IsHighSurrogate((char)cp) && i < text.Length && char.IsLowSurrogate(text[i])) cp = char.ConvertToUtf32((char)cp, text[i++]);
                if (cp == '\r') continue;
                if (cp == '\n') { line++; pen = 0; first = true; continue; }
                if (cp == 0xFE0F || cp == 0xFE0E || cp == 0x200D || cp == 0x200B) continue;
                if (cp == '\t') cp = ' ';
                var g = f; int gid = f != null ? f.GlyphIndex(cp) : 0;
                if (gid == 0 && Fallback != null) { var fb = Fallback(cp); if (fb != null) { g = fb; gid = fb.GlyphIndex(cp); } }
                if (!first) pen += gap;
                first = false;
                float adv = size * 0.5f;
                if (g != null)
                {
                    sink.S = size / g.UnitsPerEm; sink.Ox = pen + Math.Max(0, l.Embolden); sink.Oy = line * l.LineH + asc * size;
                    adv = g.Advance(gid) * sink.S + 2 * Math.Max(0, l.Embolden);
                    g.Outline(gid, sink);
                    sink.Close();
                }
                l.Chars.Add(new Ch { At = at, Len = i - at, Line = line, X0 = pen, X1 = pen + adv });
                pen += adv;
                l.W = Math.Max(l.W, pen);
            }
            l.W = Math.Max(1, l.W); l.H = Math.Max(1, (line + 1) * l.LineH);
            l.L = l.T = float.MaxValue; l.R = l.B = float.MinValue;
            for (int i = 0; i < l.Segs.Count; i += 2)
            {
                float x = l.Segs[i], y = l.Segs[i + 1];
                if (x < l.L) l.L = x; if (x > l.R) l.R = x; if (y < l.T) l.T = y; if (y > l.B) l.B = y;
            }
            if (l.Segs.Count == 0) { l.L = l.T = 0; l.R = l.W; l.B = l.H; }
            float em = Math.Max(0, l.Embolden);
            l.L -= em; l.T -= em; l.R = Math.Max(l.L + 1, l.R + em); l.B = Math.Max(l.T + 1, l.B + em);
            return l;
        }
    }

    /// <summary>
    /// 네모 (l,t)-(r,b)를 네 점(왼위, 오위, 오아래, 왼아래)으로 보내요. 마주 보는 변 사이를 고르게 나누는 방식 (bilinear)이라
    /// 한 모서리를 끌면 그쪽만 따라 움직이고 반대쪽 변은 제자리예요.
    /// </summary>
    public struct Warp
    {
        readonly float l, t, w, h; readonly float[] q;

        public Warp(float l, float t, float r, float b, float[] q) { this.l = l; this.t = t; w = r - l; h = b - t; this.q = q; }

        public void Map(float x, float y, out float ox, out float oy)
        {
            float u = (x - l) / w, v = (y - t) / h, a = (1 - u) * (1 - v), b = u * (1 - v), c = u * v, d = (1 - u) * v;
            ox = a * q[0] + b * q[2] + c * q[4] + d * q[6]; oy = a * q[1] + b * q[3] + c * q[5] + d * q[7];
        }

        /// <summary>찌그러뜨려도 되는 네 점인지 (볼록하고 너무 납작하지 않게).</summary>
        public static bool Ok(float[] q)
        {
            int sign = 0;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, k = (i + 2) % 4;
                float ax = q[j * 2] - q[i * 2], ay = q[j * 2 + 1] - q[i * 2 + 1], bx = q[k * 2] - q[j * 2], by = q[k * 2 + 1] - q[j * 2 + 1];
                float cr = ax * by - ay * bx;
                if (Math.Abs(cr) < 0.02f * (float)Math.Sqrt((ax * ax + ay * ay) * (bx * bx + by * by)) + 1e-3f) return false;
                if (sign == 0) sign = Math.Sign(cr); else if (Math.Sign(cr) != sign) return false;
            }
            return true;
        }
    }

    // 텍스트 도형: 글자를 딱 감싸는 상자의 네 모서리를 끌어 모양을 바꿔요
    public sealed partial class PaintShape
    {
        public string Text { get; private set; }          // null이면 텍스트가 아님
        public string Font { get; private set; }
        public int Weight { get; private set; }
        public float Size { get; private set; }
        public float Spacing { get; private set; }
        float[] u;                                        // 모서리 자리 (상자 크기를 1로 본 비율, 왼위·오위·오아래·왼아래). null이면 반듯한 상자
        TextLayout lay;
        float[] ink;                                      // 글자가 실제로 닿는 네모 (l,t,r,b)

        public bool IsText { get { return Text != null; } }
        public bool Warped { get { return u != null; } }

        public static PaintShape NewText(string text, string font, int weight, float size, float spacing, float x, float y, PaintFill fill)
        {
            var s = new PaintShape("rect", x, y, 1, 1, null, fill.R, fill.G, fill.B) { Kind = "text", Fill = fill, Line = new PaintFill(0, 0, 0), Round = new float[0], N = 0 };
            return s.Typed(text, font, weight, size, spacing);
        }

        public PaintShape Typed(string text, string font, int weight, float size, float spacing)
        {
            if (parts != null) return TypedParts(text ?? "", font, weight, size, spacing);
            var s = Copy();
            s.Text = text ?? ""; s.Font = font; s.Weight = Math.Max(100, Math.Min(900, weight)); s.Size = Math.Max(4, Math.Min(1000, size)); s.Spacing = Math.Max(-90, Math.Min(500, spacing));
            s.lay = null;
            s.Ensure();
            return s;
        }

        /// <summary>글자 배치가 없거나, 받는 중이던 글꼴이 왔으면 다시 배치.</summary>
        public bool Ensure()
        {
            if (fix != null) return false;
            if (parts != null) return EnsureParts();
            if (Text == null || lay != null && !(lay.Pending && TextLayout.FontVersion != null && lay.Version != TextLayout.FontVersion())) return false;
            lay = TextLayout.Build(Text, Font, Weight, Size, Spacing);
            W = lay.W; H = lay.H; ink = null;
            return true;
        }

        /// <summary>글자를 딱 감싸는 네모 (X, Y 기준, 찌그러뜨리기 전).</summary>
        float[] Tight { get { Ensure(); return parts != null ? box : new[] { lay.L, lay.T, lay.R, lay.B }; } }

        /// <summary>네 모서리의 자리 (px).</summary>
        public float[] Quad()
        {
            Ensure();
            var k = Tight; float l = X + k[0], t = Y + k[1], w = k[2] - k[0], h = k[3] - k[1];
            if (u == null) return new[] { l, t, l + w, t, l + w, t + h, l, t + h };
            var q = new float[8];
            for (int i = 0; i < 4; i++) { q[i * 2] = l + u[i * 2] * w; q[i * 2 + 1] = t + u[i * 2 + 1] * h; }
            return q;
        }

        public PaintShape Bend(float[] q)
        {
            var s = Copy(); s.ink = null;
            if (q == null) { s.u = null; return s; }
            s.Ensure();
            s.u = new float[8];
            var k = s.Tight; float l = s.X + k[0], t = s.Y + k[1], w = k[2] - k[0], h = k[3] - k[1];
            for (int i = 0; i < 4; i++) { s.u[i * 2] = (q[i * 2] - l) / w; s.u[i * 2 + 1] = (q[i * 2 + 1] - t) / h; }
            return s;
        }
        public float[] BendRatio { get { return u; } }
        public PaintShape BendBy(float[] ratio) { var s = Copy(); s.ink = null; s.u = ratio != null && ratio.Length == 8 ? (float[])ratio.Clone() : null; return s; }

        /// <summary>찌그러뜨린 만큼의 평균 배율 (획 두께에 곱해요).</summary>
        float Scale()
        {
            if (u == null) return 1;
            float a = 0;
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; a += u[i * 2] * u[j * 2 + 1] - u[j * 2] * u[i * 2 + 1]; }
            return (float)Math.Sqrt(Math.Abs(a) / 2);
        }
        public float EmboldenPx { get { if (fix != null) return fixEmb; Ensure(); return lay == null || parts != null ? 0 : lay.Embolden * Scale(); } }

        /// <summary>화면에 놓인 글자 윤곽선 (선분).</summary>
        public List<float> Segments()
        {
            if (fix != null) return fix;
            Ensure();
            if (parts == null) return Out(lay.Segs);
            var all = new List<float>();
            foreach (var p in Placed()) all.AddRange(p.fix);
            return all;
        }

        /// <summary>이 텍스트 안 좌표의 선분 → 놓인 자리로.</summary>
        List<float> Out(List<float> segs)
        {
            var o = new List<float>(segs.Count);
            if (u == null) { for (int i = 0; i < segs.Count; i += 2) { o.Add(segs[i] + X); o.Add(segs[i + 1] + Y); } return o; }
            // 비스듬한 직선은 휘어질 수 있어서 잘게 나눠 보내요
            var w = Bender();
            float step = Math.Max(1, Size / 16);
            for (int i = 0; i < segs.Count; i += 4)
            {
                float ax = segs[i], ay = segs[i + 1], bx = segs[i + 2], by = segs[i + 3], px, py;
                int n = Math.Max(1, Math.Min(200, (int)Math.Ceiling(Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) / step)));
                w.Map(ax, ay, out px, out py);
                for (int k = 1; k <= n; k++)
                {
                    float x, y, f = (float)k / n;
                    if (k == n) w.Map(bx, by, out x, out y); else w.Map(ax + (bx - ax) * f, ay + (by - ay) * f, out x, out y);
                    o.Add(px); o.Add(py); o.Add(x); o.Add(y);
                    px = x; py = y;
                }
            }
            return o;
        }

        Warp Bender() { var k = Tight; return new Warp(k[0], k[1], k[2], k[3], Quad()); }

        float[] Ink()
        {
            if (ink != null && ink[4] == X && ink[5] == Y) return ink;
            float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
            var s = Segments();
            for (int i = 0; i < s.Count; i += 2) { l = Math.Min(l, s[i]); r = Math.Max(r, s[i]); t = Math.Min(t, s[i + 1]); b = Math.Max(b, s[i + 1]); }
            if (s.Count == 0) { l = X; r = X + 1; t = Y; b = Y + 1; }
            float e = EmboldenPx;
            return ink = new[] { l - e, t - e, r + e, b + e, X, Y };
        }

        /// <summary>그리는 곳 전체 (그림자 빼고).</summary>
        public void Extent(out float l, out float t, out float r, out float b)
        {
            if (Text == null) { l = X; t = Y; r = X + W; b = Y + H; return; }
            Ensure();
            if (parts != null)
            {
                l = t = float.MaxValue; r = b = float.MinValue;
                foreach (var c in Placed()) { float cl, ct, cr, cb; c.Extent(out cl, out ct, out cr, out cb); l = Math.Min(l, cl); t = Math.Min(t, ct); r = Math.Max(r, cr); b = Math.Max(b, cb); }
                return;
            }
            var k = Ink(); float p = LineW + 1;
            l = k[0] - p; t = k[1] - p; r = k[2] + p; b = k[3] + p;
        }

        /// <summary>그라데이션이 펼쳐지는 네모.</summary>
        public void GradBox(out float x, out float y, out float w, out float h)
        {
            if (Text == null) { x = X; y = Y; w = W; h = H; return; }
            Ensure();
            var k = Ink();
            x = k[0]; y = k[1]; w = Math.Max(1, k[2] - k[0]); h = Math.Max(1, k[3] - k[1]);
        }

        float MaxSize() { float m = Size; if (parts != null) foreach (var p in parts) m = Math.Max(m, p.MaxSize()); return m; }

        /// <summary>크기를 k배로 (외각선·그림자까지).</summary>
        public PaintShape Scaled(float k)
        {
            if (parts != null) { var g = Each(p => p.Scaled(k)); g.X = X * k; g.Y = Y * k; g.ink = null; g.placed = null; return g; }
            var s = Typed(Text, Font, Weight, Size * k, Spacing);
            s.X = X * k; s.Y = Y * k; s.ink = null;
            s.LineW = LineW * k; s.ShadowBlur = Math.Min(200, ShadowBlur * k);
            s.ShadowX = (int)Math.Round(ShadowX * k); s.ShadowY = (int)Math.Round(ShadowY * k);
            return s;
        }
        public bool FontPending { get { Ensure(); if (parts != null) { foreach (var p in parts) if (p.FontPending) return true; return false; } return lay != null && lay.Pending; } }

        /// <summary>
        /// 텍스트만 딱 맞는 크기로 그린 그림. k: 1px을 몇 픽셀로 그릴지 (너무 크면 줄여요).
        /// l, t: 그림의 왼쪽 위가 텍스트 자리(0,0)에서 떨어진 만큼 (그림 픽셀). 보이는 게 없으면 null.
        /// </summary>
        public PaintDoc Bake(ref float k, out int l, out int t)
        {
            l = t = 0;
            for (int pass = 0; ; pass++)
            {
                k = Math.Min(k, 1000 / MaxSize());
                var s = Box(0, 0, 0, 0).Scaled(k);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var p in s.Placed())
                {
                    float el, et, er, eb;
                    p.Extent(out el, out et, out er, out eb);
                    x0 = Math.Min(x0, el); y0 = Math.Min(y0, et); x1 = Math.Max(x1, er); y1 = Math.Max(y1, eb);
                    if (p.ShadowA <= 0) continue;
                    float pad = p.ShadowBlur * 1.6f + 4;
                    x0 = Math.Min(x0, el + p.ShadowX - pad); y0 = Math.Min(y0, et + p.ShadowY - pad); x1 = Math.Max(x1, er + p.ShadowX + pad); y1 = Math.Max(y1, eb + p.ShadowY + pad);
                }
                float big = Math.Max(x1 - x0, y1 - y0) + 4;
                if (big > 2048 && pass < 3) { k *= 2040 / big; continue; }
                l = (int)Math.Floor(x0) - 1; t = (int)Math.Floor(y0) - 1;
                var d = new PaintDoc(Math.Max(1, Math.Min(2048, (int)Math.Ceiling(x1) + 1 - l)), Math.Max(1, Math.Min(2048, (int)Math.Ceiling(y1) + 1 - t)), null);
                d.Render(null, s.Box(-l, -t, 0, 0));
                int bx, by, bx1, by1;
                return d.Bounds(out bx, out by, out bx1, out by1) ? d : null;
            }
        }

        // ── 글자 고르기 ──
        public IList<TextLayout.Ch> Chars { get { Ensure(); return parts != null ? chars : lay.Chars; } }

        /// <summary>글자 하나의 네 모서리 (px).</summary>
        public float[] CharQuad(int i)
        {
            Ensure();
            if (parts != null)
            {
                int k = 0; while (i >= parts[k].Chars.Count) i -= parts[k++].Chars.Count;
                return Outer(parts[k].CharQuad(i));
            }
            var c = lay.Chars[i];
            return Sub(c.X0, Math.Max(lay.T, c.Line * lay.LineH), c.X1, Math.Min(lay.B, (c.Line + 1) * lay.LineH));
        }

        float[] Sub(float x0, float y0, float x1, float y1)
        {
            var w = Bender();
            var q = new float[8];
            w.Map(x0, y0, out q[0], out q[1]); w.Map(x1, y0, out q[2], out q[3]); w.Map(x1, y1, out q[4], out q[5]); w.Map(x0, y1, out q[6], out q[7]);
            return q;
        }

        public static bool Inside(float[] q, float x, float y)
        {
            bool pos = false, neg = false;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                float c = (q[j * 2] - q[i * 2]) * (y - q[i * 2 + 1]) - (q[j * 2 + 1] - q[i * 2 + 1]) * (x - q[i * 2]);
                if (c > 0) pos = true; else if (c < 0) neg = true;
            }
            return !(pos && neg);
        }

        /// <summary>
        /// 고른 글자를 떼어 내요. 이어진 글자끼리 한 덩어리가 되고, 화면에 보이는 자리는 그대로예요.
        /// picked에는 고른 글자로 만든 덩어리만 담아요.
        /// </summary>
        public List<PaintShape> Split(ICollection<int> sel, List<PaintShape> picked)
        {
            Ensure();
            if (parts != null) return SplitParts(sel, picked);
            var res = new List<PaintShape>();
            for (int i = 0; i < lay.Chars.Count;)
            {
                int j = i; bool on = sel.Contains(i);
                while (j + 1 < lay.Chars.Count && sel.Contains(j + 1) == on && lay.Chars[j + 1].Line == lay.Chars[i].Line) j++;
                var a = lay.Chars[i]; var b = lay.Chars[j];
                string t = Text.Substring(a.At, b.At + b.Len - a.At);
                // 양 끝 빈칸은 버려요
                int p = i, q = j;
                while (p <= q && char.IsWhiteSpace(Text[lay.Chars[p].At])) p++;
                while (q >= p && char.IsWhiteSpace(Text[lay.Chars[q].At])) q--;
                i = j + 1;
                if (p > q) continue;
                a = lay.Chars[p]; b = lay.Chars[q];
                t = Text.Substring(a.At, b.At + b.Len - a.At);
                float y0 = a.Line * lay.LineH;
                var s = Typed(t, Font, Weight, Size, Spacing);
                if (u == null) { s.X = X + a.X0; s.Y = Y + y0; }
                else
                {
                    // 떼어 낸 글자를 감싸는 네모가 지금 놓인 자리로
                    var c = Sub(a.X0 + s.lay.L, y0 + s.lay.T, a.X0 + s.lay.R, y0 + s.lay.B);
                    s.u = null; s.X = c[0] - s.lay.L; s.Y = c[1] - s.lay.T;
                    s = s.Bend(c);
                }
                s.ink = null;
                res.Add(s);
                if (on && picked != null) picked.Add(s);
            }
            return res;
        }

        // ── 연결한 텍스트 ── 조각마다 모양·색·자리를 그대로 가진 채 한 덩어리로 움직여요
        PaintShape[] parts;      // X, Y 기준 좌표. 조각이 또 연결한 텍스트일 수도 있어요
        float[] box; List<TextLayout.Ch> chars; int[] start;
        PaintShape[] placed; float[] placedFor;
        List<float> fix; float fixEmb; // 놓인 자리로 펼친 조각의 윤곽선

        /// <summary>연결한 텍스트 안에서 그리는 순서 (작을수록 뒤).</summary>
        public int Rank { get; private set; }
        public PaintShape Ranked(int r) { var s = Copy(); s.Rank = r; return s; }
        int[] DrawOrder()
        {
            var o = new int[parts.Length];
            for (int i = 0; i < o.Length; i++) o[i] = i;
            Array.Sort(o, (a, b) => { int c = parts[a].Rank.CompareTo(parts[b].Rank); return c != 0 ? c : a.CompareTo(b); });
            return o;
        }

        public bool Joined { get { return parts != null; } }
        public IList<PaintShape> Parts { get { return parts; } }

        /// <summary>조각들(X, Y 기준 좌표)로 만들기. 순서대로 읽어요.</summary>
        public static PaintShape FromParts(List<PaintShape> ls, float x, float y)
        {
            var s = ls[0].Copy();
            s.parts = ls.ToArray(); s.u = null; s.lay = null; s.ink = null; s.box = null; s.placed = null; s.fix = null;
            s.X = x; s.Y = y; s.Round = new float[0];
            s.Ensure();
            return s;
        }

        bool EnsureParts()
        {
            // 조각은 다른 사본과 같이 쓰니까, 내가 계산했을 때와 배치가 같은지로 봐요
            int now = Stamp();
            if (box != null && now == stamp) return false;
            stamp = now;
            float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
            var sb = new System.Text.StringBuilder();
            chars = new List<TextLayout.Ch>(); start = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var k = parts[i].Ink();
                l = Math.Min(l, k[0]); t = Math.Min(t, k[1]); r = Math.Max(r, k[2]); b = Math.Max(b, k[3]);
                if (i > 0 && Apart(parts[i - 1], parts[i])) sb.Append(' ');
                start[i] = sb.Length;
                foreach (var c in parts[i].Chars) { var d = c; d.At += sb.Length; chars.Add(d); }
                sb.Append(parts[i].Text);
            }
            box = new[] { l, t, Math.Max(l + 1, r), Math.Max(t + 1, b) };
            Text = sb.ToString(); W = box[2] - box[0]; H = box[3] - box[1]; ink = null; placed = null;
            return true;
        }

        int stamp;
        int Stamp()
        {
            if (parts == null) { Ensure(); return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(lay); }
            int h = 17;
            foreach (var p in parts) h = h * 31 + p.Stamp();
            return h;
        }

        float[] Outer(float[] q)
        {
            var o = new float[8]; var w = Bender();
            for (int i = 0; i < 4; i++) w.Map(q[i * 2], q[i * 2 + 1], out o[i * 2], out o[i * 2 + 1]);
            return o;
        }

        /// <summary>그릴 조각들: 놓인 자리까지 다 계산한 것 (연결한 게 아니면 자기 자신).</summary>
        public PaintShape[] Placed()
        {
            if (parts == null) return new[] { this };
            Ensure();
            var key = Quad();
            if (placed != null) { bool same = true; for (int i = 0; i < 8; i++) if (placedFor[i] != key[i]) same = false; if (same) return placed; }
            var o = new List<PaintShape>(); float sc = Scale();
            foreach (int di in DrawOrder())
                foreach (var q in parts[di].Placed())
                {
                    var c = q.Copy();
                    c.fixEmb = q.EmboldenPx * sc; c.fix = Out(q.Segments());
                    c.X = c.Y = 0; c.u = null; c.ink = null; c.parts = null;
                    o.Add(c);
                }
            placed = o.ToArray(); placedFor = key;
            return placed;
        }

        /// <summary>모든 조각을 같이 고치기.</summary>
        PaintShape Each(Func<PaintShape, PaintShape> fn, bool flow = false)
        {
            var ls = new List<PaintShape>(); float shift = 0;
            foreach (var p in parts)
            {
                var n = fn(p);
                if (shift != 0) n = n.Box(n.X + shift, n.Y, 0, 0);
                // 글자 폭이 바뀌면 뒤 조각을 그만큼 밀어요
                if (flow) shift += (n.Quad()[2] - n.Quad()[0]) - (p.Quad()[2] - p.Quad()[0]);
                ls.Add(n);
            }
            var s = FromParts(ls, X, Y);
            s.u = u; s.ink = null;
            return s;
        }

        PaintShape TypedParts(string text, string font, int weight, float size, float spacing)
        {
            Ensure();
            var s = this;
            if (text != Text) s = s.Retext(text);
            if (font != Font || weight != Weight || spacing != Spacing)
                s = s.Each(p => p.Typed(p.Text, font != Font ? font : p.Font, weight != Weight ? weight : p.Weight, p.Size, spacing != Spacing ? spacing : p.Spacing), true);
            if (size != Size) { float k = Math.Max(4, Math.Min(1000, size)) / Size; s = s.Each(p => p.Scaled(k)); }
            return s;
        }

        /// <summary>글자를 고쳤을 때: 바뀐 부분이 있는 조각에만 넣고 나머지는 그대로.</summary>
        PaintShape Retext(string t)
        {
            int a = 0, b = 0, n = Math.Min(t.Length, Text.Length);
            while (a < n && t[a] == Text[a]) a++;
            while (b < n - a && t[t.Length - 1 - b] == Text[Text.Length - 1 - b]) b++;
            string ins = t.Substring(a, t.Length - a - b);
            int end = Text.Length - b; bool put = ins.Length == 0;
            var ls = new List<PaintShape>(); float shift = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i]; int s0 = start[i], s1 = s0 + p.Text.Length;
                string x = p.Text;
                int c0 = Math.Max(0, Math.Min(x.Length, a - s0)), c1 = Math.Max(c0, Math.Min(x.Length, end - s0));
                bool here = !put && (a <= s1 || i == parts.Length - 1);
                x = x.Substring(0, c0) + (here ? ins : "") + x.Substring(c1);
                if (here) put = true;
                if (x.Length == 0 && (ls.Count > 0 || i < parts.Length - 1)) { shift -= p.Quad()[2] - p.Quad()[0]; continue; }
                var q = x == p.Text ? p : p.Typed(x, p.Font, p.Weight, p.Size, p.Spacing);
                float dw = (q.Quad()[2] - q.Quad()[0]) - (p.Quad()[2] - p.Quad()[0]);
                if (shift != 0) q = q.Box(q.X + shift, q.Y, 0, 0);
                shift += dw;
                ls.Add(q);
            }
            var s = FromParts(ls, X, Y);
            s.u = u; s.ink = null;
            return s;
        }

        /// <summary>고른 글자 덩어리와 나머지 덩어리로. 둘 다 지금 모양 그대로예요.</summary>
        List<PaintShape> SplitParts(ICollection<int> sel, List<PaintShape> picked)
        {
            List<PaintShape> on = new List<PaintShape>(), off = new List<PaintShape>();
            int at = 0;
            foreach (var p in parts)
            {
                var mine = new HashSet<int>(); int n = p.Chars.Count;
                foreach (int i in sel) if (i >= at && i < at + n) mine.Add(i - at);
                at += n;
                if (mine.Count == 0) off.Add(p);
                else if (mine.Count == n) on.Add(p);
                else { var pk = new List<PaintShape>(); foreach (var q in p.Split(mine, pk)) (pk.Contains(q) ? on : off).Add(q); }
            }
            var res = new List<PaintShape>();
            if (off.Count > 0) res.Add(Regroup(off));
            if (on.Count > 0) { var g = Regroup(on); res.Add(g); if (picked != null) picked.Add(g); }
            return res;
        }

        PaintShape Regroup(List<PaintShape> ls)
        {
            if (ls.Count == 1 && u == null) return ls[0].Box(ls[0].X + X, ls[0].Y + Y, 0, 0);
            var g = FromParts(ls, X, Y);
            if (u == null) return g;
            var k = g.box;
            return g.Bend(Sub(k[0], k[1], k[2], k[3]));
        }

        /// <summary>불투명도를 색에 넣어요 (연결할 때 레이어마다 다르면).</summary>
        public PaintShape Faded(float o)
        {
            if (o >= 1) return this;
            if (parts != null) return Each(p => p.Faded(o));
            var s = Copy();
            s.Fill = Fill.Faded(o); s.Line = Line.Faded(o); s.Shadow = Shadow.Faded(o);
            return s;
        }

        /// <summary>두 텍스트 사이가 띄어쓰기만큼 떨어져 있는지.</summary>
        static bool Apart(PaintShape p, PaintShape q)
        {
            if (p.Text.Length == 0 || char.IsWhiteSpace(p.Text[p.Text.Length - 1])) return false;
            float[] a = p.Quad(), b = q.Quad();
            float gap = (b[0] + b[6] - a[2] - a[4]) / 2, em = Math.Min(p.Size * p.Scale(), q.Size * q.Scale());
            return gap - Math.Max(0, q.Spacing) / 100f * em > 0.2f * em;
        }

        /// <summary>
        /// 텍스트들을 하나로 연결 (ls는 뒤에 있는 것부터). 지금 보이는 모양·색·자리는 그대로예요.
        /// 떼어 냈다가 하나도 안 바꾼 거면 처음의 보통 텍스트로 돌아가요.
        /// </summary>
        public static PaintShape Join(List<PaintShape> ls)
        {
            var o = new List<PaintShape>();
            foreach (var s in ls) o.Add(s.Ranked(o.Count * 1000));
            var key = new Dictionary<PaintShape, float>();
            foreach (var s in o) { var q = s.Quad(); key[s] = q[0] + q[2] + q[4] + q[6]; }
            o.Sort((a, b) => key[a].CompareTo(key[b]));
            var plain = Plain(o);
            if (plain != null) return plain;
            float x = float.MaxValue, y = float.MaxValue;
            foreach (var s in o) { var k = s.Ink(); x = Math.Min(x, k[0]); y = Math.Min(y, k[1]); }
            x = (float)Math.Floor(x); y = (float)Math.Floor(y);
            var rel = new List<PaintShape>();
            foreach (var s in o)
            {
                // 이미 연결한 텍스트 (모양을 안 바꾼 것)는 조각으로 풀어서 같이 담아요
                if (s.parts != null && s.u == null) { var d = s.DrawOrder(); for (int i = 0; i < s.parts.Length; i++) { var p = s.parts[i]; rel.Add(p.Box(p.X + s.X - x, p.Y + s.Y - y, 0, 0).Ranked(s.Rank + Array.IndexOf(d, i))); } }
                else rel.Add(s.Box(s.X - x, s.Y - y, 0, 0));
            }
            return FromParts(rel, x, y);
        }

        static PaintShape Plain(List<PaintShape> o)
        {
            var f = o[0];
            var sb = new System.Text.StringBuilder(); var at = new int[o.Count];
            for (int i = 0; i < o.Count; i++)
            {
                var s = o[i];
                if (s.parts != null || s.u != null || s.Font != f.Font || s.Weight != f.Weight || s.Size != f.Size || s.Spacing != f.Spacing || s.LineW != f.LineW || s.NoFill != f.NoFill
                    || s.ShadowA != f.ShadowA || s.ShadowBlur != f.ShadowBlur || s.ShadowX != f.ShadowX || s.ShadowY != f.ShadowY
                    || !s.Fill.Same(f.Fill) || !s.Line.Same(f.Line) || !s.Shadow.Same(f.Shadow)) return null;
                if (i > 0 && Apart(o[i - 1], s)) sb.Append(' ');
                at[i] = sb.Length; sb.Append(s.Text);
            }
            var t = f.Typed(sb.ToString(), f.Font, f.Weight, f.Size, f.Spacing);
            // 이어 쓴 자리와 지금 자리가 같아야 해요
            for (int i = 1; i < o.Count; i++)
                for (int k = 0; k < t.Chars.Count; k++)
                {
                    if (t.Chars[k].At != at[i]) continue;
                    if (Math.Abs(t.X + t.Chars[k].X0 - o[i].X - o[i].Chars[0].X0) > 1 || Math.Abs(t.Y + t.Chars[k].Line * t.lay.LineH - o[i].Y) > 1) return null;
                }
            return t;
        }
    }
}
