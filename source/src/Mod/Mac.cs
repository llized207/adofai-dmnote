// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>지금 컴퓨터가 맥인지, 그리고 컴퓨터마다 다른 자잘한 것들.</summary>
    public static class Plat
    {
        public static bool Mac;

        /// <summary>모드를 켤 때 한 번 (메인 스레드).</summary>
        public static void Init()
        {
            Mac = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
            KeyLabels.Mac = Mac;
        }

        /// <summary>설치된 글꼴 폴더들.</summary>
        public static string[] FontDirs()
        {
            if (Mac)
            {
                string home = Environment.GetEnvironmentVariable("HOME") ?? "";
                return new[] { "/System/Library/Fonts", "/System/Library/Fonts/Supplemental", "/Library/Fonts", Path.Combine(home, "Library/Fonts") };
            }
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (string.IsNullOrEmpty(win)) win = @"C:\Windows\Fonts";
            return new[] { win, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts") };
        }

        /// <summary>글꼴에 없는 글자를 대신 그릴 글꼴들 (앞에서부터).</summary>
        public static string[] FallbackFonts()
        {
            if (Mac)
            {
                const string s = "/System/Library/Fonts/";
                return new[] { s + "AppleSDGothicNeo.ttc", s + "Supplemental/AppleGothic.ttf", s + "Apple Symbols.ttf", s + "Supplemental/Arial Unicode.ttf", s + "Supplemental/Arial.ttf" };
            }
            string dir = FontDirs()[0];
            return new[] { Path.Combine(dir, "malgun.ttf"), Path.Combine(dir, "seguisym.ttf"), Path.Combine(dir, "segoeui.ttf"), Path.Combine(dir, "seguiemj.ttf"), Path.Combine(dir, "arial.ttf") }; // 한국어 윈도우 브라우저처럼 맑은 고딕 먼저 (─ 같은 선 글자가 끊기지 않고 이어져요)
        }

        public static string FileUrl(string path)
        {
            return Mac ? new Uri(path).AbsoluteUri : "file:///" + path.Replace('\\', '/');
        }

        public static void OpenFolder(string dir)
        {
            if (Mac) Process.Start(new ProcessStartInfo("/usr/bin/open", "\"" + dir + "\"") { UseShellExecute = false });
            else Process.Start(dir);
        }

        static int camera = -1;

        /// <summary>
        /// 캠을 켜도 되는지. 맥은 앱의 Info.plist에 카메라 설명이 없으면 캠을 켜는 순간 게임을 통째로 꺼 버려서, 있을 때만 켜요.
        /// </summary>
        public static bool CameraOk
        {
            get
            {
                if (!Mac) return true;
                if (camera < 0)
                    try { camera = File.ReadAllText(Path.Combine(Application.dataPath, "Info.plist")).Contains("NSCameraUsageDescription") ? 1 : 0; }
                    catch (Exception) { camera = 0; }
                return camera == 1;
            }
        }
    }

    /// <summary>맥 시스템 함수들.</summary>
    static class MacApi
    {
        const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string Objc = "/usr/lib/libobjc.A.dylib";

        [StructLayout(LayoutKind.Sequential)] public struct Point { public double X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct Bounds { public double X, Y, W, H; }
        public delegate IntPtr TapProc(IntPtr proxy, uint type, IntPtr ev, IntPtr info);

        // 입력
        [DllImport(CG)] public static extern IntPtr CGEventTapCreate(uint tap, uint place, uint options, ulong mask, TapProc cb, IntPtr info);
        [DllImport(CG)] public static extern void CGEventTapEnable(IntPtr tap, [MarshalAs(UnmanagedType.I1)] bool on);
        [DllImport(CG)] public static extern long CGEventGetIntegerValueField(IntPtr ev, uint field);
        [DllImport(CG)] public static extern ulong CGEventGetFlags(IntPtr ev);
        [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool CGPreflightListenEventAccess();
        [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool CGRequestListenEventAccess();
        [DllImport(CG)] public static extern IntPtr CGEventCreate(IntPtr source);
        [DllImport(CG)] public static extern Point CGEventGetLocation(IntPtr ev);
        // 화면
        [DllImport(CG)] public static extern int CGGetActiveDisplayList(uint max, [Out] uint[] ids, out uint count);
        [DllImport(CG)] public static extern Bounds CGDisplayBounds(uint id);
        [DllImport(CG)] public static extern uint CGMainDisplayID();
        [DllImport(CG)] public static extern uint CGDisplayVendorNumber(uint id);
        [DllImport(CG)] public static extern uint CGDisplayModelNumber(uint id);
        [DllImport(CG)] public static extern uint CGDisplaySerialNumber(uint id);
        [DllImport(CG)] public static extern IntPtr CGDisplayCreateImage(uint id);
        [DllImport(CG)] public static extern UIntPtr CGImageGetWidth(IntPtr im);
        [DllImport(CG)] public static extern UIntPtr CGImageGetHeight(IntPtr im);
        [DllImport(CG)] public static extern UIntPtr CGImageGetBytesPerRow(IntPtr im);
        [DllImport(CG)] public static extern UIntPtr CGImageGetBitsPerPixel(IntPtr im);
        [DllImport(CG)] public static extern IntPtr CGImageGetDataProvider(IntPtr im);
        [DllImport(CG)] public static extern IntPtr CGDataProviderCopyData(IntPtr provider);
        [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool CGPreflightScreenCaptureAccess();
        [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool CGRequestScreenCaptureAccess();
        // 바탕
        [DllImport(CF)] public static extern void CFRelease(IntPtr o);
        [DllImport(CF)] public static extern IntPtr CFDataGetBytePtr(IntPtr data);
        [DllImport(CF)] public static extern IntPtr CFDataGetLength(IntPtr data);
        [DllImport(CF)] public static extern IntPtr CFStringCreateWithCString(IntPtr alloc, [MarshalAs(UnmanagedType.LPStr)] string s, uint encoding);
        [DllImport(CF)] public static extern IntPtr CFMachPortCreateRunLoopSource(IntPtr alloc, IntPtr port, IntPtr order);
        [DllImport(CF)] public static extern IntPtr CFRunLoopGetCurrent();
        [DllImport(CF)] public static extern void CFRunLoopAddSource(IntPtr loop, IntPtr source, IntPtr mode);
        [DllImport(CF)] public static extern void CFRunLoopRun();
        [DllImport(CF)] public static extern void CFRunLoopStop(IntPtr loop);
        // 휴지통
        [DllImport(Objc)] static extern IntPtr objc_getClass([MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport(Objc)] static extern IntPtr sel_registerName([MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport(Objc)] static extern IntPtr objc_autoreleasePoolPush();
        [DllImport(Objc)] static extern void objc_autoreleasePoolPop(IntPtr pool);
        [DllImport(Objc, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr o, IntPtr sel);
        [DllImport(Objc, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr o, IntPtr sel, byte[] utf8);
        [DllImport(Objc, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr o, IntPtr sel, IntPtr a);
        [DllImport(Objc, EntryPoint = "objc_msgSend")] static extern byte Send(IntPtr o, IntPtr sel, IntPtr a, IntPtr b, IntPtr c);

        /// <summary>파일을 휴지통으로. 되면 true.</summary>
        public static bool Trash(string path)
        {
            IntPtr pool = objc_autoreleasePoolPush();
            try
            {
                IntPtr str = Send(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), System.Text.Encoding.UTF8.GetBytes(path + "\0"));
                IntPtr url = str != IntPtr.Zero ? Send(objc_getClass("NSURL"), sel_registerName("fileURLWithPath:"), str) : IntPtr.Zero;
                IntPtr fm = Send(objc_getClass("NSFileManager"), sel_registerName("defaultManager"));
                if (url == IntPtr.Zero || fm == IntPtr.Zero) return false;
                return Send(fm, sel_registerName("trashItemAtURL:resultingItemURL:error:"), url, IntPtr.Zero, IntPtr.Zero) != 0;
            }
            finally { objc_autoreleasePoolPop(pool); }
        }
    }

    /// <summary>
    /// 맥 키 입력. 기본은 Unity 입력(게임 창이 앞에 있을 때만, 권한 필요 없음)이고,
    /// '입력 모니터링' 권한이 있으면 시스템 이벤트를 듣기만 하는 탭으로 받아서 창 밖에서도, 더 정확한 때에 읽어요.
    /// </summary>
    sealed class MacInput
    {
        readonly Action<string[], bool, double> emit;
        readonly bool[] down = new bool[MacKeys.All.Count], mouse = new bool[6];
        readonly object gate = new object();
        double capsUp = -1;
        MacApi.TapProc proc; IntPtr tap, loop; Thread thread;
        volatile bool stop, heard, heardMouse; // heard: 탭으로 실제로 키가 온 적이 있는지 (그때부터 Unity 입력은 안 봐요). 마우스는 따로: 권한 없이 마우스만 올 수도 있어서
        volatile int phase;        // 0 안 켬, 1 켜는 중, 2 켜짐, 3 못 켬

        public MacInput(Action<string[], bool, double> emit) { this.emit = emit; }

        public bool Global { get { return heard; } }

        /// <summary>권한이 있는지 (옛 맥엔 이 함수가 없어요: 권한도 필요 없어서 있는 걸로).</summary>
        public static bool Allowed()
        {
            try { return MacApi.CGPreflightListenEventAccess(); }
            catch (EntryPointNotFoundException) { return true; }
            catch (Exception) { return false; }
        }

        static bool allowed; static float askedAt = -100;
        /// <summary>설정 화면용 (2초마다 다시 봐요).</summary>
        public static bool AllowedNow() { if (Time.unscaledTime - askedAt > 2f) { askedAt = Time.unscaledTime; allowed = Allowed(); } return allowed; }

        /// <summary>권한 창 띄우기.</summary>
        public static void Ask()
        {
            askedAt = -100;
            try { MacApi.CGRequestListenEventAccess(); } catch (Exception e) { Main.Log("입력 모니터링 권한 요청 실패: " + e.Message); }
            Application.OpenURL("x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent");
        }

        public void Start()
        {
            if (phase == 1 || phase == 2 || !Allowed()) return;
            phase = 1;
            thread = new Thread(Run) { IsBackground = true, Name = "DMNoteKeyViewer.MacInput" };
            thread.Start();
        }

        void Run()
        {
            IntPtr src = IntPtr.Zero, mode = IntPtr.Zero;
            try
            {
                proc = OnEvent; // GC로 사라지지 않게 필드로
                const ulong mask = 1UL << 10 | 1UL << 11 | 1UL << 12 | 1UL << 1 | 1UL << 2 | 1UL << 3 | 1UL << 4 | 1UL << 25 | 1UL << 26;
                tap = MacApi.CGEventTapCreate(1, 0, 1, mask, proc, IntPtr.Zero); // 세션, 맨 앞, 듣기만
                if (tap == IntPtr.Zero) { phase = 3; return; }
                src = MacApi.CFMachPortCreateRunLoopSource(IntPtr.Zero, tap, IntPtr.Zero);
                mode = MacApi.CFStringCreateWithCString(IntPtr.Zero, "kCFRunLoopDefaultMode", 0x08000100);
                loop = MacApi.CFRunLoopGetCurrent();
                MacApi.CFRunLoopAddSource(loop, src, mode);
                MacApi.CGEventTapEnable(tap, true);
                phase = 2;
                if (!stop) MacApi.CFRunLoopRun();
            }
            catch (Exception e) { phase = 3; Main.Log("맥 입력 탭을 못 켰어요: " + e.Message); }
            finally
            {
                loop = IntPtr.Zero;
                try
                {
                    if (tap != IntPtr.Zero) { MacApi.CGEventTapEnable(tap, false); MacApi.CFRelease(tap); }
                    if (src != IntPtr.Zero) MacApi.CFRelease(src);
                    if (mode != IntPtr.Zero) MacApi.CFRelease(mode);
                }
                catch (Exception) { }
                tap = IntPtr.Zero; heard = heardMouse = false;
                if (phase != 3) phase = 0;
            }
        }

        IntPtr OnEvent(IntPtr proxy, uint type, IntPtr ev, IntPtr info)
        {
            try
            {
                double t = InputHook.Now;
                if (type >= 0xFFFFFFFE) { if (!stop) MacApi.CGEventTapEnable(tap, true); return ev; } // 시스템이 잠깐 끈 경우
                switch (type)
                {
                    case 10: case 11: Key(MacKeys.IndexOf(MacApi.CGEventGetIntegerValueField(ev, 9)), type == 10, t); break;
                    case 12:
                        int i = MacKeys.IndexOf(MacApi.CGEventGetIntegerValueField(ev, 9));
                        if (i < 0) break;
                        var k = MacKeys.All[i];
                        if (k.Code == MacKeys.CapsLock) { lock (gate) { Set(i, true, t); capsUp = t + 0.08; } heard = true; } // 누를 때 한 번만 와서 짧게 눌렀다 떼요
                        else if (k.Any != 0) Key(i, MacKeys.ModifierDown(k, MacApi.CGEventGetFlags(ev), down[i]), t);
                        break;
                    case 1: case 2: Button(1, type == 1, t); break;
                    case 3: case 4: Button(2, type == 3, t); break;
                    case 25: case 26: Button((int)MacApi.CGEventGetIntegerValueField(ev, 3) + 1, type == 25, t); break;
                }
            }
            catch (Exception) { }
            return ev;
        }

        void Key(int i, bool on, double t) { if (i < 0) return; heard = true; lock (gate) Set(i, on, t); }
        void Button(int b, bool on, double t) { if (b < 1 || b > 5) return; heardMouse = true; lock (gate) SetMouse(b, on, t); }

        void Set(int i, bool on, double t) { if (down[i] == on) return; down[i] = on; emit(MacKeys.All[i].Labels, on, t); }
        void SetMouse(int b, bool on, double t) { if (mouse[b] == on) return; mouse[b] = on; emit(InputHook.MouseLabels[b], on, t); }

        /// <summary>메인 스레드에서 매 프레임.</summary>
        public void Tick()
        {
            double t = InputHook.Now;
            if (capsUp > 0 && t >= capsUp) lock (gate) { capsUp = -1; Set(MacKeys.IndexOf(MacKeys.CapsLock), false, t); }
            if (heard && heardMouse) return;
            // 편집 창이 게임 입력을 막아 둔 동안에도 우리는 읽어요
            InputBlock.Own = true;
            try
            {
                lock (gate)
                {
                    var all = MacKeys.All;
                    for (int i = 0; i < all.Count && !heard; i++)
                    {
                        bool on = false; var u = all[i].Unity;
                        for (int j = 0; j < u.Length && !on; j++) on = Input.GetKey((KeyCode)u[j]);
                        if (on != down[i]) Set(i, on, t);
                    }
                    for (int b = 1; b <= 5 && !heardMouse; b++) SetMouse(b, Input.GetMouseButton(b - 1), t);
                }
            }
            finally { InputBlock.Own = false; }
        }

        public void Dispose()
        {
            stop = true;
            try { if (loop != IntPtr.Zero) MacApi.CFRunLoopStop(loop); } catch (Exception) { }
        }
    }

    /// <summary>맥 스포이트: 게임 화면 안에서 누른 자리의 색 (다른 창은 권한이 필요해서 못 읽어요).</summary>
    static class MacPicker
    {
        static Texture2D one;
        public static bool Running;

        /// <summary>onLive: 지금 커서 아래 색, onEnd: 골랐으면 색, 취소면 null. stop이 true면 그만둬요.</summary>
        public static bool Start(Action<Color32> onLive, Action<Color32?> onEnd, Func<bool> stop)
        {
            if (Overlay.Instance == null) return false;
            Running = true;
            Overlay.Instance.StartCoroutine(Loop(onLive, onEnd, stop));
            return true;
        }

        static bool Held(int b) { InputBlock.Own = true; try { return Input.GetMouseButton(b); } finally { InputBlock.Own = false; } }
        static bool Esc() { InputBlock.Own = true; try { return Input.GetKey(KeyCode.Escape); } finally { InputBlock.Own = false; } }

        static IEnumerator Loop(Action<Color32> onLive, Action<Color32?> onEnd, Func<bool> stop)
        {
            var end = new WaitForEndOfFrame(); bool free = false, done = false;
            try
            {
                while (true)
                {
                    yield return end;
                    bool l = Held(0), r = Held(1);
                    if (!free) { if (!l && !r) free = true; else continue; } // 스포이트 단추를 누른 손을 뗄 때까지
                    if (done || stop()) { if (!l && !r) break; continue; }   // 고른 클릭을 뗄 때까지는 뒤로 안 새게
                    Color32 c; bool ok = Sample(out c);
                    if (ok) onLive(c);
                    if (l) { onEnd(ok ? c : (Color32?)null); done = true; }
                    else if (r || Esc()) { onEnd(null); done = true; }
                }
            }
            finally { Running = false; }
        }

        static bool Sample(out Color32 c)
        {
            c = default(Color32); var m = Input.mousePosition; int x = Mathf.FloorToInt(m.x), y = Mathf.FloorToInt(m.y);
            if (x < 0 || y < 0 || x >= Screen.width || y >= Screen.height) return false;
            if (one == null) one = new Texture2D(1, 1, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var was = RenderTexture.active; RenderTexture.active = null;
            try { one.ReadPixels(new Rect(x, y, 1, 1), 0, 0, false); }
            finally { RenderTexture.active = was; }
            c = one.GetPixels32()[0]; c.a = 255;
            return true;
        }
    }

    /// <summary>맥 모니터 목록과 화면 가져오기 (CoreGraphics).</summary>
    static unsafe class MacScreen
    {
        public static List<MonitorInfo> List()
        {
            var l = new List<MonitorInfo>(); var ids = new uint[16]; uint n;
            if (MacApi.CGGetActiveDisplayList(16, ids, out n) != 0) return l;
            uint main = MacApi.CGMainDisplayID();
            for (int i = 0; i < n && i < ids.Length; i++)
            {
                var b = MacApi.CGDisplayBounds(ids[i]);
                if (b.W < 1 || b.H < 1) continue;
                l.Add(new MonitorInfo
                {
                    Device = ids[i].ToString(), Number = l.Count + 1, Primary = ids[i] == main,
                    Id = "mac:" + MacApi.CGDisplayVendorNumber(ids[i]) + ":" + MacApi.CGDisplayModelNumber(ids[i]) + ":" + MacApi.CGDisplaySerialNumber(ids[i]) + ":" + i,
                    X = (int)b.X, Y = (int)b.Y, W = (int)b.W, H = (int)b.H,
                });
            }
            return l;
        }

        static bool asked;

        /// <summary>'화면 기록' 권한. 없으면 한 번만 물어봐요.</summary>
        public static bool Allowed()
        {
            try
            {
                if (MacApi.CGPreflightScreenCaptureAccess()) return true;
                if (!asked) { asked = true; MacApi.CGRequestScreenCaptureAccess(); }
                return false;
            }
            catch (EntryPointNotFoundException) { return true; }
        }

        /// <summary>한 장 가져와서 보이는 크기에 맞춰 줄여요 (BGRA, 아랫줄부터). 안 되면 false.</summary>
        public static bool Grab(string device, float wantW, float wantH, ref byte[] buf, out int w, out int h)
        {
            w = h = 0; uint id;
            if (!uint.TryParse(device, out id)) return false;
            IntPtr im = MacApi.CGDisplayCreateImage(id), data = IntPtr.Zero;
            if (im == IntPtr.Zero) return false;
            try
            {
                int iw = (int)MacApi.CGImageGetWidth(im), ih = (int)MacApi.CGImageGetHeight(im), stride = (int)MacApi.CGImageGetBytesPerRow(im);
                if (iw < 1 || ih < 1 || (int)MacApi.CGImageGetBitsPerPixel(im) != 32 || stride < iw * 4) return false;
                data = MacApi.CGDataProviderCopyData(MacApi.CGImageGetDataProvider(im));
                if (data == IntPtr.Zero || (long)MacApi.CFDataGetLength(data) < (long)stride * (ih - 1) + iw * 4) return false;
                int n = PixelShrink.Factor(iw, ih, wantW, wantH); w = Math.Max(1, iw / n); h = Math.Max(1, ih / n);
                if (buf == null || buf.Length != w * h * 4) buf = new byte[w * h * 4];
                fixed (byte* d = buf) PixelShrink.Run((byte*)MacApi.CFDataGetBytePtr(data), stride, n, d, w, h);
                return true;
            }
            finally { if (data != IntPtr.Zero) MacApi.CFRelease(data); MacApi.CFRelease(im); }
        }
    }

    /// <summary>맥 파일 창 (osascript). 창은 다른 프로그램이라 게임이 안 멈춰요.</summary>
    static class MacDialog
    {
        /// <summary>고른 경로. 취소면 null.</summary>
        public static string Run(bool save, string dir, string filter, string title, string name, string ext)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = null;
            if (save && !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(ext) && string.IsNullOrEmpty(Path.GetExtension(name))) name += "." + ext;
            string outp, err; int code = Osa(MacScript.Dialog(save, title, dir, name, save ? null : MacScript.Types(filter)), out outp, out err);
            if (code != 0) throw new Exception(err.Trim());
            string path = outp.TrimEnd('\n', '\r');
            if (path.Length == 0) return null;
            if (save && !string.IsNullOrEmpty(ext) && string.IsNullOrEmpty(Path.GetExtension(path)))
            {
                // 확장자를 지우고 저장했을 때: 붙인 이름의 파일이 이미 있으면 덮어쓰지 않아요 (맥이 못 물어봤으니까)
                string b = path; path = b + "." + ext;
                for (int i = 2; File.Exists(path); i++) path = b + " " + i + "." + ext;
            }
            return path;
        }

        static int Osa(string script, out string outp, out string err)
        {
            var psi = new ProcessStartInfo("/usr/bin/osascript", "-")
            { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
            MacShell.Clean(psi);
            using (var p = Process.Start(psi))
            {
                var b = System.Text.Encoding.UTF8.GetBytes(script);
                p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.BaseStream.Flush(); p.StandardInput.Close();
                outp = p.StandardOutput.ReadToEnd(); err = p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }

    static class MacShell
    {
        /// <summary>UMM을 켜는 값(DOORSTOP_*, DYLD_*)이 다른 프로그램에 넘어가지 않게.</summary>
        public static void Clean(ProcessStartInfo psi)
        {
            var drop = new List<string>();
            foreach (DictionaryEntry kv in psi.EnvironmentVariables)
            {
                string k = (string)kv.Key;
                if (k.StartsWith("DOORSTOP", StringComparison.OrdinalIgnoreCase) || k.StartsWith("DYLD_", StringComparison.OrdinalIgnoreCase)) drop.Add(k);
            }
            foreach (var k in drop) psi.EnvironmentVariables.Remove(k);
        }

        /// <summary>
        /// 게임이 꺼지길 기다렸다가 Steam으로 다시 켜기 (맥 UMM은 Steam 시작 옵션으로 켜져서 꼭 Steam을 거쳐야 해요).
        /// 작은따옴표를 쓰면 안 돼요. ( … ) &amp; = 게임과 떨어져서 돌게.
        /// </summary>
        public const string RestartScript =
            "( say() { echo \"$(date \"+%F %T\") $1\" >> \"$ADKV_LOG\"; }; echo \"$(date \"+%F %T\") restart\" > \"$ADKV_LOG\"; " +
            "i=0; while kill -0 \"$ADKV_PID\" 2>/dev/null && [ $i -lt 50 ]; do sleep 0.5; i=$((i+1)); if [ $i -eq 40 ]; then say \"force stop\"; kill -9 \"$ADKV_PID\"; fi; done; " +
            "sleep 2; say \"start with Steam\"; ${ADKV_OPEN:-/usr/bin/open} \"steam://rungameid/977950\"; say \"open: $?\" ) >/dev/null 2>&1 &";

        public static void Restart(int pid, string log)
        {
            var psi = new ProcessStartInfo("/bin/sh", "-c '" + RestartScript + "'") { UseShellExecute = false };
            Clean(psi);
            psi.EnvironmentVariables["ADKV_PID"] = pid.ToString();
            psi.EnvironmentVariables["ADKV_LOG"] = log;
            Process.Start(psi);
        }
    }
}
