// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 맵마다 시도 횟수와 최고 기록. 기록은 가장 길게 이어서 간 구간(시작 - 끝)이에요 (중간부터 시작한 판도 비교할 수 있게).
    /// 자동 플레이는 안 세고, 안 죽기(no fail)와 체크포인트로 되살아난 뒤는 최고 기록에 안 넣어요.
    /// </summary>
    public sealed class MapRecords
    {
        public sealed class Rec { public int Attempts; public double From, To; }

        readonly Dictionary<string, Rec> all = new Dictionary<string, Rec>(); readonly Dictionary<string, int> session = new Dictionary<string, int>();
        object run; string key; Rec cur; int hits; bool counted, auto, broken;
        /// <summary>저장할 게 있는지.</summary>
        public bool Dirty;

        public int Attempts { get { return cur != null ? cur.Attempts : 0; } }
        public int Session { get { int n; return key != null && session.TryGetValue(key, out n) ? n : 0; } }
        public double BestFrom { get { return cur != null ? cur.From : 0; } }
        public double BestTo { get { return cur != null ? cur.To : 0; } }

        /// <summary>owner: 이번 판의 판정 기록 목록 (바뀌면 새 판), n: 판정 개수, start·at: 시작한 곳과 지금 (0~1). mapKey는 새 판일 때만 불러요.</summary>
        public void Update(object owner, int n, double start, double at, bool isAuto, bool noFail, Func<string> mapKey)
        {
            if (!ReferenceEquals(owner, run))
            {
                run = owner; hits = 0; counted = auto = broken = false;
                key = mapKey(); cur = null; if (key != null) all.TryGetValue(key, out cur);
            }
            if (key == null) return;
            if (n < hits) broken = true; // 체크포인트로 되돌아감
            hits = n;
            if (isAuto && !auto)
            {
                auto = true;
                if (counted) { cur.Attempts--; session[key] = Session - 1; Dirty = true; }
            }
            if (auto || n == 0) return;
            if (!counted)
            {
                counted = true;
                // 판이 막 준비될 때는 타일 시각이 아직 안 정해졌을 수 있어서 첫 판정 때 한 번 더
                string again = mapKey(); if (again != null && again != key) { key = again; cur = null; all.TryGetValue(key, out cur); }
                if (cur == null) all[key] = cur = new Rec();
                cur.Attempts++; session[key] = Session + 1; Dirty = true;
            }
            if (!broken && !noFail && at - start > cur.To - cur.From + 1e-9) { cur.From = start; cur.To = at; Dirty = true; }
        }

        public Dictionary<string, object> Save()
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in all) if (kv.Value.Attempts > 0 || kv.Value.To > 0) d[kv.Key] = new Dictionary<string, object> { { "attempts", (double)kv.Value.Attempts }, { "from", Math.Round(kv.Value.From, 6) }, { "to", Math.Round(kv.Value.To, 6) } };
            return d;
        }

        public void Load(Dictionary<string, object> d)
        {
            all.Clear(); if (d == null) return;
            foreach (var kv in d) if (kv.Value is Dictionary<string, object>) all[kv.Key] = new Rec { Attempts = Math.Max(0, (int)J.Num(kv.Value, "attempts", 0)), From = Clamp(J.Num(kv.Value, "from", 0)), To = Clamp(J.Num(kv.Value, "to", 0)) };
        }

        static double Clamp(double v) { return double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, v)); }

        /// <summary>맵을 알아보는 이름: 타일 개수와 타일 시각들 (파일을 옮기거나 이름을 바꿔도 같은 맵).</summary>
        public static string KeyOf(int tiles, Func<int, double> timeOf, string name)
        {
            if (tiles < 2) return null;
            ulong h = 14695981039346656037UL; Action<long> mix = v => { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (i * 8)); h *= 1099511628211UL; } };
            mix(tiles); int step = Math.Max(1, tiles / 256);
            for (int i = 0; i < tiles; i += step) mix((long)Math.Round(timeOf(i) * 1000));
            mix((long)Math.Round(timeOf(tiles - 1) * 1000));
            foreach (char c in name ?? "") mix(c);
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }
    }
}
