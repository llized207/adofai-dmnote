// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>탭 목록의 한 자리: 탭 하나, 또는 탭들이 든 그룹.</summary>
    public sealed class TabNode
    {
        public string Id, Name;
        public List<string> Tabs; // 그룹이면 안에 든 탭 id들, 탭이면 null
        public bool Group { get { return Tabs != null; } }
    }

    /// <summary>
    /// 탭 목록의 그룹과 순서 (이 모드 전용: tabTree = ["탭 id", {id, name, tabs:[탭 id…]}, …]).
    /// 그룹이 하나도 없으면 tabTree는 안 남기고, 순서는 늘 tabOrder에도 펼쳐서 적어요 (DM Note에서도 같은 순서).
    /// </summary>
    public static class TabTree
    {
        /// <summary>shown: 목록에 보일 탭들 (tabOrder 순). 그룹에 안 적힌 탭은 맨 아래로.</summary>
        public static List<TabNode> Read(Preset p, List<string> shown)
        {
            var list = new List<TabNode>(); var seen = new HashSet<string>(); var groups = new HashSet<string>();
            var tree = J.Arr(p.Root, "tabTree");
            if (tree != null)
                foreach (var o in tree)
                {
                    var s = o as string;
                    if (s != null) { if (shown.Contains(s) && seen.Add(s)) list.Add(new TabNode { Id = s }); continue; }
                    string id = J.Str(o, "id");
                    if (id == null || !groups.Add(id)) continue;
                    var g = new TabNode { Id = id, Name = J.Str(o, "name", id), Tabs = new List<string>() };
                    var tabs = J.Arr(o, "tabs");
                    if (tabs != null) foreach (var t in tabs) { var ts = t as string; if (ts != null && shown.Contains(ts) && seen.Add(ts)) g.Tabs.Add(ts); }
                    list.Add(g);
                }
            foreach (var s in shown) if (seen.Add(s)) list.Add(new TabNode { Id = s });
            return list;
        }

        /// <summary>위에서 아래로 펼친 탭 id들.</summary>
        public static List<string> Flat(List<TabNode> nodes)
        {
            var l = new List<string>();
            foreach (var n in nodes) if (n.Group) l.AddRange(n.Tabs); else l.Add(n.Id);
            return l;
        }

        public static void Write(Preset p, List<TabNode> nodes)
        {
            bool any = false; var tree = new List<object>();
            foreach (var n in nodes)
            {
                if (!n.Group) { tree.Add(n.Id); continue; }
                any = true; var tabs = new List<object>(); foreach (var t in n.Tabs) tabs.Add(t);
                tree.Add(new Dictionary<string, object> { { "id", n.Id }, { "name", n.Name }, { "tabs", tabs } });
            }
            if (any) p.Root["tabTree"] = tree; else p.Root.Remove("tabTree");
            p.SetTabOrder(Flat(nodes));
        }

        /// <summary>탭을 group(null = 그룹 밖)의 at번째 앞으로. 그대로면 false.</summary>
        public static bool MoveTab(List<TabNode> nodes, string id, string group, int at)
        {
            TabNode from = null, to = null; int i = nodes.FindIndex(n => !n.Group && n.Id == id);
            foreach (var n in nodes) if (n.Group) { if (i < 0 && from == null && n.Tabs.Contains(id)) { from = n; } if (n.Id == group) to = n; }
            if (from != null) i = from.Tabs.IndexOf(id);
            if (i < 0 || group != null && to == null) return false;
            at = Math.Max(0, Math.Min(at, to != null ? to.Tabs.Count : nodes.Count));
            if (from == to) { if (at == i || at == i + 1) return false; if (at > i) at--; }
            if (from != null) from.Tabs.RemoveAt(i); else if (to == null) nodes.RemoveAt(i);
            if (to != null) { to.Tabs.Insert(at, id); if (from == null) nodes.RemoveAt(i); }
            else nodes.Insert(at, new TabNode { Id = id });
            return true;
        }

        /// <summary>그룹을 통째로 at번째 앞으로.</summary>
        public static bool MoveGroup(List<TabNode> nodes, string id, int at)
        {
            int i = nodes.FindIndex(n => n.Group && n.Id == id);
            at = Math.Max(0, Math.Min(at, nodes.Count));
            if (i < 0 || at == i || at == i + 1) return false;
            var g = nodes[i]; nodes.RemoveAt(i); nodes.Insert(at > i ? at - 1 : at, g);
            return true;
        }

        /// <summary>그룹만 없애요. 안에 있던 탭들은 그 자리에 그대로 풀려요.</summary>
        public static bool Ungroup(List<TabNode> nodes, string id)
        {
            int i = nodes.FindIndex(n => n.Group && n.Id == id);
            if (i < 0) return false;
            var g = nodes[i]; nodes.RemoveAt(i);
            foreach (var t in g.Tabs) nodes.Insert(i++, new TabNode { Id = t });
            return true;
        }
    }
}
