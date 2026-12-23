// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>빈 곳을 왼쪽으로 끌면 상자로 여러 개 고르기. 상자에 조금이라도 걸치면 골라져요.</summary>
    public sealed partial class EditorWindow
    {
        Vector2 marqueeA, marqueeB;                 // 원래 좌표 (화면 이동 전)
        readonly HashSet<int> marqueeBase = new HashSet<int>();

        Rect MarqueeRect()
        {
            return Rect.MinMaxRect(Mathf.Min(marqueeA.x, marqueeB.x), Mathf.Min(marqueeA.y, marqueeB.y),
                                   Mathf.Max(marqueeA.x, marqueeB.x), Mathf.Max(marqueeA.y, marqueeB.y));
        }

        void MarqueeSelect()
        {
            var r = MarqueeRect();
            var sc = Sc;
            var pick = new List<int>(marqueeBase);
            foreach (var el in elems)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                RotBounds(el.X + sc.Layout.OffsetX, el.Y + sc.Layout.OffsetY, el.W, el.H, el.Rotation, ref minX, ref minY, ref maxX, ref maxY);
                if (maxX < r.xMin || minX > r.xMax || maxY < r.yMin || minY > r.yMax) continue;
                int enc = Enc(el.Kind, el.Index);
                if (LockedAt(enc)) continue;
                if (!pick.Contains(enc)) pick.Add(enc);
            }
            if (pick.Count == 0) { selKind = -1; sel.Clear(); return; }
            int keep = selKind >= 0 && pick.Contains(Enc(selKind, selIndex)) ? Enc(selKind, selIndex) : pick[0];
            SelectSingle(KindOf(keep), IndexOf(keep));
            foreach (var p in pick) sel.Add(p);
        }

        void DrawMarquee()
        {
            if (drag != DragMode.Marquee || !dragMoved) return;
            var r = MarqueeRect();
            float Zz = Z;
            var sr = new Rect((r.x - viewX) * Zz, (r.y - viewY) * Zz, r.width * Zz, r.height * Zz);
            var a = Ui.Accent;
            Ui.Fill(sr, new Color(a.r, a.g, a.b, 0.12f));
            float lw = Mathf.Max(1f, K);
            Ui.Fill(new Rect(sr.x, sr.y, sr.width, lw), a); Ui.Fill(new Rect(sr.x, sr.yMax - lw, sr.width, lw), a);
            Ui.Fill(new Rect(sr.x, sr.y, lw, sr.height), a); Ui.Fill(new Rect(sr.xMax - lw, sr.y, lw, sr.height), a);
        }
    }
}
