# 拖出给第三方文件管理器：标准虚拟文件 + 悬停切换区 / Virtual file drag-out

> **状态**: 📋 待实施 | **创建日期**: 2026-12-08 | **优先级**: P1（v0.5.13）
> **预估工时**: **约 41-64h**（实现清单 13 项逐项加总；含测试与文档，码时口径与 `docs/PLAN.md` 阶段标题一致）
> **分支**: 产品代码落 `alpha`；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **前置**: [drag-drop-direct-extract.md](../进行中/drag-drop-direct-extract.md) 的 Task 7（主从式多投放区）必须先落地。**两者不能并行 —— 争的不是排期，是同一处代码的同一个决定**（三条硬理由与顺序判据见 §4.5.4）
> **决策来源**: 2026-12-08 用户逐项拍板 + 2026-12-09 切换方式改为悬停切换区（见 §十）；悬停切换区已由三轮真机探针验证（§1.5）
> **上游需求**: [issue #97](https://github.com/mantis3d/MantisZip/issues/97)（OneCommander 双栏收不到）；本计划**不直接应用**该 issue 附带的补丁，只作参考（用户拍板「只参考，自己重写」）

---

## TL;DR

今天从压缩包里往外拖，`IDataObject` **只提供一条私有字符串格式**（压缩包路径）。Explorer / 桌面 / 通用文件对话框能收，是因为它们看到私有格式后由**我们自己的覆盖层**拦截、由我们自己解压；而 OneCommander、Double Commander 这类第三方双栏管理器认的是标准格式，于是「拖过去松手 → 光标变禁止 → 什么都不发生」。

本计划做四件事：

1. **补上标准虚拟文件格式**：同一个 `IDataObject` 额外提供 `FileGroupDescriptorW`（文件组描述符）+ `FileContents`（按 `lindex` 逐个供流的虚拟文件）。目标程序于是把这次拖拽当成**真实的文件拖拽**，自己决定落在哪个面板、自己写盘。源端**不落临时文件**。
2. **加一个「谁执行」的切换**：拖拽期间主窗口上常显**两个悬停切换区**（`由 MantisZip 解压` / `交给目标程序`），不松手滑进哪个、停住 150ms 就切到哪个，滑出去继续拖到真实落点再松手。默认 = **我们自己解压**（与今天一致）；不碰切换区就感受不到任何变化。Hallmark：切换键方案（Ctrl / 空格 / Alt / 右键 / 中键 / Tab / Fn）逐条排查后被悬停区取代 —— Alt 被 Windows 占用（Alt+拖拽 = 创建快捷方式，Explorer 在 Alt 下**根本不请求** `FileGroupDescriptorW`/`FileContents`，最终 `NONE(0)` 不落盘），右键/中键与 OLE 的「取消」语义冲突（`CustomOleDragDrop.cs:170-177` 正靠它们实现取消），空格需要未验证的键盘焦点前提；且修饰键没有「边沿」语义、`QueryContinueDrag` 只在鼠标移动时回调。**悬停区是唯一不依赖键盘、不需要新 P/Invoke、且带可见反馈的**（§1.5 已用三轮探针实测通过）。
3. **覆盖层多一种形态**：给「目标自己执行」加**蓝区**（整窗一层淡蓝 + 一行说明），与既有的金色 / 绿色 / 红色三色区分开。蓝区的触发条件是**我们的决策 + 目标的 `dwEffect` 确认**，不是单独的 `dwEffect`（否则 Explorer 悬停时也报 `COPY`，会误显示成蓝区）。
4. **一个设置项**：认不出落点窗口时怎么办 —— `交给目标程序`（默认，走虚拟文件） / `回退到选择目录`（今天的弹窗行为）。

**明确不做**：临时落盘再走 `CF_HDROP` 的退路、跨进程队列合并、`WebResourceRequested` 式的网络层拦截、第三方程序的私有接口适配、虚拟文件的写入侧（我们是只读源）。

---

## 一、背景

### 1.1 问题来源

2026-12-08 用户在 issue #97 的语境下提出：**从 MantisZip 拖条目到 OneCommander 的某一栏，松手没反应**。这正是「点了没反应」级失信 —— 用户看到的是标准拖拽手势、标准光标，最后什么都没发生，也不知道为什么。

### 1.2 实测证据（2026-12-08，本机 Win10 22H2 19045，探针已删除）

> 取证方式：临时探针程序（`scripts/probe-dragdrop.ps1`，**未入库、已删除**）实现一份可控的 `IDataObject`，按模式切换携带的格式，用合成输入驱动真实拖拽，读取目标程序的 `QueryGetData`/`GetData` 调用序列与最终 `dwEffect`，再核对磁盘落盘。

**Explorer**（`CabinetWClass`，落点 `DirectUIHWND`）：

| 模式 | 携带格式 | 最终 effect | 实际落盘 |
|---|---|---|---|
| `virtual` | 纯虚拟文件，**无 CF_HDROP** | `COPY(1)` | ✅ 3 个，字节完全一致 |
| `both` | 私有格式 + 虚拟文件 | `COPY(1)` | ✅ 3 个 |
| `all` | 私有 + 虚拟 + CF_HDROP | `COPY(1)` | ✅ 3 个（逐个请求 `lindex`，不走 CF_HDROP） |
| `hdrop` | 只有真实 CF_HDROP | `MOVE(2)` | ✅ 1 个 |
| `custom` | 只有私有格式（**= 今天的实现**） | `NONE(0)` | ❌ 0 个 |

**Total Commander**（`TTOTAL_CMD`，落点 `LCLListBox`）：

| 模式 | 最终 effect | 实际落盘 |
|---|---|---|
| `virtual` | `COPY(1)` | ✅ 3 个，内容正确 |
| `both` | `COPY(1)` | ✅ 3 个 |
| `custom` | `NONE(0)` | ❌ 0 个 |

**结论**：虚拟文件方案成立 —— 两个第三方接收端都能在**不做临时解压、不提供 `CF_HDROP`** 的前提下接收并正确落盘，多文件也正确。私有格式那一档两者都是 `NONE(0)`。

### 1.3 修饰键实测（决定「不能用哪个键」）

同一份虚拟文件、同一个落点：

| 按键 | 最终 effect | 落盘 | 判定 |
|---|---|---|---|
| 不按 | `COPY(1)` | 3 个 | 默认路径 |
| `Ctrl` | `COPY(1)` | 3 个 | ✅ 可用 |
| `Shift` | `MOVE(2)` | 3 个 | ⚠️ 可用但语义是「移动」，我们没有可移动的源 |
| `Alt` | `NONE(0)` | **0 个** | ❌ **被 Windows 占用** |

Alt 不可用的机制已查明：Windows 的惯例是 **Alt+拖拽 = 创建快捷方式**，而快捷方式必须指向一个真实路径；虚拟文件没有真实路径，Explorer 于是直接放弃整个拖拽。证据是 Drop 阶段的 `GetData` 序列 —— Alt 场景下 **完全没有** `FileGroupDescriptorW` 与 `FileContents` 请求，只问了 `cf=50087/49574/50094/49573` 这几个内部 Shell 格式。这是系统预设，不是实现缺陷，无法争取。

> 这一节只证明「哪些键在接收端不改语义」；**切换方式最终不是修饰键**，见 §1.5。

### 1.4 过程中修掉的四个探针 bug（都会原样复发，必须写进实现要求）

| # | 坑 | 现象 | 正确做法 |
|---|---|---|---|
| 1 | `tymed` 是**位掩码**，不能按等号判断 | Explorer 在 Drop 阶段传 `tymed=13`（`HGLOBAL\|ISTREAM\|ISTORAGE`），`== TYMED_HGLOBAL` 把内容请求回成 `DV_E_FORMATETC` ⇒ 「文件收下了但内容空」 | 用 `(tymed & TYMED_HGLOBAL) != 0` |
| 2 | `dwAspect` 也是**位掩码** | 目标常传 `3`（`CONTENT\|THUMBNAIL`） | 用 `(dwAspect & DVASPECT_CONTENT) != 0`（现有私有格式那半已经在用 `&`，虚拟文件那半不要退化成 `==`） |
| 3 | `FileContents` 用自定义 `IStream` 时，同一时序下会被读成**全 0** | 文件长度对、内容全 0 —— 极易误判成「写成功了」 | 要么用 `HGLOBAL` 交付，要么严格按 vtable 索引实现 `IStream`（见 §4.3） |
| 4 | `IStream` vtable 索引：`Read=3` / `Write=4` | 索引写成 4 时「校验」实际在**覆盖数据**再比对 | 用 `[PreserveSig]` + `ComImport` 精确声明，不要手搓 vtable |

---

## 二、已确认的产品定义（2026-12-08 用户逐项拍板；2026-12-09 切换方式改判）

| 项 | 决定 | 说明 |
|---|---|---|
| 排期 | **v0.5.13 单独一阶段** | 不与 v0.5.12 的 Task 7 一次做完；网页预览顺延 v0.5.16、队列 v0.5.15、债务 v0.5.17。**2026-12-25 再顺延**：新增 v0.5.12「启动性能二期」阶段（issue #99，插在拖拽收尾之后），本阶段自 v0.5.12 顺延为 v0.5.13 |
| 切换方式 | **悬停切换区**（2026-12-09 取代 Ctrl） | 拖拽期间常显两个矩形 → 滑进哪个、停 150ms 就切到哪个 → 滑出去继续拖。**不依赖键盘焦点、不需要新 P/Invoke、唯一带可见反馈**。探针已验证（§1.5）。Ctrl 保留为可选加速器（§4.5.2），两者都做时优先级固定为「按着 Ctrl 时以 Ctrl 为准，松开回到悬停区选的档位」 |
| 默认档位 | 我们自己解压（与今天完全一致） | 悬停区常显但**不主动去碰就永远不会切换**；档位不碰就是默认值，手感零变化 |
| 作用范围 | **「程度一」：默认不统一** | 设置只决定「没认出落点窗口时怎么办」；Explorer 等认得的窗口**永远默认我们自己解压**，切到「交给目标」才反过来 |
| 格式范围 | **先只 ZIP / 7z** | RAR / tar / gz 等留后续；遇到不支持的格式走「回退到选择目录」并给出原因。**注意补丁的范围比这更宽**：它的 `CopyEntryToStream` 分派了 `ArchiveFormat.Zip` / `GZip` / `Tar`（含「裸 gz」特判）三支，其余全落 `SevenZipExtractorFactory`（`src/MantisZip.Core/Abstractions/ArchiveEngine.cs:348-356` 的六种格式里 RAR / ISO 也走这支），所以不是「只覆盖 ZIP / 7z」 |
| 补丁 | **只参考，自己重写** | issue #97 的 `virtual-drag.patch` 是 10 文件统一差异，可读且**在本仓当前 `plans` 与 `origin/alpha` 上都能干净 `git apply`**（2026-12-09 实测，`strings.*.json` 三处 hunk 各偏移 19-21 行）；仍不套用，因为它的交互模型是「目标 `Copy` 就结束、没有悬停切换区与蓝区」，套上去等于把 §四、§5 的决策全部推翻重写 |
| 蓝区形态 | 受判定 B 限制：**整窗一层淡蓝，不画「文件区边界」** | 实测 Explorer 与 TC 内部**都只采到 1 个区域** |

### 1.5 悬停切换区实测（2026-12-09，三轮独立探针）

> 取证方式：仓库外独立 WinForms 探针（`%TEMP%\dragprobe\`，**未入库**），用真实 `DoDragDrop` 进入 OLE 模态循环，覆层用 GDI `UpdateLayeredWindow` 绘制，后台线程按固定间隔 `GetCursorPos` 做命中判定，`SendInput` 合成真实鼠标轨迹驱动全套场景。结论全部来自日志实测值，非推算。

**A. 机制可行性（全部通过）**

| 断言 | 实测结果 |
|---|---|
| OLE 模态拖拽期间后台线程仍被调度 | ✅ 轮询中位 **46-47ms**（请求 30ms），最大间隔 **48-55ms**；`MaxGap` 从未超过 100ms |
| 从区外进入并停留 → 切换 | ✅ 停留 **186-188ms** 时触发（阈值 150ms），预告高亮在 92-93ms 出现 |
| 快速穿越 → 不切换 | ✅ 计入 `PassThrough`，`Switch` 不变 |
| **起拖点就在区内 → 不得立刻切换** | ✅ `SawStartInside=True` 全程 `Switch=0`；只有在「移出后再从外侧进入 B」时才变 1 |

最后一条是**生产环境必然发生**的场景（文件列表就在我们窗口里，起拖第一帧光标必然在覆层覆盖范围内）。探针实测确认了正确写法：**首次采样只建立基线、不产生切换**，之后只认「从 `-1` 变为某个区」的**进入边沿**。

**B. 绘制成本（决定循环结构，本条推翻了原设计假设）**

| 覆层尺寸 | 平均 | 中位 | P90 | 最长 |
|---|---|---|---|---|
| 700×210（独立小窗 = 切换区建议形态） | **1ms** | 1ms | 1ms | 2ms |
| 1280×720 整窗 | 5ms | 6ms | 7ms | 9ms |
| 1400×900 整窗 | 7ms | 8ms | 9ms | 9ms |
| 1920×1080 整窗 | 13ms | 13ms | 14ms | 15ms |
| 2560×1440 整窗 | **25ms** | 25ms | 28ms | 29ms |

**原假设被推翻**：我此前认为「绘制慢到必须与命中判定解耦」，**错**。独立小窗形态（切换区实际形态）每帧只要 **1ms**，与 30ms 轮询共用一条循环完全够用。但 **1440p 整窗是 25ms/帧**，今天 `OverlayController` 的 `Thread.Sleep(100)`（`src/MantisZip.UI.Avalonia/Services/OverlayController.cs:111`）在 1440p 上每帧约 20% CPU 且呼吸动画只有 ~10fps。⇒ **不能**把悬停判定塞进现有整窗覆层的渲染循环。

**结论**：切换区用**独立小窗**（1ms/帧，可 30ms 刷新），不挂到整窗覆层上。整窗覆层保持今天的 100ms 节奏不动（本计划不改它的刷新率）。

**C. 定时器粒度（决定轮询间隔下限）**

| 请求 | 无 `timeBeginPeriod` | 有 `timeBeginPeriod(1)` |
|---|---|---|
| `Sleep(1)` | 中位 **15ms** | 中位 1ms |
| `Sleep(5)` / `Sleep(8)` | 中位 **15ms** | 中位 5ms / 8ms |
| `Sleep(16)` | 中位 30ms | 中位 16ms |
| `Sleep(30)` | 中位 31ms | 中位 30ms |

**默认粒度下 `Sleep(n<16)` 一律被抬到 15-16ms**（系统定时器默认 15.6ms）。要 30ms 稳定轮询，**两种写法都行**（请求 30ms 实测就是 31ms，误差 1ms 可忽略）—— 所以**不必**为了它调用 `timeBeginPeriod(1)`（那会把整机定时器精度抬到 1ms，影响耗电，且是进程级全局副作用）。轮询间隔定 **30ms**，`Sleep(30)` 的 1ms 偏差对 150ms 停留判定无影响（约 5 个采样点，见下行）。

150ms 停留窗内采样点数（`timeBeginPeriod(1)` 下）：轮询 8ms → 18 点；10ms → 15 点；16ms → 9 点；20ms → 7 点。按 30ms 轮询则约 **5 个采样点**，配合「进入即记时、不在则清零」的状态机足够稳定（三轮探针实测停留触发值稳定在 186-188ms，抖动 ≤2ms）。

---

## 三、现状锚点（`plans` HEAD `0371f088`，2026-12-08 核对）

### 3.1 拖出链路

- `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:40` — `private const string MantisZipDragFormatName = "MantisZipDragFormat";`（唯一的私有格式名）
- `src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs:399` — `StartFileDragAsync(...)`：拖出唯一入口，两处调用（DataGrid 与平铺/内容布局）收敛到它
- 同文件 `:423` `_isOwnDrag = true`；`:514` 调 `CustomOleDragDrop.PerformDragDrop(...)`；`:519` 判 `_dragCancelled`；`:524` `GetCursorPos` 后交给 `DragDropService`
- `src/MantisZip.UI.Avalonia/Services/CustomOleDragDrop.cs`：
  - `:23` `OleDragConstants`（已有 `TYMED_HGLOBAL` / `DVASPECT_CONTENT` / `DROPEFFECT_*` / `MK_*`）
  - `:87` `IOleDataObject`（`GetData` / `QueryGetData` / `EnumFormatEtc` 已声明）
  - `:142` `CustomDropSource`；`:159` `QueryContinueDrag`（现逻辑：Esc → CANCEL；三个鼠标键全松 → `DRAGDROP_S_DROP`）
  - `:194` `CustomEnumFormatEtc`（**当前只枚举一条格式**）
  - `:242` `CustomDataObject`（**只认一个 `cfFormat` + 一个字符串**，其余返回 `DV_E_FORMATETC`）
  - `:350` `CustomOleDragDrop.PerformDragDrop(...)`；`:387` 调 `NativeMethods.DoDragDrop`

### 3.2 落点检测

- `src/MantisZip.UI.Avalonia/Services/DropTargetDetector.cs:29` `DetectTargetDirectory()`
- 同文件 `:60` 认得的类名**只有四个**：`CabinetWClass` / `#32770` / `Progman` / `WorkerW`；其余一律 `(null, None)`
- `:80` `FindRecognizedAncestor(hWnd)` —— 向上走最多 10 层找上述四类

### 3.3 覆盖层

- `src/MantisZip.UI.Avalonia/Services/OverlayController.cs:58` `CurrentStatus`、`:64` `IsOverOwnWindow`、`:69` `Start()`、`:81` `Stop()`
- `:315` `OverlayRender(...)`：GDI 双缓冲画三色边框 + 文字 + 可选预览图；颜色与文字都由 `CurrentStatus` 分支决定
- `:169` 自己的窗口用 HWND 比较（`_mainHwnd == target`），不靠类名前缀

### 3.4 拖拽后执行

- `src/MantisZip.UI.Avalonia/Services/DragDropService.cs:44` `ExecuteAfterDropAsync(selectedItems, allItems, vm)` —— 内部**再调一次** `DetectTargetDirectory()`（`:52`），检测失败就弹解压设置窗（`:79-95`），成功则走 `ExtractFlow.RunSelectedItemsExtractionAsync(...)`

### 3.5 进度窗可复用的能力（已逐个核实存在）

`src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs`：`:427` `SetOperationNote` / `:444` `AutoCloseOrWaitAsync` / `:643` `InitBatchMode` / `:693` `FinalizeBatch` / `:699` `FailCurrentBatchItem` / `:774` `SeedEntries` / `:278` `PauseEvent` / `:357` `InitCancellation` / `:409` `SetErrorSummary`

### 3.6 Core 侧

- `src/MantisZip.Core/Utils/ArchiveEntryExtractor.cs:18`（类）、`:35` `ExtractEntryAsync`、`:248` `ExtractHeadAsync`、`:335` `ExtractEntryToMemoryAsync` —— **已有按条目取内容的通道，但没有「解码进调用方给的 Stream」这一档**（本计划要加）
- `src/MantisZip.Core/Utils/ExtractPathResolver.cs:48` `ResolveRelativePath(entryKey, currentFolder, preserveFullPath, stripRoot, addRoot)` —— **路径契约唯一事实源**，虚拟文件的相对路径必须走它，不得另写
- `src/MantisZip.Core/Utils/ZipEntryAccess.cs:38`、`SevenZipExtractorFactory`、`ArchiveEngine.ResolveReaderFormat`（`:733`）—— 已有

### 3.7 设置

- `src/MantisZip.UI.Avalonia/Models/AppSettings.cs:267` `public bool EnableDragExtract { get; set; } = true;`
- `src/MantisZip.UI.Avalonia/Views/SettingsWindow.axaml:703` 对应 CheckBox；VM 侧 `SettingsWindowViewModel.cs:1625`（载入）/`:2423`（回写）
- **注意**：`AppSettings.cs` 共 152 个属性，新增属性会被 `-Task guards` 的 `settingswiring` 检查「有无运行时消费者」，所以设置项必须**同一次提交内**接上消费者（规则 23）

---

## 四、方案

### 4.1 总体：一次拖拽，三种结局

```
按下条目 → StartFileDragAsync
  → 建快照：选区展开成扁平文件表 + 会话密码 + 编码 + preserveFullPath
  → 建 ArchiveVirtualFiles（能表示则带上 FileGroupDescriptorW / FileContents）
  → 开 DragModeZoneOverlay（独立小窗，常显；档位初值 = 我们执行）
  → CustomOleDragDrop.PerformDragDrop(..., files, 决策回调)
      ├─ 拖拽中：OverlayController 跟踪落点
      │    ├─ 档位 = 我们执行 → 主从式多投放区（v0.5.12 Task 7 形态）
      │    ├─ 档位 = 目标执行 + dwEffect≠NONE → 蓝区
      │    └─ 认不出 + 设置=回退选目录 → 中性提示「松手后询问目录」
      ├─ 拖拽中：DragModeZoneOverlay 按 30ms 轮询光标，维护档位
      │    └─ 首帧只记基线 → 进入边沿 → 停留 150ms → 落定档位（75ms 预告高亮）
      └─ QueryContinueDrag 松手瞬间：
           ├─ 档位 = 我们执行 → 返回 DRAGDROP_S_CANCEL（目标不接管），随后走 DragDropService（今天的行为）
           └─ 档位 = 目标执行 → 返回 DRAGDROP_S_DROP，目标自己去 GetData(FileContents)，进度窗显示交付进度
```

**关键**：`DRAGDROP_S_CANCEL` 在这里是「目标不要接管」的开关，**不是**「用户取消了拖拽」。这三条语义必须在代码里分开（今天的 `_dragCancelled` 只表达后者）。

**档位的唯一事实源**：`DragModeZoneStateMachine.CurrentMode`。覆层的三色分支、松手回调的返回值、蓝区是否显示，**全部读这一个值**，不得各自再判一次落点窗口（规则 20 的「单一契约」精神）。

### 4.2 Core：新增「解码进调用方 Stream」

`ArchiveEntryExtractor` 加一个方法（签名对齐现有族）：

```csharp
public static void CopyEntryToStream(string archivePath, string entryName, Stream destination,
    string? password, string? fileNameEncoding)
```

- ZIP：复用 `ZipEngine.OpenArchiveWithEncodingFallback` + `ZipEntryAccess.WriteTo`（与 `ExtractEntryAsync` 同一条路径，不新写解压逻辑）
- 7z：`SevenZipExtractorFactory.Create(archivePath, password).ExtractFile(index, destination)`
- **必须先校验条目字节数与 `FILEDESCRIPTORW` 里声明的大小一致** —— 不一致抛 `InvalidDataException`，由上层回报「包内条目损坏」。声明大小对但实际流短了，目标会得到一个被截断的文件却不报错，这是最坏结局
- 固实包（7z solid）：同一时刻只允许一个条目在解，串行化由 UI 侧保证（见 §4.4）；Core 不引入锁

### 4.3 UI：`ArchiveVirtualFiles`（新建 `Services/ArchiveVirtualFiles.cs`）

职责：把「选区快照」翻译成 OLE 能交付的虚拟文件集合。

**表示能力判定**（任一不满足 ⇒ `Available = false`，退回私有格式）：

| 条件 | 理由 |
|---|---|
| 格式是 `ZIP` 或 `SevenZip` | 用户拍板的格式范围 |
| 路径长度 < 260 且**无非法段** | 目标是 Explorer / TC，超过 `MAX_PATH` 或含 `CON`/`NUL`/`COM1` 这类保留名时目标写不出来 |
| 加密条目在会话里**已有密码** | 没有密码时 `FileContents` 只能在读取中途失败，不如提前退回 |
| 选区可展开（目录展开成其下的文件） | 展开后为空 ⇒ 没有可交付的内容 |
| 展开后条目数落在预算内（见 §4.3.1） | 描述符必须整块一次性分配，超过 20000 条时目标端承受不了 |
| `ExtractPathResolver.ResolveRelativePath(...)` 不抛 | 路径契约只有这一个出口 |

**路径**：`ResolveRelativePath(entryKey, currentFolder, preserveFullPath)` —— 与预览树、实际解压**同一个函数**，保证「拖出去的结构 = 预览树里看到的结构」。

**`FILEDESCRIPTORW`**（每个 **592 字节**，前面 4 字节是 count）：

- `dwFlags`：`FD_ATTRIBUTES`(4) 恒置；目录再加 `FD_ATTRIBUTES` 值 `FILE_ATTRIBUTE_DIRECTORY`(0x10)；文件 `FILE_ATTRIBUTE_NORMAL`(0x80)；有大小则 `FD_FILESIZE`(0x40)；有修改时间则 `FD_WRITESTIME`(0x20)
- **目录条目必须先于其子项出现在描述符数组里**，否则部分接收端会先写文件再建目录而失败
- 大小字段是 **两个 32 位**（高/低），不是 64 位
- 名字用 **UTF-16**，`cFileName` 是 `MAX_PATH` 宽

**`FileContents` 的交付方式：优先 HGLOBAL，超过 64 MB 走 IStream**

| 方式 | 适用 | 取舍 |
|---|---|---|
| `TYMED_HGLOBAL` | 条目 ≤ 64 MB | 简单、无 COM 生命周期坑；代价是整条内容进内存 |
| `TYMED_ISTREAM` | 条目 > 64 MB | 流式，不占内存；**但必须精确实现 `IStream`**（探针踩过 §1.4 第 3/4 条） |

`IStream` 实现的硬要求（来自 §1.4，一条都不能省）：

- `[ComImport, Guid("0000000C-0000-0000-C000-000000000046"), InterfaceType(InterfaceIsIUnknown)]`，**每个方法都 `[PreserveSig]`**（`Read` 到 EOF 必须返回 `S_FALSE`，不能是 0）
- `Read`/`Write` 的 `pcbRead`/`pcbWritten` 是 `nint`，用 `Marshal.WriteInt32`
- `Seek` 支持正/反/向尾三种 `origin`，越界返回 `STG_E_INVALIDFUNCTION`
- `Clone` 必须给出**独立游标**的新实例（接收端会并发读不同 `lindex`）
- 解码在**后台线程**跑、经 `Pipe` 交给 `Read`；不能在 UI 线程同步解，否则进度窗会僵住、暂停按钮点不动

**`QueryGetData` / `GetData` 的判定**（按 §1.4 第 1/2 条）：

```csharp
if ((f.dwAspect & DVASPECT_CONTENT) == 0) return DV_E_DVASPECT;   // 位掩码
if (f.cfFormat == _descriptor && f.lindex == -1 && (f.tymed & TYMED_HGLOBAL) != 0) return S_OK;
if (f.cfFormat == _contents && (f.tymed & (TYMED_HGLOBAL | TYMED_ISTREAM)) != 0)
    return (uint)f.lindex < Count ? S_OK : DV_E_LINDEX;
return DV_E_FORMATETC;
```

`EnumFormatEtc` 从「枚举一条」扩成「枚举虚拟文件两条 + 私有格式一条」，且 **`Available == false` 时虚拟文件那两条整体消失**（不能枚举出来却在 `GetData` 里拒绝 —— 有的接收端据此判定「这个源不支持虚拟文件」后就不再尝试第二条路）。

#### 4.3.1 条目数预算（2026-12-09 拍板）

`FileGroupDescriptorW` 必须**一整块 `HGLOBAL`**，不能分页也不能流式，所以条目数直接决定两个数字：我们向系统要多少连续内存、目标端要发多少次跨进程 `GetData(lindex=N)`。`FILEDESCRIPTORW` = **592 字节**（Windows SDK `shlobj_core.h` 的字段定义 + `Marshal.SizeOf` 实测一致；issue 补丁 `:242` 用的也是 592），blob = `4 + N×592`：

| N | 描述符 blob | 判定 |
|---|---|---|
| 1,000 | 578 KB | 全量虚拟 |
| 2,000 | 1.13 MB | 全量虚拟（上界） |
| 5,000 | 2.82 MB | 限流虚拟 |
| 20,000 | 11.29 MB | 限流虚拟（上界） |
| 100,000 | 56.46 MB | 降级 |

三档（阈值是常量，集中在 `ArchiveVirtualFiles` 一处）：

| 档 | 条件 | 行为 |
|---|---|---|
| 全量虚拟 | `N ≤ 2000` | 完整交付，不限并发 |
| 限流虚拟 | `2000 < N ≤ 20000` | 照常交付，但**同时在途的解码流上限 32**；状态栏提示「大包，可能较慢」 |
| 降级 | `N > 20000` | `Available = false`，不交付虚拟格式；悬停区「交给目标」置灰**并写明原因**（「条目过多（N），请改用解压」） |

**降级原因必须显示**（规则 20）：只让档位变灰而不说原因，用户看到的就是 issue #97 那类「拖过去没反应」。原因文本走 `LocalizationManager.T()`，带条目数占位符。

**为什么不是一条固定上限**：上限真正约束的是目标端的承受能力，不是我们的解码能力。改成「预算 + 降级 + 说明原因」后，万一将来 `FILEDESCRIPTORW` 布局变了、或改走「文件夹节点按需展开」，只需要动阈值常量，不用重写判定逻辑。

> 后续优化（不在本阶段）：拖文件夹节点时只交付目录条目本身、按需展开子项（Explorer 支持，OneCommander 未验证）。那才是「大包拖出」的正解 —— 平铺 N 条本身就是问题。

### 4.4 UI：交付进度

- 进度窗在 **`FileContents` 第一次真正被 `Read` 时**才显示（不是松手就弹）。目标程序可能只是 `QueryGetData` 探一下，并没有真的接收
- 多选共享一条总进度：按各条目的**已交付字节区间**累计，`Seek` 回退或重复读取**不重复累加**（用区间并集，不用加法）
- 暂停 / 恢复 / 取消作用于实际解码；取消后已交付的部分**不回滚**（目标可能已写了一半），文案必须说清
- 完成文案：**「内容已交付，目标文件由接收端保存」** —— 不能写「解压完成」，源端交付 ≠ 接收端落盘
- 空闲回收：目标收到数据后可能**不再回来读下一条**（它可能跳过某些条目、或自己取消）。`30 秒`内没有新 `Read` 就回收窗口，**不报成功也不报失败**

### 4.5 UI：拖拽决策点改造

`CustomDropSource.QueryContinueDrag` 在「三个鼠标键全松」那一刻要做出**全局唯一的决策**，因此构造时注入一个回调：

```csharp
Func<bool>? sourceHandlesRelease   // true = 我们执行（返回 CANCEL），false = 目标执行（返回 DROP）
```

回调内部（在 UI 线程之外执行，必须无阻塞）：

1. 取**松手瞬间**的落点窗口（不能拖到循环外再取 —— OLE 返回后光标可能已经移动）
2. 自己的窗口 ⇒ **按当前档位**（悬停区选的那个；未选过 = 我们执行）
3. `DropTargetDetector.FindRecognizedAncestor` 认得 ⇒ **按当前档位**（默认 = 我们执行）
4. 不认得 ⇒ 再看设置 `DragOutUnrecognizedTarget`：`HandToTarget` = 目标执行；`PickFolder` = 我们执行（随后弹目录）

**顺序很重要**：档位（用户显式选择）优先于设置项（用户事先配的默认值），设置项只在「认不出落点」这一档才起作用。这正是「程度一」的落法。

`MainWindow.Thumbnails.cs` 侧要相应改：

- 松手回调里把 `(directPath, releaseStatus)` **缓存下来**，`ExecuteAfterDropAsync` 改为**接收**这两个值，不再自己 `DetectTargetDirectory()`（今天的 `:52` 再检测一次，在 OLE 返回后光标已不可信）
- `_dragCancelled` 保持只表示「用户按 Esc / 右键取消」；新增独立字段表示「目标接管了」

### 4.5.1 UI：悬停切换区（新建 `Services/DragModeZoneOverlay.cs`）

**形态**：拖拽开始时建一个**独立的小分层窗口**（约 700×210），不挂在整窗覆层上。理由见 §1.5 B：整窗 1440p 每帧 25ms，而独立小窗只要 1ms。

**位置**（2026-12-09 用户拍板）：**主窗口水平居中、垂直靠上**。避开文件列表与状态栏。**必须用 DIP 坐标换算**，不能拿 `GetCursorPos` 的物理像素直接和矩形比 —— 缩放比例不是 100% 的机器上会整体错位。

具体尺寸与偏移：宽 = 主窗口宽度的 `min(700 DIP, 主窗口宽度 - 2×SpacingLg)`；高 `210 DIP`；顶边 = 主窗口工作区顶边 + `SpacingXl`。两个矩形各占一半宽度、中间留 `SpacingMd` 间隙，左右各留 `SpacingLg` 内边距（`Pad=14` 是探针值，实现时换成 `SpacingLg` 资源键，规则 5）。

**显示时机**（2026-12-09 用户拍板）：**常显** —— 整段拖拽期间一直显示，不是「移回主窗口才出现」。理由：

- 悬停区要解决的问题是「拖到一半改主意」；如果它要等光标回到主窗口才出现，用户就**不知道它存在**，等于没做
- 常显的成本是一次 1ms 绘制 / 30ms，可以忽略
- 覆层已经是我们自己的窗口，不会被目标程序误认成投放目标（`WS_EX_TRANSPARENT` + `WS_EX_NOACTIVATE`）

**状态机**（三条规则，缺一条就会误触发）：

| 规则 | 内容 | 不这么做会怎样 |
|---|---|---|
| 首帧只记基线 | 第一次采样只记录「光标在哪个区」，**不产生切换** | 文件列表就在我们窗口里，起拖第一帧光标必然在区内 ⇒ **一按就误切换**（§1.5 A 第 4 条实测） |
| 进入边沿 | 只有从 `-1`（区外）变为某区，才把该区的停留计时清零开始 | 在区内小幅抖动会被误判成反复切换 |
| 停留阈值 | 连续停留 **150ms** 才真正切换；未达阈值就离开 ⇒ 记为穿越，**不切换** | 光标滑向真实落点的路上穿过切换区，会被误切（实测穿越率很高） |
| 预告高亮 | 停留到 **75ms**（阈值一半）时先把该区画成高亮态 | 用户看不到「快要切换了」，会以为滑进去就生效，反而更早松手 |

**轮询**：后台线程，`Thread.Sleep(30)`（实测中位 31ms，误差可忽略；**不要**调 `timeBeginPeriod(1)` —— 那是进程级全局副作用，为 1ms 精度不值得，§1.5 C）。

**预览渲染成本**：轮询 30ms、绘制 1ms ⇒ 约 3% 单核占用，可接受。

**切换区要不要影响「交给目标」的落盘结构？——不要**（2026-12-09 用户拍板）

悬停区只对「**我们解压**」这一半生效。「交给目标」时结构**固定用设置里的默认值**（`AppSettings.ExtractPreserveFullPath` / `AppSettings.ExtractRootMode`），切换区上写一行说明（新 key，三语）告诉用户这一点。

**理由（是数据一致性问题，不是产品口味）**：`FileGroupDescriptorW` 描述符一旦被接收端 `GetData` 取走，就由它**缓存**并据此决定落盘路径；而 `FileContents` 的 `lindex` 顺序必须与描述符数组一一对应。若描述符取走之后我们还在切换结构，两种后果都是坏文件：

- 描述符里是 `sub\a.txt`，切换后我们按新结构交付 `a.txt` 的字节 ⇒ **路径与内容错配**
- 描述符是旧的 N 条，切换后条目集合变了 ⇒ **`lindex` 越界或指向别的条目**

**落点**：`ArchiveVirtualFiles` 的构造参数只从 `AppSettings` 取这两个值，**不读悬停区档位**（§4.3 的构造签名已经如此，本条只是把它写成约束，防止实施时顺手接进来）。要让它生效必须改成「松手前重建 + 已取走则冻结」，复杂度上一个台阶，本阶段不做。

**主题与文案**：
- 覆层走 GDI，**拿不到 `DynamicResource`**，所以颜色必须是**拖拽开始时从主题取的快照**（`ThemeAccent` / `ThemeSurfaceBgBrush` 等），不能硬编码色值 —— 否则深色主题下会是个突兀的白块（规则 4 的精神：禁止系统默认颜色）
- 文案用 `LocalizationManager.T()` 在**拖拽开始时快照**成字符串（GDI 画不出来 DynamicResource，也不该在后台线程读本地化资源）
- 文案需三语成对新增（规则 13）

**DPI**：小窗的 `Bounds` 用物理像素设置，但**命中判定要用同一套坐标系**。正确写法是在拖拽开始时用 `GetDpiForWindow(_mainHwnd)` 取比例，把 DIP 设计稿换算成物理像素，之后命中判定与绘制**都只使用换算后的物理像素** —— 一个坐标系，不做二次转换。

### 4.5.2 Ctrl 加速器（2026-12-09 用户拍板：**做**，与悬停区并存）

`CustomDropSource.grfKeyState` 里**已经带 `MK_CONTROL`**（无需新 P/Invoke），电平语义正好是「按住」。

- 实现成本约 0.5-1h（只是多一个 `if` 分支）
- **优先级固定：按着 Ctrl 时以 Ctrl 为准，松开回到悬停区选的档位**
- 缓解「全程见到 Ctrl」的副作用：`allowedEffects` 只给 `Copy`，目标最多还 `COPY`，不会变成移动/链接
- **两个控制面并存**，所以文案必须同时说明两种方式（验收 #22）

**Ctrl 的语义要定死**（否则两套控制面会互相打架）：**Ctrl 是「临时覆盖」，不改写悬停区选定的档位**。

| 悬停区档位 | 按着 Ctrl | 实际执行 | 松开 Ctrl 后 |
|---|---|---|---|
| 自己解压（默认） | 是 | **交给目标** | 回到自己解压 |
| 交给目标 | 是 | **交给目标** | 回到交给目标 |
| 交给目标 | 否 | 交给目标 | — |

即 `实际档位 = Ctrl按下 ? 交给目标 : 悬停区档位`。这样 Ctrl 永远只有「强制交给目标」一种含义，不会出现「Ctrl 又表示自己解压」的反向歧义（用户 2026-12-09 已确认做，但没要求反向）。

### 4.5.3 起拖时预判格式（2026-12-09 拍板：**预判，但不阻止起拖**）

`ArchiveVirtualFiles` 的 `Available` 在起拖时就已算出（§4.3 的六条判定），所以「这个包能不能走虚拟文件」**在拖拽的第一帧就是已知的**。不必等到松手才回落。

**做法**：

- 起拖第一帧就把「该格式暂不支持交给第三方」写进覆层的说明行，**与悬停区同帧出现**
- 悬停区里「交给目标」那一区同时**置灰**并显示原因（与 §4.3.1 条目数超限的降级共用一个呈现路径）
- **但拖拽照常开始**：RAR / tar / gz 依然能拖出去，走的是「回退到选择目录」这条老路

**为什么不阻止起拖**：`Available == false` 只否定「虚拟文件」这一条交付通路，不否定整个拖拽。阻止起拖会把今天已经能用的「拖出去 → 选目录 → 解压」一起砍掉，属于功能倒退。

**代价为 0**：`Available` 本来就要在起拖时算一次并把结果喂给 `EnumFormatEtc` 裁剪（§4.3 末），预判只是把同一个布尔值多喂一处文案。

**取 Ctrl 状态不要用 `grfKeyState` 判松手**：实测松手时 `grfKeyState` 只带 `0x0020`（`MK_XBUTTON1`），既没有 `MK_LBUTTON` 也没有 `MK_CONTROL`。用它做「松手那一帧」的判定会永远读不到 Ctrl。**拖拽进行中**的帧里 `MK_CONTROL` 是可靠的（探针实测 `Qcd` 中位 31ms，每帧都有状态）；只有**最后那一帧**不可靠 ⇒ Ctrl 判定必须放在拖拽**进行中**的帧上、把结果存进档位，不能在松手回调里现取。

### 4.5.4 与 v0.5.12 Task 7 的串行关系（2026-12-09 定稿）

**结论**：两个阶段的覆层改造**不能并行、也不能换序**，必须先落地 v0.5.12 Task 7（主从式多投放区 + 一层冲突预览），再叠本阶段的蓝区与交付通路。**争的不是排期或算力，是同一处代码的同一个决定。**

**两半的分工**：v0.5.12 的覆层决定「**我们**按哪套参数解压」（松手恒回 `DRAGDROP_S_CANCEL` 由自己执行，条带三格是 `preserveFullPath` / `RootMode` 的取值，主区域画目标目录 + 预览树 + `⚠` 冲突行）；本阶段决定「**谁**执行」（松手回 `DRAGDROP_S_DROP` 让接收端自己 `GetData(FileContents)`，覆层换蓝区）。「谁」必须排在「怎么」之后 —— 反过来等于先给一条还不存在的执行路径画界面。

**三条硬争用点**（都是「改了这处，那处必须跟着改」，不是风格分歧）：

| # | 争用点 | 现状 | v0.5.12 Task 7 要做 | 本阶段要做 | 并行/换序的后果 |
|:--:|---|---|---|---|---|
| 1 | 覆层渲染路径 | `Services/OverlayController.cs:315` `OverlayRender` 把 `string text` **整段一次性画两遍**（`:455` 阴影 + `:459` 主文字），全程单一颜色 | 改成 `IReadOnlyList<OverlayLine>` **逐行画 + 逐行设色**（`:455`/`:459` 那两处扩成循环），常规档固定 13-14px | 在同一个行渲染器上加**第四形态分支**（蓝区叠层 + 一行说明） | 蓝区先落地 ⇒ 写在一套即将被整段替换的渲染路径上，**等于写两遍** |
| 2 | 松手回传的契约 | `Services/DragDropService.cs:44-47` `ExecuteAfterDropAsync(selectedItems, allItems, vm)` 内部**自己再 `DetectTargetDirectory()` 一次**（`:50`） | 为「条带三格」把参数（`preserveFullPath` / `rootMode`）加进签名 | 改为**接收**松手瞬间缓存的 `(releaseDirectory, releaseStatus)`，删掉内部二次检测（OLE 返回后光标已不可信，§4.5） | 两边同时改同一个签名 ⇒ 塞两个互不相干的东西进去，然后各自再改一次 |
| 3 | 「认不出的落点」的可见性 | 今天覆层在中性态（金）下**仍然可见**，松手走检测失败路径 | 明确写死：「认不出 ⇒ 覆层**仍在**，『打开解压窗口…』是**唯一可选格**，松手必弹设置窗，**不许静默丢弃**」（Task 8.4 第 6 条） | 中性态 + 状态栏 10 秒复述原因，同样**不隐藏覆层**（§4.6.1） | 若引入「认不出就藏覆层」的写法（issue #97 补丁 `OverlayController.cs` 里就有这 7 行），**直接编码了被 Task 8.4 否决的决定** ⇒ 两套可见性语义互相覆盖 |

**顺序判据**（什么时候算 Task 7「已落地」、可以开始本阶段）：

1. `OverlayRender` 已是逐行渲染器（`OverlayLine` 结构就位、逐行设色）
2. 条带三格 + 「打开解压窗口…」格在真机上可用（Task 8.3 / 8.4 通过）
3. `ExecuteAfterDropAsync` 已能接收「用哪套参数」
4. 中性态「不静默丢弃」的验收过了（Task 8.4 第 6 条）

四条都满足才开工；**前三条任一未满足就切过来，第 1、2 条争用点必然返工**。

### 4.6 UI：蓝区

`OverlayController` 加第四种形态。**触发条件是两个条件的与**：

```
蓝区 = (我们的决策 == 目标执行) && (最近一次 GiveFeedback 的 dwEffect != NONE)
```

只判 `dwEffect` 会错：Explorer 在我们决定「自己解压」时，`DragOver` 同样返回 `COPY(1)`（它确实愿意接虚拟文件），照单独 `dwEffect` 判就会在 Explorer 上误显示蓝区。

**形态**（受实测判定 B 限制）：

- 整窗一层**淡蓝叠层**：`ThemeAccent` + alpha **0.20** 叠到窗口底色上（浅色 → `#DFF1FE`，深色 → `#183042`）+ 顶部一行说明「松手后由目标程序保存」
- **文字色用 `ThemeTextPrimary` / `ThemeTextSecondary`，绝不用白字**。深色 `ThemeAccent` = `#0078D4` 压白字只有 **4.53**（实心徽章勉强过 AA），而叠层后的底色 `#183042` 压白字掉到约 **1.2** —— 等于没有文字。这条是 2026-12-09 实测出来的，原设想「淡蓝底 + 白字」不成立
- **叠层 alpha 必须 0.20**（实测扫描 0.10→0.30）：0.15 太淡（`#E7F4FF` 看不出是另一种档位）；0.25 深色次要文字只剩 4.52 无余量；0.30 直接跌到 4.22 不达 AA。0.20 时两档实测 **浅色 15.04 / 4.96、深色 10.33 / 4.79**，最紧一格留约 6% 余量
- **不画文件区边界**：Explorer 与 TC 内部都只采到 1 个区域，画边框会画在一个并不存在的「区域」上
- 不复用主从式参数条带 —— 结构由目标决定（进哪一栏、保留几层），我们没有可选的参数
- 目标返回 `NONE` 时**退回中性态**并显示原因行「目标不接收压缩包内容」，不要停在蓝区（那会让用户以为会成功）
- 颜色必须**拖拽开始时从主题取快照**（覆层走 GDI，拿不到 `DynamicResource`），不能硬编码 —— 否则深色主题下是个突兀的浅色块（规则 4）

> **为什么复用 `ThemeAccent` 而不是另立专用色**：另立要维护两个色值 × 两套主题，且随主题调整容易不同步。真机验收若发现「淡蓝叠层仍不够明显」，那时再拆专用色不迟（见 §九 待确认 1 的备选）。

### 4.6.1 拒收 / 降级时的提示形态

**两层，不弹轻提示**（2026-12-09 拍板）：

| 层 | 何时 | 内容 | 留存 |
|---|---|---|---|
| 覆层原因行 | 拖拽**进行中**，目标返回 `NONE` 或档位置灰 | 一行原因（「目标不接收压缩包内容」/「条目过多（25,000），请改用解压」） | 与蓝区同步消失 |
| 状态栏一行 | **松手之后** | 同一条原因的复述 | **10 秒**后自动清除，或下一次状态变更时立即覆盖 |

**为什么不弹轻提示**：拖拽是连续手势，弹窗打断手感；两个时刻都需要覆盖 —— 覆层管「松手那一刻」，状态栏管「松手之后回想刚才为什么没成」。弹窗能同时盖住两个时刻，但代价是打断拖拽本身。

**规则 20 的落点**：原因必须让用户看见。所以**降级 / 拒收路径上不允许静默返回**，`OutcomeReasonGuard` 的精神在这里同样适用 —— 没有原因字符串的拒收路径直接视为缺陷。

**10 秒是估的**，实施时可调；但要与既有状态栏消息的留存时长对齐，不要引入第二套时长。

### 4.7 设置项

| 键 | 类型 | 默认 | UI | 消费者 |
|---|---|---|---|---|
| `DragOutUnrecognizedTarget` | `bool`（`true` = 交给目标程序） | `true` | 设置 → 解压，紧跟 `EnableDragExtract`（`SettingsWindow.axaml:703` 那一片） | §4.5 回调第 4 步 |
- 只有「两个选项」，用 CheckBox 而不是下拉：一项叫「认不出落点窗口时交给对方处理」，关掉即回退到今天的选目录行为
- 新 key 三语成对加（规则 13），XAML 侧静态文案走 `LocalizedStrings[Key]` 并登记到 `MainWindowViewModel.UpdateLocalizedStrings()` 的 keys 数组 —— 不登记会**静默空白且构建不报错**（规则 13）

---

## 五、实现清单

| # | 文件 / 位置 | 改动 | 估时 |
|:--:|---|---|:--:|
| 1 | `src/MantisZip.Core/Utils/ArchiveEntryExtractor.cs` | 新增 `CopyEntryToStream`（ZIP / 7z 两条）+ 字节数校验；`tests/MantisZip.Tests` 加「ZIP 单条目 / 7z 单条目 / 加密条目 / 声明大小不符」四例 | 3-5h |
| 2 | `src/MantisZip.UI.Avalonia/Services/ArchiveVirtualFiles.cs`（新建） | 快照 → 描述符 → 格式枚举 → `GetData` 分发；表示能力判定（§4.3 六条）；**条目数预算判定 + 降级原因**（§4.3.1）；`Available` 与降级原因对外暴露给 §4.5.3 预判使用；**构造参数只从 `AppSettings` 取 `ExtractPreserveFullPath` / `ExtractRootMode`，禁止读悬停区档位**（§4.5.1 数据一致性约束） | 7-10h |
| 3 | 同上 + 新建 `Services/ArchiveDragStream.cs` | `IStream` 实现（`PreserveSig` 全方法、`Pipe` 后台解码、`Clone` 独立游标、`S_FALSE` EOF）；≤64 MB 走 HGLOBAL 分支 | 5-8h |
| 4 | `src/MantisZip.UI.Avalonia/Services/CustomOleDragDrop.cs` | `CustomDataObject` 接受 `ArchiveVirtualFiles`；`EnumFormatEtc` 扩成三条并按 `Available` 裁剪；`CustomDropSource` 加 `sourceHandlesRelease` 回调；`GiveFeedback` 把 `dwEffect` 透给光标/覆层；**拖拽进行中的帧里读 `grfKeyState & MK_CONTROL` 存进档位**（§4.5.2） | 3-6h |
| 5 | `src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs` | 建快照 + 决策回调 + 缓存 `(directPath, releaseStatus)`；`_dragCancelled` / `_targetTookOver` 分离 | 3-4h |
| 6 | `src/MantisZip.UI.Avalonia/Services/DragDropService.cs` | `ExecuteAfterDropAsync` 改收 `(releaseDirectory, releaseStatus)`，删掉内部二次检测 | 1-2h |
| 7 | `src/MantisZip.UI.Avalonia/Services/OverlayController.cs` | 第四形态蓝区（`ThemeAccent` alpha 0.20 叠层 + 主题前景色 + 一行说明 + 拒收回落中性，§4.6）；**拒收/降级的状态栏 10 秒复述层**（§4.6.1）；`OverlayRender` 加分支 | 5-7h |
| 8 | `src/MantisZip.UI.Avalonia/Services/VirtualDropProgress.cs`（新建） | 交付进度：区间并集计数、按需开窗、暂停/取消、30 秒空闲回收、完成/失败文案 | 5-8h |
| 9 | `src/MantisZip.UI.Avalonia/Models/AppSettings.cs` + `Views/SettingsWindow.axaml` + `ViewModels/SettingsWindowViewModel.cs` | `DragOutUnrecognizedTarget` 接线（规则 23：同一次提交内接消费者） | 1-2h |
| 10 | `src/MantisZip.UI.Avalonia/Localization/strings.*.json` ×3 | 新增文案：蓝区说明 / 拒收原因 / 交付中 / 交付完成 / 设置项标签 / **切换区两个区标签 + 状态行** | 1-2h |
| 11 | 文档与守卫 | `-Task guards` 全绿；若新增守卫须同步 `docs/MAINTENANCE.md` 与 `AGENTS.md` | 1h |
| 12 | `src/MantisZip.UI.Avalonia/Services/DragModeZoneOverlay.cs`（新建） | 悬停切换区：独立小分层窗、30ms 轮询、**首帧只记基线**、进入边沿 + 150ms 停留、75ms 预告高亮、主题快照色、DPI 换算、**常显**、主窗口水平居中靠上（§4.5.1）；**起拖预判的说明行与「交给目标」置灰**（§4.5.3） | 5-7h |
| 13 | `src/MantisZip.UI.Avalonia/Services/DragModeZoneStateMachine.cs`（新建） | 档位状态机纯类：喂采样序列 → 出档位变化；`实际档位 = Ctrl ? 交给目标 : 悬停档位`（§4.5.2）；无头单测覆盖 | 1-2h |

**实施顺序**（有硬依赖）：

1. ★ Core `CopyEntryToStream`（其余全依赖它）
2. ★ `ArchiveVirtualFiles` + `ArchiveDragStream`（可独立单测，不起 UI）
3. ★ `CustomOleDragDrop` 接线 → `MainWindow.Thumbnails` 决策点 → `DragDropService` 签名（这一串要一起改，否则编译不过）
4. ★ `DragModeZoneOverlay`（档位是决策点第 2/3 步的输入，必须先有它才能定档位；可与第 3 步并做，但**档位状态机要能独立单测**）
5. 蓝区（依赖 v0.5.12 Task 7 的覆层形态先落地）
6. 交付进度窗
7. 设置项 + 三语文案
8. 真机验收（Explorer / TC / OneCommander / 桌面 / 通用文件对话框 + 悬停区专项 8 条）

> **可单测的部分**（`DragModeZoneOverlay` 的档位状态机必须能脱离窗口单测）：把「给定一串 `(x, y)` 采样序列 → 输出档位变化序列」抽成一个纯类（如 `DragModeZoneStateMachine`），窗口类只负责喂采样与画像素。这样 §6 的 #14/#15/#16/#17 四条可以在无头测试里跑，不必真机。

---

## 六、验收口径

### 自动化

- `tests/MantisZip.Tests`：`CopyEntryToStream` 四例（ZIP 单条目 / 7z 单条目 / 加密条目 / 声明大小不符抛 `InvalidDataException`）
- `tests/MantisZip.UI.Avalonia.Tests`：
  - `ArchiveVirtualFilesTests` —— 表示能力判定**六条**各一例（格式不支持 / 路径过长 / 保留名 / 无密码的加密条目 / 目录展开为空 / 条目数超预算 ⇒ 全部 `Available == false`），且每例的**降级原因非空**
  - 目录条目**先于子项**出现在描述符数组里（顺序断言）
  - `FILEDESCRIPTORW` 字节布局断言（**592 字节**、大小字段高低位、UTF-16 名字；字段偏移按 SDK `shlobj_core.h` 的定义算，`cFileName` 在 `:72`）
  - 条目数预算三档各一例：`N ≤ 2000` ⇒ 全量虚拟；`2000 < N ≤ 20000` ⇒ 虚拟 + 并发上限 32；`N > 20000` ⇒ `Available == false` 且降级原因非空
  - `EnumFormatEtc` 在 `Available == false` 时**不枚举**虚拟文件两条
  - `GetData` 对 `tymed=13` / `dwAspect=3` 返回成功（位掩码回归，防 §1.4 第 1/2 条复发）
- `pwsh -File scripts\verify-repo.ps1 -Task check` 全绿（版本六处 / 三语 key / 15 条守卫）
- `-Task build -Target avalonia` 0 警告、`-Task test -Target tests` + `-Target ui-tests` 全绿

### 手动（真机，Windows 10 22H2 与 Windows 11 各一遍）

| # | 场景 | 期望 |
|:--:|---|---|
| 1 | ZIP 里选 3 个文件，拖到 **OneCommander 右栏**（另一块盘） | 落入右栏，不弹选择器、不弹第二次解压；SHA-256 与源一致 |
| 2 | 同上，拖到 **Total Commander** 某一栏 | 落入该栏，内容正确 |
| 3 | 拖到 **Explorer 窗口**（不动切换区） | 与今天完全一致：我们自己解压，落点正确，无蓝区 |
| 4 | 拖出后**滑进「交给目标程序」并停留**，再拖到 Explorer 松手 | 蓝区；松手后 Explorer 自己写文件，进度窗显示「内容已交付」 |
| 5 | 拖到桌面 | 同 #3（桌面是认得的 `Progman`/`WorkerW`） |
| 6 | 拖到某个**不认得的窗口**，设置=交给目标 | 蓝区；能收的目标落盘，不接收的给原因并回落中性态 |
| 7 | 同上，设置=回退选目录 | 松手后弹解压设置窗（今天的行为） |
| 8 | 无密码的加密 ZIP 拖出 | 退回私有格式；认不出的窗口走选目录，**不出现「写了一半的坏文件」** |
| 9 | 7z 固实包多选拖出 | 串行交付，总进度连续，暂停/恢复有效 |
| 10 | 拖拽途中按 Esc | 取消，目标不落盘，**不显示进度窗** |
| 11 | 交付途中在进度窗点取消 | 停止交付，文案说明「已交付部分不回滚」 |
| 12 | 目标程序收到数据后不再读下一条 | 30 秒后进度窗自行关闭，**不报成功** |
| 13 | 设置「拖拽解压」总开关关闭 | 拖拽完全不启动（既有行为不变） |

**悬停切换区专项**（每条都对应 §1.5 实测到的一个真实陷阱；#31/#32 是 §4.5.1 的数据一致性约束）：

| # | 场景 | 期望 |
|:--:|---|---|
| 14 | **从文件列表里起拖，第一帧光标就在切换区内** | **零切换** —— 默认档位不变，不出现「一按就跳到交给目标」 |
| 15 | 拖拽中**快速划过**切换区去别处松手 | **不切换**，档位保持进入前的值 |
| 16 | 滑进某个区后**停住不动** | 约 75ms 时该区高亮预告，约 150ms 后档位切换，覆层文案同步更新 |
| 17 | 切成「交给目标」后再滑进「自己解压」 | 可反复来回切，最后一次停留的区决定最终档位 |
| 18 | 切成「交给目标」后**不拖回任何窗口**、直接在我方窗口内松手 | 仍按所选档位执行（有自己的窗口 ≠ 强制自己解压），不得静默改回默认 |
| 19 | 150% / 200% 缩放显示器上重复 #14-#17 | 高亮区与光标位置**严丝合缝**，无整体偏移（DIP ⇄ 物理像素换算只做一次） |
| 20 | 深色主题下拖拽 | 切换区底色、边框、文字都取主题快照色，**不是白块或黑块** |
| 21 | 切换区显示期间在 1440p 主窗口上拖拽 | 悬停判定仍稳定（切换区用独立小窗，不跟整窗覆层共用渲染节奏） |
| 22 | **按住 Ctrl + 切到「交给目标」再拖到 Explorer** | 仍走交给目标（两者同向，不冲突不重复切换） |
| 23 | **按住 Ctrl 但悬停区档位是「自己解压」，拖到 Explorer 松手** | 临时按 Ctrl = 交给目标执行；这是「Ctrl 临时覆盖」的唯一含义 |
| 24 | 拖拽开始时切换区的位置与尺寸 | 主窗口**水平居中、垂直靠上**；随主窗口移动 / 缩放而跟随；切换区不遮挡文件列表与状态栏 |
| 25 | 选 1500 个条目拖出 | 全量虚拟，不限流，无「可能较慢」提示 |
| 26 | 选 15000 个条目拖出 | 正常交付；同时在途解码流不超过 32；状态栏出现「大包，可能较慢」 |
| 27 | 选 25000 个条目后滑进「交给目标」 | 该区**置灰**，并显示「条目过多（25,000），请改用解压」；不静默失效 |
| 28 | 拖一个 **RAR** 包出来（格式不支持虚拟文件） | 覆层**第一帧**就写「该格式暂不支持交给第三方」，悬停区「交给目标」置灰；但拖拽照常进行，松手后走选目录解压 |
| 29 | 拖到不认得的窗口、目标拒收后松手 | 覆层原因行当时可见；**松手后状态栏复述同一条原因并留存约 10 秒**；**不弹任何对话框** |
| 30 | 深浅两套主题各拖一次，截图取色算对比度 | 蓝区叠层浅色 `#DFF1FE` / 深色 `#183042`；主文字 ≥10:1、次文字 ≥4.5:1；**文字不是白色** |
| 31 | 悬停「扁平解压」后切到「交给目标」，再拖到 OneCommander | 交付结构与**设置默认值**一致（不受悬停档位影响）；切换区该行说明文案可见；落盘路径与 `FileGroupDescriptorW` 里的路径逐条一致 |
| 32 | 悬停「始终加根」后切到「交给目标」 | 同上：结构为设置默认值，**不出现「描述符里 `sub\a.txt`、内容却是 `a.txt`」的错配** |

---

## 七、范围外

- **不做临时落盘 + `CF_HDROP` 的退路**：那等于把「不占内存」换成「多写一份盘」，用户拍板的方案是虚拟文件
- **不做 RAR / tar / gz 的虚拟文件**：只 ZIP / 7z；其余走「回退到选择目录」并给原因
- **不做第三方程序的私有接口适配**（OneCommander 钩子、读对方地址栏、猜进程名）
- **不做「目标程序的目录选择器」**：结构由目标决定，我们没有可选的参数
- **不改 `WebResourceRequested` / 网络层**（与本计划无关，防误读）
- **不动 v0.5.12 的主从式参数条带**：那是「我们执行」那一半，本计划只加「目标执行」那半

---

## 八、风险与对策

| # | 风险 | 影响 | 对策 |
|:--:|---|---|---|
| 1 | `IStream` 实现错（`PreserveSig` / vtable / `S_FALSE`） | 目标写出**长度对、内容全 0** 的文件，且不报错 | 大文件才走 `IStream`；≤64 MB 一律 HGLOBAL；`IStream` 单测覆盖「读满 / 中途 Seek / Clone 并发」；真机验收 #1/#2 必须比 SHA-256 |
| 2 | `tymed` / `dwAspect` 按等号判断 | 文件收下但内容空 | 回归测试直接断言 `tymed=13` / `dwAspect=3` 返回成功 |
| 3 | 档位状态机写错（把「在区内」当成切换条件） | 文件列表就在我们窗口里 ⇒ **一按就误切换**，用户以为程序坏了 | **首帧只记基线**、只认**进入边沿**、要过 **150ms 停留**（§1.5 A 第 4 条已探针证实）；`DragModeZoneStateMachine` 纯类单测覆盖 |
| 4 | 蓝区误显示（只判 `dwEffect`） | Explorer 悬停就变蓝，用户以为会交给 Explorer | 触发条件是「决策 == 目标执行」**且** `dwEffect != NONE`；验收 #3 断言无蓝区 |
| 5 | 切换区挂到整窗覆层上 | 1440p 上每帧 25ms，拖拽卡顿 + 悬停判定被拖慢 | 切换区用**独立小窗**（1ms/帧）；整窗覆层刷新率不动（§1.5 B） |
| 6 | 与 v0.5.12 Task 7 冲突 | 覆层两套形态互相覆盖，返工 | 本阶段排在 Task 7 之后；`OverlayRender` 的分支按「谁执行」分派，不叠加。**三条硬争用点与开工判据见 §4.5.4** |
| 7 | 固实包并发解压 | 7z solid 并发读会互相破坏 | 一次只允许一个条目在解，UI 侧串行化；`Clone` 不并发解码 |
| 8 | 无密码的加密包 | 交付中途失败，目标留半截文件 | **表示阶段就判掉**（`Available = false`），退私有格式 |
| 9 | 目标收到数据后不再回来读 | 进度窗挂在那里 | 30 秒空闲回收，不报成功 |
| 10 | 交付完成文案误导用户 | 用户以为接收端已落盘 | 文案固定「内容已交付，目标文件由接收端保存」，代码里禁止写「解压完成」 |
| 11 | `AppSettings` 新属性没有消费者 | `settingswiring` 守卫失败 | 同一次提交内接线（规则 23） |
| 12 | 切换区在非 100% 缩放下整体偏移 | 高亮区与光标对不上，用户按不到想按的 | DIP ⇄ 物理像素**只换算一次**，命中判定与绘制共用同一套坐标；验收 #19 专测 |

---

## 九、待确认（实施前逐条拍板，不阻塞立项）

> **2026-12-09 已拍板七条**：切换区位置 = 主窗口水平居中靠上（§4.5.1）；可见性 = 常显（§4.5.1）；Ctrl 加速器 = 做（§4.5.2）；条目数预算 = 2000 / 20000 两档 + 超限降级（§4.3.1）；蓝区配色 = `ThemeAccent` 0.20 叠层 + 主题前景色（§4.6）；拒收提示 = 覆层原因行 + 状态栏 10 秒，不弹窗（§4.6.1）；起拖预判 = 做但不阻止起拖（§4.5.3）。
>
> **本节已清空** —— 下面四条全部划掉、结论已写进正文对应小节，留空以备实施期再冒出来的新问题。

1. ~~**蓝区的颜色**~~ —— **2026-12-09 已拍板**：复用 `ThemeAccent`，叠层 alpha **0.20**，文字用 `ThemeTextPrimary` / `ThemeTextSecondary`。**不用白字**（叠层后白字只有 1.2:1）。实测两档均过 AA：浅色 15.04 / 4.96、深色 10.33 / 4.79（见 §4.6）
2. ~~**「认不出落点」时的提示形态**~~ —— **2026-12-09 已拍板**：覆层原因行（拖拽中）+ 状态栏一行（松手后 10 秒），**不弹轻提示**。理由：弹窗打断连续手势（见 §4.6.1）
3. ~~**是否要在拖拽开始时预判**~~ —— **2026-12-09 已拍板**：**预判但不阻止起拖**。`Available` 本就要在起拖时算，预判成本为 0；阻止起拖会砍掉「回退选目录」（见 §4.5.3）
4. ~~**`ArchiveVirtualFiles` 的条目数上限**~~ —— **2026-12-09 已拍板**：不设单一条目数上限，改「按字节预算 + 按档降级」，阈值 `2000` / `20000`（见 §4.3.1）。理由：上限真正约束的是目标端承受能力（60 MB 连续 `HGLOBAL` + 一次一条的跨进程 `GetData`），不是我们的解码能力，所以表达成「预算 + 降级 + 写明原因」而不是一个固定数字。

---

## 十、决策记录

| 日期 | 决策 | 依据 |
|---|---|---|
| 2026-12-08 | 单独开一个阶段，不塞进 v0.5.12 的 Task 7 | 用户拍板：两个方向（拖出给第三方 vs 自己解压的覆层）混在一个阶段会互相拖累验收 |
| 2026-12-08 | 阶段号 = **v0.5.11**（2026-12-11 并入 alpha 后定；原定 v0.5.10），原网页预览顺延 v0.5.12，其后依次 +1 | 用户拍板 |
| **2026-12-11** | **阶段号再 +1 → v0.5.12** | 同日用户拍板「一个计划占一个版本」：拖拽收尾从 v0.5.10 整段移出独立为 **v0.5.11**，本阶段相应自 v0.5.11 顺延为 **v0.5.12**；网页预览 → v0.5.13、队列 → v0.5.14、债务 → v0.5.15。阶段内容、工时与「Task 7 硬前置」的串行关系均不变 |
| **2026-12-25** | **阶段号再 +1 → v0.5.13** | 用户拍板新增 **v0.5.12「启动性能二期」**（issue #99，插在拖拽收尾之后）；本阶段自 v0.5.12 顺延为 **v0.5.13**，压缩任务队列 → v0.5.15、网页预览 → v0.5.16、债务 → v0.5.17。阶段内容、工时与「Task 7 硬前置」的串行关系均不变 |
| 2026-12-08 | 切换键定为 Ctrl（后于 12-09 被推翻） | 实测：Alt 下 Explorer 完全不请求虚拟文件格式，最终 `NONE(0)` 不落盘；Ctrl / Shift 可用，Shift 语义是移动不采用 |
| **2026-12-09** | **切换方式改为「悬停切换区」，Ctrl 降为可选加速器** | 用户提出并被三轮探针证实可行（§1.5）。**决定性理由**：Ctrl / 空格 / Tab / Alt / 右键 / 中键 / Fn **全部**排除了 —— Alt 被系统占用；右键/中键与 OLE 取消语义冲突（`CustomOleDragDrop.cs:170-177`）；空格需要未验证的键盘焦点前提；修饰键无「边沿」语义、`QueryContinueDrag` 由鼠标移动驱动（鼠标静止时不回调）；Fn 在 Windows 上根本不是可观测按键。悬停区是**唯一同时做到「不依赖键盘、不需新 P/Invoke、带可见反馈」**的方案 |
| **2026-12-09** | **切换区用独立小窗，不挂整窗覆层** | 实测（§1.5 B）：独立小窗 1ms/帧 vs 1440p 整窗 25ms/帧。**这条推翻了我原先「绘制太慢、必须与命中判定解耦」的假设** —— 对独立小窗而言根本不存在性能问题 |
| **2026-12-09** | **轮询 30ms，不调 `timeBeginPeriod(1)`** | 实测（§1.5 C）：默认粒度下 `Sleep(30)` 实测 31ms，误差可忽略；`Sleep(n<16)` 会被抬到 15-16ms 但那与本方案无关。`timeBeginPeriod` 是进程级全局副作用，为 1ms 精度不值得 |
| 2026-12-08 | 「程度一」：默认不统一 | 用户原话：「能不能也加一个跟第三方文件管理器一样的切换，这样的话两者用户体验就能接近一致？」—— 设置只管「没认出目标时怎么办」；Explorer 永远默认我们自己解压，切到「交给目标」才反过来 |
| 2026-12-08 | 格式范围先只 ZIP / 7z | 用户拍板：先做最常用的两个。**2026-12-09 更正**：先前括号写「与 issue #97 补丁已覆盖的一致」，不准确 —— 补丁的 `CopyEntryToStream` 还分了 GZip / Tar（含裸 gz）两支，其余走 7z 工厂（含 RAR / ISO） |
| 2026-12-08 | issue #97 的补丁**只参考、自己重写** | 用户拍板。**2026-12-09 更正**：先前理由写「基线 `63768fda` 早于 v0.5.12 覆层改造，直接应用必然冲突」—— 实测不成立（`63768fda` 是 `origin/alpha` 祖先，`plans` 与 `origin/alpha` 上都能干净 apply）。真正的理由是**交互模型不同**：补丁 = 目标回 `Copy` 就撒手不管，本计划要悬停切换区 + 蓝区 + 预判置灰，绕不开重写覆盖层与拖拽决策点 |
| 2026-12-08 | 蓝区整窗一层淡底，不画文件区边界 | 实测判定 B：Explorer 与 TC 内部都只采到 1 个区域 |
| 2026-12-08 | 探针脚本 `scripts/probe-dragdrop.ps1` **删除、不入库** | 用户：「那个你看没用就删掉吧」。取证价值已全部落进本文 §1.2–1.4，脚本本身是一次性工具 |
| **2026-12-09** | 悬停区探针同样**不入库**（`%TEMP%\dragprobe\`） | 与上一行同理：取证价值已在 §1.5，探针是一次性工具；且它依赖 WinForms，与产品代码（Avalonia）不同栈 |
| **2026-12-09** | **切换区位置 = 主窗口水平居中靠上** | 用户拍板。居中最稳、可预期；工具栏正下方会随工具栏高度变化，跟光标会遮住目标窗口 |
| **2026-12-09** | **切换区常显**（不是移回主窗口才淡入） | 用户拍板。理由：藏起来的设计**第一次用的人永远发现不了**，等于没做；常显成本仅 1ms/30ms |
| **2026-12-09** | **悬停切换区只对「我们解压」生效，「交给目标」固定用设置默认结构** | 用户拍板。理由不是产品口味而是**数据一致性**：`FileGroupDescriptorW` 被接收端取走后即被缓存，`FileContents` 的 `lindex` 顺序必须与之一一对应；取走后再切结构会导致「路径与内容错配」或「`lindex` 越界」。要让它生效必须改成「松手前重建 + 已取走则冻结」，复杂度上一个台阶，本阶段不做（§4.5.1、验收 #31/#32） |
| **2026-12-09** | **与 v0.5.12 Task 7 串行，且顺序不可颠倒** | 用户拍板（「都按你的建议来」）。三条硬争用点见 §4.5.4：同一渲染路径（`OverlayRender` 逐行化）、同一松手契约（`ExecuteAfterDropAsync` 加两个不相干参数）、同一可见性语义（中性态不许藏覆层）。Task 7 先落地后本阶段才开工，顺序反了第 1、2 条必然返工 |
| **2026-12-09** | **Ctrl 加速器做**，语义定为「临时覆盖为交给目标」 | 用户拍板。必须定死方向（`实际档位 = Ctrl按下 ? 交给目标 : 悬停区档位`），否则两套控制面会互相打架、出现反向歧义 |
| **2026-12-09** | **条目数不设单条上限，改「预算 + 降级」**：`≤2000` 全量、`≤20000` 限流 32、`>20000` 降级 | 用户拍板（选项 A）。理由：硬约束在目标端（`FileGroupDescriptorW` 必须整块 `HGLOBAL`；每条一次跨进程 `GetData`），不在我们；表达成预算让阈值可独立调整。**降级必须写明原因**，否则又是「拖过去没反应」 |
| **2026-12-09** | **`FILEDESCRIPTORW` = 592 字节**（`FILETIME` 是 `{DWORD,DWORD}`） | Windows SDK `shlobj_core.h`:1865-1879 的 `_FILEDESCRIPTORW` 定义（`DWORD dwFlags` + `CLSID` + `SIZEL` + `POINTL` + `DWORD` + 3×`FILETIME` + 2×`DWORD` + `WCHAR[260]`，**没有** `cAlternateFileName`）+ `Marshal.SizeOf` 实测 = 592；issue #97 补丁 `:242` 同值。**先前记的 628 是把 `WIN32_FIND_DATAW` 的字段混了进来，已改正** |
| **2026-12-09** | **蓝区 = `ThemeAccent` alpha 0.20 叠层 + 主题前景色，不用白字** | 实测对比度：深色 `#0078D4` 压白字 4.53（仅勉强过 AA），叠层后底色 `#183042` 压白字仅约 1.2。改用 `ThemeTextPrimary` / `ThemeTextSecondary` 后两档为 **浅色 15.04 / 4.96、深色 10.33 / 4.79**。alpha 扫描 0.10→0.30：0.25 深色次文字 4.52 无余量、0.30 跌到 4.22 不达 AA，故取 0.20。**原设想的「淡蓝底 + 白字」不成立** |
| **2026-12-09** | **拒收/降级提示 = 覆层原因行 + 状态栏 10 秒，不弹轻提示** | 拖拽是连续手势，弹窗打断手感。两个时刻都要覆盖：覆层管「松手那一刻」（松手即消失），状态栏管「松手之后回想刚才为什么没成」。规则 20 要求原因可见 ⇒ 拒收路径上没有原因字符串即视为缺陷 |
| **2026-12-09** | **起拖时预判格式，但不阻止起拖** | `Available` 起拖时本就要算一次（§4.3 六条判定，结果喂给 `EnumFormatEtc` 裁剪），预判成本为 0。`Available == false` 只否定虚拟文件通路，不否定整个拖拽 —— 阻止起拖会把今天能用的「拖出 → 选目录 → 解压」一起砍掉，属功能倒退 |
