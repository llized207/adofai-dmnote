// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 레이어 잠금 (요소의 layerLocked): 캔버스에서 안 눌리고 그 아래 요소가 눌려요. 상자로 고르기·그룹 선택에서도 빠져요.
    /// 레이어 목록에서는 골라서 설정을 볼 수 있지만, 옮기기·크기·회전·삭제는 막혀요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        static bool IsLocked(Dictionary<string, object> el) { return J.Bool(el, "layerLocked", false); }
        bool LockedAt(int enc) { return IsLocked(ElAt(enc)); }
        bool PrimaryLocked { get { return selKind >= 0 && !Multi && IsLocked(El()); } }

        void SetLocked(List<Dictionary<string, object>> els, bool on)
        {
            if (els.Count == 0) return;
            foreach (var el in els) if (on) el["layerLocked"] = true; else el.Remove("layerLocked");
            if (on)
            {
                // 잠근 것은 선택에서 빠져요
                bool hit = false;
                foreach (var e in Selected()) if (LockedAt(e)) hit = true;
                if (hit) { selKind = -1; sel.Clear(); CloseSub(); fontPage = false; CancelCapture(); }
            }
            Changed(false);
            Toast(on ? "잠갔어요. 레이어 목록의 자물쇠로 풀 수 있어요" : "잠금을 풀었어요");
        }

        List<Dictionary<string, object>> SelectedEls()
        {
            var l = new List<Dictionary<string, object>>();
            foreach (var e in Selected()) { var el = ElAt(e); if (el != null) l.Add(el); }
            return l;
        }

        /// <summary>고른 것을 잠그거나, 이미 다 잠겨 있으면 풀어요.</summary>
        void ToggleLockSelected()
        {
            var l = SelectedEls();
            SetLocked(l, !l.TrueForAll(IsLocked));
        }

        List<Dictionary<string, object>> GroupEls(string gid)
        {
            var l = new List<Dictionary<string, object>>();
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr != null) foreach (var o in arr) { var el = o as Dictionary<string, object>; if (el != null && GroupOf(el) == gid) l.Add(el); }
            }
            return l;
        }

        /// <summary>레이어 줄의 자물쇠 (눈 왼쪽). 잠긴 것은 늘, 나머지는 마우스를 올렸을 때.</summary>
        void LockIcon(float y, bool locked, bool show)
        {
            if (locked || show) Ui.IconAt(Ui.R(841 + DX, y + 6.5f, 14, 14), locked ? "lock" : "unlock", locked ? Ui.Accent : Ui.Icon);
        }

        static KeyValuePair<string, string> LockOpt(bool locked) { return new KeyValuePair<string, string>(locked ? "잠금 풀기" : "잠그기", "lock"); }
    }
}
