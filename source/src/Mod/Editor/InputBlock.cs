// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 편집 화면이 떠 있는 동안 얼불춤이 키보드·마우스를 하나도 인식하지 않게 막아요.
    /// 1) 게임 입력 통로 RDInput (메인 키·방향·확인·취소…), 입력 종류별 클래스(RDInputType_*), 비동기 키보드
    /// 2) UnityEngine.Input (게임 곳곳에서 직접 읽는 GetKey·GetKeyDown·마우스·휠…)
    /// 3) 레벨 에디터 단축키·마우스 (scnEditor)
    /// 4) uGUI EventSystem 잠깐 끄기 (클릭이 뚫고 들어가지 않게)
    /// 편집 창 자체는 IMGUI 이벤트(Event.current)와 저수준 훅을 써서 영향이 없어요.
    /// </summary>
    public static class InputBlock
    {
        static Harmony harmony;
        static bool open;
        static UnityEngine.EventSystems.EventSystem disabledEs;
        static int patched, failed;

        public static bool IsBlocking { get { return open; } }

        struct Job { public MethodBase M; public string Pre, Post; }
        static System.Collections.Generic.List<Job> jobs;
        static int jobIdx;
        static bool logged;

        /// <summary>편집 창을 열 때: 남은 패치를 다 걸어요 (보통은 미리 조금씩 걸어 둬서 남은 게 없어요).</summary>
        public static void Install()
        {
            Collect();
            RunJobs(int.MaxValue);
        }

        /// <summary>
        /// 매 프레임: 플레이 중이 아닐 때 한 프레임에 하나씩 미리 걸어 둬요.
        /// 한 번에 147개를 걸면 편집 창을 열 때 잠깐 멈춰서요. 걸어 둔 패치는 닫혀 있으면 아무것도 안 해요.
        /// </summary>
        public static void Tick()
        {
            if (jobs != null && jobIdx >= jobs.Count) return;
            if (Time.realtimeSinceStartup < 20f || GameState.IsPlaying()) return;
            Collect();
            RunJobs(1);
        }

        static void RunJobs(int max)
        {
            while (jobIdx < jobs.Count && max-- > 0)
            {
                var j = jobs[jobIdx++];
                DoPatch(j.M, j.Pre, j.Post);
            }
            if (jobIdx >= jobs.Count && !logged)
            {
                logged = true;
                Main.Log("입력 막기 준비: " + patched + "개" + (failed > 0 ? " (실패 " + failed + ")" : ""));
            }
        }

        static void Collect()
        {
            if (jobs != null) return;
            jobs = new System.Collections.Generic.List<Job>();
            jobIdx = 0; logged = false;
            harmony = new Harmony(Main.Mod.Info.Id);
            patched = failed = 0;

            // 레벨 에디터
            var editor = AccessTools.TypeByName("scnEditor");
            if (editor != null)
            {
                Patch(AccessTools.PropertyGetter(editor, "userIsEditingAnInputField"), null, "TruePostfix");
                Patch(AccessTools.Method(editor, "HandleMouseActions"), "SkipPrefix", null);
                Patch(AccessTools.Method(editor, "HandleKeyboardActions"), "SkipPrefix", null);
            }

            // 게임 입력 통로
            var rd = AccessTools.TypeByName("RDInput");
            if (rd != null) PatchAllReaders(rd, true);
            foreach (var name in new[] { "RDInputType", "RDInputType_Keyboard", "RDInputType_AsyncKeyboard", "RDInputType_Mouse", "RDInputType_Joystick" })
            {
                var t = AccessTools.TypeByName(name);
                if (t != null) PatchAllReaders(t, false);
            }

            // Unity 입력 (직접 읽는 곳)
            var inp = typeof(Input);
            foreach (var m in inp.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                switch (m.Name)
                {
                    case "GetKey": case "GetKeyDown": case "GetKeyUp":
                    case "GetMouseButton": case "GetMouseButtonDown": case "GetMouseButtonUp":
                    case "GetButton": case "GetButtonDown": case "GetButtonUp":
                    case "get_anyKey": case "get_anyKeyDown":
                    case "GetAxis": case "GetAxisRaw":
                    case "get_mouseScrollDelta": case "get_inputString":
                        PatchReturn(m);
                        break;
                }
            }
        }

        /// <summary>입력 값을 돌려주는 메서드는 모두 '아무것도 안 눌림'으로.</summary>
        static void PatchAllReaders(Type t, bool statics)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly | (statics ? BindingFlags.Static : BindingFlags.Instance | BindingFlags.Static);
            foreach (var m in t.GetMethods(flags))
            {
                if (m.IsAbstract || m.IsGenericMethodDefinition || m.ContainsGenericParameters) continue;
                if (m.Name.StartsWith("set_", StringComparison.Ordinal) || m.Name == "Setup" || m.Name == "SetMapping" || m.Name == "Reinitialize" || m.Name == "ReassignControllers"
                    || m.Name == "Update" || m.Name.Contains("Async") || m.Name.Contains("Warn") || m.Name == "OnSceneChanged"
                    || m.Name == "get_isActive" || m.Name == "get_controller" || m.Name == "get_isPlaying" || m.Name == "get_isCLS"
                    || m.Name == "get_position" || m.Name == "GetPosition" || m.Name == "get_mouseInWindow" || m.Name == "get_useKeyLimiter")
                    continue;
                var rt = m.ReturnType;
                if (rt == typeof(bool) || rt == typeof(int) || rt == typeof(float) || rt == typeof(Vector2)) PatchReturn(m);
                else if (rt == typeof(void))
                {
                    // GetStateKeys / GetMainPressKeys / GetMainHeldKeys / GetSpecialInput: 채운 목록 비우기
                    var ps = m.GetParameters();
                    if (ps.Length >= 1 && typeof(IList).IsAssignableFrom(ps[0].ParameterType)) Patch(m, null, "ClearListPostfix");
                }
            }
        }

        static void PatchReturn(MethodInfo m)
        {
            var rt = m.ReturnType;
            if (rt == typeof(bool)) Patch(m, "FalsePrefix", null);
            else if (rt == typeof(int)) Patch(m, "ZeroIntPrefix", null);
            else if (rt == typeof(float)) Patch(m, "ZeroFloatPrefix", null);
            else if (rt == typeof(Vector2)) Patch(m, "ZeroVecPrefix", null);
            else if (rt == typeof(string)) Patch(m, "EmptyStringPrefix", null);
        }

        static void Patch(MethodBase original, string prefix, string postfix)
        {
            if (original == null) return;
            jobs.Add(new Job { M = original, Pre = prefix, Post = postfix });
        }

        static void DoPatch(MethodBase original, string prefix, string postfix)
        {
            try
            {
                var self = typeof(InputBlock);
                harmony.Patch(original,
                    prefix != null ? new HarmonyMethod(self.GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)) : null,
                    postfix != null ? new HarmonyMethod(self.GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic)) : null);
                patched++;
            }
            catch (Exception e)
            {
                failed++;
                if (failed <= 5) Main.Log("입력 막기 패치 실패 " + original.DeclaringType.Name + "." + original.Name + ": " + e.Message);
            }
        }

        public static void Uninstall()
        {
            editorOpen = loadingOpen = false;
            Apply(false);
            if (harmony != null) { harmony.UnpatchAll(harmony.Id); harmony = null; }
            jobs = null; jobIdx = 0;
        }

        static bool editorOpen, loadingOpen;

        /// <summary>편집 창이 열려 있는 동안.</summary>
        public static void SetOpen(bool value) { editorOpen = value; Apply(editorOpen || loadingOpen || dialogOpen); }

        /// <summary>프리셋 불러오는 화면이 떠 있는 동안 (처음이면 패치도 해요).</summary>
        public static void SetLoading(bool value)
        {
            // 불러오는 화면은 패치 없이 막아요 (UI 클릭 막기만). 패치를 걸었다 풀면 그때 잠깐 멈춰서요.
            loadingOpen = value;
            Apply(editorOpen || loadingOpen || dialogOpen);
        }

        /// <summary>가운데 알림 창(UpdatePrompt)이 떠 있는 동안. 불러오는 화면처럼 패치는 새로 안 걸어요.</summary>
        public static void SetDialog(bool value) { dialogOpen = value; Apply(editorOpen || loadingOpen || dialogOpen); }
        static bool dialogOpen;

        static void Apply(bool value)
        {
            if (open == value) return;
            open = value;
            try
            {
                if (value)
                {
                    var es = UnityEngine.EventSystems.EventSystem.current;
                    if (es != null && es.enabled) { es.enabled = false; disabledEs = es; }
                }
                else if (disabledEs != null)
                {
                    disabledEs.enabled = true;
                    disabledEs = null;
                }
            }
            catch (Exception) { }
        }

        static void TruePostfix(ref bool __result) { if (open) __result = true; }
        static bool SkipPrefix() { return !open; }
        internal static bool Own; // 우리가 직접 읽는 중 (맥: Unity 입력으로 키를 읽어서)
        static bool FalsePrefix(ref bool __result) { if (!open || Own) return true; __result = false; return false; }
        static bool ZeroIntPrefix(ref int __result) { if (!open) return true; __result = 0; return false; }
        static bool ZeroFloatPrefix(ref float __result) { if (!open) return true; __result = 0f; return false; }
        static bool ZeroVecPrefix(ref Vector2 __result) { if (!open) return true; __result = Vector2.zero; return false; }
        static bool EmptyStringPrefix(ref string __result) { if (!open) return true; __result = ""; return false; }
        static void ClearListPostfix(object __0) { if (open) { var l = __0 as IList; if (l != null) l.Clear(); } } // __args는 호출마다 배열을 만들어서 안 써요
    }
}
