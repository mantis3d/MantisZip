// ============================================================================
// 输入控件可编辑态 / 禁用态可辨性守卫（issue #86）
//
// 缺陷：全应用输入框「可编辑 / 禁用 / 只读 / 悬停 / 焦点」五态底色像素完全相同，
// 用户把可编辑框当成禁用框。根因是 App.axaml 的全局 ScrollViewer 样式命中了输入
// 控件模板内部的 ScrollViewer，把输入框自己的底色与边框整块盖住。
//
// 本测试做两件事（都能进 CI，像素级断言进不了 —— 无头宿主不加载产品 App.axaml）：
//   ① 源码绊线：App.axaml 必须存在「输入控件模板内 ScrollViewer 透明」与
//      「禁用态 Border 底色」两条样式。被误删 / 被重排到全局 ScrollViewer 之前都失败。
//   ② 主题契约：加载两份主题字典，断言 4 个输入态键存在，且用 WCAG 公式算出的
//      对比度满足阈值（输入 vs 卡 ≥ 1.05、输入边框 vs 卡 ≥ 3.0、禁用 vs 输入 ≥ 1.2）。
// ============================================================================
using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 输入控件视觉可辨性守卫（issue #86）：源码绊线 + 主题色对比度契约。
/// </summary>
public class InputControlContrastTests
{
    // ── WCAG 阈值 ────────────────────────────────────────────────────────
    /// <summary>可编辑底色与所在卡片的最小对比度（低于此值肉眼难辨「这里是输入框」）。</summary>
    private const double MinInputVsSurface = 1.05;

    /// <summary>输入边框与卡片的最小对比度（WCAG 1.4.11 非文本对比要求 3:1）。</summary>
    private const double MinBorderVsSurface = 3.0;

    /// <summary>禁用态与可编辑态的最小对比度（低于此值用户分不清「能不能输入」）。</summary>
    private const double MinDisabledVsInput = 1.2;

    [AvaloniaTheory]
    [InlineData("ThemeLight.axaml")]
    [InlineData("ThemeDark.axaml")]
    public void Theme_DefinesFourInputStateBrushes(string themeFile)
    {
        var dict = LoadTheme(themeFile);

        foreach (var key in new[]
                 {
                     "ThemeInputBgBrush",
                     "ThemeInputBorderBrush",
                     "ThemeInputHoverBgBrush",
                     "ThemeInputDisabledBgBrush",
                 })
        {
            Assert.True(dict.TryGetResource(key, null, out var value),
                $"{themeFile}: 缺少主题键 {key}（issue #86 的输入控件四态画刷）。");
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(value);
            Assert.True(brush.Color.A > 0, $"{themeFile}: {key} 是透明色，输入框会没有底色。");
        }
    }

    [AvaloniaTheory]
    [InlineData("ThemeLight.axaml")]
    [InlineData("ThemeDark.axaml")]
    public void InputStates_AreVisuallyDistinguishable(string themeFile)
    {
        var dict = LoadTheme(themeFile);
        var surface = GetColor(dict, "ThemeSurfaceBgBrush", themeFile);
        var input = GetColor(dict, "ThemeInputBgBrush", themeFile);
        var border = GetColor(dict, "ThemeInputBorderBrush", themeFile);
        var disabled = GetColor(dict, "ThemeInputDisabledBgBrush", themeFile);

        // ① 禁用态不能与可编辑态同色
        Assert.NotEqual(input, disabled);

        // ② 输入框底 vs 卡片底：必须能看出「这块是输入区」
        AssertContrast(input, surface, MinInputVsSurface,
            $"{themeFile}: 可编辑底色 vs 卡片底色", "输入框与卡片同色 → 看不出哪里能输入（issue #86 回归）");

        // ③ 输入框边框 vs 卡片底：WCAG 1.4.11 非文本对比 3:1
        AssertContrast(border, surface, MinBorderVsSurface,
            $"{themeFile}: 输入边框 vs 卡片底色", "边框太淡，输入框边界不可辨（issue #86 回归）");

        // ④ 禁用 vs 可编辑：必须明显更灰
        AssertContrast(disabled, input, MinDisabledVsInput,
            $"{themeFile}: 禁用底色 vs 可编辑底色", "禁用态与可编辑态几乎同色 → 用户分不清能否输入（issue #86 回归）");
    }

    /// <summary>
    /// 源码绊线 ①：输入控件模板内的 ScrollViewer 必须被压成透明，否则全局
    /// ScrollViewer 样式会盖住输入框自己的 Border 底色（这是五态同色的真根因）。
    /// </summary>
    [Fact]
    public void AppAxaml_SilencesScrollViewerInsideInputControls()
    {
        var text = ReadAppAxaml();

        foreach (var control in new[] { "TextBox", "NumericUpDown", "AutoCompleteBox", "MaskedTextBox" })
        {
            var selector = $"{control} /template/ ScrollViewer";
            var index = text.IndexOf(selector, StringComparison.Ordinal);
            Assert.True(index >= 0,
                $"App.axaml 缺少 `{selector}` 的透明样式 —— 全局 ScrollViewer 会再次盖住 " +
                $"{control} 的底色与边框（issue #86 根因）。");

            // 该 Style 块内必须有 Background=Transparent
            var blockEnd = text.IndexOf("</Style>", index, StringComparison.Ordinal);
            Assert.True(blockEnd > index, $"`{selector}` 的 Style 块没有闭合。");
            var block = text[index..blockEnd];
            Assert.Contains("Transparent", block, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 源码绊线 ②：全局 ScrollViewer 样式必须排在「输入控件内部 ScrollViewer 透明」之前。
    /// Avalonia 的 Application.Styles 无 CSS specificity，按定义顺序后者覆盖前者 ——
    /// 顺序反了全局样式会赢回来，五态同色缺陷立刻复发。
    /// </summary>
    [Fact]
    public void AppAxaml_GlobalScrollViewerStyleComesBeforeInputOverrides()
    {
        var text = ReadAppAxaml();

        var globalIndex = text.IndexOf("<Style Selector=\"ScrollViewer\">", StringComparison.Ordinal);
        Assert.True(globalIndex >= 0, "App.axaml 里找不到全局 ScrollViewer 样式。");

        var overrideIndex = text.IndexOf("TextBox /template/ ScrollViewer", StringComparison.Ordinal);
        Assert.True(overrideIndex >= 0, "App.axaml 里找不到输入控件内 ScrollViewer 的透明样式。");

        Assert.True(overrideIndex > globalIndex,
            "输入控件的 ScrollViewer 透明样式定义在全局 ScrollViewer 样式之前 —— " +
            "后者会覆盖前者，输入框又会变成五态同色（issue #86 回归）。");
    }

    /// <summary>
    /// 源码绊线 ③：非热态与禁用态的 Border 样式必须用输入态色，不能用旧的
    /// ThemeSurfaceBgBrush / ThemeBorderBrush（后者与卡片同色，等于没边框）。
    /// </summary>
    [Fact]
    public void AppAxaml_InputBorderStylesUseInputStateBrushes()
    {
        var text = ReadAppAxaml();

        Assert.Contains("ThemeInputBgBrush", text, StringComparison.Ordinal);
        Assert.Contains("ThemeInputBorderBrush", text, StringComparison.Ordinal);
        Assert.Contains("ThemeInputDisabledBgBrush", text, StringComparison.Ordinal);

        // 禁用态样式必须存在，且不是只靠 Fluent 的资源键（那条在 Light 下被遮蔽）
        var disabledSelector = "TextBox:disabled:not(#PART_EditableTextBox) /template/ Border#PART_BorderElement";
        Assert.Contains(disabledSelector, text, StringComparison.Ordinal);
    }

    /// <summary>
    /// 源码绊线 ④：`flush` 类必须存在（只读 / 内联输入框压回透明），
    /// 否则状态栏、进度窗状态行、地址栏编辑态都会变成白块。
    /// </summary>
    [Fact]
    public void AppAxaml_FlushClassKeepsInlineTextBoxesTransparent()
    {
        var text = ReadAppAxaml();

        Assert.Contains("TextBox.flush /template/ Border#PART_BorderElement", text, StringComparison.Ordinal);
        Assert.Contains("AutoCompleteBox.flush /template/ TextBox", text, StringComparison.Ordinal);
    }

    // ── 辅助 ────────────────────────────────────────────────────────────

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
        var raw = File.ReadAllText(path);
        // 归一化行尾，避免 CRLF/LF 混排让 IndexOf 的顺序判断失真
        return raw.Replace("\r\n", "\n");
    }

    private static void AssertContrast(Color a, Color b, double min, string label, string failureHint)
    {
        var ratio = ContrastRatio(a, b);
        Assert.True(ratio >= min,
            $"{label} 的对比度 {ratio:0.00}:1 < {min:0.00}:1 —— {failureHint}。" +
            $"（{Hex(a)} vs {Hex(b)}）");
    }

    /// <summary>WCAG 2.x 相对亮度对比度（1.0 ~ 21.0）。</summary>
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
