// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 편집 캔버스의 검은 네모 = 게임이 나오는 모니터 화면. 요소를 옮겨도 이 네모는 제자리라서, 네모 안에 놓은 자리가 그대로 게임 화면 자리예요.
    /// + 게임 정보 칸 (정확도·진행도·BPM·콤보·판정 개수) 추가.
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

        // ── 게임 정보 ──
        void AskInfo(Rect at, float cx, float cy)
        {
            var o = Opts("X정확도", "xacc", "정확도", "acc", "진행도", "progress", "타일 BPM", "tileBpm", "지금 BPM", "nowBpm", "콤보", "combo", "판정 개수 (9칸)", "judges");
            float h = (o.Count * 28 + 8) * K, w = 200 * K;
            OpenDropdown(new Rect(Mathf.Min(at.x, wx + WW * K - w - 6 * K), Mathf.Clamp(at.yMax - h, wy + TitleH * K, wy + WH * K - h - 6 * K), w, h), o, v =>
            {
                if (v == "judges") AddJudges(cx, cy); else AddInfo(v, cx, cy);
            });
        }

        static Dictionary<string, object> InfoBox(int kind, float x, float y, float w, float h)
        {
            var d = NewKeyPos(Mathf.Round(x), Mathf.Round(y));
            d["width"] = (double)w; d["height"] = (double)h; d["statType"] = "kps"; d["info"] = GameInfoText.Keys[kind]; d["zIndex"] = 0.0;
            return d;
        }

        static void Bare(Dictionary<string, object> d)
        {
            d["backgroundColor"] = "rgba(0, 0, 0, 0)"; d["borderWidth"] = 0.0;
            d["shadow"] = new Dictionary<string, object> { { "enabled", false }, { "color", "rgba(0, 0, 0, 0)" }, { "offsetX", 0.0 }, { "offsetY", 0.0 }, { "blur", 0.0 } };
        }

        static Dictionary<string, object> InfoCounter(string align, string mode, double size, bool bold, RGBA color)
        {
            return new Dictionary<string, object>
            {
                { "enabled", true }, { "placement", "inside" }, { "align", align }, { "alignMode", mode }, { "gap", mode == "between" ? 12.0 : 2.0 }, { "fontSize", size }, { "fontWeight", 400.0 }, { "fontBold", bold },
                { "fill", new Dictionary<string, object> { { "idle", ColorString(color) }, { "active", ColorString(color) } } },
            };
        }

        void AddInfo(string key, float cx, float cy)
        {
            int kind = GameInfoText.Find(key); if (kind < 0) return;
            bool combo = kind == GameInfoText.Combo; float w = combo ? 160 : 180, h = combo ? 84 : 40;
            var d = InfoBox(kind, cx - w / 2, cy - h / 2, w, h);
            d["fontSize"] = combo ? 16.0 : 15.0; d["fontColor"] = "#FFFFFF";
            d["counter"] = combo ? InfoCounter("top", "center", 42, true, RGBA.White) : InfoCounter("right", "between", 17, true, RGBA.White);
            if (combo) Bare(d);
            var list = EnsureArr("statPositions"); list.Add(d);
            SelectSingle(1, list.Count - 1);
            AfterAddInfo();
        }

        /// <summary>판정 아홉 칸을 한 줄로 (한 그룹).</summary>
        void AddJudges(float cx, float cy)
        {
            const float w = 56, h = 34; var list = EnsureArr("statPositions"); int first = list.Count;
            for (int i = 0; i < 9; i++)
            {
                int kind = GameInfoText.Judge0 + i;
                var d = InfoBox(kind, cx + (i - 4.5f) * w, cy - h / 2, w, h);
                d["counter"] = InfoCounter("bottom", "center", 22, true, GameInfoText.Color(kind)); Bare(d);
                list.Add(d);
            }
            SelectSingle(1, first);
            sel.Clear(); for (int i = 0; i < 9; i++) sel.Add(Enc(1, first + i));
            GroupSelected();
            AfterAddInfo();
        }

        void AfterAddInfo()
        {
            propTab = 0; panelOpen = true; panelScroll = 0;
            Changed();
            Toast("플레이하면 진짜 값이 나와요 (여기 숫자는 보기용)");
        }

        /// <summary>통계 칸의 종류 고르기 (통계 + 게임 정보).</summary>
        void StatTypeRows(CardDef c, Dictionary<string, object> el)
        {
            c.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "통계 종류",
                Options = Opts("KPS", "kps", "AVG", "kpsAvg", "MAX", "kpsMax", "Total", "total", "X정확도", "xacc", "정확도", "acc", "진행도", "progress", "타일 BPM", "tileBpm", "지금 BPM", "nowBpm", "콤보", "combo", "판정 개수", "judge"),
                GetS = () => { int k = GameInfoText.KindOf(el); return k < 0 ? J.Str(el, "statType", "kps") : k >= GameInfoText.Judge0 ? "judge" : GameInfoText.Keys[k]; },
                SetS = v =>
                {
                    if (v == "judge") v = GameInfoText.Keys[GameInfoText.Judge0 + 4];
                    if (GameInfoText.Find(v) >= 0) { el["info"] = v; el["statType"] = "kps"; } else { el.Remove("info"); el["statType"] = v; }
                    Changed();
                },
            });
            if (GameInfoText.KindOf(el) < GameInfoText.Judge0) return;
            var o = new List<KeyValuePair<string, string>>();
            for (int i = GameInfoText.Judge0; i < GameInfoText.Count; i++) o.Add(new KeyValuePair<string, string>(GameInfoText.Names[i], GameInfoText.Keys[i]));
            c.Rows.Add(new Row { Kind = RK.Dropdown, Label = "판정", Options = o, GetS = () => J.Str(el, "info"), SetS = v => { el["info"] = v; Changed(); } });
        }

        static string StatName(object el)
        {
            int k = GameInfoText.KindOf(el);
            return k < 0 ? StatsTracker.Label(J.Str(el, "statType", "kps")) : k >= GameInfoText.Judge0 ? Loc.F("판정: {0}", Loc.T(GameInfoText.Names[k])) : Loc.T(GameInfoText.Names[k]);
        }
    }
}
