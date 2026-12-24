// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 그림판의 선택 도구: 그림의 일부를 골라 (여러 번 더해서) 옮기거나, 지우거나, 다른 레이어로 보내요.
    /// 고른 곳은 레이어와 상관없는 칸들이고, 옮기고 보내는 건 고른 레이어의 그림이에요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        const int SelDrag = -2, SelMove = -3; // pDrag: 고르는 중, 고른 곳을 옮기는 중
        static string selMode = "blob"; static int selOp; // 0 새로 1 더하기 2 빼기
        static float selTol = 0.15f;
        bool[] selMask; int[] selBox; int selCount; // 고른 곳과 그 둘레 네모
        Texture2D selTex; bool selUp; float selEdgeAt;
        int selDX, selDY, selOpNow;
        bool[] selBack; int selBackAt = -1; // 옮기기 전의 고른 곳 (되돌리면 같이 돌아가게)

        void SetSel(bool[] m)
        {
            selBox = null; selCount = 0;
            if (m != null)
            {
                int W = paint.W, x0 = W, y0 = paint.H, x1 = 0, y1 = 0;
                for (int i = 0; i < m.Length; i++)
                {
                    if (!m[i]) continue;
                    int x = i % W, y = i / W; selCount++;
                    if (x < x0) x0 = x; if (x >= x1) x1 = x + 1; if (y < y0) y0 = y; y1 = y + 1;
                }
                if (selCount > 0) selBox = new[] { x0, y0, x1, y1 };
            }
            selMask = selCount > 0 ? m : null; selUp = true; selDX = selDY = 0;
        }

        void ClearSel() { selMask = null; selBox = null; selCount = 0; selBack = null; selBackAt = -1; selDX = selDY = 0; if (selTex != null) { Destroy(selTex); selTex = null; } }

        /// <summary>새로 고른 m을 지금 것에 (새로 / 더하기 / 빼기).</summary>
        void PutSel(bool[] m)
        {
            if (m == null) return;
            if (selOpNow != 0)
            {
                var old = selMask ?? new bool[m.Length];
                for (int i = 0; i < m.Length; i++) m[i] = selOpNow == 1 ? old[i] || m[i] : old[i] && !m[i];
            }
            SetSel(m);
        }

        void SelDown(Event e, Vector2 q)
        {
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            bool inside = x >= 0 && y >= 0 && x < paint.W && y < paint.H;
            selOpNow = e.shift ? 1 : e.alt ? 2 : selOp;
            bool byKey = e.shift || e.alt;
            // 고른 곳 안을 끌면 옮기기 (Shift·Alt를 누르고 있으면 고르기)
            if (!byKey && selOp != 2 && inside && selMask != null && selMask[y * paint.W + x]) { if (LayerOn()) { pDrag = SelMove; selDX = selDY = 0; } return; }
            if (selMode == "rect" || selMode == "lasso") { cutPts = new List<float> { q.x, q.y }; pDrag = SelDrag; return; }
            if (!inside) { if (selOpNow == 0) SetSel(null); return; }
            if (!LayerOn()) return;
            var px = paint.Cur.Doc.Px;
            if (px[(y * paint.W + x) * 4 + 3] == 0)
            {
                if (selOpNow == 0) SetSel(null);
                if (paint.Layers.Count > 1 && FlatInk(x, y)) Toast(Loc.F("여기 그림은 다른 레이어에 있어요. 지금 고른 건 {0}이에요", paint.Cur.Name));
                return;
            }
            PutSel(selMode == "blob" ? Bucket.Blob(px, paint.W, paint.H, x, y) : Bucket.Region(px, paint.W, paint.H, x, y, selTol, true));
        }

        bool FlatInk(int x, int y) { Color32 c; return FlatAt(new Vector2(x + 0.5f, y + 0.5f), out c); }

        void SelDragTo(Event e, Vector2 m, Vector2 n)
        {
            var s = PToImg(pStart);
            if (pDrag == SelMove)
            {
                int dx = Mathf.RoundToInt(n.x - s.x), dy = Mathf.RoundToInt(n.y - s.y);
                if (e.shift) { if (Mathf.Abs(dx) > Mathf.Abs(dy)) dy = 0; else dx = 0; } // 똑바로
                if (dx == selDX && dy == selDY) return;
                selDX = dx; selDY = dy;
                paint.FloatTo(selMask, selBox, dx, dy);
            }
            else if (selMode == "lasso") { if ((m - pLast).sqrMagnitude >= 4) { cutPts.Add(n.x); cutPts.Add(n.y); } }
            else cutPts = PaintDoc.Shape("rect", Mathf.Min(s.x, n.x), Mathf.Min(s.y, n.y), Mathf.Abs(n.x - s.x), Mathf.Abs(n.y - s.y));
        }

        void SelUp()
        {
            if (pDrag == SelMove) { EndSelMove(true); return; }
            var pts = cutPts; cutPts = null;
            if (pts == null) return;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i + 1 < pts.Count; i += 2) { x0 = Mathf.Min(x0, pts[i]); x1 = Mathf.Max(x1, pts[i]); y0 = Mathf.Min(y0, pts[i + 1]); y1 = Mathf.Max(y1, pts[i + 1]); }
            if (pts.Count < 6 || (x1 - x0) * pz < 3 && (y1 - y0) * pz < 3) { if (selOpNow == 0) SetSel(null); return; } // 그냥 누른 것 = 선택 풀기
            var cov = PaintDoc.Cover(pts, 0, 0, paint.W, paint.H, 2);
            var m = new bool[cov.Length]; for (int i = 0; i < m.Length; i++) m[i] = cov[i] >= 0.5f;
            PutSel(m);
        }

        void EndSelMove(bool keep)
        {
            int dx = selDX, dy = selDY; selDX = selDY = 0;
            if (!paint.Cur.Doc.Moving) return;
            keep &= dx != 0 || dy != 0;
            var was = paint.Cur.Shape;
            paint.EndMove(keep);
            if (!keep) return;
            if (was != null && paint.Cur.Shape == null) TurnedNote(was);
            var back = selMask; var m = new bool[back.Length]; int W = paint.W, H = paint.H;
            for (int y = selBox[1]; y < selBox[3]; y++)
                for (int x = selBox[0]; x < selBox[2]; x++)
                    if (back[y * W + x] && x + dx >= 0 && y + dy >= 0 && x + dx < W && y + dy < H) m[(y + dy) * W + x + dx] = true;
            SetSel(m);
            selBack = back; selBackAt = paint.UndoCount;
        }

        void TurnedNote(PaintShape was) { Toast(was.IsText ? "텍스트가 그림으로 바뀌었어요. 텍스트로 되돌리려면 Ctrl+Z" : "도형이 그림으로 바뀌었어요. 도형으로 되돌리려면 Ctrl+Z"); }

        /// <summary>되돌리기 전에: 방금 옮긴 것을 되돌리면 고른 곳도 제자리로.</summary>
        void SelBeforeUndo()
        {
            if (selBack != null && selBackAt == paint.UndoCount) SetSel(selBack);
            selBack = null; selBackAt = -1;
        }

        void SelNudge(int dx, int dy)
        {
            if (selMask == null || paint.Busy || !LayerOn()) return;
            selDX = dx; selDY = dy; paint.FloatTo(selMask, selBox, dx, dy); EndSelMove(true);
        }

        /// <summary>선택 도구의 키. 썼으면 true.</summary>
        bool SelKey(Event e)
        {
            bool ctrl = e.control || e.command; int st = e.shift ? 10 : 1;
            if (ctrl && e.keyCode == KeyCode.A) { var m = new bool[paint.W * paint.H]; for (int i = 0; i < m.Length; i++) m[i] = true; SetSel(m); return true; }
            if (selMask == null) return false;
            if (ctrl && e.keyCode == KeyCode.D) SetSel(null);
            else if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) EraseSel();
            else if (e.keyCode == KeyCode.LeftArrow) SelNudge(-st, 0);
            else if (e.keyCode == KeyCode.RightArrow) SelNudge(st, 0);
            else if (e.keyCode == KeyCode.UpArrow) SelNudge(0, -st);
            else if (e.keyCode == KeyCode.DownArrow) SelNudge(0, st);
            else return false;
            return true;
        }

        void EraseSel()
        {
            if (selMask == null || !LayerOn()) return;
            var was = paint.Cur.Shape;
            if (!paint.EraseSel(selMask)) { Toast(Loc.F("고른 곳에 {0}의 그림이 없어요", paint.Cur.Name)); return; }
            if (was != null) TurnedNote(was);
        }

        void SendSel(int to)
        {
            if (selMask == null || !LayerOn()) return;
            var a = paint.Cur.Shape; var b = to >= 0 ? paint.Layers[to].Shape : null;
            if (!paint.SendSel(selMask, to, paint.NextName(k => Loc.F("레이어 {0}", k)))) { Toast(Loc.F("고른 곳에 {0}의 그림이 없어요", paint.Cur.Name)); return; }
            selBack = null; selBackAt = -1;
            if (!paint.Cur.Visible) Toast(Loc.F("{0}(으)로 옮겼어요. 꺼져 있는 레이어라 안 보여요", paint.Cur.Name));
            else if (a != null || b != null) TurnedNote(a ?? b);
            else Toast(Loc.F("{0}(으)로 옮겼어요", paint.Cur.Name));
        }

        void SelectPanel(float x, float y, float w)
        {
            var modes = new[] { "덩어리", "blob", "네모", "rect", "자유롭게", "lasso", "같은 색", "color" };
            for (int i = 0; i < 4; i++) if (PBtn(x + i % 2 * 96, y + i / 2 * 32, 92, 28, modes[i * 2], selMode == modes[i * 2 + 1], true)) selMode = modes[i * 2 + 1];
            y += 66;
            Ui.Text(Ui.R(x, y, w, 18), selMode == "blob" ? "누르면 이어져 있는 그림 한 덩어리" : selMode == "color" ? "누르면 이어진 비슷한 색" : "끌어서 고르기", 10.5f, Ui.Dim);
            y += 22;
            if (selMode == "color") { PSlide(Event.current, "st", "비슷한 색 범위", x, ref y, w, ref selTol, 0, 1, false, "%"); }
            var ops = new[] { "새로", "더하기", "빼기" };
            for (int i = 0; i < 3; i++) if (PBtn(x + i * 64, y, 60, 26, ops[i], selOp == i, true)) selOp = i;
            y += 34;
            bool has = selMask != null && pDrag == 0 && !paint.Busy;
            if (PBtn(x, y, 92, 26, "선택 취소", false, has)) SetSel(null);
            if (PBtn(x + 96, y, 92, 26, "지우기", false, has)) EraseSel();
            y += 36;
            Ui.Text(Ui.R(x, y, w, 18), "고른 그림을 레이어로 옮기기", 12, Ui.Label, TextAnchor.MiddleLeft, true);
            y += 22;
            // 맨 위 레이어부터 두 줄로. 자리가 모자라면 촘촘하게
            int n = paint.Layers.Count, rows = (n + 1 + 1) / 2;
            float step = Mathf.Clamp((WH - 8 - y) / rows, 16, 30);
            for (int k = 0; k <= n; k++)
            {
                int i = n - k; // k = 0: 새 레이어
                float bx = x + k % 2 * 96, by = y + k / 2 * step;
                if (k == 0) { if (PBtn(bx, by, 92, step - 4, "+ 새 레이어", true, has && n < paint.MaxLayers)) { SendSel(-1); return; } continue; }
                var L = paint.Layers[i];
                if (PBtn(bx, by, 92, step - 4, L.Shape != null && L.Shape.IsText ? TextTitle(L) : L.Name, false, has && i != paint.Active)) { SendSel(i); return; }
            }
        }

        string SelTip()
        {
            return selMask == null ? "그림을 골라 주세요 · Shift: 더하기 · Alt: 빼기 · Ctrl+A: 전부" : "고른 곳을 끌면 옮겨져요 · 화살표: 1px씩 · Delete: 지우기 · Shift: 더하기 · Alt: 빼기 · Esc: 선택 취소";
        }

        /// <summary>고른 곳 표시: 연한 보라 + 하얀 테두리.</summary>
        void SelView(Rect view)
        {
            if (selMask == null || ptool != PT.Select) return;
            int W = paint.W, H = paint.H;
            float ed = Mathf.Max(1, Mathf.Ceil(1.3f / pz)); // 작게 봐도 테두리가 보이게
            if (selTex == null) { selTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; selUp = true; }
            if (selUp || selEdgeAt != ed)
            {
                selUp = false; selEdgeAt = ed; int d = (int)ed; var m = selMask; var px = new byte[W * H * 4];
                Work.Rows(H, W * 4, (r0, r1) =>
                {
                    for (int y = r0; y < r1; y++)
                        for (int x = 0, i = y * W; x < W; x++, i++)
                        {
                            if (!m[i]) continue;
                            bool edge = x < d || y < d || x >= W - d || y >= H - d || !m[i - d] || !m[i + d] || !m[i - d * W] || !m[i + d * W];
                            int o = i * 4;
                            if (edge) { px[o] = px[o + 1] = px[o + 2] = 255; px[o + 3] = 235; }
                            else { px[o] = 139; px[o + 1] = 92; px[o + 2] = 246; px[o + 3] = 70; }
                        }
                });
                selTex.LoadRawTextureData(px); selTex.Apply(false);
            }
            selTex.filterMode = pz >= 3 ? FilterMode.Point : FilterMode.Bilinear;
            var a = PToScr(selDX, selDY); var b = PToScr(W + selDX, H + selDY);
            float x0 = Mathf.Max(a.x, view.x), y0 = Mathf.Max(a.y, view.y), x1 = Mathf.Min(b.x, view.xMax), y1 = Mathf.Min(b.y, view.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            float w = b.x - a.x, h = b.y - a.y, v0 = (y0 - a.y) / h, v1 = (y1 - a.y) / h;
            GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x0, y0, x1, y1), selTex, new Rect((x0 - a.x) / w, v1, (x1 - x0) / w, v0 - v1));
        }

        /// <summary>레이어가 여럿이면 지금 어느 레이어에 그리는지 캔버스 왼쪽 위에.</summary>
        void LayerPill(Rect view)
        {
            if (paint.Layers.Count < 2) return;
            string t = Loc.F("지금 레이어: {0}", paint.Cur.Shape != null && paint.Cur.Shape.IsText ? TextTitle(paint.Cur) : paint.Cur.Name);
            float w = Mathf.Min(240, Ui.TextWidth(t, 11, false) + 18) * K;
            var r = new Rect(view.x + 8 * K, view.y + 8 * K, w, 22 * K);
            Ui.Box(r, new Color(0.1f, 0.1f, 0.11f, 0.85f), 6, Ui.Hex("#38383b"), 1);
            Ui.Text(r, t, 11, Ui.Value, TextAnchor.MiddleCenter);
        }
    }
}
