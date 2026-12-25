# 详情列与卡片行的「按格式自动隐藏」/ Format-aware column visibility

> **状态**: 📋 待实施 | **创建日期**: 2026-12-03 | **优先级**: P2（infrastructure，为后续所有新增列打底）
> **排期**: **v0.5.14 第一项**（2026-12-25 再顺延：新增 v0.5.12「启动性能二期」占下一版，本计划自 v0.5.13 顺延为 **v0.5.14**；同版第二项仍为 [archive-encryption-method-column.md](archive-encryption-method-column.md)，压缩任务队列 → v0.5.15、网页类内容预览 → v0.5.16、新功能与债务 → v0.5.17）
> **排期理由**: 它是机制、[archive-encryption-method-column.md](archive-encryption-method-column.md)（同版第二项，17-22h）是它的第一个消费者 —— 后者新增的五列必须登记进本文的 `ColumnAvailability.IsSupported`，先做本文则 #90 顺带登记，反过来要返工一次。两份合计 23-30h，与相邻阶段体量相当
> **预估工时**: 约 6–8h（Core 0h + UI 5.5h + 测试 1.5h + 手动验收 1h）
> **分支**: 产品代码落 `alpha`；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **关联计划**: [archive-encryption-method-column.md](archive-encryption-method-column.md)（新增「加密方式」「压缩方法」两列是本特性的第一个受益者）
> **前置**: 无（可独立实施）；但**排期上先于 #90** —— 同一版本内先做本计划，`archive-encryption-method-column` 的五列才好顺带登记进 `ColumnAvailability.IsSupported`
> **决策来源**: 2026-12-03 与用户讨论逐条拍板（见 §十一）

---

## TL;DR

不同条目列对不同**格式**的意义不同：加密方式只在 ZIP / 7z / RAR 上有值，压缩后大小只在 ZIP / ISO / `.tar` 上有值。现状是所有列都常驻列头右键菜单、用户点开一个 .tar 包会看到整列空白。

本计划做三件事：

1. **区分「用户偏好」与「生效值」** —— `window.json` 里现在只有一个 `Visible` bool，它同时充当两者。自动隐藏一旦直接改它，就会把用户的显式选择永久覆盖（打开 zip 时手动开了某列 → 顺手开个 tar → 关窗 → 那条偏好被写死成 `false`）。本计划把两者拆开。
2. **加一个全局开关**（视图菜单，**默认开**）：关掉后完全回到今天的行为（列常驻、不可用时显示空白）。
3. **列头右键菜单里不出现当前格式不支持的列**（不是置灰，是**根本不出现**）；卡片布局的假列头菜单同步。

**不做**：按条目粒度判定（同包内混合加密/非加密条目必须都能显示，那正是 #90 的价值）、列的排序语义变更、任何 Core 改动。

---

## 一、背景

### 1.1 问题来源

用户在讨论 issue #90（[详情列显示加密方式](../未开始/archive-encryption-method-column.md)）时提出：

> 我注意到很多信息是针对不同格式的，那么是不是要加上「不可用的信息列自动隐藏」功能比较好？

这个问题在 #90 之前就存在，只是 #90 把它放大了：

| 列 | 有值的格式 | 无值的格式 | 现在的表现 |
|---|---|---|---|
| 加密方式（#90 新增） | ZIP / 7z / RAR | Tar / GZip / ISO | 整列空白 |
| 压缩方法（#90 新增） | ZIP / 7z / RAR | Tar / GZip / ISO | 整列空白 |
| 压缩后大小 | ZIP / ISO / `.tar` | 7z / RAR / `.tgz` / `.gz` | 整列空白（`CompressedSizeAvailable` 只负责**显示空**，不隐藏列） |
| 压缩率 | 同「压缩后大小」 | 同上 | 整列空白 |
| 名称 / 大小 / 修改日期 | 全部 | — | 正常 |

### 1.2 为什么现在不能简单「加一行 `if` 就隐藏」

`src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:905-936` 的 `CaptureColumnStates()` 只有：

```csharp
states.Add(new WindowStateManager.ColumnStateDto
{
    ColumnId = id,
    Width = col.Width.Value,
    Visible = col.IsVisible,   // ← 唯一的可见性字段，既是偏好也是当前值
    DisplayIndex = col.DisplayIndex
});
```

`src/MantisZip.UI.Avalonia/Models/WindowStateManager.cs:132` 的 `ColumnStateDto` 也只有 `ColumnId` / `Width` / `Visible` / `DisplayIndex` 四个字段。

⇒ 系统自动隐藏写进去的 `false` 与用户手点的 `false` 在磁盘上**无法区分**，且每次关窗都会用当前值覆盖。这是必须解决的阻塞点，也是本计划工时的大头。

---

## 二、已确认的产品定义

| 项 | 决定 | 说明 |
|---|---|---|
| 判定粒度 | **按格式**，不按条目 | 同包内混合条目必须都能显示（#90 的核心价值）；只有「该格式根本不提供这类信息」才隐藏 |
| 全局开关位置 | **视图菜单**（`Controls/Menus/ViewMenuItems.axaml`） | 与「数据条」开关同区：浏览时随时要切的放视图菜单，设一次就不动的才进设置窗 |
| 全局开关默认值 | **开**（`true`） | 用户 2026-12-03 拍板 |
| 开关关闭时的行为 | 完全回到今天：列常驻、不支持时显示空白 | 不给老用户造成行为突变，也留一条逃生通道 |
| 列头右键菜单 | 不支持的列**不出现** | 不是置灰（用户拍板）。菜单每次 Opening 动态重建，过滤成本为零 |
| 卡片布局 | 同步跟随 | 同一个开关同时管详情列与 Tile/Content 卡片行；不做会让两个布局行为分裂 |
| 自动隐藏只藏不显 | 用户显式关掉的列，换到支持的格式也**不会**自动打开 | 否则等于替用户做决定 |
| 列的排序状态 | 不变 | 隐藏列的排序路径若仍被选中，`GetSortValue` 照常工作（无崩溃风险，见 §六） |

---

## 三、现状锚点

以下行号以 `plans` 分支 HEAD `37a0f3ec` 为准。

### 3.1 列状态持久化

- `src/MantisZip.UI.Avalonia/Models/WindowStateManager.cs:132` — `ColumnStateDto { ColumnId, Width, Visible, DisplayIndex }`（`public sealed class`，嵌套在 `internal static class WindowStateManager`（`:18`）内，由 `JsonSerializer` 序列化；字段注释说明「与 WPF 版 window.json 的 ColumnStates 兼容」）。
- `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:893-898` — `GetColumnId(DataGridColumn)`：`SortMemberPath` 优先，否则 `Tag as string`（复选框列 Tag=`"Checkbox"`，图标列 Tag=`"Icon"`）。
- `MainWindow.axaml.cs:905-936` — `CaptureColumnStates()`：遍历 `FileListGrid.Columns` 产出 DTO 列表；`:911` 内容区未创建时原样回写 `_pendingColumnStates`（避免用空列表覆盖）。
- `MainWindow.axaml.cs:596-664` — `ApplyColumnStates(List<ColumnStateDto>?)`：
  - `:608-609` 跳过 `Tag == "Checkbox"` 的列（复选框列由 `ApplyCheckboxColumnVisibility` 独占管理）；
  - `:629` / `:653` 名称列与图标列**不可隐藏**；
  - `:617` 判断是否为新格式 JSON（含图标列状态），旧格式走 `:636-658` 分支；
  - `:625` / `:649` 列宽回放。
- `MainWindow.axaml.cs:82` — `private List<WindowStateManager.ColumnStateDto>? _pendingColumnStates;`（启动期暂存）。
- `MainWindow.axaml.cs:112-114` — 启动时 `WindowStateManager.Load(...)` 存入 `_pendingColumnStates`。
- `MainWindow.axaml.cs:524` — `Closing` 时 `WindowStateManager.Save(this, CaptureColumnStates(), ...)`。
- `MainWindow.axaml.cs:1153` — `ApplyColumnStates(_pendingColumnStates)` 在 `EnsureArchiveContent()` 内调用。
- `MainWindow.axaml.cs:1157-1159` — 顺序钉子（原文注释）：「复选框列必须在列状态回放之后再应用显隐（回放会重排 DisplayIndex，先应用会被顶走）」。

### 3.2 内容区生命周期与格式变化

- `MainWindow.axaml.cs:1115-1164` — `EnsureArchiveContent()`：`_archiveContentCreated` 守卫，**只创建一次**；`:231-234` 由 `MainWindowViewModel.IsArchiveLoaded` 变 `true` 触发。
- `MainWindow.axaml.cs:220-235` — `OnVmPropertyChanged`：目前只处理 `IsPreviewVisible` / `IsFilterBarVisible` / `IsArchiveLoaded`。
- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:386-387` — `[ObservableProperty] private bool _isArchiveLoaded;`。
- `MainWindowViewModel.cs:1794-1839` — `LoadArchiveAsync` 成功分支：`:1798` `CurrentArchivePath = path`、**`:1799` `_currentFormat = ArchiveFormatHelper.GetFormat(path)`**、`:1839` `IsArchiveLoaded = true`。
  - ⚠ **顺序陷阱**：`CurrentArchivePath` 的 setter 先跑（`:365-373` 的 `OnCurrentArchivePathChanged` 会发 `PropertyChanged`），此时 `_currentFormat` 还是**上一个包**的格式。任何「按格式刷新列」的钩子都不能挂在 `CurrentArchivePath` 上，必须挂在 `_currentFormat` 赋值之后。
- `MainWindowViewModel.cs:2151-2177` — `RefreshArchive()`：F5 / 压缩 / 删除后重载，内部走 `LoadArchiveAsync`，会再次经过 `:1799`。
- `MainWindowViewModel.cs:25` — `private ArchiveFormat _currentFormat;`（**没有公开属性，也没有 PropertyChanged**）。
- `MainWindowViewModel.cs:1839` / `:1922` — `IsArchiveLoaded = true` / `= false`（关闭压缩包）。

### 3.3 列定义与菜单

- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml:436-622` — 7 列：Checkbox(`Tag="Checkbox"`, `:436`) / Icon(`Tag="Icon"`, `:444`) / Name(`SortMemberPath="Name"`, `:452`) / Size(`"Size"`, `:467`) / CompressedSize(`"CompressedSize"`, `:516`，**`:520` `IsVisible="False"`**) / RatioSort(`"RatioSort"`, `:561`) / LastModified(`"LastModified"`, `:592`)。
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.Events.cs:24-66` — `ColumnHeaderContextMenu_Opening`：遍历 `FileListGrid.Columns`，`:31` `GetColumnHeaderText(column)`，`:33` 跳过名称列（`LocalizationManager.T("DataGrid_Name")`）与空表头（图标列），`:53-58` 建 `MenuItem { Icon = ToggleIconBox+PathIcon, Header, Tag = column }`，`:59-63` Click 里 `column.IsVisible = !column.IsVisible` 并翻 `iconBox.Background`。
- `ArchiveContentView.Events.cs:202-215` — `GetColumnHeaderText` 取 `StackPanel` 里**第一个** `TextBlock`（箭头是最后一个，`LastOrDefault` 会取到空箭头）。
- `CardRowHeaderContextMenu_Opening`（`ArchiveContentView.Events.cs:123-174`）— 卡片假列头菜单，数据源 `CardRowCatalog.Kinds`，**用 `menu.Tag` 判 Tile/Content（`:130`），禁止 `PlacementTarget`**。

### 3.4 卡片行的可用性通道

- `src/MantisZip.UI.Avalonia/App.Theming.cs:304-314` — `InjectThumbnailRowResources(AppSettings)`：写 8 个 `Resources["ThumbnailRowXxxVisible"]` / `Resources["ThumbnailContentRowXxxVisible"]`（bool）。
- `App.Theming.cs:298-300` — `ApplyThumbnailStyle` 内调用（`settings` 已在手，注释明确不调 `RefreshThumbnailRowResources` 以免二次读盘）。
- `App.Theming.cs:350-358` — `internal static void RefreshThumbnailRowResources()`：`AppSettings.Load()` 后重新注入；注释明确**不触发 `ThumbnailStyleChanged`**（行显隐与解码无关）。
- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:2342` — `ToggleCardRowCore(bool isTile, CardRowKind kind)`：`GetCardRowValue` 取反 → `ApplyCardRow` → `SaveSetting` 合并写 → `App.RefreshThumbnailRowResources()`。
- `src/MantisZip.UI.Avalonia/Models/AppSettings.cs:336-357` — 8 个卡片行 bool。
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml:640-715`（Tile 假列头）/ `:926-1001`（Content 假列头）/ `:794-901`（Tile 迷你行）/ `:1090-1259`（Content 元数据行）— 全部通过 `{DynamicResource ThumbnailRowXxxVisible}` 控制显隐。

### 3.5 既有「格式可用性」先例

- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Navigation.cs:266-278` — `private bool GetCompressedSizeAvailable(ArchiveFormat format)`：`Zip → true`、`Iso → true`、`Tar → 仅 .tar`（读 `CurrentArchivePath` 扩展名）、其余 `false`。
- `MainWindowViewModel.Navigation.cs:151` / `:181` — 取出后逐条 `model.CompressedSizeAvailable = ...`。
- `src/MantisZip.UI.Avalonia/Models/ArchiveItemModel.cs:47-49` / `:167` / `:192-204` — `CompressedSizeAvailable` + `CompressedSizeDisplay` / `RatioDisplay` 的**「不可用就显示空」**范式：`if (Size == 0 || !CompressedSizeAvailable) return "";`。
- ⇒ 本计划**不推翻**这个范式，只在它之上叠一层「整列也没必要出现」的判定；`CompressedSizeAvailable` 继续负责「逐条为 0 时留空」。

### 3.6 视图菜单

- `src/MantisZip.UI.Avalonia/Controls/Menus/ViewMenuItems.axaml:13-15` — `<StackPanel.Resources>` 里声明 `BoolToToggleBgBrushConverter`（迁入本视图后**必须**自带，否则 `KeyNotFoundException`）。
- `ViewMenuItems.axaml:78-88` — 「数据条」开关的完整范式：`MenuItem Command={Binding ToggleProgressBarsCommand} IsEnabled={Binding IsArchiveLoaded} Header={Binding LocalizedStrings[Menu_DataBars]}` + `MenuItem.Icon` 里 `Border Classes="ToggleIconBox" Background={Binding ShowProgressBars, Converter=BoolToToggleBgBrushConverter}` + `PathIcon Data={StaticResource IconDataBarVertical}`。
- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:2312`（`[RelayCommand]` 在 :2311）— `ToggleProgressBars()` 命令：`ShowProgressBars = !ShowProgressBars` → 回写 `_appSettings` → `SaveSetting(s => s.ShowProgressBars = ...)` → 刷新派生状态。**落盘必须走 `SaveSetting` 合并写**（`:926-931`：`AppSettings.Load()` → `update` → `Save()`），直接 `AppSettings.Save()` 会用启动副本覆盖用户刚保存的其它设置。
- `src/MantisZip.UI.Avalonia/Models/AppSettings.cs:360-366` — `ShowProgressBars { get; set; } = true;` 及注释（**属性名是 settings.json 持久化键，不能改**）。
- `src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json:201` — `"ShowProgressBars": true`。

### 3.7 测试与守卫

- `scripts/verify-repo.ps1` 十二条守卫中与本计划相关的：
  - `settingswiring`：新增 `AppSettings` 属性必须在同提交内被 `src/` 引用，否则报「死开关」并要求登记豁免 + `docs/KNOWN_ISSUES.md`；
  - `i18n`：新增 key 三语成对 + 主窗口 XAML 绑定的 key 必须登记到 `MainWindowViewModel.UpdateLocalizedStrings()` 的 `keys` 数组（`MainWindowViewModel.cs:249`，数组起 `:260`）；
  - `resourcekeys`：`DynamicResource` / `StaticResource` 键必须有定义。
- 现存测试里**没有**任何覆盖 `CaptureColumnStates` / `ApplyColumnStates` 的用例（已 grep `ColumnState|CaptureColumnStates|ApplyColumnStates` 于 `tests/`，零命中）⇒ 本计划需要新增。
- `tests/MantisZip.UI.Avalonia.Tests/` 使用 Avalonia.Headless.XUnit 12.1.2、xunit.v3 3.2.2。
- 规则 24：测试**不得读写真实设置**，必须走 `AppSettingsTestSandbox` / `AppSettingsTestRedirect`。

---

## 四、方案

### 4.1 核心：偏好与生效值分离

**磁盘层**（`ColumnStateDto` 加一个可选字段）：

```csharp
private class ColumnStateDto
{
    public string? ColumnId { get; set; }
    public double Width { get; set; }
    public bool Visible { get; set; }        // 保留：旧版 JSON 的兼容入口 + 当前生效值（写盘时同值）
    public int DisplayIndex { get; set; }

    /// <summary>
    /// 用户对该列的显式偏好。null = 从未表达过（旧版 JSON / 新列首次出现），
    /// 此时回退到 <see cref="Visible"/> 作为偏好种子。
    /// **只有列头右键菜单的点击会写它**，格式自动隐藏永远不写。
    /// </summary>
    public bool? UserVisible { get; set; }
}
```

读写规则：

| 场景 | 处理 |
|---|---|
| 读旧 JSON（无 `UserVisible`） | `UserVisible ??= Visible`（老用户的显隐选择原样变成偏好） |
| 列头菜单点击 | `UserVisible = !生效值` → 立即重算生效值 → 关窗时写盘 |
| 格式切换 | **只重算生效值**，不碰 `UserVisible` |
| 写盘 | `UserVisible` 写真实偏好；`Visible` 仍写生效值（旧版本回退读时不至于全乱） |

**运行时层**（`MainWindow` 两个私有成员）：

```csharp
// 用户偏好：ColumnId → bool。只在 ApplyColumnStates 时从磁盘种子化，只在菜单点击时更新。
private readonly Dictionary<string, bool> _columnUserVisibility = new();

// 生效值 = 偏好 && (自动隐藏开关 ? 该格式支持 : true)
private void ApplyColumnVisibility()
{
    // MainWindow 本身不持有 AppSettings（全类只有 AppSettings.Load() 的零星调用）。
    // 开关与格式都从 VM 的 observable 属性读——它们变化时也会发 PropertyChanged，
    // 所以这里不需要额外的 AppSettings 快照字段。
    var vm = DataContext as MainWindowViewModel;
    var auto = vm?.AutoHideUnavailableColumns == true && vm.IsArchiveLoaded;
    var format = vm?.CurrentFormat;
    var archivePath = vm?.CurrentArchivePath;

    foreach (var col in FileListGrid.Columns)
    {
        var id = GetColumnId(col);
        if (id == null || id == "Checkbox") continue;         // 复选框列归 ApplyCheckboxColumnVisibility 管
        if (id is "Name" or "Icon") continue;                  // 不可隐藏（与 ApplyColumnStates 一致）
        var preferred = _columnUserVisibility.TryGetValue(id, out var p) ? p : col.IsVisible;
        col.IsVisible = preferred && (!auto || ColumnAvailability.IsSupported(id, format, archivePath));
    }
}
```

### 4.2 适用性目录（新建）

`src/MantisZip.UI.Avalonia/Controls/ColumnAvailability.cs`（静态类，单一事实源）。**不要写成一个大 switch**——按「信息类别」拆成具名方法，每个方法能单独测：

```csharp
using MantisZip.Core.Abstractions;

namespace MantisZip.UI.Avalonia.Controls;

/// <summary>
/// 条目信息列在不同归档格式下的可见性判定。**唯一事实源**：
/// 列头右键菜单的「出现/不出现」、列生效值的自动隐藏、卡片行资源注入三处都问它。
/// Core 不参与（可用性是纯 UI 概念），所以这里直接吃 ArchiveFormat。
/// </summary>
internal static class ColumnAvailability
{
    /// <summary>
    /// 该列在当前格式下是否有意义。<paramref name="format"/> 为 null（未加载压缩包）时一律 true，
    /// 避免启动期把列全藏掉。
    /// </summary>
    internal static bool IsSupported(string columnId, ArchiveFormat? format, string? archivePath) => columnId switch
    {
        // 名称 / 大小 / 修改日期：所有格式都有
        "Name" or "Size" or "LastModified" or "Icon" => true,

        // 压缩后大小与压缩率同源（同一次判定，避免两列行为分裂）
        "CompressedSize" or "RatioSort" => format is null || SupportsCompressedSize(format, archivePath),

        // 加密方式 / 压缩方法：仅三种支持条目级加密/压缩方法上报的格式
        "EncryptionMethod" or "CompressionMethod" => format is null || SupportsEntryMethods(format),

        // 将来新增的列默认可见（宁可多显示，不静默藏掉一个没人记得的列）
        _ => true
    };

    /// <summary>
    /// 格式是否提供逐条目压缩后大小。与 <c>MainWindowViewModel.GetCompressedSizeAvailable</c>
    /// 的既有语义**逐条对齐**（那个方法本计划提为 internal 后从这里调用，不复制判定）。
    /// </summary>
    internal static bool SupportsCompressedSize(ArchiveFormat format, string? archivePath) => format switch
    {
        ArchiveFormat.Zip or ArchiveFormat.Iso => true,
        // .tar 未压缩，引擎填 CompressedSize = Size（信息无害）；.tgz/.tar.gz/.gz 同样填 Size
        // 但那是「有压缩却拿不到逐项压缩后大小」，显示会误导 —— 沿用既有方法只认 .tar 的口径。
        ArchiveFormat.Tar => string.Equals(Path.GetExtension(archivePath ?? ""),
                                           ".tar", StringComparison.OrdinalIgnoreCase),
        _ => false // 7z / RAR / GZip
    };

    /// <summary>
    /// 格式是否能上报条目级加密方式与压缩方法。
    /// ZIP 走自解析中央目录（flags bit0 + extra 0x9901），7z/RAR 走 7z.dll 的 ArchiveFileInfo.Method。
    /// Tar / GZip / ISO 无加密概念（ISO 由引擎强制 IsEncrypted = false），故不适用。
    /// </summary>
    internal static bool SupportsEntryMethods(ArchiveFormat format) =>
        format is ArchiveFormat.Zip or ArchiveFormat.SevenZip or ArchiveFormat.Rar;
}
```

> **落地注意**：`SupportsCompressedSize` 的判定必须与 `MainWindowViewModel.Navigation.cs:266-278` 的 `GetCompressedSizeAvailable` **完全一致**。实施时把后者改成 `internal static` 并从 `ColumnAvailability` 调用（或反过来：把实现搬进 `ColumnAvailability`、VM 里保留同名转调），**不要在两处各写一份**——`ArchiveFormat` 将来加格式时双份判定必然漂移。

### 4.3 格式变化的触发点

`MainWindowViewModel` 暴露只读属性（**这是最小改动**）：

```csharp
/// <summary>当前压缩包的有效格式（分卷/SFX 已解析）。仅用于视图侧按格式刷新列/卡片行。</summary>
public ArchiveFormat CurrentFormat => _currentFormat;
```

并在 `MainWindowViewModel.cs:1799` 赋值处补一行通知（**必须在赋值之后**）：

```csharp
_currentFormat = ArchiveFormatHelper.GetFormat(path);
OnPropertyChanged(nameof(CurrentFormat));   // ← 新增
```

`MainWindow.axaml.cs:220-235` 的 `OnVmPropertyChanged` 增加一个分支：

```csharp
else if (e.PropertyName == nameof(MainWindowViewModel.CurrentFormat) && vm.IsArchiveLoaded)
{
    ApplyColumnVisibility();
    App.RefreshThumbnailRowResources();   // 卡片行同步（见 4.5）
}
```

> 也考虑过挂 `IsArchiveLoaded`（现有入口，零 VM 改动），但 F5 刷新 / 压缩后重载时 `IsArchiveLoaded` 一直是 `true`、不会发通知，格式可能已经变了（例如从 .zip 重载成同名 .7z 的替换场景）。挂 `CurrentFormat` 覆盖两种情况，代价只是 VM 加一行。

### 4.4 列头菜单过滤（「不出现」）

**前置小重构**：`GetColumnId` 现在是 `MainWindow.axaml.cs:893` 的 `private static`，而菜单构建在 `ArchiveContentView.Events.cs` 里（另一个类）。两种收口方式，选一：

- **推荐**：把 `GetColumnId` 搬进 `ColumnAvailability`（改 `internal static string? GetColumnId(DataGridColumn col)`），`MainWindow` 的两处调用（`:611` `ApplyColumnStates`、`:917` `CaptureColumnStates`）改成 `ColumnAvailability.GetColumnId(...)`。这样「列标识」与「列可用性」在同一个类里，菜单与主窗口共用一套 id 语义。
- 备选：`MainWindow` 里加 `internal static string? GetColumnId(...)`，`ArchiveContentView` 调 `MainWindow.GetColumnId`——跨视图依赖，不如前者干净。

`ArchiveContentView.Events.cs:24-66` 的 `ColumnHeaderContextMenu_Opening` 内，在 `foreach` 里加一个 `continue`：

```csharp
var vm = DataContext as MainWindowViewModel;
var format = vm?.CurrentFormat;
var archivePath = vm?.CurrentArchivePath;

foreach (var column in FileListGrid.Columns)
{
    var id = GetColumnId(column);
    // 当前格式根本不提供这类信息 → 不出现（不是置灰，用户 2026-12-03 拍板）
    if (id != null && !ColumnAvailability.IsSupported(id, format, archivePath))
        continue;
    ...
}
```

同时 Click 处理器要改写成「写偏好 + 重算生效」。**注意 `ArchiveContentView` 拿不到 `MainWindow` 的私有状态**，照既有 `CardHeaderSortRequested`（`Events.cs:103`）的范式走事件回调，不直接调窗口方法：

```csharp
// ArchiveContentView.Events.cs —— 与 CardHeaderSortRequested 同构
/// <summary>列头菜单切列显隐（用户显式偏好）。MainWindow 订阅 → 写偏好 → 重算生效值。</summary>
internal event EventHandler<(string ColumnId, bool Visible)>? ColumnVisibilityPreferenceChanged;

// Click 内：
menuItem.Click += (s, args) =>
{
    ColumnVisibilityPreferenceChanged?.Invoke(this, (id, !column.IsVisible));
    iconBox.Background = ToggleIconBackground(column.IsVisible);   // ApplyColumnVisibility 已同步 column.IsVisible
};
```

`MainWindow` 侧（`EnsureArchiveContent()` 里与 `view.CardHeaderSortRequested += OnCardHeaderSortTapped`（`:1132`）并列订阅）：

```csharp
view.ColumnVisibilityPreferenceChanged += OnColumnVisibilityPreferenceChanged;

private void OnColumnVisibilityPreferenceChanged(object? sender, (string ColumnId, bool Visible) e)
{
    _columnUserVisibility[e.ColumnId] = e.Visible;   // 只有这里写用户偏好
    ApplyColumnVisibility();                          // 生效值 = 偏好 && 格式支持
}
```

> 事件签名用 `EventHandler<(string, bool)>` 是为了跟仓库现有写法保持一致（`EventHandler<string>` 已用在 `CardHeaderSortRequested`）；如果实施时觉得元组事件别扭，换成两个参数的自定义 delegate 也可以，不必为此改既有事件。

> 复选框列在菜单里本来就被跳过（`:33` 空表头判定），本计划不改变它。

### 4.5 卡片行同步

卡片行的显隐走 `{DynamicResource ThumbnailRowXxxVisible}`，值是 `AppSettings` 里的 bool。要叠加格式位，最小改动是给 `InjectThumbnailRowResources` 一个格式感知的输入：

```csharp
// App.Theming.cs
private void InjectThumbnailRowResources(AppSettings settings)
{
    var format = CurrentArchiveFormatOverride;         // 新增静态字段，null = 未加载
    var auto = settings.AutoHideUnavailableColumns && format != null;
    bool Show(bool setting, bool supported) => setting && (!auto || supported);

    Resources["ThumbnailRowSizeVisible"] = settings.TileRowShowSize;                  // 全部格式可用
    Resources["ThumbnailRowCompressedSizeVisible"] =
        Show(settings.TileRowShowCompressedSize, ColumnAvailability.SupportsCompressedSize(format));
    Resources["ThumbnailRowRatioVisible"] =
        Show(settings.TileRowShowRatio, ColumnAvailability.SupportsCompressedSize(format));
    Resources["ThumbnailRowDateVisible"] = settings.TileRowShowDate;
    // Content 四行同理
}
```

`CurrentArchiveFormatOverride` 由 `MainWindow` 在 `CurrentFormat` 变化时先写入、再调 `RefreshThumbnailRowResources()`；关闭压缩包时置 `null`。

> 另一种做法是把卡片行的 `IsVisible` 从 `DynamicResource` 改成绑定 VM 属性，但那是把 4 行 × 2 布局的 XAML 结构改掉（并且 `DynamicResource` 是既有注入通道，快照式更新不影响布局性能），不值得。本计划选「注入时叠格式位」。

### 4.6 全局开关

**设置字段**（`src/MantisZip.UI.Avalonia/Models/AppSettings.cs`，紧邻 `ShowProgressBars`）：

```csharp
/// <summary>
/// 当前格式用不到的条目信息列（如 .tar 的「加密方式」）自动隐藏，并从列头右键菜单里消失。
/// 关掉后回到旧行为：列常驻、不支持时显示空白。默认开（2026-12-03 用户拍板）。
/// </summary>
public bool AutoHideUnavailableColumns { get; set; } = true;
```

`src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json` 增 `"AutoHideUnavailableColumns": true`。

**VM 侧**（照 `ToggleProgressBars` 范式，`MainWindowViewModel.cs:2312` 附近）：

```csharp
[ObservableProperty]
private bool _autoHideUnavailableColumns = true;

[RelayCommand]
private void ToggleAutoHideUnavailableColumns()
{
    AutoHideUnavailableColumns = !AutoHideUnavailableColumns;
    _appSettings.AutoHideUnavailableColumns = AutoHideUnavailableColumns;
    SaveSetting(s => s.AutoHideUnavailableColumns = AutoHideUnavailableColumns);

    // 视图侧重算列显隐 + 卡片行资源（列对象在 View 里，只能发信号）
    ColumnsAvailabilityChanged?.Invoke(this, EventArgs.Empty);
}
```

初始化时从 `_appSettings` 读（与 `ShowProgressBars` 在 `:1475` 的做法一致）。

**视图菜单项**（`ViewMenuItems.axaml`，紧跟「数据条」之后）：

```xml
<!-- 按格式自动隐藏用不到的列：关闭后所有列常驻（不支持时显示空白） -->
<MenuItem Command="{Binding ToggleAutoHideUnavailableColumnsCommand}"
          IsEnabled="{Binding IsArchiveLoaded}"
          Header="{Binding LocalizedStrings[Menu_AutoHideUnavailableColumns]}">
  <MenuItem.Icon>
    <Border Classes="ToggleIconBox"
            Background="{Binding AutoHideUnavailableColumns, Converter={StaticResource BoolToToggleBgBrushConverter}}">
      <PathIcon Data="{StaticResource IconEyeOff}" Width="10" Height="10"
                Foreground="{DynamicResource ThemeTextPrimaryBrush}" />
    </Border>
  </MenuItem.Icon>
</MenuItem>
```

**i18n**：三语各加 1 个 key，并登记进 `UpdateLocalizedStrings()` 的 `keys` 数组：

| key | zh-CN | en | zh-TW |
|---|---|---|---|
| `Menu_AutoHideUnavailableColumns` | 自动隐藏不可用列 | Auto-hide unavailable columns | 自動隱藏不可用欄 |

### 4.7 启动与关闭路径

| 场景 | 行为 |
|---|---|
| 启动未打开压缩包 | 列按 `window.json` 生效值显示；`CurrentFormat` 为 `null` ⇒ `IsSupported` 恒 true，不误藏 |
| 首次打开压缩包 | `CurrentFormat` 通知 → 建 `_columnUserVisibility` 种子 → `ApplyColumnVisibility()` |
| 换压缩包 / F5 刷新 | 同上；**卡片行**：先写 `CurrentArchiveFormatOverride`，再 `RefreshThumbnailRowResources()` |
| 关闭压缩包 | `IsArchiveLoaded = false`；`CurrentFormat` 不清零（现状），但列都不可见，不做额外处理 |
| 关窗 | `CaptureColumnStates()` 写 `UserVisible`（偏好）+ `Visible`（生效值） |

> 种子化时机：`_columnUserVisibility` 只在**第一次** `ApplyColumnStates` 之后填充一次（此时 `col.IsVisible` 已是 `window.json` 的值），后续格式切换只重算生效值。若用户在本次会话里手动改过，则以内存字典为准。

---

## 五、实现清单

| # | 任务 | 落点 | 估时 |
|---|---|---|---|
| 1 | `ColumnStateDto` 加 `UserVisible`；`CaptureColumnStates` / `ApplyColumnStates` 读写两侧适配（含旧 JSON 回退） | `Models/WindowStateManager.cs`、`Views/MainWindow.axaml.cs:596-664,905-936` | 1h |
| 2 | 新建 `ColumnAvailability`（判定表 + 把 `GetCompressedSizeAvailable` 提为 `internal static` 共用） | `Controls/ColumnAvailability.cs`（新）、`ViewModels/MainWindowViewModel.Navigation.cs:266-278` | 1h |
| 3 | `MainWindow` 侧 `_columnUserVisibility` + `ApplyColumnVisibility()` + `SetColumnUserVisibility()` | `Views/MainWindow.axaml.cs` | 1.5h |
| 4 | VM 暴露 `CurrentFormat` + 赋值后 `OnPropertyChanged`；`OnVmPropertyChanged` 加分支 | `MainWindowViewModel.cs:1799`、`MainWindow.axaml.cs:220-235` | 0.5h |
| 5 | 列头菜单过滤（不支持的列不出现）+ Click 改走偏好写入 | `Controls/ArchiveContentView.Events.cs:24-66` | 0.5h |
| 6 | 卡片行：`App.Theming` 叠格式位 + `CurrentArchiveFormatOverride` + 调用点接线 | `App.Theming.cs:298-314`、`Views/MainWindow.axaml.cs` | 1h |
| 7 | `AppSettings.AutoHideUnavailableColumns` + 默认值 JSON + VM 属性/命令 + 初始化 | `Models/AppSettings.cs`、`Resources/Defaults/settings.json`、`MainWindowViewModel.cs` | 0.5h |
| 8 | 视图菜单项 + i18n 1 key × 3 + keys 数组登记 | `Controls/Menus/ViewMenuItems.axaml`、三个 `strings.*.json`、`MainWindowViewModel.cs:279` | 0.5h |
| 9 | 新增测试：可用性目录 + 偏好/生效分离 + 菜单过滤 | `tests/MantisZip.UI.Avalonia.Tests/` | 1.5h |
| 10 | 手动验收 + `docs/progress-avalonia-detail.md` + `docs/PLAN.md` 状态更新 | — | 1h |

**合计约 9h**，按 6–8h 区间的上沿报（列状态持久化改动量取决于旧 JSON 兼容分支的实际情况）。

---

## 六、风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| 偏好被格式切换污染 | 用户显式选择丢失 —— **本计划存在的理由** | `UserVisible` 独立字段 + 「只有菜单点击写偏好」的硬约束；单测直接断言「切换格式后偏好不变」 |
| 旧 `window.json` 无 `UserVisible` | 老用户列显隐全丢 | `UserVisible ??= Visible` 回退；`ApplyColumnStates` 的旧格式分支（`:636-658`）同样处理 |
| 列全被藏光 | 用户找不到列、也不知道有列 | ① 名称/图标列永不隐藏（沿用 `:629` 规则）② 开关可关 ③ 隐藏列在支持的格式下重新出现在菜单里 |
| `CurrentArchivePath` 先于 `_currentFormat` 通知 | 用上一个包的格式判定，列短暂闪错 | 钩子挂在 `CurrentFormat`（4.3），不挂 `CurrentArchivePath` |
| 顺序回归（复选框列被顶走） | 列顺序错乱（2026-11-07 类回归） | `ApplyColumnVisibility()` 必须在 `ApplyColumnStates()` 与 `ApplyCheckboxColumnVisibility()` **之后**调用；调用点集中在 `EnsureArchiveContent()` 尾部 |
| 隐藏列仍可能是当前排序列 | 列表看起来「排序了但没有箭头」 | 接受现状（隐藏列的排序继续生效、结果正确）；如需提示，留到以后再说 |
| 卡片行 `DynamicResource` 快照式刷新 | 切换格式后卡片行显隐不更新 | 每次 `CurrentFormat` 变化都 `RefreshThumbnailRowResources()`；注意它**不触发** `ThumbnailStyleChanged`（避免整包缩略图重解码） |
| `settingswiring` 守卫 | 新增设置项没接消费者 → 构建门禁失败 | VM 属性 + 命令 + `ApplyColumnVisibility` 读它 ⇒ 天然满足 |

---

## 七、验收口径

1. `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia` → 退出码 0、0 警告。
2. `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests` → 全绿（含新增用例）。
3. `pwsh -File scripts\verify-repo.ps1 -Task i18n` → 三语一致，key 数 = 现值 + 1。
4. `pwsh -File scripts\verify-repo.ps1 -Task check` → 十二条守卫全过（重点 `settingswiring` / `i18n` / `resourcekeys`）。
5. **手动**：打开 `.zip` → 列头右键菜单里能看到「压缩后大小」「压缩率」（以及实施 #90 后的「加密方式」「压缩方法」）。
6. **手动**：打开 `.7z` → 菜单里**没有**「压缩后大小」「压缩率」；打开 `.tar` → **没有**「加密方式」「压缩方法」。
7. **手动**：在 `.zip` 上手动关闭「压缩率」列 → 打开 `.7z` 再打开 `.zip` → 「压缩率」仍然是关的（**偏好不被污染**，本计划核心验收）。
8. **手动**：关掉视图菜单「自动隐藏不可用列」→ 打开 `.7z` → 所有列回到菜单里、打开后显示空白（= 今天的行为）。
9. **手动**：切换 Tile / Content 卡片布局 → 卡片行随格式变化，`.tar` 不显示「压缩后大小」「压缩率」行。
10. **手动**：关闭应用再重启 → 列宽 / 顺序 / 显隐 / 开关状态全部记住。
11. **手动**：F5 刷新同一包 → 列显隐不闪、不丢。
12. **手动**：分卷包（`.7z.001`）与 SFX exe → 按解析后的格式判定（应是 SevenZip），不出现「压缩后大小」列。

---

## 八、范围外

- 按**条目**粒度隐藏单列中的某些单元格（混合加密包必须逐条显示，这是 #90 的价值）。
- 列顺序 / 列宽 / 排序状态的持久化语义变更。
- 设置窗里再放一份同样的开关（两份状态会变成两个数据源）。
- 为 #90 之外的新列做具体实现（本计划只提供机制）。
- Core 层任何改动（可用性是纯 UI 概念）。
- `docs/KNOWN_ISSUES.md` 里既有条目（KI-002 / KI-005 / KI-009）的顺带修复。

---

## 九、待讨论

1. **既有列要不要一并纳入？** 本计划把「压缩后大小」「压缩率」也纳入了可用性表（`.7z` / `.tar` / `.gz` 下隐藏）。好处是行为一致；代价是**改变了现状**（今天用户可以在 `.7z` 上打开这两列，看到空白）。若倾向保守，可只对 #90 新增的两列生效，既有列保持原样。**建议：一并纳入**。
2. **`.tar` 的「压缩后大小」**：`.tar` 未压缩，`CompressedSize == Size`，理论上可显示（信息无害但无用）。`GetCompressedSizeAvailable` 现在对 `.tar` 返回 `true`（既有语义），本计划沿用，不额外收紧。
3. **开关关掉后菜单是否显示被过滤的列**：本计划是「开关关 ⇒ 不做可用性过滤 ⇒ 全部列都出现」，与「偏好/生效分离」一致。确认这是期望行为。
4. **ISO 的加密方式**：ISO 无加密概念，`SevenZipEngine.ListEntriesAsync:1485` 已对 ISO 把 `IsEncrypted` 强制为 `false`。⇒ 加密方式列对 ISO 不适用，纳入过滤。

---

## 十、决策记录

| 日期 | 议题 | 用户原话 / 决定 |
|---|---|---|
| 2026-12-03 | 是否要做自动隐藏 | 「我注意到很多信息是针对不同格式的，那么是不是要加上『不可用的信息列自动隐藏』功能比较好？」→ 确认要做 |
| 2026-12-03 | 实现档位 | 选 **C 方案**（偏好 / 生效值分离）；简单版 B 会污染 `window.json`，放弃 |
| 2026-12-03 | 开关位置 | 「1视图菜单」 |
| 2026-12-03 | 开关默认值 | 「2默认开」 |
| 2026-12-03 | 不支持列在菜单里的表现 | 「3不出现」（不置灰） |

---

## 十一、实施记录

> 开工后回填。

- [ ] 开工前复核 `plans` 与 `alpha` 的 `src/` 是否仍逐字节一致（本文件行号基于 `37a0f3ec`）
- [ ] 任务 1 完成（`UserVisible` 双向适配 + 旧 JSON 兼容）
- [ ] 任务 2 完成（`ColumnAvailability`）
- [ ] 任务 3 完成（偏好字典 + `ApplyColumnVisibility`）
- [ ] 任务 4 完成（`CurrentFormat` 通知）
- [ ] 任务 5 完成（菜单过滤）
- [ ] 任务 6 完成（卡片行叠格式位）
- [ ] 任务 7 完成（设置项 + 命令）
- [ ] 任务 8 完成（菜单项 + i18n）
- [ ] 任务 9 完成（测试）
- [ ] 任务 10 完成（验收 + 文档）
