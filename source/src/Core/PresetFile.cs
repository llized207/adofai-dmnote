// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 이 모드 전용 프리셋 파일 (.adkv). DM Note .json과 내용은 같고, 이미지·영상·소리·글꼴을
    /// base64 글이 아니라 원래 바이트로, 같은 파일은 한 번만 담아요.
    ///   "ADKV" · 버전(1바이트) · 머리 길이 · 푼 머리 길이 · 머리 지문(8) · 머리(deflate) · 파일들
    ///   머리 = {"root": 프리셋 (dataBase64 자리에 파일 번호), "files": [[원래 길이, 담긴 길이], …]}
    /// 두 길이가 다르면 deflate로 줄여 담은 것 (글꼴·wav처럼 줄어드는 것만).
    /// </summary>
    public static class PresetFile
    {
        public const string Ext = ".adkv";
        const byte Version = 1;
        const int HeadSize = 4 + 1 + 4 + 4 + 8;
        static readonly string[] Lists = { "embeddedLocalImages", "embeddedLocalSounds", "embeddedLocalVideos", "embeddedLocalFonts" };

        public static bool IsNative(string path) { return path != null && path.EndsWith(Ext, StringComparison.OrdinalIgnoreCase); }

        // ── 읽기 ──

        /// <summary>프리셋 파일을 읽어요. 형식은 이름이 아니라 내용으로 알아내요 (.adkv와 .json 둘 다).</summary>
        public static Dictionary<string, object> Read(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                var h = new byte[HeadSize];
                int n = Fill(f, h, h.Length);
                if (n >= 4 && h[0] == 'A' && h[1] == 'D' && h[2] == 'K' && h[3] == 'V')
                {
                    if (n < h.Length) throw Broken();
                    return ReadNative(f, h);
                }
            }
            return Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
        }

        static Exception Broken() { return new FormatException(Loc.T("프리셋 파일이 깨졌거나 끝까지 저장되지 않았어요")); }

        static int Fill(Stream s, byte[] b, int len)
        {
            int o = 0;
            while (o < len) { int k = s.Read(b, o, len - o); if (k <= 0) break; o += k; }
            return o;
        }

        static Dictionary<string, object> ReadNative(Stream f, byte[] h)
        {
            if (h[4] > Version) throw new FormatException(Loc.T("더 새로운 모드에서 만든 프리셋이에요. 모드를 업데이트해 주세요"));
            int packed = BitConverter.ToInt32(h, 5), size = BitConverter.ToInt32(h, 9);
            long left = f.Length - HeadSize;
            if (packed < 0 || size < 0 || packed > left) throw Broken();
            var head = new byte[packed];
            if (Fill(f, head, packed) != packed || Hash(head) != BitConverter.ToUInt64(h, 13)) throw Broken();
            left -= packed;
            var o = Json.Parse(Encoding.UTF8.GetString(Inflate(head, size))) as Dictionary<string, object>;
            var root = J.Obj(o, "root");
            var files = J.Arr(o, "files");
            if (root == null || files == null) throw Broken();

            var data = new byte[files.Count][];
            var jobs = new List<Action>();
            for (int i = 0; i < data.Length; i++)
            {
                var e = files[i] as List<object>;
                if (e == null || e.Count < 2 || !(e[0] is double) || !(e[1] is double)) throw Broken();
                double raw = (double)e[0], stored = (double)e[1];
                if (raw < 0 || stored < 0 || raw > int.MaxValue || stored > left) throw Broken();
                left -= (long)stored;
                var b = new byte[(int)stored];
                if (Fill(f, b, b.Length) != b.Length) throw Broken();
                data[i] = b;
                if (raw != stored) { int at = i, want = (int)raw; jobs.Add(() => data[at] = Inflate(b, want)); }
            }
            if (jobs.Count > 0) Work.Run(jobs);

            foreach (var key in Lists)
            {
                var list = J.Arr(root, key);
                if (list == null) continue;
                foreach (var x in list)
                {
                    var d = x as Dictionary<string, object>;
                    var v = J.Raw(d, "dataBase64");
                    if (!(v is double)) continue; // 글 그대로 둔 것 (특이한 base64)
                    double at = (double)v;
                    if (at < 0 || at >= data.Length) throw Broken();
                    d["dataBase64"] = data[(int)at];
                }
            }
            return root;
        }

        static byte[] Inflate(byte[] z, int size)
        {
            var r = new byte[size];
            using (var ds = new DeflateStream(new MemoryStream(z), CompressionMode.Decompress))
                if (Fill(ds, r, size) != size) throw Broken();
            return r;
        }

        static byte[] Deflate(byte[] d)
        {
            var m = new MemoryStream();
            using (var ds = new DeflateStream(m, CompressionMode.Compress, true)) ds.Write(d, 0, d.Length);
            return m.ToArray();
        }

        static unsafe ulong Hash(byte[] d)
        {
            ulong h = 14695981039346656037UL, g = 1099511628211UL;
            int i = 0;
            fixed (byte* p = d) for (; i + 8 <= d.Length; i += 8) { h = (h ^ *(ulong*)(p + i)) * g; h ^= h >> 29; }
            for (; i < d.Length; i++) h = (h ^ d[i]) * g;
            return h ^ (h >> 32);
        }

        // ── 쓰기 ──

        /// <summary>쓸 준비가 끝난 프리셋. 만든 뒤에는 프리셋을 고쳐도 상관없어서 다른 스레드에서 써도 돼요.</summary>
        public sealed class Packed
        {
            internal byte[] Text; // 설정 글 (줄이는 건 쓸 때)
            internal List<byte[]> Files;

            public void WriteTo(string path)
            {
                byte[] Head = Deflate(Text); int HeadSize = Text.Length;
                using (var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                {
                    var h = new byte[PresetFile.HeadSize];
                    h[0] = (byte)'A'; h[1] = (byte)'D'; h[2] = (byte)'K'; h[3] = (byte)'V'; h[4] = Version;
                    BitConverter.GetBytes(Head.Length).CopyTo(h, 5);
                    BitConverter.GetBytes(HeadSize).CopyTo(h, 9);
                    BitConverter.GetBytes(Hash(Head)).CopyTo(h, 13);
                    f.Write(h, 0, h.Length);
                    f.Write(Head, 0, Head.Length);
                    foreach (var b in Files) f.Write(b, 0, b.Length);
                    f.Flush(true); // 옮기기 전에 디스크까지
                }
            }
        }

        /// <summary>프리셋을 담아요. 아무 데서도 안 쓰는 이미지는 빼고, 내용이 같은 파일은 한 번만.</summary>
        public static Packed Pack(Dictionary<string, object> source)
        {
            var root = new Dictionary<string, object>(Preset.ForSave(source));
            DropUnusedImages(root);

            // 같은 내용끼리 묶기
            var blobs = new List<byte[]>();
            var items = new List<KeyValuePair<Dictionary<string, object>, byte[]>>();
            var distinct = new Dictionary<byte[], int>(); // 배열 자체로 비교 (이미 같은 배열이면 지문도 안 구해요)
            foreach (var key in Lists)
            {
                var list = J.Arr(root, key);
                if (list == null) continue;
                var copy = new List<object>(list.Count);
                foreach (var x in list)
                {
                    var d = x as Dictionary<string, object>;
                    var b = J.Raw(d, "dataBase64") as byte[];
                    if (b == null) { copy.Add(x); continue; }
                    var c = new Dictionary<string, object>(d);
                    copy.Add(c);
                    items.Add(new KeyValuePair<Dictionary<string, object>, byte[]>(c, b));
                    if (!distinct.ContainsKey(b)) { distinct[b] = blobs.Count; blobs.Add(b); }
                }
                root[key] = copy;
            }
            int n = blobs.Count;
            var hash = new ulong[n];
            var stored = new byte[n][];
            var jobs = new List<Action>();
            for (int i = 0; i < n; i++) { int at = i; jobs.Add(() => { var k = known.GetValue(blobs[at], Look); hash[at] = k.Hash; stored[at] = k.Stored ?? blobs[at]; }); }
            if (n > 0) Work.Run(jobs);
            var number = new int[n];
            var files = new List<object>();
            var outs = new List<byte[]>();
            var byHash = new Dictionary<ulong, List<int>>();
            for (int i = 0; i < n; i++)
            {
                List<int> same;
                if (!byHash.TryGetValue(hash[i], out same)) byHash[hash[i]] = same = new List<int>();
                int found = -1;
                foreach (int k in same) if (Equal(blobs[k], blobs[i])) { found = k; break; }
                if (found >= 0) { number[i] = number[found]; continue; }
                same.Add(i);
                number[i] = outs.Count;
                outs.Add(stored[i]);
                files.Add(new List<object> { (double)blobs[i].Length, (double)stored[i].Length });
            }
            foreach (var kv in items) kv.Key["dataBase64"] = (double)number[distinct[kv.Value]];

            var text = Encoding.UTF8.GetBytes(Json.Write(new Dictionary<string, object> { { "root", root }, { "files", files } }));
            return new Packed { Text = text, Files = outs };
        }

        // 이미지·글꼴 배열은 한 번 만들면 안 바뀌어서, 지문과 줄인 것을 기억해 두면 다음 저장이 빨라요
        sealed class Known { public ulong Hash; public byte[] Stored; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], Known> known = new System.Runtime.CompilerServices.ConditionalWeakTable<byte[], Known>();
        static Known Look(byte[] d) { var z = Squeeze(d); return new Known { Hash = Hash(d), Stored = ReferenceEquals(z, d) ? null : z }; }

        /// <summary>글꼴·wav처럼 압축이 안 된 파일만 줄여요 (PNG·JPG·GIF·WebP·영상·woff는 줄지 않아서 그대로).</summary>
        static byte[] Squeeze(byte[] d)
        {
            if (d.Length < 64) return d;
            uint m = (uint)(d[0] << 24 | d[1] << 16 | d[2] << 8 | d[3]);
            bool font = m == 0x00010000 || m == 0x4F54544F || m == 0x74746366 || m == 0x74727565; // ttf · OTTO · ttcf · true
            bool wav = m == 0x52494646 && d[8] == 'W' && d[9] == 'A';
            if (!font && !wav) return d;
            var z = Deflate(d);
            return z.Length < d.Length * 0.95 ? z : d;
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a.Length != b.Length) return false;
            int i = 0;
            for (; i + 8 <= a.Length; i += 8) if (BitConverter.ToInt64(a, i) != BitConverter.ToInt64(b, i)) return false;
            for (; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>프리셋 글 어디에도 id가 안 나오는 이미지 빼기 (바꿔 넣고 남은 옛 이미지).</summary>
        static void DropUnusedImages(Dictionary<string, object> root)
        {
            var imgs = J.Arr(root, "embeddedLocalImages");
            if (imgs == null || imgs.Count == 0) return;
            var used = new HashSet<string>();
            foreach (var kv in root)
                if (Array.IndexOf(Lists, kv.Key) < 0) Collect(kv.Value, used);
            root["embeddedLocalImages"] = imgs.FindAll(o => { string id = J.Str(o, "imageId"); return id == null || used.Contains(id); });
        }

        static void Collect(object v, HashSet<string> into)
        {
            var s = v as string;
            if (s != null)
            {
                // CSS 안의 url(...)처럼 글 중간에 있어도 찾아요
                int p = 0;
                while ((p = s.IndexOf(Preset.ImagePrefix, p, StringComparison.Ordinal)) >= 0)
                {
                    int a = p + Preset.ImagePrefix.Length, b = a;
                    while (b < s.Length && s[b] != ')' && s[b] != '"' && s[b] != '\'' && s[b] != ' ' && s[b] != '\\' && s[b] != '\n' && s[b] != '?' && s[b] != '#') b++;
                    into.Add(s.Substring(a, b - a));
                    into.Add(s.Substring(a)); // id에 그런 글자가 있을 때
                    p = b;
                }
                return;
            }
            var d = v as Dictionary<string, object>;
            if (d != null) { foreach (var x in d.Values) Collect(x, into); return; }
            var l = v as List<object>;
            if (l != null) foreach (var x in l) Collect(x, into);
        }
    }
}
