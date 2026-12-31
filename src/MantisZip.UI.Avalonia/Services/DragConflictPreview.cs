using System;
using System.Collections.Generic;
using System.Linq;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>拖拽覆盖层的降级档位。</summary>
public enum OverlayTier
{
    Bare,
    Minimal,
    Compact,
    Normal,
}

/// <summary>覆盖层内一个格子的矩形（坐标相对覆盖层窗口）。</summary>
public readonly record struct ZoneRect(int X, int Y, int Width, int Height);

/// <summary>覆盖层几何布局结果。</summary>
public sealed record OverlayLayoutResult(
    OverlayTier Tier,
    bool HorizontalStrip,
    int StripThickness,
    IReadOnlyList<ZoneRect> ZoneRects,
    ZoneRect? SeparatorRect,
    OverlayStripEdge StripEdge);

/// <summary>投放格条带贴着投放面板的哪条边。</summary>
public enum OverlayStripEdge
{
    Top,
    Right,
    Bottom,
    Left,
}

/// <summary>覆盖层一行文字（逐行渲染用）。</summary>
public sealed record OverlayLine(string Text, uint Color, bool IsWarning = false, int IndentLevel = 0);

/// <summary>一层冲突检测结果。</summary>
public sealed record DragConflictResult(IReadOnlyList<string> ConflictedTopLevels)
{
    public bool HasConflict => ConflictedTopLevels.Count > 0;
}

/// <summary>覆盖层主区域一行的文字矩形（坐标相对覆盖层窗口）。</summary>
public sealed record OverlayTextRow(OverlayLine Line, int Left, int Top, int Right, int Bottom);

/// <summary>覆盖层主区域文字块布局结果（字号/行高/整块范围/逐行矩形）。</summary>
public sealed record OverlayTextLayout(
    int FontSize,
    int LineHeight,
    int IndentUnit,
    int BlockLeft,
    int BlockRight,
    IReadOnlyList<OverlayTextRow> Rows);

/// <summary>投放区（一个格子的完整参数）。</summary>
public sealed record OverlayZone(
    string Title,
    bool PreserveFullPath,
    RootDirectoryMode RootMode,
    bool IsAction,
    bool IsDefault,
    bool SameAsDefault = false,
    string? StripRoot = null);

/// <summary>松手时悬停格提交给执行器的不可变选择。</summary>
public sealed record DragDropChoice(
    bool IsAction,
    bool PreserveFullPath,
    RootDirectoryMode RootMode,
    string? StripRoot = null);

/// <summary>屏幕坐标系下的矩形（遮挡避让与投放区定位用）。</summary>
public readonly record struct OverlayRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>目标窗口之上的一个遮挡窗口（Label 用于在覆盖层上标注）。</summary>
public sealed record OverlayOccluder(string Label, OverlayRect Rect);

/// <summary>裁剪到目标窗口范围内的遮挡块。</summary>
public sealed record OverlayBlock(string Label, OverlayRect Rect);

/// <summary>一次稳定定位 + 遮挡避让的结果。</summary>
public sealed record OverlayPlacementResult(
    OverlayRect Placement,
    OverlayTier Tier,
    IReadOnlyList<OverlayBlock> Blocks,
    IReadOnlyList<OverlayRect> Candidates,
    bool ReusedLock);

/// <summary>
/// 稳定定位 + 遮挡避让的纯逻辑（不依赖 Win32，便于单测）：
/// 在目标窗口范围内去掉上层遮挡窗口后枚举所有最大空矩形；
/// 首次按「档位更高 → 面积更大 → 靠上靠左」选取，之后只要原矩形仍是候选就沿用（与光标位置无关）。
/// </summary>
public static class OverlayOcclusion
{
    /// <summary>计算投放区安置结果。occluders 顺序即绘制顺序（越靠后越在上层）。</summary>
    public static OverlayPlacementResult Compute(
        OverlayRect target,
        IReadOnlyList<OverlayOccluder>? occluders = null,
        OverlayRect? locked = null)
    {
        var blocks = new List<OverlayBlock>();
        var rects = new List<OverlayRect>();
        if (occluders != null)
        {
            foreach (var occluder in occluders)
            {
                if (Intersect(occluder.Rect, target) is { } clipped)
                {
                    blocks.Add(new OverlayBlock(occluder.Label, clipped));
                    rects.Add(clipped);
                }
            }
        }

        var candidates = MaximalEmptyRectsCore(target, rects);
        bool reused = false;
        OverlayRect placement;
        if (locked is { } l && candidates.Contains(l))
        {
            placement = l;
            reused = true;
        }
        else
        {
            placement = ChooseStable(candidates) ?? target;
        }

        return new OverlayPlacementResult(
            placement,
            OverlayLayout.GetTier(placement.Width, placement.Height),
            blocks,
            candidates,
            reused);
    }

    /// <summary>两个矩形的交集；无交集返回 null。</summary>
    public static OverlayRect? Intersect(OverlayRect a, OverlayRect b)
    {
        int x1 = Math.Max(a.X, b.X);
        int y1 = Math.Max(a.Y, b.Y);
        int x2 = Math.Min(a.Right, b.Right);
        int y2 = Math.Min(a.Bottom, b.Bottom);
        if (x2 <= x1 || y2 <= y1)
            return null;
        return new OverlayRect(x1, y1, x2 - x1, y2 - y1);
    }

    /// <summary>枚举目标窗口减去所有遮挡后剩下的全部最大空矩形（坐标压缩 + 逐列区间扫描）。</summary>
    public static IReadOnlyList<OverlayRect> MaximalEmptyRects(
        OverlayRect container,
        IReadOnlyList<OverlayRect> occluders)
    {
        if (container.Width <= 0 || container.Height <= 0)
            return Array.Empty<OverlayRect>();

        var clipped = new List<OverlayRect>(occluders.Count);
        foreach (var o in occluders)
        {
            if (Intersect(o, container) is { } c)
                clipped.Add(c);
        }
        return MaximalEmptyRectsCore(container, clipped);
    }

    private static IReadOnlyList<OverlayRect> MaximalEmptyRectsCore(
        OverlayRect container,
        IReadOnlyList<OverlayRect> occluders)
    {
        if (container.Width <= 0 || container.Height <= 0)
            return Array.Empty<OverlayRect>();
        if (occluders.Count == 0)
            return new[] { container };

        var xs = new List<int> { container.X, container.Right };
        var ys = new List<int> { container.Y, container.Bottom };
        foreach (var o in occluders)
        {
            xs.Add(o.X);
            xs.Add(o.Right);
            ys.Add(o.Y);
            ys.Add(o.Bottom);
        }
        xs.Sort();
        ys.Sort();
        xs = Deduplicate(xs);
        ys = Deduplicate(ys);

        int nx = xs.Count - 1;
        int ny = ys.Count - 1;
        if (nx <= 0 || ny <= 0)
            return Array.Empty<OverlayRect>();

        var blocked = new bool[ny, nx];
        for (int cy = 0; cy < ny; cy++)
        {
            double my = (ys[cy] + (double)ys[cy + 1]) / 2.0;
            for (int cx = 0; cx < nx; cx++)
            {
                double mx = (xs[cx] + (double)xs[cx + 1]) / 2.0;
                foreach (var o in occluders)
                {
                    if (mx > o.X && mx < o.Right && my > o.Y && my < o.Bottom)
                    {
                        blocked[cy, cx] = true;
                        break;
                    }
                }
            }
        }

        // 每列的纵向前缀和：O(1) 判断某列在行区间 [y1, y2) 内是否有遮挡。
        var colPrefix = new int[nx, ny + 1];
        for (int cx = 0; cx < nx; cx++)
        {
            for (int cy = 0; cy < ny; cy++)
                colPrefix[cx, cy + 1] = colPrefix[cx, cy] + (blocked[cy, cx] ? 1 : 0);
        }

        bool HasBlocked(int col, int yStart, int yEnd)
            => colPrefix[col, yEnd] - colPrefix[col, yStart] > 0;

        var results = new List<OverlayRect>();
        var freeRow = new bool[ny];
        for (int a = 0; a < nx; a++)
        {
            Array.Fill(freeRow, true);
            for (int b = a; b < nx; b++)
            {
                for (int yy = 0; yy < ny; yy++)
                {
                    if (blocked[yy, b])
                        freeRow[yy] = false;
                }

                int y = 0;
                while (y < ny)
                {
                    while (y < ny && !freeRow[y])
                        y++;
                    if (y >= ny)
                        break;
                    int start = y;
                    while (y < ny && freeRow[y])
                        y++;
                    int end = y; // exclusive

                    // 纵向已由 freeRow 的连通段保证最大；左右若还能整段扩展则不是最大空矩形。
                    if (a > 0 && !HasBlocked(a - 1, start, end))
                        continue;
                    if (b < nx - 1 && !HasBlocked(b + 1, start, end))
                        continue;

                    results.Add(new OverlayRect(
                        xs[a], ys[start],
                        xs[b + 1] - xs[a],
                        ys[end] - ys[start]));
                }
            }
        }
        return results;
    }

    private static List<int> Deduplicate(List<int> sorted)
    {
        var result = new List<int>(sorted.Count);
        foreach (var v in sorted)
        {
            if (result.Count == 0 || result[result.Count - 1] != v)
                result.Add(v);
        }
        return result;
    }

    /// <summary>按「档位更高 → 面积更大 → y 更小 → x 更小」选一个候选，确定性且不看光标。</summary>
    public static OverlayRect? ChooseStable(IReadOnlyList<OverlayRect> candidates)
    {
        if (candidates == null || candidates.Count == 0)
            return null;
        var best = candidates[0];
        for (int i = 1; i < candidates.Count; i++)
        {
            if (CompareCandidate(candidates[i], best) < 0)
                best = candidates[i];
        }
        return best;
    }

    private static int CompareCandidate(OverlayRect a, OverlayRect b)
    {
        int rankA = (int)OverlayLayout.GetTier(a.Width, a.Height);
        int rankB = (int)OverlayLayout.GetTier(b.Width, b.Height);
        if (rankA != rankB)
            return rankB.CompareTo(rankA);

        long areaA = (long)a.Width * a.Height;
        long areaB = (long)b.Width * b.Height;
        if (areaA != areaB)
            return areaB.CompareTo(areaA);
        if (a.Y != b.Y)
            return a.Y.CompareTo(b.Y);
        return a.X.CompareTo(b.X);
    }
}

/// <summary>一层冲突预览的纯逻辑（不依赖 Win32，便于单测）。</summary>
public static class DragConflictPreview
{
    /// <summary>
    /// 计算给定参数下，这批条目落到目标目录的顶层项名称集合（去重、排序）。
    /// 走 <see cref="ExtractPathResolver.ResolveAll"/> 取相对路径首段。
    /// </summary>
    public static IReadOnlyList<string> ResolveTopLevels(
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        bool preserveFullPath,
        RootDirectoryMode rootMode,
        string archivePath,
        string? overrideStripRoot = null)
    {
        var infos = ResolveTopLevelInfos(
            expanded, currentFolder, preserveFullPath, rootMode, archivePath, overrideStripRoot);
        return infos.Select(i => i.Name).ToList();
    }

    /// <summary>
    /// 同 <see cref="ResolveTopLevels"/>，额外带「是否目录」标记（用于树渲染）。
    /// </summary>
    public static IReadOnlyList<(string Name, bool IsDirectory)> ResolveTopLevelInfos(
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        bool preserveFullPath,
        RootDirectoryMode rootMode,
        string archivePath,
        string? overrideStripRoot = null)
    {
        if (expanded.Count == 0)
            return Array.Empty<(string, bool)>();

        var (stripRoot, addRoot) = ExtractRootPlan.Resolve(rootMode, expanded, archivePath, overrideStripRoot);
        var resolved = ExtractPathResolver.ResolveAll(expanded, currentFolder, preserveFullPath, stripRoot, addRoot);

        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in resolved.Values)
        {
            var firstSlash = rel.IndexOf('/');
            if (firstSlash < 0)
            {
                if (!string.IsNullOrEmpty(rel) && !names.ContainsKey(rel))
                    names[rel] = rel;
                continue;
            }

            var top = rel.Substring(0, firstSlash);
            if (top.Length == 0)
                continue;
            dirs.Add(top);
            if (!names.ContainsKey(top))
                names[top] = top;
        }

        return names.Keys
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Select(k => (names[k], dirs.Contains(k)))
            .ToList();
    }

    /// <summary>
    /// 计算某个顶层根目录下的第二层项名称（用于 AlwaysWrap 单顶层撞上时补子计数）。
    /// </summary>
    public static IReadOnlyList<(string Name, bool IsDirectory)> ResolveSecondLevelInfos(
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        bool preserveFullPath,
        RootDirectoryMode rootMode,
        string archivePath,
        string rootName,
        string? overrideStripRoot = null)
    {
        if (expanded.Count == 0)
            return Array.Empty<(string, bool)>();

        var (stripRoot, addRoot) = ExtractRootPlan.Resolve(rootMode, expanded, archivePath, overrideStripRoot);
        var resolved = ExtractPathResolver.ResolveAll(expanded, currentFolder, preserveFullPath, stripRoot, addRoot);

        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string prefix = rootName + "/";
        foreach (var rel in resolved.Values)
        {
            if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var rest = rel.Substring(prefix.Length);
            if (rest.Length == 0)
                continue;
            var slash = rest.IndexOf('/');
            if (slash < 0)
            {
                if (!names.ContainsKey(rest))
                    names[rest] = rest;
                continue;
            }
            var child = rest.Substring(0, slash);
            if (child.Length == 0)
                continue;
            dirs.Add(child);
            if (!names.ContainsKey(child))
                names[child] = child;
        }

        return names.Keys
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Select(k => (names[k], dirs.Contains(k)))
            .ToList();
    }

    /// <summary>
    /// 一层冲突判定：顶层项名与目标目录已有名称逐一比较（忽略大小写，由调用方 HashSet 保证）。
    /// 顶层项全不存在 ⇒ 无冲突；存在的顶层项 ⇒ 冲突。
    /// </summary>
    public static DragConflictResult Compare(
        IReadOnlyList<string> topLevels,
        IReadOnlySet<string> existingEntries)
    {
        if (topLevels.Count == 0 || existingEntries.Count == 0)
            return new DragConflictResult(Array.Empty<string>());

        var conflicted = new List<string>();
        foreach (var name in topLevels)
        {
            if (existingEntries.Contains(name))
                conflicted.Add(name);
        }
        return new DragConflictResult(conflicted);
    }

    /// <summary>两个顶层项集合是否完全相同（忽略大小写）。</summary>
    public static bool AreSameTopLevelSet(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count) return false;
        var set = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
        foreach (var item in b)
            if (!set.Contains(item)) return false;
        return true;
    }
}

/// <summary>
/// 覆盖层几何布局（长宽比、三档降级、条带与格子矩形）。纯函数，便于单测。
/// </summary>
public static class OverlayLayout
{
    public const double HorizontalRatioThreshold = 1.75;
    public const int NormalMinWidth = 480;
    public const int NormalMinHeight = 360;
    public const int CompactMinWidth = 320;
    public const int CompactMinHeight = 240;
    public const int MinimalMinWidth = 160;
    public const int MinimalMinHeight = 80;
    public const int SeparatorThickness = 2;

    // 常规档文字块（按最长一行紧致定宽 + 整块居中）的几何常量，与原型
    // docs/prototypes/drag-overlay-centered-regular.html 保持一致。
    public const int TextBlockMinWidth = 120;
    public const int TextBlockSidePad = 12;
    public const int TextBlockMaxWidth = 900;
    public const int TextRowRightPad = 6;
    public const int TextBlockWidthSafety = 2;
    public const int NormalTextMinFontSize = 16;
    public const int NormalTextMaxFontSize = 28;

    public static OverlayTier GetTier(int width, int height)
    {
        if (width >= NormalMinWidth && height >= NormalMinHeight)
            return OverlayTier.Normal;
        if (width >= CompactMinWidth && height >= CompactMinHeight)
            return OverlayTier.Compact;
        if (width >= MinimalMinWidth && height >= MinimalMinHeight)
            return OverlayTier.Minimal;
        return OverlayTier.Bare;
    }

    /// <summary>
    /// 主区域字号：常规档按 min(w,h) 自适应（16~28，20px 基准 / 600px），紧凑档固定 12，
    /// 极小档沿用旧版按尺寸分档。
    /// </summary>
    public static int GetMainFontSize(OverlayTier tier, int width, int height) => tier switch
    {
        OverlayTier.Normal => Math.Clamp(
            (int)Math.Round(20.0 * Math.Min(width, height) / 600.0, MidpointRounding.AwayFromZero),
            NormalTextMinFontSize, NormalTextMaxFontSize),
        OverlayTier.Compact => 12,
        _ => Math.Min(width, height) switch
        {
            >= 500 => 36,
            >= 350 => 28,
            >= 250 => 24,
            >= 180 => 20,
            _ => 16
        }
    };

    /// <summary>
    /// 主区域行布局。常规档：整块按最长一行紧致定宽、整块水平/垂直居中、行内左对齐（树形缩进正确）；
    /// 紧凑/极小档保持旧版左上角左对齐。文字宽度由 <paramref name="measureTextWidth"/> 实测，
    /// 未提供时退化为字符数估算。
    /// </summary>
    public static OverlayTextLayout ComputeMainText(
        OverlayTier tier,
        int width,
        int height,
        int mainLeft,
        int mainRight,
        int mainTop,
        int mainBottom,
        IReadOnlyList<OverlayLine> lines,
        Func<string, int>? measureTextWidth = null)
    {
        int fontSize = GetMainFontSize(tier, width, height);
        int lineHeight = (int)Math.Round(fontSize * 1.5, MidpointRounding.AwayFromZero);
        int indentUnit = tier == OverlayTier.Normal
            ? (int)Math.Round(fontSize * 0.8, MidpointRounding.AwayFromZero)
            : 16;

        var rows = new List<OverlayTextRow>();
        if (tier != OverlayTier.Normal)
        {
            int textLeft = mainLeft + 8;
            int textRight = Math.Max(textLeft + 1, mainRight - 8);
            int yLine = mainTop + 4;
            foreach (var line in lines)
            {
                if (yLine + lineHeight > mainBottom + 4)
                    break;
                int indent = line.IndentLevel * indentUnit;
                rows.Add(new OverlayTextRow(line, textLeft + indent, yLine, textRight, yLine + lineHeight));
                yLine += lineHeight;
            }
            return new OverlayTextLayout(fontSize, lineHeight, indentUnit,
                mainLeft + 2, Math.Max(mainLeft + 3, mainRight - 2), rows);
        }

        int measure(string s) => measureTextWidth != null
            ? measureTextWidth(s)
            : (int)Math.Ceiling(s.Length * fontSize * 0.62);

        int mainW = Math.Max(0, mainRight - mainLeft);
        int mainH = Math.Max(0, mainBottom - mainTop);
        int maxRowsByHeight = Math.Max(1, (int)Math.Floor((mainH - 8) / (double)lineHeight));
        int shownCount = Math.Min(lines.Count, maxRowsByHeight);

        int maxAllowedW = Math.Max(TextBlockMinWidth, Math.Min(mainW - TextBlockSidePad * 2, TextBlockMaxWidth));
        double naturalW = 0;
        for (int i = 0; i < shownCount; i++)
        {
            var line = lines[i];
            double needed = line.IndentLevel * indentUnit + measure(line.Text) + TextRowRightPad + TextBlockWidthSafety;
            if (needed > naturalW) naturalW = needed;
        }
        int colW = Math.Max(TextBlockMinWidth, Math.Min((int)Math.Ceiling(naturalW), maxAllowedW));
        int colX = mainLeft + (int)Math.Floor((mainW - colW) / 2.0 + 0.5);
        int blockH = shownCount * lineHeight;
        int blockTop = mainTop + Math.Max(0, (int)Math.Floor((mainH - blockH) / 2.0));
        int blockRight = colX + colW;
        for (int i = 0; i < shownCount; i++)
        {
            var line = lines[i];
            int top = blockTop + i * lineHeight;
            int indent = line.IndentLevel * indentUnit;
            rows.Add(new OverlayTextRow(line, colX + indent, top,
                Math.Max(colX + indent + 1, blockRight - TextRowRightPad), top + lineHeight));
        }
        return new OverlayTextLayout(fontSize, lineHeight, indentUnit, colX, blockRight, rows);
    }

    /// <summary>
    /// 计算条带与格子矩形。<paramref name="zoneCount"/> 为要显示的格子数，
    /// <paramref name="hasAction"/> 表示最后一个格子是「打开解压窗口」（固定占 1/3 并带分隔线）。
    /// </summary>
    public static OverlayLayoutResult Compute(int width, int height, int zoneCount, bool hasAction)
        => Compute(width, height, zoneCount, hasAction, stripEdge: null);

    /// <summary>
    /// 计算条带与格子矩形。条带默认贴下边（横向）或右边（纵向）；
    /// 传入 <paramref name="stripEdge"/> 时按指定边放置（方向必须与当前横向/纵向一致，否则回退默认边）。
    /// </summary>
    public static OverlayLayoutResult Compute(
        int width,
        int height,
        int zoneCount,
        bool hasAction,
        OverlayStripEdge? stripEdge)
    {
        var tier = GetTier(width, height);
        if (tier == OverlayTier.Bare || width <= 0 || height <= 0 || zoneCount <= 0)
            return new OverlayLayoutResult(tier, true, 0, Array.Empty<ZoneRect>(), null, OverlayStripEdge.Bottom);

        bool horizontal = height > 0 && (double)width / height >= HorizontalRatioThreshold;
        var edge = stripEdge ?? (horizontal ? OverlayStripEdge.Bottom : OverlayStripEdge.Right);
        if (horizontal
            ? edge is not (OverlayStripEdge.Top or OverlayStripEdge.Bottom)
            : edge is not (OverlayStripEdge.Left or OverlayStripEdge.Right))
        {
            edge = horizontal ? OverlayStripEdge.Bottom : OverlayStripEdge.Right;
        }
        int stripThickness = horizontal
            ? Math.Max(64, (int)(height * 0.08))
            : Math.Max(150, (int)(width * 0.12));

        if (horizontal)
            stripThickness = Math.Min(stripThickness, height);
        else
            stripThickness = Math.Min(stripThickness, width);

        int total = horizontal ? width : height;
        bool action = hasAction && zoneCount >= 2;
        int actionCount = action ? 1 : 0;
        int paramCount = Math.Max(0, zoneCount - actionCount);

        // 各格在条带方向上的长度（含分隔线占位）
        var lengths = new int[zoneCount];
        int separator = action && paramCount > 0 ? SeparatorThickness : 0;
        int available = Math.Max(0, total - separator);
        int actionLength = action ? available / 3 : 0;
        int paramArea = Math.Max(0, available - actionLength);
        if (paramCount > 0)
        {
            if (paramCount == 1)
            {
                lengths[0] = paramArea;
            }
            else
            {
                // 2 格（纯参数区）平分；3 格及以上（含带动作格的参数区）第 1 格占 40%，其余平分。
                int first = paramCount == 2 && !action
                    ? paramArea / 2
                    : (int)(paramArea * 0.4);
                lengths[0] = first;
                int rest = Math.Max(0, paramArea - first);
                int restCount = paramCount - 1;
                int each = restCount > 0 ? rest / restCount : 0;
                for (int i = 1; i < paramCount; i++)
                    lengths[i] = each;
                // 余数补到最后一格，保证总宽精确
                if (restCount > 0)
                    lengths[paramCount - 1] += rest - each * restCount;
            }
        }
        if (action)
            lengths[zoneCount - 1] = actionLength;

        var rects = new List<ZoneRect>(zoneCount);
        ZoneRect? separatorRect = null;
        int offset = horizontal ? 0 : 0;
        int stripStart = horizontal
            ? (edge == OverlayStripEdge.Top ? 0 : height - stripThickness)
            : (edge == OverlayStripEdge.Left ? 0 : width - stripThickness);
        for (int i = 0; i < zoneCount; i++)
        {
            if (horizontal)
            {
                int x = offset;
                int y = stripStart;
                rects.Add(new ZoneRect(x, y, lengths[i], stripThickness));
                offset += lengths[i];
                if (action && i == paramCount - 1)
                {
                    separatorRect = new ZoneRect(offset, y, separator, stripThickness);
                    offset += separator;
                }
            }
            else
            {
                int x = stripStart;
                int y = offset;
                rects.Add(new ZoneRect(x, y, stripThickness, lengths[i]));
                offset += lengths[i];
                if (action && i == paramCount - 1)
                {
                    separatorRect = new ZoneRect(x, offset, stripThickness, separator);
                    offset += separator;
                }
            }
        }

        return new OverlayLayoutResult(tier, horizontal, stripThickness, rects, separatorRect, edge);
    }

    /// <summary>
    /// 按「较长的一对边 → 到目标窗口中心更远 → 到鼠标进入位置更远 → 上/右」选条带贴边。
    /// 先按既有 1.75 阈值决定横向（上/下）还是纵向（左/右），不改变方向判定。
    /// </summary>
    public static OverlayStripEdge ChooseStripEdge(
        OverlayRect placement,
        OverlayRect targetWindow,
        int entryX,
        int entryY)
    {
        bool horizontal = placement.Height > 0
            && (double)placement.Width / placement.Height >= HorizontalRatioThreshold;
        double centerX = targetWindow.X + targetWindow.Width / 2.0;
        double centerY = targetWindow.Y + targetWindow.Height / 2.0;
        if (horizontal)
        {
            double topCenterDistance = Math.Abs(placement.Y - centerY);
            double bottomCenterDistance = Math.Abs(placement.Bottom - centerY);
            if (topCenterDistance != bottomCenterDistance)
                return topCenterDistance > bottomCenterDistance ? OverlayStripEdge.Top : OverlayStripEdge.Bottom;

            double topEntryDistance = Math.Abs(placement.Y - entryY);
            double bottomEntryDistance = Math.Abs(placement.Bottom - entryY);
            if (topEntryDistance != bottomEntryDistance)
                return topEntryDistance > bottomEntryDistance ? OverlayStripEdge.Top : OverlayStripEdge.Bottom;

            return OverlayStripEdge.Top;
        }
        else
        {
            double leftCenterDistance = Math.Abs(placement.X - centerX);
            double rightCenterDistance = Math.Abs(placement.Right - centerX);
            if (leftCenterDistance != rightCenterDistance)
                return leftCenterDistance > rightCenterDistance ? OverlayStripEdge.Left : OverlayStripEdge.Right;

            double leftEntryDistance = Math.Abs(placement.X - entryX);
            double rightEntryDistance = Math.Abs(placement.Right - entryX);
            if (leftEntryDistance != rightEntryDistance)
                return leftEntryDistance > rightEntryDistance ? OverlayStripEdge.Left : OverlayStripEdge.Right;

            return OverlayStripEdge.Right;
        }
    }
}

/// <summary>按设置默认值与当前浏览层构建投放区清单。</summary>
public static class DragZoneCatalog
{
    /// <summary>
    /// 按设置默认值构建投放区：保留完整路径 / 扁平解压 /（单目录拖拽时）去根 / 始终加根 / 打开解压窗口…。
    /// <paramref name="currentFolder"/> 为空时去掉「扁平解压」格；
    /// <paramref name="selectedItems"/> 恰好是单个目录且展开后有条目时，追加「去根」格
    /// （<see cref="OverlayZone.StripRoot"/> = 该目录在包内的完整路径，剥掉它自己这一层）；
    /// 与默认参数顶层项集合相同的格标记 SameAsDefault（不隐藏）。
    /// </summary>
    public static IReadOnlyList<OverlayZone> Build(
        bool defaultPreserveFullPath,
        RootDirectoryMode defaultRootMode,
        string currentFolder,
        IReadOnlyList<ArchiveItem> expanded,
        string archivePath,
        IReadOnlyList<ArchiveItem>? selectedItems = null)
    {
        var defaultTop = DragConflictPreview.ResolveTopLevels(
            expanded, currentFolder, defaultPreserveFullPath, defaultRootMode, archivePath);

        // 「保留完整路径」与「扁平解压」都固定 TopLevelRootMode=Original：
        // 它们只表达是否裁剪当前浏览目录前缀，不跟随设置里的默认根策略，
        // 否则同一格的实际落点会随默认根策略变化，格名与结果不符。
        var zones = new List<OverlayZone>
        {
            MakeZone(LocalizationManager.T("Settings_Extract_PreserveFullPath"),
                preserveFullPath: true, rootMode: RootDirectoryMode.Original,
                isDefault: defaultPreserveFullPath && defaultRootMode == RootDirectoryMode.Original,
                defaultTop, expanded, currentFolder, archivePath),
        };

        if (!string.IsNullOrEmpty(currentFolder))
        {
            zones.Add(MakeZone(LocalizationManager.T("DragZone_Flat"),
                preserveFullPath: false, rootMode: RootDirectoryMode.Original,
                isDefault: !defaultPreserveFullPath && defaultRootMode == RootDirectoryMode.Original,
                defaultTop, expanded, currentFolder, archivePath));
        }

        // 「去根」只对「选中项恰为一个目录」出现：剥掉的是正在拖的这个目录自身这一层，
        // 与设置项/默认根策略无关（即使浏览在深层目录里也一样生效）。
        var stripRoot = SingleSelectedDirectoryRoot(selectedItems);
        if (stripRoot != null && expanded.Count > 0)
        {
            zones.Add(MakeZone(LocalizationManager.T("DragZone_StripRoot"),
                preserveFullPath: defaultPreserveFullPath,
                rootMode: RootDirectoryMode.Original,
                isDefault: false,
                defaultTop, expanded, currentFolder, archivePath,
                overrideStripRoot: stripRoot));
        }

        zones.Add(MakeZone(LocalizationManager.T("DragZone_AlwaysWrap"),
            preserveFullPath: defaultPreserveFullPath, rootMode: RootDirectoryMode.AlwaysWrap,
            isDefault: defaultRootMode == RootDirectoryMode.AlwaysWrap,
            defaultTop, expanded, currentFolder, archivePath));

        zones.Add(new OverlayZone(
            LocalizationManager.T("DragZone_OpenDialog"),
            defaultPreserveFullPath,
            defaultRootMode,
            IsAction: true,
            IsDefault: false));

        return zones;
    }

    /// <summary>
    /// 选中项恰为一个目录时返回它在包内的规范化路径（要剥的根）；多选、选文件或路径为空返回 null。
    /// 投放区「去根」格、解压设置窗的「去根（路径）」档、右键「解压选中项到」三处共用本判据。
    /// </summary>
    public static string? SingleSelectedDirectoryRoot(IReadOnlyList<ArchiveItem>? selectedItems)
    {
        if (selectedItems is not { Count: 1 } || !selectedItems[0].IsDirectory)
            return null;
        var fullPath = selectedItems[0].FullPath;
        if (string.IsNullOrWhiteSpace(fullPath))
            return null;
        var normalized = ArchivePath.Normalize(fullPath).Trim('/');
        return normalized.Length > 0 ? normalized : null;
    }

    private static OverlayZone MakeZone(
        string title,
        bool preserveFullPath,
        RootDirectoryMode rootMode,
        bool isDefault,
        IReadOnlyList<string> defaultTop,
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        string archivePath,
        string? overrideStripRoot = null)
    {
        var top = DragConflictPreview.ResolveTopLevels(
            expanded, currentFolder, preserveFullPath, rootMode, archivePath, overrideStripRoot);
        bool same = !isDefault && DragConflictPreview.AreSameTopLevelSet(defaultTop, top);
        return new OverlayZone(title, preserveFullPath, rootMode, IsAction: false, IsDefault: isDefault,
            SameAsDefault: same, StripRoot: overrideStripRoot);
    }

    /// <summary>极小档显示：「默认」+（单目录选中时的「去根」）+「打开解压窗口…」。</summary>
    public static IReadOnlyList<OverlayZone> BuildMinimal(
        IReadOnlyList<OverlayZone> zones,
        bool defaultPreserveFullPath,
        RootDirectoryMode defaultRootMode)
    {
        var action = zones.FirstOrDefault(z => z.IsAction)
            ?? new OverlayZone(LocalizationManager.T("DragZone_OpenDialog"),
                defaultPreserveFullPath, defaultRootMode, IsAction: true, IsDefault: false);

        var def = new OverlayZone(
            LocalizationManager.T("DragZone_Default"),
            defaultPreserveFullPath,
            defaultRootMode,
            IsAction: false,
            IsDefault: true);

        var strip = zones.FirstOrDefault(z => !z.IsAction && z.StripRoot != null);
        return strip is null ? new[] { def, action } : new[] { def, strip, action };
    }
}
