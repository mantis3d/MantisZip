using MantisZip.Core.Models;
using MantisZip.Core.Utils;

namespace MantisZip.Core.Abstractions;

/// <summary>
/// 压缩包项条目
/// </summary>
public class ArchiveItem
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    /// <summary>显示名称（相对于当前浏览目录），用于过滤和展示</summary>
    public string DisplayName { get; set; } = string.Empty;
    public long Size { get; set; }
    public long CompressedSize { get; set; }
    public DateTime LastModified { get; set; }
    public bool IsDirectory { get; set; }
    public bool IsEncrypted { get; set; }
    public string? Password { get; set; }
    public int Crc32 { get; set; }
    public byte Attributes { get; set; }
}

/// <summary>
/// 压缩选项
/// </summary>
public class ArchiveOptions
{
    /// <summary>
    /// 压缩级别 1-9，默认 5
    /// </summary>
    public int CompressionLevel { get; set; } = 5;

    /// <summary>
    /// 是否加密
    /// </summary>
    public bool Encrypt { get; set; }

    /// <summary>
    /// 密码
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// 分卷大小（字节），0 表示不分卷
    /// </summary>
    public long SplitSize { get; set; }

    /// <summary>
    /// 压缩格式
    /// </summary>
    public ArchiveFormat Format { get; set; } = ArchiveFormat.Zip;

    /// <summary>
    /// 解压时文件已存在的处理方式
    /// </summary>
    public FileConflictAction ConflictAction { get; set; } = FileConflictAction.Overwrite;

    /// <summary>
    /// 冲突处理方式的**动态来源**，优先于 <see cref="ConflictAction"/>。
    /// 每个冲突实时读取一次（进度窗口可在运行中改写下拉，之后的冲突立即按新策略走）；
    /// 返回 <see cref="FileConflictAction.Ask"/> 且装有 <see cref="ConflictResolverAsync"/> /
    /// <see cref="ConflictResolver"/> 时走询问回调。
    /// null（默认）= 沿用静态 <see cref="ConflictAction"/>，与未引入该属性前逐字节一致。
    /// 可能被后台线程调用。
    /// </summary>
    public Func<FileConflictAction>? ConflictActionProvider { get; set; }

    /// <summary>
    /// 文件冲突时的回调。参数为冲突信息，返回处理方式。
    /// 当 <see cref="ConflictAction"/> 为 <see cref="FileConflictAction.Ask"/> 时调用。
    /// 可在后台线程调用，回调需自行处理 UI 线程问题。
    /// </summary>
    public Func<FileConflictInfo, FileConflictAction>? ConflictResolver { get; set; }

    /// <summary>
    /// 异步的文件冲突回调。与 <see cref="ConflictResolver"/> 功能相同，
    /// 但调用时可使用 <c>await</c>，适用于需要在后台异步等待 UI 的场景（如 Avalonia 的异步对话框）。
    /// 当 <see cref="ConflictAction"/> 为 <see cref="FileConflictAction.Ask"/> 时优先使用此回调，
    /// 其次退回到 <see cref="ConflictResolver"/>。
    /// </summary>
    public Func<FileConflictInfo, Task<FileConflictAction>>? ConflictResolverAsync { get; set; }

    /// <summary>
    /// 文件读取错误时的回调（如文件被占用无法读取）。
    /// </summary>
    public Func<FileErrorInfo, FileErrorAction>? ErrorResolver { get; set; }

    /// <summary>
    /// 压缩包注释（仅 ZIP 格式支持）
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// 多压缩包时注释的分配方式
    /// </summary>
    public CommentDistribution CommentDistribution { get; set; } = CommentDistribution.AllSame;

    /// <summary>
    /// 压缩单文件夹时是否保留外层目录根（如 Folder/file.txt vs file.txt）。
    /// 仅对 SevenZipEngine 的单目录压缩路径有效。
    /// <para>
    /// 「包内根目录」四态（<see cref="CompressRootMode"/>）接管后，本属性只在与
    /// 「原样」等价的情形下起作用；两者同时被设置时以 <see cref="CompressRootMode"/> 为准。
    /// </para>
    /// </summary>
    public bool PreserveDirectoryRoot { get; set; } = true;

    /// <summary>
    /// 压缩端「包内根目录」四态（见 <see cref="Utils.RootDirectoryMode"/>）。
    /// 默认 <see cref="Utils.RootDirectoryMode.Original"/> = 与引入本功能前逐字节一致。
    /// </summary>
    public Utils.RootDirectoryMode CompressRootMode { get; set; } = Utils.RootDirectoryMode.Original;

    /// <summary>
    /// 压缩端「加一层根目录」时使用的根名；空 = 由引擎回落到压缩包文件名。
    /// 含 <c>{…}</c> 时按 <see cref="Utils.RootNameTemplate"/> 渲染，渲染失败静默回落压缩包文件名。
    /// </summary>
    public string? CompressWrapRoot { get; set; }

    /// <summary>
    /// 根名模板里 <c>{date}</c> / <c>{datetime}</c> 的取值（批级时间戳，与文件名模板共用）；
    /// null = 用到时取当前时间。预览侧必须传同一个值，否则预览与实解的根名会跨午夜不一致。
    /// </summary>
    public DateTime? CompressWrapRootTimestamp { get; set; }

    /// <summary>
    /// 解压端：要剥掉的唯一根目录段（空/null = 不剥）。
    /// 由调用方按 <see cref="Utils.ArchiveRootPolicy"/> 判定后填入 —— 引擎只负责执行，
    /// 不自己再判一次「有没有唯一根」（否则预览树与实际的判定会漂移）。
    /// </summary>
    public string? StripRootDirectory { get; set; }

    /// <summary>
    /// 解压端：要加的一层根目录段（空/null = 不加）。
    /// </summary>
    public string? AddRootDirectory { get; set; }

    /// <summary>
    /// ZIP 文件名编码："utf-8" / "gbk" / "default"。null 表示使用引擎默认（UTF-8）。
    /// 写路径（新建、加文件、删条目、写注释）用它决定条目名如何编码。
    /// </summary>
    public string? FileNameEncoding { get; set; }

    /// <summary>
    /// 读取归档时条目名的编码键（见 <see cref="Utils.NameEncodingCatalog"/>）：
    /// <c>auto</c>（缺省，引擎内部按 bit 11 → CJK 启发式 → GBK 重试）、
    /// <c>utf-8</c> / <c>gbk</c> / <c>gb18030</c> / <c>big5</c> / <c>shift-jis</c> / <c>euc-kr</c> /
    /// <c>system</c> / <c>other:&lt;代码页&gt;</c>。
    ///
    /// 与 <see cref="FileNameEncoding"/> 的区别：本属性只管**读**（列条目、解压、预览、校验按名字匹配），
    /// 后者只管**写**。两者必须由调用方设成同一个值，否则会出现「列表看着对、解压按名字找不到」。
    /// </summary>
    public string? ReadEncoding { get; set; }

    /// <summary>
    /// 7z 压缩方法："LZMA" / "LZMA2" / "PPMd" / "BZip2" / "Deflate"。null 表示引擎默认（LZMA2）。
    /// </summary>
    public string? SevenZipCompressionMethod { get; set; }

    /// <summary>
    /// 7z 固实压缩标志。默认 true。
    /// </summary>
    public bool SevenZipSolid { get; set; } = true;

    /// <summary>
    /// 7z 固实块大小：null/""=默认，或 "64m" / "256m" / "512m" / "1g"。
    /// 仅当 <see cref="SevenZipSolid"/> 为 true 时有效。
    /// </summary>
    public string? SevenZipSolidBlockSize { get; set; }

    /// <summary>
    /// 7z 字典大小：null/""=默认，或 "64m" / "256m" / "1g" / "4g"（经 CustomParameters["d"] 直传 7z.dll）。
    /// 仅对 LZMA/LZMA2 压缩方法有效。字符串格式支持 >2GB（int 字节上限约 2GB，已弃用）。
    /// </summary>
    public string? SevenZipDictionarySize { get; set; }

    /// <summary>
    /// 7z Word Size（快速字节数），null 表示引擎默认。
    /// 仅对 LZMA/LZMA2 压缩方法有效。
    /// </summary>
    public int? SevenZipNumFastBytes { get; set; }

    /// <summary>
    /// 7z 匹配器：null/""=默认，或 "bt2" / "bt3" / "bt4"。
    /// 仅对 LZMA/LZMA2 压缩方法有效。
    /// </summary>
    public string? SevenZipMatchFinder { get; set; }

    /// <summary>
    /// ZIP 压缩方法：null/""=默认（Deflate），或 "deflate64" / "bzip2" / "lzma" / "ppmd" / "store"。
    /// </summary>
    public string? ZipCompressionMethod { get; set; }

    /// <summary>
    /// ZIP 加密方式：null/""=默认（AES-256），或 "aes192" / "aes128" / "zipcrypto"。
    /// 仅当 <see cref="Encrypt"/> 为 true 时有效。
    /// </summary>
    public string? ZipEncryptionMethod { get; set; }

    /// <summary>
    /// 7z 加密文件名（EncryptHeaders）。默认 true。
    /// 仅当 <see cref="Encrypt"/> 为 true 且格式为 7z 时有效。
    /// </summary>
    public bool SevenZipEncryptHeaders { get; set; } = true;

    /// <summary>
    /// 压缩文件白名单（绝对路径集合）；null = 全量压缩。
    /// 非 null 时引擎只打包白名单内的文件（过滤场景：预览构建时算好的 B 数据集 IncludedFiles）。
    /// </summary>
    public IReadOnlySet<string>? FileWhitelist { get; set; }

    /// <summary>
    /// 并行解压线程数（1 = 串行，>1 = 并行线程数，0 = 使用默认值 Environment.ProcessorCount）。
    /// 仅当引擎 SupportsParallelExtract 为 true 时有效。
    /// </summary>
    public int ParallelExtractDegree { get; set; } = 0;

    /// <summary>
    /// N 组并行压缩的目标组数。0 = 引擎默认（<c>clamp(CPU 核数, 4, 16)</c>），
    /// 显式值上限 16。运行时解析见 ZipEngine 内部；&lt;= 1 时回落标准串行路径。
    /// </summary>
    public int ParallelCompressDegree { get; set; } = 0;

    /// <summary>
    /// 7z 多线程压缩（mt=on）。默认 true。
    /// 启用时 7z.dll 自动利用多核 CPU 并行压缩，压缩率可能略有下降。
    /// 仅对 7z 格式有效，ZIP/TAR/GZ 无此选项。
    /// </summary>
    public bool SevenZipMultithreaded { get; set; } = true;

    /// <summary>
    /// 自适应压缩：已压缩文件自动 Store。
    /// </summary>
    public bool AdaptiveCompression { get; set; }

    /// <summary>
    /// 魔数检测：自适应开启时，对大文件做魔数增强识别。自适应关闭时无效。
    /// </summary>
    public bool AdaptiveSmartDetect { get; set; }

    /// <summary>
    /// 多线程压缩：所有可压缩文件走 SharpSevenZip mt=on。可与自适应同时开启。
    /// </summary>
    public bool MultiThreadedCompression { get; set; }

    /// <summary>
    /// 用户自定义自适应覆盖规则（adaptive-compress-ui-convergence Phase 2 / Task 10）。
    /// 规则优先级高于内置「已压缩 → Store」判定。
    /// </summary>
    public List<AdaptiveOverrideRule> AdaptiveOverrides { get; set; } = new();

    /// <summary>
    /// 用户自定义格式定义（供规则按 FormatId 反查扩展名）。
    /// </summary>
    public List<FormatDefinition> CustomFormats { get; set; } = new();
}

/// <summary>
/// 多压缩包（独立模式）时注释的分配策略
/// </summary>
public enum CommentDistribution
{
    /// <summary>所有压缩包使用相同注释</summary>
    AllSame,
    /// <summary>仅第一个压缩包添加注释</summary>
    FirstOnly,
    /// <summary>按顺序每行对应一个压缩包</summary>
    PerLine
}

/// <summary>
/// 文件操作错误的处理方式
/// </summary>
public enum FileErrorAction
{
    /// <summary>重试</summary>
    Retry,
    /// <summary>跳过此文件，继续压缩</summary>
    Skip,
    /// <summary>中止整个操作</summary>
    Abort
}

/// <summary>
/// 文件操作错误时传递给回调的信息
/// </summary>
public class FileErrorInfo
{
    /// <summary>出问题的文件路径</summary>
    public string FilePath { get; set; } = string.Empty;
    /// <summary>异常信息</summary>
    public string ErrorMessage { get; set; } = string.Empty;
    /// <summary>剩余的尝试次数（超过后自动跳过）</summary>
    public int RetriesRemaining { get; set; } = 3;
}

    /// <summary>
    /// 文件冲突时传递给回调的信息
    /// </summary>
    public class FileConflictInfo
    {
        /// <summary>目标文件路径</summary>
        public string FilePath { get; set; } = string.Empty;
        /// <summary>压缩包内条目的大小（字节）</summary>
        public long? EntrySize { get; set; }
        /// <summary>压缩包内条目的修改时间</summary>
        public DateTime? EntryModified { get; set; }
        /// <summary>磁盘上已有文件的大小</summary>
        public long? ExistingSize { get; set; }
        /// <summary>磁盘上已有文件的修改时间</summary>
        public DateTime? ExistingModified { get; set; }
        /// <summary>
        /// 自动重命名的建议文件名（不含路径），由调用方在弹窗前预计算。
        /// 对话框用此值预填文本框。
        /// </summary>
        public string? SuggestedName { get; set; }
        /// <summary>
        /// 用户在对话框中输入的自定义文件名（不含路径）。
        /// null 或空字符串表示用户未修改，使用自动生成逻辑。
        /// </summary>
        public string? CustomName { get; set; }
    }

/// <summary>
/// 解压时文件已存在的处理方式
/// </summary>
public enum FileConflictAction
{
    /// <summary>覆盖已有文件（默认）</summary>
    Overwrite,
    /// <summary>自动重命名新文件（如 file (1).txt）</summary>
    Rename,
    /// <summary>跳过不解压</summary>
    Skip,
    /// <summary>每次询问用户</summary>
    Ask,
    /// <summary>仅当压缩包内的文件比磁盘上的文件更新时覆盖</summary>
    OverwriteIfOlder,
    /// <summary>仅当压缩包内的文件比磁盘上的文件更小时覆盖</summary>
    OverwriteIfSmaller
}

/// <summary>
/// 支持的压缩格式
/// </summary>
public enum ArchiveFormat
{
    Zip,
    SevenZip,
    Tar,
    GZip,
    Rar,
    Iso
}

/// <summary>
/// 条目终态（引擎只上报事实终态；等待/进行中由 UI 播种与推导，不污染 Core 契约）。
/// </summary>
public enum ArchiveEntryStatus
{
    /// <summary>正常写盘/压缩完成。</summary>
    Completed,

    /// <summary>因冲突策略（跳过）未写入。</summary>
    Skipped,

    /// <summary>写入失败（权限、磁盘错误等）。</summary>
    Failed,

    /// <summary>因冲突策略（覆盖）已写入并替换旧文件。</summary>
    Overwritten
}

/// <summary>
/// 逐条目失败/跳过原因类别（spec §5）。Core 只产事实类别，
/// 本地化文案由 UI 映射（规则 13：Core 禁止新增中文用户可见文案）。
/// </summary>
public enum EntryFailureReason
{
    /// <summary>权限不足（UnauthorizedAccessException）。</summary>
    PermissionDenied,

    /// <summary>读写错误：文件被占用、磁盘满、路径过长等（IOException）。</summary>
    IoFailed,

    /// <summary>压缩包数据损坏：条目 CRC 校验失败（ZIP 解压/测试经官方 CheckCrc 路径检出）。</summary>
    CrcMismatch,

    /// <summary>其它异常（含其它数据损坏、ZIP 并行路径通用 catch）。</summary>
    Other,
}

/// <summary>
/// 压缩/解压/测试的操作阶段。引擎在阶段边界主动上报（Progress.Phase），
/// UI 据此把「状态行」从固定标题改为阶段性文案（状态行只显示阶段名，计数器另有去处）。
/// 未上报 = null，UI 保持既有行为（窗口标题文案），故新增阶段不影响旧调用方。
/// </summary>
public enum ArchivePhase
{
    /// <summary>递归扫描源路径、统计文件数与总字节（总进度未知 → UI 走不定进度条）。</summary>
    Scanning,

    /// <summary>读取压缩包目录/条目列表（解压、测试、追加前的预读；ZIP 中央目录 / 7z 归档头 / tar 头部扫描）。</summary>
    ReadingArchive,

    /// <summary>写出压缩数据（含加密走 7z 原生、并行分组、分卷写出）。</summary>
    Compressing,

    /// <summary>把条目解出到磁盘。</summary>
    Extracting,

    /// <summary>
    /// 解压前的冲突预解析（solid 批量解压把冲突判定提前到解压开始前，逐条目 stat 可能耗时数秒）。
    /// </summary>
    CheckingConflicts,

    /// <summary>收尾：合并分组/分卷、补写 ZIP 注释、后置回填统计、清理临时文件。</summary>
    Finalizing,

    /// <summary>校验压缩包完整性（测试 CRC / 归档结构）。</summary>
    Testing,
}

/// <summary>
/// 压缩/解压进度报告
/// </summary>
public class ArchiveProgress
{
    public string CurrentFile { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public long ProcessedBytes { get; set; }
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public double PercentComplete { get; set; }

    /// <summary>
    /// 本次上报所属的操作阶段。null = 未分类的常规进度上报（UI 保持窗口标题文案）。
    /// 引擎只在阶段边界上报（带此字段的报告允许其它字段为默认值）。
    /// </summary>
    public ArchivePhase? Phase { get; set; }

    /// <summary>当前文件的解压/压缩进度 (0–100)，null 表示无此信息。</summary>
    public double? FilePercentComplete { get; set; }

    /// <summary>ZIP 并行批次索引（0-based）。非并行/未分批时为 null。</summary>
    public int? BatchIndex { get; set; }

    /// <summary>ZIP 并行总批次数。非并行为 null。</summary>
    public int? BatchCount { get; set; }

    /// <summary>
    /// 冲突统计（null = 本报告未携带该计数，UI 隐藏对应项）。
    /// 解压由 <c>ConflictStatsCounter</c> 按**条目**累计；压缩由 <c>ReadErrorHandler</c> /
    /// 追加包冲突按**条目**累计（issue #81 收尾，2026-12-01）。与下面
    /// <see cref="SkippedArchives"/> 一组的**包级**口径互不覆盖。
    /// </summary>
    public long? SkippedFiles { get; set; }
    public long? FailedFiles { get; set; }
    public long? OverwrittenFiles { get; set; }

    /// <summary>
    /// 压缩端产物去向统计（按**压缩包**计数；null = 本报告未携带）。
    /// 由 <c>ArchiveOutcomeCounter</c> 在 <c>CompressService</c> 的决策点记账，
    /// 与上面 <see cref="SkippedFiles"/> 一组的**条目级**口径互不覆盖 ——
    /// 压缩流程两组都可能有值（一个包被跳过 + 包内若干文件读不出），语义不同、同屏共存。
    /// </summary>
    public long? SkippedArchives { get; set; }
    public long? FailedArchives { get; set; }
    public long? OverwrittenArchives { get; set; }
    public long? AddedArchives { get; set; }
    public long? RenamedArchives { get; set; }

    /// <summary>
    /// 自适应分类结果（**构成口径**，不是进度）：需要压缩的文件数。null = 本报告未携带
    /// （非自适应路径：7z / TAR.GZ / 加密 ZIP / 关闭自适应），UI 据此隐藏「已压缩」统计卡。
    /// 多线程路径在扫描后即完成分类，故该值在一次操作内是最终构成、不随进度变化。
    /// </summary>
    public int? CompressedFiles { get; set; }

    /// <summary>自适应分类结果（构成口径）：需要压缩的文件输入字节合计。null = 未携带。</summary>
    public long? CompressedBytes { get; set; }

    /// <summary>自适应分类结果（构成口径）：仅存储（内容已是压缩格式）的文件数。null = 未携带，UI 隐藏「仅存储」统计卡。</summary>
    public int? StoreOnlyFiles { get; set; }

    /// <summary>自适应分类结果（构成口径）：仅存储文件的输入字节合计。null = 未携带。</summary>
    public long? StoreOnlyBytes { get; set; }

    /// <summary>扫描阶段已累计的字节数（已发现文件的尺寸合计，随扫描增长）。
    /// 仅 <see cref="ArchivePhase.Scanning"/> 上报携带；null = 未携带（UI 第三行显示「—」）。</summary>
    public long? ScannedBytes { get; set; }

    /// <summary>
    /// 已解码到暂存目录、尚未移动到最终位置的条目数。
    /// 仅 7z solid 批量解压走「解码段 → 移动段」两段式时携带；null = 本报告未携带（UI 隐藏「暂存」统计卡）。
    /// 解码段递增、移动段递减，全部落地后为 0。
    /// </summary>
    public int? StagedFiles { get; set; }

    /// <summary>已解码到暂存目录的字节合计（与 <see cref="StagedFiles"/> 同源，随落地递减）。null = 未携带。</summary>
    public long? StagedBytes { get; set; }

    /// <summary>
    /// 冲突处理方式是否已被本次运行锁定。7z solid 批量解压在「冲突预解析」阶段就把每个条目
    /// 的落点定死，之后解码 / 搬运不再读策略 ⇒ 从这里开始置 true，进度窗口据此禁用「冲突时:」下拉
    /// （否则会留下一个改了没反应的开关）。null = 未携带（保持可改，ZIP / TarGz 等流式路径即如此）。
    /// </summary>
    public bool? ConflictPolicyLocked { get; set; }
    /// <summary>ZIP 并行批次进度（0-100）。仅并行批次报告携带，供批次详细行 Percent。非并行为 null。</summary>
    public double? BatchPercentComplete { get; set; }

    /// <summary>当前批次已处理/总文件数（批次详细行 "N/M 文件" DetailText 数据源）。仅并行批次报告携带，非并行为 null。</summary>
    public long? BatchProcessedFiles { get; set; }
    public long? BatchTotalFiles { get; set; }

    /// <summary>逐条目事件：压缩包内条目键（解压）或源相对路径（压缩）。非逐条目报告时为 null。</summary>
    public string? EntryKey { get; set; }

    /// <summary>逐条目终态。非逐条目报告时为 null（此时本对象是常规进度报告）。
    /// 不为 null 即表示这是一次逐条目事件报告，可与常规字段同时存在。</summary>
    public ArchiveEntryStatus? EntryStatus { get; set; }

    /// <summary>当前条目/文件总字节（信息列「文件大小」）。未上报为 0。</summary>
    public long FileTotalBytes { get; set; }

    /// <summary>批次已处理字节数（信息列「已处理/总量」分子；非并行时等于 ProcessedBytes 含义）。未上报为 0。</summary>
    public long BatchProcessedBytes { get; set; }

    /// <summary>批次总字节数（信息列「已处理/总量」分母；非并行时等于 TotalBytes 含义）。未上报为 0。</summary>
    public long BatchTotalBytes { get; set; }

    /// <summary>实时压缩率 0–100（批次累计输出字节/输入字节×100）。7z 格式压缩/解压/分卷 ZIP 置 null → 该段隐藏。</summary>
    public double? CompressionRatio { get; set; }

    /// <summary>逐条目压缩后字节（后置回填；0 = 未知/非 ZIP 压缩）。</summary>
    public long EntryCompressedBytes { get; set; }

    /// <summary>失败/带原因跳过的根因类别。仅 EntryStatus=Failed 或压缩端带原因 Skipped 时携带。</summary>
    public EntryFailureReason? EntryFailureReason { get; set; }

    /// <summary>失败/跳过原因的原始异常消息（仅供 UI tooltip；勿展示于摘要正文）。无异常对象时（如条目丢失）为 null。</summary>
    public string? EntryErrorDetail { get; set; }

    /// <summary>失败/跳过原因异常的 HResult（仅供 UI 解析 Win32 可操作提示，如磁盘满/占用/路径过长）。无异常时为 null。</summary>
    public int? EntryErrorHResult { get; set; }

    /// <summary>整体压缩后字节（后置回填；0 = 未知）。</summary>
    public long TotalCompressedBytes { get; set; }
}

/// <summary>
/// 阶段上报便捷入口：引擎在阶段边界调用一次即可，无需构造完整进度报告。
/// </summary>
public static class ArchiveProgressPhaseExtensions
{
    /// <summary>上报一个只携带 <see cref="ArchiveProgress.Phase"/> 的进度报告（progress 为 null 时静默跳过）。</summary>
    public static void ReportPhase(this IProgress<ArchiveProgress>? progress, ArchivePhase phase)
        => progress?.Report(new ArchiveProgress { Phase = phase });
}

/// <summary>
/// 解压操作的结果统计。
/// </summary>
public class ExtractResult
{
    /// <summary>成功提取的条目数。</summary>
    public int SucceededEntries { get; init; }
    /// <summary>因权限不足等原因跳过的条目数。</summary>
    public int FailedEntries { get; init; }
    /// <summary>是否有条目失败。</summary>
    public bool HasFailures => FailedEntries > 0;

    /// <summary>因冲突策略跳过的条目数。</summary>
    public int SkippedEntries { get; init; }

    /// <summary>被覆盖写入的已有文件数。</summary>
    public int OverwrittenEntries { get; init; }
}

    /// <summary>
    /// 压缩引擎接口
    /// </summary>
    public interface IArchiveEngine
    {
        /// <summary>
        /// 是否支持此格式
        /// </summary>
        bool CanHandle(ArchiveFormat format);

        /// <summary>
        /// 解压到指定目录
        /// </summary>
        Task<ExtractResult> ExtractAsync(string archivePath, string destinationPath, string? password = null, IProgress<ArchiveProgress>? progress = null, CancellationToken cancellationToken = default, ArchiveOptions? options = null);

        /// <summary>
        /// 压缩指定目录/文件
        /// </summary>
        Task CompressAsync(string[] sourcePaths, string outputPath, ArchiveOptions options, IProgress<ArchiveProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// 列出压缩包内容
        /// </summary>
        /// <param name="fileNameEncoding">
        /// 条目名编码键（见 <see cref="NameEncodingCatalog"/>），null / <c>auto</c> = 引擎自动检测。
        /// 追加在 <paramref name="cancellationToken"/> 之后，避免破坏既有按位置传参的调用点。
        /// </param>
        /// <param name="onEncodingResolved">实际使用的编码键回调（供 UI 回显检测结果）；不支持猜测的引擎可忽略。</param>
        Task<IReadOnlyList<ArchiveItem>> ListEntriesAsync(
            string archivePath,
            string? password = null,
            CancellationToken cancellationToken = default,
            string? fileNameEncoding = null,
            Action<string>? onEncodingResolved = null);

        /// <summary>
        /// 测试压缩包完整性
        /// </summary>
        Task<bool> TestArchiveAsync(string archivePath, string? password = null, IProgress<ArchiveProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// 从压缩包中提取指定条目到目标目录。
        /// 用于过滤解压场景（仅解压匹配条件的条目）。
        /// </summary>
        Task ExtractEntriesAsync(
            string archivePath,
            IReadOnlyList<string> entryKeys,
            string destinationPath,
            string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default,
            ArchiveOptions? options = null,
            IReadOnlyDictionary<string, string>? outputPathOverrides = null);

        /// <summary>
        /// 向已存在的压缩包中添加文件（原地更新）
        /// </summary>
        /// <param name="entryBasePath">压缩包内的目标路径，例如 "subdir/" 表示添加到 subdir 目录下，null 或 "" 表示根目录。</param>
        Task AddToArchiveAsync(string archivePath, string[] sourcePaths, ArchiveOptions options, IProgress<ArchiveProgress>? progress = null, CancellationToken cancellationToken = default, string? entryBasePath = null);

        /// <summary>
        /// 从压缩包中删除指定条目（原地更新）
        /// </summary>
        /// <param name="archivePath">压缩包路径</param>
        /// <param name="entryPaths">要删除的条目路径列表（如 ["file.txt", "subdir/nested.txt"]）</param>
        /// <param name="password">密码（可选）</param>
        /// <param name="progress">进度报告</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <param name="options">
        /// 压缩选项。删除会整包重写，仅 <see cref="ArchiveOptions.FileNameEncoding"/> 被使用：
        /// 决定存活条目重写时的文件名编码。传 null 时引擎按包内 bit 11 推断
        /// （调用方应尽量透传用户的编码设置，避免把存活条目降级成乱码）。
        /// </param>
        /// <exception cref="ArchiveEntryNotFoundException">
        /// 目标条目在压缩包中一个都匹配不到（派生自 <see cref="FileNotFoundException"/>，只捕获基类也不会漏）
        /// </exception>
        /// <exception cref="NotSupportedException">此格式不支持删除操作</exception>
        Task DeleteEntriesAsync(string archivePath, string[] entryPaths, string? password = null, IProgress<ArchiveProgress>? progress = null, CancellationToken cancellationToken = default, ArchiveOptions? options = null);

        /// <summary>
        /// 此引擎是否支持向压缩包添加文件。
        /// </summary>
        bool CanAdd(ArchiveFormat format) => false;

        /// <summary>
        /// 此引擎是否支持从压缩包删除文件。
        /// </summary>
        bool CanDelete(ArchiveFormat format) => false;

        /// <summary>
        /// 此引擎是否支持并行解压。
        /// </summary>
        bool SupportsParallelExtract => false;
    }

/// <summary>
/// 引擎工厂
/// </summary>
public static class ArchiveEngineFactory
{
    /// <summary>
    /// 支持的档案文件扩展名：能否**打开**看这里。
    /// </summary>
    /// <remarks>
    /// 内容来自 <see cref="ArchiveExtensionCatalog.EngineExtensions"/>（单一事实源）：
    /// 加格式只改目录一处，设置页列表、文件关联默认值、打开对话框筛选会一起跟上。
    /// `.jar / .war / .ear / .apk` 本质是 ZIP（issue #54），能打开也能解压；
    /// 是否**注册文件关联**是另一件事，见 <c>ShellIntegration.ArchiveExtensions</c>
    /// （默认不抢默认程序，见 `.omo/plans/未开始/format-detection-container-sfx.md`）。
    /// </remarks>
    public static readonly string[] SupportedExtensions =
        [.. ArchiveExtensionCatalog.EngineExtensions];

    private static readonly List<IArchiveEngine> _engines = new();

    static ArchiveEngineFactory()
    {
        // 注册引擎
        _engines.Add(new MantisZip.Core.Engines.ZipEngine());
        _engines.Add(new MantisZip.Core.Engines.SevenZipEngine());
        _engines.Add(new MantisZip.Core.Engines.TarGzEngine());
    }

    public static IArchiveEngine? GetEngine(ArchiveFormat format)
    {
        var engine = _engines.FirstOrDefault(e => e.CanHandle(format));
        CoreLog.Info($"ArchiveEngineFactory.GetEngine: format={format} -> {engine?.GetType().Name ?? "null"}");
        return engine;
    }

    /// <summary>
    /// 根据文件扩展名推断档案格式。
    /// </summary>
    public static ArchiveFormat GetFormatByExtension(string filePath)
    {
        if (filePath.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            return ArchiveFormat.Tar;

        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".zip" => ArchiveFormat.Zip,
            ".7z" => ArchiveFormat.SevenZip,
            ".tar" or ".tgz" or ".gz" => ArchiveFormat.Tar,
            ".rar" => ArchiveFormat.Rar,
            ".iso" => ArchiveFormat.Iso,
            // jar/war/ear/apk 就是 ZIP（issue #54）
            ".jar" or ".war" or ".ear" or ".apk" => ArchiveFormat.Zip,
            // ⚠️ 默认分支是**载荷**：魔数兜底路径依赖「未知扩展名 → Zip」来决定能否 seed 条目、
            // 能否追加（见 ExtractFlow.CanSeedEntries / CompressService）。不要改成 null。
            _ => ArchiveFormat.Zip
        };
    }

    /// <summary>
    /// 解析「这个路径该由哪个格式域 / 读取器处理」（有效格式）。
    /// UI 的格式标签、缩略图、双击打开、单条提取都吃这个值；**判断分卷 / SFX 路径时不要再用
    /// <see cref="GetFormatByExtension"/> 直判**——它只看扩展名，会把 <c>1.7z.001</c> 判成 Zip。
    /// </summary>
    /// <remarks>
    /// <para>两套事实源分裂过一次（2026-11-05，KI-017）：引擎路由 <see cref="GetEngineByExtension"/>
    /// 认分卷 → SevenZipEngine，而格式身份 <see cref="GetFormatByExtension"/> 对 <c>1.7z.001</c>
    /// 只看到 <c>.001</c>、落到默认分支 <c>Zip</c>。于是分卷 7z 的预览 / 双击打开 / 缩略图全走
    /// SharpCompress，报 <c>Failed to locate the Zip Header</c>；固实 SFX 的
    /// <c>IsCurrentSevenZipSolid</c> 守卫也失效（每个缩略图退化成整包解压）。</para>
    /// <para>语义是「<b>谁能读</b>」而不是「里面装的什么」：分卷与 SFX 只有 7z.dll 读得动，所以统一返回
    /// <see cref="ArchiveFormat.SevenZip"/>。`.zip.001` / `.z01` 里的载荷仍是 zip，但读取器是
    /// SevenZipEngine——下游的代码页、注释、添加条目都应按**读取器能力**判断。</para>
    /// </remarks>
    public static ArchiveFormat ResolveReaderFormat(string filePath)
    {
        // 分卷：与 GetEngineByExtension 的分支逐字对应（改一处必须改另一处，守卫 `formatidentity` 盯着）。
        if (ArchiveVolumeSet.TryGetVolumeBase(filePath, out var volumeBase, out _))
        {
            var baseFormat = GetFormatByExtension(volumeBase);
            if (baseFormat is ArchiveFormat.Zip or ArchiveFormat.SevenZip or ArchiveFormat.Rar)
                return ArchiveFormat.SevenZip;

            // 分卷但载荷不是 7z.dll 的强项（如 .tar.001）：按**基名**判，别落到 `.001` 那个占位默认值。
            return baseFormat;
        }

        // SFX（issue #36）：MZ 桩 + 内嵌包同样只有 7z.dll 读得动。只对**目录里没有的扩展名**探文件头，
        // 否则 GetFormat 这条热路径（密码缓存键等一次会话几十次）会反复读盘。
        if (!ArchiveExtensionCatalog.Contains(Path.GetExtension(filePath))
            && SfxProbe.TryGetPayloadFormat(filePath) is not null)
        {
            return ArchiveFormat.SevenZip;
        }

        return GetFormatByExtension(filePath);
    }

    /// <summary>
    /// 分卷集的锚点路径（issue #70①）：传入 <c>.002</c> 之后的任意一卷都回到 <c>.001</c>；
    /// 首卷缺失时返回原路径，让上游按「文件不存在 / 打不开」处理，而不是静默换一个包。
    /// </summary>
    public static string ResolveVolumeAnchor(string filePath)
        => ArchiveVolumeSet.FindFirstVolume(filePath) ?? filePath;

    public static IArchiveEngine? GetEngineByExtension(string filePath)
    {
        // 分卷集（issue #70①）：7z / zip / rar 的多卷只有第一卷带完整头部，SharpCompress 不支持多卷
        // （.zip.001 会抛 "Failed to locate the Zip Header"）；7z.dll 原生支持，故一律交给 SevenZipEngine。
        if (ArchiveVolumeSet.TryGetVolumeBase(filePath, out var volumeBase, out _)
            && GetFormatByExtension(volumeBase) is ArchiveFormat.Zip or ArchiveFormat.SevenZip or ArchiveFormat.Rar)
        {
            CoreLog.Info($"ArchiveEngineFactory.GetEngineByExtension: 分卷 {filePath} -> SevenZipEngine");
            return GetEngine(ArchiveFormat.SevenZip);
        }

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        var engine = ext switch
        {
            ".zip" => GetEngine(ArchiveFormat.Zip),
            ".7z" => GetEngine(ArchiveFormat.SevenZip),
            ".tar" or ".tgz" or ".gz" => GetEngine(ArchiveFormat.Tar),
            ".rar" => GetEngine(ArchiveFormat.Rar),
            ".iso" => GetEngine(ArchiveFormat.Iso),
            // jar/war/ear/apk 就是 ZIP（issue #54）
            ".jar" or ".war" or ".ear" or ".apk" => GetEngine(ArchiveFormat.Zip),
            _ => null
        };

        if (engine != null)
        {
            CoreLog.Info($"ArchiveEngineFactory.GetEngineByExtension: path={filePath}, ext={ext} -> {engine.GetType().Name}");
            return engine;
        }

        // 扩展名未匹配 → 尝试魔数检测兜底（如 .epub / .dmg / 无扩展名文件等）
        var magicEngine = GetEngineByMagic(filePath);
        if (magicEngine != null)
        {
            CoreLog.Info($"ArchiveEngineFactory.GetEngineByMagic: path={filePath} -> {magicEngine.GetType().Name}");
            return magicEngine;
        }

        CoreLog.Info($"ArchiveEngineFactory.GetEngineByExtension: path={filePath}, ext={ext} -> null");
        return null;
    }

    /// <summary>
    /// 通过文件头部魔数检测档案格式，返回对应的引擎。
    /// 用于扩展名无法识别时的兜底（如 .epub、无扩展名文件等）。
    /// </summary>
    private static IArchiveEngine? GetEngineByMagic(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            int headSize = (int)Math.Min(fs.Length, 4096);
            if (headSize < 4) return null; // 至少需要 4 字节来识别常见魔数
            byte[] head = new byte[headSize];
            int read = fs.Read(head, 0, headSize);
            if (read == 0) return null;

            // 只判**容器**，不判子类型（issue #54：jar 的首条目 META-INF/MANIFEST.MF 会被子类型逻辑
            // 判成 ODT，而 ODT 没有引擎 —— 这就是「识别得越细越打不开」）。
            var container = FileFormatDetector.DetectContainer(head, read);
            var archiveFormat = MapContainerToArchiveFormat(container);
            if (archiveFormat != null)
                return GetEngine(archiveFormat.Value);

            // 自解压包（SFX）：MZ 桩之后挂着 zip/7z/rar（issue #36）。
            // 交给 SevenZipEngine —— 7z.dll 会自己按签名搜索内嵌包；
            // 绝不能交给 ZipEngine（SharpCompress 对 SFX zip 静默返回 0 个条目，比报错更糟）。
            if (SfxProbe.TryDetectEmbeddedContainer(filePath, head, read, out _))
            {
                CoreLog.Info($"ArchiveEngineFactory: SFX detected, routing to SevenZipEngine: {filePath}");
                return GetEngine(ArchiveFormat.SevenZip);
            }

            return null;
        }
        catch (Exception ex)
        {
            CoreLog.Trace($"ArchiveEngineFactory.GetEngineByMagic: failed to read {filePath}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 将魔数检测出的**容器**映射到 <see cref="ArchiveFormat"/>。
    /// </summary>
    /// <remarks>
    /// 这是恒等映射（7 个容器 → 6 个可执行格式，GZip 落到 Tar 的引擎），**有意不掺子类型**：
    /// 任何「识别得更细 ⇒ 反倒没有引擎」的写法都会让文件打不开（issue #54 的教训）。
    /// 返回 null 表示不是已知压缩包容器。
    /// </remarks>
    private static ArchiveFormat? MapContainerToArchiveFormat(ContainerFormat container)
    {
        return container switch
        {
            ContainerFormat.Zip => ArchiveFormat.Zip,
            ContainerFormat.SevenZip => ArchiveFormat.SevenZip,
            ContainerFormat.Rar => ArchiveFormat.Rar,
            ContainerFormat.Tar => ArchiveFormat.Tar,
            ContainerFormat.GZip => ArchiveFormat.GZip,
            ContainerFormat.Iso => ArchiveFormat.Iso,
            _ => null
        };
    }

    /// <summary>
    /// 根据文件扩展名获取引擎，未匹配时返回 <paramref name="fallback"/>。
    /// </summary>
    public static IArchiveEngine GetEngineByExtension(string filePath, IArchiveEngine fallback)
    {
        return GetEngineByExtension(filePath) ?? fallback;
    }
}