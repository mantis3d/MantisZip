using MantisZip.Core.Utils;
using Xunit;

namespace MantisZip.Tests.Utils;

/// <summary>
/// <see cref="TempPaths"/> —— Core 层临时目录根的唯一解析入口。
///
/// 三个断言面：
/// 1. 未注入时的路径必须与改造前**逐字节一致**（<c>%TEMP%\MantisZip\...</c>）——
///    这是「没注入也不能改变生产行为」的底线，UI 之外还有 ShellExt / Core 测试这类不注入的宿主。
/// 2. 注入后所有调用点跟随（含空间预检用的 <see cref="TempPaths.DriveRoot"/>）。
/// 3. <c>UseIsolatedDirForTests</c> 的句柄是**栈式**的：嵌套释放必须回到上一层，
///    不能「后进先出」变成「第一个 Dispose 就把整个重定向拆掉」。
/// </summary>
/// <remarks>
/// 挂 <c>[Collection("TempPaths")]</c>（<see cref="DisableParallelization"/>）：
/// 这组用例改的是进程级静态 <see cref="TempPaths.DirOverride"/>，必须与其他读临时根的同批次用例
/// （如 <c>ArchiveEntryToMemoryTests</c> 快照 <c>%TEMP%\MantisZip\HeadExtract</c>）串行，
/// 否则会出现「跑到一半临时根被别人改走」的偶发红。
/// </remarks>
[Collection("TempPaths")]
public class TempPathsTests
{
    /// <summary>未注入：路径与改造前的 <c>Path.Combine(Path.GetTempPath(), "MantisZip", sub)</c> 完全相同。</summary>
    [Fact]
    public void Dir_WithoutInjection_FallsBackToSystemTempMantisZip()
    {
        var expected = Path.Combine(Path.GetTempPath(), "MantisZip");
        Assert.Equal(expected, TempPaths.Dir);
    }

    [Fact]
    public void GetTempDir_WithoutInjection_MatchesLegacyPath()
    {
        // 逐字节比对旧写法：改完之后这些子目录必须落在同一个位置
        Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip", "HeadExtract"),
            TempPaths.GetTempDir("HeadExtract"));
        Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip", "Fonts"),
            TempPaths.GetTempDir("Fonts"));
    }

    /// <summary>注入后：Dir / GetTempDir / DriveRoot 必须同一个根，不能有谁还看 %TEMP%。</summary>
    [Fact]
    public void Dir_WithInjection_FollowsOverride()
    {
        var injected = Path.Combine(Path.GetTempPath(), $"mz-temppaths-{Guid.NewGuid():N}");
        using (TempPaths.UseIsolatedDirForTests(injected))
        {
            Assert.Equal(injected, TempPaths.Dir);
            Assert.Equal(Path.Combine(injected, "DeleteTemp"), TempPaths.GetTempDir("DeleteTemp"));
            Assert.Equal(Path.GetPathRoot(injected), TempPaths.DriveRoot);
        }

        Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip"), TempPaths.Dir);
    }

    /// <summary>
    /// 关键回归点：空间预检必须与真实落点同盘。
    /// 便携模式把临时根搬到 <c>exe 旁 Data/Temp</c>（可能在 D:），而 <c>%TEMP%</c> 常在 C:。
    /// 若 <see cref="TempPaths.DriveRoot"/> 仍返回 <c>%TEMP%</c> 的盘，就会「在 D: 写、按 C: 判空间」。
    /// </summary>
    [Fact]
    public void DriveRoot_FollowsInjectedRoot_NotSystemTemp()
    {
        // 用当前盘构造一个不同前缀的同盘路径：只要注入根不同，DriveRoot 就必须跟着走
        var injected = Path.Combine(Path.GetTempPath(), $"mz-temppaths-drive-{Guid.NewGuid():N}");
        using (TempPaths.UseIsolatedDirForTests(injected))
        {
            Assert.False(string.IsNullOrEmpty(TempPaths.DriveRoot));
            Assert.Equal(Path.GetPathRoot(injected), TempPaths.DriveRoot);
            Assert.Equal(Path.GetPathRoot(injected), Path.GetPathRoot(TempPaths.Dir));
        }
    }

    /// <summary>嵌套重定向：内层 Dispose 回到外层，外层 Dispose 才回默认值。</summary>
    [Fact]
    public void UseIsolatedDirForTests_IsStacked()
    {
        var outer = Path.Combine(Path.GetTempPath(), $"mz-temppaths-outer-{Guid.NewGuid():N}");
        var inner = Path.Combine(Path.GetTempPath(), $"mz-temppaths-inner-{Guid.NewGuid():N}");

        using var outerScope = TempPaths.UseIsolatedDirForTests(outer);
        Assert.Equal(outer, TempPaths.Dir);
        using (TempPaths.UseIsolatedDirForTests(inner))
        {
            Assert.Equal(inner, TempPaths.Dir);
        }
        Assert.Equal(outer, TempPaths.Dir);
    }

    /// <summary>空串 / 空白视为「未注入」，不能把临时根变成空路径（那会把文件写到当前目录）。</summary>
    [Fact]
    public void Dir_EmptyInjection_FallsBackToDefault()
    {
        var previous = TempPaths.DirOverride;
        try
        {
            TempPaths.DirOverride = () => "";
            Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip"), TempPaths.Dir);

            TempPaths.DirOverride = () => "   ";
            Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip"), TempPaths.Dir);

            TempPaths.DirOverride = () => null;
            Assert.Equal(Path.Combine(Path.GetTempPath(), "MantisZip"), TempPaths.Dir);
        }
        finally
        {
            TempPaths.DirOverride = previous;
        }
    }
}
