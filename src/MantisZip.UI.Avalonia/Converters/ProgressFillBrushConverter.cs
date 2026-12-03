using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using MantisZip.UI.Avalonia.ViewModels;

namespace MantisZip.UI.Avalonia.Converters;

/// <summary>
/// 进度窗「卡片行底纹进度条」画刷（MultiBinding 转换器）。
///
/// 输入（按顺序）：
/// <list type="number">
///   <item><c>PercentComplete</c>（double，0-100）—— 进行中 / 暂停时底纹的截断位置。</item>
///   <item><c>IsIndeterminate</c>（bool）—— 准备 / 扫描阶段为 true，**优先于状态**判定。</item>
///   <item><c>StatusKind</c>（<see cref="ProgressStatusKind"/>）。</item>
///   <item><c>ThemeVariant</c>（可选）—— 不给时回落 <c>Application.Current.ActualThemeVariant</c>。
///         之所以要显式传入：换肤会替换 <c>MergedDictionaries</c>，但百分比 / 状态都没变，
///         不把主题放进 MultiBinding 就收不到重算通知，底纹会停在旧主题的配色上。</item>
/// </list>
///
/// 输出：4-stop <see cref="LinearGradientBrush"/>（水平方向），前两段是实色、后两段透明，
/// 于是「实色部分」正好等于进度宽度，读起来就是一根铺在卡片后面的进度条。
///
/// 六态配色见计划 §2.2（2026-11-28 原型实测定稿）：进行中 35% / 不确定 30%（深色 26%）/
/// 完成 20%（深 22%）/ 失败 20%（深 24%）/ 取消 20%（深 22%）/ 暂停同进行中色并把 alpha 乘 0.55。
/// </summary>
public sealed class ProgressFillBrushConverter : IMultiValueConverter
{
    /// <summary>浅色主题下的六态填充色（RGB，alpha 单独给）。</summary>
    private static readonly Color LightRunning = Color.Parse("#2196F3");
    private static readonly Color LightIndeterminate = Color.Parse("#FFB300");
    private static readonly Color LightCompleted = Color.Parse("#4CAF50");
    private static readonly Color LightFailed = Color.Parse("#F44336");
    private static readonly Color LightCancelled = Color.Parse("#9E9E9E");

    /// <summary>深色主题下的六态填充色。</summary>
    private static readonly Color DarkRunning = Color.Parse("#64B5F6");
    private static readonly Color DarkIndeterminate = Color.Parse("#FFC107");
    private static readonly Color DarkCompleted = Color.Parse("#66BB6A");
    private static readonly Color DarkFailed = Color.Parse("#EF5350");
    private static readonly Color DarkCancelled = Color.Parse("#A0A0A0");

    /// <summary>alpha 档位：进行中 35%，不确定 30%（深 26%），终态 20%（深 22-24%）。</summary>
    private const double RunningAlpha = 0.35;
    private const double IndeterminateAlphaLight = 0.30;
    private const double IndeterminateAlphaDark = 0.26;
    private const double CompletedAlphaLight = 0.20;
    private const double CompletedAlphaDark = 0.22;
    private const double FailedAlphaLight = 0.20;
    private const double FailedAlphaDark = 0.24;
    private const double CancelledAlphaLight = 0.20;
    private const double CancelledAlphaDark = 0.22;

    /// <summary>暂停态整层 55% 不透明度（直接折进 alpha，等效于给铺层加 Opacity，省一层容器）。</summary>
    private const double PausedOpacity = 0.55;

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var percent = values.Count > 0 && values[0] is IConvertible c0 ? ToDouble(c0) : 0d;
        var isIndeterminate = values.Count > 1 && values[1] is true;

        var status = values.Count > 2 && values[2] is ProgressStatusKind kind
            ? kind
            : ProgressStatusKind.Running;

        var variant = values.Count > 3 && values[3] is ThemeVariant theme
            ? theme
            : ResolveVariant();

        return Build(percent, isIndeterminate, status, variant);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    /// <summary>
    /// 纯函数部分：给定输入直接算出画刷。抽成公开静态方法是为了让单测不必构造 MultiBinding。
    /// </summary>
    public static LinearGradientBrush Build(
        double percent,
        bool isIndeterminate,
        ProgressStatusKind status,
        ThemeVariant? variant)
    {
        var isDark = variant == ThemeVariant.Dark;

        // IsIndeterminate 优先于 StatusKind：准备 / 扫描阶段 StatusKind 可能仍是 Running，
        // 但此时没有任何百分比可言，必须整条铺满淡黄（计划 §2.3）。
        Color color;
        double alpha;
        bool fullWidth;

        if (isIndeterminate)
        {
            color = isDark ? DarkIndeterminate : LightIndeterminate;
            alpha = isDark ? IndeterminateAlphaDark : IndeterminateAlphaLight;
            fullWidth = true;
        }
        else
        {
            switch (status)
            {
                case ProgressStatusKind.Paused:
                    color = isDark ? DarkRunning : LightRunning;
                    alpha = RunningAlpha * PausedOpacity;
                    fullWidth = false;
                    break;
                case ProgressStatusKind.Completed:
                    color = isDark ? DarkCompleted : LightCompleted;
                    alpha = isDark ? CompletedAlphaDark : CompletedAlphaLight;
                    fullWidth = true;
                    break;
                case ProgressStatusKind.Failed:
                    color = isDark ? DarkFailed : LightFailed;
                    alpha = isDark ? FailedAlphaDark : FailedAlphaLight;
                    fullWidth = true;
                    break;
                case ProgressStatusKind.Cancelled:
                    color = isDark ? DarkCancelled : LightCancelled;
                    alpha = isDark ? CancelledAlphaDark : CancelledAlphaLight;
                    fullWidth = true;
                    break;
                case ProgressStatusKind.Preparing:
                    // 准备阶段通常已经置 IsIndeterminate；万一没置，按不确定态处理更安全
                    // （否则会画出一根 0% 的条，看起来像卡死）。
                    color = isDark ? DarkIndeterminate : LightIndeterminate;
                    alpha = isDark ? IndeterminateAlphaDark : IndeterminateAlphaLight;
                    fullWidth = true;
                    break;
                default:
                    color = isDark ? DarkRunning : LightRunning;
                    alpha = RunningAlpha;
                    fullWidth = false;
                    break;
            }
        }

        var stop = fullWidth ? 1d : ClampPercent(percent) / 100d;
        var fill = WithAlpha(color, alpha);

        // 4-stop 而不是「实色 + 透明两段」：截断点之后必须显式给透明，否则渐变会把实色
        // 一路淡到右端，读起来像「快完成了」而不是「到这里为止」。
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(fill, 0d));
        brush.GradientStops.Add(new GradientStop(fill, stop));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, stop));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1d));
        return brush;
    }

    private static double ToDouble(IConvertible value)
    {
        try
        {
            return value.ToDouble(CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return 0d;
        }
    }

    /// <summary>
    /// 百分比夹到 0-100；NaN / 无穷这类「越界但 Math.Clamp 会原样穿过」的值一律按 0 处理
    /// （引擎异常帧宁可画成 0%，也不要让 GradientStop 拿到非法 offset 抛异常）。
    /// </summary>
    private static double ClampPercent(double percent)
    {
        if (double.IsNaN(percent) || double.IsInfinity(percent))
            return 0d;
        return Math.Clamp(percent, 0d, 100d);
    }

    private static Color WithAlpha(Color color, double alpha)
        => Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0d, 1d) * 255d), color.R, color.G, color.B);

    private static ThemeVariant ResolveVariant()
        => Application.Current?.ActualThemeVariant ?? ThemeVariant.Default;
}
