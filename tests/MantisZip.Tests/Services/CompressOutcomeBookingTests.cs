using MantisZip.Core.Abstractions;
using MantisZip.Core.Services;
using MantisZip.Tests.Fixtures;
using Xunit;

namespace MantisZip.Tests.Services;

/// <summary>
/// 压缩端**包级**产物去向记账的回归测试（对应 <c>ArchiveOutcomeCounter</c>）。
/// </summary>
/// <remarks>
/// 每个用例只钉一个决策点，断言**最后一条**进度报告里的包级字段 —— 因为
/// <c>ReportOverallProgress</c> 每次都会把计数器全量写进报告，中途任何一帧都是最新值。
/// </remarks>
public class CompressOutcomeBookingTests : IDisposable
{
    private readonly List<string> _tempFiles = new();
    private readonly List<string> _tempDirs = new();

    public CompressOutcomeBookingTests()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    }

    public void Dispose()
    {
        foreach (var f in _tempFiles.Where(File.Exists))
            try { File.Delete(f); } catch { }
        foreach (var d in _tempDirs.Where(Directory.Exists))
            try { Directory.Delete(d, true); } catch { }
    }

    private string TrackFile(string path) { _tempFiles.Add(path); return path; }
    private string TrackDir(string path) { _tempDirs.Add(path); return path; }

    /// <summary>同步转发器：<see cref="System.Progress{T}"/> 走线程池，await 返回时回调可能还没到。</summary>
    private sealed class SyncProgress : IProgress<ArchiveProgress>
    {
        public List<ArchiveProgress> Reports { get; } = new();
        public void Report(ArchiveProgress value) => Reports.Add(value);
        public ArchiveProgress? Last => Reports.Count > 0 ? Reports[^1] : null;
    }

    private static CompressRequest SeparateRequest(params string[] sources) => new()
    {
        SourcePaths = sources.ToList(),
        Mode = CompressOutputMode.Separate,
        Format = "zip",
    };

    private string NewOutputPath() => TrackFile(Path.Combine(
        Path.GetTempPath(), "MantisZipTest", $"{Guid.NewGuid():N}.zip"));

    // ==================================================================
    // 1. 无冲突 ⇒ 不得被算成「已覆盖」
    // ==================================================================

    [Fact]
    public async Task NewArchive_IsNotCountedAsOverwritten()
    {
        // 这是本方案最容易写错的一处：ResolveConflictAsync 在输出不存在时也返回 Overwrite。
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };

        var result = await CompressService.CompressAsync(request, null, progress, CancellationToken.None);

        Assert.Equal(1, result.Succeeded);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(0, last!.OverwrittenArchives);
        Assert.Equal(0, last.AddedArchives);
        Assert.Equal(0, last.SkippedArchives);
        Assert.Equal(0, last.FailedArchives);
    }

    // ==================================================================
    // 2. 覆盖已存在的旧包
    // ==================================================================

    [Fact]
    public async Task ExistingOutput_Overwrite_CountsOverwritten()
    {
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllTextAsync(outputPath, "pre-existing junk");

        CompressConflictResolver resolver = _ =>
            Task.FromResult(new CompressConflictResolution(CompressConflictAction.Overwrite, null));
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };

        var result = await CompressService.CompressAsync(request, resolver, progress, CancellationToken.None);

        Assert.Equal(1, result.Succeeded);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.OverwrittenArchives);
        Assert.Equal(0, last.AddedArchives);
    }

    // ==================================================================
    // 3. 追加进已存在的旧包（不算覆盖）
    // ==================================================================

    [Fact]
    public async Task ExistingOutput_Add_CountsAdded_NotOverwritten()
    {
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // 先造一个真实可追加的 zip
        var seedRequest = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };
        await CompressService.CompressAsync(seedRequest, null, new SyncProgress(), CancellationToken.None);
        Assert.True(File.Exists(outputPath));

        CompressConflictResolver resolver = _ =>
            Task.FromResult(new CompressConflictResolution(CompressConflictAction.Add, null));
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };

        var result = await CompressService.CompressAsync(request, resolver, progress, CancellationToken.None);

        Assert.Equal(1, result.Succeeded);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.AddedArchives);
        Assert.Equal(0, last.OverwrittenArchives);
    }

    // ==================================================================
    // 4. 重命名后新建
    // ==================================================================

    [Fact]
    public async Task ExistingOutput_Rename_CountsRenamed()
    {
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllTextAsync(outputPath, "pre-existing junk");
        TrackFile(PathHelper_GetUnique(outputPath));

        CompressConflictResolver resolver = _ =>
            Task.FromResult(new CompressConflictResolution(CompressConflictAction.Rename, null));
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };

        var result = await CompressService.CompressAsync(request, resolver, progress, CancellationToken.None);

        Assert.Equal(1, result.Succeeded);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.RenamedArchives);
        Assert.Equal(0, last.OverwrittenArchives);
    }

    private static string PathHelper_GetUnique(string path)
    {
        // 只用于清理：把 (1) 之类的变体也纳入 _tempFiles
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var result = new List<string>();
        for (int i = 1; i <= 5; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (File.Exists(candidate)) return candidate;
        }
        return path;
    }

    // ==================================================================
    // 5. 源丢失 ⇒ 跳过
    // ==================================================================

    [Fact]
    public async Task MissingSource_CountsSkipped()
    {
        var progress = new SyncProgress();
        var request = SeparateRequest(Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.txt"));

        var result = await CompressService.CompressAsync(request, null, progress, CancellationToken.None);

        Assert.Equal(1, result.Skipped);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.SkippedArchives);
        Assert.Equal(0, last.FailedArchives);
    }

    // ==================================================================
    // 6. 冲突选跳过
    // ==================================================================

    [Fact]
    public async Task ConflictCancelled_CountsSkipped()
    {
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllTextAsync(outputPath, "pre-existing junk");

        CompressConflictResolver resolver = _ =>
            Task.FromResult(new CompressConflictResolution(CompressConflictAction.Cancel, null));
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { srcDir },
            Mode = CompressOutputMode.Manual,
            Format = "zip",
            OutputPath = outputPath,
        };

        var result = await CompressService.CompressAsync(request, resolver, progress, CancellationToken.None);

        Assert.Equal(1, result.Skipped);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.SkippedArchives);
    }

    // ==================================================================
    // 7. 压缩失败 ⇒ 出错（用独占句柄让引擎写不进去）
    // ==================================================================

    [Fact]
    public async Task CompressThrows_CountsFailed()
    {
        var srcDir = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var outputPath = NewOutputPath();
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // 先占住输出文件（独占），引擎真正写入时抛异常
        using (var hold = new FileStream(outputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            hold.WriteByte(0x50);
            hold.Flush();

            var progress = new SyncProgress();
            var request = new CompressRequest
            {
                SourcePaths = new List<string> { srcDir },
                Mode = CompressOutputMode.Manual,
                Format = "zip",
                OutputPath = outputPath,
            };
            CompressConflictResolver resolver = _ =>
                Task.FromResult(new CompressConflictResolution(CompressConflictAction.Overwrite, null));

            var result = await CompressService.CompressAsync(request, resolver, progress, CancellationToken.None);

            Assert.Equal(1, result.Failed);
            var last = progress.Last;
            Assert.NotNull(last);
            Assert.Equal(1, last!.FailedArchives);
            Assert.Equal(0, last.AddedArchives);
        }
    }

    // ==================================================================
    // 8. 多条独立源：两种去向并行累加
    // ==================================================================

    [Fact]
    public async Task SeparateMode_TwoSources_AccumulateAcrossItems()
    {
        var dir1 = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var dir2 = TrackDir(ArchiveFixtures.CreateSourceDirectory());
        var progress = new SyncProgress();

        var request = new CompressRequest
        {
            SourcePaths = new List<string> { dir1, dir2, Path.Combine(Path.GetTempPath(), $"gone-{Guid.NewGuid():N}") },
            Mode = CompressOutputMode.Separate,
            Format = "zip",
        };
        TrackFile(Path.Combine(Path.GetDirectoryName(dir1)!, Path.GetFileName(dir1) + ".zip"));
        TrackFile(Path.Combine(Path.GetDirectoryName(dir2)!, Path.GetFileName(dir2) + ".zip"));

        var result = await CompressService.CompressAsync(request, null, progress, CancellationToken.None);

        Assert.Equal(2, result.Succeeded);
        Assert.Equal(1, result.Skipped);
        var last = progress.Last;
        Assert.NotNull(last);
        Assert.Equal(1, last!.SkippedArchives);
        Assert.Equal(0, last.FailedArchives);
        Assert.Equal(0, last.OverwrittenArchives);
    }
}
