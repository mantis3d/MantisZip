using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HarfBuzzSharp;
using MantisZip.Core.Utils;
using SkiaSharp;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using ClosedXML.Excel;
using System.IO.Compression;
using System.Xml.Linq;
using Markdig;
using ReverseMarkdown;
using Microsoft.Data.Sqlite;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Rendering.Skia;
using Avalonia.Styling;

namespace MantisZip.UI.Avalonia.ViewModels;

/// <summary>编码下拉选项：Key 为 .NET 编码名或 "auto"/"system", DisplayName 为本地化显示名。</summary>
public sealed record EncodingOption(string Key, string DisplayName);

public partial class PreviewViewModel : ObservableObject
{
    /// <summary>本地化字符串字典，XAML 通过 {Binding LocalizedStrings[Key]} 访问。</summary>
    public Dictionary<string, string> LocalizedStrings { get; } = new();

    /// <summary>
    /// 由 MainWindowViewModel 设置的密码对话框回调。参数为压缩包路径，返回 <see cref="PasswordDialogResponse"/> 或取消时返回 null。
    /// 用于预览面板的"输入密码"按钮。
    /// </summary>
    public Func<string, Task<PasswordDialogResponse?>>? ShowPasswordDialog { get; set; }

    /// <summary>
    /// 密码输入成功后回调，通知 MainWindowViewModel 重新触发 ShowPreviewAsync。
    /// </summary>
    public Action? PasswordEntered { get; set; }

    /// <summary>
    /// 由 MainWindowViewModel 设置，用于密码持久化（保存到密码库）。
    /// </summary>
    public PasswordService? PasswordService { get; set; }

    [ObservableProperty]
    private PreviewType _previewType = PreviewType.None;

    [ObservableProperty]
    private string _textContent = string.Empty;

    [ObservableProperty]
    private string _headerText = string.Empty;

    [ObservableProperty]
    private bool _isPreviewVisible;

    [ObservableProperty]
    private ObservableCollection<FormatMetadataItem> _formatMetadata = [];

    [ObservableProperty]
    private string _htmlWebViewUri = string.Empty;

    [ObservableProperty]
    private bool _isWebViewVisible;

    [ObservableProperty]
    private bool _isFallbackActive;

    [ObservableProperty]
    private bool _isHtmlSourceVisible;

    [ObservableProperty]
    private string _htmlSourceContent = string.Empty;

    [ObservableProperty]
    private bool _isHtmlSourceMode;

    private string? _currentHtmlTempPath;

    // ── 编码选择器状态 ──

    private byte[]? _textPreviewBytes;                 // 当前文本类预览的原始字节缓存
    private string? _currentEncodingKey;               // 当前生效：null=未初始化, "auto", "system", 或具体编码名
    private string? _currentDetectedEncodingName;      // auto 模式下 Ude 检测结果（如 "GB18030"）

    /// <summary>编码下拉数据源（首项为自动检测，语言切换后重建 DisplayName）。</summary>
    public IReadOnlyList<EncodingOption> EncodingOptions { get; private set; } = BuildEncodingOptions();

    [ObservableProperty]
    private EncodingOption? _selectedEncoding;

    /// <summary>文本 / Markdown / HTML / CSV 预览显示编码选择器。</summary>
    public bool HasEncodingSelector =>
        PreviewType is PreviewType.Text or PreviewType.Markdown or PreviewType.Html or PreviewType.Csv;

    /// <summary>auto 模式下实际检测到的编码名（供 UI 显示「自动检测: GBK」）。</summary>
    public string? CurrentDetectedEncodingName => _currentDetectedEncodingName;

    /// <summary>是否有检测到的编码名（供 XAML IsVisible 绑定，null→Collapsed）。</summary>
    public bool HasDetectedEncoding => _currentDetectedEncodingName != null;

    /// <summary>格式化后的检测编码显示文本（如「检测到: GBK」）。</summary>
    public string DetectedEncodingDisplay =>
        string.IsNullOrEmpty(_currentDetectedEncodingName)
            ? string.Empty
            : string.Format(LocalizationManager.T("Preview_Encoding_Detected"), _currentDetectedEncodingName);

    /// <summary>构建编码下拉选项。首项为自动检测；其余为常用单字节/中文字符编码。</summary>
    private static List<EncodingOption> BuildEncodingOptions()
    {
        var list = new List<EncodingOption>
        {
            new("auto", LocalizationManager.T("Preview_Encoding_Auto")),
            new("utf-8", "UTF-8"),
            new("utf-16", "UTF-16 LE"),
            new("gbk", "GBK (936)"),
            new("gb18030", "GB18030 (54936)"),
            new("big5", "Big5 (950)"),
            new("shift-jis", "Shift-JIS (932)"),
            new("euc-kr", "EUC-KR (949)"),
        };
        int ansiCp = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        list.Add(new("system", LocalizationManager.T("Preview_Encoding_SystemAnsi", ansiCp)));
        return list;
    }

    /// <summary>语言切换后重建编码下拉 DisplayName，保持当前选中项不变。</summary>
    private void RefreshEncodingOptions()
    {
        var prevKey = _currentEncodingKey;
        EncodingOptions = BuildEncodingOptions();
        OnPropertyChanged(nameof(EncodingOptions));
        // 恢复之前选中的编码（直接赋值字段，避免触发 OnSelectedEncodingChanged 的持久化/解码副作用）
        // MVVMTK0034 抑制：刻意直接写字段（绕过生成属性，避免触发解码副作用），随后手动通知
#pragma warning disable MVVMTK0034
        _selectedEncoding = EncodingOptions.FirstOrDefault(o => o.Key == (prevKey ?? "auto"));
#pragma warning restore MVVMTK0034
        OnPropertyChanged(nameof(SelectedEncoding));
    }

    private void CleanupHtmlTempFile()
    {
        if (!string.IsNullOrEmpty(_currentHtmlTempPath) && File.Exists(_currentHtmlTempPath))
        {
            try { File.Delete(_currentHtmlTempPath); } catch { }
            _currentHtmlTempPath = null;
        }
    }

    public PreviewViewModel()
    {
        // 启动打点专项：预览 VM 构造成本（含 AppSettings.Load 第二次读盘）
        Services.StartupTimer.Mark("Preview.VM.Ctor.Enter");
        MetadataSettingsManager.SettingsChanged += OnMetadataSettingsChanged;
        LocalizationManager.CultureChanged += OnCultureChanged;
        UpdateLocalizedStrings();
        var savedEncodingKey = AppSettings.Load().TextEncodingPreference;
        SelectedEncoding = EncodingOptions.FirstOrDefault(o => o.Key == savedEncodingKey)
                           ?? EncodingOptions.FirstOrDefault(o => o.Key == "auto");
        Services.StartupTimer.Mark("Preview.VM.Ctor.Exit");
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        UpdateLocalizedStrings();
        RefreshEncodingOptions();

        // 闸门提示文案是 ShowGif 时一次性算好的，切换语言需重算（否则停留在旧语言）
        if (IsAnimationFrameLimited && _limitedTotalFrameCount.HasValue)
            AnimationFrameLimitNotice = LocalizationManager.T("Preview_AnimationFrameLimited", _limitedTotalFrameCount.Value);
    }

    private void UpdateLocalizedStrings()
    {
        LocalizedStrings["Preview_Ligature"] = LocalizationManager.T("Preview_Ligature");
        LocalizedStrings["Preview_FileListLabel"] = LocalizationManager.T("Preview_FileListLabel");
        LocalizedStrings["Preview_OutlineLabel"] = LocalizationManager.T("Preview_OutlineLabel");
        LocalizedStrings["Preview_Tooltip_ZoomOut"] = LocalizationManager.T("Preview_Tooltip_ZoomOut");
        LocalizedStrings["Preview_Tooltip_ZoomIn"] = LocalizationManager.T("Preview_Tooltip_ZoomIn");
        LocalizedStrings["Preview_Tooltip_ZoomFit"] = LocalizationManager.T("Preview_Tooltip_ZoomFit");
        LocalizedStrings["Preview_Tooltip_FontDecrease"] = LocalizationManager.T("Preview_Tooltip_FontDecrease");
        LocalizedStrings["Preview_Tooltip_FontIncrease"] = LocalizationManager.T("Preview_Tooltip_FontIncrease");
        LocalizedStrings["Preview_Tooltip_GifPrev"] = LocalizationManager.T("Preview_Tooltip_GifPrev");
        LocalizedStrings["Preview_Tooltip_GifPlayPause"] = LocalizationManager.T("Preview_Tooltip_GifPlayPause");
        LocalizedStrings["Preview_Tooltip_GifNext"] = LocalizationManager.T("Preview_Tooltip_GifNext");
        LocalizedStrings["Preview_Tooltip_TransparencyBg"] = LocalizationManager.T("Preview_Tooltip_TransparencyBg");
        LocalizedStrings["Preview_Tooltip_FlattenAlpha"] = LocalizationManager.T("Preview_Tooltip_FlattenAlpha");
        LocalizedStrings["Preview_Tooltip_IcoFlattenAlpha"] = LocalizationManager.T("Preview_Tooltip_IcoFlattenAlpha");
        LocalizedStrings["Preview_Tooltip_PptxPrev"] = LocalizationManager.T("Preview_Tooltip_PptxPrev");
        LocalizedStrings["Preview_Tooltip_PptxNext"] = LocalizationManager.T("Preview_Tooltip_PptxNext");
        LocalizedStrings["Preview_Tooltip_PdfPrev"] = LocalizationManager.T("Preview_Tooltip_PdfPrev");
        LocalizedStrings["Preview_Tooltip_PdfNext"] = LocalizationManager.T("Preview_Tooltip_PdfNext");
        LocalizedStrings["Preview_Encoding_Auto"] = LocalizationManager.T("Preview_Encoding_Auto");
        LocalizedStrings["Preview_Encoding_SystemAnsi"] = LocalizationManager.T("Preview_Encoding_SystemAnsi",
            System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        LocalizedStrings["Preview_Encoding_Detected"] = LocalizationManager.T("Preview_Encoding_Detected");
        LocalizedStrings["Preview_Tooltip_Encoding"] = LocalizationManager.T("Preview_Tooltip_Encoding");
        LocalizedStrings["Extract_UnlockButton"] = LocalizationManager.T("Extract_UnlockButton");
        LocalizedStrings["Preview_HtmlSourceToggle"] = LocalizationManager.T("Preview_HtmlSourceToggle");
        OnPropertyChanged(nameof(LocalizedStrings));
        OnPropertyChanged(nameof(LoadingFileDisplay));
    }

    private void OnMetadataSettingsChanged()
    {
        OnPropertyChanged(nameof(FieldOrientation));
    }

    // ── 元数据系统属性（通用信息 / 格式信息分离） ──

    /// <summary>通用文件信息（Phase 1，格式检测前设置）。</summary>
    [ObservableProperty]
    private ObservableCollection<MetadataSection> _commonSections = [];

    /// <summary>格式特有信息（Phase 2，格式检测后设置）。</summary>
    [ObservableProperty]
    private ObservableCollection<MetadataSection> _formatSections = [];

    /// <summary>格式信息正在提取中（Phase 1 → Phase 2 之间为 true）。</summary>
    [ObservableProperty]
    private bool _isFormatPending;

    partial void OnIsFormatPendingChanged(bool value) => OnPropertyChanged(nameof(IsFormatEmpty));

    /// <summary>是否有格式信息可显示。</summary>
    [ObservableProperty]
    private bool _hasFormatSections;

    partial void OnHasFormatSectionsChanged(bool value) => OnPropertyChanged(nameof(IsFormatEmpty));

    /// <summary>无格式信息且不在加载中（显示空提示）。</summary>
    public bool IsFormatEmpty => !IsFormatPending && !HasFormatSections;

    /// <summary>信息面板字段显示方向，从 MetadataPanelSettings 读取。</summary>
    public global::Avalonia.Layout.Orientation FieldOrientation =>
        MetadataSettingsManager.Load().FieldLayoutMode == "horizontal"
            ? global::Avalonia.Layout.Orientation.Horizontal
            : global::Avalonia.Layout.Orientation.Vertical;

    /// <summary>文件列表顶部的元数据项（来自 common + format）。</summary>
    [ObservableProperty]
    private ObservableCollection<InfoPanelRow> _contentTopItems = [];

    [ObservableProperty]
    private bool _isContentTopVisible;

    /// <summary>Phase 1 保存的通用字段值，供 Phase 2 ShowXxx 合并用。</summary>
    internal Dictionary<string, string?>? CurrentCommonValues { get; set; }

    /// <summary>打开设置窗口到元数据面板标签页，由 View 注入。</summary>
    public Func<Task>? OpenSettingsToMetadataTab { get; set; }

    /// <summary>元数据面板设置按钮的提示文字。</summary>
    public string MetadataSettingsTooltip => LocalizationManager.T("Metadata_Panel_SettingsTooltip");

    [ObservableProperty]
    private string _previewHeaderText = string.Empty;

    // FontFamily 手动实现，不使用 [ObservableProperty]（源生成器对 Avalonia.Media 命名空间有已知问题）
    private global::Avalonia.Media.FontFamily _fontFamily = global::Avalonia.Media.FontFamily.Default;

    public global::Avalonia.Media.FontFamily FontFamily
    {
        get => _fontFamily;
        set => SetProperty(ref _fontFamily, value);
    }

    /// <summary>
    /// 文本预览的字体，独立于 FontFamily（后者是框架继承属性，会被传播到子控件）。
    /// 只绑到文本预览 TextBox，不影响界面其他部分。
    /// </summary>
    private global::Avalonia.Media.FontFamily _textPreviewFontFamily = global::Avalonia.Media.FontFamily.Default;

    public global::Avalonia.Media.FontFamily TextPreviewFontFamily
    {
        get => _textPreviewFontFamily;
        set => SetProperty(ref _textPreviewFontFamily, value);
    }

    // ── ICO Gallery ──

    /// <summary>ICO 画廊的帧列表。</summary>
    public ObservableCollection<IcoFrame> IcoFrames { get; } = [];

    /// <summary>
    /// Markdown 预览控件树（由 MarkdownPreviewBuilder 生成）。
    /// </summary>
    private Panel? _markdownPreviewPanel;
    public Panel? MarkdownPreviewPanel
    {
        get => _markdownPreviewPanel;
        set => SetProperty(ref _markdownPreviewPanel, value);
    }

    /// <summary>原始帧（保留 Alpha），用于去透明还原。</summary>
    internal List<IcoFrame>? IcoOriginalFrames { get; set; }

    /// <summary>当前是否压平 Alpha（显示 RGB 原始颜色）。</summary>
    [ObservableProperty]
    private bool _icoFlattenAlpha;

    /// <summary>
    /// 字体预览的自动换行宽度。由 PreviewPanel 代码后置根据 ScrollViewer 实际宽度设置。
    /// </summary>
    public double FontPreviewWrapWidth { get; set; } = 700;

    // ── Toolbar ──

    [ObservableProperty]
    private bool _isToolbarVisible;

    [ObservableProperty]
    private double _zoomLevel = 1.0;

    /// <summary>
    /// 缩放后的图像逻辑尺寸，用于绑定 Image 的 Width/Height
    /// （替代 ScaleTransform，使 ScrollViewer 正确计算滚动区域）。
    /// </summary>
    public double ScaledWidth => Math.Max(1, ImageWidth * ZoomLevel);
    public double ScaledHeight => Math.Max(1, ImageHeight * ZoomLevel);

    [ObservableProperty]
    private int _fontSize = 13;

    // ── Loading state ──

    [ObservableProperty]
    private bool _isLoadingPreview;

    [ObservableProperty]
    private string _loadingFileName = string.Empty;

    /// <summary>加载中提示文案（本地化，含文件名）。</summary>
    public string LoadingFileDisplay =>
        string.IsNullOrEmpty(LoadingFileName)
            ? string.Empty
            : LocalizationManager.T("Preview_LoadingFile", LoadingFileName);

    partial void OnLoadingFileNameChanged(string value) =>
        OnPropertyChanged(nameof(LoadingFileDisplay));

    public bool HasZoomControls => PreviewCapabilities.For(PreviewType).HasFlag(PreviewCapability.Zoom);
    public bool HasFontSizeControls => PreviewType == PreviewType.Text || (PreviewType == PreviewType.Html && IsFallbackActive);

    // Computed visibility per preview type
    public bool IsTextVisible => PreviewType == PreviewType.Text;
    public bool IsCsvVisible => PreviewType == PreviewType.Csv;
    public bool IsPeVisible => PreviewType == PreviewType.Pe;
    public bool IsUnsupportedVisible => PreviewType == PreviewType.Unsupported || PreviewType == PreviewType.None;
    public bool IsNeedsPasswordVisible => PreviewType == PreviewType.NeedsPassword;

    public bool IsImageVisible => PreviewType == PreviewType.Image;
    public bool IsAnimatedImageVisible => PreviewType == PreviewType.AnimatedImage;
    public bool IsSvgVisible => PreviewType == PreviewType.Svg;
    public bool IsFontVisible => PreviewType == PreviewType.Font;
    public bool IsAudioVisible => PreviewType == PreviewType.Audio;
    public bool IsSqliteVisible => PreviewType == PreviewType.Sqlite;
    public bool IsIsoVisible => PreviewType == PreviewType.Iso;
    public bool IsTorrentVisible => PreviewType == PreviewType.Torrent;
    public bool IsOfficeVisible => PreviewType == PreviewType.Office;
    public bool IsDocxVisible => PreviewType == PreviewType.Docx;
    public bool IsXlsxVisible => PreviewType == PreviewType.Xlsx;
    public bool IsPptxVisible => PreviewType == PreviewType.Pptx;
    public bool IsVideoVisible => PreviewType == PreviewType.Video;
    public bool IsHtmlVisible => PreviewType == PreviewType.Html && !IsWebViewVisible;
    public bool IsWebViewHtmlVisible => PreviewType == PreviewType.Html && IsWebViewVisible && !IsHtmlSourceMode;
    /// <summary>HTML 预览处于激活状态（WebView 或降级模式均可），用于工具栏按钮可见性。</summary>
    public bool IsHtmlPreviewActive => PreviewType == PreviewType.Html && (IsWebViewVisible || IsFallbackActive);
    /// <summary>Markdown 预览处于激活状态，用于工具栏源码切换按钮可见性。</summary>
    public bool IsMarkdownPreviewActive => PreviewType == PreviewType.Markdown;
    /// <summary>HTML 或 Markdown 预览处于激活状态，用于源码/渲染切换按钮可见性。</summary>
    public bool IsSourcePreviewActive => IsHtmlPreviewActive || IsMarkdownPreviewActive;
    public bool IsMarkdownVisible => PreviewType == PreviewType.Markdown;
    public bool IsMarkdownOrHtmlVisible => !IsHtmlSourceMode && (PreviewType == PreviewType.Markdown || (PreviewType == PreviewType.Html && !IsWebViewVisible));
    public bool IsPdfVisible => PreviewType == PreviewType.Pdf;
    public bool HasPdfNavigation => IsPdfVisible && _pdfTotalPages > 1;
    public bool IsIcoGalleryVisible => PreviewType == PreviewType.IcoGallery;
    public bool HasDocxOutline => DocxOutline.Count > 0;

    partial void OnPreviewTypeChanged(PreviewType value)
    {
        // 离开音频预览时释放内嵌封面位图与回退文本，避免大封面常驻内存。
        // 注意：进入 Audio 时不清空——ShowAudio 会在解码封面前自行清空。
        if (value != PreviewType.Audio)
        {
            AudioCoverImage = null;
            AudioFallbackText = string.Empty;
        }

        // 离开字体预览时取消主题切换订阅
        if (value != PreviewType.Font)
            UnsubscribeThemeChanged();

        OnPropertyChanged(nameof(IsTextVisible));
        OnPropertyChanged(nameof(IsCsvVisible));
        OnPropertyChanged(nameof(IsPeVisible));
        OnPropertyChanged(nameof(IsImageVisible));
        OnPropertyChanged(nameof(IsAnimatedImageVisible));
        OnPropertyChanged(nameof(IsSvgVisible));
        OnPropertyChanged(nameof(IsFontVisible));
        OnPropertyChanged(nameof(IsAudioVisible));
        OnPropertyChanged(nameof(IsSqliteVisible));
        OnPropertyChanged(nameof(IsIsoVisible));
        OnPropertyChanged(nameof(IsTorrentVisible));
        OnPropertyChanged(nameof(IsOfficeVisible));
        OnPropertyChanged(nameof(IsDocxVisible));
        OnPropertyChanged(nameof(IsXlsxVisible));
        OnPropertyChanged(nameof(IsPptxVisible));
        OnPropertyChanged(nameof(HasDocxOutline));
        OnPropertyChanged(nameof(HasPptxNavigation));
        OnPropertyChanged(nameof(PptxPageInfo));
        OnPropertyChanged(nameof(IsVideoVisible));
        OnPropertyChanged(nameof(IsUnsupportedVisible));
        OnPropertyChanged(nameof(IsNeedsPasswordVisible));
        OnPropertyChanged(nameof(HasZoomControls));
        OnPropertyChanged(nameof(HasFontSizeControls));
        OnPropertyChanged(nameof(HasAnimationControls));
        OnPropertyChanged(nameof(HasTransparencyControls));
        OnPropertyChanged(nameof(HasFlattenAlphaControls));
        OnPropertyChanged(nameof(HasLigatureControls));
        OnPropertyChanged(nameof(IsHtmlVisible));
        OnPropertyChanged(nameof(IsHtmlPreviewActive));
        OnPropertyChanged(nameof(IsMarkdownPreviewActive));
        OnPropertyChanged(nameof(IsSourcePreviewActive));
        OnPropertyChanged(nameof(IsWebViewHtmlVisible));
        OnPropertyChanged(nameof(IsMarkdownVisible));
        OnPropertyChanged(nameof(IsMarkdownOrHtmlVisible));
        OnPropertyChanged(nameof(IsPdfVisible));
        OnPropertyChanged(nameof(HasPdfNavigation));
        OnPropertyChanged(nameof(IsIcoGalleryVisible));
        OnPropertyChanged(nameof(IsFontTextFallbackVisible));
        OnPropertyChanged(nameof(HasEncodingSelector));

        // Auto-dismiss loading overlay when switching to actual preview content.
        // PreviewType.None is set by ShowLoading() — keep the overlay visible.
        // All other PreviewType values represent actual content — hide the overlay.
        if (value != PreviewType.None)
            IsLoadingPreview = false;
    }

    partial void OnIsWebViewVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(IsHtmlVisible));
        OnPropertyChanged(nameof(IsWebViewHtmlVisible));
        OnPropertyChanged(nameof(IsMarkdownOrHtmlVisible));
        OnPropertyChanged(nameof(HasFontSizeControls));
        OnPropertyChanged(nameof(IsHtmlPreviewActive));
    }

    partial void OnIsHtmlSourceModeChanged(bool value)
    {
        // 源码模式：隐藏渲染内容，显示源码 TextBox；渲染模式反之
        IsHtmlSourceVisible = value;
        OnPropertyChanged(nameof(IsWebViewHtmlVisible));
        OnPropertyChanged(nameof(IsMarkdownOrHtmlVisible));
    }

    partial void OnIsFallbackActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(IsHtmlPreviewActive));
        OnPropertyChanged(nameof(HasFontSizeControls));
    }

    partial void OnZoomLevelChanged(double value)
    {
        OnPropertyChanged(nameof(ScaledWidth));
        OnPropertyChanged(nameof(ScaledHeight));
    }

    partial void OnImageWidthChanged(int value)
    {
        OnPropertyChanged(nameof(ScaledWidth));
    }

    partial void OnImageHeightChanged(int value)
    {
        OnPropertyChanged(nameof(ScaledHeight));
    }

    partial void OnPreviewImageChanged(global::Avalonia.Media.Imaging.Bitmap? value)
    {
        OnPropertyChanged(nameof(IsFontTextFallbackVisible));
    }

    // ── CSV ──

    // DataView 实现了 IEnumerable，可绑定到 ItemsControl
    private DataTable? _csvDataTable;
    /// <summary>供代码后置访问原始 DataTable 以设置 DataGrid 列。</summary>
    public DataTable? CsvDataTable => _csvDataTable;

    [ObservableProperty]
    private System.Data.DataView? _csvData;

    private bool EnterPasswordCommandCanExecute() => ShowPasswordDialog != null && CurrentPreviewFilePath != null && IsNeedsPasswordVisible;

    // ── PE ──

    [ObservableProperty]
    private string _peTitle = string.Empty;

    // ── Image ──

    [ObservableProperty]
    private global::Avalonia.Media.Imaging.Bitmap? _previewImage;

    [ObservableProperty]
    private int _imageWidth;

    [ObservableProperty]
    private int _imageHeight;

    /// <summary>
    /// 预览视口大小（由 PreviewPanel 代码后置在布局变化时更新）。
    /// 用于 ZoomFit 和初始缩放计算，替代硬编码的 600×500。
    /// </summary>
    internal double ViewportWidth { get; set; } = 800;
    internal double ViewportHeight { get; set; } = 600;

    // ── Audio cover ──

    /// <summary>
    /// 音频内嵌封面位图（MP3 APIC / FLAC PICTURE 帧解码）。
    /// 对齐 _previewImage 的声明风格：global:: 前缀规避 Avalonia 命名空间源码生成器问题。
    /// </summary>
    [ObservableProperty]
    private global::Avalonia.Media.Imaging.Bitmap? _audioCoverImage;

    /// <summary>是否存在内嵌封面（供界面显隐，计算属性）。</summary>
    public bool HasAudioCover => AudioCoverImage != null;

    /// <summary>无内嵌封面时的回退文本（标题 + 歌手），无内容时为空串。</summary>
    [ObservableProperty]
    private string _audioFallbackText = string.Empty;

    /// <summary>是否存在回退文本（供界面显隐，计算属性）。</summary>
    public bool HasAudioFallback => !string.IsNullOrEmpty(AudioFallbackText);

    partial void OnAudioCoverImageChanged(global::Avalonia.Media.Imaging.Bitmap? value)
    {
        OnPropertyChanged(nameof(HasAudioCover));
    }

    partial void OnAudioFallbackTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasAudioFallback));
    }

    // ── Torrent ──

    [ObservableProperty]
    private ObservableCollection<TorrentTreeNode> _torrentTreeRoots = [];

    // ── SQLite ──

    [ObservableProperty]
    private System.Data.DataView? _sqliteTableData;

    [ObservableProperty]
    private ObservableCollection<string> _sqliteTableNames = [];

    [ObservableProperty]
    private int _selectedTableIndex;

    private string? _lastPreviewFilePath;
    private System.Data.DataTable? _currentSqliteTable;
    /// <summary>供代码后置访问原始 DataTable 以设置 DataGrid 列。</summary>
    public System.Data.DataTable? CurrentSqliteTable => _currentSqliteTable;

    /// <summary>当前正在预览的压缩包文件完整路径。</summary>
    public string? CurrentPreviewFilePath
    {
        get => _lastPreviewFilePath;
        set
        {
            if (SetProperty(ref _lastPreviewFilePath, value))
            {
                OnPropertyChanged(nameof(EnterPasswordCommandCanExecute));
            }
        }
    }

    // ── DOCX ──

    [ObservableProperty]
    private ObservableCollection<DocxOutlineItem> _docxOutline = [];

    /// <summary>
    /// DOCX 全文控件树（段落 TextBlock 与表格 Grid 按文档顺序交替），
    /// 由 ShowDocx 构建，替代原先的纯文本 DocxFullText。
    /// </summary>
    private Panel? _docxContentPanel;
    public Panel? DocxContentPanel
    {
        get => _docxContentPanel;
        set => SetProperty(ref _docxContentPanel, value);
    }

    [ObservableProperty]
    private string _docxNoOutlineText = string.Empty;

    // ── XLSX ──

    private DataTable? _xlsxDataTable;
    public DataTable? XlsxDataTable => _xlsxDataTable;

    [ObservableProperty]
    private System.Data.DataView? _xlsxData;

    // ── PPTX ──

    [ObservableProperty]
    private ObservableCollection<PptxSlideModel> _pptxSlides = [];

    [ObservableProperty]
    private int _pptxCurrentSlide = 1;

    [ObservableProperty]
    private int _pptxTotalSlides;

    [ObservableProperty]
    private double _pptxCanvasWidth = 960;

    [ObservableProperty]
    private double _pptxCanvasHeight = 540;

    /// <summary>当前幻灯片文本项（Canvas 定位用），由 OnPptxCurrentSlideChanged 维护。</summary>
    [ObservableProperty]
    private List<PptxTextItem>? _currentSlideItems;

    public bool HasPptxNavigation => IsPptxVisible && PptxTotalSlides > 1;

    public string PptxPageInfo => PptxTotalSlides > 0 ? $"{PptxCurrentSlide} / {PptxTotalSlides}" : string.Empty;

    partial void OnPptxCurrentSlideChanged(int value)
    {
        var slide = PptxSlides.ElementAtOrDefault(value - 1);
        CurrentSlideItems = slide?.TextItems;
        OnPropertyChanged(nameof(PptxPageInfo));
    }

    partial void OnPptxTotalSlidesChanged(int value)
    {
        OnPropertyChanged(nameof(HasPptxNavigation));
        OnPropertyChanged(nameof(PptxPageInfo));
    }

    [RelayCommand]
    private void PptxPreviousSlide()
    {
        if (PptxCurrentSlide > 1)
            PptxCurrentSlide--;
    }

    [RelayCommand]
    private void PptxNextSlide()
    {
        if (PptxCurrentSlide < PptxTotalSlides)
            PptxCurrentSlide++;
    }

    // ── GIF animation ──

    [ObservableProperty]
    private bool _isPlaying = true;

    [ObservableProperty]
    private int _currentFrame;

    [ObservableProperty]
    private int _totalFrames;

    // ── Preview Info Panel ──

    [ObservableProperty]
    private string _fileName = string.Empty;

    [ObservableProperty]
    private string _fileSize = string.Empty;

    [ObservableProperty]
    private string _compressedSize = string.Empty;

    [ObservableProperty]
    private string _compressionRatio = string.Empty;

    [ObservableProperty]
    private string _modifiedDate = string.Empty;

    [ObservableProperty]
    private bool _isInfoPanelVisible;

    /// <summary>用户偏好：是否显示信息面板（持久化，与内容驱动状态独立）。</summary>
    [ObservableProperty]
    private bool _showInfoPanel = true;

    /// <summary>信息面板最终可见性 = 内容驱动状态 &amp;&amp; 用户偏好。</summary>
    public bool IsInfoPanelEffectiveVisible => IsInfoPanelVisible && ShowInfoPanel;

    partial void OnIsInfoPanelVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(IsInfoPanelEffectiveVisible));
    }

    partial void OnShowInfoPanelChanged(bool value)
    {
        OnPropertyChanged(nameof(IsInfoPanelEffectiveVisible));
    }

    [ObservableProperty]
    private string _infoPanelOrientation = "Vertical";

    public bool IsHorizontalInfoPanel => InfoPanelOrientation != "Vertical";
    public bool IsVerticalInfoPanel => InfoPanelOrientation == "Vertical";

    partial void OnInfoPanelOrientationChanged(string value)
    {
        OnPropertyChanged(nameof(IsHorizontalInfoPanel));
        OnPropertyChanged(nameof(IsVerticalInfoPanel));
    }

    public void ToggleInfoPanelOrientation()
    {
        InfoPanelOrientation = InfoPanelOrientation == "Vertical" ? "Horizontal" : "Vertical";
    }

    [RelayCommand]
    private async Task OpenMetadataSettings()
    {
        if (OpenSettingsToMetadataTab != null)
            await OpenSettingsToMetadataTab();
    }

    public void SetFileInfo(string name, string size, string compressed, string ratio, string modified)
    {
        FileName = name;
        FileSize = size;
        CompressedSize = compressed;
        CompressionRatio = ratio;
        ModifiedDate = modified;
        IsInfoPanelVisible = true;
    }

    public bool HasAnimationControls =>
        !IsAnimationFrameLimited && PreviewCapabilities.For(PreviewType).HasFlag(PreviewCapability.AnimationControls);

    // ── Ligature toggle ──

    public bool HasLigatureControls => PreviewType == PreviewType.Font;
    public bool HasTransparencyControls => PreviewCapabilities.For(PreviewType).HasFlag(PreviewCapability.Transparency);
    public bool HasFlattenAlphaControls => PreviewCapabilities.For(PreviewType).HasFlag(PreviewCapability.FlattenAlpha);

    [ObservableProperty]
    private bool _isLigatureEnabled = true;

    [ObservableProperty]
    private bool _isTransparencyBgShown;

    /// <summary>原始预览位图（未压平 Alpha 时的备份）。</summary>
    private Bitmap? _originalPreviewImage;

    /// <summary>图像的 SkiaSharp 缓存副本，用于快速像素级操作（压平 Alpha 等）。</summary>
    private SkiaSharp.SKBitmap? _skOriginalPreview;

    /// <summary>是否已压平 Alpha（不显示透明）。</summary>
    [ObservableProperty]
    private bool _isFlattenAlpha;

    /// <summary>
    /// 动画是否因帧数 / 像素内存超预算而只解码了首帧（GifDecoder 闸门生效）。
    /// true 时隐藏播放/跳帧控件，标题与元数据注明「只显示了首帧」。
    /// </summary>
    [ObservableProperty]
    private bool _isAnimationFrameLimited;

    partial void OnIsAnimationFrameLimitedChanged(bool value)
    {
        OnPropertyChanged(nameof(HasAnimationControls));
    }

    /// <summary>
    /// 动画帧内存闸门生效时的提示文案（已本地化，空串表示不显示）。
    /// 用户看到静止首帧时必须知道原因，否则会被当成「动画坏了」。
    /// </summary>
    [ObservableProperty]
    private string _animationFrameLimitNotice = string.Empty;

    public bool CanLigatureToggle => _fontSupportsLigature;

    private List<AnimationFrameData>? _gifFrames;
    private int _gifCurrentFrameIndex;
    private DispatcherTimer? _gifTimer;

    /// <summary>
    /// 动画帧内存闸门生效时文件里的原始帧总数（未生效时为 null）。
    /// 用于标题与元数据告知用户「只显示了首帧」以及真实帧数。
    /// </summary>
    private int? _limitedTotalFrameCount;


    // ── Toolbar commands ──

    /// <summary>
    /// 标记当前是否为「适应视口」模式。为 true 时，视口尺寸变化会重新调用 ZoomFit。
    /// </summary>
    private bool _isZoomFitActive;

    [RelayCommand]
    private void ZoomIn()
    {
        _isZoomFitActive = false;
        ZoomLevel = Math.Min(ZoomLevel + 0.25, 5.0);
    }

    [RelayCommand]
    private void ZoomOut()
    {
        _isZoomFitActive = false;
        ZoomLevel = Math.Max(ZoomLevel - 0.25, 0.1);
    }

    [RelayCommand]
    private void ZoomFit()
    {
        _isZoomFitActive = true;
        if (ImageWidth > 0 && ImageHeight > 0 && ViewportWidth > 0 && ViewportHeight > 0)
        {
            var fitX = ViewportWidth / ImageWidth;
            var fitY = ViewportHeight / ImageHeight;
            ZoomLevel = Math.Min(fitX, fitY);
            if (ZoomLevel > 1.0) ZoomLevel = 1.0;
        }
        else
        {
            ZoomLevel = 1.0;
        }
    }

    /// <summary>
    /// 如果在「适应视口」模式（_isZoomFitActive），重新计算缩放比例。
    /// 由 PreviewPanel 代码后置在视口尺寸变化时调用。
    /// </summary>
    public void ReFitIfNeeded()
    {
        if (_isZoomFitActive)
            ZoomFit();
    }

    [RelayCommand]
    private void ToggleFlattenAlpha()
    {
        IsFlattenAlpha = !IsFlattenAlpha;
        if (IsFlattenAlpha)
        {
            if (_skOriginalPreview != null)
                PreviewImage = FlattenAlphaSkia(_skOriginalPreview);
            else if (PreviewImage != null)
                PreviewImage = FlattenAlpha(PreviewImage);
        }
        else
        {
            if (_originalPreviewImage != null)
                PreviewImage = _originalPreviewImage;
        }
    }

    [RelayCommand]
    private void IncreaseFontSize()
    {
        FontSize = Math.Min(FontSize + 2, 48);
        var settings = AppSettings.Load();
        settings.TextPreviewFontSize = FontSize;
        settings.Save();
    }

    [RelayCommand]
    private void DecreaseFontSize()
    {
        FontSize = Math.Max(FontSize - 2, 8);
        var settings = AppSettings.Load();
        settings.TextPreviewFontSize = FontSize;
        settings.Save();
    }

    // ── GIF controls ──

    [RelayCommand]
    private void PlayPauseGif()
    {
        IsPlaying = !IsPlaying;
        if (IsPlaying)
            StartGifAnimation();
        else
            StopGifTimer();
    }

    [RelayCommand]
    private void PreviousGifFrame()
    {
        if (_gifFrames == null || _gifFrames.Count == 0) return;
        StopGifTimer();
        _gifCurrentFrameIndex = (_gifCurrentFrameIndex - 1 + _gifFrames.Count) % _gifFrames.Count;
        CurrentFrame = _gifCurrentFrameIndex;
        PreviewImage = _gifFrames[_gifCurrentFrameIndex].Bitmap;
    }

    [RelayCommand]
    private void NextGifFrame()
    {
        if (_gifFrames == null || _gifFrames.Count == 0) return;
        StopGifTimer();
        _gifCurrentFrameIndex = (_gifCurrentFrameIndex + 1) % _gifFrames.Count;
        CurrentFrame = _gifCurrentFrameIndex;
        PreviewImage = _gifFrames[_gifCurrentFrameIndex].Bitmap;
    }

    // ── Ligature toggle ──

    [RelayCommand]
    private void ToggleTransparencyBg()
    {
        IsTransparencyBgShown = !IsTransparencyBgShown;
    }

    [RelayCommand]
    private void ToggleLigature()
    {
        IsLigatureEnabled = !IsLigatureEnabled;
        // 持久化到设置
        var settings = AppSettings.Load();
        settings.FontPreviewEnableLigature = IsLigatureEnabled;
        settings.Save();
        // 重新渲染
        ReRenderFontPreview();
    }

    [RelayCommand]
    private void ToggleHtmlSourceMode()
    {
        IsHtmlSourceMode = !IsHtmlSourceMode;
    }

    partial void OnCurrentFrameChanged(int value)
    {
        if (_gifFrames == null || value < 0 || value >= _gifFrames.Count) return;
        if (!_isAnimating)
            StopGifTimer();
        _gifCurrentFrameIndex = value;
        PreviewImage = _gifFrames[value].Bitmap;
    }

    // ── 编码切换管线 ──

    /// <summary>按当前选中编码解码缓存的字节并返回文本。auto/system 走自动检测/系统 ANSI。</summary>
    private (string Text, string? DetectedName) DecodePreviewBytes()
    {
        if (_textPreviewBytes == null) return (string.Empty, null);

        switch (_currentEncodingKey)
        {
            case null or "auto":
                var (text, name) = TextEncodingDetector.DetectAndDecodeText(_textPreviewBytes);
                _currentDetectedEncodingName = name;
                return (text, name);
            case "system":
                return (TextEncodingDetector.DecodeText(_textPreviewBytes, null), null);
            default:
                return (TextEncodingDetector.DecodeText(_textPreviewBytes, _currentEncodingKey), null);
        }
    }

    /// <summary>编码下拉切换处理：更新生效编码、持久化偏好、重解码当前预览。</summary>
    partial void OnSelectedEncodingChanged(EncodingOption? value)
    {
        if (value == null) return;
        _currentEncodingKey = value.Key;
        if (_textPreviewBytes != null)
            ApplyEncodingRefresh();
        PersistEncodingPreference(value.Key);
    }

    /// <summary>按当前编码重解码并刷新对应预览内容。</summary>
    private void ApplyEncodingRefresh()
    {
        var (text, _) = DecodePreviewBytes();
        OnPropertyChanged(nameof(CurrentDetectedEncodingName));
        OnPropertyChanged(nameof(HasDetectedEncoding));
        OnPropertyChanged(nameof(DetectedEncodingDisplay));
        switch (PreviewType)
        {
            case PreviewType.Text:
                TextContent = text;
                break;
            case PreviewType.Markdown:
                RebuildMarkdown(text);
                break;
            case PreviewType.Html:
                _ = RebuildHtmlAsync(text);
                break;
            case PreviewType.Csv:
                RebuildCsv(text);
                break;
        }
    }

    /// <summary>持久化编码偏好到 AppSettings.TextEncodingPreference（规则：auto 以外的选择记住）。</summary>
    private static void PersistEncodingPreference(string key)
    {
        if (key == "auto") return; // auto 是默认值，无需持久化
        var settings = AppSettings.Load();
        settings.TextEncodingPreference = key;
        settings.Save();
    }

    /// <summary>按新文本重建 Markdown 控件树（编码切换或刷新时调用）。</summary>
    private void RebuildMarkdown(string markdown)
    {
        var panel = MarkdownPreviewBuilder.Build(markdown);
        MarkdownPreviewPanel = panel;
        HtmlSourceContent = markdown;
    }

    /// <summary>按新 HTML 重建预览内容（WebView 刷新或降级路径重建）。</summary>
    private async Task RebuildHtmlAsync(string html)
    {
        if (IsWebViewVisible)
        {
            // WebView 路径：写入新 HTML 到临时文件并导航
            CleanupHtmlTempFile();
            var tempHtmlPath = Path.Combine(
                Path.GetTempPath(), "MantisZip", "Preview",
                $"preview_{Guid.NewGuid():N}.html");
            try
            {
                var dir = Path.GetDirectoryName(tempHtmlPath);
                if (dir != null && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                var settings = AppSettings.Load();
                var cspParts = new List<string>();
                cspParts.Add(settings.AllowExternalResources ? "default-src * data: blob:" : "default-src 'self' data: blob:");
                // style-src 显式放行内联样式（<style> 块与 style="" 属性）；不加此指令会回退到 default-src（无 'unsafe-inline'），导致页面自身样式全被拦
                cspParts.Add(settings.AllowExternalResources ? "style-src 'unsafe-inline' * data: blob:" : "style-src 'unsafe-inline' 'self' data: blob:");
                cspParts.Add(settings.AllowJavaScript ? "script-src 'self' 'unsafe-inline'" : "script-src 'none'");
                cspParts.Add("frame-src 'none'");
                var csp = string.Join("; ", cspParts);
var secureHtml = InjectCspMeta(html, csp);
                await File.WriteAllTextAsync(tempHtmlPath, secureHtml);
                _currentHtmlTempPath = tempHtmlPath;
                HtmlWebViewUri = tempHtmlPath;
                HtmlSourceContent = html;
            }
            catch
            {
                CleanupHtmlTempFile();
            }
        }
        else if (IsFallbackActive)
        {
            // 降级路径：ReverseMarkdown → Markdown → 控件树
            try
            {
                var converter = new Converter();
                var markdown = converter.Convert(html);
                var panel = MarkdownPreviewBuilder.Build(markdown);
                MarkdownPreviewPanel = panel;
                HtmlSourceContent = html;
            }
            catch (Exception ex)
            {
                App.DebugLog($"RebuildHtmlAsync: ReverseMarkdown 重建失败 ({ex.Message})");
            }
        }
    }

    /// <summary>
    /// 将 CSP meta 注入到 HTML 文档中。文档以 DOCTYPE 开头时插入到其后——
    /// 若 meta 先于 DOCTYPE（当前原始 HTML 前会被注入 meta），浏览器会忽略 DOCTYPE 进入 Quirks Mode，
    /// 导致 CSS 布局行为异常。无 DOCTYPE 的文档保持原注入位置。
    /// </summary>
    private static string InjectCspMeta(string html, string csp)
    {
        var meta = $"""<meta http-equiv="Content-Security-Policy" content="{csp}">""";
        if (html.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase))
        {
            var gt = html.IndexOf('>');
            if (gt >= 0)
                return html.Insert(gt + 1, meta);
        }
        return meta + html;
    }

    /// <summary>显示文本预览（路径版：回落与既有调用方使用，内部转调内存版）。</summary>
    public void ShowText(string filePath)
        => ShowText(File.ReadAllBytes(filePath), Path.GetFileName(filePath));

    /// <summary>
    /// 显示文本预览（内存版，路径版保留给回落）：字节直接用，BOM/编码探测逻辑与路径版完全一致。
    /// </summary>
    /// <param name="bytes">条目完整字节（不做截断）。</param>
    /// <param name="entryName">条目名，仅用于日志定位。</param>
    public void ShowText(byte[] bytes, string entryName)
    {
        App.DebugLog($"[PRV] ShowText(bytes): {entryName}, {bytes.Length} bytes");
        _textPreviewBytes = bytes;
        var (text, _) = DecodePreviewBytes();
        TextContent = text;
        PreviewType = PreviewType.Text;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        OnPropertyChanged(nameof(CurrentDetectedEncodingName));
        OnPropertyChanged(nameof(HasDetectedEncoding));
        OnPropertyChanged(nameof(DetectedEncodingDisplay));
        // 从设置加载文本预览字号和字体
        var settings = AppSettings.Load();
        FontSize = settings.TextPreviewFontSize;
        var fontFamilyName = settings.TextPreviewFontFamily;
        try
        {
            TextPreviewFontFamily = !string.IsNullOrEmpty(fontFamilyName)
                ? new global::Avalonia.Media.FontFamily(fontFamilyName)
                : global::Avalonia.Media.FontFamily.Default;
        }
        catch
        {
            TextPreviewFontFamily = global::Avalonia.Media.FontFamily.Default;
        }
    }

    /// <summary>
    /// 在预览面板显示压缩包注释（ZIP EOCD 注释 / RAR5 归档注释）。
    /// 注释直接以文本预览方式展示，信息面板显示压缩包名。
    /// </summary>
    /// <param name="comment">注释文本（已去除首尾空白）</param>
    /// <param name="archiveName">压缩包文件名（含扩展名），用于信息面板</param>
    /// <param name="title">可选标题覆盖（7z SFX 配置段传「SFX 配置」，issue #85）；为 null 时用默认「归档注释」</param>
    public void ShowArchiveComment(string comment, string archiveName, string? title = null)
    {
        Clear();

        // 与 ShowText 一致：从设置加载文本预览字号和字体
        var settings = AppSettings.Load();
        FontSize = settings.TextPreviewFontSize;
        var fontFamilyName = settings.TextPreviewFontFamily;
        try
        {
            TextPreviewFontFamily = !string.IsNullOrEmpty(fontFamilyName)
                ? new global::Avalonia.Media.FontFamily(fontFamilyName)
                : global::Avalonia.Media.FontFamily.Default;
        }
        catch
        {
            TextPreviewFontFamily = global::Avalonia.Media.FontFamily.Default;
        }

        TextContent = comment;
        PreviewType = PreviewType.Text;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        PreviewHeaderText = string.IsNullOrEmpty(title) ? LocalizationManager.T("Preview_ArchiveCommentTitle") : title;

        // 信息面板：显示压缩包名（其余通用字段留空）
        UpdateCommonMetadata(archiveName, string.Empty, string.Empty, string.Empty, string.Empty);
    }

    /// <summary>显示 CSV 表格预览（路径版：回落与既有调用方使用，内部转调内存版）。</summary>
    public void ShowCsv(string filePath)
        => ShowCsv(File.ReadAllBytes(filePath), Path.GetFileName(filePath));

    /// <summary>
    /// 显示 CSV 表格预览（内存版，路径版保留给回落）：字节直接解码建表，逻辑与路径版一致。
    /// </summary>
    /// <param name="bytes">条目完整字节（不做截断）。</param>
    /// <param name="entryName">条目名，仅用于日志定位。</param>
    public void ShowCsv(byte[] bytes, string entryName)
    {
        App.DebugLog($"[PRV] ShowCsv(bytes): {entryName}, {bytes.Length} bytes");
        _textPreviewBytes = bytes;
        var (text, _) = DecodePreviewBytes();
        RebuildCsv(text);
        PreviewType = PreviewType.Csv;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        OnPropertyChanged(nameof(CurrentDetectedEncodingName));
        OnPropertyChanged(nameof(HasDetectedEncoding));
        OnPropertyChanged(nameof(DetectedEncodingDisplay));
    }

    /// <summary>按解码后的文本重建 CSV 表格（编码切换时复用）。</summary>
    private void RebuildCsv(string text)
    {
        // 行列上限来自运行时配置（App.axaml.cs 启动时 + 设置保存时同步），与 WPF 版一致
        var maxRows = PreviewService.MaxTablePreviewRows;
        var maxCols = PreviewService.MaxTablePreviewCols;
        var table = new DataTable();
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).Take(maxRows + 1).ToList();

        if (lines.Count > 0)
        {
            var rawHeaders = CsvParser.ParseCsvLine(lines[0]);
            var headers = CsvParser.MakeUniqueColumnNames(rawHeaders.Take(maxCols).ToArray());
            foreach (var h in headers)
                table.Columns.Add(h);

            foreach (var line in lines.Skip(1).Take(maxRows))
            {
                var values = CsvParser.ParseCsvLine(line);
                var row = table.NewRow();
                for (int i = 0; i < Math.Min(values.Length, table.Columns.Count); i++)
                    row[i] = values[i].Trim();
                table.Rows.Add(row);
            }
        }

        _csvDataTable = table;
        CsvData = table.DefaultView;  // DataView 可绑定到 ItemsControl
    }

    /// <summary>
    /// 显示 PE 元数据预览。
    /// </summary>
    /// <param name="filePath">已落盘的临时文件路径（仅供解析，绝不显示给用户）。</param>
    /// <param name="displayTitle">正文标题：压缩包里的条目名，见 issue #74。</param>
    public void ShowPe(string filePath, string displayTitle)
    {
        var info = PeParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_PeFailed"));
            return;
        }

        // 标题用条目名：此前用 ProductName ?? 文件名，而 filePath 是 preview_<hash>.exe 临时文件，
        // 用户看到的就是 preview_19bc1690cf247236.exe（issue #74 ①）。
        PeTitle = string.IsNullOrWhiteSpace(displayTitle) ? Path.GetFileName(filePath) : displayTitle;

        // 字段走标准元数据面板（与其他格式一致）：用户在「元数据面板」设置里可以开关 / 调位置，
        // 此前 PE 是唯一绕过 RenderFormatToViewModel 的格式，「程序信息」分区永不出现。
        var formatValues = new Dictionary<string, string?>
        {
            [MetadataKeys.ProductName] = info.ProductName,
            [MetadataKeys.CompanyName] = info.CompanyName,
            [MetadataKeys.FileVersion] = info.FileVersion,
            [MetadataKeys.ProductVersion] = info.ProductVersion,
            [MetadataKeys.Description] = info.AdditionalInfo,
            [MetadataKeys.Architecture] = info.Architecture,
            [MetadataKeys.Subsystem] = info.Subsystem,
            [MetadataKeys.OriginalFilename] = info.OriginalFilename,
            [MetadataKeys.Language] = info.Language,
            [MetadataKeys.LegalCopyright] = info.LegalCopyright,
        };
        MetadataHelper.RenderFormatToViewModel(this, formatValues, "pe");

        PreviewType = PreviewType.Pe;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
    }

    // ── Image ──

    /// <summary>
    /// 显示图片预览（路径版）：调用方已落盘，或字节版返回 <c>false</c> 后回落再走这里。
    /// </summary>
    public void ShowImage(string filePath)
    {
        App.DebugLog($"[IMG] ShowImage: {filePath}");
        App.DebugLog($"[IMG] Before: PreviewType={PreviewType}, PreviewImage={(PreviewImage != null ? $"w{ImageWidth}xh{ImageHeight}" : "null")}");

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        using var fs = File.OpenRead(filePath);
        ShowImageCore(fs, ext, filePath);
    }

    /// <summary>
    /// 显示图片预览（内存版，路径版保留给回落）：不落盘，字节流直接交给解码器。
    /// </summary>
    /// <param name="bytes">条目完整字节。</param>
    /// <param name="entryName">条目名（取扩展名判类型）。</param>
    /// <returns>
    /// <c>true</c> = 已渲染；<c>false</c> = 本类型不能走内存
    /// （ICO / GIF / APNG / SVG / TGA / AVIF / 多帧动画 WebP），调用方必须回落到路径版。
    /// </returns>
    public bool ShowImage(byte[] bytes, string entryName)
    {
        var ext = Path.GetExtension(entryName).ToLowerInvariant();
        if (PreviewService.RequiresRealPathForImage(ext))
        {
            App.DebugLog($"[IMG] ShowImage(bytes) skipped: {ext} requires a real path");
            return false;
        }

        App.DebugLog($"[IMG] ShowImage(bytes): {entryName}, {bytes.Length} bytes");
        using var ms = new MemoryStream(bytes, writable: false);
        return ShowImageCore(ms, ext, filePath: null);
    }

    /// <summary>
    /// 图片解码核心（路径版 / 内存版共用）。
    ///
    /// <para>
    /// 同一个 <paramref name="seekable"/> 会被 SKCodec 探测、位图构造、<c>DecodeToWidth</c>
    /// 多次消费——**每个消费者前都必须显式复位 <c>Position = 0</c>**；
    /// 漏一次的症状是「第一次能看、之后全黑」。
    /// </para>
    /// </summary>
    /// <param name="seekable">可 seek 的内容流（FileStream 或零拷贝 MemoryStream）。</param>
    /// <param name="ext">小写扩展名。</param>
    /// <param name="filePath">真实文件路径；内存版传 <c>null</c>（需要路径的回落分支改为返回 <c>false</c>）。</param>
    /// <returns><c>false</c> = 本类型必须落盘，调用方回落路径版。</returns>
    private bool ShowImageCore(Stream seekable, string ext, string? filePath)
    {
        // AVIF 使用 ImageSharp 解码（SkiaSharp 对 AVIF 解码支持有限）
        if (ext.Equals(".avif", StringComparison.OrdinalIgnoreCase))
        {
            if (filePath == null) return false;
            ShowAvifImage(filePath);
            return true;
        }

        // TGA 使用 ImageSharp 解码（SkiaSharp 对 TGA 解码支持有限，特别是 RLE 压缩）
        if (ext.Equals(".tga", StringComparison.OrdinalIgnoreCase))
        {
            if (filePath == null) return false;
            ShowTgaImage(filePath);
            return true;
        }

        // 解码尺寸策略：DecodeToWidth 会无条件把位图缩放到目标宽度（小图也会被放大），
        // 因此先经 SKCodec 读头部拿真实宽度，仅当宽 > 1920 时才降采样；小图原生解码保持清晰度，
        // 与 WPF 版 ShowImage 的 DecodePixelWidth 门槛语义一致。
        global::Avalonia.Media.Imaging.Bitmap bitmap;
        using (var skStream = new SKManagedStream(seekable, disposeManagedStream: false))
        using (var codec = SKCodec.Create(skStream))
        {
            if (codec == null || codec.Info.Width <= 0)
            {
                // codec 无法解析时退回原生解码路径（解码失败由上层异常处理）
                // 复位点 ①：codec 探测已消费过流头，位图构造必须从头读
                seekable.Position = 0;
                bitmap = new global::Avalonia.Media.Imaging.Bitmap(seekable);
            }
            else if (codec.FrameCount > 1)
            {
                // 动画（当前为 Animated WebP；GIF 由分类直接走 ShowGif 不经此路径）：
                // 复用通用动画预览——播放/暂停/帧导航 + 透明棋盘格（Task 2 已注册能力）。
                // ShowGif 依赖 GifDecoder/ApngDecoder 的 path 版，内存版只能让调用方回落。
                if (filePath == null)
                    return false;

                ShowGif(filePath);
                return true;
            }
            else if (codec.Info.Width > 1920)
            {
                // 复位点 ②：codec 探测后流位置不在开头，DecodeToWidth 必须从头读
                seekable.Position = 0;
                bitmap = global::Avalonia.Media.Imaging.Bitmap.DecodeToWidth(seekable, 1920);
            }
            else
            {
                // 复位点 ③：同上，原生解码从头读
                seekable.Position = 0;
                bitmap = new global::Avalonia.Media.Imaging.Bitmap(seekable);
            }
        }
        App.DebugLog($"[IMG] Bitmap loaded: {bitmap.PixelSize.Width}x{bitmap.PixelSize.Height}, dpi={bitmap.Dpi.X}x{bitmap.Dpi.Y}");

        // 先设置 PreviewType 让 Image 控件进入可见状态，再设置 Source
        PreviewType = PreviewType.Image;
        PreviewImage = bitmap;
        _originalPreviewImage = bitmap;

        // 缓存 SkiaSharp 副本供像素级操作
        _skOriginalPreview?.Dispose();
        _skOriginalPreview = BitmapToSkia(bitmap);

        ImageWidth = bitmap.PixelSize.Width;
        ImageHeight = bitmap.PixelSize.Height;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        PreviewHeaderText = LocalizationManager.T("Preview_Header_Image");
        // 初始缩放：适应视口
        ZoomFit();

var formatValues = new Dictionary<string, string?>
        {
            [MetadataKeys.Dimensions] = $"{ImageWidth} × {ImageHeight}",
            [MetadataKeys.ImageDpi] = $"{bitmap.Dpi.X:F0} × {bitmap.Dpi.Y:F0}",
        };
        MetadataHelper.RenderFormatToViewModel(this, formatValues, "image");
        App.DebugLog($"[IMG] ShowImage done: PreviewType={PreviewType}, Zoom={ZoomLevel}, IsToolbarVisible={IsToolbarVisible}");
        return true;
    }

    /// <summary>
    /// 显示 AVIF 图片预览（当前库不支持 AVIF 解码，提示用户提取后外部查看）。
    /// </summary>
    private void ShowAvifImage(string filePath)
    {
        App.DebugLog($"[AVIF] ShowAvifImage: {filePath}");

        // 当前库限制：ImageSharp 4.1.2 / SkiaSharp 4.152.0 均不支持 AVIF 解码
        // 显示友好提示，建议用户解压后使用外部查看器
        var msg = LocalizationManager.T("Preview_Avif_Unsupported_Decode");
        ShowUnsupported(msg);
    }

    /// <summary>
    /// 显示 TGA 图片预览（使用 ImageSharp 解码，SkiaSharp 对 TGA 解码支持有限，特别是 RLE 压缩）。
    /// </summary>
    private void ShowTgaImage(string filePath)
    {
        App.DebugLog($"[TGA] ShowTgaImage: {filePath}");

        try
        {
            using var image = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgba32>(filePath);
            App.DebugLog($"[TGA] ImageSharp loaded: {image.Width}x{image.Height}");

            // Convert ImageSharp image to Avalonia Bitmap via SkiaSharp
            // ImageSharp Rgba32 stores as R,G,B,A but SkiaSharp BGRA8888 expects B,G,R,A
            // Need to swap R and B channels
            var pixelArray = new byte[image.Width * image.Height * 4];
            image.CopyPixelDataTo(pixelArray);
            App.DebugLog($"[TGA] Pixel array copied: {pixelArray.Length} bytes");

            // Swap R and B channels (ImageSharp RGBA -> SkiaSharp BGRA)
            for (int i = 0; i < pixelArray.Length; i += 4)
            {
                byte r = pixelArray[i];
                pixelArray[i] = pixelArray[i + 2]; // B -> R position
                pixelArray[i + 2] = r; // R -> B position
            }
            App.DebugLog($"[TGA] Channels swapped (R<->B)");

            using var skBitmap = new SkiaSharp.SKBitmap(image.Width, image.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);
            var ptr = skBitmap.GetPixels();
            System.Runtime.InteropServices.Marshal.Copy(pixelArray, 0, ptr, pixelArray.Length);
            App.DebugLog($"[TGA] SkiaSharp bitmap created: {skBitmap.Width}x{skBitmap.Height}, rowBytes={skBitmap.RowBytes}");

            using var skImage = SkiaSharp.SKImage.FromBitmap(skBitmap);
            if (skImage == null)
            {
                throw new Exception("SKImage.FromBitmap returned null");
            }
            App.DebugLog($"[TGA] SKImage created");

            using var skData = skImage.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            if (skData == null)
            {
                throw new Exception("SKImage.Encode returned null");
            }
            App.DebugLog($"[TGA] PNG encoded: {skData.Size} bytes");

            using var ms = new MemoryStream(skData.ToArray());
            var bitmap = new global::Avalonia.Media.Imaging.Bitmap(ms);

            App.DebugLog($"[TGA] Bitmap loaded: {bitmap.PixelSize.Width}x{bitmap.PixelSize.Height}, dpi={bitmap.Dpi.X}x{bitmap.Dpi.Y}");

            PreviewType = PreviewType.Image;
            PreviewImage = bitmap;
            _originalPreviewImage = bitmap;

            _skOriginalPreview?.Dispose();
            _skOriginalPreview = BitmapToSkia(bitmap);

            ImageWidth = bitmap.PixelSize.Width;
            ImageHeight = bitmap.PixelSize.Height;
            PreviewHeaderText = LocalizationManager.T("Preview_Header_Tga");

            var formatValues = new Dictionary<string, string?>
            {
                [MetadataKeys.Dimensions] = $"{ImageWidth} × {ImageHeight}",
                [MetadataKeys.ImageDpi] = $"{bitmap.Dpi.X:F0} × {bitmap.Dpi.Y:F0}",
            };
            MetadataHelper.RenderFormatToViewModel(this, formatValues, "image");

            ZoomFit();
            App.DebugLog($"[TGA] ShowTgaImage done: PreviewType={PreviewType}, Zoom={ZoomLevel}, IsToolbarVisible={IsToolbarVisible}");
        }
        catch (Exception ex)
        {
            App.DebugLog($"[TGA] ShowTgaImage error: {ex.Message}");
            App.DebugLog($"[TGA] Stack: {ex.StackTrace}");
            ShowUnsupported(LocalizationManager.T("Preview_ImageLoadFailed", ex.Message));
        }
    }

    public void ShowIcoGallery(string filePath)
    {
        App.DebugLog($"[ICO] ShowIcoGallery: {filePath}");

        var frames = IcoParser.ExtractFrames(filePath);
        if (frames.Count == 0)
        {
            App.DebugLog("[ICO] No frames extracted, showing unsupported");
            ShowUnsupported("");
            return;
        }

        IcoFrames.Clear();
        IcoOriginalFrames = frames;
        IcoFlattenAlpha = false;
        foreach (var f in frames)
            IcoFrames.Add(f);

        PreviewType = PreviewType.IcoGallery;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        PreviewHeaderText = LocalizationManager.T("Preview_Header_IcoSizes", frames.Count);

        var fi = new FileInfo(filePath);
        var icoFormatValues = new Dictionary<string, string?>
        {
            ["IconCount"] = frames.Count.ToString(),
        };
        MetadataHelper.RenderFormatToViewModel(this, icoFormatValues, "ico");
    }

    [RelayCommand]
    private void ToggleIcoFlattenAlpha()
    {
        IcoFlattenAlpha = !IcoFlattenAlpha;
        var src = IcoOriginalFrames;
        if (src == null) return;

        IcoFrames.Clear();
        foreach (var f in src)
        {
            if (IcoFlattenAlpha)
                IcoFrames.Add(new IcoFrame(FlattenAlpha(f.Bitmap), f.Width, f.Height));
            else
                IcoFrames.Add(f);
        }
    }

    private static Bitmap FlattenAlpha(Bitmap source)
    {
        // Encode source to PNG bytes, decode with SkiaSharp
        byte[] srcBytes;
        using (var ms = new MemoryStream())
        {
            source.Save(ms, new PngBitmapEncoderOptions());
            srcBytes = ms.ToArray();
        }
        using var srcSk = SkiaSharp.SKBitmap.Decode(srcBytes);
        if (srcSk == null) return source;

        // Copy bitmap and set alpha to 255 for all pixels,
        // revealing the original RGB colors beneath transparency.
        using var dstSk = new SkiaSharp.SKBitmap(srcSk.Width, srcSk.Height);
        using (var canvas = new SkiaSharp.SKCanvas(dstSk))
        {
            canvas.DrawBitmap(srcSk, 0, 0, new SKSamplingOptions());
        }
        for (int y = 0; y < dstSk.Height; y++)
        {
            for (int x = 0; x < dstSk.Width; x++)
            {
                dstSk.SetPixel(x, y, dstSk.GetPixel(x, y).WithAlpha(255));
            }
        }

        using var image = SkiaSharp.SKImage.FromBitmap(dstSk);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        using var ms2 = new MemoryStream(data.ToArray());
        return new Bitmap(ms2);
    }

    /// <summary>
    /// 将 Avalonia Bitmap 转为 SkiaSharp SKBitmap（一次性 PNG 解码代价，仅在加载时支付）。
    /// </summary>
    private static SkiaSharp.SKBitmap? BitmapToSkia(Bitmap? source)
    {
        if (source == null) return null;
        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            source.Save(ms, new PngBitmapEncoderOptions());
            bytes = ms.ToArray();
        }
        return SkiaSharp.SKBitmap.Decode(bytes);
    }

    /// <summary>
    /// 从 SKBitmap 批量操作像素并返回 Avalonia WriteableBitmap（零 PNG 编解码）。
    /// 将所有像素 alpha 设为 255，显示 RGB 原始颜色。
    /// </summary>
    private static Bitmap FlattenAlphaSkia(SkiaSharp.SKBitmap src)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));

        int totalBytes = src.Height * src.RowBytes;
        byte[] pixelData = new byte[totalBytes];
        System.Runtime.InteropServices.Marshal.Copy(src.GetPixels(), pixelData, 0, totalBytes);

        // 步进 4 字节（BGRA8888），第 4 字节是 alpha → 设为 255
        for (int i = 3; i < totalBytes; i += 4)
            pixelData[i] = 255;

        var wb = new WriteableBitmap(
            new global::Avalonia.PixelSize(src.Width, src.Height),
            new global::Avalonia.Vector(96, 96),
            global::Avalonia.Platform.PixelFormat.Bgra8888,
            global::Avalonia.Platform.AlphaFormat.Premul);
        using var locked = wb.Lock();
        System.Runtime.InteropServices.Marshal.Copy(pixelData, 0, locked.Address, totalBytes);
        return wb;
    }

    // ── GIF ──

    /// <summary>
    /// 显示 GIF/APNG 动画预览。
    /// </summary>
    public void ShowGif(string filePath)
    {
        StopGifTimer();
        _gifFrames = null;

        // 每次进入动画预览都先复位闸门状态，避免上一个文件的「仅显示首帧」提示残留
        IsAnimationFrameLimited = false;
        _limitedTotalFrameCount = null;

        try
        {
            List<AnimationFrameData>? frames = null;
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            var isApng = ext.Equals(".apng", StringComparison.OrdinalIgnoreCase) || ext.Equals(".png", StringComparison.OrdinalIgnoreCase);
            
            // 尝试 APNG 解码器（用于 .apng 或可能被重命名为 .png 的 APNG 文件）
            if (isApng)
            {
                frames = ApngDecoder.DecodeFrames(filePath);
            }
            
            // 回退到 GIF / 动画 WebP 解码器（链式增量解码，见 GifDecoder 注释）
            // 闸门生效时只解首帧：记下真实帧总数，供标题与元数据告知用户「为什么不动」
            int? limitedTotalFrames = null;
            if (frames == null || frames.Count == 0)
            {
                var decoded = GifDecoder.DecodeFrames(filePath);
                if (decoded != null && decoded.Frames.Count > 0)
                {
                    // 转换为通用 AnimationFrameData
                    frames = new List<AnimationFrameData>(decoded.Frames.Count);
                    foreach (var gf in decoded.Frames)
                    {
                        frames.Add(new AnimationFrameData { Bitmap = gf.Bitmap, DelayMs = gf.DelayMs });
                    }

                    if (decoded.IsFrameLimitApplied)
                        limitedTotalFrames = decoded.TotalFrameCount;
                }
            }

            if (frames == null || frames.Count == 0)
            {
                ShowUnsupported(LocalizationManager.T("Preview_GifDecodeFailed"));
                return;
            }

            TotalFrames = frames.Count;
            IsPlaying = true;
            CurrentFrame = 0;
            _gifCurrentFrameIndex = 0;
            _limitedTotalFrameCount = limitedTotalFrames;
            IsAnimationFrameLimited = limitedTotalFrames.HasValue;

            _gifFrames = frames;

            if (frames.Count > 0)
            {
                PreviewImage = frames[0].Bitmap;
                _originalPreviewImage = frames[0].Bitmap;

                // 缓存 SkiaSharp 副本
                _skOriginalPreview?.Dispose();
                _skOriginalPreview = BitmapToSkia(frames[0].Bitmap);

                ImageWidth = frames[0].Bitmap.PixelSize.Width;
                ImageHeight = frames[0].Bitmap.PixelSize.Height;
            }

            // 启动动画
            if (frames.Count > 1)
                StartGifAnimation();

            // 初始缩放：适应视口
            ZoomFit();

            PreviewType = PreviewType.AnimatedImage;
            IsPreviewVisible = true;
            IsToolbarVisible = true;
            var isGif = ext.Equals(".gif", StringComparison.OrdinalIgnoreCase);
            PreviewHeaderText = LocalizationManager.T(isGif ? "Preview_Header_Gif" : (isApng ? "Preview_Header_Apng" : "Preview_Header_AnimatedImage"));

            // 闸门生效时用户看到的是「静止的首帧」，必须在标题下方明示原因与真实帧数
            AnimationFrameLimitNotice = IsAnimationFrameLimited && _limitedTotalFrameCount.HasValue
                ? LocalizationManager.T("Preview_AnimationFrameLimited", _limitedTotalFrameCount.Value)
                : string.Empty;

            var gifFormatValues = new Dictionary<string, string?>
            {
                [MetadataKeys.Dimensions] = $"{ImageWidth} × {ImageHeight}",
                // 闸门生效时元数据仍显示文件里的真实帧数，而不是已解码的 1
                [MetadataKeys.FrameCount] = (_limitedTotalFrameCount ?? TotalFrames).ToString(),
            };
            MetadataHelper.RenderFormatToViewModel(this, gifFormatValues, "image");
        }
        catch (Exception ex)
        {
            ShowUnsupported(LocalizationManager.T("Preview_GifLoadFailed", ex.Message));
        }
    }

    private void StartGifAnimation()
    {
        if (_gifFrames == null || _gifFrames.Count <= 1) return;

        StopGifTimer();
        _gifTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.UIThread);
        _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifFrames[_gifCurrentFrameIndex].DelayMs);
        _gifTimer.Tick += OnGifTimerTick;
        _gifTimer.Start();
    }

    internal void StopGifTimer()
    {
        if (_gifTimer != null)
        {
            _gifTimer.Stop();
            _gifTimer.Tick -= OnGifTimerTick;
            _gifTimer = null;
        }
    }

    private bool _isAnimating;

    private void OnGifTimerTick(object? sender, EventArgs e)
    {
        try
        {
            if (_gifFrames == null || _gifFrames.Count == 0) return;

            _isAnimating = true;
            _gifCurrentFrameIndex = (_gifCurrentFrameIndex + 1) % _gifFrames.Count;
            CurrentFrame = _gifCurrentFrameIndex;
            PreviewImage = _gifFrames[_gifCurrentFrameIndex].Bitmap;

            if (_gifTimer != null && _gifCurrentFrameIndex < _gifFrames.Count)
                _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifFrames[_gifCurrentFrameIndex].DelayMs);
            _isAnimating = false;
        }
        catch
        {
            _isAnimating = false;
        }
    }

    // ── SVG ──

    /// <summary>
    /// 显示 SVG 预览（通过 Bitmap 栅格化渲染）。
    /// </summary>
    public void ShowSvg(string filePath)
    {
        try
        {
            var svg = new Svg.Skia.SKSvg();
            svg.Load(filePath);

            if (svg.Picture == null)
            {
                ShowUnsupported(LocalizationManager.T("Preview_SvgParseFailed"));
                return;
            }

            var rect = svg.Picture.CullRect;
            var svgW = Math.Max(1, (float)rect.Width);
            var svgH = Math.Max(1, (float)rect.Height);

            // 最小预览尺寸 512px（小图标自动放大），最大 2048px 防撑爆
            const float minSize = 512f;
            const float maxSize = 2048f;
            var scale = 1f;
            if (svgW < minSize && svgH < minSize)
                scale = Math.Min(minSize / svgW, minSize / svgH);
            if (svgW * scale > maxSize || svgH * scale > maxSize)
                scale = Math.Min(maxSize / (svgW * scale), maxSize / (svgH * scale)) * scale;

            var w = (int)(svgW * scale);
            var h = (int)(svgH * scale);

            using var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(w, h));
            var canvas = surface.Canvas;
            canvas.Clear(SkiaSharp.SKColors.Transparent);
            canvas.Scale((float)w / rect.Width, (float)h / rect.Height);
            canvas.DrawPicture(svg.Picture);
            canvas.Flush();

            using var img = surface.Snapshot();
            using var data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            using var ms = new MemoryStream(data.ToArray());
            // 先设置 PreviewType 让 Image 控件进入可见状态并关闭加载遮罩，再设置 Source
            PreviewType = PreviewType.Svg;
            PreviewImage = new global::Avalonia.Media.Imaging.Bitmap(ms);
            _originalPreviewImage = PreviewImage;

            // 缓存 SkiaSharp 副本（从同一 Snapshot 直接转，无需第二次 PNG 编解码）
            _skOriginalPreview?.Dispose();
            _skOriginalPreview = SkiaSharp.SKBitmap.FromImage(img);

            // 缩放基础尺寸 = 栅格化后的位图尺寸（与 ShowImage 对齐，供 ZoomFit/ScaledWidth 使用）
            ImageWidth = w;
            ImageHeight = h;

            IsPreviewVisible = true;
            IsToolbarVisible = true;
            PreviewHeaderText = LocalizationManager.T("Preview_Header_Svg");
            // 初始缩放：适应视口（与 ShowImage 对齐）
            ZoomFit();
        }
        catch (Exception ex)
        {
            ShowUnsupported(LocalizationManager.T("Preview_SvgRenderFailed", ex.Message));
        }
    }

    // ── Font ──

    private string? _fontPreviewFontPath;
    private string _fontPreviewSampleText = string.Empty;
    private byte[]? _fontPreviewCachedData;
    private bool _fontPreviewIsDark;
    private bool _fontSupportsLigature;
    /// <summary>主题切换时自动重渲染字体预览。</summary>
    private bool _themeSubscribed;

    /// <summary>
    /// 显示字体元数据与示例文本。
    /// </summary>
    public void ShowFont(string filePath)
    {
        var info = FontParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_FontParseFailed"));
            return;
        }
        PreviewType = PreviewType.Font;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        PreviewHeaderText = info.FontName ?? LocalizationManager.T("Preview_Header_Font");
        var fontFormatValues = new Dictionary<string, string?>
        {
            [MetadataKeys.FontName] = info.FontName,
            [MetadataKeys.FontStyle] = info.FontStyle,
            [MetadataKeys.GlyphCount] = info.GlyphCount?.ToString(),
        };
        MetadataHelper.RenderFormatToViewModel(this, fontFormatValues, "font");

        var fontFilePath = info.FontDecompressedPath ?? filePath;
        _fontPreviewFontPath = fontFilePath;

        // 读取并缓存字体数据，供 ReRenderFontPreview 复用（避免重复文件 I/O）
        _fontPreviewCachedData = File.ReadAllBytes(fontFilePath);

        // 从设置读取样本文字和字号
        var settings = AppSettings.Load();
        var sampleText = settings.FontPreviewSampleText;
        if (string.IsNullOrEmpty(sampleText))
            sampleText = "The quick brown fox jumps over the lazy dog\n0123456789\nABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz\n天地玄黄 宇宙洪荒 日月盈昃 辰宿列张";

        FontSize = settings.FontPreviewFontSize;
        _fontPreviewIsDark = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark;
        IsLigatureEnabled = settings.FontPreviewEnableLigature;

        // 检测连字支持
        _fontSupportsLigature = CheckFontSupportsLigature(_fontPreviewCachedData, FontSize);
        OnPropertyChanged(nameof(CanLigatureToggle));

        // Avalonia 12 FontFamily(fileUri#name) 对所有格式的字体都会崩溃（Skia 原生 bug），
        // 统一走 SkiaSharp FromStream + 自动换行位图渲染。
        FontFamily = global::Avalonia.Media.FontFamily.Default;
        RenderFontPreview(_fontPreviewCachedData, sampleText, _fontPreviewIsDark);

        // 订阅主题切换，自动重渲染字体预览
        SubscribeThemeChanged();
    }

    /// <summary>
    /// 重新渲染字体预览（用于窗口缩放后更新折行宽度）。
    /// 使用 ShowFont 时缓存的字体数据和主题色，避免重复文件 I/O。
    /// </summary>
    public void ReRenderFontPreview()
    {
        if (_fontPreviewCachedData == null) return;
        // 每次重新渲染时重新判断暗色模式（主题可能在预览期间已切换）
        _fontPreviewIsDark = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark;
        RenderFontPreview(_fontPreviewCachedData, _fontPreviewSampleText, _fontPreviewIsDark);
    }

    private void SubscribeThemeChanged()
    {
        if (_themeSubscribed) return;
        var app = Application.Current;
        if (app != null)
        {
            app.ActualThemeVariantChanged += OnAppThemeChanged;
            _themeSubscribed = true;
        }
    }

    private void UnsubscribeThemeChanged()
    {
        if (!_themeSubscribed) return;
        var app = Application.Current;
        if (app != null)
            app.ActualThemeVariantChanged -= OnAppThemeChanged;
        _themeSubscribed = false;
    }

    private void OnAppThemeChanged(object? sender, EventArgs e)
    {
        if (PreviewType != PreviewType.Font) return;
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_fontPreviewCachedData == null) return;
            _fontPreviewIsDark = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark;
            RenderFontPreview(_fontPreviewCachedData, _fontPreviewSampleText, _fontPreviewIsDark);
        });
    }

    /// <summary>
    /// 检测字体是否支持连字（liga feature）。
    /// 用 HarfBuzz 对同一文本分别以 liga=1 和 liga=0 做 shaping，
    /// 如果得到的 glyph 序列不同，说明字体实现了 liga 替代规则。
    /// </summary>
    private static bool CheckFontSupportsLigature(byte[] fontData, float fontSize)
    {
        try
        {
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(fontData, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                using var blob = new HarfBuzzSharp.Blob(handle.AddrOfPinnedObject(), fontData.Length, HarfBuzzSharp.MemoryMode.Duplicate);
                using var face = new HarfBuzzSharp.Face(blob, 0);
                using var hbFont = new global::HarfBuzzSharp.Font(face);

                const string testText = "fi ff fl ffi ffl --> != =>";

                // 用全部 4 个影响连字的 feature 来对比：
                //   calt (Contextual Alternates) — Fira Code 等编程字体用
                //   liga (Standard Ligatures)     — fi/fl/ff 等传统合字
                //   dlig (Discretionary Ligatures) — 可选连字
                //   clig (Contextual Ligatures)    — 上下文连字
                var ligFeatures = new[]
                {
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("calt"), 1),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("liga"), 1),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("dlig"), 1),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("clig"), 1),
                };
                var noLigFeatures = new[]
                {
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("calt"), 0),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("liga"), 0),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("dlig"), 0),
                    new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("clig"), 0),
                };

                var bufferOn = new HarfBuzzSharp.Buffer();
                bufferOn.AddUtf8(testText);
                bufferOn.GuessSegmentProperties();
                hbFont.Shape(bufferOn, ligFeatures);

                var bufferOff = new HarfBuzzSharp.Buffer();
                bufferOff.AddUtf8(testText);
                bufferOff.GuessSegmentProperties();
                hbFont.Shape(bufferOff, noLigFeatures);

                var onInfos = bufferOn.GlyphInfos;
                var offInfos = bufferOff.GlyphInfos;

                if (onInfos.Length != offInfos.Length)
                    return true;

                for (int i = 0; i < onInfos.Length; i++)
                {
                    if (onInfos[i].Codepoint != offInfos[i].Codepoint)
                        return true;
                }

                return false;
            }
            finally
            {
                handle.Free();
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 把样本文本里的 CRLF / 单独 CR 统一成 LF。
    /// 折行只按 <c>'\n'</c> 切分，残留的 <c>'\r'</c> 会留在行尾参与绘制 ——
    /// 字形表里没有 U+000D 的字体（Arial / 微软雅黑等）会把它画成一个方块。
    /// </summary>
    internal static string NormalizeFontSampleText(string? sampleText)
    {
        if (string.IsNullOrEmpty(sampleText)) return sampleText ?? string.Empty;
        if (sampleText.IndexOf('\r') < 0) return sampleText;

        return sampleText.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private void RenderFontPreview(byte[] fontData, string sampleText, bool isDark)
    {
        PreviewImage = null;

        // 样本文本可能带 CRLF（用户从设置页粘贴、或出厂默认快照里写的就是 \r\n），
        // 而下面的折行只按 '\n' 切 —— 不归一的话每行尾部留一个 '\r'，
        // 在没给它设字形的字体里会画成豆腐块（Arial / 微软雅黑实测多出方块）。
        sampleText = NormalizeFontSampleText(sampleText);

        _fontPreviewSampleText = sampleText;
        // 保留原始（未过滤）样本文本，供渲染失败时回退显示，避免显示被过滤后的空文本
        var originalSampleText = sampleText;
        try
        {
            using var memStream = new MemoryStream(fontData);
            using var typeface = SkiaSharp.SKTypeface.FromStream(memStream);
            if (typeface != null)
            {
                using var font = new SkiaSharp.SKFont(typeface, FontSize);

                // ── 检测字体是否支持 CJK 字符 ──
                // 注：SKTypeface.GetGlyphs 在 SkiaSharp 4.x 已标记 Obsolete（CS0618），
                // 改用 SKFont.GetGlyphs（与后续 MeasureText / DrawText 共用同一个 SKFont）。
                var testChars = "中天国汉字";
                var testGlyphs = font.GetGlyphs(testChars.AsSpan());
                bool supportsCjk = testGlyphs.Any(g => g != 0);

                if (!supportsCjk)
                {
                    // 不支持 CJK 时按字符移除中文字符，而不是删除整行——
                    // 行首中文标签（如「英文：」「数字：」）不应导致整行内容丢失。
                    // 保留英文/数字/符号/emoji（含 surrogate pair），仅剔除 CJK 区字符。
                    var filtered = new StringBuilder(sampleText.Length);
                    foreach (char c in sampleText)
                    {
                        if (c >= 0x4E00 && c <= 0x9FFF) continue;  // CJK Unified
                        if (c >= 0x3000 && c <= 0x303F) continue;  // CJK Symbols
                        if (c >= 0xFF00 && c <= 0xFFEF) continue;  // Fullwidth / Halfwidth
                        if (c >= 0x2E80 && c <= 0x2EFF) continue;  // CJK Radicals
                        filtered.Append(c);
                    }

                    var filteredText = filtered.ToString().Trim();
                    if (string.IsNullOrEmpty(filteredText))
                    {
                        // 全部字符被过滤（样本文本全为中文）时，回退到默认英文样本文本，
                        // 避免空文本导致后续渲染异常或空白预览。
                        sampleText = "The quick brown fox jumps over the lazy dog\n0123456789\nABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz";
                    }
                    else
                    {
                        sampleText = filteredText;
                    }
                }

                var textColor = isDark ? SkiaSharp.SKColors.White : SkiaSharp.SKColors.Black;

                // SKFont 已在块首创建（CJK 探测复用同一个实例）
                using var paint = new SkiaSharp.SKPaint
                {
                    Color = textColor,
                    IsAntialias = true,
                };

                // ── 自动换行渲染（一次性完成折行和测量，避免重复 MeasureText） ──
                float wrapWidth = Math.Max((float)FontPreviewWrapWidth - 40f, 100f);
                float padding = 20f;
                var logicalLines = sampleText.Split('\n');

                // (Text, Width) — 折行时同时缓存每行宽度，消除二次测量
                var wrappedLines = new List<(string Text, float Width)>();
                float totalHeight = 0;
                float maxLineWidth = 0;

                foreach (var logicalLine in logicalLines)
                {
                    var lineWidth = font.MeasureText(logicalLine);
                    if (lineWidth <= wrapWidth)
                    {
                        wrappedLines.Add((logicalLine, lineWidth));
                        if (lineWidth > maxLineWidth) maxLineWidth = lineWidth;
                        totalHeight += font.Spacing;
                    }
                    else
                    {
                        // 在单词边界折行，逐词测量
                        var words = logicalLine.Split(' ');
                        var currentLine = new StringBuilder();
                        float currentWidth = 0;
                        foreach (var word in words)
                        {
                            var wordWidth = font.MeasureText(word);
                            float spaceWidth = currentLine.Length > 0 ? font.MeasureText(" ") : 0;
                            if (currentWidth + spaceWidth + wordWidth > wrapWidth && currentLine.Length > 0)
                            {
                                wrappedLines.Add((currentLine.ToString(), currentWidth));
                                if (currentWidth > maxLineWidth) maxLineWidth = currentWidth;
                                totalHeight += font.Spacing;
                                currentLine = new StringBuilder(word);
                                currentWidth = wordWidth;
                            }
                            else
                            {
                                if (currentLine.Length > 0)
                                {
                                    currentLine.Append(' ');
                                    currentWidth += spaceWidth;
                                }
                                currentLine.Append(word);
                                currentWidth += wordWidth;
                            }
                        }
                        if (currentLine.Length > 0)
                        {
                            wrappedLines.Add((currentLine.ToString(), currentWidth));
                            if (currentWidth > maxLineWidth) maxLineWidth = currentWidth;
                            totalHeight += font.Spacing;
                        }
                    }
                }

                int bmpW = Math.Max((int)Math.Ceiling(Math.Min(maxLineWidth, wrapWidth) + padding * 2), 200);
                int bmpH = Math.Max((int)Math.Ceiling(totalHeight + padding * 2), 50);

                using var bitmap = new SkiaSharp.SKBitmap(bmpW, bmpH, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);
                using var canvas = new SkiaSharp.SKCanvas(bitmap);
                canvas.Clear(SkiaSharp.SKColors.Transparent);

                float y = padding + font.Spacing;

                // ── 连字渲染：如果字体支持连字且用户启用了，用 HarfBuzz shaping ──
                bool useLigature = IsLigatureEnabled && _fontSupportsLigature;

                if (useLigature)
                {
                    // 创建 HarfBuzz font — 用 GCHandle pinned 的 font data 构造 Blob
                    var hbHandle = System.Runtime.InteropServices.GCHandle.Alloc(fontData, System.Runtime.InteropServices.GCHandleType.Pinned);
                    try
                    {
                        using var hbBlob = new HarfBuzzSharp.Blob(hbHandle.AddrOfPinnedObject(), fontData.Length, HarfBuzzSharp.MemoryMode.Duplicate);
                        using var hbFace = new HarfBuzzSharp.Face(hbBlob, 0);
                        float upem = hbFace.UnitsPerEm;
                        using var hbFont = new global::HarfBuzzSharp.Font(hbFace);
                        hbFont.SetScale((int)upem, (int)upem);

                        foreach (var (line, _) in wrappedLines)
                        {
                            using var buffer = new HarfBuzzSharp.Buffer();
                            buffer.AddUtf8(line);
                            buffer.GuessSegmentProperties();
                            // 开启全部 4 个连字相关 feature：calt(Fira Code)/liga/dlig/clig
                            var enableLigFeatures = new[]
                            {
                                new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("calt"), 1),
                                new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("liga"), 1),
                                new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("dlig"), 1),
                                new HarfBuzzSharp.Feature(HarfBuzzSharp.Tag.Parse("clig"), 1),
                            };
                            hbFont.Shape(buffer, enableLigFeatures);

                            var infos = buffer.GlyphInfos;
                            var positions = buffer.GlyphPositions;

                            int glyphCount = infos.Length;
                            if (glyphCount == 0)
                            {
                                // 空行或无可 shaping 字形（如纯空格行）：
                                // 跳过绘制（SKTextBlobBuilder.Build() 对 0 glyph 返回 null，
                                // DrawText(null) 会抛 ArgumentNullException），仅推进行距。
                                y += font.Spacing;
                                continue;
                            }

                            var skPositions = new SkiaSharp.SKPoint[glyphCount];
                            float cx = 0;
                            float scale = FontSize / upem;
                            float baseline = y;
                            for (int i = 0; i < glyphCount; i++)
                            {
                                skPositions[i] = new SkiaSharp.SKPoint(
                                    cx + positions[i].XOffset * scale,
                                    baseline + positions[i].YOffset * scale);
                                cx += positions[i].XAdvance * scale;
                            }

                            // 使用 SKTextBlob 绘制 shaped glyphs
                            var builder = new SkiaSharp.SKTextBlobBuilder();
                            var run = builder.AllocatePositionedRun(font, glyphCount);
                            for (int i = 0; i < glyphCount; i++)
                            {
                                run.Glyphs[i] = (ushort)infos[i].Codepoint;
                                run.Positions[i] = skPositions[i];
                            }
                            using var blob = builder.Build();
                            if (blob == null)
                            {
                                // 防御：Build() 意外返回 null 时跳过绘制，避免 DrawText(null) 抛异常
                                y += font.Spacing;
                                continue;
                            }
                            canvas.DrawText(blob, padding, 0, paint);
                            y += font.Spacing;
                        }
                    }
                    finally
                    {
                        hbHandle.Free();
                    }
                }
                else
                {
                    // ── 无连字：走 DrawText ──
                    foreach (var (line, _) in wrappedLines)
                    {
                        canvas.DrawText(line, padding, y, SkiaSharp.SKTextAlign.Left, font, paint);
                        y += font.Spacing;
                    }
                }

                // ── 直接内存拷贝：SKBitmap → WriteableBitmap（跳过 PNG 编解码） ──
                int stride = bmpW * 4; // BGRA8888, 4 bytes/pixel
                int totalBytes = stride * bmpH;
                var pixelData = new byte[totalBytes];
                Marshal.Copy(bitmap.GetPixels(), pixelData, 0, totalBytes);

                var writeableBmp = new global::Avalonia.Media.Imaging.WriteableBitmap(
                    new global::Avalonia.PixelSize(bmpW, bmpH),
                    new global::Avalonia.Vector(96, 96),
                    global::Avalonia.Platform.PixelFormat.Bgra8888,
                    global::Avalonia.Platform.AlphaFormat.Premul);

                using var locked = writeableBmp.Lock();
                Marshal.Copy(pixelData, 0, locked.Address, totalBytes);

                PreviewImage = writeableBmp;
            }
        }
        catch (Exception ex)
        {
            App.DebugLog($"[FONT] SkiaSharp render failed: {ex.Message}");
        }

        if (PreviewImage == null)
        {
            // 渲染失败时回退显示原始样本文本（未过滤），避免显示空文本导致空白预览
            TextContent = originalSampleText;
        }
        else
        {
            TextContent = string.Empty;
        }
    }

    /// <summary>
    /// 字体预览的 SkiaSharp 渲染失败时是否显示回退文本。
    /// </summary>
    public bool IsFontTextFallbackVisible => PreviewType == PreviewType.Font && PreviewImage == null;

    // ── Audio ──

    /// <summary>
    /// 显示音频元数据信息。
    /// </summary>
    public void ShowAudio(string filePath)
    {
        // 先清空上一个文件的封面/回退状态，防止无封面文件残留陈旧封面位图
        AudioCoverImage = null;
        AudioFallbackText = string.Empty;

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        FileFormatInfo? info = ext switch
        {
            ".flac" => FlacParser.Parse(filePath),
            ".wav" => RiffParser.Parse(filePath),
            ".mp3" => Id3v2Parser.Parse(filePath),
            _ => null
        };
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_AudioFailed"));
            return;
        }
        PreviewType = PreviewType.Audio;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        PreviewHeaderText = LocalizationManager.T("Preview_Header_Audio");

        // 内嵌封面解码（对齐 WPF 行为：CoverArtData 非空且长度 > 8 才尝试解码）
        if (info.CoverArtData is { Length: > 8 })
        {
            try
            {
                using var ms = new MemoryStream(info.CoverArtData);
                AudioCoverImage = new global::Avalonia.Media.Imaging.Bitmap(ms);
            }
            catch (Exception ex)
            {
                // 解码失败（非图片数据/损坏数据）时回退到文本，行为对齐 WPF
                App.DebugLog($"ShowAudio: failed to load cover art: {ex.Message}");
                AudioCoverImage = null;
            }
        }

        // 无内嵌封面回退：标题行 + 歌手行（对齐 WPF 行为，FontSize 24 居中大字）
        if (AudioCoverImage == null)
        {
            var fallback = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(info.Title))
                fallback.AppendLine(info.Title);
            if (!string.IsNullOrWhiteSpace(info.Artist))
                fallback.Append(info.Artist);
            AudioFallbackText = fallback.ToString().Trim();
        }

        var audioFormatValues = new Dictionary<string, string?>();
        if (info.Duration.HasValue)
            audioFormatValues[MetadataKeys.Duration] = info.Duration.Value.ToString(@"mm\:ss");
        if (info.SampleRate.HasValue)
            audioFormatValues[MetadataKeys.SampleRate] = $"{info.SampleRate} Hz";
        if (info.Channels.HasValue)
            audioFormatValues[MetadataKeys.Channels] = info.Channels.Value.ToString();
        if (info.Bitrate.HasValue)
            audioFormatValues[MetadataKeys.Bitrate] = $"{info.Bitrate} kbps";
        if (info.BitDepth.HasValue)
            audioFormatValues[MetadataKeys.BitDepth] = $"{info.BitDepth}-bit";
        if (info.Title != null)
            audioFormatValues[MetadataKeys.Title] = info.Title;
        if (info.Artist != null)
            audioFormatValues[MetadataKeys.Artist] = info.Artist;
        if (info.Album != null)
            audioFormatValues[MetadataKeys.Album] = info.Album;
        MetadataHelper.RenderFormatToViewModel(this, audioFormatValues, "audio");
    }

    // ── SQLite ──

    private void LoadSqliteTable(string filePath, string tableName)
    {
        using var conn = new SqliteConnection($"Data Source={filePath};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM \"{tableName.Replace("\"", "\"\"")}\" LIMIT 100";
        using var reader = cmd.ExecuteReader();

        var table = new DataTable();
        for (int i = 0; i < reader.FieldCount && i < 100; i++)
            table.Columns.Add(reader.GetName(i));

        while (reader.Read())
        {
            var row = table.NewRow();
            for (int i = 0; i < reader.FieldCount && i < 100; i++)
                row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
            table.Rows.Add(row);
        }
        _currentSqliteTable = table;
        SqliteTableData = table.DefaultView;
    }

    partial void OnSelectedTableIndexChanged(int value)
    {
        if (value >= 0 && value < SqliteTableNames.Count && !string.IsNullOrEmpty(_lastPreviewFilePath))
        {
            LoadSqliteTable(_lastPreviewFilePath, SqliteTableNames[value]);
        }
    }

    /// <summary>
    /// 显示 SQLite 数据库预览。
    /// </summary>
    public void ShowSqlitePreview(string filePath)
    {
        try
        {
            _lastPreviewFilePath = filePath;

            using var conn = new SqliteConnection($"Data Source={filePath};Pooling=False");
            conn.Open();

            // 获取所有表名
            var tables = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                    tables.Add(reader.GetString(0));
            }

            SqliteTableNames = new ObservableCollection<string>(tables);

            // 加载第一个表
            if (tables.Count > 0)
            {
                SelectedTableIndex = 0;
                LoadSqliteTable(filePath, tables[0]);
            }

            PreviewType = PreviewType.Sqlite;
            IsPreviewVisible = true;
            IsToolbarVisible = false;
            PreviewHeaderText = LocalizationManager.T("Preview_Header_Sqlite");
            var sqliteFormatValues = new Dictionary<string, string?>
            {
                [MetadataKeys.TableCount] = tables.Count.ToString(),
            };
            MetadataHelper.RenderFormatToViewModel(this, sqliteFormatValues, "sqlite");
        }
        catch (Exception ex)
        {
            ShowUnsupported(LocalizationManager.T("Preview_SqliteFailed", ex.Message));
        }
    }

    // ── ISO ──

    /// <summary>
    /// 显示光盘镜像元数据。
    /// </summary>
    public void ShowIso(string filePath)
    {
        var info = IsoParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_IsoFailed"));
            return;
        }
        PreviewType = PreviewType.Iso;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        PreviewHeaderText = LocalizationManager.T("Preview_Header_Iso");
        var isoFormatValues = new Dictionary<string, string?>
        {
            [MetadataKeys.VolumeLabel] = info.VolumeLabel,
            [MetadataKeys.IsoFormat] = info.DisplayName,
        };
        if (info.DiskSize.HasValue)
            isoFormatValues[MetadataKeys.TotalSize] = FormatFileSize(info.DiskSize.Value);
        MetadataHelper.RenderFormatToViewModel(this, isoFormatValues, "iso");
    }

    // ── Torrent ──

    /// <summary>
    /// 显示 BT 种子元数据与文件列表。
    /// </summary>
    public void ShowTorrent(string filePath)
    {
        var info = TorrentParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_TorrentFailed"));
            return;
        }
        PreviewType = PreviewType.Torrent;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        PreviewHeaderText = info.TorrentFileName ?? LocalizationManager.T("Preview_Header_Torrent");
        var torrentFormatValues = new Dictionary<string, string?>();
        torrentFormatValues[MetadataKeys.TorrentFileName] = info.TorrentFileName;
        if (info.InfoHashV1 != null)
            torrentFormatValues[MetadataKeys.InfoHash] = info.InfoHashV1;
        if (info.FileCount.HasValue)
            torrentFormatValues[MetadataKeys.FileCount] = info.FileCount.Value.ToString();
        if (info.TorrentTotalSize.HasValue)
            torrentFormatValues[MetadataKeys.TotalSize] = FormatFileSize(info.TorrentTotalSize.Value);
        if (info.IsPrivate == true)
            torrentFormatValues[MetadataKeys.IsPrivate] = LocalizationManager.T("MsgBox_Yes");
        if (info.CreatedBy != null)
            torrentFormatValues[MetadataKeys.CreatedBy] = info.CreatedBy;
        if (info.MagnetLink != null)
            torrentFormatValues[MetadataKeys.MagnetLink] = info.MagnetLink;
        if (info.TrackerUrl != null)
            torrentFormatValues[MetadataKeys.TrackerUrl] = info.TrackerUrl;
        if (info.TrackerCount.HasValue && info.TrackerCount.Value > 1)
            torrentFormatValues[MetadataKeys.TrackerCount] = info.TrackerCount.Value.ToString();
        if (info.CreationDate != null)
            torrentFormatValues[MetadataKeys.CreatedDate] = info.CreationDate.Value.ToString("yyyy-MM-dd HH:mm:ss");
        if (!string.IsNullOrEmpty(info.AdditionalInfo))
            torrentFormatValues[MetadataKeys.AdditionalInfo] = info.AdditionalInfo;
        MetadataHelper.RenderFormatToViewModel(this, torrentFormatValues, "torrent");

        // 种子内文件列表（目录树结构）
        TorrentTreeRoots = new ObservableCollection<TorrentTreeNode>(
            info.TorrentFileEntries != null ? BuildTorrentTree(info.TorrentFileEntries) : []);
    }

    /// <summary>
    /// 从扁平的 (路径, 大小) 列表构建目录树。
    /// </summary>
    private static List<TorrentTreeNode> BuildTorrentTree(List<(string Path, long Size)> entries)
    {
        var rootNodes = new List<TorrentTreeNode>();
        var dirLookup = new Dictionary<string, TorrentTreeNode>();

        foreach (var (path, size) in entries)
        {
            var parts = path.Split('/');
            TorrentTreeNode? parent = null;
            string currentPath = "";

            for (int i = 0; i < parts.Length; i++)
            {
                currentPath = i == 0 ? parts[i] : currentPath + "/" + parts[i];

                if (i == parts.Length - 1)
                {
                    // 叶子文件
                    var fileNode = new TorrentTreeNode
                    {
                        Name = parts[i],
                        IsDirectory = false,
                        Size = size,
                    };
                    if (parent != null)
                        parent.Children.Add(fileNode);
                    else
                        rootNodes.Add(fileNode);
                }
                else
                {
                    // 目录节点
                    if (!dirLookup.TryGetValue(currentPath, out var dirNode))
                    {
                        dirNode = new TorrentTreeNode
                        {
                            Name = parts[i],
                            IsDirectory = true,
                        };
                        dirLookup[currentPath] = dirNode;
                        if (parent != null)
                            parent.Children.Add(dirNode);
                        else
                            rootNodes.Add(dirNode);
                    }
                    parent = dirNode;
                }
            }
        }

        return rootNodes;
    }

    // ── Office ──

    /// <summary>
    /// 显示 Office 文档元数据。
    /// </summary>
    public void ShowOffice(string filePath)
    {
        var info = OfficeParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_OfficeFailed"));
            return;
        }
        PreviewType = PreviewType.Office;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        PreviewHeaderText = ext switch
        {
            ".docx" => LocalizationManager.T("Preview_OfficeDocx"),
            ".xlsx" => LocalizationManager.T("Preview_OfficeXlsx"),
            ".pptx" => LocalizationManager.T("Preview_OfficePptx"),
            _ => LocalizationManager.T("Preview_OfficeGeneric")
        };
        FormatMetadata.Clear();
    }

    // ── DOCX ──

    /// <summary>
    /// 显示 DOCX 文档大纲 + 全文（左右分栏布局）。
    /// 标题检测采用三种方式（满足任一即视为标题）：
    /// 1. StyleId 以 "Heading" 开头（不区分大小写）
    /// 2. 样式的显示名称（StyleName）包含 "heading" 或 "标题"
    /// 3. ParagraphProperties.OutlineLevel 已设置（比样式更可靠）
    /// </summary>
    public void ShowDocx(string filePath)
    {
        try
        {
            // 大文件保护
            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Exists && fileInfo.Length > 50 * 1024 * 1024)
            {
                ShowUnsupported(LocalizationManager.T("Preview_DocxTooLarge"));
                return;
            }

            using var doc = WordprocessingDocument.Open(filePath, false);
            var body = doc.MainDocumentPart?.Document?.Body;
            if (body == null)
            {
                ShowUnsupported(LocalizationManager.T("Preview_DocxEmpty"));
                return;
            }

            // 构建标题样式 ID 集合（不区分大小写）：
            // - StyleId 以 "Heading" 开头的样式
            // - 显示名称（StyleName）包含 "heading" 或 "标题" 的样式
            var headingStyleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stylesPart = doc.MainDocumentPart?.StyleDefinitionsPart;
            if (stylesPart?.Styles != null)
            {
                foreach (var style in stylesPart.Styles.Descendants<DocumentFormat.OpenXml.Wordprocessing.Style>())
                {
                    var sid = style.StyleId?.Value;
                    if (sid == null) continue;

                    // 直接匹配 StyleId
                    if (sid.StartsWith("Heading", StringComparison.OrdinalIgnoreCase))
                    {
                        headingStyleIds.Add(sid);
                        continue;
                    }

                    // 匹配显示名称
                    var nameVal = style.Descendants<StyleName>()
                        .FirstOrDefault()?.Val?.Value;
                    if (nameVal != null)
                    {
                        var nameLower = nameVal.ToLowerInvariant();
                        if (nameLower.Contains("heading") || nameLower.Contains("标题"))
                            headingStyleIds.Add(sid);
                    }
                }
            }

            var outline = new List<DocxOutlineItem>();
            // 全文控件树：段落与表格按文档顺序交替排列
            var content = new StackPanel { Spacing = 6 };

            // 按文档顺序遍历 body 子元素（段落与表格交替出现，需保持顺序）。
            // 表格渲染为真正的 Grid 网格（带边框），不再用 | 分隔符模拟。
            foreach (var element in body.ChildElements)
            {
                if (element is Paragraph para)
                {
                    AppendDocxParagraph(para, headingStyleIds, outline, content);
                }
                else if (element is Table table)
                {
                    AppendDocxTable(table, content);
                }
            }

            DocxOutline = new ObservableCollection<DocxOutlineItem>(outline);
            DocxContentPanel = content;
            DocxNoOutlineText = outline.Count > 0 ? string.Empty : LocalizationManager.T("Preview_DocxNoOutline");

            if (content.Children.Count == 0)
            {
                content.Children.Add(new TextBlock
                {
                    Text = LocalizationManager.T("Preview_DocxEmpty"),
                    Foreground = GetThemeBrush("ThemeTextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap,
                });
                DocxNoOutlineText = string.Empty;
            }

            PreviewType = PreviewType.Docx;
            IsPreviewVisible = true;
            IsToolbarVisible = false;
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowDocx failed: {ex.Message}");
            ShowUnsupported(LocalizationManager.T("Preview_DocxFailed"));
        }
    }

    /// <summary>
    /// 将单个 DOCX 段落追加为全文控件树中的 TextBlock，并检测标题写入大纲。
    /// 标题检测三路：StyleId 集合匹配 / OutlineLevel 显式属性。
    /// </summary>
    private static void AppendDocxParagraph(
        Paragraph para,
        HashSet<string> headingStyleIds,
        List<DocxOutlineItem> outline,
        Panel content)
    {
        var text = string.Concat(para.Descendants<Text>().Select(t => t.Text ?? string.Empty));
        // 记录该段落块在控件树中的索引（大纲跳转用）
        int blockIndex = content.Children.Count;

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var paraProps = para.ParagraphProperties;
        var styleId = paraProps?.ParagraphStyleId?.Val?.Value;

        // 标题检测方式 1: StyleId 在 headingStyleIds 集合中
        bool isHeading = styleId != null && headingStyleIds.Contains(styleId);
        int level = 1;
        if (isHeading && styleId != null)
        {
            // 从 styleId 提取尾随数字（"Heading1"→1, "heading2"→2, "标题 1"→1）
            var numStr = new string(styleId.SkipWhile(c => !char.IsDigit(c))
                                           .TakeWhile(char.IsDigit)
                                           .ToArray());
            if (int.TryParse(numStr, out var parsedLevel))
                level = parsedLevel;
        }

        // 标题检测方式 2: OutlineLevel（覆盖样式检测，因为显式设置的大纲级别更可靠）
        // OutlineLevel 在 OpenXml 中：1=Heading1 ... 9=Heading9
        var outlineLevelVal = paraProps?.OutlineLevel?.Val?.Value;
        if (outlineLevelVal.HasValue && outlineLevelVal.Value > 0 && outlineLevelVal.Value <= 9)
        {
            isHeading = true;
            level = outlineLevelVal.Value;
        }

        if (isHeading)
        {
            level = Math.Clamp(level, 1, 6);
            outline.Add(new DocxOutlineItem
            {
                Text = text,
                Level = level,
                BlockIndex = blockIndex
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
        });
    }

    /// <summary>
    /// 将 DOCX 表格渲染为全文控件树中的 Grid 网格（带边框/底色），保留文档顺序。
    /// 列数取最宽行；合并单元格（GridSpan/VerticalMerge）按存在单元格计数，忽略其布局合并。
    /// </summary>
    private static void AppendDocxTable(Table table, Panel content)
    {
        var rows = table.Elements<TableRow>().ToList();
        if (rows.Count == 0) return;

        // 列数 = 最宽行的单元格数
        int colCount = rows.Max(r => r.Elements<TableCell>().Count());
        if (colCount == 0) return;

        var borderBrush = GetThemeBrush("ThemeBorderBrush");
        var cellBg = GetThemeBrush("ThemeSurfaceBgBrush");

        var grid = new Grid
        {
            Margin = new Thickness(0, 2),
            ClipToBounds = true,
        };

        // 列宽按内容自适应（Auto）：内容短的列收缩、内容长的列自然变宽。
        // 单元格 MaxWidth 限制单列最大宽度，超长内容换行而非无限撑宽表格。
        for (int i = 0; i < colCount; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        int rowIdx = 0;
        foreach (var row in rows)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var cells = row.Elements<TableCell>().ToList();

            for (int colIdx = 0; colIdx < colCount; colIdx++)
            {
                string cellText = colIdx < cells.Count
                    ? string.Concat(cells[colIdx].Descendants<Text>().Select(t => t.Text ?? string.Empty)).Trim()
                    : string.Empty;

                var cellBorder = new global::Avalonia.Controls.Border
                {
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    Background = cellBg,
                    Padding = new Thickness(6, 3),
                    Child = new TextBlock
                    {
                        Text = cellText,
                        TextWrapping = TextWrapping.Wrap,
                        // 限制单列最大宽度，配合 Auto 列宽：长内容换行而非无限撑宽表格
                        MaxWidth = 400,
                    },
                };
                // TextBlock 前景色继承自内容面板视觉祖先，无需显式设置
                Grid.SetRow(cellBorder, rowIdx);
                Grid.SetColumn(cellBorder, colIdx);
                grid.Children.Add(cellBorder);
            }
            rowIdx++;
        }

        content.Children.Add(grid);
    }

    // ── XLSX ──

    /// <summary>
    /// 显示 XLSX 工作表预览（ClosedXML → DataGrid）。
    /// 列数以 <see cref="IXLRange.ColumnCount"/> 定位式为准（不能用 <c>CellsUsed()</c>，
    /// 它是稀疏集合，会漏掉空单元格/合并非主单元格导致列数缩水）；
    /// 不提取列标题——列名统一为 Column{i+1}，所有行（含合并大标题行）按列位置原样还原，
    /// 遵守 MaxTablePreviewRows / MaxTablePreviewCols 上限。
    /// </summary>
    public void ShowXlsx(string filePath)
    {
        XLWorkbook? workbook = null;
        try
        {
            workbook = new XLWorkbook(filePath);
            var ws = workbook.Worksheet(1);
            var range = ws.RangeUsed();

            if (range == null)
            {
                TextContent = LocalizationManager.T("Preview_XlsxEmpty");
                PreviewType = PreviewType.Xlsx;
                IsPreviewVisible = true;
                IsToolbarVisible = false;
                return;
            }

            var columnCount = range.ColumnCount();
            var colsToShow = Math.Min(columnCount, PreviewService.MaxTablePreviewCols);
            if (colsToShow == 0)
            {
                TextContent = LocalizationManager.T("Preview_XlsxEmpty");
                PreviewType = PreviewType.Xlsx;
                IsPreviewVisible = true;
                IsToolbarVisible = false;
                return;
            }

            var table = new DataTable();

            // 通用列名 Column1..ColumnN（不提取列标题）
            for (int i = 0; i < colsToShow; i++)
                table.Columns.Add($"Column{i + 1}");

            if (table.Columns.Count == 0)
            {
                TextContent = LocalizationManager.T("Preview_XlsxEmpty");
                PreviewType = PreviewType.Xlsx;
                IsPreviewVisible = true;
                IsToolbarVisible = false;
                return;
            }

            // 所有行（含合并标题行）按列位置原样还原；遵守 MaxTablePreviewRows
            int rowCount = 0;
            foreach (var row in range.RowsUsed())
            {
                if (rowCount >= PreviewService.MaxTablePreviewRows) break;
                var dataRow = table.NewRow();
                for (int i = 0; i < table.Columns.Count; i++)
                {
                    dataRow[i] = row.Cell(i + 1).GetFormattedString();
                }
                table.Rows.Add(dataRow);
                rowCount++;
            }

            _xlsxDataTable = table;
            XlsxData = table.DefaultView;

            PreviewType = PreviewType.Xlsx;
            IsPreviewVisible = true;
            IsToolbarVisible = false;
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowXlsx failed: {ex.Message}");
            if (ex.Message.Contains("password") || ex.Message.Contains("protected"))
                ShowUnsupported(LocalizationManager.T("Preview_XlsxProtected"));
            else
                ShowUnsupported(LocalizationManager.T("Preview_XlsxFailed"));
        }
        finally
        {
            workbook?.Dispose();
        }
    }

    // ── PPTX ──

    /// <summary>
    /// 显示 PPTX 幻灯片文本预览（手动解析 a:t 元素 + Canvas 按形状位置定位）。
    /// 每张幻灯片一个 <see cref="PptxSlideModel"/>，文本项按 a:sp 形状的 xfrm 坐标
    /// 缩放映射到固定宽度 Canvas（比例来自 presentation.xml 的 sldSz，默认 16:9）。
    /// 翻页通过 PptxCurrentSlide / PptxPreviousSlideCommand / PptxNextSlideCommand 控制。
    /// 幻灯片顺序以 presentation.xml 的 sldIdLst 权威播放顺序为准（字典序会错位）；
    /// 占位符形状无 xfrm 时从 slideLayout 借几何；分组形状坐标经 grpSp 变换换算（见 <see cref="PptxParser"/>）。
    /// </summary>
    public void ShowPptx(string filePath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(filePath);
            var slideEntries = archive.Entries
                .Where(e => e.FullName.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase)
                         && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (slideEntries.Count == 0)
            {
                // 空演示文稿：PptxSlides 为空，Canvas 面板显示 Preview_PptxEmpty 占位
                PptxSlides.Clear();
                PptxTotalSlides = 0;
                PptxCurrentSlide = 1;
                CurrentSlideItems = null;
                PreviewType = PreviewType.Pptx;
                IsPreviewVisible = true;
                IsToolbarVisible = false;
                return;
            }

            XNamespace p = "http://schemas.openxmlformats.org/presentationml/2006/main";

            // 读取幻灯片尺寸（EMU）。默认 10" × 7.5" (12192000 × 9144000 EMU)
            long slideWidthEmu = 12192000, slideHeightEmu = 9144000;
            var presEntry = archive.GetEntry("ppt/presentation.xml");
            if (presEntry != null)
            {
                try
                {
                    using var presStream = presEntry.Open();
                    var presDoc = XDocument.Load(presStream);
                    var sldSz = presDoc.Descendants(p + "sldSz").FirstOrDefault();
                    if (sldSz != null)
                    {
                        if (long.TryParse(sldSz.Attribute("cx")?.Value, out var cx) && cx > 0)
                            slideWidthEmu = cx;
                        if (long.TryParse(sldSz.Attribute("cy")?.Value, out var cy) && cy > 0)
                            slideHeightEmu = cy;
                    }
                }
                catch (Exception ex)
                {
                    App.DebugLog($"ShowPptx: failed to read presentation.xml size: {ex.Message}");
                }
            }

            // 缩放比例：固定 Canvas 宽度（默认 960），高度按 slide 比例
            const double canvasWidth = 960;
            double scaleX = canvasWidth / slideWidthEmu;
            double canvasHeight = Math.Round(slideHeightEmu * scaleX);

            // 权威播放顺序：presentation.xml sldIdLst → rels（字典序会把 slide10 排在 slide2 前）
            var orderedSlides = PptxParser.OrderSlidesByPresentation(archive, slideEntries);

            var slides = new List<PptxSlideModel>();
            int slideNumber = 0;

            foreach (var entry in orderedSlides)
            {
                slideNumber++;
                var model = new PptxSlideModel { SlideNumber = slideNumber };
                try
                {
                    using var stream = entry.Open();
                    var slideDoc = XDocument.Load(stream);

                    // 布局占位符几何：无 xfrm 的 ph 形状（标题/章节页）从 slideLayout 借位
                    var layoutGeometries = PptxParser.LoadPlaceholderGeometries(archive, entry);

                    var spTree = slideDoc.Descendants(p + "spTree").FirstOrDefault();
                    if (spTree != null)
                    {
                        PptxParser.WalkShapes(spTree, 0, 0, 1, 1, slideWidthEmu, slideHeightEmu, scaleX,
                            layoutGeometries, model);
                    }

                    // 按 y（从上到下）再按 x（从左到右）排序
                    model.TextItems.Sort((i1, i2) =>
                    {
                        int cmp = i1.Y.CompareTo(i2.Y);
                        return cmp != 0 ? cmp : i1.X.CompareTo(i2.X);
                    });
                }
                catch (Exception ex)
                {
                    App.DebugLog($"ShowPptx: failed to parse slide {slideNumber}: {ex.Message}");
                }
                slides.Add(model);
            }

            PptxSlides = new ObservableCollection<PptxSlideModel>(slides);
            PptxTotalSlides = slides.Count;
            PptxCanvasWidth = canvasWidth;
            PptxCanvasHeight = canvasHeight;
            PptxCurrentSlide = 1;
            CurrentSlideItems = slides.FirstOrDefault()?.TextItems;

            PreviewType = PreviewType.Pptx;
            IsPreviewVisible = true;
            IsToolbarVisible = false;
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowPptx failed: {ex.Message}");
            ShowUnsupported(LocalizationManager.T("Preview_PptxFailed"));
        }
    }

    // ── PDF ──

    private PdfDocument? _pdfDocument;
    private int _pdfTotalPages;
    /// <summary>PDF 页面渲染缩放比例，限制大页面位图尺寸。</summary>
    private float _pdfRenderScale = 1.0f;

    [ObservableProperty]
    private int _pdfCurrentPage = 1;

    [ObservableProperty]
    private string _pdfPageInfo = string.Empty;

    partial void OnPdfCurrentPageChanged(int value)
    {
        if (_pdfDocument != null && value >= 1 && value <= _pdfTotalPages)
            _ = LoadPdfPageAsync(value);
    }

    [RelayCommand]
    private void PdfPreviousPage()
    {
        if (PdfCurrentPage > 1)
            PdfCurrentPage--;
    }

    [RelayCommand]
    private void PdfNextPage()
    {
        if (PdfCurrentPage < _pdfTotalPages)
            PdfCurrentPage++;
    }

    /// <summary>
    /// 显示 PDF 预览（路径版）：调用方已落盘，或字节版打开失败后回落再走这里。
    /// PdfPig 解析元数据 + SkiaSharp 逐页位图渲染。渲染在后台线程进行，避免阻塞 UI。
    /// </summary>
    public async Task ShowPdfAsync(string filePath)
    {
        // 先保留加载状态（由调用方 ShowPreviewAsync 的 ShowLoading 设置），
        // 渲染完成后再设置 PreviewType 和 UI 内容，避免空白中间状态。
        var info = PdfParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_PdfParseFailed"));
            return;
        }

        try
        {
            // 后台线程：打开文档 + 渲染第一页
            _pdfDocument?.Dispose();
            _pdfDocument = null;

            var opened = await Task.Run(
                () => OpenPdfDocument(() => PdfDocument.Open(filePath, SkiaRenderingParsingOptions.Instance)));

            await ApplyPdfDocumentAsync(opened, info);
        }
        catch (Exception ex)
        {
            App.DebugLog($"[PDF] Failed to open or render PDF: {ex.Message}");
            ShowUnsupported(LocalizationManager.T("Preview_PdfOpenFailed"));
        }
    }

    /// <summary>
    /// 显示 PDF 预览（内存版，路径版保留给回落）：字节直接交给 PdfPig，不落盘、不占文件句柄。
    /// </summary>
    /// <param name="bytes">PDF 条目完整字节。</param>
    /// <param name="entryName">条目名（取扩展名）。</param>
    public async Task ShowPdfAsync(byte[] bytes, string entryName)
    {
        App.DebugLog($"[PDF] ShowPdfAsync(bytes): {entryName}, {bytes.Length} bytes");

        var info = PdfParser.Parse(bytes, Path.GetExtension(entryName));
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_PdfParseFailed"));
            return;
        }

        try
        {
            _pdfDocument?.Dispose();
            _pdfDocument = null;

            var opened = await Task.Run(() => OpenPdfDocument(() =>
                // 关键：必须用 PdfDocument.Open(byte[], ParsingOptions) —— PdfPig 内部自建 MemoryStream
                // 并由文档自己持有；**不能**在本方法内 using 一个 MemoryStream 再 Open(Stream)，
                // 那样离开 using 后翻页必抛 ObjectDisposedException（PdfPig 要求调用方管理流生命周期）。
                PdfDocument.Open(bytes, SkiaRenderingParsingOptions.Instance)));

            await ApplyPdfDocumentAsync(opened, info);
        }
        catch (Exception ex)
        {
            App.DebugLog($"[PDF] Failed to open or render PDF from memory ({entryName}): {ex.Message}");
            ShowUnsupported(LocalizationManager.T("Preview_PdfOpenFailed"));
        }
    }

    /// <summary>
    /// PDF 打开结果：文档实例 + 总页数 + 首屏渲染缩放（后台线程产出，交回 UI 线程消费）。
    /// </summary>
    private readonly record struct PdfOpenResult(PdfDocument Document, int TotalPages, float RenderScale);

    /// <summary>
    /// 打开 PdfPig 文档、注册 Skia 页工厂并计算首屏渲染缩放（后台线程调用）。
    /// 打开方式由 <paramref name="open"/> 决定：路径版走 <c>PdfDocument.Open(string, …)</c>，
    /// 内存版走 <c>PdfDocument.Open(byte[], …)</c>；其余逻辑完全共用。
    /// </summary>
    private static PdfOpenResult OpenPdfDocument(Func<PdfDocument> open)
    {
        var d = open();
        d.AddSkiaPageFactory();

        // 获取第 1 页实际尺寸，计算合适的渲染缩放比例
        float scale = 1.0f;
        try
        {
            var page = d.GetPage(1);
            float pw = (float)page.Width;
            float ph = (float)page.Height;
            const float maxW = 1920f, maxH = 1080f;
            if (pw > maxW || ph > maxH)
                scale = Math.Min(maxW / pw, maxH / ph);
        }
        catch { /* 尺寸获取失败，用默认 1.0 */ }

        return new PdfOpenResult(d, d.NumberOfPages, scale);
    }

    /// <summary>
    /// 装载已打开的 PDF、渲染第一页并设置 UI 状态（路径版 / 内存版共用）。
    /// </summary>
    private async Task ApplyPdfDocumentAsync(PdfOpenResult opened, FileFormatInfo info)
    {
        _pdfDocument = opened.Document;
        _pdfTotalPages = opened.TotalPages;
        _pdfRenderScale = opened.RenderScale;
        PdfPageInfo = $"1 / {_pdfTotalPages}";

        await LoadPdfPageAsync(1);

        // 渲染完成，一次性设置 UI 状态
        PreviewType = PreviewType.Pdf;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        PreviewHeaderText = $"PDF {info.AdditionalInfo ?? ""}";
        var pdfFormatValues = new Dictionary<string, string?>();
        if (info.Title != null) pdfFormatValues[MetadataKeys.Title] = info.Title;
        if (info.Author != null) pdfFormatValues[MetadataKeys.Author] = info.Author;
        if (info.Subject != null) pdfFormatValues[MetadataKeys.Subject] = info.Subject;
        if (info.PageCount.HasValue) pdfFormatValues[MetadataKeys.PageCount] = info.PageCount.Value.ToString();
        pdfFormatValues[MetadataKeys.Encrypted] = info.IsEncrypted == true ? LocalizationManager.T("MsgBox_Yes") : LocalizationManager.T("MsgBox_No");
        if (info.CreationDate.HasValue) pdfFormatValues[MetadataKeys.CreatedDate] = info.CreationDate.Value.ToString("yyyy-MM-dd HH:mm");
        if (info.ModifiedDate.HasValue) pdfFormatValues[MetadataKeys.DocModifiedDate] = info.ModifiedDate.Value.ToString("yyyy-MM-dd HH:mm");
        MetadataHelper.RenderFormatToViewModel(this, pdfFormatValues, "pdf");
    }

    private async Task LoadPdfPageAsync(int pageNumber)
    {
        if (_pdfDocument == null) return;

        byte[]? pixelData = null;
        int width = 0, height = 0;

        try
        {
            // 后台线程：渲染 + 像素数据拷贝
            await Task.Run(() =>
            {
                using var bitmap = _pdfDocument.GetPageAsSKBitmap(pageNumber, _pdfRenderScale, SKColors.White);
                if (bitmap == null) return;

                width = bitmap.Width;
                height = bitmap.Height;
                int stride = width * 4;
                int totalBytes = stride * height;
                pixelData = new byte[totalBytes];
                System.Runtime.InteropServices.Marshal.Copy(bitmap.GetPixels(), pixelData, 0, totalBytes);
            });

            if (pixelData == null)
            {
                App.DebugLog($"[PDF] GetPageAsSKBitmap returned null for page {pageNumber}");
                return;
            }

            // UI 线程：创建 WriteableBitmap 并设置属性
            var wb = new global::Avalonia.Media.Imaging.WriteableBitmap(
                new global::Avalonia.PixelSize(width, height),
                new global::Avalonia.Vector(96, 96),
                global::Avalonia.Platform.PixelFormat.Bgra8888,
                global::Avalonia.Platform.AlphaFormat.Premul);

            using var locked = wb.Lock();
            System.Runtime.InteropServices.Marshal.Copy(pixelData, 0, locked.Address, pixelData.Length);

            PreviewImage = wb;
            ImageWidth = width;
            ImageHeight = height;
            PdfPageInfo = $"{pageNumber} / {_pdfTotalPages}";
            PdfCurrentPage = pageNumber;
            ZoomFit();
        }
        catch (Exception ex)
        {
            App.DebugLog($"[PDF] LoadPdfPageAsync({pageNumber}) failed: {ex.Message}");
        }
    }

    // ── Video ──

    /// <summary>
    /// 显示视频元数据。
    /// </summary>
    public void ShowVideo(string filePath)
    {
        var info = VideoParser.Parse(filePath);
        if (info == null)
        {
            ShowUnsupported(LocalizationManager.T("Preview_VideoFailed"));
            return;
        }
        PreviewType = PreviewType.Video;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        PreviewHeaderText = LocalizationManager.T("Preview_Header_Video");
        var videoFormatValues = new Dictionary<string, string?>();
        if (info.VideoWidth.HasValue && info.VideoHeight.HasValue)
            videoFormatValues[MetadataKeys.Resolution] = $"{info.VideoWidth} × {info.VideoHeight}";
        if (info.Duration.HasValue)
            videoFormatValues[MetadataKeys.Duration] = info.Duration.Value.ToString(@"hh\:mm\:ss");
        if (info.Codec != null)
            videoFormatValues[MetadataKeys.Codec] = info.Codec;
        if (info.Bitrate.HasValue)
            videoFormatValues[MetadataKeys.Bitrate] = $"{info.Bitrate} kbps";
        MetadataHelper.RenderFormatToViewModel(this, videoFormatValues, "video");
    }

    /// <summary>
    /// 格式化文件大小为人类可读字符串。
    /// </summary>
    private static string FormatFileSize(long bytes)
    {
        if (bytes == 0) return "0 B";
        var units = new[] { "B", "KB", "MB", "GB", "TB" };
        var unitIndex = 0;
        var size = (double)bytes;
        while (size >= 1024 && unitIndex < units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }
        return unitIndex == 0 ? $"{bytes} {units[unitIndex]}" : $"{size:F2} {units[unitIndex]}";
    }

    /// <summary>
    /// 按资源键解析主题画刷（如 "ThemeBorderBrush"）。资源缺失时返回 null，由调用方回退。
    /// 与 MarkdownPreviewBuilder.GetThemeBrush 实现一致。
    /// </summary>
    private static IBrush? GetThemeBrush(string key)
    {
        if (Application.Current is not global::Avalonia.Controls.IResourceHost host)
            return null;
        return host.TryFindResource(key, out var value) ? value as IBrush : null;
    }

    /// <summary>
    /// 显示 HTML 预览：优先 WebView 渲染，失败则降级到 ReverseMarkdown → 控件树。
    /// </summary>
    public async Task ShowHtmlPreview(string filePath)
    {
        _textPreviewBytes = await File.ReadAllBytesAsync(filePath);
        var (html, _) = DecodePreviewBytes();
        OnPropertyChanged(nameof(CurrentDetectedEncodingName));
        OnPropertyChanged(nameof(HasDetectedEncoding));
        OnPropertyChanged(nameof(DetectedEncodingDisplay));

        // Pre-compute fallback markdown in parallel
        var fallbackMarkdownTask = Task.Run(() =>
        {
            var converter = new Converter();
            return converter.Convert(html);
        });

        // Write HTML to temp file for WebView navigation
        // (NativeWebView doesn't support data: URIs)
        CleanupHtmlTempFile();
        var tempHtmlPath = Path.Combine(
            Path.GetTempPath(), "MantisZip", "Preview",
            $"preview_{Guid.NewGuid():N}.html");
        try
        {
            var dir = Path.GetDirectoryName(tempHtmlPath);
            if (dir != null && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            // 根据安全设置注入 CSP
            var settings = AppSettings.Load();
            var cspParts = new List<string>();
            cspParts.Add(settings.AllowExternalResources ? "default-src * data: blob:" : "default-src 'self' data: blob:");
            // style-src 显式放行内联样式（<style> 块与 style="" 属性）；不加此指令会回退到 default-src（无 'unsafe-inline'），导致页面自身样式全被拦
            cspParts.Add(settings.AllowExternalResources ? "style-src 'unsafe-inline' * data: blob:" : "style-src 'unsafe-inline' 'self' data: blob:");
            cspParts.Add(settings.AllowJavaScript ? "script-src 'self' 'unsafe-inline'" : "script-src 'none'");
            cspParts.Add("frame-src 'none'");
            var csp = string.Join("; ", cspParts);
            var secureHtml = InjectCspMeta(html, csp);
            await File.WriteAllTextAsync(tempHtmlPath, secureHtml);
            _currentHtmlTempPath = tempHtmlPath;

            HtmlWebViewUri = tempHtmlPath;
            HtmlSourceContent = html;
            IsWebViewVisible = true;
            IsFallbackActive = false;
            PreviewType = PreviewType.Html;
            IsPreviewVisible = true;
            IsToolbarVisible = true;
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowHtmlPreview: WebView failed ({ex.Message}), falling back to ReverseMarkdown");
            CleanupHtmlTempFile();
            var markdown = await fallbackMarkdownTask;
            var panel = MarkdownPreviewBuilder.Build(markdown);
            MarkdownPreviewPanel = panel;
            IsWebViewVisible = false;
            IsFallbackActive = true;
            PreviewType = PreviewType.Html;
            IsPreviewVisible = true;
            IsToolbarVisible = true;
        }
    }

    /// <summary>
    /// HTML 预览降级（直接使用内存中已解码的 HTML 源码）：ReverseMarkdown → Markdown → 控件树。
    ///
    /// 供 PreviewPanel 的 WebView 守卫在 WebView2 不可用时调用：此时 HTML 源码已在
    /// <see cref="HtmlSourceContent"/> 中，无需再读临时文件 —— 因此不依赖任何文件路径，
    /// 也不会因为传入压缩包内部条目路径（并非真实文件）而静默失败。
    /// 全同步执行，避免 fire-and-forget 吞掉异常。
    /// </summary>
    public void ShowHtmlFallbackFromSource(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            ShowUnsupported();
            return;
        }

        try
        {
            CleanupHtmlTempFile();
            var markdown = new Converter().Convert(html);
            RebuildMarkdown(markdown);
            IsWebViewVisible = false;
            IsFallbackActive = true;
            PreviewType = PreviewType.Html;
            IsPreviewVisible = true;
            IsToolbarVisible = true;
        }
        catch (Exception ex)
        {
            // 降级路径本身失败：只能落到「不支持预览」，绝不让异常冒泡
            App.DebugLog($"ShowHtmlFallbackFromSource failed: {ex.GetType().Name}: {ex.Message}");
            ShowUnsupported();
        }
    }

    /// <summary>显示 Markdown 预览（路径版：回落与既有调用方使用，内部转调内存版）。</summary>
    public void ShowMarkdownPreview(string filePath)
        => ShowMarkdownPreview(File.ReadAllBytes(filePath), Path.GetFileName(filePath));

    /// <summary>
    /// 显示 Markdown 预览（内存版，路径版保留给回落）：字节直接解码后走同一套
    /// <see cref="MarkdownPreviewBuilder"/> 控件树构建路径，不落盘。
    /// </summary>
    /// <param name="bytes">条目完整字节（不做截断）。</param>
    /// <param name="entryName">条目名，仅用于日志定位。</param>
    public void ShowMarkdownPreview(byte[] bytes, string entryName)
    {
        App.DebugLog($"[PRV] ShowMarkdownPreview(bytes): {entryName}, {bytes.Length} bytes");
        _textPreviewBytes = bytes;
        var (markdown, _) = DecodePreviewBytes();
        RebuildMarkdown(markdown);
        OnPropertyChanged(nameof(CurrentDetectedEncodingName));
        OnPropertyChanged(nameof(HasDetectedEncoding));
        OnPropertyChanged(nameof(DetectedEncodingDisplay));
        PreviewType = PreviewType.Markdown;
        IsPreviewVisible = true;
        IsToolbarVisible = true;
        IsWebViewVisible = false;
    }

    /// <summary>
    /// 显示暂不支持预览提示。
    /// </summary>
    public void ShowUnsupported(string? message = null)
    {
        TextContent = message ?? LocalizationManager.T("Preview_Unsupported");
        PreviewType = PreviewType.Unsupported;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
    }

    /// <summary>
    /// 显示加密文件名压缩包需输入密码提示。
    /// 显示锁图标 + "需输入密码预览" 文案 + "输入密码" 按钮。
    /// </summary>
    public void ShowNeedsPassword(string fileName)
    {
        TextContent = LocalizationManager.T("Preview_EncryptedFilename", fileName);
        PreviewType = PreviewType.NeedsPassword;
        IsPreviewVisible = true;
        IsToolbarVisible = false;
        // IsPasswordRequired = true; // 可选：用于 UI 绑定显示"输入密码"按钮
    }

    /// <summary>
    /// Phase 1 填充通用文件信息。只渲染通用 section，不碰格式 section。
    /// 格式 section 留空并设置 IsFormatPending=true，等 Phase 2 的 ShowXxx 填充。
    /// </summary>
    public void UpdateCommonMetadata(
        string fileName,
        string fileSize,
        string? compressedSize,
        string compressionRatio,
        string modifiedDate)
    {
        FileName = fileName;
        FileSize = fileSize;
        CompressedSize = compressedSize ?? string.Empty;
        CompressionRatio = compressionRatio;
        ModifiedDate = modifiedDate;
        IsInfoPanelVisible = true;

        CurrentCommonValues = new Dictionary<string, string?>
        {
            [MetadataKeys.FileName] = fileName,
            [MetadataKeys.FileSize] = fileSize,
            [MetadataKeys.CompressedSize] = compressedSize,
            [MetadataKeys.CompressionRatio] = compressionRatio,
            [MetadataKeys.FileModifiedDate] = modifiedDate,
        };

        MetadataHelper.RenderCommonToViewModel(this, CurrentCommonValues);
    }

    /// <summary>
    /// 将格式字段与 Phase 1 保存的通用字段合并，供渲染使用。
    /// 格式字段优先（可覆盖通用字段的同名键）。
    /// </summary>
    internal Dictionary<string, string?> MergeWithCommon(Dictionary<string, string?> formatValues)
    {
        var merged = new Dictionary<string, string?>();
        if (CurrentCommonValues != null)
        {
            foreach (var kv in CurrentCommonValues)
                merged[kv.Key] = kv.Value;
        }
        foreach (var kv in formatValues)
            merged[kv.Key] = kv.Value;
        return merged;
    }

    public void Clear()
    {
        PreviewType = PreviewType.None;
        TextContent = string.Empty;
        HeaderText = string.Empty;
        PeTitle = string.Empty;
        CsvData = null;
        FormatMetadata.Clear();
        CommonSections.Clear();
        FormatSections.Clear();
        IsFormatPending = false;
        HasFormatSections = false;
        ContentTopItems.Clear();
        PreviewHeaderText = string.Empty;
        PreviewImage = null;
        ImageWidth = 0;
        ImageHeight = 0;
        _pdfDocument?.Dispose();
        _pdfDocument = null;
        _pdfTotalPages = 0;
        _pdfRenderScale = 1.0f;
        PdfCurrentPage = 1;
        PdfPageInfo = string.Empty;
        MarkdownPreviewPanel = null;
        HtmlWebViewUri = string.Empty;
        CleanupHtmlTempFile();
        IsWebViewVisible = false;
        IsFallbackActive = false;
        IsHtmlSourceVisible = false;
        HtmlSourceContent = string.Empty;
        IsHtmlSourceMode = false;
        DocxOutline.Clear();
        DocxContentPanel = null;
        DocxNoOutlineText = string.Empty;
        XlsxData = null;
        _xlsxDataTable = null;
        PptxSlides.Clear();
        PptxTotalSlides = 0;
        PptxCurrentSlide = 1;
        CurrentSlideItems = null;
        TorrentTreeRoots.Clear();
        SqliteTableData = null;
        SqliteTableNames.Clear();
        SelectedTableIndex = 0;
        _lastPreviewFilePath = null;
        StopGifTimer();
        _gifFrames = null;
        IsAnimationFrameLimited = false;
        AnimationFrameLimitNotice = string.Empty;
        _limitedTotalFrameCount = null;
        FontFamily = global::Avalonia.Media.FontFamily.Default;
        IsPreviewVisible = false;
        IsToolbarVisible = false;
        ZoomLevel = 1.0;
        FontSize = 13;
        IsTransparencyBgShown = false;
        IsFlattenAlpha = false;
        _originalPreviewImage = null;
        _skOriginalPreview?.Dispose();
        _skOriginalPreview = null;

        // Reset info panel
        FileName = string.Empty;
        FileSize = string.Empty;
        CompressedSize = string.Empty;
        CompressionRatio = string.Empty;
        ModifiedDate = string.Empty;
        IsInfoPanelVisible = false;
        IsLoadingPreview = false;
        LoadingFileName = string.Empty;
    }

    /// <summary>
    /// Switch to loading state: clear old content, show loading indicator with file name.
    /// Phase 1 of two-phase preview — called immediately when user selects a new file.
    /// </summary>
    public void ShowLoading(string? fileName = null)
    {
        // Reuse Clear() to reset all preview state, then override for loading phase.
        // This avoids duplicated reset logic — Clear() and ShowLoading() stay in sync.
        Clear();
        LoadingFileName = fileName ?? string.Empty;
        IsLoadingPreview = true;
        IsPreviewVisible = true;
    }

    // ── 预览面板「输入密码」按钮 ──

    [RelayCommand(CanExecute = nameof(EnterPasswordCommandCanExecute))]
    private async Task EnterPasswordCommandExecuted()
    {
        if (ShowPasswordDialog == null || CurrentPreviewFilePath == null) return;

        var response = await ShowPasswordDialog(CurrentPreviewFilePath);
        if (response?.Password != null)
        {
            // 保存密码到会话缓存，后续自动重试
            var sessionKey = GetSessionPasswordKey(CurrentPreviewFilePath, PreviewType.None) ?? string.Empty;
            SessionPasswordCache[sessionKey] = response.Password;

            // 持久化到密码库（用户勾选了"保存到密码库"）
            if (response.SavePermanently && PasswordService != null)
            {
                var saved = PasswordService.TrySavePassword(
                    response.Password,
                    CurrentPreviewFilePath,
                    response.Patterns,
                    response.Description);
                System.Diagnostics.Debug.WriteLine(
                    $"TrySavePassword (PreviewPanel): savePermanently=true, result={saved}, path={CurrentPreviewFilePath}");
            }
            else if (response.SavePermanently && PasswordService == null)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"TrySavePassword (PreviewPanel): savePermanently=true but PasswordService is NULL — cannot save");
            }

            // 通知 MainWindowViewModel 用新密码重新触发预览
            PasswordEntered?.Invoke();
        }
    }

    private static string? GetSessionPasswordKey(string? filePath, PreviewType format)
    {
        return filePath != null ? $"{filePath}|{format}" : null;
    }

    /// <summary>会话级密码缓存，避免重复输入相同压缩包的密码。</summary>
    internal static Dictionary<string, string> SessionPasswordCache { get; } = new();

}

/// <summary>
/// 种子文件树节点，支持展开/折叠。
/// </summary>
public class TorrentTreeNode : INotifyPropertyChanged
{
    public string Name { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long Size { get; set; }
    public string SizeDisplay => IsDirectory ? string.Empty : FormatUtil.FormatSize(Size);
    public ObservableCollection<TorrentTreeNode> Children { get; set; } = [];

    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// DOCX 文档大纲条目，用于左右分栏预览。
/// BlockIndex 指向全文控件树（DocxContentPanel.Children）中的块索引，用于点击跳转。
/// </summary>
public class DocxOutlineItem
{
    public string Text { get; set; } = string.Empty;
    public int Level { get; set; }
    public int BlockIndex { get; set; }
    public global::Avalonia.Thickness Indent => new global::Avalonia.Thickness((Level - 1) * 20, 2, 0, 2);
}

/// <summary>
/// PPTX 单张幻灯片的文本项集合（Canvas 按位置渲染）。
/// </summary>
public class PptxSlideModel
{
    public int SlideNumber { get; set; }
    public List<PptxTextItem> TextItems { get; set; } = [];
}

/// <summary>
/// PPTX 幻灯片内的单个文本形状（已按 Canvas 缩放比例转换坐标）。
/// </summary>
public class PptxTextItem
{
    public string Text { get; set; } = string.Empty;
    /// <summary>Canvas 左上角 X 坐标（px）。</summary>
    public double X { get; set; }
    /// <summary>Canvas 左上角 Y 坐标（px）。</summary>
    public double Y { get; set; }
    public double FontSize { get; set; } = 14;
    public bool IsBold { get; set; }
}

/// <summary>
/// PPTX 幻灯片文本解析器（<see cref="PreviewViewModel.ShowPptx"/> 专用）：
/// <list type="bullet">
/// <item><description>幻灯片顺序：以 presentation.xml 的 sldIdLst → rels 为权威播放顺序，兜底文件名数值序
/// （字符串字典序会把 slide10 排在 slide2 前面导致页码错位）。</description></item>
/// <item><description>占位符几何：slide 的 sp 无 xfrm 时，从引用的 slideLayout 中按 ph(type, idx) 匹配借位；
/// 布局中也没有则按 ph 类型给默认位置（标题靠上、正文下移）。只借几何，不渲染布局里的提示文字。</description></item>
/// <item><description>分组坐标：递归遍历 spTree/grpSp，累积 grpSp 变换
/// （<c>parent = off + (child - chOff) × ext/chExt</c>）把子形状坐标换算到幻灯片坐标。</description></item>
/// </list>
/// </summary>
internal static class PptxParser
{
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>按 presentation.xml sldIdLst 顺序排列幻灯片条目；解析失败回退文件名数值序。</summary>
    public static List<ZipArchiveEntry> OrderSlidesByPresentation(ZipArchive archive, List<ZipArchiveEntry> slideEntries)
    {
        try
        {
            var presEntry = archive.GetEntry("ppt/presentation.xml");
            var relsEntry = archive.GetEntry("ppt/_rels/presentation.xml.rels");
            if (presEntry == null || relsEntry == null) return FallbackOrder(slideEntries);

            XDocument presDoc, relsDoc;
            using (var s = presEntry.Open()) presDoc = XDocument.Load(s);
            using (var s = relsEntry.Open()) relsDoc = XDocument.Load(s);

            // rels: rId → 幻灯片文件（只保留 slide 类型，排除 slideMaster/slideLayout）
            var targets = relsDoc.Root!.Elements(Rel + "Relationship")
                .Where(e => e.Attribute("Type")?.Value.EndsWith("/slide") == true)
                .ToDictionary(e => e.Attribute("Id")?.Value ?? "", e => e.Attribute("Target")?.Value ?? "");

            var ordered = new List<ZipArchiveEntry>();
            foreach (var sldId in presDoc.Descendants(P + "sldId"))
            {
                var rid = sldId.Attribute(R + "id")?.Value;
                if (rid == null || !targets.TryGetValue(rid, out var target) || string.IsNullOrEmpty(target)) continue;
                var fileName = target.Contains('/') ? target[(target.LastIndexOf('/') + 1)..] : target;
                var entry = slideEntries.FirstOrDefault(e => e.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase));
                if (entry != null && !ordered.Contains(entry)) ordered.Add(entry);
            }
            if (ordered.Count > 0) return ordered;
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowPptx: failed to read presentation slide order: {ex.Message}");
        }
        return FallbackOrder(slideEntries);
    }

    /// <summary>解析 slide 引用的 slideLayout 中所有占位符几何（键 = ph type+idx，值 = xfrm/off 位置 EMU）。</summary>
    public static Dictionary<string, (double X, double Y)> LoadPlaceholderGeometries(ZipArchive archive, ZipArchiveEntry slideEntry)
    {
        var result = new Dictionary<string, (double X, double Y)>();
        try
        {
            var relsEntry = archive.GetEntry($"ppt/slides/_rels/{slideEntry.Name}.rels");
            if (relsEntry == null) return result;

            XDocument relsDoc;
            using (var s = relsEntry.Open()) relsDoc = XDocument.Load(s);
            var layoutTarget = relsDoc.Root!.Elements(Rel + "Relationship")
                .FirstOrDefault(e => e.Attribute("Type")?.Value.EndsWith("/slideLayout") == true)
                ?.Attribute("Target")?.Value;
            if (string.IsNullOrEmpty(layoutTarget)) return result;

            var layoutEntry = archive.GetEntry(ResolveRelative("ppt/slides/", layoutTarget));
            if (layoutEntry == null) return result;

            XDocument layoutDoc;
            using (var s = layoutEntry.Open()) layoutDoc = XDocument.Load(s);

            foreach (var sp in layoutDoc.Descendants(P + "sp"))
            {
                var ph = sp.Descendants(P + "ph").FirstOrDefault();
                if (ph == null) continue;
                var off = sp.Descendants(A + "xfrm").FirstOrDefault()?.Descendants(A + "off").FirstOrDefault();
                if (off == null) continue;
                if (double.TryParse(off.Attribute("x")?.Value, out var x) &&
                    double.TryParse(off.Attribute("y")?.Value, out var y))
                {
                    result[PlaceholderKey(ph)] = (x, y);
                }
            }
        }
        catch (Exception ex)
        {
            App.DebugLog($"ShowPptx: failed to load layout placeholder geometry: {ex.Message}");
        }
        return result;
    }

    /// <summary>
    /// 递归遍历 spTree/grpSp，提取文本形状并换算到幻灯片坐标。
    /// baseX/baseY/baseScaleX/baseScaleY 为祖先分组累积的变换（slide = base + child × baseScale）。
    /// </summary>
    public static void WalkShapes(XElement container, double baseX, double baseY, double baseScaleX, double baseScaleY,
        long slideWidthEmu, long slideHeightEmu, double pxScale,
        Dictionary<string, (double X, double Y)> layoutGeometries, PptxSlideModel model)
    {
        foreach (var sp in container.Elements(P + "sp"))
        {
            // 形状内所有 a:t 文本（保留段落间换行）
            var text = string.Join("\n",
                sp.Descendants(A + "p")
                    .Select(pPara => string.Concat(pPara.Descendants(A + "t").Select(t => t.Value)))
                    .Where(v => !string.IsNullOrWhiteSpace(v)));
            if (string.IsNullOrWhiteSpace(text)) continue;

            // 坐标：自身 xfrm 优先；无则尝试 layout 占位符几何；再无按 ph 类型给默认位置
            double emuX, emuY;
            if (!TryGetShapeOffset(sp, out emuX, out emuY))
            {
                var ph = sp.Descendants(P + "ph").FirstOrDefault();
                if (ph != null)
                {
                    var key = PlaceholderKey(ph);
                    if (layoutGeometries.TryGetValue(key, out var geom))
                    {
                        emuX = geom.X;
                        emuY = geom.Y;
                    }
                    else
                    {
                        // 布局中也找不到：按占位符类型给默认位置，保证文字可见
                        var phType = ph.Attribute("type")?.Value;
                        emuX = slideWidthEmu * 0.06;
                        emuY = slideHeightEmu * (phType == "title" ? 0.05 : 0.35);
                    }
                }
                else continue; // 无 xfrm 且非占位符，无法定位，跳过
            }

            // 分组变换累积后映射到幻灯片坐标
            double slideX = baseX + emuX * baseScaleX;
            double slideY = baseY + emuY * baseScaleY;

            // 字体属性：首个 run 的 rPr（sz 单位 = 1/100 pt，b="1" 加粗）
            double fontSize = 14;
            bool isBold = false;
            var rPr = sp.Descendants(A + "rPr").FirstOrDefault();
            if (rPr != null)
            {
                if (double.TryParse(rPr.Attribute("sz")?.Value, out var sz) && sz > 0)
                    fontSize = sz / 100.0;
                isBold = rPr.Attribute("b")?.Value == "1";
            }

            model.TextItems.Add(new PptxTextItem
            {
                Text = text,
                X = Math.Round(slideX * pxScale),
                Y = Math.Round(slideY * pxScale),
                FontSize = Math.Clamp(fontSize, 8, 72),
                IsBold = isBold,
            });
        }

        // 递归进入分组：累积 grpSp 变换（child 坐标 → 父坐标 → 幻灯片坐标）
        foreach (var grp in container.Elements(P + "grpSp"))
        {
            var xfrm = grp.Descendants(A + "xfrm").FirstOrDefault();
            if (xfrm == null) continue;
            var off = xfrm.Descendants(A + "off").FirstOrDefault();
            var ext = xfrm.Descendants(A + "ext").FirstOrDefault();
            var chOff = xfrm.Descendants(A + "chOff").FirstOrDefault();
            var chExt = xfrm.Descendants(A + "chExt").FirstOrDefault();
            double goffX = 0, goffY = 0, gextCX = 0, gextCY = 0, chOffX = 0, chOffY = 0, chExtCX = 0, chExtCY = 0;
            double.TryParse(off?.Attribute("x")?.Value, out goffX);
            double.TryParse(off?.Attribute("y")?.Value, out goffY);
            double.TryParse(ext?.Attribute("cx")?.Value, out gextCX);
            double.TryParse(ext?.Attribute("cy")?.Value, out gextCY);
            double.TryParse(chOff?.Attribute("x")?.Value, out chOffX);
            double.TryParse(chOff?.Attribute("y")?.Value, out chOffY);
            double.TryParse(chExt?.Attribute("cx")?.Value, out chExtCX);
            double.TryParse(chExt?.Attribute("cy")?.Value, out chExtCY);

            double sX = chExtCX > 0 ? gextCX / chExtCX : 1;
            double sY = chExtCY > 0 ? gextCY / chExtCY : 1;
            double nextBaseX = baseX + (goffX - chOffX * sX) * baseScaleX;
            double nextBaseY = baseY + (goffY - chOffY * sY) * baseScaleY;

            WalkShapes(grp, nextBaseX, nextBaseY, baseScaleX * sX, baseScaleY * sY,
                slideWidthEmu, slideHeightEmu, pxScale, layoutGeometries, model);
        }
    }

    private static bool TryGetShapeOffset(XElement sp, out double x, out double y)
    {
        x = 0;
        y = 0;
        var off = sp.Descendants(A + "xfrm").FirstOrDefault()?.Descendants(A + "off").FirstOrDefault();
        if (off == null) return false;
        bool okX = double.TryParse(off.Attribute("x")?.Value, out x);
        bool okY = double.TryParse(off.Attribute("y")?.Value, out y);
        return okX && okY;
    }

    /// <summary>占位符匹配键：type + idx（空 idx 与空 idx 匹配，如标题占位符）。</summary>
    private static string PlaceholderKey(XElement ph)
    {
        var type = ph.Attribute("type")?.Value ?? "";
        var idx = ph.Attribute("idx")?.Value ?? "";
        return $"{type}\u0001{idx}";
    }

    private static List<ZipArchiveEntry> FallbackOrder(List<ZipArchiveEntry> slideEntries)
        => slideEntries
            .OrderBy(e => TryParseSlideNumber(e.Name))
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static int TryParseSlideNumber(string name)
    {
        var m = Regex.Match(name, @"slide(\d+)\.xml", RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : int.MaxValue;
    }

    /// <summary>把相对 rels Target（如 ../slideLayouts/slideLayout4.xml）解析为压缩包内绝对路径。</summary>
    private static string ResolveRelative(string baseDir, string relative)
    {
        var segments = new List<string>();
        foreach (var part in $"{baseDir}/{relative}".Split('/'))
        {
            switch (part)
            {
                case ".." when segments.Count > 0: segments.RemoveAt(segments.Count - 1); break;
                case "..":
                case ".":
                case "":
                    break;
                default:
                    segments.Add(part);
                    break;
            }
        }
        return string.Join('/', segments);
    }
}
