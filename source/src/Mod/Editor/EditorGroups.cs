// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 8f753ed)의 레이어 그룹 모양(layerGroups[탭] = {id, name},
// 요소의 groupId)을 따른 부분이 있어요. 수정: 2026-12-21, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 레이어 그룹: 캔버스에서 누르면 그룹 전체가 골라지고, 한 번 더 누르면 그 요소만.
    /// 레이어 목록에선 그룹 머리줄 아래에 모아 보여주고 접을 수 있어요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        readonly HashSet<string> collapsedGroups = new HashSet<string>();

        List<object> GroupDefs(bool make)
        {
            var root = ov.CurrentPreset.Root;
            var map = J.Obj(root, "layerGroups");
            if (map == null) { if (!make) return null; map = new Dictionary<string, object>(); root["layerGroups"] = map; }
            var list = J.Arr(map, Tab);
            if (list == null && make) { list = new List<object>(); map[Tab] = list; }
            return list;
        }

        string GroupName(string gid)
        {
            var defs = GroupDefs(false);
            if (defs != null) foreach (var d in defs) if (J.Str(d, "id") == gid) return J.Str(d, "name") ?? Loc.T("그룹");
            return null;
        }

        static string GroupOf(Dictionary<string, object> el)
        {
            string g = J.Str(el, "groupId");
            return string.IsNullOrEmpty(g) ? null : g;
        }

        /// <summary>같은 그룹 요소들 (enc). 그룹이 없거나 정의가 사라졌으면 null.</summary>
        List<int> GroupMembers(string gid)
        {
            if (gid == null || GroupName(gid) == null) return null;
            var res = new List<int>();
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr == null) continue;
                for (int i = 0; i < arr.Count; i++)
                {
                    var el = arr[i] as Dictionary<string, object>;
                    if (el != null && GroupOf(el) == gid && !J.Bool(el, "hidden", false)) res.Add(Enc(kind, i));
                }
            }
            return res;
        }

        /// <summary>캔버스 클릭: 그룹이면 그룹 전체 (누른 요소가 주 선택).</summary>
        void SelectWithGroup(int kind, int index)
        {
            SelectSingle(kind, index);
            var list = ElemList(kind);
            var el = list != null && index < list.Count ? list[index] as Dictionary<string, object> : null;
            var mem = GroupMembers(GroupOf(el));
            if (mem != null) mem.RemoveAll(LockedAt);
            if (mem == null || mem.Count < 2) return;
            foreach (var e in mem) sel.Add(e);
        }

        void SelectGroup(string gid, bool withLocked = false)
        {
            var mem = GroupMembers(gid);
            if (mem != null && !withLocked && mem.RemoveAll(LockedAt) > 0 && mem.Count == 0) Toast("잠긴 레이어예요");
            if (mem == null || mem.Count == 0) return;
            SelectSingle(KindOf(mem[0]), IndexOf(mem[0]));
            foreach (var e in mem) sel.Add(e);
        }

        /// <summary>고른 요소들을 새 그룹으로 묶어요.</summary>
        void GroupSelected()
        {
            var items = new List<Dictionary<string, object>>();
            foreach (var e in Selected()) { var el = ElAt(e); if (el != null) items.Add(el); }
            if (items.Count < 2) { Toast("두 개 이상 골라 주세요"); return; }
            var defs = GroupDefs(true);
            // 이름: 그룹 1, 그룹 2 … (안 쓰는 번호)
            var used = new HashSet<string>();
            foreach (var d in defs) used.Add(J.Str(d, "name") ?? "");
            int n = 1;
            string name;
            do { name = Loc.F("그룹 {0}", n++); } while (used.Contains(name));
            string id = "group-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            defs.Add(new Dictionary<string, object> { { "id", id }, { "name", name } });
            foreach (var el in items) el["groupId"] = id;
            // 그룹 요소끼리 붙어 있게 겹침 순서를 모아요 (맨 위 요소 자리로)
            var layers = Layers();
            int topPos = -1;
            for (int i = 0; i < layers.Count; i++) if (items.Contains(layers[i].El)) { topPos = i; break; }
            if (topPos >= 0)
            {
                var members = layers.FindAll(L => items.Contains(L.El));
                var rest = layers.FindAll(L => !items.Contains(L.El));
                int insertAt = 0;
                for (int i = 0; i < topPos; i++) if (!items.Contains(layers[i].El)) insertAt++;
                rest.InsertRange(insertAt, members);
                for (int k = 0; k < rest.Count; k++) rest[k].El["zIndex"] = (double)(rest.Count - 1 - k);
            }
            CleanupGroups();
            Changed(false);
            Toast(Loc.F("{0}(으)로 묶었어요", name));
        }

        /// <summary>고른 요소들의 그룹을 풀어요.</summary>
        void UngroupSelected()
        {
            var gids = new HashSet<string>();
            foreach (var e in Selected()) { var g = GroupOf(ElAt(e)); if (g != null) gids.Add(g); }
            if (gids.Count == 0) return;
            foreach (var g in gids) Ungroup(g, false);
            Changed(false);
            Toast("그룹을 풀었어요");
        }

        void Ungroup(string gid, bool commit)
        {
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr == null) continue;
                foreach (var o in arr) { var el = o as Dictionary<string, object>; if (el != null && GroupOf(el) == gid) el.Remove("groupId"); }
            }
            var defs = GroupDefs(false);
            if (defs != null) defs.RemoveAll(d => J.Str(d, "id") == gid);
            if (commit) Changed(false);
        }

        /// <summary>요소가 하나도 없는 그룹 정의는 지워요.</summary>
        void CleanupGroups()
        {
            var defs = GroupDefs(false);
            if (defs == null) return;
            var live = new HashSet<string>();
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr == null) continue;
                foreach (var o in arr) { var g = GroupOf(o as Dictionary<string, object>); if (g != null) live.Add(g); }
            }
            defs.RemoveAll(d => !live.Contains(J.Str(d, "id") ?? ""));
        }

        bool SelectionHasGroup()
        {
            foreach (var e in Selected()) if (GroupOf(ElAt(e)) != null) return true;
            return false;
        }

        /// <summary>
        /// 레이어 목록 줄: 그룹 요소는 그룹 머리줄(El == null, GroupId) 아래로 모아요.
        /// 그룹 자리는 그 그룹에서 가장 위에 있는 요소 자리.
        /// </summary>
        List<Layer> LayerRows(List<Layer> layers)
        {
            var defs = GroupDefs(false);
            if (defs == null || defs.Count == 0) return layers;
            var names = new Dictionary<string, string>();
            foreach (var d in defs) { string id = J.Str(d, "id"); if (id != null) names[id] = J.Str(d, "name") ?? Loc.T("그룹"); }
            var rows = new List<Layer>();
            var done = new HashSet<string>();
            foreach (var L in layers)
            {
                string g = GroupOf(L.El);
                if (g == null || !names.ContainsKey(g)) { rows.Add(L); continue; }
                if (done.Contains(g)) continue;
                done.Add(g);
                var members = layers.FindAll(x => GroupOf(x.El) == g);
                rows.Add(new Layer { Kind = -1, Index = -1, Name = names[g], GroupId = g, Hidden = members.TrueForAll(x => x.Hidden), Locked = members.TrueForAll(x => x.Locked) });
                if (collapsedGroups.Contains(g)) continue;
                foreach (var x in members) { x.GroupId = g; x.Indent = true; rows.Add(x); }
            }
            return rows;
        }

        /// <summary>그룹 머리줄 메뉴: 이름 바꾸기 / 그룹 풀기.</summary>
        void OpenGroupMenu(string gid, Rect anchor)
        {
            var opts = Opts("그룹 전체 선택", "sel", "맨 위로", "top", "맨 아래로", "bottom", "이름 바꾸기", "ren", "그룹 풀기", "ungroup");
            var gels = GroupEls(gid);
            bool groupLocked = gels.Count > 0 && gels.TrueForAll(IsLocked);
            opts.Insert(3, LockOpt(groupLocked));
            float h = (opts.Count * 28 + 8) * K;
            OpenDropdown(new Rect(anchor.x, anchor.yMax + 2, 160 * K, h), opts, v =>
            {
                if (v == "sel") SelectGroup(gid);
                else if (v == "top" || v == "bottom") { SelectGroup(gid, true); MoveToEdge(v == "top"); foreach (var x in SelectedEls()) if (IsLocked(x)) { selKind = -1; sel.Clear(); break; } }
                else if (v == "lock") SetLocked(GroupEls(gid), !groupLocked);
                else if (v == "ungroup") { Ungroup(gid, true); Toast("그룹을 풀었어요"); }
                else if (v == "ren")
                {
                    CommitEditIfAny();
                    editId = "grp:" + gid;
                    editBuf = GroupName(gid) ?? "";
                    editCommit = t =>
                    {
                        t = (t ?? "").Trim();
                        var defs = GroupDefs(false);
                        if (defs == null || t.Length == 0) return;
                        foreach (var d in defs) if (J.Str(d, "id") == gid) ((Dictionary<string, object>)d)["name"] = t;
                        Changed(false);
                    };
                    focusPending = true;
                }
            });
        }

        /// <summary>줄 순서(머리줄 포함)를 요소 순서로 펴요. 접힌 그룹은 그 자리에 요소들을 넣어요.</summary>
        List<Layer> FlattenRows(List<Layer> rows)
        {
            var all = Layers();
            var flat = new List<Layer>();
            foreach (var R in rows)
            {
                if (R.El != null) { flat.Add(R); continue; }
                if (R.GroupId != null && collapsedGroups.Contains(R.GroupId))
                    foreach (var x in all) if (GroupOf(x.El) == R.GroupId) flat.Add(x);
            }
            return flat;
        }
    }
}
