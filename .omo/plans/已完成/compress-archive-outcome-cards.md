# 压缩端统计卡：从「条目级」改为「包级」产物去向

> **状态**: ✅ 已完成（2026-12-04 实施并提交） | **创建日期**: 2026-12-04 | **最近修正**: 2026-12-04（实施完成，回填 §九 实施记录）
> **关联计划**: `progress-stats-card-fill.md`（✅ 已完成，本计划修它的遗留口径问题）、issue #81
> **前置**: 无（Core 记账 + Avalonia UI，规则 11）
> **决策来源**: 2026-12-04 与用户讨论逐条拍板（见 §八）

## TL;DR

进度窗在**压缩流程**下把「跳过 / 出错 / 已覆盖」当**条目**数——这是错的：压缩端的产物是**压缩包**，用户关心的是「这次 6 个包，几个成功、几个被跳过、几个覆盖了旧包」。当前实际表现（真机取证）：

- 压缩批处理最坏情况下完整档只有 3 张卡（📦压缩包 / ✅已处理 / ⏭跳过），列表档却有 5 张 —— **「完整」比「列表」信息还少**
- 「已覆盖」在压缩流程下**整卡被隐藏**（`ShowOverwrittenConflictCard => !IsCompressFlow`），因为压缩端的覆盖计数从未被记账（同名条目只删不加计数，见 §1.2）
- 「出错」同样被隐藏，且压缩端确实**没有逐条目 Failed 上报**（失败是整包级异常）⇒ 隐藏是对的，但应当显示**包级**失败数

**修法**：Core 新增**包级**产物去向计数器（六个互斥去向），`CompressService` 在决策点记账，`ArchiveProgress` 加 5 个新字段；UI 在完整档把卡片分成**包级（左）/ 条目级（右）**两组，中间 1px 分隔符，两组各自按条件显隐。

## 一、背景

### 1.1 压缩端与解压端的单位本来就不同

| | 解压 | 压缩 |
|---|---|---|
| 输入 | 1 个压缩包 | N 个源文件/目录 |
| 产物 | N 个文件（条目） | N 个压缩包 |
| 「跳过」含义 | 这个**条目**没解出来 | 这个**源**没压成包 |
| 「出错」含义 | 这个**条目**失败 | 这个**包**失败 |

进度窗在 `bcb9a841` 之后给压缩端接了 `ConflictStatsCounter`（条目级的 `ConflictStatsCounter`），方向是「让压缩端也有跳过数」——但接错了口径：压缩端上报的 `SkippedFiles` 数的是**读不出来的源文件**，而用户在批处理里看的是**包**。

### 1.2 「已覆盖」在压缩端从未记账（真实断链）

```csharp
// src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs:135-136
if (existingNames.Contains(normalized) && finalName == normalized)
    overwrittenNames.Add(normalized);   // ← 只给 copy-mode 的 keepEntryNames 用

// src/MantisZip.Core/Engines/SevenZipEngine.cs:2639-2640
if (existingNames.Contains(normalized) && finalName == normalized)
    deleteIndexes[existing.Index] = null;   // ← 只删旧条目
```

两条路都识别出了「同名条目被替换」，但**都没有调用 `RecordOverwritten()`**。全仓 44 处 `RecordOverwritten` / `RecordFailed` 调用**全部落在解压路径**（`TarGzEngine` 解压段、`ZipEngine.Extract.cs`、`SevenZipEngine` 的 `:695/716/1072/1872/1882/2250`）。

压缩侧只有 3 处 `RecordSkipped()`：
- `src/MantisZip.Core/Engines/ZipEngine.Compress.cs:676`（`ReadFileWithRetry` 返回 false）
- `src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs:126`（`AddConflictHelper.ResolveEntryNameAsync` 返回 null）
- `src/MantisZip.Core/Engines/SevenZipEngine.cs:2630`（同上）

### 1.3 压缩端产物有六种互斥去向

`src/MantisZip.Core/Services/CompressService.cs` 里 `CompressSeparateAsync`（`:253`）逐项循环，每个源必然落进且只落进一个格子：

| 去向 | 判定点 | 现状 |
|---|---|---|
| 生成新包 | 输出不存在 ⇒ 直接压 | ✅ 成功（`succeeded++` `:345`） |
| **已覆盖旧包** | 输出已存在 + 选覆盖 | ❌ **无计数** |
| **追加进旧包** | 输出已存在 + 选加进包 | ❌ **无计数** |
| **重命名后新建** | 输出已存在 + 选重命名 | ❌ **无计数** |
| **跳过** | 源丢失（`:278`）/ 冲突选取消（`:304`） | ⚠️ `skipped++` `:261` 但**从不进进度窗** |
| **出错** | 该包压缩抛异常（`:353`） | ⚠️ `failed++` 但**从不进进度窗** |

`CompressResult`（`:157` 附近）带 `Succeeded/Failed/Skipped` —— 三个计数只在**结束时**返回给调用方，进度窗**看不到**。

### 1.4 追加文件路径的流程标记缺失

`src\MantisZip.UI.Avalonia\ViewModels\MainWindowViewModel.Compress.cs:99` 的 `AddToArchiveAsync` 走 `RunWithProgress`，**从未设置 `IsCompressFlow = true`**（全仓只有 `Services/CompressSession.cs:171` 与 `App.CliCompress.cs:378` 设过）⇒ 追加文件时进度窗按**解压**口径渲染（压缩率三张卡不显示，而「已覆盖」卡反而显示且恒 0）。

## 二、方案

### 2.1 Core：包级记账

**新建 `src/MantisZip.Core/Utils/ArchiveOutcomeCounter.cs`**（照 `ConflictStatsCounter` 骨架，五个计数）：

```csharp
public sealed class ArchiveOutcomeCounter
{
    private int _skipped, _failed, _overwritten, _added, _renamed;
    public void RecordSkipped();      // 源丢失 / 冲突选取消
    public void RecordFailed();       // 该包抛异常
    public void RecordOverwritten();  // 输出已存在 + 覆盖
    public void RecordAdded();        // 输出已存在 + 追加
    public void RecordRenamed();      // 输出已存在 + 重命名
    public ArchiveProgress ApplyTo(ArchiveProgress p);   // 五个字段一次性写全
}
```

**`src/MantisZip.Core/Abstractions/ArchiveEngine.cs`（`:453-456` 冲突统计三字段之后）新增 5 个 nullable**：

```csharp
/// <summary>包级产物去向计数（null = 本报告未携带）。与条目级 SkippedFiles/FailedFiles/
/// OverwrittenFiles 互不覆盖：压缩流程走这一组，解压流程走那一组。</summary>
public long? SkippedArchives { get; set; }
public long? FailedArchives { get; set; }
public long? OverwrittenArchives { get; set; }
public long? AddedArchives { get; set; }
public long? RenamedArchives { get; set; }
```

同时改掉 `:453` 那行已过期的注释（「压缩路径恒为 null」在 `bcb9a841` 之后已不成立）。

**`src/MantisZip.Core/Services/CompressService.cs`**：`ReportOverallProgress`（`:570`）加可选形参 `ArchiveOutcomeCounter? outcomes = null`，函数体内 `outcomes?.ApplyTo(p)` 后再 `progress.Report(p)`；`CompressSeparateAsync` 在 `:261` 建计数器，六个决策点记账：

| 行 | 决策 | 记账 |
|---|---|---|
| `:278` | 源不存在 | `RecordSkipped()` |
| `:304` | 冲突选 Cancel | `RecordSkipped()` |
| `:310-315` | Rename 分支 | `RecordRenamed()` |
| `:345` | `isAdd == true` 成功 | `RecordAdded()` |
| `:345` | `isAdd == false` 且**决策前** `File.Exists` 为真 | `RecordOverwritten()` |
| `:353` | catch | `RecordFailed()` |

⚠️ **最容易写错的一处**：`ResolveConflictAsync`（`:479`）在无冲突时也返回 `Overwrite`（`:484-485` `if (!File.Exists(outputPath)) return new CompressConflictResolution(CompressConflictAction.Overwrite, null);`）⇒ 必须在调用前先存 `bool outputExisted = File.Exists(outputPath)`，否则每个新包都会被算成「已覆盖」。此条必须有专门单测钉住。

`CompressSingleAsync`（`:366`）同样记账（保持两条路径对称，UI 侧按批处理隐藏）。

### 2.2 UI：VM 属性组

`src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs`：

- 5 个 `long _statsSkippedArchives` 等字段
- 每个去向三条属性：`StatsXxxArchivesValue`（数值文案）/ `StatsXxxArchivesLabel`（标题）/ `ShowXxxArchivesCard`
- 显隐判定：

| 卡 | 条件 |
|---|---|
| ⏭ 跳过 N 包 / ❌ 出错 N 包 | `IsPackageCardsVisible`（常驻，「这次没有失败」是有效信息） |
| 🔄 已覆盖 / ➕ 追加 / ✏ 重命名 | `IsPackageCardsVisible && 值 > 0`（事件型，0 时只是噪声） |
| 包级 / 条目级之间的分隔符 | `IsPackageCardsVisible` |

- `IsPackageCardsVisible => IsCompressFlow && IsBatchFlow`
- 新属性 `IsBatchFlow => _isBatchMode && _batchItems is { Count: > 1 }`；`InitBatchMode`（`:2665` 附近置 `_isBatchMode = true`）后补一次通知
- 消费处（`:1979` 现有条目级三字段旁边）加 5 个 `if (p.XxxArchives.HasValue)` 分支；**不动**现有条目级逻辑
- 条目级三卡判定保持原样：`ShowSkippedConflictCard`（恒 true）、`ShowFailedConflictCard` / `ShowOverwrittenConflictCard`（`!IsCompressFlow`）

### 2.3 UI：轻量详细档不动

压缩流程下详细档没有包级卡 ⇒ 条目级「出错」仍无数据，`ShowLiteFailedCard` 与 `LiteColumns`（`Detailed => IsCompressFlow ? 8 : 9`）保持现状。恢复的「出错」是**完整档的包级 ❌出错**。

### 2.4 UI：XAML 重排

`src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml`（`:958-1121` 的 `WrapPanel`）内顺序改为：

```
[包级] 📦压缩包 · ⏭跳过N包 · ❌出错N包 · 🔄已覆盖N包 · ➕追加N包 · ✏重命名N包
[分隔] Rectangle Width=1
[条目] 🔍扫描 · ✅已处理 · 📥暂存 · 🗜已压缩 · 📄仅存储 · ⏭跳过N文件 · 📏总大小 · 📥压缩前 · 📤压缩后 · 🗜压缩率
```

- 📦压缩包从第 2 位搬到最左（它本就按包计数）
- 分隔符写法同列表档 `:1197-1201` 先例：

```xml
<Rectangle Width="1"
           Height="{DynamicResource ControlHeightXl}"
           Fill="{DynamicResource ThemeBorderBrush}"
           IsVisible="{Binding ShowSeparatorBeforeEntryCards}" />
```

- `StatCard` 的 `ValueBrushKey` / `IconBrushKey` 是 `StyledProperty<string?>`（`Controls/StatCard.cs:91-105`），收**裸资源键字符串**，不能写 `{DynamicResource ...}`

**折行风险**：压缩批处理最坏 16 张卡，800 宽下可能折三行，分隔符可能孤零零落在行首。先按上面写法做，真机三宽（800 / 860 / 1000）截图确认；若孤立则改用「第一张条目级卡的 `BorderThickness="1,0,0,0"`」让线随卡片走。

### 2.5 文案（三语，BOM + CRLF + 2 空格）

| key | zh-CN | en | zh-TW |
|---|---|---|---|
| `Progress_Stats_SkippedArchives` | 跳过 {0} 个包 | {0} skipped | 略過 {0} 個包 |
| `Progress_Stats_FailedArchives` | 出错 {0} 个包 | {0} failed | 出錯 {0} 個包 |
| `Progress_Stats_OverwrittenArchives` | 已覆盖 {0} 个包 | {0} overwritten | 已覆寫 {0} 個包 |
| `Progress_Stats_AddedArchives` | 追加 {0} 个包 | {0} appended | 追加 {0} 個包 |
| `Progress_Stats_RenamedArchives` | 重命名 {0} 个包 | {0} renamed | 重新命名 {0} 個包 |

### 2.6 接线修正

`src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Compress.cs:99`：追加文件路径补设流程标记。照 `ViewModels/MainWindowViewModel.cs:180` 的 `PendingConflictPolicyFlow` 通道写法，在 `RunWithProgress` 的 `ConfigureWindow` 里置 `window.ViewModel.IsCompressFlow = true`。

> 副作用：追加路径之后会显示压缩率 / 压缩前 / 压缩后三张卡（由 `IsCompressFlow` 决定）。追加的实际语义就是压缩，显示合理。

## 三、交付批次

| 批 | 内容 | 验证 |
|---|---|---|
| **批 1** | Core：`ArchiveOutcomeCounter` + `ArchiveProgress` 5 字段 + `CompressService` 六决策点 + Core 单测 | `-Task build -Target core` + `-Task test -Target tests` |
| **批 2** | VM 属性组 + 消费分支 + XAML 重排 + 三语文案 | `-Task build -Target avalonia` + `-Task test -Target ui-tests` + 真机三宽截图 |
| **批 3** | 接线修正 + 规则 3 双档文档 + 全量门禁 | `-Task check` + 全量构建/测试 |

每批独立提交，可独立回退。

## 四、测试

| 层 | 文件 | 覆盖 |
|---|---|---|
| Core | `tests/MantisZip.Tests/Utils/ArchiveOutcomeCounterTests.cs` | 五计数互斥累加、`ApplyTo` 写全五字段、`Reset` |
| Core | `tests/MantisZip.Tests/Services/CompressOutcomeBookingTests.cs` | 六个决策点各一例（源丢失 / 冲突跳过 / 重命名 / 追加 / 覆盖 / 异常），断言最后一次报告字段正确 |
| Core | 同上 | **「新包不该被算成已覆盖」**（`File.Exists` 判定顺序） |
| UI | `tests/MantisZip.UI.Avalonia.Tests/ProgressArchiveCardsTests.cs` | 压缩批处理包级卡可见 / 单包隐藏 / 解压全隐藏 / 0 值三卡隐藏 / 分隔符条件 / `IsBatchFlow` 通知 |
| UI | 现有 `ProgressLiteCardsLayoutTests.cs` | 补一例钉住「详细档压缩仍 8 列」 |

## 五、验证门禁

```powershell
pwsh -File scripts\verify-repo.ps1 -Task build -Target core
pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia -ExtraArgsJson '["-c","Release","--no-incremental"]'
pwsh -File scripts\verify-repo.ps1 -Task test -Target tests
pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests
pwsh -File scripts\verify-repo.ps1 -Task check
```

真机截图：800 / 860 / 1000 三宽（浅色 + 深色），确认分隔符不孤立、包级卡不挤压条目级卡。

## 六、风险

| 风险 | 应对 |
|---|---|
| 无冲突时 `ResolveConflictAsync` 也返回 `Overwrite` ⇒ 新包被误记为「已覆盖」 | 决策前存 `File.Exists`，专测钉住 |
| 16 张卡在 800 宽折三行、分隔符孤悬 | 真机三宽验证；不行改 `BorderThickness` 方案 |
| `IsBatchFlow` 依赖 `_batchItems.Count > 1`，而 `InitBatchMode` 在建窗后才调 | `InitBatchMode` 后补通知；单包路径不受影响 |
| 追加路径补 `IsCompressFlow` 后多出三张压缩率卡 | 已与用户确认接受（追加语义即压缩） |
| TAR/GZ 无追加语义（`TarGzEngine.cs:662` 抛 `NotSupportedException`） | 天然无冲突，包级卡只会显示跳过/出错，不影响 |

## 七、范围外

- 列表档 5 张可点过滤卡仍无 `IsVisible`（压缩流程下「出错」「已覆盖」恒显示 0）—— 用户尚未决定是否统一口径
- 条目级 `ConflictStatsCounter` 在压缩端的去留（当前保留，「跳过 N 文件」在压缩流程下仍有意义）

## 八、决策记录（2026-12-04）

| # | 用户原话 | 结论 |
|---|---|---|
| 1 | 「生成的目标文件是压缩包，那么已跳过和已覆盖就应该是压缩包而非条目计数」 | 压缩端统计卡单位 = 包 |
| 2 | 「我也觉得不算，但是这样是不是要增加一个卡片？」 | 追加不算已覆盖 ⇒ 单列「追加」卡 |
| 3 | 「保留吧」 | 条目级跳过卡保留，与包级同屏共存 |
| 4 | 「不要复用之前的卡片，而是新建压缩包的跳过和已覆盖，用隐藏和显示来切换」 | 新建包级卡，`IsVisible` 互斥切换 |
| 5 | 「恢复吧」 | 完整档恢复「出错」卡（包级口径） |
| 6 | 「重命名是不是也能加上？」 | 新增「重命名」卡 |
| 7 | 「包级卡片和条目卡片应该中间有个分隔符，包级卡片在左面，条目级在右面」 | 分组 + 1px 分隔符 |
| 8 | 「先这样试试，不行再改」 | 分隔符先做 `Rectangle`，孤立再改 `BorderThickness` |
## 九、实施记录（2026-12-04，与计划的偏差）

计划在实施中被真机取证改了两处、被编译期约束改了两处，其余按原样落地。

### 9.1 与计划不一致的地方

| 项 | 计划 | 实际 | 原因 |
|---|---|---|---|
| 包级卡文案 | 5 个 `Progress_Stats_XxxArchives` = 「跳过 {0} 个包」整句式 key | 标题复用条目级短标签（`Progress_Stats_Skipped` 等），数值改为「{0} 个包」（新增 `Progress_Stats_ArchiveCountFmt`）。**删 5 个 key、加 3 个**，三语 1589 → 1587 | 原方案标题由 `T(key, string.Empty).Trim()` 生成，真机渲染成「跳过　个包」（`{0}` 空位留下双空格）。短标签 + 带单位数值既修好又能与条目级卡在三行结构上自然区分 |
| 包级卡第三行 | 未提 | 五张包级卡补 `SubValue="—"` 占位 | 真机截图发现包级卡只有两行、比左右三行卡矮 ⇒ 垂直居中后数值行基线低 8-10px。破折号走 `StatCard.RefreshResolved` 的 `IsDash` 分支自动回落次要色，无需新属性 |
| VM 显隐属性名 | `IsPackageCardsVisible` / `ShowXxxArchivesCard` | `ShowArchiveLevelCards` / `ShowArchiveLevelSeparator` / `ShowSkippedArchivesCard` 等 | 沿用既有 `Show*` 前缀习惯 |
| 追加路径接线 | `ConfigureWindow` 里直接置 `window.ViewModel.IsCompressFlow = true` | 新增 `MainWindowViewModel.PendingCompressFlow` 通道（照 `PendingConflictPolicyFlow` 写法），由 `RunWithProgress` 读取 | 直接置位对 CLI 与 `CompressSession` 两条既有路径形成重复来源；通道与既有约定一致 |

### 9.2 测试（新增 21 例）

| 文件 | 例数 | 覆盖 |
|---|:--:|---|
| `tests/MantisZip.Tests/Utils/ArchiveOutcomeCounterTests.cs` | 5 | 五槽独立累加、`ApplyTo` 写全五字段、`Reset` |
| `tests/MantisZip.Tests/Services/CompressOutcomeBookingTests.cs` | 8 | 六决策点各一例 + 「新包不算覆盖」 + 「无异常时 FailedArchives 为 0」 |
| `tests/MantisZip.UI.Avalonia.Tests/ProgressArchiveCardsTests.cs` | 8 | 批处理显示 / 单包隐藏 / 解压全隐藏 / 0 值隐藏 / 分隔符条件 / `IsBatchFlow` 通知 / 标题短标签 + 数值带单位 |

两个测试坑：
- Core 侧必须自写同步 `IProgress<T>`（本轮两处各写一个 `SyncProgress` / 收集器类）—— `System.Progress<T>` 经线程池异步派发，`await` 返回时回调可能还没到，断言恒失败。
- UI 侧不能调 `window.InitBatchMode(paths)`：它会执行 `PauseButtonIcon.Data = (Geometry?)FindResource("IconPause")`，无头宿主没有资源字典 ⇒ 抛 `InvalidCastException: Unable to cast object of type 'Avalonia.UnsetValueType' to type 'Avalonia.Media.Geometry'`。改调 `vm.InitBatchMode(paths)` 即可（包级卡显隐只依赖 `_isBatchMode`）。

### 9.3 真机取证

- 862 宽、覆盖冲突：包级 6 卡（📦压缩包 2/5 · ⏭跳过 0 · ❌出错 0 · 🔄已覆盖 1）+ 1px 分隔符 + 条目级组，正常折两行，**分隔符不孤立行首** ⇒ 计划 §2.4 的 `Rectangle` 方案成立，无需退到 `BorderThickness` 备选。
- 802 宽、重命名冲突：包级 5 卡（📦1/5 · ⏭跳过 0 · ❌出错 0 · ✏重命名 1），「🗜压缩率」正常折到第二行。
- 包级卡补第三行占位后三行基线对齐（三倍放大图确认）。

### 9.4 未纳入本计划（已在 `docs/KNOWN_ISSUES.md` 登记）

- 列表档 5 张可点过滤卡仍无 `IsVisible`（压缩流程下「出错」「已覆盖」恒显示 0）。
- 完成态「📦压缩包」可能停在 `N-1/M`（末帧上报时 `_currentBatchIndex` 未必已切到最后一项，属存量）。