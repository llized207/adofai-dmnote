// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 모니터 전체 스포이트 (Windows). 따로 도는 스레드에 마우스 훅을 걸어
    /// 아무 데나 왼쪽 클릭하면 그 자리 화면 색을 읽고, 그 클릭은 다른 창에 안 가게 막아요.
    /// 오른쪽 클릭이나 Esc는 취소.
    /// </summary>
    public static class ScreenPicker
    {
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);

        const int WH_MOUSE_LL = 14;
        const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;

        static readonly object gate = new object();
        static Thread thread;
        static volatile bool running, stopReq;
        static volatile int state;          // 0 고르는 중, 1 골랐음, 2 취소
        static volatile bool swallowUp;     // 누른 뒤 떼는 것도 막기
        static volatile int swallowUpMsg;
        static Color32 picked, live;
        static bool liveOk;
        static HookProc procRef;            // GC 안 되게
        static bool prevBg, bgSet, delivered;

        public static bool Active { get { return running || MacPicker.Running; } }

        /// <summary>맥: 고르는 클릭이 편집 창으로 새지 않게 (윈도우는 훅이 막아요).</summary>
        public static void Swallow(Event e) { if (MacPicker.Running && (e.isMouse || e.type == EventType.ScrollWheel) && e.type != EventType.MouseMove) e.Use(); }

        /// <summary>지금 커서 아래 색 (고르는 중 미리보기).</summary>
        public static bool Live(out Color32 c) { lock (gate) { c = live; return liveOk; } }

        public static bool Start()
        {
            if (!Plat.Mac && Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) return false;
            if (running || MacPicker.Running) return true;
            state = 0; delivered = false; stopReq = false; swallowUp = false; liveOk = false;
            if (Plat.Mac) return MacPicker.Start(c => { lock (gate) { live = c; liveOk = true; } }, c => { if (c.HasValue) { lock (gate) picked = c.Value; state = 1; } else state = 2; }, () => stopReq);
            if (!bgSet) { prevBg = Application.runInBackground; bgSet = true; }
            Application.runInBackground = true;
            running = true;
            thread = new Thread(Run) { IsBackground = true, Name = "DMNote-ScreenPicker" };
            thread.Start();
            return true;
        }

        public static void Cancel()
        {
            if (!Active) return;
            if (state == 0) state = 2;
            stopReq = true;
        }

        /// <summary>메인 스레드에서 매 프레임: 끝났으면 true (고른 색이 있으면 ok=true).</summary>
        public static bool Poll(out Color32 c, out bool ok)
        {
            c = default(Color32); ok = false;
            if (bgSet && !running) { Application.runInBackground = prevBg; bgSet = false; }
            if (state == 0 || delivered) return false;
            int s = state;
            delivered = true;
            if (s == 1) { lock (gate) c = picked; ok = true; }
            return s == 1 || s == 2;
        }

        static bool Sample(int x, int y, out Color32 c)
        {
            c = default(Color32);
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try
            {
                uint v = GetPixel(dc, x, y);
                if (v == 0xFFFFFFFF) return false;
                c = new Color32((byte)(v & 0xFF), (byte)((v >> 8) & 0xFF), (byte)((v >> 16) & 0xFF), 255);
                return true;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        static IntPtr hook;

        static IntPtr Proc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                if (swallowUp && msg == swallowUpMsg) { swallowUp = false; stopReq = true; return (IntPtr)1; }
                if (state == 0 && !stopReq)
                {
                    if (msg == WM_LBUTTONDOWN)
                    {
                        var info = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
                        POINT p; if (!GetCursorPos(out p)) p = info.pt;
                        Color32 c;
                        if (Sample(p.X, p.Y, out c)) { lock (gate) picked = c; state = 1; }
                        else state = 2;
                        swallowUp = true; swallowUpMsg = WM_LBUTTONUP;
                        return (IntPtr)1;
                    }
                    if (msg == WM_RBUTTONDOWN)
                    {
                        state = 2;
                        swallowUp = true; swallowUpMsg = WM_RBUTTONUP;
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(hook, code, w, l);
        }

        static void Run()
        {
            try
            {
                try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch (Exception) { } // 모니터별 DPI: 실제 픽셀 좌표
                procRef = Proc;
                hook = SetWindowsHookEx(WH_MOUSE_LL, procRef, GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) { state = 2; return; }
                var last = DateTime.UtcNow.AddSeconds(-1);
                var deadline = DateTime.MaxValue;
                while (true)
                {
                    MSG m;
                    while (PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessage(ref m); }
                    if (stopReq && !swallowUp) break;
                    // 누른 뒤 떼는 걸 못 받아도 잠시 뒤엔 끝내요
                    if (state != 0 || stopReq) { if (deadline == DateTime.MaxValue) deadline = DateTime.UtcNow.AddSeconds(1.5); if (DateTime.UtcNow > deadline) break; }
                    if (state == 0 && (GetAsyncKeyState(0x1B) & 0x8000) != 0) { state = 2; stopReq = true; }
                    if (state == 0 && (DateTime.UtcNow - last).TotalMilliseconds > 40)
                    {
                        last = DateTime.UtcNow;
                        POINT p; Color32 c;
                        if (GetCursorPos(out p) && Sample(p.X, p.Y, out c)) lock (gate) { live = c; liveOk = true; }
                    }
                    Thread.Sleep(4);
                }
            }
            catch (Exception ex) { Debug.Log("[DMNote] 스포이트 오류: " + ex.Message); if (state == 0) state = 2; }
            finally
            {
                if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
                running = false;
            }
        }
    }
}
