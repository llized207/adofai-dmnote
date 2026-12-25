// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 편집 캔버스의 검은 네모 = 게임이 나오는 모니터 화면. 요소를 옮겨도 이 네모는 제자리라서, 네모 안에 놓은 자리가 그대로 게임 화면 자리예요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        bool Stage(out Rect r) { r = default(Rect); return settings.ShowScreen && ov.ScreenBox(Sc, out r); }

        void DrawStage(float Zz)
        {
            Rect s; if (!Stage(out s)) return;
            Ui.Fill(StageRect(s, Zz), Color.black);
        }

        Rect StageRect(Rect s, float Zz)
        {
            float x0 = Mathf.Round((s.x - viewX) * Zz), y0 = Mathf.Round((s.y - viewY) * Zz);
            return new Rect(x0, y0, Mathf.Round((s.xMax - viewX) * Zz) - x0, Mathf.Round((s.yMax - viewY) * Zz) - y0);
        }

        void DrawStageEdge(float Zz)
        {
            Rect s; if (!Stage(out s)) return;
            var r = StageRect(s, Zz); var c = Ui.Hex("#55555b");
            Ui.Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, 1), c); Ui.Fill(new Rect(r.x - 1, r.yMax, r.width + 2, 1), c);
            Ui.Fill(new Rect(r.x - 1, r.y, 1, r.height), c); Ui.Fill(new Rect(r.xMax, r.y, 1, r.height), c);
            Ui.Text(new Rect(r.x, r.y - 17 * K, Mathf.Max(60 * K, r.width), 16 * K), Loc.F("게임 화면 {0} × {1}", Screen.width, Screen.height), 10, Ui.Dim);
        }

        // 막 연 뒤, 직접 움직이거나 확대하기 전까지는 네모를 가운데로 (여는 순간에는 아직 예전 키뷰어라서, 새 키뷰어가 뜨면 다시 맞춰야 해요)
        bool viewAuto; Rect autoStage; Vector2 autoSize; Vector3 autoView; Preset autoPreset; string autoTab;

        void FollowView()
        {
            Rect s; Stage(out s); var size = canvasRect.size; string tab = Sc.Layout.TabId;
            if (!viewInit) { viewInit = viewAuto = true; }
            else
            {
                if (!viewAuto) return;
                if (autoView != new Vector3(viewX, viewY, zoom)) { viewAuto = false; return; }
                if (Mathf.Abs(s.x - autoStage.x) + Mathf.Abs(s.y - autoStage.y) + Mathf.Abs(s.width - autoStage.width) < 0.5f && size == autoSize && tab == autoTab && ReferenceEquals(ov.CurrentPreset, autoPreset)) return;
            }
            InitialView();
            autoStage = s; autoSize = size; autoTab = tab; autoPreset = ov.CurrentPreset; autoView = new Vector3(viewX, viewY, zoom);
        }

        /// <summary>[맞추기]: 게임 화면 전체 ↔ 키뷰어만 크게.</summary>
        void FitClick()
        {
            float x = viewX, y = viewY, z = zoom;
            if (!FitStage() || Mathf.Abs(x - viewX) + Mathf.Abs(y - viewY) < 1f && Mathf.Abs(z - zoom) < 0.001f) FitView();
        }

        bool FitStage()
        {
            Rect s; if (!Stage(out s)) return false;
            float panel = (selKind >= 0 || layerPage) && panelOpen ? PanelW * K : 0;
            float cw = canvasRect.width - panel, ch = (BarY - TitleH) * K;
            zoom = Mathf.Clamp(Mathf.Min((cw - 40 * K) / (s.width * K), (ch - 50 * K) / (s.height * K)), MinZoom, 4f);
            viewX = s.center.x - cw / 2f / Z; viewY = s.center.y - ch / 2f / Z;
            return true;
        }

        const float MinZoom = 0.05f;
    }
}
