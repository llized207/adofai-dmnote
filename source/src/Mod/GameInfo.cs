// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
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
        static MemberInfo trackers, percentAcc, percentXAcc, maxXAcc, hits, counts;                 // scrMistakesManager, scrMarginTracker
        static MemberInfo ctrl, currFloor, playerOne, system, speed;                       // scrController → scrPlayer → PlanetarySystem
        static MemberInfo maker, floors, seqId, entryTime, nextFloor;                      // scrLevelMaker, scrFloor
        static MemberInfo conductor, bpm, song, songPos;                                          // scrConductor
        static MemberInfo auto, noFail, levelName, game, gameLevel, editor, editorLevel, songName, artistName, official, officialName; // 곡 제목·자동 플레이
        static int[] slot;       // 판정 칸 → 게임의 판정 번호
        static int[] perfects;   // '정확'으로 묶는 판정 번호들
        static int[] effect;     // 게임의 판정 번호 → 콤보에 주는 영향
        static readonly ComboCounter combo = new ComboCounter();
        static IList hitList; static readonly Func<int, int> hitEffect = i => { int m = Convert.ToInt32(hitList[i]); return m >= 0 && m < effect.Length ? effect[m] : -1; };
        static float nextSlow; static string logged;
        static int startTile = -1; static object startList; // 이번 판을 시작한 타일 (아직 한 번도 안 쳤을 때의 타일)
        static int fpsFrames; static float fpsSince = -1;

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
            Assembly asm = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") { asm = a; break; }
            if (asm == null) return;
            trackers = Find(asm.GetType("scrMistakesManager"), "marginTrackers");
            var tracker = asm.GetType("scrMarginTracker");
            percentAcc = Find(tracker, "percentAcc"); percentXAcc = Find(tracker, "percentXAcc"); maxXAcc = Find(tracker, "maxPossibleXAcc"); hits = Find(tracker, "hitMargins"); counts = Find(tracker, "hitMarginsCount");
            var c = asm.GetType("scrController");
            ctrl = Find(c, "instance"); currFloor = Find(c, "currFloor"); playerOne = Find(c, "playerOne");
            system = Find(TypeOf(playerOne), "planetarySystem"); speed = Find(TypeOf(system), "speed");
            var lm = asm.GetType("scrLevelMaker"); maker = Find(lm, "instance"); floors = Find(lm, "listFloors");
            var fl = asm.GetType("scrFloor"); seqId = Find(fl, "seqID"); entryTime = Find(fl, "entryTime"); nextFloor = Find(fl, "nextfloor");
            var cd = asm.GetType("scrConductor"); conductor = Find(cd, "instance"); bpm = Find(cd, "bpm"); song = Find(cd, "song"); noFail = Find(c, "noFail"); levelName = Find(c, "txtLevelName"); auto = Find(asm.GetType("RDC"), "auto");
            var gm = asm.GetType("scnGame"); game = Find(gm, "instance"); gameLevel = Find(gm, "levelData"); var ed = asm.GetType("scnEditor"); editor = Find(ed, "instance"); editorLevel = Find(ed, "levelData");
            songName = Find(TypeOf(gameLevel), "song"); artistName = Find(TypeOf(gameLevel), "artist"); var ab = asm.GetType("ADOBase"); official = Find(ab, "isOfficialLevel"); officialName = Find(ab, "currentLevel");
            songPos = Find(cd, "songposition_minusi");

            var margin = asm.GetType("HitMargin");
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

        static bool wasPlaying = true;

        // ── 곡 제목 ──
        static string rawSong, rawArtist, titleLog;
        static void Titles(GameInfoText to, object c)
        {
            object lv = Get(gameLevel, Get(game, null, true)) ?? Get(editorLevel, Get(editor, null, true));
            string s = Get(songName, lv) as string, a = Get(artistName, lv) as string;
            object of = Get(official, null, true);
            if (string.IsNullOrEmpty(s) || of is bool && (bool)of)
            {
                // 공식 맵은 화면에 뜨는 제목 글자에서
                object t = Get(levelName, c); if (textOf == null && t != null) textOf = Find(t.GetType(), "text");
                string shown = Get(textOf, t) as string; if (!string.IsNullOrEmpty(shown)) { s = shown; a = ""; }
            }
            if (s == rawSong && a == rawArtist && to.Text(GameInfoText.Title) != "-") return;
            rawSong = s; rawArtist = a; string s1 = GameInfoText.Plain(s), a1 = GameInfoText.Plain(a);
            to.Words(GameInfoText.Title, s1); to.Words(GameInfoText.Artist, a1); to.Words(GameInfoText.Song, a1.Length > 0 && s1.Length > 0 ? a1 + " - " + s1 : s1 + a1);
        }
        static MemberInfo textOf;

        // ── 시도 횟수·최고 기록 (records.json) ──
        static readonly MapRecords records = new MapRecords(); static bool recordsLoaded; static float nextSave; static IList tiles; static readonly object fileGate = new object();
        static readonly Func<string> mapKey = () =>
        {
            object of = Get(official, null, true); var list = tiles;
            return MapRecords.KeyOf(list.Count, i => { object t = Get(entryTime, list[i]); return t != null ? Convert.ToDouble(t) : 0; }, of is bool && (bool)of ? Get(officialName, null, true) as string : null);
        };
        static string RecordPath { get { return Path.Combine(Main.Mod.Path, "records.json"); } }

        static void LoadRecords()
        {
            if (recordsLoaded) return;
            recordsLoaded = true;
            try { if (File.Exists(RecordPath)) records.Load(Json.Parse(File.ReadAllText(RecordPath)) as Dictionary<string, object>); }
            catch (Exception e) { Main.Log("records.json 읽기 실패: " + e.Message); }
        }

        /// <summary>바뀐 게 있을 때만 써요. 파일 쓰기는 따로 (게임 화면이 잠깐 멈추지 않게). wait: 게임을 끄는 중이라 다 쓸 때까지.</summary>
        public static void SaveRecords(bool wait = false)
        {
            if (!records.Dirty) return;
            records.Dirty = false; nextSave = Time.unscaledTime + 30;
            string text = Json.Write(records.Save()), path = RecordPath;
            Action write = () =>
            {
                lock (fileGate)
                {
                    try { string tmp = path + ".tmp"; File.WriteAllText(tmp, text); if (File.Exists(path)) File.Delete(path); File.Move(tmp, path); }
                    catch (Exception e) { Main.Log("records.json 저장 실패: " + e.Message); }
                }
            };
            if (wait) write(); else ThreadPool.QueueUserWorkItem(_ => write());
        }

        /// <summary>0.5초마다 평균 FPS (플레이 중이 아니어도).</summary>
        static void CountFps(GameInfoText to)
        {
            float t = Time.unscaledTime;
            if (fpsSince < 0 || t < fpsSince) { fpsSince = t; fpsFrames = 0; return; }
            fpsFrames++;
            if (t - fpsSince < 0.5f) return;
            to.Number(GameInfoText.Fps, Mathf.RoundToInt(fpsFrames / (t - fpsSince)));
            fpsSince = t; fpsFrames = 0;
        }

        /// <summary>매 프레임 (게임 정보 칸이 있을 때만 불러요).</summary>
        public static void Tick(GameInfoText to)
        {
            if (!ready) Resolve();
            if (!GameState.IsPlaying())
            {
                to.Playing = false; SaveRecords();
                if (wasPlaying) { to.Clear(); combo.Reset(); nextSlow = 0; startTile = -1; startList = null; wasPlaying = false; fpsSince = -1; }
                CountFps(to); return;
            }
            wasPlaying = to.Playing = true; CountFps(to);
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
                if (tr != null)
                {
                    object m = Get(maxXAcc, tr);
                    if (m is float) to.Percent(GameInfoText.MaxXAcc, hitList != null && hitList.Count == 0 ? 1 : (float)m);
                }
                object c = Get(ctrl, null, true), floor = Get(currFloor, c);
                var list = Get(floors, Get(maker, null, true)) as IList;
                object id = Get(seqId, floor);
                if (list != null && id is int)
                {
                    int tile = (int)id; double at = GameInfoText.ProgressOf(tile, list.Count);
                    // 아직 안 쳤으면 지금 타일이 시작 타일. 기록 목록이 새것이면 새 판
                    if (startTile < 0 || !ReferenceEquals(startList, hitList) || hitList != null && hitList.Count == 0) { startTile = tile; startList = hitList; }
                    to.Percent(GameInfoText.Progress, at);
                    double start = GameInfoText.ProgressOf(startTile, list.Count);
                    to.StartAt(GameInfoText.Progress, start); to.FromTo(GameInfoText.Range, start, at);
                    if (hitList != null)
                    {
                        LoadRecords(); tiles = list;
                        object au = Get(auto, null, true), nf = Get(noFail, c);
                        records.Update(hitList, hitList.Count, start, at, au is bool && (bool)au, nf is bool && (bool)nf, mapKey);
                        to.Number(GameInfoText.Attempt, records.Session); to.Number(GameInfoText.Attempts, records.Attempts); to.FromTo(GameInfoText.Best, records.BestFrom, records.BestTo);
                        if (records.Dirty && Time.unscaledTime > nextSave) SaveRecords();
                    }
                    if (list.Count > 1)
                    {
                        object end = Get(entryTime, list[list.Count - 1]), from = Get(entryTime, floor), upTo = Get(entryTime, Get(nextFloor, floor)), pos = Get(songPos, Get(conductor, null, true));
                        // 노래 위치를 쓰되 지금 타일과 다음 타일 사이로만 (긴 타일에서도 흐르고, 죽거나 깨면 멈춰요)
                        if (end != null && from != null)
                        {
                            double now = Convert.ToDouble(from);
                            if (pos != null && upTo != null) now = Math.Max(now, Math.Min(Convert.ToDouble(pos), Convert.ToDouble(upTo)));
                            double whole = Convert.ToDouble(end); to.Time(GameInfoText.MapTime, now, whole);
                            object t0 = startTile > 0 && startTile < list.Count ? Get(entryTime, list[startTile]) : null; to.StartAt(GameInfoText.MapTime, t0 != null && whole > 0 ? Math.Max(0, Math.Min(1, Convert.ToDouble(t0) / whole)) : 0);
                        }
                    }
                }
                try { Titles(to, c); } catch (Exception e) { if (titleLog != e.Message) { titleLog = e.Message; Main.Log("곡 제목을 읽지 못했어요: " + e.Message); } }
                object cd = Get(conductor, null, true), b = Get(bpm, cd), sp = Get(speed, Get(system, Get(playerOne, c)));
                var src = Get(song, cd) as AudioSource; double pitch = src != null ? src.pitch : 1;
                if (src != null)
                {
                    var clip = src.clip;
                    to.Ratio(GameInfoText.Pitch, pitch);
                    to.Time(GameInfoText.MusicTime, clip != null ? src.time : 0, clip != null ? clip.length : 0);
                }
                if (b != null && sp != null)
                {
                    double tile = Convert.ToDouble(b) * pitch * Convert.ToDouble(sp), now = tile;
                    object next = Get(nextFloor, floor), t0 = Get(entryTime, floor), t1 = Get(entryTime, next);
                    if (t0 != null && t1 != null)
                    {
                        double dt = Convert.ToDouble(t1) - Convert.ToDouble(t0);
                        now = dt > 1e-4 ? 60 / dt * pitch : double.NaN; // 미드스핀처럼 시간이 안 지나는 타일은 앞의 값 그대로
                    }
                    to.Bpm(GameInfoText.TileBpm, tile); to.Bpm(GameInfoText.NowBpm, now); to.Bpm(GameInfoText.MapKps, now / 60);
                }
            }
            catch (Exception e)
            {
                if (logged != e.Message) { logged = e.Message; Main.Log("게임 정보를 읽지 못했어요: " + e.Message); }
            }
        }
    }
}
