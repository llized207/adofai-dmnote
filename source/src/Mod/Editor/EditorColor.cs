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
    /// <summary>
    /// 색 하나를 읽고 쓰는 방법. 단색(colorKey)과 그라데이션(gradKey)을 같이 다뤄요.
    /// 입력(눌림) 상태는 그 상태 값이 없으면 대기 값을 보여줘요 (DM Note와 같음).
    /// </summary>
    public sealed class CAcc
    {
        readonly Dictionary<string, object> el;
        readonly string colorKey, gradKey;
        readonly RGBA def;
        readonly Dictionary<string, object> fbEl;
        readonly string fbColor, fbGrad;
        public Func<RGBA> Fallback;
        Func<RGBA> customGet; Func<Gradient> customGetG; Action<RGBA> customSet; Action<Gradient> customSetG;
        public Action OnChanged;

        public CAcc(Dictionary<string, object> el, string colorKey, string gradKey, RGBA def, Dictionary<string, object> fbEl, string fbColor, string fbGrad)
        {
            this.el = el; this.colorKey = colorKey; this.gradKey = gradKey; this.def = def;
            this.fbEl = fbEl; this.fbColor = fbColor; this.fbGrad = fbGrad;
        }

        CAcc() { }

        bool OwnValue { get { return el != null && (J.Raw(el, colorKey) is string || (gradKey != null && J.Raw(el, gradKey) != null)); } }

        public RGBA Get()
        {
            if (customGet != null) return customGet();
            RGBA c;
            if (Css.TryParseColor(J.Str(el, colorKey), out c)) return c;
            if (fbEl != null && Css.TryParseColor(J.Str(fbEl, fbColor), out c)) return c;
            return Fallback != null ? Fallback() : def;
        }

        public Gradient GetG()
        {
            if (customGetG != null) return customGetG();
            if (gradKey != null)
            {
                var g = Gradient.Parse(J.Raw(el, gradKey));
                if (g != null) return g;
            }
            if (!OwnValue && fbEl != null && fbGrad != null) return Gradient.Parse(J.Raw(fbEl, fbGrad));
            return null;
        }

        public void Set(RGBA c)
        {
            if (customSet != null) customSet(c);
            else { el[colorKey] = EditorWindow.ColorString(c); if (gradKey != null) el.Remove(gradKey); }
            if (OnChanged != null) OnChanged();
        }

        public void SetG(Gradient g)
        {
            if (customSetG != null) customSetG(g);
            else if (gradKey != null)
            {
                el[gradKey] = EditorWindow.GradToJson(g);
                el[colorKey] = EditorWindow.ColorString(g.Stops[0].Color); // DM Note도 대표 색을 같이 둬요
            }
            if (OnChanged != null) OnChanged();
        }

        public bool CanGradient { get { return gradKey != null || customSetG != null; } }

        /// <summary>단색 + 그라데이션 (그림자 색 등, 저장 자리를 직접 정해요).</summary>
        public static CAcc CustomG(Func<RGBA> get, Action<RGBA> set, Func<Gradient> getG, Action<Gradient> setG)
        {
            return new CAcc { customGet = get, customSet = set, customGetG = getG, customSetG = setG };
        }

        /// <summary>단색만.</summary>
        public static CAcc Custom(Func<RGBA> get, Action<RGBA> set)
        {
            return new CAcc { customGet = get, customSet = set };
        }

        /// <summary>노트 색: noteColor(문자열 또는 위아래 그라데이션) + noteGradient.</summary>
        public static CAcc Note(Dictionary<string, object> el)
        {
            var a = new CAcc();
            a.customGet = () =>
            {
                object v = J.Raw(el, "noteColor");
                RGBA col;
                if (v is string && Css.TryParseColor((string)v, out col)) return col;
                if (v is Dictionary<string, object>) return Css.ParseOr(J.Str(v, "bottom"), RGBA.White);
                return RGBA.White;
            };
            a.customGetG = () =>
            {
                var g = Gradient.Parse(J.Raw(el, "noteGradient"));
                if (g != null) return g;
                object v = J.Raw(el, "noteColor");
                if (v is Dictionary<string, object> && J.Str(v, "type") == "gradient")
                {
                    var gg = new Gradient { Angle = 0 };
                    gg.Stops.Add(new GradientStop { Pos = 0, Color = Css.ParseOr(J.Str(v, "bottom"), RGBA.White) });
                    gg.Stops.Add(new GradientStop { Pos = 1, Color = Css.ParseOr(J.Str(v, "top"), RGBA.White) });
                    return gg;
                }
                return null;
            };
            a.customSet = col => { el["noteColor"] = EditorWindow.ColorString(col.WithAlpha(1)); el.Remove("noteGradient"); };
            a.customSetG = g => { el["noteGradient"] = EditorWindow.GradToJson(g); el["noteColor"] = EditorWindow.ColorString(g.Stops[0].Color.WithAlpha(1)); };
            return a;
        }

        /// <summary>카운터 숫자 색: counter.fill.idle/active + fillIdleGradient/fillActiveGradient.</summary>
        public static CAcc CounterFill(Dictionary<string, object> el, bool active)
        {
            string side = active ? "active" : "idle", gk = active ? "fillActiveGradient" : "fillIdleGradient";
            RGBA def = active ? Css.Rgba(20, 20, 24, 0.9f) : Css.Rgba(237, 238, 242, 0.78f);
            Func<Dictionary<string, object>> cs = () => { var d = J.Obj(el, "counter"); if (d == null) { d = new Dictionary<string, object>(); el["counter"] = d; } return d; };
            var a = new CAcc();
            a.customGet = () => Css.ParseOr(J.Str(J.Obj(J.Obj(el, "counter"), "fill"), side), def);
            a.customGetG = () => Gradient.Parse(J.Raw(J.Obj(el, "counter"), gk));
            a.customSet = col =>
            {
                var c = cs();
                var fill = J.Obj(c, "fill");
                if (fill == null) { fill = new Dictionary<string, object>(); c["fill"] = fill; }
                fill[side] = EditorWindow.ColorString(col);
                c.Remove(gk);
            };
            a.customSetG = g => { cs()[gk] = EditorWindow.GradToJson(g); };
            return a;
        }
    }

    public sealed partial class EditorWindow
    {
        bool activeState;              // 색 편집: 대기 / 입력

        public static string ColorString(RGBA c)
        {
            int r = Mathf.RoundToInt(c.R * 255), g = Mathf.RoundToInt(c.G * 255), b = Mathf.RoundToInt(c.B * 255);
            if (c.A >= 0.999f) return string.Format("#{0:X2}{1:X2}{2:X2}", r, g, b);
            return string.Format(CultureInfo.InvariantCulture, "rgba({0}, {1}, {2}, {3:0.###})", r, g, b, c.A);
        }

        public static Dictionary<string, object> GradToJson(Gradient g)
        {
            var stops = new List<GradientStop>(g.Stops);
            stops.Sort((a, b) => a.Pos.CompareTo(b.Pos));
            var list = new List<object>();
            foreach (var s in stops)
                list.Add(new Dictionary<string, object> { { "color", ColorString(s.Color) }, { "pos", Math.Round(s.Pos, 4) } });
            return new Dictionary<string, object> { { "angle", Math.Round(g.Angle, 2) }, { "stops", list } };
        }

        static Gradient CloneG(Gradient g)
        {
            var c = new Gradient { Angle = g.Angle };
            foreach (var s in g.Stops) c.Stops.Add(new GradientStop { Pos = s.Pos, Color = s.Color });
            return c;
        }

        static Gradient SortedG(Gradient g)
        {
            var c = CloneG(g);
            c.Stops.Sort((a, b) => a.Pos.CompareTo(b.Pos));
            return c;
        }

        // ── 색 고르기 상태 ──
        Row cpRow;
        bool cpGrad;
        Gradient cpG;              // 편집 중 그라데이션 (정지점 순서 유지, 쓸 때 정렬)
        int cpSel;
        float cpH, cpS, cpV, cpA;
        int cpDrag;                // 1 채도·명도 2 색상 3 투명도 4 그라데이션 막대 정지점
        bool cpModeMenu;
        bool cpChanged;
        const float PW = 168;      // 피커 너비 (DM Note)

        CAcc CpAcc() { return cpRow.Acc(activeState && cpRow.Stateful); }

        void OpenColorPicker(Rect swatchScreen, Row row)
        {
            CommitEditIfAny();
            cpRow = row;
            cpSel = 0;
            cpModeMenu = false;
            cpChanged = false;
            LoadPicker();
            Palette.EnsureLoaded();
            // "이 키뷰어" 칸: 지금 고른 요소(키·이미지 등)에 쓰인 색만
            try
            {
                var picked = new List<Dictionary<string, object>>();
                foreach (var e in Selected()) { var el = ElAt(e); if (el != null) picked.Add(el); }
                Palette.CollectFrom(picked, presetSolid, presetGrad);
            }
            catch (Exception) { presetSolid.Clear(); presetGrad.Clear(); }
            pop = Pop.Color;
            float hh = PickerHeight();
            float px = wx + (PanelX - PW - 8) * K;
            float py = Mathf.Clamp(swatchScreen.y - 60 * K, wy + 34 * K, wy + (BarY - 4) * K - hh * K);
            popRect = new Rect(px, py, PW * K, hh * K);
            if (sub != SubPop.None)
            {
                // 설정하기 창 위에 (오른쪽 끝 맞춤). 위에 자리가 모자라면 창 맨 위까지만 올려요.
                popRect.x = Mathf.Max(wx + 8 * K, subRect.xMax - PW * K);
                popRect.y = Mathf.Max(wy + 34 * K, subRect.y - hh * K - 8 * K);
            }
            FitPicker();
        }

        /// <summary>높이가 바뀌면 (단색 ↔ 그라데이션) 창 안에 다 보이게 자리도 맞춰요.</summary>
        void FitPicker()
        {
            popRect.height = PickerHeight() * K;
            popRect.y = Mathf.Max(wy + 4 * K, Mathf.Min(popRect.y, wy + (BarY - 4) * K - popRect.height));
        }

        float PickerHeight()
        {
            float h = 10;
            if (cpRow.Stateful) h += 26 + 12;
            if (cpGrad) h += 12 + 12 + (cpRow.NoAngle ? 0 : 26 + 12);
            h += 118 + 12 + 10 + 6 + 10 + 12 + 26 + 12 + 16 + 6 + 16 + 12;
            h += 20 + 8; // 팔레트 탭 (최근 / 고정 / 이 키뷰어)
            if (CpAcc().CanGradient) h += 26 + 10; else h += -2;
            return h;
        }

        void LoadPicker()
        {
            var a = CpAcc();
            var g = a.GetG();
            if (g != null && g.Stops.Count >= 2)
            {
                cpGrad = true;
                cpG = SortedG(g);
                cpSel = Mathf.Clamp(cpSel, 0, cpG.Stops.Count - 1);
                SetHsv(cpG.Stops[cpSel].Color);
            }
            else
            {
                cpGrad = false;
                cpG = null;
                SetHsv(a.Get());
            }
        }

        void SetHsv(RGBA c)
        {
            float h, s, v;
            Color.RGBToHSV(new Color(c.R, c.G, c.B), out h, out s, out v);
            // 회색일 때 색상·채도를 잃지 않게
            if (s > 0.001f && v > 0.001f) cpH = h;
            if (v > 0.001f) cpS = s;
            cpV = v;
            cpA = c.A;
        }

        RGBA CpColor()
        {
            var col = Color.HSVToRGB(cpH, cpS, cpV);
            return new RGBA(col.r, col.g, col.b, cpA);
        }

        void ApplyPicker()
        {
            var a = CpAcc();
            { var prevOc = a.OnChanged; a.OnChanged = () => { if (prevOc != null) prevOc(); Changed(); }; }
            if (cpGrad) { cpG.Stops[cpSel].Color = CpColor(); a.SetG(SortedG(cpG)); }
            else a.Set(CpColor());
            cpChanged = true;
        }

        void WriteGradient()
        {
            var a = CpAcc();
            { var prevOc = a.OnChanged; a.OnChanged = () => { if (prevOc != null) prevOc(); Changed(); }; }
            a.SetG(SortedG(cpG));
            cpChanged = true;
        }

        void SetMode(bool gradient)
        {
            if (gradient == cpGrad) return;
            var a = CpAcc();
            { var prevOc = a.OnChanged; a.OnChanged = () => { if (prevOc != null) prevOc(); Changed(); }; }
            if (gradient)
            {
                var c = CpColor();
                cpG = new Gradient { Angle = 180 };
                cpG.Stops.Add(new GradientStop { Pos = 0, Color = c });
                cpG.Stops.Add(new GradientStop { Pos = 1, Color = c.WithAlpha(0) });
                cpSel = 0;
                cpGrad = true;
                a.SetG(SortedG(cpG));
            }
            else
            {
                var c = cpG.Stops[cpSel].Color;
                cpGrad = false;
                cpG = null;
                a.Set(c);
                SetHsv(c);
            }
            cpChanged = true;
            FitPicker();
        }

        void EndColorEdit()
        {
            if (cpRow != null && cpChanged) RememberColor();
            cpRow = null;
            cpDrag = 0;
            gradDrag = 0;
        }

        // ── 최근 색 (DM Note 팔레트: 단색 7, 그라데이션 7) ──
        void RememberColor()
        {
            // 프리셋과 상관없이 palette.json에 (키뷰어를 바꿔도 남아요)
            if (cpGrad && cpG != null) Palette.Remember(Json.Write(GradToJson(cpG)), true);
            else Palette.Remember(ColorString(CpColor()), false);
        }

        // 이 키뷰어(프리셋)에 쓰인 색: 색 고르기를 열 때 한 번 모아요
        readonly List<string> presetSolid = new List<string>(), presetGrad = new List<string>();

        // ── 그리기 텍스처 ──
        readonly Dictionary<string, Texture2D> pickTex = new Dictionary<string, Texture2D>();

        Texture2D PickTexture(string key, int w, int h, Func<int, int, PRGBA> paint, float radius)
        {
            Texture2D t;
            if (pickTex.TryGetValue(key, out t)) return t;
            if (pickTex.Count > 48) DestroyPickerTextures();
            var cv = new Canvas(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cov = radius > 0 ? Sdf.Cov(Sdf.RoundRect(x + 0.5f, y + 0.5f, 0, 0, w, h, radius)) : 1f;
                    if (cov > 0) cv.Over(x, y, paint(x, y), cov);
                }
            t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.LoadRawTextureData(cv.ToRgba32(true));
            t.Apply(false, true);
            pickTex[key] = t;
            return t;
        }

        static PRGBA Checker(int x, int y, float cell)
        {
            bool even = ((int)(x / cell) + (int)(y / cell)) % 2 == 0;
            return even ? new PRGBA(0.80f, 0.80f, 0.81f, 1f) : new PRGBA(0.56f, 0.56f, 0.58f, 1f);
        }

        static PRGBA Over(PRGBA top, PRGBA bottom)
        {
            float k = 1 - top.A;
            return new PRGBA(top.R + bottom.R * k, top.G + bottom.G * k, top.B + bottom.B * k, top.A + bottom.A * k);
        }

        void DestroyPickerTextures()
        {
            foreach (var t in swatchCache.Values) if (t != null) Destroy(t);
            swatchCache.Clear();
            foreach (var t in pickTex.Values) if (t != null) Destroy(t);
            pickTex.Clear();
        }

        void Knob(Vector2 c, float d, Color fill, Color ring, float ringW)
        {
            Ui.Box(new Rect(c.x - d / 2, c.y - d / 2, d, d), fill, d / K / 2f, ring, ringW);
        }

        // ── 피커 그리기 ──
        bool cpPicking;

        /// <summary>스포이트 결과 받기 (매 프레임).</summary>
        void PollScreenPicker()
        {
            if (!cpPicking) return;
            Color32 c; bool ok;
            if (!ScreenPicker.Poll(out c, out ok)) { if (!ScreenPicker.Active) cpPicking = false; return; }
            cpPicking = false;
            if (!ok || pop != Pop.Color || cpRow == null) return;
            SetHsv(new RGBA(c.r / 255f, c.g / 255f, c.b / 255f, cpA));
            ApplyPicker();
            Toast(Loc.F("#{0:X2}{1:X2}{2:X2} 색을 가져왔어요", c.r, c.g, c.b));
        }

        void DrawColorPicker(Event e)
        {
            var r = popRect;
            Ui.Box(r, Ui.Popup, 12, Ui.PopupBorder, 1);
            float x0 = r.x + 10 * K, w = (PW - 20) * K, y = r.y + 10 * K;
            var m = e.mousePosition;
            var a = CpAcc();

            // 대기 / 입력
            if (cpRow.Stateful)
            {
                var tr = new Rect(x0, y, w, 26 * K);
                Ui.Box(tr, Ui.Hex("#1d1d1f"), 7);
                for (int i = 0; i < 2; i++)
                {
                    var sr = new Rect(x0 + 2 * K + i * (w - 4 * K) / 2, y + 2 * K, (w - 4 * K) / 2, 22 * K);
                    bool on = (i == 1) == activeState;
                    if (on) Ui.Box(sr, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                    Ui.Text(sr, i == 0 ? "대기" : "입력", 11.5f, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                    if (Ui.Click(sr) && !on) { if (cpChanged) RememberColor(); activeState = i == 1; cpSel = 0; cpChanged = false; LoadPicker(); FitPicker(); return; }
                }
                y += 38 * K;
            }

            // 그라데이션 막대 (정지점)
            Rect gbar = default(Rect);
            if (cpGrad)
            {
                gbar = new Rect(x0, y, w, 12 * K);
                if (e.type == EventType.Repaint)
                {
                    var sg = SortedG(cpG);
                    int tw = Mathf.Max(8, Mathf.RoundToInt(gbar.width)), th = Mathf.Max(4, Mathf.RoundToInt(gbar.height));
                    var tex = PickTexture("gbar|" + tw + "|" + GradKey(sg), tw, th, (px, py) => Over(sg.Sample((px + 0.5f) / tw), Checker(px, py, th / 2f)), th / 2f);
                    GUI.DrawTexture(gbar, tex);
                }
                for (int i = 0; i < cpG.Stops.Count; i++)
                {
                    var st = cpG.Stops[i];
                    var kc = new Vector2(gbar.x + 6 * K + st.Pos * (gbar.width - 12 * K), gbar.center.y);
                    var col = st.Color;
                    Knob(kc, 13 * K, new Color(col.R, col.G, col.B, 1), i == cpSel ? Ui.Accent : Color.white, i == cpSel ? 2.5f : 2f);
                }
                y += 24 * K;
                if (!cpRow.NoAngle)
                {
                    // 방향 (0° 아래→위, 90° 왼→오른쪽, 180° 위→아래)
                    float ang = SlideNow("cp_ang", cpG.Angle); SlideRange sr; SlideRange.Find("cp_ang", out sr);
                    Action<float> setAng = v => { if (pop != Pop.Color || cpG == null) return; cpG.Angle = Norm(Mathf.Round(v)); WriteGradient(); };
                    var ar = new Rect(x0, y, 62 * K, 26 * K);
                    Ui.Box(ar, Ui.Hex("#1d1d1f"), 7, Ui.Hex("#2e2e31"), 1);
                    Ui.IconAt(new Rect(ar.x + 7 * K, ar.center.y - 6 * K, 12 * K, 12 * K), "angle", Ui.Dim);
                    ValueField("cp_ang", new Rect(ar.x + 18 * K, ar.y, ar.width - 20 * K, ar.height), Mathf.RoundToInt(ang) + "°", setAng, false);
                    SlideBar("cp_ang", (ar.xMax - Ui.Ox) / K + 12, (ar.center.y - Ui.Oy) / K, w / K - 62 - 20, ang, sr, setAng);
                    y += 38 * K;
                }
            }

            // 채도·명도
            var sv = new Rect(x0, y, w, 118 * K);
            if (e.type == EventType.Repaint)
            {
                int tw = Mathf.Max(8, Mathf.RoundToInt(sv.width / 2)), th = Mathf.Max(8, Mathf.RoundToInt(sv.height / 2));
                float hh = Mathf.Round(cpH * 360f) / 360f;
                var tex = PickTexture("sv|" + tw + "x" + th + "|" + hh, tw, th, (px, py) =>
                {
                    var c = Color.HSVToRGB(hh, px / (float)(tw - 1), 1 - py / (float)(th - 1));
                    return new PRGBA(c.r, c.g, c.b, 1);
                }, 4f);
                GUI.DrawTexture(sv, tex);
            }
            Knob(new Vector2(sv.x + cpS * sv.width, sv.y + (1 - cpV) * sv.height), 11 * K, new Color(0, 0, 0, 0), Color.white, 2f);
            y += 130 * K;

            // 색상 · 투명도
            var hue = new Rect(x0, y, w, 10 * K);
            var alp = new Rect(x0, y + 16 * K, w, 10 * K);
            if (e.type == EventType.Repaint)
            {
                int tw = Mathf.Max(8, Mathf.RoundToInt(hue.width)), th = Mathf.Max(4, Mathf.RoundToInt(hue.height));
                GUI.DrawTexture(hue, PickTexture("hue|" + tw, tw, th, (px, py) => { var c = Color.HSVToRGB(px / (float)(tw - 1), 1, 1); return new PRGBA(c.r, c.g, c.b, 1); }, th / 2f));
                var cc = CpColor();
                string ck = "alp|" + tw + "|" + Mathf.RoundToInt(cc.R * 255) + "," + Mathf.RoundToInt(cc.G * 255) + "," + Mathf.RoundToInt(cc.B * 255);
                GUI.DrawTexture(alp, PickTexture(ck, tw, th, (px, py) => Over(new PRGBA(cc.R, cc.G, cc.B, 1).Scale(px / (float)(tw - 1)), Checker(px, py, th / 2f)), th / 2f));
            }
            var hc = Color.HSVToRGB(cpH, 1, 1);
            Knob(new Vector2(hue.x + 5 * K + cpH * (hue.width - 10 * K), hue.center.y), 13 * K, hc, Color.white, 2.5f);
            var cpc = CpColor();
            Knob(new Vector2(alp.x + 5 * K + cpA * (alp.width - 10 * K), alp.center.y), 13 * K, new Color(cpc.R, cpc.G, cpc.B, 1), Color.white, 2.5f);
            y += 38 * K;

            // hex · 투명도 입력
            var dropR = new Rect(x0, y, 26 * K, 26 * K);
            bool picking = ScreenPicker.Active && cpPicking;
            Ui.Box(dropR, picking ? Ui.Accent : (Ui.Hover(dropR) ? Ui.PillHover : Ui.Hex("#1d1d1f")), 7, Ui.Hex("#2e2e31"), 1);
            Ui.IconAt(new Rect(dropR.x + 6 * K, dropR.y + 6 * K, 14 * K, 14 * K), "pipette", picking ? Color.white : Ui.Label);
            if (Ui.Click(dropR))
            {
                if (picking) { ScreenPicker.Cancel(); }
                else if (ScreenPicker.Start()) { cpPicking = true; Toast("화면 아무 곳이나 클릭하면 그 색을 가져와요 (오른쪽 클릭·Esc 취소)"); }
                else Toast("스포이트는 Windows에서만 써요");
            }
            if (picking)
            {
                Color32 lc;
                if (ScreenPicker.Live(out lc)) cpc = new RGBA(lc.r / 255f, lc.g / 255f, lc.b / 255f, cpA);
            }
            var hexR = new Rect(x0 + 32 * K, y, w - 86 * K, 26 * K);
            var aR = new Rect(x0 + w - 48 * K, y, 48 * K, 26 * K);
            Ui.Box(hexR, Ui.Hex("#1d1d1f"), 7, Ui.Hex("#2e2e31"), 1);
            Ui.Box(aR, Ui.Hex("#1d1d1f"), 7, Ui.Hex("#2e2e31"), 1);
            Ui.Box(new Rect(hexR.x + 8 * K, hexR.center.y - 5 * K, 10 * K, 10 * K), new Color(cpc.R, cpc.G, cpc.B, 1), 2.5f);
            string hex = string.Format("{0:X2}{1:X2}{2:X2}", Mathf.RoundToInt(cpc.R * 255), Mathf.RoundToInt(cpc.G * 255), Mathf.RoundToInt(cpc.B * 255));
            TextFieldScreen("cp_hex", new Rect(hexR.x + 22 * K, hexR.y, hexR.width - 26 * K, hexR.height), hex, s =>
            {
                RGBA c2;
                string t = s.Trim().TrimStart('#');
                if (Css.TryParseColor("#" + t, out c2)) { SetHsv(c2.WithAlpha(cpA)); ApplyPicker(); }
            }, TextAnchor.MiddleLeft);
            TextFieldScreen("cp_a", aR, Mathf.RoundToInt(cpA * 100).ToString(), s =>
            {
                float v;
                if (float.TryParse(s.Replace("%", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { cpA = Mathf.Clamp01(v / 100f); ApplyPicker(); }
            }, TextAnchor.MiddleCenter);
            y += 38 * K;

            // 팔레트 탭: 최근 / 고정 / 이 키뷰어 (오른쪽 클릭 = 고정·고정 해제)
            {
                float tw = w / 3f;
                for (int ti = 0; ti < 3; ti++)
                {
                    var tr = new Rect(x0 + ti * tw, y, tw, 20 * K);
                    bool on = Palette.Tab == ti;
                    if (on) Ui.Box(tr, Ui.TabSel, 6, Ui.TabSelBorder, 1);
                    Ui.Text(tr, ti == 0 ? "최근" : ti == 1 ? "고정" : "이 키뷰어", 11, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                    if (!cpModeMenu && Ui.Click(tr) && !on) { Palette.Tab = ti; Palette.Save(); }
                }
                y += 28 * K;
            }
            float cell = 16 * K, gap = (w - 7 * cell) / 6f;
            for (int row = 0; row < 2; row++)
            {
                bool gRow = row == 1;
                var list = Palette.Tab == 1 ? (gRow ? Palette.PinGrad : Palette.PinSolid)
                         : Palette.Tab == 2 ? (gRow ? presetGrad : presetSolid)
                         : (gRow ? Palette.RecentGrad : Palette.RecentSolid);
                for (int i = 0; i < 7; i++)
                {
                    var cr = new Rect(x0 + i * (cell + gap), y + row * (cell + 6 * K), cell, cell);
                    string entry = list != null && i < list.Count ? list[i] : null;
                    if (entry == null) { Ui.Box(cr, Ui.Hex("#2c2c2f"), 4); continue; }
                    RGBA sc = RGBA.White; Gradient sg = null;
                    if (row == 0) sc = Css.ParseOr(entry, RGBA.White);
                    else { try { sg = Gradient.Parse(Json.Parse(entry)); } catch (Exception) { } if (sg == null) continue; }
                    DrawSwatch(cr, sc, sg);
                    // 고정된 색은 오른쪽 위에 작은 점
                    if (Palette.Tab != 1 && Palette.IsPinned(entry, gRow))
                        Ui.Box(new Rect(cr.xMax - 5 * K, cr.y - 1 * K, 6 * K, 6 * K), Ui.Accent, 3);
                    var ev = Event.current;
                    if (!cpModeMenu && !Ui.Blocked && ev.type == EventType.MouseDown && ev.button == 1 && cr.Contains(ev.mousePosition))
                    {
                        bool nowPinned;
                        if (!Palette.TogglePin(entry, gRow, out nowPinned)) Toast(Loc.F("고정은 {0}개까지예요 (고정 탭에서 오른쪽 클릭으로 빼요)", Palette.Max));
                        else Toast(nowPinned ? "색을 고정했어요" : "고정을 풀었어요");
                        ev.Use();
                        continue;
                    }
                    if (!cpModeMenu && Ui.Click(cr))
                    {
                        if (row == 0)
                        {
                            SetHsv(sc);
                            ApplyPicker();
                        }
                        else if (a.CanGradient)
                        {
                            cpG = CloneG(sg);
                            cpGrad = true;
                            cpSel = 0;
                            SetHsv(cpG.Stops[0].Color);
                            WriteGradient();
                            FitPicker();
                        }
                    }
                }
            }
            y += (16 + 6 + 16 + 12) * K;

            // 단색 / 그라데이션
            if (a.CanGradient)
            {
                var mr = new Rect(x0, y, w, 26 * K);
                Ui.Box(mr, Ui.Hover(mr) ? Ui.PillHover : Ui.Hex("#1d1d1f"), 7, Ui.Hex("#2e2e31"), 1);
                Ui.Text(new Rect(mr.x + 10 * K, mr.y, mr.width, mr.height), cpGrad ? "그라데이션" : "단색", 12, Ui.Value);
                Ui.IconAt(new Rect(mr.xMax - 20 * K, mr.center.y - 5 * K, 10 * K, 10 * K), "chevron", Ui.Dim);
                if (Ui.Click(mr)) cpModeMenu = !cpModeMenu;
                if (cpModeMenu)
                {
                    var menu = new Rect(mr.x, mr.y - 64 * K, mr.width, 60 * K);
                    Ui.Box(menu, Ui.Popup, 7, Ui.PopupBorder, 1);
                    for (int i = 0; i < 2; i++)
                    {
                        var ir = new Rect(menu.x + 3 * K, menu.y + 3 * K + i * 27 * K, menu.width - 6 * K, 27 * K);
                        if (Ui.Hover(ir)) Ui.Box(ir, Ui.Hex("#323236"), 5);
                        Ui.Text(new Rect(ir.x + 8 * K, ir.y, ir.width, ir.height), i == 0 ? "단색" : "그라데이션", 12, Ui.Value);
                        if (Ui.Click(ir)) { cpModeMenu = false; SetMode(i == 1); return; }
                    }
                }
            }

            // ── 끌기 ──
            if (e.type == EventType.MouseDown && e.button == 0 && cpDrag == 0)
            {
                if (cpGrad && new Rect(gbar.x, gbar.y - 5 * K, gbar.width, gbar.height + 10 * K).Contains(m))
                {
                    // 정지점 고르기, 없으면 그 자리에 추가
                    int hit = -1; float best = 9 * K;
                    for (int i = 0; i < cpG.Stops.Count; i++)
                    {
                        float kx = gbar.x + 6 * K + cpG.Stops[i].Pos * (gbar.width - 12 * K);
                        if (Mathf.Abs(kx - m.x) < best) { best = Mathf.Abs(kx - m.x); hit = i; }
                    }
                    if (hit < 0 && cpG.Stops.Count < 8)
                    {
                        float pos = Mathf.Clamp01((m.x - gbar.x - 6 * K) / (gbar.width - 12 * K));
                        var col = SortedG(cpG).Sample(pos).ToStraight();
                        cpG.Stops.Add(new GradientStop { Pos = pos, Color = col });
                        hit = cpG.Stops.Count - 1;
                        WriteGradient();
                    }
                    if (hit >= 0) { cpSel = hit; SetHsv(cpG.Stops[hit].Color); cpDrag = 4; }
                }
                else if (sv.Contains(m)) cpDrag = 1;
                else if (new Rect(hue.x, hue.y - 4 * K, hue.width, hue.height + 8 * K).Contains(m)) cpDrag = 2;
                else if (new Rect(alp.x, alp.y - 4 * K, alp.width, alp.height + 8 * K).Contains(m)) cpDrag = 3;
                if (cpDrag > 0) { drag = DragMode.Picker; e.Use(); }
            }
            else if (e.type == EventType.MouseDown && e.button == 1 && cpGrad && gbar.Contains(m) && cpG.Stops.Count > 2)
            {
                // 오른쪽 클릭 = 정지점 지우기
                for (int i = 0; i < cpG.Stops.Count; i++)
                {
                    float kx = gbar.x + 6 * K + cpG.Stops[i].Pos * (gbar.width - 12 * K);
                    if (Mathf.Abs(kx - m.x) < 9 * K) { cpG.Stops.RemoveAt(i); cpSel = Mathf.Clamp(cpSel, 0, cpG.Stops.Count - 1); SetHsv(cpG.Stops[cpSel].Color); WriteGradient(); e.Use(); break; }
                }
            }
            if (cpDrag > 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                if (cpDrag == 1) { cpS = Mathf.Clamp01((m.x - sv.x) / sv.width); cpV = 1 - Mathf.Clamp01((m.y - sv.y) / sv.height); ApplyPicker(); }
                else if (cpDrag == 2) { cpH = Mathf.Clamp01((m.x - hue.x - 5 * K) / (hue.width - 10 * K)); ApplyPicker(); }
                else if (cpDrag == 3) { cpA = Mathf.Clamp01((m.x - alp.x - 5 * K) / (alp.width - 10 * K)); ApplyPicker(); }
                else if (cpDrag == 4 && e.type == EventType.MouseDrag)
                {
                    cpG.Stops[cpSel].Pos = Mathf.Clamp01((m.x - gbar.x - 6 * K) / (gbar.width - 12 * K));
                    WriteGradient();
                }
                e.Use();
            }
            if (e.type == EventType.MouseUp && cpDrag > 0) { cpDrag = 0; drag = DragMode.None; e.Use(); }
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Delete) && cpGrad && cpG.Stops.Count > 2 && editId == null)
            {
                cpG.Stops.RemoveAt(cpSel);
                cpSel = Mathf.Clamp(cpSel, 0, cpG.Stops.Count - 1);
                SetHsv(cpG.Stops[cpSel].Color);
                WriteGradient();
                e.Use();
            }
        }

        void TextFieldScreen(string id, Rect r, string value, Action<string> set, TextAnchor align)
        {
            if (editId == id) { DrawEditField(r); return; }
            Ui.Text(r, value, 12, Ui.Value, align, false);
            if (Ui.Click(r))
            {
                CommitEditIfAny();
                editId = id;
                editBuf = value;
                editCommit = set;
                focusPending = true;
            }
        }

        // ── 캔버스 위 그라데이션 방향 (DM Note GradientAxisOverlay) ──
        int gradDrag;              // 1 끝 회전(끝), 2 끝 회전(시작), 3 정지점, 4 선 누름(추가 또는 회전)
        int gradStop;
        float gradAngleOffset, gradPosOffset;
        Vector2 gradDown;
        bool gradMoved;

        bool GradOverlayActive { get { return pop == Pop.Color && cpRow != null && cpGrad && cpRow.Overlay && selKind >= 0 && El() != null; } }

        bool GradGeom(out Vector2 c, out Vector2 dir, out float half, out float rot, out float bw, out float bh)
        {
            c = dir = Vector2.zero; half = rot = bw = bh = 0;
            var el = El();
            if (el == null) return false;
            float x = J.Num(el, "dx", 0), y = J.Num(el, "dy", 0);
            bw = J.Num(el, "width", 60); bh = J.Num(el, "height", 60); rot = J.Num(el, "rotation", 0);
            if (cpRow.Track)
            {
                // 노트 색은 노트 길 전체에 깔려요 → 길 위에
                var t = Sc != null && selKind == 0 ? Sc.TrackOf(selIndex) : null;
                if (t == null) return false;
                bw = t.Width; bh = t.Length; rot = t.Rotation;
                float tr = rot * Mathf.Deg2Rad, mx = t.OriginX + bw / 2 - t.PivotX, my = t.OriginY - bh / 2 - t.PivotY;
                x = t.PivotX + mx * Mathf.Cos(tr) - my * Mathf.Sin(tr) + Sc.Layout.OffsetX - bw / 2;
                y = t.PivotY + mx * Mathf.Sin(tr) + my * Mathf.Cos(tr) + Sc.Layout.OffsetY - bh / 2;
            }
            c = new Vector2(canvasRect.x + (x + bw / 2 - viewX) * Z, canvasRect.y + (y + bh / 2 - viewY) * Z);
            float rad = cpG.Angle * Mathf.Deg2Rad, srad = (cpG.Angle + rot) * Mathf.Deg2Rad;
            dir = new Vector2(Mathf.Sin(srad), -Mathf.Cos(srad));
            half = (Mathf.Abs(bw * Mathf.Sin(rad)) + Mathf.Abs(bh * Mathf.Cos(rad))) / 2f * Z;
            return true;
        }

        /// <summary>손잡이가 캔버스 안에 있는지 (밖이면 안 그리고 안 눌려요. 노트 길은 창보다 길 때가 많아요).</summary>
        bool GradSeen(Vector2 p) { float m = 8 * K; return p.x > canvasRect.x + m && p.x < canvasRect.xMax - m && p.y > canvasRect.y + m && p.y < canvasRect.yMax - m; }

        /// <summary>선에서 캔버스 안에 있는 부분 (가운데에서 잰 거리).</summary>
        bool GradSpan(Vector2 c, Vector2 dir, float half, out float a, out float b)
        {
            a = -half; b = half;
            for (int i = 0; i < 2; i++)
            {
                float d = i == 0 ? dir.x : dir.y, o = i == 0 ? c.x : c.y, lo = i == 0 ? canvasRect.x : canvasRect.y, hi = i == 0 ? canvasRect.xMax : canvasRect.yMax;
                if (Mathf.Abs(d) < 1e-5f) { if (o < lo || o > hi) return false; continue; }
                float t0 = (lo - o) / d, t1 = (hi - o) / d;
                a = Mathf.Max(a, Mathf.Min(t0, t1)); b = Mathf.Min(b, Mathf.Max(t0, t1));
            }
            return b > a;
        }

        Vector2 GradPoint(Vector2 c, Vector2 dir, float half, float pos) { return c + dir * ((pos - 0.5f) * 2 * half); }

        float PointerAngle(Vector2 m, Vector2 c, bool start, float rot)
        {
            float raw = Mathf.Atan2(m.x - c.x, c.y - m.y) * Mathf.Rad2Deg;
            return Norm((start ? raw + 180 : raw) - rot);
        }

        static float Norm(float d) { return ((d % 360) + 360) % 360; }

        float Magnet(float angle, float bw, float bh)
        {
            float corner = Norm(Mathf.Atan2(bw / 2, bh / 2) * Mathf.Rad2Deg);
            float[] mags = { 0, 90, 180, 270, corner, Norm(180 - corner), Norm(180 + corner), Norm(360 - corner) };
            float next = Norm(Mathf.Round(angle));
            foreach (var mg in mags)
            {
                float d = Mathf.Abs(Norm(next) - Norm(mg));
                if (Mathf.Min(d, 360 - d) <= 6) { next = mg; break; }
            }
            return Norm(Mathf.Round(next));
        }

        /// <summary>캔버스 위 방향 표시 입력. 쓰면 true (팝업 닫기보다 먼저).</summary>
        bool GradOverlayInput(Event e)
        {
            if (!GradOverlayActive) { gradDrag = 0; return false; }
            Vector2 c, dir; float half, rot, bw, bh;
            if (!GradGeom(out c, out dir, out half, out rot, out bw, out bh)) return false;
            var m = e.mousePosition;
            float lift = 16 * K, sw = 15 * K;
            if (e.type == EventType.MouseDown && !popRect.Contains(m) && canvasRect.Contains(m))
            {
                // 색 칩 (위에 있는 것 먼저)
                for (int i = cpG.Stops.Count - 1; i >= 0; i--)
                {
                    var p = GradPoint(c, dir, half, cpG.Stops[i].Pos);
                    var chip = new Rect(p.x - sw / 2, p.y - lift - sw / 2, sw, sw);
                    if (!chip.Contains(m) || !GradSeen(chip.center)) continue;
                    if (e.button == 1)
                    {
                        if (cpG.Stops.Count > 2) { cpG.Stops.RemoveAt(i); cpSel = Mathf.Clamp(cpSel, 0, cpG.Stops.Count - 1); SetHsv(cpG.Stops[cpSel].Color); WriteGradient(); }
                    }
                    else
                    {
                        cpSel = i; SetHsv(cpG.Stops[i].Color);
                        gradDrag = 3; gradStop = i;
                        float proj = Vector2.Dot(m - c, dir) / (2 * half) + 0.5f;
                        gradPosOffset = cpG.Stops[i].Pos - proj;
                        gradDown = m; gradMoved = false;
                    }
                    e.Use();
                    return true;
                }
                if (e.button != 0) return false;
                // 양 끝 흰 점
                for (int end = 0; end < 2; end++)
                {
                    var p = GradPoint(c, dir, half, end);
                    if ((m - p).magnitude <= 9 * K && GradSeen(p))
                    {
                        gradDrag = end == 1 ? 1 : 2;
                        gradAngleOffset = cpG.Angle - PointerAngle(m, c, end == 0, rot);
                        gradDown = m; gradMoved = false;
                        e.Use();
                        return true;
                    }
                }
                // 선 (두께 12) : 끌면 회전, 그냥 떼면 정지점 추가
                var local = m - c;
                float along = Vector2.Dot(local, dir), across = Mathf.Abs(local.x * dir.y - local.y * dir.x);
                if (Mathf.Abs(along) <= half && across <= 6 * K)
                {
                    gradDrag = 4;
                    gradAngleOffset = cpG.Angle - PointerAngle(m, c, false, rot);
                    gradDown = m; gradMoved = false;
                    e.Use();
                    return true;
                }
                return false;
            }
            if (gradDrag == 0) return false;
            if (e.type == EventType.MouseDrag)
            {
                if ((m - gradDown).magnitude > 3) gradMoved = true;
                if (gradMoved)
                {
                    if (gradDrag == 3)
                    {
                        float proj = Vector2.Dot(m - c, dir) / (2 * half) + 0.5f;
                        cpG.Stops[gradStop].Pos = Mathf.Clamp01(proj + gradPosOffset);
                    }
                    else
                    {
                        float ang = PointerAngle(m, c, gradDrag == 2, rot) + gradAngleOffset;
                        cpG.Angle = e.shift ? Norm(Mathf.Round(ang)) : Magnet(ang, bw, bh);
                    }
                    WriteGradient();
                }
                e.Use();
                return true;
            }
            if (e.type == EventType.MouseUp)
            {
                if (gradDrag == 4 && !gradMoved && cpG.Stops.Count < 8)
                {
                    float pos = Mathf.Clamp01(Vector2.Dot(m - c, dir) / (2 * half) + 0.5f);
                    var col = SortedG(cpG).Sample(pos).ToStraight();
                    cpG.Stops.Add(new GradientStop { Pos = pos, Color = col });
                    cpSel = cpG.Stops.Count - 1;
                    SetHsv(col);
                    WriteGradient();
                }
                gradDrag = 0;
                e.Use();
                return true;
            }
            return false;
        }

        void DrawGradOverlay()
        {
            if (!GradOverlayActive || Event.current.type != EventType.Repaint) return;
            Vector2 c, dir; float half, rot, bw, bh;
            if (!GradGeom(out c, out dir, out half, out rot, out bw, out bh)) return;
            bool dim = gradDrag != 0 && gradMoved || cpDrag != 0;
            float alpha = dim ? 0.12f : 1f;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha);
            var ac = Ui.Accent;

            // 축 선
            float sa = cpG.Angle + rot;
            Matrix4x4 m0 = GUI.matrix; float la, lb;
            if (GradSpan(c, dir, half, out la, out lb))
            {
                GUIUtility.RotateAroundPivot(sa - 90, c);
                Ui.Fill(new Rect(c.x + la, c.y - 0.75f * K, lb - la, 1.5f * K), new Color(ac.r, ac.g, ac.b, 0.9f * alpha));
                GUI.matrix = m0;
            }

            // 끝 점
            for (int end = 0; end < 2; end++)
            {
                var p = GradPoint(c, dir, half, end);
                if (!GradSeen(p)) continue;
                Ui.Box(new Rect(p.x - 3.5f * K - 1, p.y - 3.5f * K - 1, 7 * K + 2, 7 * K + 2), new Color(0, 0, 0, 0.35f * alpha), 4.5f);
                Ui.Box(new Rect(p.x - 3.5f * K, p.y - 3.5f * K, 7 * K, 7 * K), new Color(1, 1, 1, alpha), 3.5f);
            }
            // 정지점: 선 위 작은 점 + 위로 띄운 색 칩
            float lift = 16 * K, sw = 15 * K;
            for (int i = 0; i < cpG.Stops.Count; i++)
            {
                var st = cpG.Stops[i];
                var p = GradPoint(c, dir, half, st.Pos);
                if (st.Pos > 0.0001f && st.Pos < 0.9999f && GradSeen(p))
                    Ui.Box(new Rect(p.x - 2.5f * K, p.y - 2.5f * K, 5 * K, 5 * K), new Color(1, 1, 1, alpha), 2.5f);
                var chip = new Rect(p.x - sw / 2, p.y - lift - sw / 2, sw, sw);
                if (!GradSeen(chip.center)) continue;
                if (i == cpSel) Ui.Box(new Rect(chip.x - 3 * K, chip.y - 3 * K, chip.width + 6 * K, chip.height + 6 * K), new Color(ac.r, ac.g, ac.b, alpha), 6);
                DrawSwatch(chip, st.Color, null);
                Ui.Box(chip, new Color(0, 0, 0, 0), 4, new Color(1, 1, 1, alpha), 1.5f);
            }
            GUI.color = old;

            // 회전 중 각도
            if (gradMoved && (gradDrag == 1 || gradDrag == 2 || gradDrag == 4))
            {
                var endP = GradPoint(c, dir, half, 1);
                var br = new Rect(endP.x + 12 * K, endP.y - 24 * K, 44 * K, 20 * K);
                Ui.Box(br, Ui.Hex("#1d1d1f"), 6, Ui.Hex("#2e2e31"), 1);
                Ui.Text(br, Mathf.RoundToInt(cpG.Angle) + "°", 11, Ui.Value, TextAnchor.MiddleCenter);
            }
        }
    }
}
