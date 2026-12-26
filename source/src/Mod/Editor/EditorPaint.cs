// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>그림판: 스프라이트 이미지에 그리기·지우기·모양 자르기, 빈 캔버스에 그려서 새 스프라이트 만들기.</summary>
    public sealed partial class EditorWindow
    {
        PaintStack paint;
        int[] paintRegion;                  // 지금 스프라이트 상자가 캔버스에서 차지하는 자리 (x0,y0,x1,y1)
        PaintTiles paintTex;                // 화면에 올린 캔버스 (그린 자리만 다시 올려요)
        Dictionary<string, object> paintEl; // null = 새 그림
        int paintPose;
        float paintCx, paintCy;             // 새 그림을 놓을 자리
        float paintNat = 1;                 // 원본 px ÷ 작업 px (아주 큰 이미지는 줄여서 작업)
        const int PaintMax = 2048;
        Dictionary<string, object> paintHost; float paintNewS = PaintNewScale; // 새 그림을 붙일 키 (뒤에 비쳐 보여요), 작업 px당 키뷰어 px
        const float PaintNewScale = 0.5f;   // 새 그림: 캔버스 2px = 키뷰어 1px (또렷하게)

        enum PT { Pen, Eraser, Restore, Cut, Pick, Move, Blur, Mosaic, Shape, Text, Pixel, Nukki, Fill, Select, Back, Scratch }
        PT ptool = PT.Pen;
        // 도구 설정은 다음에 열 때도 그대로
        static float penSize = 12, eraseSize = 40, penHard = 1, eraseHard = 0.8f, penOpacity = 1;
        static float restoreSize = 40, restoreHard = 0.8f, blurSize = 60, blurHard = 0.5f, blurPower = 12, mosSize = 60, mosHard = 1, mosPower = 15;
        const float MaxBrush = 400;
        // 픽셀 찍기
        const float MaxCell = 100;
        static float pixCell = 20, pixOpacity = 1; static bool pixErase, pixGrid = true;
        // 페인트 통
        static float fillTol = 0.15f, fillOpacity = 1; static bool fillJoined = true, fillSee = true;
        static bool fxAll = true, eraseAll;   // 흐림·모자이크 / 지우개를 보이는 모든 레이어에
        bool EveryLayer { get { return paint.Layers.Count > 1 && (ptool == PT.Blur || ptool == PT.Mosaic ? fxAll : ptool == PT.Eraser && eraseAll); } }

        static bool IsBrush(PT t) { return t == PT.Pen || t == PT.Scratch || t == PT.Eraser || t == PT.Restore || t == PT.Blur || t == PT.Mosaic; }
        /// <summary>붓마다 굵기를 따로 기억해요.</summary>
        float BrushSize { get { return ptool == PT.Nukki ? nukSize : ptool == PT.Pen ? penSize : ptool == PT.Scratch ? scrSize : ptool == PT.Eraser ? eraseSize : ptool == PT.Restore ? restoreSize : ptool == PT.Mosaic ? mosSize : blurSize; } }
        static float pHue, pSat, pVal = 1;
        static string cutShape = "rect";
        static bool cutAll;

        float pz = 1, pvx, pvy;             // 화면 px / 이미지 px, 보기 가운데 (이미지 좌표)
        bool pFit, pAsk;
        int pDrag;                          // 0 없음 1 붓 2 옮겨 보기 3 모양 만들기 4 모양 옮기기 5 슬라이더 6 레이어 순서 7 레이어 옮기기 8 도형 만들기 9 도형 옮기기 10 도형 크기 11 텍스트 옮기기 12 글자 고르기 13 텍스트 모서리 14 텍스트 변
        string pSlider;
        Vector2 pLast, pStart;
        List<float> cutPts;
        Texture2D svTex, hueTex; float svFor = -1;
        Material lineMat;

        public void OpenPaintNew(float cx, float cy)
        {
            StartPaint(OneLayer(800, 500, null), null, -1, 1);
            paintCx = cx; paintCy = cy;
            ptool = PT.Pen;
        }

        /// <summary>키에 붙일 그림: 키보다 넓은 캔버스에, 뒤로 지금 키뷰어가 비쳐 보여요.</summary>
        void OpenPaintFor(Dictionary<string, object> host)
        {
            float w = J.Num(host, "width", 60), h = J.Num(host, "height", 60), big = Mathf.Max(w, h);
            float k = Mathf.Clamp(500 / big, 1, 6), m = big * 0.4f;
            k = Mathf.Min(k, PaintMax / (big + m * 2));
            StartPaint(OneLayer(Mathf.Max(8, Mathf.RoundToInt((w + m * 2) * k)), Mathf.Max(8, Mathf.RoundToInt((h + m * 2) * k)), null), null, -1, 1);
            paintCx = J.Num(host, "dx", 0) + w / 2; paintCy = J.Num(host, "dy", 0) + h / 2;
            paintHost = host; paintNewS = 1 / k;
            ptool = PT.Pen;
        }

        /// <summary>그림판 뒤에 지금 키뷰어를 흐리게.</summary>
        void PaintBack(Rect clip)
        {
            var sc = Sc;
            if (sc == null || paintHost == null) return;
            var o = PToScr((sc.Layout.OffsetX - paintCx) / paintNewS + paint.W / 2f, (sc.Layout.OffsetY - paintCy) / paintNewS + paint.H / 2f);
            bool notes = sc.NotesEnabled;
            sc.NotesEnabled = false; sc.PressVisible = false;
            GUI.BeginClip(clip);
            renderer.ScreenOffset = clip.position; renderer.ScreenClip = clip;
            try { renderer.Draw(sc, InputHook.Now, o.x - clip.x, o.y - clip.y, pz / paintNewS, 0.6f); }
            finally { sc.NotesEnabled = notes; sc.PressVisible = true; GUI.EndClip(); }
        }

        void OpenPaint(Dictionary<string, object> el, int pose)
        {
            if (el == null) return;
            var poses = Poses(el, false);
            var target = pose >= 0 && poses != null && pose < poses.Count ? poses[pose] as Dictionary<string, object> : null;
            if (target == null) pose = -1;
            string rf = target != null ? J.Str(target, "imageOverride") : null;
            if (string.IsNullOrEmpty(rf)) rf = J.Str(el, "baseImage");
            if (string.IsNullOrEmpty(rf))
            {
                // 이미지가 없는 스프라이트: 상자 크기 빈 캔버스
                float bw = Mathf.Clamp(J.Num(el, "width", 100), 8, 1000), bh = Mathf.Clamp(J.Num(el, "height", 100), 8, 1000);
                StartPaint(OneLayer(Mathf.RoundToInt(bw * 2), Mathf.RoundToInt(bh * 2), null), el, pose, 1);
                PaintRoom();
                ptool = PT.Pen;
                return;
            }
            if (target == null && OpenTextPaint(el)) return;
            if (OpenLayers(J.Obj(target ?? el, "paintLayers"), rf, el, pose) || OpenImage(rf, el, pose)) PaintRoom();
        }

        /// <summary>이미 있는 이미지를 열 때: 이미지 밖으로도 그릴 수 있게 둘레에 여유를 둬요 (저장하면 그린 데까지 상자가 커져요).</summary>
        void PaintRoom()
        {
            var g = paintRegion; int m = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(g[2] - g[0], g[3] - g[1]) * 0.35f), 60, 400), cell = Mathf.Max(1, Mathf.RoundToInt(pixCell));
            // 픽셀 찍기 칸이 어긋나지 않게 칸 크기의 배수로
            Func<int, int> need = has => has >= m ? 0 : (m - has + cell - 1) / cell * cell;
            int l = need(g[0]), t = need(g[1]), r = need(paint.W - g[2]), b = need(paint.H - g[3]);
            if (l + t + r + b == 0 || paint.W + l + r > 4096 || paint.H + t + b > 4096) return;
            var el = paintEl; int pose = paintPose; float nat = paintNat;
            StartPaint(paint.Padded(l, t, r, b), el, pose, nat);
            paintRegion = new[] { g[0] + l, g[1] + t, g[2] + l, g[3] + t };
        }

        int[] areaNow; PaintStack areaOf; long areaVer;

        /// <summary>적용하면 상자가 될 자리: 있던 이미지 자리 + 지금까지 그린 데 (새 그림·키는 캔버스 전체).</summary>
        int[] PaintArea()
        {
            if (paintEl == null || paintKey >= 0) return new[] { 0, 0, paint.W, paint.H };
            long v = paint.UndoCount; foreach (var l in paint.Layers) v = v * 31 + l.Doc.Version * 2 + (l.Visible ? 1 : 0);
            if (areaOf != paint || areaNow == null || v != areaVer && !paint.Busy)
            {
                var a = (int[])paintRegion.Clone(); int x0, y0, x1, y1;
                foreach (var l in paint.Layers) if (l.Visible && l.Doc.Bounds(out x0, out y0, out x1, out y1)) { a[0] = Math.Min(a[0], x0); a[1] = Math.Min(a[1], y0); a[2] = Math.Max(a[2], x1); a[3] = Math.Max(a[3], y1); }
                areaNow = a; areaOf = paint; areaVer = v;
            }
            return (int[])areaNow.Clone();
        }

        /// <summary>g 밖은 back으로 (없으면 비워요).</summary>
        void OnlyIn(byte[] px, byte[] back, int[] g)
        {
            for (int y = 0; y < paint.H; y++)
                for (int x = 0; x < paint.W; x++)
                {
                    if (y >= g[1] && y < g[3] && x == g[0]) { x = g[2] - 1; continue; }
                    int i = (y * paint.W + x) * 4; for (int k = 0; k < 4; k++) px[i + k] = back != null ? back[i + k] : (byte)0;
                }
        }

        /// <summary>이미지 하나를 그림판으로. 못 열면 false.</summary>
        bool OpenImage(string rf, Dictionary<string, object> el, int pose)
        {
            var res = ov.CurrentPreset.ResolveImage(rf);
            Img im = null;
            try { im = res != null ? ReadImage(res.Data) : null; } catch (Exception ex) { Main.Log("그림판: 이미지를 못 열었어요: " + ex.Message); }
            if (im == null) { Toast("이미지를 열 수 없어요"); return false; }
            float nat = 1;
            byte[] px = im.Rgba; int w = im.W, h = im.H;
            int big = Math.Max(w, h);
            if (big > PaintMax)
            {
                nat = big / (float)PaintMax;
                int nw = Math.Max(1, Mathf.RoundToInt(w / nat)), nh = Math.Max(1, Mathf.RoundToInt(h / nat));
                px = im.Resample(nw, nh).ToRgba32(false);
                w = nw; h = nh;
            }
            StartPaint(OneLayer(w, h, px), el, pose, nat);
            if (nat == 1 && !im.Animated) paint.Cur.OriginalRef = rf;
            if (im.Animated) Toast("움직이는 이미지는 지금 첫 장면만 남아요");
            return true;
        }

        static PaintStack OneLayer(int w, int h, byte[] px)
        {
            var st = new PaintStack(w, h);
            st.Load(new PaintLayer { Doc = new PaintDoc(w, h, px), Name = Loc.F("레이어 {0}", 1) });
            return st;
        }

        /// <summary>전에 레이어로 저장한 그림이면 레이어 그대로 열어요.</summary>
        bool OpenLayers(Dictionary<string, object> pl, string rf, Dictionary<string, object> el, int pose)
        {
            var list = J.Arr(pl, "layers");
            if (list == null || list.Count == 0 || J.Str(pl, "source") != rf) return false;
            int w = (int)J.Num(pl, "width", 0), h = (int)J.Num(pl, "height", 0);
            if (w < 1 || h < 1 || w > 4096 || h > 4096) return false;
            var st = new PaintStack(w, h);
            try
            {
                foreach (var o in list)
                {
                    string r = J.Str(o, "image");
                    var res = ov.CurrentPreset.ResolveImage(r);
                    var im = res != null ? Png.Decode(res.Data) : null;
                    if (im == null || im.W != w || im.H != h) return false;
                    st.Load(new PaintLayer
                    {
                        Doc = new PaintDoc(w, h, im.Rgba, OpenOriginal(J.Str(o, "original"), w, h)), KeepOriginal = J.Str(o, "original") != null, OriginalRef = J.Str(o, "original"), Name = J.Str(o, "name") ?? Loc.F("레이어 {0}", st.Layers.Count + 1),
                        Visible = J.Bool(o, "visible", true), Opacity = Mathf.Clamp01(J.Num(o, "opacity", 1)), SavedRef = r,
                        Shape = ReadShape(J.Obj(o, "shape")),
                    });
                }
            }
            catch (Exception ex) { Main.Log("그림판: 레이어를 못 열었어요: " + ex.Message); return false; }
            StartPaint(st, el, pose, Mathf.Max(0.01f, J.Num(pl, "scale", 1)));
            st.Active = (int)J.Num(pl, "active", st.Layers.Count - 1);
            var rg = J.Arr(pl, "region");
            if (rg != null && rg.Count == 4)
            {
                var q = new int[4];
                for (int i = 0; i < 4; i++) q[i] = Mathf.Clamp(Convert.ToInt32(rg[i]), 0, i % 2 == 0 ? w : h);
                if (q[2] > q[0] && q[3] > q[1]) paintRegion = q;
            }
            return true;
        }

        byte[] OpenOriginal(string rf, int w, int h)
        {
            if (rf == null) return null;
            var res = ov.CurrentPreset.ResolveImage(rf); var im = res != null ? ReadImage(res.Data) : null;
            return im != null && im.W == w && im.H == h ? im.Rgba : null;
        }

        /// <summary>레이어가 둘 이상이면 (하나라도 꺼졌거나 옅으면) 다시 고칠 수 있게 레이어째 프리셋에 남겨요.</summary>
        Dictionary<string, object> SaveLayers(string source, int x0, int y0, int x1, int y1)
        {
            if (paint.Layers.Count < 2 && paint.Cur.Visible && paint.Cur.Opacity >= 1 && paint.Cur.Shape == null && !paint.Cur.KeepOriginal) return null;
            var list = new List<object>();
            foreach (var l in paint.Layers)
            {
                if (l.SavedRef == null || l.SavedVersion != l.Doc.Version) { l.SavedRef = ov.AddImage(l.Doc.Encode(0, 0, paint.W, paint.H), "png", true); l.SavedVersion = l.Doc.Version; }
                var o = new Dictionary<string, object> { { "image", l.SavedRef }, { "name", l.Name }, { "visible", l.Visible }, { "opacity", Math.Round(l.Opacity, 3) } };
                if (l.Shape != null) o["shape"] = WriteShape(l.Shape);
                if (l.KeepOriginal && l.Doc.HasOriginal)
                {
                    if (l.OriginalRef == null) l.OriginalRef = ov.AddImage(new PaintDoc(paint.W, paint.H, l.Doc.Original).Encode(0, 0, paint.W, paint.H), "png", true);
                    o["original"] = l.OriginalRef;
                }
                list.Add(o);
            }
            return new Dictionary<string, object>
            {
                { "source", source }, { "width", (double)paint.W }, { "height", (double)paint.H }, { "scale", (double)paintNat }, { "active", (double)paint.Active },
                { "region", new List<object> { (double)x0, (double)y0, (double)x1, (double)y1 } }, { "layers", list },
            };
        }

        static Img ReadImage(byte[] data)
        {
            var a = AnimCodec.Decode(data);
            if (a != null) return a;
            if (Png.Is(data)) { a = Png.Decode(data); if (a != null) return a; }
            var t = LoadTexture(data);
            if (t == null) return null;
            var c = t.GetPixels32();
            var im = new Img { W = t.width, H = t.height, Rgba = new byte[t.width * t.height * 4] };
            for (int y = 0; y < im.H; y++)
                for (int x = 0, o = y * im.W * 4, i = (im.H - 1 - y) * im.W; x < im.W; x++, o += 4, i++)
                { im.Rgba[o] = c[i].r; im.Rgba[o + 1] = c[i].g; im.Rgba[o + 2] = c[i].b; im.Rgba[o + 3] = c[i].a; }
            Destroy(t);
            return im;
        }

        void StartPaint(PaintStack d, Dictionary<string, object> el, int pose, float nat)
        {
            ClosePaint();
            CommitEditIfAny();
            if (pop != Pop.None) ClosePop();
            paint = d; paintEl = el; paintPose = pose; paintNat = nat; paintKey = -1;
            paintRegion = new[] { 0, 0, d.W, d.H };
            layScroll = 0; layMenu = null; laySel.Clear(); layFrom = null;
            corners.Clear(); cornerOf = null; pickBack = PT.Pen;
            FontLib.SetupText(); textSel.Clear(); charSel.Clear(); charOf = null; paintFonts = false;
            pFit = true; pAsk = false; pDrag = 0; cutPts = null;
            if (ptool == PT.Pick || (ptool == PT.Restore && !d.Cur.Doc.HasOriginal)) ptool = PT.Pen;
        }

        void ClosePaint()
        {
            if (paintPicking) StopPaintPicker();
            SaveBack(); ClearSel(); DropBack(); StopNukki(); nukLast = null; nukNet = null; nukAi = null; nukAiOf = null; nukPts = null;
            dotTool = PT.Back; dotAt = -10;
            paint = null; paintEl = null; paintHost = null; paintNewS = PaintNewScale; cutPts = null; pDrag = 0; pAsk = false;
            if (paintTex != null) { paintTex.Destroy(); paintTex = null; }
        }

        void DestroyPaint()
        {
            ClosePaint();
            if (dotTex != null) Destroy(dotTex); dotTex = null;
            if (scrTex != null) Destroy(scrTex); scrTex = null; if (svTex != null) Destroy(svTex); if (hueTex != null) Destroy(hueTex); if (gradTex != null) Destroy(gradTex); gradTex = null; gradTexFor = null; if (lineMat != null) Destroy(lineMat);
            svTex = hueTex = null; lineMat = null;
        }

        void AskClosePaint() { paint.EndMove(false); selDX = selDY = 0; selTo = null; pDrag = 0; if (paint.Dirty) pAsk = true; else ClosePaint(); }

        // ── 저장 ──
        void SavePaint(bool asKey = false)
        {
            paint.End();
            if (paintKey >= 0) { SaveKeyPaint(); return; }
            var flat = paint.Merged();
            int x0, y0, x1, y1;
            if (!flat.Bounds(out x0, out y0, out x1, out y1)) { Toast("빈 그림이에요. 먼저 그려 주세요"); return; }
            var el = paintEl;
            if (el == null)
            {
                string nr = ov.AddImage(flat.Encode(x0, y0, x1, y1), "png", true);
                float s = paintNewS; var host = paintHost;
                float cx = paintCx + ((x0 + x1) / 2f - paint.W / 2f) * s, cy = paintCy + ((y0 + y1) / 2f - paint.H / 2f) * s;
                int iw = x1 - x0, ih = y1 - y0;
                var pl = SaveLayers(nr, x0, y0, x1, y1);
                ClosePaint();
                if (asKey) { MakeKey(nr, null, cx, cy, Mathf.Max(1, iw * s), Mathf.Max(1, ih * s), 0, pl, null); return; }
                var kl = ElemList(0);
                if (host != null && (kl == null || !kl.Contains(host))) host = null;
                AddSpriteWith(nr, iw, ih, cx, cy, Mathf.Max(1, iw * s), Mathf.Max(1, ih * s), host != null ? "그린 그림을 키에 붙였어요" : "그린 그림을 이미지로 만들었어요", pl, host, false); // 그린 그대로 (키가 돌아가 있어도 안 돌려요)
                return;
            }
            var arr = ElemList(2);
            if (arr == null || !arr.Contains(el)) { ClosePaint(); Toast("고치던 이미지가 없어졌어요"); return; }
            var poses = Poses(el, false);
            var target = paintPose >= 0 && poses != null && paintPose < poses.Count ? poses[paintPose] as Dictionary<string, object> : null;

            // 그린 부분에 상자를 맞춰요: 밖에 그렸으면 커지고, 잘라 냈으면 작아져요 (원래 그림은 화면에서 제자리)
            var rg = paintRegion; // 지금 상자가 차지하는 자리
            var to = new[] { x0, y0, x1, y1 };
            SpriteFit.Region(el, target, rg, to);
            x0 = to[0]; y0 = to[1]; x1 = to[2]; y1 = to[3];
            string reference = ov.AddImage(flat.Encode(x0, y0, x1, y1), "png", true);
            // 캔버스 텍스트를 열어서 텍스트 하나로만 고쳤으면 계속 텍스트로 (폰트·글자·연결을 이어서 쓸 수 있게)
            var keepText = target == null && TextStyle(el) != null && paint.Layers.Count == 1 && paint.Cur.Visible && paint.Cur.Opacity >= 1 && paint.Cur.Shape != null && paint.Cur.Shape.IsText ? paint.Cur.Shape : null;
            var layers = keepText != null ? null : SaveLayers(reference, x0, y0, x1, y1);
            var owner = target ?? el;
            if (layers != null) owner["paintLayers"] = layers; else owner.Remove("paintLayers");
            if (target != null) SpriteFit.Pose(el, target, rg, to, paintNat, reference);
            else
            {
                SpriteFit.Base(el, rg, to, paintNat, reference);
                if (keepText != null)
                {
                    var ts = J.Obj(el, "textStyle"); float k = Mathf.Max(0.01f, J.Num(ts, "k", 1));
                    PutShape(ts, keepText.Box(0, 0, 0, 0).Scaled(1 / k));
                    ts["image"] = reference;
                    ts["imgX"] = (double)(x0 - keepText.X); ts["imgY"] = (double)(y0 - keepText.Y);
                    ts["boxW"] = Math.Round((x1 - x0) / k, 3); ts["boxH"] = Math.Round((y1 - y0) / k, 3);
                }
                else el.Remove("textStyle"); // 이제 그림판 레이어로 고쳐요
            }
            ClosePaint();
            Changed(false);
            Toast("이미지를 고쳤어요 (Ctrl+Z로 되돌리기)");
        }

        // ── 화면 ──
        Rect PView { get { return Ui.R(78, 46, WW - 78 - 212 - LayW, WH - 46 - 30); } }
        Vector2 PToImg(Vector2 m) { var v = PView; return new Vector2((m.x - v.center.x) / pz + pvx, (m.y - v.center.y) / pz + pvy); }
        Vector2 PToScr(float x, float y) { var v = PView; return new Vector2((x - pvx) * pz + v.center.x, (y - pvy) * pz + v.center.y); }

        void DrawPaint(Event e)
        {
            var view = PView;
            if (pFit)
            {
                pz = Mathf.Min((view.width - 24 * K) / paint.W, (view.height - 24 * K) / paint.H);
                pz = Mathf.Min(pz, 8 * K); pvx = paint.W / 2f; pvy = paint.H / 2f; pFit = false;
            }
            PollPaintPicker(e, view);
            PollNukki();
            paint.RefreshText();
            if (pAsk) { Ui.Blocked = true; layMenu = null; }
            else if (nukJob != null)
            {
                Ui.Blocked = true; layMenu = null; // 계산하는 동안 그림이 바뀌지 않게
                if (e.type == EventType.KeyDown) { if (Shortcuts.Is(e, Act.Close)) StopNukki(); e.Use(); }
            }
            else if (layMenu != null)
            {
                Ui.Blocked = true; // 메뉴가 떠 있는 동안 뒤는 안 눌리게
                if (e.type == EventType.KeyDown) { if (Shortcuts.Is(e, Act.Close)) layMenu = null; e.Use(); }
            }
            else { if (!SidesEditing(e) && !TextTyping(e)) PaintKeys(e); if (paint == null) return; PaintInput(e, view); }

            // 그림
            Ui.Fill(view, Ui.Hex("#141416"));
            if (e.type == EventType.Repaint) PaintBlit(view);
            if (e.type == EventType.Repaint) { SelView(view); NukkiStrokeView(view); LayerPill(view); }
            if (e.type == EventType.Repaint) { PaintLines(view, e); BrushDotView(view); }
            // 선이 삐져나온 곳을 덮어요
            Ui.Fill(Ui.R(1, 1, WW - 2, 45), Ui.PanelBg);
            Ui.Fill(Ui.R(1, 46, 77, WH - 47), Ui.PanelBg);
            Ui.Fill(Ui.R(WW - 212 - LayW, 46, 211 + LayW, WH - 47), Ui.PanelBg);
            Ui.Fill(Ui.R(78, WH - 30, WW - 290 - LayW, 29), Ui.PanelBg);

            // 위: 제목·되돌리기·저장
            Ui.Text(Ui.R(16, 0, 260, 46), paintHost != null ? "키에 붙일 그림" : paintEl == null ? "그림 그리기" : paintKey == 1 ? "눌린 모습 그리기" : paintKey == 0 ? "키 그림 그리기" : "이미지 그리기·자르기", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            float bx = paintEl == null && paintHost == null ? 104 : 0; // 새 그림이면 [키로 만들기]도
            if (PBtn(WW - 390 - bx, 9, 64, 28, "되돌리기", false, paint.CanUndo)) { SelBeforeUndo(); paint.Undo(); }
            if (PBtn(WW - 320 - bx, 9, 74, 28, "다시 실행", false, paint.CanRedo)) paint.Redo();
            if (PBtn(WW - 204 - bx, 9, 64, 28, "취소", false, true)) { AskClosePaint(); if (paint == null) return; }
            if (bx > 0 && PBtn(WW - 236, 9, 98, 28, "키로 만들기", true, true)) { SavePaint(true); if (paint == null) return; }
            if (PBtn(WW - 132, 9, 120, 28, paintHost != null ? "키에 붙이기" : paintEl == null ? "이미지로 만들기" : "적용", true, true)) { SavePaint(); if (paint == null) return; }

            // 왼쪽: 도구
            ptTip = null;
            float ty = 54;
            PRow(ref ty, PT.Pen, "pencil", "펜", PT.Eraser, "eraser", "지우개");
            PRow(ref ty, PT.Scratch, "scratch", "스크래치", PT.Fill, "bucket", "페인트");
            PRow(ref ty, PT.Pixel, "pixel", "픽셀", PT.Pick, "pipette", "스포이트"); PLine(ref ty);
            PRow(ref ty, PT.Shape, "shapes", "도형", PT.Text, "text", "텍스트");
            if (PIcon(8, ty, "addimage", "이미지 불러오기", false)) PickPaintImage();
            PTool(41, ty, PT.Back, "backdrop", "배경"); ty += 33; PLine(ref ty);
            PRow(ref ty, PT.Blur, "blur", "흐림", PT.Mosaic, "mosaic", "모자이크"); PLine(ref ty);
            PRow(ref ty, PT.Select, "select", "선택", PT.Move, "move", "옮기기");
            PRow(ref ty, PT.Cut, "scissors", "자르기", PT.Nukki, "wand", "누끼");
            if (paint.Cur.Doc.HasOriginal) { PLine(ref ty); PTool(8, ty, PT.Restore, "restore", "되살리기"); }

            // 아래: 도움말
            string tip = ptool == PT.Cut ? (cutPts == null ? (cutShape == "lasso" ? "원하는 모양을 따라 그려 주세요" : "끌어서 모양을 그려 주세요 (Shift: 가로세로 같게)") : "안쪽을 끌면 옮겨져요. 오른쪽에서 남길지 지울지 골라 주세요")
                : ptool == PT.Nukki ? NukkiTip() : ptool == PT.Select ? SelTip() : ptool == PT.Scratch ? "긋는 자리마다 다른 색이 나와요 · [ ]: 굵기 · 휠: 확대" : ptool == PT.Back ? "그림 뒤에 깔 색이나 이미지를 골라요 · 휠: 확대 · 오른쪽 버튼 끌기: 옮겨 보기" : ptool == PT.Fill ? "누른 곳과 이어진 같은 색이 한 번에 채워져요 · Alt+클릭: 색 뽑기 · 휠: 확대" : ptool == PT.Pixel ? "누르거나 끌면 칸에 맞춰 찍혀요 · Alt+클릭: 색 뽑기 · [ ]: 칸 크기 · 휠: 확대" : ptool == PT.Move ? "끌면 고른 레이어가 옮겨져요" : ptool == PT.Text ? TextTip() : ptool == PT.Shape ? "끌면 도형이 생겨요 · Ctrl+모서리 클릭: 그 모서리만 라운딩 · Shift: 가로세로 같게" : ptool == PT.Mosaic ? "칠한 곳만 픽셀로 바뀌어요 · 강도가 셀수록 픽셀이 커져요 · [ ]: 굵기" : ptool == PT.Blur ? "칠한 곳만 흐려져요 · 다시 칠하면 더 흐려져요 · [ ]: 굵기" : ptool == PT.Restore ? "지운 곳을 원래대로 되살려요" : ptool == PT.Pick ? (paintPicking ? "화면 아무 곳이나 클릭하면 그 색을 가져와요 (오른쪽 클릭·Esc 취소)" : "그림에서 색을 눌러 뽑아요") : "휠: 확대 · 오른쪽 버튼 끌기: 옮겨 보기 · [ ]: 굵기";
            string size = paint.W + "×" + paint.H + " · " + Mathf.RoundToInt(pz * 100) + "%"; float sizeR = WW - 222 - LayW, sizeW = Ui.TextWidth(size, 11, false) + 4;
            Ui.TextShrink(Ui.R(88, WH - 30, sizeR - sizeW - 12 - 88, 29), Loc.T(ptName) + "  ·  " + Loc.T(tip), 11, 9, Ui.Dim, TextAnchor.MiddleLeft); // 크기 글자와 안 겹치게
            Ui.Text(Ui.R(sizeR - sizeW, WH - 30, sizeW, 29), size, 11, Ui.Dim, TextAnchor.MiddleRight);

            PaintPanel(e);
            PaintLayerPanel(e);
            PToolTip();
            if (layMenu != null) { Ui.Blocked = false; LayerMenu(e); }
            if (pAsk) { Ui.Blocked = false; DrawPaintAsk(e); }
            else if (nukJob != null) { Ui.Blocked = false; NukkiProgress(view); }
            PickPreview(e);
        }

        bool PBtn(float x, float y, float w, float h, string text, bool accent, bool on)
        {
            var r = Ui.R(x, y, w, h);
            bool hov = on && !Ui.Blocked && Ui.Hover(r);
            Ui.Box(r, accent ? (hov ? Ui.Hex("#9a70f8") : Ui.Accent) : hov ? Ui.PillHover : Ui.Pill, 6);
            Ui.TextShrink(Ui.R(x + 2, y, w - 4, h), text, 12, 9.5f, !on ? new Color(1, 1, 1, 0.25f) : accent ? Color.white : Ui.Value, TextAnchor.MiddleCenter, accent);
            return on && Ui.Click(r);
        }

        // 왼쪽 도구: 두 줄 아이콘 (비슷한 것끼리 묶고, 이름은 마우스를 올리면)
        string ptTip, ptName = ""; Rect ptTipAt;

        void PRow(ref float y, PT a, string ia, string na, PT b, string ib, string nb) { PTool(8, y, a, ia, na); PTool(41, y, b, ib, nb); y += 33; }
        void PLine(ref float y) { Ui.Fill(Ui.R(12, y + 1, 54, 1), new Color(1, 1, 1, 0.09f)); y += 7; }

        void PTool(float x, float y, PT t, string icon, string name)
        {
            bool on = ptool == t;
            if (on) ptName = name;
            if (PIcon(x, y, icon, name, on)) PickTool(t);
            if (ReferenceEquals(ptTip, name)) foreach (var k in ToolKeys) if (k.Value == t) { string s = Shortcuts.Show(k.Key); if (s.Length > 0) ptTip = Loc.T(name) + "  " + s; }
        }

        bool PIcon(float x, float y, string icon, string name, bool on)
        {
            var r = Ui.R(x, y, 29, 29);
            bool hov = !Ui.Blocked && Ui.Hover(r);
            if (on || hov) Ui.Box(r, on ? Ui.Accent : Ui.PillHover, 7);
            Ui.IconAt(Ui.R(x + 6, y + 6, 17, 17), icon, on ? Color.white : hov ? Ui.Value : Ui.Icon);
            if (hov) { ptTip = name; ptTipAt = r; }
            return Ui.Click(r);
        }

        void PToolTip()
        {
            if (ptTip == null || pDrag != 0) return;
            float w = Ui.TextWidth(ptTip, 11.5f, false) + 18;
            var r = new Rect(ptTipAt.xMax + 6 * K, ptTipAt.y + 3 * K, w * K, 23 * K);
            Ui.Box(r, Ui.Popup, 5, Ui.PopupBorder, 1);
            Ui.Text(r, ptTip, 11.5f, Ui.Value, TextAnchor.MiddleCenter);
        }

        void PaintPanel(Event e)
        {
            float x = WW - 200, w = 188, y = 56;
            if (ptool == PT.Cut)
            {
                Ui.Text(Ui.R(x, y, w, 18), "모양", 12, Ui.Label, TextAnchor.MiddleLeft, true);
                y += 22;
                var names = new[] { "네모", "rect", "둥근 네모", "round", "동그라미", "circle", "세모", "triangle", "별", "star", "하트", "heart", "자유롭게", "lasso" };
                for (int i = 0; i < names.Length; i += 2)
                {
                    int c = i / 2;
                    bool wide = names[i + 1] == "lasso";
                    var r = Ui.R(x + (c % 2) * 96, y + c / 2 * 34, wide ? w : 92, 30);
                    bool on = cutShape == names[i + 1];
                    Ui.Box(r, on ? Ui.TabSel : !Ui.Blocked && Ui.Hover(r) ? Ui.PillHover : Ui.Pill, 6, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
                    Ui.Text(r, names[i], 12, on ? Ui.Value : Ui.Label, TextAnchor.MiddleCenter, on);
                    if (Ui.Click(r))
                    {
                        // 이미 그린 모양이 있으면 같은 자리에서 모양만 바꿔요
                        if (cutPts != null && !wide && cutShape != "lasso") { var b = CutBox(); cutPts = PaintDoc.Shape(names[i + 1], b.x, b.y, b.width, b.height); }
                        else cutPts = null;
                        cutShape = names[i + 1];
                    }
                }
                y += 4 * 34 + 10;
                bool has = cutPts != null && pDrag != 3;
                if (paint.Layers.Count > 1)
                {
                    Ui.Text(Ui.R(x, y, 140, 22), "모든 레이어에 적용", 12, Ui.Label);
                    var tg = Ui.R(x + w - 34, y + 2, 34, 18);
                    Ui.Toggle(tg, cutAll);
                    if (Ui.Click(tg)) cutAll = !cutAll;
                    y += 30;
                }
                if (PBtn(x, y, w, 32, "안쪽만 남기기", true, has)) DoCut(true);
                y += 38;
                if (PBtn(x, y, w, 32, "안쪽 지우기", false, has)) DoCut(false);
                y += 38;
                if (PBtn(x, y, w, 28, "선택 취소", false, has)) cutPts = null;
                return;
            }
            if (ptool == PT.Move) return;
            if (ptool == PT.Select) { SelectPanel(x, y, w); return; }
            if (ptool == PT.Back || ptool == PT.Pick && pickBack == PT.Back) { BackPanel(e, x, y, w); return; }
            if (ptool == PT.Nukki) { NukkiPanel(e, x, y, w); return; }
            if (ptool == PT.Text || ptool == PT.Pick && pickBack == PT.Text) { TextPanel(e, x, y, w); return; }
            if (ptool == PT.Shape || ptool == PT.Pick && pickBack == PT.Shape) { ShapePanel(e, x, y, w); return; }
            if (ptool == PT.Pixel || ptool == PT.Pick && pickBack == PT.Pixel)
            {
                if (PBtn(x, y, 92, 28, "찍기", !pixErase, true)) pixErase = false;
                if (PBtn(x + 96, y, 92, 28, "지우기", pixErase, true)) pixErase = true;
                y += 38;
                if (!pixErase) PaintColor(e, x, w, ref y);
                PSlide(e, "xc", "칸 크기", x, ref y, w, ref pixCell, 1, MaxCell, true, "px");
                if (!pixErase) PSlide(e, "xo", "불투명도", x, ref y, w, ref pixOpacity, 0.05f, 1, false, "%");
                Ui.Text(Ui.R(x, y, 140, 22), "격자 보기", 12, Ui.Label);
                var gt = Ui.R(x + w - 34, y + 2, 34, 18);
                Ui.Toggle(gt, pixGrid);
                if (Ui.Click(gt)) pixGrid = !pixGrid;
                return;
            }
            if (ptool == PT.Fill || ptool == PT.Pick && pickBack == PT.Fill)
            {
                PaintColor(e, x, w, ref y);
                PSlide(e, "ft", "비슷한 색 범위", x, ref y, w, ref fillTol, 0, 1, false, "%");
                PSlide(e, "fo", "불투명도", x, ref y, w, ref fillOpacity, 0.05f, 1, false, "%");
                NukToggle(x, ref y, w, "이어진 곳만", ref fillJoined);
                if (paint.Layers.Count > 1) NukToggle(x, ref y, w, "다른 레이어 선도 보기", ref fillSee);
                return;
            }
            if (ptool == PT.Scratch) { ScratchPanel(e, x, y, w); return; }
            if (ptool == PT.Restore)
            {
                PSlide(e, "rs", "굵기", x, ref y, w, ref restoreSize, 1, MaxBrush, true, "px");
                PSlide(e, "rh", "또렷함", x, ref y, w, ref restoreHard, 0, 1, false, "%");
                return;
            }
            if (ptool == PT.Blur)
            {
                PSlide(e, "bs", "굵기", x, ref y, w, ref blurSize, 1, MaxBrush, true, "px");
                PSlide(e, "bp", "흐림 세기", x, ref y, w, ref blurPower, 1, 100, true, "px");
                PSlide(e, "bh", "또렷함", x, ref y, w, ref blurHard, 0, 1, false, "%");
                AllLayersRow(x, y + 2, w, ref fxAll);
                return;
            }
            if (ptool == PT.Mosaic)
            {
                PSlide(e, "ms", "굵기", x, ref y, w, ref mosSize, 1, MaxBrush, true, "px");
                PSlide(e, "mp", "강도", x, ref y, w, ref mosPower, 0, 100, true, "", true);
                PSlide(e, "mh", "또렷함", x, ref y, w, ref mosHard, 0, 1, false, "%");
                AllLayersRow(x, y + 2, w, ref fxAll);
                return;
            }
            if (ptool == PT.Eraser)
            {
                PSlide(e, "es", "굵기", x, ref y, w, ref eraseSize, 1, MaxBrush, true, "px");
                PSlide(e, "eh", "또렷함", x, ref y, w, ref eraseHard, 0, 1, false, "%");
                AllLayersRow(x, y + 2, w, ref eraseAll);
                return;
            }
            PaintColor(e, x, w, ref y);
            PSlide(e, "ps", "굵기", x, ref y, w, ref penSize, 1, MaxBrush, true, "px");
            PSlide(e, "ph", "또렷함", x, ref y, w, ref penHard, 0, 1, false, "%");
            PSlide(e, "po", "불투명도", x, ref y, w, ref penOpacity, 0.05f, 1, false, "%");
        }

        /// <summary>색 고르기 + 최근·고정 색 + 스포이트 (펜·도형).</summary>
        void PaintColor(Event e, float x, float w, ref float y)
        {
            // 자리가 모자라면 스포이트를 최근 색 둘째 줄로 옮기고 색 네모를 줄여요
            float room = WH - 8 - y;
            bool tight = room < 200;
            float svH = tight ? Mathf.Clamp(92 - (166 - room), 24, 92) : 92;
            var sv = Ui.R(x, y, w, svH);
            EnsurePaintColorTex();
            if (e.type == EventType.Repaint)
            {
                GUI.DrawTexture(sv, svTex);
                var p = new Vector2(sv.x + pSat * sv.width, sv.y + (1 - pVal) * sv.height);
                Ui.Box(new Rect(p.x - 5 * K, p.y - 5 * K, 10 * K, 10 * K), Color.HSVToRGB(pHue, pSat, pVal), 5, Color.white, 1.5f);
            }
            PDrag(e, "sv", sv, m => { pSat = Mathf.Clamp01((m.x - sv.x) / sv.width); pVal = 1 - Mathf.Clamp01((m.y - sv.y) / sv.height); });
            y += svH + 6;
            var hu = Ui.R(x, y, w, 12);
            if (e.type == EventType.Repaint)
            {
                GUI.DrawTexture(hu, hueTex);
                Ui.Box(new Rect(hu.x + pHue * hu.width - 3 * K, hu.y - 2 * K, 6 * K, hu.height + 4 * K), Color.HSVToRGB(pHue, 1, 1), 3, Color.white, 1.5f);
            }
            PDrag(e, "hue", hu, m => pHue = Mathf.Clamp01((m.x - hu.x) / hu.width));
            y += 20;
            if (room - svH - 26 < 40) return; // 창이 아주 낮으면 여기까지 (스포이트는 왼쪽에도 있어요)
            // 지금 색 + 최근·고정 색
            Ui.Box(Ui.R(x, y, 40, 40), Color.HSVToRGB(pHue, pSat, pVal), 7, Ui.PopupBorder, 1);
            Palette.EnsureLoaded();
            int n = 0;
            var seen = new HashSet<string>();
            foreach (var list in new[] { Palette.PinSolid, Palette.RecentSolid })
                foreach (var s in list)
                {
                    RGBA c;
                    if (n >= (tight ? 7 : 14) || !Css.TryParseColor(s, out c)) continue;
                    var col = new Color(c.R, c.G, c.B, 1);
                    if (!seen.Add(ColorUtility.ToHtmlStringRGB(col))) continue;
                    var r = Ui.R(x + 48 + n % 7 * 20, y + n / 7 * 21, 17, 18);
                    Ui.Box(r, col, 4, !Ui.Blocked && Ui.Hover(r) ? Color.white : Ui.PopupBorder, 1);
                    if (Ui.Click(r)) SetPen(col);
                    n++;
                }
            if (tight)
            {
                if (PBtn(x + 48, y + 20, w - 48, 20, "스포이트", ptool == PT.Pick, true)) UsePicker();
                y += 48;
                return;
            }
            y += 48;
            if (PBtn(x, y, w, 26, "스포이트", ptool == PT.Pick, true)) UsePicker();
            y += 34;
        }

        /// <summary>획이 끝난 뒤: 아무 일도 없었으면 왜 그런지 알려줘요.</summary>
        void StrokeNote()
        {
            if (paint.Turned != null) Toast(paint.Turned.IsText ? "텍스트가 그림으로 바뀌었어요. 텍스트로 되돌리려면 Ctrl+Z" : "도형이 그림으로 바뀌었어요. 도형으로 되돌리려면 Ctrl+Z");
            else if (ptool != PT.Pen && ptool != PT.Scratch && ptool != PT.Restore && !(ptool == PT.Pixel && !pixErase) && paint.LastStroke == 1)
                Toast(paint.Layers.Count > 1 && !EveryLayer ? "고른 레이어에는 여기 그림이 없어요. 레이어를 고르거나 [모든 레이어에 적용]을 켜 주세요" : "여기엔 그림이 없어요");
            else if ((ptool == PT.Blur || ptool == PT.Mosaic) && paint.LastStroke == 2) Toast("한 가지 색인 곳은 바뀌지 않아요. 가장자리나 무늬가 있는 곳을 칠해 주세요");
        }

        /// <summary>페인트 통: 고른 레이어에 채워요. 경계는 보이는 그림 전체에서 찾아요 (선을 다른 레이어에 그렸어도).</summary>
        void FillAt(Vector2 q)
        {
            if (paint.Busy) return;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            if (x < 0 || y < 0 || x >= paint.W || y >= paint.H) return;
            var c = Color.HSVToRGB(pHue, pSat, pVal); var was = paint.Cur.Shape;
            byte[] see = paint.Cur.Doc.Px;
            if (fillSee && paint.Layers.Count > 1) { paint.Compose(); see = paint.Flat; }
            var px = Bucket.Fill(paint.Cur.Doc.Px, see, paint.W, paint.H, x, y, new RGBA(c.r, c.g, c.b, 1), fillOpacity, fillTol, fillJoined);
            if (px == null) return;
            var ar = PaintArea(); if (x >= ar[0] && y >= ar[1] && x < ar[2] && y < ar[3]) OnlyIn(px, paint.Cur.Doc.Px, ar); // 상자 안을 눌렀으면 둘레 여유까지 번지지 않게
            if (!paint.SetPixels(px)) return;
            Palette.Remember("#" + ColorUtility.ToHtmlStringRGB(c), false);
            if (was != null) Toast(was.IsText ? "텍스트가 그림으로 바뀌었어요. 텍스트로 되돌리려면 Ctrl+Z" : "도형이 그림으로 바뀌었어요. 도형으로 되돌리려면 Ctrl+Z");
        }

        void AllLayersRow(float x, float y, float w, ref bool on)
        {
            if (paint.Layers.Count < 2) return;
            Ui.Text(Ui.R(x, y, 150, 22), "모든 레이어에 적용", 12, Ui.Label);
            var tg = Ui.R(x + w - 34, y + 2, 34, 18);
            Ui.Toggle(tg, on);
            if (Ui.Click(tg)) on = !on;
        }

        void DoCut(bool keep)
        {
            if (!(cutAll && paint.Layers.Count > 1) && !LayerOn()) return;
            paint.Cut(cutPts, keep, cutAll && paint.Layers.Count > 1);
            cutPts = null;
        }

        /// <summary>꺼진 레이어에는 못 그려요 (안 보이는 채로 바뀌지 않게).</summary>
        bool LayerOn()
        {
            if (paint.Cur.Visible) return true;
            Toast("꺼진 레이어예요. 눈을 눌러 켜 주세요");
            return false;
        }

        // ── 레이어 목록 (맨 위 = 앞) ──
        const float LayW = 150;
        int layScroll, layPress = -1, layDrop = -1;
        bool layMoved;

        void PaintLayerPanel(Event e)
        {
            float x = WW - 212 - LayW + 6, w = LayW - 12;
            int n = paint.Layers.Count;
            Ui.Fill(Ui.R(WW - 212 - LayW, 46, 1, WH - 47), Ui.Line);
            Ui.Fill(Ui.R(WW - 212, 46, 1, WH - 47), Ui.Line);
            Ui.Text(Ui.R(x + 2, 52, 80, 24), "레이어", 12, Ui.Label, TextAnchor.MiddleLeft, true);
            if (PBtn(x + w - 52, 52, 52, 24, "추가", false, !paint.Busy && n < paint.MaxLayers)) paint.Add(paint.NextName(k => Loc.F("레이어 {0}", k)));

            const float RowH = 30, Top = 82;
            float foot = WH - 30 - 112; // 아래: 불투명도 + 버튼
            int vis = Mathf.Max(1, Mathf.FloorToInt((foot - Top) / RowH));
            n = paint.Layers.Count;
            layScroll = Mathf.Clamp(layScroll, 0, Mathf.Max(0, n - vis));
            var box = Ui.R(x, Top, w, vis * RowH);
            if (!Ui.Blocked && e.type == EventType.ScrollWheel && box.Contains(e.mousePosition)) { layScroll = Mathf.Clamp(layScroll + (e.delta.y > 0 ? 1 : -1), 0, Mathf.Max(0, n - vis)); e.Use(); }

            if (pDrag == 6 && e.type == EventType.MouseDrag)
            {
                if (Mathf.Abs(e.mousePosition.y - pStart.y) > 4 * K) layMoved = true;
                layDrop = Mathf.Clamp(Mathf.RoundToInt((e.mousePosition.y - box.y) / (RowH * K)) + layScroll, 0, n);
                e.Use();
            }
            var picked = PickedLayers(); bool many = picked.Count > 1;
            if (many) Ui.Text(Ui.R(x + 2 + Ui.TextWidth(Loc.T("레이어"), 12, true) + 6, 52, 40, 24), "(" + picked.Count + ")", 11, Ui.Dim);
            for (int row = layScroll; row < Mathf.Min(n, layScroll + vis); row++)
            {
                int i = n - 1 - row;
                var L = paint.Layers[i];
                float y = Top + (row - layScroll) * RowH;
                var r = Ui.R(x, y, w, RowH - 2);
                bool on = i == paint.Active, also = !on && many && picked.Contains(L);
                Ui.Box(r, on ? Ui.Hex("#3a2f5c") : also ? Ui.Hex("#2f2849") : !Ui.Blocked && Ui.Hover(r) ? Ui.Hex("#28282b") : Ui.Card, 6);
                var eye = Ui.R(x + 2, y + 2, 26, RowH - 6);
                Ui.IconAt(Ui.R(x + 7, y + 6.5f, 15, 15), "eye", L.Visible ? Ui.Icon : Ui.Hex("#5a5a5e"));
                if (!L.Visible) Ui.Fill(Ui.R(x + 6, y + 13.5f, 17, 1.4f), Ui.Hex("#9a9aa0"));
                Ui.TextFit(Ui.R(x + 32, y, w - (L.Opacity < 1 ? 72 : 38), RowH - 2), L.Shape != null && L.Shape.IsText ? TextTitle(L) : L.Name, 12, L.Visible ? Ui.Value : Ui.Dim, TextAnchor.MiddleLeft, on);
                if (L.Opacity < 1) Ui.Text(Ui.R(x + w - 40, y, 34, RowH - 2), Mathf.RoundToInt(L.Opacity * 100) + "%", 10, Ui.Dim, TextAnchor.MiddleRight);
                if (!Ui.Blocked && pDrag == 0 && !paint.Busy && e.type == EventType.MouseDown && e.button == 1 && r.Contains(e.mousePosition))
                {
                    PickLayers(many && picked.Contains(L) ? picked : new List<PaintLayer>(), L); // 고른 것 안이면 다 같이
                    if (ptool == PT.Restore && !paint.Cur.Doc.HasOriginal) ptool = PT.Pen;
                    layMenu = L; layMenuAt = e.mousePosition;
                    e.Use();
                    return;
                }
                if (Ui.Click(eye)) { if (many && picked.Contains(L)) paint.SetVisible(picked, !L.Visible); else paint.SetVisible(i, !L.Visible); return; }
                if (pDrag == 0 && Ui.Click(r)) { ClickLayer(L, e); pDrag = 6; pStart = e.mousePosition; layPress = row; layDrop = -1; layMoved = false; }
            }
            if (pDrag == 6 && layMoved && layDrop >= 0) Ui.Fill(Ui.R(x, Top + (layDrop - layScroll) * RowH - 2, w, 2), Ui.Accent);

            float fy = foot + 4, op = paint.Cur.Opacity;
            PSlide(e, "lo", "불투명도", x + 2, ref fy, w - 4, ref op, 0, 1, false, "%");
            if (op != paint.Cur.Opacity) paint.SetOpacity(op, picked.ToArray());
            float hw = (w - 6) / 2;
            if (PBtn(x, fy, hw, 26, "복제", false, !paint.Busy && n + picked.Count <= paint.MaxLayers)) DuplicateLayers();
            if (PBtn(x + hw + 6, fy, hw, 26, "삭제", false, !paint.Busy && n > picked.Count)) RemoveLayers();
            fy += 32;
            if (many) { if (PBtn(x, fy, w, 26, "고른 것 합치기", false, !paint.Busy)) paint.Merge(picked); }
            else if (PBtn(x, fy, w, 26, "아래와 합치기", false, !paint.Busy && paint.Active > 0)) paint.MergeDown();
        }

        // ── 레이어 오른쪽 클릭 메뉴 ──
        PaintLayer layMenu; Vector2 layMenuAt;

        void LayerMenu(Event e)
        {
            const float MW = 116, RH = 28;
            int n = paint.Layers.Count, at = paint.Layers.IndexOf(layMenu);
            if (at < 0) { layMenu = null; return; }
            float x = Mathf.Min((layMenuAt.x - Ui.Ox) / K, WW - MW - 6), y = Mathf.Min((layMenuAt.y - Ui.Oy) / K, WH - RH * 4 - 14);
            var box = Ui.R(x, y, MW, RH * 4 + 8);
            Ui.Box(box, Ui.PanelBg, 8, Ui.PopupBorder, 1);
            var names = new[] { "맨 위로", "맨 아래로", "복제", "삭제" };
            var ls = PickedLayers(); bool many = ls.Count > 1;
            var on = new[] { many || at < n - 1, many || at > 0, n + ls.Count <= paint.MaxLayers, n > ls.Count };
            for (int i = 0; i < 4; i++)
            {
                var r = Ui.R(x + 4, y + 4 + i * RH, MW - 8, RH);
                if (on[i] && Ui.Hover(r)) Ui.Box(r, Ui.PillHover, 5);
                Ui.Text(Ui.R(x + 14, y + 4 + i * RH, MW - 24, RH), names[i], 12, !on[i] ? new Color(1, 1, 1, 0.25f) : i == 3 ? Ui.Hex("#ff7b7b") : Ui.Value);
                if (!on[i] || !Ui.Click(r)) continue;
                layMenu = null;
                if (i == 0) { var rest = paint.Layers.FindAll(l => !ls.Contains(l)); if (rest.Count > 0) paint.Move(ls, rest[rest.Count - 1]); }
                else if (i == 1) paint.Move(ls, null);
                else if (i == 2) DuplicateLayers();
                else RemoveLayers();
                return;
            }
            if (e.type == EventType.MouseDown && !box.Contains(e.mousePosition)) { layMenu = null; e.Use(); }
        }

        void SetPen(Color c)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            if (s > 0 && v > 0) pHue = h; // 무채색이면 색상 막대는 그대로
            pSat = s; pVal = v;
        }

        void EnsurePaintColorTex()
        {
            if (hueTex == null)
            {
                hueTex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 128; i++) hueTex.SetPixel(i, 0, Color.HSVToRGB(i / 127f, 1, 1));
                hueTex.Apply(false);
            }
            if (svTex == null) svTex = new Texture2D(48, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            if (svFor == pHue) return;
            svFor = pHue;
            for (int y = 0; y < 32; y++) for (int x = 0; x < 48; x++) svTex.SetPixel(x, y, Color.HSVToRGB(pHue, x / 47f, y / 31f));
            svTex.Apply(false);
        }

        void PSlide(Event e, string id, string label, float x, ref float y, float w, ref float val, float min, float max, bool px, string unit, bool even = false)
        {
            Ui.Text(Ui.R(x, y, 100, 18), label, 12, Ui.Label);
            Ui.Text(Ui.R(x + w - 80, y, 80, 18), px ? Mathf.RoundToInt(val) + unit : Mathf.RoundToInt(val * 100) + unit, 12, Ui.Value, TextAnchor.MiddleRight);
            PBar(e, id, x, y + 24, w, ref val, min, max, px, even);
            y += 42;
        }

        void PBar(Event e, string id, float x, float y, float w, ref float val, float min, float max, bool px, bool even)
        {
            float t = Mathf.Clamp01((val - min) / (max - min));
            if (px && !even) t = Mathf.Sqrt(t); // 작은 굵기를 세밀하게
            var bar = Ui.R(x, y, w, 5);
            Ui.Box(bar, Ui.Pill, 2.5f);
            if (t > 0.02f) Ui.Box(new Rect(bar.x, bar.y, bar.width * t, bar.height), Ui.Accent, 2.5f);
            Ui.Box(new Rect(bar.x + bar.width * t - 7 * K, bar.center.y - 7 * K, 14 * K, 14 * K), Color.white, 7);
            float nv = val; bool hit = false;
            PDrag(e, id, new Rect(bar.x - 7 * K, bar.y - 8 * K, bar.width + 14 * K, 21 * K), m =>
            {
                float k = Mathf.Clamp01((m.x - bar.x) / bar.width);
                nv = min + (max - min) * (px && !even ? k * k : k);
                if (px) nv = Mathf.Max(min, Mathf.Round(nv));
                hit = true;
            });
            if (hit) val = nv;
        }

        /// <summary>누르고 끄는 동안 계속 불러줘요 (칸 밖으로 나가도).</summary>
        void PDrag(Event e, string id, Rect r, Action<Vector2> move)
        {
            if (Ui.Blocked) return;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { pSlider = id; pDrag = 5; move(e.mousePosition); e.Use(); }
            else if (pDrag == 5 && pSlider == id && e.type == EventType.MouseDrag) { move(e.mousePosition); e.Use(); }
        }

        // ── 입력 ──
        void PaintKeys(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            if (Shortcuts.Is(e, Act.Close) || Shortcuts.Is(e, Act.Editor))
            {
                if (ptool == PT.Pick || Time.unscaledTime - pickEnd < 0.4f) StopPaintPicker(); // 스포이트만 끝내요
                else if (pDrag == 1) { paint.End(); if (paint.LastStroke == 0) paint.Undo(); pDrag = 0; }
                else if (pDrag == 7) { paint.EndMove(false); pDrag = 0; }
                else if (pDrag == NukDrag) { nukPts = null; pDrag = 0; }
                else if (pDrag == SelMove) { EndSelMove(false); pDrag = 0; }
                else if (pDrag == SelSize) { EndSelSize(false); pDrag = 0; }
                else if (pDrag == SelDrag) { cutPts = null; pDrag = 0; }
                else if (ptool == PT.Select && selMask != null) SetSel(null);
                else if (pDrag >= 11) TextCancel();
                else if (pDrag >= 8) ShapeCancel();
                else if (ptool == PT.Text && TextUnselect()) { }
                else if (cutPts != null) { cutPts = null; pDrag = 0; }
                else AskClosePaint();
            }
            else if (pDrag != 0) { }
            else if (Shortcuts.Is(e, Act.Undo)) { SelBeforeUndo(); paint.Undo(); }
            else if (Shortcuts.Is(e, Act.Redo)) paint.Redo();
            else if (Shortcuts.Is(e, Act.Save)) SavePaint();
            else if (cutPts != null && Shortcuts.Is(e, Act.Confirm)) DoCut(true);
            else if (cutPts != null && Shortcuts.Is(e, Act.Delete)) DoCut(false);
            else if (ptool == PT.Shape && Shortcuts.Is(e, Act.Delete) && CurShape != null && paint.Layers.Count > 1) paint.Remove();
            else if (ptool == PT.Text && TextKey(e)) { }
            else if (ptool == PT.Select && SelKey(e)) { }
            else if (Shortcuts.Is(e, Act.SmallBrush)) StepSize(-1);
            else if (Shortcuts.Is(e, Act.BigBrush)) StepSize(1);
            else if (ToolKey(e)) { }
            else return;
            e.Use();
        }

        static readonly KeyValuePair<Act, PT>[] ToolKeys =
        {
            TK(Act.Pen, PT.Pen), TK(Act.Eraser, PT.Eraser), TK(Act.Scratch, PT.Scratch), TK(Act.Fill, PT.Fill), TK(Act.Pixel, PT.Pixel), TK(Act.Pick, PT.Pick), TK(Act.Shape, PT.Shape), TK(Act.Text, PT.Text),
            TK(Act.Back, PT.Back), TK(Act.Blur, PT.Blur), TK(Act.Mosaic, PT.Mosaic), TK(Act.Select, PT.Select), TK(Act.Move, PT.Move), TK(Act.Cut, PT.Cut), TK(Act.Nukki, PT.Nukki), TK(Act.Restore, PT.Restore),
        };
        static KeyValuePair<Act, PT> TK(Act a, PT t) { return new KeyValuePair<Act, PT>(a, t); }

        /// <summary>도구마다 정해 둔 단축키.</summary>
        bool ToolKey(Event e)
        {
            foreach (var t in ToolKeys)
                if (Shortcuts.Is(e, t.Key) && (t.Value != PT.Restore || paint.Cur.Doc.HasOriginal)) { PickTool(t.Value); return true; }
            return false;
        }

        void PickTool(PT t) { if (t == PT.Pick) UsePicker(); else ptool = t; if (t != PT.Cut) cutPts = null; }

        void StepSize(int d)
        {
            if (ptool == PT.Pixel) { pixCell = Mathf.Clamp(pixCell + d, 1, MaxCell); return; }
            if (!IsBrush(ptool) && !NukPen) return;
            float s = BrushSize;
            s = Mathf.Clamp(s + d * Mathf.Max(1, Mathf.Round(s * 0.15f)), 1, MaxBrush);
            if (NukPen) nukSize = s; else if (ptool == PT.Pen) penSize = s; else if (ptool == PT.Scratch) scrSize = s; else if (ptool == PT.Eraser) eraseSize = s; else if (ptool == PT.Restore) restoreSize = s; else if (ptool == PT.Mosaic) mosSize = s; else blurSize = s;
        }

        void PaintInput(Event e, Rect view)
        {
            var m = e.mousePosition;
            if (e.rawType == EventType.MouseUp && pDrag != 0)
            {
                if (pDrag == 1)
                {
                    paint.End();
                    StrokeNote();
                    if (ptool == PT.Pen || ptool == PT.Pixel && !pixErase) Palette.Remember("#" + ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(pHue, pSat, pVal)), false);
                }
                else if (pDrag == NukDrag) NukkiUp();
                else if (pDrag == SelDrag || pDrag == SelMove || pDrag == SelSize) SelUp();
                else if (pDrag == 6)
                {
                    if (layMoved && layDrop >= 0) DropLayers(layDrop);
                    else if (layAlone) PickLayers(new PaintLayer[0], paint.Cur);
                    layAlone = false;
                    layPress = layDrop = -1; layMoved = false;
                }
                else if (pDrag == 7) paint.EndMove(true);
                else if (pDrag >= 11) TextUp(m);
                else if (pDrag >= 8) ShapeUp();
                else if (pDrag == 5) paint.Seal();
                else if (pDrag == 3)
                {
                    var b = CutBox();
                    if (cutPts != null && (b.width * pz < 4 || b.height * pz < 4 || cutPts.Count < 6)) cutPts = null; // 그냥 누른 것
                }
                pDrag = 0;
                return;
            }
            if (e.type == EventType.ScrollWheel && view.Contains(m))
            {
                var at = PToImg(m);
                pz = Mathf.Clamp(pz * (e.delta.y > 0 ? 1 / 1.15f : 1.15f), 0.05f, 40f);
                pvx = at.x - (m.x - view.center.x) / pz; pvy = at.y - (m.y - view.center.y) / pz;
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDown && view.Contains(m) && pDrag == 0)
            {
                pLast = pStart = m;
                var q = PToImg(m);
                if (e.button != 0) pDrag = 2;
                else if (ptool == PT.Pick || (e.alt && (ptool == PT.Pen || ptool == PT.Pixel || ptool == PT.Fill || ptool == PT.Shape || ptool == PT.Text)))
                {
                    Color32 fc;
                    if (FlatAt(q, out fc)) { fc.a = 255; Picked(fc); }
                    else Toast("비어 있는 곳이에요. 색이 있는 곳을 눌러 주세요");
                }
                else if (ptool == PT.Cut)
                {
                    if (cutPts != null && CutBox().Contains(q)) pDrag = 4;
                    else { cutPts = new List<float> { q.x, q.y }; pDrag = 3; }
                }
                else if (ptool == PT.Select) SelDown(e, q);
                else if (ptool == PT.Back) { }
                else if (ptool == PT.Shape) ShapeDown(e, m, q);
                else if (ptool == PT.Text) TextDown(e, m, q);
                else if (!(IsBrush(ptool) && EveryLayer) && !LayerOn()) { }
                else if (ptool == PT.Move) pDrag = 7;
                else if (ptool == PT.Nukki) NukkiDown(q);
                else if (ptool == PT.Fill) FillAt(q);
                else if (ptool == PT.Mosaic && mosPower < 1) Toast("강도가 0이면 바뀌지 않아요. 강도를 올려 주세요");
                else if (ptool == PT.Pixel)
                {
                    var c = Color.HSVToRGB(pHue, pSat, pVal);
                    paint.Begin(pixErase ? PaintTool.Eraser : PaintTool.Pen, pixCell * 2, 1, pixErase ? 1 : pixOpacity, new RGBA(c.r, c.g, c.b, 1), pixCell);
                    paint.Line(q.x, q.y, q.x, q.y);
                    pDrag = 1;
                }
                else
                {
                    var c = Color.HSVToRGB(pHue, pSat, pVal);
                    bool pen = ptool == PT.Pen, scr = ptool == PT.Scratch;
                    if (scr && scrFresh) ShuffleInk();
                    paint.Begin(pen || scr ? PaintTool.Pen : ptool == PT.Eraser ? PaintTool.Eraser : ptool == PT.Blur ? PaintTool.Blur : ptool == PT.Mosaic ? PaintTool.Mosaic : PaintTool.Restore,
                        BrushSize, pen ? penHard : scr ? scrHard : ptool == PT.Eraser ? eraseHard : ptool == PT.Blur ? blurHard : ptool == PT.Mosaic ? mosHard : restoreHard, pen ? penOpacity : scr ? scrOpacity : 1, new RGBA(c.r, c.g, c.b, 1), ptool == PT.Mosaic ? mosPower : ptool == PT.Blur ? blurPower : 0, EveryLayer, scr ? Ink() : null);
                    paint.Line(q.x, q.y, q.x, q.y);
                    pDrag = 1;
                }
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDrag || pDrag == 0 || pDrag == 5 || pDrag == 6) return;
            var a = PToImg(pLast); var n = PToImg(m);
            if (pDrag == 1) paint.Line(a.x, a.y, n.x, n.y);
            else if (pDrag == SelDrag || pDrag == SelMove || pDrag == SelSize)
            {
                if (pDrag == SelDrag && selMode == "lasso" && (m - pLast).sqrMagnitude < 4) return;
                SelDragTo(e, m, n);
            }
            else if (pDrag == NukDrag)
            {
                if ((m - pLast).sqrMagnitude < 4) return; // 너무 촘촘하지 않게
                nukPts.Add(n.x); nukPts.Add(n.y);
            }
            else if (pDrag == 7)
            {
                var s0 = PToImg(pStart);
                paint.MoveTo(Mathf.RoundToInt(n.x - s0.x), Mathf.RoundToInt(n.y - s0.y), PickedLayers());
            }
            else if (pDrag >= 11) TextDrag(e, m, n);
            else if (pDrag >= 8) ShapeDrag(e, m, n);
            else if (pDrag == 2) { pvx -= n.x - a.x; pvy -= n.y - a.y; }
            else if (pDrag == 4 && cutPts != null) for (int i = 0; i < cutPts.Count; i += 2) { cutPts[i] += n.x - a.x; cutPts[i + 1] += n.y - a.y; }
            else if (pDrag == 3 && cutPts != null)
            {
                if (cutShape == "lasso")
                {
                    if ((m - pLast).sqrMagnitude < 4) return; // 너무 촘촘하지 않게
                    cutPts.Add(n.x); cutPts.Add(n.y);
                }
                else
                {
                    var s = PToImg(pStart);
                    float dx = n.x - s.x, dy = n.y - s.y;
                    if (e.shift) { float k = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)); dx = dx < 0 ? -k : k; dy = dy < 0 ? -k : k; }
                    cutPts = PaintDoc.Shape(cutShape, Mathf.Min(s.x, s.x + dx), Mathf.Min(s.y, s.y + dy), Mathf.Abs(dx), Mathf.Abs(dy));
                }
            }
            pLast = m;
            e.Use();
        }

        Rect CutBox()
        {
            if (cutPts == null || cutPts.Count < 2) return default(Rect);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i + 1 < cutPts.Count; i += 2)
            {
                x0 = Mathf.Min(x0, cutPts[i]); x1 = Mathf.Max(x1, cutPts[i]);
                y0 = Mathf.Min(y0, cutPts[i + 1]); y1 = Mathf.Max(y1, cutPts[i + 1]);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // ── 그리기 ──
        void PaintBlit(Rect view)
        {
            paint.Compose();
            int fx0, fy0, fx1, fy1;
            if (paintTex == null) { paintTex = new PaintTiles(paint.W, paint.H); paint.TakeFresh(out fx0, out fy0, out fx1, out fy1); paintTex.Update(paint.Flat, 0, 0, paint.W, paint.H); }
            else if (paint.TakeFresh(out fx0, out fy0, out fx1, out fy1)) paintTex.Update(paint.Flat, fx0, fy0, fx1, fy1);
            var a = PToScr(0, 0); var b = PToScr(paint.W, paint.H);
            float x0 = Mathf.Max(a.x, view.x), y0 = Mathf.Max(a.y, view.y), x1 = Mathf.Min(b.x, view.xMax), y1 = Mathf.Min(b.y, view.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            var r = Rect.MinMaxRect(x0, y0, x1, y1);
            EnsureChecker();
            GUI.DrawTextureWithTexCoords(r, checker, new Rect(0, 0, r.width / (10 * K), r.height / (10 * K)));
            BackDraw(r);
            PaintBack(r);
            paintTex.Draw(Rect.MinMaxRect(a.x, a.y, b.x, b.y), view, pz >= 3);
        }

        bool LineMat()
        {
            if (lineMat == null)
            {
                var sh = Shader.Find("Hidden/Internal-Colored");
                if (sh == null) return false;
                lineMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                lineMat.SetInt("_SrcBlend", 5); lineMat.SetInt("_DstBlend", 10);
                lineMat.SetInt("_Cull", 0); lineMat.SetInt("_ZWrite", 0); lineMat.SetInt("_ZTest", 8);
            }
            return true;
        }

        void PaintLines(Rect view, Event e)
        {
            if (!LineMat()) return;
            bool brush = !pAsk && nukJob == null && (IsBrush(ptool) || NukPen) && (view.Contains(e.mousePosition) || pDrag == 1);
            var shp = ptool == PT.Shape && !pAsk ? CurShape : null;
            bool txt = ptool == PT.Text && !pAsk;
            bool dots = !pAsk && ptool == PT.Pixel;
            bool ring = ptool == PT.Nukki && nukMode == "line" && nukPts != null && nukPts.Count >= 4;
            var box = paintEl != null && paintKey < 0 ? PaintArea() : null;
            if (box != null && box[0] <= 0 && box[1] <= 0 && box[2] >= paint.W && box[3] >= paint.H) box = null;
            if (!brush && cutPts == null && shp == null && !txt && !dots && !ring && box == null) return;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            lineMat.SetPass(0);
            GL.Begin(GL.LINES);
            if (box != null) // 이미지 상자 (밖에 그리면 같이 커져요)
            {
                GL.Color(new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.55f)); Vector2 a = PToScr(box[0], box[1]), b = PToScr(box[2], box[3]);
                PLine(view, a, new Vector2(b.x, a.y)); PLine(view, new Vector2(b.x, a.y), b); PLine(view, b, new Vector2(a.x, b.y)); PLine(view, new Vector2(a.x, b.y), a);
            }
            if (cutPts != null && cutPts.Count >= 4)
                for (int pass = 0; pass < 2; pass++)
                {
                    GL.Color(pass == 0 ? new Color(0, 0, 0, 0.75f) : Color.white);
                    int n = cutPts.Count / 2;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        var o = pass == 0 ? Vector2.one : Vector2.zero;
                        PLine(view, PToScr(cutPts[i * 2], cutPts[i * 2 + 1]) + o, PToScr(cutPts[j * 2], cutPts[j * 2 + 1]) + o);
                    }
                }
            if (shp != null)
                for (int pass = 0; pass < 2; pass++)
                {
                    GL.Color(pass == 0 ? new Color(0, 0, 0, 0.6f) : Ui.Accent);
                    var o = pass == 0 ? Vector2.one : Vector2.zero;
                    Vector2 a = PToScr(shp.X, shp.Y) + o, b = PToScr(shp.X + shp.W, shp.Y + shp.H) + o;
                    PLine(view, a, new Vector2(b.x, a.y)); PLine(view, new Vector2(b.x, a.y), b);
                    PLine(view, b, new Vector2(a.x, b.y)); PLine(view, new Vector2(a.x, b.y), a);
                }
            if (txt) TextLines(view);
            if (dots) PixelLines(view, e);
            if (ring) NukkiRing(view);
            if (brush)
            {
                float rad = Mathf.Max(1.5f, BrushSize * pz / 2f);
                var c = e.mousePosition;
                for (int pass = 0; pass < 2; pass++)
                {
                    GL.Color(pass == 0 ? new Color(0, 0, 0, 0.7f) : new Color(1, 1, 1, 0.9f));
                    float r = rad + (pass == 0 ? 1 : 0);
                    for (int i = 0; i < 48; i++)
                    {
                        float a0 = i * Mathf.PI / 24, a1 = (i + 1) * Mathf.PI / 24;
                        PLine(view, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r);
                    }
                }
            }
            GL.End();
            GL.PopMatrix();
            if (shp != null) ShapeDots(view, e, shp);
            if (txt) TextDots(view);
        }

        /// <summary>픽셀 찍기: 격자 + 지금 가리키는 칸 (GL.LINES 안에서).</summary>
        void PixelLines(Rect view, Event e)
        {
            float step = pixCell * pz;
            if (pixGrid && step >= 4)
            {
                // 보이는 칸만
                var a = PToImg(view.min); var b = PToImg(view.max);
                float x0 = Mathf.Max(0, a.x), y0 = Mathf.Max(0, a.y), x1 = Mathf.Min(paint.W, b.x), y1 = Mathf.Min(paint.H, b.y);
                float dim = Mathf.Clamp01((step - 2) / 12);
                for (int pass = 0; pass < 2; pass++)
                {
                    // 밝은 그림·어두운 그림 어디서나 보이게 두 색으로
                    GL.Color(pass == 0 ? new Color(0, 0, 0, 0.28f * dim) : new Color(1, 1, 1, 0.22f * dim));
                    var o = pass == 0 ? Vector2.one : Vector2.zero;
                    for (float x = Mathf.Ceil(x0 / pixCell) * pixCell; x <= x1; x += pixCell) PLine(view, PToScr(x, y0) + o, PToScr(x, y1) + o);
                    for (float y = Mathf.Ceil(y0 / pixCell) * pixCell; y <= y1; y += pixCell) PLine(view, PToScr(x0, y) + o, PToScr(x1, y) + o);
                }
            }
            if (!view.Contains(e.mousePosition)) return;
            var q = PToImg(e.mousePosition);
            float cx = Mathf.Floor(q.x / pixCell) * pixCell, cy = Mathf.Floor(q.y / pixCell) * pixCell;
            if (cx < 0 || cy < 0 || cx >= paint.W || cy >= paint.H) return;
            for (int pass = 0; pass < 2; pass++)
            {
                GL.Color(pass == 0 ? new Color(0, 0, 0, 0.8f) : pixErase ? new Color(1, 0.5f, 0.5f, 1) : Color.white);
                var o = pass == 0 ? Vector2.one : Vector2.zero;
                Vector2 p = PToScr(cx, cy) + o, r = PToScr(Mathf.Min(paint.W, cx + pixCell), Mathf.Min(paint.H, cy + pixCell)) + o;
                PLine(view, p, new Vector2(r.x, p.y)); PLine(view, new Vector2(r.x, p.y), r);
                PLine(view, r, new Vector2(p.x, r.y)); PLine(view, new Vector2(p.x, r.y), p);
            }
        }

        /// <summary>보기 영역 안쪽 부분만 선으로.</summary>
        static void PLine(Rect v, Vector2 a, Vector2 b)
        {
            float t0 = 0, t1 = 1, dx = b.x - a.x, dy = b.y - a.y;
            if (!PClip(-dx, a.x - v.xMin, ref t0, ref t1) || !PClip(dx, v.xMax - a.x, ref t0, ref t1)
                || !PClip(-dy, a.y - v.yMin, ref t0, ref t1) || !PClip(dy, v.yMax - a.y, ref t0, ref t1)) return;
            GL.Vertex3(a.x + dx * t0, a.y + dy * t0, 0);
            GL.Vertex3(a.x + dx * t1, a.y + dy * t1, 0);
        }

        static bool PClip(float p, float q, ref float t0, ref float t1)
        {
            if (p == 0) return q >= 0;
            float r = q / p;
            if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        void DrawPaintAsk(Event e)
        {
            Ui.Fill(Ui.R(0, 0, WW, WH), new Color(0, 0, 0, 0.45f));
            float x = WW / 2 - 150, y = WH / 2 - 60;
            Ui.Box(Ui.R(x, y, 300, 120), Ui.Popup, 10, Ui.PopupBorder, 1);
            Ui.Text(Ui.R(x + 16, y + 14, 270, 22), "그리던 걸 버릴까요?", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            Ui.Text(Ui.R(x + 16, y + 38, 270, 18), "적용하지 않은 내용은 사라져요", 12, Ui.Dim);
            if (PBtn(x + 16, y + 74, 130, 30, "계속 그리기", true, true)) pAsk = false;
            else if (PBtn(x + 154, y + 74, 130, 30, "버리기", false, true)) ClosePaint();
            else if (Shortcuts.Is(e, Act.Close)) { pAsk = false; e.Use(); }
        }
    }
}
