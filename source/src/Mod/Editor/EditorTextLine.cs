// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>글자·숫자 테두리 (이 모드 전용: textOutline / counter.textOutline, 눌렀을 때는 activeTextOutline / counter.active.textOutline).</summary>
    public sealed partial class EditorWindow
    {
        static Dictionary<string, object> TextLineDefaults() { return new Dictionary<string, object> { { "enabled", false }, { "color", "rgba(0, 0, 0, 1)" }, { "width", 2.0 } }; }

        /// <summary>지금 상태에서 보이는 테두리 설정. 없으면 null.</summary>
        Dictionary<string, object> TextLineR(Dictionary<string, object> el, bool counter)
        {
            return counter ? J.Obj(CounterR(el), "textOutline") : J.Obj(el, TextKey(el, "textOutline"));
        }

        /// <summary>고칠 자리. 눌렀을 때 것이 없으면 누르기 전 것을 복사해서 시작해요.</summary>
        Dictionary<string, object> TextLineW(Dictionary<string, object> el, bool counter)
        {
            var owner = counter ? CounterW(el) : el; string key = counter || !TextAct ? "textOutline" : KeyStyle.ActiveName("textOutline");
            var o = J.Obj(owner, key);
            if (o != null) return o;
            var from = TextLineR(el, counter);
            o = from != null ? Json.Parse(Json.Write(from)) as Dictionary<string, object> : TextLineDefaults();
            owner[key] = o;
            return o;
        }

        void AddTextLine(List<Row> rows, Dictionary<string, object> el, bool counter)
        {
            var now = TextLineR(el, counter);
            bool on = now != null && J.Bool(now, "enabled", true);
            rows.Add(new Row
            {
                Kind = RK.Toggle, Label = counter ? "숫자 테두리" : "글자 테두리", GetB = () => on,
                SetB = v => { TextLineW(el, counter)["enabled"] = v; Changed(); },
            });
            if (!on) return;
            rows.Add(new Row
            {
                Kind = RK.ColorRow, Label = "테두리 색",
                Acc = _ => CAcc.CustomG(
                    () => Css.ParseOr(J.Str(TextLineR(el, counter), "color"), new RGBA(0, 0, 0, 1)),
                    c => { var o = TextLineW(el, counter); o["color"] = ColorString(c); o.Remove("gradient"); Changed(); },
                    () => DMNoteKeyViewer.Core.Gradient.Parse(J.Raw(TextLineR(el, counter), "gradient")),
                    g => { var o = TextLineW(el, counter); o["gradient"] = GradToJson(g); o["color"] = ColorString(g.Stops[0].Color); Changed(); }),
            });
            rows.Add(new Row
            {
                Kind = RK.Number, Id = (counter ? "ctl" : "tl") + (TextAct ? "a" : ""), Label = "테두리 두께", Suffix = "px",
                GetN = () => J.Num(TextLineR(el, counter), "width", 2),
                SetN = v => { TextLineW(el, counter)["width"] = System.Math.Round(Mathf.Clamp(v, 0, LineSpec.MaxWidth), 1); Changed(); },
            });
        }
    }
}
