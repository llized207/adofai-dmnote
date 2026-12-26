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
    /// 레이어 패널 (요소 목록·순서·숨기기), 아래 도구 막대 (지우개=초기화, 레이어, 캔버스 색, 추가),
    /// 여러 개 고른 요소 정렬·분배.
    /// </summary>
    public sealed partial class EditorWindow
    {
        bool layerPage;
        float layerScroll;

        sealed class Layer { public int Kind, Index; public float Z; public string Name; public bool Hidden, Locked; public Dictionary<string, object> El; public string GroupId; public bool Indent; }

        List<Layer> Layers()
        {
            var list = new List<Layer>();
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr == null) continue;
                for (int i = 0; i < arr.Count; i++)
                {
                    var el = arr[i] as Dictionary<string, object>;
                    if (el == null) continue;
                    list.Add(new Layer
                    {
                        Kind = kind, Index = i, El = el,
                        Z = J.Num(el, "zIndex", kind == 0 ? i : 0),
                        Hidden = J.Bool(el, "hidden", false), Locked = IsLocked(el),
                        Name = LayerName(kind, i, el),
                    });
                }
            }
            // 위에 그려지는 것이 위로
            list.Sort((a, b) =>
            {
                int c = b.Z.CompareTo(a.Z);
                if (c != 0) return c;
                c = b.Kind.CompareTo(a.Kind);
                return c != 0 ? c : b.Index.CompareTo(a.Index);
            });
            return list;
        }

        /// <summary>레이어 목록의 그림: 추가 메뉴와 같은 것.</summary>
        string KindIcon(int kind, int index)
        {
            if (kind == 0) return "el-key";
            if (kind == 1) return "el-kps";
            if (kind == 4) return "el-graph";
            if (kind == 5) return "el-knob";
            if (kind == 6) return "el-cursor";
            var l = ElemList(kind);
            var el = l != null && index >= 0 && index < l.Count ? l[index] as Dictionary<string, object> : null;
            if (kind == 2) return TextStyle(el) != null ? "text" : "image";
            return CamRef.IsPuppet(el) ? "el-puppet" : CamRef.IsVideo(el) ? "el-video" : CamRef.IsScreen(el) ? "el-monitor" : "el-cam";
        }

        string LayerName(int kind, int i, Dictionary<string, object> el)
        {
            string ln = J.Str(el, "layerName");
            if (!string.IsNullOrEmpty(ln)) return ln;
            if (kind == 1) return StatsTracker.Label(J.Str(el, "statType", "kps"));
            if (kind == 2 && TextStyle(el as Dictionary<string, object>) != null) return TextName(TextStyle(el as Dictionary<string, object>));
            if (kind == 2) return Loc.F("이미지 {0}", i + 1);
            if (kind == 3 && CamRef.IsVideo(el))
            {
                string vf = VideoName(el);
                return vf.Length > 0 ? vf : Loc.F("영상 {0}", i + 1);
            }
            if (kind == 3 && CamRef.IsPuppet(el)) { string pn = PuppetName(el); return pn.Length > 0 ? pn : Loc.F("버츄얼 {0}", i + 1); }
            if (kind == 3) return Loc.F(CamRef.IsScreen(el) ? "모니터 화면 {0}" : "캠 {0}", i + 1);
            if (kind == 4) return Loc.F("그래프 {0}", i + 1);
            if (kind == 5) return Loc.F("노브 {0}", i + 1);
            if (kind == 6) return Loc.F("커서 트래커 {0}", i + 1);
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            object slot = keys != null && i < keys.Count ? keys[i] : null;
            var s = slot as string;
            if (s != null) return s.Trim().Length > 0 ? KeyLabels.Display(s.Trim().ToUpperInvariant()) : "빈 키";
            var m = J.Arr(slot, "keys");
            if (m != null && m.Count > 0) return Loc.F("{0} 외 {1}", KeyLabels.Display(Convert.ToString(m[0]).ToUpperInvariant()), m.Count - 1);
            return "빈 키";
        }

        /// <summary>목록 순서대로 zIndex를 다시 매기고 i번과 j번을 바꿔요.</summary>
        void SwapLayers(List<Layer> list, int i, int j)
        {
            if (i < 0 || j < 0 || i >= list.Count || j >= list.Count) return;
            var t = list[i]; list[i] = list[j]; list[j] = t;
            for (int k = 0; k < list.Count; k++) list[k].El["zIndex"] = (double)(list.Count - 1 - k);
            Changed(false);
        }

        int canvasTab;                 // 0 레이어, 1 그리드
        int layerPress = -1;           // 누른 줄 (목록 번호)
        bool layerDragging;
        float layerPressY, layerDropAt = -1;

        /// <summary>목록에서 from 줄을 to 자리로 옮기고 zIndex를 다시 매겨요 (위 = 앞).</summary>
        void MoveLayer(List<Layer> list, int from, int to)
        {
            if (from < 0 || from >= list.Count) return;
            to = Mathf.Clamp(to, 0, list.Count);
            var L = list[from];
            // 끄는 덩어리: 그룹 머리줄이면 펼쳐진 요소들까지 같이
            int cnt = 1;
            if (L.El == null)
                while (from + cnt < list.Count && list[from + cnt].El != null && list[from + cnt].Indent && list[from + cnt].GroupId == L.GroupId) cnt++;
            if (to >= from && to <= from + cnt) return; // 제자리
            var block = list.GetRange(from, cnt);
            list.RemoveRange(from, cnt);
            if (to > from) to -= cnt;
            list.Insert(to, block[0]);
            for (int b = 1; b < block.Count; b++) list.Insert(to + b, block[b]);
            // 요소 하나를 그룹 안(머리줄 바로 아래나 그룹 요소 사이)에 놓으면 그 그룹으로, 밖에 놓으면 그룹에서 빠져요
            if (L.El != null)
            {
                Layer prev = to > 0 ? list[to - 1] : null, next = to + 1 < list.Count ? list[to + 1] : null;
                string join = null;
                if (prev != null && prev.El == null && !collapsedGroups.Contains(prev.GroupId)) join = prev.GroupId;
                else if (prev != null && prev.Indent && next != null && next.Indent && next.GroupId == prev.GroupId) join = prev.GroupId;
                string had = GroupOf(L.El);
                if (join != null) { L.El["groupId"] = join; L.GroupId = join; L.Indent = true; }
                else if (had != null) { L.El.Remove("groupId"); L.Indent = false; }
            }
            var flat = FlattenRows(list);
            for (int k = 0; k < flat.Count; k++) flat[k].El["zIndex"] = (double)(flat.Count - 1 - k);
            CleanupGroups();
            Changed(false);
        }

        /// <summary>고른 요소들을 맨 위로 / 맨 아래로 (그리는 순서).</summary>
        void MoveToEdge(bool top)
        {
            var picked = new HashSet<Dictionary<string, object>>();
            foreach (var e in WithAttached(new List<int>(Selected()))) { var el = ElAt(e); if (el != null) picked.Add(el); }
            if (picked.Count == 0) return;
            var list = Layers(); // 위 = 앞
            var mine = list.FindAll(x => picked.Contains(x.El));
            var rest = list.FindAll(x => !picked.Contains(x.El));
            var order = new List<Layer>();
            if (top) { order.AddRange(mine); order.AddRange(rest); }
            else { order.AddRange(rest); order.AddRange(mine); }
            for (int k = 0; k < order.Count; k++) order[k].El["zIndex"] = (double)(order.Count - 1 - k);
            Changed(false);
            Toast(top ? "맨 위로 올렸어요" : "맨 아래로 내렸어요");
        }

        /// <summary>레이어 목록에서 요소 오른쪽 클릭 메뉴.</summary>
        void OpenLayerMenu(Rect anchor)
        {
            var opts = Opts("맨 위로", "top", "맨 아래로", "bottom");
            opts.Add(LockOpt(SelectedEls().TrueForAll(IsLocked)));
            if (MultiCount >= 2) opts.Add(new KeyValuePair<string, string>("그룹으로 묶기", "group"));
            if (SelectionHasGroup()) opts.Add(new KeyValuePair<string, string>("그룹 풀기", "ungroup"));
            opts.Add(new KeyValuePair<string, string>("복제", "dup"));
            opts.Add(new KeyValuePair<string, string>("삭제", "del"));
            float h = (opts.Count * 28 + 8) * K;
            OpenDropdown(new Rect(anchor.x, anchor.yMax + 2, 150 * K, h), opts, v =>
            {
                if (v == "top") MoveToEdge(true);
                else if (v == "lock") ToggleLockSelected();
                else if (v == "bottom") MoveToEdge(false);
                else if (v == "group") GroupSelected();
                else if (v == "ungroup") UngroupSelected();
                else if (v == "dup") Duplicate();
                else if (v == "del") DeleteSelected();
            });
        }

        /// <summary>캔버스 패널 (아무것도 안 골랐을 때): 레이어 / 그리드.</summary>
        void DrawLayerPage(Event e)
        {
            Ui.Text(Ui.R(675 + DX, 42, 120, 22), "캔버스", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            var lr = Ui.R(842 + DX, 42, 22, 22);
            if (selKind >= 0)
            {
                // 고른 요소가 있으면 속성으로 돌아가기
                Ui.IconAt(Ui.R(845 + DX, 45, 16, 16), "sliders", Ui.Hover(lr) ? Ui.Value : Ui.Icon);
                if (Ui.Click(lr)) { layerPage = false; return; }
            }
            Ui.IconAt(Ui.R(872 + DX, 45, 16, 16), "panel", Ui.Icon);
            if (Ui.Click(Ui.R(869 + DX, 42, 22, 22))) { panelOpen = false; layerPage = false; return; }

            // 탭
            Ui.Box(Ui.R(674 + DX, 74, 216, 30), Ui.Card, 8);
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.R(676 + DX + i * 106, 76, 106, 26);
                bool on = i == canvasTab;
                if (on) Ui.Box(r, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                Ui.Text(r, i == 0 ? "레이어" : "그리드", 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                if (Ui.Click(r)) { CommitEditIfAny(); canvasTab = i; }
            }
            if (canvasTab == 1) { DrawGridTab(e); return; }

            var list = LayerRows(Layers());
            float top = 112;
            var box = Ui.R(674 + DX, top, 216, BarY - top - 8);
            float rowH = 30, viewH = BarY - top - 8;
            float contentH = list.Count * rowH + 4;
            if (e.type == EventType.ScrollWheel && box.Contains(e.mousePosition) && !Ui.Blocked)
            {
                layerScroll = Mathf.Clamp(layerScroll + e.delta.y * 18f, 0, Mathf.Max(0, contentH - viewH));
                e.Use();
            }
            layerScroll = Mathf.Clamp(layerScroll, 0, Mathf.Max(0, contentH - viewH));
            GUI.BeginClip(box);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - box.x;
            Ui.Oy = wy - box.y - layerScroll * K;
            clipOrigin = new Vector2(box.x, box.y);
            var m = e.mousePosition; // 클립 안 좌표
            // 위에 뜬 메뉴(추가·오른쪽 클릭 등)를 누른 건 뒤의 줄이 받지 않아요
            bool inView = !Ui.Blocked && m.y >= 0 && m.y <= box.height && m.x >= 0 && m.x <= box.width;
            float y = top;
            if (list.Count == 0) Ui.Text(Ui.R(678 + DX, y, 208, 30), "레이어 없음", 12, Ui.Dim, TextAnchor.MiddleCenter);

            // 끌어서 순서 바꾸기
            if (layerPress >= 0 && e.type == EventType.MouseDrag)
            {
                if (Mathf.Abs(m.y - layerPressY) > 4 * K) layerDragging = true;
                if (layerDragging)
                {
                    float rel = (m.y / K + layerScroll - 0) ; // 클립 안 디자인 좌표
                    layerDropAt = Mathf.Clamp(Mathf.Round(rel / rowH), 0, list.Count);
                    // 가장자리면 저절로 스크롤
                    if (m.y < 12 * K) layerScroll = Mathf.Max(0, layerScroll - 6);
                    else if (m.y > box.height - 12 * K) layerScroll = Mathf.Min(Mathf.Max(0, contentH - viewH), layerScroll + 6);
                }
                e.Use();
            }
            if (layerPress >= 0 && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                if (layerDragging && layerDropAt >= 0 && layerPress < list.Count) MoveLayer(list, layerPress, (int)layerDropAt);
                else if (layerPress < list.Count)
                {
                    var L = list[layerPress];
                    if (e.shift && selKind >= 0) SelectRows(list, layerPress, e.control || e.command);
                    else if (L.El == null) { SelectGroup(L.GroupId); layerFrom = El(); }
                    else
                    {
                        if ((e.control || e.command) && !L.Locked && !PrimaryLocked) ToggleSelect(L.Kind, L.Index);
                        else SelectSingle(L.Kind, L.Index);
                        layerFrom = L.El;
                    }
                }
                layerPress = -1; layerDragging = false; layerDropAt = -1;
                if (e.type == EventType.MouseUp) e.Use();
                list = LayerRows(Layers());
            }

            for (int i = 0; i < list.Count; i++)
            {
                var L = list[i];
                var r = Ui.R(678 + DX, y, 208, rowH - 2);
                if (r.yMax >= 0 && r.y <= box.height && L.El == null)
                {
                    // 그룹 머리줄: 접기 화살표, 폴더, 이름, 눈 (그룹 전체)
                    var mem = GroupMembers(L.GroupId) ?? new List<int>();
                    bool allSel = mem.Count > 0 && Multi && mem.TrueForAll(x => sel.Contains(x));
                    bool hovG = !layerDragging && inView && r.Contains(m);
                    if (allSel) Ui.Box(r, Ui.Hex("#2f2849"), 6);
                    else if (hovG) Ui.Box(r, Ui.Hex("#28282b"), 6);
                    bool coll = collapsedGroups.Contains(L.GroupId);
                    var arrow = Ui.R(680 + DX, y, 16, rowH - 2);
                    Ui.IconAt(Ui.R(682 + DX, y + 9, 11, 11), coll ? "plus" : "minus", Ui.Hover(arrow) ? Ui.Value : Ui.Icon);
                    Ui.IconAt(Ui.R(698 + DX, y + 7.5f, 13, 13), "folder", L.Hidden ? Ui.Hex("#5a5a5e") : Ui.Icon);
                    var nameR = Ui.R(716 + DX, y, 120, rowH - 2);
                    LockIcon(y, L.Locked, hovG || allSel);
                    var lockG = Ui.R(838 + DX, y + 4, 20, 20);
                    if (editId == "grp:" + L.GroupId) TextField(editId, nameR, L.Name, null);
                    else Ui.TextFit(nameR, L.Name, 12, L.Hidden ? Ui.Dim : Ui.Value, TextAnchor.MiddleLeft, true);
                    var eyeG = Ui.R(858 + DX, y + 4, 22, 20);
                    if (L.Hidden || hovG || allSel)
                    {
                        Ui.IconAt(Ui.R(862 + DX, y + 6, 15, 15), "eye", L.Hidden ? Ui.Hex("#5a5a5e") : Ui.Icon);
                        if (L.Hidden) Ui.Fill(Ui.R(861 + DX, y + 13, 17, 1.4f), Ui.Hex("#9a9aa0"));
                    }
                    if (inView && !layerDragging && e.type == EventType.MouseDown && r.Contains(m) && editId != "grp:" + L.GroupId)
                    {
                        if (e.button == 1) { CommitEditIfAny(); OpenGroupMenu(L.GroupId, new Rect(m.x + clipOrigin.x, m.y + clipOrigin.y, 1, 1)); }
                        else if (e.button == 0 && arrow.Contains(m)) { if (coll) collapsedGroups.Remove(L.GroupId); else collapsedGroups.Add(L.GroupId); }
                        else if (e.button == 0 && lockG.Contains(m)) { CommitEditIfAny(); SetLocked(GroupEls(L.GroupId), !L.Locked); }
                        else if (e.button == 0 && eyeG.Contains(m) && (L.Hidden || hovG || allSel))
                        {
                            bool hide = !L.Hidden;
                            for (int kind = 0; kind < KindCount; kind++)
                            {
                                var arr = ElemList(kind);
                                if (arr == null) continue;
                                foreach (var o in arr) { var gel = o as Dictionary<string, object>; if (gel != null && GroupOf(gel) == L.GroupId) gel["hidden"] = hide; }
                            }
                            if (hide) selKind = -1;
                            Changed(false);
                        }
                        else if (e.button == 0 && e.clickCount >= 2)
                        {
                            CommitEditIfAny();
                            string gid = L.GroupId;
                            editId = "grp:" + gid; editBuf = L.Name;
                            editCommit = t => { t = (t ?? "").Trim(); var defs = GroupDefs(false); if (defs == null || t.Length == 0) return; foreach (var d in defs) if (J.Str(d, "id") == gid) ((Dictionary<string, object>)d)["name"] = t; Changed(false); };
                            focusPending = true;
                        }
                        else if (e.button == 0) { CommitEditIfAny(); layerPress = i; layerPressY = m.y; layerDragging = false; }
                        e.Use();
                    }
                }
                else if (r.yMax >= 0 && r.y <= box.height)
                {
                    int enc = Enc(L.Kind, L.Index);
                    bool on = (Multi && sel.Contains(enc)) || (!Multi && selKind == L.Kind && selIndex == L.Index);
                    bool dragged = layerDragging && i == layerPress;
                    bool hov = !layerDragging && inView && r.Contains(m);
                    if (on) Ui.Box(r, Ui.Hex("#3a2f5c"), 6);
                    else if (hov || dragged) Ui.Box(r, Ui.Hex("#28282b"), 6);
                    string icon = KindIcon(L.Kind, L.Index);
                    var col = L.Hidden ? Ui.Hex("#5a5a5e") : Ui.Icon;
                    float ind = L.Indent ? 14 : 0;
                    Ui.IconAt(Ui.R(686 + DX + ind, y + 7.5f, 13, 13), icon, col);
                    Ui.TextFit(Ui.R(708 + DX + ind, y, 128 - ind, rowH - 2), L.Name, 12, L.Hidden ? Ui.Dim : Ui.Value, TextAnchor.MiddleLeft, on);
                    // 눈: 숨긴 것은 늘, 나머지는 마우스를 올렸을 때
                    LockIcon(y, L.Locked, hov || on);
                    var lockR = Ui.R(838 + DX, y + 4, 20, 20);
                    var eye = Ui.R(858 + DX, y + 4, 22, 20);
                    if (L.Hidden || hov || on)
                    {
                        Ui.IconAt(Ui.R(862 + DX, y + 6, 15, 15), "eye", L.Hidden ? Ui.Hex("#5a5a5e") : Ui.Icon);
                        if (L.Hidden) Ui.Fill(Ui.R(861 + DX, y + 13, 17, 1.4f), Ui.Hex("#9a9aa0"));
                    }
                    if (inView && !layerDragging && e.type == EventType.MouseDown && e.button == 1 && r.Contains(m))
                    {
                        // 오른쪽 클릭: 고른 것 안이면 그대로, 아니면 이것만 골라서 메뉴
                        CommitEditIfAny();
                        if (!on) SelectSingle(L.Kind, L.Index);
                        OpenLayerMenu(new Rect(m.x + clipOrigin.x, m.y + clipOrigin.y, 1, 1));
                        e.Use();
                    }
                    if (inView && !layerDragging && e.type == EventType.MouseDown && e.button == 0 && r.Contains(m))
                    {
                        if (lockR.Contains(m)) { CommitEditIfAny(); SetLocked(new List<Dictionary<string, object>> { L.El }, !L.Locked); }
                        else if (eye.Contains(m) && (L.Hidden || hov || on))
                        {
                            L.El["hidden"] = !L.Hidden;
                            if (!L.Hidden && selKind == L.Kind && selIndex == L.Index) selKind = -1;
                            Changed(false);
                        }
                        else { CommitEditIfAny(); layerPress = i; layerPressY = m.y; layerDragging = false; }
                        e.Use();
                    }
                }
                y += rowH;
            }
            // 놓을 자리 선
            if (layerDragging && layerDropAt >= 0)
            {
                float ly = top + layerDropAt * rowH - 1;
                Ui.Fill(Ui.R(678 + DX, ly - 1, 208, 2), Ui.Accent);
            }
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;
        }

        float gridScroll;

        void DrawGridTab(Event e)
        {
            var s = settings;
            var cards = new List<CardDef>();
            var a = new CardDef();
            a.Rows.Add(new Row { Kind = RK.Number, Id = "gsnap", OnRelease = true, Label = "그리드 스냅 크기", Suffix = "px", GetN = () => s.GridSnap, SetN = v => { s.GridSnap = Mathf.Clamp(Mathf.Round(v), 0, 100); Main.SaveSettings(); } });
            a.Rows.Add(new Row { Kind = RK.Number, Id = "uiscale", OnRelease = true, Label = "편집 창 크기", Suffix = "%", GetN = () => Mathf.Round(s.EditorScale * 100), SetN = v => { s.EditorScale = Mathf.Clamp(Mathf.Round(v), 50, 150) / 100f; Main.SaveSettings(); } });
            a.Rows.Add(new Row { Kind = RK.Number, Id = "omargin", OnRelease = true, Label = "오버레이 여백", Suffix = "px", GetN = () => s.OverlayMargin, SetN = v => { s.OverlayMargin = Mathf.Clamp(Mathf.Round(v), 0, 300); Main.SaveSettings(); } });
            cards.Add(a);
            var b = new CardDef();
            b.Rows.Add(new Row { Kind = RK.Toggle, Label = "미니맵 표시", GetB = () => s.ShowMinimap, SetB = v => { s.ShowMinimap = v; Main.SaveSettings(); } });
            b.Rows.Add(new Row { Kind = RK.Toggle, Label = "게임 화면 표시", GetB = () => s.ShowScreen, SetB = v => { s.ShowScreen = v; Main.SaveSettings(); } });
            cards.Add(b);
            var c = new CardDef();
            c.Rows.Add(new Row { Kind = RK.Toggle, Label = "정렬 가이드", GetB = () => s.AlignGuide, SetB = v => { s.AlignGuide = v; Main.SaveSettings(); } });
            c.Rows.Add(new Row { Kind = RK.Toggle, Label = "간격 일치 가이드", GetB = () => s.SpacingGuide, SetB = v => { s.SpacingGuide = v; Main.SaveSettings(); } });
            c.Rows.Add(new Row { Kind = RK.Toggle, Label = "크기 일치 가이드", GetB = () => s.SizeGuide, SetB = v => { s.SizeGuide = v; Main.SaveSettings(); } });
            cards.Add(c);
            // 창이 작으면 스크롤 (패널 밖으로 넘치지 않게 잘라요)
            float top = 112;
            var box = Ui.R(670 + DX, top, 224, BarY - top - 6);
            float contentH = 0;
            foreach (var card in cards) contentH += RowsH(card.Rows) + 10;
            contentH += 40;
            float viewH = BarY - top - 6;
            if (e.type == EventType.ScrollWheel && box.Contains(e.mousePosition) && !Ui.Blocked)
            {
                gridScroll = Mathf.Clamp(gridScroll + e.delta.y * 18f, 0, Mathf.Max(0, contentH - viewH));
                e.Use();
            }
            gridScroll = Mathf.Clamp(gridScroll, 0, Mathf.Max(0, contentH - viewH));
            GUI.BeginClip(box);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - box.x;
            Ui.Oy = wy - box.y - gridScroll * K;
            clipOrigin = new Vector2(box.x, box.y);
            float y = top;
            foreach (var card in cards)
            {
                float h = RowsH(card.Rows);
                Ui.Box(Ui.R(674 + DX, y, 216, h), Ui.Card, 9);
                float ry = y + 4;
                foreach (var row in card.Rows) { DrawRow(row, 674 + DX, ry, 216, null); ry += RowH(row); }
                y += h + 10;
            }
            Ui.Text(Ui.R(678 + DX, y, 208, 30), "오버레이 여백 = 화면 가장자리와의 거리", 10.5f, Ui.Dim);
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;
        }

        // ── 아래 도구 ──
        void ToolClick(int i, Rect r)
        {
            switch (i)
            {
                case 1: // 지우개: 초기화
                    {
                        var opts = Opts("카운터 초기화 (지금 탭)", "counts", "탭 초기화 (모든 요소 지우기)", "tab");
                        float h = (opts.Count * 28 + 8) * K, w = 220 * K;
                        OpenDropdown(new Rect(r.x, r.y - h - 4 * K, w, h), opts, v =>
                        {
                            if (v == "counts") { ov.ResetCounts(); Toast("카운터를 초기화했어요"); }
                            else
                            {
                                var c = Opts("정말 지울까요? (Ctrl+Z로 되돌릴 수 있어요)", "", "지우기", "yes");
                                OpenDropdown(new Rect(r.x, r.y - (c.Count * 28 + 8) * K - 4 * K, 280 * K, (c.Count * 28 + 8) * K), c, v2 =>
                                {
                                    if (v2 != "yes") return;
                                    for (int kind = 0; kind < KindCount; kind++) { var arr = ElemList(kind); if (arr != null) arr.Clear(); }
                                    var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
                                    if (keys != null) keys.Clear();
                                    selKind = -1; sel.Clear();
                                    Changed(false);
                                    Toast("탭을 비웠어요");
                                });
                            }
                        });
                        break;
                    }
                case 2: // 레이어
                    layerPage = !layerPage;
                    if (layerPage) { panelOpen = true; fontPage = false; CloseSub(); }
                    break;
                case 3: // 캔버스 색 (배경색)
                    {
                        var root = ov.CurrentPreset.Root;
                        var row = new Row
                        {
                            Kind = RK.ColorRow, Label = "캔버스 색상",
                            Acc = _ => CAcc.Custom(
                                () => Css.ParseOr(J.Str(root, "backgroundColor"), new RGBA(0, 0, 0, 0)),
                                c => { root["backgroundColor"] = ColorString(c); Changed(false); }),
                        };
                        OpenColorPicker(r, row);
                        popRect.x = Mathf.Clamp(r.x, wx, wx + (WW - PW) * K);
                        popRect.y = r.y - popRect.height - 6 * K;
                        if (!settings.ShowBackground) Toast("게임 화면에 보이려면 [표시] 탭 '배경색'을 켜 주세요");
                        break;
                    }
                case 4: // 추가
                    {
                        var opts = Opts("키 추가", "key", "KPS 칸 추가", "stat", "그래프 추가", "graph", "노브 추가", "knob", "커서 트래커 추가", "cursor", "텍스트 추가", "text", "이미지 추가 (파일 고르기)", "sprite", "그림 그리기", "draw", "캠 추가", "cam", "영상 추가 (파일 고르기)", "video", "모니터 화면 추가", "monitor", "버츄얼 추가 (파일 고르기)", "puppet");
                        float h = (opts.Count * 28 + 8) * K, w = 230 * K;
                        float cx = viewX + canvasRect.width / 2 / Z, cy = viewY + (BarY - TitleH) * K / 2 / Z;
                        OpenDropdown(new Rect(r.x, r.y - h - 4 * K, w, h), opts, v =>
                        {
                            if (v == "key") AddKey(cx, cy);
                            else if (v == "stat") AddStat(cx, cy);
                            else if (v == "cam") AddCam(cx, cy);
                            else if (v == "video") AddVideo(cx, cy);
                            else if (v == "monitor") AddMonitor(cx, cy);
                            else if (v == "puppet") AddPuppet(cx, cy);
                            else if (v == "draw") OpenPaintNew(cx, cy);
                            else if (v == "text") AddTextElement(cx, cy);
                            else if (v == "graph") AddGraph(cx, cy);
                            else if (v == "knob") AddKnob(cx, cy);
                            else if (v == "cursor") AddCursor(cx, cy);
                            else AddSprite(cx, cy);
                        }, true);
                        break;
                    }
            }
        }

        void AddGraph(float cx, float cy)
        {
            var list = EnsureArr("graphPositions");
            float w = 120, h = 60, maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            list.Add(new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                { "zIndex", (double)(maxZ + 1) },
                { "statType", "kps" }, { "graphType", "line" }, { "graphSpeed", 1000.0 }, { "graphColor", "#86EFAC" }, { "showAvgLine", true },
            });
            SelectSingle(4, list.Count - 1);
            panelOpen = true; layerPage = false;
            Changed(false);
            Toast("그래프를 추가했어요");
        }

        void AddKnob(float cx, float cy)
        {
            var list = EnsureArr("knobPositions");
            float w = 60, h = 60, maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            list.Add(new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                { "zIndex", (double)(maxZ + 1) },
                { "axisId", "WHEEL:VERTICAL" }, { "sensitivity", 1.0 }, { "reverse", false },
            });
            SelectSingle(5, list.Count - 1);
            panelOpen = true; layerPage = false;
            Changed(false);
            Toast("노브를 추가했어요. 마우스 휠로 돌아가요");
        }

        void AddCursor(float cx, float cy)
        {
            var list = EnsureArr(CursorTree.Map);
            float w = 160, h = Mathf.Round(160 / CursorInput.Aspect), maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            list.Add(new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                { "zIndex", (double)(maxZ + 1) },
                { "mode", "position" }, { "aspect", "locked" },
            });
            SelectSingle(6, list.Count - 1);
            panelOpen = true; layerPage = false;
            Changed(false);
            Toast("커서 트래커를 추가했어요");
        }

        void AddCam(float cx, float cy)
        {
            var list = EnsureArr("camPositions");
            float w = 320, h = 180;
            float maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            list.Add(new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                { "rotation", 0.0 }, { "hidden", false }, { "zIndex", (double)(maxZ + 1) },
                { "device", "" },
                { "cropLeft", 0.0 }, { "cropRight", 0.0 }, { "cropTop", 0.0 }, { "cropBottom", 0.0 },
                { "flipX", false }, { "flipY", false },
            });
            SelectSingle(3, list.Count - 1);
            panelOpen = true; layerPage = false;
            Changed(false);
            Toast(CamManager.DeviceNames().Length == 0 ? "캠을 추가했어요 (연결된 캠이 없어요)" : "캠을 추가했어요");
        }

        void AddSprite(float cx, float cy)
        {
            PickImageFile((reference, iw, ih) =>
                AddSpriteWith(reference, iw, ih, cx, cy, 100, iw > 0 ? Mathf.Round(100f * ih / iw) : 100, "이미지를 추가했어요"));
        }

        void AddSpriteWith(string reference, int iw, int ih, float cx, float cy, float w, float h, string msg, Dictionary<string, object> paintLayers = null, Dictionary<string, object> host = null, bool turn = true)
        {
                var list = EnsureArr("spritePositions");
                float maxZ = 0;
                foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
                list.Add(new Dictionary<string, object>
                {
                    { "id", Guid.NewGuid().ToString() },
                    { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                    { "rotation", 0.0 }, { "hidden", false }, { "zIndex", (double)(maxZ + 1) },
                    { "baseImage", reference },
                    { "referenceNaturalSize", new Dictionary<string, object> { { "source", reference }, { "width", (double)iw }, { "height", (double)ih } } },
                    { "pivot", new Dictionary<string, object> { { "x", 0.5 }, { "y", 0.5 } } },
                    { "idleTransform", new Dictionary<string, object> { { "x", 0.0 }, { "y", 0.0 }, { "rotation", 0.0 }, { "scale", 1.0 } } },
                    { "poses", new List<object>() },
                    { "activation", "whileHeld" }, { "pressDurationMs", 300.0 }, { "transitionMs", 0.0 },
                    { "transitionEasing", "cubic-bezier(0.4, 0, 0.2, 1)" },
                });
                if (paintLayers != null) ((Dictionary<string, object>)list[list.Count - 1])["paintLayers"] = paintLayers;
                if (host != null) Attach((Dictionary<string, object>)list[list.Count - 1], host, turn);
                SelectSingle(2, list.Count - 1);
                panelOpen = true; layerPage = false;
                Changed(false);
                Toast(msg);
        }

        // ── 정렬·분배 (여러 개 선택) ──
        void Align(string how)
        {
            var items = new List<Dictionary<string, object>>();
            foreach (var e in sel) { var el = ElAt(e); if (el != null) items.Add(el); }
            if (items.Count < 2) return;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var el in items)
            {
                float x = J.Num(el, "dx", 0), y = J.Num(el, "dy", 0), w = J.Num(el, "width", 60), h = J.Num(el, "height", 60);
                minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x + w); maxY = Mathf.Max(maxY, y + h);
            }
            if (how == "dh" || how == "dv")
            {
                bool hz = how == "dh";
                if (items.Count < 3) { Toast("분배는 3개 이상 골라야 해요"); return; }
                items.Sort((a, b) => (hz ? J.Num(a, "dx", 0) + J.Num(a, "width", 60) / 2 : J.Num(a, "dy", 0) + J.Num(a, "height", 60) / 2)
                    .CompareTo(hz ? J.Num(b, "dx", 0) + J.Num(b, "width", 60) / 2 : J.Num(b, "dy", 0) + J.Num(b, "height", 60) / 2));
                float total = 0;
                foreach (var el in items) total += hz ? J.Num(el, "width", 60) : J.Num(el, "height", 60);
                float gap = ((hz ? maxX - minX : maxY - minY) - total) / (items.Count - 1);
                float pos = hz ? minX : minY;
                foreach (var el in items)
                {
                    el[hz ? "dx" : "dy"] = Round(pos);
                    pos += (hz ? J.Num(el, "width", 60) : J.Num(el, "height", 60)) + gap;
                }
            }
            else
                foreach (var el in items)
                {
                    float w = J.Num(el, "width", 60), h = J.Num(el, "height", 60);
                    switch (how)
                    {
                        case "l": el["dx"] = Round(minX); break;
                        case "ch": el["dx"] = Round((minX + maxX) / 2 - w / 2); break;
                        case "r": el["dx"] = Round(maxX - w); break;
                        case "t": el["dy"] = Round(minY); break;
                        case "cv": el["dy"] = Round((minY + maxY) / 2 - h / 2); break;
                        case "b": el["dy"] = Round(maxY - h); break;
                    }
                }
            Changed(false);
        }
    }
}
