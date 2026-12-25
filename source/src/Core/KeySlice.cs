// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Threading;

namespace DMNoteKeyViewer.Core
{
    /// <summary>캔버스에 깔아 둔 이미지에서 키 자리만 잘라 내요 (돌아간 키도).</summary>
    public sealed class KeySlice
    {
        readonly Img img; readonly float x, y, w, h, s;

        /// <summary>(x, y, w, h) = 이미지가 놓인 자리 (캔버스 좌표). 캔버스 1px을 s px로 뽑아요.</summary>
        public KeySlice(Img src, float x, float y, float w, float h)
        {
            this.x = x; this.y = y; this.w = w; this.h = h;
            s = Math.Max(2, Math.Min(3, Math.Max(src.W / w, src.H / h)));
            // 뽑을 크기보다 촘촘하면 미리 줄여 둬요 (자글거리지 않게)
            int tw = Math.Max(1, Math.Min(src.W, (int)Math.Round(w * s))), th = Math.Max(1, Math.Min(src.H, (int)Math.Round(h * s)));
            img = tw == src.W && th == src.H ? src : new Img { W = tw, H = th, Rgba = src.Resample(tw, th).ToRgba32(false) };
        }

        /// <summary>가운데가 (cx, cy)이고 rot도 돌아간 kw×kh 칸. 겹치는 그림이 없으면 null.</summary>
        public byte[] Cut(float cx, float cy, float kw, float kh, float rot, out int ow, out int oh)
        {
            int W = ow = Math.Max(1, Math.Min(2048, (int)Math.Round(kw * s))), H = oh = Math.Max(1, Math.Min(2048, (int)Math.Round(kh * s)));
            double a = rot * Math.PI / 180; float c = (float)Math.Cos(a), n = (float)Math.Sin(a);
            var cv = new Canvas(W, H); int any = 0;
            Work.Rows(H, W * 6, (r0, r1) =>
            {
                bool ink = false;
                for (int j = r0; j < r1; j++)
                    for (int i = 0; i < W; i++)
                    {
                        float lx = ((i + 0.5f) / W - 0.5f) * kw, ly = ((j + 0.5f) / H - 0.5f) * kh;
                        float px = cx + lx * c - ly * n - x, py = cy + lx * n + ly * c - y;
                        // 이미지 끝이 키 안에 있으면 가장자리를 매끈하게
                        float cov = Math.Min(1, Math.Min(px, w - px) * s + 0.5f) * Math.Min(1, Math.Min(py, h - py) * s + 0.5f);
                        if (px * s <= -0.5f || py * s <= -0.5f || (w - px) * s <= -0.5f || (h - py) * s <= -0.5f || cov <= 0) continue;
                        var p = img.Sample(px / w, py / h).Scale(cov);
                        if (p.A < 0.002f) continue;
                        cv.Set(i, j, p); ink = true;
                    }
                if (ink) Interlocked.Exchange(ref any, 1);
            });
            return any == 0 ? null : cv.ToRgba32(false);
        }
    }
}
