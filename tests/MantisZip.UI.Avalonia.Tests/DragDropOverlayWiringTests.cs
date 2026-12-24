using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层接线的源码级回归绊线（照仓库既有源码守卫做法）。
/// <para>
/// 锁三件事：① <c>ExtractFlow.RunSelectedItemsExtractionAsync</c> 必须有
/// <c>rootMode</c> 形参（投放区的根目录模式要有通道传到解压服务）；
/// ② <c>DragDropService</c> 的「打开解压窗口」分支必须调用既有
/// <c>ExtractSettingsWindow.ShowWithPresetSelectionAsync</c>（不新增执行路径）；
/// ③ 松手后的选择必须从覆盖层控制器透传到 <c>ExecuteAfterDropAsync</c>。
/// </para>
/// </summary>
public class DragDropOverlayWiringTests
{
    private static string GetRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? throw new InvalidOperationException(
            $"无法定位仓库根（祖先目录链中未找到 'src' 目录）。Base directory: {AppContext.BaseDirectory}");
    }

    private static string ReadSource(string relativePath) =>
        File.ReadAllText(Path.Combine(GetRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static string NormalizeWhitespace(string text) => Regex.Replace(text, @"\s+", " ");

    [Fact]
    public void ExtractFlow_RunSelectedItemsExtractionAsync_HasRootModeParameter()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/ExtractFlow.cs");
        var normalized = NormalizeWhitespace(source);

        const string declaration = "public static async Task<SelectedItemsExtractResult> RunSelectedItemsExtractionAsync(";
        var start = normalized.IndexOf(declaration, StringComparison.Ordinal);
        Assert.True(start >= 0, "未找到 ExtractFlow.RunSelectedItemsExtractionAsync 声明");
        // 形参表含嵌套泛型/括号，截取声明后的窗口检查 rootMode 形参即可
        var signatureWindow = normalized.Substring(start, Math.Min(1600, normalized.Length - start));
        Assert.Contains("RootDirectoryMode rootMode", signatureWindow);
    }

    [Fact]
    public void ExtractFlow_PassesRootResolutionToSelectedItemsExtractService()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/ExtractFlow.cs");
        var normalized = NormalizeWhitespace(source);

        Assert.Contains("ExtractRootPlan.Resolve(rootMode", normalized);
        Assert.Contains("stripRoot", normalized);
        Assert.Contains("addRoot", normalized);
    }

    [Fact]
    public void DragDropService_OpenDialogChoice_UsesExistingExtractSettingsWindowPath()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/DragDropService.cs");
        var normalized = NormalizeWhitespace(source);

        // 打开解压窗口格（IsAction）与「未识别落点」汇入同一个 if 分支，调用既有弹窗入口
        Assert.Contains("|| choice is { IsAction: true })", normalized);
        var ifIndex = normalized.IndexOf("|| choice is { IsAction: true })", StringComparison.Ordinal);
        var callIndex = normalized.IndexOf("ExtractSettingsWindow.ShowWithPresetSelectionAsync(", StringComparison.Ordinal);
        Assert.True(callIndex > ifIndex, "打开解压窗口分支必须在 if 条件之后调用 ShowWithPresetSelectionAsync");
        // 打开解压窗口不新增执行路径：整个文件只此一处弹窗入口
        Assert.Equal(1, Regex.Matches(normalized, @"ExtractSettingsWindow\.ShowWithPresetSelectionAsync\(").Count);
    }

    [Fact]
    public void DragDropService_OpenDialogChoice_UsesCursorTargetDirectoryAsInitialDestination()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/DragDropService.cs");
        var normalized = NormalizeWhitespace(source);

        // 悬停「打开解压窗口…」格时，覆层已识别到鼠标下的目标目录 → 弹窗初始目录用该目录，而非压缩包父目录
        Assert.Matches(
            @"if \(choice is \{ IsAction: true \} && !string\.IsNullOrEmpty\(targetDir\)\) initialPath = targetDir;",
            normalized);
    }

    [Fact]
    public void DragDropService_PassesRootModeToExtractFlow()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/DragDropService.cs");
        var normalized = NormalizeWhitespace(source);

        Assert.Contains("choice is { IsAction: false } ? choice.RootMode : _settings.ExtractRootMode", normalized);
        Assert.Matches(@"ExtractFlow\.RunSelectedItemsExtractionAsync\(.*?rootMode:\s*rootMode", normalized);
    }

    [Fact]
    public void MainWindowThumbnails_PassesHoveredChoiceToDragDropService()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs");
        var normalized = NormalizeWhitespace(source);

        Assert.Contains("controller.HoveredChoice", normalized);
        Assert.Matches(@"ExecuteAfterDropAsync\([^)]*hoveredChoice", normalized);
        Assert.Contains("controller.SetContent(", normalized);
    }

    [Fact]
    public void MainWindowThumbnails_PassesSelectedItemsToDragZoneCatalog()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs");
        var normalized = NormalizeWhitespace(source);

        // 「去根」格只对单目录选中出现：Build 必须拿到原始选中项（不能只看展开后的文件列表）。
        Assert.Matches(@"DragZoneCatalog\.Build\([^;]*?archivePath,\s*selectedItems\)", normalized);
    }

    [Fact]
    public void DragDropService_AndExtractFlow_PassStripRootOverrideThrough()
    {
        var service = NormalizeWhitespace(ReadSource("src/MantisZip.UI.Avalonia/Services/DragDropService.cs"));
        Assert.Contains("overrideStripRoot: choice is { IsAction: false } ? choice.StripRoot : null", service);

        var flow = NormalizeWhitespace(ReadSource("src/MantisZip.UI.Avalonia/Services/ExtractFlow.cs"));
        Assert.Contains("ExtractRootPlan.Resolve(rootMode, entries, archivePath, overrideStripRoot)", flow);
    }

    [Fact]
    public void OverlayController_InvalidTarget_RendersFrameOnlyModel()
    {
        var source = ReadSource("src/MantisZip.UI.Avalonia/Services/OverlayController.cs");
        var normalized = NormalizeWhitespace(source);

        // targetValid=false（自己窗口 / 无法识别路径）时整块面板不画：清掉悬停选择，
        // 只把「空模型」（外框 + 蒙层）交给渲染，然后 return，不再走投放格/说明文字。
        Assert.Matches(
            @"if \(!targetValid\) \{ lock \(_stateLock\) \{ _hoveredZoneIndex = -1; _hoveredChoice = null; \} OverlayRender\(_hwnd, color, rect\.Left, rect\.Top, w, h, CreateFrameOnlyModel\(overlayStyle, w, h\)\); return; \}",
            normalized);
    }
}
