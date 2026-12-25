// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 모니터 화면 요소. 모니터마다 하나만 가져와서(ScreenGrab) 여러 요소가 같이 써요. 모양은 캠과 같은 길로 그려요.
    /// 화면에 안 그려지면 가져오기도 저절로 쉬고, 오래 안 쓰면 정리해요.
    /// </summary>
    public static class MonitorManager
    {
        sealed class Src
        {
            public ScreenGrab Grab; public Texture2D Tex; public int Serial;
            public float NeedW, NeedH; public int NeedFps;   // 이번 프레임에 그린 것 중 가장 큰 크기 (모니터 전체 기준 px)
            public float UsedAt; public ScreenGrab.Phase Said;
        }

        static readonly Dictionary<string, Src> live = new Dictionary<string, Src>();
        static readonly List<string> drop = new List<string>();

        // ── 이 컴퓨터에서 고른 모니터만 ── 남이 준 프리셋을 열었다고 내 화면이 저절로 나오면 안 돼서, 고른 컴퓨터를 적어 둬요
        static string code;

        /// <summary>이 컴퓨터 표시 (아무 뜻 없는 글자). 요소에 같이 저장해요.</summary>
        public static string Code
        {
            get
            {
                if (code != null) return code;
                var st = Main.Settings;
                if (string.IsNullOrEmpty(st.ScreenSalt)) { st.ScreenSalt = Guid.NewGuid().ToString("N"); Main.SaveSettings(); }
                string pc = "";
                try { pc = Environment.MachineName + "\\" + Environment.UserName; } catch (Exception) { }
                ulong h = 14695981039346656037UL; // FNV-1a
                foreach (char c in st.ScreenSalt + "|" + pc) { h ^= c; h *= 1099511628211UL; }
                return code = h.ToString("x16");
            }
        }

        public static bool Allowed(CamRef r) { return r != null && !string.IsNullOrEmpty(r.Owner) && r.Owner == Code; }

        // ── 모니터 목록 ── (3초마다 새로 읽어요)
        static List<MonitorInfo> list; static string game; static float listAt = -100;

        static void Refresh()
        {
            if (list != null && Time.unscaledTime - listAt < 3f) return;
            listAt = Time.unscaledTime;
            try { list = Monitors.List(); } catch (Exception e) { if (list == null) Main.Log("모니터 목록을 읽지 못했어요: " + e.Message); list = new List<MonitorInfo>(); }
            try { game = Monitors.OfGame() ?? game; } catch (Exception) { }
        }

        public static List<MonitorInfo> List() { Refresh(); return list; }

        /// <summary>게임 창이 있는 모니터. 모르면 null.</summary>
        public static MonitorInfo Game { get { Refresh(); return list.Find(m => m.Device == game); } }

        public static MonitorInfo Of(CamRef r) { return r == null ? null : Monitors.Pick(List(), r.Monitor, r.MonitorId); }

        /// <summary>그리는 쪽: 지금 화면 텍스처 (아직이면 null). zoom: 게임 화면에서의 크기보다 몇 배로 보여주는지 (편집 창 확대).</summary>
        public static Texture Get(CamRef r, float zoom)
        {
            if (!Allowed(r) || r.Monitor.Length == 0) return null;
            float w = 960, h = 540;
            if (r.BoxW > 0) { w = r.BoxW * zoom / Mathf.Max(0.05f, r.CropW); h = r.BoxH * zoom / Mathf.Max(0.05f, r.CropH); }
            Src s;
            if (!live.TryGetValue(r.Key, out s))
            {
                s = new Src { Grab = new ScreenGrab(r.Monitor, r.MonitorId, r.Cursor) };
                live[r.Key] = s;
                s.Grab.Want(w, h, r.Fps);
                s.Grab.Start();
                Main.Log("모니터 화면 켬: " + r.Monitor);
            }
            s.NeedW = Mathf.Max(s.NeedW, w); s.NeedH = Mathf.Max(s.NeedH, h); s.NeedFps = Mathf.Max(s.NeedFps, r.Fps);
            s.UsedAt = Time.unscaledTime;
            return s.Grab.State == ScreenGrab.Phase.Running ? s.Tex : null; // 모니터를 뽑으면 멈춘 화면 대신 안 보이게
        }

        /// <summary>매 프레임 (Update): 새로 온 장면을 텍스처로.</summary>
        public static void Tick()
        {
            if (live.Count == 0) return;
            foreach (var kv in live)
            {
                var s = kv.Value; var g = s.Grab;
                var st = g.State;
                if (st != s.Said)
                {
                    s.Said = st;
                    if (st == ScreenGrab.Phase.Running) Main.Log("모니터 화면 받음: " + g.Device + " " + g.W + "x" + g.H + " (한 장 " + g.CostMs.ToString("0.0") + "ms)");
                    else if (st == ScreenGrab.Phase.Missing) Main.Log("모니터가 없어요: " + g.Device);
                    else if (st == ScreenGrab.Phase.Failed) Main.Log("모니터 화면을 가져오지 못했어요: " + g.Device + " " + g.Error);
                }
                if (s.NeedFps > 0)
                {
                    g.Want(s.NeedW, s.NeedH, s.NeedFps);
                    s.NeedW = s.NeedH = 0; s.NeedFps = 0;
                    if (g.Serial != s.Serial) Upload(s);
                }
                else if (Time.unscaledTime - s.UsedAt > 15f) drop.Add(kv.Key);
            }
            if (drop.Count == 0) return;
            foreach (var k in drop) { Close(live[k]); live.Remove(k); Main.Log("모니터 화면 끔: " + k); }
            drop.Clear();
        }

        static void Upload(Src s)
        {
            var g = s.Grab;
            lock (g.Gate)
            {
                if (g.Front == null) return;
                if (s.Tex == null || s.Tex.width != g.W || s.Tex.height != g.H)
                {
                    if (s.Tex != null) UnityEngine.Object.Destroy(s.Tex);
                    s.Tex = new Texture2D(g.W, g.H, TextureFormat.BGRA32, false)
                    {
                        hideFlags = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave, // 곡을 불러올 때 지워지지 않게
                        wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    };
                }
                s.Tex.LoadRawTextureData(g.Front);
                s.Serial = g.Serial;
            }
            s.Tex.Apply(false, false);
        }

        static void Close(Src s)
        {
            s.Grab.Dispose();
            if (s.Tex != null) UnityEngine.Object.Destroy(s.Tex);
            s.Tex = null;
        }

        public static void StopAll()
        {
            foreach (var s in live.Values) Close(s);
            live.Clear();
        }

        public static string Status(CamRef r)
        {
            if (!Allowed(r)) return "이 컴퓨터에서 고른 모니터가 아니에요\n오른쪽에서 모니터를 골라 주세요";
            Src s;
            if (live.TryGetValue(r.Key, out s))
            {
                if (s.Grab.State == ScreenGrab.Phase.Missing) return "이 모니터가 연결돼 있지 않아요";
                if (s.Grab.State == ScreenGrab.Phase.Failed) return s.Grab.Error == ScreenGrab.NeedAccess ? ScreenGrab.NeedAccess : "모니터 화면을 가져오지 못했어요";
            }
            return "모니터 화면 가져오는 중…";
        }
    }
}
