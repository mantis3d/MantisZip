using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MantisZip.Core;
using MantisZip.Core.FileFilter;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;

namespace MantisZip.UI.Avalonia.Models;

/// <summary>
/// 应用设置（存储于 %LOCALAPPDATA%\MantisZip\settings.json，便携模式为 exe 旁 Data/settings.json）
/// JSON 格式与 WPF 版本兼容，但仅保留 Avalonia 版本使用的字段。
/// </summary>
public class AppSettings
{
    // ===== 压缩 =====
    public string DefaultFormat { get; set; } = "zip";
    public int DefaultLevel { get; set; } = 5;
    public string ZipEncoding { get; set; } = "utf-8";

    /// <summary>
    /// 打开压缩包时文件名（条目名）的默认读取代码页键，见 <see cref="MantisZip.Core.Utils.NameEncodingCatalog"/>。
    /// "auto" 走引擎内启发式（bit 11 → CJK 判定 → GBK 重试）；主工具栏的代码页下拉可对单个压缩包临时覆盖。
    /// </summary>
    public string ReadNameEncoding { get; set; } = "auto";
    public string SevenZipCompressionMethod { get; set; } = "LZMA2";
    public bool SevenZipSolid { get; set; } = true;
    public string SevenZipSolidBlockSize { get; set; } = "";
    /// <summary>
    /// 7z 字典大小：""=默认，或 "64m" / "256m" / "1g" / "4g"（CustomParameters["d"] 直传 7z.dll）。
    /// 旧版为 int 字节值，经 <see cref="LegacyIntToSizeStringConverter"/> 兼容读取。
    /// </summary>
    [JsonConverter(typeof(LegacyIntToSizeStringConverter))]
    public string SevenZipDictionarySize { get; set; } = "";
    public int SevenZipNumFastBytes { get; set; } = 0;
    public string SevenZipMatchFinder { get; set; } = "";
    /// <summary>
    /// 7z 多线程压缩（mt=on）。默认 true，利用多核 CPU 并行压缩。
    /// 仅对 7z 格式有效。
    /// </summary>
    public bool SevenZipMultithreaded { get; set; } = true;

    // ===== 自适应压缩（三个独立开关） =====
    /// <summary>
    /// 自适应压缩：已压缩文件自动 Store。仅对 ZIP + Deflate/Deflate64 有效。
    /// 2026-11-08 按用户真机配置固化为**默认开启**（配套默认规则见 <see cref="GetDefaultAdaptiveOverrides"/>）。
    /// </summary>
    public bool AdaptiveCompression { get; set; } = true;

    /// <summary>魔数检测：自适应开启时，对大文件做魔数增强识别。自适应关闭时无效。</summary>
    public bool AdaptiveSmartDetect { get; set; }

    /// <summary>多线程压缩：所有可压缩文件走 SharpSevenZip mt=on。可与自适应同时开启。</summary>
    public bool MultiThreadedCompression { get; set; }

    /// <summary>
    /// 旧版自适应压缩模式（向后兼容反序列化）。
    /// 已废弃：新代码应使用 <see cref="AdaptiveCompression"/> + <see cref="AdaptiveSmartDetect"/> + <see cref="MultiThreadedCompression"/>。
    /// </summary>
    // CS0618 抑制：刻意保留旧枚举属性以读取旧 settings.json，Load() 中迁移为三个新开关
#pragma warning disable CS0618
    public AdaptiveCompressionMode AdaptiveCompressionMode { get; set; } = AdaptiveCompressionMode.Disabled;
#pragma warning restore CS0618

    /// <summary>【已废弃 · Phase 2 合并】多线程模式「仅存储格式」列表 —— 功能已并入「自适应规则」（Store 类规则）。仅保留用于旧配置迁移读取，迁移后清空。</summary>
    public List<string> MultiThreadedStoreFormatIds { get; set; } = new();

    /// <summary>用户自定义格式列表。</summary>
    public List<FormatDefinition> CustomFormats { get; set; } = new();

    /// <summary>用户自定义压缩级别覆盖规则。</summary>
    public List<AdaptiveOverrideRule> AdaptiveOverrides { get; set; } = new();

    /// <summary>
    /// 默认自适应规则集版本（2026-10-20 Phase 2 起）：0 = 旧版默认规则集（含 svg/tar/wav 等未压缩格式），
    /// 1 = 与 SSOT 对齐后的默认规则集。加载时按版本迁移旧持久化数据。
    /// </summary>
    public int AdaptiveOverridesDefaultsVersion { get; set; } = 0;

    public string ZipCompressionMethod { get; set; } = "deflate";
    public string ZipEncryptionMethod { get; set; } = "aes256";
    public bool SevenZipEncryptHeaders { get; set; } = true;
    /// <summary>压缩时输出文件已存在（文件冲突）的默认处理：ask / overwrite / add / rename / skip</summary>
    public string CompressFileConflictAction { get; set; } = "ask";

    // ===== 包内根目录（v0.5.8）=====
    // 四态：Original / SmartStrip / SmartWrap / AlwaysWrap。存 int 而不是枚举字符串，
    // 与 ArchiveRootPolicy.RootDirectoryMode 的数值绑定（那边注释已声明数值是持久化契约）。

    /// <summary>压缩端「包内根目录」默认值。</summary>
    public RootDirectoryMode CompressRootMode { get; set; } = RootDirectoryMode.Original;

    /// <summary>
    /// 压缩端套根时的默认根名。出厂值 <c>{parent}</c>：单源取源的上级目录名、多源取公共父目录名
    /// —— 与「包名默认模板 <c>{name:auto}</c>」在单源时给出同一个名字，用户不会看到
    /// 「包叫 photos、里面一层叫 photos」之外的意外差异。
    /// </summary>
    /// <remarks>
    /// 留空（用户主动清空）仍然回落「压缩包文件名去扩展名」，与引入模板前逐字节一致；
    /// 这是显式留空的语义，不再是出厂默认。
    /// <para>
    /// 出厂值改成本模板之前写盘的文件里还留着 <c>""</c>，读盘不会自动补 —— 由
    /// <see cref="MigrateCompressRootNameDefaults"/> 按版本号一次性补齐，否则界面写着
    /// 「默认 {parent}」而实际按压缩包文件名推导。
    /// </para>
    /// </remarks>
    public string CompressRootName { get; set; } = "{parent}";

    /// <summary>
    /// 根目录名默认值的迁移版本：0 = 0.5.8 之前写盘的文件，1 = 已按 <c>{parent}</c> 出厂默认对齐。
    /// </summary>
    /// <remarks>
    /// 用版本号而不是「值是否为空」判定：用户之后在 0.5.9+ 主动清空时，版本号会随值一起落盘，
    /// 下次启动不会再被补回 <c>{parent}</c>。仅凭空串无法区分「旧版遗留」与「用户刻意清空」。
    /// </remarks>
    public int CompressRootNameDefaultsVersion { get; set; } = 0;

    /// <summary>
    /// 根目录名预设（压缩对话框与设置页共用同一份，增删即时持久化，最多
    /// <see cref="MaxRootNamePresets"/> 条）。
    /// </summary>
    /// <remarks>
    /// **不和 <see cref="FileNameTemplatePresets"/> 共用一份**：两套模板的占位符集合不同
    /// （根名只有 <c>{name}</c> <c>{parent}</c> <c>{date}</c> <c>{datetime}</c> <c>{archive}</c>，
    /// 没有 <c>{ext}</c> 与 <c>{seq}</c>）。共库会让用户在根名框里选到带 <c>{ext}</c> 的预设，
    /// 选中即红框报错。类型复用 <see cref="FileNameTemplatePreset"/> 是因为它只是
    /// 「名字 + 模板正文」两个字段的载体，没有文件名专属语义。
    /// </remarks>
    public List<FileNameTemplatePreset> RootNamePresets { get; set; } = new();

    /// <summary>根目录名预设条数上限（与文件名模板预设、文件过滤预设保持一致）。</summary>
    public const int MaxRootNamePresets = 20;

    /// <summary>解压端「压缩包顶层目录」默认值。</summary>
    /// <remarks>
    /// 默认 <see cref="RootDirectoryMode.SmartWrap"/>（智能加根，v0.5.8 第二项改）：配合
    /// 对话框默认落点 = 父目录，散装包会落在 <c>父目录\包名\</c>、单根包复用包自带的根。
    /// 这条不变式是「每个包解压后必然落在一个顶层文件夹里」。想回到「平铺到目标目录」就选「原样」。
    /// </remarks>
    public RootDirectoryMode ExtractRootMode { get; set; } = RootDirectoryMode.SmartWrap;

    /// <summary>
    /// 智能解压（菜单 / 工具栏 / 右键 / 双击关联）的根策略，只有两档：
    /// <see cref="RootDirectoryMode.SmartWrap"/>（智能加根，默认）与
    /// <see cref="RootDirectoryMode.SmartStrip"/>（智能去根）。
    /// </summary>
    /// <remarks>
    /// 两档的落点目录都是压缩包所在父目录，只换根策略。读值时必须过
    /// <see cref="MantisZip.Core.Utils.ArchiveRootPolicy.NormalizeSmartExtractMode"/>：
    /// 这个字段可能被手改成其它值，直接当四态用会让智能解压退化成「原样」。
    /// </remarks>
    public RootDirectoryMode SmartExtractRootMode { get; set; } = RootDirectoryMode.SmartWrap;

    // ===== 压缩文件名模板（v0.5.7）=====
    // 三个入口各记一份默认值：项目里「压缩到此处/右键压缩」与「分别压缩」的命名诉求差别很大，
    // 一个全局默认值会互相拖累。空串 = 不启用（行为与引入前逐字节一致）。

    /// <summary>压缩对话框（手动/合并/分别都走它）的文件名模板默认值。</summary>
    public string FileNameTemplateDialog { get; set; } = "";

    /// <summary>右键「快速压缩到此」等无对话框入口的文件名模板默认值。</summary>
    public string FileNameTemplateQuick { get; set; } = "";

    /// <summary>CLI <c>--compress-separate</c> 的文件名模板默认值。</summary>
    public string FileNameTemplateSeparate { get; set; } = "";

    /// <summary>命名预设（在压缩对话框里增删，最多 20 条）。</summary>
    public List<FileNameTemplatePreset> FileNameTemplatePresets { get; set; } = new();

    /// <summary>命名预设条数上限（与文件过滤预设保持一致）。</summary>
    public const int MaxFileNameTemplatePresets = 20;

    /// <summary>
    /// 添加命名预设（同名覆盖、上限 <see cref="MaxFileNameTemplatePresets"/> 条）。
    /// 同名覆盖而不是静默忽略：用户改了模板再存同一个名字，期望是更新而多出一条。
    /// </summary>
    public bool AddFileNameTemplatePreset(FileNameTemplatePreset preset)
    {
        if (preset is null || string.IsNullOrWhiteSpace(preset.Name) || string.IsNullOrWhiteSpace(preset.Template))
            return false;

        var existing = FileNameTemplatePresets.FindIndex(
            p => string.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            FileNameTemplatePresets[existing] = preset;
            return true;
        }

        if (FileNameTemplatePresets.Count >= MaxFileNameTemplatePresets) return false;
        FileNameTemplatePresets.Add(preset);
        return true;
    }

    /// <summary>按名字删除命名预设；返回是否真的删掉了。</summary>
    public bool RemoveFileNameTemplatePreset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return FileNameTemplatePresets.RemoveAll(
            p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    /// <summary>
    /// 添加根目录名预设（同名覆盖、上限 <see cref="MaxRootNamePresets"/> 条）。
    /// 语义与 <see cref="AddFileNameTemplatePreset"/> 一致，只是落点换成独立的那份库。
    /// </summary>
    public bool AddRootNamePreset(FileNameTemplatePreset preset)
    {
        if (preset is null || string.IsNullOrWhiteSpace(preset.Name) || string.IsNullOrWhiteSpace(preset.Template))
            return false;

        var existing = RootNamePresets.FindIndex(
            p => string.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            RootNamePresets[existing] = preset;
            return true;
        }

        if (RootNamePresets.Count >= MaxRootNamePresets) return false;
        RootNamePresets.Add(preset);
        return true;
    }

    /// <summary>按名字删除根目录名预设；返回是否真的删掉了。</summary>
    public bool RemoveRootNamePreset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return RootNamePresets.RemoveAll(
            p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    // ===== 分卷 =====
    public string SplitSizeTag { get; set; } = "0";
    public string CustomSplitSizeMB { get; set; } = "";

    // ===== 解压 =====
    public string ExtractDestination { get; set; } = "ask"; // same-dir / desktop / last / ask
    public string FileConflictAction { get; set; } = "ask"; // overwrite / rename / skip / ask
    public bool OpenFolderAfterExtract { get; set; } = false;
    /// <summary>
    /// 压缩完成后打开输出所在目录并选中产物。
    /// 与 <see cref="OpenFolderAfterExtract"/> 对称：设置页给默认值，压缩对话框给本次运行初值，
    /// 进度窗口底部还能临时改（实例级，不回写设置）。
    /// </summary>
    public bool OpenFolderAfterCompress { get; set; } = false;
    public bool ExtractPreserveFullPath { get; set; } = false;
    /// <summary>
    /// 并行解压线程数（1 = 串行，>1 = 并行线程数）。
    /// 默认值 = Environment.ProcessorCount。
    /// </summary>
    public int ParallelExtractDegree { get; set; } = Environment.ProcessorCount;

    /// <summary>并行解压全局开关：false = 始终串行（线程数=1）。</summary>
    public bool EnableParallelExtract { get; set; } = true;

    /// <summary>智能并行度：true = 按磁盘类型/预测试自动选择线程数。</summary>
    public bool SmartParallelDegree { get; set; } = true;

    /// <summary>智能模式下 SSD 的线程数（1-16）。</summary>
    public int SmartSsdDegree { get; set; } = 12;

    /// <summary>智能模式下 HDD 的线程数（1-16）。</summary>
    public int SmartHddDegree { get; set; } = 8;

    /// <summary>大包预测试：≥1GB 压缩包先测最优线程数（仅智能模式生效）。</summary>
    public bool LargeArchivePreTest { get; set; } = true;

    // ===== 进度窗口 =====
    /// <summary>完成后自动关闭延时（秒，0–60；0 = 立即关闭）。📌/失败/测试流不受此影响（始终留窗）。</summary>
    public int AutoCloseDelaySeconds { get; set; } = 5;

    /// <summary>
    /// 进度窗口默认是否钉住（📌）：true = 一打开就钉住，完成/出错都等手动关闭。
    /// 由 <c>ProgressWindow</c> 构造时写入 VM 初始值；失败/测试流/批处理行失败的自动压钉是单向的，不受本项影响。
    /// </summary>
    public bool ProgressPinByDefault { get; set; } = false;

    // ===== 交互 =====
    public bool EnableDragExtract { get; set; } = true;
    /// <summary>拖拽覆盖层样式：plates（半透明深色底板，默认）/ dark（整体加深蒙层）</summary>
    public string DragOverlayStyle { get; set; } = "plates";
    /// <summary>双击压缩包时的行为：open / extract-here / smart-extract / extract-dialog</summary>
    public string DoubleClickAction { get; set; } = "open";
    /// <summary>双击打开阈值（字节），超过此大小弹出确认框。0 = 禁用双击打开。</summary>
    public long DoubleClickOpenThreshold { get; set; } = 10 * 1024 * 1024; // 默认 10 MB
    /// <summary>解压完成后将原压缩包移到回收站</summary>
    public bool DeleteArchiveAfterExtract { get; set; } = false;

    // ===== 上下文菜单 =====
    public bool EnableOpenMenu { get; set; } = true;
    public bool EnableCompressMenu { get; set; } = true;
    public bool EnableExtractMenu { get; set; } = true;
    public bool EnableQuickCompress { get; set; } = true;
    public bool EnableExtractHereMenu { get; set; } = true;
    public bool EnableExtractToNamedMenu { get; set; } = true;
    public bool EnableExtractToMenu { get; set; } = true;
    public bool EnableSmartExtractMenu { get; set; } = true;
    public bool EnableCompressSeparate { get; set; } = true;
    public bool EnableCompressCombined { get; set; } = true;
    public bool ShowMenuIcons { get; set; } = true;
    /// <summary>
    /// 是否启用 COM 动态菜单（实验）。
    /// 默认 <c>false</c>：走静态级联菜单，不依赖 Explorer 加载 .NET COM 组件（issue #80）。
    /// 打开后进入「试用期」：级联兜底同时保留，直到 COM handler 上报心跳证明它真的画出了菜单。
    /// </summary>
    public bool EnableDynamicMenu { get; set; } = false;

    // ===== 高级 =====
    public string SevenZipPath { get; set; } = "";
    public bool PreserveDirectoryRoot { get; set; } = true;
    public bool CleanTempOnStartup { get; set; } = true;
    /// <summary>写入目标目录无权限时是否弹窗提权。false = 仅提示，不弹提权框。</summary>
    public bool AllowElevation { get; set; } = false;

    // ===== 预览 =====
    public bool EnableImagePreview { get; set; } = true;
    public bool EnableTextPreview { get; set; } = true;
    public long MaxTextPreviewBytes { get; set; } = 1 * 1024 * 1024; // 1 MB
    public int TextPreviewFontSize { get; set; } = 18;
    public int MaxTablePreviewRows { get; set; } = 100;
    public int MaxTablePreviewCols { get; set; } = 100;
    public long MaxPreviewFileSize { get; set; } = 20 * 1024 * 1024;
    public string TextPreviewFontFamily { get; set; } = "";
    public string TextEncodingPreference { get; set; } = "auto";
    public int FontPreviewFontSize { get; set; } = 24;
    public string FontPreviewSampleText { get; set; } = "The quick brown fox jumps over the lazy dog.\n0123456789\n天地玄黄 宇宙洪荒 日月盈昃 辰宿列张";
    public bool FontPreviewEnableLigature { get; set; } = true;
    public int PreviewPosition { get; set; } = 4;
    public string InfoPanelOrientation { get; set; } = "Vertical";
    public bool ShowPreviewInfoPanel { get; set; } = true;
    public bool ShowPreviewPanel { get; set; } = true;
    public bool EnableFormatDetection { get; set; } = true;
    public int PreviewHeadSize { get; set; } = 4096;

    // ===== HTML 预览安全 =====
    /// <summary>允许 HTML 预览中执行 JavaScript（默认禁止）。</summary>
    public bool AllowJavaScript { get; set; }
    /// <summary>允许 HTML 预览中加载外部资源（图片/CSS/字体等，默认禁止）。</summary>
    public bool AllowExternalResources { get; set; }
    /// <summary>允许 HTML 预览中点击链接导航到其他页面（默认禁止）。</summary>
    public bool AllowNavigation { get; set; }

    // ===== 密码管理 =====
    public bool ShowPasswordMatchNotification { get; set; } = true;
    public bool PasswordRevealByDefault { get; set; } = false;

    /// <summary>
    /// 密码相关控件的默认值（issue #87）。四项都只影响「窗口/对话框打开时的初始状态」，
    /// 用户在某次压缩里临时改动不会回写这里 —— 与其它设置项的语义不同，别把它当成实时状态。
    /// 默认值刻意与 v0.5.8 之前的硬编码行为逐项一致，没改过设置的老用户升级后行为不变。
    /// </summary>
    /// <summary>压缩设置窗加密页默认选中的密码模式："library"（密码库，默认）或 "new"（新密码）。</summary>
    public string PasswordModeDefault { get; set; } = "library";
    /// <summary>「自动产生规则」是否默认勾选（压缩设置窗与密码对话框共用）。</summary>
    public bool AutoGenerateRulesByDefault { get; set; } = true;
    /// <summary>「更新符合规则」是否默认勾选（压缩设置窗的密码库模式）。</summary>
    public bool UpdateMatchingRulesByDefault { get; set; } = true;
    /// <summary>密码对话框里「永久保存到密码库」是否默认勾选。</summary>
    public bool SavePermanentlyByDefault { get; set; } = false;

    // ===== 外观 =====
    /// <summary>主题：System=跟随系统 / Light=亮色 / Dark=暗色（三态）</summary>
    public string Theme { get; set; } = "System";
    public int MaxRecentFiles { get; set; } = 10;
    public string AppFontFamily { get; set; } = "";
    public string CompactnessMode { get; set; } = "Normal";
    /// <summary>
    /// 文件列表布局模式：Details=详情（默认，老用户界面不变）/ Tile=平铺 / Content=内容。
    /// 存枚举（JSON 里是 0/1/2；字段缺失或无法识别时落到默认值 Details）。
    /// 由 <c>MainWindowViewModel.LayoutMode</c> 读写（规则 23：有持久化就必须有运行时消费者）。
    /// </summary>
    public FileListLayoutMode FileListLayoutMode { get; set; } = FileListLayoutMode.Details;

    /// <summary>
    /// 主窗口列表是否显示**复选框列**（v0.5.6 `file-list-checkbox-selection`）。
    /// 默认 false = 与引入复选框之前的行为完全一致（单击高亮+预览、Ctrl/Shift 多选）。
    /// 由 <c>MainWindowViewModel.IsCheckboxMode</c> 读写（规则 23：有持久化就必须有运行时消费者）。
    /// </summary>
    public bool FileListCheckboxMode { get; set; } = false;

    // ===== 缩略图卡片（设置 → 外观 → 缩略图） =====
    /// <summary>
    /// 缩略图卡片是否显示 1px 外边框。默认 true（2026-11-08 按用户实际配置定为出厂默认）。
    /// 由 <c>App.ApplyThumbnailStyle()</c> 注入 <c>ThumbnailCardBorderThickness</c> 资源（规则 5 同款做法），
    /// 卡片模板用 DynamicResource 取值 ⇒ 改设置即时生效、无需重启。
    /// </summary>
    public bool ThumbnailShowBorder { get; set; } = true;

    /// <summary>
    /// 缩略图是否**保留透明背景**（默认 false = 垫 <see cref="ThumbnailBackdropColor"/> 实色；
    /// 2026-11-08 按用户实际配置定为出厂默认）。
    /// true = 透明 PNG/SVG 的透明区域露出列表底色；false = 垫底色。
    /// 注意语义：alpha 通道始终保留，这里只是决定「垫不垫底色」，不是重新解码。
    /// </summary>
    public bool ThumbnailUseTransparency { get; set; } = false;

    /// <summary>
    /// 不保留透明时垫的底色（#RRGGBB 或 #AARRGGBB）。默认 #7C818A（中性灰；
    /// 2026-11-08 按用户实际配置定为出厂默认，替代原白色）。
    /// 解析失败（手工改坏 settings.json）时由 <c>App.ApplyThumbnailStyle()</c> 回落白色。
    /// </summary>
    public string ThumbnailBackdropColor { get; set; } = "#7C818A";

    /// <summary>
    /// 缩略图卡片边长（像素）：96 = 小 / 128 = 中（默认，与引入该设置前一致）/ 160 = 大。
    /// 卡片、平铺格子、内容行左列均由此派生（<c>App.ApplyThumbnailStyle()</c> 注入三个资源）。
    /// **改变尺寸会改变缩略图解码目标边长**，因此 <see cref="Services.ThumbnailCache"/> 的 key 带尺寸，
    /// 且主窗口会清空已加载缩略图重新批量取一遍。
    /// </summary>
    public int ThumbnailSize { get; set; } = 128;

    // ── 卡片信息行显示状态（2026-11-06 访谈：交互唯一入口 = Tile/Content 假列头右键菜单；
    //    设置窗不加 UI；持久化重启恢复。命名 Tile/Content 前缀区分两模式独立配置 ──
    // 消费者（规则 23：加设置项必须当次接线）：App.ApplyThumbnailStyle / RefreshThumbnailRowResources
    // 注入行可见性资源 + 卡片迷你行/假列头模板的 {DynamicResource} 绑定。

    /// <summary>Tile 迷你信息行：大小行。默认开（访谈默认 大小+修改日期）。</summary>
    public bool TileRowShowSize { get; set; } = true;

    /// <summary>Tile 迷你信息行：压缩后大小行。默认关。</summary>
    public bool TileRowShowCompressedSize { get; set; } = false;

    /// <summary>Tile 迷你信息行：压缩率行。默认关。</summary>
    public bool TileRowShowRatio { get; set; } = false;

    /// <summary>Tile 迷你信息行：修改日期行（短日期 yyyy-MM-dd）。默认开。</summary>
    public bool TileRowShowDate { get; set; } = true;

    /// <summary>Content 元数据行：大小行。默认开（v0.5.6 起四行全显，保持观感）。</summary>
    public bool ContentRowShowSize { get; set; } = true;

    /// <summary>Content 元数据行：压缩后大小行。默认开。</summary>
    public bool ContentRowShowCompressedSize { get; set; } = true;

    /// <summary>Content 元数据行：压缩率行。默认开。</summary>
    public bool ContentRowShowRatio { get; set; } = true;

    /// <summary>Content 元数据行：修改日期行。默认开。</summary>
    public bool ContentRowShowDate { get; set; } = true;

    public string Language { get; set; } = "zh";
    /// <summary>
    /// 是否显示文件列表里的**数据条**（每行文字后那条表示相对占比的彩色横条）。
    /// 2026-10-22：用户界面文案已从「进度条」改名为「数据条 / Data Bars」（该横条表达的是
    /// 数据相对占比，不是任务进度）；**属性名保持不变** —— 它是 settings.json 的持久化键，
    /// 改名会导致老用户的设置读不到。
    /// </summary>
    public bool ShowProgressBars { get; set; } = true;
    /// <summary>进度窗口内容模式持久化（"simple"/"detailed"/"list"；默认 "detailed"）。</summary>
    public string ProgressContentMode { get; set; } = "detailed";
    /// <summary>进度窗口信息量分级持久化（"minimal"/"medium"/"full"；默认 "full"，2026-11-08 按用户配置固化）。</summary>
    public string ProgressInfoDensity { get; set; } = "full";
    /// <summary>
    /// 进度窗口视图档位持久化（"minimal"/"standard"/"detailed"/"full"/"list"；空串 = 老配置，由两个旧字段反推）。
    /// 五档取代了原先「内容模式 + 信息量分级」两套单选（issue #81 第 2 条）。
    /// </summary>
    public string ProgressDetailLevel { get; set; } = "";
    /// <summary>进度窗口宽度持久化（像素；默认 800，窗口 MinWidth=500 兜底）。</summary>
    public double ProgressWindowWidth { get; set; } = 800;

    // ===== 对话框几何（2026-10-30 新增） =====
    // 打开时恢复、关闭时写回；非法值（NaN / ∞ / ≤0）由 Services.WindowPlacement 统一回落，
    // 默认值 = 各窗口 XAML 里的初始尺寸，保证首次运行与老配置行为不变。
    // 注意：**主窗口不在此列** —— 它的尺寸/位置/最大化与列宽早已由 Models.WindowStateManager
    // 持久化到 window.json（MainWindow.axaml.cs:112 读、:492 关闭时写），再加一份会出现两个事实源。
    /// <summary>压缩设置窗宽度（像素；默认 1080）。</summary>
    public double CompressWindowWidth { get; set; } = 1080;
    /// <summary>压缩设置窗高度（像素；默认 860）。</summary>
    public double CompressWindowHeight { get; set; } = 860;
    /// <summary>压缩设置窗左侧设置列宽度（像素；默认 620，可用 GridSplitter 拖动）。</summary>
    public double CompressWindowLeftColumnWidth { get; set; } = 620;
    /// <summary>解压设置窗宽度（像素；默认 1180）。</summary>
    public double ExtractWindowWidth { get; set; } = 1180;
    /// <summary>解压设置窗高度（像素；默认 760）。</summary>
    public double ExtractWindowHeight { get; set; } = 760;
    /// <summary>解压设置窗左侧设置列宽度（像素；默认 620，可用 GridSplitter 拖动）。</summary>
    public double ExtractWindowLeftColumnWidth { get; set; } = 620;
    /// <summary>模态文件选择器宽度（像素；默认 1100）。高度按模式固定（420/500/620），故不持久化。</summary>
    public double PickerDialogWidth { get; set; } = 1100;
    /// <summary>设置窗宽度（像素；默认 900）。</summary>
    public double SettingsWindowWidth { get; set; } = 900;
    /// <summary>设置窗高度（像素；默认 640）。</summary>
    public double SettingsWindowHeight { get; set; } = 640;
    public bool SeparateDirBaseline { get; set; } = false;
    /// <summary>目录树：切换目录时自动展开到当前目录并收起其他分支。</summary>
    public bool AutoExpandTreeToCurrent { get; set; } = false;

    // ===== 文件关联 =====
    // 旧的逐格式开关：仅用于把老配置迁移进 AssocExtensions，新代码不再读写它们。
    public bool AssocZip { get; set; } = true;
    public bool Assoc7z { get; set; } = true;
    public bool AssocRar { get; set; } = true;
    public bool AssocTar { get; set; } = true;
    public bool AssocTarGz { get; set; } = true;
    public bool AssocGz { get; set; } = true;
    public bool AssocIso { get; set; } = false;

    /// <summary>用户添加的自定义扩展名（设置页里除内置格式之外的那些行，上限 20）。</summary>
    public List<string> CustomAssocExtensions { get; set; } = new();

    /// <summary>
    /// 已注册文件关联的扩展名集合（null = 老配置尚未迁移，取 <see cref="ArchiveExtensionCatalog.DefaultAssocExtensions"/>）。
    /// </summary>
    /// <remarks>
    /// 与 <see cref="OpenDialogExtensions"/> 是两个独立开关：这一项决定资源管理器里双击 / 图标归谁，
    /// 那一项只决定应用内「打开压缩包」对话框默认显示什么。
    /// </remarks>
    public List<string>? AssocExtensions { get; set; }

    /// <summary>
    /// 「打开压缩包」对话框筛选里显示的扩展名集合（null = 全部显示，即老配置的默认行为）。
    /// </summary>
    /// <remarks>取消勾选只影响对话框的默认筛选；拖拽 / 命令行 / 双击仍然能打开该格式。</remarks>
    public List<string>? OpenDialogExtensions { get; set; }

    // ===== 收藏夹 =====
    public List<string> FavoritePaths { get; set; } = new();

    // ===== 文件过滤 =====
    /// <summary>用户保存的过滤预设列表（上限 20 个）。内置预设由 <see cref="FileFilterPreset.GetBuiltInPresets"/> 提供。</summary>
    public List<FileFilterPreset> FilterPresets { get; set; } = new();

    /// <summary>添加用户预设（上限 20 个）。超过上限时静默忽略。</summary>
    public void AddPreset(FileFilterPreset preset)
    {
        if (FilterPresets.Count >= 20) return;
        FilterPresets.Add(preset);
    }

    // ===== 默认路径优先级 =====
    /// <summary>文件选择器初始路径的优先级顺序（不含桌面，桌面始终兜底）。值域: context / explorer / recent / custom。</summary>
    public List<string> DefaultPathOrder { get; set; } = new() { "context", "explorer", "recent", "custom" };
    /// <summary>手动路径值（对应 <see cref="DefaultPathOrder"/> 中的 "custom" 项）。留空 = 跳过该项。</summary>
    public string CustomDefaultPath { get; set; } = "";

    // ===== 文件选择器 =====
    /// <summary>PickItems 模式右侧累积面板宽度（像素）。0 = 未设置，使用默认宽度 260。</summary>
    public double PickItemsPanelWidth { get; set; }
    /// <summary>ExtractFolder 模式右侧解压预览面板宽度（像素）。0 = 未设置，使用默认宽度 260。</summary>
    public double ExtractFolderPanelWidth { get; set; }
    /// <summary>
    /// 左侧「路径切换面板」的标签名（<c>Controls.PathTab</c> 成员名，如 <c>Tree</c>）。
    /// 语义随 <see cref="PickerRememberTab"/> 变化：记住模式 = 上次关闭选择器时的标签（选择器负责写回）；
    /// 固定模式 = 设置里选定的固定标签（对话框内手动切换不会被记住）。
    /// 空值/未知值一律落回「收藏」标签，保证首次使用与旧配置文件行为一致。
    /// 注意：只影响面板标签，与 <see cref="DefaultPathOrder"/>（初始目录落点）无关。
    /// </summary>
    public string PickerSourceTab { get; set; } = "";
    /// <summary>
    /// 是否让文件选择器左侧「路径切换面板」记住上次使用的标签。
    /// true（默认）= 每次打开沿用上次关闭时的标签；false = 固定用 <see cref="PickerSourceTab"/> 指定的标签。
    /// </summary>
    public bool PickerRememberTab { get; set; } = true;

    // ===== 调试 =====
    public bool EnableDebugLogging { get; set; } = false;
    public string LogPrivacyMode { get; set; } = "extension";

    // ===== 自动更新 =====
    /// <summary>
    /// 自动检查更新的频率。存字符串（JSON 里可读、可手改），取值见
    /// <see cref="UpdateCheckFrequencyNames"/>；无法识别时按「每天」处理。
    /// </summary>
    public string UpdateCheckFrequency { get; set; } = "Daily";

    /// <summary>上次检查更新的时间（UTC）。JSON 走默认 ISO-8601 序列化，不需要自定义 converter。</summary>
    public DateTime? LastUpdateCheckTime { get; set; }

    /// <summary>用户选择「不再提示此版本」时记录的版本号。</summary>
    public string? LastSkippedVersion { get; set; }

    // ===== 持久化 =====
    /// <summary>便携模式：exe 同级存在 Portable.txt 时启用，设置路径重定向到 exe 旁 Data/ 目录。</summary>
    public static bool IsPortableMode { get; private set; }

    /// <summary>应用数据目录：便携模式 = exe 旁 Data/，否则 = %LOCALAPPDATA%\MantisZip。</summary>
    public static string DataDir => _dataDirOverride ?? _dataDir;

    private static string _dataDir = "";

    /// <summary>
    /// 测试重定向用的数据目录覆盖（见 <see cref="UseIsolatedSettingsFileForTests"/>）。
    /// 生产路径从不设置。之所以连它一起重定向：<c>recent.json</c> / <c>window.json</c> /
    /// <c>layout.json</c> / <c>metadata-panel.json</c> / <c>lifecycle.log</c> 全都从
    /// <see cref="DataDir"/> 拼路径，只护住 settings.json 的话，跑一次 ui-tests 依旧会改写
    /// 用户的「最近打开」「窗口布局」（2026-11-23 实测：三份文件 mtime 被刷新成同一秒）。
    /// </summary>
    private static string? _dataDirOverride;

    /// <summary>
    /// 临时文件根目录：便携模式 = exe 旁 Data/Temp/，普通模式 = %TEMP%/MantisZip/。
    /// 仅返回路径，不创建目录（调用点各自负责 <see cref="Directory.CreateDirectory"/>）。
    /// </summary>
    public static string GetTempDir() =>
        IsPortableMode
            ? Path.Combine(DataDir, "Temp")
            : Path.Combine(Path.GetTempPath(), "MantisZip");

    private static readonly string SettingsDir;
    private static readonly string SettingsFile;

    /// <summary>上一版设置副本后缀：每次 <see cref="Save"/> 覆盖前生成，读不出来时可回滚。</summary>
    private const string BackupSuffix = ".bak";

    /// <summary>损坏设置文件的留证后缀（改名成 settings.json.bad-时间戳）。</summary>
    private const string QuarantineSuffix = ".bad-";

    /// <summary>写入用的临时文件后缀（写完整再替换，避免半截 JSON）。</summary>
    private const string TempSuffix = ".tmp";

    static AppSettings()
    {
        IsPortableMode = File.Exists(Path.Combine(AppContext.BaseDirectory, "Portable.txt"));

        if (IsPortableMode)
        {
            var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
            Directory.CreateDirectory(dataDir);
            _dataDir = dataDir;
            SettingsDir = dataDir;
            SettingsFile = Path.Combine(dataDir, "settings.json");
            PasswordManager.CustomDataDir = dataDir;
        }
        else
        {
            _dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MantisZip");
            SettingsDir = _dataDir;
            SettingsFile = Path.Combine(SettingsDir, "settings.json");
        }
    }

    // ── 进程级缓存（startup-appsettings-cache：启动路径 72 处 Load 全量读盘+STJ 反序列化，冷 60-77ms/暖 2-16ms 每次重复支付）──
    private static AppSettings? _cached;
    private static readonly object SyncRoot = new();

    /// <summary>
    /// 最近一次「读不出来」的设置文件路径。用于 <see cref="SaveTo"/> 判断：损坏文件不能被当成
    /// 「上一版」复制成 .bak，否则会把唯一可用的备份冲掉（改名留证失败、文件被占用时会走到这条）。
    /// </summary>
    private static string? _unreadableSettingsFile;

    /// <summary>
    /// 测试用的设置文件重定向（null = 用真实 <see cref="SettingsFile"/>）。
    /// 存在的理由：测试要覆盖「读盘 → 改 → 落盘 → 再读」的完整链路，而 <see cref="SettingsFile"/>
    /// 由静态构造决定、指向**真实用户目录**——老做法是测试改完再还原，一旦中途异常就把本机设置带走，
    /// 且并发/顺序一变就互相污染（CompressSettingsViewModelTemplateTests 曾因此偶发失败）。
    /// 生产路径从不设置它，行为逐字节不变。
    /// </summary>
    private static string? _settingsFileOverride;

    /// <summary>当前生效的设置文件：测试重定向生效时取它，否则真实路径。</summary>
    private static string EffectiveSettingsFile => _settingsFileOverride ?? SettingsFile;

    public static AppSettings Load()
    {
        lock (SyncRoot)
        {
            // 缓存命中（startup-appsettings-cache：每进程只读盘一次）
            if (_cached != null) return _cached;

            var (settings, cacheable) = LoadCore(EffectiveSettingsFile);
            // 异常态不缓存：下次 Load 重试读盘，避免把损坏文件态固化
            if (cacheable) _cached = settings;
            return settings;
        }
    }

    /// <summary>
    /// 读盘 + 迁移 + 损坏兜底。主文件读不出来时：① 改名留证 ② 尝试 <c>settings.json.bak</c>
    /// ③ 才回落到默认值，并写一条 lifecycle 日志。
    /// 之所以要这么做：原先的静默 <c>catch { return new AppSettings(); }</c> 会把「设置整份丢失」
    /// 变成完全不可诊断的问题（issue #64），用户只会看到「设置没了」而没有任何线索。
    /// </summary>
    internal static (AppSettings Settings, bool Cacheable) LoadCore(string settingsFile)
    {
        if (!File.Exists(settingsFile))
        {
            // 不存在：首次运行/便携包干净解压，属正常路径，缓存默认值避免重复生成默认规则表
            return (CreateWithDefaults(), true);
        }

        if (TryReadSettings(settingsFile, out var settings, out var error))
        {
            _unreadableSettingsFile = null;
            return (settings, true);
        }

        _unreadableSettingsFile = settingsFile;
        var backupFile = settingsFile + BackupSuffix;
        var quarantined = QuarantineBrokenFile(settingsFile);

        AppSettings? restored = null;
        string? backupError = null;
        if (File.Exists(backupFile) && TryReadSettings(backupFile, out var fromBackup, out backupError))
        {
            restored = fromBackup;
        }

        LogSettingsRecovery(quarantined, error, backupError, restored != null);
        // 主文件坏、备份也读不出来 ⇒ 用户手上已经没有设置，等同首装：
        // 走 CreateWithDefaults 而不是裸 new AppSettings()，否则「设置丢了」会连带
        // 把出厂默认模板与预设一起丢掉，用户看到的是全空白（与全新安装不一致）。
        return (restored ?? CreateWithDefaults(), false);
    }

    /// <summary>
    /// 读取并迁移单个设置文件。任何异常都转成 <c>false</c> + 错误摘要，由调用方决定回落策略。
    /// </summary>
    internal static bool TryReadSettings(string file, out AppSettings settings, out string? error)
    {
        try
        {
            var json = File.ReadAllText(file);
            var parsed = JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings);
            if (parsed is null)
            {
                settings = new AppSettings();
                error = "deserialized to null";
                return false;
            }

            ApplyMigrations(parsed);
            settings = parsed;
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            settings = new AppSettings();
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    /// <summary>读盘后的向后兼容迁移（与文件位置无关，供主文件与 .bak 共用）。</summary>
    internal static void ApplyMigrations(AppSettings settings)
    {
        // 向后兼容：从旧 AdaptiveCompressionMode 枚举迁移为三个独立开关
        if (settings.AdaptiveCompressionMode != AdaptiveCompressionMode.Disabled)
        {
            settings.AdaptiveCompression = true;
            settings.AdaptiveSmartDetect = settings.AdaptiveCompressionMode == AdaptiveCompressionMode.SmartDetect;
            settings.MultiThreadedCompression = settings.AdaptiveCompressionMode == AdaptiveCompressionMode.MultiThreaded;
            settings.AdaptiveCompressionMode = AdaptiveCompressionMode.Disabled;
        }
        // 首次安装时填充默认规则（JSON 里写成 null 时同样兜底）
        settings.AdaptiveOverrides ??= [];
        if (settings.AdaptiveOverrides.Count == 0)
        {
            settings.AdaptiveOverrides = GetDefaultAdaptiveOverrides();
        }
        // 并行解压智能线程数越界 clamp 到 [1,16]（边界情况 #8）
        settings.SmartSsdDegree = Math.Clamp(settings.SmartSsdDegree, 1, 16);
        settings.SmartHddDegree = Math.Clamp(settings.SmartHddDegree, 1, 16);
        // Phase 2 / Task 10：旧版默认规则集迁移到与 SSOT 对齐的版本
        MigrateAdaptiveOverridesDefaults(settings);
        // 包内根目录名：0.5.8 之前写盘的文件里 CompressRootName 还是空串（当时出厂就是空），
        // 而界面从 0.5.8 起写着「默认 {parent}」 —— 不迁移就会出现「文字说 A、实际按 B 跑」。
        MigrateCompressRootNameDefaults(settings);
        // 文件关联：老的 7 个布尔开关 → 扩展名集合（只迁移一次，之后一律以集合为准）
        settings.AssocExtensions = settings.AssocExtensions is null
            ? AssocPreferences.MigrateLegacyFlags(settings)
            : AssocPreferences.Normalize(settings.AssocExtensions);
        settings.CustomAssocExtensions = AssocPreferences.Normalize(settings.CustomAssocExtensions);
        if (settings.OpenDialogExtensions is not null)
        {
            settings.OpenDialogExtensions = AssocPreferences.Normalize(settings.OpenDialogExtensions);
        }

        // 密码模式默认值只有 library / new 两个合法值。手改 settings.json 写错（或将来改名）时
        // 回落到 library，否则压缩设置窗打开后两档单选都不亮，用户会以为这是新引入的 bug。
        if (!string.Equals(settings.PasswordModeDefault, "new", StringComparison.OrdinalIgnoreCase))
        {
            settings.PasswordModeDefault = "library";
        }
    }

    /// <summary>
    /// 把读不出来的设置文件改名留证（<c>settings.json.bad-yyyyMMddHHmmss</c>），
    /// 返回新文件名（仅文件名，便于写日志时脱敏）；改名失败返回 null。
    /// </summary>
    internal static string? QuarantineBrokenFile(string file)
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var target = $"{file}{QuarantineSuffix}{stamp}";
            var candidate = target;
            for (var i = 2; File.Exists(candidate); i++)
            {
                candidate = $"{target}-{i}";
            }

            File.Move(file, candidate);
            return Path.GetFileName(candidate);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>把「设置文件读不出来」写进 lifecycle.log（出厂即开、强制文件名脱敏）。</summary>
    private static void LogSettingsRecovery(string? quarantined, string? error, string? backupError, bool recoveredFromBackup)
    {
        try
        {
            var msg = $"settings load failed mode={(IsPortableMode ? "portable" : "roaming")}" +
                      $" quarantined='{quarantined ?? "-"}' recoveredFromBackup={recoveredFromBackup}" +
                      $" error='{OneLine(error)}'";
            if (backupError is not null)
            {
                msg += $" backupError='{OneLine(backupError)}'";
            }

            Services.LifetimeDiagnostics.Log(msg);
        }
        catch
        {
            // 日志失败不得影响设置回落
        }
    }

    private static string OneLine(string? text) => (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');

    public bool Save() => SaveTo(EffectiveSettingsFile);

    /// <summary>
    /// 写入指定路径（<see cref="Save"/> 走 <c>SettingsFile</c>，测试用其余路径）。
    /// 覆盖前把上一版留成 <c>settings.json.bak</c>；正文先写 <c>.tmp</c> 再替换，
    /// 避免进程中途退出留下半截 JSON（半截文件正好会触发上面的「读不出来」分支）。
    /// </summary>
    internal bool SaveTo(string file)
    {
        var tempFile = file + TempSuffix;
        try
        {
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(this, AppSettingsJsonContext.Default.AppSettings);
            File.WriteAllText(tempFile, json);

            if (File.Exists(file) && !IsUnreadableFile(file))
            {
                try
                {
                    File.Copy(file, file + BackupSuffix, overwrite: true);
                }
                catch
                {
                    // 备份失败不阻断保存：备份是回滚便利，不是正确性前提
                }
            }

            File.Move(tempFile, file, overwrite: true);
            // 落盘成功后缓存同步为被保存实例（外部可见值与内存一致）
            lock (SyncRoot)
            {
                _cached = this;
            }
            return true;
        }
        catch
        {
            // 失败不动缓存：缓存仍代表最后一次成功落盘值；顺手清掉可能残留的临时文件
            TryDelete(tempFile);
            return false;
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            if (File.Exists(file)) File.Delete(file);
        }
        catch
        {
            // 临时文件删不掉不影响结果
        }
    }

    /// <summary>该路径是否是「刚才读不出来」的那个文件（决定要不要把它当作可回滚的上一版）。</summary>
    private static bool IsUnreadableFile(string file) =>
        _unreadableSettingsFile is not null &&
        string.Equals(_unreadableSettingsFile, file, StringComparison.OrdinalIgnoreCase);

    /// <summary>测试钩子：清空进程级缓存（internal，经 InternalsVisibleTo；沿 StartupTimer.ResetForTest 惯例）。</summary>
    internal static void ResetCacheForTests()
    {
        lock (SyncRoot)
        {
            _cached = null;
        }
    }

    /// <summary>
    /// 测试钩子：把 <see cref="Load"/> / <see cref="Save"/> 的落点重定向到临时文件，并清空缓存，
    /// 让测试从头读自己的沙箱。返回的句柄 <see cref="Dispose"/> 时恢复真实路径并再次清缓存。
    /// <para>
    /// 同时把 <see cref="DataDir"/> 指向该文件所在目录：<c>recent.json</c> / <c>window.json</c> /
    /// <c>layout.json</c> / <c>metadata-panel.json</c> / <c>lifecycle.log</c> 都从 DataDir 拼路径，
    /// 只重定向 settings.json 的话测试照样会改写用户的「最近打开」与「窗口布局」。
    /// </para>
    /// </summary>
    /// <param name="settingsFile">临时设置文件路径（父目录不存在会自动创建）。</param>
    internal static IDisposable UseIsolatedSettingsFileForTests(string settingsFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsFile);

        lock (SyncRoot)
        {
            var previousFile = _settingsFileOverride;
            var previousDir = _dataDirOverride;
            _settingsFileOverride = settingsFile;
            _dataDirOverride = Path.GetDirectoryName(settingsFile) ?? previousDir;
            _unreadableSettingsFile = null;
            _cached = null;
            return new SettingsFileScope(previousFile, previousDir);
        }
    }

    /// <summary>恢复重定向前的路径并清缓存，保证不把沙箱实例留在进程级缓存里。</summary>
    private sealed class SettingsFileScope(string? previousFile, string? previousDir) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (SyncRoot)
            {
                _settingsFileOverride = previousFile;
                _dataDirOverride = previousDir;
                _unreadableSettingsFile = null;
                _cached = null;
            }
        }
    }

    /// <summary>
    /// 出厂默认设置的嵌入资源名（见 csproj 的 <c>LogicalName</c>）。
    /// 内容是**整份 AppSettings 快照**，维护方式就是直接改
    /// <c>src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json</c>：新增的 C# 属性在 json 里
    /// 缺项时自动保留字段初值（反序列化语义），不需要任何合并逻辑。
    /// </summary>
    internal const string DefaultSettingsResourceName =
        "MantisZip.UI.Avalonia.Resources.Defaults.settings.json";

    /// <summary>
    /// 安装器写入的一次性「向导选择」文件名：内含 <c>Language</c> / <c>Theme</c> 两个键。
    /// 应用首启读一次、把选择写进 settings.json 之后才删除，之后一切以 settings.json 为准。
    /// </summary>
    private const string InstallChoicesFileName = "install-choices.json";

    /// <summary>
    /// 创建出厂默认实例：优先读内嵌的默认设置快照
    /// （<see cref="DefaultSettingsResourceName"/>），再套用安装器的一次性向导选择。
    /// 内嵌资源缺失/损坏时回落到代码里写的最小默认值，保证「读不出默认」不会让功能不可用。
    /// </summary>
    private static AppSettings CreateWithDefaults()
    {
        var settings = LoadDefaultSettingsTemplate() ?? CreateBuiltInDefaults();
        var choicesFile = ApplyInstallChoices(settings);
        ApplyMigrations(settings);

        // 向导选择必须**当场固化**：install-choices.json 是一次性文件，删掉就再没有第二份来源。
        // 早先「套用完就删、但不落盘」有个只在离线用户身上出现的坑——启动路径从不写 settings.json
        // （唯一会自动写盘的是更新检查，且只在联网成功时才写），于是第二次启动重新走本方法时
        // 向导选择已经没了，语言/主题被打回出厂默认（2026-11-23 实测：首启 en/Dark，二启 zh/System）。
        // 落盘成功与否决定要不要删：写不下去就把文件留着，下次启动还能再套一次（同值，无副作用）。
        if (choicesFile is not null && settings.SaveTo(EffectiveSettingsFile))
            TryDeleteInstallChoices(choicesFile);

        return settings;
    }

    /// <summary>
    /// 代码里的最小默认值（内嵌快照读不出来时的兜底）。内容必须与
    /// <c>Resources/Defaults/settings.json</c> 的核心语义一致：默认自适应规则 + 出厂命名模板与两条预设。
    /// 预设名是**用户可编辑的数据**，不是界面文案，故不走 i18n（规则 13 的内容数据豁免）。
    /// </summary>
    private static AppSettings CreateBuiltInDefaults()
    {
        var settings = new AppSettings();
        settings.AdaptiveOverrides = GetDefaultAdaptiveOverrides();
        settings.FileNameTemplateDialog = "{name:auto}";
        settings.FileNameTemplatePresets.Add(new FileNameTemplatePreset("Auto Name", "{name:auto}"));
        settings.FileNameTemplatePresets.Add(new FileNameTemplatePreset("Name & Date", "{name:auto}-{date}"));
        settings.RootNamePresets.Add(new FileNameTemplatePreset("Parent", "{parent}"));
        settings.RootNamePresets.Add(new FileNameTemplatePreset("Name & Date", "{name}_{date}"));
        return settings;
    }

    /// <summary>
    /// 读取内嵌的默认设置快照。读不出来（资源缺失、JSON 损坏）返回 <c>null</c>，由调用方回落代码默认值。
    /// </summary>
    private static AppSettings? LoadDefaultSettingsTemplate()
    {
        try
        {
            using var stream = typeof(AppSettings).Assembly.GetManifestResourceStream(DefaultSettingsResourceName);
            if (stream is null)
            {
                LogDefaultsFallback("embedded resource missing");
                return null;
            }

            using var reader = new StreamReader(stream);
            var parsed = JsonSerializer.Deserialize(reader.ReadToEnd(), AppSettingsJsonContext.Default.AppSettings);
            if (parsed is null)
            {
                LogDefaultsFallback("embedded resource deserialized to null");
                return null;
            }

            return parsed;
        }
        catch (Exception ex)
        {
            LogDefaultsFallback($"{ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 套用安装器写入的一次性向导选择（语言 / 主题）。
    /// 为什么单独走一个文件而不是让安装器直接写 settings.json：settings.json 只能有**一个**事实源
    /// （内嵌快照），否则安装器里那份会常年落后于代码、并把出厂默认覆盖成旧值。
    /// 读不到/解析失败都当没有，不影响首启。
    /// <para>
    /// 返回被读到的那个文件路径（没有则 <c>null</c>）。**删除交给调用方**：只有把套用后的设置
    /// 成功写进 settings.json 之后才允许删，否则选择会丢在半路（见 <see cref="CreateWithDefaults"/>）。
    /// </para>
    /// </summary>
    private static string? ApplyInstallChoices(AppSettings settings)
    {
        try
        {
            var dir = IsPortableMode ? DataDir : Path.GetDirectoryName(EffectiveSettingsFile) ?? DataDir;
            var path = Path.Combine(dir, InstallChoicesFileName);
            if (!File.Exists(path)) return null;

            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("Language", out var language) && language.ValueKind == JsonValueKind.String)
            {
                var code = language.GetString();
                if (!string.IsNullOrWhiteSpace(code)) settings.Language = code;
            }

            if (root.TryGetProperty("Theme", out var theme) && theme.ValueKind == JsonValueKind.String)
            {
                var value = theme.GetString();
                if (!string.IsNullOrWhiteSpace(value)) settings.Theme = value;
            }

            return path;
        }
        catch
        {
            // 向导选择只是锦上添花：解析失败就当用户没选，绝不因此让首启失败
            return null;
        }
    }

    private static void TryDeleteInstallChoices(string path)
    {
        try { File.Delete(path); } catch { /* 删不掉下次还会再套一次，同值无副作用 */ }
    }

    private static void LogDefaultsFallback(string reason)
    {
        try
        {
            Services.LifetimeDiagnostics.Log($"default settings fallback to built-in defaults reason='{OneLine(reason)}'");
        }
        catch
        {
            // 日志写不了不影响默认值生成
        }
    }

    /// <summary>
    /// 返回默认自适应压缩覆盖规则（**与 SSOT「已压缩」集合对齐** —— Phase 2 / Task 10 + 合并）。
    /// 六类：图片 / 视频 / 音频 / 压缩包 / 字体 / 文档（字体与文档来自旧「仅存储格式」默认列表，合并后并入）。
    /// 不含未压缩格式：svg（XML 文本）/ tar（未压缩归档）/ wav（PCM）/ tga/hdr/exr（未压缩位图）。
    ///
    /// 名称一律走 <see cref="AdaptiveOverrideRule.NameKey"/> 而不是写死中文：出厂规则的名称是**界面文案**，
    /// 切到英文/繁中时必须跟着变。用户改名后 NameKey 清空、改用自己写进 Name 的文本（见规则编辑对话框）。
    /// </summary>
    internal static List<AdaptiveOverrideRule> GetDefaultAdaptiveOverrides() => new()
    {
        new() { NameKey = "Settings_AdaptiveRuleName_Image", FormatIds = new() { "Jpeg", "Png", "WebP", "Bmp", "Gif", "Ico" }, Level = AdaptiveLevel.Store, Enabled = true },
        new() { NameKey = "Settings_AdaptiveRuleName_Video", FormatIds = new() { "Mp4", "Mkv", "WebM", "Wmv", "Mov", "Avi", "Flv" }, Level = AdaptiveLevel.Store, Enabled = true },
        new() { NameKey = "Settings_AdaptiveRuleName_Audio", FormatIds = new() { "Mp3", "Flac", "Ogg" }, Level = AdaptiveLevel.Store, Enabled = true },
        new() { NameKey = "Settings_AdaptiveRuleName_Archive", FormatIds = new() { "Zip", "SevenZip", "Rar", "Gz", "Bz2", "Xz", "Zstd", "Iso" }, Level = AdaptiveLevel.Store, Enabled = true },
        new() { NameKey = "Settings_AdaptiveRuleName_Font", FormatIds = new() { "Ttf", "Otf", "Woff", "Woff2" }, Level = AdaptiveLevel.Store, Enabled = true },
        new() { NameKey = "Settings_AdaptiveRuleName_Document", FormatIds = new() { "Pdf", "Docx", "Xlsx", "Pptx", "Epub" }, Level = AdaptiveLevel.Store, Enabled = true },
    };

    /// <summary>
    /// 默认规则集版本。
    /// v1 = 六类默认规则（名称写死中文）；v2 = 名称改为 <see cref="AdaptiveOverrideRule.NameKey"/>（可随语言切换）。
    /// </summary>
    private const int CurrentAdaptiveOverridesDefaultsVersion = 2;

    /// <summary>
    /// 迁移旧持久化数据（Phase 2 / Task 10 + 「仅存储格式」合并）：
    /// v0 → v1：
    /// ① 旧版默认规则集（4 条，格式 ID 集合完全一致）→ 整体替换为新的 6 类默认规则集；
    ///    用户自行增删改过的规则集原样保留（只推进版本号）。
    /// ② 旧「仅存储格式」列表中**用户额外添加**的格式 ID（不在旧默认列表内）→ 迁移为一条
    ///    「仅存储格式（迁移）」规则（Store 级别）；旧默认列表本身已被 SSOT 覆盖，不再重复迁移。
    /// ③ 迁移后清空旧列表（该功能已并入自适应规则）。
    /// v1 → v2：把仍是出厂默认名的六类规则改成 <see cref="AdaptiveOverrideRule.NameKey"/>，
    ///    让它们随界面语言切换（v1 的默认名是写死的中文）。
    /// </summary>
    internal static void MigrateAdaptiveOverridesDefaults(AppSettings settings)
    {
        var version = settings.AdaptiveOverridesDefaultsVersion;
        if (version >= CurrentAdaptiveOverridesDefaultsVersion)
            return;

        if (version < 1)
        {
            if (IsLegacyDefaultOverrides(settings.AdaptiveOverrides))
                settings.AdaptiveOverrides = GetDefaultAdaptiveOverrides();

            // 旧「仅存储格式」列表 → 规则（仅迁移用户额外添加的 ID）
            var legacyDefaults = GetDefaultMultiThreadedStoreFormatIds();
            var customStoreIds = (settings.MultiThreadedStoreFormatIds ?? new List<string>())
                .Where(id => !legacyDefaults.Contains(id))
                .ToList();
            if (customStoreIds.Count > 0)
            {
                settings.AdaptiveOverrides.Add(new AdaptiveOverrideRule
                {
                    NameKey = "Settings_AdaptiveRuleName_MigratedStoreOnly",
                    FormatIds = customStoreIds,
                    Level = AdaptiveLevel.Store,
                    Enabled = true,
                });
            }
            settings.MultiThreadedStoreFormatIds = new List<string>();
        }

        if (version < 2)
            ConvertDefaultRuleNamesToKeys(settings.AdaptiveOverrides);

        settings.AdaptiveOverridesDefaultsVersion = CurrentAdaptiveOverridesDefaultsVersion;
    }

    /// <summary>
    /// 根目录名默认值迁移的当前版本（见 <see cref="AppSettings.CompressRootNameDefaultsVersion"/>）。
    /// </summary>
    private const int CurrentCompressRootNameDefaultsVersion = 1;

    /// <summary>
    /// v0 → v1：把 0.5.8 之前写盘遗留的空串补成出厂值 <c>{parent}</c>。
    /// <para>
    /// 为什么需要它：<see cref="CompressRootName"/> 的出厂值在 0.5.8 从 <c>""</c> 改成了
    /// <c>{parent}</c>，但读盘只做反序列化、**不会**把已存在的空串换成新默认值。结果是
    /// 界面与帮助文档都写着「默认 {parent}」，老用户实际跑的还是「回落压缩包文件名」——
    /// 同一份设置文件里两个事实源打架。
    /// </para>
    /// <para>
    /// 为什么按版本号而不是「看到空串就补」：值本身就是用户可编辑的语义（主动清空 =
    /// 用压缩包文件名），仅凭 <c>""</c> 分不出「旧版遗留」与「用户在 0.5.9 刻意清空」。
    /// 版本号随值一起落盘，第二个版本起不再补。
    /// </para>
    /// </summary>
    internal static void MigrateCompressRootNameDefaults(AppSettings settings)
    {
        if (settings.CompressRootNameDefaultsVersion >= CurrentCompressRootNameDefaultsVersion)
            return;

        // 只补「空 / 纯空白」：用户填过任何内容（字面名或别的模板）都原样保留，
        // 那是他自己的选择，不是旧版遗留的默认值。
        if (string.IsNullOrWhiteSpace(settings.CompressRootName))
            settings.CompressRootName = "{parent}";

        settings.CompressRootNameDefaultsVersion = CurrentCompressRootNameDefaultsVersion;
    }

    /// <summary>
    /// v1 → v2：把名称仍是出厂中文名的规则换成 i18n 键。
    /// 只按**名称**匹配（格式与级别保留用户改动），且已有 <see cref="AdaptiveOverrideRule.NameKey"/> 的不动——
    /// 用户自己改过名的规则不会被误伤（那些名字是用户自己敲的，不可能是这几个出厂名）。
    /// </summary>
    private static void ConvertDefaultRuleNamesToKeys(List<AdaptiveOverrideRule>? rules)
    {
        if (rules == null) return;

        foreach (var rule in rules)
        {
            if (!string.IsNullOrEmpty(rule.NameKey)) continue;
            var key = LegacyDefaultRuleNameToKey(rule.Name);
            if (key is null) continue;
            rule.NameKey = key;
            rule.Name = "";
        }
    }

    /// <summary>v1 出厂默认名 → i18n 键；不是出厂名则返回 null。</summary>
    private static string? LegacyDefaultRuleNameToKey(string? name) => name switch
    {
        "图片类" => "Settings_AdaptiveRuleName_Image",
        "视频类" => "Settings_AdaptiveRuleName_Video",
        "音频类" => "Settings_AdaptiveRuleName_Audio",
        "压缩包类" => "Settings_AdaptiveRuleName_Archive",
        "字体类" => "Settings_AdaptiveRuleName_Font",
        "文档类" => "Settings_AdaptiveRuleName_Document",
        "仅存储格式（迁移）" => "Settings_AdaptiveRuleName_MigratedStoreOnly",
        _ => null,
    };

    /// <summary>
    /// 判断当前规则集是否仍为 v0 的旧版默认规则集。
    /// **只按格式 ID 集合判定，不看规则名**——名称是用户可以随手改的，拿它当判据会让
    /// 「改个名字」的用户永远失去默认集升级（2026-11-23 修正）。
    /// </summary>
    private static bool IsLegacyDefaultOverrides(List<AdaptiveOverrideRule>? rules)
    {
        if (rules == null || rules.Count != 4) return false;

        // 旧版默认：图片类/视频类/音频类/压缩包类（按格式 ID 集合比对，不依赖顺序与名称）
        var expected = new string[][]
        {
            new[] { "Jpeg", "Png", "WebP", "Bmp", "Gif", "Ico", "Tga", "Hdr", "Exr", "Svg" },
            new[] { "Mp4", "Mkv", "WebM", "Wmv", "Mov", "Avi", "Flv" },
            new[] { "Mp3", "Flac", "Wav", "Ogg" },
            new[] { "Zip", "SevenZip", "Rar", "Tar", "Gz", "Bz2", "Xz", "Zstd", "Iso" },
        };

        var remaining = new List<AdaptiveOverrideRule>(rules);
        foreach (var formats in expected)
        {
            var rule = remaining.FirstOrDefault(r =>
                r.FormatIds.Count == formats.Length
                && formats.All(f => r.FormatIds.Contains(f)));
            if (rule is null) return false;
            if (rule.Level != AdaptiveLevel.Store || !rule.Enabled) return false;
            remaining.Remove(rule);
        }
        return remaining.Count == 0;
    }

    /// <summary>旧「仅存储格式」默认 ID 列表（内置已压缩格式）—— 仅用于迁移时区分「用户自定义项」。</summary>
    private static List<string> GetDefaultMultiThreadedStoreFormatIds() => new()
    {
        // 图片
        "Jpeg", "Png", "WebP", "Bmp", "Gif", "Ico", "Tga", "Hdr", "Exr", "Svg",
        // 视频
        "Mp4", "Mkv", "WebM", "Wmv", "Mov", "Avi", "Flv",
        // 音频
        "Mp3", "Flac", "Wav", "Ogg",
        // 压缩包
        "Zip", "SevenZip", "Rar", "Tar", "Gz", "Bz2", "Xz", "Zstd", "Iso",
        // 字体
        "Ttf", "Otf", "Woff", "Woff2",
        // 文档
        "Pdf", "Docx", "Xlsx", "Pptx", "Epub",
    };
}

/// <summary>
/// 兼容旧版 settings.json：SevenZipDictionarySize 原为 int 字节值（如 268435456 = 256MB），
/// 新版改为 string（"256m" / "1g"）。读取时数字 → 转换为带单位字符串；写入时一律写 string。
/// </summary>
internal sealed class LegacyIntToSizeStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString() ?? "",
            JsonTokenType.Number when reader.TryGetInt64(out var bytes) => BytesToSizeString(bytes),
            _ => "",
        };
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);

    /// <summary>字节数 → 7z 大小字符串（取整到最大单位，如 268435456 → "256m"）。</summary>
    internal static string BytesToSizeString(long bytes)
    {
        if (bytes <= 0) return "";
        if (bytes % (1L << 30) == 0) return $"{bytes >> 30}g";
        if (bytes % (1L << 20) == 0) return $"{bytes >> 20}m";
        if (bytes % (1L << 10) == 0) return $"{bytes >> 10}k";
        return $"{bytes}b";
    }
}
