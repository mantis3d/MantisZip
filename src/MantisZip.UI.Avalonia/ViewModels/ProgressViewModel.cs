using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Controls;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;

namespace MantisZip.UI.Avalonia.ViewModels;

/// <summary>
/// 进度窗口状态类别：驱动状态行左侧「状态图标」——图标始终存在且始终对应当前状态。
/// </summary>
public enum ProgressStatusKind
{
    /// <summary>准备中（枚举/分组/启动各组的静默期）。</summary>
    Preparing,
    /// <summary>进行中（引擎已开始上报）。</summary>
    Running,
    /// <summary>已暂停。</summary>
    Paused,
    /// <summary>已完成（成功）。</summary>
    Completed,
    /// <summary>失败（整包异常或逐条目失败）。</summary>
    Failed,
    /// <summary>已取消（用户主动取消，非错误）。</summary>
    Cancelled,
}

/// <summary>
/// ViewModel for the progress window — shared between compress and extract operations.
/// Uses CommunityToolkit.Mvvm for observable properties and relay commands.
/// </summary>
public partial class ProgressViewModel : ObservableObject
{
    private CancellationTokenSource? _cts;
    private readonly ManualResetEventSlim _pauseEvent = new(initialState: true);
    private ObservableCollection<BatchItem>? _batchItems;
    private bool _isBatchMode;
    private int _currentBatchIndex = -1;
    private DateTime _lastProgressUpdate = DateTime.MinValue;
    private static readonly TimeSpan ProgressThrottle = TimeSpan.FromMilliseconds(100);

    // ── T6: 显示模式 / 速度 / 时间 / 冲突统计 / 并行批次 ──

    /// <summary>速度/ETA 追踪器（EMA 平滑；档案切换时 OnArchiveSwitch 归零重起）。</summary>
    private readonly ProgressSpeedTracker _speedTracker = new();

    /// <summary>本次操作开始时间（UTC；ctor/InitBatchMode 重置，SetProgress 首报兜底）。</summary>
    private DateTime _opStartUtc;

    /// <summary>当前冻结段的起点（null = 未冻结）。暂停/模态弹窗期间不计入已用时间。</summary>
    private DateTime? _clockFrozenSinceUtc;

    /// <summary>已结算的历史冻结总时长。</summary>
    private TimeSpan _clockFrozenTotal;

    /// <summary>模态弹窗冻结计数（冲突/密码弹窗，防嵌套）。</summary>
    private int _modalFreezeCount;

    /// <summary>已处理文件数（引擎上报；兼容重载 TotalFiles=0 时不清零）。</summary>
    private long _statsProcessed;

    /// <summary>本次操作总文件数（引擎上报；0 = 未上报，统计卡计数回退纯计数）。</summary>
    private long _statsTotalFiles;

    private long _statsSkipped;
    private long _statsFailed;
    private long _statsOverwritten;

    // 包级产物去向（压缩流程专有）：与上面三个**条目级**计数并行存在、语义不同。
    // 一个包被跳过 ≠ 包内某个文件被跳过，两者会同时出现在同一帧报告里。
    private long _statsSkippedArchives;
    private long _statsFailedArchives;
    private long _statsOverwrittenArchives;
    private long _statsAddedArchives;
    private long _statsRenamedArchives;

    /// <summary>列表档「已完成」过滤卡的条数（仅条目行进入 Completed 终态时累加）。
    /// 与引擎上报的 <see cref="_statsProcessed"/> 不同源：后者含跳过与出错，不能当「完成」用（计划 §2.9）。</summary>
    private long _statsCompleted;

    /// <summary>是否出现过冲突统计（压缩路径恒不上报 → 统计项按 Rule 6 隐藏）。</summary>
    private bool _hasConflictStats;

    // ── 语言切换重渲缓存（OnCultureChanged 用最近一次值重新格式化动态文案）──
    /// <summary>最近一次有效速度采样（B/s；0 = 尚无）。</summary>
    private double _lastSpeedBytesPerSec;
    /// <summary>最近一次 ETA（秒；null = 未知）。</summary>
    private double? _lastEtaSeconds;
    /// <summary>最近一次文件计数文案的分子/分母与批次标志。</summary>
    private int _lastFileCountCurrent;
    private int _lastFileCountTotal;
    private bool _lastFileCountIsBatch;

    /// <summary>当前文件所在目录（SplitFilePath 分离结果，路径行绑定）。</summary>
    private string _dirName = string.Empty;

    /// <summary>ZIP 并行解压批次行（BatchIndex 驱动 upsert；非并行恒为空 → 容器隐藏）。</summary>
    private readonly ObservableCollection<ParallelBatchProgressItem> _parallelBatchItems = new();

    /// <summary>顶部内容模式（默认 Detailed；详见 <see cref="ContentMode"/>。窗口构造时按 AppSettings 持久化值覆盖）。</summary>
    private ProgressContentMode _contentMode = ProgressContentMode.Detailed;

    /// <summary>信息量分级（默认 Full；详见 <see cref="InfoDensity"/>）。</summary>
    private ProgressInfoDensity _infoDensity = ProgressInfoDensity.Full;

    /// <summary>逐条目行集合（列表模式数据源；播种/引擎终态事件驱动）。</summary>
    private readonly ObservableCollection<EntryProgressItem> _entryItems = new();

    /// <summary>
    /// EntryKey → 条目行索引（<see cref="UpdateEntryStatus"/> O(1) upsert）。
    /// 必须与 <see cref="_entryItems"/> 同步维护（Seed/Clear 入口统一维护）。
    /// 100k 条目场景：每条目恰好一条终态事件 → 线性扫描总计 O(n²)≈10^10 次字符串比较，
    /// 字典将单次更新降为 O(1)、总体 O(n)，故选字典而非线性扫描。
    /// </summary>
    private readonly Dictionary<string, EntryProgressItem> _entryIndex = new(StringComparer.Ordinal);

    /// <summary>并行解压线程度（引擎实际生效值；null = 未接线/批次已重置）。</summary>
    private int? _parallelDegree;

    /// <summary>
    /// Localized strings bound by the ProgressWindow UI.
    /// </summary>
    public Dictionary<string, string> LocalizedStrings { get; }

    public ProgressViewModel()
    {
        LocalizedStrings = new Dictionary<string, string>();
        FillLocalizedStrings();

        // 语言即时刷新：进行中切换语言时重灌窗口文案；窗口关闭必须 DetachLocalization 退订（防静态事件泄漏）
        LocalizationManager.CultureChanged += OnCultureChanged;

        // T6: 操作计时基线 + 当前文件标签初值 + 集合变更通知（并行批次行 / 条目行）
        RestartClock();
        CurrentFileLabel = LocalizationManager.T("Progress_CurrentFileLabel");
        StoreSectionHeaderText = LocalizationManager.T("Progress_Section_StoreFiles");
        UpdateChannelHeaderText();
        _parallelBatchItems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasParallelBatches));
            NotifyChannelProperties();
        };
        _entryItems.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasEntryItems));
        RefreshTimeDisplay();
    }

    /// <summary>
    /// 把 ProgressWindow 绑定的静态文案灌入 <see cref="LocalizedStrings"/>（ctor 与 OnCultureChanged 共用）。
    /// 该字典由本方法显式逐键填充，漏登记 = XAML 绑定空白且构建不报错。
    /// </summary>
    private void FillLocalizedStrings()
    {
        var s = LocalizedStrings;
        s["Progress_Cancel"] = LocalizationManager.T("Progress_Cancel");
        s["Progress_Complete"] = LocalizationManager.T("Progress_Complete");
        s["Progress_Cancelling"] = LocalizationManager.T("Progress_Cancelling");
        s["Progress_Button_Pause"] = LocalizationManager.T("Progress_Button_Pause");
        s["Progress_Button_Resume"] = LocalizationManager.T("Progress_Button_Resume");
        s["Progress_CopyStatusTip"] = LocalizationManager.T("Progress_CopyStatusTip");
        s["Progress_CopySummaryTip"] = LocalizationManager.T("Progress_CopySummaryTip");
        s["Progress_Button_Close"] = LocalizationManager.T("Progress_Button_Close");
        s["Progress_KeepOpen"] = LocalizationManager.T("Progress_KeepOpen");
        s["Progress_Paused"] = LocalizationManager.T("Progress_Paused");
        s["Progress_Resuming"] = LocalizationManager.T("Progress_Resuming");
        s["MsgBox_Cancel"] = LocalizationManager.T("MsgBox_Cancel");
        // T6 新增 key（统计/时间/并行批次/密码徽标——此字典由显式数组构建，漏登记 = XAML 绑定空白）
        s["Progress_Stats_Processed"] = LocalizationManager.T("Progress_Stats_Processed");
        s["Progress_Stats_Skipped"] = LocalizationManager.T("Progress_Stats_Skipped");
        s["Progress_Stats_Failed"] = LocalizationManager.T("Progress_Stats_Failed");
        s["Progress_Stats_Overwritten"] = LocalizationManager.T("Progress_Stats_Overwritten");
        s["Progress_Stats_Speed"] = LocalizationManager.T("Progress_Stats_Speed");
        s["Progress_Time_Elapsed"] = LocalizationManager.T("Progress_Time_Elapsed");
        s["Progress_Time_Remaining"] = LocalizationManager.T("Progress_Time_Remaining");
        s["Progress_CurrentFileLabel"] = LocalizationManager.T("Progress_CurrentFileLabel");
        s["Progress_Batch_FilesProgress"] = LocalizationManager.T("Progress_Batch_FilesProgress");
        s["Progress_Batch_Pwd_Matching"] = LocalizationManager.T("Progress_Batch_Pwd_Matching");
        s["Progress_Batch_Pwd_MatchedTip"] = LocalizationManager.T("Progress_Batch_Pwd_MatchedTip");
        s["Progress_Batch_Pwd_Rule"] = LocalizationManager.T("Progress_Batch_Pwd_Rule");
        s["Progress_Batch_Pwd_Desc"] = LocalizationManager.T("Progress_Batch_Pwd_Desc");
        // T7 新增 key（顶部内容模式/信息量分级 + 并行统计/批次/条目/Toast——
        // 此字典由显式数组构建，漏登记 = XAML 绑定空白且构建不报错；
        // 文案值由后续任务落 JSON，此处先登记 T() 占位调用）
        s["Progress_Mode_Label"] = LocalizationManager.T("Progress_Mode_Label");
        s["Progress_Mode_Simple"] = LocalizationManager.T("Progress_Mode_Simple");
        s["Progress_Mode_Detailed"] = LocalizationManager.T("Progress_Mode_Detailed");
        s["Progress_Mode_List"] = LocalizationManager.T("Progress_Mode_List");
        s["Progress_Density_Minimal"] = LocalizationManager.T("Progress_Density_Minimal");
        s["Progress_Density_Medium"] = LocalizationManager.T("Progress_Density_Medium");
        s["Progress_Density_Full"] = LocalizationManager.T("Progress_Density_Full");
        // 五档视图分段（2026-11-30）—— 旧三+三的 key 保留不删（回滚与老 XAML 兼容），新 UI 只读这五个
        s["Progress_Level_Minimal"] = LocalizationManager.T("Progress_Level_Minimal");
        s["Progress_Level_Standard"] = LocalizationManager.T("Progress_Level_Standard");
        s["Progress_Level_Detailed"] = LocalizationManager.T("Progress_Level_Detailed");
        s["Progress_Level_Full"] = LocalizationManager.T("Progress_Level_Full");
        s["Progress_Level_List"] = LocalizationManager.T("Progress_Level_List");
        s["Progress_Stats_Parallel"] = LocalizationManager.T("Progress_Stats_Parallel");
        s["Progress_Stats_Compressed"] = LocalizationManager.T("Progress_Stats_Compressed");
        s["Progress_Batch_SectionTitle"] = LocalizationManager.T("Progress_Batch_SectionTitle");
        s["Progress_Batch_Count"] = LocalizationManager.T("Progress_Batch_Count");
        s["Progress_Entry_Pending"] = LocalizationManager.T("Progress_Entry_Pending");
        s["Progress_Entry_Active"] = LocalizationManager.T("Progress_Entry_Active");
        // T9 新增 key（条目行终态文案）——Progress_Stats_* 是带 {0} 计数的格式串，
        // 行内状态无计数可代，故独立成键；文案值由后续任务落 JSON，此处先登记 T() 占位调用
        s["Progress_Entry_Completed"] = LocalizationManager.T("Progress_Entry_Completed");
        s["Progress_Entry_Skipped"] = LocalizationManager.T("Progress_Entry_Skipped");
        s["Progress_Entry_Failed"] = LocalizationManager.T("Progress_Entry_Failed");
        s["Progress_Entry_Overwritten"] = LocalizationManager.T("Progress_Entry_Overwritten");
        s["Progress_Toast_Copied"] = LocalizationManager.T("Progress_Toast_Copied");
        s["Progress_Batch_Label"] = LocalizationManager.T("Progress_Batch_Label");
        s["Progress_CompressChannelHint"] = LocalizationManager.T("Progress_CompressChannelHint");
        s["Progress_Tooltip_Progress"] = LocalizationManager.T("Progress_Tooltip_Progress");
        s["Progress_Tooltip_Bytes"] = LocalizationManager.T("Progress_Tooltip_Bytes");
        s["Progress_Tooltip_Ratio"] = LocalizationManager.T("Progress_Tooltip_Ratio");
        // Task 10：自动关闭倒计时后缀（数字由可编辑 TextBox 承载，此 key 刻意不含 {0}）
        s["Progress_AutoCloseSuffix"] = LocalizationManager.T("Progress_AutoCloseSuffix");
        // Task 11：解压后置开关的 tooltip（复用设置页既有文案 key）
        s["Settings_Extract_OpenFolderAfter"] = LocalizationManager.T("Settings_Extract_OpenFolderAfter");
        s["Settings_Extract_DeleteArchiveAfterExtract"] = LocalizationManager.T("Settings_Extract_DeleteArchiveAfterExtract");
    }

    /// <summary>
    /// 语言切换处理器：重灌静态文案并重生依赖本地化格式串的动态文案
    /// （速度 / 剩余时间 / 文件计数 / 统计栏 / 统计卡短标签）。
    /// 不 dispatch（<see cref="LocalizationManager.CultureChanged"/> 由 UI 线程 setter 触发，
    /// 见 PreviewViewModel.OnCultureChanged 先例）。StatusMessage/准备态文案不在刷新范围（spec 范围外）。
    /// </summary>
    private void OnCultureChanged(object? sender, EventArgs e)
    {
        FillLocalizedStrings();
        OnPropertyChanged(nameof(LocalizedStrings));

        // 「当前文件」标签 + 已用时间
        CurrentFileLabel = LocalizationManager.T("Progress_CurrentFileLabel");
        StoreSectionHeaderText = LocalizationManager.T("Progress_Section_StoreFiles");
        UpdateChannelHeaderText();
        RefreshTimeDisplay();

        // 速度（按上次采样值重格式化）
        if (_lastSpeedBytesPerSec > 0)
            SpeedText = LocalizationManager.T("Progress_Stats_Speed", FormatUtil.FormatSize((long)_lastSpeedBytesPerSec));

        // 剩余时间（ETA）
        RemainingText = _lastEtaSeconds is { } eta && eta > 0
            ? LocalizationManager.T("Progress_Time_Remaining",
                ProgressDisplayCalculator.FormatDuration(TimeSpan.FromSeconds(eta)))
            : string.Empty;

        // 文件计数 + 统计卡「压缩包」文案（少/中档显示在进度标签行，完整档显示统计卡）
        if (_lastFileCountTotal > 0)
            UpdateFileCountText(_lastFileCountCurrent, _lastFileCountTotal, _lastFileCountIsBatch);

        // 统计栏（含计数的格式串）——按缓存计数重渲；空值不重渲（避免把未上报的项填成 0）
        if (_statsTotalFiles > 0)
            StatsProcessedText = LocalizationManager.T("Progress_Stats_Processed", $"{_statsProcessed}/{_statsTotalFiles}");
        if (!string.IsNullOrEmpty(StatsSkippedText))
            StatsSkippedText = LocalizationManager.T("Progress_Stats_Skipped", _statsSkipped);
        if (!string.IsNullOrEmpty(StatsFailedText))
            StatsFailedText = LocalizationManager.T("Progress_Stats_Failed", _statsFailed);
        if (!string.IsNullOrEmpty(StatsOverwrittenText))
            StatsOverwrittenText = LocalizationManager.T("Progress_Stats_Overwritten", _statsOverwritten);
        if (!string.IsNullOrEmpty(StatsTotalSizeValue))
            StatsTotalSizeText = LocalizationManager.T("Progress_Stats_TotalSize", StatsTotalSizeValue);

        // 统计卡短标签（get-only 派生属性，读取 T()）
        OnPropertyChanged(nameof(StatsProcessedLabel));
        OnPropertyChanged(nameof(StatsSkippedLabel));
        OnPropertyChanged(nameof(StatsFailedLabel));
        OnPropertyChanged(nameof(StatsOverwrittenLabel));
        OnPropertyChanged(nameof(StatsCompletedLabel));
        OnPropertyChanged(nameof(AllFilterLabel));
        OnPropertyChanged(nameof(NoMatchingEntriesText));
        OnPropertyChanged(nameof(ShowAllEntriesText));
        OnPropertyChanged(nameof(StatsTotalSizeLabel));
        OnPropertyChanged(nameof(StatsCompressedLabel));
        OnPropertyChanged(nameof(StatsStoreOnlyLabel));
        OnPropertyChanged(nameof(StatsArchiveLabel));
        OnPropertyChanged(nameof(ScanCardLabel));
        // 包级产物去向卡（压缩流程）的标题与数值：标题多数复用上面那几个短标签，
        // 但它们是独立属性，不会跟着 StatsSkippedLabel 一起刷新，必须逐个通知。
        OnPropertyChanged(nameof(StatsSkippedArchivesLabel));
        OnPropertyChanged(nameof(StatsFailedArchivesLabel));
        OnPropertyChanged(nameof(StatsOverwrittenArchivesLabel));
        OnPropertyChanged(nameof(StatsAddedArchivesLabel));
        OnPropertyChanged(nameof(StatsRenamedArchivesLabel));
        OnPropertyChanged(nameof(StatsSkippedArchivesValue));
        OnPropertyChanged(nameof(StatsFailedArchivesValue));
        OnPropertyChanged(nameof(StatsOverwrittenArchivesValue));
        OnPropertyChanged(nameof(StatsAddedArchivesValue));
        OnPropertyChanged(nameof(StatsRenamedArchivesValue));
        // 压缩汇总「体积」卡 +「暂存」卡 + 矮条「共 N 个文件」
        OnPropertyChanged(nameof(StatsVolumeLabel));
        OnPropertyChanged(nameof(StatsStagedLabel));
        OnPropertyChanged(nameof(FooterTotalFilesText));
        // 「完成后打开目录」开关的说明文案随流程 / 语言切换（压缩说「压缩后」，解压说「解压后」）
        OnPropertyChanged(nameof(OpenFolderToggleTipText));
        // 已压缩 / 仅存储的完整文案随语言切换重新格式化（仅在有数据时重写，避免把未上报的卡显示出来）
        if (!string.IsNullOrEmpty(StatsCompressedText))
            StatsCompressedText = LocalizationManager.T("Progress_Stats_CompressedFiles", _statsCompressedFiles);
        if (!string.IsNullOrEmpty(StatsStoreOnlyText))
            StatsStoreOnlyText = LocalizationManager.T("Progress_Stats_StoreOnlyFiles", _statsStoreOnlyFiles);

        // 「文件冲突自动处理」控件：标签 / 提示 / 选项文案随语言切换重建，选中的策略码保持不变
        var policyCode = ConflictPolicyCode;
        if (ShowConflictPolicyControl)
            SetConflictPolicyControl(_conflictPolicyFlow, policyCode);
        else
        {
            OnPropertyChanged(nameof(ConflictPolicyLabel));
            OnPropertyChanged(nameof(ConflictPolicyTip));
        }

        // 批处理计数文案（BatchCountText 等）
        NotifyBatchProperties();
    }

    /// <summary>窗口关闭时调用，退订静态 CultureChanged，防止 VM 被静态事件根引用泄漏。</summary>
    public void DetachLocalization()
        => LocalizationManager.CultureChanged -= OnCultureChanged;

    // ════════════════════════════════════════════
    //  Observable Properties
    // ════════════════════════════════════════════

    [ObservableProperty]
    private string _windowTitle = string.Empty;

    [ObservableProperty]
    private int _percentComplete;

    [ObservableProperty]
    private int _filePercentComplete;

    /// <summary>当前文件进度比例（0–1），供详细面板「当前文件」行的文件底纹使用。</summary>
    public double CurrentFileRatio => Math.Clamp(FilePercentComplete, 0, 100) / 100.0;

    /// <summary>写出仅存储文件阶段的字节进度（已写 / 总量）。</summary>
    private long _storePhaseDoneBytes;
    private long _storePhaseTotalBytes;

    /// <summary>
    /// 详细面板底部那一行的底纹比例：写出仅存储文件阶段用**整个阶段**的字节进度
    /// （已写 / 总量），其余阶段用当前文件进度。
    /// 单个存储文件几乎是一次拷贝完成，按文件进度算的底纹只会 0→100 跳、看起来不动（用户实测反馈）。
    /// </summary>
    public double DetailRowRatio => ShowStoreSectionHeader && _storePhaseTotalBytes > 0
        ? Math.Clamp((double)_storePhaseDoneBytes / _storePhaseTotalBytes, 0.0, 1.0)
        : CurrentFileRatio;

    /// <summary>
    /// 详细面板「当前文件」行右侧信息：合并/写入阶段显示「已写 / 总量」，其余阶段显示当前文件大小。
    /// 该行独立于并行通道行、始终存在，解决「所有通道完成后详细面板不再变化」的问题。
    /// </summary>
    [ObservableProperty]
    private string _detailFileInfoText = string.Empty;

    /// <summary>详细面板「压缩通道」小标题（含「N 组并行」，组数来自引擎 BatchCount）。</summary>
    [ObservableProperty]
    private string _compressChannelsHeaderText = string.Empty;

    /// <summary>详细面板「存储文件」小标题文案（仅「写出仅存储文件」阶段可见）。</summary>
    [ObservableProperty]
    private string _storeSectionHeaderText = string.Empty;

    /// <summary>
    /// 是否处于「写出仅存储文件」阶段（Finalizing 且已收到合并字节）：
    /// 决定「存储文件」小标题是否出现，以及该行左侧「当前文件」标签是否让位给这个小标题。
    /// </summary>
    [ObservableProperty]
    private bool _showStoreSectionHeader;

    /// <summary>引擎上报的并行组数（BatchCount），用于「压缩通道 · N 组并行」标题。</summary>
    private int _channelGroupCount;

    [ObservableProperty]
    private string? _fileName;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _isIndeterminate;

    [ObservableProperty]
    private bool _isPaused;

    // 暂停/继续直接改 IsPaused（TogglePause 与 PauseFromConflict 均如此）→ 冻结/解冻自动跟随
    partial void OnIsPausedChanged(bool value)
    {
        // 暂停：保存当前状态文本；恢复：还原（取代旧的永久"正在恢复"文案）
        _statusBeforePause = value ? StatusMessage : _statusBeforePause;
        if (!value && _statusBeforePause is not null)
            StatusMessage = _statusBeforePause;
        UpdateClockFreezeState();
    }

    [ObservableProperty]
    private bool _hasErrors;

    [ObservableProperty]
    private string? _errorSummaryText;

    /// <summary>黄色摘要段：压缩端带原因跳过的逐条目汇总（≤20 行，溢出加 …另 N 项）。</summary>
    [ObservableProperty]
    private string? _skippedSummaryText;

    /// <summary>是否存在带原因的跳过条目。独立于 <see cref="HasErrors"/>——黄色段绝不影响红段标志（D4）。</summary>
    [ObservableProperty]
    private bool _hasSkippedEntries;

    /// <summary>红+黄合并摘要（红段 + 单个 \n + 黄段，空段省略无空行；供复制按钮使用）。</summary>
    [ObservableProperty]
    private string? _combinedSummaryText;

    /// <summary>红段或黄段任一非空（错误摘要复制按钮显隐；集中通知模式，避免逐字段标注）。</summary>
    [ObservableProperty]
    private bool _hasAnySummary;

    /// <summary>红段 tooltip：逐条目原因 + 异常原文详情（摘要框 hover 查看；无详情时为 null）。</summary>
    [ObservableProperty]
    private string? _errorSummaryTooltip;

    /// <summary>黄段 tooltip：逐条目原因 + 异常原文详情（无详情时为 null）。</summary>
    [ObservableProperty]
    private string? _skippedSummaryTooltip;

    // ════════════════════════════════════════════
    //  解压后置动作开关（spec §11；实例级，仅本次生效，不回写设置，D17）
    // ════════════════════════════════════════════

    /// <summary>显示「解压后打开目录」开关（能力位；压缩/测试/拖拽场景 false，D18）。</summary>
    [ObservableProperty]
    private bool _showOpenFolderToggle;

    /// <summary>显示「解压后移入回收站」开关（能力位；压缩/测试/CLI 拖拽场景 false，D18）。</summary>
    [ObservableProperty]
    private bool _showDeleteArchiveToggle;

    /// <summary>
    /// 本次运行结束后打开目标目录（解压 / 压缩共用：解压是目标目录，压缩是输出所在目录）。
    /// 初值镜像设置或对话框选择；实例级，不回写设置。说明文案由
    /// <see cref="OpenFolderToggleTipText"/> 按流程切换。
    /// </summary>
    [ObservableProperty]
    private bool _openFolderAfterExtract;

    /// <summary>「打开目录」开关当前属于哪条流程（true = 压缩流，false = 解压流）；只影响说明文案。</summary>
    private bool _openFolderToggleIsCompressFlow;

    /// <summary>本次解压完成后把原压缩包移入回收站（同上）。</summary>
    [ObservableProperty]
    private bool _deleteArchiveAfterExtract;

    /// <summary>测试流程标记（自检窗口）；置 true 自动钉住窗口（📌）。</summary>
    [ObservableProperty]
    private bool _isTestFlow;

    [ObservableProperty]
    private string? _fileCountText;

    [ObservableProperty]
    private bool _isCancelEnabled = true;

    /// <summary>是否显示暂停按钮（完成/失败终态隐藏——操作已结束，暂停无意义）。</summary>
    [ObservableProperty]
    private bool _isPauseButtonVisible = true;

    /// <summary>Is the keep-open toggle currently checked (📌 pinned open).</summary>
    [ObservableProperty]
    private bool _keepOpenOnComplete;

    /// <summary>自动关闭倒计时可见（仅延时等待期间 true；📌/失败/测试流为手动等待不显示）。</summary>
    [ObservableProperty]
    private bool _autoCloseCountdownVisible;

    partial void OnKeepOpenOnCompleteChanged(bool value)
    {
        // 📌 钉住 → 隐藏倒计时组（手动等待无倒计时）；不自动恢复（切手动等待是单向的）
        if (value) AutoCloseCountdownVisible = false;
    }

    /// <summary>当前状态类别：驱动状态行左侧状态图标（图标始终存在且始终对应当前状态）。</summary>
    [ObservableProperty]
    private ProgressStatusKind _statusKind = ProgressStatusKind.Preparing;

    /// <summary>状态图标资源键（GeometryResourceConverter → PathIcon.Data）。</summary>
    public string StatusIconKey => StatusKind switch
    {
        ProgressStatusKind.Preparing => "IconArchiveClock",
        ProgressStatusKind.Running => "IconLightning",
        ProgressStatusKind.Paused => "IconPause",
        ProgressStatusKind.Completed => "IconCheckmark",
        ProgressStatusKind.Failed => "IconWarning",
        ProgressStatusKind.Cancelled => "IconProhibited",
        _ => "IconInfo",
    };

    /// <summary>状态图标前景画刷资源键（BrushResourceConverter → PathIcon.Foreground）。</summary>
    public string StatusBrushKey => StatusKind switch
    {
        ProgressStatusKind.Paused => "ThemeStatusWarningBrush",
        ProgressStatusKind.Completed => "ThemeStatusSuccessBrush",
        ProgressStatusKind.Failed => "ThemeStatusErrorBrush",
        _ => "ThemeTextSecondaryBrush",
    };

    partial void OnStatusKindChanged(ProgressStatusKind value)
    {
        OnPropertyChanged(nameof(StatusIconKey));
        OnPropertyChanged(nameof(StatusBrushKey));
        // 准备期「已处理 / 速度」写破折号，进入运行态后恢复真实值（轻量档卡片行）
        OnPropertyChanged(nameof(LiteProcessedValue));
        OnPropertyChanged(nameof(LiteSpeedValue));
    }

    /// <summary>当前为压缩流程（vs 解压）：控制通道区说明文字的可见性。解压侧恒为 false。</summary>
    [ObservableProperty]
    private bool _isCompressFlow;

    // 切压缩/解压流程时刷新通道派生属性（ShowCompressChannelHint 依赖本字段）
    partial void OnIsCompressFlowChanged(bool value)
    {
        NotifyChannelProperties();
        // 冲突统计卡的静态显示口径同样依赖流程（压缩不产生逐条目 Failed / Overwritten）
        OnPropertyChanged(nameof(ShowFailedConflictCard));
        OnPropertyChanged(nameof(ShowOverwrittenConflictCard));
        // 轻量档「出错」卡同时受档位与流程约束（详细档 + 仅解压），流程变了要重算
        OnPropertyChanged(nameof(ShowLiteFailedCard));
        // 包级产物去向卡整组依赖「是不是压缩流程」（压缩 + 批处理才出现）
        NotifyPackageCardVisibility();
    }

    // T5: 红段驱动 HasErrors；false→true 时自动钉住 📌（绝不反向解除，D10）
    partial void OnHasErrorsChanged(bool value)
    {
        if (value)
        {
            KeepOpenOnComplete = true;
            StatusKind = ProgressStatusKind.Failed;   // 状态图标转「失败」
        }
    }

    // T5: 测试流程标记置 true 时自动钉住 📌
    partial void OnIsTestFlowChanged(bool value)
    {
        if (value) KeepOpenOnComplete = true;
    }

    /// <summary>
    /// 操作说明行文案（如「正在删除 3 个文件（共 1.2 MB）」）。
    /// 用于「整包重写、无逐条目回调」的操作（删除）：N 行文件列表只能是假进度，故用一行真实影响面代替。
    /// 空值 → 整行隐藏（规则 6），压缩/解压流程不设置本属性，行为不变。
    /// </summary>
    [ObservableProperty]
    private string? _operationNoteText;

    /// <summary>说明行是否可见（有文案才显示）。</summary>
    public bool ShowOperationNote => !string.IsNullOrEmpty(OperationNoteText);

    partial void OnOperationNoteTextChanged(string? value)
        => OnPropertyChanged(nameof(ShowOperationNote));

    /// <summary>设置操作说明行文案（null/空 = 隐藏）。须在窗口显示前或 UI 线程调用。</summary>
    public void SetOperationNote(string? text) => OperationNoteText = text;

    // ════════════════════════════════════════════
    //  T6: 显示模式 / 统计 / 时间 / 速度 / 并行批次
    // ════════════════════════════════════════════

    /// <summary>顶部内容模式（v6 原型三模式：Simple/Detailed/List；默认 Simple）。</summary>
    public ProgressContentMode ContentMode
    {
        get => _contentMode;
        set { if (SetProperty(ref _contentMode, value)) NotifyDisplayProperties(); }
    }

    /// <summary>信息量分级（v6 原型三档：Minimal/Medium/Full，控制「显示多少信息」非间距；默认 Full）。</summary>
    public ProgressInfoDensity InfoDensity
    {
        get => _infoDensity;
        set { if (SetProperty(ref _infoDensity, value)) NotifyDisplayProperties(); }
    }

    /// <summary>
    /// 视图档位（2026-11-30，issue #81 第 2 条）：五档取代原先「内容模式 + 信息量分级」两套单选。
    /// <para>
    /// 内部仍以 <see cref="ContentMode"/> / <see cref="InfoDensity"/> 两个维度为准（所有既有派生属性
    /// 与测试都读它们），本属性只是两者的投影 —— 读时按 <see cref="ProgressDisplayModeParser.FromPair"/>
    /// 归到最近的档，写时展开成一对。这样老代码路径（直接改 ContentMode / InfoDensity）不会失步。
    /// </para>
    /// </summary>
    public ProgressDetailLevel DetailLevel
    {
        get => ProgressDisplayModeParser.FromPair(_contentMode, _infoDensity);
        set
        {
            var (mode, density) = ProgressDisplayModeParser.ToPair(value);
            if (_contentMode == mode && _infoDensity == density) return;
            _contentMode = mode;
            _infoDensity = density;
            OnPropertyChanged(nameof(DetailLevel));
            OnPropertyChanged(nameof(ContentMode));
            OnPropertyChanged(nameof(InfoDensity));
            NotifyDisplayProperties();
        }
    }

    /// <summary>档位「极简」（视图分段第一格）。</summary>
    public bool IsMinimalLevel => DetailLevel == ProgressDetailLevel.Minimal;

    /// <summary>档位「标准」。</summary>
    public bool IsStandardLevel => DetailLevel == ProgressDetailLevel.Standard;

    /// <summary>档位「详细」（与「完整」同内容模式，差别在信息量档）。</summary>
    public bool IsDetailedLevel => DetailLevel == ProgressDetailLevel.Detailed;

    /// <summary>档位「完整」。</summary>
    public bool IsFullLevel => DetailLevel == ProgressDetailLevel.Full;

    /// <summary>档位「列表」（与「完整」同信息量，换列表面板）。</summary>
    public bool IsListLevel => DetailLevel == ProgressDetailLevel.List;

    /// <summary>简明模式（默认档）。</summary>
    public bool IsSimpleMode => _contentMode == ProgressContentMode.Simple;

    /// <summary>详细模式（显示并行批次详细行）。</summary>
    public bool IsDetailedMode => _contentMode == ProgressContentMode.Detailed;

    /// <summary>列表模式（逐条目行）。</summary>
    public bool IsListMode => _contentMode == ProgressContentMode.List;

    /// <summary>信息量「少」档：仅总进度 + 时间（统计卡/中等单行均隐藏）。</summary>
    public bool IsMinimalDensity => _infoDensity == ProgressInfoDensity.Minimal;

    /// <summary>信息量「中」档：追加中等单行（已处理 + 速度 + 并行）。</summary>
    public bool IsMediumDensity => _infoDensity == ProgressInfoDensity.Medium;

    /// <summary>信息量「完整」档：追加统计卡（与中等单行互斥，对齐原型 JS 语义）。</summary>
    public bool IsFullDensity => _infoDensity == ProgressInfoDensity.Full;

    // ════════════════════════════════════════════
    //  轻量三档卡片行（§2.11：极简 3 / 标准 8 / 详细 9 张）
    //  完整档与列表档走 StatsCardsPanel，这里只管前三档。
    // ════════════════════════════════════════════

    /// <summary>轻量三档（极简 / 标准 / 详细）：走 LiteCardsPanel（3 / 8 / 9 张卡），与完整 / 列表档互斥。</summary>
    public bool ShowLiteCards =>
        DetailLevel is ProgressDetailLevel.Minimal or ProgressDetailLevel.Standard or ProgressDetailLevel.Detailed;

    /// <summary>轻量档第 4~8 张卡（已处理 / 总数量 / 总大小 / 速度 / 并行）：标准与详细有，极简没有。</summary>
    public bool ShowLiteWideCards => DetailLevel is ProgressDetailLevel.Standard or ProgressDetailLevel.Detailed;

    /// <summary>轻量档第 8 张卡（并行度）：只有标准档；详细档换成跳过 / 出错两张（见 XAML）。</summary>
    public bool ShowLiteParallelCard => DetailLevel == ProgressDetailLevel.Standard;

    /// <summary>轻量档最后两张卡（跳过 / 出错）：只有详细档 —— 详细档与「完整」同内容模式，差别就在这里。</summary>
    /// <remarks>
    /// ⚠️ 2026-12-03 回归修复：2026-12-01（<c>bcb9a841</c>）把轻量档这两张卡改绑成
    /// <see cref="ShowSkippedConflictCard"/>（恒 <c>true</c>）/ <see cref="ShowFailedConflictCard"/>（仅解压），
    /// 本意是给「完整档」统一按流程能力的口径，但没意识到轻量档三档共用这 10 张卡、靠 <c>IsVisible</c> 出形态。
    /// 结果「跳过」从「只有详细档」变成「所有档都有」：极简 3 列挤进 4~5 张、标准 8 列挤进 9~10 张，
    /// 多出来的那张独占第二行（用户实测「跳过自己单独一行」）。详细档数目刚好对上，所以当时没暴露。
    /// 现在：跳过绑回本属性（详细档专用），出错绑 <see cref="ShowLiteFailedCard"/>（详细档 + 仅解压）。
    /// </remarks>
    public bool ShowLiteDetailCards => DetailLevel == ProgressDetailLevel.Detailed;

    /// <summary>
    /// 轻量档「出错」卡：仅详细档，且只有解压流程 —— 压缩侧没有逐条目 Failed 上报（失败是整包抛异常）。
    /// </summary>
    /// <remarks>不能只绑 <see cref="ShowFailedConflictCard"/>：那一条不带档位判定，会让极简 / 标准也长出错卡。</remarks>
    public bool ShowLiteFailedCard => DetailLevel == ProgressDetailLevel.Detailed && !IsCompressFlow;

    // ── 冲突统计卡的显示口径：按「流程能力」静态判定，不看实时值 ────────────
    // issue #81 收尾（2026-12-01）：原先详细档两张卡只绑 ShowLiteDetailCards（值恒 0 也显示），
    // 完整档三张卡绑 Stats*Text 的 StringNotEmpty（值为 0 就消失）——同一批数据两档口径相反，
    // 用户看到的是「完整档比详细档少了几张卡」。
    // 现在统一成：**这个流程在架构上会不会产生该类事件** → 会就常驻（0 是有意义的零，用户要真实的），
    // 不会就永远不出现（不拿恒 0 的假数据占位）。
    //
    // 跳过：解压的冲突跳过 + 压缩的读权限预检 / 逐文件重试耗尽 / 追加包冲突跳过，两流程都会产生。
    // 出错：只有解压侧上报（压缩失败是整包抛异常，没有逐条目 Failed）。
    // 已覆盖：只有解压侧的冲突覆盖（压缩的「覆盖」在引擎内部静默处理，不上报统计）。

    /// <summary>「跳过」统计卡是否显示：解压与压缩都会产生跳过，两流程常驻。</summary>
    public bool ShowSkippedConflictCard => true;

    /// <summary>「出错」统计卡是否显示：只有解压流程会逐条目上报失败，压缩恒不出现。</summary>
    public bool ShowFailedConflictCard => !IsCompressFlow;

    /// <summary>「已覆盖」统计卡是否显示：只有解压流程的冲突覆盖会上报，压缩恒不出现。</summary>
    public bool ShowOverwrittenConflictCard => !IsCompressFlow;

    // ── 包级产物去向卡（压缩流程专有，2026-12-04）─────────────────────
    // 压缩端的产物是**压缩包**而不是条目：用户看批处理时问的是「这 6 个包，几个成功、
    // 几个被跳过、几个覆盖了旧包」，不是「包内几个文件没读出来」。
    // 只在「压缩流程 + 批处理」时出现 —— 单包压缩下这些卡是「生成 1 / 其余全 0」，没有信息量。

    /// <summary>当前是不是批处理（≥2 个源）：包级卡的第二个显示前提。</summary>
    public bool IsBatchFlow => _isBatchMode && _batchItems is { Count: > 1 };

    /// <summary>包级产物去向卡（含分隔符）是否显示：压缩流程 + 批处理。</summary>
    public bool IsPackageCardsVisible => IsCompressFlow && IsBatchFlow;

    /// <summary>包级 / 条目级两组卡之间的竖线分隔符是否显示：与包级卡同条件。</summary>
    public bool ShowSeparatorBeforeEntryCards => IsPackageCardsVisible;

    /// <summary>
    /// 「已覆盖 N 个包」卡是否显示：事件型，只有真的覆盖过才出现（0 时只是噪声）。
    /// 与解压侧同名的条目级卡（<see cref="ShowOverwrittenConflictCard"/>）由 <c>IsVisible</c> 互斥，
    /// 两组卡片永远不会同屏。
    /// </summary>
    public bool ShowOverwrittenArchivesCard => IsPackageCardsVisible && _statsOverwrittenArchives > 0;

    /// <summary>「追加 N 个包」卡是否显示：事件型，同 <see cref="ShowOverwrittenArchivesCard"/>。</summary>
    public bool ShowAddedArchivesCard => IsPackageCardsVisible && _statsAddedArchives > 0;

    /// <summary>「重命名 N 个包」卡是否显示：事件型，同 <see cref="ShowOverwrittenArchivesCard"/>。</summary>
    public bool ShowRenamedArchivesCard => IsPackageCardsVisible && _statsRenamedArchives > 0;

    /// <summary>
    /// 轻量档卡片行的列数：极简 3 / 标准 8 / 详细 8~9（解压 9、压缩 8）。
    /// <see cref="Avalonia.Controls.Primitives.UniformGrid"/> 跳过 <c>IsVisible=false</c> 的子项且不占位，
    /// 所以同一组 10 张卡 + 不同的列数就能出三种形态。
    /// 详细档在压缩流程下没有「出错」卡（压缩侧无逐条目 Failed 上报，见 ShowFailedConflictCard），
    /// 列数必须跟着减 1，否则右侧会空出一整格。
    /// </summary>
    public int LiteColumns => DetailLevel switch
    {
        ProgressDetailLevel.Minimal => 3,
        ProgressDetailLevel.Standard => 8,
        ProgressDetailLevel.Detailed => IsCompressFlow ? 8 : 9,
        _ => 3,
    };

    /// <summary>轻量档第 1 张卡的副行：仅扫描期显示已扫描大小，其余情况为空（该卡只有两行）。</summary>
    public string LitePercentSubValue => IsLiteScanning ? ScanCardSize : string.Empty;

    /// <summary>
    /// 轻量档第 1 张卡（进度）在扫描期变身「已发现」：扫描阶段本行其余数字都没意义，
    /// 不显示「已发现 N 个文件」会让用户以为卡死（§2.11）。
    /// </summary>
    public bool IsLiteScanning => HasScanCount;

    /// <summary>轻量档第 1 张卡标题：扫描期「已发现」，否则「进度」。</summary>
    public string LitePercentLabel => IsLiteScanning
        ? LocalizationManager.T("Progress_Lite_Found")
        : LocalizationManager.T("Progress_Lite_Percent");

    /// <summary>轻量档第 1 张卡数值：扫描期已发现文件数，否则总体百分比。</summary>
    public string LitePercentValue => IsLiteScanning ? ScanCardCount : $"{PercentComplete}%";

    /// <summary>
    /// 轻量档「已处理」卡数值：扫描 / 准备期写破折号（此期「已处理」恒为 0，写 0 会被读成「已完成」）。
    /// </summary>
    public string LiteProcessedValue => IsLiteScanning || StatusKind == ProgressStatusKind.Preparing
        ? "—"
        : StatsProcessedCount;

    /// <summary>轻量档「总数量」卡数值：扫描期已发现数，否则引擎上报的总文件数（未上报写破折号）。</summary>
    public string LiteTotalCountValue => IsLiteScanning
        ? ScanCardCount
        : (_statsTotalFiles > 0 ? _statsTotalFiles.ToString(System.Globalization.CultureInfo.InvariantCulture) : "—");

    /// <summary>轻量档「总大小」卡数值：引擎上报 TotalBytes 后填充，未上报写破折号。</summary>
    public string LiteTotalSizeValue => string.IsNullOrEmpty(StatsTotalSizeValue) ? "—" : StatsTotalSizeValue;

    /// <summary>轻量档「速度」卡数值：扫描 / 准备期写破折号（此时没有任何字节流动）。</summary>
    public string LiteSpeedValue => IsLiteScanning || StatusKind == ProgressStatusKind.Preparing
        ? "—"
        : (string.IsNullOrEmpty(SpeedText) ? "—" : SpeedText);

    /// <summary>轻量档「并行」卡数值：并行度未接线或为 1 时写破折号。</summary>
    public string LiteParallelValue => HasParallelDegree
        ? _parallelDegree!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : "—";

    /// <summary>轻量档「跳过」卡数值（详细档）。</summary>
    public string LiteSkippedValue => StatsSkippedCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>轻量档「出错」卡数值（详细档）。</summary>
    public string LiteFailedValue => StatsFailedCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>轻量档卡片行是否显示底部终态汇总（完成 / 失败 / 取消后才出现）。</summary>


    /// <summary>当前文件所在目录（路径行绑定）。</summary>
    public string DirName
    {
        get => _dirName;
        set => SetProperty(ref _dirName, value);
    }

    /// <summary>统计栏：是否显示跳过/出错/已覆盖（引擎上报过冲突统计才为 true；压缩恒 false）。</summary>
    public bool HasConflictStats => _hasConflictStats;

    /// <summary>并行批次容器可见性（集合非空时 true；CollectionChanged 驱动通知）。</summary>
    public bool HasParallelBatches => _parallelBatchItems.Count > 0;

    /// <summary>存在真实并行批次行（区别于 HasParallelBatches「集合非空」——非并行单行也会使后者为 true）。</summary>
    public bool HasParallelChannel => _parallelBatchItems.Any(x => x.IsParallel);

    /// <summary>压缩通道说明行可见性：压缩流程且有并行通道（非并行单行时不显示，D8）。</summary>
    public bool ShowCompressChannelHint => IsCompressFlow && HasParallelChannel;

    // ── 压缩率计划：整体压缩汇总（后置回填，仅 ZIP 压缩完成）──
    private long _overallCompressedBytes;
    private long _overallTotalBytes;

    // ── 终态摘要（完成/失败/取消后冻结的统计）──
    /// <summary>终态冻结的最终耗时（null = 进行中/未开始）。冻结后 <see cref="RefreshTimeDisplay"/> 恒显示该值，时间不再增长。</summary>
    private TimeSpan? _finalElapsed;

    /// <summary>已结束压缩包上报的总字节累计（批量模式在切换档案时结算，见 <see cref="SetCurrentBatchItem"/>）。</summary>
    private long _finishedArchiveBytes;

    /// <summary>当前压缩包上报的总字节（解压=解压后大小，压缩=原始大小），切换档案时并入 <see cref="_finishedArchiveBytes"/>。</summary>
    private long _currentArchiveBytes;

    /// <summary>整体压缩汇总可用（后置回填 TotalCompressedBytes > 0；仅 ZIP 压缩完成）。</summary>
    public bool HasOverallCompression => _overallCompressedBytes > 0;

    /// <summary>整体压缩汇总文案（格式 A："300 MB (60%)"＝输出大小 (率%)，D4/D6）。</summary>
    public string OverallCompressionText => _overallCompressedBytes > 0
        ? $"{FormatUtil.FormatSize(_overallCompressedBytes)} ({_overallCompressedBytes * 100.0 / Math.Max(1, _overallTotalBytes):0.#}%)"
        : string.Empty;

    /// <summary>实时速度可用（EMA 平滑后有值；无字节上报的引擎为空）。完整档据此在段 2 显示速度。</summary>
    public bool HasLiveSpeed => !string.IsNullOrEmpty(SpeedText);

    /// <summary>
    /// 底部合并行「速度」项的值：**进行中显示实时速度，终态自动换成平均速度**。
    /// 用户实测反馈（issue #81 收尾）：完整档完成后实时速度被清空，底部只剩「100% · 已用 00:00:00」，
    /// 比详细档的「速度」卡还少一项。终态改显示平均速度（= 总字节 / 实际耗时），与终态汇总行同源。
    /// </summary>
    public string FooterSpeedValue =>
        !string.IsNullOrEmpty(SpeedText) ? SpeedText : CompletionSpeedText;

    /// <summary>
    /// 底部合并行「速度」项是否显示：**列表档终态不再显示** —— 那时终态汇总组已有「平均速度」，
    /// 同一行两个一模一样的数字（2026-12-04 真机截图抓到）。
    /// 完整档没有终态汇总组（<see cref="ShowTerminalSummary"/> 只服务列表档），
    /// 所以这里只影响列表档，完整档照旧「进行中实时速度 → 终态平均速度」。
    /// </summary>
    public bool HasFooterSpeed => !string.IsNullOrEmpty(FooterSpeedValue) && !ShowTerminalSummary;

    /// <summary>
    /// 底部合并行的「压缩」项是否显示：完整 / 列表两档都显示，**但文案不同**。
    /// <para>
    /// 2026-12-04 调整（用户定案「方案 A」）：完整档把「压缩率」从统计卡移进矮条 ——
    /// 卡片里的压缩率与矮条完全重复，而完整档的卡片行正被它挤到第二行。
    /// 移进矮条后完整档只写百分比（体积卡已经有「压缩前 → 压缩后」两个绝对值），
    /// 列表档没有体积卡，仍写「大小 (率%)」。
    /// </para>
    /// 轻量三档这一行整条不显示（<see cref="ShowFooterRow"/>），这里不用再判。
    /// </summary>
    public bool ShowFooterCompression => HasStatsCompression && !ShowLiteCards;

    /// <summary>
    /// 底部合并行的「压缩」项文案：完整档纯百分比（"28%"），列表档「大小 (率%)」（"1.46 KB (60%)"）。
    /// 完整档的两个绝对值已由「体积」卡承担，矮条再写一遍就是 issue #81 B 项那类重复。
    /// </summary>
    /// <remarks>
    /// 判据必须是 <see cref="IsFullLevel"/> 而不是 <see cref="IsFullDensity"/> ——
    /// 列表档的密度也是 Full（列表 = List+Full），用密度会把列表档也判成完整档。
    /// 列表档**终态**同样只留百分比：那时终态汇总组的「压缩后 1.46 KB」已在同一行，
    /// 再写一遍「🗜 1.46 KB (0.1%)」就是大小重复（2026-12-04 真机截图抓到）。
    /// </remarks>
    public string FooterCompressionText =>
        IsFullLevel || ShowTerminalSummary ? StatsRatioValue : OverallCompressionText;

    /// <summary>
    /// 矮条「共 N 个文件」是否显示：**只给完整档**。
    /// 并卡前这个数在「压缩前 / 压缩后」两张卡的第三行（而且两处是同一条属性，纯重复）；
    /// 并卡后体积卡只剩大小，文件数搬到这里。列表档的「全部」卡第三行已含总数，不重复。
    /// 定语写「共」而不是裸数字：旁边的「已处理」是 <c>_statsProcessed</c>（含跳过/出错），
    /// 有失败时两者不等，裸数字会被误读成同一个计数。
    /// </summary>
    public bool ShowFooterTotalFiles => IsFullLevel && _statsTotalFiles > 0;

    /// <summary>矮条「共 N 个文件」文案（<see cref="ShowFooterTotalFiles"/> 为假时不显示）。</summary>
    public string FooterTotalFilesText =>
        LocalizationManager.T("Progress_Stats_TotalFiles", _statsTotalFiles);

    /// <summary>
    /// 底部合并行整行可见性：只服务**完整 / 列表**两档。
    /// 轻量三档（极简 / 标准 / 详细）的百分比 / 已用 / 剩余已各自成卡（§2.11），
    /// 这一行留空反而白占高度 ⇒ 整条隐藏（§2.6）。
    /// </summary>
    public bool ShowFooterRow => !ShowLiteCards;

    /// <summary>
    /// 终态汇总行（生成/解压 N 个包、平均速度、压缩后体积）：**只给列表档**。
    /// 轻量三档已有足够卡片承载终态信息（§2.8 高度账）。
    /// 完整档也不再显示（2026-12-04）：三项全都能在别处读到 —— 压缩包数在「压缩包」卡、
    /// 压缩后体积在「体积」卡、平均速度在矮条速度项（<see cref="FooterSpeedValue"/> 终态回落平均速度）。
    /// 原先完整档同屏出现两个平均速度（本组 ⚡ 与矮条速度项），是这次一并修掉的重复。
    /// </summary>
    public bool ShowTerminalSummary => HasCompletionStats && IsListLevel;

    /// <summary>
    /// 底部合并行左侧「压缩包 N/M」：**只给列表档兜底**。
    /// 完整档有「压缩包」统计卡、轻量三档这一行整条不显示，都不需要它（避免同一信息两处出现）。
    /// 列表档进入终态后也让位：那时终态汇总组的「生成 N 个压缩包」已经在同一行说了同一件事
    /// （2026-12-04 真机截图抓到的重复）。
    /// </summary>
    public bool ShowFileCountInFooter => IsListLevel && !HasScanCount && !ShowTerminalSummary;

    /// <summary>
    /// 底部合并行左侧「已发现 N 个文件」：**只给列表档**兜底。
    /// 列表档扫描期列表面板还是空的、8 张卡里也没有「扫描」卡，没有这一处用户会以为卡死；
    /// 完整档有「扫描」统计卡，轻量三档第一张卡会变身「已发现」。
    /// </summary>
    public bool ShowScanCountInFooter => IsListLevel && HasScanCount;


    /// <summary>并行批次行集合（ZIP 并行解压时由 BatchIndex 驱动 upsert）。</summary>
    public ObservableCollection<ParallelBatchProgressItem> ParallelBatchItems => _parallelBatchItems;

    /// <summary>逐条目行集合（列表模式数据源；SeedEntryItems 播种 / UpdateEntryStatus upsert）。</summary>
    public ObservableCollection<EntryProgressItem> EntryItems => _entryItems;

    /// <summary>条目行容器可见性（集合非空时 true；CollectionChanged 驱动通知）。</summary>
    public bool HasEntryItems => _entryItems.Count > 0;

    // ── 列表档过滤（计划 §2.9 / T12）──────────────────────────────
    // 设计：**全量 _entryItems 一律不动**，过滤只作用于一条投影集合。
    //  - 不用 ICollectionView：Avalonia 12 主包没有 CollectionViewSource（实测零命中）。
    //  - 不在原集合上 Clear+Add：会丢滚动位置，且 _entryIndex 里的行引用与列表项脱节。
    //  - 不用 IsVisible 藏行：虚拟化不认隐藏项，滚动条长度也不会变。
    // 过滤只认 State（Percent 每帧都变，认它会每帧重算）；切过滤器时全量重算一次，
    // 之后由 UpdateEntryStatus / ActivateEntryByName 的单行增删维护。

    /// <summary>列表档当前过滤档位（实例级，关窗即忘：与「保持打开」「冲突策略下拉」一致）。</summary>
    private StatCardFilter _entryFilter = StatCardFilter.All;

    /// <summary>过滤后的条目投影（列表档 ListBox 的数据源）。</summary>
    private readonly ObservableCollection<EntryProgressItem> _entryViewItems = new();

    /// <summary>列表档列表的数据源（过滤后的投影；<see cref="EntryItems"/> 保持全量）。</summary>
    public ObservableCollection<EntryProgressItem> EntryViewItems => _entryViewItems;

    /// <summary>当前过滤档位。</summary>
    public StatCardFilter EntryFilter
    {
        get => _entryFilter;
        set
        {
            if (!SetProperty(ref _entryFilter, value))
                return;
            RebuildEntryView();
            OnPropertyChanged(nameof(IsAllFilterSelected));
            OnPropertyChanged(nameof(IsCompletedFilterSelected));
            OnPropertyChanged(nameof(IsSkippedFilterSelected));
            OnPropertyChanged(nameof(IsFailedFilterSelected));
            OnPropertyChanged(nameof(IsOverwrittenFilterSelected));
            OnPropertyChanged(nameof(HasFilteredOutAll));
        }
    }

    public bool IsAllFilterSelected => _entryFilter == StatCardFilter.All;
    public bool IsCompletedFilterSelected => _entryFilter == StatCardFilter.Completed;
    public bool IsSkippedFilterSelected => _entryFilter == StatCardFilter.Skipped;
    public bool IsFailedFilterSelected => _entryFilter == StatCardFilter.Failed;
    public bool IsOverwrittenFilterSelected => _entryFilter == StatCardFilter.Overwritten;

    /// <summary>过滤后一条都不剩（且确实有行）⇒ 列表区显示空状态提示，否则用户会当成卡死。</summary>
    public bool HasFilteredOutAll => _entryItems.Count > 0 && _entryViewItems.Count == 0;

    /// <summary>切到指定过滤档；重复点当前档回「全部」（双出口，过滤后总能退出）。</summary>
    public void ToggleEntryFilter(StatCardFilter filter)
        => EntryFilter = filter != StatCardFilter.None && _entryFilter == filter ? StatCardFilter.All : filter;

    /// <summary>按当前档位重建投影（全量重算；仅在切档、播种、清空时调用）。</summary>
    private void RebuildEntryView()
    {
        _entryViewItems.Clear();
        foreach (var row in _entryItems)
        {
            if (MatchesFilter(row))
                _entryViewItems.Add(row);
        }
        OnPropertyChanged(nameof(HasFilteredOutAll));
    }

    private bool MatchesFilter(EntryProgressItem row) => _entryFilter switch
    {
        StatCardFilter.Completed => row.State == EntryRowState.Completed,
        StatCardFilter.Skipped => row.State == EntryRowState.Skipped,
        StatCardFilter.Failed => row.State == EntryRowState.Failed,
        StatCardFilter.Overwritten => row.State == EntryRowState.Overwritten,
        _ => true,
    };

    /// <summary>单行维护：状态变化后按需从投影里加/减一行（O(n) 定位，仅在命中行上调用）。</summary>
    private void SyncEntryViewRow(EntryProgressItem row)
    {
        var shouldShow = MatchesFilter(row);
        var index = _entryViewItems.IndexOf(row);
        if (shouldShow && index < 0)
        {
            // 保持播种顺序：插到「原集合里排在它后面、且已在投影中」的第一行之前
            var order = _entryItems.IndexOf(row);
            var insertAt = _entryViewItems.Count;
            for (var i = 0; i < _entryViewItems.Count; i++)
            {
                var other = _entryItems.IndexOf(_entryViewItems[i]);
                if (other > order)
                {
                    insertAt = i;
                    break;
                }
            }
            _entryViewItems.Insert(insertAt, row);
            OnPropertyChanged(nameof(HasFilteredOutAll));
        }
        else if (!shouldShow && index >= 0)
        {
            _entryViewItems.RemoveAt(index);
            OnPropertyChanged(nameof(HasFilteredOutAll));
        }
    }

    /// <summary>并行解压线程度（ExtractFlow 接线；null = 未接线或新批次已重置）。</summary>
    public int? ParallelDegree
    {
        get => _parallelDegree;
        set { if (SetProperty(ref _parallelDegree, value)) NotifyDisplayProperties(); }
    }

    /// <summary>并行统计显示开关：仅并行度 ≥ 2 时显示（degree=1 串行路径自动隐藏，Rule 6）。</summary>
    public bool HasParallelDegree => _parallelDegree is >= 2;

    /// <summary>统计栏：已处理。</summary>
    [ObservableProperty]
    private string _statsProcessedText = string.Empty;

    /// <summary>统计栏：跳过。</summary>
    [ObservableProperty]
    private string _statsSkippedText = string.Empty;

    /// <summary>统计栏：出错。</summary>
    [ObservableProperty]
    private string _statsFailedText = string.Empty;

    /// <summary>统计栏：已覆盖。</summary>
    [ObservableProperty]
    private string _statsOverwrittenText = string.Empty;

    /// <summary>统计栏/统计卡：总大小完整文案（如 "总大小 1.00 MB"；引擎未上报 TotalBytes 时为空 → Rule 6 隐藏）。</summary>
    [ObservableProperty]
    private string _statsTotalSizeText = string.Empty;

    /// <summary>统计卡数值：总大小数值（如 "1.00 MB"；引擎未上报 TotalBytes 时为空 → Rule 6 隐藏）。</summary>
    [ObservableProperty]
    private string _statsTotalSizeValue = string.Empty;

    /// <summary>
    /// 「总大小」卡的显隐跟着数值走。
    /// <para>
    /// <see cref="ShowStatsTotalSizeCard"/> 是 <c>!HasStatsCompression &amp;&amp; 数值非空</c> 的派生属性，
    /// 而数值在压缩进行中就会被首次 <c>TotalBytes</c> 上报填上（早于收尾的压缩后回填）。
    /// 原先只有 <see cref="NotifyCompressionStatCards"/> 会通知它，那条路径只在「压缩后字节回填」时走，
    /// 于是压缩全程这张卡都不出现（2026-12-04 用户真机截图：完整档只有 5 张卡）。派生属性的通知必须挂在
    /// 源属性上，不能只挂在「另一个分支」上。
    /// </para>
    /// </summary>
    partial void OnStatsTotalSizeValueChanged(string value) =>
        OnPropertyChanged(nameof(ShowStatsTotalSizeCard));

    /// <summary>统计卡行 3（已处理）：文件大小（引擎上报 TotalBytes 后随进度更新；默认 "—" 行级占位，D2/D4）。</summary>
    [ObservableProperty]
    private string _statsProcessedSize = "—";

    /// <summary>统计卡行 2（总大小卡）：文件总数（引擎上报 TotalFiles 后填充；默认 "—" 行级占位，D2/D4）。</summary>
    [ObservableProperty]
    private string _statsTotalCount = "—";

    /// <summary>统计栏/统计卡：已压缩（自适应分类结果，构成口径；引擎未上报时为空 → 整卡隐藏）。</summary>
    [ObservableProperty]
    private string _statsCompressedText = string.Empty;

    /// <summary>统计栏/统计卡：仅存储（自适应分类结果，构成口径；引擎未上报时为空 → 整卡隐藏）。</summary>
    [ObservableProperty]
    private string _statsStoreOnlyText = string.Empty;

    /// <summary>统计卡行 3（已压缩卡）：分类为「需要压缩」的文件输入字节合计；默认 "—" 占位。</summary>
    [ObservableProperty]
    private string _statsCompressedSize = "—";

    /// <summary>统计卡行 3（仅存储卡）：分类为「仅存储」的文件输入字节合计；默认 "—" 占位。</summary>
    [ObservableProperty]
    private string _statsStoreOnlySize = "—";

    /// <summary>统计卡行 2（已压缩卡）：文件数（构成口径）。</summary>
    private long _statsCompressedFiles;

    /// <summary>统计卡行 2（仅存储卡）：文件数（构成口径）。</summary>
    private long _statsStoreOnlyFiles;

    /// <summary>统计卡行 3（跳过）：终态字节累加值（FileTotalBytes 事件优先 ↘ 播种行 Size 回退；从未累加到字节保持 "—"，D2 注 2/D4）。</summary>
    [ObservableProperty]
    private string _statsSkippedSize = "—";

    /// <summary>统计卡行 3（出错）：终态字节累加值（同 StatsSkippedSize 规则）。</summary>
    [ObservableProperty]
    private string _statsFailedSize = "—";

    /// <summary>统计卡行 3（已覆盖）：终态字节累加值（同 StatsSkippedSize 规则）。</summary>
    [ObservableProperty]
    private string _statsOverwrittenSize = "—";

    // 终态字节累加器（D4）：驱动 StatsSkippedSize/StatsFailedSize/StatsOverwrittenSize；
    // 仅 UI 线程访问（SetProgress/UpdateEntryStatus 均经 dispatch），无需同步
    private long _statsSkippedBytes;
    private long _statsFailedBytes;
    private long _statsOverwrittenBytes;

    /// <summary>「已完成」字节合计（驱动 <see cref="StatsCompletedSize"/>）。</summary>
    private long _statsCompletedBytes;

    /// <summary>速度文案（如 "12.3 MB/s"）。</summary>
    [ObservableProperty]
    private string _speedText = string.Empty;

    /// <summary>速度每次变化都要重算段 2 的三处派生可见性 + 轻量档「速度」卡（每秒最多几次，开销可忽略）。</summary>
    partial void OnSpeedTextChanged(string value)
    {
        NotifyChannelMetaVisibility();
        OnPropertyChanged(nameof(LiteSpeedValue));
        OnPropertyChanged(nameof(FooterSpeedValue));
        OnPropertyChanged(nameof(HasFooterSpeed));
    }

    /// <summary>
    /// 底部合并行派生可见性集中通知（速度 / 压缩汇总 / 扫描计数三者的显隐）。
    /// 2026-11-30（批 2 T7）：段 2 与段 3 合并成底部合并行 + 终态汇总行后，
    /// 分隔符三兄弟（ShowChannelMetaRow / Separator / SpeedMetaSeparator）已随段 2 一起删除。
    /// </summary>
    private void NotifyChannelMetaVisibility()
    {
        OnPropertyChanged(nameof(HasLiveSpeed));
        OnPropertyChanged(nameof(ShowFooterCompression));
        OnPropertyChanged(nameof(FooterCompressionText));
        OnPropertyChanged(nameof(ShowFooterTotalFiles));
        OnPropertyChanged(nameof(FooterTotalFilesText));
        OnPropertyChanged(nameof(ShowFooterRow));
        OnPropertyChanged(nameof(ShowTerminalSummary));
        OnPropertyChanged(nameof(ShowFileCountInFooter));
        OnPropertyChanged(nameof(ShowScanCountInFooter));
    }

    /// <summary>已用时间文案。</summary>
    [ObservableProperty]
    private string _elapsedText = string.Empty;

    /// <summary>剩余时间文案（ETA 无效时为空）。</summary>
    [ObservableProperty]
    private string _remainingText = string.Empty;

    /// <summary>
    /// 终态汇总①：压缩包数量文案（生成/解压 N 个；批量有失败时显示 ok/total）。
    /// 刻意只放统计卡 / 时间行 / 段 2 都拿不到的维度 —— 文件数、用时、体积、压缩率已由它们承担，
    /// 重复一遍会让终态多出一整块冗余信息。空串 = 未进入终态 → 按规则 6 整块隐藏。
    /// </summary>
    [ObservableProperty]
    private string _completionArchivesText = string.Empty;

    /// <summary>终态汇总②：平均速度文案（终态总字节 / 实际耗时）。空串 = 不显示（耗时过短或字节未知）。</summary>
    [ObservableProperty]
    private string _completionSpeedText = string.Empty;

    /// <summary>终态汇总③：压缩后大小文案（仅 ZIP 压缩可用——只有它上报 TotalCompressedBytes）。</summary>
    [ObservableProperty]
    private string _completionCompressedText = string.Empty;

    /// <summary>终态汇总行是否可见（任一项有内容）。完整档在段 3、中档在中档单行末尾各显示一次。</summary>
    public bool HasCompletionStats =>
        !string.IsNullOrEmpty(CompletionArchivesText)
        || !string.IsNullOrEmpty(CompletionSpeedText)
        || !string.IsNullOrEmpty(CompletionCompressedText);

    partial void OnCompletionArchivesTextChanged(string value) => OnPropertyChanged(nameof(HasCompletionStats));

    partial void OnCompletionSpeedTextChanged(string value) => OnPropertyChanged(nameof(HasCompletionStats));

    partial void OnCompletionCompressedTextChanged(string value) => OnPropertyChanged(nameof(HasCompletionStats));

    /// <summary>「当前文件」标签（本地化，ctor 初始化）。</summary>
    [ObservableProperty]
    private string _currentFileLabel = string.Empty;

    /// <summary>统计卡「压缩包」标题（本地化，语言切换时重算）。</summary>
    public string StatsArchiveLabel => LocalizationManager.T("Progress_Stats_Archive");

    /// <summary>统计卡「压缩包」第二行：当前档案序号（与其它卡的「数量」行同构；未上报时为空）。</summary>
    public string StatsArchiveCurrent => _lastFileCountTotal > 0
        ? _lastFileCountCurrent.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : string.Empty;

    /// <summary>统计卡「压缩包」第三行：档案总数（"共 5 个"）。压缩包本身没有尺寸可报，这一行改放总数。</summary>
    public string StatsArchiveTotal => _lastFileCountTotal > 0
        ? LocalizationManager.T("Progress_Stats_ArchiveTotal", _lastFileCountTotal)
        : string.Empty;

    /// <summary>统计卡「压缩包」是否出现（引擎报过文件计数之后才有值）。</summary>
    public bool HasStatsArchive => _lastFileCountTotal > 0;

    /// <summary>统计卡「压缩包」第二行：当前 / 总数（"2/3"；与其它卡的「数量」行同构）。</summary>
    public string StatsArchiveProgress => _lastFileCountTotal > 0
        ? $"{_lastFileCountCurrent}/{_lastFileCountTotal}"
        : string.Empty;

    /// <summary>统计卡「压缩包」第三行：当前压缩包的大小（引擎没报字节时为破折号）。</summary>
    public string StatsArchiveSize => _currentArchiveBytes > 0
        ? FormatUtil.FormatSize(_currentArchiveBytes)
        : "—";

    // ── 压缩汇总「体积」卡（压缩前 → 压缩后）──
    // 数据来自整体压缩汇总（后置回填，仅 ZIP 压缩完成时 TotalCompressedBytes > 0）。
    // 2026-12-04 并卡：原先三张（压缩前 / 压缩后 / 压缩率）里，「压缩率」与底部矮条完全重复；
    // 「压缩前 / 压缩后」两卡的第三行又是同一个数（压缩后的条目数直接复用压缩前的），
    // 于是并成一张：主值 = 压缩前、副值 = 「→ 压缩后」，文件数移进矮条（Progress_Stats_TotalFiles），
    // 压缩率只留在矮条（完整档显示百分比，列表档显示「大小 (率%)」）。
    // 并卡后完整档卡片行从 16 张回到 15 张，压缩率不再独占第二行（窗口随之矮一截）。

    /// <summary>「体积」卡标题（本地化）。</summary>
    public string StatsVolumeLabel => LocalizationManager.T("Progress_Stats_Volume");

    /// <summary>压缩汇总卡是否出现（引擎后置回填了压缩后字节）。</summary>
    public bool HasStatsCompression => _overallCompressedBytes > 0;

    /// <summary>「总大小」卡可见性：与「体积」卡互斥（总大小 ≡ 压缩前，同屏必重复）。</summary>
    public bool ShowStatsTotalSizeCard => !HasStatsCompression && !string.IsNullOrEmpty(StatsTotalSizeValue);

    /// <summary>「体积」卡主值：压缩前总大小（与前两张卡一样，主信息是字节数）。</summary>
    public string StatsBeforeSize => _overallTotalBytes > 0
        ? FormatUtil.FormatSize(_overallTotalBytes)
        : "—";

    /// <summary>
    /// 「体积」卡副值：箭头 + 压缩后大小（如 "→ 1.46 KB"）。
    /// 箭头不是装饰：整行其它卡都是「中间行＝数量、第三行＝大小」，唯独这张反过来；
    /// 加「→」读成「变成 1.46 KB」就不需要先理解卡片口径。
    /// 宽度约 65px &lt; 卡片 MinWidth 72px，不会把卡片行挤回两行。
    /// </summary>
    public string StatsVolumeSubValue => _overallCompressedBytes > 0
        ? $"→ {FormatUtil.FormatSize(_overallCompressedBytes)}"
        : "—";

    /// <summary>压缩率百分比（如 "28%"）：只给底部矮条用，避免与「体积」卡重复。</summary>
    public string StatsRatioValue => _overallCompressedBytes > 0
        ? $"{_overallCompressedBytes * 100.0 / Math.Max(1, _overallTotalBytes):0.#}%"
        : "—";

    /// <summary>压缩汇总卡派生属性集中通知（AGENTS.md 派生属性通知模式）：
    /// 三处会改 _overallCompressedBytes / _overallTotalBytes 的上报点各调一次。</summary>
    private void NotifyCompressionStatCards()
    {
        OnPropertyChanged(nameof(HasStatsCompression));
        OnPropertyChanged(nameof(ShowStatsTotalSizeCard));
        OnPropertyChanged(nameof(StatsBeforeSize));
        OnPropertyChanged(nameof(StatsVolumeSubValue));
        OnPropertyChanged(nameof(StatsRatioValue));
        OnPropertyChanged(nameof(FooterCompressionText));
        NotifyChannelMetaVisibility();
    }

    /// <summary>「压缩包」卡派生属性集中通知：当前档案序号 / 总数 / 当前包大小三处同源，
    /// 由 UpdateFileCountText、SetCurrentBatchItem、SetProgress、RestartClock 四处调用。</summary>
    private void NotifyArchiveCard()
    {
        OnPropertyChanged(nameof(StatsArchiveCurrent));
        OnPropertyChanged(nameof(StatsArchiveProgress));
        OnPropertyChanged(nameof(StatsArchiveTotal));
        OnPropertyChanged(nameof(StatsArchiveSize));
        OnPropertyChanged(nameof(HasStatsArchive));
    }


    /// <summary>派生显示属性集中通知（AGENTS.md 派生属性通知模式，禁逐字段 NotifyPropertyChangedFor）。
    /// 新增派生属性只改这一处。</summary>
    private void NotifyDisplayProperties()
    {
        OnPropertyChanged(nameof(DetailLevel));
        OnPropertyChanged(nameof(IsMinimalLevel));
        OnPropertyChanged(nameof(IsStandardLevel));
        OnPropertyChanged(nameof(IsDetailedLevel));
        OnPropertyChanged(nameof(IsFullLevel));
        OnPropertyChanged(nameof(IsListLevel));
        OnPropertyChanged(nameof(IsSimpleMode));
        OnPropertyChanged(nameof(IsDetailedMode));
        OnPropertyChanged(nameof(IsListMode));
        OnPropertyChanged(nameof(HasEntryItems));
        OnPropertyChanged(nameof(HasParallelDegree));
        OnPropertyChanged(nameof(IsMinimalDensity));
        OnPropertyChanged(nameof(IsMediumDensity));
        OnPropertyChanged(nameof(IsFullDensity));
        OnPropertyChanged(nameof(ShowFileCountInFooter));
        OnPropertyChanged(nameof(ShowScanCountInFooter));
        // 轻量三档卡片行：整块可见性与按档分组的子集都随 DetailLevel 变
        OnPropertyChanged(nameof(ShowLiteCards));
        OnPropertyChanged(nameof(ShowFullCardsPanel));
        OnPropertyChanged(nameof(ShowLiteWideCards));
        OnPropertyChanged(nameof(ShowLiteParallelCard));
        OnPropertyChanged(nameof(ShowLiteDetailCards));
        OnPropertyChanged(nameof(ShowLiteFailedCard));
        OnPropertyChanged(nameof(LiteColumns));
        // 冲突统计卡的静态显示口径（按流程能力，不看实时值）
        OnPropertyChanged(nameof(ShowSkippedConflictCard));
        OnPropertyChanged(nameof(ShowFailedConflictCard));
        OnPropertyChanged(nameof(ShowOverwrittenConflictCard));
        NotifyChannelMetaVisibility();
        NotifyChannelProperties();
    }

    /// <summary>刷新「压缩包 N/M」：进度标签行文案（少/中档）与统计卡「压缩包」（完整档）共用同一份数据，
    /// 一处赋值两处绑定，避免两条文案不同步。</summary>
    private void UpdateFileCountText(int current, int total, bool isBatch)
    {
        _lastFileCountCurrent = current;
        _lastFileCountTotal = total;
        _lastFileCountIsBatch = isBatch;
        FileCountText = LocalizationManager.T("Progress_FileCount", current, total);
        OnPropertyChanged(nameof(StatsArchiveCurrent));
        OnPropertyChanged(nameof(StatsArchiveTotal));
        OnPropertyChanged(nameof(HasStatsArchive));
        NotifyArchiveCard();
    }

    /// <summary>通道派生属性集中通知（P1）：CollectionChanged 与 NotifyDisplayProperties 均调用本方法，
    /// 保证「首个并行行到达」与「用户切换模式/并行度」两种路径都刷新 HasParallelChannel/ShowCompressChannelHint。</summary>
    private void NotifyChannelProperties()
    {
        OnPropertyChanged(nameof(HasParallelChannel));
        OnPropertyChanged(nameof(ShowCompressChannelHint));
    }

    // ════════════════════════════════════════════
    //  T7: 统计卡（短标签 + 计数）与批处理列表计数
    // ════════════════════════════════════════════

    /// <summary>统计卡短标签：从既有格式化文案剥离 {0} 占位符（"已处理 {0}" → "已处理"）。
    /// 不新增本地化 key（三语文案由 T11 统一落地），也不随属性变更通知（语言切换刷新为既有已知缺陷）。</summary>
    public string StatsProcessedLabel => LocalizationManager.T("Progress_Stats_Processed", string.Empty).Trim();

    /// <summary>统计卡短标签（跳过）。</summary>
    public string StatsSkippedLabel => LocalizationManager.T("Progress_Stats_Skipped", string.Empty).Trim();

    /// <summary>统计卡短标签（出错）。</summary>
    public string StatsFailedLabel => LocalizationManager.T("Progress_Stats_Failed", string.Empty).Trim();

    /// <summary>统计卡短标签（已覆盖）。</summary>
    public string StatsOverwrittenLabel => LocalizationManager.T("Progress_Stats_Overwritten", string.Empty).Trim();

    /// <summary>统计卡标题（已完成）——复用行内状态文案 key，无占位符故无需 Trim。</summary>
    public string StatsCompletedLabel => LocalizationManager.T("Progress_Entry_Completed");

    /// <summary>统计卡短标签（总大小，从格式化文案剥离占位符得到；与其余短标签一样不随属性变更通知）。</summary>
    public string StatsTotalSizeLabel => LocalizationManager.T("Progress_Stats_TotalSize", string.Empty).Trim();

    /// <summary>统计卡短标签（已压缩，自适应分类构成）。</summary>
    public string StatsCompressedLabel => LocalizationManager.T("Progress_Stats_CompressedFiles", string.Empty).Trim();

    /// <summary>统计卡短标签（仅存储，自适应分类构成）。</summary>
    public string StatsStoreOnlyLabel => LocalizationManager.T("Progress_Stats_StoreOnlyFiles", string.Empty).Trim();

    /// <summary>统计卡行 2（已压缩卡）：文件数（构成口径）。</summary>
    public string StatsCompressedCount => _statsCompressedFiles.ToString();

    /// <summary>统计卡行 2（仅存储卡）：文件数（构成口径）。</summary>
    public string StatsStoreOnlyCount => _statsStoreOnlyFiles.ToString();

    /// <summary>统计卡行 2（已处理）：已处理文件数纯计数（方案 A 去分母——分母与总大小卡行 2 StatsTotalCount 同源重复，比例由总进度条承担；中等档 StatsProcessedText 保留 N/M 分数）。</summary>
    public string StatsProcessedCount => _statsProcessed.ToString();

    /// <summary>统计卡数值（跳过）。</summary>
    public long StatsSkippedCount => _statsSkipped;

    /// <summary>统计卡数值（出错）。</summary>
    public long StatsFailedCount => _statsFailed;

    /// <summary>统计卡数值（已覆盖）。</summary>
    public long StatsOverwrittenCount => _statsOverwritten;

    // ── 包级产物去向卡的取数（压缩流程专有）────────────────────────────

    /// <summary>包级卡：被跳过的压缩包数。</summary>
    public long StatsSkippedArchivesCount => _statsSkippedArchives;

    /// <summary>包级卡：压缩失败的包数。</summary>
    public long StatsFailedArchivesCount => _statsFailedArchives;

    /// <summary>包级卡：覆盖了已有旧包的包数。</summary>
    public long StatsOverwrittenArchivesCount => _statsOverwrittenArchives;

    /// <summary>包级卡：追加进已有旧包的包数。</summary>
    public long StatsAddedArchivesCount => _statsAddedArchives;

    /// <summary>包级卡：重命名后新建的包数。</summary>
    public long StatsRenamedArchivesCount => _statsRenamedArchives;

    // 包级五张卡的「标题 / 数值」分工（2026-12-04 真机取证修正）：
    // 标题复用条目级的短标签（「跳过」「出错」…），单位下放到数值（「1 个包」）。
    // 旧写法是标题吃一个带 {0} 的整句（「跳过 {0} 个包」）再传空串，渲染成「跳过  个包」——
    // 空位留在标题里、数值又只是裸数字，两行读起来都不成句子。现在：
    //   标题「跳过」 / 数值「1 个包」，与右半条目级的「跳过」/「0」在行结构上自然区分。

    /// <summary>包级卡标题：跳过（复用条目级短标签）。</summary>
    public string StatsSkippedArchivesLabel => StatsSkippedLabel;

    /// <summary>包级卡标题：出错（复用条目级短标签）。</summary>
    public string StatsFailedArchivesLabel => StatsFailedLabel;

    /// <summary>包级卡标题：已覆盖（复用条目级短标签）。</summary>
    public string StatsOverwrittenArchivesLabel => StatsOverwrittenLabel;

    /// <summary>包级卡标题：追加。</summary>
    public string StatsAddedArchivesLabel => LocalizationManager.T("Progress_Stats_Added", string.Empty).Trim();

    /// <summary>包级卡标题：重命名。</summary>
    public string StatsRenamedArchivesLabel => LocalizationManager.T("Progress_Stats_Renamed", string.Empty).Trim();

    /// <summary>包级卡数值：被跳过的包数（带单位，区别于条目级的裸数字）。</summary>
    public string StatsSkippedArchivesValue => LocalizationManager.T("Progress_Stats_ArchiveCountFmt", _statsSkippedArchives);

    /// <summary>包级卡数值：压缩失败的包数。</summary>
    public string StatsFailedArchivesValue => LocalizationManager.T("Progress_Stats_ArchiveCountFmt", _statsFailedArchives);

    /// <summary>包级卡数值：覆盖了已有旧包的包数。</summary>
    public string StatsOverwrittenArchivesValue => LocalizationManager.T("Progress_Stats_ArchiveCountFmt", _statsOverwrittenArchives);

    /// <summary>包级卡数值：追加进已有旧包的包数。</summary>
    public string StatsAddedArchivesValue => LocalizationManager.T("Progress_Stats_ArchiveCountFmt", _statsAddedArchives);

    /// <summary>包级卡数值：重命名后新建的包数。</summary>
    public string StatsRenamedArchivesValue => LocalizationManager.T("Progress_Stats_ArchiveCountFmt", _statsRenamedArchives);

    /// <summary>列表档「已完成」过滤卡的条数。</summary>
    public long StatsCompletedCount => _statsCompleted;

    /// <summary>列表档「已完成」过滤卡的第二行；0 字节保持 "—"（未知不装真）。</summary>
    public string StatsCompletedSize => _statsCompletedBytes > 0 ? FormatUtil.FormatSize(_statsCompletedBytes) : "—";

    // ── 列表档过滤卡取数（§2.9：5 可点 + 3 只读）──────────────────
    // StatCard.Value 是 string；这里显式成串，不让绑定层做隐式数值转换。
    public string ListAllCountText => _entryItems.Count.ToString(CultureInfo.InvariantCulture);
    public string ListCompletedCountText => _statsCompleted.ToString(CultureInfo.InvariantCulture);
    public string ListSkippedCountText => _statsSkipped.ToString(CultureInfo.InvariantCulture);
    public string ListFailedCountText => _statsFailed.ToString(CultureInfo.InvariantCulture);
    public string ListOverwrittenCountText => _statsOverwritten.ToString(CultureInfo.InvariantCulture);

    /// <summary>完整档 13 张卡的面板开关（列表档换成 8 张混排卡，不再共用这一块）。</summary>
    public bool ShowFullCardsPanel => DetailLevel == ProgressDetailLevel.Full;

    /// <summary>列表档「全部」过滤卡标题。</summary>
    public string AllFilterLabel => LocalizationManager.T("Progress_Stats_All");

    /// <summary>空状态主文案（过滤后一条都不剩）。</summary>
    public string NoMatchingEntriesText => LocalizationManager.T("Progress_List_NoMatch");

    /// <summary>空状态里的「显示全部」按钮文案。</summary>
    public string ShowAllEntriesText => LocalizationManager.T("Progress_List_ShowAll");

    /// <summary>统计卡数值派生属性集中通知（AGENTS.md 派生属性通知模式，禁逐字段 NotifyPropertyChangedFor）。
    /// 引擎统计上报处调用一次即刷新全部 4 张卡的数值。</summary>
    private void NotifyStatsProperties()
    {
        OnPropertyChanged(nameof(StatsProcessedCount));
        OnPropertyChanged(nameof(StatsSkippedCount));
        OnPropertyChanged(nameof(StatsFailedCount));
        OnPropertyChanged(nameof(StatsOverwrittenCount));
        // 包级产物去向卡（压缩流程）：数值 + 事件型卡的显隐
        OnPropertyChanged(nameof(StatsSkippedArchivesCount));
        OnPropertyChanged(nameof(StatsFailedArchivesCount));
        OnPropertyChanged(nameof(StatsOverwrittenArchivesCount));
        OnPropertyChanged(nameof(StatsAddedArchivesCount));
        OnPropertyChanged(nameof(StatsRenamedArchivesCount));
        OnPropertyChanged(nameof(StatsSkippedArchivesValue));
        OnPropertyChanged(nameof(StatsFailedArchivesValue));
        OnPropertyChanged(nameof(StatsOverwrittenArchivesValue));
        OnPropertyChanged(nameof(StatsAddedArchivesValue));
        OnPropertyChanged(nameof(StatsRenamedArchivesValue));
        OnPropertyChanged(nameof(ShowOverwrittenArchivesCard));
        OnPropertyChanged(nameof(ShowAddedArchivesCard));
        OnPropertyChanged(nameof(ShowRenamedArchivesCard));
        OnPropertyChanged(nameof(StatsCompressedCount));
        OnPropertyChanged(nameof(StatsStoreOnlyCount));
        // 轻量档卡片的数值：派生自上面这些计数 + 状态位
        OnPropertyChanged(nameof(LiteProcessedValue));
        OnPropertyChanged(nameof(LiteSkippedValue));
        OnPropertyChanged(nameof(LiteFailedValue));
        // 总数量（第三张卡）与总大小（第六张卡）派生自 _statsTotalFiles / _statsTotalSizeValue，
        // 两处都由 SetProgress 的 TotalFiles / TotalBytes 分支赋值 —— 在同一个通知口一起刷新，
        // 否则轻量三档会出现「已处理 60 / 总数量 — / 总大小 —」的半截状态（真机取证发现）。
        OnPropertyChanged(nameof(LiteTotalCountValue));
        OnPropertyChanged(nameof(LiteTotalSizeValue));
        // 列表档「已完成」过滤卡（T11）：条数与字节都由 AccumulateTerminalBytes 累加
        OnPropertyChanged(nameof(StatsCompletedCount));
        OnPropertyChanged(nameof(StatsCompletedSize));
        // 列表档五张可点卡的数值
        OnPropertyChanged(nameof(ListCompletedCountText));
        OnPropertyChanged(nameof(ListSkippedCountText));
        OnPropertyChanged(nameof(ListFailedCountText));
        OnPropertyChanged(nameof(ListOverwrittenCountText));
        OnPropertyChanged(nameof(ListAllCountText));
    }

    /// <summary>
    /// 包级产物去向卡的显隐集中通知（压缩流程 + 批处理）。
    /// </summary>
    /// <remarks>
    /// 三张事件型卡（已覆盖 / 追加 / 重命名）的显隐同时依赖「流程 × 是否批处理」与实时值，
    /// 所以 <see cref="NotifyStatsProperties"/> 与 <see cref="InitBatchMode"/> 两个入口都要调一次 ——
    /// 前者管数值变化，后者管「批处理这一事实」在窗口建好之后才确定。
    /// </remarks>
    private void NotifyPackageCardVisibility()
    {
        OnPropertyChanged(nameof(IsBatchFlow));
        OnPropertyChanged(nameof(IsPackageCardsVisible));
        OnPropertyChanged(nameof(ShowSeparatorBeforeEntryCards));
        OnPropertyChanged(nameof(ShowOverwrittenArchivesCard));
        OnPropertyChanged(nameof(ShowAddedArchivesCard));
        OnPropertyChanged(nameof(ShowRenamedArchivesCard));
    }

    /// <summary>批处理列表是否至少有一项（Row 0 计数文案的显隐守卫；无批次时隐藏计数而非整区，列表区始终显示）。</summary>
    public bool HasBatchItems => _batchItems is { Count: > 0 };

    /// <summary>批处理列表计数文案（如 "3 个文件"；无批次时为空串）。</summary>
    public string BatchCountText => _batchItems is null
        ? string.Empty
        : LocalizationManager.T("Progress_Batch_Count", _batchItems.Count);

    /// <summary>批处理相关派生属性集中通知（AGENTS.md 派生属性通知模式）：新增派生属性只改这一处。</summary>
    private void NotifyBatchProperties()
    {
        OnPropertyChanged(nameof(BatchItems));
        OnPropertyChanged(nameof(IsBatchMode));
        OnPropertyChanged(nameof(HasBatchItems));
        OnPropertyChanged(nameof(BatchCountText));
    }

    // ════════════════════════════════════════════
    //  Batch Mode Properties
    // ════════════════════════════════════════════

    public ObservableCollection<BatchItem>? BatchItems => _batchItems;

    public bool IsBatchMode => _isBatchMode;

    /// <summary>Pause event. Set = running, Reset = paused.</summary>
    public ManualResetEventSlim PauseEvent => _pauseEvent;

    /// <summary>Batch has at least one failed item.</summary>
    public bool HasFailures => _batchItems?.Any(i => i.Status == BatchItemStatus.Failed) ?? false;

    /// <summary>Cancellation token from the internal CTS.</summary>
    public CancellationToken CancellationToken => _cts?.Token ?? CancellationToken.None;

    // ════════════════════════════════════════════
    //  Events (for code-behind coordination)
    // ════════════════════════════════════════════

    /// <summary>Raised when the cancel button is clicked and batch mode should close the window.</summary>
    public event Action? RequestClose;

    // ════════════════════════════════════════════
    //  Commands
    // ════════════════════════════════════════════

    /// <summary>
    /// Cancel the current operation. Called by the Cancel button.
    /// Always requests window close (matches WPF CancelButton_Click), regardless of batch mode.
    /// The window close is a no-op when the caller already owns the close (e.g. RunWithProgress's finally).
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        // 进行中/暂停/准备态主动取消 → 图标转「已取消」；已完成/失败后点击「关闭」不改状态
        if (StatusKind is ProgressStatusKind.Preparing or ProgressStatusKind.Running or ProgressStatusKind.Paused)
        {
            StatusKind = ProgressStatusKind.Cancelled;
            // 取消同样是终态：冻结已用时间（窗口随即关闭，但失败/保留窗口场景仍有意义）
            FreezeCompletion();
        }
        CancelOperation();
        RequestClose?.Invoke();
    }

    /// <summary>
    /// Cancel the underlying operation without requesting a window close.
    /// Used by the window's X button (OnClosing): the window is already closing,
    /// so only the cancellation token needs to be triggered.
    /// </summary>
    public void CancelOperation()
    {
        _cts?.Cancel();
    }

    /// <summary>
    /// Toggle pause/resume state.
    /// </summary>
    [RelayCommand]
    private void TogglePause()
    {
        if (_pauseEvent.IsSet)
        {
            // Running → pause
            _pauseEvent.Reset();
            IsPaused = true;
            StatusMessage = LocalizationManager.T("Progress_Paused");
            StatusKind = ProgressStatusKind.Paused;
        }
        else
        {
            // Paused → resume
            _pauseEvent.Set();
            IsPaused = false;
            StatusKind = ProgressStatusKind.Running;
        }
    }

    // ════════════════════════════════════════════
    //  Public Methods
    // ════════════════════════════════════════════

    /// <summary>
    /// Initialize the cancellation token source.
    /// Must be called before any cancellable operation starts.
    /// </summary>
    public void InitCancellation()
    {
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
    }

    // ════════════════════════════════════════════
    //  准备态（引擎首次上报之前）
    // ════════════════════════════════════════════

    private bool _isPreparing;
    private string? _preparingText;
    /// <summary>暂停前的状态文本（恢复时还原，取代永久停留的"正在恢复"）。</summary>
    private string? _statusBeforePause;

    /// <summary>
    /// 进入准备态：总进度条以不定进度滚动 + 状态行提示「正在准备…」。
    /// 大目录在引擎首次上报前有「枚举 + 分组 + 启动各组」的静默期，此态避免进度条空白被误认为出错。
    /// 操作开始（构造 / 切换批次档案）时调用；首个 SetProgress 上报即结束。
    /// </summary>
    /// <remarks>
    /// **不重设计时基线**：调用方除了「构造新窗口」，还有「批处理切换档案」——后者必须与整批共用
    /// 同一个计时基线。更要紧的是这条路径会在终态之后被调用：批处理回调经 Dispatcher 以
    /// <c>DispatcherPriority.Background</c> 投递，而终态 <c>SetComplete</c> 由操作闭包在 UI 线程
    /// 直接执行（Normal 优先级）⇒ 队尾那条迟到的 <c>SetCurrentBatchItem</c> 会排在冻结**之后**才跑。
    /// 若在这里重置，就会把已冻结的最终耗时打回 0 并清空终态统计（用户实测「压缩完成后时间又被重置」）。
    /// 新操作重置只走 <c>ctor</c> / <see cref="InitBatchMode"/>。
    /// </remarks>
    public void BeginPreparing()
    {
        // 终态之后迟到的调用（批处理队尾回调）不得把窗口从「已完成」拉回「正在准备…」
        if (_finalElapsed != null)
            return;

        _isPreparing = true;
        // 新一轮操作：阶段与扫描计数归零（上一档案的「正在收尾…」「已发现 N 个」不得残留）
        _activePhase = null;
        ScanCountText = null;
        // 自适应分类构成（已压缩 / 仅存储）属于「当前档案」，新档案/新操作先清空，等引擎重新上报
        ResetCompositionStats();
        // 「暂存」卡属于「这一次操作」，新操作先归零（否则上一档案的暂存数会残留到下一次解压）
        if (_statsStaged != 0 || _statsStagedBytes != 0)
        {
            _statsStaged = 0;
            _statsStagedBytes = 0;
            OnPropertyChanged(nameof(HasStatsStaged));
            OnPropertyChanged(nameof(StatsStagedCount));
            OnPropertyChanged(nameof(StatsStagedSize));
        }
        IsIndeterminate = true;
        _preparingText = LocalizationManager.T("Progress_Preparing");
        StatusMessage = _preparingText;
        StatusKind = ProgressStatusKind.Preparing;
    }

    /// <summary>
    /// 清空自适应分类构成（已压缩 / 仅存储）—— 属于「当前档案」的统计，
    /// 换档案或开始新操作时必须清空，等引擎重新上报（未上报的格式保持两张卡隐藏）。
    /// </summary>
    private void ResetCompositionStats()
    {
        _statsCompressedFiles = 0;
        _statsStoreOnlyFiles = 0;
        StatsCompressedText = string.Empty;
        StatsStoreOnlyText = string.Empty;
        StatsCompressedSize = "—";
        StatsStoreOnlySize = "—";
        NotifyStatsProperties();
    }

    /// <summary>结束准备态：不定进度条恢复确定态，准备文案让位给真实状态（若已被其它状态覆盖则不动）。</summary>
    private void EndPreparing()
    {
        if (!_isPreparing) return;
        _isPreparing = false;
        IsIndeterminate = false;
        if (StatusMessage == _preparingText)
            StatusMessage = string.IsNullOrEmpty(WindowTitle) ? null : WindowTitle;
        if (StatusKind == ProgressStatusKind.Preparing)
            StatusKind = ProgressStatusKind.Running;
    }

    /// <summary>引擎最近一次上报是否携带「当前文件百分比」。false = 未知（如 7z mt=on 路径
    /// 只报文件级事件、FilePercentComplete 恒为 null），此时简约面板的「当前文件」进度条
    /// 回退到总进度 PercentComplete，避免长时间僵死在 0%。</summary>
    private bool _hasFilePercent;

    // ════════════════════════════════════════════
    //  阶段态（引擎上报 ArchivePhase）
    // ════════════════════════════════════════════

    /// <summary>最近一次引擎上报的阶段（null = 本次操作尚未上报阶段）。</summary>
    private ArchivePhase? _activePhase;

    /// <summary>扫描阶段「已发现 N 个文件」文案；非扫描阶段为 null（文件计数行回到 N/M）。</summary>
    [ObservableProperty]
    private string? _scanCountText;

    /// <summary>扫描阶段已发现文件数（统计卡「扫描」第二行）。</summary>
    private int _scanFoundFiles;

    /// <summary>扫描阶段已发现文件的尺寸合计（统计卡「扫描」第三行）。</summary>
    private long _scanScannedBytes;

    /// <summary>扫描计数可见性：与 <see cref="FileCountText"/> 在信息区文件计数行互斥显隐。</summary>
    public bool HasScanCount => !string.IsNullOrEmpty(ScanCountText);

    /// <summary>统计卡「扫描」标题（本地化，语言切换时重算）。</summary>
    public string ScanCardLabel => LocalizationManager.T("Progress_Stats_Scanning");

    /// <summary>轻量档卡片短标签（本地化，语言切换时重算）。</summary>
    public string LiteElapsedLabel => LocalizationManager.T("Progress_Stats_Elapsed");

    /// <summary>轻量档「剩余」卡标题。</summary>
    public string LiteRemainLabel => LocalizationManager.T("Progress_Stats_Remain");

    /// <summary>轻量档「已处理」卡标题。</summary>
    public string LiteProcessedLabel => LocalizationManager.T("Progress_Stats_Processed", string.Empty).Trim();

    /// <summary>轻量档「总数量」卡标题。</summary>
    public string LiteTotalCountLabel => LocalizationManager.T("Progress_Stats_TotalCount");

    /// <summary>轻量档「总大小」卡标题。</summary>
    public string LiteTotalSizeLabel => LocalizationManager.T("Progress_Stats_TotalSize", string.Empty).Trim();

    /// <summary>轻量档「速度」卡标题（Progress_Stats_Speed 是 "{0}/s" 的数值格式串，剥不出标签，故独立成键）。</summary>
    public string LiteSpeedLabel => LocalizationManager.T("Progress_Stats_SpeedLabel");

    /// <summary>轻量档「已用时间」卡数值：扫描 / 准备期写破折号（计时器未启动）。</summary>
    public string LiteElapsedValue => string.IsNullOrEmpty(ElapsedText)
        ? "—"
        : ElapsedText.Replace(LocalizationManager.T("Progress_Time_Elapsed", string.Empty), string.Empty).Trim();

    /// <summary>轻量档「剩余时间」卡数值：ETA 无效时写破折号。</summary>
    public string LiteRemainValue => string.IsNullOrEmpty(RemainingText)
        ? "—"
        : RemainingText.Replace(LocalizationManager.T("Progress_Time_Remaining", string.Empty), string.Empty).Trim();

    /// <summary>统计卡「扫描」第二行：已发现文件数（数量行，与其它卡同构）。</summary>
    public string ScanCardCount => _scanFoundFiles > 0
        ? _scanFoundFiles.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : string.Empty;

    /// <summary>统计卡「扫描」第三行：已扫描大小（引擎未携带字节时显示破折号）。</summary>
    public string ScanCardSize => _scanScannedBytes > 0 ? FormatUtil.FormatSize(_scanScannedBytes) : "—";


    // ════════════════════════════════════════════
    //  「暂存」统计卡（7z solid 批量解压两段式专用）
    //  解码段把条目解到暂存目录、此时 ProcessedFiles 恒为 0；
    //  没有这张卡时，用户看到的是一段「什么都没发生」的时间（进度条在 50% 附近不动、卡片全空）。
    // ════════════════════════════════════════════

    /// <summary>已解码到暂存目录、尚未移动到最终位置的条目数（引擎 0 = 无该统计 → 整卡隐藏）。</summary>
    private int _statsStaged;

    /// <summary>已解码到暂存目录的字节合计（随移动到最终位置递减）。</summary>
    private long _statsStagedBytes;

    /// <summary>「暂存」卡可见性：引擎携带该统计且还有未落地的条目。</summary>
    public bool HasStatsStaged => _statsStaged > 0;

    /// <summary>「暂存」卡标题（本地化，语言切换时重算）。</summary>
    public string StatsStagedLabel => LocalizationManager.T("Progress_Stats_Staged");

    /// <summary>「暂存」卡第二行：待落地条目数。</summary>
    public string StatsStagedCount => _statsStaged.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>「暂存」卡第三行：待落地字节合计（未知时显示破折号）。</summary>
    public string StatsStagedSize => _statsStagedBytes > 0 ? FormatUtil.FormatSize(_statsStagedBytes) : "—";

    partial void OnScanCountTextChanged(string? value)
    {
        OnPropertyChanged(nameof(HasScanCount));
        OnPropertyChanged(nameof(ShowFileCountInFooter));
        OnPropertyChanged(nameof(ShowScanCountInFooter));
        OnPropertyChanged(nameof(ScanCardCount));
        OnPropertyChanged(nameof(ScanCardSize));
        // 轻量档第一张卡在扫描期变身「已发现 N」，离开扫描态复原成「31%」
        OnPropertyChanged(nameof(IsLiteScanning));
        OnPropertyChanged(nameof(LitePercentLabel));
        OnPropertyChanged(nameof(LitePercentValue));
        OnPropertyChanged(nameof(LiteProcessedValue));
        OnPropertyChanged(nameof(LiteTotalCountValue));
        OnPropertyChanged(nameof(LiteSpeedValue));
        OnPropertyChanged(nameof(LitePercentSubValue));
    }

    /// <summary>阶段 → 本地化文案 key。</summary>
    private static string PhaseKey(ArchivePhase phase) => phase switch
    {
        ArchivePhase.Scanning => "Progress_Phase_Scanning",
        ArchivePhase.ReadingArchive => "Progress_Phase_ReadingArchive",
        ArchivePhase.Compressing => "Progress_Phase_Compressing",
        ArchivePhase.Extracting => "Progress_Phase_Extracting",
        ArchivePhase.CheckingConflicts => "Progress_Phase_CheckingConflicts",
        ArchivePhase.Finalizing => "Progress_Phase_Finalizing",
        _ => "Progress_Phase_Testing",
    };

    /// <summary>
    /// 应用引擎阶段上报：状态行改为阶段文案（只显示阶段名，计数器另在文件计数行）；
    /// 扫描阶段额外切不定进度条 + 显示「已发现 N 个文件」。
    /// 暂停/失败/取消已是更具体的人为状态，阶段上报不得覆盖它们的文案。
    /// </summary>
    private void ApplyPhase(ArchivePhase phase)
    {
        _activePhase = phase;

        var runningLike = StatusKind is ProgressStatusKind.Preparing or ProgressStatusKind.Running;
        if (runningLike)
            StatusMessage = LocalizationManager.T(PhaseKey(phase));

        if (phase == ArchivePhase.Scanning)
        {
            if (runningLike) StatusKind = ProgressStatusKind.Running;
            IsIndeterminate = true;   // 总数未知：进度条滚动而非僵在 0%
            return;
        }

        IsIndeterminate = false;
        ScanCountText = null;
        // 扫描阶段的计数/字节只属于扫描阶段，离开时归零，避免下一个档案的「扫描」卡先闪旧值
        _scanFoundFiles = 0;
        _scanScannedBytes = 0;
    }

    /// <summary>
    /// 是否为「纯构成上报」：只携带自适应分类计数（已压缩 / 仅存储），不含任何进度字段。
    /// 这类上报只刷新统计卡，不参与主进度 / 速度 / ETA / 字节计算（否则 0% 会把进度条拉回）。
    /// </summary>
    private static bool IsCompositionOnlyReport(ArchiveProgress p) =>
        (p.CompressedFiles.HasValue || p.StoreOnlyFiles.HasValue)
        && p.PercentComplete == 0
        && p.ProcessedFiles == 0
        && p.ProcessedBytes == 0
        && p.TotalFiles == 0
        && string.IsNullOrEmpty(p.CurrentFile)
        && !p.EntryStatus.HasValue
        && p.BatchIndex == null;

    /// <summary>
    /// 应用自适应分类构成（已压缩 / 仅存储）到统计卡：文件数 + 输入字节合计。
    /// 引擎只在自适应 ZIP 上报；未上报的格式保持空串 → 两张卡整卡隐藏（规则 6）。
    /// </summary>
    private void ApplyCompositionStats(ArchiveProgress p)
    {
        if (p.CompressedFiles.HasValue) _statsCompressedFiles = p.CompressedFiles.Value;
        if (p.StoreOnlyFiles.HasValue) _statsStoreOnlyFiles = p.StoreOnlyFiles.Value;
        if (p.CompressedBytes.HasValue) StatsCompressedSize = FormatUtil.FormatSize(p.CompressedBytes.Value);
        if (p.StoreOnlyBytes.HasValue) StatsStoreOnlySize = FormatUtil.FormatSize(p.StoreOnlyBytes.Value);
        StatsCompressedText = LocalizationManager.T("Progress_Stats_CompressedFiles", _statsCompressedFiles);
        StatsStoreOnlyText = LocalizationManager.T("Progress_Stats_StoreOnlyFiles", _statsStoreOnlyFiles);
        NotifyStatsProperties();
    }

    /// <summary>
    /// 是否为「纯阶段上报」：只带阶段标签、**不含任何进度信息**（引擎
    /// <c>ArchiveProgressPhaseExtensions.ReportPhase</c> 的形态）。
    /// 这类上报只应刷新状态行阶段文案，不得参与主进度 / 速度 / ETA / 字节等计算。
    /// </summary>
    private static bool IsPhaseOnlyReport(ArchiveProgress p) =>
        p.PercentComplete == 0
        && p.ProcessedFiles == 0
        && p.ProcessedBytes == 0
        && !p.EntryStatus.HasValue
        && p.BatchIndex == null
        && string.IsNullOrEmpty(p.EntryKey)
        // 带当前文件名 / 文件大小 / 文件进度的上报不算「纯阶段上报」：
        // 引擎首个 0% 但已能显示文件名的上报必须继续走常规处理，否则文件名被丢弃
        //（详细面板「当前文件」行与简约面板都依赖它）。
        && string.IsNullOrEmpty(p.CurrentFile)
        && p.FileTotalBytes == 0
        && p.FilePercentComplete == null
        // 自适应分类结果（已压缩 / 仅存储）也是有效数据：只带分类计数的上报必须走常规处理
        && p.CompressedFiles == null
        && p.StoreOnlyFiles == null
        // 冲突统计累计（跳过 / 出错 / 已覆盖）同样是有效数据：压缩侧可能只带这个数字上报
        && p.SkippedFiles == null
        && p.FailedFiles == null
        && p.OverwrittenFiles == null;

    /// <summary>
    /// 简约面板「当前文件」进度条取值：有逐文件百分比时用它，否则回退到总进度。
    /// </summary>
    public int SimpleFileBarValue => _hasFilePercent ? FilePercentComplete : PercentComplete;

    partial void OnPercentCompleteChanged(int value)
    {
        OnPropertyChanged(nameof(SimpleFileBarValue));
        OnPropertyChanged(nameof(LitePercentValue));
    }

    partial void OnElapsedTextChanged(string value) => OnPropertyChanged(nameof(LiteElapsedValue));

    partial void OnRemainingTextChanged(string value) => OnPropertyChanged(nameof(LiteRemainValue));


    partial void OnFilePercentCompleteChanged(int value)
    {
        OnPropertyChanged(nameof(SimpleFileBarValue));
        OnPropertyChanged(nameof(CurrentFileRatio));
        OnPropertyChanged(nameof(DetailRowRatio));
    }

    // 「存储文件」标题出现/消失时，那一行的底纹数据源在「阶段字节进度」与「文件进度」之间切换
    partial void OnShowStoreSectionHeaderChanged(bool value)
        => OnPropertyChanged(nameof(DetailRowRatio));

    /// <summary>
    /// Update all progress-bound properties from an <see cref="ArchiveProgress"/> report.
    /// Safe to call from any thread; dispatches internally.
    /// </summary>
    public void SetProgress(ArchiveProgress p)
    {
        // 终态之后到达的上报一律丢弃（终态是黏滞状态）。SetProgress 内部要切回 UI 线程，
        // worker 线程的最后几帧进度会排在 SetComplete / SetErrorSummary / Cancel 之后才执行；
        // 若照常处理就会落进下方的「计时基线兜底」RestartClock()，把已冻结的最终耗时
        // 重新从 0 计时、并清空终态统计摘要（用户实测「完成后重置计时、看不到摘要」即此）。
        // 唯一例外：ZIP 的「后置回填」压缩后字节也在末尾几帧里上报——只吸收这一项累加量，
        // 否则「压缩后大小」会因为迟到而被丢掉。
        if (_finalElapsed != null)
        {
            if (p.TotalCompressedBytes > 0)
            {
                _overallCompressedBytes = p.TotalCompressedBytes;
                if (p.TotalBytes > 0)
                    _overallTotalBytes = p.TotalBytes;
                OnPropertyChanged(nameof(HasOverallCompression));
                OnPropertyChanged(nameof(OverallCompressionText));
                NotifyCompressionStatCards();
                NotifyChannelMetaVisibility();
                RefreshCompletionStats();
            }
            return;
        }

        // 固实批量解压的冲突预解析结束后，引擎会带 ConflictPolicyLocked=true 上报一次：
        // 从这里起把「冲突时:」下拉锁掉并换提示（黏滞到下一轮 SetConflictPolicyControl）。
        if (p.ConflictPolicyLocked == true && !_conflictPolicyLocked)
        {
            _conflictPolicyLocked = true;
            OnPropertyChanged(nameof(IsConflictPolicyEnabled));
            OnPropertyChanged(nameof(ConflictPolicyTip));
        }

        // 首个上报到达 → 结束准备态（不定进度条恢复确定态）
        EndPreparing();

        // 阶段上报（引擎只在阶段边界带 Phase）：先刷状态行文案，再走常规进度处理
        if (p.Phase.HasValue)
        {
            ApplyPhase(p.Phase.Value);
            if (p.Phase.Value == ArchivePhase.Scanning)
            {
                // 统计卡「扫描」两行：已发现数量 + 已扫描大小（引擎按 100ms 节流上报，字节随扫描增长）
                _scanFoundFiles = p.TotalFiles;
                _scanScannedBytes = p.ScannedBytes ?? 0;
                ScanCountText = LocalizationManager.T("Progress_FileCount_Scanning", p.TotalFiles);
                // 数量不变时 ScanCountText 不变、不会触发 OnScanCountTextChanged，这里显式刷新第三行
                OnPropertyChanged(nameof(ScanCardCount));
                OnPropertyChanged(nameof(ScanCardSize));
            }

            // 纯阶段上报只携带阶段标签（不携带任何进度信息）→ **不得回写主进度**。
            // 否则解压末尾的「正在收尾…」会把已到 100% 的主进度打回 0%，
            // 用户看到进度条倒退（与 2026-10-13「主进度单调不减」的修复意图冲突）。
            if (IsPhaseOnlyReport(p))
                return;
        }

        // Task 6: 批次 upsert 必须在早返回【之前】——EntryStatus 上报同样携带批次身份
        // （ZipEngine.cs:3208-3220 的逐条目终态事件带 BatchIndex/BatchCount），
        // 若被下方早返回拦下，通道行的 Percent/FileRatio 会冻结在中途值。
        if (p.BatchIndex.HasValue)
            UpsertParallelBatch(p);

        // T6: 逐条目终态事件 = 独立通道，置于一切计数/节流逻辑之前，
        // 不参与百分比/速度/ETA/字节/批次计算（早返回，绝不落入下方分支）
        if (p.EntryStatus.HasValue && !string.IsNullOrEmpty(p.EntryKey))
        {
            // fileSize 末参：channel-info 的 FileTotalBytes（逐条目终态字节，供统计卡跳过/出错/已覆盖累加器）
            // compressedBytes 末参：压缩率计划的后置回填逐条目压缩后字节（仅 ZIP 压缩）
            UpdateEntryStatus(p.EntryKey,
                EntryProgressItem.MapEntryStatus(p.EntryStatus.Value), null, p.FileTotalBytes, p.EntryCompressedBytes);
            // T5: 确定性条目结果聚合（红/黄摘要段）——必须在早返回前收集，不落入速度采样路径
            CollectEntryOutcome(p.EntryKey, p.EntryStatus.Value, p.EntryFailureReason, p.EntryErrorDetail, p.EntryErrorHResult);
            return;
        }

        // 纯构成上报（只有自适应分类计数，无任何进度字段）：只刷新「已压缩 / 仅存储」统计卡。
        // 这类上报会在压缩开始前（多线程扫描完即分类）到达，若走常规流程会以 PercentComplete=0
        // 覆盖主进度，故在进度计算前独立处理并早返回。
        if (IsCompositionOnlyReport(p))
        {
            ApplyCompositionStats(p);
            return;
        }

        // 非并行报告（无 BatchIndex 且非逐条目终态）：合成/更新单条通道行（IsParallel=false），复用批次行样式。
        // 防御条件：已有并行行时不落单行（并行/非并行报告在切换瞬间可能交错）。
        if (p.BatchIndex == null && p.EntryKey == null
            && !_parallelBatchItems.Any(x => x.IsParallel))
        {
            UpsertSingleChannelRow(p);
        }

        // 操作计时基线兜底（ctor/InitBatchMode 已重置，此处防漏）。
        // 注意：绝不能带 `_finalElapsed != null` 条件 —— 终态后仍会有迟到上报（见方法开头注释），
        // 那样会把冻结的最终耗时重置为 0 并清空摘要。新操作重置走 BeginPreparing / InitBatchMode。
        if (_opStartUtc == default)
            RestartClock();

        // 路径/文件名分离（剥引擎前缀 + '/' 拆分 → 目录行/文件名行两行显示）
        if (!string.IsNullOrEmpty(p.CurrentFile))
        {
            var (dir, name) = ProgressDisplayCalculator.SplitFilePath(p.CurrentFile);
            DirName = dir;
            FileName = name;

            // T6: 当前文件 → Active 行推导（列表模式 ⏳n%）：
            // 按 Path.GetFileName 匹配条目行，同一时刻至多一行 Active
            ActivateEntryByName(System.IO.Path.GetFileName(p.CurrentFile), p.FilePercentComplete);
        }

        // 总进度：批次模式用加权公式（与旧实现数学等价），非批次 = 引擎百分比
        if (_isBatchMode && _batchItems != null && _batchItems.Count > 1)
        {
            double overall = ProgressDisplayCalculator.ComputeOverallPercent(
                Math.Max(_currentBatchIndex, 0), p.PercentComplete, _batchItems.Count);
            PercentComplete = (int)Math.Clamp(overall, 0, 100);
        }
        else
        {
            PercentComplete = (int)Math.Clamp(p.PercentComplete, 0, 100);
        }
        if (p.FilePercentComplete.HasValue)
        {
            FilePercentComplete = (int)Math.Clamp(p.FilePercentComplete.Value, 0, 100);
            _hasFilePercent = true;
        }
        else
        {
            // 未携带逐文件百分比（如 7z mt=on 路径）→ 标记未知，简约面板条回退到总进度
            _hasFilePercent = false;
        }
        OnPropertyChanged(nameof(SimpleFileBarValue));

        // 详细面板「当前文件」行右侧信息：
        // 合并/写入阶段（Finalizing）显示合并字节的「已写 / 总量」，其余阶段显示当前文件大小。
        if (_activePhase == ArchivePhase.Finalizing && p.BatchTotalBytes > 0)
        {
            DetailFileInfoText = $"{FormatUtil.FormatSize(p.BatchProcessedBytes)} / {FormatUtil.FormatSize(p.BatchTotalBytes)}";
            // 该阶段即「写出仅存储文件」：顶部通道行不再变化，下方换成「存储文件」小标题 + 该行
            ShowStoreSectionHeader = true;
            // 底纹改用整个存储阶段的字节进度（按单文件进度算会 0→100 跳、看起来不动）
            _storePhaseDoneBytes = Math.Min(p.BatchProcessedBytes, p.BatchTotalBytes);
            _storePhaseTotalBytes = p.BatchTotalBytes;
            OnPropertyChanged(nameof(DetailRowRatio));
        }
        else if (p.FileTotalBytes > 0)
        {
            DetailFileInfoText = FormatUtil.FormatSize(p.FileTotalBytes);
        }

        // 文件计数 + 统计卡「压缩包」（"压缩包 2/5"）：批次按档案推进，单档固定 1/1
        if (_isBatchMode && _batchItems != null && _batchItems.Count > 0)
        {
            int current = _currentBatchIndex >= 0
                ? Math.Min(_currentBatchIndex + 1, _batchItems.Count)
                : Math.Min((int)p.PercentComplete / 100 * _batchItems.Count, _batchItems.Count);
            if (current < 1) current = 1;
            UpdateFileCountText(current, _batchItems.Count, isBatch: true);
        }
        else
        {
            UpdateFileCountText(1, 1, isBatch: false);
        }

        // 速度采样（EMA 平滑；tracker 内置 100ms 节流）→ 速度文案
        double speed = _speedTracker.RecordSample(p.ProcessedBytes, DateTime.UtcNow);
        if (speed > 0)
        {
            _lastSpeedBytesPerSec = speed;
            SpeedText = LocalizationManager.T("Progress_Stats_Speed", FormatUtil.FormatSize((long)speed));
        }

        // ETA → 剩余时间（速度无效/总字节未知时清空）
        double? eta = _speedTracker.ComputeEtaSeconds(
            _speedTracker.ProcessedInArchive(p.ProcessedBytes), p.TotalBytes);
        _lastEtaSeconds = eta;
        RemainingText = eta.HasValue
            ? LocalizationManager.T("Progress_Time_Remaining",
                ProgressDisplayCalculator.FormatDuration(TimeSpan.FromSeconds(eta.Value)))
            : string.Empty;

        // 「暂存」统计卡：7z solid 批量解压「解码段 → 移动段」两段式专用。
        // 解码段只往暂存目录写、ProcessedFiles 恒为 0，这张卡是该阶段唯一会动的数字；
        // 引擎不带该字段（其它所有路径）时保持 0 → 整卡隐藏，不影响既有卡片行。
        if (p.StagedFiles.HasValue)
        {
            var staged = p.StagedFiles.Value;
            var stagedBytes = p.StagedBytes ?? 0;
            if (staged != _statsStaged || stagedBytes != _statsStagedBytes)
            {
                _statsStaged = staged;
                _statsStagedBytes = stagedBytes;
                OnPropertyChanged(nameof(HasStatsStaged));
                OnPropertyChanged(nameof(StatsStagedCount));
                OnPropertyChanged(nameof(StatsStagedSize));
            }
        }

        // 冲突统计：解压由 ConflictStatsCounter 在冲突解析处累计，压缩由
        // ReadErrorHandler 预检 / 逐文件重试耗尽 / 追加包冲突跳过累计（issue #81 收尾），
        // 两边都通过 ArchiveProgress.ApplyTo 带出真实条数。
        if (p.SkippedFiles.HasValue || p.FailedFiles.HasValue || p.OverwrittenFiles.HasValue)
        {
            if (!_hasConflictStats)
            {
                _hasConflictStats = true;
                OnPropertyChanged(nameof(HasConflictStats));
            }
        }
        if (p.SkippedFiles.HasValue)
        {
            _statsSkipped = p.SkippedFiles.Value;
            StatsSkippedText = LocalizationManager.T("Progress_Stats_Skipped", _statsSkipped);
        }
        if (p.FailedFiles.HasValue)
        {
            _statsFailed = p.FailedFiles.Value;
            StatsFailedText = LocalizationManager.T("Progress_Stats_Failed", _statsFailed);
        }
        if (p.OverwrittenFiles.HasValue)
        {
            _statsOverwritten = p.OverwrittenFiles.Value;
            StatsOverwrittenText = LocalizationManager.T("Progress_Stats_Overwritten", _statsOverwritten);
        }

        // 包级产物去向（压缩流程专有）：与上面三个条目级字段**互不影响**，
        // 同一帧报告里两组都可能带值（一个包被跳过 + 包内若干文件读不出）。
        bool archivesChanged = false;
        if (p.SkippedArchives.HasValue && p.SkippedArchives.Value != _statsSkippedArchives)
        {
            _statsSkippedArchives = p.SkippedArchives.Value;
            archivesChanged = true;
        }
        if (p.FailedArchives.HasValue && p.FailedArchives.Value != _statsFailedArchives)
        {
            _statsFailedArchives = p.FailedArchives.Value;
            archivesChanged = true;
        }
        if (p.OverwrittenArchives.HasValue && p.OverwrittenArchives.Value != _statsOverwrittenArchives)
        {
            _statsOverwrittenArchives = p.OverwrittenArchives.Value;
            archivesChanged = true;
        }
        if (p.AddedArchives.HasValue && p.AddedArchives.Value != _statsAddedArchives)
        {
            _statsAddedArchives = p.AddedArchives.Value;
            archivesChanged = true;
        }
        if (p.RenamedArchives.HasValue && p.RenamedArchives.Value != _statsRenamedArchives)
        {
            _statsRenamedArchives = p.RenamedArchives.Value;
            archivesChanged = true;
        }
        if (archivesChanged)
        {
            OnPropertyChanged(nameof(StatsSkippedArchivesCount));
            OnPropertyChanged(nameof(StatsFailedArchivesCount));
            OnPropertyChanged(nameof(StatsOverwrittenArchivesCount));
            OnPropertyChanged(nameof(StatsAddedArchivesCount));
            OnPropertyChanged(nameof(StatsRenamedArchivesCount));
            OnPropertyChanged(nameof(StatsSkippedArchivesValue));
            OnPropertyChanged(nameof(StatsFailedArchivesValue));
            OnPropertyChanged(nameof(StatsOverwrittenArchivesValue));
            OnPropertyChanged(nameof(StatsAddedArchivesValue));
            OnPropertyChanged(nameof(StatsRenamedArchivesValue));
            // 事件型三张卡的显隐跟着数值走
            OnPropertyChanged(nameof(ShowOverwrittenArchivesCard));
            OnPropertyChanged(nameof(ShowAddedArchivesCard));
            OnPropertyChanged(nameof(ShowRenamedArchivesCard));
        }
        // 已处理：仅引擎上报 TotalFiles 时更新（兼容重载 TotalFiles=0 不得清零）；
        // 卡值/格式化参数用 N/M 分子分母（如 "60/100"）
        if (p.TotalFiles > 0)
        {
            _statsProcessed = p.ProcessedFiles;
            _statsTotalFiles = p.TotalFiles;
            StatsProcessedText = LocalizationManager.T("Progress_Stats_Processed", $"{_statsProcessed}/{_statsTotalFiles}");
            StatsTotalCount = _statsTotalFiles.ToString();
            // 并卡后文件数搬进矮条：分母变了「共 N 个文件」与它的显隐都要重算
            OnPropertyChanged(nameof(ShowFooterTotalFiles));
            OnPropertyChanged(nameof(FooterTotalFilesText));
        }

        // 总大小：仅引擎上报 TotalBytes 时更新（只写不清——未上报的引擎保持空串，Rule 6 隐藏）
        if (p.TotalBytes > 0)
        {
            var sizeText = FormatUtil.FormatSize(p.TotalBytes);
            StatsTotalSizeValue = sizeText;
            StatsTotalSizeText = LocalizationManager.T("Progress_Stats_TotalSize", sizeText);
            // 已处理字节同样「只写不清」：压缩收尾时引擎的最后一次上报（整体压缩汇总）只带
            // TotalBytes / TotalCompressedBytes，ProcessedBytes 是 0 —— 若无条件覆盖，
            // 完成态「已处理」卡第三行会从「30 MB」倒退回「0 B」（真机取证发现）。
            if (p.ProcessedBytes > 0)
                StatsProcessedSize = FormatUtil.FormatSize(p.ProcessedBytes);
            // 终态摘要用：当前压缩包总字节（批量切换时结算，见 SetCurrentBatchItem）
            _currentArchiveBytes = p.TotalBytes;
            NotifyArchiveCard();
        }

        // 自适应分类结果（构成口径）：已压缩 / 仅存储。引擎仅在「自适应 ZIP」上报，
        // 未上报的格式（7z / TAR.GZ / 加密 ZIP / 关闭自适应）保持空串 → 两张卡整卡隐藏（规则 6）。
        if (p.CompressedFiles.HasValue || p.StoreOnlyFiles.HasValue)
            ApplyCompositionStats(p);

        // 整体压缩汇总（压缩率计划）：后置回填，仅 ZIP 压缩完成时上报
        if (p.TotalCompressedBytes > 0)
        {
            _overallCompressedBytes = p.TotalCompressedBytes;
            _overallTotalBytes = p.TotalBytes;
            OnPropertyChanged(nameof(HasOverallCompression));
            OnPropertyChanged(nameof(OverallCompressionText));
            NotifyCompressionStatCards();
            NotifyChannelMetaVisibility();
        }

        // 统计卡数值集中刷新（T7：4 张卡的计数槽位）
        NotifyStatsProperties();

        // 批次模式：行级实时统计 + 当前行进度（100ms 节流）
        if (_isBatchMode && _currentBatchIndex >= 0 && _batchItems != null &&
            _currentBatchIndex < _batchItems.Count)
        {
            UpdateBatchItemStats(p);

            var now = DateTime.UtcNow;
            // 只在「完成」或节流到期时写行百分比。此前的 `PercentComplete <= 0` 分支会把行
            // 无条件拉回 0%：引擎每包结束都会连发几条 0% 收尾帧，导致批次行底纹先退再补，
            // 视觉上像「完成后不是 100%」的抖动。0% 帧没有信息量（行初值就是 0），不再写。
            if (p.PercentComplete >= 100 || (p.PercentComplete > 0 && (now - _lastProgressUpdate) >= ProgressThrottle))
            {
                _batchItems[_currentBatchIndex].Progress = p.PercentComplete;
                _lastProgressUpdate = now;
            }

            // 终值兜底：末档案不触发 SetCurrentBatchItem 切换，>=100 立即写行统计+摘要
            if (p.PercentComplete >= 100)
            {
                var row = _batchItems[_currentBatchIndex];
                if (row.TotalFiles > 0)
                    row.SummaryText = BuildStatsSummaryText(
                        row.ProcessedFiles, row.SkippedFiles, row.FailedFiles, row.OverwrittenFiles);
            }
        }
    }

    /// <summary>把当前档案的统计写入当前批次行（行级实时统计；SetProgress 批次分支调用）。</summary>
    private void UpdateBatchItemStats(ArchiveProgress p)
    {
        if (_batchItems == null || _currentBatchIndex < 0 || _currentBatchIndex >= _batchItems.Count)
            return;
        var row = _batchItems[_currentBatchIndex];
        if (p.SkippedFiles.HasValue) row.SkippedFiles = p.SkippedFiles.Value;
        if (p.FailedFiles.HasValue) row.FailedFiles = p.FailedFiles.Value;
        if (p.OverwrittenFiles.HasValue) row.OverwrittenFiles = p.OverwrittenFiles.Value;
        if (p.TotalFiles > 0)
        {
            row.TotalFiles = p.TotalFiles;
            row.ProcessedFiles = p.ProcessedFiles;
        }

        // 更新详细状态信息（用于批处理列表第 4 列显示）
        if (p.FileTotalBytes > 0) row.FileTotalBytes = p.FileTotalBytes;
        if (p.BatchProcessedBytes > 0) row.BatchProcessedBytes = p.BatchProcessedBytes;
        if (p.BatchTotalBytes > 0) row.BatchTotalBytes = p.BatchTotalBytes;
        if (p.CompressionRatio.HasValue) row.CompressionRatio = p.CompressionRatio;
        if (p.BatchPercentComplete.HasValue) row.BatchPercentComplete = p.BatchPercentComplete;
        if (p.FilePercentComplete.HasValue) row.FilePercentComplete = p.FilePercentComplete;

        // 计算并更新详细状态文本
        row.StatusDetailText = BuildBatchStatusDetailText(row, p);
    }

    /// <summary>构建批处理行的详细状态文本（主状态旁显示的详细信息）。</summary>
    private string BuildBatchStatusDetailText(BatchItem row, ArchiveProgress p)
    {
        var status = row.Status;

        if (status == BatchItemStatus.Completed)
        {
            // 已完成：显示总大小 + 压缩比（如 "132.64 MB (92%)"）
            var sizeText = row.FileTotalBytes > 0 ? FormatUtil.FormatSize(row.FileTotalBytes) : "—";
            if (row.CompressionRatio.HasValue)
            {
                return $"{sizeText} ({row.CompressionRatio.Value:0.#}%)";
            }
            return sizeText;
        }
        else if (status == BatchItemStatus.InProgress)
        {
            // 进行中：显示进度 + 速度 + 剩余时间（如 "67.3% · 89.4 MB/s · 剩余 00:00:12"）
            var parts = new List<string>();

            // 进度百分比
            var percent = p.BatchPercentComplete ?? p.PercentComplete;
            if (percent > 0)
                parts.Add($"{percent:0.#}%");

            // 速度（从 EMA 速度追踪器获取）
            var speed = _speedTracker.CurrentSpeedBytesPerSec;
            if (speed > 0)
                parts.Add($"{FormatUtil.FormatSize((long)speed)}/s");

            // 剩余时间（基于当前档案的已处理/总字节计算 ETA）
            var processedInArchive = _speedTracker.ProcessedInArchive(p.BatchProcessedBytes > 0 ? p.BatchProcessedBytes : p.ProcessedFiles);
            var totalInArchive = p.BatchTotalBytes > 0 ? p.BatchTotalBytes : p.FileTotalBytes;
            var eta = _speedTracker.ComputeEtaSeconds(processedInArchive, totalInArchive);
            if (eta.HasValue && eta.Value > 0)
                parts.Add($"剩余 {ProgressDisplayCalculator.FormatDuration(TimeSpan.FromSeconds(eta.Value))}");

            return parts.Count > 0 ? string.Join(" · ", parts) : "—";
        }
        else if (status == BatchItemStatus.Failed)
        {
            // 失败：显示错误信息（由 ErrorMessage 单独绑定，这里返回空或简略文本）
            return "—";
        }
        else if (status == BatchItemStatus.Skipped)
        {
            // 跳过
            return "—";
        }
        else // Pending
        {
            return "—";
        }
    }

    /// <summary>并行批次行 upsert（BatchIndex 0-based → Index=BatchIndex+1；补洞创建，Percent/DetailText 消费批级字段）。</summary>
    private void UpsertParallelBatch(ArchiveProgress p)
    {
        // 记录并行组数：用于详细面板「压缩通道 · N 组并行」小标题（引擎只给 BatchIndex，不给总数）
        if (p.BatchIndex!.Value + 1 > _channelGroupCount)
        {
            _channelGroupCount = p.BatchIndex.Value + 1;
            UpdateChannelHeaderText();
        }

        // 压缩流程的「并行度」= 实际并行分组数（引擎按 CPU 核数决定，可能与设置里的值不同）。
        // 此前只有解压经 ExtractFlow.SetParallelDegree 赋值，压缩即使开了多线程也从不显示并行度。
        // 解压流程的并行度由外部显式设置，这里不覆盖（IsCompressFlow 为 false 时跳过）。
        if (IsCompressFlow && _channelGroupCount >= 2 && ParallelDegree != _channelGroupCount)
            ParallelDegree = _channelGroupCount;

        // 首个并行批次上报到达前，非批次上报（解压大包预测试状态 / 压缩收集阶段）已合成一条
        // IsParallel=false 单行并占据集合索引 0。IsParallel 是 init 只读，若不清掉，batch 0 会写进
        // 这条非并行行 → XAML 里批次底纹（进度条）、序号、N% 均绑 IsVisible=IsParallel → 第一行
        // 永久无进度条（看似恒 0），且补洞创建使其余行序号从 2 起。故首个并行上报先清空残留单行。
        RemoveSingleChannelRows();

        int idx = p.BatchIndex!.Value;
        while (_parallelBatchItems.Count <= idx)
            _parallelBatchItems.Add(new ParallelBatchProgressItem { Index = _parallelBatchItems.Count + 1, IsParallel = true });

        var row = _parallelBatchItems[idx];
        var percent = Math.Clamp(p.BatchPercentComplete ?? p.PercentComplete, 0, 100);
        // 已完成的行不再回退：收尾帧可能带更低的百分比或新的文件名，会把「通道已完成」改回文件名
        if (row.Percent >= 100 && percent < 100)
            return;
        row.Percent = percent;
        row.BatchRatio = Math.Clamp(row.Percent / 100.0, 0.0, 1.0);   // 右区批次底纹
        // Task 6: 当前文件字节进度 0..1 → 驱动文件名格底纹宽度（MultiBinding）
        row.FileRatio = Math.Clamp((p.FilePercentComplete ?? 0) / 100.0, 0.0, 1.0);
        // T6: 详细模式行显示批次当前文件名（未上报时保持上次值）
        row.CurrentFile = p.CurrentFile ?? row.CurrentFile;
        // 左区：目录（中间省略）+ 文件名（恒完整）+ 文件大小
        var (dir, name) = ProgressDisplayCalculator.SplitFilePath(row.CurrentFile);
        row.DirectoryText = ProgressDisplayCalculator.MiddleEllipsis(dir);
        row.FileNameText = name;
        row.FileSizeText = p.FileTotalBytes > 0 ? FormatUtil.FormatSize(p.FileTotalBytes) : string.Empty;
        // 右区：合并百分比（进度优先，文件个数括注；任一 null 退化仅百分比，P5）
        row.PctDetailText = p.BatchProcessedFiles.HasValue && p.BatchTotalFiles.HasValue
            ? $"{Math.Round(row.Percent)}% ({p.BatchProcessedFiles.Value}/{p.BatchTotalFiles.Value})"
            : (row.Percent > 0 ? $"{Math.Round(row.Percent)}%" : string.Empty);
        // 右区：信息列（字节进度 · 压缩率）+ ToolTip
        row.InfoText = BuildInfoText(p);
        row.TooltipText = BuildTooltipText(p);
        // T7: 状态色随完成度切换（BrushResourceConverter 消费 StatusBrushName → 批次进度条前景）
        row.StatusBrushName = row.Percent >= 100 ? "ThemeStatusSuccessBrush" : "ThemeProgressFillBrush";
        if (p.BatchProcessedFiles.HasValue && p.BatchTotalFiles.HasValue)
        {
            // 记下计数：终态收尾时据此把右区重建成「100% (n/n)」（见 FinalizeChannelRows）
            row.ProcessedFiles = p.BatchProcessedFiles.Value;
            row.TotalFiles = p.BatchTotalFiles.Value;
            row.DetailText = LocalizationManager.T("Progress_Batch_FilesProgress",
                p.BatchProcessedFiles.Value, p.BatchTotalFiles.Value);
        }
        // 本组到 100% 就地收尾这一行（引擎每组结束时补一条 100% 帧）——不必等整包结束，
        // 否则所有通道行会「一起完成」，看起来像卡住。
        if (row.Percent >= 100)
            MarkChannelRowComplete(row);
    }

    /// <summary>
    /// 操作成功结束时兜底收尾详细面板的通道行（正常情况下每组结束时已各自收尾，见
    /// <see cref="MarkChannelRowComplete"/>）：把仍停在中途的行一并置满。
    /// 失败 / 取消不走这里（保留各行停住的位置，方便判断卡在哪一组）。
    /// </summary>
    private void FinalizeChannelRows()
    {
        foreach (var row in _parallelBatchItems)
            MarkChannelRowComplete(row);

        // 「存储文件」分区标题只属于写出阶段，终态不再显示（下面那行会显示「已完成」）
        ShowStoreSectionHeader = false;
    }

    /// <summary>
    /// 把一条通道行标记为完成：100% / 底纹铺满 / 成功色，左区由文件名改显示「通道已完成」。
    /// 由两处调用：① <see cref="UpsertParallelBatch"/> 里本组到 100% 时立即收尾自己那一行
    /// （引擎每组结束会补一条 100% 帧）；② <see cref="FinalizeChannelRows"/> 整包结束时兜底。
    /// 非并行合成单行（<c>IsParallel == false</c>）不动右区百分比 —— 对它无意义（规则 6）。
    /// </summary>
    private void MarkChannelRowComplete(ParallelBatchProgressItem row)
    {
        row.Percent = 100;
        row.BatchRatio = 1.0;
        row.FileRatio = 1.0;
        row.StatusBrushName = "ThemeStatusSuccessBrush";
        if (row.IsParallel)
        {
            row.PctDetailText = row.ProcessedFiles >= 0 && row.TotalFiles >= 0
                ? $"100% ({row.ProcessedFiles}/{row.TotalFiles})"
                : "100%";
        }

        // 完成后没有「当前文件」：左区改显示「通道已完成」，避免停留在最后一个文件名
        row.CurrentFile = string.Empty;
        row.DirectoryText = string.Empty;
        row.FileNameText = LocalizationManager.T("Progress_Channel_Done");
        row.FileSizeText = string.Empty;
    }

    /// <summary>
    /// 复位详细面板的分区状态：并行组数归零、「存储文件」小标题隐藏
    /// （新批次 / 新档案不得继承上一轮的通道数与写出阶段标记）。
    /// </summary>
    private void ResetChannelSectionState()
    {
        _channelGroupCount = 0;
        ShowStoreSectionHeader = false;
        _storePhaseDoneBytes = 0;
        _storePhaseTotalBytes = 0;
        OnPropertyChanged(nameof(DetailRowRatio));
        UpdateChannelHeaderText();
    }

    /// <summary>
    /// 刷新详细面板「压缩通道」小标题：组数已知（≥2）时附「N 组并行」，否则只显示标题。
    /// </summary>
    private void UpdateChannelHeaderText()
    {
        var title = LocalizationManager.T("Progress_Section_CompressChannels");
        CompressChannelsHeaderText = _channelGroupCount > 1
            ? $"{title} · {LocalizationManager.T("Progress_Section_CompressChannelsGroups", _channelGroupCount)}"
            : title;
    }

    /// <summary>移除残留的非并行单行（并行批次接管详细面板时调用，保证 batch 索引与行索引对齐）。
    /// UpsertSingleChannelRow 仅在「集合内没有任何并行行」时创建单行，故此处移除不会打乱已建批次行。</summary>
    private void RemoveSingleChannelRows()
    {
        for (int i = _parallelBatchItems.Count - 1; i >= 0; i--)
        {
            if (!_parallelBatchItems[i].IsParallel)
                _parallelBatchItems.RemoveAt(i);
        }
    }

    /// <summary>非并行单行 upsert：集合恒保持至多 1 条 IsParallel=false 的行（复用批次行样式，D2/D8）。</summary>
    private void UpsertSingleChannelRow(ArchiveProgress p)
    {
        var existing = _parallelBatchItems.FirstOrDefault(x => !x.IsParallel);
        if (existing == null)
        {
            existing = new ParallelBatchProgressItem { IsParallel = false };
            _parallelBatchItems.Add(existing);
        }
        existing.Percent = Math.Clamp(p.PercentComplete, 0, 100);
        // 单行不填充 BatchRatio/PctDetailText：批次底纹与合并百分比与底部总进度重复（2026-10-10 修订，D2/D8/D10），
        // 右区仅信息列（压缩率全窗口唯一出处）；信息列为空时 ShowRightRegion=false 整右区隐藏。
        existing.FileRatio = Math.Clamp((p.FilePercentComplete ?? 0) / 100.0, 0.0, 1.0);  // 左区文件底纹
        existing.CurrentFile = string.IsNullOrEmpty(p.CurrentFile) ? existing.CurrentFile : p.CurrentFile;
        var (dir, name) = ProgressDisplayCalculator.SplitFilePath(existing.CurrentFile);
        existing.DirectoryText = ProgressDisplayCalculator.MiddleEllipsis(dir);
        existing.FileNameText = name;
        existing.FileSizeText = p.FileTotalBytes > 0 ? FormatUtil.FormatSize(p.FileTotalBytes) : string.Empty;
        existing.InfoText = BuildInfoText(p);   // 右区：字节进度 + 压缩率
        existing.TooltipText = BuildTooltipText(p); // 右区 ToolTip
    }

    /// <summary>右区信息列：字节进度 · 压缩率（缺段省略，规则 6）。</summary>
    private static string BuildInfoText(ArchiveProgress p)
    {
        var parts = new List<string>();
        if (p.BatchTotalBytes > 0)
            parts.Add($"{FormatUtil.FormatSize(p.BatchProcessedBytes)}/{FormatUtil.FormatSize(p.BatchTotalBytes)}");
        if (p.CompressionRatio is { } r) parts.Add($"{r:0.#}%");
        return string.Join(" · ", parts);
    }

    /// <summary>右区 ToolTip：进度 / 字节 / 压缩率（缺段省略行，规则 6）。</summary>
    private static string BuildTooltipText(ArchiveProgress p)
    {
        var lines = new List<string>
        {
            $"{LocalizationManager.T("Progress_Tooltip_Progress")}: {Math.Round(p.PercentComplete)}%",
        };
        if (p.BatchTotalBytes > 0)
            lines.Add($"{LocalizationManager.T("Progress_Tooltip_Bytes")}: {FormatUtil.FormatSize(p.BatchProcessedBytes)}/{FormatUtil.FormatSize(p.BatchTotalBytes)}");
        if (p.CompressionRatio is { } r)
            lines.Add($"{LocalizationManager.T("Progress_Tooltip_Ratio")}: {r:0.#}%");
        return string.Join("\n", lines);
    }

    // ════════════════════════════════════════════
    //  T6: 逐条目行（EntryItems）播种 / upsert / Active 推导
    // ════════════════════════════════════════════

    /// <summary>
    /// 播种条目行（D7）：清空后按传入顺序建行，全部落 <see cref="EntryRowState.Pending"/>。
    /// 未播种的路径由 <see cref="UpdateEntryStatus"/> 的 upsert 兜底（渐进模式）。
    /// </summary>
    public void SeedEntryItems(IReadOnlyList<(string Key, string Name, long Size)> items)
    {
        ClearEntryItems();
        foreach (var (key, name, size) in items)
        {
            var row = new EntryProgressItem
            {
                EntryKey = key,
                Name = name,
                Size = size,
                State = EntryRowState.Pending,
                // T9: 播种行的等待文案（本地化；Rule 13 禁止硬编码）
                StatusText = LocalizationManager.T("Progress_Entry_Pending"),
            };
            _entryItems.Add(row);
            // 分隔符归一化（\→/）：压缩侧 FileScanner 产出的键含反斜杠，而引擎 ZIP 条目键为正斜杠，
            // 归一化后两种来源命中同一行（防后置回填/终态事件新建重复行）。
            _entryIndex[ArchivePath.Normalize(key)] = row;
        }
        // 播种不改变既有行的状态，但新行要进投影（过滤档位可能是「全部」以外）
        RebuildEntryView();
        OnPropertyChanged(nameof(ListAllCountText));
    }

    /// <summary>清空条目行、key 索引与终态字节累加器（新批次/新操作前调用，三者必须同步清）。</summary>
    public void ClearEntryItems()
    {
        _entryItems.Clear();
        _entryIndex.Clear();
        _entryViewItems.Clear();
        OnPropertyChanged(nameof(HasFilteredOutAll));
        OnPropertyChanged(nameof(ListAllCountText));
        _statsSkippedBytes = 0;
        _statsFailedBytes = 0;
        _statsOverwrittenBytes = 0;
        _statsCompleted = 0;
        _statsCompletedBytes = 0;
        StatsSkippedSize = "—";
        StatsFailedSize = "—";
        StatsOverwrittenSize = "—";
        OnPropertyChanged(nameof(StatsCompletedCount));
        OnPropertyChanged(nameof(StatsCompletedSize));
        // 压缩率计划：整体压缩汇总随条目行一起清空
        _overallCompressedBytes = 0;
        _overallTotalBytes = 0;
        OnPropertyChanged(nameof(HasOverallCompression));
        OnPropertyChanged(nameof(OverallCompressionText));
        NotifyCompressionStatCards();
        NotifyChannelMetaVisibility();
        // T5: 新批次/新操作不得继承上一操作的失败/跳过聚合（红黄摘要段、整包错误一并清空）
        ClearEntryOutcomes();
    }

    /// <summary>
    /// 按 EntryKey upsert 条目行：命中则更新状态（及可选进度），未命中则新建行
    /// （未播种路径的兜底，兼容 TAR/GZ 渐进模式 D7）。
    /// 查找走 <c>_entryIndex</c> 字典 O(1)——100k 条目线性扫描为 O(n²)，不可接受。
    /// </summary>
    public void UpdateEntryStatus(string entryKey, EntryRowState state, double? percent, long? fileSize = null, long? compressedBytes = null)
    {
        var lookupKey = ArchivePath.Normalize(entryKey);   // 分隔符归一化，与 SeedEntryItems 一致
        if (!_entryIndex.TryGetValue(lookupKey, out var row))
        {
            row = new EntryProgressItem
            {
                EntryKey = entryKey,
                Name = System.IO.Path.GetFileName(entryKey),
                State = EntryRowState.Pending,
            };
            _entryItems.Add(row);
            _entryIndex[lookupKey] = row;
        }

        // 终态字节累加（D4）：同终态重复上报只计一次（检查旧状态）；
        // 字节来源 = fileSize 事件值（前向兼容 FileTotalBytes，非空且 >0）↘ 播种行 Size 回退
        if (state is EntryRowState.Completed or EntryRowState.Skipped
                or EntryRowState.Failed or EntryRowState.Overwritten
            && row.State != state)
        {
            var size = fileSize is > 0 ? fileSize.Value : row.Size;
            // 「已完成」按条数计入过滤卡，0 字节条目也必须计；其余三类只为卡片第三行累加字节（0 字节保持 "—"）。
            if (state == EntryRowState.Completed || size > 0)
                AccumulateTerminalBytes(state, size);
        }

        // 压缩率计划：后置回填的逐条目压缩后字节（仅 ZIP 压缩完成；0/空不覆盖既有值）
        if (compressedBytes is > 0)
            row.CompressedSize = compressedBytes.Value;

        row.State = state;
        // 过滤只认 State：状态变化后决定这行该不该留在投影里（Percent 变化不入此路径）
        SyncEntryViewRow(row);
        // T9: 行内状态文案（本地化）；Active 返回 null 不赋值——视图层改显 PercentText
        string? statusText = ResolveEntryStatusText(state);
        if (statusText != null)
            row.StatusText = statusText;
        if (percent.HasValue)
            row.Percent = percent.Value;
    }

    /// <summary>按终态类别累加字节并刷新对应统计卡行 3（0 字节保持 "—"：未知不装真，D2 注 2）。</summary>
    private void AccumulateTerminalBytes(EntryRowState state, long size)
    {
        switch (state)
        {
            case EntryRowState.Skipped:
                _statsSkippedBytes += size;
                StatsSkippedSize = FormatUtil.FormatSize(_statsSkippedBytes);
                break;
            case EntryRowState.Failed:
                _statsFailedBytes += size;
                StatsFailedSize = FormatUtil.FormatSize(_statsFailedBytes);
                break;
            case EntryRowState.Overwritten:
                _statsOverwrittenBytes += size;
                StatsOverwrittenSize = FormatUtil.FormatSize(_statsOverwrittenBytes);
                break;
            case EntryRowState.Completed:
                _statsCompleted++;
                if (size > 0)
                    _statsCompletedBytes += size;
                OnPropertyChanged(nameof(StatsCompletedCount));
                OnPropertyChanged(nameof(StatsCompletedSize));
                break;
        }
    }

    /// <summary>
    /// 行状态 → 已本地化的行内状态文案（Rule 13：禁止硬编码用户可见字符串）。
    /// <see cref="EntryRowState.Active"/> 返回 null：进行中行由视图层显示
    /// <see cref="EntryProgressItem.PercentText"/>，此处保留既有 <see cref="EntryProgressItem.StatusText"/> 不动。
    /// </summary>
    private static string? ResolveEntryStatusText(EntryRowState state) => state switch
    {
        EntryRowState.Pending   => LocalizationManager.T("Progress_Entry_Pending"),
        EntryRowState.Completed => LocalizationManager.T("Progress_Entry_Completed"),
        EntryRowState.Skipped   => LocalizationManager.T("Progress_Entry_Skipped"),
        EntryRowState.Failed    => LocalizationManager.T("Progress_Entry_Failed"),
        EntryRowState.Overwritten => LocalizationManager.T("Progress_Entry_Overwritten"),
        // Active（及未来新增成员）：不覆盖视图层选择的显示
        _ => null,
    };

    /// <summary>
    /// 「当前文件 → Active 行」推导（列表模式 ⏳n%）：按文件名匹配条目行并置 Active、写入当前文件百分比。
    /// 不变式：同一时刻至多一行 Active——原 Active 行若非本次命中，回落为 Completed（终态行不动）。
    /// </summary>
    private void ActivateEntryByName(string fileName, double? percent)
    {
        if (_entryItems.Count == 0 || string.IsNullOrEmpty(fileName))
            return;

        EntryProgressItem? target = null;
        EntryProgressItem? previousActive = null;
        foreach (var row in _entryItems)
        {
            if (target == null && string.Equals(row.Name, fileName, StringComparison.Ordinal))
                target = row;
            if (row.IsActive)
                previousActive = row;
        }

        if (target == null)
            return;
        if (previousActive != null && !ReferenceEquals(previousActive, target))
        {
            // 此处直接改 State（不走 UpdateEntryStatus），「已完成」累加必须单独补一次，
            // 否则过滤卡永远比真实完成数少一条（最后一个活跃行停在 Active）。
            var finishedSize = previousActive.Size;
            previousActive.State = EntryRowState.Completed;
            SyncEntryViewRow(previousActive);
            AccumulateTerminalBytes(EntryRowState.Completed, finishedSize);
        }
        target.State = EntryRowState.Active;
        SyncEntryViewRow(target);
        if (percent.HasValue)
            target.Percent = percent.Value;
    }

    /// <summary>拼批次行摘要文案（已处理恒显示，跳过/出错/已覆盖 &gt;0 才追加；全走本地化）。</summary>
    private static string BuildStatsSummaryText(long processed, long skipped, long failed, long overwritten)
    {
        var parts = new List<string> { LocalizationManager.T("Progress_Stats_Processed", processed) };
        if (skipped > 0) parts.Add(LocalizationManager.T("Progress_Stats_Skipped", skipped));
        if (failed > 0) parts.Add(LocalizationManager.T("Progress_Stats_Failed", failed));
        if (overwritten > 0) parts.Add(LocalizationManager.T("Progress_Stats_Overwritten", overwritten));
        return string.Join(" ", parts);
    }

    /// <summary>模态弹窗（冲突/密码）弹出：已用时间开始冻结。均在 UI 线程调用，无需加锁。</summary>
    public void BeginModalFreeze()
    {
        _modalFreezeCount++;
        UpdateClockFreezeState();
    }

    /// <summary>模态弹窗关闭：解除冻结（若此时仍处于暂停态，冻结由 IsPaused 延续）。</summary>
    public void EndModalFreeze()
    {
        if (_modalFreezeCount > 0) _modalFreezeCount--;
        UpdateClockFreezeState();
    }

    /// <summary>
    /// 冻结状态机：冻结条件 = 暂停 或 有未结算的模态弹窗。
    /// 进入冻结记起点，退出冻结把本段时长累加进 <see cref="_clockFrozenTotal"/>。
    /// </summary>
    private void UpdateClockFreezeState()
    {
        bool shouldFreeze = IsPaused || _modalFreezeCount > 0;
        if (shouldFreeze && _clockFrozenSinceUtc == null)
        {
            _clockFrozenSinceUtc = DateTime.UtcNow;
        }
        else if (!shouldFreeze && _clockFrozenSinceUtc is { } frozenSince)
        {
            _clockFrozenTotal += DateTime.UtcNow - frozenSince;
            _clockFrozenSinceUtc = null;
        }
    }

    /// <summary>
    /// 新操作起点：重设计时基线，并清空终态冻结值与统计摘要
    /// （同一 VM 被下一次操重复用时必须调用，否则会把上一次的终态摘要带过去）。
    /// </summary>
    private void RestartClock()
    {
        _opStartUtc = DateTime.UtcNow;
        _finalElapsed = null;
        _finishedArchiveBytes = 0;
        _currentArchiveBytes = 0;
        NotifyArchiveCard();
        CompletionArchivesText = string.Empty;
        CompletionSpeedText = string.Empty;
        CompletionCompressedText = string.Empty;
    }

    /// <summary>刷新"已用时"文本（code-behind DispatcherTimer 每 1s 调用；未开始时跳过）。
    /// 冻结期间（暂停/模态弹窗）不计入已用时间；**终态后恒显示冻结的最终耗时**（计时器继续 tick 也不会增长）。</summary>
    public void RefreshTimeDisplay()
    {
        // 终态：显示冻结值并直接返回（幂等，多次 tick 结果一致）
        if (_finalElapsed is { } finalElapsed)
        {
            ElapsedText = LocalizationManager.T("Progress_Time_Elapsed",
                ProgressDisplayCalculator.FormatDuration(finalElapsed));
            return;
        }
        if (_opStartUtc == default) return;
        var now = DateTime.UtcNow;
        var elapsed = now - _opStartUtc - _clockFrozenTotal;
        if (_clockFrozenSinceUtc is { } frozenSince)
            elapsed -= now - frozenSince;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        ElapsedText = LocalizationManager.T("Progress_Time_Elapsed",
            ProgressDisplayCalculator.FormatDuration(elapsed));
    }

    /// <summary>
    /// 进入终态：冻结最终耗时并重建终态汇总（完成/失败/取消三条路径共用，幂等）。
    /// 冻结后 <see cref="RefreshTimeDisplay"/> 不再按现实时间重算，解决「完成后已用时间仍在走」。
    /// </summary>
    private void FreezeCompletion()
    {
        if (_finalElapsed != null)
            return; // 幂等：SetComplete → SetErrorSummary 等多次调用只认首次

        if (_opStartUtc != default)
        {
            var now = DateTime.UtcNow;
            var elapsed = now - _opStartUtc - _clockFrozenTotal;
            if (_clockFrozenSinceUtc is { } frozenSince)
                elapsed -= now - frozenSince;
            _finalElapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        }

        // 瞬时速度只在运行期有意义：终态由「平均速度」接管，通道行（段 2）的 ⚡ 与中档单行的速度随之隐藏
        SpeedText = string.Empty;

        // 剩余时间同理：终态没有「还剩多久」，只有「用了多久」。
        // 不清会把终态前最后一次采样值留在矮条右端（真机抓到的「⏳ 00:00:01」）。
        _lastEtaSeconds = null;
        RemainingText = string.Empty;

        // KI-026：批处理终态把「压缩包 N/M」补到 M/M。
        // 末帧进度与「切到最后一项」的可见性回调是两条消息，前者优先级更高先到，
        // 而且 SetCurrentBatchItem 有 _finalElapsed != null 的早退守卫 ⇒ 终态下 N 可能停在 M-1。
        // 终态所有行都已走到终局，包数必然已全部处理完，这里直接收敛，不再等迟到回调。
        if (_isBatchMode && _batchItems is { Count: > 1 })
            UpdateFileCountText(_batchItems.Count, _batchItems.Count, isBatch: true);

        RefreshTimeDisplay();
        RefreshCompletionStats();
    }

    /// <summary>重算终态汇总（仅在已冻结时生效；批次项状态后续变化时调用可保持计数准确）。</summary>
    private void RefreshCompletionStats()
    {
        if (_finalElapsed == null)
            return;

        CompletionArchivesText = BuildCompletionArchivesText();

        // 压缩后大小：只有 ZIP 压缩会在收尾时后置回填 TotalCompressedBytes，其余引擎整项隐藏
        CompletionCompressedText = IsCompressFlow && _overallCompressedBytes > 0
            ? LocalizationManager.T("Progress_Summary_CompressedSize", FormatUtil.FormatSize(_overallCompressedBytes))
            : string.Empty;

        // 平均速度 = 终态总字节 / 实际耗时（<0.5s 视为过短，不显示虚高值）
        var totalBytes = _finishedArchiveBytes + _currentArchiveBytes;
        CompletionSpeedText = totalBytes > 0 && _finalElapsed.Value.TotalSeconds > 0.5
            ? LocalizationManager.T("Progress_Summary_AvgSpeed",
                FormatUtil.FormatSize((long)(totalBytes / _finalElapsed.Value.TotalSeconds)))
            : string.Empty;

        // 底部合并行的 ⚡ 项终态改显示平均速度（SpeedText 已在 FreezeCompletion 里清空）
        OnPropertyChanged(nameof(FooterSpeedValue));
        OnPropertyChanged(nameof(HasFooterSpeed));
        // 列表档终态会让「压缩包 N/M」与矮条速度项让位给终态汇总组（三者互斥），
        // 而它们的显隐都依赖 HasCompletionStats → 这里必须一起重算。
        NotifyChannelMetaVisibility();
    }

    /// <summary>
    /// 压缩包数量文案：非批次一律 1 个；批次 = 档案总数，其中失败项计入失败数（此时显示 ok/total）。
    /// 只产出统计卡 / 时间行 / 段 2 都拿不到的维度 —— 文件数、用时、体积、压缩率已由它们承担，
    /// 终态再写一遍就是重复信息（用户实测反馈：摘要与统计卡内容重叠）。
    /// </summary>
    private string BuildCompletionArchivesText()
    {
        var isBatch = _isBatchMode && _batchItems is { Count: > 0 };
        int archivesTotal = isBatch ? _batchItems!.Count : 1;
        int archivesFailed = isBatch ? _batchItems!.Count(i => i.Status == BatchItemStatus.Failed) : 0;
        int archivesOk = Math.Max(0, archivesTotal - archivesFailed);

        if (IsCompressFlow)
            return archivesFailed > 0
                ? LocalizationManager.T("Progress_Summary_ArchivesCreatedPartial", archivesOk, archivesTotal)
                : LocalizationManager.T("Progress_Summary_ArchivesCreated", archivesTotal);

        return archivesFailed > 0
            ? LocalizationManager.T("Progress_Summary_ArchivesExtractedPartial", archivesOk, archivesTotal)
            : LocalizationManager.T("Progress_Summary_ArchivesExtracted", archivesTotal);
    }

    /// <summary>
    /// Compatibility overload: set overall progress and current file name only.
    /// </summary>
    public void SetProgress(double percent, string currentFile)
    {
        SetProgress(new ArchiveProgress
        {
            PercentComplete = percent,
            CurrentFile = currentFile
        });
    }

    /// <summary>
    /// Mark the operation as complete.
    /// Sets all progress bars to 100% and changes cancel button to "Close".
    /// </summary>
    public void SetComplete(string message)
    {
        // 终态：先冻结最终耗时 + 生成统计摘要（再改文案，保证摘要反映最终计数）
        FreezeCompletion();
        PercentComplete = 100;
        FilePercentComplete = 100;
        FileName = LocalizationManager.T("Progress_Done");
        // 完成后清空目录行，防止上一个档案的目录残留显示
        DirName = string.Empty;
        StatusMessage = message;
        IsIndeterminate = false;
        // 终态：扫描计数让位给最终文件计数（终态文案里已有统计摘要）
        ScanCountText = null;
        // 已完成（成功）；失败/取消态不被覆盖（失败测试流会 SetErrorSummary→SetComplete 两步走）
        if (StatusKind is not (ProgressStatusKind.Failed or ProgressStatusKind.Cancelled))
        {
            StatusKind = ProgressStatusKind.Completed;
            // 成功终态：详细面板通道行收尾（置 100% + 清残留文件名）。
            // 失败/取消时保留各通道停住的位置，便于判断卡在哪一组。
            FinalizeChannelRows();
        }
        // 终态：操作已结束，暂停无意义 → 隐藏暂停按钮
        IsPauseButtonVisible = false;
    }

    // ════════════════════════════════════════════
    //  Batch Mode Methods
    // ════════════════════════════════════════════

    /// <summary>
    /// Initialize batch mode with the given file paths.
    /// </summary>
    public void InitBatchMode(System.Collections.Generic.IReadOnlyList<string> paths)
    {
        _isBatchMode = true;
        _currentBatchIndex = -1;
        _lastProgressUpdate = DateTime.MinValue;
        // T6: 重置计时基线与并行批次行（新批次从头计时；上一批次行不得残留）
        RestartClock();
        _parallelBatchItems.Clear();
        ResetChannelSectionState();
        // T6: 新批次不得继承上一批次的条目行与并行度
        ClearEntryItems();
        ParallelDegree = null;
        _batchItems = new ObservableCollection<BatchItem>(
            paths.Select(p => new BatchItem
            {
                Name = System.IO.Path.GetFileName(p),
                FullPath = p,
                Status = BatchItemStatus.Pending
            }));
        // 批次列表派生属性集中通知（BatchItems / IsBatchMode / HasBatchItems / BatchCountText）
        NotifyBatchProperties();
        // 包级产物去向卡的显隐取决于「是不是批处理」（IsBatchFlow），必须跟着刷新
        NotifyPackageCardVisibility();
        // 注意：不在此处覆盖 WindowTitle —— 标题由调用方传入（非批处理操作也显示列表，标题不能只属于批处理）
    }
    /// <summary>
    /// Set the current batch item index as "in progress".
    /// Safe to call from any thread.
    /// </summary>
    public void SetCurrentBatchItem(int index)
    {
        if (_batchItems == null || index < 0 || index >= _batchItems.Count)
            return;

        // 终态之后迟到的批量回调（Dispatcher 背景优先级，可能排在 SetComplete 之后）：
        // 直接丢弃——否则 BeginPreparing 会把窗口从「已完成」拉回「正在准备…」。
        if (_finalElapsed != null)
            return;

        // Complete previous item if still InProgress
        if (index > 0 && _batchItems[index - 1].Status == BatchItemStatus.InProgress)
        {
            var prev = _batchItems[index - 1];
            prev.Status = BatchItemStatus.Completed;
            prev.Progress = 100;
            // 上一档案最终统计写入行摘要（SetProgress 终值兜底已写过则保持，此处防漏）
            if (prev.TotalFiles > 0 && string.IsNullOrEmpty(prev.SummaryText))
                prev.SummaryText = BuildStatsSummaryText(
                    prev.ProcessedFiles, prev.SkippedFiles, prev.FailedFiles, prev.OverwrittenFiles);
        }

        // Only overwrite Pending items (don't overwrite Skipped/Completed/Failed)
        if (_batchItems[index].Status != BatchItemStatus.Pending)
            return;

        _currentBatchIndex = index;
        // 终态摘要：上一个压缩包到此结束，把它上报的总字节结算进累计（新包重新累计；
        // 放在 Pending 守卫之后，避免同一档案被重复调用时重复计入）
        _finishedArchiveBytes += _currentArchiveBytes;
        _currentArchiveBytes = 0;
        NotifyArchiveCard();
        _batchItems[index].Status = BatchItemStatus.InProgress;
        _batchItems[index].Progress = 0;
        FileName = _batchItems[index].Name;
        // 切换压缩包时重置文件进度条，避免残留上一个包未置满的脏值
        FilePercentComplete = 0;
        _hasFilePercent = false; // 新档案的文件百分比未知，交由首次上报决定（决定回退还是逐文件）
        // ETA 守卫：档案切换字节基线归零重起 EMA（上一档案累计字节对新档案无意义）
        _speedTracker.OnArchiveSwitch(0, DateTime.UtcNow);
        // 并行批次行随档案切换清空（新档案重新上报 BatchIndex）
        _parallelBatchItems.Clear();
        ResetChannelSectionState();
        // T6: 归档切换后条目行必须为空（新档案的逐条目事件/播种重建行，绝不继承上一档案）
        ClearEntryItems();
        // 目录行残留清理（新档案的 DirName 由下次 SetProgress 填充）
        DirName = string.Empty;
        // 新档案进入准备态（重新显示「正在准备…」+ 不定进度条，直到该档案首次上报）
        BeginPreparing();
    }

    /// <summary>
    /// 冲突解决后改写批处理行的名称（自动重命名 / 用户在冲突对话框里改了包名）。
    /// 只换显示名与完整路径，不动状态、进度与统计。
    /// Safe to call from any thread.
    /// </summary>
    /// <param name="index">批处理项索引</param>
    /// <param name="outputPath">实际写出的压缩包绝对路径</param>
    public void UpdateBatchItemName(int index, string outputPath)
    {
        if (_batchItems == null || index < 0 || index >= _batchItems.Count)
            return;
        if (string.IsNullOrWhiteSpace(outputPath))
            return;

        var item = _batchItems[index];
        item.Name = System.IO.Path.GetFileName(outputPath);
        item.FullPath = outputPath;
        // 正在压缩的就是本行时，同步信息区显示的文件名（否则停留在重命名前的旧名）
        if (index == _currentBatchIndex)
            FileName = item.Name;
    }

    /// <summary>
    /// Update the status of a specific batch item.
    /// Safe to call from any thread.
    /// </summary>
    public void UpdateBatchItemStatus(int index, BatchItemStatus status, string? errorMessage = null)
    {
        if (_batchItems == null || index < 0 || index >= _batchItems.Count)
            return;

        _batchItems[index].Status = status;
        if (status == BatchItemStatus.Failed)
        {
            // T5: 批次行置 Failed 时自动钉住 📌（失败窗口保持打开，D10）
            KeepOpenOnComplete = true;
            _batchItems[index].ErrorMessage = errorMessage;
            StatusKind = ProgressStatusKind.Failed;   // 状态图标转「失败」
        }
        if (status is BatchItemStatus.Skipped or BatchItemStatus.Completed)
        {
            _batchItems[index].Progress = 100;
            // 当前项完成/跳过时，文件进度条同步置满。
            // 引擎不一定发出最终 FilePercentComplete=100（加密 ZIP 的 s7zAccumPct
            // 累积到不了 100、7z 最终报告缺失等），UI 层在此兜底保证显示正确。
            if (index == _currentBatchIndex)
                FilePercentComplete = 100;
        }
        // 终态摘要：若已冻结（批已结束/失败），批次行状态变化要同步刷新「成功 n / 共 m」
        RefreshCompletionStats();
    }

    /// <summary>
    /// 失败收尾：把**当前**批次行标 Failed（GUI 闭包此前硬编码 0 号行，多包批处理里会把
    /// 第一个包误标失败、真正的失败行还停在 InProgress）。无批次行时静默返回。
    /// </summary>
    public void FailCurrentBatchItem(string? errorMessage = null)
    {
        if (_batchItems is not { Count: > 0 })
            return;
        var index = _currentBatchIndex >= 0 && _currentBatchIndex < _batchItems.Count ? _currentBatchIndex : 0;
        UpdateBatchItemStatus(index, BatchItemStatus.Failed, errorMessage);
    }

    /// <summary>
    /// Called when batch completes with errors.
    /// Shows success/failure summary.
    /// </summary>
    public void CompleteWithErrors()
    {
        if (_batchItems == null) return;

        int succeeded = _batchItems.Count(i => i.Status == BatchItemStatus.Completed);
        int failed = _batchItems.Count(i => i.Status == BatchItemStatus.Failed);
        SetComplete(LocalizationManager.T("Progress_Batch_CompleteWithErrors", succeeded, failed));
        StatusKind = ProgressStatusKind.Failed;   // 完成但含错误 → 状态图标转「失败」
    }

    /// <summary>
    /// Finalize batch: mark all still-InProgress items as Completed.
    /// </summary>
    public void FinalizeBatch()
    {
        if (_batchItems == null) return;
        for (int i = 0; i < _batchItems.Count; i++)
        {
            if (_batchItems[i].Status == BatchItemStatus.InProgress)
            {
                _batchItems[i].Status = BatchItemStatus.Completed;
                _batchItems[i].Progress = 100;
            }
        }
        // 终态摘要：批收尾后压缩包成功/总数定稿
        RefreshCompletionStats();
    }

    /// <summary>
    /// 点亮/熄灭指定批处理行的密码徽标（🔄 匹配中 / 🔑●●●● 已匹配 / 熄灭）。
    /// 两条点亮路径共用：路径 A（预匹配密码，解压开始前整批点亮）、路径 B（批循环内轮到该包时逐个点亮）。
    /// 调用方须在 UI 线程执行（ProgressWindow 包装层用 DispatchIfNeeded 兜底）。
    /// </summary>
    public void SetBatchPasswordState(int index, BatchPasswordState state,
        string? password, string? rule, string? description)
    {
        if (_batchItems == null || index < 0 || index >= _batchItems.Count)
            return;
        var row = _batchItems[index];
        row.PasswordState = state;
        // 熄灭时一并清空，避免残留上一个密码的明文/规则
        row.MatchedPassword = state == BatchPasswordState.Matched ? password : null;
        row.PasswordRule = state == BatchPasswordState.Matched ? rule : null;
        row.PasswordDescription = state == BatchPasswordState.Matched ? description : null;
    }

    /// <summary>
    /// Disable the cancel button. Used before entering non-interruptible operations.
    /// </summary>
    public void DisableCancel()
    {
        IsCancelEnabled = false;
    }

    // ════════════════════════════════════════════
    //  Error Summary
    // ════════════════════════════════════════════

    /// <summary>
    /// Set whole-archive error summary (red segment header, selectable, shown between progress bars and buttons).
    /// Header 恒为红段首行，逐条目红行列在其后。
    /// </summary>
    public void SetErrorSummary(string message, string? detail = null)
    {
        if (string.IsNullOrEmpty(message)) return;
        _wholeArchiveError = message;
        _wholeArchiveErrorDetail = detail;
        RebuildSummaryTexts();
        // 状态行切到失败文案：否则引擎在「准备静默期」（首次进度上报前）抛错时，状态行会
        // 永久停在 BeginPreparing 写入的「正在准备…」（EndPreparing 只在首个 SetProgress 时调用）。
        // 后续若再走 SetComplete/CompleteWithErrors 会覆盖本文案（如「部分失败但整体完成」）。
        _isPreparing = false;
        IsIndeterminate = false;
        StatusMessage = LocalizationManager.T("Status_OperationFailed");
        // 失败终态：操作已结束，暂停无意义 → 隐藏暂停按钮
        // （批中单项失败走 SetBatchItemStatus/OnHasErrorsChanged，不在这里隐藏——批操作仍在继续）
        IsPauseButtonVisible = false;
        // 失败也是终态：冻结耗时并给出统计摘要（取消由 Cancel 命令单独冻结）
        FreezeCompletion();
    }

    // ════════════════════════════════════════════
    //  T5: 确定性条目结果聚合（红/黄摘要段）
    // ════════════════════════════════════════════

    /// <summary>逐条目失败/跳过结果（分类原因 + 可操作提示 + 异常原文，后两者仅供 tooltip）。</summary>
    private readonly record struct EntryOutcome(EntryFailureReason Reason, string? Hint, string? Detail);

    /// <summary>红段：逐条目 Failed（EntryKey 去重，first-wins）。</summary>
    private readonly Dictionary<string, EntryOutcome> _failedEntries = new(StringComparer.Ordinal);

    /// <summary>黄段：压缩端带原因 Skipped（EntryKey 去重，first-wins）。冲突跳过无原因不收集。</summary>
    private readonly Dictionary<string, EntryOutcome> _skippedEntries = new(StringComparer.Ordinal);

    /// <summary>整包级错误（SetErrorSummary 传入，红段首行）。</summary>
    private string? _wholeArchiveError;

    /// <summary>整包级错误的异常原文详情（tooltip）。</summary>
    private string? _wholeArchiveErrorDetail;

    /// <summary>每个摘要段的最大行数（含溢出行；溢出计数 = 总数 - 已展示）。</summary>
    private const int SummaryMaxLines = 20;

    /// <summary>
    /// 收集单条目终态结果：Failed → 红段；Skipped 且带原因 → 黄段。
    /// EntryKey 去重（first-wins），新条目入表才重建摘要文本；同时把原因/详情写入列表行（D8 tooltip）。
    /// </summary>
    private void CollectEntryOutcome(string key, ArchiveEntryStatus status, EntryFailureReason? reason, string? detail, int? hresult)
    {
        EntryFailureReason effectiveReason;
        if (status == ArchiveEntryStatus.Failed)
        {
            effectiveReason = reason ?? EntryFailureReason.Other;
            if (_failedEntries.TryAdd(key, new EntryOutcome(effectiveReason, HintFor(effectiveReason, hresult), detail)))
                RebuildSummaryTexts();
        }
        else if (status == ArchiveEntryStatus.Skipped && reason.HasValue)
        {
            effectiveReason = reason.Value;
            if (_skippedEntries.TryAdd(key, new EntryOutcome(effectiveReason, HintFor(effectiveReason, hresult), detail)))
                RebuildSummaryTexts();
        }
        else
        {
            return; // 非失败/非带原因跳过：不写行 tooltip
        }

        // D8：列表行 tooltip 数据（Failed / 带原因 Skipped）
        if (_entryIndex.TryGetValue(key, out var row))
        {
            row.FailureReasonText = ReasonText(effectiveReason);
            row.FailureHint = HintFor(effectiveReason, hresult);
            row.FailureDetail = detail;
        }
    }

    /// <summary>IoFailed 且有 HResult 时解析 Win32 可操作提示（磁盘满/占用/路径过长），否则 null。</summary>
    private static string? HintFor(EntryFailureReason reason, int? hresult) =>
        reason == EntryFailureReason.IoFailed && hresult.HasValue
            ? IoErrorHintResolver.FromHResult(hresult.Value)
            : null;

    /// <summary>
    /// 重建红/黄摘要文本与派生标志（HasErrors 仅由红段文本驱动，D4；黄段驱动 HasSkippedEntries）。
    /// 合并摘要 = 红段 + 单个 \n + 黄段，空段省略无空行。
    /// </summary>
    private void RebuildSummaryTexts()
    {
        var failedFormat = new Func<string, EntryOutcome, string>((key, o) =>
            LocalizationManager.T("Progress_Failed_EntryFmt", key, ReasonText(o.Reason)));
        var skippedFormat = new Func<string, EntryOutcome, string>((key, o) =>
            LocalizationManager.T("Progress_Skipped_EntryFmt", key, ReasonText(o.Reason)));

        ErrorSummaryText = BuildSummaryText(_wholeArchiveError,
            BuildBreakdownLine(_failedEntries, "Progress_FailedBreakdown_Fmt"), _failedEntries, failedFormat);
        SkippedSummaryText = BuildSummaryText(null,
            BuildBreakdownLine(_skippedEntries, "Progress_SkippedBreakdown_Fmt"), _skippedEntries, skippedFormat);
        ErrorSummaryTooltip = BuildSummaryTooltip(_wholeArchiveError, _wholeArchiveErrorDetail,
            BuildBreakdownLine(_failedEntries, "Progress_FailedBreakdown_Fmt"), _failedEntries, failedFormat);
        SkippedSummaryTooltip = BuildSummaryTooltip(null, null,
            BuildBreakdownLine(_skippedEntries, "Progress_SkippedBreakdown_Fmt"), _skippedEntries, skippedFormat);

        HasErrors = !string.IsNullOrEmpty(ErrorSummaryText);
        HasSkippedEntries = !string.IsNullOrEmpty(SkippedSummaryText);
        HasAnySummary = HasErrors || HasSkippedEntries;
        CombinedSummaryText = (ErrorSummaryText, SkippedSummaryText) switch
        {
            ({ } r, { } s) => r + "\n" + s,
            ({ } r, null) => r,
            (null, { } s) => s,
            _ => null,
        };
    }

    /// <summary>
    /// 构建单段摘要：header（可空）→ 失败原因分布行（可空）→ 条目行；每段封顶
    /// <see cref="SummaryMaxLines"/> 行，溢出时追加本地化「…另 N 项」行并截断。
    /// </summary>
    private static string? BuildSummaryText(string? header, string? breakdown,
        Dictionary<string, EntryOutcome> entries, Func<string, EntryOutcome, string> format)
    {
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(header)) lines.Add(header!);
        if (!string.IsNullOrEmpty(breakdown)) lines.Add(breakdown!);
        int shown = 0;
        foreach (var (key, o) in entries)
        {
            if (lines.Count >= SummaryMaxLines - 1 && shown + 1 < entries.Count)
            {
                lines.Add(LocalizationManager.T("Progress_ErrorSummary_More", entries.Count - shown));
                return string.Join("\n", lines);
            }
            lines.Add(format(key, o));
            shown++;
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>
    /// 构建单段摘要 tooltip：与 <see cref="BuildSummaryText"/> 同结构（同 20 行封顶），
    /// 但每行尾附异常原文详情（" —— " 分隔）。无任何详情时返回 null（避免与正文重复）。
    /// </summary>
    private static string? BuildSummaryTooltip(string? header, string? headerDetail, string? breakdown,
        Dictionary<string, EntryOutcome> entries, Func<string, EntryOutcome, string> format)
    {
        var hasDetail = !string.IsNullOrEmpty(headerDetail)
            || entries.Values.Any(o => !string.IsNullOrEmpty(o.Detail) || !string.IsNullOrEmpty(o.Hint));
        if (!hasDetail) return null;

        var lines = new List<string>();
        if (!string.IsNullOrEmpty(header))
            lines.Add(string.IsNullOrEmpty(headerDetail) ? header! : header + "\n" + headerDetail);
        if (!string.IsNullOrEmpty(breakdown)) lines.Add(breakdown!);
        int shown = 0;
        foreach (var (key, o) in entries)
        {
            if (lines.Count >= SummaryMaxLines - 1 && shown + 1 < entries.Count)
            {
                lines.Add(LocalizationManager.T("Progress_ErrorSummary_More", entries.Count - shown));
                break;
            }
            var line = format(key, o);
            if (!string.IsNullOrEmpty(o.Hint)) line += " —— " + o.Hint;
            if (!string.IsNullOrEmpty(o.Detail)) line += " —— " + o.Detail;
            lines.Add(line);
            shown++;
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>
    /// 失败原因分布行：如 `共 3 个失败：权限不足 2 · 数据损坏 1`（按数量降序，同数量按枚举序）。
    /// 无条目时返回 null（纯整包错误不显示分布行）。占 <see cref="SummaryMaxLines"/> 一行配额。
    /// </summary>
    private static string? BuildBreakdownLine(Dictionary<string, EntryOutcome> entries, string formatKey)
    {
        if (entries.Count == 0) return null;
        var parts = entries.Values
            .GroupBy(o => o.Reason)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => (int)g.Key)
            .Select(g => $"{ReasonText(g.Key)} {g.Count()}");
        return LocalizationManager.T(formatKey, entries.Count, string.Join(" · ", parts));
    }

    /// <summary>失败根因 → 本地化文案（Rule 13：禁止硬编码用户可见字符串）。</summary>
    private static string ReasonText(EntryFailureReason reason) => reason switch
    {
        EntryFailureReason.PermissionDenied => LocalizationManager.T("Error_Reason_PermissionDenied"),
        EntryFailureReason.IoFailed => LocalizationManager.T("Error_Reason_IoFailed"),
        EntryFailureReason.CrcMismatch => LocalizationManager.T("Error_Reason_CrcMismatch"),
        _ => LocalizationManager.T("Error_Reason_Other"),
    };

    /// <summary>公开重置：清空红/黄聚合、整包错误与三个摘要文本及其派生标志（新操作前调用）。</summary>
    public void ClearEntryOutcomes()
    {
        _failedEntries.Clear();
        _skippedEntries.Clear();
        _wholeArchiveError = null;
        _wholeArchiveErrorDetail = null;
        ErrorSummaryText = null;
        SkippedSummaryText = null;
        CombinedSummaryText = null;
        ErrorSummaryTooltip = null;
        SkippedSummaryTooltip = null;
        HasErrors = false;
        HasSkippedEntries = false;
        HasAnySummary = false;
    }

    /// <summary>
    /// 声明解压后置开关能力位并镜像初值（spec §11.3）：
    /// openFolderSeed 非 null → 对话框流程，用对话框选择作初值；否则镜像 AppSettings。
    /// 全部为实例级，不回写设置（D17）。
    /// </summary>
    public void SetExtractPostActions(bool openFolder, bool deleteArchive, bool? openFolderSeed, bool? deleteArchiveSeed = null)
    {
        SetOpenFolderToggleFlow(isCompressFlow: false);
        ShowOpenFolderToggle = openFolder;
        ShowDeleteArchiveToggle = deleteArchive;
        if (!openFolder && !deleteArchive) return;   // 能力位关 → 不镜像（保持默认 false）

        var settings = AppSettings.Load();
        OpenFolderAfterExtract = openFolderSeed ?? settings.OpenFolderAfterExtract;
        DeleteArchiveAfterExtract = deleteArchiveSeed ?? settings.DeleteArchiveAfterExtract;
    }

    /// <summary>
    /// 声明「压缩完成后打开目录」开关能力位并镜像初值（与 <see cref="SetExtractPostActions"/> 对称）。
    /// 能力位为 false 时窗口底部不显示该开关；初值来自设置或压缩对话框，实例级不回写设置。
    /// </summary>
    public void SetCompressPostActions(bool openFolder, bool? openFolderSeed = null)
    {
        SetOpenFolderToggleFlow(isCompressFlow: true);
        ShowOpenFolderToggle = openFolder;
        if (!openFolder) return;

        OpenFolderAfterExtract = openFolderSeed ?? AppSettings.Load().OpenFolderAfterCompress;
    }

    /// <summary>
    /// 记录「打开目录」开关属于哪条流程，并刷新它的说明文案：压缩说「压缩后」，解压说「解压后」。
    /// 开关本身复用 <see cref="OpenFolderAfterExtract"/>（同一语义：本次运行结束后打开目标目录）。
    /// </summary>
    private void SetOpenFolderToggleFlow(bool isCompressFlow)
    {
        if (_openFolderToggleIsCompressFlow == isCompressFlow) return;
        _openFolderToggleIsCompressFlow = isCompressFlow;
        OnPropertyChanged(nameof(OpenFolderToggleTipText));
    }

    /// <summary>「完成后打开目录」开关的说明文案（压缩 / 解压两套措辞，随流程与文化切换刷新）。</summary>
    public string OpenFolderToggleTipText => LocalizationManager.T(
        _openFolderToggleIsCompressFlow ? "Compress_OpenFolderAfter" : "Settings_Extract_OpenFolderAfter");

    // ════════════════════════════════════════════
    //  进度窗口「冲突时:」控件（v0.5.7，TeraCopy 式）
    //  —— 运行中切换立即对之后的冲突生效；实例级，不回写 AppSettings（规则 23）
    // ════════════════════════════════════════════

    /// <summary>解压侧 6 档策略码（顺序即展示顺序，值为设置里在用的字符串码）。</summary>
    private static readonly string[] ExtractConflictPolicyCodes =
    {
        "ask", "overwrite", "overwrite-if-older", "overwrite-if-smaller", "rename", "skip",
    };

    /// <summary>压缩侧 5 档策略码（压缩无「按时间/大小覆盖」，另有「追加到已有包」）。</summary>
    private static readonly string[] CompressConflictPolicyCodes =
    {
        "ask", "overwrite", "add", "rename", "skip",
    };

    private ConflictPolicyFlow _conflictPolicyFlow = ConflictPolicyFlow.None;
    private string[] _conflictPolicyCodes = ExtractConflictPolicyCodes;

    /// <summary>
    /// 当前选中的策略下标。解压引擎可能在**后台线程**读它（每个冲突读一次），
    /// 故一律 <see cref="Volatile.Read(ref int)"/> / <see cref="Volatile.Write(ref int)"/>，不读字符串属性。
    /// </summary>
    private int _conflictPolicyIndex;

    /// <summary>
    /// 策略是否已被本次运行锁定（引擎在固实批量解压的冲突预解析结束后上报）。
    /// 锁定时下拉禁用、提示换成「本次已定案」，避免留一个改了没反应的开关。
    /// </summary>
    private bool _conflictPolicyLocked;
    /// <summary>下拉选项集合（按流程重建；文案随语言切换刷新）。</summary>
    public ObservableCollection<Option> ConflictPolicyOptions { get; } = new();

    /// <summary>能力位：只有该流程**真的接好线**时才为 true（测试/删除流程传 None ⇒ 隐藏，杜绝死开关）。</summary>
    public bool ShowConflictPolicyControl => _conflictPolicyFlow != ConflictPolicyFlow.None;

    /// <summary>控件标签「冲突时:」。</summary>
    public string ConflictPolicyLabel => LocalizationManager.T("Progress_ConflictPolicy_Label");

    /// <summary>控件说明（工具提示）。锁定后换成「本次已定案」的解释。</summary>
    public string ConflictPolicyTip => LocalizationManager.T(
        _conflictPolicyLocked ? "Progress_ConflictPolicy_Locked" : "Progress_ConflictPolicy_Tip");

    /// <summary>下拉是否可改：能力位打开且本次运行尚未锁定。</summary>
    public bool IsConflictPolicyEnabled => ShowConflictPolicyControl && !_conflictPolicyLocked;
    /// <summary>下拉当前选中项（ComboBox 双向绑定）。</summary>
    public Option? SelectedConflictPolicyOption
    {
        get
        {
            var options = ConflictPolicyOptions;
            if (options.Count == 0) return null;
            var index = Math.Clamp(Volatile.Read(ref _conflictPolicyIndex), 0, options.Count - 1);
            return options[index];
        }
        set
        {
            if (value == null) return;
            var index = ConflictPolicyOptions.IndexOf(value);
            if (index < 0) return;
            Volatile.Write(ref _conflictPolicyIndex, index);
            OnPropertyChanged();
        }
    }

    /// <summary>当前策略码（字符串，压缩侧直接消费）。可能被后台线程调用。</summary>
    public string ConflictPolicyCode
    {
        get
        {
            var codes = _conflictPolicyCodes;
            if (codes.Length == 0) return "ask";
            var index = Math.Clamp(Volatile.Read(ref _conflictPolicyIndex), 0, codes.Length - 1);
            return codes[index];
        }
    }

    /// <summary>当前策略（解压侧实时源）。可能被后台线程调用。</summary>
    public FileConflictAction ConflictPolicy => SelectedItemsExtractService.MapConflictActionString(ConflictPolicyCode);

    /// <summary>
    /// 声明「冲突时」控件能力位并按流程建选项、落初值。
    /// 必须在 <c>Show</c> 之前调用；<paramref name="flow"/> 为 <see cref="ConflictPolicyFlow.None"/> 时整行隐藏。
    /// </summary>
    public void SetConflictPolicyControl(ConflictPolicyFlow flow, string? initialCode)
    {
        _conflictPolicyFlow = flow;
        _conflictPolicyCodes = flow == ConflictPolicyFlow.Compress ? CompressConflictPolicyCodes : ExtractConflictPolicyCodes;

        // 新一轮运行的起点：解锁（上一轮固实解压锁过的话这里必须复位）
        _conflictPolicyLocked = false;

        ConflictPolicyOptions.Clear();
        if (flow != ConflictPolicyFlow.None)
        {
            foreach (var display in ConflictPolicyDisplays(flow))
                ConflictPolicyOptions.Add(display);
        }

        var index = initialCode == null ? -1 : Array.FindIndex(_conflictPolicyCodes, c => string.Equals(c, initialCode, StringComparison.OrdinalIgnoreCase));
        Volatile.Write(ref _conflictPolicyIndex, index >= 0 ? index : 0);

        OnPropertyChanged(nameof(ShowConflictPolicyControl));
        OnPropertyChanged(nameof(ConflictPolicyOptions));
        OnPropertyChanged(nameof(SelectedConflictPolicyOption));
        OnPropertyChanged(nameof(ConflictPolicyLabel));
        OnPropertyChanged(nameof(ConflictPolicyTip));
        OnPropertyChanged(nameof(IsConflictPolicyEnabled));
    }

    /// <summary>
    /// 冲突弹窗勾「应用到全部」时把下拉同步成该动作（唯一写入口，UI 线程）——
    /// 让「当前策略」始终可见可改，而不是藏在弹窗闭包里。
    /// </summary>
    public void SyncConflictPolicyFromDialog(string code)
    {
        var index = Array.FindIndex(_conflictPolicyCodes, c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        if (index < 0 || ConflictPolicyOptions.Count == 0) return;
        Volatile.Write(ref _conflictPolicyIndex, index);
        OnPropertyChanged(nameof(SelectedConflictPolicyOption));
    }

    /// <summary>按流程生成选项（文案走规则 13，复用既有冲突标签 key，不新增选项文案）。</summary>
    private static IEnumerable<Option> ConflictPolicyDisplays(ConflictPolicyFlow flow)
    {
        if (flow == ConflictPolicyFlow.Compress)
        {
            yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_Ask"), "ask");
            yield return new Option(LocalizationManager.T("CompressConflict_Overwrite"), "overwrite");
            yield return new Option(LocalizationManager.T("CompressConflict_Add"), "add");
            yield return new Option(LocalizationManager.T("CompressConflict_Rename"), "rename");
            yield return new Option(LocalizationManager.T("CompressConflict_Skip"), "skip");
            yield break;
        }

        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_Ask"), "ask");
        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_Overwrite"), "overwrite");
        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_OverwriteOlder"), "overwrite-if-older");
        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_OverwriteSmaller"), "overwrite-if-smaller");
        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_Rename"), "rename");
        yield return new Option(LocalizationManager.T("Settings_Extract_Conflict_Skip"), "skip");
    }

    // ════════════════════════════════════════════
    //  Progress Helpers
    // ════════════════════════════════════════════

    /// <summary>
    /// Creates an <see cref="IProgress{T}"/> that dispatches callbacks to the UI thread
    /// at <see cref="DispatcherPriority.Background"/> (lowest) priority.
    /// This allows the progress bar to repaint between progress updates.
    /// Safe to call from any thread.
    /// </summary>
    public static IProgress<ArchiveProgress> CreateBackgroundProgress(
        Dialogs.ProgressWindow pw,
        Action<ArchiveProgress> callback)
    {
        return new BackgroundDispatcherProgress(callback);
    }

    /// <summary>
    /// Creates a pause-aware wrapper around the given progress reporter.
    /// Report calls will block when paused, until resumed or cancelled.
    /// </summary>
    public IProgress<ArchiveProgress> CreatePauseAwareProgress(IProgress<ArchiveProgress> inner)
    {
        return new PauseAwareProgress(inner, _pauseEvent, _cts?.Token ?? CancellationToken.None);
    }

    /// <summary>
    /// Custom IProgress implementation that dispatches to the UI thread at Background priority.
    /// </summary>
    private sealed class BackgroundDispatcherProgress : IProgress<ArchiveProgress>
    {
        private readonly Action<ArchiveProgress> _callback;

        public BackgroundDispatcherProgress(Action<ArchiveProgress> callback)
        {
            _callback = callback;
        }

        public void Report(ArchiveProgress value)
        {
            Dispatcher.UIThread.Post(() => _callback(value), DispatcherPriority.Background);
        }
    }

    /// <summary>
    /// Pause-aware IProgress wrapper. Report blocks when paused.
    /// </summary>
    private sealed class PauseAwareProgress : IProgress<ArchiveProgress>
    {
        private readonly IProgress<ArchiveProgress> _inner;
        private readonly ManualResetEventSlim _pauseEvent;
        private readonly CancellationToken _cancellationToken;

        public PauseAwareProgress(IProgress<ArchiveProgress> inner, ManualResetEventSlim pauseEvent, CancellationToken cancellationToken)
        {
            _inner = inner;
            _pauseEvent = pauseEvent;
            _cancellationToken = cancellationToken;
        }

        public void Report(ArchiveProgress value)
        {
            try
            {
                _pauseEvent.Wait(_cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            _inner.Report(value);
        }
    }
}
