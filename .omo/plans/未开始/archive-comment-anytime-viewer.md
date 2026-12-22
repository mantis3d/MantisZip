# 目录树「注释」并列节点 + SFX 配置文本（issue #85） / Archive Comment Tree Node + SFX Config

> **状态**: 📋 待实施 | **创建日期**: 2026-12-21 | **最近修正**: 2026-12-22（改为目录树并列节点入口，弃用工具栏按钮） | **优先级**: P2（排在 A 档末位滚动阶段 v0.5.17）
> **排期**: v0.5.17（v0.5.16 之后的滚动阶段，不抢占 v0.5.13 / v0.5.14 / v0.5.15 的窗口）
> **排期理由**: issue #85 现象①是「注释读到了但界面没有回看入口」的失信缺陷，修法是在目录树加一个非目录节点（纯 UI，约 2-3h）；现象②（7z SFX 配置段）需要新增 Core 读取层（3-4h）。两者同属「压缩包级元信息」一条线，合批做比分两次更省，但整体优先级低于已排期的 v0.5.13 / v0.5.14 / v0.5.15，故排 A 档末位滚动阶段。
> **预估工时**: 约 8-11h（Core 3-4h + UI 2.5-3.5h + i18n/文档 0.75h + 测试 2h + 手动验收 1h）
> **分支**: 产品代码落 `alpha`（新功能 + 缺陷修复同批，避免跨 `beta`/`alpha`）；本文件与 `docs/PLAN.md` 的改动属文档类（规则 19）。**本计划立案时在 `beta`，行号基于 `5ba88ad1`**，开工前须复核 `alpha` 的 `src/` 是否仍逐字节一致。
> **关联计划**: `archive-encryption-method-column.md`（#90 的「条目注释」列 —— **条目级**注释字段，与本计划的**包级**归档注释不同，两者不冲突但需互引）、`preview-memory-first.md`（✅ 已完成）
> **前置**: 无
> **原型**: [docs/prototypes/archive-comment-tree-node.html](docs/prototypes/archive-comment-tree-node.html)（2026-12-22 用户确认方案 1：注释节点在根节点上方、与根节点并列；不要「只读」小标）
> **决策来源**: 2026-12-21 ~ 2026-12-22 与用户逐条拍板（见 §十）

---

## TL;DR

1. **现象①（选中条目后注释消失、且无回看入口）在目录树加一个「注释」并列节点**：放在 `FolderTreeItems` 的第 0 位（根节点 `FolderTreeRoot` **上方**），与根节点平级。它是 `FolderNode` 子类 `CommentFolderNode`，`FullPath` 用哨兵值 `"\0comment"`，不对应任何真实目录。点它 → 右侧预览面板显示注释全文；点根节点或任意目录节点 → 回到文件浏览。
2. **无注释的包根本不显示这个节点**：`_archiveComment` 为空时 `CommentFolderNode` 不进 `FolderTreeItems`，满足 issue 验收标准「不显示空入口」。
3. **现象②（7z SFX 配置段看不见）需要新增 Core 读取层**：`;!@Install@!UTF-8! … !@InstallEnd@!` 位于 PE 镜像之后的覆盖层（Overlay），现有 `ArchiveCommentReader` 的 `switch` 对 `ArchiveFormat.SevenZip` 走 `_ => null`，而 SFX 经 `ResolveReaderFormat` 恒被判成 `SevenZip` ⇒ 必然读不到。新增 `SfxConfigReader` 在覆盖层按定界串提取。

**不做**：RAR4 归档注释（7z.dll 不解析 CMT 块）、旧式 `runSFXWizard` / `7zS.sfx` 自解压安装包的 `setup config` 流、工具栏/状态栏按钮（本方案已取代）、条目级注释列（归 #90）。

---

## 一、背景

### 1.1 问题来源

[issue #85](https://github.com/mantis3d/MantisZip/issues/85)「SFX 压缩包注释：选中条目后注释消失，且 7z SFX 配置文本无法查看」（label `enhancement`，type `Bug`，2026-11-10 开，parent #76，来源 #76 图1 / 图2）。

- **现象①（RAR SFX）**：打开 `Test_Rar_SFX.exe` 后根目录能看到注释（`Setup=CalcXP.exe`、`TempMode`、`Silent=1`、`Overwrite=1`）；点选 `CalcXP.exe` 或任意其它条目后注释不再显示，界面上没有任何重新打开注释的入口。
- **现象②（7z SFX）**：7z SFX 中存在可读文本 `;!@Install@!UTF-8! … Progress=… GUIMode="2" … RunProgram=… !@InstallEnd@!`，当前界面与预览区都看不到。
- 评论（peter8777555, 2026-11-17）：「SFX EXE 文件 都是在 Overlay 附加，所以 只要读 Overlay 就可以了。」

### 1.2 期望与验收标准（issue 原文）

期望：① 增加随时可用的「查看注释」入口，选中任意条目时也能看；② RAR / ZIP SFX 展示归档注释（只读，ZIP 保留现有编辑入口）；③ 7z SFX 先调查可读字段再定展示形式。

验收：
- 打开 RAR SFX 并选中任意文件后，仍可通过明确入口看到注释。
- 7z SFX 能看到配置 / 注释文本。
- 无注释的压缩包**不显示空入口或给出明确提示**。
- 不影响现有 ZIP 注释编辑功能。

---

## 二、已确认的产品定义（2026-12-22 用户拍板）

| 项 | 定义 | 来源 |
|---|---|---|
| 入口位置 | **左侧目录树**，在 `FolderTreeItems` 最前面插入「注释」节点，位于根节点（`FolderTreeRoot`）**上方**，与根节点并列 | 2026-12-22 用户：「在左侧目录树上加一个节点，与根目录并列，点击这个节点显示注释」；「你先用方案 1 出一个html的原型」 |
| 视觉样式 | 图标 = 现有资源 `IconChat`（与编辑菜单注释项一致）；文字颜色 = `ThemeAccentBrush`（淡蓝强调色，一眼看出非目录）；**不带「只读」小标**、不带展开箭头（`Children` 恒空） | 2026-12-22 用户：「我觉得这个设计可以，『只读』图标感觉可以不要」 |
| 存在条件 | 仅当 `_archiveComment` 非空时出现在 `FolderTreeItems`；无注释 / 关包 → 从集合移除 | issue 验收标准第 3 条 |
| 点击行为 | 右侧预览面板切到注释全文（复用 `Preview.ShowArchiveComment`），VM 的 `IsPreviewVisible` 同时置 true（确保宿主面板可见）；**不改变 `CurrentFolder`**，文件列表保持当前目录内容 | 原型已验证 |
| 编辑入口 | 保持不变：仅 ZIP 走 `EditComment`；RAR / 7z SFX 注释只读 | issue 期望第 2 条 |
| 与 #90 边界 | #90 是**条目级**注释列；本计划是**包级**归档注释 | PLAN.md L239 |

---

## 三、现状（每条都带落点）

### 3.1 读取层已可用，问题在展示层

- `src/MantisZip.Core/Utils/ArchiveCommentReader.cs`：`ReadComment(string archivePath, ArchiveFormat format, string? password = null)` 开头先 `SfxProbe.TryGetPayloadFormat(archivePath)` 修正格式，再 `switch`：
  - `Zip` → `ZipCommentHelper.ReadComment` 去空白
  - `Rar` → `SevenZipExtractorFactory.Create` 遍历 `ArchiveProperties` 找 `Comment`
  - `_` → **null**（7z SFX 走这里，是现象②直接原因）
- 全仓**唯一调用方** = `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:1813`，`tests/` 零命中。

### 3.2 打开流程与 `_archiveComment` 生命周期

- `MainWindowViewModel.cs:1805-1830`：`CurrentArchivePath = path;` → `_currentFormat = ArchiveFormatHelper.GetFormat(path);` → `_archiveComment = ArchiveCommentReader.ReadComment(path, _currentFormat, _currentPassword);`（`:1813`）→ `FolderTreeRoot = ArchiveTreeBuilder.BuildTree(...)`（`:1824`）→ `FolderTreeRoot.IsExpanded = true`（`:1825`）→ `SelectedFolder = FolderTreeRoot`（`:1826`）。
- `_archiveComment`（`:26`）全部引用：`:1807` 注释、`:1813` 赋值、`:1939` 关包清空、`:2280-2282` `EditComment` 保存后同步、`:1839` 关包无、`Navigation.cs:79/:81` 展示。
- 保存注释后 `_archiveComment` 更新，注释节点也需跟着出现 / 消失（见 §4.1.3）。

### 3.3 展示时机与目录树结构

`src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Navigation.cs:77-90` `UpdatePreviewForFolder()`：只有 `string.IsNullOrEmpty(CurrentFolder) && !string.IsNullOrEmpty(_archiveComment)` 才调 `Preview.ShowArchiveComment`；一旦用户在文件列表选中了条目，切目录时 `SelectedEntry != null` 就不会显示注释。

目录树现有接线：

- XAML `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml:177-204`：
  - `TreeView ItemsSource="{Binding FolderTreeItems}" SelectedItem="{Binding SelectedFolder}"`（`:178-179`）
  - `Style Selector="TreeViewItem"`：`IsExpanded="{Binding IsExpanded}"`、`IsVisible="{Binding IsVisible}"`、`MinHeight="{DynamicResource ControlHeightSm}"`（`:183-187`，符合规则 7）
  - `TreeDataTemplate ItemsSource="{Binding Children}"` → `StackPanel` 里 `PathIcon Data="{Binding IconKey, Converter={StaticResource GeometryResourceConverter}}" Foreground="{DynamicResource ThemeTextPrimaryBrush}"` + `TextBlock Text="{Binding Name}"`（`:196-200`）
- `FolderTreeItems`（`ObservableCollection<FolderNode>`，`MainWindowViewModel.cs:702`）：`partial void OnFolderTreeRootChanged(FolderNode? value)`（`:1557-1562`）里 `Clear()` 后把 `value` `Add` 进去 —— **这就是插入注释节点的唯一挂点**。
- `FolderNode`（`src/MantisZip.Core/Services/ArchiveTreeBuilder.cs:9-71`）：`Name` / `FullPath` / `Icon` / `public virtual string? IconKey => string.IsNullOrEmpty(FullPath) ? "IconArchive" : "IconFolder";` / `Children`（`List<FolderNode>`）/ `IsExpanded` / `IsSelected` / `IsVisible` / `ExpandAll()` / `CollapseAll()`。已有子类先例：`PreviewTreeNode : FolderNode`（`Models/PreviewTreeNode.cs:13`）。根节点构造在 `ArchiveTreeBuilder.cs:105`（`FullPath = ""`）。

### 3.4 目录树节点被选中时的现有触发链

`MainWindowViewModel.cs:1546-1552`：

```csharp
partial void OnSelectedFolderChanged(FolderNode? value)
{
    if (value != null)
    {
        NavigateToFolder(value);
    }
}
```

`NavigateToFolder(FolderNode node)`（`Navigation.cs:54-70`）：

```csharp
if (_allRawItems == null) return;
if (CurrentFolder == node.FullPath) return;   // ← 注释节点不特殊处理的话会撞这条早退或污染 CurrentFolder
...
CurrentFolder = node.FullPath;
PopulateEntries();
UpdatePreviewForFolder();
NotifyNavigationState();
```

⇒ **`CommentFolderNode` 必须在 `OnSelectedFolderChanged`（或 `NavigateToFolder` 入口）被拦截**：不能走 `CurrentFolder = node.FullPath`（否则 `"\0comment"` 会被当成目录路径塞进 `PopulateEntries()`、面包屑和返回栈，产生假目录）。正确做法：单独走「显示注释」分支，**不动 `CurrentFolder` / `PopulateEntries` / `_backStack`**。

其它 `SelectedFolder` 消费点（已 grep 核实，无隐藏副作用）：
- `GoBack` / `GoForward`（`Navigation.cs:404-455`）：内部 `var node = FindNode(FolderTreeRoot, target) ?? FolderTreeRoot; SelectedFolder = node;` —— 只找真实路径节点，不会误选注释节点。
- 重开包恢复选中（`MainWindowViewModel.cs:2176-2186`）：`FindNode(FolderTreeRoot, savedEntryName/savedFolder)` —— 同理只找真实路径节点。
- 导航路径反查（`Navigation.cs:47/:110` `FindNode(FolderTreeRoot, path)`）：只在 `FolderTreeRoot` 子树内搜，不碰 `FolderTreeItems` 顶层其他成员 ⇒ 注释节点不在 `FolderTreeRoot.Children` 下时天然免疫。

### 3.5 两个 `IsPreviewVisible` 同名不同义

`PreviewViewModel.IsPreviewVisible`（`PreviewViewModel.cs:68`，内容驱动）vs `MainWindowViewModel.IsPreviewVisible`（`MainWindowViewModel.cs:919`，菜单勾选态 / `PreviewPanelHost` 宿主可见性）。**显示注释时两者都要为 true**（命令 / 分支里显式 `IsPreviewVisible = true`）。

`PreviewViewModel.ShowArchiveComment`（`:1148-1175`）会 `Clear()` → 设字体字号 → `TextContent` / `PreviewType.Text` / `IsPreviewVisible` / `IsToolbarVisible` / `PreviewHeaderText = T("Preview_ArchiveCommentTitle")` → `UpdateCommonMetadata`。

### 3.6 目录筛选 `TreeFilterText` 的影响

`MainWindowViewModel.cs:1019-1048` `ApplyTreeFilter` 只对 `FolderTreeRoot` 递归调 `ApplyTreeFilterRecursive`，**不会触碰**挂在 `FolderTreeItems` 顶层的 `CommentFolderNode` ⇒ 用户输入筛选词时注释节点保持可见（合理：它不是目录）。若日后希望注释节点也参与筛选，再加 `IsVisible` 同步即可（本轮不做）。

### 3.7 编辑入口与 SFX 判定（不变项）

- `EditComment`（`MainWindowViewModel.cs:2248-2292`）与 `ArchiveCommentDialog` 都是 ZIP 专用；菜单入口 `Controls/Menus/EditMenuItems.axaml:73-75` 绑 `EditCommentCommand`（`Menu_ArchiveComment` 只此一处绑定）。本计划不动编辑入口。
- `src/MantisZip.Core/Abstractions/ArchiveEngine.cs:750` `ResolveReaderFormat`：非已知扩展名且 `SfxProbe.TryGetPayloadFormat(filePath) is not null` ⇒ `ArchiveFormat.SevenZip`。⇒ SFX 恒走 `SevenZip`，与 §3.1 `_ => null` 对上。

### 3.8 SFX 覆盖层与 7z 配置段位置

- `src/MantisZip.Core/Utils/SfxProbe.cs`（351 行）：
  - 常量 `HeaderWindowBytes = 16*1024`（`:59`）、`TailWindowBytes = 8*1024`（`:62`）、`ForwardScanBytes = 1024*1024`（`:65`）、`ScanChunkBytes = 64*1024`（`:67`）。
  - `:256 private static bool TryGetImageEnd(ReadOnlySpan<byte> header, long fileLength, out long imageEnd)`：解析 `MZ` / `PE\0\0` / 节表，逐节取 `max(rawPointer + rawSize)`，校验 `end > 0 && end <= fileLength` —— 返回的正是**覆盖层起点**。当前私有，需暴露。
  - `:306 ScanForPayload`：分块 + `MaxSignatureLength` 重叠扫描模板。
- 7z SFX 配置段的三个位置：① SFX 模块资源/数据段（默认配置）；② **生成的 exe 末尾紧随 PE 镜像之后**（`-sfx` 带 `config.txt` 时追加）—— 本计划主战场；③ 归档内 `setup config` 流（旧式安装包型，明确不做）。

---

## 四、方案

### 4.1 目录树「注释」并列节点（现象①，纯 UI 2.5-3.5h）

**4.1.1 新增 `CommentFolderNode`（UI 项目内）**

落点：`src/MantisZip.UI.Avalonia/Models/CommentFolderNode.cs`（不进 Core，避免污染共享模型层）。

```csharp
namespace MantisZip.UI.Avalonia.Models;

/// <summary>
/// 目录树顶部的「注释」并列节点（issue #85）：不是目录，FullPath 用哨兵值与真实路径隔离，
/// 不进入目录导航 / 历史栈，点击只切换右侧预览面板到注释全文。
/// </summary>
public sealed class CommentFolderNode : FolderNode
{
    public const string SentinelFullPath = "\0comment";

    public CommentFolderNode(string displayName)
    {
        Name = displayName;
        FullPath = SentinelFullPath;
        IsExpanded = false;
    }

    public override string? IconKey => "IconChat";
}
```

**4.1.2 挂进 `FolderTreeItems`（`MainWindowViewModel.cs`）**

`partial void OnFolderTreeRootChanged(FolderNode? value)`（`:1557`）改造：

```csharp
FolderTreeItems.Clear();
if (value != null && HasArchiveComment)   // 注释节点放在根节点上方（方案 1）
    FolderTreeItems.Add(CreateCommentNode());
if (value != null)
    FolderTreeItems.Add(value);
```

配套派生属性（遵守「禁止逐字段 `[NotifyPropertyChangedFor]`」约定，集中通知）：

```csharp
private CommentFolderNode? _commentNode;

public bool HasArchiveComment => !string.IsNullOrWhiteSpace(_archiveComment);

private CommentFolderNode CreateCommentNode()
    => _commentNode ??= new CommentFolderNode(LocalizationManager.T("Tree_ArchiveCommentNode"));
```

在以下位置调用 `RefreshCommentTreeNode()`（该方法按 `HasArchiveComment` 同步 `FolderTreeItems` 中注释节点的存在性、刷新文案，并通知 `HasArchiveComment`）：
1. 打开包设好 `_archiveComment` 后（`:1813` 附近 —— 注意当前顺序：`_archiveComment` 赋值在 `FolderTreeRoot = ...` 之前，所以首次由 `OnFolderTreeRootChanged` 自动插入，无需额外调用；但切语言时要刷新 `Name`）；
2. `EditComment` 保存成功后（`:2282` `_archiveComment = ...` 之后）—— ZIP 首次写入注释时节点**即时出现**、清空注释时**即时消失**；
3. 关包清空处（`:1939`）—— 在 `FolderTreeRoot = null`（`:1937`）已清空 `FolderTreeItems` 之后再调一次 `RefreshCommentTreeNode()`，确保 `_commentNode` 缓存重置、状态干净；
4. `OnCultureChanged`（`:1513`）—— 语言切换后更新注释节点 `Name`（`FolderNode.Name` 是普通属性、无变更通知 ⇒ 刷新做法 = 在 `FolderTreeItems` 里**替换**该节点实例，而不是改 `Name`）。

> ⚠️ 实现注意：`FolderNode.Name` 没有 `PropertyChanged` 通知，切语言时直接赋 `node.Name` UI 不会刷新。用「新建实例替换 `FolderTreeItems[idx]`」即可（成本低、无列表闪动）。这一点写进实现清单。

**4.1.3 点击拦截与显示（`OnSelectedFolderChanged`）**

`MainWindowViewModel.cs:1546` 改为：

```csharp
partial void OnSelectedFolderChanged(FolderNode? value)
{
    if (value is CommentFolderNode)
    {
        ShowArchiveCommentInPreview();
        return;
    }
    if (value != null)
    {
        NavigateToFolder(value);
    }
}

private void ShowArchiveCommentInPreview()
{
    if (string.IsNullOrEmpty(_archiveComment)) return;
    IsPreviewVisible = true;                       // 宿主面板可见性（§3.5）
    Preview.ShowArchiveComment(_archiveComment, Path.GetFileName(CurrentArchivePath ?? string.Empty), _archiveCommentTitle);
}
```

要点与连带行为核对：
- **不动 `CurrentFolder`、不推 `_backStack`、不清 `SelectedEntry`、不调 `PopulateEntries`** ⇒ 右侧条目列表仍是当前目录的文件，用户看注释时不会丢失列表上下文。
- **选回根节点或任意目录时自动退出注释展示**：因为选中注释节点时 `CurrentFolder` 没变（例如仍是 `""`），再点根节点会撞 `NavigateToFolder` 的 `if (CurrentFolder == node.FullPath) return;`（`Navigation.cs:59`）！
  - **必须顺手修这个早退**（原工具栏方案就要修它，这里仍然需要）：`Navigation.cs:59` 早退改为：
    ```csharp
    if (CurrentFolder == node.FullPath)
    {
        if (SelectedEntry == null) UpdatePreviewForFolder();
        return;
    }
    ```
    这样：选中注释节点后 `Preview` 正显示注释，点根节点 → `SelectedEntry` 若为空则 `UpdatePreviewForFolder()` 按「根目录 + 有注释」规则重显注释（与当前设计一致），若为 null 时 `Preview.Clear()` 之外不会残留注释。若希望「选中注释节点后点根节点回到普通根目录视图」，把 `UpdatePreviewForFolder` 的触发条件在早退分支固定执行（`UpdatePreviewForFolder()` 内部本身已处理 `SelectedEntry == null` 才 `Clear` 的逻辑，改为直接调用 `UpdatePreviewForFolder()` 更稳 —— 因为 `SelectedEntry` 此时若非 null，用户看的是旧条目预览还是注释？建议在点根节点时 `SelectedEntry` 清空或预览跟随目录刷新，**开工时用一个 UI 用例钉死：注释 → 根节点 → 再点目录节点，不出现预览残留错位**）。
- **在 `GoBack` / `GoForward` / `NavigateToFolderPath` 里**：它们的 `SelectedFolder = node` 会触发 `OnSelectedFolderChanged`，若 `CurrentFolder` 恰好等于目标值也可能被 `:59` 早退跳过 —— 验收用例 5 覆盖「面包屑回根目录」场景，确保 `:108 UpdatePreviewForFolder()` 正常执行。
- **目录树视觉细节**：`TreeDataTemplate` 按 `IconKey` 渲染 `IconChat`（`ArchiveContentView.axaml:196` 的 `GeometryResourceConverter` 已支持），**不改模板**也能用！颜色区分靠 `IconKey` 区分之外，若想让文字/图标呈强调色，可在 `FolderNode` 增加一个可选虚属性（或在 XAML 用 `DataType` 选择器样式，成本略高）。**最简做法**：先只换 `IconChat` 图标 + 文字 `Name = "注释"`（树里其他节点都是文件夹图标，注释气泡图标本身已经够醒目）。若坚持强调色文字：给 `FolderNode` 加 `public virtual string? TextBrushKey => null;`，XAML `TextBlock.Foreground` 保持默认 + 对非 null 走 converter —— 这属于锦上添花，本计划列为**可选项（0.5h）**，不阻塞交付。

> 原型 HTML 里把注释行做成了淡蓝字色，但正式实现优先用「`IconChat` 图标 + 默认文本色」，与目录树既有视觉一致、代码改动最小（去掉 XAML 模板改动）。原型保留「只读小标」开关供回看，但产品默认**不做小标**。

### 4.2 现象②：7z SFX 配置段（Core，3-4h）

**4.2.1 新增 `src/MantisZip.Core/Utils/SfxConfigReader.cs`**

```csharp
public static class SfxConfigReader
{
    private const string ConfigStart = ";!@Install@!UTF-8!";
    private const string ConfigEnd   = "!@InstallEnd@!";

    public static string? TryReadConfig(string filePath)
}
```

算法：
1. `SfxProbe.TryGetOverlayStart(filePath, out long overlayStart)`（**新增公开方法**，内部复用 `:256 TryGetImageEnd`；非 `MZ` / 解析失败返回 false）。
2. 扫描 `[overlayStart, min(length, overlayStart + ForwardScanBytes))`，分块 + `ConfigStart.Length - 1` 字节重叠，按 ASCII 找 `ConfigStart`；找到后往后找 `ConfigEnd`，取中间字节 `Encoding.UTF8.GetString`。
3. 窗口内没找到 ⇒ 再扫尾窗 `[max(0, length - TailWindowBytes), length)` 兜底。
4. 有起无止 / 文本全空白 ⇒ null；全程 `try/catch` + `CoreLog.Trace`（与 `ArchiveCommentReader` 一致）。

**4.2.2 接入 `ArchiveCommentReader`**

保留 ZIP / RAR5 优先级，内嵌归档注释读不到再兜底覆盖层配置：

```csharp
var comment = format switch { Zip => ..., Rar => ..., _ => null };
if (!string.IsNullOrWhiteSpace(comment)) return comment;

return SfxProbe.TryGetOverlayStart(archivePath, out _)
    ? SfxConfigReader.TryReadConfig(archivePath)
    : null;
```

**4.2.3 展示标题与「配置 vs 注释」区分**

- `PreviewViewModel.ShowArchiveComment` 增加可选参数 `string? title = null`，默认 `T("Preview_ArchiveCommentTitle")`。
- VM 增字段 `string? _archiveCommentTitle`：打开包读到注释时判定——`CurrentArchivePath` 是 SFX 且来源是覆盖层配置（7z SFX 通常注释即配置）时取 `T("Preview_SfxConfigTitle")`（「SFX 配置」），否则 `T("Preview_ArchiveCommentTitle")`。判据简化：**内嵌格式 `SfxProbe.TryGetPayloadFormat` 为 SevenZip 时标题用「SFX 配置」**（7z SFX 里能读到的文本基本就是配置段）；关包时 `_archiveCommentTitle = null` 一并清空。

### 4.3 i18n（规则 13）

三份 `strings.*.json`（保持 UTF-8 BOM + CRLF，插在 `{` 后）成对新增：

| Key | zh-CN | en | zh-TW | 用途 |
|---|---|---|---|---|
| `Tree_ArchiveCommentNode` | 注释 | Comment | 註解 | 目录树节点文字（C# 侧 `LocalizationManager.T()` 读取，**不进** XAML `keys` 数组） |
| `Preview_SfxConfigTitle` | SFX 配置 | SFX Configuration | SFX 設定 | 7z SFX 预览标题（C# 侧读取，不进 `keys` 数组） |

本方案**无新增 XAML 文案绑定**，所以 `MainWindowViewModel.cs:288-332` 的 `keys` 数组**不需要改动**，`i18n-bindings` 守卫无新增负担。

---

## 五、实现清单

| # | 任务 | 落点 | 估时 |
|---|---|---|---|
| 1 | `SfxProbe.TryGetOverlayStart` 公开覆盖层起点 | `src/MantisZip.Core/Utils/SfxProbe.cs`（`:256` 附近） | 0.5h |
| 2 | 新增 `SfxConfigReader` | `src/MantisZip.Core/Utils/SfxConfigReader.cs`（新建） | 2h |
| 3 | 接入注释读取链 + 格式标注 | `src/MantisZip.Core/Utils/ArchiveCommentReader.cs`（switch 兜底；需要时可提供 `IsSfxConfig` 重载供 VM 定标题） | 0.75h |
| 4 | 新增 `CommentFolderNode` | `src/MantisZip.UI.Avalonia/Models/CommentFolderNode.cs`（新建） | 0.25h |
| 5 | VM：插入/移除节点 + 语言刷新 + 点击拦截 | `ViewModels/MainWindowViewModel.cs`（`OnFolderTreeRootChanged :1557`、`OnSelectedFolderChanged :1546`、`RefreshCommentTreeNode`、`:1813/:1939/:2282` 挂点、`OnCultureChanged :1513` 实例替换、`_archiveCommentTitle`） | 1.5h |
| 6 | VM：同目录早退补刷新 | `ViewModels/MainWindowViewModel.Navigation.cs:59`（改为在早退分支按需要刷新预览，避免注释残留） | 0.5h |
| 7 | 预览标题参数 | `ViewModels/PreviewViewModel.cs:1148`（`ShowArchiveComment(..., string? title = null)`） | 0.25h |
| 8 | i18n 三语 2 个新 key | `Localization/strings.{zh-CN,en,zh-TW}.json`（UTF-8 BOM + CRLF） | 0.25h |
| 9 | Core 测试 | `tests/MantisZip.Tests/SfxConfigReaderTests.cs`（新建，沿用 `FormatDetectionContainerTests` 合成 PE 桩模式） | 2h |
| 10 | UI 行为与接线测试 | `tests/MantisZip.UI.Avalonia.Tests/ArchiveCommentTreeNodeTests.cs`（新建，真实 VM 断言，见 §7） | 1.5h |
| 11 | 文档（里程碑 + 细节 + KNOWN_ISSUES） | `docs/PROGRESS.md`、`docs/progress-avalonia-detail.md`、`docs/KNOWN_ISSUES.md`（KI-029 / KI-030） | 0.75h |
| 12 | 手动验收 | §7 第 6 组 | 1h |

**合计约 8-11h**（区间中值；含 0.5h 弹性，不含可选的强调色文字刷）

---

## 六、风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| 点注释节点时 `CurrentFolder` 不变，再点根节点触发 `:59` 早退 | 注释残留在预览区、或表现与目录状态不符 | §4.1.3 已要求修改早退分支并写 UI 用例「注释 → 根节点 → 目录节点 → 注释」全链路断言 `Preview.PreviewHeaderText` 与 `IsPreviewVisible` |
| `FolderTreeItems` 顶层多了一个节点，`FolderTreeItems.Count` 被旧代码当作目录数 | 统计 / 计数偏差 | 已 grep：`FolderTreeItems` 仅被 XAML `ItemsSource` 与 `OnFolderTreeRootChanged` 使用，无别处按 Count 计算目录数；UI 测试加一条「有注释时 `FolderTreeItems[0]` 是 `CommentFolderNode`、最后一个才是 `FolderTreeRoot`」 |
| 重开包时旧的 `_commentNode` 缓存残留 | 跨包复用旧实例 | `RefreshCommentTreeNode()` 在关包处 `_commentNode = null` 并重置集合 |
| 用户搜索目录（`TreeFilterText`）时注释节点不受影响 | 可能被视为「筛不掉它」 | 符合语义（它不是目录）；写入文档 §3.6 避免测试误判为 bug |
| 7z SFX 配置段在模块资源段而非覆盖层 | 读不到 | 本计划目标场景是 `-sfx` 带 `config.txt` 生成的样本（配置在覆盖层）；覆盖层找不到时返回 null，节点不出现，绝不报错或空白 |

---

## 七、验收口径

1. `pwsh -File scripts\verify-repo.ps1 -Task build -Target core` → 退出码 0。
2. `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia` → 退出码 0。
3. `pwsh -File scripts\verify-repo.ps1 -Task test -Target tests` 与 `-Task test -Target ui-tests` → 退出码 0（含新增 `SfxConfigReaderTests` 与 `ArchiveCommentTreeNodeTests`）。
4. `pwsh -File scripts\verify-repo.ps1 -Task i18n` 与 `-Task check` → 退出码 0。
5. **无头 VM 测试**（`ArchiveCommentTreeNodeTests`，必须用 `AppSettingsTestSandbox`）：
   - 有注释压缩包 → `FolderTreeItems.Count == 真实顶层数 + 1`，`[0]` 为 `CommentFolderNode`、`[Count-1]` 为 `FolderTreeRoot`（若 `FolderTreeRoot` 是单根顶层则下标 1）；
   - 无注释压缩包 → `FolderTreeItems` 中无 `CommentFolderNode`；
   - 选中 `CommentFolderNode` → `Preview.TextContent == _archiveComment`、`IsPreviewVisible == true`（VM 与 `Preview` 两者）、`CurrentFolder` 与 `_backStack` **不变**；
   - 选中任意文件后再选中 `CommentFolderNode` → 注释重新显示（issue 核心验收）；
   - ZIP 首次写注释 → 节点出现；清空注释 → 节点消失；关包 → 节点移除、`_archiveComment == null`。
6. **手动**（真机 Win10 22H2）：
   - ① 打开 `Test_Rar_SFX.exe` → 点 `CalcXP.exe` → 点目录树「注释」→ 右侧显示 `Setup=…` 全文，中间文件列表不变；
   - ② 打开 7z SFX 样本（`7z a -sfx7z.sfx` + `config.txt`）→ 注释节点存在、标题为「SFX 配置」、含配置段正文；
   - ③ 打开无注释 zip → 目录树顶部直接是根节点，没有注释节点；
   - ④ 查看注释 → 点根节点 → 点其他目录 → 再点注释：预览切换正确无残留；
   - ⑤ 编辑 ZIP 注释保存 → 注释节点文字内容与预览同步更新；清空注释保存 → 节点消失；
   - ⑥ 切换界面语言 → 注释节点名称变为对应语言。

---

## 八、范围外

- **RAR4 归档注释**（7z.dll 不解析 CMT 块）。
- **旧式 `runSFXWizard` / `7zS.sfx` 自解压安装包**的 `setup config` 流。
- **加密 RAR5 在事后补输密码时不重读注释**（`_archiveComment` 只在打开那一刻读一次，`:1813`；属既有行为）。
- **条目级注释列**（归 #90）。
- **工具栏 / 状态栏按钮入口**（被目录树节点方案取代，不再实现）。
- **目录筛选 `TreeFilterText` 联动隐藏注释节点**（语义上它是查看入口而非目录，有意不参与筛选）。

以上前三条按规则 21 在实施时登记 `docs/KNOWN_ISSUES.md`（编号从 **KI-029** 起，KI-026 已入档案区）。

---

## 九、待讨论

1. **注释节点的文字颜色是否上强调色？** 现计划取「`IconChat` 图标 + 默认文本色」（零 XAML 改动）。原型里展示过淡蓝强调色版本（`ThemeAccentBrush`），若用户希望保留，给 `FolderNode` 加一个 `TextBrushKey` 虚属性并在 `TextBlock` 挂转换器即可（+0.5h）。
2. **从「注释」节点点回根节点时，预览显示「注释」还是「空/普通信息」？** 因为根目录现有规则就是「根目录有注释自动显示注释」，两者按现状会一致显示注释；若你希望「点根节点看包信息、点注释节点才看注释」，需要把 `UpdatePreviewForFolder` 的根目录自动显示行为一并改成只在打开包时触发一次（改动面变大，本计划默认**不改**根目录现状行为）。

---

## 十、决策记录

| 日期 | 议题 | 用户原话 / 决定 |
|---|---|---|
| 2026-12-21 | 三个候选载体 | A=复用 `ArchiveCommentDialog` 只读模式 / B=复用预览面板 `ShowArchiveComment` / C=信息面板加一行 ⇒ **用户选 B** |
| 2026-12-21 | 工具栏按钮变色与选根目录 | 用户：「工具栏或者状态栏加按钮，颜色随有无注释切换」「选根目录也应该显示注释」（已被下条取代） |
| 2026-12-22 | 入口改为目录树并列节点 | 用户：「我又有了一个想法，把我刚才说的工具栏上的图标，改成在左侧目录树上加一个节点，与根目录并列，点击这个节点显示注释，你看这个想法是否更合理？」⇒ 评估后采纳，取代工具栏按钮 |
| 2026-12-22 | 并列位置与原型 | 用户：「你先用方案 1 出一个html的原型，放到 docs/prototypes/ 里面我看看」⇒ 方案 1 = 注释节点在根节点**上方** |
| 2026-12-22 | 原型验收 | 用户：「我觉得这个设计可以，『只读』图标感觉可以不要。别的都行，改计划吧。」⇒ 去掉小标，改本计划为目录树方案 |

---

## 十一、实施记录

> 开工后回填。

- [ ] 开工前复核 `alpha` 的 `src/` 是否仍与本文件行号一致（行号基于 `beta` 的 `5ba88ad1`）；不一致则先重核 §3 全部落点
- [ ] 写 UI 用例确认「注释 → 根节点」早退分支的预览终态（锁定 §4.1.3 与 §九 第 2 条的口径）
- [ ] 本机准备 7z SFX 样本：`7z a -sfx7z.sfx` + `config.txt`（含 `;!@Install@!UTF-8!` 段）
