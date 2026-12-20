// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
// 개발용 미리보기: 프리셋을 Unity와 같은 텍스처·그리기 명령으로 합성해 PNG로 저장해요.
// 사용: mono Preview.exe preset.json out.png [--tab id] [--scale 1] [--t 1.0] [--press "A@0-0.4,S@0.2-"]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using DMNoteKeyViewer.Core;

class Tex
{
    public int W, H;
    public byte[] Rgba; // straight, 첫 줄 = 아래 (Unity 순서)
}

class Gfx : IGfx
{
    public object Upload(Canvas c) { return new Tex { W = c.W, H = c.H, Rgba = c.ToRgba32(true) }; }
    public void Free(object tex) { }
    public Img Decode(byte[] data, string ext)
    {
        if (Png.Is(data)) return Png.Decode(data);
        var anim = AnimCodec.Decode(data);
        if (anim != null) return anim;
        if (ext != "png" && ext != "jpg" && ext != "jpeg") return null; // Unity LoadImage와 같게
        string tmp = Path.GetTempFileName();
        File.WriteAllBytes(tmp, data);
        var psi = new ProcessStartInfo("python3", "-I -c \"import sys;from PIL import Image;im=Image.open(sys.argv[1]).convert('RGBA');sys.stdout.buffer.write(im.size[0].to_bytes(4,'little')+im.size[1].to_bytes(4,'little')+im.tobytes())\" " + tmp)
        { UseShellExecute = false, RedirectStandardOutput = true };
        var p = Process.Start(psi);
        var ms = new MemoryStream();
        p.StandardOutput.BaseStream.CopyTo(ms);
        p.WaitForExit();
        File.Delete(tmp);
        var b = ms.ToArray();
        if (b.Length < 8) return null;
        int w = BitConverter.ToInt32(b, 0), h = BitConverter.ToInt32(b, 4);
        var img = new Img { W = w, H = h, Rgba = new byte[w * h * 4] };
        Buffer.BlockCopy(b, 8, img.Rgba, 0, w * h * 4);
        return img;
    }
}

static class Bench
{
    static int Main(string[] args)
    {
        var preset = Preset.Load(File.ReadAllText(args[0]));
        string tab = args.Length > 1 ? args[1] : preset.DefaultTabId();
        var scene = new Scene(preset, tab, 1f, new Gfx());
        var labels = new List<string>();
        foreach (var k in scene.Layout.Keys) if (k.HasName) labels.Add(k.Names[0]);
        Console.WriteLine("키 " + labels.Count);
        var rnd = new Random(1);
        var cmds = new List<DrawCmd>(256);
        var down = new Dictionary<string, double>();
        double fps = 240, dur = 30;
        int frames = (int)(fps * dur);
        // 데우기
        for (int f = 0; f < 200; f++) { cmds.Clear(); scene.Pump(f / fps); scene.Stats.Tick(f / fps); scene.BuildCommands(f / fps, cmds); }
        GC.Collect();
        long a0 = GC.GetAllocatedBytesForCurrentThread();
        int g0 = GC.CollectionCount(0);
        var sw = Stopwatch.StartNew();
        long tApply = 0, tPump = 0, tBuild = 0; int maxCmds = 0;
        var w = new Stopwatch();
        for (int f = 0; f < frames; f++)
        {
            double t = 1 + f / fps;
            w.Restart();
            foreach (var l in labels)
            {
                double up;
                if (down.TryGetValue(l, out up)) { if (t >= up) { scene.Apply(new InputEvent { Labels = new[] { l }, Down = false, Time = t }); down.Remove(l); } }
                else if (rnd.NextDouble() < 8.0 / fps) { scene.Apply(new InputEvent { Labels = new[] { l }, Down = true, Time = t }); down[l] = t + 0.03 + rnd.NextDouble() * 0.3; }
            }
            tApply += w.ElapsedTicks; w.Restart();
            scene.Pump(t); scene.Stats.Tick(t);
            tPump += w.ElapsedTicks; w.Restart();
            cmds.Clear(); scene.BuildCommands(t, cmds);
            tBuild += w.ElapsedTicks;
            if (cmds.Count > maxCmds) maxCmds = cmds.Count;
        }
        sw.Stop();
        long alloc = GC.GetAllocatedBytesForCurrentThread() - a0;
        Func<long, double> ms = ticks => ticks * 1000.0 / Stopwatch.Frequency / frames;
        Console.WriteLine(string.Format("프레임당: 입력 {0:0.0000}ms  펌프 {1:0.0000}ms  명령 {2:0.0000}ms  합계 {3:0.0000}ms  명령수 최대 {4}", ms(tApply), ms(tPump), ms(tBuild), sw.Elapsed.TotalMilliseconds / frames, maxCmds));
        Console.WriteLine(string.Format("할당: 프레임당 {0:0} B (입력 이벤트 시뮬 포함)  GC0 {1}회", alloc / (double)frames, GC.CollectionCount(0) - g0));
        return 0;
    }
}
