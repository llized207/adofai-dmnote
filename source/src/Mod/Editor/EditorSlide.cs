// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 숫자 칸 밑 슬라이더. 끄는 동안 값은 굽는 스레드가 쉬는 틈에만 적용해요
    /// (굽는 중에 프리셋을 건드리지 않게 + 끄는 동안에도 바뀌는 게 보이게).
    /// </summary>
    public sealed partial class EditorWindow
    {
        const float RowPlain = 32, RowNum = 46, RowXY = 62;

        static float RowH(Row row) { return row.Kind == RK.Number ? RowNum : row.Kind == RK.XY ? RowXY : RowPlain; }

        static float RowsH(IList<Row> rows)
        {
            float h = 8;
            for (int i = 0; i < rows.Count; i++) h += RowH(rows[i]);
            return h;
        }

        string slId;            // 지금 끄는 (또는 놓았지만 아직 적용 못 한) 슬라이더
        SlideRange slRange;     // 끄는 동안은 범위를 고정해요
        float slT, slMouse, slWidth, slVal;
        bool slDirty, slUp, slOnRelease;
        Action<float> slSet;
        object slEl;
        float slNext, slUpAt;

        /// <summary>끄는 중이면 그 값, 아니면 저장된 값.</summary>
        float SlideNow(string id, float saved) { return slId == id ? slVal : saved; }

        void SlideStop() { slId = null; slSet = null; slEl = null; slDirty = false; }

        /// <summary>창을 그리기 전에 한 번: 끌기는 스크롤 영역 밖으로 나가도 이어져야 해서 여기서 받아요.</summary>
        void SlideInput(Event e)
        {
            if (slId == null) return;
            if (!ReferenceEquals(slEl, El())) { SlideStop(); return; }
            if (!slUp && e.rawType == EventType.MouseDrag)
            {
                float mx = GUIUtility.GUIToScreenPoint(e.mousePosition).x;
                slT += (mx - slMouse) / slWidth * (e.shift ? 0.1f : 1f); // Shift: 천천히
                slMouse = mx;
                SlideTo(e.shift);
                e.Use();
            }
            else if (!slUp && e.rawType == EventType.MouseUp)
            {
                slUp = true; slUpAt = Time.unscaledTime;
                e.Use();
            }
            else if (e.type == EventType.Repaint) SlideApply(false);
        }

        void SlideTo(bool fine)
        {
            float t = Mathf.Clamp01(slT), v = slRange.At(t, fine);
            if (!fine && slRange.Lo < 0 && slRange.Hi > 0 && Mathf.Abs(t - slRange.T(0)) * slWidth < 3 * K) v = 0; // 0에는 살짝 붙어요
            if (v == slVal) return;
            slVal = v; slDirty = true;
        }

        void SlideApply(bool force)
        {
            float now = Time.unscaledTime;
            if (slDirty && (slUp || !slOnRelease))
            {
                if (!force && !(slUp && now - slUpAt > 1f) && (ov.EditBusy || now < slNext)) return;
                slDirty = false;
                slNext = now + 0.05f;
                slSet(slVal);
                ov.HurryRebake();
            }
            if (slUp && !slDirty) SlideStop();
        }

        /// <summary>막대 하나. x, w는 막대 길이, cy는 가운데 높이.</summary>
        void SlideBar(string id, float x, float cy, float w, float v, SlideRange range, Action<float> set, bool onRelease = false)
        {
            var e = Event.current;
            bool on = slId == id;
            if (on) { slSet = set; range = slRange; } else range = range.Fit(v);
            var bar = Ui.R(x, cy - 2, w, 4);
            float t = range.T(v), z = range.Lo < 0 && range.Hi > 0 ? range.T(0) : 0;
            if (e.type == EventType.Repaint)
            {
                var hit = new Rect(bar.x - 6 * K, bar.center.y - 7 * K, bar.width + 12 * K, 14 * K);
                bool hot = on && !slUp || slId == null && !Ui.Blocked && hit.Contains(e.mousePosition);
                Ui.Box(bar, Ui.Pill, 2);
                float a = Mathf.Min(t, z) * bar.width, b = Mathf.Max(t, z) * bar.width;
                if (!float.IsNaN(v))
                {
                    if (b - a > 1) Ui.Box(new Rect(bar.x + a, bar.y, b - a, bar.height), Ui.Accent, 2);
                    float d = (hot ? 12 : 10) * K;
                    Ui.Box(new Rect(bar.x + bar.width * t - d / 2, bar.center.y - d / 2, d, d), hot ? Color.white : Ui.Value, hot ? 6 : 5);
                }
                return;
            }
            if (Ui.Blocked || e.type != EventType.MouseDown || e.button != 0) return;
            if (!new Rect(bar.x - 6 * K, bar.center.y - 7 * K, bar.width + 12 * K, 14 * K).Contains(e.mousePosition)) return;
            CommitEditIfAny();
            if (slId != null) SlideApply(true); // 바로 전에 놓은 것부터
            slId = id; slRange = range; slSet = set; slEl = El(); slOnRelease = onRelease;
            slVal = v; slDirty = false; slUp = false; slNext = 0;
            slWidth = Mathf.Max(1, bar.width);
            slMouse = GUIUtility.GUIToScreenPoint(e.mousePosition).x;
            slT = t;
            // 손잡이를 잡으면 값이 안 튀고, 막대를 누르면 그 자리로
            if (float.IsNaN(v) || Mathf.Abs(e.mousePosition.x - (bar.x + bar.width * t)) > 7 * K) { slT = (e.mousePosition.x - bar.x) / bar.width; SlideTo(false); }
            e.Use();
        }

        SlideRange RangeFor(Row row, bool second)
        {
            if (row.HasRange) return row.Range;
            if (row.Id == "pos") return PosRange(second);
            SlideRange r;
            SlideRange.Find(row.Id, out r);
            return r;
        }

        /// <summary>위치 슬라이더: 지금 탭에 있는 요소들이 놓인 곳 + 여유. Y는 보이는 대로 위가 플러스.</summary>
        SlideRange PosRange(bool y)
        {
            float lo = 0, hi = 0; bool any = false;
            for (int k = 0; k < KindCount; k++)
            {
                var l = ElemList(k);
                if (l == null) continue;
                foreach (var o in l)
                {
                    float a = J.Num(o, y ? "dy" : "dx", 0), b = a + J.Num(o, y ? "height" : "width", 60);
                    if (!any) { lo = a; hi = b; any = true; } else { lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, b); }
                }
            }
            lo = Mathf.Floor((lo - 100) / 100) * 100; hi = Mathf.Ceil((hi + 100) / 100) * 100;
            return new SlideRange(y ? -hi : lo, y ? -lo : hi) { Curve = false };
        }

        /// <summary>영상 길이 (아직 안 열렸으면 60초로).</summary>
        static SlideRange VideoRange(Dictionary<string, object> el)
        {
            float len = VideoManager.Seconds(CamRef.From(el));
            return new SlideRange(0, len > 0 ? Mathf.Ceil(len) : 60) { Curve = false };
        }
    }
}
