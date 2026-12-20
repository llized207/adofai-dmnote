// ADOFAI KeyViewer - Copyright (C) 2026 라이즈 llized
// 손실 압축 WebP(VP8 키프레임) 해독기. RFC 6386을 따르고, golang.org/x/image/vp8
// (BSD-3-Clause, Copyright 2009 The Go Authors)의 구조를 C#으로 옮겨 고쳤어요. 자세한 건 THIRD_PARTY_NOTICES.txt
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>VP8 키프레임 하나 → YUV 4:2:0 (가로세로 16의 배수로 넉넉히, 실제 크기는 W·H).</summary>
    internal sealed class Vp8
    {
        public int W, H;
        public byte[] Y, U, V;
        public int YStride, CStride;

        // ── 산술 복호기 ──
        sealed class Part
        {
            byte[] buf; int r, end;
            uint rangeM1, bits; int nBits;
            public bool Eof;

            static readonly byte[] LutShift = new byte[127];
            static readonly byte[] LutRangeM1 = new byte[127];
            static Part()
            {
                // rangeM1 < 127 이면 127 이상이 될 때까지 왼쪽으로 밀어요
                for (int v = 0; v < 127; v++)
                {
                    int s = 0, x = v;
                    while (x < 127) { x = (x << 1) | 1; s++; }
                    LutShift[v] = (byte)s; LutRangeM1[v] = (byte)x;
                }
            }

            public void Init(byte[] b, int off, int len) { buf = b; r = off; end = off + len; rangeM1 = 254; bits = 0; nBits = 0; Eof = false; }

            public bool Bit(int prob)
            {
                if (nBits < 8)
                {
                    if (r >= end) { Eof = true; return false; }
                    bits |= (uint)buf[r] << (8 - nBits);
                    r++; nBits += 8;
                }
                uint split = ((rangeM1 * (uint)prob) >> 8) + 1;
                bool bit = bits >= split << 8;
                if (bit) { rangeM1 -= split; bits -= split << 8; }
                else rangeM1 = split - 1;
                if (rangeM1 < 127)
                {
                    int sh = LutShift[rangeM1];
                    rangeM1 = LutRangeM1[rangeM1];
                    bits <<= sh; nBits -= sh;
                }
                return bit;
            }

            public uint Uint(int prob, int n)
            {
                uint u = 0;
                while (n > 0) { n--; if (Bit(prob)) u |= 1u << n; }
                return u;
            }

            public int Int(int prob, int n) { int u = (int)Uint(prob, n); return Bit(prob) ? -u : u; }
            public int OptInt(int prob, int n) { return Bit(prob) ? Int(prob, n) : 0; }
        }

        const int Uniform = 128;
        const int PlaneY1WithY2 = 0, PlaneY2 = 1, PlaneUV = 2, PlaneY1SansY2 = 3;
        const int PDC = 0, PTM = 1, PVE = 2, PHE = 3, PRD = 4, PVR = 5, PLD = 6, PVL = 7, PHD = 8, PHU = 9, PDCTop = 10, PDCLeft = 11, PDCTopLeft = 12;
        static readonly byte[] Bands = { 0, 1, 2, 3, 6, 4, 5, 6, 6, 6, 6, 6, 6, 6, 6, 7, 0 };
        static readonly byte[] Zigzag = { 0, 1, 4, 8, 5, 2, 3, 6, 9, 12, 13, 10, 7, 11, 14, 15 };
        static readonly byte[][] Cat3456 = {
            new byte[] { 173, 148, 140, 0 },
            new byte[] { 176, 155, 140, 135, 0 },
            new byte[] { 180, 157, 141, 134, 130, 0 },
            new byte[] { 254, 254, 243, 230, 196, 177, 153, 140, 133, 130, 129, 0 },
        };
        static readonly ushort[] DqDC = {
            4, 5, 6, 7, 8, 9, 10, 10, 11, 12, 13, 14, 15, 16, 17, 17, 18, 19, 20, 20, 21, 21, 22, 22, 23, 23, 24, 25, 25, 26, 27, 28,
            29, 30, 31, 32, 33, 34, 35, 36, 37, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58,
            59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89,
            91, 93, 95, 96, 98, 100, 101, 102, 104, 106, 108, 110, 112, 114, 116, 118, 122, 124, 126, 128, 130, 132, 134, 136, 138, 140, 143, 145, 148, 151, 154, 157 };
        static readonly ushort[] DqAC = {
            4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35,
            36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 60, 62, 64, 66, 68, 70, 72, 74, 76,
            78, 80, 82, 84, 86, 88, 90, 92, 94, 96, 98, 100, 102, 104, 106, 108, 110, 112, 114, 116, 119, 122, 125, 128, 131, 134, 137, 140, 143, 146, 149, 152,
            155, 158, 161, 164, 167, 170, 173, 177, 181, 185, 189, 193, 197, 201, 205, 209, 213, 217, 221, 225, 229, 234, 239, 245, 249, 254, 259, 264, 269, 274, 279, 284 };

        struct Quant { public int Y1Dc, Y1Ac, Y2Dc, Y2Ac, UvDc, UvAc; }
        struct FParam { public int Level, ILevel, HLevel; public bool Inner; }
        struct MB { public byte P0, P1, P2, P3; public int NzMask, NzY16; }

        // 상태
        int mbw, mbh;
        readonly Part fp = new Part();
        readonly Part[] op = { new Part(), new Part(), new Part(), new Part(), new Part(), new Part(), new Part(), new Part() };
        int nOP;
        bool useSegment, updateMap, relativeDelta;
        readonly int[] segQ = new int[4], segF = new int[4], segProb = { 255, 255, 255 };
        bool simple, useLFDelta; int fLevel, sharpness;
        readonly int[] refLF = new int[4], modeLF = new int[4];
        readonly Quant[] quant = new Quant[4];
        readonly byte[] tp = new byte[1056];
        bool useSkipProb; int skipProb;
        readonly FParam[] fparams = new FParam[8]; // [segment*2 + (i4x4 ? 1 : 0)]
        FParam[] perMB;
        int segment;
        MB left; MB[] up;
        int nzDCMask, nzACMask;
        bool predY16Mode; int predY16, predC8;
        readonly int[] predY4 = new int[16];
        readonly short[] coeff = new short[400];
        readonly byte[] ybr = new byte[26 * 32];

        const int BCoeff = 256, RCoeff = 256 + 64, WhtCoeff = 384;
        const int YX = 8, YY = 1, BX = 8, BY = 18, RX = 24, RY = 18;

        public static Vp8 Decode(byte[] d, int off, int len)
        {
            var v = new Vp8();
            v.Run(d, off, len);
            return v;
        }

        static int Clip(int x, int lo, int hi) { return x < lo ? lo : x > hi ? hi : x; }

        void Run(byte[] d, int off, int len)
        {
            int end = off + len;
            if (len < 10) throw new FormatException("VP8: 너무 짧아요");
            int b0 = d[off], b1 = d[off + 1], b2 = d[off + 2];
            bool key = (b0 & 1) == 0;
            int firstLen = (b0 >> 5) | (b1 << 3) | (b2 << 11);
            if (!key) throw new FormatException("VP8: 키프레임이 아니에요");
            if (d[off + 3] != 0x9d || d[off + 4] != 0x01 || d[off + 5] != 0x2a) throw new FormatException("VP8: 형식 오류");
            W = (d[off + 7] & 0x3f) << 8 | d[off + 6];
            H = (d[off + 9] & 0x3f) << 8 | d[off + 8];
            if (W <= 0 || H <= 0) throw new FormatException("VP8: 크기 오류");
            mbw = (W + 15) >> 4; mbh = (H + 15) >> 4;
            YStride = 16 * mbw; CStride = 8 * mbw;
            Y = new byte[YStride * 16 * mbh]; U = new byte[CStride * 8 * mbh]; V = new byte[CStride * 8 * mbh];
            perMB = new FParam[mbw * mbh];
            up = new MB[mbw];
            Buffer.BlockCopy(Vp8Tables.DefaultTokenProb, 0, tp, 0, 1056);

            int pos = off + 10;
            if (pos + firstLen > end) throw new FormatException("VP8: 데이터가 짧아요");
            fp.Init(d, pos, firstLen);
            pos += firstLen;
            fp.Bit(Uniform); fp.Bit(Uniform); // 색 공간, 값 자르기
            ParseSegment();
            ParseFilter();
            // 나머지 파티션
            nOP = 1 << (int)fp.Uint(Uniform, 2);
            int nsz = 3 * (nOP - 1);
            if (pos + nsz > end) throw new FormatException("VP8: 데이터가 짧아요");
            int rest = end - pos - nsz;
            int p = pos + nsz;
            for (int i = 0; i < nOP; i++)
            {
                int pl = i < nOP - 1 ? d[pos + 3 * i] | d[pos + 3 * i + 1] << 8 | d[pos + 3 * i + 2] << 16 : rest;
                if (pl > rest) throw new FormatException("VP8: 데이터가 짧아요");
                op[i].Init(d, p, pl);
                p += pl; rest -= pl;
            }
            ParseQuant();
            fp.Bit(Uniform); // 확률 새로 고침 (키프레임 하나라 상관없어요)
            for (int i = 0; i < 1056; i++)
                if (fp.Bit(Vp8Tables.TokenProbUpdateProb[i])) tp[i] = (byte)fp.Uint(Uniform, 8);
            useSkipProb = fp.Bit(Uniform);
            if (useSkipProb) skipProb = (int)fp.Uint(Uniform, 8);

            for (int my = 0; my < mbh; my++)
            {
                left = new MB();
                for (int mx = 0; mx < mbw; mx++)
                {
                    bool skip = Reconstruct(mx, my);
                    var fs = fparams[segment * 2 + (predY16Mode ? 0 : 1)];
                    fs.Inner = fs.Inner || !skip;
                    perMB[mbw * my + mx] = fs;
                }
            }
            if (fLevel != 0) { if (simple) SimpleFilter(); else NormalFilter(); }
        }

        void ParseSegment()
        {
            useSegment = fp.Bit(Uniform);
            if (!useSegment) { updateMap = false; return; }
            updateMap = fp.Bit(Uniform);
            if (fp.Bit(Uniform))
            {
                relativeDelta = !fp.Bit(Uniform);
                for (int i = 0; i < 4; i++) segQ[i] = fp.OptInt(Uniform, 7);
                for (int i = 0; i < 4; i++) segF[i] = fp.OptInt(Uniform, 6);
            }
            if (!updateMap) return;
            for (int i = 0; i < 3; i++) segProb[i] = fp.Bit(Uniform) ? (int)fp.Uint(Uniform, 8) : 255;
        }

        void ParseFilter()
        {
            simple = fp.Bit(Uniform);
            fLevel = (int)fp.Uint(Uniform, 6);
            sharpness = (int)fp.Uint(Uniform, 3);
            useLFDelta = fp.Bit(Uniform);
            if (useLFDelta && fp.Bit(Uniform))
            {
                for (int i = 0; i < 4; i++) refLF[i] = fp.OptInt(Uniform, 6);
                for (int i = 0; i < 4; i++) modeLF[i] = fp.OptInt(Uniform, 6);
            }
            if (fLevel == 0) return;
            for (int i = 0; i < 4; i++)
            {
                int baseLevel = fLevel;
                if (useSegment) { baseLevel = segF[i]; if (relativeDelta) baseLevel += fLevel; }
                for (int j = 0; j < 2; j++)
                {
                    var pp = new FParam { Inner = j != 0 };
                    int level = baseLevel;
                    if (useLFDelta) { level += refLF[0]; if (j != 0) level += modeLF[0]; }
                    if (level <= 0) { pp.Level = 0; fparams[i * 2 + j] = pp; continue; }
                    if (level > 63) level = 63;
                    int il = level;
                    if (sharpness > 0)
                    {
                        il >>= sharpness > 4 ? 2 : 1;
                        if (il > 9 - sharpness) il = 9 - sharpness;
                    }
                    if (il < 1) il = 1;
                    pp.ILevel = il;
                    pp.Level = 2 * level + il;
                    pp.HLevel = level < 15 ? 0 : level < 40 ? 1 : 2;
                    fparams[i * 2 + j] = pp;
                }
            }
        }

        void ParseQuant()
        {
            int baseQ = (int)fp.Uint(Uniform, 7);
            int y1dc = fp.OptInt(Uniform, 4), y2dc = fp.OptInt(Uniform, 4), y2ac = fp.OptInt(Uniform, 4);
            int uvdc = fp.OptInt(Uniform, 4), uvac = fp.OptInt(Uniform, 4);
            for (int i = 0; i < 4; i++)
            {
                int q = baseQ;
                if (useSegment) q = relativeDelta ? q + segQ[i] : segQ[i];
                var qq = new Quant
                {
                    Y1Dc = DqDC[Clip(q + y1dc, 0, 127)],
                    Y1Ac = DqAC[Clip(q, 0, 127)],
                    Y2Dc = DqDC[Clip(q + y2dc, 0, 127)] * 2,
                    Y2Ac = DqAC[Clip(q + y2ac, 0, 127)] * 155 / 100,
                    UvDc = DqDC[Clip(q + uvdc, 0, 117)],
                    UvAc = DqAC[Clip(q + uvac, 0, 127)],
                };
                if (qq.Y2Ac < 8) qq.Y2Ac = 8;
                quant[i] = qq;
            }
        }

        // ── 매크로블록 ──
        bool Reconstruct(int mx, int my)
        {
            if (updateMap)
            {
                if (!fp.Bit(segProb[0])) segment = (int)fp.Uint(segProb[1], 1);
                else segment = (int)fp.Uint(segProb[2], 1) + 2;
            }
            bool skip = useSkipProb && fp.Bit(skipProb);
            Array.Clear(coeff, 0, coeff.Length);
            PrepareYBR(mx, my);
            predY16Mode = fp.Bit(145);
            if (predY16Mode) ParseY16(mx); else ParseY4(mx);
            ParseC8();
            if (!skip) skip = ParseResiduals(mx, my);
            else
            {
                if (predY16Mode) { left.NzY16 = 0; up[mx].NzY16 = 0; }
                left.NzMask = 0; up[mx].NzMask = 0;
                nzDCMask = 0; nzACMask = 0;
            }
            ReconstructMB(mx, my);
            for (int y = 0; y < 16; y++) Buffer.BlockCopy(ybr, (YY + y) * 32 + YX, Y, (my * 16 + y) * YStride + mx * 16, 16);
            for (int y = 0; y < 8; y++)
            {
                Buffer.BlockCopy(ybr, (BY + y) * 32 + BX, U, (my * 8 + y) * CStride + mx * 8, 8);
                Buffer.BlockCopy(ybr, (RY + y) * 32 + RX, V, (my * 8 + y) * CStride + mx * 8, 8);
            }
            return skip;
        }

        static byte GetP(MB m, int i) { return i == 0 ? m.P0 : i == 1 ? m.P1 : i == 2 ? m.P2 : m.P3; }
        static void SetP(ref MB m, int i, byte v) { if (i == 0) m.P0 = v; else if (i == 1) m.P1 = v; else if (i == 2) m.P2 = v; else m.P3 = v; }

        void ParseY16(int mx)
        {
            int p;
            if (!fp.Bit(156)) p = !fp.Bit(163) ? PDC : PVE;
            else p = !fp.Bit(128) ? PHE : PTM;
            for (int i = 0; i < 4; i++) { SetP(ref up[mx], i, (byte)p); SetP(ref left, i, (byte)p); }
            predY16 = p;
        }

        void ParseC8()
        {
            if (!fp.Bit(142)) predC8 = PDC;
            else if (!fp.Bit(114)) predC8 = PVE;
            else if (!fp.Bit(183)) predC8 = PHE;
            else predC8 = PTM;
        }

        void ParseY4(int mx)
        {
            var pr = Vp8Tables.PredProb;
            for (int j = 0; j < 4; j++)
            {
                int p = GetP(left, j);
                for (int i = 0; i < 4; i++)
                {
                    int o = (GetP(up[mx], i) * 10 + p) * 9;
                    if (!fp.Bit(pr[o])) p = PDC;
                    else if (!fp.Bit(pr[o + 1])) p = PTM;
                    else if (!fp.Bit(pr[o + 2])) p = PVE;
                    else if (!fp.Bit(pr[o + 3]))
                    {
                        if (!fp.Bit(pr[o + 4])) p = PHE;
                        else if (!fp.Bit(pr[o + 5])) p = PRD;
                        else p = PVR;
                    }
                    else if (!fp.Bit(pr[o + 6])) p = PLD;
                    else if (!fp.Bit(pr[o + 7])) p = PVL;
                    else if (!fp.Bit(pr[o + 8])) p = PHD;
                    else p = PHU;
                    predY4[j * 4 + i] = p;
                    SetP(ref up[mx], i, (byte)p);
                }
                SetP(ref left, j, (byte)p);
            }
        }

        static int Tp(int plane, int band, int ctx) { return ((plane * 8 + band) * 3 + ctx) * 11; }

        int Residuals4(Part r, int plane, int ctx, int q0, int q1, bool skipFirst, int cb)
        {
            int n = skipFirst ? 1 : 0;
            int p = Tp(plane, Bands[n], ctx);
            if (!r.Bit(tp[p])) return 0;
            while (n != 16)
            {
                n++;
                if (!r.Bit(tp[p + 1])) { p = Tp(plane, Bands[n], 0); continue; }
                uint v;
                if (!r.Bit(tp[p + 2])) { v = 1; p = Tp(plane, Bands[n], 1); }
                else
                {
                    if (!r.Bit(tp[p + 3]))
                    {
                        if (!r.Bit(tp[p + 4])) v = 2;
                        else v = 3 + r.Uint(tp[p + 5], 1);
                    }
                    else if (!r.Bit(tp[p + 6]))
                    {
                        if (!r.Bit(tp[p + 7])) v = 5 + r.Uint(159, 1);
                        else v = 7 + 2 * r.Uint(165, 1) + r.Uint(145, 1);
                    }
                    else
                    {
                        uint bb1 = r.Uint(tp[p + 8], 1);
                        uint bb0 = r.Uint(tp[p + 9 + (int)bb1], 1);
                        int cat = (int)(2 * bb1 + bb0);
                        var tab = Cat3456[cat];
                        v = 0;
                        for (int i = 0; tab[i] != 0; i++) { v *= 2; v += r.Uint(tab[i], 1); }
                        v += 3 + (8u << cat);
                    }
                    p = Tp(plane, Bands[n], 2);
                }
                int z = Zigzag[n - 1];
                int c = (int)v * (z > 0 ? q1 : q0);
                if (r.Bit(Uniform)) c = -c;
                coeff[cb + z] = (short)c;
                if (n == 16 || !r.Bit(tp[p])) return 1;
            }
            return 1;
        }

        static int Pack(int[] x, int shift) { return (x[0] | x[1] << 1 | x[2] << 2 | x[3] << 3) << shift; }
        static void Unpack(int m, int[] o) { o[0] = m & 1; o[1] = (m >> 1) & 1; o[2] = (m >> 2) & 1; o[3] = (m >> 3) & 1; }
        readonly int[] lnz = new int[4], unz = new int[4], nzDC = new int[4], nzAC = new int[4];

        bool ParseResiduals(int mx, int my)
        {
            var part = op[my & (nOP - 1)];
            int plane = PlaneY1SansY2;
            var q = quant[segment];
            if (predY16Mode)
            {
                int nz = Residuals4(part, PlaneY2, left.NzY16 + up[mx].NzY16, q.Y2Dc, q.Y2Ac, false, WhtCoeff);
                left.NzY16 = nz; up[mx].NzY16 = nz;
                InverseWHT16();
                plane = PlaneY1WithY2;
            }
            int dcMask = 0, acMask = 0, cb = 0;
            Unpack(left.NzMask & 0x0f, lnz);
            Unpack(up[mx].NzMask & 0x0f, unz);
            for (int y = 0; y < 4; y++)
            {
                int nz = lnz[y];
                for (int x = 0; x < 4; x++)
                {
                    nz = Residuals4(part, plane, nz + unz[x], q.Y1Dc, q.Y1Ac, predY16Mode, cb);
                    unz[x] = nz; nzAC[x] = nz; nzDC[x] = coeff[cb] != 0 ? 1 : 0;
                    cb += 16;
                }
                lnz[y] = nz;
                dcMask |= Pack(nzDC, y * 4);
                acMask |= Pack(nzAC, y * 4);
            }
            int lMask = Pack(lnz, 0), uMask = Pack(unz, 0);
            Unpack(left.NzMask >> 4, lnz);
            Unpack(up[mx].NzMask >> 4, unz);
            for (int c = 0; c < 4; c += 2)
            {
                for (int y = 0; y < 2; y++)
                {
                    int nz = lnz[y + c];
                    for (int x = 0; x < 2; x++)
                    {
                        nz = Residuals4(part, PlaneUV, nz + unz[x + c], q.UvDc, q.UvAc, false, cb);
                        unz[x + c] = nz; nzAC[y * 2 + x] = nz; nzDC[y * 2 + x] = coeff[cb] != 0 ? 1 : 0;
                        cb += 16;
                    }
                    lnz[y + c] = nz;
                }
                dcMask |= Pack(nzDC, 16 + c * 2);
                acMask |= Pack(nzAC, 16 + c * 2);
            }
            lMask |= Pack(lnz, 4); uMask |= Pack(unz, 4);
            left.NzMask = lMask & 0xff; up[mx].NzMask = uMask & 0xff;
            nzDCMask = dcMask; nzACMask = acMask;
            return dcMask == 0 && acMask == 0;
        }

        void PrepareYBR(int mx, int my)
        {
            var b = ybr;
            if (mx == 0)
            {
                for (int y = 0; y < 17; y++) b[y * 32 + 7] = 0x81;
                for (int y = 17; y < 26; y++) { b[y * 32 + 7] = 0x81; b[y * 32 + 23] = 0x81; }
            }
            else
            {
                for (int y = 0; y < 17; y++) b[y * 32 + 7] = b[y * 32 + 23];
                for (int y = 17; y < 26; y++) { b[y * 32 + 7] = b[y * 32 + 15]; b[y * 32 + 23] = b[y * 32 + 31]; }
            }
            if (my == 0)
            {
                for (int x = 7; x < 28; x++) b[x] = 0x7f;
                for (int x = 7; x < 16; x++) b[17 * 32 + x] = 0x7f;
                for (int x = 23; x < 32; x++) b[17 * 32 + x] = 0x7f;
            }
            else
            {
                int yr = (16 * my - 1) * YStride + 16 * mx;
                for (int i = 0; i < 16; i++) b[8 + i] = Y[yr + i];
                int cr = (8 * my - 1) * CStride + 8 * mx;
                for (int i = 0; i < 8; i++) { b[17 * 32 + 8 + i] = U[cr + i]; b[17 * 32 + 24 + i] = V[cr + i]; }
                if (mx == mbw - 1) for (int i = 16; i < 20; i++) b[8 + i] = Y[yr + 15];
                else for (int i = 16; i < 20; i++) b[8 + i] = Y[yr + i];
            }
            for (int y = 4; y < 16; y += 4)
                for (int k = 24; k < 28; k++) b[y * 32 + k] = b[k];
        }

        static int CheckTopLeft(int mx, int my, int p)
        {
            if (p != PDC) return p;
            if (mx == 0) return my == 0 ? PDCTopLeft : PDCLeft;
            return my == 0 ? PDCTop : PDC;
        }

        void ReconstructMB(int mx, int my)
        {
            if (predY16Mode)
            {
                Pred(16, CheckTopLeft(mx, my, predY16), 1, 8);
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++) Idct(j, i);
            }
            else
            {
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++) { Pred4(predY4[j * 4 + i], 4 * j + 1, 4 * i + 8); Idct(j, i); }
            }
            int pc = CheckTopLeft(mx, my, predC8);
            Pred(8, pc, BY, BX);
            if ((nzACMask & 0x0f0000) != 0) Idct8(BY, BX, BCoeff, false);
            else if ((nzDCMask & 0x0f0000) != 0) Idct8(BY, BX, BCoeff, true);
            Pred(8, pc, RY, RX);
            if ((nzACMask & 0xf00000) != 0) Idct8(RY, RX, RCoeff, false);
            else if ((nzDCMask & 0xf00000) != 0) Idct8(RY, RX, RCoeff, true);
        }

        void Idct(int j, int i)
        {
            int n = 4 * j + i, mask = 1 << n;
            if ((nzACMask & mask) != 0) Idct4(4 * j + 1, 4 * i + 8, 16 * n);
            else if ((nzDCMask & mask) != 0) Idct4DC(4 * j + 1, 4 * i + 8, 16 * n);
        }

        void Idct8(int y, int x, int cb, bool dcOnly)
        {
            for (int k = 0; k < 4; k++)
            {
                int yy = y + (k >> 1) * 4, xx = x + (k & 1) * 4;
                if (dcOnly) Idct4DC(yy, xx, cb + k * 16); else Idct4(yy, xx, cb + k * 16);
            }
        }

        static byte C8(int v) { return v < 0 ? (byte)0 : v > 255 ? (byte)255 : (byte)v; }

        readonly int[] m16 = new int[16];
        void Idct4(int y, int x, int cb)
        {
            const int c1 = 85627, c2 = 35468;
            var m = m16;
            for (int i = 0; i < 4; i++)
            {
                int a = coeff[cb + i] + coeff[cb + i + 8];
                int b = coeff[cb + i] - coeff[cb + i + 8];
                int c = ((coeff[cb + i + 4] * c2) >> 16) - ((coeff[cb + i + 12] * c1) >> 16);
                int d = ((coeff[cb + i + 4] * c1) >> 16) + ((coeff[cb + i + 12] * c2) >> 16);
                m[i * 4 + 0] = a + d; m[i * 4 + 1] = b + c; m[i * 4 + 2] = b - c; m[i * 4 + 3] = a - d;
            }
            for (int j = 0; j < 4; j++)
            {
                int dc = m[0 * 4 + j] + 4;
                int a = dc + m[2 * 4 + j];
                int b = dc - m[2 * 4 + j];
                int c = ((m[1 * 4 + j] * c2) >> 16) - ((m[3 * 4 + j] * c1) >> 16);
                int d = ((m[1 * 4 + j] * c1) >> 16) + ((m[3 * 4 + j] * c2) >> 16);
                int o = (y + j) * 32 + x;
                ybr[o] = C8(ybr[o] + ((a + d) >> 3));
                ybr[o + 1] = C8(ybr[o + 1] + ((b + c) >> 3));
                ybr[o + 2] = C8(ybr[o + 2] + ((b - c) >> 3));
                ybr[o + 3] = C8(ybr[o + 3] + ((a - d) >> 3));
            }
        }

        void Idct4DC(int y, int x, int cb)
        {
            int dc = (coeff[cb] + 4) >> 3;
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++) { int o = (y + j) * 32 + x + i; ybr[o] = C8(ybr[o] + dc); }
        }

        void InverseWHT16()
        {
            var m = m16;
            for (int i = 0; i < 4; i++)
            {
                int a0 = coeff[384 + i] + coeff[384 + 12 + i];
                int a1 = coeff[384 + 4 + i] + coeff[384 + 8 + i];
                int a2 = coeff[384 + 4 + i] - coeff[384 + 8 + i];
                int a3 = coeff[384 + i] - coeff[384 + 12 + i];
                m[i] = a0 + a1; m[8 + i] = a0 - a1; m[4 + i] = a3 + a2; m[12 + i] = a3 - a2;
            }
            int o = 0;
            for (int i = 0; i < 4; i++)
            {
                int dc = m[i * 4] + 3;
                int a0 = dc + m[3 + i * 4];
                int a1 = m[1 + i * 4] + m[2 + i * 4];
                int a2 = m[1 + i * 4] - m[2 + i * 4];
                int a3 = dc - m[3 + i * 4];
                coeff[o] = (short)((a0 + a1) >> 3);
                coeff[o + 16] = (short)((a3 + a2) >> 3);
                coeff[o + 32] = (short)((a0 - a1) >> 3);
                coeff[o + 48] = (short)((a3 - a2) >> 3);
                o += 64;
            }
        }

        // ── 예측 ──
        byte G(int y, int x) { return ybr[y * 32 + x]; }
        void S(int y, int x, int v) { ybr[y * 32 + x] = (byte)v; }

        /// <summary>16×16 또는 8×8 (DC·TM·VE·HE와 가장자리 DC).</summary>
        void Pred(int n, int mode, int y, int x)
        {
            int sh = n == 16 ? 4 : 3;
            switch (mode)
            {
                case PDC:
                    {
                        int sum = n;
                        for (int i = 0; i < n; i++) sum += G(y - 1, x + i) + G(y + i, x - 1);
                        Fill(n, y, x, sum >> (sh + 1));
                        break;
                    }
                case PTM:
                    {
                        int d0 = -G(y - 1, x - 1);
                        for (int j = 0; j < n; j++)
                        {
                            int d1 = d0 + G(y + j, x - 1);
                            for (int i = 0; i < n; i++) S(y + j, x + i, Clip(d1 + G(y - 1, x + i), 0, 255));
                        }
                        break;
                    }
                case PVE:
                    for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) S(y + j, x + i, G(y - 1, x + i));
                    break;
                case PHE:
                    for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) S(y + j, x + i, G(y + j, x - 1));
                    break;
                case PDCTop: // 위가 없어요: 왼쪽만
                    {
                        int sum = n >> 1;
                        for (int j = 0; j < n; j++) sum += G(y + j, x - 1);
                        Fill(n, y, x, sum >> sh);
                        break;
                    }
                case PDCLeft: // 왼쪽이 없어요: 위만
                    {
                        int sum = n >> 1;
                        for (int i = 0; i < n; i++) sum += G(y - 1, x + i);
                        Fill(n, y, x, sum >> sh);
                        break;
                    }
                default: Fill(n, y, x, 0x80); break;
            }
        }

        void Fill(int n, int y, int x, int v) { for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) S(y + j, x + i, v); }

        static int Avg3(int a, int b, int c) { return (a + 2 * b + c + 2) >> 2; }
        static int Avg2(int a, int b) { return (a + b + 1) >> 1; }

        void Pred4(int mode, int y, int x)
        {
            int A = G(y - 1, x - 1);
            int t0 = G(y - 1, x), t1 = G(y - 1, x + 1), t2 = G(y - 1, x + 2), t3 = G(y - 1, x + 3);
            int t4 = G(y - 1, x + 4), t5 = G(y - 1, x + 5), t6 = G(y - 1, x + 6), t7 = G(y - 1, x + 7);
            int l0 = G(y, x - 1), l1 = G(y + 1, x - 1), l2 = G(y + 2, x - 1), l3 = G(y + 3, x - 1);
            switch (mode)
            {
                case PDC:
                    Fill(4, y, x, (t0 + t1 + t2 + t3 + l0 + l1 + l2 + l3 + 4) >> 3);
                    break;
                case PTM:
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++) S(y + j, x + i, Clip(G(y + j, x - 1) - A + G(y - 1, x + i), 0, 255));
                    break;
                case PVE:
                    {
                        int a = Avg3(A, t0, t1), b = Avg3(t0, t1, t2), c = Avg3(t1, t2, t3), d = Avg3(t2, t3, t4);
                        for (int j = 0; j < 4; j++) { S(y + j, x, a); S(y + j, x + 1, b); S(y + j, x + 2, c); S(y + j, x + 3, d); }
                        break;
                    }
                case PHE:
                    {
                        int r0 = Avg3(A, l0, l1), r1 = Avg3(l0, l1, l2), r2 = Avg3(l1, l2, l3), r3 = Avg3(l2, l3, l3);
                        for (int i = 0; i < 4; i++) { S(y, x + i, r0); S(y + 1, x + i, r1); S(y + 2, x + i, r2); S(y + 3, x + i, r3); }
                        break;
                    }
                case PRD:
                    {
                        // 왼쪽 아래 → 왼쪽 위 → 위 오른쪽 순서의 테두리 e[0..8] = l3 l2 l1 l0 A t0 t1 t2 t3
                        int[] e = { l3, l2, l1, l0, A, t0, t1, t2, t3 };
                        for (int j = 0; j < 4; j++)
                            for (int i = 0; i < 4; i++)
                            {
                                int k = 4 - j + i; // 가운데 칸
                                S(y + j, x + i, Avg3(e[k - 1], e[k], e[k + 1]));
                            }
                        break;
                    }
                case PVR:
                    {
                        int ab = Avg2(A, t0), bc = Avg2(t0, t1), cd = Avg2(t1, t2), de = Avg2(t2, t3);
                        int rqp = Avg3(l2, l1, l0), qpa = Avg3(l1, l0, A), pab = Avg3(l0, A, t0);
                        int abc = Avg3(A, t0, t1), bcd = Avg3(t0, t1, t2), cde = Avg3(t1, t2, t3);
                        Row(y, x, ab, bc, cd, de); Row(y + 1, x, pab, abc, bcd, cde);
                        Row(y + 2, x, qpa, ab, bc, cd); Row(y + 3, x, rqp, pab, abc, bcd);
                        break;
                    }
                case PLD:
                    {
                        int abc = Avg3(t0, t1, t2), bcd = Avg3(t1, t2, t3), cde = Avg3(t2, t3, t4), def = Avg3(t3, t4, t5);
                        int efg = Avg3(t4, t5, t6), fgh = Avg3(t5, t6, t7), ghh = Avg3(t6, t7, t7);
                        Row(y, x, abc, bcd, cde, def); Row(y + 1, x, bcd, cde, def, efg);
                        Row(y + 2, x, cde, def, efg, fgh); Row(y + 3, x, def, efg, fgh, ghh);
                        break;
                    }
                case PVL:
                    {
                        int ab = Avg2(t0, t1), bc = Avg2(t1, t2), cd = Avg2(t2, t3), de = Avg2(t3, t4);
                        int abc = Avg3(t0, t1, t2), bcd = Avg3(t1, t2, t3), cde = Avg3(t2, t3, t4), def = Avg3(t3, t4, t5);
                        int efg = Avg3(t4, t5, t6), fgh = Avg3(t5, t6, t7);
                        Row(y, x, ab, bc, cd, de); Row(y + 1, x, abc, bcd, cde, def);
                        Row(y + 2, x, bc, cd, de, efg); Row(y + 3, x, bcd, cde, def, fgh);
                        break;
                    }
                case PHD:
                    {
                        int sr = Avg2(l3, l2), rq = Avg2(l2, l1), qp = Avg2(l1, l0), pa = Avg2(l0, A);
                        int srq = Avg3(l3, l2, l1), rqp = Avg3(l2, l1, l0), qpa = Avg3(l1, l0, A), pab = Avg3(l0, A, t0);
                        int abc = Avg3(A, t0, t1), bcd = Avg3(t0, t1, t2);
                        Row(y, x, pa, pab, abc, bcd); Row(y + 1, x, qp, qpa, pa, pab);
                        Row(y + 2, x, rq, rqp, qp, qpa); Row(y + 3, x, sr, srq, rq, rqp);
                        break;
                    }
                default: // PHU
                    {
                        int pq = Avg2(l0, l1), qr = Avg2(l1, l2), rs = Avg2(l2, l3);
                        int pqr = Avg3(l0, l1, l2), qrs = Avg3(l1, l2, l3), rss = Avg3(l2, l3, l3), sss = l3;
                        Row(y, x, pq, pqr, qr, qrs); Row(y + 1, x, qr, qrs, rs, rss);
                        Row(y + 2, x, rs, rss, sss, sss); Row(y + 3, x, sss, sss, sss, sss);
                        break;
                    }
            }
        }

        void Row(int y, int x, int a, int b, int c, int d) { int o = y * 32 + x; ybr[o] = (byte)a; ybr[o + 1] = (byte)b; ybr[o + 2] = (byte)c; ybr[o + 3] = (byte)d; }

        // ── 고리 필터 ──
        static int Abs(int x) { return x < 0 ? -x : x; }
        static int C15(int x) { return x < -16 ? -16 : x > 15 ? 15 : x; }
        static int C127(int x) { return x < -128 ? -128 : x > 127 ? 127 : x; }

        static void Filter2(byte[] pix, int level, int index, int iStep, int jStep)
        {
            for (int n = 16; n > 0; n--, index += iStep)
            {
                int p1 = pix[index - 2 * jStep], p0 = pix[index - jStep], q0 = pix[index], q1 = pix[index + jStep];
                if ((Abs(p0 - q0) << 1) + (Abs(p1 - q1) >> 1) > level) continue;
                int a = 3 * (q0 - p0) + C127(p1 - q1);
                int a1 = C15((a + 4) >> 3), a2 = C15((a + 3) >> 3);
                pix[index - jStep] = C8(p0 + a2);
                pix[index] = C8(q0 - a1);
            }
        }

        static void Filter246(byte[] pix, int n, int level, int il, int hl, int index, int iStep, int jStep, bool fourNotSix)
        {
            for (; n > 0; n--, index += iStep)
            {
                int p3 = pix[index - 4 * jStep], p2 = pix[index - 3 * jStep], p1 = pix[index - 2 * jStep], p0 = pix[index - jStep];
                int q0 = pix[index], q1 = pix[index + jStep], q2 = pix[index + 2 * jStep], q3 = pix[index + 3 * jStep];
                if ((Abs(p0 - q0) << 1) + (Abs(p1 - q1) >> 1) > level) continue;
                if (Abs(p3 - p2) > il || Abs(p2 - p1) > il || Abs(p1 - p0) > il || Abs(q1 - q0) > il || Abs(q2 - q1) > il || Abs(q3 - q2) > il) continue;
                if (Abs(p1 - p0) > hl || Abs(q1 - q0) > hl)
                {
                    int a = 3 * (q0 - p0) + C127(p1 - q1);
                    int a1 = C15((a + 4) >> 3), a2 = C15((a + 3) >> 3);
                    pix[index - jStep] = C8(p0 + a2);
                    pix[index] = C8(q0 - a1);
                }
                else if (fourNotSix)
                {
                    int a = 3 * (q0 - p0);
                    int a1 = C15((a + 4) >> 3), a2 = C15((a + 3) >> 3), a3 = (a1 + 1) >> 1;
                    pix[index - 2 * jStep] = C8(p1 + a3);
                    pix[index - jStep] = C8(p0 + a2);
                    pix[index] = C8(q0 - a1);
                    pix[index + jStep] = C8(q1 - a3);
                }
                else
                {
                    int a = C127(3 * (q0 - p0) + C127(p1 - q1));
                    int a1 = (27 * a + 63) >> 7, a2 = (18 * a + 63) >> 7, a3 = (9 * a + 63) >> 7;
                    pix[index - 3 * jStep] = C8(p2 + a3);
                    pix[index - 2 * jStep] = C8(p1 + a2);
                    pix[index - jStep] = C8(p0 + a1);
                    pix[index] = C8(q0 - a1);
                    pix[index + jStep] = C8(q1 - a2);
                    pix[index + 2 * jStep] = C8(q2 - a3);
                }
            }
        }

        void SimpleFilter()
        {
            for (int my = 0; my < mbh; my++)
                for (int mx = 0; mx < mbw; mx++)
                {
                    var f = perMB[mbw * my + mx];
                    if (f.Level == 0) continue;
                    int l = f.Level, yi = (my * YStride + mx) * 16;
                    if (mx > 0) Filter2(Y, l + 4, yi, YStride, 1);
                    if (f.Inner) { Filter2(Y, l, yi + 4, YStride, 1); Filter2(Y, l, yi + 8, YStride, 1); Filter2(Y, l, yi + 12, YStride, 1); }
                    if (my > 0) Filter2(Y, l + 4, yi, 1, YStride);
                    if (f.Inner) { Filter2(Y, l, yi + YStride * 4, 1, YStride); Filter2(Y, l, yi + YStride * 8, 1, YStride); Filter2(Y, l, yi + YStride * 12, 1, YStride); }
                }
        }

        void NormalFilter()
        {
            for (int my = 0; my < mbh; my++)
                for (int mx = 0; mx < mbw; mx++)
                {
                    var f = perMB[mbw * my + mx];
                    if (f.Level == 0) continue;
                    int l = f.Level, il = f.ILevel, hl = f.HLevel;
                    int yi = (my * YStride + mx) * 16, ci = (my * CStride + mx) * 8;
                    if (mx > 0)
                    {
                        Filter246(Y, 16, l + 4, il, hl, yi, YStride, 1, false);
                        Filter246(U, 8, l + 4, il, hl, ci, CStride, 1, false);
                        Filter246(V, 8, l + 4, il, hl, ci, CStride, 1, false);
                    }
                    if (f.Inner)
                    {
                        Filter246(Y, 16, l, il, hl, yi + 4, YStride, 1, true);
                        Filter246(Y, 16, l, il, hl, yi + 8, YStride, 1, true);
                        Filter246(Y, 16, l, il, hl, yi + 12, YStride, 1, true);
                        Filter246(U, 8, l, il, hl, ci + 4, CStride, 1, true);
                        Filter246(V, 8, l, il, hl, ci + 4, CStride, 1, true);
                    }
                    if (my > 0)
                    {
                        Filter246(Y, 16, l + 4, il, hl, yi, 1, YStride, false);
                        Filter246(U, 8, l + 4, il, hl, ci, 1, CStride, false);
                        Filter246(V, 8, l + 4, il, hl, ci, 1, CStride, false);
                    }
                    if (f.Inner)
                    {
                        Filter246(Y, 16, l, il, hl, yi + YStride * 4, 1, YStride, true);
                        Filter246(Y, 16, l, il, hl, yi + YStride * 8, 1, YStride, true);
                        Filter246(Y, 16, l, il, hl, yi + YStride * 12, 1, YStride, true);
                        Filter246(U, 8, l, il, hl, ci + CStride * 4, 1, CStride, true);
                        Filter246(V, 8, l, il, hl, ci + CStride * 4, 1, CStride, true);
                    }
                }
        }

        // ── 색 바꾸기 (libwebp와 같은 BT.601, 색 신호는 부드럽게 늘려요) ──
        static int MultHi(int v, int c) { return (v * c) >> 8; }
        static int Clip8(int v) { return (v & ~16383) == 0 ? v >> 6 : v < 0 ? 0 : 255; }

        /// <summary>ARGB(a&lt;&lt;24|r&lt;&lt;16|g&lt;&lt;8|b) 픽셀들. alpha가 있으면 그 값, 없으면 255.</summary>
        public uint[] ToArgb(byte[] alpha)
        {
            var o = new uint[W * H];
            int cw = (W + 1) >> 1, ch = (H + 1) >> 1;
            for (int y = 0; y < H; y++)
            {
                int iy = y >> 1, jy = (y & 1) == 0 ? Math.Max(0, iy - 1) : Math.Min(ch - 1, iy + 1);
                for (int x = 0; x < W; x++)
                {
                    int ix = x >> 1, jx = (x & 1) == 0 ? Math.Max(0, ix - 1) : Math.Min(cw - 1, ix + 1);
                    int u = (9 * U[iy * CStride + ix] + 3 * U[iy * CStride + jx] + 3 * U[jy * CStride + ix] + U[jy * CStride + jx] + 8) >> 4;
                    int v = (9 * V[iy * CStride + ix] + 3 * V[iy * CStride + jx] + 3 * V[jy * CStride + ix] + V[jy * CStride + jx] + 8) >> 4;
                    int yy = MultHi(Y[y * YStride + x], 19077);
                    int r = Clip8(yy + MultHi(v, 26149) - 14234);
                    int g = Clip8(yy - MultHi(u, 6419) - MultHi(v, 13320) + 8708);
                    int b = Clip8(yy + MultHi(u, 33050) - 17685);
                    uint a = alpha != null ? alpha[y * W + x] : 255u;
                    o[y * W + x] = a << 24 | (uint)r << 16 | (uint)g << 8 | (uint)b;
                }
            }
            return o;
        }
    }
}
