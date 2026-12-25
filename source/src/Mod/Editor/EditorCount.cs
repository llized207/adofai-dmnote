// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Globalization;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>키마다 누른 횟수를 직접 적기 (카운터 탭의 [누른 횟수], 오른쪽 클릭 → 횟수 정하기).
    /// 횟수는 프리셋이 아니라 counters.json에 있어서 바로 저장돼요.</summary>
    public sealed partial class EditorWindow
    {
        const string CountId = "keycnt";

        /// <summary>고른 키들의 이름 (매핑 안 된 칸은 빼고, 같은 키는 한 번만).</summary>
        List<string> CountNames()
        {
            var l = new List<string>();
            foreach (int i in Multi ? SelKeyIndices() : new List<int> { selIndex })
            {
                string n = KeyName(i);
                if (!string.IsNullOrEmpty(n) && !l.Contains(n)) l.Add(n);
            }
            return l;
        }

        string CountText(List<string> names)
        {
            if (names.Count == 0) return "-";
            int v = ov.KeyCount(names[0]);
            foreach (var n in names) if (ov.KeyCount(n) != v) return "Mixed";
            return v.ToString(CultureInfo.InvariantCulture);
        }

        void SetCounts(List<string> names, string text)
        {
            if (names.Count == 0) { Toast("키 매핑을 먼저 정해 주세요"); return; }
            if ((text ?? "").Trim().Length == 0) return;
            int n = StatsTracker.ParseCount(text);
            if (n < 0) { Toast("숫자만 적어 주세요"); return; }
            ov.SetKeyCounts(names, n);
        }

        Row CountRow()
        {
            var names = CountNames();
            return new Row { Kind = RK.Count, Id = CountId, Label = "누른 횟수", GetS = () => CountText(names), SetS = v => SetCounts(names, v) };
        }

        /// <summary>카운터 탭을 열고 바로 적을 수 있게.</summary>
        void StartCountEdit()
        {
            var names = CountNames();
            if (names.Count == 0) { Toast("키 매핑을 먼저 정해 주세요"); return; }
            CommitEditIfAny();
            propTab = 2; panelOpen = true; layerPage = false; panelScroll = 0;
            string t = CountText(names);
            editId = CountId; editBuf = t == "Mixed" ? "" : t; editCommit = v => SetCounts(names, v); focusPending = true;
        }
    }
}
