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
    /// 그림판의 누끼 도구: 배경을 자동으로 투명하게.
    /// 단색 배경이면 배경색으로, 아니면 AI로 (다른 스레드에서). 딴 뒤에 막대를 움직이면 원래 그림에서 다시 따요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        sealed class NukJob
        {
            public byte[] Base; public int W, H; public string File; public CutNet Net;
            public volatile float Progress; public volatile bool Stop, Done;
            public float[] Ai; public Exception Err;
        }

        /// <summary>방금 딴 것 (막대를 움직이면 이 원본에서 다시).</summary>
        sealed class NukDone
        {
            public PaintLayer Layer; public int Version, Undos;
            public byte[] Base; public bool Ai; public byte[] Bg; public int X = -1, Y = -1;
            public float Range, Tol; public bool Keep;
        }

        static string nukMode = "auto"; // auto / ai / bg
        static float nukRange, nukTol = 0.1f; static bool nukKeep = true;
        NukJob nukJob; NukDone nukLast; CutNet nukNet;
        float[] nukAi; byte[] nukAiOf; // 같은 그림이면 다시 계산하지 않게

        bool NukLive { get { return nukLast != null && paint != null && paint.Cur == nukLast.Layer && paint.Cur.Doc.Version == nukLast.Version && paint.UndoCount == nukLast.Undos; } }

        /// <summary>이미지 패널의 [누끼 따기]: 그림판을 열고 바로 시작해요.</summary>
        void OpenNukki(Dictionary<string, object> el, int pose)
        {
            OpenPaint(el, pose);
            if (paint == null || paintEl == null) return;
            ptool = PT.Nukki; nukMode = "auto"; nukRange = 0; nukTol = 0.1f; nukKeep = true;
            if (paint.Layers.Count == 1) StartNukki();
        }

        string NukkiTip() { return nukMode == "bg" ? "지울 배경을 누르면 이어진 같은 색이 지워져요" : "잘못 지워진 곳은 [되살리기], 덜 지워진 곳은 [지우개]로 칠하면 돼요"; }

        void NukkiPanel(Event e, float x, float y, float w)
        {
            var names = new[] { "자동", "auto", "AI", "ai", "배경색", "bg" };
            for (int i = 0; i < 3; i++) if (PBtn(x + i * 64, y, 60, 28, names[i * 2], nukMode == names[i * 2 + 1], true)) nukMode = names[i * 2 + 1];
            y += 36;
            string about = nukMode == "ai" ? "그림에서 물체를 찾아 남겨요" : nukMode == "bg" ? "단색 배경에 잘 맞아요" : "배경을 보고 알맞은 방법을 골라요";
            Ui.Text(Ui.R(x, y, w, 18), about, 10.5f, Ui.Dim);
            y += 24;
            if (PBtn(x, y, w, 34, "누끼 따기", true, paint.Cur.Visible)) StartNukki();
            y += 48;
            bool live = NukLive, ai = nukMode == "ai" || nukMode == "auto" && (!live || nukLast.Ai);
            if (nukMode == "auto" && !live) return;
            if (ai) PSlide(e, "nr", "남기는 범위", x, ref y, w, ref nukRange, -1, 1, false, "%", true);
            else PSlide(e, "nt", "비슷한 색 범위", x, ref y, w, ref nukTol, 0.01f, 0.6f, false, "%", true);
            Ui.Text(Ui.R(x, y, 150, 22), "안쪽은 남기기", 12, Ui.Label);
            var tg = Ui.R(x + w - 34, y + 2, 34, 18);
            Ui.Toggle(tg, nukKeep);
            if (Ui.Click(tg)) nukKeep = !nukKeep;
            y += 30;
            Ui.Text(Ui.R(x, y, w, 34), "끄면 팔 사이처럼 둘러싸인 배경도 지워요", 10.5f, Ui.Dim, TextAnchor.UpperLeft);
            // 막대를 놓으면 다시 따요
            if (live && e.type == EventType.Repaint && !Input.GetMouseButton(0) && (nukLast.Range != nukRange || nukLast.Tol != nukTol || nukLast.Keep != nukKeep)) ApplyNukki(nukLast, true);
        }

        void StartNukki()
        {
            if (nukJob != null || paint.Busy || !LayerOn()) return;
            var doc = paint.Cur.Doc;
            var from = NukLive ? nukLast.Base : (byte[])doc.Px.Clone();
            if (nukMode != "ai")
            {
                var bg = Cutout.FlatEdge(from, paint.W, paint.H);
                if (bg != null)
                {
                    // 자동: 테두리만 얇게 지워지면(액자 같은 그림) AI로
                    if (nukMode == "bg" || Cutout.Removed(from, Cutout.Flood(from, paint.W, paint.H, bg, nukTol, -1, -1, false)) > 0.15f)
                    { ApplyNukki(new NukDone { Base = from, Bg = bg }, NukLive); return; }
                }
                else if (nukMode == "bg") { Toast("가장자리가 한 가지 색이 아니에요. 지울 배경을 그림에서 눌러 주세요"); return; }
            }
            if (nukAiOf != null && Same(nukAiOf, from)) { ApplyNukki(new NukDone { Base = from, Ai = true }, NukLive); return; }
            var j = new NukJob { Base = from, W = paint.W, H = paint.H, File = Path.Combine(Main.Mod.Path, "cutout.bin"), Net = nukNet };
            if (j.Net == null && !File.Exists(j.File)) { Toast("누끼 파일(cutout.bin)이 없어요. 모드를 다시 설치해 주세요"); return; }
            nukJob = j;
            new Thread(() =>
            {
                try
                {
                    if (j.Net == null) j.Net = new CutNet(File.ReadAllBytes(j.File));
                    j.Ai = Cutout.Ai(j.Net, j.Base, j.W, j.H, p => j.Progress = p, () => j.Stop);
                }
                catch (Exception ex) { j.Err = ex; }
                j.Done = true;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.Cutout", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void StopNukki() { if (nukJob != null) { nukJob.Stop = true; nukJob = null; } }

        void PollNukki()
        {
            var j = nukJob;
            if (j == null || !j.Done) return;
            nukJob = null; nukNet = j.Net;
            if (j.Err != null) { Main.Log("누끼: " + j.Err); Toast(Loc.F("누끼를 따지 못했어요: {0}", j.Err.Message)); return; }
            if (j.Ai == null) return;
            nukAi = j.Ai; nukAiOf = j.Base;
            bool again = NukLive;
            float left = 1 - Cutout.Removed(j.Base, j.Ai);
            ApplyNukki(new NukDone { Base = j.Base, Ai = true }, again);
            if (left < 0.05f) Toast("물체를 잘 못 찾았어요. [남기는 범위]를 올려 보거나 [배경색]을 써 보세요");
        }

        /// <summary>again: 방금 딴 것을 무르고 원본에서 다시.</summary>
        void ApplyNukki(NukDone d, bool again)
        {
            if (paint.Busy) return;
            d.Range = nukRange; d.Tol = nukTol; d.Keep = nukKeep;
            var m = d.Ai ? nukAi : Cutout.Flood(d.Base, paint.W, paint.H, d.Bg, nukTol, d.X, d.Y, !nukKeep && d.X < 0);
            var px = Cutout.Apply(d.Base, paint.W, paint.H, m, nukRange, !d.Ai, d.Bg, nukKeep);
            if (again) paint.Undo();
            if (!paint.SetPixels(px)) { nukLast = null; Toast("지울 배경이 없어요"); return; }
            d.Layer = paint.Cur; d.Version = paint.Cur.Doc.Version; d.Undos = paint.UndoCount;
            nukLast = d;
        }

        /// <summary>[배경색]: 누른 자리의 색을 이어진 곳까지 지워요.</summary>
        void NukkiClick(Vector2 q)
        {
            if (nukMode != "bg") return;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            if (x < 0 || y < 0 || x >= paint.W || y >= paint.H) return;
            var px = paint.Cur.Doc.Px; int i = (y * paint.W + x) * 4;
            if (px[i + 3] < 8) { Toast("비어 있는 곳이에요. 색이 있는 곳을 눌러 주세요"); return; }
            ApplyNukki(new NukDone { Base = (byte[])px.Clone(), Bg = new[] { px[i], px[i + 1], px[i + 2] }, X = x, Y = y }, false);
        }

        void NukkiProgress(Rect view)
        {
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
