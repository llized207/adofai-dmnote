// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;

namespace DMNoteKeyViewer
{
    /// <summary>커서 트래커용: 화면 전체 기준 커서 위치 (게임 창 밖이어도).</summary>
    public static class CursorInput
    {
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);

        static bool have, failed;
        static int lastX, lastY;

        /// <summary>dx·dy = 지난번부터 움직인 양, u·v = 주 모니터 안 비율. 못 읽으면 false.</summary>
        public static bool Read(out float dx, out float dy, out float u, out float v)
        {
            dx = dy = 0; u = v = -1;
            if (failed) return false;
            try
            {
                POINT p; int w, h;
                if (Plat.Mac) { if (!MacPos(out p, out w, out h)) return false; }
                else { if (!GetCursorPos(out p)) return false; w = GetSystemMetrics(0); h = GetSystemMetrics(1); }
                if (have) { dx = p.X - lastX; dy = p.Y - lastY; }
                lastX = p.X; lastY = p.Y; have = true;
                if (w > 0 && h > 0) { u = p.X / (float)w; v = p.Y / (float)h; }
                return true;
            }
            catch (Exception) { failed = true; return false; }
        }

        static bool MacPos(out POINT p, out int w, out int h)
        {
            p = default(POINT); w = h = 0;
            IntPtr ev = MacApi.CGEventCreate(IntPtr.Zero);
            if (ev == IntPtr.Zero) return false;
            var q = MacApi.CGEventGetLocation(ev); MacApi.CFRelease(ev);
            var b = MacApi.CGDisplayBounds(MacApi.CGMainDisplayID());
            p.X = (int)q.X; p.Y = (int)q.Y; w = (int)b.W; h = (int)b.H;
            return true;
        }

        /// <summary>주 모니터 비율 (가로/세로). 모르면 16:9.</summary>
        public static float Aspect
        {
            get
            {
                if (Plat.Mac) try { var b = MacApi.CGDisplayBounds(MacApi.CGMainDisplayID()); return b.W > 0 && b.H > 0 ? (float)(b.W / b.H) : 16f / 10f; } catch (Exception) { return 16f / 10f; }
                try { int w = GetSystemMetrics(0), h = GetSystemMetrics(1); return w > 0 && h > 0 ? w / (float)h : 16f / 9f; }
                catch (Exception) { return 16f / 9f; }
            }
        }
    }
}
