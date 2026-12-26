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
    /// 노트 트랙 하나의 위치. 키의 "회전 전" 좌표계(키 로컬 프레임)로 적고, 그릴 때 키 중심 기준으로 Rotation만큼 돌려요.
    /// 트랙은 (OriginX, OriginY)에서 위로(−y) Length만큼 뻗어요.
    /// </summary>
    public sealed class TrackGeom
    {
        public KeyElement Key;
        public float OriginX, OriginY;   // 시작선(키 쪽)의 왼쪽 끝, 회전 전 좌표
        public float Width;              // 트랙 너비 (교차축)
        public float Length;             // trackHeight
        public float PivotX, PivotY;     // 키 중심
        public float Rotation;
        public bool HasNext;             // 바로 오른쪽에 붙은 트랙이 있는지
        public float NextX, Gap;         // 그 트랙의 왼쪽 끝, 그 사이 틈 (비슷한 틈끼리는 같은 값)
    }

    /// <summary>노트 모양 (트랙마다 하나).</summary>
    public sealed class NoteStyle
    {
        public RGBA ColorTop, ColorBottom;   // 알파 = 불투명도 (단색 경로)
        public Gradient BodyGradient;        // 있으면 트랙 전체에 고정된 그라데이션
        public float BodyMultiplier = 1f;
        public float Radius = 4f;
        public float BorderWidth;            // 0 = 없음
        public string BorderSide = "all";
        public RGBA BorderColor = RGBA.White;
        public bool Glow;
        public float GlowSize;
        public float GlowOpacityTop, GlowOpacityBottom;
        public RGBA GlowColorTop, GlowColorBottom;
        public Gradient GlowGradient;        // 색 그라데이션 (트랙 고정)
        public bool GlowUseGradientAlpha;
        public float GlowMultiplier = 1f;
        /// <summary>노트 색은 안 칠하고 테두리·빛 번짐만 (노트 이미지만 보일 때).</summary>
        public bool Bare;

        static void ColorPair(object v, out RGBA top, out RGBA bottom)
        {
            top = bottom = RGBA.White;
            var s = v as string;
            if (s != null) { top = bottom = Css.ParseOr(s, RGBA.White).WithAlpha(1f); return; }
            if (v is Dictionary<string, object> && J.Str(v, "type") == "gradient")
            {
                top = Css.ParseOr(J.Str(v, "top"), RGBA.White).WithAlpha(1f);
                bottom = Css.ParseOr(J.Str(v, "bottom"), RGBA.White).WithAlpha(1f);
            }
        }

        public static NoteStyle Resolve(KeyElement k)
        {
            var r = k.Raw;
            var n = new NoteStyle();
            float op = J.Num(r, "noteOpacity", 80);
            float opTop = J.Num(r, "noteOpacityTop", op);
            float opBottom = J.Num(r, "noteOpacityBottom", op);

            RGBA top, bottom;
            ColorPair(J.Raw(r, "noteColor"), out top, out bottom);
            n.ColorTop = top.WithAlpha(Css.Clamp01(opTop / 100f));
            n.ColorBottom = bottom.WithAlpha(Css.Clamp01(opBottom / 100f));

            n.BodyGradient = Gradient.Parse(J.Raw(r, "noteGradient"));
            if (n.BodyGradient != null) n.BodyMultiplier = Css.Clamp01(J.Num(r, "noteOpacity", 100) / 100f);

            n.Radius = Math.Max(0, J.Num(r, "noteBorderRadius", 4));
            n.BorderWidth = Math.Max(0, Math.Min(20, J.Num(r, "noteBorderWidth", 0)));
            n.BorderSide = J.Str(r, "noteBorderSide", "all");
            n.BorderColor = Css.ParseOr(J.Str(r, "noteBorderColor"), RGBA.White).WithAlpha(Css.Clamp01(J.Num(r, "noteBorderOpacity", 100) / 100f));
            var bg = Gradient.Parse(J.Raw(r, "noteBorderGradient"));
            if (bg != null) n.BorderColor = bg.Average().WithAlpha(n.BorderColor.A);

            n.Glow = J.Bool(r, "noteGlowEnabled", false);
            n.GlowSize = n.Glow ? Math.Max(0, Math.Min(50, J.Num(r, "noteGlowSize", 10))) : 0;
            if (n.GlowSize <= 0) n.Glow = false;
            float gop = J.Num(r, "noteGlowOpacity", 70);
            n.GlowOpacityTop = Css.Clamp01(J.Num(r, "noteGlowOpacityTop", gop) / 100f);
            n.GlowOpacityBottom = Css.Clamp01(J.Num(r, "noteGlowOpacityBottom", gop) / 100f);

            object glowColor = J.Raw(r, "noteGlowColor");
            ColorPair(glowColor ?? J.Raw(r, "noteColor"), out top, out bottom);
            n.GlowColorTop = top;
            n.GlowColorBottom = bottom;

            var gg = Gradient.Parse(J.Raw(r, "noteGlowGradient"));
            if (gg != null)
            {
                n.GlowGradient = gg;
                n.GlowUseGradientAlpha = true;
                n.GlowMultiplier = Css.Clamp01(J.Num(r, "noteGlowOpacity", 100) / 100f);
            }
            else if (n.BodyGradient != null && glowColor == null)
            {
                n.GlowGradient = n.BodyGradient.ColorOnly();
            }
            return n;
        }

        /// <summary>
        /// 트랙 위 위치의 본체 색 (premultiplied). p = 교차축 (0~W), s = 키에서 잰 거리 (0~H).
        /// 그라데이션은 트랙 전체(W×H)에 고정돼 있어요.
        /// </summary>
        public PRGBA BodyAt(float p, float s, float w, float h)
        {
            float flow = 1f - Css.Clamp01(s / Math.Max(h, 1e-4f)); // 1 = 키 쪽
            if (BodyGradient != null)
            {
                // 트랙 상자에서 y(아래로) = H - s
                return BodyGradient.At(p, h - s, w, h).Scale(BodyMultiplier);
            }
            return PRGBA.From(RGBA.Lerp(ColorTop, ColorBottom, flow));
        }

        /// <summary>실제로 칠할 본체 색 (Bare면 투명).</summary>
        public PRGBA FillAt(float p, float s, float w, float h) { return Bare ? new PRGBA(0, 0, 0, 0) : BodyAt(p, s, w, h); }

        /// <summary>빛 번짐 색 (premultiplied, falloff 제외). bodyAlpha와 불투명도까지 곱한 값.</summary>
        public PRGBA GlowAt(float p, float s, float w, float h, float bodyAlpha)
        {
            float flow = 1f - Css.Clamp01(s / Math.Max(h, 1e-4f));
            if (GlowGradient != null && GlowUseGradientAlpha)
            {
                var c = GlowGradient.At(p, h - s, w, h);
                return c.Scale(GlowMultiplier * bodyAlpha);
            }
            float op = GlowOpacityTop + (GlowOpacityBottom - GlowOpacityTop) * flow;
            RGBA col;
            if (GlowGradient != null) col = GlowGradient.At(p, h - s, w, h).ToStraight().WithAlpha(1f);
            else col = RGBA.Lerp(GlowColorTop, GlowColorBottom, flow).WithAlpha(1f);
            return PRGBA.From(col).Scale(op * bodyAlpha);
        }
    }

    public static class TrackLayout
    {
        const float SameFlowTolerance = 0.5f;

        static void Rotate(float x, float y, float cx, float cy, float deg, out float ox, out float oy)
        {
            if (deg == 0) { ox = x; oy = y; return; }
            double rad = deg * Math.PI / 180.0;
            double c = Math.Cos(rad), s = Math.Sin(rad);
            double dx = x - cx, dy = y - cy;
            ox = (float)(cx + dx * c - dy * s);
            oy = (float)(cy + dx * s + dy * c);
        }

        static float AlignOffset(KeyElement k, float cross)
        {
            string a = J.Str(k.Raw, "noteAlignment", "center");
            if (a == "left") return 0;
            if (a == "right") return k.W - cross;
            return (k.W - cross) / 2f;
        }

        static float CrossSize(KeyElement k)
        {
            double? nw = J.NumOpt(k.Raw, "noteWidth");
            return nw.HasValue ? Math.Max(1f, (float)nw.Value) : k.W;
        }

        static bool AutoY(KeyElement k) { return J.Bool(k.Raw, "noteAutoYCorrection", true); }

        /// <summary>한 탭에 키뷰어가 여러 개일 때: 가까이 붙어 있는 키끼리만 시작선을 맞춰요 (이 모드 전용).</summary>
        static bool Own(KeyElement k) { return J.Bool(k.Raw, "noteAutoYNear", false); }

        /// <summary>
        /// 가까이 붙은 키끼리 묶은 번호. 틈이 작은 쪽 키의 절반(10~40px)보다 좁으면 같은 키뷰어로 봐요.
        /// 따로 맞추는 키가 없으면 null (예전처럼 탭 전체가 한 묶음).
        /// </summary>
        static int[] Clusters(List<KeyElement> keys)
        {
            if (!keys.Exists(Own)) return null;
            int n = keys.Count; var id = new int[n];
            for (int i = 0; i < n; i++) id[i] = i;
            Func<int, int> root = i => { while (id[i] != i) i = id[i] = id[id[i]]; return i; };
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var a = keys[i]; var b = keys[j];
                    float gap = Math.Max(10, Math.Min(40, Math.Min(Math.Min(a.W, a.H), Math.Min(b.W, b.H)) / 2));
                    float dx = Math.Max(a.X - (b.X + b.W), b.X - (a.X + a.W)), dy = Math.Max(a.Y - (b.Y + b.H), b.Y - (a.Y + a.H));
                    if (dx <= gap && dy <= gap) id[root(i)] = root(j);
                }
            for (int i = 0; i < n; i++) id[i] = root(i);
            return id;
        }

        /// <summary>i번 키의 시작선을 정할 때 o번 키도 볼지. 따로 맞추는 키는 자기 묶음만, 나머지는 따로 맞추는 묶음만 빼고 전부.</summary>
        static bool SameLine(int[] cl, HashSet<int> apart, List<KeyElement> keys, int i, int o)
        {
            return cl == null || cl[i] == cl[o] || !Own(keys[i]) && !apart.Contains(cl[o]);
        }

        /// <summary>DM Note useLayoutComputation + trackGeometry 와 같은 규칙으로 트랙 위치를 계산해요.</summary>
        public static List<TrackGeom> Compute(TabLayout layout, NoteSettings ns)
        {
            var result = new List<TrackGeom>();
            if (layout.Keys.Count == 0) return result;

            // 히트라인 = 보이는 모든 키(이름 없는 패널 키 포함) 중 가장 위 윗변. 키뷰어마다 따로 맞추는 키가 있으면 묶음마다
            var all = layout.Keys; int count = all.Count;
            var cl = Clusters(all); var apart = new HashSet<int>();
            if (cl != null) for (int i = 0; i < count; i++) if (Own(all[i])) apart.Add(cl[i]);
            var hit = new Dictionary<KeyElement, float>();
            for (int i = 0; i < count; i++)
            {
                float y = float.MaxValue;
                if (cl == null && i > 0) y = hit[all[0]];
                else for (int o = 0; o < count; o++) if (SameLine(cl, apart, all, i, o)) y = Math.Min(y, all[o].Y);
                hit[all[i]] = y;
            }

            // 회전된 키: 같은 방향 키들끼리 오프셋 없는 시작선 중 가장 앞선 곳에 맞춤
            var shift = new Dictionary<KeyElement, float>();
            bool hasRotated = false;
            foreach (var k in layout.Keys) if (k.Rotation != 0) { hasRotated = true; break; }
            if (hasRotated)
            {
                var cand = layout.Keys;
                var origins = new float[cand.Count * 2];
                var dirs = new float[cand.Count * 2];
                for (int i = 0; i < cand.Count; i++)
                {
                    var k = cand[i];
                    float cross = CrossSize(k);
                    float lx = k.X + AlignOffset(k, cross);
                    float ly = (k.Rotation == 0 && AutoY(k)) ? hit[k] : k.Y;
                    float ox, oy;
                    Rotate(lx, ly, k.X + k.W / 2f, k.Y + k.H / 2f, k.Rotation, out ox, out oy);
                    origins[i * 2] = ox; origins[i * 2 + 1] = oy;
                    double rad = k.Rotation * Math.PI / 180.0;
                    dirs[i * 2] = k.Rotation == 0 ? 0f : (float)Math.Sin(rad);
                    dirs[i * 2 + 1] = k.Rotation == 0 ? -1f : (float)-Math.Cos(rad);
                }
                foreach (var group in GroupSameFlow(cand))
                {
                    foreach (int m in group)
                    {
                        var k = cand[m];
                        if (k.Rotation == 0 || !AutoY(k)) continue;
                        float dx = dirs[m * 2], dy = dirs[m * 2 + 1];
                        float own = origins[m * 2] * dx + origins[m * 2 + 1] * dy;
                        float ext = own;
                        foreach (int o in group) if (SameLine(cl, apart, cand, m, o)) ext = Math.Max(ext, origins[o * 2] * dx + origins[o * 2 + 1] * dy);
                        shift[k] = ext - own;
                    }
                }
            }

            foreach (var k in layout.Keys)
            {
                if (!k.HasNotes) continue;
                float cross = CrossSize(k);
                float offX = J.Num(k.Raw, "noteOffsetX", 0);
                float offY = J.Num(k.Raw, "noteOffsetY", 0);
                bool useHit = k.Rotation == 0 && AutoY(k);
                float sh;
                shift.TryGetValue(k, out sh);
                result.Add(new TrackGeom
                {
                    Key = k,
                    OriginX = k.X + AlignOffset(k, cross) + offX,
                    // 로컬 프레임에서 진행 방향은 −y 이므로 시작선 보정은 y에서 빼요
                    OriginY = (useHit ? hit[k] : k.Y) + offY - sh,
                    Width = cross,
                    Length = ns.ForKey(k.Raw).TrackHeight,
                    PivotX = k.X + k.W / 2f,
                    PivotY = k.Y + k.H / 2f,
                    Rotation = k.Rotation,
                });
            }
            TrimSideOverlap(result);
            PairGaps(result);
            return result;
        }

        /// <summary>
        /// 옆 트랙과의 틈 찾기 (6px까지). 키 자리는 0.1px 단위라 같은 간격이어도 틈이 조금씩 달라서,
        /// 0.6px 안에서 비슷한 틈은 같은 값으로 모아요 → 화면에서 어떤 틈은 0px, 어떤 틈은 1px로 보이지 않게.
        /// </summary>
        static void PairGaps(List<TrackGeom> tracks)
        {
            var l = new List<TrackGeom>();
            foreach (var a in tracks)
            {
                if (a.Rotation != 0) continue;
                float best = 6.001f;
                foreach (var b in tracks)
                {
                    if (b == a || b.Rotation != 0 || b.OriginX <= a.OriginX) continue;
                    float g = b.OriginX - (a.OriginX + a.Width);
                    if (g < -0.05f || g >= best || a.OriginY - a.Length > b.OriginY || b.OriginY - b.Length > a.OriginY) continue;
                    best = g; a.HasNext = true; a.NextX = b.OriginX; a.Gap = Math.Max(0, g);
                }
                if (a.HasNext) l.Add(a);
            }
            l.Sort((a, b) => a.Gap.CompareTo(b.Gap));
            for (int i = 0, j; i < l.Count; i = j)
            {
                float sum = 0;
                for (j = i; j < l.Count && l[j].Gap - l[i].Gap <= 0.6f; j++) sum += l[j].Gap;
                float mean = sum / (j - i);
                for (int k = j - 1; k >= i; k--) l[k].Gap = mean;
            }
        }

        /// <summary>노트 레인을 화면 픽셀에 맞춘 가로 자리: 왼쪽은 반올림, 오른쪽은 옆 트랙에서 똑같은 틈만큼 띄운 곳 (붙은 트랙이 없으면 너비를 반올림).</summary>
        public static void Pixels(float baseX, float scale, float x, float w, bool hasNext, float nextX, float gap, out float left, out float right)
        {
            left = Px(baseX + x * scale);
            right = hasNext ? Px(baseX + nextX * scale) - Px(gap * scale + 0.004f) : left + Px(w * scale + 0.004f); // (계산 오차로 딱 반 픽셀에서 갈리지 않게)
            if (right <= left) right = left + 1;
        }

        static float Px(float v) { return (float)Math.Floor(v + 0.5f); }

        /// <summary>
        /// 옆 키의 노트끼리 겹치지 않게: 키끼리는 떨어져 있는데 노트 폭이 넓어 겹치면,
        /// 두 키 사이 틈의 가운데에서 잘라요 (회전 없는 키만, 같은 세로줄 키끼리는 그대로).
        /// </summary>
        static void TrimSideOverlap(List<TrackGeom> tracks)
        {
            int n = tracks.Count;
            var L = new float[n]; var R = new float[n];
            for (int i = 0; i < n; i++) { L[i] = tracks[i].OriginX; R[i] = tracks[i].OriginX + tracks[i].Width; }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var a = tracks[i]; var b = tracks[j];
                    if (a.Rotation != 0 || b.Rotation != 0) continue;
                    var ka = a.Key; var kb = b.Key;
                    float aRight = ka.X + ka.W, bLeft = kb.X;
                    if (aRight > bLeft + 0.01f) continue;           // a 키가 b 키의 왼쪽에 떨어져 있을 때만
                    if (R[i] <= L[j]) continue;                     // 노트가 안 겹치면 그대로
                    // 세로로도 같은 길에 있을 때만 (같은 방향으로 올라가는 노트)
                    if (Math.Abs(a.OriginY - b.OriginY) > Math.Max(ka.H, kb.H) && a.OriginY - a.Length > b.OriginY) continue;
                    float m = (aRight + bLeft) / 2f;
                    if (R[i] > m) R[i] = Math.Max(L[i] + 1, m);
                    if (L[j] < m) L[j] = Math.Min(R[j] - 1, m);
                }
            for (int i = 0; i < n; i++) { tracks[i].OriginX = L[i]; tracks[i].Width = Math.Max(1, R[i] - L[i]); }
        }

        static List<List<int>> GroupSameFlow(List<KeyElement> keys)
        {
            var order = new List<int>();
            for (int i = 0; i < keys.Count; i++) order.Add(i);
            order.Sort((a, b) => keys[a].Rotation.CompareTo(keys[b].Rotation));
            var groups = new List<List<int>>();
            if (order.Count == 0) return groups;
            int start = 0;
            float largestGap = keys[order[0]].Rotation + 360 - keys[order[order.Count - 1]].Rotation;
            for (int i = 1; i < order.Count; i++)
            {
                float gap = keys[order[i]].Rotation - keys[order[i - 1]].Rotation;
                if (gap > largestGap) { largestGap = gap; start = i; }
            }
            List<int> cur = null;
            float anchor = 0;
            for (int off = 0; off < order.Count; off++)
            {
                int si = (start + off) % order.Count;
                int idx = order[si];
                float rot = keys[idx].Rotation + (si < start ? 360 : 0);
                if (cur != null && rot - anchor <= SameFlowTolerance) { cur.Add(idx); continue; }
                if (cur != null) groups.Add(cur);
                cur = new List<int> { idx };
                anchor = rot;
            }
            if (cur != null) groups.Add(cur);
            return groups;
        }
    }

    /// <summary>트랙 하나의 노트 움직임. 시간 단위는 초.</summary>
    public sealed class NoteLane
    {
        public struct Note
        {
            public double Start;
            public double End; // NaN = 아직 누르고 있음
            public double Down; // 실제로 누른 시각
            public double MinMs, ThresholdMs; // 단노트 길이 일관성 (ThresholdMs > 0 이면 사용)
        }

        public readonly List<Note> Notes = new List<Note>();

        public void Press(double t) { Press(t, null, 0); }

        /// <summary>ns가 단노트 길이 일관성을 켰으면 노트를 조금 늦게 보이고, 뗄 때 길이를 정해요 (DM Note와 같은 식).</summary>
        public void Press(double t, NoteSettings ns, float speed)
        {
            // 이미 누르고 있는 노트가 있으면 새로 안 만듦
            if (Notes.Count > 0 && double.IsNaN(Notes[Notes.Count - 1].End)) return;
            var n = new Note { Start = t, End = double.NaN, Down = t };
            if (ns != null && ns.DelayedNote && ns.ShortNoteThresholdMs > 0)
            {
                n.MinMs = NoteSettings.MinLengthMs(ns.ShortNoteMinLengthPx, ns.TrackHeight, speed);
                n.ThresholdMs = ns.ShortNoteThresholdMs;
                n.Start = t + NoteSettings.DisplayDelayMs(n.MinMs, n.ThresholdMs) / 1000.0;
            }
            Notes.Add(n);
        }

        public void Release(double t)
        {
            if (Notes.Count == 0) return;
            var n = Notes[Notes.Count - 1];
            if (!double.IsNaN(n.End)) return;
            if (n.ThresholdMs > 0)
            {
                double hold = Math.Max(0, (t - n.Down) * 1000.0);
                n.End = n.Start + NoteSettings.NoteLengthMs(hold, n.MinMs, n.ThresholdMs) / 1000.0;
            }
            else n.End = Math.Max(t, n.Start);
            Notes[Notes.Count - 1] = n;
        }

        /// <summary>
        /// 지금 보이는 노트 구간들 [lo, hi] (키에서 잰 거리, 0~length).
        /// 트랙을 완전히 지나간 노트는 지워요.
        /// </summary>
        public void Visible(double now, float speed, float length, List<KeyValuePair<float, float>> outSpans) { Visible(now, speed, length, outSpans, 0, null); }

        /// <summary>
        /// raw를 주면 트랙 길이로 자르지 않은 [lo, hi]도 넣어요 (최근 노트부터). 노트 이미지는 머리가 트랙 밖으로 나간 뒤에도 계속 흘러가야 해서요.
        /// tail: 노트가 다 지나간 뒤에도 머리에서 이만큼 지날 때까지는 남겨 둬요.
        /// </summary>
        public void Visible(double now, float speed, float length, List<KeyValuePair<float, float>> outSpans, float tail, List<KeyValuePair<float, float>> raw)
        {
            outSpans.Clear();
            if (raw != null) raw.Clear();
            for (int i = Notes.Count - 1; i >= 0; i--)
            {
                var n = Notes[i];
                double lo, hi;
                if (double.IsNaN(n.End))
                {
                    lo = 0;
                    hi = Math.Min(Math.Max(0, (now - n.Start) * speed), length);
                }
                else
                {
                    double len = Math.Min(Math.Max(0, (n.End - n.Start) * speed), length);
                    lo = (now - n.End) * speed;
                    hi = lo + len;
                    if (lo >= length && (tail <= 0 || (now - n.Start) * speed - tail >= length)) { Notes.RemoveAt(i); continue; }
                }
                if (raw != null)
                {
                    double head = (now - n.Start) * speed;
                    if (head > 0 && head >= lo) raw.Add(new KeyValuePair<float, float>((float)lo, (float)head));
                    if (lo >= length) continue; // 노트는 지나갔고 그림만 남았어요
                }
                if (hi <= 0 || hi < lo) continue; // 아직 안 나타난 노트 (지연)
                outSpans.Add(new KeyValuePair<float, float>((float)Math.Max(0, lo), (float)Math.Min(length, hi)));
            }
        }

        public void Clear() { Notes.Clear(); }
    }
}
