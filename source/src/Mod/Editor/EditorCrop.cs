// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 캠: Alt를 누르고 손잡이를 끌면 늘어나는 대신 잘려요.
    /// 영상 크기는 그대로 두고, 움직인 변만큼 cropLeft/Right/Top/Bottom을 바꿔요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        bool cropping;
        Vector4 cropNow; // 왼, 오, 위, 아래 (비율 0~1)

        /// <summary>캠을 그냥 끌면: 비율을 지키며 크기만 (늘어나지 않게). 반대쪽 모서리·변 가운데가 기준.</summary>
        void KeepAspect(ref float l, ref float r, ref float t, ref float b)
        {
            if (d0w <= 0 || d0h <= 0) return;
            float ratio = d0w / d0h;
            bool corner = handle == 0 || handle == 2 || handle == 4 || handle == 6;
            bool horiz = handle == 3 || handle == 7;
            float w = r - l, h = b - t;
            if (corner)
            {
                float k = Mathf.Max(w / d0w, h / d0h);
                float nw = Mathf.Round(d0w * k), nh = Mathf.Round(nw / ratio);
                if (handle == 0 || handle == 6) l = r - nw; else r = l + nw;
                if (handle == 0 || handle == 2) t = b - nh; else b = t + nh;
            }
            else if (horiz)
            {
                float nh = Mathf.Round(w / ratio), cy = (t + b) / 2; // 위아래는 가운데 기준
                t = cy - nh / 2; b = cy + nh / 2;
            }
            else
            {
                float nw = Mathf.Round(h * ratio), cx = (l + r) / 2;
                l = cx - nw / 2; r = cx + nw / 2;
            }
        }

        void CropFromEdges(ref float l, ref float r, ref float t, ref float b)
        {
            var el = El();
            if (el == null) { cropping = false; return; }
            bool fx = J.Bool(el, "flipX", false), fy = J.Bool(el, "flipY", false);
            // 반전돼 있으면 화면의 왼쪽 = 영상의 오른쪽
            float cL = J.Num(el, fx ? "cropRight" : "cropLeft", 0) / 100f, cR = J.Num(el, fx ? "cropLeft" : "cropRight", 0) / 100f;
            float cT = J.Num(el, fy ? "cropBottom" : "cropTop", 0) / 100f, cB = J.Num(el, fy ? "cropTop" : "cropBottom", 0) / 100f;
            // 영상 전체를 그렸을 때의 크기 (요소 px). 그릴 때 비율을 지키며 꽉 채우니(cover) 같은 배율로 계산해요
            float fullW = d0w / Mathf.Max(0.05f, 1 - cL - cR), fullH = d0h / Mathf.Max(0.05f, 1 - cT - cB);
            var vt = CamManager.Get(new CamRef { Device = J.Str(el, "device", "") ?? "" }, false);
            if (vt != null && vt.width > 16)
            {
                float sc = Mathf.Max(d0w / (vt.width * Mathf.Max(0.05f, 1 - cL - cR)), d0h / (vt.height * Mathf.Max(0.05f, 1 - cT - cB)));
                fullW = vt.width * sc; fullH = vt.height * sc;
            }
            float nL = cL + l / fullW, nR = cR - (r - d0w) / fullW;
            float nT = cT + t / fullH, nB = cB - (b - d0h) / fullH;
            // 0 아래·남는 영상 5% 미만은 안 돼요 → 그만큼 변 위치도 되돌려요
            nL = Mathf.Max(0, nL); nR = Mathf.Max(0, nR); nT = Mathf.Max(0, nT); nB = Mathf.Max(0, nB);
            if (nL + nR > 0.95f) { if (l != 0) nL = 0.95f - nR; else nR = 0.95f - nL; }
            if (nT + nB > 0.95f) { if (t != 0) nT = 0.95f - nB; else nB = 0.95f - nT; }
            l = (nL - cL) * fullW; r = d0w - (nR - cR) * fullW;
            t = (nT - cT) * fullH; b = d0h - (nB - cB) * fullH;
            cropNow = new Vector4(fx ? nR : nL, fx ? nL : nR, fy ? nB : nT, fy ? nT : nB); // 저장은 영상 기준
        }
    }
}
