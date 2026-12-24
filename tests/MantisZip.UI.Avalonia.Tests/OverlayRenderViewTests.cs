using System;
using System.Collections.Generic;
using System.Linq;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层光栅化回归（2026-12-24）：文字由 GDI 迁到 Skia 直接画在预乘 BGRA 缓冲上之后，
/// 直接对 <see cref="OverlayController.RasterizeOverlay"/> 的输出字节断言：
/// 抗锯齿覆盖率平滑（不再是 FixGdiPixel 猜出来的台阶）、预乘 alpha 不变量处处成立、
/// 遮挡块挖成完全透明的洞（不压暗/不描边/不画标签）、悬停格反白、
/// dark 样式仍由状态色派生（不写死暗蓝）。
/// </summary>
public class OverlayRenderViewTests
{
    private const uint GreenStatus = 0x006BD46Bu; // B=107 G=212 R=107

    private const int W = 900;
    private const int H = 650;

    private sealed record Pixel(byte B, byte G, byte R, byte A);

    private static Pixel ReadPixel(byte[] pixels, int x, int y)
    {
        int i = (y * W + x) * 4;
        return new Pixel(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    /// <summary>
    /// 造一个 900×650 常规档（右侧竖条带）的覆盖层模型：4 个投放格、文字可按需加/不加、
    /// 可指定悬停格与遮挡块。格子标题默认留空——采样底色时避免文字像素盖住采样点。
    /// </summary>
    private static OverlayController.PaintModel CreateModel(
        string style,
        int hovered = -1,
        bool withText = false,
        IReadOnlyList<OverlayBlock>? blocks = null)
    {
        var layout = OverlayLayout.Compute(W, H, 4, hasAction: false);
        var cells = Enumerable.Range(0, 4)
            .Select(_ => new OverlayController.ZoneCell("", null, Enabled: true, IsAction: false))
            .ToList();
        var lines = withText
            ? new List<OverlayLine> { new("Landing gear 0.60 / 解压到 D:\\Downloads", 0x00FFFFFFu) }
            : new List<OverlayLine>();
        var placement = new OverlayPlacementResult(
            new OverlayRect(0, 0, W, H),
            layout.Tier,
            blocks ?? Array.Empty<OverlayBlock>(),
            Array.Empty<OverlayRect>(),
            ReusedLock: false);
        return new OverlayController.PaintModel(
            layout, lines, cells, hovered, placement, PanelX: 0, PanelY: 0, BareHint: null, style);
    }

    private static byte[] Rasterize(uint colorBgr, OverlayController.PaintModel model)
    {
        var pixels = OverlayController.RasterizeOverlay(colorBgr, posX: 0, posY: 0, W, H, model);
        Assert.NotNull(pixels);
        Assert.Equal(W * H * 4, pixels!.Length);
        return pixels;
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void RasterizeOverlay_PremultipliedAlphaInvariant_HoldsEverywhere(string style)
    {
        // 旧的 GDI 路线会把模型画完的缓冲交给 FixGdiPixel 重写 alpha；Skia 直接 source-over，
        // 每一字节都应满足预乘不变量 R,G,B ≤ A。这条同时能拦住「绕过 alpha 修补」的回归。
        var pixels = Rasterize(GreenStatus, CreateModel(style, hovered: 0, withText: true));

        int bad = -1;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i] > pixels[i + 3] || pixels[i + 1] > pixels[i + 3] || pixels[i + 2] > pixels[i + 3])
            {
                bad = i / 4;
                break;
            }
        }

        Assert.True(bad < 0,
            bad < 0 ? "" : $"像素 {bad} 违反预乘不变量：B={pixels[bad * 4]} G={pixels[bad * 4 + 1]} R={pixels[bad * 4 + 2]} A={pixels[bad * 4 + 3]}");
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void RasterizeOverlay_TextEdgesUseSmoothCoverage(string style)
    {
        // 同一个模型（底板/格子/蒙层几何完全一致，只有最后是否画文字不同）→ 差异只来自文字本身（含阴影）。
        var model = CreateModel(style, withText: true);
        var withText = Rasterize(GreenStatus, model);
        var withoutText = OverlayController.RasterizeOverlay(GreenStatus, 0, 0, W, H, model, drawText: false);
        Assert.NotNull(withoutText);

        var alphas = new HashSet<byte>();
        int changed = 0;
        for (int i = 0; i < withText.Length; i += 4)
        {
            if (withText[i] == withoutText[i]
                && withText[i + 1] == withoutText[i + 1]
                && withText[i + 2] == withoutText[i + 2]
                && withText[i + 3] == withoutText[i + 3])
                continue;
            changed++;
            alphas.Add(withText[i + 3]);
        }

        Assert.True(changed > 200, $"文字应画出可见像素：changed={changed}");
        // 抗锯齿边缘是连续覆盖率：alpha 应有大量中间值，而不是只有 0/255 或少数台阶。
        Assert.True(alphas.Count > 16, $"文字边缘应有平滑的 alpha 梯度：仅 {alphas.Count} 种 alpha");
        // dark 样式下文字直接叠在整窗蒙层（alpha=184）上，边缘 alpha 落在 (184,255)。
        // plates 样式下文字叠在 alpha=209 的主文字底板上，边缘 alpha 落在 (209,255)。
        byte baselineAlpha = style == OverlayController.OverlayStyleDark ? (byte)184 : (byte)209;
        Assert.Contains(alphas, a => a > baselineAlpha && a < 255);
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void RasterizeOverlay_OccludedBlockIsFullyTransparent(string style)
    {
        var block = new OverlayBlock("Other", new OverlayRect(40, 40, 220, 110));
        var model = CreateModel(style, hovered: -1, blocks: new[] { block });
        var pixels = Rasterize(GreenStatus, model);

        // 遮挡块内每个像素都是预乘 BGRA 全 0（挖成透明洞），不再有暗底/边框/标签。
        var transparent = new Pixel(0, 0, 0, 0);
        for (int y = block.Rect.Y; y < block.Rect.Bottom; y++)
        {
            for (int x = block.Rect.X; x < block.Rect.Right; x++)
                Assert.Equal(transparent, ReadPixel(pixels, x, y));
        }

        // 洞外仍有蒙层/外框，不是整窗被清空。
        Assert.NotEqual(transparent, ReadPixel(pixels, block.Rect.X - 8, block.Rect.Y - 8));
        var palette = OverlayController.ResolvePalette(style, GreenStatus);
        Assert.Equal(new Pixel(palette.FrameB, palette.FrameG, palette.FrameR, 255), ReadPixel(pixels, 2, 2));
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void RasterizeOverlay_HoveredCellIsInverted(string style)
    {
        var normalModel = CreateModel(style, hovered: -1);
        var hoverModel = CreateModel(style, hovered: 0);
        var normal = Rasterize(GreenStatus, normalModel);
        var hover = Rasterize(GreenStatus, hoverModel);

        var zr = normalModel.Layout.ZoneRects[0];
        int x = normalModel.PanelX + zr.X + zr.Width / 2;
        int y = normalModel.PanelY + zr.Y + zr.Height / 2;
        var p0 = ReadPixel(normal, x, y);
        var p1 = ReadPixel(hover, x, y);

        int sum0 = p0.R + p0.G + p0.B;
        int sum1 = p1.R + p1.G + p1.B;
        Assert.True(sum1 > sum0 + 200,
            $"样式 {style} 悬停格应明显反白：非悬停 {p0}（和 {sum0}）→ 悬停 {p1}（和 {sum1}）");
    }

    [Fact]
    public void RasterizeOverlay_DarkStyle_KeepsStatusHueOnCellsAndFrame()
    {
        // 旧实现把 dark 整窗蒙层写死成暗蓝，再把格子统一成蓝灰底板；这里用绿色状态色渲染，
        // 像素级验证：外框是未压暗的状态绿，格子仍偏绿而不是蓝灰。
        var model = CreateModel(OverlayController.OverlayStyleDark, hovered: -1);
        var pixels = Rasterize(GreenStatus, model);

        var frame = ReadPixel(pixels, 2, 2);
        Assert.Equal(new Pixel(107, 212, 107, 255), frame);

        var zr = model.Layout.ZoneRects[0];
        var cell = ReadPixel(pixels, model.PanelX + zr.X + zr.Width / 2, model.PanelY + zr.Y + zr.Height / 2);
        Assert.True(cell.G > cell.R + 20, $"dark 格子应保留绿色状态相：{cell}");
        Assert.True(cell.G > cell.B + 20, $"dark 格子应保留绿色状态相：{cell}");
    }

    [Theory]
    [InlineData(OverlayController.OverlayStylePlates)]
    [InlineData(OverlayController.OverlayStyleDark)]
    public void CreateFrameOnlyModel_HidesWholePanelAndText(string style)
    {
        // 无效落点（自己窗口 / 无法识别路径）只保留整窗外框 + 蒙层，整块面板、
        // 投放格、说明文字、遮挡块、Bare 提示都不画 —— 内部每个像素都应与纯蒙层一致。
        var model = OverlayController.CreateFrameOnlyModel(style, W, H);
        Assert.Empty(model.Lines);
        Assert.Empty(model.Cells);
        Assert.Empty(model.Placement.Blocks);
        Assert.Null(model.BareHint);

        var pixels = Rasterize(GreenStatus, model);
        var palette = OverlayController.ResolvePalette(style, GreenStatus);
        var veil = new Pixel(
            (byte)(palette.VeilB * palette.VeilA / 255),
            (byte)(palette.VeilG * palette.VeilA / 255),
            (byte)(palette.VeilR * palette.VeilA / 255),
            palette.VeilA);
        var frame = new Pixel(palette.FrameB, palette.FrameG, palette.FrameR, 255);

        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                bool border = x < 6 || y < 6 || x >= W - 6 || y >= H - 6;
                var actual = ReadPixel(pixels, x, y);
                Assert.Equal(border ? frame : veil, actual);
            }
        }
    }
}
