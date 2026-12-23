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

        void AddTextElement(float cx, float cy)
        {
            var ts = new Dictionary<string, object>
            {
                { "kind", "text" }, { "text", Loc.T("텍스트") }, { "font", "Pretendard Variable" }, { "weight", 700.0 }, { "size", 40.0 }, { "spacing", 0.0 }, { "color", "#FFFFFF" },
            };
            byte[] png; int w, h; float k;
            if (!BakeText(ts, 1, 1, out png, out w, out h, out k)) { Toast("텍스트를 그리지 못했어요"); return; }
            string rf = ov.AddImage(png, "png", true);
            AddSpriteWith(rf, w, h, cx, cy, w / k, h / k, "텍스트를 추가했어요");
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
            ts["text"] = v;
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
        readonly Dictionary<Dictionary<string, object>, KeyValuePair<string, string>> textFresh = new Dictionary<Dictionary<string, object>, KeyValuePair<string, string>>();

        /// <summary>설정을 바꿨을 때: 같이 고른 텍스트에도 넣고 다시 굽기.</summary>
        void TextChanged(Dictionary<string, object> el, params string[] keys)
        {
            textDirty.Add(el);
            if (!Multi || !ReferenceEquals(el, El())) return;
            var ts = TextStyle(el);
            foreach (var e in sel)
            {
                if (KindOf(e) != 2 || IndexOf(e) == selIndex) continue;
                var o = ElAt(e); var t = TextStyle(o);
                if (t == null || ts == null) continue;
                foreach (var k in keys) { if (ts.ContainsKey(k)) t[k] = Json.Parse(Json.Write(ts[k])); else t.Remove(k); }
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
            KeyValuePair<string, string> fr;
            if (textFresh.TryGetValue(el, out fr) && fr.Key == was && ReferenceEquals(fr.Value, undoBase)) DropImage(was);
            TrackText(el, rf);
            return true;
        }

        void TrackText(Dictionary<string, object> el, string rf)
        {
            if (textFresh.Count > 200) textFresh.Clear();
            textFresh[el] = new KeyValuePair<string, string>(rf, undoBase);
        }

        /// <summary>아무도 안 쓰면 프리셋에서 빼요.</summary>
        void DropImage(string rf)
        {
            var p = ov.CurrentPreset;
            if (rf == null || !rf.StartsWith(Preset.ImagePrefix)) return;
            var tabs = J.Obj(p.Root, "spritePositions");
            if (tabs != null && Json.Write(tabs).Contains(rf)) return;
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
    }
}
