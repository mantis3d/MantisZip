using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;
using Xunit;

namespace MantisZip.Tests.Utils;

public class ArchiveOutcomeCounterTests
{
    [Fact]
    public void NewCounter_AllZero()
    {
        var c = new ArchiveOutcomeCounter();
        var (skipped, failed, overwritten, added, renamed) = c.Snapshot;
        Assert.Equal(0, skipped);
        Assert.Equal(0, failed);
        Assert.Equal(0, overwritten);
        Assert.Equal(0, added);
        Assert.Equal(0, renamed);
    }

    [Fact]
    public void EachRecord_IncrementsOnlyItsOwnSlot()
    {
        var c = new ArchiveOutcomeCounter();
        c.RecordSkipped();
        c.RecordSkipped();
        c.RecordFailed();
        c.RecordOverwritten();
        c.RecordOverwritten();
        c.RecordOverwritten();
        c.RecordAdded();
        c.RecordRenamed();

        var (skipped, failed, overwritten, added, renamed) = c.Snapshot;
        Assert.Equal(2, skipped);
        Assert.Equal(1, failed);
        Assert.Equal(3, overwritten);
        Assert.Equal(1, added);
        Assert.Equal(1, renamed);
    }

    [Fact]
    public void ApplyTo_WritesAllFiveFields()
    {
        var c = new ArchiveOutcomeCounter();
        c.RecordSkipped();
        c.RecordFailed();
        c.RecordOverwritten();
        c.RecordAdded();
        c.RecordRenamed();

        var p = new ArchiveProgress();
        var returned = c.ApplyTo(p);

        Assert.Same(p, returned);
        Assert.Equal(1, p.SkippedArchives);
        Assert.Equal(1, p.FailedArchives);
        Assert.Equal(1, p.OverwrittenArchives);
        Assert.Equal(1, p.AddedArchives);
        Assert.Equal(1, p.RenamedArchives);
    }

    [Fact]
    public void ApplyTo_DoesNotTouchEntryLevelFields()
    {
        // 包级计数不得污染条目级三字段 —— 压缩流程两组会同时出现在同一报告里
        var c = new ArchiveOutcomeCounter();
        c.RecordSkipped();
        c.RecordFailed();
        c.RecordOverwritten();

        var p = new ArchiveProgress();
        c.ApplyTo(p);

        Assert.Null(p.SkippedFiles);
        Assert.Null(p.FailedFiles);
        Assert.Null(p.OverwrittenFiles);
    }

    [Fact]
    public void Reset_ClearsAll()
    {
        var c = new ArchiveOutcomeCounter();
        c.RecordSkipped();
        c.RecordFailed();
        c.RecordOverwritten();
        c.RecordAdded();
        c.RecordRenamed();
        c.Reset();

        Assert.Equal((0, 0, 0, 0, 0), c.Snapshot);
    }
}
