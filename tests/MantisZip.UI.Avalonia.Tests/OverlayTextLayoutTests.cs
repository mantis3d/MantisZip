using System.Collections.Generic;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层主区域文字块布局（常规档：字号自适应 + 按最长一行紧致定宽 + 整块居中 + 行左对齐 + 冲突红底同块宽）。
/// </summary>
public class OverlayTextLayoutTests
{
    // 主区几何：窗口 1000×700 常规档，横向条带 64 高 → 主区 (8,12)-(992,636)
    private const int MainLeft = 8;
    private const int MainRight = 992;
    private const int MainTop = 12;
    private const int MainBottom = 636;

    private static List<OverlayLine> Lines(params (string Text, int Indent)[] items)
    {
        var list = new List<OverlayLine>();
        foreach (var (text, indent) in items)
            list.Add(new OverlayLine(text, 0xFFFFFFFF, false, indent));
        return list;
    }

    private static OverlayLine Warning(string text, int indent = 0) =>
        new(text, 0xFFFFFFFF, IsWarning: true, IndentLevel: indent);

    // ── 字号自适应 ──

    [Theory]
    [InlineData(OverlayTier.Normal, 600, 600, 20)]
    [InlineData(OverlayTier.Normal, 1000, 700, 23)]  // round(20×700/600)=23
    [InlineData(OverlayTier.Normal, 300, 300, 16)]   // 10 → clamp 16
    [InlineData(OverlayTier.Normal, 3000, 1600, 28)] // 53 → clamp 28
    [InlineData(OverlayTier.Compact, 400, 300, 12)]
    [InlineData(OverlayTier.Minimal, 300, 200, 20)]
    public void GetMainFontSize_MatchesPrototype(OverlayTier tier, int w, int h, int expected)
    {
        Assert.Equal(expected, OverlayLayout.GetMainFontSize(tier, w, h));
    }

    // ── 常规档整块定宽与居中 ──

    [Fact]
    public void Normal_BlockWidth_DrivenByLongestLine()
    {
        // 行宽：indent*indentUnit + textWidth + 6 + 2；fontSize=23 → indentUnit=round(18.4)=18
        var lines = Lines(("C:/a/b.txt", 0), ("□ 保留完整路径", 1));
        int fixedWidth = 100; // 每行实测宽
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => fixedWidth);

        // 最长行：1*18 + 100 + 6 + 2 = 126
        Assert.Equal(23, layout.FontSize);
        Assert.Equal(35, layout.LineHeight); // round(23*1.5)=35 (34.5 → 35)
        Assert.Equal(18, layout.IndentUnit);
        Assert.Equal(126, layout.BlockRight - layout.BlockLeft);

        int mainW = MainRight - MainLeft;
        int colW = 126;
        int expectedLeft = MainLeft + (int)System.Math.Floor((mainW - colW) / 2.0 + 0.5);
        Assert.Equal(expectedLeft, layout.BlockLeft);
    }

    [Fact]
    public void Normal_Block_IsHorizontallyAndVerticallyCentered()
    {
        var lines = Lines(("line1", 0), ("line2", 0)); // 2 行
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => 100);

        int mainW = MainRight - MainLeft;
        int mainH = MainBottom - MainTop;
        int colW = layout.BlockRight - layout.BlockLeft;
        int blockH = 2 * layout.LineHeight;

        // 水平居中（误差 ≤ 1px 取整）
        Assert.InRange(layout.BlockLeft - MainLeft, (mainW - colW) / 2 - 1, (mainW - colW) / 2 + 1);
        // 垂直居中：居中按实际行数，不留固定槽位
        int expectedTop = MainTop + (mainH - blockH) / 2;
        Assert.Equal(expectedTop, layout.Rows[0].Top);
        Assert.Equal(expectedTop + layout.LineHeight, layout.Rows[1].Top);
    }

    [Fact]
    public void Normal_Rows_LeftAlignedInsideBlock_WithIndent()
    {
        var lines = Lines(("root", 0), ("child", 1), ("grand", 2));
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => 100);

        Assert.Equal(layout.BlockLeft, layout.Rows[0].Left);
        Assert.Equal(layout.BlockLeft + layout.IndentUnit, layout.Rows[1].Left);
        Assert.Equal(layout.BlockLeft + 2 * layout.IndentUnit, layout.Rows[2].Left);
        // 每行右边界对齐同一条（块右 - 右内边距）
        foreach (var row in layout.Rows)
            Assert.Equal(layout.BlockRight - OverlayLayout.TextRowRightPad, row.Right);
    }

    [Fact]
    public void Normal_BlockWidth_CappedByMaxWidth()
    {
        // 实测宽 5000 → naturalW 远超上限，块宽被 COL_MAX=900 与 mainW-24 双重夹住
        var lines = Lines(("a very very very long path", 0));
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => 5000);

        int maxAllowed = System.Math.Max(OverlayLayout.TextBlockMinWidth,
            System.Math.Min(MainRight - MainLeft - OverlayLayout.TextBlockSidePad * 2, OverlayLayout.TextBlockMaxWidth));
        Assert.Equal(maxAllowed, layout.BlockRight - layout.BlockLeft);
    }

    [Fact]
    public void Normal_BlockWidth_MinimumIs120()
    {
        var lines = Lines(("x", 0)); // 实测宽 10 → naturalW=18，被下限 120 夹住
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => 10);

        Assert.Equal(OverlayLayout.TextBlockMinWidth, layout.BlockRight - layout.BlockLeft);
    }

    [Fact]
    public void Normal_RowCount_ClippedByHeight()
    {
        // 主区高 120：lineHeight=35 → maxRows=floor((120-8)/35)=3
        var lines = Lines(("1", 0), ("2", 0), ("3", 0), ("4", 0), ("5", 0));
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, 12, 132, lines, _ => 100);

        Assert.Equal(3, layout.Rows.Count);
        Assert.Equal("1", layout.Rows[0].Line.Text);
        Assert.Equal("3", layout.Rows[2].Line.Text);
    }

    [Fact]
    public void Normal_WarningRow_TaggedLinePreserved()
    {
        var lines = new List<OverlayLine> { new("conflict", 0xFFFFFFFF, IsWarning: true, 0), new("ok", 0xFFFFFFFF) };
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Normal, 1000, 700, MainLeft, MainRight, MainTop, MainBottom, lines, _ => 100);

        Assert.True(layout.Rows[0].Line.IsWarning);
        Assert.False(layout.Rows[1].Line.IsWarning);
    }

    // ── 紧凑/极小档：保持旧版左上角左对齐 ──

    [Fact]
    public void NonNormal_TopLeftLeftAligned_WithFixed16Indent()
    {
        var lines = Lines(("root", 0), ("child", 1));
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Compact, 400, 300, 8, 300, 12, 240, lines, _ => 100);

        Assert.Equal(12, layout.FontSize);
        Assert.Equal(18, layout.LineHeight); // (int)(12*1.5)=18
        Assert.Equal(16, layout.IndentUnit);
        Assert.Equal(8 + 8, layout.Rows[0].Left);
        Assert.Equal(8 + 8 + 16, layout.Rows[1].Left);
        Assert.Equal(12 + 4, layout.Rows[0].Top);
        // 右边界仍是主区 - 8
        Assert.Equal(300 - 8, layout.Rows[0].Right);
    }

    [Fact]
    public void NonNormal_BlockBounds_SpanMainArea()
    {
        var lines = Lines(("root", 0));
        var layout = OverlayLayout.ComputeMainText(
            OverlayTier.Compact, 400, 300, 8, 300, 12, 240, lines, _ => 100);

        Assert.Equal(8 + 2, layout.BlockLeft);
        Assert.Equal(300 - 2, layout.BlockRight);
    }
}
