using System.Collections.Generic;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层几何布局（长宽比换边、三档降级、格子矩形）与投放区清单的纯逻辑回归。
/// </summary>
public class OverlayZoneTests
{
    // ── 三档阈值 ──

    [Theory]
    [InlineData(480, 360, OverlayTier.Normal)]
    [InlineData(800, 900, OverlayTier.Normal)]
    [InlineData(479, 360, OverlayTier.Compact)]
    [InlineData(480, 359, OverlayTier.Compact)]
    [InlineData(320, 240, OverlayTier.Compact)]
    [InlineData(319, 240, OverlayTier.Minimal)]
    [InlineData(320, 239, OverlayTier.Minimal)]
    [InlineData(300, 200, OverlayTier.Minimal)]
    public void GetTier_MatchesThresholds(int width, int height, OverlayTier expected)
    {
        Assert.Equal(expected, OverlayLayout.GetTier(width, height));
    }

    // ── 长宽比换边（左右各 2 例） ──

    [Theory]
    [InlineData(1000, 420, true)]   // 2.38 → 底部横条
    [InlineData(1400, 800, true)]   // 1.75 正好命中
    [InlineData(1399, 800, false)]  // 1.74875 → 右侧竖条
    [InlineData(800, 900, false)]   // 0.889 → 右侧竖条
    public void Compute_HorizontalStrip_MatchesRatioThreshold(int width, int height, bool expectedHorizontal)
    {
        var result = OverlayLayout.Compute(width, height, zoneCount: 2, hasAction: false);

        Assert.Equal(expectedHorizontal, result.HorizontalStrip);
    }

    // ── 条带厚度 ──

    [Fact]
    public void Compute_HorizontalStrip_ThicknessIsMaxOf64AndEightPercent()
    {
        // 高 420：420×8% = 33 ⇒ 取 64
        var thin = OverlayLayout.Compute(1000, 420, 2, false);
        Assert.True(thin.HorizontalStrip);
        Assert.Equal(64, thin.StripThickness);
        Assert.Equal(420 - 64, thin.ZoneRects[0].Y);
        Assert.Equal(64, thin.ZoneRects[0].Height);

        // 高 1600：1600×8% = 128 > 64
        var thick = OverlayLayout.Compute(3000, 1600, 2, false);
        Assert.True(thick.HorizontalStrip);
        Assert.Equal(128, thick.StripThickness);
    }

    [Fact]
    public void Compute_VerticalStrip_ThicknessIsMaxOf150AndTwelvePercent()
    {
        // 宽 800：800×12% = 96 ⇒ 取 150
        var thin = OverlayLayout.Compute(800, 900, 2, false);
        Assert.False(thin.HorizontalStrip);
        Assert.Equal(150, thin.StripThickness);
        Assert.Equal(800 - 150, thin.ZoneRects[0].X);
        Assert.Equal(150, thin.ZoneRects[0].Width);

        // 宽 2000：2000×12% = 240 > 150
        var thick = OverlayLayout.Compute(2000, 1800, 2, false);
        Assert.False(thick.HorizontalStrip);
        Assert.Equal(240, thick.StripThickness);
    }

    // ── 格子矩形（左右各 2 例 + 上下各 2 例） ──

    [Fact]
    public void Compute_TwoParamZonesHorizontal_SplitEvenly()
    {
        var layout = OverlayLayout.Compute(1000, 420, zoneCount: 2, hasAction: false);

        Assert.True(layout.HorizontalStrip);
        Assert.Equal(2, layout.ZoneRects.Count);
        Assert.Equal(new ZoneRect(0, 356, 500, 64), layout.ZoneRects[0]);
        Assert.Equal(new ZoneRect(500, 356, 500, 64), layout.ZoneRects[1]);
        Assert.Null(layout.SeparatorRect);
    }

    [Fact]
    public void Compute_ThreeParamZonesWithoutAction_FirstTakesFortyPercent()
    {
        var layout = OverlayLayout.Compute(1000, 420, zoneCount: 3, hasAction: false);

        Assert.Equal(3, layout.ZoneRects.Count);
        Assert.Equal(new ZoneRect(0, 356, 400, 64), layout.ZoneRects[0]);
        Assert.Equal(new ZoneRect(400, 356, 300, 64), layout.ZoneRects[1]);
        Assert.Equal(new ZoneRect(700, 356, 300, 64), layout.ZoneRects[2]);
        Assert.Null(layout.SeparatorRect);
    }

    [Fact]
    public void Compute_HorizontalWithAction_ActionTakesOneThirdAndSeparatorSplits()
    {
        // 1000 宽、3 格（2 参数 + 动作）：分隔线 2，可用 998，动作 332，参数区 666 → 266 / 400
        var layout = OverlayLayout.Compute(1000, 420, zoneCount: 3, hasAction: true);

        Assert.True(layout.HorizontalStrip);
        Assert.Equal(3, layout.ZoneRects.Count);
        Assert.Equal(new ZoneRect(0, 356, 266, 64), layout.ZoneRects[0]);
        Assert.Equal(new ZoneRect(266, 356, 400, 64), layout.ZoneRects[1]);
        Assert.Equal(new ZoneRect(666, 356, 2, 64), layout.SeparatorRect);
        Assert.Equal(new ZoneRect(668, 356, 332, 64), layout.ZoneRects[2]);
        Assert.Equal(1000, layout.ZoneRects[2].X + layout.ZoneRects[2].Width);
    }

    [Fact]
    public void Compute_VerticalWithAction_RectsStackTopToBottom()
    {
        // 800×900、4 格（3 参数 + 动作）：分隔线 2，可用 898，动作 299，参数区 599 → 239 / 180 / 180
        var layout = OverlayLayout.Compute(800, 900, zoneCount: 4, hasAction: true);

        Assert.False(layout.HorizontalStrip);
        Assert.Equal(4, layout.ZoneRects.Count);
        Assert.Equal(new ZoneRect(650, 0, 150, 239), layout.ZoneRects[0]);
        Assert.Equal(new ZoneRect(650, 239, 150, 180), layout.ZoneRects[1]);
        Assert.Equal(new ZoneRect(650, 419, 150, 180), layout.ZoneRects[2]);
        Assert.Equal(new ZoneRect(650, 599, 150, 2), layout.SeparatorRect);
        Assert.Equal(new ZoneRect(650, 601, 150, 299), layout.ZoneRects[3]);
        Assert.Equal(900, layout.ZoneRects[3].Y + layout.ZoneRects[3].Height);
    }

    [Fact]
    public void Compute_TwoParamZonesVertical_SplitEvenly()
    {
        var layout = OverlayLayout.Compute(800, 900, zoneCount: 2, hasAction: false);

        Assert.False(layout.HorizontalStrip);
        Assert.Equal(new ZoneRect(650, 0, 150, 450), layout.ZoneRects[0]);
        Assert.Equal(new ZoneRect(650, 450, 150, 450), layout.ZoneRects[1]);
        Assert.Null(layout.SeparatorRect);
    }

    // ── 边界 / 退化输入 ──

    [Fact]
    public void Compute_SingleZoneWithActionFlag_TreatsItAsParamZone()
    {
        var layout = OverlayLayout.Compute(1000, 420, zoneCount: 1, hasAction: true);

        Assert.Single(layout.ZoneRects);
        Assert.Equal(new ZoneRect(0, 356, 1000, 64), layout.ZoneRects[0]);
        Assert.Null(layout.SeparatorRect);
    }

    [Fact]
    public void Compute_InvalidSize_ReturnsEmptyZoneRects()
    {
        var layout = OverlayLayout.Compute(0, 100, zoneCount: 3, hasAction: false);

        Assert.Empty(layout.ZoneRects);
        Assert.Null(layout.SeparatorRect);
    }

    [Fact]
    public void Compute_ZeroZones_ReturnsEmptyZoneRects()
    {
        var layout = OverlayLayout.Compute(1000, 420, zoneCount: 0, hasAction: false);

        Assert.Empty(layout.ZoneRects);
        Assert.Null(layout.SeparatorRect);
    }
}
