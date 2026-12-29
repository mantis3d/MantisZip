# MantisZip — 已知未修问题登记簿

> **这份文档装什么**：已经发现、但**现在不修**的问题 —— 等上游修复、等某个计划完成、缺一个决策、成本超阈值、或本机无法复现。
>
> **这份文档不装什么**：
> - **不是计划**。说得出「做什么、多大、值不值得」的，进 [PLAN.md](PLAN.md) 或 `.omo/plans/`。
> - **不是流水账**。修完的细节进 [progress-avalonia-detail.md](progress-avalonia-detail.md) / [PROGRESS.md](PROGRESS.md)，这里只留状态与 commit。
> - **不是用户手册**。[README.md](../README.md) 的「已知问题」是面向用户的出口，发版时从本文件挑**用户能感知**的条目翻译过去。
> - **不是维护者留白清单**。[MAINTENANCE.md §9](MAINTENANCE.md) 记的是「有意留白」，当某条留白开始咬人（用户可感知、或有人承诺要修）时，到这里立一条并链回去。

## 三条硬纪律

1. **发现「这次不修」的问题 → 当天登一条**，编号 `KI-nnn` 递增、**不复用**。只在对话里说一句等于没记。
2. **修掉 → 回填状态与 commit，并移到文末「档案区」**。不要直接删行：下次撞到同一个栈，要能查到「上次怎么判的、为什么决定不动」。
3. **计划完成时扫一遍**：凡是阻塞类型为「等计划 X」的条目，X 完成当天一并复评（挂到 AGENTS.md 规则 1 的流程尾）。

**每条必须写清三样**，缺一条就别登记：

- **现象 + 证据**（CI run 号 / 异常栈 / `文件:行`）—— 没证据的条目三个月后没人敢信
- **为什么现在不修**（阻塞类型五选一：等上游 / 等计划 / 缺决策 / 成本超阈值 / 无法复现）
- **复评条件**（必须**可判定**：「等 Avalonia 发布含 X 修复的版本」，不是「以后再优化」）

## 索引

| 编号 | 标题 | 类型 | 阻塞类型 | 复评条件（摘要） | 状态 |
|---|---|---|---|---|---|
| **KI-001** | Avalonia 无头测试跨线程竞态 | 测试基础设施 | 等上游 | Avalonia 发布含 `#22021` 修复的版本；或频率升到每 3 次 run 至少 1 次 | 阻塞中 |
| **KI-002** | Core 测试本地跑不了 + `-Task test -Target tests` 假绿 | 测试基础设施 | 缺决策 + 成本 | ① 下次需要在本地验 Core 测试时；② 或加固 `verify-repo.ps1` 时 | 阻塞中 |
| **KI-003** | 24 项 SkiaSharp 4.x CS0618 deprecation | 技术债 | 成本超阈值 | 已修复（`96417c6c`，2026-09-27） | 已修复（2026-09-27） |
| **KI-004** | UI 测试用固定临时目录（非 GUID） | 测试卫生 | 成本超阈值 | 下次改这两个用例时顺带改；或出现「残留文件导致红」的实例 | 阻塞中 |
| **KI-005** | 29 条 7z 用例被 CI 过滤、永不运行 | 覆盖缺口 | 等计划（CI 环境） | CI 装上 7-Zip 并去掉 `SevenZipEngine` 过滤 | 阻塞中 |
| **KI-006** | `.jar/.war/.ear/.apk` 能打开但**不参与文件关联**（也不进右键菜单/设置页关联列表） | 功能留白 | 缺决策 + 成本 | 用户反馈「想在资源管理器里双击/右键打开 jar」时；或做「关联格式可勾选」设置项时 | 已修复（关联格式可勾选，2026-10-29） |
| **KI-007** | 大 PDF 预览必须整条目落盘（无法部分预览，也不受 20MB 上限约束） | 性能 / 磁盘 | 成本超阈值 + 上游限制 | PdfPig 支持从截断数据/随机访问流解析时；或用户反馈 >100MB PDF 预览卡顿、临时目录涨满 | 阻塞中 |
| **KI-008** | 断网时「关于 → 更新」页签把检查失败显示成「已是最新版本」 | 交互 / 文案 | 缺决策 | 已修复（三态契约，2026-10-28） | 已修复 |
| **KI-009** | 5 个 AppSettings 死开关（存了值、有 UI、无消费者） | 技术债 / 死代码 | 缺决策 | 决定这 5 项的去留（接线 / 删属性 / 删 UI）时；守卫豁免表已按名登记，修一个删一行 | 阻塞中 |
| **KI-010** | RAR4 分卷不做块链结构校验（末卷尾部损坏可能漏检） | 功能留白 | — | 已修复（RAR4 块链校验，2026-11-03，issue #68） | 已修复（2026-11-03） |
| **KI-011** | 并行解压/压缩不识别目标盘类型，机械盘上的并发写不做节流 | 性能 / 交互 | 成本超阈值 + 缺决策 | 有机械盘用户的实测数据（并发放大反而更慢）；或做 `selected-items-bulk-extract` 时顺带评估 | 阻塞中 |
| **KI-012** | 三条「原地解压」路径不读冲突设置、恒静默覆盖 | 功能一致性 | — | 已修复（v0.5.7：三条路径改传 `ArchiveOptions`，带默认策略 + Ask 弹窗 + 进度窗口实时源） | 已修复（2026-11-04） |
| **KI-013** | 安装包下载 .NET 前的确认框，无法把「取消」按钮文字换成「我会手动安装」 | 交互 / 文案 | 成本超阈值 | #23 再次要求精确文案时；或下次改安装包流程时 | 阻塞中 |
| **KI-014** | 内嵌选择器的「系统浏览」按钮是死按钮（压缩窗 / 解压窗点下去毫无反应） | 功能一致性 | 缺决策 | 用户反馈「内嵌选择器点系统浏览没反应」时；或决定内嵌宿主能否复用原生通道时 | 阻塞中 |
| **KI-015** | `ShowExtractFolderAsync` 已无调用方（连同 `ExtractPickResult` 一起成了死 API） | 技术债 / 死代码 | 缺决策 | 下次动 `CustomFilePickerDialog` 静态入口或解压选目录链路时 | 阻塞中 |
| **KI-016** | 解压时输错密码被判成「文件损坏」，不弹密码框重试（`data error` 被当作损坏信号） | 交互 / 错误分类 | 缺决策 | 用户反馈「密码输错只提示损坏」时；或决定「解压失败统一走 `QuickVerifyPasswordEx` 二次判定」时 | 阻塞中 |
| **KI-017** | 分卷包（`.001`/`.z01`/`.r00`/`.part1.rar`）与 SFX 的**格式身份**被扩展名直判成 Zip，预览 / 双击打开 / 缩略图全报 `Failed to locate the Zip Header` | 功能缺陷 | — | 已修复（`ResolveReaderFormat` 单一入口，2026-11-05） | 已修复（2026-11-05） |
| **KI-018** | 动态右键菜单（实验）在 `active` 状态下若 handler 静默失效，自愈要等下一次 MantisZip 启动 | 交互 / 自愈延迟 | 成本超阈值 | 有用户报告「开了动态菜单后又消失、长期不自愈」时；或引入常驻探针（计划任务 / 开机自检）时 | 阻塞中 |
| **KI-019** | `--compress-combined` 不接受文件名模板（CLI 合并路径自算名字，设置页里的模板对它无效） | 功能留白 | 缺决策 | 用户反馈「CLI 合并压缩出来的名字不受模板控制」时；或决定合并路径是否纳入模板体系时 |
| **KI-020** | `{ext}` 对目录源渲染成空串（模板里靠它区分源时会得到同名结果） | 功能留白 | 缺决策 | 用户反馈「目录源模板命名撞名」时；或决定目录源 `{ext}` 该退化成什么（空 / 格式扩展名 / 目录名）时 |
| **KI-021** | 模板帮助的示例固定写 `.zip`（非 zip 格式下示例与产物扩展名不符） | 文档 / 文案 | 成本超阈值 | 有用户对示例扩展名提出疑问时；或下次整体重写模板帮助文案时 |
| **KI-022** | 「解压选中项到…」与「拖拽兜底」两个入口的初始目录仍是 `父目录\包名`，与解压设置对话框改后的「父目录」不一致 | 功能一致性 | — | 已修复（两处改传父目录，包名那层交给 `RootMode`；`ExtractDefaultDestWiringTests` 防复发） | 已修复（2026-11-24） |
| **KI-023** | `.mht/.mhtml` 预览的天花板是 Chromium 自己的 MHTML 实现：IE 时代第三方工具存的 MHT 可能白屏，脚本与表单被禁，部分 content-encoding 不支持 | 功能留白 | 等上游 | Edge/WebView2 放开 MHTML 兼容性（可跟踪 Chromium MHTML 相关 issue 是否关闭） | 阻塞中 |
| **KI-024** | `test_encoding/` 下有 37 个构建产物被 git 跟踪（6 个 `bin/Debug/net9.0/` + 31 个 `obj/`），合计 0.6MB，是 `.gitignore` 加 `bin/` `obj/` 规则之前的存量 | 仓库卫生 | 缺决策 + 成本超阈值 | 下次清理仓库存量产物时（与其它误入库文件合并一次 `git rm --cached` 提交）；或有人报告 clone 体积异常时 | 阻塞中 |
| **KI-025** | 进度窗列表档 5 张可点过滤卡在压缩流程下恒显示「出错 0」「已覆盖 0」 | 交互 / 口径 | 缺决策 | 用户对「列表档也隐藏两卡」与「完整档也显示 0」两个方向之一拍板时；或压缩侧真的有了逐条目 `Failed` / `Overwritten` 上报 | 阻塞中 |
| **KI-027** | 列表档批处理终态「全部」条数与实际行数随机不一致（3 / 6 / 30 都出现过） | 竞态 / 口径 | 等计划（`compress-job-queue`） | `compress-job-queue.md` 开工时；或用户把「全部 N」当成压缩包数来报障时 | 阻塞中 |
| **KI-028** | 预览用 HTML 临时文件写死系统 TEMP，便携模式下仍往 `%TEMP%\MantisZip\Preview` 写 | 功能留白 | 缺决策（本次范围只到 Core 层） | 便携模式真机验收时；或用户报告「便携版用过预览后系统 TEMP 里留下 MantisZip 目录」时 | 阻塞中 |
| **KI-032** | 拖入 Arke 只认当前活动窗格，拖到非活动窗格也解压到活动窗格 | 功能限制 | 等上游 | Arke Integration API v1 新增窗格屏幕矩形或光标命中字段/命令时；或用户要求必须支持非活动窗格时 | 阻塞中 |

---

## KI-001 Avalonia 无头测试跨线程竞态（上游缺陷）

- **发现**：2026-10-26，CI run [#231](https://github.com/mantis3d/MantisZip/actions/runs/40306714791)（alpha `173084c3`）
- **现象**：偶发 `[Test Case Cleanup Failure]`（不是断言失败），异常是 `System.InvalidOperationException : The calling thread cannot access this object because a different thread owns it.`
- **证据**：栈为 `HeadlessUnitTestSession.EnsureIsolatedApplication → AppBuilder.SetupUnsafe → AvaloniaHeadlessPlatform.Initialize → Compositor..ctor → ServerCompositor..ctor → DefaultRenderLoop.Add → Dispatcher.VerifyAccess`。2026-10-27 复现于 run `40440152537`（alpha `46b883a0`，**纯文档提交**），受害用例为 `ResultTreeViewFilterTests.TogglingCompactMode_KeepsFilterApplied`；同一代码前后两笔（`4f497e14` / `2e7d4d96`）均 success。受害用例随机，别顺着名字改被测代码。
- **为什么现在不修**：**等上游**。`AvaloniaUI/Avalonia#22021`（session 重建期 `s_uiThread` 认领竞态）与 `#21467`（testhost 死锁）均仍 open，本仓库已做该做的（`tests/MantisZip.UI.Avalonia.Tests/TestParallelization.cs` 有 `DisableTestParallelization = true`，测试内无自有后台线程）。
- **复评条件**：① Avalonia 发布含 `#22021` 修复的版本（注意 `Avalonia.Headless.XUnit` 须与 UI 项目主版本一致）→ 升级后观察 10 次 run；② 频率从当前基线（约 5 次 run 1 次）升到每 3 次至少 1 次 → 评估 `AvaloniaTestIsolationLevel.PerAssembly`（有假绿风险，需单独评审）。
- **临时处置**：`gh run rerun <run-id> --failed`。判据与完整流程见 [MAINTENANCE.md §5.1](MAINTENANCE.md) B 类。
- **状态**：阻塞中

## KI-002 Core 测试本地跑不了，且 `-Task test -Target tests` 假绿

- **发现**：2026-10-27（改 `ParallelExtractTests` 取消用例时）
- **现象**：① `dotnet test tests\MantisZip.Tests` 本机起不来 testhost；② 维护脚本的兜底会对**根本没跑任何用例**的 v2 程序集报「通过」。
- **证据**：
  - `System.ComponentModel.Win32Exception (5): 拒绝访问` at `Microsoft.VisualStudio.TestPlatform.PlatformAbstractions.ProcessHelper.SetExitCallback` → `DefaultEngineInvoker.SetParentProcessExitCallback`（`danger-full-access` 下同样复现，非沙箱专属；见 `MAINTENANCE.md §8`）。
  - `pwsh -File scripts\verify-repo.ps1 -Task test -Target tests` → 输出 `ℹ️ VSTest testhost 不可用，已回退 dotnet exec 直跑测试程序集（xunit MTP）。` + `✅ 测试通过：tests（0.4s，0 警告）`、**exit 0**，但 Core 程序集是 **xUnit v2**、没有 MTP 入口，实际执行 **0 条用例**（当时 800 条，现 801 条，一条没跑）。UI 测试项目是 xUnit v3，兜底路径对它有效。
- **为什么现在不修**：**缺决策 + 成本**。加固脚本需要判断「兜底跑出 0 条结果 = 失败」，改 Core 测试基础设施（迁 xUnit v3）则牵扯 800 条用例与宿主依赖，不属于顺手活。
- **复评条件**：① 下次需要本地验证 Core 测试改动时；② 或任何一次加固 `scripts/verify-repo.ps1` 的时候 —— **最小改法**：MTP 兜底解析不到任何用例结果时判 `ok=false`，别让「0 条用例」显示成绿色。
- **影响面**：Core 测试改动只能本地编译验证、正确性靠 CI 实测（2026-10-27 改取消用例即如此）。
- **状态**：阻塞中

## KI-003 24 项 SkiaSharp 4.x CS0618 deprecation

- **发现**：2026-09-16（v0.5.0 NuGet 依赖升级，SkiaSharp 3.119.4 → 4.152.0）
- **现象**：24 项 CS0618（已标记废弃但还能用），分布在 `IconProvider.cs`（18 项 `SKPath`）、`IcoParser.cs`（1 项 `DrawBitmap`）、`PreviewViewModel.cs`（1 项 `DrawBitmap`）。
- **证据**：[progress-avalonia-detail.md:1547](progress-avalonia-detail.md)（升级条目与 24 项统计）、[:1553](progress-avalonia-detail.md)（技术债清单）。
- **为什么现在不修**：**成本超阈值（收益低）**。改法已明确 —— `SKPath.MoveTo/LineTo/Close` → `SKPathBuilder`、`SKCanvas.DrawBitmap` → 新 `SKSamplingOptions` 重载 —— 但要遍历图标加载与预览绘制路径，属于「顺手做」而不是「专门做」。
- **复评条件**：① 下次改 `IconProvider` / `IcoParser` / `PreviewViewModel` 时顺带清理；② SkiaSharp 宣布移除旧 API（届时会变成编译错误，自动强制处理）。
- **复评结论（2026-11-16）**：已随提交 `96417c6c`（2026-09-27，"fix: 修复编译警告 (CS0618, CS8602, MVVMTK0034)"）清零 —— `IconProvider` 改 `SKPathBuilder.Detach()`、`IcoParser` 与 `PreviewViewModel` 改 `SKSamplingOptions` 重载、`PreviewViewModel.Bitmap.Save` 去掉过时参数。2026-11-16 复跑 `dotnet build --no-incremental` 实测 **0 条 CS0618**（余下 8 条全是 XAML `AVLN5001 TextBox.Watermark` 过时提示，与本条无关）。
- **状态**：✅ 已修复（2026-09-27，`96417c6c`）

## KI-004 UI 测试用固定临时目录（非 GUID）

- **发现**：2026-10-26（排查 CI 偶发失败时审计测试卫生）
- **现象**：`tests\MantisZip.UI.Avalonia.Tests\PreviewWebViewLazyInitTests.cs:57` 与 `:287` 用固定目录 `Path.GetTempPath()\MantisZip\Tests`，同项目其余测试均用 `Guid.NewGuid()` 命名（如 `PasswordServiceEncryptionTests`、`MergeWriteRowIntegrationTests`）。
- **证据**：`var dir = Path.Combine(Path.GetTempPath(), "MantisZip", "Tests");`（:57）；`tmpZip` 同目录（:287）。
- **为什么现在不修**：**成本超阈值**。当前未观察到它导致失败（用例串行、内容各自覆盖写），改动要连带处理清理逻辑；而「固定目录」的隐患是残留文件互相污染与并发跑测试时的互踩。
- **复评条件**：① 下次改这两个用例时顺带改成 GUID 子目录；② **或**出现「上一次运行残留导致本次红」的实例（届时立刻升为优先修）。
- **状态**：阻塞中

## KI-005 29 条 7z 用例被 CI 过滤、永不运行

- **发现**：2026-10 期间（CI 门禁定型时即存在）
- **现象**：CI 的测试步骤用 `--filter "FullyQualifiedName!~SevenZipEngine"`，`tests\MantisZip.Tests\Engines\SevenZipEngineTests.cs` 里 **29 个测试方法**（其中含 2 个 `[Theory]`，实际用例数 ≥ 29）在 CI 上永不执行；本地无 native `7z.dll` 时同样跳过。
- **证据**：CI 测试步骤命令（[.github/workflows/ci.yml](../.github/workflows/ci.yml)）；用例计数 `rg -c '^\s*\[(Fact|Theory)' tests\MantisZip.Tests\Engines\SevenZipEngineTests.cs` → 29。
- **为什么现在不修**：**等计划（CI 环境）**。需要 runner 装 7-Zip 或随仓库带 native 二进制，属 CI 环境改动 + 需要评估二进制分发，不是代码问题。
- **复评条件**：CI 装上 7-Zip（或改走自带 native 依赖）后去掉过滤，并把本条移到档案区。
- **关联**：[MAINTENANCE.md §9](MAINTENANCE.md) 的「7-Zip 用例」留白项。
- **状态**：阻塞中

---

## KI-006 `.jar/.war/.ear/.apk` 能打开但不参与文件关联

- **发现**：2026-10-27（实现 issue #54 时决定的范围收窄）
- **现象**：这 4 个扩展名已进 `ArchiveEngineFactory.SupportedExtensions`（拖入、打开对话框、命令行都能打开），但**没有**注册文件关联，也不进右键菜单与设置页的关联列表；资源管理器里双击 `.jar` 仍交给用户原有的程序（通常是 JDK / IDE）。
- **证据**：`src\MantisZip.UI.Avalonia\Services\ShellIntegration.cs` 的 `ArchiveExtensions` 是**显式 8 项常量**（`.zip/.7z/.rar/.tar/.tgz/.tar.gz/.gz/.iso`），不再等于 `SupportedExtensions`；守卫测试 `tests\MantisZip.Tests\ShellIntegrationAssocTests.cs` 的 `IsAssocEnabledInSettings_CoversAssociatedExtensions` 反向断言这 4 个不在关联名单里。
- **为什么现在不修**：**缺决策 + 成本**。纳入关联 = 新增 4 个 `AppSettings` 开关（`AssocJar` 等）+ `IsAssocEnabledInSettings`/`GetProgId`/设置页 `AssocItems` 三处 switch + 三语文案，还要回答「该不该抢用户已有的 `.jar` 默认程序」这个产品问题（`.jar` 与 `.zip` 不同：它常常已经被 JDK 绑走，误抢会打断 `java -jar` 的使用习惯）。
- **复评条件**：用户反馈「希望双击/右键用 MantisZip 打开 jar」时；或做「关联格式可勾选」这类通用设置项时一并纳入。
- **关联**：`.omo/plans/已完成/format-detection-container-sfx.md` 的「与计划的偏差 2」。
- **已修复（2026-10-29）**：做「关联格式可勾选」时一并纳入。`src/MantisZip.Core/Utils/ArchiveExtensionCatalog.cs` 成为「哪些扩展名算压缩包」的单一事实源：`.jar/.war/.ear/.apk` 与分卷占位 `.001` 都在设置页逐行显示、**两列勾选**（左列文件关联 / 右列「打开压缩包」筛选），`AssociateByDefault: false` 保证默认仍不抢默认程序（用户想接管时自己勾）。`ShellIntegration.ArchiveExtensions` 改由目录派生（不再是写死 8 项），`IsAssocEnabledInSettings` 改读 `AppSettings.AssocExtensions` 集合，未设值时回落「目录默认值 + 自定义扩展名」。回归测试：`tests/MantisZip.UI.Avalonia.Tests/AssocPreferencesTests.cs`（目录默认值 / 两列互不影响 / `.tgz` 与 `.tar.gz` 互认 / 老布尔迁移）与 `ArchiveOpenDialogPatternTests.SettingsDrivenPatterns_FollowOpenDialogColumn`。
- **状态**：已修复（2026-10-29，关联格式可勾选）

## KI-007 大 PDF 预览必须整条目落盘（无法部分预览，也不受 20MB 上限约束）

- **发现**：2026-10-28（`preview-memory-first` 切片 4 判定时）
- **现象**：预览压缩包里的 PDF 时，无论多大都必须先把**整条目**解压到 `%TEMP%\MantisZip\Preview\preview_*.pdf` 才能渲染首页；一个 500MB 的 PDF 会先占 500MB 临时磁盘，再解析出第 1 页。且 PDF 在 `PreviewService.MetadataOnlyExtensions` 里，**不受 `MaxPreviewFileSize`（默认 20MB）拦截**，所以它是唯一「没有大小闸门、又必须整条落盘」的预览类型。
- **证据**：`src\MantisZip.Core\Utils\PdfParser.cs:64` 的 `ParseFromSeekable` 是**头尾双向扫描**（与 `PreviewViewModel.ShowPdfAsync` 一样依赖 xref/trailer 在文件**末尾**）⇒ 只给前 N 字节的截断数据解析不出任何页；`PreviewViewModel` 的 PDF 分支本来就只 `LoadPdfPageAsync(1)`（只渲染首页）。计划里曾设想「PDF 也走 head-only 部分预览」，实测后判定**不可行且是回归**（本来就不受 20MB 限制，加拒绝等于把能看的 PDF 变成不能看）。
- **为什么现在不修**：**成本超阈值 + 上游限制**。要真做到部分预览，得让 PdfPig 支持「从截断流式数据增量解析」或提供随机访问的异步加载器；当前的绕法是内存映射（`MemoryMappedFile`）+ PdfPig 随机访问流，改动面横跨 Core 解析层与三处调用点，而收益只对超大 PDF 成立。
- **复评条件**：① PdfPig 发布支持截断/随机访问流解析的版本（升级时复评）；② 或用户反馈「预览 >100MB 的 PDF 卡顿 / `%TEMP%` 被涨满」——届时优先做内存映射而不是 head-only。
- **关联**：`.omo/plans/已完成/preview-memory-first.md` 的 T10（PDF 一项已判定「一行不改」）。
- **状态**：阻塞中

## KI-008 断网时「关于 → 更新」页签把检查失败显示成「已是最新版本」

- **发现**：2026-10-28（实现 `auto-update` 计划 T5 时）
- **现象**：「关于 → 更新」页签点「检查更新」，在**完全断网 / GitHub 被墙 / DNS 失败 / 超时**时显示「已是最新版本」。用户会误以为确实是新版，而实际上是没连上。启动时的后台检查不受影响（它本来就静默）。
- **证据**：`src/MantisZip.Core/Services/UpdateService.cs:55` 的 `CheckForUpdateAsync` 契约是 `Task<UpdateInfo?>`——「已是最新」「HTTP 非 2xx」「网络异常」「5s 超时」四种情况**全部返回 null**（见 `:103` 起的异常分支与 `GitHubApiBase` 请求），调用方无从区分。`src/MantisZip.UI.Avalonia/Dialogs/AboutWindow.axaml.cs` 的 `CheckForUpdate` 因此把 null 一律映射成 `Update_UpToDate`，代码注释里已写明这是已知妥协。
- **为什么现在不修**：**缺决策**。修法有三条路：①把契约改成 `UpdateCheckResult(UpdateInfo? Update, bool Failed, string? Reason)`（改 Core 公共 API + 8 个单测 + 两个调用点，最干净）；②`CheckForUpdateAsync` 失败时抛异常、由调用方 catch（与现有「异常一律返 null」的设计相反）；③UI 侧再加一次「轻量连通性探测」（多打一次网络，语义还是靠猜）。选哪条取决于「检查更新失败要不要给用户明确提示」这个交互决定，属计划外的新决策。
- **复评条件**：① 决定「检查更新失败」是否要单独提示文案时；② 或用户反馈「明明有新版却提示已是最新」时（此时优先走方案①）。
- **关联**：`.omo/plans/已完成/auto-update.md` T5 的已知妥协说明。
- **已修复（2026-10-28）**：走方案①。`CheckForUpdateAsync` 契约改为 `Task<UpdateCheckResult>`，三态 `UpToDate / UpdateAvailable / Failed`（失败必带非空 `Reason`）；HTTP 404 单独归「暂无正式发布 = 已是最新」，5xx / 401/403 / 超时 / 取消 / 响应格式异常一律 `Failed`。UI 两处按结局分支：关于窗失败显示「检查更新失败」且**不再记检查时间**（用户再点一次即可真重试）；启动检查仍静默，但失败写 debug.log 且不写检查时间。回归测试：`UpdateServiceTests` 新增 7 例（5xx / 404 / 坏 JSON / 缺 tag / cancel / 工厂不变量），`AboutWindowUpdateTabTests.UpdateTab_WhenCheckFails_ShowsFailureInsteadOfUpToDate`（已红绿验证：把失败分支改成走「已是最新」⇒ 测试变红）。
- **状态**：已修复（commit 见档案区）

---

## KI-009 5 个 `AppSettings` 死开关（存了值、有 UI、无运行时消费者）

- **发现**：2026-10-28（写规则 23 的 `settingswiring` 守卫时全量扫出）
- **现象**：`src\MantisZip.UI.Avalonia\Models\AppSettings.cs` 有 112 个 public 属性，其中 5 个「有持久化、设置窗口有读写、但 `src/` 里没有任何运行时消费者」——用户改了它、重启后还是它，但程序行为完全不变：`ExtractDestination`、`EnableExtractMenu`、`EnableQuickCompress`、`ShowPasswordMatchNotification`、`FavoritePaths`。（同期修掉的那个「压缩完成后关闭对话框」也是同一类，已删除。）
- **证据**：`pwsh -File scripts\verify-repo.ps1 -Task guards` 的 `settingswiring` 守卫原本对这 5 项判红；豁免表 `$SETTINGS_WIRING_EXEMPT`（`scripts\verify-repo.ps1:946-952`）逐条记了原因，例如 `ExtractDestination` 的注释写明「解压目标实际由 `CustomFilePickerDialog` 的初始路径决定」，`FavoritePaths` 的注释写明「收藏路径实际走 Core 的 `FavoritePathManager`」。
- **为什么现在不修**：**缺决策**。每一项都要先回答「这项设置还要不要」：要 → 补运行时消费者（`ExtractDestination` 需接进解压流程、`EnableExtractMenu`/`EnableQuickCompress` 需补菜单项）；不要 → 删属性 + 删设置窗口 UI + 删三语 key（与 2026-10-28 删「压缩完成后关闭对话框」是同一套动作，但删 5 项涉及设置页三处）。这不是技术难，是产品取舍。
- **复评条件**：① 决定这 5 项去留时；② 或下次改设置窗口/解压流程时顺带清理（修掉一个必须从豁免表删一行，守卫会反向核对）。
- **关联**：`AGENTS.md` 规则 23「设置项」一行；`scripts\verify-repo.ps1` 的 `Test-GuardSettingsWiring`。
- **状态**：阻塞中

## KI-010 RAR4 分卷不做块链结构校验（末卷尾部损坏可能漏检）

- **发现**：2026-10-31（修 issue #68 评论 ②「WinRAR 分割包改坏后仍报完好」时）
- **现象**：新增的 `RarHeaderValidator` 只解析 **RAR5** 块链；遇到 RAR4（签名第 7 字节 `0x00`）一律返回 `Unknown`，等于「测试压缩包」对 RAR4 单卷 / RAR4 分卷不做卷尾结构校验。RAR5 那条漏检（末卷 end-of-archive 块头被翻反，`7z.dll` 的 `Check()` 仍返回 true）在 RAR4 上大概率同样存在，但**本机无法验证**。
- **证据**：`src/MantisZip.Core/Utils/RarHeaderValidator.cs` 的 `ValidateVolume` 在签名 `52 61 72 21 1A 07 00` 时直接 `Unknown`；`tests/MantisZip.Tests/Utils/RarHeaderValidatorTests.cs` 有 `Rar4Corpus_ReturnsUnknown` 钉住这一行为；仓库 `tests/corpus/corrupt-archives/*.rar` 全部是 RAR4（`valid.rar`、`valid-rar4.rar`、`corrupt-24..27`、`enc-05/06`）。本机 WinRAR 7.00 已移除 `-ma4`（`rar a -ma4 …` 报「未知选项: ma4」）、`-vn` 对 RAR5 无效 ⇒ 造不出 RAR4 分卷夹具。
- **已解决（2026-11-03）**：issue #68 报告者提供了真实 RAR4 夹具（`RAR_V4_NO_Split.rar` + `RAR_V4_Split.part01..04.rar`），据此实现 `ValidateRar4Volume`：固定头 7 字节 + `ADD_SIZE` 数据区 + 块头 CRC 低 16 位，校验项含 `MAIN_HEAD`/`ENDARC_HEAD` 存在性、块与数据区不越界、多卷首尾标志自洽。真机验证：5 份原样样本 `Intact`；把非分卷 ENDARC 的 `HEAD_SIZE` 由 7 改 6（报告者截图 shot1 的改法）后判 `Broken`，`TestArchiveAsync` 由 True 变 False；篡改分卷的 part04 后从任意一卷校验都能报到「第 4/4 卷」。回归刷子用**手工构造的 RAR4 头字节**，样本包不进仓库。
- **关联**：`docs/ARCHITECTURE.md`「分卷集命名与结构校验」小节的 RAR4 块结构说明；issue #68。
- **状态**：已修复（2026-11-03）

## KI-011 并行解压/压缩不识别目标盘类型，机械盘上的并发写不做节流

- **发现**：2026-11-02（做 issue #75「7z solid 全量解压改走批量接口」时顺带确认）
- **现象**：`ParallelExtractDegree` 默认 `Environment.ProcessorCount`（可在设置里 1–16 调），ZIP 并行解压按该值开满；程序**从不询问目标盘是 SSD 还是 HDD**（没有 `IOCTL_STORAGE_QUERY_PROPERTY` / `StorageDeviceSeekPenaltyProperty`、也没有 WMI `MSFT_PhysicalDisk.MediaType` 的调用）。在机械盘上解压/压缩海量小文件时，并发写带来的寻道开销可能让结果比串行更慢 —— 用户报 issue #75 的场景正是机械盘。
- **证据**：`src/MantisZip.Core/Abstractions/ArchiveEngine.cs` 的 `ArchiveOptions.ParallelExtractDegree` 与 `src/MantisZip.UI.Avalonia/Services/ParallelDegreeResolver.cs` 只按 CPU 与条目数决策；全仓搜 `SeekPenalty` / `MediaType` / `PhysicalDisk` 无命中。issue #75 的 800×64KB 实测在 SSD 上完成（19.3s → 1.67s），机械盘数据尚未取到。
- **为什么现在不修**：**成本超阈值 + 缺决策**。① 判盘需要 WMI 或 `DeviceIoControl`，两条路都有代价（WMI 首次查询慢、`IOCTL` 要处理非本地盘/网络盘/动态盘）；② 判定完还得决定策略（自动降并发？每盘一个上限？只对小文件降？），属产品取舍；③ 本轮改的 solid 批量路径已经把「逐条重复解码」这个主因消掉，先看真机反馈更划算。
- **复评条件**：① 拿到机械盘用户的实测数据（同一包、并发 1 与默认值对比），且确实「并发放大更慢」时；② 或做 `.omo/plans/未开始/selected-items-bulk-extract.md` 时顺带评估（那条计划同样会碰到 HDD 写放大）。
- **关联**：`.omo/plans/进行中/sevenzip-solid-extract-batch.md` §13 第 2 条；`docs/ARCHITECTURE.md`「并行解压架构」小节。
- **状态**：阻塞中

## KI-012 三条「原地解压」路径不读冲突设置、恒静默覆盖

- **发现**：2026-11-01（勘察「进度窗口冲突策略控件」时全量核对解压入口）
- **现象**：`ExtractArchiveHere`（解压到此处）、`ExtractArchiveToName`（解压到同名目录）、`SmartExtract`（智能解压）三条入口在进度窗口里跑解压时**完全不看 `AppSettings.FileConflictAction`**：即使用户在设置里选了「询问」，也是静默覆盖磁盘上的同名文件，一个弹窗都不出。
- **证据**：
  - `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Extract.cs:59`（ExtractArchiveHere）、`:104`（ExtractArchiveToName）、`:325`（SmartExtract）均调用 `new ExtractService().ExtractAsync(archivePath, dest, password, progress, ct)`，**不传第 6 个参数 `options`**。
  - `src/MantisZip.UI.Avalonia/Services/ExtractService.cs:24-25` 注释自述：「`options` … When null, existing files are silently overwritten」。
  - 引擎侧 `src/MantisZip.Core/Utils/FileConflictHelper.cs:24,72` 对 null options 回落到 `FileConflictAction.Overwrite`。
  - 对照组：同仓库的对话框解压（`ExtractSession` → `ExtractFlow.ExtractAsync`）与右键/拖拽选中项（`ExtractFlow.RunSelectedItemsExtractionAsync`）都正确读取了设置。
- **修复**（2026-11-04，v0.5.7，随 [progress-window-conflict-policy.md](../.omo/plans/已完成/progress-window-conflict-policy.md) Phase 3 一并落地）：三条入口不再调用不带 `options` 的 `ExtractService.ExtractAsync`，改为 `LegacyExtractOptions()` → `SelectedItemsExtractService.CreateExtractOptions(AppSettings.FileConflictAction, 冲突弹窗, NameEncodingRequestKey, 实时策略源)`，于是：①设置里选的默认策略（覆盖 / 跳过 / 重命名 / 覆盖较旧 / 覆盖较小）真的生效；②选「询问」时逐个弹「文件已存在」对话框；③进度窗口信息区首行出现「冲突时:」下拉，运行中切换对之后的冲突立即生效；④弹窗里勾「应用到全部」会把下拉同步成该动作。回归测试：`tests/MantisZip.UI.Avalonia.Tests/LegacyExtractConflictOptionsTests.cs`（3 例，含「读取可见进度窗口的下拉作为实时策略」）。
- **关联**：`AGENTS.md` 规则 21；[progress-window-conflict-policy.md](../.omo/plans/已完成/progress-window-conflict-policy.md)「现状核实 → 入口矩阵」表。
- **状态**：✅ 已修复（2026-11-04，v0.5.7）
- **编号说明**：本条 2026-11-01 首次登记时编为 KI-010；2026-11-03 合并 `beta` 时与「RAR4 分卷不做块链结构校验」撞号（那条 2026-10-31 登记，v0.5.5 的发布说明与进度文档都已按 KI-010 引用），故本条改号为 **KI-012**；同日合并 `main` 时又与安装包确认框那条（2026-11-03 登记）撞号，按登记先后保留本条 KI-012、那条改为 KI-013。**后续新登记请从 KI-014 起。**

## KI-013 安装包下载 .NET 前的确认框，无法把「取消」按钮文字换成「我会手动安装」

- **发现**：2026-11-03（复评 issue #23 时确认）
- **现象**：`Setup-WebSetup.exe` 在检测到 .NET 10 运行时缺失时会弹确认框（`installer.iss:663` 的 `MsgBox(CustomMessage('DownloadConfirmMsg'), mbConfirmation, MB_YESNOCANCEL)`），三个按钮固定是「是 / 否 / 取消」。issue #23 要求把「取消」改成「我会手动安装」—— Inno Setup 的 `MsgBox` 只支持 `MB_YESNO` / `MB_YESNOCANCEL` 等固定组合，**按钮文字不能自定义**，要精确显示这五个字必须改成自定义向导页。
- **证据**：`installer.iss:54`（英文）/ `:79`（中文）的 `DownloadConfirmMsg` 文本；`:663-696` 的分支处理（IDYES 下载、IDNO 跳过并二次确认、IDCANCEL 留在当前页）。该确认框是 `ddaadc9f 安装下载依赖增加提示`（2026-07-15，issue #23 提出两天后）加的，`git tag --contains ddaadc9f` 显示 v0.5.0 起每个版本都带。
- **为什么现在不修**：**成本超阈值**。功能上已经等价：选「否」＝跳过下载继续安装（之后自己装运行时），离线包 `Setup-Offline.exe` 本身自带运行时、全程不联网；只有「按钮文字必须精确显示『我会手动安装』」这一条做不到，需要一个自定义页面 + 实机跑一遍安装包才能验证，收益仅为文案。2026-11-03 与维护者确认按「已完成」关闭 issue #23，本条目只记录这处留白。
- **复评条件**：① 报告者或用户在 issue #23 再次要求精确文案时；② 或下次改安装包流程（加别的依赖下载、重排安装页）时顺带做成自定义向导页。
- **关联**：issue #23（已关闭）；`installer.iss` 的 `NextButtonClick` / `DownloadConfirmMsg`。
- **编号说明**：本条 2026-11-03 首次登记时编为 KI-012；同日合并 `main` 到 `alpha` 时与「三条原地解压路径不读冲突设置」（2026-11-01 登记）撞号，按登记先后本条改号为 **KI-013**。
- **状态**：阻塞中

## KI-014 内嵌选择器的「系统浏览」按钮是死按钮

- **发现**：2026-11-04（做「文件选择器新建文件夹」时核对四种宿主）
- **现象**：`CustomFilePickerControl` 地址行的「系统浏览」按钮只上抛 `SystemBrowseRequested` 事件，而**全仓只有 `Dialogs/CustomFilePickerDialog.axaml.cs:225` 订阅它**。设置窗里内嵌的两处 —— `CompressSettingsWindow.OutputPicker`、`ExtractSettingsWindow.DestinationPicker`（以及 `QuickPathPicker`）—— 都没有订阅，用户点下去**完全没反应、也没有任何提示**。此前它不至于致命是因为选择器没法建目录；本轮补了「新建文件夹」，建目录已有正规入口，所以这个死按钮不再算阻断。
- **证据**：`src/MantisZip.UI.Avalonia/Controls/CustomFilePickerControl.axaml.cs:1908-1912`（只 `SystemBrowseRequested?.Invoke`）；`rg SystemBrowseRequested src` 的订阅点只有 `CustomFilePickerDialog.axaml.cs:225`。
- **为什么现在不修**：**缺决策**。修法要先回答一个规则 16 问题：内嵌宿主能不能走原生选择器？能 ⇒ 在压缩窗 / 解压窗各订阅一次（约 20 行）；不能 ⇒ 应该把按钮在非模态宿主里隐藏（`IsVisible=false`），否则等于承认有第二个豁免点。两条路产品语义不同，不适合顺手定。
- **复评条件**：① 用户反馈「设置窗里的系统浏览点了没反应」时；② 或决定「内嵌宿主是否允许复用规则 16 的原生豁免通道」时。
- **关联**：`.omo/plans/已完成/picker-new-folder.md` 的「非目标」；`AGENTS.md` 规则 16。

## KI-015 `ShowExtractFolderAsync` 已无调用方

- **发现**：2026-11-04（同上，核对选择器静态入口时）
- **现象**：`Dialogs/CustomFilePickerDialog.ShowExtractFolderAsync`（返回强类型 `ExtractPickResult(DestPath, PreserveFullPath)`）目前**没有任何调用方**。它的两个原始消费者（拖拽兜底、`ExtractSelectedTo`）在 2026-10-30 改成「弹 `ExtractSettingsWindow` 并预置条目集」之后就不再走它；`ExtractPickResult` 因此成了只有定义、没有消费的死记录类型。文档与代码注释仍按「两个有对话框的消费点」描述，属实现已变、说明未跟。
- **证据**：`rg ShowExtractFolderAsync src` → 只有 `CustomFilePickerDialog.axaml.cs:144` 的定义与 `:75` 的文档引用；`ExtractPickResult` 除定义（`Dialogs/ExtractPickResult.cs:23`）与该方法内构造外，`src/` 无其它引用。
- **为什么现在不修**：**缺决策**。删掉要连带清 `ExtractPickResult` 与 `docs/ARCHITECTURE.md` / detail 里的引用；保留则要有人回答「以后还会不会用它」。而本轮改的控件与它无耦合，删除属独立清理动作。
- **复评条件**：下次动 `CustomFilePickerDialog` 的静态入口，或再改「解压选目录」链路时 —— 一并决定「删入口 + 删 record」还是「接线复用」。
- **关联**：`docs/progress-avalonia-detail.md` 2026-10-30「解压『选中项到 / 拖拽兜底』改用解压设置窗」条目。

## KI-016 解压时输错密码被判定为「文件损坏」，不弹密码框重试

- **发现**：2026-11-05（放开「加密 solid 走批量」时验证错误密码行为）
- **现象**：仅加密数据、不加密文件名的 7z/zip，输错密码在**解压阶段**失败，异常消息是 `ExtractionFailedException: Could not extract files! Message: File is corrupted. Data error has occured.`；`ArchiveService.IsPasswordRelatedError` 的 `HasCorruptionSignal` 见到 `data error` 就先返回 false（「损坏优先」），于是 `PasswordRetryLoop.RunAsync` 直接上抛（`Services/PasswordRetryLoop.cs:101`）——用户看到的是**损坏提示**，而不是「密码错误，请重输」的弹框。
- **证据**：① 探针跑真实产品代码 `new SevenZipEngine().ExtractAsync(1.7z.001, dest, "definitely-wrong")` → 抛上述异常（走新的批量段）；② 同一探针在批量放开**之前**用逐条目 `ExtractFile` 直接解，抛出的异常类型与消息逐字相同（HResult `0x80131500`）⇒ 与批量放开无关，是既有行为；③ 判定链 `src/MantisZip.UI.Avalonia/Services/ArchiveService.cs:29-49`（`HasCorruptionSignal` 含 `"data error"`，见 `:56`）+ `:125`、`Services/PasswordRetryLoop.cs:101`。
- **为什么现在不修**：**缺决策**。`data error` 同时也是**真损坏包**的唯一信号，把它从「损坏优先」里摘掉就会让真损坏包反复弹密码框（输对了仍失败，还得靠 `QuickVerifyPasswordEx` 兜住，但那已经是第二次弹窗）。合理解法要么在 `Extract` 失败后按 `PasswordService.QuickVerifyPasswordEx` 二次判定再决定是否重弹，要么给 `data error` 加「已有密码且 header 结构完好」的额外条件 —— 两条都改变用户可见流程，不适合在性能修复里顺手改。
- **影响面**：输错一次密码后只能自己发现、重新走一遍解压流程；不丢数据、不影响正确密码。
- **复评条件**：① 用户反馈「密码输错后只提示损坏、没有重输机会」时；② 或决定「解压失败是否统一走 `QuickVerifyPasswordEx` 二次判定」时。
- **关联**：`.omo/plans/已完成/sevenzip-solid-extract-batch.md` §5.10 的「遗留」段；`docs/progress-avalonia-detail.md` 2026-11-05「加密 solid 7z 改走批量」条目。

## KI-018 动态右键菜单（实验）在 `active` 状态下若 handler 静默失效，自愈要等下一次 MantisZip 启动

- **发现**：2026-11-11（修 issue #80 时设计「`active` 可回退」留下的已知边界）
- **现象**：修好之后 `active` 只会在「handler 真的画出过菜单」之后进入，且每次应用启动都会复查心跳、`Stale`/`Never` 就回退 `fallback` 并装回静态级联。但复查入口只有「MantisZip 进程启动」（右键点菜单项、双击压缩包、开主程序、CLI 任一路径）—— 如果 COM handler 在某次升级后彻底激活失败，菜单**根本不会出现**，用户也就不会拉起任何 MantisZip 进程，于是没有进程去执行回退，用户需要自己打开一次主程序（或双击任意压缩包）才自愈。
- **证据**：`src/MantisZip.UI.Avalonia/Services/ShellIntegration.Menu.cs` 的 `CheckComStatus` 唯一调用方是 `App.axaml.cs:218`（启动期）；`src/MantisZip.ShellExt/ContextMenuHandler.cs` 的 `WriteRenderHeartbeat` 只在 `itemsAdded > 0` 分支执行 ⇒ handler 失效时既没有心跳、也没有进程启动。
- **为什么现在不修**：**成本超阈值**。要真正「无启动自愈」只能上常驻手段（计划任务 / 开机自检 / Explorer 侧独立探针进程），对一个**默认关闭**的实验特性属于过度设计；当前设计的风险面已被「出厂默认静态级联」压到最低（只有主动打开实验开关的用户才可能遇到）。
- **复评条件**：① 有用户报告「打开动态菜单后又消失、且打开主程序也没恢复」；② 或决定给动态菜单上常驻探针（计划任务 / 开机自检）时。
- **关联**：`.omo/plans/已完成/shell-menu-disappear.md` 的「边界」段；`docs/PROGRESS.md` 2026-11-11 条目。

## KI-019 `--compress-combined` 不接受文件名模板（CLI 合并路径自算名字）

- **发现**：2026-11-14（复查 v0.5.7 `filename-template` 计划实现时确认，计划「留白」第 1 条）
- **现象**：GUI 的合并（单包多源）压缩与 `--compress-quick` / `--compress-separate` 都走 `FileNameTemplate`，但 CLI 的 `--compress-combined` 完全不读模板：`src/MantisZip.UI.Avalonia/App.CliCompress.cs:359-408 RunCompressCombined` 自己算 `FindCommonParent(...) + Path.GetFileName(commonParent.TrimEnd(...))`（无公共父目录时用首源主名 + 手写扩展名三元式），构造 `CompressRequest` 时也没传 `FileNameTemplate`。设置页里三项模板默认值对它一律无效，用户无从得知。
- **证据**：`App.CliCompress.cs:359-408` 无 `FileNameTemplate` 字段；同文件 `:168`（quick）与 `:283`（separate）都有传入，对照即知缺口在 combined 这一条路径。
- **为什么现在不修**：**缺决策**。合并模式（`CompressOutputMode.Manual` + 多源一个包）在 GUI 里靠 `CompressPathPlanner.ComputeSingleArchiveName` 拿模板，CLI 这条路径历史上是独立算名字的薄壳；直接接模板要决定「合并模式该用哪一档默认值」（`FileNameTemplateDialog` 是 GUI 对话框的默认值，CLI 从没打开过对话框），属于产品口径而不是顺手补一行。
- **复评条件**：① 用户反馈「CLI 合并压缩的名字不受模板控制」；② 或决定「CLI 三入口各自读哪一档模板默认值」（可与 `FileNameTemplateQuick` / `Separate` 补齐成三档）时。
- **关联**：`.omo/plans/已完成/filename-template.md` 的「留白」段；`docs/MAINTENANCE.md §9`。

## KI-020 `{ext}` 对目录源渲染成空串

- **发现**：2026-11-14（复查时确认，计划「留白」第 2 条）
- **现象**：模板里的 `{ext}` 只对文件源有意义：`src/MantisZip.Core/Utils/FileNameTemplate.cs:301-310 GetPrimaryExtension` 对目录源返回空串（`LooksLikeDirectory` 分支直接 `return string.Empty`）。于是 `{parent}_{name}{ext}` 这类模板压缩目录时后半段凭空消失，用户以为写错了占位符。
- **证据**：`FileNameTemplate.cs:301-310`；帮助文案 `Compress_FileNameTemplate_Token_Ext`（三语）只写「源的原始扩展名（含点）」，没说明目录源为空；2026-11-14 已在帮助「规则」段补一句提示（文案层缓解，行为未改）。
- **为什么现在不修**：**缺决策**。目录本身没有扩展名，可选项都各有副作用（保持空串 / 退化成格式扩展名 / 退化成目录名），且改动会影响 `{name:auto}` 与逐项压缩的重名判定；等有真实需求再定口径。
- **复评条件**：① 用户反馈「目录源模板命名撞名 / 占位符消失」；② 或决定目录源 `{ext}` 的语义时。
- **关联**：`.omo/plans/已完成/filename-template.md` 的「留白」段；`docs/MAINTENANCE.md §9`。

## KI-021 模板帮助的示例固定写 `.zip`

- **发现**：2026-11-14（复查时确认，计划「留白」第 3 条）
- **现象**：`Compress_FileNameTemplate_Markdown`（三语）的四条示例全部以 `.zip` 结尾（`report_2026-11-11.zip`、`report_0001.zip` 等），但扩展名实际由格式决定：默认格式切到 `.7z` / `.tar.gz` 时，示例与真实产物不符。
- **证据**：`src/MantisZip.UI.Avalonia/Localization/strings.zh-CN.json` 的 `Compress_FileNameTemplate_Markdown`；`CompressPathPlanner.GetFormatExtension` 按 `DefaultFormat` 拼扩展名。
- **为什么现在不修**：**成本超阈值**。Markdown 是**静态文案**，无法引用运行时格式；要做到「示例跟随当前格式」得把帮助正文改成代码生成（占位符表已在 `Placeholders` 单一事实源，但示例句是自然语言），收益不抵复杂度。当前文案已写明「扩展名由格式自动补」，读者不会真的写 `.zip`。
- **复评条件**：① 有用户对示例扩展名提出疑问；② 或下次整体重写模板帮助文案时（可与 KI-019 / KI-020 一并复评）。
- **关联**：`.omo/plans/已完成/filename-template.md` 的「留白」段；`docs/MAINTENANCE.md §9`。

## KI-022 两个入口的初始解压目录仍是「父目录\包名」

- **发现**：2026-11-13（讨论 `smart-extract-root-mode` 的落点统一时）
- **现象**：本轮把解压设置对话框的默认落点从 `父目录\包名` 改成 `父目录`（配合根策略默认值改成「智能加根」），但**另外两个入口仍在显式拼 `父目录\包名`**，三处默认落点分裂：
  - `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Extract.cs:165` — `var defaultDest = Path.Combine(parentDir, Path.GetFileNameWithoutExtension(CurrentArchivePath));`（右键「解压选中项到…」→ 传给 `ShowExtractEntryPicker`）
  - `src/MantisZip.UI.Avalonia/Services/DragDropService.cs:84` — `var initialPath = Path.Combine(parentDir, Path.GetFileNameWithoutExtension(_archivePath));`（拖拽兜底 → `ExtractSettingsWindow.ShowWithPresetSelectionAsync`）
  - 对照：`src/MantisZip.UI.Avalonia/ViewModels/ExtractSettingsViewModel.cs:385` 的构造器默认值（本轮已改）
- **证据**：上述两处 `Path.Combine(parentDir, Path.GetFileNameWithoutExtension(...))` 均把包名塞进 dest；而对话框本轮改成 `parentDir` 后由根策略（`SmartWrap`）负责那一层。三个入口走的是同一个 `ExtractSettingsWindow`，只是前两者用 `initialDestination` 覆盖了构造器默认值，于是同一个包从右键/拖拽进来会解到两层、从菜单进来会解到一层。
- **为什么当时不修**：**等计划**。用户明确要求「另外两个入口先不要改，我另有计划」（2026-11-13），本轮只记录不改。
- **复评条件**：用户那份针对这两个入口的计划落地时；或再次统一解压落点语义（改 `ExtractSettingsWindow.ShowWithPresetSelectionAsync` 的 `initialDestination` 语义）时。
- **关联**：`.omo/plans/已完成/smart-extract-root-mode.md`；`docs/progress-avalonia-detail.md` 2026-11-13「智能解压加根/去根与落点统一」条目。
- **修复**（2026-11-24，随「删掉解压窗重复路径框」一并落地）：两处都改成**直接传父目录**——`MainWindowViewModel.Extract.cs` 的 `var defaultDest = parentDir;`、`DragDropService.cs` 的 `var initialPath = parentDir;`，与对话框构造器默认值、智能解压档位三者同源；包名那一层统一由 `RootMode`（默认 `SmartWrap`）负责。复发绊线：`tests/MantisZip.UI.Avalonia.Tests/ExtractDefaultDestWiringTests.cs`（5 例，源码文本级守卫：禁止两处再出现 `Path.Combine(parentDir, Path.GetFileNameWithoutExtension(...))` 形态，并断言注释里保留 KI-022 说明；已做红绿验证 —— 把 `initialPath` 改回拼接后立刻 2 例失败）。
- **状态**：✅ 已修复（2026-11-24）

## KI-023 `.mht/.mhtml` 预览的天花板是 Chromium 的 MHTML 实现

- **发现**：2026-11-12（评估 issue #79 的 `.mht` 诉求，用样本 `TestPreview/Test_MHT.zip` 实测）
- **现象**：`file://` 直接导航 `.mht` 在 Edge / WebView2 下能渲染（本机样本 9.5 MB、`From: <Saved by Blink>`、85 段 multipart/related、42 个 css part，渲染完整）。但 Chromium 的 MHTML 支持面很窄：**只有 Blink 自己存的才基本可靠**；IE / 老工具存的 MHT 常白屏，重载后**脚本不执行、表单被禁用**，且部分 `Content-Transfer-Encoding` 不支持。也就是说「我们做完了，某些用户的 MHT 仍然打不开」。
- **证据**：① 本机 headless Edge 渲染样本成功（`file:///…/Test_MHT.mht` → 整页正常，与去 `crossorigin` 的 `.htm` 渲染几乎一致）；② 上游文档与官方回复：[textslashplain: MHTML in Chromium](https://textslashplain.com/2022/02/09/mhtml-in-chromium/) 列出「No Script / Disabled Forms / Resources May not load / Encodings」四条限制；[WebView2Feedback #4309](https://github.com/MicrosoftEdge/WebView2Feedback/issues/4309) 官方明确 `.mht` 仅在**直接导航本地文件**时渲染，经 `SetVirtualHostNameToFolderMapping` 会变成下载（by design）。
- **为什么现在不修**：**等上游**。这是 Chromium 的能力边界，不是我们的实现缺陷；我们能做的最优解（保留 `.mht` 后缀 + `file://` 直导航 + 不注入 CSP meta）已经写在 `.omo/plans/未开始/html-mht-chm-preview.md` §3.2，做完就到顶了。
- **复评条件**：Chromium 放宽 MHTML 兼容性（跟踪 [chromium MHTML issue 列表](https://bugs.chromium.org/p/chromium/issues/list?q=summary%3AMHTML) 中「第三方 MHT 白屏」类条目是否关闭）；或用户提供具体打不开的样本、且我们能确认是本题而非实现 bug。
- **关联**：`.omo/plans/未开始/html-mht-chm-preview.md`（B 档设计）；issue #79。

## KI-024 `test_encoding/` 下 37 个构建产物被 git 跟踪

- **发现**：2026-12-03（用户问「git 里现在的文件有用吗」，清理 `*.lscache` 时顺带发现）
- **现象**：`.gitignore` 第 2-3 行已有 `bin/` 与 `obj/`，但那两条规则是后加的 —— 加之前已经入库的文件不会自动失效。`git ls-files` 仍有 37 个构建产物被跟踪，全部集中在 `test_encoding/`：6 个 `bin/Debug/net9.0/`（`ICSharpCode.SharpZipLib.dll`、`test.dll`、`test.exe`、`test.pdb`、`test.deps.json`、`test.runtimeconfig.json` + `apphost.exe`）+ 31 个 `obj/`（MSBuild 中间产物、`project.assets.json`、`nuget` 三件套），合计约 0.6MB。该目录只有 `Program.cs`（4458B）与 `test.csproj`（306B）两个源文件是真正需要的。
- **证据**：`git ls-files | Where-Object { $_ -match '(^|/)(bin|obj)/' }` 返回 37 条；`git log --format="%h %an %ad %s" -- "*.lscache"` 同源，都是 `.gitignore` 规则成型前的存量。
- **为什么现在不修**：**缺决策 + 成本超阈值**。本次诉求只是「把两个 `.lscache` 弄掉」，顺手改 37 个文件的跟踪状态会把一个「两行改动」的提交变成「40 个文件删除」的提交，review 成本与回滚粒度都不划算；而且 `test_encoding/` 是编码调试工具、不参与产品构建，留着不影响任何东西。
- **复评条件**：① 下次清理仓库存量误入库产物时，与本条合并成一次 `git rm --cached` 提交；② 有人报告 clone 体积异常、或 `git status` 又出现「莫名改动」时。
- **关联**：`docs/progress-avalonia-detail.md` 的「v0.5.9 (2026-12-03) 构建：`*.lscache` 停止入库」条目。

## KI-025 进度窗列表档 5 张可点过滤卡在压缩流程下恒显示「出错 0」「已覆盖 0」

- **发现**：2026-12-04（实施 `compress-archive-outcome-cards.md` 时顺带核实）
- **现象**：列表档的「✅已完成 / ⏭跳过 / ❌出错 / 🔄已覆盖 / 🗂全部」五张可点过滤卡**全都没有 `IsVisible` 绑定**，任何流程下都显示。但压缩流程下「出错」「已覆盖」两个条目级计数器永远是 0（压缩侧没有逐条目 `Failed` 上报；`RecordOverwritten` 只存在于解压路径）⇒ 用户看到两张点进去永远是空列表的卡。同一天完整档已经改成「按流程能力静态显隐」（`ShowFailedConflictCard` / `ShowOverwrittenConflictCard` 均为 `!IsCompressFlow`），列表档没跟上。
- **证据**：`src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml:1135-1224` 的 `ListCardsPanel` 里前四张可点卡无 `IsVisible` 属性；对照同文件 `:1049/1061` 的完整档两卡都绑了显隐属性。真机 862 宽压缩批处理截图（`C:\Users\Admin\AppData\Local\Temp\proto-shot\arccards\fix3-860\08-862x725.png`）里，完整档已无「出错 / 已覆盖」，列表档仍显示。
- **为什么现在不修**：**缺决策**。两个方向各有代价：①列表档压缩流程也隐藏这两张 —— 少两个过滤入口，但「跳过」过滤仍然有用；②完整档也显示 0 —— 与刚建立的「按能力显隐」口径自相矛盾。用户在 2026-12-04 的计划讨论里明确把这条列为「范围外」，未拍板。
- **复评条件**：① 用户对上述两个方向之一拍板时；② 压缩侧将来真的有了逐条目 `Failed` / `Overwritten` 上报（那时两卡就该恒显示）；③ 有用户反馈「列表档点出错卡是空的」时。
- **关联**：`.omo/plans/已完成/compress-archive-outcome-cards.md` §七「范围外」；`docs/PROGRESS.md` 2026-12-04 条目。

## KI-027 列表档批处理终态「全部」条数与实际行数随机不一致（3 / 6 / 30 都出现过）

- **发现**：2026-12-04（进度窗并卡真机取证时，同一脚本连跑三次得到三种结果）
- **现象**：862 宽列表档、5 个源目录各 6 个文件的批量压缩跑完，「全部」过滤卡显示 **3**（只 3 行）、**6**（6 行）或 **30**（30 行，滚动可见）三种值随机出现；「已完成」卡随之变成 3 / 6 / 30。
- **证据**：`src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs` 的 `ListAllCountText => _entryItems.Count`；`ClearEntryItems()` 在 `SetCurrentBatchItem()` 切档时被调用（清空全部条目行），而播种走 `src/MantisZip.UI.Avalonia/Services/CompressFlow.cs` 的 `TrySeedEntryItemsInBackground`（后台 `Task`，一次性播全部 30 条）。**两者是两条独立的异步消息**：播种晚于最后一次切档 ⇒ 30 条全留；播种早于切档 ⇒ 被清到只剩当前档案的 6 条；清空发生在播种中途 ⇒ 剩 3 条。
- **为什么现在不修**：列表档逐条目行在批处理下的语义本身没有定论（应该显示「当前档案的条目」还是「全部档案的条目」），这是产品决策不只是竞态；而且修法要么让播种按档案分片、要么取消切档清空，两者都会改到 presenter 与批处理行的时序，属于 v0.5.15 `compress-job-queue.md` 的范畴。
- **复评条件**：① `compress-job-queue.md` 开工时；② 有用户把「全部 N」当成「压缩包数」来报障时（可提前单独修）。
- **关联**：`.omo/plans/未开始/compress-job-queue.md`；`docs/PROGRESS.md` 2026-12-04 条目；KI-025（列表档过滤卡压缩流程恒 0，同属列表档口径问题）。

## KI-028 预览用 HTML 临时文件写死系统 TEMP，便携模式下仍污染 `%TEMP%\MantisZip\Preview`

- **发现**：2026-12-14（实施 `core-temp-root-injectable.md` 时核实 Core 侧 11 处落点，顺带扫到 UI 侧同一缺口）
- **现象**：便携模式（exe 旁 `Portable.txt` → `Data/`）下 Core 层临时文件已全部改走 `TempPaths`（落在 `Data/Temp`），但 WebView 预览用的 HTML 文件仍写死 `Path.GetTempPath()` ⇒ 便携模式跑过预览之后，系统 `%TEMP%\MantisZip\Preview` 里会留下 `preview_<guid>.html`，「便携 = 不污染系统」在预览路径上仍不成立。
- **证据**：`src/MantisZip.UI.Avalonia/ViewModels/PreviewViewModel.cs:1044` 与 `:3333` 都是 `Path.Combine(Path.GetTempPath(), "MantisZip", "Preview", $"preview_{Guid.NewGuid():N}.html")`；同属预览链路、早已走 `AppSettings.GetTempDir()` 的对照点有两处 —— `src/MantisZip.UI.Avalonia/Services/PreviewService.cs:826` 的 `GetPreviewTempDir()` 与 `src/MantisZip.UI.Avalonia/ViewModels/SettingsWindowViewModel.cs:2780`。
- **为什么现在不修**：**用户定的范围就是 Core 层**。`core-temp-root-injectable.md` 的验收口径是「Core 层 10 处 + 空间预检」，UI 层预览这两处在计划评审时明确列为范围外；非便携模式下两者取值与 `AppSettings.GetTempDir()` 完全相同，只有便携模式下才表现为缺口，因此不影响当前发布判据。
- **复评条件**：① 便携模式真机验收时（与 `core-temp-root-injectable.md` 留白①同一次动作）确认 `%TEMP%\MantisZip\Preview` 仍在被写入；② 有用户报告「便携版用过预览后系统 TEMP 里留下 MantisZip 目录」时。
- **关联**：`.omo/plans/已完成/core-temp-root-injectable.md` §实施结果「未做（明确留白）」第 ② 条；`docs/progress-avalonia-detail.md` 的 `v0.5.10 (2026-12-14) Core 临时目录根可注入` 条目。

## KI-029 RAR4 归档注释不支持（7z.dll 不解析 CMT 块）

- **发现**：2026-12-23（实施 issue #85 `archive-comment-anytime-viewer.md` 时核实 `ArchiveCommentReader` 的 RAR 注释读取路径）
- **现象**：RAR4 格式的注释（老版 WinRAR 注释对话框写入、存于归档头 CMT 块）在 `ArchiveCommentReader` 中返回 null，左侧目录树「注释」节点不出现；RAR4 SFX 同样读不到。
- **证据**：`src/MantisZip.Core/Utils/ArchiveCommentReader.cs` 的 RAR 注释读取依赖 SharpSevenZip / 7z.dll 的 `ArchiveProperties`（`kpidComment`），而 7z.dll 只解析 RAR5 归档注释、不解析 RAR4 CMT 块（计划 §一 / §六 已记录）。
- **为什么现在不修**：**等上游**。解析 RAR4 CMT 块需要引入额外 RAR 解析库或自写 CMT 头扫描，超出 issue #85 范围；计划评审已明确列为「不做」。
- **复评条件**：① 换用能解析 RAR4 CMT 块的解析库，或上游 7-Zip / SharpSevenZip 支持 RAR4 注释属性时；② 有用户提供 RAR4 带注释样本并要求支持时。
- **关联**：`.omo/plans/已完成/archive-comment-anytime-viewer.md` §六；issue #85。

## KI-030 旧式 `runSFXWizard` / `7zS.sfx` 自解压安装包的配置不在覆盖层，读不到配置文本

- **发现**：2026-12-23（实施 issue #85 的 7z SFX 覆盖层配置兜底时确认定界与位置边界）
- **现象**：部分 7z 自解压安装包（旧式 `runSFXWizard` 向导包、`7zS.sfx` 安装模块）的配置放在归档内 `setup config` 流而非 PE 覆盖层 `;!@Install@!UTF-8!` 段（或位于 SFX 模块资源段），本计划只扫覆盖层与尾窗，`SfxConfigReader` 返回 null，目录树不出现「注释」节点。
- **证据**：`src/MantisZip.Core/Utils/SfxConfigReader.cs` 仅在 `SfxProbe.TryGetOverlayStart` 之后的覆盖层前向窗口与文件尾窗内按 `;!@Install@!UTF-8!` … `!@InstallEnd@!` 定界提取；`setup config` 流需像 7z 引擎那样解包读取内部特殊流。
- **为什么现在不修**：**成本超阈值**。为读安装脚本流引入「以 7z 流方式打开自解压包并枚举特殊流」的通道，复杂度和出错面明显大于收益；issue #85 样本属于标准覆盖层配置，已被 `SfxConfigReader` 覆盖。
- **复评条件**：收到用户报告「某 7z 安装包型 SFX 仍读不到配置文本」并提供可复现样本时。
- **关联**：`.omo/plans/已完成/archive-comment-anytime-viewer.md` §六；`src/MantisZip.Core/Utils/SfxConfigReader.cs`。

## KI-031 加密文件名 RAR5 未在首屏输入密码时，事后补输密码不会重读归档注释

- **发现**：2026-12-23（实施 issue #85 注释节点首屏读取与密码重试链路核对时确认）
- **现象**：RAR5 若开启「加密文件名」，打开包时未输入密码会导致 `ArchiveCommentReader.ReadComment` 返回 null ⇒ `_archiveComment` 为 null、目录树不生成「注释」节点；之后用户在预览/解压密码提示中补输正确密码进入包内，注释不会自动重读，「注释」节点仍不出现（重新打开包并先输对密码则正常）。
- **证据**：`src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs` 中 `_archiveComment` 只在 `LoadArchiveAsync` 流程与 ZIP `EditComment` 保存时赋值；密码重试成功回调（`PasswordEntered` 后重新预览条目）只刷新条目预览，不重走注释读取与 `RefreshCommentTreeNode`。
- **为什么现在不修**：**成本超阈值**。密码重试入口分散（首屏列目录重试、条目预览密码框、解压密码框），在每条重试成功路径补注释重读要先统一「已确认密码」来源；触发条件窄（需文件名加密的 RAR5 + 首次跳过密码 + 事后补输），重新打开包即可绕过。
- **复评条件**：① 出现「加密 RAR5 输对密码后注释入口仍不出现」的用户反馈时；② 后续把密码重试统一收口、接入注释重读时。
- **关联**：`.omo/plans/已完成/archive-comment-anytime-viewer.md` §六。

## KI-032 拖入 Arke 只认当前活动窗格，拖到非活动窗格也解压到活动窗格

- **发现**：2026-12-29（真机只读验证 Arke 0.15.2 双栏与 Integration API 时确认）
- **现象**：MantisZip 拖入 Arke 窗口时，目标目录只能取 Arke 当前活动窗格的文件夹；拖到非活动窗格（左/右另一侧）仍会解压到活动窗格，与鼠标落点不一致。
- **证据**：Arke 官方 Integration API v1 的 `state` 只返回窗口/标签/窗格的 `active` 标记、`beside` 与 `location`，没有窗格屏幕矩形、分隔线位置或光标命中查询；本机实测 Arke 主窗口 `529244` 枚举子窗口数为 0（GPUI 单 HWND 自绘），无法复用 Directory Opus 的 `dopus.filedisplaycontainer` 子窗口矩形命中；计划 `.omo/plans/未开始/external-file-manager-target-adapters.md` §Arke 按用户 2026-12-29 决策明确「只认当前活动窗格」。
- **为什么现在不修**：**等上游**。Arke 未提供窗格几何/光标命中接口；同时用户 2026-12-29 明确选择降级为「只认活动窗格」，不采用窗口左右半宽/分隔线猜测（会静默解压到错误目录）。
- **复评条件**：① Arke Integration API v1 新增窗格屏幕矩形或光标命中字段/命令时（官方保证只增不删，可直接评估接入）；② 用户要求必须支持拖到非活动窗格、否则视为缺陷时重新评估。
- **关联**：`.omo/plans/未开始/external-file-manager-target-adapters.md` §Arke「已知限制」与修订记录；`docs/PLAN.md` 当前排期/v0.5.11 后续任务/B 档表行/进行中表行。

## 档案区（已修 / 不会修）
> 修掉或决定放弃的条目移到这里，**保留 commit 或理由**。不要删行 —— 下次撞到同一个栈，靠这里判断「上次怎么处理的」。

| 编号 | 标题 | 结局 | commit / 理由 | 关闭日期 |
|---|---|---|---|---|
| **KI-003** | 24 项 SkiaSharp 4.x CS0618 deprecation | 已修复：`96417c6c` 清空 24 项（`SKPathBuilder` / `SKSamplingOptions` / `Bitmap.Save`） | `fix: 修复编译警告 (CS0618, CS8602, MVVMTK0034)` | 2026-09-27 |
| **KI-008** | 断网时「关于 → 更新」页签把检查失败显示成「已是最新版本」 | 已修复：三态契约 + UI 分支 + 红绿验证的回归测试 | `fix(core,avalonia): 更新检查区分「无更新 / 失败」三态` | 2026-10-28 |
| **KI-017** | 分卷包 / SFX 的格式身份被扩展名直判成 Zip（预览、双击打开、缩略图全报 `Failed to locate the Zip Header`） | 已修复：`ArchiveEngineFactory.ResolveReaderFormat` 作为「有效格式」唯一入口，`ArchiveFormatHelper.GetFormat` 委派它；分卷解析成 SevenZip 后同步用 `IsCurrentVolumeSet` 拦住增删条目；守卫 `formatidentity` 防复发 | `fix(core,avalonia): 分卷/SFX 格式身份统一走 ResolveReaderFormat` | 2026-11-05 |
| **KI-022** | 「解压选中项到…」与「拖拽兜底」两个入口的初始目录仍是 `父目录\包名`，与对话框改后的「父目录」不一致（同一个包从右键/拖拽进来解两层、从菜单进来解一层） | 已修复：两处改传父目录（`var defaultDest = parentDir;` / `var initialPath = parentDir;`），包名那层统一交给 `RootMode`（默认 `SmartWrap`）；新增 `ExtractDefaultDestWiringTests` 源码守卫防复发 | `refactor(avalonia): 解压窗去掉重复路径框，面包屑可建目录，KI-022 落点统一` | 2026-11-24 |
| KI-026 | 压缩批处理完成态「📦压缩包」数字可能停在 `N-1/M` | 已修 | `FreezeCompletion()` 里批处理终态直接收敛到 `M/M`（末帧进度与切项回调是两条消息，后者有 `_finalElapsed != null` 早退守卫，迟到回调被丢弃） | 2026-12-04 |
