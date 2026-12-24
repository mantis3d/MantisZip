# 目录树「注释」并列节点 + SFX 配置文本（issue #85） / Archive Comment Tree Node + SFX Config

> **状态**: ✅ 已完成（2026-12-23 实施并归档，未升版本号） | **创建日期**: 2026-12-21 | **最近修正**: 2026-12-23（完工回填实施记录） | **优先级**: P2（issue #85 失信缺陷提前插队）
> **排期**: 2026-12-23 用户拍板**现在就做**、提前从原 v0.5.17 插队消化；**不升版本号**（当前 `Version = 0.5.10`，规则 2），原 `docs/PLAN.md` 的「阶段 v0.5.17」整节撤下，避免日后重复实施。
> **预估工时**: 约 8-11h
> **分支**: **留在 `beta` 分支直接改产品代码**（2026-12-23 用户明确拍板「留在 beta 直接改产品代码」；规则 19 要求在回复与提交信息里注明「在 beta 分支改代码」及其原因：计划文档已提交在 `beta` 的 `4254dcca`，用户选择文档与代码同分支一次交付、不搬动分支）。
> **关联计划**: `archive-encryption-method-column.md`（#90 的「条目注释」列 —— **条目级**注释字段，与本计划的**包级**归档注释不同）、`preview-memory-first.md`（✅ 已完成）
> **前置**: 无
> **原型**: [docs/prototypes/archive-comment-tree-node.html](docs/prototypes/archive-comment-tree-node.html)（2026-12-22 用户确认方案 1：注释节点在根节点上方、与根节点并列；不要「只读」小标）
> **决策来源**: 2026-12-21 ~ 2026-12-23 与用户逐条拍板（见 §十）

---

## TL;DR

1. **现象①（选中条目后注释消失、且无回看入口）在目录树加一个「注释」并列节点**：放在 `FolderTreeItems` 的第 0 位（根节点 `FolderTreeRoot` **上方**），与根节点平级。它是 `FolderNode` 子类 `CommentFolderNode`（UI 项目内），`FullPath` 用哨兵值 `"\0comment"`，`IconKey => "IconChat"`，文字用默认文本色（不改 XAML 模板、不给 Core `FolderNode` 加画刷属性），不带「只读」小标。
2. **预览状态用唯一显式布尔 `_isViewingArchiveComment` 驱动，目录树高亮跟着预览走**：进入注释预览只走 `ShowArchiveCommentInPreview()`（置 `_isViewingArchiveComment = true`）；用户点选文件条目时清掉该标记并把 `SelectedFolder` 同步回 `CurrentFolder` 对应的目录节点（高亮离开「注释」节点，既防止注释残留，也保证下次再点「注释」节点必然触发 `SelectedItem` 变化）。根目录不再由 `UpdatePreviewForFolder` 自动弹注释——改为**打开包流程末尾显式调用一次 `ShowArchiveCommentInPreview()`**（若包有注释），此后点根节点看的是普通目录视图。
3. **无注释的包根本不显示这个节点**：`HasArchiveComment`（`!string.IsNullOrWhiteSpace(_archiveComment)`）为 false 时 `CommentFolderNode` 不进 `FolderTreeItems`；ZIP 编辑注释写入/清空后节点即时出现/消失。
4. **现象②（7z SFX 配置段看不见）新增 Core 覆盖层读取**：新增 `SfxProbe.TryGetOverlayStart` 公开覆盖层起点 + `SfxConfigReader.TryReadConfig` 按 `;!@Install@!UTF-8!` … `!@InstallEnd@!` 定界串提取 UTF-8 配置文本；`ArchiveCommentReader` 保留内嵌 ZIP/RAR 注释优先级，读不到再兜底覆盖层配置，并通过 `out bool isSfxConfig` 告知来源供预览标题显示「SFX 配置」（所有显示路径统一用 `_archiveCommentTitle`）。

**不做**：RAR4 归档注释（7z.dll 不解析 CMT 块）、旧式 `runSFXWizard` / `7zS.sfx` 自解压安装包的 `setup config` 流、工具栏/状态栏按钮（本方案已取代）、条目级注释列（归 #90）。

---

## 一、背景

### 1.1 问题来源

[issue #85](https://github.com/mantis3d/MantisZip/issues/85)「SFX 压缩包注释：选中条目后注释消失，且 7z SFX 配置文本无法查看」（label `enhancement`，type `Bug`，2026-11-10 开，parent #76）。

- **现象①（RAR SFX）**：打开 `Test_Rar_SFX.exe` 后根目录能看到注释（`Setup=CalcXP.exe`、`TempMode` 等）；点选 `CalcXP.exe` 或任意其它条目后注释不再显示，界面上没有任何重新打开注释的入口。
- **现象②（7z SFX）**：7z SFX 中存在可读文本 `;!@Install@!UTF-8! … RunProgram=… !@InstallEnd@!`，当前界面与预览区都看不到（`ArchiveCommentReader` 的 `switch` 对 `SevenZip` 走 `_ => null`）。

### 1.2 期望与验收标准（issue 原文）

- 打开 RAR SFX 并选中任意文件后，仍可通过明确入口看到注释。
- 7z SFX 能看到配置 / 注释文本。
- 无注释的压缩包**不显示空入口**。
- 不影响现有 ZIP 注释编辑功能。

---

## 二、已确认的产品定义（2026-12-22 / 2026-12-23 用户拍板）

| 项 | 定义 |
|---|---|
| 入口位置 | 左侧目录树 `FolderTreeItems[0]`（根节点上方，与根节点平级） |
| 视觉样式 | `IconChat` 图标 + **默认文本色**（不改 `ArchiveContentView.axaml` 模板，不给 Core `FolderNode` 加画刷属性）+ `Name = T("Tree_ArchiveCommentNode")`（「注释」）；无「只读」小标、无子节点 |
| 存在条件 | `HasArchiveComment` 为 true 才存在于 `FolderTreeItems`；无注释 / 关包 / ZIP 注释清空 → 移除 |
| 预览模式 | `_isViewingArchiveComment` 显式状态：只有它在 true 时预览区才展示注释；`UpdatePreviewForFolder` **不再**按 `CurrentFolder` 自动显示注释 |
| 首屏行为 | 打开有注释的包，流程末尾显式调 `ShowArchiveCommentInPreview()` 展示一次注释并选中注释节点（高亮与预览一致） |
| 离开注释视图 | ① 点根节点/任意目录/面包屑/前进后退 → 清 `_isViewingArchiveComment`，按普通目录规则刷新预览（无选中条目则 `Preview.Clear()`）；② 点选文件列表条目（`OnSelectedEntryChanged` 非 null）→ 清 `_isViewingArchiveComment`，若树当前停在 `CommentFolderNode` 则把 `SelectedFolder` 同步回 `FindNode(FolderTreeRoot, CurrentFolder)`（`CurrentFolder` 变化导致的 `OnSelectedFolderChanged` 因 `_isViewingArchiveComment` 已为 false 走普通 `NavigateToFolder`，此时 `CurrentFolder == node.FullPath` 命中原早退、无副作用） |
| 标题与命名 | 目录树节点文字恒为「注释」；预览标题：内嵌格式 `SfxProbe.TryGetPayloadFormat` 为 `SevenZip` 且文本来自覆盖层配置（或 7z SFX 读到的配置文本）→ `T("Preview_SfxConfigTitle")`（「SFX 配置」），否则 `T("Preview_ArchiveCommentTitle")`（「归档注释」）；`_archiveCommentTitle` 在打开包与 EditComment 保存时统一刷新，**所有**显示路径（首屏 + 点注释节点）都传它 |
| 编辑入口 | 仅 ZIP 走 `EditComment`（不变）；RAR / SFX 注释与配置只读 |
| 与 #90 边界 | #90 是条目级注释列；本计划是包级归档注释 / SFX 配置 |

---

## 三、现状关键落点（已在 `beta` `4254dcca` 复核）

- `ArchiveCommentReader.cs`：`ReadComment(string archivePath, ArchiveFormat format, string? password = null)` 内部先经 `SfxProbe.TryGetPayloadFormat` 修正格式，`Zip` → `ZipCommentHelper.ReadComment`、`Rar` → 7z `ArchiveProperties` 的 `Comment`，其余返回 null。
- `SfxProbe.cs`：私有 `TryGetImageEnd(ReadOnlySpan<byte> header, long fileLength, out long imageEnd)`（`:256`）返回覆盖层起点；`HeaderWindowBytes = 16KB`、`TailWindowBytes = 8KB`、`ForwardScanBytes = 1MB`、`ScanChunkBytes = 64KB`。
- `MainWindowViewModel.cs`：
  - `OnSelectedEntryChanged`（`:1518`）：非 null 调 `ShowPreviewAsync(value)`，null 调 `Preview.Clear()`。
  - `OnSelectedFolderChanged`（`:1546`）：非 null 调 `NavigateToFolder(value)`。
  - `OnFolderTreeRootChanged`（`:1557`）：`FolderTreeItems.Clear()` 后 `Add(value)`（唯一集合挂点）。
  - `OnCultureChanged`（`:1513`）：现仅调 `UpdateLocalizedStrings()`（`FolderNode.Name` 无通知，换语言须用新实例替换 `FolderTreeItems` 中的节点）。
  - 打开包赋值 `_archiveComment`（`:1813`），随后 `FolderTreeRoot = ...`（`:1824`）→ `FolderTreeRoot.IsExpanded = true` → `SelectedFolder = FolderTreeRoot`（`:1826`）。
  - `ClearArchiveInternal`（`:1914`）在开头/末尾清状态（`:1939` `_archiveComment = null`），打开新包开头会调它。
  - `EditComment`（`:2249`）保存后更新 `_archiveComment`（`:2282`），现调用 `UpdatePreviewForFolder()`。
- `MainWindowViewModel.Navigation.cs`：
  - `NavigateAndPushHistory(string path)`（`:34`）：`if (CurrentFolder == path) return;` 早退后压 `_backStack`、设 `CurrentFolder`、`PopulateEntries()`、`UpdatePreviewForFolder()`、同步 `SelectedFolder`。
  - `NavigateToFolder(FolderNode node)`（`:54`）：`if (CurrentFolder == node.FullPath) return;` 早退。
  - `UpdatePreviewForFolder()`（`:77`）：原逻辑为「`CurrentFolder` 空 + 有注释 → 显示注释；否则 `SelectedEntry == null` → `Preview.Clear()`」——**根目录自动显示注释分支在本计划中移除**。
  - `NavigateToFolderPath(string path)`（`:95`）与 `GoBack` / `GoForward`（`:404/:431`）：直接改 `CurrentFolder` + `PopulateEntries()`，且 `GoBack`/`GoForward` 未调 `UpdatePreviewForFolder`（若 `SelectedFolder` 与旧值相同不触发 `OnSelectedFolderChanged`，预览可能残留注释 → 统一在 `PopulateEntries` 后补调 `UpdatePreviewForFolder()` 或经 `NavigateToFolder` 刷新出口收敛）。
- `PreviewViewModel.ShowArchiveComment(string comment, string archiveName)`（`PreviewViewModel.cs:1148`）：内部 `Clear()` → 设字体字号 → `TextContent` / `PreviewType.Text` / `IsPreviewVisible` / `IsToolbarVisible` / `PreviewHeaderText = T("Preview_ArchiveCommentTitle")`（将加可选参数 `string? title = null`，传 null 走默认标题）。注意 MainWindowViewModel 侧显示注释时还需把宿主面板可见性 `IsPreviewVisible`（`MainWindowViewModel.cs:919`）置 true。

---

## 四、方案要点

### 4.1 `CommentFolderNode` 与集合维护（纯 UI）

- 新建 `src/MantisZip.UI.Avalonia/Models/CommentFolderNode.cs`：`sealed class CommentFolderNode : FolderNode`，`public const string SentinelFullPath = "\0comment";`，构造设 `Name = displayName; FullPath = SentinelFullPath;`，`public override string? IconKey => "IconChat";`。
- `MainWindowViewModel` 增加：
  - `public bool HasArchiveComment => !string.IsNullOrWhiteSpace(_archiveComment);`
  - `private bool _isViewingArchiveComment;`（主状态）
  - `private string? _archiveCommentTitle;`
  - `private bool _suppressFolderSync;`（同步目录树高亮时防止重入导航）
  - `RefreshCommentTreeNode()`：按 `HasArchiveComment` 决定 `FolderTreeItems` 里是否保留 `CommentFolderNode`（存在则更新文案 / 需要换语言时直接新建实例替换，不存在则插入到 index 0）；若注释已被清空且 `_isViewingArchiveComment` 为 true，退出注释模式并 `UpdatePreviewForFolder()`。
  - `RefreshArchiveCommentTitle()`：依据注释文本来源（`ArchiveCommentReader` 返回的 `isSfxConfig`）设 `_archiveCommentTitle = T("Preview_SfxConfigTitle")` 或 `T("Preview_ArchiveCommentTitle")`；`EditComment` 后恒为「归档注释」。
- `OnFolderTreeRootChanged`：`FolderTreeItems.Clear()` → 若 `value != null` 先 `RefreshCommentTreeNode` 逻辑插入注释节点 → `FolderTreeItems.Add(value)`。
- `ShowArchiveCommentInPreview()`：
  ```csharp
  if (string.IsNullOrEmpty(_archiveComment)) return;
  _isViewingArchiveComment = true;
  IsPreviewVisible = true; // 宿主面板可见
  Preview.ShowArchiveComment(_archiveComment, Path.GetFileName(CurrentArchivePath ?? string.Empty), _archiveCommentTitle);
  ```
- `OnSelectedFolderChanged(FolderNode? value)`：
  - `_suppressFolderSync` 为 true 时直接 return；
  - `value is CommentFolderNode` → `ShowArchiveCommentInPreview(); return;`（不改 `CurrentFolder`、不压 `_backStack`、不动 `SelectedEntry`）；
  - 其余非 null → `_isViewingArchiveComment = false; NavigateToFolder(value);`。
- `OnSelectedEntryChanged(ArchiveItemModel? value)`：当 `value != null` 时先 `_isViewingArchiveComment = false;`，再调用 `SyncFolderSelectionToCurrentFolder()`（若 `SelectedFolder` 是 `CommentFolderNode` 或不在当前 `CurrentFolder` 上且非程序同步，则 `_suppressFolderSync = true; SelectedFolder = FindNode(FolderTreeRoot, CurrentFolder ?? "") ?? FolderTreeRoot; _suppressFolderSync = false;` —— **只在 `SelectedFolder is CommentFolderNode` 时强制回落**，普通点目录时保持目录树现有联动不被打断），随后照原逻辑 `ShowPreviewAsync` / `Preview.Clear()`。
  - 关键：把高亮从注释节点移走后，用户下一次点击「注释」节点必定触发 `SelectedItem` 变更，根治「点注释 → 点文件 → 再点注释没反应」。

### 4.2 目录导航退出注释（`Navigation.cs`）

- `UpdatePreviewForFolder()` 改为纯粹的目录预览规则：若 `_isViewingArchiveComment` 仍为 true 不主动清（防御），调用方在离开注释视图时负责先置 false；内部规则简化为：`if (SelectedEntry == null) Preview.Clear();`（不再含「根目录有注释自动弹注释」分支）。
- `NavigateToFolder(FolderNode node)`：在 `CurrentFolder == node.FullPath` 早退**之前**处理退出注释视图——若 `_isViewingArchiveComment` 为 true，先 `_isViewingArchiveComment = false; UpdatePreviewForFolder();`；再走原早退判断与导航。
- `NavigateAndPushHistory(string path)` / `NavigateToFolderPath(string path)`：同样在任何早退前清 `_isViewingArchiveComment = false;` 并在导航完成或早退分支调 `UpdatePreviewForFolder()`，确保「GoRoot（回到根目录）」与面包屑点击在目标就是当前根目录时也能退出注释预览。
- `GoBack` / `GoForward`：开头置 `_isViewingArchiveComment = false;`，`PopulateEntries()` 后补调 `UpdatePreviewForFolder()`，保证前进后退退出注释且无预览残留。
- 打开包流程（`LoadArchiveAsync` 中 `FolderTreeRoot` 构建与 `SelectedFolder = FolderTreeRoot` 之后）：先 `_archiveCommentTitle` 刷新 + `RefreshCommentTreeNode()`，若 `HasArchiveComment` 则 `ShowArchiveCommentInPreview()` 并把 `SelectedFolder` 设为注释节点（经 `_suppressFolderSync` 或直接赋值——直接赋值会进 `OnSelectedFolderChanged` 的 `CommentFolderNode` 分支重复调一次 `ShowArchiveCommentInPreview`，幂等无害；更干净的做法是直接设 `SelectedFolder = commentNode`，让 `OnSelectedFolderChanged` 统一触发 `ShowArchiveCommentInPreview()`，无需重复写状态）。

### 4.3 7z SFX 配置段（Core）

1. `SfxProbe` 新增：
   ```csharp
   public static bool TryGetOverlayStart(string filePath, out long overlayStart)
   ```
   读头 `HeaderWindowBytes`（16KB），复用私有 `TryGetImageEnd`；非 MZ / 解析失败返回 false 且 `overlayStart = 0`。
2. 新建 `src/MantisZip.Core/Utils/SfxConfigReader.cs`：
   - 定界串 `";!@Install@!UTF-8!"` 与 `"!@InstallEnd@!"`（ASCII 字节匹配，分块 64KB + 定界串长度-1 字节重叠，避免跨块切断漏检）。
   - 先扫覆盖层窗口 `[overlayStart, min(length, overlayStart + ForwardScanBytes))`；找不到起点再扫尾窗 `[max(overlayStart, length - TailWindowBytes), length)`。
   - 找到起点后在剩余允许范围内找 `ConfigEnd`（结束定界串也设上限，例如再向后最多扫 `ForwardScanBytes`，防呆截断文件无限读）；提取区间字节 `Encoding.UTF8.GetString`，去掉首尾 `\uFEFF` BOM 与空白，`string.IsNullOrWhiteSpace` 则返回 null；有起无止返回 null。
   - 全程 `try/catch` + `CoreLog.Trace`，不抛给调用方。
3. `ArchiveCommentReader` 增加重载/扩展：
   - 保留 `ReadComment(string archivePath, ArchiveFormat format, string? password = null)`（内部转调新重载并丢弃 `isSfxConfig`，兼容既有调用方）。
   - 新增 `public static string? ReadComment(string archivePath, ArchiveFormat format, string? password, out bool isSfxConfig)`：先读内嵌 ZIP/RAR 注释，非空则 `isSfxConfig = false` 直接返回；否则若 `SfxProbe.TryGetOverlayStart(archivePath, out _)` 为 true，调 `SfxConfigReader.TryReadConfig(archivePath)`，非空则 `isSfxConfig = true` 返回，否则返回 null。
   - 注意：`isSfxConfig` 判定只看「文本是否实际来自覆盖层配置」，比计划初稿「只看 `TryGetPayloadFormat` 是不是 SevenZip」更准确——RAR/ZIP SFX 若无内嵌注释而覆盖层有文本也如实标记，内嵌注释存在时绝不误标。

### 4.4 i18n（规则 13）

三份 `strings.*.json`（保持 UTF-8 BOM + CRLF，插在 `{` 后）成对新增：

| Key | zh-CN | en | zh-TW |
|---|---|---|---|
| `Tree_ArchiveCommentNode` | 注释 | Comment | 註解 |
| `Preview_SfxConfigTitle` | SFX 配置 | SFX Configuration | SFX 設定 |

两个 key 均在 C# 侧 `LocalizationManager.T()` 读取，不进 XAML `keys` 数组。

---

## 五、实现清单

1. Core：`SfxProbe.TryGetOverlayStart` + `SfxConfigReader.cs` + `ArchiveCommentReader` 的 `out bool isSfxConfig` 重载与覆盖层兜底。
2. UI：新建 `Models/CommentFolderNode.cs`；`PreviewViewModel.ShowArchiveComment` 加 `string? title = null`。
3. UI：`MainWindowViewModel`（`HasArchiveComment` / `_isViewingArchiveComment` / `_archiveCommentTitle` / `RefreshCommentTreeNode` / `ShowArchiveCommentInPreview` / 打开包首屏与读注释 / `ClearArchiveInternal` / `OnSelectedFolderChanged` / `OnSelectedEntryChanged` / `OnCultureChanged` / `OnFolderTreeRootChanged` / `EditComment`）。
4. UI：`MainWindowViewModel.Navigation.cs`（`UpdatePreviewForFolder` 去根目录自动注释 + 各导航入口退出注释视图无残留）。
5. i18n 三语 2 个 key。
6. 测试（**全部放 UI 测试项目 `tests/MantisZip.UI.Avalonia.Tests/`**，原因见 `FormatDetectionContainerTests.cs:16-18`：Core 测试项目是 xUnit v2 本机 VSTest 起不来 KI-002，UI 测试项目引用 Core 且能本地跑）：
   - `SfxConfigReaderTests.cs`：合成 PE 桩 + 覆盖层配置段 + 7z 载荷（含配置跨 64KB 块边界、有起无止、非 PE、尾窗兜底、BOM 剥离、`ArchiveCommentReader` 优先级与 `isSfxConfig` 输出）。
   - `ArchiveCommentTreeNodeTests.cs`：真实 VM（带 `AppSettingsTestSandbox`）断言有/无注释节点增删、首屏自动进注释态、点文件后高亮回落与再次点注释必显、注释 → 根节点 / GoRoot / 面包屑 / 前进后退无残留、`CurrentFolder` 与返回栈在点注释时不变、ZIP 编辑保存与清空节点同步、切语言节点文字刷新、SFX 配置标题为「SFX 配置」且与首屏一致。
7. 文档：`PROGRESS.md` / `progress-avalonia-detail.md` / `KNOWN_ISSUES.md`（KI-029 / KI-030 / KI-031 三项留白），向用户确认 `RELEASE_NOTES.md` 后按需更新。

---

## 六、范围外（实施时按规则 21 登记 KNOWN_ISSUES）

- **KI-029**：RAR4 归档注释不支持（7z.dll 不解析 CMT 块）。复评条件：换用能解析 CMT 块的 RAR 解析库或上游 7-Zip 支持 RAR4 注释属性时。
- **KI-030**：旧式 `runSFXWizard` / `7zS.sfx` 自解压安装包的配置在归档内 `setup config` 流而非覆盖层（且 7zS 配置段可能在 SFX 模块资源段而非 PE 覆盖层），本计划只覆盖覆盖层配置。复评条件：收到用户报告「某 7z 安装包型 SFX 仍读不到配置文本」并提供样本时。
- **KI-031**：加密 RAR5 在打开时未输密码导致 `_archiveComment` 为 null、事后补输密码进入时不重读注释。复评条件：出现「加密 RAR5 输对密码后注释入口仍不出现」用户反馈，或将密码重试接进注释重读时。

---

## 七、验收口径

1. `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia` 退出码 0；`-Task test -Target ui-tests` 退出码 0（含新增 `SfxConfigReaderTests`、`ArchiveCommentTreeNodeTests` 及既有 `MainWindowViewModelCommentTests` 不破）。
2. `pwsh -File scripts\verify-repo.ps1 -Task check` 退出码 0（版本号 0.5.10 不变、三语一致、14 项守卫全过）。
3. 手动验收（真机）：① RAR SFX 选中文件后点「注释」显示全文，列表不变，再点根节点退出注释；② 点「注释」→ 点文件 → 再点「注释」三次必显；③ 7z SFX 首屏与点注释标题都是「SFX 配置」且正文含 `RunProgram`；④ 无注释 zip 无注释节点；⑤ ZIP 写注释节点出现、清空消失；⑥ 切语言节点文字变化。

---

## 十、决策记录

| 日期 | 议题 | 决定 |
|---|---|---|
| 2026-12-21 | 展示载体 | 选 B：复用预览面板 `ShowArchiveComment` |
| 2026-12-22 | 入口改为目录树并列节点 | 根节点上方并列（方案 1），无「只读」小标，原型确认 |
| 2026-12-23 | 「注释 → 点根节点」残留与交互模型 | 采用 `_isViewingArchiveComment` 显式状态机 + 树高亮随预览同步；根目录不再自动弹注释（仅打开包时显式展示一次）；点文件时树高亮从注释节点回落到当前目录，根治「再点注释不触发」 |
| 2026-12-23 | 立即实施、分支与版本 | 留在 `beta` 分支直接改产品代码（规则 19 记录）；保持版本号 `0.5.10` 提前插队，撤下 PLAN.md 的 v0.5.17 排期节；节点用 `IconChat` + 默认文本色、文字恒为「注释」，预览标题区分「归档注释 / SFX 配置」 |

---

## 十一、实施记录

**完成日期**：2026-12-23（分支 `beta`，版本号保持 `0.5.10` 未变；按计划约定代码改动在 `beta` 分支直接落地，原因：计划与原型已在 `4254dcca` 提交于 `beta`，用户选择文档与代码同分支一次交付）。

### 实际落地与计划的偏差

1. **点「再次点击同一已选中文件」不触发 `SelectedEntry` 变化的兜底（新增 View 侧入口）**：计划原写只挂 `OnSelectedEntryChanged(value != null)`，实测当用户从「注释」视图去点文件列表里**当前已选中**的那一行（或缩略图模式下的同一张卡）时，`SelectedEntry` 值不变、`OnSelectedEntryChanged` 不触发，注释会残留在预览区且高亮已跳走。补上两处调用 `LeaveArchiveCommentViewForFileSelection()`：`Views/MainWindow.axaml.cs` 文件列表 Tunnel `PointerPressed`（命中 `pressedItem != null` 后）与 `Views/MainWindow.Thumbnails.cs` 的 `ApplyThumbnailSelection`（`pressedItem != null`）。方法本身只在 `_isViewingArchiveComment || SelectedFolder is CommentFolderNode` 时才动作，普通点选零开销。
2. **退出注释并作废在途预览的版本号守卫**：`LeaveCommentViewIfNeeded()`（`MainWindowViewModel.Navigation.cs`）与 `LeaveArchiveCommentViewForFileSelection()` 除清 `_isViewingArchiveComment = false` 外，还执行 `Interlocked.Increment(ref _previewLoadVersion)`（前者另调 `Preview.Clear()`，后者若 `SelectedFolder` 仍在 `CommentFolderNode` 则回落到 `FindNode(FolderTreeRoot, CurrentFolder)` 并保持选中条目）；`MainWindowViewModel.Preview.cs` 的 `ShowPreviewAsync` 定义 `IsStale() => version != _previewLoadVersion || _isViewingArchiveComment`，所有早退分支、内容返回（含临时文件清理）与 `catch` 均先判 `IsStale()`，防止慢条目后台提取完成后把注释预览盖掉。
3. **`OnCultureChanged` 刷新节点文字**：`FolderNode.Name` 无变更通知，采用新 `CommentFolderNode` 实例替换 `FolderTreeItems[idx]`；若旧节点正被选中，先经 `SetSelectedFolderSilently`（`_suppressFolderSync` 包住 `SelectedFolder = newNode`）转移选中引用再替换集合项，避免替换瞬间触发 `SelectedFolder = null` 或重入 `OnSelectedFolderChanged`；同时 `RefreshArchiveCommentTitleIfViewing()` 重算 `_archiveCommentTitle` 并就地更新 `Preview.PreviewHeaderText`。
4. **顺带修复 ZIP 注释写入偶发共享冲突**：测试与手工连测中发现刚打开包后立即保存注释偶发 `IOException`（后台句柄/外部读句柄共享模式为 `FileShare.Read`、瞬时未释放）。`ZipCommentHelper` 写文件改为 `OpenForWriteWithRetry`（`FileShare.Read` + 捕获 `IOException` 中 Win32 错误码 `0x20` / `0x21` 重试，初始 sleep 20ms 逐步加至 50ms 封顶，累计超 2000ms 放弃），落流拆为 `WriteCommentToStream(FileStream, byte[])`。
5. **代码位置与清单对应**：
   - Core：`SfxProbe.TryGetOverlayStart`（`src/MantisZip.Core/Utils/SfxProbe.cs`）、`SfxConfigReader`（`src/MantisZip.Core/Utils/SfxConfigReader.cs` 新增）、`ArchiveCommentReader` 新增 `out bool isSfxConfig` 重载并原签名转调（`src/MantisZip.Core/Utils/ArchiveCommentReader.cs`）。
   - UI：`Models/CommentFolderNode.cs`（`SentinelFullPath = "\0comment"`，`IconKey => "IconChat"`）、`PreviewViewModel.ShowArchiveComment(..., string? title = null)`、`MainWindowViewModel` / `.Navigation` / `.Preview`、`Views/MainWindow.axaml.cs`、`Views/MainWindow.Thumbnails.cs`。
   - i18n：`Tree_ArchiveCommentNode`、`Preview_SfxConfigTitle` 三语成对加入 `{` 后，保留 UTF-8 BOM。
   - 测试（按清单全部放 UI 测试项目）：`tests/MantisZip.UI.Avalonia.Tests/SfxConfigReaderTests.cs`（8 例 `[Fact]`）与 `ArchiveCommentTreeNodeTests.cs`（7 例 `[Fact]`，覆盖首屏显示与并列位置、无注释不出现、反复「注释→点文件→注释」、根目录/GoRoot/面包屑退出无残留、ZIP 编辑增改清空即时同步、切语言刷新名称与标题、7z SFX 首屏与点节点标题一致）。临时调试探针文件已删除。

### 验证结果

- `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'`：✅ 0 警告通过。（说明：默认 Debug 下 `MantisZip.ShellExt.dll` / `.comhost.dll` 被运行中的 Explorer 与 PecoFence 加载锁住，报 MSB3027/MSB3021，与 AGENTS.md 记录的 COM 锁文件一致，故用 Release 验证。）
- `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests -ExtraArgsJson '["-c","Release","--no-restore"]'`：✅ 通过（1246 通过 / 0 失败 / 3 跳过）。
- `pwsh -File scripts\verify-repo.ps1 -Task test -Target tests -ExtraArgsJson '["-c","Release","--no-restore"]'`：✅ 通过（仅存量 2 条警告）。
- `pwsh -File scripts\verify-repo.ps1 -Task check`：✅ 版本号 0.5.10 六处一致、三语 1591 key 同步、14 项守卫全过。
- 文档同步：`docs/PLAN.md` 移除「⚡ 插队进行中」整节（排期注记第 5 条标为已完成）；本计划移入 `.omo/plans/已完成/`；`docs/PROGRESS.md` 里程碑 12-23 与历史设计方案索引已更新；`docs/progress-avalonia-detail.md` 已加详情；`docs/ARCHITECTURE.md` 预览子系统补「包级注释 / SFX 配置」契约条；`docs/KNOWN_ISSUES.md` 已登记 KI-029 / KI-030 / KI-031。
- **RELEASE_NOTES**：2026-12-23 用户确认在 v0.5.10「新增 / Features」写 1 条合并项（已写入中英镜像两条）。
- **未完成项**：计划 §七 第 3 条的真机手动验收 ①~⑥（含截图）尚未在 Windows 桌面执行，留待用户验收。
