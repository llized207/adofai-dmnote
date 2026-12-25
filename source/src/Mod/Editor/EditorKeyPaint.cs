// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using DMNoteKeyViewer.Core;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 그린 그림을 키로. 기본 모습은 inactiveImage, 눌린 모습은 activeImage에 들어가고 (DM Note 키 이미지와 같은 자리),
    /// 그림판 레이어는 idle/activePaintLayers에 남겨서 나중에 이어서 고칠 수 있어요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        int paintKey = -1; // 그림판이 고치는 키 이미지: 0 기본, 1 눌림 (-1 = 스프라이트·새 그림)

        static string KeyLayers(bool act) { return act ? "activePaintLayers" : "idlePaintLayers"; }

        /// <summary>그림으로 새 키를 만들고 바로 매핑할 키를 받아요. (cx, cy) = 가운데.</summary>
        void MakeKey(string idle, string active, float cx, float cy, float w, float h, float rotation, Dictionary<string, object> layers, object z)
        {
            var keys = EnsureArr("keys");
            var pos = EnsureArr("keyPositions");
            while (keys.Count < pos.Count) keys.Add("");
            while (pos.Count < keys.Count) pos.Add(NewKeyPos(0, 0));
            float maxZ = 0;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            var k = NewKeyPos((float)Round(cx - w / 2), (float)Round(cy - h / 2));
            k["width"] = Round(w); k["height"] = Round(h);
            if (rotation != 0) k["rotation"] = (double)rotation;
            k["zIndex"] = z ?? (double)(maxZ + 1);
            k["inactiveImage"] = idle; k["imageFit"] = "fill"; k["imageMode"] = "replace";
            k["borderRadius"] = 0.0; // 그림 모서리가 안 깎이게
            if (!string.IsNullOrEmpty(active)) k["activeImage"] = active;
            if (layers != null) k[KeyLayers(false)] = layers;
            keys.Add(""); pos.Add(k);
            selKind = -1;
            SelectSingle(0, pos.Count - 1);
            propTab = 0; panelOpen = true; panelScroll = 0; layerPage = false; activeState = false;
            Changed(false);
            StartCapture();
            Toast("그림으로 키를 만들었어요. 매핑할 키를 누르세요 (Esc로 건너뛰기)");
        }

        /// <summary>캔버스의 그림·이미지·텍스트를 키로 바꿔요 (자리·크기·회전 그대로).</summary>
        void SpriteToKey(Dictionary<string, object> el)
        {
            var list = ElemList(2);
            if (el == null || list == null || !list.Contains(el)) return;
            if (textDirty.Remove(el)) Rebake(el);
            string idle = J.Str(el, "baseImage"), active = null;
            if (string.IsNullOrEmpty(idle)) { Toast("넣은 이미지가 없어요"); return; }
            // 포즈에 다른 이미지가 있으면 그걸 눌린 모습으로
            var poses = Poses(el, false);
            if (poses != null) foreach (var p in poses) if (active == null && !string.IsNullOrEmpty(J.Str(p, "imageOverride"))) active = J.Str(p, "imageOverride");
            var pl = J.Obj(el, "paintLayers");
            if (pl != null && J.Str(pl, "source") != idle) pl = null;

            float w = J.Num(el, "width", 100), h = J.Num(el, "height", 100);
            float cx = J.Num(el, "dx", 0) + w / 2, cy = J.Num(el, "dy", 0) + h / 2;
            // 라운딩·색 보정·반전·외곽선·그림자는 키에 없는 설정이라 그림에 구워 넣어요
            var adj = ImageAdjust.Parse(el);
            if (adj.Bakes || adj.Around || adj.Alpha < 1)
            {
                float[] pad, pad2;
                string a = BakeAdjusted(idle, adj, w, h, out pad), b = active != null ? BakeAdjusted(active, adj, w, h, out pad2) : null;
                if (a != null)
                {
                    idle = a; pl = null; if (b != null) active = b;
                    // 그림자 쪽으로 더 커진 만큼 가운데를 옮겨서 그림은 제자리에
                    var mv = Rot(new Vector2((pad[2] - pad[0]) / 2, (pad[3] - pad[1]) / 2), J.Num(el, "rotation", 0));
                    cx += mv.x; cy += mv.y; w += pad[0] + pad[2]; h += pad[1] + pad[3];
                }
                else Toast("움직이는 이미지는 색 보정·외곽선·그림자 없이 옮겨져요");
            }
            list.Remove(el);
            MakeKey(idle, active, cx, cy, w, h, J.Num(el, "rotation", 0), pl, J.Raw(el, "zIndex"));
        }

        string BakeAdjusted(string rf, ImageAdjust adj, float w, float h, out float[] pad)
        {
            pad = new float[4];
            try
            {
                var res = ov.CurrentPreset.ResolveImage(rf);
                var im = res != null ? ReadImage(res.Data) : null;
                if (im == null || im.Animated) return null;
                float k = Mathf.Min(Mathf.Max(2f, Mathf.Max(im.W / w, im.H / h)), 2000f / (Mathf.Max(w, h) + (adj.Around ? Mathf.Max(adj.Pads(1, 1)) * 2 : 0)));
                var c = im.Resample(Mathf.Max(1, Mathf.RoundToInt(w * k)), Mathf.Max(1, Mathf.RoundToInt(h * k)));
                float kx = c.W / w, ky = c.H / h;
                if (adj.Bakes) adj.Apply(c, adj.Radius * kx);
                if (adj.Around) { var pd = adj.Pads(kx, ky); pad = new[] { pd[0] / kx, pd[1] / ky, pd[2] / kx, pd[3] / ky }; c = adj.Surround(c, kx, ky); }
                var px = c.ToRgba32(false);
                if (adj.Alpha < 1) for (int i = 3; i < px.Length; i += 4) px[i] = (byte)(px[i] * adj.Alpha + 0.5f);
                return ov.AddImage(new PaintDoc(c.W, c.H, px).Encode(0, 0, c.W, c.H), "png", true);
            }
            catch (Exception e) { Main.Log("이미지를 굽지 못했어요: " + e.Message); return null; }
        }

        /// <summary>키의 기본/눌린 모습 그리기. 눌린 모습이 없으면 기본 모습에서 시작해요.</summary>
        void OpenKeyPaint(Dictionary<string, object> el, bool act)
        {
            if (el == null) return;
            CloseSub();
            string rf = J.Str(el, ImgRefKey(act)); bool from = act;
            if (string.IsNullOrEmpty(rf) && act) { rf = J.Str(el, ImgRefKey(false)); from = false; }
            if (string.IsNullOrEmpty(rf))
            {
                float bw = Mathf.Clamp(J.Num(el, "width", 60), 8, 1000), bh = Mathf.Clamp(J.Num(el, "height", 60), 8, 1000), k = Mathf.Clamp(400 / Mathf.Max(bw, bh), 1, 4); // 작은 키도 또렷하게
                StartPaint(OneLayer(Mathf.RoundToInt(bw * k), Mathf.RoundToInt(bh * k), null), el, -1, 1);
                ptool = PT.Pen;
            }
            else if (OpenLayers(J.Obj(el, KeyLayers(from)), rf, el, -1))
            {
                // 키 상자 = 캔버스가 되게, 키에 안 보이는 바깥은 잘라요
                var g = paintRegion;
                if (g[0] != 0 || g[1] != 0 || g[2] != paint.W || g[3] != paint.H) { int at = paint.Active; float nat = paintNat; StartPaint(CropStack(paint, g), el, -1, nat); paint.Active = at; }
            }
            else if (!OpenImage(rf, el, -1)) return;
            paintKey = act ? 1 : 0;
            if (act && !from) Toast("기본 모습에서 시작해요. 눌렸을 때 모습으로 고쳐 주세요");
        }

        static PaintStack CropStack(PaintStack s, int[] g)
        {
            int w = g[2] - g[0], h = g[3] - g[1];
            var o = new PaintStack(w, h);
            foreach (var l in s.Layers)
            {
                var px = new byte[w * h * 4];
                for (int y = 0; y < h; y++) Buffer.BlockCopy(l.Doc.Px, ((g[1] + y) * s.W + g[0]) * 4, px, y * w * 4, w * 4);
                var n = new PaintLayer { Doc = new PaintDoc(w, h, px), Name = l.Name, Visible = l.Visible, Opacity = l.Opacity };
                if (l.Shape != null) n.Shape = l.Shape.Box(l.Shape.X - g[0], l.Shape.Y - g[1], l.Shape.W, l.Shape.H);
                o.Load(n);
            }
            return o;
        }

        void SaveKeyPaint()
        {
            var el = paintEl; bool act = paintKey == 1;
            bool alive = false;
            foreach (int k in new[] { 0, 1 }) { var l = ElemList(k); if (l != null && l.Contains(el)) alive = true; }
            if (!alive) { ClosePaint(); Toast("고치던 키가 없어졌어요"); return; }
            bool first = string.IsNullOrEmpty(J.Str(el, "inactiveImage")) && string.IsNullOrEmpty(J.Str(el, "activeImage"));
            string rf = ov.AddImage(paint.Merged().Encode(0, 0, paint.W, paint.H), "png", true);
            var layers = SaveLayers(rf, 0, 0, paint.W, paint.H);
            el[ImgRefKey(act)] = rf;
            if (layers != null) el[KeyLayers(act)] = layers; else el.Remove(KeyLayers(act));
            if (first && J.Raw(el, "imageFit") == null) { el["imageFit"] = "fill"; el["borderRadius"] = 0.0; }
            ClosePaint();
            Changed(false);
            activeState = act;
            Toast(act ? "눌린 모습을 바꿨어요 (Ctrl+Z로 되돌리기)" : "키 그림을 바꿨어요 (Ctrl+Z로 되돌리기)");
        }
    }
}
