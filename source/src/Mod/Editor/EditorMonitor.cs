// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>모니터 화면 요소 추가와 설정 줄 (camPositions, media = "screen").</summary>
    public sealed partial class EditorWindow
    {
        static void SetMonitor(Dictionary<string, object> el, MonitorInfo m)
        {
            el["monitor"] = m.Device;
            el["monitorId"] = m.Id ?? "";
            el["monitorPc"] = MonitorManager.Code;
        }

        void AddMonitor(float cx, float cy)
        {
            var mons = MonitorManager.List();
            if (mons.Count == 0) { Toast("모니터를 찾지 못했어요"); return; }
            // 게임이 있는 모니터를 고르면 화면 속에 화면이 계속 나와서, 다른 모니터를 먼저
            var game = MonitorManager.Game;
            var m = mons.Find(x => game != null ? x.Device != game.Device : !x.Primary) ?? mons[0];
            float w = 320, h = Mathf.Max(1, Mathf.Round(320f * m.H / m.W));
            if (h > 320) { h = 320; w = Mathf.Max(1, Mathf.Round(320f * m.W / m.H)); }
            float maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            var list = EnsureArr("camPositions");
            var el = new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                { "rotation", 0.0 }, { "hidden", false }, { "zIndex", (double)(maxZ + 1) },
                { "media", "screen" }, { "device", "monitor" }, // (device: 옛 버전 모드로 열었을 때 웹캠이 켜지지 않게)
                { "monitorFps", 30.0 }, { "monitorCursor", true },
                { "cropLeft", 0.0 }, { "cropRight", 0.0 }, { "cropTop", 0.0 }, { "cropBottom", 0.0 },
                { "flipX", false }, { "flipY", false },
            };
            SetMonitor(el, m);
            list.Add(el);
            SelectSingle(3, list.Count - 1);
            panelOpen = true; layerPage = false;
            Changed(false);
            Toast(mons.Count == 1 ? "모니터가 하나라서 게임 화면이 그대로 보여요" : "모니터 화면을 추가했어요. 오른쪽에서 모니터를 고를 수 있어요");
        }

        /// <summary>모니터 2 (오른쪽) · 1920×1080</summary>
        static string MonitorLabel(MonitorInfo m, MonitorInfo game)
        {
            string where = null;
            if (game != null && m.Device == game.Device) where = "게임 화면";
            else if (game != null)
            {
                float dx = m.X + m.W / 2f - (game.X + game.W / 2f), dy = m.Y + m.H / 2f - (game.Y + game.H / 2f);
                // 옆으로 붙어 있는지 위아래로 붙어 있는지: 겹치는 쪽을 봐요
                bool side = m.X >= game.X + game.W || m.X + m.W <= game.X;
                bool stack = m.Y >= game.Y + game.H || m.Y + m.H <= game.Y;
                if (side != stack ? side : Mathf.Abs(dx) >= Mathf.Abs(dy)) where = dx >= 0 ? "오른쪽" : "왼쪽";
                else where = dy >= 0 ? "아래" : "위";
            }
            string name = Loc.F("모니터 {0}", m.Number);
            if (where != null) name += " (" + Loc.T(where) + ")";
            return name + " · " + m.W + "×" + m.H;
        }

        /// <summary>모니터 비율에 맞춰 높이를 바꿔요 (자른 만큼 빼고).</summary>
        static void FitToMonitor(Dictionary<string, object> el, MonitorInfo m)
        {
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f;
            float ch = 1 - (J.Num(el, "cropTop", 0) + J.Num(el, "cropBottom", 0)) / 100f;
            el["height"] = Round(Mathf.Max(1, J.Num(el, "width", 320) * (m.H * ch) / Mathf.Max(1, m.W * cw)));
        }

        /// <summary>상자가 지금 모니터 비율 그대로인지 (다른 모니터로 바꿀 때 따라 바꿀지).</summary>
        static bool FitsMonitor(Dictionary<string, object> el, MonitorInfo m)
        {
            if (m == null) return true;
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f;
            float ch = 1 - (J.Num(el, "cropTop", 0) + J.Num(el, "cropBottom", 0)) / 100f;
            float want = J.Num(el, "width", 320) * (m.H * ch) / Mathf.Max(1, m.W * cw);
            return Mathf.Abs(want - J.Num(el, "height", 180)) <= Mathf.Max(2, want * 0.02f);
        }

        void BuildMonitorRows(CardDef a, Dictionary<string, object> el)
        {
            var mons = MonitorManager.List(); var game = MonitorManager.Game;
            var cr = CamRef.From(el);
            var now = MonitorManager.Allowed(cr) ? Monitors.Pick(mons, cr.Monitor, cr.MonitorId) : null;
            var opts = new List<KeyValuePair<string, string>>();
            if (now == null) opts.Add(new KeyValuePair<string, string>(MonitorManager.Allowed(cr) && cr.Monitor.Length > 0 ? "연결 안 됨" : "골라 주세요", ""));
            foreach (var m in mons) opts.Add(new KeyValuePair<string, string>(MonitorLabel(m, game), m.Device));
            a.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "모니터", Options = opts,
                GetS = () => now != null ? now.Device : "",
                SetS = v =>
                {
                    var m = mons.Find(x => x.Device == v);
                    if (m == null) return;
                    bool fit = FitsMonitor(el, now);
                    SetMonitor(el, m);
                    if (fit) FitToMonitor(el, m);
                    Changed();
                    if (game != null && m.Device == game.Device) Toast("게임이 있는 모니터라 화면 속에 화면이 계속 나와요");
                },
            });
            a.Rows.Add(new Row
            {
                Kind = RK.Button, Label = "화면 비율", Suffix = "맞추기",
                Click = () =>
                {
                    if (now == null) { Toast("모니터를 먼저 골라 주세요"); return; }
                    FitToMonitor(el, now);
                    Changed();
                },
            });
            var fps = Drop("프레임", "monitorFps", "30", el, Opts("15 fps", "15", "30 fps", "30", "60 fps", "60"));
            fps.GetS = () => Fmt(J.Num(el, "monitorFps", 30));
            fps.SetS = v => { el["monitorFps"] = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture); Changed(); };
            a.Rows.Add(fps);
            a.Rows.Add(Tog("마우스 커서 보이기", "monitorCursor", true, el));
        }
    }
}
