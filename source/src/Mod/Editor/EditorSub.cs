// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 속성 패널의 [설정하기] 창들 (패널 왼쪽에 붙어서 떠요): 매핑 상세, 그림자, 커스텀 이미지.
    /// DM Note 저장 형식 그대로 써요.
    ///   매핑 상세: keys[tab][i] = "A" 또는 { keys: [..2~8개], match: "any" | "all" }
    ///   그림자: shadow / activeShadow = { enabled, color, offsetX, offsetY, blur }
    ///   이미지: inactiveImage / activeImage (dmnote-local-image://id), idle/activeImageTransform,
    ///          idle/activeImageFit, imageMode, idleTransparent / activeTransparent
    /// </summary>
    public sealed partial class EditorWindow
    {
        public enum SubPop { None, Mapping, Shadow, Image, Sound, Motion, Sprite, TextShadow, CounterShadow, NoteImage }

        SubPop sub;
        Rect subRect;
        float subAnchorY;          // 버튼 위치 (화면 px)
        /// <summary>대기 / 입력: 패널의 기본·눌림 상태와 같은 값 (캔버스의 눌린 모습 미리보기도 같이 바뀌게).</summary>
        bool subActive { get { return activeState; } set { activeState = value; } }
        string mapMatchPending = "any"; // 키가 하나뿐일 때 고른 반응 방식 (둘 이상이 되면 저장)
        Rect lastBtnRect;
        readonly Dictionary<string, Texture2D> previewTex = new Dictionary<string, Texture2D>();

        void OpenSub(SubPop s)
        {
            CommitEditIfAny();
            if (sub == s) { CloseSub(); return; }
            sub = s;
            subAnchorY = lastBtnRect.y;
            mapMatchPending = "any";
            spritePose = -1;
            if (pop != Pop.None) ClosePop();
        }

        void CloseSub()
        {
            if (sub == SubPop.None) return;
            CommitEditIfAny();
            if (captureAppend || captureCb != null) CancelCapture();
            if (pop == Pop.Color || pop == Pop.Dropdown) ClosePop();
            sub = SubPop.None;
        }

        Row SubBtn(string label, SubPop s)
        {
            var row = new Row { Kind = RK.Button, Label = label, SubTarget = s };
            row.Click = () => OpenSub(s);
            return row;
        }

        float SubWidth() { return sub == SubPop.Mapping ? 170 : sub == SubPop.Sprite ? 210 : 190; }

        /// <summary>작은 값 칸 한 줄 (칸 26 + 슬라이더).</summary>
        const float PairH = 44;

        /// <summary>이미지 창에서 미리보기를 뺀 높이 / 미리보기 높이 (창이 낮으면 미리보기를 줄여요).</summary>
        /// <summary>눌림 이미지를 따로 넣은 키는 색을 안 입혀요.</summary>
        static bool TintShown(Dictionary<string, object> el) { return string.IsNullOrEmpty(J.Str(el, "activeImage")); }

        float ImageRest { get { return 10 + 30 + 8 + 8 + 2 * PairH + 4 + (subActive && !NoPress ? 4 * RowPlain + (TintShown(El()) ? RowPlain + RowNum : 0) : 3 * RowPlain) + 8 + 10 - (NoPress ? 38 : 0); } }
        bool NoPress { get { return selKind == 1 || selKind == 4; } } // 눌림 상태가 없는 요소 (KPS 칸·그래프)
        float ImagePv { get { return Mathf.Clamp(WH - 12 - ImageRest, 44, 88); } }

        float SubHeight()
        {
            switch (sub)
            {
                case SubPop.Mapping: return 10 + 30 + 10 + (MapKeys().Count + 1) * 30 + 8 + 10;
                case SubPop.Shadow: return 10 + 30 + 10 + RowPlain + RowXY + RowNum + 8 + 10;
                case SubPop.TextShadow: case SubPop.CounterShadow: return 10 + 2 * RowPlain + RowXY + 8 + 16 + 10;
                case SubPop.Image: return ImageRest + ImagePv;
                case SubPop.Sound: return SoundHeight();
                case SubPop.Motion: return 10 + 2 * RowNum + 2 * RowPlain + 8 + 10;
                case SubPop.Sprite: return SpriteHeight();
                case SubPop.NoteImage: return NoteImageHeight();
            }
            return 0;
        }

        void DrawSub(Event e)
        {
            if (sub == SubPop.None) return;
            if (selKind < 0 || El() == null || !panelOpen || fontPage) { sub = SubPop.None; return; }
            var el = El();
            float w = SubWidth(), h = SubHeight();
            float sx = PanelX - w - 8;
            float sy = (subAnchorY - wy) / K - 40;
            if (TitleH + 6 + h > BarY - 6) sy = Mathf.Max(4, Mathf.Min(TitleH + 6, WH - 6 - h)); // 길면 아래 도구 막대 위까지 써요
            else sy = Mathf.Clamp(sy, TitleH + 6, BarY - 6 - h);
            subRect = Ui.R(sx, sy, w, h);
            Ui.Box(subRect, Ui.Popup, 12, Ui.PopupBorder, 1);
            switch (sub)
            {
                case SubPop.Mapping: DrawMapping(e, el, sx, sy, w); break;
                case SubPop.Shadow: DrawShadow(e, el, sx, sy, w); break;
                case SubPop.TextShadow: DrawTextShadow(el, sx, sy, w, false); break;
                case SubPop.CounterShadow: DrawTextShadow(el, sx, sy, w, true); break;
                case SubPop.Image: DrawImage(e, el, sx, sy, w); break;
                case SubPop.Sound: DrawSound(e, el, sx, sy, w); break;
                case SubPop.Motion: DrawMotion(e, el, sx, sy, w); break;
                case SubPop.Sprite: DrawSprite(e, el, sx, sy, w); break;
                case SubPop.NoteImage: DrawNoteImage(el, sx, sy, w); break;
            }
            // 위에 뜬 색 고르기 등이 겹친 자리는 그쪽 클릭이에요 (여기서 먹으면 그라데이션 전환·팔레트가 안 눌려요)
            if (e.type == EventType.MouseDown && subRect.Contains(e.mousePosition) && !(pop != Pop.None && popRect.Contains(e.mousePosition))) e.Use();
        }

        /// <summary>두 칸 고르기 (대기/입력, 개별/동시).</summary>
        int Seg2(float x, float y, float w, string a, string b, int cur)
        {
            var r = Ui.R(x, y, w, 30);
            Ui.Box(r, Ui.Hex("#1d1d1f"), 8);
            int pick = cur;
            for (int i = 0; i < 2; i++)
            {
                var sr = Ui.R(x + 3 + i * (w - 6) / 2, y + 3, (w - 6) / 2, 24);
                bool on = i == cur;
                if (on) Ui.Box(sr, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                Ui.Text(sr, i == 0 ? a : b, 12, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                if (Ui.Click(sr)) pick = i;
            }
            return pick;
        }

        // ── 매핑 상세 ──
        List<string> MapKeys()
        {
            var list = new List<string>();
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null || selKind != 0 || selIndex >= keys.Count) return list;
            var s = keys[selIndex] as string;
            if (s != null) { if (s.Trim().Length > 0) list.Add(s.Trim()); return list; }
            var multi = J.Arr(keys[selIndex], "keys");
            if (multi != null) foreach (var m in multi) { var ms = m as string; if (!string.IsNullOrEmpty(ms)) list.Add(ms.Trim()); }
            return list;
        }

        string MapMatch()
        {
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null || selIndex >= keys.Count) return mapMatchPending;
            string m = J.Str(keys[selIndex], "match");
            return m ?? mapMatchPending;
        }

        void WriteMap(List<string> list, string match)
        {
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null || selIndex >= keys.Count) return;
            mapMatchPending = match;
            var targets = Multi ? SelKeyIndices() : new List<int> { selIndex };
            foreach (int ti in targets)
            {
                if (ti >= keys.Count) continue;
                if (list.Count == 0) keys[ti] = "";
                else if (list.Count == 1) keys[ti] = list[0];
                else
                {
                    var arr = new List<object>();
                    foreach (var k in list) arr.Add(k);
                    keys[ti] = new Dictionary<string, object> { { "keys", arr }, { "match", match } };
                }
            }
            Changed(false);
        }

        void DrawMapping(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            var list = MapKeys();
            string match = MapMatch();
            int cur = match == "all" ? 1 : 0;
            int pick = Seg2(x + 10, y + 10, w - 20, "개별 입력", "동시 입력", cur);
            if (pick != cur) { WriteMap(list, pick == 1 ? "all" : "any"); Toast(pick == 1 ? "모두 동시에 눌러야 반응" : "하나만 눌러도 반응"); }

            float cy = y + 50, cw = w - 20;
            var card = Ui.R(x + 10, cy, cw, (list.Count + 1) * 30 + 8);
            Ui.Box(card, Ui.Card, 9);
            float ry = cy + 4;
            for (int i = 0; i < list.Count; i++)
            {
                var r = Ui.R(x + 14, ry, cw - 8, 30);
                bool hov = Ui.Hover(r);
                if (hov) Ui.Box(r, Ui.Hex("#2a2a2d"), 6);
                Ui.TextFit(Ui.R(x + 22, ry, cw - 40, 30), KeyLabels.Display(list[i].ToUpperInvariant()), 12.5f, Ui.Value, TextAnchor.MiddleLeft, true);
                if (hov)
                {
                    var xr = Ui.R(x + 10 + cw - 28, ry + 7, 16, 16);
                    Ui.IconAt(Ui.R(x + 10 + cw - 26, ry + 9, 12, 12), "close", Ui.Dim);
                    if (Ui.Click(xr)) { list.RemoveAt(i); WriteMap(list, match); return; }
                }
                ry += 30;
            }
            var ar = Ui.R(x + 14, ry, cw - 8, 30);
            bool waiting = capturing && captureAppend;
            if (waiting) Ui.Box(ar, Ui.Hex("#3a2f5c"), 6, Ui.Accent, 1);
            else if (Ui.Hover(ar)) Ui.Box(ar, Ui.Hex("#2a2a2d"), 6);
            Ui.IconAt(Ui.R(x + 22, ry + 9, 12, 12), "plus", waiting ? Ui.Accent : Ui.Dim);
            Ui.Text(Ui.R(x + 38, ry, cw - 40, 30), waiting ? "키를 누르세요…" : "키 추가", 12.5f, waiting ? Ui.Value : Ui.Dim);
            if (Ui.Click(ar))
            {
                if (waiting) CancelCapture();
                else if (list.Count >= 8) Toast("키는 8개까지 묶을 수 있어요");
                else StartCapture(true);
            }
        }

        // ── 그림자 ──
        Dictionary<string, object> ShadowDefaults(bool act)
        {
            return new Dictionary<string, object>
            {
                { "enabled", true }, { "color", act ? "rgba(0, 0, 0, 0.32)" : "rgba(0, 0, 0, 0.28)" },
                { "offsetX", 0.0 }, { "offsetY", act ? 3.0 : 4.0 }, { "blur", act ? 8.0 : 10.0 },
            };
        }

        /// <summary>읽기: 그 상태 값 → (입력이면) 대기 값 → 기본값.</summary>
        object ShadowGet(Dictionary<string, object> el, bool act, string field)
        {
            var o = J.Obj(el, act ? "activeShadow" : "shadow");
            if (o != null && o.ContainsKey(field)) return o[field];
            if (act) { var i = J.Obj(el, "shadow"); if (i != null && i.ContainsKey(field)) return i[field]; }
            return ShadowDefaults(act)[field];
        }

        /// <summary>기본값 없이 (없으면 null).</summary>
        object ShadowRaw(Dictionary<string, object> el, bool act, string field)
        {
            var o = J.Obj(el, act ? "activeShadow" : "shadow");
            if (o != null && o.ContainsKey(field)) return o[field];
            if (act) { var i = J.Obj(el, "shadow"); if (i != null && i.ContainsKey(field)) return i[field]; }
            return null;
        }

        void ShadowRemove(Dictionary<string, object> el, bool act, string field)
        {
            var o = J.Obj(el, act ? "activeShadow" : "shadow");
            if (o != null) o.Remove(field);
        }

        void ShadowSet(Dictionary<string, object> el, bool act, string field, object v)
        {
            string key = act ? "activeShadow" : "shadow";
            var o = J.Obj(el, key);
            if (o == null)
            {
                o = ShadowDefaults(act);
                if (act) { var i = J.Obj(el, "shadow"); if (i != null) foreach (var kv in i) o[kv.Key] = kv.Value; }
                el[key] = o;
            }
            o[field] = v;
            Changed();
        }

        static float ToF(object o, float def)
        {
            if (o is double) return (float)(double)o;
            if (o is float) return (float)o;
            if (o is int) return (int)o;
            if (o is long) return (long)o;
            return def;
        }

        void DrawShadow(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            int pick = Seg2(x + 10, y + 10, w - 20, "대기", "입력", subActive ? 1 : 0);
            if (pick != (subActive ? 1 : 0)) { CommitEditIfAny(); subActive = pick == 1; }
            bool act = subActive;
            float cy = y + 50, cw = w - 20;
            Ui.Box(Ui.R(x + 10, cy, cw, RowPlain + RowXY + RowNum + 8), Ui.Card, 9);
            var rows = new[]
            {
                new Row
                {
                    Kind = RK.ColorRow, Label = "색상", Overlay = true,
                    Acc = _ => CAcc.CustomG(
                        () => Css.ParseOr(ShadowGet(el, act, "color") as string, new RGBA(0, 0, 0, 0.3f)),
                        c => { ShadowRemove(el, act, "gradient"); ShadowSet(el, act, "color", ColorString(c)); },
                        () => DMNoteKeyViewer.Core.Gradient.Parse(ShadowRaw(el, act, "gradient")),
                        g => { ShadowSet(el, act, "gradient", GradToJson(g)); ShadowSet(el, act, "color", ColorString(g.Stops[0].Color)); }),
                },
                new Row
                {
                    Kind = RK.XY, Id = "shpos" + (act ? "a" : "i"), Label = "위치",
                    GetN = () => ToF(ShadowGet(el, act, "offsetX"), 0), SetN = v => ShadowSet(el, act, "offsetX", Round(Mathf.Clamp(v, -200, 200))),
                    GetN2 = () => ToF(ShadowGet(el, act, "offsetY"), 0), SetN2 = v => ShadowSet(el, act, "offsetY", Round(Mathf.Clamp(v, -200, 200))),
                },
                new Row
                {
                    Kind = RK.Number, Id = "shblur" + (act ? "a" : "i"), Label = "흐림", Suffix = "px",
                    GetN = () => ToF(ShadowGet(el, act, "blur"), 0), SetN = v => ShadowSet(el, act, "blur", Round(Mathf.Clamp(v, 0, 100))),
                },
            };
            float ry = cy + 4;
            foreach (var r in rows) { DrawRow(r, x + 10, ry, cw, el); ry += RowH(r); }
        }

        // ── 글자 그림자 (이 모드 전용: textShadow / counter.textShadow) ──
        static Dictionary<string, object> TextShadowDefaults()
        {
            return new Dictionary<string, object> { { "enabled", true }, { "color", "rgba(0, 0, 0, 0.6)" }, { "offsetX", 1.0 }, { "offsetY", 2.0 }, { "blur", 3.0 } };
        }

        /// <summary>글자 그림자 설정 자리 (없으면 만들지 않고 null).</summary>
        Dictionary<string, object> TextShadowObj(Dictionary<string, object> el, bool counter, bool create)
        {
            if (counter && TextAct)
            {
                // 눌렀을 때 숫자 그림자: 누르기 전 것을 복사해서 시작해요
                var cur = J.Obj(CounterR(el), "textShadow");
                if (!create || J.Obj(J.Obj(J.Obj(el, "counter"), "active"), "textShadow") != null) return cur;
                Dictionary<string, object> n;
                if (cur != null) n = Json.Parse(Json.Write(cur)) as Dictionary<string, object>;
                else { n = TextShadowDefaults(); n["enabled"] = false; }
                CounterW(el)["textShadow"] = n;
                return n;
            }
            var owner = counter ? J.Obj(el, "counter") : el;
            if (owner == null)
            {
                if (!create) return null;
                owner = new Dictionary<string, object>(); el["counter"] = owner;
            }
            bool act = !counter && TextAct;
            var o = act ? J.Obj(owner, "activeTextShadow") : null;
            if (o != null) return o;
            o = J.Obj(owner, "textShadow");
            if (act && create) // 누르기 전 그림자를 복사해서 시작해요
            {
                if (o != null) o = Json.Parse(Json.Write(o)) as Dictionary<string, object>;
                else { o = TextShadowDefaults(); o["enabled"] = false; }
                owner["activeTextShadow"] = o;
                return o;
            }
            if (o == null && create) { o = TextShadowDefaults(); o["enabled"] = false; owner["textShadow"] = o; }
            return o;
        }

        object TextShadowGet(Dictionary<string, object> el, bool counter, string f)
        {
            var o = TextShadowObj(el, counter, false);
            if (o != null && o.ContainsKey(f)) return o[f];
            return TextShadowDefaults()[f];
        }

        void TextShadowSet(Dictionary<string, object> el, bool counter, string f, object v)
        {
            var o = TextShadowObj(el, counter, true);
            o[f] = v;
            if (f != "enabled") o["enabled"] = true; // 값을 바꾸면 켜져요
            Changed();
        }

        Row TextShadowToggle(Dictionary<string, object> el, bool counter)
        {
            return new Row
            {
                Kind = RK.Toggle, Label = counter ? "숫자 그림자" : "글자 그림자",
                GetB = () => { var o = TextShadowObj(el, counter, false); return o != null && J.Bool(o, "enabled", true); },
                SetB = v => TextShadowSet(el, counter, "enabled", v),
            };
        }

        void DrawTextShadow(Dictionary<string, object> el, float x, float y, float w, bool counter)
        {
            float cy = y + 10, cw = w - 20;
            Ui.Box(Ui.R(x + 10, cy, cw, 2 * RowPlain + RowXY + 8), Ui.Card, 9);
            Ui.Text(Ui.R(x + 10, cy + 2 * RowPlain + RowXY + 8, cw, 16), "캔버스의 선 끝을 끌면 방향·거리", 10.5f, Ui.Dim, TextAnchor.MiddleCenter);
            string id = counter ? "cts" : "ts";
            var rows = new[]
            {
                new Row
                {
                    Kind = RK.ColorRow, Label = "색상",
                    Acc = _ => CAcc.Custom(
                        () => Css.ParseOr(TextShadowGet(el, counter, "color") as string, new RGBA(0, 0, 0, 0.6f)),
                        c => TextShadowSet(el, counter, "color", ColorString(c))),
                },
                new Row
                {
                    Kind = RK.XY, Id = id + "pos", Label = "위치",
                    GetN = () => ToF(TextShadowGet(el, counter, "offsetX"), 1), SetN = v => TextShadowSet(el, counter, "offsetX", Round(Mathf.Clamp(v, -100, 100))),
                    GetN2 = () => ToF(TextShadowGet(el, counter, "offsetY"), 2), SetN2 = v => TextShadowSet(el, counter, "offsetY", Round(Mathf.Clamp(v, -100, 100))),
                },
            };
            float ry = cy + 4;
            foreach (var r in rows) { DrawRow(r, x + 10, ry, cw, el); ry += RowH(r); }
            // 흐림: 노브 (위아래로 끌거나 휠)
            Ui.Text(Ui.R(x + 22, ry, 60, 32), "흐림", 12.5f, Ui.Label);
            float bv = ToF(TextShadowGet(el, counter, "blur"), 3);
            float nv = Knob(Ui.R(x + w - 10 - 34, ry + 2, 28, 28), bv, 0, 30, id + "knob");
            Ui.Text(Ui.R(x + w - 10 - 100, ry, 52, 32), Fmt(bv) + "px", 12.5f, Ui.Value, TextAnchor.MiddleRight, true);
            if (Mathf.Abs(nv - bv) > 0.001f) TextShadowSet(el, counter, "blur", (double)nv);
        }

        // ── 노브 ──
        string knobId; float knobStartV, knobStartY;

        /// <summary>돌리는 손잡이: 위로 끌면 커지고 아래로 끌면 작아져요 (1px에 0.15), 휠은 1씩. 0.5 단위.</summary>
        float Knob(Rect r, float v, float min, float max, string id)
        {
            var e = Event.current;
            float t = Mathf.InverseLerp(min, max, v);
            if (e.type == EventType.Repaint)
            {
                var c = r.center; float rad = r.width / 2;
                Ui.Box(r, Ui.Hex("#1d1d1f"), rad, Ui.Hex("#3a3a3e"), 1.2f);
                // 바깥 눈금 호 (-135° ~ +135°)
                int n = 28;
                for (int i = 0; i <= n; i++)
                {
                    float a = (-135 + 270f * i / n) * Mathf.Deg2Rad;
                    bool on = i / (float)n <= t + 1e-4f;
                    var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (rad - 3.2f * K);
                    float d = 2.2f * K;
                    Ui.Box(new Rect(p.x - d / 2, p.y - d / 2, d, d), on ? Ui.Accent : Ui.Hex("#3a3a3e"), d / 2);
                }
                // 바늘
                float ang = (-135 + 270f * t) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
                for (int i = 0; i < 6; i++)
                {
                    var p = c + dir * (rad * 0.12f + i * rad * 0.1f);
                    float d = 2.6f * K;
                    Ui.Box(new Rect(p.x - d / 2, p.y - d / 2, d, d), Color.white, d / 2);
                }
            }
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                CommitEditIfAny();
                knobId = id; knobStartV = v; knobStartY = e.mousePosition.y;
                e.Use();
            }
            else if (knobId == id && e.type == EventType.MouseDrag)
            {
                float nv = knobStartV + (knobStartY - e.mousePosition.y) / K * 0.15f;
                e.Use();
                return Mathf.Clamp(Mathf.Round(nv * 2) / 2, min, max);
            }
            else if (knobId == id && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)) { knobId = null; }
            else if (e.type == EventType.ScrollWheel && r.Contains(e.mousePosition))
            {
                e.Use();
                return Mathf.Clamp(Mathf.Round(v - Mathf.Sign(e.delta.y)), min, max);
            }
            return v;
        }

        // ── 캔버스 위 그림자 방향 선 ──
        bool shDrag; Vector2 shDown; bool shMoved;

        bool ShadowOverlayActive { get { return (sub == SubPop.TextShadow || sub == SubPop.CounterShadow) && selKind >= 0 && El() != null && pop == Pop.None; } }

        const float ShBase = 22f, ShPerPx = 7f; // 선 길이: 기본 + 거리(px) × 배율 (화면 px, K 곱)

        bool ShadowGeom(out Vector2 c, out float rot, out Vector2 off)
        {
            c = off = Vector2.zero; rot = 0;
            var el = El();
            if (el == null) return false;
            float x = J.Num(el, "dx", 0), y = J.Num(el, "dy", 0), bw = J.Num(el, "width", 60), bh = J.Num(el, "height", 60);
            rot = J.Num(el, "rotation", 0);
            c = new Vector2(canvasRect.x + (x + bw / 2 - viewX) * Z, canvasRect.y + (y + bh / 2 - viewY) * Z);
            bool counter = sub == SubPop.CounterShadow;
            off = new Vector2(ToF(TextShadowGet(el, counter, "offsetX"), 1), ToF(TextShadowGet(el, counter, "offsetY"), 2));
            return true;
        }

        Vector2 ShadowHandle(Vector2 c, float rot, Vector2 off)
        {
            float dist = off.magnitude;
            var dir = dist > 0.001f ? off / dist : new Vector2(0, 1);
            dir = Rot(dir, rot);
            return c + dir * ((ShBase + dist * ShPerPx) * K);
        }

        bool ShadowOverlayInput(Event e)
        {
            if (!ShadowOverlayActive) { shDrag = false; return false; }
            Vector2 c, off; float rot;
            if (!ShadowGeom(out c, out rot, out off)) return false;
            var m = e.mousePosition;
            if (e.type == EventType.MouseDown && e.button == 0 && !subRect.Contains(m))
            {
                var h = ShadowHandle(c, rot, off);
                if ((m - h).magnitude <= 10 * K)
                {
                    shDrag = true; shDown = m; shMoved = false;
                    e.Use();
                    return true;
                }
                return false;
            }
            if (!shDrag) return false;
            if (e.type == EventType.MouseDrag)
            {
                if ((m - shDown).magnitude > 2) shMoved = true;
                if (shMoved)
                {
                    var local = Rot(m - c, -rot);
                    float len = local.magnitude / K;
                    float dist = Mathf.Max(0, (len - ShBase) / ShPerPx);
                    dist = Mathf.Round(dist * 2) / 2;
                    float ang = Mathf.Atan2(local.x, -local.y) * Mathf.Rad2Deg; // 0 = 위, 시계 방향
                    if (!e.shift)
                    {
                        float q = Mathf.Round(ang / 45f) * 45f;
                        if (Mathf.Abs(Mathf.DeltaAngle(ang, q)) <= 6) ang = q;
                    }
                    float a = ang * Mathf.Deg2Rad;
                    float ox = (float)Math.Round(Mathf.Sin(a) * dist, 1), oy = (float)Math.Round(-Mathf.Cos(a) * dist, 1);
                    var el = El();
                    bool counter = sub == SubPop.CounterShadow;
                    var o = TextShadowObj(el, counter, true);
                    o["offsetX"] = (double)ox; o["offsetY"] = (double)oy; o["enabled"] = true;
                    Changed();
                }
                e.Use();
                return true;
            }
            if (e.type == EventType.MouseUp) { shDrag = false; e.Use(); return true; }
            return false;
        }

        void DrawShadowOverlay()
        {
            if (!ShadowOverlayActive || Event.current.type != EventType.Repaint) return;
            Vector2 c, off; float rot;
            if (!ShadowGeom(out c, out rot, out off)) return;
            var h = ShadowHandle(c, rot, off);
            var ac = Ui.Accent;
            var d = h - c; float len = d.magnitude;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 m0 = GUI.matrix;
            GUIUtility.RotateAroundPivot(ang, c);
            Ui.Fill(new Rect(c.x, c.y - 0.75f * K, len, 1.5f * K), new Color(ac.r, ac.g, ac.b, 0.9f));
            GUI.matrix = m0;
            // 가운데 점 · 끝 손잡이 (그림자 색)
            Ui.Box(new Rect(c.x - 3 * K, c.y - 3 * K, 6 * K, 6 * K), Color.white, 3 * K);
            var el = El();
            var sc = Css.ParseOr(TextShadowGet(el, sub == SubPop.CounterShadow, "color") as string, new RGBA(0, 0, 0, 0.6f));
            float r = 7 * K;
            Ui.Box(new Rect(h.x - r - 1, h.y - r - 1, r * 2 + 2, r * 2 + 2), new Color(0, 0, 0, 0.35f), r + 1);
            Ui.Box(new Rect(h.x - r, h.y - r, r * 2, r * 2), new Color(sc.R, sc.G, sc.B, 1), r, Color.white, 2f);
            if (shDrag && shMoved)
            {
                float a = Mathf.Atan2(off.x, -off.y) * Mathf.Rad2Deg; if (a < 0) a += 360;
                string t = Mathf.RoundToInt(a) + "° · " + Fmt((float)Math.Round(off.magnitude, 1)) + "px";
                float bw = Ui.TextWidth(t, 11, false) * K + 14 * K;
                var br = new Rect(h.x + 12 * K, h.y - 24 * K, bw, 20 * K);
                Ui.Box(br, Ui.Hex("#1d1d1f"), 6, Ui.Hex("#2e2e31"), 1);
                Ui.Text(br, t, 11, Ui.Value, TextAnchor.MiddleCenter);
            }
        }

        // ── 커스텀 이미지 ──
        string ImgRefKey(bool act) { return act ? "activeImage" : "inactiveImage"; }
        string TfKey(bool act) { return act ? "activeImageTransform" : "idleImageTransform"; }

        float TfGet(Dictionary<string, object> el, bool act, string f, float def) { return J.Num(J.Obj(el, TfKey(act && KeyStyle.OwnImagePlace(el))), f, def); }

        /// <summary>눌림 이미지가 없는 키의 '눌림' 자리를 고치기 시작할 때: 기본 상태 값에서 따로 갈라져요.</summary>
        void OwnImagePlace(Dictionary<string, object> el)
        {
            var els = Multi && selKind == 0 ? SelKeyEls() : new List<Dictionary<string, object>>(); if (!els.Contains(el)) els.Add(el);
            foreach (var k in els)
            {
                if (KeyStyle.OwnImagePlace(k)) continue;
                var tf = J.Obj(k, "idleImageTransform"); string fit = J.Str(k, "idleImageFit") ?? J.Str(k, "imageFit");
                if (tf != null) k["activeImageTransform"] = Json.Parse(Json.Write(tf)); else k.Remove("activeImageTransform");
                if (fit != null) k["activeImageFit"] = fit; else k.Remove("activeImageFit");
                k["activeImageOwn"] = true;
            }
        }

        /// <summary>눌림 이미지를 안 넣은 키: 누르면 기본 이미지에 입힐 색 (안 정했으면 검정 = 어두워지기).</summary>
        Row TintRow(Dictionary<string, object> el)
        {
            return new Row
            {
                Kind = RK.ColorRow, Label = "누르면 입힐 색", Overlay = true,
                Acc = _ => CAcc.CustomG(
                    () => { var p = KeyStyle.ImageTint(el); return (p != null ? p.Representative() : new RGBA(0, 0, 0, 1)).WithAlpha(KeyStyle.ImageDark(el) / 100f); }, // 투명도 = 진하기
                    c => { el.Remove("activeImageTintGradient"); el["activeImageTint"] = ColorString(c.WithAlpha(1)); SetTintMix(el, c.A * 100); },
                    () => DMNoteKeyViewer.Core.Gradient.Parse(J.Raw(el, "activeImageTintGradient")),
                    g =>
                    {
                        if (J.Raw(el, "activeImageTintGradient") == null) SetTintMix(el, 100); // 이제부터 진하기는 점마다의 투명도로
                        el["activeImageTintGradient"] = GradToJson(g); el["activeImageTint"] = ColorString(g.Stops[0].Color.WithAlpha(1));
                    }),
            };
        }

        static void SetTintMix(Dictionary<string, object> el, float v)
        {
            v = Mathf.Clamp(v, 0, 100); el["activeImageDark"] = Round(v);
            if (v > 0) el.Remove("activeImageDim"); else el["activeImageDim"] = false; // DM Note에서도 안 어두워지게
        }

        /// <summary>그 색을 얼마나 진하게 입힐지 (0 = 이미지 그대로, 100 = 색으로 꽉).</summary>
        Row DarkRow(Dictionary<string, object> el, string id = "imdk")
        {
            return new Row { Kind = RK.Number, Id = id, Label = "색 진하기", Suffix = "%", GetN = () => KeyStyle.ImageDark(el), SetN = v => { SetTintMix(el, v); Changed(); } };
        }

        void TfSet(Dictionary<string, object> el, bool act, string f, float v)
        {
            if (act) OwnImagePlace(el);
            var o = J.Obj(el, TfKey(act));
            if (o == null)
            {
                o = new Dictionary<string, object> { { "offsetX", 0.0 }, { "offsetY", 0.0 }, { "rotation", 0.0 }, { "scale", 1.0 } };
                el[TfKey(act)] = o;
            }
            o[f] = Math.Round(v, 3);
            Changed();
        }

        Texture2D PreviewFor(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return null;
            Texture2D t;
            if (previewTex.TryGetValue(reference, out t)) return t;
            var res = ov.CurrentPreset.ResolveImage(reference);
            t = null;
            if (res != null)
            {
                t = LoadTexture(res.Data);
            }
            previewTex[reference] = t;
            return t;
        }

        void PickImage(Dictionary<string, object> el, bool act)
        {
            int kind = selKind, index = selIndex;
            PickImageFile((reference, w, h) =>
            {
                if (selKind != kind || selIndex != index) return;
                var target = El();
                if (target == null) return;
                target[ImgRefKey(act)] = reference;
                Changed();
            });
        }

        void DrawImage(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            if (NoPress) y -= 38;
            else
            {
                int pick = Seg2(x + 10, y + 10, w - 20, "대기", "입력", subActive ? 1 : 0);
                if (pick != (subActive ? 1 : 0)) { CommitEditIfAny(); subActive = pick == 1; }
            }
            bool act = subActive && !NoPress;
            float cw = w - 20;

            // 미리보기 (누르면 파일 고르기)
            float ph = ImagePv;
            var pv = Ui.R(x + 10, y + 48, cw, ph);
            if (e.type == EventType.Repaint)
            {
                EnsureChecker();
                GUI.DrawTextureWithTexCoords(pv, checker, new Rect(0, 0, pv.width / (8 * K), pv.height / (8 * K)));
            }
            string reference = J.Str(el, ImgRefKey(act));
            var tex = PreviewFor(reference);
            if (tex != null && e.type == EventType.Repaint)
            {
                float s = Mathf.Min(pv.width / tex.width, pv.height / tex.height);
                float iw = tex.width * s, ih = tex.height * s;
                GUI.DrawTexture(new Rect(pv.center.x - iw / 2, pv.center.y - ih / 2, iw, ih), tex);
            }
            else if (tex == null)
            {
                Ui.IconAt(Ui.R(x + 10 + cw / 2 - 9, y + 48 + ph / 2 - 18, 18, 18), "image", new Color(1, 1, 1, 0.75f));
                Ui.Text(Ui.R(x + 10, y + 48 + ph / 2 + 6, cw, 20), FilePicker.IsOpen ? "고르는 중…" : "눌러서 이미지 고르기", 11, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter);
            }
            if (Ui.Hover(pv)) Ui.Box(pv, new Color(1, 1, 1, 0.06f), 6);
            bool hasRef = !string.IsNullOrEmpty(reference);
            var clr = Ui.R(x + 10 + cw - 24, y + 52, 20, 20);
            if (hasRef)
            {
                Ui.Box(clr, new Color(0, 0, 0, 0.6f), 10);
                Ui.IconAt(Ui.R(x + 10 + cw - 20, y + 56, 12, 12), "close", Color.white);
                if (Ui.Click(clr)) { el.Remove(ImgRefKey(act)); Changed(); Toast("이미지를 지웠어요"); }
            }
            if (Ui.Click(pv)) PickImage(el, act);

            // 위치 · 회전 · 크기
            float ry = y + 48 + ph + 8;
            float half = (cw - 6) / 2;
            string sfx = act ? "a" : "i";
            PillValue(Ui.R(x + 10, ry, half, 26), "X", null, "imx" + sfx, "move", TfGet(el, act, "offsetX", 0), "", v => TfSet(el, act, "offsetX", Mathf.Clamp(v, -500, 500)));
            PillValue(Ui.R(x + 16 + half, ry, half, 26), "Y", null, "imy" + sfx, "move", Up(TfGet(el, act, "offsetY", 0)), "", v => TfSet(el, act, "offsetY", Mathf.Clamp(Up(v), -500, 500)));
            ry += PairH;
            PillValue(Ui.R(x + 10, ry, half, 26), null, "angle", "imr" + sfx, "turn", TfGet(el, act, "rotation", 0), "°", v => TfSet(el, act, "rotation", Mathf.Clamp(v, -360, 360)));
            PillValue(Ui.R(x + 16 + half, ry, half, 26), null, "scale", "ims" + sfx, "zoom", TfGet(el, act, "scale", 1) * 100, "%", v => TfSet(el, act, "scale", Mathf.Clamp(v / 100f, 0.1f, 10f)));
            ry += PairH + 4;

            string fitKey = act ? "activeImageFit" : "idleImageFit";
            var rows = new List<Row>
            {
                new Row { Kind = RK.Toggle, Label = "키 투명화", GetB = () => J.Bool(el, act ? "activeTransparent" : "idleTransparent", false), SetB = v => { el[act ? "activeTransparent" : "idleTransparent"] = v; Changed(); } },
                new Row
                {
                    Kind = RK.Dropdown, Label = "표시", Options = Opts("채우기", "cover", "맞춤", "contain", "늘리기", "fill", "원본", "none"),
                    GetS = () => J.Str(el, act && !KeyStyle.OwnImagePlace(el) ? "idleImageFit" : fitKey) ?? J.Str(el, "imageFit", "cover"), SetS = v => { if (act) OwnImagePlace(el); el[fitKey] = v; Changed(); },
                },
                new Row
                {
                    Kind = RK.Dropdown, Label = "배치", Options = Opts("이미지만", "replace", "키 위에", "overlay"),
                    GetS = () => J.Str(el, TextKey(el, "imageMode"), "replace"), SetS = v => { el[TextAct ? "activeImageMode" : "imageMode"] = v; Changed(); },
                },
            };
            if (act)
            {
                rows.Add(new Row { Kind = RK.Toggle, Label = "이미지 숨기기", GetB = () => J.Bool(el, "activeImageHidden", false), SetB = v => { if (v) el["activeImageHidden"] = true; else el.Remove("activeImageHidden"); Changed(); } });
                if (TintShown(el)) { rows.Add(TintRow(el)); rows.Add(DarkRow(el)); }
            }
            Ui.Box(Ui.R(x + 10, ry, cw, RowsH(rows)), Ui.Card, 9);
            float cy = ry + 4;
            foreach (var r in rows) { DrawRow(r, x + 10, cy, cw, el); cy += RowH(r); }
        }

        /// <summary>작은 값 칸: 왼쪽에 글자(X/Y) 또는 아이콘, 가운데 값, 밑에 슬라이더.</summary>
        void PillValue(Rect r, string label, string icon, string id, string range, float v, string suffix, Action<float> set)
        {
            v = SlideNow(id, v);
            SlideRange sr; SlideRange.Find(range, out sr);
            SlideBar(id, (r.x - Ui.Ox) / K + 5, (r.yMax - Ui.Oy) / K + 9, r.width / K - 10, v, sr, set);
            Ui.Box(r, editId == id ? Ui.PillHover : (Ui.Hover(r) ? Ui.PillHover : Ui.Pill), 6, editId == id ? Ui.Accent : (Color?)null, editId == id ? 1 : 0);
            float lw = 18 * K;
            if (label != null) Ui.Text(new Rect(r.x + 7 * K, r.y, lw, r.height), label, 11, Ui.Dim);
            if (icon != null) Ui.IconAt(new Rect(r.x + 7 * K, r.y + (r.height - 12 * K) / 2, 12 * K, 12 * K), icon, Ui.Dim);
            ValueField(id, new Rect(r.x + lw, r.y, r.width - lw - 4 * K, r.height), Fmt(v) + suffix, set, false);
        }

        void DestroyPreviewTextures()
        {
            foreach (var t in previewTex.Values) if (t != null) Destroy(t);
            previewTex.Clear();
        }
    }
}
