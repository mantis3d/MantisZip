using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MantisZip.Core.Abstractions;
using MantisZip.Core.FileFilter;
using MantisZip.Core.Models;
using MantisZip.Core.Services;
using MantisZip.Core;
using MantisZip.Core.Utils;
using SharpSevenZip;
using SharpSevenZip.Exceptions;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using System.Collections.ObjectModel;
using System.Threading;

namespace MantisZip.UI.Avalonia.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ArchiveService _archiveService = new();
    private ArchiveFormat _currentFormat;
    private string? _archiveComment;   // 包级注释（ZIP EOCD / RAR5 归档注释 / 7z SFX 配置），由目录树「注释」节点展示
    private bool _isViewingArchiveComment;   // 预览区当前是否处于「查看包注释」显式模式（issue #85）
    private string? _archiveCommentTitle;    // 注释预览标题（归档注释 / SFX 配置）
    private bool _archiveCommentIsSfxConfig; // 当前注释文本是否来自 SFX 覆盖层配置段（切语言时重算标题用）
    private bool _suppressFolderSync;        // 代码同步目录树高亮时抑制 OnSelectedFolderChanged 重入
    private IReadOnlyList<ArchiveItem>? _allRawItems;
    private int _previewLoadVersion;
    private bool _isProgrammaticFilter;

    // ── Navigation history stacks ──
    private readonly List<string> _backStack = new();
    private readonly List<string> _forwardStack = new();

    /// <summary>
    /// 可由 View 设置的全选回调（DataGrid.SelectAll）。
    /// </summary>
    public Action? SelectAllEntriesAction { get; set; }

    /// <summary>
    /// 可由 View 设置的反选回调。
    /// </summary>
    public Action? InvertSelectionAction { get; set; }

    /// <summary>
    /// 由 View 设置的对话框回调。返回选择的文件路径，取消返回 null。
    /// </summary>
    public Func<Task<string?>>? GetOpenFilePath { get; set; }

    /// <summary>
    /// 由 View 设置的对话框回调，用于打开设置窗口。
    /// </summary>
    public Func<Task>? ShowSettingsWindow { get; set; }

    /// <summary>
    /// 由 View 设置的「保存布局」回调。View 负责读取内容区 Grid 的列宽与预览尺寸并写盘
    /// （目录树/文件列表列宽 + 预览面板各位置记忆尺寸）。
    /// </summary>
    public Action? SaveLayoutAction { get; set; }

    /// <summary>
    /// 由 View 设置的密码对话框回调。参数为压缩包路径，返回 <see cref="PasswordDialogResponse"/> 或取消时返回 null。
    /// </summary>
    public Func<string, Task<PasswordDialogResponse?>>? ShowPasswordDialog { get; set; }

    /// <summary>
    /// 「其他代码页…」输入框：返回用户填的代码页数字（null = 取消）。
    /// 「其他…」不是一个可解析的编码键，必须问出数字才能变成 other:n。
    /// </summary>
    public Func<Task<int?>>? ShowCodePageInputDialog { get; set; }

    /// <summary>
    /// 由 View 设置的「查看已匹配密码」对话框回调。参数为密码条目与压缩包文件名（仅展示用），无返回值。
    /// </summary>
    public Func<Core.PasswordEntry, string, Task>? ShowMatchedPasswordDialog { get; set; }

    /// <summary>
    /// 解压设置对话框回调。参数为待解压的压缩包路径；确认后的执行由回调内部完成
    /// （设置窗口产出 <see cref="Models.ConfirmOutcome{T}"/> 载荷 → 注入的解压会话执行 → 结局分支），
    /// 命令本身不再回读对话框状态。
    /// </summary>
    public Func<IReadOnlyList<string>, Task>? ShowExtractSettingsDialog { get; set; }

    /// <summary>
    /// 解压目标文件夹选择回调。传入待解压条目、初始路径、当前浏览目录（压缩包内）与保留完整路径设置，
    /// 返回所选结果（目标目录 <c>DestPath</c> + 对话框内「保留完整路径」勾选值 <c>PreserveFullPath</c>），取消返回 null。
    /// </summary>
    /// <summary>条目选择入口（右键「解压到」/ 拖拽兜底）：返回 true = 已确认并执行，false = 用户取消。</summary>
    /// <param name="allEntries">整包条目（预览树与过滤统计用）。</param>
    /// <param name="presetEntries">本次实际解压的条目子集（写进载荷 SelectedEntries）。</param>
    /// <param name="explicitStripRoot">
    /// 原始选中项恰为一个目录时它在包内的完整路径（下拉「去根（路径）」档的路径，不默认选中）；否则 null。
    /// </param>
    public Func<IReadOnlyList<ArchiveItem>, IReadOnlyList<ArchiveItem>, string?, string, string?, string?, Task<bool>>? ShowExtractEntryPicker { get; set; }

    /// <summary>
    /// 压缩设置对话框回调。参数为预填的源路径；确认后的执行由回调内部完成
    /// （设置窗口产出 <see cref="Models.ConfirmOutcome{T}"/> 载荷 → 会话执行 → 结局分支），
    /// 命令本身不再回读对话框状态。
    /// </summary>
    public Func<IReadOnlyList<string>, Task>? ShowCompressSettingsDialog { get; set; }

    /// <summary>
    /// 压缩冲突对话框回调。从后台线程调用，返回用户选择的冲突处理方式。
    /// 实现需通过 <see cref="Avalonia.Threading.Dispatcher.UIThread"/> 切换到 UI 线程显示对话框。
    /// 返回值为 (处理方式, 用户自定义文件名, 是否应用到全部)。
    /// </summary>
    public Func<CompressConflictInfo, Task<(Core.Abstractions.CompressConflictAction Action, string? CustomName, bool ApplyToAll)>>? ShowCompressConflictDialog { get; set; }

    /// <summary>
    /// 解压文件冲突对话框回调。从解压引擎的后台线程调用，
    /// 返回用户对单个文件冲突的处理方式，以及是否应用到全部。
    /// 实现需切换到 UI 线程显示对话框。
    /// </summary>
    public Func<FileConflictInfo, (FileConflictAction Action, bool ApplyToAll)>? ShowExtractFileConflictDialog { get; set; }

    /// <summary>
    /// 异步版的文件冲突回调。返回用户对冲突的处理方式和是否应用到全部。
    /// 此回调可在后台线程中 await，适用于 Avalonia 的异步对话框模式。
    /// </summary>
    public Func<FileConflictInfo, Task<(FileConflictAction Action, bool ApplyToAll)>>? ShowExtractFileConflictDialogAsync { get; set; }

    /// <summary>
    /// 添加文件冲突对话框回调（添加到压缩包场景）。与解压冲突同签名，标题用「添加冲突」。
    /// </summary>
    public Func<FileConflictInfo, Task<(FileConflictAction Action, bool ApplyToAll)>>? ShowAddFileConflictDialogAsync { get; set; }

    /// <summary>
    /// 密码管理器窗口回调。
    /// </summary>
    public Func<Task>? ShowPasswordManager { get; set; }

    /// <summary>
    /// 关于对话框回调。
    /// </summary>
    public Func<Task>? ShowAboutDialog { get; set; }

    /// <summary>
    /// 捐赠对话框回调。
    /// </summary>
    public Func<Task>? ShowDonateDialog { get; set; }

    /// <summary>
    /// 收藏管理器窗口回调。
    /// </summary>
    public Func<Task>? ShowFavoritesDialog { get; set; }

    /// <summary>
    /// 由 View 设置的回调，用于复制文字到剪贴板。
    /// </summary>
    public Func<string, Task>? CopyToClipboard { get; set; }

    /// <summary>
    /// 运行带进度窗口的操作。View 负责创建进度窗口、显示、执行操作、关闭窗口。
    /// filePaths 非空时显示批处理文件列表（始终可见，单文件也显示）。
    /// </summary>
    public Func<string, IReadOnlyList<string>?, Func<IProgress<ArchiveProgress>, CancellationToken, Task>, Task<bool>>? RunWithProgress { get; set; }

    /// <summary>
    /// 下一次 <see cref="RunWithProgress"/> 的操作说明行文案（读取后立即复位，null = 不显示）。
    /// 用于「整包重写、无逐条目回调」的操作（如删除）：进度窗显示一行真实影响面，
    /// 而不是播种 N 行永远停在 ⏳ 的假进度。
    /// </summary>
    public string? PendingOperationNote { get; set; }

    /// <summary>测试流标记：传给进度窗口自动按下 📌（D10 触发点 3，完成后不自动关闭）。</summary>
    public bool PendingTestFlow { get; set; }

    /// <summary>
    /// 下一次 <see cref="RunWithProgress"/> 是否按**压缩**流程呈现（读取后立即复位）。
    /// </summary>
    /// <remarks>
    /// 压缩对话框与 CLI 两条主路径由 <c>CompressSession</c> / <c>App.CliCompress</c> 自己设
    /// <c>ProgressWindow.IsCompressFlow</c>，不走这里；本字段专为**追加文件**（<see cref="AddFilesToArchiveAsync"/>）
    /// 这类走 <see cref="RunWithProgress"/> 的压缩类操作补位 —— 它此前从未置位，进度窗一直按解压口径
    /// 渲染（压缩率三张卡不显示，而条目级「已覆盖」卡反而出现且恒 0）。
    /// </remarks>
    public bool PendingCompressFlow { get; set; }

    /// <summary>完成回调：RunWithProgress 在关窗决策前把最终状态写进进度窗口（spec §9.4 测试结果通道）。</summary>
    public Action<ProgressWindow>? PendingCompletedCallback { get; set; }

    /// <summary>最近一次 RunWithProgress 创建的进度窗口（后置开关消费点回读最终值用，spec §11.3）。</summary>
    public ProgressWindow? LastProgressWindow { get; set; }

    /// <summary>待声明的解压后置开关能力位 + 对话框初值（RunWithProgress 消费，默认 false/null，spec §11.2）。</summary>
    public (bool OpenFolder, bool DeleteArchive, bool? OpenFolderSeed)? PendingExtractPostActions { get; set; }

    /// <summary>
    /// 待声明的「冲突时:」能力位（RunWithProgress 消费，用完即清）。
    /// 只允许在「已把窗口下拉作为实时策略源传给引擎」的入口置位 —— 否则会出现
    /// 下拉能改、引擎不读的死开关（见 <c>progress-window-conflict-policy</c> 的不变量）。
    /// </summary>
    public ConflictPolicyFlow? PendingConflictPolicyFlow { get; set; }

    /// <summary>
    /// 由 View 设置的批处理状态上报回调（索引 + 状态）。
    /// 操作闭包内可将其作为 onItemStatus 传给引擎，实时更新批处理列表项状态。
    /// </summary>
    public Action<int, BatchItemStatus>? BatchStatusReporter { get; set; }

    /// <summary>
    /// 由 View 设置的批处理输出路径上报回调（索引 + 冲突解决后的最终输出路径）。
    /// 操作闭包内可将其作为 onItemOutputPath 传给引擎：自动重命名/手输包名后，
    /// 进度窗口顶部的「压缩包列表」据此把旧包名改成实际写出的包名。
    /// </summary>
    public Action<int, string>? BatchOutputPathReporter { get; set; }

    /// <summary>
    /// 由 View 设置的文件选择回调。返回选中的文件路径列表，取消返回 null。
    /// </summary>
    public Func<Task<IReadOnlyList<string>?>>? GetOpenFilePaths { get; set; }

    /// <summary>
    /// 由 View 设置的注释编辑对话框回调。参数为现有注释文字，返回新注释或 null=取消。
    /// </summary>
    public Func<string?, Task<string?>>? ShowCommentDialog { get; set; }

    /// <summary>
    /// 由 View 设置的打开文件夹对话框回调。参数为文件夹路径，返回 true 表示已打开。
    /// </summary>
    public Func<string, Task<bool>>? ShowOpenFolderDialog { get; set; }


    // ── i18n ──

    [ObservableProperty]
    private string _currentLanguage = LocalizationManager.CurrentLanguageCode;

    [ObservableProperty]
    private Dictionary<string, string> _localizedStrings = new();

    [RelayCommand]
    private void SwitchLanguage(string? lang)
    {
        LocalizationManager.CurrentLanguage = lang switch
        {
            "zh-CN" => AppLanguage.Chinese,
            "zh-TW" => AppLanguage.TraditionalChinese,
            "en" => AppLanguage.English,
            // 未知参数时在三种语言间循环
            _ => LocalizationManager.CurrentLanguage switch
            {
                AppLanguage.Chinese => AppLanguage.English,
                AppLanguage.English => AppLanguage.TraditionalChinese,
                _ => AppLanguage.Chinese,
            },
        };
        CurrentLanguage = LocalizationManager.CurrentLanguageCode;

        // Persist so the selection survives restart (AppSettings uses "zh"/"en"/"zh-TW")
        _appSettings.Language = LocalizationManager.ToSettingsCode(LocalizationManager.CurrentLanguage);
        SaveSetting(s => s.Language = _appSettings.Language);

        UpdateLocalizedStrings();
    }

    /// <summary>
    /// 供 View（设置窗口关闭后）刷新全部本地化字符串与当前主题菜单文案。
    /// </summary>
    public void RefreshLocalizedStrings() => UpdateLocalizedStrings();

    private void UpdateLocalizedStrings()
    {
        Title = LocalizationManager.T("App_Title");
        if (CurrentArchivePath != null)
        {
            Title = $"{LocalizationManager.T("App_Title")} - {Path.GetFileName(CurrentArchivePath)}";
        }
        // 工具栏密码按钮 tooltip 跟随语言切换（三态文案）
        UpdateToolbarPasswordState();

        var newDict = new Dictionary<string, string>();
        var keys = new[]
        {
            "Menu_File", "Menu_OpenArchive", "Menu_CloseArchive", "Menu_OpenArchiveLocation", "Menu_Refresh", "Menu_Settings", "Menu_Exit",
            "Menu_Edit", "Menu_View", "Menu_ToggleTheme", "Menu_Language", "Menu_LangChinese", "Menu_LangTraditionalChinese", "Menu_LangEnglish",
            "Menu_Help", "Menu_Tools",
            "Menu_ExtractArchive", "Menu_ExtractHere", "Menu_ExtractToName",
            "Menu_NewArchive", "Menu_PasswordManager", "Menu_About", "Menu_Donate",
            "Toolbar_Open", "Toolbar_Extract", "Toolbar_Compress",
            "Toolbar_Filter", "Toolbar_Preview",
            "Toolbar_NameEncoding", "Toolbar_NameEncoding_Auto", "Toolbar_NameEncoding_System", "Toolbar_NameEncoding_Other",
            "Menu_Toolbar",
            "Menu_DataBars", "Menu_SepDirBaseline", "Menu_InfoPanelOrientation", "Menu_ShowInfoPanel",
            "Menu_ShowPreviewPanel", "Menu_SaveLayout", "Menu_ListLayout", "Menu_CheckboxMode",
            "Filter_Search", "Filter_Exclude", "Filter_DateFrom", "Filter_DateTo",
            "Filter_SizeMin", "Filter_SizeMax", "Filter_ShowSubfolders", "Filter_ClearAll",
            "Filter_PickDateFrom", "Filter_PickDateTo", "Filter_PickSizeMin", "Filter_PickSizeMax",
            "Filter_MatchModeSubstring", "Filter_MatchModeWildcard",
            "Status_Selected",
            "Tree_Browse",
            "DataGrid_Name", "DataGrid_Size", "DataGrid_Compressed", "DataGrid_Modified", "DataGrid_Ratio",
            "App_Title",
            "Main_DropHint",
            "Main_ArchiveUnavailable_Reload", "Main_ArchiveUnavailable_Close",
            "Ctx_Extract", "Ctx_ExtractSelectedHere", "Ctx_ExtractSelectedTo", "Ctx_SmartExtract", "Ctx_ExtractTo",
            "Ctx_CopyName", "Ctx_CopyPath", "Ctx_Test", "Ctx_Delete",
        "Menu_CheckAllVisible", "Menu_InvertChecked", "Menu_ClearChecked",
            "Menu_SmartExtract", "Menu_TestArchive", "Menu_AddFiles", "Menu_DeleteFiles", "Menu_ArchiveComment",
            "Toolbar_SmartExtract", "Toolbar_Test", "Toolbar_AddFiles", "Toolbar_DeleteFiles","Toolbar_ExtractSelected","Toolbar_ExtractArchive",
            "Tooltip_Open", "Tooltip_Extract", "Tooltip_ExtractSelectedHere", "Tooltip_ExtractSelectedTo", "Tooltip_NewArchive",
            "Tooltip_Filter", "Tooltip_Preview", "Tooltip_SmartExtract", "Tooltip_Test",
            "Tooltip_AddFiles", "Tooltip_DeleteFiles", "Tooltip_Subfolders",
            "Preview_Result_LoadingMore", "Preview_Result_SkeletonProgress",
            "Status_AddComplete", "Status_DeleteComplete", "Status_TestOK", "Status_TestFailed",
            "Status_CommentSaved", "Status_SmartExtractAddedRoot", "Status_SmartExtractStrippedRoot",
            "Status_SmartExtractUnchanged",
            "Status_CommentNotSupported", "Status_ConfirmDelete",
            "Status_ExtractComplete",
            "Status_Copied", "Status_EntryTested", "Status_CommentSaveFailed", "Status_FileNotFound",
            "Status_OpeningArchive",
            "Status_TestingEntry", "Status_TestingArchive", "Status_SmartExtracting",
            "Status_AddingFiles", "Status_DeletingFiles", "Status_Entries",
            "Main_NoRecentFiles", "Main_ClearRecentFiles", "Main_RecentFiles",
            "Main_Favorites", "Main_IconTestTitle", "Main_UiTestTitle",
            "Toolbar_Password",
            "Menu_Test",
            "Tree_ExpandAll", "Tree_CollapseAll", "Tree_ExpandToCurrent", "Tree_AutoExpand", "Tree_Filter",
            "Nav_GoRoot", "Nav_GoBack", "Nav_GoForward", "Nav_GoUp",
            "Toolbar_CopyName", "Toolbar_Refresh",
            "Toolbar_SelectAll", "Toolbar_InvertSelection", "Toolbar_ViewMode", "Toolbar_LayoutMode",
            "ViewMode_All", "ViewMode_Files", "ViewMode_Dirs",
            "LayoutMode_Details", "LayoutMode_Tile", "LayoutMode_Content", "LayoutMode_CycleTip",
            "Test_AboutWindow", "Test_SettingsWindow", "Test_PasswordManager",
            "Test_DonationDialog", "Test_LogPrivacyHelp", "Test_PasswordHelp",
            "Test_CommentDialog", "Test_PasswordEditDialog", "Test_PasswordDialog",
            "Test_ProgressWindow", "Test_ErrorDialog",
            "Test_CompressSettings", "Test_ExtractSettings",
            "Test_CompressConflict", "Test_ConflictDialog", "Test_MatchedPassword",
            "Test_AddFavoriteDialog", "Test_AppMessageBox",
            "Test_ArchiveCommentDialog",
            "Test_ElevationDialog", "Test_ElevationFailedDialog", "Test_ElevationInfoDialog",
            "Test_FavoriteManagerWindow",
            "FavMgr_OpenManager"
        };
        foreach (var key in keys)
        {
            newDict[key] = LocalizationManager.T(key);
        }

        // 主题菜单项显示当前主题状态（三态）
        var themeLabel = _appSettings.Theme switch
        {
            "Light" => LocalizationManager.T("Settings_Appearance_Theme_Light"),
            "Dark" => LocalizationManager.T("Settings_Appearance_Theme_Dark"),
            _ => LocalizationManager.T("Settings_Appearance_Theme_System"),
        };
        newDict["Menu_ToggleTheme"] = LocalizationManager.T("Menu_ToggleThemeFormat", themeLabel);

        LocalizedStrings = newDict;
        OnPropertyChanged(nameof(LocalizedStrings));
        // 代码页下拉的「自动检测 / 系统默认 / 其他…」文案跟随语言重建
        CultureChangedForNameEncoding();
        OnPropertyChanged(nameof(ViewModeLabel));
        OnPropertyChanged(nameof(LayoutModeLabel));
        OnPropertyChanged(nameof(CheckedSummary));
        OnPropertyChanged(nameof(CheckboxModeLabel));

        // Refresh match mode options display text
        MatchModeOptions.Clear();
        MatchModeOptions.Add(new FilterMatchModeInfo { Value = FilterMatchMode.Substring, Display = LocalizationManager.T("Filter_MatchModeSubstring") });
        MatchModeOptions.Add(new FilterMatchModeInfo { Value = FilterMatchMode.Wildcard, Display = LocalizationManager.T("Filter_MatchModeWildcard") });
        // Restore selection after refresh
        SelectedMatchModeOption = MatchModeOptions.FirstOrDefault(o => o.Value == FilterMatchMode);
    }

    public PreviewViewModel Preview { get; } = new();

    /// <summary>预览面板控件树需要就绪（首次预览请求兜底触发；View 侧订阅 EnsurePreviewPanel）。</summary>
    public event Action? PreviewPanelNeeded;

    [ObservableProperty]
    private string _title = "MantisZip";

    [ObservableProperty]
    private string? _currentArchivePath;

    partial void OnCurrentArchivePathChanged(string? value)
    {
        // 同步预览面板当前压缩包路径，供「输入密码」按钮的 CanExecute 判断使用
        Preview.CurrentPreviewFilePath = value;
        // 换包后引擎能力位可能变化（zip ↔ tar / 单文件 ↔ 分卷），一并刷新删除入口可用性
        OnPropertyChanged(nameof(CanDeleteEntries));
        OnPropertyChanged(nameof(CanAddEntries));
        OnPropertyChanged(nameof(IsCurrentVolumeSet));
    }

    /// <summary>
    /// 当前压缩包是否为分卷集（<c>.7z.001</c> / <c>.zip.001</c> / <c>.z01</c> / <c>.r00</c> …）。
    /// </summary>
    /// <remarks>
    /// 分卷包**只能读不能改**：7z.dll 能串卷解压，但不支持往多卷集里增删条目（SharpCompress 连读都不支持）。
    /// 有效格式解析后分卷会被标成 SevenZip，而 <c>CanAdd(SevenZip)</c> / <c>CanDelete(SevenZip)</c> 都是 true，
    /// 所以增删入口必须额外按这一位拦一次，否则会把「打开分卷包」变成「写入多卷集」。
    /// </remarks>
    public bool IsCurrentVolumeSet =>
        CurrentArchivePath != null && ArchiveVolumeSet.HasVolumeSuffix(CurrentArchivePath);

    [ObservableProperty]
    private bool _isArchiveLoaded;

    /// <summary>
    /// 当前压缩包是否支持删除条目（TAR/GZ 等只读格式为 false）。
    /// 三处删除入口（工具栏 / 编辑菜单 / 右键菜单）据此禁用，
    /// 避免用户点了才吃 <c>NotSupportedException</c>。
    /// </summary>
    public bool CanDeleteEntries =>
        IsArchiveLoaded
        && !IsArchiveUnavailable
        && CurrentArchivePath != null
        && !IsCurrentVolumeSet
        && (ArchiveEngineFactory.GetEngineByExtension(CurrentArchivePath)?.CanDelete(_currentFormat) ?? false);

    /// <summary>
    /// 当前压缩包是否支持追加条目（分卷集与 TAR/GZ 等只读格式为 false）。工具栏「添加文件」据此禁用。
    /// </summary>
    /// <remarks>
    /// 与 <see cref="CanDeleteEntries"/> 同一套能力位 + 分卷位：分卷集有效格式是 SevenZip，而
    /// <c>CanAdd(SevenZip)</c> 为 true —— 光看格式会把「只读的多卷集」显示成可写。
    /// </remarks>
    public bool CanAddEntries =>
        IsArchiveLoaded
        && !IsArchiveUnavailable
        && CurrentArchivePath != null
        && !IsCurrentVolumeSet
        && (ArchiveEngineFactory.GetEngineByExtension(CurrentArchivePath)?.CanAdd(_currentFormat) ?? false);

    // 能力位随「压缩包加载状态」刷新（格式 `_currentFormat` 在 RefreshArchive 中先于本字段赋值）
    partial void OnIsArchiveLoadedChanged(bool value)
    {
        OnPropertyChanged(nameof(CanDeleteEntries));
        OnPropertyChanged(nameof(CanAddEntries));
        // 代码页按钮是否可用取决于「已开包 + 格式」：载入成功分支里通知 CanChangeNameEncoding 时
        // IsArchiveLoaded 还是 false，只靠那一处通知会让按钮永久停在置灰态（2026-11-02 实测）
        OnPropertyChanged(nameof(CanChangeNameEncoding));
    }

    // ── 当前压缩包在磁盘上的可用性（打开中被删除 / 被替换） ─────────────────────────────
    //
    // 背景（2026-10-30）：解压时勾选「解压完成后删除压缩包」后，主窗口仍保持「压缩包已打开」，
    // 之后所有读写入口都落到一个已不存在的路径；被别的软件删除、杀毒隔离、网盘同步搬走同理。
    // 由 ArchiveFileGuard 监视磁盘，这里只负责把状态映射成界面（只读横幅 + 入口拦截）。

    /// <summary>当前压缩包的磁盘可用性（见 <see cref="ArchiveFileGuard"/>）。</summary>
    [ObservableProperty]
    private ArchiveAvailability _archiveAvailability = ArchiveAvailability.Available;

    partial void OnArchiveAvailabilityChanged(ArchiveAvailability value) => NotifyArchiveAvailabilityProperties();

    /// <summary>压缩包已不在磁盘上（含被替换）——界面进入只读提示态，所有读写入口预检都会拦下。</summary>
    public bool IsArchiveUnavailable =>
        IsArchiveLoaded && ArchiveAvailability is ArchiveAvailability.Missing or ArchiveAvailability.Replaced;

    /// <summary>是「被替换」而不是「被删除」（决定横幅文案）。</summary>
    public bool IsArchiveReplaced =>
        IsArchiveLoaded && ArchiveAvailability == ArchiveAvailability.Replaced;

    /// <summary>只读横幅标题。</summary>
    public string ArchiveAvailabilityTitleText => LocalizationManager.T(
        IsArchiveReplaced ? "Main_ArchiveReplaced_Title" : "Main_ArchiveMissing_Title");

    /// <summary>只读横幅说明（带当前路径，便于用户确认是哪一个包）。</summary>
    public string ArchiveAvailabilityDetailText => LocalizationManager.T(
        IsArchiveReplaced ? "Main_ArchiveReplaced_Detail" : "Main_ArchiveMissing_Detail",
        CurrentArchivePath ?? string.Empty);

    private void NotifyArchiveAvailabilityProperties()
    {
        OnPropertyChanged(nameof(IsArchiveUnavailable));
        OnPropertyChanged(nameof(IsArchiveReplaced));
        OnPropertyChanged(nameof(ArchiveAvailabilityTitleText));
        OnPropertyChanged(nameof(ArchiveAvailabilityDetailText));
        OnPropertyChanged(nameof(CanDeleteEntries));
        OnPropertyChanged(nameof(CanAddEntries));
    }

    private ArchiveFileGuard? _archiveGuard;

    /// <summary>守卫最近写进 <see cref="StatusMessage"/> 的那句话（状态恢复时只清它，不覆盖别的提示）。</summary>
    private string? _guardStatusMessage;

    /// <summary>为刚打开的压缩包建立磁盘监视（会先释放上一份）。</summary>
    private void AttachArchiveGuard(string archivePath)
    {
        DetachArchiveGuard();
        ArchiveAvailability = ArchiveAvailability.Available;
        _guardStatusMessage = null;

        var guard = ArchiveFileGuard.TryCreate(archivePath);
        if (guard == null)
            return;

        guard.AvailabilityChanged += OnArchiveGuardAvailabilityChanged;
        _archiveGuard = guard;
    }

    private void DetachArchiveGuard()
    {
        if (_archiveGuard == null)
            return;

        _archiveGuard.AvailabilityChanged -= OnArchiveGuardAvailabilityChanged;
        _archiveGuard.Dispose();
        _archiveGuard = null;
    }

    private void OnArchiveGuardAvailabilityChanged(object? sender, ArchiveAvailability availability)
        => ApplyArchiveAvailability(availability);

    /// <summary>
    /// 把守卫状态映射到界面（internal 供测试直接驱动）。
    /// 状态恢复 <see cref="ArchiveAvailability.Available"/> 时只清掉守卫自己写下的状态提示，
    /// 避免「磁盘上的压缩包已被替换，建议重新打开」一直残留到下一次操作。
    /// </summary>
    internal void ApplyArchiveAvailability(ArchiveAvailability availability)
    {
        ArchiveAvailability = availability;

        switch (availability)
        {
            case ArchiveAvailability.Missing:
                _guardStatusMessage = LocalizationManager.T("Status_ArchiveMissing");
                StatusMessage = _guardStatusMessage;
                break;

            case ArchiveAvailability.Replaced:
                _guardStatusMessage = LocalizationManager.T("Status_ArchiveReplaced");
                StatusMessage = _guardStatusMessage;
                break;

            case ArchiveAvailability.Available:
                if (StatusMessage == _guardStatusMessage)
                    StatusMessage = null;
                _guardStatusMessage = null;
                break;
        }
    }

    /// <summary>
    /// 入口守卫：确认当前压缩包仍可操作。返回 false 时已经写好状态提示，调用方直接 return。
    /// </summary>
    public bool EnsureArchiveAvailable()
    {
        if (!IsArchiveLoaded || CurrentArchivePath == null)
            return true;

        _archiveGuard?.Check();
        if (ArchiveAvailability is ArchiveAvailability.Missing or ArchiveAvailability.Replaced)
            return false;

        // watcher 可能没建起来（分卷被删 / 目录一开始就不存在），这里再兜一次。
        if (File.Exists(CurrentArchivePath))
            return true;

        ApplyArchiveAvailability(ArchiveAvailability.Missing);
        return false;
    }

    /// <summary>
    /// 刷新专用守卫：被替换也放行（刷新就是从磁盘重读，是最安全的恢复动作），只有文件真没了才拦。
    /// 添加 / 删除 / 解压等写操作仍走 <see cref="EnsureArchiveAvailable"/>，替换态一律拦下。
    /// </summary>
    internal bool EnsureArchiveRefreshable()
    {
        if (!IsArchiveLoaded || CurrentArchivePath == null)
            return true;

        _archiveGuard?.Check();
        if (ArchiveAvailability == ArchiveAvailability.Missing)
            return false;

        if (File.Exists(CurrentArchivePath))
            return true;

        ApplyArchiveAvailability(ArchiveAvailability.Missing);
        return false;
    }


    /// <summary>
    /// 解压收尾后核对源包：本次把源包删掉了就直接关闭压缩包，避免界面继续停留在已不存在的包上。
    /// </summary>
    public void SyncArchiveStateAfterExtract()
    {
        if (!IsArchiveLoaded || CurrentArchivePath == null)
            return;

        if (File.Exists(CurrentArchivePath))
        {
            _archiveGuard?.Check();
            return;
        }

        CloseArchiveAfterRemoval();
    }

    /// <summary>关闭压缩包并提示「已移入回收站」（自己删包这条路径）。</summary>
    private void CloseArchiveAfterRemoval()
    {
        ClearArchiveInternal();
        Title = LocalizationManager.T("App_Title");
        StatusMessage = LocalizationManager.T("Status_ArchiveMovedToRecycleBin");
    }

    /// <summary>只读横幅上的「关闭压缩包」。</summary>
    [RelayCommand]
    private void DismissUnavailableArchive() => CloseArchiveAfterRemoval();

    /// <summary>只读横幅上的「重新打开」：文件回得来（回收站还原 / 网盘同步回来）就重载。</summary>
    [RelayCommand]
    private async Task ReopenUnavailableArchive()
    {
        if (CurrentArchivePath is null)
            return;

        if (!File.Exists(CurrentArchivePath))
        {
            StatusMessage = LocalizationManager.T("Status_ArchiveMissing");
            return;
        }

        await LoadArchiveAsync(CurrentArchivePath);
    }

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _statusMessage;

    /// <summary>密码状态文字：为空=无加密；"已匹配"或"已加密"。</summary>
    [ObservableProperty]
    private string? _passwordStatusMessage;

    /// <summary>密码状态图标 Geometry：为空=无加密。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPasswordStatus))]
    private object? _passwordStatusIcon;

    /// <summary>是否有密码状态显示。</summary>
    public bool HasPasswordStatus => PasswordStatusIcon != null;

    /// <summary>目录/文件统计："3 dirs, 15 files"。</summary>
    [ObservableProperty]
    private string _dirStats = string.Empty;

    /// <summary>过滤统计："12/20"（显示数/总数），无过滤时为空。</summary>
    [ObservableProperty]
    private string _filterStats = string.Empty;

    /// <summary>编码信息："UTF-8" 或压缩包编码。</summary>
    [ObservableProperty]
    private string _encodingInfo = string.Empty;

    [ObservableProperty]
    private ArchiveItemModel? _selectedEntry;

    /// <summary>
    /// Get all raw archive items (for drag-drop item expansion).
    /// </summary>
    public IReadOnlyList<ArchiveItem> GetAllRawItems()
    {
        return _allRawItems ?? Array.Empty<ArchiveItem>();
    }

    /// <summary>
    /// Get the session password for a given archive path.
    /// </summary>
    public string? GetSessionPassword(string archivePath)
    {
        _sessionPasswords.TryGetValue(GetSessionPasswordKey(archivePath), out var pwd);
        return pwd;
    }


    /// <summary>
    /// 当前选中的条目列表（由 View 的 SelectionChanged 同步）。
    /// <para>
    /// 与 <see cref="CheckedEntries"/> 是**两套独立状态**（2026-11-03 起）：选区决定复制 / 解压 / 拖拽 / 右键操作的作用对象，
    /// 勾选只决定批量删除与状态栏摘要。复选框模式下用 Ctrl/Shift 建立选区后点复选框，可以把整组一起切换。
    /// </para>
    /// </summary>
    public List<ArchiveItemModel> SelectedEntries { get; } = new();

    /// <summary>
    /// 当前**已勾选**的条目（跨目录累积）。唯一事实源仍是行模型上的 <see cref="ArchiveItemModel.IsChecked"/>，
    /// 这个列表只是它的投影，供状态栏摘要与批量删除使用。
    /// </summary>
    public List<ArchiveItemModel> CheckedEntries { get; } = new();

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private FolderNode? _folderTreeRoot;

    [ObservableProperty]
    private FolderNode? _selectedFolder;

    /// <summary>
    /// TreeView 的 ItemsSource：包含根节点的集合，确保根节点（压缩包名）可见。
    /// 当 FolderTreeRoot 更新时同步更新此集合。
    /// </summary>
    public ObservableCollection<FolderNode> FolderTreeItems { get; } = [];

    [ObservableProperty]
    private string? _currentFolder;

    /// <summary>
    /// 文件名代码页键（取值见 <see cref="NameEncodingCatalog"/>）：默认 <c>auto</c>，
    /// 用户可在主工具栏手动指定。切换后必须重新载入条目列表 —— 列表名是解压/预览/拖拽的唯一主键，
    /// 只改显示会导致解压错名，所以本属性只由 <see cref="ChangeNameEncodingAsync"/> 改写。
    /// </summary>
    [ObservableProperty]
    private string _archiveNameEncoding = NameEncodingCatalog.Auto;

    /// <summary>上一次载入实际使用的编码键（自动检测结果或用户指定值），供工具栏回显。</summary>
    [ObservableProperty]
    private string? _resolvedNameEncodingKey;

    /// <summary>传给引擎的编码键：<c>auto</c> 传 null（走引擎自带启发式检测）。</summary>
    internal string? NameEncodingRequestKey =>
        NameEncodingCatalog.IsAuto(ArchiveNameEncoding) ? null : ArchiveNameEncoding;

    /// <summary>
    /// 全量解压时把当前代码页透传给引擎：手动选了代码页就必须按同一口径打开，
    /// 否则列表名正确、解出来的文件名却是乱码。null = 自动检测（与改造前完全一致）。
    /// </summary>
    private ArchiveOptions? NameEncodingReadOptions() =>
        NameEncodingRequestKey is null ? null : new ArchiveOptions { ReadEncoding = NameEncodingRequestKey };

    /// <summary>
    /// 主工具栏代码页按钮是否可用：只有按名字解码的格式（ZIP / TAR / GZ）才需要；
    /// 7z/RAR 的条目名是 UTF-16，没有代码页问题 —— 此时按钮**置灰而不隐藏**（2026-11-02 用户要求，
    /// 工具栏不因格式切换而跳动）。
    /// </summary>
    public bool CanChangeNameEncoding =>
        IsArchiveLoaded && _currentFormat is ArchiveFormat.Zip or ArchiveFormat.Tar or ArchiveFormat.GZip;

    /// <summary>
    /// 代码页下拉选项（自动 / 系统默认 / 常用编码 / 其他…）。文案随语言切换重建，见 <see cref="CultureChangedForNameEncoding"/>。
    /// </summary>
    [ObservableProperty]
    private IReadOnlyList<NameEncodingOption> _nameEncodingOptions = NameEncodingOption.BuildDefault();

    /// <summary>工具栏按钮下方的文字：当前选中的编码项（自动检测 / 系统默认 / GBK / 其他…950）。</summary>
    public string NameEncodingDisplay
    {
        get
        {
            foreach (var option in NameEncodingOptions)
            {
                if (string.Equals(option.Key, ArchiveNameEncoding, StringComparison.OrdinalIgnoreCase))
                    return option.Display;
            }

            // 「其他代码页…」选过之后 ArchiveNameEncoding 是 other:950 这类值，选项里只有占位 other
            return NameEncodingCatalog.IsAuto(ArchiveNameEncoding)
                ? LocalizationManager.T("Toolbar_NameEncoding_Auto")
                : ArchiveNameEncoding;
        }
    }

    /// <summary>
    /// 图标右下角徽章文字：本次载入**实际生效**的编码（自动检测出来的值也算），
    /// 空串 = 不显示徽章（未打开压缩包，或还没拿到结果）。
    /// </summary>
    public string NameEncodingBadgeText => NameEncodingOption.ShortLabel(ResolvedNameEncodingKey);

    /// <summary>是否要画徽章（避免空 Border 占位）。</summary>
    public bool HasNameEncodingBadge => NameEncodingBadgeText.Length > 0;

    /// <summary>工具栏按钮的 Tooltip：名称 + 实际生效的编码（含完整名称，徽章只放短标记）。</summary>
    public string NameEncodingToolTip
    {
        get
        {
            var title = LocalizationManager.T("Toolbar_NameEncoding");
            if (string.IsNullOrEmpty(ResolvedNameEncodingKey))
                return title;

            var detected = NameEncodingOption.ShortLabel(ResolvedNameEncodingKey);
            if (detected.Length == 0)
                return title;

            return $"{title}\n{LocalizationManager.T("Toolbar_NameEncoding_Detected", detected)}";
        }
    }

    /// <summary>
    /// 切换文件名代码页：先记下新键，再按 <see cref="RefreshArchive"/> 的路子重载并尽量停在原目录。
    /// </summary>
    /// <param name="key">编码键（<c>auto</c> / <c>system</c> / <c>gbk</c> / <c>other:950</c> …）。</param>
    [RelayCommand]
    private async Task ChangeNameEncodingAsync(string? key)
    {
        if (string.IsNullOrEmpty(key) || string.Equals(key, ArchiveNameEncoding, StringComparison.Ordinal))
            return;
        if (!CanChangeNameEncoding)
            return;

        if (string.Equals(key, NameEncodingOption.OtherPlaceholder, StringComparison.Ordinal))
        {
            if (ShowCodePageInputDialog == null)
                return;

            var codePage = await ShowCodePageInputDialog();
            if (codePage is null or <= 0)
                return;

            key = $"{NameEncodingCatalog.OtherPrefix}{codePage}";
            if (string.Equals(key, ArchiveNameEncoding, StringComparison.Ordinal))
                return;
        }

        ArchiveNameEncoding = key;
        // 复用「刷新压缩包」：它会重新载入条目并尽量恢复到原来的目录/条目
        await RefreshArchive();
    }

    /// <summary>
    /// 语言切换后重建代码页下拉（"自动检测"/"系统默认"等文案要跟着变），保持当前选中项不变。
    /// </summary>
    private void CultureChangedForNameEncoding()
    {
        // 选中项本身（ArchiveNameEncoding 的值）不变，按钮文字/菜单勾选按新语言重算。
        NameEncodingOptions = NameEncodingOption.BuildDefault();
        OnPropertyChanged(nameof(NameEncodingOptions));
        OnPropertyChanged(nameof(NameEncodingDisplay));
        OnPropertyChanged(nameof(NameEncodingToolTip));
    }

    /// <summary>选中项变化 → 按钮文字与 Tooltip 跟着变。</summary>
    partial void OnArchiveNameEncodingChanged(string value)
    {
        OnPropertyChanged(nameof(NameEncodingDisplay));
        OnPropertyChanged(nameof(NameEncodingToolTip));
        OnPropertyChanged(nameof(NameEncodingSelectedOption));
    }

    /// <summary>实际生效的编码变化 → 图标徽章与 Tooltip 跟着变。</summary>
    partial void OnResolvedNameEncodingKeyChanged(string? value)
    {
        OnPropertyChanged(nameof(NameEncodingBadgeText));
        OnPropertyChanged(nameof(HasNameEncodingBadge));
        OnPropertyChanged(nameof(NameEncodingToolTip));
    }

    /// <summary>
    /// 当前选中项（菜单里打勾用）：<c>other:950</c> 这类值归到「其他…」那一项上。
    /// </summary>
    public NameEncodingOption? NameEncodingSelectedOption
    {
        get
        {
            var targetKey = ArchiveNameEncoding.StartsWith(NameEncodingCatalog.OtherPrefix, StringComparison.OrdinalIgnoreCase)
                ? NameEncodingOption.OtherPlaceholder
                : ArchiveNameEncoding;

            foreach (var option in NameEncodingOptions)
            {
                if (string.Equals(option.Key, targetKey, StringComparison.OrdinalIgnoreCase))
                    return option;
            }

            return null;
        }
    }

    /// <summary>
    /// 目录树"自动展开"开关：开启后每次切换目录自动展开到当前目录并收起其他分支。
    /// </summary>
    [ObservableProperty]
    private bool _autoExpandTree;

    public ObservableCollection<ArchiveItemModel> CurrentEntries { get; } = [];

    public ObservableCollection<ArchiveItemModel> Entries { get; } = [];

    /// <summary>CurrentEntries 重新填充完成后触发（供视图重应用列排序等后置逻辑）。</summary>
    public event EventHandler? EntriesRefreshed;

    // ── Filter / Toolbar / Status properties ──

    /// <summary>选择统计："已选: N 个, X MB"。</summary>
    public string SelectionStats
    {
        get
        {
            if (SelectedEntry == null) return string.Empty;
            var size = FormatUtil.FormatSize(SelectedEntry.Size);
            return $"{LocalizationManager.T("Status_Selected")}: 1 | {SelectedEntry.NameDisplay}, {size}";
        }
    }

    /// <summary>压缩包统计："ZIP | 原始: X MB → 压缩: Y MB (ratio%)"。</summary>
    public string ArchiveStats
    {
        get
        {
            if (_allRawItems == null || _allRawItems.Count == 0)
                return string.Empty;

            var files = _allRawItems.Where(i => !i.IsDirectory).ToList();
            if (files.Count == 0) return string.Empty;

            var totalSize = files.Sum(i => i.Size);
            var totalCompressed = files.Sum(i => i.CompressedSize);
            var ratio = totalSize > 0
                ? $"({((double)totalCompressed / totalSize * 100):F1}%)"
                : "";

            return $"{_currentFormat} | {FormatUtil.FormatSize(totalSize)} → {FormatUtil.FormatSize(totalCompressed)} {ratio}";
        }
    }

    [ObservableProperty]
    private bool _isFilterBarVisible;

    [ObservableProperty]
    private bool _isPreviewVisible;

    partial void OnIsPreviewVisibleChanged(bool value)
    {
        // 预览面板显隐持久化（与 ShowPreviewPanel 设置同步，WPF 语义对齐）
        if (_appSettings.ShowPreviewPanel != value)
        {
            _appSettings.ShowPreviewPanel = value;
            // ⚠ 不要直接 _appSettings.Save()：_appSettings 是启动时的内存副本，
            // 整体保存会用过期值覆盖用户刚在设置窗口保存的 PreviewPosition 等设置。
            SaveSetting(s => s.ShowPreviewPanel = value);
        }
    }

    /// <summary>
    /// 只把指定字段同步到磁盘（合并写）：从磁盘加载最新设置、应用单个字段变更后保存，
    /// 避免用启动时的内存副本整体覆盖用户在设置窗口保存的其他设置。
    /// </summary>
    private static void SaveSetting(Action<AppSettings> update)
    {
        var disk = AppSettings.Load();
        update(disk);
        disk.Save();
    }

    [ObservableProperty]
    private bool _isStatusBarVisible = true;

    /// <summary>
    /// 是否显示文件列表的**数据条**（每行文字后那条表示相对占比的彩色横条）。
    /// 2026-10-22：用户界面文案已由「进度条」改名为「数据条 / Data Bars」；
    /// 属性名保持不变（对应 settings.json 的持久化键，改名会丢老用户设置）。
    /// </summary>
    [ObservableProperty]
    private bool _showProgressBars = true;

    [ObservableProperty]
    private bool _separateDirBaseline;

    [ObservableProperty]
    private string? _filterText;

    [ObservableProperty]
    private string? _filterExcludeText;

    [ObservableProperty]
    private FilterMatchMode _filterMatchMode = FilterMatchMode.Substring;

    [ObservableProperty]
    private FilterMatchModeInfo? _selectedMatchModeOption;

    [ObservableProperty]
    private DateTime? _filterDateFrom;

    [ObservableProperty]
    private DateTime? _filterDateTo;

    [ObservableProperty]
    private long? _filterSizeMin;

    [ObservableProperty]
    private long? _filterSizeMax;

    [ObservableProperty]
    private string _filterSizeUnit = "KB";

    /// <summary>
    /// 大小单位选项列表（直接绑定到 ComboBox）。
    /// </summary>
    public ObservableCollection<string> SizeUnitOptions { get; } = new() { "B", "KB", "MB", "GB" };

    [ObservableProperty]
    private bool _showSubfolders;

    // ── Navigation history ──

    public bool CanGoBack => _backStack.Count > 0;
    public bool CanGoForward => _forwardStack.Count > 0;

    private void NotifyNavigationState()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
    }

    /// <summary>
    /// 地址栏自动补全的目录路径集合。
    /// </summary>
    public ObservableCollection<string> FolderPaths { get; } = new();

    // ── Tree filter ──

    [ObservableProperty]
    private string? _treeFilterText;

    partial void OnTreeFilterTextChanged(string? value)
    {
        ApplyTreeFilter(value);
    }

    private void ApplyTreeFilter(string? filter)
    {
        if (FolderTreeRoot == null) return;
        ApplyTreeFilterRecursive(FolderTreeRoot, filter);
    }

    private static bool ApplyTreeFilterRecursive(FolderNode node, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            node.IsVisible = true;
            foreach (var child in node.Children)
                ApplyTreeFilterRecursive(child, filter);
            return true;
        }

        var selfMatch = node.Name.Contains(filter, StringComparison.OrdinalIgnoreCase);
        var anyChildMatch = false;
        foreach (var child in node.Children)
        {
            if (ApplyTreeFilterRecursive(child, filter))
                anyChildMatch = true;
        }

        node.IsVisible = selfMatch || anyChildMatch;
        if (selfMatch && !string.IsNullOrEmpty(filter))
            node.IsExpanded = true;

        return node.IsVisible;
    }

    // ── View mode (All / Files / Directories) ──

    /// <summary>
    /// 列表的**内容筛选**模式（全部 / 只看文件 / 只看目录）。
    /// </summary>
    /// <remarks>
    /// 注意与 <c>FileListLayoutMode</c>（**布局**：详情 / 平铺 / 内容，见 file-list-thumbnails）区分：
    /// 本枚举决定「显示哪些行」，布局枚举决定「每行怎么画」，两者互不影响。
    /// 名字保留 <c>FileListViewMode</c> 不改——它已被快捷键、菜单文案 key（<c>ViewMode_All</c> 等）与测试引用，
    /// 重命名的收益不抵改动面。
    /// </remarks>
    public enum FileListViewMode { All, FilesOnly, DirectoriesOnly }

    [ObservableProperty]
    private FileListViewMode _viewMode = FileListViewMode.All;

    partial void OnViewModeChanged(FileListViewMode value)
    {
        OnPropertyChanged(nameof(ViewModeLabel));
        PopulateEntries();
    }

    [RelayCommand]
    private void CycleViewMode()
    {
        ViewMode = ViewMode switch
        {
            FileListViewMode.All => FileListViewMode.FilesOnly,
            FileListViewMode.FilesOnly => FileListViewMode.DirectoriesOnly,
            _ => FileListViewMode.All
        };
    }

    public string ViewModeLabel => ViewMode switch
    {
        FileListViewMode.All => LocalizationManager.T("ViewMode_All"),
        FileListViewMode.FilesOnly => LocalizationManager.T("ViewMode_Files"),
        _ => LocalizationManager.T("ViewMode_Dirs")
    };

    // ── File list layout mode (Details / Tile / Content) ──

    /// <summary>
    /// 文件列表**布局**模式（详情 / 平铺 / 内容）。与 <see cref="FileListViewMode"/>（内容筛选）互不影响：
    /// 本枚举决定每行怎么画，筛选枚举决定显示哪些行。
    /// </summary>
    [ObservableProperty]
    private FileListLayoutMode _layoutMode;

    partial void OnLayoutModeChanged(FileListLayoutMode value)
    {
        // 四个派生属性集中通知（AGENTS.md「派生属性通知」：禁止逐字段 NotifyPropertyChangedFor）
        NotifyLayoutModeProperties();

        // 持久化：与 Theme / CompactnessMode 相同的合并写（_appSettings 是启动副本，直接 Save() 会覆盖别处改动）
        if (_appSettings.FileListLayoutMode != value)
        {
            _appSettings.FileListLayoutMode = value;
            SaveSetting(s => s.FileListLayoutMode = value);
        }

        // 详情布局不画内容卡：离开详情才开始出图，回到详情则终止批次释放后台任务
        if (value == FileListLayoutMode.Details)
        {
            CancelThumbnailBatch();
        }
        else
        {
            StartThumbnailBatchIfNeeded();
        }
    }

    private void NotifyLayoutModeProperties()
    {
        OnPropertyChanged(nameof(IsDetailsLayout));
        OnPropertyChanged(nameof(IsTileLayout));
        OnPropertyChanged(nameof(IsContentLayout));
        OnPropertyChanged(nameof(LayoutModeLabel));
    }

    public bool IsDetailsLayout => LayoutMode == FileListLayoutMode.Details;
    public bool IsTileLayout => LayoutMode == FileListLayoutMode.Tile;
    public bool IsContentLayout => LayoutMode == FileListLayoutMode.Content;

    /// <summary>工具栏布局按钮的当前模式文案（随语言切换刷新，见 <see cref="UpdateLocalizedStrings"/>）。</summary>
    public string LayoutModeLabel => LayoutMode switch
    {
        FileListLayoutMode.Tile => LocalizationManager.T("LayoutMode_Tile"),
        FileListLayoutMode.Content => LocalizationManager.T("LayoutMode_Content"),
        _ => LocalizationManager.T("LayoutMode_Details"),
    };

    /// <summary>循环切换布局：详情 → 平铺 → 内容 → 详情。</summary>
    [RelayCommand]
    private void CycleLayoutMode()
    {
        LayoutMode = LayoutMode switch
        {
            FileListLayoutMode.Details => FileListLayoutMode.Tile,
            FileListLayoutMode.Tile => FileListLayoutMode.Content,
            _ => FileListLayoutMode.Details,
        };
    }

    // ── 「视图 → 列表布局」子菜单（2026-11-03：菜单里直接指定布局，不必反复点工具栏循环） ──

    /// <summary>切到详情布局（表格）。</summary>
    [RelayCommand]
    private void SetDetailsLayout() => LayoutMode = FileListLayoutMode.Details;

    /// <summary>切到平铺布局（卡片流）。</summary>
    [RelayCommand]
    private void SetTileLayout() => LayoutMode = FileListLayoutMode.Tile;

    /// <summary>切到内容行布局（大卡片 + 元数据）。</summary>
    [RelayCommand]
    private void SetContentLayout() => LayoutMode = FileListLayoutMode.Content;

    // ── File list checkbox selection (v0.5.6 file-list-checkbox-selection) ──

    /// <summary>
    /// 列表是否显示**复选框列**（持久化到 <see cref="AppSettings.FileListCheckboxMode"/>，默认关闭）。
    /// 关闭时行为与引入复选框之前完全一致；勾选态另存于 <see cref="CheckedEntries"/>
    /// （与选区 <see cref="SelectedEntries"/> 解耦，2026-11-03 起），删除 / 批量操作看勾选集合。
    /// </summary>
    [ObservableProperty]
    private bool _isCheckboxMode;

    partial void OnIsCheckboxModeChanged(bool value)
    {
        NotifyCheckboxProperties();

        // 持久化：与 Theme / LayoutMode 相同的合并写（_appSettings 是启动副本，直接 Save() 会覆盖别处改动）
        if (_appSettings.FileListCheckboxMode != value)
        {
            _appSettings.FileListCheckboxMode = value;
            SaveSetting(s => s.FileListCheckboxMode = value);
        }

        if (value)
        {
            // 打开：把当前选区并入勾选（原有勾选保留）。
            // 目的（2026-11-03 用户要求）：切换模式时选择状态要跟着转换，
            // 不能「刚用 Ctrl 选好三行，一开复选框全白选」。
            if (SelectedEntries.Count > 0)
                SetChecked(SelectedEntries.ToList(), true);
        }
        else
        {
            // 关闭：当前目录内的勾选 → 选区（蓝底高亮），其它目录的勾选无处表示，随模式一起丢弃。
            var restored = CheckedEntries.Where(CurrentEntries.Contains).ToList();
            ClearCheckedCore();
            ApplySelection(restored);
        }
    }

    /// <summary>
    /// 程序化改写选区（复选框模式关闭时把勾选还原成高亮用）。
    /// <para>
    /// 只动 <see cref="SelectedEntries"/> / <see cref="SelectedEntry"/> 与行模型的 <c>IsSelected</c>：
    /// DataGrid 的 <c>SelectedItems</c> 由视图在 <c>IsCheckboxMode</c> 变更通知里回填（VM 不引用控件）。
    /// </para>
    /// </summary>
    private void ApplySelection(IReadOnlyList<ArchiveItemModel> items)
    {
        _syncingSelection = true;
        try
        {
            // 先定 primary：这次赋值会经 DataGrid 的 SelectedItem 双向绑定触发一次「单选回写」，
            // 把 VM 的选区压成一条——所以必须在填充多选之前做，填充放在后面才不会被覆盖。
            SelectedEntry = items.Count > 0 ? items[0] : null;

            SelectedEntries.Clear();
            foreach (var item in items)
            {
                SelectedEntries.Add(item);
                item.IsSelected = true;
            }

            // 复选框模式期间可能残留高亮（跨目录勾选切走再切回），这里全量对齐一次
            foreach (var entry in CurrentEntries)
            {
                if (!SelectedEntries.Contains(entry))
                    entry.IsSelected = false;
            }
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    /// <summary>
    /// 勾选态与 DataGrid 选区之间的双向同步闸门：进出同步时都要判，
    /// 否则「勾选 → 改集合 → 回写选区 → SelectionChanged 又改集合」会打转（选择器控件已踩过）。
    /// </summary>
    private bool _syncingSelection;


    private void NotifyCheckboxProperties()
    {
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(CheckedSummary));
    }

    /// <summary>已勾选条目数（勾选集合的投影，与选区无关）。</summary>
    public int CheckedCount => CheckedEntries.Count;

    /// <summary>状态栏摘要「已选 N 项 · 共 X」；未勾选时为空串（状态栏不显示空文案）。</summary>
    public string CheckedSummary => CheckedCount == 0
        ? string.Empty
        : LocalizationManager.T(
            "FileList_CheckedSummaryFmt",
            CheckedCount,
            FormatUtil.FormatSize(CheckedEntries.Sum(e => e.Size)));

    /// <summary>复选框模式工具条按钮的提示文案（随语言切换刷新，见 <see cref="UpdateLocalizedStrings"/>）。</summary>
    public string CheckboxModeLabel => LocalizationManager.T("FileList_CheckboxMode");

    /// <summary>
    /// 行模型的 <c>IsChecked</c> 变化回调：把勾选落到 <see cref="CheckedEntries"/>（跨目录累积）。
    /// 订阅/退订在 <see cref="PopulateEntries"/> 重建 <see cref="CurrentEntries"/> 时成对完成。
    /// </summary>
    private void OnEntryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ArchiveItemModel.IsChecked)) return;
        if (_syncingSelection || sender is not ArchiveItemModel item) return;

        if (item.IsChecked)
        {
            if (!CheckedEntries.Contains(item))
                CheckedEntries.Add(item);
        }
        else
        {
            CheckedEntries.Remove(item);
        }

        NotifyCheckboxProperties();
    }

    /// <summary>
    /// 成组勾选：把 <paramref name="items"/> 全部设为 <paramref name="value"/>（批量删除 / 成组切换的内部实现）。
    /// <para>
    /// 闸门内直接改模型并同步 <see cref="CheckedEntries"/>：<c>IsChecked</c> 的属性回调在闸门内会直接 return，
    /// 不指望它维护投影。跨目录的条目也会一起进 / 出投影。
    /// </para>
    /// </summary>
    public void SetChecked(IReadOnlyList<ArchiveItemModel> items, bool value)
    {
        _syncingSelection = true;
        try
        {
            foreach (var item in items)
            {
                if (item.IsChecked != value)
                    item.IsChecked = value;

                if (value)
                {
                    if (!CheckedEntries.Contains(item))
                        CheckedEntries.Add(item);
                }
                else
                {
                    CheckedEntries.Remove(item);
                }
            }
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifyCheckboxProperties();
    }

    /// <summary>
    /// 复选框模式下「成组切换」：若当前选区有 2 项以上且包含被点条目，则把整组设为与被点条目**相反**的状态。
    /// <para>
    /// 这是 2026-11-03 用户要求的交互：先用 Ctrl/Shift 选好几行，再点其中任意一行的复选框，
    /// 选中行一起勾上（点的是未勾的）或一起取消（点的是已勾的）。
    /// </para>
    /// </summary>
    /// <returns>是否按「组」处理；false 表示调用方应退回「只切换该行」。</returns>
    public bool ToggleCheckedForGroup(ArchiveItemModel? clicked, IReadOnlyList<ArchiveItemModel>? group)
    {
        if (clicked is null || group is null || group.Count < 2)
            return false;

        var contains = false;
        foreach (var item in group)
        {
            if (ReferenceEquals(item, clicked))
            {
                contains = true;
                break;
            }
        }

        if (!contains)
            return false;

        SetChecked(group, !clicked.IsChecked);
        return true;
    }

    /// <summary>
    /// 列表重填后按 FullPath 还原勾选态，并把 <see cref="CheckedEntries"/> 里指向旧实例的项换成新实例
    /// —— <see cref="PopulateEntries"/> 每次都重建 <see cref="ArchiveItemModel"/>，
    /// 跨目录 / 跨筛选保持勾选只能靠路径匹配，不能靠实例引用。
    /// </summary>
    private void RestoreCheckedState()
    {
        if (CheckedEntries.Count == 0) return;

        var byPath = new Dictionary<string, ArchiveItemModel>(StringComparer.Ordinal);
        foreach (var entry in CurrentEntries)
            byPath[entry.FullPath] = entry;

        _syncingSelection = true;
        try
        {
            for (var i = 0; i < CheckedEntries.Count; i++)
            {
                if (byPath.TryGetValue(CheckedEntries[i].FullPath, out var fresh))
                {
                    CheckedEntries[i] = fresh;
                    fresh.IsChecked = true;
                }
            }

            foreach (var entry in CurrentEntries)
                entry.IsChecked = CheckedEntries.Contains(entry);
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifyCheckboxProperties();
    }

    /// <summary>清空勾选态（不动 <see cref="SelectedEntry"/> 的预览联动）。</summary>
    private void ClearCheckedCore()
    {
        _syncingSelection = true;
        try
        {
            foreach (var entry in CurrentEntries)
                entry.IsChecked = false;
        }
        finally
        {
            _syncingSelection = false;
        }

        CheckedEntries.Clear();
        NotifyCheckboxProperties();
    }

    /// <summary>勾选当前列表里所有可见行（只作用当前目录，不动其它目录已有的勾选）。</summary>
    [RelayCommand]
    private void CheckAllVisible()
    {
        if (CurrentEntries.Count == 0) return;

        _syncingSelection = true;
        try
        {
            foreach (var entry in CurrentEntries)
            {
                entry.IsChecked = true;
                if (!CheckedEntries.Contains(entry))
                    CheckedEntries.Add(entry);
            }
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifyCheckboxProperties();
    }

    /// <summary>清空勾选（工具条 / 右键菜单入口）。</summary>
    [RelayCommand]
    private void ClearChecked() => ClearCheckedCore();

    /// <summary>开关复选框模式（工具栏按钮之外，2026-11-03 起「视图」菜单也提供入口）。</summary>
    [RelayCommand]
    private void ToggleCheckboxMode() => IsCheckboxMode = !IsCheckboxMode;

    /// <summary>反选当前列表里可见的行（其它目录的勾选保持不变）。</summary>
    [RelayCommand]
    private void InvertChecked()
    {
        if (CurrentEntries.Count == 0) return;

        _syncingSelection = true;
        try
        {
            foreach (var entry in CurrentEntries)
            {
                entry.IsChecked = !entry.IsChecked;
                if (entry.IsChecked)
                {
                    if (!CheckedEntries.Contains(entry))
                        CheckedEntries.Add(entry);
                }
                else
                {
                    CheckedEntries.Remove(entry);
                }
            }
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifyCheckboxProperties();
    }


    /// <summary>
    /// 匹配模式选项列表（子串匹配 / 通配符）。显示文本通过 UpdateLocalizedStrings() 刷新。
    /// </summary>
    public ObservableCollection<FilterMatchModeInfo> MatchModeOptions { get; } = new();

    public MainWindowViewModel()
    {
        LocalizationManager.CultureChanged += OnCultureChanged;
        UpdateLocalizedStrings();

        // Load settings
        ShowProgressBars = _appSettings.ShowProgressBars;
        IsCheckboxMode = _appSettings.FileListCheckboxMode;
        SeparateDirBaseline = _appSettings.SeparateDirBaseline;
        AutoExpandTree = _appSettings.AutoExpandTreeToCurrent;
        Preview.ShowInfoPanel = _appSettings.ShowPreviewInfoPanel;
        // 信息面板方向同样从设置初始化（此前 PreviewViewModel 硬编码默认 "Vertical"，保存的方向启动后丢失）
        Preview.InfoPanelOrientation = _appSettings.InfoPanelOrientation;
        IsPreviewVisible = _appSettings.ShowPreviewPanel;

        // 文件列表布局：启动恢复上次选择。此时还没打开压缩包，OnLayoutModeChanged 里的批次启动会直接返回；
        // 同值短路（_appSettings.FileListLayoutMode 已等于该值）保证启动不重复落盘。
        LayoutMode = _appSettings.FileListLayoutMode;

        // 设置窗口改「缩略图」外观后重取缩略图：App 是唯一共同祖先，静态事件解耦两个窗口的 VM。
        // 生命周期与主窗口一致（单窗口应用），不做退订。
        App.ThumbnailStyleChanged += (_, _) =>
            global::Avalonia.Threading.Dispatcher.UIThread.Post(ReloadThumbnailsForStyleChange);

        // 主题（三态）：初始化菜单按钮暗色状态显示
        IsDarkTheme = _appSettings.Theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => Application.Current?.RequestedThemeVariant == global::Avalonia.Styling.ThemeVariant.Dark,
        };
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        UpdateLocalizedStrings();
        // FolderNode.Name 无变更通知：用新实例替换目录树中的注释节点以刷新语言文案
        if (FolderTreeItems.OfType<CommentFolderNode>().FirstOrDefault() is { } oldNode)
        {
            int idx = FolderTreeItems.IndexOf(oldNode);
            var newNode = new CommentFolderNode();
            bool wasSelected = ReferenceEquals(SelectedFolder, oldNode);
            if (wasSelected)
                SetSelectedFolderSilently(newNode);
            FolderTreeItems[idx] = newNode;
        }
        RefreshArchiveCommentTitleIfViewing();
    }

    partial void OnSelectedEntryChanged(ArchiveItemModel? value)
    {
        OnPropertyChanged(nameof(SelectionStats));
        App.DebugLog($"[PRV] OnSelectedEntryChanged: {(value?.Name ?? "null")}, archive={CurrentArchivePath != null}");

        if (value != null)
        {
            LeaveArchiveCommentViewForFileSelection();
            if (CurrentArchivePath != null)
            {
                _ = ShowPreviewAsync(value);
            }
        }
        else if (!_isViewingArchiveComment)
        {
            Preview.Clear();
        }
    }

    /// <summary>
    /// 用户点选文件列表条目（含「再次点击当前已选中条目」）时退出注释预览，
    /// 并把目录树高亮从注释节点回落到当前目录（保证下次再点「注释」必触发，issue #85）。
    /// 供 <see cref="OnSelectedEntryChanged"/> 与 View 的鼠标按下入口共同调用。
    /// </summary>
    public void LeaveArchiveCommentViewForFileSelection()
    {
        if (!_isViewingArchiveComment && SelectedFolder is not CommentFolderNode)
            return;

        _isViewingArchiveComment = false;
        Interlocked.Increment(ref _previewLoadVersion);
        SyncFolderSelectionFromCommentNode();
    }

    /// <summary>
    /// 供 PreviewViewModel.PasswordEntered 回调：密码输入成功后重新触发当前条目的预览。
    /// </summary>
    public void RePreviewCurrentEntry()
    {
        if (SelectedEntry != null && CurrentArchivePath != null)
        {
            App.DebugLog("[PRV] RePreviewCurrentEntry: re-triggering preview after password entry");
            _ = ShowPreviewAsync(SelectedEntry);
        }
    }

    partial void OnSelectedFolderChanged(FolderNode? value)
    {
        if (_suppressFolderSync)
            return;

        if (value != null)
        {
            if (value is CommentFolderNode)
            {
                // 点注释节点：只展示注释，不改 CurrentFolder、不压返回栈、不清文件选中
                ShowArchiveCommentInPreview();
                return;
            }

            _isViewingArchiveComment = false;
            NavigateToFolder(value);
        }
    }

    /// <summary>
    /// 当 FolderTreeRoot 更新时同步 FolderTreeItems，确保根节点在 TreeView 中可见。
    /// </summary>
    partial void OnFolderTreeRootChanged(FolderNode? value)
    {
        FolderTreeItems.Clear();
        if (value != null && HasArchiveComment)
            FolderTreeItems.Add(new CommentFolderNode());
        if (value != null)
            FolderTreeItems.Add(value);
    }

    /// <summary>包是否带有可展示的包级注释（或 7z SFX 配置文本）；决定是否显示「注释」目录树节点。</summary>
    public bool HasArchiveComment => !string.IsNullOrWhiteSpace(_archiveComment);

    /// <summary>把注释预览渲染到预览区（唯一进入注释预览模式的出口，issue #85）。</summary>
    private void ShowArchiveCommentInPreview()
    {
        if (string.IsNullOrEmpty(_archiveComment))
            return;

        // 使仍在后台提取中的文件预览结果作废，防止覆盖注释预览
        Interlocked.Increment(ref _previewLoadVersion);
        _isViewingArchiveComment = true;
        IsPreviewVisible = true;
        Preview.ShowArchiveComment(
            _archiveComment,
            Path.GetFileName(CurrentArchivePath ?? string.Empty),
            _archiveCommentTitle);
    }

    /// <summary>刷新注释预览标题（内嵌注释 = 归档注释；覆盖层配置 = SFX 配置）。</summary>
    private void RefreshArchiveCommentTitle()
    {
        _archiveCommentTitle = LocalizationManager.T(_archiveCommentIsSfxConfig ? "Preview_SfxConfigTitle" : "Preview_ArchiveCommentTitle");
    }

    private void RefreshArchiveCommentTitleIfViewing()
    {
        if (!_isViewingArchiveComment || _archiveComment == null)
            return;
        RefreshArchiveCommentTitle();
        Preview.PreviewHeaderText = _archiveCommentTitle ?? string.Empty;
    }

    /// <summary>同步设置 <see cref="SelectedFolder"/> 但不触发目录导航（代码改高亮时使用）。</summary>
    private void SetSelectedFolderSilently(FolderNode? node)
    {
        _suppressFolderSync = true;
        try
        {
            SelectedFolder = node;
        }
        finally
        {
            _suppressFolderSync = false;
        }
    }

    /// <summary>若目录树高亮停在「注释」节点上，把它回落到 CurrentFolder 对应的真实目录节点。</summary>
    private void SyncFolderSelectionFromCommentNode()
    {
        if (SelectedFolder is not CommentFolderNode)
            return;

        var target = FindNode(FolderTreeRoot, CurrentFolder ?? string.Empty) ?? FolderTreeRoot;
        SetSelectedFolderSilently(target);
    }

    /// <summary>
    /// 按 <see cref="HasArchiveComment"/> 增删 / 刷新目录树中的注释节点（ZIP 编辑注释保存或清空后调用，issue #85）。
    /// </summary>
    private void RefreshCommentTreeNode()
    {
        OnPropertyChanged(nameof(HasArchiveComment));
        if (FolderTreeRoot == null)
            return;

        int existingIndex = -1;
        for (int i = 0; i < FolderTreeItems.Count; i++)
        {
            if (FolderTreeItems[i] is CommentFolderNode)
            {
                existingIndex = i;
                break;
            }
        }

        if (!HasArchiveComment)
        {
            bool wasViewing = _isViewingArchiveComment || SelectedFolder is CommentFolderNode;
            if (SelectedFolder is CommentFolderNode)
                SyncFolderSelectionFromCommentNode();
            if (existingIndex >= 0)
                FolderTreeItems.RemoveAt(existingIndex);
            _archiveCommentIsSfxConfig = false;
            _isViewingArchiveComment = false;
            if (wasViewing || SelectedEntry == null)
                Preview.Clear();
            return;
        }

        if (existingIndex < 0)
        {
            FolderTreeItems.Insert(0, new CommentFolderNode());
        }
        else if (existingIndex != 0)
        {
            var node = FolderTreeItems[existingIndex];
            FolderTreeItems.RemoveAt(existingIndex);
            FolderTreeItems.Insert(0, node);
        }
    }

    partial void OnFilterTextChanged(string? value) => ApplyFilter();
    partial void OnFilterExcludeTextChanged(string? value) => ApplyFilter();
    partial void OnFilterMatchModeChanged(FilterMatchMode value) => ApplyFilter();

    partial void OnSelectedMatchModeOptionChanged(FilterMatchModeInfo? value)
    {
        if (value != null && value.Value != FilterMatchMode)
        {
            FilterMatchMode = value.Value;
        }
    }
    partial void OnFilterDateFromChanged(DateTime? value) => ApplyFilter();
    partial void OnFilterDateToChanged(DateTime? value) => ApplyFilter();
    partial void OnFilterSizeMinChanged(long? value) => ApplyFilter();
    partial void OnFilterSizeMaxChanged(long? value) => ApplyFilter();
    // 大小单位切换需立即重新过滤（对齐 WPF SizeMinUnit/SizeMaxUnit SelectionChanged → RefreshFilter）
    partial void OnFilterSizeUnitChanged(string value) => ApplyFilter();
    partial void OnShowSubfoldersChanged(bool value) => ApplyFilter();
    // 筛选栏显隐 = 筛选功能总开关：收起时停用筛选（条件保留），重新展开即自动恢复生效
    partial void OnIsFilterBarVisibleChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        if (_allRawItems == null || _isProgrammaticFilter) return;
        PopulateEntries();
    }

    /// <summary>
    /// 清除全部筛选条件（对齐 WPF ClearFiltersBtn_Click）：搜索词/排除词/日期起止/大小上下限清空，
    /// 单位下拉复位默认 KB、匹配模式复位子串。各属性 OnXxxChanged 自动触发重新过滤，列表恢复全量。
    /// </summary>
    [RelayCommand]
    private void ClearFilters()
    {
        FilterText = null;
        FilterExcludeText = null;
        FilterDateFrom = null;
        FilterDateTo = null;
        FilterSizeMin = null;
        FilterSizeMax = null;
        FilterSizeUnit = "KB";
        SelectedMatchModeOption = MatchModeOptions.FirstOrDefault(o => o.Value == FilterMatchMode.Substring);
    }

    [RelayCommand]
    private async Task OpenArchive()
    {
        if (GetOpenFilePath == null) return;

        var path = await GetOpenFilePath();
        if (string.IsNullOrEmpty(path)) return;

        await LoadArchiveAsync(path);
    }

    public async Task LoadArchiveAsync(string path)
    {
        // 分卷集只认第一卷（issue #70①）：拖入 .002 / .003 时回退到 .001；找不到首卷则按打不开处理。
        path = ArchiveEngineFactory.ResolveVolumeAnchor(path);

        if (!ArchiveFormatHelper.IsArchiveFile(path))
        {
            StatusMessage = LocalizationManager.T("Status_UnsupportedFormat", Path.GetExtension(path));
            return;
        }

        IsLoading = true;
        StatusMessage = LocalizationManager.T("Status_Loading");
        // 刷新同一个包时保留用户手选的代码页；换成另一个包则复位成默认值
        var reloadingSameArchive = string.Equals(CurrentArchivePath, path, StringComparison.OrdinalIgnoreCase);
        ClearArchiveInternal(resetNameEncoding: !reloadingSameArchive);

        try
        {
            // Check session password cache first
            string? password = null;
            var formatForCache = ArchiveFormatHelper.GetFormat(path);
            var cacheKey = GetSessionPasswordKey(path, formatForCache);
            if (_sessionPasswords.TryGetValue(cacheKey, out var cachedPwd))
                password = cachedPwd;

            var result = await _archiveService.LoadArchiveAsync(path, password, fileNameEncoding: NameEncodingRequestKey);
            var engine = ArchiveEngineFactory.GetEngineByExtension(path);

            // ── Verify session-cached password before trusting it ──
            // SharpCompress can list ZIP entries without verifying the password,
            // so IsEncrypted=true + password!=null from cache doesn't mean the
            // password is correct. Quick-verify and redirect to resolution flow.
            if (password != null && engine != null
                && result.RawItems?.Any(i => i.IsEncrypted) == true
                && !_passwordService.QuickVerifyPassword(path, password, engine))
            {
                _sessionPasswords.Remove(cacheKey);
                password = null;
                result = await _archiveService.LoadArchiveAsync(path, null, fileNameEncoding: NameEncodingRequestKey);
            }

            // ── 密码解析流程（对齐 WPF ResolvePasswordAsync + LoadArchiveAsync 组合语义）──
            // 场景 A（unlistable）：条目无法列出（如 EncryptHeaders=true 的 7z，ListEntriesAsync 抛密码异常）
            //   → 必须取得密码才能打开，用户取消则不打开（WPF 同样中止）。
            // 场景 B（hasEncryptedEntries）：条目可列出但含加密条目（ZIP 加密 / RAR / EncryptHeaders=false 的 7z，
            //   文件名可见）→ 先试密码库、无匹配弹对话框；用户取消仍打开仅浏览（未匹配状态），预览/解压按需失败。
            bool unlistable = result.IsPasswordRequired;
            bool hasEncryptedEntries = !unlistable && result.RawItems?.Any(i => i.IsEncrypted) == true;

            if (unlistable || hasEncryptedEntries)
            {
                _hasEncryptedArchive = true;

                if (password != null)
                {
                    // 会话缓存密码已在上方通过 QuickVerify → 直接视为已匹配
                    _sessionPasswords[cacheKey] = password;
                    _currentPassword = password;
                    var cachedEntry = FindSavedPasswordEntry(path, password);
                    _currentPasswordDescription = cachedEntry?.Description;
                    _currentPasswordPatterns = cachedEntry != null ? new List<string>(cachedEntry.Patterns) : null;
                    UpdatePasswordStatus(isMatched: true);
                }
                else
                {
                    // Phase A: 已保存密码静默自动匹配（内部含快速验证）
                    if (engine != null)
                    {
                        var match = _passwordService.TryMatchPasswordEx(path, engine);
                        if (match != null)
                        {
                            var (matchedPwd, matchedDesc, verifyInfo) = match.Value;

                            // 文件损坏：直接报告错误，不再尝试其他密码
                            if (verifyInfo.Result == PasswordVerificationResult.CorruptedOrInvalid)
                            {
                                App.DebugLog($"[PRV] Archive corrupted during auto-match: {verifyInfo.DetailMessage}");
                                StatusMessage = LocalizationManager.T("Status_ArchiveCorrupted");
                                IsLoading = false;
                                return;
                            }

                            password = matchedPwd;
                            if (unlistable)
                                result = await _archiveService.LoadArchiveAsync(path, password, fileNameEncoding: NameEncodingRequestKey);
                            if (!result.IsPasswordRequired)
                            {
                                _sessionPasswords[cacheKey] = password;
                                _currentPassword = password;
                                var savedEntry = FindSavedPasswordEntry(path, password);
                                _currentPasswordDescription = savedEntry?.Description;
                                _currentPasswordPatterns = savedEntry != null ? new List<string>(savedEntry.Patterns) : null;
                                UpdatePasswordStatus(isMatched: true);
                            }
                        }
                    }

                    // Phase B: 密码对话框循环（无已保存匹配时弹出；错密码提示后重试直到正确或取消）
                    while (_currentPassword == null && (!unlistable || result.IsPasswordRequired))
                    {
                        if (engine == null)
                        {
                            StatusMessage = LocalizationManager.T("Status_UnsupportedFormat", path);
                            IsLoading = false;
                            return;
                        }

                        if (ShowPasswordDialog == null)
                        {
                            StatusMessage = LocalizationManager.T("Status_PasswordRequired");
                            IsLoading = false;
                            return;
                        }

                        var dialogResponse = await ShowPasswordDialog(path);
                        if (dialogResponse?.Password == null)
                            break; // 用户取消：不可列出→下方中止不打开；可列出→仅浏览打开

                        password = dialogResponse.Password;

                        // QuickVerify before full retry (fast path)
                        var verifyInfo = _passwordService.QuickVerifyPasswordEx(path, password, engine);
                        if (verifyInfo.Result == PasswordVerificationResult.WrongPassword)
                        {
                            StatusMessage = LocalizationManager.T("Status_WrongPassword");
                            continue;
                        }
                        if (verifyInfo.Result == PasswordVerificationResult.CorruptedOrInvalid)
                        {
                            StatusMessage = LocalizationManager.T("Status_ArchiveCorrupted");
                            IsLoading = false;
                            return;
                        }

                        // 用密码完整加载一次（可列出场景同样重载以统一加载状态；条目内容一致）
                        result = await _archiveService.LoadArchiveAsync(path, password, fileNameEncoding: NameEncodingRequestKey);

                        if (!result.IsPasswordRequired)
                        {
                            // Success
                            _sessionPasswords[cacheKey] = password;
                            _currentPassword = password;
                            // 会话级记录描述/规则，供工具栏「查看已匹配密码」对话框展示
                            _currentPasswordDescription = dialogResponse.Description;
                            _currentPasswordPatterns = dialogResponse.Patterns is { Count: > 0 } ? dialogResponse.Patterns.ToList() : null;

                            if (dialogResponse.SavePermanently)
                            {
                                var saved = _passwordService.TrySavePassword(password, path,
                                    dialogResponse.Patterns, dialogResponse.Description);
                                App.DebugLog($"TrySavePassword (Phase B): savePermanently=true, result={saved}, path={path}");
                            }

                            UpdatePasswordStatus(isMatched: true);
                        }
                        else
                        {
                            StatusMessage = LocalizationManager.T("Status_WrongPassword");
                        }
                    }
                }

                // 收尾：仍未取得密码
                if (_currentPassword == null)
                {
                    if (unlistable)
                    {
                        // 无法列出条目且用户取消 → 不打开
                        StatusMessage = LocalizationManager.T("Status_PasswordCancelled");
                        IsLoading = false;
                        return;
                    }

                    // 可列出 → 仅浏览模式打开（未匹配：底部"已加密" + 工具栏红锁，可后续补输密码）
                    _currentPassword = null;
                    UpdatePasswordStatus(isMatched: false);
                }
            }
            else
            {
                _hasEncryptedArchive = false;
                _currentPassword = null;
                UpdatePasswordStatus(isMatched: false);
            }

            if (result.IsSuccess && result.Entries != null)
            {
                // 先于 FolderTreeRoot 赋值（OnFolderTreeRootChanged 会按 HasArchiveComment 插注释节点）：
                // 打开包末尾若 HasArchiveComment 则显式展示一次注释（issue #85）
                CurrentArchivePath = path;
                _currentFormat = ArchiveFormatHelper.GetFormat(path);
                // 代码页下拉只在按名字解码的格式（ZIP/TAR/GZ）上可用，格式变了要重算可用性
                OnPropertyChanged(nameof(CanChangeNameEncoding));
                _archiveComment = ArchiveCommentReader.ReadComment(path, _currentFormat, _currentPassword, out _archiveCommentIsSfxConfig);
                RefreshArchiveCommentTitle();
                RefreshCommentTreeNode();

                foreach (var entry in result.Entries)
                {
                    Entries.Add(entry);
                }

                // Build folder tree
                _allRawItems = result.RawItems;
                if (_allRawItems != null)
                {
                    FolderTreeRoot = ArchiveTreeBuilder.BuildTree(_allRawItems, Path.GetFileNameWithoutExtension(path));
                    FolderTreeRoot.IsExpanded = true;
                    if (FolderTreeItems.OfType<CommentFolderNode>().FirstOrDefault() is { } commentNode && HasArchiveComment)
                    {
                        // 首屏展示注释（经 OnSelectedFolderChanged 的 CommentFolderNode 分支统一进入，不改 CurrentFolder）；
                        // 先填一次根目录文件列表，保证注释背后右侧列表可直接点选文件退出注释
                        PopulateEntries();
                        SelectedFolder = commentNode;
                    }
                    else
                    {
                        SelectedFolder = FolderTreeRoot;
                    }

                    // Populate address bar with unique directory paths
                    FolderPaths.Clear();
                    var dirs = new HashSet<string> { "" };
                    foreach (var item in _allRawItems)
                    {
                        var fullPath = item.FullPath;
                        var lastSlash = fullPath.LastIndexOf('/');
                        while (lastSlash >= 0)
                        {
                            var dirPath = fullPath[..lastSlash];
                            if (dirs.Add(dirPath))
                                FolderPaths.Add(dirPath);
                            lastSlash = dirPath.LastIndexOf('/');
                        }
                    }
                    // Sort paths
                    var sorted = FolderPaths.OrderBy(p => p).ToList();
                    FolderPaths.Clear();
                    foreach (var p in sorted)
                        FolderPaths.Add(p);
                }

                IsArchiveLoaded = true;
                // 回显本次实际生效的代码页（自动检测结果或用户手动指定的编码）
                ResolvedNameEncodingKey = result.ResolvedNameEncoding;
                // 打开成功后开始监视磁盘：包被外部删除 / 替换时界面要立刻知道（issue：解压删源包后状态残留）
                AttachArchiveGuard(path);
                RecentFilesManager.AddPath(path);
                RecentFiles.Clear();
                foreach (var rp in RecentFilesManager.GetPaths())
                    RecentFiles.Add(rp);
                // CurrentArchivePath 在密码解析流程之后才赋值，此处补一次工具栏密码按钮状态刷新
                UpdateToolbarPasswordState();
                StatusMessage = LocalizationManager.T("Status_Loaded", result.Entries.Count);
                Title = $"{LocalizationManager.T("App_Title")} - {Path.GetFileName(path)} ({_allRawItems?.Count ?? 0} {LocalizationManager.T("Status_Entries")})";
                OnPropertyChanged(nameof(ArchiveStats));
                EncodingInfo = _currentFormat switch
                {
                    ArchiveFormat.Zip => "UTF-8", // Common default; actual detection TBD
                    _ => string.Empty
                };
            }
            else if (result.IsCancelled)
            {
                StatusMessage = LocalizationManager.T("Status_Cancelled");
            }
            else if (!result.IsPasswordRequired) // Don't override password-related messages
            {
                // 打开失败（如压缩包损坏）：状态栏 + 模态弹窗双提示（对齐 WPF 行为）
                var errorMessage = result.ErrorMessage ?? LocalizationManager.T("Status_OpenArchiveFailedGeneric");
                StatusMessage = errorMessage;
                await AppMessageBox.Show(
                    errorMessage,
                    LocalizationManager.T("App_ErrorTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            App.DebugLog($"LoadArchiveAsync: unexpected failure: {ex.Message}");
            var errorMessage = LocalizationManager.T("Status_LoadFailed", ex.Message);
            StatusMessage = errorMessage;
            await AppMessageBox.Show(
                errorMessage,
                LocalizationManager.T("App_ErrorTitle"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }


    [RelayCommand]
    private void ClearArchive()
    {
        ClearArchiveInternal();
        StatusMessage = null;
        Title = LocalizationManager.T("App_Title");
    }

    /// <param name="resetNameEncoding">
    /// 是否把「文件名代码页」复位成设置里的默认值。<c>false</c> 用于**重载同一个包**（刷新 / 手动改代码页），
    /// 否则用户的临时选择会被自己刚触发的重载抹掉。
    /// </param>
    private void ClearArchiveInternal(bool resetNameEncoding = true)
    {
        // 关包即停监视（换包时 LoadArchiveAsync 会重新 Attach），并复位可用性
        DetachArchiveGuard();
        // 关包后列表已清空，未完成的后台图标加载必须立刻停下（否则会拿着已失效的模型继续读包）
        _iconLoadCts?.Cancel();
        _iconLoadCts?.Dispose();
        _iconLoadCts = null;
        // 关包/换包：终止整包缩略图批次（否则后台会拿着已失效的路径继续读包），缓存随服务一起释放
        CancelThumbnailBatch();
        ArchiveAvailability = ArchiveAvailability.Available;
        _guardStatusMessage = null;
        // 复选框列：退订旧实例并清空勾选态（否则关包后仍留着指向已释放模型的 SelectedEntries）
        foreach (var stale in CurrentEntries)
            stale.PropertyChanged -= OnEntryPropertyChanged;
        ClearCheckedCore();
        Entries.Clear();
        CurrentEntries.Clear();
        CurrentArchivePath = null;
        IsArchiveLoaded = false;
        SelectedEntry = null;
        SelectedFolder = null;
        CurrentFolder = null;
        FolderTreeRoot = null;
        _allRawItems = null;
        _archiveComment = null;
        _archiveCommentTitle = null;
        _archiveCommentIsSfxConfig = false;
        _isViewingArchiveComment = false;
        _suppressFolderSync = false;
        if (resetNameEncoding)
        {
            // 代码页是「每个包」的会话态：关包就回到默认值，避免拿上一个包的选择去解下一个包
            // 初值取设置里的「默认读取代码页」，主工具栏可对本包临时覆盖
            ArchiveNameEncoding = AppSettings.Load()?.ReadNameEncoding ?? NameEncodingCatalog.Auto;
            ResolvedNameEncodingKey = null;
        }

        OnPropertyChanged(nameof(CanChangeNameEncoding));
        DirStats = string.Empty;
        FilterStats = string.Empty;
        EncodingInfo = string.Empty;
        Preview.Clear();
        _currentPassword = null;
        _currentPasswordDescription = null;
        _currentPasswordPatterns = null;
        _hasEncryptedArchive = false;
        PasswordStatusMessage = null;
        PasswordStatusIcon = null;
        UpdateToolbarPasswordState();
        FolderPaths.Clear();
        _backStack.Clear();
        _forwardStack.Clear();
        NotifyNavigationState();
    }

    // ── File list thumbnail batch (Tile / Content layout) ──

    /// <summary>
    /// 当前压缩包的缩略图后台服务（仅 Tile / Content 布局需要；null = 没有进行中的批次）。
    /// 服务内自带缓存与去重，换包 / 切目录 / 关包统一走 <see cref="CancelThumbnailBatch"/> 释放。
    /// </summary>
    private ThumbnailService? _thumbnailService;

    /// <summary>当前 <see cref="_thumbnailService"/> 对应的压缩包路径（换包时重建服务）。</summary>
    private string? _thumbnailServiceArchivePath;

    /// <summary>当前 <see cref="_thumbnailService"/> 使用的缩略图边长（设置里改尺寸后要重建服务）。</summary>
    private int _thumbnailServiceSize;

    /// <summary>固实 7z 判定缓存：同一压缩包只需开一次包探测。</summary>
    private string? _thumbnailSolidArchivePath;
    private bool _thumbnailSolidCache;

    /// <summary>
    /// 按需启动缩略图批次：详情布局 / 未打开压缩包 / 当前目录没有条目时什么都不做。
    /// 过滤条件变化、切目录、刷新都会重填 <see cref="CurrentEntries"/> 并再次走到这里，
    /// 服务内部按条目去重（命中缓存直接跳过），因此重复调用是安全的。
    /// </summary>
    public void StartThumbnailBatchIfNeeded()
    {
        if (LayoutMode == FileListLayoutMode.Details) return;
        if (CurrentArchivePath is not { Length: > 0 } archivePath) return;
        if (CurrentEntries.Count == 0) return;

        var size = CurrentThumbnailSize();
        if (_thumbnailService == null ||
            _thumbnailServiceSize != size ||
            !string.Equals(_thumbnailServiceArchivePath, archivePath, StringComparison.OrdinalIgnoreCase))
        {
            CancelThumbnailBatch();
            _thumbnailService = new ThumbnailService(
                archivePath,
                GetSessionPassword(archivePath) ?? _currentPassword,
                IsCurrentSevenZipSolid(archivePath),
                cache: null,
                thumbnailSize: size);
            _thumbnailServiceArchivePath = archivePath;
            _thumbnailServiceSize = size;
        }

        _thumbnailService.StartBatch(CurrentEntries);
    }

    /// <summary>
    /// 读取当前设置里的缩略图边长（96/128/160，非法值按 128）。
    /// 每次启动批次都读一次：设置窗口改完尺寸后 <see cref="ReloadThumbnailsForStyleChange"/>
    /// 会重新走到这里，服务因尺寸变化被重建，从而按新边长重新解码。
    /// </summary>
    private static int CurrentThumbnailSize()
    {
        var size = AppSettings.Load().ThumbnailSize;
        return size is 96 or 128 or 160 ? size : ThumbnailService.DefaultThumbnailSize;
    }

    /// <summary>
    /// 设置 → 外观 → 缩略图 保存后重取缩略图：清空已加载的位图（旧尺寸）并重启批次。
    /// 只有尺寸变化才真的需要重新解码；边框 / 垫底色是资源驱动，模板会自己重绘。
    /// </summary>
    public void ReloadThumbnailsForStyleChange()
    {
        if (LayoutMode == FileListLayoutMode.Details) return;

        CancelThumbnailBatch();

        foreach (var entry in CurrentEntries)
        {
            entry.ThumbnailSource = null;
        }

        StartThumbnailBatchIfNeeded();
    }

    /// <summary>
    /// 取消并释放缩略图批次（切目录 / 刷新条目 / 关闭压缩包 / 回到详情布局）。
    /// 缓存归服务所有，Dispose 后即释放；下次进入卡片布局按需重建。
    /// </summary>
    public void CancelThumbnailBatch()
    {
        if (_thumbnailService != null)
        {
            _thumbnailService.Cancel();
            _thumbnailService.Dispose();
            _thumbnailService = null;
        }
        _thumbnailServiceArchivePath = null;
    }

    /// <summary>
    /// 当前压缩包是否固实 7z（固实包无法高效单条提取，缩略图服务会整体跳过文件内容图）。
    /// 判定结果按压缩包路径缓存，关包后不清：同一文件重新打开只会得到同一个结论。
    /// </summary>
    private bool IsCurrentSevenZipSolid(string archivePath)
    {
        if (_currentFormat != ArchiveFormat.SevenZip) return false;
        if (string.Equals(_thumbnailSolidArchivePath, archivePath, StringComparison.OrdinalIgnoreCase))
            return _thumbnailSolidCache;

        _thumbnailSolidArchivePath = archivePath;
        _thumbnailSolidCache = DetectSevenZipSolid(archivePath, GetSessionPassword(archivePath) ?? _currentPassword);
        return _thumbnailSolidCache;
    }

    /// <summary>
    /// 复刻 Core <c>ArchiveEntryExtractor.IsSevenZipSolid</c> 的语义（该方法是 private，UI 层不可见）：
    /// 读 <see cref="SharpSevenZipExtractor.IsSolid"/>，判不出来时按固实处理——宁可不做缩略图，
    /// 也不要为一张图触发整包全量解压。加密文件名且无密码时连包都打不开，同样按固实处理。
    /// </summary>
    private static bool DetectSevenZipSolid(string archivePath, string? password)
    {
        try
        {
            using var extractor = string.IsNullOrEmpty(password)
                ? new SharpSevenZipExtractor(archivePath)
                : new SharpSevenZipExtractor(archivePath, password);
            try
            {
                return extractor.IsSolid;
            }
            catch (Exception ex) when (ex is InvalidOperationException or SharpSevenZipArchiveException)
            {
                App.DebugLog($"[THB] IsSolid 探测失败，按固实处理：{ex.Message}");
                return true;
            }
        }
        catch (Exception ex)
        {
            App.DebugLog($"[THB] 打开压缩包做固实探测失败，按固实处理：{ex.Message}");
            return true;
        }
    }

    [RelayCommand]
    private async Task OpenSettings()
    {
        if (ShowSettingsWindow != null)
            await ShowSettingsWindow();
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        // 三态循环：System → Light → Dark → System
        var theme = _appSettings.Theme switch
        {
            "System" => "Light",
            "Light" => "Dark",
            _ => "System",
        };
        _appSettings.Theme = theme;
        SaveSetting(s => s.Theme = theme);

        // 立即应用（RefreshTheme 会读取 AppSettings 并设置 RequestedThemeVariant）
        App.RefreshTheme();

        // 同步菜单按钮的暗色状态显示
        IsDarkTheme = theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => Application.Current?.RequestedThemeVariant == global::Avalonia.Styling.ThemeVariant.Dark,
        };

        // 刷新菜单项「切换颜色模式」显示的当前主题文案
        UpdateLocalizedStrings();
    }

    // ── Phase 3: Archive commands ──

    [RelayCommand]
    private void OpenArchiveLocation()
    {
        if (CurrentArchivePath == null) return;
        var dir = Path.GetDirectoryName(CurrentArchivePath);
        if (string.IsNullOrEmpty(dir)) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{CurrentArchivePath}\"",
            UseShellExecute = true
        });
    }

    [RelayCommand]
    private void CloseArchive()
    {
        ClearArchiveInternal();
        StatusMessage = null;
        Title = LocalizationManager.T("App_Title");
    }

    [RelayCommand]
    private async Task RefreshArchive()
    {
        if (CurrentArchivePath == null) return;
        // 刷新是「从磁盘重读」：被替换也放行（用新文件恢复），只有文件真没了才拦。
        if (!EnsureArchiveRefreshable()) return;

        var savedFolder = CurrentFolder;
        var savedEntryName = SelectedEntry?.FullPath;

        await LoadArchiveAsync(CurrentArchivePath);

        // Restore navigation
        if (savedEntryName != null && FolderTreeRoot != null)
        {
            var savedNode = FindNode(FolderTreeRoot, savedEntryName);
            if (savedNode != null)
            {
                SelectedFolder = savedNode;
                return;
            }
        }

        if (savedFolder != null && FolderTreeRoot != null)
        {
            SelectedFolder = FindNode(FolderTreeRoot, savedFolder) ?? FolderTreeRoot;
        }
    }


    [RelayCommand]
    private async Task OpenPasswordManager()
    {
        if (ShowPasswordManager != null)
            await ShowPasswordManager();
    }

    [RelayCommand]
    private async Task OpenFavoritesManager()
    {
        if (ShowFavoritesDialog != null)
            await ShowFavoritesDialog();
    }

    [RelayCommand]
    private async Task CopyFileName()
    {
        if (SelectedEntries.Count == 0 && SelectedEntry == null) return;

        string text;
        if (SelectedEntries.Count > 1)
        {
            text = string.Join(Environment.NewLine, SelectedEntries.Select(e => (e.Name ?? string.Empty).TrimEnd('/')));
        }
        else if (SelectedEntry != null)
        {
            text = (SelectedEntry.Name ?? string.Empty).TrimEnd('/');
        }
        else return;

        if (CopyToClipboard != null)
            await CopyToClipboard(text);
        StatusMessage = $"{LocalizationManager.T("Status_Copied")}: {text}";
    }

    [RelayCommand]
    private async Task CopyFilePath()
    {
        if (SelectedEntries.Count == 0 && SelectedEntry == null) return;

        string text;
        if (SelectedEntries.Count > 1)
        {
            text = string.Join(Environment.NewLine, SelectedEntries.Select(e => e.FullPath ?? e.Name));
        }
        else if (SelectedEntry != null)
        {
            text = SelectedEntry.FullPath ?? SelectedEntry.Name;
        }
        else return;

        if (CopyToClipboard != null)
            await CopyToClipboard(text);
        StatusMessage = $"{LocalizationManager.T("Status_Copied")}: {text}";
    }


    [RelayCommand]
    private async Task EditComment()
    {
        if (CurrentArchivePath == null || ShowCommentDialog == null) return;

        // Only ZIP format supports comments
        if (_currentFormat != ArchiveFormat.Zip)
        {
            StatusMessage = LocalizationManager.T("Status_CommentNotSupported");
            return;
        }

        // Read existing comment using ZipCommentHelper (EOCD binary read, no recompression)
        string? existingComment = null;
        try
        {
            existingComment = ZipCommentHelper.ReadComment(CurrentArchivePath);
        }
        catch
        {
            // If we can't read, start with empty
        }

        var newComment = await ShowCommentDialog(existingComment);
        if (newComment == null) return; // cancelled

        try
        {
            // 自写窗口：注释是原地改写 EOCD，长度/修改时间都会变；不包起来会被守卫当成外部替换。
            using (_archiveGuard?.BeginSelfWrite())
                ZipCommentHelper.WriteComment(CurrentArchivePath, newComment);

            // 注释预览的唯一事实源是 _archiveComment：写后立即同步内存缓存与目录树「注释」节点（issue #85）。
            _archiveComment = string.IsNullOrWhiteSpace(newComment) ? null : newComment;
            _archiveCommentIsSfxConfig = false;
            RefreshArchiveCommentTitle();
            RefreshCommentTreeNode();
            // 保存非空注释时立即展示最新文本；清空注释的退出与预览清理由 RefreshCommentTreeNode 统一处理
            if (HasArchiveComment && (_isViewingArchiveComment || SelectedFolder is CommentFolderNode || SelectedEntry == null))
                ShowArchiveCommentInPreview();

            StatusMessage = LocalizationManager.T("Status_CommentSaved");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{LocalizationManager.T("Status_CommentSaveFailed")}: {ex.Message}";
        }
    }


    [RelayCommand]
    private void Exit()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            AppShutdown.Request(desktop.Shutdown);
    }

    [RelayCommand]
    private async Task OpenAbout()
    {
        if (ShowAboutDialog != null)
            await ShowAboutDialog();
    }

    [RelayCommand]
    private async Task OpenDonate()
    {
        if (ShowDonateDialog != null)
            await ShowDonateDialog();
    }

    [RelayCommand]
    private void TogglePreview()
    {
        IsPreviewVisible = !IsPreviewVisible;
    }

    [RelayCommand]
    private void ToggleProgressBars()
    {
        ShowProgressBars = !ShowProgressBars;
        _appSettings.ShowProgressBars = ShowProgressBars;
        SaveSetting(s => s.ShowProgressBars = ShowProgressBars);

        // 刷新数据条显示：开启 → 重算比例；关闭 → 比例清零。
        // 数据条 Rectangle 的宽度绑定这些比例（SizeRatio / CompressedSizeRatio /
        // DateRatio / RatioBarValue）→ 归零即隐藏、重算即显示。
        // 等价 WPF 版 ToggleProgressBars_Click 里的 FilterFiles(_currentFolder)
        // （重填条目 → 比例归零/重算），但这里保留当前条目与选中项，不重建集合。
        if (ShowProgressBars)
            ComputeProgressBarRatios();
        else
            ClearProgressBarRatios();

        // 同步每个条目的数据条开关（与 PopulateEntries 中的赋值保持一致）
        foreach (var item in CurrentEntries)
        {
            item.ProgressBarEnabled = ShowProgressBars;
        }
    }

    // ── 卡片信息行切换（Tile/Content 假列头右键菜单唯一入口，thumbnail-card-badge-and-row-bars T2）──

    /// <summary>
    /// 切换一个卡片信息行的显示并重注入行资源。落盘走合并写（惯例同 <see cref="ToggleProgressBars"/>：
    /// 直接 <see cref="AppSettings.Save"/> 会用启动副本整体覆盖用户刚在设置窗保存的其它设置）。
    /// **禁止**在此触发 ThumbnailStyleChanged——行显隐与解码无关，触发会导致整包缩略图重解码。
    /// </summary>
    private void ToggleCardRowCore(bool isTileLayout, CardRowKind kind)
    {
        var newValue = !GetCardRowValue(_appSettings, isTileLayout, kind);

        // 双写：启动内存副本（= Load() 缓存实例，保持读侧一致）+ 合并落盘
        ApplyCardRow(_appSettings, isTileLayout, kind, newValue);
        SaveSetting(s => ApplyCardRow(s, isTileLayout, kind, newValue));

        App.RefreshThumbnailRowResources();
    }

    /// <summary>读加映射的当前值（(模式, 行) → AppSettings 字段；纯映射，不许反射/表达式树）。</summary>
    internal static bool GetCardRowValue(AppSettings settings, bool isTile, CardRowKind kind) => (isTile, kind) switch
    {
        (true, CardRowKind.Size) => settings.TileRowShowSize,
        (true, CardRowKind.CompressedSize) => settings.TileRowShowCompressedSize,
        (true, CardRowKind.Ratio) => settings.TileRowShowRatio,
        (true, CardRowKind.Date) => settings.TileRowShowDate,
        (false, CardRowKind.Size) => settings.ContentRowShowSize,
        (false, CardRowKind.CompressedSize) => settings.ContentRowShowCompressedSize,
        (false, CardRowKind.Ratio) => settings.ContentRowShowRatio,
        (false, CardRowKind.Date) => settings.ContentRowShowDate,
        _ => true,
    };

    /// <summary>写映射（(模式, 行) → AppSettings 字段；纯映射且不落盘，落盘由调用方合并写）。</summary>
    internal static void ApplyCardRow(AppSettings settings, bool isTile, CardRowKind kind, bool value)
    {
        switch (isTile, kind)
        {
            case (true, CardRowKind.Size): settings.TileRowShowSize = value; break;
            case (true, CardRowKind.CompressedSize): settings.TileRowShowCompressedSize = value; break;
            case (true, CardRowKind.Ratio): settings.TileRowShowRatio = value; break;
            case (true, CardRowKind.Date): settings.TileRowShowDate = value; break;
            case (false, CardRowKind.Size): settings.ContentRowShowSize = value; break;
            case (false, CardRowKind.CompressedSize): settings.ContentRowShowCompressedSize = value; break;
            case (false, CardRowKind.Ratio): settings.ContentRowShowRatio = value; break;
            case (false, CardRowKind.Date): settings.ContentRowShowDate = value; break;
        }
    }

    [RelayCommand]
    private void ToggleTileRow(CardRowKind kind) => ToggleCardRowCore(true, kind);

    [RelayCommand]
    private void ToggleContentRow(CardRowKind kind) => ToggleCardRowCore(false, kind);

    [RelayCommand]
    private void ToggleSepDirBaseline()
    {
        SeparateDirBaseline = !SeparateDirBaseline;
        _appSettings.SeparateDirBaseline = SeparateDirBaseline;
        SaveSetting(s => s.SeparateDirBaseline = SeparateDirBaseline);
        PopulateEntries();
    }

    [RelayCommand]
    private void ToggleInfoPanelOrientation()
    {
        Preview.ToggleInfoPanelOrientation();
        // 持久化方向设置（与 ToggleInfoPanelVisibility 一致，合并写避免覆盖设置窗口的其他变更）
        SaveSetting(s => s.InfoPanelOrientation = Preview.InfoPanelOrientation);
    }

    [RelayCommand]
    private void ToggleInfoPanelVisibility()
    {
        Preview.ShowInfoPanel = !Preview.ShowInfoPanel;
        _appSettings.ShowPreviewInfoPanel = Preview.ShowInfoPanel;
        SaveSetting(s => s.ShowPreviewInfoPanel = Preview.ShowInfoPanel);
    }

    /// <summary>
    /// 手动保存内容区布局快照（目录树/文件列表列宽 + 预览面板各位置尺寸）。
    /// 由 View 的 SaveLayoutAction 实际读 Grid 并写盘。
    /// </summary>
    [RelayCommand]
    private void SaveLayout()
    {
        SaveLayoutAction?.Invoke();
    }

    // ── Recent Files ──

    public ObservableCollection<string> RecentFiles { get; } = new(RecentFilesManager.GetPaths());

    [RelayCommand]
    private async Task OpenRecentFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            StatusMessage = LocalizationManager.T("Status_FileNotFound");
            RecentFiles.Remove(path);
            return;
        }
        await LoadArchiveAsync(path);
    }

    [RelayCommand]
    private void ClearRecentFiles()
    {
        RecentFilesManager.Clear();
        RecentFiles.Clear();
    }
}

/// <summary>
/// 匹配模式 ComboBox 选项包装，用于显示本地化文本并保留 FilterMatchMode 值。
/// </summary>
public class FilterMatchModeInfo
{
    public FilterMatchMode Value { get; init; }
    public string Display { get; set; } = "";
}
