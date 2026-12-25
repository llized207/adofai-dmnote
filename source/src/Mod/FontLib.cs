// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 글꼴 찾기 (DM Note fontFamily → Unity Font).
    /// 프리셋 안 로컬 폰트(embeddedLocalFonts), 웹폰트·내장 폰트(CSS의 url, 받아서 캐시), 윈도우 설치 폰트 순으로 찾아요.
    /// 못 찾으면 null (기본 글꼴). 메인 스레드에서만 불러요.
    /// </summary>
    public static class FontLib
    {
        public sealed class Item
        {
            public string Id, Name, Display, Type; // Type: builtin / local / web / os
            public string Css;
        }

        /// <summary>DM Note 내장 폰트 (types/settings/fonts.ts BUILTIN_FONTS).</summary>
        public static readonly Item[] Builtin =
        {
            new Item { Id = "pretendard-variable", Name = "Pretendard Variable", Display = "Pretendard Variable", Type = "builtin",
                Css = "@font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-Light.woff2') format('woff2'); font-weight: 300; } @font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-Regular.woff2') format('woff2'); font-weight: 400; } @font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-Medium.woff2') format('woff2'); font-weight: 500; } @font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-SemiBold.woff2') format('woff2'); font-weight: 600; } @font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-Bold.woff2') format('woff2'); font-weight: 700; } @font-face { font-family: 'Pretendard'; src: url('https://cdn.jsdelivr.net/npm/pretendard@1.3.9/dist/web/static/woff2/Pretendard-ExtraBold.woff2') format('woff2'); font-weight: 800; }" },
            new Item { Id = "suit", Name = "SUIT-Regular", Display = "SUIT", Type = "builtin",
                Css = "@font-face { font-family: 'SUIT-Regular'; src: url('https://fastly.jsdelivr.net/gh/projectnoonnu/noonfonts_suit@1.0/SUIT-Regular.woff2') format('woff2'); font-weight: normal; }" },
            new Item { Id = "isyun", Name = "IsYun", Display = "이서윤체", Type = "builtin",
                Css = "@font-face { font-family: 'IsYun'; src: url('https://cdn.jsdelivr.net/gh/projectnoonnu/noonfonts_2202-2@1.0/LeeSeoyun.woff') format('woff'); font-weight: normal; }" },
            new Item { Id = "rounded-fixedsys", Name = "RoundedFixedsys", Display = "둥근모꼴", Type = "builtin",
                Css = "@font-face { font-family: 'RoundedFixedsys'; src: url('https://cdn.jsdelivr.net/gh/projectnoonnu/noonfonts_six@1.2/DungGeunMo.woff') format('woff'); font-weight: normal; }" },
        };

        sealed class Entry { public Font Font; public OutlineFont Outline; public bool RealBold; public bool Failed; }

        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
        static readonly Dictionary<string, Font> osFonts = new Dictionary<string, Font>();
        static readonly HashSet<string> downloading = new HashSet<string>();
        static readonly HashSet<string> downloadFailed = new HashSet<string>();
        static readonly object gate = new object();
        static HashSet<string> osNames;
        static string[] osList;
        public static int Version; // 글꼴을 새로 불러오면 올라가요 (글자 크기 다시 재기)

        public static string CacheDir { get { return Path.Combine(Main.Mod.Path, "FontCache"); } }

        public static string Norm(string s)
        {
            if (s == null) return "";
            return s.Trim().Trim('\'', '"').Trim().ToLowerInvariant();
        }

        /// <summary>윈도우에 설치된 글꼴 이름 (가나다순).</summary>
        public static string[] OsFontNames()
        {
            if (osList == null)
            {
                try { osList = Font.GetOSInstalledFontNames(); } catch (Exception) { osList = new string[0]; }
                Array.Sort(osList, StringComparer.OrdinalIgnoreCase);
                osNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var n in osList) osNames.Add(n);
            }
            return osList;
        }

        public static Font Os(string name)
        {
            Font f;
            if (osFonts.TryGetValue(name, out f)) return f;
            try { f = Font.CreateDynamicFontFromOSFont(name, 16); } catch (Exception) { f = null; }
            osFonts[name] = f;
            return f;
        }

        /// <summary>프리셋의 글꼴 목록 (내장 + fontSettings.customFonts 중 켜진 것).</summary>
        public static List<Item> PresetFonts(Preset p)
        {
            var list = new List<Item>(Builtin);
            var custom = p != null ? J.Arr(J.Obj(p.Root, "fontSettings"), "customFonts") : null;
            if (custom != null)
                foreach (var o in custom)
                {
                    string type = J.Str(o, "type", "local");
                    if (type == "builtin" || !J.Bool(o, "enabled", true)) continue;
                    string name = J.Str(o, "name");
                    if (string.IsNullOrEmpty(name)) continue;
                    list.Add(new Item { Id = J.Str(o, "id"), Name = name, Display = J.Str(o, "displayName", name), Type = type, Css = J.Str(o, "cssContent") });
                }
            return list;
        }

        static Item Find(Preset p, string family)
        {
            string n = Norm(family);
            foreach (var it in PresetFonts(p))
                if (Norm(it.Name) == n || Norm(it.Display) == n) return it;
            return null;
        }

        /// <summary>글꼴 하나. realBold: 굵은 파일을 골랐으면 true (가짜 굵게를 안 씌워요).</summary>
        // 빠른 길: 같은 family 문자열·굵기 → 결과 (매 프레임 글자마다 불려서 문자열을 만들지 않게)
        static readonly Dictionary<string, Entry> fastN = new Dictionary<string, Entry>();
        static readonly Dictionary<string, Entry> fastB = new Dictionary<string, Entry>();
        static readonly Dictionary<string, float> retryAt = new Dictionary<string, float>();
        static object fastPreset;

        public static Font Get(string family, int weight, out bool realBold)
        {
            OutlineFont o;
            return Get(family, weight, out realBold, out o);
        }

        /// <summary>outline: 파일 글꼴이면 직접 그릴 글꼴 (그때 Font는 null).</summary>
        public static Font Get(string family, int weight, out bool realBold, out OutlineFont outline)
        {
            realBold = false; outline = null;
            if (string.IsNullOrEmpty(family)) family = "Pretendard Variable"; // DM Note 기본 글꼴
            var p = Overlay.Instance != null ? Overlay.Instance.CurrentPreset : null;
            if (!ReferenceEquals(fastPreset, p)) { fastPreset = p; fastN.Clear(); fastB.Clear(); retryAt.Clear(); }
            var fast = weight >= 600 ? fastB : fastN;
            Entry e;
            if (fast.TryGetValue(family, out e)) { realBold = e.RealBold; outline = e.Outline; return e.Font; }
            // 받는 중이면 0.5초마다만 다시 확인
            string rk = weight >= 600 ? "b" + family : family;
            float t;
            if (retryAt.TryGetValue(rk, out t) && Time.unscaledTime < t) return null;
            string key = Norm(family) + "|" + (weight >= 600 ? "b" : "n") + "|" + (p != null ? p.GetHashCode() : 0);
            if (!cache.TryGetValue(key, out e)) e = Resolve(p, family, weight);
            if (e == null) { retryAt[rk] = Time.unscaledTime + 0.5f; return null; }
            cache[key] = e;
            fast[family] = e;
            realBold = e.RealBold;
            outline = e.Outline;
            return e.Font;
        }

        static Entry Resolve(Preset p, string family, int weight)
        {
            var it = Find(p, family);
            if (it != null && it.Type == "local")
            {
                var res = EmbeddedFont(p, it.Id);
                if (res != null)
                {
                    string stem = Path.Combine(CacheDir, Safe(it.Id) + "_" + res.Data.Length);
                    string path = Existing(stem);
                    if (path == null)
                    {
                        try
                        {
                            var sfnt = FontConvert.ToSfnt(res.Data);
                            if (sfnt == null) { Main.Log("폰트 형식을 모르겠어요: " + family); return new Entry { Failed = true }; }
                            Directory.CreateDirectory(CacheDir);
                            path = stem + "." + FontConvert.Ext(sfnt);
                            File.WriteAllBytes(path, sfnt);
                        }
                        catch (Exception ex) { Main.Log("폰트를 풀지 못했어요: " + family + " " + ex.Message); return new Entry { Failed = true }; }
                    }
                    return LoadFile(path, family, false);
                }
            }
            if (it != null && !string.IsNullOrEmpty(it.Css))
            {
                bool bold;
                string url = PickUrl(it.Css, weight, out bold);
                if (url != null)
                {
                    string stem = Path.Combine(CacheDir, Hash(url));
                    string path = Existing(stem);
                    if (path != null) return LoadFile(path, family, bold);
                    lock (gate)
                    {
                        if (downloadFailed.Contains(url)) return OsOrDefault(family);
                        if (!downloading.Contains(url)) { downloading.Add(url); StartDownload(url, stem); }
                    }
                    return null;
                }
            }
            return OsOrDefault(it != null ? it.Name : family);
        }

        static Entry OsOrDefault(string family)
        {
            OsFontNames();
            string n = family.Trim().Trim('\'', '"');
            if (osNames.Contains(n)) return new Entry { Font = Os(n) };
            if (Norm(n) == "pretendard variable" && osNames.Contains("Pretendard")) return new Entry { Font = Os("Pretendard") };
            return new Entry { Failed = true };
        }

        /// <summary>파일 글꼴은 직접 읽어서 그려요 (Unity가 파일 글꼴을 못 그려요).</summary>
        static Entry LoadFile(string path, string family, bool bold)
        {
            try
            {
                if (!File.Exists(path)) return new Entry { Failed = true };
                var data = File.ReadAllBytes(path);
                var o = OutlineFont.Parse(FontConvert.ToSfnt(data) ?? data);
                if (o != null && (o.Has('A') || o.Has('가') || o.Has('1')))
                {
                    Version++;
                    Main.Log("폰트 불러옴: " + family);
                    return new Entry { Outline = o, RealBold = bold };
                }
                Main.Log("폰트를 읽지 못했어요 (지원하지 않는 형식일 수 있어요): " + family);
            }
            catch (Exception e) { Main.Log("폰트를 읽지 못했어요: " + family + " " + e.Message); }
            return new Entry { Failed = true };
        }

        /// <summary>캐시에 이미 풀어 둔 글꼴 (stem.ttf / stem.otf).</summary>
        static string Existing(string stem)
        {
            if (File.Exists(stem + ".ttf")) return stem + ".ttf";
            if (File.Exists(stem + ".otf")) return stem + ".otf";
            return null;
        }

        static void StartDownload(string url, string stem)
        {
            new Thread(() =>
            {
                bool ok = false;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(stem));
                    byte[] data;
                    using (var wc = new WebClient()) data = wc.DownloadData(url);
                    var sfnt = FontConvert.ToSfnt(data);
                    if (sfnt == null) throw new InvalidDataException(Loc.T("글꼴 파일이 아니에요"));
                    string path = stem + "." + FontConvert.Ext(sfnt);
                    File.WriteAllBytes(path + ".tmp", sfnt);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(path + ".tmp", path);
                    ok = true;
                    Main.Log("웹폰트 받음: " + url);
                }
                catch (Exception e) { Main.Log("웹폰트를 받지 못했어요: " + url + " " + e.Message); }
                lock (gate)
                {
                    downloading.Remove(url);
                    if (!ok) downloadFailed.Add(url);
                    clearRequested = true;
                }
            }) { IsBackground = true, Name = "DMNoteKeyViewer.Font" }.Start();
        }

        static bool clearRequested;


        /// <summary>메인 스레드에서 매 프레임: 받은 글꼴을 다음 Get에서 쓰게 해요.</summary>
        public static void Pump()
        {
            bool c;
            lock (gate) { c = clearRequested; clearRequested = false; }
            if (c) { FileText.Clear(); lineFonts.Clear(); cache.Clear(); fastN.Clear(); fastB.Clear(); retryAt.Clear(); Version++; }
        }

        /// <summary>프리셋을 바꾸거나 글꼴을 추가·삭제했을 때.</summary>
        public static void Invalidate() { FileText.Clear(); lineFonts.Clear(); cache.Clear(); fastN.Clear(); fastB.Clear(); retryAt.Clear(); Version++; }

        // ── 그림판 텍스트: 굵기마다 다른 파일까지 골라서, 직접 그릴 글꼴로 ──
        static List<FontFiles.Face> osFaces;           // 설치된 글꼴 (다른 스레드에서 한 번 읽어요)
        static bool scanning; static volatile int scanVersion;
        static readonly Dictionary<string, OutlineFont> textFonts = new Dictionary<string, OutlineFont>();

        public static int TextVersion { get { return Version * 2 + scanVersion; } }

        public static void SetupText()
        {
            if (TextLayout.Faces != null) return;
            TextLayout.Faces = TextFont;
            TextLayout.Fallback = FileText.FallbackFor;
            TextLayout.FontVersion = () => TextVersion;
            StartScan();
        }

        static void StartScan()
        {
            if (scanning) return;
            scanning = true;
            string lang = Loc.Lang == Loc.Ko ? "ko" : Loc.Lang == Loc.Ja ? "ja" : Loc.Lang == Loc.Zh ? "zh" : "en";
            new Thread(() =>
            {
                var list = new List<FontFiles.Face>();
                try
                {
                    string win = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                    if (string.IsNullOrEmpty(win)) win = @"C:\Windows\Fonts";
                    list = FontFiles.Scan(new[] { win, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts") }, lang);
                }
                catch (Exception e) { Main.Log("설치된 글꼴을 읽지 못했어요: " + e.Message); }
                osFaces = list;
                scanVersion++;
            }) { IsBackground = true, Name = "DMNoteKeyViewer.FontScan" }.Start();
        }

        /// <summary>설치된 글꼴 이름 (굵기 파일들은 한 이름으로). 아직 읽는 중이면 null.</summary>
        public static List<string> TextFamilies()
        {
            var all = osFaces;
            if (all == null) return null;
            var set = new SortedDictionary<string, bool>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var f in all) set[f.Family] = true;
            return new List<string>(set.Keys);
        }

        static OutlineFont LoadText(string key, Func<byte[]> read, int index)
        {
            OutlineFont o;
            if (textFonts.TryGetValue(key, out o)) return o;
            try { var d = read(); if (d != null) o = OutlineFont.Parse(index > 0 ? d : FontConvert.ToSfnt(d) ?? d, index); }
            catch (Exception e) { Main.Log("폰트를 읽지 못했어요: " + key + " " + e.Message); }
            if (textFonts.Count >= 10) textFonts.Clear(); // 큰 글꼴이 쌓이지 않게
            textFonts[key] = o;
            return o;
        }

        static readonly Dictionary<string, KeyValuePair<OutlineFont, bool>> lineFonts = new Dictionary<string, KeyValuePair<OutlineFont, bool>>();

        /// <summary>글자 테두리용: 윈도우에 설치된 글꼴도 직접 그릴 글꼴로. 아직 읽는 중이거나 못 찾으면 null.</summary>
        public static OutlineFont ForLine(string family, int weight, out bool realBold)
        {
            realBold = false;
            KeyValuePair<OutlineFont, bool> r; string key = (weight >= 600 ? "b|" : "n|") + family;
            if (lineFonts.TryGetValue(key, out r)) { realBold = r.Value; return r.Key; }
            var f = TextFont(family, weight >= 600 ? 700 : 400);
            if (f == null || f.Pending) return null;
            realBold = f.Weight >= 600;
            lineFonts[key] = new KeyValuePair<OutlineFont, bool>(f.Font, realBold);
            return f.Font;
        }

        static TextFace TextFont(string family, int weight)
        {
            if (string.IsNullOrEmpty(family)) family = "Pretendard Variable";
            var p = Overlay.Instance != null ? Overlay.Instance.CurrentPreset : null;
            var it = Find(p, family);
            if (it != null && it.Type == "local")
            {
                var res = EmbeddedFont(p, it.Id);
                var o = res != null ? LoadText("local|" + it.Id + "|" + res.Data.Length, () => res.Data, 0) : null;
                if (o != null) return new TextFace { Font = o, Weight = o.WeightClass };
            }
            if (it != null && !string.IsNullOrEmpty(it.Css))
            {
                int w;
                string url = PickUrl(it.Css, weight, null, out w);
                if (url != null)
                {
                    bool pending = false;
                    if (Existing(Path.Combine(CacheDir, Hash(url))) == null)
                    {
                        lock (gate)
                            if (!downloadFailed.Contains(url))
                            {
                                pending = true;
                                if (!downloading.Contains(url)) { downloading.Add(url); StartDownload(url, Path.Combine(CacheDir, Hash(url))); }
                            }
                        // 받는 동안은 이미 있는 다른 굵기로
                        url = PickUrl(it.Css, weight, u => Existing(Path.Combine(CacheDir, Hash(u))) != null, out w);
                    }
                    if (url != null)
                    {
                        string file = Existing(Path.Combine(CacheDir, Hash(url)));
                        var o = LoadText(file, () => File.ReadAllBytes(file), 0);
                        if (o != null) return new TextFace { Font = o, Weight = w, Pending = pending };
                    }
                    if (pending) return new TextFace { Pending = true, Weight = weight };
                }
            }
            var all = osFaces;
            if (all == null) { StartScan(); return new TextFace { Pending = true, Weight = weight }; }
            string n = (it != null ? it.Name : family).Trim().Trim('\'', '"');
            var f = FontFiles.Pick(all, n, weight);
            if (f == null && Norm(n) == "pretendard variable") f = FontFiles.Pick(all, "Pretendard", weight);
            if (f != null)
            {
                var o = LoadText(f.Path + "|" + f.Index, () => File.ReadAllBytes(f.Path), f.Index);
                if (o != null) return new TextFace { Font = o, Weight = f.Weight };
            }
            return new TextFace { Font = FileText.FallbackFor('A'), Weight = 400 };
        }

        static EmbeddedResource EmbeddedFont(Preset p, string id)
        {
            if (p == null || id == null) return null;
            var list = J.Arr(p.Root, "embeddedLocalFonts");
            if (list == null) return null;
            foreach (var o in list)
            {
                if (J.Str(o, "fontId") != id) continue;
                var rawb = J.Raw(o, "dataBase64") as byte[];
                if (rawb != null) return new EmbeddedResource { Id = id, Extension = (J.Str(o, "extension") ?? "ttf").TrimStart('.').ToLowerInvariant(), Data = rawb };
                string b64 = J.Str(o, "dataBase64");
                if (b64 == null) return null;
                int comma = b64.IndexOf(',');
                if (b64.StartsWith("data:") && comma > 0) b64 = b64.Substring(comma + 1);
                try { return new EmbeddedResource { Id = id, Extension = (J.Str(o, "extension") ?? "ttf").TrimStart('.').ToLowerInvariant(), Data = Convert.FromBase64String(b64) }; }
                catch (FormatException) { return null; }
            }
            return null;
        }

        static readonly Regex FaceRx = new Regex(@"@font-face\s*\{([^}]*)\}", RegexOptions.IgnoreCase);
        static readonly Regex UrlRx = new Regex(@"url\(\s*['""]?([^'"")]+)['""]?\s*\)", RegexOptions.IgnoreCase);
        static readonly Regex WeightRx = new Regex(@"font-weight\s*:\s*([a-z0-9 ]+)", RegexOptions.IgnoreCase);

        /// <summary>CSS @font-face 중 원하는 굵기에 가장 가까운 파일. woff2보다 woff/ttf/otf를 먼저 골라요.</summary>
        static string PickUrl(string css, int weight, out bool bold)
        {
            int w;
            string u = PickUrl(css, weight, null, out w);
            bold = w >= 600;
            return u;
        }

        static string PickUrl(string css, int weight, Func<string, bool> ok, out int bestW)
        {
            string best = null; int bestScore = int.MaxValue; bestW = 400;
            foreach (Match fm in FaceRx.Matches(css))
            {
                string body = fm.Groups[1].Value;
                int w = 400;
                var wm = WeightRx.Match(body);
                if (wm.Success)
                {
                    string ws = wm.Groups[1].Value.Trim().Split(' ')[0].ToLowerInvariant();
                    if (ws == "bold") w = 700; else if (ws == "normal") w = 400; else int.TryParse(ws, out w);
                }
                foreach (Match um in UrlRx.Matches(body))
                {
                    string u = um.Groups[1].Value.Trim();
                    if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                    if (ok != null && !ok(u)) continue;
                    int score = Math.Abs(w - weight);
                    if (score < bestScore) { bestScore = score; best = u; bestW = w; }
                }
            }
            return best;
        }

        static string Ext(string url)
        {
            string u = url.Split('?')[0];
            string e = Path.GetExtension(u).ToLowerInvariant();
            return e.Length > 0 && e.Length <= 6 ? e : ".ttf";
        }

        static string Hash(string s)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create())
            {
                var b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        // ── 글꼴 파일에서 이름 읽기 (TTF/OTF name 표) ──
        public static string ReadFamilyName(byte[] d)
        {
            try
            {
                int numTables = U16(d, 4);
                for (int i = 0; i < numTables; i++)
                {
                    int rec = 12 + i * 16;
                    string tag = Encoding.ASCII.GetString(d, rec, 4);
                    if (tag != "name") continue;
                    int off = (int)U32(d, rec + 8);
                    int count = U16(d, off + 2), strOff = off + U16(d, off + 4);
                    string best = null; int bestRank = int.MaxValue;
                    for (int j = 0; j < count; j++)
                    {
                        int r = off + 6 + j * 12;
                        int plat = U16(d, r), enc = U16(d, r + 2), lang = U16(d, r + 4), nameId = U16(d, r + 6), len = U16(d, r + 8), so = U16(d, r + 10);
                        if (nameId != 1 && nameId != 16) continue;
                        string s;
                        if (plat == 3 || plat == 0) s = Encoding.BigEndianUnicode.GetString(d, strOff + so, len);
                        else if (plat == 1 && enc == 0) s = Encoding.ASCII.GetString(d, strOff + so, len);
                        else continue;
                        // 우선: 영어(0x409) 전형 이름(16) > 영어 이름(1) > 다른 언어
                        int rank = (nameId == 16 ? 0 : 1) + (plat == 3 && lang == 0x409 ? 0 : (plat == 3 ? 4 : 2));
                        if (rank < bestRank && s.Trim().Length > 0) { bestRank = rank; best = s.Trim(); }
                    }
                    return best;
                }
            }
            catch (Exception) { }
            return null;
        }

        static int U16(byte[] d, int o) { return (d[o] << 8) | d[o + 1]; }
        static uint U32(byte[] d, int o) { return (uint)((d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3]); }
    }
}
