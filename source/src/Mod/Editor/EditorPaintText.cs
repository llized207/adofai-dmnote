// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>그림판의 텍스트 도구. 텍스트 하나가 레이어 하나예요. 글자를 골라 떼어 내거나 여러 텍스트를 이어 붙일 수 있어요.</summary>
    public sealed partial class EditorWindow
    {
        readonly HashSet<PaintLayer> textSel = new HashSet<PaintLayer>(); // 같이 고른 텍스트들
        readonly HashSet<int> charSel = new HashSet<int>();               // charOf에서 고른 글자
        PaintLayer charOf;
        PaintLayer[] tdLs = new PaintLayer[0]; PaintShape[] tdFrom = new PaintShape[0]; // 끌기 시작할 때
        bool tdMoved, tdSplit; int tdGrip; Vector2 tdEnd;
        static string textFont = "Pretendard Variable"; static int textWeight = 700;

        PaintShape CurText { get { return paint.Cur.Visible && paint.Cur.Shape != null && paint.Cur.Shape.IsText ? paint.Cur.Shape : null; } }

        /// <summary>고치면 같이 바뀔 레이어들 (지금 레이어가 맨 앞).</summary>
        PaintLayer[] SelLayers()
        {
            var o = new List<PaintLayer> { paint.Cur };
            if (CurText != null && textSel.Contains(paint.Cur))
                foreach (var l in paint.Layers) if (l != paint.Cur && textSel.Contains(l) && l.Visible && l.Shape != null && l.Shape.IsText) o.Add(l);
            return o.ToArray();
        }

        /// <summary>없어진 레이어·바뀐 글자를 고른 것에서 빼요.</summary>
        void SyncText()
        {
            textSel.RemoveWhere(l => l.Shape == null || !l.Shape.IsText || !paint.Layers.Contains(l));
            if (CurText == null || !textSel.Contains(paint.Cur)) textSel.Clear();
            if (CurText != null) textSel.Add(paint.Cur);
            if (charOf != paint.Cur || CurText == null) { charSel.Clear(); charOf = paint.Cur; }
            else { int n = CurText.Chars.Count; charSel.RemoveWhere(i => i >= n); }
        }

        static string TextTitle(PaintLayer l)
        {
            string t = l.Shape.Text.Replace('\n', ' ').Trim();
            return t.Length == 0 ? l.Name : t.Length > 12 ? t.Substring(0, 12) + "…" : t;
        }

        string TextTip()
        {
            return charSel.Count > 0 ? "고른 글자를 끌면 떼어져요 · Esc: 고르기 취소" : textSel.Count > 1 ? "끌면 같이 옮겨져요 · [연결]을 누르면 하나로 이어져요"
                : "빈 곳부터 끌기: 글자 고르기 · Ctrl+클릭: 여러 개 고르기 · 모서리 끌기: 모양 바꾸기";
        }

        // ── 저장 ──
        static PaintShape ReadText(Dictionary<string, object> o)
        {
            FontLib.SetupText(); // 글꼴을 찾을 수 있게 먼저
            PaintShape s = null;
            var ps = J.Arr(o, "parts");
            if (ps != null && ps.Count > 0)
            {
                var ls = new List<PaintShape>();
                foreach (var p in ps) { var d = p as Dictionary<string, object>; var q = ReadShape(d); if (q != null && q.IsText) ls.Add(q.Ranked((int)J.Num(d, "rank", 0))); }
                if (ls.Count > 0) s = PaintShape.FromParts(ls, J.Num(o, "x", 0), J.Num(o, "y", 0));
            }
            if (s == null) s = PaintShape.NewText(J.Str(o, "text") ?? "", J.Str(o, "font"), (int)J.Num(o, "weight", 400), J.Num(o, "size", 40), J.Num(o, "spacing", 0), J.Num(o, "x", 0), J.Num(o, "y", 0), new PaintFill(255, 255, 255));
            var b = J.Arr(o, "bend");
            if (b == null || b.Count != 8) return s;
            var u = new float[8];
            for (int i = 0; i < 8; i++) u[i] = Convert.ToSingle(b[i]);
            return s.BendBy(u);
        }

        static void WriteText(Dictionary<string, object> o, PaintShape s)
        {
            o.Remove("round"); o.Remove("sides"); o.Remove("width"); o.Remove("height");
            o["text"] = s.Text; o["font"] = s.Font ?? ""; o["weight"] = (double)s.Weight; o["size"] = (double)s.Size; o["spacing"] = (double)s.Spacing;
            if (s.Joined)
            {
                var ps = new List<object>();
                foreach (var p in s.Parts) { var d = WriteShape(p); if (p.Rank != 0) d["rank"] = (double)p.Rank; ps.Add(d); }
                o["parts"] = ps;
            }
            if (s.BendRatio == null) return;
            var b = new List<object>();
            foreach (var v in s.BendRatio) b.Add(Math.Round(v, 5));
            o["bend"] = b;
        }

        // ── 만들기·분리·연결 ──
        void AddText(Vector2? at)
        {
            float size = Mathf.Clamp(Mathf.Round(paint.H * 0.18f), 16, 160);
            var c = PenColor;
            var cur = CurText;
            if (cur != null) c = new Color32(cur.R, cur.G, cur.B, 255);
            var s = PaintShape.NewText(Loc.T("텍스트"), textFont, textWeight, size, 0, 0, 0, new PaintFill(c.r, c.g, c.b));
            var p = at ?? new Vector2(Mathf.Clamp(pvx, 0, paint.W), Mathf.Clamp(pvy, 0, paint.H));
            s = s.Box(Mathf.Round(p.x - s.W / 2), Mathf.Round(p.y - s.H / 2), 0, 0);
            if (!paint.AddShape(s, paint.NextName(k => Loc.T("텍스트") + " " + k))) { Toast("레이어가 가득 찼어요. 레이어를 합치거나 지워 주세요"); return; }
            textSel.Clear(); charSel.Clear();
            shapeTab = 0; ptool = PT.Text; textFocus = true;
        }

        /// <summary>고른 글자를 떼어 내요. 떼어 낸 텍스트들이 골라져요.</summary>
        bool SplitText()
        {
            var s = CurText;
            if (s == null || charOf != paint.Cur || charSel.Count == 0) return false;
            var picked = new List<PaintShape>();
            var parts = s.Split(charSel, picked);
            if (parts.Count < 2 || picked.Count == 0) { charSel.Clear(); return picked.Count > 0; } // 전부 고른 것: 그대로 옮기면 돼요
            var names = new List<string>();
            int k = 1;
            foreach (var p in parts) { while (paint.Layers.Exists(l => l.Name == Loc.T("텍스트") + " " + k)) k++; names.Add(Loc.T("텍스트") + " " + k++); }
            var made = new List<PaintLayer>();
            if (!paint.Replace(new List<PaintLayer> { paint.Cur }, parts, names, made)) { Toast("레이어가 가득 찼어요. 레이어를 합치거나 지워 주세요"); return false; }
            charSel.Clear(); textSel.Clear();
            foreach (var l in made) if (picked.Contains(l.Shape)) { textSel.Add(l); paint.Active = paint.Layers.IndexOf(l); }
            charOf = paint.Cur;
            return true;
        }

        void JoinTexts()
        {
            var ls = new List<PaintLayer>(SelLayers());
            if (ls.Count < 2) return;
            ls.Sort((a, b) => paint.Layers.IndexOf(a).CompareTo(paint.Layers.IndexOf(b))); // 뒤에 있는 것부터
            var sh = new List<PaintShape>();
            // 불투명도가 서로 다르면 색에 넣어서 보이는 그대로
            bool even = ls.TrueForAll(l => l.Opacity == ls[0].Opacity);
            foreach (var l in ls) sh.Add(even ? l.Shape : l.Shape.Faded(l.Opacity));
            var made = new List<PaintLayer>();
            if (!paint.Replace(ls, new List<PaintShape> { PaintShape.Join(sh) }, new List<string> { ls[0].Name }, made, even ? ls[0].Opacity : 1)) return;
            textSel.Clear(); charSel.Clear();
        }

        // ── 글자 칸 ──
        const string TextCtl = "paint_text", FontCtl = "paint_fsearch";
        bool textFocus; Rect textRect;
        GUIStyle areaStyle; int areaStyleVer = -1;

        /// <summary>글자를 적는 중이면 단축키를 막아요.</summary>
        bool TextTyping(Event e)
        {
            string f = GUI.GetNameOfFocusedControl();
            if (f != TextCtl && f != FontCtl) return false;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape || e.type == EventType.MouseDown && !textRect.Contains(e.mousePosition))
            {
                GUI.FocusControl(null);
                paint.Seal();
                if (e.type == EventType.KeyDown) e.Use();
                return e.type == EventType.Used;
            }
            return e.type == EventType.KeyDown;
        }

        GUIStyle AreaStyle(bool wrap)
        {
            if (areaStyle == null || areaStyleVer != Ui.FontVersion)
            {
                areaStyleVer = Ui.FontVersion;
                areaStyle = new GUIStyle(GUI.skin.textArea);
                if (Ui.UiFont != null) areaStyle.font = Ui.UiFont;
                areaStyle.normal.background = areaStyle.focused.background = areaStyle.hover.background = areaStyle.active.background = null;
                areaStyle.padding = new RectOffset(0, 0, 0, 0);
            }
            areaStyle.wordWrap = wrap;
            areaStyle.alignment = wrap ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            areaStyle.fontSize = Mathf.RoundToInt(13 * K);
            areaStyle.normal.textColor = areaStyle.focused.textColor = areaStyle.hover.textColor = areaStyle.active.textColor = Ui.Value;
            return areaStyle;
        }

        void TextPanel(Event e, float x, float y, float w)
        {
            SyncText();
            var s = CurText;
            if (paintFonts && s != null) { FontPanel(e, x, y, w); return; }
            paintFonts = false;
            bool free = !paint.Busy && pDrag == 0;
            if (PBtn(x, y, 60, 28, "추가", s == null, free)) { AddText(null); return; }
            if (PBtn(x + 64, y, 60, 28, "분리", charSel.Count > 0, free && s != null && charSel.Count > 0)) { SplitText(); return; }
            if (PBtn(x + 128, y, 60, 28, "연결", textSel.Count > 1, free && textSel.Count > 1)) { JoinTexts(); return; }
            y += 36;
            StyleTabBar(x, ref y, "글자");
            if (shapeTab != 0) { StyleTabs(e, x, y, w, s, "텍스트를 먼저 골라 주세요"); return; }
            if (s == null) { Ui.Text(Ui.R(x, y, w, 40), "[추가]를 누르거나 캔버스의 텍스트를 눌러 주세요", 11.5f, Ui.Dim); return; }

            // 글자
            var box = Ui.R(x, y, w, 50);
            bool focused = GUI.GetNameOfFocusedControl() == TextCtl;
            Ui.Box(box, Ui.Pill, 6, focused ? Ui.Accent : (Color?)null, focused ? 1 : 0);
            textRect = Ui.R(x + 7, y + 5, w - 14, 40);
            if (!Ui.Blocked || focused)
            {
                GUI.SetNextControlName(TextCtl);
                string nt = GUI.TextArea(textRect, s.Text, 300, AreaStyle(true));
                if (nt != s.Text)
                {
                    charSel.Clear();
                    paint.EditShape(s.Typed(nt, s.Font, s.Weight, s.Size, s.Spacing), "text");
                    s = CurText;
                }
                if (focused) TextFieldSelection(s);
                if (textFocus && e.type == EventType.Repaint) { GUI.FocusControl(TextCtl); textFocus = false; }
            }
            y += 58;

            // 폰트
            var fr = Ui.R(x, y, w, 26);
            Ui.Box(fr, !Ui.Blocked && Ui.Hover(fr) ? Ui.PillHover : Ui.Pill, 6);
            Ui.TextFit(Ui.R(x + 9, y, w - 34, 26), string.IsNullOrEmpty(s.Font) ? "Pretendard Variable" : s.Font, 12, Ui.Value);
            Ui.IconAt(Ui.R(x + w - 19, y + 8, 10, 10), "chevron", Ui.Dim);
            if (Ui.Click(fr)) { paintFonts = true; fontRow = 0; paintFontQ = ""; return; }
            y += 34;

            float hw = w / 2 - 7, x2 = x + w / 2 + 7, y2 = y;
            float size = Mathf.Round(s.Size), wt = s.Weight, sp = Mathf.Round(s.Spacing), op = Mathf.Round(paint.Cur.Opacity * 100), v;
            v = size; PSlide(e, "tz", "크기", x, ref y, hw, ref v, 4, 400, true, "px");
            if (v != size) EditSh(q => q.Typed(q.Text, q.Font, q.Weight, v, q.Spacing), "size");
            v = wt; PSlide(e, "tw", "두께", x2, ref y2, hw, ref v, 100, 900, true, "", true);
            if (v != wt) { textWeight = Mathf.RoundToInt(v); EditSh(q => q.Typed(q.Text, q.Font, textWeight, q.Size, q.Spacing), "weight"); }
            y2 = y;
            v = sp; PSlide(e, "ts", "글자 간격", x, ref y, hw, ref v, -50, 200, true, "%", true);
            if (v != sp) EditSh(q => q.Typed(q.Text, q.Font, q.Weight, q.Size, v), "spacing");
            v = op; PSlide(e, "to", "불투명도", x2, ref y2, hw, ref v, 0, 100, true, "%", true);
            if (v != op) paint.SetOpacity(v / 100f, SelLayers());

            // 위치 (고른 텍스트가 여러 개면 같이 옮겨져요)
            s = CurText;
            var qd = s.Quad();
            float l = Mathf.Min(Mathf.Min(qd[0], qd[2]), Mathf.Min(qd[4], qd[6])), b = Mathf.Max(Mathf.Max(qd[1], qd[3]), Mathf.Max(qd[5], qd[7]));
            Ui.Text(Ui.R(x, y, 40, 24), "위치", 12, Ui.Label);
            PosField("paint_tx", "X", x + 40, y, 70, l, paint.W, d => EditSh(q => q.Box(q.X + d, q.Y, 0, 0), "px"));
            PosField("paint_ty", "Y", x + 118, y, 70, paint.H - b, paint.H, d => EditSh(q => q.Box(q.X, q.Y - d, 0, 0), "py")); // 캔버스 왼쪽 아래가 0, 위가 플러스
            y += 48;
            if (s.Warped && PBtn(x, y, w, 24, "모양 되돌리기", false, free)) { EditSh(q => q.BendBy(null), "unbend"); paint.Seal(); }
        }

        /// <summary>글자 칸에서 드래그한 부분을 캔버스의 글자 고르기와 맞춰요.</summary>
        void TextFieldSelection(PaintShape s)
        {
            var te = GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
            if (te == null || GUIUtility.keyboardControl == 0) return;
            int a = Mathf.Min(te.cursorIndex, te.selectIndex), b = Mathf.Max(te.cursorIndex, te.selectIndex);
            charSel.Clear();
            if (b <= a) return;
            var cs = s.Chars;
            for (int i = 0; i < cs.Count; i++) if (cs[i].At >= a && cs[i].At < b) charSel.Add(i);
            if (charSel.Count == cs.Count) charSel.Clear(); // 전체 선택은 글자를 고른 게 아니에요
        }

        void PosField(string id, string name, float x, float y, float w, float val, float max, Action<float> move)
        {
            float sv = Mathf.RoundToInt(val), sv0 = sv;
            PBar(Event.current, id, x + 2, y + 33, w - 4, ref sv, 0, Mathf.Max(1, max), true, true);
            if (sv != sv0) { CommitEditIfAny(); move(sv - val); return; }
            var r = Ui.R(x, y, w, 24);
            bool on = editId == id;
            if (on) sidesRect = r;
            Ui.Box(r, Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
            Ui.Text(Ui.R(x + 7, y, 14, 24), name, 11, Ui.Dim);
            TextField(id, Ui.R(x + 18, y, w - 22, 24), Mathf.RoundToInt(val).ToString(), null);
            if (editId != id) return;
            if (!on) { editBuf = ""; sidesRect = r; return; }
            int v;
            if (int.TryParse(editBuf, out v) && Mathf.Abs(v) < 10000 && v != Mathf.RoundToInt(val)) move(v - val);
        }

        // ── 폰트 고르기 ──
        bool paintFonts, fontOs; int fontRow; string paintFontQ = "";
        readonly List<KeyValuePair<string, bool>> fontRows = new List<KeyValuePair<string, bool>>(); // 이름, 윈도우 폰트인지

        void FontPanel(Event e, float x, float y, float w)
        {
            var s = CurText;
            var back = Ui.R(x, y, 90, 24);
            Ui.IconAt(Ui.R(x, y + 4, 16, 16), "back", Ui.Icon);
            Ui.Text(Ui.R(x + 20, y, 80, 24), "폰트", 13, Ui.Value, TextAnchor.MiddleLeft, true);
            if (Ui.Click(back)) { paintFonts = false; GUI.FocusControl(null); return; }
            if (PBtn(x + w - 74, y, 74, 24, "폰트 추가", false, !FilePicker.IsOpen))
                FilePicker.OpenFor(Main.PresetDir, Loc.T("폰트") + " (*.ttf;*.otf)\0*.ttf;*.otf\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("폰트 파일 선택"), path => { AddLocalFont(path, -99, -1); fontOs = false; });
            y += 32;
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.R(x + i * (w / 2 + 2), y, w / 2 - 2, 24);
                bool on = fontOs == (i == 1);
                Ui.Box(r, on ? Ui.TabSel : !Ui.Blocked && Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                Ui.Text(r, i == 0 ? "프리셋" : Plat.Mac ? "설치된 폰트" : "윈도우 폰트", 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                if (!on && Ui.Click(r)) { fontOs = i == 1; fontRow = 0; }
            }
            y += 30;
            var sr = Ui.R(x, y, w, 26);
            bool focused = GUI.GetNameOfFocusedControl() == FontCtl;
            Ui.Box(sr, Ui.Pill, 6, focused ? Ui.Accent : (Color?)null, focused ? 1 : 0);
            Ui.IconAt(Ui.R(x + 8, y + 7, 12, 12), "search", Ui.Dim);
            textRect = Ui.R(x + 26, y, w - 32, 26);
            if (!focused && paintFontQ.Length == 0) Ui.Text(textRect, "검색", 12, Ui.Dim);
            if (!Ui.Blocked || focused)
            {
                GUI.SetNextControlName(FontCtl);
                string nq = GUI.TextField(textRect, paintFontQ, 60, AreaStyle(false));
                if (nq != paintFontQ) { paintFontQ = nq; fontRow = 0; }
            }
            y += 32;

            fontRows.Clear();
            string fq = paintFontQ.Trim();
            if (fontOs)
            {
                var os = FontLib.TextFamilies();
                if (os == null) Ui.Text(Ui.R(x, y, w, 24), "폰트를 읽는 중이에요…", 12, Ui.Dim, TextAnchor.MiddleCenter);
                else foreach (var n in os) if (fq.Length == 0 || n.IndexOf(fq, StringComparison.OrdinalIgnoreCase) >= 0) fontRows.Add(new KeyValuePair<string, bool>(n, true));
            }
            else
                foreach (var it in FontLib.PresetFonts(ov.CurrentPreset))
                    if (fq.Length == 0 || it.Display.IndexOf(fq, StringComparison.OrdinalIgnoreCase) >= 0 || it.Name.IndexOf(fq, StringComparison.OrdinalIgnoreCase) >= 0) fontRows.Add(new KeyValuePair<string, bool>(it.Name, false));

            const float RowH = 29;
            int vis = Mathf.Max(1, Mathf.FloorToInt((WH - 8 - y) / RowH));
            fontRow = Mathf.Clamp(fontRow, 0, Mathf.Max(0, fontRows.Count - vis));
            var box = Ui.R(x, y, w, vis * RowH);
            if (!Ui.Blocked && e.type == EventType.ScrollWheel && box.Contains(e.mousePosition)) { fontRow = Mathf.Clamp(fontRow + (e.delta.y > 0 ? 3 : -3), 0, Mathf.Max(0, fontRows.Count - vis)); e.Use(); }
            for (int i = fontRow; i < Mathf.Min(fontRows.Count, fontRow + vis); i++)
            {
                string n = fontRows[i].Key;
                var r = Ui.R(x, y + (i - fontRow) * RowH, w - 6, RowH - 2);
                bool on = FontLib.Norm(string.IsNullOrEmpty(s.Font) ? "Pretendard Variable" : s.Font) == FontLib.Norm(n);
                Ui.Box(r, on ? Ui.Hex("#3a2f5c") : !Ui.Blocked && Ui.Hover(r) ? Ui.Hex("#28282b") : Ui.Card, 6);
                var tr = Ui.R(x + 9, y + (i - fontRow) * RowH, w - 22, RowH - 2);
                var col = on ? Ui.Value : Ui.Label;
                if (fontRows[i].Value) Ui.TextFont(tr, n, 13, col, FontLib.Os(n), false);
                else
                {
                    bool rb; OutlineFont of;
                    var f = FontLib.Get(n, 400, out rb, out of);
                    string show = n;
                    foreach (var it in FontLib.PresetFonts(ov.CurrentPreset)) if (it.Name == n) { show = it.Display; break; }
                    if (of != null) Ui.TextOutline(tr, show, 13, col, of); else Ui.TextFont(tr, show, 13, col, f, false);
                }
                if (Ui.Click(r)) { textFont = n; EditSh(q => q.Typed(q.Text, n, q.Weight, q.Size, q.Spacing), "font"); paint.Seal(); }
            }
            if (fontRows.Count > vis)
            {
                float h = vis * RowH - 2, th = Mathf.Max(16, h * vis / fontRows.Count);
                Ui.Box(Ui.R(x + w - 3, y + (h - th) * fontRow / (fontRows.Count - vis), 3, th), Ui.PillHover, 1.5f);
            }
        }

        // ── 캔버스 ──
        PaintLayer TextAt(Vector2 q)
        {
            // 고른 것 먼저, 그다음 위에서부터
            if (CurText != null && PaintShape.Inside(CurText.Quad(), q.x, q.y)) return paint.Cur;
            for (int i = paint.Layers.Count - 1; i >= 0; i--)
            {
                var l = paint.Layers[i];
                if (l.Visible && l.Shape != null && l.Shape.IsText && PaintShape.Inside(l.Shape.Quad(), q.x, q.y)) return l;
            }
            return null;
        }

        static Vector2 QuadPt(float[] q, int i) { return new Vector2(q[i * 2], q[i * 2 + 1]); }
        static Vector2 QuadMid(float[] q, int i) { return (QuadPt(q, i) + QuadPt(q, (i + 1) % 4)) / 2; }

        void TextDown(Event e, Vector2 m, Vector2 q)
        {
            SyncText();
            tdMoved = tdSplit = false; tdEnd = q;
            var hit = TextAt(q);
            if (e.control || e.command)
            {
                // Ctrl+클릭: 같이 고르기 / 빼기
                if (hit == null) return;
                // 겹쳐 있으면 아직 안 고른 것부터
                foreach (var l in paint.Layers) if (!textSel.Contains(l) && l.Visible && l.Shape != null && l.Shape.IsText && PaintShape.Inside(l.Shape.Quad(), q.x, q.y)) hit = l;
                charSel.Clear();
                if (hit == paint.Cur && textSel.Count > 1)
                {
                    textSel.Remove(hit);
                    foreach (var l in textSel) { paint.Active = paint.Layers.IndexOf(l); break; }
                }
                else if (hit != paint.Cur && !textSel.Remove(hit)) { textSel.Add(hit); paint.Active = paint.Layers.IndexOf(hit); }
                charOf = paint.Cur;
                return;
            }
            var cur = CurText;
            shapeFrom = cur;
            if (cur != null && textSel.Count <= 1 && !e.shift || cur != null && textSel.Count <= 1 && e.shift && NearGrip(cur, m) >= 0)
            {
                int g = NearGrip(cur, m);
                if (g >= 0) { tdGrip = g % 4; pDrag = g < 4 ? 13 : 14; return; }
            }
            if (!e.shift && cur != null && charSel.Count > 0)
                foreach (int i in charSel) if (PaintShape.Inside(cur.CharQuad(i), q.x, q.y)) { tdSplit = true; StartMove(); return; }
            if (hit != null && !e.shift)
            {
                if (!textSel.Contains(hit)) textSel.Clear();
                textSel.Add(hit); charSel.Clear();
                paint.Active = paint.Layers.IndexOf(hit); charOf = hit;
                if (e.clickCount == 2) { shapeTab = 0; textFocus = true; return; }
                StartMove();
                return;
            }
            pDrag = 12;
        }

        int NearGrip(PaintShape s, Vector2 m)
        {
            var q = s.Quad();
            for (int i = 0; i < 4; i++) { var p = QuadPt(q, i); if (Vector2.Distance(m, PToScr(p.x, p.y)) <= 10 * K) return i; }
            for (int i = 0; i < 4; i++) { var p = QuadMid(q, i); if (Vector2.Distance(m, PToScr(p.x, p.y)) <= 8 * K) return 4 + i; }
            return -1;
        }

        void StartMove()
        {
            tdLs = SelLayers();
            tdFrom = new PaintShape[tdLs.Length];
            for (int i = 0; i < tdLs.Length; i++) tdFrom[i] = tdLs[i].Shape;
            pDrag = 11;
        }

        void TextDrag(Event e, Vector2 m, Vector2 n)
        {
            var s = PToImg(pStart);
            float dx = n.x - s.x, dy = n.y - s.y;
            if (pDrag == 11)
            {
                if (!tdMoved && (m - pStart).magnitude < 4 * K) return;
                if (!tdMoved && tdSplit)
                {
                    // 고른 글자를 떼어 내서 그것만 옮겨요
                    if (!SplitText()) { pDrag = 0; return; }
                    StartMove();
                }
                tdMoved = true;
                if (e.shift) { if (Mathf.Abs(dx) > Mathf.Abs(dy)) dy = 0; else dx = 0; }
                var to = new PaintShape[tdLs.Length];
                for (int i = 0; i < to.Length; i++) to[i] = tdFrom[i].Box(tdFrom[i].X + Mathf.Round(dx), tdFrom[i].Y + Mathf.Round(dy), 0, 0);
                paint.LiveShapes(tdLs, to);
                return;
            }
            if (pDrag == 12) { tdEnd = n; if ((m - pStart).magnitude >= 4 * K) { tdMoved = true; Marquee(s, n); } return; }

            // 모서리: 그 모서리만 (Shift: 비율 그대로 크기), 변: 그 변만
            var q = shapeFrom.Quad();
            if (pDrag == 13)
            {
                if (e.shift)
                {
                    var o = QuadPt(q, (tdGrip + 2) % 4); var c = QuadPt(q, tdGrip) - o;
                    float k = Mathf.Max(0.05f, Vector2.Dot(c + new Vector2(dx, dy), c) / Mathf.Max(1e-3f, c.sqrMagnitude));
                    for (int i = 0; i < 4; i++) { q[i * 2] = o.x + (q[i * 2] - o.x) * k; q[i * 2 + 1] = o.y + (q[i * 2 + 1] - o.y) * k; }
                }
                else { q[tdGrip * 2] += dx; q[tdGrip * 2 + 1] += dy; }
            }
            else
            {
                int a = tdGrip, b = (tdGrip + 1) % 4;
                if (tdGrip % 2 == 0) { q[a * 2 + 1] += dy; q[b * 2 + 1] += dy; } else { q[a * 2] += dx; q[b * 2] += dx; }
            }
            if (Warp.Ok(q)) paint.LiveShape(shapeFrom.Bend(q)); // 뒤집히거나 접히는 모양이면 멈춰요
        }

        /// <summary>끌어서 그린 네모 안의 글자 고르기. 한 텍스트의 일부면 글자를, 아니면 텍스트들을 골라요.</summary>
        void Marquee(Vector2 a, Vector2 b)
        {
            var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            textSel.Clear(); charSel.Clear();
            var hits = new List<int>(); PaintLayer one = null; int found = 0;
            foreach (var l in paint.Layers)
            {
                if (!l.Visible || l.Shape == null || !l.Shape.IsText) continue;
                hits.Clear();
                for (int i = 0; i < l.Shape.Chars.Count; i++)
                {
                    var q = l.Shape.CharQuad(i);
                    if (TouchChar(r, QuadPt(q, 0), QuadPt(q, 1), QuadPt(q, 2), QuadPt(q, 3))) hits.Add(i);
                }
                if (hits.Count == 0) continue;
                found++; one = l;
                textSel.Add(l);
                charSel.Clear();
                if (hits.Count < l.Shape.Chars.Count) foreach (int i in hits) charSel.Add(i);
            }
            if (found > 1) charSel.Clear();
            if (one != null) { paint.Active = paint.Layers.IndexOf(one); charOf = one; }
        }

        void TextUp(Vector2 m)
        {
            if (pDrag == 11) { if (tdMoved) paint.CommitShapes(tdLs, tdFrom); else if (tdSplit) charSel.Clear(); }
            else if (pDrag == 12)
            {
                if (tdMoved) return;
                bool any = paint.Layers.Exists(l => l.Shape != null && l.Shape.IsText);
                charSel.Clear();
                if (!any) { pDrag = 0; AddText(PToImg(m)); }
                else if (textSel.Count > 1) { textSel.Clear(); textSel.Add(paint.Cur); }
            }
            else paint.CommitShape(shapeFrom);
        }

        void TextCancel()
        {
            if (pDrag == 11) { if (tdMoved) paint.LiveShapes(tdLs, tdFrom); }
            else if (pDrag == 12) { charSel.Clear(); }
            else paint.LiveShape(shapeFrom);
            pDrag = 0;
        }

        /// <summary>Esc: 고른 글자·여러 텍스트부터 풀어요.</summary>
        bool TextUnselect()
        {
            if (paintFonts) { paintFonts = false; return true; }
            if (charSel.Count > 0) { charSel.Clear(); return true; }
            if (textSel.Count > 1) { textSel.Clear(); return true; }
            return false;
        }

        bool TextKey(Event e)
        {
            if (CurText == null) return false;
            int dx = e.keyCode == KeyCode.LeftArrow ? -1 : e.keyCode == KeyCode.RightArrow ? 1 : 0, dy = e.keyCode == KeyCode.UpArrow ? -1 : e.keyCode == KeyCode.DownArrow ? 1 : 0;
            if (dx != 0 || dy != 0)
            {
                int k = e.shift ? 10 : 1;
                EditSh(q => q.Box(q.X + dx * k, q.Y + dy * k, 0, 0), "nudge");
                return true;
            }
            if (e.keyCode != KeyCode.Delete) return false;
            if (!paint.Replace(new List<PaintLayer>(SelLayers()), new List<PaintShape>(), new List<string>(), null)) Toast("레이어는 하나는 남아 있어야 해요");
            return true;
        }

        void QuadLine(Rect view, float[] q, bool img = true)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                GL.Color(pass == 0 ? new Color(0, 0, 0, 0.6f) : Ui.Accent);
                var o = pass == 0 ? Vector2.one : Vector2.zero;
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; PLine(view, (img ? PToScr(q[i * 2], q[i * 2 + 1]) : QuadPt(q, i)) + o, (img ? PToScr(q[j * 2], q[j * 2 + 1]) : QuadPt(q, j)) + o); }
            }
        }

        /// <summary>고른 글자: 노란 테두리 + 빗금 (GL.LINES 안에서).</summary>
        static void HatchQuad(Rect view, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            GL.Color(new Color(1f, 0.85f, 0.3f, 0.9f));
            PLine(view, a, b); PLine(view, b, c); PLine(view, c, d); PLine(view, d, a);
            GL.Color(new Color(1f, 0.85f, 0.3f, 0.35f));
            int n = Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(a, d) / 2), 2, 400);
            for (int k = 1; k < n; k++) PLine(view, Vector2.Lerp(a, d, k / (float)n), Vector2.Lerp(b, c, k / (float)n));
        }

        /// <summary>글자의 가운데 부분에 네모가 닿았는지 (얇게 가로로 끌어도, 옆 글자에 살짝 걸쳐도 잘 골라지게).</summary>
        static bool TouchChar(Rect r, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var m = (a + b + c + d) / 4;
            float hw = Mathf.Max(Mathf.Abs((b + c - a - d).x) / 4, 0.5f) * 0.4f, hh = Mathf.Max(Mathf.Abs((c + d - a - b).y) / 4, 0.5f) * 0.9f;
            return r.xMax >= m.x - hw && r.xMin <= m.x + hw && r.yMax >= m.y - hh && r.yMin <= m.y + hh;
        }

        void TextLines(Rect view)
        {
            var cur = CurText;
            foreach (var l in SelLayers()) if (l.Visible && l.Shape != null && l.Shape.IsText) QuadLine(view, l.Shape.Quad());
            if (cur != null && charOf == paint.Cur)
                foreach (int i in charSel)
                {
                    if (i >= cur.Chars.Count) continue;
                    var q = cur.CharQuad(i);
                    HatchQuad(view, PToScr(q[0], q[1]), PToScr(q[2], q[3]), PToScr(q[4], q[5]), PToScr(q[6], q[7]));
                }
            if (pDrag == 12 && tdMoved)
            {
                var s = PToImg(pStart);
                QuadLine(view, new[] { s.x, s.y, tdEnd.x, s.y, tdEnd.x, tdEnd.y, s.x, tdEnd.y });
            }
        }

        void TextDots(Rect view)
        {
            var s = CurText;
            if (s == null || textSel.Count > 1) return;
            var q = s.Quad();
            for (int i = 0; i < 4; i++)
            {
                var p = QuadMid(q, i); Dot(view, PToScr(p.x, p.y), 7, 2, Color.white, Ui.Accent);
                p = QuadPt(q, i); Dot(view, PToScr(p.x, p.y), 11, 5.5f, Ui.Accent, Color.white);
            }
        }
    }
}
