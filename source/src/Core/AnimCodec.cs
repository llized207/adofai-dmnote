// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// GIF · WebP(무손실 VP8L, 움직이는 WebP 포함) 디코더. 순수 C#이라 어느 스레드에서나 돌아요.
    /// 결과는 첫 프레임을 담은 Img이고, 움직이면 Frames·Delays가 채워져요.
    /// 프레임이 많으면 메모리 예산(약 48MB)에 맞게 줄여서 담아요.
    /// </summary>
    public static class AnimCodec
    {
        const long PixelBudget = 12L * 1000 * 1000;
        const int MaxFrames = 300;

        public static Img Decode(byte[] d)
        {
            if (d == null || d.Length < 12) return null;
            if (d[0] == 'G' && d[1] == 'I' && d[2] == 'F') return Gif.Decode(d);
            if (d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return WebP.Decode(d);
            return null;
        }

        /// <summary>프레임 모으기: 합성된 캔버스를 받아 필요하면 줄여서 보관.</summary>
        internal sealed class Builder
        {
            readonly int w, h, tw, th;
            readonly List<Img> frames = new List<Img>();
            readonly List<int> delays = new List<int>();
            readonly int step;   // 프레임이 너무 많으면 건너뛰기
            int seen, pendingDelay;

            public Builder(int w, int h, int frameCount)
            {
                this.w = w; this.h = h;
                frameCount = Math.Max(1, frameCount);
                step = Math.Max(1, (frameCount + MaxFrames - 1) / MaxFrames);
                int kept = (frameCount + step - 1) / step;
                double s = Math.Sqrt((double)PixelBudget / ((double)kept * w * h));
                if (s >= 1) { tw = w; th = h; }
                else { tw = Math.Max(1, (int)(w * s)); th = Math.Max(1, (int)(h * s)); }
            }

            public void Add(uint[] argb, int delayMs)
            {
                pendingDelay += delayMs;
                if (seen++ % step != 0 && frames.Count > 0) { delays[delays.Count - 1] += delayMs; pendingDelay = 0; return; }
                frames.Add(ToImg(argb));
                delays.Add(pendingDelay);
                pendingDelay = 0;
            }

            Img ToImg(uint[] argb)
            {
                var img = new Img { W = tw, H = th, Rgba = new byte[tw * th * 4] };
                if (tw == w && th == h)
                {
                    for (int i = 0; i < argb.Length; i++)
                    {
                        uint c = argb[i]; int o = i * 4;
                        img.Rgba[o] = (byte)(c >> 16); img.Rgba[o + 1] = (byte)(c >> 8); img.Rgba[o + 2] = (byte)c; img.Rgba[o + 3] = (byte)(c >> 24);
                    }
                    return img;
                }
                // 칸 평균 (알파 곱해서 평균, 테두리 번짐 방지)
                for (int y = 0; y < th; y++)
                {
                    int y0 = y * h / th, y1 = Math.Max(y0 + 1, (y + 1) * h / th);
                    for (int x = 0; x < tw; x++)
                    {
                        int x0 = x * w / tw, x1 = Math.Max(x0 + 1, (x + 1) * w / tw);
                        long r = 0, g = 0, b = 0, a = 0; int n = 0;
                        for (int yy = y0; yy < y1; yy++)
                            for (int xx = x0; xx < x1; xx++)
                            {
                                uint c = argb[yy * w + xx]; int al = (int)(c >> 24);
                                r += ((c >> 16) & 0xff) * al; g += ((c >> 8) & 0xff) * al; b += (c & 0xff) * al; a += al; n++;
                            }
                        int o = (y * tw + x) * 4;
                        if (a > 0) { img.Rgba[o] = (byte)(r / a); img.Rgba[o + 1] = (byte)(g / a); img.Rgba[o + 2] = (byte)(b / a); }
                        img.Rgba[o + 3] = (byte)(a / n);
                    }
                }
                return img;
            }

            static bool Same(byte[] a, byte[] b)
            {
                if (a.Length != b.Length) return false;
                for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
                return true;
            }

            public Img Build()
            {
                if (frames.Count == 0) return null;
                var first = frames[0];
                if (frames.Count == 1) return first;
                int total = 0;
                for (int i = 0; i < delays.Count; i++) { if (delays[i] <= 10) delays[i] = 100; total += delays[i]; }
                // 바로 앞과 똑같은 프레임은 시간만 합쳐요 (텍스처·메모리 아끼기, 보이는 건 같아요)
                int n = 1;
                for (int i = 1; i < frames.Count; i++)
                {
                    if (Same(frames[i].Rgba, frames[n - 1].Rgba)) { delays[n - 1] += delays[i]; continue; }
                    frames[n] = frames[i]; delays[n] = delays[i]; n++;
                }
                frames.RemoveRange(n, frames.Count - n); delays.RemoveRange(n, delays.Count - n);
                if (n == 1) return first;
                var res = new Img { W = first.W, H = first.H, Rgba = first.Rgba, Frames = frames.ToArray(), Delays = delays.ToArray(), TotalMs = total };
                return res;
            }
        }

        // ───────────────────────── GIF ─────────────────────────
        static class Gif
        {
            public static Img Decode(byte[] d)
            {
                int w = d[6] | d[7] << 8, h = d[8] | d[9] << 8;
                if (w <= 0 || h <= 0) return null;
                int flags = d[10];
                int pos = 13;
                uint[] gct = null;
                if ((flags & 0x80) != 0) { int n = 2 << (flags & 7); gct = Palette(d, pos, n); pos += n * 3; }
                int count = CountFrames(d, pos);
                var b = new Builder(w, h, count);
                var canvas = new uint[w * h];
                uint[] prev = null;
                int delay = 100, disposal = 0, trans = -1;
                while (pos < d.Length)
                {
                    int blk = d[pos++];
                    if (blk == 0x3B) break;
                    if (blk == 0x21)
                    {
                        int label = d[pos++];
                        if (label == 0xF9 && d[pos] >= 4)
                        {
                            int pf = d[pos + 1];
                            disposal = (pf >> 2) & 7;
                            delay = (d[pos + 2] | d[pos + 3] << 8) * 10;
                            trans = (pf & 1) != 0 ? d[pos + 4] : -1;
                        }
                        pos = SkipSub(d, pos);
                        continue;
                    }
                    if (blk != 0x2C) break;
                    int fx = d[pos] | d[pos + 1] << 8, fy = d[pos + 2] | d[pos + 3] << 8;
                    int fw = d[pos + 4] | d[pos + 5] << 8, fh = d[pos + 6] | d[pos + 7] << 8;
                    int lf = d[pos + 8];
                    pos += 9;
                    uint[] pal = gct;
                    if ((lf & 0x80) != 0) { int n = 2 << (lf & 7); pal = Palette(d, pos, n); pos += n * 3; }
                    bool interlace = (lf & 0x40) != 0;
                    int minCode = d[pos++];
                    var idx = Lzw(d, ref pos, minCode, fw * fh);
                    if (disposal == 3) prev = (uint[])canvas.Clone();
                    if (pal != null)
                    {
                        for (int i = 0; i < fh; i++)
                        {
                            int y = interlace ? InterlaceRow(i, fh) : i;
                            int cy = fy + y;
                            if (cy < 0 || cy >= h) continue;
                            for (int x = 0; x < fw; x++)
                            {
                                int cx = fx + x;
                                if (cx >= w) break;
                                int ci = idx[i * fw + x];
                                if (ci == trans || ci >= pal.Length) continue;
                                canvas[cy * w + cx] = pal[ci];
                            }
                        }
                    }
                    b.Add(canvas, delay);
                    if (disposal == 2)
                    {
                        for (int y = fy; y < Math.Min(h, fy + fh); y++)
                            for (int x = fx; x < Math.Min(w, fx + fw); x++) canvas[y * w + x] = 0;
                    }
                    else if (disposal == 3 && prev != null) canvas = prev;
                    delay = 100; disposal = 0; trans = -1;
                }
                return b.Build();
            }

            static int InterlaceRow(int i, int h)
            {
                int p1 = (h + 7) / 8, p2 = (h + 3) / 8, p3 = (h + 1) / 4;
                if (i < p1) return i * 8;
                i -= p1; if (i < p2) return 4 + i * 8;
                i -= p2; if (i < p3) return 2 + i * 4;
                i -= p3; return 1 + i * 2;
            }

            static int CountFrames(byte[] d, int pos)
            {
                int n = 0;
                try
                {
                    while (pos < d.Length)
                    {
                        int blk = d[pos++];
                        if (blk == 0x3B) break;
                        if (blk == 0x21) { pos++; pos = SkipSub(d, pos); continue; }
                        if (blk != 0x2C) break;
                        int lf = d[pos + 8]; pos += 9;
                        if ((lf & 0x80) != 0) pos += (2 << (lf & 7)) * 3;
                        pos++; pos = SkipSub(d, pos); n++;
                    }
                }
                catch (IndexOutOfRangeException) { }
                return n;
            }

            static int SkipSub(byte[] d, int pos)
            {
                while (pos < d.Length) { int n = d[pos++]; if (n == 0) break; pos += n; }
                return pos;
            }

            static uint[] Palette(byte[] d, int pos, int n)
            {
                var p = new uint[n];
                for (int i = 0; i < n && pos + i * 3 + 2 < d.Length; i++)
                    p[i] = 0xff000000u | (uint)d[pos + i * 3] << 16 | (uint)d[pos + i * 3 + 1] << 8 | d[pos + i * 3 + 2];
                return p;
            }

            static byte[] Lzw(byte[] d, ref int pos, int minCode, int npix)
            {
                var outp = new byte[npix];
                int clear = 1 << minCode, eoi = clear + 1;
                var prefix = new short[4096]; var suffix = new byte[4096]; var first = new byte[4096];
                var stack = new byte[4097];
                for (int i = 0; i < clear; i++) { prefix[i] = -1; suffix[i] = (byte)i; first[i] = (byte)i; }
                int codeSize = minCode + 1, next = eoi + 1, old = -1;
                int bits = 0, buf = 0, op = 0;
                bool done = false;
                while (pos < d.Length)
                {
                    int blen = d[pos++];
                    if (blen == 0) break;
                    int end = pos + blen;
                    while (pos < end && !done)
                    {
                        buf |= d[pos++] << bits; bits += 8;
                        while (bits >= codeSize && !done)
                        {
                            int code = buf & ((1 << codeSize) - 1);
                            buf >>= codeSize; bits -= codeSize;
                            if (code == clear) { codeSize = minCode + 1; next = eoi + 1; old = -1; continue; }
                            if (code == eoi) { done = true; break; }
                            int c = code, sp = 0;
                            if (old < 0)
                            {
                                if (code >= next) { done = true; break; }
                                if (op < npix) outp[op++] = suffix[code];
                                old = code;
                                continue;
                            }
                            if (code >= next) { stack[sp++] = first[old]; c = old; }
                            while (c >= clear && sp < 4096) { stack[sp++] = suffix[c]; c = prefix[c]; }
                            stack[sp++] = suffix[c];
                            byte fc = suffix[c];
                            while (sp > 0) { if (op < npix) outp[op++] = stack[--sp]; else sp--; }
                            if (next < 4096)
                            {
                                prefix[next] = (short)old; suffix[next] = fc; first[next] = first[old];
                                next++;
                                if (next == (1 << codeSize) && codeSize < 12) codeSize++;
                            }
                            old = code;
                        }
                    }
                    pos = end;
                    if (done) break;
                }
                // 남은 하위 블록 건너뛰기
                while (pos < d.Length) { int n = d[pos++]; if (n == 0) break; pos += n; }
                return outp;
            }
        }

        // ───────────────────────── WebP ─────────────────────────
        static class WebP
        {
            static uint U24(byte[] d, int o) { return (uint)(d[o] | d[o + 1] << 8 | d[o + 2] << 16); }
            static int U32(byte[] d, int o) { return d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24; }

            public static Img Decode(byte[] d)
            {
                int pos = 12;
                int canvasW = 0, canvasH = 0;
                // [이미지 위치, 크기, x, y, w, h, 시간, 플래그, 손실(1), 알파 위치, 알파 크기]
                var frames = new List<int[]>();
                int img = -1, imgSize = 0, alph = -1, alphSize = 0;
                bool lossy = false;
                while (pos + 8 <= d.Length)
                {
                    string id = System.Text.Encoding.ASCII.GetString(d, pos, 4);
                    int size = U32(d, pos + 4);
                    int body = pos + 8;
                    if (size < 0 || body + size > d.Length) size = d.Length - body;
                    if (id == "VP8X") { canvasW = (int)U24(d, body + 4) + 1; canvasH = (int)U24(d, body + 7) + 1; }
                    else if (id == "VP8L" && img < 0) { img = body; imgSize = size; lossy = false; }
                    else if (id == "VP8 " && img < 0) { img = body; imgSize = size; lossy = true; }
                    else if (id == "ALPH" && alph < 0) { alph = body; alphSize = size; }
                    else if (id == "ANMF")
                    {
                        int fxp = (int)U24(d, body) * 2, fyp = (int)U24(d, body + 3) * 2;
                        int fw = (int)U24(d, body + 6) + 1, fh = (int)U24(d, body + 9) + 1;
                        int dur = (int)U24(d, body + 12), fl = d[body + 15];
                        int q = body + 16, fi = -1, isz = 0, fl2 = 0, fa = -1, fas = 0;
                        while (q + 8 <= body + size)
                        {
                            string sid = System.Text.Encoding.ASCII.GetString(d, q, 4);
                            int ss = U32(d, q + 4);
                            if (ss < 0 || q + 8 + ss > body + size) ss = body + size - q - 8;
                            if (sid == "VP8L") { fi = q + 8; isz = ss; fl2 = 0; }
                            else if (sid == "VP8 ") { fi = q + 8; isz = ss; fl2 = 1; }
                            else if (sid == "ALPH") { fa = q + 8; fas = ss; }
                            q += 8 + ss + (ss & 1);
                        }
                        frames.Add(new[] { fi, isz, fxp, fyp, fw, fh, dur, fl, fl2, fa, fas });
                    }
                    pos = body + size + (size & 1);
                }
                if (frames.Count > 0)
                {
                    if (canvasW <= 0) return null;
                    var b = new Builder(canvasW, canvasH, frames.Count);
                    var canvas = new uint[canvasW * canvasH];
                    // 프레임 풀기는 서로 상관없어서 몇 개씩 동시에, 겹쳐 그리기만 차례로 해요
                    const int Chunk = 16;
                    var pics = new uint[Chunk][]; var pw = new int[Chunk]; var ph = new int[Chunk];
                    for (int fi0 = 0; fi0 < frames.Count; fi0++)
                    {
                        var f = frames[fi0];
                        int slot = fi0 % Chunk;
                        if (slot == 0)
                        {
                            var jobs = new List<Action>();
                            for (int k = 0; k < Chunk && fi0 + k < frames.Count; k++)
                            {
                                int kk = k; var ff = frames[fi0 + k];
                                pics[kk] = null;
                                if (ff[0] >= 0) jobs.Add(() => { pics[kk] = Picture(d, ff[0], ff[1], ff[8] == 1, ff[9], ff[10], out pw[kk], out ph[kk]); });
                            }
                            Work.Run(jobs);
                        }
                        if (f[0] >= 0)
                        {
                            int iw = pw[slot], ih = ph[slot];
                            var px = pics[slot];
                            if (px != null)
                            {
                                bool blend = (f[7] & 2) == 0;
                                for (int y = 0; y < ih; y++)
                                {
                                    int cy = f[3] + y; if (cy >= canvasH) break;
                                    for (int x = 0; x < iw; x++)
                                    {
                                        int cx = f[2] + x; if (cx >= canvasW) break;
                                        uint s = px[y * iw + x];
                                        int ci = cy * canvasW + cx;
                                        canvas[ci] = blend ? Over(s, canvas[ci]) : s;
                                    }
                                }
                            }
                        }
                        b.Add(canvas, f[6]);
                        if ((f[7] & 1) != 0)
                            for (int y = f[3]; y < Math.Min(canvasH, f[3] + f[5]); y++)
                                for (int x = f[2]; x < Math.Min(canvasW, f[2] + f[4]); x++) canvas[y * canvasW + x] = 0;
                    }
                    return b.Build();
                }
                if (img >= 0)
                {
                    int w, h;
                    var px = Picture(d, img, imgSize, lossy, alph, alphSize, out w, out h);
                    if (px == null) return null;
                    var b = new Builder(w, h, 1);
                    b.Add(px, 0);
                    return b.Build();
                }
                return null;
            }

            /// <summary>그림 하나: 무손실(VP8L) 또는 손실(VP8) + 알파(ALPH).</summary>
            static uint[] Picture(byte[] d, int off, int size, bool lossy, int alph, int alphSize, out int w, out int h)
            {
                if (!lossy) return Vp8l.Decode(d, off, size, out w, out h);
                var v = Vp8.Decode(d, off, size);
                w = v.W; h = v.H;
                byte[] a = null;
                if (alph >= 0 && alphSize > 0)
                {
                    try { a = Alpha(d, alph, alphSize, w, h); } catch (Exception) { a = null; }
                }
                return v.ToArgb(a);
            }

            /// <summary>ALPH 덩어리 → 픽셀마다 알파 (압축 없음 / 무손실 압축, 예측 필터 되돌리기).</summary>
            internal static byte[] Alpha(byte[] d, int off, int size, int w, int h)
            {
                int hdr = d[off], method = hdr & 3, filter = (hdr >> 2) & 3;
                byte[] a;
                if (method == 0)
                {
                    a = new byte[w * h];
                    Buffer.BlockCopy(d, off + 1, a, 0, Math.Max(0, Math.Min(w * h, size - 1)));
                }
                else if (method == 1)
                {
                    // 헤더 없는 VP8L 그림이라 5바이트 헤더를 붙여서 풀어요 (초록 = 알파)
                    var buf = new byte[5 + size - 1];
                    uint hv = (uint)(w - 1) | (uint)(h - 1) << 14;
                    buf[0] = 0x2f; buf[1] = (byte)hv; buf[2] = (byte)(hv >> 8); buf[3] = (byte)(hv >> 16); buf[4] = (byte)(hv >> 24);
                    Buffer.BlockCopy(d, off + 1, buf, 5, size - 1);
                    int iw, ih;
                    var px = Vp8l.Decode(buf, 0, buf.Length, out iw, out ih);
                    if (px == null || iw != w || ih != h) return null;
                    a = new byte[w * h];
                    for (int i = 0; i < a.Length; i++) a[i] = (byte)(px[i] >> 8);
                }
                else return null;
                if (filter != 0)
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = y * w + x, pred;
                            if (x == 0 && y == 0) pred = 0;
                            else if (y == 0) pred = a[i - 1];
                            else if (x == 0) pred = a[i - w];
                            else if (filter == 1) pred = a[i - 1];
                            else if (filter == 2) pred = a[i - w];
                            else { pred = a[i - 1] + a[i - w] - a[i - w - 1]; pred = pred < 0 ? 0 : pred > 255 ? 255 : pred; }
                            a[i] = (byte)(a[i] + pred);
                        }
                return a;
            }

            static uint Over(uint s, uint dst)
            {
                uint sa = s >> 24;
                if (sa == 255) return s;
                if (sa == 0) return dst;
                uint da = dst >> 24;
                uint oa = sa + da * (255 - sa) / 255;
                if (oa == 0) return 0;
                uint r = (((s >> 16) & 0xff) * sa + ((dst >> 16) & 0xff) * da * (255 - sa) / 255) / oa;
                uint g = (((s >> 8) & 0xff) * sa + ((dst >> 8) & 0xff) * da * (255 - sa) / 255) / oa;
                uint bb = ((s & 0xff) * sa + (dst & 0xff) * da * (255 - sa) / 255) / oa;
                return oa << 24 | r << 16 | g << 8 | bb;
            }
        }

        // ───────────────────────── VP8L (무손실 WebP) ─────────────────────────
        static class Vp8l
        {
            sealed class Bits
            {
                readonly byte[] d; int pos; readonly int end;
                ulong buf; int n;
                public Bits(byte[] d, int start, int len) { this.d = d; pos = start; end = Math.Min(d.Length, start + len); }
                void Fill() { while (n <= 56) { ulong b = pos < end ? d[pos] : 0UL; pos++; buf |= b << n; n += 8; } }
                public uint Read(int k) { if (k == 0) return 0; if (n < k) Fill(); uint v = (uint)(buf & ((1UL << k) - 1)); buf >>= k; n -= k; return v; }
                public uint Peek(int k) { if (n < k) Fill(); return (uint)(buf & ((1UL << k) - 1)); }
                public void Skip(int k) { buf >>= k; n -= k; }
                public bool Over { get { return pos > end + 8; } }
            }

            sealed class Huff
            {
                const int TB = 8;
                int single = -1;
                short[] tSym; byte[] tLen;            // 8비트 표
                int[] lens; int[] codes; int maxLen;  // 긴 코드 (느린 길)
                public static Huff Build(int[] len)
                {
                    var h = new Huff();
                    int nz = 0, last = 0;
                    for (int i = 0; i < len.Length; i++) if (len[i] > 0) { nz++; last = i; }
                    if (nz == 0) { h.single = 0; return h; }
                    if (nz == 1) { h.single = last; return h; }
                    int max = 0; foreach (var l in len) if (l > max) max = l;
                    var count = new int[max + 1];
                    foreach (var l in len) if (l > 0) count[l]++;
                    var nextCode = new int[max + 2];
                    int code = 0;
                    for (int b = 1; b <= max; b++) { code = (code + count[b - 1]) << 1; nextCode[b] = code; }
                    h.lens = len; h.codes = new int[len.Length]; h.maxLen = max;
                    h.tSym = new short[1 << TB]; h.tLen = new byte[1 << TB];
                    for (int s = 0; s < len.Length; s++)
                    {
                        int l = len[s]; if (l == 0) continue;
                        int c = nextCode[l]++;
                        int rev = 0; for (int i = 0; i < l; i++) rev |= ((c >> i) & 1) << (l - 1 - i);
                        h.codes[s] = rev;
                        if (l <= TB)
                            for (int r = rev; r < (1 << TB); r += 1 << l) { h.tSym[r] = (short)s; h.tLen[r] = (byte)l; }
                    }
                    // 긴 코드 빠른 찾기용: 접두사(8비트)별 후보
                    h.longBy = new List<int>[1 << TB];
                    for (int s = 0; s < len.Length; s++)
                    {
                        if (len[s] <= TB) continue;
                        int p = h.codes[s] & ((1 << TB) - 1);
                        if (h.longBy[p] == null) h.longBy[p] = new List<int>();
                        h.longBy[p].Add(s);
                    }
                    return h;
                }
                List<int>[] longBy;
                public int Read(Bits br)
                {
                    if (single >= 0) return single;
                    int idx = (int)(br.Peek(TB) & ((1 << TB) - 1));
                    int l = tLen[idx];
                    if (l > 0) { br.Skip(l); return tSym[idx]; }
                    var cand = longBy[idx];
                    if (cand != null)
                    {
                        uint v = br.Peek(maxLen);
                        foreach (int s in cand)
                        {
                            int sl = lens[s];
                            if ((v & ((1u << sl) - 1)) == (uint)codes[s]) { br.Skip(sl); return s; }
                        }
                    }
                    throw new FormatException("허프만 코드 오류");
                }
            }

            static readonly int[] CodeLenOrder = { 17, 18, 0, 1, 2, 3, 4, 5, 16, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
            static readonly sbyte[] DistMap =
            {
                0,1, 1,0, 1,1, -1,1, 0,2, 2,0, 1,2, -1,2, 2,1, -2,1, 2,2, -2,2, 0,3, 3,0, 1,3, -1,3, 3,1, -3,1, 2,3, -2,3, 3,2, -3,2,
                0,4, 4,0, 1,4, -1,4, 4,1, -4,1, 3,3, -3,3, 2,4, -2,4, 4,2, -4,2, 0,5, 3,4, -3,4, 4,3, -4,3, 5,0, 1,5, -1,5, 5,1, -5,1,
                2,5, -2,5, 5,2, -5,2, 4,4, -4,4, 3,5, -3,5, 5,3, -5,3, 0,6, 6,0, 1,6, -1,6, 6,1, -6,1, 2,6, -2,6, 6,2, -6,2, 4,5, -4,5,
                5,4, -5,4, 3,6, -3,6, 6,3, -6,3, 0,7, 7,0, 1,7, -1,7, 5,5, -5,5, 7,1, -7,1, 4,6, -4,6, 6,4, -6,4, 2,7, -2,7, 7,2, -7,2,
                3,7, -3,7, 7,3, -7,3, 5,6, -5,6, 6,5, -6,5, 8,0, 4,7, -4,7, 7,4, -7,4, 8,1, 8,2, 6,6, -6,6, 8,3, 5,7, -5,7, 7,5, -7,5,
                8,4, 6,7, -6,7, 7,6, -7,6, 8,5, 7,7, -7,7, 8,6, 8,7,
            };

            sealed class Transform { public int Type, Bits, XSize; public uint[] Data; }

            public static uint[] Decode(byte[] d, int start, int len, out int w, out int h)
            {
                w = h = 0;
                var br = new Bits(d, start, len);
                if (br.Read(8) != 0x2f) return null;
                w = (int)br.Read(14) + 1; h = (int)br.Read(14) + 1;
                br.Read(1); // alpha 힌트
                if (br.Read(3) != 0) return null;
                var transforms = new List<Transform>();
                int xs = w;
                while (br.Read(1) == 1)
                {
                    var t = new Transform { Type = (int)br.Read(2), XSize = xs };
                    if (t.Type == 0 || t.Type == 1)
                    {
                        t.Bits = (int)br.Read(3) + 2;
                        t.Data = Image(br, Div(xs, t.Bits), Div(h, t.Bits), false);
                    }
                    else if (t.Type == 3)
                    {
                        int n = (int)br.Read(8) + 1;
                        var pal = Image(br, n, 1, false);
                        for (int i = 1; i < n; i++) pal[i] = AddPx(pal[i], pal[i - 1]);
                        t.Data = pal;
                        t.Bits = n <= 2 ? 3 : n <= 4 ? 2 : n <= 16 ? 1 : 0;
                        xs = Div(xs, t.Bits);
                    }
                    transforms.Add(t);
                }
                var px = Image(br, xs, h, true);
                for (int i = transforms.Count - 1; i >= 0; i--) px = Inverse(transforms[i], px, h);
                return px;
            }

            static int Div(int v, int bits) { return (v + (1 << bits) - 1) >> bits; }

            static uint[] Image(Bits br, int xs, int ys, bool level0)
            {
                int cacheBits = 0;
                if (br.Read(1) == 1) { cacheBits = (int)br.Read(4); if (cacheBits < 1 || cacheBits > 11) throw new FormatException("색 캐시"); }
                int metaBits = 0; uint[] meta = null; int groups = 1;
                if (level0 && br.Read(1) == 1)
                {
                    metaBits = (int)br.Read(3) + 2;
                    meta = Image(br, Div(xs, metaBits), Div(ys, metaBits), false);
                    for (int i = 0; i < meta.Length; i++) { int g = (int)((meta[i] >> 8) & 0xffff); if (g + 1 > groups) groups = g + 1; }
                }
                int cacheSize = cacheBits > 0 ? 1 << cacheBits : 0;
                var trees = new Huff[groups * 5];
                int[] alpha = { 256 + 24 + cacheSize, 256, 256, 256, 40 };
                for (int g = 0; g < groups; g++)
                    for (int k = 0; k < 5; k++) trees[g * 5 + k] = ReadCode(br, alpha[k]);
                var cache = cacheSize > 0 ? new uint[cacheSize] : null;
                int shift = 32 - cacheBits;
                var px = new uint[xs * ys];
                int total = xs * ys, pos = 0, metaW = metaBits > 0 ? Div(xs, metaBits) : 0;
                int lastCached = 0;
                while (pos < total)
                {
                    int x = pos % xs, y = pos / xs;
                    int gb = 0;
                    if (meta != null) gb = (int)((meta[(y >> metaBits) * metaW + (x >> metaBits)] >> 8) & 0xffff) * 5;
                    int s = trees[gb].Read(br);
                    if (s < 256)
                    {
                        uint r = (uint)trees[gb + 1].Read(br), b = (uint)trees[gb + 2].Read(br), a = (uint)trees[gb + 3].Read(br);
                        px[pos++] = a << 24 | r << 16 | (uint)s << 8 | b;
                    }
                    else if (s < 280)
                    {
                        int length = Prefix(br, s - 256);
                        int ds = trees[gb + 4].Read(br);
                        int dcode = Prefix(br, ds);
                        int dist;
                        if (dcode > 120) dist = dcode - 120;
                        else
                        {
                            int dx = DistMap[(dcode - 1) * 2], dy = DistMap[(dcode - 1) * 2 + 1];
                            dist = dy * xs + dx; if (dist < 1) dist = 1;
                        }
                        if (dist > pos) throw new FormatException("거리 오류");
                        for (int i = 0; i < length && pos < total; i++, pos++) px[pos] = px[pos - dist];
                    }
                    else
                    {
                        if (cache == null) throw new FormatException("캐시 없음");
                        while (lastCached < pos) { uint c = px[lastCached++]; cache[(0x1e35a7bd * c) >> shift] = c; }
                        px[pos++] = cache[s - 280];
                    }
                    if (cache != null)
                        while (lastCached < pos) { uint c = px[lastCached++]; cache[(0x1e35a7bd * c) >> shift] = c; }
                    if (br.Over) throw new FormatException("데이터가 짧아요");
                }
                return px;
            }

            static int Prefix(Bits br, int p)
            {
                if (p < 4) return p + 1;
                int extra = (p - 2) >> 1;
                int offset = (2 + (p & 1)) << extra;
                return offset + (int)br.Read(extra) + 1;
            }

            static Huff ReadCode(Bits br, int alphabet)
            {
                var len = new int[alphabet];
                if (br.Read(1) == 1)
                {
                    int num = (int)br.Read(1) + 1;
                    int first8 = (int)br.Read(1);
                    int s0 = (int)br.Read(first8 == 1 ? 8 : 1);
                    if (s0 < alphabet) len[s0] = 1;
                    if (num == 2) { int s1 = (int)br.Read(8); if (s1 < alphabet) len[s1] = 1; }
                    if (num == 1) return SingleOf(s0);
                    return Huff.Build(len);
                }
                var clen = new int[19];
                int ncl = (int)br.Read(4) + 4;
                for (int i = 0; i < ncl; i++) clen[CodeLenOrder[i]] = (int)br.Read(3);
                var ch = Huff.Build(clen);
                int maxSym = alphabet;
                if (br.Read(1) == 1)
                {
                    int lb = 2 + 2 * (int)br.Read(3);
                    maxSym = 2 + (int)br.Read(lb);
                }
                int sym = 0, prev = 8;
                while (sym < alphabet)
                {
                    if (maxSym-- == 0) break;
                    int c = ch.Read(br);
                    if (c < 16) { len[sym++] = c; if (c != 0) prev = c; }
                    else
                    {
                        int rep, val;
                        if (c == 16) { rep = 3 + (int)br.Read(2); val = prev; }
                        else if (c == 17) { rep = 3 + (int)br.Read(3); val = 0; }
                        else { rep = 11 + (int)br.Read(7); val = 0; }
                        if (sym + rep > alphabet) throw new FormatException("코드 길이 오류");
                        for (int i = 0; i < rep; i++) len[sym++] = val;
                    }
                }
                return Huff.Build(len);
            }

            static Huff SingleOf(int s)
            {
                var l = new int[s + 1]; l[s] = 1;
                return Huff.Build(l);
            }

            static uint AddPx(uint a, uint b)
            {
                return (((a >> 24) + (b >> 24)) & 0xff) << 24 | ((((a >> 16) & 0xff) + ((b >> 16) & 0xff)) & 0xff) << 16
                     | ((((a >> 8) & 0xff) + ((b >> 8) & 0xff)) & 0xff) << 8 | (((a & 0xff) + (b & 0xff)) & 0xff);
            }

            static uint Avg(uint a, uint b)
            {
                return (((a ^ b) & 0xfefefefeu) >> 1) + (a & b);
            }

            static int Clamp(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }

            static uint Select(uint L, uint T, uint TL)
            {
                int pl = 0, pt = 0;
                for (int sh = 0; sh < 32; sh += 8)
                {
                    int l = (int)(L >> sh) & 0xff, t = (int)(T >> sh) & 0xff, tl = (int)(TL >> sh) & 0xff;
                    pl += Math.Abs(t - tl); pt += Math.Abs(l - tl);
                }
                return pl < pt ? L : T;
            }

            static uint ClampFull(uint a, uint b, uint c)
            {
                uint r = 0;
                for (int sh = 0; sh < 32; sh += 8)
                    r |= (uint)Clamp((int)((a >> sh) & 0xff) + (int)((b >> sh) & 0xff) - (int)((c >> sh) & 0xff)) << sh;
                return r;
            }

            static uint ClampHalf(uint a, uint b)
            {
                uint r = 0;
                for (int sh = 0; sh < 32; sh += 8)
                {
                    int x = (int)((a >> sh) & 0xff), y = (int)((b >> sh) & 0xff);
                    r |= (uint)Clamp(x + (x - y) / 2) << sh;
                }
                return r;
            }

            static uint Predict(int mode, uint L, uint T, uint TR, uint TL)
            {
                switch (mode)
                {
                    case 0: return 0xff000000u;
                    case 1: return L;
                    case 2: return T;
                    case 3: return TR;
                    case 4: return TL;
                    case 5: return Avg(Avg(L, TR), T);
                    case 6: return Avg(L, TL);
                    case 7: return Avg(L, T);
                    case 8: return Avg(TL, T);
                    case 9: return Avg(T, TR);
                    case 10: return Avg(Avg(L, TL), Avg(T, TR));
                    case 11: return Select(L, T, TL);
                    case 12: return ClampFull(L, T, TL);
                    case 13: return ClampHalf(Avg(L, T), TL);
                }
                return 0xff000000u;
            }

            static int Delta(int t, int c) { return ((sbyte)t * (sbyte)c) >> 5; }

            static uint[] Inverse(Transform t, uint[] px, int h)
            {
                int w = t.XSize;
                switch (t.Type)
                {
                    case 0:
                        {
                            int bw = Div(w, t.Bits);
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++)
                                {
                                    int i = y * w + x;
                                    uint pred;
                                    if (y == 0) pred = x == 0 ? 0xff000000u : px[i - 1];
                                    else if (x == 0) pred = px[i - w];
                                    else
                                    {
                                        int mode = (int)((t.Data[(y >> t.Bits) * bw + (x >> t.Bits)] >> 8) & 0xf);
                                        uint TR = x == w - 1 ? px[y * w] : px[i - w + 1]; // 맨 오른쪽: 이번 줄 맨 왼쪽
                                        pred = Predict(mode, px[i - 1], px[i - w], TR, px[i - w - 1]);
                                    }
                                    px[i] = AddPx(px[i], pred);
                                }
                            return px;
                        }
                    case 1:
                        {
                            int bw = Div(w, t.Bits);
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++)
                                {
                                    uint m = t.Data[(y >> t.Bits) * bw + (x >> t.Bits)];
                                    int g2r = (int)(m & 0xff), g2b = (int)((m >> 8) & 0xff), r2b = (int)((m >> 16) & 0xff);
                                    int i = y * w + x; uint c = px[i];
                                    int g = (int)((c >> 8) & 0xff), r = (int)((c >> 16) & 0xff), b = (int)(c & 0xff);
                                    r = (r + Delta(g2r, g)) & 0xff;
                                    b = (b + Delta(g2b, g)) & 0xff;
                                    b = (b + Delta(r2b, r)) & 0xff;
                                    px[i] = (c & 0xff00ff00u) | (uint)r << 16 | (uint)b;
                                }
                            return px;
                        }
                    case 2:
                        for (int i = 0; i < px.Length; i++)
                        {
                            uint c = px[i]; uint g = (c >> 8) & 0xff;
                            px[i] = (c & 0xff00ff00u) | ((((c >> 16) & 0xff) + g) & 0xff) << 16 | (((c & 0xff) + g) & 0xff);
                        }
                        return px;
                    case 3:
                        {
                            int wb = t.Bits, pw = Div(w, wb);
                            int bpp = 8 >> wb, mask = (1 << bpp) - 1;
                            var outp = new uint[w * h];
                            var pal = t.Data;
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++)
                                {
                                    uint p = px[y * pw + (x >> wb)];
                                    int idx = wb == 0 ? (int)((p >> 8) & 0xff) : (int)(((p >> 8) >> ((x & ((1 << wb) - 1)) * bpp)) & (uint)mask);
                                    outp[y * w + x] = idx < pal.Length ? pal[idx] : 0;
                                }
                            return outp;
                        }
                }
                return px;
            }
        }
    }
}
