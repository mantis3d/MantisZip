using Avalonia.Controls;
using Avalonia.Threading;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Engines;
using MantisZip.Core.Models;
using MantisZip.Core.Services;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// 选中条目解压的执行结果。
/// </summary>
public enum SelectedItemsExtractStatus
{
    Success,
    Failed,
    Cancelled
}

/// <summary>
/// 选中条目解压的结果载荷。
/// </summary>
public sealed record SelectedItemsExtractResult(
    SelectedItemsExtractStatus Status,
    string? ErrorMessage,
    bool OpenFolderAfterExtract = false,
    bool DeleteArchiveAfterExtract = false);

/// <summary>
/// 解压流程公共逻辑（主窗口与 CLI 右键菜单共用，消除两套实现漂移）。
///
/// 主窗口（MainWindowViewModel.ExtractArchive）与 CLI（--extract 弹窗批处理）在
/// 「拿到目标路径/冲突策略/过滤条件后如何执行解压」上曾经各写一份：CLI 侧曾出现
/// 漏接冲突策略、路径计算不一致等与主窗口行为漂移的问题。本方法作为统一执行入口：
/// - 冲突策略映射 + Ask 弹窗回调（可选）→ ArchiveOptions，复用 SelectedItemsExtractService
/// - 有过滤条件时仅解压匹配条目（ExtractEntriesAsync），否则全量（ExtractService）
/// 密码解析、进度呈现、退出策略由调用方负责（主窗口会话密码/内嵌进度，CLI 独立进度窗口）。
/// </summary>
public static class ExtractFlow
{
    /// <summary>
    /// 选中条目解压统一执行入口（拖拽解压与右键「解压选中项到」在拿到目标路径后共用的同一流程）。
    ///
    /// 两个入口的唯一差异是目标路径获取方式（拖拽 = DropTargetDetector + 选择器回退，
    /// 右键 = CustomFilePickerDialog 预览选择器）；拿到目标路径后必须完全走同一段代码，
    /// 防止进度窗口行为（批处理列表内容、状态驱动、失败弹窗）再次漂移。
    ///
    /// 本方法统一：
    /// - 创建进度窗口，批处理列表 = 压缩包一行（对齐右键路径语义；预留未来扩展为
    ///   「压缩包列表 + 包内文件列表」两个列表）
    /// - 状态驱动：SetCurrentBatchItem(0) + 成功 Completed / 失败 Failed（修复拖拽路径
    ///   从不驱动状态导致列表项全部停留在 ⏳ Pending 的问题）
    /// - 冲突策略映射 + Ask 弹窗回调（可选）、取消处理
    /// - 失败统一弹窗（拖拽与右键选中解压均无确认环节，必须弹窗提示）
    /// - 成功时 SetComplete + AutoCloseOrWaitAsync（尊重 KeepOpenOnComplete 图钉）
    ///
    /// 调用方负责：设置状态栏消息（拖拽/右键文案不同）与 OpenFolderAfterExtract 打开目标目录。
    /// </summary>
    /// <param name="archivePath">压缩包路径（同时作为批处理列表的唯一行）。</param>
    /// <param name="password">密码（可为 null）。</param>
    /// <param name="entries">待解压条目（已由 DragDropItemExpander / 右键选择展开为文件集）。</param>
    /// <param name="destinationPath">目标目录。</param>
    /// <param name="currentFolder">当前浏览层（用于裁剪路径前缀，与预览一致）。</param>
    /// <param name="preserveFullPath">是否保留完整路径。</param>
    /// <param name="conflictAction">冲突策略字符串（AppSettings.FileConflictAction 值）。</param>
    /// <param name="conflictDialog">Ask 冲突弹窗回调（null 时 Ask 降级为引擎默认处理）。</param>
    /// <param name="progressTitle">进度窗口标题（拖拽 = Status_DragExtractingTo，右键 = Status_Extracting）。</param>
    /// <param name="allowDeleteArchive">是否显示「解压后移入回收站」开关（拖拽解压传 false 隐藏，spec §11.2 D18）。</param>
    /// <param name="nameEncoding">文件名代码页（null = 自动检测）。</param>
    /// <param name="rootMode">
    /// 包内根目录四态（拖拽覆盖层投放格传入；null/默认 = 原样）。
    /// 非原样时由 <see cref="ExtractRootPlan"/> 解析出要剥/要加的根段。
    /// </param>
    /// <param name="overrideStripRoot">
    /// 显式要剥的根段（拖拽「去根」格 = 选中目录在包内的完整路径）；非空时优先于 <paramref name="rootMode"/>。
    /// </param>
    public static async Task<SelectedItemsExtractResult> RunSelectedItemsExtractionAsync(
        string archivePath,
        string? password,
        IReadOnlyList<ArchiveItem> entries,
        string destinationPath,
        string currentFolder,
        bool preserveFullPath,
        string conflictAction,
        Func<FileConflictInfo, Task<(FileConflictAction Action, bool ApplyToAll)>>? conflictDialog,
        string progressTitle,
        bool allowDeleteArchive = true,
        string? nameEncoding = null,
        RootDirectoryMode rootMode = RootDirectoryMode.Original,
        string? overrideStripRoot = null)
    {
        var pw = new ProgressWindow(progressTitle);
        pw.InitCancellation();
        // spec §11.2: 选中条目解压 → 两开关可见（拖拽流程 allowDeleteArchive=false 隐藏删包开关）；初值镜像设置
        pw.SetExtractPostActions(openFolder: true, deleteArchive: allowDeleteArchive, openFolderSeed: null);
        // 「冲突时:」能力位 + 初值：与下方传给 ExtractEntriesAsync 的实时策略同源，
        // 只有接了实时策略才显示（否则就是点了没反应的死开关）。
        pw.SetConflictPolicyControl(ConflictPolicyFlow.Extract, conflictAction);

        // 实时冲突策略：每次冲突回读窗口下拉（pw 由本方法独占，无需走 Presenter.ActiveWindow）
        Func<FileConflictAction> liveConflictPolicy = () => pw.ConflictPolicy;

        // 勾了「应用到全部」⇒ 把下拉同步成实际生效的动作（单一事实源 = 下拉）
        var liveConflictDialog = conflictDialog is null
            ? null
            : new Func<FileConflictInfo, Task<(FileConflictAction Action, bool ApplyToAll)>>(
                async info =>
                {
                    var result = await conflictDialog(info);
                    if (result.ApplyToAll
                        && SelectedItemsExtractService.ToConflictActionCode(result.Action) is { } code)
                    {
                        pw.SyncConflictPolicyFromDialog(code);
                    }

                    return result;
                });

        var status = SelectedItemsExtractStatus.Success;
        string? errorMessage = null;
        try
        {
            pw.Show();
            // 批处理列表 = 压缩包一行（对齐右键路径语义，非展开文件列表；
            // 未来扩展为「压缩包列表 + 包内文件列表」两个列表时在此调整数据源）
            pw.InitBatchMode(new[] { archivePath });
            pw.SetCurrentBatchItem(0);
            // T6: 并行度接线（与 SelectedItemsExtractService.ExtractEntriesAsync 内读取的同一设置；
            // 引擎不支持并行或设置为串行 → 传 1，HasParallelDegree=false 自动隐藏并行统计，Rule 6）
            pw.SetParallelDegree(ResolveDisplayParallelDegree(archivePath));
            // T9/D7: 列表模式播种——调用方已持有确切的待解压条目集，直接播种
            // （无需 ListEntriesAsync：既不给 TAR/GZ 加全流扫描，也不会把未选中条目
            // 播成永远等不到上报的 Pending 行）。数据在内存中，同步建列表即可，
            // SeedEntries 内部负责封送到 UI 线程，不阻塞后续解压。
            TrySeedSelectedEntries(pw, archivePath, entries);

            var progress = pw.CreatePauseAwareProgress(
                ProgressViewModel.CreateBackgroundProgress(pw, p => pw.SetProgress(p)));

            var (stripRoot, addRoot) = ExtractRootPlan.Resolve(rootMode, entries, archivePath, overrideStripRoot);
            await new SelectedItemsExtractService().ExtractEntriesAsync(
                archivePath, password, entries, destinationPath,
                conflictAction, currentFolder, preserveFullPath,
                liveConflictDialog, progress, pw.CancellationToken, nameEncoding, liveConflictPolicy,
                stripRoot, addRoot);

            // 终态屏障：先刷空已排队的 Background 逐条目/统计上报，再同步写终态
            await pw.FlushPendingReportsAsync();

            // 成功：标记批处理行完成 + 尊重 KeepOpenOnComplete 图钉（对齐 RunWithProgress 语义）
            pw.UpdateBatchItemStatus(0, BatchItemStatus.Completed);
            pw.SetComplete(LocalizationManager.T("Cli_StatusDone"));
            // 成功后把目标目录写入路径历史（拖拽解压 / 右键解压选中项共用本入口；取消/失败不记录）
            PathHistoryManager.Record(destinationPath);
            await pw.AutoCloseOrWaitAsync(() => pw.Close());
        }
        catch (OperationCanceledException)
        {
            status = SelectedItemsExtractStatus.Cancelled;
        }
        catch (PasswordRetryCancelledException)
        {
            // 用户在密码弹窗点取消：行标记「已取消 - 需要密码」（区别于普通失败）
            await pw.FlushPendingReportsAsync();
            var msg = LocalizationManager.T("Status_PasswordCancelled");
            pw.UpdateBatchItemStatus(0, BatchItemStatus.Failed, msg);
            status = SelectedItemsExtractStatus.Failed;
            errorMessage = msg;
        }
        catch (Exception ex)
        {
            // 失败：写错误汇总（自动压钉 📌）+ 日志（Task 6 统一关窗职责）
            await pw.FlushPendingReportsAsync();
            var (wholeErrorText, wholeErrorDetail) = WholeArchiveErrorLocalizer.ToUserText(ex);
            pw.SetErrorSummary(wholeErrorText, wholeErrorDetail);
            App.DebugLog($"[ExtractFlow] extraction failed: {ex}");
            pw.UpdateBatchItemStatus(0, BatchItemStatus.Failed, ex.Message);
            status = SelectedItemsExtractStatus.Failed;
            errorMessage = ex.Message;
        }

        // 关窗职责按状态分支（Task 6）：成功已在 try 内 AutoCloseOrWaitAsync；
        // 失败 → 先弹窗（D12）再 AutoCloseOrWaitAsync（SetErrorSummary 已自动压钉）；
        // 取消 → 立即关闭（D13）。
        if (status == SelectedItemsExtractStatus.Failed)
        {
            // 失败统一弹窗：拖拽与右键选中解压均无确认环节，用户容易忽略状态栏小字
            // （spec §9.3 时序：错误汇总压钉 → 弹窗 → 等待手动关闭）
            try
            {
                await AppMessageBox.Show(
                    LocalizationManager.T("Main_Status_ExtractFailed", errorMessage),
                    LocalizationManager.T("App_ErrorTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception dlgEx)
            {
                App.DebugLog($"[ExtractFlow] Failed to show error dialog: {dlgEx.Message}");
            }
            await pw.AutoCloseOrWaitAsync(() => pw.Close());
        }
        else if (status == SelectedItemsExtractStatus.Cancelled)
        {
            pw.Close();   // D13：取消不是错误，立即关闭
        }

        return new SelectedItemsExtractResult(status, errorMessage, pw.OpenFolderAfterExtractValue, pw.DeleteArchiveAfterExtractValue);
    }
    /// <summary>
    /// 执行一次解压（单压缩包）。目标目录、冲突策略、过滤条件、密码均已解析完毕。
    /// </summary>
    /// <param name="archivePath">压缩包路径。</param>
    /// <param name="dest">目标目录。</param>
    /// <param name="conflictAction">冲突策略字符串（AppSettings.FileConflictAction 值）。</param>
    /// <param name="filteredKeys">过滤后需实际解压的条目 key 列表；null = 全量解压（未开过滤）。
    /// 注意：非 null 即走 ExtractEntriesAsync，空列表 = 有意零匹配（什么都不解压），
    /// 绝不回退全量 —— 这是「预览 = 实际」的边界保证（Bug 1 修复）。</param>
    /// <param name="password">密码（可为 null）。</param>
    /// <param name="conflictDialog">Ask 冲突弹窗回调（null 时 Ask 降级为引擎默认处理）。</param>
    /// <param name="progress">进度回调。</param>
    /// <param name="ct">取消令牌。</param>
    /// <param name="parallelOverride">解压对话框的本次并行设置快照（读设置初值、不回写）；null（CLI 等无对话框路径）时读 AppSettings。</param>
    /// <param name="nameEncoding">文件名代码页（null = 自动检测）。</param>
    /// <param name="liveConflictPolicy">
    /// 实时冲突策略源（进度窗口「冲突时:」下拉）；null = 用 <paramref name="conflictAction"/> 静态策略。
    /// 传入后「暂停 → 改下拉 → 继续」立即生效。
    /// </param>
    /// <param name="rootMode">
    /// 解压端「包内根目录」四态（见 <see cref="RootDirectoryMode"/>）；默认
    /// <see cref="RootDirectoryMode.Original"/> = 与引入本功能前逐字节一致。
    /// 非原样时由 <see cref="ExtractRootPlan"/> 解析出要剥/要加的根段。
    /// </param>
    /// <param name="knownEntries">
    /// 确认事务冻结下来的整包条目（<see cref="ExtractSettings.KnownEntries"/>）。非空时根策略判定
    /// 与列表播种都用它，本方法因此<b>一次都不列包</b>；null 时按引入本字段前的方式自行列。
    /// </param>
    /// <exception cref="NotSupportedException">不支持的压缩格式。</exception>
    public static async Task ExtractAsync(
        string archivePath,
        string dest,
        string conflictAction,
        List<string>? filteredKeys,
        string? password,
        Func<FileConflictInfo, Task<(FileConflictAction Action, bool ApplyToAll)>>? conflictDialog,
        IProgress<ArchiveProgress> progress,
        CancellationToken ct,
        ParallelExtractSettings? parallelOverride = null,
        string? nameEncoding = null,
        Func<FileConflictAction>? liveConflictPolicy = null,
        RootDirectoryMode rootMode = RootDirectoryMode.Original,
        IReadOnlyList<ArchiveItem>? knownEntries = null)
    {
        // 「包内根目录」四态 → 确定指令：智能去根要包确有唯一根、智能加根要包没有唯一根，
        // 判定靠条目完成（原样模式下不列，零额外开销）。有确认时冻结的条目就直接用，
        // 不再列包 —— 既省掉 TAR/GZ 的一次全流扫描，也保证判定输入与预览完全同源。
        var (stripRoot, addRoot) = await ExtractRootPlan.ResolveAsync(
            ArchiveEngineFactory.GetEngineByExtension(archivePath),
            archivePath, password, ct, nameEncoding, rootMode, knownEntries);

        var options = SelectedItemsExtractService.CreateExtractOptions(
            conflictAction, conflictDialog, nameEncoding, liveConflictPolicy, stripRoot, addRoot);

        // 智能并行解压：经 ParallelDegreeResolver 5 步决策链解析线程数。
        // parallelOverride = 对话框本次快照（初值读设置、不回写）；null → 读 AppSettings（CLI 等无对话框路径）。
        var settings = AppSettings.Load();
        var parallelSettings = parallelOverride ?? new ParallelExtractSettings
        {
            EnableParallel = settings?.EnableParallelExtract ?? true,
            SmartParallel = settings?.SmartParallelDegree ?? true,
            SmartSsdDegree = settings?.SmartSsdDegree ?? 12,
            SmartHddDegree = settings?.SmartHddDegree ?? 8,
            LargeArchivePreTest = settings?.LargeArchivePreTest ?? true,
            ManualDegree = settings?.ParallelExtractDegree ?? 0
        };

        var resolvedDegree = await ParallelDegreeResolver.ResolveAsync(
            callerDegree: null,
            settings: parallelSettings,
            archivePath: archivePath,
            destinationPath: dest,
            password: password,
            engineSupportsParallel:
                ArchiveEngineFactory.GetEngineByExtension(archivePath)?.SupportsParallelExtract ?? false,
            // 预测试阶段 resolver 上报的状态占位 key 在此替换为本地化文案
            progress: progress is null ? null : new PreTestStatusLocalizingProgress(progress),
            ct: ct);

        if (options != null)
            options.ParallelExtractDegree = resolvedDegree;

        // T6: 同一代码路径上已持有 ProgressWindow（MainWindow RunWithProgress 闭包 / CLI 批处理
        // 先 Show() 再进入本方法，OnOpened 已置位 CurrentVisible），把实际并行度写给进度窗口统计。
        // 串行路径（引擎不支持并行或 degree ≤ 1）传 1 → HasParallelDegree=false 自动隐藏（Rule 6）。
        ProgressWindow.CurrentVisible?.SetParallelDegree(ResolveDisplayParallelDegree(archivePath, resolvedDegree));
        // T9/D7: 列表模式播种（后台列目录 → SeedEntries；不 await，解压不等播种）。
        // TAR/GZ 与非 zip/7z 在 CanSeedEntries 内拦下 → 零 ListEntriesAsync 调用；
        // >5000 条跳过播种转渐进模式。播种结果由 UpdateEntryStatus 的 upsert 兜底。
        // 有确认时冻结的条目就直接用它播种：与解压同一份数据，连这一次列包也省掉。
        TrySeedEntryItemsInBackground(
            ProgressWindow.CurrentVisible, archivePath, password, filteredKeys, ct, knownEntries);

        // 有过滤条件：仅解压匹配条目（统一入口；无 pathOverrides = 保留完整路径）。
        // 注意用 `!= null` 而非 `is { Count: > 0 }`：过滤激活但零匹配（空列表）也必须走
        // ExtractEntriesAsync —— 空列表 = 什么都不解压，若误走 else 全量解压会泄露全部文件。
        if (filteredKeys != null)
        {
            var engine = ArchiveEngineFactory.GetEngineByExtension(archivePath);
            if (engine == null)
                throw new NotSupportedException(LocalizationManager.T("Error_UnsupportedArchiveFormat"));

            // 叶子 2/5：过滤分支直连引擎，绕过 ExtractService，故在此单独接密码弹窗兜底。
            // 非过滤分支经 ExtractService（叶子 1）已覆盖，此处不重复包装。
            // 同样要旁路统计逐条目结果：条目全失败时引擎不抛异常，只上报 Failed 状态，
            // 不检查就会出现「进度窗口显示完成、目标目录空无一物」的静默失败。
            var filteredTracker = new ExtractOutcomeTracker(progress);
            var (outcome, _) = await PasswordRetryLoop.RunAsync(
                archivePath, password, engine,
                owner: null,
                setStatus: _ => { },
                attempt: async (pwd, token) =>
                {
                    // 每轮重试先清零：上一轮的完成/失败计数不能带进本轮判定
                    filteredTracker.Reset();
                    await engine.ExtractEntriesAsync(
                        archivePath, filteredKeys, dest, pwd, filteredTracker, token, options);
                },
                ct: ct);

            if (outcome == PasswordRetryOutcome.Cancelled)
                throw new PasswordRetryCancelledException(archivePath);
            // 损坏/无效：弹窗循环已判定继续重弹无意义 → 抛错走既有失败收尾，
            // 禁止落成功路径（否则下方 PathHistoryManager.Record 会记录损坏包的目录）
            if (outcome == PasswordRetryOutcome.CorruptedOrInvalid)
                throw new InvalidDataException(LocalizationManager.T("Status_ArchiveCorrupted"));

            // 与 ExtractService 同一判据：选中条目全部失败 = 什么都没解出来，必须报错。
            filteredTracker.ThrowIfNothingWritten();
        }
        else
        {
            await new ExtractService().ExtractAsync(
                archivePath, dest, password, progress, ct, options);
        }

        // 成功后把目标目录写入路径历史（主窗口对话框解压 / CLI 弹窗批处理共用本入口；
        // 取消/异常向上抛出时不会执行到此处）
        PathHistoryManager.Record(dest);
    }

    /// <summary>
    /// 弹 ConflictDialog 处理单个文件冲突（Ask 策略），主窗口与 CLI 共用。
    /// resolver 由 Core 在后台线程调用，本方法内部通过 Dispatcher 封送回 UI 线程弹窗。
    /// 循环重入：用户点击"暂停"时收起冲突对话框并进入进度窗口暂停态，
    /// 恢复后重新弹窗处理同一个冲突（对齐 WPF App.xaml.cs ConflictResolver 的实现）。
    /// 用户选择"取消整个操作"时抛 <see cref="OperationCanceledException"/> 终止解压
    /// （与拖拽/主窗口原有语义一致）。Rename 时把用户自定义名写回 <paramref name="info"/>。
    /// </summary>
    public static async Task<(FileConflictAction Action, bool ApplyToAll)>
        ShowConflictDialogAsync(Window owner, FileConflictInfo info, string titleKey = "Conflict_Title")
    {
        // 循环重入：暂停后恢复时重新弹窗（对齐 WPF App.xaml.cs ConflictResolver）
        while (true)
        {
            // 冲突弹窗是模态等待：期间已用时间冻结。
            // try/finally 保证任何出口（正常返回 / 取消抛异常 / 恢复后 continue）都结算冻结计数，
            // 否则 _modalFreezeCount 泄漏会让已用时间永久停走。
            var freezePw = ProgressWindow.CurrentVisible;
            freezePw?.BeginModalFreeze();
            // 确认即载荷：对话框关闭时一次性交出完整决策（按钮 + 自定义名 + 应用到全部 + 暂停/取消整轮），
            // 这里只做「载荷 → 结果」映射，不再逐字段回读窗口属性（漏读一项就静默失效）。
            // 诊断（conflict.log，RELEASE 也写）：弹窗开始/返回，用于区分「卡在弹窗」与「卡在闸门」
            CoreLog.ConflictTrace("dialog-open owner={0} pwVisible={1} file='{2}'",
                owner.GetType().Name, freezePw != null, info.FilePath);

            var outcome = await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var dlg = new ConflictDialog(info, titleKey);
                // 优先使用当前可见的进度窗口作为 owner（主窗口解压时居中于进度窗口），
                // 回退到传入的 owner（CLI 场景显式传入 ProgressWindow）
                var dialogOwner = ProgressWindow.CurrentVisible ?? owner;
                await dlg.ShowDialog(dialogOwner);
                return await dlg.Completion;
            });

            CoreLog.ConflictTrace("dialog-returned action={0} paused={1} cancelled={2} applyAll={3} file='{4}'",
                outcome.Action, outcome.IsPaused, outcome.IsCancelled, outcome.ApplyToAll, info.FilePath);

            // 取消整个操作
            if (outcome.IsCancelled)
            {
                freezePw?.EndModalFreeze();
                throw new OperationCanceledException("用户取消整个解压操作");
            }

            if (outcome.IsPaused)
            {
                // 从 owner（CLI 直接传 ProgressWindow）或当前打开的进度窗口中找到目标：
                // 在 UI 线程进入暂停态，再异步等待暂停事件（不阻塞 UI 线程，用户可在进度窗口点击"继续"恢复）
                var pw = freezePw ?? owner as ProgressWindow ?? ProgressWindow.CurrentVisible;
                if (pw == null)
                {
                    // 无进度窗口可暂停：绝不能 continue —— 否则会无延迟地无限重弹同一对话框，
                    // 表现为「框关不掉 / 一直在闪 / 像卡死」。按覆盖继续并留证据。
                    CoreLog.ConflictTrace("pause-without-progress-window -> fallback overwrite file='{0}'",
                        info.FilePath);
                    freezePw?.EndModalFreeze();
                    return (FileConflictAction.Overwrite, false);
                }

                await Dispatcher.UIThread.InvokeAsync(() => pw.PauseFromConflict());
                // IsPaused 已为 true → 此刻解除模态冻结由暂停态无缝接续（冻结不断档）
                freezePw?.EndModalFreeze();
                CoreLog.ConflictTrace("pause-wait-begin file='{0}'", info.FilePath);
                await ProgressPauseGate.WaitForResumeAsync(pw);
                CoreLog.ConflictTrace("pause-wait-exit file='{0}'", info.FilePath);
                continue; // 恢复后重新弹窗
            }

            // Rename 时把用户自定义名写回 info（解压侧契约：调用方据此计算落地文件名）
            if (outcome.Action == FileConflictAction.Rename && !string.IsNullOrEmpty(outcome.CustomName))
                info.CustomName = outcome.CustomName;

            freezePw?.EndModalFreeze();
            return (outcome.Action, outcome.ApplyToAll);
        }
    }

    /// <summary>
    /// 计算用于进度窗口统计显示的并行度（T6）：
    /// 引擎不支持并行（7z/TAR/GZ 等 SupportsParallelExtract=false）→ 1（串行，隐藏并行统计）；
    /// 传入 <paramref name="resolvedDegree"/>（resolver 解析结果）时直接采用（>0 恒成立）；
    /// 未传（CLI 直解等无 resolver 路径）时回落 AppSettings.ParallelExtractDegree，
    /// 设置值 0/负数 = 引擎自动 → <c>Environment.ProcessorCount</c>（与 ZipEngine 的 0 值语义一致）。
    /// </summary>
    /// <param name="archivePath">压缩包路径（按扩展名分发引擎）。</param>
    /// <param name="resolvedDegree">resolver 已解析的线程数；null 表示沿用 AppSettings（CLI 等无对话框路径）。</param>
    /// <remarks>
    /// CLI 批处理直解路径（<c>App.RunCliDirectExtractBatchAsync</c>）绕过 <see cref="ExtractAsync"/>，
    /// 需自行调用本方法把并行度写给进度窗口，故为 internal 而非 private。
    /// </remarks>
    internal static int ResolveDisplayParallelDegree(string archivePath, int? resolvedDegree = null)
    {
        if (ArchiveEngineFactory.GetEngineByExtension(archivePath)?.SupportsParallelExtract != true)
            return 1;
        if (resolvedDegree is int d && d > 0)
            return d;
        int degree = AppSettings.Load()?.ParallelExtractDegree ?? 0;
        return degree > 0 ? degree : Environment.ProcessorCount;
    }

    // ════════════════════════════════════════════
    //  T9/D7: 列表模式条目行播种
    // ════════════════════════════════════════════

    /// <summary>列表模式播种阈值（D7）：条目数超过该值不播种，转渐进模式（避免 10 万行内存 + UI 长停顿）。</summary>
    private const int MaxSeedEntryCount = 5000;

    /// <summary>
    /// 播种资格判定（D7）：<b>TAR/GZ 一律不播</b>（其 <c>ListEntriesAsync</c> 是全流扫描，
    /// 成本≈解压一次，仅为填充预览列表不值得）；其余仅 zip/7z。
    /// 引擎类型兜一道的原因：魔数兜底路径下 <see cref="ArchiveEngineFactory.GetFormatByExtension"/>
    /// 会把未知扩展名判成 Zip，仅按格式判断可能把 TAR/GZ 误放进来。
    /// 格式取**有效格式**（<see cref="ArchiveEngineFactory.ResolveReaderFormat"/>）而不是扩展名直判，
    /// 否则 <c>pack.tar.001</c> 会落到 `.001` 的占位默认值 Zip，把「TAR 不播种」的约定绕过去（2026-11-05）。
    /// </summary>
    private static bool CanSeedEntries(string archivePath, IArchiveEngine? engine)
    {
        if (engine == null || engine is TarGzEngine)
            return false;
        if (engine.SupportsParallelExtract)
            return true;
        var format = ArchiveEngineFactory.ResolveReaderFormat(archivePath);
        return format is ArchiveFormat.Zip or ArchiveFormat.SevenZip;
    }

    /// <summary>
    /// 选中条目解压的列表模式播种：直接用调用方已持有的条目集（等价于压缩路径「用已知
    /// 源列表播种」的思路），因此不需要 <c>ListEntriesAsync</c>，也不受 TAR/GZ 扫描成本影响
    /// （<see cref="CanSeedEntries"/> 仍按格式把 TAR/GZ 拦下，保持「TAR/GZ 不播种」的统一语义）。
    /// 条目数在内存中已知，超阈值直接放弃，无需先列目录再判数。
    /// </summary>
    private static void TrySeedSelectedEntries(
        ProgressWindow pw, string archivePath, IReadOnlyList<ArchiveItem> entries)
    {
        if (entries.Count == 0 || entries.Count > MaxSeedEntryCount)
            return;
        if (!CanSeedEntries(archivePath, ArchiveEngineFactory.GetEngineByExtension(archivePath)))
            return;

        var seeds = BuildSeedRows(entries, null);
        if (seeds.Count > 0)
            pw.SeedEntries(seeds);
    }

    /// <summary>
    /// 全量/过滤解压的列表模式播种（后台）：zip/7z 在后台线程 <c>ListEntriesAsync</c> 列目录后播种。
    /// 本方法立即返回、不 await —— 解压绝不等待播种；列目录失败/取消/超阈值一律放弃播种，
    /// 由 <see cref="ProgressViewModel.UpdateEntryStatus"/> 的 upsert 兜底（渐进模式）。
    /// </summary>
    /// <remarks>
    /// CLI 批处理直解路径绕过 <see cref="ExtractAsync"/>，需自行调用本方法，故为 internal 而非 private。
    /// </remarks>
    /// <param name="knownEntries">
    /// 调用方已持有的整包条目（确认事务冻结的那一份）。非空时直接用它播种、不再列包；
    /// null 时按原方式后台列目录。
    /// </param>
    internal static void TrySeedEntryItemsInBackground(
        ProgressWindow? pw, string archivePath, string? password,
        List<string>? filteredKeys, CancellationToken ct,
        IReadOnlyList<ArchiveItem>? knownEntries = null)
    {
        if (pw == null)
            return;

        var engine = ArchiveEngineFactory.GetEngineByExtension(archivePath);
        if (engine == null)
            return;
        if (!CanSeedEntries(archivePath, engine))
            return; // TAR/GZ / 非 zip/7z：不产生任何 ListEntriesAsync 调用

        if (knownEntries is { Count: > 0 })
        {
            // 已持有条目：同 AllowSeed 阈值与过滤语义，纯内存建行，零 IO。
            if (knownEntries.Count > MaxSeedEntryCount)
                return;
            if (filteredKeys is { Count: 0 })
                return;

            var rows = BuildSeedRows(knownEntries, filteredKeys);
            if (rows.Count > 0)
                pw.SeedEntries(rows);
            return;
        }

        _ = SeedEntryItemsAsync(pw, engine, archivePath, password, filteredKeys, ct);
    }

    /// <summary>后台列目录 + 播种（所有异常与取消都在此吞掉，只影响预览列表，不影响解压）。</summary>
    private static async Task SeedEntryItemsAsync(
        ProgressWindow pw, IArchiveEngine engine, string archivePath,
        string? password, List<string>? filteredKeys, CancellationToken ct)
    {
        try
        {
            var items = await engine.ListEntriesAsync(archivePath, password, ct).ConfigureAwait(false);

            // 阈值按原始条目数判定：先学会总数再决定是否播种（>5000 → 一条行都不建）
            if (items.Count == 0 || items.Count > MaxSeedEntryCount)
                return;

            // 过滤激活但零匹配（空列表）= 什么都不解压 → 自然也不播种
            if (filteredKeys is { Count: 0 })
                return;

            var seeds = BuildSeedRows(items, filteredKeys);
            if (seeds.Count > 0)
                pw.SeedEntries(seeds);
        }
        catch (Exception ex)
        {
            // 播种只影响列表预览；失败/取消不得影响解压本身（渐进模式兜底）
            App.DebugLog($"[ExtractFlow] Entry seeding skipped: {ex.Message}");
        }
    }

    /// <summary>
    /// 把条目列表转成播种元组：<c>Key</c> 用 <see cref="ArchiveItem.Name"/>（三引擎均存归一化条目键，
    /// 与引擎上报的 <c>ArchiveProgress.EntryKey</c> 同源）；目录条目被跳过——引擎建目录后不上报终态，
    /// 播出来会是永远等不到上报的 Pending 行。过滤键非 null 时只保留将被实际解压的条目。
    /// </summary>
    private static List<(string Key, string Name, long Size)> BuildSeedRows(
        IReadOnlyList<ArchiveItem> items, List<string>? filteredKeys)
    {
        HashSet<string>? filter = filteredKeys == null
            ? null
            : new HashSet<string>(filteredKeys, StringComparer.Ordinal);

        var seeds = new List<(string Key, string Name, long Size)>(items.Count);
        foreach (var item in items)
        {
            if (item.IsDirectory)
                continue;
            if (filter != null && !filter.Contains(item.Name))
                continue;
            seeds.Add((item.Name, Path.GetFileName(item.Name), item.Size));
        }
        return seeds;
    }
}

/// <summary>
/// 进度包装：把 <see cref="ParallelDegreeResolver"/> 预测试阶段上报的状态占位 key
/// （<c>STATUS_TESTING_PARALLEL_DEGREE</c>）替换为本地化文案后再同步转发给真实消费者。
/// 仅包裹传给 resolver 的实例，实际解压仍用原始 progress（同步转发，不引入
/// SynchronizationContext 调度，避免改变进度上报线程语义）。
/// </summary>
internal sealed class PreTestStatusLocalizingProgress : IProgress<ArchiveProgress>
{
    private readonly IProgress<ArchiveProgress> _inner;

    public PreTestStatusLocalizingProgress(IProgress<ArchiveProgress> inner) => _inner = inner;

    public void Report(ArchiveProgress value)
    {
        if (value.CurrentFile == "STATUS_TESTING_PARALLEL_DEGREE")
            value.CurrentFile = LocalizationManager.T("Status_TestingParallelDegree");
        _inner.Report(value);
    }
}
