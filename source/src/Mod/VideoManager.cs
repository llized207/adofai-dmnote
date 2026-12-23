// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;
using UnityEngine.Video;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 영상 파일 요소 (VideoPlayer). 요소마다 재생기 하나. 화면에 안 그려지면 (숨기기·곡 불러오기 등) 저절로 멈추고,
    /// 다시 보이면 이어서 재생해요. 모양(라운딩·외곽선·그림자·자르기)은 캠과 같은 길로 그려요.
    /// </summary>
    public static class VideoManager
    {
        sealed class Vid
        {
            public GameObject Go;
            public VideoPlayer P;
            public string Path, Error;
            public Unpack Job;
            public bool Started, Paused;
            public int UsedFrame;
            public float Volume = -1, Speed = -1, RetryAt;
            public bool Loop;
        }

        sealed class Unpack { public volatile bool Done; public volatile string File; }

        static bool cleaned;

        static Unpack Extract(string reference)
        {
            var ov = Overlay.Instance;
            var res = ov != null && ov.CurrentPreset != null ? ov.CurrentPreset.ResolveVideo(reference) : null;
            if (res == null) return null;
            // 파일 이름은 글자·숫자만 (남이 준 프리셋이 엉뚱한 곳에 쓰지 못하게)
            var sb = new System.Text.StringBuilder();
            foreach (char c in res.Id) if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-') sb.Append(c);
            string ext = Array.IndexOf(new[] { "mp4", "webm", "mov", "m4v", "avi", "wmv" }, res.Extension) >= 0 ? res.Extension : "mp4";
            string dir = System.IO.Path.Combine(Application.temporaryCachePath, "KeyViewerVideo");
            var data = res.Data;
            string file = System.IO.Path.Combine(dir, sb + "-" + data.Length + "." + ext);
            var job = new Unpack();
            bool clean = !cleaned; cleaned = true;
            new System.Threading.Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    if (clean)
                        foreach (var f in Directory.GetFiles(dir)) // 한 달 넘게 안 쓴 것은 지워요
                            try { if (f != file && DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(30)) File.Delete(f); } catch (Exception) { }
                    if (File.Exists(file) && new FileInfo(file).Length == data.Length) { try { File.SetLastWriteTimeUtc(file, DateTime.UtcNow); } catch (Exception) { } }
                    else
                    {
                        string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        File.WriteAllBytes(tmp, data);
                        if (File.Exists(file)) File.Delete(file);
                        File.Move(tmp, file);
                    }
                    job.File = file;
                }
                catch (Exception e) { if (File.Exists(file)) job.File = file; Main.Log("영상을 임시 폴더에 풀지 못했어요: " + e.Message); }
                job.Done = true;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.Video" }.Start();
            return job;
        }

        static readonly Dictionary<string, Vid> live = new Dictionary<string, Vid>();
        static readonly List<string> drop = new List<string>();

        static string KeyOf(CamRef r) { return r.Id + "|" + r.Path; }

        /// <summary>저장된 경로에 없으면 프리셋 파일 옆·Presets 폴더에서 같은 이름을 찾아요 (프리셋을 옮겼을 때).</summary>
        public static string Find(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (File.Exists(path)) return path;
                string name = path.Substring(path.LastIndexOfAny(new[] { '/', '\\' }) + 1);
                var ov = Overlay.Instance;
                if (ov != null && !string.IsNullOrEmpty(ov.LoadedPath))
                {
                    string p = Path.Combine(Path.GetDirectoryName(ov.LoadedPath) ?? "", name);
                    if (File.Exists(p)) return p;
                }
                string q = Path.Combine(Main.PresetDir, name);
                return File.Exists(q) ? q : null;
            }
            catch (Exception) { return null; }
        }

        static void Open(Vid v)
        {
            v.Error = null;
            v.RetryAt = Time.unscaledTime + 3f;
            string file;
            if (v.Path.StartsWith(Preset.VideoPrefix, StringComparison.Ordinal))
            {
                // 프리셋 안 영상: 재생기는 파일만 읽어서 임시 폴더에 풀어 둬요 (다른 스레드에서)
                if (v.Job == null) { v.Job = Extract(v.Path); if (v.Job == null) { v.Error = "영상 파일을 찾을 수 없어요"; return; } }
                if (!v.Job.Done) { v.RetryAt = 0; return; }
                file = v.Job.File;
                v.Job = null;
            }
            else file = Find(v.Path);
            if (file == null) { v.Error = "영상 파일을 찾을 수 없어요"; return; }
            try
            {
                v.Go = new GameObject("DMNoteKeyViewer.Video") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(v.Go);
                var p = v.P = v.Go.AddComponent<VideoPlayer>();
                p.playOnAwake = false;
                p.waitForFirstFrame = true;
                p.skipOnDrop = true;
                p.source = VideoSource.Url;
                p.renderMode = VideoRenderMode.APIOnly;
                p.audioOutputMode = VideoAudioOutputMode.Direct;
                // 게임 속도(timeScale)·일시정지에 안 끌려가게. 유니티 버전에 따라 없을 수 있어서 이름으로 찾아요
                try
                {
                    var tm = typeof(VideoPlayer).GetProperty("timeUpdateMode");
                    if (tm != null) tm.SetValue(p, Enum.Parse(tm.PropertyType, "UnscaledGameTime"), null);
                }
                catch (Exception) { }
                p.errorReceived += (s, msg) => { v.Error = "이 영상은 재생할 수 없어요\nmp4 (H.264) 로 바꿔 보세요"; Main.Log("영상 오류: " + msg); };
                p.url = file;
                p.Prepare();
                Main.Log("영상 여는 중: " + file);
            }
            catch (Exception e) { Close(v); v.Error = "이 영상은 재생할 수 없어요\nmp4 (H.264) 로 바꿔 보세요"; v.RetryAt = float.MaxValue; Main.Log("영상을 열지 못했어요: " + e.Message); }
        }

        static void Close(Vid v)
        {
            try { if (v.P != null) v.P.Stop(); } catch (Exception) { }
            if (v.Go != null) UnityEngine.Object.Destroy(v.Go);
            v.Go = null; v.P = null; v.Started = false; v.Paused = false; v.Volume = -1; v.Speed = -1;
        }

        /// <summary>그리는 쪽: 지금 장면 텍스처 (아직이면 null).</summary>
        public static Texture Get(CamRef r)
        {
            if (string.IsNullOrEmpty(r.Path)) return null;
            string key = KeyOf(r);
            Vid v;
            if (!live.TryGetValue(key, out v)) { v = new Vid { Path = r.Path }; live[key] = v; Open(v); }
            v.UsedFrame = Time.frameCount;
            if (v.P == null)
            {
                if (Time.unscaledTime < v.RetryAt) return null; // 파일이 돌아왔는지 가끔 확인
                Open(v);
                return null;
            }
            var p = v.P;
            if (!p.isPrepared) return null;
            if (v.Speed != r.Speed) { v.Speed = r.Speed; p.playbackSpeed = r.Speed; }
            if (v.Volume != r.Volume)
            {
                v.Volume = r.Volume;
                for (ushort i = 0; i < p.audioTrackCount; i++) { p.SetDirectAudioMute(i, r.Volume <= 0); p.SetDirectAudioVolume(i, r.Volume); }
            }
            if (!v.Started) { v.Loop = r.Loop; p.isLooping = r.Loop; v.Started = true; v.Paused = false; p.Play(); }
            else if (v.Loop != r.Loop) { v.Loop = r.Loop; p.isLooping = r.Loop; if (r.Loop && !p.isPlaying) p.Play(); }
            else if (v.Paused) { v.Paused = false; p.Play(); }
            return p.texture;
        }

        /// <summary>매 프레임 (Update): 한동안 안 그려진 영상은 멈춰요 (소리도).</summary>
        public static void Tick()
        {
            if (live.Count == 0) return;
            int f = Time.frameCount;
            foreach (var v in live.Values)
                if (v.P != null && v.Started && !v.Paused && f - v.UsedFrame > 10 && v.P.isPlaying) { v.Paused = true; v.P.Pause(); }
        }

        public static string Status(CamRef r)
        {
            if (string.IsNullOrEmpty(r.Path)) return "영상 파일을 골라 주세요";
            Vid v;
            if (live.TryGetValue(KeyOf(r), out v) && v.Error != null) return v.Error;
            return "영상 여는 중…";
        }

        /// <summary>장면이 바뀌면: 안 쓰는 영상은 닫아요.</summary>
        public static void Keep(IList<CamRef> refs)
        {
            if (live.Count == 0) return;
            var want = new HashSet<string>();
            if (refs != null) foreach (var r in refs) want.Add(KeyOf(r));
            drop.Clear();
            foreach (var k in live.Keys) if (!want.Contains(k)) drop.Add(k);
            foreach (var k in drop) { Close(live[k]); live.Remove(k); }
        }
    }
}
