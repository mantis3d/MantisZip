# 拖出给第三方文件管理器：标准虚拟文件 + Ctrl 切换执行方 / Virtual file drag-out

> **状态**: 📋 待实施 | **创建日期**: 2026-12-08 | **优先级**: P1（v0.5.10）
> **预估工时**: **约 33-51h**（实现清单 11 项逐项加总；含测试与文档，码时口径与 `docs/PLAN.md` 阶段标题一致）
> **分支**: 产品代码落 `alpha`；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **前置**: [drag-drop-direct-extract.md](../进行中/drag-drop-direct-extract.md) 的 Task 7（主从式多投放区）必须先落地 —— 两者都改 `OverlayController` 与拖拽决策点，顺序反了要返工重画覆层
> **决策来源**: 2026-12-08 用户逐项拍板（见 §十）
> **上游需求**: [issue #97](https://github.com/mantis3d/MantisZip/issues/97)（OneCommander 双栏收不到）；本计划**不直接应用**该 issue 附带的补丁，只作参考（用户拍板「只参考，自己重写」）

---

## TL;DR

今天从压缩包里往外拖，`IDataObject` **只提供一条私有字符串格式**（压缩包路径）。Explorer / 桌面 / 通用文件对话框能收，是因为它们看到私有格式后由**我们自己的覆盖层**拦截、由我们自己解压；而 OneCommander、Double Commander 这类第三方双栏管理器认的是标准格式，于是「拖过去松手 → 光标变禁止 → 什么都不发生」。

本计划做四件事：

1. **补上标准虚拟文件格式**：同一个 `IDataObject` 额外提供 `FileGroupDescriptorW`（文件组描述符）+ `FileContents`（按 `lindex` 逐个供流的虚拟文件）。目标程序于是把这次拖拽当成**真实的文件拖拽**，自己决定落在哪个面板、自己写盘。源端**不落临时文件**。
2. **加一个「谁执行」的切换**：**Ctrl** = 交给目标程序，不按 = 我们自己解压。实测 Alt 被 Windows 占用（Alt+拖拽 = 创建快捷方式，Explorer 在 Alt 下**根本不请求** `FileGroupDescriptorW`/`FileContents`，最终 `NONE(0)` 不落盘），Ctrl / Shift 可用，故选 Ctrl。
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

### 1.3 修饰键实测（决定用哪个键做切换）

同一份虚拟文件、同一个落点：

| 按键 | 最终 effect | 落盘 | 判定 |
|---|---|---|---|
| 不按 | `COPY(1)` | 3 个 | 默认路径 |
| `Ctrl` | `COPY(1)` | 3 个 | ✅ 可用 |
| `Shift` | `MOVE(2)` | 3 个 | ⚠️ 可用但语义是「移动」，我们没有可移动的源 |
| `Alt` | `NONE(0)` | **0 个** | ❌ **被 Windows 占用** |

Alt 不可用的机制已查明：Windows 的惯例是 **Alt+拖拽 = 创建快捷方式**，而快捷方式必须指向一个真实路径；虚拟文件没有真实路径，Explorer 于是直接放弃整个拖拽。证据是 Drop 阶段的 `GetData` 序列 —— Alt 场景下 **完全没有** `FileGroupDescriptorW` 与 `FileContents` 请求，只问了 `cf=50087/49574/50094/49573` 这几个内部 Shell 格式。这是系统预设，不是实现缺陷，无法争取。

**故切换键定为 Ctrl**（用户 2026-12-08 拍板）。

### 1.4 过程中修掉的四个探针 bug（都会原样复发，必须写进实现要求）

| # | 坑 | 现象 | 正确做法 |
|---|---|---|---|
| 1 | `tymed` 是**位掩码**，不能按等号判断 | Explorer 在 Drop 阶段传 `tymed=13`（`HGLOBAL\|ISTREAM\|ISTORAGE`），`== TYMED_HGLOBAL` 把内容请求回成 `DV_E_FORMATETC` ⇒ 「文件收下了但内容空」 | 用 `(tymed & TYMED_HGLOBAL) != 0` |
| 2 | `dwAspect` 也是**位掩码** | 目标常传 `3`（`CONTENT\|THUMBNAIL`） | 用 `(dwAspect & DVASPECT_CONTENT) != 0`（现有私有格式那半已经在用 `&`，虚拟文件那半不要退化成 `==`） |
| 3 | `FileContents` 用自定义 `IStream` 时，同一时序下会被读成**全 0** | 文件长度对、内容全 0 —— 极易误判成「写成功了」 | 要么用 `HGLOBAL` 交付，要么严格按 vtable 索引实现 `IStream`（见 §4.3） |
| 4 | `IStream` vtable 索引：`Read=3` / `Write=4` | 索引写成 4 时「校验」实际在**覆盖数据**再比对 | 用 `[PreserveSig]` + `ComImport` 精确声明，不要手搓 vtable |

---

## 二、已确认的产品定义（2026-12-08 用户逐项拍板）

| 项 | 决定 | 说明 |
|---|---|---|
| 排期 | **v0.5.10 单独一阶段** | 不与 v0.5.9 的 Task 7 一次做完；原 v0.5.10 网页预览顺延 v0.5.11，其后依次 +1 |
| 切换键 | **Ctrl** | Alt 被系统占用（§1.3）；Shift 语义是移动，不采用 |
| 作用范围 | **「程度一」：Ctrl 到处生效，但默认不统一** | 设置只决定「没认出落点窗口时怎么办」；Explorer 等认得的窗口**永远默认我们自己解压**，Ctrl 临时反过来 |
| 格式范围 | **先只 ZIP / 7z**（与 issue #97 补丁已覆盖的一致） | RAR / tar / gz 等留后续；遇到不支持的格式走「回退到选择目录」并给出原因 |
| 补丁 | **只参考，自己重写** | issue #97 的 `virtual-drag.patch` 是 10 文件统一差异，可读但基线是 `63768fda`，直接 `git apply` 会与 v0.5.9 的覆层改造冲突 |
| 蓝区形态 | 受判定 B 限制：**整窗一层淡蓝，不画「文件区边界」** | 实测 Explorer 与 TC 内部**都只采到 1 个区域** |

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
  → CustomOleDragDrop.PerformDragDrop(..., files, 决策回调)
      ├─ 拖拽中：OverlayController 跟踪落点
      │    ├─ 我们执行（认得的窗口 + 无 Ctrl）→ 主从式多投放区（v0.5.9 Task 7 形态）
      │    ├─ 目标执行（第三方 且 默认交给目标 / 或任意窗口 + Ctrl）+ dwEffect≠NONE → 蓝区
      │    └─ 认不出 + 设置=回退选目录 → 中性提示「松手后询问目录」
      └─ QueryContinueDrag 松手瞬间：
           ├─ 我们执行 → 返回 DRAGDROP_S_CANCEL（目标不接管），随后走 DragDropService（今天的行为）
           └─ 目标执行 → 返回 DRAGDROP_S_DROP，目标自己去 GetData(FileContents)，进度窗显示交付进度
```

**关键**：`DRAGDROP_S_CANCEL` 在这里是「目标不要接管」的开关，**不是**「用户取消了拖拽」。这三条语义必须在代码里分开（今天的 `_dragCancelled` 只表达后者）。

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
| `ExtractPathResolver.ResolveRelativePath(...)` 不抛 | 路径契约只有这一个出口 |

**路径**：`ResolveRelativePath(entryKey, currentFolder, preserveFullPath)` —— 与预览树、实际解压**同一个函数**，保证「拖出去的结构 = 预览树里看到的结构」。

**`FILEDESCRIPTORW`**（每个 592 字节，前面 4 字节是 count）：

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
2. 自己的窗口 ⇒ 我们执行
3. `DropTargetDetector.FindRecognizedAncestor` 认得 ⇒ 看 **Ctrl**：不按 = 我们执行；按住 = 目标执行
4. 不认得 ⇒ 看设置 `DragOutUnrecognizedTarget`：`HandToTarget` = 目标执行；`PickFolder` = 我们执行（随后弹目录）

**Ctrl 状态必须用 `GetAsyncKeyState(VK_CONTROL)` 取，不能用 `grfKeyState`**：实测松手时 `grfKeyState` 只带 `0x0020`（`MK_XBUTTON1`），既没有 `MK_LBUTTON` 也没有 `MK_CONTROL`；探针里 Alt 也一样，靠 `GetAsyncKeyState` 才读到 `Alt=1`。

`MainWindow.Thumbnails.cs` 侧要相应改：

- 松手回调里把 `(directPath, releaseStatus)` **缓存下来**，`ExecuteAfterDropAsync` 改为**接收**这两个值，不再自己 `DetectTargetDirectory()`（今天的 `:52` 再检测一次，在 OLE 返回后光标已不可信）
- `_dragCancelled` 保持只表示「用户按 Esc / 右键取消」；新增独立字段表示「目标接管了」

### 4.6 UI：蓝区

`OverlayController` 加第四种形态。**触发条件是两个条件的与**：

```
蓝区 = (我们的决策 == 目标执行) && (最近一次 GiveFeedback 的 dwEffect != NONE)
```

只判 `dwEffect` 会错：Explorer 在我们决定「自己解压」时，`DragOver` 同样返回 `COPY(1)`（它确实愿意接虚拟文件），照单独 `dwEffect` 判就会在 Explorer 上误显示蓝区。

**形态**（受实测判定 B 限制）：

- 整窗一层淡蓝底（`ThemeAccent` 低透明度）+ 顶部一行说明「松手后由目标程序保存」
- **不画文件区边界**：Explorer 与 TC 内部都只采到 1 个区域，画边框会画在一个并不存在的「区域」上
- 不复用主从式参数条带 —— 结构由目标决定（进哪一栏、保留几层），我们没有可选的参数
- 目标返回 `NONE` 时**退回中性态**并显示原因行「目标不接收压缩包内容」，不要停在蓝区（那会让用户以为会成功）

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
| 2 | `src/MantisZip.UI.Avalonia/Services/ArchiveVirtualFiles.cs`（新建） | 快照 → 描述符 → 格式枚举 → `GetData` 分发；表示能力判定（§4.3 五条） | 6-9h |
| 3 | 同上 + 新建 `Services/ArchiveDragStream.cs` | `IStream` 实现（`PreserveSig` 全方法、`Pipe` 后台解码、`Clone` 独立游标、`S_FALSE` EOF）；≤64 MB 走 HGLOBAL 分支 | 5-8h |
| 4 | `src/MantisZip.UI.Avalonia/Services/CustomOleDragDrop.cs` | `CustomDataObject` 接受 `ArchiveVirtualFiles`；`EnumFormatEtc` 扩成三条并按 `Available` 裁剪；`CustomDropSource` 加 `sourceHandlesRelease` 回调；`GiveFeedback` 把 `dwEffect` 透给光标/覆层 | 3-5h |
| 5 | `src/MantisZip.UI.Avalonia/Views/MainWindow.Thumbnails.cs` | 建快照 + 决策回调 + 缓存 `(directPath, releaseStatus)`；`_dragCancelled` / `_targetTookOver` 分离 | 3-4h |
| 6 | `src/MantisZip.UI.Avalonia/Services/DragDropService.cs` | `ExecuteAfterDropAsync` 改收 `(releaseDirectory, releaseStatus)`，删掉内部二次检测 | 1-2h |
| 7 | `src/MantisZip.UI.Avalonia/Services/OverlayController.cs` | 第四形态蓝区（整窗淡蓝 + 一行说明 + 拒收回落中性）；`OverlayRender` 加分支 | 4-6h |
| 8 | `src/MantisZip.UI.Avalonia/Services/VirtualDropProgress.cs`（新建） | 交付进度：区间并集计数、按需开窗、暂停/取消、30 秒空闲回收、完成/失败文案 | 5-8h |
| 9 | `src/MantisZip.UI.Avalonia/Models/AppSettings.cs` + `Views/SettingsWindow.axaml` + `ViewModels/SettingsWindowViewModel.cs` | `DragOutUnrecognizedTarget` 接线（规则 23：同一次提交内接消费者） | 1-2h |
| 10 | `src/MantisZip.UI.Avalonia/Localization/strings.*.json` ×3 | 新增文案：蓝区说明 / 拒收原因 / 交付中 / 交付完成 / 设置项标签 | 1h |
| 11 | 文档与守卫 | `-Task guards` 全绿；若新增守卫须同步 `docs/MAINTENANCE.md` 与 `AGENTS.md` | 1h |

**实施顺序**（有硬依赖）：

1. ★ Core `CopyEntryToStream`（其余全依赖它）
2. ★ `ArchiveVirtualFiles` + `ArchiveDragStream`（可独立单测，不起 UI）
3. ★ `CustomOleDragDrop` 接线 → `MainWindow.Thumbnails` 决策点 → `DragDropService` 签名（这一串要一起改，否则编译不过）
4. 蓝区（依赖 v0.5.9 Task 7 的覆层形态先落地）
5. 交付进度窗
6. 设置项 + 三语文案
7. 真机验收（Explorer / TC / OneCommander / 桌面 / 通用文件对话框）

---

## 六、验收口径

### 自动化

- `tests/MantisZip.Tests`：`CopyEntryToStream` 四例（ZIP 单条目 / 7z 单条目 / 加密条目 / 声明大小不符抛 `InvalidDataException`）
- `tests/MantisZip.UI.Avalonia.Tests`：
  - `ArchiveVirtualFilesTests` —— 表示能力判定五条各一例（格式不支持 / 路径过长 / 保留名 / 无密码的加密条目 / 目录展开为空 ⇒ 全部 `Available == false`）
  - 目录条目**先于子项**出现在描述符数组里（顺序断言）
  - `FILEDESCRIPTORW` 字节布局断言（592 字节、大小字段高低位、UTF-16 名字）
  - `EnumFormatEtc` 在 `Available == false` 时**不枚举**虚拟文件两条
  - `GetData` 对 `tymed=13` / `dwAspect=3` 返回成功（位掩码回归，防 §1.4 第 1/2 条复发）
- `pwsh -File scripts\verify-repo.ps1 -Task check` 全绿（版本六处 / 三语 key / 15 条守卫）
- `-Task build -Target avalonia` 0 警告、`-Task test -Target tests` + `-Target ui-tests` 全绿

### 手动（真机，Windows 10 22H2 与 Windows 11 各一遍）

| # | 场景 | 期望 |
|:--:|---|---|
| 1 | ZIP 里选 3 个文件，拖到 **OneCommander 右栏**（另一块盘） | 落入右栏，不弹选择器、不弹第二次解压；SHA-256 与源一致 |
| 2 | 同上，拖到 **Total Commander** 某一栏 | 落入该栏，内容正确 |
| 3 | 拖到 **Explorer 窗口**（不按 Ctrl） | 与今天完全一致：我们自己解压，落点正确，无蓝区 |
| 4 | 拖到 **Explorer 窗口**并**按住 Ctrl** | 蓝区；松手后 Explorer 自己写文件，进度窗显示「内容已交付」 |
| 5 | 拖到桌面 | 同 #3（桌面是认得的 `Progman`/`WorkerW`） |
| 6 | 拖到某个**不认得的窗口**，设置=交给目标 | 蓝区；能收的目标落盘，不接收的给原因并回落中性态 |
| 7 | 同上，设置=回退选目录 | 松手后弹解压设置窗（今天的行为） |
| 8 | 无密码的加密 ZIP 拖出 | 退回私有格式；认不出的窗口走选目录，**不出现「写了一半的坏文件」** |
| 9 | 7z 固实包多选拖出 | 串行交付，总进度连续，暂停/恢复有效 |
| 10 | 拖拽途中按 Esc | 取消，目标不落盘，**不显示进度窗** |
| 11 | 交付途中在进度窗点取消 | 停止交付，文案说明「已交付部分不回滚」 |
| 12 | 目标程序收到数据后不再读下一条 | 30 秒后进度窗自行关闭，**不报成功** |
| 13 | 设置「拖拽解压」总开关关闭 | 拖拽完全不启动（既有行为不变） |

---

## 七、范围外

- **不做临时落盘 + `CF_HDROP` 的退路**：那等于把「不占内存」换成「多写一份盘」，用户拍板的方案是虚拟文件
- **不做 RAR / tar / gz 的虚拟文件**：只 ZIP / 7z；其余走「回退到选择目录」并给原因
- **不做第三方程序的私有接口适配**（OneCommander 钩子、读对方地址栏、猜进程名）
- **不做「目标程序的目录选择器」**：结构由目标决定，我们没有可选的参数
- **不改 `WebResourceRequested` / 网络层**（与本计划无关，防误读）
- **不动 v0.5.9 的主从式参数条带**：那是「我们执行」那一半，本计划只加「目标执行」那半

---

## 八、风险与对策

| # | 风险 | 影响 | 对策 |
|:--:|---|---|---|
| 1 | `IStream` 实现错（`PreserveSig` / vtable / `S_FALSE`） | 目标写出**长度对、内容全 0** 的文件，且不报错 | 大文件才走 `IStream`；≤64 MB 一律 HGLOBAL；`IStream` 单测覆盖「读满 / 中途 Seek / Clone 并发」；真机验收 #1/#2 必须比 SHA-256 |
| 2 | `tymed` / `dwAspect` 按等号判断 | 文件收下但内容空 | 回归测试直接断言 `tymed=13` / `dwAspect=3` 返回成功 |
| 3 | Ctrl 状态取错（用 `grfKeyState`） | 切换键失效，Explorer 上永远我们执行 | 用 `GetAsyncKeyState(VK_CONTROL)`；验收 #4 专门测 |
| 4 | 蓝区误显示（只判 `dwEffect`） | Explorer 悬停就变蓝，用户以为会交给 Explorer | 触发条件是「决策 == 目标执行」**且** `dwEffect != NONE`；验收 #3 断言无蓝区 |
| 5 | 与 v0.5.9 Task 7 冲突 | 覆层两套形态互相覆盖，返工 | 本阶段排在 Task 7 之后；`OverlayRender` 的分支按「谁执行」分派，不叠加 |
| 6 | 固实包并发解压 | 7z solid 并发读会互相破坏 | 一次只允许一个条目在解，UI 侧串行化；`Clone` 不并发解码 |
| 7 | 无密码的加密包 | 交付中途失败，目标留半截文件 | **表示阶段就判掉**（`Available = false`），退私有格式 |
| 8 | 目标收到数据后不再回来读 | 进度窗挂在那里 | 30 秒空闲回收，不报成功 |
| 9 | 交付完成文案误导用户 | 用户以为接收端已落盘 | 文案固定「内容已交付，目标文件由接收端保存」，代码里禁止写「解压完成」 |
| 10 | `AppSettings` 新属性没有消费者 | `settingswiring` 守卫失败 | 同一次提交内接线（规则 23） |

---

## 九、待确认（实施前逐条拍板，不阻塞立项）

1. **蓝区的颜色**：用主题 `Accent` 系还是另立一个专用色？深色主题下淡蓝底 + 白字是否达 WCAG AA 4.5:1（v0.5.9 的进度窗底纹吃过这个亏，最后要求达 AA）
2. **Ctrl 与 Windows 自身语义冲突**：Explorer 里 Ctrl+拖拽本来表示「复制」（与 Shift 的「移动」相对）。我们占用它表示「交给目标」—— 对 Explorer 而言两者恰好一致（都是复制），但对 TC 等有自己的 Ctrl 语义的接收端，会不会让用户困惑？是否需要在蓝区文案里明写「Ctrl → 交给目标程序」？
3. **「认不出落点」时的提示形态**：验收 #6 里目标拒收时，是只给一行原因（状态栏 + 覆层）还是弹一次轻提示？规则 20 的精神是「原因必须让用户看见」，但拖拽路径上弹窗会打断手感
4. **是否要在拖拽开始时预判**：如果压缩包是 RAR / tar / gz，一开始就知道不可能走虚拟文件，是否要在覆层上直接提示「该格式暂不支持交给第三方」而不是松手后才回落？
5. **`ArchiveVirtualFiles` 的条目数上限**：整包 10 万条目、用户全选后拖出时，描述符数组是 `4 + N×592` 字节（10 万条 = 59 MB）。要不要设一个上限（如 5000 条）并降级为「交给目标 = 不可用」？

---

## 十、决策记录

| 日期 | 决策 | 依据 |
|---|---|---|
| 2026-12-08 | 单独开一个阶段，不塞进 v0.5.9 的 Task 7 | 用户拍板：两个方向（拖出给第三方 vs 自己解压的覆层）混在一个阶段会互相拖累验收 |
| 2026-12-08 | 阶段号 = **v0.5.10**，原 v0.5.10 网页预览顺延 v0.5.11，其后依次 +1 | 用户拍板 |
| 2026-12-08 | 切换键 = **Ctrl**（原讨论用 Alt） | 实测：Alt 下 Explorer 完全不请求虚拟文件格式，最终 `NONE(0)` 不落盘；Ctrl / Shift 可用，Shift 语义是移动不采用 |
| 2026-12-08 | 「程度一」：Ctrl 到处生效，默认不统一 | 用户原话：「能不能也加一个跟第三方文件管理器一样的切换，这样的话两者用户体验就能接近一致？」—— 设置只管「没认出目标时怎么办」；Explorer 永远默认我们自己解压，Ctrl 临时反过来 |
| 2026-12-08 | 格式范围先只 ZIP / 7z | 用户拍板：先只随补丁已覆盖的格式 |
| 2026-12-08 | issue #97 的补丁**只参考、自己重写** | 用户拍板；且补丁基线 `63768fda` 早于 v0.5.9 的覆层改造，直接应用必然冲突 |
| 2026-12-08 | 蓝区整窗一层淡底，不画文件区边界 | 实测判定 B：Explorer 与 TC 内部都只采到 1 个区域 |
| 2026-12-08 | 探针脚本 `scripts/probe-dragdrop.ps1` **删除、不入库** | 用户：「那个你看没用就删掉吧」。取证价值已全部落进本文 §1.2–1.4，脚本本身是一次性工具 |
