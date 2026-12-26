// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>버츄얼 요소 추가와 설정 줄 (camPositions, media = "puppet").</summary>
    public sealed partial class EditorWindow
    {
        void PickPuppet(Action<string, string> done)
        {
            if (FilePicker.IsOpen) return;
            FilePicker.OpenFor(null, Loc.T("버츄얼") + " (*.html;*.htm)\0*.html;*.htm\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("버츄얼 파일 선택"), path =>
            {
                if (!File.Exists(path) || !IsOpen || ov == null || ov.CurrentPreset == null) return;
                string html = null;
                try { if (new FileInfo(path).Length < 40L * 1024 * 1024) html = File.ReadAllText(path); } catch (Exception) { }
                if (html == null || Puppet.Parts(html) == null) { Toast("이 모드가 읽을 수 있는 버츄얼 파일이 아니에요"); return; }
                string r = ov.EmbedVideo(path);
                if (r == null) { Toast("버츄얼 파일을 읽지 못했어요"); return; }
                done(r, Path.GetFileName(path));
            });
        }

        void AddPuppet(float cx, float cy)
        {
            PickPuppet((file, name) =>
            {
                var view = Puppet.ViewOf("full"); float w = 220, h = Mathf.Round(w * view.H / view.W), maxZ = 0;
                foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
                var list = EnsureArr("camPositions");
                list.Add(new Dictionary<string, object>
                {
                    { "id", Guid.NewGuid().ToString() },
                    { "dx", Round(cx - w / 2) }, { "dy", Round(cy - h / 2) }, { "width", (double)w }, { "height", (double)h },
                    { "rotation", 0.0 }, { "hidden", false }, { "zIndex", (double)(maxZ + 1) },
                    { "media", "puppet" }, { "device", "puppet" }, // (device: 옛 버전 모드로 열었을 때 웹캠이 켜지지 않게)
                    { "puppetFile", file }, { "puppetName", name }, { "puppetFace", "basic" }, { "puppetView", "full" }, { "puppetGaze", "mouse" },
                    { "cropLeft", 0.0 }, { "cropRight", 0.0 }, { "cropTop", 0.0 }, { "cropBottom", 0.0 },
                    { "flipX", false }, { "flipY", false },
                });
                SelectSingle(3, list.Count - 1);
                panelOpen = true; layerPage = false;
                Changed(false);
                Toast("버츄얼을 추가했어요. 오른쪽에서 표정과 웹캠을 정할 수 있어요");
            });
        }

        static string PuppetName(Dictionary<string, object> el)
        {
            string p = J.Str(el, "puppetName", "") ?? ""; int dot = p.LastIndexOf('.');
            return dot > 0 ? p.Substring(0, dot) : p;
        }

        static void FitToPuppet(Dictionary<string, object> el)
        {
            var v = Puppet.ViewOf(J.Str(el, "puppetView", "full"));
            float cw = 1 - (J.Num(el, "cropLeft", 0) + J.Num(el, "cropRight", 0)) / 100f, ch = 1 - (J.Num(el, "cropTop", 0) + J.Num(el, "cropBottom", 0)) / 100f;
            el["height"] = Round(Mathf.Max(1, J.Num(el, "width", 220) * (v.H * ch) / Mathf.Max(1, v.W * cw)));
        }

        /// <summary>장치 고르기: 이름이 목록에 없으면 (연결 안 됨)도 같이.</summary>
        static List<KeyValuePair<string, string>> DeviceOpts(string first, string[] names, string now)
        {
            var o = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(first, "") };
            foreach (var n in names) o.Add(new KeyValuePair<string, string>(n, n));
            if (!string.IsNullOrEmpty(now) && Array.IndexOf(names, now) < 0) o.Add(new KeyValuePair<string, string>(Loc.F("{0} (연결 안 됨)", now), now));
            return o;
        }

        void BuildPuppetCards(List<CardDef> cards, Dictionary<string, object> el)
        {
            var a = new CardDef();
            a.Rows.Add(new Row
            {
                Kind = RK.Button, Label = "버츄얼 파일", Suffix = "고르기",
                Click = () =>
                {
                    int kind = selKind, index = selIndex;
                    PickPuppet((file, name) =>
                    {
                        var t = El();
                        if (t == null || selKind != kind || selIndex != index || !CamRef.IsPuppet(t)) return;
                        t["puppetFile"] = file; t["puppetName"] = name; Changed();
                    });
                },
            });
            a.Rows.Add(Drop("표정", "puppetFace", "basic", el, Opts("기본", "basic", "웃음", "smile", "놀람", "wow", "졸림", "sleepy", "부끄", "shy")));
            var view = Drop("보이는 곳", "puppetView", "full", el, Opts("전신", "full", "상반신", "bust", "얼굴", "head"));
            view.SetS = v => { el["puppetView"] = v; FitToPuppet(el); Changed(); };
            a.Rows.Add(view);
            a.Rows.Add(Drop("시선", "puppetGaze", "mouse", el, Opts("마우스 따라가기", "mouse", "저절로 움직이기", "auto")));
            a.Rows.Add(new Row { Kind = RK.Button, Label = "화면 비율", Suffix = "맞추기", Click = () => { FitToPuppet(el); Changed(); } });
            a.Rows.Add(Num("copa", "불투명도", "opacity", 100, "%", el, 0, 100));
            cards.Add(a);

            // 웹캠·마이크: 이 컴퓨터에만 저장돼요 (프리셋을 받은 사람의 캠이 켜지지 않게)
            var c = new CardDef();
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "웹캠으로 얼굴 따라하기", GetB = () => settings.PuppetCam,
                SetB = v =>
                {
                    if (v && !Plat.CameraOk) { Toast("맥에서는 얼불춤이 캠을 쓸 수 없어요"); return; }
                    settings.PuppetCam = v; Main.SaveSettings();
                    Toast(v ? "웹캠을 켜는 중이에요. 정면을 봐 주세요" : "웹캠을 껐어요");
                    cardsStale = true;
                },
            });
            if (settings.PuppetCam)
            {
                c.Rows.Add(new Row
                {
                    Kind = RK.Dropdown, Label = "캠", Options = DeviceOpts("기본 캠", CamManager.DeviceNames(), settings.PuppetCamDev),
                    GetS = () => settings.PuppetCamDev ?? "", SetS = v => { settings.PuppetCamDev = v; Main.SaveSettings(); cardsStale = true; },
                });
                c.Rows.Add(new Row { Kind = RK.Button, Label = FaceCam.Status(), Suffix = "정면 맞추기", Click = () => Toast(FaceCam.Center() ? "지금 얼굴을 정면으로 맞췄어요" : FaceCam.Status()) });
            }
            c.Rows.Add(new Row
            {
                Kind = RK.Toggle, Label = "마이크로 입 움직이기", GetB = () => settings.PuppetMic,
                SetB = v =>
                {
                    if (v && !Voice.Ok) { Toast("맥에서는 마이크를 쓸 수 없어요"); return; }
                    if (v && Voice.Names().Length == 0) { Toast("연결된 마이크가 없어요"); return; }
                    settings.PuppetMic = v; Main.SaveSettings(); cardsStale = true;
                },
            });
            if (settings.PuppetMic)
            {
                c.Rows.Add(new Row
                {
                    Kind = RK.Dropdown, Label = "마이크", Options = DeviceOpts("기본 마이크", Voice.Names(), settings.PuppetMicDev),
                    GetS = () => settings.PuppetMicDev ?? "", SetS = v => { settings.PuppetMicDev = v; Main.SaveSettings(); cardsStale = true; },
                });
                c.Rows.Add(new Row { Kind = RK.Number, Id = "pmic", Label = "마이크 감도", Suffix = "%", GetN = () => settings.PuppetMicGain, SetN = v => { settings.PuppetMicGain = Mathf.Clamp(v, 10, 1000); Main.SaveSettings(); } });
            }
            cards.Add(c);
        }
    }
}
