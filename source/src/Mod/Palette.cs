// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 색 고르기 팔레트: 최근 색, 고정한 색. 프리셋(키뷰어)과 상관없이 모드 폴더 palette.json에 저장해요.
    /// 단색은 CSS 색 글자, 그라데이션은 JSON 글자.
    /// </summary>
    public static class Palette
    {
        public const int Max = 7;
        public static readonly List<string> RecentSolid = new List<string>(), RecentGrad = new List<string>();
        public static readonly List<string> PinSolid = new List<string>(), PinGrad = new List<string>();
        public static int Tab; // 0 최근, 1 고정, 2 이 키뷰어
        static bool loaded;

        static string FilePath { get { return Path.Combine(Main.Mod.Path, "palette.json"); } }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (File.Exists(FilePath))
                {
                    var o = Json.Parse(File.ReadAllText(FilePath));
                    Fill(RecentSolid, J.Arr(o, "recentSolid"));
                    Fill(RecentGrad, J.Arr(o, "recentGradient"));
                    Fill(PinSolid, J.Arr(o, "pinnedSolid"));
                    Fill(PinGrad, J.Arr(o, "pinnedGradient"));
                    Tab = Math.Max(0, Math.Min(2, (int)J.Num(o, "tab", 0)));
                    return;
                }
            }
            catch (Exception e) { Main.Log("palette.json 읽기 실패: " + e.Message); }
            // 처음: 예전 설정(Settings.xml)에 있던 최근 색을 옮겨요
            var s = Main.Settings;
            if (s != null)
            {
                if (s.RecentSolid != null) foreach (var c in s.RecentSolid) if (!RecentSolid.Contains(c) && RecentSolid.Count < Max) RecentSolid.Add(c);
                if (s.RecentGrad != null) foreach (var c in s.RecentGrad) if (!RecentGrad.Contains(c) && RecentGrad.Count < Max) RecentGrad.Add(c);
            }
            Save();
        }

        static void Fill(List<string> into, List<object> from)
        {
            into.Clear();
            if (from == null) return;
            foreach (var o in from) { var s = o as string; if (!string.IsNullOrEmpty(s) && !into.Contains(s) && into.Count < Max) into.Add(s); }
        }

        public static void Save()
        {
            try
            {
                var o = new Dictionary<string, object>
                {
                    { "recentSolid", new List<object>(RecentSolid.ToArray()) },
                    { "recentGradient", new List<object>(RecentGrad.ToArray()) },
                    { "pinnedSolid", new List<object>(PinSolid.ToArray()) },
                    { "pinnedGradient", new List<object>(PinGrad.ToArray()) },
                    { "tab", (double)Tab },
                };
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Json.Write(o));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e) { Main.Log("palette.json 저장 실패: " + e.Message); }
        }

        public static void Remember(string entry, bool grad)
        {
            EnsureLoaded();
            var list = grad ? RecentGrad : RecentSolid;
            list.Remove(entry);
            list.Insert(0, entry);
            while (list.Count > Max) list.RemoveAt(list.Count - 1);
            Save();
        }

        public static bool IsPinned(string entry, bool grad) { EnsureLoaded(); return (grad ? PinGrad : PinSolid).Contains(entry); }

        /// <summary>고정/고정 해제. 꽉 찼으면 false.</summary>
        public static bool TogglePin(string entry, bool grad, out bool nowPinned)
        {
            EnsureLoaded();
            var list = grad ? PinGrad : PinSolid;
            if (list.Remove(entry)) { nowPinned = false; Save(); return true; }
            nowPinned = true;
            if (list.Count >= Max) return false;
            list.Add(entry);
            Save();
            return true;
        }

        // ── 이 키뷰어에 쓰인 색 (많이 쓴 순) ──
        /// <summary>고른 요소들(키·이미지 등)에 쓰인 색만 (많이 쓴 순).</summary>
        public static void CollectFrom(IEnumerable<Dictionary<string, object>> elems, List<string> solids, List<string> grads)
        {
            solids.Clear(); grads.Clear();
            var sc = new Dictionary<string, int>(); var gc = new Dictionary<string, int>();
            var order = new List<string>(); var gorder = new List<string>();
            foreach (var el in elems)
                if (el != null) Walk(null, el, sc, gc, order, gorder, 0, 1);
            order.Sort((a, b) => { int c = sc[b].CompareTo(sc[a]); return c != 0 ? c : order.IndexOf(a).CompareTo(order.IndexOf(b)); });
            gorder.Sort((a, b) => { int c = gc[b].CompareTo(gc[a]); return c != 0 ? c : gorder.IndexOf(a).CompareTo(gorder.IndexOf(b)); });
            for (int i = 0; i < order.Count && solids.Count < Max; i++) solids.Add(order[i]);
            for (int i = 0; i < gorder.Count && grads.Count < Max; i++) grads.Add(gorder[i]);
        }

        /// <summary>
        /// 지금 탭에서 쓴 색을 먼저 (다른 탭 색은 그 뒤). 같은 칸 안에서는 많이 쓴 순.
        /// </summary>
        public static void Collect(Dictionary<string, object> root, string tab, List<string> solids, List<string> grads)
        {
            solids.Clear(); grads.Clear();
            if (root == null) return;
            var sc = new Dictionary<string, int>(); var gc = new Dictionary<string, int>();
            var order = new List<string>(); var gorder = new List<string>();
            // 1) 지금 탭: 탭별 칸(keyPositions[탭] 등)만, 한 번에 큰 점수
            if (!string.IsNullOrEmpty(tab))
                foreach (var kv in root)
                {
                    if (kv.Key.StartsWith("embedded", StringComparison.Ordinal)) continue;
                    var d = kv.Value as Dictionary<string, object>;
                    object sub;
                    if (d != null && d.TryGetValue(tab, out sub)) Walk(kv.Key, sub, sc, gc, order, gorder, 0, 10000);
                }
            // 2) 나머지 (전체 설정·다른 탭)
            foreach (var kv in root)
            {
                if (kv.Key.StartsWith("embedded", StringComparison.Ordinal)) continue; // 큰 이미지 데이터
                Walk(kv.Key, kv.Value, sc, gc, order, gorder, 0, 1);
            }
            order.Sort((a, b) => { int c = sc[b].CompareTo(sc[a]); return c != 0 ? c : order.IndexOf(a).CompareTo(order.IndexOf(b)); });
            gorder.Sort((a, b) => { int c = gc[b].CompareTo(gc[a]); return c != 0 ? c : gorder.IndexOf(a).CompareTo(gorder.IndexOf(b)); });
            for (int i = 0; i < order.Count && solids.Count < Max; i++) solids.Add(order[i]);
            for (int i = 0; i < gorder.Count && grads.Count < Max; i++) grads.Add(gorder[i]);
        }

        static void Walk(string key, object v, Dictionary<string, int> sc, Dictionary<string, int> gc, List<string> order, List<string> gorder, int depth, int wgt)
        {
            if (depth > 12 || v == null) return;
            var s = v as string;
            if (s != null)
            {
                if (key != null && (key.EndsWith("Color", StringComparison.Ordinal) || key == "color") && s.Length <= 64)
                {
                    RGBA c;
                    if (!Css.TryParseColor(s, out c) || c.A <= 0) return;
                    string norm = EditorWindow.ColorString(c);
                    int n;
                    if (sc.TryGetValue(norm, out n)) sc[norm] = n + wgt; else { sc[norm] = wgt; order.Add(norm); }
                }
                return;
            }
            var d = v as Dictionary<string, object>;
            if (d != null)
            {
                if (key != null && key.EndsWith("Gradient", StringComparison.Ordinal))
                {
                    Gradient g = null;
                    try { g = Gradient.Parse(d); } catch (Exception) { }
                    if (g != null && g.Stops.Count >= 2)
                    {
                        string js = Json.Write(EditorWindow.GradToJson(g));
                        int n;
                        if (gc.TryGetValue(js, out n)) gc[js] = n + wgt; else { gc[js] = wgt; gorder.Add(js); }
                    }
                    return;
                }
                foreach (var kv in d) Walk(kv.Key, kv.Value, sc, gc, order, gorder, depth + 1, wgt);
                return;
            }
            var l = v as List<object>;
            if (l != null) foreach (var o in l) Walk(key, o, sc, gc, order, gorder, depth + 1, wgt);
        }
    }
}
