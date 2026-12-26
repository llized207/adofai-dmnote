// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DMNoteKeyViewer.Core
{
    public sealed class TabInfo
    {
        public string Id;
        public string Name;
    }

    public sealed class NoteSettings
    {
        public float Speed = 400f;
        public float TrackHeight = 300f;
        public float FadeTopPx = 50f;
        public float FadeBottomPx = 0f;
        public bool Reverse;                    // reverse: 노트 위치를 트랙 안에서 뒤집어요 (먼 쪽에서 나와 키 쪽으로)
        public float ReverseFadeTopPx = 0f, ReverseFadeBottomPx = 50f;
        /// <summary>지금 쓰는 위·아래 페이드 (거꾸로면 거꾸로용 값).</summary>
        public float EffFadeTop { get { return Reverse ? ReverseFadeTopPx : FadeTopPx; } }
        public float EffFadeBottom { get { return Reverse ? ReverseFadeBottomPx : FadeBottomPx; } }
        // 고급 (DM Note noteSettings와 같은 이름)
        public bool DelayedNote;               // delayedNoteEnabled: 단노트 길이 일관성 유지
        public float ShortNoteThresholdMs = 50; // shortNoteThresholdMs: 단노트 구분 시간
        public float ShortNoteMinLengthPx = 30; // shortNoteMinLengthPx: 단노트 최소 길이
        public float KeyDisplayDelayMs;        // keyDisplayDelayMs: 키 표시 지연

        /// <summary>전역 설정 위에 탭별 설정(tabNoteOverrides)을 덮어요 (DM Note mergeNoteSettings).</summary>
        public static NoteSettings ParseMerged(object global, object tabOverride)
        {
            var g = global as Dictionary<string, object>;
            var t = tabOverride as Dictionary<string, object>;
            if (t == null || t.Count == 0) return Parse(global);
            var m = g != null ? new Dictionary<string, object>(g) : new Dictionary<string, object>();
            foreach (var kv in t) if (kv.Value != null) m[kv.Key] = kv.Value;
            return Parse(m);
        }

        public static NoteSettings Parse(object o)
        {
            var n = new NoteSettings();
            if (o == null) return n;
            n.Speed = Clamp(J.Num(o, "speed", 400f), 70f, 9999f);
            n.TrackHeight = Clamp(J.Num(o, "trackHeight", 300f), 20f, 2000f);
            n.FadeTopPx = Clamp(J.Num(o, "fadeTopPx", 50f), 0f, 500f);
            n.FadeBottomPx = Clamp(J.Num(o, "fadeBottomPx", 0f), 0f, 500f);
            n.Reverse = J.Bool(o, "reverse", false);
            n.ReverseFadeTopPx = Clamp(J.Num(o, "reverseFadeTopPx", 0f), 0f, 500f);
            n.ReverseFadeBottomPx = Clamp(J.Num(o, "reverseFadeBottomPx", 50f), 0f, 500f);
            n.DelayedNote = J.Bool(o, "delayedNoteEnabled", false);
            n.ShortNoteThresholdMs = Clamp(J.Num(o, "shortNoteThresholdMs", 50f), 0f, 2000f);
            n.ShortNoteMinLengthPx = Clamp(J.Num(o, "shortNoteMinLengthPx", 30f), 1f, 9999f);
            n.KeyDisplayDelayMs = Clamp(J.Num(o, "keyDisplayDelayMs", 0f), 0f, 30000f);
            return n;
        }

        /// <summary>키에 따로 둔 노트 설정 (이 모드 전용): 키에 적는 이름 → noteSettings 이름. noteOwn이 켜진 키만 써요.</summary>
        public static readonly Dictionary<string, string> KeyNames = new Dictionary<string, string>
        {
            { "noteSpeed", "speed" }, { "noteTrackHeight", "trackHeight" }, { "noteReverse", "reverse" },
            { "noteFadeTop", "fadeTopPx" }, { "noteFadeBottom", "fadeBottomPx" }, { "noteReverseFadeTop", "reverseFadeTopPx" }, { "noteReverseFadeBottom", "reverseFadeBottomPx" },
            { "noteDelayed", "delayedNoteEnabled" }, { "noteShortThreshold", "shortNoteThresholdMs" }, { "noteShortMin", "shortNoteMinLengthPx" }, { "noteKeyDelay", "keyDisplayDelayMs" },
        };

        public NoteSettings WithSpeed(float speed) { var n = (NoteSettings)MemberwiseClone(); n.Speed = speed; return n; }

        /// <summary>이 키가 노트 설정을 따로 쓰는지.</summary>
        public static bool Own(object raw) { return J.Bool(raw, "noteOwn", false); }

        /// <summary>이 키의 노트 설정: 따로 정한 값만 덮고, 안 정한 값은 탭 설정을 따라가요.</summary>
        public NoteSettings ForKey(object raw)
        {
            if (!Own(raw)) return this;
            var o = new Dictionary<string, object>
            {
                { "speed", (double)Speed }, { "trackHeight", (double)TrackHeight }, { "reverse", Reverse },
                { "fadeTopPx", (double)FadeTopPx }, { "fadeBottomPx", (double)FadeBottomPx }, { "reverseFadeTopPx", (double)ReverseFadeTopPx }, { "reverseFadeBottomPx", (double)ReverseFadeBottomPx },
                { "delayedNoteEnabled", DelayedNote }, { "shortNoteThresholdMs", (double)ShortNoteThresholdMs }, { "shortNoteMinLengthPx", (double)ShortNoteMinLengthPx }, { "keyDisplayDelayMs", (double)KeyDisplayDelayMs },
            };
            foreach (var kv in KeyNames) { var v = J.Raw(raw, kv.Key); if (v != null) o[kv.Value] = v; }
            return Parse(o);
        }

        /// <summary>DM Note noteLengthPolicy: 단노트 최소 길이(ms).</summary>
        public static double MinLengthMs(float minPx, float trackHeight, float speed)
        {
            float px = Math.Min(minPx, trackHeight);
            return px <= 0 || speed <= 0 ? 0 : px * 1000.0 / speed;
        }

        /// <summary>노트가 나타나기까지의 지연 (ms).</summary>
        public static double DisplayDelayMs(double minLengthMs, double thresholdMs) { return thresholdMs > minLengthMs ? (thresholdMs - minLengthMs) / 2 : 0; }

        /// <summary>누른 시간(ms) → 그릴 노트 길이(ms). 짧으면 최소 길이, 길면 그대로, 사이는 부드럽게.</summary>
        public static double NoteLengthMs(double holdMs, double minLengthMs, double thresholdMs)
        {
            double d = DisplayDelayMs(minLengthMs, thresholdMs);
            double constantEnd = minLengthMs + d, ramp = thresholdMs - constantEnd;
            if (thresholdMs <= minLengthMs) return Math.Max(minLengthMs, holdMs);
            if (holdMs <= constantEnd) return minLengthMs;
            if (holdMs >= thresholdMs) return holdMs;
            double p = (holdMs - constantEnd) / ramp;
            double sm = 3 * p * p - 2 * p * p * p;
            return holdMs - d + d * sm;
        }

        /// <summary>'자동 계산' 추천 키 표시 지연 (ms).</summary>
        public double RecommendedKeyDelayMs()
        {
            double travel = TrackHeight / Speed * 1000.0;
            double minMs = MinLengthMs(ShortNoteMinLengthPx, TrackHeight, Speed);
            return Math.Round(DelayedNote ? travel + DisplayDelayMs(minMs, ShortNoteThresholdMs) : travel);
        }

        private static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }
    }

    public sealed class EmbeddedResource
    {
        public string Id;
        public string Extension;
        byte[] data;
        string b64;
        readonly object gate = new object();

        /// <summary>파일 바이트. 프리셋에서 읽은 것은 처음 쓸 때 base64를 풀어요 (안 쓰는 이미지는 안 풀어서 빠르게).</summary>
        public byte[] Data
        {
            get
            {
                if (data != null) return data;
                lock (gate)
                {
                    if (data == null && b64 != null)
                    {
                        try { data = Convert.FromBase64String(b64); } catch (FormatException) { data = new byte[0]; }
                        b64 = null;
                    }
                    return data;
                }
            }
            set { data = value; }
        }

        string sig;
        /// <summary>내용 지문 (길이 + 64비트 해시). id가 달라도 내용이 같으면 같아요.</summary>
        public string Signature
        {
            get
            {
                if (sig != null) return sig;
                var d = Data ?? new byte[0];
                ulong h = 14695981039346656037UL, g = 1099511628211UL;
                int i = 0;
                for (; i + 8 <= d.Length; i += 8) { h = (h ^ BitConverter.ToUInt64(d, i)) * g; h ^= h >> 29; }
                for (; i < d.Length; i++) h = (h ^ d[i]) * g;
                h ^= h >> 32;
                return sig = d.Length.ToString("x") + "-" + h.ToString("x16");
            }
        }

        public static EmbeddedResource Lazy(string id, string ext, string base64)
        {
            return new EmbeddedResource { Id = id, Extension = ext, b64 = base64 };
        }
    }

    /// <summary>키 칸 하나 (keys[tab][i] + keyPositions[tab][i]).</summary>
    public sealed class KeyElement
    {
        public int Index;
        public string Id;
        /// <summary>이 칸에 묶인 키 이름들 (대문자). 비어 있으면 패널용 키.</summary>
        public readonly List<string> Names = new List<string>();
        public float X, Y, W, H, Rotation;
        public float Z;
        public bool Hidden;
        /// <summary>keyPositions 원본 객체.</summary>
        public Dictionary<string, object> Raw;

        public bool HasName { get { return Names.Count > 0; } }
        /// <summary>동시 입력 (match: "all"): 묶인 키를 모두 눌러야 눌림.</summary>
        public bool MatchAll;

        /// <summary>노트를 가지는 키인지 (이름이 있고 noteEffectEnabled가 false가 아님).</summary>
        public bool HasNotes { get { return HasName && J.Bool(Raw, "noteEffectEnabled", true); } }
    }

    /// <summary>스프라이트·통계 요소는 2단계에서 그려요. 지금은 좌표 정리에만 써요.</summary>
    public sealed class BoxElement
    {
        public float X, Y, W, H, Rotation, Z;
        public Dictionary<string, object> Raw;
    }

    public sealed class TabLayout
    {
        public string TabId;
        public readonly List<KeyElement> Keys = new List<KeyElement>();
        public readonly List<BoxElement> Sprites = new List<BoxElement>();
        public readonly List<BoxElement> Stats = new List<BoxElement>();
        /// <summary>좌표 정리 뒤 요소들이 차지하는 크기 (원래 px).</summary>
        public float Width, Height;
        /// <summary>좌표 정리에서 뺀 값 (원래 좌표 − 이 값 = 정리된 좌표).</summary>
        public float OffsetX, OffsetY;
    }

    public sealed class Preset
    {
        public Dictionary<string, object> Root;
        public string SelectedKeyType;
        public readonly List<TabInfo> Tabs = new List<TabInfo>();
        public RGBA? Background;
        public NoteSettings Notes = new NoteSettings();

        /// <summary>이 탭의 노트 설정 (탭별 설정이 있으면 덮은 것).</summary>
        public NoteSettings NotesFor(string tabId)
        {
            var ov = J.Obj(J.Obj(Root, "tabNoteOverrides"), tabId ?? "");
            if (ov == null || ov.Count == 0) return Notes;
            return NoteSettings.ParseMerged(J.Raw(Root, "noteSettings"), ov);
        }
        public readonly Dictionary<string, EmbeddedResource> Images = new Dictionary<string, EmbeddedResource>();
        public readonly Dictionary<string, EmbeddedResource> Sounds = new Dictionary<string, EmbeddedResource>();

        public const string ImagePrefix = "dmnote-local-image://";
        public const string SoundPrefix = "dmnote-local-sound://";
        /// <summary>프리셋 안 영상 (이 모드 전용: embeddedLocalVideos). 메모리를 아끼려고 dataBase64 자리에 글 대신 byte[]를 들고 있어요 (저장할 때 base64로).</summary>
        public const string VideoPrefix = "dmnote-local-video://";
        public readonly Dictionary<string, EmbeddedResource> Videos = new Dictionary<string, EmbeddedResource>();

        public static Preset Load(string json)
        {
            return FromRoot(Json.Parse(json) as Dictionary<string, object>);
        }

        /// <summary>편집: 프리셋 안 이미지·소리 목록을 다시 읽어요 (새로 들어온 것만 더해요).</summary>
        public void RefreshEmbedded()
        {
            ReadEmbedded(J.Arr(Root, "embeddedLocalImages"), "imageId", Images, true);
            ReadEmbedded(J.Arr(Root, "embeddedLocalSounds"), "soundId", Sounds, true);
            ReadVideos();
        }

        static readonly HashSet<string> OverlayInfo = new HashSet<string> { "xacc", "acc", "progress", "tileBpm", "nowBpm", "combo", "range", "musicTime", "mapTime", "pitch", "fps", "mapKps", "maxXacc", "song", "title", "artist", "attempt", "attempts", "best",
            "jFailOverload", "jTooEarly", "jVeryEarly", "jEarlyPerfect", "jPerfect", "jLatePerfect", "jVeryLate", "jTooLate", "jFailMiss" };

        /// <summary>불러올 때 뺀 오버레이 칸들이 있던 자리 (탭 → 왼쪽, 위, 오른쪽, 아래). 없으면 null. 키뷰어 위치를 그대로 두는 데 써요.</summary>
        public Dictionary<string, float[]> Dropped;

        /// <summary>3.53~3.55에만 있던 오버레이 칸(statPositions의 info)을 빼요. 두면 KPS 칸 여러 개로 보여요. 파일은 저장할 때 바뀌어요.</summary>
        static Dictionary<string, float[]> DropOverlay(Dictionary<string, object> root)
        {
            var map = J.Obj(root, "statPositions"); Dictionary<string, float[]> res = null; if (map == null) return null;
            foreach (var kv in map)
            {
                var list = kv.Value as List<object>; if (list == null) continue;
                var gone = new HashSet<string>();
                list.RemoveAll(o =>
                {
                    string info = J.Str(o, "info"); if (info == null || !OverlayInfo.Contains(info)) return false;
                    string g = J.Str(o, "groupId"); if (!string.IsNullOrEmpty(g)) gone.Add(g);
                    if (!J.Bool(o, "hidden", false))
                    {
                        float x = J.Num(o, "dx", 0), y = J.Num(o, "dy", 0), w = J.Num(o, "width", 60), h = J.Num(o, "height", 60); float[] b;
                        if (res == null) res = new Dictionary<string, float[]>();
                        if (!res.TryGetValue(kv.Key, out b)) res[kv.Key] = b = new[] { x, y, x + w, y + h };
                        b[0] = Math.Min(b[0], x); b[1] = Math.Min(b[1], y); b[2] = Math.Max(b[2], x + w); b[3] = Math.Max(b[3], y + h);
                    }
                    return true;
                });
                var defs = J.Arr(J.Obj(root, "layerGroups"), kv.Key); if (gone.Count == 0 || defs == null) continue;
                // 그 칸들만 있던 그룹도 (다른 요소가 남아 있으면 그대로)
                foreach (var part in root) if (part.Key.EndsWith("Positions", StringComparison.Ordinal)) { var l = J.Arr(part.Value, kv.Key); if (l != null) foreach (var o in l) gone.Remove(J.Str(o, "groupId") ?? ""); }
                defs.RemoveAll(d => gone.Contains(J.Str(d, "id") ?? ""));
            }
            return res;
        }

        public static Preset FromRoot(Dictionary<string, object> root)
        {
            if (root == null) throw new FormatException(Loc.T("프리셋 파일의 맨 위가 JSON 객체가 아니에요"));
            try { CursorTree.Import(root); } catch (Exception) { } // DM Note 트리의 커서 트래커 → cursorPositions
            var dropped = DropOverlay(root);
            PackEmbedded(root);
            var p = new Preset { Root = root, Dropped = dropped };
            p.SelectedKeyType = J.Str(root, "selectedKeyType");

            string bg = J.Str(root, "backgroundColor");
            RGBA bgc;
            if (bg != null && Css.TryParseColor(bg, out bgc) && bgc.A > 0) p.Background = bgc;

            p.Notes = NoteSettings.Parse(J.Raw(root, "noteSettings"));

            ReadEmbedded(J.Arr(root, "embeddedLocalImages"), "imageId", p.Images);
            ReadEmbedded(J.Arr(root, "embeddedLocalSounds"), "soundId", p.Sounds);
            p.ReadVideos();

            p.RefreshTabs();
            return p;
        }


        /// <summary>탭 목록: keys 와 keyPositions 가 모두 배열이고 보이는 키가 하나 이상인 탭. 편집 뒤 다시 불러요.</summary>
        /// <summary>편집 뒤: 배경색 다시 읽기.</summary>
        public void RefreshBackground()
        {
            RGBA c;
            string bg = J.Str(Root, "backgroundColor");
            Background = bg != null && Css.TryParseColor(bg, out c) && c.A > 0 ? (RGBA?)c : null;
        }

        public void RefreshTabs()
        {
            var root = Root;
            var p = this;
            p.Tabs.Clear();
            var names = new Dictionary<string, string>();
            var custom = J.Arr(root, "customTabs");
            if (custom != null)
                foreach (var t in custom)
                {
                    string id = J.Str(t, "id"), name = J.Str(t, "name");
                    if (id != null && !string.IsNullOrEmpty(name)) names[id] = name;
                }

            var keys = J.Obj(root, "keys");
            var pos = J.Obj(root, "keyPositions");
            if (keys != null && pos != null)
            {
                foreach (var kv in keys)
                {
                    var kl = kv.Value as List<object>;
                    var pl = J.Arr(pos, kv.Key);
                    if (kl == null || pl == null) continue;
                    bool anyVisible = false;
                    for (int i = 0; i < Math.Min(kl.Count, pl.Count); i++)
                        if (!J.Bool(pl[i], "hidden", false)) { anyVisible = true; break; }
                    // 키 없이 이미지·텍스트·칸만 있는 탭도 키뷰어예요
                    if (!anyVisible)
                        foreach (var m in OtherMaps)
                        {
                            var l = J.Arr(J.Obj(root, m), kv.Key);
                            if (l != null) foreach (var o in l) if (o is Dictionary<string, object> && !J.Bool(o, "hidden", false)) { anyVisible = true; break; }
                            if (anyVisible) break;
                        }
                    if (!anyVisible) continue;
                    string nm;
                    if (!names.TryGetValue(kv.Key, out nm)) nm = DefaultTabName(kv.Key);
                    p.Tabs.Add(new TabInfo { Id = kv.Key, Name = nm });
                }
            }
            // 기본 탭(4/5/6/8버튼)은 숨겨요 — 사용자 탭이 하나라도 있으면.
            // DM Note 파일에는 안 쓰는 기본 탭 넷이 늘 들어 있어서예요. 넷이 다 있지 않거나(이 모드에서 만든 프리셋)
            // 이 모드에서 고친 기본 탭은 진짜 쓰는 것이라 숨기지 않아요.
            bool hasCustom = false;
            foreach (var t in p.Tabs) if (!IsBuiltinTab(t.Id)) hasCustom = true;
            if (hasCustom && keys.ContainsKey("4key") && keys.ContainsKey("5key") && keys.ContainsKey("6key") && keys.ContainsKey("8key"))
            {
                var kept = J.Arr(root, "usedBuiltinTabs");
                p.Tabs.RemoveAll(t => IsBuiltinTab(t.Id) && (kept == null || !kept.Contains(t.Id)));
            }
            // DM Note 탭 순서 (tabOrder → customTabs 순서)
            var order = TabOrder();
            p.Tabs.Sort((a, b) => order.IndexOf(a.Id).CompareTo(order.IndexOf(b.Id)));
        }

        static readonly string[] OtherMaps = { "spritePositions", "camPositions", "statPositions", "graphPositions", "knobPositions", "cursorPositions" };

        /// <summary>이 기본 탭(4/5/6/8버튼)은 진짜 쓰는 탭이라고 적어 둬요 (숨기지 않게).</summary>
        public static void KeepBuiltin(Dictionary<string, object> root, string tab)
        {
            if (root == null || tab == null || !IsBuiltinTab(tab)) return;
            var kept = J.Arr(root, "usedBuiltinTabs");
            if (kept == null) { kept = new List<object>(); root["usedBuiltinTabs"] = kept; }
            if (!kept.Contains(tab)) kept.Add(tab);
        }

        /// <summary>저장·내보내기 전에: 지금 보고 있는 탭을 적어요. 다시 불러올 때 이 탭이 열리고, '현재 탭에 불러오기'도 이 탭을 가져가요.</summary>
        public static void MarkCurrent(Dictionary<string, object> root, string tab)
        {
            if (root == null || string.IsNullOrEmpty(tab) || J.Arr(J.Obj(root, "keys"), tab) == null) return;
            root["selectedKeyType"] = tab;
            KeepBuiltin(root, tab);
        }

        public static bool IsBuiltinTab(string id) { return id == "4key" || id == "5key" || id == "6key" || id == "8key"; }

        static readonly string[] BuiltinTabs = { "4key", "5key", "6key", "8key" };

        /// <summary>탭 id 순서: tabOrder에 없는 4/5/6/8key, tabOrder, customTabs, keys 순.</summary>
        public List<string> TabOrder()
        {
            var to = J.Arr(Root, "tabOrder");
            var order = new List<string>(); var list = new List<string>();
            if (to != null) foreach (var o in to) { var s = o as string; if (s != null && !order.Contains(s)) order.Add(s); }
            foreach (var b in BuiltinTabs) if (!order.Contains(b)) list.Add(b); // 기본 탭은 따로 옮긴 적이 없으면 맨 앞
            var custom = J.Arr(Root, "customTabs");
            if (custom != null) foreach (var t in custom) { var id = J.Str(t, "id"); if (id != null && !order.Contains(id)) order.Add(id); }
            var keys = J.Obj(Root, "keys");
            if (keys != null) foreach (var k in keys.Keys) if (!order.Contains(k)) order.Add(k);
            foreach (var s in order) if (!list.Contains(s)) list.Add(s);
            return list;
        }

        /// <summary>
        /// 탭 목록에서 끌어 옮기기. shown: 목록에 보이는 탭들(지금 순서), from번째를 at번째 줄 앞(shown.Count = 맨 끝)으로. 그대로면 false.
        /// </summary>
        public bool MoveTab(List<string> shown, int from, int at)
        {
            if (from < 0 || from >= shown.Count || at < 0 || at > shown.Count || at == from || at == from + 1) return false;
            var next = new List<string>(shown); string id = next[from];
            next.RemoveAt(from); next.Insert(at > from ? at - 1 : at, id);
            // 기본 탭이 원래 자리(맨 앞, 정해진 순서)면 적지 않아요 (DM Note 파일과 같게)
            int lead = 0, last = -1;
            while (lead < next.Count) { int b = Array.IndexOf(BuiltinTabs, next[lead]); if (b <= last) break; last = b; lead++; }
            for (int i = lead; i < next.Count; i++) if (IsBuiltinTab(next[i])) lead = 0;
            var order = new List<object>();
            for (int i = lead; i < next.Count; i++) order.Add(next[i]);
            // 목록에 안 보이는 탭도 잃어버리지 않게
            var old = J.Arr(Root, "tabOrder");
            if (old != null) foreach (var o in old) { var s = o as string; if (s != null && !next.Contains(s) && !order.Contains(s)) order.Add(s); }
            Root["tabOrder"] = order;
            return true;
        }

        private static string DefaultTabName(string id)
        {
            // "4key" → "4K"
            if (id.EndsWith("key", StringComparison.OrdinalIgnoreCase))
            {
                string n = id.Substring(0, id.Length - 3);
                int dummy;
                if (int.TryParse(n, out dummy)) return n + "K";
            }
            return id;
        }

        /// <summary>
        /// 프리셋 안 이미지·소리·글꼴의 base64 글을 byte[]로 바꿔 들고 있어요. 글은 메모리에서 글자당 2바이트라
        /// 원본의 2.7배를 먹거든요. 저장하면 똑같은 글이 나오는 것만 바꿔요 (줄바꿈·data: 머리가 있으면 그대로).
        /// </summary>
        static void PackEmbedded(Dictionary<string, object> root)
        {
            var jobs = new List<Action>();
            foreach (var key in new[] { "embeddedLocalImages", "embeddedLocalSounds", "embeddedLocalFonts" })
            {
                var list = J.Arr(root, key);
                if (list == null) continue;
                foreach (var o in list)
                {
                    var d = o as Dictionary<string, object>;
                    if (J.Str(d, "dataBase64") == null) continue;
                    jobs.Add(() => { var b = Base64(J.Str(d, "dataBase64")); if (b != null) d["dataBase64"] = b; });
                }
            }
            if (jobs.Count > 0) Work.Run(jobs);
        }

        static readonly int[] B64 = MakeB64();
        static int[] MakeB64()
        {
            var t = new int[128];
            for (int i = 0; i < 128; i++) t[i] = -1;
            const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
            for (int i = 0; i < 64; i++) t[A[i]] = i;
            return t;
        }

        /// <summary>표준 모양 base64만 풀어요. 다시 쓰면 글자까지 같은 경우가 아니면 null.</summary>
        public static byte[] Base64(string s)
        {
            int n = s.Length;
            if (n == 0 || (n & 3) != 0) return null;
            int pad = s[n - 1] == '=' ? (s[n - 2] == '=' ? 2 : 1) : 0;
            var r = new byte[n / 4 * 3 - pad];
            var t = B64;
            int o = 0, full = pad > 0 ? n - 4 : n;
            for (int i = 0; i < full; i += 4)
            {
                int a = s[i], b = s[i + 1], c = s[i + 2], d = s[i + 3];
                if ((a | b | c | d) > 127) return null;
                int v = t[a] << 18 | t[b] << 12 | t[c] << 6 | t[d]; // 틀린 글자(-1)가 있으면 음수
                if (v < 0) return null;
                r[o] = (byte)(v >> 16); r[o + 1] = (byte)(v >> 8); r[o + 2] = (byte)v; o += 3;
            }
            if (pad > 0)
            {
                int a = s[n - 4], b = s[n - 3], c = pad == 1 ? s[n - 2] : 'A';
                if ((a | b | c) > 127) return null;
                int v = t[a] << 18 | t[b] << 12 | t[c] << 6;
                if (v < 0 || (pad == 2 ? (v & 0xF000) != 0 : (v & 0xC0) != 0)) return null; // 남는 비트가 0이 아니면 다시 쓸 때 달라져요
                r[o++] = (byte)(v >> 16);
                if (pad == 1) r[o] = (byte)(v >> 8);
            }
            return r;
        }

        private static void ReadEmbedded(List<object> list, string idKey, Dictionary<string, EmbeddedResource> into, bool skipExisting = false)
        {
            if (list == null) return;
            foreach (var o in list)
            {
                string id = J.Str(o, idKey);
                if (skipExisting && id != null && into.ContainsKey(id)) continue;
                string b64 = J.Str(o, "dataBase64");
                var rawb = J.Raw(o, "dataBase64") as byte[];
                if (id != null && rawb != null) { into[id] = new EmbeddedResource { Id = id, Extension = (J.Str(o, "extension") ?? "").TrimStart('.').ToLowerInvariant(), Data = rawb }; continue; }
                if (id == null || b64 == null) continue;
                int comma = b64.IndexOf(',');
                if (b64.StartsWith("data:", StringComparison.Ordinal) && comma > 0) b64 = b64.Substring(comma + 1);
                into[id] = EmbeddedResource.Lazy(id, (J.Str(o, "extension") ?? "").TrimStart('.').ToLowerInvariant(), b64);
            }
        }

        /// <summary>"dmnote-local-image://id" → 리소스. 다른 형식(만든 사람 PC 경로)은 null.</summary>
        public EmbeddedResource ResolveImage(string reference)
        {
            if (string.IsNullOrEmpty(reference) || !reference.StartsWith(ImagePrefix, StringComparison.Ordinal)) return null;
            EmbeddedResource r;
            return Images.TryGetValue(reference.Substring(ImagePrefix.Length), out r) ? r : null;
        }

        void ReadVideos()
        {
            var list = J.Arr(Root, "embeddedLocalVideos");
            if (list == null) return;
            foreach (var o in list)
            {
                var d = o as Dictionary<string, object>;
                string id = J.Str(d, "videoId");
                if (id == null || Videos.ContainsKey(id)) continue;
                var bytes = J.Raw(d, "dataBase64") as byte[];
                if (bytes == null)
                {
                    string b64 = J.Str(d, "dataBase64");
                    if (b64 == null) continue;
                    try { bytes = Convert.FromBase64String(b64); } catch (FormatException) { continue; }
                    d["dataBase64"] = bytes;
                }
                Videos[id] = new EmbeddedResource { Id = id, Extension = (J.Str(d, "extension") ?? "mp4").TrimStart('.').ToLowerInvariant(), Data = bytes };
            }
        }

        /// <summary>영상을 프리셋에 넣고 참조를 돌려줘요. 같은 영상이 이미 있으면 그걸 써요.</summary>
        public string AddVideo(byte[] data, string ext)
        {
            foreach (var kv in Videos)
            {
                var h = kv.Value.Data;
                if (h == null || h.Length != data.Length) continue;
                int i = 0;
                while (i < h.Length && h[i] == data[i]) i++;
                if (i == h.Length) return VideoPrefix + kv.Key;
            }
            string id = "video-" + Guid.NewGuid().ToString("N");
            var list = J.Arr(Root, "embeddedLocalVideos");
            if (list == null) { list = new List<object>(); Root["embeddedLocalVideos"] = list; }
            list.Add(new Dictionary<string, object> { { "videoId", id }, { "extension", ext }, { "dataBase64", data } });
            Videos[id] = new EmbeddedResource { Id = id, Extension = ext, Data = data };
            return VideoPrefix + id;
        }

        public EmbeddedResource ResolveVideo(string reference)
        {
            if (string.IsNullOrEmpty(reference) || !reference.StartsWith(VideoPrefix, StringComparison.Ordinal)) return null;
            EmbeddedResource r;
            return Videos.TryGetValue(reference.Substring(VideoPrefix.Length), out r) ? r : null;
        }

        /// <summary>그림판으로 만든 이미지 id 머리. 다시 고칠 때마다 새로 생겨서, 안 쓰게 된 건 저장할 때 빼요.</summary>
        public const string PaintIdPrefix = "image-paint-";

        /// <summary>파일로 쓸 내용: 아무 요소도 안 쓰는 영상·그림판 이미지는 빼요 (메모리에는 남겨서 되돌리기가 돼요).</summary>
        public static Dictionary<string, object> ForSave(Dictionary<string, object> root)
        {
            var vids = J.Arr(root, "embeddedLocalVideos");
            var imgs = J.Arr(root, "embeddedLocalImages");
            bool paint = imgs != null && imgs.Exists(o => IsPaint(o));
            if (vids == null && !paint) return root;
            var used = new HashSet<string>();
            foreach (var kv in root)
                if (!kv.Key.StartsWith("embeddedLocal", StringComparison.Ordinal)) CollectRefs(kv.Value, used);
            var copy = new Dictionary<string, object>(root);
            if (vids != null)
            {
                var keep = vids.FindAll(o => used.Contains(VideoPrefix + J.Str(o, "videoId")));
                if (keep.Count > 0) copy["embeddedLocalVideos"] = keep; else copy.Remove("embeddedLocalVideos");
            }
            if (paint) copy["embeddedLocalImages"] = imgs.FindAll(o => !IsPaint(o) || used.Contains(ImagePrefix + J.Str(o, "imageId")));
            return copy;
        }

        static bool IsPaint(object o) { string id = J.Str(o, "imageId"); return id != null && id.StartsWith(PaintIdPrefix, StringComparison.Ordinal); }

        static void CollectRefs(object v, HashSet<string> into)
        {
            var s = v as string;
            if (s != null) { if (s.StartsWith(ImagePrefix, StringComparison.Ordinal) || s.StartsWith(VideoPrefix, StringComparison.Ordinal)) into.Add(s); return; }
            var d = v as Dictionary<string, object>;
            if (d != null)
            {
                foreach (var kv in d)
                {
                    // 이미지를 다른 걸로 바꿨으면 예전 그림판 레이어는 안 쓰는 것
                    if (kv.Key == "paintLayers")
                    {
                        string src = J.Str(kv.Value, "source");
                        if (src != J.Str(d, "baseImage") && src != J.Str(d, "imageOverride")) continue;
                    }
                    if (kv.Key == "idlePaintLayers" && J.Str(kv.Value, "source") != J.Str(d, "inactiveImage")) continue;
                    if (kv.Key == "activePaintLayers" && J.Str(kv.Value, "source") != J.Str(d, "activeImage")) continue;
                    CollectRefs(kv.Value, into);
                }
                return;
            }
            var l = v as List<object>;
            if (l != null) foreach (var x in l) CollectRefs(x, into);
        }

        public EmbeddedResource ResolveSound(string reference)
        {
            if (string.IsNullOrEmpty(reference) || !reference.StartsWith(SoundPrefix, StringComparison.Ordinal)) return null;
            EmbeddedResource r;
            return Sounds.TryGetValue(reference.Substring(SoundPrefix.Length), out r) ? r : null;
        }

        public string DefaultTabId()
        {
            if (SelectedKeyType != null)
                foreach (var t in Tabs) if (t.Id == SelectedKeyType) return t.Id;
            return Tabs.Count > 0 ? Tabs[0].Id : null;
        }

        public TabLayout BuildTab(string tabId)
        {
            var layout = new TabLayout { TabId = tabId };
            var kl = J.Arr(J.Obj(Root, "keys"), tabId);
            var pl = J.Arr(J.Obj(Root, "keyPositions"), tabId);
            if (kl == null || pl == null) return layout;

            for (int i = 0; i < Math.Min(kl.Count, pl.Count); i++)
            {
                var raw = pl[i] as Dictionary<string, object>;
                if (raw == null) continue;
                var k = new KeyElement
                {
                    Index = i,
                    Raw = raw,
                    Id = J.Str(raw, "id"),
                    X = J.Num(raw, "dx", 0),
                    Y = J.Num(raw, "dy", 0),
                    W = J.Num(raw, "width", 60),
                    H = J.Num(raw, "height", 60),
                    Rotation = J.Num(raw, "rotation", 0),
                    Hidden = J.Bool(raw, "hidden", false),
                };
                k.Z = J.Num(raw, "zIndex", i);
                if (k.Hidden || k.W <= 0 || k.H <= 0) continue;

                object slot = kl[i];
                var s = slot as string;
                if (s != null)
                {
                    if (s.Trim().Length > 0) k.Names.Add(s.Trim().ToUpperInvariant());
                }
                else
                {
                    var multi = J.Arr(slot, "keys");
                    k.MatchAll = J.Str(slot, "match") == "all";
                    if (multi != null)
                        foreach (var m in multi)
                        {
                            var ms = m as string;
                            if (!string.IsNullOrEmpty(ms) && ms.Trim().Length > 0) k.Names.Add(ms.Trim().ToUpperInvariant());
                        }
                }
                layout.Keys.Add(k);
            }

            ReadBoxes(J.Arr(J.Obj(Root, "spritePositions"), tabId), layout.Sprites, 100);
            ReadBoxes(J.Arr(J.Obj(Root, "camPositions"), tabId), layout.Sprites, 100); // 캠 (이 모드 전용)
            ReadBoxes(J.Arr(J.Obj(Root, "statPositions"), tabId), layout.Stats, 0);
            ReadBoxes(J.Arr(J.Obj(Root, "graphPositions"), tabId), layout.Stats, 0);
            ReadBoxes(J.Arr(J.Obj(Root, "knobPositions"), tabId), layout.Stats, 0);
            ReadBoxes(J.Arr(J.Obj(Root, "cursorPositions"), tabId), layout.Stats, 0);

            // 좌표 정리: 가장 왼쪽·가장 위를 0으로
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var k in layout.Keys) Grow(ref minX, ref minY, ref maxX, ref maxY, k.X, k.Y, k.W, k.H);
            foreach (var b in layout.Sprites) Grow(ref minX, ref minY, ref maxX, ref maxY, b.X, b.Y, b.W, b.H);
            foreach (var b in layout.Stats) Grow(ref minX, ref minY, ref maxX, ref maxY, b.X, b.Y, b.W, b.H);
            if (minX == float.MaxValue) return layout;

            foreach (var k in layout.Keys) { k.X -= minX; k.Y -= minY; }
            foreach (var b in layout.Sprites) { b.X -= minX; b.Y -= minY; }
            foreach (var b in layout.Stats) { b.X -= minX; b.Y -= minY; }
            layout.OffsetX = minX;
            layout.OffsetY = minY;
            layout.Width = maxX - minX;
            layout.Height = maxY - minY;
            return layout;
        }

        private static void ReadBoxes(List<object> list, List<BoxElement> into, int zBase)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var raw = list[i] as Dictionary<string, object>;
                if (raw == null || J.Bool(raw, "hidden", false)) continue;
                var b = new BoxElement
                {
                    Raw = raw,
                    X = J.Num(raw, "dx", 0),
                    Y = J.Num(raw, "dy", 0),
                    W = J.Num(raw, "width", 0),
                    H = J.Num(raw, "height", 0),
                    Rotation = J.Num(raw, "rotation", 0),
                };
                b.Z = J.Num(raw, "zIndex", zBase + i);
                if (b.W <= 0 || b.H <= 0) continue;
                into.Add(b);
            }
        }

        private static void Grow(ref float minX, ref float minY, ref float maxX, ref float maxY, float x, float y, float w, float h)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x + w);
            maxY = Math.Max(maxY, y + h);
        }
    }
}
