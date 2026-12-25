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
            var o = Opts("오버레이 한 번에 추가", "overlay", "진행 바", "bar", "글자 줄: 진행도 · 시간 · FPS (6줄)", "lines1", "글자 줄: BPM · KPS (3줄)", "lines2", "판정 개수 (9칸)", "judges", "하나만 고르기", "one");
            InfoMenu(at, o, v =>
            {
                if (v == "overlay") AddOverlay();
                else if (v == "bar") { AddBar(cx - 400, cy - 7, 1); AfterAddInfo(); }
                else if (v == "judges") AddJudges(cx, cy);
                else if (v == "lines1") AddLines(cx, cy, "left", 420, GameInfoText.Range, GameInfoText.XAcc, GameInfoText.MusicTime, GameInfoText.MapTime, GameInfoText.Pitch, GameInfoText.Fps);
                else if (v == "lines2") AddLines(cx, cy, "right", 220, GameInfoText.TileBpm, GameInfoText.NowBpm, GameInfoText.MapKps);
                else InfoMenu(at, InfoOpts(), k => AddInfo(k, cx, cy));
            });
        }

        void InfoMenu(Rect at, List<KeyValuePair<string, string>> o, Action<string> pick)
        {
            float h = (o.Count * 28 + 8) * K, w = 260 * K;
            OpenDropdown(new Rect(Mathf.Min(at.x, wx + WW * K - w - 6 * K), Mathf.Clamp(at.yMax - h, wy + 4 * K, wy + WH * K - h - 6 * K), w, h), o, pick);
        }

        /// <summary>판정 개수 말고 한 칸짜리 게임 정보들.</summary>
        static List<KeyValuePair<string, string>> InfoOpts()
        {
            var o = new List<KeyValuePair<string, string>>();
            foreach (int k in new[] { GameInfoText.Range, GameInfoText.Progress, GameInfoText.XAcc, GameInfoText.MaxXAcc, GameInfoText.Acc, GameInfoText.Combo, GameInfoText.TileBpm, GameInfoText.NowBpm, GameInfoText.MapKps, GameInfoText.MusicTime, GameInfoText.MapTime, GameInfoText.Pitch, GameInfoText.Fps, GameInfoText.Song, GameInfoText.Title, GameInfoText.Artist, GameInfoText.Attempt, GameInfoText.Attempts, GameInfoText.Best })
                o.Add(new KeyValuePair<string, string>(GameInfoText.Names[k], GameInfoText.Keys[k]));
            return o;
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

        /// <summary>글자 줄의 이름: '진행도 |' 처럼.</summary>
        static string LineName(int kind)
        {
            switch (kind)
            {
                case GameInfoText.TileBpm: case GameInfoText.NowBpm: case GameInfoText.MapKps: case GameInfoText.Fps: return GameInfoText.Label(kind) + " |";
                case GameInfoText.Range: return Loc.T(GameInfoText.Names[GameInfoText.Progress]) + " |";
                default: return Loc.T(GameInfoText.Names[kind]) + " |";
            }
        }

        /// <summary>바탕 없이 '이름 | 값' 한 줄로, 한쪽에 붙여서.</summary>
        static void Line(Dictionary<string, object> d, int kind, string side, float u = 1)
        {
            Bare(d);
            d["displayText"] = LineName(kind); d["fontColor"] = "#FFFFFF"; d["fontSize"] = Size(22, u); d["fontWeight"] = 400.0; d["fontBold"] = true;
            var n = InfoCounter("right", "center", Size(22, u), true, kind >= GameInfoText.Judge0 ? GameInfoText.Color(kind) : RGBA.White);
            n["alignSide"] = side; n["gap"] = Size(6, u); n["textShadow"] = SoftShadow(u); d["textShadow"] = SoftShadow(u); d["counter"] = n;
        }

        static double Size(double v, float u) { return Math.Round(v * u, 1); }

        static Dictionary<string, object> SoftShadow(float u = 1) { return new Dictionary<string, object> { { "enabled", true }, { "color", "rgba(0, 0, 0, 0.5)" }, { "offsetX", Size(1.5, u) }, { "offsetY", Size(1.5, u) }, { "blur", 0.0 } }; }

        /// <summary>글자 줄 여러 개를 한 묶음으로 (한 그룹).</summary>
        void AddLines(float cx, float cy, string side, float w, params int[] kinds)
        {
            Lines(cx - w / 2, cy - kinds.Length * 15f, side, w, 1, false, null, kinds); AfterAddInfo();
        }

        /// <summary>(x, y)부터 아래로. u: 크기 배율.</summary>
        void Lines(float x, float y, string side, float w, float u, bool playOnly, string name, params int[] kinds)
        {
            var list = EnsureArr("statPositions"); int first = list.Count;
            for (int i = 0; i < kinds.Length; i++)
            {
                var d = InfoBox(kinds[i], x, y + i * 30 * u, Mathf.Round(w * u), Mathf.Round(30 * u));
                Line(d, kinds[i], side, u);
                if (kinds[i] == GameInfoText.XAcc || kinds[i] == GameInfoText.MaxXAcc) d["fullColor"] = ColorString(GameInfoText.Gold);
                if (playOnly) d["playOnly"] = true;
                list.Add(d);
            }
            GroupNew(first, kinds.Length, name);
        }

        void GroupNew(int first, int n, string name)
        {
            SelectSingle(1, first);
            sel.Clear(); for (int i = 0; i < n; i++) sel.Add(Enc(1, first + i));
            GroupSelected();
            var defs = GroupDefs(false);
            if (name != null && defs != null && defs.Count > 0) ((Dictionary<string, object>)defs[defs.Count - 1])["name"] = Loc.T(name);
        }

        /// <summary>판정 아홉 칸을 한 줄로 (한 그룹).</summary>
        void AddJudges(float cx, float cy) { Judges(cx, cy - 17, 1, false, null); AfterAddInfo(); }

        void Judges(float cx, float y, float u, bool playOnly, string name)
        {
            float w = Mathf.Round(56 * u); var list = EnsureArr("statPositions"); int first = list.Count;
            for (int i = 0; i < 9; i++)
            {
                int kind = GameInfoText.Judge0 + i;
                var d = InfoBox(kind, cx + (i - 4.5f) * w, y, w, Mathf.Round(34 * u));
                var n = InfoCounter("bottom", "center", Size(22, u), true, GameInfoText.Color(kind)); n["textShadow"] = SoftShadow(u);
                d["counter"] = n; Bare(d);
                if (playOnly) d["playOnly"] = true;
                list.Add(d);
            }
            GroupNew(first, 9, name);
        }

        /// <summary>진행 바 (800×14).</summary>
        Dictionary<string, object> AddBar(float x, float y, float u)
        {
            var d = InfoBox(GameInfoText.Progress, x, y, Mathf.Round(800 * u), Mathf.Round(14 * u));
            d["barOn"] = true; d["barColor"] = ColorString(BarSpec.Green);
            d["backgroundColor"] = "rgba(13, 13, 15, 0.8)"; d["borderColor"] = "rgba(111, 111, 111, 1)"; d["borderWidth"] = (double)Mathf.Max(1, Mathf.Round(u)); d["borderRadius"] = Size(6, u);
            d["shadow"] = new Dictionary<string, object> { { "enabled", false } };
            d["layerName"] = Loc.T("진행 바");
            d["counter"] = new Dictionary<string, object> { { "enabled", false } };
            var list = EnsureArr("statPositions"); list.Add(d); SelectSingle(1, list.Count - 1);
            return d;
        }

        /// <summary>오버레이 한 벌을 게임 화면(검은 네모) 자리에 맞춰 한 번에. 크기는 키뷰어 크기 설정과 상관없이 1080p 기준.</summary>
        void AddOverlay()
        {
            Rect s; if (!ov.ScreenBox(Sc, out s)) return;
            float u = s.height / 1080f, mid = s.center.x; var list = EnsureArr("statPositions"); int from = list.Count;
            AddBar(mid - 400 * u, s.y + 10 * u, u)["playOnly"] = true;
            {
                var d = InfoBox(GameInfoText.Song, mid - 400 * u, s.y + 30 * u, Mathf.Round(800 * u), Mathf.Round(34 * u)); Bare(d);
                var n = InfoCounter("bottom", "center", Size(22, u), true, RGBA.White); n["textShadow"] = SoftShadow(u); d["counter"] = n; d["playOnly"] = true; list.Add(d);
            }
            Lines(s.x + 6 * u, s.y + 6 * u, "left", 420, u, true, "오버레이 왼쪽", GameInfoText.Range, GameInfoText.Best, GameInfoText.XAcc, GameInfoText.MaxXAcc, GameInfoText.MusicTime, GameInfoText.MapTime, GameInfoText.Pitch, GameInfoText.Fps);
            Lines(s.xMax - 226 * u, s.y + 6 * u, "right", 220, u, true, "오버레이 오른쪽", GameInfoText.TileBpm, GameInfoText.NowBpm, GameInfoText.MapKps);
            Lines(s.xMax - 226 * u, s.yMax - 68 * u, "right", 220, u, true, "오버레이 시도", GameInfoText.Attempt, GameInfoText.Attempts);
            Judges(mid, s.yMax - 40 * u, u, true, "오버레이 판정");
            {
                var d = InfoBox(GameInfoText.Combo, mid - 130 * u, s.y + 68 * u, Mathf.Round(260 * u), Mathf.Round(100 * u)); Bare(d);
                d["fontSize"] = Size(20, u); d["fontColor"] = "#FFFFFF"; d["textShadow"] = SoftShadow(u);
                var n = InfoCounter("top", "center", Size(56, u), true, RGBA.White); n["textShadow"] = SoftShadow(u);
                n["animation"] = new Dictionary<string, object> { { "enabled", true }, { "scale", 1.15 }, { "durationMs", 100.0 } };
                d["counter"] = n; d["valueColor"] = new Dictionary<string, object> { { "enabled", true } }; d["playOnly"] = true; list.Add(d);
            }
            SelectSingle(1, from); sel.Clear(); for (int i = from; i < list.Count; i++) sel.Add(Enc(1, i));
            AfterAddInfo();
            FitStage();
            Toast("게임 화면 자리에 맞춰 넣었어요. 플레이할 때만 보여요");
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
            int kind = GameInfoText.KindOf(el);
            c.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "통계 종류", Options = Opts("KPS", "kps", "AVG", "kpsAvg", "MAX", "kpsMax", "Total", "total", "게임 정보", "info"),
                GetS = () => GameInfoText.KindOf(el) < 0 ? J.Str(el, "statType", "kps") : "info",
                SetS = v =>
                {
                    if (v != "info") { el.Remove("info"); el["statType"] = v; }
                    else if (GameInfoText.KindOf(el) < 0) { el["info"] = GameInfoText.Keys[GameInfoText.XAcc]; el["statType"] = "kps"; }
                    Changed();
                },
            });
            if (kind >= 0)
            {
                var info = InfoOpts(); info.Add(new KeyValuePair<string, string>("판정 개수", "judge"));
                c.Rows.Add(new Row
                {
                    Kind = RK.Dropdown, Label = "게임 정보", Options = info,
                    GetS = () => GameInfoText.KindOf(el) >= GameInfoText.Judge0 ? "judge" : J.Str(el, "info"),
                    SetS = v => { el["info"] = v == "judge" ? GameInfoText.Keys[GameInfoText.Judge0 + 4] : v; Changed(); },
                });
            }
            if (kind >= 0) c.Rows.Add(new Row { Kind = RK.Toggle, Label = "플레이 중에만 보이기", GetB = () => J.Bool(el, "playOnly", false), SetB = v => { if (v) el["playOnly"] = true; else el.Remove("playOnly"); Changed(); } });
            if (kind >= 0) c.Rows.Add(new Row { Kind = RK.Button, Label = "글자 줄 모양으로", Suffix = "바꾸기", Click = () => { Line(el, kind, J.Str(CounterR(el), "alignSide", "left")); Changed(); } });
            if (kind >= 0 && GameInfoText.HasFull(kind))
            {
                c.Rows.Add(new Row { Kind = RK.Toggle, Label = "100%일 때 색 바꾸기", GetB = () => !string.IsNullOrEmpty(J.Str(el, "fullColor")), SetB = v => { if (v) el["fullColor"] = ColorString(GameInfoText.Gold); else el.Remove("fullColor"); Changed(); } });
                if (!string.IsNullOrEmpty(J.Str(el, "fullColor"))) c.Rows.Add(SingleColor("100% 색", el, "fullColor", null, GameInfoText.Gold));
            }
            if (kind < GameInfoText.Judge0) return;
            var o = new List<KeyValuePair<string, string>>();
            for (int i = GameInfoText.Judge0; i < GameInfoText.Count; i++) o.Add(new KeyValuePair<string, string>(GameInfoText.Names[i], GameInfoText.Keys[i]));
            c.Rows.Add(new Row { Kind = RK.Dropdown, Label = "판정", Options = o, GetS = () => J.Str(el, "info"), SetS = v => { el["info"] = v; Changed(); } });
        }

        /// <summary>게임 정보 칸의 진행 바와 값에 따른 색.</summary>
        void InfoCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            int kind = GameInfoText.KindOf(el); if (kind < 0) return;
            if (GameInfoText.HasFill(kind))
            {
                var b = new CardDef(); bool on = J.Bool(el, "barOn", false);
                b.Rows.Add(new Row { Kind = RK.Toggle, Label = "진행 바로 채우기", GetB = () => J.Bool(el, "barOn", false), SetB = v => { if (v) el["barOn"] = true; else el.Remove("barOn"); Changed(); } });
                if (on)
                {
                    b.Rows.Add(SingleColor("채우는 색", el, "barColor", "barGradient", BarSpec.Green));
                    b.Rows.Add(Drop("채우는 방향", "barDir", "right", el, Opts("오른쪽으로", "right", "왼쪽으로", "left", "위로", "up", "아래로", "down")));
                    if (GameInfoText.HasStart(kind)) b.Rows.Add(Tog("시작 앞부분도 채우기", "barWhole", false, el));
                }
                cards.Add(b);
            }
            if (!ValueColor.Fits(kind)) return;
            var c = new CardDef(); var def = ValueColor.Default(kind); Func<bool> has = () => J.Bool(J.Obj(el, "valueColor"), "enabled", false);
            c.Rows.Add(new Row { Kind = RK.Toggle, Label = "값에 따라 색 바꾸기", GetB = has, SetB = v => { Sub(el, "valueColor")["enabled"] = v; Changed(); } });
            if (has())
            {
                var o = Sub(el, "valueColor");
                c.Rows.Add(SingleColor("낮을 때 색", o, "low", null, def.Low)); c.Rows.Add(SingleColor("높을 때 색", o, "high", null, def.High));
                c.Rows.Add(new Row { Kind = RK.Number, Id = "vcfrom", Label = "낮은 값", GetN = () => J.Num(o, "from", (float)def.From), SetN = v => { o["from"] = Round(v); Changed(); } });
                c.Rows.Add(new Row { Kind = RK.Number, Id = "vcto", Label = "높은 값", GetN = () => J.Num(o, "to", (float)def.To), SetN = v => { o["to"] = Round(v); Changed(); } });
            }
            cards.Add(c);
        }

        static string StatName(object el)
        {
            int k = GameInfoText.KindOf(el);
            return k < 0 ? StatsTracker.Label(J.Str(el, "statType", "kps")) : k >= GameInfoText.Judge0 ? Loc.F("판정: {0}", Loc.T(GameInfoText.Names[k])) : Loc.T(GameInfoText.Names[k]);
        }
    }
}
