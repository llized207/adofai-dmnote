// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// Ctrl+C / Ctrl+V: 고른 요소(키·칸·스프라이트·캠)를 복사·붙여넣기.
    /// 게임을 끄기 전까지 기억해서 다른 키뷰어(프리셋·탭)에도 붙여넣을 수 있어요.
    /// 쓰는 이미지·소리·글꼴도 같이 옮겨요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        sealed class ClipItem { public int Kind; public string Json; public string KeyMap; public float Z; }

        static readonly List<ClipItem> clip = new List<ClipItem>();
        static readonly List<string> clipImages = new List<string>(), clipSounds = new List<string>(), clipFonts = new List<string>(), clipLocalFonts = new List<string>();
        static readonly List<object> clipVideos = new List<object>(); // 큰 자료라 글로 안 바꾸고 그대로 같이 써요
        static string clipSource;   // 복사한 프리셋·탭 (같은 곳에 붙이면 조금 옮겨요)
        static int clipPasteCount;

        static readonly Regex ImgRx = new Regex(@"dmnote-local-image://([A-Za-z0-9_\-\.]+)");
        static readonly Regex SndRx = new Regex(@"dmnote-local-sound://([A-Za-z0-9_\-\.]+)");

        void CopySelected()
        {
            var items = WithAttached(new List<int>(Selected())); // 키에 붙은 것도 같이
            if (items.Count == 0) return;
            var root = ov.CurrentPreset.Root;
            clip.Clear(); clipImages.Clear(); clipSounds.Clear(); clipFonts.Clear(); clipLocalFonts.Clear(); clipVideos.Clear();
            var keys = J.Arr(J.Obj(root, "keys"), Tab);
            var imgIds = new HashSet<string>(); var sndIds = new HashSet<string>(); var fontNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var enc in items)
            {
                int kind = KindOf(enc), idx = IndexOf(enc);
                var el = ElAt(enc);
                if (el == null) continue;
                string json = Json.Write(el);
                string map = null;
                if (kind == 0 && keys != null && idx < keys.Count) map = Json.Write(keys[idx]);
                clip.Add(new ClipItem { Kind = kind, Json = json, KeyMap = map, Z = J.Num(el, "zIndex", 0) });
                foreach (Match m in ImgRx.Matches(json)) imgIds.Add(m.Groups[1].Value);
                foreach (Match m in SndRx.Matches(json)) sndIds.Add(m.Groups[1].Value);
                CollectFonts(el, fontNames);
            }
            // 쓰는 자원 (프리셋 안 이미지·소리, 사용자 글꼴)
            foreach (var o in J.Arr(root, "embeddedLocalImages") ?? new List<object>())
                if (imgIds.Contains(J.Str(o, "imageId") ?? "")) clipImages.Add(Json.Write(o));
            foreach (var o in J.Arr(root, "embeddedLocalSounds") ?? new List<object>())
                if (sndIds.Contains(J.Str(o, "soundId") ?? "")) clipSounds.Add(Json.Write(o));
            foreach (var o in J.Arr(root, "embeddedLocalVideos") ?? new List<object>())
                foreach (var it in clip)
                    if (it.Json.Contains(Preset.VideoPrefix + J.Str(o, "videoId"))) { clipVideos.Add(o); break; }
            var localIds = new HashSet<string>();
            foreach (var o in J.Arr(J.Obj(root, "fontSettings"), "customFonts") ?? new List<object>())
            {
                if (!fontNames.Contains(J.Str(o, "name") ?? "")) continue;
                clipFonts.Add(Json.Write(o));
                string fid = J.Str(o, "id"); if (fid != null) localIds.Add(fid);
            }
            foreach (var o in J.Arr(root, "embeddedLocalFonts") ?? new List<object>())
                if (localIds.Contains(J.Str(o, "fontId") ?? "")) clipLocalFonts.Add(Json.Write(o));
            clipSource = ov.LoadedPath + "|" + Tab;
            clipPasteCount = 0;
            Toast(Loc.F("{0}개를 복사했어요", clip.Count));
        }

        static void CollectFonts(Dictionary<string, object> el, HashSet<string> into)
        {
            string f = J.Str(el, "fontFamily"); if (!string.IsNullOrEmpty(f)) into.Add(f.Trim().Trim('\'', '"'));
            f = J.Str(el, "activeFontFamily"); if (!string.IsNullOrEmpty(f)) into.Add(f.Trim().Trim('\'', '"'));
            f = J.Str(J.Obj(J.Obj(el, "counter"), "active"), "fontFamily"); if (!string.IsNullOrEmpty(f)) into.Add(f.Trim().Trim('\'', '"'));
            string cf = J.Str(J.Obj(el, "counter"), "fontFamily"); if (!string.IsNullOrEmpty(cf)) into.Add(cf.Trim().Trim('\'', '"'));
        }

        void PasteClipboard()
        {
            if (clip.Count == 0) { Toast("복사한 게 없어요"); return; }
            var root = ov.CurrentPreset.Root;
            int added = 0;

            // 자원: 이 프리셋에 없는 것만 더해요
            added += MergeList(root, "embeddedLocalImages", "imageId", clipImages);
            added += MergeList(root, "embeddedLocalSounds", "soundId", clipSounds);
            added += MergeList(root, "embeddedLocalFonts", "fontId", clipLocalFonts);
            if (clipVideos.Count > 0)
            {
                var vl = J.Arr(root, "embeddedLocalVideos");
                if (vl == null) { vl = new List<object>(); root["embeddedLocalVideos"] = vl; }
                foreach (var o in clipVideos)
                    if (!vl.Exists(x => J.Str(x, "videoId") == J.Str(o, "videoId"))) { vl.Add(o); added++; }
            }
            if (clipFonts.Count > 0)
            {
                var fs = J.Obj(root, "fontSettings");
                if (fs == null) { fs = new Dictionary<string, object>(); root["fontSettings"] = fs; }
                var cf = J.Arr(fs, "customFonts");
                if (cf == null) { cf = new List<object>(); fs["customFonts"] = cf; }
                foreach (var js in clipFonts)
                {
                    var o = Json.Parse(js) as Dictionary<string, object>;
                    if (o == null) continue;
                    bool has = false;
                    foreach (var x in cf) if (string.Equals(J.Str(x, "name"), J.Str(o, "name"), StringComparison.OrdinalIgnoreCase)) { has = true; break; }
                    if (!has) { cf.Add(o); added++; }
                }
            }
            if (added > 0) { ov.RegisterEmbedded(); FontLib.Invalidate(); }

            // 같은 키뷰어·탭이면 조금씩 비켜서 (여러 번 붙이면 계속 옆으로)
            bool same = clipSource == ov.LoadedPath + "|" + Tab;
            float shift = same ? 10 * (++clipPasteCount) : 0;
            float maxZ = 0, minZ = float.MaxValue;
            foreach (var L in Layers()) maxZ = Mathf.Max(maxZ, L.Z);
            foreach (var it in clip) minZ = Mathf.Min(minZ, it.Z);

            // 이미 이 탭에 묶인 키 (같은 키가 두 칸에 묶이지 않게)
            var keysArr = EnsureArr("keys");
            var posArr = EnsureArr("keyPositions");
            while (keysArr.Count < posArr.Count) keysArr.Add("");
            var bound = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in keysArr) foreach (var n in MapNames(k)) bound.Add(n);

            var pasted = new List<int>(); var ids = new Dictionary<string, string>(); var made = new List<Dictionary<string, object>>();
            int cleared = 0;
            foreach (var it in clip)
            {
                var el = Json.Parse(it.Json) as Dictionary<string, object>;
                if (el == null) continue;
                string oldId = J.Str(el, "id"), newId = Guid.NewGuid().ToString();
                if (!string.IsNullOrEmpty(oldId)) ids[oldId] = newId;
                el["id"] = newId; made.Add(el);
                el.Remove("layerLocked");
                el["dx"] = Round(J.Num(el, "dx", 0) + shift);
                el["dy"] = Round(J.Num(el, "dy", 0) + shift);
                el["zIndex"] = (double)(maxZ + 1 + (it.Z - minZ));
                if (it.Kind == 0)
                {
                    object map = it.KeyMap != null ? Json.Parse(it.KeyMap) : "";
                    bool clash = false;
                    foreach (var n in MapNames(map)) if (bound.Contains(n)) { clash = true; break; }
                    if (clash) { map = ""; cleared++; }
                    else foreach (var n in MapNames(map)) bound.Add(n);
                    keysArr.Add(map ?? "");
                    posArr.Add(el);
                    pasted.Add(Enc(0, posArr.Count - 1));
                }
                else
                {
                    string mapName = ArrName(it.Kind) ?? "spritePositions";
                    var list = EnsureArr(mapName);
                    list.Add(el);
                    pasted.Add(Enc(it.Kind, list.Count - 1));
                }
            }
            if (pasted.Count == 0) return;
            foreach (var el in made)
            {
                // 붙은 키도 같이 복사했으면 새 키에, 아니면 이 탭에 있는 키에만
                string at = J.Str(el, "attachKey"), to;
                if (string.IsNullOrEmpty(at)) continue;
                if (ids.TryGetValue(at, out to)) el["attachKey"] = to;
                else if (HostIndex(el) < 0) Detach(el);
            }
            SelectSingle(KindOf(pasted[0]), IndexOf(pasted[0]));
            foreach (var p in pasted) sel.Add(p);
            Changed();
            Toast(Loc.F("{0}개를 붙여넣었어요", pasted.Count) + (cleared > 0 ? Loc.F(" (이미 쓰는 키 {0}개는 매핑을 비웠어요)", cleared) : ""));
        }

        static IEnumerable<string> MapNames(object slot)
        {
            var s = slot as string;
            if (s != null) { if (s.Trim().Length > 0) yield return s.Trim().ToUpperInvariant(); yield break; }
            var multi = J.Arr(slot, "keys");
            if (multi != null) foreach (var m in multi) { var ms = Convert.ToString(m); if (!string.IsNullOrEmpty(ms) && ms.Trim().Length > 0) yield return ms.Trim().ToUpperInvariant(); }
        }

        static int MergeList(Dictionary<string, object> root, string listName, string idKey, List<string> items)
        {
            if (items.Count == 0) return 0;
            var list = J.Arr(root, listName);
            if (list == null) { list = new List<object>(); root[listName] = list; }
            var have = new HashSet<string>();
            foreach (var o in list) { var id = J.Str(o, idKey); if (id != null) have.Add(id); }
            int n = 0;
            foreach (var js in items)
            {
                var o = Json.Parse(js) as Dictionary<string, object>;
                if (o == null || have.Contains(J.Str(o, idKey) ?? "")) continue;
                list.Add(o); n++;
            }
            return n;
        }
    }
}
