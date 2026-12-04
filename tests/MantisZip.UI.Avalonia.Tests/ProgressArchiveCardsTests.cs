using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MantisZip.Core.Abstractions;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 压缩端**包级**统计卡（跳过 / 出错 / 已覆盖 / 追加 / 重命名 个包）的显隐与取值。
/// </summary>
/// <remarks>
/// 回归背景（2026-12-04）：压缩端的产物是**压缩包**，此前却按条目计数 ——
/// 完整档在压缩批处理时只有 3 张卡，比列表档的 5 张还少；「已覆盖」整卡被
/// <c>ShowOverwrittenConflictCard => !IsCompressFlow</c> 藏掉，因为压缩端从未记账。
/// </remarks>
public class ProgressArchiveCardsTests
{
    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static (ProgressWindow window, ProgressViewModel vm) CreateFull(
        bool isCompressFlow, IReadOnlyList<string>? batchPaths = null)
    {
        var window = new ProgressWindow("package-cards");
        var vm = (ProgressViewModel)window.DataContext!;
        vm.IsCompressFlow = isCompressFlow;
        vm.DetailLevel = ProgressDetailLevel.Full;
        window.Width = 900;
        // 走 VM 入口而非窗口入口：窗口版还要 FindResource("IconPause")，无头宿主没有资源字典，
        // 会抛 InvalidCastException(UnsetValueType → Geometry)。包级卡的显隐只依赖 _isBatchMode。
        if (batchPaths is not null)
            vm.InitBatchMode(batchPaths);
        window.Show();
        Settle(window);
        return (window, vm);
    }

    private static List<StatCardProbe> VisibleCards(ProgressWindow window)
    {
        var cards = window.GetVisualDescendants().OfType<Controls.StatCard>().ToList();
        return cards
            .Select(c => new StatCardProbe(c.Title ?? string.Empty, c.IsEffectivelyVisible))
            .ToList();
    }

    private sealed record StatCardProbe(string Title, bool Visible);

    private static List<string> ExpectedPackagePrefixes() => new()
    {
        "跳过", "出错", "已覆盖", "追加", "重命名",
    };

    // ==================================================================
    // 1. 压缩 + 批处理 + 数据 ⇒ 五张包级卡都出现
    // ==================================================================

    [AvaloniaFact]
    public void CompressBatch_ShowsAllPackageCards_WhenValuesPresent()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip" });
        try
        {
            Assert.True(vm.IsPackageCardsVisible);

            vm.SetProgress(new ArchiveProgress
            {
                PercentComplete = 50,
                ProcessedFiles = 1,
                TotalFiles = 2,
                SkippedArchives = 1,
                FailedArchives = 1,
                OverwrittenArchives = 1,
                AddedArchives = 1,
                RenamedArchives = 1,
            });
            Settle(window);

            var titles = VisibleCards(window).Where(c => c.Visible).Select(c => c.Title).ToList();
            foreach (var prefix in ExpectedPackagePrefixes())
                Assert.Contains(titles, t => t.Contains(prefix, StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 2. 单包压缩 ⇒ 整组消失
    // ==================================================================

    [AvaloniaFact]
    public void CompressSingle_NoBatch_HidesPackageCards()
    {
        var (window, vm) = CreateFull(true);
        try
        {
            Assert.False(vm.IsBatchFlow);
            Assert.False(vm.IsPackageCardsVisible);
            Assert.False(vm.ShowSeparatorBeforeEntryCards);

            var titles = VisibleCards(window).Where(c => c.Visible).Select(c => c.Title).ToList();
            Assert.DoesNotContain(titles, t => t.Contains("个包", StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 3. 解压流程 ⇒ 整组消失（无论是否批处理）
    // ==================================================================

    [AvaloniaFact]
    public void ExtractFlow_HidesPackageCards_EvenInBatch()
    {
        var (window, vm) = CreateFull(false, new[] { @"C:\a\1.7z", @"C:\a\2.7z" });
        try
        {
            Assert.False(vm.IsPackageCardsVisible);
            Assert.False(vm.ShowSeparatorBeforeEntryCards);

            var titles = VisibleCards(window).Where(c => c.Visible).Select(c => c.Title).ToList();
            Assert.DoesNotContain(titles, t => t.Contains("个包", StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 4. 事件型三卡 0 值时隐藏，跳过 / 出错常驻
    // ==================================================================

    [AvaloniaFact]
    public void ZeroValues_HideEventCards_KeepSkippedAndFailed()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip" });
        try
        {
            vm.SetProgress(new ArchiveProgress
            {
                PercentComplete = 10,
                ProcessedFiles = 0,
                TotalFiles = 2,
                SkippedArchives = 0,
                FailedArchives = 0,
                OverwrittenArchives = 0,
                AddedArchives = 0,
                RenamedArchives = 0,
            });
            Settle(window);

            Assert.True(vm.IsPackageCardsVisible);
            Assert.False(vm.ShowOverwrittenArchivesCard);
            Assert.False(vm.ShowAddedArchivesCard);
            Assert.False(vm.ShowRenamedArchivesCard);

            var titles = VisibleCards(window).Where(c => c.Visible).Select(c => c.Title).ToList();
            Assert.Contains(titles, t => t.Contains("跳过", StringComparison.Ordinal));
            Assert.Contains(titles, t => t.Contains("出错", StringComparison.Ordinal));
            Assert.DoesNotContain(titles, t => t.Contains("已覆盖", StringComparison.Ordinal));
            Assert.DoesNotContain(titles, t => t.Contains("追加", StringComparison.Ordinal));
            Assert.DoesNotContain(titles, t => t.Contains("重命名", StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 5. 取值到达卡片
    // ==================================================================

    [AvaloniaFact]
    public void ArchiveCounts_ReachCardValues()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip", @"C:\a\3.zip" });
        try
        {
            vm.SetProgress(new ArchiveProgress
            {
                PercentComplete = 100,
                ProcessedFiles = 3,
                TotalFiles = 3,
                SkippedArchives = 2,
                FailedArchives = 1,
            });
            Settle(window);

            Assert.Equal(2, vm.StatsSkippedArchivesCount);
            Assert.Equal(1, vm.StatsFailedArchivesCount);
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 6. 包级与条目级互不覆盖
    // ==================================================================

    [AvaloniaFact]
    public void PackageAndEntryCounters_DoNotOverwriteEachOther()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip" });
        try
        {
            vm.SetProgress(new ArchiveProgress
            {
                PercentComplete = 50,
                ProcessedFiles = 1,
                TotalFiles = 2,
                SkippedFiles = 7,          // 条目级：包内 7 个文件读不出
                SkippedArchives = 1,       // 包级：1 个包整体被跳过
            });
            Settle(window);

            Assert.Equal(7, vm.StatsSkippedCount);
            Assert.Equal(1, vm.StatsSkippedArchivesCount);
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 7. 切流程时整组跟着翻转
    // ==================================================================

    [AvaloniaFact]
    public void TogglingCompressFlow_FlipsPackageCardVisibility()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip" });
        try
        {
            Assert.True(vm.IsPackageCardsVisible);

            vm.IsCompressFlow = false;
            Settle(window);
            Assert.False(vm.IsPackageCardsVisible);
            Assert.False(vm.ShowSeparatorBeforeEntryCards);

            vm.IsCompressFlow = true;
            Settle(window);
            Assert.True(vm.IsPackageCardsVisible);
            Assert.True(vm.ShowSeparatorBeforeEntryCards);
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 8. 包级卡「标题 / 数值」分工：标题是纯短标签，单位在数值上
    //    （2026-12-04 真机取证修的回归：旧写法标题吃带 {0} 的整句、传空串，
    //      渲染成「跳过  个包」，数值又是裸数字）
    // ==================================================================

    [AvaloniaFact]
    public void PackageCardLabels_AreShortTags_WithUnitOnValue()
    {
        var (window, vm) = CreateFull(true, new[] { @"C:\a\1.zip", @"C:\a\2.zip" });
        try
        {
            var labels = new[]
            {
                vm.StatsSkippedArchivesLabel,
                vm.StatsFailedArchivesLabel,
                vm.StatsOverwrittenArchivesLabel,
                vm.StatsAddedArchivesLabel,
                vm.StatsRenamedArchivesLabel,
            };

            foreach (var label in labels)
            {
                // 标题里不能残留格式化占位（旧 bug 的形态）也不能为空
                Assert.False(string.IsNullOrWhiteSpace(label));
                Assert.DoesNotContain("{0}", label, StringComparison.Ordinal);
                Assert.DoesNotContain("  ", label, StringComparison.Ordinal);
            }

            vm.SetProgress(new ArchiveProgress
            {
                PercentComplete = 100,
                ProcessedFiles = 2,
                TotalFiles = 2,
                SkippedArchives = 3,
                FailedArchives = 1,
            });
            Settle(window);

            // 数值带单位（「3 个包」），与右半条目级的裸数字「0」区分
            Assert.Equal(
                LocalizationManager.T("Progress_Stats_ArchiveCountFmt", 3L),
                vm.StatsSkippedArchivesValue);
            Assert.Equal(
                LocalizationManager.T("Progress_Stats_ArchiveCountFmt", 1L),
                vm.StatsFailedArchivesValue);
            Assert.NotEqual("3", vm.StatsSkippedArchivesValue);
        }
        finally { window.Close(); }
    }

    // ==================================================================
    // 9. 轻量详细档不受影响：仍是 8 列（压缩）/ 9 列（解压）
    // ==================================================================

    [AvaloniaTheory]
    [InlineData(true, 8)]
    [InlineData(false, 9)]
    public void LiteDetailed_ColumnCountUnchanged(bool isCompressFlow, int expected)
    {
        var window = new ProgressWindow("lite-detail");
        try
        {
            var vm = (ProgressViewModel)window.DataContext!;
            vm.IsCompressFlow = isCompressFlow;
            vm.DetailLevel = ProgressDetailLevel.Detailed;
            window.Width = 900;
            window.Show();
            Settle(window);

            Assert.Equal(expected, vm.LiteColumns);
            // 详细档不应出现任何包级卡（包级卡只在完整档）
            var titles = VisibleCards(window).Where(c => c.Visible).Select(c => c.Title).ToList();
            Assert.DoesNotContain(titles, t => t.Contains("个包", StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }
}
