// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>단축키로 하는 일 전부. 이름이 설정 파일에 저장되니 바꾸지 말고 뒤에 더해요.</summary>
    public enum Act
    {
        Editor, Hide,
        Save, Undo, Redo, Delete, Confirm, Close,
        Left, Right, Up, Down, Left10, Right10, Up10, Down10,
        Copy, Paste, Group, Ungroup, Lock, Find, View3D,
        SmallBrush, BigBrush, SelectAll, SelectNone,
        Pen, Eraser, Scratch, Fill, Pixel, Pick, Shape, Text, Back, Blur, Mosaic, Select, Move, Cut, Nukki, Restore,
        Count
    }

    /// <summary>
    /// 모든 단축키를 한곳에서: 무엇이 있는지, 처음 값, 사용자가 바꾼 값(Settings.Keys에 "이름=키"로 바뀐 것만).
    /// 한 일에 키가 둘일 수도 있어요 ("A|B"). 비어 있으면 안 써요.
    /// </summary>
    public static class Shortcuts
    {
        // 어디서 쓰는지 (겹치는 곳이 있을 때만 같은 키를 못 써요)
        const int InGame = 1, InEditor = 2, InPaint = 4;

        public sealed class Info { public Act Id; public string Group, Name, Default; public int Where; }

        public static readonly Info[] All = Build();
        static readonly Hotkey[][] now = new Hotkey[(int)Act.Count][];
        static bool ready;

        static Info[] Build()
        {
            var l = new List<Info>(); string g = ""; int w = 0;
            Action<Act, string, string> add = (a, name, def) => l.Add(new Info { Id = a, Group = g, Name = name, Default = def, Where = w });
            g = "어디서나"; w = InGame | InEditor | InPaint;
            add(Act.Editor, "편집 창 열기·닫기", "F9");
            w = InGame; add(Act.Hide, "키뷰어 숨기기·보이기", "");
            g = "편집 창과 그림판"; w = InEditor | InPaint;
            add(Act.Save, "저장", "Ctrl+S");
            add(Act.Undo, "되돌리기", "Ctrl+Z");
            add(Act.Redo, "다시 실행", "Ctrl+Y|Ctrl+Shift+Z");
            add(Act.Delete, "지우기", "Delete");
            add(Act.Confirm, "확인", "Return|KeypadEnter");
            add(Act.Close, "취소·닫기", "Escape");
            add(Act.Left, "왼쪽으로 1px", "LeftArrow"); add(Act.Right, "오른쪽으로 1px", "RightArrow"); add(Act.Up, "위로 1px", "UpArrow"); add(Act.Down, "아래로 1px", "DownArrow");
            add(Act.Left10, "왼쪽으로 10px", "Shift+LeftArrow"); add(Act.Right10, "오른쪽으로 10px", "Shift+RightArrow"); add(Act.Up10, "위로 10px", "Shift+UpArrow"); add(Act.Down10, "아래로 10px", "Shift+DownArrow");
            g = "편집 창"; w = InEditor;
            add(Act.Copy, "복사", "Ctrl+C"); add(Act.Paste, "붙여넣기", "Ctrl+V");
            add(Act.Group, "그룹 만들기", "Ctrl+G"); add(Act.Ungroup, "그룹 풀기", "Ctrl+Shift+G"); add(Act.Lock, "레이어 잠금", "Ctrl+L");
            add(Act.Find, "기능 검색", "Ctrl+F"); add(Act.View3D, "3D 보기", "");
            g = "그림판"; w = InPaint;
            add(Act.SmallBrush, "붓 가늘게", "LeftBracket"); add(Act.BigBrush, "붓 굵게", "RightBracket");
            add(Act.SelectAll, "그림 전부 선택", "Ctrl+A"); add(Act.SelectNone, "선택 풀기", "Ctrl+D");
            add(Act.Pen, "펜", ""); add(Act.Eraser, "지우개", ""); add(Act.Scratch, "스크래치", ""); add(Act.Fill, "페인트", ""); add(Act.Pixel, "픽셀", ""); add(Act.Pick, "스포이트", "");
            add(Act.Shape, "도형", ""); add(Act.Text, "텍스트", ""); add(Act.Back, "배경", ""); add(Act.Blur, "흐림", ""); add(Act.Mosaic, "모자이크", "");
            add(Act.Select, "선택", ""); add(Act.Move, "옮기기", ""); add(Act.Cut, "자르기", ""); add(Act.Nukki, "누끼", ""); add(Act.Restore, "되살리기", "");
            var r = new Info[(int)Act.Count];
            foreach (var i in l) r[(int)i.Id] = i;
            return r;
        }

        // ── 읽기 ──
        static void Ready()
        {
            if (ready) return;
            ready = true;
            for (int i = 0; i < now.Length; i++) now[i] = Parse(Text((Act)i));
            Loc.Keys = AnyHint() ? (Func<string, string>)Hint : null;
        }

        /// <summary>설정을 다시 읽었거나 바꿨을 때.</summary>
        public static void Refresh() { ready = false; Ready(); }

        static Hotkey[] Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return new Hotkey[0];
            var p = s.Split('|'); var l = new List<Hotkey>();
            foreach (var q in p) { Hotkey h; if (Hotkey.TryParse(q, out h)) l.Add(h); }
            return l.ToArray();
        }

        /// <summary>지금 값 (글자). 편집 창·숨기기는 예전부터 쓰던 설정 칸 그대로예요.</summary>
        static string Text(Act a)
        {
            var s = Main.Settings;
            if (s == null) return All[(int)a].Default;
            if (a == Act.Editor) return string.IsNullOrEmpty(s.EditorKey) ? "F9" : s.EditorKey;
            if (a == Act.Hide) return s.HideKey ?? "";
            string head = a + "=";
            if (s.Keys != null) foreach (var k in s.Keys) if (k != null && k.StartsWith(head, StringComparison.Ordinal)) return k.Substring(head.Length);
            return All[(int)a].Default;
        }

        public static bool IsDefault(Act a) { return Text(a) == All[(int)a].Default; }

        /// <summary>화면에 보여줄 이름 ("Ctrl+Y · Ctrl+Shift+Z"). 안 쓰면 "".</summary>
        public static string Show(Act a)
        {
            Ready();
            string s = "";
            foreach (var h in now[(int)a]) s += (s.Length > 0 ? " · " : "") + h.Show();
            return s;
        }

        /// <summary>이 키 이벤트가 그 단축키인지.</summary>
        public static bool Is(Event e, Act a)
        {
            if (e.type != EventType.KeyDown) return false;
            Ready();
            var l = now[(int)a];
            for (int i = 0; i < l.Length; i++) if (l[i].Matches(e)) return true;
            return false;
        }

        /// <summary>Update에서: 이번 프레임에 눌렸는지.</summary>
        public static bool Down(Act a)
        {
            Ready();
            var l = now[(int)a];
            for (int i = 0; i < l.Length; i++) if (l[i].DownNow()) return true;
            return false;
        }

        /// <summary>옮기기 키면 움직일 만큼 (x, y는 아래가 +). 아니면 false.</summary>
        public static bool Nudge(Event e, out int dx, out int dy)
        {
            dx = dy = 0;
            if (Is(e, Act.Left)) dx = -1; else if (Is(e, Act.Right)) dx = 1; else if (Is(e, Act.Up)) dy = -1; else if (Is(e, Act.Down)) dy = 1;
            else if (Is(e, Act.Left10)) dx = -10; else if (Is(e, Act.Right10)) dx = 10; else if (Is(e, Act.Up10)) dy = -10; else if (Is(e, Act.Down10)) dy = 10;
            else return false;
            return true;
        }

        // ── 바꾸기 ──
        /// <summary>바꿔요 ("" = 안 씀). 같은 곳에서 쓰던 다른 단축키와 겹치면 그쪽에서 빼고, 뺀 것들을 돌려줘요.</summary>
        public static List<Info> Set(Act a, string text)
        {
            var lost = new List<Info>(); var mine = Parse(text);
            if (a != Act.Editor) // 편집 창을 못 열게 되면 안 되니 그 키는 못 가져가요
                foreach (var h in Parse(Text(Act.Editor))) foreach (var m in mine) if (m.Same(h)) { lost.Add(All[0]); return lost; }
            Put(a, text);
            foreach (var o in All)
            {
                if (o.Id == a || (o.Where & All[(int)a].Where) == 0) continue;
                var had = Parse(Text(o.Id)); var left = new List<string>(); bool hit = false;
                foreach (var h in had) { bool same = false; foreach (var m in mine) same |= m.Same(h); if (same) hit = true; else left.Add(h.ToString()); }
                if (!hit) continue;
                Put(o.Id, string.Join("|", left.ToArray())); lost.Add(o);
            }
            Refresh();
            return lost;
        }

        static void Put(Act a, string text)
        {
            var s = Main.Settings;
            ready = false;
            if (a == Act.Editor) { if (!string.IsNullOrEmpty(text)) s.EditorKey = text; return; }
            if (a == Act.Hide) { s.HideKey = text; if (text == "") Overlay.HiddenByKey = false; return; }
            if (s.Keys == null) s.Keys = new List<string>();
            string head = a + "=";
            s.Keys.RemoveAll(k => k == null || k.StartsWith(head, StringComparison.Ordinal));
            if (text != All[(int)a].Default) s.Keys.Add(head + text);
        }

        public static void ResetAll()
        {
            Main.Settings.Keys = new List<string>(); Main.Settings.EditorKey = "F9"; Main.Settings.HideKey = ""; Overlay.HiddenByKey = false;
            Refresh();
        }

        // ── 안내 글 속의 단축키 이름도 지금 것으로 ──
        static readonly KeyValuePair<string, Act>[] Said =
        {
            new KeyValuePair<string, Act>("Ctrl+Z", Act.Undo), new KeyValuePair<string, Act>("Ctrl+S", Act.Save), new KeyValuePair<string, Act>("Ctrl+A", Act.SelectAll),
        };
        const string Brackets = "[ ]";

        static bool AnyHint() { foreach (var s in Said) if (!IsDefault(s.Value)) return true; return !IsDefault(Act.SmallBrush) || !IsDefault(Act.BigBrush); }

        static string Hint(string t)
        {
            if (t.IndexOf("Ctrl+", StringComparison.Ordinal) >= 0)
                foreach (var s in Said)
                    if (!IsDefault(s.Value) && t.IndexOf(s.Key, StringComparison.Ordinal) >= 0) return t.Replace(s.Key, Name(s.Value));
            if (t.IndexOf(Brackets, StringComparison.Ordinal) >= 0 && (!IsDefault(Act.SmallBrush) || !IsDefault(Act.BigBrush))) return t.Replace(Brackets, Name(Act.SmallBrush) + " " + Name(Act.BigBrush));
            return t;
        }

        static string Name(Act a) { var l = now[(int)a]; return l.Length > 0 ? l[0].Show() : "—"; }
    }
}
