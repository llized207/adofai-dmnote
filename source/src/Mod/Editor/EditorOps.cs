// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>캔버스 오른쪽 클릭 메뉴: 키 추가 / 삭제 / 복제 / 카운터 초기화 (DM Note 키 매핑 문서와 같은 동작).</summary>
    public sealed partial class EditorWindow
    {
        Rect menuAt; // 마지막 오른쪽 클릭 메뉴 자리 (이어서 뜨는 메뉴도 여기에)

        void OpenContextMenu(Vector2 m)
        {
            int hit = HitElement(m);
            var opts = new List<KeyValuePair<string, string>>();
            float rx = viewX + (m.x - canvasRect.x) / Z, ry = viewY + (m.y - canvasRect.y) / Z;
            if (hit >= 0)
            {
                if (!(Multi && sel.Contains(Enc(elems[hit].Kind, elems[hit].Index)))) SelectSingle(elems[hit].Kind, elems[hit].Index);
                opts = ElementActions();
            }
            else
            {
                opts.Add(new KeyValuePair<string, string>("키 추가", "add"));
                opts.Add(new KeyValuePair<string, string>("KPS 칸 추가", "addstat"));
                opts.Add(new KeyValuePair<string, string>("게임 정보 추가", "addinfo"));
                opts.Add(new KeyValuePair<string, string>("그래프 추가", "addgraph"));
                opts.Add(new KeyValuePair<string, string>("노브 추가", "addknob"));
                opts.Add(new KeyValuePair<string, string>("커서 트래커 추가", "addcursor"));
                opts.Add(new KeyValuePair<string, string>("텍스트 추가", "addtext"));
                opts.Add(new KeyValuePair<string, string>("이미지 추가 (파일 고르기)", "addimage"));
                opts.Add(new KeyValuePair<string, string>("캠 추가", "addcam"));
                opts.Add(new KeyValuePair<string, string>("영상 추가 (파일 고르기)", "addvideo"));
                opts.Add(new KeyValuePair<string, string>("모니터 화면 추가", "addmonitor"));
                opts.Add(new KeyValuePair<string, string>("그림 그리기", "adddraw"));
            }
            bool adding = hit < 0;
            float h = (opts.Count * 28 + 8) * K;
            float w = 150 * K;
            foreach (var o in opts) w = Mathf.Max(w, (Ui.TextWidth(o.Key, 12, false) + (adding ? 24 + IconGap : 24)) * K);
            var r = new Rect(m.x + 2, m.y + 2, w, h);
            if (r.yMax > wy + BarY * K) r.y = Mathf.Max(m.y - h - 2, Mathf.Min(wy + BarY * K - h, wy + 4 * K)); // 메뉴가 길어도 창 위로 안 나가게
            if (r.xMax > Screen.width) r.x = Mathf.Max(0, m.x - w - 2);
            menuAt = r;
            OpenDropdown(r, opts, v => ContextAction(v, rx, ry), adding);
        }

        /// <summary>지금 고른 것에 할 수 있는 동작 (오른쪽 클릭 메뉴와 기능 검색이 같이 써요).</summary>
        /// <summary>고른 요소에 들어 있는 이미지 (텍스트 요소는 빼고). 없으면 null.</summary>
        string PictureRef()
        {
            var el = Multi ? null : El(); if (el == null || ov.CurrentPreset == null) return null;
            string r = null;
            if (selKind == 2) r = TextStyle(el) == null ? J.Str(el, "baseImage") : null;
            else if (selKind == 0 || NoPress) { r = TextAct ? J.Str(el, "activeImage") : null; if (string.IsNullOrEmpty(r)) r = J.Str(el, "inactiveImage"); }
            return string.IsNullOrEmpty(r) || ov.CurrentPreset.ResolveImage(r) == null ? null : r;
        }

        /// <summary>잘리거나 찌그러지지 않게 이미지에 요소 크기를 맞춰요. real이면 이미지 1픽셀 = 게임 화면 1픽셀.</summary>
        void RealSize(bool real)
        {
            string rf = PictureRef(); if (rf == null) return;
            var el = El(); var im = ReadImage(ov.CurrentPreset.ResolveImage(rf).Data);
            if (im == null || im.W < 1 || im.H < 1) { Toast("이미지를 읽지 못했어요"); return; }
            float w = J.Num(el, "width", 60), h = J.Num(el, "height", 60), cx = J.Num(el, "dx", 0) + w / 2, cy = J.Num(el, "dy", 0) + h / 2;
            float edge = 0, grow = 1;
            if (selKind == 2) grow = Mathf.Max(0.01f, Mathf.Abs(J.Num(J.Obj(el, "idleTransform"), "scale", 1)));
            else
            {
                bool act = TextAct && !string.IsNullOrEmpty(J.Str(el, "activeImage"));
                var f = KeyStyle.Resolve(new KeyElement { Raw = el, W = w, H = h }, act, ov.CurrentPreset);
                if (f.Border != null) edge = f.BorderWidth * 2;
                el.Remove(TfKey(act)); el[act ? "activeImageFit" : "idleImageFit"] = "cover"; if (!act) el.Remove("activeImageOwn");
            }
            float nw = real ? im.W / ov.PixelScale / grow : Mathf.Max(1, w - edge), nh = nw * im.H / im.W;
            nw += edge; nh += edge;
            el["width"] = (double)nw; el["height"] = (double)nh; el["dx"] = (double)(cx - nw / 2); el["dy"] = (double)(cy - nh / 2);
            Changed(false);
            Toast(!real ? Loc.T("원본 비율로 맞췄어요") : im.W > Screen.width || im.H > Screen.height
                ? Loc.F("원본이 게임 화면보다 커서 다 안 보일 수 있어요 ({0}×{1})", im.W, im.H) : Loc.F("원본 크기로 맞췄어요 ({0}×{1})", im.W, im.H));
        }

        List<KeyValuePair<string, string>> ElementActions()
        {
            var opts = new List<KeyValuePair<string, string>>();
            if (Multi)
            {
                opts.Add(new KeyValuePair<string, string>("맨 위로", "top"));
                opts.Add(new KeyValuePair<string, string>("맨 아래로", "bottom"));
                opts.Add(new KeyValuePair<string, string>("그룹으로 묶기", "group"));
                opts.Add(new KeyValuePair<string, string>("같은 층으로", "level"));
                if (PickedSprites().Count > 0) opts.Add(new KeyValuePair<string, string>("키에 붙이기", "attach"));
                opts.Add(LockOpt(SelectedEls().TrueForAll(IsLocked)));
                if (SelKeyIndices().Count > 0 && ClipMaps() > 0) opts.Add(new KeyValuePair<string, string>("매핑만 붙여넣기", "pastemap"));
                if (SelectionHasGroup()) opts.Add(new KeyValuePair<string, string>("그룹 풀기", "ungroup"));
                if (selKind == 0) opts.Add(new KeyValuePair<string, string>("횟수 정하기", "setcount"));
                if (PickedTexts().Count > 1) opts.Add(new KeyValuePair<string, string>("텍스트 연결", "textjoin"));
                opts.Add(new KeyValuePair<string, string>(Loc.F("{0}개 삭제", sel.Count), "del"));
            }
            else
            {
                opts.Add(new KeyValuePair<string, string>("맨 위로", "top"));
                opts.Add(new KeyValuePair<string, string>("맨 아래로", "bottom"));
                opts.Add(LockOpt(SelectedEls().TrueForAll(IsLocked)));
                if (PictureRef() != null)
                {
                    opts.Add(new KeyValuePair<string, string>("원본 크기로", "realsize"));
                    opts.Add(new KeyValuePair<string, string>("원본 비율로", "realratio"));
                }
                if (selKind == 0)
                {
                    opts.Add(new KeyValuePair<string, string>("키 매핑 바꾸기", "map"));
                    if (ClipMaps() > 0) opts.Add(new KeyValuePair<string, string>("매핑만 붙여넣기", "pastemap"));
                    opts.Add(new KeyValuePair<string, string>("키 꾸미기", "deco"));
                    opts.Add(new KeyValuePair<string, string>("키 그림 그리기", "drawidle"));
                    opts.Add(new KeyValuePair<string, string>("눌린 모습 그리기", "drawactive"));
                    opts.Add(new KeyValuePair<string, string>("복제", "dup"));
                    opts.Add(new KeyValuePair<string, string>("횟수 정하기", "setcount"));
                    opts.Add(new KeyValuePair<string, string>("카운터 초기화", "count"));
                    opts.Add(new KeyValuePair<string, string>("키 삭제", "del"));
                }
                else
                {
                    if (selKind == 2) opts.Add(new KeyValuePair<string, string>("키로 만들기", "tokey"));
                    if (selKind == 2) opts.Add(HostIndex(El()) >= 0 ? new KeyValuePair<string, string>("키에서 떼기", "detach") : new KeyValuePair<string, string>("키에 붙이기", "attach"));
                    if (selKind == 2 && TextStyle(El()) != null) opts.Add(new KeyValuePair<string, string>("글자 분리", "textpick"));
                    opts.Add(new KeyValuePair<string, string>("복제", "dup"));
                    opts.Add(new KeyValuePair<string, string>(selKind == 1 ? "칸 삭제" : selKind == 3 ? (CamRef.IsVideo(El()) ? "영상 삭제" : CamRef.IsScreen(El()) ? "모니터 화면 삭제" : "캠 삭제") : selKind == 4 ? "그래프 삭제" : selKind == 5 ? "노브 삭제" : selKind == 6 ? "커서 트래커 삭제" : TextStyle(El()) != null ? "삭제" : "이미지 삭제", "del"));
                }
            }
            return opts;
        }

        void ContextAction(string v, float rx, float ry)
        {
            switch (v)
            {
                case "map": StartCapture(); propTab = 0; panelOpen = true; break;
                case "dup": Duplicate(); break;
                case "pastemap": PasteMaps(); break;
                case "group": GroupSelected(); break;
                case "top": MoveToEdge(true); break;
                case "bottom": MoveToEdge(false); break;
                case "lock": ToggleLockSelected(); break;
                case "ungroup": UngroupSelected(); break;
                case "count":
                    {
                        string name = KeyName(selIndex);
                        if (name != null) { ov.ResetKeyCount(name); Toast("카운터를 초기화했어요"); }
                        break;
                    }
                case "realsize": RealSize(true); break;
                case "realratio": RealSize(false); break;
                case "setcount": StartCountEdit(); break;
                case "del": DeleteSelected(); break;
                case "add": AddKey(rx, ry); break;
                case "addstat": AddStat(rx, ry); break;
                case "addinfo": AskInfo(menuAt, rx, ry); break;
                case "addcam": AddCam(rx, ry); break;
                case "addvideo": AddVideo(rx, ry); break;
                case "addmonitor": AddMonitor(rx, ry); break;
                case "tokey": SpriteToKey(El()); break;
                case "attach": AttachPicked(); break;
                case "level": MergeLevels(); break;
                case "detach": DetachPicked(); break;
                case "deco": propTab = 3; panelOpen = true; layerPage = false; panelScroll = 0; break;
                case "drawidle": OpenKeyPaint(El(), false); break;
                case "drawactive": OpenKeyPaint(El(), true); break;
                case "textpick": StartTextPick(El()); break;
                case "textjoin": JoinPicked(); break;
                case "addtext": AddTextElement(rx, ry); break;
                case "addimage": AddSprite(rx, ry); break;
                case "adddraw": OpenPaintNew(rx, ry); break;
                case "addgraph": AddGraph(rx, ry); break;
                case "addknob": AddKnob(rx, ry); break;
                case "addcursor": AddCursor(rx, ry); break;
            }
        }

        string KeyName(int index)
        {
            var keys = J.Arr(J.Obj(ov.CurrentPreset.Root, "keys"), Tab);
            if (keys == null || index < 0 || index >= keys.Count) return null;
            var s = keys[index] as string;
            if (s != null) return s.Trim().ToUpperInvariant();
            var multi = J.Arr(keys[index], "keys");
            return multi != null && multi.Count > 0 ? Convert.ToString(multi[0]).Trim().ToUpperInvariant() : null;
        }

        /// <summary>탭의 배열을 가져오고, 없으면 만들어요.</summary>
        List<object> EnsureArr(string mapName)
        {
            var root = ov.CurrentPreset.Root;
            var map = J.Obj(root, mapName);
            if (map == null) { map = new Dictionary<string, object>(); root[mapName] = map; }
            var arr = J.Arr(map, Tab);
            if (arr == null) { arr = new List<object>(); map[Tab] = arr; }
            return arr;
        }

        void AddKey(float rx, float ry)
        {
            var keys = EnsureArr("keys");
            var pos = EnsureArr("keyPositions");
            while (keys.Count < pos.Count) keys.Add("");
            while (pos.Count < keys.Count) pos.Add(NewKeyPos(0, 0));
            keys.Add("");
            pos.Add(NewKeyPos(Mathf.Round(rx - 30), Mathf.Round(ry - 30)));
            SelectSingle(0, pos.Count - 1);
            propTab = 0; panelOpen = true; panelScroll = 0;
            Changed();
            StartCapture(); // 새 키는 바로 매핑할 키를 받아요
            Toast("매핑할 키를 누르세요 (Esc로 건너뛰기)");
        }

        static Dictionary<string, object> NewKeyPos(float x, float y)
        {
            return new Dictionary<string, object>
            {
                { "id", Guid.NewGuid().ToString() },
                { "dx", (double)x }, { "dy", (double)y },
                { "width", 60.0 }, { "height", 60.0 },
                { "hidden", false }, { "count", 0.0 },
                { "noteColor", "#FFFFFF" }, { "noteOpacity", 80.0 },
            };
        }

        void AddStat(float rx, float ry)
        {
            var list = EnsureArr("statPositions");
            var d = NewKeyPos(Mathf.Round(rx - 60), Mathf.Round(ry - 20));
            d["width"] = 120.0; d["height"] = 40.0;
            d["statType"] = "kps";
            d["zIndex"] = 0.0;
            list.Add(d);
            SelectSingle(1, list.Count - 1);
            propTab = 0; panelOpen = true; panelScroll = 0;
            Changed();
        }

        void Duplicate()
        {
            var el = El();
            if (el == null) return;
            var copy = Json.Parse(Json.Write(el)) as Dictionary<string, object>;
            if (copy == null) return;
            copy["id"] = Guid.NewGuid().ToString();
            copy.Remove("layerLocked");
            copy["dx"] = Round(J.Num(el, "dx", 0) + 10);
            copy["dy"] = Round(J.Num(el, "dy", 0) + 10);
            if (selKind == 0)
            {
                var keys = EnsureArr("keys");
                var pos = EnsureArr("keyPositions");
                while (keys.Count < pos.Count) keys.Add("");
                keys.Add(selIndex < keys.Count ? Json.Parse(Json.Write(keys[selIndex])) : ""); // 매핑도 그대로 (둘 다 눌려요)
                pos.Add(copy);
                CopyAttached(el, copy, 10);
                SelectSingle(0, pos.Count - 1);
                Toast("복제했어요");
            }
            else
            {
                var list = ElemList(selKind);
                list.Add(copy);
                SelectSingle(selKind, list.Count - 1);
            }
            Changed();
        }

        void DeleteSelected()
        {
            if (selKind < 0) return;
            if (PrimaryLocked) { Toast("잠긴 레이어예요. 잠금을 풀고 지워 주세요"); return; }
            int n = MultiCount;
            DeleteMany();
            selKind = -1;
            sel.Clear();
            CloseSub();
            fontPage = false;
            CancelCapture();
            Changed();
            Toast(n > 1 ? Loc.F("{0}개를 삭제했어요", n) : "삭제했어요");
        }
    }
}
