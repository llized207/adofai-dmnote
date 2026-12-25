// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using DMNoteKeyViewer.Core;
using System.IO;
using System.Runtime.InteropServices;

namespace DMNoteKeyViewer
{
    /// <summary>파일을 윈도우 휴지통으로 (되돌릴 수 있게).</summary>
    public static class Recycle
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW(ref SHFILEOPSTRUCT op);

        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400;

        /// <summary>성공하면 null, 아니면 오류 글.</summary>
        public static string ToRecycleBin(string path)
        {
            if (!File.Exists(path)) return "파일이 없어요";
            try
            {
                if (Plat.Mac) return MacApi.Trash(Path.GetFullPath(path)) && !File.Exists(path) ? null : "파일이 남아 있어요";
                var op = new SHFILEOPSTRUCT
                {
                    wFunc = FO_DELETE,
                    pFrom = Path.GetFullPath(path) + "\0\0",
                    fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI,
                };
                int r = SHFileOperationW(ref op);
                if (r != 0 || op.fAnyOperationsAborted) return Loc.F("코드 {0}", r);
                return File.Exists(path) ? "파일이 남아 있어요" : null;
            }
            catch (Exception e) { return e.Message; }
        }
    }
}
