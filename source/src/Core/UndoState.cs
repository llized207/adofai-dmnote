// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 되돌리기용 프리셋 상태 하나. 통째로 글로 바꾸면 탭이 많은 프리셋에서 고칠 때마다 멈칫하고 메모리도 많이 써서,
    /// 탭·항목마다 나눠 담고 지난 상태와 같은 조각은 그대로 같이 써요. (이미지·폰트·소리 embedded*는 커서 빼요)
    /// </summary>
    public sealed class UndoState
    {
        sealed class Part { public ulong Hash; public string Json; }
        // 열쇠: "항목" 또는 "항목 \u0001 탭 id". 값이 객체인 항목은 안쪽 값마다 따로
        readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
        const char Sep = '\u0001';

        public static bool Heavy(string key) { return key.StartsWith("embedded", StringComparison.Ordinal); }

        /// <summary>지금 상태. 지난 상태와 완전히 같으면 지난 것을 그대로 돌려줘요.</summary>
        public static UndoState Take(Dictionary<string, object> root, UndoState last) { var m = new Maker(root, last); m.Step(double.MaxValue); return m.Done; }

        /// <summary>상태를 여러 프레임에 나눠 담기 (큰 프리셋도 안 멈칫하게). 만드는 사이에 프리셋을 고치면 버리고 새로 시작해요.</summary>
        public sealed class Maker
        {
            readonly List<KeyValuePair<string, object>> todo = new List<KeyValuePair<string, object>>();
            readonly UndoState s = new UndoState(), last; bool same; int at;
            public UndoState Done;

            public Maker(Dictionary<string, object> root, UndoState last)
            {
                this.last = last; same = last != null;
                foreach (var kv in root)
                {
                    if (Heavy(kv.Key)) continue;
                    var map = kv.Value as Dictionary<string, object>;
                    if (map == null) { todo.Add(kv); continue; }
                    todo.Add(new KeyValuePair<string, object>(kv.Key + Sep, null)); // 비어 있어도 있었다는 표시
                    foreach (var e in map) todo.Add(new KeyValuePair<string, object>(kv.Key + Sep + e.Key, e.Value));
                }
            }

            /// <summary>ms만큼만 해요. 다 했으면 true (Done에 결과).</summary>
            public bool Step(double ms)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                while (at < todo.Count)
                {
                    same &= s.Add(todo[at].Key, todo[at].Value, last); at++;
                    if (w.Elapsed.TotalMilliseconds > ms) return false;
                }
                if (Done == null) Done = same && s.parts.Count == last.parts.Count ? last : s;
                return true;
            }
        }

        bool Add(string key, object v, UndoState last)
        {
            ulong h = Hash(14695981039346656037UL, v); Part p = null;
            if (last != null) last.parts.TryGetValue(key, out p);
            if (p != null && p.Hash == h) { parts[key] = p; return true; }
            string json = Json.Write(v); bool same = p != null && p.Json == json;
            parts[key] = new Part { Hash = h, Json = same ? p.Json : json };
            return same;
        }

        /// <summary>root를 이 상태로 (지금 상태와 다른 조각만 바꿔요).</summary>
        public void Restore(Dictionary<string, object> root)
        {
            var now = Take(root, this);
            if (ReferenceEquals(now, this)) return;
            foreach (var key in now.parts.Keys)
            {
                if (parts.ContainsKey(key)) continue;
                int i = key.IndexOf(Sep);
                if (i < 0) root.Remove(key);
                else if (i == key.Length - 1) root.Remove(key.Substring(0, i));
                else { var m = J.Obj(root, key.Substring(0, i)); if (m != null) m.Remove(key.Substring(i + 1)); }
            }
            foreach (var kv in parts)
            {
                Part p;
                if (now.parts.TryGetValue(kv.Key, out p) && p.Json == kv.Value.Json) continue;
                int i = kv.Key.IndexOf(Sep);
                if (i < 0) { root[kv.Key] = Json.Parse(kv.Value.Json); continue; }
                string k = kv.Key.Substring(0, i); var m = J.Obj(root, k);
                if (m == null) root[k] = m = new Dictionary<string, object>();
                if (i < kv.Key.Length - 1) m[kv.Key.Substring(i + 1)] = Json.Parse(kv.Value.Json);
            }
        }

        static ulong Mix(ulong h, ulong v) { h ^= v; h *= 1099511628211UL; return h ^ h >> 29; }

        static unsafe ulong Chars(ulong h, string s)
        {
            int n = s.Length, i = 0;
            fixed (char* p = s)
            {
                for (; i + 4 <= n; i += 4) { h = (h ^ *(ulong*)(p + i)) * 1099511628211UL; h ^= h >> 32; }
                for (; i < n; i++) h = (h ^ p[i]) * 1099511628211UL;
            }
            return Mix(h, 3);
        }

        static ulong Hash(ulong h, object v)
        {
            if (v == null) return Mix(h, 1);
            var s = v as string;
            if (s != null) { h = Mix(h, 2 + (ulong)s.Length * 16); return Chars(h, s); }
            if (v is double) return Mix(h, (ulong)BitConverter.DoubleToInt64Bits((double)v) + 4);
            if (v is bool) return Mix(h, (bool)v ? 5UL : 6UL);
            var d = v as Dictionary<string, object>;
            if (d != null) { h = Mix(h, 7); foreach (var kv in d) h = Hash(Hash(h, kv.Key), kv.Value); return Mix(h, 8); }
            var l = v as List<object>;
            if (l != null) { h = Mix(h, 9); for (int i = 0; i < l.Count; i++) h = Hash(h, l[i]); return Mix(h, 10); }
            var b = v as byte[];
            if (b != null) return Mix(Mix(h, 11), (ulong)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b));
            try { return Mix(h, (ulong)BitConverter.DoubleToInt64Bits(Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)) + 4); } catch (Exception) { return Hash(h, v.ToString()); }
        }
    }
}
