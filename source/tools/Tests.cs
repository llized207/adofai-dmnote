// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System; using System.Collections.Generic; using DMNoteKeyViewer.Core;
class NullGfx : IGfx {
  public object Upload(Canvas c){ return new object(); }
  public void Free(object t){}
  public Img Decode(byte[] d, string e){ return null; }
}
static class T {
  static int fail;
  static void Eq(string name, string got, string want){ if(got!=want){fail++;Console.WriteLine("FAIL "+name+": "+got+" != "+want);} }
  static string L(uint vk,uint sc,uint fl){ return string.Join(",", KeyLabels.Build(vk,sc,fl)); }
  static int Main(){
    Eq("A", L(0x41,30,0), "A");
    Eq("numpad0 numlock on", L(0x60,82,0), "NUMPAD 0");
    Eq("numpad0 numlock off (VK_INSERT)", L(0x2D,82,0), "NUMPAD 0");
    Eq("Insert key (extended)", L(0x2D,82,1), "INS");
    Eq("Main Enter", L(0x0D,28,0), "RETURN,NUMPAD RETURN");
    Eq("Numpad Enter", L(0x0D,28,1), "NUMPAD RETURN");
    Eq("RAlt", L(0xA5,56,1), "21,RIGHT ALT");
    Eq("Hangul", L(0x15,0x72,0), "21,RIGHT ALT");
    Eq("RCtrl", L(0xA3,29,1), "25,RIGHT CTRL");
    Eq("Hanja", L(0x19,0x71,0), "25");
    Eq("LWin", L(0x5B,91,1), "91,LEFT WINDOWS");
    Eq("unknown", L(0xE2,86,0), "226");
    Eq("End", L(0x23,79,1), "END");
    Eq("Numpad decimal", L(0x6E,83,0), "NUMPAD DELETE");
    Eq("Delete key", L(0x2E,83,1), "DELETE");
    Eq("skip injected shift", KeyLabels.ShouldSkip(0xA0,42,true).ToString(), "True");
    Eq("skip fake shift 554", KeyLabels.ShouldSkip(0xA0,554,false).ToString(), "True");
    Eq("keep real shift", KeyLabels.ShouldSkip(0xA0,42,false).ToString(), "False");
    Eq("display RCtrl", KeyLabels.Display("25"), "RCtrl");
    Eq("display Num5", KeyLabels.Display("NUMPAD 5"), "Num5");
    // 노트 움직임: 0초에 누르고 0.2초에 뗌, 속도 400, 트랙 300
    var lane = new NoteLane(); lane.Press(0); lane.Release(0.2);
    var sp = new List<KeyValuePair<float,float>>();
    lane.Visible(0.5, 400, 300, sp);
    Eq("note span @0.5", sp[0].Key+"-"+sp[0].Value, "120-200");
    lane.Visible(1.0, 400, 300, sp);
    Eq("note gone after passing", lane.Notes.Count.ToString(), "0");
    lane.Press(2); lane.Visible(3.5, 400, 300, sp);
    Eq("held note clipped", sp[0].Key+"-"+sp[0].Value, "0-300");
    // 색
    RGBA c; Css.TryParseColor("rgba(255, 128, 0, 0.5)", out c); Eq("rgba", c.ToString(), "rgba(1,0.502,0,0.5)");
    Css.TryParseColor("#0f08", out c); Eq("#rgba", c.ToString(), "rgba(0,1,0,0.533)");
    // 그라데이션 각도: 0deg = 아래→위
    var g = Gradient.Parse(Json.Parse("{\"angle\":0,\"stops\":[{\"color\":\"#000\",\"pos\":0},{\"color\":\"#fff\",\"pos\":100}]}"));
    Eq("grad top", g.T(5,0,10,10).ToString(), "1"); Eq("grad bottom", g.T(5,10,10,10).ToString(), "0");
    // 글자 굵기: 예전 파일 fontWeight 700 (fontBold 없음) = 700
    var k = new KeyElement{ Raw = (Dictionary<string,object>)Json.Parse("{\"fontWeight\":700}") };
    Eq("legacy weight", KeyStyle.ResolveText(k).Weight.ToString(), "700");
    k.Raw = (Dictionary<string,object>)Json.Parse("{\"fontWeight\":400,\"fontBold\":false}");
    Eq("not bold", KeyStyle.ResolveText(k).Weight.ToString(), "400");
    // 통계: 0~0.9초에 10번 누름 → 1.0초 KPS 10, 2.5초 KPS 0, MAX 10
    var st = new StatsTracker();
    for (int i = 0; i < 10; i++) { st.Press(i * 0.1); st.Tick(i * 0.1); }
    st.Tick(1.0); Eq("kps", st.Kps.ToString(), "10"); // DM Note: 정확히 1초 전 것은 포함
    st.Tick(2.5); Eq("kps after", st.Kps.ToString(), "0"); Eq("max", st.KpsMax.ToString(), "10");
    st.CountKey("A"); st.CountKey("A"); st.CountKey("B"); Eq("total", st.Total.ToString(), "3");
    var cs = CounterSettings.Parse(Json.Parse("{\"fontWeight\":700,\"fontBold\":false,\"fontSize\":18,\"align\":\"right\"}"));
    Eq("counter bold", cs.Bold.ToString(), "True"); Eq("counter align", cs.Align, "right");
    // 동시 입력 (match: all): 두 키를 모두 눌러야 눌림
    {
      var pre = Preset.Load("{\"keys\":{\"4key\":[{\"keys\":[\"A\",\"B\"],\"match\":\"all\"},{\"keys\":[\"C\",\"D\"],\"match\":\"any\"}]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":70,\"dy\":0,\"width\":60,\"height\":60}]}}");
      var sc = new Scene(pre, "4key", 1f, new NullGfx(), new BakeCache());
      var hits = new List<string>();
      sc.KeyPressed += kk => hits.Add(kk.Index.ToString());
      sc.Apply(new InputEvent { Labels = new[] { "A" }, Down = true, Time = 0 });
      Eq("all: one key", string.Join(",", hits), "");
      sc.Apply(new InputEvent { Labels = new[] { "B" }, Down = true, Time = 0.1 });
      Eq("all: both keys", string.Join(",", hits), "0");
      sc.Apply(new InputEvent { Labels = new[] { "D" }, Down = true, Time = 0.2 });
      Eq("any: one key", string.Join(",", hits), "0,1");
    }
    // 언어 바꾸기: 한국어는 그대로, 나머지는 번역표대로, 모르는 문구는 그대로, 서식은 값 채우기
    {
      Loc.Lang = Loc.Ko; Eq("loc ko", Loc.T("저장"), "저장");
      Loc.Lang = Loc.En; Eq("loc en", Loc.T("저장"), "Save"); Eq("loc unknown", Loc.T("없는 문구 123"), "없는 문구 123");
      Eq("loc fmt en", Loc.F("{0}개를 복사했어요", 3), "Copied 3");
      Eq("loc fmt hex", Loc.F("#{0:X2}{1:X2}{2:X2} 색을 가져왔어요", 255, 0, 16), "Picked color #FF0010");
      Loc.Lang = Loc.Zh; Eq("loc zh", Loc.T("저장"), "保存"); Eq("loc zh fmt", Loc.F("{0}개를 복사했어요", 3), "已复制 3 个");
      Loc.Lang = Loc.Ja; Eq("loc ja", Loc.T("저장"), "保存"); Eq("loc ja fmt", Loc.F("{0}개를 복사했어요", 3), "3個をコピーしました");
      Eq("loc multiline", Loc.T("캠 켜는 중…"), "カメラを起動中…");
      Eq("loc sys ko", Loc.FromSystem("Korean").ToString(), "0"); Eq("loc sys ja", Loc.FromSystem("Japanese").ToString(), "3");
      Eq("loc sys zh", Loc.FromSystem("ChineseSimplified").ToString(), "2"); Eq("loc sys other", Loc.FromSystem("French").ToString(), "1");
      Loc.Lang = Loc.Ko;
    }
    Console.WriteLine(fail==0 ? "모두 통과" : fail+"개 실패");
    return fail;
  }
}
