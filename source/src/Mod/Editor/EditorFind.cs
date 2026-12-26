// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 속성 패널의 기능 검색: 지금 고른 요소에 있는 설정(모든 탭)과 오른쪽 클릭 동작만 찾아서,
    /// 찾은 자리에서 바로 바꿀 수 있게 그 줄을 그대로 보여줘요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        const string FindCtl = "dmnk_find";
        string findText = "";
        int findKind = -1;
        bool findFocus, findNow; // 다음에 그릴 때 커서 넣기 / 지금 검색 칸에 적는 중인지 (폰트 검색도)
        Rect findRect;           // 화면 좌표

        string findComp = "", findQuery = ""; int findAt; // 아직 적는 중인 한글 조합, 그것까지 넣은 검색어, 조합 중인 자리
        string findMute; // 지운 뒤에도 입력기에 남아 있는 조합 (바뀔 때까지 무시)
        string findDrop; float findDropUntil;               // 지울 때 조합 중이던 글자 (입력기가 뒤늦게 넣어도 버려요)

        bool findNote; // 검색 결과에 노트 설정이 있는지 (견본 노트)
        bool Finding { get { return findQuery.Trim().Length > 0; } }

        void FindClear()
        {
            if (findComp.Length > 0) { findDrop = findMute = findComp; findDropUntil = Time.unscaledTime + 0.3f; }
            findText = findComp = findQuery = ""; panelScroll = 0;
        }

        /// <summary>조합 중인 글자까지 검색어로 굳히고 칸에서 나와요.</summary>
        void FindLeave()
        {
            findText = findQuery; findComp = "";
            GUI.FocusControl(null);
        }

        /// <summary>한글은 다 조합되기 전에는 칸에 안 들어와서, 조합 중인 글자를 따로 받아 바로 찾아요.</summary>
        void FindCompose(bool on)
        {
            string c = "";
            if (on)
            {
                try { c = Input.compositionString ?? ""; } catch (System.Exception) { }
                if (findMute != null && c == findMute) c = ""; else findMute = null;
                var te = GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
                findAt = te != null ? te.cursorIndex : findText.Length;
            }
            findComp = c;
            string q = c.Length > 0 ? findText.Insert(Mathf.Clamp(findAt, 0, findText.Length), c) : findText;
            if (q == findQuery) return;
            if (Finding != q.Trim().Length > 0) CloseSub();
            findQuery = q; panelScroll = 0;
        }

        /// <summary>창을 그리기 전: 검색 칸 밖을 누르면 칸에서 나와요 (결과는 그대로).</summary>
        void FindTick(Event e)
        {
            string c = GUI.GetNameOfFocusedControl();
            findNow = c == FindCtl || c == SearchCtl;
            if (selKind < 0 && findQuery.Length > 0) FindClear();
            if (c == FindCtl && e.type == EventType.MouseDown && !findRect.Contains(GUIUtility.GUIToScreenPoint(e.mousePosition))) FindLeave();
        }

        static GUIStyle SearchStyle()
        {
            if (searchStyle != null && searchStyleVer != Ui.FontVersion) searchStyle = null;
            if (searchStyle == null)
            {
                searchStyleVer = Loc.Version;
                searchStyle = new GUIStyle(GUI.skin.textField);
                if (Ui.UiFont != null) searchStyle.font = Ui.UiFont;
                searchStyle.normal.background = searchStyle.focused.background = searchStyle.hover.background = searchStyle.active.background = null;
                searchStyle.alignment = TextAnchor.MiddleLeft;
                searchStyle.padding = new RectOffset(0, 0, 0, 0);
            }
            searchStyle.fontSize = Mathf.RoundToInt(12.5f * Ui.K);
            searchStyle.normal.textColor = searchStyle.focused.textColor = searchStyle.hover.textColor = Ui.Value;
            return searchStyle;
        }

        /// <summary>이름과 레이어 버튼 사이의 검색 칸 (x0부터 x1까지, 설계 좌표).</summary>
        void DrawFindBox(Event e, float x0, float x1)
        {
            var r = Ui.R(x0, 41, x1 - x0, 24);
            bool on = GUI.GetNameOfFocusedControl() == FindCtl, clear = findQuery.Length > 0;
            findRect = new Rect(GUIUtility.GUIToScreenPoint(r.position), r.size);
            Ui.Box(r, on || Ui.Hover(r) && !Ui.Blocked ? Ui.PillHover : Ui.Card, 7, on ? Ui.Accent : (Color?)null, on ? 1 : 0);
            Ui.IconAt(Ui.R(x0 + 7, 47, 12, 12), "search", Ui.Dim);
            var cr = Ui.R(x1 - 20, 43, 18, 20);
            if (clear)
            {
                Ui.IconAt(Ui.R(x1 - 16, 48, 10, 10), "close", Ui.Hover(cr) ? Ui.Value : Ui.Dim);
                if (Ui.Click(cr)) { FindClear(); findFocus = true; }
            }
            var tr = Ui.R(x0 + 23, 41, x1 - x0 - (clear ? 43 : 27), 24);
            if (!on && !clear) Ui.TextFit(tr, "검색", 12, Ui.Dim);
            {
                // 위에 뜬 창을 누를 때도 그리긴 해야 다른 적는 칸과 순서가 안 꼬여요 (대신 클릭은 안 받게)
                bool was = GUI.enabled; GUI.enabled = was && (!Ui.Blocked || on);
                GUI.SetNextControlName(FindCtl);
                string t = GUI.TextField(tr, findText, 40, SearchStyle());
                GUI.enabled = was;
                if (t != findText)
                {
                    if (findDrop != null && Time.unscaledTime < findDropUntil && t == findDrop) t = "";
                    findDrop = null; findText = t;
                }
            }
            FindCompose(on);
            if (findFocus && e.type == EventType.Repaint) { GUI.FocusControl(FindCtl); findFocus = false; }
        }

        // 이름에는 없지만 찾을 법한 말과, 누르면 뜨는 창 안에 있는 것들
        static readonly Dictionary<string, string[]> FindWords = new Dictionary<string, string[]>
        {
            { "키 매핑", new[] { "키 바꾸기", "단축키" } }, { "매핑 상세", new[] { "키 추가", "개별 입력", "동시 입력", "여러 키" } },
            { "위치", new[] { "좌표", "X", "Y", "옮기기" } }, { "크기", new[] { "너비", "높이", "가로", "세로", "W", "H" } }, { "회전", new[] { "각도", "기울기", "돌리기" } },
            { "배경색", new[] { "키 색", "그라데이션", "투명도" } }, { "테두리 색상", new[] { "외곽선", "외각선", "그라데이션" } }, { "테두리 두께", new[] { "외곽선", "외각선", "굵기" } }, { "라운딩", new[] { "둥글게", "모서리" } },
            { "픽셀 모양", new[] { "도트", "픽셀화", "픽셀 크기" } }, { "커스텀 이미지", new[] { "사진", "그림", "이미지 고르기", "키 투명화", "표시", "배치", "이미지 숨기기", "누르면 입힐 색", "색 진하기", "누르면 어둡게", "밝기", "이미지 위치", "이미지 회전", "이미지 크기" } },
            { "키 그림 그리기", new[] { "그림판", "펜" } }, { "눌린 모습 그리기", new[] { "그림판", "펜" } }, { "그리기·자르기", new[] { "그림판", "펜", "도형", "모자이크" } }, { "누끼 따기", new[] { "배경 제거", "배경 지우기" } },
            { "누르면 입힐 색", new[] { "누르면 어둡게", "까매지기", "이미지 색", "그라데이션" } }, { "색 진하기", new[] { "누르면 어둡게", "불투명도" } },
            { "판정 색", new[] { "불투명도", "색 미리보기", "초정확", "정확", "빠름", "느림", "과부하", "놓침" } },
            { "그림자 사용", new[] { "섀도우" } }, { "그림자", new[] { "섀도우", "색상", "위치", "흐림", "블러" } }, { "글자 그림자", new[] { "텍스트 그림자", "폰트 그림자", "섀도우", "색상", "위치", "흐림", "블러" } }, { "숫자 그림자", new[] { "카운터 그림자", "섀도우", "색상", "위치", "흐림", "블러" } },
            { "텍스트", new[] { "글자", "이름", "눌렀을 때 텍스트" } }, { "눌렀을 때 텍스트", new[] { "글자", "이름" } }, { "폰트", new[] { "글꼴", "글씨체", "서체" } }, { "폰트 크기", new[] { "글자 크기", "글씨 크기" } }, { "폰트 굵기", new[] { "두께", "글자 굵기", "볼드" } }, { "폰트 색상", new[] { "글자 색", "글씨 색", "그라데이션" } },
            { "폰트 스타일", new[] { "굵게", "기울임", "밑줄", "취소선" } }, { "글자 테두리", new[] { "텍스트 테두리", "폰트 테두리", "외곽선", "외각선", "테두리 색", "테두리 두께" } }, { "숫자 테두리", new[] { "카운터 테두리", "외곽선", "외각선", "테두리 색", "테두리 두께" } },
            { "누르는 애니메이션", new[] { "모션", "효과", "강도", "걸리는 시간", "미리보기" } }, { "키 사운드 사용", new[] { "소리", "효과음" } }, { "사운드 설정", new[] { "소리", "효과음", "가져오기", "듣기" } }, { "사운드 볼륨", new[] { "소리 크기", "음량" } },
            { "이 키만 노트 설정 따로", new[] { "노트 속도", "트랙 높이", "노트 높이", "키마다", "페이드", "단노트", "키 표시 지연", "거꾸로" } }, { "트랙 높이", new[] { "노트 높이", "길이" } },
            { "노트 색상", new[] { "그라데이션", "각도", "방향" } }, { "글로우 색상", new[] { "노트 그림자", "그라데이션", "각도", "방향" } }, { "노트 이미지", new[] { "사진", "그림", "방식", "반복", "늘리기", "노트 색 보이기" } }, { "노트 넓이", new[] { "너비", "폭", "크기" } }, { "노트 불투명도", new[] { "투명도" } }, { "노트 라운딩", new[] { "둥글게", "모서리" } }, { "글로우 효과", new[] { "빛 번짐", "네온", "노트 그림자" } },
            { "카운터 표시", new[] { "숫자", "횟수" } }, { "누른 횟수", new[] { "카운트", "숫자 바꾸기" } }, { "채우기", new[] { "숫자 색", "카운터 색", "색상" } }, { "모션 설정", new[] { "카운터 모션", "애니메이션", "커지는 크기", "시간", "움직임" } }, { "배치 영역", new[] { "숫자 위치", "카운터 위치" } }, { "정렬 방향", new[] { "숫자 위치", "카운터 위치" } },
            { "이미지·포즈", new[] { "사진", "이미지 고르기", "트리거", "기본 이미지" } }, { "불투명도", new[] { "투명도" } }, { "외곽선 두께", new[] { "테두리", "외각선" } }, { "외곽선 색", new[] { "테두리", "외각선" } }, { "채도", new[] { "색 보정" } }, { "색조", new[] { "색 바꾸기" } },
            { "소리 크기", new[] { "볼륨", "음량" } }, { "재생 속도", new[] { "배속" } }, { "화질", new[] { "용량", "줄이기", "해상도" } }, { "글자 크기", new[] { "폰트 크기", "글씨 크기" } }, { "글자 색", new[] { "폰트 색상", "글씨 색" } },
            { "횟수 정하기", new[] { "누른 횟수" } }, { "카운터 초기화", new[] { "횟수 지우기", "리셋" } }, { "복제", new[] { "복사" } }, { "잠그기", new[] { "레이어 잠금" } }, { "키 꾸미기", new[] { "이미지 붙이기", "글자 붙이기" } },
        };

        /// <summary>0 이름의 처음, 1 낱말의 처음, 2 이름 중간, 3 관련된 말, -1 안 맞음.</summary>
        int FindRank(Row row, string[] words, bool wide)
        {
            // 줄 이름이 같으면 결과도 같아요 → 검색어가 바뀔 때만 다시 (매 프레임 글자를 비교하지 않게)
            if (rankFor != findQuery || rankWide != wide || rankLoc != Loc.Version) { ranks.Clear(); rankFor = findQuery; rankWide = wide; rankLoc = Loc.Version; }
            int r; string key = row.Label ?? "";
            if (row.Options != null) key += "|" + row.Options.Count;
            if (!ranks.TryGetValue(key, out r)) ranks[key] = r = RankOf(row, words, wide);
            return r;
        }

        readonly Dictionary<string, int> ranks = new Dictionary<string, int>(); string rankFor; bool rankWide; int rankLoc;

        static int RankOf(Row row, string[] words, bool wide)
        {
            var l = new List<string> { row.Label, Loc.T(row.Label) };
            int a = Finder.Rank(words, l[0]), b = Finder.Rank(words, l[1]);
            if (a >= 0 || b >= 0) return a < 0 ? b : b < 0 ? a : Mathf.Min(a, b);
            if (!wide) return -1;
            if (row.Options != null) foreach (var o in row.Options) { l.Add(o.Key); l.Add(Loc.T(o.Key)); }
            string[] more;
            if (row.Label != null && FindWords.TryGetValue(row.Label, out more)) foreach (var m in more) { l.Add(m); l.Add(Loc.T(m)); }
            return Finder.Match(words, l) ? 3 : -1;
        }

        List<CardDef> FindCards()
        {
            // 자음 하나면 낱말이 그걸로 시작하는 것만. 하나도 없으면 중간에 있는 것까지
            var res = FindCards(Finder.OneInitial(Finder.Words(findQuery)) ? 1 : 3);
            return res.Count > 0 ? res : FindCards(3);
        }

        /// <summary>검색 결과: 탭마다 한 묶음 (잘 맞는 줄이 위로, 잘 맞는 줄이 있는 탭이 위로), 마지막에 오른쪽 클릭 동작.</summary>
        List<CardDef> FindCards(int limit)
        {
            var words = Finder.Words(findQuery);
            bool wide = string.Concat(words).Length > 1; // 한 글자일 때는 이름만 (너무 많이 나와요)
            var res = new List<CardDef>(); Row state = null;
            var seen = new HashSet<string>(); findNote = false;
            var tabs = PanelTabs();
            foreach (var tab in tabs)
            {
                var card = new CardDef { Title = tab }; var by = new[] { new List<Row>(), new List<Row>(), new List<Row>(), new List<Row>() }; var here = new List<string>();
                foreach (var c in BuildCards(tab))
                    foreach (var row in c.Rows)
                    {
                        if (row.Kind == RK.Segment && row.Label == "상태") { if (state == null) state = row; continue; }
                        here.Add(row.Label);
                        if (tab == "꾸미기" && seen.Contains(row.Label)) continue; // 키 탭에도 있는 것
                        int k = FindRank(row, words, wide);
                        if (k >= 0 && k <= limit) by[k].Add(row);
                    }
                seen.UnionWith(here);
                card.Best = 9;
                for (int k = 3; k >= 0; k--) { card.Rows.InsertRange(0, by[k]); if (by[k].Count > 0) card.Best = k; }
                int at = res.Count; while (at > 0 && res[at - 1].Best > card.Best) at--;
                if (card.Rows.Count > 0) { res.Insert(at, card); if (tab == "노트") findNote = true; }
            }
            var acts = new CardDef { Title = "바로 하기" };
            foreach (var o in ElementActions())
            {
                if (seen.Contains(o.Key) || o.Value == "map") continue; // 위에 있는 것과 같은 것
                string v = o.Value;
                var row = new Row { Kind = RK.Button, Label = o.Key, Suffix = "실행", Click = () => { FindClear(); ContextAction(v, 0, 0); } };
                int k = FindRank(row, words, wide);
                if (k >= 0 && k <= limit) acts.Rows.Add(row);
            }
            if (state != null && res.Count > 0) { var s = new CardDef(); s.Rows.Add(state); res.Insert(0, s); } // 기본·눌림은 결과에도 똑같이 적용돼요
            if (acts.Rows.Count > 0) res.Add(acts);
            return res;
        }
    }
}
