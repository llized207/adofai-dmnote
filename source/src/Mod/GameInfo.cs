// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Reflection;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 게임 정보 칸에 넣을 값을 게임에서 읽어요. 게임 함수를 고치지 않고 읽기만 하고, 게임 DLL도 참조하지 않아요 (이름으로 찾아요).
    /// 못 찾은 값은 그 칸만 '-'로 남아요.
    /// </summary>
    static class GameInfo
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static bool ready;
        static MemberInfo trackers, percentAcc, percentXAcc, hits, counts;                 // scrMistakesManager, scrMarginTracker
        static MemberInfo ctrl, currFloor, playerOne, system, speed;                       // scrController → scrPlayer → PlanetarySystem
        static MemberInfo maker, floors, seqId, entryTime, nextFloor;                      // scrLevelMaker, scrFloor
        static MemberInfo conductor, bpm, song;                                            // scrConductor
        static int[] slot;       // 판정 칸 → 게임의 판정 번호
        static int[] perfects;   // '정확'으로 묶는 판정 번호들
        static int[] effect;     // 게임의 판정 번호 → 콤보에 주는 영향
        static readonly ComboCounter combo = new ComboCounter();
        static IList hitList; static readonly Func<int, int> hitEffect = i => { int m = Convert.ToInt32(hitList[i]); return m >= 0 && m < effect.Length ? effect[m] : -1; };
        static float nextSlow; static string logged;

        static MemberInfo Find(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.CanRead && p.GetIndexParameters().Length == 0) return p;
                var f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        static Type TypeOf(MemberInfo m) { return m == null ? null : m is FieldInfo ? ((FieldInfo)m).FieldType : ((PropertyInfo)m).PropertyType; }

        /// <summary>없거나 이미 사라진 Unity 오브젝트면 null.</summary>
        static object Get(MemberInfo m, object o, bool isStatic = false)
        {
            if (m == null || !isStatic && o == null) return null;
            object v = m is FieldInfo ? ((FieldInfo)m).GetValue(o) : ((PropertyInfo)m).GetValue(o, null);
            return v is UnityEngine.Object && (UnityEngine.Object)v == null ? null : v;
        }

        static void Resolve()
        {
            ready = true;
            Assembly game = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") { game = a; break; }
            if (game == null) return;
            trackers = Find(game.GetType("scrMistakesManager"), "marginTrackers");
            var tracker = game.GetType("scrMarginTracker");
            percentAcc = Find(tracker, "percentAcc"); percentXAcc = Find(tracker, "percentXAcc"); hits = Find(tracker, "hitMargins"); counts = Find(tracker, "hitMarginsCount");
            var c = game.GetType("scrController");
            ctrl = Find(c, "instance"); currFloor = Find(c, "currFloor"); playerOne = Find(c, "playerOne");
            system = Find(TypeOf(playerOne), "planetarySystem"); speed = Find(TypeOf(system), "speed");
            var lm = game.GetType("scrLevelMaker"); maker = Find(lm, "instance"); floors = Find(lm, "listFloors");
            var fl = game.GetType("scrFloor"); seqId = Find(fl, "seqID"); entryTime = Find(fl, "entryTime"); nextFloor = Find(fl, "nextfloor");
            var cd = game.GetType("scrConductor"); conductor = Find(cd, "instance"); bpm = Find(cd, "bpm"); song = Find(cd, "song");

            var margin = game.GetType("HitMargin");
            if (margin != null && margin.IsEnum)
            {
                // 판정 번호는 게임 버전마다 달라질 수 있어서 이름으로
                var names = Enum.GetNames(margin); var nums = new int[names.Length]; int max = 0;
                for (int i = 0; i < names.Length; i++) { nums[i] = Convert.ToInt32(Enum.Parse(margin, names[i])); max = Math.Max(max, nums[i]); }
                effect = new int[max + 1]; slot = new int[9]; var good = new System.Collections.Generic.List<int>();
                for (int i = 0; i < slot.Length; i++) { int at = Array.IndexOf(names, GameInfoText.Keys[GameInfoText.Judge0 + i].Substring(1)); slot[i] = at >= 0 ? nums[at] : -1; }
                for (int i = 0; i < names.Length; i++)
                {
                    if (nums[i] < 0) continue;
                    effect[nums[i]] = ComboCounter.Effect(names[i]);
                    if (effect[nums[i]] > 0) good.Add(nums[i]);
                }
                perfects = good.ToArray();
            }
            string miss = "";
            foreach (var kv in new[] { new { n = "정확도", ok = trackers != null && percentAcc != null && percentXAcc != null }, new { n = "진행도", ok = currFloor != null && floors != null && seqId != null }, new { n = "BPM", ok = bpm != null && speed != null && entryTime != null && nextFloor != null }, new { n = "콤보·판정", ok = hits != null && counts != null && effect != null } })
                if (!kv.ok) miss += (miss.Length > 0 ? ", " : "") + kv.n;
            Main.Log(miss.Length > 0 ? "게임 정보를 못 읽는 값: " + miss : "게임 정보 읽기 준비됨");
        }

        /// <summary>매 프레임 (게임 정보 칸이 있을 때만 불러요).</summary>
        public static void Tick(GameInfoText to)
        {
            if (!ready) Resolve();
            if (!GameState.IsPlaying()) { to.Clear(); combo.Reset(); nextSlow = 0; return; }
            try
            {
                var all = Get(trackers, null, true) as Array;
                object tr = all != null && all.Length > 0 ? all.GetValue(0) : null;
                if (tr != null)
                {
                    hitList = Get(hits, tr) as IList;
                    if (hitList != null && effect != null) { combo.Update(hitList, hitList.Count, hitEffect); to.Number(GameInfoText.Combo, combo.Value); }
                    var n = Get(counts, tr) as int[];
                    if (n != null && slot != null)
                        for (int i = 0; i < slot.Length; i++)
                        {
                            int sum = 0;
                            if (i == 4) { foreach (int p in perfects) if (p < n.Length) sum += n[p]; }
                            else if (slot[i] >= 0 && slot[i] < n.Length) sum = n[slot[i]];
                            to.Number(GameInfoText.Judge0 + i, sum);
                        }
                }
                // 나머지는 1초에 20번이면 충분해요
                if (Time.unscaledTime < nextSlow) return;
                nextSlow = Time.unscaledTime + 0.05f;
                if (tr != null)
                {
                    bool none = hitList != null && hitList.Count == 0;
                    object a = Get(percentAcc, tr), x = Get(percentXAcc, tr);
                    if (a is float) to.Percent(GameInfoText.Acc, none ? 1 : (float)a);
                    if (x is float) to.Percent(GameInfoText.XAcc, none ? 1 : (float)x);
                }
                object c = Get(ctrl, null, true), floor = Get(currFloor, c);
                var list = Get(floors, Get(maker, null, true)) as IList;
                object id = Get(seqId, floor);
                if (list != null && id is int) to.Percent(GameInfoText.Progress, GameInfoText.ProgressOf((int)id, list.Count));
                object cd = Get(conductor, null, true), b = Get(bpm, cd), sp = Get(speed, Get(system, Get(playerOne, c)));
                var src = Get(song, cd) as AudioSource; double pitch = src != null ? src.pitch : 1;
                if (b != null && sp != null)
                {
                    double tile = Convert.ToDouble(b) * pitch * Convert.ToDouble(sp), now = tile;
                    object next = Get(nextFloor, floor), t0 = Get(entryTime, floor), t1 = Get(entryTime, next);
                    if (t0 != null && t1 != null)
                    {
                        double dt = Convert.ToDouble(t1) - Convert.ToDouble(t0);
                        now = dt > 1e-4 ? 60 / dt * pitch : double.NaN; // 미드스핀처럼 시간이 안 지나는 타일은 앞의 값 그대로
                    }
                    to.Bpm(GameInfoText.TileBpm, tile); to.Bpm(GameInfoText.NowBpm, now);
                }
            }
            catch (Exception e)
            {
                if (logged != e.Message) { logged = e.Message; Main.Log("게임 정보를 읽지 못했어요: " + e.Message); }
            }
        }
    }
}
