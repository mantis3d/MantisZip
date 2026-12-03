using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;
using Xunit;

namespace MantisZip.Tests.Utils;

/// <summary>
/// 压缩侧跳过计数（issue #81 收尾）：预检剔除回调必须同时累计 <see cref="ConflictStatsCounter"/>，
/// 否则压缩时进度窗「跳过」统计卡恒为 0（冲突计数器原先只在解压路径创建）。
/// </summary>
public class ReadErrorHandlerSkipStatsTests
{
    [Fact]
    public void CreateSkippedReporter_WithCounter_AccumulatesSkipped()
    {
        var counter = new ConflictStatsCounter();
        var reporter = ReadErrorHandler.CreateSkippedReporter(null, Array.Empty<string>(), counter);

        reporter(@"C:\a\one.bin", EntryFailureReason.IoFailed);
        reporter(@"C:\a\two.bin", EntryFailureReason.PermissionDenied);

        Assert.Equal(2, counter.Snapshot.Skipped);

        var progress = counter.ApplyTo(new ArchiveProgress());
        Assert.Equal(2, progress.SkippedFiles);
        Assert.Equal(0, progress.FailedFiles);
        Assert.Equal(0, progress.OverwrittenFiles);
    }

    [Fact]
    public void CreateSkippedReporter_WithoutCounter_StillReportsEntryStatus()
    {
        // 解压路径的老调用方式（不传 counter）必须完全不变：只发逐条目事件
        var reported = new List<ArchiveProgress>();
        var reporter = ReadErrorHandler.CreateSkippedReporter(
            new SyncProgress<ArchiveProgress>(reported.Add), Array.Empty<string>());

        reporter(@"C:\a\one.bin", EntryFailureReason.IoFailed);

        var single = Assert.Single(reported);
        Assert.Equal(ArchiveEntryStatus.Skipped, single.EntryStatus);
        Assert.Null(single.SkippedFiles);   // 没有 counter 就不带统计字段
    }

    /// <summary>同步转发回调（Progress&lt;T&gt; 会走线程池，测试里要的是同步可见）。</summary>
    private sealed class SyncProgress<T>(Action<T> onReport) : IProgress<T>
    {
        public void Report(T value) => onReport(value);
    }
}
