// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 누끼용 고급 AI (ISNet anime, Apache-2.0). 커서 모드에 안 넣고, 원하는 사람만 [고급 AI 받기]로 받아요.
    /// 모드 저장소의 models 브랜치에서 받아 모드 폴더에 저장하고, 크기와 SHA-256이 맞을 때만 써요.
    /// 모드를 업데이트해도 그대로 남아요.
    /// </summary>
    public static class CutPro
    {
        public const int Size = 44109633;
        const string Sha = "606f5e0e3662184c52ec58b90e1ace27432ae76c37737bcf2ae10dc6ad718820";
        const string Url = "https://raw.githubusercontent.com/llized207/adofai-keyviewer/models/cutout-pro-1.bin";

        static volatile bool busy, stop, known, have; static volatile float progress; static volatile string error;
        public static bool Busy { get { return busy; } }
        public static float Progress { get { return progress; } }
        public static string Error { get { return error; } }
        public static string FilePath { get { return Path.Combine(Main.Mod.Path, "cutout-pro.bin"); } }

        /// <summary>받아 뒀는지 (크기만 봐요. 내용은 받을 때 확인).</summary>
        public static bool Have
        {
            get
            {
                if (!known) { try { var f = new FileInfo(FilePath); have = f.Exists && f.Length == Size; } catch (Exception) { have = false; } known = true; }
                return have;
            }
        }
        public static bool On { get { return Main.Settings.CutPro && Have; } }

        public static void Cancel() { stop = true; }

        public static void Delete()
        {
            try { File.Delete(FilePath); } catch (Exception e) { Main.Log("고급 AI 지우기: " + e.Message); }
            known = false;
        }

        public static void Get()
        {
            if (busy) return;
            busy = true; stop = false; progress = 0; error = null;
            new Thread(() =>
            {
                string tmp = FilePath + ".tmp";
                try
                {
                    Load(tmp);
                    if (!stop)
                    {
                        if (File.Exists(FilePath)) File.Delete(FilePath);
                        File.Move(tmp, FilePath);
                        Main.Log("고급 AI를 받았어요");
                    }
                }
                catch (Exception e)
                {
                    if (!stop) { error = e is WebException ? Loc.T("받지 못했어요. 인터넷 연결을 확인하고 다시 눌러 주세요") : Loc.F("받지 못했어요: {0}", e.Message); Main.Log("고급 AI 받기: " + e); }
                }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                known = false; busy = false;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.CutPro" }.Start();
        }

        static void Load(string tmp)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch (Exception) { } // TLS 1.2
            var rq = (HttpWebRequest)WebRequest.Create(Url);
            rq.UserAgent = "ADOFAIKeyViewer"; rq.Timeout = 20000; rq.ReadWriteTimeout = 20000;
            using (var sha = SHA256.Create())
            {
                long at = 0;
                using (var rs = rq.GetResponse()) using (var s = rs.GetResponseStream()) using (var f = File.Create(tmp))
                {
                    var b = new byte[65536]; int n;
                    while (!stop && (n = s.Read(b, 0, b.Length)) > 0)
                    {
                        if (at + n > Size) throw new IOException(Loc.T("파일이 달라요. 잠시 뒤 다시 받아 주세요"));
                        f.Write(b, 0, n); sha.TransformBlock(b, 0, n, null, 0);
                        at += n; progress = (float)at / Size;
                    }
                }
                if (stop) return;
                sha.TransformFinalBlock(new byte[0], 0, 0);
                if (at != Size || !string.Equals(BitConverter.ToString(sha.Hash).Replace("-", ""), Sha, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Loc.T("파일이 달라요. 잠시 뒤 다시 받아 주세요"));
            }
        }
    }
}
