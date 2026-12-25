// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 일괄 이미지: 고른 키들 뒤에 이미지 한 장을 깔고 자리·크기를 맞춘 뒤 [확인]하면,
    /// 키마다 겹친 부분만 잘라서 그 키의 이미지로 넣어요. 맞추는 동안은 캔버스를 이 도구가 통째로 써요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        Img batImg; Texture2D batTex;
        List<Dictionary<string, object>> batKeys; object batRoot; string batTab;
        float batX, batY, batW, batH;             // 이미지 자리 (캔버스 좌표)
        Rect batFrom; Vector2 batAt; int batDrag; // 0 없음 1 옮기기 2 화면 옮기기 3~10 손잡이

        List<Dictionary<string, object>> SelKeyEls()
        {
            var l = new List<Dictionary<string, object>>();
            foreach (int i in SelKeyIndices()) { var el = ElAt(Enc(0, i)); if (el != null) l.Add(el); }
            return l;
        }

        /// <summary>일괄 이미지를 넣을 수 있는 고른 요소: 키, KPS 같은 칸, 그래프.</summary>
        List<Dictionary<string, object>> BatchEls()
        {
            var l = new List<Dictionary<string, object>>();
            foreach (int kind in new[] { 0, 1, 4 }) foreach (int e in sel) if (KindOf(e) == kind) { var el = ElAt(e); if (el != null) l.Add(el); }
            return l;
        }

        void PickBatchImage(List<Dictionary<string, object>> keys)
        {
            if (FilePicker.IsOpen || keys.Count == 0) return;
            object root = ov.CurrentPreset.Root; string tab = Tab;
            FilePicker.OpenFor(Main.PresetDir, Loc.T("이미지") + " (*.png;*.jpg;*.jpeg;*.gif;*.webp)\0*.png;*.jpg;*.jpeg;*.gif;*.webp\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("이미지 선택"), path =>
            {
                // 고르는 사이에 창을 닫았거나 다른 키뷰어·탭으로 바꾼 경우
                if (!IsOpen || paint != null || Sc == null || !ReferenceEquals(ov.CurrentPreset.Root, root) || Tab != tab) return;
                Img im = null;
                try { im = ReadImage(File.ReadAllBytes(path)); } catch (Exception ex) { Main.Log("일괄 이미지: " + ex.Message); }
                if (im == null) { Toast("이미지 파일을 해석할 수 없어요 (png·jpg·gif·무손실 webp)"); return; }
                bool moving = im.Animated; float k = 3000f / Mathf.Max(im.W, im.H);
                if (k < 1)
                {
                    int w = Mathf.Max(1, Mathf.RoundToInt(im.W * k)), h = Mathf.Max(1, Mathf.RoundToInt(im.H * k));
                    im = new Img { W = w, H = h, Rgba = im.Resample(w, h).ToRgba32(false) };
                }
                EndBatch();
                CommitEditIfAny(); CloseSub(); CancelCapture(); ClosePop(); Leave3D();
                drag = DragMode.None;
                batImg = new Img { W = im.W, H = im.H, Rgba = im.Rgba };
                batTex = new Texture2D(im.W, im.H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                batTex.LoadRawTextureData(im.Rgba); batTex.Apply(false, true);
                batKeys = keys; batRoot = root; batTab = tab; batDrag = 0;
                FitBatch();
                if (moving) Toast("움직이는 이미지는 첫 장면만 들어가요");
            });
        }

        /// <summary>고른 키를 모두 덮는 가장 작은 크기로, 가운데에.</summary>
        void FitBatch()
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var el in batKeys) RotBounds(J.Num(el, "dx", 0), J.Num(el, "dy", 0), J.Num(el, "width", 60), J.Num(el, "height", 60), J.Num(el, "rotation", 0), ref x0, ref y0, ref x1, ref y1);
            float k = Mathf.Max((x1 - x0) / batImg.W, (y1 - y0) / batImg.H);
            batW = batImg.W * k; batH = batImg.H * k; batX = (x0 + x1 - batW) / 2; batY = (y0 + y1 - batH) / 2;
        }

        void EndBatch() { batImg = null; batKeys = null; batRoot = null; batDrag = 0; if (batTex != null) { Destroy(batTex); batTex = null; } }

        void ApplyBatch()
        {
            var list = ElemList(0); var others = new HashSet<object>(); int n = 0;
            foreach (int kind in new[] { 1, 4 }) { var o = ElemList(kind); if (o != null) others.UnionWith(o); }
            try
            {
                var cut = new KeySlice(batImg, batX, batY, batW, batH);
                foreach (var el in batKeys)
                {
                    bool key = list != null && list.Contains(el), act = activeState && key; // 칸·그래프는 눌림 상태가 없어요
                    if (!key && !others.Contains(el)) continue;
                    bool had = !string.IsNullOrEmpty(J.Str(el, "inactiveImage")) || !string.IsNullOrEmpty(J.Str(el, "activeImage"));
                    string modeKey = act && J.Raw(el, "activeImageMode") != null ? "activeImageMode" : "imageMode";
                    bool over = !had || J.Str(el, modeKey, "replace") == "overlay";
                    // 이미지는 테두리 안쪽에 그려져요
                    bool line = over || J.Raw(el, "borderColor") != null || J.Raw(el, "borderGradient") != null || act && (J.Raw(el, "activeBorderColor") != null || J.Raw(el, "activeBorderGradient") != null);
                    float w = J.Num(el, "width", 60), h = J.Num(el, "height", 60), b = line ? Mathf.Max(0, J.Num(el, act && J.Raw(el, "activeBorderWidth") != null ? "activeBorderWidth" : "borderWidth", 1)) : 0;
                    float iw = w - b * 2, ih = h - b * 2; int ow, oh;
                    if (iw <= 0 || ih <= 0) continue;
                    var px = cut.Cut(J.Num(el, "dx", 0) + w / 2, J.Num(el, "dy", 0) + h / 2, iw, ih, J.Num(el, "rotation", 0), out ow, out oh);
                    if (px == null) continue; // 안 겹친 키는 그대로
                    string rf = ov.AddImage(new PaintDoc(ow, oh, px).Encode(0, 0, ow, oh), "png", true);
                    if (rf == null) continue;
                    el[ImgRefKey(act)] = rf; el[act ? "activeImageFit" : "idleImageFit"] = "fill";
                    el.Remove(TfKey(act)); el.Remove(KeyLayers(act));
                    if (act) el.Remove("activeImageHidden"); else el.Remove("activeImageOwn"); // 눌렀을 때도 같은 자리에
                    if (!had) el[modeKey] = "overlay"; // 글자·테두리는 그대로 보이게
                    n++;
                }
            }
            catch (Exception ex) { Main.Log("일괄 이미지: " + ex); Toast("이미지를 넣지 못했어요"); if (n > 0) Changed(false); return; }
            if (n == 0) { Toast("이미지와 겹친 키가 없어요. 이미지를 키 뒤로 옮겨 주세요"); return; }
            EndBatch();
            Changed(false);
            Toast(Loc.F("키 {0}개에 이미지를 넣었어요 (Ctrl+Z로 되돌리기)", n));
        }

        // ── 화면 ──
        void DrawBatch(Event e)
        {
            // 맞추는 사이에 프리셋이 새로 불러와졌으면 그만둬요
            if (!ReferenceEquals(ov.CurrentPreset.Root, batRoot) || Tab != batTab || pop != Pop.None) { EndBatch(); return; }
            Ui.Blocked = false;
            Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f));
            Ui.Box(Ui.R(0, 0, WW, WH), Ui.CanvasBg, 10, Ui.Hex("#2a2a2c"), 1);
            BatchKeys(e);
            if (batImg == null) return;
            BatchInput(e);
            DrawCanvas(e); // batImg가 있으면 입력은 안 받고 이미지도 같이 그려요
            // 아래: 도움말 + 버튼
            Ui.Box(Ui.R(0, BarY + 20, WW, WH - BarY - 20), Ui.BarBg, 10);
            Ui.Fill(Ui.R(0, BarY, WW, 40), Ui.BarBg);
            Ui.Fill(Ui.R(0, BarY, WW, 1), Ui.Hex("#1e1e20"));
            Ui.Text(Ui.R(16, BarY, WW - 400, 34), "이미지를 끌어서 키 뒤에 맞춰 주세요", 12, Ui.Value);
            Ui.Text(Ui.R(16, BarY + 26, WW - 400, 24), "하얀 점: 크기 (Shift: 비율 자유) · 휠: 확대 · 빈 곳 끌기: 화면 이동", 10.5f, Ui.Dim);
            float y = BarY + 15;
            if (PBtn(WW - 374, y, 104, 32, FilePicker.IsOpen ? "고르는 중…" : "다른 이미지", false, !FilePicker.IsOpen)) PickBatchImage(batKeys);
            if (PBtn(WW - 264, y, 88, 32, "키에 맞추기", false, true)) FitBatch();
            if (PBtn(WW - 170, y, 70, 32, "취소", false, true)) EndBatch();
            else if (PBtn(WW - 94, y, 80, 32, "확인", true, true)) ApplyBatch();
            DrawTitle(e);
            DrawResizeGrip();
        }

        void BatchKeys(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            float st = e.shift ? 10 : 1;
            if (e.keyCode == KeyCode.Escape || Hotkey.Parse(settings.EditorKey).Matches(e))
            {
                if (batDrag > 0 && batDrag != 2) { batX = batFrom.x; batY = batFrom.y; batW = batFrom.width; batH = batFrom.height; batDrag = 0; }
                else EndBatch();
            }
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) ApplyBatch();
            else if (e.keyCode == KeyCode.LeftArrow) batX -= st;
            else if (e.keyCode == KeyCode.RightArrow) batX += st;
            else if (e.keyCode == KeyCode.UpArrow) batY -= st;
            else if (e.keyCode == KeyCode.DownArrow) batY += st;
            e.Use();
        }

        void BatchInput(Event e)
        {
            var m = e.mousePosition;
            bool over = canvasRect.Contains(m) && !Ui.R(0, BarY, WW, WH - BarY).Contains(m);
            if (e.type == EventType.MouseDown && over && batDrag == 0)
            {
                batAt = m; batFrom = new Rect(batX, batY, batW, batH);
                var a = CanvasToScr(new Vector2(batX, batY)); float w = batW * Z, h = batH * Z;
                if (e.button != 0) batDrag = 2;
                else
                {
                    for (int i = 0; i < 8 && batDrag == 0; i++)
                        if (Mathf.Abs(m.x - a.x - HX[i] * w) <= 8 * K && Mathf.Abs(m.y - a.y - HY[i] * h) <= 8 * K) batDrag = 3 + i;
                    if (batDrag == 0) batDrag = new Rect(a.x, a.y, w, h).Contains(m) ? 1 : 2;
                }
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && batDrag != 0)
            {
                var d = (m - batAt) / Z; var f = batFrom;
                if (batDrag == 1) { batX = f.x + d.x; batY = f.y + d.y; }
                else if (batDrag == 2) { viewX -= d.x; viewY -= d.y; batAt = m; }
                else
                {
                    int g = batDrag - 3; float sx = HX[g] * 2 - 1, sy = HY[g] * 2 - 1; // -1 왼·위, 1 오른·아래, 0 가운데
                    float w = Mathf.Max(8, f.width + d.x * sx), h = Mathf.Max(8, f.height + d.y * sy);
                    if (sx != 0 && sy != 0 && !e.shift) { float k = Mathf.Max(w / f.width, h / f.height); w = f.width * k; h = f.height * k; }
                    batW = w; batH = h; batX = sx < 0 ? f.xMax - w : f.x; batY = sy < 0 ? f.yMax - h : f.y;
                }
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && batDrag != 0) { batDrag = 0; if (e.type == EventType.MouseUp) e.Use(); }
            else if (e.type == EventType.ScrollWheel && over) { ZoomAt(e.delta.y < 0 ? 1.1f : 1f / 1.1f, m); e.Use(); }
        }

        Rect BatRect() { return new Rect((batX - viewX) * Z, (batY - viewY) * Z, batW * Z, batH * Z); }

        /// <summary>캔버스 안 (BeginClip 좌표): 키 뒤에는 진하게, 키 위에는 비쳐 보이게 한 번 더.</summary>
        void BatchPicture(float alpha)
        {
            var was = GUI.color; GUI.color = new Color(1, 1, 1, was.a * alpha);
            GUI.DrawTextureWithTexCoords(BatRect(), batTex, new Rect(0, 1, 1, -1));
            GUI.color = was;
        }

        static void Frame(Rect r, float t, Color c)
        {
            Ui.Fill(new Rect(r.x, r.y, r.width, t), c); Ui.Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Ui.Fill(new Rect(r.x, r.y, t, r.height), c); Ui.Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void BatchOver()
        {
            BatchPicture(0.45f);
            float Zz = Z;
            foreach (var el in batKeys)
            {
                var r = new Rect((J.Num(el, "dx", 0) - viewX) * Zz, (J.Num(el, "dy", 0) - viewY) * Zz, J.Num(el, "width", 60) * Zz, J.Num(el, "height", 60) * Zz);
                var m0 = GUI.matrix; float rot = J.Num(el, "rotation", 0);
                if (rot != 0) GUIUtility.RotateAroundPivot(rot, r.center);
                Frame(r, Mathf.Max(1, 1.5f * K), Ui.Accent);
                GUI.matrix = m0;
            }
            var b = BatRect();
            Frame(b, Mathf.Max(1, K), Color.white);
            for (int i = 0; i < 8; i++) Ui.Box(new Rect(b.x + HX[i] * b.width - 5 * K, b.y + HY[i] * b.height - 5 * K, 10 * K, 10 * K), Color.white, i % 2 == 0 ? 2.5f : 5, Ui.Accent, 1.4f);
        }
    }
}
