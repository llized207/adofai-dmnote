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

static class Program
{
    static int Main(string[] args)
    {
        string presetPath = args[0], outPath = args[1];
        string tab = null, press = "";
        float scale = 1f, view = 1f;
        double t = 1.0;
        for (int i = 2; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--tab": tab = args[++i]; break;
                case "--scale": scale = float.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--t": t = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--press": press = args[++i]; break;
            }
        }
        view = scale;
        var sw = Stopwatch.StartNew();
        var preset = Preset.Load(File.ReadAllText(presetPath));
        Console.WriteLine("탭: " + string.Join(", ", preset.Tabs.ConvertAll(x => x.Id + "(" + x.Name + ")").ToArray()));
        tab = tab ?? preset.DefaultTabId();
        var scene = new Scene(preset, tab, scale, new Gfx());
        Console.WriteLine("굽기 " + sw.ElapsedMilliseconds + "ms, 키 " + scene.Layout.Keys.Count + ", 범위 " + scene.BoundsX + "," + scene.BoundsY + " " + scene.BoundsW + "x" + scene.BoundsH);
        foreach (var w in scene.Warnings) Console.WriteLine("경고: " + w);

        // 입력 시나리오: "A@0-0.4" = 0초에 누르고 0.4초에 뗌, "S@0.2-" = 계속 누름
        var events = new List<InputEvent>();
        foreach (var part in press.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int at = part.LastIndexOf('@');
            string label = part.Substring(0, at);
            string[] range = part.Substring(at + 1).Split('-');
            double down = double.Parse(range[0], CultureInfo.InvariantCulture);
            events.Add(new InputEvent { Labels = new[] { label }, Down = true, Time = down });
            if (range.Length > 1 && range[1] != "")
                events.Add(new InputEvent { Labels = new[] { label }, Down = false, Time = double.Parse(range[1], CultureInfo.InvariantCulture) });
        }
        events.Sort((a, b) => a.Time.CompareTo(b.Time));
        var cmds = new List<DrawCmd>();
        if (Environment.GetEnvironmentVariable("SIM") != null)
        {
            // 60fps로 시간을 흘려요 (그래프 기록 등)
            int ei = 0;
            for (double ft = 0; ft < t; ft += 1 / 60.0)
            {
                while (ei < events.Count && events[ei].Time <= ft) scene.Apply(events[ei++]);
                if (Environment.GetEnvironmentVariable("CURSIM") != null)
                {
                    // 커서: 원을 그리며 움직여요
                    float cu = 0.5f + 0.3f * (float)Math.Cos(ft * 4), cv = 0.5f + 0.3f * (float)Math.Sin(ft * 4);
                    float pu = 0.5f + 0.3f * (float)Math.Cos((ft - 1 / 60.0) * 4), pv = 0.5f + 0.3f * (float)Math.Sin((ft - 1 / 60.0) * 4);
                    scene.Pointer((cu - pu) * 1920, (cv - pv) * 1080, cu, cv, ft);
                }
                scene.BuildCommands(ft, cmds);
            }
            while (ei < events.Count && events[ei].Time <= t) scene.Apply(events[ei++]);
        }
        else foreach (var e in events) if (e.Time <= t) scene.Apply(e);

        var axisEnv = Environment.GetEnvironmentVariable("AXIS"); // "WHEEL:VERTICAL=0.125@0.5"
        if (axisEnv != null)
            foreach (var a in axisEnv.Split(','))
            {
                int eq = a.LastIndexOf('='), at = a.LastIndexOf('@');
                scene.Axis(a.Substring(0, eq), double.Parse(a.Substring(eq + 1, at - eq - 1), CultureInfo.InvariantCulture), double.Parse(a.Substring(at + 1), CultureInfo.InvariantCulture));
            }
        scene.BuildCommands(t, cmds);

        if (Environment.GetEnvironmentVariable("DUMP_Y") != null)
        {
            float py = float.Parse(Environment.GetEnvironmentVariable("DUMP_Y"), CultureInfo.InvariantCulture) / view + scene.BoundsY;
            float pxx = float.Parse(Environment.GetEnvironmentVariable("DUMP_X"), CultureInfo.InvariantCulture) / view + scene.BoundsX;
            int ci = 0;
            foreach (var c in cmds) { if (c.Kind == CmdKind.Texture && pxx >= c.X && pxx <= c.X + c.W && py >= c.Y - 3 && py <= c.Y + c.H + 3) { var tx = c.Tex as Tex; Console.WriteLine(string.Format("#{0} y {1:0.000}..{2:0.000} x {3:0.0}+{4:0.0} v {5:0.000}+{6:0.000} tint {7:0.00},{8:0.00} tex {9}x{10} vg {11}", ci, c.Y, c.Y + c.H, c.X, c.W, c.V, c.VH, c.Tint.R, c.Tint.A, tx != null ? tx.W : 0, tx != null ? tx.H : 0, c.VGrad)); } ci++; }
        }
        int ow = (int)Math.Ceiling(scene.BoundsW * view) + 2, oh = (int)Math.Ceiling(scene.BoundsH * view) + 2;
        var outPx = new float[ow * oh * 4]; // premult
        var texts = new StringBuilder("[");
        foreach (var c in cmds)
        {
            if (c.Kind == CmdKind.Texture && c.Extra is TriMesh) { Tris(outPx, ow, oh, c, (TriMesh)c.Extra, scene.BoundsX, scene.BoundsY, view); continue; }
            if (c.Kind == CmdKind.Texture) { if (c.Tex is Tex) Blit(outPx, ow, oh, c, (Tex)c.Tex, scene.BoundsX, scene.BoundsY, view); }
            else
            {
                if (texts.Length > 1) texts.Append(',');
                texts.Append(Json.Write(new Dictionary<string, object> {
                    {"x", (double)((c.X - scene.BoundsX) * view)}, {"y", (double)((c.Y - scene.BoundsY) * view)},
                    {"w", (double)(c.W * view)}, {"h", (double)(c.H * view)}, {"rot", (double)c.Rotation},
                    {"text", c.Text}, {"size", (double)(c.FontSize * view)}, {"bold", c.Bold},
                    {"color", new List<object>{(double)c.Tint.R,(double)c.Tint.G,(double)c.Tint.B,(double)c.Tint.A}},
                }));
            }
        }
        texts.Append(']');
        var raw = new byte[ow * oh * 4];
        for (int i = 0; i < ow * oh; i++)
        {
            float a = outPx[i * 4 + 3];
            for (int k = 0; k < 3; k++) raw[i * 4 + k] = (byte)Math.Max(0, Math.Min(255, Math.Round(a > 1e-4 ? outPx[i * 4 + k] / a * 255 : 0)));
            raw[i * 4 + 3] = (byte)Math.Max(0, Math.Min(255, Math.Round(a * 255)));
        }
        File.WriteAllBytes(outPath + ".rgba", raw);
        File.WriteAllText(outPath + ".texts.json", texts.ToString());
        File.WriteAllText(outPath + ".size", ow + " " + oh);
        Console.WriteLine("명령 " + cmds.Count + "개, 총 " + sw.ElapsedMilliseconds + "ms");
        return 0;
    }

    // Unity GUI.DrawTextureWithTexCoords + GUIUtility.RotateAroundPivot 와 같은 합성 (straight alpha 블렌드)
    static void Blit(float[] dst, int ow, int oh, DrawCmd c, Tex tex, float bx, float by, float view)
    {
        if (c.Affine) { BlitAffine(dst, ow, oh, c, tex, bx, by, view); return; }
        double rad = c.Rotation * Math.PI / 180.0;
        float cs = (float)Math.Cos(rad), sn = (float)Math.Sin(rad);
        float pvx = c.PivotX, pvy = c.PivotY;
        // 사각형 네 꼭짓점을 돌려 화면 범위 구하기
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        float[] xs = { c.X, c.X + c.W, c.X + c.W, c.X }, ys = { c.Y, c.Y, c.Y + c.H, c.Y + c.H };
        for (int i = 0; i < 4; i++)
        {
            float dx = xs[i] - pvx, dy = ys[i] - pvy;
            float X = pvx + dx * cs - dy * sn, Y = pvy + dx * sn + dy * cs;
            minX = Math.Min(minX, X); minY = Math.Min(minY, Y); maxX = Math.Max(maxX, X); maxY = Math.Max(maxY, Y);
        }
        int x0 = Math.Max(0, (int)Math.Floor((minX - bx) * view) - 1), x1 = Math.Min(ow - 1, (int)Math.Ceiling((maxX - bx) * view) + 1);
        int y0 = Math.Max(0, (int)Math.Floor((minY - by) * view) - 1), y1 = Math.Min(oh - 1, (int)Math.Ceiling((maxY - by) * view) + 1);
        for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float X = (px + 0.5f) / view + bx, Y = (py + 0.5f) / view + by;
                float dx = X - pvx, dy = Y - pvy;
                float lx = pvx + dx * cs + dy * sn - c.X, ly = pvy - dx * sn + dy * cs - c.Y; // 역회전
                if (lx < 0 || ly < 0 || lx >= c.W || ly >= c.H) continue;
                float u = c.U + lx / c.W * c.UW;
                float v = c.V + (1f - ly / c.H) * c.VH;
                float r, g, b, a;
                Sample(tex, u, v, out r, out g, out b, out a);
                var tn = c.Tint;
                if (c.VGrad) { float f = ly / c.H; tn = new RGBA(tn.R + (c.Tint2.R - tn.R) * f, tn.G + (c.Tint2.G - tn.G) * f, tn.B + (c.Tint2.B - tn.B) * f, tn.A + (c.Tint2.A - tn.A) * f); }
                r *= tn.R; g *= tn.G; b *= tn.B; a *= tn.A;
                int o = (py * ow + px) * 4;
                float k = 1 - a;
                dst[o] = r * a + dst[o] * k; dst[o + 1] = g * a + dst[o + 1] * k; dst[o + 2] = b * a + dst[o + 2] * k; dst[o + 3] = a + dst[o + 3] * k;
            }
    }

    static void Tris(float[] dst, int ow, int oh, DrawCmd c, TriMesh m, float bx, float by, float view)
    {
        double rad = c.Rotation * Math.PI / 180.0;
        float cs = (float)Math.Cos(rad), sn = (float)Math.Sin(rad);
        var P = m.Pos; var C = m.Col;
        float[] X = new float[3], Y = new float[3];
        for (int i = 0; i + 2 < C.Count; i += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                float lx = c.X + P[2 * (i + k)], ly = c.Y + P[2 * (i + k) + 1];
                float dx = lx - c.PivotX, dy = ly - c.PivotY;
                X[k] = (c.PivotX + dx * cs - dy * sn - bx) * view; Y[k] = (c.PivotY + dx * sn + dy * cs - by) * view;
            }
            float den = (Y[1] - Y[2]) * (X[0] - X[2]) + (X[2] - X[1]) * (Y[0] - Y[2]);
            if (Math.Abs(den) < 1e-9f) continue;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(X[0], Math.Min(X[1], X[2])))), x1 = Math.Min(ow - 1, (int)Math.Ceiling(Math.Max(X[0], Math.Max(X[1], X[2]))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(Y[0], Math.Min(Y[1], Y[2])))), y1 = Math.Min(oh - 1, (int)Math.Ceiling(Math.Max(Y[0], Math.Max(Y[1], Y[2]))));
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    float sx = px + 0.5f, sy = py + 0.5f;
                    float w0 = ((Y[1] - Y[2]) * (sx - X[2]) + (X[2] - X[1]) * (sy - Y[2])) / den;
                    float w1 = ((Y[2] - Y[0]) * (sx - X[2]) + (X[0] - X[2]) * (sy - Y[2])) / den;
                    float w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                    float r = C[i].R * w0 + C[i + 1].R * w1 + C[i + 2].R * w2;
                    float g = C[i].G * w0 + C[i + 1].G * w1 + C[i + 2].G * w2;
                    float b = C[i].B * w0 + C[i + 1].B * w1 + C[i + 2].B * w2;
                    float a = (C[i].A * w0 + C[i + 1].A * w1 + C[i + 2].A * w2) * c.Tint.A;
                    int o = (py * ow + px) * 4;
                    float kk = 1 - a;
                    dst[o] = r * a + dst[o] * kk; dst[o + 1] = g * a + dst[o + 1] * kk; dst[o + 2] = b * a + dst[o + 2] * kk; dst[o + 3] = a + dst[o + 3] * kk;
                }
        }
    }

    static void BlitAffine(float[] dst, int ow, int oh, DrawCmd c, Tex tex, float bx, float by, float view)
    {
        float det = c.A * c.D - c.B * c.C;
        if (Math.Abs(det) < 1e-9f) return;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        float[] us = { c.X, c.X + c.W, c.X + c.W, c.X }, vs = { c.Y, c.Y, c.Y + c.H, c.Y + c.H };
        for (int i = 0; i < 4; i++)
        {
            float X = c.A * us[i] + c.B * vs[i] + c.E, Y = c.C * us[i] + c.D * vs[i] + c.F;
            minX = Math.Min(minX, X); minY = Math.Min(minY, Y); maxX = Math.Max(maxX, X); maxY = Math.Max(maxY, Y);
        }
        int x0 = Math.Max(0, (int)Math.Floor((minX - bx) * view) - 1), x1 = Math.Min(ow - 1, (int)Math.Ceiling((maxX - bx) * view) + 1);
        int y0 = Math.Max(0, (int)Math.Floor((minY - by) * view) - 1), y1 = Math.Min(oh - 1, (int)Math.Ceiling((maxY - by) * view) + 1);
        for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float X = (px + 0.5f) / view + bx - c.E, Y = (py + 0.5f) / view + by - c.F;
                float lx = (c.D * X - c.B * Y) / det - c.X, ly = (-c.C * X + c.A * Y) / det - c.Y;
                if (lx < 0 || ly < 0 || lx >= c.W || ly >= c.H) continue;
                float r, g, b, a;
                Sample(tex, c.U + lx / c.W * c.UW, c.V + (1f - ly / c.H) * c.VH, out r, out g, out b, out a);
                r *= c.Tint.R; g *= c.Tint.G; b *= c.Tint.B; a *= c.Tint.A;
                int o = (py * ow + px) * 4;
                float k = 1 - a;
                dst[o] = r * a + dst[o] * k; dst[o + 1] = g * a + dst[o + 1] * k; dst[o + 2] = b * a + dst[o + 2] * k; dst[o + 3] = a + dst[o + 3] * k;
            }
    }

    static void Sample(Tex t, float u, float v, out float r, out float g, out float b, out float a)
    {
        float x = u * t.W - 0.5f, y = v * t.H - 0.5f;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        float fx = x - x0, fy = y - y0;
        r = g = b = a = 0;
        for (int j = 0; j < 2; j++)
            for (int i = 0; i < 2; i++)
            {
                float w = (i == 0 ? 1 - fx : fx) * (j == 0 ? 1 - fy : fy);
                int xx = Math.Max(0, Math.Min(t.W - 1, x0 + i)), yy = Math.Max(0, Math.Min(t.H - 1, y0 + j));
                int o = (yy * t.W + xx) * 4;
                r += t.Rgba[o] / 255f * w; g += t.Rgba[o + 1] / 255f * w; b += t.Rgba[o + 2] / 255f * w; a += t.Rgba[o + 3] / 255f * w;
            }
    }
}
