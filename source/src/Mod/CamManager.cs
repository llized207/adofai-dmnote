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
    /// 캠 영상 (WebCamTexture). 장치마다 하나만 켜고 계속 재생해요.
    /// 게임 화면은 실시간, 편집 창은 초당 10장만 복사한 사본을 보여줘요 (렉 방지).
    /// </summary>
    public static class CamManager
    {
        sealed class Cam
        {
            public WebCamTexture Tex;
            public RenderTexture Snap;     // 편집 창용 사본
            public float NextSnap, StartedAt, FirstFrameAt = -1, CheckAt = -1, LastUpdate, LastRestart = -100;
            public bool GotFrame, Warned, Verified;
            public int Mode;               // 요청 방식 (검은 화면이면 다음 방식으로)
            public string Dev;
        }

        static readonly Dictionary<string, Cam> live = new Dictionary<string, Cam>();
        static string[] names;
        static float namesAt = -100;
        const float EditorFps = 10f;

        /// <summary>연결된 캠 이름 (5초마다 새로 읽어요).</summary>
        public static string[] DeviceNames()
        {
            if (names == null || Time.unscaledTime - namesAt > 5f)
            {
                namesAt = Time.unscaledTime;
                try
                {
                    var d = WebCamTexture.devices;
                    names = new string[d.Length];
                    for (int i = 0; i < d.Length; i++) names[i] = d[i].name;
                }
                catch (Exception) { names = new string[0]; }
            }
            return names;
        }

        static string Resolve(string device)
        {
            if (!string.IsNullOrEmpty(device)) return device;
            var n = DeviceNames();
            return n.Length > 0 ? n[0] : null;
        }

        static Cam Open(string dev)
        {
            Cam c;
            if (live.TryGetValue(dev, out c)) return c;
            c = new Cam { Dev = dev };
            Start(c, 0);
            live[dev] = c;
            return c;
        }

        // 캠마다 되는 형식이 달라서, 검은 화면만 오면 다음 방식으로 다시 켜요
        static readonly int[][] Modes = { new[] { 1280, 720, 60 }, new[] { 1280, 720, 30 }, new[] { 640, 480, 30 }, new[] { 0, 0, 0 } };

        static void Start(Cam c, int mode)
        {
            if (c.Tex != null) { try { c.Tex.Stop(); UnityEngine.Object.Destroy(c.Tex); } catch (Exception) { } }
            c.Mode = mode; c.StartedAt = Time.unscaledTime; c.FirstFrameAt = -1; c.GotFrame = false; c.Warned = false; c.Verified = false;
            try
            {
                var m = Modes[mode];
                c.Tex = m[0] > 0 ? new WebCamTexture(c.Dev, m[0], m[1], m[2]) : new WebCamTexture(c.Dev);
                c.Tex.hideFlags = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave; // 곡을 불러올 때 지워지지 않게
                c.Tex.Play();
                c.LastUpdate = Time.unscaledTime;
                Main.Log("캠 켬: " + c.Dev + " (방식 " + (mode + 1) + ", 재생 " + c.Tex.isPlaying + ")");
            }
            catch (Exception e) { Main.Log("캠을 켜지 못했어요: " + c.Dev + " " + e.Message); c.Tex = null; }
        }

        /// <summary>영상이 다 검은지 (몇 군데만 읽어요).</summary>
        static bool LooksBlack(WebCamTexture t, out string sample)
        {
            sample = "";
            try
            {
                int w = t.width, h = t.height, bright = 0;
                for (int yi = 1; yi <= 3; yi++)
                    for (int xi = 1; xi <= 3; xi++)
                    {
                        var p = t.GetPixel(w * xi / 4, h * yi / 4);
                        int v = Mathf.RoundToInt((p.r + p.g + p.b) / 3f * 255);
                        sample += v + " ";
                        if (v > 6) bright++;
                    }
                return bright == 0;
            }
            catch (Exception e) { sample = e.Message; return false; }
        }

        /// <summary>그리는 쪽: CamRef → 텍스처 (없으면 null). editor면 초당 10장 사본.</summary>
        public static Texture Get(CamRef r, bool editor)
        {
            if (r == null) return null;
            string dev = Resolve(r.Device);
            if (dev == null) return null;
            var c = Open(dev);
            var t = c.Tex;
            if (t == null) return null;
            if (t.width <= 16)
            {
                if (!c.Warned && Time.unscaledTime - c.StartedAt > 5f)
                {
                    c.Warned = true;
                    Main.Log("캠 영상이 5초 동안 안 와요: " + dev + " (재생 " + t.isPlaying + ") - 다른 프로그램이 쓰고 있을 수 있어요");
                }
                return null;
            }
            if (!c.GotFrame) { c.GotFrame = true; c.FirstFrameAt = Time.unscaledTime; Main.Log("캠 영상 받음: " + dev + " " + t.width + "x" + t.height); }
            if (!editor) return t;
            return c.Snap; // Tick에서 채워요
        }

        /// <summary>매 프레임 (Update): 편집 창이 열려 있으면 캠마다 0.1초에 한 번 사본을 떠요.</summary>
        public static void Tick(bool editorOpen)
        {
            if (live.Count == 0) return;
            float now = Time.unscaledTime;
            // 첫 장면 1.5초 뒤 한 번: 검은 화면이면 다른 방식으로 다시 켜기
            foreach (var c in live.Values)
            {
                if (c.Verified || c.Tex == null || !c.GotFrame || now - c.FirstFrameAt < 1.5f) continue;
                c.Verified = true;
                string sample;
                bool black = LooksBlack(c.Tex, out sample);
                Main.Log("캠 영상 확인: " + c.Dev + " 방식 " + (c.Mode + 1) + " 밝기 [" + sample.Trim() + "]" + (black ? " → 검은 화면" : ""));
                if (black && c.Mode + 1 < Modes.Length) { Start(c, c.Mode + 1); return; }
            }
            // 영상이 멈췄으면 다시 켜요 (곡을 불러오며 게임이 몇 초 멈추면 캠이 끊길 때가 있어요)
            foreach (var c in live.Values)
            {
                var t = c.Tex;
                if (t == null) continue;
                if (t.didUpdateThisFrame) { c.LastUpdate = now; continue; }
                if (!c.GotFrame || now - c.LastUpdate < 2f || now - c.LastRestart < 4f) continue;
                c.LastRestart = now;
                Main.Log("캠 영상이 멈췄어요, 다시 켜요: " + c.Dev + " (재생 " + t.isPlaying + ")");
                if (!t.isPlaying) { try { t.Play(); c.LastUpdate = now; } catch (Exception) { } }
                else { Start(c, c.Mode); c.LastRestart = now; return; }
            }
            if (!editorOpen) return;
            foreach (var c in live.Values)
            {
                var t = c.Tex;
                if (t == null || t.width <= 16) continue;
                if (c.Snap != null && now < c.NextSnap) continue;
                c.NextSnap = now + 1f / EditorFps;
                if (c.Snap == null || c.Snap.width != t.width || c.Snap.height != t.height)
                {
                    if (c.Snap != null) { c.Snap.Release(); UnityEngine.Object.Destroy(c.Snap); }
                    c.Snap = new RenderTexture(t.width, t.height, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
                    c.Snap.Create();
                }
                var prev = RenderTexture.active;
                Graphics.Blit(t, c.Snap);
                RenderTexture.active = prev;
            }
        }

        /// <summary>편집 창 자리 표시용: 이 캠의 상태 글.</summary>
        public static string Status(CamRef r)
        {
            if (DeviceNames().Length == 0) return "연결된 캠이 없어요";
            string dev = Resolve(r != null ? r.Device : null);
            if (dev == null) return "캠 없음";
            if (r != null && !string.IsNullOrEmpty(r.Device) && Array.IndexOf(DeviceNames(), r.Device) < 0) return "이 캠이 연결돼 있지 않아요";
            Cam c;
            if (live.TryGetValue(dev, out c) && c.Tex != null && c.Tex.width > 16) return "캠 준비 중…";
            if (c != null && Time.unscaledTime - c.StartedAt > 4f)
                return "영상이 안 와요\n다른 프로그램(OBS 등)이 이 캠을 쓰는 중이면\n그 프로그램을 끄거나 다른 캠을 골라 주세요";
            return "캠 켜는 중…";
        }

        /// <summary>장면이 바뀌면: 안 쓰는 캠은 꺼요.</summary>
        public static void Keep(IList<string> devices)
        {
            var want = new HashSet<string>();
            if (devices != null) foreach (var d in devices) { var r = Resolve(d); if (r != null) want.Add(r); }
            var drop = new List<string>();
            foreach (var kv in live) if (!want.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (var k in drop)
            {
                var c = live[k];
                live.Remove(k);
                try
                {
                    if (c.Tex != null) { c.Tex.Stop(); UnityEngine.Object.Destroy(c.Tex); }
                    if (c.Snap != null) { c.Snap.Release(); UnityEngine.Object.Destroy(c.Snap); }
                }
                catch (Exception) { }
                Main.Log("캠 끔: " + k);
            }
        }

        public static void StopAll() { Keep(null); }
    }
}
