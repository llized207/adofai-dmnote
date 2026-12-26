// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 설정하기 창 (2): 사운드 설정, 카운터 모션 설정, 스프라이트 이미지·포즈.
    ///   사운드: soundEnabled, soundPath (dmnote-local-sound://id), soundVolume
    ///   모션: counter.animation = { enabled, scale, durationMs, bezier[4] }
    ///   스프라이트: baseImage + referenceNaturalSize, idleTransform, poses[] = { poseId, triggers[키 id], transform, imageOverride, imageOverrideMetrics }
    /// </summary>
    public sealed partial class EditorWindow
    {
        // ── 공통: 이미지 파일 고르기 → 프리셋에 넣고 (참조, 너비, 높이) ──
        void PickImageFile(Action<string, int, int> done)
        {
            if (FilePicker.IsOpen) return;
            FilePicker.OpenFor(Main.PresetDir, Loc.T("이미지") + " (*.png;*.jpg;*.jpeg;*.gif;*.webp)\0*.png;*.jpg;*.jpeg;*.gif;*.webp\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("이미지 선택"), path =>
            {
                byte[] data;
                try { data = File.ReadAllBytes(path); }
                catch (Exception ex) { Toast(Loc.F("이미지를 읽지 못했어요: {0}", ex.Message)); return; }
                var test = LoadTexture(data);
                if (test == null) { Toast("이미지 파일을 해석할 수 없어요 (png·jpg·gif·무손실 webp)"); return; }
                int w = test.width, h = test.height;
                Destroy(test);
                string ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                if (ext == "jpeg") ext = "jpg";
                string reference = ov.AddImage(data, ext);
                if (reference != null) done(reference, w, h);
            });
        }

        /// <summary>png·jpg (Unity) 또는 gif·webp 첫 프레임 → 텍스처. 못 읽으면 null.</summary>
        static Texture2D LoadTexture(byte[] data)
        {
            if (data == null) return null;
            Img anim = null;
            try { anim = AnimCodec.Decode(data); } catch (Exception) { return null; }
            Texture2D t;
            if (anim != null)
            {
                t = new Texture2D(anim.W, anim.H, TextureFormat.RGBA32, false);
                var px = new Color32[anim.W * anim.H];
                for (int y = 0; y < anim.H; y++)
                    for (int x = 0; x < anim.W; x++)
                    {
                        int o = (y * anim.W + x) * 4;
                        px[(anim.H - 1 - y) * anim.W + x] = new Color32(anim.Rgba[o], anim.Rgba[o + 1], anim.Rgba[o + 2], anim.Rgba[o + 3]);
                    }
                t.SetPixels32(px);
                t.Apply(false);
            }
            else
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(t, data, false)) { Destroy(t); return null; }
            }
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        void DrawPreviewBox(Rect pv, string reference, string emptyText)
        {
            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                EnsureChecker();
                GUI.DrawTextureWithTexCoords(pv, checker, new Rect(0, 0, pv.width / (8 * K), pv.height / (8 * K)));
            }
            var tex = PreviewFor(reference);
            if (tex != null && e.type == EventType.Repaint)
            {
                float s = Mathf.Min(pv.width / tex.width, pv.height / tex.height);
                float iw = tex.width * s, ih = tex.height * s;
                GUI.DrawTexture(new Rect(pv.center.x - iw / 2, pv.center.y - ih / 2, iw, ih), tex);
            }
            else if (tex == null)
                Ui.Text(pv, FilePicker.IsOpen ? "고르는 중…" : emptyText, 11, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter);
            if (Ui.Hover(pv)) Ui.Box(pv, new Color(1, 1, 1, 0.06f), 6);
        }

        static string SoundName(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return null;
            string id = reference.StartsWith(Preset.SoundPrefix, StringComparison.Ordinal) ? reference.Substring(Preset.SoundPrefix.Length) : reference;
            int t = id.LastIndexOf('~');
            return t > 0 ? id.Substring(0, t) : id;
        }

        // ── 사운드 ──
        List<string> PresetSounds()
        {
            var l = new List<string>();
            var arr = J.Arr(ov.CurrentPreset.Root, "embeddedLocalSounds");
            if (arr != null) foreach (var o in arr) { var id = J.Str(o, "soundId"); if (id != null) l.Add(Preset.SoundPrefix + id); }
            return l;
        }

        float SoundHeight()
        {
            int n = Mathf.Min(6, PresetSounds().Count);
            float h = 10 + 3 * 32 + 8 + 10;
            if (n > 0) h += 22 + n * 28 + 8 + 10;
            return h;
        }

        void DrawSound(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            float cw = w - 20;
            string cur = J.Str(el, "soundPath");
            Ui.Box(Ui.R(x + 10, y + 10, cw, 3 * 32 + 8), Ui.Card, 9);
            float ry = y + 14;
            DrawRow(new Row { Kind = RK.Toggle, Label = "키 사운드 사용", GetB = () => J.Bool(el, "soundEnabled", false), SetB = v => { el["soundEnabled"] = v; Changed(); } }, x + 10, ry, cw, el);
            ry += 32;
            Ui.Text(Ui.R(x + 20, ry, 70, 32), "선택 파일", 12.5f, Ui.Label);
            string nm = SoundName(cur) ?? "없음";
            Ui.TextFit(Ui.R(x + 84, ry, cw - 84, 32), nm, 12, string.IsNullOrEmpty(cur) ? Ui.Dim : Ui.Value, TextAnchor.MiddleRight, true);
            ry += 32;
            float bw = (cw - 20 - 8) / 3;
            var bImp = Ui.R(x + 20, ry + 5, bw, 22);
            var bPlay = Ui.R(x + 24 + bw, ry + 5, bw, 22);
            var bClr = Ui.R(x + 28 + bw * 2, ry + 5, bw, 22);
            Ui.Box(bImp, Ui.Hover(bImp) ? Ui.Hex("#38383b") : Ui.Hex("#303032"), 6);
            Ui.Box(bPlay, Ui.Hover(bPlay) ? Ui.Hex("#38383b") : Ui.Hex("#303032"), 6);
            Ui.Box(bClr, Ui.Hover(bClr) ? Ui.Hex("#38383b") : Ui.Hex("#303032"), 6);
            Ui.Text(bImp, FilePicker.IsOpen ? "…" : "가져오기", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            Ui.Text(bPlay, "듣기", 11.5f, string.IsNullOrEmpty(cur) ? Ui.Dim : Ui.Value, TextAnchor.MiddleCenter, true);
            Ui.Text(bClr, "지우기", 11.5f, string.IsNullOrEmpty(cur) ? Ui.Dim : Ui.Value, TextAnchor.MiddleCenter, true);
            if (Ui.Click(bImp)) ImportSound();
            if (Ui.Click(bPlay) && !string.IsNullOrEmpty(cur) && SoundPlayer.Instance != null)
            {
                if (SoundPlayer.Instance.Clip(ov.CurrentPreset, cur) == null) Toast("불러오는 중이거나 읽을 수 없는 소리예요");
                SoundPlayer.Instance.Play(ov.CurrentPreset, cur, J.Num(el, "soundVolume", 100) / 100f);
            }
            if (Ui.Click(bClr) && !string.IsNullOrEmpty(cur)) { el.Remove("soundPath"); Changed(); }

            var list = PresetSounds();
            if (list.Count == 0) return;
            float ly = y + 10 + 3 * 32 + 8 + 10;
            Ui.Text(Ui.R(x + 12, ly, cw, 20), "프리셋 안 소리", 11, Ui.Dim);
            ly += 22;
            int n = Mathf.Min(6, list.Count);
            Ui.Box(Ui.R(x + 10, ly, cw, n * 28 + 8), Ui.Card, 9);
            ly += 4;
            // 최근 것부터 보여줘요
            for (int i = 0; i < n; i++)
            {
                string r = list[list.Count - 1 - i];
                var rr = Ui.R(x + 14, ly, cw - 8, 28);
                bool on = r == cur;
                if (on) Ui.Box(rr, Ui.Hex("#2e2e31"), 6); else if (Ui.Hover(rr)) Ui.Box(rr, Ui.Hex("#28282b"), 6);
                Ui.TextFit(Ui.R(x + 22, ly, cw - 24, 28), SoundName(r), 12, on ? Ui.Value : Ui.Label);
                if (Ui.Click(rr))
                {
                    el["soundPath"] = r;
                    if (!J.Bool(el, "soundEnabled", false)) el["soundEnabled"] = true;
                    Changed();
                    if (SoundPlayer.Instance != null) SoundPlayer.Instance.Play(ov.CurrentPreset, r, J.Num(el, "soundVolume", 100) / 100f);
                }
                ly += 28;
            }
        }

        void ImportSound()
        {
            if (FilePicker.IsOpen) return;
            int kind = selKind, index = selIndex;
            FilePicker.OpenFor(Main.PresetDir, Loc.T("소리") + " (*.wav;*.mp3;*.ogg)\0*.wav;*.mp3;*.ogg\0" + Loc.T("모든 파일") + " (*.*)\0*.*\0\0", Loc.T("키 소리 선택"), path =>
            {
                byte[] data;
                try { data = File.ReadAllBytes(path); }
                catch (Exception ex) { Toast(Loc.F("소리를 읽지 못했어요: {0}", ex.Message)); return; }
                if (data.Length > 8 * 1024 * 1024) { Toast("소리 파일이 너무 커요 (8MB까지)"); return; }
                string ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                string reference = ov.AddSound(data, ext, Path.GetFileNameWithoutExtension(path));
                if (reference == null || selKind != kind || selIndex != index || El() == null) return;
                var t = El();
                t["soundPath"] = reference;
                t["soundEnabled"] = true;
                Changed();
                if (SoundPlayer.Instance != null) SoundPlayer.Instance.Play(ov.CurrentPreset, reference, J.Num(t, "soundVolume", 100) / 100f);
            });
        }

        // ── 카운터 모션 ──
        static readonly List<KeyValuePair<string, string>> Easings = Opts(
            "기본", "0.25,0.46,0.45,0.94", "부드럽게", "0.25,0.1,0.25,1", "일정하게", "0,0,1,1",
            "천천히 시작", "0.42,0,1,1", "천천히 끝", "0,0,0.58,1", "튕기듯", "0.34,1.56,0.64,1");

        void DrawMotion(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            float cw = w - 20;
            Func<Dictionary<string, object>> an = () => Sub(Sub(el, "counter"), "animation");
            var anRead = J.Obj(J.Obj(el, "counter"), "animation");
            Ui.Box(Ui.R(x + 10, y + 10, cw, 2 * RowNum + 2 * RowPlain + 8), Ui.Card, 9);
            var rows = new[]
            {
                new Row { Kind = RK.Toggle, Label = "카운터 모션", GetB = () => J.Bool(anRead, "enabled", false), SetB = v => { an()["enabled"] = v; Changed(); } },
                new Row { Kind = RK.Number, Id = "anscale", Label = "커지는 크기", Suffix = "%", GetN = () => J.Num(anRead, "scale", 1.1f) * 100, SetN = v => { an()["scale"] = Math.Round(Mathf.Clamp(v, 50, 300) / 100f, 3); Changed(); } },
                new Row { Kind = RK.Number, Id = "anms", Label = "시간", Suffix = "ms", GetN = () => J.Num(anRead, "durationMs", 300), SetN = v => { an()["durationMs"] = Round(Mathf.Clamp(v, 1, 5000)); Changed(); } },
                new Row
                {
                    Kind = RK.Dropdown, Label = "움직임", Options = Easings,
                    GetS = () =>
                    {
                        var bz = J.Arr(anRead, "bezier");
                        if (bz == null || bz.Count != 4) return "0.25,0.46,0.45,0.94";
                        var parts = new string[4];
                        for (int i = 0; i < 4; i++) parts[i] = Fmt2(bz[i]);
                        return string.Join(",", parts);
                    },
                    SetS = v =>
                    {
                        var list = new List<object>();
                        foreach (var p in v.Split(',')) list.Add(double.Parse(p, CultureInfo.InvariantCulture));
                        an()["bezier"] = list;
                        Changed();
                    },
                },
            };
            float ry = y + 14;
            foreach (var r in rows) { DrawRow(r, x + 10, ry, cw, el); ry += RowH(r); }
        }

        static string Fmt2(object o)
        {
            double d = Convert.ToDouble(o, CultureInfo.InvariantCulture);
            return d.ToString("0.##", CultureInfo.InvariantCulture);
        }

        // ── 스프라이트 이미지·포즈 ──
        int spritePose = -1; // -1 = 기본 상태

        List<object> Poses(Dictionary<string, object> el, bool make)
        {
            var p = J.Arr(el, "poses");
            if (p == null && make) { p = new List<object>(); el["poses"] = p; }
            return p;
        }

        float SpriteHeight()
        {
            var el = El();
            float h = 10 + 70 + 8 + 28 + 8 + 2 * PairH + 4;
            var poses = el != null ? Poses(el, false) : null;
            if (spritePose >= 0 && poses != null && spritePose < poses.Count) h += 3 * 32 + 8 + 10 + 28;
            return h + 6;
        }

        string KeyNameById(string id)
        {
            var root = ov.CurrentPreset.Root;
            var pos = J.Arr(J.Obj(root, "keyPositions"), Tab);
            var keys = J.Arr(J.Obj(root, "keys"), Tab);
            if (pos == null) return "?";
            for (int i = 0; i < pos.Count; i++)
                if (J.Str(pos[i], "id") == id)
                {
                    object slot = keys != null && i < keys.Count ? keys[i] : null;
                    var s = slot as string;
                    if (s != null) return s.Trim().Length > 0 ? KeyLabels.Display(s.Trim().ToUpperInvariant()) : "빈 키";
                    var m = J.Arr(slot, "keys");
                    return m != null && m.Count > 0 ? KeyLabels.Display(Convert.ToString(m[0]).ToUpperInvariant()) : "빈 키";
                }
            return "(다른 탭)";
        }

        /// <summary>누른 키 이름 → 지금 탭에서 그 키가 묶인 칸의 id (없으면 만들어요).</summary>
        string KeyIdForLabel(string label)
        {
            var root = ov.CurrentPreset.Root;
            var pos = J.Arr(J.Obj(root, "keyPositions"), Tab);
            var keys = J.Arr(J.Obj(root, "keys"), Tab);
            if (pos == null || keys == null) return null;
            string want = label.ToUpperInvariant();
            for (int i = 0; i < Math.Min(pos.Count, keys.Count); i++)
            {
                bool hit = false;
                var s = keys[i] as string;
                if (s != null) hit = s.Trim().ToUpperInvariant() == want;
                else { var m = J.Arr(keys[i], "keys"); if (m != null) foreach (var o in m) if (Convert.ToString(o).Trim().ToUpperInvariant() == want) hit = true; }
                if (!hit) continue;
                var d = pos[i] as Dictionary<string, object>;
                if (d == null) return null;
                string id = J.Str(d, "id");
                if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString(); d["id"] = id; }
                return id;
            }
            return null;
        }

        void TfRow(Dictionary<string, object> el, Func<Dictionary<string, object>> tf, float x, float ry, float cw, string idp)
        {
            var read = tf();
            float half = (cw - 6) / 2;
            PillValue(Ui.R(x, ry, half, 26), "X", null, idp + "x", "move", J.Num(read, "x", 0), "", v => { tf()["x"] = Round(Mathf.Clamp(v, -2000, 2000)); FillTf(tf()); Changed(); });
            PillValue(Ui.R(x + half + 6, ry, half, 26), "Y", null, idp + "y", "move", Up(J.Num(read, "y", 0)), "", v => { tf()["y"] = Round(Mathf.Clamp(Up(v), -2000, 2000)); FillTf(tf()); Changed(); });
            ry += PairH;
            PillValue(Ui.R(x, ry, half, 26), null, "angle", idp + "r", "turn", J.Num(read, "rotation", 0), "°", v => { tf()["rotation"] = Round(Mathf.Clamp(v, -360, 360)); FillTf(tf()); Changed(); });
            PillValue(Ui.R(x + half + 6, ry, half, 26), null, "scale", idp + "s", "zoom", J.Num(read, "scale", 1) * 100, "%", v => { tf()["scale"] = Math.Round(Mathf.Clamp(v / 100f, 0.1f, 10f), 3); FillTf(tf()); Changed(); });
        }

        static void FillTf(Dictionary<string, object> t)
        {
            if (!t.ContainsKey("x")) t["x"] = 0.0;
            if (!t.ContainsKey("y")) t["y"] = 0.0;
            if (!t.ContainsKey("rotation")) t["rotation"] = 0.0;
            if (!t.ContainsKey("scale")) t["scale"] = 1.0;
        }

        void DrawSprite(Event e, Dictionary<string, object> el, float x, float y, float w)
        {
            float cw = w - 20;
            var poses = Poses(el, false);
            if (poses == null || spritePose >= poses.Count) spritePose = -1;
            var pose = spritePose >= 0 ? poses[spritePose] as Dictionary<string, object> : null;

            // 이미지: 기본 상태면 기본 이미지, 포즈면 그 포즈 이미지 (없으면 기본 이미지)
            string imgKey = pose == null ? "baseImage" : "imageOverride";
            var target = pose ?? el;
            var pv = Ui.R(x + 10, y + 10, cw, 70);
            string shownRef = J.Str(target, imgKey);
            DrawPreviewBox(pv, string.IsNullOrEmpty(shownRef) && pose != null ? J.Str(el, "baseImage") : shownRef,
                pose == null ? "눌러서 기본 이미지 고르기" : "눌러서 이 포즈 이미지 고르기");
            if (pose != null && string.IsNullOrEmpty(shownRef)) Ui.Text(Ui.R(x + 14, y + 12, cw, 16), "기본 이미지 사용 중", 10, Ui.Dim);
            var clr = Ui.R(x + 10 + cw - 24, y + 14, 20, 20);
            if (!string.IsNullOrEmpty(shownRef))
            {
                Ui.Box(clr, new Color(0, 0, 0, 0.6f), 10);
                Ui.IconAt(Ui.R(x + 10 + cw - 20, y + 18, 12, 12), "close", Color.white);
                if (Ui.Click(clr))
                {
                    target.Remove(imgKey);
                    target.Remove(pose == null ? "referenceNaturalSize" : "imageOverrideMetrics");
                    Changed();
                }
            }
            var pe = Ui.R(x + 10 + cw - 74, y + 58, 70, 18);
            Ui.Box(pe, Ui.Hover(pe) ? Ui.Accent : new Color(0, 0, 0, 0.65f), 5);
            Ui.Text(pe, "그리기·자르기", 10, Color.white, TextAnchor.MiddleCenter, true);
            if (Ui.Click(pe)) { CommitEditIfAny(); OpenPaint(el, spritePose); return; }
            if (Ui.Click(pv))
            {
                int kind = selKind, index = selIndex, pi = spritePose;
                PickImageFile((reference, iw, ih) =>
                {
                    if (selKind != kind || selIndex != index || El() == null) return;
                    var cur = El();
                    var t = pi < 0 ? cur : (Poses(cur, false) != null && pi < Poses(cur, false).Count ? Poses(cur, false)[pi] as Dictionary<string, object> : null);
                    if (t == null) return;
                    var metrics = new Dictionary<string, object> { { "source", reference }, { "width", (double)iw }, { "height", (double)ih } };
                    if (pi < 0)
                    {
                        t["baseImage"] = reference;
                        t["referenceNaturalSize"] = metrics;
                        // 처음 넣는 스프라이트: 상자를 그림 비율에 맞춰요
                        float bw = J.Num(t, "width", 0);
                        if (bw > 0 && iw > 0) t["height"] = Round(bw * ih / (float)iw);
                    }
                    else { t["imageOverride"] = reference; t["imageOverrideMetrics"] = metrics; }
                    Changed();
                });
            }

            // 포즈 고르기: [기본] [1] [2] … [+]
            float ry = y + 10 + 70 + 8;
            int count = poses != null ? poses.Count : 0;
            float chipX = x + 10;
            for (int i = -1; i <= count; i++)
            {
                string label = i < 0 ? "기본" : i == count ? "+" : (i + 1).ToString();
                float cwid = i < 0 ? 40 : 26;
                if (chipX + cwid > x + 10 + cw) break;
                var cr = Ui.R(chipX, ry, cwid, 26);
                bool on = i == spritePose;
                Ui.Box(cr, on ? Ui.TabSel : (Ui.Hover(cr) ? Ui.PillHover : Ui.Pill), 6, on ? Ui.TabSelBorder : (Color?)null, on ? 1 : 0);
                Ui.Text(cr, label, 11.5f, on ? Ui.Value : Ui.Dim, TextAnchor.MiddleCenter, on);
                if (Ui.Click(cr))
                {
                    CommitEditIfAny();
                    if (i == count)
                    {
                        var list = Poses(el, true);
                        list.Add(new Dictionary<string, object>
                        {
                            { "poseId", Guid.NewGuid().ToString() }, { "triggers", new List<object>() },
                            { "transform", new Dictionary<string, object> { { "x", 0.0 }, { "y", 0.0 }, { "rotation", 0.0 }, { "scale", 1.0 } } },
                        });
                        spritePose = list.Count - 1;
                        Changed();
                        Toast("포즈를 추가했어요. 트리거 키를 정해 주세요");
                    }
                    else spritePose = i;
                    return;
                }
                chipX += cwid + 4;
            }
            ry += 28 + 8;

            // 위치·회전·크기 (기본: idleTransform, 포즈: transform)
            string tk = pose == null ? "idleTransform" : "transform";
            TfRow(el, () => Sub(target, tk), x + 10, ry, cw, pose == null ? "spi" : "sp" + spritePose);
            ry += 2 * PairH + 4;

            if (pose == null) return;
            // 트리거 키
            Ui.Box(Ui.R(x + 10, ry, cw, 3 * 32 + 8), Ui.Card, 9);
            var trig = J.Arr(pose, "triggers") ?? new List<object>();
            var names = new List<string>();
            foreach (var t in trig) names.Add(KeyNameById(Convert.ToString(t)));
            Ui.Text(Ui.R(x + 20, ry + 4, 60, 32), "트리거", 12.5f, Ui.Label);
            Ui.TextFit(Ui.R(x + 70, ry + 4, cw - 70, 32), names.Count > 0 ? string.Join(" + ", names.ToArray()) : "없음", 12, names.Count > 0 ? Ui.Value : Ui.Dim, TextAnchor.MiddleRight, true);
            float by = ry + 4 + 32;
            float bw2 = (cw - 20 - 4) / 2;
            var bAdd = Ui.R(x + 20, by + 5, bw2, 22);
            var bClr = Ui.R(x + 24 + bw2, by + 5, bw2, 22);
            bool waiting = capturing && captureCb != null;
            Ui.Box(bAdd, waiting ? Ui.Hex("#3a2f5c") : (Ui.Hover(bAdd) ? Ui.Hex("#38383b") : Ui.Hex("#303032")), 6, waiting ? Ui.Accent : (Color?)null, waiting ? 1 : 0);
            Ui.Box(bClr, Ui.Hover(bClr) ? Ui.Hex("#38383b") : Ui.Hex("#303032"), 6);
            Ui.Text(bAdd, waiting ? "키 누르기…" : "키 추가", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            Ui.Text(bClr, "비우기", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            int pIdx = spritePose;
            if (Ui.Click(bAdd))
            {
                if (waiting) CancelCapture();
                else
                {
                    StartCapture();
                    captureCb = label =>
                    {
                        string id = KeyIdForLabel(label);
                        if (id == null) { Toast(Loc.F("이 탭에 {0} 키 칸이 없어요", KeyLabels.Display(label))); return; }
                        var cur = El();
                        var ps = cur != null ? Poses(cur, false) : null;
                        if (ps == null || pIdx >= ps.Count) return;
                        var pd = ps[pIdx] as Dictionary<string, object>;
                        var tl = J.Arr(pd, "triggers");
                        if (tl == null) { tl = new List<object>(); pd["triggers"] = tl; }
                        if (!tl.Contains(id)) tl.Add(id);
                        Changed();
                    };
                }
            }
            if (Ui.Click(bClr)) { pose["triggers"] = new List<object>(); Changed(); }
            var bDel = Ui.R(x + 20, by + 32 + 5, cw - 20, 22);
            Ui.Box(bDel, Ui.Hover(bDel) ? Ui.Hex("#4a2326") : Ui.Hex("#3a1f22"), 6);
            Ui.Text(bDel, "이 포즈 삭제", 11.5f, Ui.Value, TextAnchor.MiddleCenter, true);
            if (Ui.Click(bDel)) { poses.RemoveAt(spritePose); spritePose = -1; Changed(); }
        }
    }
}
