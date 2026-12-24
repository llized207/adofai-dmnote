// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using UnityEngine;
using V = DMNoteKeyViewer.CamDraw.V;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 회전한 키의 글자 그라데이션. IMGUI 잘라 그리기는 회전과 같이 못 써서,
    /// 글자 조각을 직접 만들고 꼭짓점마다 그 자리 그라데이션 색을 넣어 GL로 그려요.
    /// 파일 글꼴은 FileText 조각, OS 글꼴은 Unity 글꼴 텍스처의 글자 칸을 써요.
    /// 좌표는 모두 회전 전 기준으로 만든 뒤 돌리고, 편집 창이면 캔버스 사각형으로 잘라요.
    /// </summary>
    public static class GradText
    {
        static readonly List<V> poly = new List<V>(4);

        public sealed class Ctx
        {
            public Vector2 Pivot; public float Cos, Sin; // 회전
            public Vector2 ScaleCenter; public float Scale = 1f; // 튀는 효과 배율
            public Vector2 Offset; public Rect Clip;          // 화면으로 옮기기, 자르기
            public DMNoteKeyViewer.Core.Gradient Grad; public Rect Box; public float Opacity = 1f;
            public Color Tint = Color.white; // 그라데이션이 없을 때 색
        }

        static Vector2 Xf(Ctx c, Vector2 p)
        {
            if (c.Scale != 1f) p = c.ScaleCenter + (p - c.ScaleCenter) * c.Scale;
            var d = p - c.Pivot;
            p = c.Pivot + new Vector2(d.x * c.Cos - d.y * c.Sin, d.x * c.Sin + d.y * c.Cos);
            return p + c.Offset;
        }

        static Color At(Ctx c, Vector2 p)
        {
            if (c.Grad == null) return new Color(c.Tint.r, c.Tint.g, c.Tint.b, c.Tint.a * c.Opacity);
            var b = c.Box;
            var g = c.Grad.At(Mathf.Clamp(p.x - b.x, 0, b.width), Mathf.Clamp(p.y - b.y, 0, b.height), b.width, b.height);
            if (g.A <= 0.0001f) return new Color(0, 0, 0, 0);
            return new Color(g.R / g.A, g.G / g.A, g.B / g.A, g.A * c.Opacity);
        }

        /// <summary>조각 하나 (회전 전 사각형 d, 텍스처 좌표 네 점: 왼위·오위·오아래·왼아래). 가로로 n조각 나눠 색을 더 촘촘히.</summary>
        static void Glyph(Ctx c, Material m, Texture tex, Rect d, Vector2 uTL, Vector2 uTR, Vector2 uBR, Vector2 uBL, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                float x0 = d.x + d.width * t0, x1 = d.x + d.width * t1;
                Vector2 a = new Vector2(x0, d.yMin), b = new Vector2(x1, d.yMin), cc = new Vector2(x1, d.yMax), e = new Vector2(x0, d.yMax);
                poly.Clear();
                poly.Add(new V { P = Xf(c, a), Uv = Vector2.Lerp(uTL, uTR, t0), C = At(c, a) });
                poly.Add(new V { P = Xf(c, b), Uv = Vector2.Lerp(uTL, uTR, t1), C = At(c, b) });
                poly.Add(new V { P = Xf(c, cc), Uv = Vector2.Lerp(uBL, uBR, t1), C = At(c, cc) });
                poly.Add(new V { P = Xf(c, e), Uv = Vector2.Lerp(uBL, uBR, t0), C = At(c, e) });
                CamDraw.Clip(poly, c.Clip);
                for (int k = 1; k + 1 < poly.Count; k++)
                    GlBatch.Tri(m, tex, poly[0].P, poly[k].P, poly[k + 1].P, poly[0].Uv, poly[k].Uv, poly[k + 1].Uv, poly[0].C, poly[k].C, poly[k + 1].C);
            }
        }

        /// <summary>파일 글꼴 조각들 (FileText.Emit 결과).</summary>
        public static void DrawFile(Ctx c, List<FileText.Quad> quads)
        {
            foreach (var q in quads)
            {
                var uv = q.Uv; // Unity 방식 (아래가 0)
                if (q.Colored)
                {
                    // 컬러 이모지는 그라데이션 없이 그대로
                    var g = c.Grad; c.Grad = null;
                    Glyph(c, null, q.Tex, q.Dst, new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMin), 1);
                    c.Grad = g;
                    continue;
                }
                Glyph(c, null, q.Tex, q.Dst,
                    new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMin), 4);
            }
        }

        /// <summary>OS 글꼴: 글자 칸을 Unity 글꼴 텍스처에서 꺼내 그려요. 못 그리면 false.</summary>
        public static bool DrawOs(Ctx c, Font f, string text, int px, FontStyle style, Rect rect)
        {
            if (f == null || string.IsNullOrEmpty(text) || f.material == null) return false;
            f.RequestCharactersInTexture(text, px, style);
            var tex = f.material.mainTexture;
            if (tex == null) return false;
            // 한 줄 너비, 가운데 정렬
            float w = 0;
            CharacterInfo ci;
            foreach (char ch in text) if (f.GetCharacterInfo(ch, out ci, px, style)) w += ci.advance;
            float k = f.fontSize > 0 ? px / (float)f.fontSize : 1f;
            float lineH = f.lineHeight > 0 ? f.lineHeight * k : px * 1.2f;
            float asc = f.ascent > 0 ? f.ascent * k : px * 0.9f;
            float baseline = rect.center.y - lineH / 2f + asc;
            float x = rect.center.x - w / 2f;
            c.Box = new Rect(x, rect.center.y - lineH / 2f, w, lineH);
            foreach (char ch in text)
            {
                if (!f.GetCharacterInfo(ch, out ci, px, style)) continue;
                var d = Rect.MinMaxRect(x + ci.minX, baseline - ci.maxY, x + ci.maxX, baseline - ci.minY);
                if (d.width > 0 && d.height > 0)
                    Glyph(c, f.material, tex, d, ci.uvTopLeft, ci.uvTopRight, ci.uvBottomRight, ci.uvBottomLeft, 4);
                x += ci.advance;
            }
            return true;
        }
    }
}
