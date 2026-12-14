// ============================================================================
// CLI 解压「完成后打开目标文件夹」接线守卫（计划 cli-extract-open-folder）
//
// 背景：WPF 的 HandleExtractBatchCore 在完成分支有这么一行
//   if (settings.OpenFolderAfterExtract && allPaths.Count == 1 && ...) OpenInExplorerStatic(openPath)
// Avalonia 移植时把 CLI 侧整段跳过了（progressWindow.SetExtractPostActions(openFolder: false, ...)），
// 于是同样的设置项在 GUI 有效、在 CLI 无效 —— 典型「勾了不生效」。
//
// 为什么不写行为测试：真正跑一遍要把解压引擎、进度窗口、desktop lifetime 全跑起来，
// 而打开资源管理器本身不可在无头环境断言。故沿用 ExtractDefaultDestWiringTests /
// ExtractPreserveFullPathWiringTests 的源码文本守卫方法论，钉住五件事：
//   ① 单文件叶子把打开目录开关接上（openFolder: true）并播种设置初值
//   ② 收尾在关窗之前回读开关最终值（关窗后读不到）
//   ③ 打开发生在删包之前（删了包就猜不出公共根目录）
//   ④ 多包批处理仍不接线（对齐 WPF 的 allPaths.Count == 1）
//   ⑤ --extract 弹窗的能力位不再是死开关
// 局限（诚实声明）：它只证明调用形态在，不证明资源管理器真的弹出来了。
// ============================================================================
using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// CLI 解压打开目录的接线守卫。见文件头注释的 ①–⑤。
/// </summary>
public class CliExtractOpenFolderWiringTests
{
    private const string CliExtractRelPath = "src/MantisZip.UI.Avalonia/App.CliExtract.cs";

    /// <summary>从测试程序集输出目录向上找第一个含 src 的目录作为仓库根（同其他源码守卫）。</summary>
    private static string GetRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? throw new InvalidOperationException(
            "无法定位仓库根（祖先目录链中未找到 'src' 目录）。" +
            $"Base directory: {AppContext.BaseDirectory}");
    }

    private static string ReadCliExtract() =>
        File.ReadAllText(Path.Combine(GetRepoRoot(), CliExtractRelPath.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>空白归一：换行/缩进重排不应让同一逻辑文本产生不同字节形态。</summary>
    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ");

    [Fact]
    public void RepoRoot_IsLocatable()
    {
        Assert.True(Directory.Exists(Path.Combine(GetRepoRoot(), "src")));
    }

    /// <summary>
    /// ① 单文件叶子必须把打开目录开关接上：<c>openFolder: true</c> 且初值来自设置。
    /// 之前是 <c>openFolder: false, openFolderSeed: null</c> —— 开关根本不显示。
    /// </summary>
    [Fact]
    public void SingleFileLeaf_WiresOpenFolderToggle()
    {
        var text = Normalize(ReadCliExtract());

        Assert.Matches(
            @"SetExtractPostActions\( openFolder: true, deleteArchive: true, openFolderSeed: cliSettings\.OpenFolderAfterExtract\);",
            text);

        // 旧形态必须只剩批处理那一处：多出来的就是单文件叶子又被打回死开关
        var deadToggleForm = "openFolder: false, deleteArchive: true, openFolderSeed: null";
        var deadCount = Regex.Matches(text, Regex.Escape(deadToggleForm)).Count;
        Assert.Equal(1, deadCount);
    }

    /// <summary>
    /// ② 开关最终值必须在关窗之前取好：关窗后窗口 VM 已不可靠，
    /// 而用户可以在倒计时里改这两个开关（D19 的全部意义就在这里）。
    /// </summary>
    [Fact]
    public void SuccessTail_ReadsToggleBeforeClosingWindow()
    {
        var text = Normalize(ReadCliExtract());

        var readOpen = text.IndexOf("var openFolderAfterExtract = progressWindow.OpenFolderAfterExtractValue", StringComparison.Ordinal);
        Assert.True(readOpen >= 0, "收尾没有回读 OpenFolderAfterExtractValue —— 开关改了也不会生效");

        // 从回读点往后找关窗：失败分支里也有一处 AutoCloseOrWaitAsync，那不是这条路径的判据
        var closeIndex = text.IndexOf(
            "await progressWindow.AutoCloseOrWaitAsync(() => progressWindow.Close());",
            readOpen,
            StringComparison.Ordinal);

        Assert.True(closeIndex >= 0, "收尾找不到关窗调用（形态已变，请同步更新本守卫）");
        Assert.True(readOpen < closeIndex, "开关必须在关窗之前回读：关窗后再读拿到的是已经失效的窗口状态");
    }

    /// <summary>
    /// ③ 打开目录必须排在删包之前：删了源包，智能定位里的 ListEntriesAsync 必然失败，
    /// 只能退回 dest（用户会少进一层）。对齐 WPF「先 SetComplete 再打开再等关窗」的相对顺序。
    /// </summary>
    [Fact]
    public void SuccessTail_OpensFolderBeforeDeletingArchive()
    {
        var text = Normalize(ReadCliExtract());

        var openIndex = text.IndexOf("await OpenExtractedFolderAsync(targetDir, archivePath, resolvedPassword, stripRoot, addRoot);", StringComparison.Ordinal);
        var deleteIndex = text.IndexOf("TryDeleteArchiveAfterExtract(archivePath, deleteArchiveAfterExtract);", StringComparison.Ordinal);

        Assert.True(openIndex >= 0, "成功收尾没有调用 OpenExtractedFolderAsync —— 开关接上了却没有动作");
        Assert.True(deleteIndex >= 0, "成功收尾找不到按最终值删包（形态已变，请同步更新本守卫）");
        Assert.True(openIndex < deleteIndex, "打开目录必须早于删包，否则智能定位列不出已删的包");
    }

    /// <summary>
    /// ④ 多包批处理保持不接线：对齐 WPF 的 <c>allPaths.Count == 1</c>，
    /// 否则 N 个包连弹 N 个资源管理器窗口。
    /// </summary>
    [Fact]
    public void BatchPath_DoesNotWireOpenFolder()
    {
        var text = Normalize(ReadCliExtract());

        // 批处理那处仍是 openFolder: false，且注释说明为什么（防止后人「顺手统一」改坏）
        Assert.Matches(
            @"SetExtractPostActions\(openFolder: false, deleteArchive: true, openFolderSeed: null\);",
            text);
        Assert.Contains("allPaths.Count == 1", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⑤ <c>--extract</c> 弹窗的「解压后打开文件夹」复选框此前是死开关
    /// （<c>SupportsOpenFolder =&gt; false</c>）：勾了没反应还不报错。必须是真的能力位。
    /// </summary>
    [Fact]
    public void DialogPostActions_SupportsOpenFolder()
    {
        var text = Normalize(ReadCliExtract());

        Assert.Contains("public bool SupportsOpenFolder => true;", text, StringComparison.Ordinal);
        Assert.DoesNotContain("public bool SupportsOpenFolder => false;", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// 无人值守不弹资源管理器：CI / 任务计划程序里没有可见桌面，
    /// 拉起窗口只会留下无人处理的进程（CliHostPolicy 的「无弹窗、确定性行为」）。
    /// </summary>
    [Fact]
    public void Unattended_DoesNotOpenExplorer()
    {
        var text = Normalize(ReadCliExtract());

        Assert.Contains("!CliHostPolicy.IsUnattended", text, StringComparison.Ordinal);
        // 弹窗端口的能力位实现里也要挡一道（--extract 走的是 ExtractSession 那条路）
        Assert.Matches(
            @"public Task OpenFolderAsync\(string destinationPath, string archivePath, string\? password\) => CliHostPolicy\.IsUnattended \? Task\.CompletedTask : _open\.OpenFolderAsync",
            text);
    }
}
