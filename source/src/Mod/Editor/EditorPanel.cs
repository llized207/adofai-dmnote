// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using DMNoteKeyViewer.Core;
using UnityEngine;
using Canvas = DMNoteKeyViewer.Core.Canvas;
using Gradient = DMNoteKeyViewer.Core.Gradient;

namespace DMNoteKeyViewer
{
    public sealed partial class EditorWindow
    {
        // ── 프리셋 JSON 다루기 ──
        static double Round(float v) { return Math.Round(v, 1); }

        string Tab { get { return Sc.Layout.TabId; } }

        List<object> ElemList(int kind)
        {
            string arr = ArrName(kind);
            if (arr == null) return null;
            var root = ov.CurrentPreset.Root;
            var map = J.Obj(root, arr);
            if (map == null) return null;
            return J.Arr(map, Tab);
        }

        /// <summary>요소 종류 수 (0 키, 1 통계 칸, 2 스프라이트, 3 캠, 4 그래프, 5 노브, 6 커서 트래커).</summary>
        public const int KindCount = 7;

        public static string ArrName(int kind)
        {
            switch (kind)
            {
                case 0: return "keyPositions";
                case 1: return "statPositions";
                case 2: return "spritePositions";
                case 3: return "camPositions";
                case 4: return "graphPositions";
                case 5: return "knobPositions";
                case 6: return CursorTree.Map;
                default: return null;
            }
        }

        Dictionary<string, object> El()
        {
            if (selKind < 0) return null;
            var list = ElemList(selKind);
            if (list == null || selIndex < 0 || selIndex >= list.Count) return null;
            return list[selIndex] as Dictionary<string, object>;
        }

        /// <summary>값을 바꾼 뒤. propagate: 여러 개 선택이면 주 선택의 바뀐 속성을 같은 종류에 복사 (캔버스 이동·크기는 false).</summary>
        void Changed(bool propagate = true)
        {
            if (propagate) Propagate(); else SnapshotPrimary();
            FollowHosts(); cardsStale = true;
            Preset.KeepBuiltin(ov.CurrentPreset.Root, Tab);
            bool fresh = Sc != null && Sc.Relink();
            MarkUndo();
            ov.HasUnsavedEdits = true;
            ov.EditRebake();
            if (fresh) ov.HurryRebake(); // 새로 생긴 요소는 기다리지 않고 바로
        }

        Dictionary<string, object> Sub(Dictionary<string, object> el, string key)
        {
            var d = J.Obj(el, key);
            if (d == null) { d = new Dictionary<string, object>(); el[key] = d; }
            return d;
        }

        static string Fmt(float v)
        {
            return Math.Abs(v - Mathf.Round(v)) < 0.05f ? Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.#", CultureInfo.InvariantCulture);
        }

        // ── 줄 정의 ──
        enum RK { Toggle, Number, XY, Dropdown, ColorRow, Button, TextIn, KeyMap, FontStyle, Segment, Info, AlignIcons, Count }

        sealed class Row
        {
            public RK Kind;
            public string Label;
            public string Id;
            // 숫자
            public Func<float> GetN, GetN2;
            public Action<float> SetN, SetN2;
            public string Suffix = "";
            public string IconName;
            // 켜기
            public Func<bool> GetB;
            public Action<bool> SetB;
            // 고르기
            public List<KeyValuePair<string, string>> Options;
            public Func<string> GetS;
            public Func<string> Placeholder; // 비어 있을 때 보여줄 글자 (텍스트 칸: 키 기본 이름)
            public Action<string> SetS;
            // 색 (상태별: false 대기, true 입력)
            public Func<bool, CAcc> Acc;
            public bool Stateful;
            public bool Track;                // 그 방향 표시를 키 대신 노트 길 위에
            public bool NoAngle;              // 평균 색만 써서 방향이 뜻 없는 색
            public bool Overlay;              // 캔버스에 그라데이션 방향 표시 (키 면 색)
            public string ExtraIcon;
            public Func<bool> ExtraOn;
            public Action Extra;
            public Action Click;
            public SubPop SubTarget;
            public float Wide;                // 텍스트 칸 너비 (0이면 기본)
            public bool HasRange, OnRelease;  // 슬라이더: 범위를 직접 정했는지 / 놓을 때만 적용할지
            SlideRange range;
            public SlideRange Range { get { return range; } set { range = value; HasRange = true; } }
        }

        sealed class CardDef { public string Title; public int Best; public readonly List<Row> Rows = new List<Row>(); }

        static List<KeyValuePair<string, string>> Opts(params string[] lv)
        {
            var l = new List<KeyValuePair<string, string>>();
            for (int i = 0; i + 1 < lv.Length; i += 2) l.Add(new KeyValuePair<string, string>(lv[i], lv[i + 1]));
            return l;
        }

        Row Num(string id, string label, string key, float def, string suffix, Dictionary<string, object> el, float min = -100000, float max = 100000)
        {
            return new Row
            {
                Kind = RK.Number, Id = id, Label = label, Suffix = suffix,
                GetN = () => J.Num(el, key, def),
                SetN = v => { el[key] = Round(Mathf.Clamp(v, min, max)); Changed(); },
            };
        }

        /// <summary>글자 설정이 지금 '눌림 상태'를 고치는지 (키만. 통계 칸은 상태가 없어요).</summary>
        bool TextAct { get { return activeState && selKind == 0; } }

        /// <summary>지금 상태에서 읽을 설정 이름. 눌림 값을 따로 안 정했으면 누르기 전 것.</summary>
        string TextKey(Dictionary<string, object> el, string key)
        {
            if (!TextAct) return key;
            string a = KeyStyle.ActiveName(key);
            return J.Raw(el, a) != null ? a : key;
        }

        static bool AnyActiveText(Dictionary<string, object> el)
        {
            foreach (var n in KeyStyle.TextKeys) if (J.Raw(el, KeyStyle.ActiveName(n)) != null) return true;
            return false;
        }

        /// <summary>픽셀 모양: 모서리·테두리·그림자를 네모 칸으로 (도트 그림처럼).</summary>
        void PixelRows(CardDef c, Dictionary<string, object> el)
        {
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "픽셀 모양", GetB = () => J.Num(el, TextKey(el, "pixelSize"), 0) > 0,
                SetB = v =>
                {
                    float idle = J.Num(el, "pixelSize", 0);
                    if (TextAct) el["activePixelSize"] = v ? (idle > 0 ? (double)idle : 4.0) : 0.0;
                    else if (v) el["pixelSize"] = 4.0;
                    else el.Remove("pixelSize");
                    Changed();
                },
            });
            if (J.Num(el, TextKey(el, "pixelSize"), 0) > 0) c.Rows.Add(NumS("pxs", "픽셀 크기", "pixelSize", 4, "px", el, 1, 30));
        }

        /// <summary>기본·눌림 상태마다 따로인 숫자 칸 (눌림 값을 안 정했으면 누르기 전 값을 보여줘요).</summary>
        Row NumS(string id, string label, string key, float def, string suffix, Dictionary<string, object> el, float min, float max)
        {
            var r = Num(TextAct ? "a" + id : id, label, TextAct ? KeyStyle.ActiveName(key) : key, def, suffix, el, min, max);
            r.GetN = () => J.Num(el, TextKey(el, key), def);
            return r;
        }

        /// <summary>카운터 설정 읽기: 눌림 상태면 눌렀을 때 값을 덮어쓴 것.</summary>
        Dictionary<string, object> CounterR(Dictionary<string, object> el)
        {
            var c = J.Obj(el, "counter");
            return (TextAct ? CounterSettings.Merged(c) : null) ?? c;
        }

        /// <summary>카운터 설정 쓰는 곳: 눌림 상태면 counter.active.</summary>
        Dictionary<string, object> CounterW(Dictionary<string, object> el) { return TextAct ? Sub(Sub(el, "counter"), "active") : Sub(el, "counter"); }

        static readonly string[] LookKeys = { "activeBackgroundColor", "activeBackgroundGradient", "activeBorderColor", "activeBorderGradient", "activeBorderWidth", "activeBorderRadius", "activePixelSize", "activeShadow" };
        static bool AnyOf(Dictionary<string, object> el, string[] keys) { foreach (var n in keys) if (J.Raw(el, n) != null) return true; return false; }

        Row Tog(string label, string key, bool def, Dictionary<string, object> el)
        {
            return new Row { Kind = RK.Toggle, Label = label, GetB = () => J.Bool(el, key, def), SetB = v => { el[key] = v; Changed(); } };
        }

        Row Drop(string label, string key, string def, Dictionary<string, object> el, List<KeyValuePair<string, string>> opts)
        {
            return new Row { Kind = RK.Dropdown, Label = label, Options = opts, GetS = () => J.Str(el, key, def), SetS = v => { el[key] = v; Changed(); } };
        }


        /// <summary>키 면 색 (배경·테두리·글자): 대기/입력 상태가 있고, 입력 값이 없으면 대기 값을 따라가요.</summary>
        Row FaceColor(string label, Dictionary<string, object> el, string idleC, string idleG, string actC, string actG, RGBA defIdle, RGBA defAct, bool stateful)
        {
            return new Row
            {
                Kind = RK.ColorRow, Label = label, Stateful = stateful, Overlay = true,
                Acc = active => active && stateful
                    ? new CAcc(el, actC, actG, defAct, el, idleC, idleG)
                    : new CAcc(el, idleC, idleG, defIdle, null, null, null),
            };
        }

        Row SingleColor(string label, Dictionary<string, object> el, string colorKey, string gradKey, RGBA def, Func<RGBA> fallback = null)
        {
            return new Row
            {
                Kind = RK.ColorRow, Label = label,
                Acc = active => new CAcc(el, colorKey, gradKey, def, null, null, null) { Fallback = fallback },
            };
        }

        // ── 선택한 요소의 탭·카드 ──
        string[] PanelTabs()
        {
            if (selKind == 0) return new[] { "키", "노트", "카운터", "꾸미기" };
            if (selKind == 1) return new[] { "칸", "카운터" };
            if (selKind == 3) return new[] { CamRef.IsPuppet(El()) ? "버츄얼" : CamRef.IsVideo(El()) ? "영상" : CamRef.IsScreen(El()) ? "모니터" : "캠" };
            if (selKind == 4) return new[] { "그래프" };
            if (selKind == 5) return new[] { "노브" };
            if (selKind == 6) return new[] { "커서 트래커" };
            return new[] { TextStyle(El()) != null ? "텍스트" : "이미지" };
        }

        string SelName()
        {
            var el = El();
            if (selKind == 0)
            {
                var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
                object slot = keys != null && selIndex < keys.Count ? keys[selIndex] : null;
                var s = slot as string;
                if (s != null) return s.Trim().Length > 0 ? KeyLabels.Display(s.Trim().ToUpperInvariant()) : "빈 키";
                var multi = J.Arr(slot, "keys");
                if (multi != null && multi.Count > 0) return Loc.F("{0} 외 {1}", KeyLabels.Display(Convert.ToString(multi[0]).ToUpperInvariant()), multi.Count - 1);
                return "빈 키";
            }
            if (selKind == 1) return StatsTracker.Label(J.Str(el, "statType", "kps"));
            string ln = J.Str(el, "layerName");
            if (!string.IsNullOrEmpty(ln)) return ln;
            if (selKind == 2 && TextStyle(el) != null) return TextName(TextStyle(el));
            return selKind == 3 ? (CamRef.IsPuppet(el) ? "버츄얼" : CamRef.IsVideo(el) ? "영상" : CamRef.IsScreen(el) ? "모니터 화면" : "캠") : selKind == 4 ? "그래프" : selKind == 5 ? "노브" : selKind == 6 ? "커서 트래커" : "이미지";
        }

        List<CardDef> BuildCards(string tab)
        {
            var cards = new List<CardDef>();
            var el = El();
            if (el == null) return cards;
            var built = new List<CardDef>();
            if (tab == "키" || tab == "칸") BuildFaceCards(built, el, selKind == 1);
            else if (tab == "노트") BuildNoteCards(built, el);
            else if (tab == "꾸미기") BuildDecoCards(built, el);
            else if (tab == "카운터") BuildCounterCards(built, el, selKind == 1);
            else if (tab == "캠" || tab == "영상" || tab == "모니터" || tab == "버츄얼") BuildCamCards(built, el);
            else if (tab == "그래프") BuildGraphCards(built, el);
            else if (tab == "노브") BuildKnobCards(built, el);
            else if (tab == "커서 트래커") BuildCursorCards(built, el);
            else BuildSpriteCards(built, el);
            if (Multi && (tab == "키" || tab == "칸" || tab == "이미지" || tab == "텍스트" || tab == "캠" || tab == "영상" || tab == "모니터" || tab == "버츄얼" || tab == "그래프" || tab == "노브" || tab == "커서 트래커"))
            {
                // 다중 선택: 매핑·위치 카드 대신 다중 선택 카드 (나머지 모양 설정은 그대로, 모두에 적용)
                BuildMultiCards(cards, tab == "키");
                foreach (var c in built)
                {
                    if (c.Rows.Count > 0 && (c.Rows[0].Kind == RK.KeyMap || c.Rows[0].Id == "pos")) continue;
                    cards.Add(c);
                }
                return cards;
            }
            cards.AddRange(built);
            return cards;
        }

        // 패널 줄 목록은 그릴 때마다 새로 안 만들고 잠깐 기억해요 (값은 늘 그 자리에서 읽어요).
        // 누르기·글쇠 같은 일이 있었거나, 고른 것·탭이 바뀌었거나, 0.2초가 지났으면 새로.
        List<CardDef> cardsHeld; object cardsEl; string cardsTab, cardsFind; double cardsAt; int cardsSel, cardsLang; bool cardsState, cardsStale = true;

        List<CardDef> PanelCards(Event e, Dictionary<string, object> el, bool finding, string tab)
        {
            bool still = e.type == EventType.Repaint || e.type == EventType.MouseMove;
            string find = finding ? findQuery : "";
            int picked = sel.Count * 64 + selKind;
            double now = InputHook.Now;
            if (still && !cardsStale && cardsHeld != null && ReferenceEquals(cardsEl, el) && cardsTab == tab && cardsFind == find && cardsSel == picked && cardsState == activeState && cardsLang == Loc.Version && now >= cardsAt && now - cardsAt < 0.2) return cardsHeld;
            var made = finding ? FindCards() : BuildCards(tab);
            cardsHeld = made; cardsEl = el; cardsTab = tab; cardsFind = find; cardsSel = picked; cardsState = activeState; cardsLang = Loc.Version; cardsAt = now;
            cardsStale = !still; // 누른 일로 무엇이 바뀌었을지 모르니 다음 그리기에서 한 번 더
            return made;
        }

        void BuildTransformCard(List<CardDef> cards, Dictionary<string, object> el)
        {
            // 캔버스에서 끄는 동안에도 숫자가 따라 바뀌게
            Func<int, float, float> live = (i, saved) =>
            {
                if (drag != DragMode.Move && drag != DragMode.Resize && drag != DragMode.Rotate || Multi || !ReferenceEquals(el, El())) return saved;
                var b = new float[5];
                return SelBox(out b[0], out b[1], out b[2], out b[3], out b[4]) ? (float)Round(b[i]) : saved;
            };
            var c = new CardDef();
            c.Rows.Add(new Row
            {
                Kind = RK.XY, Id = "pos", Label = "위치",
                GetN = () => live(0, J.Num(el, "dx", 0)), SetN = v => { el["dx"] = Round(v); Changed(); },
                GetN2 = () => live(1, J.Num(el, "dy", 0)), SetN2 = v => { el["dy"] = Round(v); Changed(); },
            });
            c.Rows.Add(new Row
            {
                Kind = RK.XY, Id = "size", Label = "크기", Suffix = "WH",
                GetN = () => live(2, J.Num(el, "width", 60)), SetN = v => { el["width"] = Round(Mathf.Max(1, v)); Changed(); },
                GetN2 = () => live(3, J.Num(el, "height", 60)), SetN2 = v => { el["height"] = Round(Mathf.Max(1, v)); Changed(); },
            });
            var rot = Num("rot", "회전", "rotation", 0, "°", el, -360, 360);
            rot.IconName = "angle";
            rot.GetN = () => live(4, J.Num(el, "rotation", 0));
            c.Rows.Add(rot);
            cards.Add(c);
        }

        void BuildFaceCards(List<CardDef> cards, Dictionary<string, object> el, bool stat)
        {
            var map = new CardDef();
            if (!stat)
            {
                map.Rows.Add(new Row { Kind = RK.KeyMap, Label = "키 매핑" });
                map.Rows.Add(SubBtn("매핑 상세", SubPop.Mapping));
            }
            else
            {
                map.Rows.Add(Drop("통계 종류", "statType", "kps", el, Opts("KPS", "kps", "AVG", "kpsAvg", "MAX", "kpsMax", "Total", "total")));
            }
            cards.Add(map);
            BuildTransformCard(cards, el);

            var look = new CardDef();
            if (!stat)
            {
                look.Rows.Add(new Row
                {
                    Kind = RK.Segment, Label = "상태", Options = Opts("기본", "idle", "눌림", "active"),
                    GetS = () => activeState ? "active" : "idle", SetS = v => activeState = v == "active",
                });
            }
            bool act = activeState && !stat;
            look.Rows.Add(FaceColor("배경색", el, "backgroundColor", "backgroundGradient", "activeBackgroundColor", "activeBackgroundGradient", Css.Rgba(14, 14, 17, 0.72f), Css.Rgba(255, 255, 255, 0.88f), !stat));
            look.Rows.Add(FaceColor("테두리 색상", el, "borderColor", "borderGradient", "activeBorderColor", "activeBorderGradient", Css.Rgba(255, 255, 255, 0.14f), Css.Rgba(255, 255, 255, 0.14f), !stat));
            look.Rows.Add(NumS("bw", "테두리 두께", "borderWidth", 1, "px", el, 0, 100));
            look.Rows.Add(NumS("br", "라운딩", "borderRadius", 4, "px", el, 0, 500));
            PixelRows(look, el);
            look.Rows.Add(SubBtn("커스텀 이미지", SubPop.Image));
            if (act && string.IsNullOrEmpty(J.Str(el, "activeImage")) && !string.IsNullOrEmpty(J.Str(el, "inactiveImage"))) { look.Rows.Add(TintRow(el)); look.Rows.Add(DarkRow(el, "imdkp")); }
            if (!stat && !Multi) look.Rows.Add(new Row { Kind = RK.Button, Label = act ? "눌린 모습 그리기" : "키 그림 그리기", Suffix = "열기", Click = () => OpenKeyPaint(el, act) });
            if (act && AnyOf(el, LookKeys))
                look.Rows.Add(new Row
                {
                    Kind = RK.Button, Label = "누르기 전과 같게", Suffix = "초기화",
                    Click = () => { CloseSub(); foreach (var n in LookKeys) el.Remove(n); Changed(); Toast("누르기 전 모양을 그대로 써요 (이미지는 그대로)"); },
                });
            cards.Add(look);
            if (!stat) cards.Add(JudgeCard(el));

            var sh = new CardDef();
            string shKey = act ? "activeShadow" : "shadow";
            sh.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "그림자 사용",
                GetB = () =>
                {
                    var o = J.Obj(el, shKey) ?? (act ? J.Obj(el, "shadow") : null);
                    if (o != null) return J.Bool(o, "enabled", true);
                    bool replace = !string.IsNullOrEmpty(J.Str(el, "inactiveImage")) && J.Str(el, TextKey(el, "imageMode"), "replace") != "overlay";
                    return !replace;
                },
                SetB = v =>
                {
                    var o = J.Obj(el, shKey);
                    if (o == null && act && J.Obj(el, "shadow") != null) el[shKey] = o = Json.Parse(Json.Write(J.Obj(el, "shadow"))) as Dictionary<string, object>; // 누르기 전 그림자에서 시작
                    if (o == null)
                    {
                        o = new Dictionary<string, object> { { "enabled", v }, { "color", act ? "rgba(0, 0, 0, 0.32)" : "rgba(0, 0, 0, 0.28)" }, { "offsetX", 0.0 }, { "offsetY", act ? 3.0 : 4.0 }, { "blur", act ? 8.0 : 10.0 } };
                        el[shKey] = o;
                    }
                    o["enabled"] = v;
                    Changed();
                },
            });
            sh.Rows.Add(SubBtn("그림자", SubPop.Shadow));
            cards.Add(sh);

            var text = new CardDef();
            Func<string> idleText = () => { string t = J.Str(el, "displayText", ""); return t.Length > 0 ? t : DefaultKeyText(); };
            if (!stat)
                text.Rows.Add(new Row
                {
                    Kind = RK.Segment, Label = "상태", Options = Opts("기본", "idle", "눌림", "active"),
                    GetS = () => activeState ? "active" : "idle", SetS = v => activeState = v == "active",
                });
            if (act)
                text.Rows.Add(new Row
                {
                    Kind = RK.TextIn, Id = "acttext", Label = "눌렀을 때 텍스트", GetS = () => J.Str(el, "activeDisplayText", ""),
                    SetS = v => { if (string.IsNullOrEmpty(v) || v == idleText()) el.Remove("activeDisplayText"); else el["activeDisplayText"] = v; Changed(); },
                    Placeholder = idleText, // 비우면 누르기 전과 같아요
                });
            else
                text.Rows.Add(new Row { Kind = RK.TextIn, Id = "text", Label = "텍스트", GetS = () => J.Str(el, "displayText", ""), SetS = v => { el["displayText"] = v; Changed(); }, Placeholder = DefaultKeyText });
            text.Rows.Add(FontBtn("폰트", false));
            string sizeKey = act ? "activeFontSize" : "fontSize", weightKey = act ? "activeFontWeight" : "fontWeight";
            var fsz = Num(act ? "afs" : "fs", "폰트 크기", sizeKey, 16, "px", el, 1, 300);
            fsz.GetN = () => J.Num(el, TextKey(el, "fontSize"), 16);
            text.Rows.Add(fsz);
            var fwt = Drop("폰트 굵기", weightKey, "400", el, Opts("100", "100", "200", "200", "300", "300", "400", "400", "500", "500", "600", "600", "700", "700", "800", "800", "900", "900"));
            fwt.GetS = () => Fmt(J.Num(el, TextKey(el, "fontWeight"), 400));
            fwt.SetS = v => { el[weightKey] = double.Parse(v, CultureInfo.InvariantCulture); Changed(); };
            text.Rows.Add(fwt);
            text.Rows.Add(FaceColor("폰트 색상", el, "fontColor", "fontGradient", "activeFontColor", "activeFontGradient", Css.Rgba(237, 238, 242, 0.78f), Css.Rgba(20, 20, 24, 0.9f), !stat));
            text.Rows.Add(new Row { Kind = RK.FontStyle, Label = "폰트 스타일", Id = "" });
            AddTextLine(text.Rows, el, false);
            text.Rows.Add(TextShadowToggle(el, false));
            text.Rows.Add(SubBtn("글자 그림자", SubPop.TextShadow));
            if (act && AnyActiveText(el))
                text.Rows.Add(new Row
                {
                    Kind = RK.Button, Label = "누르기 전과 같게", Suffix = "초기화",
                    Click = () => { CloseSub(); foreach (var n in KeyStyle.TextKeys) el.Remove(KeyStyle.ActiveName(n)); Changed(); Toast("누르기 전 글자 설정을 그대로 써요 (색은 그대로)"); },
                });
            cards.Add(text);

            if (!stat)
            {
                BuildPressCard(cards, el);

                var snd = new CardDef();
                snd.Rows.Add(Tog("키 사운드 사용", "soundEnabled", false, el));
                snd.Rows.Add(SubBtn("사운드 설정", SubPop.Sound));
                snd.Rows.Add(Num("vol", "사운드 볼륨", "soundVolume", 100, "%", el, 0, 100));
                cards.Add(snd);
            }
        }

        /// <summary>누르는 애니메이션 카드 (키 탭과 꾸미기 탭).</summary>
        void BuildPressCard(List<CardDef> cards, Dictionary<string, object> el)
        {
            // 누르는 순간 살짝 작아졌다 돌아오기 (음수면 커졌다 돌아오기)
            var pa = new CardDef();
            pa.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "누르는 애니메이션", GetB = () => J.Raw(el, "pressAnim") != null,
                SetB = v => { if (v) { el["pressAnim"] = 10.0; PlayPress(); } else { el.Remove("pressAnim"); el.Remove("pressAnimMs"); } Changed(); },
            });
            if (J.Raw(el, "pressAnim") != null)
            {
                var am = Num("pam", "강도 (- 는 커지기)", "pressAnim", 10, "%", el, -100, 90);
                var am0 = am.SetN; am.SetN = v => { am0(v); PlayPress(); };
                pa.Rows.Add(am);
                var ms = Num("pams", "걸리는 시간", "pressAnimMs", 150, "ms", el, 30, 2000);
                var ms0 = ms.SetN; ms.SetN = v => { ms0(v); PlayPress(); };
                pa.Rows.Add(ms);
                pa.Rows.Add(new Row { Kind = RK.Button, Label = "미리보기", Suffix = "재생", Click = PlayPress });
            }
            cards.Add(pa);
        }

        /// <summary>캔버스에서 고른 키를 한 번 눌러 봐요 (값을 끄는 중이면 앞의 것이 끝난 뒤에).</summary>
        void PlayPress()
        {
            double now = InputHook.Now;
            pressPlayKeys.Clear();
            foreach (var se in Selected()) if (KindOf(se) == 0) pressPlayKeys.Add(IndexOf(se));
            if (now > pressPlayAt + J.Num(El(), "pressAnimMs", 150) / 1000.0) pressPlayAt = now;
        }

        void BuildGraphCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var a = new CardDef();
            a.Rows.Add(Drop("통계 종류", "statType", "kps", el, Opts("KPS", "kps", "AVG", "kpsAvg", "MAX", "kpsMax", "Total", "total")));
            a.Rows.Add(new Row
            {
                Kind = RK.Segment, Label = "그래프 종류", Options = Opts("선", "line", "막대", "bar"),
                GetS = () => J.Str(el, "graphType", "line") == "bar" ? "bar" : "line", SetS = v => { el["graphType"] = v; Changed(); },
            });
            a.Rows.Add(Num("gsp", "그래프 속도", "graphSpeed", 1000, "ms", el, 500, 60000));
            a.Rows.Add(SingleColor("그래프 색상", el, "graphColor", null, Css.ParseOr("#86EFAC", RGBA.White)));
            if (J.Str(el, "graphType", "line") != "bar") a.Rows.Add(Tog("평균선 표시", "showAvgLine", true, el));
            a.Rows.Add(Tog("그래프 애니메이션", "graphAnimationEnabled", true, el));
            cards.Add(a);
            BuildTransformCard(cards, el);
            var look = new CardDef();
            look.Rows.Add(FaceColor("배경색", el, "backgroundColor", "backgroundGradient", "activeBackgroundColor", "activeBackgroundGradient", Css.Rgba(14, 14, 17, 0.72f), Css.Rgba(255, 255, 255, 0.88f), false));
            look.Rows.Add(FaceColor("테두리 색상", el, "borderColor", "borderGradient", "activeBorderColor", "activeBorderGradient", Css.Rgba(255, 255, 255, 0.14f), Css.Rgba(255, 255, 255, 0.14f), false));
            look.Rows.Add(Num("bw", "테두리 두께", "borderWidth", 1, "px", el, 0, 100));
            look.Rows.Add(Num("br", "라운딩", "borderRadius", 4, "px", el, 0, 500));
            PixelRows(look, el);
            look.Rows.Add(SubBtn("커스텀 이미지", SubPop.Image));
            cards.Add(look);
        }

        void BuildKnobCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var a = new CardDef();
            var axes = Opts("없음", "", "마우스 휠 (세로)", "WHEEL:VERTICAL", "마우스 휠 (가로)", "WHEEL:HORIZONTAL");
            string cur = J.Str(el, "axisId", "") ?? "";
            if (cur.Length > 0 && cur != "WHEEL:VERTICAL" && cur != "WHEEL:HORIZONTAL") axes.Add(new KeyValuePair<string, string>("HID 장치 (얼불춤에선 못 읽어요)", cur));
            a.Rows.Add(Drop("회전 입력", "axisId", "", el, axes));
            cards.Add(a);
            BuildTransformCard(cards, el);
            var b = new CardDef();
            b.Rows.Add(Num("ksens", "회전 배율", "sensitivity", 1, "×", el, 0, 100));
            b.Rows.Add(Tog("방향 반전", "reverse", false, el));
            cards.Add(b);
            var look = new CardDef();
            look.Rows.Add(new Row
            {
                Kind = RK.Segment, Label = "상태", Options = Opts("기본", "idle", "돌리는 중", "active"),
                GetS = () => activeState ? "active" : "idle", SetS = v => activeState = v == "active",
            });
            look.Rows.Add(FaceColor("배경색", el, "backgroundColor", "backgroundGradient", "activeBackgroundColor", "activeBackgroundGradient", Css.Rgba(14, 14, 17, 0.72f), Css.Rgba(255, 255, 255, 0.88f), true));
            look.Rows.Add(FaceColor("테두리 색상", el, "borderColor", "borderGradient", "activeBorderColor", "activeBorderGradient", Css.Rgba(255, 255, 255, 0.14f), Css.Rgba(255, 255, 255, 0.14f), true));
            look.Rows.Add(Num("bw", "테두리 두께", "borderWidth", 1, "px", el, 0, 100));
            var rr = Num("br", "라운딩", "borderRadius", 30, "px", el, 0, 500);
            rr.GetN = () => J.Raw(el, "borderRadius") != null ? J.Num(el, "borderRadius", 4) : Mathf.Min(J.Num(el, "width", 60), J.Num(el, "height", 60)) / 2f;
            look.Rows.Add(rr);
            look.Rows.Add(SubBtn("커스텀 이미지", SubPop.Image));
            cards.Add(look);
        }

        void BuildCursorCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            bool motion = J.Str(el, "mode", "position") == "motion";
            var a = new CardDef();
            a.Rows.Add(new Row
            {
                Kind = RK.Segment, Label = "따라가기", Options = Opts("화면 위치", "position", "움직인 만큼", "motion"),
                GetS = () => J.Str(el, "mode", "position") == "motion" ? "motion" : "position",
                SetS = v => { el["mode"] = v; FitCursorAspect(el); Changed(); },
            });
            if (motion)
            {
                a.Rows.Add(Num("csens", "감도", "sensitivity", 1, "×", el, 0.1f, 10));
                a.Rows.Add(Num("cret", "돌아오는 시간", "returnMs", 150, "ms", el, 0, 2000));
            }
            else
            {
                a.Rows.Add(new Row
                {
                    Kind = RK.Segment, Label = "비율", Options = Opts("모니터 비율", "locked", "자유", "free"),
                    GetS = () => J.Str(el, "aspect", "locked") == "free" ? "free" : "locked",
                    SetS = v => { el["aspect"] = v; FitCursorAspect(el); Changed(); },
                });
            }
            cards.Add(a);
            BuildTransformCard(cards, el);
            var b = new CardDef();
            b.Rows.Add(Num("cdot", "점 크기", "dotSize", 10, "px", el, 1, 200));
            b.Rows.Add(SingleColor("점 색상", el, "dotColor", null, RGBA.White));
            b.Rows.Add(Num("ctms", "궤적 시간", "trailMs", 250, "ms", el, 0, 2000));
            b.Rows.Add(Num("ctw", "궤적 두께", "trailWidth", 3, "px", el, 0, 50));
            b.Rows.Add(SingleColor("궤적 색상", el, "trailColor", null, new RGBA(1, 1, 1, 0.5f)));
            cards.Add(b);
            var look = new CardDef();
            look.Rows.Add(FaceColor("배경색", el, "backgroundColor", "backgroundGradient", "activeBackgroundColor", "activeBackgroundGradient", Css.Rgba(14, 14, 17, 0.72f), Css.Rgba(255, 255, 255, 0.88f), false));
            look.Rows.Add(FaceColor("테두리 색상", el, "borderColor", "borderGradient", "activeBorderColor", "activeBorderGradient", Css.Rgba(255, 255, 255, 0.14f), Css.Rgba(255, 255, 255, 0.14f), false));
            look.Rows.Add(Num("bw", "테두리 두께", "borderWidth", 1, "px", el, 0, 100));
            look.Rows.Add(Num("br", "라운딩", "borderRadius", 4, "px", el, 0, 500));
            PixelRows(look, el);
            cards.Add(look);
        }

        /// <summary>화면 위치 + 모니터 비율이면 높이를 모니터 비율에 맞춰요.</summary>
        static void FitCursorAspect(Dictionary<string, object> el)
        {
            if (!CursorLocked(el)) return;
            float w = J.Num(el, "width", 120);
            el["height"] = (double)Mathf.Round(w / CursorInput.Aspect);
        }

        static bool CursorLocked(Dictionary<string, object> el)
        {
            return el != null && J.Str(el, "mode", "position") != "motion" && J.Str(el, "aspect", "locked") != "free";
        }

        void BuildNoteCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var a = new CardDef();
            a.Rows.Add(Tog("노트 효과 표시", "noteEffectEnabled", true, el));
            a.Rows.Add(Tog("Y축 자동 보정", "noteAutoYCorrection", true, el));
            if (J.Bool(el, "noteAutoYCorrection", true)) a.Rows.Add(Tog("키뷰어마다 따로 맞추기", "noteAutoYNear", false, el));
            cards.Add(a);

            var b = new CardDef();
            b.Rows.Add(new Row
            {
                Kind = RK.XY, Id = "noff", Label = "오프셋",
                GetN = () => J.Num(el, "noteOffsetX", 0), SetN = v => { el["noteOffsetX"] = Round(v); Changed(); },
                GetN2 = () => J.Num(el, "noteOffsetY", 0), SetN2 = v => { el["noteOffsetY"] = Round(v); Changed(); },
            });
            var nw = Num("nw", "노트 넓이", "noteWidth", 0, "px", el, 1, 2000);
            nw.GetN = () => J.Num(el, "noteWidth", J.Num(el, "width", 60));
            b.Rows.Add(nw);
            b.Rows.Add(Drop("노트 정렬", "noteAlignment", "center", el, Opts("왼쪽", "left", "중앙", "center", "오른쪽", "right")));
            cards.Add(b);

            cards.Add(OwnNoteCard(el));

            var c = new CardDef();
            c.Rows.Add(new Row { Kind = RK.ColorRow, Label = "노트 색상", Overlay = true, Track = true, Acc = active => CAcc.Note(el) });
            c.Rows.Add(Num("nop", "노트 불투명도", "noteOpacity", 80, "%", el, 0, 100));
            c.Rows.Add(SubBtn("노트 이미지", SubPop.NoteImage));
            var nb = SingleColor("테두리 색상", el, "noteBorderColor", "noteBorderGradient", RGBA.White);
            nb.NoAngle = true; nb.ExtraIcon = "square";
            nb.Extra = () => OpenDropdown(new Rect(Ui.Mouse.x - 100 * K, Ui.Mouse.y + 10 * K, 110 * K, 92 * K), Opts("전체", "all", "좌우", "vertical", "상하", "horizontal"), v => { el["noteBorderSide"] = v; Changed(); });
            c.Rows.Add(nb);
            c.Rows.Add(Num("nbw", "테두리 두께", "noteBorderWidth", 0, "px", el, 0, 20));
            c.Rows.Add(Num("nbr", "노트 라운딩", "noteBorderRadius", 4, "px", el, 0, 100));
            cards.Add(c);

            var d = new CardDef();
            d.Rows.Add(Tog("글로우 효과", "noteGlowEnabled", false, el));
            var gc = SingleColor("글로우 색상", el, "noteGlowColor", "noteGlowGradient", RGBA.White, () =>
            {
                RGBA col;
                return Css.TryParseColor(J.Str(el, "noteColor"), out col) ? col : RGBA.White;
            });
            gc.Overlay = gc.Track = true; gc.ExtraIcon = "link";
            gc.ExtraOn = () => J.Raw(el, "noteGlowColor") == null;
            gc.Extra = () =>
            {
                if (J.Raw(el, "noteGlowColor") == null) { RGBA col; el["noteGlowColor"] = Css.TryParseColor(J.Str(el, "noteColor"), out col) ? ColorString(col) : "#FFFFFF"; Toast("글로우 색을 따로 정해요"); }
                else { el.Remove("noteGlowColor"); Toast("글로우 색이 노트 색을 따라가요"); }
                Changed();
            };
            d.Rows.Add(gc);
            d.Rows.Add(Num("gs", "글로우 범위", "noteGlowSize", 10, "px", el, 0, 50));
            d.Rows.Add(Num("go", "글로우 불투명도", "noteGlowOpacity", 70, "%", el, 0, 100));
            cards.Add(d);
        }

        void BuildCounterCards(List<CardDef> cards, Dictionary<string, object> el, bool stat)
        {
            Func<Dictionary<string, object>> cs = () => CounterW(el); // 쓰는 곳 (눌림 상태면 눌렀을 때 값)
            var a = new CardDef();
            if (!stat)
                a.Rows.Add(new Row
                {
                    Kind = RK.Segment, Label = "상태", Options = Opts("기본", "idle", "눌림", "active"),
                    GetS = () => activeState ? "active" : "idle", SetS = v => activeState = v == "active",
                });
            a.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "카운터 표시",
                GetB = () => J.Bool(CounterR(el), "enabled", true),
                SetB = v => { cs()["enabled"] = v; Changed(); },
            });
            if (!stat) a.Rows.Add(CountRow());
            cards.Add(a);

            var b = new CardDef();
            b.Rows.Add(new Row { Kind = RK.Dropdown, Label = "배치 영역", Options = Opts("내부", "inside", "외부", "outside"), GetS = () => J.Str(CounterR(el), "placement", "inside"), SetS = v => { cs()["placement"] = v; Changed(); } });
            b.Rows.Add(new Row { Kind = RK.Dropdown, Label = "정렬 방향", Options = Opts("상단", "top", "하단", "bottom", "좌측", "left", "우측", "right"), GetS = () => J.Str(CounterR(el), "align", "bottom"), SetS = v => { cs()["align"] = v; Changed(); } });
            b.Rows.Add(new Row { Kind = RK.Dropdown, Label = "정렬 방식", Options = Opts("중앙", "center", "양끝", "between"), GetS = () => J.Str(CounterR(el), "alignMode", "center"), SetS = v => { cs()["alignMode"] = v; Changed(); } });
            b.Rows.Add(new Row { Kind = RK.Number, Id = TextAct ? "acgap" : "cgap", Label = "간격", Suffix = "px", GetN = () => J.Num(CounterR(el), "gap", 4), SetN = v => { cs()["gap"] = Round(v); Changed(); } });
            cards.Add(b);

            var c = new CardDef();
            c.Rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "채우기", Stateful = !stat,
                Acc = active => CAcc.CounterFill(el, active && !stat),
            });
            cards.Add(c);

            var d = new CardDef();
            d.Rows.Add(FontBtn("폰트", true));
            d.Rows.Add(new Row { Kind = RK.Number, Id = TextAct ? "acfs" : "cfs", Label = "폰트 크기", Suffix = "px", GetN = () => J.Num(CounterR(el), "fontSize", 11), SetN = v => { cs()["fontSize"] = Round(Mathf.Clamp(v, 1, 300)); Changed(); } });
            d.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "폰트 굵기", Options = Opts("100", "100", "200", "200", "300", "300", "400", "400", "500", "500", "600", "600", "700", "700", "800", "800", "900", "900"),
                GetS = () => Fmt(J.Num(CounterR(el), "fontWeight", 500)),
                SetS = v => { cs()["fontWeight"] = double.Parse(v, CultureInfo.InvariantCulture); if (!J.BoolOpt(cs(), "fontBold").HasValue) cs()["fontBold"] = false; Changed(); },
            });
            d.Rows.Add(new Row { Kind = RK.FontStyle, Label = "폰트 스타일", Id = "counter" });
            AddTextLine(d.Rows, el, true);
            d.Rows.Add(TextShadowToggle(el, true));
            d.Rows.Add(SubBtn("숫자 그림자", SubPop.CounterShadow));
            cards.Add(d);

            if (TextAct && CounterSettings.Merged(J.Raw(el, "counter")) != null)
                d.Rows.Add(new Row
                {
                    Kind = RK.Button, Label = "누르기 전과 같게", Suffix = "초기화",
                    Click = () => { CloseSub(); Sub(el, "counter").Remove("active"); Changed(); Toast("누르기 전 카운터 설정을 그대로 써요 (색은 그대로)"); },
                });

            var e = new CardDef();
            e.Rows.Add(new Row { Kind = RK.Toggle, Label = "카운터 모션", GetB = () => J.Bool(J.Obj(J.Obj(el, "counter"), "animation"), "enabled", false), SetB = v => { Sub(Sub(el, "counter"), "animation")["enabled"] = v; Changed(); } });
            e.Rows.Add(SubBtn("모션 설정", SubPop.Motion));
            cards.Add(e);
        }

        void BuildCamCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            BuildTransformCard(cards, el);
            if (CamRef.IsPuppet(el)) { BuildPuppetCards(cards, el); BuildCamCrop(cards, el); return; } // 네모 외곽선·그림자는 캐릭터에 안 어울려서 뺐어요
            var a = new CardDef();
            bool video = CamRef.IsVideo(el), screen = CamRef.IsScreen(el);
            if (video) BuildVideoRows(a, el);
            if (screen) BuildMonitorRows(a, el);
            var devs = video || screen ? new string[0] : CamManager.DeviceNames();
            var lv = new List<string> { "기본 캠", "" };
            foreach (var d in devs) { lv.Add(d); lv.Add(d); }
            string curDev = J.Str(el, "device", "") ?? "";
            if (curDev.Length > 0 && Array.IndexOf(devs, curDev) < 0) { lv.Add(Loc.F("{0} (연결 안 됨)", curDev)); lv.Add(curDev); }
            if (!video && !screen) a.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "캠", Options = Opts(lv.ToArray()),
                GetS = () => J.Str(el, "device", "") ?? "", SetS = v => { el["device"] = v; Changed(); },
            });
            if (!screen) a.Rows.Add(new Row
            {
                Kind = RK.Button, Label = "영상 비율", Suffix = "맞추기",
                Click = () =>
                {
                    var tex = CamManager.Get(CamRef.From(el), false);
                    if (tex == null) { Toast(video ? "영상이 아직 안 열렸어요" : "캠 영상이 아직 없어요"); return; }
                    FitToVideo(el, tex);
                    Changed();
                },
            });
            if (!video) a.Rows.Add(Num("copa", "불투명도", "opacity", 100, "%", el, 0, 100));
            cards.Add(a);
            if (video) BuildVideoCards(cards, el);
            BuildCamCrop(cards, el);
            BuildCamShape(cards, el);
        }

        void BuildCamCrop(List<CardDef> cards, Dictionary<string, object> el)
        {
            var c = new CardDef();
            c.Rows.Add(Num("cl", "자르기 왼쪽", "cropLeft", 0, "%", el, 0, 90));
            c.Rows.Add(Num("cr", "자르기 오른쪽", "cropRight", 0, "%", el, 0, 90));
            c.Rows.Add(Num("ct", "자르기 위", "cropTop", 0, "%", el, 0, 90));
            c.Rows.Add(Num("cb", "자르기 아래", "cropBottom", 0, "%", el, 0, 90));
            cards.Add(c);
            var f = new CardDef();
            f.Rows.Add(Tog("좌우 반전", "flipX", false, el));
            f.Rows.Add(Tog("상하 반전", "flipY", false, el));
            cards.Add(f);
        }

        void BuildCamShape(List<CardDef> cards, Dictionary<string, object> el)
        {
            // 모양: 라운딩·외곽선·그림자 (이 모드 전용)
            var g = new CardDef();
            g.Rows.Add(Num("crad", "라운딩", "radius", 0, "px", el, 0, 500));
            g.Rows.Add(Num("cbw", "외곽선 두께", "borderWidth", 0, "px", el, 0, 50));
            g.Rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "외곽선 색", Overlay = true,
                // 단색 또는 그라데이션 (borderGradient). 두께는 안 건드려요 (0이면 안 보이는 게 맞아요)
                Acc = _ => new CAcc(el, "borderColor", "borderGradient", RGBA.White, null, null, null),
            });
            cards.Add(g);
            cards.Add(DropCard(el, "shadow", "csh"));
        }

        /// <summary>그림자 카드 (캠·영상·모니터 화면, 이미지). 이미지는 켰을 때만 나머지 줄이 나와요.</summary>
        CardDef DropCard(Dictionary<string, object> el, string key, string id)
        {
            Func<Dictionary<string, object>> sh = () =>
            {
                var o = J.Obj(el, key);
                if (o == null) { o = new Dictionary<string, object> { { "enabled", false }, { "color", "rgba(0, 0, 0, 0.5)" }, { "offsetX", 0.0 }, { "offsetY", 4.0 }, { "blur", 12.0 } }; el[key] = o; }
                return o;
            };
            var h = new CardDef();
            h.Rows.Add(new Row { Kind = RK.Toggle, Label = "그림자", GetB = () => { var o = J.Obj(el, key); return o != null && J.Bool(o, "enabled", true); }, SetB = v => { sh()["enabled"] = v; Changed(); } });
            if (key != "shadow" && !(J.Obj(el, key) != null && J.Bool(J.Obj(el, key), "enabled", true))) return h;
            h.Rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "그림자 색", Overlay = true,
                Acc = _ => CAcc.CustomG(
                    () => Css.ParseOr(J.Str(J.Obj(el, key), "color"), new RGBA(0, 0, 0, 0.5f)),
                    scol => { var o = sh(); o["color"] = ColorString(scol); o.Remove("gradient"); o["enabled"] = true; Changed(); },
                    () => Gradient.Parse(J.Raw(J.Obj(el, key), "gradient")),
                    sgr => { var o = sh(); o["gradient"] = GradToJson(sgr); o["color"] = ColorString(sgr.Stops[0].Color); o["enabled"] = true; Changed(); }),
            });
            h.Rows.Add(new Row
            {
                Kind = RK.XY, Id = id + "pos", Label = "그림자 위치",
                GetN = () => J.Num(J.Obj(el, key), "offsetX", 0), SetN = v => { var o = sh(); o["offsetX"] = Round(Mathf.Clamp(v, -200, 200)); o["enabled"] = true; Changed(); },
                GetN2 = () => J.Num(J.Obj(el, key), "offsetY", 4), SetN2 = v => { var o = sh(); o["offsetY"] = Round(Mathf.Clamp(v, -200, 200)); o["enabled"] = true; Changed(); },
            });
            h.Rows.Add(new Row { Kind = RK.Number, Id = id + "b", Label = "그림자 흐림", Suffix = "px", GetN = () => J.Num(J.Obj(el, key), "blur", 12), SetN = v => { var o = sh(); o["blur"] = Round(Mathf.Clamp(v, 0, 100)); o["enabled"] = true; Changed(); } });
            return h;
        }

        void BuildSpriteCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            BuildTransformCard(cards, el);
            BuildAttachCard(cards, el);
            bool text = TextStyle(el) != null;
            if (text) BuildTextCards(cards, el);
            var a = new CardDef();
            a.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "기준점",
                Options = Opts("가운데", "0.5,0.5", "왼쪽 위", "0,0", "위", "0.5,0", "오른쪽 위", "1,0", "왼쪽", "0,0.5", "오른쪽", "1,0.5", "왼쪽 아래", "0,1", "아래", "0.5,1", "오른쪽 아래", "1,1"),
                GetS = () => { var p = J.Obj(el, "pivot"); return Fmt(J.Num(p, "x", 0.5f)) + "," + Fmt(J.Num(p, "y", 0.5f)); },
                SetS = v => { var parts = v.Split(','); var p = Sub(el, "pivot"); p["x"] = double.Parse(parts[0], CultureInfo.InvariantCulture); p["y"] = double.Parse(parts[1], CultureInfo.InvariantCulture); Changed(); },
            });
            a.Rows.Add(Drop("동작", "activation", "whileHeld", el, Opts("누르는 동안", "whileHeld", "누를 때 한 번", "onPress")));
            a.Rows.Add(Num("tms", "전환 시간", "transitionMs", 0, "ms", el, 0, 1000));
            a.Rows.Add(Num("pms", "재생 시간", "pressDurationMs", 300, "ms", el, 1, 5000));
            cards.Add(a);
            var b = new CardDef();
            b.Rows.Add(SubBtn("이미지·포즈", SubPop.Sprite));
            if (TextStyle(el) == null && !string.IsNullOrEmpty(J.Str(el, "baseImage"))) b.Rows.Add(new Row { Kind = RK.Button, Label = "누끼 따기", Suffix = "열기", Click = () => OpenNukki(el, sub == SubPop.Sprite ? spritePose : -1) });
            b.Rows.Add(new Row { Kind = RK.Button, Label = "그리기·자르기", Suffix = "열기", Click = () => OpenPaint(el, sub == SubPop.Sprite ? spritePose : -1) });
            if (!Multi) b.Rows.Add(new Row { Kind = RK.Button, Label = "키로 쓰기", Suffix = "키로 만들기", Click = () => SpriteToKey(el) });
            cards.Add(b);
            // 이미지 보정
            var c = new CardDef();
            c.Rows.Add(Num("irad", "라운딩", "imageRadius", 0, "px", el, 0, 1000));
            c.Rows.Add(Num("ibri", "밝기", "imageBrightness", 100, "%", el, 0, 200));
            c.Rows.Add(Num("icon", "대비", "imageContrast", 100, "%", el, 0, 200));
            c.Rows.Add(Num("isat", "채도", "imageSaturation", 100, "%", el, 0, 200));
            c.Rows.Add(Num("ihue", "색조", "imageHue", 0, "°", el, -180, 180));
            c.Rows.Add(Num("iopa", "불투명도", "imageOpacity", 100, "%", el, 0, 100));
            c.Rows.Add(Tog("좌우 반전", "imageFlipX", false, el));
            c.Rows.Add(Tog("상하 반전", "imageFlipY", false, el));
            cards.Add(c);
            if (text) return; // 텍스트는 외곽선이 위에 있어요
            // 그림 모양을 따라가는 외곽선
            var o = new CardDef();
            o.Rows.Add(Num("iolw", "외곽선 두께", "imageOutlineWidth", 0, "px", el, 0, 100));
            o.Rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "외곽선 색", Overlay = true,
                Acc = _ => new CAcc(el, "imageOutlineColor", "imageOutlineGradient", RGBA.White, null, null, null),
            });
            cards.Add(o);
            cards.Add(DropCard(el, "imageShadow", "ish")); // 그림 모양을 따라가는 그림자
        }

        // ── 패널 그리기 ──
        void DrawPanel(Event e)
        {
            var panel = Ui.R(PanelX, TitleH, PanelW, BarY - TitleH);
            if (layerPage)
            {
                Ui.Fill(panel, Ui.PanelBg);
                Ui.Fill(Ui.R(PanelX, TitleH, 1, BarY - TitleH), Ui.Hex("#232325"));
                DrawLayerPage(e);
                return;
            }
            var el = El();
            if (el == null) { selKind = -1; return; }
            Ui.Fill(panel, Ui.PanelBg);
            Ui.Fill(Ui.R(PanelX, TitleH, 1, BarY - TitleH), Ui.Hex("#232325"));
            if (fontPage) { DrawFontPage(e, el); return; }

            // 머리: 이름 + 연필 / 레이어 + 패널 접기
            if (findKind != selKind) { findKind = selKind; if (findQuery.Length > 0) FindClear(); }
            bool finding = Finding, wideFind = findQuery.Length > 0 || GUI.GetNameOfFocusedControl() == FindCtl;
            string name = Ui.Fit(Multi ? "다중 선택" : SelName(), 14, true, wideFind ? 38 : 72); // 적는 동안은 검색 칸을 넓게
            float nw = Ui.TextWidth(name, 14, true);
            Ui.Text(Ui.R(675 + DX, 42, nw + 4, 22), name, 14, Ui.Value, TextAnchor.MiddleLeft, true);
            float findX = 681 + DX + nw;
            if (wideFind) { }
            else if (Multi) { string cnt = "(" + sel.Count + ")"; Ui.Text(Ui.R(681 + DX + nw, 42, 40, 22), cnt, 13, Ui.Dim); findX += Ui.TextWidth(cnt, 13, false) + 8; }
            else { findX += 20; Ui.IconAt(Ui.R(679 + DX + nw, 46, 13, 13), "pencil", Ui.Dim); }
            DrawFindBox(e, findX, 838 + DX);
            finding = Finding;
            Ui.IconAt(Ui.R(845 + DX, 45, 16, 16), "layers", Ui.Icon);
            var pt = Ui.R(869 + DX, 42, 22, 22);
            Ui.IconAt(Ui.R(872 + DX, 45, 16, 16), "panel", Ui.Icon);
            if (Ui.Click(pt)) panelOpen = false;
            if (Ui.Click(Ui.R(842 + DX, 42, 22, 22))) { layerPage = true; CloseSub(); }

            // 탭
            var tabs = PanelTabs();
            propTab = Mathf.Clamp(propTab, 0, tabs.Length - 1);
            Ui.Box(Ui.R(674 + DX, 78, 216, 30), Ui.Card, 8);
            float tw = 212f / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var r = Ui.R(676 + DX + i * tw, 80, tw, 26);
                bool tabOn = i == propTab && !finding; // 찾는 동안은 모든 탭에서
                if (tabOn) Ui.Box(r, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                Ui.Text(r, tabs[i], 12, tabOn ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, tabOn);
                if (Ui.Click(r) && !tabOn) { CommitEditIfAny(); propTab = i; FindClear(); finding = false; }
            }

            // 내용 (스크롤)
            var clip = Ui.R(PanelX + 1, 114, PanelW - 1, BarY - 114);
            if (e.type == EventType.ScrollWheel && clip.Contains(e.mousePosition) && !Ui.Blocked)
            {
                panelScroll = Mathf.Clamp(panelScroll + e.delta.y * 18f, 0, Mathf.Max(0, panelContentH - (BarY - 114) + 10));
                e.Use();
            }
            var cards = PanelCards(e, el, finding, tabs[propTab]);
            GUI.BeginClip(clip);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - clip.x;
            Ui.Oy = wy - clip.y - panelScroll * K;
            clipOrigin = new Vector2(clip.x, clip.y);
            float y = 114;
            foreach (var card in cards)
            {
                if (card.Title != null) { Ui.Text(Ui.R(680 + DX, y - 2, 200, 18), card.Title, 11, Ui.Dim); y += 18; }
                float h = RowsH(card.Rows);
                Ui.Box(Ui.R(674 + DX, y, 216, h), Ui.Card, 9);
                float ry = y + 4;
                foreach (var row in card.Rows) { DrawRow(row, 674 + DX, ry, 216, el); ry += RowH(row); }
                y += h + 12;
            }
            if (finding && cards.Count == 0) Ui.Text(Ui.R(674 + DX, 122, 216, 40), "맞는 기능이 없어요", 12, Ui.Dim, TextAnchor.MiddleCenter);
            panelContentH = y - 114;
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;
        }

        Vector2 clipOrigin; // 클립 안 좌표 → 화면 좌표 (팝업 위치용)

        Rect ToScreen(Rect local) { return new Rect(local.x + clipOrigin.x, local.y + clipOrigin.y, local.width, local.height); }

        void DrawRow(Row row, float x, float y, float w, Dictionary<string, object> el)
        {
            float right = x + w - 10;
            if (row.Kind != RK.Segment) Ui.Text(Ui.R(x + 10, y, 120, 32), row.Label, 12.5f, Ui.Label);
            switch (row.Kind)
            {
                case RK.AlignIcons: DrawAlignIcons(row, x, y, w); break;
                case RK.Toggle:
                    {
                        var r = Ui.R(right - 28, y + 8.5f, 28, 15);
                        bool v = row.GetB();
                        Ui.Toggle(r, v);
                        if (Ui.Click(Ui.R(right - 34, y + 4, 36, 24))) row.SetB(!v);
                        break;
                    }
                case RK.Number:
                    {
                        float pw = 54, nv = SlideNow(row.Id, row.GetN());
                        SlideBar(row.Id, x + 14, y + 35, w - 28, nv, RangeFor(row, false), row.SetN, row.OnRelease);
                        if (row.IconName != null)
                        {
                            var pr = Ui.R(right - pw, y + 5, pw, 22);
                            Ui.Box(pr, Ui.Pill, 6);
                            Ui.IconAt(Ui.R(right - pw + 5, y + 10, 11, 11), row.IconName, Ui.Dim);
                            ValueField(row.Id, Ui.R(right - pw + 14, y + 5, pw - 14, 22), FmtM(nv, row.Suffix), row.SetN, false);
                        }
                        else ValueField(row.Id, Ui.R(right - pw, y + 5, pw, 22), FmtM(nv, row.Suffix), row.SetN, true);
                        break;
                    }
                case RK.XY:
                    {
                        bool wh = row.Suffix == "WH";
                        string a = wh ? "W" : "X", b = wh ? "H" : "Y";
                        Action<float> set2 = wh ? row.SetN2 : v => row.SetN2(Up(v));
                        float v1 = SlideNow(row.Id + "1", row.GetN()), v2 = SlideNow(row.Id + "2", wh ? row.GetN2() : Up(row.GetN2()));
                        Ui.Text(Ui.R(x + 11, y + 28, 12, 14), a, 10, Ui.Dim);
                        Ui.Text(Ui.R(x + 11, y + 44, 12, 14), b, 10, Ui.Dim);
                        SlideBar(row.Id + "1", x + 28, y + 35, w - 42, v1, RangeFor(row, false), row.SetN);
                        SlideBar(row.Id + "2", x + 28, y + 51, w - 42, v2, RangeFor(row, true), set2);
                        var r2 = Ui.R(right - 56, y + 5, 56, 22);
                        var r1 = Ui.R(right - 118, y + 5, 56, 22);
                        Ui.Box(r1, Ui.Pill, 6); Ui.Box(r2, Ui.Pill, 6);
                        Ui.Text(Ui.R(right - 113, y + 5, 12, 22), a, 11, Ui.Dim);
                        Ui.Text(Ui.R(right - 51, y + 5, 12, 22), b, 11, Ui.Dim);
                        ValueField(row.Id + "1", Ui.R(right - 102, y + 5, 40, 22), FmtM(v1), row.SetN, false);
                        ValueField(row.Id + "2", Ui.R(right - 40, y + 5, 40, 22), FmtM(v2), set2, false);
                        break;
                    }
                case RK.Dropdown:
                    {
                        string cur = row.GetS();
                        string shown = cur;
                        foreach (var o in row.Options) if (o.Value == cur) shown = o.Key;
                        float tw = Mathf.Max(54, Mathf.Min(Ui.TextWidth(shown, 12, true) + 30, w - 30 - Ui.TextWidth(row.Label, 12.5f, false))); // 이름이 길어도 왼쪽 글자를 안 덮게
                        var r = Ui.R(right - tw, y + 5, tw, 22);
                        Ui.Box(r, Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6);
                        Ui.TextFit(Ui.R(right - tw + 8, y + 5, tw - 26, 22), shown, 12, Ui.Value, TextAnchor.MiddleLeft, true);
                        Ui.IconAt(Ui.R(right - 16, y + 12, 9, 9), "chevron", Ui.Dim);
                        if (Ui.Click(r))
                        {
                            var sr = ToScreen(r);
                            float h = (row.Options.Count * 28 + 8) * K;
                            float top = sr.yMax + 4 * K;
                            if (top + h > wy + BarY * K) top = sr.y - h - 4 * K;
                            var set = row.SetS;
                            OpenDropdown(new Rect(sr.xMax - Mathf.Max(sr.width, 120 * K), top, Mathf.Max(sr.width, 120 * K), h), row.Options, set);
                        }
                        break;
                    }
                case RK.ColorRow:
                    {
                        var sw = Ui.R(right - 22, y + 5, 22, 22);
                        var acc = row.Acc(activeState && row.Stateful);
                        DrawSwatch(sw, acc.Get(), acc.GetG());
                        if (row.ExtraIcon != null)
                        {
                            var ex = Ui.R(right - 48, y + 5, 22, 22);
                            bool on = row.ExtraOn != null && row.ExtraOn();
                            Ui.Box(ex, on ? Ui.Hex("#3a2f5c") : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                            Ui.IconAt(Ui.R(right - 43, y + 10, 12, 12), row.ExtraIcon, on ? Ui.Accent : Ui.Icon);
                            if (Ui.Click(ex)) row.Extra();
                        }
                        if (Ui.Click(sw)) OpenColorPicker(ToScreen(sw), row);
                        break;
                    }
                case RK.Button:
                    {
                        var r = Ui.R(right - 56, y + 5, 56, 22);
                        bool on = row.SubTarget != SubPop.None && sub == row.SubTarget;
                        Ui.Box(r, Ui.Hover(r) || on ? Ui.Hex("#38383b") : Ui.Hex("#303032"), 6, on ? Ui.Accent : (Color?)null, on ? 1.2f : 0);
                        Ui.Text(r, string.IsNullOrEmpty(row.Suffix) ? "설정하기" : row.Suffix, 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
                        if (Ui.Click(r)) { lastBtnRect = ToScreen(r); row.Click(); }
                        break;
                    }
                case RK.Count:
                    {
                        string shown = row.GetS();
                        float cw = editId == row.Id ? 78 : Mathf.Max(54, Ui.TextWidth(shown, 12, true) + 14);
                        ValueField(row.Id, Ui.R(right - cw, y + 5, cw, 22), shown, null, true, row.SetS);
                        break;
                    }
                case RK.TextIn:
                    {
                        float bw = row.Wide > 0 ? row.Wide : 54;
                        var r = Ui.R(right - bw, y + 5, bw, 22);
                        Ui.Box(r, Ui.Pill, 6);
                        TextField(row.Id, r, row.GetS(), row.SetS, row.Placeholder != null ? row.Placeholder() : null);
                        break;
                    }
                case RK.KeyMap:
                    {
                        if (row.Id == "multi") { DrawMultiKeyMap(right, y); break; }
                        string name = capturing ? "키 입력…" : SelName();
                        float tw = Mathf.Max(22, Ui.TextWidth(name, 12, true) + 14);
                        var r = Ui.R(right - tw, y + 5, tw, 22);
                        Ui.Box(r, capturing ? Ui.Hex("#3a2f5c") : Ui.Pill, 6, capturing ? Ui.Accent : (Color?)null, capturing ? 1 : 0);
                        Ui.Text(r, name, 12, Ui.Value, TextAnchor.MiddleCenter, true);
                        if (Ui.Click(r)) StartCapture();
                        break;
                    }
                case RK.FontStyle:
                    {
                        var target = row.Id == "counter" ? CounterR(el) : el;
                        string[] keys = { "fontBold", "fontItalic", "fontUnderline", "fontStrikethrough" };
                        string[] marks = { "B", "I", "U", "S" };
                        for (int i = 0; i < 4; i++)
                        {
                            var r = Ui.R(right - 96 + i * 24, y + 5, 22, 22);
                            bool def = i == 0 && row.Id != "counter";
                            bool ta = row.Id != "counter" && TextAct;
                            bool on = J.Bool(target, ta ? TextKey(el, keys[i]) : keys[i], def);
                            if (on) Ui.Box(r, Ui.TabSel, 5);
                            Ui.Text(r, marks[i], 12, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, i == 0);
                            if (i == 2) Ui.Fill(Ui.R(right - 96 + i * 24 + 7, y + 21, 8, 1), on ? Ui.Value : Ui.Dim);
                            if (i == 3) Ui.Fill(Ui.R(right - 96 + i * 24 + 6, y + 16, 10, 1), on ? Ui.Value : Ui.Dim);
                            if (Ui.Click(r)) { (row.Id == "counter" ? CounterW(el) : el)[ta ? KeyStyle.ActiveName(keys[i]) : keys[i]] = !on; Changed(); }
                        }
                        break;
                    }
                case RK.Segment:
                    {
                        var r = Ui.R(x + 8, y + 4, w - 16, 24);
                        Ui.Box(r, Ui.Hex("#1b1b1d"), 6);
                        float sw = (w - 20) / row.Options.Count;
                        string cur = row.GetS();
                        for (int i = 0; i < row.Options.Count; i++)
                        {
                            var sr = Ui.R(x + 10 + i * sw, y + 6, sw, 20);
                            bool on = row.Options[i].Value == cur;
                            if (on) Ui.Box(sr, Ui.TabSel, 5, Ui.TabSelBorder, 1);
                            Ui.Text(sr, Loc.F("{0} 상태", Loc.T(row.Options[i].Key)), 11.5f, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                            if (Ui.Click(sr)) row.SetS(row.Options[i].Value);
                        }
                        break;
                    }
            }
        }

        static Texture2D checker;
        struct SwatchKey : IEquatable<SwatchKey>
        {
            public int Size; public float R, G, B, A; public string Grad;
            public bool Equals(SwatchKey o) { return Size == o.Size && R == o.R && G == o.G && B == o.B && A == o.A && Grad == o.Grad; }
            public override bool Equals(object o) { return o is SwatchKey && Equals((SwatchKey)o); }
            public override int GetHashCode() { unchecked { return (((R.GetHashCode() * 31 + G.GetHashCode()) * 31 + B.GetHashCode()) * 31 + A.GetHashCode()) * 31 + Size + (Grad != null ? Grad.GetHashCode() : 0); } }
        }
        readonly Dictionary<SwatchKey, Texture2D> swatchCache = new Dictionary<SwatchKey, Texture2D>();

        /// <summary>DM Note 색 칸: 잔 체크무늬 위에 색(그라데이션은 각도대로), 둥근 모서리 + 옅은 테두리.</summary>
        void DrawSwatch(Rect r, RGBA c, Gradient g)
        {
            if (Event.current.type != EventType.Repaint) return;
            int size = Mathf.Max(8, Mathf.RoundToInt(r.width));
            var key = g != null ? new SwatchKey { Size = size, Grad = GradKey(g) } : new SwatchKey { Size = size, R = c.R, G = c.G, B = c.B, A = c.A };
            Texture2D tex;
            if (!swatchCache.TryGetValue(key, out tex))
            {
                if (swatchCache.Count > 96) { foreach (var t in swatchCache.Values) if (t != null) Destroy(t); swatchCache.Clear(); }
                var cv = new Canvas(size, size);
                float rad = size * 0.27f, cell = Mathf.Max(2f, size / 6f);
                var light = new PRGBA(0.80f, 0.80f, 0.81f, 1f);
                var dark = new PRGBA(0.56f, 0.56f, 0.58f, 1f);
                var edge = new PRGBA(1f * 0.16f, 1f * 0.16f, 1f * 0.16f, 0.16f);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Sdf.RoundRect(x + 0.5f, y + 0.5f, 0, 0, size, size, rad);
                        float cov = Sdf.Cov(d);
                        if (cov <= 0) continue;
                        bool even = ((int)(x / cell) + (int)(y / cell)) % 2 == 0;
                        var bg = even ? light : dark;
                        PRGBA paint = g != null ? g.At(x + 0.5f, y + 0.5f, size, size) : PRGBA.From(c);
                        float k = 1 - paint.A;
                        var px = new PRGBA(paint.R + bg.R * k, paint.G + bg.G * k, paint.B + bg.B * k, 1f);
                        cv.Over(x, y, px, cov);
                        float ring = Mathf.Max(0, cov - Sdf.Cov(d + 1f));
                        if (ring > 0) cv.Over(x, y, edge, ring);
                    }
                tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.LoadRawTextureData(cv.ToRgba32(true));
                tex.Apply(false, true);
                swatchCache[key] = tex;
            }
            GUI.DrawTexture(new Rect(r.x, r.y, size, size), tex);
        }

        static string GradKey(Gradient g)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(g.Angle).Append(':');
            foreach (var st in g.Stops) sb.Append(st.Pos).Append('=').Append(st.Color.ToString()).Append(';');
            return sb.ToString();
        }

        static void EnsureChecker()
        {
            if (checker != null) return;
            checker = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var b = new byte[8 * 8 * 4];
            for (int i = 0; i < 64; i++) { int x = i % 8, yy = i / 8; byte v = (byte)(((x / 4 + yy / 4) % 2 == 0) ? 204 : 143); b[i * 4] = v; b[i * 4 + 1] = v; b[i * 4 + 2] = v; b[i * 4 + 3] = 255; }
            checker.LoadRawTextureData(b);
            checker.filterMode = FilterMode.Point;
            checker.wrapMode = TextureWrapMode.Repeat;
            checker.Apply(false, true);
        }

        /// <summary>
        /// 화면에 보여 주는 Y는 위가 플러스. 저장은 DM Note처럼 아래가 플러스라서 보여 줄 때와 적을 때만 뒤집어요.
        /// </summary>
        static float Up(float v) { return v == 0 ? 0 : -v; }

        // ── 숫자·글자 입력 ──
        void ValueField(string id, Rect r, string shown, Action<float> set, bool drawBox, Action<string> setText = null)
        {
            if (drawBox) Ui.Box(r, editId == id ? Ui.PillHover : (Ui.Hover(r) ? Ui.PillHover : Ui.Pill), 6, editId == id ? Ui.Accent : (Color?)null, editId == id ? 1 : 0);
            if (editId == id)
            {
                DrawEditField(r);
                return;
            }
            Ui.Text(r, shown, 12, Ui.Value, TextAnchor.MiddleCenter, true);
            if (Ui.Click(r))
            {
                CommitEditIfAny();
                editId = id;
                string num = shown == "Mixed" ? "" : shown.TrimEnd('x', 'p', '%', '°', 'm', 's', ' ');
                editBuf = num;
                editCommit = setText ?? (s =>
                {
                    float v;
                    string t = s.Replace("px", "").Replace("%", "").Replace("°", "").Replace("ms", "").Replace("s", "").Trim();
                    int colon = t.IndexOf(':'); // 1:23 = 83초
                    float mm, ss;
                    if (colon > 0 && float.TryParse(t.Substring(0, colon), NumberStyles.Float, CultureInfo.InvariantCulture, out mm)
                        && float.TryParse(t.Substring(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out ss)) { set(mm * 60 + ss); return; }
                    if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) set(v);
                });
                focusPending = true;
            }
        }

        void TextField(string id, Rect r, string value, Action<string> set, string placeholder = null)
        {
            if (editId == id) { DrawEditField(r); return; }
            bool usePh = string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(placeholder);
            // 비어 있으면 키 기본 이름을 조금 옅게 보여줘요 (지금 화면에 나오는 글자)
            Ui.TextFit(new Rect(r.x + 6 * K, r.y, r.width - 12 * K, r.height), usePh ? placeholder : value, 12, usePh ? Ui.Dim : Ui.Value, TextAnchor.MiddleCenter);
            if (Ui.Click(r))
            {
                CommitEditIfAny();
                editId = id;
                editBuf = usePh ? placeholder : (value ?? "");
                // 기본 이름을 그대로 두면 저장하지 않아요 (키를 바꾸면 글자도 따라 바뀌게)
                editCommit = usePh ? (v => { if (v != placeholder) set(v); }) : set;
                focusPending = true;
            }
        }

        /// <summary>텍스트를 비워 두면 키에 나오는 기본 글자 (키 이름).</summary>
        string DefaultKeyText()
        {
            if (selKind != 0 || ov.CurrentPreset == null) return null;
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            object slot = keys != null && selIndex < keys.Count ? keys[selIndex] : null;
            var s = slot as string;
            if (s != null) return s.Trim().Length > 0 ? KeyLabels.Display(s.Trim().ToUpperInvariant()) : null;
            var multi = J.Arr(slot, "keys");
            if (multi == null || multi.Count == 0) return null;
            // 여러 키를 묶은 칸은 게임 화면처럼 "/"로 이어요
            var parts = new string[multi.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = KeyLabels.Display(Convert.ToString(multi[i]).Trim().ToUpperInvariant());
            return string.Join("/", parts);
        }

        static GUIStyle editStyle; static int editStyleVer = -1;

        void DrawEditField(Rect r)
        {
            if (editStyle != null && editStyleVer != Ui.FontVersion) editStyle = null;
            if (editStyle == null)
            {
                editStyleVer = Loc.Version;
                editStyle = new GUIStyle(GUI.skin.textField);
                if (Ui.UiFont != null) editStyle.font = Ui.UiFont;
                editStyle.normal.background = null; editStyle.focused.background = null; editStyle.hover.background = null; editStyle.active.background = null;
                editStyle.alignment = TextAnchor.MiddleCenter;
                editStyle.padding = new RectOffset(2, 2, 0, 0);
            }
            editRect = new Rect(GUIUtility.GUIToScreenPoint(r.position), r.size);
            editStyle.fontSize = Mathf.RoundToInt(12 * K);
            editStyle.normal.textColor = editStyle.focused.textColor = Ui.Value;
            GUI.SetNextControlName("dmnk_edit");
            editBuf = GUI.TextField(r, editBuf ?? "", editStyle);
            if (focusPending && Event.current.type == EventType.Repaint) { GUI.FocusControl("dmnk_edit"); focusPending = false; }
        }

        Rect editRect; // 지금 적는 칸 (화면 좌표. 스크롤 영역 안에 있어도 맞게)

        /// <summary>적던 칸 밖 아무 데나 누르면 적용. 그 클릭은 그대로 이어져서 누른 것도 바로 눌려요.</summary>
        void CommitOnClickAway(Event e)
        {
            if (editId == null || focusPending || paint != null || e.type != EventType.MouseDown) return;
            if (!editRect.Contains(GUIUtility.GUIToScreenPoint(e.mousePosition))) CommitEditIfAny();
        }

        void PreEdit(Event e)
        {
            if (editId == null) return;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) { CommitEditIfAny(); e.Use(); }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { CancelEdit(); e.Use(); }
        }

        void CommitEditIfAny()
        {
            if (editId == null) return;
            var commit = editCommit; var buf = editBuf;
            editId = null; editCommit = null;
            GUI.FocusControl(null);
            if (commit != null) commit(buf ?? "");
        }

        void CancelEdit()
        {
            editId = null; editCommit = null;
            GUI.FocusControl(null);
        }

        // ── 키 매핑 입력 ──
        bool captureAppend;
        Action<string> captureCb;   // 다른 용도로 키 받기 (스프라이트 트리거)

        void StartCapture(bool append = false)
        {
            captureAppend = append;
            capturing = true;
            captureFrom = InputHook.Now + 0.25; // 누른 마우스 클릭은 무시
            ov.InputCapture = OnCapture;
        }

        void CancelCapture()
        {
            capturing = false;
            captureAppend = false;
            captureCb = null;
            if (ov != null) ov.InputCapture = null;
        }

        void OnCapture(InputEvent ev)
        {
            if (!capturing || !ev.Down || ev.Time < captureFrom || ev.Labels == null || ev.Labels.Length == 0) return;
            string label = ev.Labels[0];
            bool append = captureAppend;
            var cb = captureCb;
            CancelCapture();
            if (label == "ESCAPE") return;
            if (cb != null) { cb(label); return; }
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null || selKind != 0 || selIndex >= keys.Count) return;
            if (append)
            {
                var list = MapKeys();
                foreach (var k in list) if (string.Equals(k, label, StringComparison.OrdinalIgnoreCase)) { Toast("이미 묶인 키예요"); return; }
                list.Add(label);
                WriteMap(list, MapMatch());
                Toast(Loc.F("{0} 키를 추가했어요", KeyLabels.Display(label)));
                return;
            }
            if (Multi)
            {
                foreach (int i in SelKeyIndices()) if (i < keys.Count) keys[i] = label;
                Changed(false);
                Toast(Loc.F("고른 키 {0}개를 {1}(으)로 바꿨어요", SelKeyIndices().Count, KeyLabels.Display(label)));
                return;
            }
            // 여러 키가 묶인 칸이면 첫 키만 바꿔요
            var cur = MapKeys();
            if (cur.Count > 1) { cur[0] = label; WriteMap(cur, MapMatch()); Toast(Loc.F("첫 키를 {0}(으)로 바꿨어요", KeyLabels.Display(label))); return; }
            keys[selIndex] = label;
            Changed();
            Toast(Loc.F("키를 {0}(으)로 바꿨어요", KeyLabels.Display(label)));
        }

        /// <summary>전역 노트 설정 위에 탭 설정을 덮은 보기용 사전.</summary>
        static Dictionary<string, object> MergedNotes(Dictionary<string, object> g, Dictionary<string, object> t)
        {
            var m = g != null ? new Dictionary<string, object>(g) : new Dictionary<string, object>();
            foreach (var kv in t) if (kv.Value != null) m[kv.Key] = kv.Value;
            return m;
        }

        // ── 노트 설정 팝업 (슬라이더 도구) ──
        int noteTab; // 0 노트, 1 고급

        void DrawNoteSettingsPopup(Event e)
        {
            var root = ov.CurrentPreset.Root;
            // 이 탭에 따로 둔 노트 설정(tabNoteOverrides)이 있으면 그걸 고쳐요 (없는 값은 전역 값을 보여줘요)
            var tabOv = J.Obj(J.Obj(root, "tabNoteOverrides"), Tab);
            bool perTab = tabOv != null && tabOv.Count > 0;
            var gns = J.Obj(root, "noteSettings");
            var ns = perTab ? MergedNotes(gns, tabOv) : gns;
            Func<Dictionary<string, object>> make = () =>
            {
                if (perTab) return tabOv;
                var d = J.Obj(root, "noteSettings"); if (d == null) { d = new Dictionary<string, object>(); root["noteSettings"] = d; } return d;
            };
            Action apply = () => { ov.CurrentPreset.Notes = NoteSettings.Parse(make()); Changed(); };
            float w = 250, h = noteTab == 0 ? 10 + 30 + 8 + 4 * RowNum + RowPlain + 8 + 10 + (perTab ? 22 : 0) : 10 + 30 + 8 + (2 * RowNum + RowPlain + 8) + 8 + (RowNum + RowPlain + 8) + 10;
            // 아래 끝은 고정 (도구 막대 위)
            popRect = Ui.R(560 + DX, BarY - 6 - h, w, h);
            Ui.Box(popRect, Ui.Popup, 12, Ui.PopupBorder, 1);
            float x = (popRect.x - wx) / K, y = (popRect.y - wy) / K;
            // 탭
            Ui.Box(Ui.R(x + 10, y + 10, w - 20, 30), Ui.Hex("#1d1d1f"), 8);
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.R(x + 13 + i * (w - 26) / 2, y + 13, (w - 26) / 2, 24);
                bool on = i == noteTab;
                if (on) Ui.Box(r, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                Ui.Text(r, i == 0 ? "노트" : "고급", 12, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                if (Ui.Click(r) && !on) { CommitEditIfAny(); noteTab = i; return; }
            }
            float cy = y + 48, cw = w - 20;
            if (noteTab == 0)
            {
                bool rev = J.Bool(ns, "reverse", false);
                string topKey = rev ? "reverseFadeTopPx" : "fadeTopPx", botKey = rev ? "reverseFadeBottomPx" : "fadeBottomPx";
                float topDef = rev ? 0 : 50, botDef = rev ? 50 : 0;
                var rows = new[]
                {
                    new Row { Kind = RK.Number, Id = "ns1", Label = "노트 속도", GetN = () => J.Num(ns, "speed", 400), SetN = v => { make()["speed"] = Round(Mathf.Clamp(v, 70, 9999)); apply(); } },
                    new Row { Kind = RK.Number, Id = "ns2", Label = "트랙 높이", Suffix = "px", GetN = () => J.Num(ns, "trackHeight", 300), SetN = v => { make()["trackHeight"] = Round(Mathf.Clamp(v, 20, 2000)); apply(); } },
                    new Row { Kind = RK.Toggle, Label = "노트 거꾸로", GetB = () => J.Bool(ns, "reverse", false), SetB = v => { make()["reverse"] = v; apply(); } },
                    new Row { Kind = RK.Number, Id = rev ? "ns3r" : "ns3", Label = "위쪽 페이드", Suffix = "px", GetN = () => J.Num(ns, topKey, topDef), SetN = v => { make()[topKey] = Round(Mathf.Clamp(v, 0, 500)); apply(); } },
                    new Row { Kind = RK.Number, Id = rev ? "ns7r" : "ns7", Label = "아래쪽 페이드", Suffix = "px", GetN = () => J.Num(ns, botKey, botDef), SetN = v => { make()[botKey] = Round(Mathf.Clamp(v, 0, 500)); apply(); } },
                };
                if (perTab) { Ui.Text(Ui.R(x + 14, cy - 2, cw, 20), "이 탭만 따로 쓰는 노트 설정이에요", 11, Ui.Dim); cy += 22; }
                Ui.Box(Ui.R(x + 10, cy, cw, RowsH(rows)), Ui.Card, 9);
                float ry = cy + 4;
                foreach (var r in rows) { DrawRow(r, x + 10, ry, cw, null); ry += RowH(r); }
                return;
            }
            var adv = new[]
            {
                new Row { Kind = RK.Toggle, Label = "단노트 길이 일관성 유지", GetB = () => J.Bool(ns, "delayedNoteEnabled", false), SetB = v => { make()["delayedNoteEnabled"] = v; apply(); } },
                new Row { Kind = RK.Number, Id = "ns4", Label = "단노트 최소 길이", Suffix = "px", GetN = () => J.Num(ns, "shortNoteMinLengthPx", 30), SetN = v => { make()["shortNoteMinLengthPx"] = Round(Mathf.Clamp(v, 1, 9999)); apply(); } },
                new Row { Kind = RK.Number, Id = "ns5", Label = "단노트 구분 시간", Suffix = "ms", GetN = () => J.Num(ns, "shortNoteThresholdMs", 50), SetN = v => { make()["shortNoteThresholdMs"] = Round(Mathf.Clamp(v, 0, 2000)); apply(); } },
            };
            Ui.Box(Ui.R(x + 10, cy, cw, RowsH(adv)), Ui.Card, 9);
            float ay = cy + 4;
            foreach (var r in adv) { DrawRow(r, x + 10, ay, cw, null); ay += RowH(r); }
            cy += RowsH(adv) + 8;
            Ui.Box(Ui.R(x + 10, cy, cw, RowNum + RowPlain + 8), Ui.Card, 9);
            DrawRow(new Row { Kind = RK.Number, Id = "ns6", Label = "키 표시 지연", Suffix = "ms", GetN = () => J.Num(ns, "keyDisplayDelayMs", 0), SetN = v => { make()["keyDisplayDelayMs"] = Round(Mathf.Clamp(v, 0, 30000)); apply(); } }, x + 10, cy + 4, cw, null);
            double rec = ov.CurrentPreset.Notes.RecommendedKeyDelayMs();
            Ui.Text(Ui.R(x + 20, cy + 4 + RowNum, 120, 32), Loc.F("추천: {0}ms", rec.ToString("0", CultureInfo.InvariantCulture)), 12, Ui.Dim);
            var btn = Ui.R(x + w - 20 - 72, cy + 9 + RowNum, 72, 22);
            Ui.Box(btn, Ui.Hover(btn) ? Ui.PillHover : Ui.Pill, 6);
            Ui.Text(btn, "자동 계산", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            if (Ui.Click(btn)) { CommitEditIfAny(); make()["keyDisplayDelayMs"] = Math.Min(30000, rec); apply(); Toast(Loc.F("키 표시 지연을 {0}ms로 맞췄어요", rec.ToString("0", CultureInfo.InvariantCulture))); }
        }

    }
}
