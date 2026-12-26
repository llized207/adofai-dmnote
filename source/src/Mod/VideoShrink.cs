// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 영상 화질 줄이기: 윈도우에 들어 있는 변환기(Windows.Media.Transcoding)로 mp4 (H.264)를 새로 만들어요.
    /// 게임(Mono)에서는 그 기능을 바로 못 불러서 윈도우 PowerShell을 창 없이 한 번 실행해 부탁해요.
    /// 원본 파일은 건드리지 않고, 인터넷도 안 써요. 경로는 환경 변수로 넘겨요 (한글 경로·따옴표 문제 없음).
    /// </summary>
    public static class VideoShrink
    {
        public sealed class Job
        {
            public string Input, Output, Error;
            public volatile bool Done, Cancelled;
            public DateTime Started = DateTime.UtcNow;
            internal Process Proc;
            public int Seconds { get { return (int)(DateTime.UtcNow - Started).TotalSeconds; } }
        }

        static Job current;
        public static Job Current { get { return current; } }

        // 큰따옴표를 쓰지 않아요 (명령줄로 그대로 넘기려고)
        public const string Script = @"
$ErrorActionPreference = 'Stop'
try {
  Add-Type -AssemblyName System.Runtime.WindowsRuntime
  $null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
  $null = [Windows.Storage.StorageFolder, Windows.Storage, ContentType = WindowsRuntime]
  $null = [Windows.Media.Transcoding.MediaTranscoder, Windows.Media.Transcoding, ContentType = WindowsRuntime]
  $null = [Windows.Media.Transcoding.PrepareTranscodeResult, Windows.Media.Transcoding, ContentType = WindowsRuntime]
  $null = [Windows.Media.MediaProperties.MediaEncodingProfile, Windows.Media.MediaProperties, ContentType = WindowsRuntime]
  $all = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
  $asOp = $all | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
  $asAct = $all | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncActionWithProgress`1' } | Select-Object -First 1
  function Await($op, $type) { $t = $asOp.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(); $t.Result }
  $fileT = [Windows.Storage.StorageFile]
  $src = Await ([Windows.Storage.StorageFile]::GetFileFromPathAsync($env:KV_IN)) $fileT
  $dir = Await ([Windows.Storage.StorageFolder]::GetFolderFromPathAsync($env:KV_DIR)) ([Windows.Storage.StorageFolder])
  $old = Await ([Windows.Media.MediaProperties.MediaEncodingProfile]::CreateFromFileAsync($src)) ([Windows.Media.MediaProperties.MediaEncodingProfile])
  foreach ($hw in @($true, $false)) {
    try {
      $dst = Await ($dir.CreateFileAsync($env:KV_NAME, [Windows.Storage.CreationCollisionOption]::ReplaceExisting)) $fileT
      $p = [Windows.Media.MediaProperties.MediaEncodingProfile]::CreateMp4([Windows.Media.MediaProperties.VideoEncodingQuality]::HD720p)
      $p.Video.Width = [uint32]$env:KV_W
      $p.Video.Height = [uint32]$env:KV_H
      $p.Video.Bitrate = [uint32]$env:KV_RATE
      if ($old.Video -and $old.Video.FrameRate.Numerator -gt 0 -and $old.Video.FrameRate.Denominator -gt 0) {
        $p.Video.FrameRate.Numerator = $old.Video.FrameRate.Numerator
        $p.Video.FrameRate.Denominator = $old.Video.FrameRate.Denominator
      }
      if (-not $old.Audio) { $p.Audio = $null }
      $tc = New-Object Windows.Media.Transcoding.MediaTranscoder
      $tc.HardwareAccelerationEnabled = $hw
      $r = Await ($tc.PrepareFileTranscodeAsync($src, $dst, $p)) ([Windows.Media.Transcoding.PrepareTranscodeResult])
      if (-not $r.CanTranscode) { throw ('CanTranscode: ' + $r.FailureReason) }
      $t = $asAct.MakeGenericMethod([double]).Invoke($null, @($r.TranscodeAsync()))
      $t.Wait()
      break
    } catch { if (-not $hw) { throw } }
  }
  exit 0
} catch {
  $m = $_.Exception
  while ($m.InnerException) { $m = $m.InnerException }
  try { [System.IO.File]::WriteAllText($env:KV_LOG, $m.Message) } catch { }
  exit 1
}
";

        /// <summary>시작해요. 이미 하고 있으면 null.</summary>
        public static Job Start(string input, string dir, int w, int h, long bitrate)
        {
            if (current != null) return null;
            var job = new Job();
            job.Input = Path.GetFullPath(input);
            dir = Path.GetFullPath(dir);
            string name = "shrink-" + Guid.NewGuid().ToString("N") + ".mp4";
            job.Output = Path.Combine(dir, name);
            string log = job.Output + ".log";
            current = job;
            new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    if (Plat.Mac) MacConvert(job, Math.Min(w, h));
                    else {
                    string exe = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe");
                    if (!File.Exists(exe)) throw new Exception(DMNoteKeyViewer.Core.Loc.T("윈도우 변환기를 찾을 수 없어요"));
                    var si = new ProcessStartInfo(exe, "-NoLogo -NoProfile -NonInteractive -Command \"" + OneLine(Script) + "\"")
                    { UseShellExecute = false, CreateNoWindow = true };
                    si.EnvironmentVariables["KV_IN"] = job.Input;
                    si.EnvironmentVariables["KV_DIR"] = dir;
                    si.EnvironmentVariables["KV_NAME"] = name;
                    si.EnvironmentVariables["KV_LOG"] = log;
                    si.EnvironmentVariables["KV_W"] = w.ToString();
                    si.EnvironmentVariables["KV_H"] = h.ToString();
                    si.EnvironmentVariables["KV_RATE"] = bitrate.ToString();
                    using (var p = Process.Start(si))
                    {
                        job.Proc = p;
                        if (job.Cancelled) Kill(job);
                        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
                        p.WaitForExit();
                        job.Proc = null;
                        if (!job.Cancelled && p.ExitCode != 0)
                            job.Error = File.Exists(log) ? File.ReadAllText(log).Trim() : "exit " + p.ExitCode;
                    }
                    }
                    if (job.Error == null && !job.Cancelled && (!File.Exists(job.Output) || new FileInfo(job.Output).Length < 1024)) job.Error = "0 byte";
                }
                catch (Exception e) { job.Error = e.Message; }
                try { File.Delete(log); } catch (Exception) { }
                if (job.Error != null || job.Cancelled) { try { File.Delete(job.Output); } catch (Exception) { } }
                if (job.Error != null) Main.Log("영상 화질 줄이기 실패: " + job.Error);
                job.Done = true;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.VideoShrink" }.Start();
            return job;
        }

        /// <summary>맥에 들어 있는 변환기(avconvert)로. 크기는 정해진 것 중에서 골라요.</summary>
        static void MacConvert(Job job, int size)
        {
            string preset = size >= 1080 ? "Preset1920x1080" : size >= 720 ? "Preset1280x720" : size >= 480 ? "Preset640x480" : "PresetMediumQuality";
            var si = new ProcessStartInfo("/usr/bin/avconvert", "--source \"" + job.Input + "\" --output \"" + job.Output + "\" --preset " + preset)
            { UseShellExecute = false, RedirectStandardError = true };
            MacShell.Clean(si);
            using (var p = Process.Start(si))
            {
                job.Proc = p;
                if (job.Cancelled) Kill(job);
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit();
                job.Proc = null;
                if (!job.Cancelled && p.ExitCode != 0) job.Error = err.Trim().Length > 0 ? err.Trim() : "exit " + p.ExitCode;
            }
        }

        /// <summary>줄바꿈을 없애요 (명령줄에 한 줄로). 문장 끝에만 ;를 붙여요.</summary>
        public static string OneLine(string s)
        {
            var sb = new StringBuilder();
            foreach (var raw in s.Split('\n'))
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                sb.Append(l);
                sb.Append(l.EndsWith("{", StringComparison.Ordinal) ? " " : "; ");
            }
            return sb.ToString().Trim();
        }

        static void Kill(Job j) { try { var p = j.Proc; if (p != null && !p.HasExited) p.Kill(); } catch (Exception) { } }

        public static void Cancel()
        {
            var j = current;
            if (j == null || j.Done) return;
            j.Cancelled = true;
            Kill(j);
        }

        /// <summary>끝난 작업을 꺼내요 (아직이면 null).</summary>
        public static Job Take()
        {
            var j = current;
            if (j == null || !j.Done) return null;
            current = null;
            return j;
        }
    }
}
