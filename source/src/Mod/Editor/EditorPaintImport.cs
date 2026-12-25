// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>그림판에 이미지 파일 불러오기: 새 레이어로 가운데에 놓고, 바로 옮기고 크기를 바꿀 수 있게 골라 둬요.</summary>
    public sealed partial class EditorWindow
    {
        const int MaxImport = 4096; // 이보다 크면 줄여서 들고 있어요 (메모리)

        void PickPaintImage()
        {
            if (FilePicker.IsOpen || paint == null) return;
            if (paint.Layers.Count >= paint.MaxLayers) { Toast("레이어가 가득 찼어요. 하나를 지우거나 합쳐 주세요"); return; }
            var target = paint;
            FilePicker.OpenFor(Main.PresetDir, Loc.T("이미지") + " (*.png;*.jpg;*.jpeg;*.gif;*.webp)\0*.png;*.jpg;*.jpeg;*.gif;*.webp\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("이미지 선택"), path =>
            {
                if (paint != target) return; // 고르는 사이에 그림판을 닫은 경우
                Img im = null;
                try { im = ReadImage(File.ReadAllBytes(path)); } catch (Exception ex) { Main.Log("그림판 이미지: " + ex.Message); }
                if (im == null || im.W < 1 || im.H < 1) { Toast("이미지 파일을 해석할 수 없어요 (png·jpg·gif·무손실 webp)"); return; }
                string name = Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrEmpty(name)) name = Loc.T("이미지");
                if (name.Length > 24) name = name.Substring(0, 24);
                PutPaintImage(im, name);
            });
        }

        void PutPaintImage(Img im, string name)
        {
            var piece = PaintPiece.Whole(im.Rgba, im.W, im.H, MaxImport);
            var ar = PaintArea(); var to = PaintPiece.FitBox(im.W, im.H, ar[2] - ar[0], ar[3] - ar[1]);
            to[0] += ar[0]; to[2] += ar[0]; to[1] += ar[1]; to[3] += ar[1];
            if (!paint.AddImage(paint.NextName(k => k == 1 ? name : name + " " + k), piece.DrawFull(to, paint.W, paint.H, false))) { Toast("지금은 넣을 수 없어요. 그리던 것을 끝내고 다시 해 주세요"); return; }
            ptool = PT.Select; cutPts = null; if (selOp == 2) selOp = 0;
            SetSel(piece.Mask(to, paint.W, paint.H, false));
            KeepPiece(piece, to); // 원래 크기로 들고 있어서 다시 키워도 덜 흐려져요
            selBack = new bool[1]; selBackAt = paint.UndoCount; // 되돌리면 고른 곳도 풀리게
            Toast(im.Animated ? "움직이는 이미지는 첫 장면만 들어가요" : "새 레이어로 넣었어요. 끌어서 옮기고 하얀 점으로 크기를 바꿔요");
        }
    }
}
