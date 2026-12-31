using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using MantisZip.Core.Models;
using MantisZip.Core.Services;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Controls;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using System.Diagnostics;
using System.IO;
using System.Collections.ObjectModel;
using System.Linq;

namespace MantisZip.UI.Avalonia.ViewModels;

public partial class SettingsWindowViewModel : ObservableObject
{
    private readonly AppSettings _settings;

    [ObservableProperty]
    private string _defaultFormat;

    [ObservableProperty]
    private int _defaultLevel;

    [ObservableProperty]
    private bool _enableImagePreview;

    [ObservableProperty]
    private bool _enableTextPreview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxTextPreviewMB))]
    [NotifyPropertyChangedFor(nameof(MaxTextPreviewMBText))]
    private long _maxTextPreviewBytes;

    [ObservableProperty]
    private int _textPreviewFontSize;

    [ObservableProperty]
    private string _textPreviewFontFamily = "";

    [ObservableProperty]
    private int _fontPreviewFontSize = 24;

    [ObservableProperty]
    private string _fontPreviewSampleText = "The quick brown fox jumps over the lazy dog.\n0123456789\n天地玄黄 宇宙洪荒 日月盈昃 辰宿列张";

    [ObservableProperty]
    private int _maxTablePreviewRows = 100;

    [ObservableProperty]
    private int _maxTablePreviewCols = 100;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxPreviewFileSizeMB))]
    [NotifyPropertyChangedFor(nameof(MaxPreviewFileSizeMBText))]
    private long _maxPreviewFileSize = 20 * 1024 * 1024;

    [ObservableProperty]
    private int _previewPosition = 4;

    [ObservableProperty]
    private string _infoPanelOrientation = "Vertical";

    [ObservableProperty]
    private bool _showPreviewPanel = true;

    [ObservableProperty]
    private bool _showPreviewInfoPanel = true;

    [ObservableProperty]
    private bool _enableFormatDetection = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewHeadSizeKB))]
    [NotifyPropertyChangedFor(nameof(PreviewHeadSizeKBText))]
    private int _previewHeadSize = 4096;

    // ── HTML Preview Security ──
    [ObservableProperty]
    private bool _allowJavaScript;

    [ObservableProperty]
    private bool _allowExternalResources;

    [ObservableProperty]
    private bool _allowNavigation;

    // ── Metadata Panel Settings ──
    public MetadataPanelSettingsViewModel MetadataPanelSettings { get; }

    [ObservableProperty]
    private bool _enableDebugLogging;

    /// <summary>
    /// 自动检查更新的频率下拉框选中项（0=关闭 / 1=每次启动 / 2=每天 / 3=每周）。
    /// 存下标而不是枚举，是为了让 ComboBox 只用 SelectedIndex 绑定，不需要 ItemTemplate/转换器。
    /// </summary>
    [ObservableProperty]
    private int _updateFrequencyIndex = 2;

    /// <summary>压缩完成后打开输出所在目录（与解压端 <see cref="OpenFolderAfterExtract"/> 对称）。</summary>
    [ObservableProperty]
    private bool _openFolderAfterCompress;

    // ── 压缩文件名模板（v0.5.7，三入口各自的默认值；留空 = 按原规则命名） ──
    [ObservableProperty]
    private string _fileNameTemplateDialog = "";

    [ObservableProperty]
    private string _fileNameTemplateQuick = "";

    [ObservableProperty]
    private string _fileNameTemplateSeparate = "";

    // ── 包内根目录四态默认值（v0.5.8） ──
    // 用 Option(Display, Value) 下拉与「文件冲突默认策略」保持同一种交互，
    // Value 存枚举名（不是数值），将来加减值不会让旧配置错位。

    public System.Collections.ObjectModel.ObservableCollection<Option> CompressRootModeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedCompressRootModeOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ExtractRootModeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedExtractRootModeOption;

    /// <summary>
    /// 压缩端套根时的默认根名。缓冲的初值只是「设置还没装载」时的占位，真实值由
    /// <c>LoadFromSettings</c> 从 <see cref="AppSettings.CompressRootName"/> 取（出厂 <c>{parent}</c>）。
    /// </summary>
    [ObservableProperty] private string _compressRootName = "";

    /// <summary>
    /// 根目录名预设的下拉项（与压缩对话框共用同一份库，增删即时持久化）。
    /// 与 <see cref="FileNameTemplatePresetOptions"/> 是**两份独立的库**：根名只有 5 个占位符。
    /// </summary>
    public System.Collections.ObjectModel.ObservableCollection<MantisZip.Core.Utils.FileNameTemplatePreset> RootNamePresetOptions { get; } = new();

    /// <summary>根名预设名框里的内容（可编辑下拉的文本，双向）。空串 = 还没选/还没起名。</summary>
    [ObservableProperty] private string? _rootNamePresetName;

    /// <summary>根名预设操作提示（保存/更新/超限/删除）。成功与失败共用一条槽，靠 IsError 区分。</summary>
    [ObservableProperty] private string? _rootNamePresetMessage;

    [ObservableProperty] private bool _isRootNamePresetMessageError;

    /// <summary>压缩端四态默认值的枚举名（与 <see cref="CompressRootModeOptions"/> 的 Value 对应）。</summary>
    [ObservableProperty] private string _compressRootMode = nameof(RootDirectoryMode.Original);

    /// <summary>解压端四态默认值的枚举名。</summary>
    [ObservableProperty] private string _extractRootMode = nameof(RootDirectoryMode.SmartWrap);

    // ── 智能解压两档（v0.5.8 第二项） ──
    // 只影响「智能解压」三个入口（工具栏 / 右键 / 双击关联），不影响解压设置对话框。
    public System.Collections.ObjectModel.ObservableCollection<Option> SmartExtractRootModeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSmartExtractRootModeOption;

    /// <summary>智能解压两档的枚举名（与 <see cref="SmartExtractRootModeOptions"/> 的 Value 对应）。</summary>
    [ObservableProperty] private string _smartExtractRootMode = nameof(RootDirectoryMode.SmartWrap);

    // ── Compression advanced ──
    [ObservableProperty]
    private string _sevenZipCompressionMethod = "LZMA2";

    [ObservableProperty]
    private bool _sevenZipSolid = true;

    [ObservableProperty]
    private bool _sevenZipMultithreaded = true;

    [ObservableProperty]
    private string _sevenZipSolidBlockSize = "";

    [ObservableProperty]
    private string _customSolidSizeText = "";

    /// <summary>自定义固实块大小输入框是否可见（选「自定义」时显示，规则 6：隐藏而非禁用）。</summary>
    public bool IsCustomSolidSizeVisible => SelectedSevenZipSolidBlockSizeOption?.Value == "-1";

    /// <summary>自定义固实块大小输入框旁的单位提示（i18n）。</summary>
    public string CustomSolidSizeHintText => LocalizationManager.T("FormatOptions_7z_SolidBlockSize_CustomHint");

    partial void OnSelectedSevenZipSolidBlockSizeOptionChanged(Option? value)
    {
        OnPropertyChanged(nameof(IsCustomSolidSizeVisible));
    }

    [ObservableProperty]
    private string _sevenZipDictionarySize = "";

    [ObservableProperty]
    private string _customDictSizeText = "";

    /// <summary>自定义字典大小输入框是否可见（选「自定义」时显示，规则 6：隐藏而非禁用）。</summary>
    public bool IsCustomDictSizeVisible => SelectedSevenZipDictionarySizeOption?.Value == "-1";

    /// <summary>自定义字典大小输入框旁的单位提示（i18n）。</summary>
    public string CustomDictSizeHintText => LocalizationManager.T("FormatOptions_7z_DictSize_CustomHint");

    partial void OnSelectedSevenZipDictionarySizeOptionChanged(Option? value)
    {
        OnPropertyChanged(nameof(IsCustomDictSizeVisible));
    }

    [ObservableProperty]
    private int _sevenZipNumFastBytes = 0;

    [ObservableProperty]
    private string _sevenZipMatchFinder = "";

    [ObservableProperty]
    private string _zipCompressionMethod = "deflate";

    [ObservableProperty]
    private string _zipEncryptionMethod = "aes256";

    [ObservableProperty]
    private string _zipEncoding = "utf-8";

    [ObservableProperty]
    private bool _sevenZipEncryptHeaders = true;

    // ── Adaptive Compression (三个独立开关) ──
    [ObservableProperty]
    private bool _adaptiveCompression;

    [ObservableProperty]
    private bool _adaptiveSmartDetect;

    [ObservableProperty]
    private bool _multiThreadedCompression;

    partial void OnAdaptiveCompressionChanged(bool value) => NotifyAdaptiveProperties();
    partial void OnAdaptiveSmartDetectChanged(bool value) => NotifyAdaptiveProperties();
    partial void OnMultiThreadedCompressionChanged(bool value)
    {
        NotifyAdaptiveProperties();
        RefreshAdaptiveRulesMtState();
    }

    private void NotifyAdaptiveProperties()
    {
        OnPropertyChanged(nameof(IsSmartDetectVisible));
        OnPropertyChanged(nameof(IsAdaptiveContentVisible));
        OnPropertyChanged(nameof(IsUserRulesSectionVisible));
        OnPropertyChanged(nameof(IsFormatCatalogSectionVisible));
        // 多线程提示随开关实时显隐（此前漏通知，勾选/取消后要重开窗口才正确）
        OnPropertyChanged(nameof(IsAdaptiveOverridesMtWarningVisible));
    }

    /// <summary>规则行内「多线程下不生效」标记随多线程开关实时刷新。</summary>
    private void RefreshAdaptiveRulesMtState()
    {
        foreach (var rule in AdaptiveOverrides)
            rule.IsMultiThreadedEnabled = MultiThreadedCompression;
    }

    /// <summary>魔数检测开关是否可见（Phase 2 / Task 11：随自适应开关显示）。</summary>
    public bool IsSmartDetectVisible => AdaptiveCompression;

    /// <summary>自适应内容区域是否可见（自适应或多线程任一开启）。</summary>
    public bool IsAdaptiveContentVisible => AdaptiveCompression || MultiThreadedCompression;

    /// <summary>用户自定义规则区域是否可见（Phase 2 / Task 11：随自适应开关显示；多线程下规则同样生效，故不与多线程互斥）。</summary>
    public bool IsUserRulesSectionVisible => AdaptiveCompression;

    /// <summary>格式目录区域是否可见（Phase 2 / Task 11：随自适应开关显示）。</summary>
    public bool IsFormatCatalogSectionVisible => AdaptiveCompression;

    /// <summary>内置格式（只读，供 UI 展示）。</summary>
    public ObservableCollection<FormatDefinitionViewModel> BuiltInFormats { get; } = new();

    /// <summary>用户自定义格式（ObservableCollection for UI binding）。</summary>
    public ObservableCollection<FormatDefinitionViewModel> CustomFormats { get; } = new();

    /// <summary>用户自定义规则（ObservableCollection for UI binding）。</summary>
    public ObservableCollection<AdaptiveOverrideRuleViewModel> AdaptiveOverrides { get; } = new();

    [ObservableProperty]
    private string _logPrivacyMode = "extension";

    // ── Compress（文件冲突默认策略） ──
    [ObservableProperty]
    private string _compressFileConflictAction = "ask";

    // ── Extract ──
    [ObservableProperty]
    private string _extractDestination;

    [ObservableProperty]
    private string _fileConflictAction;

    [ObservableProperty]
    private bool _openFolderAfterExtract;

    [ObservableProperty]
    private bool _enableDragExtract;

    [ObservableProperty]
    private string _dragOverlayStyle = "plates";

    [ObservableProperty]
    private bool _extractPreserveFullPath;

    [ObservableProperty]
    private bool _deleteArchiveAfterExtract;

    [ObservableProperty]
    private string _doubleClickAction = "open";

    [ObservableProperty]
    private long _doubleClickOpenThreshold = 10 * 1024 * 1024;

    /// <summary>DoubleClickOpenThreshold 的 MB 版本（UI 显示用）</summary>
    public long DoubleClickOpenThresholdMB
    {
        get => DoubleClickOpenThreshold / (1024 * 1024);
        set
        {
            if (value < 0) value = 0;
            DoubleClickOpenThreshold = value * (1024 * 1024);
            OnPropertyChanged();
        }
    }

    partial void OnDoubleClickOpenThresholdChanged(long value)
    {
        OnPropertyChanged(nameof(DoubleClickOpenThresholdMB));
    }

    // ── Parallel Extract ──
    [ObservableProperty]
    private bool _enableParallelExtract;

    [ObservableProperty]
    private bool _smartParallelDegree;

    [ObservableProperty]
    private int _smartSsdDegree = 12;

    [ObservableProperty]
    private int _smartHddDegree = 8;

    /// <summary>智能关闭时使用的固定线程数（手动，1-16）。</summary>
    [ObservableProperty]
    private int _manualParallelDegree = 4;

    [ObservableProperty]
    private bool _largeArchivePreTest;

    [RelayCommand]
    private void ShowParallelHelp()
    {
        ShowParallelHelpRequested?.Invoke();
    }

    /// <summary>帮助弹窗打开请求（由 SettingsWindow code-behind 订阅并弹窗）。</summary>
    public event Action? ShowParallelHelpRequested;

    partial void OnSmartParallelDegreeChanged(bool value)
    {
        OnPropertyChanged(nameof(SmartParallelDegreeText));
        NotifyParallelVisibility();
    }

    partial void OnEnableParallelExtractChanged(bool value)
    {
        NotifyParallelVisibility();
    }

    /// <summary>集中通知并行解压相关派生属性（规则：集中通知模式）。</summary>
    private void NotifyParallelVisibility()
    {
        OnPropertyChanged(nameof(IsPreTestVisible));
        OnPropertyChanged(nameof(IsSmartDegreeVisible));
        OnPropertyChanged(nameof(IsManualDegreeVisible));
    }

    /// <summary>大包预测试开关可见性：全局开关与智能并行度均开启时显示（规则 6）。</summary>
    public bool IsPreTestVisible => EnableParallelExtract && SmartParallelDegree;

    /// <summary>SSD/HDD 线程数可见性：全局开关与智能并行度均开启时显示。</summary>
    public bool IsSmartDegreeVisible => EnableParallelExtract && SmartParallelDegree;

    /// <summary>手动线程数可见性：全局开关开启且智能关闭时显示。</summary>
    public bool IsManualDegreeVisible => EnableParallelExtract && !SmartParallelDegree;

    // ── ContextMenu ──
    [ObservableProperty]
    private bool _enableOpenMenu;

    [ObservableProperty]
    private bool _enableCompressMenu;

    [ObservableProperty]
    private bool _enableCompressSeparate;

    [ObservableProperty]
    private bool _enableCompressCombined;

    [ObservableProperty]
    private bool _enableExtractHereMenu;

    [ObservableProperty]
    private bool _enableSmartExtractMenu;

    [ObservableProperty]
    private bool _enableExtractToNamedMenu;

    [ObservableProperty]
    private bool _enableExtractToMenu;

    [ObservableProperty]
    private bool _showMenuIcons;

    [ObservableProperty]
    private bool _enableDynamicMenu;

    [ObservableProperty]
    private string _shellStatusText = "";

    [ObservableProperty]
    private bool _isShellInstalled;

    public bool IsShellNotInstalled => !IsShellInstalled;

    partial void OnIsShellInstalledChanged(bool value)
    {
        OnPropertyChanged(nameof(IsShellNotInstalled));
    }

    // ── Advanced ──
    [ObservableProperty]
    private string _sevenZipPath;

    [ObservableProperty]
    private bool _preserveDirectoryRoot;

    [ObservableProperty]
    private bool _cleanTempOnStartup;

    [ObservableProperty]
    private bool _allowElevation;

    // ── Default path priority ──
    public ObservableCollection<PathPriorityItemModel> PathPriorityItems { get; } = new();

    [ObservableProperty]
    private string _customPath = "";

    // ── 文件选择器面板标签 ──
    /// <summary>是否记住上次使用的面板标签；false = 固定用 <see cref="SelectedPickerTabOption"/>。</summary>
    [ObservableProperty]
    private bool _pickerRememberTab = true;

    // ── Language ──
    [ObservableProperty]
    private string _selectedLanguage = "zh";

    // ── Appearance ──
    [ObservableProperty]
    private string _theme = "System";

    [ObservableProperty]
    private int _maxRecentFiles = 10;

    [ObservableProperty]
    private int _autoCloseDelaySeconds = 5;

    /// <summary>进度窗口默认钉住（📌）：true = 一打开就钉住，完成/出错都等手动关。</summary>
    [ObservableProperty]
    private bool _progressPinByDefault;

    [ObservableProperty]
    private string _appFontFamily = "";

    [ObservableProperty]
    private string _compactnessMode = "Normal";

    // ── 外观 → 缩略图（缩略图列表的长相） ──
    /// <summary>缩略图卡是否显示 1px 外边框（默认 false = 与引入该设置前一致）。</summary>
    [ObservableProperty]
    private bool _thumbnailShowBorder;

    /// <summary>是否保留透明背景（true = 透明区域露出列表底色；false = 垫 <see cref="ThumbnailBackdropColor"/>）。</summary>
    [ObservableProperty]
    private bool _thumbnailUseTransparency = true;

    /// <summary>不保留透明时垫的底色（#RRGGBB）。取色器绑定的是 Avalonia <c>Color</c>，保存时转字符串。</summary>
    [ObservableProperty]
    private Color _thumbnailBackdropColor = Colors.White;

    /// <summary>缩略图卡片边长选项：小 96 / 中 128 / 大 160（<see cref="Option.Value"/> 存像素字符串，保存时解析）。</summary>
    [ObservableProperty]
    private Option? _selectedThumbnailSizeOption;

    /// <summary>取色后刷新按钮上的色值文案。</summary>
    partial void OnThumbnailBackdropColorChanged(Color value)
    {
        OnPropertyChanged(nameof(ThumbnailBackdropColorHex));
    }

    // ── Password ──
    [ObservableProperty]
    private bool _showPasswordMatchNotification;

    [ObservableProperty]
    private bool _passwordRevealByDefault;

    // ── Password Defaults（issue #87）──
    // 四项只影响「压缩设置窗 / 密码对话框打开时的初始状态」，与上面两个实时选项语义不同。
    // 密码模式在设置页是两档下拉（SettingsWindow 全页无 RadioButton），压缩设置窗那边才是单选按钮。

    /// <summary>密码模式默认值的后备字段（"library" / "new"），下拉选中的 Value 与它对齐。</summary>
    private string _passwordModeDefault = "library";

    [ObservableProperty]
    private bool _autoGenerateRulesByDefault = true;

    [ObservableProperty]
    private bool _updateMatchingRulesByDefault = true;

    [ObservableProperty]
    private bool _savePermanentlyByDefault;

    // ── File Assoc ──
    [ObservableProperty]
    private bool _assocZip = true;

    [ObservableProperty]
    private bool _assoc7z = true;

    [ObservableProperty]
    private bool _assocRar = true;

    [ObservableProperty]
    private bool _assocTar = true;

    [ObservableProperty]
    private bool _assocTarGz = true;

    [ObservableProperty]
    private bool _assocGz = true;

    [ObservableProperty]
    private bool _assocIso;

    // Per-extension assoc items (UI list)
    public System.Collections.ObjectModel.ObservableCollection<FormatAssocItemModel> AssocItems { get; } = new();

    /// <summary>批量改写 <see cref="AssocItems"/> 的勾选时暂时抑制逐项落盘（避免一次操作写 N 次 settings.json）。</summary>
    private bool _suppressAssocPersist;

    [RelayCommand]
    private async Task AddCustomAssoc()
    {
        try
        {
            var dlg = new MantisZip.UI.Avalonia.Dialogs.AddAssocDialog();

            // Prefer owning dialog to MainWindow to avoid null-owner dialog issues
            var ownerWindow = (global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (ownerWindow == null)
            {
                App.DebugLog("AddCustomAssoc skipped: no owner window available");
                return;
            }
            var result = await dlg.ShowDialog<bool?>(ownerWindow);
            if (result != true) return;
            var ext = dlg.Extension;
            // validate duplicates
            if (string.IsNullOrEmpty(ext)) return;
            if (AssocItems.Any(i => i.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase)))
            {
                await AppMessageBox.Show(LocalizationManager.T("Settings_Assoc_CustomAlreadyExists"), "", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if ((_settings.CustomAssocExtensions?.Count ?? 0) >= 20)
            {
                await AppMessageBox.Show(LocalizationManager.T("Settings_Assoc_CustomMaxReached"), "", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _settings.CustomAssocExtensions ??= new();
            _settings.CustomAssocExtensions.Add(ext);
            var item = CreateAssocItem(ext, isCustom: true);
            item.DeleteCommand = new RelayCommand(() => DeleteCustomExtension(item));
            AssocItems.Add(item);
        }
        catch (Exception ex)
        {
            App.DebugLog($"AddCustomAssoc failed: {ex.Message}");
            try { await AppMessageBox.Show(string.Format(LocalizationManager.T("Settings_Assoc_AddFailed"), ex.Message), LocalizationManager.T("Settings_Title"), MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
        }
    }

    private void DeleteCustomExtension(FormatAssocItemModel item)
    {
        if (item == null) return;
        if (!item.IsCustom) return;
        _settings.CustomAssocExtensions.Remove(item.Extension);
        AssocItems.Remove(item);
    }

    [RelayCommand]
    private async Task InstallSelectedAssoc()
    {
        // Install only checked items
        var selected = AssocItems.Where(i => i.IsEnabled).Select(i => i.Extension).ToList();
        if (selected.Count == 0) return;
        try
        {
            ShellIntegration.PrepareAssocRegistration();
            ShellIntegration.InstallAssociations(selected);
            PersistAssocFlagsNow();
            RefreshAssocStatus();
            await AppMessageBox.Show(LocalizationManager.T("Settings_Assoc_InstallDone"), LocalizationManager.T("Settings_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.DebugLog($"InstallSelectedAssoc failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task UninstallAllAssoc()
    {
        try
        {
            ShellIntegration.UninstallAssociations();
            SetBuiltInAssocFlags(false);
            PersistAssocFlagsNow();
            RefreshAssocStatus();
            await AppMessageBox.Show(LocalizationManager.T("Settings_Assoc_UninstallDone"), LocalizationManager.T("Settings_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.DebugLog($"UninstallAllAssoc failed: {ex.Message}");
        }
    }

    private FormatAssocItemModel CreateAssocItem(string ext, bool isCustom = false)
    {
        var desc = ext switch
        {
            ".zip" => LocalizationManager.T("Settings_Assoc_FormatDesc_Zip"),
            ".7z" => LocalizationManager.T("Settings_Assoc_FormatDesc_7z"),
            ".rar" => LocalizationManager.T("Settings_Assoc_FormatDesc_Rar"),
            ".tar" => LocalizationManager.T("Settings_Assoc_FormatDesc_Tar"),
            ".tgz" or ".tar.gz" => LocalizationManager.T("Settings_Assoc_FormatDesc_TarGz"),
            ".gz" => LocalizationManager.T("Settings_Assoc_FormatDesc_Gz"),
            ".iso" => LocalizationManager.T("Settings_Assoc_FormatDesc_Iso"),
            ".jar" or ".war" or ".ear" => LocalizationManager.T("Settings_Assoc_FormatDesc_Jar"),
            ".apk" => LocalizationManager.T("Settings_Assoc_FormatDesc_Apk"),
            ".001" => LocalizationManager.T("Settings_Assoc_FormatDesc_Volume"),
            _ => LocalizationManager.T("Settings_Assoc_UserCustom")
        };

        var item = new FormatAssocItemModel
        {
            Extension = ext,
            Description = desc,
            Icon = IconService.GetFileIcon(ext),
            IsCustom = isCustom,
            IsEnabled = IsEnabledFromSettings(ext),
            IsOpenDialogVisible = IsOpenDialogVisibleFromSettings(ext),
            CurrentHandler = ShellIntegration.GetCurrentHandler(ext)
        };

        // 勾选即时落盘（不等「保存」按钮）：自愈判据读的就是设置里的集合，
        // 取消关联后如果不立刻写，下次启动会被 SelfHealAssociations 装回来。
        item.PropertyChanged += (_, e) =>
        {
            if (_suppressAssocPersist) return;
            if (e.PropertyName is nameof(FormatAssocItemModel.IsEnabled)
                or nameof(FormatAssocItemModel.IsOpenDialogVisible))
            {
                PersistAssocCollections();
            }
        };

        return item;
    }

    private bool IsEnabledFromSettings(string ext)
        => AssocPreferences.IsAssocEnabled(_settings, ext);

    private bool IsOpenDialogVisibleFromSettings(string ext)
        => AssocPreferences.IsOpenDialogVisible(_settings, ext);

    private void RefreshAssocStatus()
    {
        // 期间会逐项写 IsEnabled / IsOpenDialogVisible；这里只是把设置里的值刷回 UI，
        // 不该反过来再触发落盘（否则保存 → 刷新 → 再保存）。
        _suppressAssocPersist = true;
        try
        {
            foreach (var item in AssocItems)
            {
                item.CurrentHandler = ShellIntegration.GetCurrentHandler(item.Extension);
                item.IsEnabled = IsEnabledFromSettings(item.Extension);
                item.IsOpenDialogVisible = IsOpenDialogVisibleFromSettings(item.Extension);
            }
        }
        finally
        {
            _suppressAssocPersist = false;
        }
    }

    /// <summary>把全部内置格式的关联复选框置为指定状态（不刷新状态、不持久化）。</summary>
    private void SetBuiltInAssocFlags(bool enabled)
    {
        _suppressAssocPersist = true;
        try
        {
            foreach (var item in AssocItems)
            {
                item.IsEnabled = enabled;
            }
        }
        finally
        {
            _suppressAssocPersist = false;
        }
    }

    /// <summary>
    /// 把「关联」与「打开对话框筛选」两列的当前勾选状态写回 AppSettings 并持久化（不等「保存」按钮）。
    /// </summary>
    /// <remarks>
    /// 自愈判据含「该格式未被用户显式禁用」，故取消/卸载关联必须立刻留痕，
    /// 否则下次启动会被 ShellIntegration.SelfHealAssociations 重新装回来。
    /// </remarks>
    private void PersistAssocCollections()
    {
        _settings.AssocExtensions = AssocPreferences.Normalize(
            AssocItems.Where(i => i.IsEnabled).Select(i => i.Extension));
        _settings.OpenDialogExtensions = AssocPreferences.Normalize(
            AssocItems.Where(i => i.IsOpenDialogVisible).Select(i => i.Extension));
        _settings.Save();
    }

    /// <summary>兼容旧调用名（安装 / 卸载关联后立即落盘）。</summary>
    private void PersistAssocFlagsNow() => PersistAssocCollections();

    private void PopulateBuiltInFormats()
    {
        BuiltInFormats.Clear();
        var allFormats = FormatCatalog.GetAll();
        foreach (var fmt in allFormats.Where(f => f.IsBuiltIn))
        {
            BuiltInFormats.Add(new FormatDefinitionViewModel
            {
                Id = fmt.Id,
                DisplayName = fmt.DisplayName,
                Extensions = fmt.Extensions,
                IsBuiltIn = true,
            });
        }

        // 用户自定义格式
        CustomFormats.Clear();
        if (_settings.CustomFormats != null)
        {
            foreach (var fmt in _settings.CustomFormats.Where(f => !f.IsBuiltIn))
            {
                CustomFormats.Add(new FormatDefinitionViewModel
                {
                    Id = fmt.Id,
                    DisplayName = fmt.DisplayName,
                    Extensions = fmt.Extensions,
                    MagicHex = fmt.MagicHex,
                    IsBuiltIn = false,
                });
            }
        }
    }

    private void PopulateAdaptiveOverrides()
    {
        AdaptiveOverrides.Clear();
        foreach (var rule in _settings.AdaptiveOverrides)
        {
            AdaptiveOverrides.Add(new AdaptiveOverrideRuleViewModel
            {
                Name = rule.Name,
                NameKey = rule.NameKey,
                FormatIds = rule.FormatIds,
                Level = rule.Level,
                Enabled = rule.Enabled,
                CustomLevel = rule.CustomLevel,
                // 多线程路径下「指定压缩级别」不生效（整组统一用全局级别），行内加标记提示
                IsMultiThreadedEnabled = MultiThreadedCompression,
            });
        }
    }

    /// <summary>
    /// 重建「文件关联」列表：行来自 <see cref="MantisZip.Core.Utils.ArchiveExtensionCatalog"/>（格式单一事实源），
    /// 末尾追加用户自定义扩展名。
    /// </summary>
    private void PopulateAssocItems()
    {
        AssocItems.Clear();

        foreach (var info in MantisZip.Core.Utils.ArchiveExtensionCatalog.Listed)
        {
            var item = CreateAssocItem(info.Extension, isCustom: false);
            item.DeleteCommand = null;
            AssocItems.Add(item);
        }

        if (_settings.CustomAssocExtensions != null)
        {
            foreach (var c in _settings.CustomAssocExtensions)
            {
                // 目录里的内置格式已在上面出现过（AddCustomAssoc 也会拒绝重复），这里只补目录外的新扩展名
                if (MantisZip.Core.Utils.ArchiveExtensionCatalog.Contains(c)) continue;
                var item = CreateAssocItem(c, isCustom: true);
                item.DeleteCommand = new RelayCommand(() => DeleteCustomExtension(item));
                AssocItems.Add(item);
            }
        }
    }

    // ── Combo ItemSource properties ──
    public System.Collections.ObjectModel.ObservableCollection<Option> DefaultFormatOptions { get; } = new();
    [ObservableProperty] private Option? _selectedDefaultFormatOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> DefaultLevelOptions { get; } = new();
    [ObservableProperty] private Option? _selectedDefaultLevelOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> PreviewPositionOptions { get; } = new();
    [ObservableProperty] private Option? _selectedPreviewPositionOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> InfoPanelOrientationOptions { get; } = new();
    [ObservableProperty] private Option? _selectedInfoPanelOrientationOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ThemeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedThemeOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> CompactnessModeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedCompactnessModeOption;

    /// <summary>缩略图卡片边长三档（小 96 / 中 128 / 大 160）。</summary>
    public System.Collections.ObjectModel.ObservableCollection<Option> ThumbnailSizeOptions { get; } = new();

    public System.Collections.ObjectModel.ObservableCollection<Option> SelectedLanguageOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSelectedLanguageOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> LogPrivacyModeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedLogPrivacyModeOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ExtractDestinationOptions { get; } = new();
    [ObservableProperty] private Option? _selectedExtractDestinationOption;

    // 左侧「路径切换面板」固定标签（Value = Controls.PathTab 成员名，与 AppSettings.PickerSourceTab 同构）
    public System.Collections.ObjectModel.ObservableCollection<Option> PickerTabOptions { get; } = new();
    [ObservableProperty] private Option? _selectedPickerTabOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> FileConflictActionOptions { get; } = new();
    [ObservableProperty] private Option? _selectedFileConflictActionOption;

    // 压缩文件冲突默认策略（ask/overwrite/add/rename/skip）
    public System.Collections.ObjectModel.ObservableCollection<Option> CompressFileConflictActionOptions { get; } = new();
    [ObservableProperty] private Option? _selectedCompressFileConflictActionOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> DoubleClickActionOptions { get; } = new();

    // 拖拽覆盖层样式（plates = 半透明底板 / dark = 加深蒙层）
    public System.Collections.ObjectModel.ObservableCollection<Option> DragOverlayStyleOptions { get; } = new();
    [ObservableProperty] private Option? _selectedDragOverlayStyleOption;
    [ObservableProperty] private Option? _selectedDoubleClickActionOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> TextFontFamilyOptions { get; } = new();
    [ObservableProperty] private Option? _selectedTextFontFamilyOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> AppFontFamilyOptions { get; } = new();
    [ObservableProperty] private Option? _selectedAppFontFamilyOption;

    // ── Compression advanced combos ──
    public System.Collections.ObjectModel.ObservableCollection<Option> SevenZipCompressionMethodOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSevenZipCompressionMethodOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> SevenZipSolidBlockSizeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSevenZipSolidBlockSizeOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> SevenZipDictionarySizeOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSevenZipDictionarySizeOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> SevenZipNumFastBytesOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSevenZipNumFastBytesOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> SevenZipMatchFinderOptions { get; } = new();
    [ObservableProperty] private Option? _selectedSevenZipMatchFinderOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ZipCompressionMethodOptions { get; } = new();
    [ObservableProperty] private Option? _selectedZipCompressionMethodOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ZipEncryptionMethodOptions { get; } = new();
    [ObservableProperty] private Option? _selectedZipEncryptionMethodOption;

    public System.Collections.ObjectModel.ObservableCollection<Option> ZipEncodingOptions { get; } = new();
    [ObservableProperty] private Option? _selectedZipEncodingOption;

    // ── Password Defaults（issue #87）──
    // 密码模式默认值用两档下拉而不是单选：本页 61 个 ComboBox、0 个 RadioButton，
    // 风格上就该是下拉（压缩设置窗里的两档才是 RadioButton，两边形态不同是有意的）。
    public System.Collections.ObjectModel.ObservableCollection<Option> PasswordModeDefaultOptions { get; } = new();
    [ObservableProperty] private Option? _selectedPasswordModeDefaultOption;

    // ── Localized strings ──

    public string WindowTitle => LocalizationManager.T("Settings_Title");
    public string MetadataMoveUpTooltip => LocalizationManager.T("Settings_Metadata_MoveUpTooltip");
    public string MetadataMoveDownTooltip => LocalizationManager.T("Settings_Metadata_MoveDownTooltip");
    public string AssocDeleteTooltip => LocalizationManager.T("Settings_Assoc_DeleteTooltip");
    public string PathMoveUpTooltip => LocalizationManager.T("Settings_Path_MoveUpTooltip");
    public string PathMoveDownTooltip => LocalizationManager.T("Settings_Path_MoveDownTooltip");
    public string TabPreviewHeader => LocalizationManager.T("Settings_TabPreview");
    public string TabCompressHeader => LocalizationManager.T("Settings_TabCompress");
    public string TabExtractHeader => LocalizationManager.T("Settings_TabExtract");
    public string TabContextMenuHeader => LocalizationManager.T("Settings_TabContextMenu");
    public string TabAdvancedHeader => LocalizationManager.T("Settings_TabAdvanced");
    public string TabDebugHeader => LocalizationManager.T("Settings_TabDebug");

    // Compress sub-tab headers
    public string CompressTabGeneralHeader => LocalizationManager.T("Settings_Compress_Tab_General");
    public string CompressTabAdaptiveHeader => LocalizationManager.T("Settings_Compress_Tab_Adaptive");
    public string CompressTabFormatHeader => LocalizationManager.T("Settings_Compress_Tab_Format");

    // Preview strings
    public string EnableImagePreviewText => LocalizationManager.T("Settings_EnableImagePreview");
    public string EnableTextPreviewText => LocalizationManager.T("Settings_EnableTextPreview");
    public string TextPreviewFontSizeText => LocalizationManager.T("Settings_TextPreviewFontSize");
    public string MaxPreviewBytesText => LocalizationManager.T("Settings_MaxPreviewBytes");

    // Preview sub-tab headers
    public string PreviewTabTextHeader => LocalizationManager.T("Settings_Preview_Tab_Text");
    public string PreviewTabFontHeader => LocalizationManager.T("Settings_Preview_Tab_Font");
    public string PreviewTabTableHeader => LocalizationManager.T("Settings_Preview_Tab_Table");
    public string PreviewTabPositionHeader => LocalizationManager.T("Settings_Preview_Tab_Position");

    // Preview — Text sub-tab
    public string PreviewTextFontFamilyText => LocalizationManager.T("Settings_Preview_Text_FontFamily");
    public string PreviewTextMaxSizeText => LocalizationManager.T("Settings_Preview_Text_MaxSize");

    // Preview — Font sub-tab
    public string PreviewFontSampleText => LocalizationManager.T("Settings_Preview_Font_Sample");
    public string PreviewFontPreviewSizeText => LocalizationManager.T("Settings_Preview_Font_PreviewSize");

    // Preview — Table sub-tab
    public string PreviewTableMaxRowsText => LocalizationManager.T("Settings_Preview_Table_MaxRows");
    public string PreviewTableMaxColsText => LocalizationManager.T("Settings_Preview_Table_MaxCols");

    // Preview — Layout sub-tab
    public string PreviewPositionText => LocalizationManager.T("Settings_Preview_Position");
    public string PreviewPositionBottomText => LocalizationManager.T("Settings_Preview_Position_Bottom");
    public string PreviewPositionBelowTreeText => LocalizationManager.T("Settings_Preview_Position_BelowTree");
    public string PreviewPositionBelowListText => LocalizationManager.T("Settings_Preview_Position_BelowList");
    public string PreviewPositionRightText => LocalizationManager.T("Settings_Preview_Position_Right");
    public string PreviewInfoOrientationText => LocalizationManager.T("Settings_Preview_InfoPanelOrientation");
    public string PreviewInfoOrientationHorizontalText => LocalizationManager.T("Settings_Preview_InfoPanel_Horizontal");
    public string PreviewInfoOrientationVerticalText => LocalizationManager.T("Settings_Preview_InfoPanel_Vertical");
    public string PreviewShowPanelText => LocalizationManager.T("Settings_Preview_ShowPanel");
    public string PreviewShowInfoPanelText => LocalizationManager.T("Settings_Preview_ShowInfoPanel");
    public string PreviewMaxFileSizeText => LocalizationManager.T("Settings_Preview_MaxFileSize");

    // Preview — Magic Detection
    public string EnableFormatDetectionText => LocalizationManager.T("Settings_EnableFormatDetection");
    public string PreviewHeadSizeText => LocalizationManager.T("Settings_PreviewHeadSize");

    // Preview sub-tab headers (General / Image / Torrent / Executable / Metadata Panel)
    public string PreviewTabGeneralHeader => LocalizationManager.T("Settings_Preview_Tab_General");
    public string PreviewTabHtmlHeader => LocalizationManager.T("Settings_Preview_Tab_Html");
    public string PreviewTabImageHeader => LocalizationManager.T("Settings_Preview_Tab_Image");
    public string PreviewTabTorrentHeader => LocalizationManager.T("Settings_Preview_Tab_Torrent");
    public string PreviewTabExecutableHeader => LocalizationManager.T("Settings_Preview_Tab_Executable");
    public string PreviewTabMetadataPanelHeader => LocalizationManager.T("Settings_Preview_Tab_MetadataPanel");

    // Section titles
    public string FormatDetectionSectionText => LocalizationManager.T("Settings_FormatDetection");
    public string TorrentComingSoonText => LocalizationManager.T("Settings_Preview_TorrentComingSoon");
    public string PeComingSoonText => LocalizationManager.T("Settings_Preview_PeComingSoon");

    // HTML preview security
    public string HtmlSecuritySectionText => LocalizationManager.T("Settings_HtmlSecurity");
    public string AllowJavaScriptText => LocalizationManager.T("Settings_AllowJavaScript");
    public string AllowExternalResourcesText => LocalizationManager.T("Settings_AllowExternalResources");
    public string AllowNavigationText => LocalizationManager.T("Settings_AllowNavigation");

    public string PasswordOptionsSectionText => LocalizationManager.T("Settings_Pwd_Options");
    // 密码默认值卡片（issue #87）：标题 + 四个标签 + 一行说明
    public string PwdDefaultsSectionText => LocalizationManager.T("Settings_Pwd_Defaults");
    public string PwdModeDefaultText => LocalizationManager.T("Settings_Pwd_ModeDefault");
    public string PwdAutoRulesDefaultText => LocalizationManager.T("Settings_Pwd_AutoRulesDefault");
    public string PwdUpdateRulesDefaultText => LocalizationManager.T("Settings_Pwd_UpdateRulesDefault");
    public string PwdSavePermanentlyDefaultText => LocalizationManager.T("Settings_Pwd_SavePermanentlyDefault");
    public string PwdDefaultsHintText => LocalizationManager.T("Settings_Pwd_Defaults_Hint");
    public string AssocSectionText => LocalizationManager.T("Settings_Assoc_Title");
    public string DebugSectionText => LocalizationManager.T("Settings_Debug_Title");

    // Preview — computed properties (slider-friendly MB)
    public double MaxTextPreviewMB
    {
        get => MaxTextPreviewBytes / (1024.0 * 1024.0);
        set => MaxTextPreviewBytes = (long)(value * 1024 * 1024);
    }

    public string MaxTextPreviewMBText => $"{(int)MaxTextPreviewMB} MB";

    public double MaxPreviewFileSizeMB
    {
        get => MaxPreviewFileSize / (1024.0 * 1024.0);
        set => MaxPreviewFileSize = (long)(value * 1024 * 1024);
    }

    public string MaxPreviewFileSizeMBText => $"{(int)MaxPreviewFileSizeMB} MB";

    // PreviewHeadSize slider — stored as bytes, slider-friendly in KB (1–64)
    public double PreviewHeadSizeKB
    {
        get => PreviewHeadSize / 1024.0;
        set => PreviewHeadSize = (int)(value * 1024);
    }

    public string PreviewHeadSizeKBText => $"{PreviewHeadSize / 1024} KB";

    // Compress strings
    public string DefaultFormatText => LocalizationManager.T("Settings_DefaultFormat");
    public string CompressionLevelText => LocalizationManager.T("Settings_CompressionLevel");
    public string PreserveDirectoryRootText => LocalizationManager.T("Settings_Compress_PreserveRoot");
    public string CompressOpenFolderAfterText => LocalizationManager.T("Settings_Compress_OpenFolderAfter");
    public string CompressOptionsText => LocalizationManager.T("Settings_Compress_Options");

    // 文件名模板分组（v0.5.7）
    public string FileNameTemplateGroupText => LocalizationManager.T("Settings_Compress_FileNameTemplate");
    public string FileNameTemplateHelpText => LocalizationManager.T("Settings_Compress_FileNameTemplate_Help");
    public string FileNameTemplateDialogText => LocalizationManager.T("Settings_Compress_FileNameTemplate_Dialog");
    public string FileNameTemplateQuickText => LocalizationManager.T("Settings_Compress_FileNameTemplate_Quick");
    public string FileNameTemplateSeparateText => LocalizationManager.T("Settings_Compress_FileNameTemplate_Separate");
    public string FileNameTemplateRowHintText => LocalizationManager.T("Settings_Compress_FileNameTemplate_RowHint");
    public string FileNameTemplatePresetHintText => LocalizationManager.T("Settings_Compress_FileNameTemplate_PresetHint");

    /// <summary>设置页根名预设选择器的悬停提示（与文件名模板那句分开，措辞落在「根目录名」上）。</summary>
    public string RootNamePresetHintText => LocalizationManager.T("Compress_RootName_PresetHint");
    // 「插入占位符」按钮文案（设置页三行共用；规则 13 的登记在下面 UpdateLocalizedTexts 里通知）
    public string FileNameTemplateInsertText => LocalizationManager.T("Compress_FileNameTemplate_Insert");
    public string FileNameTemplateInsertTipText => LocalizationManager.T("Compress_FileNameTemplate_InsertTip");

    /// <summary>设置页里的预设选择器下拉项（与压缩对话框共用同一份预设库，增删即时持久化）。</summary>
    public System.Collections.ObjectModel.ObservableCollection<MantisZip.Core.Utils.FileNameTemplatePreset> FileNameTemplatePresetOptions { get; } = new();

    /// <summary>三行各自的预设名框内容（可编辑下拉的文本，双向）。空串 = 还没选/还没起名。</summary>
    [ObservableProperty] private string? _fileNameTemplatePresetNameDialog;
    [ObservableProperty] private string? _fileNameTemplatePresetNameQuick;
    [ObservableProperty] private string? _fileNameTemplatePresetNameSeparate;

    /// <summary>三行各自的预设操作提示（保存/更新/超限/删除）。与行共用一条槽，成功与失败靠 IsError 区分。</summary>
    [ObservableProperty] private string? _fileNameTemplatePresetMessageDialog;
    [ObservableProperty] private string? _fileNameTemplatePresetMessageQuick;
    [ObservableProperty] private string? _fileNameTemplatePresetMessageSeparate;

    [ObservableProperty] private bool _isFileNameTemplatePresetMessageErrorDialog;
    [ObservableProperty] private bool _isFileNameTemplatePresetMessageErrorQuick;
    [ObservableProperty] private bool _isFileNameTemplatePresetMessageErrorSeparate;

    /// <summary>
    /// 某一行预设消息的气泡自动收起后清空该行消息（成功消息 1.6s 后由 TemplatePresetPicker 回调）。
    /// 不清空的话，下次同样的消息值没变、不会触发变更通知，气泡就再也弹不出来。
    /// </summary>
    public void DismissFileNameTemplatePresetMessage(Models.FileNameTemplateRow row)
    {
        SetPresetMessage(row, null, isError: false);
    }

    /// <summary>预设列表来自设置（与压缩对话框共享同一份）。</summary>
    private void ReloadFileNameTemplatePresets()
    {
        FileNameTemplatePresetOptions.Clear();
        foreach (var preset in _settings.FileNameTemplatePresets)
            FileNameTemplatePresetOptions.Add(preset);
    }

    /// <summary>某一行选中了已有预设 → 把它的模板填进本行模板框，名字留在预设名框里。</summary>
    public void ApplyFileNameTemplatePreset(Models.FileNameTemplateRow row, MantisZip.Core.Utils.FileNameTemplatePreset? preset)
    {
        if (preset is null) return;

        switch (row)
        {
            case Models.FileNameTemplateRow.Dialog:
                FileNameTemplatePresetNameDialog = preset.Name;
                if (!string.Equals(FileNameTemplateDialog, preset.Template, StringComparison.Ordinal))
                    FileNameTemplateDialog = preset.Template;
                break;
            case Models.FileNameTemplateRow.Quick:
                FileNameTemplatePresetNameQuick = preset.Name;
                if (!string.Equals(FileNameTemplateQuick, preset.Template, StringComparison.Ordinal))
                    FileNameTemplateQuick = preset.Template;
                break;
            case Models.FileNameTemplateRow.Separate:
                FileNameTemplatePresetNameSeparate = preset.Name;
                if (!string.Equals(FileNameTemplateSeparate, preset.Template, StringComparison.Ordinal))
                    FileNameTemplateSeparate = preset.Template;
                break;
        }
    }

    /// <summary>
    /// 某一行「存为预设」：用该行的预设名框 + 该行模板写回设置（同名覆盖，上限 20 条）。
    /// 预设是全应用共享的库数据（压缩对话框也用同一份），所以立即持久化，不跟着本窗口的「取消」回滚。
    /// </summary>
    public void SaveFileNameTemplatePreset(Models.FileNameTemplateRow row)
    {
        var name = TemplateNameOf(row);
        var template = TemplateTextOf(row);
        if (string.IsNullOrWhiteSpace(template))
        {
            SetPresetMessage(row, LocalizationManager.T("Compress_FileNameTemplate_EmptyResult"), isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(name)) name = template.Trim();

        var overwriting = _settings.FileNameTemplatePresets.Any(
            p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        if (!_settings.AddFileNameTemplatePreset(new MantisZip.Core.Utils.FileNameTemplatePreset(name, template)))
        {
            SetPresetMessage(row,
                LocalizationManager.T("Compress_FileNameTemplate_PresetLimit", AppSettings.MaxFileNameTemplatePresets),
                isError: true);
            return;
        }

        _settings.Save();
        ReloadFileNameTemplatePresets();
        SetPresetName(row, name);
        SetPresetMessage(row,
            LocalizationManager.T(
                overwriting ? "Compress_FileNameTemplate_PresetUpdated" : "Compress_FileNameTemplate_PresetSaved",
                name),
            isError: false);
    }

    /// <summary>某一行「删除」：删掉该行预设名框里那条预设并立即持久化。</summary>
    public void DeleteFileNameTemplatePreset(Models.FileNameTemplateRow row)
    {
        var name = TemplateNameOf(row).Trim();
        if (string.IsNullOrEmpty(name)) return;
        if (!_settings.RemoveFileNameTemplatePreset(name)) return;

        _settings.Save();
        ReloadFileNameTemplatePresets();
        SetPresetMessage(row, null, isError: false);
    }

    private string TemplateNameOf(Models.FileNameTemplateRow row) => row switch
    {
        Models.FileNameTemplateRow.Dialog => FileNameTemplatePresetNameDialog ?? "",
        Models.FileNameTemplateRow.Quick => FileNameTemplatePresetNameQuick ?? "",
        _ => FileNameTemplatePresetNameSeparate ?? "",
    };

    private string? TemplateTextOf(Models.FileNameTemplateRow row) => row switch
    {
        Models.FileNameTemplateRow.Dialog => FileNameTemplateDialog,
        Models.FileNameTemplateRow.Quick => FileNameTemplateQuick,
        _ => FileNameTemplateSeparate,
    };

    private void SetPresetName(Models.FileNameTemplateRow row, string? name)
    {
        switch (row)
        {
            case Models.FileNameTemplateRow.Dialog: FileNameTemplatePresetNameDialog = name; break;
            case Models.FileNameTemplateRow.Quick: FileNameTemplatePresetNameQuick = name; break;
            default: FileNameTemplatePresetNameSeparate = name; break;
        }
    }

    private void SetPresetMessage(Models.FileNameTemplateRow row, string? message, bool isError)
    {
        switch (row)
        {
            case Models.FileNameTemplateRow.Dialog:
                FileNameTemplatePresetMessageDialog = message;
                IsFileNameTemplatePresetMessageErrorDialog = isError;
                break;
            case Models.FileNameTemplateRow.Quick:
                FileNameTemplatePresetMessageQuick = message;
                IsFileNameTemplatePresetMessageErrorQuick = isError;
                break;
            default:
                FileNameTemplatePresetMessageSeparate = message;
                IsFileNameTemplatePresetMessageErrorSeparate = isError;
                break;
        }
    }

    /// <summary>根名预设操作提示的气泡自动收起后清空（成功消息 1.6s 后由控件回调）。</summary>
    public void DismissRootNamePresetMessage() => RootNamePresetMessage = null;

    /// <summary>根名预设列表来自设置（与压缩对话框共用同一份）。</summary>
    private void ReloadRootNamePresets()
    {
        RootNamePresetOptions.Clear();
        foreach (var preset in _settings.RootNamePresets)
            RootNamePresetOptions.Add(preset);
    }

    /// <summary>设置页选中了一条根名预设 → 把它的模板填进「默认根目录名」，名字留在预设名框里。</summary>
    public void ApplyRootNamePreset(MantisZip.Core.Utils.FileNameTemplatePreset? preset)
    {
        if (preset is null) return;

        RootNamePresetName = preset.Name;
        if (!string.Equals(CompressRootName, preset.Template, StringComparison.Ordinal))
            CompressRootName = preset.Template;
    }

    /// <summary>
    /// 设置页「存为预设」：用预设名框 + 当前「默认根目录名」写回设置（同名覆盖，上限 20 条）。
    /// 预设是全应用共享的库数据（压缩对话框也用同一份），所以立即持久化，不跟窗口「取消」回滚。
    /// </summary>
    public void SaveRootNamePreset()
    {
        var template = CompressRootName?.Trim() ?? "";
        if (template.Length == 0)
        {
            RootNamePresetMessage = LocalizationManager.T("Compress_FileNameTemplate_EmptyResult");
            IsRootNamePresetMessageError = true;
            return;
        }

        var name = string.IsNullOrWhiteSpace(RootNamePresetName) ? template : RootNamePresetName!.Trim();
        var overwriting = _settings.RootNamePresets.Any(
            p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        if (!_settings.AddRootNamePreset(new MantisZip.Core.Utils.FileNameTemplatePreset(name, template)))
        {
            RootNamePresetMessage = LocalizationManager.T(
                "Compress_FileNameTemplate_PresetLimit", AppSettings.MaxRootNamePresets);
            IsRootNamePresetMessageError = true;
            return;
        }

        _settings.Save();
        ReloadRootNamePresets();
        RootNamePresetName = name;
        RootNamePresetMessage = LocalizationManager.T(
            overwriting ? "Compress_FileNameTemplate_PresetUpdated" : "Compress_FileNameTemplate_PresetSaved",
            name);
        IsRootNamePresetMessageError = false;
    }

    /// <summary>设置页「删除」：删掉预设名框里那条根名预设并立即持久化。</summary>
    public void DeleteRootNamePreset()
    {
        var name = RootNamePresetName?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        if (!_settings.RemoveRootNamePreset(name)) return;

        _settings.Save();
        ReloadRootNamePresets();
        RootNamePresetMessage = null;
        IsRootNamePresetMessageError = false;
    }

    public string CompressConflictActionText => LocalizationManager.T("Settings_Compress_ConflictAction");
    public string ZipDefaultOptionsText => LocalizationManager.T("Settings_Zip_DefaultOptions");
    public string ZipEncodingText => LocalizationManager.T("Settings_Zip_Encoding");

    /// <summary>「默认读取代码页」标签（打开压缩包时条目名的解码方式）。</summary>
    public string ReadNameEncodingText => LocalizationManager.T("Settings_Zip_ReadEncoding");

    /// <summary>「默认读取代码页」下拉项（复用主工具栏的同一份编码键表）。</summary>
    /// <remarks>
    /// 必须是**稳定的集合实例**：ComboBox 的 SelectedItem 是用 Equals 在 ItemsSource 里找项的，
    /// 而 <see cref="NameEncodingOption"/> 是 class（引用相等）——如果每次读属性都新建一份列表，
    /// 选中项永远找不到对应实例，下拉框就显示空白（2026-11-03 用户实测反馈）。
    /// 选项内容在 <see cref="PopulateComboOptions"/> 里填充，选中项在 <see cref="SetSelectedOptions"/> 里重选。
    /// </remarks>
    public System.Collections.ObjectModel.ObservableCollection<NameEncodingOption> ReadNameEncodingOptions { get; } = new();

    [ObservableProperty] private NameEncodingOption? _selectedReadNameEncodingOption;
    public string ZipCompressionMethodText => LocalizationManager.T("Settings_Zip_CompressionMethod");
    public string ZipEncryptionMethodText => LocalizationManager.T("Settings_Zip_EncryptionMethod");
    public string SevenZipDefaultOptionsText => LocalizationManager.T("Settings_SevenZip_DefaultOptions");
    public string SevenZipCompressionMethodText => LocalizationManager.T("Settings_SevenZip_CompressionMethod");
    public string SevenZipSolidText => LocalizationManager.T("Settings_SevenZip_Solid");
    public string SevenZipMultithreadedText => LocalizationManager.T("Settings_SevenZip_MultiThread");
    public string SevenZipEncryptHeadersText => LocalizationManager.T("Settings_SevenZip_EncryptHeaders");
    public string SevenZipSolidBlockSizeText => LocalizationManager.T("Settings_SevenZip_SolidBlockSize");
    public string SevenZipDictionarySizeText => LocalizationManager.T("Settings_SevenZip_DictionarySize");
    public string SevenZipNumFastBytesText => LocalizationManager.T("Settings_SevenZip_NumFastBytes");
    public string SevenZipMatchFinderText => LocalizationManager.T("Settings_SevenZip_MatchFinder");

    // Adaptive Compression strings (三个独立开关)
    public string AdaptiveCompressionSectionText => LocalizationManager.T("Settings_AdaptiveCompression");
    public string AdaptiveCompressionText => LocalizationManager.T("Settings_AdaptiveCompression");
    public string AdaptiveCompressionDescText => LocalizationManager.T("Settings_AdaptiveCompression_Desc");
    public string AdaptiveSmartDetectText => LocalizationManager.T("Settings_AdaptiveSmartDetect");
    public string AdaptiveSmartDetectDescText => LocalizationManager.T("Settings_AdaptiveSmartDetect_Desc");
    public string MultiThreadedCompressionText => LocalizationManager.T("Settings_MultiThreadedCompression");
    public string MultiThreadedCompressionDescText => LocalizationManager.T("Settings_MultiThreadedCompression_Desc");
    /// <summary>多线程压缩常驻科普提示（收益与 CPU 相关，双机实测；常驻显示不绑显隐）。</summary>
    public string MultiThreadedBenefitHint => LocalizationManager.T("Compress_MT_BenefitHint");
    public string FormatCatalogSectionText => LocalizationManager.T("Settings_FormatCatalog");
    public string BuiltInFormatsText => LocalizationManager.T("Settings_FormatCatalog_BuiltIn");
    public string CustomFormatsText => LocalizationManager.T("Settings_FormatCatalog_Custom");
    public string AddCustomFormatText => LocalizationManager.T("Settings_FormatCatalog_AddCustom");
    public string AdaptiveOverridesSectionText => LocalizationManager.T("Settings_AdaptiveOverrides");
    public string AdaptiveOverridesDescText => LocalizationManager.T("Settings_AdaptiveOverrides_Desc");
    /// <summary>多线程压缩下规则「指定压缩级别」不生效的提示（Phase 2 合并）。</summary>
    public string AdaptiveOverridesMtWarningText => LocalizationManager.T("Settings_AdaptiveOverrides_MtWarning");
    /// <summary>多线程压缩开启时，规则卡片显示提示。</summary>
    public bool IsAdaptiveOverridesMtWarningVisible => MultiThreadedCompression;
    public string AddRuleText => LocalizationManager.T("Settings_AdaptiveOverrides_AddRule");
    public string ResetDefaultsText => LocalizationManager.T("Settings_AdaptiveOverrides_ResetDefaults");

    // Extract strings
    public string ExtractDefaultDestText => LocalizationManager.T("Settings_Extract_DefaultDest");
    public string ExtractConflictActionText => LocalizationManager.T("Settings_Extract_ConflictAction");
    public string ExtractOpenFolderAfterText => LocalizationManager.T("Settings_Extract_OpenFolderAfter");
    public string ExtractEnableDragText => LocalizationManager.T("Settings_Extract_EnableDragExtract");
    public string ExtractDragOverlayStyleText => LocalizationManager.T("Settings_Extract_DragOverlayStyle");
    public string DragOverlayStylePlatesText => LocalizationManager.T("Settings_Extract_DragOverlayStyle_Plates");
    public string DragOverlayStyleDarkText => LocalizationManager.T("Settings_Extract_DragOverlayStyle_Dark");
    public string ExtractPreserveFullPathText => LocalizationManager.T("Settings_Extract_PreserveFullPath");
    public string CompressRootModeText => LocalizationManager.T("Settings_Compress_RootMode");
    public string CompressRootNameText => LocalizationManager.T("Settings_Compress_RootName");
    public string CompressRootNameHintText => LocalizationManager.T("Settings_Compress_RootName_Hint");
    public string ExtractRootModeText => LocalizationManager.T("Settings_Extract_RootMode");
    public string SmartExtractRootModeText => LocalizationManager.T("Settings_SmartExtract");
    public string SmartExtractRootModeDescText => LocalizationManager.T("Settings_SmartExtract_Desc");
    public string ExtractDeleteAfterExtractText => LocalizationManager.T("Settings_Extract_DeleteArchiveAfterExtract");
    public string ExtractDoubleClickActionText => LocalizationManager.T("Settings_Extract_DoubleClickAction");
    public string ExtractDoubleClickThresholdText => LocalizationManager.T("Settings_Extract_DoubleClickThreshold");

    // Parallel Extract strings
    public string ExtractTabGeneralHeader => LocalizationManager.T("Settings_ExtractTab_General");
    public string ExtractTabDragHeader => LocalizationManager.T("Settings_ExtractTab_Drag");
    public string ExtractTabParallelHeader => LocalizationManager.T("Settings_ExtractTab_Parallel");
    public string ExtractParallelExtractTitle => LocalizationManager.T("Settings_ParallelExtractTitle");
    public string EnableParallelExtractText => LocalizationManager.T("Settings_EnableParallelExtract");
    public string SmartParallelDegreeText => SmartParallelDegree
        ? LocalizationManager.T("Settings_SmartParallelDegree")
        : LocalizationManager.T("Settings_SmartParallelDegreeOff");
    public string SmartSsdLabelText => LocalizationManager.T("Settings_SmartSsdLabel");
    public string SmartHddLabelText => LocalizationManager.T("Settings_SmartHddLabel");
    public string ManualParallelDegreeLabelText => LocalizationManager.T("Settings_ManualDegreeLabel");
    public string ManualParallelDegreeHintText => LocalizationManager.T("Settings_ManualDegreeHint");
    public string LargeArchivePreTestText => LocalizationManager.T("Settings_LargeArchivePreTest");
    public string ParallelHelpButtonText => LocalizationManager.T("Settings_ParallelHelpButton");
    /// <summary>压缩加速帮助按钮 ToolTip（复用帮助窗标题 key；消除原先的硬编码中文，遵守规则 13）。</summary>
    public string AdaptiveHelpButtonText => LocalizationManager.T("AdaptiveHelp_Title");

    // DoubleClickAction option display texts
    public string DoubleClickActionOpenText => LocalizationManager.T("Settings_DoubleClick_Open");
    public string DoubleClickActionExtractHereText => LocalizationManager.T("Settings_DoubleClick_ExtractHere");
    public string DoubleClickActionSmartExtractText => LocalizationManager.T("Settings_DoubleClick_SmartExtract");
    public string DoubleClickActionExtractToText => LocalizationManager.T("Settings_DoubleClick_ExtractTo");

    // Extract option display texts
    public string ExtractDestAskText => LocalizationManager.T("Settings_Extract_Dest_Ask");
    public string ExtractDestSameDirText => LocalizationManager.T("Settings_Extract_Dest_SameDir");
    public string ExtractDestDesktopText => LocalizationManager.T("Settings_Extract_Dest_Desktop");

    public string ConflictAskText => LocalizationManager.T("Settings_Extract_Conflict_Ask");
    public string ConflictOverwriteText => LocalizationManager.T("Settings_Extract_Conflict_Overwrite");
    public string ConflictOverwriteOlderText => LocalizationManager.T("Settings_Extract_Conflict_OverwriteOlder");
    public string ConflictOverwriteSmallerText => LocalizationManager.T("Settings_Extract_Conflict_OverwriteSmaller");
    public string ConflictRenameText => LocalizationManager.T("Settings_Extract_Conflict_Rename");
    public string ConflictSkipText => LocalizationManager.T("Settings_Extract_Conflict_Skip");

    // ContextMenu strings
    public string ContextMenuGroupHeader => LocalizationManager.T("Settings_ContextMenu_GroupHeader");
    public string ContextMenuGroupBrowse => LocalizationManager.T("Settings_ContextMenu_GroupBrowse");
    public string ContextMenuGroupCompress => LocalizationManager.T("Settings_ContextMenu_GroupCompress");
    public string ContextMenuGroupExtract => LocalizationManager.T("Settings_ContextMenu_GroupExtract");
    public string ContextMenuGroupDisplay => LocalizationManager.T("Settings_ContextMenu_GroupDisplay");
    public string ContextMenuEnableOpen => LocalizationManager.T("Settings_ContextMenu_EnableOpen");
    public string ContextMenuEnableCompress => LocalizationManager.T("Settings_ContextMenu_EnableCompress");
    public string ContextMenuEnableCompressSeparate => LocalizationManager.T("Settings_ContextMenu_EnableCompressSeparate");
    public string ContextMenuEnableCompressCombined => LocalizationManager.T("Settings_ContextMenu_EnableCompressCombined");
    public string ContextMenuEnableExtractHere => LocalizationManager.T("Settings_ContextMenu_EnableExtractHere");
    public string ContextMenuEnableSmartExtract => LocalizationManager.T("Settings_ContextMenu_EnableSmartExtract");
    public string ContextMenuEnableExtractToNamed => LocalizationManager.T("Settings_ContextMenu_EnableExtractToNamed");
    public string ContextMenuEnableExtractTo => LocalizationManager.T("Settings_ContextMenu_EnableExtractTo");
    public string ContextMenuShowMenuIcons => LocalizationManager.T("Settings_ContextMenu_ShowMenuIcons");
    public string ContextMenuEnableDynamicMenu => LocalizationManager.T("Settings_ContextMenu_EnableDynamicMenu");
    public string ContextMenuEnableDynamicMenuHint => LocalizationManager.T("Settings_ContextMenu_EnableDynamicMenu_Hint");
    public string ContextMenuInstall => LocalizationManager.T("Settings_ContextMenu_Install");
    public string ContextMenuUninstall => LocalizationManager.T("Settings_ContextMenu_Uninstall");
    public string ContextMenuStatusGroup => LocalizationManager.T("Settings_ContextMenu_StatusGroup");
    public string ContextMenuBtnApply => LocalizationManager.T("Settings_ContextMenu_BtnApply");

    // Advanced strings
    public string AdvancedSevenZipPathText => LocalizationManager.T("Settings_Advanced_SevenZipPath");
    public string SevenZipPathPlaceholder => LocalizationManager.T("Settings_Advanced_SevenZipPathPlaceholder");
    public string AdvancedBrowseText => LocalizationManager.T("Settings_Advanced_Browse");
    public string AdvancedPreserveRootText => LocalizationManager.T("Settings_Advanced_PreserveRoot");
    public string AdvancedTempGroupText => LocalizationManager.T("Settings_Advanced_TempGroup");
    public string AdvancedCleanPreviewTempText => LocalizationManager.T("Settings_Advanced_CleanPreviewTemp");
    public string AdvancedCleanAllTempText => LocalizationManager.T("Settings_Advanced_CleanAllTemp");
    public string AdvancedCleanOnStartupText => LocalizationManager.T("Settings_Advanced_CleanOnStartup");
    public string AdvancedAllowElevationText => LocalizationManager.T("Settings_Advanced_AllowElevation");

    public string DefaultPathGroupHeader => LocalizationManager.T("Settings_DefaultPath_GroupHeader");
    public string DefaultPathDesktopRow => LocalizationManager.T("Settings_DefaultPath_DesktopRow");
    public string DefaultPathHint => LocalizationManager.T("Settings_DefaultPath_Hint");

    // 文件选择器面板标签（左栏「路径切换面板」的默认标签策略）
    public string PickerTabGroupHeader => LocalizationManager.T("Settings_PickerTab_GroupHeader");
    public string PickerTabRememberText => LocalizationManager.T("Settings_PickerTab_Remember");
    public string PickerTabFixedText => LocalizationManager.T("Settings_PickerTab_Fixed");
    public string PickerTabHint => LocalizationManager.T("Settings_PickerTab_Hint");

    public string DebugText => LocalizationManager.T("Settings_EnableDebugLog");
    public string LogPrivacyModeText => LocalizationManager.T("Settings_Debug_LogPrivacyMode");
    public string LogPrivacyModeOffText => LocalizationManager.T("Settings_Debug_LogPrivacyMode_Off");
    public string LogPrivacyModeFilenameText => LocalizationManager.T("Settings_Debug_LogPrivacyMode_Filename");
    public string LogPrivacyModeExtensionText => LocalizationManager.T("Settings_Debug_LogPrivacyMode_Extension");
    public string LogPrivacyModeFullText => LocalizationManager.T("Settings_Debug_LogPrivacyMode_Full");
    public string LogPrivacyHelpText => LocalizationManager.T("Settings_Debug_LogPrivacyHelp");
    public string LogPathText => LocalizationManager.T("Settings_Debug_LogPath");
    public string LogFilePath => Path.Combine(
        AppSettings.DataDir, "debug.log");
    public string OpenLogFolderText => LocalizationManager.T("Settings_Advanced_OpenLog");

    // ── 自动更新（独立「更新」页签）──
    public string UpdateSettingsSectionTitle => LocalizationManager.T("Update_Settings_SectionTitle");
    public string UpdateFrequencyLabelText => LocalizationManager.T("Update_Settings_Frequency");

    /// <summary>下拉框选项文案（顺序必须与 <see cref="UpdateCheckFrequencyNames.Ordered"/> 一致）。</summary>
    public IReadOnlyList<string> UpdateFrequencyOptions => new[]
    {
        LocalizationManager.T("Update_Freq_Never"),
        LocalizationManager.T("Update_Freq_Startup"),
        LocalizationManager.T("Update_Freq_Daily"),
        LocalizationManager.T("Update_Freq_Weekly"),
    };

    /// <summary>「更新」页签标题（与「关于 → 更新」页签同名，用户一眼能对上）。</summary>
    public string TabUpdateHeader => LocalizationManager.T("Update_TabName");

    // ── New tab headers ──
    public string TabLanguageHeader => LocalizationManager.T("Settings_Tab_Language");
    public string TabPathHeader => LocalizationManager.T("Settings_Tab_Path");
    public string TabAppearanceHeader => LocalizationManager.T("Settings_Tab_Appearance");
    /// <summary>「外观」页内的「外观」子页签（主题/紧凑度/最近文件/应用字体）。</summary>
    public string TabAppearanceGeneralHeader => LocalizationManager.T("Settings_Tab_Appearance_General");
    /// <summary>「外观」页内的「进度窗口」子页签（自动关闭延时/默认钉住）。</summary>
    public string TabAppearanceProgressHeader => LocalizationManager.T("Settings_Tab_Appearance_Progress");
    public string TabPasswordHeader => LocalizationManager.T("Settings_Tab_Password");
    public string TabFileAssocHeader => LocalizationManager.T("Settings_Tab_FileAssoc");

    // ── Language strings ──
    public string LanguageText => LocalizationManager.T("Settings_Language");

    /// <summary>
    /// 语言页下方的「翻译贡献者」一行：显示**下拉当前所选**语言的译者（而不是已生效语言），
    /// 这样切换下拉即可先看到「要换成谁翻的版本」，点「确定」才真正生效。
    /// </summary>
    public string LanguageTranslatorText
    {
        get
        {
            var code = LanguageInfoCode(SelectedSelectedLanguageOption?.Value ?? SelectedLanguage);
            var translator = LocalizationManager.AvailableLanguages
                .FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))?
                .TranslatorText ?? string.Empty;
            return LocalizationManager.T("Settings_Language_Translator", translator);
        }
    }

    /// <summary>
    /// AppSettings 的语言代码（<c>zh</c> / <c>zh-TW</c> / <c>en</c>）→
    /// <see cref="LocalizationManager.LanguageInfo.Code"/>（<c>zh-CN</c> / <c>zh-TW</c> / <c>en</c>）。
    /// </summary>
    private static string LanguageInfoCode(string? settingsCode) => settingsCode switch
    {
        "zh-TW" => "zh-TW",
        "en" => "en",
        _ => "zh-CN",
    };

    partial void OnSelectedSelectedLanguageOptionChanged(Option? value)
        => OnPropertyChanged(nameof(LanguageTranslatorText));

    // ── Appearance strings ──
    public string AppearanceThemeText => LocalizationManager.T("Settings_Appearance_Theme");
    public string AppearanceThemeSystemText => LocalizationManager.T("Settings_Appearance_Theme_System");
    public string AppearanceThemeLightText => LocalizationManager.T("Settings_Appearance_Theme_Light");
    public string AppearanceThemeDarkText => LocalizationManager.T("Settings_Appearance_Theme_Dark");
    public string AppearanceMaxRecentFilesText => LocalizationManager.T("Settings_Appearance_MaxRecentFiles");
    public string AppearanceAutoCloseDelayText => LocalizationManager.T("Settings_ProgressAutoCloseDelay");
    /// <summary>延时的补充说明：钉住/失败时不走倒计时。</summary>
    public string AppearanceAutoCloseDelayHelpText => LocalizationManager.T("Settings_Progress_AutoCloseDelay_Help");
    /// <summary>「默认钉住进度窗口」勾选框标签。</summary>
    public string ProgressPinByDefaultText => LocalizationManager.T("Settings_Progress_PinByDefault");
    /// <summary>「默认钉住进度窗口」勾选框说明。</summary>
    public string ProgressPinByDefaultHelpText => LocalizationManager.T("Settings_Progress_PinByDefault_Help");
    public string AppearanceAppFontFamilyText => LocalizationManager.T("Settings_Appearance_AppFontFamily");
    public string AppearanceCompactnessText => LocalizationManager.T("Settings_Appearance_Compactness");
    public string AppearanceCompactnessCompactText => LocalizationManager.T("Settings_Appearance_Compactness_Compact");
    public string AppearanceCompactnessNormalText => LocalizationManager.T("Settings_Appearance_Compactness_Normal");
    public string AppearanceCompactnessLooseText => LocalizationManager.T("Settings_Appearance_Compactness_Loose");

    // ── 外观 → 缩略图 strings ──
    /// <summary>子页签标题。</summary>
    public string TabAppearanceThumbnailHeader => LocalizationManager.T("Settings_Tab_AppearanceThumbnail");
    /// <summary>「显示 1px 外边框」勾选框。</summary>
    public string ThumbnailShowBorderText => LocalizationManager.T("Settings_Thumbnail_ShowBorder");
    public string ThumbnailShowBorderHelpText => LocalizationManager.T("Settings_Thumbnail_ShowBorder_Help");
    /// <summary>「透明背景图垫底色」勾选框（勾上 = 不保留透明）。</summary>
    public string ThumbnailBackdropText => LocalizationManager.T("Settings_Thumbnail_Backdrop");
    public string ThumbnailBackdropHelpText => LocalizationManager.T("Settings_Thumbnail_Backdrop_Help");
    /// <summary>垫底色标签（取色器旁）。</summary>
    public string ThumbnailBackdropColorText => LocalizationManager.T("Settings_Thumbnail_BackdropColor");
    /// <summary>取色按钮上显示的当前色值（#RRGGBB，方便用户直接看数值）。</summary>
    public string ThumbnailBackdropColorHex =>
        $"#{ThumbnailBackdropColor.R:X2}{ThumbnailBackdropColor.G:X2}{ThumbnailBackdropColor.B:X2}";
    /// <summary>缩略图尺寸标签。</summary>
    public string ThumbnailSizeText => LocalizationManager.T("Settings_Thumbnail_Size");
    public string ThumbnailSizeSmallText => LocalizationManager.T("Settings_Thumbnail_Size_Small");
    public string ThumbnailSizeMediumText => LocalizationManager.T("Settings_Thumbnail_Size_Medium");
    public string ThumbnailSizeLargeText => LocalizationManager.T("Settings_Thumbnail_Size_Large");
    public string ThumbnailSizeHelpText => LocalizationManager.T("Settings_Thumbnail_Size_Help");

    // ── Password strings ──
    public string PwdShowNotificationText => LocalizationManager.T("Settings_Pwd_ShowNotification");
    public string PwdRevealDefaultText => LocalizationManager.T("Settings_Pwd_RevealDefault");
    public string PwdRevealDefaultHintText => LocalizationManager.T("Settings_Pwd_RevealDefault_Hint");

    // ── File Assoc strings ──
    public string FileAssocDescText => LocalizationManager.T("Settings_Assoc_Desc");
    public string FileAssocSelectAllText => LocalizationManager.T("Settings_Assoc_SelectAll");
    public string FileAssocDeselectAllText => LocalizationManager.T("Settings_Assoc_DeselectAll");
    public string FileAssocAddText => LocalizationManager.T("Settings_Assoc_Add");
    public string FileAssocInstallText => LocalizationManager.T("Settings_Assoc_Install");
        public string FileAssocUninstallText => LocalizationManager.T("Settings_Assoc_Uninstall");
    /// <summary>两列勾选的说明（左列 = 文件关联，右列 = 打开对话框筛选），单独占一行。</summary>
    public string FileAssocColumnsHintText => LocalizationManager.T("Settings_Assoc_ColumnsHint");
    public string FileAssocColumnAssocText => LocalizationManager.T("Settings_Assoc_ColumnAssoc");
    public string FileAssocColumnFilterText => LocalizationManager.T("Settings_Assoc_ColumnFilter");
    public string FileAssocColumnFormatText => LocalizationManager.T("Settings_Assoc_ColumnFormat");
    public string FileAssocColumnHandlerText => LocalizationManager.T("Settings_Assoc_ColumnHandler");
    public string FileAssocAssocTooltipText => LocalizationManager.T("Settings_Assoc_AssocCheckTooltip");
    public string FileAssocOpenDialogTooltipText => LocalizationManager.T("Settings_Assoc_OpenDialogCheckTooltip");
    public string FileAssocOpenDialogSelectAllText => LocalizationManager.T("Settings_Assoc_OpenDialogSelectAll");
    public string FileAssocOpenDialogDeselectAllText => LocalizationManager.T("Settings_Assoc_OpenDialogDeselectAll");

    public string SaveText => LocalizationManager.T("Settings_Save");
    public string CancelText => LocalizationManager.T("Settings_Cancel");

    public SettingsWindowViewModel()
    {
        _settings = AppSettings.Load();

        // Compress
        _defaultFormat = _settings.DefaultFormat;
        _defaultLevel = _settings.DefaultLevel;

        // Preview
        _enableImagePreview = _settings.EnableImagePreview;
        _enableTextPreview = _settings.EnableTextPreview;
        _maxTextPreviewBytes = _settings.MaxTextPreviewBytes;
        _textPreviewFontSize = _settings.TextPreviewFontSize;
        _textPreviewFontFamily = _settings.TextPreviewFontFamily;
        _fontPreviewFontSize = _settings.FontPreviewFontSize;
        _fontPreviewSampleText = _settings.FontPreviewSampleText;
        _maxTablePreviewRows = _settings.MaxTablePreviewRows;
        _maxTablePreviewCols = _settings.MaxTablePreviewCols;
        _maxPreviewFileSize = _settings.MaxPreviewFileSize;
        _previewPosition = _settings.PreviewPosition;
        _infoPanelOrientation = _settings.InfoPanelOrientation;
        _showPreviewPanel = _settings.ShowPreviewPanel;
        _showPreviewInfoPanel = _settings.ShowPreviewInfoPanel;
        _enableFormatDetection = _settings.EnableFormatDetection;
        _previewHeadSize = _settings.PreviewHeadSize;

        // HTML preview security
        _allowJavaScript = _settings.AllowJavaScript;
        _allowExternalResources = _settings.AllowExternalResources;
        _allowNavigation = _settings.AllowNavigation;

        // Debug
        _enableDebugLogging = _settings.EnableDebugLogging;
        _logPrivacyMode = _settings.LogPrivacyMode;

        // 自动更新
        _updateFrequencyIndex = UpdateCheckFrequencyNames.ToIndex(
            UpdateCheckFrequencyNames.Parse(_settings.UpdateCheckFrequency));

        // Compress (additional)
        _openFolderAfterCompress = _settings.OpenFolderAfterCompress;
        _compressFileConflictAction = _settings.CompressFileConflictAction;

        // 压缩文件名模板三档默认值 + 预设快照
        _fileNameTemplateDialog = _settings.FileNameTemplateDialog;
        _fileNameTemplateQuick = _settings.FileNameTemplateQuick;
        _fileNameTemplateSeparate = _settings.FileNameTemplateSeparate;
        ReloadFileNameTemplatePresets();

        // 包内根目录四态默认值（越界值在 SetSelectedOptions 里回退到第一项）
        CompressRootMode = _settings.CompressRootMode.ToString();
        CompressRootName = _settings.CompressRootName;
        ReloadRootNamePresets();
        ExtractRootMode = _settings.ExtractRootMode.ToString();
        SmartExtractRootMode = ArchiveRootPolicy.NormalizeSmartExtractMode(_settings.SmartExtractRootMode).ToString();

        // Compression advanced
        _sevenZipCompressionMethod = _settings.SevenZipCompressionMethod;
        _sevenZipSolid = _settings.SevenZipSolid;
        _sevenZipMultithreaded = _settings.SevenZipMultithreaded;
        _sevenZipSolidBlockSize = _settings.SevenZipSolidBlockSize;
        _sevenZipDictionarySize = _settings.SevenZipDictionarySize;
        _sevenZipNumFastBytes = _settings.SevenZipNumFastBytes;
        _sevenZipMatchFinder = _settings.SevenZipMatchFinder;
        _zipCompressionMethod = _settings.ZipCompressionMethod;
        _zipEncryptionMethod = _settings.ZipEncryptionMethod;
        _zipEncoding = _settings.ZipEncoding;
        _sevenZipEncryptHeaders = _settings.SevenZipEncryptHeaders;

        // Extract
        _extractDestination = _settings.ExtractDestination;
        _fileConflictAction = _settings.FileConflictAction;
        _openFolderAfterExtract = _settings.OpenFolderAfterExtract;
        _enableDragExtract = _settings.EnableDragExtract;
        _dragOverlayStyle = _settings.DragOverlayStyle;
        _extractPreserveFullPath = _settings.ExtractPreserveFullPath;
        _deleteArchiveAfterExtract = _settings.DeleteArchiveAfterExtract;
        _doubleClickAction = _settings.DoubleClickAction;
        _doubleClickOpenThreshold = _settings.DoubleClickOpenThreshold;

        // Parallel Extract
        _enableParallelExtract = _settings.EnableParallelExtract;
        _smartParallelDegree = _settings.SmartParallelDegree;
        _smartSsdDegree = _settings.SmartSsdDegree;
        _smartHddDegree = _settings.SmartHddDegree;
        _manualParallelDegree = Math.Clamp(_settings.ParallelExtractDegree, 1, 16);
        _largeArchivePreTest = _settings.LargeArchivePreTest;

        // ContextMenu
        _enableOpenMenu = _settings.EnableOpenMenu;
        _enableCompressMenu = _settings.EnableCompressMenu;
        _enableCompressSeparate = _settings.EnableCompressSeparate;
        _enableCompressCombined = _settings.EnableCompressCombined;
        _enableExtractHereMenu = _settings.EnableExtractHereMenu;
        _enableSmartExtractMenu = _settings.EnableSmartExtractMenu;
        _enableExtractToNamedMenu = _settings.EnableExtractToNamedMenu;
        _enableExtractToMenu = _settings.EnableExtractToMenu;
        _showMenuIcons = _settings.ShowMenuIcons;
        _enableDynamicMenu = _settings.EnableDynamicMenu;
        _shellStatusText = LocalizationManager.T("Settings_ContextMenu_StatusChecking");
        RefreshShellStatus();

        // Advanced
        _sevenZipPath = _settings.SevenZipPath;
        _preserveDirectoryRoot = _settings.PreserveDirectoryRoot;
        _cleanTempOnStartup = _settings.CleanTempOnStartup;
        _allowElevation = _settings.AllowElevation;

        // Default path priority
        _customPath = _settings.CustomDefaultPath ?? "";
        ReloadPathPriorityItems();

        // 文件选择器面板标签策略
        _pickerRememberTab = _settings.PickerRememberTab;

    // Language
    _selectedLanguage = _settings.Language;

    // Metadata panel
    MetadataPanelSettings = new MetadataPanelSettingsViewModel();
    MetadataPanelSettings.Load();

        // Appearance
        _theme = _settings.Theme;
        _maxRecentFiles = _settings.MaxRecentFiles;
        _appFontFamily = _settings.AppFontFamily;
        _compactnessMode = _settings.CompactnessMode;
        _autoCloseDelaySeconds = _settings.AutoCloseDelaySeconds;
        _progressPinByDefault = _settings.ProgressPinByDefault;

        // 外观 → 缩略图（Color.TryParse 失败时回落白色，与 App.ApplyThumbnailStyle 的兜底一致）
        _thumbnailShowBorder = _settings.ThumbnailShowBorder;
        _thumbnailUseTransparency = _settings.ThumbnailUseTransparency;
        _thumbnailBackdropColor = Color.TryParse(_settings.ThumbnailBackdropColor, out var backdropColor)
            ? backdropColor
            : Colors.White;

        // Password
        _showPasswordMatchNotification = _settings.ShowPasswordMatchNotification;
        _passwordRevealByDefault = _settings.PasswordRevealByDefault;

        // Password Defaults（issue #87）
        _passwordModeDefault = _settings.PasswordModeDefault;
        _autoGenerateRulesByDefault = _settings.AutoGenerateRulesByDefault;
        _updateMatchingRulesByDefault = _settings.UpdateMatchingRulesByDefault;
        _savePermanentlyByDefault = _settings.SavePermanentlyByDefault;

        // File Assoc
        _assocZip = _settings.AssocZip;
        _assoc7z = _settings.Assoc7z;
        _assocRar = _settings.AssocRar;
        _assocTar = _settings.AssocTar;
        _assocTarGz = _settings.AssocTarGz;
        _assocGz = _settings.AssocGz;
        _assocIso = _settings.AssocIso;

        // Adaptive Compression (三个独立开关)
        _adaptiveCompression = _settings.AdaptiveCompression;
        _adaptiveSmartDetect = _settings.AdaptiveSmartDetect;
        _multiThreadedCompression = _settings.MultiThreadedCompression;
        PopulateBuiltInFormats();
        PopulateAdaptiveOverrides();

        PopulateComboOptions();
        SetSelectedOptions();

        // Populate per-extension assoc items
        PopulateAssocItems();
        RefreshAssocStatus();

        LocalizationManager.CultureChanged += OnCultureChanged;
    }

    private void PopulateComboOptions()
    {
        DefaultFormatOptions.Clear();
        foreach (var val in CompressionOptionData.ArchiveFormatValues)
            DefaultFormatOptions.Add(new Option(val, val));

        DefaultLevelOptions.Clear();
        foreach (var opt in CompressionOptionData.LevelOptions)
        {
            var display = LocalizationManager.T("Compress_Level_" + opt.Tag switch
            {
                "0" => "Store",
                "3" => "Fast",
                "5" => "Normal",
                "9" => "Max",
                _ => "Normal",
            });
            DefaultLevelOptions.Add(new Option(display, opt.Tag));
        }

        PreviewPositionOptions.Clear();
        PreviewPositionOptions.Add(new Option(PreviewPositionBottomText, "1"));
        PreviewPositionOptions.Add(new Option(PreviewPositionBelowTreeText, "2"));
        PreviewPositionOptions.Add(new Option(PreviewPositionBelowListText, "3"));
        PreviewPositionOptions.Add(new Option(PreviewPositionRightText, "4"));

        InfoPanelOrientationOptions.Clear();
        InfoPanelOrientationOptions.Add(new Option(PreviewInfoOrientationHorizontalText, "Horizontal"));
        InfoPanelOrientationOptions.Add(new Option(PreviewInfoOrientationVerticalText, "Vertical"));

        ThemeOptions.Clear();
        ThemeOptions.Add(new Option(AppearanceThemeSystemText, "System"));
        ThemeOptions.Add(new Option(AppearanceThemeLightText, "Light"));
        ThemeOptions.Add(new Option(AppearanceThemeDarkText, "Dark"));

        CompactnessModeOptions.Clear();
        CompactnessModeOptions.Add(new Option(AppearanceCompactnessCompactText, "Compact"));
        CompactnessModeOptions.Add(new Option(AppearanceCompactnessNormalText, "Normal"));
        CompactnessModeOptions.Add(new Option(AppearanceCompactnessLooseText, "Loose"));

        // 缩略图卡片边长（Value = 像素，保存时解析成 int）
        ThumbnailSizeOptions.Clear();
        ThumbnailSizeOptions.Add(new Option(ThumbnailSizeSmallText, "96"));
        ThumbnailSizeOptions.Add(new Option(ThumbnailSizeMediumText, "128"));
        ThumbnailSizeOptions.Add(new Option(ThumbnailSizeLargeText, "160"));

        // 左侧路径切换面板的固定标签（值 = PathTab 成员名，与 AppSettings.PickerSourceTab 的持久化字符串一致）
        PickerTabOptions.Clear();
        PickerTabOptions.Add(new Option(LocalizationManager.T("QuickPath_TabFavorites"), nameof(PathTab.Favorites)));
        PickerTabOptions.Add(new Option(LocalizationManager.T("QuickPath_TabHistory"), nameof(PathTab.History)));
        PickerTabOptions.Add(new Option(LocalizationManager.T("QuickPath_TabWindows"), nameof(PathTab.Windows)));
        PickerTabOptions.Add(new Option(LocalizationManager.T("QuickPath_TabTree"), nameof(PathTab.Tree)));

        SelectedLanguageOptions.Clear();
        // 语言名显示其本族原生名（豁免本地化，如「简体中文」/「繁體中文」/「English」），
        // 唯一事实源是 Resources/languages.json 的 name 字段；Value 仍用 AppSettings 的持久化代码
        // （zh / zh-TW / en），保证既有 settings.json 里的 Language 值能对上。
        foreach (var info in LocalizationManager.AvailableLanguages)
        {
            var display = string.IsNullOrWhiteSpace(info.DisplayName) ? info.Code : info.DisplayName;
            var value = LocalizationManager.ToSettingsCode(LocalizationManager.FromSettingsCode(info.Code));
            SelectedLanguageOptions.Add(new Option(display, value));
        }

        LogPrivacyModeOptions.Clear();
        LogPrivacyModeOptions.Add(new Option(LogPrivacyModeOffText, "off"));
        LogPrivacyModeOptions.Add(new Option(LogPrivacyModeFilenameText, "filename"));
        LogPrivacyModeOptions.Add(new Option(LogPrivacyModeExtensionText, "extension"));
        LogPrivacyModeOptions.Add(new Option(LogPrivacyModeFullText, "full"));

        ExtractDestinationOptions.Clear();
        ExtractDestinationOptions.Add(new Option(ExtractDestAskText, "ask"));
        ExtractDestinationOptions.Add(new Option(ExtractDestSameDirText, "same-dir"));
        ExtractDestinationOptions.Add(new Option(ExtractDestDesktopText, "desktop"));

        FileConflictActionOptions.Clear();
        FileConflictActionOptions.Add(new Option(ConflictAskText, "ask"));
        FileConflictActionOptions.Add(new Option(ConflictOverwriteText, "overwrite"));
        FileConflictActionOptions.Add(new Option(ConflictOverwriteOlderText, "overwrite-if-older"));
        FileConflictActionOptions.Add(new Option(ConflictOverwriteSmallerText, "overwrite-if-smaller"));
        FileConflictActionOptions.Add(new Option(ConflictRenameText, "rename"));
        FileConflictActionOptions.Add(new Option(ConflictSkipText, "skip"));

        // 压缩文件冲突默认策略（复用压缩冲突弹窗的三语 key；ask 为新 key）
        CompressFileConflictActionOptions.Clear();
        CompressFileConflictActionOptions.Add(new Option(LocalizationManager.T("Compress_Conflict_Ask"), "ask"));
        CompressFileConflictActionOptions.Add(new Option(LocalizationManager.T("CompressConflict_Overwrite"), "overwrite"));
        CompressFileConflictActionOptions.Add(new Option(LocalizationManager.T("CompressConflict_Add"), "add"));
        CompressFileConflictActionOptions.Add(new Option(LocalizationManager.T("CompressConflict_AutoRename"), "rename"));
        CompressFileConflictActionOptions.Add(new Option(LocalizationManager.T("CompressConflict_Skip"), "skip"));

        // 包内根目录四态：压缩端与解压端共用同一批四态文案（语义两侧对称）
        CompressRootModeOptions.Clear();
        CompressRootModeOptions.Add(new Option(LocalizationManager.T("Compress_RootMode_Original"), nameof(RootDirectoryMode.Original)));
        CompressRootModeOptions.Add(new Option(LocalizationManager.T("Compress_RootMode_SmartStrip"), nameof(RootDirectoryMode.SmartStrip)));
        CompressRootModeOptions.Add(new Option(LocalizationManager.T("Compress_RootMode_SmartWrap"), nameof(RootDirectoryMode.SmartWrap)));
        CompressRootModeOptions.Add(new Option(LocalizationManager.T("Compress_RootMode_AlwaysWrap"), nameof(RootDirectoryMode.AlwaysWrap)));

        ExtractRootModeOptions.Clear();
        ExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_Original"), nameof(RootDirectoryMode.Original)));
        ExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_SmartStrip"), nameof(RootDirectoryMode.SmartStrip)));
        ExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_SmartWrap"), nameof(RootDirectoryMode.SmartWrap)));
        ExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_AlwaysWrap"), nameof(RootDirectoryMode.AlwaysWrap)));

        // 智能解压两档：只有「智能加根 / 智能去根」，文案复用解压端四态里的两条
        SmartExtractRootModeOptions.Clear();
        SmartExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_SmartWrap"), nameof(RootDirectoryMode.SmartWrap)));
        SmartExtractRootModeOptions.Add(new Option(LocalizationManager.T("Extract_RootMode_SmartStrip"), nameof(RootDirectoryMode.SmartStrip)));

        DoubleClickActionOptions.Clear();
        DoubleClickActionOptions.Add(new Option(DoubleClickActionOpenText, "open"));
        DoubleClickActionOptions.Add(new Option(DoubleClickActionExtractHereText, "extract-here"));
        DoubleClickActionOptions.Add(new Option(DoubleClickActionSmartExtractText, "smart-extract"));
        DoubleClickActionOptions.Add(new Option(DoubleClickActionExtractToText, "extract-dialog"));

        DragOverlayStyleOptions.Clear();
        DragOverlayStyleOptions.Add(new Option(DragOverlayStylePlatesText, "plates"));
        DragOverlayStyleOptions.Add(new Option(DragOverlayStyleDarkText, "dark"));

        // 字体列表（文本预览 + 全局界面共用同一份系统字体枚举）
        PopulateFontOptions();

        // Compression advanced combos — populated from CompressionOptionData (single source of truth)
        SevenZipCompressionMethodOptions.Clear();
        foreach (var opt in CompressionOptionData.SevenZipMethods)
            SevenZipCompressionMethodOptions.Add(new Option(opt.Display, opt.Tag));

        SevenZipSolidBlockSizeOptions.Clear();
        foreach (var opt in CompressionOptionData.SevenZipSolidBlockSizes)
        {
            var display = opt.Tag == "" ? LocalizationManager.T("FormatOptions_7z_SolidBlockSize_Default")
                        : opt.Tag == "-1" ? LocalizationManager.T("FormatOptions_7z_SolidBlockSize_Custom")
                        : opt.Display;
            SevenZipSolidBlockSizeOptions.Add(new Option(display, opt.Tag));
        }

        SevenZipDictionarySizeOptions.Clear();
        foreach (var opt in CompressionOptionData.SevenZipDictionarySizes)
        {
            var display = opt.Tag == "" ? LocalizationManager.T("FormatOptions_7z_DictSize_Default")
                        : opt.Tag == "-1" ? LocalizationManager.T("FormatOptions_7z_DictSize_Custom")
                        : opt.Display;
            SevenZipDictionarySizeOptions.Add(new Option(display, opt.Tag));
        }

        SevenZipNumFastBytesOptions.Clear();
        foreach (var opt in CompressionOptionData.SevenZipNumFastBytes)
        {
            var display = opt.Tag == "0" ? LocalizationManager.T("FormatOptions_7z_WordSize_Default") : opt.Display;
            SevenZipNumFastBytesOptions.Add(new Option(display, opt.Tag));
        }

        SevenZipMatchFinderOptions.Clear();
        foreach (var opt in CompressionOptionData.SevenZipMatchFinders)
        {
            var display = opt.Tag == "" ? LocalizationManager.T("FormatOptions_7z_MatchFinder_Default") : opt.Display;
            SevenZipMatchFinderOptions.Add(new Option(display, opt.Tag));
        }

        ZipCompressionMethodOptions.Clear();
        foreach (var opt in CompressionOptionData.ZipCompressionMethods)
            ZipCompressionMethodOptions.Add(new Option(opt.Display, opt.Tag));

        ZipEncryptionMethodOptions.Clear();
        foreach (var opt in CompressionOptionData.ZipEncryptionMethods)
            ZipEncryptionMethodOptions.Add(new Option(opt.Display, opt.Tag));

        ZipEncodingOptions.Clear();
        foreach (var opt in CompressionOptionData.ZipEncodings)
        {
            var display = opt.Tag == "default" ? LocalizationManager.T("FormatOptions_Zip_EncodingDefault") : opt.Display;
            ZipEncodingOptions.Add(new Option(display, opt.Tag));
        }

        // 「默认读取代码页」：与主工具栏共用同一份编码键表（自动检测 / 系统默认 / 六种常用 / 其他…）
        ReadNameEncodingOptions.Clear();
        foreach (var opt in NameEncodingOption.BuildDefault())
            ReadNameEncodingOptions.Add(opt);

        // 密码模式默认值两档（issue #87）：值域与 AppSettings.PasswordModeDefault 一致
        PasswordModeDefaultOptions.Clear();
        PasswordModeDefaultOptions.Add(new Option(LocalizationManager.T("Settings_Pwd_ModeDefault_Library"), "library"));
        PasswordModeDefaultOptions.Add(new Option(LocalizationManager.T("Settings_Pwd_ModeDefault_New"), "new"));
        SelectedPasswordModeDefaultOption = PasswordModeDefaultOptions.FirstOrDefault(o => o.Value == _passwordModeDefault)
            ?? PasswordModeDefaultOptions[0];
    }

    /// <summary>
    /// 用 SkiaSharp 枚举系统字体，填充文本预览和全局界面的字体系列 ComboBox。
    /// </summary>
    private void PopulateFontOptions()
    {
        var defaultName = LocalizationManager.T("Settings_Preview_FontDefault");

        TextFontFamilyOptions.Clear();
        TextFontFamilyOptions.Add(new Option(defaultName, ""));
        AppFontFamilyOptions.Clear();
        AppFontFamilyOptions.Add(new Option(defaultName, ""));

        try
        {
            var fontNames = SkiaSharp.SKFontManager.Default.FontFamilies
                .OrderBy(n => n)
                .ToList();
            foreach (var name in fontNames)
            {
                TextFontFamilyOptions.Add(new Option(name, name));
                AppFontFamilyOptions.Add(new Option(name, name));
            }
        }
        catch
        {
            // 获取字体列表失败时，至少保留"系统默认"项
        }
    }

    /// <summary>
    /// 在压缩级别下拉里找与 <paramref name="level"/> 数值最接近的档位。
    /// 用途：设置里存了不在预设档位中的旧值（0/3/5/9 之外）时，避免 ComboBox 显示空白。
    /// </summary>
    internal static Option? FindClosestLevelOption(IReadOnlyList<Option> options, int level)
    {
        Option? closest = null;
        var bestDistance = int.MaxValue;
        foreach (var option in options)
        {
            if (!int.TryParse(option.Value, out var value)) continue;
            var distance = Math.Abs(value - level);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            closest = option;
        }

        return closest;
    }

    private void SetSelectedOptions()
    {
        SelectedDefaultFormatOption = DefaultFormatOptions.FirstOrDefault(o => o.Value == DefaultFormat);
        // 压缩级别：旧版设置里可能存着不在预设档位里的值（如 1/2/4…），
        // 直接 FirstOrDefault 会得到 null ⇒ ComboBox 显示空白（2026-11-03 用户实测反馈）。
        // 找不到精确档位时退到数值最接近的档位，保证永远有选中项。
        SelectedDefaultLevelOption = DefaultLevelOptions.FirstOrDefault(o => o.Value == DefaultLevel.ToString())
            ?? FindClosestLevelOption(DefaultLevelOptions, DefaultLevel);
        SelectedPreviewPositionOption = PreviewPositionOptions.FirstOrDefault(o => o.Value == PreviewPosition.ToString());
        SelectedInfoPanelOrientationOption = InfoPanelOrientationOptions.FirstOrDefault(o => o.Value == InfoPanelOrientation);
        SelectedThemeOption = ThemeOptions.FirstOrDefault(o => o.Value == Theme);
        SelectedCompactnessModeOption = CompactnessModeOptions.FirstOrDefault(o => o.Value == CompactnessMode);
        // 缩略图尺寸：持久化值可能是 96/128/160 之外的脏数据 ⇒ 落回「中 128」
        SelectedThumbnailSizeOption =
            ThumbnailSizeOptions.FirstOrDefault(o => o.Value == _settings.ThumbnailSize.ToString(System.Globalization.CultureInfo.InvariantCulture))
            ?? ThumbnailSizeOptions.FirstOrDefault(o => o.Value == "128")
            ?? ThumbnailSizeOptions.FirstOrDefault();
        // 固定标签下拉：优先保留当前已选项（语言切换重建列表时），否则由持久化值还原，空值/未知值落回「收藏」
        var pickerTabValue = SelectedPickerTabOption?.Value
                             ?? QuickPathControl.ParseTabOrDefault(_settings.PickerSourceTab).ToString();
        SelectedPickerTabOption = PickerTabOptions.FirstOrDefault(o => o.Value == pickerTabValue)
                                  ?? PickerTabOptions.FirstOrDefault();
        SelectedSelectedLanguageOption = SelectedLanguageOptions.FirstOrDefault(o => o.Value == SelectedLanguage);
        SelectedLogPrivacyModeOption = LogPrivacyModeOptions.FirstOrDefault(o => o.Value == LogPrivacyMode);
        SelectedExtractDestinationOption = ExtractDestinationOptions.FirstOrDefault(o => o.Value == ExtractDestination);
        SelectedFileConflictActionOption = FileConflictActionOptions.FirstOrDefault(o => o.Value == FileConflictAction);
        SelectedCompressFileConflictActionOption = CompressFileConflictActionOptions.FirstOrDefault(o => o.Value == CompressFileConflictAction)
                                                   ?? CompressFileConflictActionOptions.FirstOrDefault();
        SelectedCompressRootModeOption = CompressRootModeOptions.FirstOrDefault(o => o.Value == CompressRootMode)
                                          ?? CompressRootModeOptions.FirstOrDefault();
        SelectedExtractRootModeOption = ExtractRootModeOptions.FirstOrDefault(o => o.Value == ExtractRootMode)
                                         ?? ExtractRootModeOptions.FirstOrDefault();
        SelectedSmartExtractRootModeOption = SmartExtractRootModeOptions.FirstOrDefault(o => o.Value == SmartExtractRootMode)
                                             ?? SmartExtractRootModeOptions.FirstOrDefault();

        SelectedDoubleClickActionOption = DoubleClickActionOptions.FirstOrDefault(o => o.Value == DoubleClickAction);
        SelectedDragOverlayStyleOption = DragOverlayStyleOptions.FirstOrDefault(o => o.Value == DragOverlayStyle)
                                         ?? DragOverlayStyleOptions.FirstOrDefault();

        SelectedTextFontFamilyOption = TextFontFamilyOptions.FirstOrDefault(o => o.Value == TextPreviewFontFamily)
                                       ?? TextFontFamilyOptions.FirstOrDefault();

        SelectedAppFontFamilyOption = AppFontFamilyOptions.FirstOrDefault(o => o.Value == AppFontFamily)
                                      ?? AppFontFamilyOptions.FirstOrDefault();

        // Compression advanced
        SelectedSevenZipCompressionMethodOption = SevenZipCompressionMethodOptions.FirstOrDefault(o => o.Value == SevenZipCompressionMethod);
        SelectedSevenZipSolidBlockSizeOption = SevenZipSolidBlockSizeOptions.FirstOrDefault(o => o.Value == SevenZipSolidBlockSize);
        // settings 值不在预设 tag 中（如 "4096m" 自定义值）→ 回退选「自定义」并回填 MB 数字
        if (SelectedSevenZipSolidBlockSizeOption == null && !string.IsNullOrEmpty(SevenZipSolidBlockSize))
        {
            SelectedSevenZipSolidBlockSizeOption = SevenZipSolidBlockSizeOptions.FirstOrDefault(o => o.Value == "-1");
            var sv = SevenZipSolidBlockSize.Trim();
            CustomSolidSizeText = sv.EndsWith("m", StringComparison.OrdinalIgnoreCase) ? sv[..^1] : sv;
        }
        SelectedSevenZipDictionarySizeOption = SevenZipDictionarySizeOptions.FirstOrDefault(o => o.Value == SevenZipDictionarySize);
        // settings 值不在预设 tag 中（如 "4096m" 自定义值）→ 回退选「自定义」并回填 MB 数字
        if (SelectedSevenZipDictionarySizeOption == null && !string.IsNullOrEmpty(SevenZipDictionarySize))
        {
            SelectedSevenZipDictionarySizeOption = SevenZipDictionarySizeOptions.FirstOrDefault(o => o.Value == "-1");
            var v = SevenZipDictionarySize.Trim();
            CustomDictSizeText = v.EndsWith("m", StringComparison.OrdinalIgnoreCase) ? v[..^1] : v;
        }
        SelectedSevenZipNumFastBytesOption = SevenZipNumFastBytesOptions.FirstOrDefault(o => o.Value == SevenZipNumFastBytes.ToString());
        SelectedSevenZipMatchFinderOption = SevenZipMatchFinderOptions.FirstOrDefault(o => o.Value == SevenZipMatchFinder);
        SelectedZipCompressionMethodOption = ZipCompressionMethodOptions.FirstOrDefault(o => o.Value == ZipCompressionMethod);
        SelectedZipEncryptionMethodOption = ZipEncryptionMethodOptions.FirstOrDefault(o => o.Value == ZipEncryptionMethod);
        SelectedZipEncodingOption = ZipEncodingOptions.FirstOrDefault(o => o.Value == ZipEncoding);
        // 代码页下拉要按「当前选中项的键 → 设置里的键」重选：切换语言会重建选项集合，
        // 不重选就会因为实例被换掉而显示空白；同时不能用 _settings 直接覆盖，否则会丢掉用户尚未保存的选择。
        var readEncodingKey = SelectedReadNameEncodingOption?.Key ?? _settings.ReadNameEncoding;
        SelectedReadNameEncodingOption = ReadNameEncodingOptions.FirstOrDefault(o => o.Key == readEncodingKey)
            ?? ReadNameEncodingOptions.FirstOrDefault();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(TabPreviewHeader));
        OnPropertyChanged(nameof(TabCompressHeader));
        OnPropertyChanged(nameof(TabExtractHeader));
        OnPropertyChanged(nameof(TabContextMenuHeader));
        OnPropertyChanged(nameof(TabAdvancedHeader));
        OnPropertyChanged(nameof(TabDebugHeader));
        OnPropertyChanged(nameof(CompressTabGeneralHeader));
        OnPropertyChanged(nameof(CompressTabAdaptiveHeader));
        OnPropertyChanged(nameof(CompressTabFormatHeader));

        OnPropertyChanged(nameof(EnableImagePreviewText));
        OnPropertyChanged(nameof(EnableTextPreviewText));
        OnPropertyChanged(nameof(TextPreviewFontSizeText));
        OnPropertyChanged(nameof(MaxPreviewBytesText));

        OnPropertyChanged(nameof(PreviewTabTextHeader));
        OnPropertyChanged(nameof(PreviewTabFontHeader));
        OnPropertyChanged(nameof(PreviewTabTableHeader));
        OnPropertyChanged(nameof(PreviewTabPositionHeader));
        OnPropertyChanged(nameof(PreviewTextFontFamilyText));
        OnPropertyChanged(nameof(PreviewTextMaxSizeText));
        OnPropertyChanged(nameof(PreviewFontSampleText));
        OnPropertyChanged(nameof(PreviewFontPreviewSizeText));
        OnPropertyChanged(nameof(PreviewTableMaxRowsText));
        OnPropertyChanged(nameof(PreviewTableMaxColsText));
        OnPropertyChanged(nameof(PreviewPositionText));
        OnPropertyChanged(nameof(PreviewPositionBottomText));
        OnPropertyChanged(nameof(PreviewPositionBelowTreeText));
        OnPropertyChanged(nameof(PreviewPositionBelowListText));
        OnPropertyChanged(nameof(PreviewPositionRightText));
        OnPropertyChanged(nameof(PreviewInfoOrientationText));
        OnPropertyChanged(nameof(PreviewInfoOrientationHorizontalText));
        OnPropertyChanged(nameof(PreviewInfoOrientationVerticalText));
        OnPropertyChanged(nameof(PreviewShowPanelText));
    OnPropertyChanged(nameof(PreviewShowInfoPanelText));
        OnPropertyChanged(nameof(PreviewMaxFileSizeText));
        OnPropertyChanged(nameof(MaxTextPreviewMBText));
        OnPropertyChanged(nameof(MaxPreviewFileSizeMBText));

        OnPropertyChanged(nameof(EnableFormatDetectionText));
        OnPropertyChanged(nameof(PreviewHeadSizeText));
        OnPropertyChanged(nameof(PreviewHeadSizeKBText));

        OnPropertyChanged(nameof(PreviewTabGeneralHeader));
        OnPropertyChanged(nameof(PreviewTabHtmlHeader));
        OnPropertyChanged(nameof(PreviewTabImageHeader));
        OnPropertyChanged(nameof(PreviewTabTorrentHeader));
        OnPropertyChanged(nameof(PreviewTabExecutableHeader));
        OnPropertyChanged(nameof(PreviewTabMetadataPanelHeader));
        OnPropertyChanged(nameof(FormatDetectionSectionText));
        OnPropertyChanged(nameof(TorrentComingSoonText));
        OnPropertyChanged(nameof(PeComingSoonText));
        OnPropertyChanged(nameof(HtmlSecuritySectionText));
        OnPropertyChanged(nameof(AllowJavaScriptText));
        OnPropertyChanged(nameof(AllowExternalResourcesText));
        OnPropertyChanged(nameof(AllowNavigationText));
        OnPropertyChanged(nameof(PasswordOptionsSectionText));
        OnPropertyChanged(nameof(AssocSectionText));
        OnPropertyChanged(nameof(DebugSectionText));
        // 自动更新页签文案
        OnPropertyChanged(nameof(UpdateSettingsSectionTitle));
        OnPropertyChanged(nameof(UpdateFrequencyLabelText));
        OnPropertyChanged(nameof(UpdateFrequencyOptions));
        OnPropertyChanged(nameof(TabUpdateHeader));

        OnPropertyChanged(nameof(DefaultFormatText));
        OnPropertyChanged(nameof(CompressionLevelText));
        OnPropertyChanged(nameof(PreserveDirectoryRootText));
        OnPropertyChanged(nameof(CompressOpenFolderAfterText));
        OnPropertyChanged(nameof(CompressOptionsText));
        OnPropertyChanged(nameof(FileNameTemplateGroupText));
        OnPropertyChanged(nameof(FileNameTemplateHelpText));
        OnPropertyChanged(nameof(FileNameTemplateDialogText));
        OnPropertyChanged(nameof(FileNameTemplateQuickText));
        OnPropertyChanged(nameof(FileNameTemplateSeparateText));
        OnPropertyChanged(nameof(FileNameTemplateRowHintText));
        OnPropertyChanged(nameof(FileNameTemplatePresetHintText));
        OnPropertyChanged(nameof(RootNamePresetHintText));
        OnPropertyChanged(nameof(FileNameTemplateInsertText));
        OnPropertyChanged(nameof(FileNameTemplateInsertTipText));
        OnPropertyChanged(nameof(CompressConflictActionText));
        OnPropertyChanged(nameof(ZipDefaultOptionsText));
        OnPropertyChanged(nameof(ZipEncodingText));
        OnPropertyChanged(nameof(ReadNameEncodingText));
        OnPropertyChanged(nameof(ZipCompressionMethodText));
        OnPropertyChanged(nameof(ZipEncryptionMethodText));
        OnPropertyChanged(nameof(SevenZipDefaultOptionsText));
        OnPropertyChanged(nameof(SevenZipCompressionMethodText));
        OnPropertyChanged(nameof(SevenZipSolidText));
        OnPropertyChanged(nameof(SevenZipMultithreadedText));
        OnPropertyChanged(nameof(SevenZipEncryptHeadersText));
        OnPropertyChanged(nameof(SevenZipSolidBlockSizeText));
        OnPropertyChanged(nameof(SevenZipDictionarySizeText));
        OnPropertyChanged(nameof(SevenZipNumFastBytesText));
        OnPropertyChanged(nameof(SevenZipMatchFinderText));
        OnPropertyChanged(nameof(AdaptiveCompressionSectionText));
        OnPropertyChanged(nameof(AdaptiveCompressionDescText));
        OnPropertyChanged(nameof(AdaptiveCompressionText));
        OnPropertyChanged(nameof(AdaptiveCompressionDescText));
        OnPropertyChanged(nameof(AdaptiveSmartDetectText));
        OnPropertyChanged(nameof(AdaptiveSmartDetectDescText));
        OnPropertyChanged(nameof(MultiThreadedCompressionText));
        OnPropertyChanged(nameof(MultiThreadedCompressionDescText));
        OnPropertyChanged(nameof(FormatCatalogSectionText));
        OnPropertyChanged(nameof(BuiltInFormatsText));
        OnPropertyChanged(nameof(CustomFormatsText));
        OnPropertyChanged(nameof(AddCustomFormatText));
        OnPropertyChanged(nameof(AdaptiveOverridesSectionText));
        OnPropertyChanged(nameof(AdaptiveOverridesDescText));
        OnPropertyChanged(nameof(AddRuleText));
        OnPropertyChanged(nameof(ResetDefaultsText));

        // 出厂规则名是 i18n 文案，切语言后逐行刷新（用户自定义名不受影响，DisplayName 走 Name）
        foreach (var rule in AdaptiveOverrides)
            rule.NotifyDisplayName();

        // 自定义格式行的编辑/删除按钮提示同样是本地化文案
        foreach (var fmt in CustomFormats)
        {
            fmt.NotifyLocalizedTexts();
        }

        OnPropertyChanged(nameof(ExtractDefaultDestText));
        OnPropertyChanged(nameof(ExtractConflictActionText));
        OnPropertyChanged(nameof(ExtractOpenFolderAfterText));
        OnPropertyChanged(nameof(ExtractEnableDragText));
        OnPropertyChanged(nameof(ExtractDragOverlayStyleText));
        OnPropertyChanged(nameof(DragOverlayStylePlatesText));
        OnPropertyChanged(nameof(DragOverlayStyleDarkText));
        OnPropertyChanged(nameof(ExtractPreserveFullPathText));
        OnPropertyChanged(nameof(CompressRootModeText));
        OnPropertyChanged(nameof(CompressRootNameText));
        OnPropertyChanged(nameof(CompressRootNameHintText));
        OnPropertyChanged(nameof(ExtractRootModeText));
        OnPropertyChanged(nameof(SmartExtractRootModeText));
        OnPropertyChanged(nameof(SmartExtractRootModeDescText));
        OnPropertyChanged(nameof(ExtractDeleteAfterExtractText));
        OnPropertyChanged(nameof(ExtractDoubleClickActionText));
        OnPropertyChanged(nameof(ExtractDoubleClickThresholdText));
        OnPropertyChanged(nameof(ExtractTabGeneralHeader));
        OnPropertyChanged(nameof(ExtractTabDragHeader));
        OnPropertyChanged(nameof(ExtractTabParallelHeader));
        OnPropertyChanged(nameof(ExtractParallelExtractTitle));
        OnPropertyChanged(nameof(EnableParallelExtractText));
        OnPropertyChanged(nameof(SmartParallelDegreeText));
        OnPropertyChanged(nameof(SmartSsdLabelText));
        OnPropertyChanged(nameof(SmartHddLabelText));
        OnPropertyChanged(nameof(ManualParallelDegreeLabelText));
        OnPropertyChanged(nameof(ManualParallelDegreeHintText));
        OnPropertyChanged(nameof(LargeArchivePreTestText));
        OnPropertyChanged(nameof(ParallelHelpButtonText));
        OnPropertyChanged(nameof(AdaptiveHelpButtonText));
        OnPropertyChanged(nameof(DoubleClickActionOpenText));
        OnPropertyChanged(nameof(DoubleClickActionExtractHereText));
        OnPropertyChanged(nameof(DoubleClickActionSmartExtractText));
        OnPropertyChanged(nameof(DoubleClickActionExtractToText));
        OnPropertyChanged(nameof(ExtractDestAskText));
        OnPropertyChanged(nameof(ExtractDestSameDirText));
        OnPropertyChanged(nameof(ExtractDestDesktopText));
        OnPropertyChanged(nameof(ConflictAskText));
        OnPropertyChanged(nameof(ConflictOverwriteText));
        OnPropertyChanged(nameof(ConflictOverwriteOlderText));
        OnPropertyChanged(nameof(ConflictOverwriteSmallerText));
        OnPropertyChanged(nameof(ConflictRenameText));
        OnPropertyChanged(nameof(ConflictSkipText));

        OnPropertyChanged(nameof(ContextMenuGroupHeader));
        OnPropertyChanged(nameof(ContextMenuGroupBrowse));
        OnPropertyChanged(nameof(ContextMenuGroupCompress));
        OnPropertyChanged(nameof(ContextMenuGroupExtract));
        OnPropertyChanged(nameof(ContextMenuGroupDisplay));
        OnPropertyChanged(nameof(ContextMenuEnableOpen));
        OnPropertyChanged(nameof(ContextMenuEnableCompress));
        OnPropertyChanged(nameof(ContextMenuEnableCompressSeparate));
        OnPropertyChanged(nameof(ContextMenuEnableCompressCombined));
        OnPropertyChanged(nameof(ContextMenuEnableExtractHere));
        OnPropertyChanged(nameof(ContextMenuEnableSmartExtract));
        OnPropertyChanged(nameof(ContextMenuEnableExtractToNamed));
        OnPropertyChanged(nameof(ContextMenuEnableExtractTo));
        OnPropertyChanged(nameof(ContextMenuShowMenuIcons));
        OnPropertyChanged(nameof(ContextMenuEnableDynamicMenu));
        OnPropertyChanged(nameof(ContextMenuEnableDynamicMenuHint));
        OnPropertyChanged(nameof(ContextMenuInstall));
        OnPropertyChanged(nameof(ContextMenuUninstall));
        OnPropertyChanged(nameof(ContextMenuStatusGroup));
        OnPropertyChanged(nameof(ContextMenuBtnApply));

        // Refresh shell status display (localized text)
        RefreshShellStatus();

        OnPropertyChanged(nameof(AdvancedSevenZipPathText));
        OnPropertyChanged(nameof(SevenZipPathPlaceholder));
        OnPropertyChanged(nameof(AdvancedBrowseText));
        OnPropertyChanged(nameof(AdvancedPreserveRootText));
        OnPropertyChanged(nameof(AdvancedTempGroupText));
        OnPropertyChanged(nameof(AdvancedCleanPreviewTempText));
        OnPropertyChanged(nameof(AdvancedCleanAllTempText));
        OnPropertyChanged(nameof(AdvancedCleanOnStartupText));
        OnPropertyChanged(nameof(AdvancedAllowElevationText));
        OnPropertyChanged(nameof(DefaultPathGroupHeader));
        OnPropertyChanged(nameof(DefaultPathDesktopRow));
        OnPropertyChanged(nameof(DefaultPathHint));
        OnPropertyChanged(nameof(PickerTabGroupHeader));
        OnPropertyChanged(nameof(PickerTabRememberText));
        OnPropertyChanged(nameof(PickerTabFixedText));
        OnPropertyChanged(nameof(PickerTabHint));
        // 刷新排序项的名称（本地化文案随语言切换）
        RefreshPathPriorityDisplayNames();

        OnPropertyChanged(nameof(DebugText));
        OnPropertyChanged(nameof(LogPrivacyModeText));
        OnPropertyChanged(nameof(LogPrivacyModeOffText));
        OnPropertyChanged(nameof(LogPrivacyModeFilenameText));
        OnPropertyChanged(nameof(LogPrivacyModeExtensionText));
        OnPropertyChanged(nameof(LogPrivacyModeFullText));
        OnPropertyChanged(nameof(LogPrivacyHelpText));
        OnPropertyChanged(nameof(LogPathText));
        OnPropertyChanged(nameof(LogFilePath));

        OnPropertyChanged(nameof(TabLanguageHeader));
        OnPropertyChanged(nameof(TabPathHeader));
        OnPropertyChanged(nameof(TabAppearanceHeader));
        OnPropertyChanged(nameof(TabPasswordHeader));
        OnPropertyChanged(nameof(TabFileAssocHeader));
        OnPropertyChanged(nameof(LanguageText));
        OnPropertyChanged(nameof(LanguageTranslatorText));
        OnPropertyChanged(nameof(AppearanceThemeText));
        OnPropertyChanged(nameof(AppearanceThemeSystemText));
        OnPropertyChanged(nameof(AppearanceThemeLightText));
        OnPropertyChanged(nameof(AppearanceThemeDarkText));
        OnPropertyChanged(nameof(AppearanceAppFontFamilyText));
        OnPropertyChanged(nameof(AppearanceMaxRecentFilesText));
        OnPropertyChanged(nameof(AppearanceAutoCloseDelayText));
        OnPropertyChanged(nameof(AppearanceAutoCloseDelayHelpText));
        OnPropertyChanged(nameof(ProgressPinByDefaultText));
        OnPropertyChanged(nameof(ProgressPinByDefaultHelpText));
        OnPropertyChanged(nameof(TabAppearanceGeneralHeader));
        OnPropertyChanged(nameof(TabAppearanceProgressHeader));
        OnPropertyChanged(nameof(AppearanceCompactnessText));
        OnPropertyChanged(nameof(AppearanceCompactnessCompactText));
        OnPropertyChanged(nameof(AppearanceCompactnessNormalText));
        OnPropertyChanged(nameof(AppearanceCompactnessLooseText));
        OnPropertyChanged(nameof(TabAppearanceThumbnailHeader));
        OnPropertyChanged(nameof(ThumbnailShowBorderText));
        OnPropertyChanged(nameof(ThumbnailShowBorderHelpText));
        OnPropertyChanged(nameof(ThumbnailBackdropText));
        OnPropertyChanged(nameof(ThumbnailBackdropHelpText));
        OnPropertyChanged(nameof(ThumbnailBackdropColorText));
        OnPropertyChanged(nameof(ThumbnailSizeText));
        OnPropertyChanged(nameof(ThumbnailSizeSmallText));
        OnPropertyChanged(nameof(ThumbnailSizeMediumText));
        OnPropertyChanged(nameof(ThumbnailSizeLargeText));
        OnPropertyChanged(nameof(ThumbnailSizeHelpText));
        OnPropertyChanged(nameof(PwdShowNotificationText));
        OnPropertyChanged(nameof(PwdRevealDefaultText));
        OnPropertyChanged(nameof(PwdRevealDefaultHintText));
        // 密码默认值卡片（issue #87）
        OnPropertyChanged(nameof(PwdDefaultsSectionText));
        OnPropertyChanged(nameof(PwdModeDefaultText));
        OnPropertyChanged(nameof(PwdAutoRulesDefaultText));
        OnPropertyChanged(nameof(PwdUpdateRulesDefaultText));
        OnPropertyChanged(nameof(PwdSavePermanentlyDefaultText));
        OnPropertyChanged(nameof(PwdDefaultsHintText));
        OnPropertyChanged(nameof(FileAssocDescText));
        OnPropertyChanged(nameof(FileAssocSelectAllText));
        OnPropertyChanged(nameof(FileAssocDeselectAllText));
        OnPropertyChanged(nameof(FileAssocAddText));
        OnPropertyChanged(nameof(FileAssocInstallText));
        OnPropertyChanged(nameof(FileAssocUninstallText));
        OnPropertyChanged(nameof(FileAssocColumnsHintText));
        OnPropertyChanged(nameof(FileAssocColumnAssocText));
        OnPropertyChanged(nameof(FileAssocColumnFilterText));
        OnPropertyChanged(nameof(FileAssocColumnFormatText));
        OnPropertyChanged(nameof(FileAssocColumnHandlerText));
        OnPropertyChanged(nameof(FileAssocAssocTooltipText));
        OnPropertyChanged(nameof(FileAssocOpenDialogTooltipText));
        OnPropertyChanged(nameof(FileAssocOpenDialogSelectAllText));
        OnPropertyChanged(nameof(FileAssocOpenDialogDeselectAllText));

        OnPropertyChanged(nameof(SaveText));
        OnPropertyChanged(nameof(CancelText));

        // Re-populate localized combo options when culture changes
        PopulateComboOptions();
        SetSelectedOptions();
    }

    [RelayCommand]
    private void Save()
    {
        // Compress
        _settings.DefaultFormat = SelectedDefaultFormatOption?.Value ?? DefaultFormat;
        _settings.DefaultLevel = int.TryParse(SelectedDefaultLevelOption?.Value, out var l) ? l : 5;
        _settings.OpenFolderAfterCompress = OpenFolderAfterCompress;
        _settings.CompressFileConflictAction = SelectedCompressFileConflictActionOption?.Value ?? CompressFileConflictAction;

        // 压缩文件名模板三档默认值（预设的增删在压缩对话框里，这里只写模板本身）
        _settings.FileNameTemplateDialog = FileNameTemplateDialog?.Trim() ?? "";
        _settings.FileNameTemplateQuick = FileNameTemplateQuick?.Trim() ?? "";
        _settings.FileNameTemplateSeparate = FileNameTemplateSeparate?.Trim() ?? "";
        // 包内根目录四态默认值：Value 是枚举名，解析失败一律回退原样（与消费端默认一致）
        _settings.CompressRootMode = ParseRootMode(SelectedCompressRootModeOption?.Value, _settings.CompressRootMode);
        _settings.CompressRootName = CompressRootName?.Trim() ?? "";
        _settings.ExtractRootMode = ParseRootMode(SelectedExtractRootModeOption?.Value, _settings.ExtractRootMode);
        // 智能解压两档：手改 JSON 成其它值时收敛回「智能加根」，不能让设置页显示一个运行时不认的值
        _settings.SmartExtractRootMode = ArchiveRootPolicy.NormalizeSmartExtractMode(
            ParseRootMode(SelectedSmartExtractRootModeOption?.Value, RootDirectoryMode.SmartWrap));


        // Adaptive Compression (三个独立开关)
        _settings.AdaptiveCompression = AdaptiveCompression;
        _settings.AdaptiveSmartDetect = AdaptiveSmartDetect;
        _settings.MultiThreadedCompression = MultiThreadedCompression;
        _settings.AdaptiveOverrides = AdaptiveOverrides.Select(vm => new AdaptiveOverrideRule
        {
            Name = vm.Name,
            NameKey = vm.NameKey,
            FormatIds = vm.FormatIds,
            Level = vm.Level,
            Enabled = vm.Enabled,
            CustomLevel = vm.CustomLevel,
        }).ToList();

        // Custom formats
        _settings.CustomFormats = CustomFormats.Select(vm => vm.ToFormatDefinition()).ToList();

        // Compression advanced
        _settings.SevenZipCompressionMethod = SelectedSevenZipCompressionMethodOption?.Value ?? SevenZipCompressionMethod;
        _settings.SevenZipSolid = SevenZipSolid;
        _settings.SevenZipMultithreaded = SevenZipMultithreaded;
        // 固实块大小：选「自定义」时拼输入框 MB 值为 "Nm"，否则直存预设 tag
        if (SelectedSevenZipSolidBlockSizeOption?.Value == "-1")
        {
            _settings.SevenZipSolidBlockSize = long.TryParse(CustomSolidSizeText?.Trim(), out var solidMb) && solidMb > 0
                ? $"{solidMb}m"
                : "";
        }
        else
        {
            _settings.SevenZipSolidBlockSize = SelectedSevenZipSolidBlockSizeOption?.Value ?? SevenZipSolidBlockSize;
        }
        // 字典大小：选「自定义」时拼输入框 MB 值为 "Nm"，否则直存预设 tag
        if (SelectedSevenZipDictionarySizeOption?.Value == "-1")
        {
            _settings.SevenZipDictionarySize = long.TryParse(CustomDictSizeText?.Trim(), out var mb) && mb > 0
                ? $"{mb}m"
                : "";
        }
        else
        {
            _settings.SevenZipDictionarySize = SelectedSevenZipDictionarySizeOption?.Value ?? SevenZipDictionarySize;
        }
        _settings.SevenZipNumFastBytes = int.Parse(SelectedSevenZipNumFastBytesOption?.Value ?? SevenZipNumFastBytes.ToString());
        _settings.SevenZipMatchFinder = SelectedSevenZipMatchFinderOption?.Value ?? SevenZipMatchFinder;
        _settings.ZipCompressionMethod = SelectedZipCompressionMethodOption?.Value ?? ZipCompressionMethod;
        _settings.ZipEncryptionMethod = SelectedZipEncryptionMethodOption?.Value ?? ZipEncryptionMethod;
        _settings.ZipEncoding = SelectedZipEncodingOption?.Value ?? ZipEncoding;
        _settings.ReadNameEncoding = SelectedReadNameEncodingOption?.Key ?? "auto";
        _settings.SevenZipEncryptHeaders = SevenZipEncryptHeaders;

        // Preview
        _settings.EnableImagePreview = EnableImagePreview;
        _settings.EnableTextPreview = EnableTextPreview;
        _settings.MaxTextPreviewBytes = MaxTextPreviewBytes;
        _settings.TextPreviewFontSize = TextPreviewFontSize;
        _settings.TextPreviewFontFamily = SelectedTextFontFamilyOption?.Value ?? TextPreviewFontFamily;
        _settings.FontPreviewFontSize = FontPreviewFontSize;
        _settings.FontPreviewSampleText = FontPreviewSampleText;
        _settings.MaxTablePreviewRows = MaxTablePreviewRows;
        _settings.MaxTablePreviewCols = MaxTablePreviewCols;
        _settings.MaxPreviewFileSize = MaxPreviewFileSize;
        _settings.PreviewPosition = int.Parse(SelectedPreviewPositionOption?.Value ?? "4");
        _settings.InfoPanelOrientation = SelectedInfoPanelOrientationOption?.Value ?? InfoPanelOrientation;
        _settings.ShowPreviewPanel = ShowPreviewPanel;
        _settings.ShowPreviewInfoPanel = ShowPreviewInfoPanel;
        _settings.EnableFormatDetection = EnableFormatDetection;
        _settings.PreviewHeadSize = PreviewHeadSize;

        // HTML preview security
        _settings.AllowJavaScript = AllowJavaScript;
        _settings.AllowExternalResources = AllowExternalResources;
        _settings.AllowNavigation = AllowNavigation;

        // Debug
        _settings.EnableDebugLogging = EnableDebugLogging;
        _settings.LogPrivacyMode = SelectedLogPrivacyModeOption?.Value ?? LogPrivacyMode;

        // 自动更新（下拉框下标 → 持久化字符串）
        _settings.UpdateCheckFrequency = UpdateCheckFrequencyNames.ToSetting(
            UpdateCheckFrequencyNames.FromIndex(UpdateFrequencyIndex));

        // Extract
        _settings.ExtractDestination = SelectedExtractDestinationOption?.Value ?? ExtractDestination;
        _settings.FileConflictAction = SelectedFileConflictActionOption?.Value ?? FileConflictAction;
        _settings.OpenFolderAfterExtract = OpenFolderAfterExtract;
        _settings.EnableDragExtract = EnableDragExtract;
        _settings.DragOverlayStyle = SelectedDragOverlayStyleOption?.Value ?? DragOverlayStyle;
        _settings.ExtractPreserveFullPath = ExtractPreserveFullPath;
        _settings.DeleteArchiveAfterExtract = DeleteArchiveAfterExtract;
        _settings.DoubleClickAction = SelectedDoubleClickActionOption?.Value ?? DoubleClickAction;
        _settings.DoubleClickOpenThreshold = DoubleClickOpenThreshold;

        // Parallel Extract
        _settings.EnableParallelExtract = EnableParallelExtract;
        _settings.SmartParallelDegree = SmartParallelDegree;
        _settings.SmartSsdDegree = Math.Clamp(SmartSsdDegree, 1, 16);
        _settings.SmartHddDegree = Math.Clamp(SmartHddDegree, 1, 16);
        _settings.ParallelExtractDegree = Math.Clamp(ManualParallelDegree, 1, 16);
        _settings.LargeArchivePreTest = LargeArchivePreTest;

        // ContextMenu
        _settings.EnableOpenMenu = EnableOpenMenu;
        _settings.EnableCompressMenu = EnableCompressMenu;
        _settings.EnableCompressSeparate = EnableCompressSeparate;
        _settings.EnableCompressCombined = EnableCompressCombined;
        _settings.EnableExtractHereMenu = EnableExtractHereMenu;
        _settings.EnableSmartExtractMenu = EnableSmartExtractMenu;
        _settings.EnableExtractToNamedMenu = EnableExtractToNamedMenu;
        _settings.EnableExtractToMenu = EnableExtractToMenu;
        _settings.ShowMenuIcons = ShowMenuIcons;
        _settings.EnableDynamicMenu = EnableDynamicMenu;

        // Advanced
        _settings.SevenZipPath = SevenZipPath;
        _settings.PreserveDirectoryRoot = PreserveDirectoryRoot;
        _settings.CleanTempOnStartup = CleanTempOnStartup;
        _settings.AllowElevation = AllowElevation;

        // 文件选择器面板标签：记住模式不覆盖「上次标签」，只有固定模式才写回下拉选择
        _settings.PickerRememberTab = PickerRememberTab;
        if (!PickerRememberTab && SelectedPickerTabOption != null)
            _settings.PickerSourceTab = SelectedPickerTabOption.Value;

        // Language
        var languageCode = SelectedSelectedLanguageOption?.Value ?? SelectedLanguage;
        _settings.Language = languageCode;
        // Apply immediately so the change takes effect without restart
        // (matches WPF LanguageManager.SwitchTo behavior)
        LocalizationManager.CurrentLanguage = LocalizationManager.FromSettingsCode(languageCode);

        // Appearance
        _settings.Theme = SelectedThemeOption?.Value ?? Theme;
        _settings.MaxRecentFiles = MaxRecentFiles;
        _settings.AppFontFamily = SelectedAppFontFamilyOption?.Value ?? AppFontFamily;
        _settings.CompactnessMode = SelectedCompactnessModeOption?.Value ?? CompactnessMode;
        _settings.AutoCloseDelaySeconds = Math.Clamp(AutoCloseDelaySeconds, 0, 60);
        _settings.ProgressPinByDefault = ProgressPinByDefault;

        // 外观 → 缩略图：尺寸从下拉的 Value 解析（非法落回 128，与运行时兜底一致）；
        // 颜色写成 #RRGGBB，便于用户手工改 settings.json
        _settings.ThumbnailShowBorder = ThumbnailShowBorder;
        _settings.ThumbnailUseTransparency = ThumbnailUseTransparency;
        _settings.ThumbnailBackdropColor =
            $"#{ThumbnailBackdropColor.R:X2}{ThumbnailBackdropColor.G:X2}{ThumbnailBackdropColor.B:X2}";
        _settings.ThumbnailSize =
            int.TryParse(SelectedThumbnailSizeOption?.Value, out var thumbSize) && thumbSize is 96 or 128 or 160
                ? thumbSize
                : 128;

        // Password
        _settings.ShowPasswordMatchNotification = ShowPasswordMatchNotification;
        _settings.PasswordRevealByDefault = PasswordRevealByDefault;

        // Password Defaults（issue #87）：写入的是「默认值」，不影响任何已打开的对话框
        _settings.PasswordModeDefault = SelectedPasswordModeDefaultOption?.Value ?? "library";
        _settings.AutoGenerateRulesByDefault = AutoGenerateRulesByDefault;
        _settings.UpdateMatchingRulesByDefault = UpdateMatchingRulesByDefault;
        _settings.SavePermanentlyByDefault = SavePermanentlyByDefault;

        // File Assoc：两列勾选 → 两个集合（AssocZip/Assoc7z… 只保留给老配置迁移，不再写）
        _settings.AssocExtensions = AssocPreferences.Normalize(
            AssocItems.Where(i => i.IsEnabled).Select(i => i.Extension));
        _settings.OpenDialogExtensions = AssocPreferences.Normalize(
            AssocItems.Where(i => i.IsOpenDialogVisible).Select(i => i.Extension));

        // Persist custom extensions from the AssocItems list
        var customList = AssocItems.Where(i => i.IsCustom).Select(i => i.Extension).ToList();
        _settings.CustomAssocExtensions = customList;

        // Metadata panel
        MetadataPanelSettings.ApplyAllTypeConfigs();
        MetadataPanelSettings.Save();

        // Default path priority
        _settings.DefaultPathOrder = PathPriorityItems.Select(p => p.Kind).ToList();
        _settings.CustomDefaultPath = CustomPath ?? "";

        // 预览运行时配置同步：保存即生效，无需重启（与 App.axaml.cs 启动初始化保持一致）
        PreviewService.EnableFormatDetection = EnableFormatDetection;
        PreviewService.PreviewHeadSize = PreviewHeadSize;
        PreviewService.EnableImagePreview = EnableImagePreview;
        PreviewService.EnableTextPreview = EnableTextPreview;
        PreviewService.MaxPreviewFileSize = MaxPreviewFileSize;
        PreviewService.MaxTextPreviewBytes = MaxTextPreviewBytes;
        PreviewService.MaxTablePreviewRows = MaxTablePreviewRows;
        PreviewService.MaxTablePreviewCols = MaxTablePreviewCols;

        _settings.Save();
    }

    // ── Default path priority helpers ──────────────────────────────────────

    /// <summary>从 AppSettings.DefaultPathOrder 重建排序列表项（Kind→DisplayName 映射 + 首末可移动状态）。</summary>
    private void ReloadPathPriorityItems()
    {
        var order = _settings.DefaultPathOrder ?? new List<string>();
        // 过滤已知值、去重，保持用户顺序
        var distinct = new List<string>();
        foreach (var kind in order)
        {
            if (kind is "context" or "explorer" or "recent" or "custom" && !distinct.Contains(kind))
                distinct.Add(kind);
        }
        // 补上缺失的已知项（防止持久化数据不全导致链不完整）
        foreach (var kind in new[] { "context", "explorer", "recent", "custom" })
        {
            if (!distinct.Contains(kind)) distinct.Add(kind);
        }

        PathPriorityItems.Clear();
        foreach (var kind in distinct)
        {
            PathPriorityItems.Add(new PathPriorityItemModel
            {
                Kind = kind,
                DisplayName = kind switch
                {
                    "context" => LocalizationManager.T("Settings_DefaultPath_Context"),
                    "explorer" => LocalizationManager.T("Settings_DefaultPath_Explorer"),
                    "recent" => LocalizationManager.T("Settings_DefaultPath_Recent"),
                    "custom" => LocalizationManager.T("Settings_DefaultPath_Custom"),
                    _ => kind
                }
            });
        }
        RefreshPathPriorityMoveState();
    }

    /// <summary>语言切换时刷新排序项的名称（保持 Kind 顺序不变）。</summary>
    private void RefreshPathPriorityDisplayNames()
    {
        foreach (var item in PathPriorityItems)
        {
            item.DisplayName = item.Kind switch
            {
                "context" => LocalizationManager.T("Settings_DefaultPath_Context"),
                "explorer" => LocalizationManager.T("Settings_DefaultPath_Explorer"),
                "recent" => LocalizationManager.T("Settings_DefaultPath_Recent"),
                "custom" => LocalizationManager.T("Settings_DefaultPath_Custom"),
                _ => item.Kind
            };
        }
    }

    private void RefreshPathPriorityMoveState()
    {
        for (var i = 0; i < PathPriorityItems.Count; i++)
        {
            PathPriorityItems[i].CanMoveUp = i > 0;
            PathPriorityItems[i].CanMoveDown = i < PathPriorityItems.Count - 1;
        }
    }

    [RelayCommand]
    private void MovePathUp(PathPriorityItemModel? item)
    {
        if (item == null) return;
        var idx = PathPriorityItems.IndexOf(item);
        if (idx <= 0) return;
        PathPriorityItems.Move(idx, idx - 1);
        RefreshPathPriorityMoveState();
    }

    [RelayCommand]
    private void MovePathDown(PathPriorityItemModel? item)
    {
        if (item == null) return;
        var idx = PathPriorityItems.IndexOf(item);
        if (idx < 0 || idx >= PathPriorityItems.Count - 1) return;
        PathPriorityItems.Move(idx, idx + 1);
        RefreshPathPriorityMoveState();
    }

    private void RefreshShellStatus()
    {
        try
        {
            var installed = ShellIntegration.IsInstalled;
            if (installed)
            {
                var dynStatus = ShellIntegration.GetDynamicMenuStatus();
                ShellStatusText = dynStatus switch
                {
                    "active" => LocalizationManager.T("Settings_ContextMenu_StatusDynamicActive"),
                    "fallback" => LocalizationManager.T("Settings_ContextMenu_StatusDynamicFallback"),
                    _ => LocalizationManager.T("Settings_ContextMenu_StatusInstalled")
                };
            }
            else
            {
                ShellStatusText = LocalizationManager.T("Settings_ContextMenu_StatusNotInstalled");
            }
            IsShellInstalled = installed;
        }
        catch (Exception ex)
        {
            App.DebugLog($"RefreshShellStatus failed: {ex.Message}");
            ShellStatusText = ex.Message;
            IsShellInstalled = false;
        }
    }

    [RelayCommand]
    private async Task InstallShell()
    {
        try
        {
            ShellStatusText = LocalizationManager.T("Settings_ContextMenu_StatusChecking");
            Save();
            ShellIntegration.Install();          // Install 内部先做纯注册表清理，不重启资源管理器
            ShellIntegration.CheckComStatus();
            RefreshShellStatus();
            await AppMessageBox.Show(
                LocalizationManager.T("Settings_ContextMenu_InstalledMsg"),
                LocalizationManager.T("Settings_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.DebugLog($"InstallShell failed: {ex.Message}");
            ShellStatusText = string.Format(
                LocalizationManager.T("Settings_ContextMenu_InstallFailed"), ex.Message);
            await AppMessageBox.Show(
                string.Format(LocalizationManager.T("Settings_ContextMenu_InstallFailed"), ex.Message),
                LocalizationManager.T("Settings_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private async Task UninstallShell()
    {
        try
        {
            ShellStatusText = LocalizationManager.T("Settings_ContextMenu_StatusChecking");
            ShellIntegration.RemoveMenus();       // 设置页卸载：不重启资源管理器
            RefreshShellStatus();
            await AppMessageBox.Show(
                LocalizationManager.T("Settings_ContextMenu_UpdatedMsg"),
                LocalizationManager.T("Settings_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.DebugLog($"UninstallShell failed: {ex.Message}");
            ShellStatusText = string.Format(
                LocalizationManager.T("Settings_ContextMenu_UninstallFailed"), ex.Message);
            await AppMessageBox.Show(
                string.Format(LocalizationManager.T("Settings_ContextMenu_UninstallFailed"), ex.Message),
                LocalizationManager.T("Settings_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void ApplyShellChanges()
    {
        try
        {
            ShellStatusText = LocalizationManager.T("Settings_ContextMenu_StatusChecking");
            Save();
            ShellIntegration.Install();          // Install 内部先做纯注册表清理，不重启资源管理器
            ShellIntegration.CheckComStatus();
            RefreshShellStatus();
        }
        catch (Exception ex)
        {
            App.DebugLog($"ApplyShellChanges failed: {ex.Message}");
            ShellStatusText = string.Format(
                LocalizationManager.T("Settings_ContextMenu_InstallFailed"), ex.Message);
        }
    }

    [RelayCommand]
    private async Task BrowseSevenZip()
    {
        try
        {
            var ownerWindow = (global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            var path = await CustomFilePickerDialog.ShowOpenFileAsync(
                ownerWindow!,
                initialPath: string.IsNullOrEmpty(SevenZipPath) ? null : SevenZipPath,
                fileExtensions: ["*.dll"]);
            if (!string.IsNullOrEmpty(path))
            {
                SevenZipPath = path;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Settings] BrowseSevenZip failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private void OpenLogPrivacyHelp()
    {
        var dialog = new HelpDialog(
            LocalizationManager.T("Settings_Debug_LogPrivacyHelp_Title"),
            new MarkdownHelpContent(LocalizationManager.T("LogPrivacyHelp_Markdown")),
            LocalizationManager.T("Settings_Debug_LogPrivacyHelp_Close"))
        {
            Width = 520,
            Height = 500
        };
        dialog.Show();
    }

    /// <summary>
    /// 打开日志文件所在路径（Explorer 中选中日志文件），与 WPF 版行为一致。
    /// </summary>
    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            var logPath = LogFilePath;
            var dir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{logPath}\"",
                    UseShellExecute = true
                });
            }
        }
        catch (Exception logEx)
        {
            System.Diagnostics.Debug.WriteLine($"[Settings] OpenLogFolder failed: {logEx.Message}");
        }
    }

    [RelayCommand]
    private void CleanPreviewTemp()
    {
        try
        {
            var tempDir = Path.Combine(AppSettings.GetTempDir(), "Preview");
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
        catch
        {
            // Best-effort cleanup
        }
    }

    [RelayCommand]
    private void CleanAllTemp()
    {
        try
        {
            var tempDir = AppSettings.GetTempDir();
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
        catch
        {
            // Best-effort cleanup
        }
    }

    [RelayCommand]
    private void SelectAllAssoc()
    {
        SetAssocColumnState(enabled: true);
        PersistAssocCollections();
        RefreshAssocStatus();
    }

    [RelayCommand]
    private void DeselectAllAssoc()
    {
        SetAssocColumnState(enabled: false);
        PersistAssocCollections();
        RefreshAssocStatus();
    }

    /// <summary>表头「打开对话框筛选」全选。</summary>
    [RelayCommand]
    private void SelectAllOpenDialog()
    {
        SetOpenDialogColumnState(visible: true);
        PersistAssocCollections();
    }

    /// <summary>表头「打开对话框筛选」全不选。</summary>
    [RelayCommand]
    private void DeselectAllOpenDialog()
    {
        SetOpenDialogColumnState(visible: false);
        PersistAssocCollections();
    }

    /// <summary>整列切换「文件关联」勾选（批量，期间抑制逐项落盘）。</summary>
    private void SetAssocColumnState(bool enabled)
    {
        _suppressAssocPersist = true;
        try
        {
            foreach (var item in AssocItems) item.IsEnabled = enabled;
        }
        finally
        {
            _suppressAssocPersist = false;
        }
    }

    /// <summary>整列切换「打开对话框筛选」勾选（批量，期间抑制逐项落盘）。</summary>
    private void SetOpenDialogColumnState(bool visible)
    {
        _suppressAssocPersist = true;
        try
        {
            foreach (var item in AssocItems) item.IsOpenDialogVisible = visible;
        }
        finally
        {
            _suppressAssocPersist = false;
        }
    }

    [RelayCommand]
    private async Task AddCustomFormat(Window? owner)
    {
        var dialog = new AddCustomFormatDialog();
        if (owner != null) dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var result = await dialog.ShowDialog<bool?>((owner ?? (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null))!);
        if (result == true)
        {
            var newFmt = new FormatDefinitionViewModel
            {
                Id = $"Custom_{DateTime.Now:yyyyMMddHHmmss}",
                DisplayName = dialog.FormatName,
                Extensions = dialog.ExtensionsRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(e => e.StartsWith(".") ? e.ToLowerInvariant() : "." + e.ToLowerInvariant()).ToList(),
                MagicHex = string.IsNullOrWhiteSpace(dialog.MagicHex) ? null : dialog.MagicHex.Trim(),
                IsBuiltIn = false,
            };
            CustomFormats.Add(newFmt);
        }
    }

    public async void EditCustomFormat(FormatDefinitionViewModel fmt, Window? owner)
    {
        var dialog = new AddCustomFormatDialog();
        dialog.Title = LocalizationManager.T("Settings_FormatCatalog_EditTitle");
        dialog.SetExistingValues(fmt.DisplayName, fmt.Extensions, fmt.MagicHex);
        if (owner != null) dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var result = await dialog.ShowDialog<bool?>((owner ?? (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null))!);
        if (result == true)
        {
            fmt.DisplayName = dialog.FormatName;
            fmt.Extensions = dialog.ExtensionsRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(e => e.StartsWith(".") ? e.ToLowerInvariant() : "." + e.ToLowerInvariant()).ToList();
            fmt.MagicHex = string.IsNullOrWhiteSpace(dialog.MagicHex) ? null : dialog.MagicHex.Trim();
        }
    }

    public void DeleteCustomFormat(FormatDefinitionViewModel fmt)
    {
        CustomFormats.Remove(fmt);
    }

    [RelayCommand]
    private async Task AddRule(Window? owner)
    {
        var dialog = new EditAdaptiveRuleDialog();
        // 合并内置 + 自定义格式，传给对话框
        var allFormats = FormatCatalog.GetAll().Concat(CustomFormats.Select(f => f.ToFormatDefinition())).ToList();
        dialog.PopulateFormats(allFormats);
        if (owner != null) dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var result = await dialog.ShowDialog<bool?>((owner ?? (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null))!);
        if (result == true)
        {
            AdaptiveOverrides.Add(new AdaptiveOverrideRuleViewModel
            {
                // 新增规则的名字一定是用户自己敲的 → 不带 NameKey（不参与语言切换）
                Name = dialog.RuleName,
                NameKey = null,
                Level = dialog.SelectedLevel,
                FormatIds = dialog.SelectedFormatIds,
                Enabled = true,
                IsMultiThreadedEnabled = MultiThreadedCompression,
            });
        }
    }

    public async void EditRule(AdaptiveOverrideRuleViewModel rule, Window? owner)
    {
        var dialog = new EditAdaptiveRuleDialog();
        var allFormats = FormatCatalog.GetAll().Concat(CustomFormats.Select(f => f.ToFormatDefinition())).ToList();
        dialog.PopulateFormats(allFormats, rule.FormatIds);
        // 传**当前显示文本**：用户没改名就直接点确定时，NameKey 必须保留，
        // 否则出厂规则会被固化成一个语言的名字，之后切语言不再跟着变。
        dialog.SetExistingValues(rule.DisplayName, rule.Level, rule.FormatIds);
        if (owner != null) dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var result = await dialog.ShowDialog<bool?>((owner ?? (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null))!);
        if (result == true)
        {
            if (dialog.NameChanged)
            {
                rule.NameKey = null;
                rule.Name = dialog.RuleName;
            }
            // 未改名：Name/NameKey 原样保留，继续跟随界面语言
            rule.Level = dialog.SelectedLevel;
            rule.FormatIds = dialog.SelectedFormatIds;
        }
    }

    public void DeleteRule(AdaptiveOverrideRuleViewModel rule)
    {
        AdaptiveOverrides.Remove(rule);
    }

    /// <summary>
    /// 「恢复默认」：把规则列表整体重建为出厂六类规则（含 <c>NameKey</c>），
    /// 用户自建规则会被清掉，故先确认。
    /// 2026-11-23 修正：此前实现只是把现有规则的 <c>Enabled</c> 全设成 false，按钮名不副实。
    /// </summary>
    [RelayCommand]
    private async Task ResetDefaults(Window? owner)
    {
        var confirmed = await AppMessageBox.Show(
            LocalizationManager.T("Settings_AdaptiveOverrides_ResetDefaultsConfirm"),
            LocalizationManager.T("Settings_AdaptiveOverrides_ResetDefaults"),
            MessageBoxButton.YesNo, MessageBoxImage.Question,
            owner ?? (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null));
        if (confirmed != MessageBoxResult.Yes) return;

        RestoreFactoryRules();
    }

    /// <summary>
    /// 把规则列表重建为出厂六类规则（含 <c>NameKey</c>），清掉用户自建规则。
    /// 与确认框分离，便于单测直接验证重建结果。
    /// </summary>
    internal void RestoreFactoryRules()
    {
        AdaptiveOverrides.Clear();
        foreach (var rule in AppSettings.GetDefaultAdaptiveOverrides())
        {
            AdaptiveOverrides.Add(new AdaptiveOverrideRuleViewModel
            {
                Name = rule.Name,
                NameKey = rule.NameKey,
                FormatIds = rule.FormatIds,
                Level = rule.Level,
                Enabled = rule.Enabled,
                CustomLevel = rule.CustomLevel,
                IsMultiThreadedEnabled = MultiThreadedCompression,
            });
        }
    }

    /// <summary>
    /// 把下拉里的枚举名解析回 <see cref="RootDirectoryMode"/>。空白 / 无法识别一律沿用
    /// <paramref name="fallback"/>（正常情况是当前设置值），保证「下拉异常不会悄悄改设置」。
    /// </summary>
    private static RootDirectoryMode ParseRootMode(string? value, RootDirectoryMode fallback)
        => Enum.TryParse<RootDirectoryMode>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : fallback;
}

public record Option(string Display, string Value);

/// <summary>
/// 格式定义 ViewModel — 用于设置窗口中格式目录的展示。
/// </summary>
public partial class FormatDefinitionViewModel : ObservableObject
{
    [ObservableProperty] private string _id = "";
    [ObservableProperty] private string _displayName = "";
    [ObservableProperty] private List<string> _extensions = new();
    [ObservableProperty] private string? _magicHex;
    [ObservableProperty] private bool _isBuiltIn = true;

    public string ExtensionsDisplay => string.Join(" ", Extensions.Select(e => e));
    /// <summary>魔数 hex 显示（Phase 2 / Task 11：魔数检测落地后恢复显示）。</summary>
    public string MagicHexDisplay => string.IsNullOrEmpty(MagicHex) ? "" : $"[{MagicHex}]";

    /// <summary>编辑按钮提示（规则 13：走本地化，不在 XAML 里写死）。</summary>
    public string FormatEditTooltipText => LocalizationManager.T("Settings_FormatCatalog_EditTooltip");

    /// <summary>删除按钮提示。</summary>
    public string FormatDeleteTooltipText => LocalizationManager.T("Settings_FormatCatalog_DeleteTooltip");

    /// <summary>语言切换后刷新本地化的按钮提示。</summary>
    public void NotifyLocalizedTexts()
    {
        OnPropertyChanged(nameof(FormatEditTooltipText));
        OnPropertyChanged(nameof(FormatDeleteTooltipText));
    }

    /// <summary>将 ViewModel 转换为 FormatDefinition 模型，用于持久化保存。</summary>
    public FormatDefinition ToFormatDefinition() => new()
    {
        Id = Id,
        DisplayName = DisplayName,
        Extensions = Extensions?.ToList() ?? new(),
        MagicHex = MagicHex,
        IsBuiltIn = IsBuiltIn,
    };
}

/// <summary>
/// 自适应覆盖规则 ViewModel — 用于设置窗口中规则列表的展示和编辑。
/// </summary>
public partial class AdaptiveOverrideRuleViewModel : ObservableObject
{
    [ObservableProperty] private string _name = "";

    /// <summary>
    /// 出厂默认规则的内置名 i18n 键；非空时 <see cref="DisplayName"/> 用它、忽略 <see cref="Name"/>。
    /// 用户把名字改成自己的文本时清空（见 <c>EditAdaptiveRuleDialog</c> 的改名判定）。
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private string? _nameKey;

    [ObservableProperty] private bool _enabled = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelDisplay))]
    [NotifyPropertyChangedFor(nameof(FormatIdsDisplay))]
    private AdaptiveLevel _level = AdaptiveLevel.Store;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelDisplay))]
    private int? _customLevel;

    /// <summary>
    /// 列表里显示的名字：出厂规则跟随界面语言（取 <see cref="NameKey"/> 的文案），
    /// 用户规则显示自己写的 <see cref="Name"/>。切语言时由设置页 VM 逐个通知刷新。
    /// </summary>
    public string DisplayName => string.IsNullOrEmpty(NameKey) ? Name : LocalizationManager.T(NameKey);

    /// <summary>语言切换后刷新本行的全部本地化文本（<see cref="LocalizationManager.T"/> 不是绑定属性）。</summary>
    public void NotifyDisplayName()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(EditTooltipText));
        OnPropertyChanged(nameof(DeleteTooltipText));
    }

    /// <summary>编辑按钮提示（规则 13：走本地化，不在 XAML 里写死）。</summary>
    public string EditTooltipText => LocalizationManager.T("Settings_AdaptiveRules_EditTooltip");

    /// <summary>删除按钮提示。</summary>
    public string DeleteTooltipText => LocalizationManager.T("Settings_AdaptiveRules_DeleteTooltip");

    partial void OnNameChanged(string value) => OnPropertyChanged(nameof(DisplayName));

    /// <summary>格式 ID 列表（逗号分隔显示）。</summary>
    public string FormatIdsDisplay => string.Join(", ", FormatIds);

    public List<string> FormatIds { get; set; } = new();

    partial void OnLevelChanged(AdaptiveLevel value)
    {
        OnPropertyChanged(nameof(LevelDisplay));
        OnPropertyChanged(nameof(ShowMtIneffectiveBadge));
    }

    partial void OnCustomLevelChanged(int? value)
    {
        OnPropertyChanged(nameof(LevelDisplay));
        OnPropertyChanged(nameof(ShowMtIneffectiveBadge));
    }

    /// <summary>多线程压缩是否开启（由设置页 VM 注入并随开关实时刷新；仅影响提示标记，不改行为）。</summary>
    [ObservableProperty] private bool _isMultiThreadedEnabled;

    partial void OnIsMultiThreadedEnabledChanged(bool value)
        => OnPropertyChanged(nameof(ShowMtIneffectiveBadge));

    /// <summary>是否显示「多线程下不生效」标记：多线程开启且规则级别不是「仅存储」。</summary>
    public bool ShowMtIneffectiveBadge => IsMultiThreadedEnabled && Level != AdaptiveLevel.Store;

    /// <summary>「多线程下不生效」标记文案。</summary>
    public string MtIneffectiveBadgeText => LocalizationManager.T("Settings_AdaptiveOverrides_MtIneffectiveBadge");

    public string LevelDisplay => Level switch
    {
        AdaptiveLevel.Store => LocalizationManager.T("Settings_AdaptiveRuleLevel_Store"),
        AdaptiveLevel.Fast => LocalizationManager.T("Settings_AdaptiveRuleLevel_Fast"),
        AdaptiveLevel.Normal => LocalizationManager.T("Settings_AdaptiveRuleLevel_Normal"),
        AdaptiveLevel.Max => LocalizationManager.T("Settings_AdaptiveRuleLevel_Max"),
        AdaptiveLevel.Global => LocalizationManager.T("Settings_AdaptiveRuleLevel_Global"),
        AdaptiveLevel.GlobalPlusOne => LocalizationManager.T("Settings_AdaptiveRuleLevel_GlobalPlusOne"),
        AdaptiveLevel.GlobalMinusOne => LocalizationManager.T("Settings_AdaptiveRuleLevel_GlobalMinusOne"),
        AdaptiveLevel.Custom => string.Format(
            LocalizationManager.T("Settings_AdaptiveRuleLevel_Custom"), CustomLevel),
        _ => LocalizationManager.T("Settings_AdaptiveRuleLevel_Unknown")
    };
}
