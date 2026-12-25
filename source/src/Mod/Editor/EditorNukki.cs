// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 그림판의 누끼 도구.
    ///  - 자동·AI·배경색: 한 번에. 외곽선: 둘러 그린 선 안에서 경계를 찾아서.
    ///  - 남길 곳·지울 곳: 이미 딴 그림에 칠해서 계속 다듬기 (저장했다 다시 열어도).
    /// 방금 한 것은 막대를 움직이면 다시 계산해요. 오래 걸리는 계산은 다른 스레드에서.
    /// </summary>
    public sealed partial class EditorWindow
    {
        /// <summary>한 번의 누끼 작업: 넣은 것과 결과.</summary>
        sealed class NukDone
        {
            public string Kind;                 // ai / bg / line / keep / erase
            public byte[] Base; public float[] A0; // 지우기 전 그림, 하기 전의 남기는 정도 (칠하기·더하기)
            public byte[] Bg; public int X = -1, Y = -1; // 배경색
            public List<float> Pts; public float Radius; public bool Add; // 외곽선·칠하기
            public bool Pro;                    // 고급 AI로 한 것
            public float[] LineAi;              // 외곽선 안을 AI가 본 것 (막대를 움직일 때 다시 안 구하게)
            public float Range, Tol, Spread; public bool Keep;
            public float[] A;                   // 결과: 남기는 정도
            public PaintLayer Layer; public int Version, Undos;
        }

        sealed class NukJob
        {
            public NukDone D; public bool Again; public int W, H; public string File; public CutNet Net; public float Began;
            public volatile float Progress; public volatile bool Stop, Done;
            public float[] Ai; public Exception Err;
        }

        const int NukDrag = -1;
        static string nukMode = "auto"; // auto / ai / bg / line / keep / erase
        static float nukRange, nukTol = 0.1f, nukSpread = 0.35f, nukSize = 24; static bool nukKeep = true, nukAdd;
        NukJob nukJob; NukDone nukLast; CutNet nukNet; List<float> nukPts;
        float[] nukAi; byte[] nukAiOf; bool nukAiPro; // 같은 그림이면 다시 계산하지 않게

        bool NukLive { get { return nukLast != null && paint != null && paint.Cur == nukLast.Layer && paint.Cur.Doc.Version == nukLast.Version && paint.UndoCount == nukLast.Undos; } }
        bool NukPen { get { return ptool == PT.Nukki && (nukMode == "keep" || nukMode == "erase"); } }

        /// <summary>이미지 패널의 [누끼 따기]: 그림판을 열고 바로 시작해요. 이미 딴 그림이면 이어서 다듬기.</summary>
        void OpenNukki(Dictionary<string, object> el, int pose)
        {
            OpenPaint(el, pose);
            if (paint == null || paintEl == null) return;
            ptool = PT.Nukki; nukRange = 0; nukTol = 0.1f; nukKeep = true; nukAdd = false; nukMode = "auto";
            if (paint.Cur.KeepOriginal) nukMode = "keep";
            else if (paint.Layers.Count == 1) StartNukki();
        }

        string NukkiTip()
        {
            switch (nukMode)
            {
                case "bg": return "지울 배경을 누르면 이어진 같은 색이 지워져요";
                case "line": return "남기고 싶은 부분을 대충 둘러 그려 주세요. 안쪽 경계에 맞춰 따요";
                case "keep": return "잘못 지워진 곳을 칠하면 비슷한 곳까지 되살아나요 · [ ]: 굵기";
                case "erase": return "덜 지워진 곳을 칠하면 비슷한 곳까지 지워져요 · [ ]: 굵기";
                default: return "모자란 곳은 [남길 곳]·[지울 곳]으로 칠해서 다듬을 수 있어요";
            }
        }

        void NukkiPanel(Event e, float x, float y, float w)
        {
            var names = new[] { "자동", "auto", "AI", "ai", "배경색", "bg", "외곽선", "line", "남길 곳", "keep", "지울 곳", "erase" };
            for (int i = 0; i < 6; i++)
                if (PBtn(x + i % 3 * 64, y + i / 3 * 32, 60, 28, names[i * 2], nukMode == names[i * 2 + 1], true) && nukMode != names[i * 2 + 1]) { nukMode = names[i * 2 + 1]; nukPts = null; }
            y += 68;
            string about = nukMode == "ai" ? "그림에서 물체를 찾아 남겨요" : nukMode == "bg" ? "단색 배경에 잘 맞아요" : nukMode == "line" ? "둘러 그린 안쪽에서 물체를 찾아요"
                : nukMode == "keep" ? "칠해서 되살리기" : nukMode == "erase" ? "칠해서 지우기" : "배경을 보고 알맞은 방법을 골라요";
            Ui.Text(Ui.R(x, y, w, 18), about, 10.5f, Ui.Dim);
            y += 24;
            bool live = NukLive;
            if (NukPen)
            {
                PSlide(e, "ns", "굵기", x, ref y, w, ref nukSize, 1, MaxBrush, true, "px");
                PSlide(e, "np", "넓히는 정도", x, ref y, w, ref nukSpread, 0, 1, false, "%");
                Ui.Text(Ui.R(x, y, w, 34), "0%면 칠한 곳만 바뀌어요", 10.5f, Ui.Dim, TextAnchor.UpperLeft);
            }
            else
            {
                if (nukMode != "line") { if (PBtn(x, y, w, 34, "누끼 따기", true, paint.Cur.Visible)) StartNukki(); y += 48; }
                if (nukMode != "bg") NukkiPro(x, ref y, w);
                bool ai = nukMode == "ai" || nukMode == "line" || nukMode == "auto" && live && nukLast.Kind == "ai";
                if (nukMode == "auto" && !(live && (nukLast.Kind == "ai" || nukLast.Kind == "bg"))) return;
                if (ai) PSlide(e, "nr", "남기는 범위", x, ref y, w, ref nukRange, -1, 1, false, "%", true);
                else PSlide(e, "nt", "비슷한 색 범위", x, ref y, w, ref nukTol, 0.01f, 0.6f, false, "%", true);
                NukToggle(x, ref y, w, "안쪽은 남기기", ref nukKeep);
                Ui.Text(Ui.R(x, y, w, 34), "끄면 팔 사이처럼 둘러싸인 배경도 지워요", 10.5f, Ui.Dim, TextAnchor.UpperLeft);
                y += 38;
                if (nukMode == "line")
                {
                    NukToggle(x, ref y, w, "지금 것에 더하기", ref nukAdd);
                    Ui.Text(Ui.R(x, y, w, 34), "켜면 전에 딴 부분도 같이 남아요", 10.5f, Ui.Dim, TextAnchor.UpperLeft);
                }
            }
            // 막대를 놓으면 방금 한 것을 다시
            if (!live || nukJob != null || e.type != EventType.Repaint || Input.GetMouseButton(0)) return;
            var d = nukLast; bool redo;
            switch (d.Kind)
            {
                case "keep": case "erase": redo = d.Kind == nukMode && d.Spread != nukSpread; break;
                case "line": redo = nukMode == "line" && (d.Range != nukRange || d.Keep != nukKeep || d.Add != nukAdd); break;
                case "ai": redo = (nukMode == "ai" || nukMode == "auto") && (d.Range != nukRange || d.Keep != nukKeep); break;
                default: redo = (nukMode == "bg" || nukMode == "auto") && (d.Tol != nukTol || d.Keep != nukKeep); break;
            }
            if (redo) { d.Add = nukAdd; RunNukki(d, true); }
        }

        /// <summary>고급 AI: 원하는 사람만 받아요. 안 받았으면 받기 단추, 받았으면 켜고 끄기.</summary>
        void NukkiPro(float x, ref float y, float w)
        {
            var s = Main.Settings;
            if (CutPro.Busy)
            {
                Ui.Text(Ui.R(x, y, w - 50, 22), Loc.F("고급 AI 받는 중… {0}%", Mathf.RoundToInt(CutPro.Progress * 100)), 12, Ui.Value);
                if (PBtn(x + w - 46, y, 46, 22, "취소", false, true)) CutPro.Cancel();
                var bar = Ui.R(x, y + 30, w, 5); Ui.Box(bar, Ui.Pill, 2.5f);
                bar.width *= Mathf.Clamp(CutPro.Progress, 0.02f, 1); Ui.Box(bar, Ui.Accent, 2.5f);
                y += 50; return;
            }
            if (!CutPro.Have)
            {
                if (PBtn(x, y, w, 28, Loc.F("고급 AI 받기 ({0}MB)", CutPro.Size / 1000000), false, nukJob == null)) CutPro.Get();
                Ui.Text(Ui.R(x, y + 32, w, 34), CutPro.Error ?? Loc.T("캐릭터 그림을 훨씬 정확하게 따요. 한 번만 받으면 돼요"), 10.5f, CutPro.Error != null ? Ui.Hex("#ff8a8a") : Ui.Dim, TextAnchor.UpperLeft);
                y += 72; return;
            }
            bool on = s.CutPro;
            NukToggle(x, ref y, w, "고급 AI 쓰기", ref on);
            if (on != s.CutPro && nukJob == null) { s.CutPro = on; Main.SaveSettings(); }
            Ui.Text(Ui.R(x, y, w - 70, 34), "더 정확하지만 오래 걸려요", 10.5f, Ui.Dim, TextAnchor.UpperLeft);
            if (PBtn(x + w - 66, y - 1, 66, 20, "파일 지우기", false, nukJob == null)) { nukNet = null; CutPro.Delete(); }
            y += 34;
        }

        void NukToggle(float x, ref float y, float w, string label, ref bool on)
        {
            Ui.Text(Ui.R(x, y, 150, 22), label, 12, Ui.Label);
            var tg = Ui.R(x + w - 34, y + 2, 34, 18);
            Ui.Toggle(tg, on);
            if (Ui.Click(tg)) on = !on;
            y += 26;
        }

        // ── 시작 ──
        /// <summary>[누끼 따기] (자동·AI·배경색).</summary>
        void StartNukki()
        {
            if (nukJob != null || paint.Busy || !LayerOn()) return;
            bool again = NukLive && (nukLast.Kind == "ai" || nukLast.Kind == "bg"); // 방금 딴 게 있으면 원본에서 다시
            var from = again ? nukLast.Base : (byte[])paint.Cur.Doc.Px.Clone();
            if (nukMode != "ai")
            {
                var bg = Cutout.FlatEdge(from, paint.W, paint.H);
                if (bg != null)
                {
                    // 자동: 테두리만 얇게 지워지면(액자 같은 그림) AI로
                    if (nukMode == "bg" || Cutout.Removed(from, Cutout.Tight(from, paint.W, paint.H, (p, w, h, l, t) => Cutout.Flood(p, w, h, bg, nukTol, -1, -1, false))) > 0.15f)
                    { RunNukki(new NukDone { Kind = "bg", Base = from, Bg = bg }, again); return; }
                }
                else if (nukMode == "bg") { Toast("가장자리가 한 가지 색이 아니에요. 지울 배경을 그림에서 눌러 주세요"); return; }
            }
            RunNukki(new NukDone { Kind = "ai", Base = from }, again, true);
        }

        /// <summary>이어서 고칠 때의 바탕: 지워진 곳의 색을 되찾은 그림 + 지금 남기는 정도.</summary>
        void NukkiFrom(NukDone d)
        {
            if (NukLive && nukLast.A != null) { d.Base = nukLast.Base; d.A0 = nukLast.A; return; }
            var doc = paint.Cur.Doc;
            d.Base = Cutout.Uncut(doc.Px, doc.Original, out d.A0);
        }

        void NukkiDown(Vector2 q)
        {
            if (nukJob != null || nukMode == "auto" || nukMode == "ai") return;
            if (nukMode == "bg")
            {
                int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
                if (x < 0 || y < 0 || x >= paint.W || y >= paint.H) return;
                var px = paint.Cur.Doc.Px; int i = (y * paint.W + x) * 4;
                if (px[i + 3] < 8) { Toast("비어 있는 곳이에요. 색이 있는 곳을 눌러 주세요"); return; }
                RunNukki(new NukDone { Kind = "bg", Base = (byte[])px.Clone(), Bg = new[] { px[i], px[i + 1], px[i + 2] }, X = x, Y = y }, false);
                return;
            }
            nukPts = new List<float> { q.x, q.y };
            pDrag = NukDrag;
        }

        void NukkiUp()
        {
            var pts = nukPts;
            if (pts == null) return;
            if (nukMode == "line")
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int i = 0; i + 1 < pts.Count; i += 2) { x0 = Mathf.Min(x0, pts[i]); x1 = Mathf.Max(x1, pts[i]); y0 = Mathf.Min(y0, pts[i + 1]); y1 = Mathf.Max(y1, pts[i + 1]); }
                if (pts.Count < 8 || x1 - x0 < 6 || y1 - y0 < 6) { nukPts = null; Toast("남기고 싶은 부분을 한 바퀴 둘러 그려 주세요"); return; }
            }
            var d = new NukDone { Kind = nukMode, Pts = pts, Radius = nukSize / 2, Add = nukAdd };
            NukkiFrom(d);
            RunNukki(d, false);
        }

        // ── 계산과 적용 ──
        /// <summary>again: 방금 한 것을 무르고 다시.</summary>
        void RunNukki(NukDone d, bool again, bool fresh = false)
        {
            if (nukJob != null || paint.Busy) return;
            d.Range = nukRange; d.Tol = nukTol; d.Keep = nukKeep; d.Spread = nukSpread;
            if (d.Kind == "bg") { d.A = Cutout.Tight(d.Base, paint.W, paint.H, (p, w, h, l, t) => Cutout.Flood(p, w, h, d.Bg, d.Tol, d.X < 0 ? -1 : d.X - l, d.Y - t, !d.Keep && d.X < 0)); ApplyNukki(d, again); return; }
            bool pro = CutPro.On;
            if (again && d.Kind == "line") pro = d.Pro; // 막대만 움직인 것은 처음에 쓴 AI 그대로
            else if (again && d.Kind == "ai" && nukAiPro == d.Pro && !fresh) pro = d.Pro;
            d.Pro = pro;
            if (nukNet != null && nukNet.Pro != pro) nukNet = null;
            if (d.Kind == "ai" && nukAiOf != null && nukAiPro == pro && Same(nukAiOf, d.Base)) { d.A = Cutout.Alpha(nukAi, paint.W, paint.H, d.Range, d.Keep); ApplyNukki(d, again); return; }
            var j = new NukJob { D = d, Again = again, W = paint.W, H = paint.H, File = pro ? CutPro.FilePath : Path.Combine(Main.Mod.Path, "cutout.bin"), Net = nukNet, Began = Time.unscaledTime };
            bool pen = d.Kind == "keep" || d.Kind == "erase";
            if (!pen && j.Net == null && !File.Exists(j.File)) { nukPts = null; Toast("누끼 파일(cutout.bin)이 없어요. 모드를 다시 설치해 주세요"); return; }
            nukJob = j;
            new Thread(() =>
            {
                try
                {
                    if (!pen && j.Net == null) j.Net = new CutNet(File.ReadAllBytes(j.File));
                    if (pen) d.A = CutHint.Stroke(d.Base, d.A0, j.W, j.H, d.Pts, d.Radius, d.Kind == "keep", d.Spread, () => j.Stop);
                    else if (d.Kind == "line")
                    {
                        var a = CutHint.Outline(j.Net, d.Base, j.W, j.H, d.Pts, d.Range, d.Keep, d.Pro, ref d.LineAi, p => j.Progress = p, () => j.Stop);
                        if (a != null && d.Add) for (int i = 0; i < a.Length; i++) a[i] = Math.Max(a[i], d.A0[i]);
                        d.A = a;
                    }
                    else
                    {
                        j.Ai = Cutout.Tight(d.Base, j.W, j.H, (px, w, h, l, t) => Cutout.Ai(j.Net, px, w, h, p => j.Progress = p, () => j.Stop));
                        d.A = j.Ai != null ? Cutout.Alpha(j.Ai, j.W, j.H, d.Range, d.Keep) : null;
                    }
                }
                catch (Exception ex) { j.Err = ex; }
                j.Done = true;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.Cutout", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a == b) return true;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void StopNukki() { if (nukJob != null) { nukJob.Stop = true; nukJob = null; } nukPts = null; }

        void PollNukki()
        {
            var j = nukJob;
            if (j == null || !j.Done) return;
            nukJob = null; nukNet = j.Net; nukPts = null;
            if (j.Err != null) { Main.Log("누끼: " + j.Err); Toast(Loc.F("누끼를 따지 못했어요: {0}", j.Err.Message)); return; }
            if (j.D.A == null) return;
            if (j.Ai != null) { nukAi = j.Ai; nukAiOf = j.D.Base; nukAiPro = j.D.Pro; }
            float left = j.D.Kind == "ai" || j.D.Kind == "line" ? 1 - Cutout.Removed(j.D.Base, j.D.A) : 1;
            if (j.D.Kind == "line" && left < 0.0005f) { if (j.Again) nukLast = null; Toast("선 안에서 물체를 못 찾았어요. 조금 더 넓게 둘러 그려 보세요"); return; }
            ApplyNukki(j.D, j.Again);
            if (j.D.Kind == "ai" && left < 0.05f) Toast("물체를 잘 못 찾았어요. [외곽선]으로 남길 부분을 둘러 그려 보세요");
        }

        void ApplyNukki(NukDone d, bool again)
        {
            if (paint.Busy) return;
            var px = Cutout.Apply(d.Base, paint.W, paint.H, d.A, d.Bg);
            if (again && NukLive) paint.Undo();
            if (!paint.SetPixels(px)) { nukLast = null; Toast(d.Kind == "keep" ? "여기엔 되살릴 게 없어요" : "지울 배경이 없어요"); return; }
            if (paint.Cur.Doc.HasOriginal) paint.Cur.KeepOriginal = true;
            d.Layer = paint.Cur; d.Version = paint.Cur.Doc.Version; d.Undos = paint.UndoCount;
            nukLast = d;
        }

        // ── 보여주기 ──
        /// <summary>칠하는 중인 자국 (남길 곳 초록, 지울 곳 빨강).</summary>
        void NukkiStrokeView(Rect view)
        {
            if (!NukPen || nukPts == null) return;
            float r = Mathf.Max(1.5f, nukSize * pz / 2), gap = Mathf.Max(1.5f, r * 0.5f);
            var col = nukMode == "keep" ? new Color(0.2f, 0.9f, 0.45f, 0.4f) : new Color(1f, 0.3f, 0.35f, 0.4f);
            var last = new Vector2(-1e6f, 0);
            for (int i = 0; i + 1 < nukPts.Count; i += 2)
            {
                var p = PToScr(nukPts[i], nukPts[i + 1]);
                int steps = i == 0 ? 1 : Mathf.Clamp(Mathf.CeilToInt((p - last).magnitude / gap), 1, 200);
                for (int k = 1; k <= steps; k++)
                {
                    var c = i == 0 ? p : Vector2.Lerp(last, p, k / (float)steps);
                    if (i > 0 && steps == 1 && (p - last).magnitude < gap * 0.6f) { c = last; continue; }
                    var b = new Rect(c.x - r, c.y - r, r * 2, r * 2);
                    if (b.Overlaps(view)) Ui.Box(b, col, r / K);
                }
                last = p;
            }
        }

        /// <summary>둘러 그리는 선 (GL.LINES 안에서).</summary>
        void NukkiRing(Rect view)
        {
            int n = nukPts.Count / 2;
            for (int pass = 0; pass < 2; pass++)
            {
                GL.Color(pass == 0 ? new Color(0, 0, 0, 0.75f) : Ui.Accent);
                var o = pass == 0 ? Vector2.one : Vector2.zero;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    PLine(view, PToScr(nukPts[i * 2], nukPts[i * 2 + 1]) + o, PToScr(nukPts[j * 2], nukPts[j * 2 + 1]) + o);
                }
            }
        }

        void NukkiProgress(Rect view)
        {
            if (Time.unscaledTime - nukJob.Began < 0.6f) return; // 금방 끝나는 건 안 띄워요
            float w = 260 * K, h = 92 * K; var r = new Rect(view.center.x - w / 2, view.center.y - h / 2, w, h);
            Ui.Box(r, Ui.PanelBg, 10, new Color(1, 1, 1, 0.1f), 1);
            Ui.Text(new Rect(r.x, r.y + 8 * K, w, 22 * K), "누끼 따는 중…", 12.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            var bar = new Rect(r.x + 20 * K, r.y + 36 * K, w - 40 * K, 6 * K);
            Ui.Box(bar, Ui.Pill, 3);
            bar.width = Mathf.Max(6 * K, bar.width * Mathf.Clamp01(nukJob.Progress)); Ui.Box(bar, Ui.Accent, 3);
            var c = new Rect(r.center.x - 40 * K, r.y + 54 * K, 80 * K, 26 * K);
            Ui.Box(c, Ui.Hover(c) ? Ui.PillHover : Ui.Pill, 6);
            Ui.Text(c, "취소", 12, Ui.Value, TextAnchor.MiddleCenter);
            if (Ui.Click(c)) StopNukki();
        }
    }
}
