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
/// App 的 CLI 压缩族部分（自 App.axaml.cs 拆分，纯移动）。
/// </summary>
public partial class App : Application
{
    // ════════════════════════════════════════════════════════════════
    //  --compress : IPC + CompressSettingsWindow
    // ════════════════════════════════════════════════════════════════

    private static void HandleCompress(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有：stderr 说明 + 退出码 1（脚本据此判定失败）
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 显式管理退出：对话框关闭时默认 ShutdownMode(OnLastWindowClose) 会立即退出进程，
        // 但压缩流程需要在对话框关闭后继续显示 ProgressWindow（对齐 WPF HandleCompress 的
        // app.ShutdownMode = OnExplicitShutdown 用法）
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // 多实例合并交给统一的收集器：固定 800ms 一刀切会丢掉冷启动慢的那批进程（issue #94）。
        // 收集期显示纯文字弹窗（不用 ProgressWindow：按钮/进度条会让用户误以为压缩已开始）。
        RunWithPathCollector(
            myPaths, desktop, CompressMutexName, CompressPipeName,
            TimeSpan.FromMilliseconds(800),
            (allPaths, collectingWindow) =>
            {
                collectingWindow?.Close();
                _ = RunCompressDialogCliAsync(allPaths, desktop);
            },
            _ => new CollectingWindow());
    }

    private static async Task RunCompressDialogCliAsync(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            await ShowCompressDialogAndRun(paths, desktop);
        }
        catch (Exception ex)
        {
            App.DebugLog($"HandleCompress: ShowCompressDialogAndRun 异常: {ex.Message}");
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
        }
    }

    private static async Task ShowCompressDialogAndRun(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        // CLI 宿主差异：没有属主窗口（Owner = null）、进度窗口本身就是终端窗口，
        // 因此用 CLI 呈现器；退出进程由本方法在拿到结局后显式收口。
        var presenter = new CliProgressPresenter();
        var session = new CompressSession();
        var context = new CompressRunContext(
            Owner: null,
            Presenter: presenter,
            ExitPolicy: ExitPolicy.None,
            IsCompressFlow: true);

        var dialog = new CompressSettingsWindow(session, context, paths);
        Services.NativeSplash.Hook(dialog); // startup-native-splash：终端窗口出现即关 splash

        // CLI 模式没有主窗口，无法用 ShowDialog(owner)，改用非模态 Show + Completion 等待结果。
        // ShutdownMode 已由 HandleCompress 改为 OnExplicitShutdown：默认 OnLastWindowClose 会在
        // 弹窗（唯一窗口）关闭瞬间同步触发应用退出，导致确认后的压缩 continuation 来不及执行。
        dialog.Show();
        desktop.MainWindow = dialog;

        var confirmation = await dialog.Completion;
        if (confirmation is not Confirmed<CompressSettings> confirmed)
        {
            // 取消 / 用户点 X：静默退出（对齐旧 Closed 事件「未开始压缩即退出」的语义）。
            // 退出码 3 而不是 0：什么都没压缩，脚本不该当成功。
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Cancelled);
            return;
        }

        var outcome = await dialog.RunConfirmedAsync(confirmed.Value);
        if (outcome.IsNotStarted)
        {
            // 前置不成立（如过滤器把条目全裁掉）没有进度窗可承载原因：必须显式提示再退出。
            await AppMessageBox.Show(outcome.Reason, LocalizationManager.T("Compress_Title"),
                MessageBoxButton.OK, MessageBoxImage.Warning, dialog);
        }

        // 成功/取消/失败都要显式退出：CLI 隐藏主窗口后无人再关进程，挂后台等于永不返回。
        // 退出码取结局状态：NotStarted / Failed 都是「没压出东西」或「压坏了」，一律 1。
        AppShutdown.Request(desktop.Shutdown, CliExitCode.FromOutcome(outcome.State));
    }

    // ════════════════════════════════════════════════════════════════
    //  --compress-quick : defaults + ProgressWindow, then exit
    // ════════════════════════════════════════════════════════════════

    private static void HandleCompressQuick(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有：stderr 说明 + 退出码 1（脚本据此判定失败）
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 显式管理退出：进度窗口是 CLI 模式下唯一窗口，默认 OnLastWindowClose 会在用户
        // 点击 X 时立即退出进程，后台压缩被强杀留下损坏的压缩包（对齐 WPF 的 OnExplicitShutdown 用法）
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var settings = AppSettings.Load();

        // Auto-determine output path from first source
        var first = myPaths[0];
        var dir = File.Exists(first)
            ? Path.GetDirectoryName(first)
            : Path.GetDirectoryName(first.TrimEnd('\\', '/'));
        dir ??= Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        // 命名统一收敛到 CompressPathPlanner（与 GUI 同一条路径）：模板非空时按模板渲染，
        // 为空/渲染失败时它返回 null，这里退回原来的「首源主名 + 格式扩展名」。
        var renderedName = CompressPathPlanner.ComputeSingleArchiveName(
            myPaths, settings.DefaultFormat, settings.FileNameTemplateQuick, DateTime.Now);
        if (renderedName is null)
        {
            var baseName = Path.GetFileNameWithoutExtension(first.TrimEnd('\\', '/'));
            renderedName = baseName + CompressPathPlanner.GetFormatExtension(settings.DefaultFormat);
        }

        var outputPath = Path.Combine(dir, renderedName);

        var request = new CompressRequest
        {
            SourcePaths = myPaths,
            Mode = CompressOutputMode.Manual,
            Format = settings.DefaultFormat,
            CompressionLevel = settings.DefaultLevel,
            OutputPath = outputPath,
            PreserveDirectoryRoot = true,
            // 文件冲突默认策略（ask = 弹窗；来自设置，仅本次压缩生效）
            ConflictAction = settings.CompressFileConflictAction,
            // 源文件读取错误（被占用等）→ 弹 ErrorDialog（重试/跳过/中止）
            ErrorResolver = CompressFlow.CreateErrorResolver(),
            // Phase 2 / Task 10：自适应三开关 + 覆盖规则 + 用户自定义格式（CLI 与 GUI 同口径）
            // 注意：只传规则而不传 AdaptiveCompression 时 ResolveLevel 会直接返回全局级别，规则等于没生效。
            AdaptiveCompression = settings.AdaptiveCompression,
            AdaptiveSmartDetect = settings.AdaptiveSmartDetect,
            MultiThreadedCompression = settings.MultiThreadedCompression,
            AdaptiveOverrides = new List<AdaptiveOverrideRule>(settings.AdaptiveOverrides ?? new List<AdaptiveOverrideRule>()),
            CustomFormats = new List<FormatDefinition>(settings.CustomFormats ?? new List<FormatDefinition>()),
        };

        // 即发即忘：进度窗自己负责跑完并关闭。退出码只能等它跑完才知道，
        // 所以用 ExitWithCodeAsync 包一层——它无论成功/失败都会把码交给退出漏斗。
        _ = ExitWithCodeAsync(
            CompressWithProgress(request, LocalizationManager.T("Cli_QuickCompress"), desktop),
            desktop);
    }

    // ════════════════════════════════════════════════════════════════
    //  --compress-separate : IPC + per-item batch compress
    // ════════════════════════════════════════════════════════════════

    private static void HandleCompressSeparate(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有：stderr 说明 + 退出码 1（脚本据此判定失败）
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 显式管理退出：进度窗口是 CLI 模式下唯一窗口，默认 OnLastWindowClose 会在用户
        // 点击 X 时立即退出进程，后台压缩被强杀留下损坏的压缩包（对齐 WPF 的 OnExplicitShutdown 用法）
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // 多实例合并走统一收集器（issue #94）：固定 800ms 一刀切会让后到的路径静默消失
        RunWithPathCollector(
            myPaths, desktop, CompressSeparateMutexName, CompressSeparatePipeName,
            TimeSpan.FromMilliseconds(800),
            (allPaths, collectingWindow) =>
            {
                // 非 Windows / 后到实例兜底时没有收集窗，交给呈现器自己建窗
                _ = RunCompressSeparateThenExitAsync(allPaths, desktop, collectingWindow as ProgressWindow);
            },
            cts => CreateSeparateCollectingWindow(myPaths, cts));
    }

    /// <summary>
    /// <c>--compress-separate</c> 的收集期窗口：直接用进度窗（对齐 WPF HandleCompressSeparate），
    /// 列表预填首实例路径，让 IPC 收集期间也有可见反馈；合并结束后同一个窗口接着跑压缩。
    /// </summary>
    private static ProgressWindow CreateSeparateCollectingWindow(List<string> myPaths, CancellationTokenSource collectCts)
    {
        var progressWindow = new ProgressWindow(LocalizationManager.T("Progress_Batch_Title"));
        Services.NativeSplash.Hook(progressWindow); // startup-native-splash：进度窗即终端窗口
        progressWindow.InitCancellation();
        progressWindow.InitBatchMode(myPaths);
        progressWindow.SetProgress(0, LocalizationManager.T("App_CompressCollecting"));
        // IPC 收集期间点取消 → 立即终止管道收集，不再等后到实例
        progressWindow.CancellationToken.Register(() => collectCts.Cancel());
        return progressWindow;
    }

    /// <summary>
    /// 等压缩任务跑完再退出，并把它的退出码原样传出去（CLI 的三个压缩入口共用）。
    ///
    /// <para>
    /// <b>为什么不让 <see cref="CompressWithProgress"/> 自己退出：</b>它跑在
    /// <c>--compress-separate</c> / <c>--compress-combined</c> 的 <c>finally</c> 里，
    /// 那些 finally 负责「无论如何都退出进程」。若两者都调 <see cref="AppShutdown.Request"/>，
    /// 后到的默认 0 会盖掉内层刚判定出的失败码（<c>Request</c> 只是直转 <c>Shutdown</c>，
    /// 后者以最后一次为准）——脚本就会把失败当成功。所以退出点只有一个，在这里。
    /// </para>
    ///
    /// <para>
    /// <c>exitCode</c> 初值是 <see cref="CliExitCode.Failure"/>：内层若抛异常（await 不返回），
    /// <c>finally</c> 仍会执行，此时绝不能报成功。
    /// </para>
    /// </summary>
    private static async Task ExitWithCodeAsync(
        Task<int> run,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var exitCode = CliExitCode.Failure;
        try { exitCode = await run; }
        finally { AppShutdown.Request(desktop.Shutdown, exitCode); }
    }

    private static async Task RunCompressSeparateThenExitAsync(
        List<string> paths,
        IClassicDesktopStyleApplicationLifetime desktop,
        ProgressWindow? progressWindow)
    {
        await ExitWithCodeAsync(RunCompressSeparate(paths, desktop, progressWindow), desktop);
    }

    private static async Task<int> RunCompressSeparate(
        List<string> paths,
        IClassicDesktopStyleApplicationLifetime desktop,
        ProgressWindow? existingWindow = null)
    {
        var settings = AppSettings.Load();

        var request = new CompressRequest
        {
            SourcePaths = paths,
            Mode = CompressOutputMode.Separate,
            Format = settings.DefaultFormat,
            CompressionLevel = settings.DefaultLevel,
            PreserveDirectoryRoot = true,
            // 文件名模板（分别压缩默认值）：没有预览阶段，靠请求把命名规则带到执行侧
            FileNameTemplate = string.IsNullOrWhiteSpace(settings.FileNameTemplateSeparate) ? null : settings.FileNameTemplateSeparate,
            TemplateTimestamp = DateTime.Now,
            // 文件冲突默认策略（ask = 弹窗；来自设置，仅本次压缩生效）
            ConflictAction = settings.CompressFileConflictAction,
            // 源文件读取错误（被占用等）→ 弹 ErrorDialog（重试/跳过/中止）
            ErrorResolver = CompressFlow.CreateErrorResolver(),
            // Phase 2 / Task 10：自适应三开关 + 覆盖规则 + 用户自定义格式（CLI 与 GUI 同口径）
            // 注意：只传规则而不传 AdaptiveCompression 时 ResolveLevel 会直接返回全局级别，规则等于没生效。
            AdaptiveCompression = settings.AdaptiveCompression,
            AdaptiveSmartDetect = settings.AdaptiveSmartDetect,
            MultiThreadedCompression = settings.MultiThreadedCompression,
            AdaptiveOverrides = new List<AdaptiveOverrideRule>(settings.AdaptiveOverrides ?? new List<AdaptiveOverrideRule>()),
            CustomFormats = new List<FormatDefinition>(settings.CustomFormats ?? new List<FormatDefinition>()),
        };

        // 标题用批处理专用标题（InitBatchMode 不再覆盖标题，由调用方传入）
        return await CompressWithProgress(
            request,
            LocalizationManager.T("Progress_Batch_Title"),
            desktop,
            existingWindow);
    }

    // ════════════════════════════════════════════════════════════════
    //  --compress-combined : IPC + single combined archive
    // ════════════════════════════════════════════════════════════════

    private static void HandleCompressCombined(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有：stderr 说明 + 退出码 1（脚本据此判定失败）
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 显式管理退出：进度窗口是 CLI 模式下唯一窗口，默认 OnLastWindowClose 会在用户
        // 点击 X 时立即退出进程，后台压缩被强杀留下损坏的压缩包（对齐 WPF 的 OnExplicitShutdown 用法）
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // 多实例合并走统一收集器（issue #94）：固定 800ms 一刀切会让后到的路径静默消失
        RunWithPathCollector(
            myPaths, desktop, CompressCombinedMutexName, CompressCombinedPipeName,
            TimeSpan.FromMilliseconds(800),
            (allPaths, _collectingWindow) => { _ = RunCompressCombinedThenExitAsync(allPaths, desktop); });
    }

    private static async Task RunCompressCombinedThenExitAsync(
        List<string> paths,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        await ExitWithCodeAsync(RunCompressCombined(paths, desktop), desktop);
    }

    private static async Task<int> RunCompressCombined(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var settings = AppSettings.Load();

        // Determine common parent for archive name
        var commonParent = FindCommonParent(paths);
        string parentDir;
        string archiveName;

        if (commonParent != null && !IsDriveRoot(commonParent))
        {
            parentDir = commonParent;
            archiveName = Path.GetFileName(commonParent.TrimEnd('\\', '/'));
        }
        else
        {
            // No common parent: use first file's directory
            var first = paths[0];
            parentDir = Path.GetDirectoryName(first.TrimEnd('\\', '/'))
                ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            archiveName = Path.GetFileNameWithoutExtension(first.TrimEnd('\\', '/'));
        }

        var ext = settings.DefaultFormat == "tar.gz" ? ".tar.gz" : "." + settings.DefaultFormat;
        var outputPath = Path.Combine(parentDir, archiveName + ext);

        var request = new CompressRequest
        {
            SourcePaths = paths,
            // 单包合并（--compress-combined）：行为与 Manual 一致（多源一个包），只是走 CLI 不弹设置窗
            Mode = CompressOutputMode.Manual,
            Format = settings.DefaultFormat,
            CompressionLevel = settings.DefaultLevel,
            OutputPath = outputPath,
            PreserveDirectoryRoot = true,
            // 文件冲突默认策略（ask = 弹窗；来自设置，仅本次压缩生效）
            ConflictAction = settings.CompressFileConflictAction,
            // 源文件读取错误（被占用等）→ 弹 ErrorDialog（重试/跳过/中止）
            ErrorResolver = CompressFlow.CreateErrorResolver(),
            // Phase 2 / Task 10：自适应三开关 + 覆盖规则 + 用户自定义格式（CLI 与 GUI 同口径）
            // 注意：只传规则而不传 AdaptiveCompression 时 ResolveLevel 会直接返回全局级别，规则等于没生效。
            AdaptiveCompression = settings.AdaptiveCompression,
            AdaptiveSmartDetect = settings.AdaptiveSmartDetect,
            MultiThreadedCompression = settings.MultiThreadedCompression,
            AdaptiveOverrides = new List<AdaptiveOverrideRule>(settings.AdaptiveOverrides ?? new List<AdaptiveOverrideRule>()),
            CustomFormats = new List<FormatDefinition>(settings.CustomFormats ?? new List<FormatDefinition>()),
        };

        return await CompressWithProgress(request, LocalizationManager.T("Cli_CombinedCompress"), desktop);
    }

    // ════════════════════════════════════════════════════════════════
    //  Shared: compress with ProgressWindow
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 跑一次压缩并返回退出码，<b>不退出进程</b>（退出由调用方经 <see cref="ExitWithCodeAsync"/> 统一负责）。
    /// </summary>
    /// <remarks>
    /// 退出码只有「全部条目都成功」才是 0：部分失败说明有些文件没压进去，
    /// 脚本把 0 当成功会拿到残缺包。取消是独立码（3），与失败区分。
    /// </remarks>
    private static async Task<int> CompressWithProgress(
        CompressRequest request,
        string title,
        IClassicDesktopStyleApplicationLifetime desktop,
        ProgressWindow? existingWindow = null)
    {
        // 无人值守判定必须在建窗之前置位：冲突策略降级、错误窗超时都读它。
        CliHostPolicy.EnterUnattendedIfApplicable();

        // IPC 收集阶段用户已点 X 关闭窗口：不再启动压缩，直接退出（OnExplicitShutdown 下进程不会被
        // OnLastWindowClose 自动终止，必须显式 Shutdown，否则后台压缩会继续在不可见窗口上运行）
        if (existingWindow != null && !existingWindow.IsVisible)
        {
            // 用户主动放弃 = 没压缩，也不是错误（计划 §4 明确定为「沿用现状」= 成功码，
            // 因为这条路径只在 GUI 双击/右键的交互场景里出现，脚本不会走到）。
            return CliExitCode.Success;
        }

        // 无人值守：ask 没有可问的人 ⇒ 一次性降级成 rename（保留不丢数据的语义）
        var conflictCode = CliHostPolicy.ResolveConflictAction(request.ConflictAction);

        // 窗口生命周期交给 CLI 呈现器：已有的收集窗不重复 Show，操作放线程池执行；
        // 本方法只保留「部分失败怎么呈现」「路径历史何时写」「进程何时退」这三个业务决策。
        var presenter = new CliProgressPresenter(
            existingWindow,
            window => desktop.MainWindow = window,
            runOperationOffUiThread: true);

        int failedCount = 0;
        try
        {
            await presenter.RunAsync(new ProgressRunRequest
            {
                Title = title,
                // 始终显示文件列表（单文件也显示）：批处理列表项 = 输出路径
                DisplayPaths = AvaloniaCompressService.GetOutputPaths(request),
                ConfigureWindow = window =>
                {
                    // Task 6: 压缩流程标记 → 详细面板显示「压缩通道」说明行（Store 类文件不占通道）
                    window.IsCompressFlow = true;
                    // 「冲突时:」能力位 + 初值（与下方 resolver 的 livePolicy 同源，避免死开关）
                    window.SetConflictPolicyControl(ConflictPolicyFlow.Compress, conflictCode);
                    // 列表播种：压缩流程枚举全量条目（后台；失败/取消/超阈值放弃，终态 upsert 兜底）
                    CompressFlow.TrySeedEntryItemsInBackground(window, request, window.CancellationToken);
                },
                Operation = async (progress, token) =>
                {
                    var result = await new AvaloniaCompressService().CompressAsync(
                        request,
                        progress,
                        token,
                        // 冲突处理统一走 CompressFlow（弹窗 + ApplyToAll 记忆），与主窗口共用；
                        // 实时策略源 = 进度窗口下拉，勾「应用到全部」后回写下拉
                        conflictResolver: CompressFlow.CreateResolver(
                            info => CompressFlow.ShowConflictDialogAsync(presenter.ActiveWindow!, info),
                            conflictCode,
                            () => presenter.ActiveWindow?.ConflictPolicyCode,
                            code => presenter.ActiveWindow?.SyncConflictPolicyFromDialog(code)),
                        onItemStatus: (index, status) =>
                        {
                            // 逐项状态更新驱动批处理文件列表（对齐 WPF CompressAsync onItemStatus 接线）
                            if (presenter.ActiveWindow is { } window)
                            {
                                window.SetCurrentBatchItem(index);
                                window.UpdateBatchItemStatus(index, status);
                            }
                        },
                        onItemOutputPath: (index, outputPath) =>
                        {
                            // 冲突解决后（自动重命名/手输包名）把列表里的旧包名换成实际包名
                            presenter.ActiveWindow?.UpdateBatchItemName(index, outputPath);
                        });
                    failedCount = result.Failed;
                },
                OnCompleted = window =>
                {
                    if (failedCount > 0)
                    {
                        // 部分条目失败（如权限不足）：错误汇总 + 压钉等用户手动关闭
                        window.SetErrorSummary(
                            LocalizationManager.T("Progress_WriteFailed_Fmt", failedCount, request.OutputPath));
                        window.CompleteWithErrors();
                        return;
                    }

                    // 成功：压缩完成后把输出目录写入路径历史（**在自动关闭倒计时之前**，与原实现同刻）
                    CompressFlow.RecordOutputHistory(request);
                    window.SetComplete(LocalizationManager.T("Cli_StatusDone"));
                },
            });
        }
        catch (Exception ex)
        {
            // 呈现器已把错误摘要写进窗口并等用户关闭，这里只记录并退出（对齐旧 CLI 的 stderr 通道）
            Console.Error.WriteLine($"Compression failed: {ex.Message}");
            return CliExitCode.Failure;
        }

        // 成功/取消/失败/前置不成立都要显式退出进程（CLI 无主窗口兜底关闭）——由调用方做。
        // 退出码只有「全部条目都成功」才是 0：部分失败说明有些文件没压进去，
        // 脚本把 0 当成功会拿到残缺包。
        return failedCount > 0 ? CliExitCode.Failure : CliExitCode.Success;
    }

    // ════════════════════════════════════════════════════════════════
    //  Path utilities —— 实现已下沉到 Core 的 PathCommonality
    //  （Core 的 CompressPathPlanner.ResolveAutoName 也要用同一套算法，
    //   这里只保留委派，避免出现多份拷贝。ShellExt 的 ContextMenuHandler
    //   是独立程序集里的镜像，无法引用 Core 之外的同名实现，保持原样。）
    // ════════════════════════════════════════════════════════════════

    internal static string? FindCommonParent(List<string> paths)
        => PathCommonality.FindCommonParent(paths);

    internal static bool IsDriveRoot(string path)
        => PathCommonality.IsDriveRoot(path);
}
