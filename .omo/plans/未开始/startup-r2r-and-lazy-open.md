# 启动性能二期：选择性 ReadyToRun + 打开压缩包懒加载（issue #99）

> **状态**: 📋 待实施 | **创建日期**: 2026-12-25 | **优先级**: P0（用户直报 issue #99，指定下一版本执行）
> **排期**: **v0.5.12**（2026-12-25 用户拍板：v0.5.11 已基本完成、即将进入调试；本计划占 v0.5.12，原 v0.5.12 及以后阶段依次顺延一位）
> **预估工时**: 约 24–36h（含测试、真机验证与文档；进度紧时可按 §六裁剪 5b/5c）
> **分支**: 产品代码落 `alpha`（开工前与用户确认）；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **来源**: [issue #99](https://github.com/mantis3d/MantisZip/issues/99) + 2026-12-24 启动/打开路径黑盒拆解、发布探针交错 A/B、Core 目录统计基准（临时探针与产物均已清理，未改产品代码）
> **开工前版本号（规则 2）**: 当前 `AppConstants.Version = 0.5.11`；本阶段开工时由用户确认后按 Version bump checklist 六处升到 `0.5.12`
> **关联计划**: [r2r-app-assembly.md](../已完成/r2r-app-assembly.md)（一期仅应用集 R2R）、[startup-ui-lazy-loading.md](../已完成/startup-ui-lazy-loading.md)、[startup-preview-defer.md](../已完成/startup-preview-defer.md)、[startup-appsettings-cache.md](../已完成/startup-appsettings-cache.md)、[startup-native-splash.md](../已完成/startup-native-splash.md)、[thumbnail-list-cache-virtualization.md](thumbnail-list-cache-virtualization.md)（真虚拟化是后续独立计划，不在本期）

---

## TL;DR

issue #99 反馈双击压缩包要等 1–2s。实测问题不在一处：

1. **R2R 范围过窄**：`MantisZip.UI.Avalonia.csproj` 当前把所有非主程序集都排除在 ReadyToRun 外，Avalonia、SharpCompress 等每次启动/首次打开都在重新 JIT。改为**选择性 R2R**（只排除重型且不在启动/打开首屏路径的包）预计是单项最大收益。
2. **打开压缩包路径重复做重活**：`ArchiveService` 先为全部条目建模型并加载图标，随后列表重建时再取图标；默认“详情”布局仍加载 256px 大图标；`PreviewPanel` 同步创建；`LoadArchiveOnStartup` 还有固定 100ms 延迟。
3. **Avalonia 初始化前有 110–130ms 同步开销**：`AppSettings.Load()` 首次反序列化 82–102ms（文件读取仅 4–5ms），`LocalizationManager` 静态初始化再花约 25–30ms（其中语言元数据 22–28ms）。splash 只需要语言/主题两项，不需要先等完整设置模型和全量语言元数据。
4. **Splash 与前台激活**：`NativeSplash.Hook` 在 `Opened` 中同步 `EnsureForeground`，实测卡 UI 线程 80–130ms；splash 在 `Opened` 就隐藏，早于压缩包内容真正渲染，留下空窗/加载遮罩观感。
5. **大包扩展性**：目录统计在每次 `PopulateEntries`（含切目录、每次过滤输入）都全量重算；5 万项、5 层目录时单次 54ms/27.5MB，整棵目录树同步建还要 42ms/16MB。

本期按 **R2R → 设置/本地化预热 → 打开路径懒加载 → splash/非关键项后移 → 大包目录统计/目录树/Entries 惰性** 实施。每项独立可回退；**不改视觉、不改功能语义；本轮不改版本号（到阶段开工时按规则 2 再升）**。

---

## 一、实测基线与分级结论

> 测量环境：Windows 10 19045 / 16 逻辑核 / .NET 10 / Release publish win-x64 / 暖文件缓存。均为当前 alpha 分支同版本对比；诊断探针打点会让绝对值略大于无探针运行，**只用于同轮相对比较**。`qa_test.zip` 为 1.7KB、14 项。

### 1.1 端到端交错 A/B（中位数，n=6；从进程启动到页面/归档真正渲染出帧）

| 发布配置 | 无参启动 | `--open-dispatch qa_test.zip` | 发布目录大小 |
|---|---:|---:|---:|
| 当前 app-only R2R（基线） | 1.83s | 2.69s | 196.2MB |
| **选择性 R2R（本计划 Task 1）** | **1.21s** | **1.76s** | **214.9MB（+18.7MB）** |
| 全量 R2R（不采用） | 1.17s | 1.69s | 330.7MB（+134.5MB） |

**结论**：选择性 R2R 拿到全量约九成收益，体积只增 18.7MB；全量 R2R 比选择性只快 30–70ms，却多 116MB，不划算。基线中 `App.Initialize` 在应用集 R2R 下仍需约 80–100ms，选择性 R2R 后 ~45–50ms；首次打开压缩包时 Avalonia DataGrid/SharpCompress 的 JIT 是拉大“无参 vs 打开”差距的主因之一。

### 1.2 关键阶段耗时（选择性 R2R 临时代码打点，单次典型样本）

| 阶段 / 动作 | 实测 | 归属 |
|---|---:|---|
| `AppSettings.Load()` 首次反序列化 | 82–102ms（读文件 4–5ms） | 启动前同步，Task 2 |
| `LocalizationManager` 语言元数据 + 字符串 | 22–28ms + 2–3ms | 启动前同步，Task 2 |
| Avalonia Win32/ANGLE 平台初始化 | 300–350ms | 框架固定成本；**本期不换渲染后端** |
| `EnsureForeground`（`Opened` 同步） | 80–130ms | Task 4 |
| Shell 首启/自愈/COM 检查 + `LifetimeDiagnostics.Install` | 约 14–25ms × 2 段 | Task 4 |
| 打开包：列条目（14 项 ZIP） | 37–81ms | 引擎/SharpCompress，Task 1 受益 |
| 打开包：`ArchiveService` 全量小图标 | 62–83ms | 重复劳动，Task 3 |
| 打开包：`PopulateEntries`（含列表大图标） | 78–96ms | 大图标可懒加载，Task 3 |
| 打开包：`ArchiveContentView` + `PreviewPanel` | 104–140ms（预览 ctor 38–49ms） | Task 3 |
| 打开包：最终首帧渲染尾部 | 152–190ms | 渲染/布局，主要靠 Task 1 降 JIT |

### 1.3 大包 Core 微基准（纯 Core，不含 UI 与图标）

| 数据集 | `ComputeDirectoryStats` | 分配 | `ArchiveTreeBuilder.BuildTree` | 分配 | 当前目录取条目 |
|---|---:|---:|---:|---:|---:|
| 15 项 / 3 目录 | 0.01ms | 3KB | 0.01ms | 4KB | ~0ms |
| 10,400 项 / 3 层 | 6.0ms | 3.1MB | 3.4ms | 1.7MB | 0.56ms |
| 52,000 项 / 5 层 | **54.4ms** | **27.5MB** | **42.2ms** | **16.0MB** | 3.67ms |

**结论**：
- 小包上把目录统计挪后没有可见收益（0.01ms）；它绝不能替代图标/内容区/预览的懒加载。
- 大包上目录统计 **每次切目录都重复算**（筛选栏收起时数据源就是 `_allRawItems`，与 `CurrentFolder` 无关），缓存 + 后台回填能省掉重复 54ms；整棵目录树和 `Entries` 逐条填充也应在后台或按需做。

---

## 二、根因与实施约束

1. **R2R 契约**：`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj` 的 `ExcludeNonAppAssembliesFromReadyToRun` 在 `_PrepareForReadyToRunCompilation` 前填充 `PublishReadyToRunExclude`，按**文件名**匹配（`%(FullPath)` 无效）。新排除表必须保持“随依赖自动读取、文件名匹配”，不写死路径。
2. **两套条目模型不能混用**：`ArchiveService` 返回的 `ArchiveItemModel` 集合仅作为历史/测试兼容（主窗口实际绑定 `CurrentEntries`，由 `PopulateEntries` 从 `_allRawItems` 重建）。懒加载/缓存不能改变 `CurrentEntries` 的数据语义，也不能改坏公开的 `vm.Entries` 测试契约（见 `NameEncodingToolbarTests`）。
3. **目录统计的正确性边界**：
   - 统计基于**过滤后的数据源**；换包、F5 刷新、过滤条件/筛选栏显隐变化会使缓存失效；**切换目录不失效**。
   - 后台结果必须带 archive/filter 代次，回来时若代次不符或页面已换包则丢弃；回调在 UI 线程应用到仍存在的目录模型。
   - 目录排序依赖 `Size/CompressedSize/RatioSort/LastModified`：统计回填后必须重排（或统计完成前暂缓对应排序），否则出现错序；`ComputeProgressBarRatios()` 也要在统计回填后重算，避免数据条长度失真。
4. **大图标与线程**：`Win32IconProvider` 通过 Shell 提取图标并转 Avalonia `Bitmap`。在未验证其线程安全前，**不把 Win32 Shell 图标调用随意丢进线程池**；只做“无需时完全不调用 + 布局需要时首帧后再取”。若后续要并行取图标，先做真机与关闭/切换包竞态验证。
5. **Splash 前台行为**：此前修过“主窗口被既有窗口遮住”（`EnsureForeground` + `Hide` 的由来）。任何拆分/延后必须保证：从资源管理器/桌面双击，或从已有前台窗口启动时，主窗口最终可见且在前台、不抢焦点到错误窗口、splash 不悬置。
6. **测试/启动计时纪律**：`StartupTimer` 的现有 `Win.FirstFrame` 口径不能破坏；打开包新增指标必须另起 mark/section，否则会把“空窗口第一帧”误当“归档内容已可见”。测试不得读写真实 `%LOCALAPPDATA%\MantisZip` 设置/最近文件（规则 24）。

---

## 三、范围与非目标

### 本期做

- 选择性 R2R 发布配置（framework-dependent + self-contained 两条发布路径都验证）；
- 启动前设置/本地化的轻量 bootstrap + 后台预热（splash 不等完整反序列化）；
- 打开压缩包首屏：图标去重/延后大图标、`PreviewPanel` 延后、去掉固定 100ms 延迟；
- splash 首帧后再 `EnsureForeground` + 隐藏；Shell/Lifetime 非关键项后移；
- 大包目录统计版本化缓存 + 后台回填；目录树构建索引化 + 后台（尾部可裁）；`Entries` 兼容集合按需物化；
- 对应单元测试、`StartupTimer`/`tools/measure-startup.ps1` 口径扩展、A/B 与小包/大包真机冒烟。

### 明确不做

- 切换 Win32 渲染后端（`software` / `software-redir` / `Wgl` / Vulkan）——独立风险项，后续单独立项；本期不改 `UsePlatformDetect` 渲染模式；
- 常驻进程/托盘预加载、单文件/ClickOnce 启动器、NativeAOT/Trim、全量 R2R；
- 自包含体积优化（仍留在 B 档独立计划）；
- 新 UI 功能、列/卡片新增字段、真实 VirtualizingPanel（属 `thumbnail-list-cache-virtualization` 后续）；
- 新增本地化文案（若能避免；必要的占位符只用既有符号/既有 key）。

---

## 四、任务拆分

> 约定：每个 Task 完成后运行对应 `pwsh -File scripts\verify-repo.ps1 -Task build/test/check`；提交仅在用户要求时进行，提交前按规则 3 更新进度文档。任何 A/B 都用**同机、交错、多轮中位数**，不以单次运行下结论。

### Task 0：先把“归档可见”纳入可测口径（0.5–1h）

**Files**
- Modify: `src/MantisZip.UI.Avalonia/Services/StartupTimer.cs`
- Modify: `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs`
- Modify: `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs`
- Modify: `tools/measure-startup.ps1`
- Test: `tests/MantisZip.UI.Avalonia.Tests/StartupTimerTests.cs`

**Steps**
- [ ] 在启动 trace 增加独立 mark：`Open.LoadStart`、`Open.Listed`、`Open.EntriesReady`、`Open.ContentReady`、`Win.ArchiveFirstFrame`；不改现有 `Win.FirstFrame` 名称与顺序。
- [ ] `StartupTimer` 支持“第二个 flush 原因”（幂等按 reason 去重；写 `<out>/startup-trace.log` 的独立段落），在归档内容首次 Render 回调后 `Flush("archive-first-frame")`；无参路径仍只有 `first-frame` 段，保持 `measure-startup.ps1` 旧口径兼容。
- [ ] `tools/measure-startup.ps1` 增加 `-OpenPath <zip>`（启动参数 `--open-dispatch <zip>`）与 `ArchiveReady` 指标：从进程启动到 `Win.ArchiveFirstFrame` 的墙钟；读 `startup-trace.log` 时按本次新增的最后一个完整 section 取样本。
- [ ] 测试：`StartupTimer` 新增 mark/第二个 flush reason 的幂等与日志格式；无参/打开两条路径的 `flush` 不互相覆盖。
- [ ] 预期：旧命令 `measure-startup.ps1 -ExePath ... -Runs N` 仍输出原表头；新 `-OpenPath qa_test.zip` 能打印 `ArchiveReady`。

### Task 1：选择性 ReadyToRun（3–5h，单项最大收益）

**Files**
- Modify: `src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj:133-143`
- Review: `.github/workflows/release.yml:56-74`（已传 `PublishReadyToRun=true`，无需改数值）

**Steps**
- [ ] 将 `ExcludeNonAppAssembliesFromReadyToRun` 从“全部非应用集排除”改为**排除表**：只把启动/打开首屏不用的重型第三方包与非 Windows 后端加入 `PublishReadyToRunExclude`。最低集合（已在诊断构建验证）：
  - `SixLabors.ImageSharp.dll`、`SixLabors.Fonts.dll`
  - `DocumentFormat.OpenXml.dll`、`DocumentFormat.OpenXml.Framework.dll`、`ClosedXML.dll`、`ClosedXML.Parser.dll`、`ExcelNumberFormat.dll`
  - `Svg*.dll`（含 `Svg.Custom/Model/SceneGraph/Skia/Animation`）
  - `UglyToad.PdfPig*.dll`
  - `Markdig.dll`、`ReverseMarkdown.dll`、`HtmlAgilityPack.dll`
  - `Microsoft.Data.Sqlite.dll`、`SQLitePCLRaw*.dll`
  - `HarfBuzzSharp.dll`、`RBush.dll`
  - `Tmds.DBus.Protocol.dll`；非 Windows/非首屏 Avalonia 后端 `Avalonia.FreeDesktop*.dll`、`Avalonia.X11.dll`、`Avalonia.Native.dll`、`Avalonia.Vulkan.dll`、`Avalonia.DesignerSupport.dll`、`Avalonia.Dialogs.dll`、`Avalonia.Controls.WebView.dll`、`Avalonia.Remote.Protocol.dll`、`Avalonia.Win32.Automation.dll`
- [ ] 其余程序集（含 `Avalonia.Base/Controls/Controls.DataGrid/Controls.ColorPicker/Themes.Fluent/Win32/Skia/OpenGL/Markup*/HarfBuzz/...`、`SharpCompress`、`SharpSevenZip`、`SkiaSharp`、`CommunityToolkit.Mvvm`、`MantisZip.*`）保持默认 R2R；继续用 `@(ReferenceCopyLocalPaths)` 派生或集中维护文件名表，不写绝对路径。
- [ ] 同时发布 framework-dependent 与 self-contained、Release、`-p:PublishReadyToRun=true`，确认两条路径都生效；检查 `Avalonia.Base.dll`、`SharpCompress.dll` 明显大于 IL 原大小，`SixLabors.ImageSharp.dll` 保持 ~2.6MB（未 R2R）。
- [ ] 发布目录差分核对（framework-dependent）：基线 app-only ≈196MB，选择性 R2R 目标 ≤225MB（实测 214.9MB，+18.7MB；禁止退化成全量 330MB）。
- [ ] 验证命令与期望：
  - `dotnet publish src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj -c Release -r win-x64 --output .buildout\ab-selective-fd -p:PublishReadyToRun=true`
  - `dotnet publish src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj -c Release -r win-x64 --self-contained --output .buildout\ab-selective-sc -p:PublishReadyToRun=true`
  - 仅检查产物大小与启动（`.buildout` 已 gitignore，产物不入库）。
- [ ] 交错 A/B（6–10 轮，基线与新配置的 manifest 同源）：门控 **`--open-dispatch qa_test.zip` 的 ArchiveReady 中位下降 ≥500ms 或 ≥25%**；**无参启动中位下降 ≥300ms 或 ≥20%**；任一不达则复核排除表（不直接改渲染后端）。
- [ ] 冒烟：无参启动、`--open qa_test.zip`、`--open-dispatch qa_test.zip`、7z/RAR 各开一次、正常退出后无残留进程。

### Task 2：设置与本地化的启动前预热（4–6h）

**Files**
- Modify: `src/MantisZip.UI.Avalonia/Models/AppSettings.cs:613-735`（新增轻量 bootstrap 读取；完整 `Load/LoadCore` 保持唯一事实源）
- Modify: `src/MantisZip.UI.Avalonia/Program.cs:23-31`
- Modify: `src/MantisZip.UI.Avalonia/Services/LocalizationManager.cs:61-160`
- Modify: `src/MantisZip.UI.Avalonia/App.axaml.cs:106-150`
- Test: `tests/MantisZip.UI.Avalonia.Tests/AppSettingsBootstrapTests.cs`（新建）
- Test: `tests/MantisZip.UI.Avalonia.Tests/LocalizationManagerLazyTests.cs`（新建）

**Steps**
- [ ] 新增 `AppSettings.LoadBootstrap()`（internal，返回最小 `BootstrapSettings { Language, Theme }`）：只读取 `settings.json` 的语言/主题两个字段（`JsonDocument` 或极小 source-gen 类型），**不创建/缓存完整 `AppSettings`、不跑迁移、不做损坏文件改名**；文件缺失/读失败时返回默认（`Language="zh"`、`Theme="System"`），完整 `AppSettings.Load()` 仍在后续按原逻辑处理损坏/回滚/迁移。
- [ ] `Program.cs` 在 splash 前只调用 `LoadBootstrap()` 取语言/主题，不等完整设置；随后立即 `var settingsWarmup = Task.Run(AppSettings.Load)`，让 82–102ms 反序列化与 Avalonia 平台初始化并行；`App` 需要完整设置时（`OnFrameworkInitializationCompleted` 开头）等待该任务结果（`GetAwaiter().GetResult()` 仅在后台已完成/少量阻塞时使用，异常回落到正常 `Load()` 逻辑并记录）。
- [ ] `LocalizationManager` 静态构造不再读盘；`CurrentLanguage`/`T` 保持现有 API 语义并在首次需要时同步/等待加载；`AvailableLanguages` 首次访问才加载 `languages.json`（设置页才用）。新增 `InitializeFor(string code)`/`StartWarmup(code)` 供 `Program` 用后台线程预热当前语言，splash 文案从极小的启动文案来源取（3 语少量 key，放小资源或既有 `strings` 的轻量查找，不硬编码用户文案）。
- [ ] 测试：bootstrap 正常/缺文件/损坏 JSON/字段缺失；损坏文件不被 bootstrap 改名，之后完整 `Load()` 仍走既有隔离/回滚；`LocalizationManager` 切换三语、`T`、`AvailableLanguages` 仍正确；三语 key 校验不变。
- [ ] 门控：`Program.Main → NativeSplash.Show` 的同步段在启动探针中由 ~100–150ms 降到 **≤50ms**，且 `OnFrameworkInitializationCompleted` 开始的设置/语言均已就绪；不出现首帧文字为空/语言错误；首次启动（无 settings.json）与损坏 settings 回归通过。

### Task 3：打开压缩包路径懒加载（8–12h）

**Files**
- Modify: `src/MantisZip.UI.Avalonia/Services/ArchiveService.cs:99-113`
- Modify: `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Navigation.cs:130-222`
- Modify: `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:561-578, 1120-1169, 1635-1644`
- Modify: `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:1110-1135`（布局切换入口，补大图标加载钩子）
- Test: `tests/MantisZip.UI.Avalonia.Tests/StartupOpenLazyTests.cs`（新建，或扩展现有 `MainArchiveContentLazyLoadTests.cs`）

**Steps**
- [ ] `ArchiveService.LoadArchiveAsync` 删除对所有条目的图标加载循环（保留 `ArchiveItemModel` 兼容集合；图标统一由列表渲染链负责）；确认没有其它调用方依赖 `ArchiveService` 返回图标。
- [ ] `PopulateEntries` 中：
  - 默认详情布局只解析/设置 16px 文件与目录图标（`GetFileIcon`/`GetFolderIcon`），**不再调用 `GetLargeFileIcon`/`GetLargeFolderIcon`**；
  - 布局为 `Tile`/`Content` 时，首次列表先出，再用可测试的 `EnsureLargeIconsForCurrentEntries()` 在首帧之后（Render 后 Background 或 `DispatcherTimer.RunOnce`）补齐 `LargeIconSource`；`OnLayoutModeChanged` 切到需要大图标的布局时也调用同一入口（幂等、可按版本丢弃旧任务）；
  - 若当前是详情布局则 `LargeIconSource` 保持 `null`，卡片模型的 `ShowSmallIcon` 行为覆盖测试确认。
- [ ] `EnsureArchiveContent()` 不再同步 `EnsurePreviewPanel()`：列表壳仍立即创建，`PreviewPanel` 在 `IsArchiveLoaded` 后首帧/空闲时由 `PrefetchPreviewPanel` 幂等创建；保留 `vm.PreviewPanelNeeded` 兜底（用户立即点选文件时同步创建，不丢失预览）。`EnsurePreviewPanel()` 失败清理半成品的行为保持。
- [ ] `LoadArchiveOnStartup` 去掉 `Task.Delay(100)`：在 `MainWindow` 构造完成且 `DataContext` 就绪后立即发起 `vm.LoadArchiveAsync(path)`（`async void` 保留异常保护，不改变调用签名）；确认 `IsLoading` 遮罩与窗口显示时序（允许后台列条与窗口首帧重叠）。
- [ ] 测试：
  - 详情模式下 `CurrentEntries` 的目录/文件 `LargeIconSource` 不为非空（用测试 loader 注入或确认未调用大图标路径）；切换到 Tile 后 `EnsureLargeIconsForCurrentEntries` 被调用且结果能回填当前模型，旧列表快照不会被回填（代次测试）；
  - `EnsureArchiveContent` 后 `PreviewPanelHost.Content` 仍为空，触发 `PreviewPanelNeeded` 后只创建一次；`MainArchiveContentLazyLoadTests` 原有 4 条保持通过；
  - `LoadArchiveOnStartup` 不再含固定延迟（源码守卫/行为等价测试：小包在 headless 立即进入加载流程）。
- [ ] 门控（相对 Task 1 产物，14 项 `qa_test.zip`、`--open-dispatch`）：ArchiveReady 中位再降 **≥150ms**；列表首帧/预览/图标三组手动冒烟无错位、无空白闪烁、详情/平铺/内容三布局图标正确。

### Task 4：Splash 首帧与启动非关键项后移（4–6h）

**Files**
- Modify: `src/MantisZip.UI.Avalonia/Services/NativeSplash.cs:98-147`
- Modify: `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:584-594`（首帧信号）
- Modify: `src/MantisZip.UI.Avalonia/App.axaml.cs:176-245`（Shell 首启与 Lifetime 诊断）
- Modify: `src/MantisZip.UI.Avalonia/Services/LifetimeDiagnostics.cs`（首写/定时器延后，钩子保留）
- Test: `tests/MantisZip.UI.Avalonia.Tests/StartupTimerTests.cs`（补充首帧/归档首帧 mark）；手工冒烟记录

**Steps**
- [ ] `NativeSplash` 不再在 `Opened` 中同步 `EnsureForeground`：`Opened` 只记录主窗已创建；首帧（无参用 `Win.FirstFrame`、有归档用 `Win.ArchiveFirstFrame`）完成后再在 `DispatcherPriority.Background` 中 `EnsureForeground(window)` 然后 `Hide()`；若首帧回调异常/未触发，保留短时兜底（例如 3s）避免 splash 永不关闭；保留 `MinShowMs` 与幂等。
- [ ] `App.OnFrameworkInitializationCompleted`：`ShellIntegration` 的首启安装、`SelfHealAssociations(AppSettings.Load())`、`CheckComStatus()` 整体投递到首帧后的 Background 任务（失败仍只写 `DebugLog`，不阻塞 UI、不改变注册表契约）；`LifetimeDiagnostics.Install` 的异常钩子保留同步注册，初始日志写入与 2s 定时器延后到首帧后（或 Install 整体后移，但必须先保证未处理异常钩子不丢）。
- [ ] 手工验收清单（真机 Windows 10/11 至少各一次）：
  - 无参启动：splash 出现 → 主窗首帧后 splash 关闭；主窗在 Explorer/既有窗口之上不被遮挡，任务栏/焦点正确；
  - `--open-dispatch qa_test.zip`：splash 保持到归档内容首帧，不出现“splash 先消失、空窗等待”；
  - 从最大化前台窗口触发、从桌面/运行框触发各一次；
  - 无参/打开/退出后进程不残留，Shell 首启/自愈、lifecycle.log 仍正常写入。
- [ ] 门控：`Opened` 阶段无 `EnsureForeground` 同步阻塞；A/B 的 `Win.Opened → Win.FirstFrame/ArchiveFirstFrame` 墙钟下降 **≥60ms**；手工清单全部通过。

### Task 5：大包目录统计缓存、目录树与兼容集合惰性（5–8h，尾部可裁）

**Files**
- Create: `src/MantisZip.UI.Avalonia/Services/DirectoryStatsCache.cs`（纯调度/版本缓存，无 UI 依赖）
- Modify: `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Navigation.cs:130-227, 302-348`
- Modify: `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:874-880, 1805-1869, 1920-1960`
- Modify: `src/MantisZip.Core/Services/ArchiveTreeBuilder.cs:103-147`
- Test: `tests/MantisZip.Tests/DirectoryStatsCacheTests.cs`（或放 UI 测试，取决于依赖）
- Test: `tests/MantisZip.Tests/ArchiveTreeBuilderTests.cs`（新建；现有 `ArchiveTreeBuilderIconTests.cs` 保持通过）

**Steps（5a 必须；5b/5c 进度紧时可退回下期并登记 KNOWN_ISSUES/PLAN 备注）**
- [ ] **5a 统计缓存/后台**：
  - `DirectoryStatsCache` 以 `(归档快照引用/递增版本, 过滤条件快照版本)` 为键缓存 `Dictionary<string, DirStats>`；同一归档 + 同上过滤结果在切目录/前进后退时复用；换包/F5/过滤条件变化即失效并取消旧任务。
  - `PopulateEntries` 不再同步调用 `ArchiveEntryLister.ComputeDirectoryStats`；先出列表（目录行暂用原始 0/空值或前一份有效缓存），在后台算完后回 UI 线程只填充当前仍存在的目录模型；旧代次结果丢弃。
  - 统计回填后：若当前排序依赖目录大小/压缩大小/比率/日期，重新触发排序（`EntriesRefreshed`/视图排序入口）；若 `ShowProgressBars` 为真，`ComputeProgressBarRatios` 在回填后重算一次；无目录统计需求/无目录时行为不变。
  - 测试：缓存命中跨目录不重算；换包/过滤版本期间迟到的后台结果被丢弃；统计回填后目录的大小/压缩大小/最新日期与现实现完全相等；排序与数据条在回填后一致。
- [ ] **5b 目录树**：
  - `ArchiveTreeBuilder.AddFolderNode` 用同层 `Dictionary<string, FolderNode>`（或全路径索引）替代 `nodes.FirstOrDefault`，避免兄弟目录多时 O(n²)；保持现有树结构、节点顺序与 `FolderTreeRoot.IsExpanded` 语义，补 2 个嵌套/兄弟顺序测试。
  - `LoadArchiveAsync` 不等待整树：先把 `_allRawItems` 交给 `PopulateEntries` 展示根目录（`CurrentFolder=""` 路径），目录树 `BuildTree` 用快照在后台建；完成且归档代次未变时在 UI 线程替换 `FolderTreeRoot` 并选中当前目录节点（不重复触发第二条列表重建）。切包/关包取消旧任务；未完成时导航只依赖文件夹路径逻辑仍可用（或明确首帧后才允许树导航）。
  - 测试：构建结果与旧实现逐节点一致；后台树迟到/换包丢弃；`FolderTreeRoot` 就绪后选中路径正确。
- [ ] **5c `Entries` 兼容集合**：
  - `MainWindowViewModel.Entries` 改为按需物化的兼容视图（首次 `get` 时由当前 `_allRawItems` 构建，归档变化清空/失效）；`LoadArchiveAsync` 不再逐条 `Entries.Add`，`ClearArchiveInternal` 同步失效。保留 `vm.Entries` 可枚举/`Contains` 与现有测试契约；`ArchiveService` 的模型数组可保留兼容，不强行改公共结果类型。
  - 测试：小包加载后首次访问 `vm.Entries` 仍包含全部条目与 `NameEncodingToolbarTests` 通过；正常打开路径（不访问 `Entries`）不做逐条 Add（可用内部计数断言）。
- [ ] 基准验收（生成 5 万项临时 ZIP/条目集，不入库）：
  - 5a + 5b 后，首屏文件列表不再等待目录统计/整树；后台完成后的最终数值与旧实现一致；
  - Core 基准仍记录：`ComputeDirectoryStats` 52k ≤60ms（后台执行）、`BuildTree` 52k ≤50ms（后台执行，索引优化后应低于原 42ms 或至少不退化）；
  - 小包（14 项）上 A/B 无回退（差异在噪声内）。

### Task 6：回归、A/B、文档与归档（2–4h）

**Files**
- Modify: `docs/PROGRESS.md`、`docs/progress-avalonia-detail.md`（仅当本轮实施/提交时按规则 3）
- Modify: `docs/PLAN.md`（阶段完成时移到 `已完成`/更新索引；按规则 1）
- Modify: `docs/ARCHITECTURE.md`（仅记录新增缓存/后台树/预热契约，保持面文档时效性）
- Review: `RELEASE_NOTES.md` 范围先与用户确认（规则 18），未确认不写

**Steps**
- [ ] 全量验证：
  - `pwsh -File scripts\verify-repo.ps1 -Task check`
  - `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia`
  - `pwsh -File scripts\verify-repo.ps1 -Task test -Target tests`
  - `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests`
- [ ] 发布验证：framework-dependent 与 self-contained 各 publish 一次；用 `tools/measure-startup.ps1` 做基线（app-only）/选择性 R2R/最终版交错 A/B，至少 n=6；记录无参 `TOTAL`/`Win.FirstFrame`、`--open-dispatch` `ArchiveReady` 与发布目录大小。
- [ ] 功能冒烟：小包打开/切目录/切三种布局/选择预览/筛选/排序（至少按名称、大小、修改时间各一次）；大包（5 万项临时包）打开/切目录/树展开/快速输入过滤无卡死、无错序、数值正确；损坏包/加密包错误路径保持原样。
- [ ] 验收门槛（相对当前 app-only R2R 基线，同机同轮）：
  - `--open-dispatch qa_test.zip` 的 `ArchiveReady` 中位 **≤1.5s**（实测目标区间 ~1.3–1.5s；基线 2.69s）；
  - 无参启动 `Win.FirstFrame` / TOTAL 中位 **≤1.0–1.1s**（基线 1.83s）；
  - 选择性 R2R 发布目录大小 **≤225MB**（framework-dependent）；
  - 单测/UI 测全绿；`AppSettings`/本地化三语/损坏设置/首次启动回归通过；无新增构建警告。
- [ ] 若实际不达门槛：先在 Task 1–5 中定位是哪一段没有兑现（看 `Open.Listed/EntriesReady/ContentReady/ArchiveFirstFrame` 与前后台任务时间），不靠改渲染后端掩盖，不写虚假结论。
- [ ] 完成后把计划移入 `.omo/plans/已完成/`，同步 `docs/PLAN.md`/`docs/PROGRESS.md`/细节文档；`RELEASE_NOTES.md` 按规则 18 与用户确认后再写（绝不擅自写入）。

---

## 五、风险与回退

| 风险 | 预防 / 回退 |
|---|---|
| 选择性 R2R 漏掉首屏需要的程序集，特定 win-x64 环境/自包含失效 | 两条发布路径都验证；A/B 走 `--open-dispatch`；若程序集加载异常，把对应程序集从排除表移除即恢复，保留 git 可回退的 csproj 单文件改动 |
| 后台预热 settings/本地化在首次启动、损坏 settings 或线程竞态下导致语言/主题错 | bootstrap 只读两项且失败回落默认；完整 `Load()` 仍是唯一写缓存/迁移/回滚入口；`AppSettingsBootstrapTests` 覆盖损坏文件；Localization 初次加载与 `CurrentCulture` 使用同锁/同入口 |
| 图标不加载/大图标异步回填到旧列表 | 仅详情不取大图标；Tile/Content 首次仍按既有同步语义可回退；代次校验防旧结果回填；无位图时不改变占位列宽 |
| 预览面板延后导致用户立刻点文件时没有面板 | 保留 `PreviewPanelNeeded` 同步兜底；首帧后 Background 主动补建；无面板时占位 host 已在 |
| splash 延后/前台激活回归导致主窗被旧窗口遮挡 | 保留 `EnsureForeground` 原逻辑但挪到首帧后；设 3s 兜底关闭；Win10/Win11 + Explorer/桌面/前台最大化窗口真机清单；不通过就回退 Task 4 独立提交 |
| 目录统计后台回填造成排序错乱/数据条错误/旧结果串包 | 版本化缓存、UI 线程回填、回填后重排与重算 ratios；每个版本失效点都有测试；5a 可单独回退到同步（保留缓存仍减少重复） |
| 目录树后台化引入导航空窗/选中错位 | 5b 为可裁剪尾部；先落索引优化与测试；若时序无法稳定，退回同步建树（代价仅大包 42ms）并登记计划备注 |

---

## 六、需要与用户确认的讨论点（开工前）

1. **范围裁剪**：Task 0–4 是确定的启动/打开首屏收益；Task 5b（目录树后台化）与 5c（`Entries` 惰性）为可裁剪尾部。建议先全做，若工时超支先砍 5b/5c，不砍 Task 1/2/3。
2. **目录行回填观感**：大包首帧后目录大小/日期短暂显示原始值/空值，后台回填后刷新并保持排序正确；是否接受这种短暂回填，还是宁可在目录列显示占位符（需定符号/样式）？默认按“先显示列表、回填数值”实施。
3. **Splash 隐藏时机**：按本计划改为“归档/主窗真正首帧后再隐藏”，会比今天多保留 splash 一小段时间（消除空白等待），但感知上更连贯；如果更希望 splash 尽早消失而接受遮罩，请明确，Task 4 可调整为“首帧前只隐藏、不阻塞前台”。
4. **渲染后端**：本期明确不换 `UsePlatformDetect`/ANGLE（软件渲染省启动但影响运行时预览/滚动）；若后续想做，建议另立计划并做全程 UI 性能验证，不并入本阶段。
5. **版本号**：当前仍是 `0.5.11`（v0.5.11 在调试），本轮只写计划不改版本号；到 v0.5.12 正式开工时再按规则 2 六处升版本号。
