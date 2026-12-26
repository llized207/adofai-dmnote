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
    /// 사용자 탭 고르기 (아래 막대 격자 버튼): DM Note처럼 탭 이름 목록(스크롤) + "탭 생성"·"그룹 만들기".
    /// 오른쪽 클릭: 이름 바꾸기 / 삭제. 줄을 끌면 순서 바꾸기, 그룹 줄에 놓으면 그 안으로 (TabTree).
    /// </summary>
    public sealed partial class EditorWindow
    {
        float tabsScroll;
        Rect tabsAnchor;
        const float TabRowH = 30, TabsW = 224;
        /// <summary>한 번에 보이는 줄 수: 창 높이에 맞춰서.</summary>
        int TabsVisible { get { return Mathf.Clamp((int)(((tabsAnchor.y - wy) / K - 94) / TabRowH), 6, 16); } }

        /// <summary>탭 (이름, id). 목록에 보이는 순서 (그룹 안까지 펼쳐서).</summary>
        List<KeyValuePair<string, string>> CustomTabs()
        {
            var all = OrderedTabs(); var list = new List<KeyValuePair<string, string>>();
            foreach (var id in TabTree.Flat(TabNodes(all))) list.Add(all.Find(t => t.Value == id));
            return list;
        }

        List<TabNode> TabNodes(List<KeyValuePair<string, string>> all) { return TabTree.Read(ov.CurrentPreset, all.ConvertAll(t => t.Value)); }

        /// <summary>화면에 보이는 줄. Kind 0 탭, 1 그룹 이름, 2 빈 그룹 자리.</summary>
        struct TabRow { public int Kind, At, Node; public string Id, Name, Group; } // At: 그 묶음(그룹 안/밖)에서 몇 번째, Node: 맨 바깥에서 몇 번째

        List<TabRow> TabRows()
        {
            var all = OrderedTabs(); var nodes = TabNodes(all); var rows = new List<TabRow>();
            for (int n = 0; n < nodes.Count; n++)
            {
                var g = nodes[n];
                if (!g.Group) { rows.Add(new TabRow { Id = g.Id, Name = all.Find(t => t.Value == g.Id).Key, At = n, Node = n }); continue; }
                rows.Add(new TabRow { Kind = 1, Id = g.Id, Name = g.Name, Group = g.Id, At = g.Tabs.Count, Node = n });
                if (settings.ClosedTabGroups.Contains(g.Id)) continue;
                for (int i = 0; i < g.Tabs.Count; i++) { string id = g.Tabs[i]; rows.Add(new TabRow { Id = id, Name = all.Find(t => t.Value == id).Key, Group = g.Id, At = i, Node = n }); }
                if (g.Tabs.Count == 0) rows.Add(new TabRow { Kind = 2, Id = g.Id, Group = g.Id, Node = n });
            }
            return rows;
        }

        List<KeyValuePair<string, string>> OrderedTabs()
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
            // 지금 탭이 보이게 (접힌 그룹 안이면 그룹 줄)
            var rows = TabRows(); string gid = GroupOfTab(Tab);
            int cur = rows.FindIndex(t => t.Kind == 0 && t.Id == Tab);
            if (cur < 0) cur = rows.FindIndex(t => t.Kind == 1 && t.Id == gid);
            tabsScroll = cur >= TabsVisible ? (cur - TabsVisible + 1) * TabRowH : 0;
        }

        string GroupOfTab(string tab)
        {
            foreach (var n in TabNodes(OrderedTabs())) if (n.Group && n.Tabs.Contains(tab)) return n.Id;
            return null;
        }

        bool tabsUnder;      // 탭 목록 위에 오른쪽 클릭 메뉴가 떠 있음
        bool tabsPassive;    // 메뉴 아래에 그리기만 (입력 없음)
        Rect tabsRect;

        int tabPress = -1; float tabPressY; bool tabDragging; // 누른 줄, 끄는 중인지
        TabDrop tabDrop; bool tabGrouping; // 놓을 자리, 끌고 있는 게 그룹인지
        /// <summary>놓을 자리: Group 안(null = 밖)의 At번째 앞. Line: 표시할 줄 경계, Into: 이 줄(그룹 이름) 안으로.</summary>
        struct TabDrop { public string Group; public int At, Line, Into; }

        /// <summary>목록 안 높이 y(디자인 px)에 놓으면 어디로 갈지.</summary>
        static TabDrop DropAt(List<TabRow> rows, float y, bool group)
        {
            int n = rows.Count;
            var end = new TabDrop { At = n > 0 ? rows[n - 1].Node + 1 : 0, Line = n, Into = -1 };
            if (n == 0 || y >= n * TabRowH) return end; // 맨 아래 밖 = 그룹 밖 맨 끝
            int i = Mathf.Clamp((int)(y / TabRowH), 0, n - 1); float f = y / TabRowH - i; var r = rows[i];
            if (group)
            {
                // 그룹은 그룹 안에 못 들어가요: 덩어리의 위쪽 절반이면 앞, 아래쪽이면 뒤
                int a = i, b = i; while (a > 0 && rows[a - 1].Node == r.Node) a--; while (b < n - 1 && rows[b + 1].Node == r.Node) b++;
                bool after = y / TabRowH > (a + b + 1) / 2f;
                return new TabDrop { At = r.Node + (after ? 1 : 0), Line = after ? b + 1 : a, Into = -1 };
            }
            if (r.Kind == 2) return new TabDrop { Group = r.Group, At = 0, Line = -1, Into = i - 1 };
            if (r.Kind == 1)
            {
                if (f < 0.25f) return new TabDrop { At = r.Node, Line = i, Into = -1 };
                bool open = i + 1 < n && rows[i + 1].Node == r.Node && rows[i + 1].Kind == 0;
                if (f > 0.75f && open) return new TabDrop { Group = r.Group, At = 0, Line = i + 1, Into = -1 };
                if (f > 0.8f && (i + 1 >= n || rows[i + 1].Node != r.Node)) return new TabDrop { At = r.Node + 1, Line = i + 1, Into = -1 };
                return new TabDrop { Group = r.Group, At = r.At, Line = -1, Into = i };
            }
            int d = f > 0.5f ? 1 : 0;
            return new TabDrop { Group = r.Group, At = r.At + d, Line = i + d, Into = -1 };
        }

        /// <summary>누른 줄 끌기 (목록 밖으로 나가도 따라오게 자르기 전에). 그냥 눌렀다 뗐으면 그 줄 번호, 아니면 -1.</summary>
        int TabDrag(Event e, List<TabRow> rows, Rect box, float maxScroll)
        {
            if (tabPress < 0) return -1;
            if (tabPress >= rows.Count) { tabPress = -1; tabDragging = false; return -1; }
            float y = e.mousePosition.y;
            if (e.type == EventType.MouseDrag)
            {
                if (Mathf.Abs(y - tabPressY) > 4 * K) tabDragging = true;
                e.Use();
            }
            var p = rows[tabPress]; tabGrouping = p.Kind == 1;
            if (tabDragging)
            {
                // 가장자리면 저절로 스크롤
                if (e.type == EventType.Repaint && maxScroll > 0)
                {
                    float step = 360 * Mathf.Min(0.05f, Time.unscaledDeltaTime);
                    if (y < box.y + 12 * K) tabsScroll = Mathf.Max(0, tabsScroll - step);
                    else if (y > box.yMax - 12 * K) tabsScroll = Mathf.Min(maxScroll, tabsScroll + step);
                }
                tabDrop = DropAt(rows, Mathf.Clamp((y - box.y) / K, 0, box.height / K + 1) + tabsScroll, tabGrouping);
            }
            if (e.rawType != EventType.MouseUp) return -1;
            int pick = -1;
            if (!tabDragging) pick = tabPress;
            else
            {
                var nodes = TabNodes(OrderedTabs());
                if (tabGrouping ? TabTree.MoveGroup(nodes, p.Id, tabDrop.At) : TabTree.MoveTab(nodes, p.Id, tabDrop.Group, tabDrop.At)) { TabTree.Write(ov.CurrentPreset, nodes); Changed(false); }
            }
            tabPress = -1; tabDragging = false;
            e.Use();
            return pick;
        }

        void ToggleTabGroup(string id)
        {
            if (!settings.ClosedTabGroups.Remove(id)) settings.ClosedTabGroups.Add(id);
            Main.SaveSettings();
        }

        /// <summary>목록 맨 아래에 빈 그룹을 만들고 바로 이름을 적게 해요.</summary>
        void CreateTabGroup()
        {
            CommitEditIfAny();
            var nodes = TabNodes(OrderedTabs()); int no = 1;
            while (nodes.Exists(n => n.Group && n.Name == Loc.F("새 그룹 {0}", no))) no++;
            var g = new TabNode { Id = "tabgroup-" + Guid.NewGuid().ToString("N").Substring(0, 12), Name = Loc.F("새 그룹 {0}", no), Tabs = new List<string>() };
            nodes.Add(g); TabTree.Write(ov.CurrentPreset, nodes); Changed(false);
            tabsScroll = 1e6f;
            RenameTabGroup(g.Id, g.Name);
            Toast("그룹을 만들었어요. 탭을 끌어서 넣어요");
        }

        void RenameTabGroup(string id, string name)
        {
            editId = "tabgroup:" + id; editBuf = name; focusPending = true;
            editCommit = s =>
            {
                s = (s ?? "").Trim(); var nodes = TabNodes(OrderedTabs()); var g = nodes.Find(n => n.Group && n.Id == id);
                if (s.Length == 0 || g == null || g.Name == s) return;
                g.Name = s; TabTree.Write(ov.CurrentPreset, nodes); Changed(false);
            };
        }

        void OpenTabGroupMenu(string id, string name, Rect anchor)
        {
            var opts = Opts("이름 바꾸기", "rename", "그룹 풀기", "ungroup");
            OpenDropdown(new Rect(anchor.xMax - 130 * K, anchor.y, 130 * K, (opts.Count * 28 + 8) * K), opts, v =>
            {
                ReturnToTabs();
                if (v == "rename") { RenameTabGroup(id, name); return; }
                var nodes = TabNodes(OrderedTabs());
                if (!TabTree.Ungroup(nodes, id)) return;
                TabTree.Write(ov.CurrentPreset, nodes); Changed(false);
                Toast("그룹을 풀었어요");
            });
        }

        void ReturnToTabs() { pop = Pop.Tabs; tabsUnder = false; }

        void DrawTabsPopup(Event e)
        {
            var list = TabRows();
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
            int picked = act ? TabDrag(e, list, listBox, Mathf.Max(0, contentH - listH)) : -1;
            if (act && picked < 0 && tabPress < 0) list = TabRows(); // 방금 옮겼으면 새 순서로

            GUI.BeginClip(listBox);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - listBox.x;
            Ui.Oy = wy - listBox.y - tabsScroll * K;
            clipOrigin = new Vector2(listBox.x, listBox.y);
            bool inView = e.mousePosition.y >= 0 && e.mousePosition.y <= listBox.height;
            float y = y0 + 6;
            int menuFor = -1; Rect menuRect = default(Rect); string inGroup = GroupOfTab(Tab);
            for (int i = 0; i < list.Count; i++)
            {
                var L = list[i]; bool inside = L.Group != null && L.Kind != 1;
                float ind = inside ? 16 : 0;
                if (L.Kind == 1)
                {
                    // 그룹 칸: 이름 줄부터 안에 든 탭까지 한 상자로
                    int m = i; while (m + 1 < list.Count && list[m + 1].Node == L.Node) m++;
                    bool into = tabDragging && !tabGrouping && tabDrop.Into == i;
                    Ui.Box(Ui.R(x0 + 4, y, TabsW - 8, (m - i + 1) * TabRowH - 2), into ? Ui.Hex("#2f2849") : Ui.Hex("#1f1f22"), 7, into ? Ui.Accent : Ui.Hex("#38383b"), 1);
                }
                var r = inside ? Ui.R(x0 + 8, y, TabsW - 16, TabRowH - 4) : Ui.R(x0 + 4, y, TabsW - 8, TabRowH - 2);
                bool on = L.Kind == 0 && L.Id == Tab, held = tabDragging && i == tabPress;
                string eid = (L.Kind == 1 ? "tabgroup:" : "tabname:") + L.Id;
                if (on) Ui.Box(r, Ui.Hex("#343437"), 6);
                else if (act && !tabDragging && L.Kind != 2 && Ui.Hover(r)) Ui.Box(r, Ui.Hex("#2e2e31"), 6);
                if (L.Kind == 2) Ui.Text(Ui.R(x0 + 14 + ind, y, TabsW - 28 - ind, TabRowH - 4), "여기로 탭을 끌어 넣어요", 11.5f, Ui.Dim);
                else if (editId == eid) { Ui.Box(r, Ui.PillHover, 6, Ui.Accent, 1); DrawEditField(r); }
                else if (L.Kind == 1)
                {
                    bool shut = settings.ClosedTabGroups.Contains(L.Id), here = shut && L.Id == inGroup;
                    Ui.IconAt(Ui.R(x0 + 11, y + 9, 10, 10), shut ? "plus" : "minus", Ui.Dim);
                    Ui.IconAt(Ui.R(x0 + 27, y + 7.5f, 13, 13), "folder", held ? Ui.Dim : Ui.Icon);
                    Ui.TextFit(Ui.R(x0 + 46, y, TabsW - 84, TabRowH - 2), L.Name, 12.5f, held ? Ui.Dim : here ? Color.white : Ui.Value, TextAnchor.MiddleLeft, true);
                    Ui.Text(Ui.R(x0 + TabsW - 40, y, 28, TabRowH - 2), L.At.ToString(), 11, Ui.Dim, TextAnchor.MiddleRight);
                }
                else Ui.TextFit(Ui.R(x0 + 14 + ind, y, TabsW - 28 - ind, r.height / K), L.Name, 12.5f, held ? Ui.Dim : on ? Ui.Value : Ui.Label, TextAnchor.MiddleLeft, on);
                if (act && inView && L.Kind != 2 && editId != eid && e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                {
                    if (e.button == 0) { CommitEditIfAny(); tabPress = i; tabPressY = ToScreen(new Rect(0, e.mousePosition.y, 0, 0)).y; tabDragging = false; }
                    else if (e.button == 1) { menuFor = i; menuRect = ToScreen(r); }
                    e.Use();
                }
                y += TabRowH;
            }
            if (tabDragging && tabDrop.Line >= 0)
            {
                float li = tabDrop.Group != null ? 16 : 0; // 그룹 안이면 안쪽으로 들여서
                Ui.Fill(Ui.R(x0 + 8 + li, y0 + 5 + Mathf.Clamp(tabDrop.Line * TabRowH, 1, contentH - 2) - (li > 0 ? 1 : 0), TabsW - 16 - li, 2), Ui.Accent); // 놓을 자리
            }
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;

            float by = y0 + 6 + listH;
            if (list.Count > 0) { Ui.Fill(Ui.R(x0 + 8, by + 3, TabsW - 16, 1), Ui.Hex("#38383b")); by += 7; }
            float bw = (TabsW - 12) / 2;
            var add = Ui.R(x0 + 4, by, bw, TabRowH - 2); var grp = Ui.R(x0 + 8 + bw, by, bw, TabRowH - 2);
            if (act && !tabDragging && Ui.Hover(add)) Ui.Box(add, Ui.Hex("#2e2e31"), 6);
            if (act && !tabDragging && Ui.Hover(grp)) Ui.Box(grp, Ui.Hex("#2e2e31"), 6);
            Ui.IconAt(Ui.R(x0 + 12, by + 8, 12, 12), "plus", Ui.Dim);
            Ui.TextFit(Ui.R(x0 + 29, by, bw - 28, TabRowH - 2), "탭 생성", 12.5f, Ui.Label);
            Ui.IconAt(Ui.R(x0 + 15 + bw, by + 7.5f, 13, 13), "folder", Ui.Dim);
            Ui.TextFit(Ui.R(x0 + 33 + bw, by, bw - 28, TabRowH - 2), "그룹 만들기", 12.5f, Ui.Label);

            if (!act) return;
            if (picked >= 0)
            {
                var L = list[picked];
                if (L.Kind == 1) { ToggleTabGroup(L.Id); return; }
                ClosePop(); if (L.Id != Tab) SwitchTab(L.Id); return;
            }
            if (menuFor >= 0)
            {
                CommitEditIfAny(); var L = list[menuFor];
                if (L.Kind == 1) OpenTabGroupMenu(L.Id, L.Name, menuRect); else OpenTabMenu(L.Id, menuRect);
                tabsUnder = true; return;
            }
            if (Ui.Click(add)) CreateTab();
            else if (Ui.Click(grp)) CreateTabGroup();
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
