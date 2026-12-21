using System.Linq;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层「稳定定位 + 遮挡避让」（方案 D）的纯逻辑回归：
/// <see cref="OverlayOcclusion"/> 的最大空矩形枚举、按「档位更高 → 面积更大 → 靠上靠左」的确定性选择，
/// 以及「原锁定矩形仍是候选就沿用、否则重选」的锁存语义。
/// </summary>
public class OverlayOcclusionTests
{
    // ── 无遮挡 / 遮挡在目标窗口外 ──

    [Fact]
    public void Compute_NoOccluders_ReturnsTargetAsOnlyCandidate()
    {
        var target = new OverlayRect(100, 100, 1000, 600);

        var result = OverlayOcclusion.Compute(target);

        Assert.Equal(target, result.Placement);
        Assert.Equal(OverlayTier.Normal, result.Tier);
        Assert.Empty(result.Blocks);
        Assert.Single(result.Candidates);
        Assert.Equal(target, result.Candidates[0]);
        Assert.False(result.ReusedLock);
    }

    [Fact]
    public void Compute_OccluderOutsideTarget_IsIgnored()
    {
        var target = new OverlayRect(0, 0, 1000, 600);
        var occluders = new[]
        {
            new OverlayOccluder("Notepad", new OverlayRect(1200, 0, 200, 600)),
            new OverlayOccluder("Edge", new OverlayRect(0, -400, 1000, 300)),
        };

        var result = OverlayOcclusion.Compute(target, occluders);

        Assert.Empty(result.Blocks);
        Assert.Equal(target, result.Placement);
        Assert.Single(result.Candidates);
    }

    [Fact]
    public void Compute_TouchingOccluder_DoesNotBlock()
    {
        var target = new OverlayRect(0, 0, 1000, 600);
        var occluders = new[] { new OverlayOccluder("Edge", new OverlayRect(1000, 0, 300, 600)) };

        var result = OverlayOcclusion.Compute(target, occluders);

        Assert.Empty(result.Blocks);
        Assert.Equal(target, result.Placement);
    }

    // ── 单遮挡：投放区退到露出来的半边，遮挡块裁剪到目标窗口内 ──

    [Fact]
    public void Compute_RightHalfOccluded_PlacesInVisibleLeftHalf()
    {
        var target = new OverlayRect(0, 0, 1000, 600);
        var occluders = new[] { new OverlayOccluder("Notepad", new OverlayRect(500, 0, 700, 600)) };

        var result = OverlayOcclusion.Compute(target, occluders);

        Assert.Single(result.Blocks);
        Assert.Equal(new OverlayBlock("Notepad", new OverlayRect(500, 0, 500, 600)), result.Blocks[0]);
        Assert.Equal(new OverlayRect(0, 0, 500, 600), result.Placement);
        Assert.Equal(OverlayTier.Normal, result.Tier);
    }

    [Fact]
    public void Compute_BottomOccluded_PlacesInVisibleTopArea()
    {
        var target = new OverlayRect(0, 0, 800, 900);
        var occluders = new[] { new OverlayOccluder("Terminal", new OverlayRect(0, 400, 800, 500)) };

        var result = OverlayOcclusion.Compute(target, occluders);

        Assert.Equal(new OverlayRect(0, 0, 800, 400), result.Placement);
        Assert.Equal(OverlayTier.Normal, result.Tier);
        Assert.Single(result.Blocks);
        Assert.Equal(new OverlayRect(0, 400, 800, 500), result.Blocks[0].Rect);
    }

    // ── 稳定选择：档位更高优先于面积更大，其次面积、y、x ──

    [Fact]
    public void ChooseStable_PrefersHigherTierOverLargerArea()
    {
        var normal = new OverlayRect(0, 0, 480, 360);      // Normal，面积 172800
        var compactWide = new OverlayRect(0, 400, 1000, 359); // Compact，面积 359000

        var chosen = OverlayOcclusion.ChooseStable(new[] { compactWide, normal });

        Assert.Equal(normal, chosen);
    }

    [Fact]
    public void ChooseStable_SameTier_PrefersLargerArea()
    {
        var small = new OverlayRect(0, 0, 500, 400);
        var large = new OverlayRect(600, 0, 800, 500);

        var chosen = OverlayOcclusion.ChooseStable(new[] { small, large });

        Assert.Equal(large, chosen);
    }

    [Fact]
    public void ChooseStable_SameTierSameArea_PrefersTopThenLeft()
    {
        var lower = new OverlayRect(0, 100, 600, 400);
        var upperRight = new OverlayRect(600, 0, 600, 400);
        var upperLeft = new OverlayRect(0, 0, 600, 400);

        var chosen = OverlayOcclusion.ChooseStable(new[] { lower, upperRight, upperLeft });

        Assert.Equal(upperLeft, chosen);
    }

    [Fact]
    public void ChooseStable_EmptyCandidates_ReturnsNull()
    {
        Assert.Null(OverlayOcclusion.ChooseStable(System.Array.Empty<OverlayRect>()));
    }

    // ── 锁定：仍是候选就沿用；被新遮挡吃掉就重选 ──

    [Fact]
    public void Compute_LockedRectStillCandidate_IsReused()
    {
        var target = new OverlayRect(0, 0, 1000, 600);
        // 顶部一条 100px 遮挡 → 候选只剩整块 1000×500，锁定的正是这块
        var occluders = new[] { new OverlayOccluder("Bar", new OverlayRect(0, 0, 1000, 100)) };
        var locked = new OverlayRect(0, 100, 1000, 500);

        var result = OverlayOcclusion.Compute(target, occluders, locked);

        Assert.True(result.ReusedLock);
        Assert.Equal(locked, result.Placement);
        Assert.Contains(locked, result.Candidates);
    }

    [Fact]
    public void Compute_LockedRectOccluded_RechoosesStableCandidate()
    {
        var target = new OverlayRect(0, 0, 1000, 600);
        // 新遮挡盖住原投放区（右半）→ 原锁定不再是空矩形，重选到左半
        var occluders = new[] { new OverlayOccluder("Notepad", new OverlayRect(500, 0, 600, 600)) };
        var locked = new OverlayRect(500, 0, 500, 600);

        var result = OverlayOcclusion.Compute(target, occluders, locked);

        Assert.False(result.ReusedLock);
        Assert.Equal(new OverlayRect(0, 0, 500, 600), result.Placement);
    }

    // ── 最大空矩形枚举的基本不变量 ──

    [Fact]
    public void MaximalEmptyRects_AllCandidatesLieInsideTargetAndAvoidOccluders()
    {
        var target = new OverlayRect(10, 20, 1000, 600);
        var occluders = new[]
        {
            new OverlayRect(300, 100, 400, 300),
            new OverlayRect(0, 500, 200, 200),
        };

        var rects = OverlayOcclusion.MaximalEmptyRects(target, occluders);

        Assert.NotEmpty(rects);
        foreach (var r in rects)
        {
            Assert.True(r.X >= target.X && r.Y >= target.Y);
            Assert.True(r.Right <= target.Right && r.Bottom <= target.Bottom);
            Assert.True(r.Width > 0 && r.Height > 0);
            foreach (var o in occluders)
            {
                var clipped = OverlayOcclusion.Intersect(o, target);
                if (clipped is { } c)
                    Assert.Null(OverlayOcclusion.Intersect(r, c));
            }
        }

        // 四个露出的角落区都应被枚举到：上条（10,20,1000,80）、左侧（10,100,290,380）、右下块等
        Assert.Contains(rects, r => r == new OverlayRect(10, 20, 1000, 80));
    }

    [Fact]
    public void MaximalEmptyRects_FullyOccluded_ReturnsEmpty()
    {
        var target = new OverlayRect(0, 0, 400, 300);
        var occluders = new[] { new OverlayRect(-10, -10, 500, 400) };

        var rects = OverlayOcclusion.MaximalEmptyRects(target, occluders);

        Assert.Empty(rects);
    }

    [Fact]
    public void Intersect_NoOverlap_ReturnsNull()
    {
        Assert.Null(OverlayOcclusion.Intersect(
            new OverlayRect(0, 0, 100, 100),
            new OverlayRect(100, 0, 100, 100)));
    }

    // ── Bare 档阈值与退化 ──

    [Theory]
    [InlineData(160, 80, OverlayTier.Minimal)]
    [InlineData(159, 80, OverlayTier.Bare)]
    [InlineData(160, 79, OverlayTier.Bare)]
    [InlineData(100, 50, OverlayTier.Bare)]
    public void GetTier_BareThresholds(int width, int height, OverlayTier expected)
    {
        Assert.Equal(expected, OverlayLayout.GetTier(width, height));
    }

    [Fact]
    public void Compute_LayoutAtBareTier_ReturnsEmptyZoneRects()
    {
        var layout = OverlayLayout.Compute(120, 60, zoneCount: 3, hasAction: true);

        Assert.Equal(OverlayTier.Bare, layout.Tier);
        Assert.Empty(layout.ZoneRects);
        Assert.Null(layout.SeparatorRect);
    }

    [Fact]
    public void Compute_NoEmptyRectFallsBackToTargetAsBare()
    {
        var target = new OverlayRect(0, 0, 150, 60);
        var occluders = new[] { new OverlayOccluder("Dialog", new OverlayRect(0, 0, 150, 60)) };

        var result = OverlayOcclusion.Compute(target, occluders);

        Assert.Empty(result.Candidates);
        Assert.Equal(target, result.Placement);
        Assert.Equal(OverlayTier.Bare, result.Tier);
        Assert.Single(result.Blocks);
    }
}
