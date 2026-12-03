using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 轻量三档（极简 / 标准 / 详细）的卡片行必须是**一行**。
/// <para>
/// 回归背景（2026-12-03）：<c>bcb9a841</c> 把轻量档第 9 张「跳过」卡的 <c>IsVisible</c>
/// 从 <c>ShowLiteDetailCards</c>（仅详细档）误改成 <c>ShowSkippedConflictCard</c>（恒 true）。
/// 三档共用同一组 10 张卡、靠 <c>IsVisible</c> 出形态，于是极简 3 列挤进 4~5 张、
/// 标准 8 列挤进 9~10 张，「跳过」独占第二行（用户实测发现）。详细档数目刚好对上，当时没暴露。
/// </para>
/// <para>
/// 这组用例把「可见卡数必须等于列数」钉死：以后谁再加卡 / 改列数，对不上就直接红。
/// 断的是<b>布局结果</b>（<c>UniformGrid</c> 实际排了几行），不是「某个属性等于几」——
/// 后者只能证明属性没改坏，证明不了界面没坏。
/// </para>
/// </summary>
public class ProgressLiteCardsLayoutTests
{
    private static void Settle(ProgressWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static (int visible, int columns, double gridHeight, double cardHeight) Measure(
        ProgressDetailLevel level, bool isCompressFlow)
    {
        var window = new ProgressWindow("lite-cards");
        var vm = (ProgressViewModel)window.DataContext!;
        vm.IsCompressFlow = isCompressFlow;
        vm.DetailLevel = level;
        window.Width = 800;
        window.Show();
        Settle(window);

        var grid = window.GetVisualDescendants()
            .OfType<UniformGrid>()
            .FirstOrDefault(g => g.Classes.Contains("liteCards"));
        Assert.NotNull(grid);

        var visible = grid.Children.Count(c => c.IsVisible);
        var columns = grid.Columns;
        var cardHeight = grid.Children.FirstOrDefault(c => c.IsVisible)?.Bounds.Height ?? 0;
        var result = (visible, columns, grid.Bounds.Height, cardHeight);

        window.Close();
        return result;
    }

    public static TheoryData<ProgressDetailLevel, bool> Cases => new()
    {
        { ProgressDetailLevel.Minimal, true },
        { ProgressDetailLevel.Minimal, false },
        { ProgressDetailLevel.Standard, true },
        { ProgressDetailLevel.Standard, false },
        { ProgressDetailLevel.Detailed, true },
        { ProgressDetailLevel.Detailed, false },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void LiteCards_FitInSingleRow(ProgressDetailLevel level, bool isCompressFlow)
    {
        var (visible, columns, gridHeight, cardHeight) = Measure(level, isCompressFlow);

        Assert.True(columns > 0, $"{level} 的列数应大于 0（实际 {columns}）");
        Assert.True(cardHeight > 0, $"{level} 的卡片高度应大于 0（实际 {cardHeight:F1}）");

        // 核心断言：可见卡数必须刚好等于列数 —— 少一张会留空格、多一张会折行
        Assert.True(
            visible == columns,
            $"{level}（{(isCompressFlow ? "压缩" : "解压")}）可见 {visible} 张卡、列数 {columns}，" +
            $"应相等（多出 {visible - columns} 张会折到第二行）");

        // 布局层面的兜底：网格总高应等于单张卡高度（两行会是 ~2 倍）
        Assert.True(
            gridHeight < cardHeight * 1.5,
            $"{level}（{(isCompressFlow ? "压缩" : "解压")}）网格高 {gridHeight:F1} 超过单卡高 {cardHeight:F1} 的 1.5 倍，" +
            "卡片实际排成了多行");
    }

    /// <summary>「跳过」卡只在详细档出现，极简 / 标准没有（这正是本次回归的病灶）。</summary>
    [AvaloniaTheory]
    [InlineData(ProgressDetailLevel.Minimal, true)]
    [InlineData(ProgressDetailLevel.Minimal, false)]
    [InlineData(ProgressDetailLevel.Standard, true)]
    [InlineData(ProgressDetailLevel.Standard, false)]
    public void SkippedCard_HiddenOnMinimalAndStandard(ProgressDetailLevel level, bool isCompressFlow)
    {
        var window = new ProgressWindow("lite-cards");
        var vm = (ProgressViewModel)window.DataContext!;
        vm.IsCompressFlow = isCompressFlow;
        vm.DetailLevel = level;
        window.Show();
        Settle(window);

        var grid = window.GetVisualDescendants()
            .OfType<UniformGrid>()
            .First(g => g.Classes.Contains("liteCards"));
        var skippedCard = grid.Children
            .OfType<Controls.StatCard>()
            .LastOrDefault(c => c.Icon == "⏭");

        Assert.NotNull(skippedCard);
        Assert.False(skippedCard!.IsVisible, $"{level}（{(isCompressFlow ? "压缩" : "解压")}）不应显示「跳过」卡");

        window.Close();
    }

    /// <summary>详细档：压缩 8 张（无出错）/ 解压 9 张（含出错），对应列数 8 / 9。</summary>
    [AvaloniaFact]
    public void Detailed_SkippedAlways_AndFailedOnlyOnExtract()
    {
        var compressed = Measure(ProgressDetailLevel.Detailed, true);
        Assert.Equal(8, compressed.columns);

        var extracted = Measure(ProgressDetailLevel.Detailed, false);
        Assert.Equal(9, extracted.columns);
    }
}
