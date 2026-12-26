// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>설치된 글꼴 파일 목록 (이름·굵기만 읽어서 빨라요). .ttc 안의 글꼴도 따로 담아요.</summary>
    public static class FontFiles
    {
        public sealed class Face
        {
            public string Path; public int Index;
            public string Family;                 // 보여 줄 이름
            public List<string> Names = new List<string>(); // 모든 언어의 이름 (찾기용)
            public int Weight = 400; public bool Italic;
        }

        public static List<Face> Scan(IEnumerable<string> dirs, string lang)
        {
            var res = new List<Face>();
            foreach (var dir in dirs)
            {
                string[] files;
                try { if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue; files = Directory.GetFiles(dir); } catch (Exception) { continue; }
                foreach (var p in files)
                {
                    string e = System.IO.Path.GetExtension(p).ToLowerInvariant();
                    if (e != ".ttf" && e != ".otf" && e != ".ttc") continue;
                    try { Read(p, lang, res); } catch (Exception) { }
                }
            }
            return res;
        }

        static void Read(string path, string lang, List<Face> into)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096))
            {
                var h = Get(fs, 0, 12);
                if (h[0] == 't' && h[1] == 't' && h[2] == 'c' && h[3] == 'f')
                {
                    int n = Math.Min(64, I32(h, 8));
                    var of = Get(fs, 12, n * 4);
                    for (int i = 0; i < n; i++) { var f = One(fs, I32(of, i * 4), lang); if (f != null) { f.Path = path; f.Index = i; into.Add(f); } }
                }
                else { var f = One(fs, 0, lang); if (f != null) { f.Path = path; into.Add(f); } }
            }
        }

        static Face One(FileStream fs, int at, string lang)
        {
            int n = U16(Get(fs, at, 12), 4);
            var dir = Get(fs, at + 12, n * 16);
            byte[] name = null, os2 = null; bool outline = false;
            for (int i = 0; i < n; i++)
            {
                string tag = Encoding.ASCII.GetString(dir, i * 16, 4);
                int off = I32(dir, i * 16 + 8), len = I32(dir, i * 16 + 12);
                if (tag == "name") name = Get(fs, off, Math.Min(len, 1 << 20));
                else if (tag == "OS/2") os2 = Get(fs, off, Math.Min(len, 96));
                else if (tag == "glyf" || tag == "CFF ") outline = true;
            }
            if (name == null || !outline) return null;
            var f = new Face();
            if (os2 != null && os2.Length >= 64)
            {
                int w = U16(os2, 4); if (w > 0 && w < 10) w *= 100;
                if (w >= 100 && w <= 1000) f.Weight = Math.Min(900, w);
                f.Italic = (U16(os2, 62) & 1) != 0;
            }
            int cnt = U16(name, 2), str = U16(name, 4), best = int.MaxValue;
            for (int i = 0; i < cnt; i++)
            {
                int r = 6 + i * 12;
                if (r + 12 > name.Length) break;
                int plat = U16(name, r), la = U16(name, r + 4), id = U16(name, r + 6), len = U16(name, r + 8), so = str + U16(name, r + 10);
                if (plat != 3 && plat != 0 || id != 1 && id != 16 || so + len > name.Length) continue;
                string s = Encoding.BigEndianUnicode.GetString(name, so, len).Trim('\0', ' ');
                if (s.Length == 0) continue;
                if (!f.Names.Contains(s)) f.Names.Add(s);
                // 묶음 이름(16)이 먼저, 그다음 쓰는 언어 → 영어 → 나머지
                int pri = la & 0x3FF;
                int rank = (id == 16 ? 0 : 10) + (pri == (lang == "ko" ? 0x12 : lang == "ja" ? 0x11 : lang == "zh" ? 0x04 : 0x09) ? 0 : pri == 0x09 ? 1 : 2);
                if (rank < best) { best = rank; f.Family = s; }
            }
            return f.Family == null || f.Family.StartsWith("@", StringComparison.Ordinal) ? null : f;
        }

        /// <summary>원하는 굵기에 가장 가까운 것 (기울임꼴이 아닌 것 먼저).</summary>
        public static Face Pick(List<Face> all, string family, int weight)
        {
            Face best = null; int bs = int.MaxValue;
            foreach (var f in all)
            {
                bool hit = string.Equals(f.Family, family, StringComparison.OrdinalIgnoreCase);
                if (!hit) foreach (var s in f.Names) if (string.Equals(s, family, StringComparison.OrdinalIgnoreCase)) { hit = true; break; }
                if (!hit) continue;
                int sc = Math.Abs(f.Weight - weight) + (f.Italic ? 2000 : 0);
                if (sc < bs) { bs = sc; best = f; }
            }
            return best;
        }

        static byte[] Get(FileStream fs, long at, int n)
        {
            var b = new byte[n]; fs.Position = at;
            int k = 0;
            while (k < n) { int r = fs.Read(b, k, n - k); if (r <= 0) throw new EndOfStreamException(); k += r; }
            return b;
        }
        static int U16(byte[] b, int o) { return b[o] << 8 | b[o + 1]; }
        static int I32(byte[] b, int o) { return b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]; }
    }
}
