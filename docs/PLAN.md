# MantisZip — 开发计划

> 未来待开发功能规划。已实现的功能见 [docs/PROGRESS.md](PROGRESS.md)，技术架构见 [docs/ARCHITECTURE.md](ARCHITECTURE.md)，每项计划的完整设计见 `.omo/plans/`。

**项目状态**: 🟢 开发中  
**最后更新**: 2026-12-08  
**当前版本**: 0.5.9


---

## 这份文档怎么读

> **2026-10-24 结构重构**：原 P1–P4 优先级分档废弃。原因有两个：① 旧 P1 里混着「已做完主体只剩尾巴」和「该砍」的计划，读起来像全部要做；② 旧 P4 里混进了「已完成计划的遗留子项」，两者性质不同。现在按**「现在做，还是不做」**分档，每档只有一个含义。

| 档位 | 含义 | 承诺 |
|:--:|---|---|
| **S** | 本轮（迭代 1）就做 | 已排期，做完就发版 |
| **A** | 下一批发布（按 `v0.5.x` 阶段交付） | 已排期到具体版本号；每完成一版与用户讨论一次，从 B 档择优补入后续阶段（**滚动管道**，2026-10-29 起） |
| **B** | 有价值，排队 | **不排期**，有空档再取 |
| **进行中** | 主体做过、还差一截 | 需要单独决定「继续做完」还是「冻结」 |
| **已冻结** | 想做，但现在不投入 | 附**解冻条件**，条件不满足不讨论 |
| **候选删除** | 建议从计划库移除 | 等你确认后我才移动计划文件 |

分档判据（按此顺序）：

1. **用户可感知频率** — 每天用的路径 ≫ 一周一次 ≫ 一辈子一次
2. **杠杆** — 做完能让后续 N 个计划变便宜或变安全
3. **风险方向** — 削减「点了没反应」类失信 bug 优先于增加功能面
4. **不可逆成本** — 重构面积 × 回归风险 ÷ 可用时间

补充约定：

- **每行的「设计文档」链接是唯一事实源**，本表的说明只记录「要不要做、做到哪了」，不复制实施细节。
- 当前策略是 **「面向公开用户 + 少而稳」**（2026-10-24 确认）：宁可少做，不做半成品；可感知的「丑/慢/点了没反应」优先于功能数量。
- **已知但这次不修的问题不在这里**：进 [KNOWN_ISSUES.md](KNOWN_ISSUES.md)（规则 21）。本文件只装「要不要做」的决定；说得出方案与工时的才算计划，只是「知道它有问题、现在不动」的进登记簿。


---

## S 档 —— 本轮必做（✅ 已全部完成，2026-10-28）

> **执行顺序（2026-10-24 讨论定，2026-10-26 / 10-27 / 10-28 按完成情况更新）**：~~图标~~（已完成）→ ~~接缝~~（已完成）→ ~~预览~~（已完成）→ ~~自动更新~~（已完成）。先做「一眼能看出变化 + 零逻辑风险」的，再做「掏返工税」的，最后做「地基先就位才划算」的。「压缩包内重命名」原排在最后，2026-10-28 已移回 A 档——它是 A 档「暂存区」的地基，与 A 档相邻做完能省一次返工，不必占本轮 S 档窗口。
>
> 已完成并归档：⚡ 插队项「删除压缩包内目录静默无效」（2026-10-26，随 v0.5.4）、S 档「图标归一化」（2026-10-26，随 v0.5.4）、S 档「意图-执行接缝收口（含波次 3 全仓清账）」（2026-10-26，随 v0.5.4）、S 档「预览取数层内存优先（切片 1+2+4）」（2026-10-28，随 v0.5.4）、S 档「自动更新检测」（2026-10-28，随 v0.5.4）、⚡ 插队项「安装器产品身份统一 + 旧版迁移桥」（2026-10-27，随 v0.5.4，issue #45）、⚡ 插队项「压缩包识别分层（容器 / 子类型）+ 自解压 exe 支持」（2026-10-27，随 v0.5.4，issue #54 / #36）—— 详见 [PROGRESS.md 历史设计方案索引](PROGRESS.md)。

> S 档所有条目均已落地并归档（见上），本节不再保留待办表格。

> 本轮验收口径（✅ 已达成）：公众能感知到的一件事——**安装完会自己知道有新版本**。（「压缩包内重命名」已于 2026-10-28 移回 A 档，与「暂存区」相邻做；图标归一化、意图-执行接缝于 2026-10-26、预览取数层内存优先于 2026-10-28 完成，随 v0.5.4 验证）


---

## A 档 —— 接下来的发布（按版本交付，滚动调整）

> **2026-10-29 结构变更**：原「阶段 A1 / A2」改为**按版本号交付**——一个阶段 = 一个要发布的小版本（v0.5.5、v0.5.6 …）。**每完成一版就和用户讨论一次**，从 B 档里挑相对优先度高的补进后续阶段；A 档因此是**滚动管道**，不是一次性排死的清单。
>
> **执行约定（2026-10-29 定）**：
> 1. 开工某个阶段前，先核对 `src/MantisZip.UI.Avalonia/AppConstants.cs` 的 `Version` 是否等于该阶段版本号；**不一致就停下来问用户**「是否先升版本」，不擅自改版本号（规则 2）。
> 2. 阶段完成 = 发版（打 tag）→ 计划归档 → 与用户讨论下一阶段从 B 档补什么（规则 1 的计划归档同一动作里做）。
> 3. 阶段工时只做参考；超了不追加，直接砍尾部或把剩余项退回 B 档。
> 4. 实现阶段时**尽量拆成多个子代理并行**（用户 2026-10-28 起的固定要求）：按任务边界分派、每个子代理只碰约定文件、构建与测试由父 agent 统一跑（避免 `obj/bin` 互锁）。
>
> **为什么这样切**：同一批文件只开一次刀。v0.5.5 三项都动 `CustomFilePickerDialog` / `QuickPathPicker` / 三处地址栏，一次跑完省一次全量回归；编辑器（重命名 + 暂存区）已降 B 档，等它被选中时再与 `ZipBinaryRewriter` 同批做。

### 阶段 v0.5.5 —— 文件选择与导航（约 8-16h，已完成）

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ✅ 面包屑地址栏（PathBreadcrumb） | [path-breadcrumb.md](.omo/plans/已完成/path-breadcrumb.md) | 🟡中 | 6-8h | 三处地址栏（主窗口 / QuickPathPicker / CustomFilePickerDialog）改为资源管理器式面包屑：段点击直达 + Ctrl+L 进编辑态 + 段数阈值折叠 + 虚拟根段。2026-10-21 已按代码核准（`TryConfirmFile` 无模式判断须保持现状；`Path` 定为 StyledProperty + OneWay；QuickPathPicker 4 宿主纳入回归）。接缝改造后它的头号风险（逐字符回写 Path）已降级为「按钮可用性 / 实时提示」。**2026-10-29 已完成并归档**（三处接入 + 6 个无头用例；真机冒烟项见计划末「未做」） |
| ✅ 文件选择器去弹窗化（内嵌控件） | [embedded-file-picker.md](.omo/plans/已完成/embedded-file-picker.md) | 🟡中 | 8-16h | 把文件/目录选择器内嵌进压缩/解压设置窗：抽出 `Controls/CustomFilePickerControl` 纯控件，压缩窗 6 页签 / 解压窗 4 页签内嵌（简单/高级模式、已选清单、弹性高度），「解压选中项到 / 拖拽兜底」改用解压设置窗 + 预置选中集；`CustomFilePickerDialog` 静态入口与「系统浏览」豁免不动。**2026-10-30 已完成并归档** |

> **v0.5.5 验收口径（✅ 已达成）**：三处地址栏都能像资源管理器一样点段跳转、Ctrl+L 编辑；压缩/解压设置窗不再弹模态选择器，选完当场回填；窗口缩放与深浅主题下都不丢焦点、不串路径。

### 阶段 v0.5.6 —— 文件列表体验（约 17-25h，✅ 已完成）

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ✅ 文件列表缩略图查看方式 | [file-list-thumbnails.md](.omo/plans/已完成/file-list-thumbnails.md) | 🟡中 | 4-6h | 三种布局循环切换（详情 / 平铺 / 内容行）+ 内容卡三档 + 持久化。**「现代感」最大来源**，复用 `PreviewService` 的 head 缓存（v0.5.4 已做取数层内存优先） |
| ✅ 骨架态实时进度计数器 | [skeleton-progress-counter.md](.omo/plans/已完成/skeleton-progress-counter.md) | 🟢低 | 3-4h | 骨架期每 0.5s 更新目录节点的文件数/大小（现在是静态「加载中」）。从「小活清仓」提到 A 档——它直接决定打开大包时的第一印象 |
| ✅ ICO 文件自身图标显示 | [ico-file-icon-extract.md](.omo/plans/已完成/ico-file-icon-extract.md) | 🟢低 | 2-3h | 列表里 ico 文件显示自身嵌入图标（现在显示通用图标）。与缩略图同属「列表里看得见」的一批 |
| ✅ 主窗口列表复选框多选 | [file-list-checkbox-selection.md](.omo/plans/已完成/file-list-checkbox-selection.md) | 🟡中 | 8-12h | 列表加复选框列（默认关闭，开关持久化到 `AppSettings.FileListCheckboxMode`）：勾选跨滚动/切目录保持、全选可见/清空、状态栏「已选 N 项」；顺带补上**批量删除**（`DeleteFiles` 现在仍只看 `SelectedEntry` 单条）。补 #37「与主窗口文件列表统一」这半 |
| ✅ 缩略图卡片外观设置 | [thumbnail-card-settings.md](.omo/plans/已完成/thumbnail-card-settings.md) | 🟢低 | 2-3h | 「设置 → 外观 → 缩略图」子页签：卡片外边框开关（默认关）、透明图是否垫纯色底 + 取色器、三档尺寸 96/128/160。全部走资源注入即时生效，缓存按尺寸分开 |
| ✅ 缩略图清晰度修正 | [file-list-thumbnails.md](.omo/plans/已完成/file-list-thumbnails.md) | 🟢低 | 1-2h | 卡片里的 `.ico` 取边长最接近 160 的帧（原按面积差会挑到 16px）、`.svg` 按卡片尺寸重绘（原按 viewBox 24px 渲染再放大）、无缩略图时改用系统大图标 96px |
| ✅ 复选框模式一致性 | [checkbox-mode-consistency.md](.omo/plans/已完成/checkbox-mode-consistency.md) | 🟡中 | 4-6h | 切换复选框模式时做选区 ⇄ 勾选的双向转换（打开=选区并入勾选、关闭=当前目录勾选退回选区）；压缩/解压内嵌选择器改名叫「复选框模式」并统一成文件列表那套手势（点行只高亮、点复选框才勾、Shift/Ctrl 连勾、右键全选/反选/清空） |
| ✅ 卡片视图复选框 + 快捷多选 | [checkbox-multiselect-shortcuts.md](.omo/plans/已完成/checkbox-multiselect-shortcuts.md) | 🟡中 | 4-6h | 平铺 / 内容行视图也显示复选框；**Shift 连选 + Ctrl 增减**（表格视图按复选框列同样生效）；「视图 → 列表布局」子菜单直达详情 / 平铺 / 内容，并加「复选框多选」开关 |

> **v0.5.6 验收口径（✅ 已达成）**：列表能在三种布局间循环并记住选择；打开 1000+ 条目的包时骨架区能看到数字在涨；ico 文件在列表里显示自己的图标而不是通用图标；复选框模式勾选 3 项后删除只弹一次确认、删完勾选态清空，且默认关闭时行为与今天完全一致；缩略图卡片的外边框 / 垫底色 / 尺寸三项在设置里改完即时生效；卡片视图也能勾选，Shift 连选与「视图 → 列表布局」子菜单可用；切换复选框模式时选区与勾选能互相转换，压缩/解压窗里的复选框选择手势与主列表一致。

### 已完成修复 —— 右键菜单用一次就消失（issue #80，2026-11-11 完成，随 v0.5.7 发布）

> 用户可感知的功能回归（启用后只能用一次），按判据第 3 条「削减失信 bug 优先于增加功能面」插到 v0.5.7 前面。**2026-11-11 已实施**（代码 + 单测 + 门禁全绿），随 **v0.5.7 发布**；2026-11-26 归档至 `.omo/plans/已完成/`。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| issue #80：右键菜单执行一次后永久消失 | [shell-menu-disappear.md](.omo/plans/已完成/shell-menu-disappear.md) | 🟡中 | 6-10h | 三态状态机（`pending`/`active`/`disabled`）里 `CheckComStatus` 只处理 `pending`，一旦 `active` 就永久早退、删掉的级联兜底再也不会回来；`fallback` 常量定义了却从未写入。同时修 `Install()` 借道 `Uninstall()` 会 `Kill()` explorer.exe、多实例并发重写级联（右键启动 200ms~1.2s）。根因已由用户注册表证据确认（`DynamicMenuStatus=active` + 级联被删 + COM 键仍在）。**已实施（2026-11-11）**：A（handler 自报心跳 `LastRenderUtc`/`LastRenderExplorerPid` 替掉「dll 被 Explorer 加载」这个错误健康信号，`DecideComAction` 纯函数决策表，`active` 可回退）+ B（`EnableDynamicMenu` 出厂默认 `false`，COM 降为实验开关）+ D（`CleanupRegistrations` 拆掉 Explorer 重启、命名互斥、幂等写） |

### 阶段 v0.5.7 —— 数据安全收尾与压缩文件名模板（约 20-26h，✅ 已完成）

> **2026-11-11 调整**：v0.5.7 里的「Office 预览切片 3」后移，**并进 v0.5.13 新功能与债务**（与卡片元数据、AXAML 编译绑定同属预览/质量提升类，不挤占拖拽收尾的窗口）；空出的位置换成**压缩文件名模板**（8-10h）。理由：文件名模板直接消解「同日期同名的压缩包互相覆盖」这一日常痛点，且风险面小（Core 纯函数 + 命名收敛在 `CompressPathPlanner`，模板留空时行为逐字节不变）。

> **2026-11-04 重排**：原定「Office 预览切片 3 + 卡片元数据 + AXAML 编译绑定」整体后移。依据是判据第 3 条（削减「点了没反应」类失信 bug 优先于增加功能面）：KI-012 是**数据丢失级**——「解压到此处 / 同名目录 / 智能解压」三条路径完全不读冲突设置、恒静默覆盖；它的阻塞条件 `progress-window-conflict-policy` 已于 2026-11-01 定稿、无设计风险，没有理由继续挂在 B 档。卡片元数据（新计划）与编译绑定（只防未来错误）都不该抢在这个窗口前面。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ✅ 进度窗口「文件冲突自动处理」控件（TeraCopy 式） | [progress-window-conflict-policy.md](.omo/plans/已完成/progress-window-conflict-policy.md) | 🟡中 | 12-16h | 进度窗加「冲突时:」下拉（覆盖 / 跳过 / 重命名 / 询问），运行中切换立即生效；Core 只加一个 `ArchiveOptions.ConflictActionProvider` 动态源；实例级生效、不回写设置，保留 `ConflictDialog` 供「询问」使用；解压与压缩两侧都要接 |
| ✅ KI-012：三条原地解压路径读冲突设置 | 同上（Phase 3 顺带修复，2026-11-04 已关闭） | 🟡中 | 含在上行 | `ViewModels/MainWindowViewModel.Extract.cs` 的「解压到此处 / 同名目录 / 智能解压」三处 `ExtractService.ExtractAsync(...)` 不传 `ArchiveOptions` ⇒ 恒静默覆盖；修完后三条路径与右键「解压选中项到」共用同一个 options 构造 |
| ✅ 压缩文件名模板（三入口默认值 + 命名预设） | [filename-template.md](.omo/plans/已完成/filename-template.md) | 🟡中 | 8-10h | 用占位符模板生成压缩包**主名**（`{name}` `{name:auto}` `{ext}` `{parent}` `{date}` `{datetime}` `{seq}` `{seq:0000}`），格式扩展名由所选格式自动补；模板非空即接管命名（忽略「保留源文件扩展名」，要保留请写 `{ext}`）；命名收敛在 Core 的 `CompressPathPlanner`，预览树 = 实际输出；压缩对话框 / `--compress-quick` / `--compress-separate` 三档默认值 + 可存命名预设；未知占位符 / 非法字符 / 渲染为空 / 多源重名在确认时拦截并给出原因 |

> **v0.5.7 验收口径（✅ 已达成）**：解压途中能从进度窗把「冲突时」切到覆盖 / 跳过 / 重命名且立刻生效；「解压到此处 / 同名目录 / 智能解压」遇到同名文件不再静默覆盖（默认仍问一次）；KI-012 关闭；文件名模板留空时命名与今天逐字节一致，填 `{name}_{date}` 后三个源分别产出带日期的主名、预览树与对话框只读框显示的就是最终文件名、未知占位符 `{foo}` 在确认时被拦下并给出原因。

### 阶段 v0.5.8 —— 唯一根目录处理、智能解压两档、根目录名模板与密码默认值（约 27-37h，✅ 已完成）

> **2026-11-12 新增**：GitHub issue #35 的**线 1**（线 2 的选择器手势吐槽已由 v0.5.6 的 `checkbox-mode-consistency` 解决）。本阶段只做这一项；原 v0.5.8「拖拽收尾与碎片清仓」顺延为 v0.5.9，其后两段依次 +1。两侧选项的**默认值都是「原样」** ⇒ 不选它时结果与今天逐字节一致；右键「智能解压」行为保持不变，不读这两个选项。
>
> **2026-11-13 追加第二项**：第一期做完后发现「智能解压」仍走老逻辑、解压落点有三种语义并存，用户判定这属于**半成品**（「要不然现在的 v0.5.8 里面是个半成品的计划，用户体验反而下降」）。故把「智能解压两档（加根 / 去根）+ 解压落点统一成父目录」并入本阶段，**推翻第一期两处结论**：①解压端默认值从「原样」改为「智能加根」②智能解压不再保持不变、改为读新设置。「拖拽收尾与碎片清仓」仍顺延 v0.5.9 不变。
>
> **2026-11-18 追加第三项**：在「包内根目录」的加根档里，根目录名本身也支持占位符（`{name}` / `{parent}` / `{date}` / `{datetime}` / `{archive}` 五个，去掉对目录名无意义的 `{ext}` / `{seq}`）。结构上复用了文件名模板的词法：词法与结果校验抽成共用的 `TemplateLexing`，新增 `RootNameTemplate`；`ArchiveRootPolicy.ResolveWrapName` 三分支保证「不含 `{` 的字面名走旧路径、逐字节不变」。渲染失败只在对话框拦下，引擎侧静默回落压缩包名。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ✅ 唯一根目录处理（两侧各四态） | [compress-extract-root-mode.md](.omo/plans/已完成/compress-extract-root-mode.md) | 🟡中 | 14-20h | 压缩设置窗与解压设置窗各新增一个「包内根目录」四态下拉：`原样`（默认）/ `智能去除唯一根` / `智能添加唯一根` / `始终添加唯一根`。②③ 各自只在条件成立时动手、否则保持原样，且永不叠加；④ 是无条件强制版。压缩端 ② 仅在 Sources 恰为一个目录时出现在选项里，③④ 在 Separate 模式下不出现，根名输入框默认 = 压缩包文件名去扩展名；解压端 ② 仅在包确有唯一根时出现在选项里（无则隐藏并给一行说明），根名固定用包名去扩展名。判定统一走新建的 `ArchiveRootPolicy`，压缩侧收敛在 `FileScanner.CollectFiles` + 7z 的 `CompressFileDictionary`、解压侧收敛在 `ExtractPathResolver`（预览与实解共用，叠序「先剥/加根、再裁浏览前缀」）。默认值：窗内载入主设置里的默认值、单次选择不回写。首版只做 GUI，CLI 参数列入范围外 |
| ✅ 智能解压两档（加根 / 去根）+ 解压落点统一 | [smart-extract-root-mode.md](.omo/plans/已完成/smart-extract-root-mode.md) | 🟡中 | 7-10h | 设置页「解压 → 常规」新增「智能解压」两档下拉（`智能加根` 默认 / `智能去根`），控制菜单、工具栏、右键、双击关联四条路径。**两档 dest 都是父目录**，只换根策略（加根 = `SmartWrap`、去根 = `SmartStrip`）；加根档逐型等价于今天（原来 dest 里隐含的 `\包名` 那层改由 `SmartWrap` 显式补回）。解压设置对话框默认 dest 也从 `父目录\包名` 改成 `父目录`，解压端 `ExtractRootMode` 默认值随之改为「智能加根」。`SmartOpenPathResolver` 新增「已知计划」重载（加根 → 打加出来那层、去根 → 打发目录、未动 → 回落列条目）。状态栏按实际动作重写三条（现有「已剥离根文件夹」与代码不符）。CLI 单文件叶子与多文件批处理两个消费点补齐根策略参数 |
| ✅ 根目录名模板（加根名支持占位符） | [root-name-template.md](.omo/plans/已完成/root-name-template.md) | 🟡中 | 5-7h | 压缩设置窗「包内根目录」的根名输入框支持 5 个占位符（`{name}` / `{parent}` / `{date}` / `{datetime}` / `{archive}`）；点「插入占位符」弹出的菜单按目标框切换集合（根名框不出现 `{ext}` / `{seq}`）；输入框下方示例行实时显示本批会用的根名、填错时转红并给原因；`ValidateForExecution` 新增第 ⑦ 步在「开始压缩」前拦下非法模板。词法与结果校验抽成 `TemplateLexing` 供两套模板共用，`ArchiveRootPolicy.ResolveWrapName` 保证不含 `{` 的字面名仍走旧路径（逐字节不变）；预览树与实压共用同一解析 |
| ✅ 密码相关默认值可配置（issue #87） | [password-defaults.md](.omo/plans/已完成/password-defaults.md) | 🟢低 | 4-5h | 四项此前硬编码的默认值变成设置页可改并持久化：加密页密码模式（`密码库` / `新密码`）、「自动产生规则」、「更新符合规则」、「永久保存到密码库」。默认值与今天逐项一致（`library` / `true` / `true` / `false`）⇒ 没改过设置的用户行为不变；窗内临时修改只对本次生效、不回写全局默认值 |

> **v0.5.8 验收口径（✅ 四项全部达成）**：两侧均为「原样」时，所有现有流程（含右键智能解压）结果与改动前逐字节一致；压缩端点 ② 选中 `7zip` 目录压缩后包内没有 `7zip/` 这一层、多源/混合源/单文件时该态不在选项里；单目录源选 ③ 包内结构不变、混合源选 ③ 后所有项都在 `<根名>/` 下；选 ④ 后即使是单目录源也变成 `<根名>/7zip/…`；Separate 模式下 ③④ 不在选项里而 ② 仍可用；解压端点 ② 让唯一根包的预览树与实解都少一层、散装包该态不在选项里；解压端点 ③④ 让散装包全部落 `<包名>/` 下、唯一根包选 ④ 得到 `<包名>/<原根>/…`；剥根与「保留完整路径」可同时开且叠序正确；改过的选择不回写设置，重启后加载的是设置窗口里的默认值。**第二项追加**：设置页有「智能解压」两档且默认「智能加根」；智能解压·加根逐型等价于改动前、去根按「无唯一根则原地平铺」生效；GUI 菜单 / 右键 / 双击关联三条路径落点一致；状态栏文案与实际动作一致；解压后打开的是内容真正所在那层；解压设置对话框默认落点 = 父目录（单根包少一层、自定义目录下散装包多一层，两处偏差用户已认可） **第三项追加**：根目录名留空或填纯字面名时，产出与 v0.5.8 第一期逐字节一致（`a:b` 仍按老规则净化成 `a_b` 而不是报错）；填 `{date}` / `{name}` / `{archive}` 时包内那层目录名等于渲染结果，且预览树里显示的就是它；填 `{foo}` 或 `a/b` 时点「开始压缩」被拦下并给出具体原因、不产出压缩包；「插入占位符」菜单在根名框里只列 5 项、不含 `{ext}` / `{seq}`。 **第四项追加（✅ 已达成）**：设置页「密码」分区可改四项默认值并持久化；未改过设置的老用户升级后，加密页仍默认「密码库」、两个规则勾选仍默认勾选、密码对话框的「永久保存」仍默认不勾 —— 与改动前逐项一致；窗内临时切换密码模式或勾选状态只对本次生效，重启后加载的仍是设置页里的默认值。

### 阶段 v0.5.9 —— 拖拽收尾与碎片清仓（约 50-69h 码时 / 约 62-81h 实际）

> **2026-11-04 重排**：`drag-drop-direct-extract` 自 2026-10-30 起挂在「7/10」，是唯一带「拖了没反应」风险的半成品。碎片清仓同时收到这里，避免小活池越攒越久。

> **2026-11-27 重估**：拖拽视觉层的设计整体换成「主从式多投放区」（覆盖层 = 主区域显示目标目录 + 预览树 + 一条参数条带；鼠标移到某格，主区域立即按该格参数重算）。原「独立预览弹窗 + 双投放区 + 8 行上限 + IO 预算 + 慢盘降级」全部作废 —— 冲突只需判一层（顶层项不存在 ⇒ 整条路径不存在，可证明），IO 也从「每轮 ≤40 次」降到「落点变化时枚举一次」。工时按实测重估为 **22-30h**（含重置 Task 7 / 8），阶段总工时随之由 17-24h 调为 **约 29-42h**。

> **2026-11-27 追加**：进度窗「完整」档改底纹进度条（[progress-stats-card-fill.md](.omo/plans/已完成/progress-stats-card-fill.md)）进入本阶段；原「进度条分段着色」**后推到 v0.5.11**（用户：「把 progress-bar-segments.md 这个计划往后推一个版本」）。底纹版在本阶段从 4-4.5h 扩到 **9.5-11.5h** —— 同时把状态面板从 7 行压到 3 行（视图切换两行合一行五档 / 9 张卡压进一行 / 段 2+百分比+时间合并成底部一行）。阶段总工时 29-42h → **约 35.5-49.5h**。

> **2026-11-27 二次追加**：底纹计划又扩一件 —— **列表档的统计卡行改成「可点统计卡」做过滤**（用户：「列表模式的列表可以选择过滤，比如切换到只显示"出错"的文件」→ 讨论后确认过滤器与统计卡行功能重叠，合并成同一行）。五张卡：已完成 / 跳过 / 出错 / 已覆盖 / 全部，尺寸与完整档十张卡完全一致（切档不跳），点卡即过滤列表、再点回「全部」。数据侧只需补「已完成」的计数与字节（跳过 / 出错 / 已覆盖已有累加器）。底纹版工时由 9.5-11.5h 扩到 **17-20.5h**（底纹 4-4.5h + 紧凑化 5.5-7h + 列表档 6.5-8h）。阶段总工时 35.5-49.5h → **约 43-58.5h**。
> **2026-11-28 三次追加**：「冲突时:」下拉从信息区首行搬到**视图切换行右端**（用户：「我看"文件冲突处理"那个自己占一行，有点儿浪费了，能不能合并到别的行？我个人觉得跟"视图切换"同一行」）—— 信息区再省一行，「状态面板 3 行」的目标在完整档实际变成「视图行（含冲突下拉）+ 卡片行 + 底部合并行」。布局必须 `ColumnDefinitions="*,Auto,*"` 等分三列（`Auto,*,Auto` 会让五档居中基准随右侧宽度漂，原型实测偏 60px）；500 宽实测一行放得下（402px / 可用 468px）。底纹版工时 17-20.5h → **17.5-21.5h**；阶段总工时 43-58.5h → **约 43.5-59.5h**。
>
> **2026-11-28 五次追加（按批次拆解，形态零变更）**：[progress-stats-card-fill.md](.omo/plans/已完成/progress-stats-card-fill.md) 的 18 个任务切成 **3 个可交付批次 + 1 次全量取证**，每个批次独立验证、独立提交、可独立回退 —— 批 1「完整档视觉改造」T10→T16→T5→T3→T1→T2（含临时隐藏总条）→T8a ≈ 10-12h；批 2「五档统一」T6→T14→T15→T7→T4→T8b ≈ 11-13h；批 3「列表过滤与窄窗」T11→T12→T13→T17→T18 ≈ 13-15h；收尾 T9 真机全量取证 2-3h。**码时不变（约 24-31h）**，按批次的实际工期 **36-43h**（多两次真机目视 + 两份文档 + 两个提交）。分批的结构性理由是**文件冲突**：18 个任务里 13 个要改 `ProgressWindow.axaml`（1441 行），其中 6 个挤在卡片区 `711-1002` 这 290 行；一次性做完时真机出问题无法定位是转换器、绑定还是模板抽取引入的。**subagent 并行只能覆盖 T1 + T8a + T18 三个新文件任务**（省约 3h = 总工时 10%），其余 14 个任务共享同一文件系统、并行会静默覆盖。阶段总工时口径：码时 **约 50-69h**，实际按 **约 62-81h** 报（其余计划按同样系数）。
> **2026-11-28 四次追加（形态定稿）**：底纹从「完整档的装饰」升级为**这个窗口唯一的进度载体** —— 用户：「对于没有卡片的"标准"和"精简"等，也放卡片，把"已处理 742 总大小 41.76 MB"那些信息放到卡片里，也统一成底纹进度条」。连带四件事：①**轻量三档也放卡片行**（极简 3 张 = 进度/已用/剩余；标准 8 张 + 已处理/总数量/总大小/速度/并行；详细 9 张，并行换跳过/出错），百分比与时间从底部行搬进卡片，轻量档**底部合并行整条消失**；②**独立总进度条整块删除**（不再「完整档隐藏、其他档保留」）；③**完整档 13 张卡统一三行**（标题/数量/大小，分子=文件数、分母=大小），新增「压缩前」卡让 `#76` 退化为显示/隐藏；④**列表档 8 张混排一行**（5 可点 + 1px 竖线 + 3 只读：扫描/已压缩/仅存储），过滤卡不再孤零零一张行。窄窗（500）改为**卡片按可用宽平分**（每张约 54px，不折行）。底纹版工时 17.5-21.5h → **24-31h**；阶段总工时 43.5-59.5h → **约 50-69h**。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| **CLI 无人值守健壮性**（挂死修复 + 真实退出码） | [cli-unattended-robustness.md](.omo/plans/未开始/cli-unattended-robustness.md) | 🟡中 | **8-12h** | 🔥 **2026-11-22 新增，P0**。实测：`--extract-here` 遇「损坏包 / 截断包 / 加密包无密码 / 同名冲突」四种情形**永久挂死**（>12s 强杀）；40 处 `AppShutdown.Request` 零处传非零码 ⇒ 成功与失败脚本侧无法区分。修法：新增 `CliHostPolicy`（无人值守标记，全仓现无）+ `CliExitCode`（0/1/2/3），冲突 `ask`→静默改名、缺密码快速失败、错误窗 10s 兜底关闭、五条 CLI 执行链返回值改 `int`。**不动工程结构**（不拆独立 exe），也不修输出重定向（`WinExe` 固有） |
| 拖拽直接解压 · 收尾（主从式多投放区 + 一层冲突预览） | [drag-drop-direct-extract.md](.omo/plans/进行中/drag-drop-direct-extract.md) | 🔴高 | **22-30h** | **2026-11-27 改设计**：覆盖层 = 一个主区域（目标目录 + 预览树）+ 一条参数条带；鼠标在主区域用设置默认参数、在某格则主区域立即按该格重算。硬编码三格「保留完整路径 / 扁平解压 / 始终加根」+ 分隔线 + 第四格「打开解压窗口…」（松手不解压，弹解压设置窗）。冲突只判一层（顶层项不存在 ⇒ 整条路径不存在，可证明；不需要 IO 预算与未知态），落点变化时枚举一次目录、各格内存查表。长宽比 ≥1.75 条带在底部、否则右侧；三档降级（常规 ≤8 行 / 紧凑 3 行 / 极小只剩两格）。**硬约束**：拖拽期间 UI 线程被 OLE `DoDragDrop` 阻塞（`Services/CustomOleDragDrop.cs:387`），行模型必须拖拽前算好 |
| 进度条分段着色 | [progress-bar-segments.md](.omo/plans/未开始/progress-bar-segments.md) | 🟡中 | 3-4h | 按批处理项状态着色（红=失败 / 绿=成功 / 青=跳过 / 蓝=进行中）；原依赖 `parallel-compress-plan-d` 的布局前提，D 仍在 B 档 ⇒ 先做「按当前布局着色」的兼容版，D 落地后补分段 |
| CLI 解压后打开文件夹对齐 | [cli-extract-open-folder.md](.omo/plans/未开始/cli-extract-open-folder.md) | 🟢低 | 2-3h | CLI 解压成功后复用 `SmartOpenPathResolver`；多文件批处理保持不开 |
| Core 临时目录根可注入 | [core-temp-root-injectable.md](.omo/plans/未开始/core-temp-root-injectable.md) | 🟢低 | 2-3h | Core 层 4 处 `%TEMP%\MantisZip` 硬编码在便携模式仍写系统 TEMP；方案为 `TempPaths` 注入，未注入时行为不变 |

> **v0.5.9 验收口径**：拖到 Explorer 窗口 / 桌面时，覆盖层主区域能看到目标目录与文件树预览，同名冲突行有醒目标记；参数条带的三格能让同一批条目落到「保留完整路径 / 扁平 / 始终加根」三个不同结构，悬停即见差异；「打开解压窗口…」格与目标检测失败都落到解压设置窗（不静默丢弃）；进度窗口**五档都只有卡片行底纹这一根进度**、不再有独立总条（轻量三档 3/8/9 张卡 = 视图行 + 卡片行共 2 行；完整 13 张三行卡、列表 8 张混排卡 = 3 行）；轻量档卡片**弹性平分整行**不是缩在左边；完整档卡片第三行分母齐备（分子文件数、分母大小）；列表档卡行是 5 张可点过滤卡 + 1px 竖线 + 3 张只读卡，点「出错」后列表只剩失败条目、再点一次回到全部，且没有任何可选项时给出「没有匹配的条目」空状态提示；500 宽窗口卡片切窄窗度量（只留标题、字号降一档、每张约 52px）不折行；「冲突时:」下拉在视图切换行右端、五档真居中（500 宽仍是一行），无冲突概念的流程隐藏后五档不留空洞；卡片数值在带色底纹上可读（成功绿 / 出错红均达 WCAG AA 4.5:1，深色主题下数字不再是「只剩轮廓」）；**进度窗这一项分三批交付**，每批各自过「`-Task build -Target avalonia` 0 警告 + `-Task test -Target ui-tests` 全绿 + 本批涉及档位真机目视 + `-Task check` + 规则 3 文档 + 独立提交」五道门禁后才进下一批；CLI 解压后能打开目标文件夹；便携模式的临时文件不再写到系统 TEMP。

### 阶段 v0.5.10 —— 拖出给第三方文件管理器：标准虚拟文件 + 悬停切换区（约 41-64h）

> **2026-12-08 插队立项**：来自 [issue #97](https://github.com/mantis3d/MantisZip/issues/97)（OneCommander 双栏收不到拖出的文件）。判据第 3 条命中——「拖过去松手 → 光标变禁止 → 什么都不发生」是点了没反应级的失信 bug，而根因在同日探针实测中确证：今天的 `IDataObject` 只提供一条**私有字符串格式**（压缩包路径），Explorer / 桌面能收是因为它们看到私有格式后由**我们自己的覆盖层**拦截、由我们自己解压；认标准虚拟文件格式的第三方管理器于是什么都不做。
>
> **实测取证（2026-12-08，本机 Win10 22H2）**：只给纯虚拟文件（无 `CF_HDROP`）→ Explorer 与 Total Commander 都 `COPY(1)`，3 个文件字节一致；只给今天的私有格式 → 两者都 `NONE(0)`、0 个。修饰键（同一虚拟文件、同一落点）：不按 = `COPY(1)`、Ctrl = `COPY(1)` 可用、Shift = `MOVE(2)`（语义是移动，不采用）、**Alt = `NONE(0)` 不可用** —— Alt+拖拽被 Windows 占用为「创建快捷方式」，Explorer 在 Alt 下**根本不请求** `FileGroupDescriptorW` / `FileContents`。
>
> **2026-12-09 切换方式改判**：修饰键方案（Ctrl / 空格 / Tab / Alt / 右键 / 中键 / Fn）逐条排查后**全部排除**，改为 **悬停切换区**：拖拽中光标移回主窗口，覆层出两个矩形（`由 MantisZip 解压` / `交给目标程序`），滑进哪个停 150ms 就切到哪个，滑出去继续拖。默认仍是**我们自己解压**（与今天完全一致），不回去就感受不到变化。决定性理由：悬停区是唯一同时做到「不依赖键盘焦点、不需新 P/Invoke、带可见反馈」的方案 —— 修饰键无「边沿」语义且 `QueryContinueDrag` 由鼠标移动驱动（鼠标静止时不回调），右键/中键与 OLE 取消语义冲突（`CustomOleDragDrop.cs:170-177` 正靠它们实现取消）。**已用三轮真机探针验证**（机制 / 绘制成本 / 定时器粒度，见设计文档 §1.5），其中一条推翻原假设：切换区**不能**挂整窗覆层（1440p 整窗 25ms/帧 vs 独立小窗 1ms/帧）。
>
> **2026-12-08 排期变更**：本阶段占 **v0.5.10**（用户拍板「单独一阶段，不与 v0.5.9 的 Task 7 一次做完」）；原 v0.5.10 网页预览顺延 **v0.5.11**、原 v0.5.11 压缩任务队列顺延 **v0.5.12**、原 v0.5.12 新功能与债务顺延 **v0.5.13**。排在 v0.5.9 之后，因为蓝区依赖 v0.5.9 的 Task 7 先把覆层形态定下来（两者都改 `OverlayController` 与拖拽决策点，顺序反了要返工重画）。
>
> **2026-12-09 串行理由定稿**：两个阶段**不能并行、也不能换序**，争的是同一处代码的同一个决定（不是排期）。三条硬争用点：①同一个渲染路径 —— `OverlayController.cs:315` `OverlayRender` 今天把整段文字一次性画两遍，Task 7 要改成逐行画 + 逐行设色，蓝区是加在这套行渲染器上的分支；②同一个松手契约 —— `DragDropService.cs:44-47` `ExecuteAfterDropAsync` 一边加「哪套参数」、一边改成收 `(releaseDirectory, releaseStatus)`，同时改等于塞两个互不相干的东西进去；③同一可见性语义 —— Task 8.4 写死「认不出落点覆层仍在、『打开解压窗口…』是唯一可选格、不许静默丢弃」，任何「认不出就藏覆层」的写法都与它相反。**开工判据**：`OverlayRender` 已逐行化 + 条带四格真机可用 + `ExecuteAfterDropAsync` 能收参数 + 中性态不静默丢弃四条都满足（§4.5.4）。**另一条约束**：悬停切换区只对「我们解压」生效，「交给目标」固定用设置默认结构（`ExtractPreserveFullPath` / `ExtractRootMode`）—— 描述符被接收端取走后即被缓存，之后再切结构会造成「路径与内容错配」或 `lindex` 越界（验收 #31/#32）。
>
> **⚠️ 开工前必须确认的一件事（规则 2）**：分支——本阶段改 `MantisZip.Core/Utils/ArchiveEntryExtractor.cs` 与 UI 拖拽链路，建议整体走 `alpha`（与 v0.5.9 同分支，避免跨 `beta`/`alpha`）。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ① 标准虚拟文件格式（`FileGroupDescriptorW` + `FileContents`） | [drag-out-virtual-files.md](.omo/plans/未开始/drag-out-virtual-files.md) | 🔴高 | 15-23h | 同一个 `IDataObject` 额外提供文件组描述符与按 `lindex` 逐个供流的虚拟文件，目标程序把这次拖拽当成**真实文件拖拽**自己写盘，源端**不落临时文件**。Core 新增「解码进调用方 Stream」；≤64 MB 走 `TYMED_HGLOBAL`，更大走 `TYMED_ISTREAM`。**四个探针坑必须写成回归测试**：`tymed` / `dwAspect` 是位掩码（Explorer 传 `tymed=13` / `dwAspect=3`，按等号判断会回成「文件收下但内容空」）、自定义 `IStream` 易被读成全 0、`IStream` vtable 索引 `Read=3` / `Write=4`。**条目数按预算分档**（≤2000 全量、≤20000 限流 32、>20000 降级并写明原因），`FILEDESCRIPTORW` = 592 字节。先只 ZIP / 7z。清单 1-3 |
| ② 悬停切换区（独立小窗） | 同上 §4.5.1 | 🔴高 | 6-9h | `DragModeZoneOverlay` 独立小分层窗 + 30ms 轮询；**首帧只记基线**（起拖点必然在区内，否则一按就误切换）、**进入边沿**、**150ms 停留阈值**、75ms 预告高亮；颜色与文案在拖拽开始时从主题 / 本地化**快照**（GDI 拿不到 `DynamicResource`）；DPI 只换算一次。常显、主窗口水平居中靠上；**起拖时预判格式并把「交给目标」置灰 + 写原因**（不阻止起拖，§4.5.3）。清单 12-13 |
| ③ 覆盖层蓝区（目标自己执行） | 同上 §4.6 / §4.6.1 | 🟡中 | 5-7h | 整窗一层**淡蓝叠层**（`ThemeAccent` alpha **0.20**）+ 一行说明，与既有金 / 绿 / 红三色区分。**文字用主题前景色，不用白字**（叠层后白字仅约 1.2:1；实测浅色 15.04/4.96、深色 10.33/4.79 均过 AA）。**触发条件是「档位 == 交给目标」且 `dwEffect != NONE`**，不能只看 `dwEffect`（Explorer 悬停时也报 `COPY`，会误显示成蓝区）。拒收/降级走**覆层原因行 + 状态栏 10 秒复述**，不弹窗。清单 7 |
| ④ 交付进度窗 + 设置项 + 三语文案 + 文档 | 同上 §4.4 / §4.7 | 🟡中 | 8-13h | 交付进度（区间并集计数、按需开窗、暂停/取消、**30 秒空闲回收且不报成功**）；设置项 `DragOutUnrecognizedTarget`（认不出落点：交给目标 / 回退到选择目录，默认交给目标）同一次提交内接线（规则 23）；三语文案含降级原因。清单 8-11 |
| ⑤ 决策点接缝 + Ctrl 加速器 | 同上 §4.5 / §4.5.2 | 🟡中 | 7-12h | `CustomDropSource` 加 `sourceHandlesRelease` 回调、`EnumFormatEtc` 扩成三条并按 `Available` 裁剪、`GiveFeedback` 透 `dwEffect`；`ExecuteAfterDropAsync` 改收 `(releaseDirectory, releaseStatus)` 删掉内部二次检测；`_dragCancelled` / `_targetTookOver` 分离。Ctrl 语义定死为「临时覆盖」（`实际档位 = Ctrl按下 ? 交给目标 : 悬停档位`），从拖拽**进行中**的帧读 `grfKeyState & MK_CONTROL`（松手那帧只带 `0x0020`）。清单 4-6 |

> **v0.5.10 验收口径**：ZIP 里选 3 个文件拖到 **OneCommander 右栏**与 **Total Commander** 都直接落入、不弹选择器、SHA-256 与源一致；拖到 Explorer / 桌面且**不动切换区**时与今天完全一致（我们自己解压、落点正确、**无蓝区**）；滑进「交给目标程序」停 150ms 后出蓝区、松手由 Explorer 自己写文件；**从文件列表起拖的第一帧不产生任何切换**；快速划过切换区不切换；150% / 200% 缩放下高亮区与光标严丝合缝；深色主题下切换区不是白块；认不出的窗口按设置项分别走「交给目标」与「解压设置窗」两条路；无密码的加密包**不出现写了一半的坏文件**（表示阶段就退回私有格式）；7z 固实包多选串行交付、暂停/恢复有效；拖拽途中 Esc 不落盘且不显示进度窗；目标收到数据后不再回来读时窗口 30 秒自行关闭且**不报成功**。
>
> **明确不做**：临时落盘再走 `CF_HDROP` 的退路、RAR / tar / gz 的虚拟文件（走「回退到选择目录」并给原因）、第三方程序的私有接口适配、虚拟文件的写入侧（我们是只读源）、改 v0.5.9 的主从式参数条带（那是「我们执行」那一半）、改整窗覆层的刷新率（它 1440p 上 25ms/帧是既有状况，本阶段不动）。

### 阶段 v0.5.11 —— 网页类内容预览：HTML 兄弟资源 / MHT / CHM（约 15-24h）

> **2026-11-12 插队立项**：来自 issue #79（`.HTM 及 .MHT 及 .CHM 预览`）。判据第 3 条命中——`HTML 预览丢图丢样式` 是**点了没反应级**的失信 bug（用户看到的是一张没有样式、没有截图的裸网页），而 `.mht` / `.chm` 两个格式的可行性已用样本实测确认（详见设计文档 §1.2–1.3）。
>
> **2026-11-27 排期变更**：本阶段从「（待定版本号）」升为 **v0.5.10**（用户指令）；原 v0.5.10 压缩任务队列顺延为 **v0.5.11**，原 v0.5.11 新功能与债务顺延为 **v0.5.12**。**2026-12-08 再递延**：同日立项的「拖出给第三方文件管理器」占 v0.5.10，本阶段改为 **v0.5.11**，其后两段各再 +1。排在 v0.5.9（拖拽收尾）之后，因为 issue #79 的「丢图丢样式」是点了没反应级的失信 bug，而队列没有外部用户阻塞。
>
> **2026-11-27 追加**：`progress-bar-segments.md`（进度条分段着色，3-4h）从 v0.5.9 **后推一个版本到本阶段**（用户指令）。阶段总工时 12-20h → **约 15-24h**。
>
> **⚠️ 开工前必须确认的一件事（规则 2）**：分支——①虽是 bug，但为避免同一批改动跨 `beta`/`alpha` 两分支，建议整体走 `alpha`。（原「本阶段没有确定版本号」已由 2026-11-27 的排期解决。）

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| ① HTML 兄弟资源打包（修「丢图丢样式」） | [html-mht-chm-preview.md](.omo/plans/未开始/html-mht-chm-preview.md) | 🟡中 | 6-9h | 新增 `PreviewAssetBundler`：用 HtmlAgilityPack 收集被引用的相对路径资源，经 `ExtractEntriesAsync` + `outputPathOverrides` **按原相对结构**解压到临时 bundle 目录，再**剥掉 `crossorigin` / `integrity`**后导航。两个根因缺一不可（只解单条目 + `crossorigin` 在 `file://` 下被 CORS 拒）。顺带修 `MaxTextPreviewBytes`(1MB) 误判闸门 → `MaxPreviewFileSize`。样本实测：12.6 MB 整包 → 只解被引用的 6.69 MB |
| ② `.mht` / `.mhtml` 预览 | 同上 §3.2 | 🟢低 | 2-3h | 新增 `FileFormat.Mht` / `PreviewType.Mht`；落盘**保留 `.mht` 后缀**后 `file://` 直导航；**绝不注入 CSP meta**（会破坏 multipart 结构）。样本 9.5 MB 整页正常。天花板已登 **KI-023**（Chromium MHTML 限制，不承诺第三方旧 MHT） |
| ③ `.chm` 当只读容器打开 | 同上 §3.3 | 🟡中 | 4-8h | `ArchiveFormat` 加 `Chm` + `SevenZipEngine.CanHandle` 认它（`CanAdd`/`CanDelete` 保持只认 SevenZip ⇒ 天然只读）；`ArchiveExtensionCatalog` 加一行自动带动设置页/关联/对话框筛选；`ITSF` 魔数 + `.chm` 扩展名；过滤 `#`/`$` 开头的系统条目。仓库自带 `7z.dll` 26.00 实测可读（296 条目 405 ms），零新依赖；7z.dll 不支持时给明确提示 |
| 进度条分段着色 | [progress-bar-segments.md](.omo/plans/未开始/progress-bar-segments.md) | 🟡中 | 3-4h | **2026-11-27 从 v0.5.9 后推至此**（用户：「把 progress-bar-segments.md 这个计划往后推一个版本」）。按批处理项状态着色（红=失败 / 绿=成功 / 青=跳过 / 蓝=进行中），新建 `Controls/SegmentProgressBar.cs`，动态预算制缝隙 `gap = min(2px, 宽 × 0.15 / (N-1))`。**落点是独立总进度条**（`:1190-1195`），与上一阶段底纹版互不冲突（底纹只在「完整」档、分段条服务其他三档）；原依赖 `parallel-compress-plan-d` 的布局前提，D 仍在 B 档 ⇒ 先做「按当前布局着色」的兼容版 |

> **v0.5.11 验收口径**：压缩包里选中 `.htm` → 页面带样式、GIF 能看、徽章能显示；选中 `.mht` → 整页渲染；选中 `.chm` → 像压缩包一样打开、条目树干净、可整包解压、不能加/删条目；进度条按批处理项状态分段着色（成功绿 / 失败红 / 跳过青 / 进行中蓝），失败一批时能一眼看出哪些红了；以上遇到「7z.dll 不支持 / MHTML 白屏 / 段数过多缝隙消失」都只是**给出原因**，不崩、不静默。
>
> **明确不做**：CHM 阅读器（首页 + TOC 侧栏，D 档单独立项）、新增 HTML 安全开关（沿用现有 `AllowJavaScript` / `AllowExternalResources`）、`WebResourceRequested` 网络层拦截。

### 阶段 v0.5.12 —— 压缩任务队列（P0–P2，约 18-26h，维持原计划）

> TeraCopy 式串行队列：多选/批量压缩不再并发弹多个进度窗，而是一条队列逐个跑；单任务失败不中断整批，失败行显示原因、可单独重试。
> **只做单进程队列**（GUI 内触发）。跨进程并入同一队列（CLI / 资源管理器右键）属 P3，与「引擎移出 UI 线程」同批，留在 B 档。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| P0 串行队列 | [compress-job-queue.md](.omo/plans/未开始/compress-job-queue.md) | 🟡中 | 4-6h | `Models/CompressJob.cs` + `Services/CompressJobQueue.cs`（无 UI 的调度器）+ 入队接缝（`Views/MainWindow.axaml.cs:295` 的 `await dialog.RunConfirmedAsync(...)` 改为入队后立即返回）+ 进度窗标题「第 N/M 个任务」。**入队只许用设置窗返回的 `ConfirmOutcome<CompressSettings>` 载荷**（规则 20，禁止弹窗后回读） |
| P1 队列窗 | 同上 | 🟡中 | 8-12h | 常驻 `Views/JobQueueWindow.axaml` + `ViewModels/JobQueueViewModel.cs`：任务列表（输出名 / 源数量 / 状态 / 进度 / 取消）+ 底部「暂停全部 / 取消全部 / 清除已完成」。**新窗口必须一开始就 `x:CompileBindings="True"` + `x:DataType`**，并纳入 `-Task guards` 第 9 条 `compilebindings` |
| P2 失败隔离与弹窗归属 | 同上 | 🟡中 | 6-8h | 失败行显示原因 +「重试」（复制 job 重新入队）；冲突 / 密码弹窗 owner 从 `ProgressWindow.CurrentVisible` 静态单例改为会话级引用 |

> **v0.5.12 验收口径**：多选 3 个源压缩只出现**一条**队列、进度窗标题显示「第 N/M 个任务」；单任务失败时整批继续，队列窗对应行标红并给出原因、可单独重试；压缩入口点「确定」后立即返回，按钮不再等整轮跑完。进度紧就把 P2 裁成「只显示失败原因、不做重试」（约 4h，总 16-22h）。

### 阶段 v0.5.13 —— 新功能与债务（约 22-30h，滚动，未排具体日期）

> **2026-11-04 移入**：卡片元数据与 AXAML 编译绑定原先排在 v0.5.7，随「风险优先」重排整体后移。v0.5.12 的队列窗会强制开编译绑定，存量迁移可以慢慢来，不阻塞发布。**2026-11-11 追加**：Office 预览切片 3 也从 v0.5.7 后移进本阶段。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| 预览取数层内存优先（切片 3：Office） | [preview-memory-first.md](.omo/plans/已完成/preview-memory-first.md) | 🟡中 | 5-7h | Office 各 `*.Open(Stream)`（`SpreadsheetDocument` / `WordprocessingDocument` / `PresentationDocument`），字体明确豁免。三者本来就在解析完整文档，省下的只是落盘。2026-11-11 从 v0.5.7 后移至此 |
| 卡片元数据（全卡头部窗口 + 小文件整条兜底） | [card-metadata-head-window.md](.omo/plans/未开始/card-metadata-head-window.md) | 🟡中 | 12-16h | 平铺 / 内容布局里**所有**候选卡显示 2–3 行格式元数据（音频 / 视频 / 字体 / 可执行 / PDF / Office / BT 种子 / SQLite / ISO）；取数改成「读条目头部 256 KB → 解析」，小文件（≤2 MB）整条兜底、视频尾段（≤10 MB）补 moov；6 组开关在「设置 → 外观 → 缩略图」第 4 张卡片 |
| AXAML 编译期绑定（渐进式开启 `x:CompileBindings`） | [axaml-compiled-bindings.md](.omo/plans/未开始/axaml-compiled-bindings.md) | 🟡中 | 10-14h | 2026-11-26 实测：`src/` 下 55 个 `.axaml`，**0 个**开 `x:CompileBindings="True"`（38 个文件显式写 `False`），13 个有 `x:DataType`；`compilebindings` 守卫**尚未建**（现有 12 条守卫里没有它）。渐进三批推进 + 新守卫（只约束新增与已迁移文件） |
| 缩略图/图标缓存与列表惰性分批（v0.5.6 缩略图功能性能债） | [thumbnail-list-cache-virtualization.md](.omo/plans/未开始/thumbnail-list-cache-virtualization.md) | 🟢低 | Phase 1 **2-3天** | 2026-11-06 立项（`file-list-thumbnails` 实施记录里三条已知改进口子）：①缩略图缓存跨包/跨目录共享（构造参数已具备，切包丢缓存）②ICO 列表图标 LRU 缓存（筛选每敲一字重读最多 20 个 ico）③平铺/内容布局分批惰性铺条（每批 200、滚动到底追加），作为无虚拟化的缓解；Phase 2 真虚拟化面板（自写 VirtualizingPanel）留档，待 Phase 1 QA 后由用户单独决策，未明确决策不得开工。**暂缓**：被下条 UX 修复先做 |
| 预览「显示内容」开关 | [preview-show-content-toggle.md](.omo/plans/未开始/preview-show-content-toggle.md) | 🟢低 | 2-3h | **v0.5.13 尾部缓冲**（进度紧就退回 B 档）：预览面板顶部加一个「显示内容」开关，让用户能在大文件预览卡顿时临时关掉内容区只看元数据 |
| 提取日志与解压「后悔药」 | [extract-journal-undo.md](.omo/plans/未开始/extract-journal-undo.md) | 🟡中 | 3-4h | **v0.5.13 尾部缓冲**（进度紧就退回 B 档）：记录每次解压的落点与覆盖情况，支持事后按记录撤销一批刚解压出来的文件 |

> 剩余 2 项（上两行）为 v0.5.13 尾部缓冲：进度紧就退回 B 档。原在此列的「压缩文件名模板」已于 2026-11-11 升入 v0.5.7。

### 阶段（待定版本号）—— 输入控件可编辑态视觉区分（插队，约 8-13h）

> **2026-11-13 插队立项**：来自 issue #86（`可编辑输入框使用区别于禁用态的底色（全应用）`）。判据第 3 条命中——实测「可编辑 / 禁用 / 只读 / 悬停 / 焦点」**五态同一像素值**（浅 `#F5F5F5`、深 `#1E1E1E`），用户按 Windows 习惯把灰底读成 Disabled 是必然结果，不是观感偏好。
>
> **⚠️ 开工前必须确认（规则 2）**：版本号归属未定（并入当前 v0.5.7 / 单开新阶段号需改 6 处版本号）；守卫与 44 处死代码是否与视觉修复同批，见设计文档 §9。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| 输入控件可编辑态与禁用态视觉区分 | [input-control-surface.md](.omo/plans/未开始/input-control-surface.md) | 🟡中 | 6-9h | 根因是 `App.axaml:353` 的全局 `Style Selector="ScrollViewer"` 命中输入控件模板内部那个 ScrollViewer，盖住了 `Border#PART_BorderElement`（`App.axaml:67-70` 那条本该设底色的样式因此从上线起就没生效过）。修法：一条 `TextBox /template/ ScrollViewer { Background=Transparent }` 同时修好 TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox / 密码框 + 新增 4 个输入态主题键 + 浅色阶梯整体压暗一档（窗 `#F5F5F5→#EFEFEF`、卡 `#FFFFFF→#F7F7F7`），使「输入 vs 卡片」从 1.00 提到 1.07、边框对比度达 WCAG 3:1。顺带处理 9 处内联无边框只读框（新增 `Classes="flush"`） |
| 样式守卫 `inputbg`（规则 4）+ 死代码清理 | 同上 §6.2 | 🟢低 | 2-4h | 守卫：`App.axaml` 必须留有「ScrollViewer 透明 + disabled 底色」两条（被误删即失败）+ 输入控件标签上禁止逐控件设 `Background`/`BorderBrush`（豁免表双向核对）。前置：全仓 62 处显式 `Background` 里 TextBox 37 / NumericUpDown 7 是**实测无效的死代码**，须先删或进豁免表，否则守卫一上线就红 |

> **本阶段验收口径**：压缩设置窗「输出路径 / 档案名」等输入框在浅深两主题下「可编辑 / 悬停 / 焦点 / 禁用」四态一眼可辨，且禁用态仍是灰；进度窗状态行、错误摘要、地址栏编辑态等高亮语境仍是「隐形文字」而不是白块；PPTX 预览画布仍为纯白；主窗口列表 / 预览面板 / 设置页在压暗后没有出现同色断层。
>
> **明确不做**：输入控件配色的设置项或主题预设、`ThemeButtonBg`/`ThemeBorder`/强调色改动、「禁用态整块隐藏」改造、`App.axaml` 样式组织重构。

---

## B 档 —— 有价值，排队（不排期）

> **2026-11-04 调整**：③冲突策略（含 KI-012 修复）因是数据丢失级失信 bug，升入 **v0.5.7**；④卡片元数据与 AXAML 编译绑定从 v0.5.7 后移到 **v0.5.13**。
> 
> **2026-10-29 用户调研后调整**：①**降级进本档**：压缩包内重命名、编辑操作序列（暂存区）、自包含体积优化——前两项是引擎级改造（每天用得少、但复写整包的回归风险大），暂不占发布窗口；体积优化与现有依赖（SkiaSharp / ImageSharp / OpenXml / Sqlite / PdfPig / WebView）矛盾，收益被高估。②**升入 A 档**：文件列表缩略图、文件选择器内嵌、骨架态进度计数器（见上方各阶段表）。③接缝（规则 20）已完成，内嵌选择器不再需要等它。

| 功能 | 设计文档 | 难度 | 工时 | 说明 |
|---|---|:--:|:--:|---|
| 压缩任务队列 · P3 跨进程 + P4 持久化 | [compress-job-queue.md](.omo/plans/未开始/compress-job-queue.md) | 🔴高 | 28-40h | 2026-10-30 拆分：P0–P2（单进程串行队列 + 队列窗 + 失败隔离）已排入 v0.5.12；本行只剩 P3（GUI 单实例互斥 + 队列管道协议 + 引擎移出 UI 线程，与「真暂停」同批）与 P4（队列持久化 / 拖拽重排 / 压缩后校验） |
| 压缩包内重命名条目（引擎级，零重压缩） | [archive-rename-entry.md](.omo/plans/未开始/archive-rename-entry.md) | 🟡中 | **8-10h** | 2026-10-28 从 S 档移回 A 档，2026-10-29 降 B 档。ZIP 走 copy-mode **只改名字字节、压缩数据原样搬运**，7z 走 `ModifyArchive` 就地删 + 单条追加，tar.gz 明确不支持。它是「暂存区」的地基，将来与暂存区**同批做** |
| 压缩包编辑操作序列（暂存区 + 批量提交，含 P2/P3 增强） | [archive-edit-operation-sequence.md](.omo/plans/未开始/archive-edit-operation-sequence.md) | 🟡中 | P1 **12-16h**；P2/P3 **8-12h** | 删除/重命名先入内存队列，列表立刻反映（虚拟视图），点「应用」或关窗时**一次性**提交：ZIP 一次 `RewriteAsync`、7z 一次 `ModifyArchive` + 追加（现状每编辑一次就整包重写）。P2/P3 = 拖拽移动/移动到…、队列级 undo/redo、提交目标改为「另存为新包」。**硬依赖上面的重命名提供 rewriter rename 通道** |
| 自包含体积优化（第一步） | [selfcontained-size-optimization.md](.omo/plans/未开始/selfcontained-size-optimization.md) | 🟡中 | 4-6h | 目标已改写：原「降至 20–25MB」与现有依赖矛盾，激进修剪会打穿预览。第一步只做测量基线 + 验证保守修剪可行性，目标区间 60–90MB。若确认只发 SelfContained 包，优先级上调 |
| ZIP 多线程压缩方案 D（自适应 + 多线程） | [parallel-compress-plan-d.md](.omo/plans/未开始/parallel-compress-plan-d.md) | 🟡中 | 4-5h | 收口已做完 80% 的压缩加速叙事。**半成品选项比没有选项更糟**（用户会以为没生效），建议有空档就尽早取 |
| ZIP 多线程压缩方案 A（分组并行 + 多级别） | [parallel-compress-plan-a.md](.omo/plans/未开始/parallel-compress-plan-a.md) | 🟡中 | 6-8h | 按级别分组 → 各组独立 ZipWriter 并行 → 合并。**依赖方案 D 完成** |
| 压缩预估（Compression Estimator） | [compression-estimator.md](.omo/plans/未开始/compression-estimator.md) | 🟡中 | 14-18h | 🔶 比率表/格式目录/自适应规则模型已完成，**估算器本体未开始**（`grep Estimator` 命中 0）。含压缩前查表/采样标准/可选精确预估 |
| 压缩中 ETA 增强 | [runtime-eta.md](.omo/plans/未开始/runtime-eta.md) | 🟡中 | 5-7h | 🔶 基础 ETA 已实现（EMA 速度 + 单档案剩余 + 暂停冻结）；本计划补先验速度融合、批处理总剩余、收尾文案 |
| 文本预览语法高亮 | [text-preview-syntax-highlighting.md](.omo/plans/未开始/text-preview-syntax-highlighting.md) | 🟡中 | 4-5h | 📋 计划已重写为 Avalonia 版（原 AvalonEdit 方案废弃），**代码未实施**（csproj 无 AvaloniaEdit/TextMate）。AvaloniaEdit + TextMate + 三级语言识别 |
| 嵌入缩略图预览 | [embedded-thumbnail-preview.md](.omo/plans/未开始/embedded-thumbnail-preview.md) | 🟢低 | 2-3天 | MetadataExtractor(RAW) + Shell API 两层提取嵌入缩略图；是「文件列表缩略图」的进一步扩展（列表缩略图已升入 v0.5.6），建议拆开做 |
| 文件过滤与文件列表筛选数据统一 | [unify-file-filter-data.md](.omo/plans/未开始/unify-file-filter-data.md) | 🟡中 | 8-12h | 📋 计划文档是 WPF 期产物，实施前须按规则 11 转 Avalonia。目标：`FileFilterCriteria` 扩展 `TextSearch`/`ExcludeText`/`TextMatchMode`，删除 `SearchFilters` + `ArchiveFilter.ApplyFilters()`（`MainWindowViewModel.Navigation.cs:309` 仍在用旧模型） |
| RAR 压缩（外置 rar.exe） | [rar-compression.md](.omo/plans/未开始/rar-compression.md) | 🟡中 | 8-10h | 通过已安装的 WinRAR 实现 RAR 压缩（含 SevenZipEngine 注册冲突处理）。公开用户会问，但依赖外部程序 |
| 压缩/解压配置预设 | [compress-preset.md](.omo/plans/未开始/compress-preset.md) | 🟡中 | 3-4h | 命名预设保存全部设置 |
| 元数据显示位置可选（侧边面板 / 正文区） | [metadata-display-location.md](.omo/plans/未开始/metadata-display-location.md) | 🟢低 | 6-8h | 📋 2026-10-31 用户讨论后定案、待启动。exe 预览正文区只有条目名标题、大片空白，信息全在右侧面板；按类型加「显示位置」，选正文区时「程序信息」搬到正文区竖排渲染、面板只留「文件信息」。**只对没有其它正文内容的格式开放**（当前仅 `pe`），默认侧边面板、老配置不动 |
| 解压时同时解开内层压缩包（递归嵌套解压） | [nested-archive-extract.md](.omo/plans/未开始/nested-archive-extract.md) | 🟡中 | 16-22h | 📋 2026-11-05 用户逐项定稿、待排期。内层包解到同名子目录（原包保留）、递归可配深度默认 3（1-10）、只认 `.zip/.7z/.rar/.tar/.gz/.tgz/.tar.gz` 白名单（不做魔数，避开 Office/EPUB）、密码走外层→密码库→弹一次窗、冲突沿用本次策略（`ask` 也弹）、失败跳过并汇总、**5 处入口全覆盖**（对话框 / 三条原地解压 / 拖拽 / CLI）、深度 + 500 包 / 100GB 双硬上限。新增独立 `NestedExtractRunner` + Core 策略/扫描器，不改引擎契约
| Winget 发布 | [winget-publishing.md](.omo/plans/未开始/winget-publishing.md) | 🟢低 | 1-2h | 发布到 Windows Package Manager 社区仓库；首次手动提交后 CI 自动化。公开用户的分发入口，1-2h 的性价比极高。**2026-11-26 从历史恢复**：2026-11 那次「A 档改为按版本阶段交付」的重排（`ef833898`）把它从表里丢了，计划文件本身完好（0/6） |
| 内容视图信息区多列化（槽位网格 + 逐槽位开关） | [content-info-grid-layout.md](.omo/plans/未开始/content-info-grid-layout.md) | 🟡中 | 9-12h | 📋 2026-12-07 用户逐项拍板、待排期。**呈现层基础设施**：Content 右侧信息区从「纵向四行」改 `UniformGrid` 槽位网格（横向自适应 1–3 列），实测行高 155px → **144px（−7%）**，容量 4 → 6 项（三列三行可放 8），因为行高被 128px 缩略图托底、不再由文字驱动。开关从 8 个 bool **直接换成**「每槽位一个开关」（`TileInfoSlots` / `ContentInfoSlots` 两个 `List<string>` + 一次性迁移）。顺带抽 `CardInfoSlot` 控件，把重复 4 遍的「76px 标签列 + 双数据条」与那段崩溃告警注释收成一处。**Tile 布局本轮不动**（用户拍板：卡片 128+16 无横向空间）。为 #90 / card-metadata / 像素尺寸 / 音频时长等后续字段腾位置，**建议先于 #90 落地** |
| 条目信息列：按格式自动隐藏不可用列 | [format-aware-column-visibility.md](.omo/plans/未开始/format-aware-column-visibility.md) | 🟡中 | 6-8h | 📋 2026-12-03 用户逐项定案、待排期。**基础设施型**：把 `window.json` 里「用户偏好」与「生效值」拆开（现在 `ColumnStateDto.Visible` 一个 bool 兼任两者，直接自动隐藏会在关窗时污染用户偏好），加视图菜单开关（默认开），不支持的列从列头右键菜单**消失**（不置灰）。判定**按格式不按条目**（同包混合加密条目必须逐条显示，那是 #90 的价值）。`.7z`/`.tar`/`.gz` 隐藏「压缩后大小」「压缩率」，Tar/GZip/ISO 隐藏「加密方式」「压缩方法」。卡片行同步跟随。**建议先于 #90 落地**，之后每加一列都受益 |
| 条目列显示加密方式 / 压缩方法与常用条目信息（issue #90） | [archive-encryption-method-column.md](.omo/plans/未开始/archive-encryption-method-column.md) | 🟡中 | 17-22h | 📋 2026-11-27 用户选「完整」方案、2026-12-03 追加三项后待排期。详情新增**五列**「加密方式」「压缩方法」「CRC32」「条目注释」「文件名编码」（默认隐藏）+ Tile/Content 卡片各两行（仅加密方式/压缩方法，默认关）。**信息是条目级的**（已实测同包可并存 AES-256 / ZipCrypto / 明文）。ZIP 自解析中央目录 `flags` bit0 + extra `0x9901` 取 AES-128/192/256（SharpCompress 拿不到强度）；7z/RAR 用 `ArchiveFileInfo.Method`，7z AES 恒 256、RAR 按包版本推（RAR4→AES-128、RAR5→AES-256）。CRC32/条目注释/文件名编码**复用同一次中央目录解析**零额外 IO（注释现在被 `ZipBinaryRewriter.cs:246` 丢弃、编码可由 `CdEntry.Flags` bit11 判定）。Tar/GZip/ISO 留空；加密文件头的包保持既有「列不出条目」行为 |
| 工具栏图标禁用态（按钮变灰时图标一起变淡） | [toolbar-icon-disabled-state.md](.omo/plans/进行中/toolbar-icon-disabled-state.md) | 🟢低 | 1-2h | 📋 2026-12-03 主体已随 `beta` 落地（`App.axaml` 的 `Button:disabled PathIcon` / `ToggleButton:disabled PathIcon`，Opacity 0.38）。issue #82 第 2 条。**为什么用 Opacity 不用 Foreground**：全仓 256 个 `PathIcon` 里有 226 个内联了 Foreground（LocalValue 压过 Style setter），且 `icon-theme-infra` 的彩色描线图标会被统一前景色涂平。剩：实机 GUI 验收 + 图标包落地后回归


---

## 进行中 —— 3 条计划（1 条已排入 v0.5.9，2 条待排 / 已在做）

> 2026-11-04 清账：7z solid 批量解压、选中条目批量解压、文件名代码页三条的代码与实测均已通过，已归档进「已完成」（HDD 真机复测仍列为 v0.5.6 发布前手工项）；预览扩展剩余部分、浮动面板、注释编码 Phase 2 三条转入「已冻结」；可插拔预览模块转「已归档」。2026-11-13：智能解压两档并入 v0.5.8 第二项，本表加一行。
> 2026-11-26：picker-new-folder（v0.5.6）、picker-address-two-rows（v0.5.6）、default-filename-template（v0.5.7）、embedded-default-settings（v0.5.7）、shell-menu-disappear（v0.5.7）五条已随版本发布，2026-11-26 一并归档进「已完成」；本表由 7 条减为 3 条（都是真正未完成的计划）。2026-11-26：issue #91 的 WinZip AES 读取解密层已完成并归档（只做读取侧，不碰「自研 ZIP 引擎」冻结项）。2026-11-27：issue #92 的写入侧（占位密码 + 就地换密钥）与 #91 引入的内层压缩方法回归已完成并归档，并入 v0.5.8 同批交付。2026-11-27：issue #87（密码相关默认值可配置）已完成并归档，并入 v0.5.8 第四项。

| 功能 | 设计文档 | 已做 | 剩余 | 我的建议 |
|---|---|---|---|---|
| 拖拽直接解压 · 视觉层收尾 | [drag-drop-direct-extract.md](.omo/plans/进行中/drag-drop-direct-extract.md) | 主体 Task 1–6 ✅（自实现 OLE 拖拽 `CustomOleDragDrop` + `OverlayController` 三色覆盖层 + 落点检测 + 拖拽后统一走 `ExtractFlow`） | **Task 7 视觉层未实施**（`DragPreviewPopup.cs` 现实上不存在且方案已废弃 ⇒ 2026-11-27 改为「主从式多投放区」）+ Task 8 手工验收 | **已排入 v0.5.9（22-30h）**：唯一带「拖了没反应」风险的半成品，优先收尾 |
| 压缩加速三开关 UI 收敛 + 魔数检测/自适应规则 | [adaptive-compress-ui-convergence.md](.omo/plans/进行中/adaptive-compress-ui-convergence.md) | Phase 1 ✅ / Phase 2 主体 ✅（Task 9-11；SSOT 统一到 `ZipEntryClassifier`、`AdaptiveRuleMatcher.ResolveLevel` 唯一决策入口、仅存储格式并入规则、MT 提示、CLI 开关） | Task 12 本机基准测试 UI、Task 13 组数定标 | **收尾**（1-2h）：不补就是文档里长期留个「P1 完成但没做完」，可搭 v0.5.9 碎片清仓 |
| 新增压缩格式（BZip2/XZ/Zstd/Brotli + 7z.dll 只读） | [new-format-support.md](.omo/plans/进行中/new-format-support.md) | Core 侧 TAR 裸格式 / GZip 单文件压缩 + 文件关联已就绪 | UI 压缩格式下拉未放开；BZip2→XZ→Zstd→Brotli；7z.dll 只读格式 | **只做前半**：UI 下拉放开 + 7z.dll 只读解锁（读取做稳）；BZip2/XZ/Zstd **创建**无限期延后。待排（估 6-8h），不急 |

---

## 已冻结 —— 暂不投入（附解冻条件）

| 功能 | 设计文档 | 原估工时 | 冻结原因 | 解冻条件 |
|---|---|:--:|---|---|
| 图标主题系统①基础设施（IconView + DrawingImage 迁移） | [icon-theme-infra.md](.omo/plans/未开始/icon-theme-infra.md) | 22-28h | **A 套零视觉差异**——纯契约迁移（`Geometry`→`DrawingImage`），用户看不到任何变化 | 出现「必须支持外部图标包」的真实需求；且先完成 `icon-normalization` |
| 图标主题系统②导入包 + 单图标覆盖 + 设置 UI | [icon-theme-packs.md](.omo/plans/未开始/icon-theme-packs.md) | 26-34h | 依赖①；且「导入第三方图标包」不是当前目标用户群的需求 | ① 完成且有用户提交图标包 |
| 图标主题系统③C/D/E/F/G 内容生产 + IconGen 多套 | [icon-theme-sets.md](.omo/plans/未开始/icon-theme-sets.md) | 24-34h | 要产出 6 套图标资产；单人工具做「图标市场」是审美项目不是产品项目 | ② 完成且确认要做多主题 |
| 快速预览与渐进式加载（三种预览模式） | [preview-quick-modes.md](.omo/plans/未开始/preview-quick-modes.md) | ~25h | 预览体系已经很深，三模式是「复杂大于收益」。其「§3.3 提取策略：内存 vs 硬盘」子项已**单独立项**为 [preview-memory-first.md](.omo/plans/已完成/preview-memory-first.md) 并进 S 档 | 若解冻，**只做「快速模式」最小版**（渐进渲染部分，取数层已由 preview-memory-first 承担） |
| 自研 ZIP 引擎（Per-entry + AES-256） | [custom-zip-engine.md](.omo/plans/未开始/custom-zip-engine.md) | 5-6天 | 零依赖自研 ZIP+AES 是高风险区（项目刚吃过 copy-mode 注释损坏的亏）；per-entry 能力应优先用现有依赖实现 | 现有依赖确实做不到 per-entry 级别控制时 |
| 插件生态（.mp 市场 + 宿主安装器/运行时） | [plugin-ecosystem.md](.omo/plans/未开始/plugin-ecosystem.md) | 44-64h | Publisher 侧已独立实现（47+8 测试通过），**宿主侧为 0**；无用户基数支撑市场 | 有第三方明确要做插件 |
| 跨平台移植（macOS / Linux） | [cross-platform-port.md](.omo/plans/未开始/cross-platform-port.md) | 6-8周 | 📋 **2026-10-24 确认：暂不投入（「想想」）**。这是战略选择不是功能。WPF→Avalonia 迁移已完成，剩余为 macOS/Linux 适配 | 决策上要做跨平台时，**先花 1 天做可移植性体检**（Win32 依赖隔离成接口 + linux CI 只跑 Core 测试），再决定是否投 8 周 |
| Win11 一级右键菜单 | [win11-first-level-menu.md](.omo/plans/未开始/win11-first-level-menu.md) | 1-2周 | 需 MSIX sparse package + 签名，**成本被低估**；现有 Inno 安装的右键菜单已可用 | 打包链路支持 MSIX 签名后 |
| 压缩包管理器（历史/标签/目录树） | [archive-manager.md](.omo/plans/未开始/archive-manager.md) | 2-3天 | SQLite 持久化 + 独立窗口，收益可疑（解压软件不需要「资料库」） | 有用户明确要求历史管理 |
| 扩展预览格式支持（剩余：LNK/DBF/EPUB/字幕/STL + 插件化） | [preview-extended-formats.md](.omo/plans/进行中/preview-extended-formats.md) | 3.5/6 阶段已落地 | 已有预览深度已超出用户预期；Magick.NET / LibVLC 插件化是成本黑洞 | 用户点名要 LNK/EPUB 等具体格式时，只做该格式的最小支持 |
| 浮动/停靠预览面板（浮动独立窗 + 边缘吸附） | [floating-preview-panel.md](.omo/plans/进行中/floating-preview-panel.md) | 四位置停靠已落地 | 停靠已覆盖 90% 场景，浮动窗是「复杂大于收益」 | 有多屏用户明确要「预览浮到主窗之外」时 |
| 文本/ZIP 注释回退编码策略 Phase 2（可配置回退代码页） | [text-fallback-encoding-policy.md](.omo/plans/进行中/text-fallback-encoding-policy.md) | Phase 1 已完成 | 现实现覆盖主场景（严格 UTF-8 → GB18030 → 宿主 ANSI） | 有真实用户报告注释乱码时再定 |


---

## 依赖链与联动

```
intent-execution-seam（S，已完成 2026-10-26）── 软前置 ──▶ 所有「新增 UI 入口」类计划
                                    （embedded-file-picker 已于 v0.5.5 排期，前提已满足）

archive-rename-entry（B）── renameMap / RenameEntriesAsync ──▶ archive-edit-operation-sequence（B，暂存区）
                                    （两者同批做：先 rewriter rename 通道，再暂存区复用）

icon-normalization（S，已完成 2026-10-26）──── 前置 ──▶ icon-theme-infra（冻结）──▶ packs ──▶ sets

parallel-compress-plan-d ── 前置 ──▶ parallel-compress-plan-a

compression-estimator ── 可选前置 ──▶ runtime-eta（无先验时行为与现状一致，零返工）

preview-memory-first（S，已完成 2026-10-28）── 取数层复用 ──▶ file-list-thumbnails（v0.5.6，缩略图复用同一 head 缓存）

progress-window-conflict-policy（**v0.5.7**）── Phase 3 接线 ──▶ 修复 KI-012（三条原地解压路径恒静默覆盖）；rar-compression（B 档）的冲突体验同批受益

parallel-compress-plan-d ── 布局前提 ──▶ progress-bar-segments（**已排 v0.5.11**；D 仍在 B 档 ⇒ 先做「按当前布局着色」的兼容版，D 落地后补分段）
filename-template（**v0.5.7 第二项**）── 命名收敛在 CompressPathPlanner ──▶ 预览树 / 三入口 / CLI 共用同一渲染结果（将来 archive-rename-entry 的「另存为」命名可复用）

NuGet 升级（SharpCompress ≥0.49.0）── 联动 ──▶ selfcontained-size-optimization（B 档，TrimmerRootAssembly 需随升级更新）
```

补充说明：

- `cross-platform-port` 已冻结。**唯一保留的纪律**：新增代码不要加深 Win32 耦合（新增平台相关调用时，优先走已有抽象或加一层接口）。
- `rar-compression` 为软依赖，进度窗口增强会自动改善其体验。`archive-rename-entry` 已不再依赖进度窗口增强（2026-10-27 重写后只需一次 `RunWithProgress`）。
- `archive-rename-entry` 与 `archive-edit-operation-sequence` 现同在 B 档：谁先被选中，就顺带把另一方一起排（同批引擎改造，分两次做等于返工两遍）。


---

## 已归档方案

| 功能 | 设计文档 | 难度 | 工时 | 说明 | 废弃原因 |
|---|---|:--:|:--:|---|---|
| VirtualFileDataObject | [virtual-file-data-object.md](.omo/plans/已归档/virtual-file-data-object.md) | 🔴高 | 6-8h | COM 原生 IDataObject 替代 WPF OLE 桥 | 迁移 Avalonia 后不再依赖 WPF OLE 桥，「替代 WPF 桥」这个立项理由已消失。**2026-12-08 部分回归**：issue #97 需要的虚拟文件能力（`FileGroupDescriptorW` / `FileContents`）以新形态回到 A 档 v0.5.10 的 [drag-out-virtual-files.md](.omo/plans/未开始/drag-out-virtual-files.md) —— 那条只做拖出侧的虚拟文件，不引入 VFDO 的通用 COM 封装 |
| 拖拽提取目标检测 | [drag-drop-marker-target.md](.omo/plans/已归档/drag-drop-marker-target.md) | 🟡中 | 1-3h | Marker 文件探测拖放目标目录 | 被 [drag-drop-direct-extract.md](.omo/plans/进行中/drag-drop-direct-extract.md) 取代 |
| 预览格式识别（旧方案） | [preview-format-detection.old.md](.omo/plans/已归档/preview-format-detection.old.md) | 🟡中 | — | 预览格式识别旧设计 | 已拆分为 [preview-extended-formats.md](.omo/plans/进行中/preview-extended-formats.md) + [preview-magic-detection.md](.omo/plans/已完成/preview-magic-detection.md) |
| Office 内容预览（WPF 版） | [office-content-preview.md](.omo/plans/已归档/office-content-preview.md) | 🟡中 | — | WPF 版 Mammoth→HTML→WebView2 方案 | 被 [office-content-preview-avalonia.md](.omo/plans/已完成/office-content-preview-avalonia.md) 取代 |
| 资源管理器式路径切换弹窗 | [explorer-path-switcher.md](.omo/plans/已归档/explorer-path-switcher.md) | 🟡中 | — | WPF 时代 Ctrl+G 路径速选弹窗 | 被 QuickPathControl 系列演进取代（CustomFilePickerDialog） |
| QuickPathControl 原始组件计划（WPF 版） | [quick-path-control.md](.omo/plans/已归档/quick-path-control.md) | 🟡中 | — | WPF 版路径速选控件原始设计 | 同上，被后续演进取代 |
| MSI 安装包（WiX） | [msi-packaging-wix.md](.omo/plans/已归档/msi-packaging-wix.md) | 🟡中 | 2-3h | Inno 安装包 + 便携包 + 自包含包 | 2026-11-04 确认删除：Inno 已满足需求，MSI 只对域环境批量部署有意义 |
| 压缩包对比（Archive Diff） | [archive-diff.md](.omo/plans/已归档/archive-diff.md) | 🟡中 | 3-4h | 两个包的内容差异对比 | 2026-11-04 确认删除：无用户需求证据，同类工具也没这个功能 |
| 文件列表自定义列 | [custom-columns.md](.omo/plans/已归档/custom-columns.md) | 🟡中 | 4-6h | 元数据列（文档标题 / 图片尺寸） | 2026-11-04 确认删除：价值低，且与缩略图方案重叠 |
| 冻结列 | [frozen-column.md](.omo/plans/已归档/frozen-column.md) | 🟢低 | 1-2h | DataGrid 左侧列冻结 | 2026-11-04 确认删除：仅窄窗口有意义，投入产出比过低 |
| 可插拔预览模块体系 | [preview-modular-providers.md](.omo/plans/已归档/preview-modular-providers.md) | 🟡中 | 3-4h | ITableDataProvider 抽象 + provider 插件 | 2026-11-04 确认删除：接口零消费者（只有 SqliteDataReader 一个实现且 UI 直连 Microsoft.Data.Sqlite） |
| 右键菜单目录结构预览 | [context-menu-tree-preview.md](.omo/plans/已归档/context-menu-tree-preview.md) | 🔴高 | 6-8h | COM 菜单里画文件树 | 2026-11-04 确认删除：高难度 / 低收益，且与跨平台方向冲突 |


---

*此文档将随开发进度持续更新。*
