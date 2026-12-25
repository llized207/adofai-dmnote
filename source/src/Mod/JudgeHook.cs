// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DMNoteKeyViewer.Core;
using HarmonyLib;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 판정 색: 얼불춤이 매긴 판정과 그 판정을 낸 키를 읽기만 해요 (판정·점수·게임 설정은 안 건드려요).
    /// 게임은 한 번에 눌린 키들을 개수만큼 줄(keyTimes)에 넣고 하나씩 꺼내 판정해서, 같은 순서로 키 이름을 쌓아 두면 짝이 맞아요.
    /// </summary>
    public static class JudgeHook
    {
        public struct Hit { public string[] Labels; public int Kind; public double At; } // Labels null = 가장 최근에 눌러서 아직 누르고 있는 키

        /// <summary>아직 화면에 안 옮긴 판정들.</summary>
        public static readonly List<Hit> Hits = new List<Hit>();
        public static string Status = "";

        static bool active, tried, keyed;
        static Harmony harmony;
        static FieldInfo times; static object timesOf; static List<double> timesList;
        static FieldInfo alive;
        static FieldInfo anyValue, asyncKey, asyncLabel;
        static MethodInfo labelToUnity;
        static int[] kinds = new int[0];

        /// <summary>매 프레임 (가벼움).</summary>
        public static void Sync(bool on)
        {
            if (on && !tried) Install();
            if (on == active) return;
            active = on;
            queues.Clear(); Hits.Clear(); inHold = false; pressed.Clear(); timesOf = null; timesList = null;
        }

        static HarmonyMethod M(string name) { return new HarmonyMethod(typeof(JudgeHook).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }

        static void Install()
        {
            tried = true;
            try
            {
                var margin = AccessTools.TypeByName("HitMargin");
                var tracker = AccessTools.TypeByName("scrMarginTracker") ?? AccessTools.TypeByName("scrMistakesManager");
                // AddHit은 아주 짧아서 부르는 곳에 합쳐질 수 있어요 (그러면 안 불려요) → 안쪽의 긴 함수를 봐요
                var add = tracker == null ? null : AccessTools.DeclaredMethod(tracker, "AddHitInternal") ?? AccessTools.DeclaredMethod(tracker, "AddHit");
                if (margin == null || add == null) { Status = "이 얼불춤 버전에선 판정을 못 읽어요"; Main.Log("판정 색: " + Status); return; }
                var names = Enum.GetNames(margin); var vals = Enum.GetValues(margin);
                int max = 0;
                foreach (var v in vals) max = Math.Max(max, Convert.ToInt32(v));
                kinds = new int[max + 1];
                for (int i = 0; i < kinds.Length; i++) kinds[i] = -1;
                for (int i = 0; i < names.Length; i++) { int v = Convert.ToInt32(vals.GetValue(i)); if (v >= 0) kinds[v] = Judge.KindOf(names[i]); }

                harmony = new Harmony(Main.Mod.Info.Id + ".judge");
                harmony.Patch(add, postfix: M("AddHitPostfix"));

                // 어느 키인지. 하나라도 못 찾으면 '가장 최근에 누른 키'로 봐요
                try
                {
                    var player = AccessTools.TypeByName("scrPlayer") ?? AccessTools.TypeByName("scrController");
                    var input = AccessTools.TypeByName("RDInput");
                    var any = AccessTools.TypeByName("AnyKeyCode"); var asy = AccessTools.TypeByName("AsyncKeyCode");
                    var state = input == null ? null : AccessTools.DeclaredMethod(input, "GetStateKeys");
                    var auto = player == null ? null : AccessTools.DeclaredMethod(player, "HitAutoFloors");
                    var hold = player == null ? null : AccessTools.DeclaredMethod(player, "UpdateHoldKeys");
                    if (state != null && auto != null && hold != null && any != null && AccessTools.DeclaredField(player, "keyTimes") != null)
                    {
                        times = AccessTools.DeclaredField(player, "keyTimes");
                        anyValue = AccessTools.DeclaredField(any, "value");
                        if (asy != null) { asyncKey = AccessTools.DeclaredField(asy, "key"); asyncLabel = AccessTools.DeclaredField(asy, "label"); }
                        var mapper = AccessTools.TypeByName("SkyHook.SkyHookKeyMapper");
                        labelToUnity = mapper == null ? null : AccessTools.DeclaredMethod(mapper, "SkyHookKeyToUnityKey");
                        harmony.Patch(state, postfix: M("StateKeysPostfix"));
                        harmony.Patch(auto, prefix: M("AutoPrefix"), postfix: M("AutoPostfix"));
                        harmony.Patch(hold, prefix: M("HoldPrefix"), postfix: M("HoldPostfix"));
                        keyed = anyValue != null;
                    }
                    var text = AccessTools.TypeByName("scrHitTextManager");
                    var show = text == null ? null : AccessTools.DeclaredMethod(text, "ShowHitText");
                    if (show != null) harmony.Patch(show, prefix: M("ShowTextPrefix"));
                    var die = player == null ? null : AccessTools.DeclaredMethod(player, "Die");
                    if (die != null && AccessTools.DeclaredField(player, "alive") != null)
                    {
                        alive = AccessTools.DeclaredField(player, "alive");
                        harmony.Patch(die, postfix: M("DiePostfix"));
                    }
                }
                catch (Exception e) { Main.Log("판정 색: 일부만 걸렸어요: " + e.Message); }
                Main.Log("판정 색 준비됨 (키 구분 " + (keyed ? "됨" : "안 됨: 최근에 누른 키로") + ")");
            }
            catch (Exception e) { Status = "판정을 못 읽었어요: " + e.Message; Main.Log("판정 색: " + e); }
        }

        // ── 게임의 키 → 키뷰어 키 이름 ──
        static readonly string[] None = new string[0];
        static readonly HashSet<string> tab = new HashSet<string>();
        static readonly Dictionary<KeyCode, List<string>> byCode = new Dictionary<KeyCode, List<string>>();
        static readonly Dictionary<long, string[]> known = new Dictionary<long, string[]>();

        /// <summary>키뷰어가 바뀌면: 지금 보이는 키 이름들.</summary>
        public static void SetLabels(IEnumerable<string> labels)
        {
            tab.Clear(); byCode.Clear(); known.Clear();
            foreach (var l in labels)
            {
                if (!tab.Add(l)) continue;
                KeyCode k; List<string> list;
                if (!KeyLimiter.ToUnity(l, out k)) continue;
                if (!byCode.TryGetValue(k, out list)) byCode[k] = list = new List<string>();
                list.Add(l);
            }
        }

        /// <summary>키뷰어에 없는 키면 빈 배열.</summary>
        static string[] LabelsOf(object value)
        {
            if (value == null) return null;
            bool unity = value is KeyCode;
            if (!unity && (asyncKey == null || asyncLabel == null || value.GetType() != asyncKey.DeclaringType)) return null;
            int native = unity ? 0 : Convert.ToInt32(asyncKey.GetValue(value));
            object lab = unity ? null : asyncLabel.GetValue(value);
            long id = unity ? (long)(int)(KeyCode)value : (1L << 48) | ((long)native << 32) | (uint)Convert.ToInt32(lab);
            string[] res;
            if (known.TryGetValue(id, out res)) return res;
            var l = new List<string>(); List<string> f;
            if (unity) { if (byCode.TryGetValue((KeyCode)value, out f)) l.AddRange(f); }
            else
            {
                try { if (labelToUnity != null && byCode.TryGetValue((KeyCode)labelToUnity.Invoke(null, new[] { lab }), out f)) l.AddRange(f); } catch (Exception) { }
                // 한/영·한자처럼 게임 목록에 없는 키는 윈도우 키 번호로
                if (l.Count == 0) foreach (var s in Plat.Mac ? (MacKeys.IndexOf(native) >= 0 ? MacKeys.All[MacKeys.IndexOf(native)].Labels : None) : KeyLabels.Build((uint)native, 0, 0)) { string u = s.ToUpperInvariant(); if (tab.Contains(u) && !l.Contains(u)) l.Add(u); }
            }
            return known[id] = l.Count > 0 ? l.ToArray() : None;
        }

        // ── 게임 함수에 붙는 것들 (모두 메인 스레드) ──
        static readonly List<object> pressed = new List<object>(); // 방금 게임이 센 '이번에 눌린 키'
        static readonly Dictionary<object, JudgeQueue> queues = new Dictionary<object, JudgeQueue>();
        static int before; static bool inHold; static int hits; static string[] cur;

        /// <summary>게임의 판정 대기 줄 (플레이어마다 하나, 안 바뀌어요).</summary>
        static List<double> Times(object player)
        {
            if (ReferenceEquals(player, timesOf) && timesList != null) return timesList;
            timesList = (List<double>)times.GetValue(player); timesOf = player;
            return timesList;
        }

        static JudgeQueue Of(object player)
        {
            JudgeQueue q;
            if (queues.TryGetValue(player, out q)) return q;
            if (queues.Count > 8) queues.Clear(); // 레벨을 다시 열면 플레이어도 새로 생겨요
            return queues[player] = new JudgeQueue();
        }

        static void Stop(Exception e) { active = false; Status = "판정을 못 읽었어요: " + e.Message; Main.Log("판정 색을 껐어요: " + e); }

        static void StateKeysPostfix(IList __0, object __1)
        {
            if (!active || Convert.ToInt32(__1) != 0) return; // 0 = 이번에 눌림
            pressed.Clear();
            try { for (int i = 0; i < __0.Count; i++) pressed.Add(anyValue.GetValue(__0[i])); } catch (Exception e) { Stop(e); }
        }

        static void AutoPrefix(object __instance) { if (active) before = Times(__instance).Count; }

        static void AutoPostfix(object __instance)
        {
            if (!active) return;
            int n = Times(__instance).Count - before;
            if (n <= 0) return;
            try
            {
                var q = Of(__instance);
                q.Fit(before);
                for (int i = 0; i < n; i++) q.Add(n == pressed.Count ? LabelsOf(pressed[i]) : null);
            }
            catch (Exception e) { Stop(e); }
        }

        static void HoldPrefix(object __instance)
        {
            inHold = false;
            if (!active) return;
            before = Times(__instance).Count;
            if (before == 0) return;
            var q = Of(__instance);
            q.Fit(before);
            cur = q.Peek(); hits = 0; inHold = true;
        }

        static void HoldPostfix(object __instance)
        {
            if (!inHold) return;
            inHold = false;
            if (hits > 0 || Times(__instance).Count != before) Of(__instance).Pop();
        }

        static void AddHitPostfix(object __0)
        {
            if (!active) return;
            int kind = Kind(__0);
            if (inHold)
            {
                if (hits++ == 0 && kind >= 0) Add(cur, kind); // 뒤따르는 미드스핀 판정은 빼고
            }
            else if (kind == Judge.Fail || !keyed && kind >= 0) Add(null, kind); // 놓침은 누른 키가 없어요
        }

        /// <summary>판정 목록에는 안 들어가고 글자로만 나오는 것 (동시에 누름·더 누름).</summary>
        static void ShowTextPrefix(object __0)
        {
            if (!active || !inHold) return;
            string n = __0.ToString();
            if (n != "Multipress" && n != "OverPress") return;
            hits++;
            Add(cur, Judge.Fail);
        }

        static void DiePostfix(object __instance)
        {
            if (!active) return;
            bool still = (bool)alive.GetValue(__instance);
            if (!still) Add(inHold ? cur : null, Judge.Fail);
        }

        static int Kind(object margin) { int v = Convert.ToInt32(margin); return v >= 0 && v < kinds.Length ? kinds[v] : -1; }

        static void Add(string[] labels, int kind)
        {
            if (labels != null && labels.Length == 0) return; // 키뷰어에 없는 키
            if (Hits.Count > 256) Hits.Clear();
            Hits.Add(new Hit { Labels = labels, Kind = kind, At = InputHook.Now });
        }
    }
}
