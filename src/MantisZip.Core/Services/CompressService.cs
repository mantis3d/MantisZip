using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Engines;
using MantisZip.Core.Models;
using MantisZip.Core.Utils;

namespace MantisZip.Core.Services;

/// <summary>
/// 压缩请求参数，由调用方构造后传入 <see cref="CompressService.CompressAsync"/>。
/// 调用方负责：密码匹配（PasswordManager）、ProgressWindow 生命周期、结果处理。
/// </summary>
public class CompressRequest
{
    /// <summary>源文件/目录路径列表</summary>
    public List<string> SourcePaths { get; init; } = new();

    /// <summary>输出模式：Manual / Separate</summary>
    public CompressOutputMode Mode { get; init; }

    /// <summary>压缩格式："zip" / "7z" / "tar.gz"</summary>
    public string Format { get; init; } = "zip";

    /// <summary>压缩级别 1–9，默认 5</summary>
    public int CompressionLevel { get; init; } = 5;

    /// <summary>加密密码（调用方已完成密码库匹配），null 表示不加密</summary>
    public string? Password { get; init; }

    /// <summary>分卷大小（字节），0 表示不分卷</summary>
    public long SplitSize { get; init; }

    /// <summary>原始注释文本（Service 内部按 <see cref="CommentDistribution"/> 策略分配）</summary>
    public string? Comment { get; init; }

    /// <summary>多压缩包时注释的分配方式</summary>
    public CommentDistribution CommentDistribution { get; init; }

    /// <summary>是否加密压缩包</summary>
    public bool Encrypt { get; init; }

    /// <summary>Manual 模式：由调用方预计算的输出路径</summary>
    public string? OutputPath { get; init; }

    /// <summary>
    /// 文件名模板（占位符形式，如 <c>{name}_{date}</c>）。null/空白 = 未启用（走旧命名）。
    /// 要保留源的原始扩展名，在模板里写 <c>{ext}</c>。
    /// 有 <see cref="Plan"/> 时模板不参与执行（路径以 B 为准），但仍需照传：CLI 的
    /// <c>--compress-separate</c> 靠它把命名规则带到无预览的路径上。
    /// </summary>
    public string? FileNameTemplate { get; init; }

    /// <summary>
    /// 模板里的 <c>{date}</c>/<c>{datetime}</c> 用的时间戳。调用方在**批开始时取一次**、
    /// 整批共用 —— 跨午夜也不会出现一半新日期一半旧日期。null = 取当前时刻。
    /// </summary>
    public DateTime? TemplateTimestamp { get; init; }

    /// <summary>
    /// 过滤后的压缩计划（B 数据集）。由 CompressFlow.BuildRequest 从预览构建结果注入。
    /// 非 null 时：Separate 模式按逐项（SourcePath + OutputArchivePath + IncludedFiles 白名单）执行；
    /// Manual 模式合并全部 IncludedFiles 为单一白名单。路径一律以 B 为准，不重算。
    /// </summary>
    public CompressPlan? Plan { get; init; }

    /// <summary>
    /// 输出文件已存在（文件冲突）的默认处理："overwrite" / "add" / "rename" / "skip"，
    /// null 或 "ask" = 弹窗询问（默认）。由 UI/CLI 注入，CompressFlow.CreateResolver 消费。
    /// </summary>
    public string? ConflictAction { get; init; }

    /// <summary>压缩单文件夹时是否保留外层目录根，仅 SevenZipEngine 有效</summary>
    public bool PreserveDirectoryRoot { get; init; } = true;

    /// <summary>
    /// 「包内根目录」四态（见 <see cref="RootDirectoryMode"/>）：原样 / 智能去除唯一根 /
    /// 智能添加唯一根 / 始终添加唯一根。默认 <see cref="RootDirectoryMode.Original"/> = 逐字节不变。
    /// </summary>
    public RootDirectoryMode RootMode { get; init; } = RootDirectoryMode.Original;

    /// <summary>
    /// 「加一层根目录」时用的根名；空 = 由引擎回落到压缩包文件名去扩展名。
    /// 仅 <see cref="RootMode"/> 为 <see cref="RootDirectoryMode.SmartWrap"/> /
    /// <see cref="RootDirectoryMode.AlwaysWrap"/> 时有意义。
    /// </summary>
    public string? WrapRoot { get; init; }

    /// <summary>ZIP 文件名编码："utf-8" / "gbk" / "default"，null 表示引擎默认</summary>
    public string? FileNameEncoding { get; init; }

    /// <summary>7z 压缩方法："LZMA" / "LZMA2" / "PPMd" / "BZip2" / "Deflate"，null 表示引擎默认</summary>
    public string? SevenZipCompressionMethod { get; init; }

    /// <summary>7z 固实压缩标志</summary>
    public bool SevenZipSolid { get; init; } = true;

    /// <summary>7z 固实块大小：null/""=默认，或 "64m" / "256m" / "512m" / "1g"</summary>
    public string? SevenZipSolidBlockSize { get; init; }

    /// <summary>7z 字典大小：null/""=默认，或 "64m" / "256m" / "1g" / "4g"</summary>
    public string? SevenZipDictionarySize { get; init; }

    /// <summary>7z Word Size（快速字节数），null 表示引擎默认</summary>
    public int? SevenZipNumFastBytes { get; init; }

    /// <summary>7z 匹配器：null/""=默认，或 "bt2" / "bt3" / "bt4"</summary>
    public string? SevenZipMatchFinder { get; init; }

    /// <summary>7z 多线程压缩（mt=on）。默认 true，利用多核 CPU 并行压缩。</summary>
    public bool SevenZipMultithreaded { get; init; } = true;

    /// <summary>自适应压缩：已压缩文件自动 Store。仅 ZIP+Deflate。</summary>
    public bool AdaptiveCompression { get; init; }

    /// <summary>魔数检测：自适应开启时增强识别。</summary>
    public bool AdaptiveSmartDetect { get; init; }

    /// <summary>多线程压缩：可压缩文件走 SharpSevenZip mt=on。</summary>
    public bool MultiThreadedCompression { get; init; }

    /// <summary>N 组并行压缩的目标组数；0 = 引擎默认 <c>clamp(CPU 核数, 4, 16)</c>，显式 1..16 照旧生效。</summary>
    public int ParallelCompressDegree { get; init; } = 0;


    /// <summary>用户自定义自适应覆盖规则（Phase 2 / Task 10）：优先级高于内置已压缩判定</summary>
    public List<AdaptiveOverrideRule> AdaptiveOverrides { get; init; } = new();

    /// <summary>用户自定义格式定义（供规则按 FormatId 反查扩展名）</summary>
    public List<FormatDefinition> CustomFormats { get; init; } = new();

    /// <summary>ZIP 压缩方法：null/""=默认（Deflate），或 "deflate64" / "bzip2" / "lzma" / "ppmd" / "store"</summary>
    public string? ZipCompressionMethod { get; init; }

    /// <summary>ZIP 加密方式：null/""=默认（AES-256），或 "aes192" / "aes128" / "zipcrypto"</summary>
    public string? ZipEncryptionMethod { get; init; }

    /// <summary>7z 加密文件名（EncryptHeaders），默认 true</summary>
    public bool SevenZipEncryptHeaders { get; init; } = true;

    /// <summary>
    /// 源文件读取错误回调（如文件正被占用无法读取）。引擎在逐文件读取失败时
    /// 重试并调用此回调让用户选择 重试/跳过/中止；null 表示重试耗尽后直接中止整个压缩。
    /// 由调用方注入（Avalonia 经 CompressFlow.CreateErrorResolver 弹 ErrorDialog）。
    /// 回调在后台线程被调用，实现需自行处理 UI 线程调度。
    /// </summary>
    public Func<FileErrorInfo, FileErrorAction>? ErrorResolver { get; init; }
}

/// <summary>
/// 压缩结果统计
/// </summary>
public class CompressResult
{
    /// <summary>成功压缩的数量</summary>
    public int Succeeded { get; init; }

    /// <summary>失败的数量</summary>
    public int Failed { get; init; }

    /// <summary>跳过（Cancel 或无效源文件）的数量</summary>
    public int Skipped { get; init; }
}

/// <summary>
/// 统一的压缩服务，处理所有压缩入口的公共逻辑。
/// GUI (CompressSettingsWindow) 和 CLI (App.Cli) 均通过此服务执行压缩。
/// 调用方负责创建/关闭 ProgressWindow、密码匹配、冲突弹窗实现。
/// </summary>
public static class CompressService
{
    /// <summary>
    /// 预计算压缩输出路径列表。用于调用方在启动前显示批处理文件列表。
    /// Separate 模式：每个源文件对应一个输出路径。
    /// Manual 模式：单个输出路径。
    /// </summary>
    public static List<string> GetOutputPaths(CompressRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // B 数据集存在时以 B 为准（预览 = 实际，输出路径不重算）
        if (request.Plan != null)
        {
            return request.Mode switch
            {
                CompressOutputMode.Separate => request.Plan.Items
                    .Select(i => i.OutputArchivePath)
                    .ToList(),
                CompressOutputMode.Manual =>
                    !string.IsNullOrEmpty(request.Plan.OutputPath)
                        ? new List<string> { request.Plan.OutputPath }
                        : new List<string>(), // fallback（正常不会走到）
                _ => throw new ArgumentOutOfRangeException(nameof(request.Mode))
            };
        }

        return request.Mode switch
        {
            CompressOutputMode.Separate => request.SourcePaths
                .Select((p, index) => ComputeSeparateOutputPath(request, p, index + 1))
                .ToList(),
            CompressOutputMode.Manual =>
                !string.IsNullOrEmpty(request.OutputPath)
                    ? new List<string> { request.OutputPath }
                    : request.SourcePaths.ToList(), // fallback
            _ => throw new ArgumentOutOfRangeException(nameof(request.Mode))
        };
    }

    /// <summary>
    /// 执行压缩操作。根据 <paramref name="request"/> 中的 <see cref="CompressOutputMode"/>
    /// 自动选择循环（Separate）或单次（Manual）执行路径。
    /// </summary>
    /// <param name="request">压缩参数</param>
    /// <param name="conflictResolver">文件冲突回调，null 表示直接覆盖</param>
    /// <param name="progress">整体进度报告</param>
    /// <param name="ct">取消令牌</param>
    /// <param name="onItemStatus">逐项状态回调（批处理列表状态）</param>
    /// <param name="onItemOutputPath">冲突解决后的最终输出路径回调（索引, 绝对路径）。
    /// 「自动重命名」或用户在冲突对话框里改了包名时，实际输出路径与计划路径不同，
    /// UI 需要据此把批处理列表里的旧包名换成新包名；覆盖/追加时传回的路径与计划一致。</param>
    /// <returns>压缩结果统计</returns>
    public static async Task<CompressResult> CompressAsync(
        CompressRequest request,
        CompressConflictResolver? conflictResolver,
        IProgress<ArchiveProgress> progress,
        CancellationToken ct,
        Action<int, BatchItemStatus>? onItemStatus = null,
        Action<int, string>? onItemOutputPath = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);

        CoreLog.Info($"CompressService.CompressAsync: mode={request.Mode}, format={request.Format}, sources={request.SourcePaths.Count}");

        return request.Mode switch
        {
            CompressOutputMode.Separate => await CompressSeparateAsync(request, conflictResolver, progress, ct, onItemStatus, onItemOutputPath),
            CompressOutputMode.Manual => await CompressSingleAsync(request, conflictResolver, progress, ct, onItemOutputPath),
            _ => throw new ArgumentOutOfRangeException(nameof(request.Mode), request.Mode, null)
        };
    }

    /// <summary>
    /// Separate 模式：遍历 SourcePaths，每个源文件独立计算输出路径并压缩。
    /// 当 <see cref="CompressRequest.Plan"/> 非 null 时，逐项消费 B 数据集
    /// （SourcePath + OutputArchivePath + IncludedFiles 白名单），输出路径与预览树同源，不重算。
    /// </summary>
    private static async Task<CompressResult> CompressSeparateAsync(
        CompressRequest request,
        CompressConflictResolver? conflictResolver,
        IProgress<ArchiveProgress> progress,
        CancellationToken ct,
        Action<int, BatchItemStatus>? onItemStatus = null,
        Action<int, string>? onItemOutputPath = null)
    {
        int succeeded = 0, failed = 0, skipped = 0;
        // 包级产物去向（跳过 / 出错 / 已覆盖 / 追加 / 重命名）——与上面三个「结束时返回给
        // 调用方」的局部计数并列：那三个进度窗看不到，这一个随每次 ReportOverallProgress 带出。
        var outcomes = new ArchiveOutcomeCounter();

        // B 数据集提供 (sourcePath, outputPath, whitelist) 三元组；无 B 时退化为 (sourcePath, ComputeSeparateOutputPath, null)
        var planItems = request.Plan?.Items;
        int total = planItems?.Count ?? request.SourcePaths.Count;

        for (int i = 0; i < total; i++)
        {
            ct.ThrowIfCancellationRequested();

            var sourcePath = planItems != null ? planItems[i].SourcePath : request.SourcePaths[i];
            CoreLog.Info($"CompressService: processing item {i + 1}/{total}: {sourcePath}");

            // 1. 验证源文件/目录存在
            if (!File.Exists(sourcePath) && !Directory.Exists(sourcePath))
            {
                CoreLog.Info($"CompressService: source not found, skipping: {sourcePath}");
                skipped++;
                outcomes.RecordSkipped();
                ReportOverallProgress(progress, i + 1, total, sourcePath, outcomes);
                onItemStatus?.Invoke(i, BatchItemStatus.Skipped);
                continue;
            }

            // 2. 计算输出路径（B 优先，否则本地公式）
            var outputPath = planItems != null
                ? planItems[i].OutputArchivePath
                : ComputeSeparateOutputPath(request, sourcePath, i + 1);

            // 2b. 该源的文件白名单（过滤激活时 B 提供匹配文件清单；null = 不过滤）
            IReadOnlySet<string>? whitelist = planItems?[i].IncludedFiles != null
                ? new HashSet<string>(planItems[i].IncludedFiles!, StringComparer.OrdinalIgnoreCase)
                : null;

            // 3. 获取引擎
            var engine = ArchiveEngineFactory.GetEngineByExtension(outputPath, new ZipEngine());

            // 4. 冲突检测与解决
            // ⚠️ ResolveConflictAsync 在**输出不存在**时也返回 Overwrite（:484-485），
            // 所以「是不是真的覆盖了旧包」必须看决策前的 File.Exists，不能看 Action。
            bool outputExistedBefore = File.Exists(outputPath);
            var resolution = await ResolveConflictAsync(outputPath, engine, conflictResolver);
            CoreLog.Info($"CompressService: conflict resolution for {outputPath}: {resolution.Action}");

            if (resolution.Action == CompressConflictAction.Cancel)
            {
                CoreLog.Info($"CompressService: cancelled by user, skipping: {outputPath}");
                skipped++;
                outcomes.RecordSkipped();
                ReportOverallProgress(progress, i + 1, total, sourcePath, outcomes);
                onItemStatus?.Invoke(i, BatchItemStatus.Skipped);
                continue;
            }

            if (resolution.Action == CompressConflictAction.Rename)
            {
                outputPath = ComputeRenamedPath(outputPath, resolution.CustomName);
                engine = ArchiveEngineFactory.GetEngineByExtension(outputPath, new ZipEngine());
                outcomes.RecordRenamed();
                // 改名后写的是**新路径**，旧包没被动过 ⇒ 不算覆盖（否则改名会被双重计一次）
                outputExistedBefore = false;
                CoreLog.Info($"CompressService: renamed to: {outputPath}");
            }

            // 通知 UI 当前批处理项开始（必须在实际压缩前调用）
            onItemStatus?.Invoke(i, BatchItemStatus.InProgress);

            // 冲突解决后回报最终输出路径：自动重命名/手输包名时实际路径与计划路径不同，
            // UI 批次列表据此把旧包名换成新包名（覆盖/追加时两者一致，回调仍照发）
            onItemOutputPath?.Invoke(i, outputPath);

            // 5. 注释分配
            var comment = GetCommentForIndex(request, i);

            // 6. 构造 ArchiveOptions
            bool isAdd = resolution.Action == CompressConflictAction.Add;
            var options = BuildOptions(request, comment, isAdd, whitelist);

            // 7. 执行
            try
            {
                if (isAdd)
                {
                    CoreLog.Info($"CompressService: adding to existing archive: {outputPath}");
                    await engine.AddToArchiveAsync(outputPath, new[] { sourcePath }, options, progress, ct);
                }
                else
                {
                    CoreLog.Info($"CompressService: compressing to: {outputPath}");
                    await engine.CompressAsync(new[] { sourcePath }, outputPath, options, progress, ct);
                }

                succeeded++;
                if (isAdd)
                    outcomes.RecordAdded();
                else if (outputExistedBefore)
                    outcomes.RecordOverwritten();
                ReportOverallProgress(progress, i + 1, total, sourcePath, outcomes);
                onItemStatus?.Invoke(i, BatchItemStatus.Completed);
                CoreLog.Info($"CompressService: item {i + 1}/{total} succeeded");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                CoreLog.Error($"CompressService: item {i + 1}/{total} failed", ex);
                failed++;
                outcomes.RecordFailed();
                ReportOverallProgress(progress, i + 1, total, sourcePath, outcomes);
                onItemStatus?.Invoke(i, BatchItemStatus.Failed);
            }
        }

        CoreLog.Info($"CompressService.CompressSeparateAsync: succeeded={succeeded}, failed={failed}, skipped={skipped}");
        return new CompressResult { Succeeded = succeeded, Failed = failed, Skipped = skipped };
    }

    /// <summary>
    /// Manual 模式：单次压缩，所有 SourcePaths 作为整体传入引擎。
    /// </summary>
    private static async Task<CompressResult> CompressSingleAsync(
        CompressRequest request,
        CompressConflictResolver? conflictResolver,
        IProgress<ArchiveProgress> progress,
        CancellationToken ct,
        Action<int, string>? onItemOutputPath = null)
    {
        ct.ThrowIfCancellationRequested();

        var outputPath = request.OutputPath
            ?? throw new InvalidOperationException("OutputPath is required for Manual mode.");

        CoreLog.Info($"CompressService: single mode, output: {outputPath}");

        var engine = ArchiveEngineFactory.GetEngineByExtension(outputPath, new ZipEngine());

        // 包级产物去向（UI 侧单包不显示包级卡，但记账保持两条路径对称，便于 CLI / 未来消费）
        var outcomes = new ArchiveOutcomeCounter();

        // 冲突检测
        // ⚠️ 同批量路径：ResolveConflictAsync 在输出不存在时也返回 Overwrite，
        // 真覆盖必须看决策前的 File.Exists。
        bool outputExistedBefore = File.Exists(outputPath);
        var resolution = await ResolveConflictAsync(outputPath, engine, conflictResolver);
        CoreLog.Info($"CompressService: conflict resolution for {outputPath}: {resolution.Action}");

        if (resolution.Action == CompressConflictAction.Cancel)
        {
            CoreLog.Info("CompressService: cancelled by user");
            outcomes.RecordSkipped();
            ReportOverallProgress(progress, 1, 1, Path.GetFileName(outputPath), outcomes);
            return new CompressResult { Succeeded = 0, Failed = 0, Skipped = 1 };
        }

        var resolvedOutputPath = outputPath;
        if (resolution.Action == CompressConflictAction.Rename)
        {
            resolvedOutputPath = ComputeRenamedPath(outputPath, resolution.CustomName);
            engine = ArchiveEngineFactory.GetEngineByExtension(resolvedOutputPath, new ZipEngine());
            outcomes.RecordRenamed();
            // 改名后写的是**新路径**，旧包没被动过 ⇒ 不算覆盖
            outputExistedBefore = false;
            CoreLog.Info($"CompressService: renamed to: {resolvedOutputPath}");
        }

        // 冲突解决后回报最终输出路径（批量列表只有一行，索引恒为 0）
        onItemOutputPath?.Invoke(0, resolvedOutputPath);

        var comment = GetCommentForIndex(request, 0);
        bool isAdd = resolution.Action == CompressConflictAction.Add;

        // B 数据集：合并全部源的白名单（过滤激活时只压匹配文件；null = 不过滤）
        IReadOnlySet<string>? whitelist = null;
        if (request.Plan?.Items is { Count: > 0 } planItems)
        {
            var matched = planItems
                .Where(i => i.IncludedFiles != null)
                .SelectMany(i => i.IncludedFiles!)
                .ToArray();
            if (matched.Length > 0)
                whitelist = new HashSet<string>(matched, StringComparer.OrdinalIgnoreCase);
        }

        var options = BuildOptions(request, comment, isAdd, whitelist);

        var sourceArray = request.SourcePaths.ToArray();

        try
        {
            if (isAdd)
            {
                CoreLog.Info($"CompressService: adding to existing archive: {resolvedOutputPath}");
                await engine.AddToArchiveAsync(resolvedOutputPath, sourceArray, options, progress, ct);
            }
            else
            {
                CoreLog.Info($"CompressService: compressing to: {resolvedOutputPath}");
                await engine.CompressAsync(sourceArray, resolvedOutputPath, options, progress, ct);
            }

            if (isAdd)
                outcomes.RecordAdded();
            else if (outputExistedBefore)
                outcomes.RecordOverwritten();
            ReportOverallProgress(progress, 1, 1, Path.GetFileName(resolvedOutputPath), outcomes);

            CoreLog.Info("CompressService: single mode succeeded");
            return new CompressResult { Succeeded = 1, Failed = 0, Skipped = 0 };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CoreLog.Error("CompressService: single mode failed", ex);
            outcomes.RecordFailed();
            ReportOverallProgress(progress, 1, 1, Path.GetFileName(resolvedOutputPath), outcomes);
            return new CompressResult { Succeeded = 0, Failed = 1, Skipped = 0 };
        }
    }

    /// <summary>
    /// Separate 模式：为单个源文件计算输出路径。
    /// 唯一实现收敛到 <see cref="CompressPathPlanner"/>（目录源用完整目录名，文件源恒去扩展名）。
    /// 仅无 B 数据集时（如 CLI）退化使用；有 B 时路径一律取 B 的 OutputArchivePath。
    /// <paramref name="sequence"/> 是 1 基序号，供模板的 <c>{seq}</c> 使用。
    /// </summary>
    private static string ComputeSeparateOutputPath(CompressRequest request, string sourcePath, int sequence)
        => CompressPathPlanner.ComputeOutputPath(
            sourcePath, request.Format,
            request.FileNameTemplate, sequence, request.TemplateTimestamp);

    /// <summary>
    /// 根据冲突处理结果计算新的输出路径。
    /// <paramref name="customName"/> 不为 null/空时作为文件名使用，否则自动生成唯一路径。
    /// </summary>
    private static string ComputeRenamedPath(string outputPath, string? customName)
    {
        if (!string.IsNullOrEmpty(customName))
        {
            var dir = Path.GetDirectoryName(outputPath) ?? ".";
            return Path.Combine(dir, customName);
        }

        return PathHelper.GetUniquePath(outputPath);
    }

    /// <summary>
    /// 检测文件冲突并异步调用回调。
    /// 文件不存在 → 直接返回 Overwrite（无需处理）；
    /// 文件存在且 resolver 为 null → 返回 Overwrite（静默覆盖）；
    /// 文件存在且 resolver 非 null → 构造 CompressConflictInfo 并 await 回调。
    /// </summary>
    private static async Task<CompressConflictResolution> ResolveConflictAsync(
        string outputPath,
        IArchiveEngine engine,
        CompressConflictResolver? conflictResolver)
    {
        if (!File.Exists(outputPath))
            return new CompressConflictResolution(CompressConflictAction.Overwrite, null);

        if (conflictResolver == null)
            return new CompressConflictResolution(CompressConflictAction.Overwrite, null);

        var format = ArchiveEngineFactory.GetFormatByExtension(outputPath);
        var canAdd = engine.CanAdd(format);

        // SuggestedName 为不含路径的唯一文件名建议，用于对话框预填
        var suggestedName = Path.GetFileName(PathHelper.GetUniquePath(outputPath));

        var info = new CompressConflictInfo(outputPath, canAdd, suggestedName);
        return await conflictResolver(info);
    }

    /// <summary>
    /// 从 CompressRequest 构造 ArchiveOptions。
    /// Add 分支忽略 SplitSize。
    /// CommentDistribution 已由 Service 解析为具体注释文本，options 中设为 AllSame。
    /// </summary>
    private static ArchiveOptions BuildOptions(CompressRequest request, string? resolvedComment, bool isAdd, IReadOnlySet<string>? whitelist = null)
    {
        return new ArchiveOptions
        {
            CompressionLevel = request.CompressionLevel,
            Encrypt = request.Encrypt,
            Password = request.Password,
            SplitSize = isAdd ? 0 : request.SplitSize,
            Comment = resolvedComment,
            CommentDistribution = CommentDistribution.AllSame, // 已由 Service 解析完成
            PreserveDirectoryRoot = request.PreserveDirectoryRoot,
            CompressRootMode = request.RootMode,
            CompressWrapRoot = request.WrapRoot,
            CompressWrapRootTimestamp = request.TemplateTimestamp,
            FileNameEncoding = request.FileNameEncoding,
            SevenZipCompressionMethod = request.SevenZipCompressionMethod,
            SevenZipSolid = request.SevenZipSolid,
            SevenZipSolidBlockSize = request.SevenZipSolidBlockSize,
            SevenZipDictionarySize = request.SevenZipDictionarySize,
            SevenZipNumFastBytes = request.SevenZipNumFastBytes,
            SevenZipMatchFinder = request.SevenZipMatchFinder,
            SevenZipMultithreaded = request.SevenZipMultithreaded,
            AdaptiveCompression = request.AdaptiveCompression,
            AdaptiveSmartDetect = request.AdaptiveSmartDetect,
            MultiThreadedCompression = request.MultiThreadedCompression,
            AdaptiveOverrides = request.AdaptiveOverrides,
            CustomFormats = request.CustomFormats,
            ZipCompressionMethod = request.ZipCompressionMethod,
            ZipEncryptionMethod = request.ZipEncryptionMethod,
            SevenZipEncryptHeaders = request.SevenZipEncryptHeaders,
            ParallelCompressDegree = request.ParallelCompressDegree,
            FileWhitelist = whitelist,
            ErrorResolver = request.ErrorResolver,
        };
    }

    /// <summary>
    /// 根据注释分配策略获取当前索引对应的注释文本。
    /// </summary>
    private static string? GetCommentForIndex(CompressRequest request, int index)
    {
        return request.CommentDistribution switch
        {
            CommentDistribution.AllSame => request.Comment,
            CommentDistribution.FirstOnly => index == 0 ? request.Comment : null,
            CommentDistribution.PerLine when request.Comment != null => GetLineByIndex(request.Comment, index),
            _ => request.Comment
        };
    }

    /// <summary>
    /// 按换行符分割文本，取第 index 行（跳过空行）。
    /// </summary>
    private static string? GetLineByIndex(string text, int index)
    {
        var lines = text.Split('\n')
                        .Select(l => l.Trim())
                        .Where(l => l.Length > 0)
                        .ToArray();
        return index < lines.Length ? lines[index] : null;
    }

    /// <summary>
    /// 报告整体进度。
    /// </summary>
    /// <param name="outcomes">
    /// 包级产物去向计数器（可选）。非 null 时把当前五个计数写进本次报告 —— 这样进度窗的
    /// 「跳过 / 出错 / 已覆盖 / 追加 / 重命名 N 个包」在**任何一个**整包推进点上都是最新值，
    /// 不必等到收尾再补一次（否则中途切换档位会看到恒 0）。
    /// </param>
    private static void ReportOverallProgress(
        IProgress<ArchiveProgress> progress, int current, int total, string? currentFile,
        ArchiveOutcomeCounter? outcomes = null)
    {
        var report = new ArchiveProgress
        {
            PercentComplete = total > 0 ? (double)current / total * 100 : 100,
            FilePercentComplete = null,
            CurrentFile = currentFile ?? string.Empty,
            ProcessedFiles = current,
            TotalFiles = total,
        };
        outcomes?.ApplyTo(report);
        progress.Report(report);
    }
}
