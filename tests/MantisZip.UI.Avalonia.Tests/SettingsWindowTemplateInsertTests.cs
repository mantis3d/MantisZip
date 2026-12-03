using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using MantisZip.UI.Avalonia.Controls;
using MantisZip.UI.Avalonia.Views;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 设置页「压缩 → 常规 → 文件名模板」三行输入框上的「插入占位符」按钮回归用例。
///
/// 这里只验「接线」不验手势（手势已有 <c>PlaceholderInsertButtonTests</c>）：
/// 四列网格改错会让按钮落到错误的列、或者 <c>TargetTextBox</c> 指向了别的行，
/// 而这两类错误编译期完全看不出来，必须物化 XAML 才能发现。
/// </summary>
public sealed class SettingsWindowTemplateInsertTests
{
    private static readonly string[] BoxNames =
    [
        "FileNameTemplateDialogBox",
        "FileNameTemplateQuickBox",
        "FileNameTemplateSeparateBox",
    ];

    /// <summary>根目录名那一格也补了插入按钮（v0.5.8 根名预设），它指向自己的输入框。</summary>
    private const string RootNameBoxName = "CompressRootNameBox";

    [AvaloniaFact]
    public void EveryTemplateRow_HasAnInsertButton_WiredToItsOwnTextBox()
    {
        EnsureTheme();
        var window = new SettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            var buttons = window.GetVisualDescendants()
                .OfType<PlaceholderInsertButton>()
                .ToList();
            // 三行文件名模板 + 一行根目录名 = 四个按钮
            Assert.Equal(4, buttons.Count);

            foreach (var boxName in BoxNames.Append(RootNameBoxName))
            {
                var box = window.GetVisualDescendants()
                    .OfType<TextBox>()
                    .Single(t => t.Name == boxName);

                // 每一行恰好一个按钮，且指向本行输入框（顺序接错时这里会命中 0 或 2 个）
                var wired = buttons.Where(b => ReferenceEquals(b.TargetTextBox, box)).ToList();
                Assert.Single(wired);
            }

            // 根目录名那行用的是 RootName 那 5 个 token（没有 {ext}/{seq}）
            var rootButton = buttons.Single(b => ReferenceEquals(
                b.TargetTextBox,
                window.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == RootNameBoxName)));
            Assert.Equal(PlaceholderSet.RootName, rootButton.Placeholders);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InsertButtons_SitLeftOfThePresetPicker_InTheSameRow()
    {
        EnsureTheme();
        var window = new SettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            // 四行各自是一个独立的四列网格，必须按「同一行」比对：拿全窗所有
            // 预设选择器去和某一个按钮比左右，会把根名那行也算进来（它们不同行）。
            foreach (var boxName in BoxNames.Append(RootNameBoxName))
            {
                var box = window.GetVisualDescendants()
                    .OfType<TextBox>()
                    .Single(t => t.Name == boxName);
                var button = window.GetVisualDescendants()
                    .OfType<PlaceholderInsertButton>()
                    .Single(b => ReferenceEquals(b.TargetTextBox, box));

                var row = Assert.IsType<Grid>(box.Parent);
                var picker = window.GetVisualDescendants()
                    .OfType<TemplatePresetPicker>()
                    .Single(p => ReferenceEquals(p.Parent, row));

                // 同一行里「输入框 → 按钮 → 预设选择器」从左到右，按钮必须卡在中间。
                // 预设选择器已换成可复用的 TemplatePresetPicker（内部 ComboBox 不再是网格的直接子级，
                // 拿 Grid.GetColumn 找不到它），所以这里直接量控件本体。
                Assert.Equal(1, Grid.GetColumn(box));
                Assert.Equal(2, Grid.GetColumn(button));
                Assert.Equal(3, Grid.GetColumn(picker));

                var buttonRight = button.TranslatePoint(new Point(button.Bounds.Width, 0), window);
                Assert.NotNull(buttonRight);
                var pickerLeft = picker.TranslatePoint(new Point(0, 0), window);
                Assert.NotNull(pickerLeft);
                // 按钮整体在预设选择器左侧（列顺序接反时会在这里失败）
                Assert.True(buttonRight!.Value.X <= pickerLeft!.Value.X + 1,
                    $"{boxName} 行：插入按钮右缘 {buttonRight.Value.X} 应不大于预设选择器左缘 {pickerLeft.Value.X}");
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InsertButtonLabel_IsTheSharedLocalizedText()
    {
        EnsureTheme();
        var window = new SettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            var button = window.GetVisualDescendants().OfType<PlaceholderInsertButton>().First();
            Assert.Equal(MantisZip.UI.Avalonia.Services.LocalizationManager.T("Compress_FileNameTemplate_Insert"),
                button.Content as string);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>无头宿主只配了裸 Application，控件模板（含 TextBox/ComboBox 默认外观）需要主题。</summary>
    private static void EnsureTheme()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        if (app.Styles.OfType<FluentTheme>().Any())
        {
            return;
        }

        app.Styles.Add(new FluentTheme());
        app.Resources.MergedDictionaries.Add(
            new ResourceInclude(new System.Uri("avares://MantisZip.UI.Avalonia/"))
            {
                Source = new System.Uri("avares://MantisZip.UI.Avalonia/Themes/ThemeLight.axaml"),
            });
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
