// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 폰트 고르기 (DM Note처럼 속성 패널 자리에 열려요): 검색, 폰트 추가, 목록(각 폰트 모양으로), 아래 필터.
    /// 고르면 키는 fontFamily, 카운터는 counter.fontFamily에 이름을 써요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        bool fontPage, fontForCounter, fontForText;
        string fontSearch = "", fontFilter = "all";
        float fontScroll, fontContentH;
        const string SearchCtl = "dmnk_fsearch";
        static GUIStyle searchStyle; static int searchStyleVer = -1;

        static readonly List<KeyValuePair<string, string>> FontFilters = Opts("전체", "all", "내장 폰트", "builtin", "로컬 폰트", "local", "웹 폰트", "web", "윈도우 폰트", "os");

        Row FontBtn(string label, bool counter)
        {
            return new Row { Kind = RK.Button, Label = label, Click = () => { CloseSub(); fontPage = true; fontForCounter = counter; fontForText = false; fontScroll = 0; fontSearch = ""; } };
        }

        string CurrentFont(Dictionary<string, object> el)
        {
            if (fontForText) return J.Str(TextStyle(el), "font");
            return fontForCounter ? J.Str(CounterR(el), "fontFamily") : J.Str(el, TextKey(el, "fontFamily"));
        }

        void SetFont(Dictionary<string, object> el, string name)
        {
            if (fontForText) { if (TextStyle(el) != null) { TextStyle(el)["font"] = name ?? ""; TextChanged(el, "font"); } return; }
            var target = fontForCounter ? CounterW(el) : el;
            string fk = fontForCounter || !TextAct ? "fontFamily" : KeyStyle.ActiveName("fontFamily");
            if (!string.IsNullOrEmpty(name)) target[fk] = name;
            else if (fk != "fontFamily" && !string.IsNullOrEmpty(J.Str(target, "fontFamily"))) target[fk] = ""; // 눌렀을 때만 기본 글꼴
            else if (fontForCounter && TextAct) target[fk] = ""; // 눌렀을 때만 키 글꼴
            else target.Remove(fk);
            Changed();
        }

        List<FontLib.Item> FontList()
        {
            var all = new List<FontLib.Item>();
            if (fontFilter == "os")
                foreach (var n in fontForText && FontLib.TextFamilies() != null ? FontLib.TextFamilies().ToArray() : FontLib.OsFontNames()) all.Add(new FontLib.Item { Name = n, Display = n, Type = "os" });
            else
                foreach (var it in FontLib.PresetFonts(ov.CurrentPreset))
                    if (fontFilter == "all" || it.Type == fontFilter) all.Add(it);
            if (string.IsNullOrEmpty(fontSearch)) return all;
            var res = new List<FontLib.Item>();
            string q = fontSearch.Trim().ToLowerInvariant();
            foreach (var it in all)
                if (it.Display.ToLowerInvariant().Contains(q) || it.Name.ToLowerInvariant().Contains(q)) res.Add(it);
            return res;
        }

        void DrawFontPage(Event e, Dictionary<string, object> el)
        {
            // 머리: < 폰트   [패널]
            var back = Ui.R(670 + DX, 40, 90, 26);
            Ui.IconAt(Ui.R(674 + DX, 45, 16, 16), "back", Ui.Icon);
            Ui.Text(Ui.R(692 + DX, 42, 80, 22), "폰트", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            if (Ui.Click(back)) { fontPage = false; GUI.FocusControl(null); return; }
            Ui.IconAt(Ui.R(872 + DX, 45, 16, 16), "panel", Ui.Icon);
            if (Ui.Click(Ui.R(869 + DX, 42, 22, 22))) { panelOpen = false; fontPage = false; return; }

            // 검색
            var sr = Ui.R(674 + DX, 74, 216, 30);
            Ui.Box(sr, Ui.Card, 8);
            Ui.IconAt(Ui.R(684 + DX, 82, 14, 14), "search", Ui.Dim);
            if (searchStyle != null && searchStyleVer != Ui.FontVersion) searchStyle = null;
            if (searchStyle == null)
            {
                searchStyleVer = Loc.Version;
                searchStyle = new GUIStyle(GUI.skin.textField);
                if (Ui.UiFont != null) searchStyle.font = Ui.UiFont;
                searchStyle.normal.background = searchStyle.focused.background = searchStyle.hover.background = searchStyle.active.background = null;
                searchStyle.alignment = TextAnchor.MiddleLeft;
                searchStyle.padding = new RectOffset(0, 0, 0, 0);
            }
            searchStyle.fontSize = Mathf.RoundToInt(12.5f * K);
            searchStyle.normal.textColor = searchStyle.focused.textColor = searchStyle.hover.textColor = Ui.Value;
            var tr = Ui.R(704 + DX, 74, 180, 30);
            bool focused = GUI.GetNameOfFocusedControl() == SearchCtl;
            if (!focused && string.IsNullOrEmpty(fontSearch)) Ui.Text(tr, "검색", 12.5f, Ui.Dim);
            if (!Ui.Blocked || focused)
            {
                GUI.SetNextControlName(SearchCtl);
                string ns = GUI.TextField(tr, fontSearch ?? "", searchStyle);
                if (ns != fontSearch) { fontSearch = ns; fontScroll = 0; }
            }

            // 목록
            var list = FontList();
            var box = Ui.R(674 + DX, 114, 216, 266);
            Ui.Box(box, Ui.Card, 9);
            float rowH = 33;
            fontContentH = (list.Count + 1) * rowH + 8;
            float viewH = 266;
            if (e.type == EventType.ScrollWheel && box.Contains(e.mousePosition) && !Ui.Blocked)
            {
                fontScroll = Mathf.Clamp(fontScroll + e.delta.y * 18f, 0, Mathf.Max(0, fontContentH - viewH));
                e.Use();
            }
            fontScroll = Mathf.Clamp(fontScroll, 0, Mathf.Max(0, fontContentH - viewH));
            string cur = CurrentFont(el);
            GUI.BeginClip(box);
            float saveOx = Ui.Ox, saveOy = Ui.Oy;
            Ui.Ox = wx - box.x;
            Ui.Oy = wy - box.y - fontScroll * K;
            clipOrigin = new Vector2(box.x, box.y);
            float y = 118;
            // + 폰트 추가
            {
                var r = Ui.R(678 + DX, y, 208, rowH - 2);
                if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#2a2a2d"), 6);
                Ui.IconAt(Ui.R(688 + DX, y + 10, 12, 12), "plus", Ui.Dim);
                Ui.Text(Ui.R(706 + DX, y, 170, rowH - 2), "폰트 추가", 12.5f, Ui.Dim);
                if (Visible(r, box) && Ui.Click(r)) OpenAddFontMenu(ToScreen(r));
                y += rowH;
            }
            foreach (var it in list)
            {
                var r = Ui.R(678 + DX, y, 208, rowH - 2);
                if (r.yMax >= 0 && r.y <= box.height)
                {
                    bool on = !string.IsNullOrEmpty(cur) ? FontLib.Norm(cur) == FontLib.Norm(it.Name) : it.Id == "pretendard-variable";
                    if (on) Ui.Box(r, Ui.Hex("#2e2e31"), 6);
                    else if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#28282b"), 6);
                    bool rb; OutlineFont of = null;
                    var f = it.Type == "os" ? FontLib.Os(it.Name) : FontLib.Get(it.Name, 400, out rb, out of);
                    var ftr = Ui.R(688 + DX, y, 170, rowH - 2);
                    if (of != null) { GUI.BeginClip(ftr); Ui.TextOutline(new Rect(0, 0, ftr.width, ftr.height), it.Display, 13, on ? Ui.Value : Ui.Label, of); GUI.EndClip(); }
                    else Ui.TextFont(ftr, it.Display, 13, on ? Ui.Value : Ui.Label, f, false);
                    bool custom = it.Type == "local" || it.Type == "web";
                    var more = Ui.R(864 + DX, y + 7, 18, 18);
                    if (custom && (on || Ui.Hover(r))) Ui.IconAt(Ui.R(866 + DX, y + 9, 14, 14), "more", Ui.Dim);
                    if (custom && Visible(more, box) && Ui.Click(more)) { OpenFontItemMenu(ToScreen(more), it, el); }
                    else if (Visible(r, box) && Ui.Click(r)) { SetFont(el, it.Name); }
                }
                y += rowH;
            }
            if (list.Count == 0) Ui.Text(Ui.R(678 + DX, y, 208, 30), "폰트 없음", 12, Ui.Dim, TextAnchor.MiddleCenter);
            Ui.Ox = saveOx; Ui.Oy = saveOy;
            GUI.EndClip();
            clipOrigin = Vector2.zero;

            // 필터
            var fr = Ui.R(674 + DX, 390 + DY, 216, 30);
            Ui.Box(fr, Ui.Hover(fr) ? Ui.PillHover : Ui.Card, 8);
            string fname = "전체";
            foreach (var o in FontFilters) if (o.Value == fontFilter) fname = o.Key;
            Ui.Text(Ui.R(686 + DX, 390 + DY, 150, 30), fname, 12.5f, Ui.Value, TextAnchor.MiddleLeft, true);
            Ui.IconAt(Ui.R(872 + DX, 400 + DY, 10, 10), "chevron", Ui.Dim);
            if (Ui.Click(fr))
            {
                float h = (FontFilters.Count * 28 + 8) * K;
                OpenDropdown(new Rect(fr.x, fr.y - h - 4 * K, fr.width, h), FontFilters, v => { fontFilter = v; fontScroll = 0; });
            }
        }

        /// <summary>클립 안 좌표 r이 보이는 영역 안에 있는지 (가려진 줄은 클릭 안 받게).</summary>
        bool Visible(Rect r, Rect box)
        {
            var m = Event.current.mousePosition;
            return m.y >= 0 && m.y <= box.height && r.Contains(m);
        }

        void OpenAddFontMenu(Rect anchor)
        {
            var opts = Opts("폰트 파일 추가 (.ttf·.otf)", "file", "윈도우에 설치된 폰트 보기", "os");
            float h = (opts.Count * 28 + 8) * K;
            OpenDropdown(new Rect(anchor.x, anchor.yMax + 2 * K, 210 * K, h), opts, v =>
            {
                if (v == "os") { fontFilter = "os"; fontScroll = 0; return; }
                if (FilePicker.IsOpen) return;
                int kind = selKind, index = selIndex;
                FilePicker.OpenFor(Main.PresetDir, Loc.T("폰트") + " (*.ttf;*.otf)\0*.ttf;*.otf\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("폰트 파일 선택"), path => AddLocalFont(path, kind, index));
            });
        }

        void AddLocalFont(string path, int kind, int index)
        {
            byte[] data;
            try { data = File.ReadAllBytes(path); }
            catch (Exception ex) { Toast(Loc.F("폰트를 읽지 못했어요: {0}", ex.Message)); return; }
            string family = FontLib.ReadFamilyName(data);
            if (string.IsNullOrEmpty(family)) { Toast("폰트 파일을 해석할 수 없어요"); return; }
            var root = ov.CurrentPreset.Root;
            var fs = J.Obj(root, "fontSettings");
            if (fs == null) { fs = new Dictionary<string, object>(); root["fontSettings"] = fs; }
            var custom = J.Arr(fs, "customFonts");
            if (custom == null) { custom = new List<object>(); fs["customFonts"] = custom; }
            foreach (var o in custom)
                if (FontLib.Norm(J.Str(o, "name")) == FontLib.Norm(family)) { Toast(Loc.F("이미 있는 폰트예요: {0}", family)); return; }
            string id = "font_" + DateTime.UtcNow.Ticks.ToString("x");
            string ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            custom.Add(new Dictionary<string, object> { { "id", id }, { "type", "local" }, { "name", family }, { "displayName", family }, { "enabled", true } });
            var emb = J.Arr(root, "embeddedLocalFonts");
            if (emb == null) { emb = new List<object>(); root["embeddedLocalFonts"] = emb; }
            emb.Add(new Dictionary<string, object> { { "fontId", id }, { "extension", ext }, { "dataBase64", data } });
            FontLib.Invalidate();
            if (fontFilter == "os" || fontFilter == "builtin" || fontFilter == "web") fontFilter = "all";
            if (selKind == kind && selIndex == index && El() != null) SetFont(El(), family);
            else Changed();
            Toast(Loc.F("폰트를 추가했어요: {0}", family));
        }

        void OpenFontItemMenu(Rect anchor, FontLib.Item it, Dictionary<string, object> el)
        {
            var opts = Opts("삭제", "del");
            float h = (opts.Count * 28 + 8) * K;
            OpenDropdown(new Rect(anchor.xMax - 120 * K, anchor.yMax + 2 * K, 120 * K, h), opts, v =>
            {
                if (v != "del") return;
                var root = ov.CurrentPreset.Root;
                var custom = J.Arr(J.Obj(root, "fontSettings"), "customFonts");
                if (custom != null) custom.RemoveAll(o => J.Str(o, "id") == it.Id);
                var emb = J.Arr(root, "embeddedLocalFonts");
                if (emb != null) emb.RemoveAll(o => J.Str(o, "fontId") == it.Id);
                FontLib.Invalidate();
                Changed();
                Toast("폰트를 삭제했어요. 쓰던 요소는 기본 폰트로 보여요");
            });
        }
    }
}
