namespace MantisZip.UI.Avalonia.Models;

/// <summary>进度窗口上方内容模式（v6 原型三模式）。</summary>
public enum ProgressContentMode { Simple, Detailed, List }

/// <summary>进度窗口下方信息量分级（v6 原型三档：控制「显示多少信息」，非间距）。</summary>
public enum ProgressInfoDensity { Minimal, Medium, Full }

/// <summary>
/// 进度窗口视图档位（2026-11-30，issue #81 第 2 条）。
/// 取代原先两套互不相干的单选（内容模式 3 档 + 信息量分级 3 档）—— 两套近义词各表示一次「少」，
/// 用户无法区分，且「精简」档当时没有任何内容绑定它。五档是单调递增的阶梯：
/// 极简 → 标准 → 详细 → 完整；列表是同一信息量下的另一种看法（信息量不变，换列表面板）。
/// <para>数值即持久化契约，<b>不要重排</b>。</para>
/// </summary>
public enum ProgressDetailLevel { Minimal = 0, Standard = 1, Detailed = 2, Full = 3, List = 4 }

/// <summary>
/// 进度窗口显示偏好（内容模式 / 信息量分级 / 五档视图）的持久化解析：
/// AppSettings 字符串 ↔ 枚举 的双向映射。独立成静态类以便单测（不依赖窗口/文件系统）。
/// 默认值：内容模式 <see cref="ProgressContentMode.Detailed"/>、信息量 <see cref="ProgressInfoDensity.Full"/>。
/// </summary>
public static class ProgressDisplayModeParser
{
    /// <summary>内容模式 → 持久化字符串。</summary>
    public static string ToSetting(ProgressContentMode mode) => mode switch
    {
        ProgressContentMode.Detailed => "detailed",
        ProgressContentMode.List => "list",
        _ => "simple",
    };

    /// <summary>持久化字符串 → 内容模式（未知/空值回退默认 Detailed）。</summary>
    public static ProgressContentMode ParseContentMode(string? value) => value switch
    {
        "simple" => ProgressContentMode.Simple,
        "list" => ProgressContentMode.List,
        _ => ProgressContentMode.Detailed,
    };

    /// <summary>信息量分级 → 持久化字符串。</summary>
    public static string ToSetting(ProgressInfoDensity density) => density switch
    {
        ProgressInfoDensity.Minimal => "minimal",
        ProgressInfoDensity.Medium => "medium",
        _ => "full",
    };

    /// <summary>持久化字符串 → 信息量分级（未知/空值回退默认 Full）。</summary>
    public static ProgressInfoDensity ParseDensity(string? value) => value switch
    {
        "minimal" => ProgressInfoDensity.Minimal,
        "medium" => ProgressInfoDensity.Medium,
        "full" => ProgressInfoDensity.Full,
        _ => ProgressInfoDensity.Full,
    };

    // ════════════════ 五档（2026-11-30，issue #81 第 2 条）════════════════

    /// <summary>视图档位 → 持久化字符串（settings.json 的 <c>ProgressDetailLevel</c> 值）。</summary>
    public static string ToSetting(ProgressDetailLevel level) => level switch
    {
        ProgressDetailLevel.Minimal => "minimal",
        ProgressDetailLevel.Standard => "standard",
        ProgressDetailLevel.Detailed => "detailed",
        ProgressDetailLevel.Full => "full",
        _ => "list",
    };

    /// <summary>视图档位 → 内部两个维度的组合（内容模式, 信息量分级）。</summary>
    public static (ProgressContentMode Mode, ProgressInfoDensity Density) ToPair(ProgressDetailLevel level)
        => level switch
        {
            ProgressDetailLevel.Minimal => (ProgressContentMode.Simple, ProgressInfoDensity.Minimal),
            ProgressDetailLevel.Standard => (ProgressContentMode.Simple, ProgressInfoDensity.Medium),
            ProgressDetailLevel.Detailed => (ProgressContentMode.Detailed, ProgressInfoDensity.Medium),
            ProgressDetailLevel.Full => (ProgressContentMode.Detailed, ProgressInfoDensity.Full),
            _ => (ProgressContentMode.List, ProgressInfoDensity.Full),
        };

    /// <summary>
    /// 内部两个维度 → 视图档位。3×3 = 9 个组合里只有 5 个是五档能表达的，
    /// 剩下 4 个（Simple+Full / Detailed+Minimal / List+Minimal / List+Medium）映射到最近的阶梯：
    /// 内容模式优先（列表就是我们唯一能表达「换一种看法」的档），密度次之。
    /// </summary>
    public static ProgressDetailLevel FromPair(ProgressContentMode mode, ProgressInfoDensity density)
        => mode switch
        {
            ProgressContentMode.Simple => density == ProgressInfoDensity.Minimal
                ? ProgressDetailLevel.Minimal
                : ProgressDetailLevel.Standard,
            ProgressContentMode.Detailed => density == ProgressInfoDensity.Full
                ? ProgressDetailLevel.Full
                : ProgressDetailLevel.Detailed,
            _ => ProgressDetailLevel.List,
        };

    /// <summary>持久化字符串 → 视图档位（无法识别返回 null，交给调用方决定回退）。</summary>
    public static ProgressDetailLevel? TryParseDetailLevel(string? value) => value switch
    {
        "minimal" => ProgressDetailLevel.Minimal,
        "standard" => ProgressDetailLevel.Standard,
        "detailed" => ProgressDetailLevel.Detailed,
        "full" => ProgressDetailLevel.Full,
        "list" => ProgressDetailLevel.List,
        _ => null,
    };

    /// <summary>
    /// 读档：优先用新字段 <paramref name="stored"/>；读不到（老配置 / 空值 / 脏值）时
    /// 由两个旧字段反推 —— 这样升级后老用户看到的档位与升级前一模一样。
    /// </summary>
    public static ProgressDetailLevel ParseDetailLevel(
        string? stored, string? legacyContentMode, string? legacyDensity)
        => TryParseDetailLevel(stored)
        ?? FromPair(ParseContentMode(legacyContentMode), ParseDensity(legacyDensity));
}
