// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 키 리미터: 키뷰어에 있는 키만 얼불춤 판정에 들어가게 해요.
    /// 얼불춤 자체의 키 제한(Persistence.keyLimiterKeys)을 쓰는 동안만 키뷰어 키 목록으로 바꿔 끼워요.
    /// 게임 설정 파일은 바꾸지 않아요 (끄면 원래 목록 그대로). 플레이 중(일시정지 아님)에만 적용되는 것도 게임 규칙 그대로.
    /// </summary>
    public static class KeyLimiter
    {
        static Harmony harmony;
        static bool tried;
        static object limiterSetting;            // Persistence.keyLimiterKeys
        static HashSet<KeyCode> unityKeys;       // null = 끼우지 않음
        static HashSet<ushort> asyncKeys;
        static string lastSig;
        public static string Status = "";

        public static bool Active { get { return unityKeys != null; } }

        static void Install()
        {
            if (tried) return;
            tried = true;
            try
            {
                var ks = AccessTools.TypeByName("KeysSetting");
                var pers = AccessTools.TypeByName("Persistence");
                if (ks == null || pers == null) { Status = "이 얼불춤 버전에선 키 제한을 못 찾았어요"; return; }
                var f = AccessTools.Field(pers, "keyLimiterKeys");
                limiterSetting = f != null ? f.GetValue(null) : null;
                harmony = new Harmony(Main.Mod.Info.Id + ".keylimiter");
                var self = typeof(KeyLimiter);
                var gu = AccessTools.PropertyGetter(ks, "unityKeysCache");
                var ga = AccessTools.PropertyGetter(ks, "asyncKeysCache");
                if (gu != null) harmony.Patch(gu, postfix: new HarmonyMethod(self.GetMethod("UnityPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                if (ga != null) harmony.Patch(ga, postfix: new HarmonyMethod(self.GetMethod("AsyncPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                Status = "";
            }
            catch (Exception e) { Status = "키 리미터를 못 걸었어요: " + e.Message; Main.Log(Status); }
        }

        /// <summary>매 프레임 (가벼움): 켜져 있으면 키 목록을 맞춰요.</summary>
        public static void Sync(bool enabled, IEnumerable<string> labels)
        {
            var list = enabled && labels != null ? new List<string>(labels) : null;
            if (list == null || list.Count == 0) { unityKeys = null; asyncKeys = null; lastSig = null; return; }
            list.Sort(StringComparer.Ordinal);
            string sig = string.Join("|", list.ToArray());
            if (sig == lastSig) return;
            lastSig = sig;
            Install();
            var u = new HashSet<KeyCode>();
            foreach (var l in list) { KeyCode k; if (ToUnity(l, out k)) u.Add(k); }
            var a = new HashSet<ushort>();
            try
            {
                var mapper = AccessTools.TypeByName("SkyHook.SkyHookKeyMapper");
                var toLabel = mapper != null ? AccessTools.Method(mapper, "UnityKeyToSkyHookKey") : null;
                var toNative = mapper != null ? AccessTools.Method(mapper, "KeyLabelToNativeKeyCode") : null;
                if (toLabel != null && toNative != null)
                    foreach (var k in u)
                    {
                        if (k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6) continue;
                        var lab = toLabel.Invoke(null, new object[] { k });
                        a.Add(Convert.ToUInt16(toNative.Invoke(null, new[] { lab })));
                    }
            }
            catch (Exception e) { Main.Log("키 리미터 비동기 키 변환 실패: " + e.Message); }
            a.Add(0xFFFE); // 비어 있으면 게임이 '제한 없음'으로 봐요 → 없는 키 하나
            if (u.Count == 0) u.Add(KeyCode.None);
            unityKeys = u; asyncKeys = a;
        }

        static void UnityPostfix(object __instance, ref HashSet<KeyCode> __result)
        {
            if (unityKeys != null && ReferenceEquals(__instance, limiterSetting)) __result = unityKeys;
        }

        static void AsyncPostfix(object __instance, ref HashSet<ushort> __result)
        {
            if (asyncKeys != null && ReferenceEquals(__instance, limiterSetting)) __result = asyncKeys;
        }

        static readonly Dictionary<string, KeyCode> Named = new Dictionary<string, KeyCode>
        {
            { "LEFT ALT", KeyCode.LeftAlt }, { "RIGHT ALT", KeyCode.RightAlt }, { "21", KeyCode.RightAlt },
            { "LEFT SHIFT", KeyCode.LeftShift }, { "RIGHT SHIFT", KeyCode.RightShift },
            { "LEFT CTRL", KeyCode.LeftControl }, { "RIGHT CTRL", KeyCode.RightControl }, { "25", KeyCode.RightControl },
            { "BACKSPACE", KeyCode.Backspace }, { "TAB", KeyCode.Tab }, { "RETURN", KeyCode.Return }, { "NUMPAD RETURN", KeyCode.KeypadEnter },
            { "ESCAPE", KeyCode.Escape }, { "SPACE", KeyCode.Space }, { "PAGE UP", KeyCode.PageUp }, { "PAGE DOWN", KeyCode.PageDown },
            { "HOME", KeyCode.Home }, { "END", KeyCode.End }, { "LEFT ARROW", KeyCode.LeftArrow }, { "UP ARROW", KeyCode.UpArrow },
            { "RIGHT ARROW", KeyCode.RightArrow }, { "DOWN ARROW", KeyCode.DownArrow }, { "PRINT SCREEN", KeyCode.Print },
            { "INS", KeyCode.Insert }, { "DELETE", KeyCode.Delete }, { "91", KeyCode.LeftWindows }, { "LEFT WINDOWS", KeyCode.LeftWindows },
            { "92", KeyCode.RightWindows }, { "RIGHT WINDOWS", KeyCode.RightWindows }, { "COMMA", KeyCode.Comma }, { "DOT", KeyCode.Period },
            { "PERIOD", KeyCode.Period }, { "FORWARD SLASH", KeyCode.Slash }, { "SEMICOLON", KeyCode.Semicolon }, { "QUOTE", KeyCode.Quote },
            { "SQUARE BRACKET OPEN", KeyCode.LeftBracket }, { "BACKSLASH", KeyCode.Backslash }, { "SQUARE BRACKET CLOSE", KeyCode.RightBracket },
            { "SECTION", KeyCode.BackQuote }, { "GRAVE", KeyCode.BackQuote }, { "NUMPAD PLUS", KeyCode.KeypadPlus }, { "NUMPAD MINUS", KeyCode.KeypadMinus },
            { "NUMPAD DELETE", KeyCode.KeypadPeriod }, { "DECIMAL", KeyCode.KeypadPeriod }, { "NUMPAD DIVIDE", KeyCode.KeypadDivide },
            { "NUMPAD MULTIPLY", KeyCode.KeypadMultiply }, { "NUM LOCK", KeyCode.Numlock }, { "SCROLL LOCK", KeyCode.ScrollLock },
            { "CAPS LOCK", KeyCode.CapsLock }, { "EQUALS", KeyCode.Equals }, { "MINUS", KeyCode.Minus }, { "CONTEXT MENU", KeyCode.Menu },
            { "PAUSE", KeyCode.Pause }, { "MOUSE1", KeyCode.Mouse0 }, { "MOUSE2", KeyCode.Mouse1 }, { "MOUSE3", KeyCode.Mouse2 },
            { "MOUSE4", KeyCode.Mouse3 }, { "MOUSE5", KeyCode.Mouse4 },
        };

        public static bool ToUnity(string label, out KeyCode k)
        {
            k = KeyCode.None;
            if (string.IsNullOrEmpty(label)) return false;
            if (Plat.Mac && (label == "91" || label == "LEFT WINDOWS")) { k = KeyCode.LeftCommand; return true; }
            if (Plat.Mac && (label == "92" || label == "RIGHT WINDOWS")) { k = KeyCode.RightCommand; return true; }
            if (Named.TryGetValue(label, out k)) return true;
            if (label.Length == 1 && label[0] >= 'A' && label[0] <= 'Z') { k = (KeyCode)((int)KeyCode.A + (label[0] - 'A')); return true; }
            if (label.Length == 1 && label[0] >= '0' && label[0] <= '9') { k = (KeyCode)((int)KeyCode.Alpha0 + (label[0] - '0')); return true; }
            if (label.StartsWith("NUMPAD ", StringComparison.Ordinal) && label.Length == 8 && char.IsDigit(label[7])) { k = (KeyCode)((int)KeyCode.Keypad0 + (label[7] - '0')); return true; }
            int f;
            if (label.Length >= 2 && label[0] == 'F' && int.TryParse(label.Substring(1), out f) && f >= 1 && f <= 15) { k = (KeyCode)((int)KeyCode.F1 + f - 1); return true; }
            return false;
        }
    }
}
