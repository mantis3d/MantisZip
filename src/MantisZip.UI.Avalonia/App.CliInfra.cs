using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using MantisZip.Core;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Engines;
using MantisZip.Core.Models;
using MantisZip.Core.Services;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using MantisZip.UI.Avalonia.Views;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace MantisZip.UI.Avalonia;

/// <summary>
/// App 的 CLI 共用基础设施（shell 命令 / 提权 / IPC，自 App.axaml.cs 拆分，纯移动）。
/// </summary>
public partial class App : Application
{
    // ════════════════════════════════════════════════════════════════
    //  Shell commands (--install-shell, --uninstall-shell, etc.)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Handle headless shell commands (--install-shell, --uninstall-shell, etc.).
    /// Uses Environment.Exit(exitCode) instead of AppShutdown.Request(desktop.Shutdown) because these headless
    /// commands run during OnFrameworkInitializationCompleted, before the Dispatcher main loop
    /// starts — a Shutdown() there would throw InvalidOperationException (see Services/AppShutdown.cs),
    /// and they need an explicit exit code without starting the Avalonia lifetime.
    /// </summary>
    private static void HandleShellCommand(string command, IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Console.Error.WriteLine("Shell integration is only supported on Windows.");
            Environment.Exit(1);
            return;
        }

        int exitCode = 0;

        try
        {
            switch (command)
            {
                case "--install-shell":
                    DebugLog("Shell command: --install-shell (native)");
                    ShellIntegration.Install();
                    Console.WriteLine("Shell extension installed successfully.");
                    break;

                case "--uninstall-shell":
                    DebugLog("Shell command: --uninstall-shell (native)");
                    ShellIntegration.Uninstall();
                    Console.WriteLine("Shell extension uninstalled successfully.");
                    break;

                case "--install-assoc":
                    DebugLog("Shell command: --install-assoc (native)");
                    ShellIntegration.InstallAssociations();
                    Console.WriteLine("File associations installed successfully.");
                    break;

                case "--uninstall-assoc":
                    DebugLog("Shell command: --uninstall-assoc (native)");
                    ShellIntegration.UninstallAssociations();
                    Console.WriteLine("File associations uninstalled successfully.");
                    break;

                default:
                    Console.Error.WriteLine($"Unknown shell command: {command}");
                    exitCode = 1;
                    break;
            }
        }
        catch (Exception ex)
        {
            DebugLog($"HandleShellCommand: {command} failed: {ex.Message}");
            Console.Error.WriteLine($"Failed to execute {command}: {ex.Message}");
            exitCode = 1;
        }

        Environment.Exit(exitCode);
    }

    // ════════════════════════════════════════════════════════════════
    //  Elevation helpers
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 检测指定目录是否可写入。尝试创建测试文件并用 DeleteOnClose 自动清理。
    /// </summary>
    private static bool IsDirectoryWritable(string dirPath)
    {
        try
        {
            if (!Directory.Exists(dirPath))
                Directory.CreateDirectory(dirPath);

            var testFile = Path.Combine(dirPath, Path.GetRandomFileName());
            using (var fs = File.Create(testFile, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    /// <summary>
    /// 检测当前进程是否以管理员权限运行。
    /// </summary>
    private static bool IsElevated()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// 以管理员权限重新启动当前进程，传递原始 CLI 参数。
    /// </summary>
    private static void RestartAsAdmin(string[] originalArgs)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath)) return;

        var args = string.Join(" ", originalArgs.Select(a => $"\"{a}\""));
        Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = args,
            Verb = "runas",
            UseShellExecute = true,
        });
    }

    /// <summary>
    /// 弹出权限不足对话框处理流程：
    ///   - 已提权 → 显示 ElevationFailedDialog
    ///   - 允许提权 → 显示 ElevationDialog → 用户选择提权则 RestartAsAdmin 后 shutdown
    ///   - 不允许/取消 → 显示 ElevationInfoDialog
    /// 返回 true 表示进程已重启（调用方无需再 shutdown），false 表示用户取消或已失败。
    /// </summary>
    private static async Task<bool> HandleElevationAsync(
        IReadOnlyList<string> unwritable,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        // 无人值守：这个方法的每一条分支都要弹窗（ElevationFailedDialog / ElevationInfoDialog /
        // ElevationDialog），而 CLI 下 desktop.MainWindow 为 null 时会造一个 IsVisible=false 的
        // 临时 owner 再 ShowDialog —— 没人会点，进程永久挂起。所有分支的结局都是「没提权、没解压」，
        // 所以直接在入口一次性早退，不必逐个分支堵。
        if (CliHostPolicy.IsUnattended)
        {
            var message = string.Join("; ", unwritable);
            Console.Error.WriteLine($"{LocalizationManager.T("Cli_StatusNeedElevation")}: {message}");
            App.DebugLog($"HandleElevationAsync: unattended, unwritable='{message}'");
            return false;
        }

        var owner = desktop.MainWindow;

        if (IsElevated())
        {
            // Already elevated but still failing — show failed dialog
            var dlg = new Dialogs.ElevationFailedDialog(unwritable);
            if (owner != null)
                await dlg.ShowDialog<bool?>(owner);
            else
                dlg.Show();
            return false;
        }

        // AllowElevation 开关：关闭时直接显示 ElevationInfoDialog，不弹提权确认（对齐 WPF App.Extract.cs:445-452 / App.Compress.cs:217 / App.Open.cs:122）
        var settings = AppSettings.Load();
        if (!settings.AllowElevation)
        {
            DebugLog("AllowElevation=false, showing ElevationInfoDialog");
            var infoDlg = new Dialogs.ElevationInfoDialog(unwritable);
            if (owner != null)
                await infoDlg.ShowDialog<bool?>(owner);
            else
                infoDlg.Show();
            return false;
        }

        // Show elevation confirm dialog
        var elevationDlg = new Dialogs.ElevationDialog(unwritable);
        bool? result;
        if (owner != null)
        {
            result = await elevationDlg.ShowDialog<bool?>(owner);
        }
        else
        {
            // No window available yet (CLI mode), use a temp owner
            var tempOwner = new Window { IsVisible = false };
            desktop.MainWindow = tempOwner;
            result = await elevationDlg.ShowDialog<bool?>(tempOwner);
        }

        if (result == true)
        {
            // User chose to elevate — restart as admin and shutdown current process
            RestartAsAdmin(originalArgs);
            AppShutdown.Request(desktop.Shutdown);
            return true;
        }
        else
        {
            // User declined — show info dialog
            var infoDlg = new Dialogs.ElevationInfoDialog(unwritable);
            if (owner != null)
                await infoDlg.ShowDialog<bool?>(owner);
            else
                infoDlg.Show();
            return false;
        }
    }

    // ════════════════════════════════════════════════════════════════
    //  IPC helpers (NamedPipe multi-instance)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 收集阶段的硬上限。超过它就不再等后到实例 —— 剩下的靠
    /// <see cref="SendPathsThroughPipe"/> 失败时的「自己跑一遍」兜底，绝不静默丢弃路径。
    /// </summary>
    /// <remarks>
    /// 为什么是 30 秒而不是几秒：正常情况下收集循环「一整轮没有新路径」就退出了（单文件仍是
    /// 一个 collectDelay 就走），这个上限只在**路径还在持续到达**时才生效 —— 而那种时候继续等
    /// 恰恰是对的。Explorer 逐个启动进程本身很慢（本机实测 40 个约 6 秒），上限压到 10 秒以内会
    /// 在超多选时把尾巴切给「各开各的窗口」。
    /// </remarks>
    private static readonly TimeSpan MaxCollectWait = TimeSpan.FromSeconds(30);

    /// <summary>投递重试次数：覆盖「首实例已建互斥量、管道还没挂上」的启动竞态。</summary>
    private const int PipeDeliveryAttempts = 8;

    /// <summary>单次连接超时（管道不存在时立刻抛异常，不会真等满这么久）。</summary>
    private const int PipeConnectTimeoutMs = 250;

    /// <summary>两次投递之间退避多久，让首实例把管道挂起来。</summary>
    private const int PipeDeliveryRetryDelayMs = 150;

    /// <summary>
    /// 多实例路径收集：首个实例用命名管道接收其它实例传来的路径，等到
    /// 「一个 <paramref name="collectDelay"/> 内没有新路径」或达到 <see cref="MaxCollectWait"/> 后
    /// 把合并结果交给 <paramref name="onCollected"/>；后到实例把路径塞进管道后立即退出。
    /// 非 Windows 直接执行回调。
    /// </summary>
    /// <remarks>
    /// 背景：Explorer 多选时，静态层叠兜底菜单的动词只带 <c>%1</c>，会为每个选中项各启动一个
    /// 进程（COM 动态菜单才一次带全部路径）。解压族与压缩族的全部动词都靠这里把多进程合并成一个窗口。
    /// </remarks>
    /// <param name="myPaths">本实例收到的路径（已过滤存在性）。</param>
    /// <param name="desktop">应用生命周期（用于设置 MainWindow / 退出）。</param>
    /// <param name="mutexName">该动词专属的互斥量名，不同动词互不干扰。</param>
    /// <param name="pipeName">该动词专属的管道名。</param>
    /// <param name="collectDelay">静默判定周期；弹设置窗的流程可长一些，直接开始的流程应短一些。</param>
    /// <param name="onCollected">收集结束后的执行体；第二个参数是收集期窗口（没建则为 null），
    /// 调用方负责关闭它。</param>
    /// <param name="createCollectingWindow">收集期是否显示提示窗；参数是该次收集的取消源，
    /// 宿主可把窗口的取消按钮接上去（取消后收集立即收尾，不再等）。返回 null 表示不显示。</param>
    internal static void RunWithPathCollector(
        List<string> myPaths,
        IClassicDesktopStyleApplicationLifetime desktop,
        string mutexName,
        string pipeName,
        TimeSpan collectDelay,
        Action<List<string>, Window?> onCollected,
        Func<CancellationTokenSource, Window>? createCollectingWindow = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            // 非 Windows 没有命名管道多实例合并，直接执行
            var only = new List<string>(myPaths);
            Dispatcher.UIThread.Post(() => onCollected(only, null));
            return;
        }

        var mutex = new Mutex(true, mutexName, out bool firstInstance);
        if (!firstInstance)
        {
            // 后到实例：把路径交给首实例后退出，避免多开窗口。
            // 但首实例可能已经收摊（管道关了）：此时绝不能直接退出——那条路径会人间蒸发、
            // 用户毫无感知。宁可自己多开一个窗口，也要把自己的路径处理掉。
            if (SendPathsThroughPipe(myPaths, pipeName))
            {
                App.DebugLog($"IPC({pipeName}) 后到实例：已投递 {myPaths.Count} 条路径，退出");
                mutex.Dispose();
                AppShutdown.Request(desktop.Shutdown);
                return;
            }

            App.DebugLog($"IPC({pipeName}) 后到实例：管道不可用 → 自己跑一遍（{myPaths.Count} 条路径）");
            mutex.Dispose();
            var alone = new List<string>(myPaths);
            Dispatcher.UIThread.Post(() => onCollected(alone, null));
            return;
        }

        var allPaths = new List<string>(myPaths);
        var cts = new CancellationTokenSource();
        var pipeReady = new ManualResetEventSlim(false);

        Window? collectingWindow = null;
        if (createCollectingWindow != null)
        {
            collectingWindow = createCollectingWindow(cts);
            collectingWindow.Show();
            desktop.MainWindow = collectingWindow;
        }

        var pipeServer = StartPipeServer(allPaths, cts.Token, pipeName, pipeReady);
        pipeReady.Wait(3000);

        _ = Task.Run(() =>
        {
            // 单文件时只等一个 collectDelay（不拖慢单击右键），多选时只要还有新路径陆续到达
            // 就继续等 —— 固定一刀切会丢掉冷启动较慢的那批进程（issue #94）
            var stopwatch = Stopwatch.StartNew();
            CollectUntilConverged(
                () => SnapshotCount(allPaths),
                collectDelay,
                MaxCollectWait,
                () => stopwatch.Elapsed,
                Thread.Sleep,
                () => cts.IsCancellationRequested);

            // 先停管道、等它真的退出，再交棒：否则「刚宣布收齐」与「客户端仍在写」会撞车，
            // 已经写进 allPaths 却没人处理的路径，同样是丢失
            cts.Cancel();
            try { pipeServer.Wait(TimeSpan.FromSeconds(1)); }
            catch (AggregateException) { }

            mutex.Dispose();

            List<string> collected;
            lock (allPaths) { collected = new List<string>(allPaths); }

            App.DebugLog($"IPC({pipeName}) 首实例：收集结束，共 {collected.Count} 条路径");

            Dispatcher.UIThread.Post(() =>
            {
                try
                {
                    onCollected(collected, collectingWindow);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"RunWithPathCollector ({pipeName}): onCollected failed: {ex.Message}");
                    // 收集后的流程根本没起来（onCollected 抛异常）：这是失败，脚本必须能看见。
                    // 其余几处默认 0 是有意的——多实例转发成功、提权重启成功、--help/--test 都算正常完成。
                    AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
                }
            });
        });
    }

    /// <summary>
    /// 收集静默循环（纯逻辑，便于单测）：每隔 <paramref name="collectDelay"/> 取一次路径数，
    /// 与上一轮相同即认为「来齐了」；期间只要有增长就续期，硬上限 <paramref name="maxWait"/>。
    /// </summary>
    /// <returns>实际等待的轮次数。</returns>
    internal static int CollectUntilConverged(
        Func<int> snapshotCount,
        TimeSpan collectDelay,
        TimeSpan maxWait,
        Func<TimeSpan> elapsedProvider,
        Action<TimeSpan> sleep,
        Func<bool>? shouldStopCollecting = null)
    {
        var lastCount = snapshotCount();
        var rounds = 0;
        while (elapsedProvider() < maxWait)
        {
            if (shouldStopCollecting?.Invoke() == true)
                break;

            sleep(collectDelay);
            rounds++;
            var count = snapshotCount();
            if (count == lastCount)
                break;
            lastCount = count;
        }

        return rounds;
    }

    private static int SnapshotCount(List<string> allPaths)
    {
        lock (allPaths)
        {
            return allPaths.Count;
        }
    }

    internal static Task StartPipeServer(List<string> allPaths, CancellationToken ct, string pipeName, ManualResetEventSlim readyEvent)
    {
        return Task.Run(async () =>
        {
            try
            {
                readyEvent.Set();
                while (!ct.IsCancellationRequested)
                {
                    using var pipe = new NamedPipeServerStream(
                        pipeName, PipeDirection.In, -1,
                        PipeTransmissionMode.Message, PipeOptions.Asynchronous);
                    try
                    {
                        await pipe.WaitForConnectionAsync(ct);
                        var receivedCount = 0;
                        using var reader = new StreamReader(pipe);
                        string? line;
                        while ((line = await reader.ReadLineAsync()) != null)
                        {
                            lock (allPaths)
                            {
                                if (!allPaths.Contains(line) && (File.Exists(line) || Directory.Exists(line)))
                                {
                                    allPaths.Add(line);
                                    receivedCount++;
                                }
                            }
                        }
                        Debug.WriteLine($"PipeServer ({pipeName}): received {receivedCount} new paths from client");
                    }
                    catch (OperationCanceledException) { throw; }
                    finally { pipe.Dispose(); }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception pipeEx) { Debug.WriteLine($"PipeServer ({pipeName}): error: {pipeEx.Message}"); }
        }, ct);
    }

    /// <summary>
    /// 把路径交给首实例。
    /// </summary>
    /// <remarks>
    /// 首实例刚建好互斥量、还没把命名管道挂上去的那个瞬间，后到实例的 <c>Connect</c> 必然失败。
    /// 这时若直接判定「管道不可用」，就会退化成「各开各的窗口」，而合并压缩的输出路径是同一个，
    /// 两个进程抢同一个包 → 弹「文件冲突」对话框卡住（实测：51 个多选只产出 9 个 entry）。
    /// 所以这里要重试：互斥量在手就说明首实例存在，等它把管道挂起来是值得的。
    /// </remarks>
    /// <returns>
    /// <c>true</c> = 首实例收下了（本实例可以退出）；<c>false</c> = 重试后仍然没有管道，
    /// 调用方必须自己处理这些路径，**不能**当作已投递而静默退出（issue #94 的根因之一）。
    /// </returns>
    internal static bool SendPathsThroughPipe(List<string> paths, string pipeName)
    {
        for (var attempt = 0; attempt < PipeDeliveryAttempts; attempt++)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
                pipe.Connect(PipeConnectTimeoutMs);
                using var writer = new StreamWriter(pipe);
                foreach (var p in paths)
                    writer.WriteLine(p);
                writer.Flush();
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"SendPathsThroughPipe ({pipeName}) attempt {attempt + 1} failed: {ex.Message}");
            }

            if (attempt < PipeDeliveryAttempts - 1)
                Thread.Sleep(PipeDeliveryRetryDelayMs);
        }

        return false;
    }

}
