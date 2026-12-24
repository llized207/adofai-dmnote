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
    /// Ctrl+클릭 여러 개 선택. 묶음 테두리 + 손잡이 8개, 같이 옮기기·크기 조절·삭제·방향키,
    /// 속성 패널에서 바꾼 값은 같은 종류로 고른 요소에 모두 적용.
    /// </summary>
    public sealed partial class EditorWindow
    {
        readonly HashSet<int> sel = new HashSet<int>();   // kind * 1000000 + index (주 선택 포함)
        static int Enc(int kind, int index) { return kind * 1000000 + index; }
        static int KindOf(int e) { return e / 1000000; }
        static int IndexOf(int e) { return e % 1000000; }

        bool Multi { get { return selKind >= 0 && sel.Count > 1 && sel.Contains(Enc(selKind, selIndex)); } }
        int MultiCount { get { return Multi ? sel.Count : (selKind >= 0 ? 1 : 0); } }

        void SelectSingle(int kind, int index)
        {
            if (selKind < 0) panelOpen = true; // 아무것도 안 골랐다가 고르면 속성 패널을 열어요
            sel.Clear();
            sel.Add(Enc(kind, index));
            if (selKind != kind) propTab = 0;
            if (selKind != kind || selIndex != index) { panelScroll = 0; CancelCapture(); CloseSub(); fontPage = false; }
            selKind = kind; selIndex = index;
        }

        /// <summary>Ctrl+클릭: 넣거나 빼기.</summary>
        void ToggleSelect(int kind, int index)
        {
            if (selKind < 0) { SelectSingle(kind, index); return; }
            if (!sel.Contains(Enc(selKind, selIndex))) { sel.Clear(); sel.Add(Enc(selKind, selIndex)); }
            int e = Enc(kind, index);
            CloseSub(); fontPage = false; CancelCapture();
            if (sel.Contains(e))
            {
                sel.Remove(e);
                if (sel.Count == 0) { selKind = -1; return; }
                if (kind == selKind && index == selIndex)
                {
                    foreach (var o in sel) { selKind = KindOf(o); selIndex = IndexOf(o); break; }
                    propTab = 0; panelScroll = 0;
                }
            }
            else sel.Add(e);
        }

        IEnumerable<int> Selected()
        {
            if (Multi) { foreach (var e in sel) yield return e; }
            else if (selKind >= 0) yield return Enc(selKind, selIndex);
        }

        Dictionary<string, object> ElAt(int e)
        {
            var list = ElemList(KindOf(e));
            int i = IndexOf(e);
            return list != null && i >= 0 && i < list.Count ? list[i] as Dictionary<string, object> : null;
        }

        /// <summary>회전까지 넣은 바깥 상자 (원래 좌표).</summary>
        static void RotBounds(float x, float y, float w, float h, float rot, ref float minX, ref float minY, ref float maxX, ref float maxY)
        {
            var c = new Vector2(x + w / 2, y + h / 2);
            for (int i = 0; i < 4; i++)
            {
                var p = c + Rot(new Vector2((i == 1 || i == 2 ? 0.5f : -0.5f) * w, (i >= 2 ? 0.5f : -0.5f) * h), rot);
                minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y);
                maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y);
            }
        }

        bool GroupBox(out float x, out float y, out float w, out float h)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var e in sel)
            {
                var el = ElAt(e);
                if (el == null) continue;
                RotBounds(J.Num(el, "dx", 0), J.Num(el, "dy", 0), J.Num(el, "width", 60), J.Num(el, "height", 60), J.Num(el, "rotation", 0), ref minX, ref minY, ref maxX, ref maxY);
            }
            x = minX; y = minY; w = maxX - minX; h = maxY - minY;
            if (minX == float.MaxValue) return false;
            if (previewRect && drag == DragMode.Resize) { x = prevX; y = prevY; w = prevW; h = prevH; }
            if (drag == DragMode.Move && dragMoved) { x += moveDX; y += moveDY; }
            return true;
        }

        /// <summary>묶음 크기 조절: 기준 상자 (d0x,d0y,d0w,d0h) → 새 상자로 각 요소 위치·크기를 비율대로.</summary>
        void ApplyGroupResize()
        {
            if (d0w <= 0.01f || d0h <= 0.01f) return;
            float sx = prevW / d0w, sy = prevH / d0h;
            foreach (var e in sel)
            {
                var el = ElAt(e);
                if (el == null) continue;
                float x = J.Num(el, "dx", 0), y = J.Num(el, "dy", 0), w = J.Num(el, "width", 60), h = J.Num(el, "height", 60);
                float cx = x + w / 2, cy = y + h / 2;
                float ncx = prevX + (cx - d0x) * sx, ncy = prevY + (cy - d0y) * sy;
                float nw = Mathf.Max(1, w * sx), nh = Mathf.Max(1, h * sy);
                el["dx"] = Round(ncx - nw / 2); el["dy"] = Round(ncy - nh / 2);
                el["width"] = Round(nw); el["height"] = Round(nh);
            }
        }

        void MoveSelected(float dx, float dy)
        {
            foreach (var e in Selected())
            {
                var el = ElAt(e);
                if (el == null) continue;
                el["dx"] = Round(J.Num(el, "dx", 0) + dx);
                el["dy"] = Round(J.Num(el, "dy", 0) + dy);
            }
        }

        void DrawGroupSelection()
        {
            float x, y, w, h;
            if (!GroupBox(out x, out y, out w, out h)) return;
            float Zz = Z;
            var ac = Ui.Accent;
            float lw = Mathf.Max(1f, 1.2f * K);
            // 각 요소 얇은 테두리
            foreach (var e in sel)
            {
                var el = ElAt(e);
                if (el == null) continue;
                float ex = J.Num(el, "dx", 0), ey = J.Num(el, "dy", 0), ew = J.Num(el, "width", 60), eh = J.Num(el, "height", 60), er = J.Num(el, "rotation", 0);
                if (drag == DragMode.Move && dragMoved) { ex += moveDX; ey += moveDY; }
                if (previewRect && drag == DragMode.Resize && d0w > 0.01f && d0h > 0.01f)
                {
                    float sx = prevW / d0w, sy = prevH / d0h;
                    float cx = ex + ew / 2, cy = ey + eh / 2;
                    ew *= sx; eh *= sy;
                    ex = prevX + (cx - d0x) * sx - ew / 2; ey = prevY + (cy - d0y) * sy - eh / 2;
                }
                var r0 = new Rect((ex - viewX) * Zz, (ey - viewY) * Zz, ew * Zz, eh * Zz);
                Matrix4x4 m0 = GUI.matrix;
                if (er != 0) GUIUtility.RotateAroundPivot(er, r0.center);
                var c2 = new Color(ac.r, ac.g, ac.b, 0.55f);
                float tl = Mathf.Max(1f, 0.8f * K);
                Ui.Fill(new Rect(r0.x, r0.y, r0.width, tl), c2);
                Ui.Fill(new Rect(r0.x, r0.yMax - tl, r0.width, tl), c2);
                Ui.Fill(new Rect(r0.x, r0.y, tl, r0.height), c2);
                Ui.Fill(new Rect(r0.xMax - tl, r0.y, tl, r0.height), c2);
                GUI.matrix = m0;
            }
            // 묶음 상자 + 손잡이 (모서리 동그라미, 변 알약)
            var r = new Rect((x - viewX) * Zz, (y - viewY) * Zz, w * Zz, h * Zz);
            Ui.Fill(new Rect(r.x, r.y, r.width, lw), ac);
            Ui.Fill(new Rect(r.x, r.yMax - lw, r.width, lw), ac);
            Ui.Fill(new Rect(r.x, r.y, lw, r.height), ac);
            Ui.Fill(new Rect(r.xMax - lw, r.y, lw, r.height), ac);
            for (int i = 0; i < 8; i++)
            {
                float hx = r.x + HX[i] * r.width, hy = r.y + HY[i] * r.height;
                bool corner = i % 2 == 0;
                float hw = (corner ? 10 : (i == 1 || i == 5 ? 15 : 6)) * K, hh = (corner ? 10 : (i == 1 || i == 5 ? 6 : 15)) * K;
                Ui.Box(new Rect(hx - hw / 2, hy - hh / 2, hw, hh), Color.white, corner ? 5f : 3f, ac, 1.4f);
            }
        }

        int HitGroupHandle(Vector2 m)
        {
            float x, y, w, h;
            if (!GroupBox(out x, out y, out w, out h)) return -1;
            float tol = 7 * K;
            for (int i = 0; i < 8; i++)
            {
                float hx = canvasRect.x + (x + HX[i] * w - viewX) * Z, hy = canvasRect.y + (y + HY[i] * h - viewY) * Z;
                if (Mathf.Abs(m.x - hx) <= tol && Mathf.Abs(m.y - hy) <= tol) return i;
            }
            return -1;
        }

        // ── 패널 값 → 같이 고른 요소 ──
        string propSnapshot;
        int propKind = -1, propIndex = -1;
        static readonly HashSet<string> NoCopy = new HashSet<string> { "id", "dx", "dy", "zIndex", "layerName", "groupId", "layerLocked", "textStyle", "attachKey", "depthId" };

        void SnapshotPrimary()
        {
            var el = El();
            propSnapshot = el != null ? Json.Write(el) : null;
            propKind = selKind; propIndex = selIndex;
        }

        void TrackPrimary()
        {
            if (propKind != selKind || propIndex != selIndex) SnapshotPrimary();
        }

        void Propagate()
        {
            if (!Multi) { SnapshotPrimary(); return; }
            var el = El();
            var before = propSnapshot != null ? Json.Parse(propSnapshot) as Dictionary<string, object> : null;
            if (el == null || before == null || propKind != selKind || propIndex != selIndex) { SnapshotPrimary(); return; }
            var keys = new HashSet<string>(before.Keys);
            foreach (var k in el.Keys) keys.Add(k);
            var changed = new List<string>();
            foreach (var k in keys)
            {
                if (NoCopy.Contains(k)) continue;
                string b = before.ContainsKey(k) ? Json.Write(before[k]) : null;
                string a = el.ContainsKey(k) ? Json.Write(el[k]) : null;
                if (a != b) changed.Add(k);
            }
            if (changed.Count > 0)
                foreach (var e in sel)
                {
                    if (KindOf(e) != selKind || IndexOf(e) == selIndex) continue;
                    var t = ElAt(e);
                    if (t == null) continue;
                    foreach (var k in changed)
                    {
                        if (!el.ContainsKey(k)) t.Remove(k);
                        else t[k] = Json.Parse(Json.Write(el[k]));
                    }
                }
            SnapshotPrimary();
        }

        /// <summary>고른 것 모두 지우기 (번호가 큰 것부터).</summary>
        void DeleteMany()
        {
            var list = WithAttached(new List<int>(Selected())); // 키를 지우면 붙은 것도
            list.Sort((a, b) => b.CompareTo(a));
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            foreach (var e in list)
            {
                int kind = KindOf(e), i = IndexOf(e);
                var arr = ElemList(kind);
                if (arr != null && i < arr.Count) arr.RemoveAt(i);
                if (kind == 0 && keys != null && i < keys.Count) keys.RemoveAt(i);
            }
            CleanupGroups();
        }
    }
}
