using MantisZip.UI.Avalonia.Models;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 进度窗口显示偏好（内容模式 / 信息量分级）的持久化解析测试：
/// 枚举 ↔ AppSettings 字符串 双向映射 + 未知/空值回退默认（详细 / 完整）。
/// </summary>
public class ProgressDisplayModeParserTests
{
    [Theory]
    [InlineData(ProgressContentMode.Simple, "simple")]
    [InlineData(ProgressContentMode.Detailed, "detailed")]
    [InlineData(ProgressContentMode.List, "list")]
    public void ContentMode_RoundTrips(ProgressContentMode mode, string expected)
    {
        Assert.Equal(expected, ProgressDisplayModeParser.ToSetting(mode));
        Assert.Equal(mode, ProgressDisplayModeParser.ParseContentMode(expected));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bogus")]
    [InlineData("Detailed")] // 大小写敏感：非精确匹配回退默认
    public void ParseContentMode_UnknownOrNull_FallsBackToDetailed(string? value)
        => Assert.Equal(ProgressContentMode.Detailed, ProgressDisplayModeParser.ParseContentMode(value));

    [Theory]
    [InlineData(ProgressInfoDensity.Minimal, "minimal")]
    [InlineData(ProgressInfoDensity.Medium, "medium")]
    [InlineData(ProgressInfoDensity.Full, "full")]
    public void Density_RoundTrips(ProgressInfoDensity density, string expected)
    {
        Assert.Equal(expected, ProgressDisplayModeParser.ToSetting(density));
        Assert.Equal(density, ProgressDisplayModeParser.ParseDensity(expected));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bogus")]
    public void ParseDensity_UnknownOrNull_FallsBackToFull(string? value)
        => Assert.Equal(ProgressInfoDensity.Full, ProgressDisplayModeParser.ParseDensity(value));

    [Fact]
    public void AppSettings_DisplayPreferenceDefaults_AreDetailedAndFull()
    {
        var s = new AppSettings();
        Assert.Equal("detailed", s.ProgressContentMode);
        Assert.Equal("full", s.ProgressInfoDensity);
    }

    [Fact]
    public void AppSettings_ProgressWindowWidthDefault_Is800()
    {
        Assert.Equal(800, new AppSettings().ProgressWindowWidth);
    }

    // ════════════════════════════════════════════════════════════════════
    //  五档视图（批 2 T6 / T8b）：ProgressDetailLevel ↔ AppSettings 字符串
    // ════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(ProgressDetailLevel.Minimal, "minimal")]
    [InlineData(ProgressDetailLevel.Standard, "standard")]
    [InlineData(ProgressDetailLevel.Detailed, "detailed")]
    [InlineData(ProgressDetailLevel.Full, "full")]
    [InlineData(ProgressDetailLevel.List, "list")]
    public void DetailLevel_RoundTrips(ProgressDetailLevel level, string expected)
    {
        Assert.Equal(expected, ProgressDisplayModeParser.ToSetting(level));
        Assert.Equal(level, ProgressDisplayModeParser.ParseDetailLevel(expected, null, null));
        // 新字段能读到时不信旧字段 —— 否则升版后老配置会把用户改好的档位拽回去
        Assert.Equal(level, ProgressDisplayModeParser.ParseDetailLevel(expected, "simple", "minimal"));
    }

    /// <summary>
    /// 五档 ← (ContentMode, InfoDensity) 的两个方向必须互为逆映射：
    /// 5 个合法组合原样还原，4 个历史遗留组合落到相邻档（§2.7 迁移表）。
    /// </summary>
    [Theory]
    [InlineData(ProgressContentMode.Simple, ProgressInfoDensity.Minimal, ProgressDetailLevel.Minimal)]
    [InlineData(ProgressContentMode.Simple, ProgressInfoDensity.Medium, ProgressDetailLevel.Standard)]
    [InlineData(ProgressContentMode.Simple, ProgressInfoDensity.Full, ProgressDetailLevel.Standard)]     // 遗留 → 相邻
    [InlineData(ProgressContentMode.Detailed, ProgressInfoDensity.Minimal, ProgressDetailLevel.Detailed)] // 遗留 → 相邻
    [InlineData(ProgressContentMode.Detailed, ProgressInfoDensity.Medium, ProgressDetailLevel.Detailed)]
    [InlineData(ProgressContentMode.Detailed, ProgressInfoDensity.Full, ProgressDetailLevel.Full)]
    [InlineData(ProgressContentMode.List, ProgressInfoDensity.Minimal, ProgressDetailLevel.List)]         // 遗留 → 相邻
    [InlineData(ProgressContentMode.List, ProgressInfoDensity.Medium, ProgressDetailLevel.List)]          // 遗留 → 相邻
    [InlineData(ProgressContentMode.List, ProgressInfoDensity.Full, ProgressDetailLevel.List)]
    public void FromPair_MapsAllNineCombinations(
        ProgressContentMode mode, ProgressInfoDensity density, ProgressDetailLevel expected)
        => Assert.Equal(expected, ProgressDisplayModeParser.FromPair(mode, density));

    [Theory]
    [InlineData(ProgressDetailLevel.Minimal)]
    [InlineData(ProgressDetailLevel.Standard)]
    [InlineData(ProgressDetailLevel.Detailed)]
    [InlineData(ProgressDetailLevel.Full)]
    [InlineData(ProgressDetailLevel.List)]
    public void ToPair_ThenFromPair_IsIdentity(ProgressDetailLevel level)
    {
        var (mode, density) = ProgressDisplayModeParser.ToPair(level);
        Assert.Equal(level, ProgressDisplayModeParser.FromPair(mode, density));
    }

    [Theory]
    [InlineData(null, null, null, ProgressDetailLevel.Full)]                 // 全新安装：无任何字段 → 默认完整档
    [InlineData("bogus", null, null, ProgressDetailLevel.Full)]              // 新字段写坏 → 旧字段也空 → 默认
    [InlineData("", "simple", "minimal", ProgressDetailLevel.Minimal)]       // 老配置：按旧两字段反推
    [InlineData(null, "simple", "medium", ProgressDetailLevel.Standard)]
    [InlineData(null, "detailed", "medium", ProgressDetailLevel.Detailed)]
    [InlineData(null, "detailed", "full", ProgressDetailLevel.Full)]
    [InlineData(null, "list", "full", ProgressDetailLevel.List)]
    [InlineData(null, "simple", "full", ProgressDetailLevel.Standard)]       // 遗留组合 → 相邻档
    public void ParseDetailLevel_FallsBackToLegacyFields(
        string? stored, string? legacyMode, string? legacyDensity, ProgressDetailLevel expected)
        => Assert.Equal(expected, ProgressDisplayModeParser.ParseDetailLevel(stored, legacyMode, legacyDensity));

    [Fact]
    public void TryParseDetailLevel_RejectsUnknownValues()
    {
        Assert.Null(ProgressDisplayModeParser.TryParseDetailLevel("bogus"));
        Assert.Null(ProgressDisplayModeParser.TryParseDetailLevel(""));
        Assert.Null(ProgressDisplayModeParser.TryParseDetailLevel(null));
        Assert.Null(ProgressDisplayModeParser.TryParseDetailLevel("Full")); // 大小写敏感
        Assert.Equal(ProgressDetailLevel.Full, ProgressDisplayModeParser.TryParseDetailLevel("full"));
    }

    [Fact]
    public void AppSettings_ProgressDetailLevelDefault_IsEmpty()
    {
        // 空串 = 「本机还没有新字段」，由旧两字段反推；不能默认成 "full"，
        // 否则老用户升版后档位会被强行改成完整档。
        Assert.Equal(string.Empty, new AppSettings().ProgressDetailLevel);
    }
}
