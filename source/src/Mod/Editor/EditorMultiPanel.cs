// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 여러 개 골랐을 때 속성 패널 (DM Note "다중 선택"):
    /// 키 매핑 (Mixed / 클릭하여 설정) · 매핑 상세, 정렬(아이콘 6개)·분배(2개)·간격·크기·회전.
    /// 값이 서로 다르면 Mixed로 보여주고, 바꾸면 고른 것 모두에 적용해요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        List<Dictionary<string, object>> SelEls()
        {
            var l = new List<Dictionary<string, object>>();
            foreach (var e in sel) { var el = ElAt(e); if (el != null) l.Add(el); }
            return l;
        }

        List<int> SelKeyIndices()
        {
            var l = new List<int>();
            foreach (var e in sel) if (KindOf(e) == 0) l.Add(IndexOf(e));
            return l;
        }

        /// <summary>모두 같으면 그 값, 다르면 NaN.</summary>
        float Common(string key, float def)
        {
            float v = float.NaN; bool first = true;
            foreach (var el in SelEls())
            {
                float x = J.Num(el, key, def);
                if (first) { v = x; first = false; }
                else if (Mathf.Abs(x - v) > 0.05f) return float.NaN;
            }
            return v;
        }

        static string FmtM(float v, string suffix = "") { return float.IsNaN(v) ? "Mixed" : Fmt(v) + suffix; }

        void SetAll(string key, double v)
        {
            foreach (var el in SelEls()) el[key] = v;
            Changed(false);
        }

        /// <summary>키 매핑이 모두 같으면 그 이름, 아니면 null.</summary>
        string CommonMapping()
        {
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null) return null;
            string v = null; bool first = true;
            foreach (int i in SelKeyIndices())
            {
                string s = i < keys.Count ? Json.Write(keys[i]) : "";
                if (first) { v = s; first = false; }
                else if (s != v) return null;
            }
            return first ? null : v;
        }

        // ── 간격: 큰 쪽 방향(가로/세로)으로 정렬한 순서의 사이 간격 ──
        bool GapAxisH()
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var el in SelEls())
            {
                float cx = J.Num(el, "dx", 0) + J.Num(el, "width", 60) / 2, cy = J.Num(el, "dy", 0) + J.Num(el, "height", 60) / 2;
                minX = Mathf.Min(minX, cx); maxX = Mathf.Max(maxX, cx); minY = Mathf.Min(minY, cy); maxY = Mathf.Max(maxY, cy);
            }
            return maxX - minX >= maxY - minY;
        }

        List<Dictionary<string, object>> SortedAlong(bool hz)
        {
            var items = SelEls();
            items.Sort((a, b) => (hz ? J.Num(a, "dx", 0) : J.Num(a, "dy", 0)).CompareTo(hz ? J.Num(b, "dx", 0) : J.Num(b, "dy", 0)));
            return items;
        }

        float CurrentGap()
        {
            bool hz = GapAxisH();
            var items = SortedAlong(hz);
            if (items.Count < 2) return float.NaN;
            float g = float.NaN;
            for (int i = 1; i < items.Count; i++)
            {
                var a = items[i - 1]; var b = items[i];
                float d = hz ? J.Num(b, "dx", 0) - (J.Num(a, "dx", 0) + J.Num(a, "width", 60)) : J.Num(b, "dy", 0) - (J.Num(a, "dy", 0) + J.Num(a, "height", 60));
                if (i == 1) g = d;
                else if (Mathf.Abs(d - g) > 0.5f) return float.NaN;
            }
            return g;
        }

        void SetGap(float gap)
        {
            bool hz = GapAxisH();
            var items = SortedAlong(hz);
            if (items.Count < 2) return;
            float pos = hz ? J.Num(items[0], "dx", 0) : J.Num(items[0], "dy", 0);
            foreach (var el in items)
            {
                el[hz ? "dx" : "dy"] = Round(pos);
                pos += (hz ? J.Num(el, "width", 60) : J.Num(el, "height", 60)) + gap;
            }
            Changed(false);
        }

        /// <summary>여러 개 선택: 매핑 카드 + 배치 카드. 키 탭이 아니면 배치 카드만.</summary>
        void BuildMultiCards(List<CardDef> cards, bool keyTab)
        {
            if (keyTab && SelKeyIndices().Count > 0)
            {
                var map = new CardDef();
                map.Rows.Add(new Row { Kind = RK.KeyMap, Label = "키 매핑", Id = "multi" });
                map.Rows.Add(SubBtn("매핑 상세", SubPop.Mapping));
                if (SelKeyIndices().Count > 1) map.Rows.Add(new Row { Kind = RK.Button, Label = "일괄 이미지", Suffix = FilePicker.IsOpen ? "고르는 중…" : "추가", Click = () => PickBatchImage(SelKeyEls()) });
                cards.Add(map);
            }
            var c = new CardDef();
            c.Rows.Add(new Row { Kind = RK.AlignIcons, Label = "정렬", Id = "align" });
            c.Rows.Add(new Row { Kind = RK.AlignIcons, Label = "분배", Id = "dist" });
            c.Rows.Add(new Row
            {
                Kind = RK.Number, Id = "mgap", Label = "간격", Suffix = "px",
                GetN = CurrentGap, SetN = v => SetGap(v),
            });
            c.Rows.Add(new Row
            {
                Kind = RK.XY, Id = "msize", Label = "크기", Suffix = "WH",
                GetN = () => Common("width", 60), SetN = v => SetAll("width", Round(Mathf.Max(1, v))),
                GetN2 = () => Common("height", 60), SetN2 = v => SetAll("height", Round(Mathf.Max(1, v))),
            });
            var rot = new Row
            {
                Kind = RK.Number, Id = "mrot", Label = "회전", Suffix = "°", IconName = "angle",
                GetN = () => Common("rotation", 0), SetN = v => SetAll("rotation", Round(Mathf.Clamp(v, -360, 360))),
            };
            c.Rows.Add(rot);
            cards.Add(c);
        }

        static readonly string[] AlignIds = { "l", "ch", "r", "t", "cv", "b" };
        static readonly string[] AlignIcons = { "al-l", "al-ch", "al-r", "al-t", "al-cv", "al-b" };

        void DrawAlignIcons(Row row, float x, float y, float w)
        {
            float right = x + w - 10;
            float bs = 20, gap = 2;
            if (row.Id == "align")
            {
                for (int g = 0; g < 2; g++)
                {
                    float gx = right - (2 - g) * (3 * bs + 2 * gap + 8) + (g == 1 ? 6 : 0);
                    Ui.Box(Ui.R(gx - 3, y + 5, 3 * bs + 2 * gap + 6, 22), Ui.Pill, 6);
                    for (int i = 0; i < 3; i++)
                    {
                        int k = g * 3 + i;
                        var r = Ui.R(gx + i * (bs + gap), y + 6, bs, 20);
                        if (Ui.Hover(r)) Ui.Box(r, Ui.Hex("#3a3a3e"), 5);
                        Ui.IconAt(Ui.R(gx + i * (bs + gap) + 3, y + 9, 14, 14), AlignIcons[k], Ui.Icon);
                        if (Ui.Click(r)) Align(AlignIds[k]);
                    }
                }
            }
            else
            {
                bool can = sel.Count >= 3;
                float gx = right - (2 * bs + gap) - 3;
                Ui.Box(Ui.R(gx - 3, y + 5, 2 * bs + gap + 6, 22), Ui.Pill, 6);
                for (int i = 0; i < 2; i++)
                {
                    var r = Ui.R(gx + i * (bs + gap), y + 6, bs, 20);
                    if (can && Ui.Hover(r)) Ui.Box(r, Ui.Hex("#3a3a3e"), 5);
                    Ui.IconAt(Ui.R(gx + i * (bs + gap) + 3, y + 9, 14, 14), i == 0 ? "dist-h" : "dist-v", can ? Ui.Icon : Ui.Hex("#5a5a5e"));
                    if (Ui.Click(r)) { if (can) Align(i == 0 ? "dh" : "dv"); else Toast("분배는 3개 이상 골라야 해요"); }
                }
            }
        }

        /// <summary>여러 개 키 매핑 줄: 같으면 이름, 다르면 Mixed + [클릭하여 설정].</summary>
        void DrawMultiKeyMap(float right, float y)
        {
            string common = CommonMapping();
            string shown;
            if (capturing && !captureAppend && captureCb == null) shown = "키 입력…";
            else shown = "클릭하여 설정";
            float tw = Ui.TextWidth(shown, 12, true) + 14;
            var r = Ui.R(right - tw, y + 5, tw, 22);
            bool cap = capturing && !captureAppend && captureCb == null;
            Ui.Box(r, cap ? Ui.Hex("#3a2f5c") : (Ui.Hover(r) ? Ui.PillHover : Ui.Pill), 6, cap ? Ui.Accent : (Color?)null, cap ? 1 : 0);
            Ui.Text(r, shown, 12, Ui.Value, TextAnchor.MiddleCenter, true);
            string label = "Mixed";
            if (common != null)
            {
                var o = Json.Parse(common);
                var s = o as string;
                if (s != null) label = s.Trim().Length > 0 ? KeyLabels.Display(s.Trim().ToUpperInvariant()) : "빈 키";
                else { var m = J.Arr(o, "keys"); label = m != null && m.Count > 0 ? Loc.F("{0} 외 {1}", KeyLabels.Display(Convert.ToString(m[0]).ToUpperInvariant()), m.Count - 1) : "빈 키"; }
            }
            // 기울임 글꼴은 쓰지 않아요: 같은 글꼴에 스타일을 바꿔 가며 그리면 글자 그림이 매 프레임 다시 만들어져 한글이 사라져요
            Ui.TextFit(Ui.R(right - tw - 90, y, 84, 32), label, 12, common == null ? Ui.Hex("#6c6c72") : Ui.Dim, TextAnchor.MiddleRight);
            if (Ui.Click(r)) { if (cap) CancelCapture(); else StartCapture(); }
        }
    }
}
