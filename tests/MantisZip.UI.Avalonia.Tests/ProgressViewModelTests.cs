using System.Linq;
using System.Reflection;
using Avalonia.Headless.XUnit;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Controls;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

public class ProgressViewModelTests
{
    [Fact]
    public void UpdateBatchItemName_ReplacesPlannedNameWithResolvedArchive()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { @"C:\out\a.zip", @"C:\out\b.zip" });
        Assert.NotNull(vm.BatchItems);

        var changed = new List<string?>();
        vm.BatchItems![1].PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.UpdateBatchItemName(1, @"C:\out\a (2).zip");

        // 列表行名与完整路径都换成实际写出的包（BatchItem.Name 必须带通知，否则列表不刷新）
        Assert.Equal("a (2).zip", vm.BatchItems![1].Name);
        Assert.Equal(@"C:\out\a (2).zip", vm.BatchItems![1].FullPath);
        Assert.Contains(nameof(BatchItem.Name), changed);
    }

    [Fact]
    public void UpdateBatchItemName_CurrentItem_AlsoUpdatesInfoAreaFileName()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { @"C:\out\a.zip" });
        vm.SetCurrentBatchItem(0);
        Assert.Equal("a.zip", vm.FileName);

        vm.UpdateBatchItemName(0, @"C:\out\a (2).zip");

        Assert.Equal("a (2).zip", vm.FileName);
    }

    [Fact]
    public void UpdateBatchItemName_OutOfRangeOrEmpty_IsIgnored()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { @"C:\out\a.zip" });

        vm.UpdateBatchItemName(5, @"C:\out\x.zip");
        vm.UpdateBatchItemName(0, "   ");

        Assert.Equal("a.zip", vm.BatchItems![0].Name);
        Assert.Equal(@"C:\out\a.zip", vm.BatchItems![0].FullPath);
    }

    [Fact]
    public void Constructor_Defaults()
    {
        var vm = new ProgressViewModel();
        Assert.Equal(0, vm.PercentComplete);
        Assert.Equal(0, vm.FilePercentComplete);
        Assert.Null(vm.FileName);
        Assert.Null(vm.StatusMessage);
        Assert.False(vm.IsIndeterminate);
    }

    [Fact]
    public void SetProgress_UpdatesProperties()
    {
        var vm = new ProgressViewModel();
        var progress = new ArchiveProgress
        {
            PercentComplete = 50,
            FilePercentComplete = 75.0,
            CurrentFile = "file.txt",
        };

        vm.SetProgress(progress);

        Assert.Equal(50, vm.PercentComplete);
        Assert.Equal(75, vm.FilePercentComplete);
        Assert.Equal("file.txt", vm.FileName);
        Assert.False(vm.IsIndeterminate);
    }

    [Fact]
    public void SetProgress_NullFilePercent_SetsToZero()
    {
        var vm = new ProgressViewModel();
        var progress = new ArchiveProgress
        {
            PercentComplete = 30,
            FilePercentComplete = null,
            CurrentFile = "file.txt",
        };

        vm.SetProgress(progress);

        Assert.Equal(30, vm.PercentComplete);
        Assert.Equal(0, vm.FilePercentComplete);
        Assert.Equal("file.txt", vm.FileName);
        Assert.False(vm.IsIndeterminate);
    }

    [Fact]
    public void SetProgress_SetsFileName()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { CurrentFile = "test.bin" });
        Assert.Equal("test.bin", vm.FileName);
    }

    [Fact]
    public void StatusMessage_DirectSet()
    {
        var vm = new ProgressViewModel();
        vm.StatusMessage = "Working...";
        Assert.Equal("Working...", vm.StatusMessage);
    }

    [Fact]
    public void CancelCommand_TriggersCancellation()
    {
        var vm = new ProgressViewModel();
        vm.InitCancellation();
        Assert.False(vm.CancellationToken.IsCancellationRequested);

        vm.CancelCommand.Execute(null);

        Assert.True(vm.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void CancelCommand_WithoutInit_DoesNotThrow()
    {
        var vm = new ProgressViewModel();
        var exception = Record.Exception(() => vm.CancelCommand.Execute(null));
        Assert.Null(exception);
    }

    [Fact]
    public void PercentComplete_ClampsTo100()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 150 });
        Assert.Equal(100, vm.PercentComplete);
    }

    [Fact]
    public void PercentComplete_Negative_ClampsTo0()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { PercentComplete = -10 });
        Assert.Equal(0, vm.PercentComplete);
    }

    // ════════════════════════════════════════════
    //  T11: 顶部内容模式 / 信息量分级 / 并行度显隐
    // ════════════════════════════════════════════

    [Fact]
    public void ContentMode_ExposesThreeModes()
    {
        var vm = new ProgressViewModel();

        // 默认 Detailed（构造后无需赋值即生效；窗口构造时按 AppSettings 持久化值覆盖）
        Assert.Equal(ProgressContentMode.Detailed, vm.ContentMode);
        Assert.False(vm.IsSimpleMode);
        Assert.True(vm.IsDetailedMode);
        Assert.False(vm.IsListMode);

        // 收集派生属性变更通知（集中通知模式：一次赋值应同时通知三个派生属性）
        var notified = new List<string>();
        vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? string.Empty);

        // Detailed：三者恰好一个为 true
        vm.ContentMode = ProgressContentMode.Detailed;
        Assert.Equal(ProgressContentMode.Detailed, vm.ContentMode);
        Assert.False(vm.IsSimpleMode);
        Assert.True(vm.IsDetailedMode);
        Assert.False(vm.IsListMode);
        Assert.Equal(1, new[] { vm.IsSimpleMode, vm.IsDetailedMode, vm.IsListMode }.Count(b => b));

        // List：三者恰好一个为 true
        vm.ContentMode = ProgressContentMode.List;
        Assert.Equal(ProgressContentMode.List, vm.ContentMode);
        Assert.False(vm.IsSimpleMode);
        Assert.False(vm.IsDetailedMode);
        Assert.True(vm.IsListMode);
        Assert.Equal(1, new[] { vm.IsSimpleMode, vm.IsDetailedMode, vm.IsListMode }.Count(b => b));

        // 回到 Simple
        vm.ContentMode = ProgressContentMode.Simple;
        Assert.True(vm.IsSimpleMode);
        Assert.False(vm.IsDetailedMode);
        Assert.False(vm.IsListMode);
        Assert.Equal(1, new[] { vm.IsSimpleMode, vm.IsDetailedMode, vm.IsListMode }.Count(b => b));

        // 属性变更通知确实触发（派生属性集中通知）
        Assert.Contains(nameof(vm.IsSimpleMode), notified);
        Assert.Contains(nameof(vm.IsDetailedMode), notified);
        Assert.Contains(nameof(vm.IsListMode), notified);
    }

    // channel-info：详细门禁已移除，详细模式常显；非并行由单行通道承载。
    [Fact]
    public void SetCurrentBatchItem_DetailedMode_NoLongerFallsBackToSimple()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.ContentMode = ProgressContentMode.Detailed;
        vm.SetCurrentBatchItem(0);
        Assert.Equal(ProgressContentMode.Detailed, vm.ContentMode);
    }

    [Fact]
    public void SetProgress_NonParallel_SynthesizesSingleChannelRow()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "docs/a.txt",
            PercentComplete = 40,
            FileTotalBytes = 400,
            BatchTotalBytes = 1000,
            BatchProcessedBytes = 400,
        });
        var rows = vm.ParallelBatchItems;
        Assert.Single(rows);
        Assert.False(rows[0].IsParallel);
        Assert.Equal("docs", rows[0].DirectoryText);
        Assert.Equal("a.txt", rows[0].FileNameText);
        Assert.Equal("400 B", rows[0].FileSizeText);        // 左区文件大小
        Assert.Contains("400 B/1000 B", rows[0].InfoText);  // 右区字节进度
        // 2026-10-10 修订（D2/D8/D10）：单行右区仅信息列——底纹/百分比与底部总进度重复，不再填充
        Assert.Equal(string.Empty, rows[0].PctDetailText);
        Assert.Equal(0.0, rows[0].BatchRatio);
        Assert.True(rows[0].ShowRightRegion);               // 信息列非空 → 右区显示
    }

    // 2026-10-10 修订（决策 b）：单行信息列为空（7z 压缩/解压无字节无压缩率）→ 整右区隐藏，左区占满
    [Fact]
    public void SetProgress_NonParallel_NoBytesNoRatio_HidesRightRegion()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "docs/a.txt",
            PercentComplete = 40,
            // 不填 BatchTotalBytes/CompressionRatio → InfoText 为空
        });
        var row = Assert.Single(vm.ParallelBatchItems);
        Assert.False(row.IsParallel);
        Assert.Equal(string.Empty, row.InfoText);
        Assert.False(row.ShowRightRegion);
    }

    // 并行行右区恒显（序号/底纹/百分比有效），即使信息列为空
    [Fact]
    public void ParallelRow_EmptyInfoText_StillShowsRightRegion()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "a.txt",
            BatchIndex = 0,
            BatchCount = 2,
            BatchPercentComplete = 50,
        });
        var row = vm.ParallelBatchItems[0];
        Assert.True(row.IsParallel);
        Assert.True(row.ShowRightRegion);
    }

    // 预测试/收集阶段的非批次上报会先合成一条 IsParallel=false 单行（占索引 0）；
    // 首个并行批次上报必须清掉它，否则 batch 0 写进只读 IsParallel 的行 → 底纹（批次进度条）/
    // 序号/N% 全部永久隐藏（看似「第一批次进度条恒 0」），且后续行序号从 2 起。
    [Fact]
    public void SetProgress_PreTestSingleRow_ThenParallel_BatchZeroGetsParallelRow()
    {
        var vm = new ProgressViewModel();
        // 1) 大包预测试状态上报（无 BatchIndex / EntryKey）→ 合成单通道行
        vm.SetProgress(new ArchiveProgress { CurrentFile = "STATUS_TESTING_PARALLEL_DEGREE", PercentComplete = 0 });
        var single = Assert.Single(vm.ParallelBatchItems);
        Assert.False(single.IsParallel);

        // 2) batch 1 先到（补洞创建），batch 0 随后
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "b1.txt", BatchIndex = 1, BatchCount = 2,
            BatchPercentComplete = 40, BatchTotalBytes = 100, BatchProcessedBytes = 40,
        });
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "b0.txt", BatchIndex = 0, BatchCount = 2,
            BatchPercentComplete = 25, BatchTotalBytes = 200, BatchProcessedBytes = 50,
        });

        var rows = vm.ParallelBatchItems;
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.True(r.IsParallel));   // 无残留非并行单行
        Assert.Equal(1, rows[0].Index);                     // 序号 1（不是从 2 起）
        Assert.Equal(2, rows[1].Index);
        Assert.Equal(25, rows[0].Percent);
        Assert.Equal("25%", rows[0].PctDetailText);         // 第一行百分比不再被 IsVisible 吞掉
        Assert.Equal(40, rows[1].Percent);
    }

    [Fact]
    public void SetProgress_Parallel_MarksRowsIsParallel()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "a.txt",
            BatchIndex = 0,
            BatchCount = 2,
            BatchPercentComplete = 50,
            TotalBytes = 10,
            ProcessedBytes = 5,
        });
        Assert.True(vm.ParallelBatchItems[0].IsParallel);
    }

    // P1 回归：预选详细模式下，首个并行行到达必须通知 HasParallelChannel
    // （防 CollectionChanged 只通知 HasParallelBatches 的通知缺口）
    [Fact]
    public void ParallelBatchRowAdded_RaisesHasParallelChannelNotification()
    {
        var vm = new ProgressViewModel();
        vm.ContentMode = ProgressContentMode.Detailed;   // 预选详细（门禁已移除，允许）
        var raised = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProgressViewModel.HasParallelChannel)) raised = true;
        };
        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "a.txt",
            BatchIndex = 0,
            BatchCount = 2,
            BatchPercentComplete = 10,
        });
        Assert.True(raised);
    }

    // ════ 逐文件压缩率计划（progress-file-compression-ratio）════

    [Fact]
    public void UpdateEntryStatus_WithCompressedBytes_SetsCompressedSize()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("docs/a.txt", "a.txt", 1000L) });
        vm.UpdateEntryStatus("docs/a.txt", EntryRowState.Completed, null, fileSize: 1000, compressedBytes: 500);
        var row = vm.EntryItems[0];
        Assert.Equal(500, row.CompressedSize);
        Assert.Contains("500 B", row.CompressedText);
        Assert.Contains("50%", row.CompressedText);
    }

    [Fact]
    public void UpdateEntryStatus_WithoutCompressedBytes_LeavesCompressedTextEmpty()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 1000L) });
        vm.UpdateEntryStatus("a.txt", EntryRowState.Completed, null);
        Assert.Equal(string.Empty, vm.EntryItems[0].CompressedText);
    }

    [Fact]
    public void SetProgress_TotalCompressedBytes_PopulatesOverallSummary()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalBytes = 1000, PercentComplete = 100, TotalCompressedBytes = 600 });
        Assert.True(vm.HasOverallCompression);
        Assert.Contains("600 B", vm.OverallCompressionText);
        Assert.Contains("60%", vm.OverallCompressionText);
    }

    // T16 / 2026-12-04 并卡：压缩汇总从三张（压缩前 / 压缩后 / 压缩率）并成一张「体积」卡。
    // 主值 = 压缩前大小、副值 = 「→ 压缩后」；压缩率移进矮条（FooterCompressionText），
    // 文件数移进矮条（FooterTotalFilesText），因此「体积」卡不再有第三行的条目数。
    [Fact]
    public void CompressionStatCards_PopulateAfterBackfill_AndTotalSizeCardYields()
    {
        var vm = new ProgressViewModel();
        // 回填前：卡值全是破折号，「总大小」卡接管
        Assert.False(vm.HasStatsCompression);
        Assert.Equal("—", vm.StatsBeforeSize);
        Assert.Equal("—", vm.StatsVolumeSubValue);
        Assert.Equal("—", vm.StatsRatioValue);

        vm.SetProgress(new ArchiveProgress { TotalBytes = 1000, PercentComplete = 100, TotalCompressedBytes = 600 });

        Assert.True(vm.HasStatsCompression);
        Assert.Contains("1000", vm.StatsBeforeSize.Replace(",", string.Empty, StringComparison.Ordinal));
        // 副值带箭头：整行其它卡都是「数量在上 / 大小在下」，这张反过来，箭头消歧义
        Assert.Contains("600", vm.StatsVolumeSubValue);
        Assert.Contains("→", vm.StatsVolumeSubValue, StringComparison.Ordinal);
        Assert.Equal("60%", vm.StatsRatioValue);
        // 互斥：压缩结论一出来，「总大小」卡立刻让位
        Assert.False(vm.ShowStatsTotalSizeCard);
    }

    // 并卡后压缩率只留在矮条：完整档写纯百分比（体积卡已有两个绝对值），列表档写「大小 (率%)」。
    [Fact]
    public void FooterCompressionText_IsPercentInFullLevel_AndSizePercentInListLevel()
    {
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, TotalBytes = 1000, TotalCompressedBytes = 600 });

        vm.DetailLevel = ProgressDetailLevel.Full;
        Assert.True(vm.ShowFooterCompression);
        Assert.Equal("60%", vm.FooterCompressionText);

        vm.DetailLevel = ProgressDetailLevel.List;
        Assert.True(vm.ShowFooterCompression);
        Assert.Contains("60%", vm.FooterCompressionText);
        Assert.Contains("600", vm.FooterCompressionText);

        // 轻量三档整条矮条不显示
        vm.DetailLevel = ProgressDetailLevel.Detailed;
        Assert.False(vm.ShowFooterCompression);
    }

    // 并卡后文件数搬进矮条，且只在完整档显示（列表档「全部」卡第三行已含总数）。
    [Fact]
    public void FooterTotalFiles_ShowsInFullLevelOnly()
    {
        var vm = new ProgressViewModel();
        Assert.False(vm.ShowFooterTotalFiles); // 未上报 TotalFiles

        vm.SetProgress(new ArchiveProgress { PercentComplete = 50, TotalFiles = 7, ProcessedFiles = 3 });

        vm.DetailLevel = ProgressDetailLevel.Full;
        Assert.True(vm.ShowFooterTotalFiles);
        Assert.Contains("7", vm.FooterTotalFilesText);

        vm.DetailLevel = ProgressDetailLevel.List;
        Assert.False(vm.ShowFooterTotalFiles);
    }

    // T16：派生属性集中通知 —— 数值变了必须发通知，否则绑定（x:CompileBindings=False）不会刷新。
    [Fact]
    public void CompressionStatCards_RaisePropertyChanged_OnBackfill()
    {
        var vm = new ProgressViewModel();
        var seen = new List<string>();
        vm.PropertyChanged += (_, e) => seen.Add(e.PropertyName ?? string.Empty);

        vm.SetProgress(new ArchiveProgress { TotalBytes = 1000, PercentComplete = 100, TotalCompressedBytes = 600 });

        foreach (var name in new[]
                 {
                     "HasStatsCompression", "ShowStatsTotalSizeCard", "StatsBeforeSize",
                     "StatsVolumeSubValue", "StatsRatioValue", "FooterCompressionText",
                 })
        {
            Assert.Contains(name, seen);
        }
    }

    // T16：「压缩包」卡三行化 —— 第二行 当前/总数、第三行 当前包大小。
    [Fact]
    public void StatsArchiveCard_ShowsProgressAndCurrentArchiveSize()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip", "c.zip" });
        vm.SetCurrentBatchItem(1);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10, ProcessedFiles = 1, TotalFiles = 4, TotalBytes = 2048 });

        Assert.True(vm.HasStatsArchive);
        Assert.Equal("2/3", vm.StatsArchiveProgress);
        Assert.NotEqual("—", vm.StatsArchiveSize);

        // 切到下一个包时当前包大小必须归零 —— 否则第三行会一直显示上一个包的大小。
        // （第二行的序号仍要等该包首次 SetProgress 才刷新，与进度标签行同一份数据源。）
        vm.SetCurrentBatchItem(2);
        Assert.Equal("—", vm.StatsArchiveSize);

        vm.SetProgress(new ArchiveProgress { PercentComplete = 5, ProcessedFiles = 0, TotalFiles = 4, TotalBytes = 4096 });
        Assert.Equal("3/3", vm.StatsArchiveProgress);
        Assert.NotEqual("—", vm.StatsArchiveSize);
    }

    // 回归：压缩侧播种键含反斜杠（FileScanner），后置回填键为正斜杠（ZIP 条目键）——归一化后必须命中同一行，
    // 否则后置回填会新建 Size=0 的重复行，压缩率列恒空。
    [Fact]
    public void UpdateEntryStatus_BackslashSeededKey_MatchesSlashReportKey()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { (@"dir\sub\a.txt", "a.txt", 1000L) });
        vm.UpdateEntryStatus("dir/sub/a.txt", EntryRowState.Completed, null, fileSize: 1000, compressedBytes: 500);
        Assert.Single(vm.EntryItems);                 // 不新建重复行
        Assert.Equal(500, vm.EntryItems[0].CompressedSize);
        Assert.Contains("50%", vm.EntryItems[0].CompressedText);
    }

    [Fact]
    public void InfoDensity_ChangesVisibleDetailLevel()
    {
        var vm = new ProgressViewModel();

        // 默认 Full（2026-11-08 出厂默认由 Medium 改为 Full；统计卡可见、全部明细行显示）
        Assert.Equal(ProgressInfoDensity.Full, vm.InfoDensity);
        Assert.True(vm.IsFullDensity);
        Assert.False(vm.IsMinimalDensity);
        Assert.False(vm.IsMediumDensity);

        var notified = new List<string>();
        vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? string.Empty);

        // (Minimal, Medium, Full) 三元组 —— 三档必须产生三种不同组合
        var seen = new List<(bool Minimal, bool Medium, bool Full)>
        {
            (vm.IsMinimalDensity, vm.IsMediumDensity, vm.IsFullDensity),
        };

        vm.InfoDensity = ProgressInfoDensity.Minimal;
        Assert.True(vm.IsMinimalDensity);
        Assert.False(vm.IsMediumDensity);
        Assert.False(vm.IsFullDensity);
        seen.Add((vm.IsMinimalDensity, vm.IsMediumDensity, vm.IsFullDensity));

        vm.InfoDensity = ProgressInfoDensity.Medium;
        Assert.False(vm.IsMinimalDensity);
        Assert.True(vm.IsMediumDensity);
        Assert.False(vm.IsFullDensity);
        seen.Add((vm.IsMinimalDensity, vm.IsMediumDensity, vm.IsFullDensity));

        // 三档输出互不相同（Full 已在开头采集）
        Assert.Equal(3, seen.Distinct().Count());

        // 派生属性变更通知触发
        Assert.Contains(nameof(vm.IsMinimalDensity), notified);
        Assert.Contains(nameof(vm.IsMediumDensity), notified);
        Assert.Contains(nameof(vm.IsFullDensity), notified);
    }

    [Fact]
    public void ParallelDegree_ParallelStatVisibleOnlyWhenDegreeAtLeastTwo()
    {
        var vm = new ProgressViewModel();

        // 未接线（null）→ 隐藏
        Assert.Null(vm.ParallelDegree);
        Assert.False(vm.HasParallelDegree);

        var notified = new List<string>();
        vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? string.Empty);

        // degree = 1（串行回退）→ 隐藏
        vm.ParallelDegree = 1;
        Assert.False(vm.HasParallelDegree);

        // degree >= 2 → 显示
        vm.ParallelDegree = 2;
        Assert.True(vm.HasParallelDegree);

        vm.ParallelDegree = 8;
        Assert.True(vm.HasParallelDegree);

        // degree 回落到 1 → 隐藏（两个分支都覆盖）
        vm.ParallelDegree = 1;
        Assert.False(vm.HasParallelDegree);

        // 派生属性变更通知触发
        Assert.Contains(nameof(vm.HasParallelDegree), notified);

        // 新批次重置并行度 → 隐藏
        vm.InitBatchMode(new[] { "a.zip" });
        Assert.Null(vm.ParallelDegree);
        Assert.False(vm.HasParallelDegree);
    }

    // ════════════════════════════════════════════
    //  T11: 逐条目终态事件（EntryStatus）播种与 O(1) upsert
    // ════════════════════════════════════════════

    [Fact]
    public void SetProgress_WithEntryStatus_SeedsRowWhenNotPreSeeded()
    {
        var vm = new ProgressViewModel();
        Assert.Empty(vm.EntryItems);

        // 未播种（渐进模式兜底路径）：首条终态事件直接建行
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "docs/readme.txt",
            EntryStatus = ArchiveEntryStatus.Completed,
        });

        // 恰好一行
        Assert.Single(vm.EntryItems);
        var row = vm.EntryItems[0];
        Assert.Equal("docs/readme.txt", row.EntryKey);
        Assert.Equal("readme.txt", row.Name);
        Assert.Equal(EntryRowState.Completed, row.State);
        Assert.True(row.IsTerminal);
        Assert.True(vm.HasEntryItems);

        // 行内状态文案解析为本地化 Progress_Entry_* 值（新 key 的 JSON 值确实被消费）
        Assert.Equal(LocalizationManager.T("Progress_Entry_Completed"), row.StatusText);
        Assert.False(string.IsNullOrWhiteSpace(row.StatusText));
        Assert.NotEqual("Progress_Entry_Completed", row.StatusText);
    }

    [Fact]
    public void SetProgress_WithEntryStatus_UpdatesExistingRowWithoutDuplicating()
    {
        var vm = new ProgressViewModel();

        // 第一次：建行
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "folder/data.bin",
            EntryStatus = ArchiveEntryStatus.Completed,
        });
        Assert.Single(vm.EntryItems);
        var first = vm.EntryItems[0];
        Assert.Equal(LocalizationManager.T("Progress_Entry_Completed"), first.StatusText);

        // 第二次：同一 EntryKey 的另一终态 —— 必须原地更新，绝不追加重复行
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "folder/data.bin",
            EntryStatus = ArchiveEntryStatus.Skipped,
        });

        Assert.Single(vm.EntryItems);
        var row = vm.EntryItems[0];
        Assert.Same(first, row);
        Assert.Equal(EntryRowState.Skipped, row.State);
        Assert.Equal("folder/data.bin", row.EntryKey);

        // 状态文案随之刷新为新的本地化值
        Assert.Equal(LocalizationManager.T("Progress_Entry_Skipped"), row.StatusText);
        Assert.NotEqual("Progress_Entry_Skipped", row.StatusText);

        // 第三个不同 key 仍会新建行（upsert 不误伤其它条目）
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "folder/other.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
        });
        Assert.Equal(2, vm.EntryItems.Count);
        Assert.Equal(EntryRowState.Failed, vm.EntryItems[1].State);
        Assert.Equal(LocalizationManager.T("Progress_Entry_Failed"), vm.EntryItems[1].StatusText);
    }

    [Fact]
    public void SetProgress_WithEntryStatus_DoesNotClobberPercentOrOverallSpeed()
    {
        var vm = new ProgressViewModel();

        // 常规进度报告：确立总百分比与速度文案基线
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 42,
            ProcessedBytes = 1_000_000,
            TotalBytes = 100_000_000,
            CurrentFile = "a.txt",
        });
        Assert.Equal(42, vm.PercentComplete);
        var baselinePercent = vm.PercentComplete;
        var baselineSpeed = vm.SpeedText;
        var baselineFilePercent = vm.FilePercentComplete;

        // 紧接着（100ms 节流窗口内）发一条逐条目终态事件：
        // ① 状态更新不得被节流吞掉 → 行必须落地
        // ② 早返回 → 不得触碰总百分比 / 总速度
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "a.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
        });

        Assert.Single(vm.EntryItems);
        Assert.Equal(EntryRowState.Failed, vm.EntryItems[0].State);
        Assert.Equal(LocalizationManager.T("Progress_Entry_Failed"), vm.EntryItems[0].StatusText);

        // 总百分比与速度不受逐条目事件影响
        Assert.Equal(baselinePercent, vm.PercentComplete);
        Assert.Equal(42, vm.PercentComplete);
        Assert.Equal(baselineSpeed, vm.SpeedText);
        Assert.Equal(baselineFilePercent, vm.FilePercentComplete);
    }

    // ════════════════════════════════════════════
    //  D7: 播种路径（SeedEntryItems / ClearEntryItems）
    //  CLI 单文件/多文件叶子直连引擎、绕过 ExtractFlow.ExtractAsync 后自行播种，
    //  故这条路径必须有独立覆盖（此前只覆盖了未播种的 upsert 兜底）。
    // ════════════════════════════════════════════

    [Fact]
    public void SeedEntryItems_CreatesPendingRowsInOrder()
    {
        var vm = new ProgressViewModel();
        Assert.Empty(vm.EntryItems);
        Assert.False(vm.HasEntryItems);

        vm.SeedEntryItems(new[]
        {
            ("docs/a.txt", "a.txt", 100L),
            ("docs/b.txt", "b.txt", 200L),
        });

        Assert.Equal(2, vm.EntryItems.Count);
        Assert.True(vm.HasEntryItems);

        var row = vm.EntryItems[0];
        Assert.Equal("docs/a.txt", row.EntryKey);
        Assert.Equal("a.txt", row.Name);
        Assert.Equal(100L, row.Size);
        // 播种行必须落 Pending，等待文案走本地化（Rule 13 禁止硬编码）
        Assert.Equal(EntryRowState.Pending, row.State);
        Assert.False(row.IsTerminal);
        Assert.Equal(LocalizationManager.T("Progress_Entry_Pending"), row.StatusText);
        Assert.NotEqual("Progress_Entry_Pending", row.StatusText);

        // 顺序必须与传入一致（列表行序 = 压缩包内条目序）
        Assert.Equal("docs/b.txt", vm.EntryItems[1].EntryKey);
    }

    [Fact]
    public void SeedEntryItems_SecondCallReplacesPreviousRows()
    {
        var vm = new ProgressViewModel();

        vm.SeedEntryItems(new[] { ("old/1.txt", "1.txt", 1L) });
        Assert.Single(vm.EntryItems);

        // 第二次播种必须先清空（批处理多包切换：上一包行不得残留）
        vm.SeedEntryItems(new[]
        {
            ("new/1.txt", "1.txt", 10L),
            ("new/2.txt", "2.txt", 20L),
        });

        Assert.Equal(2, vm.EntryItems.Count);
        Assert.DoesNotContain(vm.EntryItems, r => r.EntryKey == "old/1.txt");
        Assert.All(vm.EntryItems, r => Assert.Equal(EntryRowState.Pending, r.State));
    }

    [Fact]
    public void SeedEntryItems_ThenTerminalEvent_UpdatesSeededRowInPlace()
    {
        var vm = new ProgressViewModel();

        vm.SeedEntryItems(new[]
        {
            ("docs/a.txt", "a.txt", 100L),
            ("docs/b.txt", "b.txt", 200L),
        });
        var seeded = vm.EntryItems[0];

        // 播种 → 终态事件的交接：命中已播行，原地更新，绝不追加重复行
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "docs/a.txt",
            EntryStatus = ArchiveEntryStatus.Completed,
        });

        Assert.Equal(2, vm.EntryItems.Count);
        Assert.Same(seeded, vm.EntryItems[0]);
        Assert.Equal(EntryRowState.Completed, vm.EntryItems[0].State);
        Assert.Equal(LocalizationManager.T("Progress_Entry_Completed"), vm.EntryItems[0].StatusText);
        // 未收到终态的行仍停在 Pending
        Assert.Equal(EntryRowState.Pending, vm.EntryItems[1].State);
    }

    [Fact]
    public void ClearEntryItems_ResetsKeyIndex_SoNextEventCreatesFreshRow()
    {
        var vm = new ProgressViewModel();

        vm.SeedEntryItems(new[] { ("docs/a.txt", "a.txt", 100L) });
        var stale = vm.EntryItems[0];

        vm.ClearEntryItems();
        Assert.Empty(vm.EntryItems);
        Assert.False(vm.HasEntryItems);

        // key 索引必须同步清空：同名 key 的终态事件应新建行，而不是改到已废弃的旧行对象上
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "docs/a.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
        });

        Assert.Single(vm.EntryItems);
        Assert.NotSame(stale, vm.EntryItems[0]);
        Assert.Equal(EntryRowState.Failed, vm.EntryItems[0].State);
    }

    [Fact]
    public void SeedAndClearEntryItems_RaiseHasEntryItemsNotification()
    {
        var vm = new ProgressViewModel();

        var notified = new List<string>();
        vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? string.Empty);

        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 1L) });
        Assert.Contains(nameof(vm.HasEntryItems), notified);

        notified.Clear();
        vm.ClearEntryItems();
        Assert.Contains(nameof(vm.HasEntryItems), notified);
    }

    // ════════════════════════════════════════════
    //  手工测试问题 2：进度窗口缺「文件总数」显示（N/M 分子分母）
    // ════════════════════════════════════════════

    /// <summary>
    /// 引擎上报 TotalFiles 时，「已处理」统计必须显示 N/M 分子分母
    /// （如 "已处理 60/100"），而不是只有已处理数。
    /// 锁定缺陷：进度窗口缺文件总数显示（手工测试问题 2）。
    /// </summary>
    [Fact]
    public void SetProgress_WithTotalFiles_ShowsProcessedOverTotal()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 100, ProcessedFiles = 60 });

        Assert.Contains("60/100", vm.StatsProcessedText);
    }

    /// <summary>
    /// 短标签派生不得泄漏 {0} 占位符（标签从格式化文案剥离占位符而来，
    /// 格式改为带分子分母后派生逻辑必须同步）。
    /// </summary>
    [Fact]
    public void StatsProcessedLabel_DoesNotLeakPlaceholder()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 100, ProcessedFiles = 60 });

        Assert.DoesNotContain("{0}", vm.StatsProcessedLabel);
    }

    /// <summary>
    /// 兼容重载（TotalFiles=0）不得清零已显示的 N/M 统计。
    /// </summary>
    [Fact]
    public void SetProgress_ZeroTotalFiles_KeepsPreviousFraction()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 100, ProcessedFiles = 60 });
        vm.SetProgress(new ArchiveProgress { TotalFiles = 0, ProcessedFiles = 999 });

        Assert.Contains("60/100", vm.StatsProcessedText);
    }

    // ════════════════════════════════════════════
    //  波 B（编译级红）：StatsProcessedCount 改 string + 总大小新成员
    // ════════════════════════════════════════════

    /// <summary>
    /// 统计卡计数槽显示已处理数纯计数（2026-10-09 方案 A 去分母：原 N/M 分数
    /// 的分母与总大小卡行 2 的文件总数同源重复，完成比例由总进度条承担）。
    /// 中等档 StatsProcessedText 仍为 N/M 分数，见 SetProgress_WithTotalFiles_ShowsProcessedOverTotal。
    /// </summary>
    [Fact]
    public void StatsProcessedCount_ShowsPureCount()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 100, ProcessedFiles = 60 });

        Assert.Equal("60", vm.StatsProcessedCount);
    }

    /// <summary>
    /// 引擎上报 TotalBytes 时总大小三个成员必须填充（编译级红：
    /// StatsTotalSizeText/StatsTotalSizeLabel 为新增成员）。
    /// </summary>
    [Fact]
    public void SetProgress_WithTotalBytes_PopulatesTotalSizeMembers()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            TotalFiles = 10,
            ProcessedFiles = 1,
            TotalBytes = 1048576,
        });

        Assert.False(string.IsNullOrEmpty(vm.StatsTotalSizeText));
        Assert.False(string.IsNullOrEmpty(vm.StatsTotalSizeValue));
        Assert.DoesNotContain("{0}", vm.StatsTotalSizeLabel);
    }

    /// <summary>
    /// 引擎未上报 TotalBytes（7z/TAR）时总大小为空（编译级红 + Rule 6：
    /// 空串由 XAML 侧 StringNotEmpty 转换器隐藏整卡/整行）。
    /// </summary>
    [Fact]
    public void SetProgress_WithoutTotalBytes_LeavesTotalSizeEmpty()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 10, ProcessedFiles = 1 });

        Assert.Equal(string.Empty, vm.StatsTotalSizeText);
        Assert.Equal(string.Empty, vm.StatsTotalSizeValue);
    }

    // ════════════════════════════════════════════
    //  统计卡三行结构（progress-stats-cards-three-row）：行 3 文件大小
    // ════════════════════════════════════════════

    /// <summary>
    /// 引擎上报 TotalBytes 时，已处理卡行 3 必须填充文件大小（编译级红：
    /// StatsProcessedSize 为新增成员）。行值映射见设计 D2。
    /// </summary>
    [Fact]
    public void SetProgress_WithTotalBytes_PopulatesProcessedSize()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalBytes = 1048576, ProcessedBytes = 524288 });

        Assert.Equal(FormatUtil.FormatSize(524288), vm.StatsProcessedSize);
    }

    /// <summary>
    /// 引擎未上报 TotalBytes（7z/TAR）时，已处理卡行 3 保持默认 — 占位
    /// （行级永不隐藏，缺数据显 —，设计 D1）。
    /// </summary>
    [Fact]
    public void SetProgress_WithoutTotalBytes_ProcessedSizeStaysDash()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { TotalFiles = 10, ProcessedFiles = 1 });

        Assert.Equal("—", vm.StatsProcessedSize);
    }

    /// <summary>
    /// 引擎上报 TotalFiles 时，总大小卡行 2 必须填充文件总数；
    /// 初始默认 —（行级占位，D2/D4）。编译级红：StatsTotalCount 为新增成员。
    /// </summary>
    [Fact]
    public void SetProgress_WithTotalFiles_PopulatesTotalCount()
    {
        var vm = new ProgressViewModel();
        Assert.Equal("—", vm.StatsTotalCount);

        vm.SetProgress(new ArchiveProgress { TotalFiles = 100, ProcessedFiles = 60 });

        Assert.Equal("100", vm.StatsTotalCount);
    }

    /// <summary>
    /// 播种带 Size 的条目行后上报 Skipped 终态，跳过卡行 3 必须累加该行
    /// 原始（未压缩）尺寸（D2 注 2 / D4 累加器：播种行 Size 回退路径）。
    /// </summary>
    [Fact]
    public void UpdateEntryStatus_SkippedWithSeededSize_AccumulatesSkippedSize()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 1048576L), ("b.txt", "b.txt", 2097152L) });

        vm.UpdateEntryStatus("a.txt", EntryRowState.Skipped, null);
        Assert.Equal(FormatUtil.FormatSize(1048576), vm.StatsSkippedSize);

        vm.UpdateEntryStatus("b.txt", EntryRowState.Skipped, null);
        Assert.Equal(FormatUtil.FormatSize(1048576 + 2097152), vm.StatsSkippedSize);
    }

    /// <summary>
    /// Failed 终态累加到出错卡行 3（与 Skipped 通道互不干扰）。
    /// </summary>
    [Fact]
    public void UpdateEntryStatus_FailedWithSeededSize_AccumulatesFailedSize()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 4096L) });

        vm.UpdateEntryStatus("a.txt", EntryRowState.Failed, null);

        Assert.Equal(FormatUtil.FormatSize(4096), vm.StatsFailedSize);
        Assert.Equal("—", vm.StatsSkippedSize);
    }

    /// <summary>
    /// 同一条目行重复上报同一终态只计一次（D4 去重守卫：累加前检查旧状态）。
    /// </summary>
    [Fact]
    public void UpdateEntryStatus_SameTerminalStateReportedTwice_CountsOnce()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 1048576L) });

        vm.UpdateEntryStatus("a.txt", EntryRowState.Skipped, null);
        vm.UpdateEntryStatus("a.txt", EntryRowState.Skipped, null);

        Assert.Equal(FormatUtil.FormatSize(1048576), vm.StatsSkippedSize);
    }

    /// <summary>
    /// ClearEntryItems 清零累加器并复位三个 Size 字符串为 —
    /// （SeedEntryItems 内部先调 ClearEntryItems，新批次语义自动覆盖）。
    /// </summary>
    [Fact]
    public void ClearEntryItems_ResetsAccumulatedSizes()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.txt", "a.txt", 1048576L) });
        vm.UpdateEntryStatus("a.txt", EntryRowState.Overwritten, null);
        Assert.Equal(FormatUtil.FormatSize(1048576), vm.StatsOverwrittenSize);

        vm.ClearEntryItems();

        Assert.Equal("—", vm.StatsSkippedSize);
        Assert.Equal("—", vm.StatsFailedSize);
        Assert.Equal("—", vm.StatsOverwrittenSize);
    }

    // ════════════════════════════════════════════
    //  T5: 确定性条目结果聚合（红/黄摘要段 + 📌 自动钉住）
    // ════════════════════════════════════════════

    [Fact]
    public void SetProgress_FailedWithReason_BuildsRedSummary_AndPinsOpen()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "a/b.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.PermissionDenied,
        });

        Assert.True(vm.HasErrors);
        Assert.False(vm.HasSkippedEntries);
        Assert.Contains("a/b.txt", vm.ErrorSummaryText);
        Assert.Contains(LocalizationManager.T("Error_Reason_PermissionDenied"), vm.ErrorSummaryText);
        Assert.True(vm.KeepOpenOnComplete);
    }

    [Fact]
    public void SetProgress_SkippedWithReason_BuildsYellowSummary_WithoutHasErrors()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "c.dat",
            EntryStatus = ArchiveEntryStatus.Skipped,
            EntryFailureReason = EntryFailureReason.IoFailed,
        });

        Assert.False(vm.HasErrors);
        Assert.True(vm.HasSkippedEntries);
        Assert.Contains("c.dat", vm.SkippedSummaryText);
        Assert.False(vm.KeepOpenOnComplete);
    }

    [Fact]
    public void SetProgress_SkippedWithoutReason_NotCollected()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "c.dat",
            EntryStatus = ArchiveEntryStatus.Skipped,
        });

        Assert.False(vm.HasSkippedEntries);
        Assert.False(vm.HasErrors);
    }

    [Fact]
    public void SetProgress_DuplicateEntryKey_CollapsedToSingleLine()
    {
        var vm = new ProgressViewModel();
        for (int i = 0; i < 3; i++)
        {
            vm.SetProgress(new ArchiveProgress
            {
                EntryKey = "a/b.txt",
                EntryStatus = ArchiveEntryStatus.Failed,
                EntryFailureReason = EntryFailureReason.IoFailed,
            });
        }

        Assert.True(vm.HasErrors);
        // 分布行 + 去重后的单条目行 = 2 行；同 key 条目仅出现一次（去重）
        var lines = vm.ErrorSummaryText!.Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Equal(1, lines.Count(l => l.Contains("a/b.txt")));
    }

    [Fact]
    public void SetProgress_MoreThan20Failures_TruncatesWithMoreLine()
    {
        var vm = new ProgressViewModel();
        for (int i = 0; i < 25; i++)
        {
            vm.SetProgress(new ArchiveProgress
            {
                EntryKey = $"f{i}.txt",
                EntryStatus = ArchiveEntryStatus.Failed,
                EntryFailureReason = EntryFailureReason.IoFailed,
            });
        }

        // 截断公式：SummaryMaxLines=20 → 分布行 1 + 18 条明细行 + 1 条溢出行 = 20 行；
        // 溢出计数 = 总数 25 - 已展示 18 = 7。
        var lines = vm.ErrorSummaryText!.Split('\n');
        Assert.Equal(20, lines.Length);
        Assert.Contains(LocalizationManager.T("Progress_ErrorSummary_More", 7), lines[^1]);
    }

    [Fact]
    public void SetProgress_MultipleFailReasons_RedBreakdownLineFirst()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { EntryKey = "a.txt", EntryStatus = ArchiveEntryStatus.Failed, EntryFailureReason = EntryFailureReason.PermissionDenied });
        vm.SetProgress(new ArchiveProgress { EntryKey = "b.txt", EntryStatus = ArchiveEntryStatus.Failed, EntryFailureReason = EntryFailureReason.PermissionDenied });
        vm.SetProgress(new ArchiveProgress { EntryKey = "c.txt", EntryStatus = ArchiveEntryStatus.Failed, EntryFailureReason = EntryFailureReason.CrcMismatch });

        var expected = LocalizationManager.T("Progress_FailedBreakdown_Fmt", 3,
            $"{LocalizationManager.T("Error_Reason_PermissionDenied")} 2 · {LocalizationManager.T("Error_Reason_CrcMismatch")} 1");
        // 分布行为首行（无整包头），按数量降序
        Assert.Equal(expected, vm.ErrorSummaryText!.Split('\n')[0]);
    }

    [Fact]
    public void SetProgress_SkippedWithReason_YellowBreakdownLine()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { EntryKey = "c.dat", EntryStatus = ArchiveEntryStatus.Skipped, EntryFailureReason = EntryFailureReason.IoFailed });

        var expected = LocalizationManager.T("Progress_SkippedBreakdown_Fmt", 1,
            $"{LocalizationManager.T("Error_Reason_IoFailed")} 1");
        Assert.Contains(expected, vm.SkippedSummaryText);
    }

    [Fact]
    public void SetErrorSummary_WholeArchiveOnly_NoBreakdownLine()
    {
        var vm = new ProgressViewModel();
        vm.SetErrorSummary("disk full");

        // 无逐条目失败 → 仅整包头 1 行，不显示分布行
        Assert.Equal(1, vm.ErrorSummaryText!.Split('\n').Length);
    }

    [Fact]
    public void SetErrorSummary_WithEntries_BreakdownAfterHeader()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { EntryKey = "x.txt", EntryStatus = ArchiveEntryStatus.Failed, EntryFailureReason = EntryFailureReason.Other });
        vm.SetErrorSummary("disk full");

        var lines = vm.ErrorSummaryText!.Split('\n');
        Assert.Equal("disk full", lines[0]);
        Assert.Equal(LocalizationManager.T("Progress_FailedBreakdown_Fmt", 1,
            $"{LocalizationManager.T("Error_Reason_Other")} 1"), lines[1]);
    }

    [Fact]
    public void SetProgress_FailedWithDetail_BuildsSummaryTooltipWithHint()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "a.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.IoFailed,
            EntryErrorDetail = "The disk is full.",
            EntryErrorHResult = unchecked((int)0x80070070), // ERROR_DISK_FULL
        });

        Assert.NotNull(vm.ErrorSummaryTooltip);
        Assert.Contains("a.txt", vm.ErrorSummaryTooltip);
        Assert.Contains("The disk is full.", vm.ErrorSummaryTooltip);
        Assert.Contains(LocalizationManager.T("Error_Hint_DiskFull"), vm.ErrorSummaryTooltip);
    }

    [Fact]
    public void SetProgress_FailedWithoutDetail_NoSummaryTooltip()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "a.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.Other,
        });

        Assert.Null(vm.ErrorSummaryTooltip);
    }

    [Fact]
    public void SetErrorSummary_WithDetail_BuildsSummaryTooltip()
    {
        var vm = new ProgressViewModel();
        vm.SetErrorSummary("disk full", "raw detail text");

        Assert.NotNull(vm.ErrorSummaryTooltip);
        Assert.Contains("raw detail text", vm.ErrorSummaryTooltip);
    }

    [Fact]
    public void SetErrorSummary_AfterBeginPreparing_SwitchesStatusFromPreparingToFailed()
    {
        // 回归：引擎在「准备静默期」（首次上报前）抛错时，状态行原先永久停在 BeginPreparing
        // 写入的「正在准备…」（EndPreparing 只在首个 SetProgress 调用）→ SetErrorSummary 须切到失败文案。
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        Assert.Equal(LocalizationManager.T("Progress_Preparing"), vm.StatusMessage);

        vm.SetErrorSummary("压缩条目包含非法路径: ../evil.txt");

        Assert.Equal(LocalizationManager.T("Status_OperationFailed"), vm.StatusMessage);
        Assert.Equal(ProgressStatusKind.Failed, vm.StatusKind);
    }

    [Fact]
    public void CombinedSummaryText_RedThenYellow_SingleNewline()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "x.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.Other,
        });
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "y.txt",
            EntryStatus = ArchiveEntryStatus.Skipped,
            EntryFailureReason = EntryFailureReason.IoFailed,
        });

        Assert.NotNull(vm.ErrorSummaryText);
        Assert.NotNull(vm.SkippedSummaryText);
        Assert.StartsWith(vm.ErrorSummaryText!, vm.CombinedSummaryText);
        Assert.Contains("\n" + vm.SkippedSummaryText, vm.CombinedSummaryText);
        Assert.DoesNotContain("\n\n", vm.CombinedSummaryText);
    }

    [Fact]
    public void SetErrorSummary_WholeArchiveError_PinsOpen_AndKeepsEntryLines()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "x.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.Other,
        });

        vm.SetErrorSummary("disk full");

        Assert.True(vm.KeepOpenOnComplete);
        Assert.StartsWith("disk full", vm.ErrorSummaryText!);
        Assert.Contains("x.txt", vm.ErrorSummaryText!);
    }

    [Fact]
    public void UpdateBatchItemStatus_Failed_PinsOpen_OtherStatusDoesNot()
    {
        // Failed → 钉住
        var failedVm = new ProgressViewModel();
        failedVm.InitBatchMode(new[] { "a.zip" });
        failedVm.UpdateBatchItemStatus(0, BatchItemStatus.Failed);
        Assert.True(failedVm.KeepOpenOnComplete);

        // Completed → 不钉住
        var okVm = new ProgressViewModel();
        okVm.InitBatchMode(new[] { "a.zip" });
        okVm.UpdateBatchItemStatus(0, BatchItemStatus.Completed);
        Assert.False(okVm.KeepOpenOnComplete);
    }

    [Fact]
    public void IsTestFlow_True_PinsOpen()
    {
        var vm = new ProgressViewModel();
        Assert.False(vm.KeepOpenOnComplete);

        vm.IsTestFlow = true;

        Assert.True(vm.KeepOpenOnComplete);
    }

    [Fact]
    public void ClearEntryOutcomes_ResetsSummaryAndCounts()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            EntryKey = "x.txt",
            EntryStatus = ArchiveEntryStatus.Failed,
            EntryFailureReason = EntryFailureReason.Other,
        });
        Assert.True(vm.HasErrors);

        vm.ClearEntryOutcomes();

        Assert.False(vm.HasErrors);
        Assert.False(vm.HasSkippedEntries);
        Assert.Null(vm.ErrorSummaryText);
        Assert.Null(vm.SkippedSummaryText);
        Assert.Null(vm.CombinedSummaryText);
    }

    // ═══════════════════════════════════════════════════════════
    //  解压后置开关（spec §11；实例级，不回写设置，D17/D18）
    // ═══════════════════════════════════════════════════════════

    [Fact]
    public void PostExtractToggles_DefaultsAndNoPersist()
    {
        var vm = new ProgressViewModel();
        // 能力位默认 false（压缩/测试流全藏，D18）
        Assert.False(vm.ShowOpenFolderToggle);
        Assert.False(vm.ShowDeleteArchiveToggle);

        var settings = AppSettings.Load();
        vm.SetExtractPostActions(openFolder: true, deleteArchive: true, openFolderSeed: null);

        // 能力位置 true + 初值镜像设置（不回写——再读设置应不变）
        Assert.True(vm.ShowOpenFolderToggle);
        Assert.True(vm.ShowDeleteArchiveToggle);
        Assert.Equal(settings.OpenFolderAfterExtract, vm.OpenFolderAfterExtract);
        Assert.Equal(settings.DeleteArchiveAfterExtract, vm.DeleteArchiveAfterExtract);

        // 用户在窗口内翻转 → 仅实例级，设置不动
        vm.OpenFolderAfterExtract = !vm.OpenFolderAfterExtract;
        Assert.Equal(settings.OpenFolderAfterExtract, AppSettings.Load().OpenFolderAfterExtract);
    }

    [Fact]
    public void SetExtractPostActions_OpenFolderSeed_OverridesSettingMirror()
    {
        var vm = new ProgressViewModel();

        vm.SetExtractPostActions(true, true, openFolderSeed: true);

        Assert.True(vm.OpenFolderAfterExtract);   // 对话框选择优先于设置镜像（§11.3）
    }

    [Fact]
    public void SetExtractPostActions_DeleteArchiveSeed_OverridesSettingMirror()
    {
        var vm = new ProgressViewModel();

        vm.SetExtractPostActions(true, true, openFolderSeed: null, deleteArchiveSeed: true);

        Assert.True(vm.DeleteArchiveAfterExtract);   // CLI 弹窗勾选作种子
    }

    [Fact]
    public void SetExtractPostActions_BothDisabled_LeavesInitialsDefault()
    {
        var vm = new ProgressViewModel();

        vm.SetExtractPostActions(false, false, null);

        Assert.False(vm.ShowOpenFolderToggle);
        Assert.False(vm.ShowDeleteArchiveToggle);
        Assert.False(vm.OpenFolderAfterExtract);
        Assert.False(vm.DeleteArchiveAfterExtract);
    }

    // ═══════════════════════════════════════════════════════════
    //  状态图标 ↔ 当前状态对应（状态行左侧图标，始终存在且对应状态）
    // ═══════════════════════════════════════════════════════════

    [Fact]
    public void StatusKind_Default_Preparing()
    {
        var vm = new ProgressViewModel();
        Assert.Equal(ProgressStatusKind.Preparing, vm.StatusKind);
        Assert.Equal("IconArchiveClock", vm.StatusIconKey);
    }

    [Fact]
    public void StatusKind_FirstProgress_TransitionsToRunning()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10, CurrentFile = "a.txt" });
        Assert.Equal(ProgressStatusKind.Running, vm.StatusKind);
        Assert.Equal("IconLightning", vm.StatusIconKey);
    }

    [Fact]
    public void StatusKind_PauseResume()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10 });

        vm.TogglePauseCommand.Execute(null);
        Assert.Equal(ProgressStatusKind.Paused, vm.StatusKind);
        Assert.Equal("IconPause", vm.StatusIconKey);

        vm.TogglePauseCommand.Execute(null);
        Assert.Equal(ProgressStatusKind.Running, vm.StatusKind);
    }

    [Fact]
    public void StatusKind_SetComplete_Completed()
    {
        var vm = new ProgressViewModel();
        vm.SetComplete("done");
        Assert.Equal(ProgressStatusKind.Completed, vm.StatusKind);
        Assert.Equal("IconCheckmark", vm.StatusIconKey);
    }

    [Fact]
    public void StatusKind_SetErrorSummary_Failed()
    {
        var vm = new ProgressViewModel();
        vm.SetErrorSummary("boom");
        Assert.Equal(ProgressStatusKind.Failed, vm.StatusKind);
        Assert.Equal("IconWarning", vm.StatusIconKey);
        Assert.Equal("ThemeStatusErrorBrush", vm.StatusBrushKey);
    }

    [Fact]
    public void StatusKind_Cancel_RunningToCancelled_ButNotAfterComplete()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10 });
        vm.CancelCommand.Execute(null);
        Assert.Equal(ProgressStatusKind.Cancelled, vm.StatusKind);
        Assert.Equal("IconProhibited", vm.StatusIconKey);

        // 已完成窗口点击「关闭」（同一命令）不得改写状态
        var vm2 = new ProgressViewModel();
        vm2.SetComplete("done");
        vm2.CancelCommand.Execute(null);
        Assert.Equal(ProgressStatusKind.Completed, vm2.StatusKind);
    }

    [Fact]
    public void StatusKind_BatchFailed_Failed()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip" });
        vm.UpdateBatchItemStatus(0, BatchItemStatus.Failed, "x");
        Assert.Equal(ProgressStatusKind.Failed, vm.StatusKind);
    }

    // ===== 语言即时刷新 + 退订（CultureChanged） =====

    /// <summary>
    /// 切换语言应触发 LocalizedStrings 的 PropertyChanged，且字典值与 T() 当前值一致。
    /// try/finally 快速恢复语言（xUnit 跨类并行，静态 CultureChanged 不得外泄）。
    /// </summary>
    // 切换语言会改全局静态 LocalizationManager.CurrentLanguage，并触发 CultureChanged；
    // 泄漏的 Avalonia 绑定（如其它测试残留的 ProgressWindow）会在该事件上更新显示，
    // 若在非 UI 线程发出会抛「The calling thread cannot access this object」。
    // 故这两个用例走 AvaloniaFact（headless UI 线程）。
    [AvaloniaFact]
    public void CultureChanged_RefreshesLocalizedStrings()
    {
        var original = LocalizationManager.CurrentLanguage;
        try
        {
            var vm = new ProgressViewModel();
            bool raised = false;
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ProgressViewModel.LocalizedStrings)) raised = true;
            };

            // 切到与当前不同的语言（保证触发 CultureChanged）
            LocalizationManager.CurrentLanguage =
                original == AppLanguage.English ? AppLanguage.Chinese : AppLanguage.English;

            Assert.True(raised, "CultureChanged 后应触发 LocalizedStrings PropertyChanged");
            Assert.Equal(
                LocalizationManager.T("Progress_Cancel"),
                vm.LocalizedStrings["Progress_Cancel"]);
        }
        finally
        {
            LocalizationManager.CurrentLanguage = original;
        }
    }

    /// <summary>
    /// DetachLocalization 后不应再响应 CultureChanged（防止窗口关闭后 VM 被静态事件根引用泄漏）。
    /// </summary>
    [AvaloniaFact]
    public void DetachLocalization_PreventsCultureChangedRefresh()
    {
        var original = LocalizationManager.CurrentLanguage;
        try
        {
            var vm = new ProgressViewModel();
            vm.DetachLocalization();
            bool raised = false;
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ProgressViewModel.LocalizedStrings)) raised = true;
            };

            LocalizationManager.CurrentLanguage =
                original == AppLanguage.English ? AppLanguage.Chinese : AppLanguage.English;

            Assert.False(raised, "Detach 后不应再响应 CultureChanged");
        }
        finally
        {
            LocalizationManager.CurrentLanguage = original;
        }
    }

    // ═══ 终态摘要 + 计时冻结（issue #46 反馈：完成后「已用时间」仍在走）═══

    /// <summary>Reflection 读取私有字段 `_finalElapsed`：判断计时是否已冻结（唯一直接证据，文本断言测不出 1s 内差）。</summary>
    private static TimeSpan? ReadFinalElapsed(ProgressViewModel vm)
    {
        var field = typeof(ProgressViewModel)
            .GetField("_finalElapsed", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (TimeSpan?)field!.GetValue(vm);
    }

    [Fact]
    public void SetComplete_FreezesElapsedAndBuildsCompletionStats()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            TotalBytes = 4 * 1024 * 1024,
            ProcessedBytes = 4 * 1024 * 1024,
            TotalFiles = 3,
            ProcessedFiles = 3,
            PercentComplete = 100,
        });
        vm.RefreshTimeDisplay();
        Assert.Null(ReadFinalElapsed(vm)); // 进行中：未冻结

        vm.SetComplete("done");

        Assert.NotNull(ReadFinalElapsed(vm)); // 完成后：计时基线冻结
        Assert.True(vm.HasCompletionStats);
        // 终态汇总只放统计卡/时间行/段 2 拿不到的维度，且各自单行（不再拼多行大摘要）
        Assert.False(string.IsNullOrEmpty(vm.CompletionArchivesText));
        Assert.DoesNotContain(Environment.NewLine, vm.CompletionArchivesText);
        Assert.DoesNotContain(Environment.NewLine, vm.CompletionSpeedText);
        // 准确值不是 0:00:00（耗时极小也不影响断言：FormatDuration 至少给出 0:00:xx 形式，这里只验稳定性）
        var frozen = vm.ElapsedText;
        vm.RefreshTimeDisplay();
        Assert.Equal(frozen, vm.ElapsedText); // 冻结后重复 tick 结果恒定
    }

    [Fact]
    public void SetComplete_AfterLongRun_ShowsAverageSpeed()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            TotalBytes = 8 * 1024 * 1024, ProcessedBytes = 8 * 1024 * 1024,
            TotalFiles = 1, ProcessedFiles = 1, PercentComplete = 100,
        });
        // 把计时基线推到 2 秒前：平均速度要求耗时 > 0.5s 才显示（过短会给出虚高值）
        typeof(ProgressViewModel)
            .GetField("_opStartUtc", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(vm, DateTime.UtcNow.AddSeconds(-2));

        vm.SetComplete("done");

        Assert.False(string.IsNullOrEmpty(vm.CompletionSpeedText));
        Assert.Contains("s", vm.CompletionSpeedText); // 「…/s」后缀（文案随语言，单位不变）
    }

    [Fact]
    public void SetErrorSummary_AlsoFreezesClock()
    {
        var vm = new ProgressViewModel();
        vm.SetErrorSummary("boom", "detail");

        Assert.NotNull(ReadFinalElapsed(vm));
        Assert.True(vm.HasCompletionStats);
    }

    [Fact]
    public void NewBatch_ResetsFrozenTerminalState()
    {
        var vm = new ProgressViewModel();
        vm.SetComplete("done");
        Assert.True(vm.HasCompletionStats);
        Assert.NotNull(ReadFinalElapsed(vm));

        // 同一 VM 开始**新一轮操作**只有两条路径：ctor（新窗口）与 InitBatchMode（新批次）——
        // 都由它们重置计时基线与终态汇总。不能拿 BeginPreparing 当「新操作」信号：
        // 批处理切换档案也走它，并且它会在终态之后被迟到的回调触发（见下一条用例）。
        vm.InitBatchMode(new[] { "a.zip" });

        Assert.Null(ReadFinalElapsed(vm));
        Assert.False(vm.HasCompletionStats);
        Assert.Equal(string.Empty, vm.CompletionArchivesText);
        Assert.Equal(string.Empty, vm.CompletionSpeedText);

        // 新操作的上报不被终态守卫吞掉
        vm.SetProgress(new ArchiveProgress { PercentComplete = 5, TotalBytes = 100, ProcessedBytes = 5 });
        Assert.Equal(5, vm.PercentComplete);
    }

    [Fact]
    public void BeginPreparing_AfterCompletion_KeepsFrozenClockAndStatus()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, TotalBytes = 2048, ProcessedBytes = 2048 });
        vm.SetComplete("done");
        var frozen = ReadFinalElapsed(vm);
        var elapsedText = vm.ElapsedText;
        var status = vm.StatusMessage;

        // 实测症状「完成后时间又被重置」：批处理回调经 Dispatcher 以 Background 优先级投递，
        // 队尾的 SetCurrentBatchItem → BeginPreparing 排在 SetComplete 之后才跑。
        vm.BeginPreparing();
        vm.RefreshTimeDisplay();

        Assert.Equal(frozen, ReadFinalElapsed(vm));   // 冻结值没有被解开
        Assert.Equal(elapsedText, vm.ElapsedText);    // 已用时间没有回到 0
        Assert.Equal(status, vm.StatusMessage);       // 也没有被拉回「正在准备…」
    }

    [Fact]
    public void SetCurrentBatchItem_AfterCompletion_IsIgnored()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(0);
        vm.SetComplete("done");
        var frozen = ReadFinalElapsed(vm);
        var status = vm.StatusMessage;

        vm.SetCurrentBatchItem(1);

        Assert.Equal(frozen, ReadFinalElapsed(vm));
        Assert.Equal(status, vm.StatusMessage);
    }

    [Fact]
    public void SetComplete_HidesLiveSpeed()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { PercentComplete = 25, ProcessedBytes = 1_000_000, TotalBytes = 4_000_000 });
        // 速度采样器内置 100ms 节流：单帧采样算不出速度，需要跨过窗口的第二帧
        Thread.Sleep(150);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 50, ProcessedBytes = 2_000_000, TotalBytes = 4_000_000 });
        Assert.False(string.IsNullOrEmpty(vm.SpeedText));   // 运行期有瞬时速度

        vm.SetComplete("done");

        // 终态由「平均速度」接管，瞬时速度不再有意义（否则会静止在最后一帧的数字上）
        Assert.Equal(string.Empty, vm.SpeedText);
    }

    [Fact]
    public void SetComplete_ShowsCompressedSize_WhenEngineReportsIt()
    {
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100, TotalBytes = 8192, ProcessedBytes = 8192,
            TotalCompressedBytes = 4096,
        });
        vm.SetComplete("done");

        Assert.False(string.IsNullOrEmpty(vm.CompletionCompressedText));
        Assert.True(vm.HasCompletionStats);
    }

    [Fact]
    public void SetComplete_HidesCompressedSize_WhenNoEngineBytes()
    {
        // 解压流程没有「压缩后大小」；TAR/7z 压缩也不上报 TotalCompressedBytes → 整项隐藏
        var vm = new ProgressViewModel { IsCompressFlow = false };
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, TotalBytes = 8192, ProcessedBytes = 8192 });
        vm.SetComplete("done");

        Assert.Equal(string.Empty, vm.CompletionCompressedText);
    }

    [Fact]
    public void LateProgress_WithCompressedBytes_StillFillsCompletionStats()
    {
        // ZIP 的「后置回填」在末尾几帧上报 TotalCompressedBytes，可能排在 SetComplete 之后：
        // 迟到上报里只有这一项需要被吸收，否则「压缩后大小」永远拿不到
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, TotalBytes = 8192, ProcessedBytes = 8192 });
        vm.SetComplete("done");
        Assert.Equal(string.Empty, vm.CompletionCompressedText);

        vm.SetProgress(new ArchiveProgress { TotalBytes = 8192, TotalCompressedBytes = 4096 });

        Assert.False(string.IsNullOrEmpty(vm.CompletionCompressedText));
        Assert.NotNull(ReadFinalElapsed(vm));   // 仍然没有解冻
    }

    [Fact]
    public void SetProgress_AfterCompletion_KeepsFrozenElapsedAndStats()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100, TotalBytes = 2048, ProcessedBytes = 2048,
            TotalFiles = 2, ProcessedFiles = 2
        });
        vm.SetComplete("done");

        var frozen = ReadFinalElapsed(vm);
        var archives = vm.CompletionArchivesText;
        var speed = vm.CompletionSpeedText;
        var elapsedText = vm.ElapsedText;
        Assert.NotNull(frozen);
        Assert.True(vm.HasCompletionStats);

        // 迟到上报：SetProgress 内部切回 UI 线程，worker 线程最后几帧会排在 SetComplete 之后执行。
        // 旧实现会在「计时基线兜底」里 RestartClock() → 耗时从 0 重算、终态汇总清空（实测症状）。
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100, TotalBytes = 2048, ProcessedBytes = 2048
        });
        vm.RefreshTimeDisplay();

        Assert.Equal(frozen, ReadFinalElapsed(vm));              // 冻结值没有被解开
        Assert.Equal(archives, vm.CompletionArchivesText);       // 压缩包数量没有被清空
        Assert.Equal(speed, vm.CompletionSpeedText);             // 平均速度没有被清空
        Assert.Equal(elapsedText, vm.ElapsedText);               // 已用时间没有回到 0
    }

    [Fact]
    public void BatchPartialFailure_CompletionStatsShowsSuccessOverTotal()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(0);
        vm.SetProgress(new ArchiveProgress { TotalBytes = 1024, ProcessedBytes = 1024, TotalFiles = 1, ProcessedFiles = 1 });
        vm.UpdateBatchItemStatus(0, BatchItemStatus.Completed);
        vm.SetCurrentBatchItem(1);
        vm.UpdateBatchItemStatus(1, BatchItemStatus.Failed, "boom");
        vm.FinalizeBatch();
        vm.CompleteWithErrors();

        Assert.True(vm.HasCompletionStats);
        // 1 成功 / 2 共 —— 部分失败文案里必须出现该比例（两侧数字与分隔符与语言无关）
        Assert.Contains("/", vm.CompletionArchivesText);
    }

    // ════════════════════════════════════════════
    //  阶段状态行（ArchiveProgress.Phase）
    // ════════════════════════════════════════════

    [Fact]
    public void SetProgress_Phase_UpdatesStatusMessage()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();

        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Compressing, PercentComplete = 10 });

        // 状态行只放阶段名（用户明确要求不带计数器/文件名）
        Assert.Equal(LocalizationManager.T("Progress_Phase_Compressing"), vm.StatusMessage);
        Assert.False(vm.IsIndeterminate);
        Assert.False(vm.HasScanCount);
    }

    /// <summary>
    /// 纯阶段上报（只带 Phase、无任何进度信息）**不得回写主进度**。
    /// 2026-10-22 合并 alpha 的阶段上报后暴露：引擎在阶段边界（ReadingArchive / Extracting /
    /// Finalizing）会额外上报一条 PercentComplete=0 的报告，若 UI 照单全收，
    /// 解压末尾的「正在收尾…」会把已到 100% 的主进度打回 0% → 用户看到进度条倒退
    /// （与 2026-10-13「主进度单调不减」的修复意图冲突）。
    /// </summary>
    [Fact]
    public void SetProgress_PhaseOnly_DoesNotRewindMainProgress()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();

        // 先把主进度推到 100%
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, ProcessedFiles = 5, TotalFiles = 5 });
        Assert.Equal(100, vm.PercentComplete);

        // 纯阶段上报（引擎 ReportPhase 的形态：只有 Phase，其余为默认）
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing });

        // 主进度不得被阶段上报改写
        Assert.Equal(100, vm.PercentComplete);
        // 状态行仍应切到阶段文案
        Assert.Equal(LocalizationManager.T("Progress_Phase_Finalizing"), vm.StatusMessage);
    }

    [Fact]
    public void SetProgress_ScanningPhase_UsesIndeterminateAndShowsFoundCount()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();

        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 42 });

        Assert.Equal(LocalizationManager.T("Progress_Phase_Scanning"), vm.StatusMessage);
        Assert.True(vm.IsIndeterminate);          // 总数未知 → 滚动条
        Assert.True(vm.HasScanCount);             // 「已发现 N 个文件」占住文件计数行
        // 文案由本地化格式串填充；无头 [Fact] 里 LocalizationManager 可能尚未加载资源（此时返回 key 本身），
        // 因此只断言「有内容且与常规文件计数不同」，占位符替换由 -Task i18n 保证
        Assert.False(string.IsNullOrWhiteSpace(vm.ScanCountText));
        Assert.NotEqual(vm.ScanCountText, vm.FileCountText);
    }

    [Fact]
    public void SetProgress_LeavingScanning_ClearsFoundCount()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 7 });
        Assert.True(vm.HasScanCount);

        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Compressing, PercentComplete = 1 });

        Assert.False(vm.HasScanCount);
        Assert.Null(vm.ScanCountText);
        Assert.False(vm.IsIndeterminate);
    }

    [Fact]
    public void SetProgress_Phase_DoesNotOverwritePausedStatus()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Compressing, PercentComplete = 20 });
        vm.StatusKind = ProgressStatusKind.Paused;
        vm.StatusMessage = "paused-by-user";

        // 暂停期间引擎仍在上报阶段，但「已暂停」是更具体的人为状态，不得被冲掉
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing, PercentComplete = 21 });

        Assert.Equal("paused-by-user", vm.StatusMessage);
    }

    // ════════════════════════════════════════════
    //  统计卡：已压缩 / 仅存储（自适应分类构成）
    // ════════════════════════════════════════════

    [Fact]
    public void SetProgress_CompositionStats_ShowsCompressedAndStoreOnlyCards()
    {
        var vm = new ProgressViewModel();

        vm.SetProgress(new ArchiveProgress
        {
            CompressedFiles = 2, CompressedBytes = 2 * 1024,
            StoreOnlyFiles = 6, StoreOnlyBytes = 6 * 1024,
        });

        // 两张卡：完整文案非空 = 卡片可见；行 2 文件数；行 3 文件大小
        Assert.False(string.IsNullOrEmpty(vm.StatsCompressedText));
        Assert.False(string.IsNullOrEmpty(vm.StatsStoreOnlyText));
        Assert.Equal("2", vm.StatsCompressedCount);
        Assert.Equal("6", vm.StatsStoreOnlyCount);
        Assert.NotEqual("—", vm.StatsCompressedSize);
        Assert.NotEqual("—", vm.StatsStoreOnlySize);
        Assert.False(string.IsNullOrEmpty(vm.StatsCompressedLabel));
        Assert.False(string.IsNullOrEmpty(vm.StatsStoreOnlyLabel));
    }

    [Fact]
    public void SetProgress_WithoutComposition_HidesCompositionCards()
    {
        var vm = new ProgressViewModel();

        // 非自适应路径（7z / TAR / 关闭自适应）不上报 → 两张卡保持隐藏
        vm.SetProgress(new ArchiveProgress { TotalFiles = 3, ProcessedFiles = 1, TotalBytes = 1000, ProcessedBytes = 400 });

        Assert.True(string.IsNullOrEmpty(vm.StatsCompressedText));
        Assert.True(string.IsNullOrEmpty(vm.StatsStoreOnlyText));
    }

    [Fact]
    public void BeginPreparing_ResetsCompositionStats()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { CompressedFiles = 2, CompressedBytes = 100, StoreOnlyFiles = 6, StoreOnlyBytes = 300 });
        Assert.False(string.IsNullOrEmpty(vm.StatsCompressedText));

        // 新档案 / 新操作：构成属于「当前档案」，必须清空等引擎重新上报
        vm.BeginPreparing();

        Assert.True(string.IsNullOrEmpty(vm.StatsCompressedText));
        Assert.True(string.IsNullOrEmpty(vm.StatsStoreOnlyText));
        Assert.Equal("0", vm.StatsCompressedCount);
        Assert.Equal("0", vm.StatsStoreOnlyCount);
        Assert.Equal("—", vm.StatsCompressedSize);
        Assert.Equal("—", vm.StatsStoreOnlySize);
    }

    [Fact]
    public void SetProgress_StorePhase_DetailRowRatioFollowsStageBytes()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing });

        // 写出仅存储文件阶段：底纹按整个阶段的字节进度（250/1000），而不是单文件的 5%
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 60, CurrentFile = "photos/a.png", FilePercentComplete = 5,
            BatchProcessedBytes = 250, BatchTotalBytes = 1000,
        });

        Assert.True(vm.ShowStoreSectionHeader);
        Assert.Equal(0.25, vm.DetailRowRatio, 3);
    }

    [Fact]
    public void SetProgress_CompressPhase_DetailRowRatioFollowsCurrentFile()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress { CurrentFile = "docs/a.txt", FilePercentComplete = 40 });

        Assert.False(vm.ShowStoreSectionHeader);
        Assert.Equal(0.4, vm.DetailRowRatio, 3);
    }

    [Fact]
    public void CompositionStatsCardProperties_ExistForXamlBindings()
    {
        // ProgressWindow 用 x:CompileBindings=False，属性名写错不会构建失败 —— 这里显式锁名。
        var type = typeof(ProgressViewModel);
        foreach (var name in new[]
                 {
                     "StatsCompressedText", "StatsCompressedLabel", "StatsCompressedCount", "StatsCompressedSize",
                     "StatsStoreOnlyText", "StatsStoreOnlyLabel", "StatsStoreOnlyCount", "StatsStoreOnlySize",
                     // 「压缩包」统计卡（原进度条下方独立行，完整档并入卡片行）
                     "StatsArchiveLabel", "StatsArchiveCurrent", "StatsArchiveTotal", "HasStatsArchive",
                     // 「压缩包」卡三行化后的新属性（T16：第二行 当前/总数、第三行 当前包大小）
                     "StatsArchiveProgress", "StatsArchiveSize",
                     // 压缩汇总「体积」卡（2026-12-04 由压缩前/压缩后/压缩率三卡并成一张）
                     // ＋「总大小」互斥显隐开关；压缩率与文件数改由矮条承担
                     "StatsVolumeLabel", "StatsBeforeSize", "StatsVolumeSubValue",
                     "StatsRatioValue", "HasStatsCompression", "ShowStatsTotalSizeCard",
                     "ShowFooterCompression", "FooterCompressionText",
                     "ShowFooterTotalFiles", "FooterTotalFilesText",
                     // 底部合并行（T7：段 2 / 进度标签行 / 独立总条 / 时间行四块合并成一行）
                     "ShowFooterRow", "ShowFileCountInFooter", "ShowScanCountInFooter",
                     // 「扫描」统计卡（扫描阶段其它卡都还没数据，这张卡填住卡片行）
                     "ScanCardLabel", "ScanCardCount", "ScanCardSize",
                     // 轻量三档卡片行（T15：3 / 8 / 9 张，同一组 10 张卡按档显隐）
                     "ShowLiteCards", "ShowLiteWideCards", "ShowLiteParallelCard", "ShowLiteDetailCards", "ShowLiteFailedCard",
                     "LiteColumns", "IsLiteScanning",
                     "LitePercentLabel", "LitePercentValue", "LitePercentSubValue",
                     "LiteElapsedLabel", "LiteElapsedValue", "LiteRemainLabel", "LiteRemainValue",
                     "LiteProcessedLabel", "LiteProcessedValue",
                     "LiteTotalCountLabel", "LiteTotalCountValue",
                     "LiteTotalSizeLabel", "LiteTotalSizeValue",
                     "LiteSpeedLabel", "LiteSpeedValue",
                     "LiteParallelValue", "LiteSkippedValue", "LiteFailedValue",
                     // 冲突统计卡的静态显示口径（issue #81 收尾：按流程能力判定，不再看实时值）
                     "ShowSkippedConflictCard", "ShowFailedConflictCard", "ShowOverwrittenConflictCard",
                     // 底部矮条的速度项（进行中实时速度 / 终态平均速度）
                     "FooterSpeedValue", "HasFooterSpeed",
                 })
        {
            Assert.NotNull(type.GetProperty(name));
        }
    }

    [Fact]
    public void StatsArchiveCard_ShowsCurrentAndTotalRows_AndLabelRowIsMutuallyExclusive()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(1);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10, ProcessedFiles = 1, TotalFiles = 4 });

        // 完整档：统计卡「压缩包」与其它卡并列，底部合并行不再重复「压缩包 2/2」
        vm.InfoDensity = ProgressInfoDensity.Full;
        Assert.False(vm.ShowFileCountInFooter);
        Assert.True(vm.HasStatsArchive);
        // 行 2 = 当前档案序号（纯数字，与其它卡的「数量」行同构），行 3 = 档案总数（"共 N 个"）
        Assert.Equal("2", vm.StatsArchiveCurrent);
        Assert.Equal(LocalizationManager.T("Progress_Stats_ArchiveTotal", 2), vm.StatsArchiveTotal);
        Assert.Contains("2", vm.StatsArchiveTotal, StringComparison.Ordinal);

        // 列表档：卡片行只剩过滤与三张只读卡，压缩包序号回到底部合并行
        vm.ContentMode = Models.ProgressContentMode.List;
        vm.InfoDensity = ProgressInfoDensity.Full;
        Assert.True(vm.ShowFileCountInFooter);
        Assert.Contains("2/2", vm.FileCountText, StringComparison.Ordinal);
    }

    [Fact]
    public void StatsArchiveCard_HiddenBeforeFirstFileCountReport()
    {
        var vm = new ProgressViewModel();
        Assert.False(vm.HasStatsArchive);
        Assert.Equal(string.Empty, vm.StatsArchiveCurrent);
        Assert.Equal(string.Empty, vm.StatsArchiveTotal);
    }

    [Fact]
    public void ShowFileCountInFooter_HiddenWhileScanning()
    {
        var vm = new ProgressViewModel();
        vm.ContentMode = Models.ProgressContentMode.List;
        vm.InfoDensity = ProgressInfoDensity.Full;
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 3 });

        Assert.True(vm.HasScanCount);
        Assert.False(vm.ShowFileCountInFooter);
        // 列表档扫描期必须由「已发现」接住，否则用户看到的是空白底部行
        Assert.True(vm.ShowScanCountInFooter);
    }

    [Fact]
    public void ScanCard_ShowsFoundCountAndScannedBytes_DuringScanning()
    {
        var vm = new ProgressViewModel();
        vm.InfoDensity = ProgressInfoDensity.Full;
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 12, ScannedBytes = 3_000_000 });

        Assert.True(vm.HasScanCount);
        Assert.Equal(LocalizationManager.T("Progress_Stats_Scanning"), vm.ScanCardLabel);
        // 行 2 = 已发现文件数（与其它卡的「数量」行同构），行 3 = 已扫描字节
        Assert.Equal("12", vm.ScanCardCount);
        Assert.NotEqual("—", vm.ScanCardSize);
        // 完整档：卡片已承担扫描信息，底部合并行不再重复「已发现 12 个文件」
        Assert.False(vm.ShowScanCountInFooter);
    }

    [Fact]
    public void ScanCard_FallsBackToDash_WhenEngineDoesNotReportBytes()
    {
        var vm = new ProgressViewModel();
        vm.InfoDensity = ProgressInfoDensity.Full;
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 5 });

        Assert.Equal("5", vm.ScanCardCount);
        Assert.Equal("—", vm.ScanCardSize);
    }

    [Fact]
    public void ScanCard_FooterUsedInListMode_AndClearedWhenPhaseLeavesScanning()
    {
        var vm = new ProgressViewModel();
        vm.ContentMode = Models.ProgressContentMode.List;
        vm.InfoDensity = ProgressInfoDensity.Full;
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 7, ScannedBytes = 1024 });
        // 列表档没有「扫描」卡，同一份信息回到底部合并行
        Assert.True(vm.ShowScanCountInFooter);

        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Compressing, PercentComplete = 5, TotalFiles = 7 });
        Assert.False(vm.HasScanCount);
        Assert.Equal(string.Empty, vm.ScanCardCount);
        Assert.Equal("—", vm.ScanCardSize);
    }

    [Fact]
    public void SetComplete_ClearsScanCount()
    {
        var vm = new ProgressViewModel();
        vm.BeginPreparing();
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Scanning, TotalFiles = 3 });
        Assert.True(vm.HasScanCount);

        vm.SetComplete("done");

        Assert.False(vm.HasScanCount);
        Assert.Null(vm.ScanCountText);
        Assert.False(vm.IsIndeterminate);
    }

    // ════════════════════════════════════════════
    //  详细面板「当前文件」行（独立控件，始终显示）
    // ════════════════════════════════════════════

    [Fact]
    public void SetProgress_MergePhase_FillsDetailCurrentFileRow()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip" });

        // 引擎在合并前上报 Finalizing 阶段
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing });

        // 合并阶段的上报：带当前写入的文件名 + 文件进度 + 合并字节
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 60,
            CurrentFile = "photos/big.png",
            FilePercentComplete = 40,
            FileTotalBytes = 1024,
            BatchProcessedBytes = 300,
            BatchTotalBytes = 1000,
        });

        Assert.Equal("big.png", vm.FileName);              // 详细面板那行显示当前写入的文件
        Assert.Equal(0.4, vm.CurrentFileRatio, 3);         // 文件底纹按该文件进度
        Assert.Contains("300", vm.DetailFileInfoText);     // 右侧「已写 / 总量」
        Assert.Contains("1000", vm.DetailFileInfoText);
    }

    [Fact]
    public void SetProgress_CompressPhase_DetailRowShowsCurrentFileSize()
    {
        var vm = new ProgressViewModel();

        vm.SetProgress(new ArchiveProgress
        {
            Phase = ArchivePhase.Compressing,
            CurrentFile = "docs/a.txt",
            FilePercentComplete = 10,
            FileTotalBytes = 2 * 1024,
        });

        Assert.Equal("a.txt", vm.FileName);
        Assert.Equal(0.1, vm.CurrentFileRatio, 3);
        Assert.False(string.IsNullOrEmpty(vm.DetailFileInfoText));
        Assert.DoesNotContain("/", vm.DetailFileInfoText);   // 非合并阶段只显示文件大小
    }

    [Fact]
    public void SetProgress_ParallelBatches_HeaderShowsGroupCount()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });

        vm.SetProgress(new ArchiveProgress { BatchIndex = 0, BatchCount = 3, BatchPercentComplete = 30, PercentComplete = 10 });
        vm.SetProgress(new ArchiveProgress { BatchIndex = 2, BatchCount = 3, BatchPercentComplete = 5, PercentComplete = 12 });

        // 「压缩通道 · 3 组并行」：组数取自 BatchIndex 最大值 + 1（引擎只给索引）
        Assert.Contains("3", vm.CompressChannelsHeaderText);
        Assert.True(vm.ShowCompressChannelHint);   // 压缩流程 + 有并行通道 → 标题可见
    }

    [Fact]
    public void CompressFlow_ParallelGroups_SetParallelDegree()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });

        vm.SetProgress(new ArchiveProgress { BatchIndex = 0, BatchCount = 3, BatchPercentComplete = 10, PercentComplete = 5 });
        // 只有 1 组上报时还谈不上并行度（HasParallelDegree 要求 ≥ 2）
        Assert.False(vm.HasParallelDegree);

        vm.SetProgress(new ArchiveProgress { BatchIndex = 2, BatchCount = 3, BatchPercentComplete = 10, PercentComplete = 8 });
        // 压缩流程的并行度 = 实际并行分组数（引擎按 CPU 核数决定，可能与设置值不同）
        Assert.True(vm.HasParallelDegree);
        Assert.Equal(3, vm.ParallelDegree);
    }

    [Fact]
    public void ExtractFlow_ParallelDegree_IsNotOverwrittenByBatchReports()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = false;   // 解压流程：并行度由 ExtractFlow.SetParallelDegree 显式设置
        vm.InitBatchMode(new[] { "a.7z" });
        vm.ParallelDegree = 4;

        vm.SetProgress(new ArchiveProgress { BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 10, PercentComplete = 5 });
        vm.SetProgress(new ArchiveProgress { BatchIndex = 1, BatchCount = 2, BatchPercentComplete = 20, PercentComplete = 9 });

        Assert.Equal(4, vm.ParallelDegree);
    }

    [Fact]
    public void SetProgress_MergePhase_ShowsStoreSectionHeader()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip" });

        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing });
        Assert.False(vm.ShowStoreSectionHeader);   // 仅 Finalizing 还不足以判定「写出仅存储文件」

        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 70, CurrentFile = "photos/a.png",
            BatchProcessedBytes = 10, BatchTotalBytes = 100
        });

        Assert.True(vm.ShowStoreSectionHeader);
        Assert.False(string.IsNullOrEmpty(vm.StoreSectionHeaderText));
    }

    [Fact]
    public void InitBatchMode_ResetsChannelSectionState()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });
        vm.SetProgress(new ArchiveProgress { BatchIndex = 1, BatchCount = 2, BatchPercentComplete = 40, PercentComplete = 10 });
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing });
        vm.SetProgress(new ArchiveProgress { PercentComplete = 70, BatchProcessedBytes = 10, BatchTotalBytes = 100 });
        Assert.True(vm.ShowStoreSectionHeader);

        // 新批次不得继承上一轮的组数与「存储文件」标题
        vm.InitBatchMode(new[] { "b.zip" });

        Assert.False(vm.ShowStoreSectionHeader);
        Assert.DoesNotContain("2", vm.CompressChannelsHeaderText);
    }

    [Fact]
    public void SetProgress_DetailRow_KeepsLastFileNameAtCompletion()
    {
        var vm = new ProgressViewModel();
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 90, CurrentFile = "photos/big.png", FilePercentComplete = 90,
            BatchProcessedBytes = 900, BatchTotalBytes = 1000
        });

        // 终态上报不带文件名：那一行保留最后写入的文件名与最终字节
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, BatchProcessedBytes = 1000, BatchTotalBytes = 1000 });

        Assert.Equal("big.png", vm.FileName);
    }

    [Fact]
    public void SetComplete_FinalizesParallelChannelRows()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });

        // 引擎最后一条「组」上报停在 98% / 97%（收尾帧 PercentComplete=0 且不带 BatchIndex，进不了并行行）
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 98, PercentComplete = 60,
            CurrentFile = "photos/a.png", BatchProcessedFiles = 12, BatchTotalFiles = 12,
        });
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 1, BatchCount = 2, BatchPercentComplete = 97, PercentComplete = 61,
            CurrentFile = "photos/b.png", BatchProcessedFiles = 8, BatchTotalFiles = 9,
        });
        vm.SetProgress(new ArchiveProgress { Phase = ArchivePhase.Finalizing, PercentComplete = 70, BatchProcessedBytes = 10, BatchTotalBytes = 100 });
        Assert.True(vm.ShowStoreSectionHeader);

        var rows = vm.ParallelBatchItems;
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].Percent < 100);
        Assert.Equal("photos/a.png", rows[0].CurrentFile);

        vm.SetComplete("done");

        // 完成后通道行不再停在 98% / 最后一个文件名
        Assert.All(rows, r => Assert.Equal(100, r.Percent));
        Assert.All(rows, r => Assert.Equal(1.0, r.BatchRatio));
        Assert.All(rows, r => Assert.Equal(1.0, r.FileRatio));
        Assert.All(rows, r => Assert.Equal("ThemeStatusSuccessBrush", r.StatusBrushName));
        Assert.All(rows, r => Assert.Equal(string.Empty, r.CurrentFile));
        // 左区由文件名改显示「通道已完成」，避免停在最后一个文件名上
        Assert.All(rows, r => Assert.Equal(LocalizationManager.T("Progress_Channel_Done"), r.FileNameText));
        Assert.All(rows, r => Assert.Equal(string.Empty, r.FileSizeText));
        // 右区百分比用该组最后一次上报的计数重建（不能只是把 98% 改成 100%）
        Assert.Equal("100% (12/12)", rows[0].PctDetailText);
        Assert.Equal("100% (8/9)", rows[1].PctDetailText);
        // 「存储文件」标题只属于写出阶段，终态不再显示
        Assert.False(vm.ShowStoreSectionHeader);
    }

    [Fact]
    public void SetComplete_FailedFlow_KeepsChannelRowsWhereTheyStopped()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 42, PercentComplete = 30,
            CurrentFile = "photos/broken.png",
        });

        // 失败终态：保留各通道停住的位置，便于判断卡在哪一组（不强行置 100%）
        vm.StatusKind = ProgressStatusKind.Failed;
        vm.SetComplete("failed");

        var row = Assert.Single(vm.ParallelBatchItems);
        Assert.Equal(42, row.Percent);
        Assert.Equal("photos/broken.png", row.CurrentFile);
    }

    [Fact]
    public void SetComplete_SingleChannelRow_ClearsFileNameButKeepsPctDetailEmpty()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.7z" });

        // 无 BatchIndex → 合成单行（IsParallel=false），右区百分比对它无意义
        vm.SetProgress(new ArchiveProgress { PercentComplete = 55, CurrentFile = "dir/only.txt", FilePercentComplete = 55 });
        var row = Assert.Single(vm.ParallelBatchItems);
        Assert.False(row.IsParallel);

        vm.SetComplete("done");

        Assert.Equal(100, row.Percent);
        Assert.Equal(string.Empty, row.CurrentFile);
        Assert.Equal(string.Empty, row.PctDetailText);
    }

    [Fact]
    public void SetProgress_GroupReachingHundred_PerRowCompletion_WithoutWaitingForWholeRun()
    {
        var vm = new ProgressViewModel();
        vm.IsCompressFlow = true;
        vm.InitBatchMode(new[] { "a.zip" });

        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 60, PercentComplete = 30,
            CurrentFile = "photos/a.png", BatchProcessedFiles = 6, BatchTotalFiles = 12,
        });
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 1, BatchCount = 2, BatchPercentComplete = 40, PercentComplete = 31,
            CurrentFile = "photos/b.png", BatchProcessedFiles = 4, BatchTotalFiles = 9,
        });

        var rows = vm.ParallelBatchItems;
        Assert.Equal(2, rows.Count);

        // 第 0 组先跑完（引擎每组结束补一条 100% 帧）：只有它自己收尾，另一组照旧
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 100, PercentComplete = 55,
            CurrentFile = string.Empty, BatchProcessedFiles = 12, BatchTotalFiles = 12,
        });

        Assert.Equal(100, rows[0].Percent);
        Assert.Equal(1.0, rows[0].BatchRatio);
        Assert.Equal("ThemeStatusSuccessBrush", rows[0].StatusBrushName);
        Assert.Equal("100% (12/12)", rows[0].PctDetailText);
        Assert.Equal(LocalizationManager.T("Progress_Channel_Done"), rows[0].FileNameText);
        Assert.Equal(string.Empty, rows[0].CurrentFile);

        // 另一组仍未完成：保持原样，不能跟着一起变 100%
        Assert.Equal(40, rows[1].Percent);
        Assert.Equal("b.png", rows[1].FileNameText);
        Assert.Equal("ThemeProgressFillBrush", rows[1].StatusBrushName);

        // 迟到的低百分比帧不得把已完成的行拉回中途（否则「通道已完成」又变回文件名）
        vm.SetProgress(new ArchiveProgress
        {
            BatchIndex = 0, BatchCount = 2, BatchPercentComplete = 50, PercentComplete = 56,
            CurrentFile = "photos/a.png",
        });
        Assert.Equal(100, rows[0].Percent);
        Assert.Equal(LocalizationManager.T("Progress_Channel_Done"), rows[0].FileNameText);
    }

    [Fact]
    public void FinalizeBatch_MarksAllInProgressRowsCompleted()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(0);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 98 });
        vm.SetCurrentBatchItem(1);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 97 });

        // 末包不触发 SetCurrentBatchItem 切换 → 这一行仍停在 InProgress / 97%
        Assert.Equal(BatchItemStatus.InProgress, vm.BatchItems![1].Status);

        // GUI 收尾（此前只硬编码 0 号行）：整批逐行置完成
        vm.FinalizeBatch();

        Assert.All(vm.BatchItems!, r => Assert.Equal(BatchItemStatus.Completed, r.Status));
        Assert.All(vm.BatchItems!, r => Assert.Equal(100, r.Progress));
    }

    [Fact]
    public void SetProgress_ZeroPercentFrame_DoesNotRewindBatchRow()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip" });
        vm.SetCurrentBatchItem(0);
        vm.SetProgress(new ArchiveProgress { PercentComplete = 55 });
        Assert.Equal(55, vm.BatchItems![0].Progress);

        // 引擎每包结束会连发几条 0% 收尾帧：不得把批次行拉回 0%（否则完成后先退再补）
        vm.SetProgress(new ArchiveProgress { PercentComplete = 0 });

        Assert.Equal(55, vm.BatchItems![0].Progress);
    }

    [Fact]
    public void FailCurrentBatchItem_MarksCurrentRowNotFirst()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(1);

        vm.FailCurrentBatchItem("boom");

        // 多包批处理：失败行是「当前行」，0 号行不该被误标
        Assert.Equal(BatchItemStatus.Pending, vm.BatchItems![0].Status);
        Assert.Equal(BatchItemStatus.Failed, vm.BatchItems![1].Status);
        Assert.Equal("boom", vm.BatchItems![1].ErrorMessage);
        Assert.True(vm.KeepOpenOnComplete);   // 行 Failed 自动压钉
    }

    // ── 列表档过滤（§2.9 / T11 / T12 / T18）──────────────────────
    // 过滤只作用于投影集合 EntryViewItems；全量 EntryItems 一律不动（_entryIndex 的行引用不能脱节）。

    [Fact]
    public void CompletedCounter_CountsEveryCompletedRow_IncludingZeroByteEntries()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 100L), ("b.bin", "b.bin", 0L) });

        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);
        Assert.Equal(1, vm.StatsCompletedCount);
        Assert.Equal("100 B", vm.StatsCompletedSize);

        // 0 字节条目也要计条数，但不该把第三行从 "—" 变成 "0 B"
        vm.UpdateEntryStatus("b.bin", EntryRowState.Completed, percent: 100);
        Assert.Equal(2, vm.StatsCompletedCount);
        Assert.Equal("100 B", vm.StatsCompletedSize);
    }

    [Fact]
    public void CompletedCounter_IsNotDoubleCounted_ForRepeatedTerminalReports()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 100L) });

        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);
        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);

        Assert.Equal(1, vm.StatsCompletedCount);
        Assert.Equal("100 B", vm.StatsCompletedSize);
    }

    [Fact]
    public void CompletedCounter_IncludesRowFinishedByActivateEntryByName()
    {
        // 回归：ActivateEntryByName 直接改 State（不走 UpdateEntryStatus），
        // 漏掉那一处累加会让「已完成」永远比真实数少 1（最后一个活跃行停在 Active）。
        // 该方法是 private，只能经 SetProgress 的 CurrentFile 推进触发。
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 100L), ("b.bin", "b.bin", 200L) });

        vm.SetProgress(new ArchiveProgress { CurrentFile = "a.bin", FilePercentComplete = 0 });
        Assert.Equal(0, vm.StatsCompletedCount);

        // 切到 b 时 a 被就地标为已完成并计入
        vm.SetProgress(new ArchiveProgress { CurrentFile = "b.bin", FilePercentComplete = 0 });

        Assert.Equal(1, vm.StatsCompletedCount);
        Assert.Equal("100 B", vm.StatsCompletedSize);
        Assert.Equal(EntryRowState.Completed, vm.EntryItems[0].State);
        Assert.Equal(EntryRowState.Active, vm.EntryItems[1].State);
    }

    [Fact]
    public void CompletedCounter_ResetsWithEntryItems()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 100L) });
        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);
        Assert.Equal(1, vm.StatsCompletedCount);

        vm.ClearEntryItems();

        Assert.Equal(0, vm.StatsCompletedCount);
        Assert.Equal("—", vm.StatsCompletedSize);
        Assert.Empty(vm.EntryViewItems);
    }

    [Fact]
    public void EntryFilter_NarrowsProjection_ButLeavesFullCollectionIntact()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[]
        {
            ("ok1.bin", "ok1.bin", 10L),
            ("skip.bin", "skip.bin", 20L),
            ("fail.bin", "fail.bin", 30L),
            ("ok2.bin", "ok2.bin", 40L),
        });
        vm.UpdateEntryStatus("ok1.bin", EntryRowState.Completed, percent: 100);
        vm.UpdateEntryStatus("skip.bin", EntryRowState.Skipped, percent: null);
        vm.UpdateEntryStatus("fail.bin", EntryRowState.Failed, percent: null);
        vm.UpdateEntryStatus("ok2.bin", EntryRowState.Completed, percent: 100);

        vm.EntryFilter = StatCardFilter.Failed;

        Assert.Equal(4, vm.EntryItems.Count);            // 全量不动
        Assert.Single(vm.EntryViewItems);                // 投影只留失败行
        Assert.Equal("fail.bin", vm.EntryViewItems[0].Name);
        Assert.True(vm.IsFailedFilterSelected);
        Assert.False(vm.IsAllFilterSelected);
    }

    [Fact]
    public void EntryFilter_KeepsSeedOrder_WhenRowsEnterAndLeave()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[]
        {
            ("a.bin", "a.bin", 10L),
            ("b.bin", "b.bin", 20L),
            ("c.bin", "c.bin", 30L),
        });

        vm.EntryFilter = StatCardFilter.Completed;
        Assert.Empty(vm.EntryViewItems);

        // 中间那条先完成、再是第一条：投影顺序必须是播种序（b 在 a 后）
        vm.UpdateEntryStatus("b.bin", EntryRowState.Completed, percent: 100);
        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);

        Assert.Equal(new[] { "a.bin", "b.bin" }, vm.EntryViewItems.Select(r => r.Name).ToArray());
    }

    [Fact]
    public void EntryFilter_ToggleSameFilterTwice_ReturnsToAll()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 10L) });

        vm.ToggleEntryFilter(StatCardFilter.Skipped);
        Assert.True(vm.IsSkippedFilterSelected);

        vm.ToggleEntryFilter(StatCardFilter.Skipped);
        Assert.True(vm.IsAllFilterSelected);
        Assert.Single(vm.EntryViewItems);
    }

    [Fact]
    public void EntryFilter_ReportsEmptyState_WhenNothingMatches()
    {
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 10L) });
        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);

        vm.EntryFilter = StatCardFilter.Failed;

        Assert.True(vm.HasFilteredOutAll);               // 列表区换空状态
        Assert.Empty(vm.EntryViewItems);
    }

    [Fact]
    public void EntryFilter_DoesNotReactToPercentChanges()
    {
        // 过滤只认 State：百分比每帧都变，认它会每帧重算整表
        var vm = new ProgressViewModel();
        vm.SeedEntryItems(new[] { ("a.bin", "a.bin", 10L), ("b.bin", "b.bin", 20L) });
        vm.UpdateEntryStatus("a.bin", EntryRowState.Completed, percent: 100);
        vm.UpdateEntryStatus("b.bin", EntryRowState.Active, percent: 0);

        vm.EntryFilter = StatCardFilter.Completed;
        Assert.Single(vm.EntryViewItems);
        Assert.False(vm.HasFilteredOutAll);

        vm.UpdateEntryStatus("b.bin", EntryRowState.Active, percent: 55);

        Assert.Single(vm.EntryViewItems);                // 百分比变化不增删投影
        Assert.Equal("a.bin", vm.EntryViewItems[0].Name);
    }

    [Fact]
    public void ShowFullCardsPanel_IsTrueOnlyForFullLevel()
    {
        var vm = new ProgressViewModel();

        vm.DetailLevel = Models.ProgressDetailLevel.Full;
        Assert.True(vm.ShowFullCardsPanel);

        vm.DetailLevel = Models.ProgressDetailLevel.List;
        Assert.False(vm.ShowFullCardsPanel);
        Assert.True(vm.IsListLevel);
    }

    [Fact]
    public void ConflictCards_VisibilityFollowsFlowCapability_NotRealtimeValue()
    {
        // issue #81 收尾：完整档原先按 Stats*Text 非空显隐（值 0 就消失），详细档按档位常驻（值 0 也显示），
        // 用户看到「完整档比详细档少几张卡」。现在两档共用同一套「按流程能力」判定。
        var vm = new ProgressViewModel { IsCompressFlow = true };

        // 跳过：解压的冲突跳过 + 压缩的读权限预检 / 追加包冲突跳过，两流程都会产生 → 恒显示
        Assert.True(vm.ShowSkippedConflictCard);
        // 出错 / 已覆盖：压缩侧没有逐条目 Failed / Overwritten 上报 → 整卡不出现
        Assert.False(vm.ShowFailedConflictCard);
        Assert.False(vm.ShowOverwrittenConflictCard);

        vm.IsCompressFlow = false;
        Assert.True(vm.ShowSkippedConflictCard);
        Assert.True(vm.ShowFailedConflictCard);
        Assert.True(vm.ShowOverwrittenConflictCard);
    }

    [Fact]
    public void CompressFlow_SkippedFilesReport_ReachesSkippedCard()
    {
        // 压缩侧原先从不写 SkippedFiles（ConflictStatsCounter 只在解压用），
        // 压缩时「跳过」卡恒显示 0。Core 改为预检 / 逐文件跳过 / 追加包冲突都累计后，
        // 这条计数必须真的走到统计卡，且不能被 IsPhaseOnlyReport 当纯阶段上报吞掉。
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 50, ProcessedBytes = 512, TotalBytes = 1024,
            SkippedFiles = 3,
        });

        Assert.Equal(3, vm.StatsSkippedCount);
        Assert.False(string.IsNullOrEmpty(vm.StatsSkippedText));
        Assert.True(vm.HasConflictStats);
    }

    [Fact]
    public void FooterSpeed_SwitchesToAverageSpeed_AfterCompletion()
    {
        // 终态 SpeedText 被清空，底部 ⚡ 项原先整块消失（比详细档的「速度」卡还少一项）
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress { PercentComplete = 100, TotalBytes = 8192, ProcessedBytes = 8192 });
        // 平均速度要求耗时 > 0.5s 才显示（过短会给出虚高值），把计时基线推到 2 秒前
        typeof(ProgressViewModel)
            .GetField("_opStartUtc", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(vm, DateTime.UtcNow.AddSeconds(-2));

        vm.SetComplete("done");

        Assert.Equal(string.Empty, vm.SpeedText);              // 瞬时速度终态清空
        Assert.True(vm.HasFooterSpeed);                        // 但矮条不该整块消失
        Assert.Equal(vm.CompletionSpeedText, vm.FooterSpeedValue);
    }

    [Fact]
    public void StatsRatioValue_KeepsOneDecimal_ForTinyRatios()
    {
        // 1.34 MB → 1.43 KB 实际 0.1%，`0` 格式会显示成「0%」，读起来像没压缩
        var vm = new ProgressViewModel { IsCompressFlow = true };
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100, TotalBytes = 1_404_928, ProcessedBytes = 1_404_928,
            TotalCompressedBytes = 1464,
        });

        Assert.Equal("0.1%", vm.StatsRatioValue);
    }
}
