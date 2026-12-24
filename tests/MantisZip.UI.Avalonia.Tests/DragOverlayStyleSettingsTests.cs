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

    [Theory]
    [InlineData(0x006BD46Bu)] // 成功：亮绿
    [InlineData(0x0000D7FFu)] // 其他：暖金
    [InlineData(0x004336F4u)] // 警告：红
    [InlineData(0x00333333u)] // 自己窗口：深灰
    public void ResolvePalette_DarkStyle_KeepsStatusHueAndDeepensAlpha(uint statusColor)
    {
        // 「加深蒙层」的语义（2026-12-24 修正）：蒙层的位置与色相都不变，仍由当前状态色派生，
        // 不能换成一块固定暗蓝底（旧实现 fillB/G/R = 26/17/14）。
        var (b, g, r) = OverlayController.DecomposeStatusColor(statusColor);
        var plates = OverlayController.ResolvePalette(OverlayController.OverlayStylePlates, statusColor);
        var dark = OverlayController.ResolvePalette(OverlayController.OverlayStyleDark, statusColor);

        // 6px 外框两样式都用不压暗的状态色（状态一眼可辨）
        Assert.Equal((b, g, r), (dark.FrameB, dark.FrameG, dark.FrameR));
        Assert.Equal((b, g, r), (plates.FrameB, plates.FrameG, plates.FrameR));

        // 半透明底板样式的蒙层就是状态色本身；加深蒙层是同色相压暗后的状态色
        Assert.Equal(b, plates.VeilB);
        Assert.Equal(g, plates.VeilG);
        Assert.Equal(r, plates.VeilR);

        // 加深蒙层仍是「加深这个颜色」而不是换成蓝色：三通道同比例缩小（色相不变），
        // 且比半透明底板样式更暗（亮绿 107,212,107 → 60% 压暗）。
        Assert.Equal((byte)Math.Round(b * 0.60, MidpointRounding.AwayFromZero), dark.VeilB);
        Assert.Equal((byte)Math.Round(g * 0.60, MidpointRounding.AwayFromZero), dark.VeilG);
        Assert.Equal((byte)Math.Round(r * 0.60, MidpointRounding.AwayFromZero), dark.VeilR);
        foreach (var (darkCh, platesCh) in new[] { (dark.VeilB, plates.VeilB), (dark.VeilG, plates.VeilG), (dark.VeilR, plates.VeilR) })
        {
            if (platesCh >= 20)
                Assert.True(darkCh < platesCh, $"加深蒙层的通道应比状态色本身更暗：{darkCh} vs {platesCh}");
        }

        // alpha 也更高：约 16% → 约 72%
        Assert.Equal((byte)41, plates.VeilA);
        Assert.Equal((byte)184, dark.VeilA);

        // 加深蒙层不叠主文字底板、分隔线更实、格子回到轻提亮（不套蓝灰底板）
        Assert.True(plates.DrawMainPlate);
        Assert.False(dark.DrawMainPlate);
        Assert.True(dark.SeparatorAlpha > plates.SeparatorAlpha);
        Assert.NotEqual(plates.CellFill, dark.CellFill);
        Assert.Equal((byte)107, dark.CellFill.B);
        Assert.Equal((byte)212, dark.CellFill.G);
        Assert.Equal((byte)107, dark.CellFill.R);
        Assert.Equal((byte)15, dark.CellFill.A);
    }

    [Fact]
    public void DarkStyle_WhiteTextStaysReadableOnLightBackdrop()
    {
        // 用户要「加深蒙层」的根本目的：白字在浅色窗口上也压得住。
        // 2026-12-24 与用户确认取「折中：压暗到 60%」（不是 35%），所以这里**不按 3:1 卡**，
        // 而是卡两件不该退化的事：① 比「只提 alpha、颜色一点不动」明显更暗；
        // ② 只要还压暗，白字对比就不会退回「等于没修」的水平。
        // 实测参考（金色 255,215,0，最亮的一档）：只提 alpha ≈1.3:1 / 压 60% ≈2.2:1 / 压 35% ≈4.1:1。
        var dark = OverlayController.ResolvePalette(OverlayController.OverlayStyleDark, 0x0000D7FF);
        var alphaOnly = OverlayController.ResolvePalette(OverlayController.OverlayStylePlates, 0x0000D7FF);

        foreach (var backdrop in new (byte R, byte G, byte B)[] { (255, 255, 255), (242, 242, 242) })
        {
            var deep = Composite(backdrop.R, backdrop.G, backdrop.B,
                dark.VeilR, dark.VeilG, dark.VeilB, dark.VeilA);
            var shallow = Composite(backdrop.R, backdrop.G, backdrop.B,
                alphaOnly.VeilR, alphaOnly.VeilG, alphaOnly.VeilB, dark.VeilA);

            double deepContrast = ContrastWithWhite(deep.R, deep.G, deep.B);
            double shallowContrast = ContrastWithWhite(shallow.R, shallow.G, shallow.B);

            Assert.True(deepContrast >= 1.8,
                $"加深蒙层在白底 {backdrop} 上白字对比只有 {deepContrast:F2}:1（合成底色 {deep}）");
            Assert.True(deepContrast >= shallowContrast * 1.4,
                $"压暗后应明显比只提 alpha 更暗：{deepContrast:F2}:1 vs {shallowContrast:F2}:1");
        }
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void OverlayVisuals_KeepCellFillDistinctFromOcclusionFill(string overlayStyle)
    {
        // 回归（2026-12-22）：非悬停投放格与遮挡块曾同基准色（both rgba(14,17,26)），
        // 合成后每通道只差 0~6，按钮被读成「不可投放」的遮挡区。
        // 现在按样式取格子填充色 + 整窗蒙层，在浅色/深色目标窗口上合成后仍要能分辨。
        var palette = OverlayController.ResolvePalette(overlayStyle, StatusColor);
        var occl = OverlayController.OcclusionFill;

        foreach (var backdrop in new (byte R, byte G, byte B)[] { (255, 255, 255), (242, 242, 242), (31, 31, 31) })
        {
            var veil = Composite(backdrop.R, backdrop.G, backdrop.B,
                palette.VeilR, palette.VeilG, palette.VeilB, palette.VeilA);
            var cell = Composite(veil.R, veil.G, veil.B,
                palette.CellFill.R, palette.CellFill.G, palette.CellFill.B, palette.CellFill.A);
            var occ = Composite(veil.R, veil.G, veil.B, occl.R, occl.G, occl.B, occl.A);
            int diff = Math.Abs(cell.R - occ.R) + Math.Abs(cell.G - occ.G) + Math.Abs(cell.B - occ.B);

            // 旧配色为 0~7，现两样式各底色均远超阈值
            Assert.True(diff >= 30,
                $"样式 {overlayStyle} 底色 {backdrop} 下投放格 ({cell}) 与遮挡块 ({occ}) 差 {diff}");
        }
    }

    [Fact]
    public void PlatesStyle_CellFillStaysBlueGray()
    {
        // 半透明底板样式的格子必须保持独立蓝灰（与遮挡块的近黑拉开色相），
        // 否则浅色目标窗口上按钮又会被读成遮挡区。
        var palette = OverlayController.ResolvePalette(OverlayController.OverlayStylePlates, StatusColor);
        var plate = OverlayController.CellPlateFill;
        var occl = OverlayController.OcclusionFill;

        Assert.Equal(plate, palette.CellFill);
        Assert.True(palette.CellFill.B > occl.B + 30, "投放格须保留蓝灰底色相，不能退化成与遮挡块同色系");
    }

    /// <summary>测试用状态色：警告金（B,G,R = 0,215,255 是整窗蒙层最亮的一档）。</summary>
    private const uint StatusColor = 0x0000D7FF;

    /// <summary>source-over 合成到 8 位 RGB（与原 BlendRect 同口径：src 已是未预乘的 0-255）。</summary>
    private static (byte R, byte G, byte B) Composite(byte dstR, byte dstG, byte dstB, int srcR, int srcG, int srcB, byte srcA)
    {
        int inv = 255 - srcA;
        return (
            (byte)((srcR * srcA + dstR * inv) / 255),
            (byte)((srcG * srcA + dstG * inv) / 255),
            (byte)((srcB * srcA + dstB * inv) / 255));
    }

    /// <summary>白字（#fff）压在给定底色上的 WCAG 对比度。</summary>
    private static double ContrastWithWhite(byte r, byte g, byte b)
    {
        static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        double luminance = 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
        return 1.05 / (luminance + 0.05);
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("无法定位仓库根");
    }
}
