# 拖拽直接解压 — 放弃 CF_HDROP，Drop 后检测目标窗口路径直接提取

> **状态**: 🟡 进行中 —— 拖拽编排主体已完成（Task 1–6，2026-07-23）；视觉反馈层（Task 7：7.1–7.7）已于 2026-12-16 落地并通过构建与自动化测试；**7.8「稳定定位 + 遮挡避让（方案 D）」2026-12-21 落地**；**仅剩手工验收（Task 8）未做**。
> **阶段**: [■■■■■■■■■□] (9/10) — Task 7 的 7.1–7.8 全部落地（`DragConflictPreview.cs`、`OverlayController.cs` 逐行渲染/多投放区/三档降级、`DragDropChoice` 透传、`ExtractFlow` 的 `rootMode` 形参、i18n 8 个新 key、`DragConflictPreviewTests.cs` / `OverlayZoneTests.cs` / `DragDropOverlayWiringTests.cs`；7.8 `OverlayOcclusion` + `OverlayOcclusionTests.cs`）。
> **分支**: `alpha` / `beta`（代码改动按规则 19 落地；`plans` 只写文档）
> **2026-11-27 重写**: 视觉反馈层的设计**整体换成「主从式多投放区」** —— 覆盖层 = 一个主区域（目标目录 + 预览树）+ 一条参数条带，鼠标移到某个格子，主区域立即按该格参数重算。**2026-08-06 的「独立 Win32 预览弹窗」方案已废弃**（用户 2026-10-30 与 2026-11-27 两次确认不做弹窗），2026-10-30 的「落点冲突预览」与「双投放区」两节也已废弃。现设计见文末「落点冲突预览与多投放区 —— 主从式覆盖层」，废弃内容见「已废弃设计（存档）」。
> **硬约束**: 拖拽期间 UI 线程被 OLE `DoDragDrop` 同步阻塞（`Services/CustomOleDragDrop.cs:387` 调 `NativeMethods.DoDragDrop`），树与冲突标记必须在拖拽启动前算好，拖拽中只能做 GDI 绘制与内存查表。

---

## TL;DR

彻底放弃 WPF OLE 那套 `CF_HDROP` + `IDataObject` 延迟渲染方案。在 Avalonia 分支上，用 `WindowFromPoint` + `ShellWindows` COM 检测拖拽松手后的鼠标位置所对应的文件系统路径，直接将压缩包内容解压到该目录。不需要临时文件，不需要操心 Explorer 的 OLE bridge bug。

**核心流程**：
```
用户按住拖拽 → DoDragDropAsync(自定义格式) 立即响应
    → 拖拽前：把展开后的条目折成行模型，算好各投放区的顶层项与冲突（一次性）
    → 拖拽途中：Win32 覆盖层实时高亮目标窗口，主区域显示「目标目录 + 预览树」
    → 拖拽途中：鼠标移到参数条带的某一格 ⇒ 主区域按该格参数重算并重绘（内存查表，零 IO）
    → 用户松手 → DoDragDropAsync 返回
    → 取鼠标位置 (GetCursorPos) + 松手时悬停的格 (controller.HoveredZone)
    → WindowFromPoint → ShellWindows COM / Win32 EnumChildWindows → 取得目标路径
    → 悬停的是「打开解压窗口」格 ⇒ 弹解压设置窗（不解压）
    → 检测失败 / 无目标 ⇒ 同样弹解压设置窗
    → 否则：ProgressWindow 显示解压进度 → 直接提取到目标目录 → 完成
```

**涉及文件**（全部在 `src/MantisZip.UI.Avalonia/` 下）:

| 文件 | 操作 |
|------|------|
| `Services/DropTargetDetector.cs` | 🆕 新增 — 目标路径检测 |
| `Services/DragDropService.cs` | 🆕 新增 — 拖拽编排 |
| `Services/DragDropItemExpander.cs` | 🆕 新增 — 多选展开 + 路径裁剪 |
| `Services/DragOverlayWindow.cs` | ⛔ 已废弃 — 重构为 Avalonia Window + `OverlayController`（后台线程 UpdateLayeredWindow） |
| ~~`Services/DragPreviewPopup.cs`~~ | ⛔ **不新增** — 独立 Win32 预览弹窗方案 2026-11-27 废弃，改为主从式覆盖层 |
| `Views/MainWindow.axaml.cs` | 🔧 修改 — 替换现有拖拽代码 |
| `ViewModels/MainWindowViewModel.cs` | 🔧 修改 — 补充拖拽相关状态 |
| `Models/ArchiveItemModel.cs` | 🔧 修改 — 补充 ToCoreItem 转换 |
| `MantisZip.UI.Avalonia.csproj` | 🔧 修改 — ADD SHDocVw COM 引用 |
| ~~`Themes/ThemeLight.axaml`~~ | ⛔ **不新增** — 覆盖层是 Win32 GDI 绘制，绑不了 Avalonia 资源 |
| ~~`Themes/ThemeDark.axaml`~~ | ⛔ **不新增** — 同上 |
| `Services/DragConflictPreview.cs` | 🆕 新增 — 一层冲突判定 + 按结果去重（纯逻辑，可单测） |
| `Services/OverlayController.cs` | 🔧 修改 — 逐行渲染 + 多投放区条带 + 三档降级 + 悬停判定 |
| `Services/ExtractFlow.cs` | 🔧 修改 — `RunSelectedItemsExtractionAsync` 加 `rootMode` 形参 |
| `Views/MainWindow.Thumbnails.cs` | 🔧 修改 — 拖拽入口喂条目/尺寸给覆盖层、松手时传 `HoveredZone` |

**运行时依赖变化**: 新增 SHDocVw COM 引用（Windows 内置，无需分发）

> **2026-07-23 审查更新**：Avalonia 移植已基本完成。本计划中 7 项 `[⏳]` 已通过代码审查确认可解决，
> 1 项（UIA）已决策（选方案 A，方案 B 作为未来计划），1 项保留（集成测试）。
> 详见末尾「审查对照 & 待定事项」章节。

---

## 决策记录（用户确认）

### 已确认决策

| 决策 | 选择 |
|------|------|
| 拖拽光标策略 | 放弃 Avalonia 自定义光标，采用纯 Win32 独立线程覆盖层 |
| Explorer 路径检测 | SHDocVw COM 引用 + Win32 `EnumChildWindows` 备用（#32770 对话框） |
| 多选拖拽 | 支持（移植 `ExpandDragItems` + `GetDragExtractPath`） |
| 文件冲突处理 | 复用 `AppSettings.FileConflictAction`（string 类型，非枚举） |
| 进度展示 | ProgressWindow（用户确认偏好这个体验） |
| 视觉反馈 | 覆盖层：绿色=直接解压，红色=需确认，灰色=无效区域 |
| | 预览弹窗：跟随鼠标显示预渲染的 ResultTreeView 文件树 + 摘要栏 |
| | 预览弹窗实现：预渲染位图（Avalonia RenderTargetBitmap → Win32 CreateDIBSection）|
| | 预览弹窗形态（2026-08-06 确认）：**独立 Win32 弹窗跟随鼠标**（不合成进覆盖层，避免遮挡目标窗口内容）；尺寸 **460×680** + 屏幕边缘自动翻转；渲染时机 **PointerPressed 预取式**（按下即渲染，超阈值时通常已就绪，零延迟启动）；**双阈值降级**（>300 文件 或 渲染超 250ms → 只渲染前 2 层 + 摘要；>2000 文件 或 超 500ms → 纯摘要文字）|
| #32770 路径提取 | 方案 A：Win32 `EnumChildWindows` + `GetWindowText`；方案 B（UIA，未来计划） |

### 未来可选项

| 项目 | 方向 | 触发条件 |
|------|------|---------|
| UIA 路径提取升级 | 改用 `System.Windows.Automation` 覆盖更多第三方管理器 | 方案 A 覆盖不足时按需启用 |
| OLE 虚拟文件拖拽（方案 C） | 自实现 `IDataObject` + `IDropSource` + `CFSTR_FILEDESCRIPTOR`/`CFSTR_FILECONTENTS`，Explorer 识别为真实文件拖拽，光标恢复正常（根治方案） | A 方案（`SetSystemCursor` 替换）仍不满足体验时启动，详见文末「方案 C：OLE 虚拟文件拖拽（后续计划）」 |

---

## 设计

### 架构总览

```
MainWindow.axaml.cs（UI 线程）
    │ PointerPressed → 记录起始点 + 选中项
    │ PointerMoved → 折成行模型（树 + 各参数格的结果）
    │              → 超过阈值启动 DoDragDropAsync
    │ DoDragDropAsync(自定义 DataTransfer) → 阻塞 UI 线程
    │    └─ Win32 独立线程 (OverlayController)
    │       ├─ 实时跟踪鼠标位置
    │       ├─ 覆盖层：高亮目标窗口 (绿/红/灰)
    │       └─ 覆盖层主区域：目标目录 + 预览树；底部/右侧参数条带
    └─ 用户松手 → DoDragDropAsync 返回
    └──────────────────────────────────────────────┐
                                                    ▼
DragDropService.DetectAndExtractAsync()
    │ 1. 销毁覆盖层（记下松手时悬停的格 controller.HoveredZone）
    │ 2. GetCursorPos() → 获取松手时的鼠标坐标
    │ 3. DropTargetDetector.GetPathFromHwnd(hWnd)
    │    ├─ ShellWindows COM → Explorer 路径
    │    ├─ Win32 EnumChildWindows → #32770 对话框路径
    │    ├─ 桌面 (Progman/WorkerW) → 桌面路径
    │    └─ 其他/失败 → 弹解压设置窗（ExtractSettingsWindow.ShowWithPresetSelectionAsync）
    │ 4. 如果有多个文件→展开目录
    │ 5. ProgressWindow 显示解压进度
    │ 6. ArchiveEntryExtractor.ExtractEntryAsync → 逐个提取到目标
    │ 7. 完成 → 打开目标文件夹
    └──────────────────────────────────────────────┘
```

### DropTargetDetector 内部

```
DropTargetDetector.GetPathFromHwnd(hWnd)
    │
    ├─ GetClassName → "Progman" / "WorkerW"
    │   └─ return (DesktopPath, Success)
    │
    ├─ GetClassName → "CabinetWClass"
    │   └─ ShellWindows 枚举
    │       ├─ ie.HWND == hWnd → IShellFolderViewDual
    │       │   └─ Folder.Self.Path → return (path, Success)
    │       └─ 无匹配 → return (null, None)
    │
    ├─ GetClassName → "#32770"
    │   └─ Win32 EnumChildWindows 提取路径
    │       ├─ 找到路径 Edit 控件 → return (path, Warning)
    │       └─ 提取失败 → return (null, Warning)
    │
    └─ 全部失败 → return (null, None)
```

### OverlayController 状态机（主从式多投放区）

```
Hidden ──→ Showing ──→ Tracking ──→ Hiding ──→ Hidden
              │            │
              ↓            ↓
         淡入动画      实时位置更新
         覆盖层：          ├─ 绿：成功识别 + 取到路径
         目标窗口高亮      ├─ 红：识别到窗口但取路径失败
                          └─ 灰：无效区域
         预览弹窗：
         跟随鼠标 + 预渲染
         文件树位图
```

### DragDropService 状态机

```
Idle ──→ Dragging ──→ Detecting ──→ Extracting ──→ Done
              │            │               │
              ↓            ↓               ↓
         DragOverlay   DropTargetDetector  ProgressWindow
         (Win32线程)   (WindowFromPoint)   (提取到目标)
```

### 多选 + 路径展开逻辑

移植自 WPF `MainWindow.DragDrop.cs`：

```
选中项 = [文件A, 目录B, 文件C]
    │
    ▼ ExpandDragItems()
展开 = [文件A, 目录B/子文件1, 目录B/子文件2, 文件C]
    │
    ▼ GetDragExtractPath(每个文件, 选中目录, 目标路径)
输出路径 = [目标目录/文件A, 目标目录/子文件1, 目标目录/子文件2, 目标目录/文件C]
```

**路径裁剪规则**（与 WPF v0.3.8 一致）：
- 如果文件在选中的目录内：`selectedDir/child/file.txt` → `目标目录/child/file.txt`
- 如果文件不在选中目录内（独立选中）：`file.txt` → `目标目录/file.txt`

---

## 任务清单

### Task 1: SHDocVw COM 引用 + NativeMethods P/Invoke

**Files:**
- Modify: `MantisZip.UI.Avalonia.csproj` — ADD SHDocVw COM reference
- Create: `Services/NativeMethods.cs` — P/Invoke 声明

**步骤**:

- [x] **1.1 csproj 添加 SHDocVw COM 引用**

```xml
<!-- 在 MantisZip.UI.Avalonia.csproj 的 <ItemGroup> 中添加 -->
<ItemGroup>
  <COMReference Include="SHDocVw">
    <Guid>{EAB22AC0-30C1-11CF-A7EB-0000C05BAE0B}</Guid>
    <VersionMajor>1</VersionMajor>
    <VersionMinor>1</VersionMinor>
    <Lcid>0</Lcid>
    <WrapperTool>tlbimp</WrapperTool>
    <Isolated>false</Isolated>
  </COMReference>
</ItemGroup>
```

- [x] **1.2 创建 P/Invoke 声明文件**

```csharp
// Services/NativeMethods.cs
using System.Runtime.InteropServices;

namespace MantisZip.UI.Avalonia.Services;

internal static class NativeMethods
{
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern nint WindowFromPoint(POINT Point);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern int GetClassName(nint hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int SetWindowLong(nint hWnd, int nIndex, uint dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(nint hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateWindow(nint hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "CreateWindowExW")]
    public static extern nint CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int nWidth, int nHeight,
        nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyWindow(nint hWnd);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint hwnd, uint dwAttribute, out RECT pvAttribute, uint cbAttribute);

    [DllImport("gdi32.dll")]
    public static extern nint CreateSolidBrush(uint crColor);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(nint hObject);

    [DllImport("kernel32.dll")]
    public static extern nint GetModuleHandle(string? lpModuleName);

    // 常量
    public const uint WS_EX_LAYERED = 0x80000;
    public const uint WS_EX_TRANSPARENT = 0x20;
    public const uint WS_EX_NOACTIVATE = 0x8000000;
    public const uint WS_EX_TOOLWINDOW = 0x80;
    public const uint WS_POPUP = 0x80000000;
    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;
    public const uint LWA_ALPHA = 0x2;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public static readonly nint HWND_TOPMOST = new nint(-1);
    public const int SW_SHOW = 5;
    public const int SW_HIDE = 0;
    public const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public nint hIconSm;
    }
}
```

### Task 2: DropTargetDetector — 目标路径检测

**Files:**
- Create: `Services/DropTargetDetector.cs`

- [x] **2.1 实现 DropTargetDetector**

```csharp
// Services/DropTargetDetector.cs
using System.Text;
using SHDocVw;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// 拖拽目标检测结果。
/// </summary>
public enum DropTargetStatus
{
    /// <summary>无法识别或无效区域。</summary>
    None,
    /// <summary>成功识别窗口并提取到有效路径。</summary>
    Success,
    /// <summary>识别到窗口但无法提取路径（如另存为对话框）。</summary>
    Warning
}

/// <summary>
/// 通过鼠标位置检测拖拽目标路径。
/// 支持：Explorer 窗口、桌面、#32770 对话框（UIA）。
/// </summary>
internal static class DropTargetDetector
{
    /// <summary>
    /// 从鼠标当前位置检测目标目录路径。
    /// </summary>
    /// <returns>(目录路径, 状态)。路径为 null 表示无法检测。</returns>
    public static (string? Path, DropTargetStatus Status) DetectTargetDirectory()
    {
        if (!NativeMethods.GetCursorPos(out var pt))
            return (null, DropTargetStatus.None);

        var hWnd = NativeMethods.WindowFromPoint(pt);
        if (hWnd == nint.Zero)
            return (null, DropTargetStatus.None);

        // 先检查桌面
        var desktopPath = TryGetDesktopPath(hWnd);
        if (desktopPath != null)
            return (desktopPath, DropTargetStatus.Success);

        // 检查 Explorer 窗口
        var (explorerPath, explorerStatus) = TryGetExplorerPath(hWnd);
        if (explorerPath != null)
            return (explorerPath, explorerStatus);

        return (null, DropTargetStatus.None);
    }

    private static string? TryGetDesktopPath(nint hWnd)
    {
        var sb = new StringBuilder(256);
        NativeMethods.GetClassName(hWnd, sb, sb.Capacity);
        var className = sb.ToString();
        if (className == "Progman" || className == "WorkerW")
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        }
        return null;
    }

    private static (string? Path, DropTargetStatus Status) TryGetExplorerPath(nint hWnd)
    {
        var sb = new StringBuilder(256);
        NativeMethods.GetClassName(hWnd, sb, sb.Capacity);
        var className = sb.ToString();

        // 标准 Explorer 窗口
        if (className == "CabinetWClass")
        {
            try
            {
                var shellWindows = new ShellWindows();
                foreach (InternetExplorer ie in shellWindows)
                {
                    if ((nint)ie.HWND != hWnd)
                        continue;

                    dynamic? doc = ie.Document;
                    if (doc != null)
                    {
                        string? path = doc.Folder?.Self?.Path;
                        if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                            return (path, DropTargetStatus.Success);
                    }
                    break;
                }
            }
            catch
            {
                // COM 异常：某些 Explorer 窗口可能无法访问
            }
            return (null, DropTargetStatus.Warning);
        }

        // #32770 对话框（另存为 / 打开）
        if (className == "#32770")
        {
            var path = TryGetDialogPathViaWin32(hWnd);
            return (path, path != null ? DropTargetStatus.Warning : DropTargetStatus.None);
        }

        return (null, DropTargetStatus.None);
    }

    /// <summary>
    /// 通过 Win32 EnumChildWindows 提取 #32770 对话框中的文件路径。
    /// 搜索地址栏 Toolbar 或文件路径 Edit 控件。
    /// 方案 A（已确认），方案 B（UIA）作为未来升级选项。
    /// </summary>
    private static string? TryGetDialogPathViaWin32(nint hWnd)
    {
        var path = new StringBuilder(260);
        EnumChildWindows(hWnd, (childHwnd, _) =>
        {
            var className = new StringBuilder(128);
            GetClassName(childHwnd, className, className.Capacity);
            var cls = className.ToString();

            // 1) 地址栏：Explorer 对话框的路径栏 (msctls_progress32 在旧版出现)
            // 2) 新版 Explorer 对话框：ComboBox32 → Edit 子控件
            if (cls == "ToolbarWindow32" || cls == "ComboBox32")
            {
                // 找第一个 Edit 子控件
                EnumChildWindows(childHwnd, (editHwnd, _) =>
                {
                    var editClass = new StringBuilder(128);
                    GetClassName(editHwnd, editClass, editClass.Capacity);
                    if (editClass.ToString() == "Edit")
                    {
                        GetWindowText(editHwnd, path, path.Capacity);
                        return false; // Stop
                    }
                    return true;
                }, nint.Zero);

                if (path.Length > 0) return false; // Stop
            }

            // 3) 直接 Edit 控件（旧式对话框）
            if (cls == "Edit")
            {
                GetWindowText(childHwnd, path, path.Capacity);
                // 只接受看起来像路径的内容
                if (path.Length > 0 && Directory.Exists(path.ToString()))
                    return false; // Stop
                path.Clear();
            }

            return true; // Continue
        }, nint.Zero);

        return path.Length > 0 ? path.ToString() : null;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint hWndParent, EnumChildProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    private delegate bool EnumChildProc(nint hWnd, nint lParam);
}
```

- [x] **2.2 简单验证 — dotnet build 通过**

Run: `dotnet build src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj`
Expected: 构建成功（SHDocVw 互操作程序集自动生成）

### Task 3: DragDropItemExpander — 多选展开 + 路径裁剪

**Files:**
- Create: `Services/DragDropItemExpander.cs`

移植自 WPF `MainWindow.DragDrop.cs` 的 `ExpandDragItems` + `GetDragExtractPath`。

- [x] **3.1 实现 ExpandDragItems**

```csharp
// Services/DragDropItemExpander.cs
using MantisZip.Core.Abstractions;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// 展开目录选择，计算提取目标路径。
/// 移植自 WPF MainWindow.DragDrop.cs 的 ExpandDragItems + GetDragExtractPath。
/// </summary>
internal static class DragDropItemExpander
{
    /// <summary>
    /// 展开选中项：目录展开为其包含的所有文件（递归），非目录保持不变。
    /// 去重（按 FullPath 排除同名项）。
    /// </summary>
    public static IReadOnlyList<ArchiveItem> ExpandItems(
        IEnumerable<ArchiveItem> selectedItems,
        IReadOnlyList<ArchiveItem> allItems)
    {
        var selectedDirs = selectedItems.Where(i => i.IsDirectory)
            .Select(d => d.FullPath.Replace('\\', '/').TrimEnd('/') + "/")
            .ToList();

        var selectedFiles = selectedItems.Where(i => !i.IsDirectory)
            .Select(f => f.FullPath.Replace('\\', '/'))
            .ToHashSet();

        var result = new List<ArchiveItem>();
        var seen = new HashSet<string>();

        foreach (var item in allItems)
        {
            if (item.IsDirectory)
                continue; // 只展开文件

            var normalized = item.FullPath.Replace('\\', '/');

            // 是否在选中的目录内？
            var inSelectedDir = selectedDirs.Any(d => normalized.StartsWith(d, StringComparison.Ordinal));
            // 或者是选中的独立文件？
            var isSelectedFile = selectedFiles.Contains(normalized);

            if (inSelectedDir || isSelectedFile)
            {
                if (seen.Add(normalized))
                    result.Add(item);
            }
        }

        return result;
    }

    /// <summary>
    /// 计算每个文件在目标目录下的输出路径。
    /// 对选中目录内的文件：裁剪父路径，只保留目录名+子结构。
    /// </summary>
    public static string GetExtractPath(
        ArchiveItem item,
        IReadOnlyList<ArchiveItem> selectedDirs,
        string targetDirectory)
    {
        var normalized = item.FullPath.Replace('\\', '/');
        var relative = normalized;

        foreach (var dir in selectedDirs)
        {
            var dirPath = dir.FullPath.Replace('\\', '/').TrimEnd('/');
            var prefix = dirPath + "/";
            if (normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                var lastSlash = dirPath.LastIndexOf('/');
                relative = lastSlash >= 0
                    ? normalized[(lastSlash + 1)..]
                    : normalized;
                break;
            }
        }

        // 清理路径防 Zip Slip
        var safePath = SanitizeRelativePath(relative);
        return Path.GetFullPath(Path.Combine(targetDirectory, safePath));
    }

    private static string SanitizeRelativePath(string relativePath)
    {
        // 替换反斜杠，移除空段，防路径穿越
        var parts = relativePath.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p != "..")
            .ToArray();
        return string.Join(Path.DirectorySeparatorChar.ToString(), parts);
    }
}
```

### Task 4: DragDropService — 拖拽编排

**Files:**
- Create: `Services/DragDropService.cs`

- [x] **4.1 实现 DragDropService**

```csharp
// Services/DragDropService.cs
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Dialogs;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;

namespace MantisZip.UI.Avalonia.Services;

/// <summary>
/// 拖拽后提取编排：检测目标 → 展开目录 → 提取到目标 → 反馈。
/// </summary>
internal class DragDropService
{
    private readonly string _archivePath;
    private readonly ArchiveFormat _format;
    private readonly string? _password;
    private readonly Window _ownerWindow;
    private readonly Models.AppSettings _settings = Models.AppSettings.Load();

    public DragDropService(
        string archivePath,
        ArchiveFormat format,
        string? password,
        Window ownerWindow)
    {
        _archivePath = archivePath;
        _format = format;
        _password = password;
        _ownerWindow = ownerWindow;
    }

    /// <summary>
    /// 拖拽结束后调用：检测目标、提取文件。
    /// </summary>
    /// <param name="selectedItems">用户选中的原始条目（可能含目录）</param>
    /// <param name="allItems">归档全部条目（用于展开目录）</param>
    /// <param name="vm">ViewModel，用于更新状态消息</param>
    public async Task ExecuteAfterDropAsync(
        IReadOnlyList<ArchiveItem> selectedItems,
        IReadOnlyList<ArchiveItem> allItems,
        MainWindowViewModel? vm)
    {
        // Step 1: 检测目标路径
        var (targetDir, status) = DropTargetDetector.DetectTargetDirectory();

        // Step 1.5: 如果检测失败，弹文件夹选择对话框
        if (targetDir == null)
        {
            var dialog = new OpenFolderDialog
            {
                Title = "选择解压目标文件夹"
            };
            var result = await dialog.ShowAsync(_ownerWindow);
            if (string.IsNullOrEmpty(result))
                return; // 用户取消
            targetDir = result;
        }

        // Step 2: 展开选中项（目录→文件）
        var itemsToExtract = DragDropItemExpander.ExpandItems(selectedItems, allItems);
        if (itemsToExtract.Count == 0)
            return;

        // Step 3: 读取冲突处理策略（string 类型，非枚举）
        var conflictAction = _settings.FileConflictAction;

        // Step 4: 获取选中目录用于路径裁剪
        var selectedDirs = selectedItems.Where(i => i.IsDirectory).ToList();

        // Step 5: 用进度窗口解压
        var title = $"正在解压到 {Path.GetFileName(targetDir)}...";
        var pw = new ProgressWindow(title);
        pw.InitCancellation();

        try
        {
            pw.Show();

            if (vm != null)
                vm.StatusMessage = title;

            var progress = ProgressViewModel.CreateBackgroundProgress(pw, p => pw.SetProgress(p));

            await Task.Run(async () =>
            {
                int total = itemsToExtract.Count;
                int completed = 0;

                foreach (var item in itemsToExtract)
                {
                    var ct = pw.CancellationToken;
                    ct.ThrowIfCancellationRequested();

                    var outputPath = DragDropItemExpander.GetExtractPath(item, selectedDirs, targetDir);
                    var dir = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    // 冲突处理（AppSettings.FileConflictAction 是 string）
                    if (File.Exists(outputPath))
                    {
                        switch (conflictAction)
                        {
                            case "skip":
                                continue;
                            case "rename":
                                outputPath = GetUniquePath(outputPath);
                                break;
                            case "overwrite":
                                File.Delete(outputPath);
                                break;
                            // case "ask": 拖拽场景不宜弹窗中断，默认覆盖
                            default:
                                if (File.Exists(outputPath))
                                    File.Delete(outputPath);
                                break;
                        }
                    }

                    await ArchiveEntryExtractor.ExtractEntryAsync(
                        _archivePath, item.FullPath, outputPath, _format, _password, ct);

                    completed++;
                    var pct = (int)((double)completed / total * 100);
                    progress.Report(new ArchiveProgress
                    {
                        PercentComplete = pct,
                        CurrentFile = item.Name
                    });
                }
            }, pw.CancellationToken);

            if (vm != null)
            {
                vm.StatusMessage = itemsToExtract.Count == 1
                    ? $"已解压到 {targetDir}"
                    : $"已解压 {itemsToExtract.Count} 个文件到 {targetDir}";
            }

            // 可选：完成后打开目标文件夹
            if (_settings.OpenFolderAfterExtract)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = targetDir,
                        UseShellExecute = true
                    });
                }
                catch { /* 静默 */ }
            }
        }
        catch (OperationCanceledException)
        {
            if (vm != null)
                vm.StatusMessage = "拖拽解压已取消";
        }
        catch (Exception ex)
        {
            if (vm != null)
                vm.StatusMessage = $"解压失败: {ex.Message}";
        }
        finally
        {
            pw.Close();
        }
    }

    private static string GetUniquePath(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; i < 100; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate))
                return candidate;
        }
        return path; // 兜底
    }
}
```

- [x] **4.2 确认 using 补全**

需要确认：
- `Process` 命名空间：`using System.Diagnostics;`
- `OpenFolderDialog`：Avalonia 自带 `Avalonia.Controls.OpenFolderDialog`，分支已在用 ✅
- `AppSettings`：Avalonia 分支使用 `Models.AppSettings.Load()`（无 `Default` 单例），代码已适配 ✅
- `FileConflictAction`：`AppSettings.FileConflictAction` 为 string 类型，代码中已做字符串匹配 ✅

### Task 5: 修改 MainWindow.axaml.cs — 替换拖拽代码

**Files:**
- Modify: `Views/MainWindow.axaml.cs`

当前 Avalonia 分支的拖拽代码在 `MainWindow.axaml.cs` 的构造函数内（`PointerPressed` + `PointerMoved` 事件处理）。需要改造为：

1. 拖拽时不再急切提取 → 只记录选中项 + 启动 `DoDragDropAsync(自定义格式)`
2. `DoDragDropAsync` 返回后 → 调用 `DragDropService.ExecuteAfterDropAsync`

- [x] **5.1 移除当前急切提取代码**

> Avalonia 分支已确认：`SelectedEntry`、`CurrentArchivePath`、`StatusMessage` 均存在于
> `MainWindowViewModel`，`ArchiveFormatHelper.GetFormat()` 已在 `Models/ArchiveFormatHelper.cs` 中 ✅

找到 `MainWindow.axaml.cs` 中 `PointerMoved` 事件处理内从 `// Create temp directory…` 到 `CleanupDragDropTemp()` 为止的全部代码。（approximate 行范围：当前文件 `PointerMoved` 内部的 `try-catch-finally` 块）

替换为：

```csharp
fileGrid.PointerMoved += async (s, e) =>
{
    if (_dragStartEvent == null) return;

    var pos = e.GetPosition(fileGrid);
    var delta = pos - _dragStartPoint;
    if (Math.Abs(delta.X) < 10 && Math.Abs(delta.Y) < 10)
        return;

    var triggerEvent = _dragStartEvent;
    _dragStartEvent = null; // Prevent re-entry

    var vm2 = DataContext as MainWindowViewModel;
    if (vm2?.SelectedEntry == null) return;
    var archivePath = vm2.CurrentArchivePath;
    if (string.IsNullOrEmpty(archivePath)) return;

    // 保存选中项（支持多选）
    var selectedItems = _dragPreservedSelection ?? new List<ArchiveItem> { vm2.SelectedEntry };
    var allItems = vm2.GetAllRawItems(); // 需要 ViewModel 暴露此方法

    var format = ArchiveFormatHelper.GetFormat(archivePath);
    var password = vm2.GetSessionPassword(archivePath); // 需要 ViewModel 暴露此方法

    // ═══ 折成行模型（拖拽前一次算好，拖拽中不再读写压缩包）═══
    var treeRows = DragConflictPreview.BuildRowModel(selectedItems, allItems, vm2.CurrentFolder);

    // Start drag with custom data format (unrecognized by Explorer)
    var data = new DataTransfer();
    data.Set("MantisZipDragFormat", archivePath);

    _isOwnDrag = true;
    vm2.StatusMessage = "拖拽到 Explorer 或桌面以直接解压";

    // ═══ 启动 Win32 覆盖层（独立线程；主从式多投放区）═══
    using var controller = new OverlayController(overlayHwnd, mainHwnd);
    controller.SetContent(treeRows, vm2.CurrentFolder);
    controller.Start();

    await DragDrop.DoDragDropAsync(triggerEvent, data, DragDropEffects.Copy);

    // ═══ 拖拽结束，销毁覆盖层 ═══
    var hovered = controller.HoveredZone;
    // using 自动 Dispose；hovered 交给 DragDropService

    _isOwnDrag = false;
    vm2.StatusMessage = "检测目标位置...";

    // ═══ 核心改造：DoDragDropAsync 返回后，异步检测并解压 ═══
    var service = new DragDropService(archivePath, format, password, this);
    await service.ExecuteAfterDropAsync(selectedItems, allItems, vm2);
};
```

- [x] **5.2 补充 ViewModel 需要的接口**

> Avalonia 分支已确认：`_allRawItems`（`IReadOnlyList<ArchiveItem>?`，private）和
> `_sessionPasswords`（`Dictionary<string, string>`，private）均在 `MainWindowViewModel` 中存在 ✅

在 `MainWindowViewModel.cs` 中添加：

```csharp
// 供 DragDropService 获取归档全部条目
public IReadOnlyList<ArchiveItem> GetAllRawItems()
{
    // Avalonia ViewModel 已有 _allRawItems 但为 private
    // 方案：改为 internal 属性，或添加显式方法
    return _allRawItems ?? Array.Empty<ArchiveItem>();
}

// 供 DragDropService 获取会话密码
public string? GetSessionPassword(string archivePath)
{
    _sessionPasswords.TryGetValue(archivePath, out var pwd);
    return pwd;
}
```

需要同步修改 `_allRawItems` 的可见性（从 `private` 改为 `internal` 或添加 internal 属性）。

- [x] **5.3 处理多选状态保存**

> Avalonia 分支已确认使用 `Avalonia.Controls.DataGrid`，`SelectedItems` 可用 ✅

当前 Avalonia 分支只处理了 `SelectedEntry`（单选）。需要在 `PointerPressed` 时保存 DataGrid 的多选状态，类似 WPF 版本的 `_dragPreservedSelection`。

在 `MainWindow.axaml.cs` 的 `PointerPressed` 中添加：

```csharp
fileGrid.PointerPressed += (s, e) =>
{
    _dragStartPoint = e.GetPosition(fileGrid);
    _dragStartEvent = e;

    // 保存当前多选状态（DataGrid 的 SelectedItems）
    var grid = s as DataGrid;
    if (grid?.SelectedItems != null && grid.SelectedItems.Count > 1)
    {
        _dragPreservedSelection = grid.SelectedItems
            .OfType<ArchiveItemModel>()
            .Select(m => m.ToCoreItem()) // 需要 ArchiveItemModel 有 ToCoreItem 方法
            .ToList();
    }
    else
    {
        _dragPreservedSelection = null;
    }
};
```

- [x] **5.4 补充 ArchiveItemModel → ArchiveItem 转换**

> Avalonia 分支已确认：`Models/ArchiveItemModel.cs` 有 `FromCore(ArchiveItem)` 但缺 `ToCoreItem()`，
> 字段与 Core `ArchiveItem` 已对齐，可直接添加 ✅

`ArchiveItemModel` 需要添加一个从 ViewModel 转为 Core `ArchiveItem` 的方法，以便 `DragDropService` 能处理：

```csharp
// Models/ArchiveItemModel.cs 中添加
public ArchiveItem ToCoreItem()
{
    return new ArchiveItem
    {
        FullPath = FullPath,
        Name = Name,
        Size = Size,
        CompressedSize = CompressedSize,
        LastModified = LastModified,
        IsDirectory = IsDirectory,
        IsEncrypted = IsEncrypted
    };
}
```

### Task 6: 清理旧代码 — 移除 temp 目录相关

**Files:**
- Modify: `Views/MainWindow.axaml.cs`

- [x] **6.1 移除不再需要的字段和方法**

从 `MainWindow.axaml.cs` 中移除：

```csharp
// 移除这些字段：
private bool _isOwnDrag;          // 不再需要（但暂时保留以防 Window_Drop 判断）
private string? _dragDropTempDir; // ⛔ 不再需要
// _dragStartEvent, _dragStartPoint 保留（拖拽启动所需）

// 移除这些方法：
private void CleanupDragDropTemp()  // ⛔ 不再需要
```

保留 `_isOwnDrag`（仍用于 `DragDrop.DropEvent` 防止自我循环），但作用减弱（因为不再传真实文件路径）。

- [x] **6.2 更新 Window_Drop / DragOver 保护**

> Avalonia 分支已确认：`DragDrop.DropEvent` 使用 `e.DataTransfer.Formats.Contains(DataFormat.File)`，
> 拖入保护逻辑（`_isOwnDrag`）已存在 ✅

### Task 7: 拖拽视觉反馈（主从式覆盖层）

> **2026-11-27 重写**：本节原有的 610 行代码块（`DragOverlayWindow` / `DragPreviewPopup` / `DragPreviewBitmapBuilder` 三个完整实现）**是历史草稿，已全部删除**。原因见下。

**为什么删掉旧代码块**：

| 问题 | 实测证据 |
|---|---|
| 代码里调了不存在的 API | 旧 7.2 的 260 行代码块调 `ResultPreviewService.BuildDragPreview(archivePath, expanded, format)` —— 该重载不存在；真实签名是 `BuildExtractPreview(IEnumerable<ArchiveItem> entries, string destDir, ...)` |
| 属性名不存在 | 旧代码用 `PreviewTreeNode.DisplayName`；真实属性是 `Name` / `DisplayLabel` |
| 与真实实现完全分叉 | 实际落地的是 `Services/OverlayController.cs`（717 行，Avalonia `Window` + 后台线程 `UpdateLayeredWindow`），不是 `DragOverlayWindow`（纯 Win32 + 自建消息循环）；`_trackingThread` 在旧代码里 0 命中、真实代码里 3 处 |
| 整段方案已被否决 | 用户 2026-10-30 与 2026-11-27 两次确认**不做独立预览弹窗** ⇒ `DragPreviewPopup` 永远不会有 |

**Task 7 的实际状态**（按实测重算，不再是「已完成」）：

| 子项 | 原标记 | 实际 |
|---|---|---|
| 7.1 覆盖层基础 | `[x]` | ✅ **真的做了** —— 但落点是 `Services/OverlayController.cs`，不是计划里的 `Services/DragOverlayWindow.cs` |
| 7.2 预览弹窗 + 位图构建 | `[x]` | ❌ **未做** —— `DragPreviewPopup.cs` 不存在；`DragPreviewBitmapBuilder.cs` 曾 0 调用者、**2026-12-17 已删**；且方案已废弃 |
| 7.3 主题资源补充 | `[x]` | ⚠️ **名义完成** —— `DragDropBorderSuccessBrush` 等 6 键在 `ThemeLight.axaml` / `ThemeDark.axaml` 各 3 处，但计划自己写着「仅供未来参考」「Win32 覆盖层无法直接绑定 Avalonia 资源」 ⇒ 纯摆设键 |
| 7.4 Win11 圆角适配 | `[x]` | ❌ **未做** —— `OverlayController.cs` 里 `Dwm` 零命中；`NativeMethods.cs:261` 的 `DwmGetWindowAttribute` 声明与 `:323` 的 `DWMWA_EXTENDED_FRAME_BOUNDS = 9` 均无人调用 |

**Task 7 要做的（按新设计，详见文末「落点冲突预览与多投放区 —— 主从式覆盖层」）**（2026-12-16：7.1–7.7 全部完成）：

| # | 子项 | 涉及文件 | 状态 |
|---|---|---|---|
| 7.1 | 一层冲突判定 + 按结果去重（纯逻辑） | 🆕 `Services/DragConflictPreview.cs` | ✅ |
| 7.2 | `OverlayRender` 从「整段画两遍」改成「逐行画 + 逐行设色」，字号改固定档 | 🔧 `Services/OverlayController.cs` | ✅ |
| 7.3 | 主区域（目标目录 + 树）+ 参数条带 + 悬停判定 + 长宽比自动换边 + 三档降级 | 🔧 `Services/OverlayController.cs` | ✅ |
| 7.4 | 「打开解压窗口」格 + `DragDropChoice` 从松手处传到 `DragDropService` | 🔧 `Views/MainWindow.Thumbnails.cs`、`Services/DragDropService.cs` | ✅ |
| 7.5 | `RunSelectedItemsExtractionAsync` 加 `rootMode` 形参（下游 `SelectedItemsExtractService` 已支持 `stripRoot` / `addRoot`） | 🔧 `Services/ExtractFlow.cs` | ✅ |
| 7.6 | i18n 新 key 三语（实际 8 个：含极小档「默认」格 `DragZone_Default`） | 三份 `Localization/strings.*.json` | ✅ |
| 7.7 | 逻辑测试 + 结构绊线 | 🆕 `tests/MantisZip.UI.Avalonia.Tests/DragConflictPreviewTests.cs` / `OverlayZoneTests.cs` / `DragDropOverlayWiringTests.cs` | ✅ |
| 7.8 | 稳定定位 + 遮挡避让（方案 D） | 🔧 `Services/DragConflictPreview.cs` / `Services/OverlayController.cs` / `Services/NativeMethods.cs` + 🆕 `tests/MantisZip.UI.Avalonia.Tests/OverlayOcclusionTests.cs` | ✅ |

> **实现差异（2026-12-16）**：① 7.6 实际 8 个新 key（计划列 7 个，缺极小档「默认」格的 `DragZone_Default`，已补）；② AlwaysWrap 单顶层撞上时的「`(N)` 计数」未做文本计数——按实际实现，第二层子项逐行缩进显示并带 `⚠` 标记（`OverlayController.AppendTreeLines` + `ResolveSecondLevelInfos`），测试按此口径断言。

> **🔗 与 v0.5.13「拖出给第三方」的串行关系**（2026-12-09 定稿）：Task 7 是那个阶段的**硬前置**，两者不能并行也不能换序 —— 争的是同一处代码的同一个决定。三条争用点（同一渲染路径 `OverlayRender`、同一松手契约 `ExecuteAfterDropAsync`、同一可见性语义）与**开工判据四条**见 [drag-out-virtual-files.md](../未开始/drag-out-virtual-files.md) §4.5.4。**2026-12-25 再编号**：本计划（拖拽收尾）仍为 **v0.5.11**；新增的 v0.5.12 是「启动性能二期」（issue #99），那个拖出阶段顺延为 **v0.5.13**；本文其余「v0.5.10」措辞是当时的排期，串行关系不变。
>
> **对 Task 7 的两处提醒**：① 7.2 的逐行渲染器是那个阶段蓝区分支的**宿主**，改完就是公共基础设施，别在 7.2 里为「整段单色」留兼容路径；② 7.4 的「认不出落点 ⇒ 覆层仍在 + 『打开解压窗口…』唯一可选格 + 不许静默丢弃」是**被写死的语义**，后续任何「认不出就藏覆层」的写法都是回退。

**不再需要的**（旧计划里的，全部作废）：

- ❌ 新建 `Services/DragOverlayWindow.cs`（已被 `OverlayController` 取代）
- ❌ 新建 `Services/DragPreviewPopup.cs`（方案否决）
- ❌ 改造 `Services/DragPreviewBitmapBuilder.cs`（0 调用者，且树改由 GDI 逐行画，不需要位图）
- ❌ 新增 `ThemeLight.axaml` / `ThemeDark.axaml` 的覆盖层颜色键（GDI 绑不了 Avalonia 资源）
- ❌ Win11 圆角（GDI 分层窗口无边框可圆）

> **✅ `DragPreviewBitmapBuilder.cs` 的去留（2026-12-17 已处置）**：它曾 0 调用者。新方案改由 `OverlayController.AppendTreeLines`（`DragDropItemExpander.ExpandItems` + `ExtractPathResolver.ResolveAll` 逐行构建）承担，不再需要位图；**文件与它唯一的 i18n 使用 `Drag_FileCount`（三语各一处）已一并删除**，提交信息注明。`docs/ARCHITECTURE.md` 的引用同步改为 `DragConflictPreview`。

### Task 8: 手动测试验证 [⏳]

> [⏳] 需要可运行的 Avalonia 应用 + 至少一个 Explorer 窗口。覆盖层的三档布局、悬停判定、长宽比换边都**只能在真机上验**（无头测试覆盖不到 Win32 分层窗口）。建议边实现边验证。

- [ ] **8.1 基础拖拽（沿用旧清单，去掉预览弹窗项）**

| 场景 | 预期 |
|------|------|
| 拖一个文件到 Explorer 窗口 | 覆盖层变绿 → 主区域显示目标目录 + 树 → 松手 → ProgressWindow → 文件出现在该目录 |
| 拖到桌面 | 覆盖层变绿 → 检测到桌面路径 → 提取到桌面 |
| 拖到非 Explorer 区域（如 Chrome） | 覆盖层变灰 → `DetectTargetDirectory` 返回 null → **只有「打开解压窗口…」一格可选**（见 8.4） |
| 拖到 #32770 对话框 | 覆盖层变红 → 提示需确认 → 松手走解压设置窗 |
| 拖多个文件（Ctrl+多选） | 主区域树显示展开后的完整结构（受行数上限约束） |
| 拖目录（子文件展开） | 树显示展开后的结构，折叠符号正确 |
| 拖加密压缩包 | 用会话密码提取；密码缺失时走原提示流程 |
| 拖到一半按 Esc | 覆盖层销毁 → StatusMessage 更新，无额外操作 |
| 目标目录已有同名文件 | 按 `AppSettings.FileConflictAction` 处理（与投放区选择无关） |
| `EnableDragExtract = false` | 不启动拖拽 |
| 快速划过多个窗口 | 覆盖层不闪烁（150ms 防抖生效） |
| DPI 150% | 覆盖层大小、位置、字号都正确 |

- [ ] **8.2 三档布局**（改目标窗口尺寸后重新拖）

| 目标窗口尺寸 | 预期布局 |
|---|---|
| 1600×900（常规档） | 竖长条：条带在右侧，主区域树最多 8 行 + 示例路径全显示 |
| 1000×420（常规档，横长） | 横长条：条带在底部，厚度 ≥ 64px |
| 460×340（紧凑档） | 树降到 3 行（只显顶层），条带压成一行纯文字，当前格反色 |
| 300×200（极小档） | 主区域只有一行落点、**不画树**；条带只剩「默认」「打开解压窗口…」两格 |
| 1200×900 → 拖拽中把窗口拉窄到 300 宽 | 覆盖层跟随重排（`UpdatePosition` 每 100ms 重取 `GetWindowRect`） |

- [ ] **8.3 参数条带与悬停**

| 操作 | 预期 |
|---|---|
| 鼠标在**主区域** | 用设置里的默认参数（`ExtractPreserveFullPath` / `ExtractRootMode`） |
| 悬停「保留完整路径」 | 主区域树立即变成 `preserveFullPath=true` 的结构；格子高亮 |
| 悬停「扁平解压」 | 树变成 `preserveFullPath=false` 结构（`currentFolder` 为空时该格**不出现**） |
| 悬停「始终加根」 | 树的顶层变成一个新目录（名字 = 压缩包主名或 `CompressRootName`） |
| 悬停某个格但结果与默认相同 | 该格灰显 + 标注「与默认相同」，**不隐藏**（避免宽度跳变） |
| 在「始终加根」格松手 | 实际落点 = 加根后的路径，与树里显示的一致 |
| 快速在多个格之间移动 | 无闪烁、无「先白后红」（树只在算完后一次性重绘） |

- [ ] **8.4 冲突标记与「打开解压窗口」格**

| 场景 | 预期 |
|---|---|
| 目标目录已有同名顶层项 | 对应行**白字 + 整行半透明红底 + `⚠` 前缀**（不是红字压绿底） |
| 顶层项不存在但更深的子项同名 | **不标冲突**（一层判定即可证明：顶层不存在 ⇒ 整条路径不存在） |
| 目标目录为空 | 全部行无标记 |
| 悬停「打开解压窗口…」格 | 主区域**只写一行说明、不画树**；松手弹出预选了当前条目与目标目录的解压设置窗 |
| 目标检测失败（拖到 Chrome） | 「打开解压窗口…」是**唯一**可选格；松手必弹解压设置窗（不静默丢弃） |
| 拖拽中目标窗口被关闭 | 覆盖层不再高亮，降级为「检测失败」路径 |

- [ ] **8.5 长宽比换边与回退**

| 操作 | 预期 |
|---|---|
| 目标窗口 `w/h ≥ 1.75` | 条带在**底部**，厚度 `max(64, h × 8%)` |
| 目标窗口 `w/h < 1.75` | 条带在**右侧**，厚度 `max(150, w × 12%)` |
| 拖拽中窗口从宽变窄跨过 1.75 | 条带换边一次，无残影（整块重绘） |
| 可用格 > 5（将来参数变多） | 只显示前 5 个，其余不渲染 |

- [ ] **8.6 稳定定位 + 遮挡避让（方案 D，7.8 新增）**

| 场景 | 预期 |
|---|---|
| 目标窗口上方无遮挡 | 投放区 = 整个目标窗口，常规档结构不变 |
| 目标窗口右半被其他窗口遮挡 | 覆盖层整窗 6px 边框 + 约 16% 同色蒙层；投放区退到左侧露出区域并重排；遮挡窗口区域压暗并标注「被 X 遮挡」 |
| 拖拽中另一窗口盖住原投放区 | 自动重选到新的最大空矩形（档位 > 面积 > 靠上 > 靠左）；遮挡消失后下次重选才会换回 |
| 同一目标窗口来回经过（遮挡未变） | 投放区沿用上次锁定矩形，不跳动 |
| 投放区只剩很小一块（< 160×80 / < 320×240） | 按空矩形实际尺寸降档；Bare 档只画投放区单行提示（≥170×20 全提示 / ≥72×18 短提示） |
| 目标窗口极小或被完全遮挡 | 不提崩溃、不画错位；全遮挡时降级 Bare |
| 拖拽中目标窗口移动/缩放 | 锁定矩形不在候选内则重选，覆盖层跟随 |

## 风险

| 风险 | 等级 | 对策 |
|------|------|------|
| `ShellWindows` COM 在某些 Windows 版本/Explorer 配置下不工作 | 🟡 | 回退到弹文件夹选择对话框 |
| **Avalonia `DoDragDropAsync` 阻塞 UI 线程，无法使用 Avalonia 控件做覆盖层** | 🔴 | ✅ 已解决：使用纯 Win32 独立线程覆盖层 |
| Win32 覆盖层窗口生命周期管理（创建/销毁/泄漏） | 🟡 | 严格的 Dispose 模式 + `CancellationToken` + `ManualResetEvent` 同步 |
| DPI 缩放导致覆盖层位置和大小偏差 | 🟡 | 使用 `GetWindowRect`（物理像素）+ 测试多 DPI 场景 |
| 多线程 COM：独立线程需 STA | 🟡 | `Thread.SetApartmentState(ApartmentState.STA)` |
| Explorer HWND 在很多子窗口之间怎么匹配 | 🟡 | ShellWindows 的 HWND 匹配顶层窗口；`WindowFromPoint` 获取的是鼠标下的最上层窗口 |
| 多选时 DataGrid 的 SelectedItems 在拖拽过程中被改变 | 🟡 | PointerPressed 时保存到 `_dragPreservedSelection`；Avalonia DataGrid `SelectedItems` 已确认可用 |
| 提取大量文件时窗口无响应 | 🟡 | 用了 `Task.Run` + ProgressWindow，UI 线程不阻塞 |
| Process.Start 打开文件夹在某些环境中失败 | 🟢 | try-catch 静默 |
| 用户拖拽后等不及解压完成就切走 | 🟢 | ProgressWindow 在任务完成前一直显示 |
| **预览弹窗：ResultTreeView 位图预渲染在 UI 线程阻塞** | 🟡 | 渲染在 DoDragDropAsync 之前、同步测量/布置后一步完成；渲染 300 文件以下应在 50ms 内 |
| **预览弹窗：位图转换 BGRA→HBITMAP 像素格式不兼容** | 🟡 | 使用 `CreateDIBSection` + `Marshal.Copy`，确保与 Avalonia `RenderTargetBitmap` 输出格式一致（32bpp BGRA，top-down） |
| **预览弹窗：Win32 弹窗位置在 DPI 缩放下偏移** | 🟡 | `GetCursorPos` + `SetWindowPos` 使用物理像素，无额外缩放 |
| **预览弹窗：弹出窗口遮挡目标窗口视图** | 🟡 | 弹窗位于鼠标右下 20px 偏移，不覆盖目标窗口本身；如需精细控制可动态计算偏移避免出屏 |
| #32770 对话框路径提取（方案 A：Win32） | 🟡 | `EnumChildWindows` + `GetWindowText` 实现；失败时降级弹文件夹选择框 |
| `MainWindowViewModel` 接口与分支实现不一致 | 🟡 | 已通过审查确认 ✅ 实施时仍建议逐项对照 |

---

## 与现有系统的集成

### 设置项
- `AppSettings.EnableDragExtract` — 控制是否允许从文件列表拖出。取值 false 时 PointerMoved 不启动拖拽（当前 Avalonia 分支已有此逻辑）。
- `AppSettings.FileConflictAction` — 目标文件冲突处理策略（**string 类型**，取值 `"ask"` / `"overwrite"` / `"rename"` / `"skip"`）。
- `AppSettings.OpenFolderAfterExtract` — 解压完成后是否打开目标文件夹。
> **注意**：Avalonia 分支用 `AppSettings.Load()` 创建实例，无 `Default` 单例。

### 密码处理
- 用 `_sessionPasswords` 缓存（已在 ViewModel 中），`GetSessionPassword()` 获取。
- 如果密码不对，`ArchiveEntryExtractor.ExtractEntryAsync` 会抛出异常 → 被 catch → 状态栏显示失败信息。

### 拖拽冲突保护
- `_isOwnDrag` 仍然用于 `DragDrop.DropEvent` 防止自我循环（拖出后拖回窗口）。
- 但仍需保留 `Window_DragOver` 和 `Window_Drop` 的正常功能（从外部拖文件到窗口）。

### 文件列表过滤配合
- `ExpandItems` 方法基于 `_allItems`（所有原始条目）展开目录，不受当前 Filter 影响——与 WPF 版本一致。

---

## 审查对照 & 待定事项

**2026-07-23 审查结论**：Avalonia 移植已完成，以下为审查结果。

### ✅ 已确认（可直接实施）

| 事项 | 确认结果 |
|------|---------|
| `MainWindowViewModel` 接口 | `SelectedEntry`、`CurrentArchivePath`、`StatusMessage` 均存在 ✅ |
| `_allRawItems` | 存在（`private IReadOnlyList<ArchiveItem>?`），需改为 `internal` 或新增方法 |
| `_sessionPasswords` | 存在（`Dictionary<string, string>`，`private`）✅ |
| `DataGrid SelectedItems` | `Avalonia.Controls.DataGrid` 已使用 ✅ |
| `ArchiveItemModel` | 有 `FromCore()`，需补充 `ToCoreItem()` 反向转换 |
| `DragEventArgs.DataTransfer` | 使用 `e.DataTransfer.Formats.Contains(DataFormat.File)` ✅ |
| `ProgressWindow` | `Dialogs/ProgressWindow.axaml.cs` 存在，构造函数支持 title ✅ |
| `OpenFolderDialog` | `Avalonia.Controls.OpenFolderDialog` 可用 ✅ |
| `AppSettings` | 使用 `Models.AppSettings.Load()`（无 `Default` 单例）|
| `ArchiveFormatHelper` | `Models/ArchiveFormatHelper.GetFormat()` 存在 ✅ |
| 主题文件路径 | `Themes/ThemeLight.axaml` / `Themes/ThemeDark.axaml` |
| 拖入保护 (`_isOwnDrag`) | 已在 `MainWindow.axaml.cs` 中使用 ✅ |

### ⬜ 仍待实施时决策

| 事项 | 说明 |
|------|------|
| `_allRawItems` 可见性方案 | 改为 `internal` 属性 vs 新增 `GetAllRawItems()` 方法 |
| 圆角策略 | `DwmGetWindowAttribute` Win11 圆角效果需测试，不稳定则回退矩形边框 |
| 预览弹窗位图渲染 | `RenderTargetBitmap.Render()` 需要控件在 `Measure`/`Arrange` 后调用；确认 `ResultTreeView` 在脱离视觉树时仍可正常渲染 |
| 预览弹窗 BITMAPINFO 对齐 | `BITMAPINFOHEADER` 的 `Marshal.SizeOf` 返回 40 字节（标准 DIB 头大小），实施时需验证 |
| 像素格式匹配 | Avalonia `RenderTargetBitmap.CopyPixels` 输出 BGRA 32bpp top-down；`CreateDIBSection` 设为同格式即不需要颜色转换 |
| 全部测试验证 | 需实际运行时逐项验收 |

---

## Definition of Done

- [⏳] `DropTargetDetector` 能正确检测 Explorer 窗口路径和桌面路径
- [x] 检测失败时弹解压设置窗 — `DragDropService.ExecuteAfterDropAsync` 的 fallback 走 `ExtractSettingsWindow.ShowWithPresetSelectionAsync`（规则 16，不用原生 StorageProvider）
- [x] 多选拖拽展开目录，路径裁剪正确 — DragDropItemExpander 逻辑已验证 (code review)
- [x] 直接解压到目标目录，不走 temp — 代码无 temp 目录引用 (code review)
- [⏳] `ProgressWindow` 在解压期间正常显示进度
- [x] 加密文件使用会话密码解压 — password 参数通过 ArchiveEntryExtractor 传递 (code review)
- [x] 文件冲突处理遵守 `AppSettings.FileConflictAction` — 字符串匹配逻辑已验证 (code review)
- [x] 拖拽取消（Esc）无残留 — `OverlayController` 在 finally 块 `Dispose()`
- [⏳] `OverlayController` 在拖拽期间正确显示绿/红/灰状态
- [x] 覆盖层不遮挡目标窗口内容 — WS_EX_TRANSPARENT + HWND_TOPMOST (code review)
- [ ] 主区域显示目标目录 + 预览树（常规档 ≤8 行 / 紧凑档 3 行 / 极小档不画树）
- [ ] 逐行渲染正确：每行文字、缩进、颜色独立（`OverlayRender` 已从「整段画两遍」改为「逐行画」）
- [x] 覆盖层不遮挡目标窗口内容 — `WS_EX_TRANSPARENT` + `HWND_TOPMOST`（点击穿透，鼠标命中的是下层真实窗口）
- [ ] 大文件树时行模型构建 < 100ms（300 条目）— 需要性能测试
- [x] `OverlayController` 的动画不影响性能 — 后台线程 + 100ms 追踪循环低消耗
- [x] `dotnet build src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj` 通过
- [x] `dotnet test tests/MantisZip.Tests/MantisZip.Tests.csproj` 通过
- [ ] 参数条带三格（保留完整路径 / 扁平解压 / 始终加根）+ 分隔线 + 「打开解压窗口…」格都可用
- [ ] 悬停格子时主区域立即按该格参数重算（切格 0 次文件 IO，内存查表）
- [ ] 长宽比 ≥ 1.75 条带在底部、否则在右侧；三档降级（常规 / 紧凑 / 极小）按尺寸生效
- [ ] 目标检测失败时「打开解压窗口…」是唯一可选格，松手必弹设置窗（不静默丢弃）
- [ ] `dotnet test tests/MantisZip.UI.Avalonia.Tests/MantisZip.UI.Avalonia.Tests.csproj` 通过（含 `DragConflictPreviewTests`）

---

## 方案 C：OLE 虚拟文件拖拽（后续计划）

> **2026-07-31 加入**。方案 A（`SetSystemCursor` 替换 OCR_NO）只是视觉缓解；本方案从根上解决「Explorer 不识别自定义格式 → 光标显示禁止」问题，是拖拽光标的根治路径。

### 背景与动机

Avalonia 12 的 `OleDragSource.GiveFeedback` 固定返回 `DRAGDROP_S_USEDEFAULTCURSORS`（见 [Avalonia 源码](https://github.com/AvaloniaUI/Avalonia/blob/main/src/Windows/Avalonia.Win32/OleDragSource.cs)），即 OLE 每次鼠标移动都用系统光标资源设置默认光标。由此推导出三个事实：

1. 空 DataTransfer / 自定义格式 → Explorer 的 `IDropTarget::DragEnter` 返回 `DROPEFFECT_NONE` → 光标显示禁止（OCR_NO），无法通过格式名解决
2. 定时 `SetCursor` 会被 OLE 在下一次鼠标移动时用默认资源覆盖 → 拖动中闪烁，**不可行**
3. `SetSystemCursor`（方案 A）替换系统资源表本身 → OLE 每次取到的都是替换后的光标，稳定生效；但副作用是全局短暂影响 + 进程崩溃时还原失败会残留

方案 C 完全绕开 Avalonia 的 OLE 拖拽，自实现源侧 OLE 接口，在 `GiveFeedback` 中完全控制光标；升级版进一步暴露 `CFSTR_FILEDESCRIPTOR`/`CFSTR_FILECONTENTS` 虚拟文件格式，让 Explorer 把拖拽识别为真实文件拖拽（显示标准复制光标 + 文件名跟随），并支持松手时按需解压。

### 目标

| 优先级 | 目标 |
|--------|------|
| P0 | 自实现 `IDataObject` + `IDropSource` + `OleDoDragDrop`，`GiveFeedback` 中 `SetCursor(自定义)` + `return S_FALSE`，光标完全可控 |
| P1 | 暴露 `CFSTR_FILEDESCRIPTOR`（`FileGroupDescriptorW`）+ `CFSTR_FILECONTENTS`（`FileContents`，`TYMED_ISTREAM` 延迟渲染）→ Explorer 显示标准复制光标与文件名提示 |
| P1 | 保留现有 OverlayController 视觉高亮（目标窗口三色边框 + 状态文字），二者互补 |
| P2 | 松手时通过 `GetData(FileContents)` 按需解压，取代/补充现有 `ExecuteAfterDropAsync` 路径 |

### 已就绪的基础设施

`NativeMethods.cs` 已含：`DoDragDrop`、`STGMEDIUM`、`GlobalAlloc/GlobalLock/GlobalUnlock/GlobalFree/GlobalSize`、`RtlMoveMemory`、`TYMED_HGLOBAL/TYMED_ISTREAM`、`DV_E_*`、`S_OK`、`RegisterClipboardFormatW`。缺 `IDataObject` / `IDropSource` / `IEnumFORMATETC` 接口定义与实现类。

### 接口骨架（C# COM Interop）

```csharp
[ComImport, Guid("0000010E-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDataObject
{
    void GetData(ref FORMATETC pFormatetc, ref STGMEDIUM pMedium);
    void GetDataHere(ref FORMATETC pFormatetc, ref STGMEDIUM pMedium);
    int QueryGetData(ref FORMATETC pFormatetc);
    int GetCanonicalFormatEtc(ref FORMATETC pFormatetcIn, out FORMATETC pFormatetcOut);
    int SetData(ref FORMATETC pFormatetc, ref STGMEDIUM pMedium, int fRelease);
    void EnumFormatEtc(uint dwDirection, out IEnumFORMATETC ppenumFormatEtc);
    int DAdvise(ref FORMATETC pFormatetc, uint advf, nint pAdvSink, out uint pdwConnection);
    int DUnadvise(uint dwConnection);
    int EnumDAdvise(out nint ppenumAdvise);
}

[ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDropSource
{
    int QueryContinueDrag(int fEscapePressed, int grfKeyState);
    int GiveFeedback(int dwEffect);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
struct FILEDESCRIPTORW
{
    public uint dwFlags;
    public Guid clsid;
    public NativeMethods.SIZE sizel;
    public NativeMethods.POINT pointl;
    public uint dwFileAttributes;
    public long ftCreationTime;
    public long ftLastAccessTime;
    public long ftLastWriteTime;
    public uint nFileSizeHigh;
    public uint nFileSizeLow;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
}
```

### 关键技术点

| 主题 | 说明 |
|------|------|
| GiveFeedback | `SetCursor(hCustomCursor); return S_FALSE;` — S_FALSE 表示 OLE 不干预光标，由源完全控制 |
| QueryContinueDrag | Esc 按下 → `DRAGDROP_S_CANCEL`；左键松开 → `DRAGDROP_S_DROP`（标准键态检查，可复用现有 WH_KEYBOARD_LL Esc 检测思路） |
| IDataObject 最小实现 | 只需实现 `EnumFormatEtc` / `GetData` / `QueryGetData`，其余返回 `E_NOTIMPL`；`EnumFormatEtc` 需提供 `IEnumFORMATETC` |
| FileContents 延迟渲染 | `GetData(lindex=i)` 时用 `IStream` 提供第 i 个条目的解压流（`TYMED_ISTREAM`）；Explorer 在 drop 之后才请求内容 |
| 多文件拖拽 | `FILEGROUPDESCRIPTORW` 一次性列出全部条目；`GetData` 的 `lindex` 区分具体文件 |
| 文件名编码 | `FILEDESCRIPTORW.cFileName` 为 Unicode，天然支持中文文件名 |
| 失败教训 | WPF 版自定义 `System.Windows.IDataObject` 因 WPF OLE 桥内部 bug 崩溃 Explorer（见 AGENTS.md「Custom IDataObject attempt (archived)」）；**Avalonia 无 WPF OLE 桥**，纯 Win32 COM 接口实现可绕开该 bug |
| 光标句柄 | 自定义光标需 `CopyIcon` 持有副本（`LoadCursor` 返回共享句柄）；结束 `DestroyCursor` 清理 |
| COM 生命周期 | CLR COM Interop 自动管理引用计数；实现类需在拖拽期间持有引用防 GC |

### 风险与验收

**风险**
- COM 接口细节 bug（FORMATETC/STGMEDIUM 语义、流式 `IStream` 实现）
- 大文件/多文件时 `FileContents` 流式解压的性能与取消响应
- 加密压缩包在拖拽阶段（描述符阶段）不触发解压，实际内容在 drop 后请求，密码传递链路需保持

**验收标准**
- 拖到 Explorer 任意文件夹显示标准复制光标（非禁止）
- drop 到文件夹后文件按需解压到目标路径（可暂存复用现有 `ExecuteAfterDropAsync` 逻辑）
- 多文件、中文文件名、加密压缩包均正常
- `dotnet build src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj` 通过

### 备注

- 方案 A（`SetSystemCursor`，已实施）作为过渡，不影响本方案的独立性
- 实施时若 Avalonia 版本升级改变了 `OleDragSource.GiveFeedback` 行为（不再返回 `USEDEFAULTCURSORS`），可重新评估是否仍需自实现

---

## 落点冲突预览与多投放区 —— 主从式覆盖层（设计定稿 2026-11-27）

> **状态**: ✅ 已按本节实现（2026-12-16，Task 7.1–7.7 完成；仅剩 Task 8 手工验收）。
> **取代关系**：本节**取代** 2026-10-30 的「落点冲突预览」与「双投放区」两节（那两节的设计已被推翻，历史内容见文末「已废弃设计（存档）」）。
> 定稿要点：覆盖层 = **一个主区域 + 一条参数条带**；主区域显示目标目录 + 预览树，鼠标移到条带某一格 ⇒ 主区域**即时按该格参数重算**；冲突判定**只查一层**（可证明）；三档降级应对小窗口。

### 用户口径（2026-11-27 逐项拍板）

| 决策点 | 结论 |
|---|---|
| 整体形态 | **主从式**：主区域最大（目标目录 + 预览树），其余是**小格子**排成一条，用简短文字表示各自的参数 |
| 格子语义 | 一格 = **同一参数的一个取值**；不是「把不同参数混在一起」 |
| 悬停行为 | 鼠标在主区域 ⇒ 用**设置里的默认参数**；鼠标在某个格子 ⇒ 主区域的目标目录与预览树**立即按该格重算** |
| 树的规模 | 保留树，但**只显示少量节点**（顶层层级，最多 8 行） |
| 冲突检测粒度 | **只查一层**（必要时两层）——理由见下「一层足够」的可证明性 |
| 变体来源 | **第一版硬编码**，不做设置项勾选 |
| 格子标题 | 写**参数名**（「保留完整路径 / 扁平解压 / 始终加根」），结果示例路径放下面一行 |
| 长宽比 | **自动切换**条带方向（不新增设置项） |
| 额外格 | 再加一格「**打开解压窗口**」：松手不解压，直接弹解压设置窗 |
| 打开窗格被悬停时 | 主区域**只写一行说明**，不画树、不算冲突 |
| 目标检测失败时 | 「打开解压窗口」格成为**唯一可选格**（替代现在直接弹窗） |
| 窄窗口 | 三档降级；**极小档只保留「默认」和「打开解压窗口」两格** |
| 树溢出到覆盖层外 | ❌ **不做**（用户 2026-11-27 决定「先不加，等功能完成后再看」），见「风险 / 遗留」 |

### 一层足够 —— 可证明，不是经验

**命题**：若顶层项在目标处都不存在，则该批条目**一定不会产生任何冲突**。

**证明**：`ExtractPathResolver.ResolveRelativePath(entryKey, currentFolder, preserveFullPath, stripRoot, addRoot)` 的输出恒为相对路径，拼上目标目录后形如 `<顶层项>\<其余>`。任何文件要落盘，其**每一级父目录都必须先存在**——而顶层项是这条路径的第一级，其余各级都在它下面。所以顶层项不存在 ⇒ 整条路径不存在 ⇒ 无冲突。∎

**推论（省掉的复杂度）**：

- 顶层项存在 ⇒ 里面**必然**要合并，具体撞几个文件**不改变「该不该提醒」这个结论**（用户原话：「第一层目录就有冲突，那么里面文件是否冲突就没那么重要了」）
- 因此**不需要**「40 次检查预算」「500ms 超时」以及由此产生的 `(N+)` / `(?)` **未知态**——判定结果是确定的，不存在「算不出来」
- 计划原先的「宁可知未知也不能假无冲突」（旧 `:2047`）**不再需要**，因为不再有未知

**唯一的例外**：`AlwaysWrap` 时顶层只有 1 项（根目录名），它撞上后「里面撞几个」才有信息量。若该格被悬停且顶层项是目录，**再枚举一层**补计数——撞上的顶层项通常 ≤2 个，成本可忽略。

### 覆盖层布局

```
┌──────────────────────────────────────────────────────────────┐
│ 拖到此处：D:\Projects                                         │  ← 主区域
│                                                               │
│  ├─ sub/                                                      │
│  │  ├─ ⚠ docs/                                                │     （目标目录 + 预览树）
│  │  │  ├─ ⚠ readme.md                                         │
│  │  │  └─ config.json                                         │
│  │  └─ notes.txt                                              │
│  └─ ⚠ src/                                                    │
├─────────────┬─────────────┬─────────────┬───────┬────────────┤
│ 保留完整路径 │ 扁平解压     │ 始终加根     │       │ 打开解压窗口… │  ← 参数条带
│ D:\P\sub\…  │ D:\P\…      │ D:\P\sub\…  │       │            │
└─────────────┴─────────────┴─────────────┴───────┴────────────┘
                                           ↑ 分隔线：右侧不是参数格
```

**第一版硬编码的格（从左到右）**：

| # | 标题 | 参数 | 说明 |
|---|---|---|---|
| 1 | 保留完整路径 | `preserveFullPath = true` | 与设置项同名（复用 `Settings_Extract_PreserveFullPath`） |
| 2 | 扁平解压 | `preserveFullPath = false` | 新 key `DragZone_Flat` |
| 3 | 始终加根 | `RootMode = AlwaysWrap` | 新 key `DragZone_AlwaysWrap` |
| — | （分隔线） | — | 视觉上把「参数格」与「动作格」分开 |
| 4 | 打开解压窗口… | 不走解压 | 新 key `DragZone_OpenDialog`；被悬停时主区域只写一行说明 |

**格子的取舍（按结果去重）**：

`preserveFullPath` 与 `RootMode` 是**不同的参数**，第一版把它们**并列成三个独立的格**（等价于「选了哪个格就只用那个参数」），不叠加成 2×3 网格——叠加会产生 6 个格子且语义交叉。
仍然需要去重：若 `currentFolder` 为空（从压缩包根目录拖出），`preserveFullPath` 不影响任何路径 ⇒ 去掉「扁平解压」格。若某些格算出的顶层项集合与「默认」完全相同 ⇒ 该格灰显并标注「与默认相同」（不隐藏，避免格子宽度跳变）。

### 长宽比自动切换

不新增设置项，纯几何判断（`OverlayController` 已有目标窗口的 `w` / `h`）：

| 条件 | 条带位置 | 条带厚度 |
|---|---|---|
| `w / h ≥ 1.75` | **底部**横条 | `max(64, h × 8%)` |
| `w / h < 1.75` | **右侧**竖条 | `max(150, w × 12%)` |

- 格子数 2 时平分；3 时第 1 格占 40%（标题最长），其余平分；含「打开解压窗口」格时该格固定占 1/3 宽度并被分隔线隔开。
- 超过 5 格不滚动（覆盖层不是真控件），改为只显示前 5 格。

### 三档降级

覆盖层**铺满目标窗口**（`OverlayController.cs:193-204` 用 `GetWindowRect` 的宽高调 `SetWindowPos`），所以目标窗口多小它就有多小。按 `w × h` 分三档：

| 档 | 条件 | 主区域 | 条带 |
|---|---|---|---|
| **常规** | `w ≥ 480 && h ≥ 360` | 路径行 + 树（≤8 行） | 全部格子 + 示例路径 |
| **紧凑** | `w ≥ 320 && h ≥ 240` | 路径行 + 树降到 **3 行**（只显示顶层项） | 压缩成**一行纯文字**，当前悬停格反色标记；不画示例路径 |
| **极小** | 其他 | **只有一行落点**（`解压到 D:\P…`），不画树 | **只有两格**：「默认」「打开解压窗口…」 |

- 极小档的关键决策：**宁可不给选择，也不给看不清的选择**。三个参数格在这种尺寸下每格仅约 90px 宽，拖拽时难以瞄准；而「默认」与「弹窗口」是唯二仍有意义的选择。
- 极小档悬停「打开解压窗口」时，主区域写「在窗口里选择位置」（新 key，需缩写到当前字号放得下）。
- 三档**共用同一套行渲染器**：把要画的内容组织成 `(text, color, isWarning)` 的行数组，极小幅 1 行、紧凑档 4 行、常规档 10 行。这样 `OverlayRender` 只需从「整段画两遍」改成「逐行画」一次，三档都受益。

### 鼠标命中判定（限制：覆盖层是点击穿透的）

覆盖层窗口创建于 `Views/MainWindow.Thumbnails.cs:427-456`，ex-style 为：

```csharp
WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
```

`WS_EX_TRANSPARENT` ⇒ **鼠标命中测试直接穿过覆盖层**，`DropTargetDetector.DetectTargetDirectory()` 的 `WindowFromPoint` 拿到的永远是下层真实窗口。这是刻意的（松手时 Explorer 才是真正的投放目标），但也意味着：

- **格子不是控件**：没有 hover 样式、没有光标变化、没有点击反馈
- 悬停判定必须**自己算**：`GetCursorPos()` → 减去覆盖层矩形原点 → 与各格矩形比较，在 `RunTrackingLoop` 的 100ms tick 里完成（纯算术，零 IO）

### 数据流与性能

**目标目录的枚举只做一次**：落点变化（去抖 150ms）时 `Directory.EnumerateFileSystemEntries(dir)` 一次，得到 `HashSet<(string Name, bool IsDir)>`（Windows 用 `OrdinalIgnoreCase`）。

**所有格子的路径都在内存里算**：

- 拖拽启动前已把 `DragDropItemExpander.ExpandItems(selectedItems, allItems)` 的结果折成行模型（`Views/MainWindow.Thumbnails.cs` 的拖拽入口），**拖拽中不再读写压缩包**
- `preserveFullPath` 是 `ExtractFlow.RunSelectedItemsExtractionAsync` 的既有每-run 形参，直接传值
- `RootMode` 走 `ExtractRootPlan.Resolve(mode, entries, archivePath)`（**纯函数**，entries 已在手）→ 得到 `(stripRoot, addRoot)`
- 各格的顶层项集合在内存里比对上面的 `HashSet` ⇒ **N 个格子的 IO 成本与 1 个格子几乎相同**

**硬指标**：

| 项 | 预算 |
|---|---|
| 落点变化时的目录枚举 | 1 次/落点（去抖 150ms） |
| 格子间切换 | **0 次磁盘 IO**（只查内存 HashSet） |
| 每 100ms 重绘 | 0 次磁盘 IO（只绘制缓存的行数组） |
| 慢盘 / 网络路径 | 无额外超时——枚举本身在后台线程，切格时读缓存；首次枚举未完成时主区域显示「正在检查…」（新 key），不标红也不标绿 |

**避免「先白后红」闪烁**：目标变化或切格时，先只更新路径行（用户此刻最需要的），树与冲突标记等这次枚举/计算完成后**一次性绘制**，不做「逐行补标记」。

### 行渲染的结构性改造

现状 `OverlayRender`（`Services/OverlayController.cs:315`）是**整段文字一次性 `GdiDrawText` 画两遍**（`:455` 阴影、`:459` 主文字），全程单一颜色。要支持「逐行不同颜色」必须改：

1. 把 `string text` 换成 `IReadOnlyList<OverlayLine>`（`Text` / `Color` / `IsWarning`）
2. 逐行 `GdiDrawText`，每行前后 `GdiSetTextColor`
3. 字号：`:418-426` 的「按 `Math.Min(w, h)` 自适应 36/28/24/20/16px」是为**两行路径**设计的，9 行时会被压到不可读 ⇒ 常规档固定 **13-14px**，紧凑档 12px，极小档按档位单独算
4. 行高 = 字号 × 1.5；树行左缩进按层级 × 16px
5. 冲突行：**白字 + 整行半透明红底 + `⚠` 前缀**（不用红字——`OverlayRender` 的 Success 底色是绿 `0x006BD46B`，红字压绿底红绿色盲不可辨；颜色只做辅助，`⚠` 才是主信号）

### 实现清单

1. **新增** `src/MantisZip.UI.Avalonia/Services/DragConflictPreview.cs`（纯逻辑，不依赖 Win32，便于单测）：
   - `static IReadOnlyList<string> ResolveTopLevels(IReadOnlyList<ArchiveItem> expanded, string currentFolder, bool preserveFullPath, RootDirectoryMode rootMode, string archivePath)` —— 走 `ExtractPathResolver.ResolveAll` 取相对路径的首段
   - `static DragConflictResult Compare(IReadOnlyList<string> topLevels, IReadOnlySet<string> existingEntries)` —— 返回冲突的顶层项名与（可选）子项计数
   - 按结果去重的辅助方法
2. **`src/MantisZip.UI.Avalonia/Services/OverlayController.cs`**：
   - `SetContent(IReadOnlyList<OverlayZone> zones, IReadOnlyList<ArchiveItem> expanded, string currentFolder, ...)` —— 拖拽开始前一次传入
   - 新增 `OverlayZone`（`Title` / `Parameters` / `IsAction` / `IsDefault`）
   - `RunTrackingLoop` 里：算光标落在哪个格 → 切格时只在内存里重算行 → 触发重绘
   - 落点变化时在**后台线程**枚举目标目录（不阻塞 100ms 循环）
   - `OverlayRender` 改逐行渲染（见上）
   - 三档降级、长宽比切换、条带绘制、分隔线
3. **`src/MantisZip.UI.Avalonia/Services/ExtractFlow.cs`**：`RunSelectedItemsExtractionAsync` 加 `RootDirectoryMode rootMode = RootDirectoryMode.Original` 形参（`preserveFullPath` 之后），内部 `ExtractRootPlan.Resolve` 后传给 `SelectedItemsExtractService.ExtractEntriesAsync(... stripRoot, addRoot ...)`——**下游已支持这两个形参，只差这一层透传**。
4. **`src/MantisZip.UI.Avalonia/Services/DragDropService.cs`**：`ExecuteAfterDropAsync` 增加 `DragDropChoice? choice = null`（记录松手时悬停的格），据此决定：
   - `choice.IsAction`（打开解压窗口）⇒ 直接走**现有**的兜底分支（`:78-97` 的 `ExtractSettingsWindow.ShowWithPresetSelectionAsync`），**不新增执行路径**
   - 否则把 `choice.PreserveFullPath` / `choice.RootMode` 传给 `ExtractFlow.RunSelectedItemsExtractionAsync`
   - `choice == null`（未进入任何格）⇒ 沿用设置的默认值
5. **`src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs`**：拖拽入口把「展开后的条目 + `currentFolder` + 目标窗口尺寸」交给 controller；松手后把 `controller.HoveredZone` 传给 `DragDropService`。
6. **i18n**（三份 json）：
   - 新 key：`DragZone_Flat`（扁平解压 / Flat）、`DragZone_AlwaysWrap`（始终加根 / Always add root）、`DragZone_OpenDialog`（打开解压窗口… / Open Extract dialog…）、`DragZone_OpenDialogHint`（在窗口里选择位置 / Choose the location in the dialog）、`DragZone_SameAsDefault`（与默认相同 / Same as default）、`DragOverlay_Checking`（正在检查… / Checking…）、`DragOverlay_MoreItems`（…另 {0} 项 / …and {0} more）
   - 复用既有：`Settings_Extract_PreserveFullPath`、`DragOverlay_TargetPath`
   - `LocalizedStrings` 白名单（若相关 VM 有）与三语同步
7. **测试**：
   - `tests/MantisZip.Tests/` 或 `MantisZip.UI.Avalonia.Tests/DragConflictPreviewTests.cs`：一层判定（顶层全不存在 ⇒ 无冲突、顶层存在 ⇒ 冲突）、`currentFolder` 非空时的顶层名、`StripRoot` / `AddRoot` 影响、`AlwaysWrap` 只有一个顶层项、按结果去重、`(N)` 计数
   - `OverlayZoneTests`：长宽比阈值命中、三档阈值、格子矩形计算（左右上下各 2 例）
   - 结构级绊线（照仓库既有做法）：`ExtractFlow.RunSelectedItemsExtractionAsync` 必须有 `rootMode` 形参；`DragDropService` 里「打开解压窗口」分支必须调用 `ExtractSettingsWindow.ShowWithPresetSelectionAsync`（钉死「不新增执行路径」）
8. **手工验收**（Task 8 重写）：三档尺寸各验一遍、四个格子的悬停效果、极小档两格、「打开解压窗口」格、目标检测失败时该格为唯一选项、长宽比跨阈值时条带换边。

### 工时重估（2026-11-27）

| 阶段 | 工时 |
|---|---|
| `DragConflictPreview` 纯逻辑 + 单测 | 3-4h |
| `OverlayRender` 逐行渲染改造 | 4-5h |
| 多投放区（条带 / 悬停 / 长宽比 / 三档 / 分隔线） | 6-8h |
| 「打开解压窗口」格 + `DragDropChoice` 透传 | 1-2h |
| `ExtractFlow` 加 `rootMode` 形参 | 1-2h |
| i18n（7 个新 key 三语） | 0.5-1h |
| 测试（逻辑 + 结构绊线） | 4-5h |
| 手工验收 | 2-3h |
| **合计** | **约 22-30h** |

> 原 `docs/PLAN.md` 写 10-14h 是按「覆盖层两行字 + 简单双区」估的；实际含逐行渲染改造、三档降级、四格条带与参数透传，按上表重估。`docs/PLAN.md` 已同步改为 22-30h、阶段工时 29-42h。

### 风险 / 遗留

| 项 | 说明 |
|---|---|
| **树溢出到覆盖层外** | 用户 2026-11-27 明确**先不做**。技术代价见当时的评估：覆盖层矩形被 `SetWindowPos` 钉死在目标窗口上（`OverlayController.cs:193-204`），外扩要重算整块背景填充（`:365-391` 按整个 `w × h` 逐像素填）、重画边框、并处理「光标落在溢出区算哪个窗口」的歧义；且会遮住邻近窗口。**等功能完成后再评估** |
| 覆盖层遮住目标窗口文件名 | 常规档树 ≤8 行（约 150px 高），已有现象，用户接受「够用」 |
| 格子不是控件 | `WS_EX_TRANSPARENT` 决定没有 hover / 点击反馈，只能靠主区域内容变化传达「参数变了」；必要时在条带上方加一行细提示 |
| 条带压住底部投放区 | 条带贴在目标窗口底部时，那里本来就是用户可能想丢东西的位置。缓解：厚度压到 `max(64, h×8%)`；且悬停格子时主区域标题明显变化（`拖到此处：D:\Projects（扁平）`） |
| 目标检测失败时的行为变更 | 从「直接弹解压设置窗」改成「极小档只有『打开解压窗口』一格可选、常规档仍显示全部格但主区域写『无法识别目标目录』」。**不新增执行路径**，仍走 `DragDropService.cs:78-97` 的现有分支 |
| 执行侧与预览解耦 | 实际落盘仍走 `ExtractFlow.RunSelectedItemsExtractionAsync`（Ask 弹冲突框），本次不改执行语义 |

### 稳定定位 + 遮挡避让（方案 D，2026-12-21 落地）

> **状态**: ✅ 7.8 已实现并通过单测/构建（用户 2026-12-21 确认原型方案「就是这个。做吧」）。

**问题**：拖拽经过的窗口常被其他窗口挡住一部分，原来的固定几何会让投放区/条带压在遮挡窗口下面、看不见；且每次经过窗口都重算导致投放区跳动。

**方案 D**（交互原型 `docs/prototypes/drag-overlay-occlusion-avoid.html`）：

- **稳定定位**：对每个目标窗口记住上一次的投放区（`OverlayController._lockByWindow`，每目标窗口一份，`SetContent`/`Stop` 清空）。下次更新时，只要锁定矩形仍是无遮挡候选就沿用；被新遮挡吃掉（或窗口移动/缩放）才重选。重选规则 `OverlayOcclusion.ChooseStable`：档位高者优先 → 面积大者优先 → `Y` 小者优先 → `X` 小者优先。
- **遮挡避让**：取目标窗口矩形，减去其上层窗口（`GetWindow(GW_HWNDPREV)` 枚举，可见、非最小化、非 DWM cloak；裁剪到目标窗口内）后的**最大空矩形集合**（坐标压缩扫描，`OverlayOcclusion.MaximalEmptyRects`），并按所选空矩形的尺寸走三档阈值（≥480×360 常规 / ≥320×240 紧凑 / ≥160×80 极小，否则 Bare）。
- **视觉**：整窗 6px 同色边框 + 固定约 16% 同色蒙层（不再呼吸）；遮挡块用半透明暗色覆盖 + 1px 灰边 + 标签（足够大时）；投放区不单独铺底色/边框，格子用 1px 白色 20% 描边 + 轻微同色提亮，悬停反白；Bare 档只在投放区画居中单行提示（≥170×20 全提示、≥72×18 短提示）。**2026-12-22 调整**：两样式下非悬停投放格统一用独立蓝灰底板（`rgba(48,60,82,.78)`）+ 白色 30% 圆角描边，遮挡块改为更深的近黑（`rgba(10,13,19,.82)`），避免投放格与遮挡块同色。
- **代码**：`Services/DragConflictPreview.cs` 新增 `OverlayRect` / `OverlayOccluder` / `OverlayBlock` / `OverlayPlacementResult` / `OverlayOcclusion`（`Compute` / `Intersect` / `MaximalEmptyRects` / `ChooseStable`）；`Services/OverlayController.cs` 在 `UpdatePosition` 里算 placement 并把 `OverlayPlacementResult` 传进 `RenderFrame`，新增 `CollectOccluders`、`GetWindowLabel`、`BlendRoundedRect`、`BlendRoundedRectBorder`；`Services/NativeMethods.cs` 新增 `GetWindow` / `IsWindowVisible` / `IsIconic` / `DwmGetWindowAttributeInt`（`GW_HWNDPREV` / `DWMWA_CLOAKED`）。
- **i18n**：三语各 3 个新 key：`DragOverlay_OccludedBy`（被 {0} 遮挡 / Occluded by {0}）、`DragOverlay_BareHintFull` / `DragOverlay_BareHintShort`（极小档单行提示）。
- **测试**：🆕 `tests/MantisZip.UI.Avalonia.Tests/OverlayOcclusionTests.cs` 20 例（无遮挡/目标外/相切、左右上下遮挡裁剪、档位优先于面积、面积/y/x 稳定排序、锁定沿用与失效重选、最大空矩形不变量与全遮挡、Bare 阈值/布局降级）。

---

## 后续任务：第三方文件管理器目标路径识别（通用适配器引擎 + 配置适配器）

> **状态**: 📋 待排（2026-12-29 按用户确认补入本计划；**不属于 v0.5.11 验收**，Task 1–8 的范围与完成口径不变；排期时再定版本号）。
>
> **用户决策**: 2026-12-29 用户确认把 Arke（已真机只读验证）、Total Commander（待实机验证）、Directory Opus（待实机验证）纳入拖入路径识别的后续适配对象；同日确认实现形态为 **通用适配器引擎 + 三份随包配置适配器**，不再为每个软件写 C# 解析器（**一期只做配置化，不引入脚本**）。脚本留作将来配置确实无法表达时的逃生口，不在本期实现。拖入识别与 v0.5.13「拖出给第三方」是两件不同的事。同日用户进一步确认收紧安全模型：**内置配置只读内嵌、用户适配器默认禁用并逐个授权**，授权绑定文件内容哈希与能力集合（见下）。
>
> **范围**: 只给现有「拖入直接解压」增加配置驱动的第三方目标路径适配：引擎提供与具体软件无关的通用原语，配置只声明匹配与查询步骤，目标仍是对方当前活动文件夹。不得写软件专用原语（不允许出现 `arke_query` / `total_commander_path` 之类的引擎操作）；不做拖出、不改变对方状态、不改变 Explorer/桌面/#32770 的既有路径与回退；通用 UIA 框架、脚本接口、在线下载/适配器市场不在本期；安全模型见下（内置只读、用户适配器默认禁用并逐个授权），设置窗只新增最小的「适配器」管理区，不做通用插件管理器。

### 总体设计：通用适配器引擎 + 配置适配器

- **数据流**：目标窗口 → 既有 Explorer/桌面/#32770 原生识别（优先且不变）→ 配置适配器 registry 匹配（目标窗口及祖先链）→ 执行该配置的步骤流水线 → 校验最终路径是已存在的本地盘符/UNC 目录 → `Success` / `Warning` / `None`。成功走现有直接解压；命中适配器但查询/解析失败返回 `Warning`（红框，松手回退解压设置窗）；没有任何适配器命中才是 `None`。
- **配置模型**：每个适配器一个 JSON 配置文件，含 `schemaVersion`、`id`、可选 `name`、`priority`、`match`、可选 `timeoutMs` / `cacheTtlMs`、`capabilities`、`steps` 与 `output`（`capabilities` 为用户适配器申请的能力组，内置配置的能力随程序固定）。`match` 只做声明的匹配（窗口类、进程名等，目标窗口及祖先链）；上下文向步骤提供原始目标句柄、命中的顶层窗口句柄、进程信息、窗口类与祖先链。步骤按顺序执行，各有 `id`、`op` 与有类型的参数，可以引用上下文或前面步骤的输出。
- **表达力边界**：只做有限步骤 + 简单 `when`（比较/存在/非空）与 `select`/值映射，不做循环、回跳、任意表达式、eval 或动态代码；未知版本、未知 op、未知字段/参数错误都让该配置无效，不执行半截流程。DSL 不能膨胀成另一门编程语言；发现覆盖不了的软件时先评估能否补一个**通用**原语，不写软件专用操作。
- **加载与内置配置**：内置三份配置作为程序内嵌只读资源编译进程序，不放用户可写目录，也不可由用户配置覆盖；用户配置放 `AppSettings.DataDir/adapters/`（`%LOCALAPPDATA%\MantisZip\adapters\`，路径运行期现取，不写死）。用户配置 `id` 与内置或其它用户配置冲突一律拒绝加载并记日志。用户配置和设置区状态在启动/手动重新扫描时读取并做严格 schema 校验，坏配置记日志、标为无效，不影响启动和既有拖拽。
- **匹配优先级**：Explorer/桌面/#32770（原生，最高）→ 内置三份只读配置（固定顺序）→ 已授权用户适配器（`priority` 降序、`id` 序数升序）。只执行第一个命中的适配器；命中后失败即 `Warning`，不静默改试其它适配器。用户适配器不能越过内置或覆盖内置匹配的窗口；未知窗口且无用户适配器命中才是 `None`。
- **安全模型**：外部配置不是受信代码，而是待授权的小插件；所有用户适配器默认禁用，只有用户在设置窗确认后才参与匹配。保护目标是防止未授权配置静默执行、覆盖内置适配器，或把用户拖给内置程序的内容重定向到别处；同用户恶意进程（它能任意执行）不在防御范围。配置仍可声明匹配、查询与最终目录——启用一个用户适配器意味着信任它决定拖拽目标目录，确认界面必须明示。
- **能力声明与执行强制检查**：配置的 `capabilities` 只是申请，授权来自用户确认记录；执行器逐 op 强制检查已授权能力，未声明/未授权的 op 被拒，该适配器不能生效。① `windowQuery`：向命中窗口及其同进程子窗口发送消息/COPYDATA、读取窗口文本；确认界面提示“可向匹配到的程序发送窗口消息（可能改变其状态）并读取文本”；目标只能是命中窗口或同进程窗口/查询返回句柄，不能向任意进程/HWND 发送。② `programRun`：只读定位并隐藏运行已批准的 helper；确认界面显示可执行文件路径/解析规则（Opus 为 `<匹配进程目录>\dopusrt.exe`）及参数用途；参数数组不走 shell，工作目录限程序目录或引擎临时目录；`readTextFile` 只能读引擎为本次查询创建的临时文件（唯一随机名、`finally` 清理）；不提供任意文件读写、网络或注册表写入。纯内存 JSON/XML/字符串解析不需授权。
- **授权持久化与失效**：用户在设置窗确认后，把 `id` + 配置文件 SHA-256 + 已授权能力集合记入数据目录下的授权记录（路径运行期现取）；只有哈希和能力都匹配的配置才启用。配置被修改/替换、能力声明变化后旧授权在重新扫描时立即失效、最迟下次启动失效，必须在设置窗重新确认；禁用或删除后立即不参与匹配。启动/重新扫描只读取和校验，不自动启用任何新配置。
- **最小设置区**：设置窗只新增「适配器」区：列出内置只读适配器（不可禁用）与用户目录配置（文件名、路径、状态：待确认/已启用/已禁用/无效、声明能力与程序），提供查看详情、启用/停用、打开适配器目录、重新扫描；启用必须经确认框明示上述能力与风险，确认后保存授权并立即按新状态匹配/生效。**不做在线下载/安装、适配器市场、热重载或文件监听，也不自动下载任何配置**；相关新增文案按规则 13 进三语。加载/校验失败只记日志，不弹启动期错误框。
- **通用原语集（按三份配置的实际需要收敛，不预造用不到的能力）**：
  - 匹配/上下文：窗口类、进程名、可执行文件路径/目录、祖先链；为命中窗口解析 helper 程序（`dopusrt.exe`）。
  - Win32：`sendMessage`（`SendMessageTimeout`，整数/句柄/文本返回，含 `WM_GETTEXT` 读取控件文本）；`copyDataRequest`（引擎管理的隐藏顶层接收窗、独占 STA 消息循环、`dwData`、请求载荷、回复文本、串行化与超时）。
  - 命令/临时文件：隐藏执行外部程序（`UseShellExecute=false`、参数数组不走 shell、工作目录限程序目录或引擎临时目录、超时、标准输出或临时文件）、每次查询唯一临时文件占位符与 `finally` 清理、`readTextFile` 仅读引擎创建的临时文件（编码/大小上限）。
  - 解析/变换：JSON 字段选择与列表按字段过滤（布尔/等值）；XML XPath 与节点/属性筛选；十六进制字符串规范化/数值比较、`trim`、简单映射/条件选择。
- **统一结果**：`output` 取步骤输出的字符串；引擎不替配置猜路径，只做非空与现有 `Directory.Exists`/路径口径的最终校验。用户可见文案一律沿用本地化资源（如 `DragOverlay_NoPath` 或新的三语 key），配置不能提供 UI 文案；任何超时、异常、空/多结果、坏格式都收敛为 `Warning`，不抛到 UI 线程。

### Arke：官方 Integration API（已真机只读验证）

**验证方式**：Arke 0.15.2（2026-12-28 发布）已在本机运行；我阅读了官方 `docs/integration.md`（v1）与实现，并用 PowerShell 探针只读查询了正在运行的 Arke 窗口，没有改动 Arke 的文件或界面。验证记录：

- `arke.exe --api -` 输入 `{"v":1,"cmd":"state","selection":false}` 可拿到窗口、标签、窗格与 `location`，一次约 90ms（子进程启动成本）。
- 直接向 Arke 主窗发 `WM_COPYDATA`（`dwData=0x454B5241`）同一请求，一次往返约 1ms；官方文档明确这是给对话框/热键用的快速通道。
- 官方协议要点：
  - 主窗类名 `ArkeWindow`（菜单/提示是 `ArkeWindow.Popup`，查找主窗时不会误中）。
  - 请求：向 Arke 主窗 `WM_COPYDATA`，`wParam` = 自己接收回复的窗口，`COPYDATASTRUCT.dwData = 0x454B5241`，`lpData/cbData` = UTF-8 JSON `{"v":1,"cmd":"state","selection":false}`（末尾 NUL 可选）。Arke 在处理时向 `wParam` 回送一个 `WM_COPYDATA`（同 `dwData`，UTF-8 JSON 无 NUL），返回 `TRUE`。文档要求用 `SendMessageTimeout(..., SMTO_ABORTIFHUNG)`，对方忙时不挂住调用方。
  - `state` 回复：`{"v":1,"windows":[{"hwnd":"0x...","active":true,"tabs":[{"active":true,"panes":[{"active":true,"location":{"kind":"folder","path":"E:\\"}}]}]}]}`。`windows` 按 Z 序前到后；每个窗口含全部 tabs，每个 tab 含全部 panes（`selection` 默认返回选中项，**请求时置 `false`**，避免选中几千项时回包到几 MB 并阻塞 Arke 窗口线程）。每个层级恰有一个 `active:true`；带上方面板时另一侧显示的标签为 `beside:true`（且非 active），跟随 active 即可。
  - `location.kind`：只有 `"folder"` 带可用的文件夹 `path`（含盘符、UNC 共享）；`remote`（url）、`search`（结果）、`archive`（内部文件夹无外部可打开路径）、`home`、`recycle_bin`、`other` 均**不是**可用文件夹，按无文件夹处理。官方明确「需要‘一个可用的文件夹路径’的工具，取 active pane 且 `kind == "folder"` 的 path，其余视为没有」。
  - 协议保证 v1 只增字段/命令/`location.kind` 不删改，未知字段应忽略；但未来新增的 kind 仍按「非 folder 即无文件夹」。
- **配置如何表达（只用通用原语）**：`match` = `ArkeWindow`；`copyDataRequest` 用 `dwData=0x454B5241`、上面的 `state` 载荷，发往 `matchedHwnd` → `json.select` 在 `windows` 中按 `hwnd` 与目标句柄数值相等找到对应窗口 → 选 `tabs` 中 `active==true` → 选其 `panes` 中 `active==true` → 要求 `location.kind=="folder"`、`path` 非空 → `output` 取 `path`。**不要**用「选中项」或鼠标下条目当目标：拖拽落点就是活动窗格当前文件夹。
- **`copyDataRequest` 原语实现注意**：回复是 Arke 发给请求里 `wParam` 的窗口消息，所以不能只发完就在无消息泵的线程上阻塞等。引擎需要一个长期存在、**独占 STA 线程**（`Application.Start` 风格消息循环）创建的隐藏顶层窗口作为接收端（message-only window 的探针没有成功；用隐藏顶层窗口可）。协议没有请求 id，同一接收窗口必须**串行化**查询：一次只允许一个未完成请求，收到回复/超时后释放；整体加锁并限定等待上限（如 100–250ms 级别的 `SendMessageTimeout` + 等回包超时），超时/对端不响应/非 Arke 一律 Warning。进程退出时关闭隐藏窗并退出该线程。所有 `WM_COPYDATA` 回复数据拷贝出来再解码，不持有对端指针。**不要**为了省事在每次检测都启动 `arke.exe --api` 子进程（90ms 级 + 进程开销）。
- **权限**：文档说明 Windows 的 UIPI 禁止非提权程序向提权程序发 `WM_COPYDATA`；Arke 以管理员运行而 MantisZip 没有时查询会失败，按 Warning 回退解压设置窗即可，不为本任务自动提权。
- **解析/判定归通用能力**：JSON 解析、`active`/`folder` 筛选、十六进制数值比较是实现给 `json.select`/比较步骤的纯函数，用官方文档样例和自造样例单测；配置不含代码。

### Total Commander：窗口消息（仅文档核实，未本机实测）

- 本机未安装 TC，以下来自社区 Wiki 的 [WM_USER](https://www.ghisler.ch/wiki/index.php?title=WM_USER) 与 [读取活动路径示例](https://www.ghisler.ch/wiki/index.php?title=AutoHotkey:_Paste_TC%27s_active_path_anywhere)，**实施前必须在真机 TC 上验证**（最新 11.58，页面显示 2026-12-28 发布，安装包已确认可下载但未执行安装）。
- 主窗口类名 `TTOTAL_CMD`；TC 9.0（2016-06-08）起支持向主窗发私有消息 `WM_USER+50`（十进制 `1074`）查询：
  - `wParam=1000`：返回活动面板（`1`=左、`2`=右）。
  - `wParam=9/10`：返回左/右路径显示控件的窗口句柄（`lParam=0`，用 `SendMessage` 类调用）；对返回的控件句柄 `WM_GETTEXT` 读出路径文本，再按活动面板取左/右。界面上「当前路径」控件是否随标签页切换自动显示活动标签页当前目录、`WM_GETTEXT` 是否得到未截断的完整路径，是首个实机验证点。
  - `WM_USER+51`（`1075`）+ `wParam=2029`（`cm_CopySrcPathToClip`）可把活动路径复制到剪贴板，但会改写用户剪贴板且依赖消息时序，**不作为首选/默认回退**；只有实机证明路径控件方案不可行且用户明确接受剪贴板副作用时才评估。
- **配置如何表达（只用通用原语）**：`match` = `TTOTAL_CMD`；`sendMessage` 发 `1074`/`wParam=1000` 取活动侧 → `sendMessage` 取左/右控件句柄（`9`/`10`）→ `select` 按活动侧（1→左、2→右）选句柄 → `window.getText`（`WM_GETTEXT`）读路径 → `trim` → `output` 取路径。活动侧为 0/未知、句柄为 0、文本为空或不是目录都经步骤校验/引擎最终校验转为 `Warning`。
- **能力边界**：只能拿「活动面板的当前标签页」的当前目录；TC 的隐藏标签页/另一面板的其他标签没有对应查询消息（通过切换标签去读会造成界面闪动并破坏用户状态，不做）。这已足够作为拖拽落点。
- **失败/降级**：同一套 `Success` / `Warning` 语义。消息返回 0/无效句柄、窗口/控件不存在、`WM_GETTEXT` 为空、不是现有本地文件系统目录（如归档/插件虚拟路径、FTP 等特殊面板）→ `Warning`；仍走解压设置窗。不要把解析窗口标题当主路径（用户可关/改标题，虚拟目录和标签会误判）。
- 社区 Wiki 明说 TC 本身不提供脚本，外部程序靠这些私有消息控制；这不是像 Arke 那样有版本化契约的正式 API，需把对 TC 版本变化的兼容失败收敛到 Warning。

### Directory Opus：DOpusRT `/info ...,paths`（仅文档/论坛核实，未本机实测）

- 本机未安装 Directory Opus：没有 `opus.exe` / `dopusrt.exe` 进程，常见安装目录与注册表卸载项均不存在；以下来自官方 [DOpusRT 参考](https://docs.dopus.com/doku.php?id=reference:dopusrt_reference)、[Retrieving File and Folder Information](https://docs.dopus.com/doku.php?id=reference:dopusrt_reference:retrieving_file_and_folder_information) 与官方论坛的 [XML 字段示例](https://resource.dopus.com/t/how-to-get-the-current-destination-path-selected-item-via-dopusrt/44561) / [字段讨论](https://resource.dopus.com/t/parsing-the-content-of-filelist-txt/19162)，**实施前必须在真机安装 Directory Opus 并验证**。
- 查询入口：`dopusrt.exe /info <临时输出XML路径>,paths`（官方语法 `/info <输出文件>,<命令>[,参数]`；`paths` 无参数，列出所有 Lister 的路径）。`dopusrt.exe` 位于 Directory Opus 主程序目录；运行中的 `dopus.exe` 路径/安装位置可查，不能只写死 `C:\Program Files\...`。外部调用用隐藏进程（`UseShellExecute=false`、`CreateNoWindow=true`），等进程退出后再读 XML；每次唯一临时文件、超时上限、`finally` 删除，查询串行化。
- 回复 XML 示例：`<results command="paths" result="1"><path active_lister="1" active_tab="1" lister="0x404c8" side="1" tab="0x1404e4" tab_state="2">C:\Users\...\Documents</path>...</results>`。`path` 元素文本是目录；论坛实测的属性语义：`lister` = 该 Lister 的窗口 ID，`active_lister` = 当前前台 Lister，`tab` = 标签句柄，`side` = 1 左/上、2 右/下，`tab_state` = 1 源/活动侧、2 目标/非活动侧，`active_tab` 出现在当前显示侧可见标签上（隐藏标签没有 `tab_state` / `active_tab`）。**`lister` 是否等于顶层 Win32 HWND、`active_tab` 与 `tab_state` 在单/双窗格与隐藏标签下的精确定义，都需真机确认**；不要用 `display_path`（论坛示例可能被省略号截断），取元素文本。
- **配置如何表达（只用通用原语）**：真机确认 Lister 的窗口类名/进程后写入 `match`（引擎不硬编码它）；查询步骤：从匹配进程的目录/安装位置解析 `dopusrt.exe` → `exec` 用 `--隐藏进程 + 临时文件占位符`，参数为 `/info` 与 `<临时文件>,paths`，设超时 → `readTextFile` 读 XML → `xml.select`/筛选先按目标 Lister 句柄匹配 `lister`（判断方式按真机结果定：HWND 数值/十六进制规范化或其它已验证字段，不能猜）、再选 `tab_state="1"` 且带活动可见标记 `active_tab` 的 `path` → `output` 取元素文本。不按前台 `active_lister` 限定目标：拖拽目标可以是非前台 Lister。
- **能力边界与降级**：只拿「活动 Lister 当前显示的活动侧当前标签页」的目录；目标侧标签不是落点。集合（`coll://`）、FTP/网络虚拟目录、搜索、压缩包/插件虚拟路径等即使有文本也不当作本地目录（按现有 `Directory.Exists`/路径判定口径）→ `Warning` → 红框 → 松手回退解压设置窗。调用者与 Opus 提权状态不一致时可能查询失败（官方论坛 54131），同样按 `Warning`，不自动提权。`dopusrt` 不在、进程超时/非零退出、临时文件缺失/坏 XML、`result!="1"`、找不到对应 `lister` 或活动标签 → `Warning`。不解析窗口标题，不把内部 `.oll` 状态文件当 API。
- **性能边界**：`dopusrt.exe` 子进程 + 临时 XML 的开销需实测（预计明显高于 Arke 的 1ms 窗口消息）；不要按覆盖层约 10Hz 的节奏每帧启动。只在目标窗口变化或短 TTL 到期时重查，松手时强制重查，覆盖层显示用最近一次结果；进程超时不能卡住 OLE 拖拽/UI 线程。

### 公共接线与一致性

- **统一门面**：`DropTargetDetector.FindRecognizedAncestor` / `TryGetExplorerPath` 的既有类名硬编码只保留 Explorer/桌面/#32770；之后调用新的统一适配器门面（如 `Services/ExternalTargetResolver`，名字实现时定）匹配并执行配置。`OverlayController.ClassifyWindow` 的既有分派也走同一个门面，**禁止**在覆盖层与松手入口各写一份解析/判定，也不把 `ArkeWindow` / `TTOTAL_CMD` / Opus 类名加进 switch。成功路径用于 `OverlayController` 的 `displayPath` 与 `DragDropService` 的 `targetDir`。
- **查询节奏与缓存**：覆盖层追踪线程约 10Hz 调 `ClassifyWindow`；Arke/TC 是跨进程窗口消息，Directory Opus 还要启动 `dopusrt.exe` 并写临时 XML。引擎按目标窗口 + 适配器做 TTL 缓存（默认 TTL 短、配置可设且封顶；Arke/TC 例如 150–250ms，Directory Opus 按实测查询耗时定且禁止 10Hz 启动），覆盖层只读缓存；**松手时强制绕过缓存重查**，避免用过期的标签/面板路径解压。切换 Arke 标签、TC 面板或 Opus 活动侧/标签后，覆盖层应在下一个刷新点/不超过对应 TTL 更新。同一适配器的查询（尤其 CopyData 接收窗/子进程）串行化，超时不能堆积或卡住 UI；旧请求结果不得覆盖更新的强制重查结果。
- **结果语义**：识别到匹配适配器但取不到合法文件夹时返回 `Warning` 而不是 `None`，保持「识别到但无法取得路径 → 红框 → 松手回退设置窗」的现有可解释行为，不静默丢。网络路径可能暂时不可达：沿用现有 `Directory.Exists` / 路径判定口径（与 Explorer 分支一致）；不要把不可验证的路径当 Success 直接解压失败。若因网络慢误判为 Warning，回退设置窗由用户处理，可接受。
- **不改的范围**：不改变 `OverlayController` 的交互模型（整窗框 + 主从式投放区 + 遮挡避让）；权限清单只用于适配器引擎并沿用当前用户权限，不增加 UAC/提权或放宽系统权限；设置窗只新增最小的「适配器」区，不弹启动期提示框；不主动启动目标文件管理器，只在目标窗口被已启用适配器命中时才发查询/启动 helper。禁用/无效配置或加载失败只记日志（设置页可见），不参与匹配。

### 测试与验收

- **引擎单测（无头；窗口/进程/时钟用可注入 fake）**：
  - 配置/加载：合法与非法 JSON、未知 `schemaVersion`/op/字段、参数类型错误、用户 `id` 与内置/其它用户重复被拒、内置只读不可覆盖、内置固定优先于用户、坏配置跳过不影响其它配置、步骤顺序/引用/`when`/`select` 语义、超时/异常一律落到 Warning、临时文件 `finally` 清理、查询串行化与旧结果不覆盖强制重查。
  - 安全/授权：用户适配器默认禁用，未确认配置不得匹配/执行；扫描不执行任何步骤；确认记录（id + SHA-256 + 能力集）持久化且只在该哈希/能力下生效；配置改一个字节、替换文件或改能力声明后旧授权失效并需重新确认；禁用/删除后立即不匹配；未授权/未声明的 op 被拒、不能调用任意文件读写/网络/注册表写入；`windowQuery` 目标只能是命中/同进程窗口，`programRun` 只执行已批准程序且无 shell；内置配置不可禁用/覆盖且优先于用户适配器；用户配置不能覆盖内置 id。
  - 原语：`sendMessage` 参数传递与 timeout；`window.getText`；`copyDataRequest` 收发/超时（用 fake transport）；命令参数数组不走 shell、隐藏/超时/退出码、从进程目录定位 helper、`readTextFile` 编码/大小上限；JSON 列表按字段等值/布尔过滤、XML XPath/属性筛选、十六进制规范化/数值比较、`trim`/映射/条件。
- **三份内置配置的契约测试（加载真实配置文件 + fake 传输/输出）**：
  - Arke：官方样例（活动 tab 的 active pane 为 `folder`）；多个窗口时按目标 `hwnd` 命中而非取第一条；`tabs`/`panes` 中非 active 项被忽略、`beside:true` 的非 active 标签不选中；`remote` / `search` / `archive`（即使带 `path`）/ `home` / `recycle_bin` / `other`、未知 kind、未知字段、缺失 `panes`/`active`、空 path、非 1 版本/坏 JSON/截断回复 → Warning；带盘符/UNC/中文/空格路径的 JSON 转义；`selection:false` 请求字段正确。
  - TC：活动侧 1/2 映射到左/右控件句柄；0/未知侧、无效句柄、空文本、非目录路径映射为 Warning；`WM_GETTEXT` 通过 fake 注入。
  - Directory Opus：多 Lister / 多标签 XML 中按目标 `lister` 匹配而非取 `active_lister` 或第一条；只选活动可见标签（`tab_state="1"` + `active_tab`），忽略目标侧/隐藏标签；多个活动标签/缺失 → 失败；元素文本优先于 `display_path`；`coll://`、FTP、搜索、压缩包虚拟路径、空路径、非目录 → Warning；XML 转义（`&amp;`、盘符、UNC、中文、空格）、坏/截断 XML、`result!="1"`、空输出、`lister` 十六进制大小写 → 正确失败或匹配。
  - **扩展性与接线**：不改任何 C# 代码，在测试用户适配器目录放一份合成配置，模拟用户在设置窗确认启用（含哈希/能力授权）后即可被匹配并返回路径（证明新增支持不需要软件更新，但必须显式授权）；用 fake 门面结果验证 `DropTargetDetector` 与 `OverlayController` 对三个适配器、已启用/已禁用用户适配器与未知窗口的 Success/Warning/None 输出一致；既有 Explorer/桌面/#32770 用例继续全绿。
- **真机手工验收（需用户环境；TC 与 Directory Opus 待安装后实测）**：
  - Arke（已确认路径可用）：分别在两个 Arke 窗口、多标签、双窗格（标签在侧边与在顶部两种布局）下把压缩包拖到窗口，覆盖层应显示当前活动窗格目录；切换活动标签/窗格后覆盖层随 TTL 刷新；切到 Home/搜索/压缩包内部/回收站时只红框、松手进解压设置窗；最终解压到覆盖层显示的目录且无重复/遗漏；Esc/取消不落盘；Arke 以管理员运行、MantisZip 非管理员时降级不崩。
  - TC（待安装后实测）：左右面板各多标签，切换活动面板与标签，确认路径显示控件文本与覆盖层/实际解压目录一致；对归档/插件/FTP/虚拟面板、空路径、无活动窗口等降级；关闭 TC 或忙时不得卡住拖拽超过超时。
  - Directory Opus（需安装试用版/正版后实测）：单窗格、双窗格、多标签（含隐藏标签）、多个 Lister 与非前台 Lister，确认 `lister` 与 HWND 的对应、`active_tab`/`tab_state` 语义及覆盖层/实际解压目录一致；验证 `dopusrt.exe` 路径（自定义安装位置）、启动/临时 XML 耗时与路径转义（中文/空格/UNC）；切到集合/FTP/搜索/压缩包内部等虚拟目录、关闭 Lister、查询超时、提权状态不一致时只红框并回退设置窗；拖拽过程不得因启动 `dopusrt` 卡顿。
  - 三个程序都测浅/深主题、100%/150% DPI（覆盖层只读通知，不改变布局，但需冒烟确认无标题/路径裁切异常），并将配置放入/修改后验证：新配置默认不参与匹配、修改后旧授权失效、在设置窗逐个确认启用后生效、停用后不参与匹配；内置适配器不可停用/覆盖；对 Explorer/桌面回归一次。
- **构建/自检**：实现阶段按规则 12 跑 `-Task build -Target avalonia` 与 `-Task test -Target ui-tests`；若新增 i18n key 跑 `-Task i18n`；文档阶段只跑 `-Task check` 与文本完整性。

### 粗估与顺序

- 粗估 **32–48h**：① 配置模型、schema 校验、加载/匹配/优先级 2–3h；② 内置只读内嵌与用户适配器授权（信任记录、SHA-256、能力强制检查、重新扫描状态机）3–4h；③ 最小「适配器」设置区（列表/详情/启用停用/确认框/重新扫描/打开目录）与三语文案 2–3h；④ Win32 原语（`sendMessage` + `WM_GETTEXT` + CopyData 隐藏接收窗/串行化/超时）4–6h；⑤ 命令与临时文件原语（定位 helper、隐藏执行、参数数组、超时/清理）2–3h；⑥ 解析与变换原语（JSON 选择/过滤、XML XPath/属性筛选、十六进制规范化、trim、映射/条件）3–5h；⑦ 统一门面、匹配回退、TTL/松手强制重查、两入口接线 2–3h；⑧ 三份配置适配器 5–7h；⑨ 引擎/配置/安全授权单测、合成适配器扩展测试与既有回归 5–7h；⑩ 三程序真机验收与问题修复 3–5h；⑪ 文档/自检/收尾 1–2h。比原无授权方案 26–40h 多约 6–8h，比写死解析器的 14–22h 多出约 18–26h 的引擎与安全一次性投入；后续能用现有原语表达的新适配器只写配置并做验收（约 1–3h/个），需要新原语时另计。
- 建议落地顺序：先定配置 schema、权限模型与 fake executor 测试骨架 → Arke（CopyData + JSON + 门面/缓存，已有真机）→ TC（消息 + `WM_GETTEXT`）→ 安装后真机确认 Directory Opus 类名/字段/耗时并补 exec/临时文件/XML → 合成第四份配置 + 授权/篡改拒绝/扩展性测试 + 全量验收。读取配置、原语与协议解析分层单测；真机只验实际窗口/权限/超时。某项真机不可行时保留其余已验证项，并在 `docs/KNOWN_ISSUES.md` 按规则 21 登记阻塞与复评条件；需要当前原语表达不了的交互时另议**通用**原语或后续脚本逃生口，不退回软件专用代码。排期时按规则 2 先确认版本号，再开工。

---

## 已废弃设计（存档）

以下三节于 2026-08-06 / 2026-10-30 定稿、**2026-11-27 被上方「主从式覆盖层」取代**。内容保留供追溯，**不要照此实施**。

### 废弃一：落点冲突预览的 2026-10-30 版本

被取代的要点：

- 「覆盖层最多 8 行 + 每轮 IO ≤40 次 + 慢盘 500ms 降级 → `(N+)` / `(?)` 未知态」——**未知态不需要了**，见上方「一层足够」的可证明性
- `Views/MainWindow.axaml.cs:1562`、`ExtractPathResolver.cs:53`、`OverlayController.cs:193-204` 等**行号锚点全部失效**（拖拽代码已移到 `Views/MainWindow.Thumbnails.cs`）；改为按符号名定位
- 单区形态（只有一个目标目录 + 一棵树）⇒ 现在是主区域 + 参数条带

保留有效的部分（已并入上方）：

- 树结构取自 `DragDropItemExpander.ExpandItems(selectedItems, allItems)`，启动前折成行模型、拖拽中不再读写压缩包
- 冲突判定必须走 `ExtractPathResolver.ResolveAll`，与本次 `preserveFullPath` 一致——路径口径不得另写，否则「预览说不冲突、实际覆盖了」
- 「目标处已存在就算冲突」（文件、同名目录都算），与冲突策略无关

### 废弃二：双投放区的 2026-10-30 版本

被取代的要点：

- **「把目标窗口切成两个等分投放区」⇒ 改成「主区域 + 参数条带」**。等分两区要在半宽里塞两层树，可读性差；主从式只有一棵树、占满宽度
- 「非悬停区压暗但只显示标题 + 结果路径」这种折中做法**不再需要**——小格子天然就是「一行标题 + 一行示例」
- 「红字压绿底」的红绿盲问题在格子方案下自然消失（冲突标记只出现在主区域的白字上）
- 「两区各自算一套路径与冲突」⇒ **不再成立**：目标目录只枚举一次，各格只查内存 HashSet，IO 成本与单区持平
- `AppSettings.DragZoneSplitOrientation`（`leftRight` / `topBottom`）**不新增**——改为按长宽比自动切换

保留有效的部分（已并入上方）：

- 「命中判定仍按整个窗口算」——改为按条带矩形 + 光标坐标算（覆盖层点击穿透，没法用控件响应）
- 「扩展位：区模型做成『标题 + 一组参数』」——已实现为 `OverlayZone`
- 「`currentFolder` 为空时两区结果相同 ⇒ 合并成单区」——升级为通用的「按结果去重」

### 废弃三：独立预览弹窗（2026-08-06 版「预览弹窗实施补充」）

原方案：`DragPreviewPopup` + `DragPreviewBitmapBuilder`，用 Avalonia `RenderTargetBitmap` 预渲染 `ResultTreeView`，再以 `UpdateLayeredWindow` 在鼠标右下 20px 弹出 460×680 独立窗口。

**被取代的原因**：

- 该方案需要「目标窗口 + 弹窗」两个分层窗口同时跟随，拖拽中要维护三处坐标（目标、弹窗、鼠标），出屏翻转逻辑复杂；
- 弹窗必然遮住一部分目标窗口内容，而用户真正要看的恰恰是「落到目标目录里会是什么样」；
- 用户 2026-10-30 与 2026-11-27 **两次确认不做弹窗** ⇒ 改为把目标目录与树直接画在覆盖层的主区域里，一格都不用跟随鼠标。

**保留有效的部分**（已并入主从式方案）：

- 「拖拽启动前一次性算好、拖拽中只做 GDI 绘制」的时序原则 —— 这条是硬约束（`Services/CustomOleDragDrop.cs:387` 的 OLE `DoDragDrop` 同步阻塞 UI 线程），主从式方案沿用；
- 树结构取自 `DragDropItemExpander.ExpandItems` + `ExtractPathResolver.ResolveAll`，与执行侧同源。

**`DragPreviewBitmapBuilder.cs` 的处理（2026-12-17 已执行）**：它 136 行、曾 0 调用者；新方案的逐行树构建（`OverlayController.AppendTreeLines`）不依赖它，**文件连同 `Drag_FileCount` 已删除**。
