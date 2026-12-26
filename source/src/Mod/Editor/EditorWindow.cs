// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// DM Note 편집 화면을 게임 안에 그대로 옮긴 창.
    /// 가운데 캔버스(격자·선택·이동·크기), 왼쪽 아래 미니맵, 오른쪽 속성 패널(키/노트/카운터), 아래 도구 막대.
    /// 바꾼 값은 프리셋 .json 객체에 바로 쓰고, 저장하면 파일에 써요.
    /// </summary>
    public sealed partial class EditorWindow : MonoBehaviour
    {
        void Awake() { useGUILayout = false; } // GUILayout을 안 써요: 매 프레임 Layout 이벤트 생략
        void Start() { if (!IsOpen) enabled = false; }

        public static bool IsOpen { get; private set; }
        public static EditorWindow Instance;

        static double typedAt = -100;
        /// <summary>편집 창에 글자를 적는 중 (끝낸 Enter까지: 조금 더 기다려요).</summary>
        public static bool Typing
        {
            get
            {
                if (IsOpen && Instance != null && (Instance.editId != null || Instance.findNow)) typedAt = InputHook.Now;
                return InputHook.Now - typedAt < 0.15;
            }
        }

        // 설계 크기 (DM Note 창 스크린샷 기준)
        readonly HashSet<int> previewDown = new HashSet<int>();
        readonly HashSet<int> pressPlayKeys = new HashSet<int>(); double pressPlayAt = -10; // 누르는 애니메이션 미리보기
        const float TitleH = 30, PanelW = 242, BaseW = 905, BaseH = 490;
        // 창 크기 (설계 px). 모서리를 끌어 바꿀 수 있어요. 오른쪽·아래에 붙은 것들은 DX·DY만큼 옮겨 그려요.
        float WW = BaseW, WH = BaseH;
        float DX { get { return WW - BaseW; } }
        float DY { get { return WH - BaseH; } }
        float BarY { get { return WH - 62; } }
        float PanelX { get { return WW - PanelW; } }

        Overlay ov;
        Settings settings;
        readonly SceneRenderer renderer = new SceneRenderer { EditorView = true };

        float wx, wy, K;               // 창 원점(화면 px), 배율
        float winOffX, winOffY;        // 제목 줄을 끌어 옮긴 만큼
        bool winDrag;
        Vector2 winDragStart, winOff0;

        // 캔버스 보기: 화면 = 캔버스 원점 + (원래 좌표 − view) × zoom × K
        float zoom = 0.7f, viewX, viewY;
        bool viewInit;
        Rect canvasRect;

        // 선택
        int selKind = -1, selIndex;
        int propTab;
        bool panelOpen = true;
        float panelScroll, panelContentH;

        // 끌기
        enum DragMode { None, Move, Resize, Pan, Mini, Picker, Marquee, Rotate }
        DragMode drag;
        Vector2 dragStart;
        float d0x, d0y, d0w, d0h, d0r, view0x, view0y;
        int handle;
        bool dragMoved, rightDown;
        int marqueeOn = -1; // Ctrl을 누르고 요소 위에서 상자 고르기를 시작했으면 그 요소 (안 끌고 떼면 이것만)
        int collapseOnUp = -1;
        float prevX, prevY, prevW, prevH; bool previewRect;

        // 글자 입력
        string editId, editBuf;
        Action<string> editCommit;
        bool focusPending;

        // 팝업
        enum Pop { None, Dropdown, Color, Folder, Tabs, NoteSettings, CloseConfirm, BigVideo }
        Pop pop;
        Rect popRect;
        List<KeyValuePair<string, string>> popOptions;
        bool popIcons; // 이름 왼쪽에 그림 (요소 추가 메뉴)
        Action<string> popPick;

        // 키 매핑 입력 대기
        bool capturing;
        double captureFrom;

        string toast;
        double toastUntil;

        List<ElemInfo> elems = new List<ElemInfo>();
        int elemsVersion = -1;
        Scene liveScene; bool liveWas; // 지난 프레임의 장면, 그때 아직 안 구워진 변경이 있었는지

        public static void Open()
        {
            var ov = Overlay.Instance;
            if (ov == null || ov.CurrentScene == null) return;
            if (Instance == null) Instance = ov.gameObject.AddComponent<EditorWindow>();
            Instance.ov = ov;
            Instance.settings = Main.Settings;
            IsOpen = true;
            Instance.enabled = true;
            Instance.viewInit = false;
            Instance.selKind = -1;
            if (saveError != null) Instance.pop = Pop.CloseConfirm;
            InputBlock.Install();
            InputBlock.SetOpen(true);
            ov.ApplyToggles();
            try { UnityModManagerNet.UnityModManager.UI.Instance.ToggleWindow(false); } catch (Exception) { }
        }

        /// <summary>닫기. 바꾼 게 있으면 알아서 저장해요 (파일은 뒤에서 써서 바로 닫혀요). 저장이 안 되면 다시 열고 물어봐요.</summary>
        public void RequestClose(bool reopenSettings)
        {
            CommitEditIfAny();
            CloseNow(reopenSettings);
            reopenAfterClose = reopenSettings; saveError = null;
            if (ov == null || !ov.HasUnsavedEdits) return;
            ov.SavePresetLater(err =>
            {
                if (err == null) return;
                saveError = err; Main.Log("닫을 때 저장하지 못했어요: " + err);
                if (IsOpen) pop = Pop.CloseConfirm; else if (!GameState.IsPlaying()) Open(); // 플레이 중이면 다음에 열 때
            });
        }

        /// <summary>게임을 끄거나 다시 켜거나 모드를 끌 때: 고치던 걸 지금 바로 저장해요.</summary>
        public static void SaveNow()
        {
            var w = Instance;
            if (w == null || w.ov == null) return;
            try
            {
                if (IsOpen) { if (w.paint != null && w.paint.Dirty) w.SavePaint(); w.CommitEditIfAny(); }
                string err;
                if (w.ov.HasUnsavedEdits && !w.ov.SavePreset(out err)) Main.Log("끌 때 저장하지 못했어요: " + err);
            }
            catch (Exception e) { Main.Log("끌 때 저장하지 못했어요: " + e.Message); }
        }

        bool reopenAfterClose;
        static string saveError; // 닫으면서 저장하지 못한 이유 (null = 괜찮음)

        void CloseNow(bool reopenSettings)
        {
            if (cpPicking) { ScreenPicker.Cancel(); cpPicking = false; }
            ClosePaint(); EndBatch();
            Leave3D();
            CancelCapture();
            CancelEdit();
            SlideStop();
            SaveView();
            pop = Pop.None;
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            enabled = false; // 닫혀 있는 동안 OnGUI가 안 불리게
            InputBlock.SetOpen(false);
            if (ov != null)
            {
                var sc = ov.CurrentScene;
                if (sc != null) { NoOff(sc); sc.Live = false; }
                liveScene = null;
                ov.ApplyToggles();
                ov.ViewScale(0);
            }
            if (reopenSettings)
                try { UnityModManagerNet.UnityModManager.UI.Instance.ToggleWindow(true); } catch (Exception) { }
        }

        void Toast(string msg) { toast = msg; toastUntil = InputHook.Now + 2.5; }

        Scene Sc { get { return ov != null ? ov.CurrentScene : null; } }
        float Z { get { return zoom * K; } }

        void OnGUI()
        {
            if (!IsOpen || ov == null) return;
            var sc = Sc;
            if (sc == null) { CloseNow(false); return; }
            GUI.depth = -3000;
            var e = Event.current;
            if (e.type != EventType.Repaint && e.type != EventType.MouseMove) { cardsStale = true; tabNameAt = -1; } // 뭔가 눌렀으면 기억해 둔 건 다시

            // 창 크기: 화면 가로 약 66%, 세로 약 60% (DM Note 창 비율 그대로)
            K = Mathf.Min(Screen.width * 0.66f / BaseW, Screen.height * 0.60f / BaseH) * Mathf.Clamp(settings.EditorScale, 0.5f, 1.5f);
            if (!sizeInit) { sizeInit = true; WW = settings.EditorW; WH = settings.EditorH; }
            WW = Mathf.Clamp(WW, MinW, Mathf.Max(MinW, Screen.width / K)); WH = Mathf.Clamp(WH, MinH, Mathf.Max(MinH, Screen.height / K));
            wx = Mathf.Round((Screen.width - WW * K) / 2f + winOffX);
            wy = Mathf.Round((Screen.height - WH * K) / 2f + winOffY);
            wx = Mathf.Clamp(wx, -WW * K + 120, Screen.width - 120);
            wy = Mathf.Clamp(wy, 0, Screen.height - TitleH * K);
            Ui.K = K; Ui.Ox = wx; Ui.Oy = wy;
            ScreenPicker.Swallow(e);
            CommitOnClickAway(e);
            FindTick(e);
            SlideInput(e);
            if (ResizeInput(e)) return;

            if (!ReferenceEquals(liveScene, sc))
            {
                sc.Live = true; // 다시 구울 때까지도 그림이 지금 값 자리에
                if (liveScene != null && dragMoved && (drag == DragMode.Move || drag == DragMode.Resize || drag == DragMode.Rotate)) sc.CopyOff(liveScene);
                liveScene = sc;
            }
            if (elemsVersion != ov.SceneVersion || sc.LiveMoved || liveWas)
            {
                liveWas = sc.LiveMoved;
                elems = sc.Elements();
                elemsVersion = ov.SceneVersion;
            }
            canvasRect = Ui.R(0, TitleH, WW, WH - TitleH);
            FollowView();

            TrackPrimary();
            UndoTick();
            HostTick();
            TextTick(e);
            FolderTick();
            VideoTick();
            if (selKind < 0) { fontPage = false; if (sub != SubPop.None) sub = SubPop.None; }
            if (fontPage || sub != SubPop.None) layerPage = false;
            if (paint != null)
            {
                // 그림판이 열려 있으면 편집 창 자리를 통째로 써요
                Ui.Blocked = false;
                if (!paintPicking) Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f)); // 색을 뽑는 동안은 뒤 화면을 원래 색으로
                Ui.Box(Ui.R(0, 0, WW, WH), Ui.CanvasBg, 10, Ui.Hex("#2a2a2c"), 1);
                DrawPaint(e);
                DrawToast();
                if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();
                return;
            }
            if (batImg != null)
            {
                DrawBatch(e);
                DrawToast();
                if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();
                return;
            }
            PollScreenPicker();
            HandleKeys(e);
            PreEdit(e);
            Ui.Blocked = false;
            ShrinkChipInput(e);
            if (!On3D) { GradOverlayInput(e); ShadowOverlayInput(e); }
            bool clickish = e.type == EventType.MouseDown || e.type == EventType.ScrollWheel;
            bool forPop = false;
            if (pop != Pop.None && clickish)
            {
                if (pop == Pop.CloseConfirm || pop == Pop.BigVideo || popRect.Contains(e.mousePosition)) { Ui.Blocked = true; forPop = true; }
                else if (pop == Pop.Dropdown && tabsUnder && tabsRect.Contains(e.mousePosition))
                {
                    // 탭 메뉴 밖, 탭 목록 안: 메뉴만 닫고 그 클릭은 목록이 받아요
                    ReturnToTabs(); popRect = tabsRect; Ui.Blocked = true; forPop = true;
                }
                else if (e.type == EventType.MouseDown) { ClosePop(); e.Use(); }
            }
            else if (sub != SubPop.None && clickish)
            {
                if (subRect.Contains(e.mousePosition)) Ui.Blocked = true;
                else if (e.type == EventType.MouseDown) CloseSub(); // 클릭은 그대로 아래로
            }

            // 뒤 어둡게
            Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f));
            Ui.Box(Ui.R(0, 0, WW, WH), Ui.CanvasBg, 10, Ui.Hex("#2a2a2c"), 1);

            if (On3D) DrawCanvas3D(e);
            else
            {
                DrawCanvas(e);
                DrawGradOverlay();
                DrawShadowOverlay();
                DrawTextPick(e);
            }
            Draw3DButton();
            DrawMinimap(e);
            if ((selKind >= 0 || layerPage) && panelOpen) DrawPanel(e);
            else
            {
                var pr = Ui.R(872 + DX, 40, 22, 22);
                Ui.Box(pr, Ui.Hover(pr) ? Ui.PillHover : Ui.Group, 5, Ui.Hex("#2c2c2f"), 1);
                Ui.IconAt(Ui.R(875 + DX, 43, 16, 16), "panel", Ui.Icon);
                if (Ui.Click(pr)) { panelOpen = true; layerPage = selKind < 0; CloseSub(); fontPage = false; } // 캔버스 패널 (레이어·그리드)
            }
            DrawBottomBar(e);
            DrawTitle(e);
            DrawResizeGrip();

            Ui.Blocked = forPop;
            DrawSub(e);
            Ui.Blocked = false;
            DrawShrinkChip();
            DrawPopup(e);
            DrawToast();

            // 창 위의 클릭·휠은 뒤로 안 넘겨요
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel || e.type == EventType.MouseDrag)
                && Ui.R(0, 0, WW, WH).Contains(e.mousePosition))
                e.Use();
        }

        // ── 키보드 ──
        public static int ClosedFrame = -100;

        void HandleKeys(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            if (pop != Pop.CloseConfirm && !capturing && Shortcuts.Is(e, Act.Editor)) { CommitEditIfAny(); RequestClose(false); e.Use(); return; } // 단축키 = 편집 창 닫기
            if (editId != null) return;
            if (GUI.GetNameOfFocusedControl() == SearchCtl)
            {
                if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { GUI.FocusControl(null); e.Use(); }
                return;
            }
            if (GUI.GetNameOfFocusedControl() == FindCtl)
            {
                if (e.keyCode == KeyCode.Escape) FindClear();
                if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { FindLeave(); e.Use(); }
                return;
            }
            if (Shortcuts.Is(e, Act.Find) && selKind >= 0 && !capturing && pop == Pop.None)
            {
                panelOpen = true; layerPage = fontPage = false; findFocus = true;
                e.Use(); return;
            }
            if (pickEl != null && Shortcuts.Is(e, Act.Confirm)) { SplitPicked(Vector2.zero); e.Use(); return; }
            if (Shortcuts.Is(e, Act.Save)) { Save(); e.Use(); return; }
            if (Shortcuts.Is(e, Act.Undo)) { Undo(false); e.Use(); return; }
            if (Shortcuts.Is(e, Act.Copy)) { CopySelected(); e.Use(); return; }
            if (selKind >= 0 && Shortcuts.Is(e, Act.Group)) { GroupSelected(); e.Use(); return; }
            if (selKind >= 0 && Shortcuts.Is(e, Act.Ungroup)) { UngroupSelected(); e.Use(); return; }
            if (selKind >= 0 && Shortcuts.Is(e, Act.Lock)) { ToggleLockSelected(); e.Use(); return; }
            if (Shortcuts.Is(e, Act.Paste)) { PasteClipboard(); e.Use(); return; }
            if (!capturing && pop == Pop.None && Shortcuts.Is(e, Act.View3D)) { Toggle3D(); e.Use(); return; }
            if (Shortcuts.Is(e, Act.Redo)) { Undo(true); e.Use(); return; }
            if (capturing ? e.keyCode == KeyCode.Escape : Shortcuts.Is(e, Act.Close))
            {
                if (pickEl != null) { if (pickChars.Count > 0) pickChars.Clear(); else pickEl = null; pickDrag = 0; }
                else if (capturing) CancelCapture();
                else if (pop != Pop.None) ClosePop();
                else if (sub != SubPop.None) CloseSub();
                else if (fontPage) fontPage = false;
                else if (Finding) FindClear();
                else if (selKind >= 0) selKind = -1;
                else if (view3d) Toggle3D();
                else RequestClose(true);
                e.Use();
                return;
            }
            if (selKind >= 0 && pop == Pop.None && sub == SubPop.None && !capturing && Shortcuts.Is(e, Act.Delete))
            {
                DeleteSelected();
                e.Use();
                return;
            }
            if (selKind >= 0 && pop == Pop.None && !capturing)
            {
                int dx, dy;
                Shortcuts.Nudge(e, out dx, out dy);
                if ((dx != 0 || dy != 0) && PrimaryLocked) { Toast("잠긴 레이어예요"); e.Use(); }
                else if (dx != 0 || dy != 0)
                {
                    MoveSelected(dx, dy);
                    Changed(false);
                    e.Use();
                }
            }
        }

        void Save()
        {
            Toast("저장하는 중…");
            ov.SavePresetLater(err =>
            {
            if (err == null) Toast(ov.ConvertedTo != null ? Loc.F("새 형식으로 저장했어요: {0} (원래 .json은 그대로 있어요)", ov.ConvertedTo) : "저장했어요");
            else Toast(Loc.F("저장하지 못했어요: {0}", err));
            });
        }

        // ── 캔버스 ──
        void FitView()
        {
            float minX, minY, maxX, maxY;
            if (!ElementBounds(out minX, out minY, out maxX, out maxY)) { zoom = 1; viewX = viewY = 0; return; }
            float availW = canvasRect.width - ((selKind >= 0 || layerPage) && panelOpen ? PanelW * K : 0) - 40 * K;
            float availH = (BarY - TitleH - 30) * K;
            float zf = Mathf.Min(availW / ((maxX - minX) * K), availH / ((maxY - minY) * K));
            zoom = Mathf.Clamp(Mathf.Floor(zf * 10f) / 10f, 0.1f, 4f);
            float cw = availW + 40 * K, ch = (BarY - TitleH) * K;
            viewX = (minX + maxX) / 2f - cw / 2f / Z;
            viewY = (minY + maxY) / 2f - ch / 2f / Z;
        }

        /// <summary>처음 열 때: 50%로, 내용 가운데.</summary>
        void InitialView()
        {
            if (FitStage()) return;
            zoom = 0.5f;
            float minX, minY, maxX, maxY;
            if (!ElementBounds(out minX, out minY, out maxX, out maxY)) { viewX = viewY = 0; return; }
            float cw = canvasRect.width, ch = (BarY - TitleH) * K;
            viewX = (minX + maxX) / 2f - cw / 2f / Z;
            viewY = (minY + maxY) / 2f - ch / 2f / Z;
        }

        bool ElementBounds(out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
            var sc = Sc;
            foreach (var el in elems)
            {
                float x = el.X + sc.Layout.OffsetX, y = el.Y + sc.Layout.OffsetY;
                minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x + el.W); maxY = Mathf.Max(maxY, y + el.H);
            }
            return minX < float.MaxValue;
        }

        void ZoomAt(float factor, Vector2 screen)
        {
            float rx = viewX + (screen.x - canvasRect.x) / Z, ry = viewY + (screen.y - canvasRect.y) / Z;
            zoom = Mathf.Clamp(zoom * factor, MinZoom, 4f);
            viewX = rx - (screen.x - canvasRect.x) / Z;
            viewY = ry - (screen.y - canvasRect.y) / Z;
        }

        bool OverChrome(Vector2 m)
        {
            if (!canvasRect.Contains(m)) return true;
            if ((selKind >= 0 || layerPage) && panelOpen && Ui.R(PanelX, TitleH, PanelW, BarY - TitleH).Contains(m)) return true;
            if (Ui.R(0, BarY, WW, WH - BarY).Contains(m)) return true;
            if (settings.ShowMinimap && Ui.R(12, 318 + DY, 119, 102).Contains(m)) return true;
            if (Ui.R(866 + DX, 34, 34, 34).Contains(m) || Btn3D.Contains(m)) return true;
            return false;
        }

        // 요소의 원래 좌표 상자 (끌기 중이면 미리보기 반영)
        bool SelBox(out float x, out float y, out float w, out float h, out float rot)
        {
            x = y = w = h = rot = 0;
            if (selKind < 0) return false;
            var el = El();
            if (el == null) return false;
            x = J.Num(el, "dx", 0); y = J.Num(el, "dy", 0); w = J.Num(el, "width", 60); h = J.Num(el, "height", 60); rot = J.Num(el, "rotation", 0);
            if (previewRect && drag == DragMode.Resize) { x = prevX; y = prevY; w = prevW; h = prevH; } // 끄는 중일 때만 (놓은 뒤엔 저장된 값)
            if (drag == DragMode.Move && dragMoved) { x = d0x + moveDX; y = d0y + moveDY; }
            if (drag == DragMode.Rotate) rot = rotNow;
            return true;
        }

        static Vector2 Rot(Vector2 v, float deg)
        {
            float r = deg * Mathf.PI / 180f, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // 손잡이 8개: 0 왼위 1 위 2 오위 3 오 4 오아래 5 아래 6 왼아래 7 왼 (상자 로컬, 0~1)
        static readonly float[] HX = { 0, 0.5f, 1, 1, 1, 0.5f, 0, 0 };
        static readonly float[] HY = { 0, 0, 0, 0.5f, 1, 1, 1, 0.5f };

        int HitHandle(Vector2 m)
        {
            float x, y, w, h, rot;
            if (PrimaryLocked || !SelBox(out x, out y, out w, out h, out rot)) return -1;
            var c = new Vector2(canvasRect.x + (x + w / 2 - viewX) * Z, canvasRect.y + (y + h / 2 - viewY) * Z);
            var local = Rot(m - c, -rot);
            float hw = w * Z / 2, hh = h * Z / 2, tol = 7 * K;
            for (int i = 0; i < 8; i++)
            {
                float hx = -hw + HX[i] * 2 * hw, hy = -hh + HY[i] * 2 * hh;
                if (Mathf.Abs(local.x - hx) <= tol && Mathf.Abs(local.y - hy) <= tol) return i;
            }
            return -1;
        }

        int HitElement(Vector2 m)
        {
            var sc = Sc;
            float rx = viewX + (m.x - canvasRect.x) / Z, ry = viewY + (m.y - canvasRect.y) / Z;
            for (int i = elems.Count - 1; i >= 0; i--)
            {
                var el = elems[i];
                float x = el.X + sc.Layout.OffsetX, y = el.Y + sc.Layout.OffsetY;
                var local = Rot(new Vector2(rx - (x + el.W / 2), ry - (y + el.H / 2)), -el.Rotation);
                if (Mathf.Abs(local.x) <= el.W / 2 && Mathf.Abs(local.y) <= el.H / 2 && !LockedAt(Enc(el.Kind, el.Index))) return i; // 잠긴 것은 지나쳐서 그 아래 것
            }
            return -1;
        }

        void DrawCanvas(Event e)
        {
            var sc = Sc;
            var m = e.mousePosition;
            bool interactive = !Ui.Blocked && !OverChrome(m) && pop == Pop.None && batImg == null; // 일괄 이미지는 BatchInput이 받아요

            // 입력
            if (TextPickInput(e, interactive)) { }
            else if (e.type == EventType.MouseDown && interactive)
            {
                CommitEditIfAny();
                collapseOnUp = marqueeOn = -1;
                if (e.button == 0)
                {
                    bool ctrl = e.control || e.command;
                    int hh = Multi ? HitGroupHandle(m) : (selKind >= 0 ? HitHandle(m) : -1); // 손잡이는 Ctrl을 눌러도 잡혀요 (Ctrl = 비율 유지)
                    if (hh < 0 && !ctrl && HitRotateZone(m)) { StartRotate(m); hh = -2; }
                    if (hh == -2) { }
                    else if (hh >= 0)
                    {
                        previewRect = false;
                        if (Multi) { GroupBox(out d0x, out d0y, out d0w, out d0h); d0r = 0; }
                        else { float rot; SelBox(out d0x, out d0y, out d0w, out d0h, out rot); d0r = rot; }
                        handle = hh;
                        drag = DragMode.Resize;
                        BuildSnapTargets();
                    }
                    else
                    {
                        int hit = HitElement(m);
                        if (hit >= 0 && ctrl && selKind < 0) { marqueeOn = Enc(elems[hit].Kind, elems[hit].Index); hit = -1; } // 고른 게 없을 때 Ctrl: 요소 위에서도 상자로 고르기
                        if (hit >= 0)
                        {
                            var el = elems[hit];
                            int enc = Enc(el.Kind, el.Index);
                            // 키에 붙은 것: 처음 누르면 키가 골라지고, 키를 고른 채 한 번 더 누르면 그것만 (끌면 키째로)
                            int host = !ctrl && !(selKind == el.Kind && selIndex == el.Index) && !sel.Contains(enc) ? HostIndex(ElAt(enc)) : -1;
                            if (host >= 0 && LockedAt(Enc(0, host))) host = -1;
                            if (host >= 0) enc = Enc(0, host);
                            if (host >= 0 && selKind == 0 && selIndex == host && !Multi) collapseOnUp = Enc(el.Kind, el.Index);
                            else if (host >= 0 && Multi && sel.Contains(enc)) collapseOnUp = enc;
                            else if (host >= 0) SelectWithGroup(0, host);
                            else if (ctrl) ToggleSelect(el.Kind, el.Index);
                            else if (Multi && sel.Contains(enc)) collapseOnUp = enc; // 안 끌고 떼면 이것만 선택
                            else SelectWithGroup(el.Kind, el.Index); // 그룹이면 그룹 전체
                            if (selKind >= 0 && (Multi ? sel.Contains(enc) : Enc(selKind, selIndex) == enc))
                            {
                                if (Multi) GroupBox(out d0x, out d0y, out d0w, out d0h);
                                else { float rot; SelBox(out d0x, out d0y, out d0w, out d0h, out rot); }
                                drag = DragMode.Move;
                                BuildSnapTargets();
                                if (Multi) snapStart = new SBox { X = d0x, Y = d0y, W = d0w, H = d0h };
                                else { var se = El(); snapStart = se != null ? AabbOf(se) : new SBox { X = d0x, Y = d0y, W = d0w, H = d0h }; }
                            }
                        }
                        else
                        {
                            // 빈 곳(고른 게 없고 Ctrl이면 요소 위도) 왼쪽 끌기: 상자로 고르기 (Ctrl이면 지금 선택에 더하기)
                            marqueeBase.Clear();
                            if (ctrl) foreach (var se in Selected()) marqueeBase.Add(se);
                            else selKind = -1;
                            drag = DragMode.Marquee;
                            marqueeA = marqueeB = new Vector2(viewX + (m.x - canvasRect.x) / Z, viewY + (m.y - canvasRect.y) / Z);
                        }
                    }
                }
                else { drag = DragMode.Pan; view0x = viewX; view0y = viewY; rightDown = e.button == 1; } // 휠 누르고 끌기 = 화면 이동, 오른쪽 = 메뉴
                dragStart = m;
                dragMoved = false;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && (drag == DragMode.Move || drag == DragMode.Resize || drag == DragMode.Pan || drag == DragMode.Marquee || drag == DragMode.Rotate))
            {
                if ((m - dragStart).magnitude > 2) dragMoved = true;
                if (drag == DragMode.Rotate) RotateDrag(m, e.shift);
                if (drag == DragMode.Marquee) { marqueeB = new Vector2(viewX + (m.x - canvasRect.x) / Z, viewY + (m.y - canvasRect.y) / Z); if (dragMoved) MarqueeSelect(); }
                else if (drag == DragMode.Pan && rightDown) { }
                else if (drag == DragMode.Pan) { viewX = view0x - (m.x - dragStart.x) / Z; viewY = view0y - (m.y - dragStart.y) / Z; }
                else if (drag == DragMode.Move && dragMoved)
                {
                    if (Multi) { sc.OffKind = -1; sc.OffMany = new HashSet<int>(sel); }
                    else { sc.OffKind = selKind; sc.OffIndex = selIndex; sc.OffMany = null; }
                    var sd = SnapMove((m - dragStart) / Z, snapStart, e.alt);
                    moveDX = sd.x; moveDY = sd.y;
                    sc.OffX = moveDX; sc.OffY = moveDY; sc.Stretch = false;
                }
                else if (drag == DragMode.Resize) { ResizePreview(m); StretchPreview(sc); }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && drag != DragMode.None && drag != DragMode.Mini && drag != DragMode.Picker)
            {
                if (drag == DragMode.Pan && rightDown) OpenContextMenu(m);
                if (drag == DragMode.Rotate) EndRotate();
                rightDown = false;
                if (drag == DragMode.Move && !dragMoved && collapseOnUp >= 0) SelectSingle(KindOf(collapseOnUp), IndexOf(collapseOnUp));
                collapseOnUp = -1;
                if (drag == DragMode.Marquee && marqueeOn >= 0 && (m - dragStart).magnitude < 5 * K) SelectSingle(KindOf(marqueeOn), IndexOf(marqueeOn)); // 그냥 Ctrl+클릭한 것
                marqueeOn = -1;
                if (drag == DragMode.Move && dragMoved && Multi)
                {
                    MoveSelected(moveDX, moveDY);
                    NoOff(sc);
                    Changed(false);
                }
                else if (drag == DragMode.Move && dragMoved)
                {
                    var el = El();
                    if (el != null)
                    {
                        el["dx"] = Round(d0x + moveDX);
                        el["dy"] = Round(d0y + moveDY);
                        NoOff(sc);
                        Changed(false);
                    }
                }
                else if (drag == DragMode.Resize && dragMoved && Multi)
                {
                    ApplyGroupResize();
                    previewRect = false;
                    NoOff(sc);
                    Changed(false);
                }
                else if (drag == DragMode.Resize && dragMoved)
                {
                    var el = El();
                    if (el != null)
                    {
                        el["dx"] = Round(prevX); el["dy"] = Round(prevY);
                        el["width"] = Round(prevW); el["height"] = Round(prevH);
                        if (cropping && selKind == 3)
                        {
                            el["cropLeft"] = Math.Round(cropNow.x * 100, 2); el["cropRight"] = Math.Round(cropNow.y * 100, 2);
                            el["cropTop"] = Math.Round(cropNow.z * 100, 2); el["cropBottom"] = Math.Round(cropNow.w * 100, 2);
                        }
                        cropping = previewRect = false;
                        NoOff(sc);
                        Changed(false);
                    }
                }
                else if (drag == DragMode.Resize) { NoOff(sc); previewRect = false; }
                drag = DragMode.None;
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel && interactive)
            {
                ZoomAt(e.delta.y < 0 ? 1.1f : 1f / 1.1f, m);
                e.Use();
            }

            // 그리기
            // 아래 막대 뒤까지 그리면 창 끝에 그림이 비쳐 보여서 막대 바로 밑까지만
            var clip = canvasRect; clip.height = Mathf.Floor((BarY + 2 - TitleH) * K);
            GUI.BeginClip(clip);
            float Zz = Z;
            if (e.type == EventType.Repaint)
            {
                Ui.Fill(new Rect(0, 0, clip.width, clip.height), Ui.CanvasBg);
                DrawStage(Zz);
                float step = settings.GridSnap >= 2 ? settings.GridSnap : 10f;
                while (step * Zz < 5f) step *= 2f;
                float gx0 = Mathf.Floor(viewX / step) * step, gy0 = Mathf.Floor(viewY / step) * step;
                Ui.BeginFills(clip.position, clip, settings.FastDraw);
                for (float gx = gx0; (gx - viewX) * Zz < clip.width; gx += step)
                    Ui.F(new Rect((gx - viewX) * Zz, 0, 1, clip.height), Ui.Grid);
                for (float gy = gy0; (gy - viewY) * Zz < clip.height; gy += step)
                    Ui.F(new Rect(0, (gy - viewY) * Zz, clip.width, 1), Ui.Grid);
                Ui.EndFills();

                DrawStageEdge(Zz);
                if (batImg != null) BatchPicture(1);
                if (interactive && drag == DragMode.None) ov.ViewScale(Zz);
                bool notes = EditLook(sc);
                renderer.UseGL = settings.FastDraw; renderer.ScreenOffset = clip.position; renderer.ScreenClip = clip;
                try { renderer.Draw(sc, InputHook.Now, (sc.Layout.OffsetX - viewX) * Zz, (sc.Layout.OffsetY - viewY) * Zz, Zz, 1f); }
                finally { GameLook(sc, notes); }
                if (batImg != null) BatchOver();
                else
                {
                    if (Multi) DrawGroupSelection();
                    else DrawSelection();
                    DrawGuides();
                    DrawMarquee();
                    DrawRotateHint(e);
                }
            }
            GUI.EndClip();
        }

        /// <summary>장면을 편집 화면 모습으로 (노트 없이, 눌림 모션 없이). 끝나면 GameLook.</summary>
        bool EditLook(Scene sc)
        {
            bool notes = sc.NotesEnabled;
            sc.NotesEnabled = false;  // 편집 캔버스에서는 노트를 안 그려요 (게임 화면에는 그대로)
            // '눌림 상태'를 고치는 중이면 고른 키를 눌린 모습으로
            previewDown.Clear();
            if (activeState && panelOpen && selKind == 0) foreach (var se in Selected()) if (KindOf(se) == 0) previewDown.Add(IndexOf(se));
            // 판정 색 미리보기: [키] 탭에서 고른 동안만
            bool jp = judgePreview >= 0 && panelOpen && selKind == 0 && propTab == 0 && KeyStyle.JudgeOn(El());
            if (jp) foreach (var se in Selected()) if (KindOf(se) == 0) previewDown.Add(IndexOf(se));
            sc.PreviewJudge = jp ? judgePreview : -1;
            sc.PreviewPressed = previewDown.Count > 0 ? previewDown : null;
            sc.PreviewAnimKeys = pressPlayKeys; sc.PreviewAnimAt = pressPlayAt;
            sc.PressVisible = false;  // 키를 눌러도 눌림 모션 없음 (DM Note 편집 화면과 같음)
            sc.PreviewNoteKeys = NoteDemo(sc); // 노트를 고치는 중이면 견본 노트
            return notes;
        }

        static void GameLook(Scene sc, bool notes) { sc.NotesEnabled = notes; sc.PressVisible = true; sc.PreviewPressed = null; sc.PreviewJudge = -1; sc.PreviewNoteKeys = null; }

        static void NoOff(Scene sc) { sc.OffKind = -1; sc.OffMany = null; sc.OffRot = 0; sc.Stretch = false; }

        /// <summary>크기를 끄는 동안 내용도 바로 늘려서 보여줘요 (다시 굽는 건 놓은 뒤에 한 번).</summary>
        void StretchPreview(Scene sc)
        {
            if (cropping) { NoOff(sc); return; } // 캠 자르기는 테두리만
            if (Multi) { sc.OffKind = -1; if (sc.OffMany == null || !sc.OffMany.SetEquals(sel)) sc.OffMany = new HashSet<int>(sel); }
            else { sc.OffKind = selKind; sc.OffIndex = selIndex; sc.OffMany = null; }
            float ox = sc.Layout.OffsetX, oy = sc.Layout.OffsetY;
            sc.OffX = sc.OffY = sc.OffRot = 0; sc.Stretch = true;
            sc.FromX = d0x - ox; sc.FromY = d0y - oy; sc.FromW = d0w; sc.FromH = d0h; sc.ToX = prevX - ox; sc.ToY = prevY - oy; sc.ToW = prevW; sc.ToH = prevH;
        }

        void ResizePreview(Vector2 m)
        {
            var d = Rot((m - dragStart) / Z, -d0r);
            float l = 0, t = 0, r = d0w, b = d0h;
            if (handle == 0 || handle == 6 || handle == 7) l += d.x;
            if (handle == 2 || handle == 3 || handle == 4) r += d.x;
            if (handle == 0 || handle == 1 || handle == 2) t += d.y;
            if (handle == 4 || handle == 5 || handle == 6) b += d.y;
            if (r - l < 4) { if (handle == 0 || handle == 6 || handle == 7) l = r - 4; else r = l + 4; }
            if (b - t < 4) { if (handle == 0 || handle == 1 || handle == 2) t = b - 4; else b = t + 4; }
            bool altNow = Event.current != null && Event.current.alt;
            bool ctrlNow = Event.current != null && (Event.current.control || Event.current.command);
            cropping = altNow && !Multi && selKind == 3;
            SnapResize(ref l, ref r, ref t, ref b, cropping ? ctrlNow : altNow); // 자를 때도 옆 요소에 붙어요 (Ctrl을 같이 누르면 안 붙음)
            if (cropping)
            {
                float l0 = l, r0 = r, t0 = t, b0 = b;
                CropFromEdges(ref l, ref r, ref t, ref b);
                if (Mathf.Abs(l - l0) + Mathf.Abs(r - r0) + Mathf.Abs(t - t0) + Mathf.Abs(b - b0) > 0.05f && !ctrlNow && Mathf.Abs(d0r) <= 0.01f)
                { ClearSnap(); ResizeMarks(l, r, t, b, handle != 1 && handle != 5, handle != 3 && handle != 7); } // 원본 끝에서 멈췄으면 선도 그 자리로
            }
            else if (ctrlNow || (!Multi && (selKind == 3 || (selKind == 6 && CursorLocked(El()))))) KeepAspect(ref l, ref r, ref t, ref b); // Ctrl = 비율 유지 (캠·모니터 비율 커서 트래커는 늘 유지)
            float nw = r - l, nh = b - t;
            var cDelta = Rot(new Vector2((l + r) / 2 - d0w / 2, (t + b) / 2 - d0h / 2), d0r);
            float cx = d0x + d0w / 2 + cDelta.x, cy = d0y + d0h / 2 + cDelta.y;
            prevX = cx - nw / 2; prevY = cy - nh / 2; prevW = nw; prevH = nh;
            previewRect = true;
        }

        static Vector2 TurnPoint(Vector2 p, Vector2 c, float rot)
        {
            float a = rot * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a); var d = p - c;
            return c + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }

        /// <summary>캔버스 안(클립 좌표)의 테두리. 돌아간 건 GL 선으로 그려야 캔버스 밖으로 안 나가고 안 잘려요.</summary>
        void TurnFrame(Rect r, float rot, float lw, Color c)
        {
            if (rot == 0) { Frame(r, lw, c); return; }
            if (!GlBatch.Begin()) return;
            var q = new Rect(r.x + lw / 2, r.y + lw / 2, r.width - lw, r.height - lw); Vector2 o = renderer.ScreenOffset, m = r.center;
            Vector2 a = o + TurnPoint(new Vector2(q.xMin, q.yMin), m, rot), b = o + TurnPoint(new Vector2(q.xMax, q.yMin), m, rot);
            Vector2 d = o + TurnPoint(new Vector2(q.xMax, q.yMax), m, rot), e = o + TurnPoint(new Vector2(q.xMin, q.yMax), m, rot);
            try { GlBatch.Line(a, b, lw, c, renderer.ScreenClip); GlBatch.Line(b, d, lw, c, renderer.ScreenClip); GlBatch.Line(d, e, lw, c, renderer.ScreenClip); GlBatch.Line(e, a, lw, c, renderer.ScreenClip); }
            finally { GlBatch.End(); }
        }

        void DrawSelection()
        {
            float x, y, w, h, rot;
            if (!SelBox(out x, out y, out w, out h, out rot)) return;
            float Zz = Z;
            var r = new Rect((x - viewX) * Zz, (y - viewY) * Zz, w * Zz, h * Zz);
            Matrix4x4 m0 = GUI.matrix;
            var ac = Ui.Accent;
            TurnFrame(r, rot, Mathf.Max(1f, 1.2f * K), ac);
            for (int i = 0; i < 8 && !GradOverlayActive && !PrimaryLocked; i++)
            {
                float hx = r.x + HX[i] * r.width, hy = r.y + HY[i] * r.height;
                bool corner = i % 2 == 0;
                if (rot != 0)
                {
                    // 손잡이마다 제 가운데로 돌려요 (통째로 돌리면 캔버스를 자르는 네모도 같이 돌아가요)
                    var hp = TurnPoint(new Vector2(hx, hy), r.center, rot); hx = hp.x; hy = hp.y;
                    GUI.matrix = m0; GUIUtility.RotateAroundPivot(rot, hp);
                }
                float hw = (corner ? 9 : (i == 1 || i == 5 ? 15 : 6)) * K, hh = (corner ? 9 : (i == 1 || i == 5 ? 6 : 15)) * K;
                Ui.Box(new Rect(hx - hw / 2, hy - hh / 2, hw, hh), Color.white, corner ? 2.5f : 3f, ac, 1.4f);
            }
            GUI.matrix = m0;
        }

        // ── 미니맵 ──
        void DrawMinimap(Event e)
        {
            if (!settings.ShowMinimap) return;
            var box = Ui.R(12, 318 + DY, 119, 102);
            Ui.Box(box, Ui.MiniBg, 7, Ui.Hex("#29292c"), 1);
            Ui.Fill(Ui.R(13, 340 + DY, 117, 1), Ui.Hex("#232326"));
            var bFit = Ui.R(16, 321 + DY, 16, 16); var bPlus = Ui.R(38, 321 + DY, 16, 16); var bMinus = Ui.R(58, 321 + DY, 16, 16);
            Ui.IconAt(Ui.R(18, 323 + DY, 12, 12), "fit", Ui.Dim);
            Ui.IconAt(Ui.R(40, 323 + DY, 12, 12), "plus", Ui.Dim);
            Ui.IconAt(Ui.R(60, 323 + DY, 12, 12), "minus", Ui.Dim);
            Ui.Text(Ui.R(80, 321 + DY, 46, 16), Mathf.RoundToInt(zoom * 100) + "%", 11, Ui.Dim, TextAnchor.MiddleRight, true);
            var cc = new Vector2(canvasRect.center.x, canvasRect.center.y);
            if (Ui.Click(bFit)) FitClick();
            if (Ui.Click(bPlus)) ZoomAt(1.1f, cc);
            if (Ui.Click(bMinus)) ZoomAt(1 / 1.1f, cc);

            float minX, minY, maxX, maxY;
            if (!ElementBounds(out minX, out minY, out maxX, out maxY)) return;
            var body = Ui.R(16, 344 + DY, 111, 72);
            // 보이는 영역까지 포함해 맞춤
            float vx0 = viewX, vy0 = viewY, vx1 = viewX + canvasRect.width / Z, vy1 = viewY + (BarY - TitleH) * K / Z;
            float ax0 = Mathf.Min(minX, vx0), ay0 = Mathf.Min(minY, vy0), ax1 = Mathf.Max(maxX, vx1), ay1 = Mathf.Max(maxY, vy1);
            Rect stage; bool staged = Stage(out stage);
            if (staged) { ax0 = Mathf.Min(ax0, stage.x); ay0 = Mathf.Min(ay0, stage.y); ax1 = Mathf.Max(ax1, stage.xMax); ay1 = Mathf.Max(ay1, stage.yMax); }
            float ms = Mathf.Min(body.width / (ax1 - ax0), body.height / (ay1 - ay0));
            float ox = body.x + (body.width - (ax1 - ax0) * ms) / 2, oy = body.y + (body.height - (ay1 - ay0) * ms) / 2;
            var sc = Sc;
            var vr = new Rect(ox + (vx0 - ax0) * ms, oy + (vy0 - ay0) * ms, (vx1 - vx0) * ms, (vy1 - vy0) * ms);
            if (staged) Ui.Box(new Rect(ox + (stage.x - ax0) * ms, oy + (stage.y - ay0) * ms, stage.width * ms, stage.height * ms), Color.black, 1, Ui.Hex("#55555b"), 1);
            Ui.Box(vr, Ui.MiniView, 2, Ui.MiniViewBorder, 1);
            Ui.BeginFills(Vector2.zero, new Rect(0, 0, Screen.width, Screen.height), settings.FastDraw);
            if (e.type == EventType.Repaint) foreach (var el in elems)
            {
                float x = el.X + sc.Layout.OffsetX, y = el.Y + sc.Layout.OffsetY;
                Ui.F(new Rect(ox + (x - ax0) * ms, oy + (y - ay0) * ms, Mathf.Max(1, el.W * ms), Mathf.Max(1, el.H * ms)), new Color(0.78f, 0.74f, 0.9f, 0.55f));
            }
            Ui.EndFills();
            // 미니맵을 누르거나 끌면 그곳으로 이동
            bool inBody = body.Contains(e.mousePosition);
            if ((e.type == EventType.MouseDown && e.button == 0 && inBody && !Ui.Blocked) || (e.type == EventType.MouseDrag && drag == DragMode.Mini))
            {
                drag = DragMode.Mini;
                float rx = ax0 + (e.mousePosition.x - ox) / ms, ry = ay0 + (e.mousePosition.y - oy) / ms;
                viewX = rx - (vx1 - vx0) / 2; viewY = ry - (vy1 - vy0) / 2;
                e.Use();
            }
            if (e.type == EventType.MouseUp && drag == DragMode.Mini) { drag = DragMode.None; e.Use(); }
        }

        // ── 아래 도구 막대 ──
        static readonly string[] Tools = { "move", "eraser", "layers", "palette", "brush" };

        string tabNameHeld, tabNameId; double tabNameAt = -1;

        void DrawBottomBar(Event e)
        {
            // 창 끝까지 꽉 채워요 (아래 모서리는 창처럼 둥글게)
            Ui.Box(Ui.R(0, BarY + 20, WW, WH - BarY - 20), Ui.BarBg, 10);
            Ui.Fill(Ui.R(0, BarY, WW, 40), Ui.BarBg);
            Ui.Fill(Ui.R(0, BarY, WW, 1), Ui.Hex("#1e1e20"));
            string cur = Sc.Layout.TabId;

            // 탭 고르기: 격자 버튼 + 지금 탭 이름 (4/5/6/8버튼은 없앴어요)
            if (tabNameAt < 0 || tabNameId != cur || InputHook.Now < tabNameAt || InputHook.Now - tabNameAt > 0.2) { tabNameHeld = TabName(cur); tabNameId = cur; tabNameAt = InputHook.Now; }
            string curName = tabNameHeld;
            float nameW = Mathf.Min(170, Ui.TextWidth(curName, 12, true) + 16);
            var gr = Ui.R(14, 441 + DY, 39 + nameW, 38);
            Ui.Box(gr, Ui.Group, 8);
            if (Ui.Hover(gr) || pop == Pop.Tabs) Ui.Box(Ui.R(18, 445 + DY, 31 + nameW, 30), Ui.Hex("#232326"), 6);
            Ui.IconAt(Ui.R(25, 452 + DY, 17, 17), "grid", Ui.Icon);
            Ui.TextFit(Ui.R(48, 441 + DY, nameW - 8, 38), curName, 12, Ui.Value, TextAnchor.MiddleLeft, true);
            if (Ui.Click(gr)) { if (pop == Pop.Tabs) ClosePop(); else OpenTabsPopup(gr); }

            Ui.Box(Ui.R(528 + DX, 441 + DY, 175, 38), Ui.Group, 8);
            for (int i = 0; i < Tools.Length; i++)
            {
                var r = Ui.R(532 + DX + i * 34, 445 + DY, 30, 30);
                if (i == 0 || (i == 2 && layerPage && panelOpen)) Ui.Box(r, Ui.ToolActive, 6);
                else if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#28282b"), 6);
                Ui.IconAt(Ui.R(538 + DX + i * 34, 451 + DY, 18, 18), Tools[i], Ui.Icon);
                if (Ui.Click(r) && i > 0) ToolClick(i, r);
            }
            var sl = Ui.R(712 + DX, 441 + DY, 39, 38);
            Ui.Box(sl, Ui.Group, 8);
            if (pop == Pop.NoteSettings) Ui.Box(Ui.R(716 + DX, 445 + DY, 31, 30), Ui.ToolActive, 6);
            Ui.IconAt(Ui.R(722 + DX, 451 + DY, 18, 18), "sliders", Ui.Icon);
            if (Ui.Click(sl)) { pop = Pop.NoteSettings; popRect = Ui.R(560 + DX, 300 + DY, 250, 122); }

            // 폴더: 왼쪽 = 저장, 오른쪽 ∨ = 불러오기·내보내기 메뉴
            var fo = Ui.R(760 + DX, 441 + DY, 53, 38);
            Ui.Box(fo, Ui.Group, 8);
            var foSave = Ui.R(762 + DX, 443 + DY, 32, 34);
            var foMenu = Ui.R(795 + DX, 443 + DY, 16, 34);
            if (Ui.Hover(foSave)) Ui.Box(foSave, Ui.Hex("#2c2c2f"), 6);
            if (Ui.Hover(foMenu) || pop == Pop.Folder) Ui.Box(foMenu, Ui.Hex("#2c2c2f"), 5);
            Ui.IconAt(Ui.R(769 + DX, 451 + DY, 18, 18), "folder", ov.HasUnsavedEdits ? Ui.Accent : Ui.Icon);
            Ui.Fill(Ui.R(794.5f + DX, 449 + DY, 1, 22), Ui.Hex("#38383b"));
            Ui.IconAt(Ui.R(798.5f + DX, 456 + DY, 9, 9), "chevron", Ui.Dim);
            if (Ui.Click(foSave)) Save();
            if (Ui.Click(foMenu)) { if (pop == Pop.Folder) ClosePop(); else OpenFolderPopup(fo); }

            Ui.Box(Ui.R(822 + DX, 441 + DY, 73, 38), Ui.Group, 8);
            var eye = Ui.R(826 + DX, 445 + DY, 30, 30); var gear = Ui.R(860 + DX, 445 + DY, 30, 30);
            if (Ui.Hover(eye)) Ui.Box(eye, Ui.Hex("#28282b"), 6);
            if (Ui.Hover(gear)) Ui.Box(gear, Ui.Hex("#28282b"), 6);
            Ui.IconAt(Ui.R(832 + DX, 451 + DY, 18, 18), "eye", settings.Visible ? Ui.Icon : Ui.Hex("#5a5a5e"));
            Ui.IconAt(Ui.R(866 + DX, 451 + DY, 18, 18), "gear", Ui.Icon);
            if (Ui.Click(eye)) { settings.Visible = !settings.Visible; Main.SaveSettings(); Toast(settings.Visible ? "게임 화면 키뷰어: 보이기" : "게임 화면 키뷰어: 숨기기"); }
            if (Ui.Click(gear)) RequestClose(true);
        }

        void SwitchTab(string tab, bool canCancel = true)
        {
            CommitEditIfAny();
            CloseSub();
            fontPage = false;
            selKind = -1;
            viewInit = false;
            ov.SwitchTab(tab, canCancel);
        }


        // ── 제목 줄 ──
        void DrawTitle(Event e)
        {
            Ui.Box(Ui.R(0, 0, WW, TitleH + 6), Ui.TitleBg, 10);
            Ui.Fill(Ui.R(0, 20, WW, TitleH - 20), Ui.TitleBg);
            Ui.Fill(Ui.R(0, TitleH, WW, 1), Ui.Line);
            const string Title = "KEY VIEWER";
            float tw = Ui.TextWidth(Title, 11, true);
            float tx = WW / 2 - tw / 2;
            Ui.Text(Ui.R(tx, 7, tw + 4, 16), Title, 11, Ui.TitleText, TextAnchor.MiddleLeft, true);
            if (ov.HasUnsavedEdits) Ui.Text(Ui.R(tx + 6 + tw, 7, 80, 16), "● 저장 안 됨", 10, Ui.Accent, TextAnchor.MiddleLeft);
            var mn = Ui.R(834 + DX, 6, 22, 18); var cl = Ui.R(866 + DX, 6, 22, 18);
            if (Ui.Hover(mn)) Ui.Box(mn, Ui.Hex("#232326"), 4);
            if (Ui.Hover(cl)) Ui.Box(cl, Ui.Hex("#3a1f22"), 4);
            Ui.IconAt(Ui.R(839 + DX, 9, 12, 12), "minus", Ui.TitleText);
            Ui.IconAt(Ui.R(871 + DX, 9, 12, 12), "close", Ui.TitleText);
            if (Ui.Click(mn)) RequestClose(true);        // - = 닫고 UMM 창으로
            else if (Ui.Click(cl)) RequestClose(false); // X = 닫고 게임 화면으로

            var bar = Ui.R(0, 0, WW, TitleH);
            if (e.type == EventType.MouseDown && e.button == 0 && bar.Contains(e.mousePosition) && !Ui.Blocked)
            {
                winDrag = true; winDragStart = e.mousePosition; winOff0 = new Vector2(winOffX, winOffY);
                e.Use();
            }
            else if (winDrag && e.type == EventType.MouseDrag)
            {
                winOffX = winOff0.x + e.mousePosition.x - winDragStart.x;
                winOffY = winOff0.y + e.mousePosition.y - winDragStart.y;
                e.Use();
            }
            else if (winDrag && e.type == EventType.MouseUp) { winDrag = false; e.Use(); }
        }

        // ── 팝업 ──
        void OpenDropdown(Rect r, List<KeyValuePair<string, string>> opts, Action<string> pick, bool icons = false)
        {
            pop = Pop.Dropdown; popIcons = icons;
            // 긴 이름이 있으면 그만큼 넓게 (오른쪽 끝은 그대로, 창 안에서만)
            float need = 0; foreach (var o in opts) need = Mathf.Max(need, (Ui.TextWidth(o.Key, 12, false) + (icons ? 24 + IconGap : 24)) * K);
            need = Mathf.Min(need, Mathf.Min(320 * K, r.xMax - wx - 6 * K));
            if (need > r.width) { r.x = r.xMax - need; r.width = need; }
            popRect = r;
            popOptions = opts;
            popPick = pick;
        }

        void ClosePop()
        {
            if (editId != null && editId.StartsWith("tabname:", StringComparison.Ordinal)) CommitEditIfAny();
            if (pop == Pop.Color) { EndColorEdit(); if (cpPicking) { ScreenPicker.Cancel(); cpPicking = false; } }
            pop = Pop.None;
            popPick = null;
            tabsUnder = false;
        }

        const float IconGap = 25;

        /// <summary>요소 추가 메뉴의 그림 (아래 [+] 메뉴와 빈 곳 오른쪽 클릭 메뉴가 같이 써요).</summary>
        static string AddIcon(string v)
        {
            switch (v)
            {
                case "add": case "key": return "el-key";
                case "addstat": case "stat": return "el-kps";
                case "addgraph": case "graph": return "el-graph";
                case "addknob": case "knob": return "el-knob";
                case "addcursor": case "cursor": return "el-cursor";
                case "addtext": case "text": return "text";
                case "addimage": case "sprite": return "image";
                case "adddraw": case "draw": return "brush";
                case "addcam": case "cam": return "el-cam";
                case "addvideo": case "video": return "el-video";
                case "addmonitor": case "monitor": return "el-monitor";
                case "addpuppet": case "puppet": return "el-puppet";
                default: return "plus";
            }
        }

        void DrawPopup(Event e)
        {
            switch (pop)
            {
                case Pop.Dropdown:
                    {
                        if (tabsUnder) { var keep = popRect; tabsPassive = true; DrawTabsPopup(e); tabsPassive = false; popRect = keep; }
                        Ui.Box(popRect, Ui.Popup, 8, Ui.PopupBorder, 1);
                        float y = popRect.y + 4 * K;
                        for (int i = 0; i < popOptions.Count; i++)
                        {
                            var r = new Rect(popRect.x + 4 * K, y, popRect.width - 8 * K, 28 * K);
                            if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#323236"), 5);
                            float ix = popIcons ? IconGap * K : 0;
                            if (popIcons) Ui.IconAt(new Rect(r.x + 9 * K, r.y + 6 * K, 16 * K, 16 * K), AddIcon(popOptions[i].Value), Ui.Hover(r) ? Color.white : Ui.Icon);
                            Ui.TextFit(new Rect(r.x + 8 * K + ix, r.y, r.width - 12 * K - ix, r.height), popOptions[i].Key, 12, Ui.Value);
                            if (Ui.Click(r)) { var pick = popPick; var v = popOptions[i].Value; ClosePop(); if (pick != null) pick(v); return; }
                            y += 28 * K;
                        }
                        break;
                    }
                case Pop.Color: DrawColorPicker(e); break;
                case Pop.NoteSettings: DrawNoteSettingsPopup(e); break;
                case Pop.Tabs: DrawTabsPopup(e); break;
                case Pop.Folder: DrawFolderPopup(e); break;
                case Pop.CloseConfirm: DrawCloseConfirm(e); break;
                case Pop.BigVideo: DrawBigVideo(e); break;
            }
        }

        void DrawCloseConfirm(Event e)
        {
            Ui.Fill(Ui.R(0, 0, WW, WH), new Color(0, 0, 0, 0.45f));
            var r = Ui.R(WW / 2 - 160, WH / 2 - 70, 320, 140);
            popRect = r;
            Ui.Box(r, Ui.Popup, 10, Ui.PopupBorder, 1);
            Ui.Text(Ui.R(WW / 2 - 145, WH / 2 - 58, 290, 22), "저장하지 못했어요", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            Ui.TextFit(Ui.R(WW / 2 - 145, WH / 2 - 34, 290, 18), saveError ?? "", 12, Ui.Dim);
            var bSave = Ui.R(WW / 2 - 145, WH / 2 + 22, 90, 30);
            var bDiscard = Ui.R(WW / 2 - 47, WH / 2 + 22, 110, 30);
            var bCancel = Ui.R(WW / 2 + 71, WH / 2 + 22, 74, 30);
            Ui.Box(bSave, Ui.Accent, 6);
            Ui.Box(bDiscard, Ui.Pill, 6);
            Ui.Box(bCancel, Ui.Pill, 6);
            Ui.Text(bSave, "다시 저장", 12, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Text(bDiscard, "저장 안 함", 12, Ui.Value, TextAnchor.MiddleCenter);
            Ui.Text(bCancel, "취소", 12, Ui.Value, TextAnchor.MiddleCenter);
            if (Ui.Click(bSave)) { string err; saveError = null; if (ov.SavePreset(out err)) CloseNow(reopenAfterClose); else { pop = Pop.None; Toast(Loc.F("저장하지 못했어요: {0}", err)); } }
            else if (Ui.Click(bDiscard)) { saveError = null; ov.RevertPreset(); CloseNow(reopenAfterClose); }
            else if (Ui.Click(bCancel)) { saveError = null; pop = Pop.None; }
            if (e.type == EventType.MouseDown) e.Use();
        }

        void DrawToast()
        {
            if (toast == null || InputHook.Now > toastUntil) return;
            float w = Mathf.Min(Ui.TextWidth(toast, 12, false) + 28, WW - 16);
            var r = Ui.R(WW / 2 - w / 2, 388 + DY, w, 30);
            Ui.Box(r, Ui.Hex("#2c2c30"), 8, Ui.PopupBorder, 1);
            Ui.TextFit(Ui.R(WW / 2 - w / 2 + 8, 388 + DY, w - 16, 30), toast, 12, Ui.Value, TextAnchor.MiddleCenter);
        }

        void OnDestroy()
        {
            if (IsOpen) { IsOpen = false; InputBlock.SetOpen(false); }
            DestroyPickerTextures();
            DestroyPreviewTextures();
            DestroyPaint();
            if (Instance == this) Instance = null;
        }
    }
}
