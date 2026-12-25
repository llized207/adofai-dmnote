// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 레이어 목록에서 여러 개 고르기: Shift = 처음 누른 것부터 지금 누른 것까지 전부, Ctrl = 하나씩 더하고 빼기.
    /// 편집 창의 레이어 목록과 그림판의 레이어 목록이 똑같이 동작해요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        // ── 편집 창 레이어 목록 ──
        Dictionary<string, object> layerFrom; // Shift의 시작점 (마지막으로 그냥 누른 요소)

        void SelectRows(List<Layer> rows, int to, bool add)
        {
            var from = layerFrom != null && SelectedEls().Contains(layerFrom) ? layerFrom : El();
            int a = from == null ? -1 : rows.FindIndex(r => r.El != null ? ReferenceEquals(r.El, from) : collapsedGroups.Contains(r.GroupId) && GroupOf(from) == r.GroupId);
            if (a < 0) a = to;
            var all = Layers(); var pick = new List<int>(); bool locked = false;
            for (int i = Mathf.Min(a, to); i <= Mathf.Max(a, to); i++)
            {
                var R = rows[i];
                // 그룹 머리줄은 접혀 있거나 직접 눌렀을 때만 그룹 전체 (펼쳐져 있으면 안의 줄이 따로 있어요)
                if (R.El == null && i != to && !collapsedGroups.Contains(R.GroupId)) continue;
                foreach (var x in all)
                {
                    if (R.El != null ? !ReferenceEquals(x.El, R.El) : GroupOf(x.El) != R.GroupId) continue;
                    int enc = Enc(x.Kind, x.Index);
                    if (x.Locked) locked = true; else if (!pick.Contains(enc)) pick.Add(enc);
                }
            }
            if (pick.Count == 0) { if (locked) Toast("잠긴 레이어예요"); return; }
            if (add) foreach (var s in Selected()) if (!LockedAt(s) && !pick.Contains(s)) pick.Add(s);
            var L = rows[to];
            int main = L.El != null && pick.Contains(Enc(L.Kind, L.Index)) ? Enc(L.Kind, L.Index) : pick[0];
            SelectSingle(KindOf(main), IndexOf(main));
            foreach (var p in pick) sel.Add(p);
            layerFrom = from;
        }

        // ── 그림판 레이어 목록 ──
        readonly HashSet<PaintLayer> laySel = new HashSet<PaintLayer>();
        PaintLayer layFrom; bool layAlone; // Shift의 시작점 / 안 끌고 떼면 누른 것 하나만

        /// <summary>같이 고른 레이어들 (아래부터). 하나면 지금 레이어만.</summary>
        List<PaintLayer> PickedLayers()
        {
            laySel.RemoveWhere(l => !paint.Layers.Contains(l));
            if (laySel.Count < 2 || !laySel.Contains(paint.Cur)) { laySel.Clear(); return new List<PaintLayer> { paint.Cur }; }
            return paint.Layers.FindAll(laySel.Contains);
        }

        void PickLayers(IEnumerable<PaintLayer> ls, PaintLayer main)
        {
            laySel.Clear(); laySel.UnionWith(ls); laySel.Add(main);
            paint.Active = paint.Layers.IndexOf(main);
            // 텍스트끼리는 색·크기도 같이 바뀌게
            textSel.Clear(); charSel.Clear();
            if (CurText != null) foreach (var l in laySel) if (l.Visible && l.Shape != null && l.Shape.IsText) textSel.Add(l);
        }

        void ClickLayer(PaintLayer L, Event e)
        {
            var now = PickedLayers(); layAlone = false;
            if (paint.Busy) return;
            if (e.shift)
            {
                if (layFrom == null || !paint.Layers.Contains(layFrom) || !now.Contains(layFrom)) layFrom = paint.Cur;
                int a = paint.Layers.IndexOf(layFrom), b = paint.Layers.IndexOf(L);
                var r = paint.Layers.GetRange(Mathf.Min(a, b), Mathf.Abs(a - b) + 1);
                if (e.control || e.command) r.AddRange(now);
                PickLayers(r, L);
            }
            else if (e.control || e.command)
            {
                layFrom = L;
                if (!now.Contains(L)) { now.Add(L); PickLayers(now, L); }
                else if (now.Count > 1) { now.Remove(L); PickLayers(now, L == paint.Cur ? now[now.Count - 1] : paint.Cur); layFrom = paint.Cur; }
            }
            else
            {
                layFrom = L;
                if (now.Count > 1 && now.Contains(L)) { PickLayers(now, L); layAlone = true; } // 끌면 다 같이
                else PickLayers(new PaintLayer[0], L);
            }
            if (ptool == PT.Restore && !paint.Cur.Doc.HasOriginal) ptool = PT.Pen;
        }

        /// <summary>끌던 줄을 놓았을 때. at: 위에서 몇 번째 줄 앞인지.</summary>
        void DropLayers(int at)
        {
            var ls = PickedLayers(); int n = paint.Layers.Count;
            if (ls.Count < 2)
            {
                int to = at > layPress ? at - 1 : at;
                paint.Move(n - 1 - layPress, n - 1 - to);
                return;
            }
            PaintLayer under = null; // 놓은 자리 바로 밑의, 같이 안 고른 레이어
            for (int row = at; row < n && under == null; row++) if (!ls.Contains(paint.Layers[n - 1 - row])) under = paint.Layers[n - 1 - row];
            paint.Move(ls, under);
        }

        void DuplicateLayers()
        {
            var ls = PickedLayers(); System.Func<int, string> name = k => Loc.F("레이어 {0}", k);
            if (ls.Count < 2) { paint.Duplicate(paint.NextName(name)); return; }
            var made = paint.Duplicate(ls, name);
            if (made == null) Toast("레이어가 가득 찼어요. 레이어를 합치거나 지워 주세요"); else PickLayers(made, paint.Cur);
        }

        void RemoveLayers()
        {
            var ls = PickedLayers();
            if (ls.Count < 2) paint.Remove(); else if (!paint.Remove(ls)) Toast("레이어는 하나는 남아 있어야 해요");
        }
    }
}
