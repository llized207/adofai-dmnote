// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;
using Canvas = DMNoteKeyViewer.Core.Canvas;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 편집 화면 그리기 도구. 좌표는 DM Note 창 스크린샷 기준 설계 px(905×490)이고,
    /// 화면 px = 원점 + 설계 px × K 로 바꿔 그려요.
    /// </summary>
    public static class Ui
    {
        public static float K = 1f;          // 설계 px → 화면 px
        public static float Ox, Oy;          // 지금 원점 (화면 px, 클립 안에서는 클립 기준)
        /// <summary>팝업이 떠 있을 때 다른 컨트롤 클릭을 막아요.</summary>
        public static bool Blocked;

        // DM Note 편집 화면 색 (스크린샷에서 뽑은 값)
        public static readonly Color TitleBg = Hex("#131315");
        public static readonly Color TitleText = Hex("#929294");
        public static readonly Color Line = Hex("#1f1f21");
        public static readonly Color CanvasBg = Hex("#1b1b1d");
        public static readonly Color Grid = Hex("#222224");
        public static readonly Color PanelBg = Hex("#19191a");
        public static readonly Color Card = Hex("#212122");
        public static readonly Color Pill = Hex("#2b2b2d");
        public static readonly Color PillHover = Hex("#333336");
        public static readonly Color TabSel = Hex("#303031");
        public static readonly Color TabSelBorder = Hex("#3b3b3e");
        public static readonly Color Accent = Hex("#8b5cf6");
        public static readonly Color ToggleOff = Hex("#3a3a3d");
        public static readonly Color Label = Hex("#d6d6da");
        public static readonly Color Value = Hex("#ececee");
        public static readonly Color Dim = Hex("#8d8d92");
        public static readonly Color BarBg = Hex("#131315");
        public static readonly Color Group = Hex("#1b1b1d");
        public static readonly Color ToolActive = Hex("#343436");
        public static readonly Color Icon = Hex("#d2d2d6");
        public static readonly Color MiniBg = Hex("#151517");
        public static readonly Color MiniView = Hex("#28213b");
        public static readonly Color MiniViewBorder = Hex("#6a4fd6");
        public static readonly Color Popup = Hex("#262628");
        public static readonly Color PopupBorder = Hex("#38383b");

        public static Color Hex(string h)
        {
            RGBA c = Css.ParseOr(h, RGBA.White);
            return new Color(c.R, c.G, c.B, c.A);
        }

        public static Rect R(float x, float y, float w, float h) { return new Rect(Ox + x * K, Oy + y * K, w * K, h * K); }

        // ── 둥근 칸 (9-slice 텍스처) ──
        struct BoxKey : IEquatable<BoxKey>
        {
            public Color32 Fill, Border; public int Radius, BorderW;
            public bool Equals(BoxKey o) { return Radius == o.Radius && BorderW == o.BorderW && Fill.r == o.Fill.r && Fill.g == o.Fill.g && Fill.b == o.Fill.b && Fill.a == o.Fill.a && Border.r == o.Border.r && Border.g == o.Border.g && Border.b == o.Border.b && Border.a == o.Border.a; }
            public override bool Equals(object o) { return o is BoxKey && Equals((BoxKey)o); }
            public override int GetHashCode()
            {
                unchecked { return ((Fill.r | Fill.g << 8 | Fill.b << 16 | Fill.a << 24) * 397) ^ (Border.r | Border.g << 8 | Border.b << 16 | Border.a << 24) ^ (Radius * 31 + BorderW * 7919); }
            }
        }
        // 매 프레임 문자열을 만들지 않게 구조체 키
        static readonly Dictionary<BoxKey, GUIStyle> boxStyles = new Dictionary<BoxKey, GUIStyle>();
        static readonly List<Texture2D> owned = new List<Texture2D>();

        static GUIStyle BoxStyle(Color fill, int radius, Color border, int borderW)
        {
            var key = new BoxKey { Fill = fill, Border = border, Radius = radius, BorderW = borderW };
            GUIStyle st;
            if (boxStyles.TryGetValue(key, out st)) return st;
            int size = radius * 2 + 4;
            var cv = new Canvas(size, size);
            var f = new PRGBA(fill.r * fill.a, fill.g * fill.a, fill.b * fill.a, fill.a);
            var b = new PRGBA(border.r * border.a, border.g * border.a, border.b * border.a, border.a);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Sdf.RoundRect(x + 0.5f, y + 0.5f, 0, 0, size, size, radius);
                    float cov = Sdf.Cov(d);
                    if (cov <= 0) continue;
                    cv.Over(x, y, f, cov);
                    if (borderW > 0)
                    {
                        float inner = Sdf.Cov(d + borderW);
                        cv.Over(x, y, b, Math.Max(0, cov - inner));
                    }
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.LoadRawTextureData(cv.ToRgba32(true));
            tex.Apply(false, true);
            owned.Add(tex);
            st = new GUIStyle();
            st.normal.background = tex;
            int bd = radius + 2;
            st.border = new RectOffset(bd, bd, bd, bd);
            boxStyles[key] = st;
            return st;
        }

        /// <summary>둥근 칸. radius·border는 설계 px.</summary>
        public static void Box(Rect r, Color fill, float radius = 0, Color? border = null, float borderW = 0)
        {
            if (Event.current.type != EventType.Repaint) return;
            int rad = Math.Max(0, Mathf.RoundToInt(radius * K));
            int bw = borderW > 0 ? Math.Max(1, Mathf.RoundToInt(borderW * K)) : 0;
            if (rad == 0 && bw == 0)
            {
                var c = GUI.color;
                GUI.color = fill;
                GUI.DrawTexture(r, White);
                GUI.color = c;
                return;
            }
            BoxStyle(fill, rad, border ?? Color.clear, bw).Draw(r, false, false, false, false);
        }

        // ── 네모 여러 개를 한 번에 (격자·미니맵처럼 수백 개일 때. IMGUI는 하나하나 따로 그려서 무거워요) ──
        static bool fillGl; static Vector2 fillAt; static Rect fillClip; static Texture2D fillTex;

        /// <summary>origin: 지금 클립의 왼쪽 위 (화면 좌표), clip: 이 안쪽만 (화면 좌표). EndFills까지 F로 그려요.</summary>
        public static void BeginFills(Vector2 origin, Rect clip, bool gl)
        {
            fillGl = gl && Event.current.type == EventType.Repaint && GlBatch.Begin();
            fillAt = origin; fillClip = clip; fillTex = White;
        }

        public static void F(Rect r, Color c)
        {
            if (!fillGl) { Fill(r, c); return; }
            float x0 = Math.Max(r.x + fillAt.x, fillClip.x), y0 = Math.Max(r.y + fillAt.y, fillClip.y), x1 = Math.Min(r.xMax + fillAt.x, fillClip.xMax), y1 = Math.Min(r.yMax + fillAt.y, fillClip.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            GlBatch.Quad(fillTex, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), new Rect(0, 0, 1, 1), c, c, c, c);
        }

        public static void EndFills() { if (fillGl) GlBatch.End(); fillGl = false; }

        static Texture2D white;
        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    white.LoadRawTextureData(new byte[] { 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255 });
                    white.Apply(false, true);
                }
                return white;
            }
        }

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        // ── 아이콘 ──
        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Canvas> iconCanvas = new Dictionary<string, Canvas>();

        /// <summary>다른 스레드에서: 아이콘 모양을 미리 그려 둬요 (편집 창 처음 열 때 멈춤 줄이기).</summary>
        public static void PrewarmIcons()
        {
            foreach (var n in Icons.Names)
            {
                lock (iconCanvas) if (iconCanvas.ContainsKey(n)) continue;
                var cv = Icons.Render(n, 64);
                lock (iconCanvas) iconCanvas[n] = cv;
            }
        }

        public static void IconAt(Rect r, string name, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D tex;
            if (!icons.TryGetValue(name, out tex))
            {
                Canvas cv;
                lock (iconCanvas) iconCanvas.TryGetValue(name, out cv);
                if (cv == null) cv = Icons.Render(name, 64);
                tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.LoadRawTextureData(cv.ToRgba32(true));
                tex.Apply(false, true);
                icons[name] = tex;
                owned.Add(tex);
            }
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, tex);
            GUI.color = old;
        }

        // ── 글자 ──
        static readonly Dictionary<int, GUIStyle> textStyles = new Dictionary<int, GUIStyle>();

        static Font uiFont; static bool uiFontTried; static int fontLang = -1;
        /// <summary>
        /// 편집창 글꼴: 영문은 Arial 그대로, 한글은 맑은 고딕으로 확실히 이어 줘요.
        /// (유니티 기본 글꼴의 자동 대체가 굵게/작은 크기에서 한글을 비워 버리는 경우가 있어요)
        /// </summary>
        public static Font UiFont
        {
            get
            {
                if (fontLang != Loc.Lang)
                {
                    // 언어가 바뀌면 글꼴과 글자 스타일을 새로 만들어요 (언어마다 먼저 이어 줄 글꼴이 달라요)
                    fontLang = Loc.Lang; uiFontTried = false; uiFont = null;
                    textStyles.Clear(); fontText = null;
                }
                if (!uiFontTried)
                {
                    uiFontTried = true;
                    try { uiFont = Font.CreateDynamicFontFromOSFont(FontNames(Loc.Lang), 16); }
                    catch (Exception) { uiFont = null; }
                }
                return uiFont;
            }
        }

        /// <summary>영문은 Arial, 그다음 그 언어 글꼴을 먼저 (같은 한자라도 나라마다 모양이 달라서).</summary>
        static string[] FontNames(int lang)
        {
            switch (lang)
            {
                case Loc.Zh: return new[] { "Arial", "Microsoft YaHei", "Microsoft JhengHei", "PingFang SC", "Noto Sans CJK SC", "Malgun Gothic", "Yu Gothic" };
                case Loc.Ja: return new[] { "Arial", "Yu Gothic", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP", "Malgun Gothic", "Microsoft YaHei" };
                default: return new[] { "Arial", "Malgun Gothic", "맑은 고딕", "Gulim", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Microsoft YaHei", "Yu Gothic" };
            }
        }

        /// <summary>
        /// 굵게는 영문·숫자에만 써요. 유니티가 OS 글꼴을 굵게 만들 때 한글·한자·가나 글자가 통째로 비는 경우가 있어서
        /// (버튼 글자가 안 보이던 원인), 그런 글자가 섞이면 보통 굵기로 그려요.
        /// </summary>
        static bool IsLatin(string s)
        {
            for (int i = 0; i < s.Length; i++) if (s[i] > 0x24F && s[i] != '·' && s[i] != '…' && s[i] != '°') return false;
            return true;
        }

        /// <summary>글꼴 캐시가 오래됐는지 (언어가 바뀌면 달라져요).</summary>
        public static int FontVersion { get { var f = UiFont; return Loc.Version; } }

        public static GUIStyle TextStyle(float size, bool bold, TextAnchor align)
        {
            var uf = UiFont; // 언어가 바뀌었으면 여기서 캐시가 비워져요
            int px = Math.Max(1, Mathf.RoundToInt(size * K));
            int key = px * 32 + (bold ? 16 : 0) + (int)align; // 문자열 키를 매번 만들지 않게
            GUIStyle st;
            if (!textStyles.TryGetValue(key, out st))
            {
                st = new GUIStyle(GUI.skin.label);
                if (UiFont != null) st.font = UiFont;
                st.fontSize = px;
                st.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                st.alignment = align;
                st.wordWrap = false;
                st.clipping = TextClipping.Overflow;
                st.padding = new RectOffset(0, 0, 0, 0);
                st.margin = new RectOffset(0, 0, 0, 0);
                st.richText = false;
                textStyles[key] = st;
            }
            return st;
        }

        public static void Text(Rect r, string text, float size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            text = Loc.T(text);
            var st = TextStyle(size, bold && IsLatin(text), align);
            st.normal.textColor = color;
            GUI.Label(r, text, st);
        }

        struct FitKey : IEquatable<FitKey>
        {
            public string Text; public int Px, Width; public bool Bold;
            public bool Equals(FitKey o) { return Px == o.Px && Width == o.Width && Bold == o.Bold && Text == o.Text; }
            public override bool Equals(object o) { return o is FitKey && Equals((FitKey)o); }
            public override int GetHashCode() { unchecked { return Text.GetHashCode() * 31 + Px * 7919 + Width * 17 + (Bold ? 1 : 0); } }
        }
        static readonly Dictionary<FitKey, string> fits = new Dictionary<FitKey, string>(); static int fitLang = -1;

        /// <summary>너비(설계 px)에 들어가게 줄인 글자. 길면 끝을 …로 바꿔요.</summary>
        public static string Fit(string text, float size, bool bold, float width)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = Loc.T(text);
            var st = TextStyle(size, bold && IsLatin(text), TextAnchor.MiddleLeft);
            if (fitLang != Loc.Lang || fits.Count > 600) { fits.Clear(); fitLang = Loc.Lang; }
            var key = new FitKey { Text = text, Px = st.fontSize, Width = Mathf.RoundToInt(width * K), Bold = bold };
            string r;
            if (fits.TryGetValue(key, out r)) return r;
            r = TextCut.Fit(text, width * K + 0.5f, x => st.CalcSize(new GUIContent(x)).x);
            fits[key] = r;
            return r;
        }

        /// <summary>단추 글자: 넘치면 먼저 글자를 조금 작게 (min까지), 그래도 길면 …로.</summary>
        public static void TextShrink(Rect r, string text, float size, float min, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            float w = TextWidth(text, size, bold), room = r.width / K;
            if (w > room && w > 0) size = Mathf.Max(min, size * room / w);
            TextFit(r, text, size, color, align, bold);
        }

        /// <summary>칸보다 길면 …로 줄여서 써요 (이름처럼 얼마나 길지 모르는 글자).</summary>
        public static void TextFit(Rect r, string text, float size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            Text(r, Fit(text, size, bold, r.width / K), size, color, align, bold);
        }

        static GUIStyle fontText;

        /// <summary>글꼴을 지정해서 쓰기 (null이면 기본 글꼴).</summary>
        public static void TextFont(Rect r, string text, float size, Color color, Font font, bool bold, TextAnchor align = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            if (fontText == null)
            {
                fontText = new GUIStyle(GUI.skin.label);
                fontText.wordWrap = false;
                fontText.clipping = TextClipping.Clip;
                fontText.padding = new RectOffset(0, 0, 0, 0);
                fontText.margin = new RectOffset(0, 0, 0, 0);
                fontText.richText = false;
            }
            fontText.font = font ?? UiFont;
            fontText.fontSize = Math.Max(1, Mathf.RoundToInt(size * K));
            fontText.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            fontText.alignment = align;
            fontText.normal.textColor = color;
            GUI.Label(r, text, fontText);
        }

        public static void TextOutline(Rect r, string text, float size, Color color, OutlineFont font, TextAnchor align = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text) || font == null) return;
            FileText.Draw(r, text, font, Math.Max(1, Mathf.RoundToInt(size * K)), false, color, align);
        }

        static readonly Dictionary<FitKey, float> widths = new Dictionary<FitKey, float>(); static int widthLang = -1;

        public static float TextWidth(string text, float size, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            text = Loc.T(text);
            var st = TextStyle(size, bold && IsLatin(text), TextAnchor.MiddleLeft);
            // 글자 너비 재기는 비싸서 한 번 잰 건 기억해요
            if (widthLang != Loc.Lang || widths.Count > 3000) { widths.Clear(); widthLang = Loc.Lang; }
            var key = new FitKey { Text = text, Px = st.fontSize, Width = -1, Bold = st.fontStyle == FontStyle.Bold };
            float w;
            if (!widths.TryGetValue(key, out w)) widths[key] = w = st.CalcSize(new GUIContent(text)).x;
            return w / K;
        }

        // ── 입력 ──
        public static Vector2 Mouse { get { return Event.current.mousePosition; } }
        public static bool Hover(Rect r) { return r.Contains(Event.current.mousePosition); }

        /// <summary>왼쪽 클릭 (눌렀을 때). 이벤트를 써 버려요.</summary>
        public static bool Click(Rect r)
        {
            var e = Event.current;
            if (Blocked) return false;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { e.Use(); return true; }
            return false;
        }

        public static void Toggle(Rect r, bool on)
        {
            Box(r, on ? Accent : ToggleOff, r.height / K / 2f);
            float d = r.height - 4 * K * 0.75f;
            float x = on ? r.xMax - d - 2 * K * 0.75f : r.x + 2 * K * 0.75f;
            Box(new Rect(x, r.y + (r.height - d) / 2f, d, d), Color.white, d / K / 2f);
        }

        public static void Release()
        {
            foreach (var t in owned) if (t != null) UnityEngine.Object.Destroy(t);
            owned.Clear();
            boxStyles.Clear();
            icons.Clear();
            textStyles.Clear();
            fontText = null;
            if (white != null) { UnityEngine.Object.Destroy(white); white = null; }
        }
    }
}
