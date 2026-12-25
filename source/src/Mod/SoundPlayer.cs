// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 키 소리 (DM Note soundEnabled / soundPath / soundVolume).
    /// wav는 바로 읽고, mp3·ogg는 캐시 파일로 써서 UnityWebRequest로 불러와요.
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        public static SoundPlayer Instance;
        AudioSource[] voices;
        int nextVoice;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> loading = new HashSet<string>();
        readonly HashSet<string> failed = new HashSet<string>();

        void Awake()
        {
            Instance = this;
            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0;
                a.bypassEffects = true;
                a.bypassListenerEffects = true;
                a.ignoreListenerPause = true;
                a.ignoreListenerVolume = false;
                voices[i] = a;
            }
        }

        void OnDestroy()
        {
            foreach (var c in clips.Values) if (c != null) Destroy(c);
            clips.Clear();
            if (Instance == this) Instance = null;
        }

        /// <summary>프리셋을 바꿨을 때.</summary>
        public void Clear()
        {
            foreach (var c in clips.Values) if (c != null) Destroy(c);
            clips.Clear();
            failed.Clear();
        }

        /// <summary>키를 눌렀을 때 (메인 스레드).</summary>
        public void OnKey(Preset preset, KeyElement k, int serial)
        {
            if (k == null || k.Raw == null || !J.Bool(k.Raw, "soundEnabled", false)) return;
            string path = J.Str(k.Raw, "soundPath");
            if (serial != lastSerial) { lastSerial = serial; played.Clear(); }
            if (path != null && !played.Add(path)) return; // 한 번 누른 것에 같은 소리가 겹쳐서 커지지 않게
            Play(preset, path, J.Num(k.Raw, "soundVolume", 100) / 100f);
        }
        int lastSerial = -1; readonly HashSet<string> played = new HashSet<string>();

        public void Play(Preset preset, string reference, float volume)
        {
            if (preset == null || string.IsNullOrEmpty(reference)) return;
            var clip = Clip(preset, reference);
            if (clip == null) return;
            var v = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            v.Stop();
            v.clip = clip;
            v.volume = Mathf.Clamp01(volume);
            v.Play();
        }

        /// <summary>미리 불러 두기 (편집 화면에서 고른 직후 등).</summary>
        public AudioClip Clip(Preset preset, string reference)
        {
            AudioClip c;
            if (clips.TryGetValue(reference, out c)) return c;
            if (loading.Contains(reference) || failed.Contains(reference)) return null;
            var res = preset.ResolveSound(reference);
            if (res == null || res.Data == null) { failed.Add(reference); return null; }
            if (res.Extension == "wav" || IsWav(res.Data))
            {
                c = Wav(res.Data, res.Id);
                if (c == null) { failed.Add(reference); Main.Log("소리 파일을 읽지 못했어요: " + res.Id); return null; }
                clips[reference] = c;
                return c;
            }
            loading.Add(reference);
            StartCoroutine(LoadOther(reference, res));
            return null;
        }

        IEnumerator LoadOther(string reference, EmbeddedResource res)
        {
            AudioType type = res.Extension == "mp3" ? AudioType.MPEG : res.Extension == "ogg" ? AudioType.OGGVORBIS : AudioType.UNKNOWN;
            string dir = Path.Combine(Main.Mod.Path, "SoundCache");
            string path = Path.Combine(dir, Safe(res.Id) + "_" + res.Data.Length + "." + res.Extension);
            bool ok = true;
            try { Directory.CreateDirectory(dir); if (!File.Exists(path)) File.WriteAllBytes(path, res.Data); }
            catch (Exception e) { Main.Log("소리 캐시를 못 썼어요: " + e.Message); ok = false; }
            if (ok)
            {
                var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + path.Replace('\\', '/'), type);
                yield return req.SendWebRequest();
                AudioClip clip = null;
                try { if (req.result == UnityWebRequest.Result.Success) clip = DownloadHandlerAudioClip.GetContent(req); }
                catch (Exception e) { Main.Log("소리를 읽지 못했어요: " + e.Message); }
                req.Dispose();
                if (clip != null) clips[reference] = clip; else failed.Add(reference);
            }
            else failed.Add(reference);
            loading.Remove(reference);
        }

        static bool IsWav(byte[] d) { return d.Length > 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'A'; }

        /// <summary>WAV (PCM 8/16/24/32, float 32) → AudioClip.</summary>
        static AudioClip Wav(byte[] d, string name)
        {
            try
            {
                int pos = 12, channels = 0, rate = 0, bits = 0, fmt = 0;
                while (pos + 8 <= d.Length)
                {
                    string id = System.Text.Encoding.ASCII.GetString(d, pos, 4);
                    int size = BitConverter.ToInt32(d, pos + 4);
                    int body = pos + 8;
                    if (id == "fmt ")
                    {
                        fmt = BitConverter.ToUInt16(d, body);
                        channels = BitConverter.ToUInt16(d, body + 2);
                        rate = BitConverter.ToInt32(d, body + 4);
                        bits = BitConverter.ToUInt16(d, body + 14);
                        if (fmt == 0xFFFE && size >= 26) fmt = BitConverter.ToUInt16(d, body + 24);
                    }
                    else if (id == "data" && channels > 0)
                    {
                        size = Math.Min(size, d.Length - body);
                        int bps = bits / 8;
                        int n = size / bps;
                        var data = new float[n];
                        for (int i = 0; i < n; i++)
                        {
                            int o = body + i * bps;
                            if (fmt == 3 && bits == 32) data[i] = BitConverter.ToSingle(d, o);
                            else if (bits == 8) data[i] = (d[o] - 128) / 128f;
                            else if (bits == 16) data[i] = BitConverter.ToInt16(d, o) / 32768f;
                            else if (bits == 24) data[i] = ((d[o] << 8 | d[o + 1] << 16 | d[o + 2] << 24) >> 8) / 8388608f;
                            else if (bits == 32) data[i] = BitConverter.ToInt32(d, o) / 2147483648f;
                        }
                        var clip = AudioClip.Create(name, n / channels, channels, rate, false);
                        clip.SetData(data, 0);
                        return clip;
                    }
                    pos = body + size + (size & 1);
                }
            }
            catch (Exception) { }
            return null;
        }

        static string Safe(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }
    }
}
