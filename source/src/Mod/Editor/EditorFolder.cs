// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 아래 막대 폴더 메뉴 (DM Note와 같은 모양):
    ///   불러오기 ▸ 전체 불러오기 / 현재 탭에 불러오기
    ///   내보내기 ▸ 전체 내보내기 / 현재 탭 내보내기
    /// 폴더 아이콘 자체는 저장 (Ctrl+S).
    /// </summary>
    public sealed partial class EditorWindow
    {
        Rect folderAnchor;
        int folderSub = -1; // 0 = 불러오기, 1 = 내보내기
        const float FolderW = 150, FolderSubW = 196, FolderRowH = 32;

        static readonly string[] FolderMain = { "불러오기", "내보내기" };
        static readonly string[][] FolderItems =
        {
            new[] { "전체 불러오기", "현재 탭에 불러오기" },
            new[] { "전체 내보내기", "현재 탭 내보내기", "전체 (DM Note용)", "현재 탭 (DM Note용)" },
        };

        /// <summary>열 때: 이 모드 형식과 DM Note 형식 둘 다.</summary>
        public static string PresetFilter { get { return Loc.T("키뷰어 프리셋") + " (*.adkv;*.json)\0*.adkv;*.json\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0"; } }
        static string NativeFilter { get { return Loc.T("키뷰어 프리셋") + " (*.adkv)\0*.adkv\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0"; } }
        static string JsonFilter { get { return Loc.T("DM Note 프리셋") + " (*.json)\0*.json\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0"; } }

        void OpenFolderPopup(Rect anchor)
        {
            CommitEditIfAny();
            folderAnchor = anchor;
            folderSub = -1;
            pop = Pop.Folder;
        }

        void DrawFolderPopup(Event e)
        {
            float mh = 6 + FolderMain.Length * FolderRowH + 6;
            var main = new Rect(folderAnchor.xMax - FolderW * K, folderAnchor.y - mh * K - 6 * K, FolderW * K, mh * K);
            Rect subR = default(Rect);
            if (folderSub >= 0)
            {
                float sh = 6 + FolderItems[folderSub].Length * FolderRowH + 6;
                subR = new Rect(main.x - FolderSubW * K - 6 * K, Mathf.Min(main.y + folderSub * FolderRowH * K, main.yMax - sh * K), FolderSubW * K, sh * K);
            }
            popRect = folderSub >= 0 ? Rect.MinMaxRect(subR.x, Mathf.Min(main.y, subR.y), main.xMax, Mathf.Max(main.yMax, subR.yMax)) : main;

            Ui.Box(main, Ui.Popup, 10, Ui.PopupBorder, 1);
            float mx = (main.x - wx) / K, my = (main.y - wy) / K;
            for (int i = 0; i < FolderMain.Length; i++)
            {
                var r = Ui.R(mx + 5, my + 6 + i * FolderRowH, FolderW - 10, FolderRowH - 2);
                bool on = folderSub == i;
                if (Ui.Hover(r)) folderSub = i;
                if (on || Ui.Hover(r)) Ui.Box(r, Ui.Hex("#343437"), 6);
                Ui.Text(Ui.R(mx + 16, my + 6 + i * FolderRowH, FolderW - 40, FolderRowH - 2), FolderMain[i], 12.5f, on ? Ui.Value : Ui.Label, TextAnchor.MiddleLeft, on);
                Ui.Text(Ui.R(mx + FolderW - 28, my + 6 + i * FolderRowH, 14, FolderRowH - 2), "›", 15, Ui.Dim, TextAnchor.MiddleCenter);
                if (Ui.Click(r)) folderSub = i;
            }
            if (folderSub < 0) return;

            Ui.Box(subR, Ui.Popup, 10, Ui.PopupBorder, 1);
            float sx = (subR.x - wx) / K, sy = (subR.y - wy) / K;
            var items = FolderItems[folderSub];
            for (int i = 0; i < items.Length; i++)
            {
                var r = Ui.R(sx + 5, sy + 6 + i * FolderRowH, FolderSubW - 10, FolderRowH - 2);
                if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#343437"), 6);
                Ui.Text(Ui.R(sx + 16, sy + 6 + i * FolderRowH, FolderSubW - 24, FolderRowH - 2), items[i], 12.5f, Ui.Label);
                if (Ui.Click(r))
                {
                    int which = folderSub * 2 + i;
                    ClosePop();
                    FolderAction(which);
                    return;
                }
            }
        }

        void FolderAction(int which)
        {
            if (FilePicker.IsOpen) { Toast("파일 창이 이미 열려 있어요"); return; }
            string dir = Main.PresetDir;
            switch (which)
            {
                case 0: // 전체 불러오기 = 다른 프리셋 열기
                    FilePicker.OpenFor(dir, PresetFilter, Loc.T("불러올 프리셋 (전체)"), path =>
                    {
                        // 고치던 프리셋은 저장하고 넘어가요
                        string bad; CommitEditIfAny();
                        if (ov.HasUnsavedEdits && !ov.SavePreset(out bad)) { Toast(Loc.F("저장하지 못했어요: {0}", bad)); return; }
                        ov.LoadError = null;
                        ov.SelectPreset(path);
                        selKind = -1; sel.Clear(); viewInit = false;
                        string newer = null;
                        try
                        {
                            // 편집해서 .adkv로 저장해 둔 게 있는데 예전 .json을 고른 경우
                            string n = Path.ChangeExtension(path, null) + PresetFile.Ext;
                            if (!PresetFile.IsNative(path) && File.Exists(n) && File.GetLastWriteTimeUtc(n) > File.GetLastWriteTimeUtc(path)) newer = Path.GetFileName(n);
                        }
                        catch (Exception) { }
                        Toast(newer != null ? Loc.F("예전 .json을 불러왔어요. 이 모드에서 편집한 건 {0}에 있어요", newer) : Loc.F("불러오는 중… {0}", Path.GetFileName(path)));
                    });
                    break;
                case 1: // 현재 탭에 불러오기
                    FilePicker.OpenFor(dir, PresetFilter, Loc.T("현재 탭에 불러올 프리셋"), path => StartTabImport(path));
                    break;
                case 2: // 전체 내보내기
                case 4: // DM Note용 (.json)
                    {
                        bool js = which == 4;
                        string def = Path.GetFileNameWithoutExtension(ov.LoadedPath ?? "preset") + Loc.T("_내보내기") + (js ? ".json" : PresetFile.Ext);
                        FilePicker.SaveFor(dir, js ? JsonFilter : NativeFilter, Loc.T("전체 내보내기"), def, js ? "json" : "adkv", path => WriteAsync(path, ov.CurrentPreset.Root, "전체"));
                        break;
                    }
                case 3: // 현재 탭 내보내기
                case 5:
                    {
                        bool js = which == 5;
                        string def = SafeName(TabName(Tab)) + (js ? ".json" : PresetFile.Ext);
                        FilePicker.SaveFor(dir, js ? JsonFilter : NativeFilter, Loc.T("현재 탭 내보내기"), def, js ? "json" : "adkv", path => WriteAsync(path, TabOnlyRoot(ov.CurrentPreset.Root, Tab), "현재 탭"));
                        break;
                    }
            }
        }

        static string SafeName(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return string.IsNullOrEmpty(s) ? "tab" : s;
        }

        string TabName(string id)
        {
            foreach (var t in CustomTabs()) if (t.Value == id) return t.Key;
            if (id != null && id.Length > 3 && id.EndsWith("key", StringComparison.Ordinal) && (id == "4key" || id == "5key" || id == "6key" || id == "8key")) return Loc.F("{0}버튼", id.Substring(0, id.Length - 3));
            return id;
        }

        // ── 쓰기 (큰 프리셋도 게임이 멈추지 않게 따로) ──
        volatile string writeDone, writeError;

        static bool SameFile(string a, string b)
        {
            try { return a != null && b != null && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        void WriteAsync(string path, Dictionary<string, object> root, string what)
        {
            // 지금 열린 프리셋 파일 위에 덮어쓰면 (특히 탭 하나만) 나머지 탭이 다 사라져요
            if (SameFile(path, ov.LoadedPath)) { Toast("지금 쓰는 프리셋 파일에는 내보낼 수 없어요. 다른 이름을 적어 주세요 (저장은 Ctrl+S)"); return; }
            // .json으로 끝나면 DM Note 형식, 아니면 이 모드 형식
            string text = null;
            PresetFile.Packed pack = null;
            try
            {
                Preset.MarkCurrent(root, Tab);
                CursorTree.Export(root);
                if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) text = Json.Write(Preset.ForSave(root));
                else pack = PresetFile.Pack(root);
            } // 글로 바꾸는 건 지금 (편집과 겹치지 않게)
            catch (Exception ex) { Toast(Loc.F("내보내지 못했어요: {0}", ex.Message)); return; }
            Toast(Loc.F("{0} 내보내는 중…", Loc.T(what)));
            new Thread(() =>
            {
                try
                {
                    if (pack != null) pack.WriteTo(path + ".tmp");
                    else File.WriteAllText(path + ".tmp", text, new System.Text.UTF8Encoding(false));
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(path + ".tmp", path);
                    writeDone = Loc.F("{0} 내보냈어요: {1}", Loc.T(what), Path.GetFileName(path));
                }
                catch (Exception ex) { writeError = Loc.F("내보내지 못했어요: {0}", ex.Message); }
            }) { IsBackground = true }.Start();
        }

        static readonly string[] TabMaps = { "keys", "keyPositions", "statPositions", "spritePositions", "camPositions", "graphPositions", "knobPositions", "cursorPositions", "elementTree", "layerGroups", "tabNoteOverrides", "tabCssOverrides" };

        /// <summary>한 탭만 남긴 프리셋 (쓰인 이미지·소리·폰트만 같이).</summary>
        static Dictionary<string, object> TabOnlyRoot(Dictionary<string, object> root, string tab)
        {
            var o = new Dictionary<string, object>();
            foreach (var kv in root)
            {
                if (Array.IndexOf(TabMaps, kv.Key) >= 0 || kv.Key.StartsWith("embedded", StringComparison.Ordinal) || kv.Key == "customTabs" || kv.Key == "tabOrder" || kv.Key == "tabTree") continue;
                o[kv.Key] = kv.Value;
            }
            var part = new Dictionary<string, object>();
            foreach (var m in TabMaps)
            {
                var map = J.Obj(root, m);
                if (map == null || !map.ContainsKey(tab)) continue;
                o[m] = new Dictionary<string, object> { { tab, map[tab] } };
                part[m] = map[tab];
            }
            var custom = J.Arr(root, "customTabs");
            if (custom != null)
                foreach (var t in custom) if (J.Str(t, "id") == tab) o["customTabs"] = new List<object> { t };
            o["tabOrder"] = new List<object> { tab };
            o["selectedKeyType"] = tab;
            CopyUsedResources(root, o, Json.Write(part));
            return o;
        }

        /// <summary>글(JSON)에서 쓰인 이미지·소리·폰트를 src에서 dst로 (이미 있으면 건너뜀).</summary>
        static void CopyUsedResources(Dictionary<string, object> src, Dictionary<string, object> dst, string usedText)
        {
            CopyEmbedded(src, dst, "embeddedLocalImages", "imageId", id => usedText.Contains(Preset.ImagePrefix + id));
            CopyEmbedded(src, dst, "embeddedLocalSounds", "soundId", id => usedText.Contains(Preset.SoundPrefix + id));
            CopyEmbedded(src, dst, "embeddedLocalVideos", "videoId", id => usedText.Contains(Preset.VideoPrefix + id));
            // 폰트: fontFamily 이름이 쓰였으면 그 사용자 폰트와 파일
            var fonts = J.Arr(J.Obj(src, "fontSettings"), "customFonts");
            if (fonts == null) return;
            var dfs = J.Obj(dst, "fontSettings");
            if (dfs == null || ReferenceEquals(dfs, J.Obj(src, "fontSettings"))) { dfs = new Dictionary<string, object>(); if (J.Obj(src, "fontSettings") != null) foreach (var kv in J.Obj(src, "fontSettings")) dfs[kv.Key] = kv.Value; dst["fontSettings"] = dfs; }
            var dcustom = J.Arr(dfs, "customFonts");
            if (dcustom == null || ReferenceEquals(dcustom, fonts)) { dcustom = dcustom == null ? new List<object>() : new List<object>(dcustom); dfs["customFonts"] = dcustom; }
            var usedFontIds = new HashSet<string>();
            foreach (var f in fonts)
            {
                string name = J.Str(f, "name");
                if (string.IsNullOrEmpty(name) || !usedText.Contains("\"" + name + "\"")) continue;
                bool exists = false;
                foreach (var g in dcustom) if (J.Str(g, "name") == name) exists = true;
                if (!exists) dcustom.Add(f);
                if (J.Str(f, "type") == "local" && J.Str(f, "id") != null) usedFontIds.Add(J.Str(f, "id"));
            }
            CopyEmbedded(src, dst, "embeddedLocalFonts", "fontId", id => usedFontIds.Contains(id));
        }

        static void CopyEmbedded(Dictionary<string, object> src, Dictionary<string, object> dst, string key, string idKey, Func<string, bool> used)
        {
            var list = J.Arr(src, key);
            if (list == null) return;
            var dl = J.Arr(dst, key);
            if (dl == null || ReferenceEquals(dl, list)) { dl = dl == null ? new List<object>() : new List<object>(dl); dst[key] = dl; }
            var have = new HashSet<string>();
            foreach (var o in dl) { var i = J.Str(o, idKey); if (i != null) have.Add(i); }
            foreach (var o in list)
            {
                string id = J.Str(o, idKey);
                if (id != null && !have.Contains(id) && used(id)) { dl.Add(o); have.Add(id); }
            }
        }

        // ── 현재 탭에 불러오기 (파일 읽기·해석은 따로) ──
        volatile object importResult; // Dictionary 또는 Exception
        string importName;

        void StartTabImport(string path)
        {
            importName = Path.GetFileName(path);
            Toast(Loc.F("불러오는 중… {0}", importName));
            new Thread(() =>
            {
                try { importResult = (object)PresetFile.Read(path) ?? new FormatException(Loc.T("프리셋 파일이 아니에요")); }
                catch (Exception ex) { importResult = ex; }
            }) { IsBackground = true }.Start();
        }

        /// <summary>매 프레임: 끝난 불러오기·내보내기 처리.</summary>
        void FolderTick()
        {
            if (ov.LoadError != null) { Toast(ov.LoadError); ov.LoadError = null; }
            if (writeDone != null) { Toast(writeDone); writeDone = null; }
            if (writeError != null) { Toast(writeError); writeError = null; }
            var r = importResult;
            if (r == null) return;
            importResult = null;
            var ex = r as Exception;
            if (ex != null) { Toast(Loc.F("불러오지 못했어요: {0}", ex.Message)); return; }
            var src = r as Dictionary<string, object>;
            if (src == null) { Toast("프리셋 파일이 아니에요"); return; }
            ApplyTabImport(src);
        }

        void ApplyTabImport(Dictionary<string, object> src)
        {
            // 가져올 탭: 그 파일에서 선택돼 있던 탭 → 키가 있는 첫 탭
            Preset sp;
            try { sp = Preset.FromRoot(src); } catch (Exception ex) { Toast(Loc.F("프리셋을 해석하지 못했어요: {0}", ex.Message)); return; }
            string from = J.Str(src, "selectedKeyType");
            bool ok = false;
            foreach (var t in sp.Tabs) if (t.Id == from) ok = true;
            if (!ok) from = sp.DefaultTabId();
            if (from == null) { Toast("불러올 키가 있는 탭이 없어요"); return; }

            var root = ov.CurrentPreset.Root;
            var part = new Dictionary<string, object>();
            foreach (var m in TabMaps)
            {
                var smap = J.Obj(src, m);
                var dmap = J.Obj(root, m);
                if (smap == null || !smap.ContainsKey(from))
                {
                    if (dmap != null && (m == "keys" || m == "keyPositions" || m == "statPositions" || m == "spritePositions" || m == "camPositions" || m == "graphPositions" || m == "knobPositions" || m == "cursorPositions")) dmap[Tab] = new List<object>();
                    else if (dmap != null) dmap.Remove(Tab);
                    continue;
                }
                if (dmap == null) { dmap = new Dictionary<string, object>(); root[m] = dmap; }
                dmap[Tab] = Json.Parse(Json.Write(smap[from]));
                part[m] = dmap[Tab];
            }
            // 쓰인 이미지·소리·폰트도 가져와요
            CopyUsedResources(src, root, Json.Write(part));
            ov.RegisterEmbedded();
            FontLib.Invalidate();
            selKind = -1; sel.Clear(); ForgetView();
            CenterAll();
            Changed(false);
            Toast(Loc.F("현재 탭에 불러왔어요: {0} ({1})", importName, TabNameIn(src, from)));
        }

        /// <summary>이 탭의 요소를 통째로 옮겨 게임 화면 네모 가운데로.</summary>
        void CenterAll()
        {
            Rect s; if (!ov.ScreenBox(Sc, out s)) return;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && x0 == float.MaxValue) return;
                float dx = Mathf.Round(s.center.x - (x0 + x1) / 2), dy = Mathf.Round(s.center.y - (y0 + y1) / 2);
                for (int kind = 0; kind < KindCount; kind++)
                {
                    var arr = ElemList(kind); if (arr == null) continue;
                    foreach (var o in arr)
                    {
                        var el = o as Dictionary<string, object>; if (el == null) continue;
                        if (pass == 1) { el["dx"] = Round(J.Num(el, "dx", 0) + dx); el["dy"] = Round(J.Num(el, "dy", 0) + dy); continue; }
                        if (J.Bool(el, "hidden", false)) continue;
                        var b = AabbOf(el); x0 = Mathf.Min(x0, b.X); y0 = Mathf.Min(y0, b.Y); x1 = Mathf.Max(x1, b.R); y1 = Mathf.Max(y1, b.B);
                    }
                }
            }
        }

        static int Count(Dictionary<string, object> root, string key) { var l = J.Arr(root, key); return l != null ? l.Count : 0; }

        static string TabNameIn(Dictionary<string, object> root, string id)
        {
            var custom = J.Arr(root, "customTabs");
            if (custom != null) foreach (var t in custom) if (J.Str(t, "id") == id) return J.Str(t, "name", id);
            return id;
        }
    }
}
