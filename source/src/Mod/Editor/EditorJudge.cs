// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Globalization;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>키마다 판정 색 켜기·불투명도 (judgeColor, judgeOpacity), 초정확 따로 보이기 (judgeExact). 색은 정해져 있어요 (Core/Judge.cs).</summary>
    public sealed partial class EditorWindow
    {
        int judgePreview = -1; // 캔버스에서 보여줄 판정 색 (-1 안 함)

        CardDef JudgeCard(Dictionary<string, object> el)
        {
            var c = new CardDef();
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "판정 색", GetB = () => KeyStyle.JudgeOn(el),
                SetB = v => { el["judgeColor"] = v; Changed(); if (v && JudgeHook.Status.Length > 0) Toast(JudgeHook.Status); else if (v) Toast("플레이할 때 눌린 색이 판정에 따라 바뀌어요"); },
            });
            if (!KeyStyle.JudgeOn(el)) return c;
            c.Rows.Add(new Row
            {
                Kind = RK.Number, Id = "judgeop", Label = "판정 색 불투명도", Suffix = "%",
                GetN = () => KeyStyle.JudgeOpacity(el), SetN = v => { el["judgeOpacity"] = Round(Mathf.Clamp(v, 0, 100)); Changed(); },
            });
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "초정확 하얀색", GetB = () => KeyStyle.ExactOn(el),
                SetB = v => { el["judgeExact"] = v; if (!v && judgePreview == Judge.Exact) judgePreview = Judge.Good; Changed(); Toast(v ? "초정확이면 하얀색으로 보여요" : "초정확도 정확과 같은 초록색으로 보여요"); },
            });
            var opts = Opts("안 함", "-1", "초정확", "5", "정확", "0", "빠름 · 느림", "1", "빠름! · 느림!", "2", "너무 빠름 · 너무 느림", "3", "과부하 · 놓침", "4");
            if (!KeyStyle.ExactOn(el)) opts.RemoveAt(1);
            c.Rows.Add(new Row
            {
                Kind = RK.Dropdown, Label = "색 미리보기",
                Options = opts,
                GetS = () => judgePreview.ToString(CultureInfo.InvariantCulture), SetS = v => judgePreview = int.Parse(v, CultureInfo.InvariantCulture),
            });
            return c;
        }
    }
}
