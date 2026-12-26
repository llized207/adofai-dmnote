// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>편집 화면 아이콘. 24×24 설계 단위의 도형을 흰색으로 그려요 (색은 그릴 때 입혀요).</summary>
    public static class Icons
    {
        delegate bool Shape(float x, float y);

        static bool Seg(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float dx = bx - ax, dy = by - ay;
            float t = ((px - ax) * dx + (py - ay) * dy) / Math.Max(1e-6f, dx * dx + dy * dy);
            t = Math.Max(0, Math.Min(1, t));
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return qx * qx + qy * qy <= r * r;
        }

        static bool Disc(float px, float py, float cx, float cy, float r) { float dx = px - cx, dy = py - cy; return dx * dx + dy * dy <= r * r; }
        static bool Ring(float px, float py, float cx, float cy, float r, float w) { float d = (float)Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)); return Math.Abs(d - r) <= w / 2; }
        static bool RR(float px, float py, float x, float y, float w, float h, float r) { return Sdf.RoundRect(px, py, x, y, w, h, r) <= 0; }
        static bool RRLine(float px, float py, float x, float y, float w, float h, float r, float lw)
        {
            float d = Sdf.RoundRect(px, py, x, y, w, h, r);
            return d <= lw / 2 && d >= -lw / 2;
        }

        static bool Poly(float px, float py, params float[] pts)
        {
            bool inside = false;
            int n = pts.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = pts[i * 2], yi = pts[i * 2 + 1], xj = pts[j * 2], yj = pts[j * 2 + 1];
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        const float W = 2f; // 기본 선 두께 (반지름 1)

        static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>
        {
            // 요소 종류 (추가 메뉴·레이어 목록)
            { "el-key", (x, y) =>
                RRLine(x, y, 3, 3, 18, 18, 4, W) || Seg(x, y, 8.4f, 16.6f, 12, 7.4f, 0.95f) || Seg(x, y, 15.6f, 16.6f, 12, 7.4f, 0.95f) || Seg(x, y, 9.8f, 13.6f, 14.2f, 13.6f, 0.85f) },
            { "el-kps", (x, y) =>
                Ring(x, y, 12, 14, 9, W) && y < 18.2f || Seg(x, y, 12, 14, 16.2f, 9, 1.1f) || Disc(x, y, 12, 14, 2.1f) },
            { "el-graph", (x, y) =>
                Seg(x, y, 3.5f, 3.5f, 3.5f, 20.5f, 1) || Seg(x, y, 3.5f, 20.5f, 21, 20.5f, 1) ||
                Seg(x, y, 7, 15.5f, 11, 10, 1.1f) || Seg(x, y, 11, 10, 14.5f, 13, 1.1f) || Seg(x, y, 14.5f, 13, 20, 5, 1.1f) },
            { "el-knob", (x, y) =>
                Ring(x, y, 12, 12.8f, 6, W) || Seg(x, y, 12, 12.8f, 14.8f, 9.4f, 1) ||
                Disc(x, y, 4.3f, 18.8f, 1.2f) || Disc(x, y, 2.4f, 12.4f, 1.2f) || Disc(x, y, 5, 6, 1.2f) || Disc(x, y, 12, 2.8f, 1.2f) || Disc(x, y, 19, 6, 1.2f) || Disc(x, y, 21.6f, 12.4f, 1.2f) || Disc(x, y, 19.7f, 18.8f, 1.2f) },
            { "el-cursor", (x, y) =>
                Poly(x, y, 5, 2.5f, 5, 19, 9.3f, 15, 12.2f, 21.6f, 15.2f, 20.3f, 12.4f, 13.9f, 18.2f, 13.6f) },
            { "el-cam", (x, y) =>
                Ring(x, y, 12, 9.8f, 7.3f, W) || Ring(x, y, 12, 9.8f, 2.9f, 1.8f) || Seg(x, y, 12, 17, 12, 20, 1) || Seg(x, y, 7, 20.8f, 17, 20.8f, 1) },
            { "el-video", (x, y) =>
                RRLine(x, y, 2.5f, 4.5f, 19, 15, 3, W) || Poly(x, y, 9.6f, 8, 16, 12, 9.6f, 16) },
            { "el-monitor", (x, y) =>
                RRLine(x, y, 2.5f, 3.5f, 19, 13, 2.2f, W) || Seg(x, y, 12, 16.5f, 12, 20.5f, 1) || Seg(x, y, 7.5f, 20.5f, 16.5f, 20.5f, 1) },
            { "el-puppet", (x, y) =>
                Ring(x, y, 12, 13.4f, 8.2f, W) && !(y < 8.4f && x > 6.2f && x < 9.4f) || Poly(x, y, 3.6f, 1.8f, 11.2f, 5.2f, 4.2f, 11.4f) && !Poly(x, y, 5.6f, 5, 8.6f, 6.4f, 5.9f, 8.8f) || Poly(x, y, 20.4f, 1.8f, 12.8f, 5.2f, 19.8f, 11.4f) && !Poly(x, y, 18.4f, 5, 15.4f, 6.4f, 18.1f, 8.8f) ||
                Disc(x, y, 8.9f, 13, 1.35f) || Disc(x, y, 15.1f, 13, 1.35f) || Seg(x, y, 10, 17, 12, 16.3f, 0.7f) || Seg(x, y, 14, 17, 12, 16.3f, 0.7f) },
            // 그림판 도구
            { "addimage", (x, y) =>
                RRLine(x, y, 3, 6.5f, 15, 13.5f, 2.2f, W) && !RR(x, y, 13, 1, 11, 10.5f, 0) || Disc(x, y, 7.6f, 11, 1.6f) || Poly(x, y, 4.5f, 18.5f, 9, 13.2f, 11.5f, 16, 13.4f, 14, 16.6f, 18.5f) ||
                Seg(x, y, 18.5f, 2.5f, 18.5f, 9.5f, 1) || Seg(x, y, 15, 6, 22, 6, 1) },
            { "backdrop", (x, y) =>
                RR(x, y, 3, 3, 14, 14, 2) && !RR(x, y, 7.6f, 7.6f, 14, 14, 2.2f) || RRLine(x, y, 9.8f, 9.8f, 11, 11, 1.6f, W) },
            { "scratch", (x, y) =>
                Seg(x, y, 3.5f, 13, 8, 4.5f, 1.25f) || Seg(x, y, 8, 4.5f, 8.5f, 17, 1.25f) || Seg(x, y, 8.5f, 17, 14.5f, 6, 1.25f) ||
                Seg(x, y, 14.5f, 6, 14.5f, 19.5f, 1.25f) || Seg(x, y, 14.5f, 19.5f, 20.5f, 9.5f, 1.25f) },
            { "bucket", (x, y) =>
                Seg(x, y, 10, 4, 18.5f, 12.5f, 1) || Seg(x, y, 18.5f, 12.5f, 10.5f, 20.5f, 1) || Seg(x, y, 10.5f, 20.5f, 2.5f, 12.5f, 1) || Seg(x, y, 2.5f, 12.5f, 10, 5, 1) ||
                Seg(x, y, 7, 2, 11.5f, 6.5f, 1) || Poly(x, y, 2.5f, 12.5f, 18.5f, 12.5f, 10.5f, 20.5f) ||
                Disc(x, y, 20.5f, 19, 2.1f) || Poly(x, y, 20.5f, 13.8f, 22.4f, 18.2f, 18.6f, 18.2f) },
            { "pixel", (x, y) =>
                RR(x, y, 15.5f, 3, 5.5f, 5.5f, 0.4f) || RR(x, y, 9.5f, 9, 5.5f, 5.5f, 0.4f) || RR(x, y, 3.5f, 15, 5.5f, 5.5f, 0.4f) ||
                RR(x, y, 9.5f, 3, 5.5f, 5.5f, 0.4f) && !RR(x, y, 11, 4.5f, 2.5f, 2.5f, 0) || RR(x, y, 15.5f, 9, 5.5f, 5.5f, 0.4f) && !RR(x, y, 17, 10.5f, 2.5f, 2.5f, 0) },
            { "restore", (x, y) =>
                Ring(x, y, 12.5f, 12.5f, 7.5f, 2) && !(x < 12 && y < 12.5f && y > x - 0.5f) || Poly(x, y, 3.2f, 4.2f, 3.2f, 12, 11, 12) || Disc(x, y, 12.5f, 12.5f, 2.2f) },
            { "shapes", (x, y) =>
                RRLine(x, y, 3.5f, 3.5f, 11.5f, 11.5f, 1.5f, W) && !Disc(x, y, 15.2f, 15.2f, 6.9f) || Ring(x, y, 15.2f, 15.2f, 5.3f, W) },
            { "text", (x, y) =>
                RR(x, y, 4, 4, 16, 2.6f, 0.4f) || RR(x, y, 10.7f, 4, 2.6f, 16, 0.4f) || RR(x, y, 4, 4, 2.2f, 5, 0.4f) || RR(x, y, 17.8f, 4, 2.2f, 5, 0.4f) || RR(x, y, 8, 18, 8, 2.2f, 0.4f) },
            { "blur", (x, y) =>
                (Disc(x, y, 12, 14.5f, 6.8f) || Poly(x, y, 12, 1.8f, 17.9f, 11.2f, 6.1f, 11.2f)) && !(Ring(x, y, 12, 14.5f, 4.2f, 1.7f) && x < 11.6f && y > 14) },
            { "mosaic", (x, y) =>
                x >= 3 && x < 21 && y >= 3 && y < 21 && (((int)((x - 3) / 4.5f) + (int)((y - 3) / 4.5f)) & 1) == 0 },
            { "wand", (x, y) =>
                Seg(x, y, 3.8f, 20.2f, 13, 11, 1.5f) ||
                Poly(x, y, 16.5f, 2, 17.8f, 6.2f, 22, 7.5f, 17.8f, 8.8f, 16.5f, 13, 15.2f, 8.8f, 11, 7.5f, 15.2f, 6.2f) ||
                Poly(x, y, 7, 3, 7.8f, 5.2f, 10, 6, 7.8f, 6.8f, 7, 9, 6.2f, 6.8f, 4, 6, 6.2f, 5.2f) || Poly(x, y, 19, 15, 19.8f, 17.2f, 22, 18, 19.8f, 18.8f, 19, 21, 18.2f, 18.8f, 16, 18, 18.2f, 17.2f) },
            { "scissors", (x, y) =>
                Ring(x, y, 6.2f, 17.8f, 2.9f, W) || Ring(x, y, 17.8f, 17.8f, 2.9f, W) || Seg(x, y, 7.8f, 15.4f, 16.5f, 3, 1.1f) || Seg(x, y, 16.2f, 15.4f, 7.5f, 3, 1.1f) },
            { "select", (x, y) =>
                RRLine(x, y, 3.5f, 3.5f, 17, 17, 1.5f, W) && !(Math.Abs(x - 8.6f) < 1.2f || Math.Abs(x - 15.4f) < 1.2f || Math.Abs(y - 8.6f) < 1.2f || Math.Abs(y - 15.4f) < 1.2f) },
            { "move", (x, y) =>
                Seg(x, y, 12, 3, 12, 21, 1) || Seg(x, y, 3, 12, 21, 12, 1) ||
                Poly(x, y, 12, 1.5f, 8.5f, 5.5f, 15.5f, 5.5f) || Poly(x, y, 12, 22.5f, 8.5f, 18.5f, 15.5f, 18.5f) ||
                Poly(x, y, 1.5f, 12, 5.5f, 8.5f, 5.5f, 15.5f) || Poly(x, y, 22.5f, 12, 18.5f, 8.5f, 18.5f, 15.5f) },
            { "eraser", (x, y) =>
                Poly(x, y, 13, 3.5f, 21, 11.5f, 12.5f, 20, 4.5f, 12) && !Poly(x, y, 9.2f, 16.7f, 12.5f, 20, 15.8f, 16.7f, 12.5f, 13.4f)
                || Seg(x, y, 12.5f, 20.5f, 21, 20.5f, 1) || (Poly(x, y, 4.5f, 12, 12.5f, 20, 9, 20.5f, 3, 14.5f)) },
            { "layers", (x, y) =>
                Poly(x, y, 12, 3, 21.5f, 8, 12, 13, 2.5f, 8) ||
                (Seg(x, y, 2.5f, 12, 12, 17, 1) || Seg(x, y, 12, 17, 21.5f, 12, 1)) ||
                (Seg(x, y, 2.5f, 16, 12, 21, 1) || Seg(x, y, 12, 21, 21.5f, 16, 1)) },
            { "palette", (x, y) =>
                Disc(x, y, 12, 12, 9.5f) && !Disc(x, y, 8, 9, 1.6f) && !Disc(x, y, 12.5f, 6.8f, 1.6f) && !Disc(x, y, 16.5f, 9.5f, 1.6f)
                && !Disc(x, y, 15.5f, 17, 2.6f) },
            { "brush", (x, y) =>
                Seg(x, y, 20.5f, 3.5f, 11.5f, 12.5f, 1.3f) || Poly(x, y, 10, 11, 13, 14, 9, 20.5f, 3.5f, 21) },
            { "sliders", (x, y) =>
                Seg(x, y, 6, 3, 6, 21, 1) || Seg(x, y, 12, 3, 12, 21, 1) || Seg(x, y, 18, 3, 18, 21, 1) ||
                RR(x, y, 3, 13, 6, 3.5f, 1) || RR(x, y, 9, 6, 6, 3.5f, 1) || RR(x, y, 15, 15, 6, 3.5f, 1) },
            { "folder", (x, y) =>
                RR(x, y, 2.5f, 7, 19, 13, 2) || RR(x, y, 2.5f, 4.5f, 8.5f, 5, 1.6f) },
            { "chevron", (x, y) => Seg(x, y, 7, 10, 12, 15, 1) || Seg(x, y, 12, 15, 17, 10, 1) },
            { "eye", (x, y) =>
                (Ring(x, y, 12, 21, 13.5f, W) && y < 13.5f) || (Ring(x, y, 12, 3, 13.5f, W) && y > 10.5f) || Disc(x, y, 12, 12, 3.6f) },
            { "lock", (x, y) =>
                RR(x, y, 4.5f, 11, 15, 10, 2.5f) || (Ring(x, y, 12, 8.5f, 4.2f, W) && y <= 8.5f) || Seg(x, y, 7.8f, 8.5f, 7.8f, 12, W / 2) || Seg(x, y, 16.2f, 8.5f, 16.2f, 12, W / 2) },
            { "unlock", (x, y) =>
                RRLine(x, y, 4.5f, 11, 15, 10, 2.5f, W) || (Ring(x, y, 12, 7, 4.2f, W) && y <= 7) || Seg(x, y, 7.8f, 7, 7.8f, 12, W / 2) },
            { "gear", (x, y) =>
                {
                    float dx = x - 12, dy = y - 12, d = (float)Math.Sqrt(dx * dx + dy * dy);
                    double a = Math.Atan2(dy, dx);
                    float tooth = (float)(Math.Cos(a * 8) > 0.2 ? 1 : 0);
                    return d <= 7 + tooth * 2.6f && d >= 3.2f;
                } },
            { "grid", (x, y) => RR(x, y, 3, 3, 8, 8, 2) || RR(x, y, 13, 3, 8, 8, 2) || RR(x, y, 3, 13, 8, 8, 2) || RR(x, y, 13, 13, 8, 8, 2) },
            { "pencil", (x, y) =>
                Poly(x, y, 16, 4, 20, 8, 9, 19, 5, 15) && !Poly(x, y, 14.3f, 5.7f, 18.3f, 9.7f, 17.3f, 10.7f, 13.3f, 6.7f) || Poly(x, y, 4.2f, 16.3f, 7.7f, 19.8f, 3.5f, 20.5f) },
            { "panel", (x, y) => RRLine(x, y, 3, 4, 18, 16, 3, W) || (x >= 13 && x <= 21 && RR(x, y, 3, 4, 18, 16, 3)) },
            { "fit", (x, y) =>
                Seg(x, y, 4, 4, 9, 4, 1) || Seg(x, y, 4, 4, 4, 9, 1) || Seg(x, y, 20, 4, 15, 4, 1) || Seg(x, y, 20, 4, 20, 9, 1) ||
                Seg(x, y, 4, 20, 9, 20, 1) || Seg(x, y, 4, 20, 4, 15, 1) || Seg(x, y, 20, 20, 15, 20, 1) || Seg(x, y, 20, 20, 20, 15, 1) },
            { "plus", (x, y) => Seg(x, y, 12, 5, 12, 19, 1) || Seg(x, y, 5, 12, 19, 12, 1) },
            { "cam", (x, y) => RRLine(x, y, 2.5f, 6.5f, 14, 11, 2.5f, W) || Poly(x, y, 16.5f, 10.5f, 21.5f, 7.5f, 21.5f, 16.5f, 16.5f, 13.5f) },
            { "keycap", (x, y) => RRLine(x, y, 4, 4, 16, 16, 4, W) || Disc(x, y, 12, 12, 2.6f) },
            { "stat", (x, y) => RR(x, y, 4.5f, 12, 3.5f, 8, 1) || RR(x, y, 10.25f, 6, 3.5f, 14, 1) || RR(x, y, 16, 9, 3.5f, 11, 1) },
            { "rotate", (x, y) =>
                (Ring(x, y, 12, 12, 7.5f, W) && !(x > 12 && y < 12)) || Poly(x, y, 12, 1.5f, 17.5f, 4.5f, 12, 8.5f) },
            { "pipette", (x, y) =>
                Seg(x, y, 16.5f, 4.5f, 19.5f, 7.5f, 2.6f) || Seg(x, y, 13, 8, 16, 11, 1.1f) ||
                Seg(x, y, 14.5f, 9.5f, 6, 18, 1.1f) || Seg(x, y, 6, 18, 4, 20, 1) },
            { "minus", (x, y) => Seg(x, y, 5, 12, 19, 12, 1) },
            { "close", (x, y) => Seg(x, y, 6, 6, 18, 18, 1) || Seg(x, y, 18, 6, 6, 18, 1) },
            { "link", (x, y) =>
                RRLine(x, y, 2.5f, 8.5f, 10, 7, 3.5f, W) || RRLine(x, y, 11.5f, 8.5f, 10, 7, 3.5f, W) || Seg(x, y, 8, 12, 16, 12, 1) },
            { "square", (x, y) => RRLine(x, y, 5, 5, 14, 14, 2, W) },
            { "angle", (x, y) => Seg(x, y, 5, 19, 19, 19, 1) || Seg(x, y, 5, 19, 5, 5, 1) || (Ring(x, y, 5, 19, 7, 1.6f) && x > 5 && y < 19) },
            { "dot", (x, y) => Disc(x, y, 12, 12, 4) },
            { "al-l", (x, y) => Seg(x, y, 4, 3, 4, 21, 1) || RR(x, y, 7, 6, 13, 4.5f, 1.2f) || RR(x, y, 7, 13.5f, 8, 4.5f, 1.2f) },
            { "al-ch", (x, y) => Seg(x, y, 12, 3, 12, 21, 1) || RR(x, y, 5, 6, 14, 4.5f, 1.2f) || RR(x, y, 7.5f, 13.5f, 9, 4.5f, 1.2f) },
            { "al-r", (x, y) => Seg(x, y, 20, 3, 20, 21, 1) || RR(x, y, 4, 6, 13, 4.5f, 1.2f) || RR(x, y, 9, 13.5f, 8, 4.5f, 1.2f) },
            { "al-t", (x, y) => Seg(x, y, 3, 4, 21, 4, 1) || RR(x, y, 6, 7, 4.5f, 13, 1.2f) || RR(x, y, 13.5f, 7, 4.5f, 8, 1.2f) },
            { "al-cv", (x, y) => Seg(x, y, 3, 12, 21, 12, 1) || RR(x, y, 6, 5, 4.5f, 14, 1.2f) || RR(x, y, 13.5f, 7.5f, 4.5f, 9, 1.2f) },
            { "al-b", (x, y) => Seg(x, y, 3, 20, 21, 20, 1) || RR(x, y, 6, 4, 4.5f, 13, 1.2f) || RR(x, y, 13.5f, 9, 4.5f, 8, 1.2f) },
            { "dist-h", (x, y) => Seg(x, y, 5, 7, 5, 17, 1) || Seg(x, y, 12, 7, 12, 17, 1) || Seg(x, y, 19, 7, 19, 17, 1) },
            { "dist-v", (x, y) => Seg(x, y, 7, 5, 17, 5, 1) || Seg(x, y, 7, 12, 17, 12, 1) || Seg(x, y, 7, 19, 17, 19, 1) },
            { "back", (x, y) => Seg(x, y, 15, 5, 8, 12, 1.1f) || Seg(x, y, 8, 12, 15, 19, 1.1f) },
            { "search", (x, y) => Ring(x, y, 10.5f, 10.5f, 6.5f, W) || Seg(x, y, 15.5f, 15.5f, 20.5f, 20.5f, 1.1f) },
            { "more", (x, y) => Disc(x, y, 12, 5.5f, 1.8f) || Disc(x, y, 12, 12, 1.8f) || Disc(x, y, 12, 18.5f, 1.8f) },
            { "scale", (x, y) =>
                Seg(x, y, 5, 19, 19, 5, 1) || Seg(x, y, 13, 5, 19, 5, 1) || Seg(x, y, 19, 5, 19, 11, 1) ||
                Seg(x, y, 5, 19, 11, 19, 1) || Seg(x, y, 5, 19, 5, 13, 1) },
            { "image", (x, y) => RRLine(x, y, 3.5f, 4.5f, 17, 15, 2.5f, W) || Disc(x, y, 9, 9.5f, 1.8f) || Poly(x, y, 5, 18, 10, 12.5f, 13, 15.5f, 15.5f, 13, 19.5f, 18) },
        };

        /// <summary>아이콘 하나를 size×size 캔버스로 (4×4 표본 안티앨리어싱).</summary>
        public static Canvas Render(string name, int size)
        {
            var cv = new Canvas(size, size);
            Shape sh;
            if (!Shapes.TryGetValue(name, out sh)) return cv;
            float k = 24f / size;
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                            if (sh((px + (sx + 0.5f) / 4f) * k, (py + (sy + 0.5f) / 4f) * k)) hit++;
                    if (hit > 0) { float a = hit / 16f; cv.Set(px, py, new PRGBA(a, a, a, a)); }
                }
            return cv;
        }

        public static IEnumerable<string> Names { get { return Shapes.Keys; } }
    }
}
