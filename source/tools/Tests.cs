// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System; using System.Linq; using System.Collections.Generic; using DMNoteKeyViewer.Core;
class CvGfx : IGfx { public object Upload(Canvas c){ int i = ((c.H / 2) * c.W + c.W / 2) * 4; return new[]{ c.Px[i], c.Px[i+1], c.Px[i+2], c.Px[i+3] }; } public void Free(object t){} public Img Decode(byte[] d, string e){ return Png.Decode(d); } }
class PngGfx : IGfx { public object Upload(Canvas c){ return new object(); } public void Free(object t){} public Img Decode(byte[] d, string e){ return Png.Decode(d); } }
class SizeGfx : IGfx { public List<string> L = new List<string>(); public object Upload(Canvas c){ lock (L) if (c.W > 4) L.Add(c.W + "x" + c.H); return new object(); } public void Free(object t){} public Img Decode(byte[] d, string e){ return Png.Decode(d); } }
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
    // 이 모드 형식(.adkv): 쓰고 읽어도 같고, 같은 이미지는 한 번만, 안 쓰는 이미지는 빼기
    {
      var big = new byte[5000]; for (int i = 0; i < big.Length; i++) big[i] = (byte)(i * 7);
      string b6 = System.Convert.ToBase64String(big);
      var p0 = Preset.Load("{\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":-1.5,\"dy\":0,\"width\":60,\"height\":60,\"activeImage\":\"dmnote-local-image://a\",\"inactiveImage\":\"dmnote-local-image://b\",\"t\":\"한\\n\\\"글\\\"\"}]},\"customCSS\":{\"content\":\"x{background:url(dmnote-local-image://c)}\"},\"embeddedLocalImages\":[" +
        "{\"imageId\":\"a\",\"extension\":\"png\",\"dataBase64\":\"" + b6 + "\"},{\"imageId\":\"b\",\"extension\":\"png\",\"dataBase64\":\"" + b6 + "\"},{\"imageId\":\"c\",\"extension\":\"png\",\"dataBase64\":\"data:image/png;base64,AAAA\"},{\"imageId\":\"no\",\"extension\":\"png\",\"dataBase64\":\"AAAA\"}]}");
      string f = System.IO.Path.GetTempFileName();
      PresetFile.Pack(p0.Root).WriteTo(f);
      long len = new System.IO.FileInfo(f).Length;
      var p1 = Preset.FromRoot(PresetFile.Read(f));
      Eq("adkv images", p1.Images.Count.ToString(), "3");
      Eq("adkv dedupe", (len < 6000).ToString(), "True");
      Eq("adkv data", (p1.Images["b"].Signature == p0.Images["b"].Signature).ToString(), "True");
      Eq("adkv odd base64", p1.Images["c"].Data.Length.ToString(), "3");
      Eq("adkv rest", Json.Write(p1.Root["keyPositions"]), Json.Write(p0.Root["keyPositions"]));
      Eq("adkv source untouched", p0.Images.Count + "/" + J.Arr(p0.Root, "embeddedLocalImages").Count, "4/4");
      System.IO.File.WriteAllText(f, "{\"keys\":{}}"); Eq("json still reads", PresetFile.Read(f).Count.ToString(), "1");
      System.IO.File.Delete(f);
    }
    // 내보냈다 불러와도 보던 키뷰어가 그대로 (탭 고르기)
    {
      System.Func<Preset, Preset> again = p => { string f = System.IO.Path.GetTempFileName(); PresetFile.Pack(p.Root).WriteTo(f); var r = Preset.FromRoot(PresetFile.Read(f)); System.IO.File.Delete(f); return r; };
      System.Func<Preset, string> tabs = p => string.Join(",", p.Tabs.ConvertAll(t => t.Id).ToArray()) + "|" + p.DefaultTabId();
      string key = "[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60}]";
      // 이 모드의 기본 프리셋(4버튼)에 새 탭을 더한 것: 4버튼이 숨으면 안 돼요
      var a = Preset.Load("{\"selectedKeyType\":\"4key\",\"keys\":{\"4key\":[\"A\"],\"custom-1\":[\"B\"]},\"keyPositions\":{\"4key\":" + key + ",\"custom-1\":" + key + "}}");
      Eq("tabs own builtin", tabs(a), "4key,custom-1|4key");
      Preset.MarkCurrent(a.Root, "custom-1"); Eq("tabs current kept", tabs(again(a)), "4key,custom-1|custom-1");
      // 이미지만 있는 탭
      var b = Preset.Load("{\"selectedKeyType\":\"4key\",\"keys\":{\"4key\":[\"A\"],\"custom-1\":[]},\"keyPositions\":{\"4key\":" + key + ",\"custom-1\":[]},\"spritePositions\":{\"custom-1\":" + key + "}}");
      Preset.MarkCurrent(b.Root, "custom-1"); Eq("tabs sprite only", tabs(again(b)), "4key,custom-1|custom-1");
      // DM Note 파일: 안 쓰는 기본 탭 넷은 숨기고, 고친 것만 남겨요
      string all = "", pos = ""; foreach (var k0 in new[] { "4key", "5key", "6key", "8key", "custom-1" }) { all += (all == "" ? "" : ",") + "\"" + k0 + "\":[\"A\"]"; pos += (pos == "" ? "" : ",") + "\"" + k0 + "\":" + key; }
      var c0 = Preset.Load("{\"selectedKeyType\":\"4key\",\"keys\":{" + all + "},\"keyPositions\":{" + pos + "}}");
      Eq("tabs dmnote", tabs(c0), "custom-1|custom-1");
      Preset.MarkCurrent(c0.Root, "5key"); Eq("tabs dmnote used builtin", tabs(again(c0)), "5key,custom-1|5key");
    }
    // 픽셀 찍기: 칸에 딱 맞고, 끌면 이어지고, 되돌려져요
    {
      var pst = new PaintStack(50, 30); pst.Load(new PaintLayer { Doc = new PaintDoc(50, 30, null), Name = "a" });
      System.Func<string> inked = () => { int n = 0, x0 = 99, y0 = 99, x1 = -1, y1 = -1, part = 0; for (int i = 0; i < 1500; i++) { byte v = pst.Cur.Doc.Px[i * 4 + 3]; if (v == 0) continue; n++; if (v != 255) part++; int x = i % 50, y = i / 50; x0 = System.Math.Min(x0, x); x1 = System.Math.Max(x1, x); y0 = System.Math.Min(y0, y); y1 = System.Math.Max(y1, y); } return n + ":" + x0 + "," + y0 + "-" + x1 + "," + y1 + ":" + part; };
      pst.Begin(PaintTool.Pen, 16, 1, 1, new RGBA(1, 0, 0, 1), 8); pst.Line(9, 9, 9, 9); pst.End();
      Eq("pixel one", inked(), "64:8,8-15,15:0");
      pst.Begin(PaintTool.Pen, 16, 1, 1, new RGBA(1, 0, 0, 1), 8); pst.Line(9, 9, 60, -20); pst.Line(60, -20, 49, 9); pst.End();
      Eq("pixel edge", pst.Cur.Doc.Px[(9 * 50 + 49) * 4 + 3].ToString(), "255");
      pst.Undo(); Eq("pixel undo", inked(), "64:8,8-15,15:0");
      pst.Begin(PaintTool.Pen, 16, 1, 0.5f, new RGBA(1, 0, 0, 1), 8); pst.Line(1, 20, 30, 20); pst.Line(30, 20, 1, 20); pst.End();
      Eq("pixel once per stroke", pst.Cur.Doc.Px[(20 * 50 + 10) * 4 + 3].ToString(), "128");
      pst.Undo(); pst.Begin(PaintTool.Eraser, 16, 1, 1, new RGBA(1, 0, 0, 1), 8); pst.Line(12, 12, 12, 12); pst.End();
      Eq("pixel erase", inked().Split(':')[0], "0");
    }
    // 눌렀을 때 텍스트
    {
      System.Func<string, string> run = extra => {
        var pre = Preset.Load("{\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60" + extra + ",\"counter\":{\"enabled\":false}}]}}");
        var sc = new Scene(pre, "4key", 1f, new NullGfx(), new BakeCache()); string o = "";
        for (int i = 0; i < 3; i++) {
          if (i > 0) sc.Apply(new InputEvent { Labels = new[] { "A" }, Down = i == 1, Time = i });
          var cmds = new List<DrawCmd>(); sc.BuildCommands(i + 0.5, cmds); string t = ""; foreach (var dc in cmds) if (dc.Text != null) t += dc.Text; o += t + "|"; }
        return o; };
      Eq("press text none", run(""), "A|A|A|");
      Eq("press text", run(",\"activeDisplayText\":\"ON\""), "A|ON|A|");
      Eq("press text both", run(",\"displayText\":\"off\",\"activeDisplayText\":\"on\""), "off|on|off|");
      {
        var pr2 = Preset.Load("{\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"fontSize\":20,\"fontFamily\":\"X\",\"fontWeight\":300,\"fontBold\":false,\"activeFontSize\":30,\"activeFontItalic\":true,\"activeFontFamily\":\"Y\",\"activeTextShadow\":{\"enabled\":true,\"offsetX\":3}}]}}");
        var kk0 = pr2.BuildTab("4key").Keys[0]; var ia = KeyStyle.ResolveText(kk0); var ac = KeyStyle.ResolveActiveText(kk0);
        Eq("text idle", ia.FontSize + ia.FontFamily + ia.Italic + ia.Weight + (ia.Shadow == null), "20XFalse300True");
        Eq("text active", ac.FontSize + ac.FontFamily + ac.Italic + ac.Weight + (ac.Shadow != null ? ac.Shadow.OffsetX : 0), "30YTrue3003");
      }
      {
        var pr3 = Preset.Load("{\"keys\":{\"4key\":[\"A\",\"B\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"activeDisplayText\":\"x\"},{\"dx\":70,\"dy\":0,\"width\":60,\"height\":60,\"activeDisplayText\":\"y\"}]}}");
        var sc3 = new Scene(pr3, "4key", 1f, new NullGfx(), new BakeCache()) { PressVisible = false, PreviewPressed = new HashSet<int> { 1 } };
        var cm3 = new List<DrawCmd>(); sc3.BuildCommands(1, cm3); string t3 = ""; foreach (var dc in cm3) if (dc.Text == "A" || dc.Text == "B" || dc.Text == "x" || dc.Text == "y") t3 += dc.Text;
        Eq("press preview", t3, "Ay");
      }
      Eq("press text blank", run(",\"activeDisplayText\":\" \""), "A||A|");
    }
    // 페인트 통: 선 안쪽만, 옅은 선 가장자리 뒤로, 다른 레이어 선 보기, 전체 같은 색
    {
      int fw = 40; var fl = new PaintStack(fw, fw); fl.Load(new PaintLayer { Doc = new PaintDoc(fw, fw, null) }); fl.Load(new PaintLayer { Doc = new PaintDoc(fw, fw, null) });
      fl.Begin(PaintTool.Pen, 3, 1, 1, new RGBA(0, 0, 0, 1)); fl.Line(10, 10, 30, 10); fl.Line(30, 10, 30, 30); fl.Line(30, 30, 10, 30); fl.Line(10, 30, 10, 10); fl.End(); fl.Compose();
      Func<byte[], int, int, string> at4 = (b4, x4, y4) => { int i4 = (y4 * fw + x4) * 4; return b4[i4] + "," + b4[i4 + 1] + "," + b4[i4 + 2] + "," + b4[i4 + 3]; };
      var red4 = new RGBA(1, 0, 0, 1);
      var f4 = Bucket.Fill(fl.Layers[1].Doc.Px, fl.Layers[1].Doc.Px, fw, fw, 20, 20, red4, 1, 0.15f, true);
      Eq("fill in", at4(f4, 20, 20) + " " + at4(f4, 12, 20) + " " + at4(f4, 10, 20) + " " + at4(f4, 3, 3), "255,0,0,255 255,0,0,255 0,0,0,255 0,0,0,0");
      bool gap4 = false; for (int x4 = 10; x4 <= 30; x4++) if (f4[(20 * fw + x4) * 4 + 3] != 255) gap4 = true; Eq("fill no gap", gap4 + "", "False");
      f4 = Bucket.Fill(fl.Layers[0].Doc.Px, fl.Flat, fw, fw, 20, 20, red4, 0.5f, 0.15f, true); Eq("fill see", at4(f4, 20, 20) + " " + at4(f4, 3, 3), "255,0,0,128 0,0,0,0");
      f4 = Bucket.Fill(fl.Layers[1].Doc.Px, fl.Layers[1].Doc.Px, fw, fw, 20, 20, red4, 1, 0.15f, false); Eq("fill all", at4(f4, 20, 20) + " " + at4(f4, 3, 3), "255,0,0,255 255,0,0,255");
      Eq("fill out", (Bucket.Fill(f4, f4, fw, fw, -1, 3, red4, 1, 0, true) == null) + "", "True");
      var big4 = new byte[2048 * 2048 * 4]; var sw4 = System.Diagnostics.Stopwatch.StartNew(); Bucket.Fill(big4, big4, 2048, 2048, 5, 5, red4, 1, 0.1f, true); Console.WriteLine("페인트 2048: " + sw4.ElapsedMilliseconds + "ms");
    }
    // 선택: 덩어리, 옮기기, 레이어로 보내기, 되돌리기
    {
      int sw5 = 30; var s5 = new PaintStack(sw5, sw5); var p5 = new byte[sw5 * sw5 * 4];
      Action<int, int, int, int, byte> box5 = (x5, y5, w5, h5, c5) => { for (int yy = y5; yy < y5 + h5; yy++) for (int xx = x5; xx < x5 + w5; xx++) { int i5 = (yy * sw5 + xx) * 4; p5[i5] = c5; p5[i5 + 3] = 255; } };
      box5(2, 2, 5, 5, 200); box5(20, 20, 5, 5, 100); box5(21, 21, 2, 2, 50);
      s5.Load(new PaintLayer { Doc = new PaintDoc(sw5, sw5, p5), Name = "a" }); s5.Load(new PaintLayer { Doc = new PaintDoc(sw5, sw5, null), Name = "b" }); s5.Active = 0;
      Func<byte[], int> ink5 = b5 => { int n5 = 0; for (int i5 = 3; i5 < b5.Length; i5 += 4) if (b5[i5] != 0) n5++; return n5; };
      var m5 = Bucket.Blob(p5, sw5, sw5, 21, 21); int c51 = 0; foreach (bool q5 in m5) if (q5) c51++; Eq("sel blob", c51 + "", "25");
      int c52 = 0; foreach (bool q5 in Bucket.Region(p5, sw5, sw5, 20, 20, 0.05f, true)) if (q5) c52++; Eq("sel color", c52 + "", "21");
      s5.FloatTo(m5, new[] { 20, 20, 25, 25 }, -10, -5); s5.FloatTo(m5, new[] { 20, 20, 25, 25 }, -18, -18); s5.EndMove(true); s5.Compose();
      Eq("sel move", s5.Flat[(3 * sw5 + 3) * 4] + "/" + ink5(s5.Flat), "50/25"); s5.Undo(); s5.Compose(); Eq("sel move undo", ink5(s5.Flat) + "/" + s5.UndoCount, "50/0");
      s5.FloatTo(m5, new[] { 20, 20, 25, 25 }, 3, 3); s5.EndMove(false); s5.Compose(); Eq("sel cancel", ink5(s5.Flat) + "/" + s5.Busy, "50/False");
      Eq("sel send", s5.SendSel(m5, 1, null) + " " + ink5(s5.Layers[0].Doc.Px) + " " + ink5(s5.Layers[1].Doc.Px) + " " + s5.Active + " " + s5.UndoCount, "True 25 25 1 1");
      s5.Undo(); Eq("sel send undo", ink5(s5.Layers[0].Doc.Px) + " " + ink5(s5.Layers[1].Doc.Px), "50 0"); s5.Active = 0;
      Eq("sel new", s5.SendSel(m5, -1, "c") + " " + s5.Layers.Count + " " + ink5(s5.Layers[0].Doc.Px) + " " + ink5(s5.Layers[1].Doc.Px) + " " + s5.UndoCount, "True 3 25 25 1");
      s5.Undo(); Eq("sel new undo", s5.Layers.Count + " " + ink5(s5.Layers[0].Doc.Px) + " " + s5.Active, "2 50 0"); s5.Redo(); Eq("sel new redo", s5.Layers.Count + " " + ink5(s5.Layers[1].Doc.Px), "3 25");
      // 크기: 두 배, 반으로 줄였다 원래대로, 되돌리기
      s5.Undo(); s5.Active = 0; var bx5 = new[] { 20, 20, 25, 25 }; var pc5 = new PaintPiece(s5.Cur.Doc.Px, sw5, m5, bx5); byte[] o5 = (byte[])s5.Cur.Doc.Px.Clone();
      s5.ScaleTo(m5, bx5, pc5, new[] { 8, 8, 18, 18 }, true); s5.EndMove(true); Eq("sel size x2", ink5(s5.Cur.Doc.Px) + " " + s5.Cur.Doc.Px[(10 * sw5 + 10) * 4] + " " + s5.Cur.Doc.Px[(17 * sw5 + 17) * 4] + " " + s5.UndoCount, "125 50 100 1");
      var bm5 = pc5.Mask(new[] { 8, 8, 18, 18 }, sw5, sw5, true); int c53 = 0; foreach (bool q5 in bm5) if (q5) c53++; Eq("sel size mask", c53 + "", "100");
      s5.ScaleTo(bm5, new[] { 8, 8, 18, 18 }, pc5, new[] { 10, 10, 12, 12 }, false); s5.ScaleTo(bm5, new[] { 8, 8, 18, 18 }, pc5, bx5, false); s5.EndMove(true);
      Eq("sel size back", System.Linq.Enumerable.SequenceEqual(o5, s5.Cur.Doc.Px) + "", "True"); s5.Undo(); s5.Undo(); Eq("sel size undo", System.Linq.Enumerable.SequenceEqual(o5, s5.Cur.Doc.Px) + " " + s5.UndoCount, "True 0");
      s5.ScaleTo(m5, bx5, pc5, new[] { -50, -50, 50, 50 }, false); s5.ScaleTo(m5, bx5, pc5, new[] { 40, 40, 60, 60 }, false); Eq("sel size out", ink5(s5.Cur.Doc.Px) + "", "25"); s5.EndMove(false); Eq("sel size cancel", System.Linq.Enumerable.SequenceEqual(o5, s5.Cur.Doc.Px) + "", "True");
      var fl5 = new byte[400]; for (int i5 = 0; i5 < 400; i5 += 4) { fl5[i5] = 200; fl5[i5 + 3] = 255; } var al5 = new bool[100]; for (int i5 = 0; i5 < 100; i5++) al5[i5] = true; int[] cl5; bool ok5 = true;
      foreach (int t5 in new[] { 1, 3, 7, 13, 27 }) { var d5 = new PaintPiece(fl5, 10, al5, new[] { 0, 0, 10, 10 }).Draw(new[] { 0, 0, t5, 28 - t5 }, 30, 30, false, out cl5); for (int i5 = 0; i5 < d5.Length; i5 += 4) if (d5[i5] != 200 || d5[i5 + 3] != 255) ok5 = false; } Eq("sel size flat", ok5 + "", "True");
      var bg5 = new PaintPiece(new byte[2000 * 2000 * 4], 2000, new bool[4000000], new[] { 0, 0, 2000, 2000 }); var w5s = System.Diagnostics.Stopwatch.StartNew(); bg5.Draw(new[] { 0, 0, 1900, 1900 }, 2000, 2000, false, out cl5); Console.WriteLine("크기 2000: " + w5s.ElapsedMilliseconds + "ms");
      // 긴 이름 줄이기
      { Func<string, float> wd = q => q.Length * 10; Eq("fit same", TextCut.Fit("abcdef", 60, wd), "abcdef"); Eq("fit cut", TextCut.Fit("ae28a6d7-b5ba-4d05", 100, wd), "ae28a6d7-…"); Eq("fit tiny", TextCut.Fit("abc", 5, wd), "…");
        Eq("fit space", TextCut.Fit("ab cdefg", 40, wd), "ab…"); Eq("fit emoji", TextCut.Fit("ab\U0001F600cdef", 40, wd), "ab…"); Eq("fit line", TextCut.Fit("a\r\nb", 40, wd), "a b"); }
      // 같은 키가 여러 칸: 다 눌리고 노트도 다 나와요. 시작선은 따로 맞추기를 켠 키뷰어만 자기 윗줄에
      { string kp9 = ""; for (int i9 = 0; i9 < 4; i9++) kp9 += (i9 > 0 ? "," : "") + "{\"id\":\"q" + i9 + "\",\"dx\":" + (i9 < 2 ? i9 * 70 : 300 + (i9 - 2) * 70) + ",\"dy\":" + (i9 < 2 ? 0 : 50 + (i9 - 2) * 70) + ",\"width\":60,\"height\":60@" + i9 + "}";
        Func<string, Scene> mk9 = near => { string s9 = kp9; for (int i9 = 0; i9 < 4; i9++) s9 = s9.Replace("@" + i9, i9 >= 2 ? near : ""); return new Scene(Preset.Load("{\"keys\":{\"t\":[\"A\",\"B\",\"A\",\"B\"]},\"keyPositions\":{\"t\":[" + s9 + "]}}"), "t", 1, new PngGfx()); };
        Func<Scene, string> ys9 = q => { var c9 = new List<DrawCmd>(); q.Apply(new InputEvent { Labels = new[] { "A" }, Down = true, Time = 0 }); q.Apply(new InputEvent { Labels = new[] { "B" }, Down = true, Time = 0 }); q.BuildCommands(0.25, c9); var set = new SortedDictionary<float, float>(); foreach (var q9 in c9) if (q9.Snap) { float b9; float e9 = (float)Math.Round(q9.Y + q9.H); if (!set.TryGetValue(q9.X, out b9) || e9 > b9) set[q9.X] = e9; } var o9 = new List<string>(); foreach (var kv in set) o9.Add(kv.Key + ":" + kv.Value); return string.Join(" ", o9.ToArray()) + " x" + q.PressSerial; };
        Eq("dup notes", ys9(mk9("")), "0:0 70:0 300:0 370:0 x2"); Eq("dup own line", ys9(mk9(",\"noteAutoYNear\":true")), "0:0 70:0 300:50 370:50 x2");
        // 새로 붙인 키뷰어가 더 위에 있어도 원래 키뷰어의 노트는 제자리
        var up9 = new Scene(Preset.Load("{\"keys\":{\"t\":[\"A\",\"A\"]},\"keyPositions\":{\"t\":[{\"dx\":0,\"dy\":100,\"width\":60,\"height\":60},{\"dx\":300,\"dy\":0,\"width\":60,\"height\":60,\"noteAutoYNear\":true}]}}"), "t", 1, new PngGfx()); Eq("dup above", ys9(up9), "0:100 300:0 x2");
        // 바로 옆에 붙인 키 하나는 옆 키들과 같은 선
        var nb9 = new Scene(Preset.Load("{\"keys\":{\"t\":[\"A\",\"B\",\"A\"]},\"keyPositions\":{\"t\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":0,\"dy\":70,\"width\":60,\"height\":60},{\"dx\":70,\"dy\":70,\"width\":60,\"height\":60,\"noteAutoYNear\":true}]}}"), "t", 1, new PngGfx()); Eq("dup beside", ys9(nb9), "0:0 70:0 x2");
        var ks9 = new List<KeySpot>(); int n9 = 0; foreach (var p9 in new[] { new[] { 100, 3 }, new[] { 0, 0 }, new[] { 50, 70 }, new[] { 0, 68 } }) ks9.Add(new KeySpot(new Dictionary<string, object> { { "dx", (double)p9[0] }, { "dy", (double)p9[1] }, { "width", 60.0 }, { "height", 60.0 } }, n9++)); KeySpot.Order(ks9); Eq("key order", string.Join(",", ks9.ConvertAll(q => q.Index + "").ToArray()), "1,0,3,2"); }
      // 노트 이미지: 그림이 노트보다 길면 노트가 지나간 뒤에도 남고, 다 지나가면 사라져요
      { var ln = new NoteLane(); var sn = new List<KeyValuePair<float, float>>(); var rn = new List<KeyValuePair<float, float>>(); Func<List<KeyValuePair<float, float>>, string> pr8 = l8 => string.Join(" ", l8.ConvertAll(q => Math.Round(q.Key) + "~" + Math.Round(q.Value)).ToArray());
        ln.Press(0); ln.Visible(1, 400, 300, sn, 50, rn); Eq("nimg hold", pr8(sn) + " | " + pr8(rn), "0~300 | 0~400"); ln.Release(1.0); ln.Visible(1.5, 400, 300, sn, 50, rn); Eq("nimg up", pr8(sn) + " | " + pr8(rn), "200~300 | 200~600");
        ln.Visible(1.8, 400, 300, sn, 50, rn); Eq("nimg gone", sn.Count + " " + rn.Count + " " + ln.Notes.Count, "0 0 0");
        ln.Press(2); ln.Release(2.05); ln.Visible(2.8, 400, 300, sn, 50, rn); Eq("nimg tail", pr8(sn) + " | " + pr8(rn) + " " + ln.Notes.Count, " | 300~320 1"); ln.Visible(2.9, 400, 300, sn, 50, rn); Eq("nimg tail end", rn.Count + " " + ln.Notes.Count, "0 0");
        // 페이드 끝에서 잘리고, 트랙 밖으로 안 나가고, 넓이가 맞는지
        var qm = new QuadMesh(); NoteImageMesh.One(qm, 60, 300, 230, 40, 100, 1, 50); Eq("nimg one", qm.Count + " " + qm.X[0] + "~" + qm.X[1] + " y " + qm.Y[0] + "/" + qm.Y[4] + "/" + qm.Y[7] + " v " + Math.Round(qm.V[0], 2) + " a " + qm.A[0] + "/" + qm.A[4], "8 10~50 y 0/50/70 v 0.7 a 0/1");
        var rg = new Random(5); bool good = true; string why = "";
        for (int it = 0; it < 4000; it++)
        {
            var sp8 = new NoteImageMesh.Shape { W = 1 + (float)rg.NextDouble() * 200, H = 20 + (float)rg.NextDouble() * 600, Alpha = 1, Px = 1 / (0.3f + (float)rg.NextDouble() * 3), Fade = NoteBaker.PackFade(rg.Next(3) == 0 ? 0 : rg.Next(0, 500), rg.Next(2) == 0 ? 0 : rg.Next(0, 500)) };
            sp8.Lo = (float)rg.NextDouble() * sp8.H; sp8.Hi = sp8.Lo + (float)rg.NextDouble() * (sp8.H - sp8.Lo); sp8.Rx = rg.Next(3) == 0 ? 0 : (float)rg.NextDouble() * sp8.W / 2; sp8.Ry = sp8.Rx; sp8.Ix = rg.Next(2) * rg.Next(0, 20); sp8.Iy = rg.Next(2) * rg.Next(0, 20); sp8.Du = 1 / sp8.W; sp8.Dv = 1 / sp8.H;
            qm.Clear(); NoteImageMesh.Fill(qm, ref sp8);
            double area = 0;
            for (int i8 = 0; i8 < qm.Count; i8 += 4)
            {
                bool solid = qm.A[i8] == qm.A[i8 + 1]; // 띠(바깥이 투명)는 빼고
                if (solid && !(qm.A[i8 + 1] == 0 && qm.A[i8 + 2] == 0 && qm.X[i8] != qm.X[i8 + 3] && qm.Y[i8] != qm.Y[i8 + 1])) for (int k8 = 0; k8 < 4; k8++) { int j8 = i8 + (k8 + 1) % 4; area += qm.X[i8 + k8] * qm.Y[j8] - qm.X[j8] * qm.Y[i8 + k8]; }
                for (int k8 = 0; k8 < 4; k8++) { float x8 = qm.X[i8 + k8], y8 = qm.Y[i8 + k8], a8 = qm.A[i8 + k8]; if (float.IsNaN(x8 + y8 + a8 + qm.U[i8 + k8] + qm.V[i8 + k8]) || a8 < 0 || a8 > 1 || x8 < -sp8.Px || x8 > sp8.W + sp8.Px || sp8.H - y8 < sp8.Lo - sp8.Px || sp8.H - y8 > sp8.Hi + sp8.Px) { good = false; why = it + ": " + x8 + "," + y8 + "," + a8; } }
            }
            float iw = sp8.W - 2 * sp8.Ix, ih = sp8.Hi - sp8.Lo - 2 * sp8.Iy;
            if (iw > 0.02f && ih > 0.02f && sp8.Fade == 0) { double rx8 = Math.Min(sp8.Rx, iw / 2), ry8 = Math.Min(sp8.Ry, ih / 2); double want = iw * ih - (rx8 > sp8.Px * 0.5 && ry8 > sp8.Px * 0.5 ? (4 - Math.PI) * rx8 * ry8 : 0); if (Math.Abs(area / 2 - want) > want * 0.06 + 0.05) { good = false; why = it + " 넓이 " + area / 2 + " != " + want; } }
        }
        Eq("nimg fuzz", good + why, "True"); }
      // 일괄 이미지: 왼쪽 빨강·오른쪽 파랑 이미지를 (0,0)~(200,100)에 깔고 키 자리만
      { var bi = new Img { W = 200, H = 100, Rgba = new byte[200 * 100 * 4] }; for (int i7 = 0; i7 < 20000; i7++) { bi.Rgba[i7 * 4 + (i7 % 200 < 100 ? 0 : 2)] = 255; bi.Rgba[i7 * 4 + 3] = 255; }
        var ks = new KeySlice(bi, 0, 0, 200, 100); int w7 = 0, h7 = 0; Func<byte[], int, int, string> at7 = (p7, x7, y7) => { int o7 = (y7 * w7 + x7) * 4; return p7[o7] + "," + p7[o7 + 2] + "," + p7[o7 + 3]; };
        var c7 = ks.Cut(100, 50, 40, 20, 0, out w7, out h7); Eq("slice", w7 + "x" + h7 + " " + at7(c7, 5, 5) + " " + at7(c7, 75, 5), "80x40 255,0,255 0,255,255");
        c7 = ks.Cut(100, 50, 40, 20, 180, out w7, out h7); Eq("slice 180", at7(c7, 5, 5) + " " + at7(c7, 75, 5), "0,255,255 255,0,255");
        c7 = ks.Cut(100, 50, 20, 40, 90, out w7, out h7); Eq("slice 90", at7(c7, 20, 5) + " " + at7(c7, 20, 75), "0,255,255 255,0,255");
        c7 = ks.Cut(200, 50, 40, 20, 0, out w7, out h7); Eq("slice half", at7(c7, 5, 5) + " " + c7[(5 * w7 + 75) * 4 + 3], "0,255,255 0");
        Eq("slice out", (ks.Cut(300, 50, 40, 20, 0, out w7, out h7) == null) + "", "True"); }
      // 스크래치: 같은 씨앗이면 같은 색, 여러 색이 나오고, 획을 겹쳐도 색이 그대로
      { var sd = new PaintDoc(200, 200, null); var ik = new ScratchInk(5, 40, 0); sd.Begin(PaintTool.Pen, 300, 1, 1, new RGBA(0, 0, 0, 1), 0, ik); sd.Line(100, 100, 101, 101); sd.End(); var a6 = (byte[])sd.Px.Clone();
        sd.Begin(PaintTool.Pen, 20, 1, 1, new RGBA(0, 0, 0, 1), 0, new ScratchInk(5, 40, 0)); sd.Line(0, 0, 200, 200); sd.End(); Eq("scratch same", System.Linq.Enumerable.SequenceEqual(a6, sd.Px) + "", "True");
        for (int st6 = 0; st6 < 3; st6++) { var hs = new System.Collections.Generic.HashSet<int>(); var k6 = new ScratchInk(9, 40, st6); for (int y6 = 0; y6 < 400; y6 += 4) for (int x6 = 0; x6 < 400; x6 += 4) { float r6, g6, b6; k6.At(x6, y6, out r6, out g6, out b6); if (r6 < 0 || r6 > 255 || g6 < 0 || g6 > 255 || b6 < 0 || b6 > 255) hs.Clear(); hs.Add((r6 > 170 ? 1 : 0) | (g6 > 170 ? 2 : 0) | (b6 > 170 ? 4 : 0)); } Eq("scratch hues " + st6, (hs.Count >= 5) + "", "True"); }
        sd.Begin(PaintTool.Pen, 20, 1, 1, new RGBA(0, 0, 0, 1)); sd.Line(100, 100, 100, 100); sd.End(); Eq("pen after scratch", sd.Px[(100 * 200 + 100) * 4] + "", "0"); }
      // 배경을 맨 아래 레이어로
      int lc5 = s5.Layers.Count, uc5 = s5.UndoCount; var cur5 = s5.Cur; var bf5 = new PaintPiece(fl5, 10, al5, new[] { 0, 0, 10, 10 }).DrawFull(new[] { 5, -5, 25, 35 }, sw5, sw5, false);
      Eq("back add", s5.AddBottom("bg", bf5, 1) + " " + (s5.Layers.Count - lc5) + " " + ReferenceEquals(s5.Cur, cur5) + " " + ink5(s5.Layers[0].Doc.Px), "True 1 True 600"); s5.Compose(); Eq("back over", s5.Flat[(20 * sw5 + 20) * 4] + " " + s5.Flat[(15 * sw5 + 15) * 4], "100 200");
      s5.Undo(); Eq("back undo", (s5.Layers.Count - lc5) + " " + ReferenceEquals(s5.Cur, cur5) + " " + (s5.UndoCount - uc5), "0 True 0");
      s5.Active = 0; Eq("sel erase", s5.EraseSel(m5) + " " + ink5(s5.Layers[0].Doc.Px) + " " + s5.EraseSel(m5), "True 25 False");
    }
    // 3D 보기: 각도 0이면 2D와 같고, 되돌려 찾기가 맞고, 순서 바꾸기
    {
      var s3 = new Stack3D { Cx = 100, Cy = 50, Sx = 400, Sy = 300, Zoom = 2 }; float u3, v3;
      s3.Layer(70, 0).Apply(110, 60, out u3, out v3); Eq("3d flat", u3 + "," + v3, "420,320");
      s3.Dir = Spin.Of(35, 25); var m3 = s3.Layer(40, 12); m3.Apply(33, -7, out u3, out v3); m3.Invert(u3, v3, out u3, out v3); Eq("3d back", Math.Round(u3, 2) + "," + Math.Round(v3, 2), "33,-7");
      float fx3, fy3, bx3, by3; s3.Layer(50, 0).Apply(100, 50, out fx3, out fy3); s3.Layer(-50, 0).Apply(100, 50, out bx3, out by3); Eq("3d front", (fx3 > bx3) + "" + (fy3 < by3), "TrueTrue");
      s3.Dir = Spin.None; string sb3 = "" + s3.Behind; for (int q3 = 0; q3 < 18; q3++) { s3.Dir = Spin.Of(10, 0) * s3.Dir; if (q3 % 6 == 5) sb3 += s3.Behind; }
      s3.Layer(0, 0).Apply(110, 60, out u3, out v3); Eq("3d around", sb3 + Math.Round(u3, 2) + "," + Math.Round(v3, 2), "FalseFalseTrueTrue380,320"); // 반 바퀴: 좌우가 뒤집혀 보여요
      bool lean3 = false; for (int q3 = 0; q3 < 360; q3 += 15) for (int w3 = -85; w3 <= 85; w3 += 17) { s3.Dir = Spin.Of(q3, w3); var pl3 = s3.Layer(20, 0); if (Math.Abs(pl3.B) > 1e-4 || pl3.D <= 0) lean3 = true; }
      Eq("3d upright", lean3 + "", "False"); // 어느 각도에서도 옆으로 안 기울고 위아래가 안 뒤집혀요
      Func<string, string> lv = q3 => { var l3 = new List<string>(q3.Split(' ')); return string.Join("|", Stack3D.Levels(l3, w3 => w3.Length > 1 && w3[1] != 'h' ? w3.Substring(1) : null, w3 => w3.EndsWith("h")).ConvertAll(w3 => string.Join("", w3.ConvertAll(o3 => o3.Substring(0, 1)).ToArray())).ToArray()); };
      Eq("3d levels", lv("a b1 c1 d e2 fh g2 h2 ih j k1"), "a|bc|d|efgh|i|j|k");
      Func<int, string, string> mv = (at, how) => { var l3 = new List<string> { "a", "b", "h", "c", "d" }; bool ok3 = Stack3D.Move(l3, at, how, q3 => q3 == "h"); return string.Join("", l3.ToArray()) + ok3; };
      Eq("3d move", mv(4, "up") + " " + mv(3, "up") + " " + mv(0, "up") + " " + mv(4, "top") + " " + mv(1, "down") + " " + mv(0, "bottom") + " " + mv(4, "down"), "abhdcTrue achbdTrue abhcdFalse dabhcTrue achbdTrue bhcdaTrue abhcdFalse");
    }
    // 키에 붙은 이미지: 누르는 애니메이션·끌기·숨기기를 키와 같이
    {
      Func<string, string, string> run = (aKey, aSp) =>
      {
        var pr = Preset.Load("{\"keys\":{\"4key\":[\"A\",\"B\"]},\"keyPositions\":{\"4key\":[{\"id\":\"k1\",\"dx\":0,\"dy\":0,\"width\":100,\"height\":100,\"idleTransparent\":true,\"activeTransparent\":true,\"pressAnim\":20,\"pressAnimMs\":100" + aKey + "},{\"dx\":200,\"dy\":0,\"width\":60,\"height\":60}]},\"spritePositions\":{\"4key\":[{\"dx\":70,\"dy\":40,\"width\":20,\"height\":20,\"zIndex\":9,\"baseImage\":\"dmnote-local-image://a\"" + aSp + "}]},\"embeddedLocalImages\":[{\"imageId\":\"a\",\"extension\":\"png\",\"dataBase64\":\"iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAYAAACp8Z5+AAAAEklEQVR4nGP4z8DwHxkzkC4AADxAH+HggXe0AAAAAElFTkSuQmCC\"}]}");
        var sc = new Scene(pr, "4key", 1f, new PngGfx(), new BakeCache()); var cm = new List<DrawCmd>(); string o = "";
        Action<double> shot = at => { sc.BuildCommands(at, cm); string aG = "-"; foreach (var aC in cm) if (aC.Affine) aG = Math.Round(aC.E, 1) + "," + Math.Round(aC.F, 1) + "," + Math.Round(aC.W * aC.A, 1); o += aG + " "; };
        shot(0); sc.Apply(new InputEvent { Labels = new[] { "A" }, Down = true, Time = 1 }); shot(1.035); shot(2);
        sc.OffKind = 0; sc.OffIndex = 0; sc.OffX = 5; shot(3); return o.Trim();
      };
      Eq("attach none", run("", ""), "70,40,20 70,40,20 70,40,20 70,40,20");
      Eq("attach anim", run("", ",\"attachKey\":\"k1\""), "70,40,20 66,42,16 70,40,20 75,40,20");
      Eq("attach held", run("", ",\"attachKey\":\"k1\",\"attachShow\":\"held\""), "- 66,42,16 70,40,20 75,40,20");
      Eq("attach hidden", run(",\"hidden\":true", ",\"attachKey\":\"k1\""), "- - - -");
      Eq("attach gone", run("", ",\"attachKey\":\"zz\""), "70,40,20 70,40,20 70,40,20 70,40,20");
    }
    // 눌렀을 때 모양·카운터
    {
      var pr4 = Preset.Load("{\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"borderWidth\":2,\"borderRadius\":8,\"pixelSize\":4,\"inactiveImage\":\"dmnote-local-image://a\",\"activeBorderWidth\":5,\"activePixelSize\":0,\"activeImageDim\":false,\"counter\":{\"fontSize\":11,\"gap\":2,\"active\":{\"fontSize\":22,\"enabled\":false}}}]},\"embeddedLocalImages\":[{\"imageId\":\"a\",\"extension\":\"png\",\"dataBase64\":\"AAAA\"}]}");
      var k4 = pr4.BuildTab("4key").Keys[0]; var fi = KeyStyle.Resolve(k4, false, pr4); var fa = KeyStyle.Resolve(k4, true, pr4);
      Eq("look idle", fi.BorderWidth + "/" + fi.Radius + "/" + fi.Pixel + "/" + fi.ImageBrightness, "2/8/4/1");
      Eq("look active", fa.BorderWidth + "/" + fa.Radius + "/" + fa.Pixel + "/" + fa.ImageBrightness, "5/8/0/1");
      k4.Raw["activeImageHidden"] = true; fa = KeyStyle.Resolve(k4, true, pr4); Eq("look no image", (fa.Image == null) + "" + fa.ShowText, "TrueTrue");
      var ci = CounterSettings.Parse(J.Raw(k4.Raw, "counter")); var ca = CounterSettings.ParseActive(J.Raw(k4.Raw, "counter"));
      Eq("counter states", ci.FontSize + "/" + ci.Enabled + "/" + ca.FontSize + "/" + ca.Gap + "/" + ca.Enabled, "11/True/22/2/False");
    }
    // 누끼: 단색 배경 (흰 배경의 검은 고리 + 안쪽 흰색), 섞인 경계는 반투명
    {
      int nw = 40; var np = new byte[nw * nw * 4];
      for (int i = 0; i < nw * nw; i++) { int x = i % nw - 20, y = i / nw - 20; double r = System.Math.Sqrt(x * x + y * y); byte v = (byte)(r < 8 || r > 15 ? 255 : r > 14 ? 128 : 0); np[i * 4] = np[i * 4 + 1] = np[i * 4 + 2] = v; np[i * 4 + 3] = 255; }
      var bg0 = Cutout.FlatEdge(np, nw, nw); Eq("cut bg", bg0[0] + "", "255");
      var keep = Cutout.Apply(np, nw, nw, Cutout.Flood(np, nw, nw, bg0, 0.1f, -1, -1, false), bg0);
      var hole = Cutout.Apply(np, nw, nw, Cutout.Flood(np, nw, nw, bg0, 0.1f, -1, -1, true), bg0);
      int mid = (20 * nw + 20) * 4; Eq("cut inside", keep[3] + "/" + keep[mid + 3] + "/" + hole[mid + 3], "0/255/0");
      int ed = (20 * nw + 35) * 4; Eq("cut edge", (keep[ed + 3] > 110 && keep[ed + 3] < 150) + "/" + (keep[ed] < 30), "True/True");
      var ps = new PaintStack(nw, nw); ps.Load(new PaintLayer { Doc = new PaintDoc(nw, nw, np), Name = "a" });
      Eq("cut set", ps.SetPixels(keep) + "/" + ps.SetPixels(keep) + "/" + ps.UndoCount, "True/False/1"); ps.Undo(); Eq("cut undo", ps.Cur.Doc.Px[3] + "", "255");
      // 이어서 고치기: 지운 안쪽을 다시 살리고, 딴 곳을 지우고, 0%면 칠한 곳만
      float[] a9; var b9 = Cutout.Uncut(hole, np, out a9); Eq("cut uncut", b9[3] + "/" + a9[0] + "/" + a9[20 * nw + 20] + "/" + a9[20 * nw + 31], "255/0/0/1");
      var k9 = CutHint.Stroke(b9, a9, nw, nw, new List<float> { 20, 20 }, 2, true, 0.6f, null); Eq("cut grow", (k9[20 * nw + 25] > 0.9f) + "/" + (k9[2 * nw + 2] < 0.1f), "True/True");
      k9 = CutHint.Stroke(b9, a9, nw, nw, new List<float> { 20, 20 }, 2, true, 0, null); Eq("cut only", (k9[20 * nw + 20] > 0.9f) + "/" + k9[20 * nw + 25], "True/0");
      k9 = CutHint.Stroke(b9, a9, nw, nw, new List<float> { 31, 20 }, 1.5f, false, 0.8f, null); Eq("cut erase", (k9[20 * nw + 31] < 0.1f) + "", "True");
      if (System.IO.File.Exists("data/cutout.bin")) { var pr = new CutNet(System.IO.File.ReadAllBytes("data/cutout.bin")); int calls = 0; Eq("cut stop", (Cutout.Ai(pr, np, nw, nw, null, () => ++calls > 3) == null) + "", "True"); }
    }
    // 누른 횟수 직접 정하기
    {
      Eq("count parse", string.Join(",", new[]{"0","12,345"," 7 ","","abc","-5","1.5","999999999999"}.Select(q => StatsTracker.ParseCount(q) + "").ToArray()), "0,12345,7,-1,-1,-1,-1,99999999");
      var prc = Preset.Load("{\"keys\":{\"4key\":[\"A\",\"B\",\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":70,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":140,\"dy\":0,\"width\":60,\"height\":60}]}}");
      var stc = new Scene(prc, "4key", 1, new PngGfx()); var sts = stc.Stats; double tc = 1;
      System.Action<string> hit = q => { stc.Apply(new InputEvent { Labels = new[]{q}, Down = true, Time = tc }); stc.Apply(new InputEvent { Labels = new[]{q}, Down = false, Time = tc + 0.05 }); tc += 0.1; stc.Pump(tc); };
      hit("A"); hit("B"); sts.Dirty = false; sts.SetCount("A", 500); Eq("count set", sts.CountOf("A") + "/" + sts.CountOf("B") + "/" + sts.Total + sts.Dirty, "500/1/501True");
      hit("A"); Eq("count goes on", sts.CountOf("A") + "/" + sts.Total, "501/502");
      stc.HoldCounts = true; hit("A"); stc.HoldCounts = false; Eq("count hold", sts.CountOf("A") + "", "501");
      sts.SetCount("A", 0); Eq("count zero", sts.CountOf("A") + "/" + sts.Total + "/" + sts.KeyCounts.Count, "0/1/1");
      for (int i7 = 0; i7 < 30; i7++) sts.SetCount("Z" + i7, int.MaxValue); Eq("count big", sts.Total + "", int.MaxValue + ""); hit("B"); Eq("count big2", sts.Total + "", int.MaxValue + "");
    }
    // 이미지 그림자
    {
      Func<string, ImageAdjust> ia = t => ImageAdjust.Parse((Dictionary<string, object>)Json.Parse(t));
      var is0 = ia("{\"imageShadow\":{\"enabled\":false,\"offsetY\":4}}"); Eq("ishadow off", is0.Around + "" + is0.AroundKey(1, 1), "False");
      var cs0 = new Canvas(20, 10); for (int y = 2; y < 8; y++) for (int x = 5; x < 15; x++) cs0.Px[(y * 20 + x) * 4 + 3] = cs0.Px[(y * 20 + x) * 4] = 1;
      var is1 = ia("{\"imageShadow\":{\"color\":\"rgba(0,0,255,0.5)\",\"offsetX\":3,\"offsetY\":-4,\"blur\":0}}"); var pd1 = is1.Pads(1, 1); var cs1 = is1.Surround(cs0, 1, 1);
      Func<Canvas, int[], int, int, string> ipx = (cz, pz, xz, yz) => { int iz = ((yz + pz[1]) * cz.W + xz + pz[0]) * 4; return string.Join(",", Enumerable.Range(0, 4).Select(q => Math.Round(cz.Px[iz + q], 2) + "").ToArray()); };
      Eq("ishadow size", string.Join(",", pd1.Select(q => q + "").ToArray()) + "/" + cs1.W + "x" + cs1.H, "0,5,4,0/24x15");
      Eq("ishadow hard", ipx(cs1, pd1, 5, 2) + " " + ipx(cs1, pd1, 17, 3) + " " + ipx(cs1, pd1, 8, -2) + " " + ipx(cs1, pd1, 7, -2) + " " + ipx(cs1, pd1, 18, 0) + " " + ipx(cs1, pd1, 5, 7), "1,0,0,1 0,0,0.5,0.5 0,0,0.5,0.5 0,0,0,0 0,0,0,0 1,0,0,1");
      // 흐려도 그림자의 양은 그대로이고 가운데는 민 만큼 (크게 흐릴 때는 줄여서 계산)
      foreach (int bl in new[] { 4, 24, 90 })
      {
        var sq = new Canvas(200, 200); for (int y = 60; y < 140; y++) for (int x = 60; x < 140; x++) sq.Px[(y * 200 + x) * 4 + 3] = 1;
        var isb = ia("{\"imageShadow\":{\"color\":\"rgb(255,255,255)\",\"offsetX\":40,\"offsetY\":10,\"blur\":" + bl + "}}"); var pdb = isb.Pads(1, 1); var csb = isb.Surround(sq, 1, 1);
        double sum = 0, mx = 0, my = 0, edge = 0; for (int y = 0; y < csb.H; y++) for (int x = 0; x < csb.W; x++) { double al = csb.Px[(y * csb.W + x) * 4]; sum += al; mx += al * (x + 0.5); my += al * (y + 0.5); if (x == 0 || y == 0 || x == csb.W - 1 || y == csb.H - 1) edge = Math.Max(edge, al); }
        // 흰색 그림자만 세요 (그림은 검정이라 R이 0). 그림에 가린 만큼은 빠져요
        if (edge > 0.01) Eq("ishadow edge " + bl, edge + "", "0");
        var far = ia("{\"imageShadow\":{\"color\":\"rgb(255,255,255)\",\"offsetX\":400,\"offsetY\":10,\"blur\":" + bl + "}}"); var pdf = far.Pads(1, 1); var csf = far.Surround(sq, 1, 1);
        sum = mx = my = 0; for (int y = 0; y < csf.H; y++) for (int x = 0; x < csf.W; x++) { double al = csf.Px[(y * csf.W + x) * 4]; sum += al; mx += al * (x + 0.5); my += al * (y + 0.5); }
        Eq("ishadow blur " + bl, (Math.Abs(sum - 6400) < 40) + " " + Math.Round(mx / sum - pdf[0]) + "," + Math.Round(my / sum - pdf[1]), "True 500,110");
      }
      var is2 = ia("{\"imageOutlineWidth\":3,\"imageShadow\":{\"offsetX\":0,\"offsetY\":0,\"blur\":0,\"color\":\"#00F\"}}"); Eq("ishadow outline", ipx(is2.Surround(cs0, 1, 1), is2.Pads(1, 1), 3, 4) + "/" + is2.Surround(cs0, 1, 1).W + "=" + (20 + is2.Pads(1, 1)[0] + is2.Pads(1, 1)[2]), "1,1,1,1/30=30");
    }
    // 그림판: 여러 레이어 한꺼번에
    {
      var ml = new PaintStack(20, 10);
      foreach (var nm in "abcde") { var mp = new byte[800]; int mi = (5 * 20 + (nm - 'a')) * 4; mp[mi] = 255; mp[mi + 3] = 255; ml.Load(new PaintLayer { Doc = new PaintDoc(20, 10, mp), Name = nm + "" }); }
      Func<string> mo = () => string.Join("", ml.Layers.Select(q => q.Name).ToArray()) + ml.Cur.Name; Func<string, List<PaintLayer>> mg = t => ml.Layers.Where(q => t.Contains(q.Name)).ToList();
      ml.Active = 3; ml.Move(mg("bd"), ml.Layers[4]); Eq("multi top", mo(), "acebdd"); ml.Undo(); Eq("multi top undo", mo(), "abcded"); ml.Redo(); ml.Undo();
      ml.Move(mg("bd"), null); Eq("multi bottom", mo(), "bdaced"); ml.Undo(); int mu = ml.UndoCount; ml.Move(mg("cd"), ml.Layers[1]); Eq("multi same", ml.UndoCount - mu + "", "0");
      Eq("multi all", ml.Remove(mg("abcde")) + "", "False"); ml.Remove(mg("bcd")); Eq("multi del", mo(), "aea"); ml.Undo(); Eq("multi del undo", mo(), "abcded");
      var mdu = ml.Duplicate(mg("bd"), kq => "L" + kq); Eq("multi dup", mo(), "abcdL1L2eL2"); Eq("multi dup n", mdu.Count + "", "2"); ml.Undo();
      ml.SetVisible(mg("bd"), false); Eq("multi hide", string.Join("", ml.Layers.Select(q => q.Visible ? "1" : "0").ToArray()), "10101"); ml.Undo();
      ml.Merge(mg("bd")); Eq("multi merge", mo() + ml.Cur.Doc.Px[(100 + 1) * 4 + 3] + ml.Cur.Doc.Px[(100 + 3) * 4 + 3] + ml.Cur.Doc.Px[(100 + 2) * 4 + 3], "acbeb2552550"); ml.Undo(); Eq("multi merge undo", mo(), "abcded");
      Func<string, int, int, int, int> mpx = (nm, x, y, d0) => ml.Layers.First(q => q.Name == nm).Doc.Px[(y * 20 + x) * 4 + 3];
      ml.Active = 0; ml.AddShape(new PaintShape("rect", 2, 2, 4, 4, new float[4], 255, 0, 0), "s"); ml.Active = ml.Layers.FindIndex(q => q.Name == "d"); mu = ml.UndoCount; float sx0 = ml.Layers.First(q => q.Name == "s").Shape.X;
      ml.MoveTo(3, 1, mg("sbd")); ml.MoveTo(5, 2, mg("sbd")); Eq("multi busy", ml.Busy + "", "True"); ml.EndMove(true);
      Eq("multi move", "" + mpx("b", 6, 7, 0) + mpx("d", 8, 7, 0) + mpx("c", 2, 5, 0) + mpx("b", 1, 5, 0) + "/" + (ml.Layers.First(q => q.Name == "s").Shape.X - sx0) + "/" + (ml.UndoCount - mu) + ml.Cur.Name, "2552552550/5/1d");
      ml.Undo(); Eq("multi move undo", "" + mpx("b", 1, 5, 0) + mpx("d", 3, 5, 0) + mpx("b", 6, 7, 0) + "/" + (ml.Layers.First(q => q.Name == "s").Shape.X - sx0) + ml.Cur.Name, "2552550/0d");
      ml.Redo(); Eq("multi move redo", "" + mpx("b", 6, 7, 0) + "/" + (ml.Layers.First(q => q.Name == "s").Shape.X - sx0), "255/5"); ml.Undo();
      mu = ml.UndoCount; ml.MoveTo(4, 0, mg("sbd")); ml.EndMove(false); Eq("multi cancel", "" + mpx("b", 1, 5, 0) + (ml.UndoCount - mu) + ml.Busy, "2550False");
      ml.SetOpacity(0.5f, mg("bd").ToArray()); ml.SetOpacity(0.4f, mg("bd").ToArray()); Eq("multi opacity", string.Join(" ", ml.Layers.Select(q => q.Opacity + "").ToArray()) + "/" + (ml.UndoCount - mu), "1 1 0.4 1 0.4 1/1");
    }
    // 기능 검색
    {
      Func<string, string, bool> fm = (fq, ft) => Finder.Match(Finder.Words(fq), ft.Split('|'));
      Eq("find", string.Join("", new[] { fm("테두리", "테두리 두께"), fm("테두리두께", "테두리 두께"), fm("두께 테두리", "테두리 두께"), fm("ㅌㄷㄹ", "테두리 두께"), fm("테ㄷ", "테두리 두께"), fm("ㅍㅌ ㅋㄱ", "폰트 크기"), fm("FONT", "폰트 크기|Font size"), fm("y축", "Y축 자동 보정"), fm("이미지포즈", "이미지·포즈"),
        fm("그림자", "테두리 두께"), fm("ㅋㅋ", "폰트 크기"), fm("  ", "폰트"), fm("폰트 노트", "폰트 크기") }.Select(q => q ? "1" : "0").ToArray()), "1111111110000");
      Eq("find typing", string.Join("", new[] { "ㄹ", "라", "랑", "라우", "라운", "라운ㄷ", "라욷", "라운디", "라운딩", "ㄹㅇㄷ", "로", "라눈" }.Select(q => fm(q, "라운딩") ? "1" : "0").ToArray()), "111111011100");
      Eq("find typing2", string.Join("", new[] { fm("호", "회전"), fm("회", "회전"), fm("횢", "회전"), fm("발", "밝기"), fm("밝", "밝기"), fm("ㅍㅌㅋㄱ", "폰트 크기"), fm("ㄺ", "흐림 길이"), fm("ㄼ", "라 배치"), fm("포ㅌ", "폰트"), fm("외ㄱㅅ", "외곽선"), fm("ㄱㄹ", "글로우") }.Select(q => q ? "1" : "0").ToArray()), "11111111111");
      Func<string, string, int> fr = (fq, ft) => Finder.Rank(Finder.Words(fq), ft);
      Eq("find rank", "" + fr("ㄹ", "라운딩") + fr("ㄹ", "노트 라운딩") + fr("ㄹ", "그림자") + fr("ㄹ", "폰트") + fr("색", "배경색") + Finder.OneInitial(Finder.Words("ㄹ")) + Finder.OneInitial(Finder.Words("라")), "012-12TrueFalse");
    }
    // 상자로 고르기: 돌린 요소
    {
      Func<float, float, float, float, float, int> bt = (a1, b1, a2, b2, ro) => Scene.BoxTouches(a1, b1, a2, b2, 0, 0, 100, 100, ro) ? 1 : 0;
      Eq("marquee", "" + bt(-15, -15, 5, 5, 45) + bt(-15, -15, 5, 5, 0) + bt(-15, -15, 30, 30, 45) + bt(-18, 45, 0, 55, 45) + bt(-40, 45, -21, 55, 45) + bt(100, 0, 120, 20, 0) + bt(99, 0, 120, 20, 0) + bt(40, 40, 40, 60, 30) + bt(-500, -500, 500, 500, 30), "011100111");
      // 촘촘히 찍어 본 것과 같은지
      var bz = new Random(3); int bad = 0;
      for (int mq = 0; mq < 400; mq++)
      {
        float bx = bz.Next(-80, 80), by = bz.Next(-80, 80), bw = bz.Next(1, 90), bh = bz.Next(1, 90), ew = bz.Next(5, 80), eh = bz.Next(5, 80), er = bz.Next(-180, 180); bool hit = false, near = false;
        double cr = Math.Cos(er * Math.PI / 180), sr = Math.Sin(er * Math.PI / 180);
        for (int i = 0; i <= 90; i++) for (int j = 0; j <= 90; j++)
        { double qx = bx + bw * i / 90 - ew / 2, qy = by + bh * j / 90 - eh / 2, lx = Math.Abs(qx * cr + qy * sr) - ew / 2, ly = Math.Abs(qy * cr - qx * sr) - eh / 2; if (lx < 0 && ly < 0) hit = true; if (lx < 1.5 && ly < 1.5) near = true; }
        bool got = Scene.BoxTouches(bx, by, bx + bw, by + bh, 0, 0, ew, eh, er); if (hit && !got || got && !near) bad++;
      }
      Eq("marquee sampled", bad + "", "0");
    }
    // 간격: 줄·칸 알아보기
    {
      Func<string, bool[], GapLayout> gmk = (t, ks) => { var bs = t.Split(' ').Select(q => q.Split(',').Select(float.Parse).ToArray()).ToArray(); return new GapLayout(bs.Select(q => q[0]).ToArray(), bs.Select(q => q[1]).ToArray(), bs.Select(q => q[2]).ToArray(), bs.Select(q => q[3]).ToArray(), ks ?? bs.Select(q => true).ToArray()); };
      Func<GapLayout, float, int, string> gpl = (gq, dq, cnt) => { var gx = new float[cnt]; var gy = new float[cnt]; gq.Place(dq, gx, gy); return string.Join(" ", gx.Select((q, i) => q + "," + gy[i]).ToArray()); };
      var g28 = gmk(string.Join(" ", Enumerable.Range(0, 16).Select(i => (100 + i / 2 * 66) + "," + (50 + i % 2 * 70) + ",60,60").ToArray()), null); // 2줄 8칸, 번호는 위아래로 번갈아
      string want1 = string.Join(" ", Enumerable.Range(0, 16).Select(i => (100 + i / 2 * 61) + "," + (50 + i % 2 * 61)).ToArray()), want2 = string.Join(" ", Enumerable.Range(0, 16).Select(i => (100 + i / 2 * 20) + "," + (50 + i % 2 * 20)).ToArray());
      Eq("gap 2x8", gpl(g28, 1, 16) == want1 ? "ok" : gpl(g28, 1, 16), "ok"); Eq("gap -40", gpl(g28, -40, 16) == want2 ? "ok" : gpl(g28, -40, 16), "ok"); Eq("gap -70", gpl(g28, -70, 16).Split(' ')[15], "30,40"); Eq("gap mixed", g28.Current() + "", "NaN");
      Eq("gap row", gpl(gmk("0,0,60,60 70,3,40,60 200,0,60,60", null), 5, 3), "0,0 65,3 110,0"); Eq("gap col", gpl(gmk("0,0,60,60 0,100,60,20", null), 0, 2) + " " + gmk("0,0,60,60 0,100,60,20", null).Current(), "0,0 0,60 40");
      Eq("gap wasd", gpl(gmk("70,0,60,60 0,70,60,60 70,70,60,60 140,70,60,60", null), 1, 4) + " " + gmk("70,0,60,60 0,70,60,60 70,70,60,60 140,70,60,60", null).Current(), "61,0 0,61 61,61 122,61 10"); // 빈 칸이 있어도 W는 S 위
      Eq("gap stagger", gpl(gmk("0,0,60,60 70,0,60,60 140,0,60,60 30,70,60,60 100,70,60,60", null), 1, 5), "0,0 61,0 122,0 30,61 91,61"); // 엇갈린 줄
      Eq("gap tall", gpl(gmk("0,0,60,60 0,70,60,60 70,0,60,130", null), 2, 3), "0,0 0,62 62,0");
      Eq("gap space", gpl(gmk("0,0,60,60 70,0,60,60 140,0,60,60 0,80,200,30", null), 0, 4), "0,0 60,0 120,0 0,60");
      Eq("gap label", gpl(gmk("0,0,60,60 70,0,60,60 80,10,20,20", new[] { true, true, false }), 0, 3), "0,0 60,0 70,10"); // 키 위 글자는 같이
      Eq("gap back", gpl(gmk("0,0,60,60 70,0,60,60 -10,-10,150,80", new[] { true, true, false }), 0, 3), "0,0 60,0 -10,-10"); // 배경은 그대로
      Eq("gap stack", gpl(gmk("0,0,60,60 5,0,60,60", null), 1, 2), "0,0 61,0"); // 다 겹쳐 있으면 한 줄로
    }
    // 숫자 칸 슬라이더
    {
      SlideRange sl1; Eq("slide find", SlideRange.Find("fs", out sl1) + " " + sl1.Lo + "~" + sl1.Hi + " " + SlideRange.Find("acgap", out sl1) + sl1.Lo + " " + SlideRange.Find("shposi", out sl1) + sl1.Hi + " " + SlideRange.Find("없음", out sl1), "True 1~72 True-20 True50 False");
      SlideRange.Find("fs", out sl1); Eq("slide at", sl1.At(-1, false) + " " + sl1.At(0.5f, false) + " " + sl1.At(2, false) + " " + sl1.Fit(150).Hi + " " + sl1.Fit(72).Hi, "1 36 72 200 72");
      SlideRange.Find("rot", out sl1); Eq("slide rot", sl1.At(sl1.T(0), false) + " " + sl1.At(sl1.T(-37), false) + " " + sl1.At(sl1.T(12.3f), true) + " " + sl1.Fit(-300).Lo, "0 -37 12.3 -400");
      var slBad = new List<string>();
      foreach (var id in new[] { "size", "ns1", "gsp", "pms", "tl", "ksens", "csens", "ihue", "vspd", "ns6", "cret" })
      {
        SlideRange.Find(id, out sl1); float pv0 = float.MinValue;
        for (int i = 0; i <= 200; i++) { float x = sl1.At(i / 200f, false); if (x < pv0 || x < sl1.Lo || x > sl1.Hi) slBad.Add(id + i); pv0 = x; if (Math.Abs(sl1.At(sl1.T(x), false) - x) > 0.001f) slBad.Add(id + "/" + x); }
      }
      Eq("slide all", string.Join(" ", slBad.ToArray()), "");
    }
    // 글자 테두리
    {
      var gl1 = new GlyphBitmap { W = 6, H = 10, Left = 1, Top = 9, Advance = 8, A = new byte[60] }; for (int i = 0; i < 60; i++) gl1.A[i] = 255;
      var gr = GlyphRaster.Grow(gl1, 3, false); var gn = GlyphRaster.Grow(gl1, 3, true); Func<GlyphBitmap, int, int, byte> px1 = (q, x, y) => q.A[(q.Top - y) * q.W + x - q.Left];
      Eq("line glyph", gr.Advance + "/" + px1(gr, 3, 5) + "/" + px1(gr, 0, 5) + "/" + px1(gr, -2, 5) + "/" + px1(gr, -3, 5) + "/" + px1(gn, 3, 5) + "/" + px1(gn, 0, 5), "8/255/255/255/0/0/255");
      Eq("line none", ReferenceEquals(GlyphRaster.Grow(gl1, 0, false), gl1) + "", "True");
      var prl = Preset.Load("{\"keys\":{\"4key\":[\"A\",\"B\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"textOutline\":{\"color\":\"#FF0000\",\"width\":3},\"activeTextOutline\":{\"enabled\":false},\"counter\":{\"enabled\":true,\"textOutline\":{\"width\":1.5},\"active\":{\"textOutline\":{\"width\":99}}}},{\"dx\":70,\"dy\":0,\"width\":60,\"height\":60,\"counter\":{\"enabled\":false}}]}}");
      var scl2 = new Scene(prl, "4key", 1, new PngGfx()); var cl2 = new List<DrawCmd>(); Func<string> ln = () => { cl2.Clear(); scl2.BuildCommands(5, cl2); return string.Join(" ", cl2.Where(q => q.Kind == CmdKind.Text).Select(q => q.Text + ":" + (q.Line == null ? "-" : q.Line.Width + (q.Line.Color.R > 0.5f ? "r" : "k"))).ToArray()); };
      Eq("line idle", ln(), "A:3r 0:1.5k B:-"); scl2.Apply(new InputEvent { Labels = new[]{"A"}, Down = true, Time = 1 }); Eq("line held", ln(), "A:- 1:30k B:-");
    }
    // 그림판에 이미지 불러오기
    {
      Func<int[], string> bx = q => string.Join(",", q.Select(z => z + "").ToArray());
      Eq("import box", bx(PaintPiece.FitBox(50, 20, 100, 100)) + " " + bx(PaintPiece.FitBox(400, 200, 100, 100)) + " " + bx(PaintPiece.FitBox(1, 5000, 100, 100)), "25,40,75,60 0,25,100,75 49,0,50,100");
      var bigI = new byte[300 * 100 * 4]; for (int i = 0; i < 300 * 100; i++) { bigI[i * 4 + 1] = 200; bigI[i * 4 + 3] = 255; }
      var pw = PaintPiece.Whole(bigI, 300, 100, 150); Eq("import cap", pw.W + "x" + pw.H, "150x50");
      var stI = new PaintStack(100, 100); stI.Load(new PaintLayer { Doc = new PaintDoc(100, 100, null), Name = "a" }); stI.Load(new PaintLayer { Doc = new PaintDoc(100, 100, null), Name = "b" }); stI.Active = 0;
      var toI = PaintPiece.FitBox(300, 100, 100, 100); Eq("import add", stI.AddImage("pic", pw.DrawFull(toI, 100, 100, false)) + "/" + stI.Active + "/" + stI.Cur.Name + "/" + stI.Layers.Count, "True/1/pic/3");
      Eq("import px", stI.Cur.Doc.Px[(50 * 100 + 50) * 4 + 1] + "/" + stI.Cur.Doc.Px[(10 * 100 + 50) * 4 + 3], "200/0"); stI.Undo(); Eq("import undo", stI.Layers.Count + "/" + stI.Active, "2/0"); stI.Redo(); Eq("import redo", stI.Layers.Count + "/" + stI.Cur.Name, "3/pic");
    }
    // 붓 굵기 미리보기 = 실제로 한 번 찍은 점
    {
      int worstD = 0;
      foreach (var q in new[]{ new[]{12f,1f}, new[]{40f,0.8f}, new[]{61f,0.3f}, new[]{3f,1f}, new[]{100f,0f} })
      {
        float rd = q[0] / 2; int nd = BrushDot.Side(rd); var dd = new PaintDoc(nd, nd, new byte[nd * nd * 4]); dd.Begin(PaintTool.Pen, q[0], q[1], 1, new RGBA(1, 0, 0, 1)); dd.Line(nd / 2f, nd / 2f, nd / 2f, nd / 2f); dd.End();
        var bd = BrushDot.Render(nd, rd, q[1], new RGBA(1, 0, 0, 1), false);
        for (int i = 0; i < nd * nd; i++) { float ex = i % nd + 0.5f - nd / 2f, ey = i / nd + 0.5f - nd / 2f; if (Math.Sqrt(ex * ex + ey * ey) < rd - 0.6) worstD = Math.Max(worstD, Math.Abs(bd[i * 4 + 3] - dd.Px[i * 4 + 3])); }
        if (bd[3] != 0) worstD = 999;
      }
      Eq("brush dot", (worstD <= 2) + "", "True");
      var sq = BrushDot.Render(BrushDot.Side(5), 5, 1, new RGBA(0, 1, 0, 1), true); int ns = BrushDot.Side(5); Eq("brush cell", sq[((ns / 2 - 4) * ns + ns / 2 - 4) * 4 + 1] + "/" + sq[3], "255/0");
    }
    // 판정 색
    {
      Eq("judge kinds", string.Join(",", new[]{"Perfect","XPerfect","EarlyPerfect","LatePerfect","VeryEarly","VeryLate","TooEarly","TooLate","FailMiss","FailOverload","Auto","Midspin","???"}.Select(q => Judge.KindOf(q) + "").ToArray()), "0,5,1,1,2,2,3,3,4,4,-1,-1,-1");
      var jq = new JudgeQueue(); jq.Add(new[]{"A"}); jq.Add(new[]{"B"}); jq.Fit(1); Eq("judge fit", jq.Count + jq.Peek()[0], "1B"); jq.Fit(2); Eq("judge pad", jq.Count + (jq.Peek() == null ? "null" : ""), "2null"); jq.Pop(); Eq("judge pop", jq.Peek()[0], "B");
      foreach (var grp in new[]{ "", "g" })
      {
        string gj = grp == "" ? "" : ",\"groupId\":\"g\"";
        var prj = Preset.Load("{\"keys\":{\"4key\":[\"A\",\"B\",\"A\",\"\"]},\"layerGroups\":{\"4key\":[{\"id\":\"g\",\"name\":\"g\"}]},\"keyPositions\":{\"4key\":[" + string.Join(",", new[]{0,70,140,210}.Select(q => "{\"dx\":" + q + ",\"dy\":0,\"width\":60,\"height\":60,\"activeBackgroundColor\":\"rgba(230,120,230,0.5)\",\"judgeColor\":" + (q == 70 && grp == "" ? "true,\"judgeOpacity\":40" : "true") + gj + "}").ToArray()) + "]}}");
        var gfj = new CvGfx(); var scj = new Scene(prj, "4key", 1, gfj, null); var clj = new List<DrawCmd>();
        Func<double, string> look = tj => { clj.Clear(); scj.BuildCommands(tj, clj); var o = ""; foreach (var q in new[]{0,70,140,210}) { var hitc = clj.FindLast(z => z.Kind == CmdKind.Texture && z.Tex is float[] && Math.Abs(z.X + z.W / 2 - (q + 30)) < 0.6f && Math.Abs(z.Y + z.H / 2 - 30) < 0.6f); var px = hitc.Tex as float[]; if (px == null) { o += "- "; continue; } string best = "?"; for (int i = 0; i < Judge.Count; i++) { var cc = Judge.Colors[i]; float al = px[3]; if (al > 0 && Math.Abs(px[0] / al - cc.R) + Math.Abs(px[1] / al - cc.G) + Math.Abs(px[2] / al - cc.B) < 0.03f) best = i + "@" + al.ToString("0.00"); } if (best == "?") best = px[0] > 0.4f ? "act" : "idle"; o += best + " "; } return o.Trim(); };
        Action<string, bool, double> kj = (q, d, tj) => scj.Apply(new InputEvent { Labels = new[]{q}, Down = d, Time = tj });
        Eq("judge idle" + grp, look(1), "idle idle idle idle"); kj("A", true, 1); Eq("judge before" + grp, look(1), "act idle act idle");
        scj.ApplyJudge(new[]{"A"}, 0, 1.01); Eq("judge good" + grp, look(1.02), "0@0.95 idle 0@0.95 idle"); kj("A", false, 1.1); Eq("judge up" + grp, look(1.1), "idle idle idle idle");
        kj("A", true, 1.12); scj.ApplyJudge(new[]{"A"}, 5, 1.13); Eq("judge exact" + grp, look(1.14), "5@0.95 idle 5@0.95 idle"); kj("A", false, 1.15);
        kj("A", true, 1.2); Eq("judge next press" + grp, look(1.2), "act idle act idle"); scj.ApplyJudge(null, 4, 1.21); Eq("judge miss" + grp, look(1.22), "4@0.95 idle 4@0.95 idle");
        kj("B", true, 1.3); scj.ApplyJudge(null, 4, 1.31); scj.ApplyJudge(new[]{"A"}, 1, 1.31); Eq("judge last" + grp, look(1.32), "1@0.95 4@" + (grp == "" ? "0.40" : "0.95") + " 1@0.95 idle");
        kj("B", false, 1.4); scj.ApplyJudge(new[]{"B"}, 3, 1.5); kj("B", true, 1.499); Eq("judge first, key later" + grp, look(1.51), "1@0.95 3@" + (grp == "" ? "0.40" : "0.95") + " 1@0.95 idle");
        scj.PressVisible = false; Eq("judge editor" + grp, look(1.6), "idle idle idle idle");
        scj.PreviewPressed = new HashSet<int>{0,3}; Eq("judge preview off" + grp, look(1.6), "act idle idle act"); scj.PreviewJudge = 2; Eq("judge preview" + grp, look(1.6), "2@0.95 idle idle 2@0.95");
        if (grp == "") { ((Dictionary<string,object>)prj.BuildTab("4key").Keys[0].Raw)["judgeColor"] = false; var sc0 = new Scene(prj, "4key", 1, gfj, null); scj = sc0; kj("A", true, 1); sc0.ApplyJudge(new[]{"A"}, 0, 1.01); Eq("judge one off", look(1.02) + sc0.HasJudge, "act idle 0@0.95 idleTrue");
          foreach (var kq in prj.BuildTab("4key").Keys) ((Dictionary<string,object>)kq.Raw)["judgeExact"] = kq.Index != 2; sc0 = new Scene(prj, "4key", 1, gfj, null); scj = sc0; kj("A", true, 1); kj("B", true, 1); sc0.ApplyJudge(new[]{"A","B"}, 5, 1.01); Eq("judge exact off", look(1.02), "act 5@0.40 0@0.95 idle"); }
      }
    }
    // 탭 순서 끌어 옮기기
    {
      Func<string, Preset> tp = o => Preset.Load("{\"keys\":{\"4key\":[\"A\"],\"a\":[],\"b\":[],\"c\":[],\"h\":[]},\"keyPositions\":{\"4key\":[{\"dx\":0}]},\"customTabs\":[{\"id\":\"a\",\"name\":\"A\"},{\"id\":\"b\",\"name\":\"B\"},{\"id\":\"c\",\"name\":\"C\"}]" + o + "}");
      Func<Preset, string> ord = q => string.Join(",", q.TabOrder().Where(z => z != "5key" && z != "6key" && z != "8key").ToArray());
      Func<Preset, string> raw = q => Json.Write(J.Raw(q.Root, "tabOrder")).Replace("\"", "").Replace(" ", "").Replace("\n", "");
      var tl = new List<string>{"4key","a","b","c"};
      Func<Preset, List<TabNode>> rd = q => TabTree.Read(q, q.TabOrder().Where(z => tl.Contains(z)).ToList());
      Func<Preset, string> tr = q => string.Join(" ", rd(q).Select(n => n.Group ? n.Name + "(" + string.Join(",", n.Tabs.ToArray()) + ")" : n.Id).ToArray());
      Func<Preset, string, string, int, bool> mv = (q, id, gp, at) => { var n = rd(q); bool ok = TabTree.MoveTab(n, id, gp, at); if (ok) TabTree.Write(q, n); return ok; };
      var t1 = tp(""); Eq("tab start", ord(t1), "4key,a,b,c,h"); Eq("tab same", mv(t1, "a", null, 1) + "" + mv(t1, "a", null, 2) + mv(t1, "zz", null, 0) + mv(t1, "a", "zz", 0) + (J.Raw(t1.Root, "tabOrder") == null), "FalseFalseFalseFalseTrue");
      mv(t1, "a", null, 4); Eq("tab down", ord(t1) + " " + raw(t1), "4key,b,c,a,h [b,c,a]"); mv(t1, "a", null, 1); Eq("tab up", ord(t1), "4key,a,b,c,h");
      mv(t1, "4key", null, 3); Eq("tab builtin", ord(t1) + " " + raw(t1), "a,b,4key,c,h [a,b,4key,c]"); mv(t1, "4key", null, 0); Eq("tab builtin back", ord(t1) + " " + raw(t1), "4key,a,b,c,h [a,b,c]");
      var t2 = tp(",\"tabOrder\":[\"c\",\"gone\",\"a\",\"b\"]"); mv(t2, "b", null, 1); Eq("tab hidden kept", raw(t2), "[b,c,a,gone]");
      Eq("tab after load", ord(Preset.Load(Json.Write(t2.Root))), "4key,b,c,a,gone,h");
      // 그룹
      var n1 = rd(t1); n1.Insert(1, new TabNode { Id = "g1", Name = "G", Tabs = new List<string>() }); TabTree.Write(t1, n1); Eq("group empty", tr(t1), "4key G() a b c");
      mv(t1, "b", "g1", 0); mv(t1, "a", "g1", 0); mv(t1, "4key", "g1", 9); Eq("group in", tr(t1) + " " + raw(t1), "G(a,b,4key) c [a,b,4key,c]");
      Eq("group same", mv(t1, "a", "g1", 1) + "", "False"); mv(t1, "a", "g1", 3); Eq("group reorder", tr(t1), "G(b,4key,a) c"); mv(t1, "4key", null, 0); Eq("group out", tr(t1) + " " + raw(t1), "4key G(b,a) c [b,a,c]");
      var t3 = Preset.Load(Json.Write(t1.Root)); Eq("group load", tr(t3), "4key G(b,a) c"); tl.Add("h"); Eq("group new tab", tr(t3), "4key G(b,a) c h"); tl.Remove("h"); tl.Remove("a"); Eq("group deleted tab", tr(t3), "4key G(b) c"); tl.Add("a");
      var n3 = rd(t3); Eq("group move", TabTree.MoveGroup(n3, "g1", 1) + "" + TabTree.MoveGroup(n3, "g1", 2) + TabTree.MoveGroup(n3, "g1", 3), "FalseFalseTrue"); TabTree.Write(t3, n3); Eq("group moved", tr(t3) + " " + raw(t3), "4key c G(b,a) [c,b,a]");
      n3 = rd(t3); TabTree.Ungroup(n3, "g1"); TabTree.Write(t3, n3); Eq("ungroup", tr(t3) + (J.Raw(t3.Root, "tabTree") == null), "4key c b aTrue");
    }
    // 키마다 노트 설정
    {
      Func<string, string> kn = q => "{\"keys\":{\"4key\":[\"A\",\"B\"]},\"noteSettings\":{\"speed\":400,\"trackHeight\":300,\"keyDisplayDelayMs\":100},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":100,\"dy\":0,\"width\":60,\"height\":60" + q + "}]}}";
      Func<string, Scene> mk = q => new Scene(Preset.Load(kn(q)), "4key", 1, new CvGfx(), null);
      Func<Scene, float, double, float> top = (sc, x, t) => { var l = new List<DrawCmd>(); sc.BuildCommands(t, l); float y = 0; foreach (var zc in l) if (zc.Kind == CmdKind.Texture && Math.Abs(zc.X - x) < 0.6f && zc.Y < -0.5f) y = Math.Min(y, zc.Y); return -y; };
      Action<Scene, string, bool, double> kp = (sc, q, d, t) => sc.Apply(new InputEvent { Labels = new[]{q}, Down = d, Time = t });
      string own = ",\"noteOwn\":true,\"noteSpeed\":800,\"noteTrackHeight\":500";
      var s1 = mk(own); kp(s1, "A", true, 1); kp(s1, "B", true, 1);
      Eq("own speed", top(s1, 0, 1.5) + "/" + top(s1, 100, 1.5), "200/400"); Eq("own height", top(s1, 0, 3) + "/" + top(s1, 100, 3), "300/500");
      var s2 = mk(own.Replace("true", "false")); kp(s2, "A", true, 1); kp(s2, "B", true, 1); Eq("own off", top(s2, 0, 3) + "/" + top(s2, 100, 3), "300/300");
      var s3 = mk(own); s3.NoteSpeedOverride = 100; kp(s3, "A", true, 1); kp(s3, "B", true, 1); Eq("own over override", top(s3, 0, 1.5) + "/" + top(s3, 100, 1.5), "50/400");
      var s4 = mk(",\"noteOwn\":true"); s4.NoteSpeedOverride = 100; kp(s4, "A", true, 1); kp(s4, "B", true, 1); Eq("own follows", top(s4, 0, 1.5) + "/" + top(s4, 100, 1.5), "50/50");
      var s5 = mk(",\"noteOwn\":true,\"noteReverse\":true"); kp(s5, "A", true, 1); kp(s5, "B", true, 1); Eq("own reverse", top(s5, 0, 1.25) + "/" + top(s5, 100, 1.25), "100/300");
      Func<Scene, string> cnt = sc => { int a1, b1; sc.Stats.KeyCounts.TryGetValue("A", out a1); sc.Stats.KeyCounts.TryGetValue("B", out b1); return a1 + "," + b1 + "," + sc.Stats.Value("total"); };
      foreach (var od in new[]{ 0, 50, 250 })
      {
        var s6 = mk(",\"noteOwn\":true,\"noteKeyDelay\":" + od); kp(s6, "A", true, 1); kp(s6, "B", true, 1); string o = cnt(s6);
        s6.Pump(1.06); o += " " + cnt(s6); s6.Pump(1.11); o += " " + cnt(s6); s6.Pump(1.3); o += " " + cnt(s6);
        Eq("own delay " + od, o, od == 0 ? "0,1,1 0,1,1 1,1,2 1,1,2" : od == 50 ? "0,0,0 0,1,1 1,1,2 1,1,2" : "0,0,0 0,0,0 1,0,1 1,1,2");
      }
    }
    // 모니터 화면: 줄이는 배율, 평균 색, 줄 순서, 요소 읽기
    {
      Eq("shrink factor", PixelShrink.Factor(1920,1080,1920,1080)+","+PixelShrink.Factor(1920,1080,960,540)+","+PixelShrink.Factor(1920,1080,990,540)+","+PixelShrink.Factor(1920,1080,300,100)+","+PixelShrink.Factor(1920,1080,4000,100)+","+PixelShrink.Factor(1920,1080,1,1)+","+PixelShrink.Factor(1920,1080,0,0)+","+PixelShrink.Factor(0,0,5,5), "1,2,1,6,1,67,1,1");
      var shr = new Random(5); int bad = 0, worst = 0;
      for (int kk = 0; kk < 60; kk++)
      {
        int mw = shr.Next(40, 200), mh = shr.Next(40, 160), n = shr.Next(1, 14), dw = Math.Max(1, mw / n), dh = Math.Max(1, mh / n), stride = mw * 4;
        bool smooth = kk % 2 == 1; // 매끈한 그림이면 띄엄띄엄 읽어도 평균과 거의 같아야 해요
        var srcb = new byte[stride * mh]; for (int i = 0; i < srcb.Length; i++) { int x = i / 4 % mw, y = i / stride; srcb[i] = smooth ? (byte)(i % 4 == 3 ? 0 : (x * 2 + y + i % 4 * 30) / 3) : kk % 4 == 0 ? (byte)255 : (byte)shr.Next(256); }
        var dstb = new byte[dw * dh * 4 + 8]; dstb[dw * dh * 4] = 77;
        unsafe { fixed (byte* a = srcb, b = dstb) PixelShrink.Run(a, stride, n, b, dw, dh); }
        if (dstb[dw * dh * 4] != 77) bad++;
        for (int y = 0; y < dh; y++) for (int x = 0; x < dw; x++)
        {
          int di = ((dh - 1 - y) * dw + x) * 4; if (dstb[di + 3] != 255) bad++;
          if (!smooth && n > 3 && kk % 4 != 0) continue;
          for (int c0 = 0; c0 < 3; c0++) { long sum = 0; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) sum += srcb[(y * n + j) * stride + (x * n + i) * 4 + c0]; worst = Math.Max(worst, Math.Abs(dstb[di + c0] - (int)Math.Round(sum / (double)(n * n)))); }
        }
      }
      Eq("shrink", bad + "/" + (worst <= 4) + (worst > 4 ? worst + "" : ""), "0/True");
      var scr = Preset.Load("{\"keys\":{\"4key\":[]},\"keyPositions\":{\"4key\":[]},\"camPositions\":{\"4key\":[{\"id\":\"s1\",\"dx\":10,\"dy\":20,\"width\":320,\"height\":180,\"media\":\"screen\",\"device\":\"monitor\",\"monitor\":\"\\\\\\\\.\\\\DISPLAY2\",\"monitorId\":\"AB#1\",\"monitorPc\":\"zz\",\"monitorFps\":500,\"cropLeft\":50}]}}");
      var scs = new Scene(scr, "4key", 1.5f, new PngGfx()); var scl = new List<DrawCmd>(); scs.BuildCommands(1, scl);
      var scc = scl.Find(q => q.Tex is CamRef); var scv = (CamRef)scc.Tex;
      Eq("screen elem", scl.Count + " " + scv.Screen + scv.Video + " " + scv.Monitor + " " + scv.Key + " " + scv.Fps + " " + scv.Owner + " " + scv.BoxW + "x" + scv.BoxH + " " + scv.CropW + " " + scc.U + "," + scc.UW + " " + scs.CamDevices.Count + scs.Videos.Count, "1 TrueFalse \\\\.\\DISPLAY2 \\\\.\\DISPLAY2|AB#1|1 60 zz 480x270 0.5 0.5,0.5 00");
    }
    { // 눌림 이미지가 없는 키: 눌러도 이미지가 그 자리에 + 어두운 정도
      Func<string, string> ip = extra =>
      {
        var ipP = Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"embeddedLocalImages\":[{\"imageId\":\"p\",\"extension\":\"png\",\"dataBase64\":\"AAAA\"}],\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"inactiveImage\":\"dmnote-local-image://p\",\"idleImageFit\":\"fill\",\"activeImageTransform\":{\"offsetX\":12,\"offsetY\":39,\"rotation\":0,\"scale\":2.4}" + extra + "}]}}"));
        var ipF = KeyStyle.Resolve(ipP.BuildTab("4key").Keys[0], true, ipP);
        return ipF.ImageFit + " " + (ipF.ImageTf == null ? "-" : ipF.ImageTf.OffsetX + "x" + ipF.ImageTf.Scale) + " " + ipF.ImageBrightness.ToString("0.00");
      };
      Eq("press image same", ip(""), "fill - 0.62");
      Eq("press image idle tf", ip(",\"idleImageTransform\":{\"offsetX\":3,\"scale\":1.5}"), "fill 3x1.5 0.62");
      Eq("press image own", ip(",\"activeImageOwn\":true,\"activeImageFit\":\"cover\",\"activeImageDark\":10"), "cover 12x2.4 0.90");
      Eq("press image active", ip(",\"activeImage\":\"dmnote-local-image://p\",\"activeImageDark\":10"), " 12x2.4 1.00");
      Eq("press image dark", ip(",\"activeImageDark\":0") + "/" + ip(",\"activeImageDim\":false,\"activeImageDark\":50") + "/" + ip(",\"activeImageDark\":100"), "fill - 1.00/fill - 1.00/fill - 0.00");
      // 검정 말고 정한 색으로
      Func<string, string> tn = extra =>
      {
        var tp = Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"embeddedLocalImages\":[{\"imageId\":\"p\",\"extension\":\"png\",\"dataBase64\":\"AAAA\"}],\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":40,\"height\":40,\"inactiveImage\":\"dmnote-local-image://p\",\"idleImageFit\":\"fill\"" + extra + "}]}}"));
        var ti = new Img { W = 2, H = 1, Rgba = new byte[] { 200, 100, 0, 255, 0, 0, 0, 0 } }; string o = "";
        foreach (var px in new[] { "", ",\"pixelSize\":4" })
        {
          var tf = KeyStyle.Resolve(tp.BuildTab("4key").Keys[0], true, tp); tf.Border = null; if (px != "") tf.Pixel = 4;
          var tb = KeyBaker.Bake(tf, 40, 40, 1, ti); int at0 = 0; Func<int, int, string> tq = (x, y) => { at0 = ((y + (int)tb.PadY) * tb.Canvas.W + x + (int)tb.PadX) * 4; Func<int, int> b8 = n => (int)Math.Round(tb.Canvas.Px[at0 + n] * 255); return b8(0) + "," + b8(1) + "," + b8(2) + "," + b8(3); };
          o += tq(5, 20) + " " + tq(38, 20) + (px == "" ? "/" : "");
        }
        return o;
      };
      Eq("press image tint", tn("") + " | " + tn(",\"activeImageTint\":\"#000000\"") + " | " + tn(",\"activeImageTint\":\"#ff00ff\",\"activeImageDark\":50") + " | " + tn(",\"activeImageTint\":\"#ff00ff\",\"activeImageDark\":100") + " | " + tn(",\"activeImageTint\":\"#ff00ff\",\"activeImageDim\":false") + " | " + tn(",\"activeImageDark\":100,\"activeImageTintGradient\":{\"type\":\"linear\",\"angle\":90,\"stops\":[{\"color\":\"#ff0000\",\"pos\":0},{\"color\":\"#0000ff\",\"pos\":100}]}"),
        "124,62,0,255 0,0,0,0/124,62,0,255 0,0,0,0 | 124,62,0,255 0,0,0,0/124,62,0,255 0,0,0,0 | 228,50,128,255 0,0,0,0/228,50,128,255 0,0,0,0 | 255,0,255,255 0,0,0,0/255,0,255,255 0,0,0,0 | 200,100,0,255 0,0,0,0/200,100,0,255 0,0,0,0 | 220,0,35,255 0,0,0,0/220,0,35,255 0,0,0,0");
    }
    { // 노트를 고치는 동안 견본 노트: 고른 키에서만, 끊기지 않고
      foreach (var dn in new[] { "false", "true" })
      {
        var dnP = Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"noteSettings\":{\"speed\":400,\"trackHeight\":300,\"delayedNoteEnabled\":" + dn + ",\"shortNoteMinLengthPx\":60},\"keys\":{\"4key\":[\"A\",\"B\",\"C\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":100,\"dy\":0,\"width\":60,\"height\":60},{\"dx\":200,\"dy\":0,\"width\":60,\"height\":60,\"noteEffectEnabled\":false}]}}"));
        var dnS = new Scene(dnP, "4key", 1, new NullGfx()) { NotesEnabled = false, PressVisible = false }; var dnL = new List<DrawCmd>();
        dnS.BuildCommands(5, dnL); int dn0 = dnL.Count, dnEmpty = 0, dnOther = 0, dnMin = 99;
        dnS.PreviewNoteKeys = new HashSet<int> { 1, 2 };
        for (int di = 0; di < 1000; di++)
        {
          dnS.BuildCommands(1000 + di * 0.011, dnL); int more = 0;
          foreach (var q in dnL) if (q.Kind == CmdKind.Texture && q.H > 0 && q.Y + q.H <= dnS.Layout.Keys[1].Y + 1) { more++; if (q.X < 80 || q.X > 180) dnOther++; }
          if (dnL.Count - dn0 < 1) dnEmpty++; dnMin = Math.Min(dnMin, more);
        }
        dnS.PreviewNoteKeys = null; dnS.BuildCommands(1011, dnL);
        Eq("note demo " + dn, dnEmpty + " " + dnOther + " " + (dnMin > 0) + " " + (dnL.Count - dn0), "0 0 True 0");
      }
    }
    { // 옆 노트와의 틈: 키 자리가 0.1px씩 달라도 화면에서는 다 같은 픽셀 수
      foreach (var lw in new[] { 55f, 73.9f, 76f, 76.5f, 77f, 77.5f, 78f, 83f })
      {
        var lx = new[] { "-210.6", "-132.2", "-53.6", "24.8", "103.2", "181.9", "260.3", "338.8" }; string lk = "", lp = "";
        foreach (var q in lx) { lk += (lk == "" ? "" : ",") + "\"A\""; lp += (lp == "" ? "" : ",") + "{\"dx\":" + q + ",\"dy\":28,\"width\":73.9,\"height\":73.9,\"noteWidth\":" + lw.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"noteAlignment\":\"center\"}"; }
        var lpr = Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"keys\":{\"4key\":[" + lk + "]},\"keyPositions\":{\"4key\":[" + lp + "]}}"));
        var lt = TrackLayout.Compute(lpr.BuildTab("4key"), new NoteSettings()); lt.Sort((q1, q2) => q1.OriginX.CompareTo(q2.OriginX));
        int uneven = 0, wide = 0, off = 0;
        for (int lz = 40; lz < 300; lz += 3)
          for (int lo = 0; lo < 10; lo++)
          {
            float ls = lz / 100f; var seen = new HashSet<float>(); float pr = float.NaN; var ws = new HashSet<float>();
            foreach (var q in lt)
            {
              float a, b; TrackLayout.Pixels(lo / 10f - 37, ls, q.OriginX, q.Width, q.HasNext, q.NextX, q.Gap, out a, out b);
              if (!float.IsNaN(pr)) seen.Add(a - pr); pr = b; ws.Add(b - a);
              if (Math.Abs(a - (lo / 10f - 37 + q.OriginX * ls)) > 0.51f || Math.Abs(b - (lo / 10f - 37 + (q.OriginX + q.Width) * ls)) > 1.3f + 0.3f * ls) off++;
            }
            if (lw > 73 && seen.Count != 1) uneven++;
            if (lw > 80 && !seen.Contains(0)) uneven++;
            if (lw < 60 && ws.Count != 1) wide++;
          }
        Eq("note gaps " + lw, uneven + " " + wide + " " + off, "0 0 0");
      }
    }
    { // 기울어진 노트·글로우 그라데이션: 끝 조각도 그 자리 색
      foreach (var ra in new[] { 180, 90, 45 })
      {
        var rk = new KeyElement { Raw = (Dictionary<string, object>)Json.Parse("{\"noteGlowEnabled\":true,\"noteGlowSize\":20,\"noteGlowOpacity\":100,\"noteGradient\":{\"angle\":" + ra + ",\"stops\":[{\"color\":\"#FF0000\",\"pos\":0},{\"color\":\"#0000FF\",\"pos\":1}]},\"noteGlowGradient\":{\"angle\":" + ra + ",\"stops\":[{\"color\":\"#FF0000\",\"pos\":0},{\"color\":\"#0000FF\",\"pos\":1}]}}"), W = 60, H = 60 };
        var rn = NoteStyle.Resolve(rk); var rt = NoteBaker.Bake(rn, 60, 300, 0, 1);
        var rr = new NoteRamp { Note = rn, W = 60, H = 300, P0 = -20, P1 = 80, Glow = true };
        Eq("note slant " + ra, rt.BodySlant + " " + rt.GlowSlant + " " + rr.At(0, 150).R.ToString("0.0") + " " + rr.At(1, 150).R.ToString("0.0"), ra == 180 ? "False False 0.5 0.5" : ra == 90 ? "False True 1.0 0.0" : "True True 0.6 0.4");
      }
    }
    { // 크기를 끄는 동안의 미리보기 = 다시 구운 것과 같은 자리·크기
      string zi = Convert.ToBase64String(new PaintDoc(40, 20, new byte[3200]).Encode(0, 0, 40, 20));
      Func<float[][], Scene> zs = b => new Scene(Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"embeddedLocalImages\":[{\"imageId\":\"p\",\"extension\":\"png\",\"dataBase64\":\"" + zi + "\"}],\"keys\":{\"4key\":[\"A\",\"B\"]},\"keyPositions\":{\"4key\":[" + string.Join(",", new[] { 0, 1 }.Select(q => "{\"dx\":" + b[q][0] + ",\"dy\":" + b[q][1] + ",\"width\":" + b[q][2] + ",\"height\":" + b[q][3] + ",\"rotation\":" + b[q][4] + ",\"displayText\":\" \",\"shadow\":{\"enabled\":false}}")) + "]},\"spritePositions\":{\"4key\":[{\"id\":\"s\",\"dx\":" + b[2][0] + ",\"dy\":" + b[2][1] + ",\"width\":" + b[2][2] + ",\"height\":" + b[2][3] + ",\"rotation\":" + b[2][4] + ",\"baseImage\":\"dmnote-local-image://p\"}]}}")), "4key", 1, new PngGfx()) { PressVisible = false };
      var z0 = new[] { new float[] { 0, 0, 100, 60, 0 }, new float[] { 200, 100, 80, 40, 180 }, new float[] { 120, 20, 40, 60, 30 } };
      var z1 = z0.Select(q => { float cx = (q[0] + q[2] / 2) * 1.5f, cy = (q[1] + q[3] / 2) * 0.8f; return new[] { cx - q[2] * 0.75f, cy - q[3] * 0.4f, q[2] * 1.5f, q[3] * 0.8f, q[4] }; }).ToArray();
      Scene za = zs(z0), zb = zs(z1); List<DrawCmd> zl = new List<DrawCmd>(), zm = new List<DrawCmd>();
      za.OffMany = new HashSet<int> { 0, 1, 2000000 }; za.Stretch = true; za.FromW = za.FromH = za.ToW = za.ToH = 0;
      za.FromX = -za.Layout.OffsetX; za.FromY = -za.Layout.OffsetY; za.ToX = za.FromX; za.ToY = za.FromY; za.FromW = 300; za.FromH = 200; za.ToW = 450; za.ToH = 160;
      za.BuildCommands(1, zl); zb.BuildCommands(1, zm); zl.RemoveAll(q => q.Kind == CmdKind.Text); zm.RemoveAll(q => q.Kind == CmdKind.Text); float zd = zl.Count == zm.Count && zl.Count == 3 ? 0 : 999;
      for (int zk = 0; zk < zl.Count && zd < 999; zk++)
        for (int zc = 0; zc < 4; zc++)
        {
          Func<DrawCmd, Scene, float[]> at = (q, qs) =>
          {
            float u = zc == 1 || zc == 2 ? q.W : 0, w = zc > 1 ? q.H : 0; float X, Y;
            if (q.Affine) { X = q.A * u + q.B * w + q.E; Y = q.C * u + q.D * w + q.F; }
            else { double r = q.Rotation * Math.PI / 180; double ex = q.X + u - q.PivotX, ey = q.Y + w - q.PivotY; X = (float)(q.PivotX + ex * Math.Cos(r) - ey * Math.Sin(r)); Y = (float)(q.PivotY + ex * Math.Sin(r) + ey * Math.Cos(r)); }
            return new[] { X + qs.Layout.OffsetX, Y + qs.Layout.OffsetY };
          };
          var p0 = at(zl[zk], za); var p1 = at(zm[zk], zb); zd = Math.Max(zd, Math.Max(Math.Abs(p0[0] - p1[0]), Math.Abs(p0[1] - p1[1])));
        }
      Eq("stretch preview", (zd < 2.5f) + " " + (zd < 2.5f ? "" : zd + " " + zl.Count + " " + zm.Count), "True ");
    }
    { // 되돌리기 상태: 조각을 같이 쓰고, 되돌리면 글까지 똑같이
      Func<string, Dictionary<string, object>> uj = q => (Dictionary<string, object>)Json.Parse(q);
      Func<Dictionary<string, object>, string> us = q => { var o = new SortedDictionary<string, object>(StringComparer.Ordinal); foreach (var kv in q) { var m = kv.Value as Dictionary<string, object>; if (m != null) { var mm = new Dictionary<string, object>(); foreach (var uk in m.Keys.OrderBy(z => z, StringComparer.Ordinal)) mm[uk] = m[uk]; o[kv.Key] = mm; } else o[kv.Key] = kv.Value; } return string.Join(";", o.Select(z => z.Key + "=" + Json.Write(z.Value))); };
      var ur = uj("{\"keyPositions\":{\"a\":[{\"dx\":1,\"s\":\"가나\"}],\"b\":[{\"dx\":2}]},\"keys\":{\"a\":[\"A\"]},\"empty\":{},\"bg\":\"x\",\"embeddedLocalImages\":[1]}");
      string u0 = us(ur); var s0 = UndoState.Take(ur, null); Eq("undo same", ReferenceEquals(UndoState.Take(ur, s0), s0) + "", "True");
      J.Arr(J.Obj(ur, "keyPositions"), "a")[0] = uj("{\"dx\":5,\"new\":true}"); J.Obj(ur, "keyPositions").Remove("b"); J.Obj(ur, "keyPositions")["c"] = new List<object>(); ur.Remove("empty"); ur["bg"] = "y"; ur["more"] = uj("{\"q\":1}");
      string u1 = us(ur); var s1 = UndoState.Take(ur, s0); s0.Restore(ur); Eq("undo back", us(ur), u0); s1.Restore(ur); Eq("undo redo", us(ur), u1); s0.Restore(ur); Eq("undo again", ReferenceEquals(UndoState.Take(ur, s0), s0) + " " + ReferenceEquals(s1, s0), "True False");
      var um = new UndoState.Maker(ur, s0); int un = 0; while (!um.Step(-1)) un++; Eq("undo steps", (un > 3) + " " + ReferenceEquals(um.Done, s0), "True True");
      var pa = new Canvas(100, 60); pa.Set(3, 3, new PRGBA(1, 1, 1, 1)); pa.Release(); var pb = new Canvas(99, 60); float ps = 0; foreach (float q in pb.Px) ps += q; Eq("pool clean", ps + "", "0");
    }
    Eq("json numbers", Json.Write(new List<object> { 0.0, 1.0, -7.0, 0.1, 123456789.0, 2e9, 1.5e-7, 3, 4L, 0.30000001192092896 }), "[0,1,-7,0.1,123456789,2000000000,1.5E-07,3,4,0.30000001192092896]");
    { // 고친 뒤 다시 굽기 전에도 그림은 지금 값 자리에
      var vp = Preset.FromRoot((Dictionary<string, object>)Json.Parse("{\"keys\":{\"4key\":[\"A\",\"B\"]},\"keyPositions\":{\"4key\":[{\"id\":\"a\",\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"shadow\":{\"enabled\":false}},{\"id\":\"b\",\"dx\":100,\"dy\":0,\"width\":60,\"height\":60,\"shadow\":{\"enabled\":false}}]}}"));
      var vs = new Scene(vp, "4key", 1, new NullGfx()) { PressVisible = false, Live = true }; var vl = new List<DrawCmd>(); var va = J.Arr(J.Obj(vp.Root, "keyPositions"), "4key");
      Func<string> vv = () => { vs.BuildCommands(1, vl); return string.Join(" ", vl.FindAll(q => q.Kind == CmdKind.Texture).ConvertAll(q => (q.X + q.W / 2) + "," + (q.Y + q.H / 2) + "," + Math.Round(q.W - 4) + "," + q.Rotation).ToArray()) + " " + vs.LiveMoved; };
      Eq("live same", vv(), "30,30,60,0 130,30,60,0 False");
      ((Dictionary<string, object>)va[1])["dx"] = 200.0; ((Dictionary<string, object>)va[1])["width"] = 120.0; ((Dictionary<string, object>)va[0])["rotation"] = 90.0;
      Eq("live moved", vv() + " " + vs.Elements()[1].X + " " + vs.Elements()[1].W, "30,30,60,90 260,30,124,0 True 200 120");
      va.RemoveAt(0); vs.Relink(); Eq("live gone", vv(), "260,30,124,0 True");
      va[0] = Json.Parse("{\"id\":\"b\",\"dx\":100,\"dy\":40,\"width\":60,\"height\":60}"); vs.Relink(); Eq("live undo", vv(), "130,70,60,0 True");
      vs.Live = false; Eq("live off", vv(), "30,30,60,0 130,30,60,0 False");
    }
    { // 이미 있는 이미지에 더 그리면 상자가 커지고, 원래 그림은 화면에서 제자리
      Func<int, int, string> fp = (w, h) => Convert.ToBase64String(new PaintDoc(w, h, new byte[w * h * 4]).Encode(0, 0, w, h));
      string fi0 = "{\"imageId\":\"a\",\"extension\":\"png\",\"dataBase64\":\"" + fp(80, 40) + "\"},{\"imageId\":\"o\",\"extension\":\"png\",\"dataBase64\":\"" + fp(30, 60) + "\"},{\"imageId\":\"n\",\"extension\":\"png\",\"dataBase64\":\"" + fp(130, 70) + "\"}";
      var was = new[] { 100, 100, 180, 140 };
      foreach (var fx in new[] { "\"rotation\":0", "\"rotation\":8.2", "\"rotation\":-40,\"pivot\":{\"x\":0.2,\"y\":0.9},\"idleTransform\":{\"x\":3,\"y\":4,\"rotation\":25,\"scale\":1.4}",
        "\"rotation\":12,\"pivot\":{\"x\":0.1,\"y\":0.3},\"poses\":[{\"poseId\":\"p\",\"triggers\":[\"k\"],\"transform\":{\"x\":5,\"y\":0,\"rotation\":30,\"scale\":0.8}}]",
        "\"rotation\":12,\"pivot\":{\"x\":0.1,\"y\":0.3},\"poses\":[{\"poseId\":\"p\",\"triggers\":[\"k\"],\"imageOverride\":\"dmnote-local-image://o\",\"imageOverrideMetrics\":{\"source\":\"dmnote-local-image://o\",\"width\":30,\"height\":60},\"transform\":{\"x\":5,\"y\":0,\"rotation\":30,\"scale\":0.8}}]" })
        foreach (var now0 in new[] { new[] { 80, 70, 210, 140 }, new[] { 120, 105, 170, 130 }, new[] { 90, 100, 180, 170 } })
          for (int pz = 0; pz < 2; pz++)
          {
            bool poseEdit = pz == 1 && fx.Contains("imageOverride"); if (pz == 1 && !poseEdit) continue;
            var rootF = (Dictionary<string, object>)Json.Parse("{\"embeddedLocalImages\":[" + fi0 + "],\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"id\":\"k\",\"dx\":0,\"dy\":0,\"width\":60,\"height\":60}]},\"spritePositions\":{\"4key\":[{\"id\":\"s\",\"dx\":100,\"dy\":50,\"width\":120,\"height\":60,\"baseImage\":\"dmnote-local-image://a\",\"referenceNaturalSize\":{\"source\":\"dmnote-local-image://a\",\"width\":80,\"height\":40}," + fx + "}]}}");
            var fe = (Dictionary<string, object>)J.Arr(J.Obj(rootF, "spritePositions"), "4key")[0]; var po = poseEdit ? (Dictionary<string, object>)J.Arr(fe, "poses")[0] : null;
            // 그림판의 점 (gx, gy)가 화면 어디에 있는지
            Func<bool, int[], float, float, float[]> at = (held, reg, gx, gy) =>
            {
              var fs = new Scene(Preset.FromRoot(rootF), "4key", 1, new PngGfx()); if (held) fs.Apply(new InputEvent { Labels = new[] { "A" }, Down = true, Time = 1 }); fs.Pump(2);
              var fl = new List<DrawCmd>(); fs.BuildCommands(5, fl); var q = fl.Find(z => z.Affine); float u = (gx - reg[0]) / (reg[2] - reg[0]) * q.W, w = (gy - reg[1]) / (reg[3] - reg[1]) * q.H;
              return new[] { q.A * u + q.B * w + q.E + fs.Layout.OffsetX, q.C * u + q.D * w + q.F + fs.Layout.OffsetY };
            };
            var own = poseEdit ? new[] { 100, 100, 130, 160 } : was; bool held0 = po != null || fx.Contains("poses");
            var a0 = at(poseEdit, own, 125, 120); var b0 = at(poseEdit, own, 105, 108); float[] c0 = held0 && !poseEdit ? at(true, fx.Contains("imageOverride") ? new[] { 0, 0, 1, 1 } : own, fx.Contains("imageOverride") ? 0.3f : 125, fx.Contains("imageOverride") ? 0.6f : 120) : null;
            var now = (int[])now0.Clone(); SpriteFit.Region(fe, po, own, now);
            if (po != null) SpriteFit.Pose(fe, po, own, now, 1, "dmnote-local-image://n"); else SpriteFit.Base(fe, own, now, 1, "dmnote-local-image://n");
            var a1 = at(poseEdit, now, 125, 120); var b1 = at(poseEdit, now, 105, 108); float[] c1 = c0 != null ? at(true, fx.Contains("imageOverride") ? new[] { 0, 0, 1, 1 } : now, fx.Contains("imageOverride") ? 0.3f : 125, fx.Contains("imageOverride") ? 0.6f : 120) : null;
            double off = Math.Max(Math.Abs(a0[0] - a1[0]) + Math.Abs(a0[1] - a1[1]), Math.Abs(b0[0] - b1[0]) + Math.Abs(b0[1] - b1[1])); if (c0 != null) off = Math.Max(off, Math.Abs(c0[0] - c1[0]) + Math.Abs(c0[1] - c1[1]));
            Eq("sprite fit " + fx.Length + " " + now0[0] + " " + pz, (off < 0.1) + (off < 0.1 ? "" : " " + off) + " " + (now[0] <= now0[0] && now[1] <= now0[1] && now[2] >= now0[2] && now[3] >= now0[3]), "True True");
          }
      // 둘레에 빈 여유가 있어도 누끼 결과는 같게
      var tw = 60; var th = 40; var tpx = new byte[tw * th * 4];
      for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++) { int i = (y * tw + x) * 4; bool ob = x > 20 && x < 45 && y > 12; tpx[i] = (byte)(ob ? 200 : 20); tpx[i + 1] = (byte)(ob ? 30 : 180); tpx[i + 2] = 40; tpx[i + 3] = 255; }
      var tst = new PaintStack(tw, th); tst.Load(new PaintLayer { Doc = new PaintDoc(tw, th, tpx) }); var tbig = tst.Padded(30, 20, 25, 35);
      var tb0 = Cutout.FlatEdge(tpx, tw, th); var tb1 = Cutout.FlatEdge(tbig.Cur.Doc.Px, tbig.W, tbig.H);
      var ta0 = Cutout.Flood(tpx, tw, th, tb0, 0.1f, -1, -1, true); var ta1 = Cutout.Tight(tbig.Cur.Doc.Px, tbig.W, tbig.H, (p1, w1, h1, l1, t1) => Cutout.Flood(p1, w1, h1, tb0, 0.1f, -1, -1, true));
      int tdiff = 0; for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++) if (ta0[y * tw + x] != ta1[(y + 20) * tbig.W + x + 30]) tdiff++;
      Eq("tight cutout", tb0[0] + "," + tb0[1] + " " + tb1[0] + "," + tb1[1] + " " + tdiff + " " + ta1[0], "20,180 20,180 0 0");
      var gs = new PaintStack(10, 6); var gp = new byte[240]; gp[(2 * 10 + 3) * 4 + 3] = 255; gs.Load(new PaintLayer { Doc = new PaintDoc(10, 6, gp), Name = "x", Opacity = 0.5f }); var gr = gs.Padded(4, 5, 6, 7);
      Eq("paint room", gr.W + "x" + gr.H + " " + gr.Cur.Doc.Px[(7 * 20 + 7) * 4 + 3] + " " + gr.Cur.Doc.Original[(7 * 20 + 7) * 4 + 3] + " " + gr.Cur.Opacity + " " + gr.Dirty, "20x18 255 255 0.5 False");
    }
    { // 맥 키
      var mcodes = new HashSet<int>(); var muni = new HashSet<int>(); int mdup = 0; var mlab = new HashSet<string>();
      foreach (var mk in MacKeys.All) { if (!mcodes.Add(mk.Code)) mdup++; foreach (var mu in mk.Unity) if (!muni.Add(mu)) mdup++; if (!mlab.Add(mk.Labels[0])) mdup++; }
      Func<int, string> ml = mc => MacKeys.All[MacKeys.IndexOf(mc)].Labels[0];
      Eq("mac keys", mdup + " " + ml(0) + ml(6) + ml(12) + ml(46) + ml(29) + ml(25) + " " + ml(41) + " " + ml(43) + " " + ml(44) + " " + ml(76) + " " + ml(65) + " " + ml(91) + " " + ml(62) + " " + ml(61) + " " + ml(54) + " " + ml(122) + " " + ml(111) + " " + ml(90) + " " + MacKeys.IndexOf(200) + MacKeys.IndexOf(-1) + MacKeys.IndexOf(300),
        "0 AZQM09 SEMICOLON COMMA FORWARD SLASH NUMPAD RETURN NUMPAD DELETE NUMPAD 8 25 21 92 F1 F12 F20 -1-1-1");
      Eq("mac script", MacScript.Quote("a\"b\\c\nd") + " " + (MacScript.Types("x\0*.png;*.jpg\0y\0*.*\0\0") ?? new string[0]).Length + " " + (MacScript.Types("x\0*.json;*.adkv\0\0") == null), "\"a\\\"b\\\\c d\" 2 True");
    }
    { // 예전 오버레이 칸은 불러올 때 빠져요 (보통 KPS 칸과 다른 그룹은 그대로)
      var op = Preset.FromRoot((Dictionary<string,object>)Json.Parse("{\"keys\":{\"t\":[\"A\"]},\"keyPositions\":{\"t\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60,\"groupId\":\"g2\"}]},\"layerGroups\":{\"t\":[{\"id\":\"g1\",\"name\":\"1\"},{\"id\":\"g2\",\"name\":\"2\"},{\"id\":\"g3\",\"name\":\"3\"}]},\"statPositions\":{\"t\":[{\"statType\":\"kps\"},{\"statType\":\"kps\",\"info\":\"combo\",\"groupId\":\"g1\"},{\"statType\":\"total\"},{\"statType\":\"kps\",\"info\":\"jPerfect\",\"groupId\":\"g2\"},{\"statType\":\"kps\",\"info\":\"내 메모\"}]}}"));
      Eq("overlay dropped", string.Join(",", J.Arr(J.Obj(op.Root, "statPositions"), "t").Select(o => J.Str(o, "statType"))), "kps,total,kps");
      Eq("overlay area", string.Join(",", op.Dropped["t"]) + "," + (Preset.FromRoot((Dictionary<string,object>)Json.Parse("{\"statPositions\":{\"t\":[{\"statType\":\"kps\"}]}}")).Dropped == null), "0,0,60,60,True");
      Eq("overlay groups", string.Join(",", J.Arr(J.Obj(op.Root, "layerGroups"), "t").Select(o => J.Str(o, "id"))), "g2,g3");
    }
    { // 큰 그림을 줄일 때 화질
      var fi1 = new Img { W = 2000, H = 700, Rgba = new byte[2000 * 700 * 4] };
      for (int fi = 0; fi < fi1.Rgba.Length; fi += 4) { fi1.Rgba[fi] = 200; fi1.Rgba[fi + 1] = 100; fi1.Rgba[fi + 2] = 50; fi1.Rgba[fi + 3] = 255; }
      var fi2 = fi1.Resample(333, 117).ToRgba32(false); int fiBad = 0;
      for (int fi = 0; fi < fi2.Length; fi += 4) if (Math.Abs(fi2[fi] - 200) > 1 || Math.Abs(fi2[fi + 1] - 100) > 1 || Math.Abs(fi2[fi + 2] - 50) > 1 || fi2[fi + 3] != 255) fiBad++;
      Eq("shrink const", fiBad + "", "0");
      // 1픽셀 세로 줄무늬 → 고른 중간 밝기 (줄무늬가 남으면 자글거리는 것)
      for (int fi = 0; fi < fi1.Rgba.Length; fi += 4) { byte fv = (byte)(fi / 4 % 2 * 255); fi1.Rgba[fi] = fi1.Rgba[fi + 1] = fi1.Rgba[fi + 2] = fv; }
      var fi3 = fi1.Resample(700, 245).ToRgba32(false); int fLo = 255, fHi = 0;
      for (int fx = 5; fx < 695; fx++) { int fv = fi3[(100 * 700 + fx) * 4]; fLo = Math.Min(fLo, fv); fHi = Math.Max(fHi, fv); }
      Eq("shrink stripes", (fHi - fLo < 40) + "", "True");
      Eq("fit cache", ReferenceEquals(fi1.Fit(500, 175), fi1.Fit(500, 175)) + " " + fi1.Fit(500, 175).W + " " + ReferenceEquals(fi1.Fit(1990, 698), fi1) + " " + ReferenceEquals(fi1.Fit(4000, 1400), fi1), "True 500 True True");
      var fb = KeyBaker.Bake(new FaceStyle { ImageFit = "fill", ImageBrightness = 1 }, 700, 245, 1, fi1); var fbp = fb.Canvas.ToRgba32(false); fLo = 255; fHi = 0;
      for (int fx = 10; fx < 690; fx++) { int fv = fbp[(100 * fb.Canvas.W + fx) * 4]; fLo = Math.Min(fLo, fv); fHi = Math.Max(fHi, fv); }
      Eq("key image stripes", (fHi - fLo < 40) + " " + fb.Canvas.Fine, "True True");
      // 투명한 쪽 색이 번지지 않는지 + 투명도 범위
      var fi4 = new Img { W = 400, H = 400, Rgba = new byte[400 * 400 * 4] };
      for (int fi = 0; fi < fi4.Rgba.Length; fi += 4) { bool fin = fi / 4 % 400 >= 200; fi4.Rgba[fi] = (byte)(fin ? 255 : 0); fi4.Rgba[fi + 1] = (byte)(fin ? 0 : 255); fi4.Rgba[fi + 3] = (byte)(fin ? 255 : 0); }
      var fc4 = fi4.Resample(133, 133); fiBad = 0;
      for (int fi = 0; fi < fc4.Px.Length; fi += 4) if (fc4.Px[fi + 1] > 0.001f || fc4.Px[fi] > fc4.Px[fi + 3] + 1e-5f || fc4.Px[fi + 3] > 1 || fc4.Px[fi + 3] < 0) fiBad++;
      Eq("shrink edge", fiBad + "", "0");
      var fh = fc4.Half(66, 66); Eq("half", fh.Px[(30 * 66 + 60) * 4 + 3].ToString("0.00") + " " + fh.Px[(30 * 66 + 5) * 4 + 3].ToString("0.00"), "1.00 0.00");
      { // 원본 화질: 편집 창에서 확대하면 이미지만 원본 크기까지 세밀하게
        var hdRoot = Json.Parse("{\"selectedKeyType\":\"4key\",\"keys\":{\"4key\":[\"A\",\"B\"]},\"embeddedLocalImages\":[{\"imageId\":\"p\",\"extension\":\"png\",\"dataBase64\":\"" + Convert.ToBase64String(new PaintDoc(1000, 400, new byte[1600000]).Encode(0, 0, 1000, 400)) + "\"}],\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":500,\"height\":200,\"borderWidth\":0,\"inactiveImage\":\"dmnote-local-image://p\"},{\"dx\":600,\"dy\":0,\"width\":60,\"height\":60}]},\"spritePositions\":{\"4key\":[{\"id\":\"s\",\"dx\":0,\"dy\":300,\"width\":1000,\"height\":400,\"baseImage\":\"dmnote-local-image://p\"}]}}");
        var hdP = Preset.FromRoot((Dictionary<string, object>)hdRoot); string hdOut = ""; var hdCache = new BakeCache();
        foreach (var hdD in new[] { 0f, 0.75f, 8f, 0f }) { var hg = new SizeGfx(); new Scene(hdP, "4key", 0.5f, hg, hdCache, hdD); hg.L.Sort(StringComparer.Ordinal); hdOut += string.Join(" ", hg.L) + "/"; }
        Eq("detail", hdOut, "250x150 250x2 250x2 254x104 254x104 30x150 30x2 30x2 500x200 50x50 54x54/379x154 379x154 750x300/1000x400 1004x404 1004x404//");
      }
      Eq("shrink tiny", new Img { W = 5, H = 3000, Rgba = new byte[60000] }.Resample(1, 1).W + "" + fi4.Resample(1, 400).H + fi4.Resample(800, 10).W, "1400800");
    }
    { // 버츄얼
      Func<int,int,int,int,int,int,string> pvPng = (w,h,x0,y0,x1,y1) => { var d = new byte[w*h*4]; for (int y=y0;y<y1;y++) for (int x=x0;x<x1;x++) { int o=(y*w+x)*4; d[o]=200; d[o+1]=100; d[o+2]=50; d[o+3]=255; } return "data:image/png;base64," + Convert.ToBase64String(new PaintDoc(w,h,d).Encode(0,0,w,h)); };
      string pvHead = pvPng(1024,704,200,120,800,690), pvHtml = "<html><script>const TEX={\"head\": \""+pvHead+"\", \"body\": \""+pvPng(1024,1536,300,600,700,1450)+"\", \"fill\": \""+pvHead+"\", \"il\": \""+pvPng(92,116,10,10,80,100)+"\", \"ir\": \""+pvPng(92,116,10,10,80,100)+"\", \"mask\": \""+pvPng(1024,704,338,538,627,628)+"\"};</script></html>";
      Eq("puppet other page", (Puppet.Parts("<html>안녕</html>") == null) + " " + (Puppet.Load("<html>안녕</html>", Png.Decode) == null) + " " + (Puppet.Parts(pvHtml.Replace("\"ir\"", "\"xx\"")) == null), "True True True");
      var pv = Puppet.Load(pvHtml, Png.Decode);
      Eq("puppet parts", pv.Draw.Count + " " + pv.Tex[Puppet.Chin].Rgba[(580*1024+500)*4+3] + " " + pv.Tex[Puppet.Chin].Rgba[(300*1024+500)*4+3], "8 255 0");
      bool pvOk = true; float pvL = 0, pvR = 0;
      for (int side = 0; side < 2; side++)
      {
        for (int pk = 0; pk < 400; pk++)
        {
          pv.Step(pk % 50 == 0 ? 5f : 1 / 60f, new Puppet.Input { Face = new[] { "basic","smile","wow","sleepy","shy","?" }[pk / 70], Follow = true, X = side == 0 ? -1 : 1, Voice = pk % 90 / 90f }); pv.Build();
          foreach (var pm in pv.Draw) { for (int j = 0; j < pm.NV * 2; j++) if (!(pm.P[j] > -300 && pm.P[j] < 1700)) pvOk = false; for (int j = 0; j < pm.NT; j++) if (pm.T[j] < 0 || pm.T[j] >= pm.NV) pvOk = false; }
        }
        float pvC = 0; for (int j = 0; j < pv.Draw[0].NV; j++) pvC += pv.Draw[0].P[j * 2] / pv.Draw[0].NV; if (side == 0) pvL = pvC; else pvR = pvC;
      }
      Eq("puppet moves", pvOk + " " + (pvR > pvL + 5), "True True");
      pv.Pose(0,0,0,0,0,0,0,0, 0,0,1,1,0,0,1,0,0); pv.Build(); Eq("puppet closed eyes", pv.Draw[5].NT + " " + pv.Draw[6].NT + " " + (pv.Draw[7].NT > 0), "0 0 True");
      var pvP = Preset.Load("{\"keys\":{\"4key\":[\"A\"]},\"keyPositions\":{\"4key\":[{\"dx\":0,\"dy\":0,\"width\":60,\"height\":60}]}}"); string pvRef = pvP.AddVideo(System.Text.Encoding.UTF8.GetBytes(pvHtml), "html");
      var pvEl = new Dictionary<string,object> { {"id","v"},{"dx",0.0},{"dy",0.0},{"width",200.0},{"height",400.0},{"media","puppet"},{"device","puppet"},{"puppetFile",pvRef},{"puppetGaze","auto"} };
      pvP.Root["camPositions"] = new Dictionary<string,object> { { "4key", new List<object> { pvEl } } };
      var pvS = new Scene(pvP, "4key", 0.5f, new SizeGfx(), new BakeCache(), 0f);
      Eq("puppet scene", pvS.Puppets.Count + " " + pvS.CamDevices.Count + " " + pvS.Videos.Count + " " + pvS.Puppets[0].BoxW + " " + pvS.Puppets[0].Follow + " " + pvS.Puppets[0].Look + " " + (pvS.Puppets[0].Path == pvRef), "1 0 0 100 False full True");
      Eq("puppet saved", J.Arr(Preset.ForSave(pvP.Root), "embeddedLocalVideos").Count + "", "1"); J.Arr(J.Obj(pvP.Root, "camPositions"), "4key").Clear(); Eq("puppet dropped", (J.Arr(Preset.ForSave(pvP.Root), "embeddedLocalVideos") == null) + "", "True");
      if (System.IO.File.Exists("data/facenet.bin"))
      {
        var fnN = new FaceNet(System.IO.File.ReadAllBytes("data/facenet.bin")); var fnP = new byte[320*240*4]; for (int i = 0; i < fnP.Length; i++) fnP[i] = (byte)(i * 7919 >> 5);
        Eq("face none", fnN.Track(new byte[320*240*4], 320, 240, true) + " " + fnN.Track(fnP, 320, 240, false), "False False");
      }
      var fnZ = new FaceNet.Face { Yaw = .1f, Pitch = .2f, Roll = .05f, Eye = .3f }; var fnR = FaceNet.Relative(new FaceNet.Face { Yaw = .2f, Pitch = .3f, Roll = .05f, Eye = .1f, Mouth = .14f }, fnZ);
      Eq("face relative", fnR.Yaw.ToString("0.00") + " " + fnR.Pitch.ToString("0.00") + " " + fnR.Roll.ToString("0.00") + " " + fnR.Eye.ToString("0.00") + " " + fnR.Mouth.ToString("0.00"), "-0.45 0.90 0.00 0.00 1.00");
    }
    { // 테두리와 배경이 같은 색이면 경계가 안 보여요
      Func<string,string,float,float,string> smF = (bg,bd,wid,scl) => { var sf = KeyBaker.Bake(new FaceStyle { Background = new Paint { Solid = Css.ParseOr(bg, RGBA.White) }, Border = new Paint { Solid = Css.ParseOr(bd, RGBA.White) }, BorderWidth = wid, Radius = 10, ImageBrightness = 1 }, 60, 60, scl, null); var sg = KeyBaker.Bake(new FaceStyle { Background = new Paint { Solid = Css.ParseOr(bg, RGBA.White) }, Radius = 10, ImageBrightness = 1 }, 60, 60, scl, null); float mx = 0; for (int j = 0; j < sf.Canvas.Px.Length; j++) mx = Math.Max(mx, Math.Abs(sf.Canvas.Px[j] - sg.Canvas.Px[j])); return (mx < 0.002f) + ""; };
      Eq("same color border", smF("#fff","#fff",3,1) + smF("#fff","#fff",2.3f,0.77f) + smF("rgba(255,0,0,0.5)","rgba(255,0,0,0.5)",3.4f,1.3f) + smF("#fff","#f00",3,1), "TrueTrueTrueFalse");
    }
    { // 줄여 그릴 때 쓰는 작은 그림
      var hvP = new byte[6 * 3 * 4]; for (int j = 0; j < 18; j++) { hvP[j*4] = 200; hvP[j*4+1] = 10; hvP[j*4+2] = 30; hvP[j*4+3] = (byte)(j % 6 < 2 ? 255 : 0); } hvP[2*4] = 7;
      var hv = Img.Halves(hvP, 6, 3, 16);
      Eq("halves", string.Join(" ", hv.Select(o => o.Length / 4 + "")) + " " + hv[0][0] + "," + hv[0][3] + "," + hv[0][7] + " " + hv[1][0] + "," + hv[1][3] + " " + Img.Halves(new byte[64*32*4], 64, 32, 6).Length + Img.Halves(new byte[4], 1, 1, 6).Length, "3 1 200,255,0 200,128 60");
    }
    Console.WriteLine(fail==0 ? "모두 통과" : fail+"개 실패");
    return fail;
  }
}
