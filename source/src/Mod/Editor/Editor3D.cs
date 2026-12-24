// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 3D 보기 (편집 창에서만): 요소들을 겹침 순서대로 층층이 띄우고 돌려 봐요.
    /// 끌면 돌아가고, 요소를 누르면 옆에 [맨 위로·위로·아래로·맨 아래로]가 떠요. 게임 화면은 그대로예요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        /// <summary>층 하나의 움직임: From → To 층으로, 가는 동안 Side 쪽으로 비켜요 (지나치는 게 보이게).</summary>
        sealed class Lift { public float From, To, Side, Amp, Sec; public double At; public int Stamp; public SceneRenderer.Pose Pose; public ElemInfo Info; public bool Has; public int Mates; public string Name; }

        bool view3d; float v3t;                  // 켰는지, 펼쳐진 정도 0~1
        const float Yaw0 = 35, Pitch0 = 25;
        float yaw3 = Yaw0, pitch3 = Pitch0;      // 보는 각도: 좌우는 끝없이, 위아래는 바로 위·바로 아래까지 (옆으로는 안 기울어요)
        float yawFrom3, pitchFrom3; double turnAt3 = -10; // 처음 각도로 돌아가는 중이면 그 시작
        float gap3 = 1;                          // 층 간격 배율
        double empty3 = -10;                     // 빈 곳을 마지막으로 누른 때 (두 번 누르기)
        bool panel3;                             // 켜기 전에 패널이 열려 있었는지
        int drag3;                               // 0 없음, 1 돌리기 (안 끌고 떼면 고르기), 2 옮기기
        bool moved3; Vector2 from3, last3;
        readonly Dictionary<int, Lift> lifts = new Dictionary<int, Lift>();
        readonly Dictionary<int, float> liftSide = new Dictionary<int, float>(); // 방금 순서를 바꾼 것들이 비킬 쪽
        readonly List<SceneRenderer.Pose> poses = new List<SceneRenderer.Pose>();
        readonly List<int> gone3 = new List<int>();
        readonly Stack3D stack = new Stack3D();
        int stamp3, count3, hover3 = -1; float gapPx, mid3; // count3 = 층 수
        Rect order3; bool order3On;              // 순서 단추들 자리

        bool On3D { get { return view3d || v3t > 0; } }
        Rect Btn3D { get { return Ui.R(12, TitleH + 9, 66, 24); } }

        void Draw3DButton()
        {
            var r = Btn3D;
            Ui.Box(r, view3d ? Ui.Accent : Ui.Hover(r) ? Ui.PillHover : Ui.Group, 6, view3d ? Ui.Accent : Ui.Hex("#2c2c2f"), 1);
            Ui.Text(r, view3d ? "3D 끄기" : "3D 보기", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            if (view3d) Ui.Text(Ui.R(86, TitleH + 9, 640, 24), "끌기: 돌리기 · 클릭: 고르기 · Ctrl+클릭: 여러 개 · 빈 곳 두 번: 처음 각도 · 휠: 확대 · 휠 누르고 끌기: 옮기기 · Shift+휠: 층 간격", 10.5f, Ui.Dim);
            if (pop == Pop.None && Ui.Click(r)) Toggle3D();
        }

        void Toggle3D()
        {
            CommitEditIfAny();
            if (view3d) { view3d = false; panelOpen = panel3; drag3 = 0; order3On = false; return; }
            if (!GlBatch.Available) { Toast("이 컴퓨터에서는 3D 보기를 쓸 수 없어요"); return; }
            CloseSub(); fontPage = false; layerPage = false; pickEl = null; drag = DragMode.None;
            panel3 = panelOpen; panelOpen = false;      // 층이 잘 보이게 패널은 접어 둬요 (오른쪽 위 단추로 열 수 있어요)
            view3d = true; hover3 = -1; lifts.Clear();
            yaw3 = Yaw0; pitch3 = Pitch0; turnAt3 = -10;
        }

        void Leave3D() { if (view3d) panelOpen = panel3; view3d = false; v3t = 0; drag3 = 0; order3On = false; lifts.Clear(); }

        /// <summary>지금 층들의 자리를 계산해요. lifts·poses(뒤 → 앞)·stack이 채워져요.</summary>
        void Update3D()
        {
            var sc = Sc; double now = InputHook.Now;
            var infos = new Dictionary<int, ElemInfo>();
            foreach (var i in elems) infos[Enc(i.Kind, i.Index)] = i;
            var list = Layers(); list.RemoveAll(L => L.Hidden || !infos.ContainsKey(Enc(L.Kind, L.Index))); // 위가 0번, 화면에 있는 것만
            var levels = LevelsOf(list); count3 = levels.Count; stamp3++;

            float minX, minY, maxX, maxY;
            if (!ElementBounds(out minX, out minY, out maxX, out maxY)) { minX = minY = 0; maxX = maxY = 100; }
            float big = Mathf.Max(maxX - minX, maxY - minY);
            float gap = Mathf.Clamp(big * 0.9f / Mathf.Max(1, count3 - 1), 3, Mathf.Max(12, big * 0.12f)) * gap3, mid = (count3 - 1) / 2f;
            // 층 수가 바뀌어도 간격과 가운데가 부드럽게 따라오게
            float near = lifts.Count == 0 ? 1 : 1 - Mathf.Exp(-Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 10);
            gapPx += (gap - gapPx) * near; mid3 += (mid - mid3) * near;

            float open = v3t * v3t * (3 - 2 * v3t);
            float back = Mathf.Clamp01((float)((now - turnAt3) / 0.4));
            if (turnAt3 > 0)
            {
                float t = back * back * (3 - 2 * back);
                yaw3 = Mathf.Lerp(yawFrom3, Yaw0, t); pitch3 = Mathf.Lerp(pitchFrom3, Pitch0, t);
                if (back >= 1) turnAt3 = -10;
            }
            stack.Dir = Spin.Of(yaw3 * open, pitch3 * open);
            stack.Cx = (minX + maxX) / 2; stack.Cy = (minY + maxY) / 2; stack.Zoom = Z;
            stack.Sx = canvasRect.x + (stack.Cx - viewX) * Z; stack.Sy = canvasRect.y + (stack.Cy - viewY) * Z;

            poses.Clear();
            int rank = list.Count;
            for (int n = 0; n < levels.Count; n++) foreach (var L in levels[n])
            {
                int enc = Enc(L.Kind, L.Index); float to = count3 - 1 - n;
                Lift f; float side;
                if (!lifts.TryGetValue(enc, out f)) lifts[enc] = f = new Lift { From = to, To = to, At = -10, Sec = 1, Pose = new SceneRenderer.Pose { Kind = L.Kind, Index = L.Index, Level = to } };
                f.Stamp = stamp3; f.Name = L.Name; f.Mates = levels[n].Count; f.Pose.Rank = --rank;
                f.Has = infos.TryGetValue(enc, out f.Info);
                if (f.To != to)
                {
                    f.From = f.Pose.Level; f.To = to; f.At = now;
                    f.Side = liftSide.TryGetValue(enc, out side) ? side : 0;
                    float w = f.Has ? Mathf.Max(f.Info.W, 40) : 60;
                    f.Amp = Mathf.Clamp(w * 0.35f, 24, 140);
                    f.Sec = Mathf.Abs(f.To - f.From) > 1.5f ? 0.6f : 0.45f;
                }
                float x = Mathf.Clamp01((float)((now - f.At) / f.Sec)), ease = x * x * (3 - 2 * x);
                f.Pose.Level = Mathf.Lerp(f.From, f.To, ease); f.Pose.To = f.To;
                f.Pose.Shift = f.Side * f.Amp * Mathf.Sin(x * Mathf.PI);
                poses.Add(f.Pose);
            }
            liftSide.Clear();
            if (lifts.Count != list.Count)
            {
                gone3.Clear();
                foreach (var kv in lifts) if (kv.Value.Stamp != stamp3) gone3.Add(kv.Key);
                foreach (int k in gone3) lifts.Remove(k);
            }
            poses.Sort((a, b) => { int c = a.Level.CompareTo(b.Level); return c != 0 ? c : a.Rank.CompareTo(b.Rank); });
            if (sc.BackgroundEnabled) poses.Insert(0, new SceneRenderer.Pose { Kind = -1, Level = -1 });
            if (stack.Behind) poses.Reverse(); // 뒤에서 보면 맨 아래 층이 가장 가까워요
            foreach (var p in poses) p.Map = SceneMap(World(p));
        }

        /// <summary>키뷰어 좌표 → 화면 (그 층에서).</summary>
        Plane2 World(SceneRenderer.Pose p)
        {
            float open = v3t * v3t * (3 - 2 * v3t);
            return stack.Layer((p.Level - mid3) * gapPx * open, p.Shift * open);
        }

        /// <summary>그리는 쪽 좌표는 (키뷰어 좌표 − 배치 원점) × Z라서 거기에 맞춰요.</summary>
        Plane2 SceneMap(Plane2 m)
        {
            var lay = Sc.Layout; float k = 1 / Z;
            return new Plane2 { A = m.A * k, B = m.B * k, C = m.C * k, D = m.D * k, E = m.E + m.A * lay.OffsetX + m.B * lay.OffsetY, F = m.F + m.C * lay.OffsetX + m.D * lay.OffsetY };
        }

        readonly Vector2[] corner3 = new Vector2[4];

        /// <summary>요소 상자의 네 꼭짓점 (화면). 없으면 false.</summary>
        bool Corners(Lift f)
        {
            var i = f.Info; if (!f.Has) return false;
            var m = World(f.Pose); var o = Sc.Layout;
            float cx = i.X + o.OffsetX + i.W / 2, cy = i.Y + o.OffsetY + i.H / 2;
            for (int k = 0; k < 4; k++)
            {
                var d = Rot(new Vector2(k == 1 || k == 2 ? i.W / 2 : -i.W / 2, k >= 2 ? i.H / 2 : -i.H / 2), i.Rotation);
                float x, y; m.Apply(cx + d.x, cy + d.y, out x, out y);
                corner3[k] = new Vector2(x, y);
            }
            return true;
        }

        int Hit3D(Vector2 m)
        {
            var o = Sc.Layout;
            for (int n = poses.Count - 1; n >= 0; n--)
            {
                Lift f; var p = poses[n];
                if (p.Kind < 0 || !lifts.TryGetValue(Enc(p.Kind, p.Index), out f) || !f.Has) continue;
                float x, y; var i = f.Info;
                if (!World(p).Invert(m.x, m.y, out x, out y)) continue;
                var d = Rot(new Vector2(x - i.X - o.OffsetX - i.W / 2, y - i.Y - o.OffsetY - i.H / 2), -i.Rotation);
                if (Mathf.Abs(d.x) <= i.W / 2 && Mathf.Abs(d.y) <= i.H / 2) return Enc(p.Kind, p.Index);
            }
            return -1;
        }

        void DrawCanvas3D(Event e)
        {
            var m = e.mousePosition;
            if (e.type == EventType.Repaint)
            {
                v3t = Mathf.Clamp01(v3t + (view3d ? 1 : -1) * Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.45f);
                Update3D();
            }
            bool free = view3d && !Ui.Blocked && pop == Pop.None && !OverChrome(m);
            bool onOrder = order3On && order3.Contains(m);

            if (e.type == EventType.MouseDown && free)
            {
                CommitEditIfAny();
                if (onOrder) { if (e.button == 0) OrderClick(m); }
                else { drag3 = e.button == 0 ? 1 : 2; from3 = last3 = m; moved3 = false; }
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && drag3 != 0)
            {
                if ((m - from3).magnitude > 3 * K) moved3 = true;
                var d = m - last3;
                if (moved3)
                {
                    if (drag3 == 1) 
                    {
                        yaw3 = Mathf.Repeat(yaw3 + d.x * 0.45f / K + 180, 360) - 180; // -180~180 (되돌아갈 때 짧은 쪽으로)
                        pitch3 = Mathf.Clamp(pitch3 - d.y * 0.45f / K, -90, 90);
                        turnAt3 = -10;
                    }
                    else { viewX -= d.x / Z; viewY -= d.y / Z; }
                    last3 = m;
                }
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && drag3 != 0)
            {
                if (!moved3 && e.type == EventType.MouseUp)
                {
                    int hit = Hit3D(m); bool open = panelOpen;
                    if (hit >= 0 && (e.control || e.command)) ToggleSelect(KindOf(hit), IndexOf(hit)); // 여러 개 고르기
                    else if (hit >= 0) SelectSingle(KindOf(hit), IndexOf(hit));
                    else if (!e.control && !e.command)
                    {
                        selKind = -1; sel.Clear();
                        // 빈 곳을 두 번 누르면 처음 각도로
                        if (InputHook.Now - empty3 < 0.35) { yawFrom3 = yaw3 < Yaw0 - 180 ? yaw3 + 360 : yaw3; pitchFrom3 = pitch3; turnAt3 = InputHook.Now; empty3 = -10; }
                        else empty3 = InputHook.Now;
                    }
                    panelOpen = open;
                }
                drag3 = 0;
                if (e.type == EventType.MouseUp) e.Use();
            }
            else if (e.type == EventType.ScrollWheel && free)
            {
                float dy = Mathf.Abs(e.delta.y) >= Mathf.Abs(e.delta.x) ? e.delta.y : e.delta.x; // Shift를 누르면 가로 휠로 오기도 해요
                if (e.shift) gap3 = Mathf.Clamp(gap3 * (dy < 0 ? 1.12f : 1 / 1.12f), 0.15f, 5f);
                else ZoomAt(dy < 0 ? 1.1f : 1f / 1.1f, m);
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            hover3 = free && !onOrder && drag3 == 0 ? Hit3D(m) : -1;
            var clip = canvasRect; clip.height = Mathf.Floor((BarY + 2 - TitleH) * K);
            Ui.Fill(clip, Ui.CanvasBg);
            var sc = Sc; bool notes = EditLook(sc);
            try { renderer.DrawLayers(sc, InputHook.Now, Z, poses, clip, () => { if (!stack.Behind) Floor3D(clip); }, p => { Edge3D(p, clip); if (stack.Behind && p == poses[poses.Count - 1]) Floor3D(clip); }); }
            finally { GameLook(sc, notes); }

            Lift f;
            if (hover3 >= 0 && lifts.TryGetValue(hover3, out f)) Tag3D(m, f);
            DrawOrder3D(clip);
        }

        /// <summary>맨 아래 층 밑의 바닥 격자.</summary>
        void Floor3D(Rect clip)
        {
            float x0, y0, x1, y1;
            if (v3t <= 0 || !ElementBounds(out x0, out y0, out x1, out y1)) return;
            float step = 20; while ((x1 - x0) / step > 24 || (y1 - y0) / step > 24) step *= 2;
            x0 = Mathf.Floor(x0 / step - 1) * step; y0 = Mathf.Floor(y0 / step - 1) * step; x1 = Mathf.Ceil(x1 / step + 1) * step; y1 = Mathf.Ceil(y1 / step + 1) * step;
            var w = World(new SceneRenderer.Pose { Level = -1.5f });
            var c = new Color(1, 1, 1, 0.07f * v3t); float ax, ay, bx, by;
            for (float x = x0; x <= x1 + 0.01f; x += step) { w.Apply(x, y0, out ax, out ay); w.Apply(x, y1, out bx, out by); GlBatch.Line(new Vector2(ax, ay), new Vector2(bx, by), 1, c, clip); }
            for (float y = y0; y <= y1 + 0.01f; y += step) { w.Apply(x0, y, out ax, out ay); w.Apply(x1, y, out bx, out by); GlBatch.Line(new Vector2(ax, ay), new Vector2(bx, by), 1, c, clip); }
        }

        /// <summary>층마다 얇은 테두리: 고른 것은 보라, 마우스를 올린 것은 밝게.</summary>
        void Edge3D(SceneRenderer.Pose p, Rect clip)
        {
            Lift f;
            if (p.Kind < 0 || !lifts.TryGetValue(Enc(p.Kind, p.Index), out f) || !Corners(f)) return;
            int enc = Enc(p.Kind, p.Index); bool on = selKind >= 0 && (Multi ? sel.Contains(enc) : enc == Enc(selKind, selIndex));
            Lift pick; bool mate = !on && selKind >= 0 && f.Mates > 1 && lifts.TryGetValue(Enc(selKind, selIndex), out pick) && pick.To == f.To; // 같이 움직이는 것들은 연한 보라
            var c = on ? Ui.Accent : mate ? new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.6f) : new Color(1, 1, 1, (enc == hover3 ? 0.8f : 0.16f) * v3t);
            float w = on ? Mathf.Max(1.5f, 2 * K) : 1;
            for (int k = 0; k < 4; k++) GlBatch.Line(corner3[k], corner3[(k + 1) % 4], w, c, clip);
        }

        string Place3D(Lift f) { return Loc.F("{0}층 / {1}", Mathf.RoundToInt(f.To) + 1, count3) + (f.Mates > 1 ? " (" + Loc.F("{0}개", f.Mates) + ")" : ""); }

        void Tag3D(Vector2 m, Lift f)
        {
            string t = Loc.T(f.Name) + "  ·  " + Place3D(f);
            float w = Mathf.Min(260, Ui.TextWidth(t, 11, false) + 18) * K, h = 22 * K;
            var r = new Rect(Mathf.Min(m.x + 14 * K, canvasRect.xMax - w - 4), m.y + 16 * K, w, h);
            Ui.Box(r, Ui.Popup, 5, Ui.PopupBorder, 1);
            Ui.Text(r, t, 11, Ui.Value, TextAnchor.MiddleCenter);
        }

        // ── 순서 단추 ──
        static readonly string[] Order3 = { "맨 위로", "top", "위로", "up", "아래로", "down", "맨 아래로", "bottom" };
        static readonly string[] Order3Merge = { "같은 층으로", "merge" };
        static readonly string[] Order3Split = { "맨 위로", "top", "위로", "up", "아래로", "down", "맨 아래로", "bottom", "층에서 빼기", "split" };

        /// <summary>지금 고른 것에 맞는 단추들: 여러 층에서 골랐으면 합치기, 여럿이 쓰는 층이면 빼기도.</summary>
        string[] Order3Now(Lift f)
        {
            if (Multi) { Lift o; foreach (var x in sel) if (lifts.TryGetValue(x, out o) && o.To != f.To) return Order3Merge; }
            return f.Mates > 1 ? Order3Split : Order3;
        }

        Rect OrderBtn(int i) { return new Rect(order3.x + 5 * K, order3.y + (30 + i * 27) * K, order3.width - 10 * K, 24 * K); }

        void DrawOrder3D(Rect clip)
        {
            Lift f = null;
            order3On = view3d && v3t > 0.6f && selKind >= 0 && lifts.TryGetValue(Enc(selKind, selIndex), out f) && Corners(f);
            if (!order3On) return;
            var ops = Order3Now(f); float h = (35 + 27 * ops.Length / 2) * K;
            // 단추를 누르는 동안은 요소가 움직여도 단추는 그 자리에 (잇달아 누를 수 있게)
            if (!order3.Contains(Event.current.mousePosition) || order3.width <= 0 || order3Of != Enc(selKind, selIndex))
            {
                order3Of = Enc(selKind, selIndex);
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                foreach (var c in corner3) { x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x); y0 = Mathf.Min(y0, c.y); y1 = Mathf.Max(y1, c.y); }
                float w = 104 * K, right = panelOpen ? Ui.R(PanelX, 0, 0, 0).x : clip.xMax;
                float x = x1 + 10 * K;
                if (x + w > right - 6 * K) x = x0 - 10 * K - w; // 오른쪽이 좁으면 왼쪽에
                x = Mathf.Clamp(x, clip.x + 6 * K, Mathf.Max(clip.x + 6 * K, right - w - 6 * K));
                float y = Mathf.Clamp((y0 + y1) / 2 - h / 2, clip.y + 40 * K, Mathf.Max(clip.y + 40 * K, clip.yMax - h - 8 * K));
                order3 = new Rect(x, y, w, h);
            }
            order3.height = h;
            Ui.Box(order3, Ui.Popup, 8, Ui.PopupBorder, 1);
            Ui.Text(new Rect(order3.x, order3.y + 4 * K, order3.width, 22 * K), Place3D(f), 11, Ui.Dim, TextAnchor.MiddleCenter);
            for (int i = 0; i * 2 < ops.Length; i++)
            {
                var r = OrderBtn(i); bool can = CanOrder(f, ops[i * 2 + 1]);
                Ui.Box(r, can && Ui.Hover(r) ? Ui.Accent : Ui.Pill, 5);
                Ui.Text(r, ops[i * 2], 12, can ? Ui.Value : Ui.Hex("#5a5a5e"), TextAnchor.MiddleCenter);
            }
        }

        int order3Of = -1;

        bool CanOrder(Lift f, string op) { return op == "merge" || op == "split" || (op == "top" || op == "up" ? f.To < count3 - 1 : f.To > 0); }

        void OrderClick(Vector2 m)
        {
            Lift f;
            if (selKind < 0 || !lifts.TryGetValue(Enc(selKind, selIndex), out f)) return;
            var ops = Order3Now(f);
            for (int i = 0; i * 2 < ops.Length; i++)
            {
                if (!OrderBtn(i).Contains(m)) continue;
                string op = ops[i * 2 + 1];
                if (op == "merge") MergeLevels(); else if (op == "split") SplitLevel(); else if (CanOrder(f, op)) Order3D(op);
                return;
            }
        }

        // ── 층 ──
        // 같은 층 = 순서 목록에서 이어져 있고 depthId가 같은 요소들 (이 모드 전용). 겹치면 그리는 순서는 그대로 있어요.
        static string DepthOf(Layer L) { string d = J.Str(L.El, "depthId"); return string.IsNullOrEmpty(d) ? null : d; }
        static List<List<Layer>> LevelsOf(List<Layer> list) { return Stack3D.Levels(list, DepthOf, L => L.Hidden); }

        void SaveLevels(List<List<Layer>> levels)
        {
            int n = 0; foreach (var g in levels) n += g.Count;
            foreach (var g in levels) foreach (var L in g) L.El["zIndex"] = (double)--n;
            Changed(false);
        }

        /// <summary>고른 요소의 층을 통째로 옮기고 바로 게임 화면에도 적용해요. 자리를 바꾸는 두 층은 서로 반대쪽으로 비켜 지나가요.</summary>
        void Order3D(string how)
        {
            var el = El(); if (el == null) return;
            var levels = LevelsOf(Layers()); int i = levels.FindIndex(g => g.Exists(L => L.El == el));
            if (i < 0) return;
            var mine = levels[i];
            if (!Stack3D.Move(levels, i, how, g => !g.Exists(L => lifts.ContainsKey(Enc(L.Kind, L.Index))))) return;
            liftSide.Clear();
            foreach (var L in mine) liftSide[Enc(L.Kind, L.Index)] = 1;
            if (how == "up" || how == "down") foreach (var L in levels[i]) liftSide[Enc(L.Kind, L.Index)] = -1;
            SaveLevels(levels);
        }

        /// <summary>고른 요소들(과 그 층의 요소들)을 한 층으로. 고른 것 중 가장 위 자리에 모여요.</summary>
        void MergeLevels()
        {
            var els = new HashSet<Dictionary<string, object>>(SelectedEls());
            var levels = LevelsOf(Layers()); var hit = levels.FindAll(g => g.Exists(L => els.Contains(L.El)));
            if (hit.Count < 2) { Toast("이미 같은 층이에요"); return; }
            int at = levels.IndexOf(hit[0]); string id = "depth-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            var all = new List<Layer>();
            foreach (var g in hit) { all.AddRange(g); levels.Remove(g); }
            foreach (var L in all) if (!L.Hidden || els.Contains(L.El) || DepthOf(L) != null) L.El["depthId"] = id;
            levels.Insert(at, all);
            SaveLevels(levels);
            Toast(Loc.F("{0}개를 같은 층에 뒀어요", all.Count));
        }

        /// <summary>고른 요소들을 층에서 빼서 바로 위에 한 층씩.</summary>
        void SplitLevel()
        {
            var els = new HashSet<Dictionary<string, object>>(SelectedEls());
            var levels = LevelsOf(Layers());
            for (int i = levels.Count - 1; i >= 0; i--)
            {
                var g = levels[i]; if (g.Count < 2) continue;
                var off = g.FindAll(L => els.Contains(L.El)); if (off.Count == 0) continue;
                g.RemoveAll(L => off.Contains(L));
                if (g.Count == 1) g[0].El.Remove("depthId");
                if (g.Count == 0) levels.RemoveAt(i);
                for (int k = off.Count - 1; k >= 0; k--) { off[k].El.Remove("depthId"); levels.Insert(i, new List<Layer> { off[k] }); }
            }
            SaveLevels(levels);
        }
    }
}
