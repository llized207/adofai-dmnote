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
        struct G { public int Page, X, Y, W, H, Left, Top; public float Adv; public bool Color; }

        sealed class Face
        {
            public OutlineFont F; public int Px; public bool Bold; public int Blur; // 흐림 (px, CSS blur 값)
            public int Grow; public bool Ring; // 테두리 두께 (1/4 px), 속을 비울지
            public float Asc, Desc; // px (아래는 +)
            public readonly Dictionary<int, G> Glyphs = new Dictionary<int, G>();
        }

        const int PageSize = 1024, MaxPages = 6, Pad = 1;
        static readonly List<Texture2D> pages = new List<Texture2D>();
        static readonly List<bool> dirty = new List<bool>();
        static int curX, curY, rowH;
        static readonly Dictionary<OutlineFont, Dictionary<long, Face>> faces = new Dictionary<OutlineFont, Dictionary<long, Face>>();

        static Face GetFace(OutlineFont f, int px, bool bold, int blur = 0, int grow = 0, bool ring = false)
        {
            Dictionary<long, Face> m;
            if (!faces.TryGetValue(f, out m)) { m = new Dictionary<long, Face>(); faces[f] = m; }
            grow = Mathf.Clamp(grow, 0, 1000); if (grow == 0) ring = false;
            blur = Mathf.Clamp(blur, 0, 63);
            long key = (((long)px * 2 + (bold ? 1 : 0)) * 64 + blur) * 2048 + grow * 2 + (ring ? 1 : 0);
            Face fc;
            if (!m.TryGetValue(key, out fc))
            {
                float sc = px / (float)f.UnitsPerEm;
                fc = new Face { F = f, Px = px, Bold = bold, Blur = blur, Grow = grow, Ring = ring, Asc = f.Ascender * sc, Desc = -f.Descender * sc };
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

        // ── 글꼴에 없는 글자: 윈도우 글꼴로 대신 (기호·이모지·한글) ──
        const int EmojiKey = 1 << 22;      // 이모지 모양으로 (뒤에 U+FE0F가 붙었거나 이모지 영역)
        static OutlineFont[] fallbacks;    // 순서대로 찾아봐요
        static OutlineFont emojiFont;      // 컬러 이모지 (Segoe UI Emoji)
        static readonly List<int> layerTmp = new List<int>();
        static readonly List<uint> colorTmp = new List<uint>();

        static void LoadFallbacks()
        {
            if (fallbacks != null) return;
            var list = new List<OutlineFont>();
            string dir = null;
            try { dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts); } catch (Exception) { }
            if (string.IsNullOrEmpty(dir)) dir = @"C:\Windows\Fonts";
            foreach (var n in new[] { "malgun.ttf", "seguisym.ttf", "segoeui.ttf", "seguiemj.ttf", "arial.ttf" }) // 한국어 윈도우 브라우저처럼 맑은 고딕 먼저 (─ 같은 선 글자가 끊기지 않고 이어져요)
            {
                try
                {
                    string path = System.IO.Path.Combine(dir, n);
                    if (!System.IO.File.Exists(path)) continue;
                    var f = OutlineFont.Parse(System.IO.File.ReadAllBytes(path));
                    if (f == null) continue;
                    list.Add(f);
                    if (n == "seguiemj.ttf") emojiFont = f;
                }
                catch (Exception) { }
            }
            fallbacks = list.ToArray();
        }

        /// <summary>안 보이는 글자 (이모지 모양 선택자·잇기 글자): 자리도 안 차지해요.</summary>
        static bool Invisible(int cp) { return cp == 0xFE0F || cp == 0xFE0E || cp == 0x200D || cp == 0x200B || cp == 0x200C || cp == 0x2060; }

        /// <summary>이 글자를 그릴 글꼴과 글리프 (없으면 원래 글꼴의 0번 = 네모).</summary>
        static OutlineFont Resolve(OutlineFont f, int key, out int gid)
        {
            int cp = key & (EmojiKey - 1);
            if ((key & EmojiKey) != 0)
            {
                LoadFallbacks();
                if (emojiFont != null) { gid = emojiFont.GlyphIndex(cp); if (gid != 0) return emojiFont; }
            }
            gid = f.GlyphIndex(cp);
            if (gid != 0) return f;
            LoadFallbacks();
            foreach (var fb in fallbacks) { gid = fb.GlyphIndex(cp); if (gid != 0) return fb; }
            gid = 0;
            return f;
        }

        /// <summary>글자 하나 읽기 (+ 이모지 모양이면 표시를 붙인 키).</summary>
        static int NextKey(string s, ref int i)
        {
            int cp = NextCp(s, ref i);
            bool emoji = cp >= 0x1F000 || (i < s.Length && s[i] == '\uFE0F');
            return emoji && !Invisible(cp) ? cp | EmojiKey : cp;
        }

        static bool Glyph(Face fc, int cp, out G g)
        {
            if (fc.Glyphs.TryGetValue(cp, out g)) return true;
            if (Invisible(cp & (EmojiKey - 1))) { g = new G { Page = -1 }; fc.Glyphs[cp] = g; return true; }
            int gid;
            var font = Resolve(fc.F, cp, out gid);
            Color32[] colorPx = null;
            GlyphBitmap bm;
            if (gid != 0 && font.HasColor && font.ColorLayers(gid, layerTmp, colorTmp))
            {
                // 컬러 이모지: 색을 구워 넣고, 그릴 때 글자색을 안 곱해요
                var cb = GlyphRaster.RenderColor(font, gid, fc.Px, layerTmp, colorTmp);
                bm = new GlyphBitmap { W = cb.W, H = cb.H, Left = cb.Left, Top = cb.Top, Advance = cb.Advance, A = new byte[cb.W * cb.H] };
                colorPx = new Color32[cb.W * cb.H];
                for (int i = 0; i < colorPx.Length; i++)
                {
                    colorPx[i] = new Color32(cb.Rgba[i * 4], cb.Rgba[i * 4 + 1], cb.Rgba[i * 4 + 2], cb.Rgba[i * 4 + 3]);
                    bm.A[i] = cb.Rgba[i * 4 + 3];
                }
                if (fc.Grow > 0) { bm = GlyphRaster.Grow(bm, fc.Grow / 4f, fc.Ring); colorPx = null; }
                if (fc.Blur > 0) { bm = GlyphRaster.Blur(bm, fc.Blur / 2f); colorPx = null; } // 그림자는 모양만
            }
            else
            {
                bm = GlyphRaster.Render(font, gid, fc.Px, fc.Bold);
                if (fc.Grow > 0) bm = GlyphRaster.Grow(bm, fc.Grow / 4f, fc.Ring);
                if (fc.Blur > 0) bm = GlyphRaster.Blur(bm, fc.Blur / 2f); // CSS: blur 반지름 = 표준편차 × 2
            }
            g = new G { Adv = bm.Advance, W = bm.W, H = bm.H, Left = bm.Left, Top = bm.Top, Page = -1, Color = colorPx != null };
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
                    for (int c = 0; c < bm.W; c++) cols[dst + c] = colorPx != null ? colorPx[r * bm.W + c] : new Color32(255, 255, 255, bm.A[r * bm.W + c]);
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
        static Face Prepare(OutlineFont f, int px, bool bold, string text, int blur, int grow, bool ring)
        {
            px = Mathf.Clamp(px, 1, 400);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var fc = GetFace(f, px, bold, blur, grow, ring);
                bool ok = true;
                for (int i = 0; i < text.Length && ok;) { G g; ok = Glyph(fc, NextKey(text, ref i), out g); }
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
                int cp = NextKey(text, ref i);
                G g;
                if (fc.Glyphs.TryGetValue(cp, out g)) w += g.Adv;
                else if (!Invisible(cp & (EmojiKey - 1)))
                {
                    int gid;
                    var font = Resolve(f, cp, out gid);
                    bool color = gid != 0 && font.HasColor && font.ColorLayers(gid, layerTmp, colorTmp);
                    w += font.Advance(gid) * fc.Px / (float)font.UnitsPerEm + (bold && !color ? Math.Max(1, (int)Math.Round(fc.Px / 20f)) : 0);
                }
            }
            return new Vector2(Mathf.Ceil(w), Mathf.Ceil(fc.Asc + fc.Desc));
        }

        public struct Quad { public Texture2D Tex; public Rect Dst, Uv; public bool Colored; } // Colored: 컬러 이모지 (글자색을 곱하지 않아요)

        /// <summary>사각형 안에 정렬한 글리프 사각형들 (한 줄). 글자 상자도 알려줘요.</summary>
        public static bool Emit(Rect r, string text, OutlineFont f, int px, bool bold, TextAnchor align, List<Quad> outQuads, out Rect box, int blur = 0, int grow = 0, bool ring = false)
        {
            box = default(Rect);
            outQuads.Clear();
            if (f == null || string.IsNullOrEmpty(text)) return false;
            var fc = Prepare(f, px, bold, text, blur, grow, ring);
            if (fc == null) return false;
            float w = 0;
            for (int i = 0; i < text.Length;) { G g; fc.Glyphs.TryGetValue(NextKey(text, ref i), out g); w += g.Adv; }
            float lineH = fc.Asc + fc.Desc;
            int col = (int)align % 3, row = (int)align / 3;
            float x = col == 0 ? r.x : col == 1 ? r.x + (r.width - w) / 2 : r.xMax - w;
            float top = row == 0 ? r.y : row == 1 ? r.y + (r.height - lineH) / 2 : r.yMax - lineH;
            float baseline = Mathf.Round(top + fc.Asc);
            box = new Rect(x, top, w, lineH);
            float pen = x;
            for (int i = 0; i < text.Length;)
            {
                G g; fc.Glyphs.TryGetValue(NextKey(text, ref i), out g);
                if (g.Page >= 0 && g.W > 0 && g.Page < pages.Count)
                    outQuads.Add(new Quad
                    {
                        Colored = g.Color,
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
        public static void Draw(Rect r, string text, OutlineFont f, int px, bool bold, Color color, TextAnchor align, int blur = 0, int grow = 0, bool ring = false)
        {
            if (f == null || string.IsNullOrEmpty(text) || Event.current == null || Event.current.type != EventType.Repaint) return;
            Rect box;
            if (!Emit(r, text, f, px, bold, align, tmpQuads, out box, blur, grow, ring)) return;
            var save = GUI.color;
            var tinted = new Color(save.r * color.r, save.g * color.g, save.b * color.b, save.a * color.a);
            var plain = new Color(save.r, save.g, save.b, save.a * color.a);
            foreach (var q in tmpQuads) { GUI.color = q.Colored ? plain : tinted; GUI.DrawTextureWithTexCoords(q.Dst, q.Tex, q.Uv); }
            GUI.color = save;
        }

        /// <summary>이 글자가 있는 윈도우 글꼴 (없으면 null).</summary>
        public static OutlineFont FallbackFor(int cp)
        {
            LoadFallbacks();
            foreach (var fb in fallbacks) if (fb.GlyphIndex(cp) != 0) return fb;
            return null;
        }

        /// <summary>글꼴을 다시 불러올 때 (캐시 비우기).</summary>
        public static void Clear() { Reset(); }
    }
}
