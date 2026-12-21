using System;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.Services;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层样式设置项（plates = 半透明深色底板 / dark = 整体加深蒙层）的接线回归。
/// 钉住：① AppSettings 与出厂默认快照的默认值都是 plates；
/// ② 设置窗口下拉框读取/保存设置；③ 设置窗口读取未知值时回退到默认项；
/// ④ 缩略图拖拽入口把设置值透传给 OverlayController（消费端真的读了设置，非死开关）。
/// </summary>
public class DragOverlayStyleSettingsTests
{
    [Fact]
    public void AppSettings_DefaultsToPlates()
    {
        var settings = new AppSettings();

        Assert.Equal(OverlayController.OverlayStylePlates, settings.DragOverlayStyle);
    }

    [Fact]
    public void AppSettings_EmbeddedDefaultsJson_CarriesPlates()
    {
        using var stream = typeof(AppSettings).Assembly
            .GetManifestResourceStream(AppSettings.DefaultSettingsResourceName);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!);
        using var doc = System.Text.Json.JsonDocument.Parse(reader.ReadToEnd());

        Assert.Equal(OverlayController.OverlayStylePlates, doc.RootElement.GetProperty("DragOverlayStyle").GetString());
    }

    [AvaloniaFact]
    public void SettingsWindowViewModel_FollowsStoredOverlayStyle()
    {
        using var sandbox = new AppSettingsTestSandbox();
        var settings = AppSettings.Load();
        settings.DragOverlayStyle = OverlayController.OverlayStyleDark;
        settings.Save();

        var vm = new SettingsWindowViewModel();

        Assert.Equal(OverlayController.OverlayStyleDark, vm.SelectedDragOverlayStyleOption?.Value);
    }

    [AvaloniaFact]
    public void SettingsWindowViewModel_Save_PersistsOverlayStyle()
    {
        using var sandbox = new AppSettingsTestSandbox();
        var vm = new SettingsWindowViewModel();

        vm.SelectedDragOverlayStyleOption =
            vm.DragOverlayStyleOptions.First(o => o.Value == OverlayController.OverlayStyleDark);
        vm.SaveCommand.Execute(null);

        var saved = AppSettings.Load();
        Assert.Equal(OverlayController.OverlayStyleDark, saved.DragOverlayStyle);

        // 再切回半透明底板
        vm.SelectedDragOverlayStyleOption =
            vm.DragOverlayStyleOptions.First(o => o.Value == OverlayController.OverlayStylePlates);
        vm.SaveCommand.Execute(null);

        var savedAgain = AppSettings.Load();
        Assert.Equal(OverlayController.OverlayStylePlates, savedAgain.DragOverlayStyle);
    }

    [AvaloniaFact]
    public void SettingsWindowViewModel_UnknownOverlayStyle_FallsBackToFirstOption()
    {
        using var sandbox = new AppSettingsTestSandbox();
        var settings = AppSettings.Load();
        settings.DragOverlayStyle = "bogus";
        settings.Save();

        var vm = new SettingsWindowViewModel();

        Assert.Equal(OverlayController.OverlayStylePlates, vm.SelectedDragOverlayStyleOption?.Value);
    }

    [Fact]
    public void MainWindowThumbnails_PassesOverlayStyleToController()
    {
        // 消费端：拖拽开始时必须把设置里的样式透传给 controller.SetContent。
        // 只加设置页不接消费端会被 settingswiring 守卫判成死开关。
        var repoRoot = FindRepoRoot();
        var source = File.ReadAllText(Path.Combine(repoRoot, "src", "MantisZip.UI.Avalonia", "Views", "MainWindow.Thumbnails.cs"));

        Assert.Contains("dragSettings.DragOverlayStyle", source);
        Assert.Contains("OverlayController.OverlayStyleDark", source);
        Assert.Contains("overlayVisualStyle", source);
        Assert.Matches(@"controller\.SetContent\([\s\S]*?overlayVisualStyle\s*\);", source);
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("无法定位仓库根");
    }
}
