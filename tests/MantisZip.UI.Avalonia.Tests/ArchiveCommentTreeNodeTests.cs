using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 目录树「注释」并列节点交互契约（issue #85）：
/// 首屏展示注释、点文件离开注释后再次点「注释」必触发、离开注释不残留、
/// 点注释不改 CurrentFolder / 返回栈 / 文件列表、ZIP 编辑注释增删节点、切语言刷新节点名与标题。
/// </summary>
public sealed class ArchiveCommentTreeNodeTests
{
    private const string CommentText = "测试压缩包注释 hello comment";

    [AvaloniaFact]
    public async Task OpenZipWithComment_FirstScreenShowsComment_AndTreeHasSiblingNodeAtTop()
    {
        using var sandbox = new AppSettingsTestSandbox();
        string zipPath = CreateZipWithComment(CommentText);
        try
        {
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);

            Assert.True(vm.IsArchiveLoaded);
            Assert.True(vm.HasArchiveComment);
            Assert.IsType<CommentFolderNode>(vm.FolderTreeItems[0]);
            Assert.IsNotType<CommentFolderNode>(vm.FolderTreeItems[1]);
            Assert.Same(vm.FolderTreeItems[0], vm.SelectedFolder);
            Assert.True(string.IsNullOrEmpty(vm.CurrentFolder), $"CurrentFolder='{vm.CurrentFolder}'");
            Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);
            Assert.Contains(CommentText, vm.Preview.TextContent);
        }
        finally { TryDelete(zipPath); }
    }

    [AvaloniaFact]
    public async Task OpenZipWithoutComment_HasNoCommentNode_AndFirstScreenDoesNotShowComment()
    {
        using var sandbox = new AppSettingsTestSandbox();
        string zipPath = Path.Combine(Path.GetTempPath(), $"mz_nocomment_{Guid.NewGuid():N}.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            zip.CreateEntry("sub/a.txt");
        }

        try
        {
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);

            Assert.False(vm.HasArchiveComment);
            Assert.DoesNotContain(vm.FolderTreeItems, item => item is CommentFolderNode);
            Assert.Equal(PreviewType.None, vm.Preview.PreviewType);
        }
        finally { TryDelete(zipPath); }
    }

    [AvaloniaFact]
    public async Task ClickCommentAfterSelectingFile_ShowsAgainEveryTime_AndKeepsFolderAndFileList()
    {
        using var sandbox = new AppSettingsTestSandbox();
        string zipPath = CreateZipWithComment(CommentText);
        try
        {
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);

            for (int round = 1; round <= 3; round++)
            {
                var commentNode = Assert.IsType<CommentFolderNode>(vm.FolderTreeItems[0]);
                string? folderBefore = vm.CurrentFolder;
                bool canGoBackBefore = vm.CanGoBack;

                vm.SelectedFolder = commentNode;

                Assert.Equal(folderBefore, vm.CurrentFolder);
                Assert.Equal(canGoBackBefore, vm.CanGoBack);
                Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);
                Assert.Contains(CommentText, vm.Preview.TextContent);

                // 点文件列表条目 → 退出注释预览，高亮回落根目录（保证下次点「注释」必触发）。
                // 真机顺序：PointerPressed 先调 LeaveArchiveCommentViewForFileSelection（即使点的是已选中条目），DataGrid 再更新 SelectedEntry。
                var file = vm.CurrentEntries.FirstOrDefault(e => !e.IsDirectory) ?? vm.CurrentEntries.First();
                vm.LeaveArchiveCommentViewForFileSelection();
                vm.SelectedEntry = file;
                Assert.False(ReferenceEquals(vm.SelectedFolder, commentNode));
                Assert.IsNotType<CommentFolderNode>(vm.SelectedFolder);
            }
        }
        finally { TryDelete(zipPath); }
    }

    [AvaloniaFact]
    public async Task LeaveCommentViaRootGoRootAndBreadcrumb_NeverLeavesStaleCommentPreview()
    {
        using var sandbox = new AppSettingsTestSandbox();
        string zipPath = CreateZipWithComment(CommentText, withSubfolder: true);
        try
        {
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);
            Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);

            // 1) 首屏在注释态，CurrentFolder 已是 ""；点根节点 → 退出注释且预览清空（不因 CurrentFolder 早退残留）
            vm.SelectedFolder = vm.FolderTreeRoot;
            Assert.Equal(string.Empty, vm.CurrentFolder);
            Assert.NotEqual(PreviewType.Text, vm.Preview.PreviewType);

            // 2) 子目录 → 注释 → 面包屑点同路径（即使 CurrentFolder 不变也要退出）
            vm.NavigateToFolderPath("docs");
            Assert.Equal("docs", vm.CurrentFolder);
            vm.SelectedFolder = vm.FolderTreeItems[0];
            Assert.Equal("docs", vm.CurrentFolder);
            Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);

            vm.NavigateToFolderPath("docs");
            Assert.Equal("docs", vm.CurrentFolder);
            Assert.NotEqual(PreviewType.Text, vm.Preview.PreviewType);

            // 3) GoRoot 命令
            vm.SelectedFolder = vm.FolderTreeItems[0];
            Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);
            vm.GoRootCommand.Execute(null);
            Assert.Equal(string.Empty, vm.CurrentFolder);
            Assert.NotEqual(PreviewType.Text, vm.Preview.PreviewType);

            // 4) GoBack 命令：先导航产生返回栈，再进注释按后退
            vm.NavigateToFolderPath("docs");
            vm.NavigateToFolderPath("");
            Assert.True(vm.CanGoBack);
            vm.SelectedFolder = vm.FolderTreeItems[0];
            Assert.Equal(PreviewType.Text, vm.Preview.PreviewType);
            vm.GoBackCommand.Execute(null);
            Assert.Equal("docs", vm.CurrentFolder);
            Assert.NotEqual(PreviewType.Text, vm.Preview.PreviewType);
        }
        finally { TryDelete(zipPath); }
    }

    [AvaloniaFact]
    public async Task EditComment_AddUpdateClear_SyncsTreeNodeAndPreviewImmediately()
    {
        using var sandbox = new AppSettingsTestSandbox();
        string zipPath = CreateZipWithComment(null);
        try
        {
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);
            Assert.DoesNotContain(vm.FolderTreeItems, item => item is CommentFolderNode);

            // 写入注释 → 节点出现在顶部，并立即显示
            vm.ShowCommentDialog = _ => Task.FromResult<string?>("新写的注释 new note");
            await vm.EditCommentCommand.ExecuteAsync(null);
            Assert.True(vm.HasArchiveComment, $"StatusMessage={vm.StatusMessage}");
            Assert.IsType<CommentFolderNode>(vm.FolderTreeItems[0]);
            Assert.Contains("新写的注释", vm.Preview.TextContent);

            // 更新注释 → 当前正在看注释，文本同步更新
            vm.ShowCommentDialog = _ => Task.FromResult<string?>("更新后的注释 updated");
            await vm.EditCommentCommand.ExecuteAsync(null);
            Assert.Contains("更新后的注释", vm.Preview.TextContent);

            // 清空注释 → 节点消失、退出注释预览
            vm.SelectedFolder = vm.FolderTreeItems[0];
            vm.ShowCommentDialog = _ => Task.FromResult<string?>(string.Empty);
            await vm.EditCommentCommand.ExecuteAsync(null);
            Assert.False(vm.HasArchiveComment);
            Assert.DoesNotContain(vm.FolderTreeItems, item => item is CommentFolderNode);
            Assert.NotEqual(PreviewType.Text, vm.Preview.PreviewType);
        }
        finally { TryDelete(zipPath); }
    }

    [AvaloniaFact]
    public async Task ChangeLanguage_RefreshesCommentNodeNameAndTitle()
    {
        using var sandbox = new AppSettingsTestSandbox();
        var originalLang = LocalizationManager.CurrentLanguage;
        string zipPath = CreateZipWithComment(CommentText);
        try
        {
            LocalizationManager.CurrentLanguage = AppLanguage.Chinese;
            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(zipPath);
            Assert.Equal("注释", vm.FolderTreeItems[0].Name);
            Assert.Equal("压缩包注释", vm.Preview.PreviewHeaderText);

            LocalizationManager.CurrentLanguage = AppLanguage.English;
            Assert.Equal("Comment", vm.FolderTreeItems[0].Name);
            Assert.Equal("Archive Comment", vm.Preview.PreviewHeaderText);
        }
        finally
        {
            LocalizationManager.CurrentLanguage = originalLang;
            TryDelete(zipPath);
        }
    }

    [AvaloniaFact]
    public async Task SevenZipSfxWithConfig_ShowsSfxConfigTitleBothOnFirstScreenAndNodeClick()
    {
        using var sandbox = new AppSettingsTestSandbox();
        var originalLang = LocalizationManager.CurrentLanguage;
        string exePath = Path.Combine(Path.GetTempPath(), $"mz_7z_sfx_{Guid.NewGuid():N}.exe");
        string payload7z = Path.Combine(Path.GetTempPath(), $"mz_7z_src_{Guid.NewGuid():N}.7z");
        string srcTxt = payload7z + ".txt";
        try
        {
            LocalizationManager.CurrentLanguage = AppLanguage.Chinese;
            if (!File.Exists(MantisZip.Core.Engines.SevenZipEngine.SevenZipDllPath))
                return; // 环境无 7z.dll 时跳过（与 SevenZipEngineTests 同一守卫）
            await File.WriteAllTextAsync(srcTxt, "hello 7z sfx");
            await new MantisZip.Core.Engines.SevenZipEngine().CompressAsync([srcTxt], payload7z,
                new MantisZip.Core.Abstractions.ArchiveOptions { PreserveDirectoryRoot = false },
                cancellationToken: TestContext.Current.CancellationToken);
            byte[] payload = await File.ReadAllBytesAsync(payload7z);

            // 最小合法 PE 桩：镜像末尾 = 0x400 + 4096，覆盖层紧跟其后（与 SfxProbe.TryGetImageEnd 契约一致）
            byte[] stub = new byte[0x400 + 4096];
            stub[0] = 0x4D; stub[1] = 0x5A;
            BitConverter.GetBytes(0x80).CopyTo(stub, 0x3C);
            stub[0x80] = 0x50; stub[0x81] = 0x45;
            BitConverter.GetBytes(1).CopyTo(stub, 0x86);          // NumberOfSections = 1 (coff=0x84, +2 = 0x86)
            BitConverter.GetBytes(0xE0).CopyTo(stub, 0x94);       // SizeOfOptionalHeader (coff + 16 = 0x94)
            int section = 0x84 + 20 + 0xE0;                       // 0x178
            BitConverter.GetBytes(4096).CopyTo(stub, section + 16);
            BitConverter.GetBytes(0x400).CopyTo(stub, section + 20);

            byte[] cfg = Encoding.UTF8.GetBytes(";!@Install@!UTF-8!\nTitle=\"Demo 7z SFX\"\nRunProgram=\"install.exe\"\n!@InstallEnd@!");
            using (var fs = new FileStream(exePath, FileMode.Create, FileAccess.Write))
            {
                fs.Write(stub);
                fs.Write(cfg);
                fs.Write(payload);
            }

            var vm = new MainWindowViewModel();
            await vm.LoadArchiveAsync(exePath);

            Assert.True(vm.IsArchiveLoaded);
            Assert.True(vm.HasArchiveComment);
            Assert.IsType<CommentFolderNode>(vm.FolderTreeItems[0]);
            Assert.Equal("SFX 配置", vm.Preview.PreviewHeaderText);
            Assert.Contains("RunProgram=\"install.exe\"", vm.Preview.TextContent);

            // 再点一次注释（先选文件回落再点注释节点）
            var entry = vm.CurrentEntries.FirstOrDefault();
            if (entry != null) vm.SelectedEntry = entry;
            vm.SelectedFolder = vm.FolderTreeItems[0];
            Assert.Equal("SFX 配置", vm.Preview.PreviewHeaderText);

            LocalizationManager.CurrentLanguage = AppLanguage.English;
            Assert.Equal("SFX Configuration", vm.Preview.PreviewHeaderText);
        }
        finally
        {
            LocalizationManager.CurrentLanguage = originalLang;
            TryDelete(exePath);
            TryDelete(payload7z);
            TryDelete(srcTxt);
        }
    }

    private static string CreateZipWithComment(string? comment, bool withSubfolder = false)
    {
        string zipPath = Path.Combine(Path.GetTempPath(), $"mz_cnode_{Guid.NewGuid():N}.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(zip.CreateEntry("root.txt").Open()))
                w.Write("root content");
            if (withSubfolder)
            {
                using var w2 = new StreamWriter(zip.CreateEntry("docs/readme.txt").Open());
                w2.Write("docs content");
            }
        }
        if (!string.IsNullOrEmpty(comment))
            ZipCommentHelper.WriteComment(zipPath, comment);
        return zipPath;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
