// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using DMNoteKeyViewer.Core;
using System.Runtime.InteropServices;
using System.Threading;

namespace DMNoteKeyViewer
{
    /// <summary>윈도우 "열기" 파일 선택 창. 게임이 멈추지 않게 별도 스레드에서 띄워요.</summary>
    public static class FilePicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPENFILENAME
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetOpenFileNameW(ref OPENFILENAME ofn);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetSaveFileNameW(ref OPENFILENAME ofn);
        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();
        [DllImport("ole32.dll")]
        static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);
        [DllImport("ole32.dll")]
        static extern void CoUninitialize();

        const int OFN_OVERWRITEPROMPT = 0x2;
        const int OFN_NOCHANGEDIR = 0x8, OFN_PATHMUSTEXIST = 0x800, OFN_FILEMUSTEXIST = 0x1000, OFN_EXPLORER = 0x80000;
        const int MaxPath = 1024;

        static volatile bool open;
        static volatile string result;

        public static bool IsOpen { get { return open; } }

        /// <summary>메인 스레드에서 호출. 고른 결과는 TakeResult()로 받아요.</summary>
        public static void Open(string initialDir)
        {
            Start(initialDir, EditorWindow.PresetFilter, Loc.F("{0} 선택", Loc.T("키뷰어 프리셋")), null);
        }

        static Action<string> callback;
        static volatile string cbResult;

        /// <summary>다른 파일 (이미지·폰트): 고르면 메인 스레드에서 onPick(경로)를 불러요 (Pump).</summary>
        public static void OpenFor(string initialDir, string filter, string title, Action<string> onPick)
        {
            Start(initialDir, filter, title, onPick);
        }

        /// <summary>메인 스레드에서 매 프레임.</summary>
        public static void Pump()
        {
            string r = cbResult;
            if (r == null) return;
            cbResult = null;
            var cb = callback;
            callback = null;
            if (cb != null) { try { cb(r); } catch (Exception e) { Main.Log("파일 처리 실패: " + e.Message); } }
        }

        /// <summary>"다른 이름으로 저장" 창. 고르면 메인 스레드에서 onPick(경로).</summary>
        public static void SaveFor(string initialDir, string filter, string title, string defaultName, string defExt, Action<string> onPick)
        {
            Start(initialDir, filter, title, onPick, true, defaultName, defExt);
        }

        static void Start(string initialDir, string filter, string title, Action<string> onPick)
        {
            Start(initialDir, filter, title, onPick, false, null, null);
        }

        static void Start(string initialDir, string filter, string title, Action<string> onPick, bool save, string defaultName, string defExt)
        {
            if (open) return;
            open = true;
            callback = onPick;
            bool forCallback = onPick != null;
            IntPtr owner = IntPtr.Zero;
            if (!Plat.Mac) try { owner = GetActiveWindow(); } catch (Exception) { }
            var t = new Thread(() =>
            {
                if (Plat.Mac)
                {
                    try
                    {
                        string path = MacDialog.Run(save, initialDir, filter, title, defaultName, defExt);
                        if (path != null) { if (forCallback) cbResult = path; else result = path; }
                    }
                    catch (Exception e) { Main.Log("파일 선택 창을 열지 못했어요: " + e.Message); }
                    finally { open = false; }
                    return;
                }
                IntPtr buf = IntPtr.Zero;
                bool com = false;
                try
                {
                    com = CoInitializeEx(IntPtr.Zero, 2) >= 0; // COINIT_APARTMENTTHREADED
                    buf = Marshal.AllocHGlobal(MaxPath * 2);
                    Marshal.Copy(new byte[MaxPath * 2], 0, buf, MaxPath * 2);
                    if (!string.IsNullOrEmpty(defaultName))
                    {
                        var nb = System.Text.Encoding.Unicode.GetBytes(defaultName.Length > MaxPath - 2 ? defaultName.Substring(0, MaxPath - 2) : defaultName);
                        Marshal.Copy(nb, 0, buf, nb.Length);
                    }
                    var ofn = new OPENFILENAME();
                    ofn.lStructSize = Marshal.SizeOf(typeof(OPENFILENAME));
                    ofn.hwndOwner = owner;
                    ofn.lpstrFilter = filter;
                    ofn.nFilterIndex = 1;
                    ofn.lpstrFile = buf;
                    ofn.nMaxFile = MaxPath;
                    ofn.lpstrInitialDir = initialDir;
                    ofn.lpstrTitle = title;
                    ofn.lpstrDefExt = defExt;
                    ofn.Flags = save ? OFN_EXPLORER | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_OVERWRITEPROMPT
                                     : OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR;
                    if (save ? GetSaveFileNameW(ref ofn) : GetOpenFileNameW(ref ofn))
                    {
                        string path = Marshal.PtrToStringUni(buf);
                        if (!string.IsNullOrEmpty(path)) { if (forCallback) cbResult = path; else result = path; }
                    }
                }
                catch (Exception e)
                {
                    Main.Log("파일 선택 창을 열지 못했어요: " + e.Message);
                }
                finally
                {
                    if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                    if (com) CoUninitialize();
                    open = false;
                }
            }) { IsBackground = true, Name = "DMNoteKeyViewer.FilePicker" };
            if (!Plat.Mac) try { t.SetApartmentState(ApartmentState.STA); } catch (Exception) { }
            t.Start();
        }

        /// <summary>고른 파일 경로 (없으면 null). 한 번 꺼내면 비워져요.</summary>
        public static string TakeResult()
        {
            string r = result;
            if (r != null) result = null;
            return r;
        }
    }
}
