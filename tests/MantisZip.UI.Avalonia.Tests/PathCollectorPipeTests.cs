using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// IPC 多实例路径收集的管道往返测试。
/// 覆盖：后到实例写入的路径被合并进首实例列表、重复路径不重复追加、
/// 不存在的路径被丢弃（避免把无效路径带进设置窗）；
/// 以及 issue #94 的两条回归绊线——收集窗口「有增长就续期」、投递失败必须自报家门。
/// </summary>
public sealed class PathCollectorPipeTests : IDisposable
{
    private readonly string _tempDir;

    public PathCollectorPipeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "MantisZipPathCollectorTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
            // 测试清理失败不影响结论
        }
    }

    [Fact]
    public void PipeServer_MergesNewPaths_AndIgnoresDuplicatesAndMissingPaths()
    {
        var firstArchive = CreateFile("first.zip");
        var secondArchive = CreateFile("second.zip");
        var missingArchive = Path.Combine(_tempDir, "not-there.zip");

        var pipeName = "MantisZipTestPipe_" + Guid.NewGuid().ToString("N");
        var allPaths = new List<string> { firstArchive };
        using var cts = new CancellationTokenSource();
        using var ready = new ManualResetEventSlim(false);

        try
        {
            App.StartPipeServer(allPaths, cts.Token, pipeName, ready);
            Assert.True(
                ready.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken),
                "管道服务器未在 5 秒内就绪");

            // 模拟两个后到实例：一个重复传首实例已有的包，一个带新包 + 一个不存在的路径
            App.SendPathsThroughPipe(new List<string> { firstArchive }, pipeName);
            App.SendPathsThroughPipe(new List<string> { secondArchive, missingArchive }, pipeName);

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                lock (allPaths)
                {
                    if (allPaths.Count >= 2)
                        break;
                }

                Thread.Sleep(50);
            }

            lock (allPaths)
            {
                Assert.Equal(2, allPaths.Count);
                Assert.Contains(firstArchive, allPaths);
                Assert.Contains(secondArchive, allPaths);
                Assert.DoesNotContain(missingArchive, allPaths);
            }
        }
        finally
        {
            cts.Cancel();
        }
    }

    private string CreateFile(string fileName)
    {
        var path = Path.Combine(_tempDir, fileName);
        File.WriteAllBytes(path, new byte[] { 0x50, 0x4B, 0x03, 0x04 });
        return path;
    }

    // ------------------------------------------------------------------
    //  收集静默循环（issue #94：固定 800ms 一刀切让后到进程的路径静默消失）
    // ------------------------------------------------------------------

    /// <summary>
    /// 路径还在陆续到达时不能收摊：每一轮只要有增长就续期，直到「一整轮没有新路径」。
    /// 锁定的回归：改回「固定等待 N 毫秒就掐管道」——多选时后启动的进程会被丢掉。
    /// </summary>
    [Fact]
    public void CollectUntilConverged_KeepsWaitingWhilePathsKeepArriving()
    {
        // 第 1~4 轮各新增 1 个路径（模拟冷启动较慢的进程陆续把路径送进来），第 5 轮起不再增长
        var counts = new Queue<int>(new[] { 1, 2, 3, 4, 5, 5, 5 });
        var elapsed = TimeSpan.Zero;
        var sleeps = 0;

        var rounds = App.CollectUntilConverged(
            () => counts.Count > 0 ? counts.Peek() : 5,
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromSeconds(10),
            () => elapsed,
            _ => { sleeps++; elapsed += TimeSpan.FromMilliseconds(100); if (counts.Count > 1) counts.Dequeue(); });

        Assert.Equal(5, rounds);
        Assert.Equal(5, sleeps);
    }

    /// <summary>
    /// 迟到的单个文件不能让单击右键变慢：只有本实例一条路径时，等一个周期就走。
    /// </summary>
    [Fact]
    public void CollectUntilConverged_SinglePathExitsAfterOneDelay()
    {
        var elapsed = TimeSpan.Zero;

        var rounds = App.CollectUntilConverged(
            () => 1,
            TimeSpan.FromMilliseconds(400),
            TimeSpan.FromSeconds(10),
            () => elapsed,
            d => elapsed += d);

        Assert.Equal(1, rounds);
        Assert.Equal(TimeSpan.FromMilliseconds(400), elapsed);
    }

    /// <summary>
    /// 硬上限必须生效：只要有路径一直不收敛（例如有实例卡死），也不能无限等下去。
    /// </summary>
    [Fact]
    public void CollectUntilConverged_StopsAtMaxWait()
    {
        var count = 0;
        var elapsed = TimeSpan.Zero;

        var rounds = App.CollectUntilConverged(
            () => ++count, // 每轮都「有新路径」，永不收敛
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(500),
            () => elapsed,
            d => elapsed += d);

        Assert.Equal(5, rounds);
        Assert.True(elapsed >= TimeSpan.FromMilliseconds(500));
    }

    /// <summary>
    /// 用户点取消（如收集窗上的取消按钮）后立即收尾，不必等满硬上限。
    /// </summary>
    [Fact]
    public void CollectUntilConverged_StopsWhenCancelled()
    {
        var count = 0;
        var elapsed = TimeSpan.Zero;

        var rounds = App.CollectUntilConverged(
            () => ++count,
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromSeconds(10),
            () => elapsed,
            d => elapsed += d,
            () => elapsed >= TimeSpan.FromMilliseconds(200));

        Assert.Equal(2, rounds);
    }

    // ------------------------------------------------------------------
    //  投递失败必须自报家门（issue #94：首实例已收摊时不能当作投递成功而退出）
    // ------------------------------------------------------------------

    /// <summary>
    /// 首实例已收摊（管道不存在）时，<c>SendPathsThroughPipe</c> 必须返回 false，
    /// 让调用方自己去处理这些路径 —— 返回 true 会让那条路径静默消失。
    /// </summary>
    [Fact]
    public void SendPathsThroughPipe_ReturnsFalse_WhenNoServer()
    {
        var pipeName = "MantisZipNoSuchPipe_" + Guid.NewGuid().ToString("N");
        var payload = new List<string> { CreateFile("orphan.zip") };

        var delivered = App.SendPathsThroughPipe(payload, pipeName);

        Assert.False(delivered);
    }

    /// <summary>
    /// 首实例「已建互斥量、管道还没挂上」的启动竞态：客户端必须重试而不是立刻投降。
    /// 锁定的回归：Connect 只试一次 → 后到实例退化成自己开窗口，合并压缩抢同一个输出包，
    /// 弹「文件冲突」卡住（实测 51 个多选只产出 9 个 entry）。
    /// </summary>
    [Fact]
    public void SendPathsThroughPipe_RetriesUntilServerAppears()
    {
        var archive = CreateFile("late-server.zip");
        var pipeName = "MantisZipLatePipe_" + Guid.NewGuid().ToString("N");
        var allPaths = new List<string>();
        using var cts = new CancellationTokenSource();
        using var ready = new ManualResetEventSlim(false);

        // 模拟「首实例慢半拍」：客户端先出发，200ms 后服务端才监听
        var serverStartsIn = TimeSpan.FromMilliseconds(200);
        var client = Task.Run(() => App.SendPathsThroughPipe(new List<string> { archive }, pipeName));
        Thread.Sleep(serverStartsIn);
        App.StartPipeServer(allPaths, cts.Token, pipeName, ready);

        try
        {
            Assert.True(client.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken),
                "客户端投递超时");
            Assert.True(client.Result, "服务端晚到时客户端应重试成功，而不是判定管道不可用");

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                lock (allPaths)
                {
                    if (allPaths.Count > 0)
                        break;
                }

                Thread.Sleep(50);
            }

            lock (allPaths)
            {
                Assert.Contains(archive, allPaths);
            }
        }
        finally
        {
            cts.Cancel();
        }
    }

    /// <summary>有服务端在听时返回 true（对照组，证明上一条不是在测「永远返回 false」）。</summary>
    [Fact]
    public void SendPathsThroughPipe_ReturnsTrue_WhenServerListening()
    {
        var archive = CreateFile("delivered.zip");
        var pipeName = "MantisZipDeliveryPipe_" + Guid.NewGuid().ToString("N");
        var allPaths = new List<string>();
        using var cts = new CancellationTokenSource();
        using var ready = new ManualResetEventSlim(false);

        try
        {
            App.StartPipeServer(allPaths, cts.Token, pipeName, ready);
            Assert.True(ready.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

            var delivered = App.SendPathsThroughPipe(new List<string> { archive }, pipeName);

            Assert.True(delivered);

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                lock (allPaths)
                {
                    if (allPaths.Count > 0)
                        break;
                }

                Thread.Sleep(50);
            }

            lock (allPaths)
            {
                Assert.Contains(archive, allPaths);
            }
        }
        finally
        {
            cts.Cancel();
        }
    }
}
