namespace MantisZip.Core.Utils;

/// <summary>
/// 临时目录根的唯一解析入口。
///
/// 为什么要有它：便携模式（exe 旁 <c>Data/</c>）已经把 UI 层全部路径重定向过去了，但 Core 层
/// 另有十来处 <c>Path.Combine(Path.GetTempPath(), ...)</c> 硬编码 —— 便携模式下压缩/解压的临时镜像、
/// 删条目暂存、字体与元数据预览的落盘文件仍然写系统 TEMP，与「便携 = 不污染系统」相悖。
/// 集中到一处之后，UI 只需在启动时注射一次，Core 各调用点不必认识 <c>AppSettings</c>。
/// </summary>
/// <remarks>
/// <para>
/// 未注入时行为与改造前**逐字节一致**：<c>%TEMP%\MantisZip</c>。UI 恒注入
/// <c>AppSettings.GetTempDir()</c>（普通模式恰好也是这个值，便携模式是 <c>Data/Temp</c>），
/// 所以「不注入」只发生在 Core 测试与 ShellExt 这类没有 UI 的宿主里。
/// </para>
/// <para>
/// 用 <see cref="Func{TResult}"/> 而不是 <see cref="string"/>：便携判定依赖 exe 旁 <c>Portable.txt</c>，
/// 属于启动早期才确定的进程级状态；惰性求值可以避免「注入时机早于判定完成」的顺序依赖
/// （同一个教训见 <c>CoreLog.Initialize</c> 与规则 15）。
/// </para>
/// </remarks>
internal static class TempPaths
{
    /// <summary>
    /// UI 层注入的临时目录根。返回 null / 空串视为未注入（回落到默认值）。
    /// </summary>
    internal static Func<string?>? DirOverride { get; set; }

    /// <summary>
    /// 当前生效的临时目录根。生产环境默认 <c>%TEMP%\MantisZip</c>；便携模式经 UI 注入后为 exe 旁 <c>Data/Temp</c>。
    /// 仅返回路径，不创建目录（调用点各自负责 <see cref="Directory.CreateDirectory(string)"/>）。
    /// </summary>
    internal static string Dir
    {
        get
        {
            var injected = DirOverride?.Invoke();
            return string.IsNullOrWhiteSpace(injected) ? DefaultDir : injected;
        }
    }

    private static string DefaultDir => Path.Combine(Path.GetTempPath(), "MantisZip");

    /// <summary>临时根下的子目录（未创建）。例：<c>GetTempDir("Fonts")</c> → <c>%TEMP%\MantisZip\Fonts</c>。</summary>
    internal static string GetTempDir(string subDir) => Path.Combine(Dir, subDir);

    /// <summary>
    /// 临时目录所在盘的根（<c>D:\</c> 这种）。给「临时盘剩余空间预检」用 ——
    /// 必须与真实落点同源，否则便携模式下会出现「在 D: 写临时文件、却检查 C: 剩余空间」，
    /// 空间不足时不会回落串行，压缩中途写满盘。
    /// </summary>
    internal static string? DriveRoot => Path.GetPathRoot(Dir);

    /// <summary>
    /// 测试钩子：把临时根重定向到指定目录。返回的句柄恢复原值。
    /// UI 侧的实际注入点是 <c>App.axaml.cs</c> 的启动流程，不走这里。
    /// </summary>
    internal static IDisposable UseIsolatedDirForTests(string dir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dir);
        var target = dir;
        var previous = DirOverride;
        DirOverride = () => target;
        return new DirScope(previous);
    }

    private sealed class DirScope(Func<string?>? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DirOverride = previous;
        }
    }
}
