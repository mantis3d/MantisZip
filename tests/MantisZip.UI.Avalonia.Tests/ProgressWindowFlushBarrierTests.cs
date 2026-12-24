using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 进度窗口「终态屏障」回归：<see cref="ProgressWindow.FlushPendingReportsAsync"/>。
///
/// 背景：引擎在后台线程逐帧上报，<c>CreateBackgroundProgress</c> 以
/// <see cref="DispatcherPriority.Background"/> 投递到 UI 线程；而操作返回后的
/// <c>SetComplete</c> / <c>SetErrorSummary</c> / 批处理行收尾都是 UI 线程上的同步调用。
/// 于是最后几帧（逐条目统计、红/黄摘要来源、<c>UpdateBatchItemStatus</c> 行状态）
/// 还排在队列里，终态却已把 VM 冻结（<c>_finalElapsed</c> 非空后逐帧上报被早退丢弃）。
/// 这些用例用真实窗口 + 真实 Background 队列复现该竞态，钉住「先 flush、再写终态」的契约。
/// </summary>
public class ProgressWindowFlushBarrierTests
{
    /// <summary>无头宿主缺 App 资源（规则 25）：窗口的 SetComplete / InitBatchMode 会 FindResource 图标，需临时并入。</summary>
    private static (ProgressWindow Window, ProgressViewModel Vm, AppIconResources Icons) CreateShownWindow()
    {
        var icons = new AppIconResources();
        var window = new ProgressWindow("flush-barrier-test");
        window.Show();
        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);
        return (window, vm, icons);
    }

    private static TimeSpan? ReadFinalElapsed(ProgressViewModel vm)
    {
        var field = typeof(ProgressViewModel)
            .GetField("_finalElapsed", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (TimeSpan?)field!.GetValue(vm);
    }

    /// <summary>
    /// 用例 1：屏障把完成前已入队的逐条目/汇总上报全部消化掉，统计卡计数与第三行字节完整。
    /// 没有 <c>await window.FlushPendingReportsAsync()</c> 时，紧随其后的同步 SetComplete
    /// 会先冻结 <c>_finalElapsed</c>，这些 Background 上报全被早退丢弃（计数 0、字节保持「—」）。
    /// </summary>
    [AvaloniaFact]
    public async Task ReportsQueuedBeforeComplete_AreApplied_AfterFlush_AndStatsCardsStayComplete()
    {
        var (window, vm, icons) = CreateShownWindow();
        try
        {
            var reporter = ProgressWindow.CreateBackgroundProgress(window);
            const long mb = 1024 * 1024;

            reporter.Report(new ArchiveProgress
            {
                EntryKey = "a.bin", EntryStatus = ArchiveEntryStatus.Skipped,
                EntryFailureReason = EntryFailureReason.PermissionDenied, FileTotalBytes = 1 * mb,
            });
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "b.bin", EntryStatus = ArchiveEntryStatus.Skipped, FileTotalBytes = 2 * mb,
            });
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "c.bin", EntryStatus = ArchiveEntryStatus.Failed,
                EntryFailureReason = EntryFailureReason.IoFailed, EntryErrorDetail = "disk full", FileTotalBytes = 4 * mb,
            });
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "d.bin", EntryStatus = ArchiveEntryStatus.Overwritten, FileTotalBytes = 8 * mb,
            });
            reporter.Report(new ArchiveProgress
            {
                PercentComplete = 100, TotalBytes = 15 * mb, ProcessedBytes = 15 * mb,
                SkippedFiles = 2, FailedFiles = 1, OverwrittenFiles = 1,
            });

            // 已 Report 但还没泵队列：UI 仍是初始值（证明复现的是真实排队竞态，而不是同步调用）
            Assert.Equal(0, vm.StatsSkippedCount);
            Assert.Equal("—", vm.StatsSkippedSize);

            await window.FlushPendingReportsAsync();
            window.SetComplete("done");

            Assert.Equal(2, vm.StatsSkippedCount);
            Assert.Equal(1, vm.StatsFailedCount);
            Assert.Equal(1, vm.StatsOverwrittenCount);
            Assert.Equal(FormatUtil.FormatSize(3 * mb), vm.StatsSkippedSize);
            Assert.Equal(FormatUtil.FormatSize(4 * mb), vm.StatsFailedSize);
            Assert.Equal(FormatUtil.FormatSize(8 * mb), vm.StatsOverwrittenSize);
        }
        finally
        {
            window.Close();
            icons.Dispose();
        }
    }

    /// <summary>
    /// 用例 2：红/黄摘要的收集也走同一队列——完成前已入队的带原因条目，
    /// flush 之后 SetComplete 仍保留 <see cref="ProgressViewModel.HasErrors"/> /
    /// <see cref="ProgressViewModel.HasSkippedEntries"/> 与对应摘要文本（含详情 tooltip）。
    /// </summary>
    [AvaloniaFact]
    public async Task QueuedFailureAndSkippedEntries_BuildRedAndYellowSummaries_AfterFlush()
    {
        var (window, vm, icons) = CreateShownWindow();
        try
        {
            var reporter = ProgressWindow.CreateBackgroundProgress(window);
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "broken.bin", EntryStatus = ArchiveEntryStatus.Failed,
                EntryFailureReason = EntryFailureReason.IoFailed, EntryErrorDetail = "disk full", FileTotalBytes = 10,
            });
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "locked.bin", EntryStatus = ArchiveEntryStatus.Skipped,
                EntryFailureReason = EntryFailureReason.PermissionDenied, FileTotalBytes = 20,
            });

            Assert.False(vm.HasErrors);
            Assert.False(vm.HasSkippedEntries);

            await window.FlushPendingReportsAsync();
            window.SetComplete("done");

            Assert.True(vm.HasErrors);
            Assert.True(vm.HasSkippedEntries);
            Assert.Contains("broken.bin", vm.ErrorSummaryText);
            Assert.Contains("locked.bin", vm.SkippedSummaryText);
            Assert.Contains("disk full", vm.ErrorSummaryTooltip);
            Assert.True(vm.KeepOpenOnComplete, "红段摘要出现后终态应自动压钉，等待用户查看");
        }
        finally
        {
            window.Close();
            icons.Dispose();
        }
    }

    /// <summary>
    /// 用例 3：屏障只保证「屏障入队前」的工作；真正在 SetComplete 之后才到的上报
    /// 仍必须被终态早退丢弃（不能因为加了 flush 就让完成态被后续迟到帧改写）。
    /// </summary>
    [AvaloniaFact]
    public async Task ReportsArrivingAfterComplete_AreStillDiscarded_EvenAfterQueueIsPumped()
    {
        var (window, vm, icons) = CreateShownWindow();
        try
        {
            var reporter = ProgressWindow.CreateBackgroundProgress(window);
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "before.bin", EntryStatus = ArchiveEntryStatus.Skipped, FileTotalBytes = 1024,
            });
            await window.FlushPendingReportsAsync();
            window.SetComplete("done");

            var skippedSizeAfterComplete = vm.StatsSkippedSize;
            var processedCountAfterComplete = vm.StatsCompletedCount;
            Assert.NotEqual("—", skippedSizeAfterComplete);

            // 终态之后才迟到：排进 Background 队列并泵完
            reporter.Report(new ArchiveProgress
            {
                EntryKey = "late.bin", EntryStatus = ArchiveEntryStatus.Failed,
                EntryFailureReason = EntryFailureReason.IoFailed, FileTotalBytes = 4096,
            });
            reporter.Report(new ArchiveProgress
            {
                PercentComplete = 40, ProcessedFiles = 1, TotalFiles = 9, FailedFiles = 7,
            });
            await window.FlushPendingReportsAsync();

            Assert.Equal(100, vm.PercentComplete);
            Assert.Equal(skippedSizeAfterComplete, vm.StatsSkippedSize);
            Assert.Equal(processedCountAfterComplete, vm.StatsCompletedCount);
            Assert.Equal(0, vm.StatsFailedCount);
            Assert.False(vm.HasErrors);
        }
        finally
        {
            window.Close();
            icons.Dispose();
        }
    }

    /// <summary>
    /// 用例 4：UI 线程上的 SetComplete 保持同步语义——调用返回时 <c>_finalElapsed</c> 已冻结、
    /// 进度已写 100。屏障是 <c>await</c> 而非阻塞，且不改变 SetComplete 自身的同步契约。
    /// </summary>
    [AvaloniaFact]
    public async Task SetComplete_OnUiThread_StillFreezesElapsedSynchronously()
    {
        var (window, vm, icons) = CreateShownWindow();
        try
        {
            await window.FlushPendingReportsAsync();
            Assert.Null(ReadFinalElapsed(vm));

            window.SetComplete("done");

            // 同步调用：没有 await 间隔，字段已冻结
            Assert.NotNull(ReadFinalElapsed(vm));
            Assert.Equal(100, vm.PercentComplete);
            Assert.Equal(100, vm.FilePercentComplete);
        }
        finally
        {
            window.Close();
            icons.Dispose();
        }
    }

    /// <summary>
    /// 用例 5：批处理行状态同样以 Background 入队（UpdateBatchItemStatus 从后台线程调用 =
    /// <see cref="Dispatcher.UIThread.Post"/>）；presenter 先 flush 再 FinalizeBatch + SetComplete，
    /// 行状态 / 失败信息 / 压钉必须落到位。没有屏障时同步 FinalizeBatch 会把还在队列里的
    /// Failed 行收成 Completed，失败态丢失。
    /// </summary>
    [AvaloniaFact]
    public async Task BatchRowUpdates_QueuedAtBackground_AreApplied_BeforeFinalizeBatchAndComplete()
    {
        var (window, vm, icons) = CreateShownWindow();
        try
        {
            window.InitBatchMode(new[] { "a.zip", "b.zip" });

            // 模拟后台线程的两条 DispatchIfNeeded(..., Background) 投递（与 UpdateBatchItemStatus 实际路径一致）
            Dispatcher.UIThread.Post(() => window.UpdateBatchItemStatus(0, BatchItemStatus.Completed),
                DispatcherPriority.Background);
            Dispatcher.UIThread.Post(() => window.UpdateBatchItemStatus(1, BatchItemStatus.Failed, "boom"),
                DispatcherPriority.Background);

            Assert.Equal(BatchItemStatus.Pending, vm.BatchItems![0].Status);
            Assert.Equal(BatchItemStatus.Pending, vm.BatchItems![1].Status);
            Assert.False(vm.HasFailures);

            await window.FlushPendingReportsAsync();
            window.FinalizeBatch();
            window.SetComplete("done");

            Assert.Equal(BatchItemStatus.Completed, vm.BatchItems![0].Status);
            Assert.Equal(BatchItemStatus.Failed, vm.BatchItems![1].Status);
            Assert.Equal(100, vm.BatchItems[0].Progress);
            Assert.Equal("boom", vm.BatchItems[1].ErrorMessage);
            Assert.True(vm.HasFailures);
            Assert.True(vm.KeepOpenOnComplete);
        }
        finally
        {
            window.Close();
            icons.Dispose();
        }
    }
}
