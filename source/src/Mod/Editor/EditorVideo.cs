// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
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
                SelectSingle(3, list.Count - 1);
                panelOpen = true; layerPage = false;
                Changed(false);
                if (reference != path) Toast("영상을 추가했어요");
            });
        }

        /// <summary>새로 넣은 영상이 열리면 상자를 영상 비율에 맞춰요 (한 번).</summary>
        void VideoTick()
        {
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
                        Changed();
                    });
                },
            });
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
                Kind = RK.Number, Id = id, Label = label, Suffix = "s",
                GetN = () => J.Num(el, key, 0),
                SetN = v => { el[key] = Round(Mathf.Clamp(v, 0, 36000)); Changed(); },
            };
        }
    }
}
