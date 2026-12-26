// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 새 버전을 다 받으면 화면 가운데에 뜨는 "재시작하시겠습니까?" 창.
    /// 플레이 중이거나 불러오는 중이면 끝날 때까지 기다렸다가 떠요. [나중에]를 누르면 게임을 다시 켤 때까지 안 떠요.
    /// </summary>
    public sealed class UpdatePrompt : MonoBehaviour
    {
        public static UpdatePrompt Instance;
        void Awake() { useGUILayout = false; Instance = this; enabled = false; } // 평소엔 꺼 둬요 (OnGUI가 안 불리게)
        void OnDestroy() { if (enabled) InputBlock.SetDialog(false); if (Instance == this) Instance = null; }

        /// <summary>매 프레임: 떠야 할 때만 켜요.</summary>
        public static void Sync(bool loading)
        {
            if (Instance == null) return;
            bool on = Updater.WantPrompt && !loading && !Main.Settings.RecordMode && (!GameState.IsPlaying() || !GameState.Known); // 플레이 중인지 알 수 없는 버전이면 그냥 띄워요
            if (Instance.enabled == on) return;
            Instance.enabled = on;
            InputBlock.SetDialog(on);
        }

        void OnGUI()
        {
            GUI.depth = -11000; // 편집 창·모드 창·불러오는 화면보다 앞
            if (!Updater.WantPrompt) return;
            var e = Event.current;
            float saveK = Ui.K; bool saveB = Ui.Blocked;
            float K = Ui.K = Mathf.Max(0.75f, Screen.height / 1080f); Ui.Blocked = false;
            try
            {
                Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f));
                float w = 420 * K, h = 186 * K;
                var c = new Rect(Mathf.Round((Screen.width - w) / 2), Mathf.Round((Screen.height - h) / 2), w, h);
                Ui.Box(c, Ui.Hex("#1c1c1f"), 14, Ui.Hex("#323236"), 1);
                string err = Updater.RestartError;
                float x = c.x + 26 * K, tw = w - 52 * K;
                if (err == null)
                {
                    Ui.TextFit(new Rect(x, c.y + 26 * K, tw, 28 * K), "최신 업데이트가 있습니다", 20, Color.white, TextAnchor.MiddleCenter, true);
                    Ui.TextFit(new Rect(x, c.y + 60 * K, tw, 24 * K), "재시작하시겠습니까?", 15, Ui.Value, TextAnchor.MiddleCenter);
                    Ui.Text(new Rect(x, c.y + 86 * K, tw, 20 * K), "v" + Main.Mod.Info.Version + "  →  v" + Updater.ReadyVersion, 12, Ui.Dim, TextAnchor.MiddleCenter);
                }
                else Ui.TextFit(new Rect(x, c.y + 44 * K, tw, 40 * K), err, 14, Ui.Value, TextAnchor.MiddleCenter);
                float by = c.yMax - 60 * K, bh = 38 * K, gap = 10 * K, bw = (tw - gap) / 2;
                if (err != null) { if (Button(new Rect(c.center.x - bw / 2, by, bw, bh), "확인", true)) Updater.Later(); }
                else if (Button(new Rect(x, by, bw, bh), "나중에", false)) Updater.Later();
                else if (Button(new Rect(x + bw + gap, by, bw, bh), "재시작", true)) Updater.Restart();
            }
            finally { Ui.K = saveK; Ui.Blocked = saveB; }
            // 그 밖의 입력은 뒤로 안 넘겨요
            if (e.isMouse || e.isKey || e.type == EventType.ScrollWheel || e.type == EventType.ContextClick) e.Use();
        }

        static bool Button(Rect r, string text, bool main)
        {
            bool hov = Ui.Hover(r);
            Ui.Box(r, main ? hov ? Color.Lerp(Ui.Accent, Color.white, 0.15f) : Ui.Accent : hov ? Ui.Hex("#3a3a3e") : Ui.Hex("#2c2c30"), 8);
            Ui.TextFit(r, text, 14, main ? Color.white : Ui.Value, TextAnchor.MiddleCenter, true);
            return Ui.Click(r);
        }
    }
}
