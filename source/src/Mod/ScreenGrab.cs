// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>모니터 하나. X·Y·W·H는 실제 픽셀 (배율과 상관없이).</summary>
    public sealed class MonitorInfo
    {
        public string Device;    // \\.\DISPLAY1 (다시 꽂으면 번호가 바뀔 수 있어요)
        public string Id = "";   // 모니터 고유 이름 (모델 + 꽂은 자리)
        public int X, Y, W, H, Number;
        public bool Primary;
    }

    /// <summary>연결된 모니터 목록 (Windows).</summary>
    public static class Monitors
    {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX
        {
            public int Size; public RECT Monitor, Work; public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }
        delegate bool EnumProc(IntPtr mon, IntPtr dc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EnumProc fn, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFOEX mi);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")] static extern bool EnumDisplayDevices(string device, uint i, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);

        /// <summary>이 스레드의 좌표를 실제 픽셀로. 되돌릴 값을 돌려줘요 (옛 윈도우엔 없어서 0).</summary>
        internal static IntPtr RealPixels()
        {
            if (Plat.Mac) return IntPtr.Zero;
            try { return SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch (Exception) { return IntPtr.Zero; }
        }
        internal static void Restore(IntPtr old) { if (old != IntPtr.Zero) try { SetThreadDpiAwarenessContext(old); } catch (Exception) { } }

        static bool Info(IntPtr mon, out MonitorInfo m)
        {
            m = null;
            var mi = new MONITORINFOEX { Size = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            if (!GetMonitorInfo(mon, ref mi)) return false;
            m = new MonitorInfo { Device = mi.Device, X = mi.Monitor.L, Y = mi.Monitor.T, W = mi.Monitor.R - mi.Monitor.L, H = mi.Monitor.B - mi.Monitor.T, Primary = (mi.Flags & 1) != 0 };
            return m.W > 0 && m.H > 0;
        }

        /// <summary>번호는 윈도우 이름(DISPLAY1, 2 …) 순서대로 1부터.</summary>
        public static List<MonitorInfo> List()
        {
            if (Plat.Mac) return MacScreen.List();
            var l = new List<MonitorInfo>();
            IntPtr old = RealPixels();
            try
            {
                EnumProc fn = (mon, dc, rect, data) =>
                {
                    try { MonitorInfo m; if (Info(mon, out m)) l.Add(m); } catch (Exception) { }
                    return true;
                };
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, fn, IntPtr.Zero);
                GC.KeepAlive(fn);
            }
            finally { Restore(old); }
            l.Sort((a, b) => { int c = Digits(a.Device).CompareTo(Digits(b.Device)); return c != 0 ? c : string.CompareOrdinal(a.Device, b.Device); });
            for (int i = 0; i < l.Count; i++) { l[i].Number = i + 1; l[i].Id = IdOf(l[i].Device); }
            return l;
        }

        /// <summary>\\?\DISPLAY#GSM5B09#5&amp;2c5b&amp;0&amp;UID4352#{…} 의 가운데 부분. 모르면 "".</summary>
        static string IdOf(string device)
        {
            try
            {
                var dd = new DISPLAY_DEVICE { Size = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
                if (!EnumDisplayDevices(device, 0, ref dd, 1) || string.IsNullOrEmpty(dd.Id)) return "";
                int a = dd.Id.IndexOf('#'), b = dd.Id.LastIndexOf('#');
                return a >= 0 && b > a ? dd.Id.Substring(a + 1, b - a - 1) : dd.Id;
            }
            catch (Exception) { return ""; }
        }

        /// <summary>저장해 둔 모니터 찾기: 고유 이름이 같은 것 먼저, 없으면 윈도우 이름으로. 없으면 null.</summary>
        public static MonitorInfo Pick(List<MonitorInfo> l, string device, string id)
        {
            var m = string.IsNullOrEmpty(id) ? null : l.Find(x => x.Id == id);
            return m ?? (string.IsNullOrEmpty(device) ? null : l.Find(x => x.Device == device));
        }

        /// <summary>게임 창이 있는 모니터 이름. 모르면 null.</summary>
        public static string OfGame()
        {
            if (Plat.Mac) return null;
            uint me = GetCurrentProcessId(), pid;
            IntPtr w = IntPtr.Zero;
            for (int i = 0; i < 64; i++)
            {
                w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null);
                if (w == IntPtr.Zero) break;
                GetWindowThreadProcessId(w, out pid);
                if (pid == me) return OfWindow(w);
            }
            return OfWindow(GetActiveWindow());
        }

        static int Digits(string s)
        {
            int n = 0, k = 1, i = s != null ? s.Length - 1 : -1;
            for (; i >= 0 && s[i] >= '0' && s[i] <= '9' && k <= 1000000; i--, k *= 10) n += (s[i] - '0') * k;
            return n;
        }

        /// <summary>이 창이 있는 모니터 이름. 모르면 null.</summary>
        public static string OfWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return null;
            MonitorInfo m;
            return Info(MonitorFromWindow(hwnd, 2), out m) ? m.Device : null;
        }
    }

    /// <summary>
    /// 모니터 한 대의 화면을 따로 도는 스레드에서 계속 가져와요 (GDI BitBlt). 보이는 크기에 맞춰 줄여서 넘겨줘요.
    /// 쓰는 쪽(메인 스레드)은 Gate를 잡고 Front를 읽어요. Want를 부르지 않으면 (화면에 안 그려지면) 저절로 쉬어요.
    /// </summary>
    public sealed unsafe class ScreenGrab : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public POINT Pos; }
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public int IsIcon, HotX, HotY; public IntPtr Mask, Color; }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint op);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO ci);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out ICONINFO ii);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr brush, uint flags);

        const uint SRCCOPY = 0x00CC0020;

        public const string NeedAccess = "맥 설정에서 화면 기록을 허용해 주세요\n(개인정보 보호 및 보안 → 화면 기록)";
        public enum Phase { Starting, Running, Missing, Failed }

        public readonly string Device, Id; public readonly bool Cursor;
        public readonly object Gate = new object();
        /// <summary>가장 최근 장면 (BGRA, 아랫줄부터). Gate를 잡고 읽어요.</summary>
        public byte[] Front; public int W, H;
        /// <summary>새 장면마다 올라가요.</summary>
        public volatile int Serial;
        public volatile Phase State = Phase.Starting;
        public string Error;
        /// <summary>한 장면을 가져오는 데 걸린 시간 (ms, 평균).</summary>
        public float CostMs;

        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        volatile bool stop; long usedAt; volatile int fps = 30; float wantW, wantH;
        Thread thread;

        public ScreenGrab(string device, string id, bool cursor) { Device = device; Id = id; Cursor = cursor; }

        public void Start()
        {
            usedAt = clock.ElapsedMilliseconds;
            thread = new Thread(Run) { IsBackground = true, Name = "DMNoteKeyViewer.Screen", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        /// <summary>그리는 쪽에서 매 프레임: 모니터 전체를 이 크기(px)로 볼 거예요.</summary>
        public void Want(float w, float h, int framesPerSecond)
        {
            wantW = w; wantH = h; fps = Math.Max(1, Math.Min(60, framesPerSecond));
            bool slept = clock.ElapsedMilliseconds - Interlocked.Read(ref usedAt) > IdleMs;
            Interlocked.Exchange(ref usedAt, clock.ElapsedMilliseconds);
            if (slept) wake.Set();
        }

        const int IdleMs = 700;

        public void Dispose() { stop = true; wake.Set(); }

        // ── 여기부터는 전용 스레드 ──
        IntPtr screen, mem, bmp, oldBmp, bits; int bw, bh;
        byte[] back; string layout;

        void Run()
        {
            Monitors.RealPixels();
            try
            {
                double next = 0, looked = -1e9; MonitorInfo mon = null; int bad = 0;
                while (!stop)
                {
                    if (clock.ElapsedMilliseconds - Interlocked.Read(ref usedAt) > IdleMs) { wake.WaitOne(500); continue; }
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (now < next - 0.5) { Thread.Sleep(Math.Max(1, (int)(next - now))); continue; }
                    double gap = 1000.0 / fps;
                    next = now - next > gap ? now + gap : next + gap;
                    // 해상도를 바꾸거나 모니터를 뽑을 수 있어서 가끔 다시 봐요
                    if (mon == null || now - looked > 2000)
                    {
                        looked = now;
                        var all = Monitors.List();
                        mon = Monitors.Pick(all, Device, Id);
                        if (mon == null) { State = Phase.Missing; next = now + 1000; continue; }
                        string lay = "";
                        foreach (var m in all) lay += m.X + "," + m.Y + "," + m.W + "," + m.H + ";";
                        if (lay != layout) { layout = lay; Free(); } // 배치가 바뀌면 화면 핸들도 새로
                    }
                    if (Plat.Mac)
                    {
                        if (!MacScreen.Allowed()) { Error = NeedAccess; State = Phase.Failed; next = now + 3000; continue; }
                        int mw, mh;
                        if (!MacScreen.Grab(mon.Device, wantW, wantH, ref back, out mw, out mh)) { if (++bad > 20) { Error = null; State = Phase.Failed; next = now + 3000; } else next = now + 200; continue; }
                        bad = 0;
                        lock (Gate) { var t = Front; Front = back; back = t; W = mw; H = mh; Serial++; }
                        State = Phase.Running;
                        float cost = (float)(clock.Elapsed.TotalMilliseconds - now); CostMs = CostMs <= 0 ? cost : CostMs * 0.9f + cost * 0.1f;
                        next = Math.Max(next, now + cost * 2.5); // 큰 화면이면 장면 수를 줄여서 컴퓨터가 안 버거워지게
                        continue;
                    }
                    if (!Ready(mon)) { if (++bad > 20) { State = Phase.Failed; next = now + 3000; } else next = now + 200; continue; }
                    if (!BitBlt(mem, 0, 0, bw, bh, screen, mon.X, mon.Y, SRCCOPY))
                    {
                        // 잠금 화면·관리자 창 등으로 잠깐 막힐 때가 있어요: 처음부터 다시
                        if (++bad > 20) State = Phase.Failed;
                        Free(); mon = null; next = now + (bad > 20 ? 3000 : 200);
                        continue;
                    }
                    bad = 0;
                    if (Cursor) DrawCursor(mon);
                    GdiFlush();
                    int n = PixelShrink.Factor(bw, bh, wantW, wantH), w = Math.Max(1, bw / n), h = Math.Max(1, bh / n);
                    if (back == null || back.Length != w * h * 4) back = new byte[w * h * 4];
                    fixed (byte* d = back) PixelShrink.Run((byte*)bits, bw * 4, n, d, w, h);
                    lock (Gate) { var t = Front; Front = back; back = t; W = w; H = h; Serial++; }
                    State = Phase.Running;
                    float ms = (float)(clock.Elapsed.TotalMilliseconds - now);
                    CostMs = CostMs <= 0 ? ms : CostMs * 0.9f + ms * 0.1f;
                }
            }
            catch (Exception e) { Error = e.Message; State = Phase.Failed; }
            finally { try { Free(); } catch (Exception) { } }
        }

        /// <summary>모니터 크기에 맞는 그릴 곳을 만들어 둬요.</summary>
        bool Ready(MonitorInfo m)
        {
            if (mem != IntPtr.Zero && bw == m.W && bh == m.H) return true;
            Free();
            screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return false;
            mem = CreateCompatibleDC(screen);
            if (mem == IntPtr.Zero) { Free(); return false; }
            var bi = new BITMAPINFOHEADER { Size = Marshal.SizeOf(typeof(BITMAPINFOHEADER)), Width = m.W, Height = -m.H, Planes = 1, BitCount = 32 }; // 높이가 음수 = 윗줄부터
            bmp = CreateDIBSection(mem, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (bmp == IntPtr.Zero || bits == IntPtr.Zero) { Free(); return false; }
            oldBmp = SelectObject(mem, bmp);
            bw = m.W; bh = m.H;
            return true;
        }

        void Free()
        {
            if (mem != IntPtr.Zero && oldBmp != IntPtr.Zero) SelectObject(mem, oldBmp);
            if (bmp != IntPtr.Zero) DeleteObject(bmp);
            if (mem != IntPtr.Zero) DeleteDC(mem);
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            screen = mem = bmp = oldBmp = bits = IntPtr.Zero; bw = bh = 0;
        }

        IntPtr curOf; int hotX, hotY;

        /// <summary>화면 복사에는 마우스가 안 찍혀서 직접 그려요.</summary>
        void DrawCursor(MonitorInfo m)
        {
            var ci = new CURSORINFO { Size = Marshal.SizeOf(typeof(CURSORINFO)) };
            if (!GetCursorInfo(ref ci) || (ci.Flags & 1) == 0 || ci.Cursor == IntPtr.Zero) return;
            if (ci.Pos.X < m.X - 64 || ci.Pos.Y < m.Y - 64 || ci.Pos.X > m.X + m.W + 64 || ci.Pos.Y > m.Y + m.H + 64) return;
            if (ci.Cursor != curOf)
            {
                ICONINFO ii;
                if (!GetIconInfo(ci.Cursor, out ii)) return;
                hotX = ii.HotX; hotY = ii.HotY; curOf = ci.Cursor;
                if (ii.Mask != IntPtr.Zero) DeleteObject(ii.Mask);
                if (ii.Color != IntPtr.Zero) DeleteObject(ii.Color);
            }
            DrawIconEx(mem, ci.Pos.X - m.X - hotX, ci.Pos.Y - m.Y - hotY, ci.Cursor, 0, 0, 0, IntPtr.Zero, 3);
        }
    }
}
