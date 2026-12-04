using MantisZip.Core.Abstractions;

namespace MantisZip.Core.Utils;

/// <summary>
/// 压缩端产物去向统计（按**压缩包**计数，不是按条目）。
/// </summary>
/// <remarks>
/// <para>
/// 与 <see cref="ConflictStatsCounter"/> 的分工：解压端的产物是条目，压缩端的产物是压缩包。
/// 「跳过 / 出错 / 已覆盖」在两边数的是不同东西，所以两套计数器并行存在、写入
/// <see cref="ArchiveProgress"/> 的不同字段，互不覆盖。
/// </para>
/// <para>
/// 六个去向对单个源是**互斥**的：一个源最终只会给出一类产物（新包 / 覆盖旧包 / 追加进旧包 /
/// 重命名新建 / 被跳过 / 失败）。所以本类只做计数，不做去重。
/// </para>
/// <para>
/// 线程安全与 <see cref="ConflictStatsCounter"/> 一致：<see cref="Interlocked"/> 递增，
/// 快照无锁（"并发压缩"未来若按包并行也安全）。
/// </para>
/// </remarks>
public sealed class ArchiveOutcomeCounter
{
    private int _skipped, _failed, _overwritten, _added, _renamed;

    /// <summary>记录被跳过的源（源已丢失，或输出已存在且用户选择跳过）。</summary>
    public void RecordSkipped() => Interlocked.Increment(ref _skipped);

    /// <summary>记录压缩失败的包（该源压缩时抛出非取消异常）。</summary>
    public void RecordFailed() => Interlocked.Increment(ref _failed);

    /// <summary>记录覆盖了已存在的旧包（输出在**决策前**已存在，用户选择覆盖）。</summary>
    public void RecordOverwritten() => Interlocked.Increment(ref _overwritten);

    /// <summary>记录追加进已存在的旧包（输出在决策前已存在，用户选择加进包）。</summary>
    public void RecordAdded() => Interlocked.Increment(ref _added);

    /// <summary>记录重命名后新建的包（输出已存在，用户选择改名）。</summary>
    public void RecordRenamed() => Interlocked.Increment(ref _renamed);

    /// <summary>清零（单测 / 复用场景）。</summary>
    public void Reset()
    {
        _skipped = 0;
        _failed = 0;
        _overwritten = 0;
        _added = 0;
        _renamed = 0;
    }

    /// <summary>无锁快照（五字段均为线程安全读取的 int，锁外调用安全）。</summary>
    public (int Skipped, int Failed, int Overwritten, int Added, int Renamed) Snapshot =>
        (_skipped, _failed, _overwritten, _added, _renamed);

    /// <summary>
    /// 把当前统计写入进度对象并返回之（供 <c>progress.Report(counter.ApplyTo(new ArchiveProgress{...}))</c>
    /// 链式调用，避免每处快照局部变量）。
    /// </summary>
    public ArchiveProgress ApplyTo(ArchiveProgress progress)
    {
        progress.SkippedArchives = _skipped;
        progress.FailedArchives = _failed;
        progress.OverwrittenArchives = _overwritten;
        progress.AddedArchives = _added;
        progress.RenamedArchives = _renamed;
        return progress;
    }
}
