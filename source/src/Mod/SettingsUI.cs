// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;
using Canvas = DMNoteKeyViewer.Core.Canvas;
using Gradient = DMNoteKeyViewer.Core.Gradient;
using UnityModManagerNet;

namespace DMNoteKeyViewer
{
    /// <summary>UMM 설정 화면 (Ctrl+F10). 탭 + 어두운 섹션 칸 + 줄마다 이름·설명 / 오른쪽 컨트롤.</summary>
    public static class SettingsUI
    {
        static int tab;
        static bool langOpen;
        static readonly string[] TabNames = { "프리셋", "표시", "정보" };
        static string[] presetFiles;
        static string accentEdit;

        // 스타일
        static string styledAccent;
        static GUIStyle segOn, segOff, title, section, rowName, rowDesc, pillOn, pillOff, tabOn, tabOff, button, listOn, listOff, value, status;
        static readonly List<Texture2D> owned = new List<Texture2D>();

        static GUIContent CFolder { get { return new GUIContent(Loc.T("폴더 열기")); } }
        static GUIContent CPick { get { return new GUIContent(Loc.T("파일 선택")); } }
        static GUIContent CEdit { get { return new GUIContent(Loc.T("편집 열기")); } }
        static GUIContent CRefresh { get { return new GUIContent(Loc.T("새로고침")); } }
        static GUIContent CReload { get { return new GUIContent(Loc.T("다시 불러오기")); } }
        static GUIContent COn { get { return new GUIContent(Loc.T("ON")); } }
        static GUIContent COff { get { return new GUIContent(Loc.T("OFF")); } }
        static GUIContent CAlways { get { return new GUIContent(Loc.T("항상")); } }
        static GUIContent CPlayOnly { get { return new GUIContent(Loc.T("플레이 중")); } }
        static GUIContent CPresetSpeed { get { return new GUIContent(Loc.T("프리셋 값")); } }
        static GUIContent CCustomSpeed { get { return new GUIContent(Loc.T("직접 설정")); } }

        static RGBA Accent()
        {
            return Css.ParseOr(Main.Settings.Accent, Css.ParseOr("#7C8CFF", RGBA.White)).WithAlpha(1f);
        }

        static Color ToColor(RGBA c) { return new Color(c.R, c.G, c.B, c.A); }

        static Texture2D Rounded(RGBA color, int radius)
        {
            int size = radius * 2 + 2;
            var cv = new Canvas(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    cv.Over(x, y, PRGBA.From(color), Sdf.Cov(Sdf.RoundRect(x + 0.5f, y + 0.5f, 0, 0, size, size, radius)));
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.LoadRawTextureData(cv.ToRgba32(true));
            tex.Apply(false, true);
            owned.Add(tex);
            return tex;
        }

        static GUIStyle Box(RGBA bg, int radius, int padX, int padY)
        {
            var s = new GUIStyle(GUI.skin.box);
            s.normal.background = Rounded(bg, radius);
            s.border = new RectOffset(radius, radius, radius, radius);
            s.padding = new RectOffset(padX, padX, padY, padY);
            s.margin = new RectOffset(4, 4, 4, 4);
            return s;
        }

        static GUIStyle Btn(RGBA bg, RGBA fg, int radius, int minW)
        {
            var s = new GUIStyle(GUI.skin.button);
            s.normal.background = Rounded(bg, radius);
            s.hover.background = Rounded(new RGBA(Math.Min(1, bg.R + 0.06f), Math.Min(1, bg.G + 0.06f), Math.Min(1, bg.B + 0.06f), bg.A), radius);
            s.active.background = s.hover.background;
            s.border = new RectOffset(radius, radius, radius, radius);
            s.normal.textColor = s.hover.textColor = s.active.textColor = ToColor(fg);
            s.alignment = TextAnchor.MiddleCenter;
            s.fontStyle = FontStyle.Normal; // 굵게 만든 OS 글꼴은 한글이 비는 경우가 있어요
            s.padding = new RectOffset(12, 12, 5, 5);
            s.fixedWidth = minW;
            return s;
        }

        static void EnsureStyles()
        {
            string key = (Main.Settings.Accent ?? "") + "|" + Loc.Version + "|" + Ui.FontVersion;
            if (title != null && styledAccent == key) return;
            foreach (var t in owned) if (t != null) UnityEngine.Object.Destroy(t);
            owned.Clear();
            styledAccent = key;

            RGBA acc = Accent();
            float lum = 0.299f * acc.R + 0.587f * acc.G + 0.114f * acc.B;
            RGBA onText = lum > 0.6f ? new RGBA(0.08f, 0.08f, 0.1f, 1) : RGBA.White;
            RGBA panel = new RGBA(0.11f, 0.115f, 0.13f, 1);
            RGBA dark = new RGBA(0.2f, 0.21f, 0.24f, 1);
            RGBA text = new RGBA(0.92f, 0.93f, 0.95f, 1);

            title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Normal };
            title.normal.textColor = ToColor(acc);
            section = Box(panel, 8, 12, 10);
            rowName = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Normal, wordWrap = false };
            rowName.normal.textColor = ToColor(text);
            rowDesc = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            rowDesc.normal.textColor = new Color(0.62f, 0.64f, 0.68f, 1);
            status = new GUIStyle(rowDesc);
            value = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fixedWidth = 60 };
            value.normal.textColor = ToColor(text);
            pillOn = Btn(acc, onText, 12, 64);
            pillOff = Btn(dark, new RGBA(0.7f, 0.72f, 0.76f, 1), 12, 64);
            segOn = Btn(acc, onText, 12, 96);
            segOff = Btn(dark, new RGBA(0.7f, 0.72f, 0.76f, 1), 12, 96);
            tabOn = Btn(acc, onText, 8, 110);
            tabOff = Btn(dark, text, 8, 110);
            button = Btn(dark, text, 8, 0);
            button.fixedWidth = 0;
            listOn = Btn(acc, onText, 6, 0);
            listOn.alignment = TextAnchor.MiddleLeft;
            listOn.fixedWidth = 0;
            listOff = Btn(new RGBA(0.16f, 0.165f, 0.19f, 1), text, 6, 0);
            listOff.alignment = TextAnchor.MiddleLeft;
            listOff.fontStyle = FontStyle.Normal;
            listOff.fixedWidth = 0;
            // 언어마다 글꼴이 달라서 (한글·한자·가나가 다 나오게) 모든 스타일에 같은 글꼴을 써요
            var uf = Ui.UiFont;
            if (uf != null)
                foreach (var gs in new[] { title, rowName, rowDesc, status, value, pillOn, pillOff, segOn, segOff, tabOn, tabOff, button, listOn, listOff })
                    gs.font = uf;
            pctField = null;
        }

        public static bool CapturingKey; // 단축키 바꾸는 중 (그동안 단축키로 편집 창이 안 열려요)

        public static void Draw(UnityModManager.ModEntry entry)
        {
            EnsureStyles();
            var s = Main.Settings;
            var ov = Overlay.Instance;

            GUILayout.BeginHorizontal();
            GUILayout.Label("ADOFAI KeyViewer  v" + entry.Info.Version, title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Language", langOpen ? tabOn : tabOff)) langOpen = !langOpen;
            GUILayout.EndHorizontal();
            if (langOpen)
            {
                // 언어 목록: 이름은 각자 그 나라 말로
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                for (int i = 0; i < Loc.Names.Length; i++)
                    if (GUILayout.Button(Loc.Names[i], Loc.Lang == i ? tabOn : tabOff))
                    {
                        Loc.Lang = i;
                        s.Lang = i;
                        Main.SaveSettings();
                        langOpen = false;
                        presetFiles = null;
                    }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabNames.Length; i++)
                if (GUILayout.Button(Loc.T(TabNames[i]), tab == i ? tabOn : tabOff)) tab = i;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            if (ov == null)
            {
                GUILayout.BeginVertical(section);
                GUILayout.Label(Loc.T("모드가 꺼져 있어요. 켜면 키뷰어가 나타나요."), rowDesc);
                GUILayout.EndVertical();
                return;
            }

            switch (tab)
            {
                case 0: DrawPresetTab(s, ov); break;
                case 1: DrawDisplayTab(s, ov); break;
                default: DrawInfoTab(entry, ov); break;
            }
        }

        static void BeginRow(string name, string desc)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(Loc.T(name), rowName);
            if (desc != null) GUILayout.Label(Loc.T(desc), rowDesc);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
        }

        static void EndRow() { GUILayout.EndHorizontal(); GUILayout.Space(4); }

        static bool Pill(bool v)
        {
            if (GUILayout.Button(v ? COn : COff, v ? pillOn : pillOff)) return !v;
            return v;
        }

        static bool ToggleRow(string name, string desc, ref bool v)
        {
            BeginRow(name, desc);
            bool nv = Pill(v);
            EndRow();
            if (nv == v) return false;
            v = nv;
            return true;
        }

        static bool SliderRow(string name, string desc, ref float v, float min, float max, string shown)
        {
            BeginRow(name, desc);
            GUILayout.BeginVertical();
            GUILayout.Space(8);
            float nv = GUILayout.HorizontalSlider(v, min, max, GUILayout.Width(220));
            GUILayout.EndVertical();
            GUILayout.Label(shown, value);
            EndRow();
            if (Math.Abs(nv - v) < 1e-5f) return false;
            v = nv;
            return true;
        }

        static readonly Dictionary<string, string> pctBuf = new Dictionary<string, string>();
        static GUIStyle pctField;

        /// <summary>퍼센트 줄: 막대는 1% 단위, 옆 칸에 직접 적으면 소수점까지 (Enter 또는 다른 곳을 누르면 적용).</summary>
        static bool PercentRow(string id, string name, string desc, ref float v, float min, float max)
        {
            if (pctField == null) { pctField = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleRight, fontSize = 13 }; if (Ui.UiFont != null) pctField.font = Ui.UiFont; }
            BeginRow(name, desc);
            GUILayout.BeginVertical();
            GUILayout.Space(8);
            float nv = GUILayout.HorizontalSlider(v, min, max, GUILayout.Width(220));
            GUILayout.EndVertical();
            bool changed = false;
            if (Math.Abs(nv - v) > 1e-5f) { v = Mathf.Round(nv * 100f) / 100f; changed = true; pctBuf.Remove(id); }

            string ctl = "pct_" + id;
            bool focused = GUI.GetNameOfFocusedControl() == ctl;
            string text;
            if (!focused || !pctBuf.TryGetValue(id, out text)) text = (v * 100f).ToString("0.##", CultureInfo.InvariantCulture);
            GUI.SetNextControlName(ctl);
            string nt = GUILayout.TextField(text, pctField, GUILayout.Width(64));
            GUILayout.Label("%", value, GUILayout.Width(18));
            if (focused) pctBuf[id] = nt;
            var e = Event.current;
            bool commit = false;
            if (focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) { commit = true; GUI.FocusControl(null); e.Use(); }
            else if (!focused && pctBuf.ContainsKey(id)) commit = true; // 다른 곳을 눌렀어요
            if (commit)
            {
                string raw = pctBuf[id].Replace("%", "").Replace(",", ".").Trim();
                pctBuf.Remove(id);
                float p;
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out p))
                {
                    float nv2 = Mathf.Clamp(p / 100f, min, max);
                    if (Math.Abs(nv2 - v) > 1e-6f) { v = nv2; changed = true; }
                }
            }
            EndRow();
            return changed;
        }

        static string deleteAsk, pendingAsk, pendingDelete;
        static string tabAsk, pendingTabAsk, pendingTabDelete;

        static void DeletePreset(string f, Settings s, Overlay ov)
        {
            string path = Overlay.ResolvePath(f);
            string err = Recycle.ToRecycleBin(path);
            if (err != null) { ov.SetStatus(Loc.F("삭제하지 못했어요: {0}", err)); return; }
            Main.Log("프리셋 삭제(휴지통): " + path);
            if (f == s.PresetFile)
            {
                s.PresetFile = "";
                s.TabId = "";
                Main.SaveSettings();
                ov.Unload(Loc.F("'{0}'을(를) 삭제했어요. 다른 프리셋을 골라 주세요", f));
            }
            else ov.SetStatus(Loc.F("'{0}'을(를) 휴지통으로 옮겼어요", f));
            RefreshFiles();
        }

        static void DrawPresetTab(Settings s, Overlay ov)
        {
            if (presetFiles == null) RefreshFiles();

            GUILayout.BeginVertical(section);
            BeginRow("프리셋 파일", "[파일 선택]으로 DM Note에서 내보낸 .json을 고르면 바로 적용돼요. 같은 파일을 다시 내보내면 자동으로 다시 불러와요. 목록에서 오른쪽 클릭하면 삭제(휴지통)할 수 있어요.");
            if (GUILayout.Button(FilePicker.IsOpen ? new GUIContent(Loc.T("선택 중…")) : CPick, button) && !FilePicker.IsOpen)
                FilePicker.Open(!string.IsNullOrEmpty(s.LastDir) && Directory.Exists(s.LastDir) ? s.LastDir : Main.PresetDir);
            if (GUILayout.Button(CFolder, button)) OpenFolder();
            if (GUILayout.Button(CRefresh, button)) RefreshFiles();
            EndRow();
            bool outside = !string.IsNullOrEmpty(s.PresetFile) && Path.IsPathRooted(s.PresetFile);
            if (outside)
            {
                GUILayout.Button(Path.GetFileName(s.PresetFile) + "   (" + Path.GetDirectoryName(s.PresetFile) + ")", listOn);
            }
            if (presetFiles.Length > 0) GUILayout.Label(Loc.T("Presets 폴더"), rowDesc);
            else if (!outside) GUILayout.Label(Loc.T("Presets 폴더에 .json 파일이 없어요. [파일 선택]으로 골라도 돼요."), rowDesc);
            var ev = Event.current;
            // 레이아웃이 바뀌는 일(확인 줄 열기·삭제)은 다음 Layout 때 반영해요 (IMGUI 오류 방지)
            if (ev.type == EventType.Layout)
            {
                if (pendingDelete != null) { var d = pendingDelete; pendingDelete = null; deleteAsk = null; DeletePreset(d, s, ov); }
                if (pendingAsk != null) { deleteAsk = pendingAsk == "" ? null : pendingAsk; pendingAsk = null; }
            }
            foreach (var f in presetFiles)
            {
                bool sel = f == s.PresetFile;
                // 오른쪽 클릭 → 삭제 확인 (버튼이 클릭을 먹기 전에 먼저 봐요)
                var st = sel ? listOn : listOff;
                var lr = GUILayoutUtility.GetRect(new GUIContent(f), st);
                if ((ev.type == EventType.MouseDown || ev.type == EventType.ContextClick) && ev.button == 1 && lr.Contains(ev.mousePosition))
                {
                    pendingAsk = f;
                    ev.Use();
                }
                if (GUI.Button(lr, f, st) && ev.button == 0) ov.SelectPreset(f);
                if (deleteAsk == f)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(Loc.F("'{0}' 파일을 삭제할까요? (휴지통으로 가요)", f), rowDesc);
                    if (GUILayout.Button(Loc.T("삭제"), button, GUILayout.Width(70))) pendingDelete = f;
                    if (GUILayout.Button(Loc.T("취소"), button, GUILayout.Width(70))) pendingAsk = "";
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();

            var p = ov.CurrentPreset;
            if (p != null && p.Tabs.Count > 0)
            {
                GUILayout.BeginVertical(section);
                BeginRow("탭", "프리셋 안의 키 배열 중 하나를 골라요. 오른쪽 클릭하면 삭제할 수 있어요.");
                EndRow();
                GUILayout.BeginHorizontal();
                int col = 0;
                var ev2 = Event.current;
                if (ev2.type == EventType.Layout)
                {
                    if (pendingTabDelete != null)
                    {
                        string id = pendingTabDelete, err;
                        pendingTabDelete = null; tabAsk = null;
                        ov.SetStatus(ov.DeleteTab(id, out err) ? Loc.T("탭을 삭제하고 프리셋을 저장했어요") : Loc.F("탭을 삭제하지 못했어요: {0}", err));
                    }
                    if (pendingTabAsk != null) { tabAsk = pendingTabAsk == "" ? null : pendingTabAsk; pendingTabAsk = null; }
                }
                string askName = null;
                foreach (var t in p.Tabs)
                {
                    bool sel = t.Id == ov.CurrentTab;
                    var st = sel ? listOn : listOff;
                    var r = GUILayoutUtility.GetRect(new GUIContent(t.Name), st, GUILayout.MinWidth(90));
                    // 오른쪽 클릭 → 삭제 확인
                    if ((ev2.type == EventType.MouseDown || ev2.type == EventType.ContextClick) && ev2.button == 1 && r.Contains(ev2.mousePosition))
                    {
                        pendingTabAsk = t.Id;
                        ev2.Use();
                    }
                    if (GUI.Button(r, t.Name, st) && ev2.button == 0 && !sel)
                    {
                        s.TabId = t.Id;
                        Main.SaveSettings();
                        ov.Rebake();
                    }
                    if (t.Id == tabAsk) askName = t.Name;
                    if (++col % 5 == 0) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                if (tabAsk != null)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(Loc.F("'{0}' 탭을 프리셋에서 삭제할까요? (파일에 바로 저장, .bak 백업이 남아요)", askName ?? tabAsk), rowDesc);
                    if (GUILayout.Button(Loc.T("삭제"), button, GUILayout.Width(70))) pendingTabDelete = tabAsk;
                    if (GUILayout.Button(Loc.T("취소"), button, GUILayout.Width(70))) pendingTabAsk = "";
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }

            GUILayout.BeginVertical(section);
            string hk = Hotkey.Parse(Main.Settings.EditorKey).ToString();
            BeginRow(Loc.F("편집 ({0})", hk), Loc.F("{0}를 누르면 바로 열고 닫아요. DM Note와 같은 편집 화면에서 키를 옮기고 모양·노트·카운터를 바꿔요. 저장하면 프리셋 파일에 바로 써요 (처음 저장할 때 .bak 백업).", hk));
            if (GUILayout.Button(CEdit, button))
            {
                if (ov.CurrentScene == null) ov.ReloadFromSettings();
                else EditorWindow.Open();
            }
            EndRow();
            BeginRow("편집 단축키", CapturingKey ? "바꿀 키를 누르세요 (Ctrl·Shift·Alt 같이 가능, Esc = 취소)" : "누르고 원하는 키를 누르면 바뀌어요.");
            {
                var hkEv = Event.current;
                if (CapturingKey && hkEv.type == EventType.KeyDown && !Hotkey.IsModifier(hkEv.keyCode))
                {
                    if (hkEv.keyCode != KeyCode.Escape)
                    {
                        var nk = new Hotkey { Key = hkEv.keyCode, Ctrl = hkEv.control || hkEv.command, Shift = hkEv.shift, Alt = hkEv.alt };
                        Main.Settings.EditorKey = nk.ToString();
                        Main.SaveSettings();
                    }
                    CapturingKey = false;
                    hkEv.Use();
                }
                if (GUILayout.Button(CapturingKey ? Loc.T("키를 누르세요…") : hk, CapturingKey ? pillOn : button)) CapturingKey = !CapturingKey;
            }
            EndRow();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            BeginRow("상태", ov.StatusText);
            if (GUILayout.Button(CReload, button)) ov.ReloadFromSettings(true);
            EndRow();
            foreach (var w in ov.Warnings) GUILayout.Label("· " + Loc.T(w), status);
            GUILayout.EndVertical();
        }

        static void DrawDisplayTab(Settings s, Overlay ov)
        {
            GUILayout.BeginVertical(section);
            BeginRow("보여줄 때", s.PlayOnly ? "레벨을 플레이하는 동안에만 보여요. 에디터에서는 플레이 모드일 때만." : "메뉴·에디터를 포함해 항상 보여요.");
            if (GUILayout.Button(CAlways, !s.PlayOnly ? segOn : segOff)) { s.PlayOnly = false; Main.SaveSettings(); }
            if (GUILayout.Button(CPlayOnly, s.PlayOnly ? segOn : segOff)) { s.PlayOnly = true; Main.SaveSettings(); }
            EndRow();
            if (s.PlayOnly && GameState.Status != null && !GameState.Known) GUILayout.Label(Loc.T(GameState.Status), status);
            if (ToggleRow("배경색", "프리셋에 배경색이 있으면 키 뒤에 깔아요.", ref s.ShowBackground)) { Main.SaveSettings(); ov.ApplyToggles(); }
            if (ToggleRow("키 카운터 표시", "키 칸에도 누른 횟수를 보여줘요 (DM Note 설정의 '키 카운터'와 같아요). 키마다 켜고 끄는 건 편집 창 [카운터] 탭에서.", ref s.KeyCounters)) { Main.SaveSettings(); ov.ApplyToggles(); }
            if (ToggleRow("빠른 그리기", "노트·글자를 모아서 한 번에 그려 렉을 줄여요. 키뷰어가 이상하게 보이면 꺼 주세요.", ref s.FastDraw)) Main.SaveSettings();
            GUILayout.Label(Loc.F("이 모드가 쓰는 시간: 프레임당 평균 {0:0.00}ms (최근 최대 {1:0.00}ms) · 그리기 {2}번", Perf.AvgMs, Perf.PeakMs, Perf.DrawCalls), status);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            BeginRow("노트 속도", s.SpeedOverride
                ? Loc.F("노트가 1초에 올라가는 거리(px)예요. 프리셋 값: {0}", Mathf.RoundToInt(ov.PresetNoteSpeed))
                : Loc.F("프리셋에 저장된 속도({0})를 써요.", Mathf.RoundToInt(ov.PresetNoteSpeed)));
            if (GUILayout.Button(CPresetSpeed, !s.SpeedOverride ? segOn : segOff)) { s.SpeedOverride = false; Main.SaveSettings(); ov.ApplyToggles(); }
            if (GUILayout.Button(CCustomSpeed, s.SpeedOverride ? segOn : segOff))
            {
                if (!s.SpeedOverride) s.NoteSpeed = ov.PresetNoteSpeed;
                s.SpeedOverride = true; Main.SaveSettings(); ov.ApplyToggles();
            }
            EndRow();
            if (s.SpeedOverride && SliderRow("속도", "70 ~ 2000. 바로 적용돼요.", ref s.NoteSpeed, 70f, 2000f, Mathf.RoundToInt(s.NoteSpeed).ToString()))
            {
                s.NoteSpeed = Mathf.Round(s.NoteSpeed / 10f) * 10f;
                if (s.NoteSpeed < 70f) s.NoteSpeed = 70f;
                Main.SaveSettings();
                ov.ApplyToggles();
            }
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            if (PercentRow("size", "크기", "1080p 화면 기준 배율이에요. 놓으면 선명하게 다시 그려요. 크기·위치는 키뷰어(프리셋·탭)마다 따로 저장돼요. 옆 칸에 소수점까지 적을 수 있어요.", ref s.Size, 0.25f, 3f))
            {
                Main.SavePlacement(s.PresetFile, ov.CurrentTab);
                ov.RequestRebake();
            }
            if (PercentRow("posx", "가로 위치", "0% = 왼쪽 끝, 100% = 오른쪽 끝. 마이너스·100% 넘게 하면 화면 밖으로 더 밀어요", ref s.PosX, -1f, 2f)) Main.SavePlacement(s.PresetFile, ov.CurrentTab);
            if (PercentRow("posy", "세로 위치", "0% = 위쪽 끝, 100% = 아래쪽 끝. 마이너스·100% 넘게 하면 화면 밖으로 더 밀어요", ref s.PosY, -1f, 2f)) Main.SavePlacement(s.PresetFile, ov.CurrentTab);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            BeginRow("강조 색", "설정 화면의 버튼 색이에요. #RRGGBB 형식.");
            if (accentEdit == null) accentEdit = s.Accent;
            string ne = GUILayout.TextField(accentEdit, GUILayout.Width(100));
            if (ne != accentEdit)
            {
                accentEdit = ne;
                RGBA c;
                if (Css.TryParseColor(ne, out c) && ne.StartsWith("#") && (ne.Length == 7 || ne.Length == 4))
                {
                    s.Accent = ne;
                    Main.SaveSettings();
                }
            }
            EndRow();
            GUILayout.EndVertical();
        }

        static void DrawInfoTab(UnityModManager.ModEntry entry, Overlay ov)
        {
            GUILayout.BeginVertical(section);
            BeginRow("제작", "라이즈 llized");
            EndRow();
            BeginRow("버전", entry.Info.Version);
            EndRow();
            BeginRow("참고", "DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0)를 참고해서 만든 모드예요. DM Note 공식 프로그램은 아니에요. 라이선스와 수정 내역은 모드 폴더의 LICENSE, NOTICE.md에 있어요.");
            if (GUILayout.Button("DM Note", button)) Application.OpenURL("https://github.com/DmNote-App/DmNote");
            EndRow();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            var st = Main.Settings;
            BeginRow("업데이트", string.IsNullOrEmpty(Updater.Message) ? Loc.F("지금 v{0}", entry.Info.Version) : Updater.Message);
            switch (Updater.Current)
            {
                case Updater.State.Ready:
                    if (GUILayout.Button(Loc.T("재시작해서 적용"), button)) Updater.Restart();
                    break;
                case Updater.State.Available:
                    if (GUILayout.Button(Loc.F("업데이트 (v{0})", Updater.AvailableVersion), button)) Updater.DownloadAsync();
                    break;
                case Updater.State.Checking:
                case Updater.State.Downloading:
                    GUILayout.Label("…", value);
                    break;
                default:
                    if (GUILayout.Button(Loc.T("업데이트 확인"), button)) Updater.CheckAsync(false);
                    break;
            }
            EndRow();
            if (ToggleRow("켤 때 확인", "게임을 켤 때 새 버전이 있는지 확인해요.", ref st.CheckUpdates)) Main.SaveSettings();
            if (ToggleRow("자동으로 받기", "새 버전이 있으면 물어보지 않고 바로 받아요. 끄면 [업데이트]를 눌러야 받아요.", ref st.AutoUpdate)) Main.SaveSettings();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            BeginRow("문의", "버그나 건의는 디스코드로 알려 주세요.");
            if (GUILayout.Button(Loc.T("디스코드"), button)) Application.OpenURL(Main.Discord);
            EndRow();
            GUILayout.EndVertical();
        }

        static void RefreshFiles()
        {
            try
            {
                var list = new List<string>();
                foreach (var f in Directory.GetFiles(Main.PresetDir, "*.json")) list.Add(Path.GetFileName(f));
                list.Sort(StringComparer.OrdinalIgnoreCase);
                presetFiles = list.ToArray();
            }
            catch (Exception) { presetFiles = new string[0]; }
        }

        static void OpenFolder()
        {
            try { Process.Start(Main.PresetDir); }
            catch (Exception) { Application.OpenURL("file:///" + Main.PresetDir.Replace('\\', '/')); }
        }
    }
}
