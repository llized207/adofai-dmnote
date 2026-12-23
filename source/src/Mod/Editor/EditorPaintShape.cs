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
            return new PaintShape(J.Str(o, "kind"), J.Num(o, "x", 0), J.Num(o, "y", 0), J.Num(o, "width", 1), J.Num(o, "height", 1), rd,
                (byte)Mathf.RoundToInt(c.R * 255), (byte)Mathf.RoundToInt(c.G * 255), (byte)Mathf.RoundToInt(c.B * 255), (int)J.Num(o, "sides", 0));
        }

        static Dictionary<string, object> WriteShape(PaintShape s)
        {
            var rd = new List<object>();
            foreach (var v in s.Round) rd.Add(Math.Round(v, 3));
            return new Dictionary<string, object>
            {
                { "kind", s.Kind }, { "sides", (double)s.N }, { "x", (double)s.X }, { "y", (double)s.Y }, { "width", (double)s.W }, { "height", (double)s.H },
                { "round", rd }, { "color", "#" + s.R.ToString("x2") + s.G.ToString("x2") + s.B.ToString("x2") },
            };
        }

        // ── 색·스포이트 ──
        Color32 PenColor { get { return Color.HSVToRGB(pHue, pSat, pVal); } }

        void UsePicker()
        {
            if (ptool != PT.Pick) pickBack = ptool == PT.Shape ? PT.Shape : PT.Pen;
            ptool = PT.Pick;
        }

        void Picked(Color32 c)
        {
            if (ptool == PT.Pick) ptool = pickBack;
            SetPen(c);
            var s = paint.Cur.Shape;
            if (ptool == PT.Shape && s != null && paint.Cur.Visible)
            {
                paint.EditShape(s.Color(c.r, c.g, c.b), "color");
                paint.Seal();
            }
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
            if (cornerOf != paint.Cur || s == null) { corners.Clear(); cornerOf = paint.Cur; }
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
                s = paint.Cur.Shape;
                var c = PenColor;
                if (c.r != s.R || c.g != s.G || c.b != s.B) SetPen(new Color32(s.R, s.G, s.B, 255));
            }
            float h0 = pHue, s0 = pSat, v1 = pVal;
            PaintColor(e, x, w, ref y);
            if (s != null && (pHue != h0 || pSat != s0 || pVal != v1))
            {
                var c = PenColor;
                if (c.r != s.R || c.g != s.G || c.b != s.B) paint.EditShape(s.Color(c.r, c.g, c.b), "color");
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
