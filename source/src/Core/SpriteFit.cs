// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 그림판에서 고친 이미지에 상자 맞추기. 그림이 전보다 넓어지거나 좁아져도 (돌려 놓았거나 포즈가 있어도)
    /// 원래 있던 부분은 화면에서 제자리에 있게 상자 자리·크기와 기준점을 같이 바꿔요.
    /// 자리는 그림판 픽셀: was = 지금 상자가 차지하는 곳, now = 새로 차지할 곳 (x0, y0, x1, y1).
    /// </summary>
    public static class SpriteFit
    {
        static Dictionary<string, object> XY(double x, double y) { return new Dictionary<string, object> { { "x", Math.Max(0, Math.Min(1, x)) }, { "y", Math.Max(0, Math.Min(1, y)) } }; }

        static bool Turns(object el)
        {
            var idle = J.Obj(el, "idleTransform"); var poses = J.Arr(el, "poses");
            return poses != null && poses.Count > 0 || J.Num(idle, "rotation", 0) != 0 || J.Num(idle, "scale", 1) != 1;
        }

        /// <summary>기준점은 상자 안에 있어야 해서, 돌거나 커지는 이미지면 기준점까지는 들어가게 넓혀요.</summary>
        static void Include(float[] pv, int[] was, int[] now, bool flipX, bool flipY)
        {
            float px = flipX ? was[2] - pv[0] * (was[2] - was[0]) : was[0] + pv[0] * (was[2] - was[0]), py = flipY ? was[3] - pv[1] * (was[3] - was[1]) : was[1] + pv[1] * (was[3] - was[1]);
            now[0] = Math.Min(now[0], (int)Math.Floor(px)); now[2] = Math.Max(now[2], (int)Math.Ceiling(px));
            now[1] = Math.Min(now[1], (int)Math.Floor(py)); now[3] = Math.Max(now[3], (int)Math.Ceiling(py));
        }

        static float[] Pivot(object o, float[] def) { var p = J.Obj(o, "pivot"); return p == null ? def : new[] { Css.Clamp01(J.Num(p, "x", 0.5f)), Css.Clamp01(J.Num(p, "y", 0.5f)) }; }
        static readonly float[] Mid = { 0.5f, 0.5f };

        /// <summary>저장하기 전에: now를 쓸 수 있는 자리로 (포즈 크기를 알 수 없으면 was 그대로).</summary>
        public static void Region(Dictionary<string, object> el, Dictionary<string, object> pose, int[] was, int[] now)
        {
            bool fx = J.Bool(el, "imageFlipX", false), fy = J.Bool(el, "imageFlipY", false); var pv = Pivot(el, Mid);
            if (pose != null)
            {
                if (!HasRef(el)) { Array.Copy(was, now, 4); return; }
                Include(Pivot(pose, pv), was, now, fx, fy);
                return;
            }
            var poses = J.Arr(el, "poses");
            if (poses != null && !HasRef(el)) foreach (var p in poses) if (!string.IsNullOrEmpty(J.Str(p, "imageOverride"))) { Array.Copy(was, now, 4); return; }
            if (Turns(el)) Include(pv, was, now, fx, fy);
        }

        static bool HasRef(object el) { var r = J.Obj(el, "referenceNaturalSize"); return r != null && J.Str(r, "source") == J.Str(el, "baseImage") && J.Num(r, "width", 0) > 0 && J.Num(r, "height", 0) > 0; }

        /// <summary>기본 이미지를 바꿔요. nat = 원본 px ÷ 그림판 px.</summary>
        public static void Base(Dictionary<string, object> el, int[] was, int[] now, float nat, string reference)
        {
            float bw = J.Num(el, "width", 100), bh = J.Num(el, "height", 100), kx = bw / (was[2] - was[0]), ky = bh / (was[3] - was[1]);
            float ox = (J.Bool(el, "imageFlipX", false) ? was[2] - now[2] : now[0] - was[0]) * kx, oy = (J.Bool(el, "imageFlipY", false) ? was[3] - now[3] : now[1] - was[1]) * ky;
            float nw = Math.Max(1, (now[2] - now[0]) * kx), nh = Math.Max(1, (now[3] - now[1]) * ky);
            bool moved = now[0] != was[0] || now[1] != was[1] || now[2] != was[2] || now[3] != was[3];
            if (moved)
            {
                var pv = Pivot(el, Mid); var poses = J.Arr(el, "poses");
                if (Turns(el)) el["pivot"] = XY((pv[0] * bw - ox) / nw, (pv[1] * bh - oy) / nh);
                if (poses != null)
                    foreach (var o in poses)
                    {
                        var p = o as Dictionary<string, object>; if (p == null) continue;
                        if (string.IsNullOrEmpty(J.Str(p, "imageOverride"))) { if (J.Obj(p, "pivot") != null) { var q = Pivot(p, pv); p["pivot"] = XY((q[0] * bw - ox) / nw, (q[1] * bh - oy) / nh); } continue; }
                        // 다른 이미지를 쓰는 포즈: 크기·자리가 안 바뀌게 지금 값을 적어 둬요
                        if (J.Obj(p, "pivot") == null) p["pivot"] = XY(pv[0], pv[1]);
                        var m = J.Obj(p, "imageOverrideMetrics");
                        if (m == null || J.Str(m, "source") != J.Str(p, "imageOverride") || J.Num(m, "width", 0) <= 0)
                            p["imageOverrideMetrics"] = Size(J.Str(p, "imageOverride"), (was[2] - was[0]) * (double)nat, (was[3] - was[1]) * (double)nat);
                    }
                // 상자는 가운데를 축으로 돌아요 → 새 가운데를 돌린 방향으로 옮겨요
                double a = J.Num(el, "rotation", 0) * Math.PI / 180, lx = ox + nw / 2 - bw / 2, ly = oy + nh / 2 - bh / 2;
                double cx = J.Num(el, "dx", 0) + bw / 2 + lx * Math.Cos(a) - ly * Math.Sin(a), cy = J.Num(el, "dy", 0) + bh / 2 + lx * Math.Sin(a) + ly * Math.Cos(a);
                el["dx"] = Math.Round(cx - nw / 2, 2); el["dy"] = Math.Round(cy - nh / 2, 2);
                el["width"] = Math.Round((double)nw, 2); el["height"] = Math.Round((double)nh, 2);
            }
            el["baseImage"] = reference;
            el["referenceNaturalSize"] = Size(reference, (now[2] - now[0]) * (double)nat, (now[3] - now[1]) * (double)nat);
        }

        /// <summary>포즈 이미지를 바꿔요 (상자는 그대로, 그림만 상자 밖으로도 나갈 수 있게).</summary>
        public static void Pose(Dictionary<string, object> el, Dictionary<string, object> pose, int[] was, int[] now, float nat, string reference)
        {
            float w = was[2] - was[0], h = was[3] - was[1], nw = now[2] - now[0], nh = now[3] - now[1];
            string old = J.Str(pose, "imageOverride"); var m = J.Obj(pose, "imageOverrideMetrics");
            bool own = !string.IsNullOrEmpty(old), known = own && m != null && J.Str(m, "source") == old && J.Num(m, "width", 0) > 0 && J.Num(m, "height", 0) > 0;
            var rn = J.Obj(el, "referenceNaturalSize");
            double mw = known ? J.Num(m, "width", 0) : HasRef(el) ? J.Num(rn, "width", 0) : w * nat, mh = known ? J.Num(m, "height", 0) : HasRef(el) ? J.Num(rn, "height", 0) : h * nat;
            var q = Pivot(pose, Pivot(el, Mid));
            if (now[0] != was[0] || now[1] != was[1] || now[2] != was[2] || now[3] != was[3])
            {
                float ox = J.Bool(el, "imageFlipX", false) ? was[2] - now[2] : now[0] - was[0], oy = J.Bool(el, "imageFlipY", false) ? was[3] - now[3] : now[1] - was[1];
                pose["pivot"] = XY((q[0] * w - ox) / nw, (q[1] * h - oy) / nh);
            }
            pose["imageOverride"] = reference;
            pose["imageOverrideMetrics"] = Size(reference, nw * mw / w, nh * mh / h);
        }

        static Dictionary<string, object> Size(string source, double w, double h) { return new Dictionary<string, object> { { "source", source }, { "width", Math.Round(w, 3) }, { "height", Math.Round(h, 3) } }; }
    }
}
