// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 그림판 캔버스를 화면에: 256px 조각 여러 장으로 나눠서, 그린 자리의 조각만 다시 올려요.
    /// (한 장으로 올리면 점 하나만 찍어도 그림 전체를 그래픽카드로 보내야 해서 큰 그림일수록 버벅여요)
    /// </summary>
    sealed class PaintTiles
    {
        const int S = 256;
        readonly int w, h, cols, rows;
        readonly Texture2D[] tex;
        byte[] buf;
        FilterMode filter = FilterMode.Bilinear;

        public PaintTiles(int w, int h)
        {
            this.w = w; this.h = h;
            cols = (w + S - 1) / S; rows = (h + S - 1) / S;
            tex = new Texture2D[cols * rows];
        }

        public void Destroy() { for (int i = 0; i < tex.Length; i++) { if (tex[i] != null) UnityEngine.Object.Destroy(tex[i]); tex[i] = null; } }

        /// <summary>바뀐 네모(x1·y1은 바깥)가 닿는 조각만 새로. flat: 첫 줄이 위인 RGBA.</summary>
        public void Update(byte[] flat, int x0, int y0, int x1, int y1)
        {
            // 조각 둘레에 이웃 픽셀 한 줄을 더 담아서 (확대할 때 이음매가 안 보이게) 옆 조각까지 봐요
            int c0 = Math.Max(0, (x0 - 1) / S), c1 = Math.Min(cols - 1, x1 / S), r0 = Math.Max(0, (y0 - 1) / S), r1 = Math.Min(rows - 1, y1 / S);
            for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++) One(flat, c, r);
        }

        void One(byte[] flat, int c, int r)
        {
            int ox = c * S, oy = r * S, tw = Math.Min(S, w - ox), th = Math.Min(S, h - oy), bw = tw + 2, bh = th + 2, need = bw * bh * 4;
            if (buf == null || buf.Length != need) buf = new byte[need];
            for (int y = 0; y < bh; y++)
            {
                int sy = Math.Max(0, Math.Min(h - 1, oy + y - 1)) * w, d = y * bw * 4;
                Buffer.BlockCopy(flat, (sy + ox) * 4, buf, d + 4, tw * 4);
                Buffer.BlockCopy(flat, (sy + Math.Max(0, ox - 1)) * 4, buf, d, 4);
                Buffer.BlockCopy(flat, (sy + Math.Min(w - 1, ox + tw)) * 4, buf, d + (bw - 1) * 4, 4);
            }
            int k = r * cols + c;
            var t = tex[k];
            if (t == null) tex[k] = t = new Texture2D(bw, bh, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = filter };
            t.LoadRawTextureData(buf);
            t.Apply(false);
        }

        /// <summary>그림 전체가 full 자리에 오게, view 안쪽만 그려요.</summary>
        public void Draw(Rect full, Rect view, bool sharp)
        {
            var f = sharp ? FilterMode.Point : FilterMode.Bilinear;
            if (f != filter) { filter = f; foreach (var t in tex) if (t != null) t.filterMode = f; }
            bool gl = GlBatch.Begin();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var t = tex[r * cols + c];
                    if (t == null) continue;
                    int ox = c * S, oy = r * S, tw = Math.Min(S, w - ox), th = Math.Min(S, h - oy);
                    // 이웃 조각과 똑같은 계산이라 틈이 안 생겨요
                    float xa = full.x + full.width * ox / w, xb = full.x + full.width * (ox + tw) / w, ya = full.y + full.height * oy / h, yb = full.y + full.height * (oy + th) / h;
                    float x0 = Mathf.Max(xa, view.x), x1 = Mathf.Min(xb, view.xMax), y0 = Mathf.Max(ya, view.y), y1 = Mathf.Min(yb, view.yMax);
                    if (x1 <= x0 || y1 <= y0) continue;
                    float ku = tw / (xb - xa) / (tw + 2), kv = th / (yb - ya) / (th + 2);
                    float u0 = 1f / (tw + 2) + (x0 - xa) * ku, u1 = 1f / (tw + 2) + (x1 - xa) * ku, v0 = 1f / (th + 2) + (y0 - ya) * kv, v1 = 1f / (th + 2) + (y1 - ya) * kv; // 위쪽 줄부터 담겨 있어서 세로는 그대로
                    if (gl) GlBatch.Quad(t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), Color.white, Color.white, Color.white, Color.white);
                    else GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x0, y0, x1, y1), t, new Rect(u0, v1, u1 - u0, v0 - v1));
                }
            if (gl) GlBatch.End();
        }
    }
}
