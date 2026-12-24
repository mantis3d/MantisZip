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
/// App 的 CLI 解压族部分（自 App.axaml.cs 拆分，纯移动）。
/// </summary>
public partial class App : Application
{
    // ════════════════════════════════════════════════════════════════
    //  Extract helpers
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 为 CLI 解压解析密码：从 PasswordManager 查找已保存密码并快速验证。
    /// </summary>
    private static string? ResolveCliPassword(string archivePath, IArchiveEngine engine)
    {
        try
        {
            var service = new PasswordService();

            // 方案 A：非加密包不做密码匹配。否则 QuickVerifyPassword 在包无加密条目时对任意密码
            // 恒返回 true → 误判「密码匹配成功」→ 进度窗口批处理行点亮只应在加密包出现的 🔑 徽标。
            if (!service.HasEncryptedEntries(archivePath, engine))
            {
                DebugLog($"CLI extract: '{archivePath}' has no encrypted entries, skipping password matching");
                return null;
            }

            var allMatches = PasswordManager.Instance.FindMatchingPasswords(archivePath);
            foreach (var entry in allMatches)
            {
                var pwd = entry.Password;
                if (string.IsNullOrEmpty(pwd)) continue;

                var verifyInfo = service.QuickVerifyPasswordEx(archivePath, pwd, engine);
                if (verifyInfo.Result == PasswordVerificationResult.Success)
                {
                    DebugLog($"CLI extract: saved password matched for '{archivePath}'");
                    return pwd;
                }
                if (verifyInfo.Result == PasswordVerificationResult.CorruptedOrInvalid)
                {
                    DebugLog($"CLI extract: archive corrupted, stopping password attempts for '{archivePath}'");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            DebugLog($"CLI extract: password lookup failed: {ex.Message}");
        }
        return null;
    }

    /// <summary>
    /// 内联密码库查找：在匹配 <paramref name="archivePath"/> 规则命中的条目中按明文密码反查，
    /// 取其匹配规则（Patterns 拼接）与描述，供进度窗口批处理行的密码徽标 Flyout 展示。
    /// 镜像 <c>MainWindowViewModel.FindSavedPasswordEntry</c>（private static，不可跨类调用）的容错；
    /// 查找失败返回 (null, null)，不阻断解压（Flyout 对应行自动隐藏）。
    /// </summary>
    private static (string? Rule, string? Description) LookupPasswordRuleAndDescription(
        string archivePath, string? password)
    {
        if (string.IsNullOrEmpty(password))
            return (null, null);
        try
        {
            var entry = PasswordManager.Instance.FindMatchingPasswords(archivePath)
                .FirstOrDefault(e => e.Password == password);
            if (entry == null)
                return (null, null);
            var rule = entry.Patterns is { Count: > 0 } ? string.Join("; ", entry.Patterns) : null;
            return (rule, entry.Description);
        }
        catch (Exception ex)
        {
            DebugLog($"FindMatchingPasswords failed: {ex.Message}");
            return (null, null);
        }
    }

    /// <summary>
    /// 带提权支持的异步解压。先检查目标目录可写性，权限不足时弹出提权对话框。
    /// 自动尝试已保存密码。
    /// </summary>
    /// <returns>
    /// 进程退出码（<see cref="CliExitCode"/>）；<c>null</c> = 已在内部请求退出（UAC 提权重启），
    /// 调用方<b>不要</b>再 <c>AppShutdown.Request</c>。
    /// </returns>
    private static async Task<int?> TryExtractArchiveAsync(
        string archivePath,
        string targetDir,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            // Pre-check target directory writability
            var unwritable = new List<string>();
            if (!IsDirectoryWritable(targetDir))
                unwritable.Add(targetDir);

            if (unwritable.Count > 0)
            {
                var restarted = await HandleElevationAsync(unwritable, originalArgs, desktop);
                // 提权重启成功：HandleElevationAsync 内部已经 Request 过退出，这里给 null
                // 让调用方不要再 Request（否则第二次 shutdown 会带上另一个码）。
                // 用户拒绝 / 已提权仍失败：两种都是「没解压」，按失败收尾。
                return restarted ? null : CliExitCode.Failure;
            }

            var engine = ArchiveEngineFactory.GetEngineByExtension(archivePath);
            if (engine == null)
            {
                Console.Error.WriteLine($"Unsupported archive format: {archivePath}");
                return CliExitCode.Failure;
            }

            var password = ResolveCliPassword(archivePath, engine);
            var outcome = await RunCliExtractWithProgressAsync(
                archivePath, targetDir, password, engine, originalArgs, desktop);
            // 进度窗内部若已走提权重启，同样给 null（它自己的 HandleElevationAsync 已 Request 过）
            return outcome;
        }
        catch (UnauthorizedAccessException)
        {
            var restarted = await HandleElevationAsync(new[] { targetDir }, originalArgs, desktop);
            return restarted ? null : CliExitCode.Failure;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Extraction failed: {ex.Message}");
            return CliExitCode.Failure;
        }
    }

    /// <summary>
    /// 带提权支持的异步智能解压。先分析目标目录可写性，权限不足时弹出提权对话框。
    /// 解压成功后根据 DeleteArchiveAfterExtract 设置尝试删除原包。
    /// 自动尝试已保存密码；结构分析阶段发现是加密头包时弹密码框取密码后重试。
    /// </summary>
    private static async Task<int?> TryExtractSmartAsync(
        string archivePath,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        string targetDir = string.Empty;
        string? stripRoot = null;
        string? addRoot = null;
        try
        {
            var engine = ArchiveEngineFactory.GetEngineByExtension(archivePath);
            if (engine == null)
            {
                Console.Error.WriteLine($"Unsupported archive format: {archivePath}");
                return CliExitCode.Failure;
            }

            // 密码必须在结构分析之前解析：加密文件名（7z -mhe=on / RAR 加密文件名）的包
            // 不给密码连条目都列不出来，结构分析必然抛密码类异常。此前该异常被外层 catch
            // 吞成一行 stderr 后进程直接退出，用户看不到任何密码框（资源管理器 / 第三方
            // 文件管理器右键「智能解压」遇到加密头包时静默失败）。
            var password = ResolveCliPassword(archivePath, engine);

            // 分析压缩包结构并确定目标目录 + 根策略（落点恒为包所在目录，
            // 「加根」那一层由根策略补；散装包加包名根，单根包不动/去根时剥根）。
            // 结构分析本身因密码失败时（加密头包且密码库无匹配）弹密码框取密码后重试。
            // 无人值守模式下 promptPassword 返回 null ⇒ 走 Cancelled 分支而不是挂死。
            (targetDir, password, stripRoot, addRoot) =
                await ResolveSmartDestWithPasswordAsync(
                    archivePath, engine, password, promptPassword: CliHostPolicy.CreatePasswordPrompt());

            // Check writability before extraction
            var unwritable = new List<string>();
            if (!IsDirectoryWritable(targetDir))
                unwritable.Add(targetDir);

            if (unwritable.Count > 0)
            {
                var restarted = await HandleElevationAsync(unwritable, originalArgs, desktop);
                return restarted ? null : CliExitCode.Failure;
            }

            return await RunCliExtractWithProgressAsync(
                archivePath, targetDir, password, engine, originalArgs, desktop, stripRoot, addRoot);
        }
        catch (PasswordRetryCancelledException)
        {
            // 用户在密码框点取消 → 静默退出（Cancelled 不弹任何提示，与解压中的取消语义一致）。
            // 无人值守下没有「用户取消」这回事：取不到密码就是缺密码，必须是可判定的 2。
            return CliHostPolicy.IsUnattended ? CliExitCode.PasswordRequired : CliExitCode.Cancelled;
        }
        catch (UnauthorizedAccessException)
        {
            if (string.IsNullOrEmpty(targetDir))
                return CliExitCode.Failure;

            var restarted = await HandleElevationAsync(new[] { targetDir }, originalArgs, desktop);
            return restarted ? null : CliExitCode.Failure;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Smart extraction failed: {ex.Message}");
            return CliExitCode.Failure;
        }
    }

    /// <summary>
    /// 智能解压目标目录 + 根策略计算（单文件与批处理共用）。
    /// <para>
    /// 落点**恒为压缩包所在目录**；「加根」那一层交给根策略补（<c>RootDirectoryMode.SmartWrap</c>
    /// 对散装/多根包加包名根、对单根包不动；<c>SmartStrip</c> 对单根包剥根、对散装包不动）。
    /// </para>
    /// <para>
    /// 旧实现把散装包的包名塞进 dest（<c>父目录\包名</c>），那实际上是「智能加根」的临时替代，
    /// 与四态里的 <c>SmartWrap</c> 重复实现；现在统一成 dest=父目录 + 根策略，
    /// 三种包型的落点与旧行为逐字节等价（由 <see cref="ArchiveRootPolicy"/> 的测试盯着）。
    /// </para>
    /// </summary>
    /// <param name="archivePath">压缩包路径。</param>
    /// <param name="engine">已解析的引擎。</param>
    /// <param name="password">
    /// 列条目用密码。<b>加密文件名的包（7z <c>-mhe=on</c> / RAR 加密文件名）不给密码连条目都列不出来</b>，
    /// 必须传入；null = 无密码。
    /// </param>
    /// <param name="ct">取消令牌（透传给引擎列条目）。</param>
    private static async Task<(string TargetDir, string? StripRoot, string? AddRoot)> ResolveSmartDestCliAsync(
        string archivePath,
        IArchiveEngine engine,
        string? password = null,
        CancellationToken ct = default)
    {
        var items = await engine.ListEntriesAsync(archivePath, password, ct);
        var parentDir = Path.GetDirectoryName(archivePath) ?? ".";

        // 读值是设置里的对外契约：两档之外的值一律回落「智能加根」
        var mode = ArchiveRootPolicy.NormalizeSmartExtractMode(AppSettings.Load().SmartExtractRootMode);
        var (stripRoot, addRoot) = ExtractRootPlan.Resolve(mode, items, archivePath);

        Console.WriteLine($"SmartExtract: mode={mode}, strip={stripRoot ?? "-"}, add={addRoot ?? "-"}, dest={parentDir}");
        return (parentDir, stripRoot, addRoot);
    }

    /// <summary>
    /// 结构分析 + 密码兜底：调用 <see cref="ResolveSmartDestCliAsync"/>，若因密码类异常失败
    /// （加密头 7z/RAR 未给密码）则取密码后重试，直到成功、用户取消或判定损坏。
    /// </summary>
    /// <remarks>
    /// 为什么需要单独一层：结构分析发生在进度窗口创建之前，此时既没有 owner 也没有
    /// <c>ProgressWindow.CurrentVisible</c>；直接复用 <see cref="PasswordRetryLoop"/> 的
    /// 「异常 → 取密码 → 重试」语义即可，弹窗退化为独立窗口。
    /// 返回的密码是最终可用的密码，调用方必须沿用它做后续解压（否则又会在解压阶段重弹一次）。
    /// </remarks>
    /// <param name="archivePath">压缩包路径。</param>
    /// <param name="engine">已解析的引擎。</param>
    /// <param name="initialPassword">密码库匹配结果（可为 null）。</param>
    /// <param name="promptPassword">取密码入口（参数 = 压缩包路径，返回 null = 取消）。
    /// 为 null 时弹 <see cref="PasswordDialog"/>；测试注入此参数即可在无 UI 环境下验证。</param>
    /// <param name="ct">取消令牌。</param>
    /// <exception cref="PasswordRetryCancelledException">用户在密码框点取消。</exception>
    /// <exception cref="InvalidDataException">压缩包损坏（继续弹密码无意义）。</exception>
    internal static async Task<(string TargetDir, string? Password, string? StripRoot, string? AddRoot)>
        ResolveSmartDestWithPasswordAsync(
        string archivePath,
        IArchiveEngine engine,
        string? initialPassword,
        Func<string, Task<string?>>? promptPassword = null,
        CancellationToken ct = default)
    {
        var targetDir = string.Empty;
        string? stripRoot = null;
        string? addRoot = null;
        var (outcome, password) = await PasswordRetryLoop.RunAsync(
            archivePath, initialPassword, engine,
            owner: null,
            setStatus: msg => Console.Error.WriteLine(msg),
            attempt: async (pwd, token) =>
            {
                // 三元组一次取全：根策略与落点必须同源，拆两次列包会拿到不一致的结论
                var resolved = await ResolveSmartDestCliAsync(archivePath, engine, pwd, token);
                targetDir = resolved.TargetDir;
                stripRoot = resolved.StripRoot;
                addRoot = resolved.AddRoot;
            },
            ct: ct,
            promptPassword: promptPassword);

        if (outcome == PasswordRetryOutcome.Cancelled)
            throw new PasswordRetryCancelledException(archivePath);
        // 损坏/无效：结构分析都失败，继续重弹密码无意义 → 抛错走既有失败收尾（绝不落成功路径）
        if (outcome == PasswordRetryOutcome.CorruptedOrInvalid)
            throw new InvalidDataException(LocalizationManager.T("Status_ArchiveCorrupted"));

        return (targetDir, password, stripRoot, addRoot);
    }

    /// <summary>
    /// 解压成功后打开目标文件夹（对齐 WPF <c>HandleExtractBatchCore</c> 的
    /// <c>OpenFolderAfterExtract &amp;&amp; allPaths.Count == 1</c> 分支）。
    /// <para>
    /// 定位走 <see cref="SmartOpenPathResolver"/>：单根目录的包直接进那一层，避免用户再点一次；
    /// 智能解压剥/加了根时按 <paramref name="stripRoot"/> / <paramref name="addRoot"/> 判定，不列包。
    /// 任何失败只记诊断日志，绝不让「打开文件夹」把已经成功的解压变成失败。
    /// </para>
    /// </summary>
    private static async Task OpenExtractedFolderAsync(
        string targetDir,
        string archivePath,
        string? password,
        string? stripRoot,
        string? addRoot)
    {
        try
        {
            var engine = stripRoot is null && addRoot is null
                ? ArchiveEngineFactory.GetEngineByExtension(archivePath)
                : null;
            var openPath = await SmartOpenPathResolver.ResolveSmartOpenPathAsync(
                archivePath, targetDir, engine, password, stripRoot, addRoot);

            if (!OperatingSystem.IsWindows()) return;

            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = openPath,
                UseShellExecute = true,
                Verb = "open",
            });
        }
        catch (Exception ex)
        {
            DebugLog($"OpenExtractedFolderAsync: failed for '{targetDir}': {ex.Message}");
        }
    }

    /// <summary>
    /// 尝试在解压后删除原始压缩包（移动到回收站）。
    /// enabledOverride 非 null 时优先使用（解压窗口逐次勾选，不读全局设置、不写回）；
    /// null 时读 AppSettings.DeleteArchiveAfterExtract。
    /// 基于 DoubleClickOpenThreshold 的文件大小检查由 UI 侧的点击事件完成，
    /// CLI 模式不做额外大小检查。
    /// 重试 3 次（200ms 间隔），给 7z.dll 等外部组件释放文件句柄的时间。
    /// </summary>
    internal static void TryDeleteArchiveAfterExtract(string archivePath, bool? enabledOverride = null)
    {
        var settings = AppSettings.Load();
        var enabled = enabledOverride ?? settings.DeleteArchiveAfterExtract;
        if (!enabled) return;
        if (string.IsNullOrEmpty(archivePath) || !File.Exists(archivePath)) return;

        // 分卷集要整组删（issue #70②）：此前只删传入的那一卷，用户看到的是「.001 没了、.002/.003 还在」。
        var targets = ArchiveVolumeSet.EnumerateVolumes(archivePath);
        if (targets.Count == 0)
            targets = [archivePath];

        foreach (var target in targets)
        {
            for (int retry = 0; retry < 3; retry++)
            {
                try
                {
                    FileSystem.DeleteFile(
                        target,
                        UIOption.OnlyErrorDialogs,
                        RecycleOption.SendToRecycleBin);
                    DebugLog($"TryDeleteArchiveAfterExtract: moved '{target}' to recycle bin ({targets.Count} volume(s))");
                    break;
                }
                catch (Exception ex) when (retry < 2)
                {
                    DebugLog($"TryDeleteArchiveAfterExtract: attempt {retry + 1} failed for '{target}': {ex.Message}");
                    Thread.Sleep(200);
                }
                catch (Exception ex)
                {
                    DebugLog($"TryDeleteArchiveAfterExtract: failed for '{target}' after 3 attempts: {ex.Message}");
                }
            }
        }
    }

    /// <summary>
    /// 启动时清理临时目录（对齐 WPF App.xaml.cs:141 CleanTempOnStartup）。
    /// 读取 AppSettings.CleanTempOnStartup，为 true 时递归删除临时目录。
    /// 失败静默（catch 后 DebugLog），绝不让启动崩溃；并发实例占用导致删除失败是正常情况。
    /// </summary>
    private static void CleanTempOnStartupCore()
    {
        try
        {
            var settings = AppSettings.Load();
            if (!settings.CleanTempOnStartup) return;

            var tempDir = AppSettings.GetTempDir();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
                DebugLog($"CleanTempOnStartupCore: deleted temp directory '{tempDir}'");
            }
        }
        catch (Exception ex)
        {
            DebugLog($"CleanTempOnStartupCore: failed to clean temp directory: {ex.Message}");
        }
    }

    /// <summary>
    /// CLI 解压入口包装：调用 TryExtractArchiveAsync，完成后带退出码 shutdown。
    /// </summary>
    private static async Task RunExtractCliAsync(
        string archivePath,
        string targetDir,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var exitCode = await TryExtractArchiveAsync(archivePath, targetDir, originalArgs, desktop);
        // null = 提权重启路径已在内部请求过退出，这里不能再 Request（否则第二个码覆盖第一个）
        if (exitCode is int code)
            AppShutdown.Request(desktop.Shutdown, code);
    }

    /// <summary>
    /// CLI 智能解压入口包装：调用 TryExtractSmartAsync，完成后带退出码 shutdown。
    /// </summary>
    private static async Task RunExtractSmartCliAsync(
        string archivePath,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var exitCode = await TryExtractSmartAsync(archivePath, originalArgs, desktop);
        if (exitCode is int code)
            AppShutdown.Request(desktop.Shutdown, code);
    }

    // ════════════════════════════════════════════════════════════════
    //  解压族入口：IPC 多实例合并（多选时 Explorer 可能逐项启动进程）
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// <c>--extract</c> 入口：先把多个实例传来的路径合并，再弹一个设置窗加载全部压缩包。
    /// </summary>
    /// <remarks>
    /// 为什么需要：Explorer 多选时，静态层叠兜底菜单的动词只带 <c>%1</c>，会为每个选中项各启动
    /// 一个进程；不合并就会出现「N 个包 = N 个设置窗 + N 个进度窗」。COM 动态菜单一次带全部
    /// 路径，走这里等于零成本（首实例收集 800ms 后照常弹窗）。
    /// </remarks>
    private static void HandleExtract(List<string> paths, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths
            .Where(p => !string.IsNullOrEmpty(p) && (File.Exists(p) || Directory.Exists(p)))
            .ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有 = 调用方给的参数无意义：stderr 说清楚，退出码按失败。
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 收集期提示窗是唯一窗口：OnLastWindowClose 会在它关闭的瞬间退出进程，
        // 导致后续设置窗来不及出现，故提前改成显式退出
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        RunWithPathCollector(
            myPaths, desktop, ExtractMutexName, ExtractPipeName,
            TimeSpan.FromMilliseconds(800),
            (allPaths, collectingWindow) =>
            {
                UpdateSplashForCollectedPaths(allPaths);
                collectingWindow?.Close();
                _ = RunExtractDialogCliAsync(allPaths, desktop);
            },
            _ => new CollectingWindow());
    }

    /// <summary>
    /// <c>--extract-here</c> / <c>--extract-to-name</c> / <c>--extract-smart</c> 入口：
    /// 同样先合并多实例路径，再按最终数量决定走单文件流程（含提权预检）还是批处理。
    /// </summary>
    private static void HandleDirectExtract(
        List<string> paths,
        string mode,
        string[] args,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var myPaths = paths
            .Where(p => !string.IsNullOrEmpty(p) && File.Exists(p))
            .ToList();
        if (myPaths.Count == 0)
        {
            // 一个有效路径都没有 = 调用方给的参数无意义：stderr 说清楚，退出码按失败。
            Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var (mutexName, pipeName) = mode switch
        {
            "toname" => (ExtractToNameMutexName, ExtractToNamePipeName),
            "smart" => (ExtractSmartMutexName, ExtractSmartPipeName),
            _ => (ExtractHereMutexName, ExtractHerePipeName),
        };

        // 这三个动词直接开始解压、没有设置窗：收集期不显示提示窗，等待也短一些，
        // 避免单击右键解压时出现明显延迟
        RunWithPathCollector(
            myPaths, desktop, mutexName, pipeName,
            TimeSpan.FromMilliseconds(400),
            (allPaths, _collectingWindow) =>
            {
                UpdateSplashForCollectedPaths(allPaths);

                if (allPaths.Count == 1)
                {
                    RunSingleDirectExtract(allPaths[0], mode, args, desktop);
                    return;
                }

                _ = RunCliDirectExtractBatchAsync(allPaths, mode, desktop);
            });
    }

    /// <summary>
    /// 收集结束后刷新 splash 文案：启动阶段只知道本进程命令行里的那一个路径（静态层叠菜单逐项启动进程），
    /// 合并完成后才拿到真实总数 —— 单个显示「正在解压 &lt;文件名&gt;」，多个显示「正在解压 N 个压缩包…」。
    /// </summary>
    private static void UpdateSplashForCollectedPaths(IReadOnlyList<string> allPaths)
    {
        var (key, specArgs) = CollectedSplashTextSpec(allPaths);
        NativeSplash.UpdateText(LocalizationManager.T(key, specArgs));
    }

    /// <summary>
    /// 收集完成后的 splash 文案 spec（纯函数，便于测试）：单个带文件名、多个带总数。
    /// </summary>
    internal static (string Key, object?[] Args) CollectedSplashTextSpec(IReadOnlyList<string> allPaths)
        => allPaths.Count == 1
            ? ("Status_ExtractingFmt", [Path.GetFileName(allPaths[0])])
            : ("Status_ExtractingBatchFmt", [allPaths.Count]);

    /// <summary>单文件直接解压（保持 IPC 合并前的原行为，含提权预检）。</summary>
    private static void RunSingleDirectExtract(
        string archivePath,
        string mode,
        string[] args,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        switch (mode)
        {
            case "toname":
                {
                    var target = Path.Combine(
                        Path.GetDirectoryName(archivePath) ?? ".",
                        GetArchiveBaseName(archivePath));
                    Directory.CreateDirectory(target);
                    _ = RunExtractCliAsync(archivePath, target, args, desktop);
                    break;
                }

            case "smart":
                _ = RunExtractSmartCliAsync(archivePath, args, desktop);
                break;

            default:
                _ = RunExtractCliAsync(archivePath, Path.GetDirectoryName(archivePath) ?? ".", args, desktop);
                break;
        }
    }

    /// <summary>
    /// CLI --extract 弹窗解压入口（对齐 WPF HandleExtractBatch mode=extract）：
    /// 弹出 ExtractSettingsWindow 让用户选择目标路径 / 冲突策略 / 过滤条件，
    /// 确认后批处理解压到所选目录，取消则直接退出。
    /// </summary>
    private static async Task RunExtractDialogCliAsync(
        List<string> paths,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            var existing = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (existing.Count == 0)
            {
                Console.Error.WriteLine(LocalizationManager.T("Cli_StatusNoValidPath"));
                AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
                return;
            }

            // 立即显示设置窗口，消除弹窗前条目列表读取的空白期：
            // 窗口秒现后由窗口自身在 Loaded 逐包后台校验（ListEntriesAsync 只读头部索引），
            // 行内徽标实时回写 ✓/🔒/⚠️；预览树跟随选中行，损坏/需密码包显示对应占位。
            //
            // CLI 宿主差异：无属主窗口（Owner = null，冲突弹窗用 presenter 的活动进度窗）、
            // 进度走 CLI presenter、退出策略为 None —— ShutdownAfterRun 会在会话 finally 里先
            // 退出，NotStarted 原因来不及展示；进程退出一律由本方法在结局后显式请求。
            var session = new ExtractSession(postActions: new CliExtractPostActions());
            var context = new ExtractRunContext(
                Owner: null,
                Presenter: new Services.CliProgressPresenter(),
                ExitPolicy: ExitPolicy.None,
                DisplayPaths: existing);
            var dialog = new ExtractSettingsWindow(session, context, existing);

            // 命令行历史行为：逐包先撞密码库（桌面窗口只复用本会话已缓存的密码）。
            // 取密策略随载荷冻结进 ExtractSettings.PasswordPolicy，由执行器消费。
            dialog.SetPasswordPolicy(ExtractPasswordPolicy.FallbackToPasswordLibrary);

            Services.NativeSplash.Hook(dialog); // startup-native-splash：终端窗口出现即关 splash

            // CLI 模式没有主窗口，无法用 ShowDialog(owner)，改用非模态 Show + 窗口的完成信号等待结局。
            // 同时必须把 ShutdownMode 改为 OnExplicitShutdown：默认 OnLastWindowClose 会在弹窗
            // （唯一窗口）关闭瞬间同步触发应用退出，导致确认后的解压 continuation 来不及执行。
            // 退出时机改由我们显式控制：取消 → 立即退出；确认 → 会话语义执行完毕后退出。
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.MainWindow = dialog;
            dialog.Show();

            var confirmation = await dialog.Completion;
            if (confirmation is not Confirmed<ExtractSettings> confirmed)
            {
                // 取消 / 点 X：静默退出，不弹任何提示。退出码 3 = 用户取消，不是失败。
                AppShutdown.Request(desktop.Shutdown, CliExitCode.Cancelled);
                return;
            }

            var outcome = await dialog.RunConfirmedAsync(confirmed.Value);
            if (outcome.IsNotStarted)
            {
                // 未开始没有进度窗承载原因：CLI 至少写到 stderr，不许静默消失。
                Console.Error.WriteLine(outcome.Reason);
            }

            AppShutdown.Request(desktop.Shutdown, CliExitCode.FromOutcome(outcome.State));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Extract dialog failed: {ex.Message}");
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
        }
    }

    /// <summary>
    /// CLI 宿主的「解压后动作」实现：命令行没有可回用的主窗口，
    /// 因此不提供「解压后打开目录」（也不显示该开关），只保留删包能力。
    /// </summary>
    private sealed class CliExtractPostActions : IExtractPostActions
    {
        private readonly DefaultExtractPostActions _open = new();

        /// <summary>
        /// 提供打开目录的能力位：<c>--extract</c> 弹窗里那个「解压后打开文件夹」复选框
        /// 此前是死开关（勾了没反应）。CLI 与桌面同一套语义 —— 用户勾了就打开。
        /// </summary>
        public bool SupportsOpenFolder => true;

        /// <summary>删包走统一入口（含回收站 / 永久删除的策略）。</summary>
        public void DeleteArchive(string archivePath, bool enabled)
            => App.TryDeleteArchiveAfterExtract(archivePath, enabled);

        /// <summary>
        /// 打开目录委托给桌面同一实现（智能定位到实际解压出来的那一层）。
        /// 无人值守（CI / 任务计划程序）不打开：那里没有可见桌面，拉起窗口只会留下无人处理的进程。
        /// </summary>
        public Task OpenFolderAsync(string destinationPath, string archivePath, string? password)
            => CliHostPolicy.IsUnattended
                ? Task.CompletedTask
                : _open.OpenFolderAsync(destinationPath, archivePath, password);
    }

    /// <summary>
    /// 在进度窗口中执行 CLI 解压（对齐 WPF HandleExtractBatchCore）。
    /// 显示批处理文件列表（单文件也显示）、逐项状态、可暂停/取消；
    /// 成功时自动关闭（2.5s，尊重 📌 KeepOpenOnComplete），失败时等待用户手动关闭。
    /// 权限不足时关闭窗口后走提权流程。
    /// </summary>
    /// <returns>
    /// 进程退出码；<c>null</c> = 提权重启路径已在内部请求过退出，调用方不要再 Request。
    /// </returns>
    private static async Task<int?> RunCliExtractWithProgressAsync(
        string archivePath,
        string targetDir,
        string? password,
        IArchiveEngine engine,
        string[] originalArgs,
        IClassicDesktopStyleApplicationLifetime desktop,
        string? stripRoot = null,
        string? addRoot = null)
    {
        // 无人值守判定（宿主开关已摘 / 无父控制台）：必须在建窗之前置位，
        // 后面取密码、冲突策略、错误窗超时都读它。
        CliHostPolicy.EnterUnattendedIfApplicable();

        // 显式管理退出：进度窗口是 CLI 模式下唯一窗口，默认 OnLastWindowClose 会在用户
        // 点击 X 时立即退出进程，后台解压被强杀中断（对齐 WPF 的 OnExplicitShutdown 用法）
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var progressWindow = new ProgressWindow(LocalizationManager.T("Progress_Title_Extract"));
        Services.NativeSplash.Hook(progressWindow); // startup-native-splash：进度窗即终端窗口
        progressWindow.InitCancellation();
        progressWindow.Show();
        desktop.MainWindow = progressWindow;

        // CLI 单文件解压：打开目录 / 删包两个开关都接线（对齐 WPF HandleExtractBatchCore 单包分支）。
        // 初值镜像设置，运行中可在窗口底部改，收尾读最终值 —— 与桌面解压路径同一套语义。
        var cliSettings = AppSettings.Load();
        progressWindow.SetExtractPostActions(
            openFolder: true, deleteArchive: true, openFolderSeed: cliSettings.OpenFolderAfterExtract);

        // 始终显示文件列表（单文件也显示）：批处理列表项 = 压缩包路径
        progressWindow.InitBatchMode(new[] { archivePath });
        progressWindow.SetCurrentBatchItem(0);

        // 路径 A（决策 D1）单文件变体：命令行已给定密码 → 直接点亮行 0 的 🔑●●●● 徽标
        if (!string.IsNullOrEmpty(password))
        {
            var (rule, desc) = LookupPasswordRuleAndDescription(archivePath, password);
            progressWindow.SetBatchPasswordState(0, BatchPasswordState.Matched, password, rule, desc);
        }

        var ct = progressWindow.CancellationToken;
        var doneEvent = new ManualResetEventSlim(false);
        Exception? captureException = null;
        bool cancelled = false;
        bool elevationRequested = false;
        bool hasFailures = false;
        // 无人值守下取不到密码：退出码 2（可判定），不是通用失败 1。
        bool passwordRequired = false;
        // 实际解压用的密码（PasswordRetryLoop 可能替换了形参里的那个）：收尾智能打开要列已加密包
        string? resolvedPassword = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var rawProgress = progressWindow.CreatePauseAwareProgress(
                    ProgressWindow.CreateBackgroundProgress(progressWindow));

                // 冲突策略来自 AppSettings.FileConflictAction（默认 ask）；
                // Ask 弹 ConflictDialog（owner=进度窗口，与 --extract 弹窗批处理同逻辑）。
                // v0.5.7：进度窗口「冲突时:」下拉是本路径的实时策略源（运行中可改），
                // 弹窗里勾「应用到全部」再把下拉同步成实际生效的动作。
                // 无人值守：ask 没有可问的人 ⇒ 一次性降级成 rename（保留不丢数据的语义）。
                var settings = AppSettings.Load();
                var conflictCode = CliHostPolicy.ResolveConflictAction(settings.FileConflictAction);
                await Dispatcher.UIThread.InvokeAsync(() =>
                    progressWindow.SetConflictPolicyControl(ConflictPolicyFlow.Extract, conflictCode));
                var options = SelectedItemsExtractService.CreateExtractOptions(
                    conflictCode,
                    async info =>
                    {
                        var result = await ExtractFlow.ShowConflictDialogAsync(progressWindow, info);
                        if (result.ApplyToAll
                            && SelectedItemsExtractService.ToConflictActionCode(result.Action) is { } policyCode)
                        {
                            progressWindow.SyncConflictPolicyFromDialog(policyCode);
                        }

                        return result;
                    },
                    livePolicy: () => progressWindow.ConflictPolicy,
                    stripRoot: stripRoot,
                    addRoot: addRoot);

                // 列表模式播种 + 并行度元数据：CLI 单文件叶子同样直连引擎、绕过 ExtractFlow.ExtractAsync，
                // 故在此补齐两处接线（与 RunCliDirectExtractBatchAsync 多文件叶子同源）。
                // InitBatchMode/SetCurrentBatchItem 已清空条目行并把并行度归零，此处只需重新播种/置位。
                ExtractFlow.TrySeedEntryItemsInBackground(
                    progressWindow, archivePath, password, filteredKeys: null, ct);
                progressWindow.SetParallelDegree(
                    ExtractFlow.ResolveDisplayParallelDegree(archivePath));

                // 叶子 5/5：单文件 CLI 解压入口（--extract-here / --extract-to-name / --extract 等）
                // 统计器包在进度事件旁路：引擎对单条目失败只计数不抛错（issue #91），
                // 不数就会把「0 文件写出」当成功（CLI 还会记路径历史 + 删源包）。
                ExtractResult? extractResult = null;
                var tracker = new ExtractOutcomeTracker(rawProgress);
                // 密码要留住：收尾的智能打开（SmartOpenPathResolver）需要它才能列已加密包
                var (singleOutcome, successPassword) = await PasswordRetryLoop.RunAsync(
                    archivePath, password, engine,
                    owner: progressWindow,
                    setStatus: msg => progressWindow.SetStatus(msg),
                    attempt: async (pwd, token) =>
                    {
                        // 每轮重试清零：上一轮写出的文件不能把本轮的 0 文件掩盖成成功
                        tracker.Reset();
                        extractResult = await engine.ExtractAsync(
                            archivePath, targetDir, pwd, tracker, token, options);
                    },
                    ct: ct,
                    promptPassword: CliHostPolicy.CreatePasswordPrompt());
                if (singleOutcome == PasswordRetryOutcome.Cancelled)
                    throw new PasswordRetryCancelledException(archivePath);
                // 密码要留住：收尾的智能打开（SmartOpenPathResolver）需要它才能列已加密包
                resolvedPassword = successPassword;
                // 损坏/无效：弹窗循环已判定继续重弹无意义 → 抛错走既有失败收尾，
                // 禁止落成功路径（否则会记录路径历史且 TryDeleteArchiveAfterExtract 会误删损坏源包）
                if (singleOutcome == PasswordRetryOutcome.CorruptedOrInvalid)
                    throw new InvalidDataException(LocalizationManager.T("Status_ArchiveCorrupted"));

                // 「一条都没写出来却有条目失败」= 实质失败（密码编码不匹配等），必须抛错
                tracker.ThrowIfNothingWritten(extractResult?.FailedEntries ?? 0);

                hasFailures = extractResult is { HasFailures: true };
                // 终态屏障：先刷空引擎期间已排队的 Background 上报，再 FinalizeBatch / SetComplete
                await progressWindow.FlushPendingReportsAsync();
                progressWindow.FinalizeBatch();
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (extractResult is { HasFailures: true })
                    {
                        // 部分条目失败（如权限不足）：显示错误汇总（对齐 WPF ExtractResult.HasFailures 路径）
                        progressWindow.SetErrorSummary(
                            LocalizationManager.T("Progress_WriteFailed_Fmt", extractResult.FailedEntries, targetDir));
                    }
                    progressWindow.SetComplete(LocalizationManager.T("Cli_StatusDone"));
                });
                Console.WriteLine($"Extracted: {archivePath} -> {targetDir}");
                // 成功后把目标目录写入路径历史（--extract-here / --extract-to-name / --extract-smart 单文件直解）
                PathHistoryManager.Record(targetDir);
                // D19: 删包时序移至窗口关闭之后（倒计时内用户可切换 🗑 开关）
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            catch (PasswordRetryCancelledException)
            {
                // 用户在密码弹窗点取消：行 0 标 ✗「已取消 - 需要密码」，走既有失败收尾（不吞、不重抛）
                captureException = new Exception(LocalizationManager.T("Status_PasswordCancelled"));
                // 无人值守下「取消」不是用户意志，而是「拿不到密码」这一环境事实 ⇒ 退出码必须可判定为 2，
                // 脚本据此补密码重试；退成通用 1 会让它当普通失败无脑重跑来撞同一堵墙。
                if (CliHostPolicy.IsUnattended)
                    passwordRequired = true;
                await progressWindow.FlushPendingReportsAsync();
                await Dispatcher.UIThread.InvokeAsync(() =>
                    progressWindow.UpdateBatchItemStatus(0, BatchItemStatus.Failed,
                        LocalizationManager.T("Status_PasswordCancelled")));
            }
            catch (UnauthorizedAccessException)
            {
                // 目录创建级权限不足：关闭窗口后由外层走提权流程
                elevationRequested = true;
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    progressWindow.Close();
                    desktop.MainWindow = null;
                });
            }
            catch (Exception ex)
            {
                captureException = ex;
                Console.Error.WriteLine($"Extraction failed: {ex.Message}");
            }
            finally
            {
                doneEvent.Set();
            }
        });

        await Task.Run(() => doneEvent.Wait());
        progressWindow.FinalizeBatch();

        if (elevationRequested)
        {
            var restarted = await HandleElevationAsync(new[] { targetDir }, originalArgs, desktop);
            return restarted ? null : CliExitCode.Failure;
        }

        if (cancelled)
        {
            await Dispatcher.UIThread.InvokeAsync(() => progressWindow.Close());
            return CliExitCode.Cancelled;
        }

        if (captureException != null)
        {
            // 失败：标记批次项为 Failed（FinalizeBatch 已把 InProgress 置为 Completed，这里覆盖为失败）
            await progressWindow.FlushPendingReportsAsync();
            progressWindow.UpdateBatchItemStatus(0, BatchItemStatus.Failed, captureException.Message);
            // 显示错误汇总并等待用户手动关闭窗口
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var (wholeErrorText, wholeErrorDetail) = WholeArchiveErrorLocalizer.ToUserText(captureException!);
                progressWindow.SetErrorSummary(wholeErrorText, wholeErrorDetail);
                progressWindow.CompleteWithErrors();
            });
            await progressWindow.AutoCloseOrWaitAsync(() => progressWindow.Close());
            // 无人值守缺密码单列一档（2）：脚本据此补密码重试，而不是当普通失败无脑重跑。
            // 其余（损坏包 / 密码编码不匹配 / 0 文件）都是「没解出东西」，退出码 1。
            return passwordRequired ? CliExitCode.PasswordRequired : CliExitCode.Failure;
        }

        // 成功：先取开关最终值（关窗后就读不到了），自动关闭（延迟来自设置 AutoCloseDelaySeconds）
        // 或等待用户手动关闭；关闭后按开关最终值打开目录 / 删包（D19 + 对齐 WPF 单包分支）
        var openFolderAfterExtract = progressWindow.OpenFolderAfterExtractValue;
        var deleteArchiveAfterExtract = progressWindow.DeleteArchiveAfterExtractValue;
        await progressWindow.AutoCloseOrWaitAsync(() => progressWindow.Close());
        // 先打开再删包：智能定位可能要列包猜公共根目录，源包还在才猜得出来
        // 无人值守（CI / 任务计划程序）不弹资源管理器：那里没有可见桌面，
        // 拉起一个窗口只会留下无人处理的进程，与 CliHostPolicy 的「无弹窗、确定性行为」相违。
        // 部分条目失败时不打开（对齐 WPF：打开逻辑只在 failed == 0 的 else 分支）——
        // 那种情况下用户该先看错误汇总，而不是被一个资源管理器窗口挡住。
        if (openFolderAfterExtract && !hasFailures && !CliHostPolicy.IsUnattended)
            await OpenExtractedFolderAsync(targetDir, archivePath, resolvedPassword, stripRoot, addRoot);
        TryDeleteArchiveAfterExtract(archivePath, deleteArchiveAfterExtract);
        // 部分条目失败仍算失败（对齐 WPF ExtractResult.HasFailures）：
        // 用户拿到了大部分文件，但「成功」会让脚本把残缺结果当完整结果用。
        return hasFailures ? CliExitCode.Failure : CliExitCode.Success;
    }

    private static string GetArchiveBaseName(string archivePath)
    {
        var name = Path.GetFileNameWithoutExtension(archivePath);
        if (archivePath.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            name = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(archivePath));
        return name;
    }

    /// <summary>
    /// CLI 直接解压批处理（--extract-here / --extract-to-name / --extract-smart 多文件）：
    /// ShellExt 多选压缩包时一次传入全部路径，此前只取第一个解压，其余被忽略。
    /// 本方法用一个进度窗口逐文件解压，每文件按 mode 独立计算目标目录
    /// （here → 压缩包所在目录；toname → 命名子目录；smart → 结构分析）。
    /// 冲突策略来自 AppSettings.FileConflictAction（Ask 弹 ConflictDialog，owner=进度窗口）。
    /// </summary>
    private static async Task RunCliDirectExtractBatchAsync(
        List<string> archivePaths,
        string mode,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // 无人值守判定必须在建窗之前置位（取密码 / 冲突策略 / 错误窗超时都读它）
        CliHostPolicy.EnterUnattendedIfApplicable();

        var progressWindow = new ProgressWindow(LocalizationManager.T("Progress_Title_Extract"));
        Services.NativeSplash.Hook(progressWindow); // startup-native-splash：进度窗即终端窗口
        progressWindow.InitCancellation();
        progressWindow.Show();
        desktop.MainWindow = progressWindow;
        progressWindow.InitBatchMode(archivePaths);

        // 多包批处理：只显示「删包」开关。打开目录有意不接线 —— 对齐 WPF
        // HandleExtractBatchCore 的 allPaths.Count == 1 判据，否则 N 个包会连弹 N 个资源管理器窗口。
        progressWindow.SetExtractPostActions(openFolder: false, deleteArchive: true, openFolderSeed: null);

        var settings = AppSettings.Load();
        // 无人值守：ask → rename，避免无声等待一个永远不会来的回答
        var conflictCode = CliHostPolicy.ResolveConflictAction(settings.FileConflictAction);
        // v0.5.7：「冲突时:」能力位 + 初值（与下方传给引擎的 livePolicy 同源，杜绝死开关）
        progressWindow.SetConflictPolicyControl(ConflictPolicyFlow.Extract, conflictCode);

        var ct = progressWindow.CancellationToken;
        var doneEvent = new ManualResetEventSlim(false);
        Exception? captureException = null;
        bool cancelled = false;
        int failedCount = 0;
        var succeededArchives = new List<string>();   // D19: 关窗后按开关最终值统一删包

        _ = Task.Run(async () =>
        {
            try
            {
                for (int i = 0; i < archivePaths.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var archivePath = archivePaths[i];
                    await Dispatcher.UIThread.InvokeAsync(() => progressWindow.SetCurrentBatchItem(i));

                    try
                    {
                        var engine = ArchiveEngineFactory.GetEngineByExtension(archivePath);
                        if (engine == null)
                        {
                            await Dispatcher.UIThread.InvokeAsync(() =>
                                progressWindow.UpdateBatchItemStatus(i, BatchItemStatus.Failed,
                                    LocalizationManager.T("Error_UnsupportedArchiveFormat")));
                            continue;
                        }

                        // 密码先解析：加密头的包（7z -mhe=on / RAR 加密文件名）不先拿到密码，
                        // 下面的 smart 结构分析连条目都列不出来（会静默失败，弹不出密码框）
                        var password = ResolveCliPassword(archivePath, engine);

                        // 每文件独立计算目标目录 + 根策略（与单文件 CLI 流程同源）
                        string targetDir;
                        string? stripRoot = null;
                        string? addRoot = null;
                        if (mode == "smart")
                        {
                            // 结构分析遇密码类异常 → 弹密码框取密码后重试（owner 解析为当前进度窗）
                            (targetDir, password, stripRoot, addRoot) =
                                await ResolveSmartDestWithPasswordAsync(
                                    archivePath, engine, password,
                                    promptPassword: CliHostPolicy.CreatePasswordPrompt());
                        }
                        else if (mode == "toname")
                        {
                            targetDir = Path.Combine(
                                Path.GetDirectoryName(archivePath) ?? ".",
                                GetArchiveBaseName(archivePath));
                            Directory.CreateDirectory(targetDir);
                        }
                        else
                        {
                            targetDir = Path.GetDirectoryName(archivePath) ?? ".";
                        }

                        // 根策略按**包**算，故冲突 options 必须逐包重建：建在循环外会让
                        // 上一包的剥根/加根串到下一包（多选混解时落点错乱）。
                        var conflictOptions = SelectedItemsExtractService.CreateExtractOptions(
                            conflictCode,
                            async info =>
                            {
                                var result = await ExtractFlow.ShowConflictDialogAsync(progressWindow, info);
                                if (result.ApplyToAll
                                    && SelectedItemsExtractService.ToConflictActionCode(result.Action) is { } policyCode)
                                {
                                    progressWindow.SyncConflictPolicyFromDialog(policyCode);
                                }

                                return result;
                            },
                            livePolicy: () => progressWindow.ConflictPolicy,
                            stripRoot: stripRoot,
                            addRoot: addRoot);

                        // 路径 B（决策 D1）：解析前先亮 🔄 匹配中（密码库逐条尝试可能耗时）；
                        // 解析完成后再落终态——命中 → 🔑●●●●，无密码包 → 熄灭
                        progressWindow.SetBatchPasswordState(i, BatchPasswordState.Matching, null, null, null);
                        if (password != null)
                        {
                            var (pRule, pDesc) = LookupPasswordRuleAndDescription(archivePath, password);
                            progressWindow.SetBatchPasswordState(i, BatchPasswordState.Matched,
                                password, pRule, pDesc);
                        }
                        else
                        {
                            progressWindow.SetBatchPasswordState(i, BatchPasswordState.None, null, null, null);
                        }

                        // 列表模式播种 + 并行度元数据（本方法直连引擎、绕过 ExtractFlow，故在此补齐两处接线，
                        // 否则 ZIP 的列表模式无条目行且「并行」统计卡恒不出现）。
                        // ClearEntries 先清上一包残留行——InitBatchMode 每批只清一次，多包批处理必须逐包清理；
                        // 并行度逐包重算——非 zip/7z 返回 1 → HasParallelDegree=false 自动隐藏并行卡（Rule 6）。
                        // 播种为 fire-and-forget，且必须在解压启动前发起，否则首批条目行会缺失。
                        progressWindow.ClearEntries();
                        ExtractFlow.TrySeedEntryItemsInBackground(
                            progressWindow, archivePath, password, filteredKeys: null, ct);
                        progressWindow.SetParallelDegree(
                            ExtractFlow.ResolveDisplayParallelDegree(archivePath));

                        var progress = progressWindow.CreatePauseAwareProgress(
                            ProgressWindow.CreateBackgroundProgress(progressWindow));

                        // 叶子 4/5：直连引擎的批处理入口 → 密码弹窗兜底
                        // 统计器同样包在旁路：单条目失败不抛错，靠它判「0 文件 = 失败」
                        var tracker = new ExtractOutcomeTracker(progress);
                        ExtractResult? batchResult = null;
                        var (extractOutcome, _) = await PasswordRetryLoop.RunAsync(
                            archivePath, password, engine,
                            owner: progressWindow,
                            setStatus: msg => progressWindow.SetStatus(msg),
                            attempt: async (pwd, token) =>
                            {
                                tracker.Reset();
                                batchResult = await engine.ExtractAsync(
                                    archivePath, targetDir, pwd, tracker, token, conflictOptions);
                            },
                            ct: ct,
                            promptPassword: CliHostPolicy.CreatePasswordPrompt());
                        if (extractOutcome == PasswordRetryOutcome.Cancelled)
                            throw new PasswordRetryCancelledException(archivePath);
                        // 损坏/无效：弹窗循环已判定继续重弹无意义 → 抛错走既有失败收尾，
                        // 禁止落成功路径（否则会记录路径历史且 TryDeleteArchiveAfterExtract 会误删损坏源包）
                        if (extractOutcome == PasswordRetryOutcome.CorruptedOrInvalid)
                            throw new InvalidDataException(LocalizationManager.T("Status_ArchiveCorrupted"));

                        // 「一条都没写出来却有条目失败」= 实质失败（与单文件 CLI 同一判据）
                        tracker.ThrowIfNothingWritten(batchResult?.FailedEntries ?? 0);

                        // 部分条目失败：仍然不记路径历史、不登记删包（残缺结果不能当成功），
                        // 行状态标失败，最后统一以退出码 1 收尾。
                        if (batchResult is { HasFailures: true })
                        {
                            failedCount++;
                            await Dispatcher.UIThread.InvokeAsync(() =>
                                progressWindow.UpdateBatchItemStatus(i, BatchItemStatus.Failed,
                                    LocalizationManager.T("Progress_WriteFailed_Fmt",
                                        batchResult.FailedEntries, targetDir)));
                            continue;
                        }

                        // 成功后把目标目录写入路径历史（多文件直解批处理逐项记录，重复路径由去重置顶）
                        PathHistoryManager.Record(targetDir);

                        // D19: 删包延后到窗口关闭后，此处仅登记成功项
                        succeededArchives.Add(archivePath);

                        await Dispatcher.UIThread.InvokeAsync(() =>
                            progressWindow.UpdateBatchItemStatus(i, BatchItemStatus.Completed));
                    }
                    catch (PasswordRetryCancelledException)
                    {
                        // 密码弹窗取消：该行标 ✗「已取消 - 需要密码」，批处理继续下一个包（决策 D7）
                        // 无人值守下没有人工取消可言 ⇒ 计入失败数，最终退出码 1
                        failedCount++;
                        await Dispatcher.UIThread.InvokeAsync(() =>
                            progressWindow.UpdateBatchItemStatus(i, BatchItemStatus.Failed,
                                LocalizationManager.T("Status_PasswordCancelled")));
                        continue;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        await Dispatcher.UIThread.InvokeAsync(() =>
                            progressWindow.UpdateBatchItemStatus(i, BatchItemStatus.Failed, ex.Message));
                    }
                }

                // 终态屏障：先刷空最后几个包的 Background 上报（失败行/跳过计数/逐条目摘要）
                await progressWindow.FlushPendingReportsAsync();
                progressWindow.FinalizeBatch();
                await Dispatcher.UIThread.InvokeAsync(() =>
                    progressWindow.SetComplete(LocalizationManager.T("Cli_StatusDone")));
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            catch (Exception ex)
            {
                captureException = ex;
                Console.Error.WriteLine($"Extraction failed: {ex.Message}");
            }
            finally
            {
                doneEvent.Set();
            }
        });

        await Task.Run(() => doneEvent.Wait());

        if (cancelled)
        {
            await Dispatcher.UIThread.InvokeAsync(() => progressWindow.Close());
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Cancelled);
            return;
        }

        if (captureException != null)
        {
            // 失败：标记首项为 Failed 并显示错误汇总（与 ExtractSession 的失败收口一致）
            await progressWindow.FlushPendingReportsAsync();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                progressWindow.UpdateBatchItemStatus(0, BatchItemStatus.Failed, captureException!.Message);
                var (wholeErrorText, wholeErrorDetail) = WholeArchiveErrorLocalizer.ToUserText(captureException!);
                progressWindow.SetErrorSummary(wholeErrorText, wholeErrorDetail);
                progressWindow.CompleteWithErrors();
            });
            await progressWindow.AutoCloseOrWaitAsync(() => progressWindow.Close());
            AppShutdown.Request(desktop.Shutdown, CliExitCode.Failure);
            return;
        }

        // 成功：自动关闭（延迟来自设置 AutoCloseDelaySeconds）或等待用户手动关闭；关闭时按开关最终值删包再退出（D19）
        await progressWindow.AutoCloseOrWaitAsync(() =>
        {
            foreach (var p in succeededArchives)
                TryDeleteArchiveAfterExtract(p, progressWindow.DeleteArchiveAfterExtractValue);
            // 有一个包失败就整体失败：脚本按单一退出码判断，不能把「N-1 成功 + 1 失败」报成 0
            AppShutdown.Request(desktop.Shutdown,
                failedCount > 0 ? CliExitCode.Failure : CliExitCode.Success);
        });
    }

}
