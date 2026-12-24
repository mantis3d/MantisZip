using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using SkiaSharp;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// 拖拽覆盖层的 Skia 文字光栅化：在预乘 BGRA 缓冲上画带抗锯齿的单行文字。
/// 取代旧的 GDI DrawTextW + 事后 alpha 修补（FixGdiPixel）——那条路线直接往预乘 RGB 上混字形覆盖率、
/// 再用「通道最大值」回填 alpha，会把抗锯齿边缘压成台阶，浅色底上呈现一圈硬黑描边。
/// 这里 Skia 直接在预乘缓冲上做 source-over：字形覆盖率就是 alpha，边缘自然平滑。
/// </summary>
internal static class OverlayTextRenderer
{
    public enum HorizontalAlign
    {
        Left,
        Center,
    }

    private const string PrimaryFamily = "Segoe UI";
    private const int ShadowAlpha = 140;
    private const float ShadowBlurSigma = 0.7f;

    private static readonly ConcurrentDictionary<int, SKTypeface> PrimaryTypefaces = new();
    private static readonly ConcurrentDictionary<(int Codepoint, int Weight), SKTypeface> FallbackTypefaces = new();

    /// <summary>实测一行文字宽度（像素，向上取整前的小数）。用于布局定宽与省略号截断。</summary>
    public static float MeasureWidth(string text, int fontSize, int weight = 700)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        float width = 0;
        foreach (var run in SplitRuns(text, weight))
        {
            using var font = CreateFont(run.Typeface, fontSize);
            width += font.MeasureText(run.Text, null);
        }
        return width;
    }

    /// <summary>
    /// 在 <paramref name="canvas"/> 的指定矩形内画一行文字：水平左对齐/居中、垂直居中、单行省略号截断。
    /// <paramref name="colorBgr"/> 与 GDI 的 <c>0x00BBGGRR</c>（<c>GdiSetTextColor</c> 口径）一致。
    /// </summary>
    public static void DrawLine(
        SKCanvas canvas,
        string text,
        uint colorBgr,
        float left,
        float top,
        float right,
        float bottom,
        HorizontalAlign align,
        int fontSize,
        int weight,
        bool shadow)
    {
        if (string.IsNullOrEmpty(text) || right <= left || bottom <= top)
            return;

        float maxWidth = right - left;
        string shown = FitWithEllipsis(text, maxWidth, fontSize, weight);
        if (shown.Length == 0)
            return;

        var runs = SplitRuns(shown, weight);
        float width = MeasureRuns(runs, fontSize);

        using var primaryFont = CreateFont(GetPrimaryTypeface(weight), fontSize);
        primaryFont.GetFontMetrics(out var metrics);
        float lineHeight = metrics.Descent - metrics.Ascent;
        float baseline = top + (bottom - top - lineHeight) / 2f - metrics.Ascent;
        float penX = align == HorizontalAlign.Center ? left + (maxWidth - width) / 2f : left;

        canvas.Save();
        try
        {
            canvas.ClipRect(new SKRect(left, top, right, bottom));
            if (shadow)
            {
                // 软阴影：半透明 + 轻微模糊，取代旧 GDI 的「同字形 +1px 实心重绘」
                using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, ShadowBlurSigma);
                using var shadowPaint = new SKPaint
                {
                    Color = new SKColor(16, 16, 16, ShadowAlpha),
                    IsAntialias = true,
                    MaskFilter = blur,
                };
                DrawRuns(canvas, runs, penX + 1f, baseline + 1f, fontSize, shadowPaint);
            }

            using var paint = new SKPaint
            {
                Color = ToSkColor(colorBgr),
                IsAntialias = true,
            };
            DrawRuns(canvas, runs, penX, baseline, fontSize, paint);
        }
        finally
        {
            canvas.Restore();
        }
    }

    /// <summary>把 GDI 口径的 0x00BBGGRR 拆成 Skia 的 RGBA。</summary>
    private static SKColor ToSkColor(uint colorBgr)
    {
        byte r = (byte)(colorBgr & 0xFF);
        byte g = (byte)((colorBgr >> 8) & 0xFF);
        byte b = (byte)((colorBgr >> 16) & 0xFF);
        return new SKColor(r, g, b, 255);
    }

    private static float MeasureRuns(List<TextRun> runs, int fontSize)
    {
        float width = 0;
        foreach (var run in runs)
        {
            using var font = CreateFont(run.Typeface, fontSize);
            width += font.MeasureText(run.Text, null);
        }
        return width;
    }

    private static void DrawRuns(SKCanvas canvas, List<TextRun> runs, float x, float baseline, int fontSize, SKPaint paint)
    {
        foreach (var run in runs)
        {
            using var font = CreateFont(run.Typeface, fontSize);
            canvas.DrawText(run.Text, x, baseline, SKTextAlign.Left, font, paint);
            x += font.MeasureText(run.Text, paint);
        }
    }

    /// <summary>
    /// 单行末尾省略号截断（等价于 DT_END_ELLIPSIS）：按文本元素（grapheme）二分，不会劈开代理对/组合字符。
    /// </summary>
    private static string FitWithEllipsis(string text, float maxWidth, int fontSize, int weight)
    {
        if (MeasureWidth(text, fontSize, weight) <= maxWidth)
            return text;

        const string ellipsis = "\u2026";
        var starts = StringInfo.ParseCombiningCharacters(text);
        int lo = 0;
        int hi = starts.Length - 1;
        int best = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            string candidate = mid == 0 ? ellipsis : text.Substring(0, starts[mid]).TrimEnd() + ellipsis;
            if (MeasureWidth(candidate, fontSize, weight) <= maxWidth)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return best == 0 ? ellipsis : text.Substring(0, starts[best]).TrimEnd() + ellipsis;
    }

    private static SKFont CreateFont(SKTypeface typeface, int fontSize)
    {
        var font = new SKFont(typeface, fontSize)
        {
            Edging = SKFontEdging.Antialias, // 灰度抗锯齿；不要子像素彩边（透明分层窗口上会发彩）
            Subpixel = true,
            LinearMetrics = true,
            Hinting = SKFontHinting.Slight,
        };
        return font;
    }

    private static SKTypeface GetPrimaryTypeface(int weight) =>
        PrimaryTypefaces.GetOrAdd(weight, w =>
            SKTypeface.FromFamilyName(
                PrimaryFamily,
                new SKFontStyle(w, (int)SKFontStyleWidth.Normal, SKFontStyleSlant.Upright))
            ?? SKTypeface.Default);

    private readonly record struct TextRun(string Text, SKTypeface Typeface);

    /// <summary>把一行文字按「主字体 / 回退字体」切成连续 run：拉丁走 Segoe UI，中文/emoji 走系统回退。</summary>
    private static List<TextRun> SplitRuns(string text, int weight)
    {
        var runs = new List<TextRun>();
        if (string.IsNullOrEmpty(text)) return runs;

        var primary = GetPrimaryTypeface(weight);
        using var primaryProbe = new SKFont(primary, 12);
        var starts = StringInfo.ParseCombiningCharacters(text);
        int runStart = -1;
        SKTypeface? runTypeface = null;

        for (int i = 0; i < starts.Length; i++)
        {
            int start = starts[i];
            int end = i + 1 < starts.Length ? starts[i + 1] : text.Length;
            int codepoint = ResolveCodepoint(text, start, end);
            var typeface = ResolveTypeface(primaryProbe, primary, weight, codepoint);

            if (runTypeface == null || !ReferenceEquals(runTypeface, typeface))
            {
                if (runStart >= 0 && runTypeface != null)
                    runs.Add(new TextRun(text.Substring(runStart, start - runStart), runTypeface));
                runStart = start;
                runTypeface = typeface;
            }
        }

        if (runStart >= 0 && runTypeface != null)
            runs.Add(new TextRun(text.Substring(runStart), runTypeface));
        return runs;
    }

    private static int ResolveCodepoint(string text, int start, int end)
    {
        if (end - start >= 2 && char.IsSurrogatePair(text[start], text[start + 1]))
            return char.ConvertToUtf32(text[start], text[start + 1]);
        return text[start];
    }

    private static SKTypeface ResolveTypeface(SKFont primaryProbe, SKTypeface primary, int weight, int codepoint)
    {
        if (primaryProbe.GetGlyph(codepoint) != 0)
            return primary;

        return FallbackTypefaces.GetOrAdd((codepoint, weight), key =>
        {
            var style = new SKFontStyle(key.Weight, (int)SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
            return SKFontManager.Default.MatchCharacter(null, style, null, key.Codepoint) ?? primary;
        });
    }
}
