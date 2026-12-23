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
        float ptStep = 38;

        // ── 저장 ──
        static PaintShape ReadShape(Dictionary<string, object> o)
        {
            if (o == null) return null;
            RGBA c;
            if (!Css.TryParseColor(J.Str(o, "color"), out c)) return null;
            var rl = J.Arr(o, "round");
            var rd = new float[rl != null ? rl.Count : 0];
            for (int i = 0; i < rd.Length; i++) rd[i] = Convert.ToSingle(rl[i]);
            var sh = new PaintShape(J.Str(o, "kind"), J.Num(o, "x", 0), J.Num(o, "y", 0), J.Num(o, "width", 1), J.Num(o, "height", 1), rd,
                (byte)Mathf.RoundToInt(c.R * 255), (byte)Mathf.RoundToInt(c.G * 255), (byte)Mathf.RoundToInt(c.B * 255), (int)J.Num(o, "sides", 0));
            var gr = J.Obj(o, "gradient"); var sl = J.Arr(gr, "stops");
            if (sl == null || sl.Count < 2) return sh;
            var st = new List<PaintStop>();
            foreach (var q in sl)
                if (Css.TryParseColor(J.Str(q, "color"), out c))
                    st.Add(new PaintStop { P = Mathf.Clamp01(J.Num(q, "pos", 0)), R = (byte)Mathf.RoundToInt(c.R * 255), G = (byte)Mathf.RoundToInt(c.G * 255), B = (byte)Mathf.RoundToInt(c.B * 255) });
            for (int i = 1; i < st.Count; i++) if (st[i].P < st[i - 1].P) { var q = st[i]; q.P = st[i - 1].P; st[i] = q; }
            return sh.Gradient(st.ToArray(), J.Num(gr, "angle", 90));
        }

        static Dictionary<string, object> WriteShape(PaintShape s)
        {
            var rd = new List<object>();
            foreach (var v in s.Round) rd.Add(Math.Round(v, 3));
            var o = new Dictionary<string, object>
            {
                { "kind", s.Kind }, { "sides", (double)s.N }, { "x", (double)s.X }, { "y", (double)s.Y }, { "width", (double)s.W }, { "height", (double)s.H },
                { "round", rd }, { "color", Hex(s.R, s.G, s.B) },
            };
            if (s.Stops != null)
            {
                var sl = new List<object>();
                foreach (var q in s.Stops) sl.Add(new Dictionary<string, object> { { "pos", Math.Round(q.P, 3) }, { "color", Hex(q.R, q.G, q.B) } });
                o["gradient"] = new Dictionary<string, object> { { "angle", (double)s.Angle }, { "stops", sl } };
            }
            return o;
        }

        static string Hex(byte r, byte g, byte b) { return "#" + r.ToString("x2") + g.ToString("x2") + b.ToString("x2"); }

        // ── 색·스포이트 ──
        int gradSel;                        // 고른 그라데이션 색 (Stops 번호)
        Texture2D gradTex; PaintStop[] gradTexFor;

        /// <summary>지금 고치는 색: 단색이면 도형 색, 그라데이션이면 고른 색.</summary>
        Color32 ShapeColor(PaintShape s)
        {
            if (s.Stops == null) return new Color32(s.R, s.G, s.B, 255);
            gradSel = Mathf.Clamp(gradSel, 0, s.Stops.Length - 1);
            var q = s.Stops[gradSel];
            return new Color32(q.R, q.G, q.B, 255);
        }

        void PaintTheShape(PaintShape s, Color32 c)
        {
            var was = ShapeColor(s);
            if (c.r == was.r && c.g == was.g && c.b == was.b) return;
            if (s.Stops == null) { paint.EditShape(s.Color(c.r, c.g, c.b), "color"); return; }
            var st = (PaintStop[])s.Stops.Clone();
            st[gradSel] = new PaintStop { P = st[gradSel].P, R = c.r, G = c.g, B = c.b };
            paint.EditShape(s.Gradient(st, s.Angle), "color" + gradSel);
        }

        /// <summary>단색/그라데이션 + 색 막대 + 각도.</summary>
        void GradRows(Event e, float x, ref float y, float w)
        {
            var s = paint.Cur.Shape;
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.R(x + i * (w / 2 + 2), y, w / 2 - 2, 24);
                bool on = (s.Stops != null) == (i == 1);
                Ui.Box(r, on ? Ui.TabSel : !Ui.Blocked && Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                Ui.Text(r, i == 0 ? "단색" : "그라데이션", 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                if (on || !Ui.Click(r)) continue;
                if (i == 0) { var c = ShapeColor(s); s = s.Color(c.r, c.g, c.b).Gradient(null, s.Angle); }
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
                paint.EditShape(s, "grad");
                paint.Seal();
            }
            y += 30;
            s = paint.Cur.Shape;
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
                    for (int i = 0; i < 128; i++) { var q = PaintShape.At(s.Stops, i / 127f); gradTex.SetPixel(i, 0, new Color32(q.R, q.G, q.B, 255)); }
                    gradTex.Apply(false);
                }
                GUI.DrawTexture(bar, gradTex);
            }
            ShapeColor(s); // gradSel을 범위 안으로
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
                    paint.EditShape(s.Gradient(st.ToArray(), s.Angle), "stop");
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
                    add.Insert(i, PaintShape.At(s.Stops, p));
                    gradSel = i;
                    paint.EditShape(s.Gradient(add.ToArray(), s.Angle), "stop");
                    return;
                }
                // 옆 색을 넘어가지는 않아요
                var st = (PaintStop[])s.Stops.Clone();
                var q = st[gradSel];
                q.P = Mathf.Clamp(p, gradSel > 0 ? st[gradSel - 1].P : 0, gradSel < st.Length - 1 ? st[gradSel + 1].P : 1);
                if (q.P == st[gradSel].P) return;
                st[gradSel] = q;
                paint.EditShape(s.Gradient(st, s.Angle), "stop");
            });
            y += 26;
            s = paint.Cur.Shape;
            float a0 = Mathf.Round(s.Angle), a = a0;
            PSlide(e, "ga", "각도", x, ref y, w, ref a, 0, 360, true, "°", true);
            if (a != a0) paint.EditShape(s.Gradient(s.Stops, a), "angle");
        }
        Color32 PenColor { get { return Color.HSVToRGB(pHue, pSat, pVal); } }

        void UsePicker()
        {
            if (ptool != PT.Pick) pickBack = ptool == PT.Shape ? PT.Shape : PT.Pen;
            ptool = PT.Pick;
        }

        void Picked(Color32 c)
        {
            if (ptool == PT.Pick) ptool = pickBack;
            var s = paint.Cur.Shape;
            if (ptool == PT.Shape && s != null && paint.Cur.Visible)
            {
                PaintTheShape(s, c);
                paint.Seal();
            }
            SetPen(c);
        }

        PaintShape NewShape(string kind, float x, float y, float w, float h)
        {
            var c = PenColor;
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

            var s = paint.Cur.Visible ? paint.Cur.Shape : null;
            if (cornerOf != paint.Cur || s == null) { corners.Clear(); cornerOf = paint.Cur; gradSel = 0; }
            if (s != null || shapeKind == "star" || shapeKind == "poly") { SidesRow(x, y, w, s); y += 32; s = s != null ? paint.Cur.Shape : null; }
            if (s != null)
            {
                float v = 0;
                for (int i = 0; i < s.Round.Length; i++) if (corners.Count == 0 || corners.Contains(i)) v = Mathf.Max(v, s.Round[i]);
                float v0 = v = Mathf.Round(v * 100);
                PSlide(e, "sr", "라운딩", x, ref y, w, ref v, 0, 100, true, "%", true);
                if (v != v0) paint.EditShape(s.Rounded(v / 100f, corners), "round");
                Ui.Text(Ui.R(x, y - 4, w - 58, 20), corners.Count == 0 ? Loc.T("Ctrl+클릭: 모서리 고르기") : Loc.F("고른 모서리 {0}개만", corners.Count), 11, corners.Count == 0 ? Ui.Dim : Ui.Value);
                if (corners.Count > 0 && PBtn(x + w - 52, y - 4, 52, 20, "전체", false, true)) corners.Clear();
                y += 24;
                // 다른 도형을 고르거나 되돌렸으면 그 색으로 맞춰요
                GradRows(e, x, ref y, w);
                s = paint.Cur.Shape;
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

        /// <summary>각의 수: 숫자를 적거나 -/+. 적는 동안 바로 바뀌어요.</summary>
        void SidesRow(float x, float y, float w, PaintShape s)
        {
            int n = s != null ? s.N : shapeKind == "star" ? starN : polyN;
            bool star = s != null ? s.Kind == "star" : shapeKind == "star";
            Ui.Text(Ui.R(x, y, 70, 24), star ? "몇 각 별" : "몇 각형", 12, Ui.Label);
            if (PBtn(x + w - 112, y, 26, 24, "-", false, n > PaintShape.MinN && !paint.Busy)) { CommitEditIfAny(); SetSides(s, n - 1); paint.Seal(); return; }
            if (PBtn(x + w - 26, y, 26, 24, "+", false, n < PaintShape.MaxN && !paint.Busy)) { CommitEditIfAny(); SetSides(s, n + 1); paint.Seal(); return; }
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
            if (editId != SidesId) return false;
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
            return l.Visible && l.Shape != null && x >= 0 && y >= 0 && x < st.W && y < st.H && l.Doc.Px[(y * st.W + x) * 4 + 3] > 0;
        }

        void ShapeDown(Event e, Vector2 m, Vector2 q)
        {
            if (e.control || e.command)
            {
                // 모서리 고르기. 고른 도형이 없으면 누른 자리의 도형부터
                if (paint.Cur.Shape == null || !paint.Cur.Visible) PickShapeAt(q);
                var s = paint.Cur.Visible ? paint.Cur.Shape : null;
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
            var cur = paint.Cur.Visible ? paint.Cur.Shape : null;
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
            if (pDrag != 8) paint.CommitShape(shapeFrom);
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
