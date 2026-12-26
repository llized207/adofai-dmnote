// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>색 하나 (straight alpha, 0~1).</summary>
    public struct RGBA
    {
        public float R, G, B, A;
        public RGBA(float r, float g, float b, float a) { R = r; G = g; B = b; A = a; }

        public static readonly RGBA Transparent = new RGBA(0, 0, 0, 0);
        public static readonly RGBA White = new RGBA(1, 1, 1, 1);

        public RGBA WithAlpha(float a) { return new RGBA(R, G, B, a); }

        public static RGBA Lerp(RGBA a, RGBA b, float t)
        {
            return new RGBA(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "rgba({0:0.###},{1:0.###},{2:0.###},{3:0.###})", R, G, B, A);
        }
    }

    /// <summary>미리 곱한(premultiplied) 색. 합성할 때 씀.</summary>
    public struct PRGBA
    {
        public float R, G, B, A;
        public PRGBA(float r, float g, float b, float a) { R = r; G = g; B = b; A = a; }
        public static PRGBA From(RGBA c) { return new PRGBA(c.R * c.A, c.G * c.A, c.B * c.A, c.A); }
        public PRGBA Scale(float k) { return new PRGBA(R * k, G * k, B * k, A * k); }
        public RGBA ToStraight()
        {
            if (A <= 1e-6f) return new RGBA(0, 0, 0, 0);
            return new RGBA(Math.Min(1, R / A), Math.Min(1, G / A), Math.Min(1, B / A), A);
        }
        public static PRGBA Lerp(PRGBA a, PRGBA b, float t)
        {
            return new PRGBA(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
        }
    }

    public sealed class GradientStop
    {
        public float Pos;
        public RGBA Color;
    }

    /// <summary>{angle, stops:[{color,pos}]} — CSS linear-gradient(angle, ...)와 같이 칠해요.</summary>
    public sealed class Gradient
    {
        public float Angle;
        public readonly List<GradientStop> Stops = new List<GradientStop>();
        sealed class Trig { public float Angle; public double Sin, Cos; }
        Trig trig;

        public static Gradient Parse(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) return null;
            var stops = J.Arr(d, "stops");
            if (stops == null || stops.Count == 0) return null;
            var g = new Gradient();
            g.Angle = J.Num(d, "angle", 180f);
            bool percent = false;
            foreach (var so in stops)
            {
                float p = J.Num(so, "pos", float.NaN);
                if (!float.IsNaN(p) && p > 1f) percent = true;
            }
            for (int i = 0; i < stops.Count; i++)
            {
                var so = stops[i];
                RGBA c;
                if (!Css.TryParseColor(J.Str(so, "color"), out c)) c = RGBA.White;
                float p = J.Num(so, "pos", float.NaN);
                if (float.IsNaN(p)) p = stops.Count == 1 ? 0 : (float)i / (stops.Count - 1);
                if (percent) p /= 100f;
                g.Stops.Add(new GradientStop { Pos = Math.Max(0, Math.Min(1, p)), Color = c });
            }
            g.Stops.Sort((a, b) => a.Pos.CompareTo(b.Pos));
            return g;
        }

        /// <summary>0~1 위치의 색 (premultiplied 보간, CSS와 같음).</summary>
        public PRGBA Sample(float t)
        {
            var s = Stops;
            if (s.Count == 1) return PRGBA.From(s[0].Color);
            if (t <= s[0].Pos) return PRGBA.From(s[0].Color);
            if (t >= s[s.Count - 1].Pos) return PRGBA.From(s[s.Count - 1].Color);
            for (int i = 0; i < s.Count - 1; i++)
            {
                var a = s[i];
                var b = s[i + 1];
                if (t <= b.Pos)
                {
                    float span = b.Pos - a.Pos;
                    float r = span > 0 ? (t - a.Pos) / span : 1f;
                    return PRGBA.Lerp(PRGBA.From(a.Color), PRGBA.From(b.Color), r);
                }
            }
            return PRGBA.From(s[s.Count - 1].Color);
        }

        /// <summary>
        /// W×H 상자 안 점(x,y, y는 아래로)의 그라데이션 위치.
        /// 0° = 아래→위, 90° = 왼→오, 180° = 위→아래.
        /// </summary>
        public float T(float x, float y, float w, float h)
        {
            var tr = trig; // (픽셀마다 불러서 sin·cos는 각도가 바뀔 때만)
            if (tr == null || tr.Angle != Angle) { double rad = Angle * Math.PI / 180.0; trig = tr = new Trig { Angle = Angle, Sin = Math.Sin(rad), Cos = Math.Cos(rad) }; }
            double sa = tr.Sin, ca = tr.Cos;
            double len = Math.Max(Math.Abs(w * sa) + Math.Abs(h * ca), 1e-4);
            double t = 0.5 + ((x - w * 0.5) * sa - (y - h * 0.5) * ca) / len;
            return (float)Math.Max(0, Math.Min(1, t));
        }

        public PRGBA At(float x, float y, float w, float h) { return Sample(T(x, y, w, h)); }

        /// <summary>대표 색 하나 (글자 그라데이션을 단색으로 줄일 때).</summary>
        public RGBA Average()
        {
            float r = 0, g = 0, b = 0, a = 0;
            const int N = 16;
            for (int i = 0; i < N; i++)
            {
                var p = Sample(i / (float)(N - 1));
                r += p.R; g += p.G; b += p.B; a += p.A;
            }
            return new PRGBA(r / N, g / N, b / N, a / N).ToStraight();
        }

        public Gradient ColorOnly()
        {
            var g = new Gradient { Angle = Angle };
            foreach (var s in Stops) g.Stops.Add(new GradientStop { Pos = s.Pos, Color = s.Color.WithAlpha(1f) });
            return g;
        }
    }

    /// <summary>단색 또는 그라데이션 칠하기.</summary>
    public sealed class Paint
    {
        public RGBA Solid;
        public Gradient Grad;

        public static Paint Of(RGBA c) { return new Paint { Solid = c }; }
        public static Paint Of(Gradient g) { return g == null ? null : new Paint { Grad = g }; }

        public PRGBA At(float x, float y, float w, float h)
        {
            return Grad != null ? Grad.At(x, y, w, h) : PRGBA.From(Solid);
        }

        public RGBA Representative() { return Grad != null ? Grad.Average() : Solid; }

        /// <summary>그라데이션이 이겨요. 둘 다 없으면 null.</summary>
        public static Paint FromFields(object o, string colorKey, string gradientKey)
        {
            var g = Gradient.Parse(J.Raw(o, gradientKey));
            if (g != null) return Of(g);
            RGBA c;
            string s = J.Str(o, colorKey);
            if (s != null && Css.TryParseColor(s, out c)) return Of(c);
            return null;
        }
    }

    public static class Css
    {
        public static RGBA Rgba(float r, float g, float b, float a) { return new RGBA(r / 255f, g / 255f, b / 255f, a); }

        public static RGBA ParseOr(string s, RGBA def)
        {
            RGBA c;
            return TryParseColor(s, out c) ? c : def;
        }

        public static bool TryParseColor(string s, out RGBA c)
        {
            c = RGBA.Transparent;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim().ToLowerInvariant();
            if (s == "transparent") { c = RGBA.Transparent; return true; }
            if (s.StartsWith("#", StringComparison.Ordinal)) return TryHex(s.Substring(1), out c);
            if (s.StartsWith("rgb", StringComparison.Ordinal))
            {
                int open = s.IndexOf('('), close = s.LastIndexOf(')');
                if (open < 0 || close < open) return false;
                string inner = s.Substring(open + 1, close - open - 1);
                string[] parts = inner.Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) return false;
                float[] v = new float[4];
                v[3] = 1f;
                for (int i = 0; i < Math.Min(4, parts.Length); i++)
                {
                    string p = parts[i];
                    bool pct = p.EndsWith("%", StringComparison.Ordinal);
                    if (pct) p = p.Substring(0, p.Length - 1);
                    float f;
                    if (!float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return false;
                    if (i < 3) v[i] = pct ? f * 2.55f : f;
                    else v[i] = pct ? f / 100f : f;
                }
                c = new RGBA(Clamp01(v[0] / 255f), Clamp01(v[1] / 255f), Clamp01(v[2] / 255f), Clamp01(v[3]));
                return true;
            }
            switch (s)
            {
                case "white": c = RGBA.White; return true;
                case "black": c = new RGBA(0, 0, 0, 1); return true;
                case "red": c = new RGBA(1, 0, 0, 1); return true;
                case "lime": c = new RGBA(0, 1, 0, 1); return true;
                case "blue": c = new RGBA(0, 0, 1, 1); return true;
            }
            return false;
        }

        private static bool TryHex(string h, out RGBA c)
        {
            c = RGBA.Transparent;
            if (h.Length == 3 || h.Length == 4)
            {
                var e = new char[h.Length * 2];
                for (int i = 0; i < h.Length; i++) { e[i * 2] = h[i]; e[i * 2 + 1] = h[i]; }
                h = new string(e);
            }
            if (h.Length != 6 && h.Length != 8) return false;
            uint v;
            if (!uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            if (h.Length == 6) v = (v << 8) | 0xFF;
            c = new RGBA(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
            return true;
        }

        public static float Clamp01(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

        public static string ToHex(RGBA c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", (int)Math.Round(Clamp01(c.R) * 255), (int)Math.Round(Clamp01(c.G) * 255), (int)Math.Round(Clamp01(c.B) * 255));
        }
    }
}
