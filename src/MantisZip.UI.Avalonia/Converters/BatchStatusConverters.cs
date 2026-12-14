using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using MantisZip.Core.Models;
using MantisZip.UI.Avalonia.Services;

namespace MantisZip.UI.Avalonia.Converters;

/// <summary>
/// 将 BatchItemStatus 转换为本地化状态文本。
/// 支持 ConverterParameter="ShowProgress"：仅 InProgress 返回 true（显示进度百分比），其余返回 false。
/// </summary>
public class BatchStatusToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is BatchItemStatus status)
        {
            // ConverterParameter="ShowProgress"：仅 InProgress 显示进度百分比
            if (parameter is string param && param == "ShowProgress")
            {
                return status == BatchItemStatus.InProgress;
            }
            // 默认：返回本地化状态文本
            return status switch
            {
                BatchItemStatus.Pending => LocalizationManager.T("Progress_Batch_Status_Pending"),
                BatchItemStatus.InProgress => LocalizationManager.T("Progress_Batch_Status_InProgress"),
                BatchItemStatus.Completed => LocalizationManager.T("Progress_Batch_Status_Completed"),
                BatchItemStatus.Skipped => LocalizationManager.T("Progress_Batch_Status_Skipped"),
                BatchItemStatus.Failed => LocalizationManager.T("Progress_Batch_Status_Failed"),
                _ => status.ToString()
            };
        }
        // 无效值时：ShowProgress 返回 false，默认返回空字符串
        return parameter is string p && p == "ShowProgress" ? false : string.Empty;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 将 Progress (double) 和 Status (BatchItemStatus) 转换为背景进度条填充笔刷。
/// MultiBinding: values[0]=Progress, values[1]=Status
/// Avalonia 的 IMultiValueConverter 接收 <c>IList&lt;object?&gt;</c> 或 <c>object?[]</c>。
/// </summary>
public class ProgressStatusToBackgroundConverter : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        double progress = values.Count > 0 && values[0] is double dp ? dp : 0d;
        var status = values.Count > 1 && values[1] is BatchItemStatus st ? st : BatchItemStatus.Pending;

        // 使用半透明颜色叠加在背景上，深浅主题均能正确显示。
        // 透明度 35%，剩余部分由 ListView 底色透出。
        const byte alpha = 0x59; // 89 ≈ 35%
        var color = status switch
        {
            BatchItemStatus.Failed => Color.FromArgb(alpha, 0xF4, 0x43, 0x36),     // red
            BatchItemStatus.Completed => Color.FromArgb(alpha, 0x4C, 0xAF, 0x50),  // green
            BatchItemStatus.Skipped => Color.FromArgb(alpha, 0x00, 0xBC, 0xD4),    // cyan
            _ => Color.FromArgb(alpha, 0x42, 0xA5, 0xF5)                            // blue
        };

        double offset = progress / 100.0;
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(color, 0.0),
                new GradientStop(color, offset),
                new GradientStop(Colors.Transparent, offset),
                new GradientStop(Colors.Transparent, 1.0),
            }
        };
    }

    public object? ConvertBack(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
