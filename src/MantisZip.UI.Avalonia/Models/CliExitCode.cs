namespace MantisZip.UI.Avalonia.Models;

/// <summary>
/// CLI 进程退出码（对外契约，见 <c>docs/CLI.md</c> 的「退出码」一节）。
/// </summary>
/// <remarks>
/// <para>
/// <b>为什么需要它：</b>本进程是 <c>WinExe</c>，脚本侧拿不到 stdout（输出重定向对 WinExe 无效），
/// 唯一可靠的机器可读信号就是 <see cref="System.Diagnostics.Process.ExitCode"/>。这套进程里原有
/// 40 处 <c>AppShutdown.Request</c> <b>零处</b>传非零码，于是「解压成功」与「解压失败」在脚本
/// 眼里完全一样（都是 0），CI 与批处理无法判定。
/// </para>
/// <para>
/// <b>为什么只有四个值：</b>脚本需要区分的只有「成了 / 没成 / 缺密码该怎么补 / 人把它关了」。
/// 更细的分类走 stderr 与 <c>debug.log</c>，不要往退出码里塞业务分类——那会让对外契约
/// 随内部重构漂移。
/// </para>
/// </remarks>
internal static class CliExitCode
{
    /// <summary>全部成功（含「没有需要做的事」的幂等路径，如已提权重启后的原进程）。</summary>
    public const int Success = 0;

    /// <summary>执行失败：含部分条目失败、压缩包损坏/截断、参数无效、目标不可写且无法提权等。</summary>
    public const int Failure = 1;

    /// <summary>
    /// 无人值守下遇到加密包但拿不到可用密码。
    /// 单列一档是为了让脚本能自动补密码（重试带密码 / 跳过该包），而不是当成普通失败重跑。
    /// </summary>
    public const int PasswordRequired = 2;

    /// <summary>用户主动取消（关进度窗、交互模式下拒绝提权）。</summary>
    public const int Cancelled = 3;

    /// <summary>
    /// 把执行结局（<see cref="RunOutcomeState"/>）映射成进程退出码。
    /// 只有 <see cref="RunOutcomeState.Completed"/> 是 0：其余三态对脚本而言都是「没拿到结果」，
    /// 但取消要能和失败区分开（取消不该让 CI 报红）。
    /// </summary>
    public static int FromOutcome(RunOutcomeState state) => state switch
    {
        RunOutcomeState.Completed => Success,
        RunOutcomeState.Cancelled => Cancelled,
        _ => Failure,
    };
}
