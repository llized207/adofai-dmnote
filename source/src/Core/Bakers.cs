// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace DMNoteKeyViewer.Core
{
    /// <summary>구운 그림 하나. 키 상자(원래 px) 기준으로 (−PadX, −PadY)에서 시작해 (W/Scale, H/Scale) 크기를 덮어요.</summary>
    public sealed class Baked
    {
        public Canvas Canvas;
        public float Scale;
        public float PadX, PadY;   // 원래 px 단위
        public float DrawW { get { return Canvas.W / Scale; } }
        public float DrawH { get { return Canvas.H / Scale; } }
    }

    public static class KeyBaker
    {
        /// <summary>키 면 한 상태를 구워요 (그림자·배경·이미지·테두리. 글자는 Unity에서 따로).</summary>
        public static Baked Bake(FaceStyle f, float w, float h, float scale, Img image) { return Bake(f, w, h, scale, image, 0); }

        /// <summary>part: 0 전부, 1 그림자만, 2 그림자 빼고 (자리·크기는 셋 다 같아요 → 그룹 그림자용).</summary>
        public static Baked Bake(FaceStyle f, float w, float h, float scale, Img image, int part)
        {
            if (f.Invisible) return null;
            if (f.Pixel > 0) return BakePixel(f, w, h, scale, image, part);
            float pad = 1f / scale * 2f;
            if (f.Shadow != null)
                pad += Math.Max(Math.Abs(f.Shadow.OffsetX), Math.Abs(f.Shadow.OffsetY)) + f.Shadow.Blur * 1.5f;
            pad = (float)Math.Ceiling(pad * scale - 0.001f) / scale; // 키 모서리가 텍스처 픽셀에 딱 맞게 (화면에서 안 번지게)
            int cw = (int)Math.Ceiling((w + pad * 2) * scale);
            int ch = (int)Math.Ceiling((h + pad * 2) * scale);
            var cv = new Canvas(cw, ch);

            float r = Math.Min(f.Radius, Math.Min(w, h) / 2f);
            float bw = f.Border != null ? Math.Min(f.BorderWidth, Math.Min(w, h) / 2f) : 0f;
            float ir = Math.Max(0, r - bw);
            float iw = w - bw * 2, ih = h - bw * 2;

            // 이미지 배치 계산 (안쪽 상자 기준)
            ImagePlacement place = null;
            if (image != null && image.W > 0 && image.H > 0)
                place = ImagePlacement.Compute(f.ImageFit, f.ImageTf, bw, bw, iw, ih, image.W, image.H);
            bool tinted = f.ImageBrightness != 1f || f.ImageTint != null;
            Canvas layer = null; // 안 돌린 이미지는 키 크기 그림으로 한 번에 뽑아 둬요 (픽셀마다 섞는 것보다 훨씬 빨라요)
            if (place != null) { cv.Fine = true; if (part != 1) layer = place.Layer(image, cw, ch, scale, pad); if (layer == null) image = place.Fit(image, scale); }

            // 가장자리·모서리에서 떨어진 안쪽은 덮임이 늘 1이라 거리 계산을 건너뛰어요 (결과는 같아요)
            float one = 1f / scale, corner = Math.Max(r, bw + ir) + one, edge1 = bw + one;
            bool solidBg = f.Background != null && f.Background.Grad == null;
            var bgc = solidBg ? PRGBA.From(f.Background.Solid) : default(PRGBA);
            bool noShadow = f.Shadow == null || part == 2;

            bool plain = solidBg && place == null; // 안쪽이 한 색이면 줄째로 칠해요
            Work.Rows(ch, cw * 6, (row0, row1) =>
            {
            for (int py = row0; py < row1; py++)
            {
                float y = (py + 0.5f) / scale - pad;
                bool yMid = y >= corner && y <= h - corner, yIn = y >= edge1 && y <= h - edge1;
                float fx0 = yMid ? edge1 : corner, fx1 = w - fx0;
                for (int px = 0; px < cw; px++)
                {
                    float x = (px + 0.5f) / scale - pad;
                    if (yIn && x >= fx0 && x <= fx1)
                    {
                        if (part == 1) { while (px + 1 < cw && (px + 1.5f) / scale - pad <= fx1) px++; continue; }
                        if (plain)
                        {
                            var line = cv.Px;
                            for (int o = (py * cw + px) * 4; ; o += 4)
                            {
                                line[o] = bgc.R; line[o + 1] = bgc.G; line[o + 2] = bgc.B; line[o + 3] = bgc.A;
                                if (px + 1 >= cw || (px + 1.5f) / scale - pad > fx1) break;
                                px++;
                            }
                            continue;
                        }
                        if (solidBg) cv.Over(px, py, bgc, 1f);
                        else if (f.Background != null) cv.Over(px, py, f.Background.At(x, y, w, h), 1f);
                        if (place != null)
                        {
                            float u, v;
                            if (place.Map(x, y, out u, out v))
                            {
                                var c = layer != null ? layer.At(px, py) : image.At(u, v);
                                if (tinted) c = f.Tinted(c, x, y, w, h);
                                cv.Over(px, py, c, 1f * place.EdgeCoverage(x, y, scale));
                            }
                        }
                        continue;
                    }
                    if (noShadow && (x < -one || y < -one || x > w + one || y > h + one)) continue; // 상자 밖 (그림자 없음)
                    float dOuter = Sdf.RoundRect(x, y, 0, 0, w, h, r) * scale;
                    float covOuter = Sdf.Cov(dOuter);

                    // 1. 그림자 (요소 바깥에만)
                    if (f.Shadow != null && covOuter < 1f && part != 2)
                    {
                        float ds = Sdf.RoundRect(x - f.Shadow.OffsetX, y - f.Shadow.OffsetY, 0, 0, w, h, r) * scale;
                        float sc = Sdf.Blurred(ds, f.Shadow.Blur * 0.5f * scale) * (1f - covOuter);
                        if (sc > 0) cv.Over(px, py, f.Shadow.Gradient != null ? f.Shadow.At(x - f.Shadow.OffsetX, y - f.Shadow.OffsetY, w, h) : PRGBA.From(f.Shadow.Color), sc);
                    }
                    if (covOuter <= 0 || part == 1) continue;

                    float covInner = bw > 0
                        ? Sdf.Cov(Sdf.RoundRect(x, y, bw, bw, iw, ih, ir) * scale)
                        : covOuter;

                    // 2. 배경 (테두리 안쪽)
                    var face = f.Background != null && covInner > 0 ? f.Background.At(x, y, w, h) : default(PRGBA);

                    // 3. 이미지
                    if (place != null && covInner > 0)
                    {
                        float u, v;
                        if (place.Map(x, y, out u, out v))
                        {
                            var c = layer != null ? layer.At(px, py) : image.At(u, v);
                            if (tinted) c = f.Tinted(c, x, y, w, h);
                            c = c.Scale(place.EdgeCoverage(x, y, scale)); // 이미지 가장자리 안티앨리어싱
                            float k = 1f - c.A;
                            face = new PRGBA(c.R + face.R * k, c.G + face.G * k, c.B + face.B * k, c.A + face.A * k);
                        }
                    }

                    // 4. 테두리 띠. 안쪽과 테두리는 한 픽셀을 나눠 갖는 사이라, 겹쳐 칠하지 않고 더해요
                    //    (겹쳐 칠하면 경계 픽셀이 반투명해져서 같은 색이어도 뒤가 비치는 선이 보여요)
                    face = face.Scale(covInner);
                    float band = bw > 0 ? covOuter - covInner : 0;
                    if (band > 0) { var c = f.Border.At(x, y, w, h).Scale(band); face = new PRGBA(face.R + c.R, face.G + c.G, face.B + c.B, face.A + c.A); }
                    cv.Over(px, py, face, 1f);
                }
            }
            });
            if (layer != null) layer.Release();
            return new Baked { Canvas = cv, Scale = scale, PadX = pad, PadY = pad };
        }

        /// <summary>픽셀 모양: 모서리·테두리·배경·그림자를 칸 단위로 (가장자리 번짐 없이). 넣은 이미지는 원래 화질 그대로 칸 모양으로만 잘라요.</summary>
        static Baked BakePixel(FaceStyle f, float w, float h, float scale, Img image, int part)
        {
            float bw = f.Border != null ? f.BorderWidth : 0f;
            var m = new PixelMask(w, h, f.Pixel, f.Radius, bw);
            float pad = 2f / scale;
            var sh = part == 2 ? null : f.Shadow;
            if (f.Shadow != null)
                pad += Math.Max(Math.Abs(f.Shadow.OffsetX), Math.Abs(f.Shadow.OffsetY)) + f.Shadow.Blur * 1.5f + Math.Max(m.Cw, m.Ch);
            pad = (float)Math.Ceiling(pad * scale - 0.001f) / scale;
            int cw = (int)Math.Ceiling((w + pad * 2) * scale), ch = (int)Math.Ceiling((h + pad * 2) * scale);
            var cv = new Canvas(cw, ch);

            // 이미지 자리는 테두리 안쪽 (칸에 맞춘 두께)
            float bx = bw > 0 ? Math.Max(1, (float)Math.Round(bw / f.Pixel)) * m.Cw : 0, by = bw > 0 ? Math.Max(1, (float)Math.Round(bw / f.Pixel)) * m.Ch : 0;
            bx = Math.Min(bx, w / 2f); by = Math.Min(by, h / 2f);
            ImagePlacement place = null;
            if (image != null && image.W > 0 && image.H > 0 && w - bx * 2 > 0 && h - by * 2 > 0)
                place = ImagePlacement.Compute(f.ImageFit, f.ImageTf, bx, by, w - bx * 2, h - by * 2, image.W, image.H);
            bool tinted = f.ImageBrightness != 1f || f.ImageTint != null;
            Canvas layer = null; // 안 돌린 이미지는 키 크기 그림으로 한 번에 뽑아 둬요 (픽셀마다 섞는 것보다 훨씬 빨라요)
            if (place != null) { cv.Fine = true; if (part != 1) layer = place.Layer(image, cw, ch, scale, pad); if (layer == null) image = place.Fit(image, scale); }

            float r = Math.Min(f.Radius, Math.Min(w, h) / 2f);
            int sx = 0, sy = 0; bool hard = false;
            if (sh != null)
            {
                hard = sh.Blur * 0.5f * scale <= 0.01f; // 흐림이 없으면 본체와 똑같은 모양을 칸만큼 밀어요
                sx = (int)Math.Round(sh.OffsetX / m.Cw); sy = (int)Math.Round(sh.OffsetY / m.Ch);
            }
            // 칸마다 색을 한 번만 구해요
            int gx0 = (int)Math.Floor(-pad / m.Cw), gy0 = (int)Math.Floor(-pad / m.Ch);
            int gw = (int)Math.Ceiling((w + pad) / m.Cw) - gx0 + 1, gh = (int)Math.Ceiling((h + pad) / m.Ch) - gy0 + 1;
            var cell = new PRGBA[gw * gh];
            for (int j = 0; j < gh; j++)
                for (int i = 0; i < gw; i++)
                {
                    int cx = gx0 + i, cy = gy0 + j;
                    float x = (cx + 0.5f) * m.Cw, y = (cy + 0.5f) * m.Ch;
                    var c = new PRGBA(0, 0, 0, 0);
                    if (!m.Body(cx, cy))
                    {
                        if (sh != null)
                        {
                            float ox = hard ? sx * m.Cw : sh.OffsetX, oy = hard ? sy * m.Ch : sh.OffsetY;
                            float cov = hard ? (m.Body(cx - sx, cy - sy) ? 1f : 0f) : Sdf.Blurred(Sdf.RoundRect(x - ox, y - oy, 0, 0, w, h, r) * scale, sh.Blur * 0.5f * scale);
                            if (cov > 0.004f) c = sh.At(x - ox, y - oy, w, h).Scale(cov);
                        }
                    }
                    else if (part != 1)
                    {
                        if (!m.Inner(cx, cy)) c = f.Border.At(x, y, w, h);
                        else if (f.Background != null) c = f.Background.At(x, y, w, h);
                    }
                    cell[j * gw + i] = c;
                }
            var col = new int[cw];
            for (int px = 0; px < cw; px++) col[px] = (int)Math.Floor(((px + 0.5f) / scale - pad) / m.Cw);
            for (int py = 0; py < ch; py++)
            {
                float y = (py + 0.5f) / scale - pad;
                int cy = (int)Math.Floor(y / m.Ch), j = cy - gy0;
                if (j < 0 || j >= gh) continue;
                for (int px = 0; px < cw; px++)
                {
                    int cx = col[px], i = cx - gx0;
                    if (i < 0 || i >= gw) continue;
                    cv.Over(px, py, cell[j * gw + i], 1f);
                    if (place == null || part == 1 || !m.Inner(cx, cy)) continue;
                    float x = (px + 0.5f) / scale - pad, u, v;
                    if (!place.Map(x, y, out u, out v)) continue;
                    var c = layer != null ? layer.At(px, py) : image.At(u, v);
                    if (tinted) c = f.Tinted(c, x, y, w, h);
                    cv.Over(px, py, c, place.EdgeCoverage(x, y, scale));
                }
            }
            if (layer != null) layer.Release();
            return new Baked { Canvas = cv, Scale = scale, PadX = pad, PadY = pad };
        }
    }

    /// <summary>
    /// 픽셀 모양의 칸 지도: 키 상자를 같은 크기 칸으로 나누고, 둥근 모서리를 계단으로 깎아요.
    /// 칸 수는 키 크기에 딱 맞게 (좌우·위아래 대칭).
    /// </summary>
    sealed class PixelMask
    {
        public readonly int Nx, Ny; public readonly float Cw, Ch;
        readonly bool[] body, edge;

        public PixelMask(float w, float h, float px, float radius, float border)
        {
            Nx = Math.Max(1, Math.Min(2000, (int)Math.Round(w / px)));
            Ny = Math.Max(1, Math.Min(2000, (int)Math.Round(h / px)));
            Cw = w / Nx; Ch = h / Ny;
            int half = Math.Min(Nx, Ny) / 2;
            // 라운딩이 조금이라도 있으면 한 칸은 깎아요 (작은 값에서도 픽셀 느낌이 나게)
            int r = radius <= 0 ? 0 : Math.Min(half, Math.Max(1, (int)Math.Round(radius / px)));
            // 끝까지 둥글면(동그라미·알약) 조금 덜 깎아서 맨 윗줄이 안 비게
            float lim = r * 2 >= Math.Min(Nx, Ny) - 1 && r > 1 ? r - 0.1f : r - 0.5f;
            body = new bool[Nx * Ny];
            for (int y = 0; y < Ny; y++)
                for (int x = 0; x < Nx; x++)
                {
                    int ix = Math.Min(x, Nx - 1 - x), iy = Math.Min(y, Ny - 1 - y);
                    bool on = true;
                    if (ix < r && iy < r)
                    {
                        float dx = r - ix - 0.5f, dy = r - iy - 0.5f;
                        on = dx * dx + dy * dy <= lim * lim;
                    }
                    body[y * Nx + x] = on;
                }
            // 테두리: 바깥에서 n칸까지 (모서리는 대각선으로 이어지는 도트 그림 방식)
            int n = border <= 0 ? 0 : Math.Min(half + 1, Math.Max(1, (int)Math.Round(border / px)));
            edge = new bool[Nx * Ny];
            for (int k = 0; k < n; k++)
            {
                var add = new System.Collections.Generic.List<int>();
                for (int y = 0; y < Ny; y++)
                    for (int x = 0; x < Nx; x++)
                        if (Inner(x, y) && !(Inner(x - 1, y) && Inner(x + 1, y) && Inner(x, y - 1) && Inner(x, y + 1))) add.Add(y * Nx + x);
                if (add.Count == 0) break;
                foreach (int i in add) edge[i] = true;
            }
        }

        public bool Body(int x, int y) { return x >= 0 && y >= 0 && x < Nx && y < Ny && body[y * Nx + x]; }
        /// <summary>테두리 안쪽 (배경·이미지 자리).</summary>
        public bool Inner(int x, int y) { return Body(x, y) && !edge[y * Nx + x]; }
    }

    /// <summary>이미지 맞춤(fit) + 변환(이동→회전→크기)을 역으로 풀어 uv를 구해요.</summary>
    public sealed class ImagePlacement
    {
        float cx, cy, dw, dh, cos, sin, scale;

        public static ImagePlacement Compute(string fit, ImageTransform tf, float bx, float by, float bw, float bh, int nw, int nh)
        {
            float dw, dh, dx, dy;
            switch (fit)
            {
                case "fill": dw = bw; dh = bh; dx = bx; dy = by; break;
                case "contain":
                case "cover":
                case "scale-down":
                case "none":
                    {
                        float k;
                        if (fit == "none") k = 1f;
                        else if (fit == "contain") k = Math.Min(bw / nw, bh / nh);
                        else if (fit == "cover") k = Math.Max(bw / nw, bh / nh);
                        else k = Math.Min(1f, Math.Min(bw / nw, bh / nh));
                        dw = nw * k; dh = nh * k;
                        dx = bx + (bw - dw) / 2f; dy = by + (bh - dh) / 2f;
                        break;
                    }
                default:
                    // 값이 없으면: 원래 비율로 키 너비에 맞추고 위쪽에 붙임
                    dw = bw; dh = bw * nh / nw; dx = bx; dy = by;
                    break;
            }
            var p = new ImagePlacement
            {
                dw = dw, dh = dh,
                cx = dx + dw / 2f, cy = dy + dh / 2f,
                cos = 1, sin = 0, scale = 1,
            };
            if (tf != null)
            {
                p.cx += tf.OffsetX;
                p.cy += tf.OffsetY;
                double rad = tf.Rotation * Math.PI / 180.0;
                p.cos = (float)Math.Cos(rad);
                p.sin = (float)Math.Sin(rad);
                p.scale = Math.Abs(tf.Scale) < 1e-4f ? 1e-4f : tf.Scale;
            }
            return p;
        }

        /// <summary>화면에 보이는 크기로 줄인 이미지 (키보다 훨씬 큰 그림이 자글거리지 않게).</summary>
        public Img Fit(Img im, float pxScale) { float k = Math.Abs(scale) * pxScale; return im.Fit(dw * k, dh * k); }

        /// <summary>이 배율로 구우면 원본 픽셀 하나가 텍스처 픽셀 하나.</summary>
        public float FullScale(Img im) { float k = Math.Abs(scale); return Math.Max(im.W / Math.Max(1e-3f, dw * k), im.H / Math.Max(1e-3f, dh * k)); }

        /// <summary>안 돌리고 안 뒤집은 이미지를 키 텍스처 크기 그림으로. 돌렸으면 null.</summary>
        public Canvas Layer(Img im, int cw, int ch, float pxScale, float pad)
        {
            if (sin != 0 || cos <= 0 || scale <= 0 || dw <= 0 || dh <= 0) return null;
            float kx = im.W / (dw * scale), ky = im.H / (dh * scale); // 배치 px 하나에 원본 픽셀 몇 개
            return im.Layer(cw, ch, kx / pxScale, (0.5f / pxScale - pad - cx) * kx + im.W * 0.5f - 0.5f, ky / pxScale, (0.5f / pxScale - pad - cy) * ky + im.H * 0.5f - 0.5f);
        }

        public bool Map(float x, float y, out float u, out float v)
        {
            float qx = x - cx, qy = y - cy;
            float rx = qx * cos + qy * sin;      // 회전 역
            float ry = -qx * sin + qy * cos;
            rx /= scale; ry /= scale;
            u = rx / dw + 0.5f;
            v = ry / dh + 0.5f;
            return u > -0.01f && u < 1.01f && v > -0.01f && v < 1.01f;
        }

        /// <summary>변환된 이미지 사각형 가장자리의 덮임 (1px AA).</summary>
        public float EdgeCoverage(float x, float y, float pxScale)
        {
            float qx = x - cx, qy = y - cy;
            float rx = (qx * cos + qy * sin) / scale;
            float ry = (-qx * sin + qy * cos) / scale;
            float d = Math.Max(Math.Abs(rx) - dw / 2f, Math.Abs(ry) - dh / 2f) * scale * pxScale;
            return Sdf.Cov(d);
        }
    }

    /// <summary>노트 트랙 하나의 텍스처들. 모두 첫 줄 = 트랙 먼 끝(위).</summary>
    public sealed class TrackTextures
    {
        public Canvas Body;        // W × H, 본체 색 × 페이드 (+ 옆 테두리)
        public Canvas BodyCap;     // W × capH, 먼 끝 둥근 모서리 마스크 (흰색, 틴트용) 또는 열 색
        public bool BodyCapColored;// true면 캡에 색이 구워져 있음 (가로 성분 그라데이션)
        public Canvas BorderCap;   // 테두리 캡 마스크 (없으면 null)
        public float CapH;         // 원래 px
        public Canvas Glow;        // (W+2g) × H
        public Canvas GlowCap;     // (W+2g) × g, 먼 끝 바깥쪽 마스크 (흰색)
        public float GlowSize;
        public bool BodySlant, GlowSlant; // 그라데이션이 기울어서 노트 끝 조각 안에서도 색이 바뀌어요 (NoteRamp로 칠해요)
        public float Scale;
    }

    /// <summary>노트 끝 조각(흰 마스크)에 칠할 기울어진 그라데이션. 그리는 쪽이 조각을 세로줄로 나눠 꼭짓점마다 색을 물어봐요.</summary>
    public sealed class NoteRamp
    {
        public const int Cols = 8;
        public NoteStyle Note; public float W, H, Fade, P0, P1; public bool Glow; // P0~P1 = 조각의 가로 범위 (0~W가 노트)

        /// <summary>가로 f (0 왼쪽 ~ 1 오른쪽), 키에서 잰 거리 s의 색 (페이드까지).</summary>
        public RGBA At(float f, float s)
        {
            float p = Math.Max(0, Math.Min(W, P0 + (P1 - P0) * f)); s = Math.Max(0, Math.Min(H, s));
            var c = (Glow ? Note.GlowAt(p, s, W, H, Note.BodyAt(p, s, W, H).A) : Note.FillAt(p, s, W, H)).ToStraight();
            return c.WithAlpha(c.A * NoteBaker.Fade(s, H, Fade));
        }
    }

    public static class NoteBaker
    {
        /// <summary>
        /// 페이드 값 두 개를 한 float에 담아요 (위 + 아래 × 1024, 둘 다 0~500).
        /// 시그니처를 그대로 두려고: 예전 코드는 위쪽 값만 넘겨도 그대로 동작해요.
        /// </summary>
        public static float PackFade(float top, float bottom) { return Math.Max(0, top) + (float)Math.Round(Math.Max(0, bottom)) * 1024f; }

        public static float Fade(float s, float h, float fadeTop)
        {
            if (fadeTop < 1024f)
            {
                // 위쪽만 (대부분): 예전처럼 빨리
                if (fadeTop <= 0) return 1f;
                float fl = 1f - Css.Clamp01(s / h);
                return Css.Clamp01(fl / (fadeTop / h));
            }
            float bottom = (float)Math.Floor(fadeTop / 1024f);
            float top = fadeTop - bottom * 1024f;
            float f = 1f;
            float flow = 1f - Css.Clamp01(s / h);
            if (top > 0) f = Math.Min(f, Css.Clamp01(flow / (top / h)));
            if (bottom > 0) f = Math.Min(f, Css.Clamp01((1f - flow) / (bottom / h)));
            return f;
        }

        static bool Slant(Gradient g) { return g != null && Math.Abs(Math.Sin(g.Angle * Math.PI / 180.0)) > 0.05; }

        public static TrackTextures Bake(NoteStyle n, float w, float h, float fadeTop, float scale)
        {
            var t = new TrackTextures { Scale = scale };
            int wp = Math.Max(1, (int)Math.Ceiling(w * scale));
            int hp = Math.Max(1, (int)Math.Ceiling(h * scale));
            float bw = n.BorderWidth;
            bool sideV = bw > 0 && (n.BorderSide == "all" || n.BorderSide == "vertical");
            bool sideH = bw > 0 && (n.BorderSide == "all" || n.BorderSide == "horizontal");

            // 본체
            t.Body = new Canvas(wp, hp);
            for (int py = 0; py < hp; py++)
            {
                float s = h - (py + 0.5f) / scale;
                float fade = Fade(s, h, fadeTop);
                bool flat = n.BodyGradient == null; // 가로로 색이 안 변하면 줄마다 한 번만
                var rowC = flat ? n.FillAt(0, s, w, h) : default(PRGBA);
                for (int px = 0; px < wp; px++)
                {
                    float p = (px + 0.5f) / scale;
                    var c = flat ? rowC : n.FillAt(p, s, w, h);
                    if (sideV)
                    {
                        // 테두리를 먼저 겹친 뒤 페이드를 한 번만 (전엔 페이드가 두 번 곱해져 가장자리만 진했어요)
                        float dEdge = Math.Min(p, w - p); // 가장자리까지 거리
                        float cov = Css.Clamp01((bw - dEdge) * scale + 0.5f);
                        if (cov > 0)
                        {
                            var bc = PRGBA.From(n.BorderColor).Scale(cov); // 페이드 전에 겹쳐요 (CSS처럼 테두리가 본체 위)
                            float k = 1f - bc.A;
                            c = new PRGBA(bc.R + c.R * k, bc.G + c.G * k, bc.B + c.B * k, bc.A + c.A * k);
                        }
                    }
                    t.Body.Set(px, py, c.Scale(fade));
                }
            }

            // 본체 끝 모서리 (먼 끝 기준, 가까운 끝은 뒤집어 씀)
            float r = Math.Min(n.Radius, w / 2f);
            float capH = Math.Max(r, sideH ? bw : 0);
            if (capH > 0)
            {
                t.CapH = capH;
                int cp = Math.Max(1, (int)Math.Ceiling(capH * scale));
                bool horizontalPaint = Slant(n.BodyGradient) && Math.Abs(Math.Cos(n.BodyGradient.Angle * Math.PI / 180.0)) < 0.005;
                t.BodySlant = Slant(n.BodyGradient) && !horizontalPaint;
                // 본체 색이 노트 길이 방향으로 안 바뀌고 불투명하면 테두리까지 한 장에 구워요.
                // (두 장으로 나누면 안쪽 경계에서 텍스처 보간 때문에 반투명한 줄이 생겨 뒤가 비쳐요)
                bool solidBody = n.BodyGradient == null || horizontalPaint;
                bool combined = bw > 0 && solidBody && n.FillAt(w / 2f, h * 0.5f, w, h).A >= 0.999f;
                t.BodyCapColored = horizontalPaint || combined;
                t.BodyCap = new Canvas(wp, cp);
                if (bw > 0 && !combined) t.BorderCap = new Canvas(wp, cp);
                // 캡 로컬: y=0 이 노트 끝, 아래로 갈수록 노트 안쪽. 노트는 아래로 충분히 길다고 봄
                float tall = capH * 4 + 2;
                for (int py = 0; py < cp; py++)
                {
                    float y = (py + 0.5f) / scale;
                    for (int px = 0; px < wp; px++)
                    {
                        float x = (px + 0.5f) / scale;
                        float dOuter = Sdf.RoundRect(x, y, 0, 0, w, tall, r) * scale;
                        float covO = Sdf.Cov(dOuter);
                        if (covO <= 0) continue;
                        PRGBA col = horizontalPaint || combined ? n.FillAt(x, h * 0.5f, w, h) : new PRGBA(1, 1, 1, 1);
                        if ((horizontalPaint || combined) && col.A > 1e-4f) col = col.Scale(1f / col.A); // 알파는 틴트로
                        if (combined)
                        {
                            // 본체를 깔고 그 위에 테두리 (색까지 구워서 틴트는 투명도만)
                            float ix = sideV ? bw : 0, iy = sideH ? bw : 0;
                            float dIn = Sdf.RoundRect(x, y, ix, iy, w - ix * 2, tall, Math.Max(0, r - bw)) * scale;
                            float bnd = Math.Max(0, covO - Sdf.Cov(dIn));
                            t.BodyCap.Over(px, py, col, covO);
                            if (bnd > 0) t.BodyCap.Over(px, py, PRGBA.From(n.BorderColor), bnd);
                            continue;
                        }
                        float band = 0;
                        if (t.BorderCap != null)
                        {
                            float ix = sideV ? bw : 0, iy = sideH ? bw : 0;
                            float dIn = Sdf.RoundRect(x, y, ix, iy, w - ix * 2, tall, Math.Max(0, r - bw)) * scale;
                            band = Math.Max(0, covO - Sdf.Cov(dIn));
                            if (band > 0) t.BorderCap.Over(px, py, new PRGBA(1, 1, 1, 1), band);
                        }
                        // 본체 캡은 테두리에 가려지는 만큼 빼요 (둘 다 페이드되면 겹친 곳만 진해지니까)
                        float inner = covO - band * n.BorderColor.A;
                        if (inner > 0) t.BodyCap.Over(px, py, col, inner);
                    }
                }
            }

            // 빛 번짐
            if (n.Glow && n.GlowSize > 0)
            {
                float g = n.GlowSize;
                t.GlowSize = g; t.GlowSlant = Slant(n.GlowGradient) || Slant(n.BodyGradient);
                int gw = Math.Max(1, (int)Math.Ceiling((w + 2 * g) * scale));
                t.Glow = new Canvas(gw, hp);
                for (int py = 0; py < hp; py++)
                {
                    float s = h - (py + 0.5f) / scale;
                    float fade = Fade(s, h, fadeTop);
                    for (int px = 0; px < gw; px++)
                    {
                        float p = (px + 0.5f) / scale - g;
                        float outside = Math.Max(0, Math.Max(-p, p - w));
                        float fall = Css.Clamp01(1f - outside / g);
                        fall *= fall;
                        if (fall <= 0) continue;
                        float pc = Math.Max(0, Math.Min(w, p));
                        float bodyA = n.BodyAt(pc, s, w, h).A;
                        var c = n.GlowAt(pc, s, w, h, bodyA);
                        t.Glow.Set(px, py, c.Scale(fall * fade));
                    }
                }
                int gc = Math.Max(1, (int)Math.Ceiling(g * scale));
                t.GlowCap = new Canvas(gw, gc);
                for (int py = 0; py < gc; py++)
                {
                    // py=0 이 가장 바깥(끝에서 g 떨어진 곳), 마지막 줄이 노트 끝
                    float dy = g - (py + 0.5f) / scale;
                    for (int px = 0; px < gw; px++)
                    {
                        float p = (px + 0.5f) / scale - g;
                        float qx = Math.Abs(p - w / 2f) - (w / 2f - r);
                        float qy = dy + r;
                        float ox = Math.Max(qx, 0), oy = Math.Max(qy, 0);
                        float dist = (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0) - r;
                        float fall = Css.Clamp01(1f - Math.Max(0, dist) / g);
                        fall *= fall;
                        if (fall > 0) t.GlowCap.Set(px, py, new PRGBA(fall, fall, fall, fall));
                    }
                }
            }
            return t;
        }

        /// <summary>캡 틴트용: 트랙 가운데 열에서 s 위치의 본체 색 (straight, 페이드 포함).</summary>
        public static RGBA BodyTint(NoteStyle n, float s, float w, float h, float fadeTop, bool coloredCap)
        {
            s = Math.Max(0, Math.Min(h, s));
            float fade = Fade(s, h, fadeTop);
            if (coloredCap)
            {
                // 색은 캡에 구워져 있고, 알파만 (가운데 열 기준)
                float a = n.FillAt(w / 2f, s, w, h).A;
                return new RGBA(1, 1, 1, a * fade);
            }
            var c = n.FillAt(w / 2f, s, w, h).ToStraight();
            return c.WithAlpha(c.A * fade);
        }

        public static RGBA BorderTint(NoteStyle n, float s, float h, float fadeTop)
        {
            s = Math.Max(0, Math.Min(h, s));
            return n.BorderColor.WithAlpha(n.BorderColor.A * Fade(s, h, fadeTop));
        }

        public static RGBA GlowTint(NoteStyle n, float s, float w, float h, float fadeTop)
        {
            s = Math.Max(0, Math.Min(h, s));
            float fade = Fade(s, h, fadeTop);
            float bodyA = n.BodyAt(w / 2f, s, w, h).A;
            var c = n.GlowAt(w / 2f, s, w, h, bodyA).ToStraight();
            return c.WithAlpha(c.A * fade);
        }
    }
}
