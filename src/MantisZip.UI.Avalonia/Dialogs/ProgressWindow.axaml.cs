using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.Utils;
using MantisZip.UI.Avalonia.ViewModels;

namespace MantisZip.UI.Avalonia.Dialogs;

/// <summary>
/// Progress window shared between compress and extract operations.
/// Shows current file name, per-file progress bar, overall progress bar,
/// batch file list, password matching section, and action buttons.
/// Must be shown non-modal (use .Show()).
/// </summary>
public partial class ProgressWindow : Window
{
    private readonly ProgressViewModel _vm;

    /// <summary>最近显示的进度窗口（供冲突对话框"暂停"时定位，对齐 WPF Current.Windows.OfType&lt;ProgressWindow&gt;）。</summary>
    private static ProgressWindow? _currentVisible;

    /// <summary>
    /// 「已用时间」刷新计时器（1s）：进度由引擎经 IProgress 推送，
    /// 但两个档案之间可能长时间无报告，故时间行需独立定时刷新。
    /// OnOpened 启动 / OnClosed 停止，避免窗口关闭后继续计时（防泄漏）。
    /// </summary>
    private readonly DispatcherTimer _elapsedTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>
    /// 钉住态等待的心跳复查间隔（毫秒）。
    /// 为什么需要：关闭 / 解钉事件可能在订阅之前就已经发过（见 <see cref="WaitForManualCloseAsync"/>），
    /// 只等事件会永久挂住；定时复查 IsVisible 与 KeepOpenOnComplete 才能兜住丢失的唤醒。
    /// </summary>
    private const int ManualWaitHeartbeatMs = 250;

    /// <summary>
    /// 无人值守宿主下，错误压钉态的兜底等待毫秒数（0 = 维持无限等，GUI 语义不变）。
    /// 由 <see cref="SetupUnattendedErrorTimeout"/> 显式覆写；未写时由
    /// <see cref="EffectiveUnattendedErrorTimeoutMs"/> 按 <see cref="CliHostPolicy.IsUnattended"/> 现算。
    /// </summary>
    private int _unattendedErrorTimeoutMs;

    /// <summary>
    /// 本次进入错误压钉等待时实际生效的兜底毫秒数（0 = 无限等）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>为什么在等待时现算，而不是由创建方调用 <see cref="SetupUnattendedErrorTimeout"/> 置位：</b>
    /// 2026-12-12 真机验证暴露了这个设计的致命处——计划要求「三处建窗点各自置位」，
    /// 实现时只接了 <c>CliProgressPresenter</c> 一处，另外两处（<c>App.CliExtract.cs</c> 的单文件
    /// 与批处理自建进度窗）漏掉，后果是<b>损坏包 / 截断包 / 加密包无密码 / 同名冲突全部挂死</b>：
    /// 窗口照常显示、错误摘要照常写、<c>progress-wait-manual begin</c> 之后永远不返回，
    /// 构建与全部单测依然全绿。凡是「每个调用点都要记得传」的开关，都会以这种方式静默失效。
    /// </para>
    /// <para>
    /// 现算还顺带覆盖了「建窗早于判定」的时序：<c>--compress-separate</c> 的收集窗在
    /// <c>EnterUnattendedIfApplicable()</c> 之前就建好了，若在构造期取值会恒得 false。
    /// 进入等待时判定早已完成，读到的才是真值。
    /// </para>
    /// </remarks>
    private int EffectiveUnattendedErrorTimeoutMs
        => _unattendedErrorTimeoutMs > 0
            ? _unattendedErrorTimeoutMs   // 显式覆写优先（测试与将来的特例）
            : CliHostPolicy.IsUnattended
                ? CliHostPolicy.UnattendedErrorCloseSeconds * 1000
                : 0;

    /// <summary>
    /// 当前可见的进度窗口；无则为 null。
    /// 冲突对话框点击"暂停"时由 ExtractFlow/CompressFlow 通过此属性找到进度窗口，
    /// 调用 <see cref="PauseFromConflict"/> 进入暂停态（对齐 WPF App.xaml.cs ConflictResolver）。
    /// </summary>
    public static ProgressWindow? CurrentVisible => _currentVisible;

    public ProgressWindow()
    {
        InitializeComponent();
        _vm = new ProgressViewModel();
        DataContext = _vm;

        // 应用上次持久化的显示偏好（内容模式 / 信息量分级；首次使用为默认 详细 / 完整）。
        // 须在 ApplyInfoDensity() 之前写入 VM——该调用按 InfoDensity 计算批列表高度。
        var displaySettings = AppSettings.Load();
        // 五档优先；老配置（ProgressDetailLevel 为空）由两个旧字段反推，升级后档位不跳变。
        _vm.DetailLevel = ProgressDisplayModeParser.ParseDetailLevel(
            displaySettings.ProgressDetailLevel,
            displaySettings.ProgressContentMode,
            displaySettings.ProgressInfoDensity);

        // 图钉初始状态（设置 → 外观 → 进度窗口 →「默认钉住」）。
        // 这里只写初始值：失败 / 测试流 / 批处理行失败的自动压钉在 VM 内单向生效，不受本项影响。
        _vm.KeepOpenOnComplete = displaySettings.ProgressPinByDefault;

        // 应用上次持久化的窗口宽度（非法值回落 XAML 默认 800；XAML MinWidth=500 兜底）
        var savedWidth = displaySettings.ProgressWindowWidth;
        if (double.IsFinite(savedWidth) && savedWidth > 0)
            Width = savedWidth;

        // 窗口一打开即进入准备态（「正在准备…」+ 不定进度条），直到引擎首次上报；
        // 大目录在枚举/分组阶段的静默期不再显示空白进度条（避免被误认为出错）。
        _vm.BeginPreparing();

        // Wire up close request from ViewModel
        _vm.RequestClose += () =>
        {
            Dispatcher.UIThread.Post(() => Close());
        };

        // 已用时间行每秒刷新（引擎无报告期间也走字）
        _elapsedTimer.Tick += (_, _) => _vm.RefreshTimeDisplay();

        // 按已应用的信息量分级落地行距与批处理列表高度
        ApplyInfoDensity();

        // 动态窗口高度下限：内容高度变化时同步 MinHeight = 内容自然高度（防手动缩窗裁切 UI）。
        // ⚠️ 不能挂 RootGrid.LayoutUpdated：Measure 本身会让测量失效，LayoutUpdated 再触发 ⇒
        // 每帧「测量→失效→测量」自激，窗口空闲时 CPU 跑满（实测单核 112%）。改为监听
        // 「会改变内容高度」的那几个 VM 属性 + 窗口宽度变化，触发源有限、不会自激。
        _vm.PropertyChanged += OnViewModelPropertyChanged;

        // 窄窗卡片策略：500 宽时内容区只有约 468px，8 张 72px 定宽卡必然折行。
        // 这里只在 RootGrid 上打类，具体度量全在 Window.Styles（规则 5：尺寸不进 code-behind）。
        // 宽度变化会同时改变「卡片折行数」与「内容自然高度」，所以这里也顺带重算 MinHeight。
        SizeChanged += OnWindowSizeChanged;
        ApplyCardWidthMode();
    }

    /// <summary>窗口宽度低于该值时切换成「窄卡片」度量（500 宽下 8 张卡才压得进一行）。</summary>
    private const double NarrowCardsThreshold = 600;

    /// <summary>宽度变化：先切卡片度量类，再重算内容高度（折行数变了，自然高度也变）。</summary>
    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        ApplyCardWidthMode();
        QueueDynamicMinHeightUpdate();
    }

    /// <summary>
    /// 按窗口宽度切换卡片度量类：窄窗时卡片放开 MinWidth、字号降一档，
    /// 否则 8 张 72px 定宽卡在 500 宽窗口下折成两行（真机取证）。
    /// 只切类名，数值全在 Window.Styles 里（规则 5）。
    /// </summary>
    private void ApplyCardWidthMode()
    {
        var narrow = ClientSize.Width > 0 && ClientSize.Width < NarrowCardsThreshold;
        if (RootGrid.Classes.Contains("narrowCards") == narrow)
            return;
        RootGrid.Classes.Set("narrowCards", narrow);
    }

    /// <summary>
    /// 动态窗口高度下限：MinHeight = 内容自然高度 + 窗口 chrome
    /// （Height − ClientSize；Avalonia 二者同为客户区语义，通常为 0，留作平台差异兜底）。
    /// 由 <see cref="HeightAffectingProperties"/> 里那几个 VM 属性 + 窗口 <c>SizeChanged</c> 驱动
    /// （档位切换/错误摘要出现/批处理行增减/宽度变化都会改变内容自然高度），
    /// 窗口下限随之更新，用户无法再缩到裁切 UI。XAML 静态 MinHeight=100 仅作首帧兜底。
    /// 0.5px 节流：MinHeight 变更会触发新一轮布局，差值过小直接跳过以防布局循环。
    /// </summary>
    /// <remarks>
    /// ⚠️ 不能用 <c>RootGrid.DesiredSize.Height</c>：<c>DesiredSize</c> 是**受当前窗口高度约束后**的
    /// 结果，不是内容自然高度。一旦用户手动拖过窗口边框，Avalonia 会把 <c>SizeToContent</c> 退化成
    /// <c>Manual</c>，此后 <c>DesiredSize</c> 恒等于（被压扁的）窗口高度 ⇒ MinHeight 被钉死在当时那个
    /// 矮高度上，之后再切到更高的布局（列表档 / 出现错误摘要）窗口长不高，底部按钮行直接被
    /// <c>ClipToBounds</c> 裁掉。这里改成用**无限高约束**重新测量一次，拿到真正的自然高度。
    ///
    /// ⚠️⚠️ 而且**不能在 LayoutUpdated 里同步 Measure**：那属于布局遍历内部，重新测量会立刻把
    /// <c>IsMeasureValid</c> 打回 false，Avalonia 的 MediaContext 会判定「Infinite layout loop detected」
    /// 并抛异常（真机拉窗口时稳定复现崩溃）。所以本方法一律经
    /// <see cref="QueueDynamicMinHeightUpdate"/> 以 Background 优先级推迟到一次布局遍历之外再跑。
    /// </remarks>
    private void UpdateDynamicMinHeight()
    {
        if (!_isOpenForLayout)
            return;

        var width = RootGrid.Bounds.Width;
        if (double.IsNaN(width) || width <= 0)
            return;

        // 无限高测量 = 内容自然高度（与 SizeToContent=Height 时的测量约束一致）。
        RootGrid.Measure(new Size(width, double.PositiveInfinity));
        var needed = RootGrid.DesiredSize.Height;

        if (double.IsNaN(needed) || needed <= 0)
            return;

        var chrome = double.IsNaN(Height) ? 0 : Math.Max(0, Height - ClientSize.Height);
        var target = needed + chrome;

        if (Math.Abs(MinHeight - target) < 0.5)
            return;
        MinHeight = target;
    }

    /// <summary>
    /// 内容高度可能变化的 VM 属性白名单：档位切换、批处理行增减、错误摘要出现/消失、
    /// 状态行文案换行与否都会改变 <c>RootGrid</c> 的自然高度，命中这些属性时重算 MinHeight。
    /// 其余高频属性（百分比、速度、已用时间…）一律忽略——它们每帧都在变，挂上就等于自激。
    /// </summary>
    private static readonly string[] HeightAffectingProperties =
    {
        nameof(ProgressViewModel.DetailLevel),
        nameof(ProgressViewModel.HasBatchItems),
        nameof(ProgressViewModel.HasAnySummary),
        nameof(ProgressViewModel.HasCompletionStats),
        nameof(ProgressViewModel.StatusMessage),
        nameof(ProgressViewModel.OperationNoteText),
        nameof(ProgressViewModel.ConflictPolicyLabel),
        nameof(ProgressViewModel.HasStatsStaged),
        nameof(ProgressViewModel.HasFilteredOutAll),
    };

    /// <summary>
    /// <see cref="HeightAffectingProperties"/> 命中时才排队重算——这是动态 MinHeight 的唯一触发源，
    /// 不再依赖 <c>LayoutUpdated</c>（那会因 Measure 自失效而每帧自激，空闲跑满一个核）。
    /// </summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null)
            return;
        if (Array.IndexOf(HeightAffectingProperties, e.PropertyName) < 0)
            return;
        QueueDynamicMinHeightUpdate();
    }

    /// <summary>
    /// 把 <see cref="UpdateDynamicMinHeight"/> 推到一次布局遍历之外执行（Background 优先级）。
    /// 同一帧内多次触发用 <see cref="_minHeightUpdateQueued"/> 合并成一个待办。
    /// </summary>
    private void QueueDynamicMinHeightUpdate()
    {
        if (_minHeightUpdateQueued || !_isOpenForLayout)
            return;
        _minHeightUpdateQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _minHeightUpdateQueued = false;
            UpdateDynamicMinHeight();
        }, DispatcherPriority.Background);
    }

    /// <summary>MinHeight 更新的待办标记（同一帧内多个触发源只算一次，避免重复测量）。</summary>
    private bool _minHeightUpdateQueued;

    /// <summary>
    /// 窗口是否已进入可安全执行「测量 + 改 MinHeight」的阶段。
    /// OnOpened 之后置 true、OnClosed 之前置 false —— 构造函数里的首次布局还没挂到窗口上，
    /// 此时 Measure 拿不到正确的可用宽度，算出来的 MinHeight 会把窗口撑成怪尺寸。
    /// </summary>
    private bool _isOpenForLayout;

    /// <summary>
    /// Creates a progress window with a custom title.
    /// </summary>
    /// <param name="title">Window title (e.g. "正在解压..." / "正在压缩...").</param>
    public ProgressWindow(string title) : this()
    {
        _vm.WindowTitle = title;
    }

    /// <summary>
    /// Creates an <see cref="IProgress{T}"/> that dispatches callbacks to the UI thread
    /// at <see cref="DispatcherPriority.Background"/> priority.
    /// </summary>
    public static IProgress<ArchiveProgress> CreateBackgroundProgress(ProgressWindow pw)
    {
        return ProgressViewModel.CreateBackgroundProgress(pw, pw.SetProgress);
    }

    /// <summary>
    /// Creates a general-purpose <see cref="IProgress{T}"/> at Background priority.
    /// </summary>
    public static IProgress<ArchiveProgress> CreateBackgroundProgress(
        Dispatcher dispatcher, Action<ArchiveProgress> callback)
    {
        return ProgressViewModel.CreateBackgroundProgress(null!, callback);
    }

    // ════════════════════════════════════════════
    //  Properties
    // ════════════════════════════════════════════

    /// <summary>Cancellation token for the current operation.</summary>
    public CancellationToken CancellationToken => _vm.CancellationToken;

    /// <summary>Batch file items (null when not in batch mode).</summary>
    public ObservableCollection<BatchItem>? BatchItems => _vm.BatchItems;

    /// <summary>Whether batch mode is active.</summary>
    public bool IsBatchMode => _vm.IsBatchMode;

    /// <summary>Pause event. Set = running, Reset = paused.</summary>
    public ManualResetEventSlim PauseEvent => _vm.PauseEvent;

    /// <summary>Whether the operation is currently paused.</summary>
    public bool IsPaused => _vm.IsPaused;

    /// <summary>Whether batch has at least one failed item.</summary>
    public bool HasFailures => _vm.HasFailures;

    /// <summary>Whether to keep the window open on complete.</summary>
    public bool KeepOpenOnComplete => _vm.KeepOpenOnComplete;

    /// <summary>
    /// 显式覆写无人值守错误窗的兜底秒数（0 = 回到「按 <see cref="CliHostPolicy.IsUnattended"/> 现算」）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>为什么不再是必需接线：</b>判定本身在 <see cref="EffectiveUnattendedErrorTimeoutMs"/> 里现算，
    /// 本方法只作为**测试与特例覆写**存在。原设计要求「三处建窗点各自置位」，2026-12-12 真机验证证明
    /// 那种写法漏一处就把解压三条失败路径全部变成永久挂死（构建与单测全绿，只有真机跑才看得见）。
    /// </para>
    /// <para>
    /// <b>为什么只对错误态生效：</b>成功路径本来就走 <c>AutoCloseDelaySeconds</c> 倒计时自动关；
    /// 真正挂死的是「失败 → 压钉 → 无限等用户点关闭」这条。GUI 里那个压钉是正确的（用户可能
    /// 需要读错误），所以不能改成全局行为。
    /// </para>
    /// </remarks>
    public void SetupUnattendedErrorTimeout(int seconds)
        => _unattendedErrorTimeoutMs = Math.Max(0, seconds) * 1000;

    /// <summary>
    /// 当前为压缩流程（vs 解压）：置 true 时详细面板显示「压缩通道」说明行。
    /// 解压流程不设置（默认 false）。须在引擎开始上报 <c>BatchIndex</c> 之前设置。
    /// </summary>
    public bool IsCompressFlow
    {
        get => _vm.IsCompressFlow;
        set => _vm.IsCompressFlow = value;
    }

    /// <summary>测试压缩包流程：置 true 自动按下 📌（完成后不自动关闭）。须在窗口 Show 前设置。</summary>
    public bool IsTestFlow
    {
        get => _vm.IsTestFlow;
        set => _vm.IsTestFlow = value;
    }

    /// <summary>声明解压后置开关（能力位 + 初值）；须在 Show 前调用。非解压流程不调用 → 两开关隐藏。</summary>
    public void SetExtractPostActions(bool openFolder, bool deleteArchive, bool? openFolderSeed = null, bool? deleteArchiveSeed = null)
        => _vm.SetExtractPostActions(openFolder, deleteArchive, openFolderSeed, deleteArchiveSeed);

    /// <summary>「完成后打开目录」开关当前值（消费点在窗口关闭后回读，spec §11.3）。</summary>
    public bool OpenFolderAfterExtractValue => _vm.OpenFolderAfterExtract;

    /// <summary>
    /// 声明「压缩完成后打开目录」开关（能力位 + 初值）；须在 Show 前调用。
    /// 宿主没有打开目录的能力（CLI / 测试流程）时不调用 → 开关隐藏。
    /// </summary>
    public void SetCompressPostActions(bool openFolder, bool? openFolderSeed = null)
        => _vm.SetCompressPostActions(openFolder, openFolderSeed);

    /// <summary>「压缩完成后打开目录」开关当前值（压缩会话在收尾时回读）。</summary>
    public bool OpenFolderAfterCompressValue => _vm.OpenFolderAfterExtract;

    /// <summary>「完成后删原包」开关当前值（同上）。</summary>
    public bool DeleteArchiveAfterExtractValue => _vm.DeleteArchiveAfterExtract;

    /// <summary>
    /// 声明「冲突时:」控件（能力位 + 选项集 + 初值）；须在 Show 前调用。
    /// <para>
    /// <b>不变量</b>：只有当同一处代码**已经把 <see cref="ConflictPolicy"/> / <see cref="ConflictPolicyCode"/>
    /// 作为实时策略源传给执行层**时才可调用；没有冲突概念的流程（测试压缩包 / 删除条目 / 测试菜单）
    /// 必须传 <see cref="ConflictPolicyFlow.None"/> 让整组隐藏，否则就是「点了没反应的死开关」。
    /// </para>
    /// </summary>
    public void SetConflictPolicyControl(ConflictPolicyFlow flow, string? initialCode)
        => _vm.SetConflictPolicyControl(flow, initialCode);

    /// <summary>解压侧实时策略（引擎每个冲突读一次；窗口不存在时调用方回退 Ask）。</summary>
    public FileConflictAction ConflictPolicy => _vm.ConflictPolicy;

    /// <summary>压缩侧实时策略码（<c>ask</c>/<c>overwrite</c>/<c>add</c>/<c>rename</c>/<c>skip</c>）。</summary>
    public string ConflictPolicyCode => _vm.ConflictPolicyCode;

    /// <summary>
    /// 冲突弹窗勾「应用到全部」时把下拉同步成该动作 —— 唯一写入口，
    /// 让「当前策略」始终可见可改（不再藏在弹窗闭包里）。UI 线程调用。
    /// </summary>
    public void SyncConflictPolicyFromDialog(string code) => _vm.SyncConflictPolicyFromDialog(code);

    // ════════════════════════════════════════════
    //  Initialization & Cancellation
    // ════════════════════════════════════════════

    /// <summary>
    /// Initialize the cancellation token source.
    /// Must be called before starting the cancellable operation.
    /// </summary>
    public void InitCancellation()
    {
        _vm.InitCancellation();
    }

    // ════════════════════════════════════════════
    //  Progress Updates
    // ════════════════════════════════════════════

    /// <summary>
    /// Update all progress displays from an <see cref="ArchiveProgress"/> report.
    /// Safe to call from any thread (dispatches to UI thread internally).
    /// </summary>
    public void SetProgress(ArchiveProgress p)
    {
        _vm.SetProgress(p);
    }

    /// <summary>
    /// Compatibility overload: set overall progress and current file name only.
    /// </summary>
    public void SetProgress(double percent, string currentFile)
    {
        _vm.SetProgress(percent, currentFile);
    }

    /// <summary>
    /// 终态屏障：等待「调用这一刻之前」已排入 Background 队列的上报全部执行完，
    /// 再允许调用方同步写终态（<see cref="SetComplete"/> / <see cref="SetErrorSummary"/> 等）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 后台上报（<see cref="CreateBackgroundProgress(ProgressWindow)"/>、批处理接口）与
    /// <see cref="DispatchIfNeeded"/> 都以 <see cref="DispatcherPriority.Background"/> 入队；
    /// 而 UI 线程上的终态写入是同步的，会先把 <c>_finalElapsed</c> 冻结。若终态不等队列，
    /// 队列里已排队的最后几帧逐条目/统计上报会被 VM 的「终态早退」丢弃
    /// （完成态统计卡少计、红/黄摘要与批处理行状态丢失）。
    /// </para>
    /// <para>
    /// 空委托以同一优先级入队，FIFO 排在屏障调用时刻已入队的上报之后；可从任意线程 await
    /// （不是同步阻塞：UI 线程在 await 处让出消息循环）。它<b>只</b>保证屏障入队前的工作；
    /// 屏障之后才真正迟到的上报仍会被终态早退丢弃——这是预期语义。
    /// </para>
    /// </remarks>
    public Task FlushPendingReportsAsync()
        => Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask();

    /// <summary>
    /// Set the status message (e.g. "正在解压..." / "正在压缩..." / "完成").
    /// </summary>
    public void SetStatus(string message)
    {
        _vm.StatusMessage = message;
    }

    /// <summary>
    /// Mark the operation as complete.
    /// Sets all progress bars to 100% and changes cancel button to "Close".
    /// </summary>
    public void SetComplete(string message)
    {
        _vm.SetComplete(message);
        CancelButtonIcon.Data = (Geometry?)this.FindResource("IconCheckmark");
        CancelButtonText.Text = _vm.LocalizedStrings.TryGetValue("Progress_Button_Close", out var closeText)
            ? closeText
            : "Close";
    }

    /// <summary>
    /// Set error summary text (selectable, shown between progress bars and buttons).
    /// </summary>
    /// <param name="message">本地化后的整包错误文案（红段首行）。</param>
    /// <param name="detail">异常原文（可选，供摘要框 tooltip）。</param>
    public void SetErrorSummary(string message, string? detail = null)
    {
        _vm.SetErrorSummary(message, detail);
    }

    /// <summary>
    /// 直接设置进度窗口状态行文案（用于无错误汇总的终态，如密码取消：避免停在 BeginPreparing
    /// 写入的「正在准备…」——EndPreparing 只在首个 SetProgress 调用，而取消可能发生在首报之前）。
    /// </summary>
    public void SetStatusMessage(string? message)
    {
        if (!string.IsNullOrEmpty(message)) _vm.StatusMessage = message;
    }

    /// <summary>
    /// 设置操作说明行（状态行下方一行小字，如「正在删除 3 个文件（共 1.2 MB）」）。
    /// 供整包重写类操作（删除）交代真实影响面；null/空 = 整行隐藏。
    /// </summary>
    public void SetOperationNote(string? text)
    {
        _vm.SetOperationNote(text);
    }

    // ════════════════════════════════════════════
    //  Auto-close / Manual Close
    // ════════════════════════════════════════════

    /// <summary>
    /// After completion, wait for auto-close or manual close.
    /// 两种等待态可互相切换：📌 钉住（等手动关）⇄ 倒计时（到点自动关）。
    /// 状态由 KeepOpenOnComplete 驱动，因此两处等待都必须可被打断——否则「手动等待中解钉」会一直干等，
    /// 按钮状态与实际行为脱节（D11）。
    /// 延迟秒数来自设置 AppSettings.AutoCloseDelaySeconds（Task 6：统一关窗职责，调用方不再传魔法数字）。
    /// Task 10：延时等待期间在按钮行显示倒计时，支持行内临时修改（实例级，不回写设置）。
    /// </summary>
    public async Task AutoCloseOrWaitAsync(Action closeAction)
    {
        while (true)
        {
            // ① 钉住态：无限期等手动关闭；期间解钉 → 回到倒计时（用剩余毫秒继续，不重置为全值）
            if (_vm.KeepOpenOnComplete)
            {
                // 无人值守 + 错误态：等 EffectiveUnattendedErrorTimeoutMs 后强制收尾
                // （0 = 无限等，GUI 不变）。失败路径在 CLI 里没有任何人会点「关闭」，不兜底就是永久挂死。
                // 取值在进入等待这一刻现算，不依赖调用方是否记得调 SetupUnattendedErrorTimeout
                // （2026-12-12 事故：三处建窗点只接了一处，解压三条失败路径全部挂死）。
                //
                // 错误态 = 红段有摘要（HasErrors）**或**批里有 ✗ 行（HasFailures）。后者是 2026-12-12
                // 第二次真机验证暴露的：多包批处理里单个包失败只调 UpdateBatchItemStatus(Failed)，
                // 它置 ✗ 行 + 压钉，却**不**重建红段摘要 ⇒ HasErrors 仍为 false ⇒ 兜底不生效 ⇒ 永久挂死。
                // 只看 HasErrors 等于把「批量失败」这条最常见的路径漏在门外。
                var hasErrorState = _vm.HasErrors || _vm.HasFailures;
                var timeout = hasErrorState ? EffectiveUnattendedErrorTimeoutMs : 0;
                var exit = await WaitForManualCloseAsync(timeout);
                if (exit != ManualWaitExit.Unpinned)
                {
                    // Closed（用户/宿主关了）与 TimedOut（兜底到点）都直接收尾；
                    // 只有 Unpinned 才回倒计时继续流程（D11）
                    closeAction();
                    return;
                }
                continue;
            }

            // 倒计时初值已在 OnOpened 初始化（窗口打开即显示、可提前编辑，此处不再重置）
            if (_countdownRemainingMs <= 0)
            {
                closeAction();
                return;
            }

            // ② 倒计时态：到点关窗；期间压钉 → 回到手动等待
            _vm.AutoCloseCountdownVisible = true;
            var pinnedDuringCountdown = false;
            try
            {
                int lastShownSecs = -1;
                while (_countdownRemainingMs > 0)
                {
                    await Task.Delay(100);
                    // D11：倒计时中按下 📌 → 立即转手动等待（按钮状态 = 实际行为）
                    if (_vm.KeepOpenOnComplete)
                    {
                        pinnedDuringCountdown = true;
                        break;
                    }
                    // §10.4：行内编辑期间时间冻结（不回写文本，避免覆盖用户输入）
                    if (_countdownEditing)
                        continue;

                    _countdownRemainingMs -= 100;
                    int secs = (_countdownRemainingMs + 999) / 1000;   // 向上取整 → 首显满值
                    if (secs != lastShownSecs)
                    {
                        lastShownSecs = secs;
                        UpdateCountdownText(secs);
                    }
                }
            }
            finally
            {
                _vm.AutoCloseCountdownVisible = false;
            }

            if (!pinnedDuringCountdown)
            {
                closeAction();
                return;
            }
        }
    }

    /// <summary>手动等待的结束原因：窗口被关闭 / 用户解钉（应回到倒计时）/ 无人值守超时（应直接收尾）。</summary>
    private enum ManualWaitExit
    {
        Closed,
        Unpinned,

        /// <summary>
        /// 无人值守兜底超时。
        /// <para>
        /// <b>为什么不复用 <see cref="Unpinned"/>：</b>Unpinned 的语义是「回到倒计时」，而调用方
        /// 处 <c>KeepOpenOnComplete</c> 此时仍是 true —— 复用会立刻回到「钉住态」再等一轮全新的
        /// 超时，变成「每 10s 醒一次、永不收尾」的假修复。超时必须是一个独立的终结信号。
        /// </para>
        /// </summary>
        TimedOut,
    }

    /// <summary>倒计时编辑态（仅 UI 线程访问）：编辑期间冻结倒数与文本回写（§10.4）。</summary>
    private bool _countdownEditing;

    /// <summary>倒计时剩余毫秒（编辑态冻结时不清零，作为回退基准）。</summary>
    private int _countdownRemainingMs;

    /// <summary>回写倒计时数字文本（聚焦中不回写，防覆盖用户输入）。</summary>
    private void UpdateCountdownText(int secs)
    {
        if (this.FindControl<TextBox>("CountdownBox") is not { } box)
            return;
        if (box.IsFocused)
            return;
        box.Text = secs.ToString();
    }

    /// <summary>聚焦即冻结（§10.4）：停止倒数流逝，全选便于直接键入。</summary>
    private void CountdownBox_GotFocus(object? sender, RoutedEventArgs e)
    {
        _countdownEditing = true;
        if (sender is TextBox box)
            box.SelectAll();
    }

    /// <summary>离开编辑态：以最终有效值重置倒数起点（非法输入回退冻结时的剩余值），恢复流逝。</summary>
    private void CountdownBox_LostFocus(object? sender, RoutedEventArgs e) => CommitCountdownEdit();

    /// <summary>Enter 提交；Esc 放弃修改（恢复冻结时剩余值）后提交。</summary>
    private void CountdownBox_KeyDown(object? sender, global::Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == global::Avalonia.Input.Key.Enter)
        {
            CommitCountdownEdit();
            e.Handled = true;
        }
        else if (e.Key == global::Avalonia.Input.Key.Escape)
        {
            if (sender is TextBox box)
                box.Text = ((_countdownRemainingMs + 999) / 1000).ToString();
            CommitCountdownEdit();
            e.Handled = true;
        }
    }

    /// <summary>提交编辑：解析最终值（非法回退冻结剩余值）并以之重置倒数起点，恢复流逝。</summary>
    private void CommitCountdownEdit()
    {
        if (!_countdownEditing) return;
        _countdownEditing = false;
        if (this.FindControl<TextBox>("CountdownBox") is not { } box) return;

        var frozenSecs = (_countdownRemainingMs + 999) / 1000;   // 冻结期间未流逝 → 等价当前值
        var secs = CountdownParser.Parse(box.Text, frozenSecs);
        _countdownRemainingMs = secs * 1000;                     // 以最终有效值重置起点
        box.Text = secs.ToString();                              // 规范化显示（夹紧后值）
    }

    /// <summary>
    /// 钉住态下的等待：窗口被关闭 或 用户解钉（📌 取消）都会立刻返回。
    /// 旧实现只等 Closed，导致「手动等待中解钉」不会恢复倒计时（D11：按钮状态 ≠ 实际行为）。
    ///
    /// 2026-10-29 修（issue #66「新建压缩包按钮用一次就永久灰」排查）：
    /// 旧实现是「先查 <see cref="Window.IsVisible"/> → 再订阅 Closed → 阻塞等信号量」，
    /// 三步之间若窗口已被关闭 / 已被解钉，事件早就发过了，后订阅的我们永远等不到 ——
    /// 于是 <c>gate.Wait()</c> 永久阻塞，调用链（进度呈现器 → 会话 → 命令）永不返回，
    /// 用户看到的就是按钮永久灰化、只能重启。
    /// 现在改成：**先订阅、再复查**，并加 250ms 心跳兜底（事件丢失 / 宿主直接收起窗口都能发现）；
    /// 同时不再用 <c>Task.Run + ManualResetEventSlim</c> 阻塞线程池线程。
    /// </summary>
    private async Task<ManualWaitExit> WaitForManualCloseAsync(int timeoutMs = 0)
    {
        var exit = new TaskCompletionSource<ManualWaitExit>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler onClosed = (_, _) => exit.TrySetResult(ManualWaitExit.Closed);
        void onVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ProgressViewModel.KeepOpenOnComplete) && !_vm.KeepOpenOnComplete)
                exit.TrySetResult(ManualWaitExit.Unpinned);
        }

        // 无人值守兜底：从进入手动等待起算（不包含进入之前的任何时间），到点返回 TimedOut。
        var stopwatch = timeoutMs > 0 ? Stopwatch.StartNew() : null;

        // 顺序不能反：先订阅、再复查。旧实现先复查后订阅，中间的空档会丢事件。
        Closed += onClosed;
        _vm.PropertyChanged += onVmPropertyChanged;
        try
        {
            if (!IsVisible)
                return ManualWaitExit.Closed;
            if (!_vm.KeepOpenOnComplete)
                return ManualWaitExit.Unpinned;

            LifetimeDiagnostics.Log($"progress-wait-manual begin title='{Title}'");
            while (true)
            {
                var finished = await Task.WhenAny(exit.Task, Task.Delay(ManualWaitHeartbeatMs));
                if (ReferenceEquals(finished, exit.Task))
                {
                    var reason = await exit.Task;
                    LifetimeDiagnostics.Log($"progress-wait-manual exit reason={reason} title='{Title}'");
                    return reason;
                }

                // 心跳复查：兜住「事件已在订阅前发生」与「窗口被宿主收起但没走 Closed」两种情况。
                if (!IsVisible)
                {
                    LifetimeDiagnostics.Log($"progress-wait-manual exit reason=invisible title='{Title}'");
                    return ManualWaitExit.Closed;
                }
                if (!_vm.KeepOpenOnComplete)
                {
                    LifetimeDiagnostics.Log($"progress-wait-manual exit reason=unpinned-heartbeat title='{Title}'");
                    return ManualWaitExit.Unpinned;
                }
                if (stopwatch is { ElapsedMilliseconds: var elapsed } && elapsed >= timeoutMs)
                {
                    LifetimeDiagnostics.Log($"progress-wait-manual exit reason=timeout elapsed={elapsed}ms title='{Title}'");
                    return ManualWaitExit.TimedOut;
                }
            }
        }
        finally
        {
            Closed -= onClosed;
            _vm.PropertyChanged -= onVmPropertyChanged;
        }
    }

    // ════════════════════════════════════════════
    //  Batch Mode
    // ════════════════════════════════════════════

    /// <summary>
    /// Initialize batch mode with the given file paths.
    /// Shows the batch file list and sets the title.
    /// Must be called on the UI thread.
    /// </summary>
    public void InitBatchMode(System.Collections.Generic.IReadOnlyList<string> paths)
    {
        _vm.InitBatchMode(paths);
        BatchFileList.IsVisible = true;
        PauseButtonIcon.Data = (Geometry?)this.FindResource("IconPause");
        PauseButtonText.Text = _vm.LocalizedStrings.TryGetValue("Progress_Button_Pause", out var pauseText)
            ? pauseText
            : "Pause";
    }

    /// <summary>
    /// Mark the specified batch item as "in progress".
    /// Safe to call from any thread.
    /// </summary>
    public void SetCurrentBatchItem(int index)
    {
        DispatchIfNeeded(() => _vm.SetCurrentBatchItem(index), DispatcherPriority.Background);
    }

    /// <summary>
    /// Update the status of a specific batch item.
    /// Safe to call from any thread.
    /// </summary>
    public void UpdateBatchItemStatus(int index, BatchItemStatus status, string? errorMessage = null)
    {
        DispatchIfNeeded(() => _vm.UpdateBatchItemStatus(index, status, errorMessage), DispatcherPriority.Background);
    }

    /// <summary>
    /// 改写指定批处理行的名称（冲突选「自动重命名」或用户手输包名后，实际包名与计划名不同）。
    /// Safe to call from any thread.
    /// </summary>
    public void UpdateBatchItemName(int index, string outputPath)
    {
        DispatchIfNeeded(() => _vm.UpdateBatchItemName(index, outputPath), DispatcherPriority.Background);
    }

    /// <summary>
    /// Called when batch completes with errors. Shows success/failure summary.
    /// Safe to call from any thread.
    /// </summary>
    public void CompleteWithErrors()
    {
        DispatchIfNeeded(() => _vm.CompleteWithErrors(), DispatcherPriority.Background);
    }

    /// <summary>
    /// Finalize batch: marks all still-InProgress items as Completed.
    /// Safe to call from any thread.
    /// </summary>
    public void FinalizeBatch()
    {
        DispatchIfNeeded(() => _vm.FinalizeBatch(), DispatcherPriority.Background);
    }

    /// <summary>失败收尾：把**当前**批次行标 Failed（多包批处理里不能硬编码 0 号行）。</summary>
    public void FailCurrentBatchItem(string? errorMessage = null)
    {
        DispatchIfNeeded(() => _vm.FailCurrentBatchItem(errorMessage), DispatcherPriority.Background);
    }

    // ════════════════════════════════════════════
    //  Batch Password Badge（行内密码徽标）
    // ════════════════════════════════════════════

    /// <summary>
    /// 点亮/熄灭指定批处理行的密码徽标（🔄 匹配中 / 🔑●●●● 已匹配）。
    /// 路径 A（预匹配密码整批点亮）与路径 B（批循环内逐包点亮）共用此入口。
    /// Safe to call from any thread.
    /// </summary>
    public void SetBatchPasswordState(int index, BatchPasswordState state,
        string? password, string? rule, string? description)
    {
        DispatchIfNeeded(() =>
        {
            _vm.SetBatchPasswordState(index, state, password, rule, description);
            // 徽标入场缩放动画：仅 Matched 点亮瞬间一次性触发（淡入由 Opacity 绑定 + Transitions 声明式完成）
            if (state == BatchPasswordState.Matched)
                PlayBadgeEnterScale(index);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// 密码徽标 0.6→1.0 缩放入场（原型 .badge-enter :172-176，0.25s；与 Opacity 淡入同步）。
    /// 一次性触发，不引入 VM 状态：先摘掉 ScaleTransform 的 Transitions 静默置 0.6（避免反向动画），
    /// 再挂回过渡并 Post 到下一帧抬到 1.0，由 0.25s DoubleTransition 完成缩放。
    /// 行容器未实现（虚拟化未命中）或找不到徽标时静默跳过——纯视觉增强，不影响功能。
    /// </summary>
    private void PlayBadgeEnterScale(int index)
    {
        if (index < 0 || _vm.BatchItems is not { } batchItems || index >= batchItems.Count)
            return;
        if (BatchFileList.ContainerFromIndex(index) is not { } container)
            return; // 行容器未创建/被虚拟化裁剪 → 跳过动画
        var badge = container.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Name == "PwdBadgeBtn");
        if (badge?.RenderTransform is not ScaleTransform scale)
            return;

        var transitions = scale.Transitions;
        scale.Transitions = null;          // 摘过渡：0.6 起始值瞬时生效
        scale.ScaleX = 0.6;
        scale.ScaleY = 0.6;
        scale.Transitions = transitions;   // 挂回：随后的 1.0 走 0.25s 过渡
        Dispatcher.UIThread.Post(() =>
        {
            scale.ScaleX = 1;
            scale.ScaleY = 1;
        });
    }

    // ════════════════════════════════════════════
    //  T6: 并行度 / 条目行（EntryItems）包装
    // ════════════════════════════════════════════

    /// <summary>
    /// 设置并行解压线程度（进度窗口并行统计显示用；串行路径传 1 → HasParallelDegree=false 自动隐藏）。
    /// Safe to call from any thread.
    /// </summary>
    public void SetParallelDegree(int degree)
    {
        DispatchIfNeeded(() => _vm.ParallelDegree = degree, DispatcherPriority.Background);
    }

    /// <summary>
    /// 播种条目行（列表模式初始 Pending 行；未播种路径由引擎终态事件 upsert 兜底）。
    /// 列目录在后台进行期间解压可能已先行上报若干条目——此时播种会 <c>ClearEntryItems</c>
    /// 清掉这些已上报的终态行（每条目只上报一次 → 永久停留在 Pending），故已有任何条目行时
    /// 跳过播种，整体转渐进模式（确定性优于「有时清、有时不清」）。需强制重播先调 <see cref="ClearEntries"/>。
    /// Safe to call from any thread.
    /// </summary>
    public void SeedEntries(System.Collections.Generic.IReadOnlyList<(string Key, string Name, long Size)> items)
    {
        DispatchIfNeeded(() =>
        {
            if (_vm.HasEntryItems) return;
            _vm.SeedEntryItems(items);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// 清空条目行（新批次/新操作开始前调用）。
    /// Safe to call from any thread.
    /// </summary>
    public void ClearEntries()
    {
        DispatchIfNeeded(() => _vm.ClearEntryItems(), DispatcherPriority.Background);
    }

    /// <summary>
    /// Disable the cancel button. Used before entering non-interruptible operations.
    /// </summary>
    public void DisableCancel()
    {
        DispatchIfNeeded(() => _vm.DisableCancel());
    }

    // ════════════════════════════════════════════
    //  Pause / Resume
    // ════════════════════════════════════════════

    /// <summary>
    /// Called by conflict dialogs to enter paused state without toggling the button text loop.
    /// </summary>
    public void PauseFromConflict()
    {
        _vm.PauseEvent.Reset();
        _vm.IsPaused = true;
        PauseButtonIcon.Data = (Geometry?)this.FindResource("IconPlay");
        if (_vm.LocalizedStrings.TryGetValue("Progress_Button_Resume", out var resumeText))
            PauseButtonText.Text = resumeText;
        _vm.StatusMessage = LocalizationManager.T("Progress_Paused");
    }

    /// <summary>
    /// Create a pause-aware progress wrapper.
    /// </summary>
    public IProgress<ArchiveProgress> CreatePauseAwareProgress(IProgress<ArchiveProgress> inner)
    {
        return _vm.CreatePauseAwareProgress(inner);
    }

    /// <summary>模态弹窗期间冻结已用时间（冲突/密码弹窗）。Safe to call from any thread.</summary>
    public void BeginModalFreeze() => DispatchIfNeeded(() => _vm.BeginModalFreeze());

    /// <summary>模态弹窗关闭后解除冻结。Safe to call from any thread.</summary>
    public void EndModalFreeze() => DispatchIfNeeded(() => _vm.EndModalFreeze());

    // ════════════════════════════════════════════
    //  Content Mode / Info Density（顶部切换区）
    // ════════════════════════════════════════════

    // 视图五档：写 VM.DetailLevel（内部展开成「内容模式 + 信息量分级」一对，既有派生属性全部继续工作），
    // 立即重排批处理列表高度并持久化。
    // 处理器内二次校验 IsChecked —— RadioButton 取消勾选时也会触发 Click，直接赋值会误重置档位。

    private void LevelMinimalRadio_Click(object? sender, RoutedEventArgs e)
        => SelectLevel(LevelMinimalRadio, Models.ProgressDetailLevel.Minimal);

    private void LevelStandardRadio_Click(object? sender, RoutedEventArgs e)
        => SelectLevel(LevelStandardRadio, Models.ProgressDetailLevel.Standard);

    private void LevelDetailedRadio_Click(object? sender, RoutedEventArgs e)
        => SelectLevel(LevelDetailedRadio, Models.ProgressDetailLevel.Detailed);

    private void LevelFullRadio_Click(object? sender, RoutedEventArgs e)
        => SelectLevel(LevelFullRadio, Models.ProgressDetailLevel.Full);

    private void LevelListRadio_Click(object? sender, RoutedEventArgs e)
        => SelectLevel(LevelListRadio, Models.ProgressDetailLevel.List);

    /// <summary>五档分段共用的切换逻辑（取消勾选也触发 Click ⇒ 必须二次校验 IsChecked）。</summary>
    private void SelectLevel(RadioButton radio, Models.ProgressDetailLevel level)
    {
        if (radio.IsChecked != true) return;
        _vm.DetailLevel = level;
        ApplyInfoDensity();
        SaveDisplayPreferences();
    }

    /// <summary>
    /// <summary>
    /// 列表档过滤卡点击（§2.9 / T12）：读卡片自报的 <see cref="Controls.StatCard.Filter"/>，
    /// 交给 VM 的 <c>ToggleEntryFilter</c> —— 「再点已选中的卡回全部」的双出口逻辑在 VM 里，
    /// 视图侧不重复判断。过滤只切投影集合，全量 EntryItems 一律不动。
    /// </summary>
    private void FilterCard_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Controls.StatCard { Filter: not Controls.StatCardFilter.None } card)
            return;
        _vm.ToggleEntryFilter(card.Filter);
    }

    /// <summary>空状态里的「显示全部」：等价于点「全部」卡。</summary>
    private void ShowAllEntries_Click(object? sender, RoutedEventArgs e)
        => _vm.EntryFilter = Controls.StatCardFilter.All;

    /// 把当前「内容模式 / 信息量分级」持久化到 AppSettings（用户手动切换时调用）。
    /// 仅窗口侧写入，VM 自身不依赖 AppSettings（保持 new ProgressViewModel() 单测确定性）。
    /// </summary>
    private void SaveDisplayPreferences()
    {
        var s = AppSettings.Load();
        s.ProgressDetailLevel = ProgressDisplayModeParser.ToSetting(_vm.DetailLevel);
        // 旧两字段继续写（只写不读）：万一回滚到旧版本，档位仍然读得回来。
        s.ProgressContentMode = ProgressDisplayModeParser.ToSetting(_vm.ContentMode);
        s.ProgressInfoDensity = ProgressDisplayModeParser.ToSetting(_vm.InfoDensity);
        s.Save();
    }

    /// <summary>
    /// 按当前信息量分级重排批处理列表可视高度（信息量分级控制「显示多少信息」，非间距）。
    /// 数值全部从紧凑度资源键推导（Rule 5：不硬编码间距/高度），跟随全局紧凑度设置联动。
    /// 行距不再由此处动态调整——<c>RootGrid.RowSpacing</c> 固定绑定 {DynamicResource SpacingXs}，
    /// 间距唯一来源是全局紧凑度（CompactnessMode）。
    /// </summary>
    private void ApplyInfoDensity()
    {
        // 批处理列表可视行数：Minimal 5 行 / Medium 8 行 / Full 11 行（行高基准 = ControlHeightMd）。
        // 五档里「极简 / 标准 / 详细 / 完整 / 列表」分别落到 5 / 8 / 8 / 11 / 11。
        double rowHeight = GetResourceDouble("ControlHeightMd", fallback: 32);
        double rows = _vm.InfoDensity switch
        {
            Models.ProgressInfoDensity.Minimal => 5,
            Models.ProgressInfoDensity.Full => 11,
            _ => 8,
        };
        BatchFileList.MaxHeight = rowHeight * rows;
    }

    /// <summary>从窗口/应用资源中读取 double 类型的紧凑度资源键（如 SpacingXs / ControlHeightMd）。</summary>
    private double GetResourceDouble(string key, double fallback)
    {
        if (this.TryFindResource(key, ThemeVariant.Default, out var res) && res is double d)
            return d;
        if (Application.Current?.Resources.TryGetResource(key, ThemeVariant.Default, out var appRes) == true
            && appRes is double ad)
            return ad;
        return fallback;
    }

    // ════════════════════════════════════════════
    //  批处理行密码徽标 Flyout（掩码/明文 + 复制明文 + 规则/描述）
    // ════════════════════════════════════════════

    /// <summary>Flyout 当前显示的密码与显示态（Flyout 关闭即失效，由 Opening 重置）。</summary>
    private string? _flyoutPassword;

    /// <summary>Flyout 是否处于明文显示态（初始值取 PasswordRevealByDefault 设置）。</summary>
    private bool _flyoutRevealed;

    /// <summary>
    /// 当前打开的密码 Flyout 内容根面板（同一时刻仅一个 Flyout 打开，故单字段即可）。
    /// 由 <see cref="PwdBadgeBtn_Click"/> 填充，👁/复制两个处理器据此定位命名控件。
    /// </summary>
    private StackPanel? _pwdFlyoutPanel;

    /// <summary>复制 ✓ 图标复原计时器（1.2s 一次性，对齐原型 :1011；OnClosed 停止防泄漏）。</summary>
    private DispatcherTimer? _copyIconTimer;

    /// <summary>复制成功 Toast 隐藏计时器（1.6s 一次性，对齐原型 :1072；OnClosed 停止防泄漏）。</summary>
    private DispatcherTimer? _copyToastTimer;

    /// <summary>
    /// 点击行内 🔑●●●● 徽标：填充 Flyout 内容（按 x:Name，避免继承触发元素 DataContext 导致串行数据）。
    /// </summary>
    private void PwdBadgeBtn_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not BatchItem item)
            return;

        _flyoutPassword = item.MatchedPassword;
        _flyoutRevealed = Models.AppSettings.Load().PasswordRevealByDefault;

        var flyout = button.Flyout;
        if (flyout is not Flyout { Content: StackPanel panel })
            return;
        _pwdFlyoutPanel = panel;

        // 掩码/明文文本（初始态尊重 PasswordRevealByDefault）
        panel.FindControl<TextBlock>("PwdFlyoutMaskText")!.Text =
            _flyoutRevealed ? _flyoutPassword ?? string.Empty : MaskPassword(_flyoutPassword);
        // 👁 图标同步（IconEye / IconEyeOff 均为既有图标资源）
        panel.FindControl<PathIcon>("PwdFlyoutEyeIcon")!.Data =
            (Geometry?)this.FindResource(_flyoutRevealed ? "IconEye" : "IconEyeOff");

        // 规则行（为空则隐藏该行）
        var ruleText = panel.FindControl<TextBlock>("PwdFlyoutRuleText")!;
        ruleText.Text = string.IsNullOrEmpty(item.PasswordRule)
            ? string.Empty
            : LocalizationManager.T("Progress_Batch_Pwd_Rule", item.PasswordRule);
        ruleText.IsVisible = !string.IsNullOrEmpty(item.PasswordRule);

        // 描述行（为空则隐藏该行）
        var descText = panel.FindControl<TextBlock>("PwdFlyoutDescText")!;
        descText.Text = string.IsNullOrEmpty(item.PasswordDescription)
            ? string.Empty
            : LocalizationManager.T("Progress_Batch_Pwd_Desc", item.PasswordDescription);
        descText.IsVisible = !string.IsNullOrEmpty(item.PasswordDescription);
    }

    /// <summary>👁 切换：仅切显示态（不影响复制——复制恒为明文）。</summary>
    private void PwdFlyoutRevealBtn_Click(object? sender, RoutedEventArgs e)
    {
        var panel = _pwdFlyoutPanel;
        var maskText = panel?.FindControl<TextBlock>("PwdFlyoutMaskText");
        var eyeIcon = panel?.FindControl<PathIcon>("PwdFlyoutEyeIcon");
        if (maskText == null || eyeIcon == null)
            return;

        _flyoutRevealed = !_flyoutRevealed;
        maskText.Text = _flyoutRevealed ? _flyoutPassword ?? string.Empty : MaskPassword(_flyoutPassword);
        eyeIcon.Data = (Geometry?)this.FindResource(_flyoutRevealed ? "IconEye" : "IconEyeOff");
    }

    /// <summary>复制按钮：恒复制明文密码（不复制掩码）。</summary>
    private async void PwdFlyoutCopyBtn_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_flyoutPassword)) return;

        var statusTarget = _pwdFlyoutPanel?.FindControl<TextBlock>("PwdFlyoutMaskText");

        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) return;
            var transfer = new global::Avalonia.Input.DataTransfer();
            var item = new global::Avalonia.Input.DataTransferItem();
            item.SetText(_flyoutPassword);
            transfer.Add(item);
            await clipboard.SetDataAsync(transfer);
            if (statusTarget != null)
                statusTarget.Text = LocalizationManager.T("Progress_PwdToClipboard");

            // ✓ 复制反馈：图标翻转 1.2s 后复原 + 底部 Toast 1.6s 后隐藏（原型 :1007-1013）
            ShowCopyFeedback(sender);
        }
        catch
        {
            // 剪贴板为尽力而为操作，失败仅提示不抛出
            if (statusTarget != null)
                statusTarget.Text = LocalizationManager.T("Progress_PwdCopyFailed");
        }
    }

    /// <summary>状态行复制：复制 StatusMessage 全文（终态时追加终态汇总各项），复用既有 ShowCopyFeedback（✓ 翻转 + Toast）。</summary>
    private async void StatusCopyBtn_Click(object? sender, RoutedEventArgs e)
    {
        var text = _vm.StatusMessage;
        // 终态汇总与状态文案一起复制：抓日志/汇报时一行拿到压缩包数量、平均速度、压缩后大小
        // （文件数/用时/体积仍在界面的统计卡、时间行、段 2 上，不重复抄进剪贴板）
        if (_vm.HasCompletionStats)
        {
            var extra = string.Join(" · ", new[]
            {
                _vm.CompletionArchivesText,
                _vm.CompletionSpeedText,
                _vm.CompletionCompressedText,
            }.Where(s => !string.IsNullOrEmpty(s)));
            if (extra.Length > 0)
                text = $"{text}{Environment.NewLine}{extra}";
        }
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) return;
            var transfer = new global::Avalonia.Input.DataTransfer();
            var item = new global::Avalonia.Input.DataTransferItem();
            item.SetText(text);
            transfer.Add(item);
            await clipboard.SetDataAsync(transfer);
            ShowCopyFeedback(sender);
        }
        catch (Exception ex)
        {
            // 剪贴板为尽力而为操作，失败仅记录不抛出（与密码复制一致）
            App.DebugLog($"[ProgressWindow] status copy failed: {ex.Message}");
        }
    }

    /// <summary>错误摘要复制：复制 CombinedSummaryText（红段 + 换行 + 黄段，spec §6 复制契约）。</summary>
    private async void SummaryCopyBtn_Click(object? sender, RoutedEventArgs e)
    {
        var text = _vm.CombinedSummaryText;
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) return;
            var transfer = new global::Avalonia.Input.DataTransfer();
            var item = new global::Avalonia.Input.DataTransferItem();
            item.SetText(text);
            transfer.Add(item);
            await clipboard.SetDataAsync(transfer);
            ShowCopyFeedback(sender);
        }
        catch (Exception ex)
        {
            App.DebugLog($"[ProgressWindow] summary copy failed: {ex.Message}");
        }
    }

    /// <summary>
    /// 复制成功反馈（原型 .copied + showToast）：
    /// ① 按钮 Content 图标短暂翻转为 ✓，1.2s 后复原为复制图标；
    /// ② 窗口底部 CopyToast 淡入显示，1.6s 后隐藏。
    /// 两个一次性计时器重复触发前先停旧的（防叠加），OnClosed 统一清理。
    /// </summary>
    private void ShowCopyFeedback(object? sender)
    {
        // ① 图标翻转：sender 即复制按钮，其 Content 为未命名 PathIcon（无需 x:Name）
        if (sender is Button { Content: PathIcon copyIcon })
        {
            copyIcon.Data = (Geometry?)this.FindResource("IconCheckmark");

            _copyIconTimer?.Stop();
            var iconTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            iconTimer.Tick += (_, _) =>
            {
                iconTimer.Stop();
                if (ReferenceEquals(_copyIconTimer, iconTimer)) _copyIconTimer = null;
                copyIcon.Data = (Geometry?)this.FindResource("IconCopy");
            };
            _copyIconTimer = iconTimer;
            iconTimer.Start();
        }

        // ② Toast 淡入：先置可见（Opacity 保持 0），下一拍抬到 1 触发 DoubleTransition 0.2s 淡入
        if (this.FindControl<Border>("CopyToast") is { } toast)
        {
            toast.Opacity = 0;
            toast.IsVisible = true;
            Dispatcher.UIThread.Post(() => toast.Opacity = 1);

            _copyToastTimer?.Stop();
            var toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            toastTimer.Tick += (_, _) =>
            {
                toastTimer.Stop();
                if (ReferenceEquals(_copyToastTimer, toastTimer)) _copyToastTimer = null;
                toast.IsVisible = false;
                toast.Opacity = 0;
            };
            _copyToastTimer = toastTimer;
            toastTimer.Start();
        }
    }

    /// <summary>密码掩码（固定 6 位 ●，不泄露密码长度；空密码返回空串）。</summary>
    private static string MaskPassword(string? password) =>
        string.IsNullOrEmpty(password) ? string.Empty : "●●●●●●";

    private void PauseButton_Click(object? sender, RoutedEventArgs e)
    {
        _vm.TogglePauseCommand.Execute(null);
if (_vm.IsPaused)
        {
            PauseButtonIcon.Data = (Geometry?)this.FindResource("IconPlay");
            if (_vm.LocalizedStrings.TryGetValue("Progress_Button_Resume", out var resumeText))
                PauseButtonText.Text = resumeText;
        }
        else
        {
            PauseButtonIcon.Data = (Geometry?)this.FindResource("IconPause");
            if (_vm.LocalizedStrings.TryGetValue("Progress_Button_Pause", out var pauseText))
                PauseButtonText.Text = pauseText;
        }
    }

    // ════════════════════════════════════════════
    //  Window Lifecycle
    // ════════════════════════════════════════════

    /// <summary>
    /// 用户点击窗口右上角 X（CloseReason = WindowClosing）时触发取消，
    /// 与取消按钮行为一致，避免压缩/解压被强行终止留下损坏的压缩包。
    /// 程序化关闭（Close()/ApplicationShutdown）不触发取消。
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (e.CloseReason == WindowCloseReason.WindowClosing && _vm.IsCancelEnabled)
        {
            _vm.CancelOperation();
        }
        base.OnClosing(e);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _currentVisible = this;
        // 打开后才允许动态 MinHeight 介入（构造函数阶段的首次布局拿不到正确可用宽度）
        _isOpenForLayout = true;
        QueueDynamicMinHeightUpdate();
        // 倒计时盒窗口打开即显示（可提前编辑，不倒数）；设置 0 = 不自动关闭 → 整组隐藏
        _countdownRemainingMs = Math.Clamp(AppSettings.Load().AutoCloseDelaySeconds, 0, 60) * 1000;
        if (_countdownRemainingMs > 0)
        {
            _vm.AutoCloseCountdownVisible = true;
            UpdateCountdownText((_countdownRemainingMs + 999) / 1000);
        }
        // 启动「已用时间」刷新（窗口关闭时停止，防计时器泄漏）
        _elapsedTimer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _isOpenForLayout = false;
        if (ReferenceEquals(_currentVisible, this))
            _currentVisible = null;
        _elapsedTimer.Stop();
        // 复制反馈一次性计时器清理（关闭后不再触发图标复原/Toast 隐藏，防残留）
        _copyIconTimer?.Stop();
        _copyIconTimer = null;
        _copyToastTimer?.Stop();
        _copyToastTimer = null;
        _vm.PauseEvent.Set();
        // 退订动态 MinHeight 的触发源（VM 在 ctor 订阅；不退订则窗口关闭后 VM 仍被持有）
        _vm.PropertyChanged -= OnViewModelPropertyChanged;
        // 退订静态 CultureChanged（VM 在 ctor 订阅；不退订则窗口关闭后 VM 被静态事件根引用泄漏）
        _vm.DetachLocalization();
        // 持久化窗口宽度（关闭时写回；非法值回落默认 800）。用户调整宽度后下次打开沿用。
        var s = AppSettings.Load();
        s.ProgressWindowWidth = double.IsFinite(Width) && Width > 0 ? Width : 800;
        s.Save();
        base.OnClosed(e);
    }

    /// <summary>
    /// Dispatch an action to the UI thread.
    /// </summary>
    private void DispatchIfNeeded(Action action, DispatcherPriority? priority = null)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action, priority ?? DispatcherPriority.Normal);
        }
    }
}
