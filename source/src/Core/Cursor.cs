// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 8f753ed)의 커서 트래커 규칙
// (cursorTracker.ts, CursorTrackerFace.tsx, cursorTrackerMotion.ts)과 프리셋 elementTree 모양을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-21, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// DM Note 2.2 프리셋의 elementTree(탭별 노드 트리)에만 있는 커서 트래커를
    /// 이 모드가 다루기 쉬운 평평한 목록 cursorPositions[탭]으로 옮기고, 저장할 때 다시 트리에 써요.
    /// </summary>
    public static class CursorTree
    {
        public const string Kind = "cursorTracker";
        public const string Map = "cursorPositions";

        static readonly string[] ValueKeys = { "mode", "sensitivity", "returnMs", "aspect", "monitor", "trailMs", "dotSize", "dotColor", "trailColor", "trailWidth" };
        static readonly string[] SurfaceKeys = { "backgroundColor", "backgroundGradient", "activeBackgroundColor", "activeBackgroundGradient",
            "borderColor", "borderGradient", "activeBorderColor", "activeBorderGradient", "borderWidth", "borderRadius", "shadow", "activeShadow" };

        static void Walk(List<object> nodes, Action<Dictionary<string, object>, List<object>> f)
        {
            if (nodes == null) return;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i] as Dictionary<string, object>;
                if (n == null) continue;
                f(n, nodes);
                if (J.Str(n, "type") == "group") Walk(J.Arr(n, "children"), f);
            }
        }

        /// <summary>트리 → 평평한 목록 (트리가 이겨요). 트리 순서로 겹침 순서(zIndex)를 매겨요.</summary>
        public static void Import(Dictionary<string, object> root)
        {
            var tree = J.Obj(root, "elementTree");
            var map = J.Obj(root, Map);
            if (tree == null) { if (map != null) foreach (var k in new List<string>(map.Keys)) { var a = J.Arr(map, k); if (a != null) a.RemoveAll(o => J.Str(o, "treeId") != null); } return; }
            if (map == null) { map = new Dictionary<string, object>(); root[Map] = map; }
            foreach (var kv in tree)
            {
                string tab = kv.Key;
                var list = new List<object>();
                float lastZ = float.NaN; int after = 0;
                Walk(J.Arr(kv.Value, "nodes"), (n, parent) =>
                {
                    if (J.Str(n, "type") != "element") return;
                    string kind = J.Str(n, "kind") ?? "";
                    if (kind != Kind)
                    {
                        float z = StubZ(root, tab, J.Str(n, "id"));
                        if (!float.IsNaN(z)) { lastZ = z; after = 0; }
                        return;
                    }
                    after++;
                    var fr = J.Obj(n, "frame");
                    var e = new Dictionary<string, object>
                    {
                        { "id", J.Str(n, "id") }, { "treeId", J.Str(n, "id") },
                        { "dx", (double)J.Num(fr, "x", 0) }, { "dy", (double)J.Num(fr, "y", 0) },
                        { "width", (double)J.Num(fr, "width", 120) }, { "height", (double)J.Num(fr, "height", 120) },
                        { "rotation", (double)J.Num(fr, "rotation", 0) },
                        { "hidden", J.Bool(n, "hidden", false) },
                        { "zIndex", Math.Round((float.IsNaN(lastZ) ? -1.0 : lastZ) + after * 0.001, 4) },
                    };
                    if (J.Bool(n, "layerLocked", false)) e["layerLocked"] = true;
                    string nm = J.Str(n, "name");
                    if (!string.IsNullOrEmpty(nm)) e["layerName"] = nm;
                    var vals = J.Obj(n, "values");
                    if (vals != null) foreach (var k in ValueKeys) if (vals.ContainsKey(k) && vals[k] != null) e[k] = vals[k];
                    var surf = J.Obj(J.Obj(n, "bundles"), "surface");
                    if (surf != null) foreach (var k in SurfaceKeys) if (surf.ContainsKey(k) && surf[k] != null) e[k] = surf[k];
                    list.Add(e);
                });
                if (list.Count > 0) map[tab] = list;
                else map.Remove(tab);
            }
        }

        // 자리 표 "key#3" → 그 요소의 zIndex (키는 없으면 배열 순번)
        static float StubZ(Dictionary<string, object> root, string tab, string id)
        {
            if (string.IsNullOrEmpty(id)) return float.NaN;
            int h = id.IndexOf('#');
            if (h <= 0) return float.NaN;
            int idx;
            if (!int.TryParse(id.Substring(h + 1), out idx)) return float.NaN;
            string arr;
            switch (id.Substring(0, h))
            {
                case "key": arr = "keyPositions"; break;
                case "stat": arr = "statPositions"; break;
                case "graph": arr = "graphPositions"; break;
                case "knob": arr = "knobPositions"; break;
                case "sprite": arr = "spritePositions"; break;
                default: return float.NaN;
            }
            var list = J.Arr(J.Obj(root, arr), tab);
            if (list == null || idx < 0 || idx >= list.Count) return float.NaN;
            return J.Num(list[idx], "zIndex", arr == "keyPositions" ? idx : 0);
        }

        /// <summary>평평한 목록 → 트리 (저장 직전). DM Note에서 열어도 이 모드에서 고친 게 보여요.</summary>
        public static void Export(Dictionary<string, object> root)
        {
            var map = J.Obj(root, Map);
            var tree = J.Obj(root, "elementTree");
            if (map == null && tree == null) return;
            var tabs = new HashSet<string>();
            if (map != null) foreach (var k in map.Keys) tabs.Add(k);
            if (tree != null) foreach (var k in tree.Keys) tabs.Add(k);
            foreach (var tab in tabs)
            {
                var list = J.Arr(map, tab) ?? new List<object>();
                if (tree == null) { if (list.Count == 0) continue; tree = new Dictionary<string, object>(); root["elementTree"] = tree; }
                var scene = J.Obj(tree, tab);
                if (scene == null) { if (list.Count == 0) continue; scene = new Dictionary<string, object> { { "nodes", new List<object>() } }; tree[tab] = scene; }
                var nodes = J.Arr(scene, "nodes");
                if (nodes == null) { nodes = new List<object>(); scene["nodes"] = nodes; }
                var byId = new Dictionary<string, Dictionary<string, object>>();
                var keep = new HashSet<string>();
                Walk(nodes, (n, parent) => { if (J.Str(n, "type") == "element" && J.Str(n, "kind") == Kind && J.Str(n, "id") != null) byId[J.Str(n, "id")] = n; });
                foreach (var o in list)
                {
                    var e = o as Dictionary<string, object>;
                    if (e == null) continue;
                    string tid = J.Str(e, "treeId");
                    Dictionary<string, object> n;
                    if (tid != null && keep.Contains(tid)) tid = null; // 복제·붙여넣기: 새 노드
                    if (tid == null || !byId.TryGetValue(tid, out n))
                    {
                        string eid = J.Str(e, "id");
                        tid = tid ?? (eid != null && !byId.ContainsKey(eid) ? eid : Guid.NewGuid().ToString());
                        e["treeId"] = tid;
                        n = new Dictionary<string, object> { { "type", "element" }, { "id", tid }, { "kind", Kind } };
                        nodes.Add(n);
                        byId[tid] = n;
                    }
                    keep.Add(tid);
                    n["frame"] = new Dictionary<string, object>
                    {
                        { "x", (double)J.Num(e, "dx", 0) }, { "y", (double)J.Num(e, "dy", 0) },
                        { "width", (double)J.Num(e, "width", 120) }, { "height", (double)J.Num(e, "height", 120) },
                        { "rotation", (double)J.Num(e, "rotation", 0) },
                    };
                    n["hidden"] = J.Bool(e, "hidden", false);
                    if (J.Bool(e, "layerLocked", false)) n["layerLocked"] = true; else n.Remove("layerLocked");
                    string nm = J.Str(e, "layerName");
                    if (!string.IsNullOrEmpty(nm)) n["name"] = nm; else n.Remove("name");
                    var vals = J.Obj(n, "values") ?? new Dictionary<string, object>();
                    foreach (var k in ValueKeys) { if (e.ContainsKey(k)) vals[k] = e[k]; else vals.Remove(k); }
                    n["values"] = vals;
                    var bundles = J.Obj(n, "bundles") ?? new Dictionary<string, object>();
                    var surf = J.Obj(bundles, "surface") ?? new Dictionary<string, object>();
                    foreach (var k in SurfaceKeys) { if (e.ContainsKey(k)) surf[k] = e[k]; else surf.Remove(k); }
                    bundles["surface"] = surf;
                    n["bundles"] = bundles;
                    if (J.Obj(n, "input") == null) n["input"] = new Dictionary<string, object> { { "type", "pointer" } };
                }
                // 이 모드에서 지운 트래커는 트리에서도 빼요
                RemoveMissing(nodes, keep);
            }
        }

        static void RemoveMissing(List<object> nodes, HashSet<string> keep)
        {
            for (int i = nodes.Count - 1; i >= 0; i--)
            {
                var n = nodes[i] as Dictionary<string, object>;
                if (n == null) continue;
                if (J.Str(n, "type") == "group") { var ch = J.Arr(n, "children"); if (ch != null) RemoveMissing(ch, keep); continue; }
                if (J.Str(n, "kind") == Kind && !keep.Contains(J.Str(n, "id") ?? "")) nodes.RemoveAt(i);
            }
        }
    }

    /// <summary>커서 트래커 하나의 움직임과 그림 (패드 안 원래 px).</summary>
    public sealed class CursorState
    {
        public bool Motion;            // false = 화면 위치 (position)
        public float Sensitivity = 1, ReturnMs = 150, TrailMs = 250, DotSize = 10, TrailWidth = 3;
        public RGBA DotColor = RGBA.White, TrailColor = new RGBA(1, 1, 1, 0.5f);
        public bool LockAspect = true;

        struct Pt { public float X, Y; public double At; public bool Broken; }
        readonly List<Pt> trail = new List<Pt>();
        bool hasDot = true; float dotX, dotY, offX, offY; double lastAt;
        public float W, H;
        public readonly TriMesh Mesh = new TriMesh();

        public static CursorState Parse(Dictionary<string, object> raw, float w, float h)
        {
            var c = new CursorState();
            c.Motion = J.Str(raw, "mode", "position") == "motion";
            c.Sensitivity = Math.Max(0.1f, Math.Min(10f, J.Num(raw, "sensitivity", 1)));
            c.ReturnMs = Math.Max(0, Math.Min(2000, J.Num(raw, "returnMs", 150)));
            c.TrailMs = Math.Max(0, Math.Min(2000, J.Num(raw, "trailMs", 250)));
            c.DotSize = Math.Max(1, Math.Min(200, J.Num(raw, "dotSize", 10)));
            c.TrailWidth = Math.Max(0, Math.Min(50, J.Num(raw, "trailWidth", 3)));
            c.DotColor = Css.ParseOr(J.Str(raw, "dotColor"), RGBA.White);
            c.TrailColor = Css.ParseOr(J.Str(raw, "trailColor"), new RGBA(1, 1, 1, 0.5f));
            c.LockAspect = J.Str(raw, "aspect", "locked") != "free";
            c.W = w; c.H = h;
            c.dotX = w / 2; c.dotY = h / 2;
            return c;
        }

        void Prune(double at)
        {
            int from = 0;
            while (from < trail.Count && at - trail[from].At > TrailMs / 1000.0) from++;
            if (from > 0) trail.RemoveRange(0, from);
        }

        void Advance(double at)
        {
            Prune(at);
            if (!Motion) { lastAt = at; return; }
            double el = Math.Max(0, at - lastAt) * 1000.0;
            float f = ReturnMs <= 0 ? 0 : (float)Math.Exp(-3 * el / ReturnMs);
            offX *= f; offY *= f;
            if (Math.Abs(offX) < 0.05f && Math.Abs(offY) < 0.05f) { offX = 0; offY = 0; }
            dotX = W / 2 + offX; dotY = H / 2 + offY; hasDot = true;
            lastAt = at;
        }

        /// <summary>포인터 표본. dx·dy = 움직인 양(px), u·v = 모니터 안 비율 (밖이면 범위 밖 값).</summary>
        public void Sample(float dx, float dy, float u, float v, double at)
        {
            if (Motion)
            {
                Advance(at);
                if (dx == 0 && dy == 0) return;
                offX = Math.Max(-W / 2, Math.Min(W / 2, offX + dx * Sensitivity));
                offY = Math.Max(-H / 2, Math.Min(H / 2, offY + dy * Sensitivity));
                dotX = W / 2 + offX; dotY = H / 2 + offY;
                trail.Add(new Pt { X = dotX, Y = dotY, At = at });
                lastAt = at;
                return;
            }
            Prune(at);
            lastAt = at;
            if (u < 0 || u > 1 || v < 0 || v > 1) { hasDot = false; return; }
            float x = u * W, y = v * H;
            if (hasDot && Math.Abs(x - dotX) < 1e-3f && Math.Abs(y - dotY) < 1e-3f) return; // 안 움직임
            trail.Add(new Pt { X = x, Y = y, At = at, Broken = !hasDot });
            dotX = x; dotY = y; hasDot = true;
        }

        public void Tick(double at) { Advance(at); }

        /// <summary>그리기 (preview = 편집 화면 미리보기: 가운데 점과 짧은 궤적).</summary>
        float lbx, lby; bool lbDot; int lbMode = -1; float lbW = -1, lbH = -1; bool hadTrail = true;

        public void Build(float w, float h, double at, bool preview)
        {
            // 점이 그대로고 궤적도 없으면 다시 만들지 않아요
            int mode = preview ? 1 : 0;
            bool trailNow = !preview && trail.Count > 1;
            if (mode == lbMode && w == lbW && h == lbH && !trailNow && !hadTrail && (preview || (hasDot == lbDot && dotX == lbx && dotY == lby))) return;
            lbMode = mode; lbW = w; lbH = h; lbDot = hasDot; lbx = dotX; lby = dotY; hadTrail = trailNow;
            var m = Mesh;
            m.Clear();
            m.ClipW = w; m.ClipH = h;
            if (preview)
            {
                float cx = w / 2, cy = h / 2, reach = Math.Min(w, h) / 4;
                Pt prev = default(Pt);
                for (int s = 0; s < 4; s++)
                {
                    var p = new Pt { X = cx - reach + reach * s / 3f, Y = cy + reach / 2 * (float)Math.Sin(s), At = (-150 + s * 50) / 1000.0 };
                    if (s > 0) Seg(m, prev, p, 0);
                    prev = p;
                }
                Disc(m, cx, cy, DotSize / 2, DotColor);
                return;
            }
            if (TrailWidth > 0 && TrailMs > 0)
                for (int i = 1; i < trail.Count; i++)
                {
                    if (trail[i].Broken) continue;
                    Seg(m, trail[i - 1], trail[i], at);
                }
            if (hasDot) Disc(m, dotX, dotY, DotSize / 2, DotColor);
        }

        void Seg(TriMesh m, Pt a, Pt b, double at)
        {
            float alpha = (float)Math.Max(0, 1 - (at - b.At) * 1000.0 / TrailMs);
            if (alpha <= 0) return;
            var c = TrailColor.WithAlpha(TrailColor.A * alpha);
            float hw = TrailWidth / 2;
            float dx = b.X - a.X, dy = b.Y - a.Y, l = (float)Math.Sqrt(dx * dx + dy * dy);
            if (l > 1e-4f)
            {
                float nx = -dy / l * hw, ny = dx / l * hw;
                m.Quad(a.X + nx, a.Y + ny, c, b.X + nx, b.Y + ny, c, b.X - nx, b.Y - ny, c, a.X - nx, a.Y - ny, c);
            }
            // 둥근 끝 (lineCap round)
            Disc(m, a.X, a.Y, hw, c);
            Disc(m, b.X, b.Y, hw, c);
        }

        static void Disc(TriMesh m, float cx, float cy, float r, RGBA c)
        {
            if (r <= 0) return;
            int n = r < 3 ? 10 : r < 10 ? 16 : 28;
            float px = cx + r, py = cy;
            for (int i = 1; i <= n; i++)
            {
                double a = i * 2 * Math.PI / n;
                float x = cx + r * (float)Math.Cos(a), y = cy + r * (float)Math.Sin(a);
                m.Tri(cx, cy, c, px, py, c, x, y, c);
                px = x; py = y;
            }
        }
    }
}
