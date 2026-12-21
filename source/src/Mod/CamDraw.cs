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
    /// 캠 그리기: 둥근 모서리 다각형에 영상을 입히고, 그림자(가장자리로 갈수록 옅게)·외곽선을 그려요.
    /// GL로 화면 좌표에 바로 그려서, 편집 창에서는 캔버스 사각형으로 잘라요.
    /// </summary>
    public static class CamDraw
    {
        internal struct V { public Vector2 P, Uv; public Color C; }

        static readonly List<Vector2> path = new List<Vector2>(), path2 = new List<Vector2>();
        static readonly List<V> poly = new List<V>(), tmp = new List<V>();

        /// <summary>
        /// 상자 (0,0)~(w,h)의 둥근 테두리 점들 (시계 방향), d만큼 바깥(음수면 안쪽)으로.
        /// 점 개수는 d와 상관없이 같아요 (띠를 이어 그리려고).
        /// </summary>
        static void Rounded(List<Vector2> o, float w, float h, float r, float d)
        {
            o.Clear();
            float rin = Mathf.Clamp(r, 0, Mathf.Min(w, h) / 2);
            float rr = rin + d;
            Vector2[] cs = { new Vector2(w - rin, rin), new Vector2(w - rin, h - rin), new Vector2(rin, h - rin), new Vector2(rin, rin) };
            Vector2[] sharp = { new Vector2(w + d, -d), new Vector2(w + d, h + d), new Vector2(-d, h + d), new Vector2(-d, -d) };
            float[] a0 = { -90, 0, 90, 180 };
            int seg = Mathf.Clamp(Mathf.CeilToInt((rin + 8f) / 2f), 4, 16);
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= seg; i++)
                {
                    if (rr <= 0.01f) { o.Add(sharp[k]); continue; }
                    float a = (a0[k] + 90f * i / seg) * Mathf.Deg2Rad;
                    o.Add(cs[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr);
                }
        }

        /// <summary>볼록 다각형을 사각형으로 자르기 (Sutherland–Hodgman, 좌표·uv·색 보간).</summary>
        internal static void Clip(List<V> p, Rect clip)
        {
            for (int side = 0; side < 4; side++)
            {
                tmp.Clear();
                int n = p.Count;
                for (int i = 0; i < n; i++)
                {
                    var a = p[i]; var b = p[(i + 1) % n];
                    float da = Dist(a.P, clip, side), db = Dist(b.P, clip, side);
                    if (da >= 0) tmp.Add(a);
                    if ((da >= 0) != (db >= 0))
                    {
                        float t = da / (da - db);
                        tmp.Add(new V { P = Vector2.Lerp(a.P, b.P, t), Uv = Vector2.Lerp(a.Uv, b.Uv, t), C = Color.Lerp(a.C, b.C, t) });
                    }
                }
                p.Clear(); p.AddRange(tmp);
                if (p.Count < 3) return;
            }
        }

        static float Dist(Vector2 p, Rect r, int side)
        {
            switch (side) { case 0: return p.x - r.xMin; case 1: return r.xMax - p.x; case 2: return p.y - r.yMin; default: return r.yMax - p.y; }
        }

        static void Fan(Texture tex, List<V> p, Rect clip)
        {
            Clip(p, clip);
            for (int i = 1; i + 1 < p.Count; i++)
                GlBatch.Tri(tex, p[0].P, p[i].P, p[i + 1].P, p[0].Uv, p[i].Uv, p[i + 1].Uv, p[0].C, p[i].C, p[i + 1].C);
        }

        /// <summary>
        /// box: 화면 좌표 상자 (회전 전), rot: 가운데 기준 회전(도), s: 배율(그림자·외곽선 px → 화면), uv: 영상 좌표 (cover 반영).
        /// </summary>
        public static void Draw(Texture video, Rect box, float rot, float s, Rect uv, Scene.CamVis st, float opacity, Rect clip)
        {
            var center = box.center;
            float rad = rot * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            // (매 프레임 람다·리스트를 만들지 않게 변환 값은 정적 칸에 담아요)
            tBox = box; tCenter = center; tCs = cs; tSn = sn;
            float w = box.width, h = box.height, r = st.Radius * s;
            tW = w; tH = h; tUv = uv;
            var white = Texture2D.whiteTexture;
            var zero = Vector2.zero;

            // 그림자: 안쪽은 진하게, 흐림만큼 바깥으로 옅어지는 띠
            if (st.Shadow != null && (st.Shadow.Color.A > 0.001f || st.Shadow.Gradient != null))
            {
                var sh = st.Shadow;
                var off = new Vector2(sh.OffsetX * s, sh.OffsetY * s);
                float blur = Mathf.Max(1f, sh.Blur * s); // 흐림 0이어도 가장자리 1px은 부드럽게
                var col = new Color(sh.Color.R, sh.Color.G, sh.Color.B, sh.Color.A * opacity);
                var clear = new Color(col.r, col.g, col.b, 0);
                float inset = Mathf.Min(blur / 2, Mathf.Min(w, h) / 2 - 0.5f);
                Rounded(path, w, h, r, -inset);
                poly.Clear();
                tShadow = sh; tOpacity = opacity;
                foreach (var p in path) poly.Add(new V { P = T(p + off), Uv = zero, C = SC(p, col, 1) });
                Fan(white, poly, clip);
                if (blur > 0.5f)
                {
                    Rounded(path2, w, h, r, blur / 2); // 바깥 끝 (안쪽 띠 시작은 -blur/2)
                    int n = Math.Min(path.Count, path2.Count);
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        poly.Clear();
                        poly.Add(new V { P = T(path[i] + off), C = SC(path[i], col, 1) });
                        poly.Add(new V { P = T(path2[i] + off), C = SC(path2[i], clear, 0) });
                        poly.Add(new V { P = T(path2[j] + off), C = SC(path2[j], clear, 0) });
                        poly.Add(new V { P = T(path[j] + off), C = SC(path[j], col, 1) });
                        Fan(white, poly, clip);
                    }
                }
            }

            // 영상: 안쪽은 그대로, 가장자리 1px은 옅어지게 (계단 현상 줄이기)
            if (video != null)
            {
                const float F = 0.5f;
                Rounded(path, w, h, r, -F);
                Rounded(path2, w, h, r, F);
                var vc = new Color(1, 1, 1, opacity);
                var vc0 = new Color(1, 1, 1, 0);
                poly.Clear();
                foreach (var p in path) poly.Add(new V { P = T(p), Uv = VUV(p), C = vc });
                Fan(video, poly, clip);
                Ring(video, path, path2, vc, vc0, true, clip);
            }

            // 외곽선: 상자 안쪽으로 두께만큼 (DM Note 키 테두리와 같이), 안팎 가장자리 1px 옅게
            if (st.BorderW > 0.01f && st.BorderGradient != null)
            {
                // 그라데이션 외곽선: 점마다 그 자리 색 (각도는 키 테두리와 같은 규칙)
                const float F = 0.5f;
                float bw = Mathf.Min(st.BorderW * s, Mathf.Min(w, h) / 2);
                tGrad = st.BorderGradient; tOpacity = opacity;
                List<Vector2> a = ringA, b = ringB, c2 = ringC, d2 = ringD;
                Rounded(a, w, h, r, F);
                Rounded(b, w, h, r, -F);
                Rounded(c2, w, h, r, -bw + F);
                Rounded(d2, w, h, r, -bw - F);
                RingG(white, b, a, 1f, 0f, clip);
                if (bw > 2 * F) RingG(white, c2, b, 1f, 1f, clip);
                RingG(white, c2, d2, 1f, 0f, clip);
            }
            else if (st.BorderW > 0.01f && st.BorderColor.A > 0.001f)
            {
                const float F = 0.5f;
                float bw = Mathf.Min(st.BorderW * s, Mathf.Min(w, h) / 2);
                var bc = new Color(st.BorderColor.R, st.BorderColor.G, st.BorderColor.B, st.BorderColor.A * opacity);
                var bc0 = new Color(bc.r, bc.g, bc.b, 0);
                List<Vector2> a = ringA, b = ringB, c2 = ringC, d2 = ringD;
                Rounded(a, w, h, r, F);            // 바깥 끝 (투명)
                Rounded(b, w, h, r, -F);           // 바깥 안쪽 (진함)
                Rounded(c2, w, h, r, -bw + F);     // 안쪽 바깥 (진함)
                Rounded(d2, w, h, r, -bw - F);     // 안쪽 끝 (투명)
                Ring(white, b, a, bc, bc0, false, clip);
                if (bw > 2 * F) Ring(white, c2, b, bc, bc, false, clip);
                Ring(white, c2, d2, bc, bc0, false, clip);
            }
        }

        /// <summary>두 테두리 사이 띠 (안쪽 색 → 바깥 색).</summary>
        static readonly List<Vector2> ringA = new List<Vector2>(), ringB = new List<Vector2>(), ringC = new List<Vector2>(), ringD = new List<Vector2>();
        static Rect tBox, tUv; static Vector2 tCenter; static float tCs, tSn, tW, tH;

        /// <summary>상자 안 좌표 → 화면 (회전 포함).</summary>
        static Vector2 T(Vector2 p)
        {
            var q = new Vector2(tBox.x + p.x, tBox.y + p.y) - tCenter;
            return tCenter + new Vector2(q.x * tCs - q.y * tSn, q.x * tSn + q.y * tCs);
        }

        /// <summary>상자 안 좌표 → 영상 텍스처 좌표.</summary>
        static Vector2 VUV(Vector2 p)
        {
            return new Vector2(tUv.x + Mathf.Clamp01(p.x / tW) * tUv.width, tUv.y + (1 - Mathf.Clamp01(p.y / tH)) * tUv.height);
        }

        static Vector2 UV(Vector2 p, bool video) { return video ? VUV(p) : Vector2.zero; }

        static DMNoteKeyViewer.Core.Gradient tGrad; static float tOpacity;
        static ShadowSpec tShadow;

        /// <summary>그림자 색: 그라데이션이면 그 자리 색 × k, 아니면 단색 그대로.</summary>
        static Color SC(Vector2 p, Color solid, float k)
        {
            if (tShadow == null || tShadow.Gradient == null) return solid;
            var c = tShadow.Gradient.At(p.x, p.y, tW, tH).ToStraight();
            return new Color(c.R, c.G, c.B, c.A * tOpacity * k);
        }

        /// <summary>상자 안 점의 그라데이션 색 × k (가장자리 옅게).</summary>
        static Color GC(Vector2 p, float k)
        {
            var c = tGrad.At(p.x, p.y, tW, tH).ToStraight();
            return new Color(c.R, c.G, c.B, c.A * tOpacity * k);
        }

        static void RingG(Texture tex, List<Vector2> inner, List<Vector2> outer, float ki, float ko, Rect clip)
        {
            int n = Math.Min(inner.Count, outer.Count);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                poly.Clear();
                poly.Add(new V { P = T(inner[i]), C = GC(inner[i], ki) });
                poly.Add(new V { P = T(outer[i]), C = GC(outer[i], ko) });
                poly.Add(new V { P = T(outer[j]), C = GC(outer[j], ko) });
                poly.Add(new V { P = T(inner[j]), C = GC(inner[j], ki) });
                Fan(tex, poly, clip);
            }
        }

        static void Ring(Texture tex, List<Vector2> inner, List<Vector2> outer, Color ci, Color co, bool video, Rect clip)
        {
            int n = Math.Min(inner.Count, outer.Count);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                poly.Clear();
                poly.Add(new V { P = T(inner[i]), Uv = UV(inner[i], video), C = ci });
                poly.Add(new V { P = T(outer[i]), Uv = UV(outer[i], video), C = co });
                poly.Add(new V { P = T(outer[j]), Uv = UV(outer[j], video), C = co });
                poly.Add(new V { P = T(inner[j]), Uv = UV(inner[j], video), C = ci });
                Fan(tex, poly, clip);
            }
        }
    }
}
