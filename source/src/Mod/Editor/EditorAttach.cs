// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 키 꾸미기: 이미지·그림·글자(스프라이트)를 키에 붙여요 (스프라이트의 attachKey = 키 id, 이 모드 전용).
    /// 붙은 것은 누르는 애니메이션을 키와 같이 하고, 키를 옮기고 돌리고 키우고 복사하고 지울 때도 따라가요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        static string KeyId(Dictionary<string, object> key)
        {
            string id = J.Str(key, "id");
            if (string.IsNullOrEmpty(id)) key["id"] = id = Guid.NewGuid().ToString();
            return id;
        }

        /// <summary>붙은 키의 번호. 안 붙었거나 키가 없으면 -1.</summary>
        int HostIndex(Dictionary<string, object> el)
        {
            string id = J.Str(el, "attachKey"); var keys = ElemList(0);
            if (string.IsNullOrEmpty(id) || keys == null) return -1;
            return keys.FindIndex(k => J.Str(k, "id") == id);
        }

        /// <summary>이 키에 붙은 스프라이트 번호들.</summary>
        List<int> AttachedTo(Dictionary<string, object> key)
        {
            var r = new List<int>(); string id = J.Str(key, "id"); var list = ElemList(2);
            if (string.IsNullOrEmpty(id) || list == null) return r;
            for (int i = 0; i < list.Count; i++) if (J.Str(list[i], "attachKey") == id) r.Add(i);
            return r;
        }

        List<int> WithAttached(List<int> encs)
        {
            foreach (var e in encs.ToArray())
                if (KindOf(e) == 0) foreach (int i in AttachedTo(ElAt(e))) if (!encs.Contains(Enc(2, i))) encs.Add(Enc(2, i));
            return encs;
        }

        /// <summary>turn: 돌아간 키면 같은 각도로.</summary>
        static void Attach(Dictionary<string, object> sprite, Dictionary<string, object> key, bool turn)
        {
            sprite["attachKey"] = KeyId(key);
            if (turn && J.Num(key, "rotation", 0) != 0) sprite["rotation"] = (double)J.Num(key, "rotation", 0);
        }
        static void Detach(Dictionary<string, object> sprite) { sprite.Remove("attachKey"); sprite.Remove("attachShow"); }

        List<Dictionary<string, object>> PickedSprites()
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var e in Selected()) if (KindOf(e) == 2) { var el = ElAt(e); if (el != null) r.Add(el); }
            return r;
        }

        /// <summary>고른 스프라이트를 붙여요: 같이 고른 키가 하나면 그 키, 아니면 저마다 가장 가까운 키.</summary>
        void AttachPicked()
        {
            var keys = ElemList(0); var mine = PickedSprites();
            Dictionary<string, object> one = null; int nk = 0;
            foreach (var e in Selected()) if (KindOf(e) == 0) { one = ElAt(e); nk++; }
            int done = 0; string name = null;
            foreach (var sp in mine)
            {
                var to = nk == 1 ? one : null;
                if (to == null && keys != null)
                {
                    float cx = J.Num(sp, "dx", 0) + J.Num(sp, "width", 0) / 2, cy = J.Num(sp, "dy", 0) + J.Num(sp, "height", 0) / 2, best = float.MaxValue;
                    foreach (var o in keys)
                    {
                        var k = o as Dictionary<string, object>;
                        if (k == null || J.Bool(k, "hidden", false)) continue;
                        float w = J.Num(k, "width", 60), h = J.Num(k, "height", 60), kx = J.Num(k, "dx", 0) + w / 2, ky = J.Num(k, "dy", 0) + h / 2;
                        var d = Rot(new Vector2(cx - kx, cy - ky), -J.Num(k, "rotation", 0));
                        // 키 상자까지의 거리 (안이면 0), 겹치면 가운데가 가까운 쪽
                        float ox = Mathf.Max(0, Mathf.Abs(d.x) - w / 2), oy = Mathf.Max(0, Mathf.Abs(d.y) - h / 2), v = Mathf.Sqrt(ox * ox + oy * oy) + d.magnitude * 0.001f;
                        if (v < best) { best = v; to = k; }
                    }
                }
                if (to == null) continue;
                Attach(sp, to, false); done++; name = HostName(keys.IndexOf(to));
            }
            if (done == 0) { Toast("붙일 키가 없어요"); return; }
            Changed(false);
            Toast(done == 1 ? Loc.F("{0} 키에 붙였어요. 이제 키랑 같이 움직여요", name) : Loc.F("{0}개를 키에 붙였어요", done));
        }

        void DetachPicked()
        {
            foreach (var sp in PickedSprites()) Detach(sp);
            Changed(false);
            Toast("키에서 뗐어요");
        }

        string HostName(int i)
        {
            string n = KeyName(i);
            return string.IsNullOrEmpty(n) ? Loc.T("빈 키") : KeyLabels.Display(n);
        }

        void CopyAttached(Dictionary<string, object> from, Dictionary<string, object> to, float shift)
        {
            var list = ElemList(2);
            foreach (int i in AttachedTo(from))
            {
                var c = Json.Parse(Json.Write(list[i])) as Dictionary<string, object>;
                if (c == null) continue;
                c["id"] = Guid.NewGuid().ToString(); c["attachKey"] = KeyId(to); c.Remove("layerLocked");
                c["dx"] = Round(J.Num(c, "dx", 0) + shift); c["dy"] = Round(J.Num(c, "dy", 0) + shift);
                list.Add(c);
            }
        }

        // ── 키를 따라가기 ──
        // 어떤 방법으로 고치든 (끌기·숫자·정렬·여러 개) Changed()에서 키 상자가 달라졌으면 붙은 것도 같은 만큼 옮겨요
        readonly Dictionary<object, float[]> hostSnap = new Dictionary<object, float[]>();
        object hostRoot; string hostTab;

        static float[] BoxOf(object o) { return new[] { J.Num(o, "dx", 0), J.Num(o, "dy", 0), J.Num(o, "width", 60), J.Num(o, "height", 60), J.Num(o, "rotation", 0) }; }
        static bool SameBox(float[] a, float[] b) { for (int i = 0; i < 5; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-3f) return false; return true; }

        void HostTick()
        {
            if (ov.CurrentPreset == null || ReferenceEquals(hostRoot, ov.CurrentPreset.Root) && hostTab == Tab) return;
            SnapHosts();
        }

        void SnapHosts()
        {
            hostSnap.Clear(); hostRoot = ov.CurrentPreset.Root; hostTab = Tab;
            var keys = ElemList(0); var sps = ElemList(2);
            if (keys == null || sps == null) return;
            foreach (var s in sps)
            {
                int h = HostIndex(s as Dictionary<string, object>);
                if (h < 0) continue;
                hostSnap[s] = BoxOf(s); hostSnap[keys[h]] = BoxOf(keys[h]);
            }
        }

        void FollowHosts()
        {
            var keys = ElemList(0); var sps = ElemList(2);
            if (keys != null && sps != null && hostSnap.Count > 0 && hostTab == Tab)
                foreach (var o in sps)
                {
                    var s = o as Dictionary<string, object>; float[] s0, k0;
                    int h = HostIndex(s);
                    if (h < 0 || !hostSnap.TryGetValue(s, out s0) || !hostSnap.TryGetValue(keys[h], out k0)) continue;
                    var k1 = BoxOf(keys[h]);
                    if (SameBox(k0, k1) || !SameBox(s0, BoxOf(s))) continue; // 키가 그대로거나, 같이 골라서 이미 움직인 것
                    float fx = k0[2] > 0 ? k1[2] / k0[2] : 1, fy = k0[3] > 0 ? k1[3] / k0[3] : 1;
                    // 그림이 찌그러지지 않게 크기는 덜 바뀐 쪽만큼만
                    float f = Mathf.Abs(fx - 1) < Mathf.Abs(fy - 1) ? fx : fy;
                    var d = Rot(new Vector2(s0[0] + s0[2] / 2 - k0[0] - k0[2] / 2, s0[1] + s0[3] / 2 - k0[1] - k0[3] / 2), -k0[4]);
                    d = Rot(new Vector2(d.x * fx, d.y * fy), k1[4]);
                    float w = Mathf.Max(1, s0[2] * f), hh = Mathf.Max(1, s0[3] * f);
                    s["dx"] = Math.Round(k1[0] + k1[2] / 2 + d.x - w / 2, 2); s["dy"] = Math.Round(k1[1] + k1[3] / 2 + d.y - hh / 2, 2);
                    if (f != 1) { s["width"] = Math.Round(w, 2); s["height"] = Math.Round(hh, 2); }
                    if (k1[4] != k0[4]) s["rotation"] = Math.Round(s0[4] + k1[4] - k0[4], 2);
                }
            SnapHosts();
        }

        // ── 패널 ──
        /// <summary>키의 [꾸미기] 탭: 붙이기, 붙은 것 목록, 누르는 애니메이션.</summary>
        void BuildDecoCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            if (Multi) { BuildPressCard(cards, el); return; } // 붙이기는 키 하나씩
            float cx = J.Num(el, "dx", 0) + J.Num(el, "width", 60) / 2, cy = J.Num(el, "dy", 0) + J.Num(el, "height", 60) / 2;
            var add = new CardDef();
            add.Rows.Add(new Row { Kind = RK.Button, Label = "이미지 붙이기", Suffix = "고르기", Click = () => AddKeyImage(el) });
            add.Rows.Add(new Row { Kind = RK.Button, Label = "그림 그려 붙이기", Suffix = "그리기", Click = () => { CloseSub(); OpenPaintFor(el); } });
            add.Rows.Add(new Row { Kind = RK.Button, Label = "글자 붙이기", Suffix = "추가", Click = () => AddTextElement(cx, cy, el) });
            cards.Add(add);
            var mine = AttachedTo(el);
            if (mine.Count > 0)
            {
                var list = new CardDef(); var arr = ElemList(2);
                mine.Sort((a, b) => J.Num(arr[b], "zIndex", 0).CompareTo(J.Num(arr[a], "zIndex", 0)));
                foreach (int i in mine)
                {
                    int at = i;
                    list.Rows.Add(new Row { Kind = RK.Button, Label = LayerName(2, i, (Dictionary<string, object>)arr[i]), Suffix = "편집", Click = () => { SelectSingle(2, at); propTab = 0; panelScroll = 0; } });
                }
                cards.Add(list);
            }
            BuildPressCard(cards, el);
        }

        /// <summary>파일을 골라 키 가운데에, 키 안에 들어가는 크기로 붙여요.</summary>
        void AddKeyImage(Dictionary<string, object> el)
        {
            PickImageFile((rf, iw, ih) =>
            {
                var keys = ElemList(0);
                if (keys == null || !keys.Contains(el)) { Toast("붙일 키가 없어요"); return; }
                float w = J.Num(el, "width", 60), h = J.Num(el, "height", 60), s = Mathf.Min(w / Mathf.Max(1, iw), h / Mathf.Max(1, ih));
                AddSpriteWith(rf, iw, ih, J.Num(el, "dx", 0) + w / 2, J.Num(el, "dy", 0) + h / 2, Mathf.Max(1, iw * s), Mathf.Max(1, ih * s), "키에 이미지를 붙였어요", null, el);
                propTab = 0; panelScroll = 0;
            });
        }

        /// <summary>스프라이트 패널: 어느 키에 붙었는지.</summary>
        void BuildAttachCard(List<CardDef> cards, Dictionary<string, object> el)
        {
            var c = new CardDef(); int h = HostIndex(el);
            if (h < 0) c.Rows.Add(new Row { Kind = RK.Button, Label = "가까운 키에", Suffix = "붙이기", Click = AttachPicked });
            else
            {
                c.Rows.Add(new Row { Kind = RK.Button, Label = Loc.F("{0} 키에 붙음", HostName(h)), Suffix = "키 보기", Click = () => { SelectSingle(0, h); propTab = 3; panelScroll = 0; } });
                c.Rows.Add(Drop("보일 때", "attachShow", "always", el, Opts("항상", "always", "누를 때만", "held", "안 누를 때만", "idle")));
                c.Rows.Add(new Row { Kind = RK.Button, Label = "키에서 떼기", Suffix = "떼기", Click = DetachPicked });
            }
            cards.Add(c);
        }
    }
}
