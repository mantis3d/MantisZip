// ============================================================================
// 无人值守错误窗兜底关闭测试
//
// 目的：锁定「失败 → 压钉 → 无限等用户点关闭」这条挂死链在无人值守下的兜底行为。
// CLI 的四种挂死情形（损坏包 / 截断包 / 加密包无密码 / 同名冲突）最终都停在同一个地方：
// 进度窗进入错误态（HasErrors）并压钉，而脚本场景没有任何人会点「关闭」。
//
// 设计上的三个刻意选择：
//   ① 兜底只在无人值守时生效（CliHostPolicy.IsUnattended），GUI 的错误压钉语义不变；
//   ② 只对错误态生效，成功/正常态仍走 AutoCloseDelaySeconds 倒计时；
//   ③ 判定在「进入等待」这一刻现算，**不依赖调用方调过 SetupUnattendedErrorTimeout**
//      ——2026-12-12 真机验证的事故就是三处建窗点只接了一处：损坏包/截断包/加密包/同名冲突
//      全部永久挂死，而构建与这里的单测全部是绿的。所以必须有「什么都不设也兜底」的用例。
//
// 全部用 [AvaloniaFact]：ProgressWindow 的构造与 SetComplete 都会 FindResource 图标，
// 离开无头宿主的 App 资源就抛 InvalidCastException（实测），与业务逻辑无关。
// ============================================================================
using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using MantisZip.Core.Models;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// <see cref="ProgressWindow"/> 在无人值守下的错误压钉兜底（共 5 个用例）。
/// 静态状态在每个用例前后复位（<see cref="CliHostPolicy.ResetForTest"/>）。
/// </summary>
public class ProgressWindowUnattendedTimeoutTests : IDisposable
{
    public ProgressWindowUnattendedTimeoutTests() => CliHostPolicy.ResetForTest();

    /// <summary>
    /// 本类的窗口会走 <see cref="ProgressWindow.AutoCloseOrWaitAsync"/>，而它读
    /// <see cref="CliHostPolicy.IsUnattended"/>——不复位会把无人值守漏给同批次后面的用例。
    /// </summary>
    public void Dispose() => CliHostPolicy.ResetForTest();

    /// <summary>取私有字段的反射句柄（字段名是测试与被测文件之间的显式契约）。</summary>
    private static FieldInfo TimeoutField => typeof(ProgressWindow).GetField(
        "_unattendedErrorTimeoutMs", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException(
            "ProgressWindow._unattendedErrorTimeoutMs 不存在；兜底超时实现可能已重命名，请同步本测试。");

    /// <summary>显式覆写的默认值必须是 0，表示「没有覆写」→ 走 CliHostPolicy 现算。</summary>
    [AvaloniaFact]
    public void DefaultOverride_IsZero_DeferringToPolicy()
    {
        var window = new ProgressWindow("test");
        Assert.Equal(0, TimeoutField.GetValue(window));
        window.Close();
    }

    /// <summary>设置的方法把秒换算成毫秒；负数按 0 处理（等价于「回到现算」）。</summary>
    [AvaloniaFact]
    public void SetupUnattendedErrorTimeout_ConvertsSecondsToMs_AndClampsNegatives()
    {
        var window = new ProgressWindow("test");

        window.SetupUnattendedErrorTimeout(10);
        Assert.Equal(10_000, TimeoutField.GetValue(window));

        window.SetupUnattendedErrorTimeout(-5);
        Assert.Equal(0, TimeoutField.GetValue(window));

        window.Close();
    }

    /// <summary>契约常量：无人值守错误窗等 10 秒（用户当面确认过的值，写死在这里当绊线）。</summary>
    [Fact]
    public void UnattendedErrorCloseSeconds_IsTen()
    {
        Assert.Equal(10, CliHostPolicy.UnattendedErrorCloseSeconds);
    }

    /// <summary>取「本次进入等待时生效的兜底毫秒数」私有属性（现算逻辑的唯一出口）。</summary>
    private static int EffectiveTimeout(ProgressWindow window) => (int)(typeof(ProgressWindow)
        .GetProperty("EffectiveUnattendedErrorTimeoutMs", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException(
            "ProgressWindow.EffectiveUnattendedErrorTimeoutMs 不存在；兜底超时实现可能已改名，请同步本测试。"))
        .GetValue(window)!;

    /// <summary>
    /// **核心回归（2026-12-12 真机事故）**：无人值守下，即使没有任何调用点调过
    /// <see cref="ProgressWindow.SetupUnattendedErrorTimeout"/>，兜底也必须成立。
    /// </summary>
    /// <remarks>
    /// 这就是那次挂死的准确形状：计划要求三处建窗点各自置位，实现只接了一处，
    /// 于是「损坏包 / 截断包 / 加密包无密码 / 同名冲突」四条路径全部永久挂在
    /// <c>progress-wait-manual begin</c> 上——构建通过、原有四个用例全绿，只有真机跑才看得见。
    /// 所以本用例刻意<b>什么都不设</b>，只置位无人值守标记，然后断言兜底真值非 0。
    /// </remarks>
    [AvaloniaFact]
    public void UnattendedHost_GetsFallbackTimeout_WithoutAnyExplicitWiring()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended" });
        Assert.True(CliHostPolicy.IsUnattended);

        var window = new ProgressWindow("test");

        Assert.Equal(
            CliHostPolicy.UnattendedErrorCloseSeconds * 1000,
            EffectiveTimeout(window));

        window.Close();
    }

    /// <summary>
    /// 反向守卫：交互式宿主（有父控制台的 GUI 启动）拿不到兜底 → 错误压钉维持无限等。
    /// 若这里也非 0，用户的错误信息会在 10 秒后被窗口自己吞掉。
    /// </summary>
    [AvaloniaFact]
    public void InteractiveHost_GetsNoFallbackTimeout()
    {
        Assert.False(CliHostPolicy.IsUnattended, "复位后应为交互态");

        var window = new ProgressWindow("test");

        Assert.Equal(0, EffectiveTimeout(window));

        window.Close();
    }

    /// <summary>显式覆写压过宿主判定（测试与将来的特例用）。</summary>
    [AvaloniaFact]
    public void ExplicitOverride_WinsOverHostPolicy()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended" });
        var window = new ProgressWindow("test");

        window.SetupUnattendedErrorTimeout(3);

        Assert.Equal(3000, EffectiveTimeout(window));
        window.Close();
    }

    /// <summary>
    /// 核心回归：错误态 + 无人值守超时 → 压钉等待必须自行结束并收尾。
    /// 这不是「窗口关掉了」而是「呈现流程返回了」——前者是 UI 现象，
    /// 后者才是 CLI 进程能退出、脚本能拿到退出码的前提。
    /// </summary>
    [AvaloniaFact]
    public async Task PinnedErrorState_ClosesAfterTimeout()
    {
        var window = new ProgressWindow("test");
        window.Show();
        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);

        // 构造「失败 + 压钉」：这正是四种挂死情形最终停下的状态。
        // 走的就是 CliProgressPresenter 失败分支的两步（SetErrorSummary → CompleteWithErrors）：
        // SetErrorSummary 置红段 → HasErrors=true → 红段驱动自动压钉（D10）。
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            window.SetErrorSummary("boom");
            window.CompleteWithErrors();
        });
        Assert.True(vm.HasErrors, "红段必须有错误摘要，否则兜底超时不会生效");
        Assert.True(vm.KeepOpenOnComplete, "错误态应自动压钉（D10）");

        // 兜底改成 0.3 秒（不依赖真实的 10 秒）
        TimeoutField.SetValue(window, 300);

        var closed = new TaskCompletionSource();
        var wait = window.AutoCloseOrWaitAsync(() => closed.TrySetResult());

        var finished = await Task.WhenAny(closed.Task, Task.Delay(4000));
        Assert.Same(closed.Task, finished);
        Assert.True(closed.Task.IsCompleted, "无人值守错误态应在超时后自行收尾，而不是永久等用户点关闭");

        window.Close();
        await wait;
    }

    /// <summary>
    /// **核心回归之二（2026-12-12 第二次真机验证）**：多包批处理里单个包失败时，
    /// 窗口只有 ✗ 行、**没有**红段摘要（<c>UpdateBatchItemStatus(Failed)</c> 只置行状态 + 压钉，
    /// 不重建 <c>ErrorSummaryText</c>）⇒ <c>HasErrors</c> 仍为 false。
    /// 若兜底只判 <c>HasErrors</c>，这条最常见的批量失败路径就漏在门外、永久挂死。
    /// </summary>
    [AvaloniaFact]
    public async Task PinnedBatchFailureOnly_StillClosesAfterTimeout()
    {
        CliHostPolicy.ParseHostSwitches(new[] { "--unattended" });
        // InitBatchMode 会 FindResource("IconCheckmark") —— 无头宿主没有 App 资源字典（规则 25），
        // 强转会抛 InvalidCastException，与本节逻辑无关，故临时并入图标字典。
        using var icons = new AppIconResources();

        var window = new ProgressWindow("test");
        window.Show();
        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);
        window.InitBatchMode(new[] { "a.zip", "b.zip" });

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            window.UpdateBatchItemStatus(0, BatchItemStatus.Completed);
            window.UpdateBatchItemStatus(1, BatchItemStatus.Failed, "boom");
            window.FinalizeBatch();
            window.SetComplete("done");
        });

        Assert.True(vm.HasFailures, "行状态应为失败");
        Assert.False(vm.HasErrors, "单行失败不该产生红段摘要——这正是本用例要覆盖的形状");
        Assert.True(vm.KeepOpenOnComplete, "失败行应自动压钉");

        // 兜底走真实策略值（10s）太长，改 0.3 秒只验证「会不会收尾」
        TimeoutField.SetValue(window, 300);

        var closed = new TaskCompletionSource();
        var wait = window.AutoCloseOrWaitAsync(() => closed.TrySetResult());

        var finished = await Task.WhenAny(closed.Task, Task.Delay(4000));
        Assert.Same(closed.Task, finished);
        Assert.True(closed.Task.IsCompleted, "无人值守下批量失败也必须自行收尾，不能永久等一个不会来的点击");

        window.Close();
        await wait;
    }

    /// <summary>
    /// 反向守卫：正常完成态（无错误）的压钉不享受这个兜底。若有人把超时改成
    /// 「对所有压钉生效」，一个成功完成的批处理会被 10 秒后强关——用户的读结果时间被偷走。
    /// </summary>
    [AvaloniaFact]
    public async Task PinnedSuccessState_IsNotAffectedByTimeout()
    {
        var window = new ProgressWindow("test");
        window.Show();
        var vm = Assert.IsType<ProgressViewModel>(window.DataContext);

        // 正常完成 + 压钉（用户主动 📌）：无错误摘要。
        // 不调 SetComplete()：它会 FindResource("IconCheckmark")，无头宿主没有 App 资源字典
        // （见规则 25 的样式前提），抛的 InvalidCastException 与本节逻辑无关。
        vm.KeepOpenOnComplete = true;
        Assert.False(vm.HasErrors, "正常完成不该有错误摘要");

        TimeoutField.SetValue(window, 300);

        var closed = new TaskCompletionSource();
        _ = window.AutoCloseOrWaitAsync(() => closed.TrySetResult());

        await Task.Delay(900);
        Assert.False(closed.Task.IsCompleted, "正常态压钉不该被无人值守超时强关");

        window.Close();
    }
}
