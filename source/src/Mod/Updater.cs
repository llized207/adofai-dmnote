// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Threading;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// GitHub 저장소의 repository.json을 보고 새 버전을 받아 모드 폴더에 풀어요.
    /// 순서: 버전 비교(더 높을 때만) → zip 받기 → zip 안 Info.json 버전 확인(캐시) → 풀기(dll은 .dll.old로 비키기) → 재시작 안내.
    /// </summary>
    public static class Updater
    {
        public enum State { Idle, Checking, UpToDate, Available, Downloading, Ready, Error, Disabled }

        static volatile State state = State.Idle;
        static volatile string message = "";
        static string readyVersion;
        static string availableVersion, availableUrl;
        public static string AvailableVersion { get { return availableVersion; } }

        public static State Current { get { return state; } }
        public static string Message { get { return message; } }
        public static string ReadyVersion { get { return readyVersion; } }

        // 업데이트로 덮어쓰지 않는 사용자 파일
        static readonly HashSet<string> UserFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Settings.xml", "Settings.xml.bak", "counters.json", "palette.json" };

        public static void CleanupOld()
        {
            try
            {
                foreach (var f in Directory.GetFiles(Main.Mod.Path, "*.old", SearchOption.AllDirectories))
                    try { File.Delete(f); } catch (Exception) { }
                // 예전 이름의 dll (1.0.15부터 ADOFAIKeyViewer.dll)
                if (!string.Equals(Main.Mod.Info.AssemblyName, "DMNoteKeyViewer.dll", StringComparison.OrdinalIgnoreCase))
                    foreach (var f in Directory.GetFiles(Main.Mod.Path, "DMNoteKeyViewer.dll*"))
                        try { File.Delete(f); } catch (Exception) { }
            }
            catch (Exception) { }
            PrepareFolderMove();
        }

        /// <summary>
        /// 예전 폴더 이름(Mods\DMNoteKeyViewer)이면 게임을 끌 때 Mods\ADOFAIKeyViewer로 옮겨요.
        /// 실행 중엔 폴더째 이름을 못 바꾸니: 파일을 새 폴더에 복사하고, 예전 폴더의 Info.json만 치워서
        /// 다음부터 UMM이 새 폴더만 읽게 해요. 남은 예전 폴더는 다음 실행 때 지워요.
        /// (다른 프로그램을 띄우지 않아요: 백신이 모드를 오해해 지우는 일을 막으려고)
        /// </summary>
        static void PrepareFolderMove()
        {
            try
            {
                var dir = new DirectoryInfo(Main.Mod.Path.TrimEnd('\\', '/'));
                if (dir.Parent == null) return;
                if (string.Equals(dir.Name, "ADOFAIKeyViewer", StringComparison.OrdinalIgnoreCase))
                {
                    // 옮긴 뒤 남은 예전 폴더 정리 (Info.json이 없을 때만)
                    string old = Path.Combine(dir.Parent.FullName, "DMNoteKeyViewer");
                    if (Directory.Exists(old) && !File.Exists(Path.Combine(old, "Info.json")))
                        try { Directory.Delete(old, true); Main.Log("예전 모드 폴더를 지웠어요"); } catch (Exception) { }
                    return;
                }
                if (!string.Equals(dir.Name, "DMNoteKeyViewer", StringComparison.OrdinalIgnoreCase)) return;
                if (Directory.Exists(Path.Combine(dir.Parent.FullName, "ADOFAIKeyViewer"))) return;
                Application.quitting += MoveFolderOnQuit;
            }
            catch (Exception e) { Main.Log("폴더 옮기기 준비 실패: " + e.Message); }
        }

        static void MoveFolderOnQuit()
        {
            string src = null, dst = null;
            try
            {
                var dir = new DirectoryInfo(Main.Mod.Path.TrimEnd('\\', '/'));
                src = dir.FullName;
                dst = Path.Combine(dir.Parent.FullName, "ADOFAIKeyViewer");
                if (Directory.Exists(dst)) return;
                if (Overlay.Instance != null) Overlay.Instance.FlushCounts();
                Main.SaveSettings();
                CopyDir(src, dst);
                // 새 폴더에 dll·Info.json이 다 있는지 확인하고 나서 예전 쪽을 끄기
                string asm = Main.Mod.Info.AssemblyName;
                if (!File.Exists(Path.Combine(dst, "Info.json")) || !File.Exists(Path.Combine(dst, asm)))
                    throw new IOException("복사가 덜 됐어요");
                File.Move(Path.Combine(src, "Info.json"), Path.Combine(src, "Info.json.moved"));
                Main.Log("모드 폴더를 ADOFAIKeyViewer로 옮겼어요");
            }
            catch (Exception e)
            {
                Main.Log("폴더 옮기기 실패: " + e.Message);
                try { if (dst != null && Directory.Exists(dst) && src != null && File.Exists(Path.Combine(src, "Info.json"))) Directory.Delete(dst, true); } catch (Exception) { }
            }
        }

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
            {
                string n = Path.GetFileName(f);
                if (n.EndsWith(".cache", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".old", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                File.Copy(f, Path.Combine(dst, n), true);
            }
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        /// <summary>새 버전 확인. autoDownload면 있을 때 바로 받아요.</summary>
        public static void CheckAsync(bool autoDownload)
        {
            if (state == State.Checking || state == State.Downloading || state == State.Ready) return;
            string repo = Main.Mod.Info.Repository;
            if (string.IsNullOrEmpty(repo)) { state = State.Disabled; message = Loc.T("업데이트 주소가 없어요"); return; }
            state = State.Checking;
            message = Loc.T("확인 중…");
            Main.Log("업데이트 확인 시작");
            StartThread(() =>
            {
                Check(repo);
                if (state == State.Available && autoDownload) Download();
            });
        }

        /// <summary>확인해 둔 새 버전을 받아요.</summary>
        public static void DownloadAsync()
        {
            if (state != State.Available) return;
            state = State.Downloading;
            StartThread(Download);
        }

        static void StartThread(Action work)
        {
            var t = new Thread(() =>
            {
                try { work(); }
                catch (Exception e)
                {
                    state = State.Error;
                    message = Loc.F("실패했어요: {0}", e.Message);
                    Main.Log("Update failed: " + e);
                }
            }) { IsBackground = true, Name = "DMNoteKeyViewer.Updater" };
            t.Start();
        }

        /// <summary>응답이 없으면 20초 뒤 포기 (계속 '확인 중'에 멈추지 않게).</summary>
        sealed class TimeoutWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var r = base.GetWebRequest(address);
                if (r != null) r.Timeout = 20000;
                var h = r as HttpWebRequest;
                if (h != null) { h.ReadWriteTimeout = 20000; h.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore); }
                return r;
            }
        }

        static readonly System.Text.RegularExpressions.Regex RawRx = new System.Text.RegularExpressions.Regex(@"^https://raw\.githubusercontent\.com/([^/]+)/([^/]+)/([^/]+)/(.+?)(\?.*)?$");

        /// <summary>
        /// GitHub raw 주소(main)는 올린 뒤 몇 분 동안 예전 파일을 줄 때가 있어요.
        /// 1) git 저장소에서 main의 최신 커밋 번호를 읽어(횟수 제한 없음) 그 커밋 주소로 받아요 → 항상 최신.
        /// 2) 안 되면 GitHub API (한 시간 60번 제한), 3) 그래도 안 되면 raw main.
        /// </summary>
        static byte[] Fetch(string url)
        {
            var m = RawRx.Match(url);
            if (m.Success)
            {
                string owner = m.Groups[1].Value, repo = m.Groups[2].Value, branch = m.Groups[3].Value, path = m.Groups[4].Value;
                try
                {
                    string sha = HeadSha(owner, repo, branch);
                    if (sha != null)
                        using (var wc = new TimeoutWebClient())
                        {
                            wc.Headers["User-Agent"] = "ADOFAIKeyViewer";
                            return wc.DownloadData("https://raw.githubusercontent.com/" + owner + "/" + repo + "/" + sha + "/" + path);
                        }
                }
                catch (Exception e) { Main.Log("커밋 주소로 못 받았어요: " + e.Message); }
                try
                {
                    using (var wc = new TimeoutWebClient())
                    {
                        wc.Headers["User-Agent"] = "ADOFAIKeyViewer";
                        wc.Headers["Accept"] = "application/vnd.github.raw";
                        return wc.DownloadData("https://api.github.com/repos/" + owner + "/" + repo + "/contents/" + path + "?ref=" + branch);
                    }
                }
                catch (Exception e) { Main.Log("GitHub API로 못 받아서 raw로 받아요: " + e.Message); }
            }
            return Get(url);
        }

        /// <summary>git 스마트 HTTP로 브랜치의 최신 커밋 번호 (API 횟수 제한 없음).</summary>
        static string HeadSha(string owner, string repo, string branch)
        {
            string text;
            using (var wc = new TimeoutWebClient())
            {
                wc.Headers["User-Agent"] = "git/2.40 DMNoteKeyViewer";
                text = System.Text.Encoding.ASCII.GetString(wc.DownloadData("https://github.com/" + owner + "/" + repo + ".git/info/refs?service=git-upload-pack"));
            }
            string want = " refs/heads/" + branch;
            int at = text.IndexOf(want + "\n", StringComparison.Ordinal);
            if (at < 0) at = text.IndexOf(want + "\0", StringComparison.Ordinal);
            if (at < 40) return null;
            string sha = text.Substring(at - 40, 40);
            foreach (char c in sha) if (!Uri.IsHexDigit(c)) return null;
            return sha;
        }

        static byte[] Get(string url)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch (Exception) { } // TLS 1.2
            using (var wc = new TimeoutWebClient())
            {
                wc.Headers["User-Agent"] = "ADOFAIKeyViewer";
                wc.Headers["Cache-Control"] = "no-cache";
                // GitHub raw 캐시를 피하려고 쿼리를 붙여요
                string sep = url.Contains("?") ? "&" : "?";
                return wc.DownloadData(url + sep + "t=" + DateTime.UtcNow.Ticks);
            }
        }

        public static int Compare(string a, string b)
        {
            var pa = (a ?? "0").Split('.');
            var pb = (b ?? "0").Split('.');
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = 0, y = 0;
                if (i < pa.Length) int.TryParse(pa[i], out x);
                if (i < pb.Length) int.TryParse(pb[i], out y);
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }

        static void Check(string repoUrl)
        {
            string id = Main.Mod.Info.Id, cur = Main.Mod.Info.Version;
            var repo = Json.Parse(System.Text.Encoding.UTF8.GetString(Fetch(repoUrl)));
            string latest = null, url = null;
            var releases = J.Arr(repo, "Releases");
            if (releases != null)
                foreach (var r in releases)
                    if (J.Str(r, "Id") == id) { latest = J.Str(r, "Version"); url = J.Str(r, "DownloadUrl"); }
            if (latest == null || url == null) { state = State.UpToDate; message = Loc.T("저장소에 이 모드 정보가 없어요"); return; }
            if (Compare(latest, cur) <= 0)
            {
                state = State.UpToDate;
                message = Loc.F("최신 버전이에요 (v{0}) · {1} 확인", cur, DateTime.Now.ToString("HH:mm:ss"));
                Main.Log("업데이트 확인: 최신 (저장소 v" + latest + ", 지금 v" + cur + ")");
                return;
            }
            availableVersion = latest;
            availableUrl = url;
            state = State.Available;
            message = Loc.F("새 버전 v{0} 이 있어요 (지금 v{1})", latest, cur);
            Main.Log("Update available: " + latest);
        }

        static void Download()
        {
            string latest = availableVersion;
            state = State.Downloading;
            message = Loc.F("v{0} 받는 중…", latest);
            byte[] zip = Fetch(availableUrl);

            using (var za = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            {
                // zip 안 Info.json 버전이 예고된 버전과 같은지 (GitHub 캐시 때문에 예전 zip일 수 있음)
                string zipVersion = null;
                foreach (var e in za.Entries)
                    if (Rel(e.FullName) == "Info.json")
                        using (var sr = new StreamReader(e.Open())) zipVersion = J.Str(Json.Parse(sr.ReadToEnd()), "Version");
                if (zipVersion != latest)
                {
                    state = State.Available;
                    message = Loc.T("GitHub에 올라간 직후라 아직 예전 파일이 받아져요. 1~3분 뒤 [업데이트]를 다시 눌러 주세요");
                    return;
                }

                string root = Main.Mod.Path;
                foreach (var e in za.Entries)
                {
                    string rel = Rel(e.FullName);
                    if (string.IsNullOrEmpty(rel) || rel.EndsWith("/", StringComparison.Ordinal)) continue;
                    if (UserFiles.Contains(Path.GetFileName(rel))) continue;
                    if (rel.StartsWith("Presets/", StringComparison.OrdinalIgnoreCase)) continue; // 사용자 프리셋
                    string dest = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
                    if (!dest.StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase)) continue; // 폴더 밖으로 못 나가게
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    string tmp = dest + ".tmp";
                    using (var src = e.Open())
                    using (var fs = File.Create(tmp)) src.CopyTo(fs);
                    if (File.Exists(dest))
                    {
                        if (dest.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        {
                            // 실행 중인 dll은 덮어쓸 수 없어서 이름을 바꿔 비켜요. .old는 다음 실행 때 지워요
                            string old = dest + ".old";
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(dest, old);
                        }
                        else File.Delete(dest);
                    }
                    File.Move(tmp, dest);
                }
            }
            readyVersion = latest;
            toastUntil = -1;
            state = State.Ready;
            message = Loc.F("v{0} 업데이트 준비됨. 재시작하면 적용돼요", latest);
            Main.Log("Update ready: " + latest);
        }

        /// <summary>zip 안 경로에서 맨 앞 모드 폴더 이름을 떼요 ("DMNoteKeyViewer/Info.json" → "Info.json").</summary>
        static string Rel(string full)
        {
            full = full.Replace('\\', '/');
            int i = full.IndexOf('/');
            return i < 0 ? full : full.Substring(i + 1);
        }

        // ── 재시작 ──
        static bool HasUnsavedLevel()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Assembly-CSharp") continue;
                    var t = asm.GetType("scnEditor");
                    if (t == null) return false;
                    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic;
                    object inst = null;
                    var fi = t.GetField("instance", F | BindingFlags.Static);
                    if (fi != null) inst = fi.GetValue(null);
                    if (inst is UnityEngine.Object && (UnityEngine.Object)inst == null) return false;
                    if (inst == null) return false;
                    var f = t.GetField("unsavedChanges", F | BindingFlags.Instance);
                    if (f != null && f.GetValue(inst) is bool) return (bool)f.GetValue(inst);
                    var p = t.GetProperty("unsavedChanges", F | BindingFlags.Instance);
                    if (p != null && p.GetValue(inst, null) is bool) return (bool)p.GetValue(inst, null);
                }
            }
            catch (Exception) { }
            return false;
        }

        static bool restarting, later;

        /// <summary>가운데 재시작 창을 띄울지 (다 받았고, 아직 답하지 않음).</summary>
        public static bool WantPrompt { get { return state == State.Ready && !later && !restarting; } }
        /// <summary>자동으로 다시 켜지 못했을 때 할 말.</summary>
        public static string RestartError;
        public static void Later() { later = true; RestartError = null; }

        /// <summary>재시작 도우미. 큰따옴표를 쓰면 안 돼요 (명령줄에 큰따옴표로 감싸 넘겨요).</summary>
        const string RestartScript =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "$id = [int]$env:ADKV_PID; $exe = $env:ADKV_EXE; $a = $env:ADKV_ARGS; $log = $env:ADKV_LOG; $umm = $env:ADKV_UMM; " +
            "Get-ChildItem Env: | Where-Object { $_.Name -like 'DOORSTOP*' -or $_.Name -like 'ADKV_*' } | ForEach-Object { Remove-Item ('Env:' + $_.Name) }; " +
            "function Say($t) { Add-Content -LiteralPath $log -Encoding UTF8 -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $t) }; " +
            "Set-Content -LiteralPath $log -Encoding UTF8 -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' restart'); " +
            "$p = Get-Process -Id $id; " +
            "if ($p) { if (-not $p.WaitForExit(20000)) { Say 'force stop'; Stop-Process -Id $id -Force; $p.WaitForExit(5000) | Out-Null } }; " +
            "Start-Sleep -Milliseconds 1000; $from = Get-Date; $ok = $false; " +
            "if ($exe) { " +
                "$name = [IO.Path]::GetFileNameWithoutExtension($exe); $ok = [bool](Get-Process -Name $name); " +
                "if ($ok) { Say 'already running' } else { " +
                "$o = @{ FilePath = $exe; WorkingDirectory = (Split-Path -Parent $exe) }; if ($a) { $o.ArgumentList = $a }; " +
                "Start-Process @o; " +
                "for ($i = 0; $i -lt 8; $i++) { Start-Sleep -Seconds 1; $ok = [bool](Get-Process -Name $name) }; " +
                "Say ('direct start: ' + $ok + ', steam id: ' + [bool]$env:SteamAppId) } }; " +
            "if (-not $ok) { Say 'start with Steam'; Start-Process 'steam://rungameid/977950' }; " +
            "for ($i = 0; $i -lt 60; $i++) { $f = Get-Item -LiteralPath $umm; if ($f -and $f.LastWriteTime -gt $from) { break }; Start-Sleep -Seconds 1 }; " +
            "Say ('UMM started: ' + ($i -lt 60))";

        /// <summary>게임을 켤 때 받은 실행 옵션 (Steam 시작 옵션)을 그대로 다시 넘겨요.</summary>
        static string LaunchArgs()
        {
            var sb = new System.Text.StringBuilder();
            var args = Environment.GetCommandLineArgs();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i].IndexOf('"') >= 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                bool q = args[i].Length == 0 || args[i].IndexOf(' ') >= 0;
                sb.Append(q ? "\"" + args[i].TrimEnd('\\') + "\"" : args[i]);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 게임 재시작. 저장 안 한 레벨이 있어도 강제로 (게임이 종료를 막으면 프로세스를 끝내요).
        /// 도우미 PowerShell: 게임이 꺼지길 기다렸다가 (20초 넘게 안 꺼지면 강제 종료) 다시 켜기.
        /// 기다리는 시간이 짧으면 안 돼요: 꺼지는 동안 UMM이 모든 모드의 설정을 저장하는데, 그 도중에 끊으면 설정 파일이 깨져요.
        ///
        /// UMM을 켜 주는 doorstop은 DOORSTOP_INITIALIZED 환경 변수가 이미 있으면 아무것도 안 해요 (UMM과 모든 모드가 안 켜져요).
        /// 이 값은 자식 프로세스로 이어져서 지우고 띄워요. Steam이 이 값을 물려받은 채 떠 있으면 Steam으로 켠 게임도 똑같아지니,
        /// Steam을 거치지 않고 게임 exe를 바로 켜요 (Steam이 준 SteamAppId 등은 그대로 이어져요). 안 켜지면 Steam으로.
        /// </summary>
        public static void Restart()
        {
            // 여러 번 눌러도 도우미는 하나만 (둘이면 게임이 동시에 두 개 켜져서, 한쪽은 모드 파일을 반쯤 복사된 채로 읽어요)
            if (restarting) return;
            restarting = true;
            EditorWindow.SaveNow(); // 고치던 게 있으면 저장부터 (다시 켜기 도우미가 기다리는 시간에 안 걸리게)
            if (Overlay.Instance != null) Overlay.Instance.FlushCounts();
            if (Plat.Mac)
            {
                try { MacShell.Restart(Process.GetCurrentProcess().Id, Path.Combine(Main.Mod.Path, "restart.log")); }
                catch (Exception e)
                {
                    Main.Log("Restart helper failed: " + e.Message);
                    restarting = false;
                    message = RestartError = Loc.T("자동으로 다시 켤 수 없어요. 게임을 직접 껐다 켜 주세요");
                    return;
                }
                Quit();
                return;
            }
            try
            {
                var me = Process.GetCurrentProcess();
                string exe = "";
                try { exe = me.MainModule.FileName; } catch (Exception) { }
                if (!File.Exists(exe)) try { exe = Environment.GetEnvironmentVariable("DOORSTOP_PROCESS_PATH") ?? ""; } catch (Exception) { }
                if (!File.Exists(exe)) exe = "";
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + RestartScript + "\"")
                { UseShellExecute = false, CreateNoWindow = true };
                var drop = new List<string>();
                foreach (System.Collections.DictionaryEntry kv in psi.EnvironmentVariables)
                    if (((string)kv.Key).StartsWith("DOORSTOP", StringComparison.OrdinalIgnoreCase)) drop.Add((string)kv.Key);
                foreach (var k in drop) psi.EnvironmentVariables.Remove(k);
                // 경로에 따옴표·한글이 있어도 되게 명령 글이 아니라 환경 변수로 넘겨요
                psi.EnvironmentVariables["ADKV_PID"] = me.Id.ToString();
                psi.EnvironmentVariables["ADKV_EXE"] = exe;
                psi.EnvironmentVariables["ADKV_ARGS"] = LaunchArgs();
                psi.EnvironmentVariables["ADKV_LOG"] = Path.Combine(Main.Mod.Path, "restart.log");
                psi.EnvironmentVariables["ADKV_UMM"] = Path.Combine(Application.dataPath, "Managed/UnityModManager/Log.txt");
                Process.Start(psi);
            }
            catch (Exception e)
            {
                // 다시 켜 줄 도우미가 없으면 끄지 않아요
                Main.Log("Restart helper failed: " + e.Message);
                restarting = false;
                message = RestartError = Loc.T("자동으로 다시 켤 수 없어요. 게임을 직접 껐다 켜 주세요");
                return;
            }
            Quit();
        }

        static void Quit()
        {
            Main.SaveSettings();
            if (HasUnsavedLevel())
            {
                // 게임이 "저장 안 한 레벨" 때문에 종료를 막으니 바로 끝내요
                try { Process.GetCurrentProcess().Kill(); } catch (Exception) { }
            }
            Application.Quit();
        }

        // ── 화면 알림 (새 버전이 있거나 받는 중이면 오른쪽 위에 잠깐. 다 받으면 가운데 창: UpdatePrompt) ──
        static double toastUntil = -1;  // 상태가 바뀌면 다시 띄워요
        static GUIStyle toastBox, toastText, toastBtn; static int toastVer = -1;

        public static void DrawToast()
        {
            if (restarting) return;
            bool avail = state == State.Available || state == State.Downloading;
            if (!avail) { toastUntil = -1; return; }
            if (toastUntil < 0) toastUntil = InputHook.Now + 15.0;
            if (InputHook.Now > toastUntil) return;
            if (toastBox == null || toastVer != Ui.FontVersion)
            {
                toastVer = Loc.Version;
                toastBox = new GUIStyle(GUI.skin.box);
                toastText = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
                toastText.normal.textColor = new Color(0.95f, 0.95f, 0.97f, 1);
                toastBtn = new GUIStyle(GUI.skin.button) { fontSize = 13 };
                var uf = Ui.UiFont;
                if (uf != null) toastText.font = toastBtn.font = uf;
            }
            float x = Screen.width - 340, y = 20;
            GUI.Box(new Rect(x, y, 320, 82), GUIContent.none, toastBox);
            string title = state == State.Downloading ? Loc.F("ADOFAI KeyViewer v{0} 받는 중…", availableVersion)
                : Loc.F("ADOFAI KeyViewer 새 버전 v{0} 이 있어요", availableVersion);
            GUI.Label(new Rect(x + 12, y + 8, 296, 36), title, toastText);
            if (state == State.Available)
            {
                if (GUI.Button(new Rect(x + 12, y + 46, 110, 26), Loc.T("업데이트"), toastBtn)) DownloadAsync();
            }
            if (GUI.Button(new Rect(x + 130, y + 46, 80, 26), Loc.T("나중에"), toastBtn)) toastUntil = 0;
        }
    }
}
