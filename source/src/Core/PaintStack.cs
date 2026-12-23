// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    public sealed class PaintLayer
    {
        public PaintDoc Doc;
        public string Name;
        public bool Visible = true;
        public float Opacity = 1;
        public PaintShape Shape; // 도형 레이어면 그 값 (Px는 이걸 그린 것)
        // 프리셋에 이미 저장된 그림이면 그 참조 (안 바뀌었으면 다시 안 만들어요)
        public string SavedRef; public int SavedVersion;
    }

    /// <summary>그림판 레이어 묶음. Layers[0]이 맨 아래. 되돌리기는 모든 레이어를 합쳐 순서대로.</summary>
    public sealed class PaintStack
    {
        public readonly int W, H;
        public readonly List<PaintLayer> Layers = new List<PaintLayer>();
        int active;
        public int Active { get { return active; } set { if (!Busy) active = Math.Max(0, Math.Min(Layers.Count - 1, value)); } }
        public PaintLayer Cur { get { return Layers[active]; } }
        public bool Busy { get { return Layers.Count > 0 && (Cur.Doc.InStroke || Cur.Doc.Moving || moveFrom != null); } }
        public bool Dirty { get; private set; }

        /// <summary>보이는 레이어를 다 합친 그림 (Compose 뒤).</summary>
        public readonly byte[] Flat;
        bool all = true;

        public PaintStack(int w, int h) { W = w; H = h; Flat = new byte[w * h * 4]; }

        /// <summary>메모리를 너무 먹지 않게: 큰 이미지일수록 적게.</summary>
        public int MaxLayers { get { return Math.Max(4, Math.Min(20, (int)(40000000L / Math.Max(1, (long)W * H)))); } }

        // ── 되돌리기 ──
        sealed class Step { public Func<bool> Undo, Redo; public object Tag; }
        readonly List<Step> undo = new List<Step>(), redo = new List<Step>();
        public bool CanUndo { get { return undo.Count > 0 && !Busy; } }
        public bool CanRedo { get { return redo.Count > 0 && !Busy; } }

        void Push(Func<bool> un, Func<bool> re, object tag = null)
        {
            undo.Add(new Step { Undo = un, Redo = re, Tag = tag });
            if (undo.Count > 300) undo.RemoveAt(0);
            redo.Clear();
            Dirty = true;
        }

        void Do(Action act, Action back, object tag = null)
        {
            act(); all = true;
            Push(() => { back(); all = true; return true; }, () => { act(); all = true; return true; }, tag);
        }

        public void Undo() { Run(undo, redo, true); }
        public void Redo() { Run(redo, undo, false); }

        void Run(List<Step> from, List<Step> to, bool un)
        {
            if (Busy) return;
            while (from.Count > 0)
            {
                var s = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
                if (!(un ? s.Undo() : s.Redo())) continue; // 메모리 제한으로 버려진 단계
                to.Add(s);
                active = Math.Max(0, Math.Min(Layers.Count - 1, active));
                return;
            }
        }

        /// <summary>픽셀을 바꾸는 작업: 실제로 바뀐 레이어만 한 단계로 묶어요. 도형 레이어는 보통 그림이 돼요.</summary>
        void Pixels(List<PaintLayer> ls, Action<PaintDoc> act)
        {
            var hit = new List<PaintLayer>(); var was = new List<PaintShape>();
            foreach (var l in ls)
            {
                int n = l.Doc.Pushes; act(l.Doc);
                if (l.Doc.Pushes != n) { hit.Add(l); was.Add(l.Shape); l.Shape = null; }
            }
            if (hit.Count == 0) return;
            Push(() => Step2(hit, was, true), () => Step2(hit, was, false));
        }

        bool Step2(List<PaintLayer> ls, List<PaintShape> was, bool un)
        {
            bool any = false;
            for (int i = 0; i < ls.Count; i++)
            {
                var l = ls[i];
                if (un ? !l.Doc.CanUndo : !l.Doc.CanRedo) continue;
                if (un) l.Doc.Undo(); else l.Doc.Redo();
                l.Shape = un ? was[i] : null;
                any = true;
            }
            if (any) active = Math.Max(0, Layers.IndexOf(ls[ls.Count - 1]));
            return any;
        }

        // ── 도형 레이어 ── 색·크기·라운딩을 나중에도 고칠 수 있게 값으로 들고 있어요
        sealed class ShapeStep { public PaintLayer L; public string Key; public PaintShape A, B; }

        static void Set(PaintLayer l, PaintShape s) { l.Doc.Render(l.Shape, s); l.Shape = s; }

        bool ShapeTo(PaintLayer l, PaintShape from, PaintShape to)
        {
            if (!ReferenceEquals(l.Shape, from)) return false; // 그 사이 그림이 된 뒤 되돌리기 기록이 사라진 경우
            Set(l, to);
            active = Math.Max(0, Layers.IndexOf(l));
            return true;
        }

        public bool AddShape(PaintShape s, string name)
        {
            if (Busy || Layers.Count >= MaxLayers) return false;
            var l = new PaintLayer { Doc = new PaintDoc(W, H, null), Name = name };
            Set(l, s);
            Insert(l, active + 1);
            return true;
        }

        /// <summary>끄는 동안 바로 보이게 (되돌리기에는 CommitShape 때 한 번).</summary>
        public void LiveShape(PaintShape s) { if (Cur.Shape != null) Set(Cur, s); }

        public void CommitShape(PaintShape from, string key = null)
        {
            if (Cur.Shape == null || ReferenceEquals(Cur.Shape, from)) return;
            var t = new ShapeStep { L = Cur, Key = key, A = from, B = Cur.Shape };
            Push(() => ShapeTo(t.L, t.B, t.A), () => ShapeTo(t.L, t.A, t.B), t);
        }

        /// <summary>슬라이더·색 바꾸기. 한 번 끄는 동안은 (Seal 전까지) 한 단계로 묶어요.</summary>
        public void EditShape(PaintShape s, string key)
        {
            if (Busy || Cur.Shape == null) return;
            var t = undo.Count > 0 && redo.Count == 0 ? undo[undo.Count - 1].Tag as ShapeStep : null;
            if (t != null && t.L == Cur && t.Key == key && ReferenceEquals(t.B, Cur.Shape)) { Set(Cur, s); t.B = s; return; }
            var from = Cur.Shape;
            Set(Cur, s);
            CommitShape(from, key);
        }

        /// <summary>마우스를 뗐을 때: 다음에 바꾸는 건 새 단계로.</summary>
        public void Seal() { if (undo.Count > 0) undo[undo.Count - 1].Tag = null; }

        List<PaintLayer> One() { return new List<PaintLayer> { Cur }; }

        // ── 그리기 ──
        public void Begin(PaintTool t, float size, float hard, float op, RGBA c, float power = 0) { if (!Busy) Cur.Doc.Begin(t, size, hard, op, c, power); }
        public void Line(float x0, float y0, float x1, float y1) { Cur.Doc.Line(x0, y0, x1, y1); }
        public void End() { if (Cur.Doc.InStroke) Pixels(One(), d => d.End()); }
        public void Cut(List<float> pts, bool keep, bool everyLayer) { if (!Busy) Pixels(everyLayer ? new List<PaintLayer>(Layers) : One(), d => d.Cut(pts, keep)); }
        PaintShape moveFrom;
        public void MoveTo(int dx, int dy)
        {
            if (Cur.Doc.InStroke) return;
            if (Cur.Shape == null) { Cur.Doc.MoveTo(dx, dy); return; }
            if (moveFrom == null) moveFrom = Cur.Shape;
            Set(Cur, moveFrom.Box(moveFrom.X + dx, moveFrom.Y + dy, moveFrom.W, moveFrom.H)); // 도형은 밖으로 나가도 안 잘려요
        }
        public void EndMove(bool keep)
        {
            if (moveFrom != null)
            {
                var from = moveFrom; moveFrom = null;
                if (keep) CommitShape(from); else Set(Cur, from);
                return;
            }
            if (Cur.Doc.Moving) Pixels(One(), d => d.EndMove(keep));
        }

        // ── 레이어 ──
        /// <summary>처음 열 때 넣기 (되돌리기에 안 남아요).</summary>
        public void Load(PaintLayer l) { Layers.Add(l); active = Layers.Count - 1; all = true; }

        /// <summary>안 쓰는 번호로 이름 짓기.</summary>
        public string NextName(Func<int, string> name)
        {
            for (int n = 1; ; n++) { string s = name(n); if (!Layers.Exists(l => l.Name == s)) return s; }
        }

        void Insert(PaintLayer l, int at)
        {
            int old = active;
            Do(() => { Layers.Insert(at, l); active = at; }, () => { Layers.Remove(l); active = old; });
        }

        public bool Add(string name)
        {
            if (Busy || Layers.Count >= MaxLayers) return false;
            Insert(new PaintLayer { Doc = new PaintDoc(W, H, null), Name = name }, active + 1);
            return true;
        }

        public bool Duplicate(string name)
        {
            if (Busy || Layers.Count >= MaxLayers) return false;
            Insert(new PaintLayer { Doc = new PaintDoc(W, H, Cur.Doc.Px), Name = name, Visible = Cur.Visible, Opacity = Cur.Opacity, Shape = Cur.Shape }, active + 1);
            return true;
        }

        public void Remove()
        {
            if (Busy || Layers.Count < 2) return;
            int at = active; var l = Cur;
            Do(() => { Layers.RemoveAt(at); active = Math.Max(0, at - 1); }, () => { Layers.Insert(at, l); active = at; });
        }

        public void Move(int from, int to)
        {
            if (Busy || from < 0 || to < 0 || from >= Layers.Count || to >= Layers.Count || from == to) return;
            Do(() => Shift(from, to), () => Shift(to, from));
        }

        void Shift(int a, int b) { var l = Layers[a]; Layers.RemoveAt(a); Layers.Insert(b, l); active = b; }

        public void SetVisible(int i, bool on)
        {
            if (Busy) return;
            var l = Layers[i];
            Do(() => l.Visible = on, () => l.Visible = !on);
        }

        /// <summary>끄는 동안 값이 계속 바뀌어도 되돌리기는 한 번.</summary>
        public void SetOpacity(float v)
        {
            if (Busy || Cur.Opacity == v) return;
            var l = Cur;
            var last = undo.Count > 0 && redo.Count == 0 ? undo[undo.Count - 1] : null;
            if (last != null && ReferenceEquals(last.Tag, l)) { l.Opacity = v; all = true; last.Redo = () => { l.Opacity = v; all = true; return true; }; return; }
            float old = l.Opacity;
            Do(() => l.Opacity = v, () => l.Opacity = old, l);
        }

        /// <summary>고른 레이어를 바로 아래와 합쳐요 (아래 레이어의 불투명도도 그림에 입혀요).</summary>
        public bool MergeDown()
        {
            if (Busy || active == 0) return false;
            var top = Cur; var low = Layers[active - 1]; int at = active;
            var px = new byte[W * H * 4];
            for (int i = 0; i < px.Length; i += 4)
            {
                if (low.Visible) Mix(px, i, low.Doc.Px, i, low.Opacity);
                if (top.Visible) Mix(px, i, top.Doc.Px, i, top.Opacity);
            }
            var m = new PaintLayer { Doc = new PaintDoc(W, H, px), Name = low.Name };
            Do(() => { Layers.RemoveRange(at - 1, 2); Layers.Insert(at - 1, m); active = at - 1; },
               () => { Layers.RemoveAt(at - 1); Layers.Insert(at - 1, low); Layers.Insert(at, top); active = at; });
            return true;
        }

        // ── 합치기 ──
        /// <summary>straight 색 겹치기: d 위에 s × op.</summary>
        public static void Mix(byte[] d, int i, byte[] s, int j, float op)
        {
            int sa = s[j + 3];
            if (sa == 0 || op <= 0) return;
            if (sa == 255 && op >= 1 || d[i + 3] == 0)
            {
                d[i] = s[j]; d[i + 1] = s[j + 1]; d[i + 2] = s[j + 2];
                d[i + 3] = op >= 1 ? (byte)sa : (byte)(sa * op + 0.5f);
                return;
            }
            float a = sa / 255f * op, b = d[i + 3] / 255f * (1 - a), o = a + b;
            if (o <= 0) return;
            float ka = a / o, kb = b / o;
            d[i] = (byte)(s[j] * ka + d[i] * kb + 0.5f);
            d[i + 1] = (byte)(s[j + 1] * ka + d[i + 1] * kb + 0.5f);
            d[i + 2] = (byte)(s[j + 2] * ka + d[i + 2] * kb + 0.5f);
            d[i + 3] = (byte)(Math.Min(1, o) * 255f + 0.5f);
        }

        /// <summary>바뀐 곳만 다시 합쳐요. 바뀐 게 있으면 true.</summary>
        public bool Compose()
        {
            int x0 = W, y0 = H, x1 = 0, y1 = 0;
            foreach (var l in Layers)
            {
                var d = l.Doc;
                if (!d.Marked) continue;
                if (l.Visible) { x0 = Math.Min(x0, d.DX0); y0 = Math.Min(y0, d.DY0); x1 = Math.Max(x1, d.DX1); y1 = Math.Max(y1, d.DY1); }
                d.ClearMark();
            }
            if (all) { x0 = y0 = 0; x1 = W; y1 = H; all = false; }
            if (x1 <= x0 || y1 <= y0) return false;
            for (int y = y0; y < y1; y++) Array.Clear(Flat, (y * W + x0) * 4, (x1 - x0) * 4);
            bool first = true;
            foreach (var l in Layers)
            {
                if (!l.Visible || l.Opacity <= 0) continue;
                var p = l.Doc.Px;
                for (int y = y0; y < y1; y++)
                {
                    int a = (y * W + x0) * 4, e = (y * W + x1) * 4;
                    if (first && l.Opacity >= 1) Buffer.BlockCopy(p, a, Flat, a, e - a);
                    else for (int i = a; i < e; i += 4) Mix(Flat, i, p, i, l.Opacity);
                }
                first = false;
            }
            return true;
        }

        /// <summary>합친 그림 (자르기·PNG 저장용).</summary>
        public PaintDoc Merged() { Compose(); return new PaintDoc(W, H, Flat); }
    }
}
