// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>캠 영상 자리표 (DrawCmd.Tex). Device "" = 기본 캠.</summary>
    public sealed class CamRef
    {
        public string Device;
        /// <summary>영상 파일 요소 (media = "video"). 카메라 대신 Path 파일을 재생해요.</summary>
        public bool Video;
        public string Id, Path;
        string key;
        /// <summary>재생기를 찾는 이름 (매 프레임 글자를 새로 안 만들게).</summary>
        public string Key { get { return key ?? (key = Id + "|" + Path); } }
        /// <summary>화면에 보이는 크기 (px)와 남긴 영역 비율: 밝기 사본을 필요한 크기로만 만들려고.</summary>
        public float BoxW, BoxH, CropW = 1, CropH = 1;
        public bool Loop;
        public float Volume, Speed;
        public float Start, End;               // 재생 구간 (초). End 0 = 끝까지
        public float Brightness = 1, Contrast = 1;

        /// <summary>모니터 화면 요소 (media = "screen"). Monitor·MonitorId: 어느 모니터인지, Owner: 고른 컴퓨터 표시 (다른 컴퓨터에선 안 보여요).</summary>
        public bool Screen, Cursor;
        public string Monitor, MonitorId, Owner;
        public int Fps;

        public static bool IsVideo(object raw) { return J.Str(raw, "media") == "video"; }
        public static bool IsScreen(object raw) { return J.Str(raw, "media") == "screen"; }

        public static CamRef From(object raw)
        {
            if (IsScreen(raw))
            {
                var r = new CamRef
                {
                    Device = "", Screen = true, Monitor = J.Str(raw, "monitor", "") ?? "", MonitorId = J.Str(raw, "monitorId", "") ?? "", Owner = J.Str(raw, "monitorPc", "") ?? "",
                    Cursor = J.Bool(raw, "monitorCursor", true), Fps = (int)Math.Max(1, Math.Min(60, J.Num(raw, "monitorFps", 30))),
                };
                r.key = r.Monitor + "|" + r.MonitorId + (r.Cursor ? "|1" : "|0"); // 같은 모니터는 한 번만 가져와서 같이 써요
                return r;
            }
            if (!IsVideo(raw)) return new CamRef { Device = J.Str(raw, "device", "") ?? "" };
            return new CamRef
            {
                Device = "", Video = true, Id = J.Str(raw, "id", "") ?? "", Path = J.Str(raw, "videoPath", "") ?? "",
                Loop = J.Bool(raw, "videoLoop", true),
                Volume = Math.Max(0, Math.Min(1, J.Num(raw, "videoVolume", 0) / 100f)),
                Speed = Math.Max(0.1f, Math.Min(4, J.Num(raw, "videoSpeed", 100) / 100f)),
                Start = Math.Max(0, J.Num(raw, "videoStart", 0)),
                End = Math.Max(0, J.Num(raw, "videoEnd", 0)),
                Brightness = Math.Max(0, Math.Min(2, J.Num(raw, "videoBrightness", 100) / 100f)),
                Contrast = Math.Max(0, Math.Min(2, J.Num(raw, "videoContrast", 100) / 100f)),
            };
        }
    }

    /// <summary>텍스처 올리기·이미지 디코드를 맡는 쪽 (Unity 또는 미리보기 도구).</summary>
    public interface IGfx
    {
        object Upload(Canvas c);
        void Free(object tex);
        /// <summary>png/jpg 디코드. 못 하면 null.</summary>
        Img Decode(byte[] data, string ext);
    }

    public enum CmdKind { Texture, Text }

    /// <summary>
    /// 그리기 명령 하나. 좌표는 "원래 px"(프리셋 기준, 좌표 정리 뒤).
    /// UV는 Unity 순서(아래가 0). Rotation은 (PivotX, PivotY) 기준 시계 방향 도.
    /// </summary>
    public struct DrawCmd
    {
        public CmdKind Kind;
        public object Tex;
        public float X, Y, W, H;
        public float U, V, UW, VH;
        public RGBA Tint;
        public bool VGrad;        // 세로 그라데이션: Tint = 위쪽 색, Tint2 = 아래쪽 색 (노트 끝 페이드)
        public RGBA Tint2;
        public float SA, SB;      // Extra가 NoteRamp일 때: 위쪽·아래쪽의 트랙 거리
        public float Rotation, PivotX, PivotY;
        // 아핀 변환 (Affine = true 일 때 Rotation 대신): 그림 로컬 (x,y) → 원래 px
        //   X' = A*x + B*y + E,  Y' = C*x + D*y + F.  그림 상자는 (X,Y,W,H) 로컬 좌표
        public bool Affine;
        public float A, B, C, D, E, F;
        // 글자
        public string Text;
        public float FontSize;
        public bool Bold, Italic;
        public string Font;       // fontFamily (null = 기본)
        public Gradient TextGrad; // 글자 그라데이션 (글자 모양에만)
        public object Extra;      // 캠: 모양 (Scene.CamVis)
        public ShadowSpec Shadow; // 글자 그림자
        public LineSpec Line;     // 글자 테두리
        public bool Snap;
        public bool HasNext; public float NextX, Gap; // 노트 레인: 오른쪽에 붙은 트랙 (TrackGeom)
        public bool Crisp;       // 그림: 화면 크기와 텍스처 크기가 같으면 화면 픽셀에 딱 맞춰 그려요 (반 픽셀 번짐 없이)
        public float TextScale;   // 카운터 튀는 효과: 글자 크기 대신 그림을 키워요 (0 = 1배)         // 노트: 좌우 끝을 화면 픽셀에 맞춰 그려요 (이웃 레인 사이 틈 없게)
        public int Weight;        // 100~1000
    }

    /// <summary>편집 화면용 요소 정보 (좌표는 정리된 원래 px). Kind: 0 키, 1 통계 칸, 2 스프라이트.</summary>
    public struct ElemInfo
    {
        public int Kind, Index;
        public float X, Y, W, H, Rotation, Z;
    }

    public sealed class InputEvent
    {
        public string[] Labels;
        public bool Down;
        public double Time;
        /// <summary>글자를 적던 중에 누른 키: 횟수에 안 넣어요 (키 표시 지연이 있어도 맞게 이벤트에 적어 둬요).</summary>
        public bool NoCount;
    }

    /// <summary>
    /// 장면 사이에서 같이 쓰는 구운 그림 저장소. 편집할 때 바뀐 키만 다시 구워요.
    /// 키에는 배율과 스타일이 다 들어 있어요. 새 장면으로 바꾼 뒤 안 쓰는 것은 Prune으로 지워요.
    /// </summary>
    public sealed class BakeCache
    {
        internal readonly object Gate = new object();
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        internal readonly Dictionary<string, List<object>> Tex = new Dictionary<string, List<object>>();
        internal readonly Dictionary<string, int[]> Sizes = new Dictionary<string, int[]>(); // 이미지 내용 → 크기 (안 풀고도 배치 계산)

        /// <summary>이 키들의 텍스처를 모두 더한 값.</summary>
        public long Sum(HashSet<string> keys, Func<object, long> size)
        {
            long n = 0;
            lock (Gate)
                foreach (var k in keys)
                {
                    List<object> l;
                    if (Tex.TryGetValue(k, out l)) foreach (var t in l) n += size(t);
                }
            return n;
        }

        public int Count { get { lock (Gate) return Values.Count; } }

        /// <summary>메인 스레드에서: keep에 없는 것 지우기.</summary>
        public void Prune(HashSet<string> keep, IGfx gfx)
        {
            lock (Gate)
            {
                var drop = new List<string>();
                foreach (var k in Values.Keys) if (!keep.Contains(k)) drop.Add(k);
                foreach (var k in drop)
                {
                    List<object> list;
                    if (Tex.TryGetValue(k, out list)) foreach (var t in list) gfx.Free(t);
                    Tex.Remove(k);
                    Values.Remove(k);
                }
            }
        }

        public void Clear(IGfx gfx) { Prune(new HashSet<string>(), gfx); }
    }

    public sealed class Scene : IDisposable
    {
        sealed class KeyVis
        {
            public KeyElement Key;
            public Baked Idle, Active;
            public object IdleTex, ActiveTex;
            public Anim IdleAnim, ActiveAnim;
            public FaceStyle IdleFace, ActiveFace;
            public TextStyle Text;
            public TextStyle ActiveText; // 누르고 있는 동안 (null = Text 그대로)
            public bool HasText;
            public bool IsStat;
            public int ElemKind;          // 0 키, 1 통계 칸, 4 그래프, 5 노브 (편집 화면 종류)
            public GraphState Graph;
            public KnobState Knob;
            public CursorState Cursor;
            // 그룹 그림자: 그림자만 따로 (그룹 요소들의 그림자를 먼저 다 그리고 면을 그 위에)
            public Baked IdleShadow, ActiveShadow;
            public object IdleShadowTex, ActiveShadowTex;
            public RGBA KnobIdleInd, KnobActiveInd;
            public string StatType; public int Info = -1; public string LastInfo; public RGBA? FullColor; public ValueColor VColor; public BarSpec Bar; public Baked BarBaked; public object BarTex, BarPlain; public bool PlayOnly; // Info: 게임 정보 칸이면 그 번호
            public string Label;          // 표시할 이름 (키: 표시명, 칸: KPS/Total…)
            public CounterSettings Counter, ActiveCounter; // ActiveCounter: 누르고 있는 동안 (null = 그대로)
            public int LastCount = -1;
            public bool NotePressed; // 노트용 눌림 (키 표시 지연과 상관없이 바로)
            public int TextCount = int.MinValue; public string CountText; // 숫자 글자는 바뀔 때만 만들어요
            public double PopStart = -10;
            public bool Pressed;
            // 판정 색 (JudgeHook): 이번에 누른 시각보다 뒤에 온 판정이면 그 색으로
            public object[] JudgeTex; public Baked[] JudgeBaked; public int JudgeKind = -1; public double JudgeAt = -10, DownAt;
            public float AnimAmt, AnimSec;            // 누를 때 작아졌다 돌아오기: 강도 (0.1 = 10% 작게, 음수 = 크게), 걸리는 시간
            public double AnimAt = -10; public float AnimFrom; // 누른 시각, 그때 이미 줄어 있던 정도 (연타)
            public TrackGeom Track;
            public NoteStyle Note;
            public TrackTextures TrackTex;
            public object BodyTex, BodyCapTex, BorderCapTex, GlowTex, GlowCapTex;
            public object BodyCapFlipTex, BorderCapFlipTex, GlowCapFlipTex; // 가까운 끝용 (위아래 뒤집음)
            public NoteRamp BodyRamp, GlowRamp; // 기울어진 그라데이션일 때만
            public NoteLane Lane;
            public NoteImage NoteImg; public object NoteImgTex; public Anim NoteImgAnim; // 노트에 넣은 이미지 (없으면 null)
            public QuadMesh NoteMesh; public List<KeyValuePair<float, float>> Raws; // 이번 프레임의 노트 이미지 모양, 자르지 않은 노트 구간
            public NoteLane Demo; // 편집 창 미리보기용 가짜 노트
            public readonly List<KeyValuePair<float, float>> Spans = new List<KeyValuePair<float, float>>();
        }

        readonly IGfx gfx;
        readonly List<KeyVis> keys = new List<KeyVis>();
        readonly List<KeyVis> drawOrder = new List<KeyVis>();
        readonly Dictionary<string, List<KeyVis>> byLabel = new Dictionary<string, List<KeyVis>>();
        readonly Dictionary<string, int> held = new Dictionary<string, int>();     // 키 모양·카운터용 (지연 반영)
        readonly Dictionary<string, int> heldN = new Dictionary<string, int>();    // 노트·소리용 (바로)
        readonly Queue<InputEvent> delayed = new Queue<InputEvent>();
        readonly List<KeyVis> touched = new List<KeyVis>();

        double KeyDelay { get { return NoteCfg.KeyDisplayDelayMs / 1000.0; } }
        readonly HashSet<object> ownedTex = new HashSet<object>();
        readonly BakeCache cache;
        readonly bool ownsCache;
        /// <summary>이 장면이 쓰는 캐시 키 (Prune에 넘겨요).</summary>
        public readonly HashSet<string> UsedKeys = new HashSet<string>();
        [ThreadStatic] static List<object> texSink;   // 굽는 중에 만든 텍스처가 들어갈 곳 (스레드마다)
        [ThreadStatic] static List<Canvas> canvasSink;

        static readonly int[] NoGrow = new int[4];

        sealed class SpriteVis
        {
            public SpriteRuntime Rt;
            public float Alpha = 1;          // 이미지 투명도
            public KeyVis Host; public string Show; // 붙은 키 (attachKey): 키의 누르는 애니메이션을 같이 해요. Show: held 누를 때만, idle 안 누를 때만
            public int[] Grow;               // 외곽선·그림자가 이미지 밖으로 나가는 만큼 (왼·위·오른·아래 px)
            public Dictionary<string, float[]> Pad; // 텍스처가 이미지 상자보다 큰 만큼 (왼·위·오른·아래 px)
            public readonly Dictionary<string, object> Tex = new Dictionary<string, object>();
            public readonly Dictionary<string, Anim> Anims = new Dictionary<string, Anim>();
        }

        // 그리는 순서: zIndex 오름차순, 같으면 키 → 통계 칸 → 스프라이트, 그 안에서는 배열 순서
        sealed class Elem
        {
            public float Z;
            public int Kind, Order;
            public string Group;       // 그림자를 같이 쓰는 그룹 (없으면 null)
            public KeyVis Key;
            public SpriteVis Sprite;
            public CamVis Cam;
            public Dictionary<string, object> Raw; public float[] Was, Now; public bool Moved, Gone; // 프리셋의 원본, 구울 때 상자, 지금 상자 (Live)
        }

        /// <summary>캠 (camPositions[tab][i], 이 모드 전용). 실제 영상 텍스처는 그리는 쪽이 Device로 찾아요.</summary>
        public sealed class CamVis
        {
            public int Order;
            public float X, Y, W, H, Rotation, Z;
            public CamRef Ref;
            public float CropL, CropR, CropT, CropB; // 0~0.9 (비율)
            public bool FlipX, FlipY;
            public float Radius, BorderW;            // 라운딩·외곽선 (px)
            public float Alpha = 1;                  // 전체 불투명도
            public RGBA BorderColor = RGBA.White;
            public Gradient BorderGradient;          // 있으면 외곽선을 그라데이션으로
            public ShadowSpec Shadow;
            public CamPart ShadowOnly, BodyOnly;
            public object DrawCache;                 // 그리는 쪽이 계산해 둔 모양
            public Dictionary<string, object> Raw;
        }

        /// <summary>캠 일부만 그리기 (그룹 그림자): Part 1 그림자만, 2 그림자 빼고.</summary>
        public sealed class CamPart { public CamVis Cam; public int Part; }

        readonly List<CamVis> cams = new List<CamVis>();
        /// <summary>이 장면이 쓰는 캠 장치 이름 ("" = 기본 캠).</summary>
        public readonly List<string> CamDevices = new List<string>();
        /// <summary>이 장면이 쓰는 영상 파일들.</summary>
        public readonly List<CamRef> Videos = new List<CamRef>();

        readonly List<Elem> elems = new List<Elem>();
        readonly List<SpriteVis> sprites = new List<SpriteVis>();
        readonly List<KeyVis> statVis = new List<KeyVis>();
        readonly List<KeyVis> graphVis = new List<KeyVis>();
        double graphNow;
        readonly List<KeyVis> knobVis = new List<KeyVis>();

        /// <summary>축 입력 (회전 수). 이 축에 묶인 노브를 돌려요.</summary>
        public void Axis(string axisId, double revs, double now)
        {
            for (int i = 0; i < knobVis.Count; i++)
            {
                var kn = knobVis[i].Knob;
                if (kn.AxisId == axisId) kn.Add(revs, now);
            }
        }

        readonly List<KeyVis> cursorVis = new List<KeyVis>();

        /// <summary>커서 표본: dx·dy = 움직인 양(화면 px), u·v = 모니터 안 비율.</summary>
        public void Pointer(float dx, float dy, float u, float v, double now)
        {
            for (int i = 0; i < cursorVis.Count; i++) cursorVis[i].Cursor.Sample(dx, dy, u, v, now);
        }

        public bool HasCursors { get { return cursorVis.Count > 0; } }

        /// <summary>이 장면에 노브가 있는지 (휠 읽기용).</summary>
        public bool HasKnobs { get { return knobVis.Count > 0; } }
        readonly HashSet<string> pressedIds = new HashSet<string>();

        sealed class FaceBake
        {
            public FaceStyle IdleFace, ActiveFace; public Baked Idle, Active; public object IdleTex, ActiveTex;
            public Anim IdleAnim, ActiveAnim;
        }

        /// <summary>움직이는 이미지: 프레임별 텍스처 + 시간.</summary>
        sealed class Anim
        {
            public object[] Tex; public int[] Delays; public int Total;
            int[] ends; // 프레임마다 끝나는 시각 (ms)
            public object At(double now)
            {
                if (Tex.Length <= 1 || Total <= 0) return Tex[0];
                if (ends == null) { var e = new int[Delays.Length]; int sum = 0; for (int i = 0; i < e.Length; i++) { sum += Delays[i]; e[i] = sum; } ends = e; }
                double t = now * 1000.0 % Total; if (t < 0) t += Total;
                int lo = 0, hi = ends.Length - 1;
                while (lo < hi) { int m = (lo + hi) >> 1; if (t < ends[m]) hi = m; else lo = m + 1; }
                return Tex[lo];
            }
        }

        /// <summary>키 모양을 굽고 (이미지가 움직이면 프레임마다) 올려요.</summary>
        void BakeFace(FaceStyle face, KeyElement k, Img img, out Baked baked, out object tex, out Anim anim) { BakeFace(face, k, img, out baked, out tex, out anim, 0); }

        void BakeFace(FaceStyle face, KeyElement k, Img img, out Baked baked, out object tex, out Anim anim, int part)
        {
            anim = null;
            baked = KeyBaker.Bake(face, k.W, k.H, FaceScale(face, k, img), img, part);
            tex = baked != null ? Up(baked.Canvas) : null;
            if (baked == null || img == null || !img.Animated) return;
            anim = new Anim { Tex = new object[img.Frames.Length], Delays = img.Delays, Total = img.TotalMs };
            anim.Tex[0] = tex;
            var made = UpMany(img.Frames.Length - 1, i =>
            {
                var b = KeyBaker.Bake(face, k.W, k.H, Scale, img.Frames[i + 1], part);
                img.Frames[i + 1].Unfit(); // 프레임마다 쌓이지 않게
                return b != null ? b.Canvas : null;
            });
            for (int i = 1; i < img.Frames.Length; i++) anim.Tex[i] = made[i - 1] ?? tex;
        }

        /// <summary>프레임 여러 장을 동시에 만들어 올려요. (굽는 중 = texSink가 있을 때만 불러요)</summary>
        object[] UpMany(int n, Func<int, Canvas> make)
        {
            var res = new object[n];
            var sink = texSink;
            var jobs = new List<Action>();
            for (int i = 0; i < n; i++)
            {
                int k = i;
                jobs.Add(() =>
                {
                    var c = make(k);
                    if (c == null) return;
                    var t = gfx.Upload(c);
                    c.Release();
                    res[k] = t;
                    lock (sink) sink.Add(t);
                });
            }
            Work.Run(jobs);
            return res;
        }

        sealed class TrackBake { public TrackTextures Tex; public object Body, BodyCap, BorderCap, Glow, GlowCap, BodyCapFlip, BorderCapFlip, GlowCapFlip; }

        // 모양이 같은 키·트랙은 텍스처를 한 번만 구워요
        static readonly HashSet<string> NotFaceKeys = new HashSet<string> {
            "info", "fullColor", "valueColor", "playOnly", "barOn", "barColor", "barGradient", "barDir", "barWhole", "judgeColor", "judgeOpacity", "dx", "dy", "id", "count", "pressAnim", "pressAnimMs", "zIndex", "displayText", "activeDisplayText", "activeFontSize", "activeFontWeight", "activeFontBold", "activeFontItalic", "activeFontUnderline", "activeFontStrikethrough", "activeFontFamily", "activeTextShadow", "textOutline", "activeTextOutline", "counter", "className", "hidden", "layerLocked", "layerName", "groupId", "rotation",
            "soundEnabled", "soundPath", "soundVolume", "fontSize", "fontColor", "activeFontColor", "fontGradient",
            "activeFontGradient", "fontWeight", "fontBold", "fontItalic", "fontUnderline", "fontStrikethrough", "fontFamily", "textShadow" };

        static string StyleKey(Dictionary<string, object> raw, bool notes)
        {
            var keys = new List<string>();
            foreach (var kv in raw)
            {
                bool isNote = kv.Key.StartsWith("note");
                if (notes ? !isNote || kv.Key.StartsWith("noteImage") : (isNote || NotFaceKeys.Contains(kv.Key))) continue; // 노트 이미지는 따로 구워요
                keys.Add(kv.Key);
            }
            keys.Sort(StringComparer.Ordinal);
            var sb = new System.Text.StringBuilder();
            foreach (var k in keys) sb.Append(k).Append('=').Append(Json.Write(raw[k])).Append(';');
            return sb.ToString();
        }

        object Up(Canvas c)
        {
            var t = gfx.Upload(c);
            if (texSink != null) { texSink.Add(t); canvasSink.Add(c); } else ownedTex.Add(t);
            return t;
        }

        sealed class Pending { public string Key; public Func<object> Make; public object Value; }
        readonly Dictionary<string, Pending> pendingByKey = new Dictionary<string, Pending>();
        readonly List<Pending> pendingJobs = new List<Pending>();
        readonly List<Action> applies = new List<Action>();

        /// <summary>
        /// 캐시에 있으면 그걸로, 없으면 굽기 목록에 넣어요. RunJobs()가 여러 스레드로 한꺼번에 굽고
        /// 결과를 apply에 넣은 순서대로 넘겨줘요.
        /// </summary>
        void Later<T>(string key, Func<T> make, Action<T> apply) where T : class
        {
            key = Scale.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + key;
            UsedKeys.Add(key);
            Pending p;
            if (!pendingByKey.TryGetValue(key, out p))
            {
                p = new Pending { Key = key, Make = () => make() };
                lock (cache.Gate) cache.Values.TryGetValue(key, out p.Value);
                pendingByKey[key] = p;
                if (p.Value == null) pendingJobs.Add(p);
            }
            applies.Add(() => apply((T)p.Value));
        }

        void RunJobs()
        {
            if (pendingJobs.Count > 0)
            {
                var list = new List<Action>();
                foreach (var x in pendingJobs) { var p = x; list.Add(() => MakeOne(p)); }
                Work.Run(list);
            }
            foreach (var a in applies) a();
            applies.Clear(); pendingJobs.Clear(); pendingByKey.Clear();
        }

        void MakeOne(Pending p)
        {
            var sink = new List<object>();
            var used = new List<Canvas>();
            texSink = sink; canvasSink = used;
            object made;
            try { made = p.Make(); }
            finally { texSink = null; canvasSink = null; }
            foreach (var c in used) c.Release(); // 텍스처로 바꿨으니 큰 픽셀 배열은 놓아줘요
            lock (cache.Gate)
            {
                object v;
                if (cache.Values.TryGetValue(p.Key, out v))
                {
                    foreach (var t in sink) gfx.Free(t); // 다른 작업이 먼저 넣음
                    p.Value = v;
                    return;
                }
                cache.Values[p.Key] = made;
                cache.Tex[p.Key] = sink;
                p.Value = made;
            }
        }

        public readonly Preset Preset;
        public readonly TabLayout Layout;
        public readonly float Scale;
        public bool NotesEnabled = true;
        /// <summary>false면 눌린 키도 기본 모습으로 그려요 (편집 캔버스).</summary>
        public bool PressVisible = true;
        /// <summary>편집 화면에서 눌린 모습으로 보여줄 키 번호 ('눌림 상태'를 고치는 중인 키). null = 없음.</summary>
        public HashSet<int> PreviewPressed;
        /// <summary>편집 화면에서 PreviewPressed의 키를 이 판정 색으로 보여줘요. -1 = 안 함.</summary>
        public int PreviewJudge = -1;
        /// <summary>판정 색을 켠 키가 있는지.</summary>
        public bool HasJudge { get; private set; }
        bool Down(KeyVis v) { return PressVisible ? v.Pressed : PreviewPressed != null && v.ElemKind == 0 && !v.IsStat && PreviewPressed.Contains(v.Key.Index); }
        /// <summary>여러 요소를 같이 끌 때: kind * 1000000 + index.</summary>
        public HashSet<int> OffMany;
        /// <summary>편집 중 드래그: 이 요소를 (OffX, OffY)만큼 옮겨 그려요. OffKind &lt; 0 이면 없음.</summary>
        public int OffKind = -1, OffIndex;
        public float OffX, OffY;
        /// <summary>편집 중 회전 미리보기: (OffCX, OffCY)를 중심으로 OffRot도 더 돌려 그려요.</summary>
        public float OffRot, OffCX, OffCY;
        /// <summary>0보다 크면 프리셋 노트 속도 대신 이 값 (px/초).</summary>
        public float NoteSpeedOverride;
        public bool BackgroundEnabled = true;

        /// <summary>그릴 범위 (원래 px, 트랙·그림자·빛 번짐 포함). 화면 배치에 써요.</summary>
        public float BoundsX, BoundsY, BoundsW, BoundsH;

        public readonly List<string> Warnings = new List<string>();
        public readonly StatsTracker Stats = new StatsTracker();
        /// <summary>키 칸에도 누른 횟수를 보여줄지 (DM Note 설정 '키 카운터 표시', 기본 꺼짐).</summary>
        public bool KeyCountersEnabled;
        /// <summary>게임 정보 칸이 하나라도 있는지 (없으면 게임에서 안 읽어요).</summary>
        public bool HasInfo;
        /// <summary>편집 창에 글자를 적는 동안: 누른 횟수를 안 세요 (적은 횟수가 바로 바뀌지 않게).</summary>
        public bool HoldCounts;
        /// <summary>글자 크기 재기: (글자, 크기px, 굵게) → [너비, 높이] (원래 px). 없으면 어림값.</summary>
        public Func<string, float, bool, string, float[]> Measure;
        readonly HashSet<string> tabKeyNames = new HashSet<string>();
        readonly object whiteTex;

        /// <summary>이 탭의 노트 설정 (전역 + 탭별 덮어쓰기).</summary>
        public NoteSettings NoteCfg;
        float fadePack = float.NaN;
        float FadePack { get { if (float.IsNaN(fadePack)) fadePack = NoteBaker.PackFade(NoteCfg.EffFadeTop, NoteCfg.EffFadeBottom); return fadePack; } }

        public Scene(Preset preset, string tabId, float scale, IGfx gfx) : this(preset, tabId, scale, gfx, null) { }

        /// <summary>이미지만 이 배율까지 세밀하게 (편집 창에서 확대해 볼 때. 원본보다 크게는 안 만들어요). 평소엔 Scale과 같아요.</summary>
        public readonly float Detail;

        /// <summary>이미지 텍스처 크기 한도: 한 변 4096, 넓이는 4K 화면 하나쯤.</summary>
        static float Cap(float w, float h) { float k = Math.Min(1f, Math.Min(4096f / Math.Max(1, w), 4096f / Math.Max(1, h))); return Math.Min(k, (float)Math.Sqrt(9e6 / Math.Max(1.0, (double)w * h))); }

        /// <summary>이미지가 든 면은 세밀함이 다르면 다시 구워요 (없는 면은 그대로 써요).</summary>
        string PicKey(Dictionary<string, object> raw)
        {
            return Detail > Scale && (!string.IsNullOrEmpty(J.Str(raw, "inactiveImage")) || !string.IsNullOrEmpty(J.Str(raw, "activeImage")))
                ? "d" + Detail.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" : "";
        }

        /// <summary>키 면을 구울 배율: 이미지가 있으면 원본 픽셀이 다 보이는 데까지 올려요.</summary>
        float FaceScale(FaceStyle f, KeyElement k, Img img)
        {
            if (Detail <= Scale || img == null || img.Animated || f.Invisible) return Scale;
            float bw = f.Border != null ? f.BorderWidth : 0;
            float s = Math.Min(Detail, ImagePlacement.Compute(f.ImageFit, f.ImageTf, bw, bw, k.W - bw * 2, k.H - bw * 2, img.W, img.H).FullScale(img));
            return Math.Max(Scale, s * Cap(k.W * s, k.H * s));
        }

        public Scene(Preset preset, string tabId, float scale, IGfx gfx, BakeCache sharedCache, float detail = 0)
        {
            this.gfx = gfx;
            cache = sharedCache ?? new BakeCache();
            ownsCache = sharedCache == null;
            Preset = preset;
            var white = new Canvas(4, 4);
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) white.Set(x, y, new PRGBA(1, 1, 1, 1));
            whiteTex = Up(white);
            Scale = Math.Max(0.1f, scale); Detail = Math.Max(Scale, detail);
            Layout = preset.BuildTab(tabId);
            NoteCfg = preset.NotesFor(Layout.TabId);

            // 이미지 풀기: 여러 스레드에서 불러도 한 번만, 내용이 같은 이미지도 한 번만 풀어요
            var decoded = new Dictionary<string, Lazy<Img>>();
            Func<EmbeddedResource, Img> decode = res =>
            {
                if (res == null) return null;
                Lazy<Img> lz;
                string sig = res.Signature;
                lock (decoded)
                    if (!decoded.TryGetValue(sig, out lz))
                        decoded[sig] = lz = new Lazy<Img>(() =>
                        {
                            Img img = null;
                            try { img = gfx.Decode(res.Data, res.Extension); } catch (Exception) { }
                            if (img == null) lock (Warnings) Warnings.Add(Loc.F("이미지를 읽지 못했어요: {0}.{1}", res.Id, res.Extension));
                            lock (cache.Gate) cache.Sizes[sig] = img != null ? new[] { img.W, img.H } : new[] { 0, 0 };
                            return img;
                        });
                return lz.Value;
            };

            var tracks = TrackLayout.Compute(Layout, NoteCfg);
            var trackByKey = new Dictionary<KeyElement, TrackGeom>();
            foreach (var t in tracks) trackByKey[t.Key] = t;

            foreach (var k in Layout.Keys)
            {
                var v = new KeyVis
                {
                    Key = k, AnimAmt = Math.Max(-1f, Math.Min(0.95f, J.Num(k.Raw, "pressAnim", 0) / 100f)),
                    AnimSec = Math.Max(20, Math.Min(5000, J.Num(k.Raw, "pressAnimMs", 150))) / 1000f,
                };
                string fk = PicKey(k.Raw) + "face|" + StyleKey(k.Raw, false) + "|" + k.W + "x" + k.H;
                var kk = k;
                Later(fk, () =>
                {
                    var f = new FaceBake();
                    f.IdleFace = KeyStyle.Resolve(kk, false, preset);
                    f.ActiveFace = KeyStyle.Resolve(kk, true, preset);
                    BakeFace(f.IdleFace, kk, decode(f.IdleFace.Image), out f.Idle, out f.IdleTex, out f.IdleAnim);
                    BakeFace(f.ActiveFace, kk, decode(f.ActiveFace.Image), out f.Active, out f.ActiveTex, out f.ActiveAnim);
                    return f;
                }, fb =>
                {
                    v.Idle = fb.Idle; v.Active = fb.Active;
                    v.IdleTex = fb.IdleTex; v.ActiveTex = fb.ActiveTex;
                    v.IdleAnim = fb.IdleAnim; v.ActiveAnim = fb.ActiveAnim;
                });
                // 글자색은 키마다 다를 수 있어서 따로 정리
                v.IdleFace = KeyStyle.Resolve(k, false, preset);
                v.ActiveFace = KeyStyle.Resolve(k, true, preset);
                v.Text = KeyStyle.ResolveText(k);
                v.ActiveText = KeyStyle.ResolveActiveText(k);
                v.HasText = !string.IsNullOrEmpty(v.Text.Text) && v.Text.Text.Trim().Length > 0;

                TrackGeom tg;
                if (trackByKey.TryGetValue(k, out tg))
                {
                    v.Track = tg;
                    v.Note = NoteStyle.Resolve(k);
                    v.NoteImg = NoteImage.Parse(k.Raw, preset);
                    if (v.NoteImg != null)
                    {
                        v.Note.Bare = !v.NoteImg.Bar && v.NoteImg.Mode != NoteImage.How.One;
                        BakeNoteImage(v, tg, decode);
                    }
                    string tk = "track|" + StyleKey(k.Raw, true) + "|" + tg.Width + "x" + tg.Length + "|" + FadePack + (v.Note.Bare ? "|bare" : "");
                    var note = v.Note;
                    var tgg = tg;
                    Later(tk, () =>
                    {
                        var b = new TrackBake();
                        b.Tex = NoteBaker.Bake(note, tgg.Width, tgg.Length, FadePack, Scale);
                        b.Body = Up(b.Tex.Body);
                        if (b.Tex.BodyCap != null) { b.BodyCap = Up(b.Tex.BodyCap); b.BodyCapFlip = Up(b.Tex.BodyCap.FlippedY()); }
                        if (b.Tex.BorderCap != null) { b.BorderCap = Up(b.Tex.BorderCap); b.BorderCapFlip = Up(b.Tex.BorderCap.FlippedY()); }
                        if (b.Tex.Glow != null) b.Glow = Up(b.Tex.Glow);
                        if (b.Tex.GlowCap != null) { b.GlowCap = Up(b.Tex.GlowCap); b.GlowCapFlip = Up(b.Tex.GlowCap.FlippedY()); }
                        return b;
                    }, tb =>
                    {
                        v.TrackTex = tb.Tex;
                        if (tb.Tex.BodySlant) v.BodyRamp = new NoteRamp { Note = note, W = tgg.Width, H = tgg.Length, Fade = FadePack, P1 = tgg.Width };
                        if (tb.Tex.GlowSlant) v.GlowRamp = new NoteRamp { Note = note, W = tgg.Width, H = tgg.Length, Fade = FadePack, P0 = -tb.Tex.GlowSize, P1 = tgg.Width + tb.Tex.GlowSize, Glow = true };
                        v.BodyTex = tb.Body; v.BodyCapTex = tb.BodyCap; v.BorderCapTex = tb.BorderCap;
                        v.GlowTex = tb.Glow; v.GlowCapTex = tb.GlowCap;
                        v.BodyCapFlipTex = tb.BodyCapFlip; v.BorderCapFlipTex = tb.BorderCapFlip; v.GlowCapFlipTex = tb.GlowCapFlip;
                    });
                    v.Lane = new NoteLane();
                }

                v.Label = v.Text.Text;
                v.Counter = CounterSettings.Parse(J.Raw(k.Raw, "counter"));
                v.ActiveCounter = CounterSettings.ParseActive(J.Raw(k.Raw, "counter"));
                foreach (var name in k.Names) tabKeyNames.Add(name);
                keys.Add(v);
                foreach (var name in k.Names)
                {
                    List<KeyVis> list;
                    if (!byLabel.TryGetValue(name, out list)) byLabel[name] = list = new List<KeyVis>();
                    list.Add(v);
                }
            }

            // KPS·AVG·MAX·Total 칸 (키와 같은 모양 규칙, 눌림 상태 없음)
            var statList = J.Arr(J.Obj(preset.Root, "statPositions"), tabId);
            if (statList != null)
                for (int i = 0; i < statList.Count; i++)
                {
                    var raw = statList[i] as Dictionary<string, object>;
                    if (raw == null || J.Bool(raw, "hidden", false)) continue;
                    var k = new KeyElement
                    {
                        Index = i, Raw = raw, Id = J.Str(raw, "id"),
                        X = J.Num(raw, "dx", 0) - Layout.OffsetX, Y = J.Num(raw, "dy", 0) - Layout.OffsetY,
                        W = J.Num(raw, "width", 60), H = J.Num(raw, "height", 60),
                        Rotation = J.Num(raw, "rotation", 0), Z = J.Num(raw, "zIndex", 0),
                    };
                    if (k.W <= 0 || k.H <= 0) continue;
                    var v = new KeyVis { Key = k, IsStat = true, StatType = J.Str(raw, "statType", "kps"), Info = GameInfoText.KindOf(raw) };
                    if (v.Info >= 0) { HasInfo = true; if (GameInfoText.HasFull(v.Info)) v.FullColor = GameInfoText.FullColor(raw); v.VColor = ValueColor.Parse(raw, v.Info); v.Bar = BarSpec.Parse(raw, v.Info); v.PlayOnly = J.Bool(raw, "playOnly", false); }
                    string fk = PicKey(raw) + "stat|" + StyleKey(raw, false) + "|" + k.W + "x" + k.H;
                    var kk = k;
                    Later(fk, () =>
                    {
                        var f = new FaceBake();
                        f.IdleFace = KeyStyle.Resolve(kk, false, preset);
                        BakeFace(f.IdleFace, kk, decode(f.IdleFace.Image), out f.Idle, out f.IdleTex, out f.IdleAnim);
                        return f;
                    }, fb =>
                    {
                        v.Idle = v.Active = fb.Idle;
                        v.IdleTex = v.ActiveTex = fb.IdleTex;
                        v.IdleAnim = v.ActiveAnim = fb.IdleAnim;
                    });
                    v.IdleFace = v.ActiveFace = KeyStyle.Resolve(k, false, preset);
                    if (v.Bar != null) BakeBar(v);
                    v.Text = KeyStyle.ResolveText(k);
                    string dt = (J.Str(raw, "displayText") ?? "").Trim();
                    v.Label = dt.Length > 0 ? dt : v.Bar != null ? "" : v.Info >= 0 ? GameInfoText.Label(v.Info) : StatsTracker.Label(v.StatType);
                    v.HasText = true;
                    v.Counter = CounterSettings.Parse(J.Raw(raw, "counter"));
                    elems.Add(new Elem { Z = k.Z, Kind = 1, Order = i, Key = v });
                    statVis.Add(v);
                }

            // 그래프 (graphPositions): 바탕은 키와 같은 규칙, 위에 선·막대
            var gpl = J.Arr(J.Obj(preset.Root, "graphPositions"), tabId);
            if (gpl != null)
                for (int i = 0; i < gpl.Count; i++)
                {
                    var raw = gpl[i] as Dictionary<string, object>;
                    if (raw == null || J.Bool(raw, "hidden", false)) continue;
                    var k = new KeyElement
                    {
                        Index = i, Raw = raw, Id = J.Str(raw, "id"),
                        X = J.Num(raw, "dx", 0) - Layout.OffsetX, Y = J.Num(raw, "dy", 0) - Layout.OffsetY,
                        W = J.Num(raw, "width", 120), H = J.Num(raw, "height", 60),
                        Rotation = J.Num(raw, "rotation", 0), Z = J.Num(raw, "zIndex", 0),
                    };
                    if (k.W <= 0 || k.H <= 0) continue;
                    var v = new KeyVis { Key = k, IsStat = true, ElemKind = 4, StatType = "graph", Graph = GraphState.Parse(raw) };
                    string fk = PicKey(raw) + "graph|" + StyleKey(raw, false) + "|" + k.W + "x" + k.H;
                    var kk = k;
                    Later(fk, () =>
                    {
                        var f = new FaceBake();
                        f.IdleFace = KeyStyle.Resolve(kk, false, preset);
                        BakeFace(f.IdleFace, kk, decode(f.IdleFace.Image), out f.Idle, out f.IdleTex, out f.IdleAnim);
                        return f;
                    }, fb =>
                    {
                        v.IdleFace = v.ActiveFace = fb.IdleFace;
                        v.Idle = v.Active = fb.Idle;
                        v.IdleTex = v.ActiveTex = fb.IdleTex;
                        v.IdleAnim = v.ActiveAnim = fb.IdleAnim;
                    });
                    v.Text = KeyStyle.ResolveText(k);
                    v.Label = "";
                    v.HasText = false;
                    elems.Add(new Elem { Z = k.Z, Kind = 4, Order = i, Key = v });
                    graphVis.Add(v);
                }

            // 노브 (knobPositions): 면 전체가 축 값만큼 돌아요. 라운딩이 없으면 동그라미
            var kpl = J.Arr(J.Obj(preset.Root, "knobPositions"), tabId);
            if (kpl != null)
                for (int i = 0; i < kpl.Count; i++)
                {
                    var raw0 = kpl[i] as Dictionary<string, object>;
                    if (raw0 == null || J.Bool(raw0, "hidden", false)) continue;
                    float kw = J.Num(raw0, "width", 60), kh = J.Num(raw0, "height", 60);
                    if (kw <= 0 || kh <= 0) continue;
                    var raw = raw0;
                    if (J.Raw(raw0, "borderRadius") == null)
                    {
                        raw = new Dictionary<string, object>(raw0);
                        raw["borderRadius"] = (double)(Math.Min(kw, kh) / 2f);
                    }
                    var k = new KeyElement
                    {
                        Index = i, Raw = raw, Id = J.Str(raw, "id"),
                        X = J.Num(raw, "dx", 0) - Layout.OffsetX, Y = J.Num(raw, "dy", 0) - Layout.OffsetY,
                        W = kw, H = kh,
                        Rotation = J.Num(raw, "rotation", 0), Z = J.Num(raw, "zIndex", 0),
                    };
                    var v = new KeyVis { Key = k, IsStat = true, ElemKind = 5, StatType = "knob", Knob = KnobState.Parse(raw0) };
                    string fk = PicKey(raw) + "knob|" + StyleKey(raw, false) + "|" + k.W + "x" + k.H;
                    var kk = k;
                    Later(fk, () =>
                    {
                        var f = new FaceBake();
                        f.IdleFace = KeyStyle.Resolve(kk, false, preset);
                        f.ActiveFace = KeyStyle.Resolve(kk, true, preset);
                        BakeFace(f.IdleFace, kk, decode(f.IdleFace.Image), out f.Idle, out f.IdleTex, out f.IdleAnim);
                        BakeFace(f.ActiveFace, kk, decode(f.ActiveFace.Image), out f.Active, out f.ActiveTex, out f.ActiveAnim);
                        return f;
                    }, fb =>
                    {
                        v.IdleFace = fb.IdleFace; v.ActiveFace = fb.ActiveFace;
                        v.Idle = fb.Idle; v.Active = fb.Active;
                        v.IdleTex = fb.IdleTex; v.ActiveTex = fb.ActiveTex;
                        v.IdleAnim = fb.IdleAnim; v.ActiveAnim = fb.ActiveAnim;
                    });
                    v.Text = KeyStyle.ResolveText(k);
                    v.Label = "";
                    // 막대 색: 단색 테두리를 직접 정했으면 그 색, 아니면 글자 기본색
                    string bc = J.Str(raw0, "borderColor"), abc = J.Str(raw0, "activeBorderColor");
                    bool grad = J.Raw(raw0, "borderGradient") != null;
                    v.KnobIdleInd = !grad && !string.IsNullOrEmpty(bc) ? Css.ParseOr(bc, Css.Rgba(237, 238, 242, 0.78f)) : Css.Rgba(237, 238, 242, 0.78f);
                    bool agrad = J.Raw(raw0, "activeBorderGradient") != null || (string.IsNullOrEmpty(abc) && grad);
                    string ac = !string.IsNullOrEmpty(abc) ? abc : bc;
                    v.KnobActiveInd = !agrad && !string.IsNullOrEmpty(ac) ? Css.ParseOr(ac, Css.Rgba(20, 20, 24, 0.9f)) : Css.Rgba(20, 20, 24, 0.9f);
                    elems.Add(new Elem { Z = k.Z, Kind = 5, Order = i, Key = v });
                    knobVis.Add(v);
                }

            // 커서 트래커 (DM Note elementTree → cursorPositions)
            var cul = J.Arr(J.Obj(preset.Root, CursorTree.Map), tabId);
            if (cul != null)
                for (int i = 0; i < cul.Count; i++)
                {
                    var raw = cul[i] as Dictionary<string, object>;
                    if (raw == null || J.Bool(raw, "hidden", false)) continue;
                    var k = new KeyElement
                    {
                        Index = i, Raw = raw, Id = J.Str(raw, "id"),
                        X = J.Num(raw, "dx", 0) - Layout.OffsetX, Y = J.Num(raw, "dy", 0) - Layout.OffsetY,
                        W = J.Num(raw, "width", 120), H = J.Num(raw, "height", 120),
                        Rotation = J.Num(raw, "rotation", 0), Z = J.Num(raw, "zIndex", 0),
                    };
                    if (k.W <= 0 || k.H <= 0) continue;
                    var v = new KeyVis { Key = k, IsStat = true, ElemKind = 6, StatType = "cursor" };
                    string fk = "cursor|" + StyleKey(raw, false) + "|" + k.W + "x" + k.H;
                    var kk = k;
                    Later(fk, () =>
                    {
                        var f = new FaceBake();
                        f.IdleFace = KeyStyle.Resolve(kk, false, preset);
                        BakeFace(f.IdleFace, kk, null, out f.Idle, out f.IdleTex, out f.IdleAnim);
                        return f;
                    }, fb =>
                    {
                        v.IdleFace = v.ActiveFace = fb.IdleFace;
                        v.Idle = v.Active = fb.Idle;
                        v.IdleTex = v.ActiveTex = fb.IdleTex;
                        float cbw = fb.IdleFace != null && fb.IdleFace.Border != null ? fb.IdleFace.BorderWidth : 0;
                        v.Cursor = CursorState.Parse(raw, Math.Max(1, k.W - 2 * cbw), Math.Max(1, k.H - 2 * cbw));
                    });
                    v.Text = KeyStyle.ResolveText(k);
                    v.Label = "";
                    elems.Add(new Elem { Z = k.Z, Kind = 6, Order = i, Key = v });
                    cursorVis.Add(v);
                }

            // 스프라이트
            var spl = J.Arr(J.Obj(preset.Root, "spritePositions"), tabId);
            if (spl != null) MeasureImages(preset, spl, decode);
            if (spl != null)
                for (int i = 0; i < spl.Count; i++)
                {
                    var raw = spl[i] as Dictionary<string, object>;
                    if (raw == null || J.Bool(raw, "hidden", false)) continue;
                    var def = SpriteDef.Parse(raw, i);
                    if (def.W <= 0 || def.H <= 0) continue;
                    KeyVis host = null; string at = J.Str(raw, "attachKey");
                    if (!string.IsNullOrEmpty(at))
                    {
                        host = keys.Find(q => q.Key.Id == at);
                        if (host == null && KeyHidden(preset, tabId, at)) continue; // 붙은 키를 숨기면 같이
                    }
                    def.X -= Layout.OffsetX;
                    def.Y -= Layout.OffsetY;
                    var adj = ImageAdjust.Parse(raw);
                    var sv = new SpriteVis { Rt = new SpriteRuntime(def), Alpha = adj.Alpha, Grow = adj.Around ? adj.Pads(1, 1) : null, Host = host, Show = J.Str(raw, "attachShow") };
                    // 쓰일 수 있는 이미지마다 텍스처 (보이는 크기 × 배율에 맞춤)
                    var targets = new List<SpriteDef.Target> { def.Resolve(new HashSet<string>()) };
                    foreach (var pose in def.Poses)
                    {
                        var hs = new HashSet<string>(pose.Triggers);
                        targets.Add(def.Resolve(hs));
                    }
                    float maxScale = def.MaxScale();
                    foreach (var t in targets)
                    {
                        if (t.Image == null || sv.Tex.ContainsKey(t.Image)) continue;
                        var res = preset.ResolveImage(t.Image);
                        if (res == null) continue;
                        int[] size;
                        lock (cache.Gate) cache.Sizes.TryGetValue(res.Signature, out size);
                        if (size == null || size[0] <= 0) continue;
                        float rx, ry, rw, rh;
                        def.Place(t, out rx, out ry, out rw, out rh);
                        bool moves = res.Extension == "gif" || res.Extension == "webp"; // 여러 장짜리는 크게 안 만들어요 (메모리)
                        float sk = (moves ? Scale : Detail) * maxScale, wantW = rw * sk, wantH = rh * sk;
                        if (!moves) { float cap = Cap(Math.Min(size[0], wantW), Math.Min(size[1], wantH)); wantW = Math.Min(size[0], wantW) * cap; wantH = Math.Min(size[1], wantH) * cap; }
                        int tw = (int)Math.Ceiling(Math.Min(size[0], moves ? Math.Min(2048f, wantW) : wantW) - 0.01f);
                        int th = (int)Math.Ceiling(Math.Min(size[1], moves ? Math.Min(2048f, wantH) : wantH) - 0.01f);
                        if (adj.Radius > 0 || adj.Around)
                        {
                            // 작은 그림도 모서리가 매끈하게: 보이는 크기만큼은 늘려서 구워요
                            tw = Math.Max(tw, (int)Math.Ceiling(Math.Min(2048f, rw * Scale * maxScale)));
                            th = Math.Max(th, (int)Math.Ceiling(Math.Min(2048f, rh * Scale * maxScale)));
                        }
                        tw = Math.Max(1, tw); th = Math.Max(1, th);
                        float radTex = rw > 0 ? adj.Radius * tw / rw : 0;
                        string ck = "spr|" + res.Signature + "|" + tw + "x" + th + adj.Key(radTex);
                        float kx = rw > 0 ? tw / rw : 0, ky = rh > 0 ? th / rh : 0; bool around = adj.Around && kx > 0 && ky > 0;
                        if (around)
                        {
                            var pd = adj.Pads(kx, ky);
                            ck += adj.AroundKey(kx, ky);
                            if (sv.Pad == null) sv.Pad = new Dictionary<string, float[]>();
                            sv.Pad[t.Image] = new[] { pd[0] / kx, pd[1] / ky, pd[2] / kx, pd[3] / ky };
                        }
                        int w0 = tw, h0 = th;
                        Func<Img, Canvas> bake = src =>
                        {
                            var cv0 = src.Resample(w0, h0);
                            if (adj.Bakes) adj.Apply(cv0, radTex);
                            if (around) { var cv1 = adj.Surround(cv0, kx, ky); if (!ReferenceEquals(cv1, cv0)) cv0.Release(); cv0 = cv1; }
                            cv0.Fine = !moves; // 여러 장짜리는 단계별 그림까지 만들면 오래 걸려요
                            return cv0;
                        };
                        string image = t.Image;
                        sv.Tex[image] = null; // 자리 잡기 (같은 이미지를 두 번 안 하게)
                        Later(ck, () =>
                        {
                            var im = decode(res);
                            if (im == null) return new object[] { null };
                            if (!im.Animated) return new object[] { Up(bake(im)) };
                            var a = new Anim { Tex = new object[im.Frames.Length], Delays = im.Delays, Total = im.TotalMs };
                            a.Tex = UpMany(im.Frames.Length, fi => bake(im.Frames[fi]));
                            return new object[] { a.Tex[0], a };
                        }, holder =>
                        {
                            if (holder[0] == null) sv.Tex.Remove(image); else sv.Tex[image] = holder[0];
                            if (holder.Length > 1) sv.Anims[image] = (Anim)holder[1];
                        });
                    }
                    sprites.Add(sv);
                    elems.Add(new Elem { Z = def.Z, Kind = 2, Order = i, Sprite = sv });
                }

            // 캠
            var cpl = J.Arr(J.Obj(preset.Root, "camPositions"), tabId);
            if (cpl != null)
                for (int i = 0; i < cpl.Count; i++)
                {
                    var raw = cpl[i] as Dictionary<string, object>;
                    if (raw == null || J.Bool(raw, "hidden", false)) continue;
                    var cv = new CamVis
                    {
                        Order = i, Raw = raw, Alpha = Math.Max(0, Math.Min(1, J.Num(raw, "opacity", 100) / 100f)),
                        X = J.Num(raw, "dx", 0) - Layout.OffsetX, Y = J.Num(raw, "dy", 0) - Layout.OffsetY,
                        W = J.Num(raw, "width", 320), H = J.Num(raw, "height", 180),
                        Rotation = J.Num(raw, "rotation", 0), Z = J.Num(raw, "zIndex", 0),
                        CropL = Clamp01(J.Num(raw, "cropLeft", 0) / 100f), CropR = Clamp01(J.Num(raw, "cropRight", 0) / 100f),
                        CropT = Clamp01(J.Num(raw, "cropTop", 0) / 100f), CropB = Clamp01(J.Num(raw, "cropBottom", 0) / 100f),
                        FlipX = J.Bool(raw, "flipX", false), FlipY = J.Bool(raw, "flipY", false),
                        Radius = Math.Max(0, J.Num(raw, "radius", 0)), BorderW = Math.Max(0, J.Num(raw, "borderWidth", 0)),
                        BorderColor = Css.ParseOr(J.Str(raw, "borderColor"), RGBA.White),
                    };
                    var cbg = Gradient.Parse(J.Raw(raw, "borderGradient"));
                    if (cbg != null && cbg.Stops.Count >= 2) cv.BorderGradient = cbg;
                    bool shSpec;
                    cv.Shadow = KeyStyle.ParseShadow(J.Raw(raw, "shadow"), out shSpec);
                    if (cv.CropL + cv.CropR > 0.95f) cv.CropR = 0.95f - cv.CropL;
                    if (cv.CropT + cv.CropB > 0.95f) cv.CropB = 0.95f - cv.CropT;
                    if (cv.W <= 0 || cv.H <= 0) continue;
                    cv.Ref = CamRef.From(raw);
                    if (cv.Ref.Video || cv.Ref.Screen)
                    {
                        cv.Ref.BoxW = cv.W * Scale; cv.Ref.BoxH = cv.H * Scale;
                        cv.Ref.CropW = 1 - cv.CropL - cv.CropR; cv.Ref.CropH = 1 - cv.CropT - cv.CropB;
                        if (cv.Ref.Video) Videos.Add(cv.Ref);
                    }
                    else if (!CamDevices.Contains(cv.Ref.Device)) CamDevices.Add(cv.Ref.Device);
                    cams.Add(cv);
                    elems.Add(new Elem { Z = cv.Z, Kind = 3, Order = i, Cam = cv });
                }

            drawOrder.AddRange(keys);
            // zIndex 오름차순, 같으면 배열 순서 (안정 정렬)
            var idx = new Dictionary<KeyVis, int>();
            for (int i = 0; i < drawOrder.Count; i++) idx[drawOrder[i]] = i;
            drawOrder.Sort((a, b) =>
            {
                int c = a.Key.Z.CompareTo(b.Key.Z);
                return c != 0 ? c : idx[a].CompareTo(idx[b]);
            });
            foreach (var v in keys) elems.Add(new Elem { Z = v.Key.Z, Kind = 0, Order = v.Key.Index, Key = v });
            elems.Sort((a, b) =>
            {
                int c = a.Z.CompareTo(b.Z);
                if (c != 0) return c;
                c = a.Kind.CompareTo(b.Kind);
                return c != 0 ? c : a.Order.CompareTo(b.Order);
            });
            LinkLive(tabId);

            RunJobs();
            SetupGroupShadows(preset, decode);
            // 판정 색을 켠 키: 판정마다 눌린 모양을 색만 바꿔 더 구워 둬요
            foreach (var el in elems) if (el.Key != null && el.Kind == 0 && KeyStyle.JudgeOn(el.Key.Key.Raw)) { HasJudge = true; BakeJudge(el.Key, el.Group != null, decode); }
            RunJobs();
            ComputeBounds();
        }

        /// <summary>스프라이트가 쓰는 이미지 중 크기를 모르는 것을 여러 스레드로 미리 풀어요.</summary>
        void MeasureImages(Preset preset, List<object> sprites, Func<EmbeddedResource, Img> decode)
        {
            var seen = new HashSet<string>();
            var jobs = new List<Action>();
            foreach (var o in sprites)
            {
                var raw = o as Dictionary<string, object>;
                if (raw == null || J.Bool(raw, "hidden", false)) continue;
                var refs = new List<string> { J.Str(raw, "baseImage") };
                var poses = J.Arr(raw, "poses");
                if (poses != null) foreach (var p in poses) refs.Add(J.Str(p, "imageOverride"));
                foreach (var rf in refs)
                {
                    if (string.IsNullOrEmpty(rf) || !seen.Add(rf)) continue;
                    var res = preset.ResolveImage(rf);
                    if (res == null) continue;
                    jobs.Add(() =>
                    {
                        bool known;
                        lock (cache.Gate) known = cache.Sizes.ContainsKey(res.Signature);
                        if (!known) decode(res);
                    });
                }
            }
            if (jobs.Count > 0) Work.Run(jobs);
        }

        readonly Dictionary<string, List<Elem>> groupMembers = new Dictionary<string, List<Elem>>();
        readonly HashSet<string> groupShadowDone = new HashSet<string>();

        /// <summary>그룹 요소 하나의 그림자만.</summary>
        void AddShadowOnly(Elem el, double now, List<DrawCmd> cmds)
        {
            if (el.Cam != null)
            {
                if (el.Cam.Shadow == null) return;
                AddCam(el.Cam, cmds, el.Cam.ShadowOnly);
                return;
            }
            var v = el.Key;
            if (v == null || v.PlayOnly && PressVisible && !StatsTracker.Info.Playing) return;
            var k = v.Key;
            bool pr; float rot = k.Rotation;
            if (v.Knob != null)
            {
                pr = PressVisible && v.Knob.Active(now);
                if (PressVisible) rot += (float)(v.Knob.Angle(now) % 360.0);
            }
            else pr = Down(v);
            var b = pr ? v.ActiveShadow : v.IdleShadow;
            var tex = pr ? v.ActiveShadowTex : v.IdleShadowTex;
            if (b == null || tex == null) return;
            cmds.Add(Tex(tex, k.X - b.PadX, k.Y - b.PadY, b.DrawW, b.DrawH, RGBA.White, rot, k.X + k.W / 2f, k.Y + k.H / 2f));
        }

        /// <summary>편집 중 끌기·회전 미리보기 오프셋 (그 요소가 끌리고 있으면).</summary>
        /// <summary>편집 창 미리보기: 이 시각에 PreviewAnimKeys의 키를 누른 것처럼 움직여요.</summary>
        public double PreviewAnimAt = -10;
        public HashSet<int> PreviewAnimKeys;

        /// <summary>0 → 1 → 0. 앞 1/3은 빠르게 눌리고, 나머지는 부드럽게 돌아와요. 연타하면 지금 크기에서 이어져요.</summary>
        static float PressCurve(double at, float from, float sec, double now)
        {
            float x = (float)((now - at) / sec);
            if (x < 0 || x >= 1) return 0;
            const float D = 0.35f;
            if (x < D) { float a = 1 - x / D; return 1 + (from - 1) * a * a; }
            float b = (x - D) / (1 - D);
            return 1 - b * b * (3 - 2 * b);
        }
        static float PressCurve(KeyVis v, double now) { return PressCurve(v.AnimAt, v.AnimFrom, v.AnimSec, now); }

        /// <summary>누를 때 움직임: 이 키가 방금 넣은 그리기 명령을 키 가운데 기준으로 줄이거나 키워요.</summary>
        void PressScale(Elem el, double now, int before, List<DrawCmd> cmds)
        {
            var v = el.Key ?? (el.Sprite != null ? el.Sprite.Host : null);
            if (v == null || v.AnimAmt == 0) return;
            float p = PressVisible ? PressCurve(v, now) : PreviewAnimKeys != null && PreviewAnimKeys.Contains(v.Key.Index) ? PressCurve(PreviewAnimAt, 0, v.AnimSec, now) : 0;
            if (p == 0) return;
            float f = 1 - v.AnimAmt * p;
            var k = v.Key; float cx = k.X + k.W / 2f, cy = k.Y + k.H / 2f;
            for (int i = before; i < cmds.Count; i++)
            {
                var c = cmds[i];
                if (c.Affine)
                {
                    c.A *= f; c.B *= f; c.C *= f; c.D *= f;
                    c.E = cx + (c.E - cx) * f; c.F = cy + (c.F - cy) * f;
                }
                else if (c.Kind == CmdKind.Text)
                {
                    // 글자는 크기를 바꾸지 않고 그림 배율로 (글꼴을 다시 굽지 않게). 키 밖의 카운터는 그대로
                    float mx = c.X + c.W / 2, my = c.Y + c.H / 2;
                    if (mx < k.X || my < k.Y || mx > k.X + k.W || my > k.Y + k.H) continue;
                    c.X += (cx - mx) * (1 - f); c.Y += (cy - my) * (1 - f);
                    c.TextScale = (c.TextScale > 0 ? c.TextScale : 1) * f;
                }
                else { c.X = cx + (c.X - cx) * f; c.Y = cy + (c.Y - cy) * f; c.W *= f; c.H *= f; }
                cmds[i] = c;
            }
        }

        /// <summary>편집 창 크기 조절 미리보기: 고른 요소들을 상자 From에서 To로 늘려 그려요 (놓은 뒤 새로 구울 때까지). 장면 좌표.</summary>
        public bool Stretch; public float FromX, FromY, FromW, FromH, ToX, ToY, ToW, ToH;

        static void BuiltBox(Elem el, out float x, out float y, out float w, out float h, out float rot)
        {
            if (el.Sprite != null) { var d = el.Sprite.Rt.Def; x = d.X; y = d.Y; w = d.W; h = d.H; rot = d.Rotation; }
            else if (el.Cam != null) { var c = el.Cam; x = c.X; y = c.Y; w = c.W; h = c.H; rot = c.Rotation; }
            else { var k = el.Key.Key; x = k.X; y = k.Y; w = k.W; h = k.H; rot = k.Rotation; }
        }

        // ── 편집 창: 구운 뒤에 값이 바뀐 요소는 지금 값 자리에 ──

        /// <summary>
        /// 켜면 요소를 프리셋의 지금 위치·크기·회전에 맞춰 그려요. 고칠 때마다 다시 굽는 데 시간이 걸려서,
        /// 그동안 (방향키를 누르고 있거나 잇달아 끌 때) 그림이 옛 자리에 남아 테두리와 어긋나지 않게.
        /// </summary>
        public bool Live;
        /// <summary>지금 값이 구운 것과 다른 요소가 있는지 (마지막으로 그렸을 때).</summary>
        public bool LiveMoved { get; private set; }
        readonly Dictionary<KeyElement, Elem> elemOf = new Dictionary<KeyElement, Elem>();
        static readonly string[] KindMaps = { "keyPositions", "statPositions", "spritePositions", "camPositions", "graphPositions", "knobPositions", "cursorPositions" };

        static float[] RawBox(Dictionary<string, object> r) { return new[] { J.Num(r, "dx", 0), J.Num(r, "dy", 0), J.Num(r, "width", 60), J.Num(r, "height", 60), J.Num(r, "rotation", 0) }; }

        void LinkLive(string tab)
        {
            foreach (var el in elems)
            {
                if (el.Key != null) elemOf[el.Key.Key] = el;
                var arr = J.Arr(J.Obj(Preset.Root, KindMaps[el.Kind]), tab);
                el.Raw = arr != null && el.Order < arr.Count ? arr[el.Order] as Dictionary<string, object> : null;
                if (el.Raw != null) { el.Was = RawBox(el.Raw); el.Now = (float[])el.Was.Clone(); }
            }
        }

        /// <summary>목록이 바뀐 뒤 (지우기, 되돌리기로 객체가 새로 생김): 같은 id끼리 다시 잇고, 없어진 요소는 바로 안 보이게. 아직 안 구운 새 요소가 있으면 true.</summary>
        public bool Relink()
        {
            var by = new Dictionary<string, Dictionary<string, object>>(); var all = new HashSet<object>();
            foreach (var m in KindMaps)
            {
                var arr = J.Arr(J.Obj(Preset.Root, m), Layout.TabId);
                if (arr != null) foreach (var o in arr) { all.Add(o); string id = J.Str(o, "id"); if (!string.IsNullOrEmpty(id)) by[m + id] = o as Dictionary<string, object>; }
            }
            foreach (var el in elems)
            {
                if (el.Raw == null) continue;
                Dictionary<string, object> r; string id = J.Str(el.Raw, "id");
                el.Gone = false;
                if (all.Contains(el.Raw)) continue;
                if (!string.IsNullOrEmpty(id)) { if (by.TryGetValue(KindMaps[el.Kind] + id, out r) && r != null) el.Raw = r; else el.Gone = true; continue; }
                var list = J.Arr(J.Obj(Preset.Root, KindMaps[el.Kind]), Layout.TabId); // id가 없는 요소는 순서로
                r = list != null && el.Order < list.Count ? list[el.Order] as Dictionary<string, object> : null;
                if (r != null) el.Raw = r; else el.Gone = true;
            }
            foreach (var el in elems) if (el.Raw != null && !el.Gone) all.Remove(el.Raw);
            foreach (var o in all) if (!J.Bool(o, "hidden", false)) return true;
            return false;
        }

        void ReadLive()
        {
            LiveMoved = false;
            for (int i = 0; i < elems.Count; i++)
            {
                var el = elems[i];
                if (el.Raw == null) continue;
                float[] w = el.Was, n = el.Now;
                n[0] = J.Num(el.Raw, "dx", 0); n[1] = J.Num(el.Raw, "dy", 0); n[2] = J.Num(el.Raw, "width", 60); n[3] = J.Num(el.Raw, "height", 60); n[4] = J.Num(el.Raw, "rotation", 0);
                el.Moved = Live && (n[0] != w[0] || n[1] != w[1] || n[2] != w[2] || n[3] != w[3] || n[4] != w[4]);
                LiveMoved |= el.Moved;
            }
        }

        static void BoxOf(Elem el, out float x, out float y, out float w, out float h, out float rot)
        {
            BuiltBox(el, out x, out y, out w, out h, out rot);
            if (!el.Moved) return;
            float[] a = el.Was, b = el.Now;
            x += b[0] - a[0]; y += b[1] - a[1]; rot += b[4] - a[4];
            if (a[2] > 0.01f) w *= Math.Max(0.01f, b[2]) / a[2];
            if (a[3] > 0.01f) h *= Math.Max(0.01f, b[3]) / a[3];
        }

        void MoveLive(Elem el, int before, List<DrawCmd> cmds)
        {
            float x, y, w, h, r, X, Y, W, H, R;
            BuiltBox(el, out x, out y, out w, out h, out r); BoxOf(el, out X, out Y, out W, out H, out R);
            float nx = X + W / 2, ny = Y + H / 2, sx = w > 0.01f ? W / w : 1, sy = h > 0.01f ? H / h : 1;
            for (int i = before; i < cmds.Count; i++)
            {
                var c = cmds[i];
                StretchCmd(ref c, x + w / 2, y + h / 2, nx, ny, sx, sy, r);
                if (R != r) RotateCmd(ref c, R - r, nx, ny);
                cmds[i] = c;
            }
        }

        /// <summary>끄는 중에 장면이 새로 바뀌면 끌던 모습을 이어받아요.</summary>
        public void CopyOff(Scene o)
        {
            OffKind = o.OffKind; OffIndex = o.OffIndex; OffMany = o.OffMany; OffX = o.OffX; OffY = o.OffY; OffRot = o.OffRot; Stretch = o.Stretch;
            float dx = o.Layout.OffsetX - Layout.OffsetX, dy = o.Layout.OffsetY - Layout.OffsetY;
            OffCX = o.OffCX + dx; OffCY = o.OffCY + dy;
            FromX = o.FromX + dx; FromY = o.FromY + dy; FromW = o.FromW; FromH = o.FromH; ToX = o.ToX + dx; ToY = o.ToY + dy; ToW = o.ToW; ToH = o.ToH;
        }

        void StretchElem(Elem el, KeyElement host, int before, List<DrawCmd> cmds)
        {
            if (FromW <= 0.01f || FromH <= 0.01f) return;
            float x, y, w, h, rot, sx = ToW / FromW, sy = ToH / FromH;
            BoxOf(el, out x, out y, out w, out h, out rot);
            float cx = x + w / 2, cy = y + h / 2, nx = ToX + (cx - FromX) * sx, ny = ToY + (cy - FromY) * sy;
            if (host != null)
            {
                // 키에 붙은 그림: 자리는 키를 따라가고 크기는 덜 바뀐 쪽만큼 (편집 창 FollowHosts와 같이)
                float hr; Elem he; if (!elemOf.TryGetValue(host, out he)) return; BoxOf(he, out x, out y, out w, out h, out hr);
                float hx = x + w / 2, hy = y + h / 2; double a = hr * Math.PI / 180; float cs = (float)Math.Cos(a), sn = (float)Math.Sin(a);
                float dx = cx - hx, dy = cy - hy, lx = (dx * cs + dy * sn) * sx, ly = (-dx * sn + dy * cs) * sy;
                nx = ToX + (hx - FromX) * sx + lx * cs - ly * sn; ny = ToY + (hy - FromY) * sy + lx * sn + ly * cs;
                sx = sy = Math.Abs(sx - 1) < Math.Abs(sy - 1) ? sx : sy;
            }
            for (int i = before; i < cmds.Count; i++) { var c = cmds[i]; StretchCmd(ref c, cx, cy, nx, ny, sx, sy, rot); cmds[i] = c; }
        }

        /// <summary>요소 가운데 (cx, cy) → (nx, ny), 요소의 가로·세로 방향으로 sx·sy배. 글자·그래프 선은 크기 그대로 자리만.</summary>
        static void StretchCmd(ref DrawCmd c, float cx, float cy, float nx, float ny, float sx, float sy, float rot)
        {
            if (c.Affine)
            {
                double r = rot * Math.PI / 180; float cs = (float)Math.Cos(r), sn = (float)Math.Sin(r);
                float a = sx * cs * cs + sy * sn * sn, b = (sx - sy) * cs * sn, d = sx * sn * sn + sy * cs * cs;
                float A = c.A, B = c.B, C = c.C, D = c.D, ex = c.E - cx, fy = c.F - cy;
                c.A = a * A + b * C; c.B = a * B + b * D; c.C = b * A + d * C; c.D = b * B + d * D;
                c.E = nx + a * ex + b * fy; c.F = ny + b * ex + d * fy;
                return;
            }
            float mx = nx + (c.X + c.W / 2 - cx) * sx, my = ny + (c.Y + c.H / 2 - cy) * sy;
            if (c.Kind != CmdKind.Text && !(c.Extra is TriMesh) && !(c.Extra is QuadMesh)) { c.W *= sx; c.H *= sy; }
            c.X = mx - c.W / 2; c.Y = my - c.H / 2;
            c.PivotX = nx + (c.PivotX - cx) * sx; c.PivotY = ny + (c.PivotY - cy) * sy;
        }

        void ApplyOff(Elem el, int before, List<DrawCmd> cmds)
        {
            if (el.Gone && Live) { cmds.RemoveRange(before, cmds.Count - before); return; }
            if (el.Moved) MoveLive(el, before, cmds);
            if (OffKind < 0 && OffMany == null) return;
            KeyElement by = null;
            int kind, idx; IdOf(el, out kind, out idx);
            if (!((kind == OffKind && idx == OffIndex) || (OffMany != null && OffMany.Contains(kind * 1000000 + idx))))
            {
                // 키를 끌면 붙은 것도 같이
                var host = el.Sprite != null ? el.Sprite.Host : null;
                if (host == null || !(OffKind == 0 && OffIndex == host.Key.Index || OffMany != null && OffMany.Contains(host.Key.Index))) return;
                by = host.Key;
            }
            if (Stretch) { StretchElem(el, by, before, cmds); return; }
            for (int i = before; i < cmds.Count; i++)
            {
                var c = cmds[i];
                if (c.Affine) { c.E += OffX; c.F += OffY; }
                else { c.X += OffX; c.Y += OffY; c.PivotX += OffX; c.PivotY += OffY; }
                if (OffRot != 0) RotateCmd(ref c, OffRot, OffCX, OffCY);
                cmds[i] = c;
            }
        }

        sealed class SplitBake { public Baked Body, Shadow; public object BodyTex, ShadowTex; public Anim BodyAnim; }

        /// <summary>
        /// 레이어 그룹(layerGroups[탭] + 요소 groupId)으로 묶인 요소들은 그림자를 그룹 바깥에만:
        /// 그림자를 따로 구워 두고, 그리는 쪽이 그룹 그림자를 먼저 다 그린 뒤 면을 그 위에 그려요.
        /// </summary>
        void SetupGroupShadows(Preset preset, Func<EmbeddedResource, Img> decode)
        {
            var defs = J.Arr(J.Obj(preset.Root, "layerGroups"), Layout.TabId);
            if (defs == null || defs.Count == 0) return;
            var ids = new HashSet<string>();
            foreach (var d in defs) { string id = J.Str(d, "id"); if (!string.IsNullOrEmpty(id)) ids.Add(id); }
            var count = new Dictionary<string, int>();
            foreach (var el in elems)
            {
                var raw = el.Key != null ? el.Key.Key.Raw : el.Cam != null ? el.Cam.Raw : null;
                string g = J.Str(raw, "groupId");
                if (string.IsNullOrEmpty(g) || !ids.Contains(g)) continue;
                el.Group = g;
                int n; count.TryGetValue(g, out n); count[g] = n + 1;
            }
            foreach (var el in elems)
            {
                if (el.Group == null) continue;
                if (count[el.Group] < 2) { el.Group = null; continue; }
                List<Elem> gl;
                if (!groupMembers.TryGetValue(el.Group, out gl)) groupMembers[el.Group] = gl = new List<Elem>();
                gl.Add(el);
                if (el.Cam != null)
                {
                    el.Cam.ShadowOnly = new CamPart { Cam = el.Cam, Part = 1 };
                    el.Cam.BodyOnly = new CamPart { Cam = el.Cam, Part = 2 };
                    continue;
                }
                var v = el.Key;
                if (v == null) continue;
                bool same = ReferenceEquals(v.IdleFace, v.ActiveFace);
                SplitState(v, false, decode);
                if (same) applies.Add(() => { v.Active = v.Idle; v.ActiveTex = v.IdleTex; v.ActiveAnim = v.IdleAnim; v.ActiveShadow = v.IdleShadow; v.ActiveShadowTex = v.IdleShadowTex; });
                else SplitState(v, true, decode);
            }
        }

        void SplitState(KeyVis v, bool active, Func<EmbeddedResource, Img> decode)
        {
            var face = active ? v.ActiveFace : v.IdleFace;
            if (face == null || face.Shadow == null || face.Invisible) return;
            var k = v.Key;
            string key = PicKey(k.Raw) + "split|" + v.ElemKind + "|" + StyleKey(k.Raw, false) + "|" + k.W + "x" + k.H + "|" + (active ? 1 : 0);
            var kk = k;
            Later(key, () =>
            {
                var r = new SplitBake();
                BakeFace(face, kk, decode(face.Image), out r.Body, out r.BodyTex, out r.BodyAnim, 2);
                r.Shadow = KeyBaker.Bake(face, kk.W, kk.H, Scale, null, 1);
                r.ShadowTex = r.Shadow != null ? Up(r.Shadow.Canvas) : null;
                return r;
            }, sb =>
            {
            if (active) { v.Active = sb.Body; v.ActiveTex = sb.BodyTex; v.ActiveAnim = sb.BodyAnim; v.ActiveShadow = sb.Shadow; v.ActiveShadowTex = sb.ShadowTex; }
            else { v.Idle = sb.Body; v.IdleTex = sb.BodyTex; v.IdleAnim = sb.BodyAnim; v.IdleShadow = sb.Shadow; v.IdleShadowTex = sb.ShadowTex; }
            });
        }

        sealed class JudgeBake { public object[] Tex = new object[Judge.Count]; public Baked[] Baked = new Baked[Judge.Count]; }

        void BakeJudge(KeyVis v, bool grouped, Func<EmbeddedResource, Img> decode)
        {
            var face = v.ActiveFace; var k = v.Key;
            if (face == null || face.Invisible) return;
            int part = grouped && face.Shadow != null ? 2 : 0; // 그룹이면 그림자는 따로 그려요
            float op = KeyStyle.JudgeOpacity(k.Raw) / 100f;
            Later(PicKey(k.Raw) + "judge|" + StyleKey(k.Raw, false) + "|" + k.W + "x" + k.H + "|" + part + "|" + op, () =>
            {
                var r = new JudgeBake();
                var img = decode(face.Image);
                for (int i = 0; i < Judge.Count; i++)
                {
                    var b = KeyBaker.Bake(face.Judged(Judge.Colors[i], op), k.W, k.H, FaceScale(face, k, img), img, part);
                    if (b == null) continue;
                    if (img != null) Tinge(b, k.W, k.H, Judge.Colors[i], op);
                    r.Baked[i] = b; r.Tex[i] = Up(b.Canvas);
                }
                return r;
            }, r => { v.JudgeTex = r.Tex; v.JudgeBaked = r.Baked; });
        }

        /// <summary>이미지가 있는 키: 상자 안을 그 색 쪽으로 물들여요 (바깥 그림자는 그대로).</summary>
        static void Tinge(Baked b, float w, float h, RGBA c, float amt)
        {
            var cv = b.Canvas;
            for (int y = 0; y < cv.H; y++)
            {
                float fy = (y + 0.5f) / b.Scale - b.PadY;
                if (fy < 0 || fy > h) continue;
                for (int x = 0; x < cv.W; x++)
                {
                    float fx = (x + 0.5f) / b.Scale - b.PadX;
                    if (fx < 0 || fx > w) continue;
                    int i = (y * cv.W + x) * 4; float a = cv.Px[i + 3]; // (미리 곱한 색)
                    if (a <= 0) continue;
                    cv.Px[i] += (c.R * a - cv.Px[i]) * amt; cv.Px[i + 1] += (c.G * a - cv.Px[i + 1]) * amt; cv.Px[i + 2] += (c.B * a - cv.Px[i + 2]) * amt;
                }
            }
        }

        /// <summary>판정이 왔어요. labels: 그 판정을 낸 키 (null이면 가장 최근에 눌러서 아직 누르고 있는 키). at: 판정 시각.</summary>
        public void ApplyJudge(string[] labels, int kind, double at)
        {
            if (labels != null)
            {
                foreach (var l in labels)
                {
                    List<KeyVis> list;
                    if (byLabel.TryGetValue(l, out list)) foreach (var v in list) { v.JudgeKind = kind; v.JudgeAt = at; }
                }
                return;
            }
            double last = double.MinValue;
            foreach (var v in keys) if (v.Pressed && !v.IsStat && v.Key.Names.Count > 0) last = Math.Max(last, v.DownAt);
            foreach (var v in keys) if (v.Pressed && !v.IsStat && v.Key.Names.Count > 0 && v.DownAt == last) { v.JudgeKind = kind; v.JudgeAt = at; }
        }

        /// <summary>지금 보여줄 판정 색 번호. 없으면 -1. (키 입력을 받는 곳이 게임과 따로라 5ms까지는 앞서도 같은 누름으로 봐요)</summary>
        static int JudgeOf(KeyVis v) { return v.JudgeTex != null && v.JudgeKind >= 0 && v.JudgeAt >= v.DownAt - 0.005 && v.JudgeTex[v.JudgeKind] != null ? v.JudgeKind : -1; }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 0.9f ? 0.9f : v; }

        void ComputeBounds()
        {
            float minX = 0, minY = 0, maxX = Layout.Width, maxY = Layout.Height;
            Action<float, float> grow = (x, y) =>
            {
                minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
            };
            foreach (var v in AllFaces())
            {
                var k = v.Key;
                foreach (var b in new[] { v.Idle, v.Active })
                {
                    if (b == null) continue;
                    GrowRotated(grow, k.X - b.PadX, k.Y - b.PadY, b.DrawW, b.DrawH, k.Rotation, k.X + k.W / 2f, k.Y + k.H / 2f);
                }
                if (v.Track != null && NotesEnabled)
                {
                    var t = v.Track;
                    float g = v.TrackTex.GlowSize;
                    float gx = v.NoteImg != null && v.NoteImg.Mode == NoteImage.How.One ? Math.Max(g, (v.NoteImg.PicW(t.Width) - t.Width) / 2) : g; // 노트보다 넓은 그림
                    GrowRotated(grow, t.OriginX - gx, t.OriginY - t.Length - g, t.Width + 2 * gx, t.Length + 2 * g, t.Rotation, t.PivotX, t.PivotY);
                }
            }
            foreach (var cv in cams)
            {
                float pad = cv.BorderW + (cv.Shadow != null ? cv.Shadow.Blur + Math.Max(Math.Abs(cv.Shadow.OffsetX), Math.Abs(cv.Shadow.OffsetY)) : 0);
                GrowRotated(grow, cv.X - pad, cv.Y - pad, cv.W + 2 * pad, cv.H + 2 * pad, cv.Rotation, cv.X + cv.W / 2f, cv.Y + cv.H / 2f);
            }
            foreach (var sv in sprites)
            {
                var def = sv.Rt.Def;
                var all = new List<SpriteDef.Target> { def.Resolve(new HashSet<string>()) };
                foreach (var pose in def.Poses) all.Add(def.Resolve(new HashSet<string>(pose.Triggers)));
                foreach (var t in all)
                {
                    float rx, ry, rw, rh;
                    def.Place(t, out rx, out ry, out rw, out rh);
                    var m = SpriteAffine(def, t, t.Tf, rx, ry, rw, rh);
                    var go = sv.Grow ?? NoGrow;
                    float[] us = { -go[0], rw + go[2], rw + go[2], -go[0] }, vs = { -go[1], -go[1], rh + go[3], rh + go[3] };
                    for (int i = 0; i < 4; i++) grow(m[0] * us[i] + m[1] * vs[i] + m[4], m[2] * us[i] + m[3] * vs[i] + m[5]);
                }
            }
            BoundsX = minX; BoundsY = minY; BoundsW = maxX - minX; BoundsH = maxY - minY;
        }

        /// <summary>
        /// 스프라이트 이미지 로컬 (u,v) → 원래 px. CSS: 상자 회전(가운데 기준) ∘ 이미지 translate·rotate·scale(기준점 기준).
        /// 반환 [A,B,C,D,E,F].
        /// </summary>
        static float[] SpriteAffine(SpriteDef d, SpriteDef.Target t, SpriteTf tf, float rx, float ry, float rw, float rh)
        {
            float a, b, c, dd, e, f;
            SpriteAffine(d, t, tf, rx, ry, rw, rh, out a, out b, out c, out dd, out e, out f);
            return new[] { a, b, c, dd, e, f };
        }

        /// <summary>매 프레임용 (배열을 안 만들어요).</summary>
        static void SpriteAffine(SpriteDef d, SpriteDef.Target t, SpriteTf tf, float rx, float ry, float rw, float rh, out float A, out float B, out float C, out float D, out float E, out float F)
        {
            double ri = tf.Rotation * Math.PI / 180.0, rb = d.Rotation * Math.PI / 180.0;
            float s = tf.Scale;
            float ia = (float)Math.Cos(ri) * s, ib = -(float)Math.Sin(ri) * s, ic = (float)Math.Sin(ri) * s, id = (float)Math.Cos(ri) * s;
            float ba = (float)Math.Cos(rb), bb = -(float)Math.Sin(rb), bc = (float)Math.Sin(rb), bd = (float)Math.Cos(rb);
            float ox = rx + t.PivotX * rw, oy = ry + t.PivotY * rh;
            // p1 = Ri·(u,v) + k,  k = Ri·(rx,ry) − Ri·O + O + T
            float kx = ia * (rx - ox) + ib * (ry - oy) + ox + tf.X;
            float ky = ic * (rx - ox) + id * (ry - oy) + oy + tf.Y;
            // 상자 좌표 → 원래 px: q = (X,Y) + p1,  회전 중심 C
            float cx = d.X + d.W / 2f, cy = d.Y + d.H / 2f;
            float qx = d.X + kx - cx, qy = d.Y + ky - cy;
            A = ba * ia + bb * ic; B = ba * ib + bb * id;
            C = bc * ia + bd * ic; D = bc * ib + bd * id;
            E = ba * qx + bb * qy + cx; F = bc * qx + bd * qy + cy;
        }

        /// <summary>그리는 순서대로 요소 목록.</summary>
        public List<ElemInfo> Elements()
        {
            var list = new List<ElemInfo>();
            foreach (var el in elems)
            {
                float x, y, w, h, r; BoxOf(el, out x, out y, out w, out h, out r); int kind, idx; IdOf(el, out kind, out idx);
                list.Add(new ElemInfo { Kind = kind, Index = idx, X = x, Y = y, W = w, H = h, Rotation = r, Z = el.Z });
            }
            return list;
        }

        /// <summary>곧은 네모(x0~x1, y0~y1)와 가운데를 축으로 돌린 요소가 실제로 겹치는지 (모서리만 스치면 아니에요).</summary>
        public static bool BoxTouches(float x0, float y0, float x1, float y1, float x, float y, float w, float h, float rot)
        {
            double r = rot * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r), ac = Math.Abs(c), a = Math.Abs(s);
            double hx = (x1 - x0) / 2.0, hy = (y1 - y0) / 2.0, w2 = w / 2.0, h2 = h / 2.0;
            double dx = x + w2 - x0 - hx, dy = y + h2 - y0 - hy; const double e = 1e-3;
            return Math.Abs(dx) < hx + w2 * ac + h2 * a - e && Math.Abs(dy) < hy + w2 * a + h2 * ac - e // 화면 축
                && Math.Abs(dx * c + dy * s) < w2 + hx * ac + hy * a - e && Math.Abs(dy * c - dx * s) < h2 + hx * a + hy * ac - e; // 요소 축
        }

        IEnumerable<KeyVis> AllFaces()
        {
            foreach (var v in keys) yield return v;
            foreach (var v in statVis) yield return v;
            foreach (var v in graphVis) yield return v;
            foreach (var v in knobVis) yield return v;
            foreach (var v in cursorVis) yield return v;
        }

        static void GrowRotated(Action<float, float> grow, float x, float y, float w, float h, float rot, float cx, float cy)
        {
            if (rot == 0) { grow(x, y); grow(x + w, y + h); return; }
            double rad = rot * Math.PI / 180.0;
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            float[] xs = { x, x + w, x + w, x }, ys = { y, y, y + h, y + h };
            for (int i = 0; i < 4; i++)
            {
                float dx = xs[i] - cx, dy = ys[i] - cy;
                grow(cx + dx * c - dy * s, cy + dx * s + dy * c);
            }
        }

        /// <summary>입력 이벤트를 순서대로 반영해요 (노트 시작·끝 시각은 이벤트 시각).</summary>
        readonly HashSet<string> changedIds = new HashSet<string>();
        readonly HashSet<string> pressedEdges = new HashSet<string>();

        public void Apply(InputEvent e)
        {
            if (HoldCounts) e.NoCount = true;
            if (KeyDelay > 0 || delayed.Count > 0)
            {
                // 키 표시 지연: 노트·소리는 바로, 키 모양·카운터·스프라이트는 나중에 (Pump)
                ApplyKeys(e, false, true);
                delayed.Enqueue(e);
                return;
            }
            ApplyVisual(e, e.Time, true);
        }

        /// <summary>매 프레임: 지연된 키 표시를 때가 되면 반영해요.</summary>
        public void Pump(double now)
        {
            double d = KeyDelay;
            while (delayed.Count > 0 && delayed.Peek().Time + d <= now)
            {
                var e = delayed.Dequeue();
                ApplyVisual(e, e.Time + d, false);
            }
        }

        double visT;

        void ApplyVisual(InputEvent e, double t, bool notesToo)
        {
            visT = t;
            changedIds.Clear();
            pressedEdges.Clear();
            if (e.Down) Stats.Press(t);
            ApplyKeys(e, true, notesToo);
            if (changedIds.Count == 0 || sprites.Count == 0) return;
            foreach (var sv in sprites)
            {
                bool hit = false, edge = false;
                foreach (var id in sv.Rt.TriggerIds)
                {
                    if (changedIds.Contains(id)) hit = true;
                    if (pressedEdges.Contains(id)) edge = true;
                }
                if (!hit) continue;
                if (sv.Rt.Def.OnPress) { if (edge) sv.Rt.OnPressEdge(pressedIds, t); }
                else sv.Rt.OnHeldChanged(pressedIds, t, t);
            }
        }

        static bool Count(Dictionary<string, int> h, string label, bool down)
        {
            int n;
            h.TryGetValue(label, out n);
            bool edge = down && n == 0;
            n = down ? n + 1 : Math.Max(0, n - 1);
            if (n == 0) h.Remove(label); else h[label] = n;
            return edge;
        }

        static bool IsOn(KeyVis v, Dictionary<string, int> h)
        {
            if (v.Key.MatchAll)
            {
                if (v.Key.Names.Count == 0) return false;
                foreach (var name in v.Key.Names) if (!h.ContainsKey(name)) return false;
                return true;
            }
            foreach (var name in v.Key.Names) if (h.ContainsKey(name)) return true;
            return false;
        }

        /// <summary>vis: 키 모양·카운터·눌린 id. note: 노트·소리.</summary>
        void ApplyKeys(InputEvent e, bool vis, bool note)
        {
            touched.Clear();
            if (note && e.Down) PressSerial++;
            foreach (var raw in e.Labels)
            {
                string label = raw.ToUpperInvariant();
                if (vis && Count(held, label, e.Down) && !e.NoCount && tabKeyNames.Contains(label)) Stats.CountKey(label);
                if (note) Count(heldN, label, e.Down);
                List<KeyVis> list;
                if (byLabel.TryGetValue(label, out list)) touched.AddRange(list);
            }
            foreach (var v in touched)
            {
                if (vis)
                {
                    bool now = IsOn(v, held);
                    if (now != v.Pressed)
                    {
                        v.Pressed = now;
                        if (now) v.DownAt = e.Time;
                        if (now && v.AnimAmt != 0) { v.AnimFrom = PressCurve(v, visT); v.AnimAt = visT; }
                        if (v.Key.Id != null)
                        {
                            if (now) pressedIds.Add(v.Key.Id); else pressedIds.Remove(v.Key.Id);
                            changedIds.Add(v.Key.Id);
                            if (now) pressedEdges.Add(v.Key.Id);
                        }
                    }
                }
                if (note)
                {
                    bool nowN = IsOn(v, heldN);
                    if (nowN == v.NotePressed) continue;
                    v.NotePressed = nowN;
                    if (v.Lane != null)
                    {
                        if (nowN) v.Lane.Press(e.Time, NoteCfg, NoteSpeedOverride > 0 ? NoteSpeedOverride : NoteCfg.Speed);
                        else v.Lane.Release(e.Time);
                    }
                    if (nowN && KeyPressed != null) KeyPressed(v.Key);
                }
            }
        }

        public event Action<KeyElement> KeyPressed;
        /// <summary>입력 하나마다 올라가요 (같은 키가 여러 칸에 있어도 소리는 한 번만 내려고).</summary>
        public int PressSerial;

        /// <summary>모든 키를 뗀 상태로 (창 포커스를 잃었을 때 등).</summary>
        public void ReleaseAll(double time)
        {
            held.Clear(); heldN.Clear(); delayed.Clear();
            foreach (var v in keys)
            {
                if (v.NotePressed && v.Lane != null) v.Lane.Release(time);
                v.Pressed = false; v.NotePressed = false;
            }
            pressedIds.Clear();
            foreach (var sv in sprites) sv.Rt.OnHeldChanged(pressedIds, time, time);
        }

        public void ClearNotes() { foreach (var v in keys) if (v.Lane != null) v.Lane.Clear(); }

        static DrawCmd Tex(object tex, float x, float y, float w, float h, RGBA tint, float rot, float px, float py)
        {
            return new DrawCmd { Kind = CmdKind.Texture, Tex = tex, X = x, Y = y, W = w, H = h, U = 0, V = 0, UW = 1, VH = 1, Tint = tint, Rotation = rot, PivotX = px, PivotY = py };
        }

        /// <summary>요소 하나의 그리기 명령이 어디부터 어디까지인지 (편집 창 3D 보기). Kind -1 = 배경색.</summary>
        public struct CmdSpan { public int Kind, Index, Start, End; }
        /// <summary>목록을 넣어 두면 BuildCommands가 채워요.</summary>
        public List<CmdSpan> Spans;

        static void IdOf(Elem el, out int kind, out int idx)
        {
            kind = el.Cam != null ? 3 : el.Sprite != null ? 2 : el.Key.ElemKind != 0 ? el.Key.ElemKind : (el.Key.IsStat ? 1 : 0);
            idx = el.Cam != null ? el.Cam.Order : el.Sprite != null ? el.Sprite.Rt.Def.Order : el.Key.Key.Index;
        }

        public void BuildCommands(double now, List<DrawCmd> cmds)
        {
            cmds.Clear();
            if (Spans != null) Spans.Clear();
            Stats.Tick(now);
            graphNow = now;
            if (Live || LiveMoved) ReadLive();
            for (int gi = 0; gi < graphVis.Count; gi++) { var g = graphVis[gi].Graph; g.Tick(now, Stats.Value(g.StatType)); }
            // 0. 배경색 (요소들이 차지하는 상자)
            if (BackgroundEnabled && Preset.Background.HasValue)
                cmds.Add(Tex(whiteTex, 0, 0, Layout.Width, Layout.Height, Preset.Background.Value, 0, 0, 0));
            if (Spans != null && cmds.Count > 0) Spans.Add(new CmdSpan { Kind = -1, Start = 0, End = cmds.Count });
            // 1. 노트 트랙: 기본은 모든 요소보다 아래.
            //    다만 노트가 나오는 키보다 아래(zIndex)에 있는 스프라이트는 노트에 가려지게,
            //    그 키 아래쪽 마지막 스프라이트 바로 위에 그 키의 노트를 그려요.
            float speed = NoteSpeedOverride > 0 ? NoteSpeedOverride : NoteCfg.Speed;
            bool notes = NotesEnabled || PreviewNoteKeys != null;
            if (notes) DrawNoteGroup(-1, now, speed, cmds);
            // 2. 키·스프라이트 (zIndex 순), 사이사이 그 자리의 노트
            if (groupShadowDone.Count > 0) groupShadowDone.Clear();
            for (int ei = 0; ei < elems.Count; ei++)
            {
                var el = elems[ei];
                int first = cmds.Count;
                // 그룹: 맨 아래 요소 차례에 그룹 그림자를 먼저 다 그려요 (요소 사이엔 그림자가 안 보이게)
                if (el.Group != null && groupShadowDone.Add(el.Group))
                {
                    var gl = groupMembers[el.Group];
                    for (int gi = 0; gi < gl.Count; gi++)
                    {
                        int b0 = cmds.Count;
                        AddShadowOnly(gl[gi], now, cmds);
                        PressScale(gl[gi], now, b0, cmds);
                        ApplyOff(gl[gi], b0, cmds);
                    }
                }
                int before = cmds.Count;
                BuildElement(el, now, cmds);
                PressScale(el, now, before, cmds);
                ApplyOff(el, before, cmds);
                if (Spans != null) { int sk, si; IdOf(el, out sk, out si); Spans.Add(new CmdSpan { Kind = sk, Index = si, Start = first, End = cmds.Count }); }
                if (notes && el.Sprite != null) DrawNoteGroup(ei, now, speed, cmds);
            }
        }

        static void RotateCmd(ref DrawCmd c, float deg, float ax, float ay)
        {
            double r = deg * Math.PI / 180.0;
            float cs = (float)Math.Cos(r), sn = (float)Math.Sin(r);
            if (c.Affine)
            {
                float ex = c.E - ax, fy = c.F - ay;
                c.E = ax + ex * cs - fy * sn; c.F = ay + ex * sn + fy * cs;
                float a = c.A, cc = c.C;
                c.A = a * cs - cc * sn; c.C = a * sn + cc * cs;
                float b = c.B, dd = c.D;
                c.B = b * cs - dd * sn; c.D = b * sn + dd * cs;
                return;
            }
            if (c.Rotation == 0) { c.PivotX = ax; c.PivotY = ay; }
            else
            {
                float px = c.PivotX - ax, py = c.PivotY - ay;
                float nx = ax + px * cs - py * sn, ny = ay + px * sn + py * cs;
                c.X += nx - c.PivotX; c.Y += ny - c.PivotY;
                c.PivotX = nx; c.PivotY = ny;
            }
            c.Rotation += deg;
        }

        Dictionary<KeyVis, int> noteSlot;
        readonly HashSet<int> usedSlots = new HashSet<int>();

        /// <summary>키마다 노트를 그릴 자리: 그 키보다 아래 있는 마지막 스프라이트의 번호 (없으면 -1 = 맨 아래).</summary>
        int NoteSlot(KeyVis v)
        {
            if (noteSlot == null)
            {
                noteSlot = new Dictionary<KeyVis, int>();
                int lastSprite = -1;
                for (int i = 0; i < elems.Count; i++)
                {
                    if (elems[i].Sprite != null) lastSprite = i;
                    else if (elems[i].Key != null) { noteSlot[elems[i].Key] = lastSprite; usedSlots.Add(lastSprite); }
                }
            }
            int slot;
            return v != null && noteSlot.TryGetValue(v, out slot) ? slot : -1;
        }

        /// <summary>그 자리에 속한 키들의 노트 (빛 번짐 먼저, 본체 나중).</summary>
        // 자리별 키 목록 (그리는 순서대로, 한 번만 만들어요)
        Dictionary<int, List<KeyVis>> slotKeys;

        void DrawNoteGroup(int slot, double now, float speed, List<DrawCmd> cmds)
        {
            if (noteSlot == null) NoteSlot(null);
            if (!usedSlots.Contains(slot)) return;
            if (slotKeys == null)
            {
                slotKeys = new Dictionary<int, List<KeyVis>>();
                foreach (var v in drawOrder)
                {
                    if (v.Lane == null) continue;
                    int sl = NoteSlot(v);
                    List<KeyVis> l;
                    if (!slotKeys.TryGetValue(sl, out l)) slotKeys[sl] = l = new List<KeyVis>();
                    l.Add(v);
                }
            }
            List<KeyVis> keysHere;
            if (!slotKeys.TryGetValue(slot, out keysHere)) return;
            // 빛 번짐 → 본체 → 노트 이미지
            for (int pass = 0; pass < (noteImages ? 3 : 2); pass++)
                for (int ki = 0; ki < keysHere.Count; ki++)
                {
                    var v = keysHere[ki];
                    var lane = v.Lane;
                    if (!NotesEnabled)
                    {
                        if (!PreviewNoteKeys.Contains(v.Key.Index)) continue;
                        lane = pass == 0 ? DemoLane(v, now, speed) : v.Demo;
                    }
                    if (pass == 2) { if (v.NoteImg != null && lane.Notes.Count > 0) AddNoteImage(v, now, cmds); continue; }
                    if (lane.Notes.Count == 0) continue;
                    var t = v.Track;
                    var spans = v.Spans;
                    if (pass == 0)
                    {
                        // 보이는 구간은 한 번만 계산해요 (본체 단계에서 다시 씀)
                        if (v.NoteImg == null) lane.Visible(now, speed, t.Length, spans);
                        else ImageSpans(v, lane, now, speed, t);
                        if (NoteCfg.Reverse)
                        {
                            // 거꾸로: 트랙 안에서 위치만 뒤집어요 (DM Note 셰이더와 같이)
                            for (int si = 0; si < spans.Count; si++)
                            {
                                var sp0 = spans[si];
                                spans[si] = new KeyValuePair<float, float>(t.Length - sp0.Value, t.Length - sp0.Key);
                            }
                        }
                    }
                    if (spans.Count == 0 || pass == 1 && v.Note.Bare && v.Note.BorderWidth <= 0) continue;
                    // 같은 조각끼리 모아 그려요 (같은 텍스처가 이어지면 한 번에 그려져요).
                    // 한 레인의 노트끼리는 겹치지 않아서 순서를 바꿔도 결과가 같아요.
                    int pieces = pass == 0 ? 3 : 5;
                    for (int pc = 0; pc < pieces; pc++)
                        for (int si = 0; si < spans.Count; si++)
                        {
                            var sp = spans[si];
                            if (pass == 0) AddGlow(v, sp.Key, sp.Value, cmds, pc);
                            else AddBody(v, sp.Key, sp.Value, cmds, pc);
                        }
                }
        }

        // ── 노트 이미지 ──
        bool noteImages; // 이미지를 넣은 노트가 하나라도 있는지
        sealed class NoteImgBake { public object Tex; public Anim Anim; public float Aspect = 1; }

        /// <summary>노트 이미지를 보이는 크기로 구워요 (움직이는 이미지면 장면마다).</summary>
        void BakeNoteImage(KeyVis v, TrackGeom t, Func<EmbeddedResource, Img> decode)
        {
            noteImages = true;
            var ni = v.NoteImg; var res = ni.Res;
            v.NoteMesh = new QuadMesh(); v.Raws = new List<KeyValuePair<float, float>>();
            bool stretch = ni.Mode == NoteImage.How.Stretch, repeat = ni.Mode == NoteImage.How.Repeat;
            int want = Math.Max(1, (int)Math.Round((stretch ? t.Width : ni.PicW(t.Width)) * Scale));
            int tall = stretch ? Math.Max(1, (int)Math.Ceiling(t.Length * Scale)) : 0; // 늘리기는 긴 노트에서도 또렷하게
            Later("noteimg|" + res.Signature + "|" + want + "x" + tall + (repeat ? "|r" : ""), () =>
            {
                var b = new NoteImgBake();
                var im = decode(res);
                if (im == null) return b;
                b.Aspect = (float)im.H / im.W;
                int tw = Math.Max(1, Math.Min(2048, Math.Min(im.W, want))), th = (int)Math.Round(tw * b.Aspect);
                if (stretch && !im.Animated) th = Math.Max(th, tall);
                th = Math.Max(1, Math.Min(2048, Math.Min(im.H, th)));
                Func<Img, Canvas> make = src => { var c = src.Resample(tw, th); c.Repeat = repeat; c.Mips = stretch; return c; };
                if (!im.Animated) { b.Tex = Up(make(im)); return b; }
                b.Anim = new Anim { Delays = im.Delays, Total = im.TotalMs, Tex = UpMany(im.Frames.Length, i => make(im.Frames[i])) };
                b.Tex = b.Anim.Tex[0];
                return b;
            }, b => { v.NoteImgTex = b.Tex; v.NoteImgAnim = b.Anim; ni.Aspect = b.Aspect; });
        }

        /// <summary>이미지가 있는 노트의 보이는 구간. 한 장짜리는 그림 뒤로 따라오는 막대만 남겨요.</summary>
        void ImageSpans(KeyVis v, NoteLane lane, double now, float speed, TrackGeom t)
        {
            var ni = v.NoteImg; var spans = v.Spans; float tail = ni.Tail(t.Width);
            lane.Visible(now, speed, t.Length, spans, tail, v.Raws);
            if (ni.Mode != NoteImage.How.One) return;
            spans.Clear();
            if (!ni.Bar) return;
            float under = Math.Min(tail / 2, Math.Min(v.Note.Radius, t.Width / 2)); // 막대의 둥근 끝은 그림 밑으로
            for (int i = 0; i < v.Raws.Count; i++)
            {
                float lo = Math.Max(0, v.Raws[i].Key), hi = Math.Min(t.Length, v.Raws[i].Value - tail + under);
                if (hi - lo > under + 0.5f) spans.Add(new KeyValuePair<float, float>(lo, hi));
            }
        }

        /// <summary>이 키의 노트 이미지들을 한 번에 (같은 텍스처라 한 묶음으로 그려져요).</summary>
        void AddNoteImage(KeyVis v, double now, List<DrawCmd> cmds)
        {
            var ni = v.NoteImg; var t = v.Track; var m = v.NoteMesh; var raws = v.Raws;
            var tex = v.NoteImgAnim != null ? v.NoteImgAnim.At(now) : v.NoteImgTex;
            if (tex == null || raws.Count == 0 || ni.Alpha <= 0) return;
            m.Clear();
            float W = t.Width, H = t.Length; bool rev = NoteCfg.Reverse;
            if (ni.Mode == NoteImage.How.One)
            {
                float w = ni.PicW(W), h = ni.PicH(W);
                m.Left = (W - w) / 2; m.Right = (W + w) / 2; m.Cover = false;
                // 오래된 것부터 그려서 나중에 친 노트가 위에
                for (int i = raws.Count - 1; i >= 0; i--)
                    NoteImageMesh.One(m, W, H, rev ? H - raws[i].Value : raws[i].Value - h, w, h, ni.Alpha, FadePack);
            }
            else
            {
                m.Left = 0; m.Right = W; m.Cover = true;
                var n = v.Note; float bw = n.BorderWidth, capH = v.TrackTex.CapH, r = Math.Min(n.Radius, W / 2);
                bool sideV = bw > 0 && (n.BorderSide == "all" || n.BorderSide == "vertical"), sideH = bw > 0 && (n.BorderSide == "all" || n.BorderSide == "horizontal");
                float ri = bw > 0 ? Math.Max(0, r - bw) : r, tw = ni.PicW(W), th = ni.PicH(W);
                var p = new NoteImageMesh.Shape { W = W, H = H, Ix = sideV ? bw : 0, Rx = ri, Alpha = ni.Alpha, Fade = FadePack, Px = 1f / Scale };
                for (int i = raws.Count - 1; i >= 0; i--)
                {
                    float lo = Math.Max(0, raws[i].Key), hi = Math.Min(H, raws[i].Value), a = raws[i].Key, b = raws[i].Value;
                    if (hi - lo <= 0.01f) continue;
                    if (ni.Mode == NoteImage.How.Stretch) b = Math.Min(b, a + H); // 트랙보다 길게 눌러도 그림은 트랙 길이까지만 늘려요
                    // 짧은 노트는 모서리도 세로로 눌려요 (막대의 끝 조각과 같게)
                    float k = capH > 0 ? Math.Min(capH, (hi - lo) / 2) / capH : 1;
                    p.Ry = ri * k; p.Iy = sideH ? bw * k : 0;
                    if (rev) { float x = lo; lo = H - hi; hi = H - x; x = a; a = H - b; b = H - x; }
                    p.Lo = lo; p.Hi = hi;
                    if (ni.Mode == NoteImage.How.Stretch) { p.U0 = 0; p.Du = 1 / W; p.Dv = 1 / Math.Max(0.01f, b - a); p.V0 = -a * p.Dv; }
                    else
                    {
                        // 노트 머리에 붙어서 같이 움직여요. 오래 눌러도 좌표가 커지지 않게 한 장만큼씩 덜어요
                        p.Du = 1 / tw; p.U0 = 0.5f - W / 2 * p.Du; p.Dv = 1 / th;
                        p.V0 = rev ? -a * p.Dv : 1 - b * p.Dv;
                        p.V0 -= (float)Math.Floor(p.V0 + lo * p.Dv);
                    }
                    NoteImageMesh.Fill(m, ref p);
                }
            }
            if (m.Count == 0) return;
            var c = Tex(tex, t.OriginX, t.OriginY - H, W, H, RGBA.White, t.Rotation, t.PivotX, t.PivotY);
            c.Extra = m;
            cmds.Add(c);
        }

        /// <summary>편집 창 미리보기: 노트를 안 그리는 동안에도 이 키들에서는 견본 노트가 계속 올라와요.</summary>
        public HashSet<int> PreviewNoteKeys;
        const double DemoCycle = 1.9;
        static readonly double[] DemoNotes = { 0, 0.06, 0.3, 0.06, 0.6, 0.06, 0.9, 0.75 }; // 시작, 길이 (초): 짧게 세 번, 길게 한 번 (빈틈 없이 되풀이)

        NoteLane DemoLane(KeyVis v, double now, float speed)
        {
            var l = v.Demo ?? (v.Demo = new NoteLane());
            l.Clear();
            double span = (v.Track.Length + (v.NoteImg != null ? v.NoteImg.Tail(v.Track.Width) : 0)) / Math.Max(1, speed) + 1;
            bool even = NoteCfg.DelayedNote && NoteCfg.ShortNoteThresholdMs > 0; // 단노트 길이 맞추기도 보이게
            if (even) span += NoteCfg.ShortNoteThresholdMs / 1000.0 + NoteSettings.MinLengthMs(NoteCfg.ShortNoteMinLengthPx, NoteCfg.TrackHeight, speed) / 1000.0;
            for (double c = Math.Floor((now - span) / DemoCycle); c * DemoCycle <= now; c++)
                for (int i = 0; i < DemoNotes.Length; i += 2)
                {
                    double s = c * DemoCycle + DemoNotes[i], e = s + DemoNotes[i + 1];
                    if (s > now) continue;
                    if (even)
                    {
                        if (DemoNotes[i + 1] < 0.1) e = s + Math.Min(DemoNotes[i + 1], NoteCfg.ShortNoteThresholdMs / 2000.0);
                        l.Press(s, NoteCfg, speed); if (now >= e) l.Release(e);
                        continue;
                    }
                    l.Notes.Add(new NoteLane.Note { Start = s, Down = s, End = now < e ? double.NaN : e });
                }
            return l;
        }

        void BuildElement(Elem el, double now, List<DrawCmd> cmds)
        {
            {
                if (el.Sprite != null) { AddSprite(el.Sprite, now, cmds); return; }
                if (el.Cam != null) { AddCam(el.Cam, cmds); return; }
                var v = el.Key;
                var k = v.Key;
                if (v.Knob != null) { AddKnob(v, now, cmds); return; }
                if (v.PlayOnly && PressVisible && !StatsTracker.Info.Playing) return;
                bool pr = Down(v);
                var b = pr ? v.Active : v.Idle;
                var an = pr ? v.ActiveAnim : v.IdleAnim;
                var tex = an != null ? an.At(now) : (pr ? v.ActiveTex : v.IdleTex);
                var face = pr ? v.ActiveFace : v.IdleFace;
                if (pr && v.JudgeTex != null)
                {
                    int jk = PressVisible ? JudgeOf(v) : PreviewJudge >= 0 && v.JudgeTex[PreviewJudge] != null ? PreviewJudge : -1;
                    if (jk >= 0) { b = v.JudgeBaked[jk]; tex = v.JudgeTex[jk]; }
                }
                float cx = k.X + k.W / 2f, cy = k.Y + k.H / 2f;
                if (b != null && tex != null)
                {
                    var fc = Tex(tex, k.X - b.PadX, k.Y - b.PadY, b.DrawW, b.DrawH, RGBA.White, k.Rotation, cx, cy);
                    fc.Crisp = v.IdleFace != null && v.IdleFace.Image != null || v.ActiveFace != null && v.ActiveFace.Image != null; // 누를 때 안 흔들리게 두 상태를 같이
                    cmds.Add(fc);
                }
                if (v.Bar != null) AddBar(v, cmds);
                if (v.Graph != null) { AddGraph(v, face, cmds); return; }
                if (v.Cursor != null) { AddCursor(v, face, now, cmds); return; }
                if (!face.Invisible) AddTextAndCounter(v, face, now, cmds);
            }
        }

        sealed class BarBake { public Baked B; public object Tex, Plain; }

        /// <summary>바가 다 찬 모양을 한 장 구워 두고, 그릴 때 값만큼 잘라 써요. 색이 값에 따라 바뀌면 흰색도 한 장.</summary>
        void BakeBar(KeyVis v)
        {
            var face = v.IdleFace; float bw = face.Border != null ? face.BorderWidth : 0, w = v.Key.W - 2 * bw, h = v.Key.H - 2 * bw;
            if (w <= 0 || h <= 0) { v.Bar = null; return; }
            float r = Math.Max(0, Math.Min(face.Radius, Math.Min(v.Key.W, v.Key.H) / 2) - bw); var paint = v.Bar.Fill; bool plain = v.VColor != null || v.FullColor.HasValue;
            var raw = v.Key.Raw; var kk = new KeyElement { Raw = raw, W = w, H = h };
            Later("bar|" + Json.Write(J.Raw(raw, "barGradient")) + "|" + paint.Representative() + "|" + r + "|" + w + "x" + h + (plain ? "|p" : ""), () =>
            {
                var f = new BarBake(); Anim an; Baked b;
                BakeFace(new FaceStyle { Background = paint, Radius = r }, kk, null, out f.B, out f.Tex, out an);
                if (plain) BakeFace(new FaceStyle { Background = Paint.Of(RGBA.White), Radius = r }, kk, null, out b, out f.Plain, out an);
                return f;
            }, f => { v.BarBaked = f.B; v.BarTex = f.Tex; v.BarPlain = f.Plain; });
        }

        void AddBar(KeyVis v, List<DrawCmd> cmds)
        {
            var b = v.BarBaked; if (b == null || v.BarTex == null) return;
            var info = StatsTracker.Info; bool edit = !PressVisible; var k = v.Key;
            double t1 = edit ? GameInfoText.SampleFill(v.Info) : info.Fill(v.Info), t0 = edit || v.Bar.Whole || !GameInfoText.HasStart(v.Info) ? 0 : info.From(v.Info);
            if (t1 - t0 < 1e-4) return;
            object tex = v.BarTex; var tint = RGBA.White;
            if (v.BarPlain != null)
            {
                if (v.FullColor.HasValue && (edit ? t1 >= 1 : info.Full(v.Info))) { tex = v.BarPlain; tint = v.FullColor.Value; }
                else if (v.VColor != null) { tex = v.BarPlain; tint = v.VColor.At(edit ? GameInfoText.SampleNum(v.Info) : info.Num(v.Info)); }
            }
            bool up = v.Bar.Dir == "up" || v.Bar.Dir == "down"; if (v.Bar.Dir == "left" || v.Bar.Dir == "up") { double q = t0; t0 = 1 - t1; t1 = 1 - q; }
            float bw = v.IdleFace.Border != null ? v.IdleFace.BorderWidth : 0, iw = k.W - 2 * bw, ih = k.H - 2 * bw, len = up ? ih : iw, pad = up ? b.PadY : b.PadX, all = up ? b.DrawH : b.DrawW;
            // 양 끝은 구운 그림의 여백까지 (모서리가 안 잘리게)
            float a0 = t0 <= 1e-4 ? 0 : pad + (float)t0 * len, a1 = t1 >= 1 - 1e-4 ? all : pad + (float)t1 * len;
            var c = Tex(tex, k.X + bw - b.PadX, k.Y + bw - b.PadY, b.DrawW, b.DrawH, tint, k.Rotation, k.X + k.W / 2f, k.Y + k.H / 2f);
            if (up) { c.Y += a0; c.H = a1 - a0; c.V = 1 - a1 / all; c.VH = (a1 - a0) / all; } // 텍스처 v는 아래가 0
            else { c.X += a0; c.W = a1 - a0; c.U = a0 / all; c.UW = (a1 - a0) / all; }
            cmds.Add(c);
        }

        void AddKnob(KeyVis v, double now, List<DrawCmd> cmds)
        {
            var k = v.Key;
            var kn = v.Knob;
            bool act = PressVisible && kn.Active(now);
            var b = act ? v.Active : v.Idle;
            var an = act ? v.ActiveAnim : v.IdleAnim;
            var tex = an != null ? an.At(now) : (act ? v.ActiveTex : v.IdleTex);
            var face = act ? v.ActiveFace : v.IdleFace;
            float rot = k.Rotation + (PressVisible ? (float)(kn.Angle(now) % 360.0) : 0f);
            float cx = k.X + k.W / 2f, cy = k.Y + k.H / 2f;
            if (b != null && tex != null)
                cmds.Add(Tex(tex, k.X - b.PadX, k.Y - b.PadY, b.DrawW, b.DrawH, RGBA.White, rot, cx, cy));
            // 이미지가 있으면 막대는 없어요
            if (face == null || face.Image != null) return;
            float bw = face.Border != null ? face.BorderWidth : 0;
            float w = k.W - 2 * bw, h = k.H - 2 * bw;
            if (w <= 0 || h <= 0) return;
            kn.BuildIndicator(w, h, act ? v.KnobActiveInd : v.KnobIdleInd);
            var c = Tex(whiteTex, k.X + bw, k.Y + bw, w, h, RGBA.White, rot, cx, cy);
            c.Extra = kn.Indicator;
            cmds.Add(c);
        }

        void AddCursor(KeyVis v, FaceStyle face, double now, List<DrawCmd> cmds)
        {
            var k = v.Key;
            var cs = v.Cursor;
            if (PressVisible) cs.Tick(now);
            cs.Build(cs.W, cs.H, now, !PressVisible);
            if (cs.Mesh.Count == 0) return;
            float bw = face != null && face.Border != null ? face.BorderWidth : 0;
            var c = Tex(whiteTex, k.X + bw, k.Y + bw, cs.W, cs.H, RGBA.White, k.Rotation, k.X + k.W / 2f, k.Y + k.H / 2f);
            c.Extra = cs.Mesh;
            cmds.Add(c);
        }

        void AddGraph(KeyVis v, FaceStyle face, List<DrawCmd> cmds)
        {
            var k = v.Key;
            // 테두리 안쪽에 그려요 (overflow: hidden, 패딩 상자)
            float bw = face != null && face.Border != null ? face.BorderWidth : 0;
            float w = k.W - 2 * bw, h = k.H - 2 * bw;
            if (w <= 0 || h <= 0) return;
            v.Graph.Build(w, h, 1f / Math.Max(0.1f, Scale), !PressVisible, graphNow);
            var c = Tex(whiteTex, k.X + bw, k.Y + bw, w, h, RGBA.White, k.Rotation, k.X + k.W / 2f, k.Y + k.H / 2f);
            if (v.Graph.Mesh.Count > 0) { c.Extra = v.Graph.Mesh; cmds.Add(c); }
            if (v.Graph.AvgMesh.Count > 0) { c.Extra = v.Graph.AvgMesh; cmds.Add(c); }
        }

        float[] MeasureText(string text, float size, bool bold, string font)
        {
            if (string.IsNullOrEmpty(text)) return new[] { 0f, size * 1.2f };
            if (Measure != null) return Measure(text, size, bold, font);
            return new[] { text.Length * size * (bold ? 0.62f : 0.58f), size * 1.2f };
        }

        DrawCmd TextCmd(KeyElement k, float x, float y, float w, float h, string text, float size, bool bold, bool italic, RGBA color, string font, int weight)
        {
            return new DrawCmd
            {
                Kind = CmdKind.Text, X = x, Y = y, W = w, H = h, Tint = color,
                Rotation = k.Rotation, PivotX = k.X + k.W / 2f, PivotY = k.Y + k.H / 2f,
                Text = text, FontSize = size, Bold = bold, Italic = italic, Font = font, Weight = weight,
            };
        }

        int CountFor(KeyVis v)
        {
            if (v.IsStat) return Stats.Value(v.StatType);
            int sum = 0, c;
            if (v.Key.Names.Count > 0 && Stats.KeyCounts.TryGetValue(v.Key.Names[0], out c)) sum = c;
            return sum;
        }

        const float SidePad = 4; // 한쪽으로 붙일 때 가장자리와의 사이

        /// <summary>DM Note InsideCounterLayout / OutsideCounter 와 같은 배치.</summary>
        void AddTextAndCounter(KeyVis v, FaceStyle face, double now, List<DrawCmd> cmds)
        {
            var k = v.Key;
            var cs = v.ActiveCounter != null && !v.IsStat && Down(v) ? v.ActiveCounter : v.Counter;
            bool counterOn = cs != null && cs.Enabled; // 키마다 '카운터 표시'만 보면 돼요 (전체 스위치 없음)
            bool inside = counterOn && cs.Placement != "outside";
            bool outside = counterOn && cs.Placement == "outside";
            string label = face.ShowText && v.HasText ? (v.Label ?? "") : "";
            var ts = v.Text;
            if (v.ActiveText != null && !v.IsStat && Down(v)) { ts = v.ActiveText; if (face.ShowText) label = ts.Text ?? ""; }
            if (label.Trim().Length == 0) label = "";
            bool lBold = ts.Weight >= 600;

            int count = counterOn && v.Info < 0 ? CountFor(v) : 0;
            float pop = 1f;
            bool editView = !PressVisible;  // 편집 창: 통계 칸은 0으로 고정, 튀는 효과 없음
            if (editView && v.IsStat) count = 0;
            if (counterOn && !editView)
            {
                if (v.LastCount >= 0 && count != v.LastCount && cs.AnimEnabled) v.PopStart = now;
                v.LastCount = count;
                if (cs.AnimEnabled)
                {
                    float x = (float)((now - v.PopStart) * 1000.0 / cs.AnimMs);
                    if (x >= 0 && x < 1) pop = 1 + (cs.AnimScale - 1) * (1 - cs.AnimEase.Eval(x));
                }
            }
            RGBA fill = !v.IsStat && Down(v) ? cs.FillActive : cs.FillIdle;
            if (v.TextCount != count || v.CountText == null) { v.TextCount = count; v.CountText = count.ToString(System.Globalization.CultureInfo.InvariantCulture); }
            string countText = v.CountText;
            if (v.Info >= 0)
            {
                countText = editView ? v.FullColor.HasValue ? GameInfoText.FullSample(v.Info) : GameInfoText.Sample(v.Info) : StatsTracker.Info.Text(v.Info);
                if (v.VColor != null) fill = v.VColor.At(editView ? GameInfoText.SampleNum(v.Info) : StatsTracker.Info.Num(v.Info));
                if (v.FullColor.HasValue && (editView || StatsTracker.Info.Full(v.Info))) fill = v.FullColor.Value;
                if (counterOn && !editView)
                {
                    if (v.LastInfo != null && v.LastInfo != countText && cs.AnimEnabled) v.PopStart = now;
                    v.LastInfo = countText;
                }
            }

            if (!inside)
            {
                if (label.Length > 0)
                {
                    var tc = TextCmd(k, k.X, k.Y, k.W, k.H, label, ts.FontSize, lBold, ts.Italic, face.TextColor, ts.FontFamily, ts.Weight);
                    tc.TextGrad = face.TextGradient;
                    tc.Shadow = ts.Shadow; tc.Line = ts.Line;
                    cmds.Add(tc);
                }
            }
            else
            {
                var lm = MeasureText(label, ts.FontSize, lBold, ts.FontFamily);
                var cm = MeasureText(countText, cs.FontSize, cs.Bold, cs.FontFamily ?? v.Text.FontFamily);
                bool horizontal = cs.Align == "left" || cs.Align == "right";
                bool counterFirst = cs.Align == "left" || cs.Align == "top";
                bool between = cs.AlignMode == "between";
                float gap = cs.Gap;
                float[] first = counterFirst ? cm : lm, second = counterFirst ? lm : cm;
                float fx, fy, sx, sy;
                if (horizontal)
                {
                    if (cs.Side != null) { fx = cs.Side == "left" ? k.X + SidePad : k.X + k.W - SidePad - first[0] - gap - second[0]; sx = fx + first[0] + gap; }
                    else if (between) { fx = k.X + gap; sx = k.X + k.W - gap - second[0]; }
                    else { float tot = first[0] + gap + second[0]; fx = k.X + (k.W - tot) / 2f; sx = fx + first[0] + gap; }
                    fy = k.Y + (k.H - first[1]) / 2f; sy = k.Y + (k.H - second[1]) / 2f;
                }
                else
                {
                    if (between) { fy = k.Y + gap; sy = k.Y + k.H - gap - second[1]; }
                    else { float tot = first[1] + gap + second[1]; fy = k.Y + (k.H - tot) / 2f; sy = fy + first[1] + gap; }
                    fx = k.X + (k.W - first[0]) / 2f; sx = k.X + (k.W - second[0]) / 2f;
                    if (cs.Side == "left") fx = sx = k.X + SidePad;
                    else if (cs.Side == "right") { fx = k.X + k.W - SidePad - first[0]; sx = k.X + k.W - SidePad - second[0]; }
                }
                float lx = counterFirst ? sx : fx, ly = counterFirst ? sy : fy;
                float cx = counterFirst ? fx : sx, cy = counterFirst ? fy : sy;
                if (label.Length > 0)
                {
                    var tc2 = TextCmd(k, lx, ly, lm[0], lm[1], label, ts.FontSize, lBold, ts.Italic, face.TextColor, ts.FontFamily, ts.Weight);
                    tc2.TextGrad = face.TextGradient;
                    tc2.Shadow = ts.Shadow; tc2.Line = ts.Line;
                    cmds.Add(tc2);
                }
                {
                    var pc = TextCmd(k, cx, cy, cm[0], cm[1], countText, cs.FontSize, cs.Bold, cs.Italic, fill, cs.FontFamily ?? v.Text.FontFamily, cs.Bold ? 700 : 400);
                    pc.TextScale = pop;
                    pc.Shadow = cs.Shadow; pc.Line = cs.Line;
                    cmds.Add(pc);
                }
            }

            if (outside)
            {
                var cm = MeasureText(countText, cs.FontSize, cs.Bold, cs.FontFamily ?? v.Text.FontFamily);
                float ax, ay, tx, ty;
                switch (cs.Align)
                {
                    case "bottom": ax = k.X + k.W / 2f; ay = k.Y + k.H + cs.Gap; tx = -cm[0] / 2f; ty = 0; break;
                    case "left": ax = k.X - cs.Gap; ay = k.Y + k.H / 2f; tx = -cm[0]; ty = -cm[1] / 2f; break;
                    case "right": ax = k.X + k.W + cs.Gap; ay = k.Y + k.H / 2f; tx = 0; ty = -cm[1] / 2f; break;
                    default: ax = k.X + k.W / 2f; ay = k.Y - cs.Gap; tx = -cm[0] / 2f; ty = -cm[1]; break;
                }
                var c = TextCmd(k, ax + tx, ay + ty, cm[0], cm[1], countText, cs.FontSize, cs.Bold, cs.Italic, fill, cs.FontFamily ?? v.Text.FontFamily, cs.Bold ? 700 : 400);
                c.TextScale = pop;
                c.Shadow = cs.Shadow; c.Line = cs.Line;
                cmds.Add(c); // 회전은 키 가운데 기준 (기준점을 돌리고 글자도 같이 돌림과 같음)
            }
        }

        /// <summary>캠: 자르기·반전은 텍스처 좌표로 (그리는 쪽이 CamRef를 실제 영상으로 바꿔요).</summary>
        void AddCam(CamVis cv, List<DrawCmd> cmds) { AddCam(cv, cmds, cv.BodyOnly); }

        void AddCam(CamVis cv, List<DrawCmd> cmds, CamPart part)
        {
            var c = Tex(cv.Ref, cv.X, cv.Y, cv.W, cv.H, RGBA.White, cv.Rotation, cv.X + cv.W / 2f, cv.Y + cv.H / 2f);
            c.U = cv.CropL; c.UW = 1 - cv.CropL - cv.CropR;
            c.V = cv.CropB; c.VH = 1 - cv.CropT - cv.CropB; // 텍스처 v는 아래가 0
            if (cv.FlipX) { c.U += c.UW; c.UW = -c.UW; }
            if (cv.FlipY) { c.V += c.VH; c.VH = -c.VH; }
            c.Extra = part != null ? (object)part : cv;
            cmds.Add(c);
        }

        static bool KeyHidden(Preset preset, string tab, string id)
        {
            var list = J.Arr(J.Obj(preset.Root, "keyPositions"), tab);
            if (list != null) foreach (var o in list) if (J.Str(o, "id") == id) return J.Bool(o, "hidden", false);
            return false;
        }

        void AddSprite(SpriteVis sv, double now, List<DrawCmd> cmds)
        {
            var rt = sv.Rt;
            float alpha = sv.Alpha;
            if (sv.Host != null && (sv.Show == "held" && !Down(sv.Host) || sv.Show == "idle" && Down(sv.Host)))
            {
                if (PressVisible) return;
                alpha *= 0.35f; // 편집 창에선 고를 수 있게 흐리게
            }
            var tf = PressVisible ? rt.TfAt(now) : rt.IdleTarget.Tf;
            var t = PressVisible ? rt.Current : rt.IdleTarget;
            object tex;
            if (t.Image == null || !sv.Tex.TryGetValue(t.Image, out tex)) return;
            Anim an;
            if (sv.Anims.TryGetValue(t.Image, out an)) tex = an.At(now);
            float rx, ry, rw, rh;
            rt.Def.Place(t, out rx, out ry, out rw, out rh);
            float ma, mb, mc, md, me, mf;
            SpriteAffine(rt.Def, t, tf, rx, ry, rw, rh, out ma, out mb, out mc, out md, out me, out mf);
            float[] pad;
            if (sv.Pad != null && sv.Pad.TryGetValue(t.Image, out pad))
            {
                me -= ma * pad[0] + mb * pad[1]; mf -= mc * pad[0] + md * pad[1];
                rw += pad[0] + pad[2]; rh += pad[1] + pad[3];
            }
            cmds.Add(new DrawCmd
            {
                Kind = CmdKind.Texture, Tex = tex,
                X = 0, Y = 0, W = rw, H = rh, U = 0, V = 0, UW = 1, VH = 1,
                Tint = new RGBA(1, 1, 1, alpha),
                Affine = true, A = ma, B = mb, C = mc, D = md, E = me, F = mf, Crisp = rt.Still,
            });
        }

        /// <summary>piece: 0 가운데, 1 먼 끝, 2 가까운 끝, 3 먼 끝 테두리, 4 가까운 끝 테두리.</summary>
        void AddBody(KeyVis v, float lo, float hi, List<DrawCmd> cmds, int piece)
        {
            var t = v.Track;
            var tt = v.TrackTex;
            float H = t.Length, len = hi - lo;
            if (len <= 0.01f) return;
            float fade = FadePack;
            float cap = Math.Min(tt.CapH, len / 2f);
            switch (piece)
            {
                case 0:
                    {
                        float midLo = lo + cap, midHi = hi - cap;
                        if (midHi > midLo)
                        {
                            var c = Tex(v.BodyTex, t.OriginX, t.OriginY - midHi, t.Width, midHi - midLo, RGBA.White, t.Rotation, t.PivotX, t.PivotY);
                            c.V = midLo / H; c.VH = (midHi - midLo) / H;
                            Lane(ref c, t); cmds.Add(c);
                        }
                        break;
                    }
                case 1: // 먼 끝 (위): 사각형 위 = 노트 끝
                    if (cap > 0 && v.BodyCapTex != null)
                        CapSlices(v.BodyCapTex, v, t, t.OriginY - hi, cap, hi, cmds, false, H, fade);
                    break;
                case 2: // 가까운 끝 (아래, 뒤집기): 사각형 아래 = 노트 끝
                    if (cap > 0 && v.BodyCapTex != null)
                        CapSlices(v.BodyCapFlipTex, v, t, t.OriginY - lo - cap, cap, lo + cap, cmds, false, H, fade);
                    break;
                case 3:
                    if (cap > 0 && v.BodyCapTex != null && v.BorderCapTex != null)
                        CapSlices(v.BorderCapTex, v, t, t.OriginY - hi, cap, hi, cmds, true, H, fade);
                    break;
                case 4:
                    if (cap > 0 && v.BodyCapTex != null && v.BorderCapTex != null)
                        CapSlices(v.BorderCapFlipTex, v, t, t.OriginY - lo - cap, cap, lo + cap, cmds, true, H, fade);
                    break;
            }
        }

        /// <summary>
        /// 노트 끝 모서리 조각. 페이드 구간에서는 높이를 몇 줄로 나눠 줄마다 그 자리 투명도로 (한 덩어리로 칠하면 끝만 진하게 떠 보여요).
        /// y: 사각형 위쪽(화면), sTop: 사각형 위쪽의 트랙 거리 s (아래로 갈수록 s가 줄어요).
        /// </summary>
        void CapSlices(object tex, KeyVis v, TrackGeom t, float y, float cap, float sTop, List<DrawCmd> cmds, bool border, float H, float fade)
        {
            // (매 프레임 람다를 만들지 않게 색 계산을 직접 불러요)
            // 페이드 구간이면 위·아래 색을 꼭짓점 색으로 이어 그려요 (예전엔 띠 24개로 나눠서 명령이 많았어요).
            // 페이드 경계가 조각 안에 걸칠 수 있어 4조각으로 나눠 꺾이는 곳도 맞춰요.
            var a = CapTint(v, t, border, sTop, H, fade); var b = CapTint(v, t, border, sTop - cap, H, fade);
            bool grad = Math.Abs(a.A - b.A) >= 0.004f;
            int n = grad ? 4 : 1;
            for (int k = 0; k < n; k++)
            {
                float y0 = cap * k / n, y1 = cap * (k + 1) / n;
                var c = Tex(tex, t.OriginX, y + y0, t.Width, y1 - y0, grad ? CapTint(v, t, border, sTop - y0, H, fade) : a, t.Rotation, t.PivotX, t.PivotY);
                if (grad) { c.VGrad = true; c.Tint2 = CapTint(v, t, border, sTop - y1, H, fade); }
                c.V = 1 - y1 / cap; c.VH = (y1 - y0) / cap; // 텍스처 v는 아래가 0, 사각형 위 = v 1
                if (!border && v.BodyRamp != null) { c.Extra = v.BodyRamp; c.SA = sTop - y0; c.SB = sTop - y1; }
                Lane(ref c, t);
                cmds.Add(c);
            }
        }

        static void Lane(ref DrawCmd c, TrackGeom t) { c.Snap = true; c.HasNext = t.HasNext; c.NextX = t.NextX; c.Gap = t.Gap; }

        static RGBA CapTint(KeyVis v, TrackGeom t, bool border, float s, float H, float fade)
        {
            return border ? NoteBaker.BorderTint(v.Note, s, H, fade) : NoteBaker.BodyTint(v.Note, s, t.Width, H, fade, v.TrackTex.BodyCapColored);
        }

        /// <summary>편집 창: 이 키의 노트 길 (노트를 껐으면 null).</summary>
        public TrackGeom TrackOf(int index)
        {
            foreach (var v in keys) if (v.ElemKind == 0 && !v.IsStat && v.Key.Index == index) return v.Track;
            return null;
        }

        /// <summary>piece: 0 몸통, 1 먼 끝, 2 가까운 끝.</summary>
        void AddGlow(KeyVis v, float lo, float hi, List<DrawCmd> cmds, int piece)
        {
            var tt = v.TrackTex;
            if (v.GlowTex == null) return;
            var t = v.Track;
            float H = t.Length, g = tt.GlowSize;
            float fade = FadePack;
            if (piece == 0)
            {
                if (hi > lo)
                {
                    var c = Tex(v.GlowTex, t.OriginX - g, t.OriginY - hi, t.Width + 2 * g, hi - lo, RGBA.White, t.Rotation, t.PivotX, t.PivotY);
                    c.V = lo / H; c.VH = (hi - lo) / H;
                    cmds.Add(c);
                }
            }
            else if (v.GlowCapTex != null)
            {
                bool far = piece == 1; float at = far ? hi : lo;
                var c = far ? Tex(v.GlowCapTex, t.OriginX - g, t.OriginY - hi - g, t.Width + 2 * g, g, NoteBaker.GlowTint(v.Note, hi, t.Width, H, fade), t.Rotation, t.PivotX, t.PivotY)
                    : Tex(v.GlowCapFlipTex, t.OriginX - g, t.OriginY - lo, t.Width + 2 * g, g, NoteBaker.GlowTint(v.Note, lo, t.Width, H, fade), t.Rotation, t.PivotX, t.PivotY);
                if (v.GlowRamp != null) { c.Extra = v.GlowRamp; c.SA = c.SB = at; }
                cmds.Add(c);
            }
        }

        public void Dispose()
        {
            foreach (var tex in ownedTex) gfx.Free(tex);
            ownedTex.Clear();
            if (ownsCache) cache.Clear(gfx);
            keys.Clear();
            drawOrder.Clear();
        }
    }
}
