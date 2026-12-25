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

            // 매핑은 그대로 가져와요 (같은 키가 여러 칸에 있으면 다 같이 눌리고 노트도 다 나와요)
            var keysArr = EnsureArr("keys");
            var posArr = EnsureArr("keyPositions");
            while (keysArr.Count < posArr.Count) keysArr.Add("");
            // 키가 있는 탭에 다른 키뷰어를 붙이면 노트 시작선은 키뷰어마다 따로 (안 그러면 가장 위에 있는 키뷰어에 다 맞춰져요)
            bool ownLine = !same && posArr.Count > 0;

            var pasted = new List<int>(); var ids = new Dictionary<string, string>(); var made = new List<Dictionary<string, object>>();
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
                    keysArr.Add((it.KeyMap != null ? Json.Parse(it.KeyMap) : null) ?? "");
                    if (ownLine) el["noteAutoYNear"] = true;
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
                // 눌렀을 때 바뀌는 스프라이트: 같이 복사한 키에 반응하게
                foreach (var pose in J.Arr(el, "poses") ?? new List<object>())
                {
                    var trig = J.Arr(pose, "triggers");
                    if (trig != null) for (int i = 0; i < trig.Count; i++) if (trig[i] is string && ids.TryGetValue((string)trig[i], out to)) trig[i] = to;
                }
                if (string.IsNullOrEmpty(at)) continue;
                if (ids.TryGetValue(at, out to)) el["attachKey"] = to;
                else if (HostIndex(el) < 0) Detach(el);
            }
            SelectSingle(KindOf(pasted[0]), IndexOf(pasted[0]));
            foreach (var p in pasted) sel.Add(p);
            Changed();
            Toast(Loc.F("{0}개를 붙여넣었어요", pasted.Count));
        }

        /// <summary>복사해 둔 키 중 매핑이 있는 것의 수.</summary>
        static int ClipMaps() { return clip.FindAll(HasMap).Count; }
        static bool HasMap(ClipItem c) { if (c.Kind == 0 && c.KeyMap != null) foreach (var n in MapNames(Json.Parse(c.KeyMap))) return true; return false; }

        /// <summary>고른 키들에 복사한 키의 매핑만: 자리 순서대로 (윗줄부터, 왼쪽부터) 짝지어요. 하나만 복사했으면 모두에.</summary>
        void PasteMaps()
        {
            var keys = EnsureArr("keys"); var pos = EnsureArr("keyPositions");
            while (keys.Count < pos.Count) keys.Add("");
            var to = new List<KeySpot>(); var from = new List<KeySpot>();
            foreach (int i in Multi ? SelKeyIndices() : selKind == 0 ? new List<int> { selIndex } : new List<int>()) to.Add(new KeySpot(pos[i], i));
            for (int i = 0; i < clip.Count; i++) if (clip[i].Kind == 0) from.Add(new KeySpot(Json.Parse(clip[i].Json), i));
            // 배경으로 쓰는 빈 칸까지 같이 골랐으면 개수가 맞는 쪽으로
            var mapped = from.FindAll(s => HasMap(clip[s.Index]));
            if (mapped.Count == 1 || mapped.Count == to.Count) from = mapped;
            if (from.Count == 0 || to.Count == 0) return;
            if (from.Count != 1 && from.Count != to.Count) { Toast(Loc.F("복사한 키는 {0}개, 고른 키는 {1}개예요. 개수를 맞춰서 골라 주세요", mapped.Count, to.Count)); return; }
            KeySpot.Order(from); KeySpot.Order(to);
            bool other = clipSource != ov.LoadedPath + "|" + Tab;
            for (int i = 0; i < to.Count; i++)
            {
                keys[to[i].Index] = Json.Parse(clip[from[from.Count == 1 ? 0 : i].Index].KeyMap ?? "\"\"");
                var el = pos[to[i].Index] as Dictionary<string, object>;
                if (other && el != null && !el.ContainsKey("noteAutoYNear")) el["noteAutoYNear"] = true; // 다른 키뷰어의 키: 노트 시작선도 따로
            }
            Changed(false);
            Toast(Loc.F("키 {0}개에 매핑을 붙여넣었어요", to.Count));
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
