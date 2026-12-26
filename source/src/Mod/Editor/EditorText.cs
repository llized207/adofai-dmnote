// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using DMNoteKeyViewer.Core;
using Gradient = DMNoteKeyViewer.Core.Gradient;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 캔버스에 바로 넣는 텍스트. 스프라이트에 textStyle(글자·폰트·색…)을 붙여 두고, 고칠 때마다 그림으로 구워 baseImage에 넣어요.
    /// 그래서 폰트가 없는 컴퓨터나 DM Note에서도 똑같이 보이고, 옮기기·회전·포즈·그룹은 스프라이트 그대로예요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        /// <summary>텍스트면 그 설정 (이미지를 다른 걸로 바꿨으면 텍스트가 아니에요).</summary>
        static Dictionary<string, object> TextStyle(Dictionary<string, object> el)
        {
            var ts = J.Obj(el, "textStyle");
            return ts != null && J.Str(ts, "image") == J.Str(el, "baseImage") ? ts : null;
        }

        static string TextName(Dictionary<string, object> ts)
        {
            string t = (J.Str(ts, "text") ?? "").Replace('\n', ' ').Trim();
            return t.Length > 14 ? t.Substring(0, 14) + "…" : t.Length > 0 ? t : Loc.T("텍스트");
        }

        void AddTextElement(float cx, float cy, Dictionary<string, object> host = null)
        {
            var ts = new Dictionary<string, object>
            {
                { "kind", "text" }, { "text", Loc.T("텍스트") }, { "font", "Pretendard Variable" }, { "weight", 700.0 }, { "size", 40.0 }, { "spacing", 0.0 }, { "color", "#FFFFFF" },
            };
            if (host != null) ts["size"] = Math.Round((double)Mathf.Clamp(J.Num(host, "height", 60) * 0.35f, 8, 200));
            byte[] png; int w, h; float k;
            if (!BakeText(ts, 1, 1, out png, out w, out h, out k)) { Toast("텍스트를 그리지 못했어요"); return; }
            string rf = ov.AddImage(png, "png", true);
            AddSpriteWith(rf, w, h, cx, cy, w / k, h / k, "텍스트를 추가했어요", null, host);
            var el = El();
            if (el == null) return;
            ts["image"] = rf; ts["boxW"] = J.Num(el, "width", 1); ts["boxH"] = J.Num(el, "height", 1);
            el["textStyle"] = ts;
            TrackText(el, rf);
            propTab = 0; panelScroll = 0;
            // 바로 글자를 적을 수 있게
            editId = "txt"; editBuf = J.Str(ts, "text"); editCommit = v => SetText(el, v); focusPending = true;
        }

        void SetText(Dictionary<string, object> el, string v)
        {
            var ts = TextStyle(el);
            if (ts == null) return;
            if (string.IsNullOrEmpty(v) || v.Trim().Length == 0) { Toast("글자를 비워 둘 수는 없어요"); return; }
            if (v == J.Str(ts, "text")) return;
            if (J.Arr(ts, "parts") != null) { var sh = ReadShape(ts); PutShape(ts, sh.Typed(v, sh.Font, sh.Weight, sh.Size, sh.Spacing)); }
            else ts["text"] = v;
            textDirty.Add(el);
        }

        // ── 속성 ──
        void BuildTextCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var ts = TextStyle(el);
            FontLib.SetupText();
            Func<string, float, string, string, float, float, string, Row> num = (id, def, label, key, min, max, suf) => new Row
            {
                Kind = RK.Number, Id = id, Label = label, Suffix = suf,
                GetN = () => J.Num(ts, key, def), SetN = v => { ts[key] = Round(Mathf.Clamp(v, min, max)); TextChanged(el, key); },
            };
            var a = new CardDef();
            a.Rows.Add(new Row { Kind = RK.TextIn, Id = "txt", Label = "텍스트", Wide = 140, GetS = () => J.Str(ts, "text", ""), SetS = v => SetText(el, v) });
            a.Rows.Add(new Row { Kind = RK.Button, Label = "폰트", Suffix = Short(J.Str(ts, "font")), Click = () => { CloseSub(); fontPage = true; fontForCounter = false; fontForText = true; fontScroll = 0; fontSearch = ""; } });
            a.Rows.Add(num("tsz", 40, "글자 크기", "size", 4, 400, "px"));
            a.Rows.Add(num("twt", 400, "두께", "weight", 100, 900, ""));
            a.Rows.Add(num("tsp", 0, "글자 간격", "spacing", -50, 200, "%"));
            a.Rows.Add(new Row { Kind = RK.ColorRow, Label = "글자 색", Overlay = true, Acc = _ => new CAcc(ts, "color", "gradient", RGBA.White, null, null, null) { OnChanged = () => TextChanged(el, "color", "gradient") } });
            cards.Add(a);

            var d = new CardDef();
            if (Multi) d.Rows.Add(new Row { Kind = RK.Button, Label = "텍스트 연결", Suffix = "연결", Click = JoinPicked });
            else d.Rows.Add(new Row { Kind = RK.Button, Label = "글자 분리", Suffix = "글자 고르기", Click = () => StartTextPick(el) });
            cards.Add(d);

            Func<string, Dictionary<string, object>> sub = k => { var o = J.Obj(ts, k); if (o == null) { o = new Dictionary<string, object>(); ts[k] = o; } return o; };
            var b = new CardDef();
            b.Rows.Add(new Row { Kind = RK.Number, Id = "tlw", Label = "외곽선 두께", Suffix = "px", GetN = () => J.Num(J.Obj(ts, "line"), "width", 0), SetN = v => { sub("line")["width"] = Round(Mathf.Clamp(v, 0, 100)); if (v <= 0) ts.Remove("noFill"); TextChanged(el, "line", "noFill"); } });
            b.Rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "외곽선 색", Overlay = true,
                Acc = _ => SubColor(() => J.Obj(ts, "line"), () => sub("line"), new RGBA(0, 0, 0, 1), () => TextChanged(el, "line")),
            });
            if (J.Num(J.Obj(ts, "line"), "width", 0) > 0)
                b.Rows.Add(new Row { Kind = RK.Toggle, Label = "속 비우기", GetB = () => J.Bool(ts, "noFill", false), SetB = v => { ts["noFill"] = v; TextChanged(el, "noFill"); } });
            cards.Add(b);

            // 그림자: 색의 투명도가 진하기예요
            Func<Dictionary<string, object>> sh = () =>
            {
                var o = J.Obj(ts, "shadow");
                if (o == null) { o = new Dictionary<string, object> { { "opacity", 0.0 }, { "color", "rgba(0, 0, 0, 0.6)" }, { "x", 0.0 }, { "y", 4.0 }, { "blur", 8.0 } }; ts["shadow"] = o; }
                return o;
            };
            Action on = () => { sh()["opacity"] = 1.0; TextChanged(el, "shadow"); };
            var c = new CardDef();
            c.Rows.Add(new Row { Kind = RK.Toggle, Label = "그림자", GetB = () => J.Num(J.Obj(ts, "shadow"), "opacity", 0) > 0, SetB = v => { sh()["opacity"] = v ? 1.0 : 0.0; TextChanged(el, "shadow"); } });
            c.Rows.Add(new Row { Kind = RK.ColorRow, Label = "그림자 색", Overlay = true, Acc = _ => SubColor(() => J.Obj(ts, "shadow"), sh, new RGBA(0, 0, 0, 0.6f), on) });
            c.Rows.Add(new Row
            {
                Kind = RK.XY, Id = "tshp", Label = "그림자 위치",
                GetN = () => J.Num(J.Obj(ts, "shadow"), "x", 0), SetN = v => { sh()["x"] = Round(Mathf.Clamp(v, -200, 200)); on(); },
                GetN2 = () => J.Num(J.Obj(ts, "shadow"), "y", 4), SetN2 = v => { sh()["y"] = Round(Mathf.Clamp(v, -200, 200)); on(); },
            });
            c.Rows.Add(new Row { Kind = RK.Number, Id = "tshb", Label = "그림자 흐림", Suffix = "px", GetN = () => J.Num(J.Obj(ts, "shadow"), "blur", 8), SetN = v => { sh()["blur"] = Round(Mathf.Clamp(v, 0, 100)); on(); } });
            cards.Add(c);
        }

        static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Pretendard";
            return s.Length > 12 ? s.Substring(0, 11) + "…" : s;
        }

        /// <summary>안쪽 묶음(외곽선·그림자)의 color + gradient.</summary>
        static CAcc SubColor(Func<Dictionary<string, object>> get, Func<Dictionary<string, object>> make, RGBA def, Action done)
        {
            return CAcc.CustomG(
                () => Css.ParseOr(J.Str(get(), "color"), def),
                c => { var o = make(); o["color"] = ColorString(c); o.Remove("gradient"); done(); },
                () => Gradient.Parse(J.Raw(get(), "gradient")),
                g => { var o = make(); o["gradient"] = GradToJson(g); o["color"] = ColorString(g.Stops[0].Color); done(); });
        }

        // ── 다시 굽기 ──
        readonly HashSet<Dictionary<string, object>> textDirty = new HashSet<Dictionary<string, object>>(), textWait = new HashSet<Dictionary<string, object>>();
        float textNext; int textFontVer;
        // 되돌리기에 아직 안 들어간 그림은 새로 구울 때 버려요 (끄는 동안 프리셋에 쌓이지 않게)
        readonly Dictionary<Dictionary<string, object>, KeyValuePair<string, UndoState>> textFresh = new Dictionary<Dictionary<string, object>, KeyValuePair<string, UndoState>>();

        /// <summary>텍스트 모양을 설정에 쓰기 (구운 그림 정보는 그대로).</summary>
        static void PutShape(Dictionary<string, object> ts, PaintShape s)
        {
            foreach (var k in new[] { "text", "font", "weight", "size", "spacing", "bend", "parts", "color", "gradient", "line", "noFill", "shadow", "x", "y" }) ts.Remove(k);
            foreach (var kv in WriteShape(s.Box(0, 0, 0, 0))) ts[kv.Key] = kv.Value;
        }

        /// <summary>연결한 텍스트: 바꾼 설정만 모든 조각에 넣어요.</summary>
        static void ApplyToParts(Dictionary<string, object> ts, string[] keys)
        {
            if (J.Arr(ts, "parts") == null) return;
            var s = ReadShape(ts);
            foreach (var k in keys)
            {
                if (k == "font") s = s.Typed(s.Text, J.Str(ts, "font"), s.Weight, s.Size, s.Spacing);
                else if (k == "weight") s = s.Typed(s.Text, s.Font, (int)J.Num(ts, k, s.Weight), s.Size, s.Spacing);
                else if (k == "size") s = s.Typed(s.Text, s.Font, s.Weight, J.Num(ts, k, s.Size), s.Spacing);
                else if (k == "spacing") s = s.Typed(s.Text, s.Font, s.Weight, s.Size, J.Num(ts, k, s.Spacing));
                else if (k == "color") s = s.With(0, ReadFill(ts, s.Fill));
                else if (k == "line")
                {
                    var o = J.Obj(ts, "line"); if (o == null) continue;
                    float w = J.Num(o, "width", 0);
                    if (w != s.LineW) s = s.Outline(w, J.Bool(ts, "noFill", false)); else s = s.With(1, ReadFill(o, s.Line));
                }
                else if (k == "noFill") s = s.Outline(s.LineW, J.Bool(ts, "noFill", false));
                else if (k == "shadow")
                {
                    var o = J.Obj(ts, "shadow"); if (o == null) continue;
                    float a = J.Num(o, "opacity", 0), b = J.Num(o, "blur", 0); int x = (int)J.Num(o, "x", 0), y = (int)J.Num(o, "y", 0);
                    if (a != s.ShadowA || b != s.ShadowBlur || x != s.ShadowX || y != s.ShadowY) { bool was = s.ShadowA > 0; s = s.Shade(a, b, x, y); if (!was) s = s.With(2, ReadFill(o, s.Shadow)); }
                    else s = s.With(2, ReadFill(o, s.Shadow));
                }
            }
            PutShape(ts, s);
        }

        /// <summary>설정을 바꿨을 때: 같이 고른 텍스트에도 넣고 다시 굽기.</summary>
        void TextChanged(Dictionary<string, object> el, params string[] keys)
        {
            textDirty.Add(el);
            var ts = TextStyle(el);
            var copy = Multi && ts != null ? Json.Parse(Json.Write(ts)) as Dictionary<string, object> : null;
            if (ts != null) ApplyToParts(ts, keys);
            if (!Multi || !ReferenceEquals(el, El())) return;
            ts = copy;
            foreach (var e in sel)
            {
                if (KindOf(e) != 2 || IndexOf(e) == selIndex) continue;
                var o = ElAt(e); var t = TextStyle(o);
                if (t == null || ts == null) continue;
                foreach (var k in keys) { if (ts.ContainsKey(k)) t[k] = Json.Parse(Json.Write(ts[k])); else t.Remove(k); }
                ApplyToParts(t, keys);
                textDirty.Add(o);
            }
        }

        void TextTick(Event e)
        {
            if (e.type != EventType.Repaint) return;
            if (textWait.Count > 0 && textFontVer != FontLib.TextVersion) { foreach (var w in textWait) textDirty.Add(w); textWait.Clear(); } // 받던 폰트가 왔어요
            textFontVer = FontLib.TextVersion;
            if (textDirty.Count == 0 || Time.unscaledTime < textNext || ov.CurrentPreset == null) return;
            var all = new List<Dictionary<string, object>>(textDirty);
            textDirty.Clear();
            var alive = new HashSet<object>();
            var tabs = J.Obj(ov.CurrentPreset.Root, "spritePositions");
            if (tabs != null) foreach (var v in tabs.Values) { var l = v as List<object>; if (l != null) foreach (var o in l) alive.Add(o); }
            bool any = false;
            foreach (var el in all) if (alive.Contains(el) && Rebake(el)) any = true;
            if (any) Changed(false);
            textNext = Time.unscaledTime + 0.12f; // 다시 그리기(0.08초 뒤)보다 뜸하게: 끄는 동안에도 바뀌는 게 보이게
        }

        bool Rebake(Dictionary<string, object> el)
        {
            var ts = TextStyle(el);
            if (ts == null) return false;
            float bw = J.Num(ts, "boxW", 0), bh = J.Num(ts, "boxH", 0), ew = J.Num(el, "width", 1), eh = J.Num(el, "height", 1);
            float sx = bw > 0 ? ew / bw : 1, sy = bh > 0 ? eh / bh : 1; // 상자를 끌어서 바꾼 크기는 그대로
            float k0 = J.Num(ts, "k", 1), l0 = J.Num(ts, "imgX", 0) / k0, t0 = J.Num(ts, "imgY", 0) / k0;
            byte[] png; int w, h; float k;
            if (!BakeText(ts, sx, sy, out png, out w, out h, out k)) return false;
            if (textPending) textWait.Add(el);
            string was = J.Str(el, "baseImage"), rf = ov.AddImage(png, "png", true);
            el["baseImage"] = rf; ts["image"] = rf;
            el["referenceNaturalSize"] = new Dictionary<string, object> { { "source", rf }, { "width", (double)w }, { "height", (double)h } };
            ts["boxW"] = Math.Round(w / k, 3); ts["boxH"] = Math.Round(h / k, 3);
            // 글자가 시작하는 자리는 그대로 두고 상자만 맞춰요
            el["dx"] = Round(J.Num(el, "dx", 0) + (J.Num(ts, "imgX", 0) / k - l0) * sx); el["dy"] = Round(J.Num(el, "dy", 0) + (J.Num(ts, "imgY", 0) / k - t0) * sy);
            el["width"] = Math.Round(w / k * sx, 3); el["height"] = Math.Round(h / k * sy, 3);
            KeyValuePair<string, UndoState> fr;
            if (textFresh.TryGetValue(el, out fr) && fr.Key == was && ReferenceEquals(fr.Value, undoBase)) DropImage(was);
            TrackText(el, rf);
            return true;
        }

        void TrackText(Dictionary<string, object> el, string rf)
        {
            if (textFresh.Count > 200) textFresh.Clear();
            textFresh[el] = new KeyValuePair<string, UndoState>(rf, undoBase);
        }

        static bool Uses(object v, string rf)
        {
            var s = v as string; if (s != null) return s == rf;
            var d = v as Dictionary<string, object>; if (d != null) { foreach (var x in d.Values) if (Uses(x, rf)) return true; return false; }
            var l = v as List<object>; if (l != null) foreach (var x in l) if (Uses(x, rf)) return true;
            return false;
        }

        /// <summary>아무도 안 쓰면 프리셋에서 빼요.</summary>
        void DropImage(string rf)
        {
            var p = ov.CurrentPreset;
            if (rf == null || !rf.StartsWith(Preset.ImagePrefix, StringComparison.Ordinal)) return;
            var tabs = J.Obj(p.Root, "spritePositions");
            if (Uses(tabs, rf)) return;
            string id = rf.Substring(Preset.ImagePrefix.Length);
            var list = J.Arr(p.Root, "embeddedLocalImages");
            if (list != null) list.RemoveAll(o => J.Str(o, "imageId") == id);
            p.Images.Remove(id);
        }

        bool textPending;

        bool BakeText(Dictionary<string, object> ts, float sx, float sy, out byte[] png, out int w, out int h, out float k)
        {
            png = null; w = h = 0; k = 1;
            try
            {
                var s = ReadShape(ts);
                if (s == null || !s.IsText) return false;
                textPending = s.FontPending;
                k = Mathf.Clamp((s.Size < 40 ? 3f : 2f) * Mathf.Max(sx, sy), 1f, 6f);
                int l, t;
                var d = s.Bake(ref k, out l, out t);
                if (d == null) return false;
                int x0, y0, x1, y1;
                d.Bounds(out x0, out y0, out x1, out y1);
                png = d.Encode(x0, y0, x1, y1);
                w = x1 - x0; h = y1 - y0;
                ts["k"] = (double)k; ts["imgX"] = (double)(l + x0); ts["imgY"] = (double)(t + y0);
                return true;
            }
            catch (Exception e) { Main.Log("텍스트를 그리지 못했어요: " + e.Message); return false; }
        }

        /// <summary>[그리기·자르기]로 열면 그림판의 텍스트 레이어로 (글자 분리·모양 바꾸기를 쓸 수 있게).</summary>
        bool OpenTextPaint(Dictionary<string, object> el)
        {
            var ts = TextStyle(el);
            if (ts == null) return false;
            if (textDirty.Remove(el)) Rebake(el);
            var s = ReadShape(ts);
            var rn = J.Obj(el, "referenceNaturalSize");
            int w = (int)J.Num(rn, "width", 0), h = (int)J.Num(rn, "height", 0);
            if (s == null || w < 1 || h < 1) return false;
            float k = J.Num(ts, "k", 1);
            int m = Mathf.Clamp(Mathf.Max(w, h) / 6, 20, 200); // 둘레에 여유
            var st = new PaintStack(w + m * 2, h + m * 2);
            var sh = s.Box(0, 0, 0, 0).Scaled(k).Box(m - (int)J.Num(ts, "imgX", 0), m - (int)J.Num(ts, "imgY", 0), 0, 0);
            var d = new PaintDoc(st.W, st.H, null);
            d.Render(null, sh);
            st.Load(new PaintLayer { Doc = d, Name = Loc.T("텍스트") + " 1", Shape = sh });
            StartPaint(st, el, -1, 1);
            paintRegion = new[] { m, m, m + w, m + h };
            ptool = PT.Text; shapeTab = 0;
            return true;
        }

        // ── 캔버스에서 글자 골라 분리 ── (두 번 누르거나, 오른쪽 클릭 → 글자 분리)
        Dictionary<string, object> pickEl;              // 글자를 고르는 중인 텍스트
        readonly HashSet<int> pickChars = new HashSet<int>();
        int pickDrag;                                   // 1 고르기, 2 고른 글자 옮기기
        Vector2 pickA, pickB; bool pickMoved;
        PaintShape pickShape; string pickRef;
        Rect PickBar { get { float w = 250, cx = (WW - (panelOpen ? PanelW : 0)) / 2; return Ui.R(cx - w / 2, TitleH + 8, w, 34); } }

        void StartTextPick(Dictionary<string, object> el)
        {
            if (TextStyle(el) == null) return;
            CommitEditIfAny();
            if (textDirty.Remove(el) && Rebake(el)) Changed(false);
            pickEl = el; pickChars.Clear(); pickDrag = 0; pickRef = null;
        }

        /// <summary>글자 모양 (크기 1배, 자리 0,0).</summary>
        PaintShape PickShape()
        {
            var ts = TextStyle(pickEl);
            if (ts == null) return null;
            string rf = J.Str(ts, "image");
            if (pickRef != rf) { pickShape = ReadShape(ts).Box(0, 0, 0, 0); pickRef = rf; pickChars.RemoveWhere(i => i >= pickShape.Chars.Count); }
            return pickShape;
        }

        /// <summary>텍스트 안의 자리 → 캔버스 자리 (늘린 크기·반전·회전까지).</summary>
        static Vector2 TextToCanvas(Dictionary<string, object> el, float x, float y)
        {
            var ts = J.Obj(el, "textStyle");
            float k = Mathf.Max(0.01f, J.Num(ts, "k", 1)), w = J.Num(el, "width", 1), h = J.Num(el, "height", 1);
            float u = (x - J.Num(ts, "imgX", 0) / k) / Mathf.Max(0.01f, J.Num(ts, "boxW", w)), v = (y - J.Num(ts, "imgY", 0) / k) / Mathf.Max(0.01f, J.Num(ts, "boxH", h));
            if (J.Bool(el, "imageFlipX", false)) u = 1 - u;
            if (J.Bool(el, "imageFlipY", false)) v = 1 - v;
            return new Vector2(J.Num(el, "dx", 0) + w / 2, J.Num(el, "dy", 0) + h / 2) + Rot(new Vector2((u - 0.5f) * w, (v - 0.5f) * h), J.Num(el, "rotation", 0));
        }

        Vector2 CanvasToScr(Vector2 p) { return new Vector2(canvasRect.x + (p.x - viewX) * Z, canvasRect.y + (p.y - viewY) * Z); }

        Vector2[] CharScr(PaintShape s, int i)
        {
            var q = s.CharQuad(i); var o = new Vector2[4];
            for (int j = 0; j < 4; j++) o[j] = CanvasToScr(TextToCanvas(pickEl, q[j * 2], q[j * 2 + 1]));
            return o;
        }

        static bool InQuad(Vector2[] q, Vector2 m) { return PaintShape.Inside(new[] { q[0].x, q[0].y, q[1].x, q[1].y, q[2].x, q[2].y, q[3].x, q[3].y }, m.x, m.y); }

        /// <summary>글자를 고르는 중이면 캔버스 입력을 대신 받아요.</summary>
        bool TextPickInput(Event e, bool interactive)
        {
            var m = e.mousePosition;
            if (pickEl == null)
            {
                if (e.type != EventType.MouseDown || e.button != 0 || e.clickCount != 2 || !interactive || e.control || e.command || e.shift) return false;
                int hit = HitElement(m);
                if (hit < 0 || elems[hit].Kind != 2) return false;
                var el = ElAt(Enc(2, elems[hit].Index));
                if (TextStyle(el) == null) return false;
                SelectSingle(2, elems[hit].Index);
                StartTextPick(el);
                e.Use();
                return true;
            }
            var list = ElemList(2);
            var s = list != null && list.Contains(pickEl) && ReferenceEquals(El(), pickEl) && !Multi ? PickShape() : null;
            if (s == null) { pickEl = null; pickDrag = 0; return false; }
            if (e.type == EventType.MouseDown && e.button == 0 && interactive)
            {
                if (PickBar.Contains(m)) return true; // 버튼은 DrawTextPick에서
                CommitEditIfAny();
                pickA = pickB = m; pickMoved = false;
                pickDrag = 1;
                foreach (int i in pickChars) if (InQuad(CharScr(s, i), m)) { pickDrag = 2; break; }
                e.Use();
                return true;
            }
            if (e.type == EventType.MouseDrag && pickDrag != 0)
            {
                pickB = m;
                if ((m - pickA).magnitude > 3 * K) pickMoved = true;
                if (pickDrag == 1 && pickMoved)
                {
                    var r = Rect.MinMaxRect(Mathf.Min(pickA.x, m.x), Mathf.Min(pickA.y, m.y), Mathf.Max(pickA.x, m.x), Mathf.Max(pickA.y, m.y));
                    pickChars.Clear();
                    for (int i = 0; i < s.Chars.Count; i++) { var q = CharScr(s, i); if (TouchChar(r, q[0], q[1], q[2], q[3])) pickChars.Add(i); }
                }
                e.Use();
                return true;
            }
            if (e.rawType == EventType.MouseUp && pickDrag != 0)
            {
                int was = pickDrag; pickDrag = 0;
                if (was == 2 && pickMoved) SplitPicked((pickB - pickA) / Z);
                else if (!pickMoved)
                {
                    // 그냥 누른 것: 글자 하나 고르기·빼기, 글자 밖이면 끝내기
                    int at = -1;
                    for (int i = 0; i < s.Chars.Count; i++) if (InQuad(CharScr(s, i), pickA)) at = i;
                    if (at < 0) { if (pickChars.Count > 0) pickChars.Clear(); else pickEl = null; }
                    else if (!pickChars.Remove(at)) pickChars.Add(at);
                }
                if (e.type == EventType.MouseUp) e.Use();
                return true;
            }
            return false; // 휠 확대·오른쪽 끌기는 그대로
        }

        void DrawTextPick(Event e)
        {
            if (pickEl == null) return;
            var s = TextStyle(pickEl) != null ? PickShape() : null;
            if (s == null) { pickEl = null; return; }
            if (e.type == EventType.Repaint && LineMat())
            {
                var view = canvasRect; view.height = (BarY - TitleH) * K;
                if (panelOpen) view.xMax = wx + PanelX * K;
                var d = pickDrag == 2 && pickMoved ? pickB - pickA : Vector2.zero;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
                lineMat.SetPass(0);
                GL.Begin(GL.LINES);
                for (int i = 0; i < s.Chars.Count; i++)
                {
                    var q = CharScr(s, i);
                    if (pickChars.Contains(i)) HatchQuad(view, q[0] + d, q[1] + d, q[2] + d, q[3] + d);
                    else { GL.Color(new Color(1, 1, 1, 0.35f)); for (int j = 0; j < 4; j++) PLine(view, q[j], q[(j + 1) % 4]); }
                }
                if (pickDrag == 1 && pickMoved) QuadLine(view, new[] { pickA.x, pickA.y, pickB.x, pickA.y, pickB.x, pickB.y, pickA.x, pickB.y }, false);
                GL.End();
                GL.PopMatrix();
            }
            // 위쪽 안내 + 버튼
            var b = PickBar;
            float bx = (b.x - Ui.Ox) / K, by = (b.y - Ui.Oy) / K;
            Ui.Box(b, Ui.PanelBg, 9, Ui.PopupBorder, 1);
            Ui.Text(Ui.R(bx + 11, by, 134, 34), pickChars.Count > 0 ? Loc.F("{0}글자 골랐어요", pickChars.Count) : Loc.T("분리할 글자를 드래그해 주세요"), 11, Ui.Value);
            bool can = pickChars.Count > 0 && pickChars.Count < s.Chars.Count;
            if (PBtn(bx + 146, by + 5, 48, 24, "분리", true, can)) SplitPicked(Vector2.zero);
            else if (PBtn(bx + 198, by + 5, 46, 24, "취소", false, true)) { pickEl = null; pickDrag = 0; }
        }

        /// <summary>고른 글자를 따로 떼어 내요. move: 떼어 낸 글자를 옮길 거리 (캔버스 px).</summary>
        void SplitPicked(Vector2 move)
        {
            var el = pickEl; var list = ElemList(2);
            int at = el != null && list != null ? list.IndexOf(el) : -1;
            var s = at >= 0 && TextStyle(el) != null ? PickShape() : null;
            if (s == null || pickChars.Count == 0) return;
            var picked = new List<PaintShape>();
            var parts = s.Split(pickChars, picked);
            if (picked.Count == 0) return;
            if (parts.Count < 2)
            {
                // 전부 고른 것: 옮기기만
                el["dx"] = Round(J.Num(el, "dx", 0) + move.x); el["dy"] = Round(J.Num(el, "dy", 0) + move.y);
                pickEl = null; Changed(false);
                return;
            }
            var made = new List<object>(); var on = new List<int>();
            float sx = J.Num(el, "width", 1) / Mathf.Max(0.01f, J.Num(J.Obj(el, "textStyle"), "boxW", 1)), sy = J.Num(el, "height", 1) / Mathf.Max(0.01f, J.Num(J.Obj(el, "textStyle"), "boxH", 1));
            foreach (var p in parts)
            {
                var o = PlaceText(el, el, p, sx, sy, picked.Contains(p) ? move : Vector2.zero);
                if (o == null) { Toast("텍스트를 그리지 못했어요"); return; }
                o.Remove("layerName");
                if (made.Count > 0) o["id"] = Guid.NewGuid().ToString();
                if (picked.Contains(p)) on.Add(at + made.Count);
                made.Add(o);
            }
            list.RemoveAt(at);
            list.InsertRange(at, made);
            pickEl = null; pickChars.Clear(); pickDrag = 0;
            SelectSingle(2, on[0]);
            foreach (int i in on) sel.Add(Enc(2, i));
            Changed(false);
            Toast("글자를 분리했어요 (Ctrl+Z로 되돌리기)");
        }

        /// <summary>like를 본떠 만든 새 텍스트. p의 자리(X, Y)는 at의 글자 좌표예요.</summary>
        Dictionary<string, object> PlaceText(Dictionary<string, object> like, Dictionary<string, object> at, PaintShape p, float sx, float sy, Vector2 move)
        {
            var o = Json.Parse(Json.Write(like)) as Dictionary<string, object>;
            var ts = J.Obj(o, "textStyle");
            PutShape(ts, p);
            byte[] png; int w, h; float k;
            if (!BakeText(ts, sx, sy, out png, out w, out h, out k)) return null;
            string rf = ov.AddImage(png, "png", true);
            float bw = w / k, bh = h / k;
            // 새 그림의 가운데가 원래 텍스트에서 있던 자리로
            var c = new Vector2(p.X + J.Num(ts, "imgX", 0) / k + bw / 2, p.Y + J.Num(ts, "imgY", 0) / k + bh / 2);
            if (at != null) c = TextToCanvas(at, c.x, c.y);
            c += move;
            ts["image"] = rf; ts["boxW"] = Math.Round(bw, 3); ts["boxH"] = Math.Round(bh, 3);
            o["baseImage"] = rf;
            o["referenceNaturalSize"] = new Dictionary<string, object> { { "source", rf }, { "width", (double)w }, { "height", (double)h } };
            o["width"] = Math.Round(bw * sx, 3); o["height"] = Math.Round(bh * sy, 3);
            o["dx"] = Math.Round(c.x - bw * sx / 2, 2); o["dy"] = Math.Round(c.y - bh * sy / 2, 2);
            if (textPending) textWait.Add(o);
            TrackText(o, rf);
            return o;
        }

        /// <summary>같이 고른 것 중 텍스트들.</summary>
        List<Dictionary<string, object>> PickedTexts()
        {
            var o = new List<Dictionary<string, object>>();
            foreach (var e in Selected()) if (KindOf(e) == 2) { var el = ElAt(e); if (TextStyle(el) != null) o.Add(el); }
            return o;
        }

        /// <summary>고른 텍스트들을 왼쪽부터 하나로 (모양은 맨 왼쪽 것).</summary>
        void JoinPicked()
        {
            var els = PickedTexts(); var list = ElemList(2);
            if (els.Count < 2 || list == null) { Toast("텍스트를 두 개 이상 골라 주세요"); return; }
            // 뒤에 있는 것부터 (앞뒤 순서가 그대로 남게)
            els.Sort((a, b) => { int c = J.Num(a, "zIndex", 0).CompareTo(J.Num(b, "zIndex", 0)); return c != 0 ? c : list.IndexOf(a).CompareTo(list.IndexOf(b)); });
            var sh = new List<PaintShape>();
            foreach (var el in els)
            {
                if (textDirty.Remove(el)) Rebake(el);
                var ts = TextStyle(el);
                var s = ReadShape(ts).Box(0, 0, 0, 0);
                float kx = J.Num(el, "width", 1) / Mathf.Max(0.01f, J.Num(ts, "boxW", 1)), ky = J.Num(el, "height", 1) / Mathf.Max(0.01f, J.Num(ts, "boxH", 1));
                bool plain = Mathf.Abs(kx - ky) < 0.01f * kx && J.Num(el, "rotation", 0) % 360 == 0 && !J.Bool(el, "imageFlipX", false) && !J.Bool(el, "imageFlipY", false);
                float k = plain ? (kx + ky) / 2 : Mathf.Sqrt(Mathf.Max(0.0001f, kx * ky));
                if (Mathf.Abs(k - 1) < 0.005f) k = 1;
                var q = s.Quad();
                var p = TextToCanvas(el, 0, 0);
                if (k != 1) s = s.Scaled(Mathf.Clamp(k, 0.1f, 20f));
                s = s.Box(p.x, p.y, 0, 0);
                if (!plain)
                {
                    // 돌리거나 늘리거나 뒤집은 텍스트: 네 모서리를 지금 보이는 자리로
                    var c = new float[8];
                    for (int i = 0; i < 4; i++) { var v = TextToCanvas(el, q[i * 2], q[i * 2 + 1]); c[i * 2] = v.x; c[i * 2 + 1] = v.y; }
                    s = s.Bend(c);
                }
                sh.Add(s.Faded(Mathf.Clamp01(J.Num(el, "imageOpacity", 100) / 100f)));
            }
            var keep = els[0];
            foreach (var el in els) if (J.Num(el, "dx", 0) < J.Num(keep, "dx", 0)) keep = el;
            // 돌리기·뒤집기·불투명도는 조각에 들어갔으니 요소에서는 빼요
            var like = Json.Parse(Json.Write(keep)) as Dictionary<string, object>;
            like["rotation"] = 0.0; like.Remove("imageFlipX"); like.Remove("imageFlipY"); like.Remove("imageOpacity");
            like["zIndex"] = els[els.Count - 1]["zIndex"];
            var o = PlaceText(like, null, PaintShape.Join(sh), 1, 1, Vector2.zero);
            if (o == null) { Toast("텍스트를 그리지 못했어요"); return; }
            o.Remove("layerName");
            list[list.IndexOf(keep)] = o;
            foreach (var el in els) if (el != keep) list.Remove(el);
            selKind = -1; sel.Clear();
            SelectSingle(2, list.IndexOf(o));
            Changed(false);
            Toast("텍스트를 하나로 연결했어요");
        }
    }
}
