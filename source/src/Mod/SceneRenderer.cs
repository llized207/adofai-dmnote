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
    /// 장면 그리기 명령을 IMGUI로 그려요. 오버레이와 편집 화면 캔버스가 같이 써요.
    /// 화면 좌표 = (baseX, baseY) + 원래 px × s. GUI.BeginClip 안에서도 맞게
    /// GUIUtility.RotateAroundPivot / ScaleAroundPivot 만 써요.
    /// </summary>
    public sealed class SceneRenderer
    {
        GUIStyle textStyle;
        OutlineFont outline;   // 파일 글꼴이면 직접 그려요
        bool outlineBold;
        struct MKey : IEquatable<MKey>
        {
            public string Text, Font; public float Size; public bool Bold;
            public bool Equals(MKey o) { return Size == o.Size && Bold == o.Bold && string.Equals(Text, o.Text) && string.Equals(Font, o.Font); }
            public override bool Equals(object o) { return o is MKey && Equals((MKey)o); }
            public override int GetHashCode()
            {
                unchecked { return ((Text != null ? Text.GetHashCode() : 0) * 397) ^ (Font != null ? Font.GetHashCode() : 0) ^ Size.GetHashCode() * 31 ^ (Bold ? 1 : 0); }
            }
        }
        readonly Dictionary<MKey, float[]> measureCache = new Dictionary<MKey, float[]>();
        float measureScale = -1;
        Func<string, float, bool, string, float[]> measureFn;
        int fontVersion = -1;
        readonly List<DrawCmd> cmds = new List<DrawCmd>();
        /// <summary>게임 화면용: 같은 텍스처를 모아 한 번에 그려요 (편집 창은 잘라내기 때문에 IMGUI 그대로).</summary>
        public bool UseGL;
        static GUIStyle camStyle; static int camStyleVer = -1;
        public int LastDrawCalls;
        readonly List<FileText.Quad> quads = new List<FileText.Quad>();

        static Vector2 RotP(Vector2 p, Vector2 pv, float cs, float sn)
        {
            float dx = p.x - pv.x, dy = p.y - pv.y;
            return new Vector2(pv.x + dx * cs - dy * sn, pv.y + dx * sn + dy * cs);
        }

        /// <summary>GL로 사각형 하나 (회전·배율 반영).</summary>
        static void GlRect(Texture tex, Rect r, Rect uv, Color c, bool rot, Vector2 pv, float cs, float sn, float scale, Vector2 sc)
        {
            GlRect(tex, r, uv, c, c, rot, pv, cs, sn, scale, sc);
        }

        /// <summary>ct: 위쪽 색, cb: 아래쪽 색.</summary>
        static void GlRect(Texture tex, Rect r, Rect uv, Color c, Color cb, bool rot, Vector2 pv, float cs, float sn, float scale, Vector2 sc)
        {
            Vector2 tl = new Vector2(r.xMin, r.yMin), tr = new Vector2(r.xMax, r.yMin), br = new Vector2(r.xMax, r.yMax), bl = new Vector2(r.xMin, r.yMax);
            if (scale != 1f)
            {
                tl = sc + (tl - sc) * scale; tr = sc + (tr - sc) * scale; br = sc + (br - sc) * scale; bl = sc + (bl - sc) * scale;
            }
            if (rot) { tl = RotP(tl, pv, cs, sn); tr = RotP(tr, pv, cs, sn); br = RotP(br, pv, cs, sn); bl = RotP(bl, pv, cs, sn); }
            GlBatch.Quad(tex, tl, tr, br, bl, uv, c, c, cb, cb);
        }

        static Color RampAt(NoteRamp r, float f, float s, float opacity) { var c = r.At(f, s); return new Color(c.R, c.G, c.B, c.A * opacity); }

        /// <summary>파일 글꼴 글자를 GL로 (그라데이션은 꼭짓점 색으로).</summary>
        void GlText(Rect rect, ref DrawCmd c, float opacity, bool rot, Vector2 pv, float cs, float sn)
        {
            Rect box;
            if (!FileText.Emit(rect, c.Text, outline, textStyle.fontSize, outlineBold, TextAnchor.MiddleCenter, quads, out box)) return;
            GlGlyphs(rect, box, c.TextGrad, c.Tint, c.TextScale, opacity, rot, pv, cs, sn);
        }

        /// <summary>글자 테두리 (GL): 넓힌 글리프를 글자 밑에.</summary>
        void GlLine(Rect rect, ref DrawCmd c, float s, float opacity, bool rot, Vector2 pv, float cs, float sn)
        {
            Rect box;
            if (!FileText.Emit(rect, c.Text, outline, textStyle.fontSize, outlineBold, TextAnchor.MiddleCenter, quads, out box, 0, LineQ(ref c, s), SeeThrough(ref c))) return;
            GlGlyphs(rect, box, c.Line.Gradient, c.Line.Color, c.TextScale, opacity, rot, pv, cs, sn);
        }

        /// <summary>테두리 두께 (1/4 px 단위). 없으면 0.</summary>
        static int LineQ(ref DrawCmd c, float s) { return c.Line == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(c.Line.Width * s * 4)); }

        /// <summary>글자가 반투명이면 테두리 속을 비워요 (안 그러면 글자 색에 테두리 색이 섞여 보여요).</summary>
        static bool SeeThrough(ref DrawCmd c)
        {
            if (c.TextGrad == null) return c.Tint.A < 0.995f;
            foreach (var st in c.TextGrad.Stops) if (st.Color.A < 0.995f) return true;
            return false;
        }

        void GlGlyphs(Rect rect, Rect box, DMNoteKeyViewer.Core.Gradient g, RGBA color, float textScale, float opacity, bool rot, Vector2 pv, float cs, float sn)
        {
            float scale = textScale > 0 && Math.Abs(textScale - 1f) > 1e-3f ? textScale : 1f;
            var sc = rect.center;
            var tint = new Color(color.R, color.G, color.B, color.A * opacity);
            var plain = new Color(1, 1, 1, tint.a);
            foreach (var q in quads)
            {
                if (q.Colored) { GlRect(q.Tex, q.Dst, q.Uv, plain, rot, pv, cs, sn, scale, sc); continue; } // 컬러 이모지
                if (g == null) { GlRect(q.Tex, q.Dst, q.Uv, tint, rot, pv, cs, sn, scale, sc); continue; }
                // 글리프를 4조각으로 나눠 조각 끝마다 그 자리 색
                const int N = 4;
                for (int i = 0; i < N; i++)
                {
                    float t0 = i / (float)N;
                    var d = new Rect(q.Dst.x + q.Dst.width * t0, q.Dst.y, q.Dst.width / N, q.Dst.height);
                    var uv = new Rect(q.Uv.x + q.Uv.width * t0, q.Uv.y, q.Uv.width / N, q.Uv.height);
                    Color ctl = GradAt(g, box, d.xMin, d.yMin, opacity), ctr = GradAt(g, box, d.xMax, d.yMin, opacity);
                    Color cbr = GradAt(g, box, d.xMax, d.yMax, opacity), cbl = GradAt(g, box, d.xMin, d.yMax, opacity);
                    Vector2 tl = new Vector2(d.xMin, d.yMin), tr = new Vector2(d.xMax, d.yMin), br = new Vector2(d.xMax, d.yMax), bl = new Vector2(d.xMin, d.yMax);
                    if (scale != 1f) { tl = sc + (tl - sc) * scale; tr = sc + (tr - sc) * scale; br = sc + (br - sc) * scale; bl = sc + (bl - sc) * scale; }
                    if (rot) { tl = RotP(tl, pv, cs, sn); tr = RotP(tr, pv, cs, sn); br = RotP(br, pv, cs, sn); bl = RotP(bl, pv, cs, sn); }
                    GlBatch.Quad(q.Tex, tl, tr, br, bl, uv, ctl, ctr, cbr, cbl);
                }
            }
        }

        /// <summary>글자 그림자 (GL): 흐린 글리프를 옮겨서.</summary>
        void GlShadow(Rect rect, ref DrawCmd c, float s, float opacity, bool rot, Vector2 pv, float cs, float sn)
        {
            var sh = c.Shadow;
            var r2 = new Rect(rect.x + sh.OffsetX * s, rect.y + sh.OffsetY * s, rect.width, rect.height);
            Rect box;
            if (!FileText.Emit(r2, c.Text, outline, textStyle.fontSize, outlineBold, TextAnchor.MiddleCenter, quads, out box, Mathf.RoundToInt(sh.Blur * s), LineQ(ref c, s))) return;
            float scale = c.TextScale > 0 && Math.Abs(c.TextScale - 1f) > 1e-3f ? c.TextScale : 1f;
            var col = new Color(sh.Color.R, sh.Color.G, sh.Color.B, sh.Color.A * opacity);
            foreach (var q in quads) GlRect(q.Tex, q.Dst, q.Uv, col, rot, pv, cs, sn, scale, rect.center);
        }

        /// <summary>글자 그림자 (IMGUI): 파일 글꼴은 흐린 글리프, OS 글꼴은 여러 번 겹쳐 그려 흐림 흉내.</summary>
        void ImguiShadow(Rect rect, ref DrawCmd c, float s)
        {
            var sh = c.Shadow;
            var r2 = new Rect(rect.x + sh.OffsetX * s, rect.y + sh.OffsetY * s, rect.width, rect.height);
            var col = new Color(sh.Color.R, sh.Color.G, sh.Color.B, sh.Color.A);
            int blur = Mathf.RoundToInt(sh.Blur * s);
            if (outline != null) { FileText.Draw(r2, c.Text, outline, textStyle.fontSize, outlineBold, col, TextAnchor.MiddleCenter, blur, LineQ(ref c, s)); return; }
            var save = textStyle.normal.textColor;
            if (blur <= 1) { textStyle.normal.textColor = col; GUI.Label(r2, c.Text, textStyle); }
            else
            {
                float rr = blur * 0.5f;
                textStyle.normal.textColor = new Color(col.r, col.g, col.b, col.a * 0.22f);
                GUI.Label(r2, c.Text, textStyle);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    GUI.Label(new Rect(r2.x + Mathf.Cos(a) * rr, r2.y + Mathf.Sin(a) * rr, r2.width, r2.height), c.Text, textStyle);
                }
            }
            textStyle.normal.textColor = save;
        }

        /// <summary>글자 테두리 (IMGUI). 직접 그릴 수 없는 글꼴이면 둘레에 여러 번 겹쳐 흉내 내요.</summary>
        void ImguiLine(Rect rect, ref DrawCmd c, float s)
        {
            var l = c.Line; var col = new Color(l.Color.R, l.Color.G, l.Color.B, l.Color.A);
            if (outline != null) { FileText.Draw(rect, c.Text, outline, textStyle.fontSize, outlineBold, col, TextAnchor.MiddleCenter, 0, LineQ(ref c, s), SeeThrough(ref c)); return; }
            var save = textStyle.normal.textColor; textStyle.normal.textColor = col;
            foreach (var o in RingAt(l.Width * s)) GUI.Label(new Rect(rect.x + o.x, rect.y + o.y, rect.width, rect.height), c.Text, textStyle);
            textStyle.normal.textColor = save;
        }

        static readonly List<Vector2> ringTmp = new List<Vector2>();
        /// <summary>반지름 r 안을 빈틈없이 채울 만큼의 자리들.</summary>
        static List<Vector2> RingAt(float r)
        {
            ringTmp.Clear();
            for (float q = r; q > 0.3f; q -= 2f)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(q * 4), 8, 24);
                for (int i = 0; i < n; i++) { float a = i * 2 * Mathf.PI / n; ringTmp.Add(new Vector2(Mathf.Cos(a) * q, Mathf.Sin(a) * q)); }
            }
            return ringTmp;
        }

        static Color GradAt(DMNoteKeyViewer.Core.Gradient g, Rect box, float x, float y, float opacity)
        {
            var p = g.At(Mathf.Clamp(x - box.x, 0, box.width), Mathf.Clamp(y - box.y, 0, box.height), box.width, box.height);
            if (p.A <= 0.0001f) return new Color(0, 0, 0, 0);
            return new Color(p.R / p.A, p.G / p.A, p.B / p.A, p.A * opacity);
        }

        void EnsureStyle()
        {
            if (textStyle != null) return;
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.wordWrap = false;
            textStyle.clipping = TextClipping.Overflow;
            textStyle.richText = false;
            textStyle.padding = new RectOffset(0, 0, 0, 0);
            textStyle.margin = new RectOffset(0, 0, 0, 0);
        }

        /// <summary>글꼴·굵기를 글자 스타일에 맞춰요. 굵은 파일을 골랐으면 가짜 굵게를 안 씌워요.</summary>
        void SetFont(string family, int weight, bool bold, bool italic, bool line = false)
        {
            bool realBold;
            var f = FontLib.Get(family, weight > 0 ? weight : (bold ? 700 : 400), out realBold, out outline);
            if (line && outline == null)
            {
                bool rb; var o = FontLib.ForLine(family, weight > 0 ? weight : (bold ? 700 : 400), out rb);
                if (o != null) { outline = o; realBold = rb; }
            }
            textStyle.font = f;
            bool b = bold && !realBold;
            outlineBold = b;
            textStyle.fontStyle = b ? (italic ? FontStyle.BoldAndItalic : FontStyle.Bold) : (italic ? FontStyle.Italic : FontStyle.Normal);
        }

        /// <summary>
        /// 글자 그라데이션 (CSS background-clip: text): 글자 상자를 그라데이션 방향으로 얇게 나눠
        /// 띠마다 그 위치 색으로 같은 글자를 잘라 그려요. 회전된 키는 대표 색으로.
        /// </summary>
        void Label(Rect rect, string text)
        {
            if (outline != null) FileText.Draw(rect, text, outline, textStyle.fontSize, outlineBold, textStyle.normal.textColor, TextAnchor.MiddleCenter);
            else GUI.Label(rect, text, textStyle);
        }

        Vector2 CalcSize(string text)
        {
            if (outline != null) return FileText.Measure(outline, textStyle.fontSize, outlineBold, text);
            return textStyle.CalcSize(new GUIContent(text));
        }

        readonly GradText.Ctx gradCtx = new GradText.Ctx();

        /// <summary>회전한 키의 글자 그라데이션: GL로 직접 (GUI 잘라 그리기는 회전과 같이 못 써요). 못 그리면 false.</summary>
        bool RotatedGradient(Rect rect, ref DrawCmd c, float s, float opacity, float baseX, float baseY, bool gl)
        {
            if (Event.current.type != EventType.Repaint) return true; // 그리기 때만
            if (!gl && !GlBatch.Begin()) return false;
            var x = gradCtx;
            float rad = c.Rotation * Mathf.Deg2Rad;
            x.Cos = Mathf.Cos(rad); x.Sin = Mathf.Sin(rad);
            x.Pivot = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
            x.Scale = c.TextScale > 0 && Math.Abs(c.TextScale - 1f) > 1e-3f ? c.TextScale : 1f;
            x.ScaleCenter = rect.center;
            x.Offset = ScreenOffset; x.Clip = ScreenClip;
            x.Grad = c.TextGrad; x.Opacity = opacity;
            bool ok;
            try
            {
                if (outline != null)
                {
                    Rect box;
                    ok = FileText.Emit(rect, c.Text, outline, textStyle.fontSize, outlineBold, TextAnchor.MiddleCenter, quads, out box);
                    if (ok) { x.Box = box; GradText.DrawFile(x, quads); }
                }
                else ok = GradText.DrawOs(x, textStyle.font ?? GUI.skin.font, c.Text, textStyle.fontSize, textStyle.fontStyle, rect);
            }
            finally { if (gl) GlBatch.Break(); else GlBatch.End(); }
            return ok;
        }

        void GradientLabel(Rect rect, ref DrawCmd c)
        {
            Vector2 sz = CalcSize(c.Text);
            // 글자 상자 (가운데 정렬)
            var box = new Rect(rect.x + (rect.width - sz.x) / 2, rect.y + (rect.height - sz.y) / 2, sz.x, sz.y);
            var g = c.TextGrad;
            double rad = g.Angle * Math.PI / 180.0;
            bool vertStrips = Math.Abs(Math.Sin(rad)) >= Math.Abs(Math.Cos(rad)); // 가로로 변하면 세로 띠
            const int N = 18;
            for (int i = 0; i < N; i++)
            {
                Rect clip;
                float t0 = (float)i / N, t1 = (float)(i + 1) / N;
                if (vertStrips) clip = new Rect(Mathf.Floor(box.x + box.width * t0), box.y - 2, Mathf.Ceil(box.width / N) + 1, box.height + 4);
                else clip = new Rect(box.x - 2, Mathf.Floor(box.y + box.height * t0), box.width + 4, Mathf.Ceil(box.height / N) + 1);
                float sx = vertStrips ? box.width * (t0 + t1) / 2 : box.width / 2;
                float sy = vertStrips ? box.height / 2 : box.height * (t0 + t1) / 2;
                var p = g.At(sx, sy, box.width, box.height);
                if (p.A <= 0.001f) continue;
                textStyle.normal.textColor = new Color(p.R / p.A, p.G / p.A, p.B / p.A, p.A);
                GUI.BeginClip(clip);
                Label(new Rect(rect.x - clip.x, rect.y - clip.y, rect.width, rect.height), c.Text);
                GUI.EndClip();
            }
        }

        float[] Measure(string text, float size, bool bold, string font)
        {
            var key = new MKey { Text = text, Size = size, Bold = bold, Font = font };
            float[] r;
            if (measureCache.TryGetValue(key, out r)) return r;
            float s = measureScale;
            textStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * s));
            SetFont(font, 0, bold, false);
            Vector2 v = CalcSize(text);
            r = new[] { v.x / s, v.y / s };
            if (measureCache.Count > 512) measureCache.Clear();
            measureCache[key] = r;
            return r;
        }

        /// <summary>그리기 텍스처: 구운 이미지 또는 캠 영상.</summary>
        /// <summary>편집 창 캔버스용이면 true (캠은 초당 10장 사본).</summary>
        public bool EditorView;
        /// <summary>GL로 그리는 캠용: 클립 안 좌표 → 화면 좌표 (편집 창 캔버스), 잘라낼 화면 사각형.</summary>
        public Vector2 ScreenOffset;
        public Rect ScreenClip = new Rect(0, 0, 100000, 100000);

        float camZoom = 1; // 구운 크기보다 몇 배로 그리는지 (편집 창 확대: 모니터 화면을 그만큼 또렷하게)

        Texture TexOf(object o)
        {
            var h = o as TexHandle;
            if (h != null) return h.Tex;
            var cr = o as CamRef;
            return cr != null ? CamManager.Get(cr, EditorView, camZoom) : null;
        }

        /// <summary>캠: 영상 비율을 지키고 상자를 꽉 채워요 (남는 쪽을 가운데 기준으로 잘라요, 늘리지 않음).</summary>
        static Rect CoverUV(Rect uv, Texture t, float bw, float bh)
        {
            if (t == null || bw <= 0 || bh <= 0) return uv;
            float rw = Mathf.Abs(uv.width) * t.width, rh = Mathf.Abs(uv.height) * t.height;
            if (rw <= 0 || rh <= 0) return uv;
            float ra = rw / rh, ba = bw / bh;
            if (ra > ba) { float nw = uv.width * ba / ra; uv.x += (uv.width - nw) / 2; uv.width = nw; }
            else if (ra < ba) { float nh = uv.height * ra / ba; uv.y += (uv.height - nh) / 2; uv.height = nh; }
            return uv;
        }

        static bool CamOf(object extra, out Scene.CamVis cv, out int part)
        {
            var p = extra as Scene.CamPart;
            if (p != null) { cv = p.Cam; part = p.Part; return true; }
            cv = extra as Scene.CamVis; part = 0;
            return cv != null;
        }

        static Vector2 Aff(ref DrawCmd c, float u, float v, float bx, float by, float s)
        {
            return new Vector2(bx + (c.A * u + c.B * v + c.E) * s, by + (c.C * u + c.D * v + c.F) * s);
        }

        /// <summary>삼각형 묶음 (그래프). 좌표는 cmd 상자 안 원래 px.</summary>
        static void GlMesh(Texture white, TriMesh m, ref DrawCmd c, float baseX, float baseY, float s, float opacity)
        {
            bool rot = c.Rotation != 0;
            float rad = c.Rotation * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            var pv = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
            var uv = new Vector2(0.5f, 0.5f);
            var P = m.Pos; var C = m.Col;
            for (int i = 0; i + 2 < m.Count; i += 3)
            {
                var a = new Vector2(baseX + (c.X + P[2 * i]) * s, baseY + (c.Y + P[2 * i + 1]) * s);
                var b = new Vector2(baseX + (c.X + P[2 * i + 2]) * s, baseY + (c.Y + P[2 * i + 3]) * s);
                var d = new Vector2(baseX + (c.X + P[2 * i + 4]) * s, baseY + (c.Y + P[2 * i + 5]) * s);
                if (rot) { a = RotP(a, pv, cs, sn); b = RotP(b, pv, cs, sn); d = RotP(d, pv, cs, sn); }
                RGBA ca = C[i], cb = C[i + 1], cd = C[i + 2];
                GlBatch.Tri(white, a, b, d, uv, uv, uv,
                    new Color(ca.R, ca.G, ca.B, ca.A * opacity), new Color(cb.R, cb.G, cb.B, cb.A * opacity), new Color(cd.R, cd.G, cd.B, cd.A * opacity));
            }
        }

        /// <summary>노트 이미지: 텍스처를 입힌 사각형 묶음.</summary>
        static void GlQuads(Texture tex, QuadMesh m, ref DrawCmd c, float baseX, float baseY, float s, float opacity)
        {
            float x0 = baseX + c.X * s, y0 = baseY + c.Y * s, kx = s;
            bool rot = c.Rotation != 0;
            if (!rot && m.Right > m.Left)
            {
                // 양옆을 화면 픽셀에 맞춰요 (막대는 노트 막대와 같은 자리, 그림은 가장 또렷하게)
                float l = x0 + m.Left * s, r = x0 + m.Right * s;
                float pl = m.Cover ? Mathf.Floor(l + 0.01f) : Mathf.Round(l), pr = m.Cover ? Mathf.Ceil(r - 0.01f) : pl + Mathf.Round(r - l);
                if (pr <= pl) pr = pl + 1;
                kx = (pr - pl) / (m.Right - m.Left); x0 = pl - m.Left * kx;
            }
            float rad = c.Rotation * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            var pv = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
            var col = new Color(c.Tint.R, c.Tint.G, c.Tint.B, 1); float op = c.Tint.A * opacity;
            float[] X = m.X, Y = m.Y, U = m.U, V = m.V, A = m.A;
            for (int i = 0; i + 3 < m.Count; i += 4)
            {
                Vector2 a = new Vector2(x0 + X[i] * kx, y0 + Y[i] * s), b = new Vector2(x0 + X[i + 1] * kx, y0 + Y[i + 1] * s);
                Vector2 d = new Vector2(x0 + X[i + 2] * kx, y0 + Y[i + 2] * s), f = new Vector2(x0 + X[i + 3] * kx, y0 + Y[i + 3] * s);
                if (rot) { a = RotP(a, pv, cs, sn); b = RotP(b, pv, cs, sn); d = RotP(d, pv, cs, sn); f = RotP(f, pv, cs, sn); }
                Color ca = col, cb = col, cd = col, cf = col;
                ca.a = A[i] * op; cb.a = A[i + 1] * op; cd.a = A[i + 2] * op; cf.a = A[i + 3] * op;
                GlBatch.Quad(tex, a, b, d, f, new Vector2(U[i], V[i]), new Vector2(U[i + 1], V[i + 1]), new Vector2(U[i + 2], V[i + 2]), new Vector2(U[i + 3], V[i + 3]), ca, cb, cd, cf);
            }
        }

        Rect crisp;

        /// <summary>돌아가지도 커지지도 않은 그림이고 화면에서의 크기가 텍스처와 같으면 (1px 안쪽), 화면 픽셀에 딱 맞춘 자리.</summary>
        static bool CrispRect(ref DrawCmd c, Texture tx, float baseX, float baseY, float s, out Rect r)
        {
            r = default(Rect); float x, y, w, h;
            if (c.Affine)
            {
                if (Mathf.Abs(c.B) > 1e-4f || Mathf.Abs(c.C) > 1e-4f || c.A <= 0 || c.D <= 0) return false;
                x = c.A * c.X + c.E; y = c.D * c.Y + c.F; w = c.A * c.W; h = c.D * c.H;
            }
            else { if (c.Rotation != 0) return false; x = c.X; y = c.Y; w = c.W; h = c.H; }
            if (Mathf.Abs(w * s - tx.width) >= 1 || Mathf.Abs(h * s - tx.height) >= 1) return false;
            r = new Rect(Mathf.Round(baseX + x * s), Mathf.Round(baseY + y * s), tx.width, tx.height);
            return true;
        }

        /// <summary>GL로 그릴 수 있으면 그리고 true.</summary>
        bool GlDraw(ref DrawCmd c, float baseX, float baseY, float s, float opacity)
        {
            if (c.Kind == CmdKind.Texture)
            {
                var tx = TexOf(c.Tex);
                if (tx == null) return true;
                var col = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A * opacity);
                var uv = new Rect(c.U, c.V, c.UW, c.VH);
                if (c.Crisp && CrispRect(ref c, tx, baseX, baseY, s, out crisp)) { GlRect(tx, crisp, uv, col, col, false, Vector2.zero, 1, 0, 1f, Vector2.zero); return true; }
                if (c.Affine)
                {
                    GlBatch.Quad(tx, Aff(ref c, c.X, c.Y, baseX, baseY, s), Aff(ref c, c.X + c.W, c.Y, baseX, baseY, s), Aff(ref c, c.X + c.W, c.Y + c.H, baseX, baseY, s), Aff(ref c, c.X, c.Y + c.H, baseX, baseY, s), uv, col, col, col, col);
                    return true;
                }
                var rect = new Rect(baseX + c.X * s, baseY + c.Y * s, c.W * s, c.H * s);
                if (c.Snap && c.Rotation == 0)
                {
                    float x0, x1; TrackLayout.Pixels(baseX, s, c.X, c.W, c.HasNext, c.NextX, c.Gap, out x0, out x1);
                    rect.x = x0; rect.width = x1 - x0;
                }
                var qm = c.Extra as QuadMesh;
                if (qm != null) { GlQuads(tx, qm, ref c, baseX, baseY, s, opacity); return true; }
                var mesh = c.Extra as TriMesh;
                if (mesh != null) { GlMesh(tx, mesh, ref c, baseX, baseY, s, opacity); return true; }
                Scene.CamVis camv; int camPart;
                if (c.Tex is CamRef && CamOf(c.Extra, out camv, out camPart))
                {
                    uv = CoverUV(uv, tx, c.W, c.H);
                    CamDraw.Draw(tx, new Rect(rect.x + ScreenOffset.x, rect.y + ScreenOffset.y, rect.width, rect.height), c.Rotation, s, uv, camv, opacity, ScreenClip, camPart);
                    return true;
                }
                bool rot = c.Rotation != 0;
                float rad = c.Rotation * Mathf.Deg2Rad;
                var ramp = c.Extra as NoteRamp;
                if (ramp != null)
                {
                    // 기울어진 그라데이션: 세로줄로 나눠 꼭짓점마다 그 자리 색
                    float rcs = Mathf.Cos(rad), rsn = Mathf.Sin(rad); var rpv = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
                    Color lt = RampAt(ramp, 0, c.SA, opacity), lb = RampAt(ramp, 0, c.SB, opacity);
                    for (int i = 0; i < NoteRamp.Cols; i++)
                    {
                        float f0 = i / (float)NoteRamp.Cols, f1 = (i + 1) / (float)NoteRamp.Cols, xa = rect.x + rect.width * f0, xb = rect.x + rect.width * f1;
                        Color rt = RampAt(ramp, f1, c.SA, opacity), rb = RampAt(ramp, f1, c.SB, opacity);
                        Vector2 p0 = new Vector2(xa, rect.yMin), p1 = new Vector2(xb, rect.yMin), p2 = new Vector2(xb, rect.yMax), p3 = new Vector2(xa, rect.yMax);
                        if (rot) { p0 = RotP(p0, rpv, rcs, rsn); p1 = RotP(p1, rpv, rcs, rsn); p2 = RotP(p2, rpv, rcs, rsn); p3 = RotP(p3, rpv, rcs, rsn); }
                        GlBatch.Quad(tx, p0, p1, p2, p3, new Rect(uv.x + uv.width * f0, uv.y, uv.width / NoteRamp.Cols, uv.height), lt, rt, rb, lb);
                        lt = rt; lb = rb;
                    }
                    return true;
                }
                var colB = c.VGrad ? new Color(c.Tint2.R, c.Tint2.G, c.Tint2.B, c.Tint2.A * opacity) : col;
                GlRect(tx, rect, uv, col, colB, rot, new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s), Mathf.Cos(rad), Mathf.Sin(rad), 1f, Vector2.zero);
                return true;
            }
            // 글자: 파일 글꼴이면 GL, 아니면 IMGUI
            textStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(c.FontSize * s));
            SetFont(c.Font, c.Weight, c.Bold, c.Italic, c.Line != null);
            if (outline == null) return false;
            {
                var rect = new Rect(baseX + c.X * s, baseY + c.Y * s, c.W * s, c.H * s);
                bool rot = c.Rotation != 0;
                float rad = c.Rotation * Mathf.Deg2Rad;
                var pv = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
                if (c.Shadow != null) GlShadow(rect, ref c, s, opacity, rot, pv, Mathf.Cos(rad), Mathf.Sin(rad));
                if (c.Line != null) GlLine(rect, ref c, s, opacity, rot, pv, Mathf.Cos(rad), Mathf.Sin(rad));
                GlText(rect, ref c, opacity, rot, pv, Mathf.Cos(rad), Mathf.Sin(rad));
            }
            return true;
        }

        /// <summary>3D 보기의 층 하나: 어느 요소를 어떻게 비틀어 그릴지 (변환은 키뷰어 배치 좌표 × s → 화면).</summary>
        public sealed class Pose { public int Kind, Index; public Plane2 Map; public float Level, To, Shift; public int Rank; }

        readonly List<Scene.CmdSpan> spans = new List<Scene.CmdSpan>();
        readonly GradText.Ctx osCtx = new GradText.Ctx();

        /// <summary>
        /// 층마다 따로 비틀어서 그려요 (편집 창 3D 보기, Repaint 때만). poses 순서대로 = 뒤에서 앞으로.
        /// after: 층 하나를 그린 뒤에 (테두리 등). GL을 못 쓰면 false.
        /// </summary>
        public bool DrawLayers(Scene scene, double now, float s, List<Pose> poses, Rect clip, Action before, Action<Pose> after)
        {
            EnsureStyle();
            if (Math.Abs(measureScale - s) > 1e-4f || fontVersion != FontLib.Version) { measureCache.Clear(); measureScale = s; fontVersion = FontLib.Version; }
            if (measureFn == null) measureFn = Measure;
            scene.Measure = measureFn;
            camZoom = scene.Scale > 0 ? s / scene.Scale : 1;
            scene.Spans = spans;
            try { scene.BuildCommands(now, cmds); } finally { scene.Spans = null; }
            if (!GlBatch.Begin()) return false;
            var off0 = ScreenOffset; var clip0 = ScreenClip;
            ScreenOffset = Vector2.zero; ScreenClip = new Rect(-1e6f, -1e6f, 2e6f, 2e6f); // 자르기는 비튼 뒤에
            try
            {
                if (before != null) before();
                foreach (var p in poses)
                {
                    foreach (var sp in spans)
                    {
                        if (sp.Kind != p.Kind || sp.Index != p.Index) continue;
                        GlBatch.SetMap(p.Map, clip);
                        for (int i = sp.Start; i < sp.End; i++)
                        {
                            var c = cmds[i];
                            if (c.Tex is CamRef && TexOf(c.Tex) == null)
                            {
                                // 캠이 없거나 켜지는 중: 자리 표시
                                var cp = c.Extra as Scene.CamPart;
                                if (cp != null && cp.Part == 1) continue;
                                float rd = c.Rotation * Mathf.Deg2Rad;
                                GlRect(Texture2D.whiteTexture, new Rect(c.X * s, c.Y * s, c.W * s, c.H * s), new Rect(0, 0, 1, 1), new Color(0.16f, 0.16f, 0.18f, 0.9f), c.Rotation != 0,
                                    new Vector2(c.PivotX * s, c.PivotY * s), Mathf.Cos(rd), Mathf.Sin(rd), 1f, Vector2.zero);
                            }
                            else if (!GlDraw(ref c, 0, 0, s, 1f)) OsText(ref c, s);
                        }
                        break;
                    }
                    GlBatch.ClearMap();
                    if (after != null) after(p);
                }
            }
            finally { GlBatch.ClearMap(); GlBatch.End(); ScreenOffset = off0; ScreenClip = clip0; }
            return true;
        }

        /// <summary>OS 글꼴 글자를 GL로 (보통은 IMGUI로 그리지만 비틀 때는 못 써서). 글꼴은 GlDraw가 이미 맞춰 뒀어요.</summary>
        void OsText(ref DrawCmd c, float s, float baseX = 0, float baseY = 0)
        {
            var x = osCtx;
            var rect = new Rect(baseX + c.X * s, baseY + c.Y * s, c.W * s, c.H * s);
            float rad = c.Rotation * Mathf.Deg2Rad;
            x.Cos = Mathf.Cos(rad); x.Sin = Mathf.Sin(rad);
            x.Pivot = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
            x.Scale = c.TextScale > 0 ? c.TextScale : 1f; x.ScaleCenter = rect.center;
            x.Offset = Vector2.zero; x.Clip = ScreenClip;
            var f = textStyle.font ?? GUI.skin.font;
            if (c.Shadow != null)
            {
                var sh = c.Shadow;
                x.Grad = null; x.Tint = new Color(sh.Color.R, sh.Color.G, sh.Color.B, sh.Color.A * (sh.Blur > 1 ? 0.5f : 1f));
                GradText.DrawOs(x, f, c.Text, textStyle.fontSize, textStyle.fontStyle, new Rect(rect.x + sh.OffsetX * s, rect.y + sh.OffsetY * s, rect.width, rect.height));
            }
            if (c.Line != null)
            {
                x.Grad = null; x.Tint = new Color(c.Line.Color.R, c.Line.Color.G, c.Line.Color.B, c.Line.Color.A);
                foreach (var o in RingAt(c.Line.Width * s)) GradText.DrawOs(x, f, c.Text, textStyle.fontSize, textStyle.fontStyle, new Rect(rect.x + o.x, rect.y + o.y, rect.width, rect.height));
            }
            x.Grad = c.TextGrad; x.Tint = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A);
            GradText.DrawOs(x, f, c.Text, textStyle.fontSize, textStyle.fontStyle, rect);
        }

        static readonly Rect Everywhere = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);

        /// <summary>
        /// 편집 창 캔버스에 GL로 (캔버스 안쪽만). IMGUI는 GUI.matrix로 돌리거나 키우면 자르는 네모까지 같이 돌아가서,
        /// 돌린 요소가 엉뚱하게 잘리거나 캔버스 밖으로 튀어나와요. GL로 못 그리는 건 false.
        /// </summary>
        bool CanvasDraw(ref DrawCmd c, float baseX, float baseY, float s, float opacity)
        {
            bool text = c.Kind == CmdKind.Text;
            bool turned = c.Affine ? Mathf.Abs(c.B) > 1e-4f || Mathf.Abs(c.C) > 1e-4f || Mathf.Abs(c.A - 1) > 1e-4f || Mathf.Abs(c.D - 1) > 1e-4f
                : c.Rotation != 0 || text && c.TextScale > 0 && Mathf.Abs(c.TextScale - 1f) > 1e-3f;
            if (!turned && !UseGL) return false;
            bool cam = c.Tex is CamRef, off = cam && TexOf(c.Tex) == null;
            if (cam && !off) return GlDraw(ref c, baseX, baseY, s, opacity); // 캠은 스스로 옮기고 잘라요
            if (off && !turned) return false;
            GlBatch.SetMap(new Plane2 { A = 1, D = 1, E = Mathf.Round(ScreenOffset.x), F = Mathf.Round(ScreenOffset.y) }, ScreenClip);
            try
            {
                if (off) { CamHolder(ref c, baseX, baseY, s, opacity); return true; }
                if (GlDraw(ref c, baseX, baseY, s, opacity)) return true;
                if (!turned) return false; // OS 글꼴의 안 돌아간 글자는 IMGUI로
                var clip0 = ScreenClip; ScreenClip = Everywhere;
                try { OsText(ref c, s, baseX, baseY); } finally { ScreenClip = clip0; }
                return true;
            }
            finally { GlBatch.ClearMap(); }
        }

        /// <summary>돌아간 캠이 없거나 켜지는 중일 때의 자리 표시.</summary>
        void CamHolder(ref DrawCmd c, float baseX, float baseY, float s, float opacity)
        {
            var part = c.Extra as Scene.CamPart;
            if (part != null && part.Part == 1) return;
            var rect = new Rect(baseX + c.X * s, baseY + c.Y * s, c.W * s, c.H * s); var pv = new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s);
            float rad = c.Rotation * Mathf.Deg2Rad;
            GlRect(Texture2D.whiteTexture, rect, new Rect(0, 0, 1, 1), new Color(0.16f, 0.16f, 0.18f, 0.9f * opacity), true, pv, Mathf.Cos(rad), Mathf.Sin(rad), 1f, Vector2.zero);
            var x = osCtx;
            x.Cos = Mathf.Cos(rad); x.Sin = Mathf.Sin(rad); x.Pivot = pv; x.Scale = 1; x.ScaleCenter = rect.center; x.Offset = Vector2.zero; x.Clip = Everywhere;
            x.Grad = null; x.Tint = new Color(1, 1, 1, 0.5f * opacity);
            GradText.DrawOs(x, Ui.UiFont ?? GUI.skin.font, Loc.T(CamManager.Status(c.Tex as CamRef)), Mathf.Max(8, Mathf.RoundToInt(14 * s)), FontStyle.Normal, rect);
        }

        /// <summary>Repaint 때만 부르세요.</summary>
        public void Draw(Scene scene, double now, float baseX, float baseY, float s, float opacity)
        {
            EnsureStyle();
            if (Math.Abs(measureScale - s) > 1e-4f || fontVersion != FontLib.Version) { measureCache.Clear(); measureScale = s; fontVersion = FontLib.Version; }
            if (measureFn == null) measureFn = Measure;
            scene.Measure = measureFn;
            camZoom = scene.Scale > 0 ? s / scene.Scale : 1;
            scene.BuildCommands(now, cmds);

            Matrix4x4 baseMatrix = GUI.matrix;
            Color baseColor = GUI.color;
            bool gl = !EditorView && UseGL && baseMatrix.isIdentity && GlBatch.Begin(), canvas = EditorView && baseMatrix.isIdentity && GlBatch.Begin();
            int imguiDraws = 0;
            try
            {
                for (int ci = 0; ci < cmds.Count; ci++)
                {
                    var c = cmds[ci]; // (큰 구조체라 아래로는 ref로 넘겨요)
                    if ((gl || canvas) && !GlBatch.Sorting) GlBatch.Sort(); // 같은 텍스처끼리 모아서
                    if (gl && GlDraw(ref c, baseX, baseY, s, opacity)) continue;
                    // GL로 모아 그리는 동안에는 GUI.matrix를 건드리면 안 돼요: 캔버스 위치가 한 번 더 더해져서 그림이 통째로 밀리고 잘려요
                    if (canvas) { if (CanvasDraw(ref c, baseX, baseY, s, opacity)) continue; GlBatch.Break(); }
                    if (gl) { GlBatch.Break(); imguiDraws++; } // 이건 IMGUI로 (OS 글꼴 글자 등)
                    GUI.matrix = baseMatrix;
                    if (c.Kind == CmdKind.Texture && (c.Extra is TriMesh || c.Extra is QuadMesh))
                    {
                        // 삼각형·사각형 묶음 (그래프 선, 노브 막대, 커서, 노트 이미지)은 GL로만 그릴 수 있어요. 편집 창에서는 캔버스 안쪽만
                        if (!GlBatch.Begin()) continue;
                        GlBatch.SetMap(new Plane2 { A = 1, D = 1, E = ScreenOffset.x, F = ScreenOffset.y }, ScreenClip);
                        try { GlDraw(ref c, baseX, baseY, s, opacity); }
                        finally { GlBatch.ClearMap(); GlBatch.End(); }
                        continue;
                    }
                    if (c.Crisp && c.Kind == CmdKind.Texture && TexOf(c.Tex) != null && CrispRect(ref c, TexOf(c.Tex), baseX, baseY, s, out crisp))
                    {
                        GUI.color = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A * opacity);
                        GUI.DrawTextureWithTexCoords(crisp, TexOf(c.Tex), new Rect(c.U, c.V, c.UW, c.VH));
                        continue;
                    }
                    if (c.Affine)
                    {
                        // 이 모드의 아핀은 항상 회전 × 같은 배율 → 회전·배율 두 번으로 그려요
                        var ht = TexOf(c.Tex);
                        if (ht == null) continue;
                        float k = (float)Math.Sqrt(c.A * c.A + c.C * c.C);
                        float deg = (float)(Math.Atan2(c.C, c.A) * 180.0 / Math.PI);
                        var r = new Rect(baseX + c.E * s, baseY + c.F * s, c.W * s, c.H * s);
                        var pv = new Vector2(r.x, r.y);
                        if (Math.Abs(deg) > 1e-3f) GUIUtility.RotateAroundPivot(deg, pv);
                        if (Math.Abs(k - 1f) > 1e-4f) GUIUtility.ScaleAroundPivot(new Vector2(k, k), pv);
                        GUI.color = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A * opacity);
                        GUI.DrawTextureWithTexCoords(r, ht, new Rect(c.U, c.V, c.UW, c.VH));
                        continue;
                    }
                    var rect = new Rect(baseX + c.X * s, baseY + c.Y * s, c.W * s, c.H * s);
                    if (c.Snap && c.Rotation == 0)
                    {
                        // 노트 레인: 화면 픽셀에 맞추되 옆 레인과의 틈은 다 같은 픽셀 수로
                        float x0, x1; TrackLayout.Pixels(baseX, s, c.X, c.W, c.HasNext, c.NextX, c.Gap, out x0, out x1);
                        rect.x = x0; rect.width = x1 - x0;
                    }
                    if (c.Rotation != 0)
                        GUIUtility.RotateAroundPivot(c.Rotation, new Vector2(baseX + c.PivotX * s, baseY + c.PivotY * s));
                    if (c.Kind == CmdKind.Texture)
                    {
                        var ht = TexOf(c.Tex);
                        if (ht == null && c.Tex is CamRef && EditorView)
                        {
                            var cpp = c.Extra as Scene.CamPart;
                            if (cpp != null && cpp.Part == 1) continue; // 그림자 몫은 자리 표시 안 해요
                            // 편집 창: 캠이 없거나 아직 켜지는 중이면 자리 표시
                            GUI.color = new Color(0.16f, 0.16f, 0.18f, 0.9f * opacity);
                            GUI.DrawTexture(rect, Texture2D.whiteTexture);
                            GUI.color = new Color(1, 1, 1, 0.5f * opacity);
                            if (camStyle == null || camStyleVer != Ui.FontVersion) { camStyleVer = Loc.Version; camStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter }; if (Ui.UiFont != null) camStyle.font = Ui.UiFont; }
                            var ps = camStyle; ps.fontSize = Mathf.Max(8, Mathf.RoundToInt(14 * s));
                            GUI.Label(rect, Loc.T(CamManager.Status(c.Tex as CamRef)), ps);
                            continue;
                        }
                        if (ht == null) continue;
                        GUI.color = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A * opacity);
                        var huv = new Rect(c.U, c.V, c.UW, c.VH);
                        Scene.CamVis camv2; int camPart2;
                        if (c.Tex is CamRef && CamOf(c.Extra, out camv2, out camPart2) && GlBatch.Begin())
                        {
                            // 캠: 둥근 모서리·그림자·외곽선은 GL로 (회전도 직접)
                            huv = CoverUV(huv, ht, c.W, c.H);
                            var r0 = new Rect(baseX + c.X * s + ScreenOffset.x, baseY + c.Y * s + ScreenOffset.y, c.W * s, c.H * s);
                            CamDraw.Draw(ht, r0, c.Rotation, s, huv, camv2, opacity, ScreenClip, camPart2);
                            GlBatch.End();
                            continue;
                        }
                        if (c.Tex is CamRef) huv = CoverUV(huv, ht, c.W, c.H);
                        var hramp = c.Extra as NoteRamp;
                        if (hramp != null)
                        {
                            for (int k = 0; k < NoteRamp.Cols; k++)
                            {
                                float f0 = k / (float)NoteRamp.Cols, fw = 1f / NoteRamp.Cols;
                                GUI.color = RampAt(hramp, f0 + fw / 2, (c.SA + c.SB) / 2, opacity);
                                GUI.DrawTextureWithTexCoords(new Rect(rect.x + rect.width * f0, rect.y, rect.width * fw, rect.height), ht, new Rect(huv.x + huv.width * f0, huv.y, huv.width * fw, huv.height));
                            }
                            continue;
                        }
                        if (c.VGrad)
                        {
                            // IMGUI는 꼭짓점 색이 없어서 얇은 띠로 나눠 그려요
                            const int N = 6;
                            for (int k = 0; k < N; k++)
                            {
                                float f0 = k / (float)N, f1 = (k + 1) / (float)N, fm = (f0 + f1) / 2f;
                                GUI.color = new Color(c.Tint.R + (c.Tint2.R - c.Tint.R) * fm, c.Tint.G + (c.Tint2.G - c.Tint.G) * fm, c.Tint.B + (c.Tint2.B - c.Tint.B) * fm, (c.Tint.A + (c.Tint2.A - c.Tint.A) * fm) * opacity);
                                GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y + rect.height * f0, rect.width, rect.height * (f1 - f0)), ht,
                                    new Rect(huv.x, huv.y + huv.height * (1 - f1), huv.width, huv.height * (f1 - f0)));
                            }
                            continue;
                        }
                        GUI.DrawTextureWithTexCoords(rect, ht, huv);
                    }
                    else
                    {
                        GUI.color = new Color(1, 1, 1, opacity);
                        // 튀는 효과는 그림 배율로 (글자 크기를 매 프레임 바꾸면 글꼴 텍스처를 계속 다시 만들어 렉이 생겨요)
                        if (c.TextScale > 0 && Math.Abs(c.TextScale - 1f) > 1e-3f)
                            GUIUtility.ScaleAroundPivot(new Vector2(c.TextScale, c.TextScale), rect.center);
                        textStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(c.FontSize * s));
                        SetFont(c.Font, c.Weight, c.Bold, c.Italic, c.Line != null);
                        if (c.Shadow != null) ImguiShadow(rect, ref c, s);
                        if (c.Line != null) ImguiLine(rect, ref c, s);
                        textStyle.normal.textColor = new Color(c.Tint.R, c.Tint.G, c.Tint.B, c.Tint.A);
                        if (c.TextGrad != null && c.Rotation == 0) GradientLabel(rect, ref c);
                        else if (c.TextGrad != null && RotatedGradient(rect, ref c, s, opacity, baseX, baseY, gl)) { }
                        else Label(rect, c.Text);
                    }
                }
            }
            finally
            {
                if (gl) { GlBatch.End(); LastDrawCalls = GlBatch.DrawCalls + imguiDraws; }
                else { if (canvas) GlBatch.End(); LastDrawCalls = cmds.Count; }
                GUI.matrix = baseMatrix;
                GUI.color = baseColor;
            }
        }
    }
}
