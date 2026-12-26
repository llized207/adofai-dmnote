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
        public bool KeepOriginal; public string OriginalRef; // 누끼를 딴 레이어: 원본도 같이 저장해서 나중에 이어서 고칠 수 있게
    }

    /// <summary>그림판 레이어 묶음. Layers[0]이 맨 아래. 되돌리기는 모든 레이어를 합쳐 순서대로.</summary>
    public sealed class PaintStack
    {
        public readonly int W, H;
        public readonly List<PaintLayer> Layers = new List<PaintLayer>();
        int active;
        public int Active { get { return active; } set { if (!Busy) active = Math.Max(0, Math.Min(Layers.Count - 1, value)); } }
        public PaintLayer Cur { get { return Layers[active]; } }
        public bool Busy { get { return Layers.Count > 0 && (stroke != null || Cur.Doc.InStroke || Cur.Doc.Moving || moveFrom != null || mv != null); } }
        public bool Dirty { get; private set; }

        /// <summary>보이는 레이어를 다 합친 그림 (Compose 뒤).</summary>
        public readonly byte[] Flat;
        bool all = true;

        public PaintStack(int w, int h) { W = w; H = h; Flat = new byte[w * h * 4]; }

        /// <summary>둘레에 빈 자리를 더한 새 묶음 (왼·위·오른·아래 px). 레이어·원본·도형은 그대로 옮겨요.</summary>
        public PaintStack Padded(int l, int t, int r, int b)
        {
            int w = W + l + r, h = H + t + b; var o = new PaintStack(w, h);
            Func<byte[], byte[]> pad = src =>
            {
                if (src == null) return null;
                var d = new byte[w * h * 4];
                for (int y = 0; y < H; y++) Buffer.BlockCopy(src, y * W * 4, d, ((y + t) * w + l) * 4, W * 4);
                return d;
            };
            foreach (var q in Layers)
            {
                var n = new PaintLayer { Doc = new PaintDoc(w, h, pad(q.Doc.Px), pad(q.Doc.Original)), Name = q.Name, Visible = q.Visible, Opacity = q.Opacity, KeepOriginal = q.KeepOriginal };
                if (q.Shape != null) n.Shape = q.Shape.Box(q.Shape.X + l, q.Shape.Y + t, q.Shape.W, q.Shape.H);
                o.Load(n);
            }
            o.Active = Active;
            return o;
        }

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
        sealed class ShapeStep { public PaintLayer[] L; public string Key; public PaintShape[] A, B; }

        static void Set(PaintLayer l, PaintShape s) { l.Doc.Render(l.Shape, s); l.Shape = s; }
        static void SetLive(PaintLayer l, PaintShape s) { l.Doc.RenderLive(l.Shape, s); l.Shape = s; }

        /// <summary>끄는 동안 옮겨 찍었던 레이어를 정확히 다시 그려요.</summary>
        public void Settle() { foreach (var l in Layers) l.Doc.Settle(l.Shape); }

        bool ShapeTo(PaintLayer[] ls, PaintShape[] from, PaintShape[] to)
        {
            for (int i = 0; i < ls.Length; i++) if (!ReferenceEquals(ls[i].Shape, from[i])) return false; // 그 사이 그림이 된 뒤 되돌리기 기록이 사라진 경우
            for (int i = 0; i < ls.Length; i++) Set(ls[i], to[i]);
            active = Math.Max(0, Layers.IndexOf(ls[0]));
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
        public void LiveShape(PaintShape s) { if (Cur.Shape != null) SetLive(Cur, s); }

        public void CommitShape(PaintShape from, string key = null)
        {
            if (Cur.Shape == null || ReferenceEquals(Cur.Shape, from)) { Cur.Doc.Settle(Cur.Shape); return; }
            CommitShapes(new[] { Cur }, new[] { from }, key);
        }

        /// <summary>여러 레이어를 같이 끌었을 때 (LiveShapes 뒤).</summary>
        public void CommitShapes(PaintLayer[] ls, PaintShape[] from, string key = null)
        {
            foreach (var l in ls) l.Doc.Settle(l.Shape);
            bool any = false;
            var to = new PaintShape[ls.Length];
            for (int i = 0; i < ls.Length; i++) { to[i] = ls[i].Shape; if (!ReferenceEquals(to[i], from[i])) any = true; }
            if (!any) return;
            var t = new ShapeStep { L = ls, Key = key, A = from, B = to };
            Push(() => ShapeTo(t.L, t.B, t.A), () => ShapeTo(t.L, t.A, t.B), t);
        }

        public void LiveShapes(PaintLayer[] ls, PaintShape[] to) { for (int i = 0; i < ls.Length; i++) if (ls[i].Shape != null) SetLive(ls[i], to[i]); }

        /// <summary>슬라이더·색 바꾸기. 한 번 끄는 동안은 (Seal 전까지) 한 단계로 묶어요.</summary>
        public void EditShape(PaintShape s, string key) { if (Cur.Shape != null) EditShapes(new[] { Cur }, _ => s, key); }

        public void EditShapes(PaintLayer[] ls, Func<PaintShape, PaintShape> fn, string key)
        {
            if (Busy || ls.Length == 0) return;
            foreach (var l in ls) if (l.Shape == null) return;
            var t = undo.Count > 0 && redo.Count == 0 ? undo[undo.Count - 1].Tag as ShapeStep : null;
            bool same = t != null && t.Key == key && t.L.Length == ls.Length;
            for (int i = 0; same && i < ls.Length; i++) same = t.L[i] == ls[i] && ReferenceEquals(t.B[i], ls[i].Shape);
            var from = new PaintShape[ls.Length];
            for (int i = 0; i < ls.Length; i++) { from[i] = ls[i].Shape; Set(ls[i], fn(from[i])); if (same) t.B[i] = ls[i].Shape; }
            if (!same) CommitShapes((PaintLayer[])ls.Clone(), from, key);
        }

        /// <summary>레이어 몇 개를 빼고 그 자리에 다른 레이어를 넣어요 (텍스트 분리·연결·여러 개 지우기). 한 단계.</summary>
        public bool Replace(List<PaintLayer> outs, List<PaintShape> ins, List<string> names, List<PaintLayer> made, float opacity = -1)
        {
            int n = Layers.Count - outs.Count + ins.Count;
            if (Busy || n < 1 || n > MaxLayers && n > Layers.Count) return false;
            var before = Layers.ToArray(); int was = active;
            var after = new List<PaintLayer>(before);
            int at = after.Count;
            foreach (var l in outs) at = Math.Min(at, after.IndexOf(l));
            var model = before[Math.Max(0, Math.Min(before.Length - 1, at))];
            foreach (var l in outs) after.Remove(l);
            at = Math.Max(0, Math.Min(after.Count, at));
            for (int i = 0; i < ins.Count; i++)
            {
                var l = new PaintLayer { Doc = new PaintDoc(W, H, null), Name = names[i], Visible = true, Opacity = opacity >= 0 ? opacity : outs.Count > 0 ? model.Opacity : 1 };
                Set(l, ins[i]);
                after.Insert(at + i, l);
                if (made != null) made.Add(l);
            }
            int now = Math.Max(0, Math.Min(after.Count - 1, ins.Count > 0 ? at + ins.Count - 1 : at - 1));
            var a2 = after.ToArray();
            Do(() => { Layers.Clear(); Layers.AddRange(a2); active = now; }, () => { Layers.Clear(); Layers.AddRange(before); active = was; });
            return true;
        }

        /// <summary>받는 중이던 글꼴이 왔으면 그 텍스트를 다시 그려요 (되돌리기에는 안 남아요).</summary>
        public void RefreshText()
        {
            foreach (var l in Layers) if (l.Shape != null && l.Shape.IsText && l.Shape.Ensure()) l.Doc.Redraw(l.Shape);
        }

        /// <summary>마우스를 뗐을 때: 다음에 바꾸는 건 새 단계로.</summary>
        public void Seal() { if (undo.Count > 0) undo[undo.Count - 1].Tag = null; }

        List<PaintLayer> One() { return new List<PaintLayer> { Cur }; }

        // ── 그리기 ──
        List<PaintLayer> stroke, waiting; // 이번 획이 닿은 레이어 / 아직 안 닿은 레이어 (모든 레이어에 칠할 때)
        Action<PaintDoc> startOn; float reach;
        /// <summary>방금 획의 결과: 0 바뀜, 1 칠한 곳에 그림이 없었음, 2 그림은 있는데 그대로 (한 가지 색). 도형·텍스트가 그림이 됐으면 Turned.</summary>
        public int LastStroke { get; private set; }
        public PaintShape Turned { get; private set; }

        /// <summary>every: 보이는 모든 레이어에 (획이 닿은 레이어만 골라서).</summary>
        public void Begin(PaintTool t, float size, float hard, float op, RGBA c, float power = 0, bool every = false, ScratchInk scratch = null)
        {
            if (Busy) return;
            startOn = d => d.Begin(t, size, hard, op, c, power, scratch);
            reach = size / 2 + 2 + (t == PaintTool.Blur ? power * 1.6f + 2 : t == PaintTool.Mosaic ? PaintDoc.MosaicBlock(power) : 0); // 옆에서 번져 들어오는 것까지
            stroke = new List<PaintLayer>(); waiting = null;
            if (every) waiting = Layers.FindAll(l => l.Visible && l.Opacity > 0);
            else { stroke.Add(Cur); startOn(Cur.Doc); }
        }

        public void Line(float x0, float y0, float x1, float y1)
        {
            if (stroke == null) return;
            if (waiting != null)
                for (int i = waiting.Count - 1; i >= 0; i--)
                {
                    var l = waiting[i];
                    if (!l.Doc.HasInk(Math.Min(x0, x1) - reach, Math.Min(y0, y1) - reach, Math.Max(x0, x1) + reach, Math.Max(y0, y1) + reach)) continue;
                    startOn(l.Doc); stroke.Add(l); waiting.RemoveAt(i);
                }
            foreach (var l in stroke) l.Doc.Line(x0, y0, x1, y1);
            if (waiting == null && !inked) inked = Cur.Doc.HasInk(Math.Min(x0, x1) - reach, Math.Min(y0, y1) - reach, Math.Max(x0, x1) + reach, Math.Max(y0, y1) + reach);
        }
        bool inked;

        public void End()
        {
            if (stroke == null) return;
            var ls = stroke; bool ink = waiting != null ? ls.Count > 0 : inked;
            stroke = waiting = null; startOn = null; inked = false;
            Turned = null;
            var had = new List<PaintShape>(); foreach (var l in ls) had.Add(l.Shape);
            int was = active, n = 0; foreach (var l in ls) n -= l.Doc.Pushes;
            Pixels(ls, d => d.End());
            foreach (var l in ls) n += l.Doc.Pushes;
            LastStroke = n > 0 ? 0 : ink ? 2 : 1;
            for (int i = 0; i < ls.Count; i++) if (had[i] != null && ls[i].Shape == null) Turned = had[i];
            active = was;
        }
        public void Cut(List<float> pts, bool keep, bool everyLayer) { if (!Busy) Pixels(everyLayer ? new List<PaintLayer>(Layers) : One(), d => d.Cut(pts, keep)); }
        /// <summary>고른 레이어의 그림을 통째로 바꿔요. 바뀐 게 있으면 true.</summary>
        public bool SetPixels(byte[] px) { if (Busy) return false; int n = undo.Count, v = Cur.Doc.Version; Pixels(One(), d => d.SetPixels(px)); return Cur.Doc.Version != v || undo.Count != n; }
        // ── 고른 곳 ── sel: 캔버스 칸마다 골랐는지
        /// <summary>고른 곳의 그림만 옮겨 보여요 (고른 레이어에서). EndMove로 끝내요.</summary>
        public void FloatTo(bool[] sel, int[] box, int dx, int dy) { if (!Cur.Doc.InStroke && moveFrom == null) Cur.Doc.FloatTo(sel, box, dx, dy); }
        /// <summary>고른 곳의 크기를 바꿔 보여요. EndMove로 끝내요.</summary>
        public void ScaleTo(bool[] sel, int[] box, PaintPiece piece, int[] to, bool crisp) { if (!Cur.Doc.InStroke && moveFrom == null) Cur.Doc.ScaleTo(sel, box, piece, to, crisp); }

        static byte[] Without(byte[] px, bool[] sel, out bool any)
        {
            var r = (byte[])px.Clone(); any = false;
            for (int i = 0; i < sel.Length; i++) if (sel[i] && r[i * 4 + 3] != 0) { any = true; Array.Clear(r, i * 4, 4); }
            return r;
        }

        /// <summary>고른 곳을 지워요. 지울 게 없으면 false.</summary>
        public bool EraseSel(bool[] sel)
        {
            if (Busy) return false;
            bool any; var px = Without(Cur.Doc.Px, sel, out any);
            return any && SetPixels(px);
        }

        /// <summary>고른 곳의 그림을 다른 레이어로 (같은 자리에, 그 레이어 그림 위로). to가 -1이면 새 레이어를 바로 위에 만들어요. 되돌리기는 한 번.</summary>
        public bool SendSel(bool[] sel, int to, string name)
        {
            if (Busy || to == active || to >= Layers.Count) return false;
            var from = Cur; bool any; var left = Without(from.Doc.Px, sel, out any);
            if (!any) return false;
            int n = undo.Count; PaintLayer dst;
            if (to < 0) { if (!Add(name)) return false; dst = Cur; } else dst = Layers[to];
            var put = (byte[])dst.Doc.Px.Clone(); var src = from.Doc.Px;
            for (int i = 0; i < sel.Length; i++) if (sel[i]) Mix(put, i * 4, src, i * 4, 1);
            Pixels(new List<PaintLayer> { from, dst }, d => d.SetPixels(d == from.Doc ? left : put));
            active = Layers.IndexOf(dst);
            if (undo.Count == n + 2)
            {
                var b = undo[n + 1]; var a = undo[n]; undo.RemoveRange(n, 2);
                Push(() => { b.Undo(); a.Undo(); active = Math.Max(0, Layers.IndexOf(from)); return true; }, () => { a.Redo(); b.Redo(); return true; });
            }
            return true;
        }

        public int UndoCount { get { return undo.Count; } }
        PaintShape moveFrom;
        PaintLayer[] mv; PaintShape[] mvFrom; // 여러 레이어를 같이 옮기는 중

        /// <summary>여러 레이어를 같이 옮겨 보여요 (지금 레이어가 들어 있어야 해요). EndMove로 끝내요. 되돌리기는 한 번.</summary>
        public void MoveTo(int dx, int dy, List<PaintLayer> ls)
        {
            if (mv == null)
            {
                if (ls == null || ls.Count < 2 || !ls.Contains(Cur)) { MoveTo(dx, dy); return; }
                if (Busy) return;
                // 되돌렸을 때 지금 레이어가 그대로 골라져 있게: 그림은 맨 뒤, 도형은 맨 앞이 지금 레이어
                var o = new List<PaintLayer>(ls); o.Remove(Cur);
                if (Cur.Shape != null) o.Insert(0, Cur); else o.Add(Cur);
                mv = o.ToArray(); mvFrom = Array.ConvertAll(mv, l => l.Shape);
            }
            for (int i = 0; i < mv.Length; i++)
                if (mvFrom[i] == null) mv[i].Doc.MoveTo(dx, dy);
                else SetLive(mv[i], mvFrom[i].Box(mvFrom[i].X + dx, mvFrom[i].Y + dy, mvFrom[i].W, mvFrom[i].H));
        }

        void EndMany(bool keep)
        {
            var ls = mv; var from = mvFrom; mv = null; mvFrom = null;
            var px = new List<PaintLayer>(); var sh = new List<PaintLayer>(); var was = new List<PaintShape>();
            for (int i = 0; i < ls.Length; i++) if (from[i] == null) px.Add(ls[i]); else { sh.Add(ls[i]); was.Add(from[i]); }
            var cur = Cur; Func<Step> last = () => undo.Count > 0 ? undo[undo.Count - 1] : null; var s0 = last();
            if (px.Count > 0) Pixels(px, d => d.EndMove(keep));
            var s1 = last();
            if (sh.Count > 0) { if (keep) CommitShapes(sh.ToArray(), was.ToArray()); else for (int i = 0; i < sh.Count; i++) Set(sh[i], was[i]); }
            active = Math.Max(0, Layers.IndexOf(cur));
            if (s1 != s0 && last() != s1) Join(cur); // 그림과 도형이 섞여 두 단계가 됐으면 하나로
        }

        /// <summary>마지막 두 단계를 하나로.</summary>
        void Join(PaintLayer cur)
        {
            var b = undo[undo.Count - 1]; var a = undo[undo.Count - 2]; undo.RemoveRange(undo.Count - 2, 2);
            Action pick = () => active = Math.Max(0, Layers.IndexOf(cur));
            Push(() => { bool x = b.Undo(), y = a.Undo(); pick(); return x || y; }, () => { bool x = a.Redo(), y = b.Redo(); pick(); return x || y; });
        }

        public void MoveTo(int dx, int dy)
        {
            if (Cur.Doc.InStroke) return;
            if (Cur.Shape == null) { Cur.Doc.MoveTo(dx, dy); return; }
            if (moveFrom == null) moveFrom = Cur.Shape;
            SetLive(Cur, moveFrom.Box(moveFrom.X + dx, moveFrom.Y + dy, moveFrom.W, moveFrom.H)); // 도형은 밖으로 나가도 안 잘려요
        }
        public void EndMove(bool keep)
        {
            if (mv != null) { EndMany(keep); return; }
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

        /// <summary>고른 레이어 바로 위에 그림이 든 새 레이어.</summary>
        public bool AddImage(string name, byte[] px)
        {
            if (Busy || Layers.Count >= MaxLayers) return false;
            Insert(new PaintLayer { Doc = new PaintDoc(W, H, px), Name = name }, active + 1);
            return true;
        }

        /// <summary>맨 아래에 새 레이어 (배경). 고른 레이어는 그대로예요.</summary>
        public bool AddBottom(string name, byte[] px, float opacity)
        {
            if (Busy || Layers.Count >= MaxLayers) return false;
            var l = new PaintLayer { Doc = new PaintDoc(W, H, px), Name = name, Opacity = opacity }; var cur = Cur;
            Do(() => { Layers.Insert(0, l); active = Math.Max(0, Layers.IndexOf(cur)); }, () => { Layers.Remove(l); active = Math.Max(0, Layers.IndexOf(cur)); });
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

        // ── 여러 레이어 한꺼번에 ── (모두 한 단계)
        void Arrange(List<PaintLayer> after, PaintLayer cur)
        {
            var a = after.ToArray(); var b = Layers.ToArray(); int was = active, now = Math.Max(0, after.IndexOf(cur));
            Do(() => { Layers.Clear(); Layers.AddRange(a); active = now; }, () => { Layers.Clear(); Layers.AddRange(b); active = was; });
        }

        /// <summary>아래부터 차례대로 (지금 있는 것만).</summary>
        List<PaintLayer> Ordered(ICollection<PaintLayer> ls) { return Layers.FindAll(ls.Contains); }

        public bool Remove(ICollection<PaintLayer> ls)
        {
            var o = Ordered(ls);
            if (Busy || o.Count == 0 || o.Count >= Layers.Count) return false;
            var after = Layers.FindAll(l => !ls.Contains(l));
            Arrange(after, after[Math.Max(0, Math.Min(after.Count - 1, Layers.IndexOf(o[0]) - 1))]);
            return true;
        }

        /// <summary>고른 것들의 맨 위 바로 위에 복사본을 넣고 돌려줘요. 자리가 없으면 null.</summary>
        public List<PaintLayer> Duplicate(ICollection<PaintLayer> ls, Func<int, string> name)
        {
            var o = Ordered(ls);
            if (Busy || o.Count == 0 || Layers.Count + o.Count > MaxLayers) return null;
            var after = new List<PaintLayer>(Layers); var made = new List<PaintLayer>(); PaintLayer cur = null; int n = 1;
            foreach (var l in o)
            {
                while (after.Exists(x => x.Name == name(n)) || made.Exists(x => x.Name == name(n))) n++;
                var c = new PaintLayer { Doc = new PaintDoc(W, H, l.Doc.Px), Name = name(n), Visible = l.Visible, Opacity = l.Opacity, Shape = l.Shape };
                made.Add(c); if (l == Cur) cur = c;
            }
            after.InsertRange(after.IndexOf(o[o.Count - 1]) + 1, made);
            Arrange(after, cur ?? made[made.Count - 1]);
            return made;
        }

        /// <summary>고른 것들을 순서 그대로 모아서 옮겨요. under: 이 레이어 바로 위로 (null이면 맨 아래로).</summary>
        public void Move(ICollection<PaintLayer> ls, PaintLayer under)
        {
            var o = Ordered(ls);
            if (Busy || o.Count == 0 || under != null && ls.Contains(under)) return;
            var after = Layers.FindAll(l => !ls.Contains(l));
            after.InsertRange(under == null ? 0 : after.IndexOf(under) + 1, o);
            bool same = true; for (int i = 0; i < after.Count; i++) if (after[i] != Layers[i]) same = false;
            if (!same) Arrange(after, Cur);
        }

        /// <summary>고른 것들을 하나로 합쳐요. 맨 위에 있던 자리에 놓여요 (꺼진 레이어의 그림은 안 들어가요).</summary>
        public bool Merge(ICollection<PaintLayer> ls)
        {
            var o = Ordered(ls);
            if (Busy || o.Count < 2) return false;
            var px = new byte[W * H * 4];
            foreach (var l in o) if (l.Visible) for (int i = 0; i < px.Length; i += 4) Mix(px, i, l.Doc.Px, i, l.Opacity);
            var m = new PaintLayer { Doc = new PaintDoc(W, H, px), Name = o[0].Name };
            var after = new List<PaintLayer>(Layers); after.Insert(after.IndexOf(o[o.Count - 1]) + 1, m);
            after.RemoveAll(ls.Contains);
            Arrange(after, m);
            return true;
        }

        public void SetVisible(ICollection<PaintLayer> ls, bool on)
        {
            if (Busy) return;
            var hit = Ordered(ls).FindAll(l => l.Visible != on);
            if (hit.Count > 0) Do(() => { foreach (var l in hit) l.Visible = on; }, () => { foreach (var l in hit) l.Visible = !on; });
        }

        void Shift(int a, int b) { var l = Layers[a]; Layers.RemoveAt(a); Layers.Insert(b, l); active = b; }

        public void SetVisible(int i, bool on)
        {
            if (Busy) return;
            var l = Layers[i];
            Do(() => l.Visible = on, () => l.Visible = !on);
        }

        /// <summary>끄는 동안 값이 계속 바뀌어도 되돌리기는 한 번.</summary>
        public void SetOpacity(float v, PaintLayer[] ls = null)
        {
            if (Busy || Cur.Opacity == v) return;
            if (ls == null) ls = new[] { Cur };
            var last = undo.Count > 0 && redo.Count == 0 ? undo[undo.Count - 1] : null;
            var was = last != null ? last.Tag as PaintLayer[] : null;
            bool same = was != null && was.Length == ls.Length;
            for (int i = 0; same && i < ls.Length; i++) same = was[i] == ls[i];
            Action set = () => { foreach (var l in ls) l.Opacity = v; };
            if (same) { set(); all = true; last.Redo = () => { set(); all = true; return true; }; return; }
            var old = new float[ls.Length];
            for (int i = 0; i < ls.Length; i++) old[i] = ls[i].Opacity;
            Do(set, () => { for (int i = 0; i < ls.Length; i++) ls[i].Opacity = old[i]; }, ls);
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

        int nx0 = int.MaxValue, ny0 = int.MaxValue, nx1, ny1; // 합쳤지만 화면에는 아직 안 올린 자리

        /// <summary>마지막으로 물어본 뒤에 새로 합쳐진 네모 (x1·y1은 바깥). 없으면 false.</summary>
        public bool TakeFresh(out int x0, out int y0, out int x1, out int y1)
        {
            x0 = nx0; y0 = ny0; x1 = nx1; y1 = ny1;
            nx0 = ny0 = int.MaxValue; nx1 = ny1 = 0;
            return x1 > x0 && y1 > y0;
        }

        /// <summary>바뀐 곳만 다시 합쳐요. 바뀐 게 있으면 true.</summary>
        public unsafe bool Compose()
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
            nx0 = Math.Min(nx0, x0); ny0 = Math.Min(ny0, y0); nx1 = Math.Max(nx1, x1); ny1 = Math.Max(ny1, y1);
            int cx = x0, cw = x1 - x0, cy = y0;
            var show = Layers.FindAll(l => l.Visible && l.Opacity > 0);
            Work.Rows(y1 - y0, cw * (show.Count + 1), (r0, r1) =>
            {
                fixed (byte* fl = Flat)
                for (int y = cy + r0; y < cy + r1; y++)
                {
                    int a = (y * W + cx) * 4, e = a + cw * 4;
                    bool first = true;
                    foreach (var l in show)
                    {
                        var p = l.Doc.Px;
                        if (first && l.Opacity >= 1) Buffer.BlockCopy(p, a, Flat, a, e - a);
                        else
                        {
                            if (first) Array.Clear(Flat, a, e - a);
                            bool whole = l.Opacity >= 1;
                            fixed (byte* pp = p)
                                for (uint* q = (uint*)(pp + a), qe = (uint*)(pp + e), d = (uint*)(fl + a); q < qe; q++, d++)
                                {
                                    uint c = *q;
                                    if (c < 0x01000000u) continue;                                   // 투명
                                    if (whole && (c >= 0xff000000u || *d < 0x01000000u)) { *d = c; continue; } // 불투명하거나 밑이 비었으면 그대로
                                    int k = (int)((byte*)q - pp); Mix(Flat, k, p, k, l.Opacity);
                                }
                        }
                        first = false;
                    }
                    if (first) Array.Clear(Flat, a, e - a);
                }
            });
            return true;
        }

        /// <summary>합친 그림 (자르기·PNG 저장용).</summary>
        public PaintDoc Merged() { Settle(); Compose(); return new PaintDoc(W, H, Flat); }
    }
}
