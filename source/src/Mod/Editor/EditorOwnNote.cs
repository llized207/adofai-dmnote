// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 노트 탭 → 이 키만 따로: 노트 속도·트랙 높이·페이드 같은 탭 노트 설정을 키마다 따로 정해요.
    /// 안 건드린 값은 탭 설정을 그대로 따라가요. 여러 키를 골랐으면 같이 바뀌어요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        CardDef OwnNoteCard(Dictionary<string, object> el)
        {
            var c = new CardDef();
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "이 키만 노트 설정 따로", GetB = () => NoteSettings.Own(el),
                SetB = v => { if (v) el["noteOwn"] = true; else el.Remove("noteOwn"); Changed(); Toast(v ? "안 바꾼 값은 탭 노트 설정을 따라가요" : "탭 노트 설정을 써요"); },
            });
            if (!NoteSettings.Own(el)) return c;
            var tab = ov.CurrentPreset.NotesFor(Tab);
            if (settings.SpeedOverride) tab = tab.WithSpeed(settings.NoteSpeed);
            c.Rows.Add(Num("on1", "노트 속도", "noteSpeed", tab.Speed, "", el, 70, 9999));
            c.Rows.Add(Num("on2", "트랙 높이", "noteTrackHeight", tab.TrackHeight, "px", el, 20, 2000));
            c.Rows.Add(Tog("노트 거꾸로", "noteReverse", tab.Reverse, el));
            if (J.Bool(el, "noteReverse", tab.Reverse))
            {
                c.Rows.Add(Num("on3r", "위쪽 페이드", "noteReverseFadeTop", tab.ReverseFadeTopPx, "px", el, 0, 500));
                c.Rows.Add(Num("on7r", "아래쪽 페이드", "noteReverseFadeBottom", tab.ReverseFadeBottomPx, "px", el, 0, 500));
            }
            else
            {
                c.Rows.Add(Num("on3", "위쪽 페이드", "noteFadeTop", tab.FadeTopPx, "px", el, 0, 500));
                c.Rows.Add(Num("on7", "아래쪽 페이드", "noteFadeBottom", tab.FadeBottomPx, "px", el, 0, 500));
            }
            c.Rows.Add(Tog("단노트 길이 일관성 유지", "noteDelayed", tab.DelayedNote, el));
            if (J.Bool(el, "noteDelayed", tab.DelayedNote))
            {
                c.Rows.Add(Num("on4", "단노트 최소 길이", "noteShortMin", tab.ShortNoteMinLengthPx, "px", el, 1, 9999));
                c.Rows.Add(Num("on5", "단노트 구분 시간", "noteShortThreshold", tab.ShortNoteThresholdMs, "ms", el, 0, 2000));
            }
            c.Rows.Add(Num("on6", "키 표시 지연", "noteKeyDelay", tab.KeyDisplayDelayMs, "ms", el, 0, 30000));
            c.Rows.Add(new Row
            {
                Kind = RK.Button, Label = "탭 설정과 같게", Suffix = "초기화",
                Click = () => { foreach (var n in NoteSettings.KeyNames.Keys) el.Remove(n); Changed(); Toast("탭 노트 설정 값으로 되돌렸어요"); },
            });
            return c;
        }
    }
}
