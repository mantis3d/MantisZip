using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MantisZip.UI.Avalonia.Controls;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 解压设置窗内嵌选择器（v0.5.5「文件选择器去弹窗化」第三步）的回归用例。
///
/// 覆盖三件事：
/// ① 五个页签都在（输出设置 / 添加压缩包 / 解压设置 / 文件过滤 / 加速）；
/// ② 两个选择器按内嵌用法配置（目标目录=PickFolder、压缩包=PickItems，默认都不是复选框模式）；
/// ③ 勾「复选框模式」后压缩包选择器切到跨目录累积 + 复选框手势（2026-11-03 与主窗口文件列表统一）。
///
/// 另外锁住一个真实缺陷：新 key 只加进三份 JSON 还不够，VM 的 <c>LocalizedStrings</c>
/// 是白名单字典，漏登记会让复选框**只剩一个空框没有文字**（当时真机就是这么发现的）。
/// </summary>
public sealed class ExtractSettingsWindowEmbeddedPickerTests
{
    [AvaloniaFact]
    public void Window_HasFiveTabs_WithNonEmptyHeaders()
    {
        var window = new ExtractSettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            var tabs = window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault();
            Assert.NotNull(tabs);
            // 五个业务页：2026-11-23 从「输出设置」拆出「解压设置」（冲突策略 / 完成后行为 / 顶层目录）
            Assert.Equal(5, tabs!.ItemCount);

            var headers = tabs.Items.OfType<TabItem>()
                .Select(t => t.Header as string)
                .ToList();
            Assert.Equal(5, headers.Count); // 输出设置 / 添加压缩包 / 解压设置 / 文件过滤 / 加速
            Assert.All(headers.Where(h => h is not null), h => Assert.False(string.IsNullOrWhiteSpace(h))); // 隐藏页的 Header 绑定可能尚未求值
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Pickers_AreConfiguredForEmbeddedUse()
    {
        var window = new ExtractSettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            var destination = window.FindControl<CustomFilePickerControl>("DestinationPicker");
            var archive = window.FindControl<CustomFilePickerControl>("ArchivePicker");
            Assert.NotNull(destination);
            Assert.NotNull(archive);

            // 目标目录：PickFolder（非复选框模式：当前浏览目录即目标）
            Assert.Equal(PickerMode.PickFolder, destination!.Mode);
            Assert.False(destination.IsCheckboxMode);

            // 压缩包：PickItems，默认非复选框模式；勾「复选框模式」后切到跨目录累积
            Assert.Equal(PickerMode.PickItems, archive!.Mode);
            Assert.False(archive.IsCheckboxMode);

            var advanced = window.FindControl<CheckBox>("CheckboxModeCheck");
            Assert.NotNull(advanced);
            advanced!.IsChecked = true;
            Pump(window);
            Assert.True(archive.IsCheckboxMode);

            advanced.IsChecked = false;
            Pump(window);
            Assert.False(archive.IsCheckboxMode);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// 「复选框模式」复选框必须有文字：文案走 <c>LocalizedStrings[Picker_CheckboxMode]</c>，
    /// 而 VM 的字典是白名单构建的——漏登记时 Binding 静默失败，真机上只剩一个空框。
    /// </summary>
    [AvaloniaFact]
    public void CheckboxModeCheckBox_HasLocalizedLabel()
    {
        var window = new ExtractSettingsWindow();
        try
        {
            window.Show();
            Pump(window);

            var advanced = window.FindControl<CheckBox>("CheckboxModeCheck");
            Assert.NotNull(advanced);

            var label = advanced!.Content as string;
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.Equal(LocalizationManager.T("Picker_CheckboxMode"), label);

            // VM 的白名单字典必须收录该 key，否则上面那行会在真实运行环境里拿到空串
            var vm = Assert.IsType<ExtractSettingsViewModel>(window.DataContext);
            Assert.True(vm.LocalizedStrings.ContainsKey("Picker_CheckboxMode"));
        }
        finally
        {
            window.Close();
        }
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    /// <summary>
    /// 走生产构造入口 <c>initialDestination</c>（启动时即打开的内嵌选择器）：目标存在时，
    /// 面包屑、选择器当前目录与 <see cref="ExtractSettingsViewModel.DestinationPath"/> 三者必须一致
    /// （不能被选择器按设置里的默认路径顺序落回别处，出现「面包屑一个目录、确认载荷另一个目录」）。
    /// </summary>
    [AvaloniaFact]
    public void PresetInitialDestination_ExistingDirectory_SyncsBreadcrumbWithViewModel()
    {
        var root = Path.Combine(Path.GetTempPath(), "mz-preset-" + Guid.NewGuid().ToString("N"));
        var target = Path.Combine(root, "target");
        Directory.CreateDirectory(target);
        var window = BuildWindowWithInitialDestination(target);
        try
        {
            window.Show();
            Pump(window);

            var picker = window.FindControl<CustomFilePickerControl>("DestinationPicker");
            Assert.NotNull(picker);
            Assert.Equal(target, window.ViewModel.DestinationPath, ignoreCase: true);
            Assert.Equal(target, picker!.PathCrumbs.Path, ignoreCase: true);
            Assert.Equal(target, picker.CurrentPath, ignoreCase: true);
        }
        finally
        {
            window.Close();
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    /// <summary>
    /// 预设目标不存在时：必须回退到最近存在的父目录，并把回退后的目录**同时**写回 VM 与选择器面包屑，
    /// 而不是让选择器停在默认定位（如包所在目录）而 VM 仍是不可达预设。
    /// </summary>
    [AvaloniaFact]
    public void PresetInitialDestination_MissingDirectory_FallsBackToNearestExistingParent()
    {
        var root = Path.Combine(Path.GetTempPath(), "mz-preset-" + Guid.NewGuid().ToString("N"));
        var existingParent = Path.Combine(root, "existing");
        var missingNested = Path.Combine(existingParent, "not-created", "deep");
        Directory.CreateDirectory(existingParent);
        var window = BuildWindowWithInitialDestination(missingNested);
        try
        {
            window.Show();
            Pump(window);

            var picker = window.FindControl<CustomFilePickerControl>("DestinationPicker");
            Assert.NotNull(picker);
            Assert.Equal(existingParent, window.ViewModel.DestinationPath, ignoreCase: true);
            Assert.Equal(existingParent, picker!.PathCrumbs.Path, ignoreCase: true);
            // 选择器确实停在该父目录（文件列表加载的是它），而不是默认定位的别处
            Assert.Equal(existingParent, picker.CurrentPath, ignoreCase: true);
        }
        finally
        {
            window.Close();
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static ExtractSettingsWindow BuildWindowWithInitialDestination(string initialDestination)
    {
        // 无头构造只需要一个不执行的 session；选择器同步发生在构造函数里，不会进 Execute。
        var session = new NoopExtractSession();
        var context = new ExtractRunContext(
            Owner: null,
            Presenter: new NullProgressPresenter(),
            ExitPolicy: ExitPolicy.None);
        return new ExtractSettingsWindow(
            session, context, Array.Empty<string>(),
            hideAddArchivesTab: true,
            initialDestination: initialDestination);
    }

    private sealed class NullProgressPresenter : IProgressPresenter
    {
        public ProgressWindow? ActiveWindow => null;
        public Task<bool> RunAsync(ProgressRunRequest request) => Task.FromResult(true);
    }

    private sealed class NoopExtractSession : IExtractSession
    {
        public Task<ExtractOutcome> RunAsync(
            ExtractSettings settings, ExtractRunContext context, CancellationToken cancellationToken = default)
            => Task.FromResult(ExtractOutcome.NotStarted("测试不执行"));
    }

    /// <summary>
    /// <see cref="CustomFilePickerControl.ResolveNearestExistingDirectory"/> 的边界：存在目录原样返回；
    /// 多级不存在回退到最近存在的祖先；空白/非法返回 null。
    /// </summary>
    [Fact]
    public void ResolveNearestExistingDirectory_HandlesExistingMissingAndInvalidPaths()
    {
        var root = Path.Combine(Path.GetTempPath(), "mz-nearest-" + Guid.NewGuid().ToString("N"));
        var leaf = Path.Combine(root, "a", "b", "c");
        Directory.CreateDirectory(Path.Combine(root, "a"));
        try
        {
            Assert.Equal(Path.GetTempPath(), CustomFilePickerControl.ResolveNearestExistingDirectory(Path.GetTempPath()), ignoreCase: true) ;
            Assert.Equal(Path.Combine(root, "a"), CustomFilePickerControl.ResolveNearestExistingDirectory(leaf), ignoreCase: true);
            Assert.Null(CustomFilePickerControl.ResolveNearestExistingDirectory(""));
            Assert.Null(CustomFilePickerControl.ResolveNearestExistingDirectory(null));
            Assert.Null(CustomFilePickerControl.ResolveNearestExistingDirectory("\0bad"));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }
}
