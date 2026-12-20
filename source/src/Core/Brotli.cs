// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;

namespace DMNoteKeyViewer.Core
{
    /// <summary>Brotli 압축 풀기 (RFC 7932). woff2 글꼴용이라 속도보다 단순함을 골랐어요.</summary>
    public static class Brotli
    {
        static byte[] dict;
        static readonly object gate = new object();

        static byte[] Dict()
        {
            lock (gate)
            {
                if (dict != null) return dict;
                var comp = Convert.FromBase64String(BrotliData.DictDeflated);
                using (var ds = new DeflateStream(new MemoryStream(comp), CompressionMode.Decompress))
                using (var ms = new MemoryStream())
                {
                    ds.CopyTo(ms);
                    dict = ms.ToArray();
                }
                return dict;
            }
        }

        sealed class Bits
        {
            readonly byte[] d; int pos; readonly int end;
            ulong buf; int n;
            public Bits(byte[] d, int start, int len) { this.d = d; pos = start; end = Math.Min(d.Length, start + len); }
            void Fill() { while (n <= 56) { ulong b = pos < end ? d[pos] : 0UL; pos++; buf |= b << n; n += 8; } }
            public int Read(int k) { if (k == 0) return 0; if (n < k) Fill(); int v = (int)(buf & ((1UL << k) - 1)); buf >>= k; n -= k; return v; }
            public int Peek(int k) { if (n < k) Fill(); return (int)(buf & ((1UL << k) - 1)); }
            public void Skip(int k) { buf >>= k; n -= k; }
            public void Align() { int r = n & 7; buf >>= r; n -= r; }
            public int ReadByteAligned() { return Read(8); }
            public bool Over { get { return pos - n / 8 > end + 4; } }
        }

        /// <summary>표준 허프만 (길이 → 코드). 15비트까지, 앞 9비트 표 + 느린 길.</summary>
        sealed class Huff
        {
            const int TB = 9;
            int single = -1;
            short[] tSym; byte[] tLen;
            int[] lens, codes; int maxLen;
            System.Collections.Generic.List<int>[] longBy;

            public static Huff Build(int[] len, int count)
            {
                var h = new Huff();
                int nz = 0, last = 0, max = 0;
                for (int i = 0; i < count; i++) if (len[i] > 0) { nz++; last = i; if (len[i] > max) max = len[i]; }
                if (nz <= 1) { h.single = last; return h; }
                var bl = new int[max + 1];
                for (int i = 0; i < count; i++) if (len[i] > 0) bl[len[i]]++;
                var next = new int[max + 2];
                int code = 0;
                for (int b = 1; b <= max; b++) { code = (code + bl[b - 1]) << 1; next[b] = code; }
                h.lens = len; h.codes = new int[count]; h.maxLen = max;
                h.tSym = new short[1 << TB]; h.tLen = new byte[1 << TB];
                h.longBy = new System.Collections.Generic.List<int>[1 << TB];
                for (int s = 0; s < count; s++)
                {
                    int l = len[s]; if (l == 0) continue;
                    int c = next[l]++;
                    int rev = 0; for (int i = 0; i < l; i++) rev |= ((c >> i) & 1) << (l - 1 - i);
                    h.codes[s] = rev;
                    if (l <= TB) for (int r = rev; r < (1 << TB); r += 1 << l) { h.tSym[r] = (short)s; h.tLen[r] = (byte)l; }
                    else
                    {
                        int p = rev & ((1 << TB) - 1);
                        if (h.longBy[p] == null) h.longBy[p] = new System.Collections.Generic.List<int>();
                        h.longBy[p].Add(s);
                    }
                }
                return h;
            }

            public int Read(Bits br)
            {
                if (single >= 0) return single;
                int idx = br.Peek(TB);
                int l = tLen[idx];
                if (l > 0) { br.Skip(l); return tSym[idx]; }
                var cand = longBy[idx];
                if (cand != null)
                {
                    int v = br.Peek(maxLen);
                    foreach (int s in cand) { int sl = lens[s]; if ((v & ((1 << sl) - 1)) == codes[s]) { br.Skip(sl); return s; } }
                }
                throw new InvalidDataException("brotli: 허프만 코드 오류");
            }
        }

        static readonly int[] CodeLenOrder = { 1, 2, 3, 4, 0, 5, 17, 6, 16, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
        static readonly int[] ClPrefixLen = { 2, 2, 2, 3, 2, 2, 2, 4, 2, 2, 2, 3, 2, 2, 2, 4 };
        static readonly int[] ClPrefixVal = { 0, 4, 3, 2, 0, 4, 3, 1, 0, 4, 3, 2, 0, 4, 3, 5 };

        static readonly int[] InsBase = { 0, 1, 2, 3, 4, 5, 6, 8, 10, 14, 18, 26, 34, 50, 66, 98, 130, 194, 322, 578, 1090, 2114, 6210, 22594 };
        static readonly int[] InsExtra = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 7, 8, 9, 10, 12, 14, 24 };
        static readonly int[] CopyBase = { 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 18, 22, 30, 38, 54, 70, 102, 134, 198, 326, 582, 1094, 2118 };
        static readonly int[] CopyExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 7, 8, 9, 10, 24 };
        static readonly int[] BlBase = { 1, 5, 9, 13, 17, 25, 33, 41, 49, 65, 81, 97, 113, 145, 177, 209, 241, 305, 369, 497, 753, 1265, 2289, 4337, 8433, 16625 };
        static readonly int[] BlExtra = { 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 7, 8, 9, 10, 11, 12, 13, 24 };
        static readonly int[] CellIns = { 0, 0, 0, 0, 1, 1, 0, 2, 1, 2, 2 };
        static readonly int[] CellCopy = { 0, 1, 0, 1, 0, 1, 2, 0, 2, 1, 2 };

        static int Log2Floor(int v) { int r = -1; while (v > 0) { v >>= 1; r++; } return r; }

        static Huff ReadCode(Bits br, int alphabet)
        {
            var len = new int[alphabet];
            int hskip = br.Read(2);
            if (hskip == 1)
            {
                int abits = Log2Floor(alphabet - 1) + 1;
                int nsym = br.Read(2) + 1;
                var sym = new int[4];
                for (int i = 0; i < nsym; i++) { sym[i] = br.Read(abits); if (sym[i] >= alphabet) throw new InvalidDataException("brotli: 기호"); }
                if (nsym == 1) { len[sym[0]] = 1; return Huff.Build(len, alphabet); }
                if (nsym == 2) { len[sym[0]] = 1; len[sym[1]] = 1; }
                else if (nsym == 3) { len[sym[0]] = 1; len[sym[1]] = 2; len[sym[2]] = 2; }
                else
                {
                    if (br.Read(1) == 0) { for (int i = 0; i < 4; i++) len[sym[i]] = 2; }
                    else { len[sym[0]] = 1; len[sym[1]] = 2; len[sym[2]] = 3; len[sym[3]] = 3; }
                }
                return Huff.Build(len, alphabet);
            }
            var cl = new int[18];
            int space = 32, num = 0;
            for (int i = hskip; i < 18 && space > 0; i++)
            {
                int p = br.Peek(4);
                br.Skip(ClPrefixLen[p]);
                int v = ClPrefixVal[p];
                cl[CodeLenOrder[i]] = v;
                if (v != 0) { space -= 32 >> v; num++; }
            }
            var clh = Huff.Build(cl, 18);
            int sym2 = 0, prevLen = 8, repeat = 0, repeatLen = 0;
            int space2 = 32768;
            while (sym2 < alphabet && space2 > 0)
            {
                int c = clh.Read(br);
                if (c < 16)
                {
                    repeat = 0;
                    len[sym2++] = c;
                    if (c != 0) { prevLen = c; space2 -= 32768 >> c; }
                }
                else
                {
                    int extraBits = c == 16 ? 2 : 3;
                    int newLen = c == 16 ? prevLen : 0;
                    if (repeatLen != newLen) { repeat = 0; repeatLen = newLen; }
                    int old = repeat;
                    if (repeat > 0) repeat = (repeat - 2) << extraBits;
                    repeat += br.Read(extraBits) + 3;
                    int delta = repeat - old;
                    if (sym2 + delta > alphabet) throw new InvalidDataException("brotli: 길이 반복");
                    for (int i = 0; i < delta; i++) len[sym2++] = repeatLen;
                    if (repeatLen != 0) space2 -= delta * (32768 >> repeatLen);
                }
            }
            return Huff.Build(len, alphabet);
        }

        static int ReadVarLen(Bits br)
        {
            if (br.Read(1) == 0) return 1;
            int n = br.Read(3);
            if (n == 0) return 2;
            return (1 << n) + br.Read(n) + 1;
        }

        static int ReadBlockLen(Bits br, Huff h)
        {
            int s = h.Read(br);
            return BlBase[s] + br.Read(BlExtra[s]);
        }

        static int[] ReadContextMap(Bits br, int size, int ntrees)
        {
            var map = new int[size];
            if (ntrees < 2) return map;
            int rlemax = 0;
            if (br.Read(1) == 1) rlemax = br.Read(4) + 1;
            var h = ReadCode(br, ntrees + rlemax);
            for (int i = 0; i < size;)
            {
                int s = h.Read(br);
                if (s == 0) map[i++] = 0;
                else if (s <= rlemax)
                {
                    int reps = (1 << s) + br.Read(s);
                    for (int k = 0; k < reps; k++) { if (i >= size) throw new InvalidDataException("brotli: 문맥 지도"); map[i++] = 0; }
                }
                else map[i++] = s - rlemax;
            }
            if (br.Read(1) == 1)
            {
                var mtf = new int[256];
                for (int i = 0; i < 256; i++) mtf[i] = i;
                for (int i = 0; i < size; i++)
                {
                    int idx = map[i], v = mtf[idx];
                    map[i] = v;
                    for (; idx > 0; idx--) mtf[idx] = mtf[idx - 1];
                    mtf[0] = v;
                }
            }
            return map;
        }

        sealed class BlockState
        {
            public int N = 1, Type, Prev = 1, Len = 1 << 24;
            public Huff TypeCode, LenCode;
            public void Read(Bits br)
            {
                N = ReadVarLen(br);
                Type = 0; Prev = 1;
                if (N >= 2) { TypeCode = ReadCode(br, N + 2); LenCode = ReadCode(br, 26); Len = ReadBlockLen(br, LenCode); }
                else Len = 1 << 24;
            }
            public void Switch(Bits br)
            {
                int s = TypeCode.Read(br);
                int t = s == 0 ? Prev : s == 1 ? Type + 1 : s - 2;
                if (t >= N) t -= N;
                Prev = Type; Type = t;
                Len = ReadBlockLen(br, LenCode);
            }
        }

        public static byte[] Decompress(byte[] src, int offset, int length, int expectedSize)
        {
            var D = Dict();
            var br = new Bits(src, offset, length);
            var outp = new byte[Math.Max(16, expectedSize)];
            int pos = 0;
            int wbits;
            if (br.Read(1) == 0) wbits = 16;
            else
            {
                int n = br.Read(3);
                if (n != 0) wbits = 17 + n;
                else { int m = br.Read(3); if (m == 1) throw new InvalidDataException("brotli: 큰 창"); wbits = m != 0 ? 8 + m : 17; }
            }
            int maxBackward = (1 << wbits) - 16;
            int[] dist = { 16, 15, 11, 4 }; int dIdx = 3; // dist[dIdx] = 마지막
            Func<int, int> lastDist = k => dist[(dIdx - k + 4) & 3];
            bool last = false;
            while (!last)
            {
                last = br.Read(1) == 1;
                if (last && br.Read(1) == 1) break;
                int nib = br.Read(2);
                if (nib == 3)
                {
                    if (br.Read(1) != 0) throw new InvalidDataException("brotli: 예약 비트");
                    int skipBytes = br.Read(2), skip = 0;
                    for (int i = 0; i < skipBytes; i++) skip |= br.Read(8) << (8 * i);
                    if (skipBytes > 0) skip += 1;
                    br.Align();
                    for (int i = 0; i < skip; i++) br.Read(8);
                    continue;
                }
                int nibbles = nib + 4;
                int mlen = 0;
                for (int i = 0; i < nibbles; i++) mlen |= br.Read(4) << (4 * i);
                mlen += 1;
                if (pos + mlen > outp.Length) Array.Resize(ref outp, Math.Max(outp.Length * 2, pos + mlen));
                if (!last && br.Read(1) == 1)
                {
                    br.Align();
                    for (int i = 0; i < mlen; i++) outp[pos++] = (byte)br.Read(8);
                    continue;
                }
                var L = new BlockState(); L.Read(br);
                var I = new BlockState(); I.Read(br);
                var Dd = new BlockState(); Dd.Read(br);
                int npostfix = br.Read(2);
                int ndirect = br.Read(4) << npostfix;
                int postMask = (1 << npostfix) - 1;
                var cmode = new int[L.N];
                for (int i = 0; i < L.N; i++) cmode[i] = br.Read(2);
                int ntreesL = ReadVarLen(br);
                var cmapL = ReadContextMap(br, 64 * L.N, ntreesL);
                int ntreesD = ReadVarLen(br);
                var cmapD = ReadContextMap(br, 4 * Dd.N, ntreesD);
                var hL = new Huff[ntreesL]; for (int i = 0; i < ntreesL; i++) hL[i] = ReadCode(br, 256);
                var hI = new Huff[I.N]; for (int i = 0; i < I.N; i++) hI[i] = ReadCode(br, 704);
                int dAlpha = 16 + ndirect + (48 << npostfix);
                var hD = new Huff[ntreesD]; for (int i = 0; i < ntreesD; i++) hD[i] = ReadCode(br, dAlpha);

                int end = pos + mlen;
                while (pos < end)
                {
                    if (I.Len == 0) I.Switch(br);
                    I.Len--;
                    int cmd = hI[I.Type].Read(br);
                    int cell = cmd >> 6;
                    int insCode = (CellIns[cell] << 3) | ((cmd >> 3) & 7);
                    int copyCode = (CellCopy[cell] << 3) | (cmd & 7);
                    bool implicitZero = cmd < 128;
                    int ins = InsBase[insCode] + br.Read(InsExtra[insCode]);
                    int copy = CopyBase[copyCode] + br.Read(CopyExtra[copyCode]);
                    for (int i = 0; i < ins; i++)
                    {
                        if (L.Len == 0) L.Switch(br);
                        L.Len--;
                        int p1 = pos > 0 ? outp[pos - 1] : 0, p2 = pos > 1 ? outp[pos - 2] : 0;
                        int m = cmode[L.Type] << 9;
                        int ctx = BrotliData.ContextLut[m + p1] | BrotliData.ContextLut[m + 256 + p2];
                        int tree = cmapL[L.Type * 64 + ctx];
                        if (pos >= outp.Length) throw new InvalidDataException("brotli: 넘침");
                        outp[pos++] = (byte)hL[tree].Read(br);
                    }
                    if (pos >= end) break;
                    int distance;
                    bool push = true;
                    if (implicitZero) { distance = lastDist(0); push = false; }
                    else
                    {
                        if (Dd.Len == 0) Dd.Switch(br);
                        Dd.Len--;
                        int dctx = copy > 4 ? 3 : copy - 2;
                        int dcode = hD[cmapD[Dd.Type * 4 + dctx]].Read(br);
                        if (dcode < 16)
                        {
                            if (dcode == 0) push = false;
                            switch (dcode)
                            {
                                case 0: distance = lastDist(0); break;
                                case 1: distance = lastDist(1); break;
                                case 2: distance = lastDist(2); break;
                                case 3: distance = lastDist(3); break;
                                default:
                                    {
                                        int baseD = dcode < 10 ? lastDist(0) : lastDist(1);
                                        int k = (dcode - 4) % 6; // 0:-1 1:+1 2:-2 3:+2 4:-3 5:+3
                                        int[] off = { -1, 1, -2, 2, -3, 3 };
                                        distance = baseD + off[k];
                                        break;
                                    }
                            }
                            if (distance <= 0) throw new InvalidDataException("brotli: 거리");
                        }
                        else if (dcode < 16 + ndirect) distance = dcode - 15;
                        else
                        {
                            int x = dcode - ndirect - 16;
                            int hcode = x >> npostfix, lcode = x & postMask;
                            int nbits = 1 + (hcode >> 1);
                            int offset2 = ((2 + (hcode & 1)) << nbits) - 4;
                            distance = ((offset2 + br.Read(nbits)) << npostfix) + lcode + ndirect + 1;
                        }
                    }
                    int maxDist = Math.Min(pos, maxBackward);
                    if (distance > maxDist)
                    {
                        // 고정 사전 단어
                        if (copy < 4 || copy > 24) throw new InvalidDataException("brotli: 사전 길이");
                        int nb = BrotliData.SizeBits[copy];
                        int wid = distance - maxDist - 1;
                        int idx = wid & ((1 << nb) - 1), tid = wid >> nb;
                        if (tid >= 121) throw new InvalidDataException("brotli: 변환");
                        int wofs = BrotliData.Offsets[copy] + idx * copy;
                        int n = Transform(outp, ref pos, D, wofs, copy, tid, end);
                        if (n < 0) throw new InvalidDataException("brotli: 사전 넘침");
                    }
                    else
                    {
                        if (push) { dIdx = (dIdx + 1) & 3; dist[dIdx] = distance; }
                        if (pos + copy > end) throw new InvalidDataException("brotli: 복사 넘침");
                        for (int i = 0; i < copy; i++, pos++) outp[pos] = outp[pos - distance];
                    }
                    if (br.Over) throw new InvalidDataException("brotli: 데이터가 짧아요");
                }
            }
            if (pos != outp.Length) Array.Resize(ref outp, pos);
            return outp;
        }

        static int Transform(byte[] dst, ref int pos, byte[] D, int wofs, int len, int tid, int end)
        {
            var T = BrotliData.Transforms;
            int pre = BrotliData.PrefixSuffixMap[T[tid * 3]], type = T[tid * 3 + 1], suf = BrotliData.PrefixSuffixMap[T[tid * 3 + 2]];
            var ps = BrotliData.PrefixSuffix;
            int start = pos;
            int plen = ps[pre];
            for (int i = 0; i < plen; i++) { if (pos >= end) return -1; dst[pos++] = ps[pre + 1 + i]; }
            int w = wofs, l = len;
            if (type <= 9) l -= type;
            else if (type >= 12 && type <= 20) { int skip = type - 11; w += skip; l -= skip; }
            if (l < 0) l = 0;
            int ws = pos;
            for (int i = 0; i < l; i++) { if (pos >= end) return -1; dst[pos++] = D[w + i]; }
            if (type == 10 && l > 0) Upper(dst, ws);
            else if (type == 11)
            {
                int p = ws, rem = l;
                while (rem > 0) { int st = Upper(dst, p); p += st; rem -= st; }
            }
            int slen = ps[suf];
            for (int i = 0; i < slen; i++) { if (pos >= end) return -1; dst[pos++] = ps[suf + 1 + i]; }
            return pos - start;
        }

        static int Upper(byte[] p, int i)
        {
            if (p[i] < 0xC0) { if (p[i] >= 'a' && p[i] <= 'z') p[i] ^= 32; return 1; }
            if (p[i] < 0xE0) { if (i + 1 < p.Length) p[i + 1] ^= 32; return 2; }
            if (i + 2 < p.Length) p[i + 2] ^= 5;
            return 3;
        }
    }
}
