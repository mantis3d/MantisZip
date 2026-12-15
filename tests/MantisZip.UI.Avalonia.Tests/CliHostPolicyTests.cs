// ============================================================================
// CLI 宿主策略与退出码契约测试
//
// 目的：把「无人值守」这件事的两个契约面钉住——
//   ① 判定入口（命令行开关 / 父控制台探测）只影响 IsUnattended，且 --interactive 压过 --unattended；
//   ② 判定结果如何映射成可观测行为：冲突 ask→rename、密码入口返回 null、退出码四值映射。
//
// 为什么用注入缝而不是真机探测：测试宿主不是 WinExe，AttachConsole 结果不可控；
// CliHostPolicy.HasParentConsoleForTesting 就是为此存在的内部缝（生产恒 null）。
//
// 为什么这些断言值得写：安静失败是本计划要消灭的缺陷形态——判定恒假时用户的脚本
// 会永久挂在一个没人点的对话框上，构建与测试全绿、只有脚本作者看得见。
// ============================================================================
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// <see cref="CliHostPolicy"/> 的开关解析 / 判定优先级 / 行为映射（共 12 个用例）。
/// 静态状态在每个用例前后复位（<see cref="CliHostPolicy.ResetForTest"/>）。
/// </summary>
public class CliHostPolicyTests : IDisposable
{
    public CliHostPolicyTests() => CliHostPolicy.ResetForTest();

    public void Dispose() => CliHostPolicy.ResetForTest();

    /// <summary>
    /// 开关必须从参数数组里摘掉：路由是 <c>switch (args[0])</c>，留下开关会让本该
    /// 无窗口的脚本路径落到 default 分支去开 GUI。
    /// </summary>
    [Fact]
    public void ParseHostSwitches_RemovesUnattendedSwitch_AndKeepsOtherArgs()
    {
        var result = CliHostPolicy.ParseHostSwitches(new[] { "--unattended", "--extract-here", "a.zip" });

        Assert.Equal(new[] { "--extract-here", "a.zip" }, result);
        Assert.True(CliHostPolicy.IsUnattended);
    }

    /// <summary>--interactive 同样要摘，但它不置位无人值守。</summary>
    [Fact]
    public void ParseHostSwitches_RemovesInteractiveSwitch_WithoutSettingUnattended()
    {
        var result = CliHostPolicy.ParseHostSwitches(new[] { "--interactive", "--extract-here", "a.zip" });

        Assert.Equal(new[] { "--extract-here", "a.zip" }, result);
        Assert.False(CliHostPolicy.IsUnattended);
    }

    /// <summary>
    /// 不得摘掉「长得像宿主开关但不是」的参数——例如用户真要打开的文件名就叫 --unattended.txt。
    /// 只有完全相等的字面量才算开关。
    /// </summary>
    [Fact]
    public void ParseHostSwitches_DoesNotStripLookalikeArgs()
    {
        var args = new[] { "--unattended.txt", "--unattended=true", "-unattended", "a.zip" };

        var result = CliHostPolicy.ParseHostSwitches(args);

        Assert.Equal(args, result);
        Assert.False(CliHostPolicy.IsUnattended);
    }

    /// <summary>开关名大小写不敏感（Windows 命令行惯例）。</summary>
    [Fact]
    public void ParseHostSwitches_IsCaseInsensitive()
    {
        var result = CliHostPolicy.ParseHostSwitches(new[] { "--UNATTENDED", "--Interactive", "a.zip" });

        Assert.Equal(new[] { "a.zip" }, result);
        // 同一次调用里 --interactive 也出现了 → 它压过 --unattended
        Assert.False(CliHostPolicy.IsUnattended);
    }

    /// <summary>
    /// 两个开关同时给：宁可弹出窗口让人处理，也不要把人本来能处理的状况静默处理掉。
    /// 这条优先级是用户当面确认过的设计决策（计划 §0.5）。
    /// </summary>
    [Fact]
    public void Interactive_WinsOverUnattended()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended", "--interactive", "a.zip" });

        Assert.False(CliHostPolicy.IsUnattended);
    }

    /// <summary>
    /// 幂等：<see cref="CliHostPolicy.ParseHostSwitches"/> 被 Program.Main 与
    /// App.OnFrameworkInitializationCompleted 各调一次（两个不同的 args 数组），
    /// 第二次调用绝不能把第一次判定出的结果清回 false。
    /// </summary>
    [Fact]
    public void ParseHostSwitches_IsIdempotent_AcrossTheTwoCallSites()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended", "a.zip" });
        Assert.True(CliHostPolicy.IsUnattended);

        // App 侧重新读 Environment.GetCommandLineArgs()：此处模拟那个数组里没有开关（已摘过）
        CliHostPolicy.ParseHostSwitches(new[] { "a.zip" });

        Assert.True(CliHostPolicy.IsUnattended);
    }

    /// <summary>父控制台探测为真 → 进入无人值守（pwsh / cmd / CI runner 拉起的情形）。</summary>
    [Fact]
    public void EnterUnattendedIfApplicable_FollowsConsoleProbe()
    {
        CliHostPolicy.HasParentConsoleForTesting = () => true;

        CliHostPolicy.EnterUnattendedIfApplicable();

        Assert.True(CliHostPolicy.IsUnattended);
    }

    /// <summary>父控制台探测为假 → 保持交互（Explorer 双击/右键拉起的情形）。</summary>
    [Fact]
    public void EnterUnattendedIfApplicable_StaysInteractive_WithoutParentConsole()
    {
        CliHostPolicy.HasParentConsoleForTesting = () => false;

        CliHostPolicy.EnterUnattendedIfApplicable();

        Assert.False(CliHostPolicy.IsUnattended);
    }

    /// <summary>显式 --interactive 时连探测都不该跑：用户的明确要求压过一切自动判定。</summary>
    [Fact]
    public void EnterUnattendedIfApplicable_DoesNotProbe_WhenInteractiveForced()
    {
        var probed = false;
        CliHostPolicy.HasParentConsoleForTesting = () => { probed = true; return true; };
        CliHostPolicy.ParseHostSwitches(new[] { "--interactive", "a.zip" });

        CliHostPolicy.EnterUnattendedIfApplicable();

        Assert.False(CliHostPolicy.IsUnattended);
        Assert.False(probed, "显式 --interactive 时不应再去探测父控制台");
    }

    /// <summary>
    /// 冲突策略映射：无人值守下 ask → rename（唯一可逆的选择），其余原样。
    /// null/空白按 ask 处理——CompressRequest 用 null 表示「弹窗询问」。
    /// </summary>
    [Fact]
    public void ResolveConflictAction_Unattended_DowngradesAskToRename()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended", "a.zip" });

        Assert.Equal("rename", CliHostPolicy.ResolveConflictAction("ask"));
        Assert.Equal("rename", CliHostPolicy.ResolveConflictAction("ASK"));
        Assert.Equal("rename", CliHostPolicy.ResolveConflictAction(null));
        Assert.Equal("rename", CliHostPolicy.ResolveConflictAction("   "));
        Assert.Equal("rename", CliHostPolicy.ResolveConflictAction("rename"));
        // 用户显式选了 overwrite/skip：原样保留，不替用户改主意
        Assert.Equal("overwrite", CliHostPolicy.ResolveConflictAction("overwrite"));
        Assert.Equal("skip", CliHostPolicy.ResolveConflictAction("skip"));
    }

    /// <summary>交互模式下 ask 保持 ask（要弹窗问用户），不做任何降级。</summary>
    [Fact]
    public void ResolveConflictAction_Interactive_LeavesAskAlone()
    {
        Assert.Equal("ask", CliHostPolicy.ResolveConflictAction("ask"));
        Assert.Equal("ask", CliHostPolicy.ResolveConflictAction(null));
    }

    /// <summary>
    /// 密码入口：无人值守时给出「永远拿不到密码」的委托（让 PasswordRetryLoop 立即收尾），
    /// 交互时返回 null（= 沿用弹 PasswordDialog 的默认行为）。
    /// </summary>
    [Fact]
    public async Task CreatePasswordPrompt_Unattended_ReturnsNullPassword()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended", "a.zip" });

        var prompt = CliHostPolicy.CreatePasswordPrompt();
        Assert.NotNull(prompt);
        Assert.Null(await prompt("any.zip"));
    }

    /// <summary>交互模式返回 null 委托。</summary>
    [Fact]
    public void CreatePasswordPrompt_Interactive_ReturnsNull()
    {
        Assert.Null(CliHostPolicy.CreatePasswordPrompt());
    }

    /// <summary>
    /// 退出码映射：只有「跑完了」是 0；取消必须与失败分开（取消不该让 CI 报红）。
    /// </summary>
    [Fact]
    public void CliExitCode_FromOutcome_MapsEachState()
    {
        Assert.Equal(0, CliExitCode.FromOutcome(RunOutcomeState.Completed));
        Assert.Equal(3, CliExitCode.FromOutcome(RunOutcomeState.Cancelled));
        Assert.Equal(1, CliExitCode.FromOutcome(RunOutcomeState.Failed));
        Assert.Equal(1, CliExitCode.FromOutcome(RunOutcomeState.NotStarted));
    }

    /// <summary>
    /// 四个码必须两两不同：脚本靠它们分支，撞码等于把「取消」当「失败」处理。
    /// </summary>
    [Fact]
    public void CliExitCode_ValuesAreDistinct()
    {
        var codes = new[] { CliExitCode.Success, CliExitCode.Failure, CliExitCode.PasswordRequired, CliExitCode.Cancelled };
        Assert.Equal(codes.Length, codes.Distinct().Count());
        Assert.Equal(0, CliExitCode.Success);
    }
}
