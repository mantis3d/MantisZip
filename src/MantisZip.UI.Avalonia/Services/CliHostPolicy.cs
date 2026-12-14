using System.Linq;
using System.Runtime.InteropServices;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// CLI 宿主策略：判定当前进程是否处于「无人值守执行」中，并据此决定冲突策略、密码入口、
/// 提权弹窗与错误窗的兜底超时。
/// </summary>
/// <remarks>
/// <para>
/// <b>为什么需要这个标记：</b>CLI 路径里有一批「必须有人在窗口前」的交互：同名冲突弹
/// <c>ConflictDialog</c>、缺密码弹 <c>PasswordDialog</c>、目标不可写弹 <c>ElevationDialog</c>、
/// 失败后进度窗压钉等用户手动关闭。这些窗口在**脚本/CI/Explorer 右键**场景里没人会点，
/// 进程就永久挂着（实测 <c>--extract-here</c> 遇损坏包 / 加密包 / 冲突 / 只读目录都会 &gt;12s 挂死）。
/// 判定出「无人值守」后，每条交互都退化成确定性行为：冲突自动改名、缺密码立即失败、
/// 不提权、错误窗 10s 自动关闭。
/// </para>
/// <para>
/// <b>为什么不加设置项：</b>设置是用户的，而「有没有人在看」是**本次调用的环境属性**。
/// 让用户在设置页里手动切换，只会出现「记得开/忘了开」的错配。判定只看两档：
/// 命令行显式开关 → 父控制台探测。
/// </para>
/// <para>
/// <b>为什么不动注册表命令行：</b>判定靠父控制台自动成立——Explorer 右键启动无控制台 → 交互；
/// pwsh / cmd / CI 启动有父控制台 → 无人值守。老用户装完新版本即得到正确行为，不需要重注册、
/// 不需要 <c>MenuSchema</c> 版本标记与启动自愈。
/// </para>
/// </remarks>
internal static class CliHostPolicy
{
    /// <summary>当前是否处于「无人值守 CLI 执行」中。全部无人值守语义只看这一个标记。</summary>
    public static bool IsUnattended { get; private set; }

    /// <summary>命令行显式要求交互（<c>--interactive</c>），压过自动判定与 <c>--unattended</c>。</summary>
    private static bool _interactiveForced;

    /// <summary>无人值守下错误进度窗的兜底自动关闭秒数（用户已定 10s）。</summary>
    public const int UnattendedErrorCloseSeconds = 10;

    /// <summary><c>--unattended</c> / <c>--interactive</c> 两个宿主开关的字面量（对外契约，见 docs/CLI.md）。</summary>
    private const string UnattendedSwitch = "--unattended";
    private const string InteractiveSwitch = "--interactive";

    /// <summary>
    /// 摘掉 <c>--unattended</c> / <c>--interactive</c> 并记下强制方向；返回可直接交给 Avalonia 的数组。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>必须摘：</b>路由是 <c>switch (args[0])</c>，开关若留在原位，<c>args[0]</c> 就成了开关名，
    /// 落到 <c>default</c> 分支去开 GUI —— 本该无窗口的脚本路径弹出一个主窗口。
    /// </para>
    /// <para>
    /// <b>为什么要调两次：</b><see cref="Program"/> 用的是传进来的 <c>args</c> 形参，而
    /// <c>App.OnFrameworkInitializationCompleted</c> 自己走 <c>Environment.GetCommandLineArgs()</c>
    /// 重新读命令行，两者是两个数组。所以两处都要摘，漏一处 = 那边仍看到开关。
    /// 本方法是**幂等**的：第二次调用不会把已判定的 <see cref="IsUnattended"/> 清回 false。
    /// </para>
    /// </remarks>
    public static string[] ParseHostSwitches(string[] args)
    {
        if (args.Any(a => IsSwitch(a, InteractiveSwitch)))
            _interactiveForced = true;

        // --interactive 压过 --unattended：宁可让用户看见弹窗，也不要把人本来能处理的状况静默处理掉
        if (!_interactiveForced && args.Any(a => IsSwitch(a, UnattendedSwitch)))
            IsUnattended = true;

        return args
            .Where(a => !IsSwitch(a, UnattendedSwitch) && !IsSwitch(a, InteractiveSwitch))
            .ToArray();
    }

    /// <summary>进入无人值守执行前判定一次（显式开关 → 父控制台探测）。</summary>
    public static void EnterUnattendedIfApplicable()
    {
        if (IsUnattended || _interactiveForced) return;
        IsUnattended = HasParentConsole();
        App.DebugLog($"CliHostPolicy: unattended={IsUnattended} (console probe)");
    }

    /// <summary>
    /// 探父控制台：本进程是否被一个有控制台的宿主拉起（pwsh / cmd / CI runner）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>必须先 <c>AttachConsole</c> 再数进程</b>（2026-11-28 真机实测，临时 WinExe 探针）：
    /// <c>WinExe</c> 子系统启动时**不分配也不附着**控制台，此时
    /// <c>GetConsoleWindow()</c> 恒为 0、<c>GetConsoleProcessList()</c> 也恒返回 0——
    /// 「先看窗口再数进程」的写法会把所有宿主都判成交互（包括从 pwsh 调用），
    /// 等于判定恒假、功能全不生效。
    /// </para>
    /// <para>
    /// <c>AttachConsole(ATTACH_PARENT_PROCESS)</c> 才是有效探针：成功说明父进程有控制台
    /// （实测 pwsh 下拉起 count=3：自身 + pwsh 等）；Explorer 右键式拉起直接失败
    /// （<c>ERROR_INVALID_HANDLE</c> = 6）→ 判交互。挂上后立刻 <c>FreeConsole()</c> 脱开，
    /// 不留副作用（与 <c>--help</c> 那条路径同一套用法，两条路径不会同时跑）。
    /// </para>
    /// </remarks>
    private static bool HasParentConsole()
    {
        // 单测注入缝：生产恒 null
        if (HasParentConsoleForTesting is { } forced) return forced();

        // 未来若把 OutputType 改成 Console（独立 CLI exe），本进程自带控制台，无需 attach
        if (GetConsoleWindow() != IntPtr.Zero) return true;

        if (!AttachConsole(AttachParentProcess))
        {
            // ERROR_ACCESS_DENIED = 已挂着控制台（Console 子系统），同样算有父控制台
            return Marshal.GetLastWin32Error() == 5;
        }

        try
        {
            var list = new uint[8];
            var count = GetConsoleProcessList(list, (uint)list.Length); // 含自身
            return count > 1;
        }
        finally
        {
            FreeConsole();
        }
    }

    private const uint AttachParentProcess = 0xFFFFFFFF;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetConsoleProcessList(uint[] processList, uint processCount);

    /// <summary>测试注入缝：非 null 时直接用它替代真机探测（xunit 宿主不是 WinExe，真探会误判）。</summary>
    internal static Func<bool>? HasParentConsoleForTesting;

    /// <summary>
    /// 把设置里的冲突策略映射成无人值守下可用的策略：<c>ask</c> → <c>rename</c>，其余原样。
    /// </summary>
    /// <remarks>
    /// <b>为什么不改 AppSettings：</b>设置是用户的，CLI 不该回写。映射只在本次执行期生效，
    /// 用户下次用 GUI 打开还是他设的 <c>ask</c>。
    /// <c>rename</c> 而不是 <c>overwrite</c>：静默覆盖会毁掉用户数据，自动改名是唯一可逆的选择。
    /// </remarks>
    /// <param name="configured">
    /// 设置里的冲突策略；<c>null</c> / 空白也按 <c>ask</c> 处理（<see cref="MantisZip.Core.Services.CompressRequest"/>
    /// 用 null 表示「弹窗询问」，与设置里的 <c>"ask"</c> 同义）。
    /// </param>
    public static string ResolveConflictAction(string? configured)
    {
        var action = string.IsNullOrWhiteSpace(configured) ? "ask" : configured;
        return IsUnattended && string.Equals(action, "ask", StringComparison.OrdinalIgnoreCase)
            ? "rename"
            : action;
    }

    /// <summary>
    /// 密码输入入口：无人值守时返回「永远拿不到密码」的委托，让 <c>PasswordRetryLoop</c> 立即收尾；
    /// 交互模式返回 null（= 沿用弹 <c>PasswordDialog</c> 的默认行为）。
    /// </summary>
    /// <remarks>
    /// <b>为什么用注入口而不是预检：</b>没有任何「这个包加密了且无可用密码」的廉价判据——
    /// <c>PasswordService.HasEncryptedEntries</c> 在异常/未知引擎时保守返回 true，拿它预检会把
    /// **损坏包误判成缺密码**（验收表要求损坏包 → exit 1）。注入一个「返回 null 的 prompt」
    /// 让引擎自己的报错决定语义：真加密包触发密码类异常 → prompt 返回 null → 取消；
    /// 损坏包报的根本不是密码类异常 → 原样上抛 → 失败。
    /// </remarks>
    public static Func<string, Task<string?>>? CreatePasswordPrompt()
        => IsUnattended ? _ => Task.FromResult<string?>(null) : null;

    /// <summary>重置状态（测试隔离用）。</summary>
    internal static void ResetForTest()
    {
        IsUnattended = false;
        _interactiveForced = false;
        HasParentConsoleForTesting = null;
    }

    private static bool IsSwitch(string arg, string expected)
        => string.Equals(arg, expected, StringComparison.OrdinalIgnoreCase);
}
