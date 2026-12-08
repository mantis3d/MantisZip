// ============================================================================
// ComboBox 悬停 / 禁用态视觉可辨性守卫（issue #86 补丁，2026-12-08）
//
// 缺陷：TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox 四类在 issue #86
// 主修复后已可辨，唯独 ComboBox 的悬停与禁用态还停在 Fluent 内置值（浅色悬停是
// 半透明黑压出的 #CCCCCC、禁用是 #666666），与自定义主题的输入态色（#EDEDED /
// #E0E0E0）完全脱节，一屏里两种输入控件停用后长得不一样。
//
// 根因（与 App.axaml 里那句「设的 Background 真生效」正相反）：Fluent 12 的
// ComboBox 模板在 :pointerover / :pressed / :disabled 三条状态样式里，直接给模板
// Border#Background 赋 Background / BorderBrush，**绕过 TemplateBinding**。控件级
// Style 永远输给模板内的状态赋值，所以曾经的 ComboBox:pointerover / ComboBox:disabled
// 两条 Style 静默无效（不报错、不警告、构建全绿）。
//
// 修法：把六个状态键定义进主题字典 —— ComboBoxBackgroundPointerOver /
// ComboBoxBorderBrushPointerOver / ComboBoxBackgroundPressed /
// ComboBoxBorderBrushPressed / ComboBoxBackgroundDisabled /
// ComboBoxBorderBrushDisabled —— 取值复用 ThemeInput* 那组，两类输入控件共用一个语义。
//
// 本测试做三件事：
//   ① 源码绊线：App.axaml 不得再出现控件级 ComboBox:pointerover / ComboBox:disabled
//      样式（有人「顺手恢复」时立刻失败，并指向正确入口）。
//   ② 主题契约：两份主题字典都必须定义六个状态键（漏一份 → 切换主题后状态色丢失）。
//   ③ 渲染实测：真机样式下物化 ComboBox，扫像素核对常态 / 悬停 / 禁用三档底色与
//      禁用态边框，值取自主题键本身（主题调色时自动跟随，不写死十六进制）。
//      —— 这条是本次缺陷唯一能抓住的断言：源码绊线挡不住「键定义了但被模板绕过」。
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// ComboBox 悬停 / 禁用态底色可辨性守卫（issue #86 补丁）。
/// </summary>
public sealed class ComboBoxStateSurfaceTests
{
    /// <summary>Fluent 12 ComboBox 模板在状态样式里读取的六个键（缺任一 → 该态退回内置值）。</summary>
    private static readonly string[] StateKeys =
    [
        "ComboBoxBackgroundPointerOver",
        "ComboBoxBorderBrushPointerOver",
        "ComboBoxBackgroundPressed",
        "ComboBoxBorderBrushPressed",
        "ComboBoxBackgroundDisabled",
        "ComboBoxBorderBrushDisabled",
    ];

    /// <summary>
    /// 源码绊线：App.axaml 不得再给 ComboBox 写控件级 pointerover / disabled 样式。
    /// 它们看起来天经地义，实际被模板内的状态赋值整条盖掉 —— 本次缺陷就是这么来的。
    /// </summary>
    [Fact]
    public void AppAxaml_DoesNotSetComboBoxStateBackgroundsAtControlLevel()
    {
        var text = ReadAppAxaml();

        foreach (var selector in new[] { "ComboBox:pointerover", "ComboBox:disabled", "ComboBox:pressed" })
        {
            Assert.False(
                text.Contains($"Selector=\"{selector}\"", StringComparison.Ordinal)
                || text.Contains($"Selector=\"ComboBox:pointerover:", StringComparison.Ordinal),
                $"App.axaml 里又出现了 `{selector}` 的控件级样式。Fluent 12 的 ComboBox 模板在 " +
                "状态样式里直接给 Border#Background 赋 Background / BorderBrush，绕过 TemplateBinding，" +
                "控件级 Style 一定被盖掉（静默无效）。状态色请写进主题字典的 " +
                "ComboBoxBackground* / ComboBoxBorderBrush* 键（issue #86）。");
        }
    }

    /// <summary>
    /// 主题契约：两份主题字典成对定义六个状态键，且都指向不透明画刷。
    /// 只在 Light 里加是常见漏法 —— 深色主题一切换就退回 Fluent 默认值。
    /// </summary>
    [AvaloniaTheory]
    [InlineData("ThemeLight.axaml")]
    [InlineData("ThemeDark.axaml")]
    public void Themes_DefineComboBoxStateBrushes(string themeFile)
    {
        var dict = LoadTheme(themeFile);

        foreach (var key in StateKeys)
        {
            Assert.True(
                dict.TryGetResource(key, null, out var value),
                $"{themeFile}: 缺少主题键 {key}。ComboBox 的悬停 / 按下 / 禁用态会退回 Fluent 内置值，" +
                "与同屏 TextBox 的输入态色对不上（issue #86）。");
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(value);
            Assert.True(brush.Color.A > 0, $"{themeFile}: {key} 是透明色，状态底与边框会看不见。");
        }
    }

    /// <summary>
    /// 渲染实测：三方核对 —— 悬停 / 禁用态底色必须与常态不同，且分别等于主题里的
    /// ThemeInputHoverBg / ThemeInputDisabledBg；禁用态边框必须等于 ThemeInputBorder。
    /// 无头宿主默认不加载 App.axaml，所以样式与主题字典都由本用例自备（规则 25）。
    /// </summary>
    [AvaloniaTheory]
    [InlineData("ThemeLight.axaml", "Light")]
    [InlineData("ThemeDark.axaml", "Dark")]
    public void ComboBox_StatesAreDistinguishableAndFollowTheme(string themeFile, string variant)
    {
        var host = Application.Current!;
        var addedStyles = new List<IStyle>();
        var addedDictionaries = new List<IResourceProvider>();
        var windowStyles = new List<IStyle>();

        try
        {
            if (!host.Styles.OfType<FluentTheme>().Any())
            {
                var fluent = new FluentTheme();
                host.Styles.Insert(0, fluent);
                addedStyles.Add(fluent);
            }

            // 主题字典（本用例独占一份，切主题后移除，避免污染同批次用例）
            var include = new ResourceInclude(new Uri("avares://MantisZip.UI.Avalonia/"))
            {
                Source = new Uri($"avares://MantisZip.UI.Avalonia/Themes/{themeFile}"),
            };
            host.Resources.MergedDictionaries.Add(include);
            addedDictionaries.Add(include);
            host.RequestedThemeVariant = variant == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;

            // 真实 App.axaml 样式（搬到本用例自己的 Window 上，规则 25）。
            // ⚠ 必须把 App.axaml 里那个 <FluentTheme /> 摘掉：FluentTheme 是 IResourceProvider，
            //    一旦挂到 Window.Styles，它的内置画刷就在**窗口作用域**被查到，比 App 级主题字典
            //    更近，本用例会测出「键加了却没生效」的假红（真实应用里 FluentTheme 在
            //    Application.Styles，主题字典在 Application.Resources，后者先被查到）。
            var realApp = new MantisZip.UI.Avalonia.App();
            realApp.Initialize();
            foreach (var style in realApp.Styles.ToList())
            {
                realApp.Styles.Remove(style);
                if (style is FluentTheme)
                {
                    continue;
                }

                windowStyles.Add(style);
            }

            var theme = LoadTheme(themeFile);
            var inputBg = GetColor(theme, "ThemeInputBgBrush", themeFile);
            var hoverBg = GetColor(theme, "ThemeInputHoverBgBrush", themeFile);
            var disabledBg = GetColor(theme, "ThemeInputDisabledBgBrush", themeFile);
            var inputBorder = GetColor(theme, "ThemeInputBorderBrush", themeFile);

            // 同一个窗口里按 idle → hover → disabled 依次改状态再截图：
            // Style 实例一旦挂到某个 Window（Resources/Styles 有 owner）就不能再挂第二个，
            // 所以只能复用一棵视觉树（关闭窗口时 Style 仍带 owner，不能换窗）。
            var combo = new ComboBox
            {
                Width = 180,
                Height = 28,
                ItemsSource = new[] { "占位" },
                SelectedIndex = 0,
            };
            var window = new Window
            {
                Width = 260,
                Height = 120,
                Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x80, 0x80, 0x80)),
                Content = new Border { Padding = new Thickness(20), Child = combo },
            };
            foreach (var style in windowStyles)
            {
                window.Styles.Add(style);
            }

            window.Show();
            Pump(window);
            var origin = combo.TranslatePoint(new Point(0, 0), window)!.Value;

            var idle = Capture(window, combo, "idle");

            window.MouseMove(
                new Point(origin.X + 60, origin.Y + 14),
                global::Avalonia.Input.RawInputModifiers.None);
            Pump(window);
            var hover = Capture(window, combo, "hover");

            // 先把指针移出控件再禁用 —— 否则 disabled 与 pointerover 同时命中，
            // 断言会变成在检验两条模板状态样式的先后顺序，而不是禁用态的取色。
            window.MouseMove(new Point(5, 5), global::Avalonia.Input.RawInputModifiers.None);
            combo.IsEnabled = false;
            Pump(window);
            var disabled = Capture(window, combo, "disabled");
            window.Close();

            // ① 常态就是主题输入底色（补丁不得改动常态观感）
            AssertColor(inputBg, idle.Fill, $"{themeFile}: ComboBox 常态底色");

            // ② 悬停态：必须换成输入悬停色，而不是 Fluent 的半透明黑
            AssertColor(hoverBg, hover.Fill, $"{themeFile}: ComboBox 悬停态底色");
            Assert.NotEqual(idle.Fill, hover.Fill);

            // ③ 禁用态：底色与边框都要跟上输入态，且与常态明显不同
            AssertColor(disabledBg, disabled.Fill, $"{themeFile}: ComboBox 禁用态底色");
            AssertColor(inputBorder, disabled.Edge, $"{themeFile}: ComboBox 禁用态边框");
            Assert.NotEqual(idle.Fill, disabled.Fill);
        }
        finally
        {
            host.RequestedThemeVariant = ThemeVariant.Default;
            foreach (var dictionary in addedDictionaries)
            {
                host.Resources.MergedDictionaries.Remove(dictionary);
            }

            foreach (var style in addedStyles)
            {
                host.Styles.Remove(style);
            }
        }

        (Color Fill, Color Edge) Capture(Window window, ComboBox combo, string state)
        {
            var width = (int)Math.Ceiling(window.Bounds.Width) + 2;
            var height = (int)Math.Ceiling(window.Bounds.Height) + 2;
            var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            var stride = width * 4;
            var buffer = new byte[stride * height];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(
                buffer,
                System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(0, 0, width, height), handle.AddrOfPinnedObject(), buffer.Length, stride);
            }
            finally
            {
                handle.Free();
            }

            var point = combo.TranslatePoint(new Point(0, 0), window)!.Value;
            var left = (int)Math.Round(point.X);
            var top = (int)Math.Round(point.Y);

            // 边框：左边缘向右扫 6px 取第一个非背景像素（圆角与抗锯齿都落在这几列内）
            var edge = Color.FromArgb(0xFF, 0x80, 0x80, 0x80);
            for (var dx = 0; dx < 6; dx++)
            {
                var i = ((top + 14) * stride) + ((left + dx) * 4);
                var c = Color.FromArgb(0xFF, buffer[i + 2], buffer[i + 1], buffer[i]);
                if (c != Color.FromArgb(0xFF, 0x80, 0x80, 0x80))
                {
                    edge = c;
                    break;
                }
            }

            var fillIndex = ((top + 14) * stride) + ((left + 60) * 4);
            var fill = Color.FromArgb(0xFF, buffer[fillIndex + 2], buffer[fillIndex + 1], buffer[fillIndex]);
            return (fill, edge);
        }
    }

    private static void AssertColor(Color expected, Color actual, string label) =>
        Assert.True(
            expected.R == actual.R && expected.G == actual.G && expected.B == actual.B,
            $"{label} 实测 #{actual.R:X2}{actual.G:X2}{actual.B:X2}，期望 #{expected.R:X2}{expected.G:X2}{expected.B:X2}。" +
            "ComboBox 的状态色必须走主题字典的 ComboBoxBackground* / ComboBoxBorderBrush* 键" +
            "（控件级 Style 会被 Fluent 模板内的状态赋值盖掉，issue #86）。");

    private static ResourceDictionary LoadTheme(string fileName)
    {
        var uri = new Uri($"avares://MantisZip.UI.Avalonia/Themes/{fileName}");
        return (ResourceDictionary)AvaloniaXamlLoader.Load(uri);
    }

    private static Color GetColor(ResourceDictionary dict, string key, string themeFile)
    {
        Assert.True(dict.TryGetResource(key, null, out var value), $"{themeFile}: 缺少主题键 {key}。");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    private static string ReadAppAxaml()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        var path = Path.Combine(
            dir ?? throw new InvalidOperationException("无法定位仓库根。"),
            "src", "MantisZip.UI.Avalonia", "App.axaml");
        Assert.True(File.Exists(path), $"App.axaml 不存在：{path}");
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 12; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
