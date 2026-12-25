// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 같은 텍스처를 쓰는 사각형을 모아 한 번에 그려요 (GL 즉시 모드, OnGUI Repaint 안에서).
    /// IMGUI는 사각형마다 따로 그려서 노트가 많으면 무거워져요.
    /// 셰이더를 못 찾으면 쓰지 않아요 (원래 방식으로 그림).
    /// </summary>
    public static class GlBatch
    {
        static Material mat;
        static bool tried;
        static Texture cur;
        static Material curMat;
        static bool open, pushed, linear;
        public static int DrawCalls;
        public static string ShaderName;

        public static bool Available
        {
            get
            {
                if (!tried)
                {
                    tried = true;
                    foreach (var n in new[] { "UI/Default", "Sprites/Default" })
                    {
                        var sh = Shader.Find(n);
                        if (sh == null) continue;
                        mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                        ShaderName = n;
                        break;
                    }
                    Main.Log(mat != null ? "빠른 그리기: " + ShaderName : "빠른 그리기 셰이더를 못 찾았어요 (원래 방식으로 그려요)");
                }
                return mat != null;
            }
        }

        public static bool Begin()
        {
            if (!Available) return false;
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            cur = null; open = false; pushed = false;
            DrawCalls = 0;
            return true;
        }

        static void Push()
        {
            if (pushed) return;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            pushed = true;
        }

        static Color lastCol; static bool hasCol;

        static void Col(Color c)
        {
            if (hasCol && c == lastCol) return; // 같은 색이면 다시 안 보내요
            lastCol = c; hasCol = true;
            if (linear) c = new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
            GL.Color(c);
        }

        // ── 비틀어 그리기 (편집 창 3D 보기) ──
        static bool mapped; static Plane2 map; static Rect mapClip;
        static readonly List<CamDraw.V> clipPoly = new List<CamDraw.V>(8);

        /// <summary>이제부터 모든 꼭짓점을 이 변환으로 옮기고 clip(화면 좌표) 안쪽만 그려요. ClearMap까지.</summary>
        public static void SetMap(Plane2 m, Rect clip) { mapped = true; map = m; mapClip = clip; }
        public static void ClearMap() { mapped = false; }

        static Vector2 M(Vector2 p) { return new Vector2(map.A * p.x + map.B * p.y + map.E, map.C * p.x + map.D * p.y + map.F); }

        static void Clipped(Material m, Texture tex)
        {
            CamDraw.Clip(clipPoly, mapClip);
            for (int k = 1; k + 1 < clipPoly.Count; k++)
            {
                CamDraw.V a = clipPoly[0], b = clipPoly[k], c = clipPoly[k + 1];
                RawTri(m, tex, a.P, b.P, c.P, a.Uv, b.Uv, c.Uv, a.C, b.C, c.C);
            }
        }

        /// <summary>화면 좌표 선 (3D 보기의 테두리). clip 안쪽만.</summary>
        public static void Line(Vector2 a, Vector2 b, float w, Color c, Rect clip)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 1e-3f) return;
            var n = new Vector2(-d.y, d.x) * (w / 2 / len);
            bool on = mapped; var m0 = map; var c0 = mapClip;
            SetMap(new Plane2 { A = 1, D = 1 }, clip);
            Quad(Texture2D.whiteTexture, a + n, b + n, b - n, a - n, new Rect(0, 0, 1, 1), c, c, c, c);
            mapped = on; map = m0; mapClip = c0;
        }

        /// <summary>네 꼭짓점: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래. uv는 Unity 방식 (아래가 0).</summary>
        public static void Quad(Texture tex, Vector2 tl, Vector2 tr, Vector2 br, Vector2 bl, Rect uv, Color ctl, Color ctr, Color cbr, Color cbl)
        {
            if (tex == null) return;
            if (mapped)
            {
                tl = M(tl); tr = M(tr); br = M(br); bl = M(bl);
                if (!(mapClip.Contains(tl) && mapClip.Contains(tr) && mapClip.Contains(br) && mapClip.Contains(bl)))
                {
                    clipPoly.Clear();
                    clipPoly.Add(new CamDraw.V { P = tl, Uv = new Vector2(uv.xMin, uv.yMax), C = ctl });
                    clipPoly.Add(new CamDraw.V { P = tr, Uv = new Vector2(uv.xMax, uv.yMax), C = ctr });
                    clipPoly.Add(new CamDraw.V { P = br, Uv = new Vector2(uv.xMax, uv.yMin), C = cbr });
                    clipPoly.Add(new CamDraw.V { P = bl, Uv = new Vector2(uv.xMin, uv.yMin), C = cbl });
                    Clipped(null, tex);
                    return;
                }
            }
            Quads(tex);
            Col(ctl); GL.TexCoord2(uv.xMin, uv.yMax); GL.Vertex3(tl.x, tl.y, 0);
            Col(ctr); GL.TexCoord2(uv.xMax, uv.yMax); GL.Vertex3(tr.x, tr.y, 0);
            Col(cbr); GL.TexCoord2(uv.xMax, uv.yMin); GL.Vertex3(br.x, br.y, 0);
            Col(cbl); GL.TexCoord2(uv.xMin, uv.yMin); GL.Vertex3(bl.x, bl.y, 0);
        }

        /// <summary>꼭짓점마다 텍스처 좌표가 다른 사각형 (노트 이미지). 순서는 왼위·오위·오아래·왼아래.</summary>
        public static void Quad(Texture tex, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color ca, Color cb, Color cc, Color cd)
        {
            if (tex == null) return;
            if (mapped)
            {
                clipPoly.Clear();
                clipPoly.Add(new CamDraw.V { P = M(a), Uv = ua, C = ca }); clipPoly.Add(new CamDraw.V { P = M(b), Uv = ub, C = cb });
                clipPoly.Add(new CamDraw.V { P = M(c), Uv = uc, C = cc }); clipPoly.Add(new CamDraw.V { P = M(d), Uv = ud, C = cd });
                Clipped(null, tex);
                return;
            }
            Quads(tex);
            Col(ca); GL.TexCoord2(ua.x, ua.y); GL.Vertex3(a.x, a.y, 0);
            Col(cb); GL.TexCoord2(ub.x, ub.y); GL.Vertex3(b.x, b.y, 0);
            Col(cc); GL.TexCoord2(uc.x, uc.y); GL.Vertex3(c.x, c.y, 0);
            Col(cd); GL.TexCoord2(ud.x, ud.y); GL.Vertex3(d.x, d.y, 0);
        }

        /// <summary>이 텍스처로 사각형을 이어 그릴 준비 (같은 텍스처가 이어지면 그대로).</summary>
        static void Quads(Texture tex)
        {
            if (ReferenceEquals(tex, cur) && open && mode == GL.QUADS && ReferenceEquals(curMat, mat)) return;
            if (open) GL.End();
            Push();
            mat.mainTexture = tex;
            mat.SetPass(0);
            curMat = mat;
            GL.Begin(GL.QUADS);
            hasCol = false;
            cur = tex; open = true; mode = GL.QUADS;
            DrawCalls++;
        }

        /// <summary>삼각형 하나 (볼록 다각형을 부채꼴로 나눠 그릴 때).</summary>
        public static void Tri(Texture tex, Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Color ca, Color cb, Color cc)
        {
            Tri(null, tex, a, b, c, ua, ub, uc, ca, cb, cc);
        }

        /// <summary>m: 다른 재질 (OS 글꼴 글자는 글꼴 재질 = 텍스처 알파만 써요). null이면 기본.</summary>
        public static void Tri(Material m, Texture tex, Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Color ca, Color cb, Color cc)
        {
            if (tex == null) return;
            if (mapped)
            {
                clipPoly.Clear();
                clipPoly.Add(new CamDraw.V { P = M(a), Uv = ua, C = ca }); clipPoly.Add(new CamDraw.V { P = M(b), Uv = ub, C = cb }); clipPoly.Add(new CamDraw.V { P = M(c), Uv = uc, C = cc });
                Clipped(m, tex);
                return;
            }
            RawTri(m, tex, a, b, c, ua, ub, uc, ca, cb, cc);
        }

        static void RawTri(Material m, Texture tex, Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Color ca, Color cb, Color cc)
        {
            var useMat = m ?? mat;
            if (!ReferenceEquals(tex, cur) || !open || mode != GL.TRIANGLES || !ReferenceEquals(useMat, curMat))
            {
                if (open) GL.End();
                Push();
                useMat.mainTexture = tex;
                useMat.SetPass(0);
                curMat = useMat;
                GL.Begin(GL.TRIANGLES);
                hasCol = false;
                cur = tex; open = true; mode = GL.TRIANGLES;
                DrawCalls++;
            }
            Col(ca); GL.TexCoord2(ua.x, ua.y); GL.Vertex3(a.x, a.y, 0);
            Col(cb); GL.TexCoord2(ub.x, ub.y); GL.Vertex3(b.x, b.y, 0);
            Col(cc); GL.TexCoord2(uc.x, uc.y); GL.Vertex3(c.x, c.y, 0);
        }

        static int mode;

        /// <summary>IMGUI로 그리기 전에: 모은 걸 먼저 그려요.</summary>
        public static void Break()
        {
            if (open) { GL.End(); open = false; }
            if (pushed) { GL.PopMatrix(); pushed = false; }
            cur = null; curMat = null;
        }

        public static void End() { Break(); }
    }
}
