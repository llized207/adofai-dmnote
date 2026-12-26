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
    /// <summary>게임 화면 위에 키뷰어를 그리는 컴포넌트. 프리셋 불러오기도 여기서 관리해요.</summary>
    public sealed class Overlay : MonoBehaviour
    {
        void Awake() { useGUILayout = false; } // GUILayout을 안 써요: 매 프레임 Layout 이벤트 생략

        public static Overlay Instance;

        enum Stage { Idle, Parsing, Decoding, Baking, Uploading }

        Settings settings;
        InputHook input;

        // 불러오기 상태
        Stage stage = Stage.Idle;
        int generation;

        /// <summary>작업 하나의 결과. 이전 작업 스레드가 늦게 끝나도 새 작업 결과를 건드리지 못해요.</summary>
        sealed class Job
        {
            public volatile bool Done;
            public Preset Preset;
            public Scene Scene;
            public Exception Error;
        }
        Job job;
        string loadPath;
        Preset loadedPreset;          // 지금 쓰는 프리셋 (다시 굽기용)
        string loadedPath;
        UnityGfx loadedGfx;
        Preset workPreset;
        UnityGfx workGfx;
        Scene workScene;
        string workTab;
        float workScale;

        Scene scene;
        float lastScreenH;
        BakeCache bakeCache = new BakeCache();

        // 최근에 본 탭의 텍스처는 남겨 둬서 돌아오면 바로 떠요 (개수·용량 제한)
        sealed class Recent { public string Tag; public HashSet<string> Keys; }
        readonly List<Recent> recents = new List<Recent>();
        string sceneTag;
        const int MaxRecents = 5;
        const long MaxRecentBytes = 256L * 1024 * 1024;

        static long TexBytes(object o) { var h = o as TexHandle; return h != null ? h.W * (long)h.H * 4 : 0; }

        /// <summary>장면을 바꿔 끼울 때: 지금 것 + 최근 것만 남기고 텍스처를 지워요.</summary>
        void KeepTextures(HashSet<string> oldKeys, string oldTag)
        {
            string tag = loadedPath + "|" + scene.Layout.TabId;
            recents.RemoveAll(x => x.Tag == tag);
            if (oldKeys != null && oldTag != null && oldTag != tag)
            {
                recents.RemoveAll(x => x.Tag == oldTag);
                recents.Insert(0, new Recent { Tag = oldTag, Keys = oldKeys });
            }
            sceneTag = tag;
            var keep = new HashSet<string>(scene.UsedKeys);
            if (scene2 != null) keep.UnionWith(scene2.UsedKeys);
            long left = MaxRecentBytes;
            for (int i = 0; i < recents.Count; i++)
            {
                long n = i < MaxRecents ? bakeCache.Sum(recents[i].Keys, TexBytes) : long.MaxValue;
                if (n > left) { recents.RemoveRange(i, recents.Count - i); break; }
                left -= n;
                keep.UnionWith(recents[i].Keys);
            }
            bakeCache.Prune(keep, loadedGfx);
        }

        // ── 편집 화면용 ──
        public Scene CurrentScene { get { return scene; } }
        public int SceneVersion { get; private set; }
        public string LoadedPath { get { return loadedPath; } }
        public bool HasUnsavedEdits;
        /// <summary>편집 화면이 키 입력을 받아 갈 때 (키 매핑). null이 아니면 입력 이벤트를 먼저 넘겨요.</summary>
        public Action<InputEvent> InputCapture;

        public string StatusText { get; private set; }
        public void SetStatus(string s) { StatusText = s; }
        public readonly List<string> Warnings = new List<string>();
        public Preset CurrentPreset { get { return loadedPreset; } }
        public string CurrentTab { get { return scene != null ? scene.Layout.TabId : null; } }
        public void RetryMacInput() { if (input != null) input.RetryMac(); }
        public string InputStatus { get { return input != null ? input.Status : "-"; } }
        public bool IsBusy { get { return stage != Stage.Idle; } }

        public void Init(Settings s)
        {
            settings = s;
            Instance = this;
            input = new InputHook();
            input.Start();
            if (GetComponent<SoundPlayer>() == null) gameObject.AddComponent<SoundPlayer>();
            StatusText = "프리셋을 골라 주세요";
            ReloadFromSettings();
        }

        public float PixelScale
        {
            get { return Mathf.Max(0.1f, settings.Size * Screen.height / 1080f); }
        }

        public static string ResolvePath(string presetFile)
        {
            return Path.Combine(Main.PresetDir, presetFile); // 전체 경로면 그대로
        }

        /// <summary>설정의 프리셋을 불러와요. force면 같은 파일이어도 다시 읽어요.</summary>
        public void ReloadFromSettings(bool force = false)
        {
            if (string.IsNullOrEmpty(settings.PresetFile)) { StatusText = "프리셋을 골라 주세요"; return; }
            string path = ResolvePath(settings.PresetFile);
            if (!File.Exists(path)) { StatusText = Loc.F("파일이 없어요: {0}", settings.PresetFile); return; }
            if (!force && path == loadedPath && loadedPreset != null) StartBake(loadedPreset, loadedGfx, settings.TabId);
            else StartParse(path);
        }

        public const string DefaultPresetName = "기본 프리셋.json";

        /// <summary>
        /// 편집 창 열기: 아직 프리셋이 없거나 파일이 사라졌으면 Presets 폴더에 기본 4키 프리셋을 만들어 열어요.
        /// (다른 프리셋은 편집 창 [불러오기]로 바꿔요)
        /// </summary>
        public void RequestEditor()
        {
            if (CurrentScene != null) { EditorWindow.Open(); return; }
            string path = string.IsNullOrEmpty(settings.PresetFile) ? null : ResolvePath(settings.PresetFile);
            if (path == null || !File.Exists(path))
            {
                try
                {
                    string def = Path.Combine(Main.PresetDir, DefaultPresetName);
                    if (!File.Exists(def)) File.WriteAllText(def, DefaultPresetJson, new System.Text.UTF8Encoding(false));
                    settings.PresetFile = DefaultPresetName;
                    settings.TabId = "";
                    Main.SaveSettings();
                }
                catch (Exception e) { Main.Log("기본 프리셋을 못 만들었어요: " + e.Message); return; }
            }
            openEditorWhenReady = true;
            if (stage == Stage.Idle) ReloadFromSettings();
        }

        const string DefaultPresetJson = "{\"version\":1,\"selectedKeyType\":\"4key\",\"keys\":{\"4key\":[\"D\",\"F\",\"J\",\"K\"]},\"keyPositions\":{\"4key\":[" +
            "{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":70,\"dy\":0,\"width\":60,\"height\":60}," +
            "{\"dx\":140,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":210,\"dy\":0,\"width\":60,\"height\":60}]}}";

        /// <summary>파일을 고르면 바로 적용.</summary>
        public void SelectPreset(string presetFile)
        {
            // 불러오는 화면 (취소하면 이 값으로 돌아가요)
            if (!LoadingUi) { prevPresetFile = settings.PresetFile; prevTab = settings.TabId; }
            LoadingUi = true;
            loadingHold = false;
            LoadingTab = false;
            LoadingCancelable = true;
            LoadingName = Path.GetFileName(presetFile);
            swapped = false;
            InputBlock.SetLoading(true);
            settings.PresetFile = presetFile;
            settings.TabId = "";
            Main.SaveSettings();
            ReloadFromSettings(true);
            if (stage == Stage.Idle) EndLoadingUi(); // 파일이 없을 때 등
        }

        // 불러온 파일이 바뀌면(다시 내보내기 등) 자동으로 다시 읽기
        DateTime loadedMtime, pendingMtime;
        double nextWatch;

        volatile bool watchBusy;
        string watchPath; DateTime watchMtime; volatile bool watchChanged;

        /// <summary>프리셋 파일이 바뀌었는지 1초마다 (파일 확인은 다른 스레드에서: OneDrive 같은 곳은 느릴 수 있어요).</summary>
        void WatchFile()
        {
            if (watchChanged)
            {
                watchChanged = false;
                if (stage == Stage.Idle && watchPath == loadedPath && !HasUnsavedEdits && watchMtime != loadedMtime)
                {
                    Main.Log("Preset file changed, reloading: " + loadedPath);
                    StartParse(loadedPath);
                }
            }
            if (saving != null || stage != Stage.Idle || loadedPath == null || InputHook.Now < nextWatch || HasUnsavedEdits || watchBusy) return;
            nextWatch = InputHook.Now + (GameState.IsPlaying() ? 3.0 : 1.0);
            string path = loadedPath; DateTime known = loadedMtime;
            watchBusy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (File.Exists(path))
                    {
                        var m = File.GetLastWriteTimeUtc(path);
                        if (m != known) { watchPath = path; watchMtime = m; watchChanged = true; }
                    }
                }
                catch (Exception) { }
                finally { watchBusy = false; }
            });
        }

        // ── 누른 횟수 저장 (탭 id → 키 이름 → 횟수). counters.json, .tmp에 쓰고 옮겨요 ──
        Dictionary<string, object> counterStore;
        double lastCounterSave, nextCounterSave;
        bool openEditorWhenReady; // F9를 눌렀는데 아직 불러오기 전이면 다 불러온 뒤 열기

        string CounterPath { get { return Path.Combine(Main.Mod.Path, "counters.json"); } }

        void LoadCounterStore()
        {
            if (counterStore != null) return;
            counterStore = new Dictionary<string, object>();
            try
            {
                if (File.Exists(CounterPath))
                {
                    var d = Json.Parse(File.ReadAllText(CounterPath)) as Dictionary<string, object>;
                    if (d != null) counterStore = d;
                }
            }
            catch (Exception e) { Main.Log("counters.json 읽기 실패: " + e.Message); }
        }

        void PushCountsToScene(Scene sc)
        {
            LoadCounterStore();
            var counts = new Dictionary<string, int>();
            var tab = J.Obj(counterStore, sc.Layout.TabId);
            if (tab != null) foreach (var kv in tab) if (kv.Value is double) counts[kv.Key] = (int)(double)kv.Value;
            sc.Stats.LoadCounts(counts);
        }

        static readonly object counterFileGate = new object();

        void SaveCounts(bool force)
        {
            bool d1 = scene != null && (scene.Stats.Dirty || force), d2 = scene2 != null && (scene2.Stats.Dirty || force);
            if (!d1 && !d2) return;
            LoadCounterStore();
            foreach (var sc in new[] { d1 ? scene : null, d2 ? scene2 : null })
            {
                if (sc == null) continue;
                var tab = new Dictionary<string, object>();
                foreach (var kv in sc.Stats.KeyCounts) tab[kv.Key] = (double)kv.Value;
                counterStore[sc.Layout.TabId] = tab;
                sc.Stats.Dirty = false;
            }
            string text = Json.Write(counterStore), path = CounterPath;
            // 파일 쓰기는 따로 (게임 화면이 잠깐 멈추지 않게)
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (counterFileGate)
                {
                    try
                    {
                        string tmp = path + ".tmp";
                        File.WriteAllText(tmp, text);
                        if (File.Exists(path)) File.Delete(path);
                        File.Move(tmp, path);
                    }
                    catch (Exception e) { Main.Log("counters.json 저장 실패: " + e.Message); }
                }
            });
        }

        /// <summary>지금 프리셋을 내려놓아요 (파일을 지웠을 때).</summary>
        public void Unload(string status)
        {
            ++generation;
            AbandonWork();
            stage = Stage.Idle;
            if (scene != null) { SaveCounts(false); scene.Dispose(); scene = null; }
            DropSecond();
            recents.Clear(); sceneTag = null;
            if (loadedGfx != null) bakeCache.Clear(loadedGfx);
            loadedPreset = null; loadedGfx = null; loadedPath = null;
            HasUnsavedEdits = false;
            StatusText = status;
        }

        public void ResetCounts()
        {
            if (scene == null) return;
            scene.Stats.ResetAll();
            SaveCounts(true);
        }

        /// <summary>편집 화면: 값을 바꾼 뒤 다시 굽기 (짧게 모아서).</summary>
        public void EditRebake(double delay = 0.08)
        {
            if (loadedPreset != null) { loadedPreset.RefreshTabs(); loadedPreset.RefreshBackground(); }
            rebakeAt = InputHook.Now + delay;
            editShift = true;
        }

        float detail, detailWant; double detailAt = -1;

        /// <summary>편집 창에서 보는 배율. 게임 화면보다 크게 확대하면 이미지만 원본 화질로 다시 구워요 (0 = 편집 창을 닫음).</summary>
        public void ViewScale(float z)
        {
            float ps = PixelScale, cur = scene != null ? scene.Detail : ps, w = ps;
            if (z <= 0)
            {
                detail = 0; detailAt = -1;
                if (cur > ps * 1.01f || EditBusy) rebakeAt = InputHook.Now; // 게임 화면 크기에 딱 맞춘 것으로
                return;
            }
            if (z > ps * 1.05f) while (w < z && w < ps * 16) w *= 1.5f;
            if (w <= cur * 1.01f && w > cur * 0.3f) { detailAt = -1; return; } // 지금 것으로 충분해요
            if (w != detailWant || detailAt < 0) { detailWant = w; detailAt = InputHook.Now + 0.3; }
            if (InputHook.Now < detailAt || EditBusy) return;
            detailAt = -1; detail = w;
            rebakeAt = InputHook.Now;
        }

        /// <summary>굽는 중이거나 곧 구울 참인지 (끄는 슬라이더가 이 틈을 피해서 값을 넣어요).</summary>
        public bool EditBusy { get { return stage != Stage.Idle || rebakeAt > 0; } }

        /// <summary>예약된 굽기를 바로 (끄는 동안 화면이 따라오게).</summary>
        public void HurryRebake() { if (rebakeAt > 0) rebakeAt = InputHook.Now; }

        /// <summary>편집: 이미지 파일을 프리셋 안에 넣고 참조 문자열(dmnote-local-image://id)을 돌려줘요.</summary>
        public string AddImage(byte[] data, string ext, bool painted = false)
        {
            var p = loadedPreset;
            if (p == null || data == null) return null;
            string id = painted ? Preset.PaintIdPrefix + Guid.NewGuid().ToString("N") : "image-" + DateTime.UtcNow.Ticks.ToString("x");
            var list = J.Arr(p.Root, "embeddedLocalImages");
            if (list == null) { list = new List<object>(); p.Root["embeddedLocalImages"] = list; }
            list.Add(new Dictionary<string, object> { { "imageId", id }, { "extension", ext }, { "dataBase64", data } });
            var res = new EmbeddedResource { Id = id, Extension = ext, Data = data };
            p.Images[id] = res;
            if (loadedGfx != null) { try { loadedGfx.DecodeOnMainThread(res); } catch (Exception) { } }
            return Preset.ImagePrefix + id;
        }

        /// <summary>편집: 소리 파일을 프리셋 안에 넣고 참조 문자열(dmnote-local-sound://id)을 돌려줘요.</summary>
        public string AddSound(byte[] data, string ext, string baseName)
        {
            var p = loadedPreset;
            if (p == null || data == null) return null;
            var sb = new System.Text.StringBuilder();
            foreach (char c in baseName ?? "sound") sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ' ? c : '_');
            string id = sb.ToString().Trim() + "~" + DateTime.UtcNow.Ticks.ToString("x");
            var list = J.Arr(p.Root, "embeddedLocalSounds");
            if (list == null) { list = new List<object>(); p.Root["embeddedLocalSounds"] = list; }
            list.Add(new Dictionary<string, object> { { "soundId", id }, { "extension", ext }, { "dataBase64", data } });
            p.Sounds[id] = new EmbeddedResource { Id = id, Extension = ext, Data = data };
            return Preset.SoundPrefix + id;
        }

        /// <summary>편집: 다른 프리셋에서 가져온 이미지·소리를 등록하고 이미지는 미리 디코드.</summary>
        public void RegisterEmbedded()
        {
            var p = loadedPreset;
            if (p == null) return;
            var before = new HashSet<string>(p.Images.Keys);
            p.RefreshEmbedded();
            if (loadedGfx != null)
                foreach (var kv in p.Images)
                    if (!before.Contains(kv.Key)) { try { loadedGfx.DecodeOnMainThread(kv.Value); } catch (Exception) { } }
        }

        /// <summary>키 하나의 누른 횟수 (지금 탭).</summary>
        public int KeyCount(string name) { return scene != null ? scene.Stats.CountOf(name) : 0; }

        /// <summary>키들의 누른 횟수를 직접 정해요 (편집 화면). 바로 저장돼요.</summary>
        public void SetKeyCounts(List<string> names, int n)
        {
            if (scene == null) return;
            foreach (var name in names) scene.Stats.SetCount(name, n);
            SaveCounts(true);
        }

        /// <summary>키 하나의 누른 횟수 지우기 (편집 화면 오른쪽 클릭).</summary>
        public void ResetKeyCount(string name)
        {
            if (scene == null || string.IsNullOrEmpty(name)) return;
            int n;
            if (scene.Stats.KeyCounts.TryGetValue(name, out n))
            {
                scene.Stats.KeyCounts.Remove(name);
                scene.Stats.Total -= n;
                scene.Stats.Dirty = true;
                SaveCounts(true);
            }
        }

        string backupMade; // 이번에 .bak을 남긴 파일
        /// <summary>방금 저장이 .json을 새 형식(.adkv)으로 바꿨으면 그 새 파일 이름 (편집 창 알림용).</summary>
        public string ConvertedTo;

        /// <summary>편집한 프리셋을 원래 파일에 저장. 처음 한 번은 .bak 백업.</summary>
        /// <summary>프리셋에서 탭 하나를 지우고 파일에 저장해요 (.bak 백업).</summary>
        public bool DeleteTab(string id, out string error)
        {
            error = null;
            var p = loadedPreset;
            if (p == null) { error = "불러온 프리셋이 없어요"; return false; }
            if (HasUnsavedEdits) { error = "편집 창에서 저장하지 않은 변경이 있어요. 먼저 저장해 주세요"; return false; }
            var root = p.Root;
            foreach (var m in new[] { "keys", "keyPositions", "statPositions", "spritePositions", "camPositions", "graphPositions", "knobPositions", "cursorPositions", "elementTree", "layerGroups", "tabNoteOverrides", "tabCssOverrides" })
            {
                var map = J.Obj(root, m);
                if (map != null) map.Remove(id);
            }
            var custom = J.Arr(root, "customTabs");
            if (custom != null) custom.RemoveAll(t => J.Str(t, "id") == id);
            var order = J.Arr(root, "tabOrder");
            if (order != null) order.RemoveAll(o => (o as string) == id);
            p.RefreshTabs();
            string next = p.Tabs.Count > 0 ? p.Tabs[0].Id : null;
            if (J.Str(root, "selectedKeyType") == id && next != null) root["selectedKeyType"] = next;
            if (!SavePreset(out error)) return false;
            if (CurrentTab == id || settings.TabId == id)
            {
                settings.TabId = next ?? "";
                Main.SaveSettings();
                Rebake();
            }
            return true;
        }

        public bool SavePreset(out string error)
        {
            error = null;
            FinishSave(true);
            if (loadedPreset == null || loadedPath == null) { error = "불러온 프리셋이 없어요"; return false; }
            string got = null;
            StartSave(e => got = e, false);
            error = got;
            return got == null;
        }

        // ── 저장: 담는 것만 지금, 디스크에 쓰는 건 다른 스레드에서 (큰 프리셋도 화면이 안 멈추게) ──
        sealed class SaveJob { public string From, Target, Tmp; public bool Convert; public PresetFile.Packed Pack; public Thread Th; public volatile string Err; public volatile bool Ready; public Action<string> Done; }
        SaveJob saving;

        /// <summary>뒤에서 저장해요. 끝나면 done(잘못된 점, 잘 됐으면 null).</summary>
        public void SavePresetLater(Action<string> done)
        {
            FinishSave(true);
            if (loadedPreset == null || loadedPath == null) { done("불러온 프리셋이 없어요"); return; }
            StartSave(done, true);
        }

        void StartSave(Action<string> done, bool later)
        {
            var job = new SaveJob { Done = done };
            try
            {
                // DM Note .json이면 옆에 이 모드 형식(.adkv)으로 새로 저장하고 그걸 써요 (.json은 그대로 둬요)
                ConvertedTo = null;
                bool convert = !PresetFile.IsNative(loadedPath);
                string target = convert ? FreeName(Path.ChangeExtension(loadedPath, null)) : loadedPath;
                string tmp = target + ".tmp";
                Preset.MarkCurrent(loadedPreset.Root, CurrentTab);
                CursorTree.Export(loadedPreset.Root); // 커서 트래커는 DM Note 트리에도 써요
                EmbedLooseVideos();
                job.Pack = PresetFile.Pack(loadedPreset.Root); // 이다음에 고친 건 다음 저장 몫
                job.From = loadedPath; job.Target = target; job.Tmp = tmp; job.Convert = convert;
                HasUnsavedEdits = false;
            }
            catch (Exception e) { done(e.Message); return; }
            saving = job;
            if (!later) { WriteJob(job); FinishSave(true); return; }
            job.Th = new Thread(() => WriteJob(job)) { IsBackground = false, Name = "DMNoteKeyViewer.Save" };
            job.Th.Start();
        }

        static void WriteJob(SaveJob job)
        {
            try { job.Pack.WriteTo(job.Tmp); } catch (Exception e) { job.Err = e.Message; }
            job.Pack = null; job.Ready = true;
        }

        /// <summary>다 썼으면 제자리로 옮기고 알려요. wait: 다 쓸 때까지 기다려요 (다른 파일을 열거나 게임을 끄기 전).</summary>
        void FinishSave(bool wait)
        {
            var job = saving;
            if (job == null || !job.Ready && !wait) return;
            if (job.Th != null) job.Th.Join();
            saving = null;
            string err = job.Err;
            if (err == null)
                try
                {
                    SwapIn(job.Tmp, job.Target, backupMade != job.Target);
                    backupMade = job.Target;
                    if (loadedPath == job.From)
                    {
                        if (job.Convert) SwitchTo(job.Target);
                        loadedMtime = File.GetLastWriteTimeUtc(loadedPath); // 내 저장으로 다시 읽지 않게
                    }
                    if (placeBase.Count > 0) { placeBase.Clear(); Main.SaveSettings(); } // 맞춰 둔 화면 자리도 같이 저장
                    Main.Log("Saved preset: " + job.Target);
                }
                catch (Exception e) { err = e.Message; }
            if (err != null) HasUnsavedEdits = true;
            job.Done(err);
        }

        /// <summary>아직 없는 이름 (있으면 " (2)", " (3)"… 을 붙여요. 예전에 바꿔 둔 파일을 덮지 않게).</summary>
        static string FreeName(string stem)
        {
            string p = stem + PresetFile.Ext;
            for (int i = 2; File.Exists(p); i++) p = stem + " (" + i + ")" + PresetFile.Ext;
            return p;
        }

        /// <summary>다 쓴 임시 파일을 제자리로. backup이면 예전 파일은 .bak으로 이름만 바꿔 남겨요 (복사가 없어서 빨라요).</summary>
        static void SwapIn(string tmp, string target, bool backup)
        {
            if (!File.Exists(target)) { File.Move(tmp, target); return; }
            string old = target + (backup ? ".bak" : ".old");
            if (File.Exists(old)) File.Delete(old);
            File.Move(target, old);
            try { File.Move(tmp, target); }
            catch (Exception) { File.Move(old, target); throw; } // 못 옮겼으면 예전 파일을 되돌려요
            if (!backup) try { File.Delete(old); } catch (Exception) { }
        }

        /// <summary>지금 프리셋이 이제 이 파일이에요 (.json → .adkv). 키뷰어마다 저장한 위치·크기도 옮겨요.</summary>
        void SwitchTo(string target)
        {
            string from = settings.PresetFile, name = Path.GetFileName(target);
            string dir = Path.GetDirectoryName(from ?? "");
            settings.PresetFile = string.IsNullOrEmpty(dir) ? name : target; // Presets 폴더 안이면 이름만
            Main.CopyPlacements(from, settings.PresetFile);
            string oldTag = loadedPath + "|", newTag = target + "|";
            if (sceneTag != null && sceneTag.StartsWith(oldTag, StringComparison.Ordinal)) sceneTag = newTag + sceneTag.Substring(oldTag.Length);
            loadedPath = target;
            ConvertedTo = name;
            Main.SaveSettings();
        }

        public const int MaxVideoMB = 100;

        /// <summary>영상 파일을 프리셋 안에 넣어요. 너무 크거나 못 읽으면 null (파일 위치로만 써요).</summary>
        public string EmbedVideo(string path)
        {
            if (loadedPreset == null) return null;
            try
            {
                if (new FileInfo(path).Length > MaxVideoMB * 1024L * 1024L) return null;
                return loadedPreset.AddVideo(File.ReadAllBytes(path), Path.GetExtension(path).TrimStart('.').ToLowerInvariant());
            }
            catch (Exception e) { Main.Log("영상을 프리셋에 넣지 못했어요: " + e.Message); return null; }
        }

        /// <summary>파일 위치로만 저장돼 있던 영상(2.2.0)도 저장할 때 프리셋 안에 넣어요.</summary>
        void EmbedLooseVideos()
        {
            var cams = J.Obj(loadedPreset.Root, "camPositions");
            if (cams == null) return;
            foreach (var v in cams.Values)
            {
                var l = v as List<object>;
                if (l == null) continue;
                foreach (var o in l)
                {
                    string p = J.Str(o, "videoPath");
                    if (!CamRef.IsVideo(o) || string.IsNullOrEmpty(p) || p.StartsWith(Preset.VideoPrefix, StringComparison.Ordinal)) continue;
                    string file = VideoManager.Find(p), r = file != null ? EmbedVideo(file) : null;
                    if (r == null) continue;
                    var d = (Dictionary<string, object>)o;
                    d["videoName"] = Path.GetFileName(file);
                    d["videoPath"] = r;
                }
            }
        }

        /// <summary>파일에서 다시 읽기 (편집 취소).</summary>
        public void RevertPreset()
        {
            RestorePlacement();
            HasUnsavedEdits = false;
            if (loadedPath != null) StartParse(loadedPath);
        }

        public void SwitchTab(string tabId, bool canCancel = true)
        {
            if (!LoadingUi) { prevPresetFile = settings.PresetFile; prevTab = settings.TabId; swapped = false; }
            string name = null;
            var custom = loadedPreset != null ? J.Arr(loadedPreset.Root, "customTabs") : null;
            if (custom != null) foreach (var t in custom) if (J.Str(t, "id") == tabId) name = J.Str(t, "name");
            LoadingUi = true;
            loadingHold = false;
            LoadingTab = true;
            LoadingCancelable = canCancel;
            LoadingSince = Time.unscaledTime;
            LoadingName = string.IsNullOrEmpty(name) ? tabId : name;
            InputBlock.SetLoading(true);
            rebakeAt = -1; // 바로 아래에서 구우니 예약된 굽기는 필요 없어요
            settings.TabId = tabId;
            Main.SaveSettings();
            Rebake();
            if (stage == Stage.Idle) EndLoadingUi();
        }

        double rebakeAt = -1;

        /// <summary>슬라이더를 움직이는 동안 계속 굽지 않게, 멈춘 뒤 0.4초 후 다시 구워요.</summary>
        public void RequestRebake() { rebakeAt = InputHook.Now + 0.4; }

        /// <summary>크기나 탭만 바뀌었을 때: 이미 읽은 프리셋으로 다시 구워요.</summary>
        public void Rebake()
        {
            workShift |= editShift; editShift = false;
            // 새 프리셋을 읽는 중이면 끝난 뒤 굽기에서 지금 설정을 그대로 써요
            if (stage == Stage.Parsing) return;
            if (loadedPreset != null) StartBake(loadedPreset, loadedGfx, settings.TabId);
        }

        void AbandonWork()
        {
            if (workScene != null) { workScene.Dispose(); workScene = null; }
            if (job != null && stage == Stage.Baking)
            {
                // 아직 굽는 중인 스레드: 끝나면 그 결과를 버리게 표시
                var old = job;
                abandoned.Add(old);
            }
        }

        readonly List<Job> abandoned = new List<Job>();

        void CleanupAbandoned()
        {
            for (int i = abandoned.Count - 1; i >= 0; i--)
            {
                var j = abandoned[i];
                if (!j.Done) continue;
                if (j.Scene != null) j.Scene.Dispose();
                abandoned.RemoveAt(i);
            }
        }

        void StartParse(string path)
        {
            FinishSave(true); // 저장하던 게 있으면 그것부터
            AbandonWork();
            ++generation;
            stage = Stage.Parsing;
            loadPath = path;
            try { pendingMtime = File.GetLastWriteTimeUtc(path); } catch (Exception) { }
            StatusText = "프리셋 읽는 중…";
            var j = job = new Job();
            new Thread(() =>
            {
                try { j.Preset = Preset.FromRoot(PresetFile.Read(path)); }
                catch (Exception e) { j.Error = e; }
                j.Done = true;
            }) { IsBackground = true }.Start();
        }

        void StartBake(Preset preset, UnityGfx gfx, string tab)
        {
            AbandonWork();
            ++generation;
            stage = Stage.Baking;
            StatusText = "키뷰어 굽는 중…";
            workGfx = gfx;
            workPreset = preset;
            workTab = tab;
            bool found = false;
            foreach (var t in preset.Tabs) if (t.Id == tab) found = true;
            if (!found && !(EditorWindow.IsOpen && !string.IsNullOrEmpty(tab))) workTab = preset.DefaultTabId();
            if (workTab == null)
            {
                Fail(Loc.T("고를 수 있는 탭이 없어요 (보이는 키가 있는 탭이 없음)"));
                return;
            }
            Main.LoadPlacement(settings.PresetFile, workTab); // 키뷰어마다 위치·크기
            workScale = PixelScale;
            // 치는 중이면 게임이 안 버벅이게 코어를 조금만 써요
            int cores = Math.Max(1, Math.Min(8, SystemInfo.processorCount - 1));
            Work.Threads = GameState.IsPlaying() ? Math.Max(1, cores / 4) : cores;
            if (sceneTag != null && sceneTag != loadedPath + "|" + workTab) gfx.NextEpoch();
            bool notes = settings.ShowNotes, bg = settings.ShowBackground;
            // 이 탭이 쓰는 JPG는 굽기 전에 비동기로 풀어요 (PNG·GIF·WebP는 굽는 스레드에서)
            var jpgs = new List<EmbeddedResource>();
            foreach (var id in UsedImageIds(preset, workTab))
            {
                EmbeddedResource r;
                if (preset.Images.TryGetValue(id, out r) && gfx.NeedsMainThread(r.Data)) jpgs.Add(r);
            }
            if (jpgs.Count > 0)
            {
                stage = Stage.Decoding;
                StatusText = "이미지 읽는 중…";
                StartCoroutine(JpgThenBake(jpgs, gfx, generation, preset, notes, bg));
                return;
            }
            LaunchBake(preset, gfx, notes, bg);
        }

        /// <summary>탭에서 쓰는 이미지 id (dmnote-local-image://…).</summary>
        static HashSet<string> UsedImageIds(Preset preset, string tab)
        {
            var ids = new HashSet<string>();
            foreach (var m in new[] { "keyPositions", "statPositions", "spritePositions", "camPositions", "graphPositions", "knobPositions" })
                AddImageIds(J.Arr(J.Obj(preset.Root, m), tab), ids);
            return ids;
        }

        static void AddImageIds(object v, HashSet<string> ids)
        {
            var s = v as string;
            if (s != null) { if (s.StartsWith(Preset.ImagePrefix, StringComparison.Ordinal)) ids.Add(s.Substring(Preset.ImagePrefix.Length)); return; }
            var d = v as Dictionary<string, object>;
            if (d != null) { foreach (var e in d.Values) AddImageIds(e, ids); return; }
            var l = v as List<object>;
            if (l != null) for (int i = 0; i < l.Count; i++) AddImageIds(l[i], ids);
        }

        System.Collections.IEnumerator JpgThenBake(List<EmbeddedResource> list, UnityGfx gfx, int gen, Preset preset, bool notes, bool bg)
        {
            string dir = Path.Combine(Main.Mod.Path, "ImageCache");
            foreach (var r in list)
            {
                if (gen != generation) yield break;
                string path = null;
                try
                {
                    Directory.CreateDirectory(dir);
                    var sb = new System.Text.StringBuilder();
                    foreach (char c in r.Id) sb.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
                    path = Path.Combine(dir, sb + "_" + r.Data.Length + ".jpg");
                    if (!File.Exists(path)) File.WriteAllBytes(path, r.Data);
                }
                catch (Exception) { path = null; }
                bool ok = false;
                if (path != null)
                {
                    var req = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(Plat.FileUrl(path), false);
                    yield return req.SendWebRequest();
                    try
                    {
                        if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                        {
                            var tex = UnityEngine.Networking.DownloadHandlerTexture.GetContent(req);
                            if (tex != null)
                            {
                                gfx.AddRaw(r.Data, tex.GetPixels32(), tex.width, tex.height);
                                Destroy(tex);
                                ok = true;
                            }
                        }
                    }
                    catch (Exception) { }
                    req.Dispose();
                }
                if (gen != generation) yield break;
                if (!ok) { try { gfx.DecodeOnMainThread(r); } catch (Exception) { } }
                yield return null; // 한 프레임에 하나씩
            }
            if (gen != generation) yield break;
            LaunchBake(preset, gfx, notes, bg);
        }

        void LaunchBake(Preset preset, UnityGfx gfx, bool notes, bool bg)
        {
            stage = Stage.Baking;
            StatusText = "키뷰어 굽는 중…";
            string useTab = workTab;
            float useScale = workScale, useDetail = EditorWindow.IsOpen ? detail : 0;
            var cache = bakeCache;
            var j = job = new Job();
            new Thread(() =>
            {
                try { j.Scene = new Scene(preset, useTab, useScale, gfx, cache, useDetail) { NotesEnabled = notes, BackgroundEnabled = bg }; }
                catch (Exception e) { j.Error = e; }
                j.Done = true;
            }) { IsBackground = true }.Start();
        }

        void Update()
        {
            long pt = Perf.Now();
            try { UpdateInner(); } finally { Perf.Add(pt); }
        }

        void UpdateInner()
        {
            // 화면 높이가 바뀌면 다시 굽기
            if (scene != null && stage == Stage.Idle && Mathf.Abs(Screen.height - lastScreenH) > 0.5f && lastScreenH > 0)
                Rebake();
            lastScreenH = Screen.height;
            if (rebakeAt > 0 && InputHook.Now >= rebakeAt) { rebakeAt = -1; Rebake(); }

            FilePicker.Pump();
            FontLib.Pump();
            InputBlock.Tick();
            CamManager.Tick(EditorWindow.IsOpen);
            CamManager.TickVideos();
            CamManager.TickMonitors();
            CamManager.TickPuppets();
            // F9 = 편집 창 열기 (닫기는 편집 창이 받아요)
            if (!EditorWindow.IsOpen && !SettingsUI.CapturingKey && Time.frameCount - EditorWindow.ClosedFrame > 5 && Application.isFocused && Shortcuts.Down(Act.Editor))
            {
                RequestEditor();
            }
            if (loadingHold && stage == Stage.Idle && Time.unscaledTime - LoadingSince >= LoadingMin) EndLoadingUi();
            LoadingScreen.Sync(LoadingUi);
            UpdatePrompt.Sync(LoadingUi);
            string picked = FilePicker.TakeResult();
            if (picked != null)
            {
                try { settings.LastDir = Path.GetDirectoryName(picked); } catch (Exception) { }
                // Presets 폴더 안이면 파일 이름만 저장
                string inDir = Path.GetFullPath(Main.PresetDir).TrimEnd('\\', '/');
                string dir = Path.GetDirectoryName(Path.GetFullPath(picked)).TrimEnd('\\', '/');
                SelectPreset(string.Equals(dir, inDir, StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(picked) : picked);
            }
            PumpLoading();
            FinishSave(false);
            WatchFile();
            if (InputHook.Now >= nextCounterSave)
            {
                // 플레이 중엔 저장을 미뤄요 (끝나거나 쉬는 동안 저장, 그래도 1분마다는 저장)
                bool playing = GameState.IsPlaying();
                if (!playing || InputHook.Now - lastCounterSave > 60.0) { SaveCounts(false); lastCounterSave = InputHook.Now; }
                nextCounterSave = InputHook.Now + 5.0;
            }
            if (abandoned.Count > 0) CleanupAbandoned();

            bool typing = EditorWindow.Typing;
            if (scene != null) scene.HoldCounts = typing;
            if (scene2 != null) scene2.HoldCounts = typing;
            var events = input != null ? input.Drain() : null;
            if (events != null && InputCapture != null)
                foreach (var e in events) if (InputCapture != null) InputCapture(e);
            if (events != null && scene != null)
                foreach (var e in events) scene.Apply(e);
            if (events != null && scene2 != null)
                foreach (var e in events) scene2.Apply(e);
            if (scene != null) { scene.Pump(InputHook.Now); scene.Stats.Tick(InputHook.Now); } // 숨겨져 있어도 KPS 계산은 계속
            if (scene2 != null) { scene2.Pump(InputHook.Now); scene2.Stats.Tick(InputHook.Now); }
            PumpSecond();
            if (wasEditorOpen && !EditorWindow.IsOpen && stage == Stage.Idle)
            {
                StartSecond();
                if (job2 == null && loadedGfx != null) loadedGfx.DropDecoded();
            }
            wasEditorOpen = EditorWindow.IsOpen;
            // 숨기기 단축키
            if (!EditorWindow.IsOpen && !SettingsUI.CapturingKey && Application.isFocused && Shortcuts.Down(Act.Hide))
                HiddenByKey = !HiddenByKey;
            // 판정 색
            bool judge = scene != null && scene.HasJudge || scene2 != null && scene2.HasJudge;
            JudgeHook.Sync(judge);
            if (judge && (!ReferenceEquals(scene, judgeScene) || !ReferenceEquals(scene2, judgeScene2)))
            {
                judgeScene = scene; judgeScene2 = scene2;
                JudgeHook.SetLabels(TabLabels());
            }
            ApplyJudges();
            if ((scene != null && scene.HasCursors) || (scene2 != null && scene2.HasCursors))
            {
                float cdx, cdy, cu, cv;
                if (CursorInput.Read(out cdx, out cdy, out cu, out cv))
                {
                    if (scene != null) scene.Pointer(cdx, cdy, cu, cv, InputHook.Now);
                    if (scene2 != null) scene2.Pointer(cdx, cdy, cu, cv, InputHook.Now);
                }
            }
            if ((scene != null && scene.HasKnobs) || (scene2 != null && scene2.HasKnobs))
            {
                // 노브: 마우스 휠 (24칸 = 1바퀴, DM Note 가상 휠 축과 같게)
                var wd = Input.mouseScrollDelta;
                if (wd.y != 0) { if (scene != null) scene.Axis("WHEEL:VERTICAL", wd.y / 24.0, InputHook.Now); if (scene2 != null) scene2.Axis("WHEEL:VERTICAL", wd.y / 24.0, InputHook.Now); }
                if (wd.x != 0) { if (scene != null) scene.Axis("WHEEL:HORIZONTAL", wd.x / 24.0, InputHook.Now); if (scene2 != null) scene2.Axis("WHEEL:HORIZONTAL", wd.x / 24.0, InputHook.Now); }
            }
        }

        void PumpLoading()
        {
            switch (stage)
            {
                case Stage.Parsing:
                    if (!job.Done) return;
                    if (job.Error != null)
                    {
                        if (loadPath == loadedPath) loadedMtime = pendingMtime; // 깨진 파일을 1초마다 다시 읽지 않게
                        Fail(Loc.F("프리셋을 읽지 못했어요: {0}", job.Error.Message));
                        return;
                    }
                    workPreset = job.Preset;
                    workGfx = new UnityGfx();
                    if (LoadingUi && !swapped) { prevPreset = loadedPreset; prevGfx = loadedGfx; prevPath = loadedPath; prevMtime = loadedMtime; swapped = true; }
                    // 이미지는 이제 굽는 스레드에서 필요한 것만 풀어요 (JPG만 굽기 전에 비동기로)
                    loadedPreset = workPreset;
                    if (SoundPlayer.Instance != null) SoundPlayer.Instance.Clear();
                    FontLib.Invalidate();
                    loadedPath = loadPath;
                    loadedMtime = pendingMtime;
                    HasUnsavedEdits = false;
                    loadedGfx = workGfx;
                    StartBake(loadedPreset, loadedGfx, settings.TabId);
                    return;

                case Stage.Decoding:
                    return; // JpgThenBake 코루틴이 끝나면 굽기로

                case Stage.Baking:
                    if (!job.Done) return;
                    if (job.Error != null) { Fail(Loc.F("키뷰어를 만들지 못했어요: {0}", job.Error.Message)); return; }
                    workScene = job.Scene;
                    stage = Stage.Uploading;
                    StatusText = "텍스처 올리는 중…";
                    return;

                case Stage.Uploading:
                    if (workGfx.Flush(int.MaxValue, LoadingUi ? 30 : GameState.IsPlaying() ? 4 : 12) > 0) return;
                    SaveCounts(false);
                    if (workShift && scene != null) KeepOnScreen(scene, workScene);
                    workShift = false;
                    KeepAfterDrop(workScene, true);
                    CenterFresh(workScene);
                    var oldKeys = scene != null ? scene.UsedKeys : null;
                    if (scene != null) scene.Dispose();
                    PushCountsToScene(workScene);
                    scene = workScene;
                    workScene = null;
                    {
                        var pr = loadedPreset;
                        var snd = scene;
                        scene.KeyPressed += k => { if (SoundPlayer.Instance != null) SoundPlayer.Instance.OnKey(pr, k, snd.PressSerial); };
                    }
                    KeepTextures(oldKeys, sceneTag);
                    CamManager.Keep(scene.CamDevices);
                    CamManager.KeepVideos(scene.Videos);
                    CamManager.KeepPuppets(scene.Puppets);
                    SceneVersion++;
                    if (openEditorWhenReady) { openEditorWhenReady = false; EditorWindow.Open(); }
                    ApplyToggles();
                    if (settings.TabId != scene.Layout.TabId) { settings.TabId = scene.Layout.TabId; Main.SaveSettings(); }
                    StartSecond();
                    if (!EditorWindow.IsOpen && job2 == null) loadedGfx.DropDecoded();
                    Warnings.Clear();
                    Warnings.AddRange(scene.Warnings);
                    stage = Stage.Idle;
                    if (LoadingUi && LoadingTab && Time.unscaledTime - LoadingSince < LoadingMin) loadingHold = true;
                    else EndLoadingUi();
                    StatusText = Loc.F("불러옴: {0} · 키 {1}개", Path.GetFileName(loadedPath), scene.Layout.Keys.Count);
                    if (!EditorWindow.IsOpen) Main.Log("Loaded " + loadedPath + " tab=" + scene.Layout.TabId + " keys=" + scene.Layout.Keys.Count + " scale=" + scene.Scale);
                    return;
            }
        }

        // ── 불러오는 화면 ──
        public bool LoadingUi { get; private set; }
        public string LoadingName;
        /// <summary>같은 프리셋에서 다른 키뷰어(탭)로 넘어가는 중.</summary>
        public bool LoadingTab { get; private set; }
        public bool LoadingCancelable { get; private set; }
        float LoadingSince;
        const float LoadingMin = 0.35f; // 금방 끝나도 이만큼은 보여줘요 (한 프레임만 번쩍이지 않게)
        bool loadingHold;
        string prevPresetFile, prevTab;
        bool swapped;
        Preset prevPreset; UnityGfx prevGfx; string prevPath; DateTime prevMtime;

        /// <summary>0~1 대략의 진행률.</summary>
        public float LoadingProgress
        {
            get
            {
                switch (stage)
                {
                    case Stage.Parsing: return 0.1f;
                    case Stage.Decoding: return 0.4f;
                    case Stage.Baking: return 0.6f;
                    case Stage.Uploading:
                        {
                            int n = workGfx != null ? workGfx.PendingCount : 0;
                            if (uploadTotal < n) uploadTotal = n;
                            return 0.85f + 0.15f * (uploadTotal > 0 ? 1f - (float)n / uploadTotal : 1f);
                        }
                }
                return 1f;
            }
        }
        int uploadTotal;

        void EndLoadingUi()
        {
            if (!LoadingUi) return;
            LoadingUi = false;
            loadingHold = false;
            prevPreset = null; prevGfx = null;
            uploadTotal = 0;
            InputBlock.SetLoading(false);
        }

        /// <summary>불러오기 취소: 하던 일을 버리고 전 프리셋으로 돌아가요.</summary>
        public void CancelLoading()
        {
            if (!LoadingUi) return;
            ++generation;
            AbandonWork();
            stage = Stage.Idle;
            if (swapped && prevPreset != null)
            {
                loadedPreset = prevPreset; loadedGfx = prevGfx; loadedPath = prevPath; loadedMtime = prevMtime;
                FontLib.Invalidate();
                if (SoundPlayer.Instance != null) SoundPlayer.Instance.Clear();
            }
            settings.PresetFile = prevPresetFile;
            settings.TabId = prevTab;
            Main.SaveSettings();
            StatusText = "불러오기를 취소했어요";
            EndLoadingUi();
            if (LoadingTab) EditRebake(0); // 넘어가기 직전에 고친 게 있으면 그것까지 (안 바뀐 건 캐시라 금방)
        }

        /// <summary>다른 프리셋을 불러오다 실패한 이유 (편집 창 알림용).</summary>
        public string LoadError;

        void Fail(string msg)
        {
            // 고른 파일을 못 열면 전 프리셋으로 돌아가요 (안 그러면 다음에 게임을 켤 때 그 파일을 열려다 키뷰어가 안 나와요)
            if (LoadingUi && !LoadingTab)
            {
                LoadError = msg;
                CancelLoading();
            }
            EndLoadingUi();
            stage = Stage.Idle;
            StatusText = msg;
            Main.Log(msg);
        }

        public float PresetNoteSpeed { get { return loadedPreset != null ? loadedPreset.Notes.Speed : 400f; } }

        public void ApplyToggles()
        {
            foreach (var sc in new[] { scene, scene2 })
            {
                if (sc == null) continue;
                sc.NotesEnabled = settings.ShowNotes;
                sc.BackgroundEnabled = settings.ShowBackground;
                sc.NoteSpeedOverride = settings.SpeedOverride ? settings.NoteSpeed : 0f;
                sc.KeyCountersEnabled = settings.KeyCounters;
            }
        }

        // ── 같이 보기 (두 번째 탭: 손·발 등) ──
        Scene scene2;
        Job job2;
        bool wasEditorOpen;
        int gen2;
        /// <summary>숨기기 단축키로 숨겼는지 (게임 다시 켜면 보여요).</summary>
        public static bool HiddenByKey;

        public string SecondTabShown { get { return scene2 != null ? scene2.Layout.TabId : null; } }

        void DropSecond()
        {
            gen2++;
            job2 = null;
            if (scene2 != null) { scene2.Dispose(); scene2 = null; }
        }

        /// <summary>두 번째 탭을 굽기 시작해요 (메인 탭이 다 된 뒤).</summary>
        public void StartSecond()
        {
            string t2 = settings.SecondTab;
            var preset = loadedPreset;
            if (scene != null && scene2 != null) SaveCounts(false);
            DropSecond();
            if (EditorWindow.IsOpen) return; // 편집 중엔 안 보여요 (닫으면 다시 구워요)
            if (string.IsNullOrEmpty(t2) || preset == null || scene == null || t2 == scene.Layout.TabId) return;
            bool found = false;
            foreach (var t in preset.Tabs) if (t.Id == t2) found = true;
            if (!found) return;
            var pl = Main.GetPlacement(settings.PresetFile, t2);
            float sc2 = Mathf.Max(0.1f, pl.Size * Screen.height / 1080f);
            var gfx = loadedGfx; var cache = bakeCache;
            bool notes = settings.ShowNotes, bg = settings.ShowBackground;
            var j = job2 = new Job();
            new Thread(() =>
            {
                try { j.Scene = new Scene(preset, t2, sc2, gfx, cache) { NotesEnabled = notes, BackgroundEnabled = bg }; }
                catch (Exception e) { j.Error = e; }
                j.Done = true;
            }) { IsBackground = true }.Start();
        }

        void PumpSecond()
        {
            var j = job2;
            if (j == null || !j.Done || stage != Stage.Idle) return;
            if (j.Error != null) { Main.Log("두 번째 탭을 못 만들었어요: " + j.Error.Message); job2 = null; return; }
            if (loadedGfx != null && loadedGfx.Flush(int.MaxValue, 4) > 0) return;
            job2 = null;
            if (scene2 != null) scene2.Dispose();
            scene2 = j.Scene;
            KeepAfterDrop(scene2, false);
            PushCountsToScene(scene2);
            if (!EditorWindow.IsOpen && loadedGfx != null) loadedGfx.DropDecoded();
            ApplyToggles();
        }

        Scene judgeScene, judgeScene2;

        /// <summary>그사이 나온 판정을 키 색에. (게임 판정이 이 모드보다 늦게 나올 수 있어서 그리기 직전에도 한 번 더)</summary>
        void ApplyJudges()
        {
            var l = JudgeHook.Hits;
            if (l.Count == 0) return;
            foreach (var h in l)
            {
                if (scene != null) scene.ApplyJudge(h.Labels, h.Kind, h.At);
                if (scene2 != null) scene2.ApplyJudge(h.Labels, h.Kind, h.At);
            }
            l.Clear();
        }

        IEnumerable<string> TabLabels()
        {
            foreach (var sc in new[] { scene, scene2 })
            {
                if (sc == null) continue;
                foreach (var k in sc.Layout.Keys) foreach (var n in k.Names) yield return n;
            }
        }

        readonly SceneRenderer renderer = new SceneRenderer();

        // ── 편집해도 안 건드린 요소는 화면 제자리에 ──
        // 자리(%)는 전체 테두리 기준이라, 바깥쪽 요소를 옮기면 그 요소는 그대로고 나머지가 밀려 보여요.
        // 그래서 다시 구울 때마다 원래 좌표가 화면의 같은 곳에 오도록 %를 맞춰요.
        bool editShift, workShift; // 편집 때문에 굽기로 했는지 / 지금 굽는 것이 그건지
        readonly Dictionary<string, Placement> placeBase = new Dictionary<string, Placement>(); // 저장 안 하고 닫으면 되돌릴 값

        void KeepOnScreen(Scene a, Scene b)
        {
            if (a.Layout.TabId != b.Layout.TabId || Mathf.Abs(a.Scale - b.Scale) > 1e-4f) return;
            float s = PixelScale, mg = Mathf.Max(0, settings.OverlayMargin) * Screen.height / 1080f;
            float x = Shift(settings.PosX, Screen.width - 2 * mg, a.BoundsW * s, b.BoundsW * s, (b.Layout.OffsetX + b.BoundsX - a.Layout.OffsetX - a.BoundsX) * s);
            float y = Shift(settings.PosY, Screen.height - 2 * mg, a.BoundsH * s, b.BoundsH * s, (b.Layout.OffsetY + b.BoundsY - a.Layout.OffsetY - a.BoundsY) * s);
            if (Mathf.Abs(x - settings.PosX) < 1e-5f && Mathf.Abs(y - settings.PosY) < 1e-5f) return;
            var p = Main.GetPlacement(settings.PresetFile, b.Layout.TabId);
            if (!placeBase.ContainsKey(p.Key)) placeBase[p.Key] = new Placement { Key = p.Key, PosX = p.PosX, PosY = p.PosY, Size = p.Size };
            p.PosX = settings.PosX = x; p.PosY = settings.PosY = y;
        }

        /// <summary>
        /// 오버레이 칸을 넣어 둔 프리셋은 그 칸들까지 넣은 테두리로 자리(%)를 저장했어요. 칸이 빠지면 키뷰어가 밀리니까 한 번만 원래 자리로 맞춰요.
        /// </summary>
        void KeepAfterDrop(Scene b, bool main)
        {
            float[] d; string tab = b.Layout.TabId;
            if (loadedPreset == null || loadedPreset.Dropped == null || !loadedPreset.Dropped.TryGetValue(tab, out d)) return;
            var p = Main.GetPlacement(settings.PresetFile, tab);
            if (p.NoOverlay) return;
            float s = main ? PixelScale : Mathf.Max(0.1f, p.Size * Screen.height / 1080f), mg = Mathf.Max(0, settings.OverlayMargin) * Screen.height / 1080f;
            float bx = b.Layout.OffsetX + b.BoundsX, by = b.Layout.OffsetY + b.BoundsY; // 지금 테두리와, 칸까지 넣은 예전 테두리
            float ax = Mathf.Min(bx, d[0]), ay = Mathf.Min(by, d[1]), aw = Mathf.Max(bx + b.BoundsW, d[2]) - ax, ah = Mathf.Max(by + b.BoundsH, d[3]) - ay;
            p.PosX = Shift(p.PosX, Screen.width - 2 * mg, aw * s, b.BoundsW * s, (bx - ax) * s);
            p.PosY = Shift(p.PosY, Screen.height - 2 * mg, ah * s, b.BoundsH * s, (by - ay) * s);
            p.NoOverlay = true;
            if (main) { settings.PosX = p.PosX; settings.PosY = p.PosY; }
            Main.SaveSettings();
        }

        /// <summary>지금 화면에 있는 키뷰어의 위치 저장 이름 (불러오는 중이면 아직 예전 것).</summary>
        public string SceneKey
        {
            get
            {
                if (scene == null) return null;
                string tab = scene.Layout.TabId, path = sceneTag != null && sceneTag.EndsWith("|" + tab, StringComparison.Ordinal) ? sceneTag.Substring(0, sceneTag.Length - tab.Length - 1) : loadedPath;
                return Main.PlacementKey(path, tab);
            }
        }

        /// <summary>게임 화면이 편집 좌표(요소의 dx·dy)로 어디인지. 편집하는 동안에는 KeepOnScreen 덕분에 안 움직여요.</summary>
        public bool ScreenBox(Scene sc, out Rect r)
        {
            r = default(Rect); float s = PixelScale;
            if (sc == null || s <= 0 || Screen.height < 1) return false;
            float mg = Mathf.Max(0, settings.OverlayMargin) * Screen.height / 1080f;
            float ox = mg + Place(settings.PosX, Screen.width - 2 * mg, sc.BoundsW * s), oy = mg + Place(settings.PosY, Screen.height - 2 * mg, sc.BoundsH * s);
            r = new Rect(sc.Layout.OffsetX + sc.BoundsX - ox / s, sc.Layout.OffsetY + sc.BoundsY - oy / s, Screen.width / s, Screen.height / s);
            return true;
        }

        static float Shift(float p, float screen, float was, float now, float move)
        {
            if (Mathf.Abs(was - now) < 0.01f && Mathf.Abs(move) < 0.01f) return p;
            return ToPos(Place(p, screen, was) + move, screen, now);
        }

        /// <summary>Place를 거꾸로: 화면 왼쪽(위)에서 at만큼 떨어진 자리의 %.</summary>
        static float ToPos(float at, float screen, float now)
        {
            float room = Mathf.Max(0, screen - now); // 멀리 끌어도 기준(편집 창의 검은 네모)이 안 밀리게 넉넉히
            float q = at < 0 ? at / Mathf.Max(1, now) : at > room ? 1 + (at - room) / Mathf.Max(1, now) : room > 0 ? at / room : 0;
            return Mathf.Clamp(q, -5000f, 5000f);
        }

        /// <summary>처음 불러온 키뷰어: 요소들(노트가 지나가는 길 말고)이 게임 화면(편집 창의 검은 네모) 한가운데에 오게.</summary>
        void CenterFresh(Scene b)
        {
            var p = Main.FindPlacement(Main.PlacementKey(settings.PresetFile, b.Layout.TabId));
            if (p == null || !p.Fresh) return;
            p.Fresh = false;
            float s = PixelScale, mg = Mathf.Max(0, settings.OverlayMargin) * Screen.height / 1080f;
            p.PosX = settings.PosX = ToPos(Screen.width / 2f - mg - (b.Layout.Width / 2 - b.BoundsX) * s, Screen.width - 2 * mg, b.BoundsW * s);
            p.PosY = settings.PosY = ToPos(Screen.height / 2f - mg - (b.Layout.Height / 2 - b.BoundsY) * s, Screen.height - 2 * mg, b.BoundsH * s);
            Main.SaveSettings();
        }

        void RestorePlacement()
        {
            Placement b;
            foreach (var p in Main.Settings.Placements) if (placeBase.TryGetValue(p.Key, out b)) { p.PosX = b.PosX; p.PosY = b.PosY; }
            placeBase.Clear();
            editShift = workShift = false;
        }

        /// <summary>0~100%: 화면 안에서 끝~끝. 0% 밑(마이너스)·100% 위는 키뷰어 크기만큼 화면 밖으로 더 밀어요 (-100% = 키뷰어 너비만큼).</summary>
        static float Place(float p, float screen, float size)
        {
            float room = Mathf.Max(0, screen - size);
            if (p < 0) return p * Mathf.Max(1, size);
            if (p > 1) return room + (p - 1) * Mathf.Max(1, size);
            return p * room;
        }

        void OnGUI()
        {
            if (!settings.RecordMode) Updater.DrawToast();
            if (scene == null || !settings.Visible || (HiddenByKey && !EditorWindow.IsOpen)) return;
            if (Event.current.type != EventType.Repaint) return;
            ApplyJudges();
            // 편집 중에는 '플레이 중에만'이어도 보여줘요 (바꾼 내용을 바로 확인)
            if (settings.PlayOnly && !EditorWindow.IsOpen && !GameState.IsPlaying()) return;

            float s = PixelScale;
            float bw = scene.BoundsW * s, bh = scene.BoundsH * s;
            // 오버레이 여백: 화면 가장자리에서 띄우기 (1080p 기준 px)
            float mg = Mathf.Max(0, settings.OverlayMargin) * Screen.height / 1080f;
            float ox = mg + Place(settings.PosX, Screen.width - 2 * mg, bw);
            float oy = mg + Place(settings.PosY, Screen.height - 2 * mg, bh);
            int depth = GUI.depth;
            GUI.depth = -1000;
            renderer.UseGL = settings.FastDraw;
            long pt = Perf.Now();
            renderer.Draw(scene, InputHook.Now, Mathf.Round(ox - scene.BoundsX * s), Mathf.Round(oy - scene.BoundsY * s), s, Mathf.Clamp01(settings.Opacity));
            if (scene2 != null && !EditorWindow.IsOpen)
            {
                // 두 번째 탭: 자기 위치·크기 (설정의 '같이 보기')
                var pl = Main.GetPlacement(settings.PresetFile, scene2.Layout.TabId);
                float s2 = Mathf.Max(0.1f, pl.Size * Screen.height / 1080f);
                float bw2 = scene2.BoundsW * s2, bh2 = scene2.BoundsH * s2;
                float ox2 = mg + Place(pl.PosX, Screen.width - 2 * mg, bw2);
                float oy2 = mg + Place(pl.PosY, Screen.height - 2 * mg, bh2);
                renderer.Draw(scene2, InputHook.Now, Mathf.Round(ox2 - scene2.BoundsX * s2), Mathf.Round(oy2 - scene2.BoundsY * s2), s2, Mathf.Clamp01(settings.Opacity));
            }
            Perf.Add(pt);
            Perf.DrawCalls = renderer.LastDrawCalls;
            GUI.depth = depth;
        }

        void OnApplicationFocus(bool focus)
        {
            // 훅은 포커스와 상관없이 받지만, 폴링 모드에서 떼는 입력을 놓칠 수 있어 정리
            if (!focus && scene != null && input != null && input.Status.StartsWith("폴링", StringComparison.Ordinal)) scene.ReleaseAll(InputHook.Now);
        }

        void OnApplicationQuit() { EditorWindow.SaveNow(); FinishSave(true); SaveCounts(false); EditorWindow.SaveView(); }
        public void FlushCounts() { FinishSave(true); SaveCounts(true); EditorWindow.SaveView(); }

        void OnDestroy()
        {
            FinishSave(true);
            CamManager.StopAll();
            VideoShrink.Cancel();
            MacPicker.Running = false;
            SaveCounts(false);
            generation++;
            if (scene != null) scene.Dispose();
            scene = null;
            DropSecond();
            if (input != null) input.Dispose();
            input = null;
            if (Instance == this) Instance = null;
        }
    }
}
