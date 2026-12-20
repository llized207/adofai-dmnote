// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 웹폰트(WOFF, WOFF2) → 보통 글꼴 파일(TTF/OTF). 게임(FreeType)이 바로 읽을 수 있게 풀어요.
    /// WOFF2의 glyf·loca·hmtx 변환도 되돌려요.
    /// </summary>
    public static class FontConvert
    {
        /// <summary>WOFF/WOFF2면 sfnt 바이트, 이미 TTF/OTF면 그대로, 모르면 null.</summary>
        public static byte[] ToSfnt(byte[] d)
        {
            if (d == null || d.Length < 12) return null;
            uint sig = BE32(d, 0);
            if (sig == 0x774F4646) return Woff1(d);      // wOFF
            if (sig == 0x774F4632) return Woff2(d);      // wOF2
            if (sig == 0x00010000 || sig == 0x4F54544F || sig == 0x74727565) return d; // TTF, OTTO, true
            return null;
        }

        /// <summary>sfnt 겉 이름(ttf/otf).</summary>
        public static string Ext(byte[] sfnt) { return sfnt != null && sfnt.Length >= 4 && BE32(sfnt, 0) == 0x4F54544F ? "otf" : "ttf"; }

        static uint BE32(byte[] d, int o) { return (uint)(d[o] << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3]); }
        static int BE16(byte[] d, int o) { return d[o] << 8 | d[o + 1]; }
        static short S16(byte[] d, int o) { return (short)(d[o] << 8 | d[o + 1]); }

        sealed class Table { public uint Tag; public byte[] Data; }

        static byte[] Woff1(byte[] d)
        {
            uint flavor = BE32(d, 4);
            int n = BE16(d, 12);
            var tables = new List<Table>();
            for (int i = 0; i < n; i++)
            {
                int e = 44 + i * 20;
                uint tag = BE32(d, e);
                int off = (int)BE32(d, e + 4), comp = (int)BE32(d, e + 8), orig = (int)BE32(d, e + 12);
                byte[] data;
                if (comp < orig)
                {
                    // zlib: 앞 2바이트 머리 건너뛰고 deflate
                    using (var ds = new DeflateStream(new MemoryStream(d, off + 2, comp - 2), CompressionMode.Decompress))
                    {
                        data = new byte[orig];
                        int got = 0;
                        while (got < orig) { int r = ds.Read(data, got, orig - got); if (r <= 0) break; got += r; }
                    }
                }
                else { data = new byte[orig]; Buffer.BlockCopy(d, off, data, 0, orig); }
                tables.Add(new Table { Tag = tag, Data = data });
            }
            return Build(flavor, tables);
        }

        static readonly string[] KnownTags =
        {
            "cmap", "head", "hhea", "hmtx", "maxp", "name", "OS/2", "post", "cvt ", "fpgm", "glyf", "loca", "prep", "CFF ", "VORG", "EBDT",
            "EBLC", "gasp", "hdmx", "kern", "LTSH", "PCLT", "VDMX", "vhea", "vmtx", "BASE", "GDEF", "GPOS", "GSUB", "EBSC", "JSTF", "MATH",
            "CBDT", "CBLC", "COLR", "CPAL", "SVG ", "sbix", "acnt", "avar", "bdat", "bloc", "bsln", "cvar", "fdsc", "feat", "fmtx", "fvar",
            "gvar", "hsty", "just", "lcar", "mort", "morx", "opbd", "prop", "trak", "Zapf", "Silf", "Glat", "Gloc", "Feat", "Sill",
        };

        static uint TagOf(string s) { return (uint)(s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]); }

        static uint Base128(byte[] d, ref int p)
        {
            uint v = 0;
            for (int i = 0; i < 5; i++)
            {
                byte b = d[p++];
                v = (v << 7) | (uint)(b & 0x7f);
                if ((b & 0x80) == 0) return v;
            }
            throw new InvalidDataException("woff2: UIntBase128");
        }

        static int U255(byte[] d, ref int p)
        {
            int c = d[p++];
            if (c == 253) { int v = BE16(d, p); p += 2; return v; }
            if (c == 255) return 253 + d[p++];
            if (c == 254) return 253 * 2 + d[p++];
            return c;
        }

        sealed class Entry { public uint Tag; public int Orig, Len; public int Ver; public bool Transformed; }

        static byte[] Woff2(byte[] d)
        {
            uint flavor = BE32(d, 4);
            if (flavor == 0x74746366) throw new NotSupportedException("woff2 글꼴 모음(ttc)은 못 읽어요");
            int n = BE16(d, 12);
            int totalComp = (int)BE32(d, 20);
            int p = 48;
            var entries = new List<Entry>();
            long total = 0;
            for (int i = 0; i < n; i++)
            {
                int flags = d[p++];
                int ti = flags & 0x3f;
                uint tag;
                if (ti == 63) { tag = BE32(d, p); p += 4; } else tag = TagOf(KnownTags[ti]);
                int ver = (flags >> 6) & 3;
                var e = new Entry { Tag = tag, Ver = ver, Orig = (int)Base128(d, ref p) };
                bool glyfLoca = tag == TagOf("glyf") || tag == TagOf("loca");
                e.Transformed = glyfLoca ? ver == 0 : ver != 0;
                e.Len = e.Transformed ? (int)Base128(d, ref p) : e.Orig;
                total += e.Len;
                entries.Add(e);
            }
            var raw = Brotli.Decompress(d, p, totalComp, (int)total);
            var data = new Dictionary<uint, byte[]>();
            int off = 0;
            foreach (var e in entries)
            {
                var b = new byte[e.Len];
                Buffer.BlockCopy(raw, off, b, 0, Math.Min(e.Len, raw.Length - off));
                off += e.Len;
                data[e.Tag] = b;
            }
            uint GLYF = TagOf("glyf"), LOCA = TagOf("loca"), HMTX = TagOf("hmtx");
            short[] xMins = null;
            var tables = new List<Table>();
            foreach (var e in entries)
            {
                if (e.Tag == GLYF && e.Transformed)
                {
                    byte[] glyf, loca;
                    ReconstructGlyf(data[GLYF], out glyf, out loca, out xMins);
                    tables.Add(new Table { Tag = GLYF, Data = glyf });
                    tables.Add(new Table { Tag = LOCA, Data = loca });
                }
                else if (e.Tag == LOCA && e.Transformed) continue; // glyf에서 같이 만들어요
                else if (e.Tag == HMTX && e.Transformed) continue;    // 아래에서
                else tables.Add(new Table { Tag = e.Tag, Data = data[e.Tag] });
            }
            foreach (var e in entries)
                if (e.Tag == HMTX && e.Transformed)
                    tables.Add(new Table { Tag = HMTX, Data = ReconstructHmtx(data[HMTX], data, xMins) });
            return Build(flavor, tables);
        }

        static byte[] ReconstructHmtx(byte[] t, Dictionary<uint, byte[]> data, short[] xMins)
        {
            byte[] hhea, maxp;
            data.TryGetValue(TagOf("hhea"), out hhea);
            data.TryGetValue(TagOf("maxp"), out maxp);
            int numH = BE16(hhea, 34), numG = BE16(maxp, 4);
            int flags = t[0], p = 1;
            var adv = new int[numH];
            for (int i = 0; i < numH; i++) { adv[i] = BE16(t, p); p += 2; }
            var lsb = new short[numG];
            for (int i = 0; i < numH; i++)
            {
                if ((flags & 1) == 0) { lsb[i] = S16(t, p); p += 2; }
                else lsb[i] = xMins != null && i < xMins.Length ? xMins[i] : (short)0;
            }
            for (int i = numH; i < numG; i++)
            {
                if ((flags & 2) == 0) { lsb[i] = S16(t, p); p += 2; }
                else lsb[i] = xMins != null && i < xMins.Length ? xMins[i] : (short)0;
            }
            var o = new MemoryStream();
            for (int i = 0; i < numG; i++)
            {
                if (i < numH) W16(o, adv[i]);
                W16(o, lsb[i]);
            }
            return o.ToArray();
        }

        static void W16(Stream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
        static void W32(Stream s, uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }

        static int WithSign(int flag, int v) { return (flag & 1) != 0 ? v : -v; }

        static void ReconstructGlyf(byte[] t, out byte[] glyfOut, out byte[] locaOut, out short[] xMins)
        {
            int p = 2;
            int options = BE16(t, p); p += 2;
            int numGlyphs = BE16(t, p); p += 2;
            int indexFormat = BE16(t, p); p += 2;
            var sizes = new int[7];
            for (int i = 0; i < 7; i++) { sizes[i] = (int)BE32(t, p); p += 4; }
            int nContourP = p, nPointsP = nContourP + sizes[0], flagP = nPointsP + sizes[1], glyphP = flagP + sizes[2];
            int compP = glyphP + sizes[3], bboxP = compP + sizes[4], instrP = bboxP + sizes[5];
            int overlapP = instrP + sizes[6];
            bool hasOverlap = (options & 1) != 0;
            int bitmapLen = ((numGlyphs + 31) >> 5) << 2;
            int bboxBitmap = bboxP;
            int bboxVals = bboxP + bitmapLen;

            var glyf = new MemoryStream();
            var offsets = new int[numGlyphs + 1];
            xMins = new short[numGlyphs];
            for (int g = 0; g < numGlyphs; g++)
            {
                offsets[g] = (int)glyf.Length;
                int nc = S16(t, nContourP); nContourP += 2;
                bool explicitBox = (t[bboxBitmap + (g >> 3)] & (0x80 >> (g & 7))) != 0;
                if (nc == 0)
                {
                    if (explicitBox) bboxVals += 8;
                    continue;
                }
                if (nc < 0)
                {
                    // 복합 글리프
                    var comp = new MemoryStream();
                    bool haveInstr = false;
                    while (true)
                    {
                        int fl = BE16(t, compP);
                        int len = 4 + ((fl & 1) != 0 ? 4 : 2);
                        if ((fl & 8) != 0) len += 2; else if ((fl & 0x40) != 0) len += 4; else if ((fl & 0x80) != 0) len += 8;
                        comp.Write(t, compP, len);
                        compP += len;
                        if ((fl & 0x100) != 0) haveInstr = true;
                        if ((fl & 0x20) == 0) break;
                    }
                    W16(glyf, -1 & 0xffff);
                    xMins[g] = S16(t, bboxVals);
                    glyf.Write(t, bboxVals, 8); bboxVals += 8;
                    var cb = comp.ToArray();
                    glyf.Write(cb, 0, cb.Length);
                    if (haveInstr)
                    {
                        int il = U255(t, ref glyphP);
                        W16(glyf, il);
                        glyf.Write(t, instrP, il); instrP += il;
                    }
                }
                else
                {
                    var endPts = new int[nc];
                    int total = 0;
                    for (int c = 0; c < nc; c++) { total += U255(t, ref nPointsP); endPts[c] = total - 1; }
                    var xs = new int[total]; var ys = new int[total]; var on = new bool[total];
                    int x = 0, y = 0;
                    for (int i = 0; i < total; i++)
                    {
                        int fl = t[flagP++];
                        on[i] = (fl & 0x80) == 0;
                        fl &= 0x7f;
                        int dx, dy;
                        if (fl < 10) { dx = 0; dy = WithSign(fl, ((fl & 14) << 7) + t[glyphP]); glyphP += 1; }
                        else if (fl < 20) { dx = WithSign(fl, (((fl - 10) & 14) << 7) + t[glyphP]); dy = 0; glyphP += 1; }
                        else if (fl < 84)
                        {
                            int b0 = fl - 20, b1 = t[glyphP]; glyphP += 1;
                            dx = WithSign(fl, 1 + (b0 & 0x30) + (b1 >> 4));
                            dy = WithSign(fl >> 1, 1 + ((b0 & 0x0c) << 2) + (b1 & 0x0f));
                        }
                        else if (fl < 120)
                        {
                            int b0 = fl - 84;
                            dx = WithSign(fl, 1 + ((b0 / 12) << 8) + t[glyphP]);
                            dy = WithSign(fl >> 1, 1 + (((b0 % 12) >> 2) << 8) + t[glyphP + 1]);
                            glyphP += 2;
                        }
                        else if (fl < 124)
                        {
                            int b2 = t[glyphP + 1];
                            dx = WithSign(fl, (t[glyphP] << 4) + (b2 >> 4));
                            dy = WithSign(fl >> 1, ((b2 & 0x0f) << 8) + t[glyphP + 2]);
                            glyphP += 3;
                        }
                        else
                        {
                            dx = WithSign(fl, (t[glyphP] << 8) + t[glyphP + 1]);
                            dy = WithSign(fl >> 1, (t[glyphP + 2] << 8) + t[glyphP + 3]);
                            glyphP += 4;
                        }
                        x += dx; y += dy;
                        xs[i] = x; ys[i] = y;
                    }
                    int il = U255(t, ref glyphP);
                    int xMin, yMin, xMax, yMax;
                    if (explicitBox)
                    {
                        xMin = S16(t, bboxVals); yMin = S16(t, bboxVals + 2); xMax = S16(t, bboxVals + 4); yMax = S16(t, bboxVals + 6);
                        bboxVals += 8;
                    }
                    else
                    {
                        xMin = yMin = int.MaxValue; xMax = yMax = int.MinValue;
                        for (int i = 0; i < total; i++) { xMin = Math.Min(xMin, xs[i]); xMax = Math.Max(xMax, xs[i]); yMin = Math.Min(yMin, ys[i]); yMax = Math.Max(yMax, ys[i]); }
                        if (total == 0) xMin = yMin = xMax = yMax = 0;
                    }
                    xMins[g] = (short)xMin;
                    W16(glyf, nc);
                    W16(glyf, xMin & 0xffff); W16(glyf, yMin & 0xffff); W16(glyf, xMax & 0xffff); W16(glyf, yMax & 0xffff);
                    foreach (var ep in endPts) W16(glyf, ep);
                    W16(glyf, il);
                    glyf.Write(t, instrP, il); instrP += il;
                    bool overlap = hasOverlap && (t[overlapP + (g >> 3)] & (0x80 >> (g & 7))) != 0;
                    // 플래그 (반복 없이), 좌표는 2바이트 또는 같음
                    int px = 0, py = 0;
                    var flags = new byte[total];
                    var xb = new MemoryStream(); var yb = new MemoryStream();
                    for (int i = 0; i < total; i++)
                    {
                        int f = on[i] ? 1 : 0;
                        if (i == 0 && overlap) f |= 0x40;
                        int dx = xs[i] - px, dy = ys[i] - py;
                        if (dx == 0) f |= 0x10;
                        else if (dx >= -255 && dx <= 255) { f |= 0x02; if (dx > 0) f |= 0x10; xb.WriteByte((byte)Math.Abs(dx)); }
                        else W16(xb, dx & 0xffff);
                        if (dy == 0) f |= 0x20;
                        else if (dy >= -255 && dy <= 255) { f |= 0x04; if (dy > 0) f |= 0x20; yb.WriteByte((byte)Math.Abs(dy)); }
                        else W16(yb, dy & 0xffff);
                        flags[i] = (byte)f;
                        px = xs[i]; py = ys[i];
                    }
                    glyf.Write(flags, 0, flags.Length);
                    var xa = xb.ToArray(); glyf.Write(xa, 0, xa.Length);
                    var ya = yb.ToArray(); glyf.Write(ya, 0, ya.Length);
                }
                // 4바이트 맞춤
                while (glyf.Length % 4 != 0) glyf.WriteByte(0);
            }
            offsets[numGlyphs] = (int)glyf.Length;
            glyfOut = glyf.ToArray();
            var loca = new MemoryStream();
            for (int i = 0; i <= numGlyphs; i++)
            {
                if (indexFormat == 0) W16(loca, offsets[i] / 2);
                else W32(loca, (uint)offsets[i]);
            }
            locaOut = loca.ToArray();
        }

        static uint Checksum(byte[] d)
        {
            uint s = 0;
            for (int i = 0; i < d.Length; i += 4)
            {
                uint v = 0;
                for (int k = 0; k < 4; k++) v = (v << 8) | (uint)(i + k < d.Length ? d[i + k] : 0);
                s += v;
            }
            return s;
        }

        static byte[] Build(uint flavor, List<Table> tables)
        {
            tables.Sort((a, b) => a.Tag.CompareTo(b.Tag));
            int n = tables.Count;
            int es = 0; while ((1 << (es + 1)) <= n) es++;
            int sr = (1 << es) * 16;
            var o = new MemoryStream();
            W32(o, flavor); W16(o, n); W16(o, sr); W16(o, es); W16(o, n * 16 - sr);
            int off = 12 + 16 * n;
            uint HEAD = TagOf("head");
            foreach (var t in tables)
            {
                if (t.Tag == HEAD && t.Data.Length >= 12) { t.Data[8] = t.Data[9] = t.Data[10] = t.Data[11] = 0; }
                W32(o, t.Tag); W32(o, Checksum(t.Data)); W32(o, (uint)off); W32(o, (uint)t.Data.Length);
                off += (t.Data.Length + 3) & ~3;
            }
            foreach (var t in tables)
            {
                o.Write(t.Data, 0, t.Data.Length);
                while (o.Length % 4 != 0) o.WriteByte(0);
            }
            var res = o.ToArray();
            // head.checkSumAdjustment
            for (int i = 0; i < n; i++)
            {
                int e = 12 + i * 16;
                if (BE32(res, e) != HEAD) continue;
                int ho = (int)BE32(res, e + 8);
                uint adj = 0xB1B0AFBA - Checksum(res);
                res[ho + 8] = (byte)(adj >> 24); res[ho + 9] = (byte)(adj >> 16); res[ho + 10] = (byte)(adj >> 8); res[ho + 11] = (byte)adj;
            }
            return res;
        }
    }
}
