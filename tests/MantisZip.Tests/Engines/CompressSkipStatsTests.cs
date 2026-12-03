using System.Collections.Concurrent;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Engines;
using MantisZip.Tests.Fixtures;
using Xunit;

namespace MantisZip.Tests.Engines;

/// <summary>
/// 压缩侧「跳过」统计必须走到进度对象（issue #81 收尾）：
/// 追加包时命中冲突策略=跳过，原先只写一行 CoreLog —— 逐条目事件与 SkippedFiles 计数双缺，
/// 进度窗「跳过」卡在压缩流程下恒为 0。这里锁住解压侧同款语义在压缩侧也成立。
/// </summary>
public class CompressSkipStatsTests : IDisposable
{
    private readonly ZipEngine _engine = new();
    private readonly List<string> _tempFiles = new();
    private readonly List<string> _tempDirs = new();

    public void Dispose()
    {
        foreach (var f in _tempFiles.Where(File.Exists))
            try { File.Delete(f); } catch { }
        foreach (var d in _tempDirs.Where(Directory.Exists))
            try { Directory.Delete(d, true); } catch { }
    }

    private string TrackFile(string path) { _tempFiles.Add(path); return path; }
    private string TrackDir(string path) { _tempDirs.Add(path); return path; }

    /// <summary>同步收集器（System.Progress&lt;T&gt; 经线程池派发，await 返回时可能尚未回调）。</summary>
    private sealed class Collector : IProgress<ArchiveProgress>
    {
        private readonly ConcurrentQueue<ArchiveProgress> _items = new();
        public void Report(ArchiveProgress value) => _items.Enqueue(value);
        public IReadOnlyList<ArchiveProgress> Items => _items.ToArray();
    }

    private async Task<string> CreateDupFileAsync(string name, string content)
    {
        var file = Path.Combine(Path.GetTempPath(), "MantisZipTest", Guid.NewGuid().ToString(), name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, content);
        _tempFiles.Add(file);
        return file;
    }

    [Fact]
    public async Task AddToArchiveAsync_ConflictSkip_ReportsSkippedCount()
    {
        var archive = TrackFile(ArchiveFixtures.CreateZipArchive());   // 含 hello.txt
        var dup = await CreateDupFileAsync("hello.txt", "duplicate content");
        var progress = new Collector();

        await _engine.AddToArchiveAsync(
            archive, [dup], new ArchiveOptions { ConflictAction = FileConflictAction.Skip }, progress);

        // 逐条目事件照旧
        Assert.Contains(progress.Items, p =>
            p.EntryStatus == ArchiveEntryStatus.Skipped && p.EntryKey == "hello.txt");
        // 统计计数必须带出去（原先恒 null → 卡片恒 0）
        Assert.Contains(progress.Items, p => p.SkippedFiles == 1);
    }

    [Fact]
    public async Task AddToArchiveAsync_AllSkipped_StillReportsSkippedCount()
    {
        // 全部条目都被冲突策略跳过时会早返回：这条路原先连收尾上报都不发
        var archive = TrackFile(ArchiveFixtures.CreateZipArchive());
        var dup = await CreateDupFileAsync("hello.txt", "duplicate content");
        var progress = new Collector();

        await _engine.AddToArchiveAsync(
            archive, [dup], new ArchiveOptions { ConflictAction = FileConflictAction.Skip }, progress);

        Assert.Contains(progress.Items, p => p.SkippedFiles == 1);
    }

    [Fact]
    public async Task AddToArchiveAsync_NoConflict_ReportsZeroSkipped()
    {
        // 没有跳过的收尾上报也要显式写 0（而不是省略字段）——
        // 「跳过」卡按流程能力常驻显示，值为 0 是有意义的零
        var archive = TrackFile(ArchiveFixtures.CreateZipArchive());
        var newFile = await CreateDupFileAsync("brand-new.txt", "fresh");
        var progress = new Collector();

        await _engine.AddToArchiveAsync(archive, [newFile], new ArchiveOptions(), progress);

        Assert.Contains(progress.Items, p => p.SkippedFiles == 0);
    }
}
