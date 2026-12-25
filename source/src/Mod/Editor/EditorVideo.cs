// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>영상 파일 요소: 추가·파일 고르기·설정. 모양 설정은 캠과 같이 써요.</summary>
    public sealed partial class EditorWindow
    {
        Dictionary<string, object> fitEl; // 영상이 열리면 비율을 맞출 요소
        float fitUntil;

        static string VideoName(Dictionary<string, object> el)
        {
            string p = J.Str(el, "videoName") ?? J.Str(el, "videoPath", "") ?? "";
            if (p.StartsWith(Preset.VideoPrefix, StringComparison.Ordinal)) return "";
            p = p.Substring(p.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            int dot = p.LastIndexOf('.');
            return dot > 0 ? p.Substring(0, dot) : p;
        }

        static void FitToVideo(Dictionary<string, object> el, Texture tex)
        {
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f;
            float ch = 1 - (J.Num(el, "cropTop", 0) + J.Num(el, "cropBottom", 0)) / 100f;
            float w = J.Num(el, "width", 320);
            el["height"] = Round(Mathf.Max(1, w * (tex.height * ch) / Mathf.Max(1, tex.width * cw)));
        }

        void PickVideo(Action<string> done)
        {
            if (FilePicker.IsOpen) return;
            FilePicker.OpenFor(null, Loc.T("영상") + " (*.mp4;*.webm;*.mov;*.m4v;*.avi;*.wmv)\0*.mp4;*.webm;*.mov;*.m4v;*.avi;*.wmv\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("영상 선택"), path =>
            {
                if (File.Exists(path)) done(path);
            });
        }

        /// <summary>프리셋 안에 넣고 참조를, 너무 크면 파일 위치를 그대로 돌려줘요.</summary>
        string VideoRef(string path)
        {
            string r = ov.EmbedVideo(path);
            if (r == null) Toast(Loc.F("영상이 {0}MB보다 커서 프리셋에 못 넣고 파일 위치만 저장해요", Overlay.MaxVideoMB));
            return r ?? path;
        }

        void AddVideo(float cx, float cy)
        {
            PickVideo(path =>
            {
                if (!IsOpen || ov == null || ov.CurrentPreset == null) return;
                string reference = VideoRef(path);
                var list = EnsureArr("camPositions");
                float w = 320, h = 180, maxZ = 0;
                foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
                var el = new Dictionary<string, object>
                {
                    { "id", Guid.NewGuid().ToString() },
                    { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                    { "rotation", 0.0 }, { "hidden", false }, { "zIndex", (double)(maxZ + 1) },
                    { "media", "video" }, { "videoPath", reference }, { "videoName", Path.GetFileName(path) }, { "videoLoop", true }, { "videoVolume", 0.0 }, { "videoSpeed", 100.0 },
                    { "cropLeft", 0.0 }, { "cropRight", 0.0 }, { "cropTop", 0.0 }, { "cropBottom", 0.0 },
                    { "flipX", false }, { "flipY", false },
                };
                list.Add(el);
                fitEl = el; fitUntil = Time.unscaledTime + 15f;
                checkEl = el; checkUntil = Time.unscaledTime + 60f;
                SelectSingle(3, list.Count - 1);
                panelOpen = true; layerPage = false;
                Changed(false);
                if (reference != path) Toast("영상을 추가했어요");
            });
        }

        /// <summary>새로 넣은 영상이 열리면 상자를 영상 비율에 맞춰요 (한 번).</summary>
        void VideoTick()
        {
            ShrinkTick();
            if (fitEl == null) return;
            var arr = ElemList(3);
            if (Time.unscaledTime > fitUntil || arr == null || !arr.Contains(fitEl)) { fitEl = null; return; }
            if (drag != DragMode.None) return;
            var tex = CamManager.Get(CamRef.From(fitEl), true);
            if (tex == null || tex.width <= 16) return;
            FitToVideo(fitEl, tex);
            fitEl = null;
            Changed(false);
        }

        void BuildVideoRows(CardDef a, Dictionary<string, object> el)
        {
            a.Rows.Add(new Row
            {
                Kind = RK.Button, Label = "영상 파일", Suffix = "고르기",
                Click = () =>
                {
                    int kind = selKind, index = selIndex;
                    PickVideo(path =>
                    {
                        var t = El();
                        if (t == null || selKind != kind || selIndex != index || !CamRef.IsVideo(t)) return;
                        t["videoPath"] = VideoRef(path);
                        t["videoName"] = Path.GetFileName(path);
                        checkEl = t; checkUntil = Time.unscaledTime + 60f;
                        Changed();
                    });
                },
            });
            a.Rows.Add(new Row { Kind = RK.Button, Label = "화질", Suffix = "줄이기", Click = () => OpenShrinkMenu(el, lastBtnRect) });
            a.Rows.Add(new Row
            {
                // 원본 영상 크기 대비 (비율 유지, 가운데 기준)
                Kind = RK.Number, Id = "vscale", Label = "크기 배율", Suffix = "%",
                GetN = () => VideoScale(el),
                SetN = v =>
                {
                    float cur = VideoScale(el);
                    if (cur <= 0) { Toast("영상이 아직 안 열렸어요"); return; }
                    float k = Mathf.Clamp(v, 1, 1000) / cur;
                    float w = J.Num(el, "width", 320), h = J.Num(el, "height", 180);
                    float nw = Mathf.Max(1, w * k), nh = Mathf.Max(1, h * k);
                    el["dx"] = Round(J.Num(el, "dx", 0) + (w - nw) / 2); el["dy"] = Round(J.Num(el, "dy", 0) + (h - nh) / 2);
                    el["width"] = Round(nw); el["height"] = Round(nh);
                    Changed();
                },
            });
        }

        // ── 화질 줄이기 ──
        Dictionary<string, object> checkEl; float checkUntil;   // 새로 고른 영상: 열리면 너무 큰지 봐요
        string bigId; int bigW, bigH; long bigBytes;            // 알림 창에 보여줄 영상
        string shrinkId, shrinkPath; object shrinkRoot;         // 줄이는 중인 요소
        const long BigBytes = 50L * 1024 * 1024;
        const int BigShort = 1080;                              // 짧은 변이 이보다 크면 (1440p·4K)

        /// <summary>id로 영상 요소 찾기 (되돌리기를 하면 객체가 바뀌어서 id로).</summary>
        Dictionary<string, object> VideoById(string id)
        {
            var cams = ov.CurrentPreset != null ? J.Obj(ov.CurrentPreset.Root, "camPositions") : null;
            if (cams == null || string.IsNullOrEmpty(id)) return null;
            foreach (var v in cams.Values)
            {
                var l = v as List<object>;
                if (l != null) foreach (var o in l) if (CamRef.IsVideo(o) && J.Str(o, "id") == id) return o as Dictionary<string, object>;
            }
            return null;
        }

        void ShrinkTick()
        {
            // 새로 넣은 영상이 크면 알림
            if (checkEl != null && pop == Pop.None && drag == DragMode.None)
            {
                int w, h; long bytes; double sec; string file;
                if (Time.unscaledTime > checkUntil) checkEl = null;
                else if (VideoManager.Info(CamRef.From(checkEl), out w, out h, out bytes, out sec, out file))
                {
                    if ((Mathf.Min(w, h) > BigShort || bytes > BigBytes) && Sizes(w, h).Count > 0 && VideoShrink.Current == null)
                    {
                        bigId = J.Str(checkEl, "id"); bigW = w; bigH = h; bigBytes = bytes;
                        CommitEditIfAny();
                        pop = Pop.BigVideo;
                    }
                    checkEl = null;
                }
            }
            // 다 줄였으면 바꿔 끼우기
            var job = VideoShrink.Take();
            if (job == null) return;
            var el = VideoById(shrinkId);
            bool same = el != null && ReferenceEquals(shrinkRoot, ov.CurrentPreset.Root) && J.Str(el, "videoPath") == shrinkPath;
            if (job.Cancelled) Toast("화질 줄이기를 취소했어요");
            else if (job.Error != null) Toast(Loc.F("화질을 줄이지 못했어요: {0}", job.Error.Length > 60 ? job.Error.Substring(0, 60) + "…" : job.Error));
            else if (same)
            {
                long now = 0, was = 0;
                try { now = new FileInfo(job.Output).Length; was = new FileInfo(job.Input).Length; } catch (Exception) { }
                string r = ov.EmbedVideo(job.Output);
                if (r == null) Toast(Loc.F("줄인 영상도 {0}MB보다 커요. 더 낮은 화질로 해 보세요", Overlay.MaxVideoMB));
                else
                {
                    el["videoPath"] = r;
                    Changed(false);
                    Toast(Loc.F("화질을 줄였어요: {0} → {1} (Ctrl+Z로 되돌리기)", MB(was), MB(now)));
                }
            }
            if (!job.Cancelled) try { File.Delete(job.Output); } catch (Exception) { }
        }

        static string MB(long b) { return (b / 1048576.0).ToString(b < 10485760 ? "0.0" : "0", CultureInfo.InvariantCulture) + "MB"; }

        /// <summary>원본보다 작은 화질들 (짧은 변 px).</summary>
        static List<int> Sizes(int w, int h)
        {
            var l = new List<int>();
            int s = Mathf.Min(w, h);
            foreach (var p in new[] { 1080, 720, 480, 360 }) if (p < s) l.Add(p);
            if (l.Count == 0 && s >= 240) l.Add(s / 2 * 2); // 이미 작으면 같은 크기로 용량만
            return l;
        }

        /// <summary>추천 화질: 지금 보이는 크기에 충분한 것 중 가장 작은 것 (최소 480, 최대 1080).</summary>
        int Suggest(Dictionary<string, object> el, int w, int h)
        {
            var l = Sizes(w, h);
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f;
            float full = J.Num(el, "width", 320) * ov.PixelScale / Mathf.Max(0.05f, cw) * Mathf.Min(w, h) / w; // 화면에서 짧은 변
            int best = l[0];
            foreach (var p in l) if (p >= full * 1.2f && p >= 480) best = p;
            return best;
        }

        void StartShrink(string id, int size)
        {
            var el = VideoById(id);
            int w, h; long bytes; double sec; string file;
            if (el == null || !VideoManager.Info(CamRef.From(el), out w, out h, out bytes, out sec, out file)) { Toast("영상이 아직 안 열렸어요"); return; }
            float k = Mathf.Min(1f, size / (float)Mathf.Min(w, h));
            int nw = Mathf.Max(2, Mathf.RoundToInt(w * k / 2) * 2), nh = Mathf.Max(2, Mathf.RoundToInt(h * k / 2) * 2);
            long rate = size >= 1080 ? 6000000 : size >= 720 ? 3000000 : size >= 480 ? 1500000 : 800000;
            if (sec > 1) rate = Math.Max(300000, Math.Min(rate, (long)(bytes * 8 / sec))); // 원본보다 용량이 커지지 않게
            var job = VideoShrink.Start(file, VideoManager.TempDir, nw, nh, rate);
            if (job == null) { Toast("다른 영상을 줄이는 중이에요"); return; }
            shrinkId = id; shrinkPath = J.Str(el, "videoPath"); shrinkRoot = ov.CurrentPreset.Root;
        }

        void DrawBigVideo(Event e)
        {
            var el = VideoById(bigId);
            if (el == null) { pop = Pop.None; return; }
            var sizes = Sizes(bigW, bigH);
            if (sizes.Count > 3) sizes.RemoveRange(3, sizes.Count - 3);
            int best = Suggest(el, bigW, bigH);
            Ui.Fill(Ui.R(0, 0, WW, WH), new Color(0, 0, 0, 0.45f));
            float x = WW / 2 - 180, y = WH / 2 - 78;
            popRect = Ui.R(x, y, 360, 156);
            Ui.Box(popRect, Ui.Popup, 10, Ui.PopupBorder, 1);
            Ui.Text(Ui.R(x + 16, y + 12, 330, 22), "영상이 커서 렉이 걸릴 수 있어요", 14, Ui.Value, TextAnchor.MiddleLeft, true);
            Ui.Text(Ui.R(x + 16, y + 36, 330, 18), Loc.F("{0}×{1} · {2}. 화질을 줄일까요?", bigW, bigH, MB(bigBytes)), 12, Ui.Label);
            Ui.Text(Ui.R(x + 16, y + 54, 330, 18), "원본 파일은 그대로 둬요. 투명한 영상은 배경이 검게 돼요", 10.5f, Ui.Dim);
            float bw = (328f - 8 * (sizes.Count - 1)) / sizes.Count;
            for (int i = 0; i < sizes.Count; i++)
            {
                var b = Ui.R(x + 16 + i * (bw + 8), y + 80, bw, 28);
                bool rec = sizes[i] == best;
                Ui.Box(b, rec ? Ui.Accent : Ui.Hover(b) ? Ui.PillHover : Ui.Pill, 6);
                Ui.Text(b, rec ? Loc.F("{0}p (추천)", sizes[i]) : sizes[i] + "p", 12, rec ? Color.white : Ui.Value, TextAnchor.MiddleCenter, rec);
                if (Ui.Click(b)) { pop = Pop.None; StartShrink(bigId, sizes[i]); return; }
            }
            var keep = Ui.R(x + 16, y + 116, 328, 28);
            Ui.Box(keep, Ui.Hover(keep) ? Ui.PillHover : Ui.Pill, 6);
            Ui.Text(keep, "그대로 쓰기", 12, Ui.Value, TextAnchor.MiddleCenter);
            if (Ui.Click(keep)) pop = Pop.None;
            if (e.type == EventType.MouseDown) e.Use();
        }

        /// <summary>줄이는 동안 캔버스 위쪽에 표시 + 취소.</summary>
        void DrawShrinkChip()
        {
            var job = VideoShrink.Current;
            if (job == null || job.Done) return;
            string t = Loc.F("영상 화질 줄이는 중… {0}초", job.Seconds);
            float w = Ui.TextWidth(t, 12, false) + 78, x = (WW - PanelW) / 2 - w / 2;
            Ui.Box(Ui.R(x, TitleH + 10, w, 30), Ui.Hex("#2c2c30"), 8, Ui.PopupBorder, 1);
            Ui.Text(Ui.R(x + 12, TitleH + 10, w - 66, 30), t, 12, Ui.Value);
            var c = Ui.R(x + w - 52, TitleH + 14, 46, 22);
            Ui.Box(c, Ui.Hover(c) ? Ui.PillHover : Ui.Pill, 5);
            Ui.Text(c, "취소", 11, Ui.Value, TextAnchor.MiddleCenter, true);
            if (ShrinkCancelHit) { ShrinkCancelHit = false; VideoShrink.Cancel(); }
            shrinkCancelRect = c;
        }
        Rect shrinkCancelRect; bool ShrinkCancelHit;

        /// <summary>취소 버튼은 캔버스 위에 떠 있어서 캔버스보다 먼저 클릭을 받아요.</summary>
        void ShrinkChipInput(Event e)
        {
            var job = VideoShrink.Current;
            if (job == null || job.Done || pop != Pop.None) return;
            if (e.type == EventType.MouseDown && e.button == 0 && shrinkCancelRect.Contains(e.mousePosition)) { ShrinkCancelHit = true; e.Use(); }
        }

        void OpenShrinkMenu(Dictionary<string, object> el, Rect anchor)
        {
            if (VideoShrink.Current != null) { Toast("다른 영상을 줄이는 중이에요"); return; }
            int w, h; long bytes; double sec; string file;
            if (!VideoManager.Info(CamRef.From(el), out w, out h, out bytes, out sec, out file)) { Toast("영상이 아직 안 열렸어요"); return; }
            string id = J.Str(el, "id");
            if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString(); el["id"] = id; Changed(false); }
            var sizes = Sizes(w, h);
            if (sizes.Count == 0) { Toast("이미 충분히 작은 영상이에요"); return; }
            int best = Suggest(el, w, h);
            var opts = new List<KeyValuePair<string, string>>();
            foreach (var s in sizes) opts.Add(new KeyValuePair<string, string>(s == best ? Loc.F("{0}p (추천)", s) : s + "p", s.ToString()));
            float dw = 130 * K;
            OpenDropdown(new Rect(anchor.xMax - dw, anchor.yMax + 2, dw, (opts.Count * 28 + 8) * K), opts, v => StartShrink(id, int.Parse(v)));
            Toast(Loc.F("지금 영상: {0}×{1} · {2}", w, h, MB(bytes)));
        }

        static float VideoScale(Dictionary<string, object> el)
        {
            var tex = CamManager.Get(CamRef.From(el), true);
            if (tex == null) return 0;
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f;
            return Mathf.Round(J.Num(el, "width", 320) / Mathf.Max(1, tex.width * cw) * 100f);
        }

        void BuildVideoCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var p = new CardDef();
            p.Rows.Add(Num("vspd", "재생 속도", "videoSpeed", 100, "%", el, 10, 400));
            p.Rows.Add(Num("vvol", "소리 크기", "videoVolume", 0, "%", el, 0, 100));
            p.Rows.Add(Tog("반복 재생", "videoLoop", true, el));
            p.Rows.Add(VideoTime("vst", "시작 지점", "videoStart", el));
            p.Rows.Add(VideoTime("ven", "끝 지점 (0=끝까지)", "videoEnd", el));
            cards.Add(p);
            var q = new CardDef();
            q.Rows.Add(Num("vbri", "밝기", "videoBrightness", 100, "%", el, 0, 200));
            q.Rows.Add(Num("vcon", "대비", "videoContrast", 100, "%", el, 0, 200));
            q.Rows.Add(Num("copa", "불투명도", "opacity", 100, "%", el, 0, 100));
            cards.Add(q);
        }

        Row VideoTime(string id, string label, string key, Dictionary<string, object> el)
        {
            return new Row
            {
                Kind = RK.Number, Id = id, Label = label, Suffix = "s", Range = VideoRange(el),
                GetN = () => J.Num(el, key, 0),
                SetN = v => { el[key] = Round(Mathf.Clamp(v, 0, 36000)); Changed(); },
            };
        }
    }
}
