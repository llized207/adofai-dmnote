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

            /// <summary>n번째 프레임이 담기는지 (프레임이 너무 많으면 건너뛰는 게 있어요).</summary>
            public bool Keeps(int n) { return n % step == 0; }

            public void Add(uint[] argb, int delayMs)
            {
                pendingDelay += delayMs;
                if (seen++ % step != 0 && frames.Count > 0) { delays[delays.Count - 1] += delayMs; pendingDelay = 0; return; }
                frames.Add(ToImg(argb));
                delays.Add(pendingDelay);
                pendingDelay = 0;
            }

            int[] colX; // 줄인 칸마다 원본 시작 x

            /// <summary>캔버스 → 보관할 그림 (작으면 칸 평균: 알파 곱해서 평균, 테두리 번짐 방지). 여러 코어로 나눠요.</summary>
            unsafe Img ToImg(uint[] argb)
            {
                var img = new Img { W = tw, H = th, Rgba = new byte[tw * th * 4] };
                var rgba = img.Rgba;
                if (tw == w && th == h)
                {
                    Work.Rows(h, w / 4 + 1, (a, b) =>
                    {
                        fixed (uint* sp = argb) fixed (byte* dp = rgba)
                        {
                            uint* q = (uint*)dp;
                            for (int i = a * w, e = b * w; i < e; i++)
                            {
                                uint c = sp[i];
                                q[i] = (c & 0xff00ff00u) | ((c >> 16) & 0xffu) | ((c & 0xffu) << 16);
                            }
                        }
                    });
                    return img;
                }
                if (colX == null) { var cx = new int[tw + 1]; for (int x = 0; x <= tw; x++) cx[x] = (int)((long)x * w / tw); colX = cx; }
                Work.Rows(th, (int)Math.Min(int.MaxValue, (long)w * h / th), (a, b) =>
                {
                    fixed (uint* sp = argb) fixed (byte* dp = rgba) fixed (int* cx = colX)
                        for (int y = a; y < b; y++)
                        {
                            int y0 = (int)((long)y * h / th), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * h / th));
                            byte* o = dp + y * tw * 4;
                            for (int x = 0; x < tw; x++, o += 4)
                            {
                                int x0 = cx[x], x1 = Math.Max(x0 + 1, cx[x + 1]), n = (x1 - x0) * (y1 - y0);
                                if (n <= 257)
                                {
                                    // 완전 불투명·완전 투명만 있으면 (GIF는 늘) 색을 둘씩 묶어 더해요
                                    uint rb = 0, ag = 0, mixed = 0;
                                    for (int yy = y0; yy < y1; yy++)
                                        for (uint* q = sp + yy * w + x0, e = sp + yy * w + x1; q < e; q++)
                                        {
                                            uint c = *q; mixed |= c + 0x01000000u;
                                            c &= (uint)((int)c >> 31);
                                            rb += c & 0xff00ffu; ag += (c >> 8) & 0xff00ffu;
                                        }
                                    if ((mixed & 0xfe000000u) == 0)
                                    {
                                        uint al = ag >> 16, m = al / 255;
                                        if (m > 0) { o[0] = (byte)((rb >> 16) / m); o[1] = (byte)((ag & 0xffffu) / m); o[2] = (byte)((rb & 0xffffu) / m); }
                                        o[3] = (byte)(al / (uint)n);
                                        continue;
                                    }
                                }
                                long rr = 0, gg = 0, bb = 0, aa = 0;
                                for (int yy = y0; yy < y1; yy++)
                                    for (int xx = x0; xx < x1; xx++)
                                    {
                                        uint c = sp[yy * w + xx]; int al = (int)(c >> 24);
                                        rr += ((c >> 16) & 0xff) * al; gg += ((c >> 8) & 0xff) * al; bb += (c & 0xff) * al; aa += al;
                                    }
                                if (aa > 0) { o[0] = (byte)(rr / aa); o[1] = (byte)(gg / aa); o[2] = (byte)(bb / aa); }
                                o[3] = (byte)(aa / n);
                            }
                        }
                });
                return img;
            }

            static unsafe bool Same(byte[] a, byte[] b)
            {
                if (a.Length != b.Length) return false;
                int i = 0, n = a.Length;
                fixed (byte* p = a, q = b)
                {
                    for (; i + 8 <= n; i += 8) if (*(ulong*)(p + i) != *(ulong*)(q + i)) return false;
                    for (; i < n; i++) if (p[i] != q[i]) return false;
                }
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
            sealed class Frame { public int Pos, MinCode, X, Y, W, H, Delay, Disposal, Trans; public bool Interlace, Skip; public uint[] Pal; }

            public static Img Decode(byte[] d)
            {
                int w = d[6] | d[7] << 8, h = d[8] | d[9] << 8;
                if (w <= 0 || h <= 0) return null;
                int flags = d[10];
                int pos = 13;
                uint[] gct = null;
                if ((flags & 0x80) != 0) { int n = 2 << (flags & 7); gct = Palette(d, pos, n); pos += n * 3; }
                var frames = Scan(d, pos, gct);
                if (frames.Count == 0) return null;
                var b = new Builder(w, h, frames.Count);
                var canvas = new uint[w * h];
                uint[] prev = null;
                // 압축 풀기는 프레임끼리 상관없어서 코어 수만큼 동시에, 겹쳐 그리기만 차례로 해요
                int chunk = Math.Max(1, Work.Threads * 2);
                var idx = new byte[chunk][];
                for (int i0 = 0; i0 < frames.Count; i0 += chunk)
                {
                    int m = Math.Min(chunk, frames.Count - i0);
                    var jobs = new List<Action>(m);
                    for (int k = 0; k < m; k++)
                    {
                        int kk = k; var f = frames[i0 + k];
                        f.Skip = !b.Keeps(i0 + k) && f.Disposal >= 2 && f.Disposal <= 3; // 안 담기고 바로 지워지는 프레임은 풀 필요가 없어요
                        if (!f.Skip) jobs.Add(() =>
                        {
                            int n = f.W * f.H;
                            if (idx[kk] == null || idx[kk].Length < n) idx[kk] = new byte[n];
                            Lzw(d, f.Pos, f.MinCode, idx[kk], n);
                        });
                    }
                    Work.Run(jobs);
                    for (int k = 0; k < m; k++)
                    {
                        var f = frames[i0 + k];
                        if (f.Disposal == 3 && !f.Skip) { if (prev == null) prev = new uint[w * h]; Buffer.BlockCopy(canvas, 0, prev, 0, canvas.Length * 4); }
                        if (f.Pal != null && !f.Skip) Put(f, idx[k], canvas, w, h);
                        b.Add(canvas, f.Delay);
                        if (f.Disposal == 2)
                        {
                            int n = Math.Min(w, f.X + f.W) - f.X;
                            if (n > 0) for (int y = f.Y; y < Math.Min(h, f.Y + f.H); y++) Array.Clear(canvas, y * w + f.X, n);
                        }
                        else if (f.Disposal == 3 && !f.Skip) { var t = canvas; canvas = prev; prev = t; }
                    }
                }
                return b.Build();
            }

            /// <summary>프레임들의 자리만 먼저 훑어요. 파일이 중간에 끊겼으면 거기까지.</summary>
            static List<Frame> Scan(byte[] d, int pos, uint[] gct)
            {
                var res = new List<Frame>();
                int delay = 100, disposal = 0, trans = -1;
                try
                {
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
                        var f = new Frame { X = d[pos] | d[pos + 1] << 8, Y = d[pos + 2] | d[pos + 3] << 8, W = d[pos + 4] | d[pos + 5] << 8, H = d[pos + 6] | d[pos + 7] << 8, Delay = delay, Disposal = disposal, Trans = trans, Pal = gct };
                        int lf = d[pos + 8];
                        pos += 9;
                        if ((lf & 0x80) != 0) { int n = 2 << (lf & 7); f.Pal = Palette(d, pos, n); pos += n * 3; }
                        f.Interlace = (lf & 0x40) != 0;
                        f.MinCode = d[pos++]; f.Pos = pos;
                        pos = SkipSub(d, pos);
                        res.Add(f);
                        delay = 100; disposal = 0; trans = -1;
                    }
                }
                catch (IndexOutOfRangeException) { }
                return res;
            }

            /// <summary>색 번호 → 캔버스 (투명색·팔레트 밖 번호는 그대로 둬요).</summary>
            static unsafe void Put(Frame f, byte[] idx, uint[] canvas, int w, int h)
            {
                int n = Math.Min(f.W, w - f.X), fw = f.W, fh = f.H, trans = f.Trans, np = f.Pal.Length;
                if (n <= 0) return;
                fixed (byte* ip = idx) fixed (uint* cp = canvas) fixed (uint* pal = f.Pal)
                    for (int i = 0; i < fh; i++)
                    {
                        int cy = f.Y + (f.Interlace ? InterlaceRow(i, fh) : i);
                        if (cy >= h) continue;
                        byte* s = ip + i * fw; uint* o = cp + cy * w + f.X;
                        if (np >= 256 && trans < 0) for (int x = 0; x < n; x++) o[x] = pal[s[x]];
                        else for (int x = 0; x < n; x++) { int ci = s[x]; if (ci != trans && ci < np) o[x] = pal[ci]; }
                    }
            }

            static int InterlaceRow(int i, int h)
            {
                int p1 = (h + 7) / 8, p2 = (h + 3) / 8, p3 = (h + 1) / 4;
                if (i < p1) return i * 8;
                i -= p1; if (i < p2) return 4 + i * 8;
                i -= p2; if (i < p3) return 2 + i * 4;
                i -= p3; return 1 + i * 2;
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

            /// <summary>LZW 풀기. 나온 줄은 늘 앞에서 이미 쓴 글자들의 복사라, 자리와 길이만 적어 두고 거기서 베껴요.</summary>
            static unsafe void Lzw(byte[] d, int pos, int minCode, byte[] outp, int npix)
            {
                int clear = 1 << minCode, eoi = clear + 1;
                int codeSize = minCode + 1, next = eoi + 1, op = 0;
                if (minCode <= 11 && npix > 0)
                {
                    int* at = stackalloc int[4097]; int* len = stackalloc int[4097]; // 코드 → 나온 자리·길이
                    int old = -1, oldAt = 0, oldLen = 0, bits = 0, dl = d.Length;
                    uint buf = 0;
                    fixed (byte* sp = d) fixed (byte* o = outp)
                        while (pos < dl)
                        {
                            int blen = sp[pos++];
                            if (blen == 0) break;
                            int end = Math.Min(dl, pos + blen);
                            while (pos < end)
                            {
                                buf |= (uint)sp[pos++] << bits; bits += 8;
                                while (bits >= codeSize)
                                {
                                    int code = (int)(buf & ((1u << codeSize) - 1));
                                    buf >>= codeSize; bits -= codeSize;
                                    if (code == clear) { codeSize = minCode + 1; next = eoi + 1; old = -1; continue; }
                                    if (code == eoi) goto done;
                                    int start = op, n;
                                    if (old < 0)
                                    {
                                        if (code >= next) goto done;
                                        o[op++] = (byte)code; n = 1;
                                    }
                                    else
                                    {
                                        if (code < clear) { o[op++] = (byte)code; n = 1; }
                                        else
                                        {
                                            int from;
                                            if (code < next) { from = at[code]; n = len[code]; } else { from = oldAt; n = oldLen + 1; }
                                            int e = Math.Min(npix, op + n);
                                            byte* s = o + from;
                                            for (byte* q = o + op, qe = o + e; q < qe; ) *q++ = *s++;
                                            op = e;
                                        }
                                        if (next < 4096)
                                        {
                                            at[next] = oldAt; len[next] = oldLen + 1;
                                            next++;
                                            if (next == (1 << codeSize) && codeSize < 12) codeSize++;
                                        }
                                    }
                                    if (op >= npix) goto done;
                                    old = code; oldAt = start; oldLen = n;
                                }
                            }
                        }
                done:;
                }
                if (op < npix) Array.Clear(outp, op, npix - op);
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
                                    int n = Math.Min(iw, canvasW - f[2]), si = y * iw, ci = cy * canvasW + f[2];
                                    if (n <= 0) break;
                                    if (!blend) { Array.Copy(px, si, canvas, ci, n); continue; }
                                    for (int e = si + n; si < e; si++, ci++)
                                    {
                                        uint s = px[si];
                                        if (s >= 0xff000000u) canvas[ci] = s;
                                        else if (s > 0x00ffffffu) canvas[ci] = Over(s, canvas[ci]);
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
                void Fill() { if (n < 24 && pos + 4 <= end) { buf |= (ulong)(uint)(d[pos] | d[pos + 1] << 8 | d[pos + 2] << 16 | d[pos + 3] << 24) << n; n += 32; pos += 4; return; } while (n <= 56) { ulong b = pos < end ? d[pos] : 0UL; pos++; buf |= b << n; n += 8; } }
                public uint Read(int k) { if (k == 0) return 0; if (n < k) Fill(); uint v = (uint)(buf & ((1UL << k) - 1)); buf >>= k; n -= k; return v; }
                public uint Peek(int k) { if (n < k) Fill(); return (uint)(buf & ((1UL << k) - 1)); }
                public uint Peek8() { if (n < 8) Fill(); return (uint)buf & 0xffu; }
                public void Skip(int k) { buf >>= k; n -= k; }
                public bool Over { get { return pos > end + 8; } }
            }

            sealed class Huff
            {
                const int TB = 8;
                int single = -1;
                int[] tab;                            // 8비트 표: 기호 << 4 | 길이 (0이면 긴 코드)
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
                    h.tab = new int[1 << TB];
                    for (int s = 0; s < len.Length; s++)
                    {
                        int l = len[s]; if (l == 0) continue;
                        int c = nextCode[l]++;
                        int rev = 0; for (int i = 0; i < l; i++) rev |= ((c >> i) & 1) << (l - 1 - i);
                        h.codes[s] = rev;
                        if (l <= TB)
                            for (int r = rev; r < (1 << TB); r += 1 << l) h.tab[r] = s << 4 | l;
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
                    int idx = (int)br.Peek8();
                    int t = tab[idx];
                    if (t != 0) { br.Skip(t & 15); return t >> 4; }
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
                int lastCached = 0, px0 = 0, py0 = 0, mmask = metaBits > 0 ? (1 << metaBits) - 1 : 0;
                Huff tg = trees[0], tr = trees[1], tb = trees[2], ta = trees[3], td = trees[4];
                bool look = meta != null; // 지금 자리의 코드 묶음을 다시 찾아야 하는지
                while (pos < total)
                {
                    if (look || (meta != null && (px0 & mmask) == 0))
                    {
                        int gb = (int)((meta[(py0 >> metaBits) * metaW + (px0 >> metaBits)] >> 8) & 0xffff) * 5;
                        tg = trees[gb]; tr = trees[gb + 1]; tb = trees[gb + 2]; ta = trees[gb + 3]; td = trees[gb + 4]; look = false;
                    }
                    int s = tg.Read(br);
                    if (s < 256)
                    {
                        uint r = (uint)tr.Read(br), b = (uint)tb.Read(br), a = (uint)ta.Read(br);
                        px[pos++] = a << 24 | r << 16 | (uint)s << 8 | b;
                        if (++px0 == xs) { px0 = 0; py0++; }
                    }
                    else if (s < 280)
                    {
                        int length = Prefix(br, s - 256);
                        int ds = td.Read(br);
                        int dcode = Prefix(br, ds);
                        int dist;
                        if (dcode > 120) dist = dcode - 120;
                        else
                        {
                            int dx = DistMap[(dcode - 1) * 2], dy = DistMap[(dcode - 1) * 2 + 1];
                            dist = dy * xs + dx; if (dist < 1) dist = 1;
                        }
                        if (dist > pos) throw new FormatException("거리 오류");
                        length = Math.Min(length, total - pos);
                        if (dist >= length && length > 16) Array.Copy(px, pos - dist, px, pos, length);
                        else for (int i = pos, e = pos + length; i < e; i++) px[i] = px[i - dist];
                        pos += length; px0 += length;
                        if (px0 >= xs) { py0 += px0 / xs; px0 %= xs; }
                        look = meta != null;
                    }
                    else
                    {
                        if (cache == null) throw new FormatException("캐시 없음");
                        while (lastCached < pos) { uint c = px[lastCached++]; cache[(0x1e35a7bd * c) >> shift] = c; }
                        px[pos++] = cache[s - 280];
                        if (++px0 == xs) { px0 = 0; py0++; }
                    }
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
                return ((a & 0xff00ff00u) + (b & 0xff00ff00u)) & 0xff00ff00u | ((a & 0x00ff00ffu) + (b & 0x00ff00ffu)) & 0x00ff00ffu;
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

            static int Delta(int t, int c) { return ((sbyte)t * (sbyte)c) >> 5; }

            static unsafe uint[] Inverse(Transform t, uint[] px, int h)
            {
                int w = t.XSize;
                switch (t.Type)
                {
                    case 0:
                        {
                            int bw = Div(w, t.Bits), tile = 1 << t.Bits;
                            fixed (uint* p0 = px)
                                for (int y = 0; y < h; y++)
                                {
                                    uint* p = p0 + y * w;
                                    if (y == 0) { p[0] = AddPx(p[0], 0xff000000u); for (int x = 1; x < w; x++) p[x] = AddPx(p[x], p[x - 1]); continue; }
                                    uint* up = p - w;
                                    p[0] = AddPx(p[0], up[0]);
                                    for (int x = 1; x < w; )
                                    {
                                        // 칸(타일) 하나씩: 방식이 같아서 고르는 걸 한 번만 해요. (맨 오른쪽 픽셀의 오른쪽 위 = 이번 줄 맨 왼쪽 = up[w])
                                        int mode = (int)((t.Data[(y >> t.Bits) * bw + (x >> t.Bits)] >> 8) & 0xf), e = Math.Min(w, (x | (tile - 1)) + 1);
                                        uint L = p[x - 1];
                                        switch (mode)
                                        {
                                            case 1: for (; x < e; x++) p[x] = L = AddPx(p[x], L); break;
                                            case 2: for (; x < e; x++) p[x] = AddPx(p[x], up[x]); break;
                                            case 3: for (; x < e; x++) p[x] = AddPx(p[x], up[x + 1]); break;
                                            case 4: for (; x < e; x++) p[x] = AddPx(p[x], up[x - 1]); break;
                                            case 5: for (; x < e; x++) p[x] = L = AddPx(p[x], Avg(Avg(L, up[x + 1]), up[x])); break;
                                            case 6: for (; x < e; x++) p[x] = L = AddPx(p[x], Avg(L, up[x - 1])); break;
                                            case 7: for (; x < e; x++) p[x] = L = AddPx(p[x], Avg(L, up[x])); break;
                                            case 8: for (; x < e; x++) p[x] = AddPx(p[x], Avg(up[x - 1], up[x])); break;
                                            case 9: for (; x < e; x++) p[x] = AddPx(p[x], Avg(up[x], up[x + 1])); break;
                                            case 10: for (; x < e; x++) p[x] = L = AddPx(p[x], Avg(Avg(L, up[x - 1]), Avg(up[x], up[x + 1]))); break;
                                            case 11: for (; x < e; x++) p[x] = L = AddPx(p[x], Select(L, up[x], up[x - 1])); break;
                                            case 12: for (; x < e; x++) p[x] = L = AddPx(p[x], ClampFull(L, up[x], up[x - 1])); break;
                                            case 13: for (; x < e; x++) p[x] = L = AddPx(p[x], ClampHalf(Avg(L, up[x]), up[x - 1])); break;
                                            default: for (; x < e; x++) p[x] = AddPx(p[x], 0xff000000u); break;
                                        }
                                    }
                                }
                            return px;
                        }
                    case 1:
                        {
                            int bw = Div(w, t.Bits);
                            Work.Rows(h, w, (ya, yb) =>
                            {
                                for (int y = ya; y < yb; y++)
                                    for (int x = 0; x < w; x++)
                                    {
                                        uint m = t.Data[(y >> t.Bits) * bw + (x >> t.Bits)];
                                        int g2r = (int)(m & 0xff), g2b = (int)((m >> 8) & 0xff), r2b = (int)((m >> 16) & 0xff);
                                        for (int i = y * w + x, e = Math.Min((y + 1) * w, i + (1 << t.Bits)); i < e; i++, x++)
                                        {
                                            uint c = px[i];
                                            int g = (int)((c >> 8) & 0xff), r = (int)((c >> 16) & 0xff), b = (int)(c & 0xff);
                                            r = (r + Delta(g2r, g)) & 0xff;
                                            b = (b + Delta(g2b, g)) & 0xff;
                                            b = (b + Delta(r2b, r)) & 0xff;
                                            px[i] = (c & 0xff00ff00u) | (uint)r << 16 | (uint)b;
                                        }
                                        x--;
                                    }
                            });
                            return px;
                        }
                    case 2:
                        Work.Rows(h, w, (ya, yb) =>
                        {
                            fixed (uint* p = px)
                                for (int i = ya * w, e = yb * w; i < e; i++)
                                {
                                    uint c = p[i], g = (c >> 8) & 0xff;
                                    p[i] = (c & 0xff00ff00u) | ((c & 0x00ff00ffu) + (g << 16 | g)) & 0x00ff00ffu;
                                }
                        });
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
