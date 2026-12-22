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

    [Fact]
    public void OverlayVisuals_KeepCellPlateDistinctFromOcclusionFill()
    {
        // 回归（2026-12-22）：旧配色两样式下非悬停投放格与遮挡块同基准色（both rgba(14,17,26)），
        // 深色/浅色目标窗口上合成后每通道只差 0~6，按钮读成遮挡区。
        // 钉住：投放格底板是独立蓝灰（不透明感更强、色相偏蓝），遮挡块更深更中性的近黑；
        // 两者在浅色/深色窗口底色上合成后，仍能靠色相/明度区分（不是「靠透明度微差」）。
        var plate = OverlayController.CellPlateFill;
        var occl = OverlayController.OcclusionFill;

        // 原始值仍是独立蓝灰 + 近黑（B,G,R,A 顺序）
        Assert.Equal((byte)82, plate.B);
        Assert.Equal((byte)60, plate.G);
        Assert.Equal((byte)48, plate.R);
        Assert.Equal((byte)199, plate.A);
        Assert.Equal((byte)19, occl.B);
        Assert.Equal((byte)13, occl.G);
        Assert.Equal((byte)10, occl.R);
        Assert.Equal((byte)209, occl.A);

        // 目标窗口底色（浅 #fff / #f2f2f2，深 #1f1f1f）上先铺各自样式的整窗蒙层：
        // plates = 绿 16%（背景色随状态变化，取警告金 rgb(255,215,0) 最亮的一档），dark = 暗底 rgba(14,17,26,.72)
        foreach (var backdrop in new (byte R, byte G, byte B)[] { (255, 255, 255), (242, 242, 242), (31, 31, 31) })
        {
            foreach (var (styleB, styleG, styleR, styleA) in new[]
                     {
                         ((byte)0, (byte)215, (byte)255, (byte)41), // plates 绿蒙层（金状态最亮）
                         ((byte)26, (byte)17, (byte)14, (byte)184), // dark 暗底
                     })
            {
                var veil = Composite(backdrop.R, backdrop.G, backdrop.B, styleR, styleG, styleB, styleA);
                var cell = Composite(veil.R, veil.G, veil.B, plate.R, plate.G, plate.B, plate.A);
                var occ = Composite(veil.R, veil.G, veil.B, occl.R, occl.G, occl.B, occl.A);
                int diff = Math.Abs(cell.R - occ.R) + Math.Abs(cell.G - occ.G) + Math.Abs(cell.B - occ.B);
                // 旧配色为 0~7，新配色各底色均 ≥37
                Assert.True(diff >= 30, $"底色 {backdrop} 样式 ({styleR},{styleG},{styleB},{styleA}) 下投放格与遮挡块差 {diff}");
                Assert.True(plate.B > occl.B + 30, "投放格须保留蓝灰底色相，不能退化成与遮挡块同色系");
            }
        }
    }

    [Fact]
    public void OverlayRender_UsesSharedCellPlateAndOcclusionFill()
    {
        // 源码绊线：两样式统一用 CellPlateFill / OcclusionFill，不能再出现按 darkStyle 分叉的旧值
        var repoRoot = FindRepoRoot();
        var source = File.ReadAllText(Path.Combine(repoRoot, "src", "MantisZip.UI.Avalonia", "Services", "OverlayController.cs"));

        Assert.Contains("CellPlateFill.B, CellPlateFill.G, CellPlateFill.R, CellPlateFill.A, 6", source);
        Assert.Contains("OcclusionFill.B, OcclusionFill.G, OcclusionFill.R, OcclusionFill.A);", source);
        // 旧的非悬停轻提亮（绿 107,212,107,15）与旧 plates 底板（26,17,14,158）必须消失
        Assert.DoesNotContain("107, 212, 107, 15", source);
        Assert.DoesNotContain("26, 17, 14, 158", source);
        Assert.DoesNotContain("26, 17, 14, 168", source);
    }

        /// <summary>source-over 合成到 8 位 RGB（与原 BlendRect 同口径：src 已是未预乘的 0-255）。</summary>
    private static (byte R, byte G, byte B) Composite(byte dstR, byte dstG, byte dstB, int srcR, int srcG, int srcB, byte srcA)
    {
        int inv = 255 - srcA;
        return (
            (byte)((srcR * srcA + dstR * inv) / 255),
            (byte)((srcG * srcA + dstG * inv) / 255),
            (byte)((srcB * srcA + dstB * inv) / 255));
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("无法定位仓库根");
    }
}
