// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;
using Canvas = DMNoteKeyViewer.Core.Canvas;
using Gradient = DMNoteKeyViewer.Core.Gradient;

namespace DMNoteKeyViewer
{
    /// <summary>구운 그림 하나. 바이트는 작업 스레드에서 만들고, Texture2D는 메인 스레드에서 올려요.</summary>
    public sealed class TexHandle
    {
        public int W, H;
        public byte[] Bytes;      // RGBA32, 첫 줄 = 아래
        public bool Repeat, Mips; // 이어 붙이기 / 작게 줄여 그리기 (Canvas와 같아요)
        public byte[][] Small;    // 단계별로 절반씩 줄인 것 (Canvas.Fine)
        public Texture2D Tex;
    }

    /// <summary>
    /// 작업 스레드에서 Scene을 만들 때 쓰는 IGfx. Upload는 바이트만 만들고,
    /// 이미지는 작업 스레드에서 풀어요 (PNG·GIF·WebP는 C# 디코더, JPG는 메인 스레드가 비동기로 풀어 둔 픽셀).
    /// </summary>
    public sealed class UnityGfx : IGfx
    {
        readonly Dictionary<byte[], Img> decoded = new Dictionary<byte[], Img>(new RefEq());

        sealed class RefEq : IEqualityComparer<byte[]>
        {
            public bool Equals(byte[] a, byte[] b) { return ReferenceEquals(a, b); }
            public int GetHashCode(byte[] a) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a); }
        }
        // 모든 프리셋이 같이 써요 (불러오기를 취소해도 캐시에 남은 그림이 올라가게)
        static readonly List<TexHandle> pending = new List<TexHandle>();
        static readonly object pendGate = new object();
        readonly object gate = new object();

        public object Upload(Canvas c)
        {
            var h = new TexHandle { W = c.W, H = c.H, Bytes = c.ToRgba32(true), Repeat = c.Repeat, Mips = c.Mips };
            if (c.Mips) h.Small = Img.Halves(h.Bytes, h.W, h.H, 16);
            if (c.Fine && !c.Mips && Math.Max(c.W, c.H) >= 32)
            {
                var l = new List<byte[]>(); var q = c; int w = c.W, hh = c.H;
                while (l.Count < 5 && Math.Max(w, hh) >= 16) { w = Math.Max(1, w / 2); hh = Math.Max(1, hh / 2); var q1 = q.Half(w, hh); if (!ReferenceEquals(q, c)) q.Release(); q = q1; l.Add(q.ToRgba32(true)); }
                if (!ReferenceEquals(q, c)) q.Release();
                h.Small = l.ToArray();
            }
            lock (pendGate) pending.Add(h);
            return h;
        }

        public void Free(object tex)
        {
            var h = tex as TexHandle;
            if (h == null) return;
            if (h.Tex != null) UnityEngine.Object.Destroy(h.Tex);
            h.Tex = null;
            h.Bytes = null; h.Small = null;
        }

        public Img Decode(byte[] data, string ext)
        {
            Img img;
            bool found;
            lock (gate) { found = decoded.TryGetValue(data, out img); if (found) usedAt[data] = epoch; }
            if (found || data == null) return img;
            // PNG·GIF·WebP: 순수 C# 디코더 (작업 스레드에서 돌아서 게임이 안 멈춰요)
            if (Png.Is(data)) { try { img = Png.Decode(data); } catch (Exception) { img = null; } }
            else
            {
                img = AnimCodec.Decode(data);
                if (img == null)
                {
                    // JPG: 메인 스레드가 비동기로 풀어 둔 픽셀을 여기서 바꿔요
                    RawPx raw;
                    lock (gate) { if (rawPx.TryGetValue(data, out raw)) rawPx.Remove(data); }
                    if (raw != null) img = FromColor32(raw.Px, raw.W, raw.H);
                }
            }
            if (img != null) lock (gate) { decoded[data] = img; usedAt[data] = epoch; }
            return img;
        }

        // 푼 이미지는 메모리를 많이 써서, 다른 키뷰어로 두 번 넘어가는 동안 안 쓴 것은 놓아줘요 (필요하면 다시 풀어요)
        int epoch;
        readonly Dictionary<byte[], int> usedAt = new Dictionary<byte[], int>(new RefEq());

        /// <summary>편집 중이 아니면: 텍스처를 다 만든 뒤 풀어 둔 원본은 놓아줘요 (GIF·움직이는 WebP는 특히 커요).</summary>
        public void DropDecoded()
        {
            Pool.Clear();
            lock (gate)
            {
                var drop = new List<byte[]>();
                foreach (var k in decoded.Keys) if (Png.Is(k) || IsGifOrWebp(k)) drop.Add(k);
                foreach (var d in drop) { decoded.Remove(d); usedAt.Remove(d); }
            }
        }

        /// <summary>다른 탭으로 넘어갈 때.</summary>
        public void NextEpoch()
        {
            lock (gate)
            {
                epoch++;
                var drop = new List<byte[]>();
                foreach (var kv in usedAt)
                    if (kv.Value < epoch - 1 && (Png.Is(kv.Key) || IsGifOrWebp(kv.Key))) drop.Add(kv.Key); // JPG는 메인 스레드가 풀어야 해서 남겨요
                foreach (var d in drop) { decoded.Remove(d); usedAt.Remove(d); }
            }
        }

        sealed class RawPx { public Color32[] Px; public int W, H; }
        readonly Dictionary<byte[], RawPx> rawPx = new Dictionary<byte[], RawPx>(new RefEq());

        static bool IsGifOrWebp(byte[] d)
        {
            return d.Length > 12 && ((d[0] == 'G' && d[1] == 'I' && d[2] == 'F') || (d[0] == 'R' && d[1] == 'I' && d[8] == 'W' && d[9] == 'E'));
        }

        /// <summary>메인 스레드에서 직접 풀어야 하는 이미지인지 (JPG 등, 아직 안 풀었으면).</summary>
        public bool NeedsMainThread(byte[] data)
        {
            if (data == null || Png.Is(data) || IsGifOrWebp(data)) return false;
            lock (gate) return !decoded.ContainsKey(data) && !rawPx.ContainsKey(data);
        }

        /// <summary>메인 스레드: Unity가 푼 픽셀을 넘겨 둬요 (바꾸기는 작업 스레드에서).</summary>
        public void AddRaw(byte[] data, Color32[] px, int w, int h)
        {
            lock (gate) rawPx[data] = new RawPx { Px = px, W = w, H = h };
        }

        static Img FromColor32(Color32[] px, int w, int h)
        {
            var img = new Img { W = w, H = h, Rgba = new byte[w * h * 4] };
            for (int y = 0; y < h; y++)
            {
                int src = (h - 1 - y) * w; // Unity는 아래 줄부터
                int dst = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    Color32 c = px[src + x];
                    img.Rgba[dst++] = c.r; img.Rgba[dst++] = c.g; img.Rgba[dst++] = c.b; img.Rgba[dst++] = c.a;
                }
            }
            return img;
        }

        /// <summary>메인 스레드: JPG 하나를 바로 풀어요 (편집에서 새로 넣은 이미지 등, 한 번만).</summary>
        public void DecodeOnMainThread(EmbeddedResource res)
        {
            if (res == null || res.Data == null || !NeedsMainThread(res.Data)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tex, res.Data, false)) return;
                AddRaw(res.Data, tex.GetPixels32(), tex.width, tex.height);
            }
            finally
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>메인 스레드: 쌓인 바이트를 텍스처로 (최대 maxCount개, budgetMs 안에서). 남은 개수를 돌려줘요.</summary>
        public int Flush(int maxCount, double budgetMs = 4)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int done = 0; done < maxCount; done++)
            {
                if (done > 0 && sw.Elapsed.TotalMilliseconds > budgetMs) break; // 한 프레임에 너무 오래 잡지 않게
                TexHandle h;
                lock (pendGate)
                {
                    if (pending.Count == 0) break;
                    h = pending[pending.Count - 1]; // (순서는 상관없어요: 끝에서 꺼내면 안 밀려요)
                    pending.RemoveAt(pending.Count - 1);
                }
                if (h.Bytes == null) continue;
                bool fine = h.Small != null;
                var tex = fine ? new Texture2D(h.W, h.H, TextureFormat.RGBA32, h.Small.Length + 1, false) : new Texture2D(h.W, h.H, TextureFormat.RGBA32, h.Mips);
                tex.wrapMode = h.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                tex.filterMode = h.Mips || fine ? FilterMode.Trilinear : FilterMode.Bilinear;
                if (fine)
                {
                    if (h.Mips) tex.anisoLevel = 8; // 한쪽으로만 납작해져도 덜 흐리게
                    else tex.mipMapBias = -0.5f; // 단계 사이에서 덜 흐리게 (한 단계 큰 것 쪽으로)
                    tex.SetPixelData(h.Bytes, 0);
                    for (int m = 0; m < h.Small.Length; m++) tex.SetPixelData(h.Small[m], m + 1);
                    h.Small = null;
                }
                else tex.LoadRawTextureData(h.Bytes);
                tex.Apply(false, true);
                h.Tex = tex;
                h.Bytes = null;
            }
            lock (pendGate) return pending.Count;
        }

        public int PendingCount { get { lock (pendGate) return pending.Count; } }
    }
}
