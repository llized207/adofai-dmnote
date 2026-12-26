// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 스마트 가이드: 옮기거나 크기를 바꿀 때 다른 요소의 가장자리·가운데에 착 붙고,
    /// 다른 요소와 같은 너비·높이가 되면 거기에 맞춰져요. 분홍 선·"같은 크기" 표시로 보여줘요.
    /// Alt를 누르고 끌면 붙지 않아요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        struct SBox { public float X, Y, W, H; public float R { get { return X + W; } } public float B { get { return Y + H; } } }
        struct Guide { public bool Vertical; public float At, From, To; }

        readonly List<SBox> snapTargets = new List<SBox>();
        readonly List<Guide> guides = new List<Guide>();
        readonly List<SBox> sizeMatches = new List<SBox>();
        string sizeBadge;
        float moveDX, moveDY;
        SBox snapStart;

        const float SnapPx = 6f; // 화면에서 이만큼 가까우면 붙어요

        static SBox AabbOf(Dictionary<string, object> el)
        {
            float x = J.Num(el, "dx", 0), y = J.Num(el, "dy", 0), w = J.Num(el, "width", 60), h = J.Num(el, "height", 60), r = J.Num(el, "rotation", 0);
            if (Mathf.Abs(r) < 0.01f) return new SBox { X = x, Y = y, W = w, H = h };
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            RotBounds(x, y, w, h, r, ref minX, ref minY, ref maxX, ref maxY);
            return new SBox { X = minX, Y = minY, W = maxX - minX, H = maxY - minY };
        }

        /// <summary>끌기 시작할 때: 고르지 않은 요소들의 상자를 모아 둬요.</summary>
        void BuildSnapTargets()
        {
            snapTargets.Clear(); guides.Clear(); sizeMatches.Clear(); sizeBadge = null;
            moveDX = moveDY = 0;
            var selected = new HashSet<int>(WithAttached(new List<int>(Selected()))); // 따라 움직이는 것에는 안 붙게
            for (int kind = 0; kind < KindCount; kind++)
            {
                var arr = ElemList(kind);
                if (arr == null) continue;
                for (int i = 0; i < arr.Count; i++)
                {
                    if (selected.Contains(Enc(kind, i))) continue;
                    var el = arr[i] as Dictionary<string, object>;
                    if (el == null || J.Bool(el, "hidden", false)) continue;
                    var b = AabbOf(el);
                    if (b.W <= 0 || b.H <= 0) continue;
                    snapTargets.Add(b);
                }
            }
            BuildGapPairs();
            Rect stage; if (Stage(out stage)) snapTargets.Add(new SBox { X = stage.x, Y = stage.y, W = stage.width, H = stage.height }); // 게임 화면 가장자리·가운데에도 붙어요
        }

        void ClearSnap() { guides.Clear(); sizeMatches.Clear(); sizeBadge = null; gaps.Clear(); }

        float SnapThr { get { return SnapPx * K / Z; } }

        // 왼쪽·가운데·오른쪽, 위·가운데·아래 (끄는 동안 수천 번 불려서 배열을 새로 안 만들어요)
        static float X3(ref SBox b, int i) { return i == 0 ? b.X : i == 1 ? b.X + b.W / 2 : b.X + b.W; }
        static float Y3(ref SBox b, int i) { return i == 0 ? b.Y : i == 1 ? b.Y + b.H / 2 : b.Y + b.H; }

        static void Near(float d, float thr, ref float best) { float a = Mathf.Abs(d); if (a <= thr && a < Mathf.Abs(best)) best = d; }

        struct Gap { public bool Horizontal; public float A, B, At; } // 간격 표시: A~B 사이, 수직 위치 At
        readonly List<Gap> gaps = new List<Gap>();
        // 끌기 시작할 때 미리: 이웃 쌍 사이 간격 (가로·세로)
        readonly List<Gap> hPairs = new List<Gap>(), vPairs = new List<Gap>();
        readonly List<float> hGapVals = new List<float>(), vGapVals = new List<float>();
        // 간격 크기 순으로 줄 세운 것 (같은 간격인 쌍을 바로 찾으려고): 크기, 쌍 번호
        float[] hSort = new float[0], vSort = new float[0]; int[] hAt = new int[0], vAt = new int[0];
        readonly List<int> gapHit = new List<int>();
        readonly List<SBox> near = new List<SBox>();

        static void SortGaps(List<Gap> pairs, out float[] val, out int[] at)
        {
            val = new float[pairs.Count]; at = new int[pairs.Count];
            for (int i = 0; i < val.Length; i++) { val[i] = pairs[i].B - pairs[i].A; at[i] = i; }
            Array.Sort(val, at);
        }

        void BuildGapPairs()
        {
            hPairs.Clear(); vPairs.Clear(); hGapVals.Clear(); vGapVals.Clear();
            for (int i = 0; i < snapTargets.Count; i++)
                for (int j = 0; j < snapTargets.Count; j++)
                {
                    if (i == j) continue;
                    var a = snapTargets[i]; var b = snapTargets[j];
                    float gh = b.X - a.R, gv = b.Y - a.B;
                    if (gh > 0.5f && gh <= 400 && OverlapY(a, b) && hPairs.Count < 4000)
                    {
                        hPairs.Add(new Gap { Horizontal = true, A = a.R, B = b.X, At = (Mathf.Max(a.Y, b.Y) + Mathf.Min(a.B, b.B)) / 2 });
                        AddVal(hGapVals, gh);
                    }
                    if (gv > 0.5f && gv <= 400 && OverlapX(a, b) && vPairs.Count < 4000)
                    {
                        vPairs.Add(new Gap { Horizontal = false, A = a.B, B = b.Y, At = (Mathf.Max(a.X, b.X) + Mathf.Min(a.R, b.R)) / 2 });
                        AddVal(vGapVals, gv);
                    }
                }
            SortGaps(hPairs, out hSort, out hAt); SortGaps(vPairs, out vSort, out vAt);
        }

        static void AddVal(List<float> l, float v) { foreach (var x in l) if (Mathf.Abs(x - v) < 0.05f) return; if (l.Count < 200) l.Add(v); }

        static bool OverlapY(SBox a, SBox b) { return a.Y < b.B && b.Y < a.B; }
        static bool OverlapX(SBox a, SBox b) { return a.X < b.R && b.X < a.R; }

        /// <summary>격자 (없으면 1px 단위).</summary>
        float GridV(float v) { float g = settings.GridSnap; return g >= 1 ? Mathf.Round(v / g) * g : Mathf.Round(v); }
        const float SizeThr = 3f; // 다른 요소와 크기 차이가 3px 안이면 같은 크기로

        /// <summary>옮기기: 끈 거리(원래 좌표) → 붙인 거리.
        /// 정렬 가이드(가장자리·가운데) → 간격 일치 → 격자 순서로 붙어요.</summary>
        Vector2 SnapMove(Vector2 raw, SBox start, bool off)
        {
            ClearSnap(); gaps.Clear();
            if (off) return new Vector2(Mathf.Round(start.X + raw.x) - start.X, Mathf.Round(start.Y + raw.y) - start.Y);
            var box = new SBox { X = start.X + raw.x, Y = start.Y + raw.y, W = start.W, H = start.H };
            float thr = SnapThr, bx = float.MaxValue, by = float.MaxValue;
            if (settings.AlignGuide)
            {
                for (int n = 0; n < snapTargets.Count; n++)
                {
                    var t = snapTargets[n];
                    for (int i = 0; i < 3; i++)
                    {
                        float ax = X3(ref box, i), ay = Y3(ref box, i);
                        for (int j = 0; j < 3; j++) { Near(X3(ref t, j) - ax, thr, ref bx); Near(Y3(ref t, j) - ay, thr, ref by); }
                    }
                }
            }
            if (settings.SpacingGuide)
            {
                // 이미 있는 두 요소 사이 간격과 같게: 옆 요소에서 그 간격만큼 떨어진 자리
                near.Clear();
                for (int n = 0; n < snapTargets.Count; n++) if (OverlapY(snapTargets[n], box)) near.Add(snapTargets[n]);
                foreach (var g in hGapVals)
                    for (int n = 0; n < near.Count; n++) { var t = near[n]; Near((t.R + g) - box.X, thr, ref bx); Near((t.X - g) - box.R, thr, ref bx); }
                near.Clear();
                for (int n = 0; n < snapTargets.Count; n++) if (OverlapX(snapTargets[n], box)) near.Add(snapTargets[n]);
                foreach (var g in vGapVals)
                    for (int n = 0; n < near.Count; n++) { var t = near[n]; Near((t.B + g) - box.Y, thr, ref by); Near((t.Y - g) - box.B, thr, ref by); }
            }
            if (bx != float.MaxValue) raw.x += bx;
            else raw.x = GridV(start.X + raw.x) - start.X;
            if (by != float.MaxValue) raw.y += by;
            else raw.y = GridV(start.Y + raw.y) - start.Y;
            box.X = start.X + raw.x; box.Y = start.Y + raw.y;
            if (settings.AlignGuide) CollectGuides(box);
            if (settings.SpacingGuide) CollectGaps(box);
            return raw;
        }

        /// <summary>붙은 간격 표시: 상자와 이웃 사이, 같은 간격인 다른 쌍.</summary>
        void CollectGaps(SBox box)
        {
            foreach (var t in snapTargets)
            {
                if (OverlapY(t, box))
                {
                    float y = (Mathf.Max(box.Y, t.Y) + Mathf.Min(box.B, t.B)) / 2;
                    TryGap(true, box.X - t.R, t.R, box.X, y);
                    TryGap(true, t.X - box.R, box.R, t.X, y);
                }
                if (OverlapX(t, box))
                {
                    float x = (Mathf.Max(box.X, t.X) + Mathf.Min(box.R, t.R)) / 2;
                    TryGap(false, box.Y - t.B, t.B, box.Y, x);
                    TryGap(false, t.Y - box.B, box.B, t.Y, x);
                }
            }
        }

        void TryGap(bool horizontal, float g, float a, float b, float at)
        {
            if (g <= 0.5f) return;
            var pairs = horizontal ? hPairs : vPairs; var val = horizontal ? hSort : vSort; var idx = horizontal ? hAt : vAt;
            int lo = 0, hi = val.Length;
            while (lo < hi) { int m = (lo + hi) >> 1; if (val[m] <= g - 0.06f) lo = m + 1; else hi = m; }
            gapHit.Clear();
            for (; lo < val.Length && val[lo] < g + 0.06f; lo++) if (Mathf.Abs(val[lo] - g) < 0.05f) gapHit.Add(idx[lo]);
            if (gapHit.Count == 0) return;
            if (gaps.Count < 40)
            {
                gapHit.Sort(); // 원래 순서대로
                for (int i = 0; i < gapHit.Count && gaps.Count < 40; i++) gaps.Add(pairs[gapHit[i]]);
            }
            gaps.Add(new Gap { Horizontal = horizontal, A = a, B = b, At = at });
        }

        /// <summary>같은 자리의 선은 하나로 이어요 (다 끄는 상자를 지나서 늘 겹쳐요).</summary>
        void AddGuide(bool vertical, float at, float from, float to)
        {
            for (int i = 0; i < guides.Count; i++)
            {
                var g = guides[i];
                if (g.Vertical != vertical || g.At != at) continue;
                g.From = Mathf.Min(g.From, from); g.To = Mathf.Max(g.To, to); guides[i] = g;
                return;
            }
            guides.Add(new Guide { Vertical = vertical, At = at, From = from, To = to });
        }

        /// <summary>붙은 자리마다 분홍 선 (상자와 상대를 잇는 길이).</summary>
        void CollectGuides(SBox box)
        {
            for (int n = 0; n < snapTargets.Count; n++)
            {
                var t = snapTargets[n];
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
                {
                    float a = X3(ref box, i);
                    if (Mathf.Abs(a - X3(ref t, j)) < 0.05f) AddGuide(true, a, Mathf.Min(box.Y, t.Y), Mathf.Max(box.B, t.B));
                }
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
                {
                    float a = Y3(ref box, i);
                    if (Mathf.Abs(a - Y3(ref t, j)) < 0.05f) AddGuide(false, a, Mathf.Min(box.X, t.X), Mathf.Max(box.R, t.R));
                }
            }
        }

        /// <summary>크기 바꾸기 (회전 없는 상자): 움직이는 변을 가장자리·가운데나 같은 너비·높이에 맞춰요.</summary>
        void SnapResize(ref float l, ref float r, ref float t, ref float b, bool off)
        {
            ClearSnap();
            if (off || Mathf.Abs(d0r) > 0.01f) { l = Mathf.Round(l); r = Mathf.Round(r); t = Mathf.Round(t); b = Mathf.Round(b); return; } // 1px 단위
            bool mL = handle == 0 || handle == 6 || handle == 7, mR = handle == 2 || handle == 3 || handle == 4;
            bool mT = handle == 0 || handle == 1 || handle == 2, mB = handle == 4 || handle == 5 || handle == 6;
            float thr = SnapThr;
            if (mL || mR)
            {
                float edge = d0x + (mL ? l : r), w = r - l;
                float best = float.MaxValue;
                for (int n = 0; n < snapTargets.Count; n++)
                {
                    var tg = snapTargets[n];
                    if (settings.AlignGuide) for (int i = 0; i < 3; i++) Near(X3(ref tg, i) - edge, thr, ref best);
                    float ds = tg.W - w; // 같은 너비
                    if (settings.SizeGuide && Mathf.Abs(ds) < Mathf.Abs(best) && Mathf.Abs(ds) <= SizeThr) { best = mL ? -ds : ds; }
                }
                if (best == float.MaxValue) best = GridV(edge) - edge;
                if (best != float.MaxValue) { if (mL) l += best; else r += best; }
            }
            if (mT || mB)
            {
                float edge = d0y + (mT ? t : b), h = b - t;
                float best = float.MaxValue;
                for (int n = 0; n < snapTargets.Count; n++)
                {
                    var tg = snapTargets[n];
                    if (settings.AlignGuide) for (int i = 0; i < 3; i++) Near(Y3(ref tg, i) - edge, thr, ref best);
                    float ds = tg.H - h;
                    if (settings.SizeGuide && Mathf.Abs(ds) < Mathf.Abs(best) && Mathf.Abs(ds) <= SizeThr) { best = mT ? -ds : ds; }
                }
                if (best == float.MaxValue) best = GridV(edge) - edge;
                if (best != float.MaxValue) { if (mT) t += best; else b += best; }
            }
            ResizeMarks(l, r, t, b, mL || mR, mT || mB);
        }

        /// <summary>붙은 자리의 분홍 선과 같은 크기 표시.</summary>
        void ResizeMarks(float l, float r, float t, float b, bool moveX, bool moveY)
        {
            var box = new SBox { X = d0x + l, Y = d0y + t, W = r - l, H = b - t };
            if (settings.AlignGuide) CollectGuides(box);
            // 같은 크기인 요소 표시
            bool sameW = false, sameH = false;
            if (settings.SizeGuide) foreach (var tg in snapTargets)
            {
                bool w = Mathf.Abs(tg.W - box.W) < 0.05f, h = Mathf.Abs(tg.H - box.H) < 0.05f;
                if ((w && moveX) || (h && moveY)) sizeMatches.Add(tg);
                sameW |= w && moveX; sameH |= h && moveY;
            }
            if (sameW && sameH) sizeBadge = "같은 크기";
            else if (sameW) sizeBadge = "같은 너비";
            else if (sameH) sizeBadge = "같은 높이";
        }

        /// <summary>간격 표시의 막대 (세로 간격이면 가로·세로를 바꿔서).</summary>
        static void GapBar(bool horizontal, float a, float b, float len, float thick) { Ui.F(horizontal ? new Rect(a, b, len, thick) : new Rect(b, a, thick, len), GuideColor); }

        static readonly Color GuideColor = new Color(1f, 0.27f, 0.6f, 1f);

        /// <summary>캔버스(클립 안) 좌표로 가이드·같은 크기 표시 그리기.</summary>
        void DrawGuides()
        {
            if (drag != DragMode.Move && drag != DragMode.Resize) return;
            float Zz = Z, lw = Mathf.Max(1f, 1f * K);
            Ui.BeginFills(renderer.ScreenOffset, renderer.ScreenClip, settings.FastDraw);
            foreach (var g in guides)
            {
                if (g.Vertical) Ui.F(new Rect((g.At - viewX) * Zz - lw / 2, (g.From - viewY) * Zz, lw, (g.To - g.From) * Zz), GuideColor);
                else Ui.F(new Rect((g.From - viewX) * Zz, (g.At - viewY) * Zz - lw / 2, (g.To - g.From) * Zz, lw), GuideColor);
            }
            foreach (var g in gaps)
            {
                // 간격: 양 끝 짧은 막대 + 가운데 선 (숫자는 아래에서)
                float x0 = (g.A - (g.Horizontal ? viewX : viewY)) * Zz, x1 = (g.B - (g.Horizontal ? viewX : viewY)) * Zz, yy = (g.At - (g.Horizontal ? viewY : viewX)) * Zz;
                GapBar(g.Horizontal, x0, yy - lw / 2, x1 - x0, lw); GapBar(g.Horizontal, x0 - lw / 2, yy - 4 * K, lw, 8 * K); GapBar(g.Horizontal, x1 - lw / 2, yy - 4 * K, lw, 8 * K);
            }
            Ui.EndFills();
            foreach (var g in gaps)
            {
                // 간격 숫자
                if (g.Horizontal)
                {
                    float x0 = (g.A - viewX) * Zz, x1 = (g.B - viewX) * Zz, yy = (g.At - viewY) * Zz;
                    string t = Mathf.RoundToInt(g.B - g.A).ToString();
                    var br = new Rect((x0 + x1) / 2 - 12 * K, yy - 18 * K, 24 * K, 14 * K);
                    Ui.Box(br, GuideColor, 4); Ui.Text(br, t, 9.5f, Color.white, TextAnchor.MiddleCenter, true);
                }
                else
                {
                    float y0 = (g.A - viewY) * Zz, y1 = (g.B - viewY) * Zz, xx = (g.At - viewX) * Zz;
                    string t = Mathf.RoundToInt(g.B - g.A).ToString();
                    var br = new Rect(xx + 5 * K, (y0 + y1) / 2 - 7 * K, 24 * K, 14 * K);
                    Ui.Box(br, GuideColor, 4); Ui.Text(br, t, 9.5f, Color.white, TextAnchor.MiddleCenter, true);
                }
            }
            var c2 = new Color(GuideColor.r, GuideColor.g, GuideColor.b, 0.9f);
            if (sizeMatches.Count > 0)
            {
                Ui.BeginFills(renderer.ScreenOffset, renderer.ScreenClip, settings.FastDraw);
                foreach (var t in sizeMatches) FrameF(new Rect((t.X - viewX) * Zz, (t.Y - viewY) * Zz, t.W * Zz, t.H * Zz), lw, c2);
                Ui.EndFills();
            }
            if (sizeBadge != null && previewRect)
            {
                float bw = Ui.TextWidth(sizeBadge, 11, true) * K + 14 * K;
                var br = new Rect((prevX - viewX) * Zz + (prevW * Zz - bw) / 2, (prevY + prevH - viewY) * Zz + 8 * K, bw, 20 * K);
                Ui.Box(br, GuideColor, 6);
                Ui.Text(br, sizeBadge, 11, Color.white, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
