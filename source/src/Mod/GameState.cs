// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using DMNoteKeyViewer.Core;
using UnityEngine;
using System.Reflection;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 지금 레벨을 플레이 중인지 게임 코드에서 읽어요. 게임 DLL을 참조하지 않고 실행 중에 리플렉션으로 찾아요.
    /// 못 찾으면 Known = false 이고, 그때는 "항상 표시"처럼 동작해요.
    /// </summary>
    public static class GameState
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static bool resolved;
        static MemberInfo ctrlInstance, ctrlGameworld, editorInstance, editorPlayMode;

        public static bool Known { get; private set; }
        public static string Status { get; private set; }

        static void Resolve()
        {
            resolved = true;
            Type ctrl = null, editor = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != "Assembly-CSharp") continue;
                ctrl = asm.GetType("scrController");
                editor = asm.GetType("scnEditor");
                break;
            }
            if (ctrl != null)
            {
                ctrlInstance = Find(ctrl, Static, "instance", "_instance", "Instance");
                ctrlGameworld = Find(ctrl, Inst, "gameworld", "isGameWorld", "gameWorld");
            }
            if (editor != null)
            {
                editorInstance = Find(editor, Static, "instance", "_instance", "Instance");
                editorPlayMode = Find(editor, Inst, "playMode", "isPlaying", "inPlayMode");
            }
            Known = ctrlInstance != null && ctrlGameworld != null;
            Status = Known
                ? "게임 상태 읽기: scrController." + ctrlGameworld.Name + (editorPlayMode != null ? ", scnEditor." + editorPlayMode.Name : " (에디터 플레이 모드는 못 찾음)")
                : Loc.F("게임 상태를 못 읽어서 항상 표시해요 (scrController {0})", Loc.T(ctrl == null ? "없음" : "멤버 못 찾음"));
            Main.Log(Status);
        }

        static MemberInfo Find(Type t, BindingFlags flags, params string[] names)
        {
            for (var type = t; type != null; type = type.BaseType)
                foreach (var n in names)
                {
                    var f = type.GetField(n, flags | BindingFlags.DeclaredOnly);
                    if (f != null) return f;
                    var p = type.GetProperty(n, flags | BindingFlags.DeclaredOnly);
                    if (p != null && p.GetIndexParameters().Length == 0 && p.CanRead) return p;
                }
            return null;
        }

        static object Get(MemberInfo m, object target)
        {
            var f = m as FieldInfo;
            if (f != null) return f.GetValue(target);
            return ((PropertyInfo)m).GetValue(target, null);
        }

        static bool Alive(object o)
        {
            // 파괴된 Unity 오브젝트는 == null 이 참이에요
            if (o is UnityEngine.Object) return (UnityEngine.Object)o != null;
            return o != null;
        }

        /// <summary>레벨 플레이 중이면 true. 에디터에서는 플레이 모드일 때만. 못 읽으면 true.</summary>
        static int cachedFrame = -1;
        static bool cachedPlaying;

        /// <summary>한 프레임에 한 번만 확인해요 (리플렉션이라 여러 번 부르면 아까워요).</summary>
        public static bool IsPlaying()
        {
            int f = Time.frameCount;
            if (f == cachedFrame) return cachedPlaying;
            cachedPlaying = IsPlayingNow();
            cachedFrame = f;
            return cachedPlaying;
        }

        static bool IsPlayingNow()
        {
            if (!resolved) Resolve();
            if (!Known) return true;
            try
            {
                object c = Get(ctrlInstance, null);
                if (!Alive(c)) return false;
                if (!(Get(ctrlGameworld, c) is bool) || !(bool)Get(ctrlGameworld, c)) return false;
                if (editorInstance != null && editorPlayMode != null)
                {
                    object e = Get(editorInstance, null);
                    if (Alive(e))
                    {
                        object pm = Get(editorPlayMode, e);
                        if (pm is bool && !(bool)pm) return false;
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}
