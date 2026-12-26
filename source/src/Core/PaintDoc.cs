// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace DMNoteKeyViewer.Core
{
    public enum PaintTool { Pen, Eraser, Restore, Blur, Mosaic }

    /// <summary>그림판 문서: 이미지 한 장 (straight RGBA, 위쪽 줄부터) + 붓·지우개·모양 자르기 + 되돌리기.</summary>
    public sealed class PaintDoc
    {
        public readonly int W, H;
        public readonly byte[] Px;
        readonly byte[] orig;
        public bool Dirty { get; private set; }
        /// <summary>되돌리기에 쌓은 횟수 / 픽셀이 바뀐 횟수.</summary>
        public int Pushes { get; private set; }
        public int Version { get; private set; }

        // 아직 화면 텍스처에 안 올린 영역 (x1,y1은 바깥)
        public int DX0, DY0, DX1, DY1;

        /// <summary>original: [되살리기]와 누끼 다듬기가 되돌아갈 그림 (null이면 rgba).</summary>
        public PaintDoc(int w, int h, byte[] rgba, byte[] original = null)
        {
            W = w; H = h;
            Px = rgba != null ? (byte[])rgba.Clone() : new byte[w * h * 4];
            orig = original != null && original.Length == w * h * 4 ? original : rgba != null ? (byte[])rgba.Clone() : null;
            MarkAll();
        }

        public bool HasOriginal { get { return orig != null; } }
        public byte[] Original { get { return orig; } }

        public void MarkAll() { DX0 = DY0 = 0; DX1 = W; DY1 = H; }
        public void ClearMark() { DX0 = W; DY0 = H; DX1 = DY1 = 0; }
        public bool Marked { get { return DX1 > DX0 && DY1 > DY0; } }
        void Mark(int x0, int y0, int x1, int y1)
        {
            if (x0 < DX0) DX0 = x0; if (y0 < DY0) DY0 = y0;
            if (x1 > DX1) DX1 = x1; if (y1 > DY1) DY1 = y1;
        }

        // ── 되돌리기: 바뀐 네모만 저장 ──
        sealed class Patch { public int X, Y, W, H; public byte[] Data; }
        readonly List<Patch> undo = new List<Patch>(), redo = new List<Patch>();
        const long MaxUndoBytes = 96L * 1024 * 1024;

        public bool CanUndo { get { return undo.Count > 0 && !InStroke; } }
        public bool CanRedo { get { return redo.Count > 0 && !InStroke; } }

        Patch Grab(byte[] from, int x0, int y0, int x1, int y1)
        {
            var p = new Patch { X = x0, Y = y0, W = x1 - x0, H = y1 - y0 };
            p.Data = new byte[p.W * p.H * 4];
            for (int y = 0; y < p.H; y++) Buffer.BlockCopy(from, ((y0 + y) * W + x0) * 4, p.Data, y * p.W * 4, p.W * 4);
            return p;
        }

        void Push(Patch p)
        {
            undo.Add(p);
            redo.Clear();
            Pushes++; Version++;
            long n = 0;
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                n += undo[i].Data.Length;
                if (n > MaxUndoBytes && i < undo.Count - 1) { undo.RemoveRange(0, i + 1); break; }
            }
            Dirty = true;
        }

        void Swap(List<Patch> from, List<Patch> to)
        {
            if (from.Count == 0 || InStroke) return;
            Version++;
            var p = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            to.Add(Grab(Px, p.X, p.Y, p.X + p.W, p.Y + p.H));
            for (int y = 0; y < p.H; y++)
            {
                Buffer.BlockCopy(p.Data, y * p.W * 4, Px, ((p.Y + y) * W + p.X) * 4, p.W * 4);
                if (before != null) Buffer.BlockCopy(p.Data, y * p.W * 4, before, ((p.Y + y) * W + p.X) * 4, p.W * 4); // 다음 획의 바탕도 같이
            }
            Mark(p.X, p.Y, p.X + p.W, p.Y + p.H);
        }

        public void Undo() { Swap(undo, redo); }
        public void Redo() { Swap(redo, undo); }

        // ── 붓 ── 한 획 안에서는 겹쳐 칠해도 진해지지 않게, 획 시작 때 그림 + 획 덮임으로 매번 다시 계산해요
        byte[] before, mask;
        int sx0, sy0, sx1, sy1; // 이 획이 닿은 영역
        int cell; // 픽셀 찍기: 한 칸의 크기 (0이면 둥근 붓)
        PaintTool tool; float radius, hard, opacity, cr, cg, cb;
        ScratchInk ink; // 스크래치 붓: 자리마다 다른 색
        public bool InStroke { get; private set; }

        /// <summary>power: 흐림 붓의 세기 (이미지 px) / 모자이크 강도 (0~100) / 펜·지우개는 픽셀 한 칸의 크기 (0 = 둥근 붓).</summary>
        public void Begin(PaintTool t, float size, float hardness, float op, RGBA color, float power = 0, ScratchInk scratch = null)
        {
            if (InStroke) End();
            ink = t == PaintTool.Pen ? scratch : null;
            cell = t == PaintTool.Pen || t == PaintTool.Eraser ? Math.Max(0, (int)power) : 0;
            tool = t; radius = Math.Max(0.5f, size / 2f); hard = Math.Max(0, Math.Min(1, hardness));
            opacity = Math.Max(0, Math.Min(1, op)); cr = color.R * 255f; cg = color.G * 255f; cb = color.B * 255f;
            if (before == null) { before = new byte[Px.Length]; mask = new byte[W * H]; Buffer.BlockCopy(Px, 0, before, 0, Px.Length); }
            sx0 = W; sy0 = H; sx1 = sy1 = 0;
            if (t == PaintTool.Blur || t == PaintTool.Mosaic) BeginSoft(t, power);
            InStroke = true;
        }

        /// <summary>(x0,y0)→(x1,y1) 구간을 칠해요. 이미지 px.</summary>
        public unsafe void Line(float x0, float y0, float x1, float y1)
        {
            if (!InStroke) return;
            if (cell > 0) { Cells(x0, y0, x1, y1); return; }
            float ext = radius + 1;
            int bx0 = Math.Max(0, (int)Math.Floor(Math.Min(x0, x1) - ext)), by0 = Math.Max(0, (int)Math.Floor(Math.Min(y0, y1) - ext));
            int bx1 = Math.Min(W, (int)Math.Ceiling(Math.Max(x0, x1) + ext)), by1 = Math.Min(H, (int)Math.Ceiling(Math.Max(y0, y1) + ext));
            if (bx1 <= bx0 || by1 <= by0) return;
            if (tool == PaintTool.Blur || tool == PaintTool.Mosaic) NeedSoft(bx0, by0, bx1, by1);
            float vx = x1 - x0, vy = y1 - y0, len2 = vx * vx + vy * vy;
            float edge = Math.Max(1f, radius * (1 - hard)); // 가장자리에서 옅어지는 폭 (최소 1px = 매끈하게)
            float inner = radius + 0.5f - edge, outer = radius + 0.5f, outer2 = outer * outer;
            float solid2 = inner > 0 ? inner * inner : -1;
            bool curve = edge > 1.01f;
            var toward = tool == PaintTool.Blur || tool == PaintTool.Mosaic ? soft : orig;
            Work.Rows(by1 - by0, (bx1 - bx0) * 2, (r0, r1) => {
            fixed (byte* mp = mask, pxp = Px, bfp = before, top = toward)
            for (int y = by0 + r0; y < by0 + r1; y++)
            {
                float py = y + 0.5f - y0;
                int xa = bx0, xb = bx1;
                if (vy > 0.01f || vy < -0.01f)
                {
                    // 비스듬한 획: 이 줄에서 획의 폭이 닿는 데만 (넉넉히 2px 더)
                    float mid = x0 + vx * (py / vy), half = outer * (float)Math.Sqrt(len2) / Math.Abs(vy) + 2;
                    if (mid - half > xa) xa = (int)Math.Min(bx1, mid - half); if (mid + half < xb) xb = (int)Math.Max(bx0, mid + half + 1);
                }
                for (int x = xa, m = y * W + xa; x < xb; x++, m++)
                {
                    if (mp[m] == 255) continue;
                    float px = x + 0.5f - x0;
                    float t = len2 > 0 ? (px * vx + py * vy) / len2 : 0;
                    if (t < 0) t = 0; else if (t > 1) t = 1;
                    float dx = px - vx * t, dy = py - vy * t, d2 = dx * dx + dy * dy;
                    if (d2 >= outer2) continue;
                    float c;
                    if (d2 <= solid2) c = 1;
                    else
                    {
                        c = (outer - (float)Math.Sqrt(d2)) / edge;
                        if (c > 1) c = 1; else if (c < 0) c = 0;
                        if (curve) c = c * c * (3 - 2 * c);
                    }
                    int v = (int)(c * 255 + 0.5f);
                    if (v <= mp[m]) continue;
                    mp[m] = (byte)v;
                    Blend(m, v / 255f * opacity, pxp + m * 4, bfp + m * 4, top != null ? top + m * 4 : null);
                }
            }
            });
            if (bx0 < sx0) sx0 = bx0; if (by0 < sy0) sy0 = by0;
            if (bx1 > sx1) sx1 = bx1; if (by1 > sy1) sy1 = by1;
            Mark(bx0, by0, bx1, by1);
        }

        /// <summary>칸에 맞춰 네모로 찍어요. 빨리 끌어도 안 끊기게 지나간 칸을 이어요. 칸은 캔버스 왼쪽 위 기준.</summary>
        void Cells(float x0, float y0, float x1, float y1)
        {
            int cx = (int)Math.Floor(x0 / cell), cy = (int)Math.Floor(y0 / cell), ex = (int)Math.Floor(x1 / cell), ey = (int)Math.Floor(y1 / cell);
            int dx = Math.Abs(ex - cx), dy = -Math.Abs(ey - cy), sx = cx < ex ? 1 : -1, sy = cy < ey ? 1 : -1, err = dx + dy;
            while (true)
            {
                FillCell(cx, cy);
                if (cx == ex && cy == ey) break;
                int e2 = err * 2;
                if (e2 >= dy) { err += dy; cx += sx; }
                if (e2 <= dx) { err += dx; cy += sy; }
            }
        }

        void FillCell(int cx, int cy)
        {
            if (cx < 0 || cy < 0 || (long)cx * cell >= W || (long)cy * cell >= H) return;
            int bx0 = cx * cell, by0 = cy * cell, bx1 = Math.Min(W, bx0 + cell), by1 = Math.Min(H, by0 + cell);
            if (mask[by0 * W + bx0] == 255) return; // 이 획에서 이미 찍은 칸
            for (int y = by0; y < by1; y++)
                for (int x = bx0, m = y * W + bx0; x < bx1; x++, m++) { mask[m] = 255; Blend(m, opacity); }
            if (bx0 < sx0) sx0 = bx0; if (by0 < sy0) sy0 = by0;
            if (bx1 > sx1) sx1 = bx1; if (by1 > sy1) sy1 = by1;
            Mark(bx0, by0, bx1, by1);
        }

        unsafe void Blend(int m, float k)
        {
            var to = tool == PaintTool.Blur || tool == PaintTool.Mosaic ? soft : orig;
            fixed (byte* p = Px, b = before, t = to) Blend(m, k, p + m * 4, b + m * 4, t != null ? t + m * 4 : null);
        }

        /// <summary>px: 칠할 픽셀, bf: 획 전 그 픽셀, to: 흐림·되살리기가 섞어 갈 그림의 그 픽셀.</summary>
        unsafe void Blend(int m, float k, byte* px, byte* bf, byte* to)
        {
            float ab = bf[3] / 255f;
            if (tool == PaintTool.Eraser) { px[3] = B(ab * (1 - k) * 255f); return; }
            float r, g, b, a;
            if (tool == PaintTool.Pen)
            {
                a = k + ab * (1 - k);
                if (a <= 0) return;
                float wb = ab * (1 - k), pr = cr, pg = cg, pb = cb;
                if (ink != null) ink.At(m % W, m / W, out pr, out pg, out pb);
                r = (pr * k + bf[0] * wb) / a; g = (pg * k + bf[1] * wb) / a; b = (pb * k + bf[2] * wb) / a;
            }
            else
            {
                if (to == null) return; // 이 그림 쪽으로 섞어요
                float ao = to[3] / 255f;
                a = ab + (ao - ab) * k;
                float w0 = ab * (1 - k), w1 = ao * k;
                if (a <= 0) { r = to[0]; g = to[1]; b = to[2]; }
                else { r = (bf[0] * w0 + to[0] * w1) / a; g = (bf[1] * w0 + to[1] * w1) / a; b = (bf[2] * w0 + to[2] * w1) / a; }
            }
            px[0] = B(r); px[1] = B(g); px[2] = B(b); px[3] = B(a * 255f);
        }

        static byte B(float v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f); }

        /// <summary>네모 안에 보이는 픽셀이 있는지.</summary>
        public bool HasInk(float x0, float y0, float x1, float y1)
        {
            int a = Math.Max(0, (int)Math.Floor(x0)), b = Math.Max(0, (int)Math.Floor(y0)), c = Math.Min(W, (int)Math.Ceiling(x1)), d = Math.Min(H, (int)Math.Ceiling(y1));
            for (int y = b; y < d; y++) for (int i = (y * W + a) * 4 + 3, e = (y * W + c) * 4; i < e; i += 4) if (Px[i] != 0) return true;
            return false;
        }

        public unsafe void End()
        {
            if (!InStroke) return;
            InStroke = false; bufA = bufB = null;
            if (sx1 <= sx0 || sy1 <= sy0) return;
            // 실제로 바뀐 게 없으면 (빈 곳·한 가지 색을 흐리게 한 것) 되돌리기에 안 남겨요
            bool changed = false;
            fixed (byte* p = Px, b = before)
                for (int y = sy0; y < sy1 && !changed; y++)
                    for (int i = y * W + sx0, e = y * W + sx1; i < e; i++) if (((uint*)p)[i] != ((uint*)b)[i]) { changed = true; break; }
            if (changed) Push(Grab(before, sx0, sy0, sx1, sy1));
            for (int y = sy0; y < sy1; y++)
            {
                Array.Clear(mask, y * W + sx0, sx1 - sx0);
                Buffer.BlockCopy(Px, (y * W + sx0) * 4, before, (y * W + sx0) * 4, (sx1 - sx0) * 4);
            }
        }

        // ── 흐림·모자이크 붓 ── 획 시작 때 그림을 흐리게(픽셀화) 한 것을 붓이 닿는 칸만 만들어 두고, 덮임만큼 그쪽으로 섞어요
        int tile = 128, block; // block: 모자이크 한 칸 (0이면 흐림)
        byte[] soft; bool[] softDone; int softCols;
        readonly int[] boxR = new int[3];

        /// <summary>모자이크 강도 0~100 → 한 칸의 크기 (이미지 px). 1 올릴 때마다 1px씩 커져요.</summary>
        public static int MosaicBlock(float power) { return 1 + (int)Math.Round(Math.Max(0, Math.Min(100, power))); }

        /// <summary>상자 흐림 세 번 = 가우시안 (sigma = 세기 / 2).</summary>
        static void BoxRadii(float px, int[] r)
        {
            double sigma = Math.Max(1, Math.Min(200, px)) / 2.0;
            int total = Math.Max(1, (int)Math.Round((Math.Sqrt(4 * sigma * sigma + 1) - 1) * 1.5));
            for (int i = 0; i < 3; i++) r[i] = (total + 2 - i) / 3;
        }

        void BeginSoft(PaintTool t, float px)
        {
            block = t == PaintTool.Mosaic ? MosaicBlock(px) : 0;
            tile = block > 0 ? (127 / block + 1) * block : 128; // 모자이크 칸이 잘리지 않게 칸의 배수로
            BoxRadii(px, boxR);
            softCols = (W + tile - 1) / tile;
            if (soft == null) soft = new byte[Px.Length];
            softDone = new bool[softCols * ((H + tile - 1) / tile)];
        }

        void NeedSoft(int x0, int y0, int x1, int y1)
        {
            List<Action> jobs = null;
            for (int ty = y0 / tile; ty <= (y1 - 1) / tile; ty++)
            {
                // 같은 줄에서 이어진 칸은 한 번에 (겹치는 둘레 계산을 아껴요)
                for (int tx = x0 / tile; tx <= (x1 - 1) / tile; tx++)
                {
                    if (softDone[ty * softCols + tx]) continue;
                    int a = tx, b = tx;
                    softDone[ty * softCols + tx] = true;
                    while (b + 1 <= (x1 - 1) / tile && b - a < 3 && !softDone[ty * softCols + b + 1]) softDone[ty * softCols + ++b] = true;
                    int ax = a * tile, bx = Math.Min(W, (b + 1) * tile), ay = ty * tile, by = Math.Min(H, ay + tile);
                    if (jobs == null) jobs = new List<Action>();
                    if (block > 0) jobs.Add(() => MosaicTile(ax, ay, bx, by)); else jobs.Add(() => BlurTile(ax, ay, bx, by));
                    tx = b;
                }
            }
            if (jobs == null) return;
            if (jobs.Count == 1) jobs[0](); else Work.Run(jobs);
        }

        /// <summary>before의 네모 하나를 흐리게 해서 soft에. 정수로만 계산해서 어떤 칸으로 나눠도 이음매가 없어요.</summary>
        unsafe void BlurTile(int x0, int y0, int x1, int y1)
        {
            int pad = boxR[0] + boxR[1] + boxR[2];
            int px0 = Math.Max(0, x0 - pad), py0 = Math.Max(0, y0 - pad), px1 = Math.Min(W, x1 + pad), py1 = Math.Min(H, y1 + pad);
            int w = px1 - px0, h = py1 - py0;
            int[] a = null, t = null;
            fixed (byte* bf = before, so = soft)
            {
                // 투명한 곳의 색이 번지지 않게 색 × 불투명도로
                for (int y = 0; y < h; y++)
                {
                    uint* q = (uint*)bf + ((long)(py0 + y) * W + px0);
                    for (int x = 0; x < w; x++, q++)
                    {
                        uint c = *q;
                        if (c < 0x01000000u) continue;
                        if (a == null) { a = Buf(ref bufA, w * h * 4); t = Buf(ref bufB, w * h * 4); Array.Clear(a, 0, w * h * 4); }
                        int al = (int)(c >> 24), d = (y * w + x) * 4;
                        a[d] = (int)(c & 0xff) * al; a[d + 1] = (int)(c >> 8 & 0xff) * al; a[d + 2] = (int)(c >> 16 & 0xff) * al; a[d + 3] = 255 * al;
                    }
                }
                if (a == null)
                {
                    // 둘레까지 텅 비었으면 흐려도 그대로예요
                    for (int y = y0; y < y1; y++) Buffer.BlockCopy(before, (y * W + x0) * 4, soft, (y * W + x0) * 4, (x1 - x0) * 4);
                    return;
                }
                // 가로 세 번 → 세로 세 번. 캔버스 끝에서는 끝 픽셀이 이어진 것으로 봐요 (가장자리가 투명해지지 않게)
                for (int k = 0; k < 3; k++)
                    if (boxR[k] > 0) { fixed (int* ap = a, tp = t) for (int y = 0; y < h; y++) BoxRow(ap + y * w * 4, tp + y * w * 4, w, boxR[k]); var s = a; a = t; t = s; }
                for (int k = 0; k < 3; k++)
                    if (boxR[k] > 0) { BoxCols(a, t, w, h, boxR[k]); var s = a; a = t; t = s; }
                fixed (int* ap = a)
                    for (int y = y0; y < y1; y++)
                    {
                        byte* o = so + ((long)y * W + x0) * 4, b = bf + ((long)y * W + x0) * 4; int* d = ap + ((y - py0) * w + x0 - px0) * 4;
                        for (int x = x0; x < x1; x++, o += 4, b += 4, d += 4)
                        {
                            int al = d[3];
                            if (al < 128) { o[0] = b[0]; o[1] = b[1]; o[2] = b[2]; o[3] = 0; continue; }
                            if (al == 65025)
                            {
                                // 다 불투명한 곳: 65025로 나누는 것만 필요해요
                                for (int c = 0; c < 3; c++) { uint v = ((uint)d[c] * 255u + 32512u) / 65025u; o[c] = v > 255 ? (byte)255 : (byte)v; }
                                o[3] = 255; continue;
                            }
                            for (int c = 0; c < 3; c++) o[c] = (byte)Math.Min(255, (d[c] * 255L + al / 2) / al);
                            o[3] = (byte)((al + 127) / 255);
                        }
                    }
            }
        }

        [ThreadStatic] static int[] bufA, bufB; // 흐리는 동안 쓰는 큰 배열은 돌려 써요
        static int[] Buf(ref int[] held, int n) { if (held == null || held.Length < n) held = new int[n + n / 4]; return held; }

        /// <summary>한 칸(block × block)을 평균 색 하나로. 칸은 캔버스 왼쪽 위에 맞춰서 여러 번 칠해도 어긋나지 않아요.</summary>
        void MosaicTile(int x0, int y0, int x1, int y1)
        {
            for (int by = y0; by < y1; by += block)
                for (int bx = x0; bx < x1; bx += block)
                {
                    int ex = Math.Min(x1, bx + block), ey = Math.Min(y1, by + block), n = (ex - bx) * (ey - by);
                    long r = 0, g = 0, b = 0, a = 0;
                    for (int y = by; y < ey; y++)
                        for (int x = bx, i = (y * W + bx) * 4; x < ex; x++, i += 4)
                        {
                            int al = before[i + 3];
                            r += before[i] * al; g += before[i + 1] * al; b += before[i + 2] * al; a += al;
                        }
                    byte vr = 0, vg = 0, vb = 0, va = 0;
                    if (a > 0) { vr = (byte)((r + a / 2) / a); vg = (byte)((g + a / 2) / a); vb = (byte)((b + a / 2) / a); va = (byte)((a + n / 2) / n); }
                    for (int y = by; y < ey; y++)
                        for (int x = bx, i = (y * W + bx) * 4; x < ex; x++, i += 4) { soft[i] = vr; soft[i + 1] = vg; soft[i + 2] = vb; soft[i + 3] = va; }
                }
        }

        /// <summary>v / n을 곱셈으로 (v &lt; 2^26, n &lt; 2^9이면 나눈 것과 똑같아요).</summary>
        static ulong Inv(int n) { return (1UL << 40) / (ulong)n + 1; }

        static unsafe void BoxRow(int* s, int* d, int w, int r)
        {
            int n = 2 * r + 1, half = n / 2, last = (w - 1) * 4; ulong inv = Inv(n);
            for (int c = 0; c < 4; c++)
            {
                int* si = s + c; int* di = d + c;
                int sum = si[0] * (r + 1) + half;
                for (int k = 1; k <= r; k++) sum += si[Math.Min(k * 4, last)];
                for (int x = 0; x < w; x++, di += 4)
                {
                    *di = (int)((ulong)sum * inv >> 40);
                    int add = x + r + 1, sub = x - r;
                    sum += si[add < w ? add * 4 : last] - si[sub > 0 ? sub * 4 : 0];
                }
            }
        }

        static unsafe void BoxCols(int[] s, int[] d, int w, int h, int r)
        {
            int n = 2 * r + 1, half = n / 2, stride = w * 4; ulong inv = Inv(n);
            var sums = new int[stride];
            fixed (int* sp = s, dp = d, sum = sums)
            {
                for (int i = 0; i < stride; i++) sum[i] = sp[i] * (r + 1) + half;
                for (int k = 1; k <= r; k++) { int* o = sp + Math.Min(k, h - 1) * stride; for (int i = 0; i < stride; i++) sum[i] += o[i]; }
                for (int y = 0; y < h; y++)
                {
                    int* o = dp + y * stride, add = sp + Math.Min(y + r + 1, h - 1) * stride, sub = sp + Math.Max(y - r, 0) * stride;
                    for (int i = 0; i < stride; i++) { int v = sum[i]; o[i] = (int)((ulong)v * inv >> 40); sum[i] = v + add[i] - sub[i]; }
                }
            }
        }

        // ── 통째로 옮기기 ── (캔버스 밖으로 나간 부분은 놓을 때 사라져요)
        byte[] moveSrc;
        public bool Moving { get { return moveSrc != null; } }

        public void MoveTo(int dx, int dy)
        {
            if (InStroke) End();
            if (moveSrc == null) { moveSrc = (byte[])Px.Clone(); if (!Bounds(out ix0, out iy0, out ix1, out iy1)) ix0 = iy0 = ix1 = iy1 = 0; mvx = mvy = 0; }
            Array.Clear(Px, 0, Px.Length);
            int w = W - Math.Abs(dx);
            if (w > 0)
                for (int y = Math.Max(0, dy); y < Math.Min(H, H + dy); y++)
                    Buffer.BlockCopy(moveSrc, ((y - dy) * W + Math.Max(0, -dx)) * 4, Px, (y * W + Math.Max(0, dx)) * 4, w * 4);
            // 그림이 있던 자리와 간 자리만 다시 그려요
            if (ix1 > ix0) { MarkIn(ix0 + mvx, iy0 + mvy, ix1 + mvx, iy1 + mvy); MarkIn(ix0 + dx, iy0 + dy, ix1 + dx, iy1 + dy); }
            mvx = dx; mvy = dy;
        }

        int ix0, iy0, ix1, iy1, mvx, mvy; // 옮기는 그림이 있는 네모, 마지막으로 옮긴 만큼

        void MarkIn(int x0, int y0, int x1, int y1)
        {
            x0 = Math.Max(0, x0 - 2); y0 = Math.Max(0, y0 - 2); x1 = Math.Min(W, x1 + 2); y1 = Math.Min(H, y1 + 2);
            if (x1 > x0 && y1 > y0) Mark(x0, y0, x1, y1);
        }

        // 고른 곳만 옮기기: hole = 고른 곳을 뺀 그림, 옮긴 조각을 그 위에 얹어요
        byte[] hole; int fx0, fy0, fx1, fy1;

        /// <summary>고른 곳(sel, 네모 box 안)만 처음 자리에서 (dx, dy)만큼 옮겨 보여요. EndMove로 끝내요.</summary>
        public void FloatTo(bool[] sel, int[] box, int dx, int dy)
        {
            Lift(sel, box);
            fx0 = Math.Max(0, Math.Min(W, box[0] + dx)); fx1 = Math.Max(fx0, Math.Min(W, box[2] + dx)); fy0 = Math.Max(0, Math.Min(H, box[1] + dy)); fy1 = Math.Max(fy0, Math.Min(H, box[3] + dy));
            for (int y = fy0; y < fy1; y++)
                for (int x = fx0; x < fx1; x++)
                {
                    int m = (y - dy) * W + x - dx;
                    if (sel[m]) PaintStack.Mix(Px, (y * W + x) * 4, moveSrc, m * 4, 1);
                }
            if (fx1 > fx0 && fy1 > fy0) Mark(fx0, fy0, fx1, fy1);
        }

        /// <summary>고른 곳을 떼고 그 자리에 조각을 to 네모 크기로 놓아 보여요. EndMove로 끝내요.</summary>
        public void ScaleTo(bool[] sel, int[] box, PaintPiece piece, int[] to, bool crisp)
        {
            Lift(sel, box);
            int[] c; var d = piece.Draw(to, W, H, crisp, out c);
            if (d == null) { fx0 = fx1 = fy0 = fy1 = 0; return; }
            fx0 = c[0]; fy0 = c[1]; fx1 = c[2]; fy1 = c[3];
            for (int y = fy0, j = 0; y < fy1; y++) for (int x = fx0; x < fx1; x++, j += 4) PaintStack.Mix(Px, (y * W + x) * 4, d, j, 1);
            Mark(fx0, fy0, fx1, fy1);
        }

        /// <summary>처음이면 고른 곳을 떼어 내고, 아니면 지난번에 얹은 조각을 걷어요.</summary>
        void Lift(bool[] sel, int[] box)
        {
            if (InStroke) End();
            if (moveSrc == null)
            {
                moveSrc = (byte[])Px.Clone(); hole = (byte[])Px.Clone();
                for (int y = box[1]; y < box[3]; y++) for (int x = box[0]; x < box[2]; x++) if (sel[y * W + x]) Array.Clear(hole, (y * W + x) * 4, 4);
                fx0 = box[0]; fy0 = box[1]; fx1 = box[2]; fy1 = box[3];
            }
            for (int y = fy0; y < fy1; y++) Buffer.BlockCopy(hole, (y * W + fx0) * 4, Px, (y * W + fx0) * 4, (fx1 - fx0) * 4);
            if (fx1 > fx0 && fy1 > fy0) Mark(fx0, fy0, fx1, fy1);
        }

        public void EndMove(bool keep)
        {
            if (moveSrc == null) return;
            var src = moveSrc; moveSrc = null; hole = null;
            if (keep) { Push(Grab(src, 0, 0, W, H)); ForgetCopy(); }
            else { Buffer.BlockCopy(src, 0, Px, 0, Px.Length); MarkAll(); }
        }

        /// <summary>다른 그림을 이 위에 겹쳐요 (아래와 합치기).</summary>
        public void Over(byte[] top, float opacity)
        {
            if (InStroke) End();
            Push(Grab(Px, 0, 0, W, H));
            for (int i = 0; i < Px.Length; i += 4) PaintStack.Mix(Px, i, top, i, opacity);
            MarkAll();
            ForgetCopy();
        }

        /// <summary>before는 지금 그림의 사본이어야 해요. 붓이 아닌 것으로 바꿨으면 다음 획 때 새로 떠요.</summary>
        void ForgetCopy() { before = null; mask = null; soft = null; }

        /// <summary>그림을 통째로 바꿔요 (바뀐 네모만 되돌리기에 남겨요).</summary>
        public unsafe void SetPixels(byte[] to)
        {
            if (InStroke) End();
            int x0 = W, y0 = H, x1 = 0, y1 = 0;
            fixed (byte* ap = Px, bp = to)
                for (int y = 0; y < H; y++)
                {
                    uint* a = (uint*)ap + (long)y * W, b = (uint*)bp + (long)y * W;
                    int l = 0, r = W;
                    while (l < W && a[l] == b[l]) l++;
                    if (l == W) continue;
                    while (a[r - 1] == b[r - 1]) r--;
                    if (l < x0) x0 = l; if (r > x1) x1 = r;
                    if (y < y0) y0 = y; y1 = y + 1;
                }
            if (x1 <= x0) return;
            Push(Grab(Px, x0, y0, x1, y1));
            Buffer.BlockCopy(to, 0, Px, 0, Px.Length);
            Mark(x0, y0, x1, y1);
            ForgetCopy();
        }

        // ── 모양 자르기 ──
        /// <summary>다각형 안쪽만 남기거나 (keep) 안쪽을 지워요. 가장자리는 매끈하게.</summary>
        public void Cut(List<float> pts, bool keep)
        {
            if (InStroke) End();
            if (pts == null || pts.Count < 6) return;
            var cov = Cover(pts, 0, 0, W, H, 4);
            int x0 = W, y0 = H, x1 = 0, y1 = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int m = y * W + x;
                    float k = keep ? cov[m] : 1 - cov[m];
                    if (k >= 1 || Px[m * 4 + 3] == 0) { cov[m] = 1; continue; }
                    cov[m] = k;
                    if (x < x0) x0 = x; if (x >= x1) x1 = x + 1;
                    if (y < y0) y0 = y; if (y >= y1) y1 = y + 1;
                }
            if (x1 <= x0) return; // 바뀌는 게 없음
            Push(Grab(Px, x0, y0, x1, y1));
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int m = y * W + x;
                    if (cov[m] < 1) Px[m * 4 + 3] = B(Px[m * 4 + 3] * cov[m]);
                }
            Mark(x0, y0, x1, y1);
            ForgetCopy();
        }

        /// <summary>픽셀마다 다각형이 덮는 비율 (세로 Sub줄 × 가로는 정확히). 겹쳐 그린 부분도 안쪽이에요 (nonzero).</summary>
        internal static float[] Cover(List<float> p, int x0, int y0, int x1, int y1, int Sub)
        {
            var g = new List<float>(p.Count * 2);
            for (int i = 0, n = p.Count / 2; i < n; i++) { int j = (i + 1) % n; g.Add(p[i * 2]); g.Add(p[i * 2 + 1]); g.Add(p[j * 2]); g.Add(p[j * 2 + 1]); }
            return CoverSegs(g, x0, y0, x1, y1, Sub);
        }

        /// <summary>선분들(x0,y0,x1,y1)로 된 모양. 여러 덩어리·구멍도 돼요.</summary>
        static float[] CoverSegs(List<float> p, int x0, int y0, int x1, int y1, int Sub)
        {
            int W = x1 - x0, H = y1 - y0, rows = H * Sub;
            var cov = new float[W * H];
            // 줄마다 만나는 점을 먼저 세고 → 한 배열에 줄별로 모아요
            var head = new int[rows + 1];
            float[] xs = null; int[] wd = null; int[] fill = null;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < p.Count; i += 4)
                {
                    float ya = p[i + 1], yb = p[i + 3];
                    if (ya == yb) continue;
                    float lo = Math.Min(ya, yb), hi = Math.Max(ya, yb);
                    int s0 = Math.Max(0, (int)Math.Max(-1f, (lo - y0) * Sub - 0.5f) - 1), s1 = (int)Math.Min(rows, Math.Max(0f, (hi - y0) * Sub + 2));
                    for (int sy = s0; sy < s1; sy++)
                    {
                        float y = y0 + (sy + 0.5f) / Sub;
                        if ((ya <= y) == (yb <= y)) continue;
                        if (pass == 0) { head[sy + 1]++; continue; }
                        float x = p[i] - x0 + (p[i + 2] - p[i]) * (y - ya) / (yb - ya);
                        int k = fill[sy]++;
                        while (k > head[sy] && xs[k - 1] > x) { xs[k] = xs[k - 1]; wd[k] = wd[k - 1]; k--; }
                        xs[k] = x; wd[k] = yb > ya ? 1 : -1;
                    }
                }
                if (pass == 1) break;
                for (int i = 0; i < rows; i++) head[i + 1] += head[i];
                xs = new float[head[rows]]; wd = new int[head[rows]]; fill = new int[rows];
                Array.Copy(head, fill, rows);
            }
            Work.Rows(H, W * 2, (r0, r1) =>
            {
                var full = new int[W + 1]; // 꽉 덮인 칸은 구간 끝만 표시했다가 한 번에 더해요
                for (int py = r0; py < r1; py++)
                {
                    int row = py * W; bool any = false;
                    for (int sy = py * Sub; sy < (py + 1) * Sub; sy++)
                    {
                        int wind = 0;
                        for (int i = head[sy]; i + 1 < head[sy + 1]; i++)
                        {
                            wind += wd[i];
                            if (wind == 0) continue;
                            float a = Math.Max(0, xs[i]), b = Math.Min(W, xs[i + 1]);
                            if (b <= a) continue;
                            int ia = (int)a, ib = Math.Min(W - 1, (int)b);
                            if (ia == ib) { cov[row + ia] += (b - a) / Sub; continue; }
                            cov[row + ia] += (ia + 1 - a) / Sub;
                            if (ib > ia + 1) { full[ia + 1]++; full[ib]--; any = true; }
                            cov[row + ib] += (b - ib) / Sub;
                        }
                    }
                    if (any) for (int x = 0, c = 0; x <= W; x++) { c += full[x]; full[x] = 0; if (c > 0) cov[row + x] += (float)c / Sub; }
                    for (int x = row; x < row + W; x++) if (cov[x] > 0.999f) cov[x] = 1;
                }
            });
            return cov;
        }

        /// <summary>받는 중이던 글꼴이 와서 같은 텍스트를 처음부터 다시 그릴 때.</summary>
        public void Redraw(PaintShape s) { Array.Clear(Px, 0, Px.Length); MarkAll(); Render(null, s); }

        // ── 끄는 동안 ── 모양이 그대로면 다시 안 그리고, 한 번 그려 둔 것을 옮겨 찍어요
        PaintDoc stamp; PaintShape stampOf; int stampX, stampY;
        public bool Rough { get; private set; } // 옮겨 찍은 상태 (놓을 때 정확히 다시 그려요)

        public void RenderLive(PaintShape old, PaintShape now)
        {
            if (old == null || !now.SameLook(old)) { stamp = null; Render(old, now); return; }
            int l, t, r, b;
            if (stamp == null || !now.SameLook(stampOf))
            {
                Bounds(now, out l, out t, out r, out b);
                if ((long)(r - l) * (b - t) > 6000000) { Render(old, now); return; }
                stamp = new PaintDoc(r - l, b - t, null); stampOf = now;
                stampX = l - (int)Math.Floor(now.X); stampY = t - (int)Math.Floor(now.Y);
                stamp.Render(null, now.Box(now.X - l, now.Y - t, now.W, now.H));
            }
            int x0, y0, x1, y1;
            Version++; ForgetCopy(); Rough = true;
            if (Area(old, out x0, out y0, out x1, out y1))
            {
                for (int y = y0; y < y1; y++) Array.Clear(Px, (y * W + x0) * 4, (x1 - x0) * 4);
                Mark(x0, y0, x1, y1);
            }
            l = (int)Math.Floor(now.X) + stampX; t = (int)Math.Floor(now.Y) + stampY;
            x0 = Math.Max(0, l); y0 = Math.Max(0, t); x1 = Math.Min(W, l + stamp.W); y1 = Math.Min(H, t + stamp.H);
            if (x1 <= x0 || y1 <= y0) return;
            for (int y = y0; y < y1; y++) Buffer.BlockCopy(stamp.Px, ((y - t) * stamp.W + x0 - l) * 4, Px, (y * W + x0) * 4, (x1 - x0) * 4);
            Mark(x0, y0, x1, y1);
        }

        public void Settle(PaintShape s) { stamp = null; stampOf = null; if (Rough && s != null) Render(s, s); Rough = false; }

        /// <summary>도형 레이어 다시 그리기: 전에 그린 자리를 비우고 새로 (되돌리기는 PaintStack이 맡아요).</summary>
        public void Render(PaintShape old, PaintShape now)
        {
            int x0, y0, x1, y1;
            Version++;
            ForgetCopy();
            Rough = false;
            if (old != null && Area(old, out x0, out y0, out x1, out y1))
            {
                for (int y = y0; y < y1; y++) Array.Clear(Px, (y * W + x0) * 4, (x1 - x0) * 4);
                Mark(x0, y0, x1, y1);
            }
            if (now == null || !Area(now, out x0, out y0, out x1, out y1)) return;
            Mark(x0, y0, x1, y1);
            foreach (var p in now.Placed()) RenderOne(p); // 연결한 텍스트는 조각마다
        }

        void RenderOne(PaintShape now)
        {
            // 도형이 덮는 곳. 그림자가 있으면 캔버스 밖 도형의 그림자도 들어올 수 있어서 그만큼 넓게 봐요
            bool shade = now.ShadowA > 0;
            int pad = 0;
            var br = new int[3];
            if (shade && now.ShadowBlur >= 1) { BoxRadii(now.ShadowBlur, br); pad = br[0] + br[1] + br[2]; }
            float el, et, er, eb;
            now.Extent(out el, out et, out er, out eb);
            int ox = shade ? pad + Math.Abs(now.ShadowX) : 0, oy = shade ? pad + Math.Abs(now.ShadowY) : 0;
            if (now.IsText) { int m = (int)Math.Ceiling(now.LineW + Math.Abs(now.EmboldenPx)) + 2; ox += m; oy += m; } // 캔버스 밖 글자의 외각선도
            int mx0 = Math.Max(-ox, (int)Math.Floor(el) - 1), my0 = Math.Max(-oy, (int)Math.Floor(et) - 1);
            int mx1 = Math.Min(W + ox, (int)Math.Ceiling(er) + 1), my1 = Math.Min(H + oy, (int)Math.Ceiling(eb) + 1);
            int mw = mx1 - mx0, mh = my1 - my0;
            if (mw <= 0 || mh <= 0) return;
            if (now.IsText) { RenderText(now, mx0, my0, mw, mh, shade, pad, br); return; }
            var pts = now.Points();
            var cov = Cover(pts, mx0, my0, mx1, my1, 8);
            float[] dist = now.LineW > 0 ? EdgeDistance(pts, cov, mx0, my0, mw, mh, now.LineW + 1) : null;
            float lw = now.LineW + 0.5f;
            if (now.NoFill)
                for (int m = 0; m < cov.Length; m++) if (cov[m] > 0) cov[m] = dist == null ? 0 : Math.Min(cov[m], Clamp1(lw - dist[m]));

            if (shade) DrawShadow(now, cov, mx0, my0, mw, mh, pad, br);

            var fill = new FillAt(now.Fill, now); var line = new FillAt(now.Line, now);
            int ya = Math.Max(0, my0), yb = Math.Min(H, my1);
            Work.Rows(yb - ya, mw * 3, (r0, r1) => {
            for (int y = ya + r0; y < ya + r1; y++)
                for (int x = Math.Max(0, mx0), i = (y * W + x) * 4, m = (y - my0) * mw + x - mx0, e = Math.Min(W, mx1); x < e; x++, i += 4, m++)
                {
                    float a = cov[m];
                    if (a <= 0) continue;
                    float k = now.NoFill ? 1 : dist != null ? Clamp1(lw - dist[m]) : 0;
                    PaintStop c;
                    if (k <= 0) c = fill.At(x, y);
                    else
                    {
                        c = line.At(x, y);
                        if (k < 1) { var f = fill.At(x, y); c.R = B(f.R + (c.R - f.R) * k); c.G = B(f.G + (c.G - f.G) * k); c.B = B(f.B + (c.B - f.B) * k); }
                    }
                    int sa = Px[i + 3]; // 밑에 깔린 그림자
                    if (sa == 0 || a >= 1) { Px[i] = c.R; Px[i + 1] = c.G; Px[i + 2] = c.B; Px[i + 3] = B(a * 255f); continue; }
                    float sb = sa / 255f * (1 - a), o = a + sb;
                    Px[i] = B((c.R * a + Px[i] * sb) / o); Px[i + 1] = B((c.G * a + Px[i + 1] * sb) / o); Px[i + 2] = B((c.B * a + Px[i + 2] * sb) / o); Px[i + 3] = B(o * 255f);
                }
            });
        }

        /// <summary>글자: 굵기만큼 넓히거나 줄이고, 외각선은 바깥으로 (글자가 얇아지지 않게).</summary>
        void RenderText(PaintShape s, int mx0, int my0, int mw, int mh, bool shade, int pad, int[] br)
        {
            var f = CoverSegs(s.Segments(), mx0, my0, mx0 + mw, my0 + mh, 8);
            float t = s.EmboldenPx;
            if (t > 0.05f)
            {
                var d = DistanceField.Outside(f, mw, mh, 1, t + 1);
                for (int i = 0; i < f.Length; i++) f[i] = Clamp1(t + 0.5f - d[i]);
            }
            else if (t < -0.05f)
            {
                for (int i = 0; i < f.Length; i++) f[i] = 1 - f[i];
                var d = DistanceField.Outside(f, mw, mh, 1, -t + 1);
                for (int i = 0; i < f.Length; i++) f[i] = 1 - Clamp1(-t + 0.5f - d[i]);
            }
            var l = new float[f.Length]; // 글자 밑에 깔리는 외각선
            if (s.LineW > 0)
            {
                var d = DistanceField.Outside(f, mw, mh, 1, s.LineW + 1);
                for (int i = 0; i < l.Length; i++) l[i] = Clamp1(s.LineW + 0.5f - d[i]);
            }
            if (s.NoFill) for (int i = 0; i < l.Length; i++) { l[i] *= 1 - f[i]; f[i] = 0; }
            else if (s.Fill.SeeThrough) for (int i = 0; i < l.Length; i++) l[i] *= 1 - f[i]; // 반투명한 글자 뒤로 외각선이 비치지 않게
            if (shade)
            {
                var a = new float[f.Length];
                for (int i = 0; i < a.Length; i++) a[i] = f[i] + l[i] * (1 - f[i]);
                DrawShadow(s, a, mx0, my0, mw, mh, pad, br);
            }
            var fill = new FillAt(s.Fill, s); var line = new FillAt(s.Line, s);
            int ya = Math.Max(0, my0), yb = Math.Min(H, my0 + mh);
            Work.Rows(yb - ya, mw * 3, (r0, r1) => {
            for (int y = ya + r0; y < ya + r1; y++)
                for (int x = Math.Max(0, mx0), i = (y * W + x) * 4, m = (y - my0) * mw + x - mx0, e = Math.Min(W, mx0 + mw); x < e; x++, i += 4, m++)
                {
                    if (l[m] > 0) OverPx(i, line.At(x, y), l[m]);
                    if (f[m] > 0) OverPx(i, fill.At(x, y), f[m]);
                }
            });
        }

        /// <summary>지금 픽셀 위에 색을 겹쳐요.</summary>
        void OverPx(int i, PaintStop c, float a)
        {
            if (c.T > 0) { a *= 1 - c.T / 255f; if (a <= 0) return; }
            int sa = Px[i + 3];
            if (sa == 0 || a >= 1) { Px[i] = c.R; Px[i + 1] = c.G; Px[i + 2] = c.B; Px[i + 3] = B(a * 255f); return; }
            float sb = sa / 255f * (1 - a), o = a + sb;
            Px[i] = B((c.R * a + Px[i] * sb) / o); Px[i + 1] = B((c.G * a + Px[i + 1] * sb) / o); Px[i + 2] = B((c.B * a + Px[i + 2] * sb) / o); Px[i + 3] = B(o * 255f);
        }

        static float Clamp1(float v) { return v <= 0 ? 0 : v >= 1 ? 1 : v; }

        /// <summary>자리마다의 색. 그라데이션은 상자 가운데를 지나는 각도 선 위의 자리로 (CSS linear-gradient와 같은 길이).</summary>
        struct FillAt
        {
            const int Lut = 2048;
            PaintStop one; PaintStop[] lut; double gx, gy, g0;

            public FillAt(PaintFill f, PaintShape s, float dx = 0, float dy = 0)
            {
                one = new PaintStop { R = f.R, G = f.G, B = f.B, T = f.T }; lut = null; gx = gy = g0 = 0;
                if (f.Stops == null) return;
                lut = new PaintStop[Lut + 1];
                for (int i = 0; i <= Lut; i++) lut[i] = PaintFill.At(f.Stops, i / (float)Lut);
                double rad = f.Angle * Math.PI / 180, sn = Math.Sin(rad), cs = Math.Cos(rad), len;
                float bx, by, bw, bh; s.GradBox(out bx, out by, out bw, out bh);
                len = Math.Abs(bw * sn) + Math.Abs(bh * cs);
                gx = sn / len * Lut; gy = -cs / len * Lut;
                g0 = Lut / 2.0 + 0.5 - (bx + dx + bw / 2) * gx - (by + dy + bh / 2) * gy;
            }

            public PaintStop At(int x, int y)
            {
                if (lut == null) return one;
                int t = (int)(g0 + (x + 0.5) * gx + (y + 0.5) * gy);
                return lut[t < 0 ? 0 : t > Lut ? Lut : t];
            }
        }

        /// <summary>도형 안쪽 픽셀에서 테두리까지의 거리 (max보다 멀면 max). 테두리 조각마다 둘레만 봐요.</summary>
        static float[] EdgeDistance(List<float> p, float[] cov, int x0, int y0, int w, int h, float max)
        {
            var d = new float[w * h];
            float m2 = max * max;
            for (int i = 0; i < d.Length; i++) d[i] = m2;
            int n = p.Count / 2;
            Work.Rows(h, w * 4, (h0, h1) => {
            for (int s = 0; s < n; s++)
            {
                int q = (s + 1) % n;
                float ax = p[s * 2] - x0, ay = p[s * 2 + 1] - y0, bx = p[q * 2] - x0, by = p[q * 2 + 1] - y0;
                float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                int parts = Math.Max(1, (int)(len / Math.Max(24, max))); // 긴 빗변은 잘라서 (네모 상자가 너무 커지지 않게)
                for (int k = 0; k < parts; k++)
                {
                    float px = ax + (bx - ax) * k / parts, py = ay + (by - ay) * k / parts, vx = (bx - ax) / parts, vy = (by - ay) / parts, l2 = vx * vx + vy * vy;
                    int c0 = Math.Max(0, (int)(Math.Min(px, px + vx) - max)), c1 = Math.Min(w, (int)(Math.Max(px, px + vx) + max) + 1);
                    int r0 = Math.Max(h0, (int)(Math.Min(py, py + vy) - max)), r1 = Math.Min(h1, (int)(Math.Max(py, py + vy) + max) + 1);
                    for (int y = r0; y < r1; y++)
                    {
                        float dy = y + 0.5f - py;
                        for (int x = c0, m = y * w + c0; x < c1; x++, m++)
                        {
                            if (cov[m] <= 0) continue;
                            float dx = x + 0.5f - px, t = l2 > 0 ? (dx * vx + dy * vy) / l2 : 0;
                            if (t < 0) t = 0; else if (t > 1) t = 1;
                            float ex = dx - vx * t, ey = dy - vy * t, e = ex * ex + ey * ey;
                            if (e < d[m]) d[m] = e;
                        }
                    }
                }
            }
            for (int i = h0 * w; i < h1 * w; i++) d[i] = cov[i] > 0 && d[i] < m2 ? (float)Math.Sqrt(d[i]) : max;
            });
            return d;
        }

        void DrawShadow(PaintShape s, float[] cov, int mx0, int my0, int mw, int mh, int pad, int[] br)
        {
            int w = mw + pad * 2, h = mh + pad * 2;
            var a = new int[w * h];
            for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++) a[(y + pad) * w + x + pad] = (int)(cov[y * mw + x] * 65280f);
            if (pad > 0)
            {
                var t = new int[a.Length];
                for (int k = 0; k < 3; k++)
                {
                    if (br[k] == 0) continue;
                    // 바깥은 비어 있어요 (넉넉히 넓혀 둬서 끝 값이 0)
                    int r = br[k], n = 2 * r + 1;
                    Work.Rows(h, w * 2, (r0, r1) =>
                    {
                        for (int y = r0; y < r1; y++)
                        {
                            int o = y * w, sum = 0;
                            for (int x = 0; x < Math.Min(r, w); x++) sum += a[o + x];
                            for (int x = 0; x < w; x++) { if (x + r < w) sum += a[o + x + r]; if (x - r - 1 >= 0) sum -= a[o + x - r - 1]; t[o + x] = sum / n; }
                        }
                    });
                    Work.Rows(w, h * 2, (c0, c1) =>
                    {
                        var col = new int[w];
                        for (int y = 0; y < Math.Min(r, h); y++) for (int x = c0; x < c1; x++) col[x] += t[y * w + x];
                        for (int y = 0; y < h; y++)
                        {
                            int o = y * w, add = (y + r) * w, rem = (y - r - 1) * w;
                            bool ad = y + r < h, rm = y - r - 1 >= 0;
                            for (int x = c0; x < c1; x++) { int v = col[x]; if (ad) v += t[add + x]; if (rm) v -= t[rem + x]; col[x] = v; a[o + x] = v / n; }
                        }
                    });
                }
            }
            int sx = mx0 - pad + s.ShadowX, sy = my0 - pad + s.ShadowY;
            var fill = new FillAt(s.Shadow, s, s.ShadowX, s.ShadowY);
            float mul = s.ShadowA / 65280f * 255f;
            int ya = Math.Max(0, sy), yb = Math.Min(H, sy + h);
            Work.Rows(yb - ya, w * 2, (r0, r1) => {
            for (int y = ya + r0; y < ya + r1; y++)
                for (int x = Math.Max(0, sx), i = (y * W + x) * 4, m = (y - sy) * w + x - sx, e = Math.Min(W, sx + w); x < e; x++, i += 4, m++)
                {
                    byte v = B(a[m] * mul);
                    if (v != 0) OverPx(i, fill.At(x, y), v / 255f);
                }
            });
        }

        /// <summary>도형 + 그림자가 닿는 캔버스 안 네모.</summary>
        bool Area(PaintShape s, out int x0, out int y0, out int x1, out int y1)
        {
            Bounds(s, out x0, out y0, out x1, out y1);
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(W, x1); y1 = Math.Min(H, y1);
            return x1 > x0 && y1 > y0;
        }

        /// <summary>캔버스와 상관없이 닿는 네모 전체.</summary>
        static void Bounds(PaintShape s, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = y0 = int.MaxValue; x1 = y1 = int.MinValue;
            foreach (var p in s.Placed())
            {
                float el, et, er, eb;
                p.Extent(out el, out et, out er, out eb);
                int l = (int)Math.Floor(el) - 1, t = (int)Math.Floor(et) - 1, r = (int)Math.Ceiling(er) + 1, b = (int)Math.Ceiling(eb) + 1;
                x0 = Math.Min(x0, l); y0 = Math.Min(y0, t); x1 = Math.Max(x1, r); y1 = Math.Max(y1, b);
                if (p.ShadowA <= 0) continue;
                int pad = 0;
                if (p.ShadowBlur >= 1) { var br = new int[3]; BoxRadii(p.ShadowBlur, br); pad = br[0] + br[1] + br[2]; }
                x0 = Math.Min(x0, l + p.ShadowX - pad); y0 = Math.Min(y0, t + p.ShadowY - pad);
                x1 = Math.Max(x1, r + p.ShadowX + pad); y1 = Math.Max(y1, b + p.ShadowY + pad);
            }
        }

        /// <summary>상자에 꽉 차는 모양의 점들 (이미지 px). 이름: rect, round, circle, triangle, star, heart.</summary>
        public static List<float> Shape(string name, float x, float y, float w, float h)
        {
            var u = new List<float>();
            switch (name)
            {
                case "round":
                    {
                        float r = Math.Min(w, h) * 0.2f, rx = w > 0 ? r / w : 0, ry = h > 0 ? r / h : 0;
                        for (int c = 0; c < 4; c++)
                            for (int i = 0; i <= 12; i++)
                            {
                                double a = Math.PI * (1 + c * 0.5 + i / 24.0);
                                float ox = c == 0 || c == 3 ? rx : 1 - rx, oy = c < 2 ? ry : 1 - ry;
                                u.Add(ox + rx * (float)Math.Cos(a)); u.Add(oy + ry * (float)Math.Sin(a));
                            }
                        break;
                    }
                case "circle":
                    for (int i = 0; i < 128; i++) { double a = Math.PI * i / 64; u.Add(0.5f + 0.5f * (float)Math.Cos(a)); u.Add(0.5f + 0.5f * (float)Math.Sin(a)); }
                    break;
                case "triangle": u.AddRange(new[] { 0.5f, 0, 1, 1, 0, 1 }); break;
                case "star":
                case "heart":
                    for (int i = 0; i < (name == "star" ? 10 : 128); i++)
                    {
                        if (name == "star") { double a = Math.PI * i / 5 - Math.PI / 2, r = i % 2 == 0 ? 1 : 0.42; u.Add((float)(Math.Cos(a) * r)); u.Add((float)(Math.Sin(a) * r)); }
                        else { double t = Math.PI * i / 64, s = Math.Sin(t); u.Add((float)(16 * s * s * s)); u.Add((float)-(13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t))); }
                    }
                    float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                    for (int i = 0; i < u.Count; i += 2) { x0 = Math.Min(x0, u[i]); x1 = Math.Max(x1, u[i]); y0 = Math.Min(y0, u[i + 1]); y1 = Math.Max(y1, u[i + 1]); }
                    for (int i = 0; i < u.Count; i += 2) { u[i] = (u[i] - x0) / (x1 - x0); u[i + 1] = (u[i + 1] - y0) / (y1 - y0); }
                    break;
                default: u.AddRange(new float[] { 0, 0, 1, 0, 1, 1, 0, 1 }); break;
            }
            for (int i = 0; i < u.Count; i += 2) { u[i] = x + u[i] * w; u[i + 1] = y + u[i + 1] * h; }
            return u;
        }

        // ── 마무리 ──
        /// <summary>보이는 픽셀이 있는 네모. 다 비었으면 false.</summary>
        public unsafe bool Bounds(out int x0, out int y0, out int x1, out int y1)
        {
            x0 = W; y0 = H; x1 = 0; y1 = 0;
            fixed (byte* p = Px)
                for (int y = 0; y < H; y++)
                {
                    uint* q = (uint*)p + (long)y * W; int l = 0, r = W;
                    while (l < W && q[l] < 0x01000000u) l++;
                    if (l == W) continue;
                    while (q[r - 1] < 0x01000000u) r--;
                    if (l < x0) x0 = l; if (r > x1) x1 = r;
                    if (y < y0) y0 = y; y1 = y + 1;
                }
            return x1 > x0;
        }

        /// <summary>네모 부분만 PNG로.</summary>
        public byte[] Encode(int x0, int y0, int x1, int y1)
        {
            int w = x1 - x0, h = y1 - y0, stride = w * 4;
            var raw = new byte[(stride + 1) * h];
            Work.Rows(h, w * 8, (r0, r1) =>
            {
                var prev = new byte[stride]; var cur = new byte[stride];
                if (r0 > 0) { Buffer.BlockCopy(Px, ((y0 + r0 - 1) * W + x0) * 4, prev, 0, stride); for (int i = 3; i < stride; i += 4) if (prev[i] == 0) prev[i - 3] = prev[i - 2] = prev[i - 1] = 0; }
                var tries = new[] { new byte[stride], new byte[stride], new byte[stride] };
                var kinds = new byte[] { 1, 2, 4 };
            for (int y = r0; y < r1; y++)
            {
                Buffer.BlockCopy(Px, ((y0 + y) * W + x0) * 4, cur, 0, stride);
                for (int i = 3; i < stride; i += 4) if (cur[i] == 0) cur[i - 3] = cur[i - 2] = cur[i - 1] = 0; // 지운 곳의 색은 남기지 않아요 (용량)
                int best = 0; long bestSum = long.MaxValue;
                for (int k = 0; k < 3; k++)
                {
                    var o = tries[k]; long sum = 0;
                    for (int i = 0; i < stride; i++)
                    {
                        int a = i >= 4 ? cur[i - 4] : 0, b = prev[i], p;
                        if (k == 0) p = a;
                        else if (k == 1) p = b;
                        else
                        {
                            int c = i >= 4 ? prev[i - 4] : 0, pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
                            p = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                        }
                        byte v = (byte)(cur[i] - p);
                        o[i] = v;
                        sum += v < 128 ? v : 256 - v;
                    }
                    if (sum < bestSum) { bestSum = sum; best = k; }
                }
                int at = y * (stride + 1);
                raw[at] = kinds[best];
                Buffer.BlockCopy(tries[best], 0, raw, at + 1, stride);
                var t = prev; prev = cur; cur = t;
            }
            });
            var ms = new MemoryStream();
            ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
            var hd = new byte[13];
            Put(hd, 0, w); Put(hd, 4, h); hd[8] = 8; hd[9] = 6;
            Chunk(ms, "IHDR", hd, 13);
            var z = new MemoryStream();
            z.WriteByte(0x78); z.WriteByte(0x9C);
            using (var ds = new DeflateStream(z, CompressionMode.Compress, true)) ds.Write(raw, 0, raw.Length);
            uint s1 = 1, s2 = 0;
            for (int i = 0; i < raw.Length;)
            {
                int end = Math.Min(raw.Length, i + 5000);
                for (; i < end; i++) { s1 += raw[i]; s2 += s1; }
                s1 %= 65521; s2 %= 65521;
            }
            var ad = new byte[4]; Put(ad, 0, (int)(s2 << 16 | s1)); z.Write(ad, 0, 4);
            Chunk(ms, "IDAT", z.GetBuffer(), (int)z.Length);
            Chunk(ms, "IEND", ad, 0);
            return ms.ToArray();
        }

        static void Put(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

        static uint[] crcTable;
        static void Chunk(Stream s, string type, byte[] d, int n)
        {
            if (crcTable == null)
            {
                var t = new uint[256];
                for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; }
                crcTable = t;
            }
            var b = new byte[4];
            Put(b, 0, n); s.Write(b, 0, 4);
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < 4; i++) { b[i] = (byte)type[i]; crc = crcTable[(crc ^ b[i]) & 255] ^ (crc >> 8); }
            s.Write(b, 0, 4);
            for (int i = 0; i < n; i++) crc = crcTable[(crc ^ d[i]) & 255] ^ (crc >> 8);
            s.Write(d, 0, n);
            Put(b, 0, (int)(crc ^ 0xFFFFFFFF)); s.Write(b, 0, 4);
        }
    }
}
