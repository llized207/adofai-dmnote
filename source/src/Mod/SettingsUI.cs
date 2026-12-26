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
        static readonly string[] TabNames = { "프리셋", "표시", "단축키", "정보" };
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

        static int capturing;
        // 0 없음, 나머지는 바꾸는 중인 단축키 (Act + 1)
        /// <summary>단축키 바꾸는 중 (그동안 단축키가 안 먹어요).</summary>
        public static bool CapturingKey { get { return capturing != 0; } set { capturing = value ? 1 : 0; } }

        static Action later; // 줄 수가 바뀌는 일은 다음 Layout 때 (그리는 도중에 바뀌면 GUILayout이 오류를 내요)
        static string keyNote = ""; // 방금 바꾼 뒤 알려 줄 것 (겹쳐서 뺀 단축키 등)

        /// <summary>단축키 고르는 버튼: 누르고 원하는 키를 누르면 바뀌어요. Esc = 취소 (취소·닫기를 고를 땐 Esc도 넣을 수 있어요), Backspace = 안 씀.</summary>
        static void HotkeyButton(Act a, float width = 0)
        {
            int which = (int)a + 1;
            var ev = Event.current;
            if (capturing == which && ev.type == EventType.KeyDown && !Hotkey.IsModifier(ev.keyCode))
            {
                bool plain = !ev.control && !ev.command && !ev.shift && !ev.alt; string res = null;
                if (plain && ev.keyCode == KeyCode.Backspace) res = a == Act.Editor ? null : "";
                else if (!plain || ev.keyCode != KeyCode.Escape || a == Act.Close)
                    res = new Hotkey { Key = ev.keyCode, Ctrl = ev.control || ev.command, Shift = ev.shift, Alt = ev.alt }.ToString();
                capturing = 0;
                ev.Use();
                if (res != null) later = () => SetKey(a, res);
            }
            string shown = Shortcuts.Show(a);
            if (shown.Length == 0) shown = Loc.T("없음");
            var st = capturing == which ? pillOn : button; string text = capturing == which ? Loc.T("키를 누르세요…") : shown;
            if (width > 0 ? GUILayout.Button(text, st, GUILayout.Width(width)) : GUILayout.Button(text, st)) capturing = capturing == which ? 0 : which;
        }

        static void SetKey(Act a, string text)
        {
            var lost = Shortcuts.Set(a, text);
            keyNote = "";
            if (lost.Count == 1 && lost[0].Id == Act.Editor) keyNote = Loc.T("편집 창 열기에 쓰는 키라 넣지 않았어요");
            else if (lost.Count > 0)
            {
                string names = "";
                foreach (var o in lost) names += (names.Length > 0 ? ", " : "") + Loc.T(o.Name);
                keyNote = Loc.F("같은 키를 쓰던 단축키에서는 뺐어요: {0}", names);
            }
            Main.SaveSettings();
        }

        static void DrawKeysTab()
        {
            GUILayout.BeginVertical(section);
            BeginRow("모든 단축키", capturing != 0 ? "바꿀 키를 누르세요 (Backspace = 안 씀, Esc = 취소)" : "단추를 누르고 원하는 키를 누르면 바뀌어요. Ctrl·Shift·Alt를 같이 눌러도 돼요.");
            if (GUILayout.Button(Loc.T("모두 처음 값으로"), button)) later = () => { capturing = 0; keyNote = ""; Shortcuts.ResetAll(); Main.SaveSettings(); };
            EndRow();
            if (keyNote.Length > 0) GUILayout.Label(keyNote, status);
            GUILayout.EndVertical();
            string group = null;
            foreach (var i in Shortcuts.All)
            {
                if (i.Group != group)
                {
                    if (group != null) GUILayout.EndVertical();
                    group = i.Group;
                    GUILayout.BeginVertical(section);
                    GUILayout.Label(Loc.T(group), rowDesc);
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.T(i.Name), rowName);
                GUILayout.FlexibleSpace();
                if (!Shortcuts.IsDefault(i.Id) && GUILayout.Button(Loc.T("처음 값"), button, GUILayout.Width(80))) { var it = i; later = () => { capturing = 0; SetKey(it.Id, it.Default); }; }
                HotkeyButton(i.Id, 190);
                GUILayout.EndHorizontal();
                GUILayout.Space(2);
            }
            if (group != null) GUILayout.EndVertical();
        }

        public static void Draw(UnityModManager.ModEntry entry)
        {
            EnsureStyles();
            if (later != null && Event.current.type == EventType.Layout) { var act = later; later = null; act(); }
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
                case 2: DrawKeysTab(); break;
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

        static readonly Dictionary<string, string> pctBuf = new Dictionary<string, string>();
        static GUIStyle pctField;

        /// <summary>방금 그린 글자 칸 밖을 누르면 칸에서 나와요 (빈 곳을 눌러도 적용되게).</summary>
        static void BlurOnClickAway(bool focused)
        {
            var e = Event.current;
            if (focused && e.rawType == EventType.MouseDown && !GUILayoutUtility.GetLastRect().Contains(e.mousePosition)) GUI.FocusControl(null);
        }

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
            BlurOnClickAway(focused);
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

        static bool removeAsk, pendingRemove; static int pendingRemoveAsk;

        /// <summary>프리셋을 이 모드에서만 빼요 (파일은 그대로). 키뷰어가 사라지고, 다음 편집 때 다시 골라요.</summary>
        static void RemovePreset(Settings s, Overlay ov)
        {
            if (EditorWindow.IsOpen) { ov.SetStatus(Loc.T("편집 창을 먼저 닫아 주세요")); return; }
            if (ov.HasUnsavedEdits) { ov.SetStatus(Loc.T("편집 창에서 저장하지 않은 변경이 있어요. 먼저 저장해 주세요")); return; }
            string name = Path.GetFileName(s.PresetFile);
            s.PresetFile = "";
            s.TabId = "";
            Main.SaveSettings();
            ov.Unload(Loc.F("'{0}'을(를) 모드에서 뺐어요 (파일은 그대로 있어요)", name));
            CamManager.StopAll();
        }

        static void DrawPresetTab(Settings s, Overlay ov)
        {
            // 프리셋 파일 고르기는 편집 창 [불러오기]에서 해요 (설정 화면의 파일 목록은 뺐어요)
            // 탭 고르기·삭제는 편집 창에서 해요 (설정 화면의 탭 목록은 뺐어요)

            // 지금 쓰는 프리셋 + 모드에서 빼기 (파일은 그대로)
            if (Event.current.type == EventType.Layout)
            {
                if (pendingRemove) { pendingRemove = false; removeAsk = false; RemovePreset(s, ov); }
                if (pendingRemoveAsk != 0) { removeAsk = pendingRemoveAsk > 0; pendingRemoveAsk = 0; }
            }
            bool has = !string.IsNullOrEmpty(s.PresetFile);
            GUILayout.BeginVertical(section);
            BeginRow("현재 프리셋", has ? Path.GetFileName(s.PresetFile) : Loc.T("없음"));
            if (has && !removeAsk && GUILayout.Button(Loc.T("모드에서 빼기"), button)) pendingRemoveAsk = 1;
            EndRow();
            if (has && removeAsk)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.T("이 프리셋을 모드에서 뺄까요? 파일은 지우지 않아요. (다시 쓰려면 편집 창 [전체 불러오기])"), rowDesc);
                if (GUILayout.Button(Loc.T("빼기"), button, GUILayout.Width(70))) pendingRemove = true;
                if (GUILayout.Button(Loc.T("취소"), button, GUILayout.Width(70))) pendingRemoveAsk = -1;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            string hk = Shortcuts.Show(Act.Editor);
            BeginRow(Loc.F("편집 ({0})", hk), Loc.F("{0}를 누르면 바로 열고 닫아요. DM Note와 같은 편집 화면에서 키를 옮기고 모양·노트·카운터를 바꿔요. 저장하면 프리셋 파일에 바로 써요 (처음 저장할 때 .bak 백업).", hk));
            if (GUILayout.Button(CEdit, button))
            {
                ov.RequestEditor();
            }
            EndRow();
            BeginRow("편집 단축키", capturing == (int)Act.Editor + 1 ? "바꿀 키를 누르세요 (Ctrl·Shift·Alt 같이 가능, Esc = 취소)" : "누르고 원하는 키를 누르면 바뀌어요.");
            {
                HotkeyButton(Act.Editor);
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
            if (PercentRow("size", "크기", "게임 화면에 보이는 키뷰어 전체 크기예요. 키뷰어(프리셋·탭)마다 따로 저장돼요. 옆 칸에 소수점까지 적을 수 있어요.", ref s.Size, 0.25f, 3f))
            {
                Main.SavePlacement(s.PresetFile, ov.CurrentTab);
                ov.RequestRebake();
            }
            GUILayout.EndVertical();

            GUILayout.BeginVertical(section);
            BeginRow("숨기기 단축키", capturing == (int)Act.Hide + 1 ? "바꿀 키를 누르세요 (Backspace = 안 씀, Esc = 취소)" : "누르면 키뷰어를 숨기고, 한 번 더 누르면 다시 보여요." + (Overlay.HiddenByKey ? " " + Loc.T("(지금 숨김)") : ""));
            {
                HotkeyButton(Act.Hide);
            }
            EndRow();
            if (ToggleRow("키 리미터", "키뷰어에 있는 키만 얼불춤 판정에 들어가요. 게임의 키 제한 기능을 빌려 쓰고, 게임 설정은 바꾸지 않아요. 플레이 중에만 적용돼요." + (KeyLimiter.Status.Length > 0 ? " " + Loc.T(KeyLimiter.Status) : ""), ref s.KeyLimiter)) Main.SaveSettings();
            GUILayout.EndVertical();

            if (Plat.Mac)
            {
                GUILayout.BeginVertical(section);
                bool ok = MacInput.AllowedNow();
                BeginRow("다른 창에서도 키 읽기", ok ? "켜져 있어요. 게임 창 밖에서 누른 키도 보여요." : "안 켜도 게임 안에서는 키뷰어가 잘 나와요. 켜려면 [권한 열기]를 누르고, 입력 모니터링에서 얼불춤을 켠 뒤 게임을 다시 켜 주세요.");
                if (ok) ov.RetryMacInput();
                else if (GUILayout.Button(Loc.T("권한 열기"), button)) MacInput.Ask();
                EndRow();
                GUILayout.EndVertical();
            }

            GUILayout.BeginVertical(section);
            BeginRow("강조 색", "설정 화면의 버튼 색이에요. #RRGGBB 형식.");
            if (accentEdit == null) accentEdit = s.Accent;
            string ne = GUILayout.TextField(accentEdit, GUILayout.Width(100));
            if (ne != accentEdit)
            {
                accentEdit = ne;
                RGBA c;
                if (Css.TryParseColor(ne, out c) && ne.StartsWith("#", StringComparison.Ordinal) && (ne.Length == 7 || ne.Length == 4))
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

        static void OpenFolder()
        {
            try { Plat.OpenFolder(Main.PresetDir); }
            catch (Exception) { Application.OpenURL(Plat.FileUrl(Main.PresetDir)); }
        }
    }
}
