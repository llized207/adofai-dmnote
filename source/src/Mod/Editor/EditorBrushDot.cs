// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>그림판: 굵기를 바꾸는 동안 화면 가운데에 점 하나로 보여줘요 (지금 확대한 크기 그대로). 손을 떼면 잠깐 뒤 사라져요.</summary>
    public sealed partial class EditorWindow
    {
        PT dotTool = PT.Back; float dotSize, dotHard, dotAt = -10;
        Texture2D dotTex; string dotFor;

        float BrushHard { get { return ptool == PT.Pen ? penHard : ptool == PT.Scratch ? scrHard : ptool == PT.Eraser ? eraseHard : ptool == PT.Blur ? blurHard : ptool == PT.Mosaic ? mosHard : ptool == PT.Restore ? restoreHard : 1; } }

        /// <summary>그리기 이벤트에서만. view 안에만 그려요.</summary>
        void BrushDotView(Rect view)
        {
            bool cell = ptool == PT.Pixel;
            if (!cell && !IsBrush(ptool) && !NukPen) { dotTool = ptool; return; }
            float size = cell ? pixCell : BrushSize, hard = cell ? 1 : BrushHard, now = Time.unscaledTime;
            bool same = dotTool == ptool, moved = same && (size != dotSize || hard != dotHard);
            dotTool = ptool; dotSize = size; dotHard = hard;
            if (!same) { dotAt = -10; return; } // 도구만 바꾼 건 안 보여줘요
            if (moved || pDrag == 5 && now - dotAt < 0.5f) dotAt = now; // 슬라이더를 잡고 있는 동안은 계속
            float a = 1 - Mathf.Clamp01((now - dotAt - 0.6f) / 0.25f);
            if (a <= 0 || pAsk) return;

            float r = Mathf.Max(0.5f, size * pz / 2f);
            float shown = Mathf.Min(r, 250); int n = BrushDot.Side(shown); // 아주 크면 작게 만들어 늘려요
            var c = ptool == PT.Pen || cell && !pixErase ? Color.HSVToRGB(pHue, pSat, pVal) : Color.white;
            float op = ptool == PT.Pen ? penOpacity : cell && !pixErase ? pixOpacity : ptool == PT.Scratch ? scrOpacity : 0.85f;
            string key = n + "|" + shown + "|" + hard + "|" + c + "|" + op + "|" + cell;
            if (dotTex == null || dotFor != key)
            {
                if (dotTex != null && dotTex.width != n) { Destroy(dotTex); dotTex = null; }
                if (dotTex == null) dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave };
                dotTex.LoadRawTextureData(BrushDot.Render(n, shown, hard, new RGBA(c.r, c.g, c.b, op), cell));
                dotTex.Apply(false);
                dotFor = key;
            }
            float side = n * (r / shown);
            var at = new Vector2(Mathf.Round(view.width / 2 - side / 2), Mathf.Round(view.height / 2 - side / 2));
            var old = GUI.color;
            GUI.BeginClip(view);
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(at.x, at.y, side, side), dotTex);
            GUI.color = old;
            GUI.EndClip();
        }
    }
}
