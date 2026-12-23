// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 프리셋을 불러오는 동안 화면 전체를 덮는 로딩 화면.
    /// 맨 앞에 그려서 클릭·키·휠을 모두 먹고(게임·모드 창이 못 받게), 작은 [취소] 버튼만 받아요.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public static LoadingScreen Instance;
        void Awake() { useGUILayout = false; Instance = this; enabled = false; } // 평소엔 꺼 둬요 (OnGUI가 안 불리게)

        /// <summary>로딩 화면이 필요할 때만 켜요.</summary>
        public static void Sync(bool on) { if (Instance != null && Instance.enabled != on) Instance.enabled = on; }

        void OnGUI()
        {
            GUI.depth = -10000; // 편집 창(-3000)·모드 창보다 앞
            var ov = Overlay.Instance;
            if (ov == null || !ov.LoadingUi) return;
            var e = Event.current;
            float saveK = Ui.K;
            Ui.K = Mathf.Max(0.75f, Screen.height / 1080f);
            float K = Ui.K;
            try
            {
                if (ov.LoadingVisible) {
                // 어둡게 덮기
                Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f));

                // 가운데 카드
                float cw = 300 * K, ch = 132 * K;
                var card = new Rect((Screen.width - cw) / 2, (Screen.height - ch) / 2, cw, ch);
                Ui.Box(card, Ui.Hex("#1c1c1f"), 14, Ui.Hex("#323236"), 1);

                // 빙글빙글 점 8개
                float cx = card.x + 34 * K, cy = card.y + 40 * K, rad = 11 * K;
                float t = Time.unscaledTime * 1.6f;
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    float lit = Mathf.Repeat(t - i / 8f, 1f);
                    var c = Ui.Accent; c.a = 0.25f + 0.75f * (1f - lit);
                    float ds = 4.2f * K;
                    Ui.Box(new Rect(cx + Mathf.Sin(a) * rad - ds / 2, cy - Mathf.Cos(a) * rad - ds / 2, ds, ds), c, 2.1f);
                }

                Ui.Text(new Rect(card.x + 60 * K, card.y + 22 * K, cw - 76 * K, 20 * K), ov.LoadingTab ? "키뷰어 바꾸는 중…" : "프리셋 불러오는 중…", 14, Ui.Value, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(card.x + 60 * K, card.y + 43 * K, cw - 76 * K, 18 * K), ov.LoadingName ?? "", 12, Ui.Dim);

                // 진행 막대
                var bar = new Rect(card.x + 20 * K, card.y + 74 * K, cw - 40 * K, 4 * K);
                Ui.Box(bar, Ui.Hex("#2e2e32"), 2);
                float p = Mathf.Clamp01(ov.LoadingProgress);
                if (p > 0) Ui.Box(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * p), bar.height), Ui.Accent, 2);
                Ui.Text(new Rect(card.x + 20 * K, card.y + 92 * K, cw - 110 * K, 24 * K), ov.StatusText ?? "", 11, Ui.Dim);

                // 작은 취소 버튼
                if (ov.LoadingCancelable)
                {
                var cancel = new Rect(card.xMax - 76 * K, card.y + 92 * K, 56 * K, 24 * K);
                bool hov = cancel.Contains(e.mousePosition);
                Ui.Box(cancel, hov ? Ui.Hex("#3a3a3e") : Ui.Hex("#2c2c30"), 6);
                Ui.Text(cancel, "취소", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
                if (e.type == EventType.MouseDown && e.button == 0 && hov) { e.Use(); ov.CancelLoading(); return; }
                }
                }
            }
            finally { Ui.K = saveK; }

            // 그 밖의 입력은 모두 막아요
            switch (e.type)
            {
                case EventType.MouseDown: case EventType.MouseUp: case EventType.MouseDrag:
                case EventType.ScrollWheel: case EventType.KeyDown: case EventType.KeyUp:
                case EventType.ContextClick:
                    e.Use();
                    break;
            }
        }
    }
}
