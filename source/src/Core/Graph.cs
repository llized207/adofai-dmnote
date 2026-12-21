// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 8f753ed)의 그래프 요소 규칙
// (GraphPanel.tsx, GraphFace.tsx, useAnimatedGraphHistory.ts)을 C#으로 옮기고 고친 부분이 있어요.
// 수정: 2026-12-21, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 삼각형 묶음 (꼭짓점 3개씩). 좌표는 그림 상자 안 원래 px (왼쪽 위 0,0).
    /// 그래프처럼 매 프레임 모양이 바뀌는 그림에 써요.
    /// </summary>
    public sealed class TriMesh
    {
        // 배열로 (List.Add보다 빨라요). 꼭짓점 i: (Pos[2i], Pos[2i+1]), Col[i]
        public float[] Pos = new float[192];
        public RGBA[] Col = new RGBA[96];
        public int Count;
        /// <summary>모양이 바뀔 때마다 올라가요 (그리는 쪽 캐시용).</summary>
        public int Version;
        public void Clear() { Count = 0; Version++; }

        // 상자 밖은 잘라요 (overflow: hidden)
        public float ClipW, ClipH;

        static readonly float[] ax = new float[24], ay = new float[24], bx = new float[24], by = new float[24];
        static readonly RGBA[] ac = new RGBA[24], bc = new RGBA[24];

        public void Tri(float x0, float y0, RGBA c0, float x1, float y1, RGBA c1, float x2, float y2, RGBA c2)
        {
            if (c0.A <= 0 && c1.A <= 0 && c2.A <= 0) return;
            float minX = Math.Min(x0, Math.Min(x1, x2)), maxX = Math.Max(x0, Math.Max(x1, x2));
            float minY = Math.Min(y0, Math.Min(y1, y2)), maxY = Math.Max(y0, Math.Max(y1, y2));
            if (maxX <= 0 || maxY <= 0 || minX >= ClipW || minY >= ClipH) return;
            if (minX >= 0 && minY >= 0 && maxX <= ClipW && maxY <= ClipH)
            {
                Add(x0, y0, c0); Add(x1, y1, c1); Add(x2, y2, c2);
                return;
            }
            // 잘라내기 (Sutherland–Hodgman, 네 변)
            int n = 3;
            ax[0] = x0; ay[0] = y0; ac[0] = c0; ax[1] = x1; ay[1] = y1; ac[1] = c1; ax[2] = x2; ay[2] = y2; ac[2] = c2;
            n = ClipEdge(ax, ay, ac, n, bx, by, bc, 0, 0); if (n < 3) return;
            n = ClipEdge(bx, by, bc, n, ax, ay, ac, 1, ClipW); if (n < 3) return;
            n = ClipEdge(ax, ay, ac, n, bx, by, bc, 2, 0); if (n < 3) return;
            n = ClipEdge(bx, by, bc, n, ax, ay, ac, 3, ClipH); if (n < 3) return;
            for (int i = 1; i + 1 < n; i++) { Add(ax[0], ay[0], ac[0]); Add(ax[i], ay[i], ac[i]); Add(ax[i + 1], ay[i + 1], ac[i + 1]); }
        }

        void Add(float x, float y, RGBA c)
        {
            if (Count >= Col.Length)
            {
                Array.Resize(ref Col, Col.Length * 2);
                Array.Resize(ref Pos, Col.Length * 2);
            }
            Pos[2 * Count] = x; Pos[2 * Count + 1] = y; Col[Count] = c; Count++;
        }

        // edge: 0 x>=v, 1 x<=v, 2 y>=v, 3 y<=v
        static int ClipEdge(float[] sx, float[] sy, RGBA[] sc, int n, float[] dx, float[] dy, RGBA[] dc, int edge, float v)
        {
            int m = 0;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float di = Dist(sx[i], sy[i], edge, v), dj = Dist(sx[j], sy[j], edge, v);
                bool ii = di >= 0, jj = dj >= 0;
                if (ii && m < 24) { dx[m] = sx[i]; dy[m] = sy[i]; dc[m] = sc[i]; m++; }
                if (ii != jj && m < 24)
                {
                    float t = di / (di - dj);
                    dx[m] = sx[i] + (sx[j] - sx[i]) * t; dy[m] = sy[i] + (sy[j] - sy[i]) * t;
                    dc[m] = RGBA.Lerp(sc[i], sc[j], t);
                    m++;
                }
            }
            return m;
        }

        static float Dist(float x, float y, int edge, float v)
        {
            switch (edge)
            {
                case 0: return x - v;
                case 1: return v - x;
                case 2: return y - v;
                default: return v - y;
            }
        }

        public void Quad(float x0, float y0, RGBA c0, float x1, float y1, RGBA c1, float x2, float y2, RGBA c2, float x3, float y3, RGBA c3)
        {
            Tri(x0, y0, c0, x1, y1, c1, x2, y2, c2);
            Tri(x0, y0, c0, x2, y2, c2, x3, y3, c3);
        }
    }

    /// <summary>
    /// 그래프 요소 (DM Note graphPositions). 스탯 값을 0.05초마다 쌓아 선·막대로 그려요.
    /// </summary>
    public sealed class GraphState
    {
        public const double TickSec = 0.05;   // GRAPH_TICK_MS
        public const int UpdateMs = 100;      // GRAPH_UPDATE_MS (기록 칸 수 계산)
        const double AnimSec = 0.15;

        public string StatType = "kps";
        public bool Bar;
        public int SpeedMs = 1000;
        public RGBA Color = Css.ParseOr("#86EFAC", RGBA.White);
        public bool ShowAvg = true;
        public bool Animate = true;

        float[] hist, cur, start;
        double nextTick = -1, animT0 = -10;
        int maxVal = 1; long sum; int cnt; int avg;
        public readonly TriMesh Mesh = new TriMesh();
        /// <summary>평균 점선 (평균이 바뀔 때만 다시 만들어요).</summary>
        public readonly TriMesh AvgMesh = new TriMesh();
        bool dirty = true, animating;
        float bw = -1, bh = -1, bf = -1; int bmode = -1; float lastAvgY = float.NaN, lastAvgW = -1;

        static readonly float[] Preview = { 8, 10, 11, 13, 12, 14, 15, 16, 14, 13, 12, 14, 15, 14, 14 };

        public static int NormSpeed(float v)
        {
            if (float.IsNaN(v) || v <= 0) return 1000;
            return (int)Math.Max(500, Math.Min(60000, Math.Round(v)));
        }

        public static GraphState Parse(Dictionary<string, object> raw)
        {
            var g = new GraphState();
            g.StatType = J.Str(raw, "statType", "kps") ?? "kps";
            g.Bar = J.Str(raw, "graphType", "line") == "bar";
            g.SpeedMs = NormSpeed(J.Num(raw, "graphSpeed", 1000));
            string col = J.Str(raw, "graphColor");
            g.Color = Css.ParseOr(string.IsNullOrEmpty(col) ? "#86EFAC" : col, Css.ParseOr("#86EFAC", RGBA.White));
            g.ShowAvg = J.Bool(raw, "showAvgLine", true);
            g.Animate = J.Bool(raw, "graphAnimationEnabled", true);
            int n = Math.Max(1, (int)Math.Ceiling(g.SpeedMs / (double)UpdateMs));
            g.hist = new float[n]; g.cur = new float[n]; g.start = new float[n];
            return g;
        }

        public void Reset()
        {
            Array.Clear(hist, 0, hist.Length); Array.Clear(cur, 0, cur.Length);
            maxVal = 1; sum = 0; cnt = 0; avg = 0; nextTick = -1; animT0 = -10;
        }

        /// <summary>값 쌓기 (오버레이). value = 지금 스탯 값.</summary>
        public void Tick(double now, int value)
        {
            if (nextTick < 0 || now < nextTick - 1.0) nextTick = now;
            int guard = 0;
            bool changed = false;
            while (now >= nextTick && guard++ < 50)
            {
                nextTick += TickSec;
                if (value > maxVal) maxVal = value;
                if (value > 0) { sum += value; cnt++; }
                avg = cnt > 0 ? (int)Math.Round((double)sum / cnt, MidpointRounding.AwayFromZero) : 0;
                Array.Copy(hist, 1, hist, 0, hist.Length - 1);
                hist[hist.Length - 1] = value;
                changed = true;
            }
            if (guard >= 50) nextTick = now + TickSec;
            if (changed)
            {
                // 값이 하나도 안 바뀌었으면 (쉬는 중: 전부 0) 다시 그리지 않아요
                bool same = !animating;
                if (same) for (int i = 0; i < hist.Length; i++) if (hist[i] != cur[i]) { same = false; break; }
                if (same) return;
                Array.Copy(cur, start, cur.Length);
                animT0 = now;
                animating = true;
                dirty = true;
            }
            if (!animating) return;
            if (!Animate) { Array.Copy(hist, cur, cur.Length); animating = false; dirty = true; return; }
            double p = Math.Min(1.0, (now - animT0) / AnimSec);
            float e = (float)(1 - (1 - p) * (1 - p) * (1 - p));
            for (int i = 0; i < cur.Length; i++) cur[i] = start[i] + (hist[i] - start[i]) * e;
            if (p >= 1) animating = false;
            dirty = true;
        }

        /// <summary>
        /// 그리기. w·h = 테두리 안쪽 크기, feather = 1화면 px (원래 px 단위, 선 가장자리 부드럽게).
        /// preview면 편집 화면용 고정 기록.
        /// </summary>
        double lastBuild = -10;

        public void Build(float w, float h, float feather, bool preview) { Build(w, h, feather, preview, double.MaxValue); }

        /// <summary>now: 애니메이션 중에는 1/90초에 한 번만 다시 만들어요 (눈으로는 차이 없음).</summary>
        public void Build(float w, float h, float feather, bool preview, double now)
        {
            int mode = preview ? 1 : 0;
            bool same = w == bw && h == bh && feather == bf && mode == bmode;
            if (!dirty && same) return; // 그대로
            if (same && animating && now - lastBuild < 1 / 90.0 && now >= lastBuild) return;
            lastBuild = now;
            dirty = false; bw = w; bh = h; bf = feather; bmode = mode;
            var m = Mesh;
            m.Clear();
            m.ClipW = w; m.ClipH = h;
            if (w <= 0 || h <= 0) { AvgMesh.Clear(); return; }
            float[] data = preview ? Preview : cur;
            float max = preview ? 18 : Math.Max(maxVal, 1);
            float av = preview ? 12 : avg;
            if (Bar) { BuildBars(m, data, max, w, h); if (AvgMesh.Count > 0) AvgMesh.Clear(); lastAvgY = float.NaN; }
            else
            {
                BuildLine(m, data, max, w, h, feather);
                float ay = ShowAvg ? h * (1 - Math.Min(av / max, 1f)) : float.NaN;
                if (!(ay == lastAvgY) || w != lastAvgW || (float.IsNaN(ay) != float.IsNaN(lastAvgY)))
                {
                    lastAvgY = ay; lastAvgW = w;
                    var am = AvgMesh;
                    am.Clear();
                    am.ClipW = w; am.ClipH = h;
                    if (!float.IsNaN(ay))
                    {
                        // 평균선 (점선 2,2 · 두께 1 · 투명도 0.5)
                        var ca = Alpha(0.5f);
                        for (float x = 0; x < w; x += 4)
                        {
                            float xe = Math.Min(w, x + 2);
                            am.Quad(x, ay - 0.5f, ca, xe, ay - 0.5f, ca, xe, ay + 0.5f, ca, x, ay + 0.5f, ca);
                        }
                    }
                }
            }
        }

        static float Y(float v, float max, float h) { return v <= 0 ? h * 1.01f : h * (1 - Math.Min(v / max, 1f)); }

        RGBA Alpha(float a) { return Color.WithAlpha(Color.A * a); }

        float[] ys = new float[0], xs = new float[0];

        void BuildLine(TriMesh m, float[] d, float max, float w, float h, float f)
        {
            int n = d.Length;
            float den = Math.Max(n - 1, 1);
            float baseY = h * 1.01f;
            if (ys.Length < n) { ys = new float[n]; xs = new float[n]; }
            for (int i = 0; i < n; i++) { ys[i] = Y(d[i], max, h); xs[i] = i / den * w; }
            // 채우기 (왼쪽 0.05 → 오른쪽 0.15)
            for (int i = 0; i + 1 < n; i++)
            {
                float x0 = xs[i], x1 = xs[i + 1];
                var c0 = Alpha(0.05f + 0.10f * x0 / w); var c1 = Alpha(0.05f + 0.10f * x1 / w);
                m.Quad(x0, ys[i], c0, x1, ys[i + 1], c1, x1, baseY, c1, x0, baseY, c0);
            }
            if (n < 2) return;
            // 선 (두께 2, 왼쪽 0.3 → 오른쪽 1). 가장자리는 1화면 px 부드럽게
            float hw = 1f;
            float inner = Math.Max(0.01f, hw - f * 0.5f), outer = hw + f * 0.5f;
            float pX = 0, pY = 0, pIx = 0, pIy = 0, pOx = 0, pOy = 0; RGBA pc = default(RGBA);
            for (int i = 0; i < n; i++)
            {
                float x = xs[i], y = ys[i];
                // 이 점의 법선 (꺾이는 곳은 두 선의 가운데, 너무 길어지지 않게)
                float nx, ny, k;
                float dx0 = 0, dy0 = 0, dx1 = 0, dy1 = 0;
                if (i > 0) { dx0 = x - xs[i - 1]; dy0 = y - ys[i - 1]; Norm(ref dx0, ref dy0); }
                if (i + 1 < n) { dx1 = xs[i + 1] - x; dy1 = ys[i + 1] - y; Norm(ref dx1, ref dy1); }
                if (i == 0) { nx = -dy1; ny = dx1; k = 1; }
                else if (i + 1 == n) { nx = -dy0; ny = dx0; k = 1; }
                else
                {
                    float n0x = -dy0, n0y = dx0, n1x = -dy1, n1y = dx1;
                    nx = n0x + n1x; ny = n0y + n1y;
                    if (Math.Abs(nx) + Math.Abs(ny) < 1e-4f) { nx = n1x; ny = n1y; }
                    Norm(ref nx, ref ny);
                    float dot = nx * n1x + ny * n1y;
                    k = 1f / Math.Max(dot, 0.5f);
                }
                var c = Alpha(0.3f + 0.7f * x / w);
                var c0 = c.WithAlpha(0);
                float ix = nx * inner * k, iy = ny * inner * k, ox = nx * outer * k, oy = ny * outer * k;
                if (i > 0)
                {
                    // 바깥 깃털 + 가운데 + 반대쪽 깃털
                    m.Quad(pX + pOx, pY + pOy, pc.WithAlpha(0), x + ox, y + oy, c0, x + ix, y + iy, c, pX + pIx, pY + pIy, pc);
                    m.Quad(pX + pIx, pY + pIy, pc, x + ix, y + iy, c, x - ix, y - iy, c, pX - pIx, pY - pIy, pc);
                    m.Quad(pX - pIx, pY - pIy, pc, x - ix, y - iy, c, x - ox, y - oy, c0, pX - pOx, pY - pOy, pc.WithAlpha(0));
                }
                pX = x; pY = y; pIx = ix; pIy = iy; pOx = ox; pOy = oy; pc = c;
            }
        }

        static void Norm(ref float x, ref float y)
        {
            float l = (float)Math.Sqrt(x * x + y * y);
            if (l > 1e-6f) { x /= l; y /= l; }
        }

        void BuildBars(TriMesh m, float[] d, float max, float w, float h)
        {
            int n = d.Length;
            if (n <= 0) return;
            float gap = 1f;
            float bw = Math.Max((w - gap * (n - 1)) / n, 0);
            // 그라데이션은 그려지는 막대들의 범위 기준 (SVG objectBoundingBox)
            float gx0 = float.MaxValue, gx1 = float.MinValue;
            for (int i = 0; i < n; i++)
                if (Math.Min(d[i] / max, 1f) > 0) { float x = i * (bw + gap); gx0 = Math.Min(gx0, x); gx1 = Math.Max(gx1, x + bw); }
            if (gx0 > gx1) return;
            float gw = Math.Max(gx1 - gx0, 1e-3f);
            for (int i = 0; i < n; i++)
            {
                float norm = Math.Min(d[i] / max, 1f);
                if (norm <= 0) continue;
                float x = i * (bw + gap), r = x + bw, top = h * (1 - norm);
                float rx = Math.Min(2f, bw / 2f), ry = Math.Min(2f, norm * h);
                var cl = Alpha(0.3f + 0.7f * (x - gx0) / gw);
                var cr = Alpha(0.3f + 0.7f * (r - gx0) / gw);
                var clx = Alpha(0.3f + 0.7f * (x + rx - gx0) / gw);
                var crx = Alpha(0.3f + 0.7f * (r - rx - gx0) / gw);
                // 몸통
                m.Quad(x, top + ry, cl, r, top + ry, cr, r, h, cr, x, h, cl);
                // 위 가운데 띠
                if (r - rx > x + rx) m.Quad(x + rx, top, clx, r - rx, top, crx, r - rx, top + ry, crx, x + rx, top + ry, clx);
                // 둥근 모서리 (2차 곡선)
                Corner(m, x, top + ry, x, top, x + rx, top, x + rx, top + ry, cl, clx);
                Corner(m, r - rx, top, r, top, r, top + ry, r - rx, top + ry, crx, cr);
            }
        }

        // p0 → (제어 c) → p2 곡선과 중심 (ox, oy) 사이를 부채꼴로 채워요
        static void Corner(TriMesh m, float p0x, float p0y, float cx, float cy, float p2x, float p2y, float ox, float oy, RGBA c0, RGBA c2)
        {
            const int S = 4;
            float lx = p0x, ly = p0y; RGBA lc = c0;
            for (int s = 1; s <= S; s++)
            {
                float t = s / (float)S, u = 1 - t;
                float x = u * u * p0x + 2 * u * t * cx + t * t * p2x;
                float y = u * u * p0y + 2 * u * t * cy + t * t * p2y;
                var c = RGBA.Lerp(c0, c2, t);
                m.Tri(ox, oy, RGBA.Lerp(c0, c2, 0.5f), lx, ly, lc, x, y, c);
                lx = x; ly = y; lc = c;
            }
        }
    }
}

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 노브 요소 (DM Note knobPositions). 축 값(회전 수)을 모아 면 전체를 돌려요.
    /// 이 모드는 마우스 휠을 축으로 써요 ("WHEEL:VERTICAL" / "WHEEL:HORIZONTAL", 24칸 = 1바퀴).
    /// </summary>
    public sealed class KnobState
    {
        public string AxisId = "";
        public float Sensitivity = 1;
        public bool Reverse;
        public double Accum;            // 누적 회전 수
        double from, to, t0 = -10;      // 0.1초 선형 이동 (CSS transition)
        public double LastMove = -10;
        public readonly TriMesh Indicator = new TriMesh();

        public static KnobState Parse(Dictionary<string, object> raw)
        {
            var k = new KnobState();
            k.AxisId = J.Str(raw, "axisId", "") ?? "";
            var input = J.Obj(raw, "input");
            if (k.AxisId.Length == 0 && input != null && J.Str(input, "type") == "axis") k.AxisId = J.Str(input, "axisId", "") ?? "";
            k.Sensitivity = J.Num(raw, "sensitivity", 1);
            if (float.IsNaN(k.Sensitivity) || float.IsInfinity(k.Sensitivity)) k.Sensitivity = 1;
            k.Reverse = J.Bool(raw, "reverse", false);
            return k;
        }

        public void Add(double revs, double now)
        {
            from = Angle(now);
            Accum += revs;
            to = Accum * 360.0 * Sensitivity * (Reverse ? -1 : 1);
            t0 = now;
            LastMove = now;
        }

        public double Angle(double now)
        {
            double p = Math.Min(1.0, Math.Max(0.0, (now - t0) / 0.1));
            return from + (to - from) * p;
        }

        /// <summary>회전 중(멈춘 뒤 0.15초까지)은 입력 상태.</summary>
        public bool Active(double now) { return now - LastMove < 0.15; }

        /// <summary>표시 막대: 위 12%, 가운데, 너비 8%, 높이 76%, 둥근 4px.</summary>
        float iw = -1, ih = -1; RGBA ic;
        public void BuildIndicator(float w, float h, RGBA c)
        {
            if (w == iw && h == ih && c.R == ic.R && c.G == ic.G && c.B == ic.B && c.A == ic.A) return; // 그대로
            iw = w; ih = h; ic = c;
            var m = Indicator;
            m.Clear();
            m.ClipW = w; m.ClipH = h;
            float bw = w * 0.08f, bh = h * 0.76f, x = (w - bw) / 2f, y = h * 0.12f;
            float r = Math.Min(4f, Math.Min(bw, bh) / 2f);
            m.Quad(x, y + r, c, x + bw, y + r, c, x + bw, y + bh - r, c, x, y + bh - r, c);
            m.Quad(x + r, y, c, x + bw - r, y, c, x + bw - r, y + r, c, x + r, y + r, c);
            m.Quad(x + r, y + bh - r, c, x + bw - r, y + bh - r, c, x + bw - r, y + bh, c, x + r, y + bh, c);
            Arc(m, x + r, y + r, r, 180, 270, c);
            Arc(m, x + bw - r, y + r, r, 270, 360, c);
            Arc(m, x + bw - r, y + bh - r, r, 0, 90, c);
            Arc(m, x + r, y + bh - r, r, 90, 180, c);
        }

        static void Arc(TriMesh m, float cx, float cy, float r, float a0, float a1, RGBA c)
        {
            const int S = 4;
            for (int i = 0; i < S; i++)
            {
                double b0 = (a0 + (a1 - a0) * i / S) * Math.PI / 180, b1 = (a0 + (a1 - a0) * (i + 1) / S) * Math.PI / 180;
                m.Tri(cx, cy, c, cx + r * (float)Math.Cos(b0), cy + r * (float)Math.Sin(b0), c, cx + r * (float)Math.Cos(b1), cy + r * (float)Math.Sin(b1), c);
            }
        }
    }
}
