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
            public string Path, Error, File;
            public Unpack Job;
            public bool Started, Paused;
            public int UsedFrame;
            public float Volume = -1, Speed = -1, RetryAt;
            public bool Loop, Ended, NoAudio;
            public CamRef Ref; public double Resume;
            public float Start, End, SeekUntil;
            public float Brightness = 1, Contrast = 1;
            public RenderTexture Rt; public long RtFrame = -1; public float RtB, RtC;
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
            string dir = TempDir;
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

        static string KeyOf(CamRef r) { return r.Key; }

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
                // 소리가 0이면 소리를 아예 안 풀어요 (CPU 아끼기). 소리를 켜면 다시 열어요
                v.NoAudio = v.Ref == null || v.Ref.Volume <= 0;
                p.audioOutputMode = v.NoAudio ? VideoAudioOutputMode.None : VideoAudioOutputMode.Direct;
                // 게임 속도(timeScale)·일시정지에 안 끌려가게. 유니티 버전에 따라 없을 수 있어서 이름으로 찾아요
                try
                {
                    var tm = typeof(VideoPlayer).GetProperty("timeUpdateMode");
                    if (tm != null) tm.SetValue(p, Enum.Parse(tm.PropertyType, "UnscaledGameTime"), null);
                }
                catch (Exception) { }
                p.errorReceived += (s, msg) => { v.Error = "이 영상은 재생할 수 없어요\nmp4 (H.264) 로 바꿔 보세요"; Main.Log("영상 오류: " + msg); };
                p.url = file;
                v.File = file;
                p.Prepare();
                Main.Log("영상 여는 중: " + file);
            }
            catch (Exception e) { Close(v); v.Error = "이 영상은 재생할 수 없어요\nmp4 (H.264) 로 바꿔 보세요"; v.RetryAt = float.MaxValue; Main.Log("영상을 열지 못했어요: " + e.Message); }
        }

        static void Close(Vid v)
        {
            try { if (v.P != null) v.P.Stop(); } catch (Exception) { }
            if (v.Go != null) UnityEngine.Object.Destroy(v.Go);
            FreeRt(v);
            v.Go = null; v.P = null; v.Started = false; v.Paused = false; v.Volume = -1; v.Speed = -1;
        }

        /// <summary>그리는 쪽: 지금 장면 텍스처 (아직이면 null).</summary>
        public static Texture Get(CamRef r)
        {
            if (string.IsNullOrEmpty(r.Path)) return null;
            string key = KeyOf(r);
            Vid v;
            if (!live.TryGetValue(key, out v)) { v = new Vid { Path = r.Path, Ref = r }; live[key] = v; Open(v); }
            v.UsedFrame = Time.frameCount;
            v.Ref = r;
            if (v.P == null)
            {
                if (Time.unscaledTime < v.RetryAt) return null; // 파일이 돌아왔는지 가끔 확인
                Open(v);
                return null;
            }
            var p = v.P;
            if (!p.isPrepared) return null;
            if (v.NoAudio && r.Volume > 0)
            {
                double at = p.time;
                Close(v);
                v.Resume = at; // 보던 자리부터 이어서
                Open(v);
                return null;
            }
            if (v.Speed != r.Speed) { v.Speed = r.Speed; p.playbackSpeed = r.Speed; }
            if (!v.NoAudio && v.Volume != r.Volume)
            {
                v.Volume = r.Volume;
                for (ushort i = 0; i < p.audioTrackCount; i++) { p.SetDirectAudioMute(i, r.Volume <= 0); p.SetDirectAudioVolume(i, r.Volume); }
            }
            if (!v.Started || v.Loop != r.Loop || v.Start != r.Start || v.End != r.End)
            {
                // 처음이거나 재생 구간·반복이 바뀌었으면 시작 지점부터
                bool jump = !v.Started ? r.Start > 0 : v.Start != r.Start || v.End != r.End || v.Ended;
                v.Loop = r.Loop; v.Start = r.Start; v.End = r.End;
                v.Started = true; v.Paused = false; v.Ended = false;
                p.isLooping = r.Loop && !Trimmed(v); // 구간이 있으면 Tick이 직접 되감아요
                v.SeekUntil = Time.unscaledTime + 0.4f;
                if (v.Resume > 0) { p.time = v.Resume; v.Resume = 0; }
                else if (jump) Seek(v);
                p.Play();
            }
            else if (v.Paused) { v.Paused = false; v.SeekUntil = Time.unscaledTime + 0.4f; p.Play(); }
            v.Brightness = r.Brightness; v.Contrast = r.Contrast;
            if (!Adjusted(v) || AdjustMat() == null) return v.Rt != null ? (Texture)v.Rt : p.texture; // 크기만 줄인 사본이 있으면 그걸
            return v.Rt; // 밝기·대비를 바꾼 사본 (Tick이 만들어요)
        }

        /// <summary>매 프레임 (Update): 한동안 안 그려진 영상은 멈춰요 (소리도).</summary>
        public static void Tick()
        {
            if (live.Count == 0) return;
            int f = Time.frameCount;
            foreach (var v in live.Values)
            {
                if (v.P == null || !v.Started) continue;
                if (!v.Paused && f - v.UsedFrame > 10 && v.P.isPlaying) { v.Paused = true; v.P.Pause(); }
                if (v.Paused || f - v.UsedFrame > 10) continue;
                if (Trimmed(v)) TickTrim(v);
                if (Adjusted(v) || Factor(v) < 1) Adjust(v); else if (v.Rt != null) FreeRt(v);
            }
        }

        // ── 재생 구간 ──
        static bool Trimmed(Vid v) { return v.Start > 0 || v.End > 0; }

        static double StartOf(Vid v) { double len = v.P.length; return len > 0 && v.Start >= len - 0.1 ? 0 : v.Start; }

        static void Seek(Vid v)
        {
            v.P.time = StartOf(v);
            v.SeekUntil = Time.unscaledTime + 0.4f; // 옮기는 동안엔 time이 옛 값이라 잠깐 기다려요
        }

        static void TickTrim(Vid v)
        {
            if (v.Ended || Time.unscaledTime < v.SeekUntil) return;
            var p = v.P;
            double start = StartOf(v), len = p.length;
            bool hasEnd = v.End > start + 0.05 && (len <= 0 || v.End < len);
            bool over = hasEnd ? p.time >= v.End || !p.isPlaying : !p.isPlaying;
            if (!over) return;
            if (v.Loop) { Seek(v); p.Play(); }
            else { v.Ended = true; if (p.isPlaying) p.Pause(); }
        }

        // ── 밝기·대비 ── (셰이더를 새로 넣을 수 없어서, 유니티 기본 색 셰이더로 곱하기·더하기를 겹쳐 계산해요)
        static Material adjMat; static bool adjTried;

        static bool Adjusted(Vid v) { return v.Brightness != 1 || v.Contrast != 1; }

        static Material AdjustMat()
        {
            if (adjTried) return adjMat;
            adjTried = true;
            var sh = Shader.Find("Hidden/Internal-Colored");
            if (sh == null) { Main.Log("영상 밝기 조절용 셰이더가 없어요"); return null; }
            adjMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            adjMat.SetInt("_Cull", 0); adjMat.SetInt("_ZWrite", 0); adjMat.SetInt("_ZTest", 8);
            return adjMat;
        }

        /// <summary>
        /// 원본을 얼마로 줄여 그릴지 (1 = 그대로). 보이는 크기보다 25% 넉넉하게, 1/8 단위로 정해서 흐려 보이지 않게 해요.
        /// 차이가 별로 없거나 편집 중이면 (확대해서 볼 수 있어서) 원본 그대로.
        /// </summary>
        static float Factor(Vid v)
        {
            var rf = v.Ref; var src = v.P != null ? v.P.texture : null;
            if (rf == null || src == null || rf.BoxW <= 0 || EditorWindow.IsOpen) return 1;
            float need = Mathf.Max(rf.BoxW / (src.width * Mathf.Max(0.05f, rf.CropW)), rf.BoxH / (src.height * Mathf.Max(0.05f, rf.CropH))) * 1.25f;
            float f = Mathf.Max(1, Mathf.Ceil(need * 8f)) / 8f;
            return f < 0.75f ? f : 1;
        }

        static void FreeRt(Vid v)
        {
            if (v.Rt != null) { v.Rt.Release(); UnityEngine.Object.Destroy(v.Rt); }
            v.Rt = null; v.RtFrame = -1;
        }

        /// <summary>지금 장면에 밝기·대비를 입힌 사본을 만들어요 (새 장면이 왔거나 값이 바뀌었을 때만).</summary>
        static void Adjust(Vid v)
        {
            var src = v.P.texture;
            if (src == null || (Adjusted(v) && AdjustMat() == null)) return;
            float m = v.Brightness * v.Contrast, add = 0.5f * (1 - v.Contrast);
            float k = Factor(v);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            // 값이 0~1 안에만 있으면 절반 크기 형식으로 충분해요
            var fmt = m <= 1 && add >= 0 ? RenderTextureFormat.ARGB32 : RenderTextureFormat.ARGBHalf;
            if (v.Rt != null && (v.Rt.width != w || v.Rt.height != h || v.Rt.format != fmt)) FreeRt(v);
            if (v.Rt == null)
                v.Rt = new RenderTexture(w, h, 0, fmt) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            long fr = v.P.frame;
            if (v.Rt.IsCreated() && fr == v.RtFrame && v.RtB == v.Brightness && v.RtC == v.Contrast) return;
            v.RtFrame = fr; v.RtB = v.Brightness; v.RtC = v.Contrast;
            var prev = RenderTexture.active;
            try
            {
                // 많이 줄일 땐 절반씩 여러 번 (한 번에 줄이면 자글자글해져요)
                Texture from = src; RenderTexture tmp = null;
                while (from.width >= w * 2 + 2 && from.height >= h * 2 + 2)
                {
                    var half = RenderTexture.GetTemporary(from.width / 2, from.height / 2, 0, RenderTextureFormat.ARGB32);
                    half.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(from, half);
                    if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
                    from = tmp = half;
                }
                Graphics.Blit(from, v.Rt);
                if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
                RenderTexture.active = v.Rt;
                // 결과 = 원본 × (밝기 × 대비) + 0.5 × (1 − 대비)
                if (m < 1) Pass(new Color(m, m, m, 1), 0, 3);            // Zero, SrcColor: 바탕 × 색
                else if (m > 1) Pass(new Color(m - 1, m - 1, m - 1, 0), 2, 1); // DstColor, One: 바탕 × 색 + 바탕
                if (add != 0) Pass(new Color(add, add, add, 0), 1, 1);   // One, One: 바탕 + 색 (음수도 돼요, half 형식)
            }
            finally { RenderTexture.active = prev; }
        }

        static void Pass(Color c, int src, int dst)
        {
            adjMat.SetInt("_SrcBlend", src); adjMat.SetInt("_DstBlend", dst);
            adjMat.SetVector("_Color", c); // (SetColor는 색 공간을 바꿔서 음수·배율이 틀어져요)
            GL.PushMatrix();
            GL.LoadOrtho();
            adjMat.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            GL.Vertex3(0, 0, 0); GL.Vertex3(0, 1, 0); GL.Vertex3(1, 1, 0); GL.Vertex3(1, 0, 0);
            GL.End();
            GL.PopMatrix();
        }

        public static string Status(CamRef r)
        {
            if (string.IsNullOrEmpty(r.Path)) return "영상 파일을 골라 주세요";
            Vid v;
            if (live.TryGetValue(KeyOf(r), out v) && v.Error != null) return v.Error;
            return "영상 여는 중…";
        }

        /// <summary>열린 영상 길이 (초). 아직 안 열렸으면 0.</summary>
        public static float Seconds(CamRef r)
        {
            Vid v;
            return r != null && live.TryGetValue(KeyOf(r), out v) && v.P != null && v.P.isPrepared ? (float)v.P.length : 0;
        }

        /// <summary>열린 영상의 원본 정보. 아직 안 열렸으면 false.</summary>
        public static bool Info(CamRef r, out int w, out int h, out long bytes, out double seconds, out string file)
        {
            w = h = 0; bytes = 0; seconds = 0; file = null;
            Vid v;
            if (r == null || !live.TryGetValue(KeyOf(r), out v) || v.P == null || !v.P.isPrepared) return false;
            var t = v.P.texture;
            if (t == null || t.width <= 16 || v.File == null) return false;
            w = t.width; h = t.height; seconds = v.P.length; file = v.File;
            try { bytes = new FileInfo(file).Length; } catch (Exception) { }
            return true;
        }

        public static string TempDir { get { return System.IO.Path.Combine(Application.temporaryCachePath, "KeyViewerVideo"); } }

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
