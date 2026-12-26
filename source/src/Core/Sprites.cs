// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    public struct SpriteTf
    {
        public float X, Y, Rotation, Scale;

        public static SpriteTf Identity { get { return new SpriteTf { Scale = 1 }; } }

        public static SpriteTf Parse(object o)
        {
            if (o == null) return Identity;
            return new SpriteTf
            {
                X = J.Num(o, "x", 0),
                Y = J.Num(o, "y", 0),
                Rotation = J.Num(o, "rotation", 0),
                Scale = Math.Max(0.1f, Math.Min(10f, J.Num(o, "scale", 1))),
            };
        }

        public static SpriteTf Lerp(SpriteTf a, SpriteTf b, float t)
        {
            return new SpriteTf
            {
                X = a.X + (b.X - a.X) * t,
                Y = a.Y + (b.Y - a.Y) * t,
                Rotation = a.Rotation + (b.Rotation - a.Rotation) * t,
                Scale = a.Scale + (b.Scale - a.Scale) * t,
            };
        }
    }

    public sealed class SpritePose
    {
        public string Id;
        public readonly List<string> Triggers = new List<string>();
        public SpriteTf Tf;
        public string ImageOverride;          // null = 기본 이미지
        public float? PivotX, PivotY;
        public float NatW, NatH;              // imageOverrideMetrics (같은 이미지일 때만)
    }

    /// <summary>CSS 시간 함수 (cubic-bezier, linear, ease…).</summary>
    public sealed class Easing
    {
        float x1, y1, x2, y2;
        bool linear;

        public static Easing Parse(string s)
        {
            var e = new Easing();
            s = (s ?? "").Trim().ToLowerInvariant();
            switch (s)
            {
                case "linear": e.linear = true; return e;
                case "ease-in": e.Set(0.42f, 0, 1, 1); return e;
                case "ease-out": e.Set(0, 0, 0.58f, 1); return e;
                case "ease-in-out": e.Set(0.42f, 0, 0.58f, 1); return e;
                case "ease": e.Set(0.25f, 0.1f, 0.25f, 1); return e;
            }
            if (s.StartsWith("cubic-bezier(", StringComparison.Ordinal))
            {
                var parts = s.Substring(13).TrimEnd(')').Split(',');
                float[] v = new float[4];
                if (parts.Length == 4)
                {
                    bool ok = true;
                    for (int i = 0; i < 4; i++) ok &= float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]);
                    if (ok) { e.Set(Css.Clamp01(v[0]), v[1], Css.Clamp01(v[2]), v[3]); return e; }
                }
            }
            e.Set(0.25f, 0.1f, 0.25f, 1); // 모르면 ease
            return e;
        }

        void Set(float a, float b, float c, float d) { x1 = a; y1 = b; x2 = c; y2 = d; }

        static float Bez(float p1, float p2, float t)
        {
            float u = 1 - t;
            return 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t;
        }

        /// <summary>진행률 x(0~1) → 값.</summary>
        public float Eval(float x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            if (linear) return x;
            float lo = 0, hi = 1, t = x;
            for (int i = 0; i < 24; i++)
            {
                t = (lo + hi) * 0.5f;
                if (Bez(x1, x2, t) < x) lo = t; else hi = t;
            }
            return Bez(y1, y2, t);
        }
    }

    /// <summary>스프라이트 하나 (spritePositions[tab][i]). DM Note poseResolver·spritePlacement 규칙.</summary>
    public sealed class SpriteDef
    {
        public float X, Y, W, H, Rotation, Z;
        public int Order;
        public string BaseImage;
        public float RefW, RefH;              // referenceNaturalSize (기본 이미지와 같을 때만)
        public float PivotX = 0.5f, PivotY = 0.5f;
        public SpriteTf Idle;
        public readonly List<SpritePose> Poses = new List<SpritePose>();
        public bool OnPress;
        public float PressMs = 300, TransitionMs;
        public Easing Ease;

        // 포즈 고르기 준비
        readonly List<string> allTriggers = new List<string>();
        readonly Dictionary<string, SpritePose> exact = new Dictionary<string, SpritePose>();
        readonly List<KeyValuePair<string, SpritePose>> singles = new List<KeyValuePair<string, SpritePose>>();

        static string NonEmpty(string s) { return string.IsNullOrEmpty(s) ? null : s; }

        public static SpriteDef Parse(Dictionary<string, object> raw, int order)
        {
            var s = new SpriteDef
            {
                Order = order,
                X = J.Num(raw, "dx", 0),
                Y = J.Num(raw, "dy", 0),
                W = J.Num(raw, "width", 0),
                H = J.Num(raw, "height", 0),
                Rotation = J.Num(raw, "rotation", 0),
                Z = J.Num(raw, "zIndex", 0),
                BaseImage = NonEmpty(J.Str(raw, "baseImage")),
                Idle = SpriteTf.Parse(J.Raw(raw, "idleTransform")),
                OnPress = J.Str(raw, "activation") == "onPress",
                PressMs = Math.Max(1, J.Num(raw, "pressDurationMs", 300)),
                TransitionMs = Math.Max(0, J.Num(raw, "transitionMs", 0)),
                Ease = Easing.Parse(J.Str(raw, "transitionEasing", "cubic-bezier(0.4, 0, 0.2, 1)")),
            };
            var pv = J.Raw(raw, "pivot");
            if (pv != null) { s.PivotX = Css.Clamp01(J.Num(pv, "x", 0.5f)); s.PivotY = Css.Clamp01(J.Num(pv, "y", 0.5f)); }
            var rn = J.Raw(raw, "referenceNaturalSize");
            if (rn != null && J.Str(rn, "source") == s.BaseImage && s.BaseImage != null)
            {
                s.RefW = J.Num(rn, "width", 0);
                s.RefH = J.Num(rn, "height", 0);
            }
            var poses = J.Arr(raw, "poses");
            if (poses != null)
                foreach (var po in poses)
                {
                    var p = new SpritePose
                    {
                        Id = J.Str(po, "poseId", ""),
                        Tf = SpriteTf.Parse(J.Raw(po, "transform")),
                        ImageOverride = NonEmpty(J.Str(po, "imageOverride")),
                    };
                    var tr = J.Arr(po, "triggers");
                    if (tr != null) foreach (var t in tr) { var ts = t as string; if (ts != null && !p.Triggers.Contains(ts)) p.Triggers.Add(ts); }
                    p.Triggers.Sort(StringComparer.Ordinal);
                    var ppv = J.Raw(po, "pivot");
                    if (ppv != null) { p.PivotX = Css.Clamp01(J.Num(ppv, "x", 0.5f)); p.PivotY = Css.Clamp01(J.Num(ppv, "y", 0.5f)); }
                    var m = J.Raw(po, "imageOverrideMetrics");
                    if (m != null && p.ImageOverride != null && J.Str(m, "source") == p.ImageOverride)
                    {
                        p.NatW = J.Num(m, "width", 0);
                        p.NatH = J.Num(m, "height", 0);
                    }
                    s.Poses.Add(p);
                }
            s.Prepare();
            return s;
        }

        void Prepare()
        {
            var sorted = new List<SpritePose>(Poses);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var seen = new HashSet<string>();
            var covered = new HashSet<string>();
            foreach (var p in sorted)
            {
                foreach (var t in p.Triggers) if (seen.Add(t)) allTriggers.Add(t);
                string key = string.Join("\n", p.Triggers.ToArray());
                if (!exact.ContainsKey(key)) exact[key] = p;
                if (p.Triggers.Count == 1 && covered.Add(p.Triggers[0]))
                    singles.Add(new KeyValuePair<string, SpritePose>(p.Triggers[0], p));
            }
        }

        public IEnumerable<string> Triggers { get { return allTriggers; } }

        public sealed class Target
        {
            public SpriteTf Tf;
            public string Image;
            public float NatW, NatH;   // 0 = 모름 (상자 크기로)
            public float PivotX, PivotY;
        }

        Target Idle0()
        {
            return new Target { Tf = Idle, Image = BaseImage, NatW = RefW, NatH = RefH, PivotX = PivotX, PivotY = PivotY };
        }

        Target FromPose(SpritePose p)
        {
            var t = new Target { Tf = p.Tf, PivotX = p.PivotX ?? PivotX, PivotY = p.PivotY ?? PivotY };
            if (p.ImageOverride == null) { t.Image = BaseImage; t.NatW = RefW; t.NatH = RefH; }
            else { t.Image = p.ImageOverride; t.NatW = p.NatW; t.NatH = p.NatH; }
            return t;
        }

        /// <summary>눌린 키 칸 id들로 지금 자세를 골라요.</summary>
        public Target Resolve(HashSet<string> pressedIds)
        {
            var active = new List<string>();
            foreach (var t in allTriggers) if (pressedIds.Contains(t)) active.Add(t);
            if (active.Count == 0) return Idle0();
            active.Sort(StringComparer.Ordinal);
            SpritePose ex;
            if (exact.TryGetValue(string.Join("\n", active.ToArray()), out ex)) return FromPose(ex);
            var hits = new List<SpritePose>();
            foreach (var kv in singles) if (active.Contains(kv.Key)) hits.Add(kv.Value);
            if (hits.Count == 0) return Idle0();
            if (hits.Count == 1) return FromPose(hits[0]);
            // 여러 단일 포즈의 평균 (회전은 원형 평균)
            float sx = 0, sy = 0, ss = 0, sin = 0, cos = 0;
            foreach (var p in hits)
            {
                sx += p.Tf.X; sy += p.Tf.Y; ss += p.Tf.Scale;
                double r = p.Tf.Rotation * Math.PI / 180.0;
                sin += (float)Math.Sin(r); cos += (float)Math.Cos(r);
            }
            int n = hits.Count;
            float len = (float)Math.Sqrt(sin * sin + cos * cos) / n;
            float rot = len < 1e-9f ? hits[0].Tf.Rotation : Math.Max(-180f, Math.Min(180f, (float)(Math.Atan2(sin, cos) * 180.0 / Math.PI)));
            var result = Idle0();
            foreach (var p in hits) if (p.ImageOverride != null) { result = FromPose(p); break; }
            result.Tf = new SpriteTf { X = sx / n, Y = sy / n, Rotation = rot, Scale = ss / n };
            return result;
        }

        /// <summary>이미지 상자 (스프라이트 상자 기준 좌표).</summary>
        public void Place(Target t, out float rx, out float ry, out float rw, out float rh)
        {
            float ax = PivotX * W, ay = PivotY * H; // 축은 스프라이트 기준점
            if (RefW > 0 && RefH > 0 && t.NatW > 0 && t.NatH > 0)
            {
                rw = t.NatW * (W / RefW);
                rh = t.NatH * (H / RefH);
            }
            else { rw = W; rh = H; }
            rx = ax - t.PivotX * rw;
            ry = ay - t.PivotY * rh;
        }

        public float MaxScale()
        {
            float m = Idle.Scale;
            foreach (var p in Poses) m = Math.Max(m, p.Tf.Scale);
            return m;
        }
    }

    /// <summary>스프라이트 하나의 움직임 상태.</summary>
    public sealed class SpriteRuntime
    {
        public SpriteDef Def;
        public SpriteDef.Target Current;     // 지금 보이는 이미지·배치
        public readonly SpriteDef.Target IdleTarget; // 아무것도 안 눌렀을 때 (편집 캔버스)
        SpriteTf from, to;
        double animStart = -1;
        float animMs;
        bool oneShot;
        public readonly List<string> TriggerIds = new List<string>();

        public SpriteRuntime(SpriteDef def)
        {
            Def = def;
            Current = def.Resolve(new HashSet<string>());
            IdleTarget = Current;
            from = to = Current.Tf;
            TriggerIds.AddRange(def.Triggers);
        }

        /// <summary>whileHeld: 눌린 상태가 바뀌었을 때.</summary>
        public void OnHeldChanged(HashSet<string> pressed, double t, double now)
        {
            if (Def.OnPress) return;
            var target = Def.Resolve(pressed);
            var cur = TfAt(now);
            Current = target;
            from = cur;
            to = target.Tf;
            animStart = t;
            animMs = Def.TransitionMs;
            oneShot = false;
        }

        /// <summary>onPress: 트리거 키를 누른 순간.</summary>
        public void OnPressEdge(HashSet<string> pressed, double t)
        {
            if (!Def.OnPress) return;
            var target = Def.Resolve(pressed);
            Current = target;
            from = target.Tf;
            to = Def.Idle;
            animStart = t;
            animMs = Def.PressMs;
            oneShot = true;
        }

        public SpriteTf TfAt(double now)
        {
            if (animStart < 0) return to;
            if (animMs <= 0) { Finish(); return to; }
            float x = (float)((now - animStart) * 1000.0 / animMs);
            if (x >= 1) { Finish(); return to; }
            return SpriteTf.Lerp(from, to, Def.Ease.Eval(Math.Max(0, x)));
        }

        /// <summary>움직임이 끝나 가만히 있는지.</summary>
        public bool Still { get { return animStart < 0; } }

        void Finish()
        {
            animStart = -1;
            if (oneShot)
            {
                oneShot = false;
                Current = Def.Resolve(new HashSet<string>()); // 기본 이미지로 복원
            }
        }
    }
}
