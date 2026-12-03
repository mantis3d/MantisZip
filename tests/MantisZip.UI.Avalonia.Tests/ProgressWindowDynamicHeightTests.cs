using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 进度窗「手动缩过窗口后再切布局」的高度回归。
/// 缺陷：动态 MinHeight 原先把 <c>RootGrid.DesiredSize.Height</c> 当内容自然高度，
/// 而 DesiredSize 是**受窗口当前高度约束后**的结果。用户拖过边框后 Avalonia 会把
/// <c>SizeToContent</c> 退化成 <c>Manual</c>，此后 DesiredSize 恒等于被压扁的窗口高度
/// ⇒ MinHeight 被钉死在矮高度，再切到更高的档位（列表 / 完整 / 错误摘要出现）时窗口长不高，
/// 底部按钮行被 ClipToBounds 裁掉。
/// </summary>
public class ProgressWindowDynamicHeightTests
{
    private readonly ITestOutputHelper _out;

    public ProgressWindowDynamicHeightTests(ITestOutputHelper output) => _out = output;

    private static void Settle(ProgressWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    /// <summary>内容自然高度（无限高约束测量），用于断言「没被窗口高度约束住」。</summary>
    private static double NaturalHeight(ProgressWindow window)
    {
        var root = window.FindControl<Grid>("RootGrid")!;
        var width = root.Bounds.Width > 0 ? root.Bounds.Width : window.ClientSize.Width;
        root.Measure(new Size(width, double.PositiveInfinity));
        var h = root.DesiredSize.Height;
        root.InvalidateMeasure();
        return h;
    }

    [AvaloniaFact]
    public void SwitchingToTallerLayout_GrowsWindow_AfterUserManualResize()
    {
        var window = new ProgressWindow("height");
        window.Show();
        var vm = (ProgressViewModel)window.DataContext!;
        var root = window.FindControl<Grid>("RootGrid")!;

        // 极简档起步（最矮），并让动态 MinHeight 先稳定下来
        vm.DetailLevel = ProgressDetailLevel.Minimal;
        Settle(window);
        var minimalNatural = NaturalHeight(window);
        _out.WriteLine($"minimal: natural={minimalNatural:F1} window={window.Height:F1} min={window.MinHeight:F1}");

        // 模拟用户手动拖边框把窗口压矮：Avalonia 此时会把 SizeToContent 置 Manual。
        window.SizeToContent = SizeToContent.Manual;
        window.MinHeight = 0;
        window.Height = 120;
        Settle(window);
        _out.WriteLine($"shrunk: window={window.Height:F1} min={window.MinHeight:F1}");

        // 切到更高的列表档：内容自然高度远大于 120，窗口必须长回来，否则底部按钮被裁。
        vm.DetailLevel = ProgressDetailLevel.List;
        Settle(window);
        var listNatural = NaturalHeight(window);
        Settle(window);
        _out.WriteLine($"list: natural={listNatural:F1} window={window.Height:F1} min={window.MinHeight:F1} rootBounds={root.Bounds.Height:F1}");

        Assert.True(listNatural > 120, $"列表档自然高度应大于 120（实际 {listNatural:F1}）");
        Assert.True(window.MinHeight >= listNatural - 1,
            $"切到列表档后 MinHeight 应跟随内容自然高度（期望 ≥ {listNatural - 1:F1}，实际 {window.MinHeight:F1}）");
        Assert.True(root.Bounds.Height >= listNatural - 1,
            $"切到列表档后内容区不应被裁切（期望 ≥ {listNatural - 1:F1}，实际 {root.Bounds.Height:F1}）");

        window.Close();
    }

    [AvaloniaFact]
    public void MinHeight_FollowsContent_NotWindowHeight()
    {
        var window = new ProgressWindow("height");
        window.Show();
        var vm = (ProgressViewModel)window.DataContext!;

        vm.DetailLevel = ProgressDetailLevel.List;
        Settle(window);
        var listNatural = NaturalHeight(window);
        Settle(window);

        // 手动压矮到远小于内容高度：MinHeight 仍应是内容自然高度，而不是被压扁后的 120。
        window.SizeToContent = SizeToContent.Manual;
        window.MinHeight = 0;
        window.Height = 120;
        Settle(window);

        _out.WriteLine($"list natural={listNatural:F1} min={window.MinHeight:F1} window={window.Height:F1}");
        Assert.True(window.MinHeight >= listNatural - 1,
            $"MinHeight 应为内容自然高度（期望 ≥ {listNatural - 1:F1}，实际 {window.MinHeight:F1}）");

        window.Close();
    }
}
