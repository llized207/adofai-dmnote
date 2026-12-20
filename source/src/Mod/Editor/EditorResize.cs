// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>편집 창 네 모서리를 끌어 크기 바꾸기 (늘리기·줄이기). 크기는 설정에 저장돼요.</summary>
    public sealed partial class EditorWindow
    {
        bool sizeInit;
        const float MinW = 640, MinH = 400; // 이보다 작으면 패널·도구 막대가 겹쳐요
        int resizing = -1;            // 0 왼위, 1 오위, 2 오아래, 3 왼아래
        Vector2 resizeStart, resizeOff0;
        float resizeW0, resizeH0;

        Rect CornerRect(int i)
        {
            float s = 14 * K;
            float x = (i == 1 || i == 2) ? wx + WW * K - s : wx;
            float y = (i == 2 || i == 3) ? wy + WH * K - s : wy;
            return new Rect(x, y, s, s);
        }

        int HitCorner(Vector2 m)
        {
            for (int i = 0; i < 4; i++)
            {
                // 위쪽 두 모서리는 제목 줄 버튼과 겹치지 않게 아주 끝만
                var r = CornerRect(i);
                if (i < 2) r = new Rect(i == 1 ? r.xMax - 7 * K : r.x, r.y, 7 * K, 7 * K);
                if (r.Contains(m)) return i;
            }
            return -1;
        }

        bool ResizeInput(Event e)
        {
            var m = e.mousePosition;
            if (resizing < 0)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && pop == Pop.None)
                {
                    int c = HitCorner(m);
                    if (c >= 0)
                    {
                        resizing = c; resizeStart = m; resizeW0 = WW; resizeH0 = WH; resizeOff0 = new Vector2(winOffX, winOffY);
                        e.Use();
                        return true;
                    }
                }
                return false;
            }
            if (e.type == EventType.MouseDrag)
            {
                bool right = resizing == 1 || resizing == 2, bottom = resizing == 2 || resizing == 3;
                float dw = (m.x - resizeStart.x) / K * (right ? 1 : -1);
                float dh = (m.y - resizeStart.y) / K * (bottom ? 1 : -1);
                float nw = Mathf.Clamp(resizeW0 + dw, MinW, Mathf.Max(MinW, Screen.width / K));
                float nh = Mathf.Clamp(resizeH0 + dh, MinH, Mathf.Max(MinH, Screen.height / K));
                float aw = nw - resizeW0, ah = nh - resizeH0;
                // 반대쪽 모서리가 제자리에 있게 (창 위치는 화면 가운데 기준 + 이동량)
                winOffX = resizeOff0.x + (right ? aw : -aw) * K / 2f;
                winOffY = resizeOff0.y + (bottom ? ah : -ah) * K / 2f;
                WW = nw; WH = nh;
                e.Use();
                return true;
            }
            if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                resizing = -1;
                settings.EditorW = WW; settings.EditorH = WH;
                Main.SaveSettings();
                if (e.type == EventType.MouseUp) e.Use();
                return true;
            }
            return false;
        }

        void DrawResizeGrip()
        {
            if (Event.current.type != EventType.Repaint) return;
            // 오른쪽 아래: 대각선 점 세 줄
            var r = CornerRect(2);
            bool hot = resizing >= 0 || HitCorner(Event.current.mousePosition) >= 0;
            var c = hot ? Ui.Accent : new Color(1, 1, 1, 0.22f);
            float d = 1.6f * K;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j <= i; j++)
                {
                    float x = r.xMax - 4 * K - j * 3.5f * K, y = r.yMax - 4 * K - (i - j) * 3.5f * K;
                    Ui.Box(new Rect(x - d / 2, y - d / 2, d, d), c, d / 2);
                }
            if (resizing >= 0)
            {
                string t = Mathf.RoundToInt(WW) + " × " + Mathf.RoundToInt(WH);
                var br = new Rect(wx + WW * K / 2 - 50 * K, wy + WH * K / 2 - 12 * K, 100 * K, 24 * K);
                Ui.Box(br, Ui.Hex("#1d1d1f"), 6, Ui.Hex("#2e2e31"), 1);
                Ui.Text(br, t, 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
