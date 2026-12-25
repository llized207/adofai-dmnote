// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>키가 놓인 자리. 두 키뷰어의 키를 자리 순서대로 짝지을 때 써요.</summary>
    public sealed class KeySpot
    {
        public readonly float X, Y, H; public readonly int Index;

        public KeySpot(object raw, int index)
        {
            H = J.Num(raw, "height", 60); Index = index;
            X = J.Num(raw, "dx", 0) + J.Num(raw, "width", 60) / 2; Y = J.Num(raw, "dy", 0) + H / 2;
        }

        /// <summary>윗줄부터, 한 줄 안에서는 왼쪽부터. 높이가 조금씩 달라도 가운데가 비슷하면 같은 줄이에요.</summary>
        public static void Order(List<KeySpot> l)
        {
            l.Sort((a, b) => { int c = a.Y.CompareTo(b.Y); return c != 0 ? c : a.Index.CompareTo(b.Index); });
            for (int i = 0; i < l.Count;)
            {
                int j = i + 1;
                while (j < l.Count && l[j].Y - l[i].Y < Math.Min(l[i].H, l[j].H) / 2) j++;
                l.Sort(i, j - i, Comparer<KeySpot>.Create((a, b) => { int c = a.X.CompareTo(b.X); return c != 0 ? c : a.Index.CompareTo(b.Index); }));
                i = j;
            }
        }
    }
}
