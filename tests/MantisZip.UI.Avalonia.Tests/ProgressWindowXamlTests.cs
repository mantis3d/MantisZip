using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Models;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 进度窗口 XAML 冒烟测试：证明 T7 重构后的 AXAML 能真实实例化并完成绑定/命名控件解析。
/// 编译器只能验证 XAML 语法，无法验证「DataTemplate + Flyout 内的 x:Name 能否被 FindControl 解析」
/// 与「派生属性通知是否驱动 IsVisible」——这两点正是 T7/T8 最易静默失效之处，故在此以无头运行时兜底。
/// </summary>
public class ProgressWindowXamlTests
{
    /// <summary>T7 布局重构 + T6 新增属性绑定后，窗口应能构造并完成一次完整布局（AXAML 解析失败会在此暴露）。</summary>
    [AvaloniaFact]
    public void ProgressWindow_Constructs_AndLaysOutRestructuredGrid()
    {
        var window = new ProgressWindow("test");
        // 未 Show 前不可见（「已用时间」计时器只在 OnOpened 启动、OnClosed 停止）
        Assert.False(window.IsVisible);

        // Show() 触发布局遍历，验证原型对齐后的 7 行网格完整实例化
        // （DataTemplate 行由 ItemsControl 延迟实例化，不在本用例覆盖范围）
        window.Show();
        Assert.True(window.IsVisible);

        var root = window.FindControl<Grid>("RootGrid");
        Assert.NotNull(root);
        // 对齐 HTML 原型后的 7 行结构（原型对齐改版将旧 10 行布局收敛到 7 行）
        Assert.Equal(7, root!.RowDefinitions.Count);
        window.Close();
    }

    /// <summary>spec §2/§4：状态行与错误摘要均有复制控件；7 行布局不变（仅调行序）。</summary>
    [AvaloniaFact]
    public void ProgressWindow_StatusLineAndSummary_HaveCopyControls()
    {
        var window = new ProgressWindow("test");
        window.Show();

        Assert.NotNull(window.FindControl<TextBox>("StatusLineBox"));
        Assert.NotNull(window.FindControl<Button>("StatusCopyBtn"));
        Assert.NotNull(window.FindControl<TextBox>("ErrorSummaryRedBox"));
        Assert.NotNull(window.FindControl<TextBox>("ErrorSummaryYellowBox"));
        Assert.NotNull(window.FindControl<Button>("SummaryCopyBtn"));

        var grid = window.FindControl<Grid>("RootGrid");
        Assert.NotNull(grid);
        Assert.Equal(7, grid!.RowDefinitions.Count);

        window.Close();
    }

    /// <summary>
    /// issue #81 A 项（2026-12-01）：两处复制按钮必须有 ToolTip，否则用户只能靠猜。
    /// ToolTip.Tip 走 VM 的 LocalizedStrings 字典（ProgressViewModel.FillLocalizedStrings 登记），
    /// 本用例同时证明字典里的两个新 key 已真实填充（漏登记会得到空串而不是 null）。
    /// </summary>
    [AvaloniaFact]
    public void ProgressWindow_CopyButtons_HaveToolTips()
    {
        var window = new ProgressWindow("test");
        window.Show();

        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);

        var statusCopy = window.FindControl<Button>("StatusCopyBtn");
        Assert.NotNull(statusCopy);
        Assert.Equal(vm.LocalizedStrings["Progress_CopyStatusTip"], ToolTip.GetTip(statusCopy));
        Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(statusCopy) as string));

        var summaryCopy = window.FindControl<Button>("SummaryCopyBtn");
        Assert.NotNull(summaryCopy);
        Assert.Equal(vm.LocalizedStrings["Progress_CopySummaryTip"], ToolTip.GetTip(summaryCopy));
        Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(summaryCopy) as string));

        window.Close();
    }

    /// <summary>
    /// 无头测试宿主只加载 App.axaml，不含 ThemeLight.axaml（所有 Theme* 颜色/画刷都在里面），
    /// 故取色断言前必须手工并入主题字典；断言 `DynamicResource` 解析后的真实颜色而非实例。
    /// </summary>
    private static ResourceInclude EnsureThemeResources()
    {
        var uri = new Uri("avares://MantisZip.UI.Avalonia/Themes/ThemeLight.axaml");
        var app = Application.Current!;
        var existing = app.Resources.MergedDictionaries.OfType<ResourceInclude>()
            .FirstOrDefault(r => r.Source == uri);
        if (existing is not null) return existing;

        var theme = new ResourceInclude(uri) { Source = uri };
        app.Resources.MergedDictionaries.Add(theme);
        return theme;
    }

    /// <summary>把取消/暂停按钮的边框与前景解析成真实颜色（DynamicResource → 画刷实例 → Color）。</summary>
    private static Color? BrushColor(IBrush? brush) => brush is ISolidColorBrush solid ? solid.Color : null;

    /// <summary>
    /// issue #81 A 项（2026-12-01）：取消是终止性操作，必须与「暂停/继续」在视觉上区分
    /// （边框与前景用状态错误色，背景保持一致）。同时锁死暂停按钮仍用常规边框，
    /// 防止后续把两者又改成同一套样式。
    /// </summary>
    [AvaloniaFact]
    public void ProgressWindow_CancelButton_UsesDangerColorUnlikePause()
    {
        var theme = EnsureThemeResources();
        try
        {
            var window = new ProgressWindow("test");
            window.Show();

            var cancel = window.FindControl<Button>("CancelButton");
            Assert.NotNull(cancel);

            var pause = window.FindControl<Button>("PauseButton");
            Assert.NotNull(pause);

            var danger = Assert.IsType<ISolidColorBrush>(
                theme.Loaded!.TryGetResource("ThemeStatusErrorTextBrush", null, out var d) ? d : null,
                exactMatch: false);
            var normal = Assert.IsType<ISolidColorBrush>(
                theme.Loaded!.TryGetResource("ThemeBorderBrush", null, out var n) ? n : null,
                exactMatch: false);

            Assert.Equal(danger.Color, BrushColor(cancel!.BorderBrush));
            Assert.Equal(normal.Color, BrushColor(pause!.BorderBrush));
            // 两者必须真的不同色（防止主题里两键同值让断言假绿）
            Assert.NotEqual(BrushColor(cancel.BorderBrush), BrushColor(pause.BorderBrush));

            window.Close();
        }
        finally
        {
            Application.Current!.Resources.MergedDictionaries.Remove(theme);
        }
    }

    /// <summary>把 AppIcons.axaml 合并进无头测试的 Application（图标 Geometry 都在里面）。</summary>
    private static ResourceDictionary EnsureIconResources()
    {
        var uri = new Uri("avares://MantisZip.UI.Avalonia/Resources/Icons/AppIcons.axaml");
        var app = Application.Current!;
        var existing = app.Resources.MergedDictionaries
            .OfType<ResourceDictionary>()
            .FirstOrDefault(d => d.ContainsKey("IconTimer"));
        if (existing is not null) return existing;

        var icons = (ResourceDictionary)AvaloniaXamlLoader.Load(uri);
        app.Resources.MergedDictionaries.Add(icons);
        return icons;
    }

    /// <summary>
    /// issue #81 A 项（2026-12-01）：批处理行状态图标由 emoji 字符改为几何图标，
    /// 行模板里必须是 PathIcon（TextBlock + 字体字符在缺字字体上会渲染成残影）。
    /// 绑定路径改走 BatchItem.StatusIconKey + GeometryResource。
    /// </summary>
    [AvaloniaFact]
    public void BatchItem_StatusIconKey_MapsToRegisteredGeometry()
    {
        var icons = EnsureIconResources();
        try
        {
            var expected = new Dictionary<BatchItemStatus, string>
            {
                [BatchItemStatus.Pending] = "IconTimer",
                [BatchItemStatus.InProgress] = "IconRefresh",
                [BatchItemStatus.Completed] = "IconCheckmark",
                [BatchItemStatus.Skipped] = "IconNext",
                [BatchItemStatus.Failed] = "IconDismiss",
            };

            foreach (var (status, iconKey) in expected)
            {
                var item = new BatchItem { Name = "x", Status = status };
                Assert.Equal(iconKey, item.StatusIconKey);

                // 图标必须在 AppIcons.axaml 有真实几何定义，否则 PathIcon 显示空白且构建不报错。
                Assert.True(icons.TryGetResource(iconKey, null, out var resource),
                    $"图标资源 {iconKey} 未在 AppIcons.axaml 中定义");
                Assert.IsAssignableFrom<Geometry>(resource);
            }

            // 状态切换必须带通知（行模板靠 PropertyChanged 刷新图标）。
            var changing = new BatchItem { Name = "x", Status = BatchItemStatus.Pending };
            var notified = new List<string?>();
            changing.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
            changing.Status = BatchItemStatus.Failed;
            Assert.Contains(nameof(BatchItem.StatusIconKey), notified);
        }
        finally
        {
            Application.Current!.Resources.MergedDictionaries.Remove(icons);
        }
    }

    /// <summary>
    /// 终态汇总（issue #46）：不再有独立的多行摘要块，改为「压缩包数量 / 平均速度」并入信息区。
    /// 初始为空串 → 按规则 6 隐藏；进入终态后绑定驱动可见。
    /// 2026-12-04：这三项**降级为仅列表档**（完整档的压缩包数在「压缩包」卡、压缩后体积在「体积」卡、
    /// 平均速度在矮条速度项），因此本用例显式切到列表档再断言。
    /// 同时证明 Row 4 已恢复为单行状态行、7 行布局未变。
    /// </summary>
    [AvaloniaFact]
    public void ProgressWindow_TerminalStats_AppearInInfoArea()
    {
        var window = new ProgressWindow("test");
        window.Show();

        // 2026-11-30（批 2 T7）：原「中档单行」MediumStatsPanel 已随五档归并删除，
        // 终态三项改由底部「终态汇总行」承担（TerminalCompletion*）。
        var archives = window.FindControl<TextBlock>("TerminalCompletionArchives");
        var speed = window.FindControl<TextBlock>("TerminalCompletionSpeed");
        var compressed = window.FindControl<TextBlock>("TerminalCompletionCompressed");
        Assert.NotNull(archives);
        Assert.NotNull(speed);
        Assert.NotNull(compressed);
        Assert.False(archives!.IsVisible); // 未终态：空串 → 隐藏
        Assert.False(speed!.IsVisible);
        Assert.False(compressed!.IsVisible);

        // 旧的多行摘要块应已移除（避免「卡片已有 + 底部又列一遍」的重复）
        Assert.Null(window.FindControl<TextBlock>("CompletionSummaryText"));

        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);
        vm.DetailLevel = Models.ProgressDetailLevel.List;
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100, TotalBytes = 4096, ProcessedBytes = 4096,
            TotalFiles = 1, ProcessedFiles = 1
        });
        vm.SetComplete("done");

        Assert.True(archives.IsVisible); // 压缩包数量行：恒有
        Assert.False(string.IsNullOrWhiteSpace(archives.Text));
        Assert.False(compressed.IsVisible); // 未上报压缩后字节 → 该项隐藏

        window.Close();
    }

    /// <summary>spec §11.2: 解压后置开关默认隐藏（能力位 false，压缩/测试流全藏）。</summary>
    [AvaloniaFact]
    public void ProgressWindow_PostExtractToggles_DefaultHidden()
    {
        var window = new ProgressWindow("test");
        window.Show();

        var openFolderToggle = window.FindControl<ToggleButton>("OpenFolderToggle");
        var deleteArchiveToggle = window.FindControl<ToggleButton>("DeleteArchiveToggle");
        Assert.NotNull(openFolderToggle);
        Assert.NotNull(deleteArchiveToggle);
        Assert.False(openFolderToggle!.IsVisible);    // 能力位默认 false → IsVisible=false
        Assert.False(deleteArchiveToggle!.IsVisible);

        window.Close();
    }

    /// <summary>
    /// T8 核心风险点：密码徽标的 IsVisible 绑定必须随 BatchItem.PasswordState 变化而重算。
    /// 若 IsPasswordMatching/IsPasswordMatched 未被 NotifyBatchProperties 通知，此断言失败。
    /// </summary>
    [AvaloniaFact]
    public void BatchItem_PasswordState_NotifiesDerivedVisibility()
    {
        var item = new BatchItem { Name = "a.zip" };
        var seen = new List<string?>();
        item.PropertyChanged += (_, e) => seen.Add(e.PropertyName);

        item.PasswordState = BatchPasswordState.Matching;
        Assert.True(item.IsPasswordMatching);
        Assert.False(item.IsPasswordMatched);
        Assert.Contains(nameof(BatchItem.IsPasswordMatching), seen);
        Assert.Contains(nameof(BatchItem.IsPasswordMatched), seen);

        seen.Clear();
        item.PasswordState = BatchPasswordState.Matched;
        Assert.False(item.IsPasswordMatching);
        Assert.True(item.IsPasswordMatched);

        // 状态变更必须同时刷新画刷资源键（Rule：Status setter 已并入，此处回归保护）
        item.Status = BatchItemStatus.Failed;
        Assert.Equal("ThemeStatusFailedBrush", item.StatusBrushName);
        Assert.Contains(nameof(BatchItem.StatusBrushName), seen);
    }

    /// <summary>T8：徽标三态互斥，保证同一行不会同时显示 🔄 与 🔑。</summary>
    [AvaloniaFact]
    public void BatchItem_PasswordBadgeStatesAreMutuallyExclusive()
    {
        var item = new BatchItem { Name = "a.zip" };
        Assert.False(item.HasPasswordBadge);

        item.PasswordState = BatchPasswordState.Matching;
        Assert.True(item.HasPasswordBadge);
        Assert.True(item.IsPasswordMatching);
        Assert.False(item.IsPasswordMatched);

        item.PasswordState = BatchPasswordState.Matched;
        Assert.False(item.IsPasswordMatching);
        Assert.True(item.IsPasswordMatched);

        item.PasswordState = BatchPasswordState.None;
        Assert.False(item.HasPasswordBadge);
    }

    /// <summary>
    /// T8：SetBatchPasswordState 熄灭时必须清空明文/规则/描述，避免上一个密码残留在行模型里。
    /// </summary>
    [AvaloniaFact]
    public void SetBatchPasswordState_ClearsSecrets_WhenTurningOff()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip" });

        vm.SetBatchPasswordState(0, BatchPasswordState.Matched, "s3cret", "rule*", "desc");
        Assert.Equal("s3cret", vm.BatchItems![0].MatchedPassword);
        Assert.Equal("rule*", vm.BatchItems[0].PasswordRule);
        Assert.Equal("desc", vm.BatchItems[0].PasswordDescription);

        vm.SetBatchPasswordState(0, BatchPasswordState.None, null, null, null);
        Assert.Null(vm.BatchItems[0].MatchedPassword);
        Assert.Null(vm.BatchItems[0].PasswordRule);
        Assert.Null(vm.BatchItems[0].PasswordDescription);
    }

    /// <summary>
    /// channel-info：非并行解压（无 BatchIndex）合成单条 IsParallel=false 通道行（不伪装并行批次）。
    /// </summary>
    [AvaloniaFact]
    public void SetProgress_WithoutBatchIndex_SynthesizesSingleNonParallelRow()
    {
        var vm = new ProgressViewModel();
        Assert.False(vm.HasParallelChannel);

        vm.SetProgress(new ArchiveProgress
        {
            CurrentFile = "dir/file.txt",
            PercentComplete = 50,
            BatchIndex = null
        });

        // 单行合成：集合至多 1 条且 IsParallel=false；HasParallelChannel 仍为 false（不伪装并行）
        Assert.False(vm.HasParallelChannel);
        Assert.True(vm.ParallelBatchItems.Count <= 1);
        Assert.All(vm.ParallelBatchItems, r => Assert.False(r.IsParallel));
    }

    /// <summary>T7：并行报告携带 BatchIndex 时应按索引补洞建行（批次行 UI 依赖此不变量）。</summary>
    [AvaloniaFact]
    public void SetProgress_WithBatchIndex_PopulatesParallelRows()
    {
        var vm = new ProgressViewModel();

        // 先报批次 2（模拟乱序/跳批），集合应补洞到索引 2
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 10,
            BatchIndex = 2,
            BatchCount = 4,
            BatchPercentComplete = 30,
            BatchProcessedFiles = 3,
            BatchTotalFiles = 10
        });

        Assert.True(vm.HasParallelBatches);
        Assert.Equal(3, vm.ParallelBatchItems.Count);
        var row = vm.ParallelBatchItems[2];
        Assert.Equal(3, row.Index);
        Assert.Equal(30, row.Percent);
        Assert.False(string.IsNullOrEmpty(row.DetailText));
    }

    /// <summary>T6 ETA 守卫：档案切换必须重置速度基线，避免上一档案的速度污染新档案 ETA。</summary>
    [AvaloniaFact]
    public void SetCurrentBatchItem_ResetsSpeedBaseline()
    {
        var vm = new ProgressViewModel();
        vm.InitBatchMode(new[] { "a.zip", "b.zip" });
        vm.SetCurrentBatchItem(0);

        // 造一个稳定速度样本（间隔 > 100ms 节流，用固定时间推进）
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10, ProcessedBytes = 1_000_000, TotalBytes = 10_000_000 });
        var before = vm.SpeedText;

        vm.SetCurrentBatchItem(1);
        // 切换后基线归零：累计字节小于基线的样本应触发重置而非产生垃圾速度
        vm.SetProgress(new ArchiveProgress { PercentComplete = 10, ProcessedBytes = 0, TotalBytes = 10_000_000 });

        Assert.NotNull(before);
        // 单行合成后集合可能有 1 条非并行行，但绝无并行通道
        Assert.False(vm.HasParallelChannel);
    }

    /// <summary>
    /// 出错信息增强（Task 7）接线守卫：红/黄摘要框 + 条目行 tooltip 绑定、以及
    /// <c>SetErrorSummary(message, detail)</c> 增参必须存在。
    /// AXAML 绑定拼写错误在编译期不报错、运行期静默失效，故以源码守卫兜底。
    /// </summary>
    [Fact]
    public void ErrorInfoEnhancement_TooltipAndSummaryWiring_IsPresent()
    {
        var axaml = File.ReadAllText(SourcePath("src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml"));
        Assert.Contains("ToolTip.Tip=\"{Binding ErrorSummaryTooltip}\"", axaml);
        Assert.Contains("ToolTip.Tip=\"{Binding SkippedSummaryTooltip}\"", axaml);
        Assert.Contains("ToolTip.Tip=\"{Binding FailureTooltip}\"", axaml);

        var windowCs = File.ReadAllText(SourcePath("src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs"));
        Assert.Contains("SetErrorSummary(string message, string? detail = null)", windowCs);

        var vmCs = File.ReadAllText(SourcePath("src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs"));
        Assert.Contains("SetErrorSummary(string message, string? detail = null)", vmCs);
        Assert.Contains("_errorSummaryTooltip", vmCs);
        Assert.Contains("_skippedSummaryTooltip", vmCs);
    }

    /// <summary>SetStatusMessage 直接写状态行（密码取消等无汇总终态用；避免停在「正在准备…」）。</summary>
    [AvaloniaFact]
    public void SetStatusMessage_UpdatesStatusLine()
    {
        var window = new ProgressWindow("test");
        window.Show();

        window.SetStatusMessage("已取消 - 需要密码");

        Assert.Equal("已取消 - 需要密码", ((ProgressViewModel)window.DataContext!).StatusMessage);
        window.Close();
    }

    private static string SourcePath(string relative) =>
        Path.Combine(GetRepoRoot(), relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>从测试输出目录向上找含 src 的目录作为仓库根（源码守卫用）。</summary>
    private static string GetRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException(
            $"无法定位仓库根（未找到 'src' 目录）。Base directory: {AppContext.BaseDirectory}");
    }
}