// ============================================================================
// 警告/跳过文字色可辨性守卫
//
// 缺陷：进度窗「跳过」统计卡数值与底部跳过摘要直接复用了 ThemeStatusWarningBrush ——
// 该键是给边框/图标铺色用的（浅色 #FFE082 奶黄 / 深色 #5C4A1E 深棕），落在窗口底或
// 卡片底纹进度条上对比度只有 1.06~1.95:1，数字与背景糊成一片。
//
// 修复：新增专用文字画刷 ThemeStatusWarningTextBrush（浅色 #784D00 / 深色 #FFD54F），
// 图标等装饰处继续用 ThemeStatusWarningBrush。本测试锁定：
//   ① 两主题都定义了 ThemeStatusWarningTextBrush；
//   ② 该字色叠在窗口底/表面底以及 ProgressFillBrushConverter 全部进度底纹态上均 ≥ 4.5:1；
//   ③ ProgressWindow.axaml 源码绊线：统计卡数值与警告/跳过文字不再绑 ThemeStatusWarningBrush。
// ============================================================================
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using MantisZip.UI.Avalonia.Converters;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

public class WarningTextContrastTests
{
    /// <summary>WCAG 2.x 正文文本 AA 阈值（对比度 ≥ 4.5:1）。</summary>
    private const double MinTextContrast = 4.5;

    [AvaloniaTheory]
    [InlineData("ThemeLight.axaml", false)]
    [InlineData("ThemeDark.axaml", true)]
    public void WarningTextBrush_MeetsAaOnWindowAndAllProgressFills(string themeFile, bool isDark)
    {
        var variant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
    {
        var uri = new Uri($"avares://MantisZip.UI.Avalonia/Themes/{themeFile}");
        var dict = (ResourceDictionary)AvaloniaXamlLoader.Load(uri);

        var fg = GetColor(dict, "ThemeStatusWarningTextBrush", themeFile);
        var windowBg = GetColor(dict, "ThemeWindowBgBrush", themeFile);
        var surfaceBg = GetColor(dict, "ThemeSurfaceBgBrush", themeFile);

        var backgrounds = new[]
        {
            ("窗口底", windowBg),
            ("表面底", surfaceBg),
        };

        foreach (var (bgName, bg) in backgrounds)
        {
            AssertContrast(fg, bg, $"{themeFile} {bgName}");

            // 覆盖 ProgressFillBrushConverter 的全部状态（运行/暂停/不确定/准备/完成/失败/取消 × 0% 与 100%）
            foreach (var status in new[]
                     {
                         ProgressStatusKind.Running,
                         ProgressStatusKind.Paused,
                         ProgressStatusKind.Preparing,
                         ProgressStatusKind.Completed,
                         ProgressStatusKind.Failed,
                         ProgressStatusKind.Cancelled,
                     })
            {
                foreach (var (percent, indeterminate) in new[] { (0d, false), (100d, false), (50d, true) })
                {
                    var brush = ProgressFillBrushConverter.Build(percent, indeterminate, status, variant);
                    var stop0 = brush.GradientStops[0];
                    var composite = BlendOver(stop0.Color, bg);

                    AssertContrast(fg, composite,
                        $"{themeFile} 底纹 {status} (pct={percent}, indet={indeterminate}) over {bgName}");
                }
            }
        }

        // 源码绊线：进度窗的文字/统计卡数值不得再直接绑 ThemeStatusWarningBrush（图标 IconBrushKey 不在禁止之列）
        var axaml = ReadProgressWindowAxaml();
        Assert.DoesNotContain("ValueBrushKey=\"ThemeStatusWarningBrush\"", axaml, StringComparison.Ordinal);
        Assert.DoesNotContain("SubValueBrushKey=\"ThemeStatusWarningBrush\"", axaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Foreground=\"{DynamicResource ThemeStatusWarningBrush}\"", axaml, StringComparison.Ordinal);
        }
    }

    private static Color BlendOver(Color fg, Color bg)
    {
        var a = fg.A / 255.0;
        return Color.FromArgb(
            255,
            (byte)Math.Round(fg.R * a + bg.R * (1 - a)),
            (byte)Math.Round(fg.G * a + bg.G * (1 - a)),
            (byte)Math.Round(fg.B * a + bg.B * (1 - a)));
    }

    private static Color GetColor(ResourceDictionary dict, string key, string themeFile)
    {
        Assert.True(dict.TryGetResource(key, null, out var value), $"{themeFile}: 缺少主题键 {key}。");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    private static string ReadProgressWindowAxaml()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        var path = Path.Combine(
            dir ?? throw new InvalidOperationException("无法定位仓库根。"),
            "src", "MantisZip.UI.Avalonia", "Dialogs", "ProgressWindow.axaml");
        Assert.True(File.Exists(path), $"ProgressWindow.axaml 不存在：{path}");
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    private static void AssertContrast(Color fg, Color bg, string label)
    {
        var ratio = ContrastRatio(fg, bg);
        Assert.True(ratio >= MinTextContrast,
            $"{label} 警告文字对比度 {ratio:0.00}:1 < {MinTextContrast:0.00}:1（{Hex(fg)} on {Hex(bg)}）。");
    }

    private static double ContrastRatio(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        var (lighter, darker) = la >= lb ? (la, lb) : (lb, la);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
