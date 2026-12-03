using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 工具栏图标「禁用态不变灰」的回归绊线（2026-12-03 实机缺陷，issue #82 第 2 条）。
///
/// 症状：未打开压缩包时工具栏 9 个按钮被禁用，但 22px 的图标仍是 ThemeTextPrimaryBrush 纯色，
/// 只有 label 文字和按钮底色有变化 —— 视觉主体（图标）纹丝不动，用户以为按钮还能点。
///
/// 根因有两层，任何一层单独看都会误判：
/// ① <c>App.axaml</c> 的 <c>PathIcon.ToolbarButtonIcon</c> 把 Foreground 钉成 ThemeTextPrimaryBrush，
///    且全仓没有任何 PathIcon / Button 的 <c>:disabled</c> 样式；
/// ② 更要命的是全仓约 150 个 PathIcon 在元素上内联了 <c>Foreground="{DynamicResource ThemeTextPrimaryBrush}"</c>，
///    那是 LocalValue（优先级 0），**高于任何 Style setter**（优先级 3）。
///    所以「再加一条 :disabled 前景色样式」只能救顶部工具栏那十几个样式化图标，其余一律不响应。
///
/// 修法：禁用态改用 <c>Opacity</c>（不被内联 Foreground 覆盖，且图标包换成彩色后依然成立）。
///
/// ⚠ 无头宿主默认不加载 App.axaml 的全局样式（规则 25）：不把真实样式搬进来，这里渲染出来一率
/// 「正常」，缺陷被完全掩盖。搬进来的样式挂在**本用例自己的 Window** 上，不塞
/// Application.Current.Styles（那是进程级单例，会污染同批次其它用例）。
/// </summary>
public sealed class ToolbarIconDisabledAppearanceTests
{
    private const string AppAxamlRelPath = "src/MantisZip.UI.Avalonia/App.axaml";

    /// <summary>禁用态图标相对正常态的亮度下限（浅色 #1A1A1A → #F0F0F0 底，实测正常 ≈26）。</summary>
    private const int EnabledIconMaxLuminance = 80;

    /// <summary>禁用态图标最暗像素必须比这个亮 —— 低于它就是「没变灰」。</summary>
    private const int DisabledIconMinLuminance = 110;

    /// <summary>
    /// 源码级绊线：禁用态图标样式必须定义在 <c>ToggleButton:checked PathIcon</c> **之后**。
    ///
    /// Avalonia 没有 CSS specificity，同名属性按样式定义顺序后者覆盖前者。若禁用态写在选中态之前，
    /// 一个「禁用 + 选中」的 ToggleButton（例如压缩包被关闭时的筛选开关）图标会被后面那条 White 盖回来。
    /// 这个顺序错了编译器不管、肉眼也只在特定组合下才看得出来。
    /// </summary>
    [Fact]
    public void AppAxaml_DisabledIconStyle_IsDeclaredAfterCheckedStateStyle()
    {
        var text = File.ReadAllText(SourcePath(AppAxamlRelPath));

        // 只取 Application.Styles 区间，避免误伤其它同名文本
        var checkedIndex = text.IndexOf("Selector=\"ToggleButton:checked PathIcon\"", StringComparison.Ordinal);
        Assert.True(checkedIndex >= 0, "App.axaml 里找不到「ToggleButton:checked PathIcon」样式，选择器被改名了吗？");

        var disabledStyleIndex = text.IndexOf(
            "Button:disabled PathIcon",
            checkedIndex,
            StringComparison.Ordinal);

        Assert.True(
            disabledStyleIndex >= checkedIndex,
            "禁用态图标样式（Button:disabled PathIcon）必须声明在 ToggleButton:checked PathIcon 之后，" +
            "否则「禁用 + 选中」的 ToggleButton 图标会被后面那条 White 覆盖。");

        // 兜底：确认禁用态样式确实用的是 Opacity 而不是 Foreground
        var styleBlock = text[disabledStyleIndex..Math.Min(disabledStyleIndex + 400, text.Length)];
        Assert.Contains("Opacity", styleBlock, StringComparison.Ordinal);
    }

    /// <summary>
    /// 运行期绊线：并入真实 App.axaml 样式后，禁用的工具栏按钮里的图标必须真的变淡，
    /// 且同一控件的正常态必须保持原色（防止「一刀切给所有图标降透明度」这种假修复）。
    /// </summary>
    [AvaloniaFact]
    public void DisabledToolbarButton_IconIsVisiblyDimmer_ThanEnabled()
    {
        var host = Application.Current!;
        var addedApplicationStyles = new List<IStyle>();
        var addedDictionaries = new List<IResourceProvider>();

        try
        {
            // 1) Fluent 主题 + 主题/图标资源字典（样式里的 DynamicResource 全指向这里）
            if (!host.Styles.OfType<FluentTheme>().Any())
            {
                var fluent = new FluentTheme();
                host.Styles.Insert(0, fluent);
                addedApplicationStyles.Add(fluent);
            }

            foreach (var source in new[]
                     {
                         "avares://MantisZip.UI.Avalonia/Themes/ThemeLight.axaml",
                         "avares://MantisZip.UI.Avalonia/Resources/Icons/AppIcons.axaml",
                     })
            {
                var include = new ResourceInclude(new Uri("avares://MantisZip.UI.Avalonia/"))
                {
                    Source = new Uri(source),
                };
                host.Resources.MergedDictionaries.Add(include);
                addedDictionaries.Add(include);
            }

            // 2) 真实 App.axaml 的全局样式（无头宿主不跑 App.Initialize，必须手动搬过来）。
            //    摘掉 owner 再挂到本用例自己的 Window 上，避免污染进程级样式表。
            var realApp = new MantisZip.UI.Avalonia.App();
            realApp.Initialize();
            var appStyles = new List<IStyle>();
            foreach (var style in realApp.Styles.ToList())
            {
                realApp.Styles.Remove(style);
                appStyles.Add(style);
            }

            var enabledButton = CreateToolbarButton(isEnabled: true);
            var disabledButton = CreateToolbarButton(isEnabled: false);

            var panel = new StackPanel
            {
                Spacing = 8,
                Children = { enabledButton, disabledButton },
            };

            var window = new Window
            {
                Width = 200,
                Height = 160,
                Content = new Border { Padding = new Thickness(10), Child = panel },
            };
            foreach (var style in appStyles)
            {
                window.Styles.Add(style);
            }

            window.Show();
            Pump(window);

            var enabledIcon = enabledButton.GetVisualDescendants().OfType<PathIcon>().Single();
            var disabledIcon = disabledButton.GetVisualDescendants().OfType<PathIcon>().Single();

            // 先断言属性层：禁用态图标透明度被压低，正常态不动
            Assert.True(
                disabledIcon.Opacity < enabledIcon.Opacity,
                $"禁用态图标透明度 ({disabledIcon.Opacity}) 没有低于正常态 ({enabledIcon.Opacity})，" +
                "App.axaml 缺少 Button:disabled PathIcon 的 Opacity 样式。");

            // 3) 像素核对：各自采样图标自身矩形内最暗像素
            var enabledMin = MinLuminanceIn(window, enabledIcon);
            var disabledMin = MinLuminanceIn(window, disabledIcon);

            Assert.True(
                enabledMin <= EnabledIconMaxLuminance,
                $"正常态图标最暗像素亮度 {enabledMin} 偏亮，图标本身没画出来（期望 ≤ {EnabledIconMaxLuminance}）。");

            Assert.True(
                disabledMin >= DisabledIconMinLuminance,
                $"禁用态图标最暗像素亮度 {disabledMin} 仍然偏暗（期望 ≥ {DisabledIconMinLuminance}），" +
                "图标没有随按钮一起变灰 —— 用户会把禁用按钮当成可点的。");

            Assert.True(
                disabledMin - enabledMin >= 50,
                $"禁用态与正常态图标亮度只差 {disabledMin - enabledMin}，差异太小，用户看不出来是禁用。");

            window.Close();
        }
        finally
        {
            foreach (var dictionary in addedDictionaries)
            {
                host.Resources.MergedDictionaries.Remove(dictionary);
            }

            foreach (var style in addedApplicationStyles)
            {
                host.Styles.Remove(style);
            }
        }
    }

    /// <summary>
    /// ToggleButton 是 Button 的子类，但 Avalonia 的样式选择器不保证按基类命中
    /// （<c>App.axaml</c> 里 <c>Button.ToolbarButton, ToggleButton.ToolbarButton</c> 分开写就是这个原因）。
    /// 这条钉住「两种按钮都覆盖」，漏一个就会有一半工具栏图标不响应。
    /// </summary>
    [AvaloniaFact]
    public void DisabledToggleToolbarButton_IconIsVisiblyDimmer_ThanEnabled()
    {
        var host = Application.Current!;
        var addedApplicationStyles = new List<IStyle>();
        var addedDictionaries = new List<IResourceProvider>();

        try
        {
            if (!host.Styles.OfType<FluentTheme>().Any())
            {
                var fluent = new FluentTheme();
                host.Styles.Insert(0, fluent);
                addedApplicationStyles.Add(fluent);
            }

            foreach (var source in new[]
                     {
                         "avares://MantisZip.UI.Avalonia/Themes/ThemeLight.axaml",
                         "avares://MantisZip.UI.Avalonia/Resources/Icons/AppIcons.axaml",
                     })
            {
                var include = new ResourceInclude(new Uri("avares://MantisZip.UI.Avalonia/"))
                {
                    Source = new Uri(source),
                };
                host.Resources.MergedDictionaries.Add(include);
                addedDictionaries.Add(include);
            }

            var realApp = new MantisZip.UI.Avalonia.App();
            realApp.Initialize();
            var appStyles = new List<IStyle>();
            foreach (var style in realApp.Styles.ToList())
            {
                realApp.Styles.Remove(style);
                appStyles.Add(style);
            }

            var enabledToggle = CreateToolbarToggle(isEnabled: true);
            var disabledToggle = CreateToolbarToggle(isEnabled: false);

            var window = new Window
            {
                Width = 200,
                Height = 160,
                Content = new Border
                {
                    Padding = new Thickness(10),
                    Child = new StackPanel { Spacing = 8, Children = { enabledToggle, disabledToggle } },
                },
            };
            foreach (var style in appStyles)
            {
                window.Styles.Add(style);
            }

            window.Show();
            Pump(window);

            var enabledIcon = enabledToggle.GetVisualDescendants().OfType<PathIcon>().Single();
            var disabledIcon = disabledToggle.GetVisualDescendants().OfType<PathIcon>().Single();

            Assert.True(
                disabledIcon.Opacity < enabledIcon.Opacity,
                $"禁用的 ToggleButton 图标透明度 ({disabledIcon.Opacity}) 没有低于正常态 ({enabledIcon.Opacity})，" +
                "App.axaml 缺少 ToggleButton:disabled PathIcon 的 Opacity 样式。");

            window.Close();
        }
        finally
        {
            foreach (var dictionary in addedDictionaries)
            {
                host.Resources.MergedDictionaries.Remove(dictionary);
            }

            foreach (var style in addedApplicationStyles)
            {
                host.Styles.Remove(style);
            }
        }
    }

    private static Button CreateToolbarButton(bool isEnabled) => new()
    {
        Classes = { "ToolbarButton" },
        IsEnabled = isEnabled,
        Content = new StackPanel
        {
            Children =
            {
                new PathIcon
                {
                    Data = (Geometry)Application.Current!.FindResource("IconFolder")!,
                    Classes = { "ToolbarButtonIcon" },
                    Width = 22,
                    Height = 22,
                },
                new TextBlock { Text = "打开", Classes = { "ToolbarButtonLabel" } },
            },
        },
    };

    private static ToggleButton CreateToolbarToggle(bool isEnabled) => new()
    {
        Classes = { "ToolbarButton" },
        IsEnabled = isEnabled,
        Content = new PathIcon
        {
            Data = (Geometry)Application.Current!.FindResource("IconFolder")!,
            Classes = { "ToolbarButtonIcon" },
            Width = 22,
            Height = 22,
        },
    };

    /// <summary>渲染整窗后，取指定元素自身矩形内最暗像素的亮度。</summary>
    private static int MinLuminanceIn(Window window, Visual target)
    {
        var origin = target.TranslatePoint(new Point(0, 0), window)!.Value;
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
            bitmap.CopyPixels(
                new PixelRect(0, 0, width, height),
                handle.AddrOfPinnedObject(),
                buffer.Length,
                stride);
        }
        finally
        {
            handle.Free();
        }

        var left = Math.Max(0, (int)Math.Round(origin.X));
        var top = Math.Max(0, (int)Math.Round(origin.Y));
        var right = Math.Min(width, left + (int)Math.Round(target.Bounds.Width));
        var bottom = Math.Min(height, top + (int)Math.Round(target.Bounds.Height));

        var min = 255;
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var index = y * stride + x * 4;
                var luminance = (buffer[index] + buffer[index + 1] + buffer[index + 2]) / 3;
                if (luminance < min)
                {
                    min = luminance;
                }
            }
        }

        return min;
    }

    private static string SourcePath(string relativePath)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(
            dir ?? throw new InvalidOperationException("无法定位仓库根。"),
            relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 12; i++)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
