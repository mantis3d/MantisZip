# 进度窗终态前刷空 Background 上报队列（队列屏障）

> 进度窗收尾时 worker 线程已排进 Background 队列的逐条目/进度上报被终态同步截断，导致完成态统计卡少计、红黄摘要与批处理行状态可能迟到丢失。
> **状态**: ✅ 已完成（2026-12-24 实施并归档：队列屏障 `ProgressWindow.FlushPendingReportsAsync()` + 13 处终态调用点 + `ProgressWindowFlushBarrierTests` 5 例；未升版本号；真机验收：冲突跳过场景已验证（跳过 15 / 180 MB，见 `RELEASE_NOTES.md` v0.5.10 截图）；带原因跳过/失败摘要与自动压钉未另做真机复验）
> **创建**: 2026-12-23 | **优先级**: P2（静默错报，规则 20 类）| **预估工时**: 约 4h（含回归测试；原估「半天左右」）
> **分支**: `beta`（调试除错分支，用户拍板）。规则 19 要求在回复与提交信息里注明「在 beta 分支改代码」及其原因。
> **前置**: 无（上一提交 `08a80896` 的黄字对比度修复已完成，本计划不碰配色）

---

## 1. 现象与影响

- **用户可见现象**：冲突策略选「跳过」解压 15 个同名文件后，完成态统计卡显示「跳过 0 / 12 MB」，真实应为「跳过 15 / 180 MB」。文件本身安全（15 个同名文件修改时间未变，14 个新文件正常解出），坏的是进度窗的收尾数据。
- **丢失范围（三类）**：
  1. 统计卡计数（`SkippedFiles` / `FailedFiles` / `OverwrittenFiles` / `ProcessedFiles`）→ 实测「跳过 0」（有抓帧时偶尔抢到 1 条显示 1）。
  2. 统计卡字节（`_statsSkippedBytes` 等，来自逐条目 `EntryStatus` 事件）→ 实测只显示 12 MB（1 个文件），真实 180 MB。
  3. 红/黄摘要段（`CollectEntryOutcome` → `ErrorSummaryText` / `SkippedSummaryText`）→ 逐条目失败或带原因跳过若在终态后到达，摘要和自动压钉都不会发生（**未单独真机复现，走同一早退分支，待真机验证**）。
- **触发条件很宽**：所有走 `CreateBackgroundProgress` 的路径（GUI 解压/压缩、`ExtractFlow`、`CliProgressPresenter`、`App.CliExtract.cs` 直连路径）都是 worker 线程把上报 `Post` 到 Background 队列，而 `SetComplete` / `SetErrorSummary` 在 UI 线程**同步**执行。操作越快、逐条目事件越集中在末尾，丢得越干净；长操作则表现为末尾差几个数。
- **为何长期没被发现**：默认自动关闭，跳过不压钉，用户最多瞥一眼；只有开了「默认压住」或操作慢到愿意盯着看时才会注意。但用户恰恰是靠这张卡判断冲突策略有没有生效——「跳过 0」会让人以为文件被覆盖了。

## 2. 根因（代码核实）

| 项 | 事实 | 位置 |
|---|---|---|
| 上报入队 | `Report(value)` → `Dispatcher.UIThread.Post(() => _callback(value), DispatcherPriority.Background)` | `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs:3606-3619` |
| 终态截断 | `SetProgress` 开头 `if (_finalElapsed != null)`：只吸收 `TotalCompressedBytes`（后置回填），其余字段一律丢弃 | `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs:1952-1974` |
| 终态同步写入 | `SetComplete` / `SetErrorSummary` 直接同步调 `_vm`（不排队） | `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs:446-463` |
| 冻结时刻 | `FreezeCompletion()` 在 `SetComplete` / `SetErrorSummary` 内被首次调用，`_finalElapsed` 置值后不可逆（幂等） | `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs:2838-2869` |
| 后台写入也排队 | `SeedEntries` / `ClearEntries` / `SetParallelDegree` / `SetCurrentBatchItem` / `UpdateBatchItemStatus` / `FinalizeBatch` / `FailCurrentBatchItem` 在窗口层用 `DispatchIfNeeded(..., DispatcherPriority.Background)` | `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs:740-872`、`:1298-1308` |

**结论**：UI 线程在操作返回后立刻同步进入终态，而 Background 队列里还积压着 worker 已经 `Post`、但尚未执行的最后几帧——它们到达时 `_finalElapsed != null`，被当作「迟到上报」丢掉。`TotalCompressedBytes` 的豁免正是历史上为同一问题打的补丁，证明该竞态早已存在。

## 3. 方案对比（沿用 2026-12-23 讨论结论）

| 方案 | 做法 | 覆盖范围 | 评价 |
|---|---|---|---|
| A. 终态分支补吸收 | 在 `:1960` 早退前像 `TotalCompressedBytes` 一样吸收冲突计数并刷新文案 | 只解决统计卡计数；字节和红/黄摘要仍需另处理（逐条目事件要重放并防重复累加，不干净） | 不选：只修一半 |
| **B. 终态前加队列屏障** | 终态前先把已排队的 Background 上报刷完再冻结 | 一次覆盖计数、字节、逐条目摘要、批处理行所有迟到数据 | **采用**：改动集中、语义清晰 |

**备选实现（Task 1 定夺）**：

- **B1 异步屏障（推荐）**：收尾改为 `await window.FlushPendingReportsAsync()` —— 在 UI 线程上 `await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background)`（Avalonia 12.1.2 的 `InvokeAsync(Action, DispatcherPriority)` 返回 `DispatcherOperation`，支持 `await`；空委托排在已入队的 Background 上报之后，FIFO 保证它们先执行）。调用方全部已是 `async Task`（presenter 的 `RunAsync`、`ExtractFlow`、CLI 处理器、`OnCompleted` 回调签名 `Action<ProgressWindow>` 需改为异步）。
- **B2 同步 `RunJobs`**：`Dispatcher.UIThread.RunJobs(DispatcherPriority.Background)` 强制同步泵消息。文档原话「Force-runs all dispatcher operations ignoring any pending OS events, use with caution」，会连带执行窗口的其它待办（布局/计时/用户输入），且在 `SetComplete` 仍同步的前提下，每次调用前都要插一行。**不推荐**，仅作 B1 不成立时的退路。

**为什么不用「把所有终态 API 也改成 Background 排队」**：那只是把 `SetComplete` 的入队顺序与上报对齐，仍然依赖调用方顺序正确；而且 `SetComplete` 的同步语义（多 presenter/CLI 依赖它立即生效）会变成异步，`AutoCloseOrWaitAsync` 读 `KeepOpenOnComplete` 的时序要重排。屏障不改变终态本身的同步语义，只在它之前插入一个「等已入队工作完成」的 await 点。

## 4. 设计（B1）

### 4.1 新增公开 API

`ProgressWindow`（`src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs`）新增：

```csharp
/// <summary>
/// 终态屏障：等待已排入 Background 队列的上报全部执行完，再允许调用方写终态。
/// 必须在 UI 线程调用（调用方均在 await 恢复后的 UI 上下文中）。
/// </summary>
public Task FlushPendingReportsAsync()
    => Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask();
```

- 空委托以 Background 优先级入队，位于屏障调用时刻之前已入队的所有 Background 上报之后；FIFO 保证它们先执行。
- 返回 `Task`，调用方 `await`。
- 若某次上报在屏障入队之后才 `Post`（真正的事后迟到），仍会被 `_finalElapsed != null` 早退丢弃——这是**预期行为**，与「终态是黏滞状态」一致。

### 4.2 调用点（每一处终态写入前先 `await FlushPendingReportsAsync()`）

| # | 位置 | 终态写入 | 说明 |
|---|---|---|---|
| 1 | `Services/MainWindowProgressPresenter.cs:83-89` | `FinalizeBatch` → `OnCompleted(window)` 或 `SetComplete` | 成功路径，await 屏障后再收尾 |
| 2 | `Services/MainWindowProgressPresenter.cs:100-111` | `SetStatusMessage` + `FailCurrentBatchItem` | 密码重试取消路径 |
| 3 | `Services/MainWindowProgressPresenter.cs:113-124` | `SetErrorSummary` + `FailCurrentBatchItem` | 异常路径 |
| 4 | `Services/CliProgressPresenter.cs:101-108` | `FinalizeBatch` → `OnCompleted` 或 `SetComplete` | 成功路径（注意 `_runOperationOffUiThread` 下 `await` 前需在 UI 线程；当前调用方经 `await` 恢复在 UI 上下文） |
| 5 | `Services/CliProgressPresenter.cs:116-129` | `SetErrorSummary` + `CompleteWithErrors` | 异常路径；现有 `await Dispatcher.UIThread.InvokeAsync(...)` 之前插屏障 |
| 6 | `Services/ExtractFlow.cs:139-144` | `UpdateBatchItemStatus(Completed)` + `SetComplete` | 拖拽/右键选中解压成功路径 |
| 7 | `Services/ExtractFlow.cs:158-167` | `SetErrorSummary` + `UpdateBatchItemStatus(Failed)` | 失败路径（`catch` 内，先屏障再写摘要） |
| 8 | `App.CliExtract.cs:833-844` | `FinalizeBatch` + `SetErrorSummary`/`SetComplete` | CLI 单文件解压成功路径（当前包在 `InvokeAsync` 内，屏障在其前） |
| 9 | `App.CliExtract.cs:888-912` | `FinalizeBatch` + `UpdateBatchItemStatus`/`SetErrorSummary`/`CompleteWithErrors` | CLI 单文件解压失败路径 |
| 10 | `App.CliExtract.cs:1151-1153` | `FinalizeBatch` + `SetComplete` | CLI 多包解压成功路径 |
| 11 | `App.CliExtract.cs:1179-1191` | `UpdateBatchItemStatus`/`SetErrorSummary`/`CompleteWithErrors` | CLI 多包解压失败路径 |
| 12 | `App.CliCompress.cs:480-494` | `OnCompleted` 回调内 `SetErrorSummary`/`CompleteWithErrors`/`SetComplete` | 回调由 `CliProgressPresenter` 调用；若 4 已在调用前 await 屏障，则回调内已安全；若回调独立于 presenter 调用需自行 await |

**说明**：`MainWindowViewModel.Compress.cs:193-213`（删除完成回调）与 `MainWindowViewModel.Extract.cs:407-419`（测试流完成回调）经 `MainWindowProgressPresenter` 的 `OnCompleted(window)` 触发，屏障已由 #1 在调用回调前完成，回调内无需重复 await。若 #1 的屏障放在 `OnCompleted` 调用之后，则回调内 `SetComplete` 仍会抢跑——**必须放在 `FinalizeBatch` 之前或之后、`OnCompleted` 之前**。

### 4.3 回调签名调整

`ProgressRunRequest.OnCompleted` 当前为 `Action<ProgressWindow>?`（`Services/IProgressPresenter.cs:106`）。若 B1 需要回调内 `await`，改为 `Func<ProgressWindow, Task>?` 并在两处 presenter 调用点 `await request.OnCompleted(window)`；现有两个回调（删除、测试流）为同步方法，改为返回 `Task.CompletedTask` 或包一层 `async`。若选择「屏障在 presenter 内、回调前完成」，则签名可保持不变——**Task 1 定夺后同步更新 `IProgressPresenter.cs` 注释与 `ProgressRunRequest` 文档**。

### 4.4 不做

- 不改 `SetProgress` 的终态早退逻辑（`_finalElapsed != null` 丢弃真正迟到帧仍是正确语义）。
- 不把 `TotalCompressedBytes` 豁免删掉（屏障后它通常能先到，但保留豁免对「屏障入队后仍迟到」的回填无害且是既有行为）。
- 不改配色/黄字修复（已提交 `08a80896`）。
- 不改 `SeedEntries` 的「已有条目行则跳过」语义（那是另一条防重复播种规则，与本竞态无关）。

## 5. 任务拆分

- **Task 1**（0.5h）：按 §3 B1 定稿；核实 `OnCompleted` 是否需要异步化；确认 `CliProgressPresenter` 在 `_runOperationOffUiThread=true` 时 `await` 屏障后仍在 UI 线程（`await` 默认捕获 `SynchronizationContext`，Avalonia 调度器上下文下会回到 UI 线程）。
- **Task 2**（0.5h）：`ProgressWindow` 新增 `FlushPendingReportsAsync()`；XML 注释写明「必须在 UI 线程调用」「只保证屏障入队前已排队的上报」。
- **Task 3**（1.5h）：按 §4.2 表在 12 处（或合并后更少的公共点）插入 `await FlushPendingReportsAsync()`；调整 `OnCompleted` 签名（如需要）；编译。
- **Task 4**（1.5h）：补回归测试（见 §6）；跑 `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia`、`-Task test -Target ui-tests`、`-Task test -Target tests`。
- **Task 5**（0.5h）：真机验证（见 §7）；按规则 3 更新 `docs/PROGRESS.md` + `docs/progress-avalonia-detail.md`；按规则 18 询问用户是否更新 `RELEASE_NOTES.md`；按规则 1 归档计划到 `.omo/plans/已完成/` 并同步 `docs/PLAN.md`。

## 6. 测试清单

测试范式参照 `tests/MantisZip.UI.Avalonia.Tests/ProgressViewModelTests.cs:1694`（`LateProgress_WithCompressedBytes_StillFillsCompletionStats`）与 `tests/MantisZip.UI.Avalonia.Tests/ProgressWindowPinTests.cs`（`[AvaloniaFact]` + `new ProgressWindow("test")`；需要 `SetComplete` 时用 `using var icons = new AppIconResources();` 提供图标资源，见 `ProgressWindowUnattendedTimeoutTests.cs:188-190`）。

1. **屏障保证统计卡完整（核心回归）**：构造 `ProgressWindow`，在后台线程连续 `Post` 若干带 `EntryStatus`（Skipped/Failed/Overwritten）与计数字节的上报（等价 `CreateBackgroundProgress` 路径），**不泵消息**直接调用 `await window.FlushPendingReportsAsync()` 再 `SetComplete`，断言 `vm.SkippedFiles` / `vm.SkippedBytes`（或对应统计属性）为全部数量，而非 0 或部分值。
2. **屏障保证红/黄摘要**：在屏障前 `Post` 带 `EntryFailureReason` / 跳过原因的逐条目终态，`FlushPendingReportsAsync` + `SetComplete` 后断言 `ErrorSummaryText` / `SkippedSummaryText` 非空且 `HasErrors` 为真（覆盖原未复现的第三类丢失）。
3. **屏障后真正迟到的上报仍被丢弃（不倒退）**：`SetComplete` 之后再 `Post` 一帧带不同计数的上报，泵消息后断言终态统计不变（防止把早退守卫改坏）。
4. **同步 API 语义不变**：`SetComplete` 仍同步把 `PercentComplete` 置 100 且 `_finalElapsed` 立即非空（可在屏障后直接同步断言，无需额外 await）。
5. **批处理行/行状态完整**：`InitBatchMode` 后在后台线程 `Post` `UpdateBatchItemStatus` 终态，屏障后再 `FinalizeBatch` + `SetComplete`，断言行状态与计数正确（覆盖 §4.2 #8–#11 路径）。

## 7. 真机验收

- 复现步骤（上一轮实测）：准备含 15 个同名文件的压缩包 + 15 个已存在的目标文件，冲突策略选「跳过」解压；完成后**立即**看统计卡，应为「跳过 15 / 180 MB」而非「跳过 0 / 12 MB」。
- **结果（2026-12-24，Debug 版真机）**：`--extract-here` 解压 15 个同名文件、目标已存在 → 冲突勾「应用到全部」选「跳过」→ 完成态统计卡「跳过 15 / 180 MB」、出错 0、已覆盖 0，批次行「已完成 100% · 170.3 MB/s 已处理 0 跳过 15」；截图 `docs/images/version/v0.5.10/ProgressWindowCompletedSkipped.png` 并挂进 `RELEASE_NOTES.md`。第二项（带原因跳过的红/黄摘要 + 自动压钉）未做真机复验，仅 `ProgressWindowFlushBarrierTests` 覆盖。
- 第二项：制造一条带原因跳过的条目（如权限不足/加密失败），确认完成态黄/红摘要出现且窗口自动压钉（未单独复现的第三类丢失）。
- 若真机仍出现摘要缺失，按规则 21 登记 `KI-nnn`（现象 + 证据 + 阻塞类型 + 可判定复评条件）。

## 8. 风险与回滚

- **风险 1：屏障在非 UI 线程被调用** → `Dispatcher.UIThread.InvokeAsync` 从后台线程调用也能工作（会 Post 到 UI 线程），但 `await` 返回后可能不在 UI 线程，后续直接写 `_vm` 会跨线程异常。缓解：所有调用点在 `await` 后仍处 UI 上下文（presenter/CLI 均在 UI 线程发起并在 `await` 后回到 UI 线程）；XML 注释写明「必须在 UI 线程调用」，必要时 `Debug.Assert(Dispatcher.UIThread.CheckAccess())`。
- **风险 2：`OnCompleted` 回调异步化波及调用方** → 仅 `MainWindowViewModel.Compress.cs`、`MainWindowViewModel.Extract.cs`、`App.CliCompress.cs` 三处；若改动面超预期，退回「屏障在 presenter 内、`OnCompleted` 之前完成，签名不变」。
- **风险 3：死锁** → 屏障只是入队一个空委托并 await；UI 线程在 `await` 处让出消息循环，不会阻塞等待自己，无死锁。禁止改用 `Task.Run(...).Wait()` 或 `.Result` 同步等待。
- **回滚**：本计划只新增一个 `Task` 方法并在终态前 await，回滚即移除调用点与该方法，不涉及数据/格式变更。

## 9. 待用户拍板的开放问题

1. `OnCompleted` 是否接受改为 `Func<ProgressWindow, Task>?`（更彻底，但改 3 处调用方），还是保持 `Action<ProgressWindow>` 并把屏障固定在 presenter 调用回调之前（改动更小，但要求每个 presenter 都记得先屏障）？
2. 计划工时与优先级（P2 / 约 4h）是否认可；是否现在就从 B 档取做，还是等下一次版本窗口？
