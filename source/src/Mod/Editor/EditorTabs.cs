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
    /// 사용자 탭 고르기 (아래 막대 격자 버튼): DM Note처럼 탭 이름 목록(스크롤) + "탭 생성".
    /// 오른쪽 클릭: 이름 바꾸기 / 삭제. 줄을 끌면 순서 바꾸기.
    /// </summary>
    public sealed partial class EditorWindow
    {
        float tabsScroll;
        Rect tabsAnchor;
        const float TabRowH = 30, TabsW = 190;
        const int TabsVisible = 9;

        List<KeyValuePair<string, string>> CustomTabs()
        {
            var p = ov.CurrentPreset;
            var names = new Dictionary<string, string>();
            var custom = J.Arr(p.Root, "customTabs");
            if (custom != null) foreach (var t in custom) { var id = J.Str(t, "id"); if (id != null) names[id] = J.Str(t, "name", id); }
            var keys = J.Obj(p.Root, "keys");
            var list = new List<KeyValuePair<string, string>>();
            foreach (var id in p.TabOrder())
            {
                if (Preset.IsBuiltinTab(id))
                {
                    // 진짜 쓰는 기본 탭(4/5/6/8버튼)만. 안 쓰는 것은 Preset이 이미 뺐어요
                    foreach (var t in p.Tabs)
                        if (t.Id == id) list.Add(new KeyValuePair<string, string>(names.ContainsKey(id) ? names[id] : Loc.F("{0}버튼", id.Substring(0, id.Length - 3)), id));
                    continue;
                }
                if (!names.ContainsKey(id) && (keys == null || !keys.ContainsKey(id))) continue;
                string nm;
                if (!names.TryGetValue(id, out nm)) nm = id;
                list.Add(new KeyValuePair<string, string>(nm, id));
            }
            return list;
        }

        void OpenTabsPopup(Rect anchor)
        {
            CommitEditIfAny();
            tabsAnchor = new Rect(anchor.x, anchor.y, TabsW * K, anchor.height);
            pop = Pop.Tabs; tabPress = -1; tabDragging = false;
            // 지금 탭이 보이게
            var list = CustomTabs();
            int cur = list.FindIndex(t => t.Value == Tab);
            tabsScroll = cur >= TabsVisible ? (cur - TabsVisible + 1) * TabRowH : 0;
        }

        bool tabsUnder;      // 탭 목록 위에 오른쪽 클릭 메뉴가 떠 있음
        bool tabsPassive;    // 메뉴 아래에 그리기만 (입력 없음)
        Rect tabsRect;

        int tabPress = -1, tabDropAt; float tabPressY; bool tabDragging; // 누른 줄, 놓을 자리, 끄는 중인지

        /// <summary>누른 줄 끌기 (목록 밖으로 나가도 따라오게 자르기 전에). 그냥 눌렀다 뗐으면 그 탭 id.</summary>
        string TabDrag(Event e, List<KeyValuePair<string, string>> list, Rect box, float maxScroll)
        {
            if (tabPress < 0) return null;
            if (tabPress >= list.Count) { tabPress = -1; tabDragging = false; return null; }
            float y = e.mousePosition.y;
            if (e.type == EventType.MouseDrag)
            {
                if (Mathf.Abs(y - tabPressY) > 4 * K) tabDragging = true;
                e.Use();
            }
            if (tabDragging)
            {
                // 가장자리면 저절로 스크롤
                if (e.type == EventType.Repaint && maxScroll > 0)
                {
                    float step = 360 * Mathf.Min(0.05f, Time.unscaledDeltaTime);
                    if (y < box.y + 12 * K) tabsScroll = Mathf.Max(0, tabsScroll - step);
                    else if (y > box.yMax - 12 * K) tabsScroll = Mathf.Min(maxScroll, tabsScroll + step);
                }
                tabDropAt = Mathf.Clamp(Mathf.RoundToInt((Mathf.Clamp(y, box.y, box.yMax) - box.y) / K / TabRowH + tabsScroll / TabRowH), 0, list.Count);
            }
            if (e.rawType != EventType.MouseUp) return null;
            string pick = null;
            if (!tabDragging) pick = list[tabPress].Value;
            else if (ov.CurrentPreset.MoveTab(list.ConvertAll(t => t.Value), tabPress, tabDropAt)) Changed(false);
            tabPress = -1; tabDragging = false;
            e.Use();
            return pick;
        }

        void ReturnToTabs() { pop = Pop.Tabs; tabsUnder = false; }

        void DrawTabsPopup(Event e)
        {
            var list = CustomTabs();
            int vis = Mathf.Min(TabsVisible, list.Count);
            float listH = vis * TabRowH;
            float h = 6 + listH + (list.Count > 0 ? 7 : 0) + TabRowH + 6;
            tabsRect = new Rect(tabsAnchor.xMax - TabsW * K, tabsAnchor.y - h * K - 6 * K, TabsW * K, h * K);
            bool act = !tabsPassive;
            if (act) popRect = tabsRect;
            Ui.Box(tabsRect, Ui.Popup, 10, Ui.PopupBorder, 1);
            float x0 = (tabsRect.x - wx) / K, y0 = (tabsRect.y - wy) / K;

            var listBox = Ui.R(x0 + 4, y0 + 6, TabsW - 8, listH);
            float contentH = list.Count * TabRowH;
            if (act && e.type == EventType.ScrollWheel && listBox.Contains(e.mousePosition))
            {
                tabsScroll = Mathf.Clamp(tabsScroll + e.delta.y * 18f, 0, Mathf.Max(0, contentH - listH));
                e.Use();
            }
            tabsScroll = Mathf.Clamp(tabsScroll, 0, Mathf.Max(0, contentH - listH));
            string picked = act ? TabDrag(e, list, listBox, Mathf.Max(0, contentH - listH)) : null;
            if (act && picked == null && tabPress < 0) list = CustomTabs(); // 방금 옮겼으면 새 순서로

            GUI.BeginClip(listBox);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - listBox.x;
            Ui.Oy = wy - listBox.y - tabsScroll * K;
            clipOrigin = new Vector2(listBox.x, listBox.y);
            bool inView = e.mousePosition.y >= 0 && e.mousePosition.y <= listBox.height;
            float y = y0 + 6;
            string menuFor = null; Rect menuRect = default(Rect);
            for (int i = 0; i < list.Count; i++)
            {
                var r = Ui.R(x0 + 4, y, TabsW - 8, TabRowH - 2);
                bool on = list[i].Value == Tab;
                string eid = "tabname:" + list[i].Value;
                if (on) Ui.Box(r, Ui.Hex("#343437"), 6);
                else if (act && !tabDragging && Ui.Hover(r)) Ui.Box(r, Ui.Hex("#2e2e31"), 6);
                if (editId == eid) { Ui.Box(r, Ui.PillHover, 6, Ui.Accent, 1); DrawEditField(r); }
                else Ui.TextFit(Ui.R(x0 + 14, y, TabsW - 28, TabRowH - 2), list[i].Key, 12.5f, tabDragging && i == tabPress ? Ui.Dim : on ? Ui.Value : Ui.Label, TextAnchor.MiddleLeft, on);
                if (act && inView && editId != eid && e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                {
                    if (e.button == 0) { CommitEditIfAny(); tabPress = i; tabPressY = ToScreen(new Rect(0, e.mousePosition.y, 0, 0)).y; tabDragging = false; }
                    else if (e.button == 1) { menuFor = list[i].Value; menuRect = ToScreen(r); }
                    e.Use();
                }
                y += TabRowH;
            }
            if (tabDragging) Ui.Fill(Ui.R(x0 + 8, y0 + 5 + Mathf.Clamp(tabDropAt * TabRowH, 1, contentH - 2), TabsW - 16, 2), Ui.Accent); // 놓을 자리
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;

            float by = y0 + 6 + listH;
            if (list.Count > 0) { Ui.Fill(Ui.R(x0 + 8, by + 3, TabsW - 16, 1), Ui.Hex("#38383b")); by += 7; }
            var add = Ui.R(x0 + 4, by, TabsW - 8, TabRowH - 2);
            if (act && !tabDragging && Ui.Hover(add)) Ui.Box(add, Ui.Hex("#2e2e31"), 6);
            Ui.IconAt(Ui.R(x0 + 14, by + 8, 12, 12), "plus", Ui.Dim);
            Ui.Text(Ui.R(x0 + 32, by, TabsW - 40, TabRowH - 2), "탭 생성", 12.5f, Ui.Label);

            if (!act) return;
            if (picked != null) { ClosePop(); if (picked != Tab) SwitchTab(picked); return; }
            if (menuFor != null) { OpenTabMenu(menuFor, menuRect); tabsUnder = true; return; }
            if (Ui.Click(add)) CreateTab();
        }

        void CreateTab()
        {
            var root = ov.CurrentPreset.Root;
            string id = "custom-" + (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            var custom = J.Arr(root, "customTabs");
            if (custom == null) { custom = new List<object>(); root["customTabs"] = custom; }
            int n = custom.Count + 1;
            custom.Add(new Dictionary<string, object> { { "id", id }, { "name", Loc.F("새 탭 {0}", n) } });
            var order = J.Arr(root, "tabOrder");
            if (order != null) order.Add(id);
            foreach (var map in new[] { "keys", "keyPositions", "statPositions", "spritePositions", "camPositions" })
            {
                var m = J.Obj(root, map);
                if (m == null) { m = new Dictionary<string, object>(); root[map] = m; }
                m[id] = new List<object>();
            }
            ClosePop();
            Changed(false);
            SwitchTab(id);
            Toast("새 탭을 만들었어요. 오른쪽 클릭으로 키를 추가해요");
        }

        void OpenTabMenu(string id, Rect anchor)
        {
            var opts = Opts("이름 바꾸기", "rename", "탭 삭제", "delete");
            float h = (opts.Count * 28 + 8) * K;
            OpenDropdown(new Rect(anchor.xMax - 130 * K, anchor.y, 130 * K, h), opts, v =>
            {
                tabsUnder = true;
                var root = ov.CurrentPreset.Root;
                var custom = J.Arr(root, "customTabs");
                if (v == "rename")
                {
                    // 목록으로 돌아가 그 줄에서 글자 입력
                    ReturnToTabs();
                    string cur = id;
                    if (custom != null) foreach (var t in custom) if (J.Str(t, "id") == id) cur = J.Str(t, "name", id);
                    editId = "tabname:" + id;
                    editBuf = cur;
                    focusPending = true;
                    editCommit = s =>
                    {
                        s = (s ?? "").Trim();
                        if (s.Length == 0) return;
                        var cl = J.Arr(root, "customTabs");
                        if (cl == null) { cl = new List<object>(); root["customTabs"] = cl; }
                        bool found = false;
                        foreach (var t in cl) if (J.Str(t, "id") == id) { ((Dictionary<string, object>)t)["name"] = s; found = true; }
                        if (!found) cl.Add(new Dictionary<string, object> { { "id", id }, { "name", s } });
                        Changed(false);
                    };
                }
                else
                {
                    var c = Opts("정말 삭제할까요? (Ctrl+Z로 되돌릴 수 있어요)", "", "삭제", "yes");
                    OpenDropdown(new Rect(anchor.xMax - 280 * K, anchor.y, 280 * K, (c.Count * 28 + 8) * K), c, v2 =>
                    {
                        ReturnToTabs();
                        if (v2 != "yes") return;
                        if (custom != null) custom.RemoveAll(t => J.Str(t, "id") == id);
                        var order = J.Arr(root, "tabOrder");
                        if (order != null) order.RemoveAll(o => (o as string) == id);
                        foreach (var map in new[] { "keys", "keyPositions", "statPositions", "spritePositions", "camPositions", "graphPositions", "knobPositions", "cursorPositions", "elementTree", "layerGroups", "tabNoteOverrides", "tabCssOverrides" })
                        {
                            var m = J.Obj(root, map);
                            if (m != null) m.Remove(id);
                        }
                        Changed(false);
                        if (id == Tab)
                        {
                            var rest = CustomTabs();
                            SwitchTab(rest.Count > 0 ? rest[0].Value : "4key", false); // 지운 탭으로는 취소해 돌아갈 수 없어요
                        }
                        Toast("탭을 삭제했어요");
                    });
                    tabsUnder = true;
                }
            });
        }
    }
}
