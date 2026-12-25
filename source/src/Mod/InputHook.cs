// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 게임 창 포커스와 상관없이 키·마우스 입력을 읽어요.
    /// 기본: 저수준 훅(WH_KEYBOARD_LL / WH_MOUSE_LL)을 전용 스레드에서. 실패하면 GetAsyncKeyState 폴링.
    /// </summary>
    public sealed class InputHook : IDisposable
    {
        public static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static double Now { get { return Clock.Elapsed.TotalSeconds; } }

        delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
        [DllImport("user32.dll")]
        static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        [StructLayout(LayoutKind.Sequential)]
        struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX, ptY;
        }

        const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
        const uint WM_QUIT = 0x12;
        const uint LLKHF_EXTENDED = 0x01, LLKHF_INJECTED = 0x10, LLKHF_UP = 0x80;

        // 콜백이 GC로 사라지지 않게 필드로 들고 있어요
        HookProc kbProc;
        IntPtr kbHook = IntPtr.Zero, msHook = IntPtr.Zero;
        Thread thread;
        uint threadId;
        volatile bool hookReady, hookFailed;

        readonly object gate = new object();
        List<InputEvent> pending = new List<InputEvent>(), spare = new List<InputEvent>();
        // 눌린 물리 키 → 누를 때의 라벨 (뗄 때 같은 라벨을 떼요)
        readonly Dictionary<ulong, string[]> downKeys = new Dictionary<ulong, string[]>();
        readonly bool[] mouseDown = new bool[6];

        // 폴링 모드
        readonly bool[] polled = new bool[256];
        bool pollKeyboard, pollMouse;

        public string Status { get; private set; }

        MacInput mac; bool macGlobal;

        /// <summary>맥에서 권한을 준 뒤 다시 켜 보기.</summary>
        public void RetryMac() { if (mac != null) mac.Start(); }

        public void Start()
        {
            if (Plat.Mac)
            {
                mac = new MacInput((labels, down, t) => { lock (gate) pending.Add(new InputEvent { Labels = labels, Down = down, Time = t }); });
                Status = "폴링 (맥)";
                mac.Start();
                return;
            }
            Status = "시작 중";
            thread = new Thread(Run) { IsBackground = true, Name = "DMNoteKeyViewer.InputHook" };
            thread.Start();
            // 훅 결과를 잠깐 기다려요 (최대 1초)
            var sw = Stopwatch.StartNew();
            while (!hookReady && !hookFailed && sw.ElapsedMilliseconds < 1000) Thread.Sleep(5);
            if (!hookReady)
            {
                pollKeyboard = true;
                pollMouse = true;
                Status = "폴링 (훅 실패)";
            }
        }

        void Run()
        {
            try
            {
                threadId = GetCurrentThreadId();
                kbProc = KeyboardProc;
                IntPtr mod = GetModuleHandle("user32.dll");
                kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, kbProc, mod, 0);
                // 마우스는 훅을 걸지 않고 매 프레임 버튼만 읽어요:
                // 마우스 훅은 커서가 움직일 때마다 불려서, 모드가 잠깐 멈추면(GC 등) 윈도우 전체 마우스가 같이 끊길 수 있어요.
                if (kbHook == IntPtr.Zero) { hookFailed = true; return; }
                pollMouse = true;
                Status = "키보드 훅 + 마우스 폴링";
                hookReady = true;
                MSG msg;
                while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { }
            }
            catch (Exception)
            {
                hookFailed = true;
            }
            finally
            {
                if (kbHook != IntPtr.Zero) UnhookWindowsHookEx(kbHook);
                if (msHook != IntPtr.Zero) UnhookWindowsHookEx(msHook);
                kbHook = msHook = IntPtr.Zero;
            }
        }

        IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    uint vk = (uint)Marshal.ReadInt32(lParam, 0);
                    uint scan = (uint)Marshal.ReadInt32(lParam, 4);
                    uint flags = (uint)Marshal.ReadInt32(lParam, 8);
                    bool up = (flags & LLKHF_UP) != 0;
                    bool injected = (flags & LLKHF_INJECTED) != 0;
                    if (!KeyLabels.ShouldSkip(vk, scan, injected))
                        OnKey(vk, scan, flags, !up, Now);
                }
                catch (Exception) { }
            }
            return CallNextHookEx(kbHook, nCode, wParam, lParam);
        }

        void OnKey(uint vk, uint scan, uint flags, bool down, double t)
        {
            ulong id = ((ulong)scan << 32) | ((ulong)(flags & LLKHF_EXTENDED) << 31) | vk;
            lock (gate)
            {
                string[] labels;
                if (down)
                {
                    if (downKeys.ContainsKey(id)) return; // 반복 입력
                    labels = KeyLabels.Build(vk, scan, flags);
                    downKeys[id] = labels;
                }
                else
                {
                    if (!downKeys.TryGetValue(id, out labels)) return;
                    downKeys.Remove(id);
                }
                pending.Add(new InputEvent { Labels = labels, Down = down, Time = t });
            }
        }

        IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    int btn = -1; bool down = false;
                    switch (msg)
                    {
                        case 0x201: btn = 1; down = true; break;
                        case 0x202: btn = 1; break;
                        case 0x204: btn = 2; down = true; break;
                        case 0x205: btn = 2; break;
                        case 0x207: btn = 3; down = true; break;
                        case 0x208: btn = 3; break;
                        case 0x20B:
                        case 0x20C:
                            int data = Marshal.ReadInt32(lParam, 8);
                            int x = (data >> 16) & 0xFFFF;
                            btn = x == 1 ? 4 : (x == 2 ? 5 : -1);
                            down = msg == 0x20B;
                            break;
                    }
                    if (btn > 0) OnMouse(btn, down, Now);
                }
                catch (Exception) { }
            }
            return CallNextHookEx(msHook, nCode, wParam, lParam);
        }

        internal static readonly string[][] MouseLabels = { new[] { "MOUSE0" }, new[] { "MOUSE1" }, new[] { "MOUSE2" }, new[] { "MOUSE3" }, new[] { "MOUSE4" }, new[] { "MOUSE5" }, new[] { "MOUSE6" }, new[] { "MOUSE7" } };

        void OnMouse(int btn, bool down, double t)
        {
            lock (gate)
            {
                if (mouseDown[btn] == down) return;
                mouseDown[btn] = down;
                pending.Add(new InputEvent { Labels = MouseLabels[btn], Down = down, Time = t });
            }
        }

        /// <summary>메인 스레드에서 매 프레임: 쌓인 이벤트를 꺼내요.</summary>
        public List<InputEvent> Drain()
        {
            if (mac != null)
            {
                mac.Tick();
                if (mac.Global != macGlobal) { macGlobal = mac.Global; Status = macGlobal ? "이벤트 탭 (맥)" : "폴링 (맥)"; }
            }
            else if (pollKeyboard || pollMouse) Poll();
            List<InputEvent> got;
            lock (gate)
            {
                if (pending.Count == 0) return null;
                // 두 목록을 번갈아 써요 (매 프레임 새 목록을 안 만들게). 받은 목록은 다음 Drain 전까지만 써 주세요.
                got = pending;
                spare.Clear();
                pending = spare;
                spare = got;
            }
            return got;
        }

        void Poll()
        {
            double t = Now;
            for (int vk = 1; vk < 256; vk++)
            {
                bool isMouse = vk == 1 || vk == 2 || vk == 4 || vk == 5 || vk == 6;
                if (isMouse ? !pollMouse : !pollKeyboard) continue;
                if (vk == 3) continue;
                bool down = (GetAsyncKeyState(vk) & 0x8000) != 0;
                if (down == polled[vk]) continue;
                polled[vk] = down;
                var labels = KeyLabels.ForPolledVk((uint)vk);
                if (labels == null) continue;
                lock (gate) pending.Add(new InputEvent { Labels = labels, Down = down, Time = t });
            }
        }

        public void Dispose()
        {
            if (mac != null) { mac.Dispose(); mac = null; }
            if (thread != null && hookReady) PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            thread = null;
        }
    }
}
