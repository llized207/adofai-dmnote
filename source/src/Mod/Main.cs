// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using DMNoteKeyViewer.Core;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityModManagerNet;

namespace DMNoteKeyViewer
{
    public class Settings : UnityModManager.ModSettings
    {
        public string PresetFile = "";   // Presets 폴더 안 파일 이름, 또는 다른 곳의 전체 경로
        public string LastDir = "";
        public string ScreenSalt = "";   // 모니터 화면을 이 컴퓨터에서 골랐는지 알아보는 데 써요 (MonitorManager)
        public string TabId = "";
        public bool Visible = true;
        public bool PlayOnly = false;    // true = 레벨 플레이 중에만 보여줘요
        public float Size = 1f;          // 1080p 기준 배율
        public float PosX = 0.02f;       // 0 = 왼쪽, 1 = 오른쪽
        public float PosY = 0.95f;       // 0 = 위, 1 = 아래
        public float Opacity = 1f;
        public bool ShowNotes = true;
        public bool ShowBackground = true;
        public bool FastDraw = true; // 같은 텍스처를 모아 한 번에 그리기
        // 편집 창 캔버스 (그리드 탭)
        public int PaintBackKind, PaintBackFit; public string PaintBackColor = "#FFFFFF", PaintBackImage = ""; public float PaintBackAlpha = 1f; // 그림판 배경: 0 없음 1 색 2 이미지
        public float EditorW = 905f, EditorH = 490f; // 편집 창 크기 (설계 px)
        public float EditorScale = 0.85f; // 편집 창 글자·버튼 배율
        public string EditorKey = "F9";     // 편집 창 열고 닫는 단축키
        public string HideKey = "";         // 키뷰어 숨기기/보이기 단축키 ("" = 안 씀)
        public List<string> Keys = new List<string>(); // 나머지 단축키 중 바꾼 것만 ("Undo=Ctrl+Q", Shortcuts)
        public bool RecordMode = false;     // 녹화 모드: 모드 알림·불러오는 화면을 게임 화면에 안 띄워요
        public List<string> ClosedTabGroups = new List<string>(); // 탭 목록에서 접어 둔 그룹 id
        // 버츄얼 얼굴 추적·마이크: 사람마다 다른 장치라 프리셋이 아니라 이 컴퓨터에만 저장해요
        public bool PuppetCam, PuppetMic; public string PuppetCamDev = "", PuppetMicDev = ""; public float PuppetMicGain = 100f;
        public string SecondTab = "";       // 같이 보여줄 두 번째 탭 (손·발 등, "" = 없음)
        public float GridSnap = 1f;        // 옮기기·크기 바꾸기 격자 (px, 1 = 1px 단위)
        public bool GridSnapV2;            // 예전 기본값 5 → 1로 한 번 바꿨는지
        public float OverlayMargin = 0f;   // 게임 화면 가장자리에서 띄우는 여백 (px, 1080p 기준)
        public bool ShowMinimap = true;
        public bool ShowScreen = true;     // 편집 캔버스에 게임 화면(검은 네모) 보이기
        public bool AlignGuide = true;     // 가장자리·가운데 맞추기
        public bool SpacingGuide = true;   // 같은 간격 맞추기
        public bool SizeGuide = true;      // 같은 크기 맞추기
        public bool SpeedOverride = false;   // true = 아래 속도 사용, false = 프리셋 속도
        public float NoteSpeed = 400f;
        public bool KeyCounters = false;   // 키 칸에도 누른 횟수 표시 (DM Note '키 카운터 표시')
        public bool CheckUpdates = true;
        public List<string> RecentSolid = new List<string>();   // 색 고르기 최근 단색 (7)
        public List<string> RecentGrad = new List<string>();    // 최근 그라데이션 (7, JSON)   // 게임 켤 때 새 버전 확인
        public bool CutPro = true;         // 고급 AI를 받았으면 누끼에 써요
        public bool AutoUpdate = true;     // 새 버전이 있으면 바로 받기
        public string Accent = "#7C8CFF";
        public int Lang = -1;               // 0 한국어, 1 English, 2 中文, 3 日本語 (-1 = 아직 안 고름)
        /// <summary>키뷰어(프리셋 파일 + 탭)마다 따로 기억하는 위치·크기.</summary>
        public List<Placement> Placements = new List<Placement>();

        public override void Save(UnityModManager.ModEntry modEntry)
        {
            Save(this, modEntry);
            // 온전히 저장됐으면 여벌을 남겨요 (저장 도중 게임이 강제로 꺼져 파일이 깨졌을 때 되돌리려고)
            try
            {
                string p = Path.Combine(modEntry.Path, "Settings.xml");
                if (Whole(p)) File.Copy(p, p + ".bak", true);
            }
            catch (Exception) { }
        }

        static bool Whole(string p)
        {
            return File.Exists(p) && File.ReadAllText(p).TrimEnd().EndsWith("</Settings>", StringComparison.Ordinal);
        }

        /// <summary>설정 파일이 깨졌으면 여벌로 되돌려요. (불러오기 전에)</summary>
        public static void Repair(string dir)
        {
            try
            {
                string p = Path.Combine(dir, "Settings.xml");
                if (File.Exists(p) && !Whole(p) && Whole(p + ".bak")) { File.Copy(p + ".bak", p, true); Main.Log("깨진 설정 파일을 여벌로 되돌렸어요"); }
            }
            catch (Exception) { }
        }
    }

    public class Placement
    {
        public string Key = "";
        public float PosX, PosY, Size = 1f;
        public float ViewX, ViewY, ViewZoom; // 편집 창 카메라: 보고 있던 곳의 가운데와 배율 (ViewZoom 0 = 아직 안 움직임 → 게임 화면 네모를 가운데로)
        [System.Xml.Serialization.XmlIgnore] public bool Fresh; // 방금 처음 불러온 키뷰어: 화면에 뜰 때 가운데로 (Overlay.CenterFresh)
        public bool NoOverlay; // 3.53~3.55 오버레이 칸을 뺀 뒤 위치를 맞췄는지 (Overlay.KeepAfterDrop). 새로 만든 위치는 처음부터 true
    }

    public static class Main
    {
        public static string PlacementKey(string presetFile, string tab)
        {
            return System.IO.Path.GetFileName(presetFile ?? "") + "|" + (tab ?? "");
        }

        /// <summary>이 키뷰어의 저장된 위치·크기를 꺼내 settings에 넣어요. 처음 보는 키뷰어면 지금 값을 저장. 크기가 바뀌면 true.</summary>
        public static bool LoadPlacement(string presetFile, string tab)
        {
            string key = PlacementKey(presetFile, tab);
            foreach (var p in Settings.Placements)
                if (p.Key == key)
                {
                    bool sizeChanged = System.Math.Abs(p.Size - Settings.Size) > 1e-4f;
                    Settings.PosX = p.PosX; Settings.PosY = p.PosY; Settings.Size = p.Size;
                    return sizeChanged;
                }
            // 처음 보는 키뷰어는 게임 화면 가운데 (크기를 알게 되면 Overlay.CenterFresh가 정확히 맞춰요)
            Settings.PosX = Settings.PosY = 0.5f;
            SavePlacement(presetFile, tab);
            var fresh = FindPlacement(key); if (fresh != null) fresh.Fresh = true;
            return false;
        }

        /// <summary>프리셋 파일 이름이 바뀔 때: 저장해 둔 위치·크기를 새 이름으로도.</summary>
        public static void CopyPlacements(string from, string to)
        {
            string a = PlacementKey(from, ""), b = PlacementKey(to, "");
            if (a == b) return;
            Settings.Placements.RemoveAll(p => p.Key.StartsWith(b, System.StringComparison.Ordinal));
            foreach (var p in Settings.Placements.ToArray())
                if (p.Key.StartsWith(a, System.StringComparison.Ordinal))
                    Settings.Placements.Add(new Placement { Key = b + p.Key.Substring(a.Length), PosX = p.PosX, PosY = p.PosY, Size = p.Size, NoOverlay = p.NoOverlay, ViewX = p.ViewX, ViewY = p.ViewY, ViewZoom = p.ViewZoom });
        }

        /// <summary>저장된 위치 (PlacementKey). 없으면 null.</summary>
        public static Placement FindPlacement(string key)
        {
            foreach (var p in Settings.Placements) if (p.Key == key) return p;
            return null;
        }

        /// <summary>두 번째 탭용: 저장된 위치·크기 (없으면 오른쪽 아래로 새로 만들어요).</summary>
        public static Placement GetPlacement(string presetFile, string tab)
        {
            string key = PlacementKey(presetFile, tab);
            foreach (var p in Settings.Placements) if (p.Key == key) return p;
            var e = new Placement { Key = key, PosX = 0.98f, PosY = 0.95f, Size = Settings.Size, NoOverlay = true };
            Settings.Placements.Add(e);
            SaveSettings();
            return e;
        }

        /// <summary>지금 위치·크기를 이 키뷰어 것으로 저장.</summary>
        public static void SavePlacement(string presetFile, string tab)
        {
            if (string.IsNullOrEmpty(tab)) return;
            string key = PlacementKey(presetFile, tab);
            Placement e = null;
            foreach (var p in Settings.Placements) if (p.Key == key) e = p;
            if (e == null) { e = new Placement { Key = key, NoOverlay = true }; Settings.Placements.Add(e); }
            e.PosX = Settings.PosX; e.PosY = Settings.PosY; e.Size = Settings.Size;
            SaveSettings();
        }

        public static UnityModManager.ModEntry Mod;
        public static Settings Settings;
        public static string PresetDir;
        static GameObject host;

        public const string Discord = "https://discord.com/users/1096652567515254795";

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Mod = modEntry;
            Plat.Init();
            Settings.Repair(modEntry.Path);
            bool hadSettings = File.Exists(Path.Combine(modEntry.Path, "Settings.xml"));
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            // 언어: 처음이면 컴퓨터 언어로, 예전부터 쓰던 사람은 한국어 그대로 (설정 화면의 Language 버튼으로 바꿔요)
            if (Settings.Lang < 0 || Settings.Lang > 3) Settings.Lang = hadSettings ? Loc.Ko : Loc.FromSystem(Application.systemLanguage.ToString());
            Shortcuts.Refresh();
            Loc.Lang = Settings.Lang;
            if (!Settings.GridSnapV2) { if (Settings.GridSnap == 5f) Settings.GridSnap = 1f; Settings.GridSnapV2 = true; }
            // 설정 화면에서 뺀 항목은 고정값 (키뷰어 보이기, 노트 켜기, 불투명도 100%, 녹화 모드 끔, 같이 보기 없음). 크기·위치는 저장된 값 그대로
            Settings.Visible = true;
            Settings.ShowNotes = true;
            Settings.Opacity = 1f;
            Settings.RecordMode = false;
            Settings.SecondTab = "";
            PresetDir = Path.Combine(modEntry.Path, "Presets");
            try { Directory.CreateDirectory(PresetDir); } catch (Exception) { }
            Updater.CleanupOld();
            if (Settings.CheckUpdates) Updater.CheckAsync(Settings.AutoUpdate);
            modEntry.OnToggle = OnToggle;
            modEntry.OnGUI = SettingsUI.Draw;
            modEntry.OnSaveGUI = e => Settings.Save(e);
            return true;
        }

        static bool OnToggle(UnityModManager.ModEntry modEntry, bool value)
        {
            if (value)
            {
                // 입력 막기 패치는 편집 창을 처음 열 때 (게임 켤 때 안 멈추게)
                if (host == null)
                {
                    host = new GameObject("ADOFAIKeyViewer");
                    UnityEngine.Object.DontDestroyOnLoad(host);
                    var ov = host.AddComponent<Overlay>();
                    ov.Init(Settings);
                    host.AddComponent<LoadingScreen>();
                    host.AddComponent<UpdatePrompt>();
                    PreJit.Start();
                }
            }
            else
            {
                EditorWindow.SaveNow();
                InputBlock.Uninstall();
                if (host != null)
                {
                    UnityEngine.Object.Destroy(host);
                    host = null;
                }
                Ui.Release();
            }
            return true;
        }

        public static void SaveSettings()
        {
            if (Mod != null && Settings != null) Settings.Save(Mod);
        }

        public static void Log(string msg)
        {
            if (Mod != null) Mod.Logger.Log(msg);
        }
    }
}
