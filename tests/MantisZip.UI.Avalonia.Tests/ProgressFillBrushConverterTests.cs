// ============================================================================
// 进度窗「卡片行底纹进度条」转换器单测（T8a）
//
// 目的：ProgressFillBrushConverter 是纯函数式的（Build 静态方法可直接调），
// 把六态配色 / 0% 与 100% 边界 / IsIndeterminate 优先级 / 深浅主题档位锁成绊线。
//
// 为什么这些数字要锁死：底纹 alpha 是 2026-11-28 用 HTML 原型逐档调出来的
// （用户确认「现在这个挺好」）。改高一点会盖住卡片文字，改低一点白底上看不见 ——
// 都是肉眼不易察觉、但用户能立刻感知的回归。计划 §2.2 有完整档位表。
// ============================================================================
using Avalonia.Media;
using Avalonia.Styling;
using MantisZip.UI.Avalonia.Converters;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 卡片行底纹进度条画刷的六态配色与边界行为守卫。
/// </summary>
public class ProgressFillBrushConverterTests
{
    /// <summary>取渐变里第一个（实色）stop 的颜色。</summary>
    private static Color FillColor(LinearGradientBrush brush) => brush.GradientStops[0].Color;

    /// <summary>
    /// 去掉 alpha 只留 RGB —— 实色 stop 的 alpha 已经被按档位乘过（35% / 20% …），
    /// 所以「颜色对不对」只比 RGB，「浓度对不对」用 <see cref="Alpha"/> 单独断言。
    /// </summary>
    private static Color Rgb(Color color) => Color.FromRgb(color.R, color.G, color.B);

    /// <summary>取实色结束的位置（即第二个 stop 的 offset）。</summary>
    private static double FillEnd(LinearGradientBrush brush) => brush.GradientStops[1].Offset;

    /// <summary>alpha 归一化到 0-1（保留两位小数便于断言）。</summary>
    private static double Alpha(LinearGradientBrush brush) => FillColor(brush).A / 255d;

    // ── 1. 六态配色 ──────────────────────────────────────────────

    [Fact]
    public void Running_UsesProgressColorAt35Percent()
    {
        var brush = ProgressFillBrushConverter.Build(50, isIndeterminate: false, ProgressStatusKind.Running, ThemeVariant.Light);

        Assert.Equal(Color.Parse("#2196F3"), Rgb(FillColor(brush)));
        Assert.Equal(0.35, Alpha(brush), 2);
    }

    [Fact]
    public void Indeterminate_OverridesRunningStatus_AndIsFullWidthWarningColor()
    {
        // 扫描 / 准备阶段 StatusKind 可能仍是 Running，但底纹必须整条铺满淡黄。
        var brush = ProgressFillBrushConverter.Build(
            percent: 50, isIndeterminate: true, status: ProgressStatusKind.Running, variant: ThemeVariant.Light);

        Assert.Equal(Color.Parse("#FFB300"), Rgb(FillColor(brush)));
        Assert.Equal(1d, FillEnd(brush), 3);
        Assert.Equal(0.30, Alpha(brush), 2);
    }

    [Fact]
    public void Indeterminate_DarkTheme_Uses26PercentAlpha()
    {
        var brush = ProgressFillBrushConverter.Build(0, true, ProgressStatusKind.Preparing, ThemeVariant.Dark);

        Assert.Equal(Color.Parse("#FFC107"), Rgb(FillColor(brush)));
        Assert.Equal(0.26, Alpha(brush), 2);
    }

    [Fact]
    public void Completed_IsFullWidthSuccessColor()
    {
        var brush = ProgressFillBrushConverter.Build(100, false, ProgressStatusKind.Completed, ThemeVariant.Light);

        Assert.Equal(Color.Parse("#4CAF50"), Rgb(FillColor(brush)));
        Assert.Equal(0.20, Alpha(brush), 2);
        Assert.Equal(1d, FillEnd(brush), 3);
    }

    [Fact]
    public void Failed_IsFullWidthErrorColor()
    {
        var brush = ProgressFillBrushConverter.Build(70, false, ProgressStatusKind.Failed, ThemeVariant.Light);

        Assert.Equal(Color.Parse("#F44336"), Rgb(FillColor(brush)));
        Assert.Equal(0.20, Alpha(brush), 2);
        // 失败必须整条铺满 —— 哪怕只走到 70% 也要读成「这一整块失败了」。
        Assert.Equal(1d, FillEnd(brush), 3);
    }

    [Fact]
    public void Cancelled_IsFullWidthNeutralGray()
    {
        var brush = ProgressFillBrushConverter.Build(40, false, ProgressStatusKind.Cancelled, ThemeVariant.Light);

        Assert.Equal(Color.Parse("#9E9E9E"), Rgb(FillColor(brush)));
        Assert.Equal(0.20, Alpha(brush), 2);
        Assert.Equal(1d, FillEnd(brush), 3);
    }

    [Fact]
    public void Paused_KeepsRunningColor_ButDimsAlpha()
    {
        var paused = ProgressFillBrushConverter.Build(40, false, ProgressStatusKind.Paused, ThemeVariant.Light);
        var running = ProgressFillBrushConverter.Build(40, false, ProgressStatusKind.Running, ThemeVariant.Light);

        // 暂停不换色（换黄会与不确定态撞），只把整层压到 55%。
        // 比的是 RGB —— 两者的 alpha 本来就不同（那是「浓度」，下面单独断言）。
        Assert.Equal(Rgb(FillColor(running)), Rgb(FillColor(paused)));
        Assert.True(Alpha(paused) < Alpha(running));
        // 0.35 × 0.55 = 0.1925 ≈ 0.19
        Assert.Equal(0.19, Alpha(paused), 2);
        // 宽度仍按百分比截断，不铺满 —— 暂停时进度条位置本身就是信息。
        Assert.Equal(0.4, FillEnd(paused), 3);
    }

    [Fact]
    public void DarkTheme_UsesLighterPalette()
    {
        var running = ProgressFillBrushConverter.Build(50, false, ProgressStatusKind.Running, ThemeVariant.Dark);
        var completed = ProgressFillBrushConverter.Build(100, false, ProgressStatusKind.Completed, ThemeVariant.Dark);
        var failed = ProgressFillBrushConverter.Build(100, false, ProgressStatusKind.Failed, ThemeVariant.Dark);

        Assert.Equal(Color.Parse("#64B5F6"), Rgb(FillColor(running)));
        Assert.Equal(Color.Parse("#66BB6A"), Rgb(FillColor(completed)));
        Assert.Equal(Color.Parse("#EF5350"), Rgb(FillColor(failed)));
        // 深色底上终态要比浅色主题更实一点才读得出。
        Assert.Equal(0.22, Alpha(completed), 2);
        Assert.Equal(0.24, Alpha(failed), 2);
    }

    // ── 2. 百分比边界 ────────────────────────────────────────────

    [Theory]
    [InlineData(0d, 0d)]
    [InlineData(31d, 0.31d)]
    [InlineData(100d, 1d)]
    public void Running_TruncatesAtPercent(double percent, double expectedEnd)
    {
        var brush = ProgressFillBrushConverter.Build(percent, false, ProgressStatusKind.Running, ThemeVariant.Light);
        Assert.Equal(expectedEnd, FillEnd(brush), 3);
    }

    [Theory]
    [InlineData(-10d)]
    [InlineData(150d)]
    [InlineData(double.NaN)]
    public void Running_ClampsOutOfRangePercent(double percent)
    {
        // 引擎偶发上报越界 / NaN 时不能画出负宽度或超过整条的渐变（会抛或静默裁切）。
        var brush = ProgressFillBrushConverter.Build(percent, false, ProgressStatusKind.Running, ThemeVariant.Light);
        var end = FillEnd(brush);
        Assert.InRange(end, 0d, 1d);
        // NaN 走 Math.Clamp 后仍是 NaN 的极端情况 —— 至少要保证不崩，且 stop 序列合法。
        Assert.All(brush.GradientStops, s => Assert.InRange(s.Offset, 0d, 1d));
    }

    [Fact]
    public void Gradient_HasFourStops_WithTransparentTail()
    {
        // 4-stop 而不是「实色 + 透明两段」：截断点之后必须显式透明，
        // 否则渐变会把实色一路淡到右端，读起来像「快完成了」。
        var brush = ProgressFillBrushConverter.Build(31, false, ProgressStatusKind.Running, ThemeVariant.Light);

        Assert.Equal(4, brush.GradientStops.Count);
        Assert.True(brush.GradientStops[2].Color.A == 0);
        Assert.True(brush.GradientStops[3].Color.A == 0);
        Assert.Equal(1d, brush.GradientStops[3].Offset, 3);
        // 水平方向铺满整条（起点 0,0 → 终点 1,0）。
        Assert.Equal(new global::Avalonia.RelativePoint(0, 0, global::Avalonia.RelativeUnit.Relative), brush.StartPoint);
        Assert.Equal(new global::Avalonia.RelativePoint(1, 0, global::Avalonia.RelativeUnit.Relative), brush.EndPoint);
    }

    // ── 3. 兜底路径 ─────────────────────────────────────────────

    [Fact]
    public void PreparingWithoutIndeterminate_FallsBackToWarningFullWidth()
    {
        // 正常情况下准备阶段会置 IsIndeterminate=true；万一没置，
        // 画一根 0% 的蓝条会看起来像卡死，所以按不确定态处理更安全。
        var brush = ProgressFillBrushConverter.Build(0, false, ProgressStatusKind.Preparing, ThemeVariant.Light);

        Assert.Equal(Color.Parse("#FFB300"), Rgb(FillColor(brush)));
        Assert.Equal(1d, FillEnd(brush), 3);
    }

    [Fact]
    public void Convert_AcceptsValuesArray_AndDefaultsMissingTheme()
    {
        // XAML 里给的是 MultiBinding 的值数组；这里锁住「前三个位置固定、第四个可省」的契约。
        var converter = new ProgressFillBrushConverter();
        var values = new object?[] { 60d, false, ProgressStatusKind.Running };

        var result = converter.Convert(values, typeof(IBrush), null, System.Globalization.CultureInfo.InvariantCulture);

        var brush = Assert.IsType<LinearGradientBrush>(result);
        Assert.Equal(0.6, FillEnd(brush), 3);
    }

    [Fact]
    public void Convert_ConvertBackThrows()
    {
        var converter = new ProgressFillBrushConverter();
        Assert.Throws<System.NotSupportedException>(() =>
            converter.ConvertBack(null, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
    }
}
