// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>그림판의 도형 도구. 도형 하나가 레이어 하나라서 나중에도 색·크기·라운딩을 고칠 수 있어요.</summary>
    public sealed partial class EditorWindow
    {
        static readonly string[] ShapeKinds = { "rect", "triangle", "star", "poly" }, ShapeNames = { "네모", "세모", "별", "다각형" };
        static int starN = 5, polyN = 5;
        const string SidesId = "paint_sides";
        Rect sidesRect;
        static string shapeKind = "rect";
        readonly HashSet<int> corners = new HashSet<int>(); // Ctrl+클릭으로 고른 모서리 (비었으면 전부)
        PaintLayer cornerOf;
        PaintShape shapeFrom;                               // 끌기 시작할 때 값
        bool shapeMade; int shapeGrip;
        PT pickBack = PT.Pen;                               // 스포이트를 쓴 뒤 돌아갈 도구

        // ── 저장 ──
        static PaintShape ReadShape(Dictionary<string, object> o)
        {
            if (o == null) return null;
            if (J.Str(o, "kind") == "text") { var tx = ReadText(o); return tx.Joined ? tx : ReadStyle(tx, o); } // 연결한 텍스트는 조각마다 색이 있어요
            RGBA c;
            if (!Css.TryParseColor(J.Str(o, "color"), out c)) return null;
            var rl = J.Arr(o, "round");
            var rd = new float[rl != null ? rl.Count : 0];
            for (int i = 0; i < rd.Length; i++) rd[i] = Convert.ToSingle(rl[i]);
            var sh = new PaintShape(J.Str(o, "kind"), J.Num(o, "x", 0), J.Num(o, "y", 0), J.Num(o, "width", 1), J.Num(o, "height", 1), rd,
                (byte)Mathf.RoundToInt(c.R * 255), (byte)Mathf.RoundToInt(c.G * 255), (byte)Mathf.RoundToInt(c.B * 255), (int)J.Num(o, "sides", 0));
            return ReadStyle(sh, o);
        }

        /// <summary>색·외각선·그림자.</summary>
        static PaintShape ReadStyle(PaintShape sh, Dictionary<string, object> o)
        {
            sh = sh.With(0, ReadFill(o, sh.Fill));
            var ln = J.Obj(o, "line"); var sd = J.Obj(o, "shadow");
            if (ln != null) sh = sh.With(1, ReadFill(ln, sh.Line)).Outline(J.Num(ln, "width", 0), J.Bool(o, "noFill", false));
            if (sd != null) sh = sh.With(2, ReadFill(sd, sh.Shadow)).Shade(J.Num(sd, "opacity", 0), J.Num(sd, "blur", 0), (int)J.Num(sd, "x", 0), (int)J.Num(sd, "y", 0));
            return sh;
        }

        /// <summary>"color" + "gradient".</summary>
        static PaintFill ReadFill(Dictionary<string, object> o, PaintFill f)
        {
            RGBA c;
            if (Css.TryParseColor(J.Str(o, "color"), out c)) f = new PaintFill((byte)Mathf.RoundToInt(c.R * 255), (byte)Mathf.RoundToInt(c.G * 255), (byte)Mathf.RoundToInt(c.B * 255), null, 0, (byte)(255 - Mathf.RoundToInt(c.A * 255)));
            var gr = J.Obj(o, "gradient"); var sl = J.Arr(gr, "stops");
            if (sl == null || sl.Count < 2) return f;
            var st = new List<PaintStop>();
            foreach (var q in sl)
                if (Css.TryParseColor(J.Str(q, "color"), out c))
                    st.Add(new PaintStop { P = Mathf.Clamp01(J.Num(q, "pos", 0)), R = (byte)Mathf.RoundToInt(c.R * 255), G = (byte)Mathf.RoundToInt(c.G * 255), B = (byte)Mathf.RoundToInt(c.B * 255), T = (byte)(255 - Mathf.RoundToInt(c.A * 255)) });
            for (int i = 1; i < st.Count; i++) if (st[i].P < st[i - 1].P) { var q = st[i]; q.P = st[i - 1].P; st[i] = q; }
            return f.Gradient(st.ToArray(), J.Num(gr, "angle", 90));
        }

        static void WriteFill(Dictionary<string, object> o, PaintFill f)
        {
            o["color"] = Hex(f.R, f.G, f.B, f.T);
            if (f.Stops == null) return;
            var sl = new List<object>();
            foreach (var q in f.Stops) sl.Add(new Dictionary<string, object> { { "pos", Math.Round(q.P, 3) }, { "color", Hex(q.R, q.G, q.B, q.T) } });
            o["gradient"] = new Dictionary<string, object> { { "angle", (double)f.Angle }, { "stops", sl } };
        }

        static Dictionary<string, object> WriteShape(PaintShape s)
        {
            var rd = new List<object>();
            foreach (var v in s.Round) rd.Add(Math.Round(v, 3));
            var o = new Dictionary<string, object>
            {
                { "kind", s.Kind }, { "sides", (double)s.N }, { "x", (double)s.X }, { "y", (double)s.Y }, { "width", (double)s.W }, { "height", (double)s.H },
                { "round", rd },
            };
            if (s.IsText) WriteText(o, s);
            WriteFill(o, s.Fill);
            if (s.LineW > 0 || s.IsText && !s.Line.Same(new PaintFill(0, 0, 0))) // 두께가 0이어도 고른 색은 남겨요
            {
                var ln = new Dictionary<string, object> { { "width", (double)s.LineW } };
                WriteFill(ln, s.Line);
                o["line"] = ln;
                if (s.NoFill) o["noFill"] = true;
            }
            if (s.ShadowA > 0)
            {
                var sd = new Dictionary<string, object> { { "opacity", Math.Round(s.ShadowA, 3) }, { "blur", (double)s.ShadowBlur }, { "x", (double)s.ShadowX }, { "y", (double)s.ShadowY } };
                WriteFill(sd, s.Shadow);
                o["shadow"] = sd;
            }
            return o;
        }

        static string Hex(byte r, byte g, byte b, byte t) { return "#" + r.ToString("x2") + g.ToString("x2") + b.ToString("x2") + (t > 0 ? (255 - t).ToString("x2") : ""); }

        // ── 색·스포이트 ──
        static int shapeTab;                // 0 모양 1 색 2 외각선 3 그림자
        int ShapePart { get { return Mathf.Max(0, shapeTab - 1); } } // 색을 바꾸는 곳: 0 채우기 1 외각선 2 그림자
        int gradSel;                        // 고른 그라데이션 색 (Stops 번호)
        Texture2D gradTex; PaintStop[] gradTexFor;

        /// <summary>지금 고치는 색: 단색이면 그 색, 그라데이션이면 고른 점의 색.</summary>
        Color32 ShapeColor(PaintShape s)
        {
            var f = s.Part(ShapePart);
            if (f.Stops == null) return new Color32(f.R, f.G, f.B, 255);
            gradSel = Mathf.Clamp(gradSel, 0, f.Stops.Length - 1);
            var q = f.Stops[gradSel];
            return new Color32(q.R, q.G, q.B, 255);
        }

        void PaintTheShape(PaintShape s, Color32 c)
        {
            var was = ShapeColor(s);
            if (c.r == was.r && c.g == was.g && c.b == was.b) return;
            var f = s.Part(ShapePart);
            if (f.Stops == null) { EditFill(s, f.Color(c.r, c.g, c.b), "color"); return; }
            var st = (PaintStop[])f.Stops.Clone();
            st[gradSel] = new PaintStop { P = st[gradSel].P, R = c.r, G = c.g, B = c.b };
            EditFill(s, f.Gradient(st, f.Angle), "color" + gradSel);
        }

        void EditFill(PaintShape s, PaintFill f, string key) { EditSh(q => q.With(ShapePart, f), key + ShapePart); }

        /// <summary>고른 도형 (텍스트는 여러 개를 골랐으면 모두)을 같이 고쳐요.</summary>
        void EditSh(Func<PaintShape, PaintShape> fn, string key) { paint.EditShapes(SelLayers(), fn, key); }

        /// <summary>도형 도구가 다루는 지금 도형 (텍스트는 아님).</summary>
        PaintShape CurShape { get { return paint.Cur.Visible && paint.Cur.Shape != null && !paint.Cur.Shape.IsText ? paint.Cur.Shape : null; } }

        /// <summary>단색/그라데이션 + 색 막대 + 각도.</summary>
        void GradRows(Event e, float x, ref float y, float w)
        {
            var sh = paint.Cur.Shape; var s = sh.Part(ShapePart);
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.R(x + i * (w / 2 + 2), y, w / 2 - 2, 24);
                bool on = (s.Stops != null) == (i == 1);
                Ui.Box(r, on ? Ui.TabSel : !Ui.Blocked && Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                Ui.Text(r, i == 0 ? "단색" : "그라데이션", 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                if (on || !Ui.Click(r)) continue;
                if (i == 0) { var c = ShapeColor(sh); s = s.Color(c.r, c.g, c.b).Gradient(null, s.Angle); }
                else
                {
                    // 지금 색 → 밝은(이미 밝으면 어두운) 색으로 시작
                    float to = s.R * 0.3f + s.G * 0.59f + s.B * 0.11f < 170 ? 255 : 0;
                    s = s.Gradient(new[]
                    {
                        new PaintStop { P = 0, R = s.R, G = s.G, B = s.B },
                        new PaintStop { P = 1, R = (byte)Mathf.Lerp(s.R, to, 0.65f), G = (byte)Mathf.Lerp(s.G, to, 0.65f), B = (byte)Mathf.Lerp(s.B, to, 0.65f) },
                    }, s.Angle > 0 ? s.Angle : 90);
                    gradSel = 0;
                }
                EditFill(sh, s, "grad");
                paint.Seal();
            }
            y += 30;
            sh = paint.Cur.Shape; s = sh.Part(ShapePart);
            if (s.Stops == null) return;

            // 막대: 누르면 색 추가, 점을 끌면 옮기기, 오른쪽 클릭하면 빼기
            var bar = Ui.R(x + 6, y + 4, w - 12, 12);
            Func<float, float> at = p => bar.x + bar.width * p;
            if (e.type == EventType.Repaint)
            {
                if (gradTex == null) gradTex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                if (!ReferenceEquals(gradTexFor, s.Stops))
                {
                    gradTexFor = s.Stops;
                    for (int i = 0; i < 128; i++) { var q = PaintFill.At(s.Stops, i / 127f); gradTex.SetPixel(i, 0, new Color32(q.R, q.G, q.B, 255)); }
                    gradTex.Apply(false);
                }
                GUI.DrawTexture(bar, gradTex);
            }
            ShapeColor(sh); // gradSel을 범위 안으로
            for (int k = 0; k <= s.Stops.Length; k++)
            {
                int i = k == s.Stops.Length ? gradSel : k; // 고른 점은 맨 위에
                if (k < s.Stops.Length && i == gradSel) continue;
                var q = s.Stops[i];
                float d = (i == gradSel ? 16 : 13) * K;
                Ui.Box(new Rect(at(q.P) - d / 2, bar.center.y - d / 2, d, d), new Color32(q.R, q.G, q.B, 255), 8, i == gradSel ? Color.white : Ui.Hex("#b0b0b6"), i == gradSel ? 2 : 1.2f);
            }
            var hitR = new Rect(bar.x - 8 * K, bar.y - 5 * K, bar.width + 16 * K, bar.height + 10 * K);
            int near = -1; float best = 9 * K;
            if (e.type == EventType.MouseDown)
                for (int i = 0; i < s.Stops.Length; i++)
                {
                    float d = Mathf.Abs(e.mousePosition.x - at(s.Stops[i].P));
                    if (d < best || d == best && i == gradSel) { best = d; near = i; }
                }
            if (!Ui.Blocked && e.type == EventType.MouseDown && e.button == 1 && hitR.Contains(e.mousePosition) && !paint.Busy)
            {
                if (near >= 0 && s.Stops.Length > 2)
                {
                    var st = new List<PaintStop>(s.Stops); st.RemoveAt(near);
                    if (gradSel >= near && gradSel > 0) gradSel--;
                    EditFill(sh, s.Gradient(st.ToArray(), s.Angle), "stop");
                    paint.Seal();
                }
                e.Use();
            }
            bool down = e.type == EventType.MouseDown;
            PDrag(e, "gs", hitR, m =>
            {
                float p = Mathf.Clamp01((m.x - bar.x) / bar.width);
                if (down)
                {
                    if (near >= 0) { gradSel = near; return; }
                    var add = new List<PaintStop>(s.Stops);
                    int i = 0; while (i < add.Count && add[i].P <= p) i++;
                    add.Insert(i, PaintFill.At(s.Stops, p));
                    gradSel = i;
                    EditFill(sh, s.Gradient(add.ToArray(), s.Angle), "stop");
                    return;
                }
                // 옆 색을 넘어가지는 않아요
                var st = (PaintStop[])s.Stops.Clone();
                var q = st[gradSel];
                q.P = Mathf.Clamp(p, gradSel > 0 ? st[gradSel - 1].P : 0, gradSel < st.Length - 1 ? st[gradSel + 1].P : 1);
                if (q.P == st[gradSel].P) return;
                st[gradSel] = q;
                EditFill(sh, s.Gradient(st, s.Angle), "stop");
            });
            y += 26;
            sh = paint.Cur.Shape; s = sh.Part(ShapePart);
            float a0 = Mathf.Round(s.Angle), a = a0;
            PSlide(e, "ga", "각도", x, ref y, w, ref a, 0, 360, true, "°", true);
            if (a != a0) EditFill(sh, s.Gradient(s.Stops, a), "angle");
        }
        Color32 PenColor { get { return Color.HSVToRGB(pHue, pSat, pVal); } }

        void UsePicker()
        {
            if (ptool != PT.Pick) pickBack = ptool == PT.Shape || ptool == PT.Text || ptool == PT.Pixel || ptool == PT.Fill || ptool == PT.Back ? ptool : PT.Pen;
            ptool = PT.Pick;
            // Windows에서는 화면 아무 데서나. 안 되면 그림 안에서만
            if (!ScreenPicker.Start()) return;
            paintPicking = true;
            Toast("화면 아무 곳이나 클릭하면 그 색을 가져와요 (오른쪽 클릭·Esc 취소)");
        }

        bool paintPicking; float pickEnd = -1;

        void PollPaintPicker(Event e, Rect view)
        {
            if (!paintPicking) return;
            Color32 c; bool ok;
            if (!ScreenPicker.Poll(out c, out ok))
            {
                if (ScreenPicker.Active) return;
                ok = false; // 훅이 그냥 끝난 경우
            }
            paintPicking = false;
            pickEnd = Time.unscaledTime;
            if (!ok) { if (ptool == PT.Pick) ptool = pickBack; return; }
            // 그림 위를 눌렀으면 화면 색 대신 그림의 정확한 색
            Color32 exact;
            if (view.Contains(e.mousePosition) && FlatAt(PToImg(e.mousePosition), out exact) && exact.a == 255) c = exact;
            c.a = 255;
            Picked(c);
            Toast(Loc.F("#{0:X2}{1:X2}{2:X2} 색을 가져왔어요", c.r, c.g, c.b));
        }

        void StopPaintPicker()
        {
            if (paintPicking) { ScreenPicker.Cancel(); paintPicking = false; pickEnd = Time.unscaledTime; }
            if (ptool == PT.Pick) ptool = pickBack;
        }

        bool FlatAt(Vector2 q, out Color32 c)
        {
            c = default(Color32);
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            if (x < 0 || y < 0 || x >= paint.W || y >= paint.H) return false;
            paint.Compose();
            int i = (y * paint.W + x) * 4;
            c = new Color32(paint.Flat[i], paint.Flat[i + 1], paint.Flat[i + 2], paint.Flat[i + 3]);
            return c.a > 0;
        }

        /// <summary>커서 옆에 지금 가리키는 색.</summary>
        void PickPreview(Event e)
        {
            Color32 c;
            if (!paintPicking || e.type != EventType.Repaint || !ScreenPicker.Live(out c)) return;
            var m = e.mousePosition;
            Ui.Box(new Rect(m.x + 18 * K, m.y + 18 * K, 34 * K, 34 * K), c, 8, Color.white, 2);
        }

        void Picked(Color32 c)
        {
            if (ptool == PT.Pick) ptool = pickBack;
            if (ptool == PT.Back) { float h0, s0, v0; Color.RGBToHSV(c, out h0, out s0, out v0); SetBack(h0, s0, v0); return; }
            var s = ptool == PT.Text ? CurText : ptool == PT.Shape ? CurShape : null;
            if (s != null)
            {
                PaintTheShape(s, c);
                paint.Seal();
            }
            SetPen(c);
        }

        PaintShape NewShape(string kind, float x, float y, float w, float h)
        {
            // 외각선·그림자 색을 고르던 중이면 새 도형은 지금 도형의 색으로
            var c = PenColor; var cur = CurShape;
            if (cur != null && ShapePart > 0) c = new Color32(cur.R, cur.G, cur.B, 255);
            return new PaintShape(kind, x, y, w, h, null, c.r, c.g, c.b, kind == "star" ? starN : polyN);
        }

        bool AddShape(PaintShape s)
        {
            string nm = ShapeNames[Array.IndexOf(ShapeKinds, s.Kind)];
            if (paint.AddShape(s, paint.NextName(k => Loc.T(nm) + " " + k))) { corners.Clear(); cornerOf = paint.Cur; return true; }
            Toast("레이어가 가득 찼어요. 레이어를 합치거나 지워 주세요");
            return false;
        }

        // ── 오른쪽 칸 ──
        void ShapePanel(Event e, float x, float y, float w)
        {
            for (int i = 0; i < 4; i++)
            {
                var r = Ui.R(x + i * 48, y, 44, 28);
                bool on = shapeKind == ShapeKinds[i];
                Ui.Box(r, on ? Ui.TabSel : !Ui.Blocked && Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                Ui.Text(r, ShapeNames[i], 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                if (Ui.Click(r) && !paint.Busy)
                {
                    shapeKind = ShapeKinds[i];
                    ptool = PT.Shape;
                    // 지금 보이는 곳 가운데에
                    float d = Mathf.Max(4, Mathf.Round(Mathf.Min(paint.W, paint.H) * 0.4f));
                    float cx = Mathf.Clamp(pvx, 0, paint.W), cy = Mathf.Clamp(pvy, 0, paint.H);
                    AddShape(NewShape(shapeKind, Mathf.Round(cx - d / 2), Mathf.Round(cy - d / 2), d, d));
                }
            }
            y += 38;

            var s = CurShape;
            if (cornerOf != paint.Cur || s == null) { corners.Clear(); cornerOf = paint.Cur; gradSel = 0; }
            StyleTabBar(x, ref y, "모양");

            if (shapeTab == 0)
            {
                if (s != null || shapeKind == "star" || shapeKind == "poly") { SidesRow(x, y, w, s); y += 52; s = s != null ? paint.Cur.Shape : null; }
                if (s == null) return;
                float v = 0;
                for (int i = 0; i < s.Round.Length; i++) if (corners.Count == 0 || corners.Contains(i)) v = Mathf.Max(v, s.Round[i]);
                float v0 = v = Mathf.Round(v * 100);
                PSlide(e, "sr", "라운딩", x, ref y, w, ref v, 0, 100, true, "%", true);
                if (v != v0) paint.EditShape(s.Rounded(v / 100f, corners), "round");
                Ui.Text(Ui.R(x, y - 4, w - 58, 20), corners.Count == 0 ? Loc.T("Ctrl+클릭: 모서리 고르기") : Loc.F("고른 모서리 {0}개만", corners.Count), 11, corners.Count == 0 ? Ui.Dim : Ui.Value);
                if (corners.Count > 0 && PBtn(x + w - 52, y - 4, 52, 20, "전체", false, true)) corners.Clear();
                return;
            }
            StyleTabs(e, x, y, w, s, "도형을 먼저 골라 주세요");
        }

        void StyleTabBar(float x, ref float y, string first)
        {
            string[] tabs = { first, "색", "외각선", "그림자" };
            for (int i = 0; i < 4; i++)
            {
                var r = Ui.R(x + i * 47, y, 47, 24);
                bool on = shapeTab == i;
                Ui.Text(r, tabs[i], 12, on ? Ui.Value : !Ui.Blocked && Ui.Hover(r) ? Ui.Label : Ui.Dim, TextAnchor.MiddleCenter, on);
                Ui.Fill(Ui.R(x + i * 47, y + 24, 47, on ? 2 : 1), on ? Ui.Accent : Ui.Line);
                if (!on && Ui.Click(r)) { shapeTab = i; gradSel = 0; }
            }
            y += 34;
        }

        /// <summary>색·외각선·그림자 탭 (도형과 텍스트가 같이 써요).</summary>
        void StyleTabs(Event e, float x, float y, float w, PaintShape s, string none)
        {
            if (s == null && shapeTab >= 2) { Ui.Text(Ui.R(x, y, w, 24), none, 12, Ui.Dim); return; }

            if (shapeTab == 1 && s != null && s.LineW > 0)
            {
                bool nf = s.NoFill;
                PSwitch(x, ref y, w, "속 비우기", ref nf);
                if (nf != s.NoFill) { EditSh(q => q.Outline(q.LineW > 0 ? q.LineW : s.LineW, nf), "nofill"); paint.Seal(); }
                if (nf) return;
            }
            if (shapeTab == 2)
            {
                float lw = s.LineW;
                PSlide(e, "lw", "굵기", x, ref y, w, ref lw, s.NoFill ? 1 : 0, 100, true, "px");
                if (lw != s.LineW) EditSh(q => q.Outline(lw, q.NoFill), "line");
                if (paint.Cur.Shape.LineW <= 0) return;
            }
            if (shapeTab == 3)
            {
                bool on = s.ShadowA > 0;
                PSwitch(x, ref y, w, "그림자", ref on);
                if (on != s.ShadowA > 0) { EditSh(q => on ? q.Shade(0.5f, 16, 0, 8) : q.Shade(0, q.ShadowBlur, q.ShadowX, q.ShadowY), "shade"); paint.Seal(); }
                s = paint.Cur.Shape;
                if (s.ShadowA <= 0) return;
                float hw = w / 2 - 7, x2 = x + w / 2 + 7, y2 = y;
                float a = Mathf.Round(s.ShadowA * 100), b = s.ShadowBlur, dx = s.ShadowX, dy = Up(s.ShadowY), a0 = a;
                PSlide(e, "sb", "흐림", x, ref y, hw, ref b, 0, 100, true, "px", true);
                PSlide(e, "sa", "불투명도", x2, ref y2, hw, ref a, 1, 100, true, "%", true);
                y2 = y;
                PSlide(e, "sx", "가로 위치", x, ref y, hw, ref dx, -100, 100, true, "", true);
                PSlide(e, "sy", "세로 위치", x2, ref y2, hw, ref dy, -100, 100, true, "", true);
                if (a != a0 || b != s.ShadowBlur || dx != s.ShadowX || dy != Up(s.ShadowY))
                {
                    float na = a != a0 ? a / 100f : s.ShadowA;
                    EditSh(q => q.Shade(na, b, Mathf.RoundToInt(dx), Mathf.RoundToInt(Up(dy))), "sh" + pSlider);
                }
            }
            if (s != null)
            {
                GradRows(e, x, ref y, w);
                s = paint.Cur.Shape;
                // 다른 도형을 고르거나 되돌렸으면 그 색으로 맞춰요
                var c = PenColor; var sc = ShapeColor(s);
                if (c.r != sc.r || c.g != sc.g || c.b != sc.b) SetPen(sc);
            }
            float h0 = pHue, s0 = pSat, v1 = pVal;
            PaintColor(e, x, w, ref y);
            if (s != null && (pHue != h0 || pSat != s0 || pVal != v1))
            {
                PaintTheShape(s, PenColor);
                if (pDrag != 5) paint.Seal(); // 최근 색을 누른 것
            }
        }

        void PSwitch(float x, ref float y, float w, string label, ref bool on)
        {
            Ui.Text(Ui.R(x, y, w - 40, 20), label, 12, Ui.Label);
            var tg = Ui.R(x + w - 34, y + 1, 34, 18);
            Ui.Toggle(tg, on);
            if (Ui.Click(tg)) on = !on;
            y += 28;
        }

        /// <summary>각의 수: 숫자를 적거나 -/+. 적는 동안 바로 바뀌어요.</summary>
        void SidesRow(float x, float y, float w, PaintShape s)
        {
            int n = s != null ? s.N : shapeKind == "star" ? starN : polyN;
            bool star = s != null ? s.Kind == "star" : shapeKind == "star";
            Ui.Text(Ui.R(x, y, 70, 24), star ? "몇 각 별" : "몇 각형", 12, Ui.Label);
            if (PBtn(x + w - 112, y, 26, 24, "-", false, n > PaintShape.MinN && !paint.Busy)) { CommitEditIfAny(); SetSides(s, n - 1); paint.Seal(); return; }
            if (PBtn(x + w - 26, y, 26, 24, "+", false, n < PaintShape.MaxN && !paint.Busy)) { CommitEditIfAny(); SetSides(s, n + 1); paint.Seal(); return; }
            if (!paint.Busy)
            {
                float sv = n;
                PBar(Event.current, "sides", x, y + 34, w, ref sv, PaintShape.MinN, PaintShape.MaxN, true, false);
                if (Mathf.RoundToInt(sv) != n) { CommitEditIfAny(); SetSides(s, Mathf.RoundToInt(sv)); return; }
            }
            sidesRect = Ui.R(x + w - 82, y, 52, 24);
            bool on = editId == SidesId;
            Ui.Box(sidesRect, Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
            bool was = on;
            TextField(SidesId, sidesRect, n.ToString(), null);
            if (editId != SidesId) return;
            if (!was) editBuf = ""; // 새로 적기 (비워 두면 그대로)
            int v;
            if (int.TryParse(editBuf, out v) && v >= PaintShape.MinN && v <= PaintShape.MaxN && v != n) SetSides(s, v);
        }

        void SetSides(PaintShape s, int n)
        {
            if (s == null) { if (shapeKind == "star") starN = n; else polyN = Mathf.Max(5, n); return; }
            if (!ReferenceEquals(paint.Cur.Shape, s) || paint.Busy) return;
            corners.Clear();
            if (s.Kind == "star") starN = n; else if (n >= 5) polyN = n;
            paint.EditShape(s.Sides(n), "sides");
        }

        /// <summary>숫자를 적는 중이면 글자 키는 칸으로 보내고, 다른 곳을 누르면 끝내요.</summary>
        bool SidesEditing(Event e)
        {
            if (editId == null || !editId.StartsWith("paint_", StringComparison.Ordinal)) return false;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape)
                || e.type == EventType.MouseDown && !sidesRect.Contains(e.mousePosition))
            {
                CancelEdit(); // 적은 값은 이미 들어가 있어요
                paint.Seal();
                if (e.type == EventType.KeyDown) e.Use();
                return false;
            }
            return true;
        }

        // ── 캔버스 ──
        static Vector2 Grip(PaintShape s, int i)
        {
            // 0 1 2 / 3 4 / 5 6 7
            int c = i < 3 ? i : i < 5 ? (i == 3 ? 0 : 2) : i - 5, r = i < 3 ? 0 : i < 5 ? 1 : 2;
            return new Vector2(s.X + s.W * c / 2f, s.Y + s.H * r / 2f);
        }

        static bool ShapeHit(PaintStack st, PaintLayer l, Vector2 q)
        {
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            return l.Visible && l.Shape != null && !l.Shape.IsText && x >= 0 && y >= 0 && x < st.W && y < st.H
                && q.x >= l.Shape.X && q.y >= l.Shape.Y && q.x <= l.Shape.X + l.Shape.W && q.y <= l.Shape.Y + l.Shape.H // 그림자는 빼고
                && (l.Shape.NoFill || l.Doc.Px[(y * st.W + x) * 4 + 3] > 0);
        }

        void ShapeDown(Event e, Vector2 m, Vector2 q)
        {
            if (e.control || e.command)
            {
                // 모서리 고르기. 고른 도형이 없으면 누른 자리의 도형부터
                if (CurShape == null) PickShapeAt(q);
                var s = CurShape;
                if (s == null) return;
                if (cornerOf != paint.Cur) { corners.Clear(); cornerOf = paint.Cur; }
                var pts = new List<float>(); s.Points(pts);
                int hit = -1; float best = 18 * K;
                for (int i = 0; i < pts.Count / 4; i++)
                {
                    float d = Mathf.Min(Vector2.Distance(m, PToScr(pts[i * 4], pts[i * 4 + 1])), Vector2.Distance(m, PToScr(pts[i * 4 + 2], pts[i * 4 + 3])));
                    if (d < best) { best = d; hit = i; }
                }
                if (hit >= 0 && !corners.Remove(hit)) corners.Add(hit);
                return;
            }
            var cur = CurShape;
            shapeFrom = cur;
            if (cur != null)
                for (int i = 0; i < 8; i++)
                {
                    var g = Grip(cur, i);
                    if (Vector2.Distance(m, PToScr(g.x, g.y)) <= 9 * K) { shapeGrip = i; pDrag = 10; return; }
                }
            if (ShapeHit(paint, paint.Cur, q) || PickShapeAt(q)) { shapeFrom = paint.Cur.Shape; pDrag = 9; return; }
            shapeMade = false;
            pDrag = 8;
        }

        bool PickShapeAt(Vector2 q)
        {
            for (int i = paint.Layers.Count - 1; i >= 0; i--)
                if (ShapeHit(paint, paint.Layers[i], q)) { paint.Active = i; return true; }
            return false;
        }

        void ShapeDrag(Event e, Vector2 m, Vector2 n)
        {
            var s = PToImg(pStart);
            float dx = n.x - s.x, dy = n.y - s.y;
            if (pDrag == 9)
            {
                paint.LiveShape(shapeFrom.Box(shapeFrom.X + Mathf.Round(dx), shapeFrom.Y + Mathf.Round(dy), shapeFrom.W, shapeFrom.H));
                return;
            }
            if (pDrag == 8)
            {
                if (!shapeMade && (m - pStart).magnitude < 4 * K) return;
                if (e.shift) { float k = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)); dx = dx < 0 ? -k : k; dy = dy < 0 ? -k : k; }
                float x0 = Mathf.Round(Mathf.Min(s.x, s.x + dx)), y0 = Mathf.Round(Mathf.Min(s.y, s.y + dy));
                float w = Mathf.Max(1, Mathf.Round(Mathf.Abs(dx))), h = Mathf.Max(1, Mathf.Round(Mathf.Abs(dy)));
                if (shapeMade) paint.LiveShape(paint.Cur.Shape.Box(x0, y0, w, h));
                else if (AddShape(NewShape(shapeKind, x0, y0, w, h))) shapeMade = true;
                else pDrag = 0;
                return;
            }
            // 크기: 반대쪽은 그대로
            var f = shapeFrom;
            int gx = shapeGrip == 0 || shapeGrip == 3 || shapeGrip == 5 ? -1 : shapeGrip == 1 || shapeGrip == 6 ? 0 : 1, gy = shapeGrip < 3 ? -1 : shapeGrip < 5 ? 0 : 1;
            float nw = Mathf.Max(1, Mathf.Round(f.W + dx * gx)), nh = Mathf.Max(1, Mathf.Round(f.H + dy * gy));
            if (e.shift && gx != 0 && gy != 0)
            {
                float k = Mathf.Max(nw / f.W, nh / f.H);
                nw = Mathf.Max(1, Mathf.Round(f.W * k)); nh = Mathf.Max(1, Mathf.Round(f.H * k));
            }
            paint.LiveShape(f.Box(gx < 0 ? f.X + f.W - nw : f.X, gy < 0 ? f.Y + f.H - nh : f.Y, nw, nh));
        }

        void ShapeUp()
        {
            if (pDrag != 8) paint.CommitShape(shapeFrom); else paint.Settle();
            if (pDrag == 8 && shapeMade) Palette.Remember("#" + ColorUtility.ToHtmlStringRGB(PenColor), false);
        }

        void ShapeCancel()
        {
            if (pDrag == 8) { if (shapeMade) paint.Undo(); }
            else paint.LiveShape(shapeFrom);
            pDrag = 0;
        }

        /// <summary>크기 손잡이, Ctrl을 누르는 동안은 모서리 점.</summary>
        void ShapeDots(Rect view, Event e, PaintShape s)
        {
            bool ctrl = e.control || e.command;
            if (!ctrl)
                for (int i = 0; i < 8; i++)
                {
                    var g = Grip(s, i);
                    Dot(view, PToScr(g.x, g.y), 9, 2, Color.white, Ui.Accent);
                }
            if (!ctrl && corners.Count == 0 || cornerOf != null && cornerOf != paint.Cur && !ctrl) return;
            var pts = new List<float>(); s.Points(pts);
            for (int i = 0; i < pts.Count / 4; i++)
            {
                bool on = cornerOf == paint.Cur && corners.Contains(i);
                if (on || ctrl) Dot(view, PToScr(pts[i * 4 + 2], pts[i * 4 + 3]), 13, 6.5f, on ? Ui.Accent : Ui.Hex("#2a2a2e"), Color.white);
            }
        }

        void Dot(Rect view, Vector2 c, float size, float radius, Color fill, Color line)
        {
            if (view.Contains(c)) Ui.Box(new Rect(c.x - size * K / 2, c.y - size * K / 2, size * K, size * K), fill, radius, line, 1.5f);
        }
    }
}
