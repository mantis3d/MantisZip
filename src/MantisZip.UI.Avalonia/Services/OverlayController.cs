using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// Controls an existing overlay window (Avalonia Window) via Win32 API from a background thread.
/// The window itself is created by Avalonia on the UI thread; this class only does cross-thread
/// operations: UpdateLayeredWindow (position + size + content in one atomic call).
/// 主从式覆盖层：主区域 = 目标目录 + 预览树（逐行渲染），条带 = 参数格 + 动作格。
/// </summary>
internal class OverlayController : IDisposable
{
    private const uint ColorWhite = 0x00FFFFFF;
    private const uint ColorMuted = 0x00B0B0B0;
    private const uint ColorWarning = 0x0020E0FF;
    private const uint ColorDark = 0x00101010;

    private nint _hwnd;
    private readonly nint _mainHwnd;
    private Thread? _trackingThread;
    private CancellationTokenSource? _cts;
    private readonly ManualResetEvent _stopped = new(false);

    // Tracking state
    private uint _currentColor = 0x00808080; // BGR gray (default for no target)
    private DropTargetDetector.DropTargetStatus _currentStatus;
    private bool _isOwnApp;
    private readonly object _stateLock = new();

    // 投放区内容（拖拽开始前一次传入）
    private IReadOnlyList<OverlayZone> _zones = Array.Empty<OverlayZone>();
    private IReadOnlyList<ArchiveItem> _expanded = Array.Empty<ArchiveItem>();
    private string _currentFolder = "";
    private string _archivePath = "";
    private bool _defaultPreserveFullPath;
    private RootDirectoryMode _defaultRootMode;

    // 当前悬停格
    private int _hoveredZoneIndex = -1;
    private DragDropChoice? _hoveredChoice;

    // 落点目录枚举快照（后台线程写、跟踪线程读）
    private volatile TargetSnapshot? _snapshot;
    private string? _candidateDir;
    private long _candidateSince;
    private int _enumerateVersion;
    private string? _enumerationInFlightDir;
    private int _tick;

    private sealed record TargetSnapshot(
        string Dir,
        IReadOnlySet<string> ExistingNames,
        IReadOnlyDictionary<string, IReadOnlySet<string>> ChildNames);

    private sealed record ZoneCell(string Title, string? Detail, bool Enabled, bool IsAction);

    private sealed record PaintModel(
        OverlayLayoutResult Layout,
        IReadOnlyList<OverlayLine> Lines,
        IReadOnlyList<ZoneCell> Cells,
        int HoveredCellIndex);

    private readonly record struct TextRegion(int X, int Y, int Width, int Height);

    public OverlayController(nint hwnd, nint mainHwnd)
    {
        _hwnd = hwnd;
        _mainHwnd = mainHwnd;
    }

    /// <summary>当前目标检测状态（跟踪线程写、拖拽线程读，加锁安全）。</summary>
    public DropTargetDetector.DropTargetStatus CurrentStatus
    {
        get { lock (_stateLock) return _currentStatus; }
    }

    /// <summary>当前是否悬停在自己应用窗口上（对应深灰状态）。</summary>
    public bool IsOverOwnWindow
    {
        get { lock (_stateLock) return _isOwnApp; }
    }

    /// <summary>松手时悬停格的选择（无悬停 = null，沿用设置默认）。</summary>
    public DragDropChoice? HoveredChoice
    {
        get { lock (_stateLock) return _hoveredChoice; }
    }

    /// <summary>
    /// 拖拽开始前一次传入投放区清单与展开后的条目；后续切格只在内存里重算，不读压缩包。
    /// </summary>
    public void SetContent(
        IReadOnlyList<OverlayZone> zones,
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        string archivePath,
        bool defaultPreserveFullPath,
        RootDirectoryMode defaultRootMode)
    {
        lock (_stateLock)
        {
            _zones = zones;
            _expanded = expanded;
            _currentFolder = currentFolder ?? "";
            _archivePath = archivePath ?? "";
            _defaultPreserveFullPath = defaultPreserveFullPath;
            _defaultRootMode = defaultRootMode;
            _hoveredChoice = null;
            _hoveredZoneIndex = -1;
        }
        // 强制重新按新内容去抖枚举
        _candidateDir = null;
        _snapshot = null;
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();

        _trackingThread = new Thread(RunTrackingLoop)
        {
            Name = "OverlayTracking",
            IsBackground = true
        };
        _trackingThread.Start();
    }

    public void Stop()
    {
        _cts?.Cancel();
        if (!_stopped.WaitOne(TimeSpan.FromMilliseconds(200)))
        {
            Debug.WriteLine("[Overlay] Thread still running (non-blocking exit)");
        }
        _cts?.Dispose();
        _cts = null;
        _hwnd = nint.Zero;
    }

    public void Dispose() => Stop();

    private void RunTrackingLoop()
    {
        App.DebugLog("[Overlay] Tracking thread started");

        try
        {
            while (!_cts!.IsCancellationRequested)
            {
                try
                {
                    UpdatePosition();
                }
                catch (Exception ex)
                {
                    App.DebugLog($"[Overlay] UpdatePosition CRASHED: {ex.GetType().Name}: {ex.Message}");
                }
                Thread.Sleep(100);
            }
        }
        catch (ThreadAbortException) { }
        catch (Exception ex)
        {
            App.DebugLog($"[Overlay] RunTrackingLoop CRASHED: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _stopped.Set();
        }
    }

    private void UpdatePosition()
    {
        if (_hwnd == nint.Zero)
        {
            App.DebugLog("[Overlay] _hwnd is zero, skipping");
            return;
        }

        // Find window under cursor
        var target = NativeMethods.GetWindowUnderCursor();
        // If no window under cursor or our overlay, skip this frame
        // (don't fall back to _lastTargetHwnd — that causes position oscillation)
        if (target == nint.Zero || target == _hwnd)
        {
            return;
        }

        // Get target bounds (from root window, not just the child under cursor)
        var rootTarget = NativeMethods.GetAncestor(target, 2); // GA_ROOT = 2
        if (rootTarget != nint.Zero)
        {
            if (!NativeMethods.GetWindowRect(rootTarget, out var rootRect))
                rootTarget = nint.Zero;
            else
                target = rootTarget;
        }

        if (!NativeMethods.GetWindowRect(target, out var rect))
        {
            return;
        }

        // Clip to virtual screen bounds so overlay isn't placed off-screen
        var screenRect = NativeMethods.GetVirtualScreenRect();
        if (NativeMethods.IntersectRect(out var clippedRect, ref rect, ref screenRect))
        {
            rect = clippedRect;
        }

        // Lightweight status check
        var (status, className, displayPath) = ClassifyWindow(target);

        // Detect own app via HWND comparison (reliable — class name heuristic misidentifies
        // other Avalonia apps as MantisZip since all Avalonia windows share "Avalonia-" prefix)
        bool isOwnApp = _mainHwnd != nint.Zero && target == _mainHwnd;

        // Update color
        uint color;
        lock (_stateLock)
        {
            _currentStatus = status;
            _isOwnApp = isOwnApp;
            if (isOwnApp)
            {
                _currentColor = 0x00333333; // Dark gray for own window
            }
            else
            {
                _currentColor = status switch
                {
                    DropTargetDetector.DropTargetStatus.Success => 0x006BD46B, // Brighter green
                    DropTargetDetector.DropTargetStatus.Warning => 0x004336F4, // Red
                    _ => 0x0000D7FF, // Warm gold
                };
            }
            color = _currentColor;
        }

        // Position + opacity
        var w = rect.Right - rect.Left;
        var h = rect.Bottom - rect.Top;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        // Position + opacity — window was started fully transparent in MainWindow
        // via SetLayeredWindowAttributes, so SetWindowPos resize is invisible.
        const uint swpFlags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW;
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST,
            rect.Left, rect.Top, w, h, swpFlags);

        // Compute breathing alpha: sine wave between 40 and 120 over ~2s (20 ticks)
        double breath = 80 + 40 * Math.Sin(_tick * Math.PI / 10);
        byte breathAlpha = (byte)Math.Clamp(breath, 40, 120);

        try
        {
            RenderFrame(rect, w, h, breathAlpha, color, status, isOwnApp, displayPath);
        }
        catch (Exception ex)
        {
            App.DebugLog($"[Overlay] RenderFrame CRASHED: {ex.GetType().Name}: {ex.Message}");
        }

        _tick++;
    }

    private void RenderFrame(NativeMethods.RECT rect, int w, int h, byte breathAlpha, uint color,
        DropTargetDetector.DropTargetStatus status, bool isOwnApp, string displayPath)
    {
        IReadOnlyList<OverlayZone> zones;
        IReadOnlyList<ArchiveItem> expanded;
        string currentFolder;
        string archivePath;
        bool defaultPreserve;
        RootDirectoryMode defaultRoot;
        lock (_stateLock)
        {
            zones = _zones;
            expanded = _expanded;
            currentFolder = _currentFolder;
            archivePath = _archivePath;
            defaultPreserve = _defaultPreserveFullPath;
            defaultRoot = _defaultRootMode;
        }

        bool targetValid = status == DropTargetDetector.DropTargetStatus.Success
                           && !isOwnApp
                           && !string.IsNullOrEmpty(displayPath);

        // ── 落点变化：去抖 150ms 后在后台线程枚举一次目录 ──
        string? validDir = targetValid ? displayPath : null;
        if (!string.Equals(validDir, _candidateDir, StringComparison.OrdinalIgnoreCase))
        {
            _candidateDir = validDir;
            _candidateSince = Environment.TickCount64;
            var old = _snapshot;
            if (old != null && !string.Equals(old.Dir, validDir, StringComparison.OrdinalIgnoreCase))
                _snapshot = null;
        }
        long now = Environment.TickCount64;
        var snap = _snapshot;
        bool inFlight;
        lock (_stateLock)
        {
            inFlight = validDir != null
                       && string.Equals(_enumerationInFlightDir, validDir, StringComparison.OrdinalIgnoreCase);
        }
        if (validDir != null
            && now - _candidateSince >= 150
            && (snap == null || !string.Equals(snap.Dir, validDir, StringComparison.OrdinalIgnoreCase))
            && !inFlight)
        {
            StartEnumeration(validDir, zones, expanded, currentFolder, archivePath);
        }

        // ── 布局与悬停格 ──
        var tier = OverlayLayout.GetTier(w, h);
        IReadOnlyList<OverlayZone> displayZones = tier == OverlayTier.Minimal
            ? DragZoneCatalog.BuildMinimal(zones, defaultPreserve, defaultRoot)
            : zones.Take(5).ToList();
        bool hasAction = displayZones.Count > 0 && displayZones[displayZones.Count - 1].IsAction;
        var layout = OverlayLayout.Compute(w, h, displayZones.Count, hasAction);

        int hovered = -1;
        if (displayZones.Count > 0 && NativeMethods.GetCursorPos(out var cursor))
        {
            int relX = cursor.X - rect.Left;
            int relY = cursor.Y - rect.Top;
            for (int i = 0; i < layout.ZoneRects.Count; i++)
            {
                var r = layout.ZoneRects[i];
                if (relX >= r.X && relX < r.X + r.Width && relY >= r.Y && relY < r.Y + r.Height)
                {
                    if (IsZoneSelectable(displayZones[i], targetValid))
                        hovered = i;
                    break;
                }
            }
        }

        OverlayZone? hoveredZone = hovered >= 0 ? displayZones[hovered] : null;
        DragDropChoice? choice = hoveredZone == null
            ? null
            : new DragDropChoice(hoveredZone.IsAction, hoveredZone.PreserveFullPath, hoveredZone.RootMode);
        lock (_stateLock)
        {
            _hoveredZoneIndex = hovered;
            _hoveredChoice = choice;
        }

        // ── 主区域行 ──
        string pathLine = targetValid
            ? NormalizeLine(LocalizationManager.T("DragOverlay_TargetPath", AbbreviatePath(displayPath)))
            : isOwnApp
                ? LocalizationManager.T("DragOverlay_OwnWindow")
                : status == DropTargetDetector.DropTargetStatus.Warning
                    ? NormalizeLine(displayPath)
                    : LocalizationManager.T("DragOverlay_DragToFolder");

        bool actionHovered = hoveredZone is { IsAction: true };
        var mainLines = new List<OverlayLine>();
        if (tier == OverlayTier.Minimal)
        {
            if (actionHovered)
                mainLines.Add(new OverlayLine(LocalizationManager.T("DragZone_OpenDialogHint"), ColorWhite));
            else
                mainLines.Add(new OverlayLine(pathLine, targetValid ? ColorWhite : ColorWarning));
        }
        else if (actionHovered)
        {
            mainLines.Add(new OverlayLine(LocalizationManager.T("DragZone_OpenDialogHint"), ColorWhite));
        }
        else
        {
            mainLines.Add(new OverlayLine(pathLine, targetValid ? ColorWhite : ColorWarning));
            AppendTreeLines(mainLines, tier, targetValid, hoveredZone, defaultPreserve, defaultRoot,
                displayPath, snap, expanded, currentFolder, archivePath);
        }

        // ── 条带格子 ──
        var cells = BuildCells(displayZones, tier, targetValid, displayPath,
            expanded, currentFolder, archivePath);

        var model = new PaintModel(layout, mainLines, cells, hovered);
        OverlayRender(_hwnd, color, rect.Left, rect.Top, w, h, breathAlpha, model);
    }

    private static bool IsZoneSelectable(OverlayZone zone, bool targetValid)
        => zone.IsAction || targetValid;

    private static void AppendTreeLines(
        List<OverlayLine> lines,
        OverlayTier tier,
        bool targetValid,
        OverlayZone? zone,
        bool defaultPreserve,
        RootDirectoryMode defaultRoot,
        string displayPath,
        TargetSnapshot? snap,
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        string archivePath)
    {
        if (!targetValid)
            return;

        bool snapReady = snap != null && string.Equals(snap.Dir, displayPath, StringComparison.OrdinalIgnoreCase);
        if (!snapReady)
        {
            lines.Add(new OverlayLine(LocalizationManager.T("DragOverlay_Checking"), ColorMuted));
            return;
        }

        bool preserve = zone?.PreserveFullPath ?? defaultPreserve;
        var rootMode = zone?.RootMode ?? defaultRoot;

        var topInfos = DragConflictPreview.ResolveTopLevelInfos(expanded, currentFolder, preserve, rootMode, archivePath);
        if (topInfos.Count == 0)
            return;

        var conflict = DragConflictPreview.Compare(
            topInfos.Select(t => t.Name).ToList(), snap!.ExistingNames);
        var conflictSet = new HashSet<string>(conflict.ConflictedTopLevels, StringComparer.OrdinalIgnoreCase);

        // 条目列表：(Name, IsDir, Indent, Conflicts)
        var entries = new List<(string Name, bool IsDir, int Indent, bool Conflicts)>();
        bool singleRootAlwaysWrap = rootMode == RootDirectoryMode.AlwaysWrap
                                    && topInfos.Count == 1
                                    && topInfos[0].IsDirectory
                                    && conflictSet.Contains(topInfos[0].Name);

        foreach (var (name, isDir) in topInfos)
        {
            bool conflicted = conflictSet.Contains(name);
            entries.Add((name, isDir, 0, conflicted));
            if (singleRootAlwaysWrap && conflicted && snap.ChildNames.TryGetValue(name, out var childNames))
            {
                var second = DragConflictPreview.ResolveSecondLevelInfos(
                    expanded, currentFolder, preserve, rootMode, archivePath, name);
                foreach (var (childName, childIsDir) in second)
                {
                    bool childConflict = childNames.Contains(childName);
                    entries.Add((childName, childIsDir, 1, childConflict));
                }
            }
        }

        int maxLines = tier == OverlayTier.Normal ? 8 : 3;
        int show = entries.Count;
        bool more = false;
        if (entries.Count > maxLines)
        {
            show = Math.Max(0, maxLines - 1);
            more = true;
        }

        for (int i = 0; i < show && i < entries.Count; i++)
        {
            var e = entries[i];
            string text = (e.Conflicts ? "⚠ " : "") + e.Name + (e.IsDir ? "/" : "");
            lines.Add(new OverlayLine(text, ColorWhite, e.Conflicts, e.Indent + 1));
        }

        if (more)
        {
            int remaining = entries.Count - show;
            lines.Add(new OverlayLine(
                LocalizationManager.T("DragOverlay_MoreItems", remaining), ColorMuted));
        }
    }

    private static List<ZoneCell> BuildCells(
        IReadOnlyList<OverlayZone> displayZones,
        OverlayTier tier,
        bool targetValid,
        string displayPath,
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        string archivePath)
    {
        var cells = new List<ZoneCell>(displayZones.Count);
        foreach (var zone in displayZones)
        {
            bool enabled = IsZoneSelectable(zone, targetValid);
            string title = zone.Title;
            if (zone.SameAsDefault && tier != OverlayTier.Minimal)
                title = title + " · " + LocalizationManager.T("DragZone_SameAsDefault");

            string? detail = null;
            if (tier == OverlayTier.Normal && !zone.IsAction && targetValid)
            {
                var tops = DragConflictPreview.ResolveTopLevels(
                    expanded, currentFolder, zone.PreserveFullPath, zone.RootMode, archivePath);
                string sample = tops.Count > 0
                    ? Path.Combine(displayPath, tops[0])
                    : displayPath;
                detail = AbbreviatePath(sample, 3);
            }

            cells.Add(new ZoneCell(title, detail, enabled, zone.IsAction));
        }
        return cells;
    }

    private void StartEnumeration(
        string dir,
        IReadOnlyList<OverlayZone> zones,
        IReadOnlyList<ArchiveItem> expanded,
        string currentFolder,
        string archivePath)
    {
        int version;
        lock (_stateLock)
        {
            version = ++_enumerateVersion;
            _enumerationInFlightDir = dir;
        }

        // 预判 AlwaysWrap 单根目录（内存计算，不读盘）
        var alwaysWrapRoots = new List<string>();
        foreach (var z in zones)
        {
            if (z.IsAction || z.RootMode != RootDirectoryMode.AlwaysWrap)
                continue;
            var tops = DragConflictPreview.ResolveTopLevelInfos(
                expanded, currentFolder, z.PreserveFullPath, z.RootMode, archivePath);
            if (tops.Count == 1 && tops[0].IsDirectory)
                alwaysWrapRoots.Add(tops[0].Name);
        }

        Task.Run(() =>
        {
            try
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    var name = Path.GetFileName(entry);
                    if (!string.IsNullOrEmpty(name))
                        names.Add(name);
                }

                var child = new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var root in alwaysWrapRoots.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!names.Contains(root))
                        continue;
                    var path = Path.Combine(dir, root);
                    if (!Directory.Exists(path))
                        continue;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        foreach (var entry in Directory.EnumerateFileSystemEntries(path))
                        {
                            var n = Path.GetFileName(entry);
                            if (!string.IsNullOrEmpty(n))
                                set.Add(n);
                        }
                    }
                    catch (Exception ex)
                    {
                        App.DebugLog($"[Overlay] Enumerate child failed: {ex.GetType().Name}: {ex.Message}");
                    }
                    child[root] = set;
                }

                lock (_stateLock)
                {
                    if (version == _enumerateVersion)
                        _snapshot = new TargetSnapshot(dir, names, child);
                }
            }
            catch (Exception ex)
            {
                App.DebugLog($"[Overlay] Enumerate target failed: {ex.GetType().Name}: {ex.Message}");
                lock (_stateLock)
                {
                    if (version == _enumerateVersion)
                    {
                        _snapshot = new TargetSnapshot(
                            dir,
                            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                            new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase));
                    }
                }
            }
            finally
            {
                lock (_stateLock)
                {
                    if (version == _enumerateVersion)
                        _enumerationInFlightDir = null;
                }
            }
        });
    }

    private static string NormalizeLine(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        return text.Replace("\n ", " ", StringComparison.Ordinal)
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Trim();
    }

    private static (DropTargetDetector.DropTargetStatus Status, string ClassName, string DisplayPath) ClassifyWindow(nint hWnd)
    {
        var ancestor = DropTargetDetector.FindRecognizedAncestor(hWnd);
        if (ancestor is null)
            return (DropTargetDetector.DropTargetStatus.None, "", "");

        var (ancestorHwnd, className) = ancestor.Value;

        return className switch
        {
            "CabinetWClass" => ClassifyCabinetWindow(ancestorHwnd, className),
            "Progman" or "WorkerW" => (
                DropTargetDetector.DropTargetStatus.Success,
                className,
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            ),
            "#32770" => ClassifyDialogWindow(ancestorHwnd, className),
            _ => (DropTargetDetector.DropTargetStatus.None, "", "")
        };
    }

    private static (DropTargetDetector.DropTargetStatus Status, string ClassName, string DisplayPath) ClassifyCabinetWindow(nint hWnd, string className)
    {
        var (fullPath, shellStatus) = DropTargetDetector.TryGetExplorerPathFromShell(hWnd);
        if (!string.IsNullOrEmpty(fullPath))
            return (DropTargetDetector.DropTargetStatus.Success, className, fullPath);
        // Virtual folders (This PC, Quick Access) → return Warning status
        return (shellStatus, className, LocalizationManager.T("DragOverlay_Explorer"));
    }

    private static (DropTargetDetector.DropTargetStatus Status, string ClassName, string DisplayPath) ClassifyDialogWindow(nint hWnd, string className)
    {
        var (dlgPath, dlgStatus) = DropTargetDetector.TryGetDialogPath(hWnd);
        if (!string.IsNullOrEmpty(dlgPath))
            return (dlgStatus, className, dlgPath);
        // Fallback: show dialog title with notice
        var title = new System.Text.StringBuilder(512);
        NativeMethods.GetWindowText(hWnd, title, title.Capacity);
        var windowTitle = title.ToString();
        if (!string.IsNullOrEmpty(windowTitle))
            return (DropTargetDetector.DropTargetStatus.Warning, className, LocalizationManager.T("DragOverlay_DialogUnknownPath", windowTitle));
        return (DropTargetDetector.DropTargetStatus.Warning, className, LocalizationManager.T("DragOverlay_NoPath"));
    }

    /// <summary>
    /// Abbreviates a long filesystem path by keeping drive + first directory,
    /// removing middle components, and showing the last 2 directories.
    /// Ex: "C:\\Users\\Admin\\Documents\\Projects\\MantisZip\\src\\Core"
    ///   → "C:\\Users\\...\\src\\Core"
    /// Threshold: paths with ≤5 components are returned unchanged.
    /// </summary>
    private static string AbbreviatePath(string path, int threshold = 5)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        var parts = path.Split('\\');
        if (parts.Length <= threshold)
            return path;

        // Keep: [drive], [first dir], "...", [second-to-last], [last]
        return string.Join("\\",
            parts[0],
            parts[1],
            "...",
            parts[parts.Length - 2],
            parts[parts.Length - 1]);
    }

    /// <summary>
    /// 逐行渲染覆盖层（UpdateLayeredWindow）。主区域行 + 条带格子共用同一套行渲染器：
    /// 先画像素缓冲（背景 / 条带底色 / 冲突行底 / 分隔线 / 悬停格高亮），
    /// 再用 GDI 逐行 DrawText（暗影 + 主字），最后修正 GDI 弄坏的 alpha。
    /// </summary>
    private static void OverlayRender(nint hwnd, uint colorBgr, int posX, int posY, int w, int h, byte breathAlpha, PaintModel model)
    {
        if (hwnd == nint.Zero || w <= 0 || h <= 0) return;

        var hdcScreen = NativeMethods.GetDC(nint.Zero);
        if (hdcScreen == nint.Zero) return;

        var hdcMem = GdiCreateCompatibleDC(hdcScreen);
        if (hdcMem == nint.Zero) { NativeMethods.ReleaseDC(nint.Zero, hdcScreen); return; }

        try
        {
            // Create a 32bpp BGRA DIB section
            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = 40,
                    biWidth = w,
                    biHeight = -h, // top-down
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };
            var hBitmap = GdiCreateDIBSection(hdcMem, ref bmi, 0, out var bitsPtr, nint.Zero, 0);
            if (hBitmap == nint.Zero || bitsPtr == nint.Zero) return;

            var oldBitmap = GdiSelectObject(hdcMem, hBitmap);

            // colorBgr = 0x00BBGGRR (BGR format from GDI)
            byte bgB = (byte)(colorBgr >> 16);
            byte bgG = (byte)(colorBgr >> 8);
            byte bgR = (byte)colorBgr;

            const int borderThickness = 8;
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];

            // Fill: background breathes (alpha=breathAlpha, pre-multiplied); border opaque.
            for (int y = 0; y < h; y++)
            {
                bool isBorderY = y < borderThickness || y >= h - borderThickness;
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = isBorderY || x < borderThickness || x >= w - borderThickness;
                    int idx = y * stride + x * 4;
                    if (isBorder)
                    {
                        pixels[idx + 0] = bgB;
                        pixels[idx + 1] = bgG;
                        pixels[idx + 2] = bgR;
                        pixels[idx + 3] = 255;
                    }
                    else
                    {
                        pixels[idx + 0] = (byte)(bgB * breathAlpha / 255);
                        pixels[idx + 1] = (byte)(bgG * breathAlpha / 255);
                        pixels[idx + 2] = (byte)(bgR * breathAlpha / 255);
                        pixels[idx + 3] = breathAlpha;
                    }
                }
            }

            var layout = model.Layout;
            int mainLeft = borderThickness;
            int mainRight = layout.HorizontalStrip ? w - borderThickness : w - layout.StripThickness;
            int mainTop = borderThickness + 4;
            int mainBottom = layout.HorizontalStrip ? h - layout.StripThickness : h - borderThickness;

            // ── 条带底色（稍暗，与主区域区分）与分隔线 ──
            if (layout.HorizontalStrip)
            {
                for (int y = Math.Max(0, h - layout.StripThickness); y < h; y++)
                {
                    bool isBorderY = y < borderThickness || y >= h - borderThickness;
                    for (int x = borderThickness; x < w - borderThickness; x++)
                    {
                        if (isBorderY) continue;
                        int idx = y * stride + x * 4;
                        pixels[idx + 0] = (byte)(pixels[idx + 0] * 0.65);
                        pixels[idx + 1] = (byte)(pixels[idx + 1] * 0.65);
                        pixels[idx + 2] = (byte)(pixels[idx + 2] * 0.65);
                    }
                }
            }
            else
            {
                for (int y = borderThickness; y < h - borderThickness; y++)
                {
                    for (int x = Math.Max(0, w - layout.StripThickness); x < w - borderThickness; x++)
                    {
                        int idx = y * stride + x * 4;
                        pixels[idx + 0] = (byte)(pixels[idx + 0] * 0.65);
                        pixels[idx + 1] = (byte)(pixels[idx + 1] * 0.65);
                        pixels[idx + 2] = (byte)(pixels[idx + 2] * 0.65);
                    }
                }
            }

            if (layout.SeparatorRect is { } sep)
                BlendRect(pixels, w, h, stride, sep.X, sep.Y, sep.X + sep.Width, sep.Y + sep.Height,
                    200, 200, 200, 200);

            // ── 悬停格高亮 ──
            if (model.HoveredCellIndex >= 0 && model.HoveredCellIndex < layout.ZoneRects.Count)
            {
                var hr = layout.ZoneRects[model.HoveredCellIndex];
                BlendRect(pixels, w, h, stride, hr.X, hr.Y, hr.X + hr.Width, hr.Y + hr.Height,
                    210, 210, 210, 210);
            }

            // ── 主区域行布局（常规档：按最长一行紧致定宽 + 整块居中） ──
            int tierMainFontSize = OverlayLayout.GetMainFontSize(model.Layout.Tier, w, h);
            var textLayout = OverlayLayout.ComputeMainText(
                model.Layout.Tier, w, h, mainLeft, mainRight, mainTop, mainBottom,
                model.Lines, text => MeasureTextWidth(hdcMem, text, tierMainFontSize));
            var lineLayouts = new List<(OverlayLine Line, NativeMethods.RECT Rect)>();
            foreach (var row in textLayout.Rows)
            {
                lineLayouts.Add((row.Line, new NativeMethods.RECT
                {
                    Left = row.Left,
                    Top = row.Top,
                    Right = row.Right,
                    Bottom = row.Bottom
                }));
            }

            // 冲突行底：半透明红，宽度与内容块一致（常规档整块宽；紧凑/极小档沿用主区宽）
            foreach (var (line, r) in lineLayouts)
            {
                if (!line.IsWarning) continue;
                int top = Math.Max(mainTop, r.Top);
                int bottom = Math.Min(mainBottom, r.Bottom);
                if (bottom <= top) continue;
                BlendRect(pixels, w, h, stride,
                    textLayout.BlockLeft, top, Math.Max(textLayout.BlockLeft + 1, textLayout.BlockRight), bottom,
                    208, 48, 48, 110);
            }

            // Write pixel data to DIB before GDI text overlay
            Marshal.Copy(pixels, 0, bitsPtr, pixels.Length);

            var regions = new List<TextRegion>();
            GdiSetBkMode(hdcMem, 1); // TRANSPARENT

            const uint dtMainFlags = 0x0000 | 0x0004 | 0x0020 | 0x8000 | 0x0800; // left|vcenter|singleline|endellipsis|noprefix
            const uint dtCellFlags = 0x0001 | 0x0004 | 0x0020 | 0x8000 | 0x0800; // center|vcenter|singleline|endellipsis|noprefix

            // ── 主区域文字 ──
            if (lineLayouts.Count > 0)
            {
                var hFont = GdiCreateFont(-tierMainFontSize, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
                if (hFont != nint.Zero)
                {
                    var oldFont = GdiSelectObject(hdcMem, hFont);
                    foreach (var (line, rect) in lineLayouts)
                    {
                        DrawTextLine(hdcMem, line.Text, line.Color, rect, dtMainFlags, regions);
                    }
                    GdiSelectObject(hdcMem, oldFont);
                    GdiDeleteObject(hFont);
                }
            }

            // ── 条带格子文字 ──
            int cellTitleSize = model.Layout.Tier switch
            {
                OverlayTier.Normal => 13,
                OverlayTier.Compact => 12,
                _ => 16
            };
            int cellDetailSize = 11;
            bool drawDetail = model.Layout.Tier == OverlayTier.Normal;

            nint? titleFont = null;
            nint? detailFont = null;
            try
            {
                titleFont = GdiCreateFont(-cellTitleSize, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
                if (drawDetail)
                    detailFont = GdiCreateFont(-cellDetailSize, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");

                for (int i = 0; i < model.Cells.Count && i < layout.ZoneRects.Count; i++)
                {
                    var cell = model.Cells[i];
                    var zr = layout.ZoneRects[i];
                    bool hovered = i == model.HoveredCellIndex;
                    uint textColor = hovered
                        ? ColorDark
                        : cell.Enabled ? ColorWhite : ColorMuted;

                    if (titleFont is { } tf && tf != nint.Zero)
                    {
                        var oldFont = GdiSelectObject(hdcMem, tf);
                        NativeMethods.RECT titleRect;
                        NativeMethods.RECT? detailRect = null;
                        if (drawDetail && !string.IsNullOrEmpty(cell.Detail) && detailFont is { } df && df != nint.Zero)
                        {
                            int titleH = (int)(zr.Height * 0.58);
                            titleRect = new NativeMethods.RECT
                            {
                                Left = zr.X + 4, Top = zr.Y + 2,
                                Right = zr.X + zr.Width - 4, Bottom = zr.Y + 2 + titleH
                            };
                            detailRect = new NativeMethods.RECT
                            {
                                Left = zr.X + 4, Top = zr.Y + 2 + titleH,
                                Right = zr.X + zr.Width - 4, Bottom = zr.Y + zr.Height - 2
                            };
                        }
                        else
                        {
                            titleRect = new NativeMethods.RECT
                            {
                                Left = zr.X + 4, Top = zr.Y + 2,
                                Right = zr.X + zr.Width - 4, Bottom = zr.Y + zr.Height - 2
                            };
                        }
                        DrawTextLine(hdcMem, cell.Title, textColor, titleRect, dtCellFlags, regions);
                        GdiSelectObject(hdcMem, oldFont);

                        if (detailRect is { } dr && detailFont is { } detailFontHandle && detailFontHandle != nint.Zero
                            && !string.IsNullOrEmpty(cell.Detail))
                        {
                            var oldDetailFont = GdiSelectObject(hdcMem, detailFontHandle);
                            DrawTextLine(hdcMem, cell.Detail!, ColorMuted, dr, dtCellFlags, regions);
                            GdiSelectObject(hdcMem, oldDetailFont);
                        }
                    }
                }
            }
            finally
            {
                if (titleFont is { } tf2 && tf2 != nint.Zero) GdiDeleteObject(tf2);
                if (detailFont is { } df2 && df2 != nint.Zero) GdiDeleteObject(df2);
            }

            // ── Fix alpha channel in DIB bits after GDI operations ──
            byte[] rowBuf = new byte[stride];
            void FixGdiPixel(byte[] row, int xOffset)
            {
                byte b = row[xOffset];
                byte g = row[xOffset + 1];
                byte r = row[xOffset + 2];
                int maxChannel = Math.Max(r, Math.Max(g, b));
                if (maxChannel > 0)
                {
                    if (maxChannel <= 60)
                    {
                        row[xOffset + 3] = 255;
                    }
                    else
                    {
                        int alpha = maxChannel;
                        row[xOffset] = (byte)(b * alpha / 255);
                        row[xOffset + 1] = (byte)(g * alpha / 255);
                        row[xOffset + 2] = (byte)(r * alpha / 255);
                        row[xOffset + 3] = (byte)alpha;
                    }
                }
            }

            foreach (var region in regions)
            {
                int x1 = Math.Clamp(region.X, 0, w);
                int y1 = Math.Clamp(region.Y, 0, h);
                int x2 = Math.Clamp(region.X + region.Width, 0, w);
                int y2 = Math.Clamp(region.Y + region.Height, 0, h);
                int len = (x2 - x1) * 4;
                if (len <= 0) continue;
                for (int y = y1; y < y2; y++)
                {
                    int rowOffset = y * stride;
                    int xOffsetBytes = x1 * 4;
                    Marshal.Copy(bitsPtr + rowOffset + xOffsetBytes, rowBuf, 0, len);
                    for (int x = 0; x < x2 - x1; x++)
                    {
                        int idx = x * 4;
                        int bufIdx = rowOffset + xOffsetBytes + idx;
                        if (rowBuf[idx] != pixels[bufIdx]
                            || rowBuf[idx + 1] != pixels[bufIdx + 1]
                            || rowBuf[idx + 2] != pixels[bufIdx + 2])
                        {
                            FixGdiPixel(rowBuf, idx);
                        }
                    }
                    Marshal.Copy(rowBuf, 0, bitsPtr + rowOffset + xOffsetBytes, len);
                }
            }

            // Update the layered window (hBitmap must still be selected in hdcMem!)
            var ptWnd = new NativeMethods.POINT { X = posX, Y = posY };
            var szWnd = new NativeMethods.SIZE { cx = w, cy = h };
            var ptSrc = new NativeMethods.POINT { X = 0, Y = 0 };
            var blend = new NativeMethods.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };

            NativeMethods.UpdateLayeredWindow(hwnd, nint.Zero, ref ptWnd, ref szWnd,
                hdcMem, ref ptSrc, 0, ref blend, 2); // ULW_ALPHA = 2

            // Cleanup
            GdiSelectObject(hdcMem, oldBitmap);
            GdiDeleteObject(hBitmap);
        }
        catch (Exception ex)
        {
            App.DebugLog($"[Overlay] OverlayRender error: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            GdiDeleteDC(hdcMem);
            NativeMethods.ReleaseDC(nint.Zero, hdcScreen);
        }
    }

    private static void DrawTextLine(
        nint hdc,
        string text,
        uint color,
        NativeMethods.RECT rect,
        uint flags,
        List<TextRegion> regions)
    {
        if (string.IsNullOrEmpty(text))
            return;
        // Shadow: single offset at (+1,+1)
        GdiSetTextColor(hdc, 0x00101010);
        var shadowRect = new NativeMethods.RECT
        {
            Left = rect.Left + 1,
            Top = rect.Top + 1,
            Right = rect.Right + 1,
            Bottom = rect.Bottom + 1
        };
        GdiDrawText(hdc, text, text.Length, ref shadowRect, flags);

        // Main text
        GdiSetTextColor(hdc, color);
        var r = rect;
        GdiDrawText(hdc, text, text.Length, ref r, flags);

        regions.Add(new TextRegion(
            rect.Left - 3,
            rect.Top - 3,
            Math.Max(1, rect.Right - rect.Left) + 6,
            Math.Max(1, rect.Bottom - rect.Top) + 6));
    }

    /// <summary>用与 DrawText 相同的字体实测一行文字宽度（常规档整块紧致定宽用）。</summary>
    private static int MeasureTextWidth(nint hdc, string text, int fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var hFont = GdiCreateFont(-fontSize, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
        if (hFont == nint.Zero)
            return (int)Math.Ceiling(text.Length * fontSize * 0.62);
        var oldFont = GdiSelectObject(hdc, hFont);
        try
        {
            var rect = new NativeMethods.RECT { Left = 0, Top = 0, Right = 0, Bottom = 0 };
            GdiDrawText(hdc, text, text.Length, ref rect, dtMeasureFlags);
            int width = rect.Right - rect.Left;
            return width >= 0 ? width : (int)Math.Ceiling(text.Length * fontSize * 0.62);
        }
        finally
        {
            GdiSelectObject(hdc, oldFont);
            GdiDeleteObject(hFont);
        }
    }

    /// <summary>
    /// 主区域测量用 <c>DrawTextW</c> 标志：left|vcenter|singleline|noprefix|DT_CALCRECT。
    /// 不带 endellipsis —— 测量要的是整行未截断宽度；省略号只在真正绘制时由 dtMainFlags 触发。
    /// </summary>
    private const uint dtMeasureFlags = 0x0000 | 0x0004 | 0x0020 | 0x0800 | 0x0400;

    /// <summary>像素缓冲内 source-over 预乘混合（剪裁到窗口内）。src 各通道为预乘值（0-255）。</summary>
    private static void BlendRect(byte[] pixels, int w, int h, int stride,
        int x1, int y1, int x2, int y2, int srcB, int srcG, int srcR, int srcA)
    {
        x1 = Math.Clamp(x1, 0, w);
        x2 = Math.Clamp(x2, 0, w);
        y1 = Math.Clamp(y1, 0, h);
        y2 = Math.Clamp(y2, 0, h);
        if (x2 <= x1 || y2 <= y1) return;

        int premulB = srcB * srcA / 255;
        int premulG = srcG * srcA / 255;
        int premulR = srcR * srcA / 255;
        int inv = 255 - srcA;

        for (int y = y1; y < y2; y++)
        {
            for (int x = x1; x < x2; x++)
            {
                int idx = y * stride + x * 4;
                int db = pixels[idx];
                int dg = pixels[idx + 1];
                int dr = pixels[idx + 2];
                int da = pixels[idx + 3];

                int outB = premulB + db * inv / 255;
                int outG = premulG + dg * inv / 255;
                int outR = premulR + dr * inv / 255;
                int outA = srcA + da * inv / 255;
                outB = Math.Min(outB, outA);
                outG = Math.Min(outG, outA);
                outR = Math.Min(outR, outA);

                pixels[idx] = (byte)outB;
                pixels[idx + 1] = (byte)outG;
                pixels[idx + 2] = (byte)outR;
                pixels[idx + 3] = (byte)Math.Min(255, outA);
            }
        }
    }

    // ── GDI P/Invokes for UpdateLayeredWindow ──
    // NOTE: All use EntryPoint to map Gdi-prefixed C# names to the correct Win32 export
    // (e.g. "GdiCreateCompatibleDC" → actually exported as "CreateCompatibleDC")

    [DllImport("gdi32.dll", EntryPoint = "CreateCompatibleDC")]
    private static extern nint GdiCreateCompatibleDC(nint hdc);

    [DllImport("gdi32.dll", EntryPoint = "CreateDIBSection")]
    private static extern nint GdiCreateDIBSection(nint hdc, ref BITMAPINFO pbmi, uint usage, out nint ppvBits, nint hSection, uint offset);

    [DllImport("gdi32.dll", EntryPoint = "SelectObject")]
    private static extern nint GdiSelectObject(nint hdc, nint h);

    [DllImport("gdi32.dll", EntryPoint = "DeleteObject")]
    private static extern bool GdiDeleteObject(nint hObject);

    [DllImport("gdi32.dll", EntryPoint = "DeleteDC")]
    private static extern bool GdiDeleteDC(nint hdc);

    [DllImport("gdi32.dll", EntryPoint = "CreateFontW", CharSet = CharSet.Unicode)]
    private static extern nint GdiCreateFont(int nHeight, int nWidth, int nEscapement, int nOrientation, int fnWeight, uint fdwItalic, uint fdwUnderline, uint fdwStrikeOut, uint fdwCharSet, uint fdwOutputPrecision, uint fdwClipPrecision, uint fdwQuality, uint fdwPitchAndFamily, string lpszFace);

    [DllImport("gdi32.dll", EntryPoint = "SetBkMode")]
    private static extern int GdiSetBkMode(nint hdc, int mode);

    [DllImport("gdi32.dll", EntryPoint = "SetTextColor")]
    private static extern uint GdiSetTextColor(nint hdc, uint crColor);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DrawTextW")]
    private static extern int GdiDrawText(nint hdc, string lpchText, int cchText, ref NativeMethods.RECT lprc, uint format);

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER { public int biSize; public int biWidth; public int biHeight; public short biPlanes; public short biBitCount; public int biCompression; public int biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter; public int biClrUsed; public int biClrImportant; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; }
}
