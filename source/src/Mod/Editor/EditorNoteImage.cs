// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 노트 이미지 설정 창 (노트 탭 → 노트 이미지). 열려 있는 동안 캔버스에서 고른 키의 노트가 계속 올라와서
    /// 어떻게 보이는지 바로 볼 수 있어요. 키를 여러 개 골랐으면 모두에 같이 들어가요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        readonly HashSet<int> noteDemoKeys = new HashSet<int>();

        /// <summary>
        /// 견본 노트가 계속 올라오게 할 키: 노트 탭(이나 노트 이미지 창, 노트가 나온 검색 결과)을 보는 동안 고른 키,
        /// 아래 막대의 노트 설정을 연 동안은 고른 키 (없으면 전부). 아니면 null.
        /// </summary>
        HashSet<int> NoteDemo(Scene sc)
        {
            bool all = pop == Pop.NoteSettings, tab = selKind == 0 && panelOpen && !layerPage && !fontPage && (Finding ? findNote : propTab == 1);
            if (!all && !tab && !(sub == SubPop.NoteImage && selKind == 0 && panelOpen)) return null;
            if (On3D || sc.LiveMoved || sc.OffKind >= 0 || sc.OffMany != null) return null; // 끌어서 옮기는 동안은 노트가 못 따라오니 잠깐 숨겨요
            noteDemoKeys.Clear();
            foreach (var se in Selected()) if (KindOf(se) == 0) noteDemoKeys.Add(IndexOf(se));
            if (all && noteDemoKeys.Count == 0) foreach (var k in sc.Layout.Keys) noteDemoKeys.Add(k.Index);
            return noteDemoKeys;
        }

        static bool NoteStretch(Dictionary<string, object> el) { return J.Str(el, "noteImageMode", "one") == "stretch"; }

        float NoteImageHeight()
        {
            var el = El();
            if (string.IsNullOrEmpty(J.Str(el, "noteImage"))) return 10 + 88 + 10;
            return 10 + 88 + 8 + (NoteStretch(el) ? 1 : 2) * RowNum + 2 * RowPlain + 8 + 6 + 16 + 8;
        }

        void DrawNoteImage(Dictionary<string, object> el, float x, float y, float w)
        {
            float cw = w - 20;
            string rf = J.Str(el, "noteImage"); bool has = !string.IsNullOrEmpty(rf);
            var pv = Ui.R(x + 10, y + 10, cw, 88);
            DrawPreviewBox(pv, rf, "눌러서 이미지 고르기");
            if (has)
            {
                var clr = Ui.R(x + 10 + cw - 24, y + 14, 20, 20);
                Ui.Box(clr, new Color(0, 0, 0, 0.6f), 10);
                Ui.IconAt(Ui.R(x + 10 + cw - 20, y + 18, 12, 12), "close", Color.white);
                if (Ui.Click(clr)) { CommitEditIfAny(); el.Remove("noteImage"); Changed(); Toast("이미지를 지웠어요"); return; }
            }
            if (Ui.Click(pv)) PickNoteImage();
            if (!has) return;

            string mode = J.Str(el, "noteImageMode", "one");
            var rows = new List<Row>
            {
                new Row
                {
                    Kind = RK.Dropdown, Label = "방식", Options = Opts("한 장", "one", "반복", "repeat", "늘리기", "stretch"),
                    GetS = () => J.Str(el, "noteImageMode", "one"), SetS = v => { el["noteImageMode"] = v; Changed(); },
                },
            };
            if (mode != "stretch") rows.Add(Num("nimgs", "크기", "noteImageSize", 100, "%", el, 10, 1000));
            rows.Add(Num("nimgo", "불투명도", "noteImageOpacity", 100, "%", el, 0, 100));
            rows.Add(Tog("노트 색 보이기", "noteImageBar", true, el));
            float ry = y + 10 + 88 + 8;
            Ui.Box(Ui.R(x + 10, ry, cw, RowsH(rows)), Ui.Card, 9);
            float cy = ry + 4;
            foreach (var r in rows) { DrawRow(r, x + 10, cy, cw, el); cy += RowH(r); }
            Ui.TextShrink(Ui.R(x + 12, cy + 10, cw - 4, 16), mode == "repeat" ? "노트 길이만큼 이미지가 이어져요" : mode == "stretch" ? "노트 길이에 맞춰 늘어나요" : "노트마다 한 장이 통째로 올라가요", 10.5f, 8, Ui.Dim);
        }

        void PickNoteImage()
        {
            CommitEditIfAny();
            int kind = selKind, index = selIndex;
            PickImageFile((reference, iw, ih) =>
            {
                var el = El();
                if (el == null || selKind != kind || selIndex != index) return; // 고르는 사이에 다른 걸 골랐으면
                el["noteImage"] = reference;
                if (!J.Bool(el, "noteEffectEnabled", true)) el["noteEffectEnabled"] = true; // 노트가 꺼져 있으면 안 보여서
                Changed();
            });
        }
    }
}
