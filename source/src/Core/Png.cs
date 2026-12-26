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
    /// <summary>PNG 디코더 (순수 C#, 작업 스레드용). 모든 색 형식·비트 깊이·인터레이스 지원.</summary>
    public static class Png
    {
        public static bool Is(byte[] d)
        {
            return d != null && d.Length > 8 && d[0] == 0x89 && d[1] == 'P' && d[2] == 'N' && d[3] == 'G';
        }

        static int BE(byte[] d, int o) { return d[o] << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3]; }

        public static Img Decode(byte[] d)
        {
            if (!Is(d)) return null;
            int pos = 8, w = 0, h = 0, depth = 0, ctype = 0, interlace = 0;
            byte[] pal = null, trns = null;
            var idat = new MemoryStream(d.Length);
            while (pos + 8 <= d.Length)
            {
                int len = BE(d, pos);
                string type = System.Text.Encoding.ASCII.GetString(d, pos + 4, 4);
                int body = pos + 8;
                if (len < 0 || body + len > d.Length) break;
                switch (type)
                {
                    case "IHDR":
                        w = BE(d, body); h = BE(d, body + 4); depth = d[body + 8]; ctype = d[body + 9]; interlace = d[body + 12];
                        break;
                    case "PLTE": pal = new byte[len]; Buffer.BlockCopy(d, body, pal, 0, len); break;
                    case "tRNS": trns = new byte[len]; Buffer.BlockCopy(d, body, trns, 0, len); break;
                    case "IDAT": idat.Write(d, body, len); break;
                }
                if (type == "IEND") break;
                pos = body + len + 4;
            }
            if (w <= 0 || h <= 0 || (long)w * h > 64L * 1024 * 1024) return null;
            int ch = ctype == 0 ? 1 : ctype == 2 ? 3 : ctype == 3 ? 1 : ctype == 4 ? 2 : ctype == 6 ? 4 : 0;
            if (ch == 0) return null;
            int bpp = Math.Max(1, ch * depth / 8); // 필터 단위 바이트

            // 풀린 크기를 미리 알 수 있어서 한 번에 받아요 (늘려 가며 복사하지 않게)
            long need = 0;
            if (interlace == 0) need = (((long)w * ch * depth + 7) / 8 + 1) * h;
            else
            {
                int[] ax = { 0, 4, 0, 2, 0, 1, 0 }, ay = { 0, 0, 4, 0, 2, 0, 1 }, bx = { 8, 8, 4, 4, 2, 2, 1 }, by = { 8, 8, 8, 4, 4, 2, 2 };
                for (int p = 0; p < 7; p++)
                {
                    int pw = (w - ax[p] + bx[p] - 1) / bx[p], ph = (h - ay[p] + by[p] - 1) / by[p];
                    if (pw > 0 && ph > 0) need += (((long)pw * ch * depth + 7) / 8 + 1) * ph;
                }
            }
            if (need > int.MaxValue - 64) return null;
            var raw = new byte[(int)need];
            idat.Position = 2; // zlib 머리
            using (var ds = new DeflateStream(idat, CompressionMode.Decompress))
            {
                int got = 0, k;
                while (got < raw.Length && (k = ds.Read(raw, got, raw.Length - got)) > 0) got += k;
                if (got < raw.Length) Array.Resize(ref raw, got); // 잘린 파일
            }
            var img = new Img { W = w, H = h, Rgba = new byte[w * h * 4] };
            int rp = 0;
            if (interlace == 0) rp = Pass(raw, rp, img, 0, 0, 1, 1, w, h, ch, depth, bpp, ctype, pal, trns);
            else
            {
                int[] sx = { 0, 4, 0, 2, 0, 1, 0 }, sy = { 0, 0, 4, 0, 2, 0, 1 }, dx = { 8, 8, 4, 4, 2, 2, 1 }, dy = { 8, 8, 8, 4, 4, 2, 2 };
                for (int p = 0; p < 7; p++)
                {
                    int pw = (w - sx[p] + dx[p] - 1) / dx[p], ph = (h - sy[p] + dy[p] - 1) / dy[p];
                    if (pw <= 0 || ph <= 0) continue;
                    rp = Pass(raw, rp, img, sx[p], sy[p], dx[p], dy[p], pw, ph, ch, depth, bpp, ctype, pal, trns);
                }
            }
            return img;
        }

        static unsafe int Pass(byte[] raw, int rp, Img img, int x0, int y0, int dx, int dy, int pw, int ph, int ch, int depth, int bpp, int ctype, byte[] pal, byte[] trns)
        {
            int stride = (pw * ch * depth + 7) / 8;
            var prev = new byte[stride];
            var cur = new byte[stride];
            for (int y = 0; y < ph; y++)
            {
                if (rp >= raw.Length) break;
                int f = raw[rp++];
                int n = Math.Min(stride, raw.Length - rp);
                Buffer.BlockCopy(raw, rp, cur, 0, n);
                rp += stride;
                if (stride > 0) fixed (byte* c0 = cur) fixed (byte* u0 = prev)
                {
                    // 왼쪽(l)·위(u)·왼쪽 위(ul)를 가리키며 한 줄씩
                    int head = Math.Min(bpp, stride);
                    byte* c = c0, u = u0, end = c0 + stride;
                    switch (f)
                    {
                        case 1:
                            for (c += head; c < end; c++) *c += c[-bpp];
                            break;
                        case 2:
                            for (; c + 8 <= end; c += 8, u += 8)
                            {
                                ulong a = *(ulong*)c, b = *(ulong*)u; // 8바이트씩 (자리 올림이 옆으로 안 넘어가게)
                                *(ulong*)c = ((a & 0x7f7f7f7f7f7f7f7fUL) + (b & 0x7f7f7f7f7f7f7f7fUL)) ^ ((a ^ b) & 0x8080808080808080UL);
                            }
                            for (; c < end; c++, u++) *c += *u;
                            break;
                        case 3:
                            for (int i = 0; i < head; i++, c++, u++) *c += (byte)(*u >> 1);
                            for (; c < end; c++, u++) *c += (byte)((c[-bpp] + *u) >> 1);
                            break;
                        case 4:
                            for (int i = 0; i < head; i++, c++, u++) *c += *u; // a = c = 0 이면 b
                            for (int k = 0; k < bpp; k++)
                            {
                                // 채널마다 따로 돌면 왼쪽·왼쪽 위 값을 다시 안 읽어도 돼요
                                byte* q = c0 + head + k, v = u0 + head + k;
                                if (q >= end) break;
                                int a = q[-bpp], ul = v[-bpp];
                                for (; q < end; q += bpp, v += bpp)
                                {
                                    int b = *v, pa = b - ul, pb = a - ul, pc = pa + pb;
                                    if (pa < 0) pa = -pa; if (pb < 0) pb = -pb; if (pc < 0) pc = -pc;
                                    a = (*q + (pa <= pb && pa <= pc ? a : pb <= pc ? b : ul)) & 0xff;
                                    *q = (byte)a; ul = b;
                                }
                            }
                            break;
                    }
                }
                int oy = y0 + y * dy;
                // 흔한 형식 (8비트 RGBA·RGB, 인터레이스 없음)은 줄째로
                if (ctype == 6 && depth == 8 && dx == 1) { Buffer.BlockCopy(cur, 0, img.Rgba, (oy * img.W + x0) * 4, pw * 4); var tq = prev; prev = cur; cur = tq; continue; }
                if (ctype == 2 && depth == 8 && dx == 1 && trns == null)
                {
                    var q = img.Rgba;
                    for (int x = 0, o = (oy * img.W + x0) * 4, k = 0; x < pw; x++, o += 4, k += 3) { q[o] = cur[k]; q[o + 1] = cur[k + 1]; q[o + 2] = cur[k + 2]; q[o + 3] = 255; }
                    var tq = prev; prev = cur; cur = tq; continue;
                }
                for (int x = 0; x < pw; x++)
                {
                    int o = (oy * img.W + x0 + x * dx) * 4;
                    byte r, g, bl, al = 255;
                    switch (ctype)
                    {
                        case 0:
                            {
                                int s = Sample(cur, x, depth);
                                g = Scale(s, depth);
                                r = bl = g;
                                if (trns != null && trns.Length >= 2 && s == (trns[0] << 8 | trns[1])) al = 0;
                                break;
                            }
                        case 2:
                            if (depth == 8) { r = cur[x * 3]; g = cur[x * 3 + 1]; bl = cur[x * 3 + 2]; }
                            else { r = cur[x * 6]; g = cur[x * 6 + 2]; bl = cur[x * 6 + 4]; }
                            if (trns != null && trns.Length >= 6)
                            {
                                int tr = trns[0] << 8 | trns[1], tg = trns[2] << 8 | trns[3], tb = trns[4] << 8 | trns[5];
                                int sr = depth == 8 ? cur[x * 3] : cur[x * 6] << 8 | cur[x * 6 + 1];
                                int sg = depth == 8 ? cur[x * 3 + 1] : cur[x * 6 + 2] << 8 | cur[x * 6 + 3];
                                int sb = depth == 8 ? cur[x * 3 + 2] : cur[x * 6 + 4] << 8 | cur[x * 6 + 5];
                                if (sr == tr && sg == tg && sb == tb) al = 0;
                            }
                            break;
                        case 3:
                            {
                                int s = Sample(cur, x, depth);
                                if (pal != null && s * 3 + 2 < pal.Length) { r = pal[s * 3]; g = pal[s * 3 + 1]; bl = pal[s * 3 + 2]; }
                                else r = g = bl = 0;
                                if (trns != null && s < trns.Length) al = trns[s];
                                break;
                            }
                        case 4:
                            if (depth == 8) { g = cur[x * 2]; al = cur[x * 2 + 1]; }
                            else { g = cur[x * 4]; al = cur[x * 4 + 2]; }
                            r = bl = g;
                            break;
                        default:
                            if (depth == 8) { r = cur[x * 4]; g = cur[x * 4 + 1]; bl = cur[x * 4 + 2]; al = cur[x * 4 + 3]; }
                            else { r = cur[x * 8]; g = cur[x * 8 + 2]; bl = cur[x * 8 + 4]; al = cur[x * 8 + 6]; }
                            break;
                    }
                    img.Rgba[o] = r; img.Rgba[o + 1] = g; img.Rgba[o + 2] = bl; img.Rgba[o + 3] = al;
                }
                var t = prev; prev = cur; cur = t;
            }
            return rp;
        }

        static int Sample(byte[] row, int x, int depth)
        {
            switch (depth)
            {
                case 1: return (row[x >> 3] >> (7 - (x & 7))) & 1;
                case 2: return (row[x >> 2] >> (6 - (x & 3) * 2)) & 3;
                case 4: return (row[x >> 1] >> (4 - (x & 1) * 4)) & 15;
                case 8: return row[x];
                default: return row[x * 2] << 8 | row[x * 2 + 1];
            }
        }

        static byte Scale(int s, int depth)
        {
            switch (depth)
            {
                case 1: return (byte)(s * 255);
                case 2: return (byte)(s * 85);
                case 4: return (byte)(s * 17);
                case 8: return (byte)s;
                default: return (byte)(s >> 8);
            }
        }
    }
}
