// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 파일 글꼴(TTF/OTF·웹폰트·프리셋 폰트)로 글자 그리기.
    /// Unity가 파일 글꼴을 못 그려서, 글리프를 직접 그려 텍스처(아틀라스)에 모아 두고 사각형으로 찍어요.
    /// 메인 스레드에서만 써요.
    /// </summary>
    public static class FileText
    {
        struct G { public int Page, X, Y, W, H, Left, Top; public float Adv; }

        sealed class Face
        {
            public OutlineFont F; public int Px; public bool Bold; public int Blur; // 흐림 (px, CSS blur 값)
            public float Asc, Desc; // px (아래는 +)
            public readonly Dictionary<int, G> Glyphs = new Dictionary<int, G>();
        }

        const int PageSize = 1024, MaxPages = 6, Pad = 1;
        static readonly List<Texture2D> pages = new List<Texture2D>();
        static readonly List<bool> dirty = new List<bool>();
        static int curX, curY, rowH;
        static readonly Dictionary<OutlineFont, Dictionary<int, Face>> faces = new Dictionary<OutlineFont, Dictionary<int, Face>>();

        static Face GetFace(OutlineFont f, int px, bool bold, int blur = 0)
        {
            Dictionary<int, Face> m;
            if (!faces.TryGetValue(f, out m)) { m = new Dictionary<int, Face>(); faces[f] = m; }
            blur = Mathf.Clamp(blur, 0, 63);
            int key = (px * 2 + (bold ? 1 : 0)) * 64 + blur;
            Face fc;
            if (!m.TryGetValue(key, out fc))
            {
                float sc = px / (float)f.UnitsPerEm;
                fc = new Face { F = f, Px = px, Bold = bold, Blur = blur, Asc = f.Ascender * sc, Desc = -f.Descender * sc };
                m[key] = fc;
            }
            return fc;
        }

        static void Reset()
        {
            foreach (var t in pages) if (t != null) UnityEngine.Object.Destroy(t);
            pages.Clear(); dirty.Clear(); faces.Clear();
            curX = curY = rowH = 0;
        }

        static Texture2D NewPage()
        {
            var t = new Texture2D(PageSize, PageSize, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            t.SetPixels32(new Color32[PageSize * PageSize]);
            pages.Add(t); dirty.Add(true);
            curX = curY = rowH = 0;
            return t;
        }

        static bool Glyph(Face fc, int cp, out G g)
        {
            if (fc.Glyphs.TryGetValue(cp, out g)) return true;
            int gid = fc.F.GlyphIndex(cp);
            var bm = GlyphRaster.Render(fc.F, gid, fc.Px, fc.Bold);
            if (fc.Blur > 0) bm = GlyphRaster.Blur(bm, fc.Blur / 2f); // CSS: blur 반지름 = 표준편차 × 2
            g = new G { Adv = bm.Advance, W = bm.W, H = bm.H, Left = bm.Left, Top = bm.Top, Page = -1 };
            if (bm.W > 0 && bm.H > 0)
            {
                if (bm.W + Pad * 2 > PageSize || bm.H + Pad * 2 > PageSize) { fc.Glyphs[cp] = g; return true; }
                if (pages.Count == 0) NewPage();
                if (curX + bm.W + Pad * 2 > PageSize) { curX = 0; curY += rowH; rowH = 0; }
                if (curY + bm.H + Pad * 2 > PageSize)
                {
                    if (pages.Count >= MaxPages) return false; // 꽉 참: 다 비우고 다시
                    NewPage();
                }
                int pi = pages.Count - 1;
                var tex = pages[pi];
                int x = curX + Pad, y = curY + Pad;
                var cols = new Color32[bm.W * bm.H];
                for (int r = 0; r < bm.H; r++)
                {
                    int dst = (bm.H - 1 - r) * bm.W; // 텍스처는 아래가 0
                    for (int c = 0; c < bm.W; c++) cols[dst + c] = new Color32(255, 255, 255, bm.A[r * bm.W + c]);
                }
                tex.SetPixels32(x, y, bm.W, bm.H, cols);
                dirty[pi] = true;
                g.Page = pi; g.X = x; g.Y = y;
                curX += bm.W + Pad * 2;
                rowH = Math.Max(rowH, bm.H + Pad * 2);
            }
            fc.Glyphs[cp] = g;
            return true;
        }

        static int NextCp(string s, ref int i)
        {
            char c = s[i++];
            if (char.IsHighSurrogate(c) && i < s.Length && char.IsLowSurrogate(s[i])) return char.ConvertToUtf32(c, s[i++]);
            return c;
        }

        /// <summary>글자를 다 준비하고 (필요하면 아틀라스를 비우고 다시) 텍스처를 올려요.</summary>
        static Face Prepare(OutlineFont f, int px, bool bold, string text, int blur = 0)
        {
            px = Mathf.Clamp(px, 1, 400);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var fc = GetFace(f, px, bold, blur);
                bool ok = true;
                for (int i = 0; i < text.Length && ok;) { G g; ok = Glyph(fc, NextCp(text, ref i), out g); }
                if (ok)
                {
                    for (int p = 0; p < pages.Count; p++) if (dirty[p]) { pages[p].Apply(false); dirty[p] = false; }
                    return fc;
                }
                Reset();
            }
            return null;
        }

        /// <summary>글자 폭·줄 높이 (px).</summary>
        public static Vector2 Measure(OutlineFont f, int px, bool bold, string text)
        {
            if (f == null || string.IsNullOrEmpty(text)) return new Vector2(0, f != null ? px * 1.2f : 0);
            var fc = GetFace(f, Mathf.Clamp(px, 1, 400), bold);
            float w = 0;
            for (int i = 0; i < text.Length;)
            {
                int cp = NextCp(text, ref i);
                G g;
                if (fc.Glyphs.TryGetValue(cp, out g)) w += g.Adv;
                else
                {
                    int gid = f.GlyphIndex(cp);
                    w += f.Advance(gid) * fc.Px / (float)f.UnitsPerEm + (bold ? Math.Max(1, (int)Math.Round(fc.Px / 20f)) : 0);
                }
            }
            return new Vector2(Mathf.Ceil(w), Mathf.Ceil(fc.Asc + fc.Desc));
        }

        public struct Quad { public Texture2D Tex; public Rect Dst, Uv; }

        /// <summary>사각형 안에 정렬한 글리프 사각형들 (한 줄). 글자 상자도 알려줘요.</summary>
        public static bool Emit(Rect r, string text, OutlineFont f, int px, bool bold, TextAnchor align, List<Quad> outQuads, out Rect box, int blur = 0)
        {
            box = default(Rect);
            outQuads.Clear();
            if (f == null || string.IsNullOrEmpty(text)) return false;
            var fc = Prepare(f, px, bold, text, blur);
            if (fc == null) return false;
            float w = 0;
            for (int i = 0; i < text.Length;) { G g; fc.Glyphs.TryGetValue(NextCp(text, ref i), out g); w += g.Adv; }
            float lineH = fc.Asc + fc.Desc;
            int col = (int)align % 3, row = (int)align / 3;
            float x = col == 0 ? r.x : col == 1 ? r.x + (r.width - w) / 2 : r.xMax - w;
            float top = row == 0 ? r.y : row == 1 ? r.y + (r.height - lineH) / 2 : r.yMax - lineH;
            float baseline = Mathf.Round(top + fc.Asc);
            box = new Rect(x, top, w, lineH);
            float pen = x;
            for (int i = 0; i < text.Length;)
            {
                G g; fc.Glyphs.TryGetValue(NextCp(text, ref i), out g);
                if (g.Page >= 0 && g.W > 0 && g.Page < pages.Count)
                    outQuads.Add(new Quad
                    {
                        Tex = pages[g.Page],
                        Dst = new Rect(Mathf.Round(pen) + g.Left, baseline - g.Top, g.W, g.H),
                        Uv = new Rect(g.X / (float)PageSize, g.Y / (float)PageSize, g.W / (float)PageSize, g.H / (float)PageSize),
                    });
                pen += g.Adv;
            }
            return true;
        }

        static readonly List<Quad> tmpQuads = new List<Quad>();

        /// <summary>사각형 안에 정렬해서 그리기 (한 줄). GUI.color에 곱해져요.</summary>
        public static void Draw(Rect r, string text, OutlineFont f, int px, bool bold, Color color, TextAnchor align, int blur = 0)
        {
            if (f == null || string.IsNullOrEmpty(text) || Event.current == null || Event.current.type != EventType.Repaint) return;
            Rect box;
            if (!Emit(r, text, f, px, bold, align, tmpQuads, out box, blur)) return;
            var save = GUI.color;
            GUI.color = new Color(save.r * color.r, save.g * color.g, save.b * color.b, save.a * color.a);
            foreach (var q in tmpQuads) GUI.DrawTextureWithTexCoords(q.Dst, q.Tex, q.Uv);
            GUI.color = save;
        }

        /// <summary>글꼴을 다시 불러올 때 (캐시 비우기).</summary>
        public static void Clear() { Reset(); }
    }
}
