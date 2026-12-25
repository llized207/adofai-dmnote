// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 그림판의 배경: 체크무늬 대신 색이나 이미지를 그림 뒤에 깔아요. 보기만 바뀌고 그림에는 안 들어가요.
    /// [그림에 넣기]를 누르면 맨 아래 레이어가 돼요. 고른 배경은 설정에 남아서 다음에도 그대로예요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        float bgHue, bgSat, bgVal = 1; bool bgInit, bgTried;
        Img bgImg; Texture2D bgTex;

        void InitBack()
        {
            if (bgInit) return;
            bgInit = true; RGBA c;
            if (Css.TryParseColor(settings.PaintBackColor, out c)) Color.RGBToHSV(new Color(c.R, c.G, c.B), out bgHue, out bgSat, out bgVal);
        }

        string bgSaved;
        string BackKey() { return settings.PaintBackKind + "|" + settings.PaintBackFit + "|" + settings.PaintBackColor + "|" + settings.PaintBackAlpha + "|" + settings.PaintBackImage; }

        /// <summary>그림판을 닫을 때: 배경을 바꿨으면 설정 저장.</summary>
        void SaveBack() { if (paint == null || bgSaved == null || bgSaved == BackKey()) return; bgSaved = BackKey(); Main.SaveSettings(); }

        void DropBack() { bgImg = null; bgTried = false; if (bgTex != null) { Destroy(bgTex); bgTex = null; } }

        /// <summary>고른 이미지를 (아직이면) 읽어요. 없거나 못 읽으면 false.</summary>
        bool BackImage()
        {
            if (bgTex != null) return true;
            if (bgTried || string.IsNullOrEmpty(settings.PaintBackImage)) return false;
            bgTried = true;
            try
            {
                if (!File.Exists(settings.PaintBackImage)) return false;
                var im = ReadImage(File.ReadAllBytes(settings.PaintBackImage));
                if (im == null) return false;
                float cap = Mathf.Clamp(Mathf.Max(paint.W, paint.H) * 2, 512, 2048), k = cap / Mathf.Max(im.W, im.H);
                if (k < 1)
                {
                    int w = Mathf.Max(1, Mathf.RoundToInt(im.W * k)), h = Mathf.Max(1, Mathf.RoundToInt(im.H * k));
                    im = new Img { W = w, H = h, Rgba = im.Resample(w, h).ToRgba32(false) };
                }
                bgImg = new Img { W = im.W, H = im.H, Rgba = im.Rgba }; // 움직이는 이미지는 첫 장면만
                bgTex = new Texture2D(im.W, im.H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                bgTex.LoadRawTextureData(im.Rgba); bgTex.Apply(false, true);
                return true;
            }
            catch (Exception ex) { Main.Log("그림판 배경: " + ex.Message); DropBack(); bgTried = true; return false; }
        }

        /// <summary>이미지가 놓일 자리 (캔버스 좌표, 밖으로 나갈 수 있어요). 0 꽉 채우기 1 전부 보이기 2 늘리기</summary>
        int[] BackBox()
        {
            var ar = PaintArea(); int aw = ar[2] - ar[0], ah = ar[3] - ar[1];
            if (settings.PaintBackFit == 2) return ar;
            float a = (float)aw / bgImg.W, b = (float)ah / bgImg.H, k = settings.PaintBackFit == 1 ? Mathf.Min(a, b) : Mathf.Max(a, b);
            int w = Mathf.Max(1, Mathf.RoundToInt(bgImg.W * k)), h = Mathf.Max(1, Mathf.RoundToInt(bgImg.H * k));
            int x = ar[0] + Mathf.RoundToInt((aw - w) / 2f), y = ar[1] + Mathf.RoundToInt((ah - h) / 2f);
            return new[] { x, y, x + w, y + h };
        }

        /// <summary>r = 화면에 보이는 캔버스 부분.</summary>
        void BackDraw(Rect r)
        {
            InitBack(); if (bgSaved == null) bgSaved = BackKey();
            if (settings.PaintBackKind == 0) return;
            var ar = PaintArea(); var p = PToScr(ar[0], ar[1]); var q = PToScr(ar[2], ar[3]); // 상자가 될 자리에만
            r = Rect.MinMaxRect(Mathf.Max(r.x, p.x), Mathf.Max(r.y, p.y), Mathf.Min(r.xMax, q.x), Mathf.Min(r.yMax, q.y));
            if (r.width <= 0 || r.height <= 0) return;
            if (settings.PaintBackKind == 1) { Ui.Fill(r, Color.HSVToRGB(bgHue, bgSat, bgVal)); return; }
            if (settings.PaintBackKind != 2 || !BackImage()) return;
            var bx = BackBox(); var a = PToScr(bx[0], bx[1]); var b = PToScr(bx[2], bx[3]);
            float x0 = Mathf.Max(a.x, r.x), y0 = Mathf.Max(a.y, r.y), x1 = Mathf.Min(b.x, r.xMax), y1 = Mathf.Min(b.y, r.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            float w = b.x - a.x, h = b.y - a.y, v0 = (y0 - a.y) / h, v1 = (y1 - a.y) / h;
            var was = GUI.color; GUI.color = new Color(1, 1, 1, was.a * settings.PaintBackAlpha);
            GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x0, y0, x1, y1), bgTex, new Rect((x0 - a.x) / w, v1, (x1 - x0) / w, v0 - v1));
            GUI.color = was;
        }

        void PickBackImage()
        {
            if (FilePicker.IsOpen) return;
            FilePicker.OpenFor(Main.PresetDir, Loc.T("이미지") + " (*.png;*.jpg;*.jpeg;*.gif;*.webp)\0*.png;*.jpg;*.jpeg;*.gif;*.webp\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("이미지 선택"), path =>
            {
                if (paint == null) return; // 고르는 사이에 그림판을 닫은 경우
                string old = settings.PaintBackImage;
                DropBack(); settings.PaintBackImage = path;
                if (BackImage()) { settings.PaintBackKind = 2; return; }
                DropBack(); settings.PaintBackImage = old;
                Toast("이미지 파일을 해석할 수 없어요 (png·jpg·gif·무손실 webp)");
            });
        }

        /// <summary>배경을 맨 아래 레이어로.</summary>
        void BakeBack()
        {
            int W = paint.W, H = paint.H; byte[] px; float op = 1;
            if (settings.PaintBackKind == 1)
            {
                Color32 c = Color.HSVToRGB(bgHue, bgSat, bgVal); px = new byte[W * H * 4];
                for (int i = 0; i < px.Length; i += 4) { px[i] = c.r; px[i + 1] = c.g; px[i + 2] = c.b; px[i + 3] = 255; }
            }
            else
            {
                if (!BackImage()) return;
                var all = new bool[bgImg.W * bgImg.H]; for (int i = 0; i < all.Length; i++) all[i] = true;
                px = new PaintPiece(bgImg.Rgba, bgImg.W, all, new[] { 0, 0, bgImg.W, bgImg.H }).DrawFull(BackBox(), W, H, false);
                op = settings.PaintBackAlpha;
            }
            OnlyIn(px, null, PaintArea());
            if (!paint.AddBottom(paint.NextName(k => k == 1 ? Loc.T("배경") : Loc.T("배경") + " " + k), px, op)) return;
            settings.PaintBackKind = 0; // 두 겹으로 보이지 않게
            Toast("배경을 맨 아래 레이어로 넣었어요");
        }

        void BackPanel(Event e, float x, float y, float w)
        {
            InitBack();
            var kinds = new[] { "없음", "색", "이미지" };
            for (int i = 0; i < 3; i++)
                if (PBtn(x + i * 64, y, 60, 28, kinds[i], settings.PaintBackKind == i, true))
                {
                    if (i == 2 && !BackImage()) PickBackImage(); else settings.PaintBackKind = i;
                }
            y += 38;
            if (settings.PaintBackKind == 1)
            {
                // 펜 색은 그대로 두고 배경 색을 골라요
                float ph = pHue, ps = pSat, pv = pVal;
                pHue = bgHue; pSat = bgSat; pVal = bgVal;
                PaintColor(e, x, w, ref y);
                if (pHue != bgHue || pSat != bgSat || pVal != bgVal) SetBack(pHue, pSat, pVal);
                pHue = ph; pSat = ps; pVal = pv;
            }
            else if (settings.PaintBackKind == 2)
            {
                if (PBtn(x, y, w, 28, FilePicker.IsOpen ? "고르는 중…" : "다른 이미지 고르기", false, !FilePicker.IsOpen)) PickBackImage();
                y += 36;
                if (!BackImage()) { Ui.Text(Ui.R(x, y, w, 18), "이미지 파일을 찾을 수 없어요", 10.5f, Ui.Dim); return; }
                var fits = new[] { "꽉 채우기", "전부 보이기", "늘리기" };
                for (int i = 0; i < 3; i++) if (PBtn(x + i * 64, y, 60, 26, fits[i], settings.PaintBackFit == i, true)) settings.PaintBackFit = i;
                y += 36;
                float al = settings.PaintBackAlpha;
                PSlide(e, "bga", "진하기", x, ref y, w, ref al, 0.05f, 1, false, "%");
                settings.PaintBackAlpha = al;
            }
            else { Ui.Text(Ui.R(x, y, w, 18), "투명한 곳이 체크무늬로 보여요", 10.5f, Ui.Dim); return; }
            if (PBtn(x, y, w, 30, "그림에 넣기", true, !paint.Busy && pDrag == 0 && paint.Layers.Count < paint.MaxLayers)) { BakeBack(); return; }
            y += 34;
            if (y + 18 < WH) Ui.Text(Ui.R(x, y, w, 18), "안 넣으면 여기서만 보여요", 10.5f, Ui.Dim);
        }

        void SetBack(float h, float s, float v)
        {
            bgHue = h; bgSat = s; bgVal = v;
            settings.PaintBackColor = "#" + ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(h, s, v));
        }
    }
}
