// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    public sealed class ShadowSpec
    {
        public float OffsetX, OffsetY, Blur;
        public RGBA Color;
        public Gradient Gradient; // 있으면 그림자를 그라데이션으로 (요소 상자 기준 각도)

        /// <summary>요소 상자 안 (x, y) 자리의 그림자 색 (premultiplied).</summary>
        public PRGBA At(float x, float y, float w, float h) { return Gradient != null ? Gradient.At(x, y, w, h) : PRGBA.From(Color); }
    }

    /// <summary>글자 테두리 (이 모드 전용: textOutline). 글자 바깥으로 Width px.</summary>
    public sealed class LineSpec
    {
        public float Width; public RGBA Color; public Gradient Gradient;

        /// <summary>안 쓰면 null.</summary>
        public static LineSpec Parse(object o)
        {
            if (!(o is Dictionary<string, object>) || !J.Bool(o, "enabled", true)) return null;
            var l = new LineSpec { Width = Math.Max(0, Math.Min(MaxWidth, J.Num(o, "width", 2))), Color = Css.ParseOr(J.Str(o, "color"), new RGBA(0, 0, 0, 1)) };
            var g = Gradient.Parse(J.Raw(o, "gradient"));
            if (g != null && g.Stops.Count >= 2) { l.Gradient = g; l.Color = g.Average(); }
            return l.Width > 0 && (l.Color.A > 0 || l.Gradient != null) ? l : null;
        }

        public const float MaxWidth = 30;
    }

    public sealed class ImageTransform
    {
        public float OffsetX, OffsetY, Rotation, Scale = 1f;

        public static ImageTransform Parse(object o)
        {
            if (o == null) return null;
            return new ImageTransform
            {
                OffsetX = J.Num(o, "offsetX", 0),
                OffsetY = J.Num(o, "offsetY", 0),
                Rotation = J.Num(o, "rotation", 0),
                Scale = J.Num(o, "scale", 1),
            };
        }
    }

    /// <summary>한 상태(기본/눌림)에서 키 면을 그리는 데 필요한 값을 다 정리한 것.</summary>
    public sealed class FaceStyle
    {
        public bool Invisible;          // idleTransparent / activeTransparent
        public Paint Background;        // null = 없음
        public Paint Border;            // null = 없음
        public float BorderWidth;
        public float Radius;
        public ShadowSpec Shadow;       // null = 없음
        public RGBA TextColor;
        public Gradient TextGradient;   // 있으면 글자 모양에만 칠함 (Unity에서는 대표 색으로)
        public bool ShowText = true;
        public EmbeddedResource Image;  // null = 이미지 없음
        public bool ImageOverlay;       // false = replace
        public string ImageFit;         // null = "키 너비에 맞추고 위쪽에 붙임"
        public ImageTransform ImageTf;
        public float ImageBrightness = 1f;
        public Paint ImageTint; public float ImageTintMix; // 눌렀을 때 이미지에 입히는 색과 진하기 (검정이면 ImageBrightness로)

        /// <summary>눌렀을 때 색을 입힌 이미지 픽셀 (x, y는 키 상자 안 자리. 투명한 데는 그대로 투명).</summary>
        public PRGBA Tinted(PRGBA c, float x, float y, float w, float h)
        {
            if (ImageBrightness != 1f) return new PRGBA(c.R * ImageBrightness, c.G * ImageBrightness, c.B * ImageBrightness, c.A);
            if (ImageTint == null || c.A <= 0) return c;
            var t = ImageTint.At(x, y, w, h).Scale(ImageTintMix); float k = 1 - t.A;
            return new PRGBA(c.R * k + t.R * c.A, c.G * k + t.G * c.A, c.B * k + t.B * c.A, c.A);
        }
        public float Pixel;             // 픽셀 모양: 칸 하나의 크기 (px). 0 = 안 씀 (이 모드 전용: pixelSize)

        /// <summary>판정 색: 배경만 c로 바꾼 것 (불투명도 0~1).</summary>
        public FaceStyle Judged(RGBA c, float opacity)
        {
            var f = (FaceStyle)MemberwiseClone();
            if (Background != null) f.Background = Paint.Of(c.WithAlpha(opacity)); // 이미지만 있는 키는 구운 뒤에 물들여요
            return f;
        }
    }

    public sealed class TextStyle
    {
        public string Text;
        public float FontSize;
        public int Weight;
        public bool Italic, Underline, Strikethrough;
        public string FontFamily;
        public ShadowSpec Shadow;  // 글자 그림자 (이 모드 전용: textShadow)
        public LineSpec Line;      // 글자 테두리 (이 모드 전용: textOutline)
    }

    public static class KeyStyle
    {
        static readonly RGBA DefIdleBg = Css.Rgba(14, 14, 17, 0.72f);
        static readonly RGBA DefActiveBg = Css.Rgba(255, 255, 255, 0.88f);
        static readonly RGBA DefIdleText = Css.Rgba(237, 238, 242, 0.78f);
        static readonly RGBA DefActiveText = Css.Rgba(20, 20, 24, 0.9f);

        static Gradient DefaultBorderGradient()
        {
            var g = new Gradient { Angle = 170 };
            g.Stops.Add(new GradientStop { Pos = 0f, Color = Css.Rgba(255, 255, 255, 0.14f) });
            g.Stops.Add(new GradientStop { Pos = 0.8f, Color = Css.Rgba(255, 255, 255, 0.04f) });
            return g;
        }

        static ShadowSpec DefaultShadow(bool active)
        {
            return active
                ? new ShadowSpec { OffsetX = 0, OffsetY = 3, Blur = 8, Color = Css.Rgba(0, 0, 0, 0.32f) }
                : new ShadowSpec { OffsetX = 0, OffsetY = 4, Blur = 10, Color = Css.Rgba(0, 0, 0, 0.28f) };
        }

        /// <summary>shadow 객체: 없으면 "지정 안 됨"(null 반환 + specified=false), enabled:false면 없음.</summary>
        internal static ShadowSpec ParseShadow(object o, out bool specified)
        {
            specified = false;
            if (!(o is Dictionary<string, object>)) return null;
            specified = true;
            if (!J.Bool(o, "enabled", true)) return null;
            var sp = new ShadowSpec
            {
                OffsetX = J.Num(o, "offsetX", 0),
                OffsetY = J.Num(o, "offsetY", 0),
                Blur = Math.Max(0, J.Num(o, "blur", 0)),
                Color = Css.ParseOr(J.Str(o, "color"), new RGBA(0, 0, 0, 0.3f)),
            };
            var g = Gradient.Parse(J.Raw(o, "gradient"));
            if (g != null && g.Stops.Count >= 2) sp.Gradient = g;
            return sp;
        }

        /// <summary>판정 색을 쓰는 키인지 (이 모드 전용: judgeColor).</summary>
        public static bool JudgeOn(object raw) { return J.Bool(raw, "judgeColor", false); }

        /// <summary>초정확을 하얀색으로 따로 보여줄지 (judgeExact, 처음엔 켜짐). 끄면 정확과 같은 초록.</summary>
        public static bool ExactOn(object raw) { return J.Bool(raw, "judgeExact", true); }

        /// <summary>판정 색 불투명도 % (judgeOpacity). 안 정했으면 색만 있는 키는 진하게, 눌렀을 때 이미지가 있는 키는 이미지가 보이게.</summary>
        public static float JudgeOpacity(object raw)
        {
            bool img = !J.Bool(raw, "activeImageHidden", false) && (!string.IsNullOrEmpty(J.Str(raw, "activeImage")) || !string.IsNullOrEmpty(J.Str(raw, "inactiveImage")));
            return Math.Max(0, Math.Min(100, J.Num(raw, "judgeOpacity", img ? 55 : 95)));
        }

        /// <summary>눌림 이미지가 없는 키를 눌렀을 때 기본 이미지에 입히는 색 (이 모드 전용: activeImageTint / activeImageTintGradient). 안 정했으면 null = 검정.</summary>
        public static Paint ImageTint(object raw) { return Paint.FromFields(raw, "activeImageTint", "activeImageTintGradient"); }

        /// <summary>그 색을 입히는 진하기 % (이 모드 전용: activeImageDark, 처음 값은 DM Note의 어두워지는 정도와 같은 38).</summary>
        public static float ImageDark(object raw)
        {
            return J.Bool(raw, "activeImageDim", true) ? Math.Max(0, Math.Min(100, J.Num(raw, "activeImageDark", 38))) : 0;
        }

        /// <summary>눌렀을 때 이미지 자리·맞춤이 기본 상태와 따로인지.</summary>
        public static bool OwnImagePlace(object raw) { return !string.IsNullOrEmpty(J.Str(raw, "activeImage")) || J.Bool(raw, "activeImageOwn", false); }

        public static FaceStyle Resolve(KeyElement k, bool active, Preset preset)
        {
            var r = k.Raw;
            var f = new FaceStyle();
            // 눌렀을 때 따로 정한 값이 있으면 그것 (이 모드 전용: activeBorderWidth 등), 없으면 누르기 전 값
            Func<string, string> at = key => { if (!active) return key; string a = ActiveName(key); return J.Raw(r, a) != null ? a : key; };
            f.Invisible = active ? J.Bool(r, "activeTransparent", false) : J.Bool(r, "idleTransparent", false);

            // 이미지
            string idleRef = J.Str(r, "inactiveImage");
            string activeRef = J.Str(r, "activeImage");
            var idleImg = preset.ResolveImage(idleRef);
            var activeImg = preset.ResolveImage(activeRef);
            if (active)
            {
                if (J.Bool(r, "activeImageHidden", false)) f.Image = null;
                else if (activeImg != null) f.Image = activeImg;
                else if (idleImg != null) {
                    f.Image = idleImg; float mix = ImageDark(r) / 100f; var tint = ImageTint(r);
                    if (tint == null) f.ImageBrightness = 1 - mix; else if (mix > 0) { f.ImageTint = tint; f.ImageTintMix = mix; }
                }
            }
            else f.Image = idleImg;

            string mode = J.Str(r, at("imageMode"), "replace");
            f.ImageOverlay = mode == "overlay";
            bool replace = f.Image != null && !f.ImageOverlay;

            // 눌림 이미지를 따로 안 넣었으면 기본 이미지를 기본 상태와 같은 자리에 (DM Note와 같음. 눌렀을 때 자리만 따로 정한 키는 그 값으로)
            bool own = active && (activeImg != null || J.Bool(r, "activeImageOwn", false));
            string fit = own ? (J.Str(r, "activeImageFit") ?? J.Str(r, "imageFit")) : (J.Str(r, "idleImageFit") ?? J.Str(r, "imageFit"));
            f.ImageFit = fit;
            f.ImageTf = ImageTransform.Parse(J.Raw(r, own ? "activeImageTransform" : "idleImageTransform"));

            // 배경: 그 상태 값 → 기본 상태 값 → 기본값
            Paint idleBg = Paint.FromFields(r, "backgroundColor", "backgroundGradient");
            Paint activeBg = Paint.FromFields(r, "activeBackgroundColor", "activeBackgroundGradient");
            Paint bgFromFile = active ? (activeBg ?? idleBg) : idleBg;
            if (replace) f.Background = bgFromFile; // replace 모드는 파일에 값이 있을 때만
            else f.Background = bgFromFile ?? Paint.Of(active ? DefActiveBg : DefIdleBg);

            // 테두리
            f.BorderWidth = Math.Max(0, J.Num(r, at("borderWidth"), 1));
            Paint idleBorder = Paint.FromFields(r, "borderColor", "borderGradient");
            Paint activeBorder = Paint.FromFields(r, "activeBorderColor", "activeBorderGradient");
            Paint borderFromFile = active ? (activeBorder ?? idleBorder) : idleBorder;
            if (borderFromFile != null) f.Border = borderFromFile;
            else if (!replace) f.Border = Paint.Of(DefaultBorderGradient());
            if (f.BorderWidth <= 0) f.Border = null;

            f.Radius = Math.Max(0, J.Num(r, at("borderRadius"), 4));

            f.Pixel = Math.Max(0, Math.Min(100, J.Num(r, at("pixelSize"), 0)));

            // 그림자
            bool idleSpec, activeSpec;
            var idleSh = ParseShadow(J.Raw(r, "shadow"), out idleSpec);
            var activeSh = ParseShadow(J.Raw(r, "activeShadow"), out activeSpec);
            if (active)
            {
                if (activeSpec) f.Shadow = activeSh;
                else if (idleSpec) f.Shadow = idleSh;
                else f.Shadow = replace ? null : DefaultShadow(true);
            }
            else
            {
                if (idleSpec) f.Shadow = idleSh;
                else f.Shadow = replace ? null : DefaultShadow(false);
            }

            // 글자색
            Gradient idleFg = Gradient.Parse(J.Raw(r, "fontGradient"));
            Gradient activeFg = Gradient.Parse(J.Raw(r, "activeFontGradient"));
            RGBA c;
            bool hasIdleColor = Css.TryParseColor(J.Str(r, "fontColor"), out c);
            RGBA idleColor = hasIdleColor ? c : DefIdleText;
            bool hasActiveColor = Css.TryParseColor(J.Str(r, "activeFontColor"), out c);
            RGBA activeColor = c;
            if (!active)
            {
                f.TextGradient = idleFg;
                f.TextColor = idleColor;
            }
            else if (activeFg != null) { f.TextGradient = activeFg; f.TextColor = activeFg.Average(); }
            else if (hasActiveColor) f.TextColor = activeColor;
            else if (idleFg != null) { f.TextGradient = idleFg; f.TextColor = idleFg.Average(); }
            else if (hasIdleColor) f.TextColor = idleColor;
            else if (activeImg != null) f.TextColor = DefIdleText;
            else f.TextColor = DefActiveText;
            if (f.TextGradient != null && !active) f.TextColor = f.TextGradient.Average();

            f.ShowText = !replace;
            return f;
        }

        /// <summary>글자 설정 이름 → 누르고 있는 동안의 이름 (이 모드 전용: fontSize → activeFontSize). 색은 DM Note 이름 그대로예요.</summary>
        public static string ActiveName(string key) { return "active" + char.ToUpperInvariant(key[0]) + key.Substring(1); }

        /// <summary>눌렀을 때 따로 정할 수 있는 글자 설정 (없으면 누르기 전 값을 따라가요).</summary>
        public static readonly string[] TextKeys = { "displayText", "fontFamily", "fontSize", "fontWeight", "fontBold", "fontItalic", "fontUnderline", "fontStrikethrough", "textShadow", "textOutline" };

        public static TextStyle ResolveText(KeyElement k) { return ResolveText(k, false); }

        /// <summary>눌렀을 때 글자 설정. 따로 정한 게 하나도 없으면 null.</summary>
        public static TextStyle ResolveActiveText(KeyElement k)
        {
            foreach (var n in TextKeys) if (J.Raw(k.Raw, ActiveName(n)) != null) return ResolveText(k, true);
            return null;
        }

        static TextStyle ResolveText(KeyElement k, bool active)
        {
            var r = k.Raw;
            Func<string, string> at = key => { if (!active) return key; string a = ActiveName(key); return J.Raw(r, a) != null ? a : key; };
            var t = new TextStyle();
            string dt = active ? J.Str(r, ActiveName("displayText")) : null; // 빈칸만 적으면 누르는 동안 글자가 사라져요
            if (string.IsNullOrEmpty(dt)) dt = J.Str(r, "displayText");
            t.Text = !string.IsNullOrEmpty(dt) ? dt : KeyLabels.DisplayFor(k);
            t.FontSize = J.Num(r, at("fontSize"), 16);
            float w = J.Num(r, at("fontWeight"), 400);
            bool? bold = J.BoolOpt(r, at("fontBold"));
            if (!bold.HasValue && Math.Abs(w - 700) < 0.5f) w = 400; // 예전 파일: fontWeight 700 = 400 + 굵게
            bool isBold = bold ?? true;
            t.Weight = (int)Math.Min(1000, w + (isBold ? 300 : 0));
            t.Italic = J.Bool(r, at("fontItalic"), false);
            t.Underline = J.Bool(r, at("fontUnderline"), false);
            t.Strikethrough = J.Bool(r, at("fontStrikethrough"), false);
            t.FontFamily = J.Str(r, at("fontFamily"));
            if (string.IsNullOrEmpty(t.FontFamily)) t.FontFamily = null;
            bool sp;
            t.Shadow = ParseShadow(J.Raw(r, at("textShadow")), out sp);
            t.Line = LineSpec.Parse(J.Raw(r, at("textOutline")));
            return t;
        }
    }
}
