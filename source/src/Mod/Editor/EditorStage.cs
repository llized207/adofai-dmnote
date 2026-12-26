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
            // [3D 보기] 단추에 가려지면 단추 오른쪽으로 비켜요
            var lab = new Rect(r.x, r.y - 17 * K, Mathf.Max(60 * K, r.width), 16 * K);
            var btn = Btn3D; btn.x -= canvasRect.x; btn.y -= canvasRect.y;
            if (lab.yMax > btn.y && lab.y < btn.yMax && lab.x < btn.xMax + 8 * K && lab.xMax > btn.x) lab.xMin = Mathf.Min(btn.xMax + 8 * K, Mathf.Max(lab.x, lab.xMax - 60 * K));
            Ui.Text(lab, Loc.F("게임 화면 {0} × {1}", Screen.width, Screen.height), 10, Ui.Dim);
        }

        // ── 카메라: 키뷰어(프리셋·탭)마다 마지막에 보던 곳과 배율을 기억해요 ──
        // 한 번도 안 움직인 키뷰어는 게임 화면 네모를 가운데로 (여는 순간에는 아직 예전 키뷰어라서, 새 키뷰어가 뜨면 다시 맞춰요)
        bool viewAuto; string viewKey; Rect autoStage; Vector2 viewSize; Vector3 viewWas;
        static bool viewDirty;

        void FollowView()
        {
            string key = ov.SceneKey; var size = canvasRect.size; Rect s; Stage(out s);
            var saved = key != null ? Main.FindPlacement(key) : null;
            if (!viewInit || key != viewKey)
            {
                SaveView();
                viewInit = true; viewKey = key; viewAuto = saved == null || !(saved.ViewZoom > 0);
                if (viewAuto) InitialView(); else LookAt(saved);
            }
            else if (viewWas != new Vector3(viewX, viewY, zoom))
            {
                // 직접 움직였어요
                viewAuto = false;
                if (saved != null)
                {
                    saved.ViewX = viewX + size.x / 2 / Z; saved.ViewY = viewY + size.y / 2 / Z; saved.ViewZoom = zoom;
                    viewDirty = true;
                }
            }
            else if (viewAuto) { if (size != viewSize || Mathf.Abs(s.x - autoStage.x) + Mathf.Abs(s.y - autoStage.y) + Mathf.Abs(s.width - autoStage.width) > 0.5f) InitialView(); }
            else if (size != viewSize && saved != null) LookAt(saved); // 창 크기를 바꿔도 보던 곳이 가운데
            autoStage = s; viewSize = size; viewWas = new Vector3(viewX, viewY, zoom);
        }

        void LookAt(Placement p)
        {
            zoom = Mathf.Clamp(p.ViewZoom, MinZoom, 4f);
            viewX = p.ViewX - canvasRect.width / 2 / Z; viewY = p.ViewY - canvasRect.height / 2 / Z;
        }

        /// <summary>내용이 통째로 바뀌었을 때: 다시 네모를 가운데로.</summary>
        void ForgetView()
        {
            var p = viewKey != null ? Main.FindPlacement(viewKey) : null;
            if (p != null) { p.ViewZoom = 0; viewDirty = true; }
            viewInit = false;
        }

        /// <summary>움직인 카메라를 설정 파일에 (창을 닫거나 키뷰어를 바꾸거나 게임을 끌 때).</summary>
        public static void SaveView() { if (viewDirty) { viewDirty = false; Main.SaveSettings(); } }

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
