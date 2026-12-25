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
    /// 모서리 바깥쪽에 마우스를 대고 끌면 회전. 0·90·180·270°에 살짝 붙고, Shift면 15°씩.
    /// </summary>
    public sealed partial class EditorWindow
    {
        float rot0, rotNow, rotAng0;
        Vector2 rotCenter;   // 화면 좌표

        /// <summary>하나만 고른 요소의 모서리 바깥 가까이 (손잡이는 아님).</summary>
        bool HitRotateZone(Vector2 m)
        {
            if (selKind < 0 || Multi || GradOverlayActive || PrimaryLocked) return false;
            float x, y, w, h, rot;
            if (!SelBox(out x, out y, out w, out h, out rot)) return false;
            var c = new Vector2(canvasRect.x + (x + w / 2 - viewX) * Z, canvasRect.y + (y + h / 2 - viewY) * Z);
            var local = Rot(m - c, -rot);
            float hw = w * Z / 2, hh = h * Z / 2;
            if (Mathf.Abs(local.x) <= hw && Mathf.Abs(local.y) <= hh) return false; // 안쪽은 옮기기
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    float d = (local - new Vector2(sx * hw, sy * hh)).magnitude;
                    if (d >= 4 * K && d <= 13 * K) return true; // 모서리 바로 바깥만
                }
            return false;
        }

        void StartRotate(Vector2 m)
        {
            float x, y, w, h, rot;
            SelBox(out x, out y, out w, out h, out rot);
            rotCenter = new Vector2(canvasRect.x + (x + w / 2 - viewX) * Z, canvasRect.y + (y + h / 2 - viewY) * Z);
            rot0 = rotNow = rot;
            rotAng0 = Mathf.Atan2(m.y - rotCenter.y, m.x - rotCenter.x) * Mathf.Rad2Deg;
            drag = DragMode.Rotate;
        }

        static float NormDeg(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            if (a <= -180f) a += 360f;
            return a;
        }

        void RotateDrag(Vector2 m, bool shift)
        {
            float ang = Mathf.Atan2(m.y - rotCenter.y, m.x - rotCenter.x) * Mathf.Rad2Deg;
            float r = NormDeg(rot0 + (ang - rotAng0));
            if (shift) r = Mathf.Round(r / 15f) * 15f;
            else
            {
                float q = Mathf.Round(r / 90f) * 90f;
                if (Mathf.Abs(r - q) < 3f) r = q;
                else r = Mathf.Round(r * 10f) / 10f;
            }
            rotNow = NormDeg(r);
            // 장면에 바로 돌려 그리기 (놓을 때 저장)
            var sc = Sc;
            foreach (var el in elems)
            {
                if (el.Kind != selKind || el.Index != selIndex) continue;
                sc.OffKind = selKind; sc.OffIndex = selIndex; sc.OffMany = null; sc.Stretch = false; sc.OffX = 0; sc.OffY = 0;
                sc.OffCX = el.X + el.W / 2; sc.OffCY = el.Y + el.H / 2;
                sc.OffRot = rotNow - rot0;
                break;
            }
        }

        void EndRotate()
        {
            var sc = Sc;
            var el = El();
            if (el != null && dragMoved && Mathf.Abs(rotNow - rot0) > 0.001f)
            {
                el["rotation"] = (double)Mathf.Round(rotNow * 10f) / 10.0;
                offsetUntilVersion = ov.SceneVersion + 1;
                Changed(false);
            }
            else { sc.OffKind = -1; sc.OffRot = 0; }
        }

        /// <summary>회전 가능한 곳이면 마우스 옆에 표시, 돌리는 중엔 각도.</summary>
        void DrawRotateHint(Event e)
        {
            var m = e.mousePosition; // 캔버스 클립 안 좌표
            var screen = m + canvasRect.position;
            bool show = drag == DragMode.Rotate || (drag == DragMode.None && pop == Pop.None && !Ui.Blocked && HitRotateZone(screen) && HitHandle(screen) < 0);
            if (!show) return;
            var ic = new Rect(m.x + 10 * K, m.y + 8 * K, 18 * K, 18 * K);
            Ui.Box(ic, Ui.Hex("#1d1d1f"), 9, Ui.Accent, 1.2f);
            Ui.IconAt(new Rect(ic.x + 3 * K, ic.y + 3 * K, 12 * K, 12 * K), "rotate", Color.white);
            if (drag == DragMode.Rotate)
            {
                string t = (Mathf.Round(rotNow * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "°";
                float bw = Ui.TextWidth(t, 11, true) * K + 12 * K;
                var br = new Rect(ic.xMax + 4 * K, ic.y, bw, 18 * K);
                Ui.Box(br, Ui.Accent, 6);
                Ui.Text(br, t, 11, Color.white, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
