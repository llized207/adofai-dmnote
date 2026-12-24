// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>그림판의 스크래치 붓: 스크래치 페이퍼를 긁은 것처럼 자리마다 다른 색이 나와요.</summary>
    public sealed partial class EditorWindow
    {
        static float scrSize = 8, scrHard = 1, scrOpacity = 1, scrPatch = 80;
        static int scrSeed = new System.Random().Next(1, 1000000), scrStyle; static bool scrFresh;
        Texture2D scrTex; string scrFor;

        ScratchInk Ink() { return new ScratchInk(scrSeed, scrPatch, scrStyle); }
        void ShuffleInk() { scrSeed = UnityEngine.Random.Range(1, 1000000); }

        void ScratchPanel(Event e, float x, float y, float w)
        {
            var names = new[] { "무지개", "파스텔", "알록달록" };
            for (int i = 0; i < 3; i++) if (PBtn(x + i * 64, y, 60, 26, names[i], scrStyle == i, true)) scrStyle = i;
            y += 34;
            // 이 색들이 나와요
            var pv = Ui.R(x, y, w, 40);
            const int TW = 188, TH = 40;
            string key = scrSeed + "|" + scrPatch + "|" + scrStyle;
            if (scrTex == null) { scrTex = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; scrFor = null; }
            if (scrFor != key)
            {
                scrFor = key; var ink = Ink(); var px = new byte[TW * TH * 4];
                for (int j = 0, o = 0; j < TH; j++)
                    for (int i = 0; i < TW; i++, o += 4) { float r, g, b; ink.At(i * 2, j * 2, out r, out g, out b); px[o] = (byte)r; px[o + 1] = (byte)g; px[o + 2] = (byte)b; px[o + 3] = 255; }
                scrTex.LoadRawTextureData(px); scrTex.Apply(false);
            }
            if (e.type == EventType.Repaint) GUI.DrawTextureWithTexCoords(pv, scrTex, new Rect(0, 1, 1, -1));
            y += 46;
            if (PBtn(x, y, w, 26, "색 다시 섞기", false, true)) ShuffleInk();
            y += 34;
            PSlide(e, "ss", "굵기", x, ref y, w, ref scrSize, 1, MaxBrush, true, "px");
            PSlide(e, "sp", "무늬 크기", x, ref y, w, ref scrPatch, 5, 400, true, "px");
            PSlide(e, "sh", "또렷함", x, ref y, w, ref scrHard, 0, 1, false, "%");
            PSlide(e, "so", "불투명도", x, ref y, w, ref scrOpacity, 0.05f, 1, false, "%");
            NukToggle(x, ref y, w, "그을 때마다 새 색", ref scrFresh);
            y += 2;
            if (PBtn(x, y, w, 28, "검은 종이 깔기", false, !paint.Busy && pDrag == 0 && paint.Layers.Count < paint.MaxLayers))
            {
                var px = new byte[paint.W * paint.H * 4];
                for (int i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = 18; px[i + 3] = 255; }
                if (paint.AddBottom(paint.NextName(k => k == 1 ? Loc.T("검은 종이") : Loc.T("검은 종이") + " " + k), px, 1)) Toast("맨 아래에 검은 종이를 깔았어요. 이제 그어 보세요");
            }
        }
    }
}
