// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 작은 JSON 파서. 결과: Dictionary&lt;string,object&gt;, List&lt;object&gt;, double, string, bool, null.
    /// 큰 프리셋(수십 MB, base64 이미지)도 한 번에 읽을 수 있게 문자열 복사를 줄였어요.
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            var p = new Parser(text);
            p.SkipWs();
            object v = p.ReadValue();
            p.SkipWs();
            if (p.Pos < text.Length) throw new FormatException("JSON 끝에 남은 글자가 있어요 (위치 " + p.Pos + ")");
            return v;
        }

        private sealed class Parser
        {
            private readonly string s;
            public int Pos;
            private readonly StringBuilder sb = new StringBuilder();

            public Parser(string text) { s = text; Pos = 0; }

            public void SkipWs()
            {
                while (Pos < s.Length)
                {
                    char c = s[Pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\uFEFF') Pos++;
                    else break;
                }
            }

            private Exception Err(string msg) { return new FormatException(msg + " (위치 " + Pos + ")"); }

            public object ReadValue()
            {
                if (Pos >= s.Length) throw Err("JSON이 갑자기 끝났어요");
                char c = s[Pos];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw Err("알 수 없는 글자 '" + c + "'");
                }
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(s, Pos, word, 0, word.Length) != 0) throw Err(word + " 가 와야 해요");
                Pos += word.Length;
            }

            private Dictionary<string, object> ReadObject()
            {
                var d = new Dictionary<string, object>();
                Pos++;
                SkipWs();
                if (Pos < s.Length && s[Pos] == '}') { Pos++; return d; }
                while (true)
                {
                    SkipWs();
                    if (Pos >= s.Length || s[Pos] != '"') throw Err("객체 키가 와야 해요");
                    string key = ReadString();
                    SkipWs();
                    if (Pos >= s.Length || s[Pos] != ':') throw Err("':' 가 와야 해요");
                    Pos++;
                    SkipWs();
                    d[key] = ReadValue();
                    SkipWs();
                    if (Pos >= s.Length) throw Err("객체가 닫히지 않았어요");
                    char c = s[Pos++];
                    if (c == ',') continue;
                    if (c == '}') return d;
                    throw Err("',' 또는 '}' 가 와야 해요");
                }
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                Pos++;
                SkipWs();
                if (Pos < s.Length && s[Pos] == ']') { Pos++; return list; }
                while (true)
                {
                    SkipWs();
                    list.Add(ReadValue());
                    SkipWs();
                    if (Pos >= s.Length) throw Err("배열이 닫히지 않았어요");
                    char c = s[Pos++];
                    if (c == ',') continue;
                    if (c == ']') return list;
                    throw Err("',' 또는 ']' 가 와야 해요");
                }
            }

            private string ReadString()
            {
                Pos++; // "
                int start = Pos;
                // 빠른 길: 이스케이프가 없으면 Substring 한 번
                // (긴 base64는 IndexOf가 한 글자씩 보는 것보다 훨씬 빨라요)
                int near = Math.Min(s.Length, start + 64);
                while (Pos < s.Length)
                {
                    if (Pos == near)
                    {
                        int q = s.IndexOf('"', Pos);
                        if (q < 0) throw Err("문자열이 닫히지 않았어요");
                        int bs = s.IndexOf('\\', Pos, q - Pos);
                        Pos = bs >= 0 ? bs : q;
                    }
                    char c = s[Pos];
                    if (c == '"') { string r = s.Substring(start, Pos - start); Pos++; return r; }
                    if (c == '\\') break;
                    Pos++;
                }
                sb.Length = 0;
                sb.Append(s, start, Pos - start);
                while (Pos < s.Length)
                {
                    char c = s[Pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (Pos >= s.Length) break;
                    char e = s[Pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > s.Length) throw Err("\\u 이스케이프가 짧아요");
                            sb.Append((char)int.Parse(s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            Pos += 4;
                            break;
                        default: throw Err("알 수 없는 이스케이프 \\" + e);
                    }
                }
                throw Err("문자열이 닫히지 않았어요");
            }

            private object ReadNumber()
            {
                int start = Pos;
                if (s[Pos] == '-') Pos++;
                while (Pos < s.Length)
                {
                    char c = s[Pos];
                    if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') Pos++;
                    else break;
                }
                double v;
                if (!double.TryParse(s.Substring(start, Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    throw Err("숫자를 읽을 수 없어요");
                return v;
            }
        }

        // ── 쓰기 (설정 저장 등 작은 용도) ──
        public static string Write(object v)
        {
            var b = new System.IO.StringWriter(CultureInfo.InvariantCulture);
            WriteValue(b, v);
            return b.ToString();
        }

        /// <summary>파일로 바로 써요 (영상·이미지가 든 큰 프리셋도 글 전체를 메모리에 안 만들어요).</summary>
        public static void WriteTo(System.IO.TextWriter w, object v) { WriteValue(w, v); }

        /// <summary>byte[] (프리셋 안 영상) → base64 글, 조각씩.</summary>
        private static void WriteBytes(System.IO.TextWriter b, byte[] d)
        {
            const int N = 3 * 16384;
            b.Write('"');
            for (int i = 0; i < d.Length; i += N) b.Write(Convert.ToBase64String(d, i, Math.Min(N, d.Length - i)));
            b.Write('"');
        }

        private static void WriteValue(System.IO.TextWriter b, object v)
        {
            if (v == null) { b.Write("null"); return; }
            var str = v as string;
            if (str != null) { WriteString(b, str); return; }
            var raw = v as byte[];
            if (raw != null) { WriteBytes(b, raw); return; }
            if (v is bool) { b.Write((bool)v ? "true" : "false"); return; }
            if (v is double || v is float || v is int || v is long)
            {
                double n = v is double ? (double)v : Convert.ToDouble(v); int whole = n > -1e9 && n < 1e9 ? (int)n : 0;
                if (whole == n && whole != 0) b.Write(whole.ToString(CultureInfo.InvariantCulture)); // 대부분 정수라 빠른 길로
                else if (n == 0 && !double.IsNegativeInfinity(1 / n)) b.Write('0');
                else b.Write(n.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            var dict = v as IDictionary<string, object>;
            if (dict != null)
            {
                b.Write('{');
                bool first = true;
                foreach (var kv in dict)
                {
                    if (!first) b.Write(',');
                    first = false;
                    WriteString(b, kv.Key);
                    b.Write(':');
                    WriteValue(b, kv.Value);
                }
                b.Write('}');
                return;
            }
            var list = v as IList<object>;
            if (list != null)
            {
                b.Write('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) b.Write(',');
                    WriteValue(b, list[i]);
                }
                b.Write(']');
                return;
            }
            WriteString(b, v.ToString());
        }

        private static void WriteString(System.IO.TextWriter b, string s)
        {
            b.Write('"');
            bool plain = true;
            foreach (char c in s) if (c < 0x20 || c == '"' || c == '\\') { plain = false; break; }
            if (plain) { b.Write(s); b.Write('"'); return; } // 대부분 (base64 이미지 등)은 통째로
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Write("\\\""); break;
                    case '\\': b.Write("\\\\"); break;
                    case '\n': b.Write("\\n"); break;
                    case '\r': b.Write("\\r"); break;
                    case '\t': b.Write("\\t"); break;
                    default:
                        if (c < 0x20) b.Write("\\u" + ((int)c).ToString("x4"));
                        else b.Write(c);
                        break;
                }
            }
            b.Write('"');
        }
    }

    /// <summary>JSON 값에서 안전하게 꺼내는 도우미. 형식이 다르면 기본값.</summary>
    public static class J
    {
        public static Dictionary<string, object> Obj(object o, string key)
        {
            var d = o as Dictionary<string, object>;
            object v;
            if (d == null || !d.TryGetValue(key, out v)) return null;
            return v as Dictionary<string, object>;
        }

        public static List<object> Arr(object o, string key)
        {
            var d = o as Dictionary<string, object>;
            object v;
            if (d == null || !d.TryGetValue(key, out v)) return null;
            return v as List<object>;
        }

        public static object Raw(object o, string key)
        {
            var d = o as Dictionary<string, object>;
            object v;
            if (d == null || !d.TryGetValue(key, out v)) return null;
            return v;
        }

        public static bool Has(object o, string key)
        {
            return Raw(o, key) != null;
        }

        public static string Str(object o, string key, string def = null)
        {
            var s = Raw(o, key) as string;
            return s ?? def;
        }

        /// <summary>숫자가 없거나 유한하지 않으면 null.</summary>
        public static double? NumOpt(object o, string key)
        {
            object v = Raw(o, key);
            if (v is double)
            {
                double d = (double)v;
                if (double.IsNaN(d) || double.IsInfinity(d)) return null;
                return d;
            }
            return null;
        }

        public static float Num(object o, string key, float def)
        {
            double? v = NumOpt(o, key);
            return v.HasValue ? (float)v.Value : def;
        }

        public static bool? BoolOpt(object o, string key)
        {
            object v = Raw(o, key);
            if (v is bool) return (bool)v;
            return null;
        }

        public static bool Bool(object o, string key, bool def)
        {
            bool? v = BoolOpt(o, key);
            return v ?? def;
        }
    }
}
