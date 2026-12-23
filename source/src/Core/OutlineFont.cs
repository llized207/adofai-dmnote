// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// TTF(glyf)·OTF(CFF) 글꼴을 직접 읽어요: 글자 → 글리프 번호, 너비, 윤곽선.
    /// Unity가 파일 글꼴을 못 쓰는 경우를 위해 글자를 우리가 그려요.
    /// </summary>
    public sealed class OutlineFont
    {
        readonly byte[] d;
        readonly Dictionary<string, int> tables = new Dictionary<string, int>();
        readonly Dictionary<string, int> tableLen = new Dictionary<string, int>();
        public int UnitsPerEm = 1000, Ascender, Descender, LineGap, NumGlyphs;
        public int WeightClass = 400; // OS/2 usWeightClass (100~900)
        int numHMetrics, locFormat, hmtx, glyf, loca;
        int cmapSub = -1, cmapFmt;
        // CFF
        int cff = -1;
        int[] charStrings; int[] gsubrs; int[] lsubrsDefault; int[][] fdSubrs; byte[] fdSelect;
        readonly Dictionary<int, int> cmapCache = new Dictionary<int, int>();

        OutlineFont(byte[] data) { d = data; }

        public static OutlineFont Parse(byte[] data) { return Parse(data, 0); }

        /// <summary>index: .ttc 묶음 안의 몇 번째 글꼴인지.</summary>
        public static OutlineFont Parse(byte[] data, int index)
        {
            try
            {
                var f = new OutlineFont(data);
                int at = data[0] == 't' && data[1] == 't' && data[2] == 'c' && data[3] == 'f' ? f.U32(12 + index * 4) : 0;
                return f.Init(at) ? f : null;
            }
            catch (Exception) { return null; }
        }

        int U8(int o) { return d[o]; }
        int U16(int o) { return (d[o] << 8) | d[o + 1]; }
        int S16(int o) { return (short)((d[o] << 8) | d[o + 1]); }
        int U32(int o) { return (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3]; }

        bool Init(int at)
        {
            int n = U16(at + 4);
            for (int i = 0; i < n; i++)
            {
                int r = at + 12 + i * 16;
                string tag = Encoding.ASCII.GetString(d, r, 4);
                tables[tag] = U32(r + 8);
                tableLen[tag] = U32(r + 12);
            }
            int head, hhea, maxp;
            if (!tables.TryGetValue("head", out head) || !tables.TryGetValue("hhea", out hhea) || !tables.TryGetValue("maxp", out maxp) || !tables.TryGetValue("hmtx", out hmtx)) return false;
            UnitsPerEm = U16(head + 18);
            if (UnitsPerEm <= 0) UnitsPerEm = 1000;
            locFormat = S16(head + 50);
            Ascender = S16(hhea + 4); Descender = S16(hhea + 6); LineGap = S16(hhea + 8);
            numHMetrics = U16(hhea + 34);
            NumGlyphs = U16(maxp + 4);
            int os2;
            if (tables.TryGetValue("OS/2", out os2) && tableLen["OS/2"] >= 78)
            {
                // 윈도우가 쓰는 줄 높이 (usWinAscent / usWinDescent)
                int wa = U16(os2 + 74), wd = U16(os2 + 76);
                if (wa > 0 && Ascender <= 0) { Ascender = wa; Descender = -wd; }
            }
            if (os2 > 0) { int wc = U16(os2 + 4); if (wc >= 100 && wc <= 1000) WeightClass = Math.Min(900, wc); }
            if (Ascender <= 0) { Ascender = UnitsPerEm * 8 / 10; Descender = -UnitsPerEm / 5; }
            if (!InitCmap()) return false;
            if (tables.TryGetValue("glyf", out glyf) && tables.TryGetValue("loca", out loca)) return true;
            if (tables.TryGetValue("CFF ", out cff)) return InitCff();
            return false;
        }

        // ── cmap ──
        bool InitCmap()
        {
            int cmap;
            if (!tables.TryGetValue("cmap", out cmap)) return false;
            int n = U16(cmap + 2);
            int best = -1, bestRank = 99, bestFmt = 0;
            for (int i = 0; i < n; i++)
            {
                int p = U16(cmap + 4 + i * 8), e = U16(cmap + 6 + i * 8), off = cmap + U32(cmap + 8 + i * 8);
                int fmt = U16(off);
                int rank = 99;
                if (fmt == 12 && (p == 3 && e == 10 || p == 0)) rank = 0;
                else if (fmt == 4 && (p == 3 && (e == 1 || e == 0) || p == 0)) rank = 1;
                if (rank < bestRank) { bestRank = rank; best = off; bestFmt = fmt; }
            }
            if (best < 0) return false;
            cmapSub = best; cmapFmt = bestFmt;
            return true;
        }

        public int GlyphIndex(int cp)
        {
            int g;
            if (cmapCache.TryGetValue(cp, out g)) return g;
            g = LookupCmap(cp);
            cmapCache[cp] = g;
            return g;
        }

        int LookupCmap(int cp)
        {
            int t = cmapSub;
            if (cmapFmt == 4)
            {
                if (cp > 0xFFFF) return 0;
                int segX2 = U16(t + 6);
                int ends = t + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                int lo = 0, hi = segX2 / 2 - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    int end = U16(ends + mid * 2);
                    if (cp > end) { lo = mid + 1; continue; }
                    int start = U16(starts + mid * 2);
                    if (cp < start) { hi = mid - 1; continue; }
                    int delta = U16(deltas + mid * 2), ro = U16(ranges + mid * 2);
                    if (ro == 0) return (cp + delta) & 0xFFFF;
                    int ga = ranges + mid * 2 + ro + (cp - start) * 2;
                    int gv = U16(ga);
                    return gv == 0 ? 0 : (gv + delta) & 0xFFFF;
                }
                return 0;
            }
            else
            {
                int ng = U32(t + 12);
                int lo = 0, hi = ng - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    int r = t + 16 + mid * 12;
                    int s = U32(r), e = U32(r + 4);
                    if (cp < s) hi = mid - 1;
                    else if (cp > e) lo = mid + 1;
                    else return U32(r + 8) + (cp - s);
                }
                return 0;
            }
        }

        public bool Has(int cp) { return GlyphIndex(cp) != 0; }

        // ── 색 글리프 (COLR v0 + CPAL): 윈도우 Segoe UI Emoji 같은 컬러 이모지 ──
        int colrBase = -2, colrNumBase, colrLayers, colrNumLayers, cpalColors = -1;

        void InitColor()
        {
            colrBase = -1;
            int colr, cpal;
            if (!tables.TryGetValue("COLR", out colr) || !tables.TryGetValue("CPAL", out cpal)) return;
            colrNumBase = U16(colr + 2);
            int bo = U32(colr + 4), lo = U32(colr + 8);
            colrNumLayers = U16(colr + 12);
            if (colrNumBase == 0 || bo == 0 || lo == 0) return;
            colrBase = colr + bo; colrLayers = colr + lo;
            // 팔레트 0
            int numPalettes = U16(cpal + 4);
            if (numPalettes < 1) { colrBase = -1; return; }
            int recs = U32(cpal + 8);
            int first = U16(cpal + 12);
            cpalColors = cpal + recs + first * 4;
        }

        public bool HasColor { get { if (colrBase == -2) InitColor(); return colrBase >= 0; } }

        /// <summary>
        /// 색 글리프면 겹 글리프들과 색(RGBA, 0xFFFF 팔레트 = 글자색 자리는 null)을 채우고 true.
        /// </summary>
        public bool ColorLayers(int gid, List<int> layerGids, List<uint> rgba)
        {
            layerGids.Clear(); rgba.Clear();
            if (!HasColor) return false;
            int lo = 0, hi = colrNumBase - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                int r = colrBase + mid * 6;
                int g = U16(r);
                if (g == gid)
                {
                    int firstLayer = U16(r + 2), n = U16(r + 4);
                    for (int i = 0; i < n && firstLayer + i < colrNumLayers; i++)
                    {
                        int lr = colrLayers + (firstLayer + i) * 4;
                        int lg = U16(lr), pi = U16(lr + 2);
                        uint c = 0xFFFFFFFFu; // 글자색 자리: 흰색
                        if (pi != 0xFFFF)
                        {
                            int cr = cpalColors + pi * 4; // B G R A
                            c = (uint)d[cr + 2] << 24 | (uint)d[cr + 1] << 16 | (uint)d[cr] << 8 | d[cr + 3];
                        }
                        layerGids.Add(lg); rgba.Add(c);
                    }
                    return layerGids.Count > 0;
                }
                if (g < gid) lo = mid + 1; else hi = mid - 1;
            }
            return false;
        }

        public int Advance(int gid)
        {
            if (numHMetrics <= 0) return UnitsPerEm / 2;
            int i = gid < numHMetrics ? gid : numHMetrics - 1;
            return U16(hmtx + i * 4);
        }

        // ── 윤곽선: 선분 목록 (글꼴 단위, y 위쪽 +) ──
        public interface ISink { void MoveTo(float x, float y); void LineTo(float x, float y); void QuadTo(float cx, float cy, float x, float y); void CubicTo(float c1x, float c1y, float c2x, float c2y, float x, float y); void Close(); }

        public void Outline(int gid, ISink sink)
        {
            if (gid < 0 || gid >= NumGlyphs) return;
            if (cff >= 0) CffGlyph(gid, sink);
            else GlyfGlyph(gid, sink, 1, 0, 0, 1, 0, 0, 0);
        }

        int GlyfOffset(int gid, out int len)
        {
            int a, b;
            if (locFormat == 0) { a = U16(loca + gid * 2) * 2; b = U16(loca + gid * 2 + 2) * 2; }
            else { a = U32(loca + gid * 4); b = U32(loca + gid * 4 + 4); }
            len = b - a;
            return glyf + a;
        }

        void GlyfGlyph(int gid, ISink sink, float a, float b, float c, float dd, float e, float f, int depth)
        {
            if (depth > 8) return;
            int len; int o = GlyfOffset(gid, out len);
            if (len <= 0) return;
            int nc = S16(o);
            if (nc >= 0) { SimpleGlyph(o, nc, sink, a, b, c, dd, e, f); return; }
            // 합성 글리프
            int p = o + 10;
            while (true)
            {
                int flags = U16(p), sub = U16(p + 2); p += 4;
                float dx, dy;
                if ((flags & 1) != 0) { dx = S16(p); dy = S16(p + 2); p += 4; }
                else { dx = (sbyte)d[p]; dy = (sbyte)d[p + 1]; p += 2; }
                float ma = 1, mb = 0, mc = 0, md = 1;
                if ((flags & 8) != 0) { ma = md = F2(p); p += 2; }
                else if ((flags & 0x40) != 0) { ma = F2(p); md = F2(p + 2); p += 4; }
                else if ((flags & 0x80) != 0) { ma = F2(p); mb = F2(p + 2); mc = F2(p + 4); md = F2(p + 6); p += 8; }
                if ((flags & 2) == 0) { dx = 0; dy = 0; } // 점 맞추기는 지원 안 해요
                // 합치기: 부모 × (자식 변환)
                float na = a * ma + c * mb, nb = b * ma + dd * mb, nc2 = a * mc + c * md, nd = b * mc + dd * md;
                float ne = a * dx + c * dy + e, nf = b * dx + dd * dy + f;
                GlyfGlyph(sub, sink, na, nb, nc2, nd, ne, nf, depth + 1);
                if ((flags & 0x20) == 0) break;
            }
        }

        float F2(int o) { return S16(o) / 16384f; }

        void SimpleGlyph(int o, int nc, ISink sink, float a, float b, float c, float dd, float e, float f)
        {
            var ends = new int[nc];
            for (int i = 0; i < nc; i++) ends[i] = U16(o + 10 + i * 2);
            int np = nc > 0 ? ends[nc - 1] + 1 : 0;
            int insLen = U16(o + 10 + nc * 2);
            int p = o + 12 + nc * 2 + insLen;
            var fl = new byte[np];
            for (int i = 0; i < np;)
            {
                byte fv = d[p++]; fl[i++] = fv;
                if ((fv & 8) != 0) { int r = d[p++]; while (r-- > 0 && i < np) fl[i++] = fv; }
            }
            var xs = new float[np]; var ys = new float[np];
            int v = 0;
            for (int i = 0; i < np; i++)
            {
                if ((fl[i] & 2) != 0) { int dv = d[p++]; v += (fl[i] & 0x10) != 0 ? dv : -dv; }
                else if ((fl[i] & 0x10) == 0) { v += S16(p); p += 2; }
                xs[i] = v;
            }
            v = 0;
            for (int i = 0; i < np; i++)
            {
                if ((fl[i] & 4) != 0) { int dv = d[p++]; v += (fl[i] & 0x20) != 0 ? dv : -dv; }
                else if ((fl[i] & 0x20) == 0) { v += S16(p); p += 2; }
                ys[i] = v;
            }
            for (int i = 0; i < np; i++)
            {
                float x = xs[i], y = ys[i];
                xs[i] = a * x + c * y + e; ys[i] = b * x + dd * y + f;
            }
            int s = 0;
            for (int ci = 0; ci < nc; ci++)
            {
                int en = ends[ci];
                int cnt = en - s + 1;
                if (cnt < 2) { s = en + 1; continue; }
                // 시작점: 처음 on 점 (없으면 첫 두 off의 가운데)
                int first = -1;
                for (int k = 0; k < cnt; k++) if ((fl[s + k] & 1) != 0) { first = k; break; }
                float sx, sy;
                if (first >= 0) { sx = xs[s + first]; sy = ys[s + first]; }
                else { first = 0; sx = (xs[s] + xs[s + cnt - 1]) / 2; sy = (ys[s] + ys[s + cnt - 1]) / 2; first = -1; }
                sink.MoveTo(sx, sy);
                bool hasC = false; float cx = 0, cy = 0;
                int startK = first >= 0 ? first + 1 : 0;
                for (int k = 0; k < cnt; k++)
                {
                    int idx = s + ((startK + k) % cnt);
                    float x = xs[idx], y = ys[idx];
                    bool on = (fl[idx] & 1) != 0;
                    if (on)
                    {
                        if (hasC) { sink.QuadTo(cx, cy, x, y); hasC = false; }
                        else sink.LineTo(x, y);
                    }
                    else
                    {
                        if (hasC) { float mx = (cx + x) / 2, my = (cy + y) / 2; sink.QuadTo(cx, cy, mx, my); }
                        cx = x; cy = y; hasC = true;
                    }
                }
                if (hasC) sink.QuadTo(cx, cy, sx, sy);
                sink.Close();
                s = en + 1;
            }
        }

        // ── CFF ──
        int[] ReadIndex(int o, out int end)
        {
            int count = U16(o);
            if (count == 0) { end = o + 2; return new int[1] { o + 2 }; }
            int os = d[o + 2];
            int baseOff = o + 3 + (count + 1) * os - 1;
            var offs = new int[count + 1];
            for (int i = 0; i <= count; i++)
            {
                int v = 0;
                for (int k = 0; k < os; k++) v = (v << 8) | d[o + 3 + i * os + k];
                offs[i] = baseOff + v;
            }
            end = offs[count];
            return offs;
        }

        Dictionary<int, List<double>> ReadDict(int s, int e)
        {
            var res = new Dictionary<int, List<double>>();
            var ops = new List<double>();
            int p = s;
            while (p < e)
            {
                int b0 = d[p];
                if (b0 <= 21)
                {
                    int op = b0; p++;
                    if (b0 == 12) { op = 1200 + d[p]; p++; }
                    res[op] = ops; ops = new List<double>();
                }
                else if (b0 == 28) { ops.Add((short)((d[p + 1] << 8) | d[p + 2])); p += 3; }
                else if (b0 == 29) { ops.Add(U32(p + 1)); p += 5; }
                else if (b0 == 30)
                {
                    p++;
                    var sb = new StringBuilder();
                    bool done = false;
                    while (!done)
                    {
                        int bb = d[p++];
                        for (int h = 0; h < 2; h++)
                        {
                            int nib = h == 0 ? bb >> 4 : bb & 15;
                            if (nib <= 9) sb.Append((char)('0' + nib));
                            else if (nib == 10) sb.Append('.');
                            else if (nib == 11) sb.Append('E');
                            else if (nib == 12) sb.Append("E-");
                            else if (nib == 14) sb.Append('-');
                            else if (nib == 15) { done = true; break; }
                        }
                    }
                    double dv; double.TryParse(sb.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dv);
                    ops.Add(dv);
                }
                else if (b0 >= 32 && b0 <= 246) { ops.Add(b0 - 139); p++; }
                else if (b0 >= 247 && b0 <= 250) { ops.Add((b0 - 247) * 256 + d[p + 1] + 108); p += 2; }
                else if (b0 >= 251 && b0 <= 254) { ops.Add(-(b0 - 251) * 256 - d[p + 1] - 108); p += 2; }
                else p++;
            }
            return res;
        }

        int[] Subrs(int privStart, Dictionary<int, List<double>> priv)
        {
            List<double> v;
            if (priv != null && priv.TryGetValue(19, out v) && v.Count > 0) { int e; return ReadIndex(privStart + (int)v[0], out e); }
            return null;
        }

        bool InitCff()
        {
            int hdr = d[cff + 2];
            int e;
            ReadIndex(cff + hdr, out e);                 // Name
            var top = ReadIndex(e, out e);              // Top DICT
            ReadIndex(e, out e);                        // String
            gsubrs = ReadIndex(e, out e);               // Global Subrs
            var td = ReadDict(top[0], top[1]);
            List<double> v;
            if (!td.TryGetValue(17, out v)) return false;
            charStrings = ReadIndex(cff + (int)v[0], out e);
            if (td.TryGetValue(18, out v) && v.Count >= 2)
            {
                int ps = cff + (int)v[1];
                lsubrsDefault = Subrs(ps, ReadDict(ps, ps + (int)v[0]));
            }
            if (td.TryGetValue(1236, out v)) // FDArray (CID 글꼴)
            {
                var fda = ReadIndex(cff + (int)v[0], out e);
                fdSubrs = new int[fda.Length - 1][];
                for (int i = 0; i < fda.Length - 1; i++)
                {
                    var fd = ReadDict(fda[i], fda[i + 1]);
                    List<double> pv;
                    if (fd.TryGetValue(18, out pv) && pv.Count >= 2)
                    {
                        int ps = cff + (int)pv[1];
                        fdSubrs[i] = Subrs(ps, ReadDict(ps, ps + (int)pv[0]));
                    }
                }
                if (td.TryGetValue(1237, out v))
                {
                    int fs = cff + (int)v[0];
                    fdSelect = new byte[charStrings.Length - 1];
                    int fmt = d[fs];
                    if (fmt == 0) for (int i = 0; i < fdSelect.Length; i++) fdSelect[i] = d[fs + 1 + i];
                    else if (fmt == 3)
                    {
                        int nr = U16(fs + 1);
                        for (int r = 0; r < nr; r++)
                        {
                            int first = U16(fs + 3 + r * 3), fdi = d[fs + 5 + r * 3], next = U16(fs + 3 + (r + 1) * 3);
                            for (int g = first; g < next && g < fdSelect.Length; g++) fdSelect[g] = (byte)fdi;
                        }
                    }
                }
            }
            return charStrings.Length > 1;
        }

        static int Bias(int[] idx)
        {
            int n = idx == null ? 0 : idx.Length - 1;
            return n < 1240 ? 107 : n < 33900 ? 1131 : 32768;
        }

        sealed class CsState
        {
            public float[] st = new float[64]; public int sp;
            public float x, y; public int nStems; public bool haveWidth, open, done;
            public ISink sink; public int[] lsubrs;
        }

        void CffGlyph(int gid, ISink sink)
        {
            if (gid >= charStrings.Length - 1) return;
            var s = new CsState { sink = sink, lsubrs = lsubrsDefault };
            if (fdSubrs != null && fdSelect != null && gid < fdSelect.Length && fdSelect[gid] < fdSubrs.Length) s.lsubrs = fdSubrs[fdSelect[gid]];
            RunCs(charStrings[gid], charStrings[gid + 1], s, 0);
            if (s.open) sink.Close();
        }

        void Move(CsState s, float dx, float dy)
        {
            if (s.open) s.sink.Close();
            s.x += dx; s.y += dy; s.sink.MoveTo(s.x, s.y); s.open = true;
        }
        void Line(CsState s, float dx, float dy) { s.x += dx; s.y += dy; s.sink.LineTo(s.x, s.y); }
        void Curve(CsState s, float a, float b, float c, float dd, float e, float f)
        {
            float x1 = s.x + a, y1 = s.y + b, x2 = x1 + c, y2 = y1 + dd;
            s.x = x2 + e; s.y = y2 + f;
            s.sink.CubicTo(x1, y1, x2, y2, s.x, s.y);
        }

        void RunCs(int p, int end, CsState s, int depth)
        {
            if (depth > 12) return;
            var st = s.st;
            while (p < end && !s.done)
            {
                int b0 = d[p++];
                if (b0 >= 32 || b0 == 28)
                {
                    float v;
                    if (b0 == 28) { v = (short)((d[p] << 8) | d[p + 1]); p += 2; }
                    else if (b0 <= 246) v = b0 - 139;
                    else if (b0 <= 250) { v = (b0 - 247) * 256 + d[p++] + 108; }
                    else if (b0 <= 254) { v = -(b0 - 251) * 256 - d[p++] - 108; }
                    else { v = U32(p) / 65536f; p += 4; }
                    if (s.sp < st.Length) st[s.sp++] = v;
                    continue;
                }
                int i;
                switch (b0)
                {
                    case 1: case 3: case 18: case 23: // 줄기 힌트
                        if ((s.sp & 1) != 0 && !s.haveWidth) { } // 너비 건너뛰기
                        s.nStems += s.sp / 2; s.haveWidth = true; s.sp = 0; break;
                    case 19: case 20: // hintmask / cntrmask
                        s.nStems += s.sp / 2; s.haveWidth = true; s.sp = 0;
                        p += (s.nStems + 7) / 8; break;
                    case 21: // rmoveto
                        i = s.sp > 2 && !s.haveWidth ? 1 : 0; s.haveWidth = true;
                        Move(s, st[i], st[i + 1]); s.sp = 0; break;
                    case 22: // hmoveto
                        i = s.sp > 1 && !s.haveWidth ? 1 : 0; s.haveWidth = true;
                        Move(s, st[i], 0); s.sp = 0; break;
                    case 4: // vmoveto
                        i = s.sp > 1 && !s.haveWidth ? 1 : 0; s.haveWidth = true;
                        Move(s, 0, st[i]); s.sp = 0; break;
                    case 5: // rlineto
                        for (i = 0; i + 1 < s.sp; i += 2) Line(s, st[i], st[i + 1]);
                        s.sp = 0; break;
                    case 6: case 7: // hlineto / vlineto
                        {
                            bool h = b0 == 6;
                            for (i = 0; i < s.sp; i++) { if (h) Line(s, st[i], 0); else Line(s, 0, st[i]); h = !h; }
                            s.sp = 0; break;
                        }
                    case 8: // rrcurveto
                        for (i = 0; i + 5 < s.sp; i += 6) Curve(s, st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]);
                        s.sp = 0; break;
                    case 24: // rcurveline
                        for (i = 0; i + 5 < s.sp - 2; i += 6) Curve(s, st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]);
                        Line(s, st[i], st[i + 1]); s.sp = 0; break;
                    case 25: // rlinecurve
                        for (i = 0; i + 1 < s.sp - 6; i += 2) Line(s, st[i], st[i + 1]);
                        Curve(s, st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]); s.sp = 0; break;
                    case 26: // vvcurveto
                        {
                            i = 0; float dx1 = 0;
                            if ((s.sp & 1) != 0) { dx1 = st[0]; i = 1; }
                            for (; i + 3 < s.sp; i += 4) { Curve(s, dx1, st[i], st[i + 1], st[i + 2], 0, st[i + 3]); dx1 = 0; }
                            s.sp = 0; break;
                        }
                    case 27: // hhcurveto
                        {
                            i = 0; float dy1 = 0;
                            if ((s.sp & 1) != 0) { dy1 = st[0]; i = 1; }
                            for (; i + 3 < s.sp; i += 4) { Curve(s, st[i], dy1, st[i + 1], st[i + 2], st[i + 3], 0); dy1 = 0; }
                            s.sp = 0; break;
                        }
                    case 30: case 31: // vhcurveto / hvcurveto
                        {
                            bool h = b0 == 31;
                            for (i = 0; i + 3 < s.sp; i += 4)
                            {
                                bool last = i + 4 >= s.sp - 1;
                                float ex = last && s.sp - i == 5 ? st[i + 4] : 0;
                                if (h) Curve(s, st[i], 0, st[i + 1], st[i + 2], ex, st[i + 3]);
                                else Curve(s, 0, st[i], st[i + 1], st[i + 2], st[i + 3], ex);
                                h = !h;
                            }
                            s.sp = 0; break;
                        }
                    case 10: case 29: // callsubr / callgsubr
                        {
                            if (s.sp == 0) return;
                            var idx = b0 == 10 ? s.lsubrs : gsubrs;
                            if (idx == null) { s.sp = 0; break; }
                            int n = (int)st[--s.sp] + Bias(idx);
                            if (n >= 0 && n < idx.Length - 1) RunCs(idx[n], idx[n + 1], s, depth + 1);
                            break;
                        }
                    case 11: return; // return
                    case 14: // endchar
                        s.done = true; return;
                    case 12:
                        {
                            int b1 = d[p++];
                            float sx = s.x, sy = s.y;
                            if (b1 == 35 && s.sp >= 12) { Curve(s, st[0], st[1], st[2], st[3], st[4], st[5]); Curve(s, st[6], st[7], st[8], st[9], st[10], st[11]); }
                            else if (b1 == 34 && s.sp >= 7) // hflex
                            {
                                Curve(s, st[0], 0, st[1], st[2], st[3], 0);
                                Curve(s, st[4], 0, st[5], -st[2], st[6], 0);
                            }
                            else if (b1 == 36 && s.sp >= 9) // hflex1
                            {
                                Curve(s, st[0], st[1], st[2], st[3], st[4], 0);
                                Curve(s, st[5], 0, st[6], st[7], st[8], sy - (s.y + st[7]));
                            }
                            else if (b1 == 37 && s.sp >= 11) // flex1
                            {
                                float dx = st[0] + st[2] + st[4] + st[6] + st[8], dy = st[1] + st[3] + st[5] + st[7] + st[9];
                                Curve(s, st[0], st[1], st[2], st[3], st[4], st[5]);
                                if (Math.Abs(dx) > Math.Abs(dy)) Curve(s, st[6], st[7], st[8], st[9], st[10], sy - (s.y + st[7] + st[9]));
                                else Curve(s, st[6], st[7], st[8], st[9], sx - (s.x + st[6] + st[8]), st[10]);
                            }
                            s.sp = 0; break;
                        }
                    default: s.sp = 0; break;
                }
            }
        }
    }
}
