// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 편집 창 코드를 미리 기계어로 바꿔 둬요 (다른 스레드에서, 게임 켜고 잠시 뒤).
    /// 안 하면 편집 창을 처음 열 때 수백 개 메서드를 그 자리에서 컴파일하느라 잠깐 멈춰요.
    /// </summary>
    public static class PreJit
    {
        static bool started;

        public static void Start()
        {
            if (started) return;
            started = true;
            new Thread(Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "DMNoteKeyViewer.PreJit" }.Start();
        }

        static void Run()
        {
            try
            {
                Thread.Sleep(8000); // 게임 켜는 동안은 피해요
                try { Ui.PrewarmIcons(); } catch (Exception) { }
                int n = 0;
                foreach (var t in typeof(PreJit).Assembly.GetTypes())
                {
                    if (t.IsGenericTypeDefinition || t.IsInterface) continue;
                    // 편집 창·글자·그리기 쪽만 (게임 화면 쪽은 이미 쓰고 있어요)
                    string full = t.FullName ?? "";
                    if (full.IndexOf("EditorWindow", StringComparison.Ordinal) < 0 && full.IndexOf("Ui", StringComparison.Ordinal) < 0
                        && full.IndexOf("FileText", StringComparison.Ordinal) < 0 && full.IndexOf("ScreenPicker", StringComparison.Ordinal) < 0
                        && full.IndexOf("FontLib", StringComparison.Ordinal) < 0 && full.IndexOf("InputBlock", StringComparison.Ordinal) < 0
                        && full.IndexOf("Paint", StringComparison.Ordinal) < 0 && full.IndexOf("Bucket", StringComparison.Ordinal) < 0 && full.IndexOf("Shortcuts", StringComparison.Ordinal) < 0) continue; // 그림판도
                    foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (m.IsAbstract || m.ContainsGenericParameters || (m.GetMethodBody() == null)) continue;
                        try { RuntimeHelpers.PrepareMethod(m.MethodHandle); n++; } catch (Exception) { }
                        if ((n & 31) == 0) Thread.Sleep(1);
                    }
                    foreach (var c in t.GetConstructors(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        try { RuntimeHelpers.PrepareMethod(c.MethodHandle); } catch (Exception) { }
                }
                Main.Log("편집 창 미리 준비: " + n + "개");
            }
            catch (Exception e) { Main.Log("편집 창 미리 준비 실패: " + e.Message); }
        }
    }
}
