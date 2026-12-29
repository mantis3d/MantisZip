# MantisZip 开发进度 — Avalonia + 共享层详细变更记录

> 本文档为 [PROGRESS.md](PROGRESS.md) 的详细变更记录（里程碑总览见 PROGRESS.md），按日期从新到旧排列。

---

## MantisZip.UI.Avalonia（主力版）

**2026-12-29** — 拖拽参数格「保留完整路径」「扁平解压」固定 `RootMode=Original`，移除「与默认相同」标题后缀

- **问题**：`DragZoneCatalog.Build` 的「保留完整路径」格只固定 `PreserveFullPath=true`、`RootMode` 仍沿用默认根策略，「扁平解压」格同样沿用默认根策略；默认 `SmartWrap` 下散装包选「保留完整路径」会多包一层包名根，默认 `SmartStrip` 下唯一根包反而被剥根，格名与实际落点不符。另 `OverlayController.BuildCells` 会把「与默认相同」拼进格标题（` · ` 后缀），格子宽度不足时被省略号截断，真正格名看不清。
- **修复**：`Services/DragConflictPreview.cs` 的 `DragZoneCatalog.Build` 让两个格固定 `RootMode=Original`（保留完整路径 `PreserveFullPath=true`、扁平解压 `PreserveFullPath=false`），`IsDefault` 同时要求默认根策略为 `Original`；`Services/OverlayController.cs` 的 `BuildCells` 不再拼接标题后缀（`SameAsDefault` 字段保留用于结果去重，常规档目标路径示例已能反映是否与默认相同）；三份 `strings.*.json` 删除不再使用的 `DragZone_SameAsDefault` key（三语同步，1603 key）。
- **测试与校验**：`tests/MantisZip.UI.Avalonia.Tests/DragConflictPreviewTests.cs` 更新扁平格断言、新增「四种默认根策略下保留/扁平两格落点不变」用例与「标题不追加后缀」用例；`-Task build -Target avalonia` 通过（0 警告），ui-tests 全量通过，i18n 三语 1602 key、`-Task check`、`-Task guards` 全部通过；同步计划文档与 `docs/PLAN.md`、`docs/ARCHITECTURE.md`；未改版本号与 `RELEASE_NOTES.md`。

**2026-12-29** — 拖拽覆盖层参数条带改为四边贴边（较远边优先 + 鼠标首次进入点判平手）

- **规则**：用户确认保留既有的 1.75 宽高比阈值决定横向（上/下）或纵向（左/右）条带，不按严格长短边取代；具体贴边先比投放区两条候选边到目标窗口中心的距离取更远者，平手时比到「本次拖拽首次进入该目标窗口时的鼠标位置」取更远者，仍平手横向上边、纵向右边；鼠标进入点在停留期间固定，窗口切换或移出再进入时更新。
- **实现**：`Services/DragConflictPreview.cs` 新增 `OverlayStripEdge { Top, Right, Bottom, Left }`，`OverlayLayoutResult.StripEdge` 与 `Compute(..., OverlayStripEdge? stripEdge)` 重载（默认仍下/右，方向不符回退默认），`ChooseStripEdge` 承载四级规则；`Services/OverlayController.cs` 记录 `_entryTarget` / `_entryX` / `_entryY`（目标切换、离开、`SetContent` 重置），`RenderFrame` 主文本区按 `layout.StripEdge` 扣除上/下/左/右条带。
- **测试与校验**：`OverlayZoneTests` 新增 7 例（横/纵较远边、横/纵平手按进入点与默认边、上/左边布局与分隔线对齐、方向不符回退默认）；`-Task build -Target avalonia` 通过（0 警告），ui-tests 全量通过；同步计划文档（7.9、8.2/8.5/8.6）、`docs/PLAN.md`、`docs/ARCHITECTURE.md`；未改版本号与 `RELEASE_NOTES.md`。

**2026-12-29** — Arke 双栏口径确认：只认当前活动窗格（不判鼠标落栏，登记 KI-032）

- **问题与实测**：用户问 Arke 能否像 Directory Opus 一样用子窗口矩形判断双栏。核对 Arke 官方 Integration API v1 文档：`state` 只返回窗口/标签/窗格的 `active` 标记、`beside` 与 `location`，没有窗格屏幕矩形、分隔线位置或光标命中查询；本机 Arke 0.15.2 主窗口 `529244` 枚举子窗口数为 0（GPUI 单 HWND 自绘），无法复用 Opus 的 `dopus.filedisplaycontainer` 子窗口矩形命中。因此 API 只能告诉当前活动窗格，不能告诉鼠标落在哪一栏。
- **用户决策**：用户选择「只认当前活动窗格」——拖到 Arke 窗口任意位置（含非活动窗格）都以当前活动窗格目录为目标，不猜左右/分隔线，不等待上游 API。已在计划 §Arke 配置说明、契约测试、手工验收、已知限制与修订记录写明；`docs/PLAN.md` 当前排期、v0.5.11 后续任务、B 档表行、进行中表行 4 处同步。
- **已知问题登记**：`docs/KNOWN_ISSUES.md` 新增 **KI-032**（拖入 Arke 只认当前活动窗格，拖到非活动窗格也解压到活动窗格；阻塞类型「等上游」；复评条件：Arke Integration API v1 新增窗格屏幕矩形或光标命中字段/命令，或用户要求必须支持非活动窗格）。
- **范围与校验**：仅文档改动，未改版本号/产品代码/RELEASE_NOTES；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。

**2026-12-29** — Directory Opus 真机只读验证：修正目标目录判定口径（active_tab = 窗格号、光标命中窗格），C 期新增通用子窗口几何/光标命中原语（粗估 26–41h）

- **实机环境**：本机已装 Directory Opus 13.23.3（`D:\Program Files\GPSoftware\Directory Opus\`，非默认盘符）；Lister 顶层窗口类 `dopus.lister`，helper `dopusrt.exe` 与 `dopus.exe` 同目录（后台另有 dopusrt 崩溃处理进程），路径须从命中进程目录解析。`dopusrt.exe /info <唯一临时XML>,paths` 实测退出 0、输出 UTF-8 XML 且 `result="1"`；10 次耗时 57–583ms（多数 57–125ms，1 次 583ms），确认必须 TTL 缓存、松手强制重查、禁止按 10Hz 启动。
- **XML 语义修正**：`lister` 是 Lister HWND 的十六进制值（实测 `0x61d2a` = 400682，按数值比较）；`active_tab` 只出现在当前可见/活动标签上，值 1=左/上窗格、2=右/下窗格（不是布尔）；`tab_state` 1=源窗格、2=目标窗格，与“是否活动/可见”无关（`Set SOURCE=right` 后左右值互换）；`active_lister` 只标记最近活动 Lister（非活动 Lister 仍列出，不用于筛选）；`display_path` 可能本地化（实测 `C:\用户\Admin\...`），必须取 `path` 元素文本；XML 转义 `&`→`&amp;`，中文/空格正常。原计划按 `tab_state="1"` 筛选只会取源窗格，拖到右侧窗格会取错目录，已改为按目标 Lister + 目标窗格 `active_tab` 选路径。
- **目标窗格判定**：`/info` 不提供光标位置；实测每个 Lister 的每个文件窗格有直接子窗口 `dopus.filedisplaycontainer`（屏幕矩形互不重叠，内嵌 `dopus.filedisplay` / `dopus.tabctrl`），文件夹树是独立的 `dopus folder tree`。用保存的光标屏幕坐标做容器矩形命中：双栏左容器=1、右容器=2；单栏取该 Lister 唯一活动标签（单栏本次未实测）。不用 `WindowFromPoint`（会被覆盖层/其他窗口遮挡，实测返回了别的窗口）。计划在 C 期新增通用原语「窗口几何/光标命中」（子窗口类名/屏幕矩形/可见性 + 点命中），`match` 用 `dopus.lister` / `dopus.exe`，不写 Opus 专用 C#。
- **验证边界**：已实测多标签（隐藏标签无 `active_tab`/`tab_state`）、多 Lister 与非活动 Lister、`coll://` 虚拟目录（返回 `coll://...` 文本但 `Directory.Exists=false` → Warning）、XML 转义；两端当前均非提权（elevation 0），提权不一致未测。非文件窗格区域（工具栏/状态栏/文件夹树/分隔处）建议按“不命中文件窗格 → Warning”，**仍待用户确认**，计划中已标注待确认。测试用的临时标签、第二 Lister、集合与临时目录已清理，Opus 恢复原状。
- **工时与同步**：C 期粗估 6–11h → 8–14h（新增通用子窗口几何/命中原语），合计 24–38h → 26–41h；同步 `.omo/plans/未开始/external-file-manager-target-adapters.md`（用户决策/原语集/Opus 段/测试验收/分期工时/修订记录）与 `docs/PLAN.md`（当前排期、v0.5.11 后续任务说明、B 档表行、进行中表行）；仅文档改动，未改版本号/产品代码/RELEASE_NOTES；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。

**2026-12-29** — 第三方文件管理器路径识别拆为独立计划，收敛为内嵌三份配置（不做用户适配器，粗估 24–38h）

- **用户决策（2026-12-29）**：用户同意按讨论建议修订（「按照你的建议，把文档修一下」）：①只做三份**内嵌只读**配置，**不做用户适配器**——去掉 SHA-256 授权记录、能力组与强制检查、设置窗「适配器」区及对应测试（保留配置引擎结构，授权层等有真实需求再加）；②Arke 先走官方 `arke.exe --api -` 子进程（`exec` 原语加 stdin，只在目标变化/TTL/松手时查），`copyDataRequest` 原语暂缓，等确认 90ms 不可接受再加；③分三期交付：A 引擎 + Arke → B Total Commander → C Directory Opus，B/C 先真机验证再承诺；④执行只用启动时校验好的内存快照；⑤适配器查询在独立后台线程单飞执行，不阻塞约 10Hz 覆盖层追踪线程，代次丢弃过期结果；⑥附配置 schema 文档与示例；⑦计划从 `drag-drop-direct-extract.md` 拆到 `.omo/plans/未开始/external-file-manager-target-adapters.md`（规则 1），原处留指针。
- **工时**：粗估从 32–48h 调整为 **24–38h**（A 14–20h / B 4–7h / C 6–11h）。
- **同步与边界**：更新 `.omo/plans/进行中/drag-drop-direct-extract.md`（删除后续任务长节，留独立计划指针）、`docs/PLAN.md`（当前排期、v0.5.11 后续任务说明、进行中表行、B 档新增一行）；仅文档改动，未改版本号/产品代码/RELEASE_NOTES；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。
**2026-12-29** — 适配器安全模型收紧：内置只读内嵌 + 用户适配器默认禁用并逐个授权（粗估 32–48h）

- **用户决策（2026-12-29）**：用户指出“用户恶意修改配置”的安全风险，并在确认收紧方案后要求修改计划（「改吧」）。原方案允许用户目录同 `id` 覆盖内置且启动自动扫描，配置又能发窗口消息或执行外部程序，等于自动加载未审查插件；改为内置只读、用户适配器默认禁用、显式授权、最小权限。同用户权限的恶意进程（可任意执行）不在应用防御范围；主要防未授权配置静默执行、覆盖内置适配器或把拖给内置程序的内容重定向到别处。
- **加载与匹配**：三份内置配置改为程序内嵌只读资源，不放可写目录、不可被用户配置覆盖；用户配置仍在 `AppSettings.DataDir/adapters/`（路径运行期现取），`id` 与内置或其它用户冲突一律拒绝。匹配顺序 Explorer/桌面/#32770 → 内置固定顺序 → 已授权用户适配器（priority/id）；用户适配器不能越过或覆盖内置匹配。外部配置默认禁用，扫描/启动只读取校验，不执行步骤、不自动启用。
- **能力与授权**：配置 `capabilities` 只是申请，用户确认才授权；执行器逐 op 强制检查。`windowQuery` 只能向命中窗口及同进程窗口/同进程查询返回句柄发消息/COPYDATA 或读文本，确认界面提示可能改变匹配程序状态；`programRun` 只运行已批准 helper（确认界面显示路径/解析规则与参数用途，参数数组不走 shell，工作目录限程序目录或临时目录；`readTextFile` 仅读引擎临时文件），不提供任意文件读写/网络/注册表写入；纯内存解析不需授权。授权记录持久化 `id` + 配置 SHA-256 + 授权能力；配置修改/替换或能力声明变化后旧授权在重新扫描时立即失效、最迟下次启动失效，须重新确认；禁用/删除后立即不匹配。
- **最小设置区**：设置窗只新增「适配器」区：列出内置只读适配器（不可禁用）与用户配置（文件名、路径、状态、声明能力与程序），支持详情、启用/停用、打开目录、重新扫描；启用须经确认框明示能力与风险，保存授权后立即按新状态生效；新文案按规则 13 进三语。不做在线下载/安装、适配器市场、热重载/文件监听；失败只记日志（设置页可见），启动期不弹错误框。
- **测试与工时**：补安全/授权单测（默认禁用、内置优先与 id 冲突、哈希/能力不匹配失效、越权 op 被拒、窗口目标限制等）和合成适配器“确认启用”后的扩展性测试；真机验证新配置不生效→确认启用→停用以及修改后重新确认。粗估从 **26–40h 上调至 32–48h**（新增内置只读/信任记录/能力强制检查 3–4h、最小设置区与三语文案 2–3h，单测随之上调）；比原无授权方案多约 6–8h，仍比三个写死解析器 14–22h 多约 18–26h 的一次性引擎/安全投入。
- **同步与边界**：更新 `.omo/plans/进行中/drag-drop-direct-extract.md` 后续任务章节与 `docs/PLAN.md` 的当前排期、v0.5.11 后续任务说明、进行中表格行；仅文档改动，未改版本号/产品代码/RELEASE_NOTES；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。

**2026-12-29** — 拖入解压后续任务改为通用适配器引擎 + 三份配置适配器（粗估 26–40h）

- **用户决策（2026-12-29）**：一期三个适配器全部配置化、脚本暂不做（以后遇到配置表达不了的再留逃生口）；把后续任务从「三个写死解析器」改为「通用适配器引擎 + 三份随包配置适配器」（Arke / Total Commander / Directory Opus），并同步更新计划与工时。
- **方案**：`.omo/plans/进行中/drag-drop-direct-extract.md` 文末重写为「后续任务：第三方文件管理器目标路径识别（通用适配器引擎 + 配置适配器）」。引擎只提供与软件无关的原语：窗口/进程/祖先匹配、`sendMessage` + `WM_GETTEXT`、请求-应答 `WM_COPYDATA`（隐藏顶层 STA 接收窗、串行化/超时）、进程目录/注册表定位 helper、隐藏 `exec`（参数数组、超时、唯一临时文件清理）、`readTextFile`、JSON 字段/列表过滤、XML XPath/属性筛选、十六进制规范化/trim/映射/简单条件；配置为有限步骤 JSON（`schemaVersion`/`id`/`match`/`steps`/`output` 等），不做循环/eval/软件专用原语。内置三份配置从发布目录 `adapters/` 加载，用户配置从 `AppSettings.DataDir/adapters/` 启动时扫描（同 id 覆盖内置，坏配置忽略并记日志）；适配器按优先级/id 定序，命中后失败即 Warning，未知窗口才 None。覆盖层与松手入口共用统一门面、TTL 缓存与松手强制重查。
- **协议与边界**：Arke 走官方 Integration API v1（`ArkeWindow` / `WM_COPYDATA` `0x454B5241` / `selection:false` / 仅 `location.kind=="folder"`）；TC 走 `WM_USER+50`（1074）查活动侧与左右路径控件句柄 + `WM_GETTEXT`，不把剪贴板或标题作为首选；Directory Opus 从运行进程目录定位 `dopusrt.exe /info <xml>,paths`，按目标 Lister 匹配 `lister` 并取 `tab_state="1"` 的可见活动标签的 `path` 元素文本（不取 `display_path`），字段语义仍须真机确认（TC 与 Opus 待安装实测）。一期不做设置页、下载/安装入口、热重载或自动下载（放入/修改配置后重启生效），仍只加载用户主动放置的受信配置。`DropTargetDetector` 与 `OverlayController` 只共用引擎门面，不把三个程序名加进 switch；Explorer/桌面/#32770 既有行为不变。
- **测试与工时**：新增配置校验/原语/三份内置配置契约/合成第四份配置扩展性/两入口一致性测试；真机验收 Arke（已真机只读验证）与待安装的 TC、Directory Opus，失败项按规则 21 登记 `KNOWN_ISSUES.md`。粗估 **26–40h**（配置模型 2–3、Win32 原语 4–6、命令/临时文件 2–3、解析/变换 3–5、门面/TTL 2–3、三配置 5–7、单测/回归 4–6、真机验收 3–5、收尾 1–2），比写死解析器 14–22h 多出约 12–18h 一次性引擎成本；后续能用现有原语表达的新适配器约 1–3h/个。
- **同步与边界**：`docs/PLAN.md` 当前排期、v0.5.11 后续任务说明、进行中表格行改为通用适配器引擎 + 三份配置适配器；仅文档改动，未改版本号与产品代码；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。

**2026-12-29** — 拖入解压后续任务追加 Directory Opus：总粗估上调至 14–22h

- **计划**：在 `.omo/plans/进行中/drag-drop-direct-extract.md` 的「后续任务：第三方文件管理器目标路径识别（Arke / Total Commander / Directory Opus）」中补入 Directory Opus（本机未安装，仅官方文档/论坛核实，待真机验证）：`dopusrt.exe /info <xml>,paths` 查所有 Lister 路径，按目标祖先 HWND 匹配 `lister`，取该 Lister 的 `tab_state=1` 可见活动标签的 `path` 元素文本；拒绝 `coll://`/FTP/搜索/压缩包等虚拟路径，空/失败/超时/提权不一致均 Warning 回退设置窗；唯一临时 XML、隐藏子进程、串行化、TTL 缓存且松手强制重查。
- **同步与工时**：范围/背景/公共接线/测试验收改为三个解析器；在原 Arke 4–6h + TC 3–5h 上增加 Directory Opus 4–6h，加三入口接线/缓存/回归 2–3h 与三程序验收 1–2h，合计 **14–22h**；`docs/PLAN.md` 当前排期、v0.5.11 之后说明与进行中表格行同步补 Directory Opus。
- **边界与校验**：仅文档改动（计划文档与 `docs/PLAN.md`、本文件），**未改版本号、未改 `src/` / `tests/`**；`-Task check` 通过，文档无 BOM、CRLF、控制字符 0。

**2026-12-29** — 拖入解压计划补记后续任务：第三方文件管理器目标路径识别（Arke / Total Commander）

- **计划**：在 `.omo/plans/进行中/drag-drop-direct-extract.md` 文末新增「后续任务：第三方文件管理器目标路径识别（Arke / Total Commander）」；不改 Task 1–8，**不属于 v0.5.11 验收**，版本号待排期确认。范围仅拖入路径读取，不做拖出、不写通用 UIA 适配、不改变 Explorer/桌面/#32770 既有行为。
- **Arke（已真机只读验证 0.15.2）**：官方 Integration API v1 `state`（`selection:false`），向 `ArkeWindow` 主窗 `WM_COPYDATA`（`dwData=0x454B5241`）约 1ms（CLI 子进程约 90ms）；按目标 `hwnd` 找窗口 → active tab → active pane，仅 `location.kind=="folder"` 取 path；隐藏接收窗 + STA 消息循环、串行化/超时、UIPI 降级。`remote`/`search`/`archive`/`home`/`recycle_bin`/`other` 视为无文件夹。
- **Total Commander（仅文档核实，待真机）**：`TTOTAL_CMD`；`WM_USER+50`（1074）`wParam=1000` 取活动面板（1/2）、`wParam=9/10` 取左右路径控件句柄后 `WM_GETTEXT`；只覆盖活动面板当前标签页的当前目录，隐藏标签/另一面板其余标签不可枚举；不默认用剪贴板命令 2029（会改写用户剪贴板）。实机不可行则先交付 Arke 并按规则 21 登记。
- **接线与验证**：`DropTargetDetector.FindRecognizedAncestor`/`TryGetExplorerPath` 与 `OverlayController.ClassifyWindow` 共用解析器；成功 = 现有直接解压，已知窗口取不到合法文件夹 = Warning → 红框 → 松手回退解压设置窗；按目标窗口短 TTL 缓存、松手强制重查；粗估 10–16h。纯函数单测覆盖 hwnd/active/beside/各非 folder kind/坏 JSON，真机覆盖多窗/多标签/双窗格/降级；`docs/PLAN.md` 当前排期、v0.5.11 后说明与进行中表同步（仅登记为待排，不改 v0.5.12~v0.5.17 编号，**未改版本号、未改代码**）。

**2026-12-25** — 阶段排期新增：v0.5.12 启动性能二期（issue #99），原 v0.5.12 及以后阶段依次顺延

- **拍板与映射**：2026-12-25 用户明确 v0.5.11 已基本完成、即将进入调试；新增本计划占下一版本 **v0.5.12**，不改 v0.5.11 排期。原 v0.5.12 拖出给第三方 → **v0.5.13**、v0.5.13 条目信息列 → **v0.5.14**、v0.5.14 压缩任务队列 → **v0.5.15**、v0.5.15 网页类内容预览 → **v0.5.16**、v0.5.16 新功能与债务 → **v0.5.17**。
- **计划文档**：新增 `.omo/plans/未开始/startup-r2r-and-lazy-open.md`（约 24-36h，状态待实施）：记录 issue #99 实测基线（app-only R2R 无参 1.83s / 14 项 `qa_test.zip` 2.69s；选择性 R2R 1.21s / 1.76s；全量 R2R 1.17s / 1.69s 但体积 +134.5MB，不采用）与 6 个任务——选择性 ReadyToRun（只排除重型非首屏包，目标发布目录 ≤225MB）、设置与本地化预热、打开压缩包路径图标/预览/固定延时懒加载、Splash 与 Shell/Lifetime 非关键项后移、大包目录统计缓存/目录树/`Entries` 惰性（5b/5c 可裁）、回归/A-B/文档。明确不做渲染后端切换、常驻进程、NativeAOT/Trim、全量 R2R、自包含体积优化；保留当时讨论的待确认项（范围裁剪、目录行回填观感、splash 隐藏时机）。
- **同步文档**：`docs/PLAN.md` 顶部当前排期行/最后更新日期更新，在 v0.5.11 后插入 v0.5.12 阶段（任务表 + 验收口径），原 v0.5.12~v0.5.16 五段标题与验收口径顺延为 v0.5.13~v0.5.17，B 档/依赖链/归档表及阶段内「当前排期」引用同步；受影响计划头部/正文当前排期引用同步：`drag-out-virtual-files.md`、`format-aware-column-visibility.md`、`archive-encryption-method-column.md`、`compress-job-queue.md`、`html-mht-chm-preview.md`、`进行中/drag-drop-direct-extract.md`，以及 `docs/KNOWN_ISSUES.md` 的队列阶段号（v0.5.14 → v0.5.15）；历史日期注记按仓库惯例保留当时口径。
- **边界与校验**：本轮仅改 plans 分支文档，**未改版本号（六处仍 0.5.11）、未改 `src/` / `tests/`**；`pwsh -File scripts\verify-repo.ps1 -Task check` 全绿（version / i18n / guards），涉及文档均无 BOM、CRLF、无孤立 LF/CR。开工 v0.5.12 时按规则 2 先与用户确认升版本号。

**2026-12-24** — 拖拽覆盖层遮挡块改为透明洞（不再压暗/描边/标签）

- **背景**：用户反馈被上层窗口遮挡的区域现在是一块暗色，要求改成透明；并确认三点：① 完全挖空（无底色、无边框、无标签，直接露出上层窗口原样）、② 遮挡边界改用 DWM 可见轮廓减少矩形误差、③ 不再需要「被 X 遮挡 · 鼠标移入会切到它」文案。
- **渲染**：`OverlayController.RasterizeOverlay` 不再对遮挡块 `BlendRect(OcclusionFill)` 压暗、画 1px 灰边或登记 `blockLabelDraws`，改为 `ClearRect` 把每个遮挡块清成 `BGRA = 0`（保持洞裁在 6px 外框内侧）；Skia 文字阶段删除遮挡块标签绘制。删除 `OcclusionFill` 常量与 `ColorBlockLabel`，三语删除不再引用的 `DragOverlay_OccludedBy` key（1603 → 1602）。遮挡避让布局（`OverlayOcclusion` / `_lockByWindow`）不变，多块重叠是洞的并集。
- **DWM 可见边界**：`CollectOccluders` 由 `GetWindowRect(cur)` 改为 `TryGetOccluderRect`：优先 `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`（校验非空矩形），失败/异常时退回 `GetWindowRect`；去掉 Win10/11 约 7px 不可见缩放边框在洞边露出的未染色条。
- **测试**：`OverlayRenderViewTests` 把「格子与遮挡块色差 ≥30」改为 `RasterizeOverlay_OccludedBlockIsFullyTransparent`（两样式：遮挡块内每像素都是 `0,0,0,0`，洞外仍有蒙层、外框仍是状态色）；`DragOverlayStyleSettingsTests` 删除已过时的遮挡块色差用例，`PlatesStyle_CellFillStaysBlueGray` 改为直接断言格子自身蓝灰色相；文档 `ARCHITECTURE.md` 同步。

**2026-12-24** — 拖拽覆盖层落点不可识别时隐藏整块面板 + 单目录「去根」投放格

- **背景**：用户实测发现两处投放区显隐不对——① 拖到自己窗口或识别不到路径的窗口时，参数格仍以灰显形式出现、「打开解压窗口…」还能悬停（自己窗口松手实际会取消），压缩/极小档甚至显示「松开解压到此文件夹」；② 选中压缩包内单个目录拖拽时，参数条带只有保留完整路径 / 扁平解压 / 始终加根，没有「去根」。
- **隐藏整块面板**：`OverlayController.RenderFrame` 在 `targetValid == false`（自己窗口、普通窗口、取不到路径的对话框）时清空 `_hoveredChoice` / `_hoveredZoneIndex`，交 `CreateFrameOnlyModel` 给渲染并立即返回：`RasterizeOverlay` 只画整窗 6px 外框 + 蒙层，主区域、说明文字、投放格、遮挡块、Bare 提示都不绘制。外框/蒙层颜色仍由 `UpdatePosition` 的同一份状态判定给出（与颜色切换同源）；`validDir` 的清空/快照失效逻辑仍在早退之前，回到有效目录会重新枚举。占用锁定与 `_lockByWindow` 的计算未改。
- **单目录「去根」**：`OverlayZone` / `DragDropChoice` 新增 `StripRoot`；`DragZoneCatalog.Build` 新增可选 `selectedItems` 形参，仅当选中项恰为一个目录且 `expanded.Count > 0` 时追加「去根」格（`DragZone_StripRoot`，位于扁平解压与始终加根之间；`PreserveFullPath` 沿用默认设置、`RootMode=Original`、`StripRoot` = 该目录在包内规范化完整路径，如 `docs/sub`）；`BuildMinimal` 在极小档也带上该格（默认 + 去根 + 打开解压窗口…）。`ExtractRootPlan.Resolve(..., overrideStripRoot)` 非空时直接剥这一层且不加根，优先于 `rootMode` 的判定——因此浏览在 `docs` 里选中 `docs/sub` 时也剥 `docs/sub` 本身（现有 `SmartStrip` 只剥包级唯一根 `docs`，嵌套场景下不会动 `sub`）。`DragConflictPreview.ResolveTopLevels/Infos/SecondLevelInfos` 与 `OverlayController` 的树预览、格子示例路径都透传 `zone.StripRoot`；执行侧经 `DragDropService` → `ExtractFlow.RunSelectedItemsExtractionAsync(overrideStripRoot:)` → `ExtractRootPlan.Resolve` → `ExtractPathResolver`，与预览共用同一条 override。
- **i18n**：新增 `DragZone_StripRoot`（zh-CN / zh-TW「去根」，en「Strip root」），三语 key 一致（1603）。
- **测试**：`DragConflictPreviewTests` 新增 `Build_SingleSelectedDirectory_AddsStripRootZoneForThatDirectory`、`Build_NotExactlyOneSelectedDirectory_OmitsStripRootZone`、`ResolveTopLevels_OverrideStripRoot_StripsSelectedDirectorySelf`（preserveFullPath 两态）、`ExtractRootPlan_OverrideStripRoot_TakesPrecedenceOverMode`；`OverlayRenderViewTests` 新增 `CreateFrameOnlyModel_HidesWholePanelAndText`（两样式，全缓冲只有外框或蒙层）；`DragDropOverlayWiringTests` 新增 selectedItems 透传、StripRoot 执行链透传、无效落点早退分支三例。

**2026-12-24** — 拖拽覆盖层文字光栅化迁 Skia（消除描边锯齿）

- **背景**：覆盖层文字原先走 GDI `DrawTextW` 直接画在预乘 BGRA 缓冲上，再用 `FixGdiPixel` 按「通道最大值」回填 alpha（≤60 直接设 255、>60 当 alpha 再乘 RGB），把字形覆盖率压成台阶；`DrawTextLine` 还以 (+1,+1) 偏移实心重绘同一字形当阴影，浅底/悬停格上呈现一圈硬黑描边。用户实机反馈「文字描边有锯齿」。
- **改法**：新增 `Services/OverlayTextRenderer.cs`：在 `SKSurface`（`Bgra8888`+`Premul`，直接包住 `RasterizeOverlay` 的 `byte[]` 缓冲）上用 `SKCanvas.DrawText` 画字；`SKFont` 灰度抗锯齿（`SKFontEdging.Antialias`，不用子像素彩边）+ 轻微 hinting；中文/emoji 用 `SKFontManager.MatchCharacter` 回退（`Segoe UI` 不含中文）；按文本元素二分实现单行省略号截断；阴影改为半透明（alpha 140）+ `SKMaskFilter.CreateBlur(0.7)` 软阴影；字体按字重缓存 `SKTypeface`。
- **结构**：`OverlayRender` 拆成 `RasterizeOverlay(colorBgr,posX,posY,w,h,model,drawText=true)` 纯函数（背景/底板/格子/描边仍走既有 `Blend*` 像素混合，文字走 Skia）与 Win32 上传两段；GDI 只保留 `CreateCompatibleDC`/`CreateDIBSection`/`SelectObject`/`DeleteObject`/`DeleteDC` 与 `UpdateLayeredWindow`，删除 `CreateFontW`/`DrawTextW`/`SetTextColor`/`SetBkMode` 与 `FixGdiPixel`/`TextRegion`。`PaintModel`/`ZoneCell` 改 `internal` 供测试构造。
- **度量变化**：Skia 与 GDI 同一字号下的字宽/字高略有差异（Skia 略大、更饱满），主区域定宽与省略号截断按 Skia 实测宽度重排；`MeasureTextWidth` 改为走 `OverlayTextRenderer.MeasureWidth`。
- **测试**：新增 `OverlayRenderViewTests`（8 例）：两样式全缓冲预乘不变量（R,G,B≤A）；两样式文字边缘 alpha 梯度 >16 种且落在 (基线 alpha,255)；两样式非悬停格与遮挡块合成后 L1≥30；两样式悬停格反白；dark 样式绿色状态色下外框=纯状态绿、格子仍 G 明显大于 R/B（拦住旧版写死暗蓝）。
- **文档**：`docs/prototypes/overlay-skia-comparison.png`（同背景同文案，改前 GDI 管线复刻 vs 改后 Skia，2× 放大；主文字 + 悬停格）。
- **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests --filter OverlayRenderViewTests|DragOverlayStyleSettingsTests` 通过；`-Task check` 通过。

**2026-12-24** — 拖拽覆盖层「加深蒙层」语义修正：蒙层回到状态色派生

- **背景**：设置项「加深蒙层」（`dragOverlayStyle=dark`）在 2026-12-21 的实现里把整窗蒙层写成固定暗蓝 `rgba(14,17,26,.72)`，与「加深这个颜色的蒙层」的字面语义不符——切到该样式后投放区的绿/金/红状态色只留在 6px 外框上，整窗观感是一块与状态无关的深灰。
- **修正**：`OverlayController` 抽出 `ResolvePalette(overlayStyle, statusColor)` 与 `OverlayPalette` 记录，把「外框色 / 蒙层色 / 格子填充 / 描边 alpha / 分隔线 alpha / 是否叠主文字底板」一次性算清；`dark` 的蒙层改为**同色相等比压暗**（`DarkVeilScale`）× alpha `184`（约 72%），6px 外框两样式都保持不压暗的状态色。
- **为什么压暗而不止提 alpha**：状态色本身很亮（绿 `107,212,107` / 金 `255,215,0`），只把 alpha 从 41 提到 184、颜色一点不动，在纯白目标窗口上合成后仍是 `(148,224,148)` 这种亮色，白字对比只有 `1.57:1`，等于没修。等比压暗后色相不变、亮度下来，白字才压得住。
- **档位**：与用户确认取「折中：压暗到 60%」（`DarkVeilScale = 0.60`），保留绿纱观感；白底白字对比约 `2.2:1`（对照：不压暗 `1.57:1`、压到 35% 约 `4.1:1`）。该常量是唯一可调点，想更狠只改这一个数。
- **测试**：`DragOverlayStyleSettingsTests` 重写两例——`ResolvePalette_DarkStyle_KeepsStatusHueAndDeepensAlpha`（Theory 4 状态色：外框不压暗 / `plates` 蒙层即状态色 / `dark` 蒙层 = 状态色 × 0.60 / alpha 41→184 / 分隔线更实 / 格子回到轻提亮）与 `DarkStyle_WhiteTextStaysReadableOnLightBackdrop`（白底 + 浅灰底上「压暗后」必须明显比「只提 alpha」更暗，不再按 3:1 硬卡，因为用户选了折中档）；新增 `OverlayVisuals_KeepCellFillDistinctFromOcclusionFill`（Theory plates/dark × 三种底色的格子与遮挡块合成差异 ≥30）与 `PlatesStyle_CellFillStaysBlueGray`。
- **文档**：新增对照图 `docs/prototypes/drag-overlay-dark-veil-compare.png`（4 状态 × 4 方案，画出合成底色 + 白字对比度）。

**2026-12-24** — 阶段 v0.5.10 收口并发版
- `docs/PLAN.md` 的 v0.5.10 阶段标题与「验收口径」标为 ✅ 已完成（阶段内计划文件均已在 `.omo/plans/已完成/`，`docs/PROGRESS.md` 历史设计方案索引已收录）。本周期交付：输入控件可编辑/禁用视觉可辨（issue #86）、注释节点（issue #85）、CLI 无人值守健壮性、CLI 解压后打开文件夹、Core 临时目录根可注入、进度窗跳过黄字与终态队列屏障。
- 发版 v0.5.10：`v0.5.10` 标签触发 `.github/workflows/release.yml` 构建安装包与便携包并发布 Release；发布说明见 `RELEASE_NOTES.md` 对应章节与 `docs/images/version/v0.5.10/` 三张真机截图。

**2026-12-24** — 进度窗终态前刷空 Background 上报队列（队列屏障）
- **现象与根因**：冲突策略选「跳过」解压 15 个同名文件，完成态统计卡显示「跳过 0 / 12 MB」。worker 把逐条目/汇总上报经 `ProgressViewModel.CreateBackgroundProgress` 以 `DispatcherPriority.Background` Post 到 UI 队列；`ProgressWindow.SetComplete` / `SetErrorSummary` 等在 UI 线程同步执行并先冻结 `_finalElapsed`，而 `ProgressViewModel.SetProgress` 见到终态就早退（只吸收 `TotalCompressedBytes`），队列里尚未执行的 `EntryStatus` / 计数 / 失败原因 / `UpdateBatchItemStatus` 帧被丢弃。
- **改动**：
  - `Dialogs/ProgressWindow.axaml.cs` 新增 `public Task FlushPendingReportsAsync()`：以同一 `Background` 优先级入队一个空委托并 `await`，FIFO 排在调用时刻已入队的上报之后；可从任意线程 await，UI 线程在 await 处让出消息循环（不阻塞等待），且只保证屏障入队前已入队的工作，屏障后真正迟到的上报仍按终态早退丢弃。未改 `SetComplete` 的同步语义（仍立即置 100% 并冻结耗时），未删 `TotalCompressedBytes` 豁免。
  - 13 处终态写入之前插入 `await ...FlushPendingReportsAsync()`：`Services/MainWindowProgressPresenter.cs` 成功 / 密码取消 / 失败（置于 `FinalizeBatch` 与 `OnCompleted` 之前）；`Services/CliProgressPresenter.cs` 成功 / 失败；`Services/ExtractFlow.cs` 成功 / 密码取消 / 失败；`App.CliExtract.cs` 单文件成功 / 密码取消 / 外层失败、多包成功 / 外层失败。
  - `Services/IProgressPresenter.cs`：`OnCompleted` 保持 `Action<ProgressWindow>` 同步签名，只在 XML 注释写明「presenter 已 flush 且批处理行已 `FinalizeBatch` 之后才回调，回调内可同步写终态」。
- **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/ProgressWindowFlushBarrierTests.cs` 5 例 —— ① 排队中的 Skipped/Failed/Overwritten 逐条目帧与汇总帧在 `FlushPendingReportsAsync` + `SetComplete` 后统计卡完整（2/1/1 与 3/4/8 MB）；② 失败 + 带原因跳过条目生成红/黄摘要、`HasErrors`/`HasSkippedEntries` 为真、`KeepOpenOnComplete` 自动压钉且 tooltip 带 detail；③ `SetComplete` 之后真正迟到的上报泵队列后仍被丢弃（100% / 统计 / 汇总不变）；④ `SetComplete` 仍同步冻结 `_finalElapsed`、置 100%；⑤ `InitBatchMode` 后 Background 排队的 Completed/Failed 行在 flush → `FinalizeBatch` → `SetComplete` 后落地、`HasFailures` 为真。定向 `--filter FullyQualifiedName~ProgressWindowFlushBarrierTests` 5 通过；`-Task test -Target ui-tests` 全量通过、`-Task test -Target tests` 通过、`-Task check` 全绿；`-Task build -Target avalonia` 0 警告。
- **真机验收（2026-12-24）**：`--extract-here` 解压含 15 个同名文件的 ZIP、目标文件已存在，冲突对话框勾「应用到全部」选「跳过」→ 完成态统计卡「跳过 15 / 180 MB」、已处理 0、出错 0、已覆盖 0，批次行「已完成 100% · 170.3 MB/s 已处理 0 跳过 15」；截图 `docs/images/version/v0.5.10/ProgressWindowCompletedSkipped.png` 已挂进 `RELEASE_NOTES.md`。带原因跳过的红/黄摘要 + 自动压钉仅由单元测试覆盖，未另做真机复验。
- **分支与版本**：`beta` 分支直接落地（缺陷修复），版本号未变（仍 0.5.10，规则 2）；**发布说明（2026-12-24 用户确认）**：在 `RELEASE_NOTES.md` v0.5.10「修复 / Fixes」补一条中英镜像（进度窗完成时计数/摘要不再少算）。

**2026-12-23** — 进度窗「跳过」统计卡与警告黄字改用专用可读文字画刷
- **根因**：进度窗跳过卡数值与两处警告文字直接复用了铺色/图标用的 `ThemeStatusWarningBrush`（浅色 `#FFE082` 奶黄、深色 `#5C4A1E` 深棕），在窗口底或卡片底纹进度条上对比度仅 1.06~1.95:1；成功/出错卡此前已有 `ThemeStatusSuccessTextBrush` / `ThemeStatusErrorTextBrush`，唯独跳过漏配。
- **改动**：
  - `ThemeLight.axaml` / `ThemeDark.axaml` 成对新增 `ThemeStatusWarningTextColor` + `ThemeStatusWarningTextBrush`（浅色 `#784D00`、深色 `#FFD54F`），叠在窗口底及 `ProgressFillBrushConverter` 全部状态底纹上对比度均 ≥ 4.5:1（最低为浅色运行态底纹 4.52:1）。
  - `Dialogs/ProgressWindow.axaml` 4 处文字引用换成新键：完整档包级跳过卡 `ValueBrushKey`、条目级跳过卡 `ValueBrushKey`+`SubValueBrushKey`、批次行「密码匹配中」文本、底部 `ErrorSummaryYellowBox` 跳过摘要文本。`ThemeStatusWarningBrush` 原值不动，图标与边框装饰继续用原色。
  - 详细档（灰字）与列表档（主文字色）跳过数字保持原样，不动档位间既有差异。
- **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/WarningTextContrastTests.cs`（2 例）：校验两主题 `ThemeStatusWarningTextBrush` 在窗口底/表面底与 `ProgressFillBrushConverter` 全状态全进度组合底纹上对比度 ≥ 4.5:1，并对 `ProgressWindow.axaml` 的 `ValueBrushKey` / `SubValueBrushKey` / `Foreground` 不再绑 `ThemeStatusWarningBrush` 加源码绊线。验证：`-Task build -Target ui-tests` 与目标用例 Release 通过、`-Task check` 全绿。

**2026-12-23** — 目录树「注释」并列节点 + SFX 配置文本（issue #85 插队完成，计划 `archive-comment-anytime-viewer.md` 归档）
- **触发与拍板**：issue #85（RAR SFX 选中条目后注释消失且无回看入口；7z SFX 配置文本不可见）原计划排 v0.5.17，用户 2026-12-23 拍板**立即插队、留在 `beta` 分支直接改产品代码、不升版本号（`Version` 保持 `0.5.10`，规则 2）**，撤下 PLAN.md 的 v0.5.17 节。方案 1（根节点上方并列节点、无「只读」小标）经原型 `docs/prototypes/archive-comment-tree-node.html` 确认。
- **Core（3 个文件 + 1 新增）**：
  - `src/MantisZip.Core/Utils/SfxProbe.cs`：新增 `public static bool TryGetOverlayStart(string filePath, out long overlayStart)`，复用既有私有 PE 镜像末尾解析 `TryGetImageEnd`；非 MZ / 解析失败返回 false。
  - `src/MantisZip.Core/Utils/SfxConfigReader.cs`（新增）：按 ASCII 定界串 `;!@Install@!UTF-8!` … `!@InstallEnd@!` 在覆盖层前向窗口（1MB）与尾窗（8KB）内 64KB 分块重叠扫描，支持跨块切断、剥离 UTF-8 BOM 与首尾空白；有起无止或纯空白返回 null；全程 `try/catch` + `CoreLog.Trace` 不抛给调用方。
  - `src/MantisZip.Core/Utils/ArchiveCommentReader.cs`：新增重载 `ReadComment(string archivePath, ArchiveFormat format, string? password, out bool isSfxConfig)`；先经 `SfxProbe.TryGetPayloadFormat` 修正 SFX 载荷格式读内嵌 ZIP/RAR5 注释，非空直接返回（`isSfxConfig=false`），否则调 `SfxConfigReader.TryReadConfig` 兜底（非空则 `isSfxConfig=true`）；原 3 参签名保留转调。
  - `src/MantisZip.Core/Utils/ZipCommentHelper.cs`（顺带修复测试期暴露的偶发保存失败）：写 EOCD 注释从 `FileShare.None` 改为 `FileShare.Read`，新增 `OpenForWriteWithRetry`（对 HResult 低 16 位 `0x20` ERROR_SHARING_VIOLATION / `0x21` ERROR_LOCK_VIOLATION 重试，20ms 起步递增封顶 50ms，最长 2000ms），写出流拆成 `WriteCommentToStream(FileStream, byte[])`。
- **UI（状态机与高亮）**：
  - `Models/CommentFolderNode.cs`（新增）：继承 Core `FolderNode`，`FullPath = "\0comment"` 哨兵，`IconKey => "IconChat"`，`Name` 取 `Tree_ArchiveCommentNode`（「注释 / Comment / 註解」），默认文本色、不改 AXAML 模板。
  - `MainWindowViewModel.cs`：新增 `HasArchiveComment` / `_isViewingArchiveComment` / `_archiveCommentTitle` / `_archiveCommentIsSfxConfig` / `_suppressFolderSync`；唯一进入出口 `ShowArchiveCommentInPreview()`（自增 `_previewLoadVersion` 作废旧预览 + 置 `_isViewingArchiveComment = true` + `IsPreviewVisible = true` + `Preview.ShowArchiveComment(..., _archiveCommentTitle)`）。`OnFolderTreeRootChanged` 在有注释时把注释节点插到 `FolderTreeItems[0]`；`EditComment` 保存/清空后同步节点增删；`OnCultureChanged` 用新实例替换 `CommentFolderNode`（因 `FolderNode.Name` 无变更通知）并重算标题。
  - 点 `CommentFolderNode`（`OnSelectedFolderChanged` 分支）：只显示注释，**不改 `CurrentFolder`、不压返回栈、不清文件选中**；点其它目录 → `_isViewingArchiveComment = false` 后走 `NavigateToFolder`。
  - 点文件退出（`LeaveArchiveCommentViewForFileSelection()`）：清标记 + 自增 `_previewLoadVersion` + 若 `SelectedFolder` 停在注释节点则用 `SetSelectedFolderSilently` 把高亮回落到 `FindNode(FolderTreeRoot, CurrentFolder)`（不触发导航），保证下次再点「注释」必触发 `SelectedFolder` 变化。接入点：`OnSelectedEntryChanged(value != null)`、`MainWindow.axaml.cs` 文件列表 Tunnel `PointerPressed`、`MainWindow.Thumbnails.cs` 的 `ApplyThumbnailSelection`（覆盖「再次点击同一已选中行/缩略图卡片，SelectedEntry 不变」的情况）。
  - `MainWindowViewModel.Navigation.cs`：`LeaveCommentViewIfNeeded()`（清标记 + 自增 `_previewLoadVersion` + `Preview.Clear()`）放进 `NavigateAndPushHistory` / `NavigateToFolder` / `NavigateToFolderPath` / `GoBack` / `GoForward` 的**早退之前**（点当前根目录也能退出注释），`GoBack`/`GoForward` 在 `PopulateEntries()` 后补 `UpdatePreviewForFolder()`；`UpdatePreviewForFolder()` 删掉「根目录自动弹注释」分支（注释只在打开包首屏与点节点时出现）。
  - `MainWindowViewModel.Preview.cs`：`ShowPreviewAsync` 计算 `IsStale() => version != _previewLoadVersion || _isViewingArchiveComment`，各早退分支、异步内容落地（含临时文件清理）与 `catch` 全部经 `IsStale()` 守卫，防止慢条目预览完成后覆盖注释预览。
  - `PreviewViewModel.ShowArchiveComment(string comment, string archiveName, string? title = null)`：加可选 `title`，`isSfxConfig` 时传 `Preview_SfxConfigTitle`（「SFX 配置」），否则默认 `Preview_ArchiveCommentTitle`（「归档注释」）；首屏与点节点共用 `_archiveCommentTitle`，标题一致。
  - i18n：三份 `strings.*.json` 在 `{` 后新增 `Tree_ArchiveCommentNode`、`Preview_SfxConfigTitle`（保持 UTF-8 BOM；三语 key 1591 个同步，`i18n` 检查通过）。
- **测试与红绿过程**：全部放 UI 测试项目（Core 测试工程 xUnit v2 本机 VSTest 跑不起来，KI-002）：`SfxConfigReaderTests` 8 例 + `ArchiveCommentTreeNodeTests` 7 例（真实 VM + `AppSettingsTestSandbox`）。过程中抓到两个真 bug：① 文件列表里重新点**同一个**已选中条目时 `SelectedEntry` 不变化，仅靠 `OnSelectedEntryChanged` 不会退出注释 → 在 View 指针按下与缩略图选择入口补 `LeaveArchiveCommentViewForFileSelection()`；② 刚打开包立刻保存 ZIP 注释偶发 `IOException` 共享冲突 → 上面的 `ZipCommentHelper` 重试。验证：`pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'` 0 警告通过（Debug 产物被 Explorer/PecoFence 锁住 COM DLL 故走 Release，AGENTS.md 既有约定）；`-Task test -Target ui-tests` Release **1246 通过 / 0 失败 / 3 跳过**；`-Task test -Target tests` Release 通过；`-Task check` 全绿。
- **真机手动验收（计划 §七 第 3 条 ①~⑥）尚未执行**：需在 Windows 桌面用真实 RAR SFX / 7z SFX 样本过一遍并截图（留待发版或用户验收时补）。
- **留白登记**：`docs/KNOWN_ISSUES.md` 新增 KI-029（RAR4 CMT 块，等上游）、KI-030（`runSFXWizard` / `7zS.sfx` 的 `setup config` 流，成本超阈值）、KI-031（加密文件名 RAR5 事后补输密码不重读注释，成本超阈值）。
- **未做**：未改版本号（仍为 0.5.10）；真机手动验收 ①~⑥ 未在本机桌面执行（留待用户验收）。
- **发布说明与提交（2026-12-23 用户确认）**：用户选择「在 `RELEASE_NOTES.md` 的 v0.5.10『新增 / Features』写 1 条合并项」并「立即提交」，已按格式补入中英镜像一条（注明自解压包里的安装配置文本只读展示于注释节点）。

**2026-12-22** — 拖拽覆盖层配色：投放格与遮挡块区分

- **背景**：旧配色里两样式下的非悬停投放格与遮挡块同基准色 `rgba(14,17,26)`（`plates` 的 `.62` 格 / `.66` 遮挡、`dark` 的轻提亮叠在暗蒙层上），浅色/深色目标窗口上合成后两者几乎同色，可投放格被读成「被遮挡」。
- **调整**：`OverlayController` 抽出 `CellPlateFill = rgba(48,60,82,.78)`（B,G,R,A = 82,60,48,199）与 `OcclusionFill = rgba(10,13,19,.82)`（19,13,10,209）；`plates` 与 `dark` 两种样式的非悬停投放格统一用蓝灰底板 + 圆角白色 30% 细描边，遮挡块用更深的近黑压暗；整窗蒙层、悬停反白、文字色、主文字底板不变。
- **测试**：`DragOverlayStyleSettingsTests` 新增 2 例（合成后底色差异 ≥30 且保持色相区分 / 源码绊线：统一常量、旧轻提亮与旧底板值消失），共 8 例。

**2026-12-21（晚）** — 拖拽覆盖层样式设置项（半透明底板 / 加深蒙层）

- **背景**：方案 D 的覆盖层在浅色底色上文字对比度不足；用户在原型对比后选定两种可视样式做成设置项二选一，默认「半透明底板（推荐）」（B2），可选「加深蒙层」（C）。
- **设置项**：`AppSettings.DragOverlayStyle`（默认 `"plates"`，值 `plates` / `dark`；出厂快照 `Resources/Defaults/settings.json` 同步），设置窗「解压 → 通用」选项卡片「开启拖拽解压」下方新增「拖拽覆盖层样式」下拉框（`DragOverlayStyleOptions` / `SelectedDragOverlayStyleOption`，读取时未知值回退首项，保存写回设置）；三语 3 个新 key（`Settings_Extract_DragOverlayStyle` / `_Plates` / `_Dark`）。
- **渲染**：`OverlayController.SetContent` 新增 `overlayStyle` 形参并传入 `PaintModel`；`dark` 样式整窗暗底蒙层 `rgba(14,17,26,.72)`，非悬停格保持轻提亮、分隔线 alpha 199；`plates` 样式整窗保留 16% 绿色蒙层，非悬停格与主文字块加圆角深色底板（`.62` / `.82`）、分隔线 alpha 140。主文字底板画在冲突行底之前，避免盖住红色冲突行。
- **接线**：`MainWindow.Thumbnails.cs` 拖拽开始时读 `dragSettings.DragOverlayStyle` 并经 `overlayVisualStyle` 传给 `controller.SetContent`。
- **测试**：🆕 `tests/MantisZip.UI.Avalonia.Tests/DragOverlayStyleSettingsTests.cs` 6 例（默认值 / 出厂快照 / 设置窗读取 / 保存 / 未知值回退 / 拖拽入口透传）。`-Task i18n` 1602 key 三语一致、`-Task guards` 14 项全过、`-Task build -Target avalonia` 0 警告、覆盖层相关 ui-tests 通过。

**2026-12-21** — 拖拽覆盖层「稳定定位 + 遮挡避让」（方案 D，Task 7.8）

- **背景**：拖拽经过的目标窗口常被其他窗口部分遮挡，固定几何会让投放区/条带落在遮挡窗口下；每次经过都重算又会令投放区跳动。用户 2026-12-21 确认原型（`docs/prototypes/drag-overlay-occlusion-avoid.html`）「就是这个。做吧」。
- **稳定定位**：`OverlayController._lockByWindow` 为每个目标窗口记住上次投放区；`OverlayOcclusion.Compute` 在锁定矩形仍是空矩形候选时沿用，被新遮挡或窗口变化才重选。
- **遮挡避让**：`OverlayRect` / `OverlayOccluder` / `OverlayBlock` / `OverlayPlacementResult` / `OverlayOcclusion`（`Compute` / `Intersect` / `MaximalEmptyRects` / `ChooseStable`）加进 `Services/DragConflictPreview.cs`；坐标压缩 + `blocked` 网格 + `colPrefix` 区间和求最大空矩形集合，`CompareCandidate` 按「档位 > 面积 > Y > X」排序；本轮新增 `Bare` 档阈值（≥160×80 极小、否则 Bare）。
- **渲染（方案 D 视觉）**：整窗 6px 同色边框 + `FrameFillAlpha=41`（约 16%）同色蒙层，不再呼吸；遮挡块半透明压暗 + 1px 灰边 + 标签（`DragOverlay_OccludedBy`）；投放区不铺单独底色/边框，格子改为 1px 白 20% 描边 + 轻提亮，悬停仍反白；Bare 档 `BareHint` 13px 粗体居中（≥170×20 全提示、≥72×18 短提示）。`OverlayController.CollectOccluders` 沿 `GetWindow(GW_HWNDPREV)` 枚举可见/非最小化/非 DWM cloak 窗口并裁剪到目标窗口。
- **i18n**：三语各 3 个新 key（`DragOverlay_OccludedBy` / `DragOverlay_BareHintFull` / `DragOverlay_BareHintShort`）。
- **测试**：🆕 `tests/MantisZip.UI.Avalonia.Tests/OverlayOcclusionTests.cs` 20 例（无遮挡/目标外/相切、左/右/上/下遮挡裁剪、档位优先于面积、面积/y/x 稳定排序、锁定沿用与失效重选、最大空矩形不变量与全遮挡、Bare 阈值/布局降级）；测试期间顺手修掉三份 `strings.*.json` 头部重复 BOM（`EF BB BF EF BB BF`）。
- **文档**：`docs/ARCHITECTURE.md`（Services 列表与步骤 2 覆层段）、`docs/PLAN.md`（进行中表与排期表）、`docs/PROGRESS.md`、本文件、计划文档 Task 7.8 与 Task 8 的 8.6 手工验收表同步。

**2026-12-17** — 拖拽直接解压视觉层收尾（v0.5.11 第 1 项，Task 7.1–7.7）

- **主从式多投放区**：覆盖层 = 主区域（目标目录 + 预览树）+ 参数条带（硬编码「保留完整路径 / 扁平解压 / 始终加根 / 打开解压窗口…」，`currentFolder` 为空时去掉扁平格）；悬停某格时主区域按该格参数重算并重绘，全部在拖拽启动前算好，拖拽中只做 GDI 绘制与内存查表。
- **语义修补**：`ExtractFlow.RunSelectedItemsExtractionAsync` 加 `RootDirectoryMode rootMode = Original` 形参并透传 `stripRoot`/`addRoot`；`DragDropService.ExecuteAfterDropAsync` 加 `DragDropChoice? choice = null`，悬停「打开解压窗口…」格走既有 `ExtractSettingsWindow.ShowWithPresetSelectionAsync`（以光标目标目录作初始目的地、不解压）；`MainWindow.Thumbnails.cs` 构造 zones、喂给 `SetContent`、松手取 `controller.HoveredChoice` 透传。
- **渲染**：`OverlayLayout` 三档降级（常规 ≥480×360 / 紧凑 ≥320×240 / 极小）、条带长宽比 ≥1.75 横置否则右侧、常规档按最长一行紧致定宽并整体居中（行内左对齐保留缩进）、紧凑/极小档左上角左对齐固定 16 缩进；字号常规档按 min(w,h) 自适应 16~28，紧凑固定 12；`OverlayTextLayoutTests` 10 例钉住原型常量（120/12/900/6/2）。
- **冲突判定**：`DragConflictPreview` 的 `ResolveTopLevels` / `ResolveTopLevelInfos` / `ResolveSecondLevelInfos` / `Compare` / `AreSameTopLevelSet` 为纯函数；默认格与其它格的顶层项集合相同标 `SameAsDefault`（不隐藏）；AlwaysWrap 第二层撞上时逐行显示子项并带 `⚠`；`DragZoneCatalog.BuildMinimal` 极小档只留「默认」+「打开解压窗口…」。
- **i18n**：三语各 8 个新 key（`DragZone_Default` / `Flat` / `AlwaysWrap` / `OpenDialog` / `OpenDialogHint` / `SameAsDefault` + `DragOverlay_Checking` / `MoreItems`）。
- **清理**：删除 0 调用者的 `Services/DragPreviewBitmapBuilder.cs`（136 行）及其唯一使用的 `Drag_FileCount`（三语各一处）；`docs/ARCHITECTURE.md` 文件树与 Services 列表改列 `DragConflictPreview`，覆层段改写为逐行/多投放区描述；`docs/PLAN.md` 进行中表与计划文档的「Task 7 未实施」及去留注记同步。
- **测试**：`DragConflictPreviewTests`(18) / `OverlayZoneTests`(12) / `OverlayTextLayoutTests`(10) / `DragDropOverlayWiringTests`(6) 共 46 例；`-Task build -Target avalonia` 通过。

**2026-12-15** — 版本号升级 v0.5.11（6 处同步）

- **口径**：用户「先把版本更新到 v0.5.11吧」⇒ 只升版本号与台账，不进入 v0.5.11 阶段的功能开发；v0.5.10 视为已完成并收口（阶段标题 ✅ 2026-12-14）。
- **六处**：`src/MantisZip.UI.Avalonia/AppConstants.cs:11`、`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj:14`、`docs/PLAN.md:7`、`docs/PROGRESS.md:10`、`installer.iss:6`、`installer-selfcontained.iss:8`，全部 `0.5.10` → `0.5.11`；`pwsh -File scripts/verify-repo.ps1 -Task version` 六处一致。
- **不打 tag**：用户选「不打 tag，直接升 0.5.11」⇒ 不创建 `v0.5.10` tag、不推送，`release.yml` 不会被触发；v0.5.10 的发布说明已在前一轮写入 `RELEASE_NOTES.md`，历史不补。
- **RELEASE_NOTES**：用户选「现在开一个占位节」⇒ 顶部新增 `## v0.5.11`，只含「文件说明 / File Description」两段（四个包名 `MantisZip-0.5.11-*`），「更新内容 / Changelog」留空待阶段开工后按规则 18 补。
- **文档同步**：`docs/PLAN.md` 最后更新改 2026-12-15、v0.5.10 阶段标题补完成标记、`> 5. 当前排期` 行改为「v0.5.11 起从拖拽收尾继续」、v0.5.13 前的版本号注记改为「目前是 0.5.11」。
- **实现细节**：改写脚本用 UTF-8 严格往返校验（非法字节直接抛错、往返字节不一致拒绝落盘），写后复验 BOM / 控制字符 / loneLF；中文锚点用 Latin1 往返会因多字节字符被拆散而匹配失败，本次改为 UTF-8。

**2026-12-13（晚）** — 发布说明：新开 v0.5.10 一节，覆盖输入控件与 CLI 两项（规则 18）
（v0.5.10 发布说明）

- **触发**：用户「先写 RELEASE_NOTES.md」。v0.5.9 章节原样保留，本轮只在文件顶部新增 `## v0.5.10` 及其「文件说明 / 更新内容」两节。
- **口径拍板（用户答复）**：① `release_version` = 「新开 v0.5.10 一节，v0.5.9 原样保留」；② `v059_released` = 「已发过 v0.5.9，只是本机没拉到 tag」。⇒ 本机 tag 只到 `v0.5.8`、`main` 停在 `0.5.9`、`alpha` 在 `0.5.10`，这只是本地现象，**不能据本地 tag 反推版本是否发布**（先前的错误推断链条：`git tag -l` 最新 `v0.5.8` + `main..alpha` 16 笔 + `main` 的 `AppConstants.Version=0.5.9`）。
- **写进去的四条**（`git log main..alpha -- src tests` 穷举，v0.5.9 之后的产品提交只有三笔，其中一笔含两项）：① `--unattended` / `--interactive` 两个宿主开关（`Services/CliHostPolicy.cs`）→ 「新增 / Features」；② 输入控件可编辑 / 悬停 / 聚焦 / 禁用四态视觉可辨（issue #86）→ 「修复 / Fixes」，判据是 **v0.5.9 已发布、用户拿得到「五态同像素」的版本**，属已发版本可感知缺陷；③ CLI 解压后打开真正装着文件的那一层（`--extract` 弹窗那个勾了没反应的死开关是同一笔）→ 修复节；④ 无人值守四种情形不再挂死 + 退出码 0/1/2/3 → 修复节（退出码本身是能力新增，但它是「无输出地永久挂死」这条失信 bug 的解法，与挂死写同一条，不拆成两条重复叙述）。
- **刻意没写的**：① 阶段第五项「Core 临时目录根可注入」（`core-temp-root-injectable.md`，2-3h）**尚未开工**，`MantisZip.Core` 仍硬编码 `%TEMP%\MantisZip` ⇒ `v0.5.10 验收口径`最后一句未达成，不进发布说明；② v0.5.9 章节遗漏的四条（压缩端按包计数 `a0fe8fbd` / 体积卡 `2b96b997` / 批处理文件列表单行 `5d7df222` / 智能加根根名一次性迁移 `939a2998`，后两条在 `v0.5.8` tag 里没有）按用户「v0.5.9 已发布」的口径**不回补**——改已发布版本章节会让线上说明与实际发出的包不一致，是否另议由用户决定。
- **格式**：每条先中文后英文、`**功能名** — 说明`、条目之间空行；中英各一到两句、镜像同长；`**新增 / Features**` 排在 `**修复 / Fixes**` 之前（与 v0.5.9 / v0.5.8 章节同序）；四个包名按 `0.5.10` 写。
- **校验**：`RELEASE_NOTES.md` 字节复核 `bom=False / ctrl=0 / loneLF=0 / loneCR=0 / crlf=928 / endCRLF=True`，与 HEAD 同编码；`git diff --stat` = 26 insertions / 0 deletions（纯新增，v0.5.9 及以下一字未动）。

**2026-12-13** — CLI 解压后打开目标文件夹接线（v0.5.10 第四项，计划 `cli-extract-open-folder.md`）
- **触发**：v0.5.10 阶段第四项，计划 `.omo/plans/进行中/cli-extract-open-folder.md`（P2，2-3h）。开工前核 `AppConstants.Version` = `0.5.10`，与档位一致。用户对范围拍板选 A「全面对齐 WPF」：`--extract-here` / `--extract-to-name` / `--extract-smart` / `--extract` 四条单文件路径都接，多包批处理仍不接。
- **WPF 原文核实**（计划里那个 ⚠「实施前需确认」的答案）：`git show 98ca7d42^:src/MantisZip.UI/AppPartials/App.Extract.cs` 里打开逻辑位于 `HandleExtractBatchCore` 的**完成分支**，条件 `settings.OpenFolderAfterExtract && allPaths.Count == 1 && lastDest != null && lastEngine != null` → `ResolveSmartOpenPathAsync(...)` → `OpenInExplorerStatic(openPath)`。`HandleExtractBatch` 只对 `mode == "extract"` 弹设置窗，随后把 `selectedMode` 映射成 `here`/`smart`/`toname`/`manual` 再统一调 `HandleExtractBatchCore` ⇒ **here / toname / smart / extract（弹窗）/ manual 五种模式全部生效**，不止计划正文写的 here + toname。时序是先 `SetComplete` 再打开再 `AutoCloseOrWaitAsync(2500)`（Avalonia 桌面路径是「先删包，再打开」，本处按「先打开再删包」执行，理由见下）。
- **改了什么**（`src/MantisZip.UI.Avalonia/App.CliExtract.cs`）：
  1. `RunCliExtractWithProgressAsync` 的 `SetExtractPostActions` 从 `openFolder: false, openFolderSeed: null` 改成 `openFolder: true` + `openFolderSeed: cliSettings.OpenFolderAfterExtract` —— 之前那个开关**连显示都不显示**。
  2. 成功收尾：`AutoCloseOrWaitAsync` **之前**回读 `OpenFolderAfterExtractValue` / `DeleteArchiveAfterExtractValue`（关窗后窗口状态已不可靠，而倒计时内用户仍可切换这两个开关），关窗后 `if (openFolderAfterExtract && !hasFailures && !CliHostPolicy.IsUnattended) await OpenExtractedFolderAsync(...)`，最后才 `TryDeleteArchiveAfterExtract`。
  3. 新增 `OpenExtractedFolderAsync(targetDir, archivePath, password, stripRoot, addRoot)`：定位走 `SmartOpenPathResolver`，Windows 下 `Process.Start(new ProcessStartInfo { FileName = openPath, UseShellExecute = true, Verb = "open" })`，异常只 `DebugLog`（与 `DefaultExtractPostActions` 同形）。
  4. `PasswordRetryLoop` 的第二个返回值（实际用的密码）现在留在 `resolvedPassword` —— 收尾列已加密包要用它，形参那个可能是 null 或旧密码。
  5. `CliExtractPostActions`：`SupportsOpenFolder` 从 `false` 改 `true` 并委托 `DefaultExtractPostActions`（`--extract` 弹窗里「解压后打开文件夹」此前是**死开关**：勾了没反应，还不报错），且无人值守时 `Task.CompletedTask`。
  6. 多包批处理 `RunCliDirectExtractBatchAsync` 保持 `openFolder: false`，注释从「属挂起计划」改为写明判据（对齐 WPF `allPaths.Count == 1`，否则连弹 N 个窗口）。
- **`Services/IExtractSession.cs`**：`DefaultExtractPostActions.OpenFolderAsync` 拆出带 `stripRoot` / `addRoot` 的重载 —— 智能解压的根策略在解压前就定了，没必要解完再列包猜（解压后源包可能已被「完成后删除压缩包」删掉）。原三参签名转调新重载并保持 `ConfigureAwait(false)`。
- **三条边界（都是对齐 WPF + 本仓库既有契约）**：① **部分条目失败不打开** —— WPF 的打开逻辑只在 `failed == 0` 的 else 分支；② **无人值守不打开** —— `CliHostPolicy` 的语义是「无弹窗、确定性行为」，CI / 任务计划程序没有可见桌面，拉起资源管理器只会留下无人处理的进程；③ **先打开再删包** —— 删了源包，智能定位的 `ListEntriesAsync` 必然失败，只能退回 `dest`，用户会少进一层。
- **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/CliExtractOpenFolderWiringTests.cs` 7 例源码文本守卫（`RepoRoot_IsLocatable` / 单文件叶子接线 + 旧死开关形态只剩批处理一处 / 关窗前回读 / 打开早于删包 / 批处理仍不接 / 弹窗能力位为真 / 无人值守拦截），沿用 `ExtractDefaultDestWiringTests` 的方法论。**诚实局限写在文件头**：只证明调用形态在，不证明资源管理器真的弹出来了（无头环境无从断言，真机验收见下）。写测试踩两个坑：正则里手写的换行/缩进必须先在归一化文本上验形态（`SetExtractPostActions( openFolder: true...` 与批处理那处 `SetExtractPostActions(openFolder: false...` 括号后空格不同）；关窗 `IndexOf` 必须从回读点往后找，否则会命中失败分支那处 `AutoCloseOrWaitAsync`。
- **文档**：`docs/ARCHITECTURE.md` 的 `SmartOpenPathResolver` 消费者 3 处 → **5 处**（补 `DefaultExtractPostActions` 与 `App.OpenExtractedFolderAsync`），范围边界整段改写；`docs/superpowers/specs/2026-10-11-progress-window-status-line-design.md` 的能力位表把「CLI 批处理解压 → 📁 藏」拆成「CLI 单文件 ✅ / CLI 多包 藏」两行。
- **真机验收未做**（本机为无头会话）：待用 `--extract-here` 解一个含单根目录的 zip 验证打开的是 `dest/my_project/`、散装包打开 `dest/`、`OpenFolderAfterExtract=false` 不打开、两包批处理不打开。
- **校验**：`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests --filter FullyQualifiedName~CliExtractOpenFolderWiring` 7 例全绿（`ok: true`）。
- **未动**：版本号（规则 2）、其他 CLI 路径、`RELEASE_NOTES.md`（规则 18 待用户确认范围）。
**2026-12-12（晚）** — CLI 无人值守健壮性：挂死修复 + 退出码 0/1/2/3 贯通（v0.5.10 第二项）
- **触发**：v0.5.10 阶段第二项，计划 `cli-unattended-robustness.md`（P0，12-16h；完成后已归档至 `.omo/plans/已完成/`）。开工前核对 `AppConstants.Version` 为 `0.5.10`，与计划档位一致，无需询问升版本。
- **改了什么**：新增两个类型 —— `src/MantisZip.UI.Avalonia/Services/CliHostPolicy.cs`（宿主判定 + 冲突 `ask→rename` + 密码入口 + 提权抑制）与 `src/MantisZip.UI.Avalonia/Models/CliExitCode.cs`（`Success=0 / Failure=1 / PasswordRequired=2 / Cancelled=3` + `FromOutcome`）。判定两档：命令行显式 `--unattended` / `--interactive`（**后者优先**），否则 `AttachConsole(ATTACH_PARENT_PROCESS)` 探查父控制台（成功=脚本/CI 拉起 ⇒ 无人值守；失败=Explorer 拉起 ⇒ 交互）。探测代码按 2026-11-28 探针实测结论写：先 attach 成功再 `GetConsoleProcessList` 数进程（count > 1），随后 `FreeConsole()` —— 未 attach 时该函数恒返回 0，所以「先 `GetConsoleWindow` 再数」恒假。
- **宿主开关的摘除点有两处**（同一个坑写进代码注释了）：`Program.Main` 与 `App.OnFrameworkInitializationCompleted` 各调一次 `CliHostPolicy.ParseHostSwitches`（方法是幂等的）。原因：后者走 `Environment.GetCommandLineArgs()` 重新读命令行，与 `Main` 收到的 `args` 是**两个数组**；`Main` 那处必须在 `ShouldShowSplash` 之前摘，否则 `args[0]` 是开关名时会落到 `SplashTextSpec` 的 default 分支，本该完全无窗口的脚本路径会多闪一个 splash。
- **四处交互退化**（`docs/CLI.md` 新增「无人值守行为」表格）：同名冲突且 `FileConflictAction=ask` → 静默改名（不覆盖、不丢数据）；加密包无可用密码 → **立即以 2 失败**，不弹密码框；目标目录不可写 → **不提权**，以 1 失败并在 stderr 写原因（`HandleElevationAsync` 入口一次性早退，因为该方法每一条分支都要弹 `ElevationFailedDialog` / `ElevationInfoDialog` / `ElevationDialog`，而 CLI 下 `desktop.MainWindow` 为 null 时会造一个 `IsVisible=false` 的临时 owner 再 `ShowDialog`，没人会点）；失败后压钉的进度窗 → **10 秒后自动关闭**（只在错误态；成功态仍按 `AppSettings.AutoCloseDelaySeconds`）。
- **退出码贯通**：`CliExitCode` 四值经 `AppShutdown.Request(desktop.Shutdown, code)` 这一个漏斗出去（`AppShutdown.cs` 早就支持传码，40 处调用方零处传非零值）。`App.CliInfra.cs` 的 `RunWithPathCollector` 里 `onCollected` 抛异常那处从默认 0 改成 `Failure`；其余几处仍默认 0 是**有意的**（多实例转发成功、提权重启成功、`--help` / `--test` 都算正常完成），注释写明「不要在 `finally` 里补一个默认 0 的 `Request`，那会盖掉内层刚判定的失败码」。
- **真机验证抓出三个「构建与单测全绿、跑起来就失效」的缺陷**（都不是语法问题，而是接线 / 判定遗漏）：
  1. **`SetupUnattendedErrorTimeout` 漏接线**。该方法只在 `Services/CliProgressPresenter.cs` 被调用；解压自建进度窗的三处（`App.CliExtract.cs` 的单文件 `RunCliExtractWithProgressAsync`、批处理 `RunCliDirectExtractBatchAsync`、`App.CliCompress.cs` 的收集窗）**从未调用** ⇒ 损坏 / 截断 / 加密 / 冲突四条解压路径照样挂在 `progress-wait-manual begin` 之后永不退出。修法：`Dialogs/ProgressWindow.axaml.cs` 加只读属性 `EffectiveUnattendedErrorTimeoutMs`（`_unattendedErrorTimeoutMs > 0 ? 覆写值 : CliHostPolicy.IsUnattended ? UnattendedErrorCloseSeconds * 1000 : 0`），在 `AutoCloseOrWaitAsync` **进入等待时现算** —— 顺带覆盖了 `--compress-separate` 的「建窗早于宿主判定」时序问题：判定晚到也照样生效。`SetupUnattendedErrorTimeout` 由此降级为「测试 / 特例覆写」，不再要求每个建窗点都记得调一次（这才是它当初漏三处的根本原因）。
  2. **批量失败行不触发兜底**。多包批处理里单包失败只 `UpdateBatchItemStatus(i, BatchItemStatus.Failed, msg)` → 置 ✗ 行 + `KeepOpenOnComplete = true`，但**不重建 `ErrorSummaryText`** ⇒ `HasErrors` 仍为 false ⇒ 只判 `HasErrors` 的兜底不生效（症状：`两包批处理(一好一坏)` 85016ms HUNG，其余全绿）。修法：判定改为 `_vm.HasErrors || _vm.HasFailures`（`ProgressViewModel.HasFailures` 是 `_batchItems?.Any(i => i.Status == BatchItemStatus.Failed) ?? false`）。
  3. **无人值守缺密码退出码是 1 而非 2**。`RunCliExtractWithProgressAsync` 的 `catch (PasswordRetryCancelledException)` 把异常转成 `captureException`，随后走通用 `return CliExitCode.Failure`。修法：加局部 `bool passwordRequired`，catch 内 `if (CliHostPolicy.IsUnattended) passwordRequired = true;`，末尾 `return passwordRequired ? CliExitCode.PasswordRequired : CliExitCode.Failure`。
- **测试**：`tests/MantisZip.UI.Avalonia.Tests/ProgressWindowUnattendedTimeoutTests.cs` 9 例全绿（`DefaultOverride_IsZero_DeferringToPolicy`、`SetupUnattendedErrorTimeout_ConvertsSecondsToMs_AndClampsNegatives`、`UnattendedErrorCloseSeconds_IsTen`、**`UnattendedHost_GetsFallbackTimeout_WithoutAnyExplicitWiring`**（核心回归：什么都不设也兜底）、`InteractiveHost_GetsNoFallbackTimeout`、`ExplicitOverride_WinsOverHostPolicy`、`PinnedErrorState_ClosesAfterTimeout`、**`PinnedBatchFailureOnly_StillClosesAfterTimeout`**（缺陷 2 的回归）、`PinnedSuccessState_IsNotAffectedByTimeout`）+ `CliHostPolicyTests`。类实现 `IDisposable`，构造与 `Dispose` 都调 `CliHostPolicy.ResetForTest()`，防无人值守态漏给同批次用例。
- **写测试踩的坑（记下来省下一个人半天）**：`window.InitBatchMode(...)` 会 `FindResource("IconCheckmark")`，无头宿主没有资源字典时抛 `System.InvalidCastException : Unable to cast object of type 'Avalonia.UnsetValueType' to type 'Avalonia.Media.Geometry'`（`ProgressWindow.axaml.cs:730`）⇒ 用例内加 `using var icons = new AppIconResources();` + `using MantisZip.Core.Models;`（`BatchItemStatus` 在 Core，不在 UI 程序集）。
- **验证脚本 `.omo/tmp/verify-cli-unattended.ps1` 的两处自身 bug**（都是「脚本写错了，不是产品坏了」）：① 只读目标用例原先把 `good.zip` 放在可写父目录、只把 `ro-target` 设只读，而 `--extract-here` 的落点是**包所在目录**（可写）⇒ 恒 exit 0。改为把包本身放进只读目录（`Make-Good $ro` + `icacls $ro /deny "${User}:(W)"` / `/remove:d`）。② 加密包用例 `ExpectMaxMs` 10000 → 20000：缺密码也走 10s 兜底、实测 12862ms，而上限只判「有没有挂死」不是性能指标。另注：`-WorkRoot` 必须传字面 Windows 路径（`-File` 参数里 `$env:TEMP` 不展开，会拼成 `F:\GitHub\MantisZip\:TEMP` 报「文件名、目录名或卷标语法不正确」）。
- **最终真机结果（13 项全 PASS）**：正常 8396ms / 损坏 12697ms exit1 / 截断 12903ms exit1 / 加密无密码 12862ms **exit2** / 同名冲突 8260ms exit0 + dup 2 份 / 不存在包 656ms exit1 / 目标只读 1011ms exit1 / 两包批处理 12934ms exit1 / 损坏包作压缩源 7800ms exit0 / H5 显式 `--unattended` 8239ms / H6 `--interactive` 63016ms（应挂住，预期）。修复前这四条「损坏 / 截断 / 加密 / 冲突」全是 >12s 强杀。
- **校验**：`-Task build -Target avalonia -c Release` 0 警告；`-Task test -Target ui-tests` 全量 **1224 通过 / 3 skip / 0 失败**；`-Task test -Target tests`（Core）全绿 21.5s；`-Task guards` **14 项全 ✅**（含 `textintegrity` 扫 `docs/` 与 `.omo/` 全部 `.md`）。
- **一处如实记下的 flake**：第一次跑全量 ui-tests 时 `MainWindowViewModelCommentTests.LoadArchive_WithComment_ShowsCommentPreview` 报 *Test Case Cleanup Failure*（`System.InvalidOperationException`），单跑该类的 2 例全绿、重跑全量不复现 ⇒ 属既有清理竞态，与本改动无关，未按规则 21 登记（不满足「可判定复评条件」这一条，且无法稳定复现）。
- **未动**：版本号（规则 2，用户未提发版，仍 0.5.10）、工程结构（不拆独立 CLI exe、不改 `OutputType=WinExe`）、输出重定向（`WinExe` 固有，明确不在本计划内）、`AppSettings.AutoCloseDelaySeconds` 默认值、GUI 压钉语义（`ProgressWindowPinTests` 仍绿）。
**2026-12-12** — 文档：v0.5.13 更换为两份「条目信息列」计划，网页类内容预览顺延 v0.5.15；补回合并时被丢弃的三行计划
- **触发**：用户「`format-aware-column-visibility.md` 和 `archive-encryption-method-column.md` 这两个计划是不是没排期？如果是，我想替换掉现在的 0.5.13，把现在的 0.5.13 内容排在 0.5.14 后面」。先查证再动笔 —— 因为「没排期」和「没登记」是两种完全不同的事故。
- **查证**：两份计划在 `docs/PLAN.md` 中**零引用**（不是排在 P3 或被标注「待评估」，是整个文件名在文件里不存在）。把 `.omo/plans/未开始` + `进行中` 的 46 份计划逐一比对 PLAN.md，查无此项的正好三份：`format-aware-column-visibility.md`、`archive-encryption-method-column.md`、`content-info-grid-layout.md`。
- **根因定位到合并**：`git show 01f915f3^1:docs/PLAN.md`（alpha 侧）= 0 命中，`01f915f3^2:docs/PLAN.md`（plans 侧）= 3 命中，`01f915f3:docs/PLAN.md`（合并结果）= 0 命中 ⇒ 解决冲突时整段取了 alpha 侧的 PLAN.md。而 `01f915f3` 的提交信息写的是「同时并入 plans 的 4 份新计划」，实际 4 份里只有 `drag-out-virtual-files.md` 的表格行进了 PLAN.md。三行原文（含工时与说明）完整存活在 `01f915f3^2:docs/PLAN.md:265-275`。
- **重排结果**（用户选方案 A：队列不动、只顺延网页预览）：
  | 版本 | 工时 | 内容 |
  |---|---|---|
  | v0.5.11 | 22-30h | 拖拽直接解压 · 收尾（主从式多投放区） ← 不动 |
  | v0.5.12 | 41-64h | 拖出给第三方文件管理器 ← 不动 |
  | **v0.5.13** | **23-30h** | **条目信息列：`format-aware-column-visibility`（6-8h）+ `archive-encryption-method-column`（17-22h）** ← 换掉原「网页类内容预览」 |
  | **v0.5.14** | 18-26h | 压缩任务队列 P0–P2 ← 不动 |
  | **v0.5.15** | 12-20h | 网页类内容预览 ← 原 v0.5.13 |
  | **v0.5.16** | 32-44h + 2-3 天 | 新功能与债务 ← 原 v0.5.15 |
- **为什么两份列计划同装一版**：`format-aware-column-visibility` 是机制（把「用户偏好」与「生效值」拆开、按格式判定列的可用性），`archive-encryption-method-column` 是它的第一个消费者 —— 后者的五列（加密方式 / 压缩方法 / CRC32 / 条目注释 / 文件名编码）**必须登记进前者的 `ColumnAvailability.IsSupported`**（`archive-encryption-method-column.md` §5.8 末尾与 §9 第 5 条已写明）。先做机制则 #90 顺手登记；反过来做要返工一次。两段合计 23-30h，与 v0.5.11（22-30h）、v0.5.14（18-26h）体量相当，属于「一个计划占一个版本」原则的合理例外。
- **第三份去哪了**：`content-info-grid-layout.md`（9-12h）同样是本轮被丢弃的行，按用户决定**留 B 档、不进 v0.5.13**，但**补回了 B 档表格**（否则下次仍然看不见）。它在 B 档的理由是它与 #90 的「卡片两行」耦合：那两行现在写在旧 4 行模型（`AppSettings.cs:404-425` 的 8 个 `TileRowShow*` / `ContentRowShow*` bool）上，槽位化后要改写，计划自估返工 2-3h。先做网格则 #90 只加两个槽位 id、不新增 bool —— 所以下一轮择优时它优先。
- **一处必须写下来的判据冲突**：`docs/PLAN.md` 分档判据第 3 条是「削减失信 bug 优先于增加功能面」，而网页类内容预览（压缩包里选中 `.htm` 时丢图丢样式）**正是命中该条才插队进 A 档的**。它现在排到了 #90 之后 —— 这是用户拍板对优先级的覆盖，不是判据推导的结果。因此新阶段注记里写明「若 v0.5.15 之后它再被后推，要重新评估，不要照旧结论继续顺延」，避免三个月后有人翻到旧结论以为判据支持后置。
- **`docs/PLAN.md` 的具体改动**：
  - 原 v0.5.13（网页类内容预览）位置整段插入新阶段：6 条 `>` 注记（分工、登记通道、返工代价、判据冲突、B 档兄弟计划、验收口径）+ 两张「做什么 / 工时分项」表 + 验收口径 + 「明确不做」四条
  - 网页预览段**整节搬迁**到队列段之后（不是就地改标题 —— 就地改会让 v0.5.15 段留在 v0.5.14 之前，编号与顺序对不上），并加「2026-12-12 再顺延」注记、`**v0.5.13 验收口径**` 改 v0.5.15
  - 债务段标题与两处「尾部缓冲」文字改 v0.5.16；`:97` 的「Office 预览切片 3 并进 v0.5.15」→ v0.5.16；B 档头部 ④「后移到 v0.5.15」→ v0.5.16
  - `**最后更新**` 2026-12-11 → **2026-12-12**
  - **A 档执行约定新增第 5 条「当前排期（2026-12-12 起，以各阶段标题为准）」**：标题以外那些「2026-x-x 排期变更」注记记的是**当时的编号**（原文常出现「原 v0.5.13」字样），阶段一换号它们全部歧义，这条权威行把口径钉在标题上
  - B 档补回 `content-info-grid-layout` 行（9-12h，末尾注明「2026-12-12 补回本表」与 `01f915f3` 丢行原因）
  - 依赖链图新增一条：`format-aware-column-visibility（v0.5.13 第一项）── ColumnAvailability 登记通道 ──▶ archive-encryption-method-column（v0.5.13 第二项）── 卡片两行 ──▶ content-info-grid-layout（B 档）`
- **四份计划头部同步**：`format-aware-column-visibility.md` 加「**排期**: v0.5.13 第一项（2026-12-12 用户拍板）」+ 排期理由 + 前置改写（原「与 #90 无代码顺序依赖」→「排期上先于 #90」）；`archive-encryption-method-column.md` 加「**排期**: v0.5.13 第二项」+ 排期说明（含五列登记义务与 B 档兄弟计划）；`compress-job-queue.md` 档位行补「2026-12-12 用户拍板『替换 v0.5.13』时本阶段**不动**」；`html-mht-chm-preview.md` 加「**排期**: v0.5.15」+ 顺延说明。
- **执行中的两次返工（教训，下次别再犯）**：
  1. 第一版改号脚本用三引号多行字符串写文本块，里面的裸 `\n` 直接落盘 → `docs/PLAN.md` 出现 **23 个 loneLF**（`bytecheck` 报 `loneLF=23`）。改为 `crlf()` 归一函数，让 `sub` / `sub_all` 内部对 `new` 一律归一后再替换。
  2. 第一版就地替换新阶段标题，导致 v0.5.15 网页预览段**留在 v0.5.14 队列段之前**（编号跳号、顺序颠倒）；且搬迁时把债务标题整个替换掉。改为「切出 → 摘除 → 插到债务段之前 → 保留债务标题」。**教训：改号类任务里「换标题」与「换位置」是两件事，一旦编号改变就意味着顺序改变，必须显式做搬迁而不是只改字符串。**
- **校验**：`pwsh -File scripts\verify-repo.ps1 -Task check` → 版本 0.5.10 六处一致、三语 1586 key、14 项守卫全过（含 `textintegrity` 扫 `docs/` 与 `.omo/` 全部 `.md`）；五份 Markdown 字节复核 `bom=False / loneLF=0 / loneCR=0 / ctrl=0`，`endCRLF` 与 HEAD 逐份一致。
- **未动**：版本号（规则 2，用户未提发版）、产品代码、`RELEASE_NOTES.md`（规则 18 属发版动作，本次是纯排期）。

**2026-12-11（晚）** — 文档：阶段重排「一个计划占一个版本」，拖拽收尾独立为 v0.5.11，分段着色退 B 档
- **触发**：用户「进度条分段着色往后推迟，要不要把这两个拖拽计划单独出一个版本？否则他们放到哪个版本都是导致版本太大？」
- **核查结论**：拖出给第三方本来就是专版（41-64h），不需要再拆；真正的病灶是 v0.5.10 把「已完成的输入控件 + CLI 的 P0 挂死修复 + 拖拽收尾 22-30h + 两个小项」挤成 42-61h。判断依据是「一个计划占一个版本」——纯样式件没有理由等 22-30h 的拖拽真机验收一起发版。
- **重排结果**（用户拍板）：
  | 版本 | 工时 | 内容 |
  |---|---|---|
  | v0.5.10 | 约 20-31h（剩余 12-18h） | 输入控件（✅ 已完成）+ CLI 无人值守 P0 + CLI 打开文件夹 + Core 临时根 |
  | v0.5.11 | 22-30h | **拖拽直接解压 · 收尾（主从式多投放区）** ← 从 v0.5.10 整段移出 |
  | v0.5.12 | 41-64h | 拖出给第三方文件管理器 |
  | v0.5.13 | 12-20h | 网页类内容预览（去掉分段着色） |
  | v0.5.14 | 18-26h | 压缩任务队列 P0–P2 |
  | v0.5.15 | 32-44h + 2-3 天 | 新功能与债务 |
- **为什么 v0.5.11 先于 v0.5.12**：两个拖拽改同一处代码（`OverlayRender` 渲染路径 / `ExecuteAfterDropAsync` 松手契约 / 中性态可见性语义），语序颠倒要返工重画；相邻两版也保证覆层行渲染器的设计思路不会凉。
- **`progress-bar-segments.md` 退 B 档**：重核发现它的落点「独立总进度条」在 v0.5.9 就被底纹版整块删除（`ProgressWindow.axaml` 那 13 行现在是 StatCard「总大小」卡，全文只剩 `:556` 的单文件进度条），`Controls/SegmentProgressBar.cs` 全仓 0 引用；「底纹只在完整档、分段条服务其他三档」的互补判据也失效（底纹现在五档共用）。计划头补「已退回 B 档 + 退档理由 + 复评条件（v0.5.10 发布后用满一个版本周期看叠加收益）」，`docs/PLAN.md` 的 B 档表格新增一行。
- **顺带修掉的旧账**：①`docs/PLAN.md` v0.5.15 标题工时 22-30h → **32-44h + 2-3 天**（表内加总一直是后者）；②v0.5.13 段末那条「2026-12-04 并入 v0.5.10」重复注记删除（v0.5.10 已自述）；③v0.5.10 标题 42-61h 与表内 40-57h 的口径不一致 —— 按新表重算为 **约 20-31h**，输入控件行的工时列写明「6-9h + 守卫与死代码 2-4h」使加总对得上；④v0.5.12 段内 8 处「v0.5.10 的 Task 7」→ v0.5.11。
- **涉及文件 8 个**：`docs/PLAN.md`（+49/-27）、`.omo/plans/未开始/drag-out-virtual-files.md`（+14/-13）、`.omo/plans/未开始/progress-bar-segments.md`（+8/-3）、`.omo/plans/未开始/compress-job-queue.md`（+1/-1）、`.omo/plans/进行中/drag-drop-direct-extract.md`（+1/-1）、`docs/KNOWN_ISSUES.md`（+1/-1，KI-027 里引用的队列阶段号 v0.5.12 → v0.5.14）、`docs/PROGRESS.md`（+2/-0）、`docs/progress-avalonia-detail.md`（+19/-0）。
- **未改**：`AppConstants.Version` 仍为 **0.5.10**（规则 2，本阶段还没发版）；`.omo/plans/已完成/*` 与 `docs/PROGRESS.md` / 本文里 12-11 之前的 v0.5.x 历史陈述一律不动（记的是「当时怎么排的」）。
- **验证**：`-Task check` ok=True（版本 0.5.10 六处 / 三语 1586 key / 14 项守卫全部通过）；五个文件 `bom=False / loneLF=0 / loneCR=0 / ctrl=0`，行尾 CRLF 与尾部换行状态均与 HEAD 一致。

**2026-12-11** — 文档：合并 `plans` 与 `beta` 到 `alpha`，阶段排期按 alpha 口径重编号
- **beta 并入（4 笔产品代码）**：`5d7df222` 批处理文件列表单行显示；`91e1b6bd` WinZip AES 密码校验改用条目本地头偏移定位数据区（issue #98）；`dba8f0f0` 损坏的 AES 包不再被报成「密码错误」；`939a2998` 智能加根默认根名补一次性迁移。**合并时必须重新构建 + 跑测试**：四笔都基于 12-05 前后的基线，文本无冲突不代表语义无冲突（`ProgressWindow.axaml` / `ProgressViewModel.cs` / `AppSettings.cs` / `PasswordService.cs` 同期都在 alpha 上动过）。
- **冲突总数 1 处**（`docs/PROGRESS.md`）：两边都在 12 月榜首插入同日条目。解法是 beta 的 `12-10` 放在「12-11 合并」之后、「12-08 拖出立项」之前。`ProgressWindow.axaml` 等源文件全部自动合并成功。

- **背景**：`origin/plans` 自 2c37af7b 起有 7 笔纯文档提交（规则 19 允许），但两边对 v0.5.9 / v0.5.10 的划分已分叉 —— alpha（12-03 收窄）的 v0.5.9 = 进度窗底纹、v0.5.10 = 输入控件 + 拖拽收尾 + 碎片清仓；plans（12-08 插队）的 v0.5.9 = 拖拽收尾、v0.5.10 = 拖出给第三方。两份 `docs/PLAN.md` 无法直接并。
- **用户拍板（三问三答）**：①排期**以 alpha 为准**、plans 的文档并进来重编号；②beta 的 4 笔修复**一起合**；③合并后 `plans` **快进追上 alpha**，分支保留但内容同步。
- **重编号映射**：plans 的「拖出给第三方」v0.5.10 → **v0.5.11**；网页预览 v0.5.11 → **v0.5.12**；压缩任务队列 v0.5.12 → **v0.5.13**；新功能与债务 v0.5.13 → **v0.5.14**。alpha 的 v0.5.9 / v0.5.10 原样保留。
- **`docs/PLAN.md` 4 处冲突的处理**：①文档头取「2026-12-11 / 0.5.10」；②v0.5.9/v0.5.10 边界补回 plans 独有的 4 个历史追加块（`二次/三次/四次/五次追加`），其中「后推到 v0.5.11」改 **v0.5.12**；③plans 的拖出阶段整段重编号后接在 v0.5.10 之后；④plans 的 `### 阶段（待定版本号）` 整节删除，改留一行「已并入 v0.5.10」记录。
- **交叉引用同步 15 处**：`:100` Office 切片 3 → v0.5.14；`:135`/`:209`/`:220` 分段着色 → v0.5.12；拖出阶段的 `v0.5.9 Task 7` → v0.5.10（4 处）、`明确不做`里的参数条带 → v0.5.10；`:241` 队列窗 → v0.5.13；`:249`/`:250`/`:252` 尾部缓冲 → v0.5.14；`:261` B 档头部 → v0.5.14；`:267` P0–P2 → v0.5.13；`:340` 依赖链 → v0.5.12。
- **「进行中」/「已归档」两张表**：`拖拽直接解压 · 视觉层收尾` 与 `压缩加速三开关 UI 收敛` 取 plans 版（措辞更新过、「已排入」改为 v0.5.10）；`VirtualFileDataObject` 归档行取 plans 版（含「2026-12-08 部分回归」说明，位置改为 v0.5.11）。
- **`docs/PROGRESS.md`**：12-08 条目（拖出立项）置于 12 月最前，版本号与 9 处交叉引用按新编号改写；新增 12-11 合并里程碑。**`docs/progress-avalonia-detail.md`** 的 12-08 条目同步（标题 `v0.5.10` → `v0.5.11`，补一行「并入 alpha 后重编号」）。
- **本地化/序列化**：零产品代码改动，`-Task check` ok=True（版本 0.5.10 六处 / 三语 1586 key / 14 项守卫）。

**2026-12-08（守卫 + ComboBox 状态色）** — ComboBox 悬停 / 按下 / 禁用态改用输入态主题色（issue #86 收尾）

**Purpose**：#86 主修复后 TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox 四类已可辨，但 ComboBox 停用后仍与它们不同色 —— 悬停态浅色实测 `#CCCCCC`、深色 `#333333`，禁用态底 `#666666` / `#999999`，都是 Fluent 12 内置值（半透明黑 / 33% 遮罩），与自定义的 `ThemeInputHoverBg`（`#EDEDED` / `#383838`）、`ThemeInputDisabledBg`（`#E0E0E0` / `#3E3E3E`）完全脱节。

**根因**：控件级样式压不过模板。Fluent 12 的 `ComboBox.xaml` 在 `:pointerover` / `:pressed` / `:disabled` / `:focus-visible` / `:error` 五条状态样式里，**直接给模板 `Border x:Name="Background"` 赋 `Background` / `BorderBrush`**，绕过 `TemplateBinding`。`App.axaml:265-273` 原有那对 `ComboBox:pointerover:not(:disabled)` / `ComboBox:disabled` 样式（连同上面那句「ComboBox 的 Background 走 TemplateBinding 到模板 Border，所以这里设的 Background 真生效」的注释）**从写下的那天起就没有生效过**——零症状：不报错、不警告、构建与测试全绿。

**修法**：

- `ThemeLight.axaml` / `ThemeDark.axaml` 的 ComboBox 覆写段各补六个键：`ComboBoxBackgroundPointerOver`、`ComboBoxBorderBrushPointerOver`、`ComboBoxBackgroundPressed`、`ComboBoxBorderBrushPressed`、`ComboBoxBackgroundDisabled`、`ComboBoxBorderBrushDisabled`（外加 `ComboBoxForegroundDisabled`），取值复用 `ThemeInputHoverBg` / `ThemeInputDisabledBg` / `ThemeInputBorder` / `ThemeTextSecondary` —— 两类输入控件共用一组语义色，主题调色时一起动。
- `App.axaml` 删掉那两条失效 Setter，把注释改写成「为什么控件级样式一定无效 + 正确入口是哪六个键」，避免下一个人再写一遍。
- 取证方式：向候选键逐个注入绿色哨兵并**重新截图**（第一版探针忘了重新截图，得出「全部无命中」的假结论），确认 hover 只吃 `ComboBoxBackgroundPointerOver` + `ComboBoxBorderBrushPointerOver`、disabled 只吃 `ComboBoxBackgroundDisabled` + `ComboBoxBorderBrushDisabled`；focus 态由 `App.axaml` 自己的 `ComboBox:focus-within` 管，与这批键无关。

**回归**：新增 `tests/MantisZip.UI.Avalonia.Tests/ComboBoxStateSurfaceTests.cs` 5 例 —— ① `App.axaml` 不得再出现控件级 `ComboBox:pointerover` / `:disabled` / `:pressed` 样式；② 两份主题字典各定义六个键且非透明；③ 两主题 × 常态 / 悬停 / 禁用三态渲染像素，期望值从主题键现取（不写死十六进制）。红绿验证：`git stash` 掉两份主题字典后 4 例转红（报「悬停态底色实测 `#CCCCCC`，期望 `#EDEDED`」），恢复后 5/5 绿；全量 ui-tests 1202 例通过。

**守卫扩展**（`inputbg`，规则 4）：反向加一条「`App.axaml` 不得出现控件级 `ComboBox:pointerover` / `:pressed` / `:disabled` 样式」，正向加一条「两份主题字典必须有那六个键」。红绿验证：把失效样式注回 `App.axaml` → 立刻报「App.axaml 出现控件级样式 'ComboBox:pointerover' —— Fluent 12 的 ComboBox 模板状态样式会整条盖掉它（静默失效）」；还原后 14 项全绿。

**踩坑**：无头用例里若把 `App.axaml` 的 `<FluentTheme />` 一并搬到 `Window.Styles`，FluentTheme 作为 `IResourceProvider` 会在**窗口作用域**被查到，比 Application 级主题字典更近，于是「键明明加了却测出旧色」——第一版测试就这样假红了两次。正确做法是搬 App 样式时**跳过 `FluentTheme`**（它属于 Application 级，由用例开头统一补一份）。

**文档同步**：`AGENTS.md` 规则 4 输入控件小节补「ComboBox 状态色只能写进主题字典」与回归入口；`docs/MAINTENANCE.md` §4 `inputbg` 行补 ①b 双向检查与 2026-12-08 事故、覆盖边界补「只查键名在不在，解析期遮蔽由渲染测试兜」。

**2026-12-08** — 计划立项：拖出给第三方文件管理器（标准虚拟文件 + 悬停切换区，v0.5.11）

- **用户指令**（原文）：「那个你看没用就删掉吧，然后是更新计划还是怎样？」→ 删掉一次性探针脚本 `scripts/probe-dragdrop.ps1`（从未入库），并按拍板的「固定 Ctrl」「写计划 + 插阶段 + 级联重编号一次提交」推进。
- **取证方式**：临时探针直调 `DoDragDrop`，逐个模式测「落点最终 `dwEffect` + 实际落盘个数 + 内容校验」。四个会原样复发的坑全部记进计划 §1.4：①`tymed` 是位掩码（Explorer Drop 阶段传 `tymed=13`），按 `== TYMED_HGLOBAL` 判断会把内容请求回 `DV_E_FORMATETC` ⇒「文件收下了但内容空」；②`dwAspect` 同样是位掩码（目标常传 `3`）；③`FileContents` 用自定义 `IStream` 时被读成全 0（长度对、内容全 0，极易误判成功）；④`IStream` vtable 索引 `Read=3`/`Write=4`，写成 4 时「校验」实际在覆盖数据。
- **修饰键实测**（同一虚拟文件、同一落点）：不按 `COPY(1)`、**Ctrl `COPY(1)` 可用**、Shift `MOVE(2)`（语义是移动，不采用）、**Alt `NONE(0)` 不可用** —— Alt+拖拽被占用为「创建快捷方式」，需要真实路径，Explorer 在 Alt 下**完全不请求** `FileGroupDescriptorW` / `FileContents`（Drop 阶段只问 `cf=50087/49574/50094/49573` 这些内部 Shell 格式）。
- **区域判定**：Explorer（`CabinetWClass` / `DirectUIHWND`）与 Total Commander（`TTOTAL_CMD` / `LCLListBox`）内部都只采到 **1 个区域** ⇒ 蓝区只能整窗一层淡底，画不出「文件区边界」；`dwEffect` 在两者上都可驱动（既见 `NONE(0)` 也见非 0），故蓝区的触发条件是「我们的决策 == 交给目标」**且** `dwEffect != NONE`，不能只看后者（Explorer 悬停时也报 `COPY`）。
- **方案要点**：①Core 新增「解码进调用方 Stream」（`ArchiveEntryExtractor` 现只有 memory / head / head-tail 三档）；②`ArchiveVirtualFiles` 负责快照 → 描述符 → 格式枚举 → `GetData` 分发，表示能力在交付前就判掉（格式只 ZIP/7z、路径无非法段且 <260、加密条目需会话内已有密码、目录展开非空）；③≤64 MB 走 `TYMED_HGLOBAL`，更大走 `TYMED_ISTREAM`；④`CustomDataObject` 的 `EnumFormatEtc` 扩成三条并按 `Available` 裁剪；⑤设置项只决定「认不出落点窗口时怎么办」，Explorer 等认得的窗口**永远默认我们自己解压**、Ctrl 临时反过来。
- **为什么单独一阶段**：用户拍板不与 v0.5.10 的 Task 7 一次做完 —— 两个方向（拖出给第三方 vs 我们自己解压的覆层）混在一个阶段会互相拖累验收；但本阶段仍排在 v0.5.10 之后，因为蓝区复用 Task 7 的覆层形态。
- **交付**：`docs/PLAN.md` 插入新阶段（合并后编号为 v0.5.11，约 33-51h，四项功能行 + 验收口径 + 明确不做），原三段顺延为 v0.5.12 / v0.5.13 / v0.5.14，9 处交叉引用同步，VirtualFileDataObject 归档行的废弃理由改写；新增计划文档 `drag-out-virtual-files.md`（398 行）；`docs/PROGRESS.md` 12 月里程碑一条。**未改任何产品代码、未动版本号**。验证：`-Task check` ok=True（版本 0.5.9 六处 / 三语 1584 key / 13 项守卫）；三份文档 `bom=False` / `loneLF=0` / `loneCR=0` / 无控制字符 / 结尾 CRLF。
- **2026-12-11 并入 alpha 后重编号**：alpha 侧把 v0.5.9 收窄为「进度窗」、v0.5.10 定为「输入控件 + 拖拽收尾 + 碎片清仓」，本阶段相应由 v0.5.10 顺延为 **v0.5.11**，其后网页预览 → v0.5.12、压缩任务队列 → v0.5.13、新功能与债务 → v0.5.14；计划文档 `drag-out-virtual-files.md` 内的阶段号引用（12 处 v0.5.9 → v0.5.10、3 处 v0.5.10 → v0.5.11）同步改写。

**2026-12-07** — 计划立项：内容视图信息区多列化（槽位网格 + 逐槽位开关）

- **用户指令**（原文）：「我刚想到一个问题，如果增加信息列，文件列表的"内容视图"就会因为信息列太多而导致每个条目占用空间太高，你看看，然后跟我讨论。」→ 实测讨论后拍板「按D推进，我本来就有计划让内容视图显示更多的数据，比如图片的像素尺寸或者音频的时长，所以改成双列甚至是三列是必须要做的。」再答「1，先不改。2，直接换成"每个槽位一个开关"。」
- **实测数据（本次关键取证）**：临时 `[AvaloniaFact]` 真实物化 Content `ItemTemplate` 泵布局读 `Bounds.Height` —— Content 单行 **155px**（= Padding 8×2 + 信息块 139px），信息块 139 = 名称 19 + 4×`ControlHeightSm`(26) + 3×`SpacingXxs`(4)；缩略图只有 128px ⇒ **行高由文字驱动，不是图片**。硬加 #90 两行 → 199 + 16 = **215px（+39%）**。改 2–3 列后信息块 75px → 行高 **144px（−7%）**、容量 4 → 6；即使三列三行（8 槽位）105px 仍 ≤ 128px，行高不动。Tile 默认两行时 275px，加两行 335px（+22%）。
- **在四个方案中做的取舍**：A 加密状态做名称行尾小锁徽标（零增长但要改状态机、且压缩方法仍无处放）；B 卡片一行并联「AES-256 · Deflate」（+19%，需改行机制支持「一行两项」）；C 保持 #90 原样（默认关，开了就 215px）；D 信息区改多列网格（−7% 且容量翻倍，但要动 15 处联动 + 假列头 + 三个回归测试）。用户选 D，理由明示为「本来就计划显示更多数据」——即 D 的价值不在消化 #90 两行，而在腾出后续字段（像素尺寸 / 音频时长）的位置。
- **为什么不并入 #90**：`#90` 是「数据从哪来」（62KB，含 Core 自解析 ZIP 中央目录、五列联动、实测语料），本计划是「容器怎么排」；并入会让 #90 从 17–22h 涨到 23–31h，并让 `card-metadata-head-window` / `format-aware-column-visibility` 被迫依赖 #90 的「卡片那半部分」。⇒ 新立 [`.omo/plans/未开始/content-info-grid-layout.md`](../.omo/plans/未开始/content-info-grid-layout.md)（约 280 行，8 项实现清单，估 9–12h），`docs/PLAN.md` B 档追加一行并置于 `format-aware` 与 `#90` 两行之前（建议先落地）。
- **方案要点**：① 抽 `Controls/CardInfoSlot` 控件（7 个 StyledProperty：`LabelText` / `ValueText` / `Ratio` / `FileBarBrush` / `DirBarBrush` / `UseDirBarBrush` / `ShowBar`），把重复 4 遍（#90 后会变成 6 遍）的「76px 标签列 + 双数据条 + 值」与那段崩溃告警注释收成一处 —— `ColumnDefinition.Width` 不得绑 `DynamicResource` 的 2026-11-07 崩溃坑位因此只剩一个。② 信息区改 `UniformGrid Columns="{DynamicResource ContentInfoColumns}"`，列数由 **ItemsControl（单实例）** 的 `SizeChanged` 按 `clamp(floor((宽 − 缩略图 − 内边距 − 间距) / 190), 1, 3)` 算并写入 view 级资源（不在每项里算，避免万级条目滚动卡顿）。选 `UniformGrid` 而非 `WrapPanel` 的依据是 `Dialogs/ProgressWindow.axaml:830-834` 已反编译确认「跳过 `IsVisible=false` 的子项、不占列位」——正是「关槽位即回流」需要的语义。③ 设置模型 8 个 bool → `TileInfoSlots` / `ContentInfoSlots` 两个 `List<string>`（有序 id `size` / `compressedSize` / `ratio` / `date`；#90 追加 `encryption` / `compressionMethod`），旧 bool 降级为 `bool?` + `[JsonIgnore(WhenWritingNull)]` 的 `Legacy*` 过渡属性，由 `AppSettings.ApplyMigrations` 一次性迁移后置 `null`（下一版连属性一起删）；**资源键名 `ThumbnailContentRow*Visible` 不变** ⇒ Tile 侧 XAML 一行都不用改。④ 假列头容器 `StackPanel` → `WrapPanel`（#90 加到 6 单元后窄窗不被裁），单元顺序/`Tag`/`Tapped`/箭头 `x:Name` 全部不动 ⇒ 排序三态与箭头状态机零改动。
- **本轮明确不做**：Tile 平铺布局多列化（用户「1，先不改」）；按格式隐藏槽位（归 `format-aware`）；槽位拖拽重排；新字段数据层本身（归 #90 / `card-metadata`）；假列头与正文列真正对齐。
- **交付**：新增计划文档（含 8 项实现清单、9 类自动化验收、8 条手动验收、7 条风险对策、5 条待确认）；`docs/PLAN.md` 更新「最后更新」+ B 档一行。**未改任何产品代码**。验证：`-Task check` 全绿（版本 0.5.9 六处 / 三语 1584 key / 13 项守卫）；两份改动文件 `bom=False` / `loneLF=0` / `loneCR=0` / 无控制字符 / 结尾 CRLF。

**2026-12-03** — 计划立项：条目信息列（加密方式 #90 / 按格式自动隐藏不可用列）

- **用户指令**（原文）：「我注意到很多信息是针对不同格式的，那么是不是要加上『不可用的信息列自动隐藏』功能比较好？」，随后逐项拍板「1视图菜单。2默认开。3不出现。」
- **起因**：讨论 issue #90（[详情列显示加密方式](https://github.com/mantis3d/MantisZip/issues/90)）时发现不同条目信息对不同格式意义不同——加密方式只在 ZIP/7z/RAR 有值，压缩后大小只在 ZIP/ISO/`.tar` 有值；现状是所有列常驻，用户点开 `.tar` 会看到整列空白。
- **关键设计点（这也是本计划的主要工时）**：`Views/MainWindow.axaml.cs:905-936` 的 `CaptureColumnStates()` 里 `Visible = col.IsVisible` **一个 bool 同时充当「用户偏好」与「当前生效值」**（`Models/WindowStateManager.cs:132` 的 `ColumnStateDto` 也只有 `ColumnId/Width/Visible/DisplayIndex`）。直接做自动隐藏会在关窗时把系统写的 `false` 落盘，用户「我在 zip 里手动关掉某列」的偏好就被格式切换永久污染。⇒ 方案定「偏好 / 生效值分离」：`ColumnStateDto` 加 `bool? UserVisible`（旧 JSON 用 `UserVisible ??= Visible` 回退），只有列头右键菜单的点击写偏好，格式切换只重算生效值。
- **其他定案**：判定**按格式不按条目**（同包混合加密条目必须逐条显示，那正是 #90 的价值）；开关放**视图菜单**（与「数据条」同区，仓库惯例是「浏览时随时切的进视图菜单、设一次不动的进设置窗」）、默认**开**；不支持的列在列头菜单里**不出现**而非置灰；卡片行（Tile/Content 四行 × 2 布局）同步跟随。
- **交付**：新增 [`.omo/plans/未开始/format-aware-column-visibility.md`](../.omo/plans/未开始/format-aware-column-visibility.md)（约 430 行，10 项实现清单，估 6–8h）；`docs/PLAN.md` B 档追加一行。**未改任何产品代码**。
- **同时完成的前置计划**：同批整理 [`.omo/plans/未开始/archive-encryption-method-column.md`](../.omo/plans/未开始/archive-encryption-method-column.md)（issue #90 本体，2026-11-27 定稿）并在 `docs/PLAN.md` 补登一行。
- **条目信息扩展三项已并入 #90（2026-12-03 定案）**：用户就「CRC32 / ZIP 条目注释 / ZIP 文件名编码」三问拍板「并进 #90 计划」、就「两份计划是否合并」拍板「保持两份」。三项与加密方式/压缩方法共用**同一次中央目录解析**（注释现在被 `ZipBinaryRewriter.cs:246` 的 `/* skip file comment */` 丢弃、文件名编码可由 `CdEntry.Flags` bit11 判定、`ArchiveItem.Crc32` 在 Core 两侧本就已填值只是 UI 零消费者），故拆开反而会导致 `ZipEntryMethodReader` 被两次改造。⇒ #90 计划从「2 列」扩为「5 列 + 2 卡片行」，工时 14–18h → **17–22h**；`docs/PLAN.md` 对应行同步。诊断型三列**只进详情列不进卡片**（卡片是「一眼扫过」场景，长注释会被省略号截断）。
- **计划文档自查精修**：逐条核对 48 处 `文件:行` 引用，修正 2 处行号（`MainWindowViewModel.cs` 的 `[RelayCommand]` 在 `:2311`、方法体从 `:2312` 起；`ColumnStateDto` 是 `public sealed class` 而非私有嵌套类），并把三处方案细化——`ColumnAvailability` 拆成 `IsSupported` / `SupportsCompressedSize` / `SupportsEntryMethods` 三个具名方法（要求 `GetCompressedSizeAvailable` 收口成单一实现，否则加格式必然漂移）、列显隐偏好改动改走**事件回调**（`ArchiveContentView` 拿不到 `MainWindow` 私有状态，范式抄既有 `CardHeaderSortRequested`）、`ApplyColumnVisibility()` 从 VM 读开关与格式（`MainWindow` 全类不持有 `AppSettings`，`:1317` 注释明确「`AppSettings.Load()` 每次读磁盘，不在此调用」）。

**2026-12-05（守卫）** — 新增 `inputbg` 守卫：输入控件的底色与边框必须由主题键独占（规则 4）

**Purpose**：issue #86 的修复靠三条约定撑着——① 输入控件不许写本地 `Background` / `BorderBrush`；② `App.axaml` 里那四条 `/template/ ScrollViewer` 透明样式与 `.flush` 压平样式必须还在；③ 必须排在全局 `ScrollViewer` 样式之后。三条都**坏得没有症状**：构建通过、测试通过、不报错、不警告，只有肉眼能看出「输入框又和背景同色了」。故按规则 23「守卫只增有事故的」补一条门禁。

**两道检查**（`scripts/verify-repo.ps1` 的 `Test-GuardInputBackground`）：

- **正向**：`App.axaml` 必须仍有 7 个选择器字符串——`TextBox` / `NumericUpDown` / `AutoCompleteBox` / `MaskedTextBox` 四条 `/template/ ScrollViewer`（`Background=Transparent`）、`TextBox.flush /template/ Border#PART_BorderElement`、`TextBox:disabled:not(#PART_EditableTextBox) /template/ Border#PART_BorderElement`、非热态 `TextBox:not(:pointerover):not(:focus-within):not(:disabled):not(#PART_EditableTextBox) /template/ Border#PART_BorderElement`。删掉任一条即失败（参照 `formatidentity` ②的「单一入口还在」写法）。
- **反向**：扫 `src/MantisZip.UI.Avalonia` 全部 `.axaml`，`<TextBox|NumericUpDown|ComboBox|AutoCompleteBox|MaskedTextBox>` 标签上出现 `Background=` / `BorderBrush=` 即失败，报 `文件:行`。豁免表 `$INPUTBG_FILE_EXEMPT` 当前为空、每项须带原因并双向核对。

**红绿验证**（两个方向都实测，验证后立即 `git checkout --` 还原）：

- 反向：向 `Views/UiTestWindow.axaml` 的 `<TextBox Width="180" …>` 注入 `Background="{DynamicResource ThemeSurfaceBgBrush}"` → 守卫报 `UiTestWindow.axaml:96 <TextBox> 写了本地 Background`（同前缀三处同时命中）。
- 正向：把 `App.axaml` 的 `<Style Selector="MaskedTextBox /template/ ScrollViewer">` 改名成不匹配的 → 守卫报 `App.axaml 缺样式 'MaskedTextBox /template/ ScrollViewer'（MaskedTextBox）`。

**文档同步**：`AGENTS.md` 维护脚本表的守卫清单补「输入控件底色归主题（规则 4）」、「十三条守卫」→「十四条」；`docs/MAINTENANCE.md` §4 标题改十四条、表格在 `agentsdoc` 前插入 `inputbg` 行、覆盖边界补一条（文本级局限：样式写在错误位置查不出——顺序错了守卫仍绿；`.cs` 里 `SetValue` 查不出；写在外层容器绕过）。`-Task check` 14 项全过。

**踩坑**：`write` 工具生成的 `.ps1` 里用双引号写正则 `"[^<>]|\"[^\"]*\""` 会 `ParserError: 数组索引表达式缺失或无效`（PowerShell 把 `\"` 当转义后引号配对错乱）⇒ 正则一律写成单引号字面量。
**2026-12-05** — 输入控件可编辑态与禁用态视觉可辨（issue #86，v0.5.10 阶段首项）

**Purpose**：issue #86「可编辑输入框使用区别于禁用态的底色（全应用）」。用户报「颜色接近」，实测是**像素完全相同**：全应用 TextBox 在「可编辑 / 禁用 / 只读 / 悬停 / 焦点」五态都是浅 `#F5F5F5`、深 `#1E1E1E`。已在 v0.5.10 阶段内排最前（纯样式改动、不碰引擎与拖拽代码）。

## 根因（三层叠加，缺一不可）

1. **全局 ScrollViewer 样式盖住输入框底色**：`src/MantisZip.UI.Avalonia/App.axaml:399` 的 `Style Selector="ScrollViewer"` 设 `Background=ThemeWindowBgBrush`，它会命中输入控件**模板内部**的 `ScrollViewer#PART_ScrollViewer`，而那个 ScrollViewer 在视觉树里位于 `Border#PART_BorderElement` **之上** ⇒ 真正画底色的 Border 被整块涂掉。这条全局样式**不能删**（37 处容器靠它上色），只能对输入控件内部的 ScrollViewer 单独强制透明。
2. **上游样式从上线起就没生效过**：`App.axaml` 原本有一条针对 `TextBox ... /template/ Border#PART_BorderElement` 的样式想设白底，但被第 1 条覆盖 ⇒ 它写在那里一年，从未产生过一个像素。
3. **116 处本地值压住主题**：19 个 `.axaml` 文件里输入控件标签上显式写着 `Background="{DynamicResource ThemeSurfaceBgBrush}"`、`BorderBrush="{DynamicResource ThemeBorderBrush}"`。Avalonia 中本地值优先级高于样式 setter ⇒ **只修样式不删这些属性，修复完全不生效**（第一版实现后真机仍是 `#F7F7F7`，就是这个原因）。

## 改动

### 主题键（`Themes/ThemeLight.axaml` / `ThemeDark.axaml`）

新增 4 个 Color + 4 个 Brush（成对，都以 `Brush` 结尾）：

| 键 | 浅色 | 深色 |
|---|---|---|
| `ThemeInputBg` | `#FFFFFFFF` | `#FF2E2E2E` |
| `ThemeInputBorder` | `#FF8C8C8C` | `#FF7A7A7A` |
| `ThemeInputHoverBg` | `#FFEDEDED` | `#FF383838` |
| `ThemeInputDisabledBg` | `#FFE0E0E0` | `#FF3E3E3E` |

同时把 Fluent 的 `TextControlBackground` / `TextControlBackgroundPointerOver` / `TextControlBackgroundFocused` / `TextControlBorderBrush` / `TextControlBorderBrushPointerOver` 指向上述键（浅 `:126-131`、深 `:125-130`），`Disabled` 保持 `{StaticResource ThemeButtonBg}`。

**浅色阶梯整体压暗一档**（否则输入框与卡片同为白，仍分不出）：「窗 `#F5F5F5→#EFEFEF`、卡 `#FFFFFF→#F7F7F7`、头/页签 `#F0F0F0→#EAEAEA`、列表 `#FFFFFF→#F7F7F7`」。效果：「输入 vs 卡片」1.00 → **1.07**、「边框 vs 卡片」1.32 → **3.14**（达 WCAG 非文本 3:1）。深色阶梯其余值不动（现状已达标），只把 `ThemeComboBoxBg` `#252525→#2E2E2E`、`ThemeComboBoxBorder` `#3E3E3E→#7A7A7A` 对齐输入框。

### `App.axaml` 样式（顺序敏感）

- `:76` 重写可编辑态（`ThemeInputBgBrush` + `ThemeInputBorderBrush`）、`:81` 新增 hover、`:86` 新增 disabled、`:90` 保留既有 focus（`ThemeAccentBrush`）
- `:399` 全局 ScrollViewer **原样保留**；`:409-420` 在其**之后**新增四条透明样式：`TextBox` / `NumericUpDown` / `AutoCompleteBox` / `MaskedTextBox` 的 `/template/ ScrollViewer`（Avalonia 无 CSS specificity、同名属性后者胜 ⇒ 必须在全局那条之后）
- `:425-442` `.flush` 类：`TextBox.flush` 的 Border 与 ScrollViewer 透明、`AutoCompleteBox.flush` 模板内 TextBox 压平（BorderThickness 0 / Padding 0）
- `:265-273` ComboBox 补 hover / disabled（ComboBox 背景走 `TemplateBinding`，真生效，无需穿透模板）

### 死代码清理（19 文件 116 属性）

脚本按「输入控件标签区间内删除 `Background`/`BorderBrush` 且值为 `Theme*Brush`」精确删除，保留 `Transparent` 与 `Foreground`：`ArchiveContentView`(2) / `CustomFilePickerControl`(4) / `DynamicFormatOptionsPanel`(18) / `FileFilterEditor`(12) / `MainFilterBar`(12) / `QuickPathControl`(2) / `AddCustomFormatDialog`(6) / `AddFavoriteDialog`(4) / `ArchiveCommentDialog`(2) / `CodePageInputDialog`(2) / `CompressSettingsWindow`(4) / `EditAdaptiveRuleDialog`(2) / `IconTestWindow`(2) / `InputDialog`(2) / `PasswordEditDialog`(1) / `ProgressWindow`(4) / `PreviewPanel`(4) / `SettingsWindow`(29) / `UiTestWindow`(4)。

### `flush` 挂载 9 处 + 状态矩阵

`Views/MainWindow.axaml`（状态栏只读框）、`Dialogs/ProgressWindow.axaml`（`StatusLineBox` / `ErrorSummaryRedBox` / `ErrorSummaryYellowBox`）、`Dialogs/IconTestWindow.axaml`（资源键只读框）、`Views/PreviewPanel.axaml`（文本 / HTML 只读正文）、`Controls/PathBreadcrumb.axaml`（`EditBox`）、`Controls/ArchiveContentView.axaml`（`TreeSearchBox`）。

`Views/UiTestWindow.axaml` 新增 88 行 `Block C2`：5 状态 × 4 控件类型的验收矩阵（便于后续任何一次主题改动肉眼回归）。

## 测试

新建 `tests/MantisZip.UI.Avalonia.Tests/InputControlContrastTests.cs`（8 例）：

- `Theme_DefinesFourInputStateBrushes`（Light/Dark 各一）— 四键存在且非空
- `InputStates_AreVisuallyDistinguishable`（Light/Dark 各一）— `MinInputVsSurface=1.05` / `MinBorderVsSurface=3.0` / `MinDisabledVsInput=1.2`
- 四条源码绊线：`AppAxaml_SilencesScrollViewerInsideInputControls`（四条透明样式都在）、`AppAxaml_GlobalScrollViewerStyleComesBeforeInputOverrides`（顺序断言，防止后人把新样式写到全局之前）、`AppAxaml_InputBorderStylesUseInputStateBrushes`（可编辑/hover/disabled 三态各用各的键）、`AppAxaml_FlushClassKeepsInlineTextBoxesTransparent`

**为什么像素断言进不了 CI**：`AvaloniaXamlLoader.Load(new Uri("avares://.../App.axaml"))` 返回 Application 但 `Styles.Count == 0`；`new App()` + Load 抛 `XamlLoadException: No precompiled XAML found`。所以 CI 只做「主题契约 + 源码结构」断言，像素由真机截图核对。

**踩坑：必须用 `[AvaloniaTheory]`**，普通 `[Theory]` 会抛 `InvalidOperationException: Could not create IAssetLoader : maybe Application.RegisterServices() wasn't called?`。

## 验证

- `-Task build -Target avalonia --no-incremental` 0 警告
- 红绿：`git stash push -- App.axaml ThemeLight.axaml ThemeDark.axaml` 后 8/8 全红，恢复后 8/8 全绿
- `-Task test -Target ui-tests`（Release `--no-restore`）全绿；`-Task check` 版本 0.5.10 六处 / 三语 1586 key / 13 项守卫全过
- 真机取证 `.omo/tmp/i86/compress-Light.png` / `compress-Dark.png`（1151×884）：模板框内部 `#FFFFFF` / `#2E2E2E`，左边框 `x=118` = `#8C8C8C`，卡片 `#F7F7F7` / `#252525`

## 踩坑

- **真机截图选错窗口**：按「最大面积」会选中 `AvaloniaSimpleWindow`（DWM 阴影占位，`IsWindowVisible=False`）或 splash。正确判据 = `GetWindowThreadProcessId == pid` **且** `IsWindowVisible == true` **且** 标题匹配 `*压缩设置*`；还要 `SetWindowPos(..., HWND_TOPMOST, 0,0,0,0, 0x43)` 才能压在 IDE 之上。
- **无头测试里 `FluentTheme` 必须挂 `Application.Current.Styles`**（挂 `Window.Styles` 时控件没有模板，视觉树里连一个 Border 都找不到）；主题字典可挂 `Window.Resources.MergedDictionaries`。
- **PowerShell 删 XAML 属性后残留 `'  />'`**，需 `[regex]::Replace($clean, '[ \t]{2,}(/?>)', ' $1')` 收敛。

## 未做（明确留白）

- 守卫 `inputbg`（禁止输入控件标签上逐控件设 `Background`/`BorderBrush` + 要求 `App.axaml` 保留四条透明样式）未落地。前置的死代码本轮已清完，下一轮可直接上。
- 输入控件配色设置项 / 主题预设：明确不做（见计划 §8）。
**2026-12-04（排期）** — issue #86 输入控件可编辑态并入 v0.5.10 作阶段首项，版本号升 0.5.10

**Purpose**：用户指令「进度条窗口先这样吧，把输入控件可编辑态与禁用态视觉区分 `input-control-surface.md` 这个计划提到 0.5.10 里面」。此前该计划（2026-11-13 立项，来自 issue #86「可编辑输入框使用区别于禁用态的底色（全应用）」）挂在 A 档最末的「### 阶段（待定版本号）」独立小节 —— 当时 v0.5.7 还在进行中、版本号归属未定，所以刻意不编号。

**为什么不整体顺延**：另一种理解是把 #86 升为 v0.5.10、现有各阶段各后推一位。实测代价不对等 —— `docs/PLAN.md` 与三份进度/计划文档里 `v0.5.10`~`v0.5.13` 共约 101 处引用，其中 30 处在 `docs/progress-avalonia-detail.md`、22 处在 `docs/PLAN.md`，且大量是**历史条目里的「当时它叫 v0.5.10」**，一旦重编号就全部失真（要么改错历史，要么留下自相矛盾的记录）。而「并入当前 v0.5.10」只动一处小节，编号零变化。

**改动清单**：
- `docs/PLAN.md`：阶段标题 `### 阶段 v0.5.10 —— 拖拽收尾与碎片清仓（约 34-48h 码时）` → `### 阶段 v0.5.10 —— 输入控件视觉区分、拖拽收尾与碎片清仓（约 42-61h 码时）`；在「2026-12-03 由 v0.5.9 顺移」之前插入两条 `>` 说明（并入原因与阶段内顺序 / 版本号升 0.5.10）；任务表首行前插入输入控件两行（视觉区分 6-9h + 样式守卫 `inputbg` 与 62 处死代码清理 2-4h）；验收口径前置输入控件四条 + 压暗无断层；段尾追加「**明确不做**（输入控件部分）」，与 v0.5.11 的「明确不做」各自独立；A 档尾部「### 阶段（待定版本号）」整节（15 行）删除、`## B 档` 前的 `---` 保留；「最后更新」2026-12-02 → 2026-12-04。
- `.omo/plans/未开始/input-control-surface.md`：状态头补 `**排期**: **v0.5.10 阶段首项**（2026-12-04 用户指令并入）`；「分支」行原写「本文件与 `docs/PLAN.md` 的改动在 `plans` 分支完成（规则 19）」，改为「按规则 1 直接在 `alpha` 上随计划台账提交」并注明缘由（`plans` 自 2026-11-26 起已并入 alpha 全部代码，双分支维护文档不再必要）；§9 第 1 项「版本号」标记 ~~删除线~~ + ✅ 已定；§1.2 待拍板清单同步收窄为「分支 + 守卫是否同批」；§10「相关既有计划」的 `AXAML 编译期绑定` 阶段号 v0.5.10 → **v0.5.13**（2026-11-27 顺延后一直没更新的过期引用）。
- 版本号六处 0.5.9 → 0.5.10：`src/MantisZip.UI.Avalonia/AppConstants.cs`、`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj`、`docs/PLAN.md`、`docs/PROGRESS.md`、`installer.iss`、`installer-selfcontained.iss`。**只升版本号，未产生 v0.5.10 的任何产品代码**（v0.5.9 内容已于 2026-12-01 标 ✅ 并冻结）。

**踩坑**：
- `write` 工具产出的是 **LF**，而本仓 `.md` / `.cs` / `.iss` 全是 CRLF。用 `write` 生成 PowerShell 脚本后，脚本里的多行 here-string 字面量同样是 LF，`$text.Contains($old)` 对 CRLF 文件**静默匹配不到**（报 `NOT FOUND [stage-table]`）⇒ 所有 here-string 必须先 `$s.Replace("`r`n","`n").Replace("`n","`r`n")` 归一化再比对。本次前两轮分别栽在「字面量 LF vs 文件 CRLF」和「`'...'` 单引号 here-string 里 `` `r`n `` 不展开」两处。
- 删整节时若只用 `IndexOf(起始标题)` 截到 `IndexOf('## B 档')`，会把两者之间的 `---` 分隔符一起吞掉，导致 A 档直接接 B 档标题。正确做法是保留分隔符：`$t.Substring(0,$si) + '---' + CRLF*2 + $t.Substring($ei)`。
- Markdown 里连续的 `>` 引用块**之间必须留空行**，否则渲染时并成同一段。本次批量插入两条说明时漏了空行，`2026-12-03 由 v0.5.9 顺移` 那条被并进了上一条。

**验证**：`-Task version` 六处一致（0.5.10）；`-Task check` 三项全绿；`docs/PLAN.md` 阶段标题层级正确（v0.5.5 … v0.5.13 共 10 个 `###`，无「待定版本号」残留小节）；三个文档 + 计划文件 `bom=False / loneLF=0 / loneCR=0 / ctrl=0`。

---

**2026-12-10** — 包内根目录「智能加根」的默认根名写着 `{parent}`、实际按压缩包文件名跑（出厂默认改了却没配套迁移）

**Purpose**：用户报告设置页「默认根目录名」的提示写着默认 `{parent}`，但实测不是。本机 `%LOCALAPPDATA%\MantisZip\settings.json` 里是 `"CompressRootName": ""`、`"CompressRootMode": 2`（智能加根）。

**根因（数据迁移缺失，不是渲染逻辑错）**

`9453ce9d`（2026-11-30，随 v0.5.8 发布）把 `src/MantisZip.UI.Avalonia/Models/AppSettings.cs` 里 `CompressRootName` 的出厂值从 `""` 改成 `"{parent}"`，`src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json` 同步改了。但读盘链路 `Load()` → `LoadCore()` → `TryReadSettings()` → `ApplyMigrations()` **只做反序列化，没有默认值迁移**：

- 升级用户磁盘上遗留的 `""` 原样读到内存，`CompressSettingsViewModel.cs` 的 `WrapRoot = settings.CompressRootName;` 拿到的就是空串；
- 执行期 `ArchiveRootPolicy.ResolveWrapName` 的空串分支 `if (string.IsNullOrEmpty(raw)) return GetWrapName(null, fallbackArchivePath);` 回落到「压缩包文件名去扩展名」；
- 新默认只对 `CreateWithDefaults()`（全新安装）生效。当时的细节文档自己写了「本机已有的 `"CompressRootName": ""` 不会被覆盖，新默认只对全新安装生效」，等于默认接受了「文字说 A、实际按 B」。

**修法（一次性按版本号迁移）**

`AppSettings` 新增 `CompressRootNameDefaultsVersion`（0 = 0.5.8 之前写盘，1 = 已对齐），`ApplyMigrations` 里调 `MigrateCompressRootNameDefaults`：

```csharp
internal static void MigrateCompressRootNameDefaults(AppSettings settings)
{
    if (settings.CompressRootNameDefaultsVersion >= CurrentCompressRootNameDefaultsVersion)
        return;

    // 只补「空 / 纯空白」：用户填过任何内容（字面名或别的模板）都原样保留
    if (string.IsNullOrWhiteSpace(settings.CompressRootName))
        settings.CompressRootName = "{parent}";

    settings.CompressRootNameDefaultsVersion = CurrentCompressRootNameDefaultsVersion;
}
```

**为什么按版本号而不是「看到空串就补」**：「留空 = 用压缩包文件名」是既有合法语义（用户可主动清空）。仅凭 `""` 分不出「旧版遗留」与「用户刻意清空」，凭空串判断会让用户第二次启动时被改回 `{parent}`。版本号随值一起落盘，第二个版本起不再补。

**配套**：出厂快照 `Resources/Defaults/settings.json` 加 `"CompressRootNameDefaultsVersion": 1`；三语 `Settings_Compress_RootName_Hint` 把「出厂默认 {parent}」改成「默认 {parent}」（迁移后旧机也真是 `{parent}`，措辞不再有「出厂 vs 实际」的落差）。

**回归测试**：`tests/MantisZip.UI.Avalonia.Tests/AppSettingsResilienceTests.cs` 五例 —— 旧空串被补、缺键被补、自定义名保留、迁移后主动清空仍生效（断言重载后仍为 `""`）、`CompressRootNameDefaultsVersion = 1` 时幂等。后两例专门钉住「不能靠空串判断」。

**注意**：`edit` 工具会抹掉 UTF-8 BOM，三份 `strings.*.json` 都是带 BOM 的，改完必须按字节核对（`efbbbf` + 全 CRLF）。

**2026-12-04（补充）** — 进度窗完整档「总大小」卡在压缩全程不出现（派生属性漏通知）

**Purpose**：用户用 `dotnet run` 实测截图，完整档压缩进行中（2%）只有 5 张卡 —— 压缩包 / 已处理 / 已压缩 / 仅存储 / 跳过，「📏 总大小」整张缺失；而同屏矮条已经出现新加的「共 483 个文件」，说明构建是新的、问题在代码。

**根因（通知缺失，不是显隐条件错）**

`src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs` 里：

```csharp
public bool ShowStatsTotalSizeCard => !HasStatsCompression && !string.IsNullOrEmpty(StatsTotalSizeValue);
```

- 数值 `_statsTotalSizeValue` 在**压缩进行中**就由 `SetProgress` 的 `p.TotalBytes > 0` 分支填上（`if (p.TotalBytes > 0) { ... StatsTotalSizeValue = sizeText; }`）；
- 但全仓只有 `NotifyCompressionStatCards()` 会 `OnPropertyChanged(nameof(ShowStatsTotalSizeCard))`，而它只由**收尾的压缩后字节回填**（`p.TotalCompressedBytes > 0`）调用；
- 结果：压缩全程 XAML 的 `IsVisible="{Binding ShowStatsTotalSizeCard}"` 停在初始 `false`，直到收尾时「总大小」让位给「体积」卡 —— 这张卡因此在**整个可见周期里一次都没出现过**。

无头探针实测（喂 `TotalBytes = 781MB / TotalFiles = 483` 的压缩中途上报）：

```
StatsTotalSizeValue = '781 MB'          ← 值已经有了
ShowStatsTotalSizeCard = True            ← 计算属性也是 true
通知到 TotalSize 的属性 = [StatsTotalSizeValue, StatsTotalSizeText, LiteTotalSizeValue]   ← 唯独没有显隐
```

**修法**

通知挂回源属性，用 CE 生成的 partial 钩子（一处覆盖所有赋值点）：

```csharp
partial void OnStatsTotalSizeValueChanged(string value) =>
    OnPropertyChanged(nameof(ShowStatsTotalSizeCard));
```

**回归测试** `tests/MantisZip.UI.Avalonia.Tests/ProgressTotalSizeCardTests.cs`（2 例）

1. `CompressMidway_ShowsTotalSizeCard_AndNotifiesVisibility`：喂压缩中途上报，断言 `HasStatsCompression` 仍为 false、数值非空、`ShowStatsTotalSizeCard` 为 true，且 PropertyChanged **确实发出过** `ShowStatsTotalSizeCard`。
2. `CompressBackfill_HandsCardOverToVolumeCard`：先中途、再喂 `TotalCompressedBytes`，断言「体积」卡接管、「总大小」让位（同屏会重复）。

红绿验证：`git stash push -- src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs` 后第 1 例准确转红 —— `Assert.Contains() Failure: Item not found in collection / Not found: "ShowStatsTotalSizeCard"`；`git stash pop` 后两例全绿。

**真机取证**（脚本 `C:\Users\Admin\AppData\Local\Temp\mz-totalsize.ps1`，`--compress-quick` 单包 8×40MB，`DwmGetWindowAttribute(hwnd,9)` + `CopyFromScreen` 连拍）

`C:\Users\Admin\AppData\Local\Temp\proto-shot\arccards\ts1-860\05-862x517.png`（6%）与 `09-862x517.png`（14%）：完整档卡片行变成 6 张 —— 压缩包 1/1（320 MB）· 已处理 0→1（20 MB→44 MB）· 已压缩 8（320 MB）· 仅存储 0（0 B）· 跳过 0（—）· **📏 总大小 8 / 320 MB**；矮条 `⚡ 12.64 MB/s  📄 共 8 个文件  …  📊 6% ⏱ 00:00:01 ⏳ 00:00:23`。

**踩坑**

1. **派生属性的通知必须挂在它能变化的所有源属性上**，不能挂在「另一条业务分支」上。`NotifyCompressionStatCards()` 看起来是这张卡的专属通知口，但它只在那条分支上被调用，于是别的赋值路径必然漏。判定方法：在无头探针里订阅 `PropertyChanged` 打印全部属性名，看目标属性在不在里面 —— 比读代码找调用点可靠。
2. **`IsVisible` 只反映控件自身值**，父容器隐藏时它仍返回 `true`；无头测试要判断「屏幕上看得到」必须用 `IsEffectivelyVisible`。
3. **`Xunit.Abstractions` 命名空间在 ui-tests 项目不可用**（`CS0234`），但 `ITestOutputHelper` 类型本身可用（只 `using Xunit;`）。

**2026-12-04（深夜）** — 进度窗压缩汇总并卡为「体积」，压缩率与文件数移入矮条，终态汇总降级为仅列表档

**Purpose**：用户在同日「压缩端按压缩包计数」的真机截图上继续挑冗余，指出三处信息重复 + 一处高度浪费：①「压缩前」「压缩后」两张卡的文件数完全相同（代码里 `StatsAfterCount => StatsBeforeCount`，本来就是同一个属性），只有体积不同；②「压缩率」卡第三行 `1.37 MB→1.46 KB` 与卡片行下方的终态汇总「压缩后 1.46 KB」说的是同一件事；③完整档 13 张卡在 862 宽折两行，最后一张「压缩率」独占第二行，白吃约 76px。

**并卡：压缩前 / 压缩后 → 体积**

- 删 `StatsBeforeLabel` / `StatsAfterLabel` / `StatsRatioLabel` / `StatsAfterSize` / `StatsAfterCount` / `StatsRatioDetail`，新增 `StatsVolumeLabel`（新 key `Progress_Stats_Volume` = 体积 / Size / 體積）与 `StatsVolumeSubValue`。
- 主值保留 `StatsBeforeSize`（压缩前大小），副值 `StatsVolumeSubValue => _overallCompressedBytes > 0 ? $"→ {FormatUtil.FormatSize(_overallCompressedBytes)}" : "—"`。
- **副值带箭头不是装饰**：卡片统一是「数量在上、大小在下」，并在后若副值只写 `1.46 KB`，会与「主值 = 大小、副值 = 数量」的读法打架；`→` 一句就把「从多少到多少」说完。宽度实测约 65px，未超过卡片 `MinWidth=72`，因此卡片行不会因为这张卡被撑回两行。
- 压缩率不再进卡（`StatsRatioValue` 只服务矮条），`:0.#` 格式保留（1.37 MB → 1.46 KB 是 0.1%，` :0` 会显示 0%）。

**矮条：压缩率 + 文件数**

- 新增 `ShowFooterCompression` / `FooterCompressionText` / `ShowFooterTotalFiles` / `FooterTotalFilesText`，取代原来的 `ShowOverallCompressionMeta`。
- `FooterCompressionText => IsFullLevel || ShowTerminalSummary ? StatsRatioValue : OverallCompressionText`：**完整档只留百分比**（体积看「体积」卡）、**列表档终态也只留百分比**（体积看终态汇总组的「压缩后」）、列表档运行中给「大小 (率%)」。
- `ShowFooterTotalFiles => IsFullLevel && _statsTotalFiles > 0`，文案 `共 {0} 个文件`（新 key `Progress_Stats_TotalFiles`）。
- **文件数必须进矮条而不是省掉**：`TotalCompressedBytes` 全仓只有 `src/MantisZip.Core/Engines/ZipEngine.Compress.cs:779-810` 后置回填（且 `options.SplitSize <= 0` 才做），`SevenZipEngine` / `TarGzEngine` 从不赋值 ⇒ `HasStatsCompression` 为 false、「体积」卡整张隐藏。此时文件数如果只放在那张卡里就彻底丢了。

**终态汇总降级为仅列表档**

- `ShowTerminalSummary => HasCompletionStats && IsListLevel`（原 `&& !ShowLiteCards`，即完整档 + 列表档都显示）。完整档已用统计卡说了「生成几个包 / 压缩后多大」，列表档没有这些卡，才是它唯一该存在的档位。
- 🔴 **判档必须用 `IsFullLevel`，不能用 `IsFullDensity`**：`src/MantisZip.UI.Avalonia/Models/ProgressDisplayMode.cs` 里 `ProgressDetailLevel.List => (List, Full)` —— 列表档的密度也是 Full。首版用密度判「完整档」，`FooterTotalFiles_ShowsInFullLevelOnly` 与 `FooterCompressionText_IsPercentInFullLevel_AndSizePercentInListLevel` 两例立刻红（`Assert.False() Failure Expected: False Actual: True`），列表档被误判成完整档。

**顺带消掉的三处真机重复**

1. 列表档终态同屏两个「⚡ 平均速度」：终态汇总组一个 + 矮条速度项一个（`FooterSpeedValue` 在 `SpeedText` 清空后回落 `CompletionSpeedText`）⇒ `HasFooterSpeed` 加 `!ShowTerminalSummary`。
2. 列表档终态「压缩包 5/5」与「生成 5 个压缩包」并存 ⇒ `ShowFileCountInFooter` 加 `!ShowTerminalSummary`。
3. 列表档终态「压缩后 1.46 KB」与「🗜 1.46 KB (0.1%)」大小重复 ⇒ `FooterCompressionText` 的 `ShowTerminalSummary` 分支。
4. 另修终态矮条残留「⏳ 00:00:01」：`FreezeCompletion()` 清了瞬时速度却没清剩余时间，把终态前最后一次 ETA 采样留在了右端 ⇒ 同时 `_lastEtaSeconds = null; RemainingText = string.Empty;`。

**KI-026 一并修掉（📦压缩包停在 N-1/M）**

- 根因：末帧进度与「切到最后一项」的可见性回调是两条消息，前者优先级更高先到；而 `SetCurrentBatchItem` 有 `if (_finalElapsed != null) return;` 早退守卫 ⇒ 终态下 `_currentBatchIndex` 可能停 M-2。
- 修法：`FreezeCompletion()` 里 `if (_isBatchMode && _batchItems is { Count: > 1 }) UpdateFileCountText(_batchItems.Count, _batchItems.Count, isBatch: true);` —— 终态所有行都已走完，包数必然全部处理过，直接收敛，不等迟到回调。中间过程的滞后不管（那是队列重构的范围）。

**测试**

- `CompressionStatCards_PopulateAfterBackfill_AndTotalSizeCardYields` 改断言 `StatsVolumeSubValue` 含 `600` 与 `→`。
- 新增 `FooterCompressionText_IsPercentInFullLevel_AndSizePercentInListLevel`、`FooterTotalFiles_ShowsInFullLevelOnly`。
- `CompressionStatCards_RaisePropertyChanged_OnBackfill` 与另一处属性名清单同步换新属性名。
- `ProgressWindowXamlTests.ProgressWindow_TerminalStats_AppearInInfoArea` 在 `SetComplete` 前加 `vm.DetailLevel = ProgressDetailLevel.List;`（三项已降级为仅列表档）。

**真机取证（862 宽，脚本 `C:\Users\Admin\AppData\Local\Temp\mz-arc-cards.ps1 -Level full|list`）**

- 完整档：卡片行 **11 张单行**（📦压缩包 5/5 · ⏭跳过 0 个包 · ❌出错 0 个包 · 🔄已覆盖 1 个包 | 1px 竖线 | ✅已处理 6 · 🗜已压缩 6 · 📄仅存储 0 · ⏭跳过 0 · 📦体积 1.37 MB / → 1.46 KB），窗口 **649px**（并卡前 725px，矮 76px）；矮条 `🗜 0.1%  📄 共 6 个文件 … 📊100% ⏱00:00:00`。
- 列表档：矮条 `📦生成 5 个压缩包 · 📉压缩后 1.46 KB · 🗜 0.1% … 📊100% ⏱00:00:00`，三处重复全部消失。

**踩坑**

- `IsFullDensity` ≠ 完整档（列表档密度也是 Full），判档一律 `IsFullLevel`。
- `NotifyCompressionStatCards()` 必须调 `NotifyChannelMetaVisibility()`，否则矮条上依赖 `HasStatsCompression` 的项不会跟着刷。
- `RefreshCompletionStats()` 必须调 `NotifyChannelMetaVisibility()`：三项互斥显隐全依赖 `HasCompletionStats`，只在 `FreezeCompletion` 里改值不会触发重算。
- 改三语 JSON 用 `List[string]` 逐行重建再 join 时，若某个插入分支吃掉行尾，会把两个 key 拼成一行；写前 `ConvertFrom-Json` 校验能立刻抓到，写后还要按行回验一次。

**2026-12-04（晚）** — 压缩端统计卡改为按压缩包计数（跳过 / 出错 / 已覆盖 / 追加 / 重命名）

**Purpose**：用户在完整档发现压缩流程没有「已覆盖」卡（「跳过」是有的），追问「压缩流程下不会有跳过和出错吗？这两个不应该恒为 0 吧？」。查下来不只是缺一张卡——**压缩端整组统计卡的单位都错了**：解压的产物是 N 个条目、压缩的产物是 N 个压缩包，而进度窗把压缩端也按条目计数。

**三处口径错位（逐条取证）**

| # | 现象 | 根因 |
|---|---|---|
| 1 | 「跳过」在压缩端数的是读不出来的**源文件** | `bcb9a841` 给压缩四引擎接的是条目级 `ConflictStatsCounter`，它数的是「这个文件没读出来」，而用户看批处理想知道的是「这个源没压成包」 |
| 2 | 「已覆盖」整卡被隐藏且**从未记账** | `ZipEngine.CompressGroup.cs:135-136` 的 `overwrittenNames.Add(normalized)` 只服务 copy-mode 的 `keepEntryNames`；`SevenZipEngine.cs:2639-2640` 的 `deleteIndexes[existing.Index] = null` 只删旧条目。两处都识别出了「同名条目被替换」，**都没调 `RecordOverwritten()`**。全仓 44 处 `RecordOverwritten` / `RecordFailed` 全部落在解压路径 |
| 3 | 「出错」被隐藏（`ShowFailedConflictCard => !IsCompressFlow`） | 压缩侧确实**没有逐条目 `Failed`**：单文件失败走「重试 / 跳过 / 中止」（`ReadErrorHandler`），整包失败才是 `catch Exception`。所以按条目隐藏是对的，但应该显示**包级**失败数 |

**用户拍板的六项建模**（讨论记录见 `.omo/plans/进行中/compress-archive-outcome-cards.md` §八）
压缩端产物六种互斥去向 = 生成新包 / 已覆盖 / 追加 / 重命名 / 跳过 / 出错。
- **追加不算「已覆盖」** —— 单列一张「追加」卡（覆盖是「旧包内容没了」，追加是「旧包内容还在」）
- **重命名也算产物去向** —— 单列「重命名」卡
- **条目级「跳过」保留** —— 压缩时文件读不出来仍是有效信息，与包级同屏共存
- **不复用条目级卡、新建包级卡用 `IsVisible` 切换** —— 理由：同一张卡两套口径最容易出错，分开建便于维护

**Core 改动**
- 新增 `src/MantisZip.Core/Utils/ArchiveOutcomeCounter.cs`：五槽 `_skipped` / `_failed` / `_overwritten` / `_added` / `_renamed`，`Record*()` 走 `Interlocked.Increment`，`ApplyTo(ArchiveProgress)` 写对应字段并返回。
- `src/MantisZip.Core/Abstractions/ArchiveEngine.cs` 的 `ArchiveProgress` 新增 5 个 nullable `long?`：`SkippedArchives` / `FailedArchives` / `OverwrittenArchives` / `AddedArchives` / `RenamedArchives`。
- `src/MantisZip.Core/Services/CompressService.cs`：`CompressSeparateAsync` 与 `CompressSingleAsync` 各在源不存在、冲突取消、冲突重命名、冲突追加、冲突覆盖、异常六处记账；`ReportOverallProgress(progress, current, total, currentFile, outcomes)` 统一带出。
- **关键坑**：`ResolveConflictAsync` 在**输出不存在时也返回 `Overwrite`**（`if (!File.Exists(outputPath)) return new CompressConflictResolution(CompressConflictAction.Overwrite, null);`）⇒ 判「已覆盖」必须在调用前存 `File.Exists(outputPath)`，否则每个新包都会被记成覆盖。单测 `NewArchive_IsNotCountedAsOverwritten` 钉住。

**UI 改动**
- `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs`：五个计数 + `IsBatchFlow => _isBatchMode && _statsArchivesTotal > 1`；五张包的显隐 `ShowSkippedArchivesCard`（计数 > 0 或…见下）、`ShowFailedArchivesCard`、`ShowOverwrittenArchivesCard`、`ShowAddedArchivesCard`、`ShowRenamedArchivesCard`；`ShowArchiveLevelCards` / `ShowArchiveLevelSeparator` 控制整组与分隔符。
- `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml`：`StatsCardsPanel` 内 `WrapPanel` 最前放包级组，随后 `Rectangle Width="1" Height="{DynamicResource ControlHeightXl}"` 分隔符，再是原条目级组；📦压缩包从原第 2 位搬到最左。
- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs` + `Views/MainWindow.axaml.cs:363` + `ViewModels/MainWindowViewModel.Compress.cs`：新增 `PendingCompressFlow` 通道，`AddToArchiveAsync` 包在 `RunWithProgress` 里时补设 `IsCompressFlow`。

**两处真机才暴露的细节**
1. **包级卡只有两行、比左右三行卡矮** ⇒ 垂直居中后数值行基线低 8-10px。给五张包级卡补 `SubValue="—"` 占位（`StatCard.RefreshResolved` 的 `IsDash` 分支会自动回落次要色），三行等高、基线对齐。
2. **包级卡标题渲染成「跳过　个包」** —— 原实现 `T("Progress_Stats_SkippedArchives", string.Empty).Trim()`，而该 key 是「跳过 {0} 个包」，传空串就留下「跳过　个包」。改为标题复用条目级短标签、数值带单位：新增 `Progress_Stats_ArchiveCountFmt` = 「{0} 个包」/「{0} archives」/「{0} 個包」，五张卡的 `Value` 绑 `Stats*ArchivesValue`。三语 key 1589 → 1587。

**测试**（新增 21 例）
- `tests/MantisZip.Tests/Utils/ArchiveOutcomeCounterTests.cs`（5 例）：各槽独立计数、`ApplyTo` 字段映射、`Reset`。
- `tests/MantisZip.Tests/Services/CompressOutcomeBookingTests.cs`（8 例）：六决策点各一例 + 「新包不算覆盖」 + 「无异常时 FailedArchives 为 0」。用私有 `SyncProgress : IProgress<ArchiveProgress>` —— **不能用 `System.Progress<T>`**，它经线程池异步派发，`await` 返回时回调可能还没到。
- `tests/MantisZip.UI.Avalonia.Tests/ProgressArchiveCardsTests.cs`（8 例）：批处理显示 / 单包隐藏 / 解压全隐藏 / 0 值隐藏 / 分隔符条件 / `IsBatchFlow` 通知 / 标题短标签 + 数值带单位。
- **坑**：`window.InitBatchMode(paths)` 会走 `PauseButtonIcon.Data = (Geometry?)FindResource("IconPause")`，无头宿主没有资源字典 ⇒ 抛 `InvalidCastException: Unable to cast 'Avalonia.UnsetValueType' to 'Geometry'`。测试里改调 `vm.InitBatchMode(paths)`。

**验证**
`-Task build -Target core` / `-Target avalonia -c Release` 0 警告；`-Task test -Target tests` ok:true；`-Task test -Target ui-tests` ok:true（1178 例）；`-Task i18n` 1587 key；`-Task check` 13 项守卫全过。真机截图：`fix3-860\08-862x725.png`（862×725，覆盖场景）、`rn-800\11-802x710.png`（重命名场景），三倍放大 `zoom-fix3.png` 确认三行基线对齐。
**2026-12-03（回归）** — 进度窗轻量三档「跳过」卡挤占第二行（12-01 引入的回归）

**Purpose**：用户在标准 / 极简视图实测发现状态卡片排成两行、「跳过」独占第二行（`docs/PROGRESS.md` 同日条目为里程碑记录，这里是逐条取证）。这是 **12-01 我自己引入的回归**，当时只验了详细档。

**根因**：`src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml` 的 `LiteCardsPanel` 里 **10 张卡由极简 / 标准 / 详细三档共用**，靠 `IsVisible` 决定每档显示哪几张（`LiteColumns` 给列数：极简 3 / 标准 8 / 详细 8[压缩] 或 9[解压]）。`bcb9a841`（12-01，压缩侧跳过计数）统一显隐口径时，把第 9 / 10 张卡的 `IsVisible` 从 `ShowLiteDetailCards`（`DetailLevel == Detailed`）改成了完整档那套：

| 卡 | 12-01 之后绑的 | 求值 | 后果 |
|---|---|---|---|
| 第 9 张（跳过） | `ShowSkippedConflictCard` | **恒 true** | 极简 / 标准也显示，多 1 张 |
| 第 10 张（出错） | `ShowFailedConflictCard` | `!IsCompressFlow` | 解压时也多 1 张 |

`ShowSkippedConflictCard` 无条件 `true` 是**为完整档设计的**（完整档本来就该一直显示「跳过 0」），但轻量档三档共用同一组卡、列数是写死的，多出来的卡被 `UniformGrid` 折到第二行。详细档列数恰好是 8 / 9，所以当时只验详细档完全没暴露；`ShowLiteDetailCards` 由此变成 XAML 里零命中的死属性。

**无头探针实测**（临时 `__ProbeLiteCardsTests.cs`，`[AvaloniaFact]` + `window.Show()` + `Settle()` 后遍历 `UniformGrid.Classes.Contains("liteCards")`）：

| 档位 | 流程 | 可见卡 | 列数 | 行数 |
|---|---|---:|---:|---:|
| 极简 | 压缩 | 4 | 3 | **2** ❌ |
| 极简 | 解压 | 5 | 3 | **2** ❌ |
| 标准 | 压缩 | 9 | 8 | **2** ❌ |
| 标准 | 解压 | 10 | 8 | **2** ❌ |
| 详细 | 压缩 | 8 | 8 | 1 ✅ |
| 详细 | 解压 | 9 | 9 | 1 ✅ |

卡片高 45px，两行时网格高 90px。

**修法**：
1. 第 9 张（跳过）改回 `IsVisible="{Binding ShowLiteDetailCards}"` —— 只有详细档才有，与 `LiteColumns` 的 8 / 9 对齐。
2. 第 10 张（出错）改用**新属性** `ShowLiteFailedCard`，不能直接复用 `ShowFailedConflictCard`（它只判流程、不判档位，会让极简 / 标准也长出出错卡）：
   ```csharp
   public bool ShowLiteFailedCard => DetailLevel == ProgressDetailLevel.Detailed && !IsCompressFlow;
   ```
3. 通知补全：`NotifyDetailLevelProperties()` 里加 `ShowLiteFailedCard`（切档位要重算）；`OnIsCompressFlowChanged` 里也加（流程变化同样影响它）——漏任一处都会出现「属性算对了但界面没刷新」。

**回归测试**（新建 `tests/MantisZip.UI.Avalonia.Tests/ProgressLiteCardsLayoutTests.cs`，11 例）：三档 × 压缩/解压共 6 组断言「可见卡数 == 列数」+「网格总高 < 单卡高 × 1.5」，另外 4 组断言极简/标准不显示「跳过」卡，1 组钉详细档列数 8 / 9。**断的是布局结果而不是属性值** —— 后者只能证明属性没改坏，证明不了界面没坏（这次缺陷正是「属性各自都对，组合起来界面错」）。红绿验证：`git stash push` 回滚两个源文件后 11 例中 6 例精准报红，报错文本直接指出「可见 10 张卡、列数 8，应相等（多出 2 张会折到第二行）」；恢复后全绿。

**真机取证**（802 宽，`--compress-separate` 3 源目录，浅色主题）：极简 **3 张单行**（窗口高 604）、标准 **8 张单行**（604）、详细 **8 张单行**（526，压缩流程无出错卡）。脚本 `C:\Users\Admin\AppData\Local\Temp\mz-lite-shot.ps1`，截图在 `$env:TEMP\proto-shot\lite\{minimal,standard,detailed}-800\`。

**踩坑**：
- 🔴 **取证脚本用单引号写替换串导致 `$Width` 不插值**：`$t = [regex]::Replace($t, '"ProgressWindowWidth"\s*:\s*\d+', '"ProgressWindowWidth": $Width')` 是**单引号**字符串，PowerShell 不做变量展开，于是把字面量 `$Width` 写进了用户的 `settings.json` ⇒ JSON 损坏 ⇒ 程序把它隔离成 `settings.json.bad-YYYYMMDDHHmmss` 并回退默认档位（一轮里连续生成 3 个坏文件），**截图拍到的全是「完整」档而不是目标档位**。修法是替换串也用双引号：`"`"ProgressWindowWidth`": $Width"`。教训：**任何往真实用户配置里写值的脚本，替换串必须双引号 + 写后立刻 `ConvertFrom-Json` 校验**，否则坏得无声无息（程序自己会静默回退，截图看上去「正常」）。
- **无头测试必须 `[AvaloniaFact]` / `[AvaloniaTheory]`**（`using Avalonia.Headless.XUnit;`），用普通 `[Fact]` 会抛 `Unable to locate 'Avalonia.Platform.IWindowingPlatform'`；且必须 `window.Show()` + `Dispatcher.UIThread.RunJobs()` + `UpdateLayout()` 各两轮，否则 `GetVisualDescendants()` 返回空、找不到网格。
- **`ProgressWindow` 没有 `ViewModel` 属性**，取 VM 要 `(ProgressViewModel)w.DataContext!`。
- **`StatCard.ValueBrushKey` 是 `StyledProperty<string?>`**（收资源键字符串，不是 Brush），必须写 `ValueBrushKey="ThemeTextSecondaryBrush"`；写成 `{DynamicResource ...}` 编译通过但图标/数值取不到画刷。本轮一度这么改，已改回。

---
**2026-12-03（合并 · plans → alpha）** — 合并 plans 到 alpha（引入 issue #86 输入控件可编辑态插队阶段，冲突仅 docs/progress-avalonia-detail.md）

- **用户指令**：「帮我处理一下合并冲突。」
- **规模**：`MERGE_HEAD` = `2c37af7b`（plans）；alpha HEAD `16f1202c`；merge-base `89952438`。实际只带入 1 笔 —— `bb959153 docs(plans): issue #86 输入控件可编辑态视觉区分立计划`（2026-11-13 立项）；另两笔 `18848354` / `2c37af7b` 是 plans 侧自己的 merge，内容早已在 alpha 上。
- **并入内容**：新计划 `.omo/plans/未开始/input-control-surface.md`（320 行）+ `docs/PLAN.md` 新增「### 阶段（待定版本号）—— 输入控件可编辑态视觉区分（插队，约 8-13h）」整节（15 行，含 2 行任务表与验收口径）。
- **冲突面**：仅 `docs/progress-avalonia-detail.md`（both modified）；`docs/PLAN.md` 自动合并成功 —— plans 侧插入点在「v0.5.13 尾部缓冲」之后、`---` 与「## B 档」之前，与 alpha 侧收窄改动不重叠。
- **冲突根因**：两侧都在 `## MantisZip.UI.Avalonia（主力版）` 标题下、文件最顶部新增同日条目 —— ours 是 `2026-12-03（收窄）`（v0.5.9 收窄），theirs 是 `2026-12-03（合并）— 合并 beta 到 plans`。同日条目按「最新的在最上方」排，theirs（17:28）在 ours（17:20）之上。
- **解法**：theirs 整段 + 空行 + ours 整段（`theirs` 在前）。ours 甚至短于「合并 beta 到 plans」——因为本轮 alpha 侧只有收窄那一条还没进文件。
- **⚠️ 修冲突时踩到的两个自造坑（已修）**：① 用 `$theirs + CRLF + CRLF + $ours` 拼接时，`theirs` 本身已以 CRLF 结尾，等于多插一个空行 → 条目间出现**两个连续空行**，已归一成一个。② `ours` 段尾与下一条 `2026-12-03（合并）— 合并 beta 到 alpha` 之间缺空行（正则捕获 `$ours` 时把尾随 CRLF 吃掉了）→ 已补。（注意 HEAD 里原本就有两处同类无空行问题，在 `2026-12-02` 的两个条目之前，属**存量**，本次不动。）
- **验证（规则 26 口径）**：`bytes 1449701 → 1449665`；`ctrl=0 / loneLF=0 / loneCR=0 / bom=False`；行首冲突标记 `<<<<<<< ` / `>>>>>>> ` / `=======` 各 0 处；`2026-12-03` 条目顺序为「plans 合并 → 收窄 → alpha 合并 → （晚）→ （傍晚）→ 加密 ZIP」；新计划文件 `ctrl=0 / loneLF=0 / loneCR=0`、`docs/PLAN.md` 同、新增链接 `Test-Path` = True；`-Task check` 十三条守卫全过。
- **踩坑（本次新得）**：① **不能用 `$t.Contains('<<<<<<<')` 判定冲突标记残留** —— 本仓的 detail 文档里，历史记录会**内联引用** `<<<<<<<`（如「不能以『文件里没有 `<<<<<<<`』判定已解决」），全仓扫会命中 4 处正文。必须用 `(?m)^<<<<<<< ` 锚行首、且带尾随空格。② 正则捕获冲突块两侧时 `(.*?)\r\n=======` 会**吃掉 ours 的尾随 CRLF**，拼回去时必须自己补，否则与下一条粘连。③ PowerShell 单引号字符串里写字面量 `\r\n` 不会转义，必须用 `[char]13`/`[char]10` 拼。

**2026-12-03（合并）** — 合并 beta 到 plans（引入 v0.5.8 发版后全部实现，冲突仅 docs/PLAN.md）

- **用户指令**：「再帮我处理刚刚新的一次git合并冲突。」（m00197）；两项决策「1c，2a」（m00324）。
- **规模（历次最大）**：merge-base `37a0f3ec`；`MERGE_HEAD` = `89952438`（beta）；HEAD `18848354`。150+ 文件自动合并 —— 含 `#87` 密码默认值可配置、WinZip AES 写侧（`Utils/ZipWinZipAes.cs` / `ZipWinZipAesRekey.cs` / `ZipEntryAccess.cs`）、`#82` 工具栏图标禁用态、进度窗统计卡底纹与可点过滤卡、`textintegrity` 守卫 + AGENTS.md 规则 26、`*.lscache` 停止入库。
- **冲突面**：仅 `docs/PLAN.md`（both modified）。实测「工作区去掉冲突块后 = theirs 逐字节一致」⇒ 自动合并没有夹带任何额外改动，冲突只在排期语义。
- **冲突根因（本次唯一难点，不是文本相邻而是语义）**：`plans` 侧 `bb959153` 把 `#86` 插队阶段插在「网页预览」与 v0.5.9 之间；`beta` 侧 `2026-11-27` 把「网页预览」从「（待定版本号）」升为 **v0.5.10** 并整体移到 v0.5.9 之后，原 v0.5.10/v0.5.11 顺延为 v0.5.11/v0.5.12。⇒ `#86` 的锚点（「网页预览之后」）在 theirs 里已不存在，位置只能人判。
- **用户决策 1C**：`#86` 整块 15 行放到 **v0.5.12 尾部说明之后、`---` 分隔符与「## B 档」之前**，标题保持「### 阶段（待定版本号）」，不编号（规则 2）。取舍理由：既然「网页预览」已升为 v0.5.10 居前，`#86` 作为同样无版本号的插队项排到 A 档最末，语义上与「待定」一致。
- **用户决策 2A**：「进度条分段着色」在 theirs 里重复两次（v0.5.9 表旧行 + v0.5.10 表带「2026-11-27 从 v0.5.9 后推至此」的新行，源于 `bedb1944` 加行时忘了删旧行）—— **本次不修**，保持与 beta 一致，留待 beta 上单独一笔。这是 beta 自身遗留，不是合并产生的。
- **解法**：`theirs[0..199]` + 空行 + `#86` 块 15 行 + `theirs[201..]` = 335 行（theirs 320 + 16）。
- **验证（规则 26 口径）**：移除 `#86` 块及插入的空行后 = theirs **逐字节一致**；ours 新增 11 行全在、theirs 新增 47 行全在、theirs 删除 33 行无残留（逐个 `-contains` 比对）；工作区 `bom=False` / `loneLF=0` / `loneCR=0` / 结尾 CRLF / 无控制字符 / 无冲突标记；`-Task check` 全绿（版本 `0.5.9` 六处 + 13 条守卫，含新增 `textintegrity`）。
- **门禁**：`-Task build -Target avalonia` 38.5s 0 警告；`-Task build -Target core` 4.5s 0 警告；`-Task test -Target tests` 47.5s 全绿（2 条存量警告）；`-Task test -Target ui-tests` 84.4s 全绿（35 条存量警告）。
- **踩坑（本次新得）**：① 判「冲突块以外是否还有差异」不能看 `git status`，要**导出三方后按字节比对** —— 本次正是靠这一条才确认冲突只在 15 行排期；② 用「移除新增块后与 theirs 比对」做**反向验证**，比正向数「新增行都在不在」更能抓出多插入/少删除；③ PowerShell 里 `$st` 直接跟中文冒号会因变量名解析吞掉后续字符（`invalid variable reference`），必须写成 `${st}`。

**2026-12-03（收窄）** — v0.5.9 收窄为「进度窗」单版本，其余 4 项整段顺移至 v0.5.10 及以后

**Purpose**：v0.5.9 阶段收口时复盘「现在 0.5.9 的计划都完成了哪些」，查出名义 5 项、实际只交付 1 项。用户拍板「把剩下的都往后推一个版本，现在这个就已经是 0.5.9 的所有更新」，并选方案 A（整段顺移）而非把 4 项塞进现有 v0.5.10。

- **版本布局（方案 A）**：v0.5.9 = 进度窗卡片行底纹进度条（✅ 已完成，实测 29h 码时）；v0.5.10 = 拖拽收尾与碎片清仓（CLI 无人值守 8-12h + 拖拽收尾 22-30h + CLI 打开文件夹 2-3h + Core 临时目录 2-3h = 34-48h）；v0.5.11 = 网页类内容预览 + 进度条分段着色（15-24h）；v0.5.12 = 压缩任务队列 P0–P2（18-26h）；v0.5.13 = 新功能与债务（22-30h）。选 A 的理由：v0.5.9 收窄成一个干净的「进度窗」版本，后续每段工时回到 15-26h 的合理粒度；顺移只是文档改动，代码零风险。方案 B（塞进现有 v0.5.10）会让该阶段变成 49-72h 的巨型阶段且名字与内容脱节。
- **`docs/PLAN.md` 改动**（321 → 325 行）：v0.5.9 标题改为「进度窗卡片行底纹进度条（约 29h 码时 / 约 36-43h 实际，✅ 已完成 2026-12-01）」+ 新增 `> **2026-12-03 收窄（用户拍板）**` 说明块；表格只留一行已交付项并附四个批次提交号（`39cc23a7` / `0a48d5c1` / `5ce5ab47` / `b90eb7d5`）与配套收尾提交号（`bcb9a841` / `f7262695` / `1b135d93`）；验收口径重写为纯进度窗口径（删掉拖拽那半句，补「压缩流程的跳过项显示真实条数」「手动拖小窗口后切档位高度跟随」）；新建 `### 阶段 v0.5.10 —— 拖拽收尾与碎片清仓（约 34-48h 码时）` 含 4 项表格行与合并后的验收口径；阶段重编号 v0.5.10→11 / 11→12 / 12→13（从高到低执行避撞号），同步改两处「**v0.5.1x 验收口径**」标题与六处交叉引用（`progress-bar-segments` 排期、`进行中` 表三处、`依赖链` 一处、`B 档` P3 行、v0.5.13 尾部缓冲两处）。
- **两处台账缺陷**：①`docs/PLAN.md` 的「进度条分段着色」在 v0.5.9 表（原 `:147`）与 v0.5.10 表（原 `:168`）各有一行、指向同一文件 —— 2026-11-27 后推时漏删旧行，本次随表格重建消失。②`RELEASE_NOTES.md` 的 v0.5.9 章节原只有文件说明 + 一句 `> 本节改动随…详见下方 \``，反引号后直接接 `## v0.5.8`，句子断在半截 —— 按规则 18 补全。
- **计划文件版本号**：`.omo/plans/未开始/progress-bar-segments.md`（排期 v0.5.10 → **v0.5.11**，并把失效的相对链接 `progress-stats-card-fill.md` 修成 `../已完成/`）、`.omo/plans/未开始/compress-job-queue.md`（档位 `A 档 · v0.5.8` → **v0.5.12**，注明经三次顺延、以 `docs/PLAN.md` 为准）、`.omo/plans/未开始/cli-unattended-robustness.md`（现状核实表 e 行补「2026-12-03 顺移为 v0.5.10」）。
- **历史记录不动的裁决**：`docs/PROGRESS.md` 里 14 处、`docs/progress-avalonia-detail.md` 里 23 处 `v0.5.9` 绝大多数是「11-27 / 11-12 那次排期调整的记录」，属历史陈述。改了会让「当时为什么这么排」失真。只给两处预告性措辞补注：detail `:142` 的「v0.5.9 剩余项」加「已整段顺移至 v0.5.10」；`:400` 的「阶段顺序：…v0.5.10（网页预览）…」加「（2026-12-03 已作废：整段后推一位）」。`.omo/plans/已完成/` 内的 v0.5.9 引用同样不动。
- **`RELEASE_NOTES.md` v0.5.9 章节**（698 → 2794 字符，11 → 25 行）：按规则 18 格式「`**中文 / English**` 分类小标题 + 每条先中后英、每条一句」。界面 3 对（五档卡片底纹进度 / 列表档可点过滤卡 / 底部合并窄条），修复 3 对（压缩跳过数 / 切档位高度跟随 / 工具栏图标禁用态 / 加密包密码提示）。**严格遵守「同周期内引入并修掉的问题不进修复节」的边界判定经过逐条核对**：进度窗本身是 v0.5.9 新增 ⇒ 其内部问题的修复不算「修复」；但「切档位高度不跟随」的缺陷在 `v0.5.8` tag 里就存在（`86e5b4a4` 引入的 `UpdateDynamicMinHeight` 用了 `RootGrid.DesiredSize.Height`，被窗口高度约束），用户拿得到带缺陷的 v0.5.8 ⇒ 计入修复节；「工具栏图标禁用态」同理（v0.5.8 的 `App.axaml` 里 `:disabled PathIcon` 命中 0 处）；「加密包密码提示」的归一化把原来的 `CryptographicException` 换成了 `InvalidFormatException`，但用户看到的变化只是偶发抛底层错误变成稳定提示「密码错误」，属可感知差异 ⇒ 计入。
- **验证**：`docs/PLAN.md` 控制字符 0 / loneLF 0 / loneCR 0 / 无 BOM（与 HEAD 一致）、325 行；`docs/PROGRESS.md` 与 `docs/progress-avalonia-detail.md` 同样四项全过；`RELEASE_NOTES.md` 同理；`.omo/plans/未开始/` 三个文件编码同过、`../已完成/progress-stats-card-fill.md` 链接 `Test-Path` = True；`-Task check` 十三条守卫全过。
- **踩坑**：①`edit` 工具改成英文文本后，第一次替换的锚点因为 `RELEASE_NOTES.md` 的段落结构与我记忆不同而失败（错误提示「old_string was not found」），改为从文件末尾已确认的英文行往上挂锚点才成功。②`Patch-File` 必须在 `WriteAllText` 前做「锚点唯一性」与「非空」双检 —— 这是规则 26 第 ② 步的具体化，本轮 4 个文件全部走这个函数、零返工。③`[regex]::Escape($old)` 算出现次数时，`$old` 里含 CRLF 也要先 Escape 再加 `-split`，否则锚点里若有正则元字符（本轮 `## MantisZip.UI.Avalonia（主力版）` 含全角括号，不转义会被当字符类）会误判唯一性。

**2026-12-03（合并）** — 合并 beta 到 alpha（2 笔：工具栏图标禁用态 issue #82）

**Purpose**：`origin/beta` 在 v0.5.8 发版后补了两笔（`14a63744` 主体 + `4b6483ab` 计数订正），回流到 alpha。

**并入内容**：见上一条 `2026-12-03 — 工具栏图标禁用态` 的完整记录（beta 侧已写）。核心是「`App.axaml` 加 `Button:disabled PathIcon` / `ToggleButton:disabled PathIcon` 的 `Opacity=0.38`」，以及把「约 150 个 PathIcon 内联 Foreground」订正为「256 个里 226 个」。

**冲突解法**（2 个文档，源码零冲突）：
- `docs/PLAN.md` B 档表格：两侧各加了一行（alpha 加「Winget 发布」、beta 加「工具栏图标禁用态」），**两侧都留**，按登记先后排列 —— Winget 在前（`2026-11-26` 恢复）、工具栏图标在后（`2026-12-03`）。
- `docs/progress-avalonia-detail.md`：两侧都在 `## MantisZip.UI.Avalonia（主力版）` 标题下新增条目，**两侧都留**，按「同一日期多条从晚到早」排 —— alpha 的 `**2026-12-03（晚）**`（textintegrity 守卫）在前、beta 的 `**2026-12-03**`（工具栏图标）在后。

**验证**：`-Task build -Target avalonia -c Release` 0 警告（28.0s）；`-Task test -Target ui-tests -c Release` 全绿（62.0s）；`-Task check` 版本 0.5.9 六处 + 三语 1584 key + **13 项守卫全过**（含本轮新加的 `textintegrity`）。

**踩坑**：
- 用 `git merge --no-commit --no-ff` 先看冲突面再动手：本次先跑 `git diff --name-only $mergeBase alpha` 与 `... origin/beta` 求交集，预判出「只有 2 个文档会冲突、源码零冲突」，避免盲目 merge 后才发现。
- 解决 `docs/progress-avalonia-detail.md` 的冲突块时不能用 `edit` 工具（冲突块 140+ 行、跨多个空行，`old_string` 难以精确匹配）⇒ 用正则 `(?s)<<<<<<< HEAD\r\n(.*?)\r\n=======\r\n(.*?)\r\n>>>>>>> origin/beta` 整体捕获两侧，拼接后替换，再断言「残留标记数 == 0 / 控制字符 == 0 / loneLF == 0 / BOM 不变」。
- `git status` 在冲突解决、尚未 `git add` 时仍显示 `UU`，**不能以「文件里没有 `<<<<<<<`」判定已解决** —— 必须看 `git diff --name-only --diff-filter=U` 是否为空。
---

**2026-12-03（晚）** — 新增 `textintegrity` 守卫 + AGENTS.md 规则 26

**Purpose**：同一个坑（PowerShell 双引号串把反引号当转义符，写出 BEL / 退格 / NUL 等控制字节）已经踩了三次 —— `docs/PLAN.md` 的 ESC、`docs/PROGRESS.md` 10-22 那行的 5 个字符（在 HEAD 里躺了一个多月）、`.omo/` 归档笔记 15 处。用户问「写进 AGENTS.md 会不会避免以后再踩」，结论是「有用但不够」，因此按「机器守卫 + 操作规程」两层落地。

**为什么文档不够**：`docs/progress-avalonia-detail.md` 在 2026-12-01 已经逐字写出过这个坑和正确做法（单引号 here-string），之后仍第三次复现。原因有三 —— ① 失败静默：控制字符不破坏 Markdown 渲染，`.cs` 照常编译，测试全绿；② 写坏那一刻不可见：反引号加 b 被吃成退格后文本显示少一个字符，看起来像自己打错字；③ 按 `AGENTS.md` 的自我约定，这类历史踩坑该归 `docs/ARCHITECTURE.md` 的「开发约束与历史踩坑」，而那文件不是每次 session 必读的。

**守卫实现**（`scripts/verify-repo.ps1`）：
- 常量 `$CTRLCHAR_SCAN_FILES = @('AGENTS.md','CLAUDE.md','docs/MAINTENANCE.md')`、`$CTRLCHAR_SCAN_SKIP_DIRS`、`$RE_CONTROL_CHAR = [regex]::new('[\x00-\x08\x0B\x0C\x0E-\x1F]')`
- `Test-GuardTextIntegrity`：固定文件 + `docs/` 与 `.omo/` 下递归 `*.md`（实测 270 个）。`ReadAllBytes` 长度为 0 即报「是 0 字节 —— 很可能是 WriteAllText 在替换表达式抛错后被调用，整份内容已丢失」；命中控制字符则逐行定位并报 `文件:行` + 码位
- 注册为**第一条**守卫（`Test-GuardKeyBindings` 之前），`-Task guards` 从 12 项变 13 项

**覆盖边界（要说清，否则半年后有人以为它兜住了一切）**：不扫 `.cs` / `.axaml`（反引号在那里本就非法，扫了只误报）、不扫 `.ps1`（反引号是**合法**转义符）、不扫 `tests/corpus/`（58 个二进制语料天然含控制字符，只能靠扩展名白名单挡）。查不出的：为什么坏的、反引号后跟非字母时两字符一起消失（不留控制字符）、语义层面的文字错误。

**成本**：扫 270 个 `.md` 约 260ms，`-Task check` 从 16.4s 增到约 16.7s（+1.6%）。对比方案：`rg` 扫同类范围 621ms，逐字节 PowerShell 循环 44.6s（太慢，弃用）。

**AGENTS.md 规则 26**「先验证再落盘」四步：① 含反引号的文本只用单引号 here-string 或 `write` 工具直接写文件（双引号里反引号加 a 是 BEL、加 b 是退格、加 0 是 NUL、加 r 是 CR、加 f 是换页）；② `WriteAllText` 前确认内容非空 —— `-replace` 后只能跟两个元素、`.Replace()` 参数类型不匹配都会抛错，而错误被吞掉后仍会执行写入，把整份文档写成 0 字节；③ 写后按字节复验控制字符 / 行尾 / BOM（`edit` 工具会抹掉 BOM）；④ 判「到底改了什么」要拿 HEAD blob 做字节级比对，`git diff` 的整文件重写与先 `git show` 再 `-join` 得到的假差异都会骗人。

**红绿验证**：注入含控制字符 0x07 的 `.omo/__guard_probe_ctrl.md`（40 字节）→ `ok=False`，精准报 `.omo/__guard_probe_ctrl.md:2 含控制字符 0x07`；注入 0 字节 `.omo/__guard_probe_empty.md` → 报「是 0 字节」；两者删除后 `ok=True files=270`。`-Task check` 13 项全过。

**踩坑**：
- 守卫文案里写「0x07」这类码位时，`$codes` 必须用 `'{0:X2}' -f $byte` 拼，不能把字节直接插进字符串（会写出真正的控制字符，守卫的检测真值表就自相矛盾了）。
- 同一批改 `AGENTS.md` 与 `docs/MAINTENANCE.md` 的守卫条数必须同步：`agentsdoc` 守卫会核对「正文写十二条 vs 实际 13 项」，只改一处必然红。
---

**2026-12-03（傍晚）** — `.omo/` 归档笔记控制字符清扫（15 处）

**Purpose**：上一轮修掉 `docs/PROGRESS.md` 的 5 个控制字符后，全仓复扫发现 `.omo/` 下 4 个归档笔记还有同类残留 15 处（`split-compress.md` 10 + 2 孤立 CR、`nuget-dependency-upgrade/learnings.md` 3、`compress-service-unify/learnings.md` 1、`sevenzip-solid-extract-batch.md` 1）。用户拍板「扫掉吧」。

**根因与映射**：PowerShell 双引号字符串里 `` `x `` 是转义符，被吃掉的都是「反引号 + 字母」两个字符、只剩 1 个控制字节。按逐处上下文取证还原 —— `\x00`→`` `0 ``（`` `05_MantisZipCompressSeparate `` 等 verb 常量，对照 `src/MantisZip.UI.Avalonia/Services/ShellIntegration.cs:96-98`）、`\x07`→`` `a ``（`` `a (1).txt ``）、`\x08`→`` `b ``（`` `bool ``）、`\x0C`→`` `f ``（`` `feat(...) ``）、`\x1B`→`` `e ``（`` `enum OutputMode ``）、`\x0D`→`` `r ``（`` `reg query `` / `` `refactor(shell) ``，**只处理孤立 CR**）。

**做法**：按字节替换 —— 这些控制码不会出现在 UTF-8 多字节序列里（续字节恒 `0x80-0xBF`），因此既能精确命中又完全不动行尾与 BOM；孤立 CR 的判定条件是「`0x0D` 且后一字节不是 `0x0A`」，CRLF 里的 `0x0D` 原样保留。每处 1 字节→2 字节，用 `$expected = $bytes.Length + $ctrlFixed + $crFixed` 断言总长度。结果：27184→27196 / 16740→16743 / 12514→12515 / 48950→48951 字节，4 个文件残留控制字符 0、残留孤立 CR 0、BOM 状态与 HEAD 一致（`split-compress.md` 本就是 LF 行尾，保持 LF）。全仓 1002 个跟踪文本文件复扫：控制字符 0 个文件。

**⚠️ 一次重大误判（教训）**：第一版脚本把 `.omo/plans/已完成/progress-stats-card-fill.md` 的 **28 处 `\r\r\n`** 当成「多余 CR」删成 `\r\n` —— 那等于**删掉 28 个真正的空行**。事实是该文件 HEAD 里本来就有 0 个控制字符，`\r\r\n` 的第一个 `\r` 是**合法的独立换行**（CommonMark 规定 CR / LF / CRLF 都算换行），不是噪声。已 `git reset -q HEAD -- ".omo/"` + `git checkout -- ".omo/"` 完全回滚，最终**不改该文件**。

**确定性验证**（不靠 diff 观感）：对 HEAD blob 手工应用「预期的 12 处修复」再与实际索引比对 —— **25217 vs 25217，逐字符完全相同**。`git diff` 显示的 51/51 是 `i/-text` → `i/lf` 索引属性翻转带来的行尾归一噪声（HEAD 因含 NUL 字节被 git 当二进制，去掉后重新按 `eol=crlf` 处理），真实内容变化只有 10 行。`--ignore-cr-at-eol` 下 stat 为 15 insertions / 15 deletions，与 12 处替换（其中 2 处合并了行内 CR、1 处同时含两行）吻合。

**踩坑**：
- **`\r\r\n` ≠ `\r\n`**，不能当「多余 CR」删；判定「该不该修」必须先做字节级 HEAD 比对，不能只凭 `loneCR > 0` 就动手。
- PowerShell 里 `(& git show "HEAD:<path>") -join "\n"` 会**先做行尾归一化**，用它算行数或比对内容会得到假差异；必须 `git cat-file blob <sha> > tmp` 拿原始字节再 `ReadAllBytes`。
- `git ls-files` 对中文路径会转义成 `\345\267\262...` ⇒ 要 `-c core.quotepath=false`（必要时加 `-z`），否则按路径过滤会漏文件（第一轮漏了 2 个 `.omo/plans/已完成/` 文件）。

---

**2026-12-03** — 加密 ZIP「密码错误」判定归一化（既有 flaky 根治）+ PROGRESS.md 控制字符清理

**Purpose**：两个加密包用例（`ArchiveEntryToMemoryTests.ExtractEntryToMemoryAsync_Zip_EncryptedEntry_{MissingPassword,WrongPassword}_Throws`）长期偶发失败，合并 beta 时再次撞见（合并后 100 次 3 红 / 合并前 alpha `1b135d93` 100 次 1 红），先要回答「是不是这次合并引入的」，再要根治。

**根因（SharpCompress 0.30.1，非本仓代码）**：ZipCrypto 的密码校验只比对 12 字节加密头里的 **1 个校验字节**，假阳性概率 1/256。命中假阳性后它继续 inflate 垃圾数据，于是同一场景有三种表现：① 抛 `SharpCompress.Common.CryptographicException`（常见，消息 "The password did not match."）② 抛 `SharpCompress.Compressors.Deflate.ZlibException`（约 1/400，消息如 "Bad state (invalid block type)" / "(too many length or distance symbols)" / "(oversubscribed dynamic bit lengths tree)"）③ **什么都不抛、静默返回乱码字节**（实测缺密码 400 次里 3 次，返回 88 字节垃圾）。夹具每次生成随机 salt，故偶发。探针消融证据：同一包串行 500 次 / 16 线程 640 次全绿（排除并发与包复用）；完全绕开 MantisZip.Core 只测 SharpCompress 自身 600 次仍有 3 次 `ZlibException`（锁定在第三方库）。

**修法**（`src/MantisZip.Core/Utils/ZipEntryAccess.cs`）：
1. `OpenReadStream` 拆出 `OpenZipCryptoStream(entry, verifyCrc)` —— 加密但非自研 AES 路径的条目统一走它。`entry.OpenEntryStream()` 自身的 `CryptographicException` / `ZlibException` 在**开流时**归一；读过程中抛的 `ZlibException` 由包装流 `CryptoVerifiedStream.Read` 归一。
2. 归一目标选 `SharpCompress.Common.InvalidFormatException`，消息 `bad password: entry '<name>' could not be decrypted (wrong or missing password) (<原异常类型>)` —— 含 "password"，`PasswordService.ClassifySharpCompressException` 与 `ClassifyGenericException` 的既有启发式直接接上，UI 仍显示「密码错误」。
3. `CryptoVerifiedStream` 在读到 EOF 时按中央目录的 `entry.Crc` 复核明文 CRC32（复用 `ZipWinZipAes.Crc32(uint, ReadOnlySpan<byte>)`）；不符 → 同样抛密码错误。这堵住了「静默返回垃圾」这个唯一没有异常可抓的分支。
4. `WriteTo` 的加密非 AES 分支从 `entry.WriteTo(...)` 改为 `OpenZipCryptoStream` + 显式 `CopyStream`，与读取路径共用同一套判定（原先走 SharpCompress 自己的 CRC 选项，垃圾数据同样会漏出去）。

**⚠️ CRC 复核只在 Read 读到 EOF 时做，`Dispose` 里刻意不做**：预览路径 `ExtractHeadAsync` 只读前 4KB、`EntryTooLargeException` 路径在超限处提前停读，两者都不到 EOF，此时 CRC 必然不符；若在 `Dispose` 校验，会把「文件太大」「正常预览头部」误判成密码错误，还会在异常栈展开期间用新异常**盖掉真正的 `EntryTooLargeException`**。

**验证**：新增 `ExtractEntryToMemoryAsync_Zip_EncryptedEntry_BadPassword_IsAlwaysPasswordFailure` Theory（`password: null` / `"wrong-password"` × 300 轮）作回归护栏 —— 打回旧代码 2 个 Theory 用例 300 轮内必红（实测立红，报 `Expected: InvalidFormatException / Actual: CryptographicException`）；修复后 5 轮全量、每轮 55 例全绿（≈16.5 万次加密包读取零失败）。全量：Core **1474 通过 / 3 跳过 / 0 失败**（1477）、UI **1158 通过 / 3 跳过 / 0 失败**（1161）；`-Task build` core + avalonia 与 `-Task check` 12 项守卫全过。

**顺带清理**：`docs/PROGRESS.md` 第 252 行（10-22「CI 门禁覆盖 beta」那条）里有 5 个控制字符 —— PowerShell 双引号 here-string 把 `` `beta `` 的 `` `b `` 吃成退格符 `\x08`、`` `alpha `` 的 `` `a `` 吃成响铃 `\x07`，且**收尾反引号连同后面的空格一起被吞**，界面显示成「CI 门禁覆盖 eta」「alpha 上一批加 lpha」。该缺陷在 HEAD 里已存在（不是本次引入）。已还原为 `` `beta `` / `` `alpha ``。`.omo/` 下 4 个文件另有同类历史残留（共 15 处），已于同日第二轮一并清掉，见下一条。

**踩坑**：
- PowerShell 的 `.Replace()` 只接受 `char` 或 `string`：`$t.Replace([char]8, '`b')` 里 `'`b'` 是双字符字符串 → 抛 `MethodException`，**且赋值失败后 `WriteAllText` 会把文件写成 0 字节**（本轮 `docs/PROGRESS.md` 又一次被清空，靠 `git checkout --` 恢复）。改整文件前先确认表达式合法、写前判 `Length -gt 0`。
- 还原反引号要**同时补收尾反引号**：被吞的是 `` `b `` 与其后空格，Markdown 行内代码的右反引号也一起没了，只还原前半个会得到 `` `beta `` 缺右引号的畸形行。
- `SharpCompress.Common.CryptographicException` 与 `System.Security.Cryptography.CryptographicException` 同名 ⇒ 本文件需要 `new SharpCompress.Common.CryptographicException(...)` 全名，否则 `CS0104: ambiguous reference`。
**2026-12-02** — 合并 beta 到 alpha（14 笔：issue #87 / #91 / #92 / #94 + 根目录四态收口 + 密码默认值可配置）

- **用户指令**：「把 beta 分支合并到 alpha 来，有冲突的话帮我处理。」
- **现场**：alpha HEAD `1b135d93`（进度窗终态汇总并进矮条）；`MERGE_HEAD` = `origin/beta` = `63768fda`；merge-base `428c20f4`。拉取前本地 `beta` 停在 `3e638032`，落后 `origin/beta` **32 笔**。
- **并入的 14 笔**：`1086810c` issue #91 WinZip AES 中文密码 → `d17b8905` issue #92 ZIP+AES 非 ASCII 密码 → `9e863633` issue #87 密码默认值可配置 → `c26080a9` 压缩播种 Key 与引擎上报同源 + 解压复用确认时冻结的条目 → `23f967f6` 追加到已有包接上根目录四态 + 分卷包根名归卷 → `36391a5e` 加根判定收成 `ArchiveRootPolicy.IsWrapMode` + 新增 `HasStrippableRoot` → `41338630` CLI 无人值守计划重写 → `03eb39c5` 根目录名模板 `{parent}` 多源改取公共父目录名 → `9453ce9d`「智能加根」默认根名改 `{parent}` → `ab602900` 根目录名也能存预设 + 设置页补「插入占位符」按钮 → `bd6a9573` issue #94 静态右键菜单多选压缩丢文件 → `63768fda` v0.5.8 发布说明精简合并与补图。
- **新增文件**：`src/MantisZip.Core/Utils/ZipEntryAccess.cs`（AES 条目读取 + 中央目录解析 + 密码候选字节编码逐个试）、`ZipWinZipAes.cs`（WinZip AES extra field 解析 / 密钥派生 / CRC32）、`ZipWinZipAesRekey.cs`（改写包内条目的 AES 参数）、`src/MantisZip.UI.Avalonia/Services/ExtractOutcomeTracker.cs`、测试语料 `tests/corpus/winzip-aes/{README.md,aes-gbk.zip,aes-utf8.zip}`（各 203 B，密码 `测试A123`）。
- **冲突只在 6 个文件**（源码 72 文件全部自动合并成功）：`docs/PLAN.md` 4 块、`docs/PROGRESS.md` 2 块、`docs/progress-avalonia-detail.md` 1 大块（HEAD 240 行 vs beta 124 行）、三份 `strings.*.json` 各 1 块（都在文件头 `{` 之后，两侧都是插新 key）。
- **解法**：① PLAN 头部日期改 12-02、版本保留 0.5.9；v0.5.9 表体保留 alpha 两行并追加 beta 独有的「进度条分段着色」行，**丢弃 beta 的旧拖拽行**（「预览弹窗 + 双投放区」方案已废弃）；「进行中」说明保留 alpha 口径，把 beta 的三段增量（#91 读 / #92 写 / #87 密码默认值）追加到 alpha 的 2026-11-26 行尾。② PROGRESS 两侧全留：alpha 的 12 月三条 + beta 的四条按登记先后插入 11 月组，「历史设计方案索引」表取两张表并集。③ detail 按「按日期分组、组内 alpha 在前 beta 在后」的算法重排（alpha 19 条 / beta 11 条），**顺带修正 alpha 侧把 `2026-12-02` 排在 `2026-12-01（晚）` 之后的历史错序**。④ 三份 `strings.*.json` 取并集，beta 新增 10 个 key（`Settings_Pwd_Defaults` / `_ModeDefault` / `_Library` / `_New` / `_AutoRulesDefault` / `_UpdateRulesDefault` / `_SavePermanentlyDefault` / `_Defaults_Hint` / `Error_Whole_SevenZipInvalidArguments` / `Error_Extract_AllEntriesFailed`），保持 **UTF-8 with BOM + CRLF**。
- **语义交叉核查**（自动化合不等于语义正确）：两侧都改过的文件只有 11 个，其中三个源码文件（`SevenZipEngine.cs` / `ZipEngine.Compress.cs` / `ZipEngine.CompressGroup.cs`）是「alpha 的 `conflictStats` 跳过计数」与「beta 的根目录四态」撞在一起 —— 合并后 `conflictStats` 43 处、`ApplyTo(` 22 处、`AddToArchiveAsync` 10 处，逐个确认 alpha 侧的跳过计数上报点全部保留、beta 侧的四态逻辑全部在位。
- **验证**：`-Task check` ✅（version 0.5.9 六处 / i18n **1584 key** 三语一致 / 12 项守卫全过）；`-Task build -Target core` ✅ 0 警告；`-Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'` ✅ 0 警告；`-Task test -Target ui-tests` ✅ `ok: true`。
- **既有 flaky（非本次引入）**：`-Task test -Target tests`（1475 例）偶发 `ArchiveEntryToMemoryTests.ExtractEntryToMemoryAsync_Zip_EncryptedEntry_{Missing,Wrong}Password_Throws`，报 `Assert.IsType() Failure: Value is null`（期望 `SharpCompress.Common.CryptographicException`）——SharpCompress 对「加密但密码错/缺」的 ZipCrypto 条目有时不抛异常而是正常返回字节。用**同一条命令**（`--filter FullyQualifiedName~ArchiveEntryToMemoryTests`、`--no-build`）对合并后的树跑 100 次失败 3 次、对**合并前的 alpha**（`git worktree` 于 `1b135d93`）跑 100 次失败 1 次 ⇒ 判为既有竞态、与本次合并无关，另案处理。
- **踩坑**：① 本仓 `.git/config` 的 `http.proxy` 现指向 `socks5://127.0.0.1:12450` 且该端口在监听，用 `-c http.proxy=` 绕过会报 `Recv failure: Connection was reset`，**必须走配置里的代理直接 fetch**；② `dotnet test` 的中文输出里失败汇总行是「失败!」而不是 `Failed!`，只匹配 `Failed!` 会把失败全漏掉（本轮因此一度误判为「全绿」）；③ 冲突块的标记行号必须用 **0-based 索引 + `-match '^<{7}'` 断言**逐一核验，1-based 混用会读到正文条目并抛错。
**2026-12-02** - 进度窗底部矮条：进度 / 已用 / 剩余 改成与左半同构的徽标项

- **Purpose**：`bcb9a841` 把底部合并行包成矮条后，左半（并行 ⚙ / 速度 ⚡ / 压缩后 🗜）是「徽标 + 数值」小组件，右半仍是三段裸文字（`100% 已用 00:00:00`）。用户在真机截图上指出这半边样式不统一，要求把百分比、已用时间、剩余时间也做成徽标项。
- **修法**（只改 `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml` 右半 `StackPanel`）：三个 `TextBlock` 换成三个横向 `StackPanel`，每个 = 图标 `TextBlock`（FontSize 12）+ 数值 `TextBlock`（FontSize 11 SemiBold），结构与左半完全一致。
- **图标与轻量三档对齐**：📊 进度 / ⏱ 已用 / ⏳ 剩余 —— 与 `LiteCardsPanel` 前三张卡同一套图标，换档时同一项在两个位置长得一样，不会被当成新数字。
- **数值复用 `LiteElapsedValue` / `LiteRemainValue`**：这两个属性已经做了「去掉 `Progress_Time_Elapsed` / `Progress_Time_Remaining` 文字前缀」+「空值回落破折号」两件事，矮条里文字标签由图标承担，直接用它们就不会出现「⏱ 已用 已用 00:00:00」。百分比仍走 `PercentComplete` + `StringFormat`（`LitePercentValue` 在扫描期会变身「已发现 N」，矮条不需要该行为）。
- **进度百分比保留强调**：图标用 `ThemeProgressFillBrush`、数字 FontSize 12 Bold + `ThemeTextPrimaryBrush`，是整条矮条唯一的主信息；已用 / 剩余用 `ThemeTextSecondaryBrush`。
- **剩余时间整项隐藏**：ETA 算不出来时 `RemainingText` 为空，`StackPanel` 连同图标一起 `IsVisible=false`（规则 6：不写占位的「—」）；已用则始终显示（`LiteElapsedValue` 自带「—」兜底，因为计时器在准备期也要给个占位）。
- **实测**：862 宽完整档 7 张卡 + 矮条，右端显示 `📊 100%  ⏱ 0:00:00`（终态 ETA 为空故 ⏳ 项整块消失）；802 宽（用户把窗口拖窄后 `ProgressWindowWidth` 被钳到 802）同一行完整显示三项 `📊 100%  ⏱ 0:00:00  ⏳ 0:00:00`，未换行、未截断。
- **验证**：`-Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'` 0 警告；`-Task test -Target ui-tests` 全绿；`-Task check` 12 项守卫全过（1572 key 未变，本轮无新增文案）。
- **补充（同日）**：用户随即指出矮条上方还压着一行居中的「终态汇总」（`📦 生成 6 个压缩包  📉 压缩后 1.43 KB`），两条各占一行显得松散。**已把那行整块搬进矮条左端**：左端 `StackPanel` 的 `Spacing` 由 `SpacingXs` 提到 `SpacingMd`，内部先放终态汇总组（仍整体受 `ShowTerminalSummary` 控制）、再放原有元信息组（并行 / 速度 / 压缩后 / 文件数 / 扫描数，各自 `IsVisible` 互斥）。原独立 `StackPanel` 整块删除（45 行），`TerminalCompletionArchives` / `TerminalCompletionSpeed` / `TerminalCompletionCompressed` 三个 `x:Name` 随块一起搬过去，`ProgressWindowXamlTests` 的三处 `FindControl` 无需改动。实测 802 宽：矮条一行内左端「📦 生成 6 个压缩包  📉 压缩后 1.43 KB」、右端「📊 100%  ⏱ 0:00:00」，窗口总高由 716 降到 680（省掉一整行 + 间距）。

**2026-12-01（晚）** - 进度窗冲突统计卡按流程能力静态显隐 + 压缩侧上报真实跳过数

- **Purpose**：用户对比「完整档 / 详细档」两张真机截图后指出完整档的统计卡反而更少。排查后确认不是某一张卡的问题，而是**显隐策略（实时值 vs 流程能力）+ 数据断链（压缩侧跳过数从不回填）**四条原因叠加，本轮统一收口，并顺手把用户选定的「矮条」布局落地。
- **根因一：压缩流程的跳过数恒为 0（真缺陷）**。`ReadErrorHandler.CreateSkippedReporter` 只在跳过时发一条 `EntryStatus = ArchiveEntryStatus.Skipped` 的逐条目事件，**从不回填 `ArchiveProgress.SkippedFiles`**；而该字段全仓只由 `src/MantisZip.Core/Utils/ConflictStatsCounter.cs` 的 `ApplyTo` 写入，`ConflictStatsCounter` 又只在解压四路径 new 过。结果：压缩时文件被占用、用户选「跳过」后，列表行变灰、黄段摘要里也列出了，唯独统计卡显示 0。改法：
  - `ReadErrorHandler.CreateSkippedReporter(progress, sourcePaths, ConflictStatsCounter? stats = null)` 增加可选第三参，回调内 `stats?.RecordSkipped()`；解压侧两参调用行为不变（新增测试锁住「不传 counter 时 `SkippedFiles` 保持 null」）。
  - 压缩四引擎全部接 `ConflictStatsCounter`：`ZipEngine.Compress.cs`（加密分支预检 / MT 预检 / 串行逐条目跳过 / 快路径收尾 / 加密收尾）、`ZipEngine.CompressGroup.cs`（追加包冲突跳过 + **全部被跳过的早返回路径原先直接 `return`，计数永远出不去**，补收尾上报）、`SevenZipEngine.cs`（`CompressAsync` 与 `AddToArchiveAsync` 各一处）、`TarGzEngine.cs`。
  - `IsPhaseOnlyReport` 末尾追加 `&& p.SkippedFiles == null && p.FailedFiles == null && p.OverwrittenFiles == null` —— 否则「只带跳过计数」的上报会被当成纯阶段上报吞掉。
- **根因二：显隐口径是「实时值非空」而不是「流程有没有这个数据」**。完整档 13 张卡全部挂 `Stats*Text` + `StringNotEmpty`，值为 0 时整张卡消失；详细档 9 张卡则全部常驻，值 0 也显示。于是同一语义「跳过 / 出错」在两档一隐一显。改为静态口径（新增于 `ProgressViewModel.cs`，紧邻 `LiteColumns`）：
  - `ShowSkippedConflictCard => true` —— 解压冲突与压缩预检/重试耗尽/追加包冲突两流程都会产生；
  - `ShowFailedConflictCard => !IsCompressFlow` —— 压缩三引擎的 `CompressAsync` 内本就无逐条目 `Failed` 上报，按能力就该隐藏而不是显示假 0；
  - `ShowOverwrittenConflictCard => !IsCompressFlow` —— 覆盖只发生在解压。
  详细档两张卡、完整档三张卡统一改绑这三个属性；`OnIsCompressFlowChanged` 与 `NotifyDisplayProperties()` 补通知。**连带修 `LiteColumns`：详细档在压缩流程下从 9 降为 8** —— `UniformGrid` 跳过 `IsVisible=false` 的子项且不占位，列数不减会让右侧空出一整格（真机截图发现）。
- **根因三：底部行的速度终态是空的**。`SpeedText` 在 `RefreshCompletionStats()` 里被清空，底部行终态只剩「100% · 已用 00:00:00」。新增 `FooterSpeedValue => SpeedText 非空 ? SpeedText : CompletionSpeedText` 与 `HasFooterSpeed`，底部速度项改绑这两个；`OnSpeedTextChanged` 与 `RefreshCompletionStats()` 末尾补通知。选择「速度→平均速度」而非「剩余→平均速度」：剩余清空后显示「—」更符合直觉。
- **根因四：完整档 5 项数据不是卡片而是底部散排**。进度 / 已用 / 剩余 / 速度 / 并行度一直渲染在底部合并行，视觉上比详细档少 5 张卡。按用户拍板的「矮条」方案：把 `ProgressWindow.axaml` 的 `<Grid IsVisible="{Binding ShowFooterRow}">` 外面包一层 `<Border Background="{DynamicResource ThemeHeaderBgBrush}" BorderBrush="{DynamicResource ThemeBorderBrush}" BorderThickness="1" CornerRadius="{DynamicResource BorderRadius}" Padding="{DynamicResource SpacingXsThk}" MinHeight="{DynamicResource ControlHeightSm}" Margin="0,6,0,0">`，做成灰底圆角单行，与上方卡片区同处底纹 Border 内分两段，不额外占窗口高度（三行卡方案会让完整档再高 60~120px）。
- **附带两处一致性修复**：① 列表档「已压缩 / 仅存储」两张只读卡补 `IsVisible`（原文无条件，解压时恒显示 0，与完整档同名卡规则不一致）；② 压缩率格式 `:0` → `:0.#`（`StatsRatioValue` 与 `OverallCompressionText`），1.34 MB → 1.43 KB 实际 0.1% 原先显示「0%」。
- **回归测试 9 例**：Core 5 例 —— `ReadErrorHandlerSkipStatsTests` 2 例（带 counter 时 `SkippedFiles == 1` / 不带时保持 null），`CompressSkipStatsTests` 3 例（冲突跳过带计数 / 全部跳过仍上报 / 无冲突显式上报 0）；UI 4 例 —— `ConflictCards_VisibilityFollowsFlowCapability_NotRealtimeValue`、`CompressFlow_SkippedFilesReport_ReachesSkippedCard`、`FooterSpeed_SwitchesToAverageSpeed_AfterCompletion`、`StatsRatioValue_KeepsOneDecimal_ForTinyRatios`。`CompositionStatsCardProperties_ExistForXamlBindings` 的属性名清单同步加 5 个新属性。
- **真机取证**（862 宽、`--compress-separate` 5 源目录各 6 个 20 万字节文件）：完整档 → 7 张三行卡（压缩包 3/6 / 已处理 3 / 已压缩 6 / 仅存储 0 / 跳过 0 / 压缩前 1.34 MB / 压缩后 1.43 KB / 压缩率 **0.1%**）+ 底部矮条（灰底圆角 28px，「100% 已用」）+ 终态汇总行，「出错」「已覆盖」按能力隐藏；详细档 → **8 张两行卡且右侧不留空格**，「出错」卡消失、「跳过 0」保留。
- **验证**：`-Task build -Target core` 通过 / `-Task build -Target avalonia`（Release，`--no-incremental`）0 警告 / `-Task test -Target tests` 通过 / `-Task test -Target ui-tests` 通过 / `-Task check` 12 项守卫全过。
- **踩坑**：① `progress?.Report(conflictStats.ApplyTo(new ArchiveProgress { ... }))` 必须写 `}));`，漏一个右括号报 `CS1026: ) expected` 且编译器指向对象初始化器结束行而非真正的缺口；② 单测里不能用 `System.Progress<T>`（线程池异步派发，`await` 返回时回调可能未到），必须自写同步 `IProgress<T>` 实现；③ 断言「终态平均速度」必须先反射把 `_opStartUtc` 推到 2 秒前，否则 `_finalElapsed.TotalSeconds > 0.5` 不成立、`CompletionSpeedText` 为空导致假红；④ **PowerShell 双引号字符串 / 可扩展 here-string 会把反引号当转义符** —— 写含反引号的 Markdown 必须用单引号 here-string（`@'...'@`），否则 `` `alpha `` 变成 BEL 控制字符、`` `beta `` 变成退格、其余标识符上的反引号被直接吞掉。

**2026-12-01（下午）** - 进度窗卡片行计划归档（`progress-stats-card-fill.md` 进行中 → 已完成）

- **Purpose**：issue #81 拆成 A（紧急修复）/ B（信息去重）/ C（五档归并）/ D（#76 三张统计卡）四组。本计划从 2026-11-27 立项起，历经批 1（底纹总条 + 卡片化基础）、批 2（视图五档 + 列表过滤卡）、批 3（六态配色 + 窄窗度量）、T9 收尾（底纹可读文字色 / 高度跟随内容 / 全仓 `LayoutUpdated` 排查），到本次 A 组三处收尾，四组全部落地，按规则 1 归档。
- **归档动作**：`.omo/plans/进行中/progress-stats-card-fill.md` → `.omo/plans/已完成/progress-stats-card-fill.md`（计划头 `> **状态**` 行改为「✅ 已完成（2026-12-01 归档）」，`最近修正` 同步为「批 1 / 2 / 3 + T9 收尾 + issue #81 A 组三处全部落地」）。
- **`docs/PLAN.md`**：v0.5.9 阶段表的「进度窗卡片行」行整行移除（底纹进度条已在本阶段交付完成，不再计入待办）；`docs/PLAN.md` 里两处指向旧路径的链接（2026-11-27 追加说明、2026-11-28 五次追加说明）同步改写为 `.omo/plans/已完成/...`，保持可点。
- **`docs/PROGRESS.md`**：`## 历史设计方案索引` 表新增一行（插在「文件选择器地址区拆两行」之前），列明本计划的实际交付范围 —— 底纹取代独立总条、五档全部卡片化、列表档 5 张可点过滤卡 + 3 张只读卡、`EntryViewItems` 投影过滤、`_statsCompleted` 计数、窄窗卡片度量、卡片数值「底纹可读」文字色、进度窗高度跟随内容、批处理行图标去 emoji + 复制按钮 ToolTip + 取消按钮危险色 —— 实现版本标 v0.5.9。
- **v0.5.9 剩余项**：CLI 无人值守健壮性（P0，8-12h）/ 拖拽直接解压·收尾（22-30h）/ CLI 解压后打开文件夹对齐（2-3h）/ Core 临时目录根可注入（2-3h）。验收口径里与进度窗相关的整段（「五档都只有卡片行底纹这一根进度」到「分三批交付…」）**保留原样**，因为它是本阶段已交付内容的验收留档，不是待办。**2026-12-03 补**：这 4 项已整段顺移至 v0.5.10（用户拍板「把剩下的都往后推一个版本」），v0.5.9 收窄为「进度窗」单一版本。
- **顺带记录的既有问题（不在本次范围，未修）**：`docs/*.md` 里的相对链接写错了一层 —— 文档位于 `docs/` 下却写成 `.omo/plans/...`（正确应为 `../.omo/plans/...`），`docs/README_en.md` 里还有 `/docs/README_en.md` 这种绝对路径写法。全仓 md 断链 240 处属存量，不影响 GitHub 页面渲染之外的任何流程，未纳入本次提交。

**2026-12-01（午）** - issue #81 A 项：批处理行图标去 emoji、复制按钮补 ToolTip、取消按钮做危险色区分

- **Purpose**：issue #81 的 A 组是「紧急修复」三处视觉/可用性缺陷 —— (1) 批处理行状态图标是 emoji 字符，字体缺字时渲染成残影且不随主题换色；(2) 状态行与错误摘要两个复制按钮没有任何 ToolTip，用户只能靠猜；(3) 暂停与取消两个按钮样式完全相同（同宽同高同底色同边框），取消是不可逆的终止性操作却与暂停长得一样，误点风险高。
- **(1) emoji 换几何图标**：删除 `src/MantisZip.UI.Avalonia/Converters/BatchStatusConverters.cs` 的 `BatchStatusToIconConverter`（原先返回 ⏳ / 🔄 / ✅ / ⏭️ / ❌ / ❓ 六个字符）；改由 `src/MantisZip.Core/Models/ProgressBatchItem.cs` 新增的 `BatchItem.StatusIconKey` 属性给出资源键（`Pending` 对应 `IconTimer`、`InProgress` 对应 `IconRefresh`、`Completed` 对应 `IconCheckmark`、`Skipped` 对应 `IconNext`、`Failed` 对应 `IconDismiss`、其余对应 `IconQuestion`），XAML 侧 `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml` 的批处理行首列由 `TextBlock` 换成 `PathIcon`，`Data` 走窗口内已声明的 `GeometryResource` 转换器、`Foreground` 继续走 `StatusBrushName` 加 `BrushResource`。`Status` setter 里补 `OnPropertyChanged(nameof(StatusIconKey))`，否则换状态时图标不刷新。五个键全部是 `AppIcons.axaml` 既有几何且已在 `IconTestViewModel.LoadAllIcons()` 登记（规则 8），零新增图标。
- **(2) 复制按钮 ToolTip**：`StatusCopyBtn`（状态行）与 `SummaryCopyBtn`（错误摘要行）补 `ToolTip.Tip` 绑定到 `LocalizedStrings`，新增两个三语 key `Progress_CopyStatusTip`（复制状态信息 / Copy status message / 複製狀態資訊）与 `Progress_CopySummaryTip`（复制错误与跳过摘要 / Copy error and skipped summary / 複製錯誤與略過摘要），并在 `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs` 的 `FillLocalizedStrings()` 里登记（该字典逐键填充，漏登记会让绑定空白且构建不报错，规则 13）。
- **(3) 取消按钮危险色区分**：`CancelButton` 的 `BorderBrush` 与内层 `PathIcon`/`TextBlock` 的 `Foreground` 改用 `ThemeStatusErrorTextBrush`（浅 `#9E1C1C` / 深 `#FFB3AE`），`Background` 仍与暂停按钮一致（不引入第二种底色）。为什么不用 `ThemeStatusErrorBrush`：那是状态色（浅 `#F44336` / 深 `#C62828`），在按钮底色上实测对比度只有 2.79:1（浅，底 `#E0E0E0`）与 1.90:1（深，底 `#3E3E3E`），远低于 WCAG 非文字 3:1；`ThemeStatusErrorTextBrush` 是 11-30 为「有色底上可读」专门调过的，实测 6.03:1 / 6.27:1，达 AA 4.5:1。
- **新增回归测试 3 例**（`tests/MantisZip.UI.Avalonia.Tests/ProgressWindowXamlTests.cs`）：`ProgressWindow_CopyButtons_HaveToolTips`（两个按钮的 `ToolTip.Tip` 非空且等于 VM 字典值，同时证明两个新 key 已真实填充）、`ProgressWindow_CancelButton_UsesDangerColorUnlikePause`（取消边框等于 `ThemeStatusErrorTextBrush` 颜色、暂停边框等于 `ThemeBorderBrush` 颜色、两者确实不同色）、`BatchItem_StatusIconKey_MapsToRegisteredGeometry`（五个状态的键名映射，每个键在 `AppIcons.axaml` 里确有 `Geometry` 定义，状态切换带 `StatusIconKey` 通知）。取色断言必须先把 `ThemeLight.axaml` 与 `AppIcons.axaml` 手工并入 `Application.Current.Resources.MergedDictionaries`（无头宿主只加载 `App.axaml`），并在 `finally` 里移除。
- **真机取证**：`--compress-separate` 五个源目录跑批量压缩，列表档逐帧抓图（`$env:TEMP\proto-shot\i81\batch-0{0..4}.png`）—— 批处理行首图标已是清晰矢量图标（不再是 emoji 残影），底部「暂停」为常规边框、「取消」为红色边框加红色文字，两个复制按钮带 ToolTip。
- **验证**：`-Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'` 0 错误 0 警告 / `-Task test -Target ui-tests` 全绿（75.0s） / `-Task check` 12 项守卫全过 / `-Task i18n` 1572 key 三语一致（较上次加 2）。
- **踩坑**：(1) `ISolidColorBrush` / `ResourceInclude` / `Application` 在测试命名空间 `MantisZip.UI.Avalonia.Tests` 下会被 `Avalonia.` 前缀先命中 `MantisZip.UI.Avalonia` 子命名空间（`CS0234: The type or namespace name 'Media' does not exist in the namespace 'MantisZip.UI.Avalonia'`），必须补 `using Avalonia;` 加 `using Avalonia.Media;` 加 `using Avalonia.Markup.Xaml.Styling;`，必要时写 `global::`；(2) 无头测试的 `window.FindResource("ThemeStatusErrorTextBrush")` 返回 `Avalonia.UnsetValueType` 说明主题字典根本没加载，不是「键不存在」；(3) 抓图循环里进程退出后 `CopyFromScreen` 会抛「句柄无效。」，循环里必须先判 `$p.HasExited` 再截图。

**2026-12-01** — 全仓排查「在布局回调里重新测量」的自激模式（规则：`LayoutUpdated` 一律不挂）

- **Purpose**：11-30 的进度窗高度修复暴露出一类写法陷阱 —— 把 `Measure` 挂在 `LayoutUpdated` 上会「测量 → 测量失效 → 布局事件 → 再测量」每帧自激（真机表现是窗口空闲时单核 CPU 112%）。用户要求「扫一遍然后修复吧」，即确认本仓是否还有别处踩同一个坑。
- **排查口径**：`LayoutUpdated` 订阅点 / `Measure(` 调用点 / `SizeChanged +=` 订阅 / `BoundsProperty` 与 `EffectiveViewportChanged` / `DesiredSize` 读取 / `MeasureOverride` 重写 / 全部 35 处 `Dispatcher.UIThread.Post` / 20 个 `SizeToContent="Height"` 窗口的动态 `MinHeight` 写入。
- **结论：全仓只有进度窗一处存在该模式，且已被 `f7262695` 修掉。** `LayoutUpdated` 在 `src/` 下已无任何订阅点，只剩 `ProgressWindow` 里的 5 处注释文字。
- **`Measure(` 全仓 4 处，3 处经判定安全**：`Views/PreviewPanel.axaml.cs:601`（`JustifyWrapPanel.MeasureOverride` 内部量孩子，标准面板写法）/ `Controls/PathBreadcrumb.axaml.cs:502`（`MeasureSegmentWidth` 先 `Children.Add` 再量、`finally` 移除，由 `SizeChanged` 驱动）/ `Services/DragPreviewBitmapBuilder.cs:71`（拖拽前一次性离屏量树）。第 4 处是本次修复的 `ProgressWindow.axaml.cs:166`。
- **`SizeChanged +=` 全仓 5 处，全部是「比尺寸后重排」而非「在布局回调里测量」**：`Controls/PathBreadcrumb.axaml.cs:258`（`OnShellSizeChanged` 里 `Math.Abs(宽度差) < 0.5` 直接返回，`OnDetachedFromVisualTree` 退订）/ `Views/PreviewPanel.axaml.cs:36/40/45`（三个滚动区只更新 VM 视口尺寸，`ReFitIfNeeded()` 仅在「适应视口」模式重算缩放，不触发布局失效）/ `Dialogs/ProgressWindow.axaml.cs:109`（本次新增）。
- **`BoundsProperty` / `EffectiveViewportChanged` / `GetObservable(...Bounds)` 全仓零命中**；`MeasureOverride` 重写只有 `JustifyWrapPanel` 一处。
- **20 个 `SizeToContent="Height"` 窗口里除 `ProgressWindow` 外没有任何一处动态写 `MinHeight`**（`MinHeight =` / `.Height =` / `MaxHeight =` 全仓 19 处的其余命中都是分栏 `RowDefinitions[n].Height`、`WindowStateManager` 的窗口尺寸恢复、`WindowPlacement.Apply` 的 `Math.Max(saved, MinWidth/MinHeight)`、`CompressSettingsWindow` 的 `MaxHeight = 屏幕高 × 0.9`、`ProgressWindow` 的 `BatchFileList.MaxHeight` —— 都与「内容自然高度」无关）。
- **顺带修掉两处过期注释**（代码已改、注释还写着旧机制）：`Dialogs/ProgressWindow.axaml:3` 文件头「`LayoutUpdated` 动态设置为…」→ 改成「在内容高度变化时重算『内容自然高度 + 窗口 chrome』…（⚠️ 不要挂 `LayoutUpdated`）」；`Dialogs/ProgressWindow.axaml.cs:227` 的 `_minHeightUpdateQueued` 摘要「`LayoutUpdated` 高频触发」→「同一帧内多个触发源只算一次，避免重复测量」。
- **验证**：`-Task build -Target avalonia` 0 错误 / `-Task test -Target ui-tests` 全绿 / `-Task check` 12 项守卫全过。纯注释改动，无行为变化。

**2026-12-03** — 工具栏图标禁用态：按钮变灰时图标一起变淡（issue #82 第 2 条）

- **起因**（m00301 → m00330）：用户反馈「现在图标是黑色，靠灰色背景标记禁用；有些软件是彩色描线图标，靠图标本身变灰，改成那样会不会更好」。核查后发现现状比反馈的更糟：**不是「灰背景 + 黑图标」，而是「背景根本没变 + 图标纯黑」**。未打开压缩包时工具栏 9 个按钮被硬禁用，但只有 label 文字走了 Fluent 的 `ButtonForegroundDisabled`（`ThemeTextSecondary` #666）；`ToolbarButton` 的背景是 `ThemeHeaderBgBrush`（禁用态不变），22px 图标被 `App.axaml` 的 `PathIcon.ToolbarButtonIcon` 钉成 `ThemeTextPrimaryBrush` #1A1A1A —— 视觉主体纹丝不动。
- **根因有两层，只看到第一层会误判**：① `App.axaml` 全仓**没有任何 `PathIcon` 或 `Button` 的 `:disabled` 样式**（唯一的 `:disabled` 出现在 `TextBox` 选择器上）。② 更要命：**全仓 256 个 `PathIcon` 里有 226 个在元素上内联了 `Foreground`**（多为 `{DynamicResource ThemeTextPrimaryBrush}`），那是 LocalValue，优先级**高于任何 Style setter**。所以「再加一条 `:disabled { Foreground: 灰色 }`」只能救顶部工具栏那 12 个靠样式上色的图标，其余一律不响应 —— 这条决定了修法不能走「改前景色」。
- **修法：用 `Opacity` 不用 `Foreground`**（`src/MantisZip.UI.Avalonia/App.axaml`，紧跟 `ToggleButton:checked:pressed` 之后）：`Button:disabled PathIcon, ToggleButton:disabled PathIcon` → `Opacity=0.38`。三条理由：① 不被内联 Foreground 覆盖，226 处一行都不用改；② 对 `.omo/plans/未开始/icon-theme-infra.md` 的彩色描线图标前向兼容（图标自带语义色时，统一前景色覆盖会把它涂平，而 Opacity 对任何配色都成立）；③ 挂两个选择器一处修改全应用生效。
- **`ToggleButton` 必须单独写**：它不是 `Button` 的子类（两者都继承 `ButtonBase`），选择器不自动覆盖 —— 漏写就有一半工具栏图标（筛选、预览两个开关）不响应。
- **⚠ 定义顺序陷阱**：必须写在 `ToggleButton:checked PathIcon { Foreground: White }` **之后**。Avalonia 无 CSS specificity，同名属性按定义顺序后者覆盖前者；写在前面的话，「禁用 + 选中」的 ToggleButton 图标会被后面的 White 盖回来。
- **文字同步降一档**：`Button:disabled TextBlock.ToolbarButtonLabel, ToggleButton:disabled TextBlock.ToolbarButtonLabel` → `Opacity=0.38`。不加这条的话同一排里「图标淡了、文字只是稍微变灰」像两种禁用语言。
- **0.38 不是拍脑袋**：浅色 `#1A1A1A`@38% on `#F0F0F0` ≈ `#A0A0A0` = `ThemeTextDisabled`；深色 `#E0E0E0`@38% on `#2A2A2A` ≈ `#6E6E6E` = 深色 `ThemeTextDisabled`。两档都自然对齐既有语义色。
- **顺带记录的死配置**：`Themes/ThemeLight.axaml:145` 与 `Themes/ThemeDark.axaml:145` 都定义了 `ButtonForegroundDisabled`，但**全仓零消费者**（Fluent 模板用的是自己的 `ButtonForegroundDisabled` 资源，这两个自定义键没人引用）。本次未动，留作图标包体系或主题清理时一并处理。
- **测试**：`tests/MantisZip.UI.Avalonia.Tests/ToolbarIconDisabledAppearanceTests.cs`（3 例）—— ① 源码级：禁用态样式必须声明在 `ToggleButton:checked PathIcon` 之后且用 `Opacity` 而非 `Foreground`；② 运行期：`Button` 禁用图标 `Opacity < 1`，渲染后最暗像素亮度 ≥ 110（正常态 ≤ 80），两者亮度差 ≥ 50；③ `ToggleButton` 同样生效。**必须写像素断言**：无头宿主默认不加载 `App.axaml` 的全局样式（规则 25），不把真实样式搬进来测试一率绿。测试把样式从新建的 `App` 上摘下来挂到自己的 `Window.Styles`，不污染进程级单例。
- **验证**：定向 3 例先红后绿（改前报「透明度 (1) 没有低于正常态 (1)」）；全量 ui-tests **1092 通过 / 0 失败 / 3 跳过**；`-Task check` 版本 0.5.8 六处一致 + 三语 1565 key + 12 项守卫全绿。
- **计划**：新建 `.omo/plans/进行中/toolbar-icon-disabled-state.md`，同步 `docs/PLAN.md` B 档（🟢低 / 1-2h）。剩实机 GUI 验收 + 图标包落地后回归。

**2026-12-01** — issue #94 修复：静态右键菜单多选压缩时部分文件被静默丢弃

- **起因**（m00552）：用户报「多选压缩拿不全文件」。issue #94 记录：静态层叠菜单下 20 个文件多选压缩，只有 13~14 个进了包，界面还显示「压缩完成」。
- **机理**：静态 verb 的 `command` 里 `%1` 只展开**第一个**选中项，Explorer 对每个选中项**各启动一次进程**（实测 `%*` / `%L` 展开为空，`MultiSelectModel` 三档都不改变这一点）。所以合并只能靠应用侧 IPC 收集器。解压族在 2026-10-28（issue #55）已经统一走 `src/MantisZip.UI.Avalonia/App.CliInfra.cs` 的 `RunWithPathCollector`（「一整轮没有新路径」才收摊），**压缩族三个入口当年被漏掉**，各写一份 `_ = Task.Delay(800).ContinueWith(...)` 固定延时：800ms 一到就 `cts.Cancel()` 掐管道，后到进程走 `SendPathsThroughPipe` → `pipe.Connect(2000)` 失败 → 异常被 catch 吞掉只 `Debug.WriteLine` → `AppShutdown.Request` 自杀。`lifecycle.log` 证明这些文件**确实起过进程**，是丢在合并阶段而非没启动。
- **① 三入口并入统一收集器**（`App.CliCompress.cs`）：`HandleCompress`（`--compress`）/ `HandleCompressSeparate`（`--compress-separate`）/ `HandleCompressCombined`（`--compress-combined`）删掉各自手写的 mutex / pipe / `Task.Delay`，改调 `RunWithPathCollector`；执行体抽成 `RunCompressDialogCliAsync` / `RunCompressSeparateThenExitAsync` / `RunCompressCombinedThenExitAsync`，退出收口只留在各自 `finally` 里。该文件 519 → 452 行。
- **② 投递失败不许静默**（`App.CliInfra.cs`）：`SendPathsThroughPipe` 从 `void` 改 `bool`；后到实例在 `false` 时**自己跑一遍**（`onCollected(alone, null)`）而不是退出 —— 「宁可多开一个窗口，也不能让路径人间蒸发」。同时加重试（`PipeDeliveryAttempts = 8` × `PipeDeliveryRetryDelayMs = 150`、单次 `PipeConnectTimeoutMs = 250`）覆盖「首实例已建互斥量、管道还没挂上」的启动竞态；没有这层重试，兜底会把启动风暴退化成「各开各的窗口」，而 `--compress-combined` 的输出路径对同一批文件是同一个，两个进程抢同一个包就弹「文件冲突」卡死（实测 51 个多选只产出 9 个 entry、剩 1 个进程挂在冲突框上）。
- **③ 收集循环抽成纯逻辑**：`internal static int CollectUntilConverged(...)` 每轮先查取消、再 sleep、再比路径数，硬上限从隐含的 `collectDelay + 600ms` 改成显式 `MaxCollectWait = 30s`（单文件仍是「一轮没增长」就走，只有路径持续到达时才用满上限 —— 而那时继续等才对）。退出前 `cts.Cancel()` 后 `pipeServer.Wait(1s)` 再交棒并在锁内拷贝快照，避免「刚宣布收齐」与「客户端仍在写」撞车。`StartPipeServer` 改为返回 `Task` 以便等待。
- **④ 取消按钮真正能打断收集**：`createCollectingWindow` 形参从 `Func<Window>` 改为 `Func<CancellationTokenSource, Window>`；`--compress-separate` 的收集期窗口由新增的 `CreateSeparateCollectingWindow` 提供（`ProgressWindow` + `InitCancellation()` + `InitBatchMode(myPaths)` + `progressWindow.CancellationToken.Register(() => collectCts.Cancel())`），`--compress` 仍用纯文字 `CollectingWindow`，`--compress-combined` 不建收集窗。`App.CliExtract.cs` 相应改一行 `_ => new CollectingWindow()`。
- **⑤ 测试**：`tests/MantisZip.UI.Avalonia.Tests/PathCollectorPipeTests.cs` 从 1 例扩到 7 例 —— `CollectUntilConverged` 的「持续到达就续期」/「单文件一个周期就走」/「到硬上限停」/「取消立即停」四条，加 `SendPathsThroughPipe` 无服务端返回 false、服务端晚到 200ms 必须重试成功、有服务端返回 true。`AppShutdownWiringTests.AppShutdownRequest_IsUsedThroughoutApp` 的下限 **30 → 20**（当前 28 处；三条 IPC 分支各自的退出收口被合并进收集器，是有意的守卫调整，注释已同步）。
- **端到端复测**（Debug 构建，真实 IContextMenu 路径 + `Start-Process` 两种方式）：`--compress-separate` 20 个尽快启动 **20/20**（修复前 13~14/20）、错开 200ms **20/20**（修复前 8/20）、51 个并发 **51/51**；`--compress-combined` 20 并发 **1 包 20 个 entry**（修复前 0 个窗口）、51 并发 **1 包 51 个 entry**（加投递重试前只有 9 个）；`--compress` 20 并发只弹 **1 个**设置窗（修复前 3 个）；`--extract-here` 40 并发 **40/40** 无回归；单文件耗时 11008ms vs 修复前 11271ms。
- **验证**：`-Task build -Target avalonia` 0 警告、`-Task check` 全部守卫通过、`-Task test -Target ui-tests` 82.9s 通过（0 警告）、定向 `PathCollectorPipeTests` 7 例通过。

**2026-11-30（深夜）** — 进度窗手动缩窗后切布局，窗口高度不再跟随内容（底部按钮被裁）

- **Purpose**：真机反馈「切换布局的时候，窗口身高度不会随之变化，导致有时下方按钮会被裁掉」。排查后确认是两个缺陷叠加：①动态 `MinHeight` 取错了「内容自然高度」的来源；②修复它所需的重新测量不能放在 `LayoutUpdated` 里同步做。
- **缺陷 1 根因**：`ProgressWindow.axaml.cs` 的 `UpdateDynamicMinHeight()` 原先读 `RootGrid.DesiredSize.Height` 当内容自然高度。但 `DesiredSize` 是**受当前窗口高度约束后**的测量结果 —— 用户一旦手动拖过窗口边框，Avalonia 会把 `SizeToContent` 从 `Height` 退化成 `Manual`，此后 `DesiredSize` 恒等于（被压扁的）窗口高度 ⇒ `MinHeight` 被钉死在当时那个矮高度上，之后再切到更高的布局（列表档 `802×671` / 错误摘要出现）时窗口长不高，按钮行直接被 `RootGrid` 的 `ClipToBounds` 裁掉。headless 探针复现：`Minimal` 自然 176 → 手动压到 120 → 切 `List` 后 `MinHeight` 仍是 120（应为 166）、`RootGrid.Bounds.Height` 也停在 120。
- **缺陷 2 根因（修 1 才暴露）**：把 `DesiredSize` 换成立即 `RootGrid.Measure(new Size(width, double.PositiveInfinity))` 后，真机拉窗口会**稳定崩溃**：`System.InvalidOperationException: Infinite layout loop detected`（栈在 `Avalonia.Media.MediaContext.RenderCore`）。原因是在 `LayoutUpdated` 回调里同步 Measure 属于布局遍历内部，会把 `IsMeasureValid` 立刻打回 `false`，Avalonia 的渲染循环判定为无限布局。headless 测试也会以同样异常失败（`Dispatcher.RunJobs()` 里抛）。
- **最终实现**：`UpdateDynamicMinHeight()` 用 `RootGrid.Measure(new Size(width, double.PositiveInfinity))`（`width` 取 `RootGrid.Bounds.Width`）拿真正的自然高度；新增 `QueueDynamicMinHeightUpdate()` 以 `DispatcherPriority.Background` 把测量推到一次布局遍历之外，并用 `_minHeightUpdateQueued` 合并同帧多次触发；`_isOpenForLayout` 闸门（`OnOpened` 置 `true` 并立即排队、`OnClosed` 置 `false`）避免构造函数首帧拿不到正确可用宽度；`OnClosed` 里退订 `_vm.PropertyChanged`。
- **第三坑（换掉 `LayoutUpdated` 触发源）**：把同步 Measure 改成 `DispatcherPriority.Background` 推迟之后崩溃消失了，但真机复测发现进度窗**空闲时单核 CPU 112%**（修复前 0%）。原因是 `Measure` 会让 `IsMeasureValid` 失效 → `LayoutUpdated` 再触发 → 再 `Measure`，每帧自激一次（推迟只是把它变成一帧一次，并没有断掉回路）。**最终触发源改成「会改变内容高度」的有限属性集合**：`_vm.PropertyChanged` 白名单 9 项（`DetailLevel` / `HasBatchItems` / `HasAnySummary` / `HasCompletionStats` / `StatusMessage` / `OperationNoteText` / `ConflictPolicyLabel` / `HasStatsStaged` / `HasFilteredOutAll`）+ 窗口 `SizeChanged`（宽度变 → 卡片折行数变 → 自然高度变）。复测空闲 CPU 0.8%，切档/缩窗行为不变。
- **为什么不用「抬 MinHeight 后手动赋值 Height」**：试过在 `MinHeight` 抬升后补 `Height = target`，会在 headless 里引发同一个 `Infinite layout loop detected`（`Height` 变更 → 重新布局 → `LayoutUpdated` → 再改 `Height`）。Avalonia 在 `SizeToContent=Manual` 下只要 `MinHeight` 抬到超过当前 `Height`，**窗口自己就会长高**（真机实测：`MinHeight=200` + `Height=120` → 窗口长到 176），所以完全不需要写 `Height`。
- **回归测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/ProgressWindowDynamicHeightTests.cs`（2 例，headless）—— ①`SwitchingToTallerLayout_GrowsWindow_AfterUserManualResize`：模拟 `SizeToContent=Manual` + `Height=120`，再切 `ProgressDetailLevel.List`，断言 `MinHeight` 与 `RootGrid.Bounds.Height` 都 ≥ 列表档自然高度；②`MinHeight_FollowsContent_NotWindowHeight`：直接把窗口压到 120，断言 `MinHeight` 仍是内容自然高度。**两例在移除 `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs` 的修复后均红**（实测 `MinHeight 应为内容自然高度（期望 ≥ 165.0，实际 120.0）`），修复后均绿。
- **真机取证**：800 宽极简档起步 `802×508` → 手动压到 200（自动弹回 `788×508`）→ 压矮状态下切「列表」档 → `774×671`（高度跟随内容，按钮行完整）。截图为 `$env:TEMP\proto-shot\grow3\m{1,2,3}-*.png`。另用 `--compress-quick` + `EnumWindows` + `UIAutomation` 在真机点了五个档位：极简 `508` / 标准 `508` / 详细 `445` / 完整 `536` / 列表 `671`，切档时窗口高度每次都跟着变。
- **踩坑**：①`DesiredSize` 永远是「受约束后」的结果，判断内容自然高度必须自己用无限高约束 `Measure`；②**任何 `Measure`/`InvalidateMeasure` 都不能在 `LayoutUpdated` 回调里同步做**，否则 `Infinite layout loop detected`；②b**把这种测量挂到 `LayoutUpdated` 上本身就是自激源** —— 即便推迟到 Background，`Measure` → 测量失效 → `LayoutUpdated` → `Measure` 仍会每帧跑一遍（真机表现是窗口空闲时单核 CPU 112%），必须换成「有限 VM 属性 + 窗口尺寸」这类不自激的触发源；③headless 里的 `Dispatcher.UIThread.RunJobs()` 会执行 Background 优先级队列，所以推迟后的更新在测试里能落地（普通 `UpdateLayout()` 不会）；④抓图脚本在进程已退出时应先判 `HasExited` 再 `DwmGetWindowAttribute`，否则拿到 `0×0` 且 `new Bitmap` 抛「Parameter is not valid.」；⑤UIA 能找到 Avalonia 的 `RadioButton`（5 个档位按名字 `极简/标准/详细/完整/列表`），可以坐标点击而不必硬编码像素位置。

**2026-11-30（夜）** — 进度窗卡片数值在底纹上的可读性修复（issue #81 · T9 收尾取证发现）

- **Purpose**：T9 真机全量取证时发现，底纹把卡片行底色从 `#E0E0E0` / `#3E3E3E` 变成 `#C2D6C3` / `#465947`，而卡片数值仍在用全局 `ThemeStatusSuccessBrush` / `ThemeStatusErrorBrush`（成功 `#4CAF50` / `#2E7D32`，出错 `#F44336` / `#C62828`），WCAG 对比度掉到 **1.34:1 ~ 2.40:1**，深色主题下「60 / 11.72 MB」只看得见一圈轮廓。
- **先试文本描边，结论是不存在这个 API**：反射项目实际引用的 `Avalonia 12.1.2` —— `TextBlock` / `TextElement` 上没有任何 `Stroke` / `Outline` / `Shadow` 属性；`DrawingContext.DrawText` 只有一个 `DrawText(FormattedText, Point)` 重载、没有 pen 参数；真描边只能自绘控件（`FormattedText.BuildGeometry()` 建几何 + `DrawGeometry(pen, brush, geo)`），代价高。唯一低成本近似是 `Avalonia.Media.DropShadowEffect`（5 个属性全是 `StyledProperty`，可 `DynamicResource`）。
- **光晕实测不提升对比度**：给 `.cardValue` + `.cardSub` 加 `DropShadowEffect(BlurRadius=3, Opacity=0.55)` 后，真机像素取样「最亮绿像素」亮度从 L=105.8 变 102.8（**略降**）、底色不变 ⇒ 光晕只做「视觉分离」，WCAG 一分没长。用户拍板「不留吧」，光晕样式与 `ThemeCardHaloColor` 色键已全部撤除。
- **最终方案：新增一对「底纹可读」文字色**。`ThemeLight.axaml` / `ThemeDark.axaml` 成对新增 `ThemeStatusSuccessTextColor` / `ThemeStatusErrorTextColor` 与对应 `ThemeStatusSuccessTextBrush` / `ThemeStatusErrorTextBrush`：浅色 `#1B5E20` / `#9E1C1C`，深色 `#C8E6C9` / `#FFB3AE`。`ProgressWindow.axaml` 里卡片（轻量三档 + 完整档 13 张 + 列表档 8 张）的 **12 处 `ValueBrushKey` / `SubValueBrushKey`** 换到新键；**图标仍走原 `ThemeStatusSuccessBrush` / `ThemeStatusErrorBrush`**（emoji 本身彩色，换色看不出差别，且避免影响别处观感）。
- **配色取值依据（按真实底纹算 WCAG）**：底纹叠在面板色上得到 成功 `#C2D6C3`（浅）/ `#465947`（深）、失败 `#E4C0BE`（浅）/ `#684342`（深）。候选实测 —— 浅色 `#1B5E20` **5.13:1**、`#2E7D32` 3.35:1、`#4CAF50` 1.81:1；浅色失败 `#9E1C1C` **4.77:1**、`#C62828` 3.37:1、`#F44336` 2.21:1；深色成功 `#C8E6C9` **5.6:1**、`#A5D6A7` 4.58:1、`#2E7D32` 1.47:1；深色失败 `#FFB3AE` **4.98:1**、`#FFCDD2` 6.04:1、`#EF9A9A` 3.95:1。四个取值均达到 WCAG AA（正文 4.5:1）。
- **为什么不用 `#1A1A1A`（11.35:1）**：黑白虽然对比度最高，但会把「成功 / 出错」的语义色丢掉；进度窗里这两类数字需要一眼分辨。
- **验证**：`dotnet build --no-incremental` 0 错误（5 个警告全是既有的 `TextBox.Watermark` 过时告警）/ `-Task test -Target ui-tests` ✅ 通过 / `-Task check` 12 项守卫全过。真机四张取证（深色/浅色 × 完整/列表）在 `$env:TEMP\proto-shot\halo\`，对比图 `.omo/tmp/halo-compare.png`（已 gitignore）。
- **踩坑**：①Avalonia 12 无文本描边 API，别去找 `Stroke`；②`DropShadowEffect` 会作用到 emoji 图标上形成一圈脏边，只给数值行才干净；③抓图脚本必须等 `DwmGetWindowAttribute` 拿到的帧宽 > 400 再截，否则抓到 splash（146×28）后 `new Bitmap` 抛「Parameter is not valid.」；④`Theme` 设置只认 `"Light"` / `"Dark"` 大小写，写小写会回落到系统主题。

**2026-11-30（傍晚）** — 进度窗列表档过滤卡 + 已完成计数 + 窄窗卡片度量（批 3 完成）

- **Purpose**：issue #81 的 A/B 项收尾 —— 列表档只显示文件名太单薄，要让用户能「只看出错 / 只看跳过」；同时把「已完成」这个唯一缺数据的计数补齐，否则过滤卡永远显示 0。
- **列表档卡行最终形态**：5 张可点过滤卡（✅已完成 / ⏭跳过 / ❌出错 / 🔄已覆盖 / 🗂全部，全部最右）+ 1px `Rectangle` 竖线 + 3 张只读卡（🔍扫描 / 🗜已压缩 / 📄仅存储）。卡片与完整档严格同尺码（同一个 `StatCard` + 同一套 `Window.Styles` 度量），切档时高度不跳。
- **为什么保留三张只读卡**（用户 m26190「列表要是卡片行只有能点击的过滤作为卡片，信息损失就有点儿多了」）：①「扫描」是列表档最容易丢的信息 —— 扫描期列表还是空的，不给这张卡用户会以为卡死；②「已压缩 / 仅存储」是自适应 ZIP 的两个分类，列表面板本身区分不出来。被丢弃的四项及理由：压缩包（批处理区表头已有「N 个压缩包」）、已处理 / 暂存（列表本身就在显示）、总大小（「全部」卡第三行就是）。
- **过滤实现：投影集合，全量不动**。`_entryItems` 保持播种时的完整集合与顺序，新增 `_entryViewItems` 作为 `ListBox` 的数据源。**不用 `ICollectionView`** —— 反射确认 Avalonia 12.1.2 主包 `Avalonia.Controls.dll` 里没有这个类型；**不在原集合上 `Clear+Add`** —— 会丢滚动位置，且 `_entryIndex` 持有的行引用会与集合脱节；**不用 `IsVisible` 藏行** —— 虚拟化不认，滚动条长度不变。过滤只认 `State`（`Percent` 每帧都变，认它会每帧重算整表）。
- **增删时机**：切卡时 `RebuildEntryView()` 全量重算一次；`UpdateEntryStatus` / `ActivateEntryByName` 里对单行调 `SyncEntryViewRow()`，按播种序 Insert/RemoveAt（`_entryItems.IndexOf` 决定位置），保证投影顺序恒等于原序。
- **「已完成」计数五点改法**：①新增 `_statsCompleted` + `_statsCompletedBytes` + `StatsCompletedCount/Size/Label` ②`AccumulateTerminalBytes` 加 `case Completed` ③`UpdateEntryStatus` 的「只计一次」守卫加 `or Completed` ④**`ActivateEntryByName` 单独补一处累加** —— 它直接写 `previousActive.State = Completed` 不走 `UpdateEntryStatus`，漏掉会让「已完成」永远比真实数少 1（最后一个活跃行停在 Active）⑤`ClearEntryItems()` 里清零。守卫里对 `Completed` 放宽成「0 字节也计条数」，其余三类仍只在 `size > 0` 时累字节（否则第三行从「—」变「0 B」）。
- **空状态**：过滤后一条不剩时，列表区换成「没有匹配的条目」+「显示全部」按钮。放在 `ListPanel`（`Border`）内的共用 `StackPanel` 里与 `ListBox` 二选一显隐 —— `Border` 只能有一个 `Child`，直接并列两个子元素报 `AVLN3000: Unable to find a setter that allows multiple assignments to the property Child ... Decorator`。
- **窄窗（500 宽）卡片度量**：`ProgressWindow.axaml.cs` 加 `NarrowCardsThreshold = 600` 与 `ApplyCardWidthMode()`（`SizeChanged` 触发），只给 `RootGrid` 打 `narrowCards` 类；`Window.Styles` 里对应覆盖 `Button.statCard`（`MinWidth=0` / `Padding=1,0`）与四档字号（标题 9.5 / 数值 12 / 副值 10），**并整行隐藏 `TextBlock.cardIcon`**。尺寸全部在样式里（规则 5），code-behind 只切类名。
- **为什么窄窗必须隐藏图标**：8 列时每张卡只剩约 52px，首版只把图标字号降到 12px，真机仍是「✅ 已处…」被截断（`n500-standard.png` → `zoom-standard.png` 取证）；隐藏图标后「已处理」三字完整，信息量不减、只去掉装饰。
- **真机实测（500 宽）**：标准 502×538（8 张卡一行）、完整 502×564（13 张换行成三行）、列表 502×701（8 张混排一行，竖线在 x=514 处连续 64px）。800 宽标准档 802×508 卡行仍完整。
- **踩坑**：①`Border` 只能有一个 `Child`（`AVLN3000`）②`WrapPanel` 里 `Rectangle VerticalAlignment="Stretch"` 塌成 1×0（按 DesiredSize 排布），竖线必须给固定 `Height` + `VerticalAlignment="Center"` ③守卫「按钮样式选型」禁止 `Dialogs/*.axaml` 里挂 `Classes="ToolbarButton"`（空状态按钮只能裸 `Button`）④`verify-repo.ps1 -Task build` 报「0 错误 / 0 警告，exit 1」时看不到真实错误，得用 `dotnet build --no-incremental` 直看；增量构建还会吞掉 XAML 编译错误。
- **单测**：`ProgressViewModelTests.cs` 新增 10 例（已完成计数 4 / 过滤 5 / `ShowFullCardsPanel` 1）。两例首轮红：`ActivateEntryByName` 是 `private`，测试改用 `SetProgress(new ArchiveProgress { CurrentFile = ... })` 推进；`EntryFilter_DoesNotReactToPercentChanges` 只播种 1 行时 `HasFilteredOutAll` 恰为真，改为播种 2 行。
- **验证**：`-Task build -Target avalonia` 0 错误 / `-Task test -Target ui-tests` ✅ 通过（50.9s）/ `-Task check` 12 项守卫全过 / `-Task i18n` 1570 key 三语一致。

**2026-11-30（下午）** — 进度窗视图五档归并 + 五档全部卡片化 + 独立总进度条删除（批 2 完成）

- **Purpose**：批 2「五档统一」。批 1 只让完整档有底纹，极简/标准/详细三档仍靠独立总进度条；本批把三档也做成卡片行，独立总条彻底删掉，并顺手把「视图切换」与「信息量分级」两套互不相干的单选合并成五档。
- **ProgressDetailLevel 的取法**：`get => FromPair(_contentMode, _infoDensity)`、`set` 展开成一对后通知三处（`DetailLevel` / `ContentMode` / `InfoDensity`）+ `NotifyDisplayProperties()`。**故意保留两维度是内部真身**，因为 68 处既有测试与全部派生属性（`IsSimpleMode` / `IsMediumDensity` …）都读它们；投影写法让老代码路径直接改旧属性也不失步。
- **迁移策略**：`AppSettings.ProgressDetailLevel` 默认 `""`，`ParseDetailLevel(stored, legacyMode, legacyDensity)` 先试新字段、失败再按旧两字段 `FromPair`。旧两字段**继续写**（回滚到旧版本时档位仍读得回来）。4 个被丢弃的组合映射：`Simple+Full → Standard`、`Detailed+Minimal → Detailed`、`List+Minimal/Medium → List`。
- **Row 1 布局纠正**：计划 §2.10 写 `Grid ColumnDefinitions="*,Auto,*"`，真机实现发现星列宽 =(总宽−中列宽)/2 —— 五档实测 470px 把右列压到 150px，而冲突下拉 `MinWidth=132` + 标签约 60px = 195px，于是压进中格、`l0-default.png` 里「列表」与「冲突时:」糊在一起。改 `WrapPanel` + `ItemsAlignment="Center"`：按整行宽度测量，800 宽合计约 680px 仍一行，500 宽时冲突下拉整块折到第二行。另加 `RadioButton.levelRadio`（`Padding=4,0` / `MinHeight=0` / `FontSize=12`），否则五档自身就吃满一行。
- **轻量三档为什么用 `UniformGrid`**：三档卡数 3/8/9 且要求**平分整行**（底纹才读得出一根进度条），`WrapPanel` 会按内容宽堆在左边。`UniformGrid` 跳过 `IsVisible=false` 的子项、不占列位（反编译 `UpdateRowsAndColumns` / `ArrangeOverride` 确认），所以一组 10 张卡 + 不同 `Columns` 就出三种形态。
- **500 宽的真 bug**：`UniformGrid` 按列宽分配、无视 `MinWidth`，但 `Button.statCard` 的 `MinWidth=72` 会把列撑开 —— 8 列 × 72 = 576px > 可用宽，卡片横向溢出、相邻卡文字互相盖住（`n500-standard.png` 第一版可见）。修法 = `Window.Styles` 加 `UniformGrid.liteCards > Button.statCard { MinWidth: 0 }`。
- **扫描态规范**：轻量档第 1 张卡标题变「已发现」、数值变已发现数、副行变已扫描大小，其余四张（已处理/总数量/速度/并行）一律写 `—` —— 此期这些数字没意义，写 0 会被读成「已完成」。
- **底部两块的重构**：`ShowFooterRow => !ShowLiteCards`、`ShowTerminalSummary => HasCompletionStats && !ShowLiteCards`；`ShowFileCountInFooter` / `ShowScanCountInFooter` 用 **`IsListLevel`** 而不是 `!IsFullDensity` —— 完整档有「压缩包」卡、轻量三档整条不显示，只有列表档 8 张卡里没有「压缩包」卡、扫描期也没有「扫描」卡，才需要这处兜底，否则列表档扫描期用户会以为卡死。
- **删掉的成员**：`ShowChannelMetaRow` / `ShowChannelMetaSeparator` / `ShowSpeedMetaSeparator` / `ShowCompletionCompressedMeta` / `ShowLiteCompletionRow` / `ShowFileCountInLabelRow` / `ShowScanCountInLabelRow`（后两个是真删，`IsListLevel` 版本接管）。
- **真机取证方法**：五档各起一个进程（直接改 `%LOCALAPPDATA%\MantisZip\settings.json` 的 `ProgressDetailLevel` 再启动），避免「点单选 → 5 秒自动关闭倒计时」把循环中途的窗口弄没；抓图后恢复 settings 原文。
- **踩坑**：
  - `edit`/`write` 工具的临时目录是 `E:\Users\Admin\AppData\Local\Temp`，`$env:TEMP` 是 `C:\Users\Admin\AppData\Local\Temp`（本仓在 E: 盘）⇒ 脚本必须显式写到 `$env:TEMP` 绝对路径。
  - **按 `Contains('<StackPanel Grid.Column="1"')` 找锚点会误伤批处理行**（那里也有同字符串）⇒ 一次替换把批处理行模板的 `<StackPanel Grid.Column="1" VerticalAlignment="Center">` 改成裸 `<StackPanel`，`AVLN1001` 才暴露。教训：**多行 XAML 改块一律用「行号定位 + List 重建」**，字符串锚点只用于唯一性可证明的单行。
  - here-string 不能与表达式拼接（`$x = $a + @'…'@` 报 `"<"运算符保留供将来使用`），结束符 `'@` 必须顶格。
  - 新加 `TextBlock` 忘了自带 `IsVisible` 会让 `ProgressWindowXamlTests` 的「空串隐藏」断言失败 —— 外层容器可见性管不到子项。
- **验证**：`-Task build -Target avalonia` 0 警告 / `-Task test -Target ui-tests` 全绿（1059 例：1055 通过 / 3 跳过 / 0 失败）/ `-Task check` 12 项守卫全过 / `-Task i18n` 1567 key 三语一致。
- **真机数字**：802 宽下极简 506 / 标准 506 / 详细 443 / 完整 499 / 列表 634 px；500 宽下标准 546（8 张仍一行）、完整 453（13 张换行成三行）。

**2026-11-30** — 进度窗「完整」档卡片行改成底纹进度条（批 1 完成）

- **用户指令（原文）**：m26530「开工吧」→ m26835「继续」。
- **T10 抽卡片控件 `src/MantisZip.UI.Avalonia/Controls/StatCard.cs`（新建，约 330 行）**：`public class StatCard : Button` + 同文件 `StatCardFilter` 枚举（T12 列表档过滤卡预留）。**放弃 XAML `ControlTheme`/`DataTemplate` 改走「构造函数搭视觉树 + 类名驱动样式」** —— 自定义 CLR 命名空间的模板选择器失败模式是运行期「控件完全不可见」，而类名写法（`cardStack` / `cardHead` / `cardIcon` / `cardTitle` / `cardValue` / `cardSub`）在编译期就能验证。`StyleKeyOverride => typeof(Button)`（不是 `typeof(StatCard)`）以便直接继承全局 `Button` 模板与 `App.axaml` 基础样式，规则 4 守卫通过。输入属性 `Icon`/`Title`/`Value`/`SubValue` + 四个 `*BrushKey`；`Resolve(key, emphasisKey, variant, isDash)` 取代原 `DashBrushConverter` 的破折号语义（空串或 `"—"` ⇒ `ThemeTextSecondaryBrush`）。`OnAttachedToVisualTree` 挂 `ActualThemeVariantChanged`、`OnDetachedFromVisualTree` 摘除。
- **卡片区 290 行 → 13 × 11 行**：`ProgressWindow.axaml` 的 10 张逐字复制卡（每块 28-31 行、`MinWidth="80"` 重复 10 次）整块替换成 `<controls:StatCard IsHitTestVisible="False" …/>` 声明，全部外观收进 `Window.Styles` 的 `Button.statCard`（`MinWidth=72` / 半透明边框 / hover / 选中态 / 四档字号 14·10.5·13·11.5）。
- **T3 卡片行 `StackPanel` → `WrapPanel`**：`ItemSpacing="{DynamicResource SpacingXxs}"` + `LineSpacing="{DynamicResource SpacingXs}"`。**纠正计划 §2.4 早先的错误前提**：Avalonia 12 的 `WrapPanel` **有** `ItemSpacing` / `LineSpacing` / `ItemWidth` / `ItemHeight` / `ItemsAlignment`（WPF 才没有），已核对 `Avalonia.Controls.xml`。间距 `SpacingXxs`（2/4/6）+ `MinWidth=72`：9 张卡 648+32=680px，三档紧凑度都稳进可用宽 718px。
- **T1 新建 `src/MantisZip.UI.Avalonia/Converters/ProgressFillBrushConverter.cs`**：`IMultiValueConverter`，入参顺序固定 `[PercentComplete, IsIndeterminate, StatusKind, ThemeVariant?]`。产出 4-stop `LinearGradientBrush`（`[fill@0, fill@stop, Transparent@stop, Transparent@1]`，`StartPoint=(0,0)` / `EndPoint=(1,0)` Relative）。**截断点之后必须显式透明**，否则渐变把实色一路淡到右端，读起来像快完成了。`isIndeterminate` 优先于 `StatusKind`（扫描期 `StatusKind` 可能仍是 `Running`）；`Preparing` 且未置 indeterminate 按不确定态兜底（画 0% 蓝条会像卡死）。`ClampPercent` 先判 `IsNaN`/`IsInfinity` 再 `Math.Clamp` —— **`Math.Clamp` 对 NaN 会原样穿过**，`GradientStop` 拿到非法 offset 会抛。
- **六态配色（2026-11-28 原型定稿，用户「现在这个挺好」）**：进行中 `#2196F3`/`#64B5F6` 35%；不确定 `#FFB300`/`#FFC107` 30%/26%；完成 `#4CAF50`/`#66BB6A` 20%/22%；失败 `#F44336`/`#EF5350` 20%/24%；取消 `#9E9E9E`/`#A0A0A0` 20%/22%；暂停同进行中色 × 0.55 透明度。全部铺满整条（`stop=1`）的只有不确定 / 完成 / 失败 / 取消。
- **T2 底纹挂到 `StatsCardsPanel.Background`**：`MultiBinding` 四个 `<Binding>`，**第四个 `ActualThemeVariant` 用 `RelativeSource="{RelativeSource AncestorType=Window}"`** —— 换肤只替换 `Resources.MergedDictionaries[0]`，百分比与状态都不变，不带主题变量就收不到重算通知，底纹会停在旧主题配色上。原 `Background="{DynamicResource ThemeSurfaceBgBrush}"` 删除（卡片本身透明，底纹才透得出来）。
- **T4a 中间态（有意）**：独立总进度条加 `IsVisible="{Binding IsFullDensity, Converter={StaticResource BoolInvertConverter}}"`，本批只在完整档隐藏 —— 批 2 三档卡片化后才整块删除，避免「条删了但卡片还没来」的空窗。
- **T16 完整档 13 张卡三行同构**：`ProgressViewModel` 新增 11 个属性 —— `StatsArchiveProgress`（"2/3"）/ `StatsArchiveSize` / `StatsBeforeLabel`·`StatsAfterLabel`·`StatsRatioLabel` / `HasStatsCompression` / **`ShowStatsTotalSizeCard`（`!HasStatsCompression &&` 原有条件 —— 「总大小」与「压缩前」同义，同屏必重复，互斥显隐）** / `StatsBeforeSize`·`StatsBeforeCount` / `StatsAfterSize`·`StatsAfterCount` / `StatsRatioValue`（"28%"）/ `StatsRatioDetail`（"41.76 MB→11.76 MB"）+ 两个集中通知方法 `NotifyCompressionStatCards()` / `NotifyArchiveCard()`。新增三张卡 `📥 压缩前` / `📤 压缩后` / `🗜 压缩率`，`#76` 从「替换总大小」退化为「显示 / 隐藏这三张」。**三语 i18n 加 `Progress_Stats_Before` / `_After` / `_Ratio`（1556 key）**。
- **真机查出的两处信息重复（issue #81 B 项，本轮顺带修）**：① 段 2「🗜 压缩 30.01 MB (100%)」与「压缩率」卡三处同数字 ⇒ 新增 `ShowOverallCompressionMeta => HasOverallCompression && !IsFullDensity`；② 段 3「压缩后 30.01 MB」与「压缩后」卡 ⇒ 新增 `ShowCompletionCompressedMeta => !IsFullDensity && !string.IsNullOrEmpty(CompletionCompressedText)`。两个分隔符 `ShowChannelMetaSeparator` / `ShowSpeedMetaSeparator` 同步改用新属性，否则会留下悬空的「·」。
- **真机查出的一个回退（本轮修）**：完成态「已处理」卡第三行从「30 MB」倒退回「0 B」—— 引擎收尾的最后一次上报（整体压缩汇总）只带 `TotalBytes` / `TotalCompressedBytes`，`ProcessedBytes` 是 0，而 `:1569` 无条件覆盖 `StatsProcessedSize`。改为 `if (p.ProcessedBytes > 0)` 才写，与「总大小」卡「只写不清」同一口径。
- **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests` 全绿（新增 `ProgressFillBrushConverterTests.cs` 18 例、`ProgressViewModelTests` 3 例 + 名字清单扩 13 项）；`-Task check` 12 项守卫 `failedCount=0`；`-Task i18n` 1556 key 三语一致。
- **真机取证（10 帧）**：`--compress-quick` 30 MB 目录 → 进度窗启动后约 2.5s 才 `IsWindowVisible`（之前只有 360×108 的 `MantisZipNativeSplash`），窗口类名 `Avalonia-<guid>`、初始 1440×759 → 稳定 802×480 → 完成态 802×595。进行中底纹只铺到 24%（浅蓝），完成态满宽淡绿；13 张卡三行齐备（压缩包 `1/1 / 30 MB`、压缩前 `120 / 30 MB`、压缩后 `120 / 30.01 MB`、压缩率 `100% / 30 MB→30.01 MB`），「总大小」卡已让位，独立总条消失，段 2 只剩「⚡ 平均速度」、段 3 只剩「📦 生成 1 个压缩包 ⚡ 平均速度」。
- **教训**：`ColorComparer` 在 Avalonia 12 不存在 ⇒ 颜色断言只比 RGB，alpha 单独断言（实色 stop 的 alpha 已按档位乘过，如 `#592196F3`）；测试命名空间 `MantisZip.UI.Avalonia.Tests` 会让 `Avalonia.*` 解析成 `MantisZip.UI.Avalonia.*` ⇒ 写 `new global::Avalonia.RelativePoint(...)`；`edit`/`write` 工具的临时目录是 `E:\Users\Admin\AppData\Local\Temp`，而 `$env:TEMP` 是 `C:\Users\Admin\AppData\Local\Temp`，脚本要先 `Copy-Item` 搬过去；**真机取证必须用随机化源目录与输出名**，否则输出包已存在会弹冲突窗口把抓图流程卡住（用户 m27127 提醒）。

**2026-11-30** — 根目录名也能存预设 + 设置页补「插入占位符」按钮

- **起因**（m02088 → m02153）：用户说「我记得这个是可以添加预设的吧？好像设置窗口里这个没有添加预设的组件」。核查发现根目录名一处预设都没有：设置页「默认根目录名」只有标签 + 输入框（**连插入占位符按钮都缺**），压缩设置窗只有输入框 + 插入按钮。用户拍板四点：①做、补全；②压缩对话框与设置页**两处都做**；③下拉首项按库里默认值；④设置页补插入按钮。
- **① 独立预设库**（`src/MantisZip.UI.Avalonia/Models/AppSettings.cs`）：新增 `RootNamePresets`（`List<FileNameTemplatePreset>`）+ `MaxRootNamePresets = 20` + `AddRootNamePreset` / `RemoveRootNamePreset`，语义与文件名模板版完全一致（同名覆盖、上限 20）。**故意不与文件名模板共库**：根名只认 5 个占位符（`{name}` `{parent}` `{date}` `{datetime}` `{archive}`），共用一份库会让用户选到含 `{ext}` / `{seq}` 的模板后当场红框。`FileNameTemplatePreset` 只是 `{ Name, Template }`，复用无需新 JSON 上下文登记。出厂两条由 `Resources/Defaults/settings.json` 与 `CreateBuiltInDefaults()`（内嵌 json 读不出时的兜底）**两路各写一份**：`Parent` = `{parent}`、`Name & Date` = `{name}_{date}` —— 都只用 5 个合法 token。
- **② 设置页重排**（`src/MantisZip.UI.Avalonia/Views/SettingsWindow.axaml`）：原来「四态下拉 + 根名」挤在一个两等分 Grid 里，右半约 294px 塞不下插入按钮 + 预设选择器。改成四态下拉单独一行（`Width="240"` 靠左，与本页其它单选项一致），根名单独一行四列 `Auto,*,Auto,Auto` = 标签 / 输入框 / 插入按钮 / 预设选择器。`PlaceholderInsertButton` 传 `Placeholders="RootName"`（菜单只列 5 个 token），`TargetTextBox` 指向本行输入框。
- **③ 压缩对话框**（`src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml`）：根名内层 Grid 从三列 `Auto,*,Auto` 扩成四列 `Auto,*,Auto,Auto`，第 4 列加同一个 `TemplatePresetPicker`，绑的是 `RootNamePresetOptions` 那套（与上方文件名模板行**不同库、不同预设名框、不同消息槽**，所以互不干扰）。窗口 `MinWidth="900"`、模板行本来就叫到 4 列，空间够，模板输入框先被压。
- **④ ViewModel 两侧**：`SettingsWindowViewModel` 用 `_settings` 直接读写（设置页预设立即持久化，不跟窗口「取消」回滚 —— 它是全应用共享的库数据）；`CompressSettingsViewModel` 用 `AppSettings.Load()` + `Save()`（与 `SaveTemplatePreset` 同款）。两侧都做「名字留在预设名框里」：不留在框里的话「删除」拿不到目标、点了没反应（2026-11-12 修过的同一个坑）。`CompressSettingsViewModel` 的根名预设消息槽与 `RootNameError` 分开 —— 预设超限不代表根名非法，挤进错误槽会把输入框顶成红框；`OnWrapRootChanged` 里顺手清掉预设消息，避免旧提示挂在改过的新值上。
- **⑤ 文案**：新增 `Compress_RootName_PresetHint`（三语），措辞落在「根目录名」上而不是复用文件名模板那句；预设名框水印、存为预设 / 删除按钮的悬停提示复用文件名模板那套 key（同一个控件、同一套动作）。`SettingsWindowViewModel.RootNamePresetHintText` 在 `UpdateLocalizedTexts` 里登记 `OnPropertyChanged`（规则 13）。
- **测试**：`CompressSettingsViewModelRootNameTests` 新增 6 例 —— 选中填值且名字留框、改根名不清预设名、保存落进**根名库**且不串到模板库、删除只删那一条、非加根档保存无动作、超限走独立提示槽且不把根名顶成红框；`AppSettingsDefaultSettingsJsonTests` 新增 `Defaults_CarryFactoryRootNamePresets`（出厂两条可解析、`CompressRootName` = `{parent}`）。两个布局守卫用例改活：`SettingsWindowTemplateInsertTests` 从「3 个插入按钮」改成「4 行各一个、各自指向本行输入框」，并按「同一父 Grid」筛本行的预设选择器（原来按 `Grid.GetColumn == 3` 数全窗，加入第 4 行后数出来是 4 个）；`CompressTemplateRowLayoutTests` 的 `.OfType<TemplatePresetPicker>().Single()` 会因对话框第 2 个 picker 抛「more than one element」，同样改成按父 Grid 筛。这四处**只有物化界面才测得出来**，纯源码断言看不出来。
- **验证**：`-Task i18n` 三语 1565 key 一致（+1）；`-Task build -Target avalonia` 46.3s 0 警告；`-Task test -Target tests` 25.0s 通过（0 警告）；`-Task test -Target ui-tests` 78.7s 通过（0 警告；中途一次 `ProgressWindowXamlTests` 的 test-cleanup 失败，单跑通过、复跑全量也通过，判为无头宿主偶发）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致。

**2026-11-30** — 「智能加根」的默认根名改为 `{parent}`（不再默认回落压缩包文件名）

- **起因**（m01751 → m01815）：用户问「智能加根在多选压缩时默认用的是什么占位符」，结论是**不用占位符** —— 根名留空、回落压缩包主名；只是默认包名模板 `{name:auto}` 在多选时恰好也取公共父目录名，才显得"对得上"。用户拍板三点：①改默认，且单源「始终加根」也一起变；②`{parent}` 渲染不出来时走提示拦下，不做回落包名兜底；③这是 v0.5.8 新功能（`git tag --contains 5f2ed247` 为空），不需要给老用户做迁移。
- **① 出厂默认**：`src/MantisZip.UI.Avalonia/Models/AppSettings.cs` 的 `CompressRootName` 初值从 `""` 改成 `"{parent}"`，同步 `src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json`（新增一行，紧挨 `CompressFileConflictAction`）。两条装载路径一致：内嵌 json 读得到就用它，读不到就回落字段初值。**没有**顺带把 `CompressRootMode` / `ExtractRootMode` / `SmartExtractRootMode` 写进 json —— 它们的 C# 初值本来就是 `Original` / `SmartWrap`，重复写只会让日后改默认值时漏掉一处。
- **② 「留空」的语义没变，只是不再是出厂态**：`ArchiveRootPolicy.ResolveWrapName` 第一分支原样保留 —— 用户主动清空仍然回落压缩包文件名去扩展名（与引入模板前逐字节一致）。区别只在"出厂时输入框里已经有字了"。
- **③ 渲染为空走提示**：出厂的 `{parent}` 含 `{` ⇒ `IsRootNameTemplateActive` 天然为真 ⇒ `ValidateForExecution` 第 ⑦ 步会跑 `ValidateRootNameNow`。两个源都躺在盘符根（`D:\a.txt` + `D:\b.txt`）时 `FileNameTemplate.GetParentName` 返回空串，`TemplateLexing` 判 `EmptyResult`，点「开始压缩」得到一条已本地化的拒绝原因、窗口保持打开。「开始压缩」按钮本身仍可点（`CanExecuteStartCompress` 按设计不看根名错误）—— 拦在确认事务里，用户点下去就知道为什么。
- **④ 文案**：`Compress_RootMode_WrapName_Watermark`、`Settings_Compress_RootName_Hint`、`Compress_RootName_Markdown` 首段三处（三语）都从「留空则用压缩包文件名」改成「默认 `{parent}`（单源取上级目录名，多选取公共父目录名）；留空则用压缩包文件名」；`RELEASE_NOTES.md` v0.5.8 那条根目录条目中英两行同步。`CompressSettingsWindow.axaml` / `SettingsWindow.axaml` 的注释与 `SettingsWindowViewModel` 的属性注释跟着说清"属性初值只是占位，真实值由 LoadFromSettings 取"。
- **测试**：`tests/MantisZip.UI.Avalonia.Tests/CompressSettingsViewModelRootNameTests.cs` 新增 3 例 —— `Constructor_DefaultRootNameIsParentPlaceholder`（出厂装载值就是 `{parent}` 且示例行等于源上级目录名）、`DefaultParentPlaceholder_ResolvesToSharedParentForSeveralSources`（多源取公共父目录名）、`DefaultParentPlaceholder_UnrenderableIsRejectedOnConfirm`（盘符根下的源 ⇒ 示例行报错 + `TryConfirmAsync` 返回 `Rejected` 且原因非空）。既有两个 `ExampleText_EmptyInput*` 用例保留并显式 `vm.WrapRoot = ""`，钉住"主动留空仍回落包名"这条不变式没有被默认值改动带走。
- **验证**：`-Task i18n` 三语 1564 key 一致；`-Task build -Target avalonia` 36.5s 0 警告；`-Task test -Target tests` 26.3s 通过（2 条存量警告）；`-Task test -Target ui-tests` 78.6s 通过（0 警告）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致。本机 `%LOCALAPPDATA%\MantisZip\settings.json` 里已有的 `"CompressRootName": ""` 不会被覆盖 —— 新默认只对全新安装生效。

**2026-11-30** — 根目录名模板的 `{parent}` 在多源时改取公共父目录名

- **起因**（m01545）：用户问「『智能加根』在多选压缩时默认用什么占位符」，一路查到 `RootNameTemplate` —— 多源时 `{name}` 取公共父目录名（`CompressPathPlanner.ResolveAutoName`），而 `{parent}` 恒取 `SourcePaths[0]` 的上级目录名。同一批源只要换个选中顺序，`{parent}` 就给出不同根名，`{name}` 却稳定 —— 两个占位符在同一批里指向两个不同方向。用户拍板：`{parent}` 也对齐。
- **① Core**（`src/MantisZip.Core/Utils/RootNameTemplate.cs`）：`parent` 分支从内联三元改为 `ResolveParentName(ctx)`；新增 `ResolveSharedParentName(ctx)`（`Count > 1 ? CompressPathPlanner.ResolveAutoName(...) : null`）供 `{name}` 与 `{parent}` 共用，避免「两个占位符各写一份公共父目录算法，迟早又对不上」。回落链：`{parent}` = 公共父目录名 ?? `FileNameTemplate.GetParentName(首源)`（跨盘 / 盘符根 / 取不到公共父目录时与旧行为逐字节一致，老模板不会静默变样）；`{name}` 的回落仍是 `GetPrimaryName(首源)`。
- **② 插入占位符菜单**（`src/MantisZip.UI.Avalonia/Controls/PlaceholderInsertButton.cs`）：`DescribeToken` 从 `static` 改成实例方法（要读 `Placeholders`），`{parent}` 按集合选文案 —— 根名框用 `Compress_RootName_Token_Parent`、文件名模板用 `Compress_FileNameTemplate_Token_Parent`。原因是两套集合口径不同：包名一个包只对应一个源（`{parent}` 恒首源），根名一批多源共用一个（`{parent}` 取公共父目录）。共用一条文案会让其中一边说谎。
- **③ 帮助文案**：`Compress_RootName_Markdown` 的 `{parent}` 行改成「单源取源的上级目录名；多源取公共父目录名（取不到退回首源的上级目录名）」（三语同步）；`Compress_FileNameTemplate_Markdown` 的 `{parent}` 行**不动** —— 它描述的是包名模板，语义确实还是首源。同时把 `RootNameTemplateContext` 类头那句「多源时 `{name}` 取公共父目录名」扩成「`{name}` 与 `{parent}` 都取」。
- **测试**：`tests/MantisZip.Tests/Utils/RootNameTemplateTests.cs` 新增 6 例 —— 同目录两文件 → 目录名、跨子目录 → 共同祖先名、跨盘 → 回落首源上级、`D:\` 盘符根两文件 → 回落失败（`EmptyResult`）、以及 `NameAndParent_AgreeOnDirectionForSameBatch`（同一批源换顺序，两个占位符都不许变）。既有 `Parent_IsSourceParentFolderName` / `Parent_OfDriveRoot_IsEmptyAndRejected` 原样保留，钉住单源与盘符根两条不变式。
- **验证**：`-Task i18n` 三语 1564 key 一致（+1）；`-Task build -Target core` / `-Target avalonia` 0 警告；`-Task test -Target tests` 通过（2 条存量警告）；`-Task test -Target ui-tests` 通过（33 条存量警告）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致、三语 1564 key。

**2026-11-28（下午）** — 计划：进度窗卡片行按批次拆解（形态零变更，等待排期）

- **用户指令（原文）**：m26456「执行的话大概要多久？如果用subagents执行，会不会快一些？」→ m26471「按批次做，先把计划修正，然后再等待排期。」
- **为什么改计划而不是开工**：用户要先看清楚「按批次做」意味着什么。本轮**只改计划文件与 `docs/PLAN.md`，不动 `src/`**（用户明确「然后把计划修正，然后再等待排期」）。
- **三批 + 收尾**：批 1 完整档视觉改造（T10 抽模板 → T16 三行分母 → T5 紧凑化 → T3 WrapPanel → T1 转换器 → T2 底纹绑定含 T4a 临时隐藏总条 → T8a 单测）10-12h；批 2 五档统一（T6 视图枚举 → T14 冲突搬家 → T15 轻量档卡片 → T7 底部行 → T4 删独立条 → T8b 迁移单测）11-13h；批 3 列表过滤与窄窗（T11 已完成计数 → T12 混排过滤 → T13 空状态 → T17 窄窗平分 → T18 单测）13-15h；收尾 T9 真机全量取证 2-3h。
- **每批的五道门禁**（缺一项不进下一批）：`-Task build -Target avalonia` 0 警告 / `-Task test -Target ui-tests` 全绿 / 真机目视本批涉及档位 / `-Task check` + 规则 3 文档 / 独立提交。
- **批内顺序硬约束三条**：批 1 的 **T10 必须第一个**（T16/T5/T3 都在它抽出的模板上改，先改再抽要在 10-13 处相同代码里改两遍）；批 2 的 **T15 必须早于 T7 和 T4**（三档没卡片就删总条 = 把这三档的进度显示彻底抹掉）；批 3 的 **T11 必须早于 T12**（「已完成」是五张可点卡里唯一缺数据的，不先补计数那张卡永远显示 0）。
- **批 1 的中间态是有意的**：这一批结束时完整档有底纹、其他三档仍是独立总条（T4a 只对完整档隐藏）。批 2 才把三档卡片化与删条一起做，避免「条删了但卡片还没来」的空窗。若中间态要给人看，先只交付批 1+批 2。
- **分批的结构性理由**：18 个任务按「改哪个文件」统计 —— `ProgressWindow.axaml`（1441 行）被 **13 个任务**碰，`ProgressViewModel.cs`（2762 行）被 **5 个**碰，只有 T1/T8/T9/T18 四个是独立新文件。而且不是「同文件不同地方」：卡片区 `711-1002` 这 **290 行里挤了 T2/T3/T5/T10/T16/T15 六个任务**；顶部 `296-698` 挤了 T6 与 T14。现有卡片是 **10 张逐字复制、每块 28-31 行、共约 290 行、`MinWidth="80"` 重复 10 次**，不先抽模板就改尺寸/补行要改 10 遍以上。
- **subagent 加速结论（用户问的第二件事）**：真正不撞文件的只有 T1 / T8a·T8b / T18 / T9，合计 **5h = 全部工时的 18%**。subagent 与本 session 共享同一文件系统（直接写盘，不是 git merge），两个 agent 同时改 `ProgressWindow.axaml` 后写的会静默覆盖先写的且不报冲突。按文件分 ❌（14 个任务抢同一个 axaml）、按行段分 ❌（卡片区 290 行里 6 个重叠）、只把 T1+T8a+T18 丢出去 ✅（省约 3h = 10%）。指望把 28h 压到 10h 不现实，压到 20h 左右比较可信。
- **两个工时口径**：码时 24-31h 不变（任务与工时都没动，只改组织方式）；**按批次实际工期 36-43h**（三次真机目视 + 三次文档 + 三次提交，约 +10~20%）。`docs/PLAN.md` 阶段标题从「约 50-69h」改为「约 50-69h 码时 / 约 62-81h 实际」，表格行工时列同样双写。
- **T8 按批次拆成两半**：T8a（批 1，转换器六态配色 / 0% 与 100% 边界 / `IsIndeterminate` 优先于 `StatusKind`）1h + T8b（批 2，五档与两个旧 `AppSettings` 字段的 **8 个组合映射全覆盖**）0.75h。合计比原 T8 的 1.25h 多 0.5h，因为迁移映射单独成测、8 个组合要逐个写。
- **补回一个被误删的章节**：`progress-stats-card-fill.md` 的 **§2.10「『冲突时:』下拉从信息区首行搬到视图切换行」**（约 35 行，含三个候选位置对比表、`*,Auto,*` 等分三列的原因与 60px 偏差、500 宽 402/468 实测、展开方向约定、保留行为四条）在第四轮重写时丢了，而 **T14 / §2.7 档位表 / §七第 17 条 / §八第三轮决策记录 / 模型 §2.7 共 5 处引用它**，缺了会变成悬空引用。本轮补回并在节末注明「曾被误删」。
- **计划文件变更**：`progress-stats-card-fill.md` 664 → **830 行**。新增 §3.0 批次总览（含每批前置依赖）/ §3.1–3.3 三张批次任务表（任务、落点、码时、批内顺序硬约束、中间态说明、验收条目）/ §3.4「为什么分批、为什么不一次性做完」（文件冲突统计表 + Bug 定位成本 + 分批代价）/ §3.5「关于用 subagent 并行加速」（三种分法可行性表）/ §3.6 按批次工时分解（12 行）+ 演进时间线第五轮 + §九 批次进度表（四行全 ⏸ 等待排期）。§五范围外 +1 条（一次做完整个计划）、§六风险 +4 条（批 1 中间态两套 UI / 批 2 迁移没做旧值反推 / 批 3 漏 `ActivateEntryByName` / 真机目视成本被低估）、§七已定 +3 条（第 17–19：是否分批 / 要不要 subagent / 工时口径）、§八决策记录 +4 条（第五轮，每条带用户原话）。
- **`docs/PLAN.md` 变更**：`:128` 阶段标题工时双写；新增「**2026-11-28 五次追加（按批次拆解，形态零变更）**」引用块（三批任务链 + 两个实际工时 + 文件冲突理由 + subagent 覆盖率 3/18）；`:145` 表格行工时列改「24-31h（码时）/ 36-43h（按批次实际）」、说明末尾补第 ⑧ 条；`:149` 验收口径补「进度窗这一项分三批交付，每批各自过五道门禁后才进下一批」。
- **验证**：`-Task check` 全绿（version 六处 `0.5.9` / i18n `1553` key / guards `12` 条 `failedCount=0`）；计划 **30 个表格块列数全一致**、`BOM=False` / `loneLF=0` / `loneCR=0` / 代码围栏 20 个成对；**交叉引用完整性检查 14 项全过**（§2.1–§2.12 与 §3.4–§3.6 每个都有 1 处定义 + 至少 1 处引用，无悬空）；T1–T18 全部落在某一批的任务表里（T8 拆成 T8a/T8b）。

**2026-11-28** — 计划：进度窗卡片行形态定稿（底纹扩到五档 / 轻量档卡片化 / 完整档三行分母 / 列表档混排 / 500 宽平分）

- **用户指令（原文）**：m25944「我还是觉得只铺卡片行好些，不过我刚刚有个想法讨论一下，你说对于没有卡片的"标准"和"精简"等，也放卡片，把"已处理 742 总大小 41.76 MB"那些信息放到卡片里，也统一成底纹进度条，这样视觉上是不是更统一？」→ m26032「你把百分比，已用时间，剩余时间那些也做成卡片放进去吧？」→ m26099「2,我希望能带分母都带分母，因为反正也是三行，跟列表一致，分母表示文件大小，分子表示文件数量」→ m26105「标准和详细我觉得加上一个"总数量"好像好些，正好跟"总大小"对应了」→ m26190「还是独立卡，每张卡两行好。但是新问题，列表要是卡片行只有能点击的过滤作为卡片，信息损失就有点儿多了啊」→ m26330「我觉得挺好，先更新计划吧」。ask_user_question 答复：「要竖线（推荐）」+ 500 宽「卡片宽度变窄行不行？」。
- **形态定稿：底纹从「完整档的装饰」变成这个窗口唯一的进度载体**。前三轮的方案（完整档有底纹、其他三档保留独立总条）被推翻 —— 五档都有卡片行后，独立总条在任何一档都没有存在意义，整块删除。`IsIndeterminate` 状态位**保留**（还要喂底纹转换器入参），删的是看得见的那根条。
- **五档卡片数**：极简 **3**（进度 / 已用 / 剩余）、标准 **8**（+ 已处理 742 / 总数量 1,248 / 总大小 41.76 MB / 速度 / 并行）、详细 **9**（并行换跳过 / 出错）、完整 **13**（三行）、列表 **8**（5 可点 + 竖线 + 3 只读）。窗口高度：轻量三档 **2 行**（视图行 + 卡片行；底部合并行整条隐藏）、完整 / 列表 **3 行**（+ 底部合并行）。原型实测 729 / 729 / 811 / 866 / 868px。
- **轻量档卡片必须弹性平分**：若沿用完整档定宽 72px，3-9 张卡会缩在左边一小截，**底纹也跟着只盖一小截**，读不出「一根进度条」。
- **扫描态规范**「扫描 / 准备期无意义的值一律写 `—`」：轻量档第一张卡变身「已发现 1,248 / 12.4 GB」，同行「已处理 / 总数量 / 速度 / 并行」四项写 `—`，否则会被误读成「已经处理完了」。
- **完整档三行分母**（13 张）：扫描 `1,248 / 12.4 GB`、压缩包 `2/3 / 11.76 MB`、已处理 `742 / 41.76 MB`、暂存 `128 / 3.2 GB`、已压缩 `318 / 8.9 MB`、仅存储 `410 / 32.8 MB`、跳过 `3 / 626 KB`、出错 `1 / 1.2 GB`、已覆盖 `1 / 860 KB`、总大小 `41.76 MB / 1,248 个`、压缩前 `41.76 MB / 1,248 个`、压缩后 `11.76 MB / 1,248 个`、压缩率 `28% / 41.76→11.76`。新增「压缩前」卡让 `#76` 从「替换总大小」退化为「显示 / 隐藏这三张」。
- **13 张卡必然折行**：8 张 604px / 9 张 680px（余 38px）/ 10 张 756px / **13 张 984px** vs 可用 718px。压到 52px 又会让「41.76 MB」截断 ⇒ **接受完整档折行**，底纹按整块高度铺不按行铺。
- **列表档混排一行**：`已完成 / 跳过 / 出错 / 已覆盖 / 全部 ⎮ 扫描 / 已压缩 / 仅存储`，宽度 613px < 718px，**高度与只放 5 张卡完全一样**（868px）。被丢弃的四项及理由：压缩包 2/3（批处理表头已有「3 个压缩包」）、已处理 742 / 暂存 128（列表本身在显示）、总大小（「全部」卡第三行）。留「扫描」是因为列表档最容易丢的恰恰是扫描计数（扫描期列表还空着，没有任何卡片显示「已发现」，用户会以为卡死）。
- **纠正一个写错的前提**：计划 §2.4 原写「`WrapPanel` 没有 `Spacing` 属性（Avalonia 与 WPF 都没有），间距要落到子项 `Margin` 上」——**错的**。读项目实际依赖 `C:\Users\Admin\.nuget\packages\avalonia\12.1.2\lib\net10.0\Avalonia.Controls.xml` 确认 `WrapPanel` 有 `ItemSpacing` / `LineSpacing` / `ItemWidth` / `ItemHeight` / `ItemsAlignment` 五个属性（WPF 没有前四个）。间距直接 `{DynamicResource SpacingXxs}`，原「`Window.Styles` + 子项 `Margin`」两套方案作废。间距档位账：可用宽 718px（800 窗口 − `RootGrid` 16×2 − 信息区边框 2 − `SpacingSmThk` 12×2 − `StatsCardsPanel` `SpacingSmThk` 12×2），`SpacingXxs`（2/4/6）时 9 张卡 = 664 / 680 / 696px 全不换行；`SpacingXs` 则 Loose 档 744px 会爆。
- **500 宽改为平分**：72px 定宽时 8 张卡 604px > 可用 468px ⇒ 折两行且第二行压在边线上。改成 `flex:1 1 0; min-width:0` 平分后每张约 54px，**仍是一行且数值完整**（「41.76 MB」8 字符在 9.5px 字号下放得下），代价是标题 10.5→9.5 / 数值 13→12 / 副行 11→9.5 与 `padding` 4→2。
- **计划同步**：`progress-stats-card-fill.md` 374 → **664 行** —— 新增 §2.11（轻量档卡片 3/8/9）、§2.12（完整档三行分母 + 折行评估）、TL;DR 与「计划演进」四轮表、§2.2 配色表按原型实测改档（进行中 35% / 不确定 30%·深色 26% / 完成失败取消 20% / 暂停同色 `.55`）、§2.5 改「彻底删除」、§2.6 改「搬进卡片」、§2.8 高度账改「2 / 3 行」、§2.9 改混排、§三 T1–T18、§四验收 22 条分 A–E 五组、§六风险表统一 4 列新增 5 条、§七 16 条已定 + 2 条仍待定、§八 补第四轮 8 条决策记录。工时 17.5-21.5h → **24-31h**。
- **`docs/PLAN.md`**：v0.5.9 阶段标题工时 43.5-59.5h → **约 50-69h**；新增「2026-11-28 四次追加（形态定稿）」引用块；表格行说明与工时 `17.5-21.5h` → `24-31h` 并重写正文七条；验收口径补「五档都只有卡片行底纹这一根进度 / 轻量三档 3-8-9 张卡 2 行 / 完整 13 张三行 / 列表 8 张混排 / 500 宽平分不折行」。
- **HTML 原型**：`progress-window-full.html` 800 → **1543 行**（`<html>` 11 个 `data-*`、控制条 10 组、列表档四形态可切、轻量档开关、500 宽平分样式）；`progress-filter-cards.html` 533 → **660 行**（底纹层 `.fill` + 六态 CSS + `data-state` 7 按钮 + 进度滑块）。全部经无头 Edge 渲染 + 像素取样取证（浅色进行中 `#9EC6E7`、深色 `#3B576E`、preparing 整行淡黄）。
- **踩坑**：①`powershell` 的 `Rep()` 批量替换脚本里，一次跨多节的批量 `Replace` 会误伤同构表格（一次「4 列 → 3 列」的自动修表把 74 行、含 20 多张无关表格全部改成错误格式）⇒ **自动修表脚本必须按「相邻块 + 表头列数」分区判断**，不能全局按列数改；②`edit` 工具抹掉 BOM，本文件在 HEAD 里无 BOM ⇒ `UTF8Encoding($false)`；③覆盖 `progress-stats-card-fill.md` 前先 `git checkout --` 回到 372 行再逐段重放补丁，比在 664 行上叠加更可控。
- **验证**：`-Task check` ok=True（version 六处 `0.5.9` / i18n `1553` key / guards 12 条 `failedCount=0`）；`progress-stats-card-fill.md` 664 行、23 个表格块列数全部一致、`bom=False` / `loneLF=0` / `loneCR=0`、代码围栏 18 个成对。

**2026-11-28** — 计划立项定稿：CLI 无人值守健壮性（挂死修复 + 真实退出码，P0 12-16h）
  - **触发**：源自 2026-11-22 的「CLI 要不要拆独立 exe」调研。实测发现与分发形态无关的两条行为缺陷：`--extract-here` 遇到损坏包 / 截断包 / 加密包无密码 / 同名冲突四种情形**永久挂起**（>12s 强杀）；40 处 `AppShutdown.Request` 零处传非零码 ⇒ 脚本侧无法区分成功与失败。
  - **计划文档**：[cli-unattended-robustness.md](.omo/plans/未开始/cli-unattended-robustness.md)（2026-11-22 立项，11-27 按 HEAD 现状重写，11-28 按探针实测修正判定代码）。`docs/PLAN.md` 的 v0.5.9 阶段首行同步（工时 8-12h → 12-16h，阶段合计 17-24h → 19-26h）。
  - **判定方式定案（2026-11-27，用户选定「只做 B、不加设置项」）**：无人值守 = **父控制台自动判定 + `--unattended` / `--interactive` 显式覆盖**，不加 `AppSettings` 属性、不动设置页、不改注册表命令行。**关键动机**：右键菜单的 `--extract-here` / `--extract-smart` 走的正是这批 CLI 路径，若把「CLI 路径」直接等同于「无人值守」，会把用户本可用的冲突框 / 密码框 / UAC 提权框一并关掉——原挂死「因为它在等人」，人不在才是缺陷。不改注册表意味着老用户无需重装菜单（也不需要一个 `MenuSchema` 版本标记 + 启动自愈）。
  - **探针实测（推翻计划初稿的判定代码）**：临时 WinExe 探针（`%TEMP%` 下一次性工程，未入库）在两种宿主下测三个 P/Invoke。有父控制台（pwsh 调用）：`GetConsoleWindow=0`、未 attach 时 `GetConsoleProcessList=0`、`AttachConsole(ATTACH_PARENT_PROCESS)=1`、attach 后 `count=3`。无控制台（GUI 父进程 `UseShellExecute=false` 拉起，模拟 Explorer 右键）：`AttachConsole` 返回 **0 / err=6（`ERROR_INVALID_HANDLE`）**。**结论**：`GetConsoleProcessList` 在 WinExe 下不先 attach 恒为 0，初稿「先看 `GetConsoleWindow` 再数进程」的写法会把所有宿主判成交互（判定恒假、功能全不生效）；必须改成先 `AttachConsole` 成功再数 `count > 1`，随后 `FreeConsole()` 脱开。
  - **按代码现状修正的四处计划缺陷**：① 冲突注入点不是 `CreateExtractOptions` 的第一个参数（有 `livePolicy` 时被完全忽略），而是 `SetConflictPolicyControl(flow, initialCode)` 的初始值；② 不用 `PasswordService.HasEncryptedEntries` 预检（异常与未知引擎时保守 `return true`，会把损坏包误判成缺密码），改用 `PasswordRetryLoop` 的 `promptPassword: ` 注入让引擎报错自己决定语义；③ CLI 两条叶子直连 `engine.ExtractAsync` 绕过 v0.5.8 新增的 `ExtractOutcomeTracker`，「一条都没写出来」仍算成功，必须补接；④ 「五条执行链返回值改 `int`」是白工（调用多为 fire-and-forget），只改 `TryExtractArchiveAsync` / `TryExtractSmartAsync`（`Task<int?>`，`null` = 已提权重启）与 `RunCliExtractWithProgressAsync`（`Task<int>`）。
  - **顺带的核实产出**：Avalonia 12.1.2 里 `ClassicDesktopStyleApplicationLifetime` **没有** `ExitCode` 属性（`Shutdown(int)` 只在 `IControlledApplicationLifetime` 上，`StartWithClassicDesktopLifetime` 返回 `void`）⇒ 退出码唯一通道是 `desktop.Shutdown(exitCode)`，不需要 `Environment.Exit`；`Program.cs` 仍要改，但只改「摘宿主开关」一处（必须在 `ShouldShowSplash` 之前），且 `App.axaml.cs` 因自己重读 `Environment.GetCommandLineArgs()` 必须同样过滤一次，否则 `--unattended` 会落到 `switch` 的 `default` 分支直接开 GUI。
  - **验证**：`pwsh -File scripts\verify-repo.ps1 -Task check` 全绿（版本 0.5.8 六处一致、三语 1563 key、12 项守卫）。本类改动不含产品代码，未跑构建与测试。

**2026-11-28** — 根目录四态审查第四批：加根判定收成一处 + 「能剥」判定与执行侧同源

- **起因**：用户接着第三批说「都做掉吧」，把剩余清单里最后两项（E「根名随载荷走不裁剪」、G「空包/纯目录包的判定三处口径不一致」）一并收掉。
- **① 加根判定三处各写一遍**：根名输入框是否显示（`CompressSettingsViewModel.IsWrapRootVisible`）、根名要不要随载荷走（`CompressSession.BuildRequest`）、执行侧要不要解析根名，原本是三段手抄的 `RootMode == SmartWrap || RootMode == AlwaysWrap`（其中一处还写的是 `is RootDirectoryMode.SmartWrap or AlwaysWrap`）。收成 `ArchiveRootPolicy.IsWrapMode(mode)`（`src/MantisZip.Core/Utils/ArchiveRootPolicy.cs`），三处全部改调它。**为什么现在必须收**：`CompressSession` 第 317 行原本无条件写 `WrapRoot = settings.WrapRoot` —— GUI 侧快照已经按 `IsWrapActive` 裁过，但 CLI 与测试直接构造载荷时「原样档带着上一轮留下的根名」会原封不动进引擎。改成 `IsWrapMode(...) ? settings.WrapRoot : null` 后，这条缺口在契约层就不可能发生，而不是靠每个调用方自觉。
- **② 「能不能剥」比「有没有唯一根」严一档**：`ArchiveStructureAnalyzer.HasSingleRootDirectory` 对**空包**与**只有目录条目**的包都回答 `true`（结构上确实没有散落文件），但 `GetSingleRootDirectory` 在这两种情况下取不到名字，剥根无从执行 —— 于是 `ExtractRootPlan.Resolve`（UI 执行侧）与 `ExtractSettingsViewModel.CanStripRoot`（对话框下拉）各自抄了一份 `entries is { Count: > 0 } && HasSingleRootDirectory(entries)`。新增 `HasStrippableRoot(items)`（`=> items is { Count: > 0 } && GetSingleRootDirectory(items) != null`）后两处都改调它：`Resolve` 里 `HasSingleRootDirectory` 只喂 `ArchiveRootPolicy.Resolve` 的结构判定，剩下的「剥了却没名字」分支退化成纯兜底。行为变化只有一处 —— 纯目录包/空包不再把「智能去根」摆进下拉（此前是能选、跑起来什么都不做）。
- **③ 提示文案随之改写**：`Extract_RootMode_Hint_StripUnavailable` 三语从「没有唯一顶层目录（条目散在顶层或分布在多个目录）」改成「没有可剥的顶层目录（空包、只有目录条目，或条目散在顶层/多个目录）」——旧文案对新出现的两个不可用原因说不通。
- **测试**：`tests/MantisZip.Tests/Engines/SmartExtractTests.cs` 新增 5 例 `HasStrippableRoot`（单根 true；空包 / null / 纯目录 / 散装 / 多根 false，其中纯目录那例同时断言 `HasSingleRootDirectory` 仍为 true，把两者的分歧点钉住）；`tests/MantisZip.Tests/Utils/ArchiveRootPolicyTests.cs` 新增 `IsWrapMode` 的 5 例 `Theory`（含越界值 `(RootDirectoryMode)99`）；`tests/MantisZip.UI.Avalonia.Tests/CompressSessionWrapRootTrimTests.cs`（新文件，4 例）通过注入的 `compressAsync` 端口捕获执行器递给引擎的请求，逐档断言根名是否被裁剪；`tests/MantisZip.UI.Avalonia.Tests/ExtractSettingsViewModelTests.cs` 新增 4 例（单根可见、纯目录隐藏、散装隐藏、从智能去根回落原样）。
- **验证**：`-Task build -Target core` / `-Target avalonia` 0 警告；`-Task test -Target tests` 通过（2 条存量警告）；`-Task test -Target ui-tests` 通过（33 条存量警告）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致、三语 1563 key。

**2026-11-28** — 根目录四态审查第三批：追加路径接上四态 + 分卷包根名归卷 + 清掉三处死代码

- **起因**：承接同日审查（见下一条），用户从剩余清单里勾了「追加到已有包不吃四态」「分卷包加根名带格式名」「清理死代码」三项。
- **① 追加到已有包不读四态**（`src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs`、`src/MantisZip.Core/Engines/SevenZipEngine.cs`）：新建压缩包时 `FileScanner` / 7z 的 `CompressFileDictionary` 都按 `CompressRootMode` 改写条目名，而 `AddToArchiveAsync` 两条实现都只写 `Path.Combine(目录名, 相对路径)`，完全没看 `CompressRootMode` / `CompressWrapRoot`。用户选「智能去根」而冲突策略恰好是「追加」时，包内层级与预览树不一致（`CompressService.CompressSingleAsync` / `CompressSeparateAsync` 的 `isAdd` 分支直达引擎）。修法不是各补一段判定，而是把判定本身收成 `ArchiveRootPolicy.ResolveSourceRoots(mode, sourcePaths, wrapRootTemplate, archivePath, timestamp)` —— 一次给出「要剥的根段 + 要加的根段」，`FileScanner`（ZIP/TAR.GZ）、7z 新建、两处追加四个消费点全部改调它。默认 `Original` 时返回 `(null, null)`，条目名与引入本功能前逐字节一致。
- **② 分卷包根名带格式名**（`src/MantisZip.Core/Utils/ArchiveRootPolicy.cs`）：`GetWrapName` 走 `ArchivePath.GetFileNameWithoutExtension`，对 `pack.7z.001` 会算出 `pack.7z`，用户在目标目录里看到一层带格式名的目录。新增 `GetArchiveBaseName` 先用 `ArchiveVolumeSet.TryGetVolumeBase` 归到基卷（`pack.7z.001` / `pack.zip.001` / `pack.part2.rar` / `pack.r01` → `pack`），`GetWrapName` 与 `ResolveWrapName` 里 `{archive}` 的取值、模板失败回落值都改走它。
- **③ 死代码**：`src/MantisZip.Core/Utils/EntryOutputPath.cs` 的 `IsDropped`（用 `Path.GetTempPath()` 当 destinationPath 做副作用式判空）、`EffectiveStripRoot`、`EffectiveAddRoot` 与 `src/MantisZip.Core/Abstractions/ArchiveEngine.cs` 的 `ArchiveOptions.CompressStripRoot` 全仓零调用者（计划口径是「同一份判定只有一处」，留着等于给下一个人两种选法）。删除时连 `EntryOutputPath.cs` 里已经用不到的 `using System;` / `using System.IO;` 一并清掉。
- **测试**：新增 `tests/MantisZip.Tests/Services/AddToArchiveRootModeTests.cs`（6 例，真压包再读回条目名）—— ZIP 的 Original / SmartStrip / AlwaysWrap、`entryBasePath` 与加根叠序（`docs/wrap/7zip/...`）、7z 的 SmartStrip、以及「追加时根名回落必须用真实包名而不是字面量 archive」；`tests/MantisZip.Tests/Utils/ArchiveRootPolicyTests.cs` 补 6 例分卷归卷（`Theory` 覆盖四种卷名）+ `GetArchiveBaseName` 空输入 + 4 例 `ResolveSourceRoots`。
- **验证**：`-Task build -Target core` / `-Target avalonia` 0 警告；`-Task test -Target tests` 通过（2 条存量警告）；`-Task test -Target ui-tests` 通过（33 条存量警告）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致、三语 1563 key。

**2026-11-28** — 根目录四态计划审查后修两处：压缩播种 Key 的时间戳同源 + 解压复用确认时冻结的条目

- **起因**（m00001）：用户「你看看这项目，刚刚完成了 `.omo/plans/已完成/compress-extract-root-mode.md` 这个计划，你看看有没有什么问题，然后跟我讨论」。全量审查后按严重度列了清单，用户拍板本轮只修两项，其余先不动。
- **① 压缩端播种 Key 与引擎上报不同源**（`src/MantisZip.UI.Avalonia/Services/CompressFlow.cs` 的 `SeedEntryItemsAsync`）：`SourceEntryEnumerator.Enumerate(...)` 的实参只传到第 6 个 `archivePath`，第 7 个 `wrapTimestamp` 一直是缺省 ⇒ `ArchiveRootPolicy.ResolveWrapName` 里 `timestamp ?? DateTime.Now` 另取当前时间；而载荷里的 `TemplateTimestamp` 是对话框打开时冻结的批级时间戳（`CompressSettingsViewModel._templateTimestamp`）。根名含 `{date}` / `{datetime}` 且跨午夜时，播种 Key 与引擎上报的条目名差一天/一秒。注意症状不是「卡在 Pending 不动」而是**多出一行永远 Pending 的幽灵行** —— `ProgressViewModel.UpdateEntryStatus` 按 `ArchivePath.Normalize(entryKey)` 查不到时会 upsert 新建行。修法：补传 `request.TemplateTimestamp`。
- **② 解压执行段重复列包**：三条执行链（整包 / 过滤 / 选中条目）都先走 `ExtractRootPlan.ResolveAsync` 自行 `ListEntriesAsync` 判「包是否确有唯一根」，随后列表播种又会再列一次；对 TAR/GZ 这类 `ListEntriesAsync` 是全流扫描的格式，一次判定≈再解压一遍。修法：确认事务把**预览用的那份条目**冻结进载荷 —— `ExtractSettings.KnownEntries`（`压缩包路径 → 条目`，OrdinalIgnoreCase 浅拷贝）+ `GetKnownEntries(archivePath)`；`ExtractRootPlan.ResolveAsync` 加末位可选参 `knownEntries`，非空直接走纯函数 `Resolve`；`ExtractFlow.ExtractAsync`、`ExtractSession` 三条分支全部透传；`ExtractFlow.TrySeedEntryItemsInBackground` 同期改成「已持有条目就纯内存建行」，保留 5000 行阈值与过滤语义。
- **载荷边界为什么没破**：`ExtractSettings` 类注释原本写死「解析结果是包内容的函数，不该进载荷」。这次进载荷的是**解析输入**（用户确认那一刻看到的整包条目），不是解析结论 —— 结论可以随时从同一份输入重算；两条注释都已改写说明这个区别。
- **踩到的守卫坑**：`ExtractParallelDegreeWiringTests.ExtractSeam_CarriesParallelOverrideIntoSession` 会先把源码 `\s+` 压成单空格再配对圆括号，所以实参表里写行内 `//` 注释会被压成一行、一路吞到文件尾，报「未找到与下标 xxx 处的 '(' 配对的 ')'」。修法：注释挪到实参表上方，并在调用点补一句「实参表里别写行内注释」的注记。
- **测试**：`tests/MantisZip.Tests/Services/SourceEntryEnumeratorTests.cs` 新增 `Enumerate_WrapTimestamp_IsUsedForRootNameTemplate`（`AlwaysWrap` + `wrapRoot: "pack_{date}"` + `wrapTimestamp: 2001-02-03` → Key 必须是 `pack_2001-02-03/ts/a.txt`；首版按 `pack_2001-02-03/a.txt` 写，实际目录源先带自己的目录名，已按引擎 `BuildSourceRelativeKey` 的同序修正）；`tests/MantisZip.UI.Avalonia.Tests/ExtractSettingsSeamTests.cs` 新增 `ConfirmTransaction_FreezesKnownEntries`（走过的包能取回条目、没走过的包必须 null，否则会拿别人的结构判根），并在既有 `ConfirmTransaction_CarriesEveryExecutionSetting` 补 `Assert.Null(settings.KnownEntries)` 与 `Assert.Null(settings.GetKnownEntries(...))`。
- **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target tests` 通过（1437 例，2 条存量警告）；`-Task test -Target ui-tests` 通过（1066 例）；`-Task guards` 12 项全绿；`-Task check` 版本 0.5.8 六处一致、三语 1563 key。
- **顺手清掉**：两份早前导出的上下文转储 `.omo/tmp-b6.txt` / `.omo/tmp-b7.txt`（工具输出原文，未跟踪）。

**2026-11-27** — 计划：进度窗「完整」档改统计卡行底纹 + 状态面板 7 行压到 3 行 + 列表档可点统计卡做过滤（issue #81）

- **用户指令**：m24023「你再看看 #81 ，跟我讨论一下」→ m24137「"完整"档底下的进度条，我想改成统计卡行的底纹进度条」→ m24150「底纹不确定态先更换颜色行不行？比如不确定态就是填充黄色」→ m24495「我希望"列表"模式的列表可以选择过滤，比如切换到只显示"出错"的文件」→ m24569「它是不是跟下面的状态面板功能重叠了？能合并一下吗？」→ m24605「胶囊能改成两行的按钮吗？跟完整档显示的信息一致？」→ m24653「挺好，更新计划吧」。
- **核实结论**：issue #81 四条问题在 v0.5.6 截图里成立，且 `ProgressWindow.axaml` 七行结构至今未变。最要命的是第 2 条 —— `IsMinimalDensity` 只绑在它自己那个 RadioButton 的 `IsChecked`（`:655`），没有任何内容绑定它，所谓「精简」档只改批列表高度（5 行 vs 8 行）。根因是 `progress-window-prototype-alignment.md`（`ContentMode`）、`progress-stats-cards-three-row.md`（`InfoDensity`）、`batch-progress-list.md`（批处理行）三个计划各自落地、无人回看整体。
- **底纹方案**：`StatsCardsPanel`（`:701-705`）的 `Background` 改 `MultiBinding` → 4-stop `LinearGradientBrush`；判定走 `StatusKind` 而非布尔标志（`IsComplete` 不存在、`HasFailures` 无通知）；`IsIndeterminate` 优先于 `StatusKind`，用满宽淡黄代替滚动动画（`:1025` 准备态、`:1158` 扫描阶段都会置 true，底纹静止会被误判卡死，靠 `ScanCountText` 动态计数兜底）。
- **溢出隐患**：9 卡 × `MinWidth=80` + 8 × `SpacingLg`(24) = 912px，窗口 `MinWidth=500`、默认 800、`RootGrid` 带 `ClipToBounds` ⇒ 一旦自适应 ZIP 让跳过/出错/已压缩/仅存储全上报就被硬切。改 `WrapPanel`（无 `Spacing`，间距落子项 `Margin`）+ 80→72、24→8 ⇒ **712px**。
- **列表档可点卡**：五张（已完成 / 跳过 / 出错 / 已覆盖 / 全部）与完整档十张卡共用同一套 `ControlTheme`（切档不跳），点卡过滤列表、再点回全部。应用层不用 `ICollectionView`（**Avalonia 12.1.2 主包实测无此类型**），改为「全量 `_entryItems` 不动 + `EntryViewItems` 投影集合」，过滤只认 `State`。
- **唯一数据缺口**：`ProgressViewModel` 只有跳过/出错/已覆盖三个累加器，**「已完成」没有**。补齐四点，其中最关键的是 `ActivateEntryByName`（`:1866`）在 `:1884` 直接改 `previousActive.State = Completed` **绕过了 `UpdateEntryStatus`**，不补会少计最后一行（验收方式：单文件压缩完成后「已完成」显示 1 而不是 0）。
- **三个 HTML 原型**：`progress-stats-card-fill.html`（底纹 + 紧凑化）、`progress-window-full.html`（整窗 1:1 复刻七行，含 A/B/C/D 改造清单表）、`progress-filter-cards.html`（**最终版**，列表档五张可点卡，四开关：主题 × 档位 × 合并前后 × 总大小卡）。原型里踩到一个真 bug：`.panel{display:none}` 与内层 `.detailed{display:flex}` 同权重、后者后出现 ⇒ 内层把外层顶掉，详细面板在所有档位都可见；改名 `.dwrap` 修复。
- **排期**：底纹版工时 4-4.5h → **17-20.5h**（底纹 4-4.5h + 紧凑化 5.5-7h + 列表档 6.5-8h），v0.5.9 阶段总工时 35.5-49.5h → **约 43-58.5h**；`progress-bar-segments.md`（分段着色）**后推 v0.5.10**，并全量更正其中四类过期内容（「`IsIndeterminate` 是死绑定」判断已被实测推翻、四处行号重定位、XAML 接线两条反转）。
- **验证**：`-Task check` ok=True（version 六处 `0.5.9` / i18n `1553` key / guards 12 条）；`docs/PLAN.md` 72 个链接 0 断链；四份文档 `bom=False` / `loneLF=0` / `loneCR=0`。

**2026-11-27** — 交互：进度窗「完整」档改统计卡行底纹 + 状态面板从 7 行压到 3 行（计划立项 + HTML 原型）

- **来由**：issue #81（Koewen，v0.5.6）反馈进度窗信息冗余 —— 同一个 40% 出现 4 次、三根进度条粗细圆角各不相同、「简约」与「精简」两套视图切换语义重叠。核对后确认：截图虽是 v0.5.6 的，但 `ProgressWindow.axaml` 的 Row 0–6 七行结构与 v0.5.6 逐行一致，问题今天依然存在。
- **两条实测证据**：①`IsMinimalDensity` 全 XAML 里只出现在它自己那个 `RadioButton.IsChecked`（`:655`），**没有任何内容绑定它** ⇒ 「精简」档除了批列表高度 5 行 vs 8 行之外什么都不变；②统计卡行 9 × `MinWidth=80` + 8 × `SpacingLg`(Normal=24) = **912px**，而窗口 `MinWidth=500`、默认 800、`RootGrid` 带 `ClipToBounds="True"` ⇒ 一旦 9 张卡全上报就被硬切（现在只显示 2-4 张所以没暴露）。
- **用户拍板**：底纹进度条取代「完整」档的独立总条；不确定态（准备/扫描）**填满宽淡黄**而不是滚动动画（底纹滚不了）；「状态面板一行就能排下」；`progress-bar-segments.md` 往后推一个版本。
- **方案三件事**：①底纹 —— `StatsCardsPanel.Background` 改 `MultiBinding` → 4-stop `LinearGradientBrush`（照抄 `Converters/BatchStatusConverters.cs:67-102` 的写法，alpha 从 35% 降到 15% 以免压字），六态判定统一走 `ProgressStatusKind`（**不能绑 `HasFailures`**，`:900` 是只读计算属性无通知）；②视图切换两行合一行五档（极简/标准/详细/完整/列表，新增 `AppSettings.ProgressDetailLevel`，留两个旧字段做迁移）；③卡片压进一行 —— `MinWidth` 80→72、间距 24→8 ⇒ 712px，字号各降一档。
- **高度账**：视图切换 2→1 行、卡片 1 行（完整可见）、段2+百分比+时间 3→1 行、独立总条 1→0 行 ⇒ **7 行 → 3 行**。底部合并行 = 左「⚙ 4 · ⚡ 6.8 MB/s · 🗜 11.76 MB (28%)」+ 右「31% · 已用 00:12 · 剩余 00:26」。
- **交付**：`.omo/plans/未开始/progress-stats-card-fill.md`（288 行；T1–T9 合计 9.5-11.5h，其中底纹本体 4-4.5h、紧凑化 5.5-7h）+ `docs/prototypes/progress-stats-card-fill.html`（468 行，浅/深 × 七状态 × 880/560 窗口可直接切）。**当日后续扩入「列表档可点统计卡做过滤」，终稿 374 行 / T1–T13 / 17-20.5h，见本文件更上方同名条目。**
- **排期**：`docs/PLAN.md` v0.5.9 加该行（阶段 33-46.5h → **35.5-49.5h**）；`progress-bar-segments.md` 从 v0.5.9 **后推到 v0.5.10**（v0.5.10 工时 12-20h → 15-24h），依赖链小节同步。当日后续再追加列表档过滤，阶段工时终值 **约 43-58.5h**。
- **顺带更正 `progress-bar-segments.md` 的四类过期内容**：①「`IsIndeterminate` 是死绑定」已推翻 —— `ProgressViewModel.cs:1025`（准备）与 `:1158`（扫描）会置 true，`ProgressWindow.axaml:1192` 有绑定；②行号 186-204 / 192-197 / 198-203 / 172-177 **全部失效**，重定位到 `:1183-1195` / `:1190-1195` / `:1183-1186` / `:346-349`；③「移除 `IsIndeterminate` 绑定」改为「转发给新控件」；④补一条与底纹版的分工说明（底纹只服务「完整」档，分段条服务其余三档，不冲突）。
- **验证**：`-Task check` ok=True（version 0.5.9 六处 / i18n 1553 key / guards 12 条 `failedCount=0`）；四份文件 `bom=False` / `loneLF=0` / `loneCR=0`；84 个计划链接 0 断链、无表头表格 0 处。

**2026-11-27** — 文档：阶段排期调整（网页类内容预览定为 v0.5.10，队列与债务各顺延一位）

- 用户指令：把 `docs/PLAN.md` 的「### 阶段（待定版本号）—— 网页类内容预览：HTML 兄弟资源 / MHT / CHM（插队，约 12-20h）」放到 0.5.10，原本的 0.5.10 向后顺延。
- 阶段顺序：v0.5.5 → v0.5.6 → v0.5.7 → v0.5.8 → v0.5.9（拖拽收尾 29-42h）→ **v0.5.10（网页类内容预览 12-20h）** → **v0.5.11（压缩任务队列 18-26h）** → **v0.5.12（新功能与债务 22-30h）**。（**2026-12-03 已作废**：v0.5.9 收窄为「进度窗」后整段后推一位 —— 网页预览现为 v0.5.11、队列 v0.5.12、债务 v0.5.13，详见 2026-12-03 条目。）
- 网页预览阶段的三条前置说明重排为「2026-11-12 插队立项 → 2026-11-27 排期变更 → ⚠️ 开工前必须确认的一件事（分支）」；原来那条「本阶段没有确定版本号，需用户定」已随排期解决，只留分支确认。
- 连带改 7 处交叉引用（`Office 预览切片 3` / `队列窗强制开编译绑定` / 尾部缓冲两处 / `进行中` 表 P3 行 / `④卡片元数据` 说明）。
- **顺手修两个既有文档缺陷**：①`docs/PLAN.md:221` 混进了一个 ESC(0x1B) 控制字符，导致 `embedded-default-settings` 显示成 `mbedded-default-settings`（很可能是早期某个 `-replace` 或 here-string 的转义残留），已删字符并补回字母；全仓扫描确认只有 `docs/PLAN.md` 与 `.omo/notepads/compress-service-unify/learnings.md` 两个文件含 ESC，后者属历史笔记、未动。②`## 进行中` 表里拖拽那行仍写「已排入 v0.5.9（10-14h）·文件树预览弹窗整体未实施」，与同日的计划重写（改成主从式多投放区、22-30h）冲突，已按新事实改写。
- 验证：`docs/PLAN.md` 307 行、`bom=False` / `loneLF=0` / `loneCR=0` / `triple=7`（既有排版）、71 个 `.omo/plans/` 链接 `Test-Path` 全通过、无表头表格 0 处。

**2026-11-27** — 文档：`drag-drop-direct-extract` 计划重写为「主从式多投放区」

- 用户指令：m23729「树肯定是要的，但是我觉得只显示少量节点就好，冲突检测一层目录或者两层可能就够……还有双投放区这个我要改一下，改成多投放区」；后续 m23741（主区域 + 小格条带）、m23754（长宽比自动切换 / 先硬编码 / 标题写参数名 / 加「打开解压窗口」格）、m23763（极简档只留两格）、m23767→m23774（树溢出覆盖层外**先不做**）。
- 最终形态：一个主区域（目标目录 + 预览树）+ 一条参数条带；鼠标在主区域用设置默认参数，悬停某格则主区域立即按该格重算。三格硬编码「保留完整路径 / 扁平解压 / 始终加根」+ 分隔线 + 「打开解压窗口…」格。
- **一层判定的可证明性**（写进计划，取代原「IO 预算 + 慢盘降级 + `(N+)` / `(?)` 未知态」）：`ExtractPathResolver.ResolveRelativePath` 输出恒为相对路径，拼上目标目录后形如 `<顶层项>\<其余>` ⇒ 顶层项不存在则整条不存在。唯一例外 `AlwaysWrap` 顶层只 1 项，撞上后再枚举一层补计数。
- 三档降级：常规（`w≥480 && h≥360`，树 ≤8 行）/ 紧凑（`w≥320 && h≥240`，树 3 行 + 条带压成一行）/ 极小（只剩「默认」+「打开解压窗口…」两格，不画树）。长宽比 ≥1.75 条带在底部 `max(64, h×8%)`，否则右侧 `max(150, w×12%)`。
- 计划文件 2159 → 1561 行：删 610 行历史代码块（调了不存在的 `ResultPreviewService.BuildDragPreview(archivePath, expanded, format)`、`PreviewTreeNode.DisplayName`；真实落点是 `OverlayController` 而非 `DragOverlayWindow`；`_trackingThread` 在旧代码 0 命中、真实代码 3 处）、Task 7 重置为 7.1-7.7、Task 8 按新形态重写 5 组手工验收、`## 预览弹窗实施补充（2026-08-06）` 92 行压成「废弃三」、DoD 修掉 8 条指向已废弃类型的表述并补 5 条新验收。
- 计划文件头部同步：「状态 🟡 进行中（Task 1–6 完成，Task 7/8 未完成）」「阶段 `[■■■■■■□□□□]` (6/10)」，并写明 Task 7 的 7.2/7.3/7.4 虽勾了但没落地（`DragPreviewPopup.cs` 不存在、`DragPreviewBitmapBuilder` 零调用者、`OverlayController.SetPreview` 零调用者、`Dwm` 在覆盖层里零命中）。
- `docs/PLAN.md` 同步：阶段工时 17-24h → **29-42h**；该行改为「拖拽直接解压 · 收尾（主从式多投放区 + 一层冲突预览）」22-30h；v0.5.9 验收口径按新形态重写。
- **踩坑**：①PowerShell 的 `-like` 把反引号当转义符，匹配含反引号的字符串必须用 `.Contains()`（本轮因此误改了头部状态行，已还原）②`$list.InsertRange($i, @(...))` 传字面量抛 `MethodException`，要显式 `List[string]` + 逐个 `Add` ③`Get-Content` + `WriteAllLines` 会把 CRLF 写成混合行尾（`loneLF=234`），要 `[regex]::Split($t,"`r`n|`n")` 后统一。

**2026-11-27** — issue #87：密码相关默认值可配置（加密模式 / 自动生成规则 / 更新匹配规则 / 永久保存）

- **用户指令**（m02308）：「写计划吧，算在v0.5.8里面，写完就开工吧」—— 原定 v0.5.9 的碎片清仓被提前并入 v0.5.8 作为第四项。
- **问题**：四项密码相关选择每次都是硬编码初值 —— 压缩设置窗的密码模式永远从「密码库」开始（`CompressSettingsViewModel.cs` 的 `_isPasswordLibraryMode = true`）、「自动生成规则」与「更新匹配规则」永远从勾选开始（同文件的 `_autoGenerateRules = true` / `_saveToLibrary = true`）、密码对话框的两个勾选框写死在 XAML 里（`PasswordDialog.axaml:63 IsChecked="False"`、`:70 IsChecked="True"`）。`AppSettings` 的密码段只有 `ShowPasswordMatchNotification` 与 `PasswordRevealByDefault` 两字段，四项默认值一个都没有 ⇒ 用户改一次、下次开窗仍是老样子。
- **新增设置项**（`src/MantisZip.UI.Avalonia/Models/AppSettings.cs` 密码段）：`PasswordModeDefault`（`"library"` / `"new"`）、`AutoGenerateRulesByDefault`、`UpdateMatchingRulesByDefault`、`SavePermanentlyByDefault`。**默认值刻意与改动前的硬编码行为逐项一致（`library` / `true` / `true` / `false`）⇒ 没动过设置的老用户升级后行为完全不变**，这是本次唯一的兼容性承诺；出厂 `Resources/Defaults/settings.json` 同步补四键（117 → 121）。
- **归一化**：`ApplyMigrations` 里加一条 —— `PasswordModeDefault` 不是 `new` 就回落 `library`。理由：手改 `settings.json` 写成非法值时，两档 ComboBox 会一个都选不中，那种空态会被当成新引入的 bug。
- **设置页**（`SettingsWindow.axaml` 密码选项卡）：在既有「密码选项」卡片之后新增第二张同款 `Border` 卡片「密码默认值」，含一个两档 `ComboBox`（`PasswordModeDefaultOptions` + `SelectedPasswordModeDefaultOption`，用设置页既有的 `Option(Display, Value)` 模式）与三个 `CheckBox`，末尾一行 `FontSize=11` 的说明：「只决定压缩设置窗与密码对话框打开时的初始状态；在窗内临时改动仅对本次生效，不会改变这里的默认值。」该页文案一向走 VM 属性而不是 `LocalizedStrings[...]`，六个新属性照此加，并在 `OnCultureChanged` 里登记刷新。
- **消费端一 —— 压缩设置窗**（`CompressSettingsViewModel`）：默认值加载块（`AppSettings.Load()` 的那个 `try`）里读三项；`-- 关键映射`：「更新匹配规则」与「保存到密码库」在界面上**共用同一个勾选框**（文案由 `SaveCheckLabel` 按密码模式在 `Compress_Pwd_UpdateRules` / `Compress_Pwd_SaveToLibrary` 之间切换），所以 `SaveToLibrary` 要读 `UpdateMatchingRulesByDefault` 而不是想象出来的「SaveToLibraryByDefault」，两个字段不能合并。
- **消费端二 —— 密码对话框**（`PasswordDialog.axaml.cs`）：构造里 `ApplyDefaultOptions(settings)` 按设置写两个勾选框初值，紧接着显式调一次 `SyncPatternsReadOnly()`；带文件名的构造在 `LoadSavedPasswords()` 之后补一次 `RefreshAutoRules()`。
- **踩到的真缺陷（只在测试里现形）**：
  - ① `ApplyRevealState` 里 `RevealEyeIcon.Data = (Geometry?)this.FindResource(...)` —— 无头测试宿主是裸 `Application`，`App.axaml` 的 `ResourceInclude(AppIcons.axaml)` 不生效，`FindResource` 返回 `UnsetValue`，强转直接 `InvalidCastException`。**生产环境不受影响**（资源一定在），因此不改产品代码，新建测试辅助 `AppIconResources` 在用例里临时并入图标字典、`Dispose` 时移除。
  - ② XAML 里 `AutoGenerateRulesCheck` 的初值本身就是 `True`，构造里再赋 `true` 属于「值没变化」⇒ Avalonia 不触发 `IsCheckedChanged` ⇒ 「默认勾上自动规则」这条路径漏掉规则框的只读态。改成无条件显式 `SyncPatternsReadOnly()`。这类「默认值恰好等于 XAML 初值时事件不触发」的坑，只要逻辑写在 change 事件里就会踩。
  - ③ 顺带确认：`ApplyDefaultOptions` 执行时 `FileName` 还是空串，`RefreshAutoRules()` 会提前返回，所以带文件名的构造必须再补一次 —— 否则规则框在默认勾选自动规则时是空的。
- **测试**（新增 `tests/MantisZip.UI.Avalonia.Tests/PasswordDefaultsSettingsTests.cs`，11 例）：出厂默认四值；出厂 json 含四键；非法密码模式归一化；`new` 值被保留；压缩设置窗按设置初始化三项；压缩设置窗内切换不回写设置；密码对话框两个勾选框按设置初始化；默认勾自动规则时按文件名预填规则且只读；对话框内切换不回写设置；设置页 VM 暴露四项；设置页保存后持久化并归一化（用 `vm.SaveCommand.Execute(null)` —— `SettingsWindowViewModel` 没有公开 `Save()`）。
- **守卫放行**：`设置项接线`（规则 23）把 `SettingsWindowViewModel.cs` 排除在「消费者」之外，所以只做「AppSettings 字段 + 设置页读写」会被判死开关。本次两个消费端真读这些属性，守卫自然通过。
- **验证**：`-Task build -Target avalonia` 0 警告；`-Task i18n` 三语 1563 key（新增 8 个 `Settings_Pwd_*`）；`-Task guards` 12 项全绿；`-Task test -Target tests` 通过（2 条存量警告）；`-Task test -Target ui-tests` 通过（83.1s，0 警告）。
- **踩坑（i18n）**：英文文案里写 `Check "Auto-generate rules" by default` 时内部双引号把 JSON 截断（`After parsing a value an unexpected character was encountered: A`），改成 `\(` 转义又报 `Bad JSON escape sequence` —— 最终改成不含引号的 `Auto-generate rules is checked by default` 句式。

**2026-11-27** — issue #92：ZIP + AES 非 ASCII 密码压缩直接失败（占位密码 + 就地换密钥）+ 补 #91 引入的内层压缩方法回归

- **用户指令**（m01824）：「都做」—— 指 A（修 #91 引入的 AES 解密回归）+ B（做 #92 的占位密码换密钥）+ 错误映射一起交付。
- **现象与边界**：ZIP + AES + 中文密码一点压缩就报 `操作失败：Invalid arguments provided. (0x80070057: E_INVALIDARG)`。探针（7z.dll 26.00 / SharpSevenZip 2.0.45）逐个字符测：可打印 ASCII 32–126 共 95 个全通过，任意 `>127` 的字符必失败（`é` / `café` / `测试A123` / `Пароль` / `😀` / `A😀` 全中）；同一密码用 `OutArchiveFormat.SevenZip` 则成功，`ZipEncryptionMethod.ZipCrypto` 同样失败。异常实测：`SharpSevenZipException : System.Exception`，无 InnerException，`HResult = 0x80131500`，不派生自任何已映射类型 ⇒ 界面落到 `default` 变成「操作失败：+ 英文错误码」。
- **为什么必须绕**：`SharpSevenZipBase.Password` 的 setter 不可访问（`CS0272`），所有 `Compress*` 只收 `string password`，没有任何密码字节入口 —— 上游无解，只能在产出的字节上做文章。
- **修法（B）**：先用纯 ASCII 占位密码 `MantisZip-AES-Placeholder-DoNotUse` 交给 7z 压出包，再用两遍 AES-CTR 异或把密钥换成真实密码（`C_new = C_old ⊕ KS_old ⊕ KS_new`）。WinZip AES 是纯 CTR keystream，**不需要解压、包长度完全不变**，与内层压缩方法无关（六种方法实测全部成立）。新增 `src/MantisZip.Core/Utils/ZipWinZipAesRekey.cs`：`NeedsRekey` 逐字符判 `>127`；`Rekey` 只改四段（salt / verifier / 密文 / HMAC-SHA1[:10]），条目名、中央目录、LFH 偏移、`CompressedSize`、CRC 全部不动；**换密钥前先用占位密码 verifier 校验，不匹配立刻抛 `InvalidFormatException`，且在写任何字节之前**（用「包字节前后完全一致」钉住）。`src/MantisZip.Core/Engines/ZipEngine.Compress.cs` 在 `isEncrypted` 之后接入分支，并把 `CompressFilesEncrypted` 的密码换成 `compressionPassword`。
- **密码字节编码（实测反直觉）**：UTF-8 字节写的 AES 包，自己解没问题但 **7z.dll 报 `Wrong password`**；系统 ANSI（中文 Windows = GBK）字节的包 7z.dll 能开。7z.dll 自己写 ZIP+AES 时就是转系统 ANSI（也正是它遇到非 ASCII 就抛 `E_INVALIDARG` 的原因）。所以写入侧 `NewPasswordBytes` **优先系统 ANSI**，无法表示时（emoji 等）回退 UTF-8 —— 读取侧候选顺序是 UTF-8 → 系统 ANSI → GBK → GB18030，两种写法都能认回来。**与条目名的 UTF-8 标志无关**（探针 21 两个组合都是 OK）。
- **不可换密钥的两条路**：ZipCrypto 的密钥派生是 CRC 迭代、不是纯 keystream；分卷 `SplitOutputStream.CanSeek => false` 且 7z 本就不支持（`the creation of multi-volume non-7Zip archives is not implemented`）。两者在 `ZipEngine.Compress.cs` 开压前就地抛中英双语 `NotSupportedException`：「请改用 AES 加密或不含非 ASCII 字符的密码」。
- **修法（A：#91 回归）**：`src/MantisZip.Core/Utils/ZipEntryAccess.cs` 的 `OpenAesReadStream` 最初只映射 `ActualMethod` 的 `0`（Store）与 `8`（Deflate），其余抛 `NotSupportedException`；但 v0.5.7 之前的纯 SharpCompress 路径能读 Deflate64(9) / BZip2(12) / PPMd(98)（LZMA(14) 在旧路径上抛的是 ZipCrypto 限制、AES 下不成立）⇒ 新路径把这些包全变成「解不开」。补齐六种方法，未知方法抛带方法号与可读建议的异常。三个实现细节：PPMd 的 ZIP 变体**前 2 字节就是属性**（不是长度前缀，写成前缀会 `InvalidFormatException: PPMd: model context not initialized`）；LZMA 必须用**两参** `LzmaStream.Create(properties, stream, leaveOpen: false)`（三/四参在小样本上 `DataErrorException: Data Error`）；BZip2 **只有静态 `Create`**，没有公开构造函数。
- **界面文案**：`src/MantisZip.UI.Avalonia/Services/WholeArchiveErrorLocalizer.cs` 在派生类之后补 `case SharpSevenZipException`（基类必须排在 `ExtractionFailed` / `Archive` / `Library` 之后，否则那三个分支永远不可达）→ 新 key `Error_Whole_SevenZipInvalidArguments`；再补 `case NotSupportedException nse when ContainsCjk(nse.Message)` 原样透传 Core 的中英双语文案。三语各加一条。
- **测试**：新增 `tests/MantisZip.Tests/Engines/ZipEngineWinZipAesCompressionMethodTests.cs`（六种内层方法 Theory + 篡改 `actualMethod=99` 报错）与 `tests/MantisZip.Tests/Utils/ZipWinZipAesRekeyTests.cs`（`NeedsRekey` 边界 / 换密钥长度不变 / 错占位密码不损坏包 / ZipCrypto 拒绝 / 三种 AES 强度端到端 / ASCII 不走换密钥 = 15 例）；`tests/MantisZip.UI.Avalonia.Tests/WholeArchiveErrorLocalizerTests.cs` 补 3 例（基类映射 + 派生类顺序守卫 + `NotSupportedException` 透传）。合计 22 + 3 例。
- **踩坑**：`SharpSevenZipBase.Password` setter 不可访问（`CS0272`）；测试里硬编码 `"source/a.txt"` 当条目名会 verify 失败（7z 写的名字取决于传入路径，必须 `ListEntriesAsync` 取真实名）；`Assert.ThrowsAnyAsync<Exception>` 太宽松会让「留下 0 B 文件」的用例假通过；探针工程 `AssemblyName` 必须设成 `MantisZip.Tests` 才能访问 Core 的 `internal` 类型。
- **验证**：`-Task i18n` 三语 1555 key；`-Task guards` 12 项全绿；`core` / `avalonia` 构建 0 警告；`tests` 通过；`ui-tests` 通过（32 条警告全为存量）。端到端 `测试A123` × AES-256/192/128 × 六种压缩 = 18 组，换密钥后长度全部不变、自解内容逐字节一致，且 7-Zip 也能打开。

**2026-11-26** — 版本号升级 v0.5.9（6 处同步）

- 按 Version bump checklist 从 `0.5.8` 改到 `0.5.9`：`src/MantisZip.UI.Avalonia/AppConstants.cs` 的 `Version`、`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj` 的 `<Version>`、`docs/PLAN.md` 与 `docs/PROGRESS.md` 的「当前版本」、`installer.iss` 与 `installer-selfcontained.iss` 的 `#define MyAppVersion` 兜底值（两份 `.iss` 改动只有这一行，保持无 BOM + CRLF）。
- 校验：`-Task version` 六处全部匹配 `0.5.9`（appConstants / csproj / plan / progress / installer / installerSelfContained）；`-Task check` 三项全绿。
- **当时没动 `RELEASE_NOTES.md`**：v0.5.8 章节已按四个 `MantisZip-0.5.8-*.exe` / `-Portable*.zip` 包名写好，但 v0.5.8 **从未打 tag**（`git tag` 只到 v0.5.7，`git ls-remote --tags origin` 也只有 `v0.5.6` / `v0.5.7`）。若 v0.5.8 与 v0.5.9 合并成一次发布，需要把 v0.5.8 章节的包名改 `0.5.9` 并把两节内容并进 `## v0.5.9`；若补打 v0.5.8 tag，则 v0.5.9 另开一节。两种口径都由用户定，本轮不擅自决定。
- **分支现状（记录，不是本轮改动）**：`alpha`、`plans` 与 `origin/alpha` 都指向同一个提交 `37a0f3ec`（`plans` 上那次「合并 alpha 到 plans」的 merge 提交，其相对 `alpha` 的差异只有 6 个文档文件：`docs/PLAN.md` 的网页类内容预览阶段、`docs/KNOWN_ISSUES.md` 的 KI-023、两个计划文件与两处进度文档）。也就是说 `alpha` 目前也带着 `plans` 的文档增量。
- **发布说明口径（用户 2026-11-26 拍板）**：v0.5.8 章节原样保留（内容与四个 `0.5.8` 包名都不动），在 `RELEASE_NOTES.md` 顶部新开 `## v0.5.9`（文件说明四个 `0.5.9` 包名 + 一行说明「本节随 v0.5.9 阶段落地逐条补充；尚未发版的 v0.5.8 内容同样包含在 0.5.9 安装包内」）。功能条目等阶段实际落地后按规则 18 补，不先写没做的。

**2026-11-26** — 合并 alpha 到 plans（首次把真实代码并入计划分支）

- **用户指令**：「不用补，你再帮我处理这个合并冲突」——指「四条功能从未进 RELEASE_NOTES」不回补，转而处理 `plans` 分支遗留的合并。
- **分支语义（本次最重要的背景）**：`plans` 按规则 19 只写计划与文档，此前从未并进产品代码，因此没有 `src/` / `tests/` 的任何实际实现，与 `alpha` 的 merge-base 还停在 `76e2692`。用户要求把 alpha 并进 plans 时，实质是**让计划分支也能看到真实代码状态**，这与其「只写计划」的分支角色并不冲突（代码是由合并带入的、不是在此分支新写的）。
- **规模**：merge-base `76e2692194f6e461ec9bd4c4a20b60e5b09391e4`；`MERGE_HEAD` = `4fc89fbd`（alpha 的计划台账审计提交）；173 个文件已暂存，含 v0.5.8 三项功能、v0.5.7 发版后的 7 笔、5 条已发版计划归档与 `.omo/plans/` 大量 rename。
- **冲突 1（`docs/PLAN.md`，37 行）**：`plans` 侧是「### 阶段（待定版本号）—— 网页类内容预览：HTML 兄弟资源 / MHT / CHM（插队，约 12-20h）」整段 + 旧的「### 阶段 v0.5.8 —— 拖拽收尾与碎片清仓」；alpha 侧是「### 阶段 v0.5.8 —— 唯一根目录处理、智能解压两档与根目录名模板（✅ 已完成）」+「### 阶段 v0.5.9 —— 拖拽收尾与碎片清仓」。**解法**：保留 alpha 的 v0.5.8 / v0.5.9 编号与内容，把网页预览整段插在 v0.5.8 之后、v0.5.9 之前（即「插队」语义不变），阶段自带的「⚠️ 开工前必须确认的两件事：①本阶段没有确定版本号 ②分支」原样保留。
- **冲突 2（`docs/KNOWN_ISSUES.md`，两处）**：`plans` 的 `.mht/.mhtml` 预览天花板自 2026-11-12（`05212ca0`）登记为 **KI-018**，与 alpha 侧 11-11 / 11-14 登记的 KI-018..021 撞号。**裁决依据仍是「登记先后」**：`.mht` 那条发现于 11-12、发布说明侧那批为 11-11，故 alpha 的 KI-018..022 原样保留，`.mht` 那条改 **KI-023**（正文移到 KI-022 之后、档案区之前；索引表按编号顺序排在 KI-022 之后）。
- **连带的过期引用修正**：`html-mht-chm-preview.md` 4 处 `KI-018` → `KI-023`；`smart-extract-root-mode.md` 5 处 `KI-018` → `KI-022`（那几处指的是「两个入口初始目录」，合并前就该是 KI-022，属长期过期编号）。`docs/PLAN.md:137` 的「天花板已登 **KI-018**」同步改 KI-023。
- **常驻指代保留**：`shell-menu-disappear.md:142` / `docs/PROGRESS.md:103` / `docs/progress-avalonia-detail.md:288,477` 里的 KI-018 讲的是「动态右键菜单自愈延迟」，语义正确、不改。
- **踩坑（必留）**：① `git checkout -- <path>` 对 unmerged 路径报 `error: path ... is unmerged`，改冲突文件要用**已备份的冲突版本**或 `git checkout --conflict=merge`；② 数组切片拼接插行会算错索引、写出裸 `|` 单字符行 —— 一律用 `[System.Collections.Generic.List[string]]` + `InsertRange` / `RemoveRange`，改完扫「长度 ≤2 且非 `#`/`-` 的行」；③ 段落交界处容易多出双空行（本次 PLAN 与 KNOWN_ISSUES 各一处），用 `if ($lines[i] -eq "" -and $lines[i+1] -eq "") { $lines.RemoveAt(i+1) }` 收掉；④ 三连空行 `docs/PLAN.md` 本身有 7 处（HEAD 与 alpha 都是 7），属既有排版，**不要当成本次引入而误删**。
- **验证**：`-Task check -Json` = `ok: true`（version 六处 `0.5.8` / i18n `1553/1553/1553` `issueCount: 0` / guards 12 条 `failedCount: 0`）；全仓 `git grep -E "^(<<<<<<<|>>>>>>>) "` 0 命中；`docs/PLAN.md` 71 个 `.omo/plans/` 链接 `Test-Path` 全部存在（0 断链）；`docs/PLAN.md` / `docs/KNOWN_ISSUES.md` 均 `bom=False` / `loneLF=0` / `loneCR=0`。代码未改动（合并带入的 `src/` 均已自动合并成功），故未重跑构建与测试。

**2026-11-26** — 文档：计划台账审计（5 条已发版计划归档 + PLAN.md 六类问题修正）
  - **用户指令**：「你检查一下 plan.md 里面所有计划完成度与实际代码是否符合，是否需要更新计划文档。」
  - **审计口径**：`git show <tag>:<path>` + `rg` 实测，不读计划自述。`docs/PLAN.md` 引 77 处 / 唯一 71 个计划文件，链接 0 断链；但状态标记与实际发布情况对不上。
  - **问题一（最严重）**：`## 进行中` 表 7 行里有 4 行自述「待发版」，实测早已随版本出去：`picker-new-folder`（`f751b94a` 是 v0.5.6 祖先，`git show v0.5.6:…CustomFilePickerControl.axaml.cs` 里 `NewFolder` 命中 15 处）、`picker-address-two-rows`（v0.5.6 的 axaml 里已有「Row 0: 地址区（上：导航 / 动作按钮行；下：面包屑整宽行）」注释）、`default-filename-template` + `embedded-default-settings`（v0.5.7 的 `Resources/Defaults/settings.json` 才出现，`CreateWithDefaults` 在 v0.5.6 还是裸 `new AppSettings()`）。第五份 `shell-menu-disappear`（issue #80）也已随 v0.5.7 发。
  - **问题二**：`已冻结` 表被一个空行切成两段，后 3 行（`preview-extended-formats` / `floating-preview-panel` / `text-fallback-encoding-policy`）没有表头，Markdown 渲染时不成表格。
  - **问题三**：v0.5.11 尾部缓冲两项（`preview-show-content-toggle` / `extract-journal-undo`）只有行内反引号、没有 Markdown 链接 ⇒ 断链检查扫不到，已改成正经表格行。
  - **问题四**：`winget-publishing.md` 在 `ef833898`（A 档改为按版本阶段交付）那次重排里被无声丢弃（`git show ef833898^:docs/PLAN.md` 有那一行、`git show ef833898:docs/PLAN.md` 命中 0），计划文件本身完好（0/6），已补回 B 档并标注恢复来源。
  - **问题五**：`v0.5.5` 标题写「已完成」但验收口径行缺 `（✅ 已达成）`（v0.5.6–v0.5.8 都有）；`最后更新` 停在 2026-11-23。
  - **问题六**：`axaml-compiled-bindings` 行的「50 个 `.axaml` 只有 1 个开编译绑定」实测应为 **55 个 / 0 个**（38 个文件显式 `x:CompileBindings="False"`，13 个有 `x:DataType`），且 `compilebindings` 守卫**尚未建**（现有 12 条守卫里没有它）—— 已在 PLAN 里按实测改写并注明守卫待建。
  - **交付**：五份计划 `git mv` 到 `.omo/plans/已完成/` + 改写状态头（标明随哪个版本发布）；PLAN.md 六处修正；`docs/PROGRESS.md` 历史索引表补 5 行 + 加 11-26 里程碑。
  - **遗留**：这四条功能**从未进 `RELEASE_NOTES.md`**（`新建文件夹` / `两行` / `install-choices` / `Resources/Defaults` 全部 0 命中），属发布说明缺漏 —— 是否回补 v0.5.6 / v0.5.7 章节待用户决定（按规则 18 不擅自写入）。
  - **验证**：两文件 `bom=False` / `loneLF=0` / `loneCR=0` / `triple=0`；PLAN 结构自检「无表头表格」= 0 处。

**2026-11-26** — issue #91：WinZip AES 中文密码解不开（自研解密层 + 解压静默 0 文件）
  - **用户指令**：m00911「1，b。2，做。3，现在就回 。写入侧那个你新开一条 issue 吧，作为这人的关联 issue 。」—— ① 读取侧选 B 方案（自研 AES 解密层 + 密码字节 auto 探测），不做「密码编码」显式设置项；② 「解压静默 0 文件」一并修；③ 立即回帖 issue #91；④ 写入侧的 ZIP+AES+非 ASCII 密码缺陷另开关联 issue。
  - **根因（探针实证）**：SharpCompress 0.50.4 的 `WinzipAesEncryptionData` 构造只收 `string password`，内部 `Encoding.UTF8.GetBytes(password)` 后跑 PBKDF2 —— 密码字节写死 UTF-8。`ArchiveEncoding.Password` 属性存在但对 AES 分支**完全无效**（探针实测设 GBK / 设 UTF-8 都是同一句 `SharpCompress.Common.InvalidFormatException: bad password`），`ReaderOptions` / `WriterOptions` 也都只有 `string Password`。把 GBK 字节 `UTF8.GetString` 再交给上游同样不通（编码往返不闭合，实测 `roundtrip equal=False`）。7z.dll 走**系统 ANSI 代码页**（本机 ACP=936 ⇒ GBK 字节能解、UTF-8 不能），与 SharpCompress 恰好互补，两者都不覆盖对方 ⇒ 「AES 条目改走 7z.dll」救不了报告者（其机器代码页就是 UTF-8）。
  - **算法取证**（`$env:TEMP\issue91probe`，手搓解密端到端跑通后才敢写产品代码）：`salt` 在**数据区起始**而不是 0x9901 扩展字段里（第一版写错，全部 verifier mismatch）；salt 长度由 strength 推导 1→8 / 2→12 / 3→16；`PBKDF2-HMAC-SHA1(pwdBytes, salt, 1000, 2*keyLen+2)` 切出 `encKey` / `macKey` / verifier(2 B 小端)；**AES-CTR 计数器只有一种写法可行** —— 128 位小端、块序号写 `counter[0..8]`、块号从 1 起、`counter[8..16]` 恒 0（序号写高 8 字节、或 NIST 大端，解出的 deflate 都解压失败）；HMAC-SHA1 作用于**密文**，取前 10 字节。验证：`aes-gbk.zip` + `Encoding.GetEncoding(936).GetBytes("测试A123")` → verifier match / HMAC / CTR variant 0 全 True，明文字节 deflate 后正是 `MantisZip password encoding test`；GBK 包配 UTF-8 字节得 `verifier 0xB11E != stored 0xAA01`。
  - **Core 新增两个文件**：`Utils/ZipWinZipAes.cs`（`ExtraInfo`/`PasswordBytes` 记录、`TryReadExtraInfo` 解 0x9901、`SaltLength`/`KeyLength` 按 strength 映射、`CandidatePasswordBytes` 按 UTF-8 → 系统 ANSI → GBK → GB18030 出候选并去重、`DeriveKey`、`Crc32`、`WinZipAesDecryptStream`、`Crc32VerifyingStream`）与 `Utils/ZipEntryAccess.cs`（`MaxCachedArchives = 8` 的中央目录缓存，按「路径 + 长度 + 修改时间」失效；对外只有 `OpenReadStream` / `WriteTo` 两个方法，另带 `IsWinZipAesEntry` / `FindAnyAesEntryName` / `VerifyAesPassword` 三个查询口）。密码命中判定用 2 字节 verifier（天然防误判），错密码抛 `InvalidFormatException("bad password (WinZip AES)")` —— 消息含 "password"，既有 `ArchiveService.IsPasswordRelatedError` 启发式直接命中。
  - **接入 10 处**：`ZipEngine.cs`（`TestArchiveAsync`）、`ZipEngine.Extract.cs` 串行 / 并行 / 过滤串行 / 过滤并行四条（并行那两处 `WriteToAsync` 改成同步 `WriteTo`，多线程批次本就各自开包）、`ZipEngine.CompressGroup.cs` 两处旧条目重压、`ArchiveEntryExtractor.cs` 四处（单条落盘 / head / 全文 / tail）。副作用：`ArchiveEntryExtractor.ExtractZipEntry` 原先裸 `entry.WriteTo(outStream)` **不带 CRC 校验**，改走统一入口后顺带获得校验。Tar 路径（`ArchiveEntryExtractor.cs` 的 `reader.OpenEntryStream()` 与 `TarGzEngine` 三处）一律不动。
  - **UI 快验短路**：`Services/PasswordService.cs` 的 ZipEngine 分支在开包前先 `FindAnyAesEntryName`，命中就直接比对 verifier（不读正文、不解压）；错密码返回 `WrongPassword` 而不是「损坏」。
  - **静默失败修复**：`Services/ExtractOutcomeTracker.cs`（`IProgress<ArchiveProgress>` 装饰器，统计 Completed/Overwritten 为「已写出」、Failed、Skipped），`ThrowIfNothingWritten()` 在「一个都没写出且确有失败」时抛 `InvalidDataException(T("Error_Extract_AllEntriesFailed", failed))`；接入 `ExtractService` / `ExtractFlow` 过滤分支 / `SelectedItemsExtractService` 三处叶子。关键细节：`PasswordRetryLoop` 每轮都会重跑引擎，所以每轮 attempt 开头必须 `tracker.Reset()` —— 否则「上一轮写了 3 个 + 本轮全失败」会被旧计数掩盖成成功。
  - **踩过的坑**：① `IArchiveEngine.ExtractEntriesAsync` 返回 `Task`（不是 `Task<ExtractResult>`），第一版按返回值判失败，编译报 `CS0029` / `CS8130`，只能靠进度事件旁路统计；② `OpenAesReadStream` 最初用中央目录的 `CompressionMethod` 分派，而 AES 条目该字段**恒为 99**，测试直接抛「不支持的压缩方法 99」，改成 0x9901 的 `ActualMethod` 才对；③ Crc32 用例第一版把期望值写成 `0`（实际是 `0xCBF43926`），实现本身是对的，错的是断言。
  - **测试**：`tests/corpus/winzip-aes/`（`aes-gbk.zip` / `aes-utf8.zip` 各 203 B，密码 `测试A123`，WinZip AES-256 + Deflate，附 README 记录两种编码的字节序列与 pyzipper 生成脚本）；`ZipWinZipAesTests` 18 例、`ZipEngineWinZipAesTests` 8 例、`PasswordServiceWinZipAesTests` 6 例、`ExtractOutcomeTrackerTests` 8 例。`ZipEngineWinZipAesTests.ExtractAsync_WrongPassword_WritesNothingAndReportsFailure` 同时钉住「目录为空 + `SucceededEntries == 0` + `FailedEntries > 0`」，是静默失败的引擎侧证据。
  - **验证**：`-Task check` 版本 0.5.8 六处 / 三语 1554 key / 12 条守卫全绿；`avalonia` 构建 0 警告；`tests` 20.0s（2 条存量警告）、`ui-tests` 58.7s 0 警告全绿；四个新测试类过滤直跑 18 / 8 / 6 / 8 全过。
  - **范围外**：写入侧「ZIP + AES + 非 ASCII 密码」压缩直接抛 `SharpSevenZipException: Invalid arguments provided. (0x80070057: E_INVALIDARG)`（7z.dll 的 ANSI 转换层限制，同库换 `SevenZip` 格式则正常），落点 `src/MantisZip.Core/Engines/ZipEngine.Compress.cs:135`，已开 [#92](https://github.com/mantis3d/MantisZip/issues/92) 跟踪。

**2026-11-26** — 合并 beta 到 alpha（v0.5.7 发版后的 7 笔）
  - **用户指令**：「请帮我解决合并分支的冲突。」
  - **现场**：alpha HEAD `6a59ea9b`；`MERGE_HEAD` = `3e638032`（`Merge branch 'beta' for v0.5.7`，且 `git tag v0.5.7` 正指向它 ⇒ **v0.5.7 已发版**）；merge-base `4cce044e`。
  - **并入的 7 笔**：`b3b2097c` 自适应规则名改 i18n 键 → `f9902ddd` 内置过滤预设名改 i18n 键 → `41dcbc16` RELEASE_NOTES 记录规则名/预设名 → `fc1dba74` 精简 v0.5.7 发布说明（每条压到两三句）→ `b6d8147e` 补齐 v0.5.7 发布截图并修三条图注 → `4fb3d32e` 字体预览样本文本归一换行 → `3e638032` Merge beta for v0.5.7。
  - **冲突只在 3 个文档**：`RELEASE_NOTES.md`（3 块，全在 `## v0.5.7` 节内）、`docs/PROGRESS.md`（`#### 2026-11` 段）、`docs/progress-avalonia-detail.md`（跨 84 行）。源码 24 个文件（`AdaptiveOverrideRule` / `AdaptiveRuleMatcher` / `FileFilterPreset` / `FileFilterEditor.axaml.cs` / `EditAdaptiveRuleDialog` / `AppSettings` / `settings.json` / `PreviewViewModel` / `SettingsWindowViewModel` / `SettingsWindow.axaml` / 三份 `strings.*.json`）与 5 个新测试文件全部自动合并成功。
  - **RELEASE_NOTES.md 解法**：HEAD 侧是长版、main 侧是 `fc1dba74` 的精简定稿 ⇒ **三块全取 main**，只在「界面 / UI」里把 HEAD 独有的两行（「文件名模板可以一键插入占位符」+ 英文对应行 + `InsertPlaceholder.png` 配图）补回。判据：`git show v0.5.7:RELEASE_NOTES.md | Select-String '插入占位符'` 命中 0，而 `Controls/PlaceholderInsertButton.cs` / `Models/PlaceholderInsertion.cs` 及其两个测试文件都在 tag 里 ⇒ 属**已发版内容的说明缺漏**，补上是修正而非新增。
  - **PROGRESS / detail 解法**：两侧各 4 条 / 3 条，同月撞同一插入点 ⇒ **两侧全留**并按「新→旧、同日按提交时间从晚到早」重排成 8 条（11-25 字体预览 17:11 → 11-25 面包屑下划线 16:59 → 11-25 面包屑宽度折叠 16:13 → 11-24 预设名 i18n → 11-24 解压窗路径框 → 11-23 解压设置页 17:54 → 11-23 自适应规则名 17:43 → 11-23 合并 beta 16:58）。
  - **补写两侧都缺的条目**：`docs/PROGRESS.md` HEAD 版 0 命中、detail HEAD 版唯一命中是 2026-07-15 的 TabControl 历史记录（无关）⇒ 手写「面包屑段名里的下划线不再被当作助记符吃掉」条目（根因 / 探针实测 / 改法 / 绊线 / 范围排查 / 验证）。
  - **图片取胜**：`docs/images/version/v0.5.7/FileNameTemplate.png` 取 **main 版**（blob `806db9da`，HEAD 侧 `6fdb3d9e`），与「取 main 精简定稿」一致。
  - **验证**：三份文档 `bom=False` / `loneLF=0` / `loneCR=0` / `triple=0`，`RELEASE_NOTES.md` 84 条图片引用 0 断链；全仓冲突标记 0 命中；`-Task check` ok=True（0.5.8 六处 / **1553 key** 三语一致 / 12 条守卫 `failedCount: 0`）；`core` 6.9s、`avalonia` 16.2s、`tests` 5.2s、`ui-tests` 构建均 0 警告；`-Task test -Target tests` 10.5s、`-Target ui-tests` 64.4s **全绿**。
  - **教训**：合并前先用 `git show <tag>:<path>` 核对「对方版本是否已包含某条」，能避免把精简定稿误判成丢失内容；重排文档条目一律用 `List[string]` + `InsertRange` / `RemoveRange`，数组切片拼接会写错索引。

**2026-11-25** — 字体预览样本文本归一换行 + 出厂默认固化「目录树自动展开」
  - **起因**：用户说「settings.json 是我刚刚手动编辑的」——工作树里那份 `src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json` 的未提交改动出自他手，不是产物污染。diff 两处：`FontPreviewSampleText` 末尾追加一行连字样本（`== === >= <> <= !=`）、`AutoExpandTreeToCurrent` `false` → `true`。
  - **顺带查出的真缺陷**：追加那行写的是 CRLF（JSON 里是 `\r\n`），而 `PreviewViewModel.RenderFontPreview` 的折行只 `sampleText.Split('\n')`，行尾那个 `'\r'` 会被当作字符继续参与 `MeasureText` / `DrawText`。实测：`CascadiaCode.ttf` / `consola.ttf` 的 U+000D 有零宽字形（看不出问题），`arial.ttf` / `msyh.ttc` 的字形表里没有 U+000D ⇒ 画成 notdef 豆腐块（探针：`列张` 104 → `列张\r` 156 个不透明像素，多出的正好一个方块宽）。也就是说用户用微软雅黑之类的中文字体看预览时，每行尾巴会多一个方块。
  - **修法**：新增 `internal static string NormalizeFontSampleText(string?)`（`\r\n` 与孤立 `\r` 一律折成 `\n`；不含 CR 时原样返回**同一实例**，避免无谓分配），在 `RenderFontPreview` 入口先归一再用。出厂快照那行连字样本同步改成纯 `\n`（JSON 里写 `\n` 而不是 `\r\n`）。为什么在渲染入口而不是在设置页保存时归一：设置文件可能由用户手改、由旧版本写入、由安装器带入，**任何来源都可能带 CR**，只有渲染侧是唯一必经之路。
  - **出厂默认固化**：`AutoExpandTreeToCurrent` 由 `false` 改为 `true`（用户真机偏好，新装即开启）。注意这条值**只存在于内嵌快照里** —— `AppSettings` 字段初值仍是 `false`（那是「快照读不出来」的兜底路径），所以 `FactoryDefaultsTests` 新增一条专门钉快照侧的行为，断言走 `AppSettings.Load()`（沙箱、无设置文件 ⇒ 读内嵌快照）而不是 `new AppSettings()`。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/FontSampleTextNewlineTests.cs`（8 例：CRLF / 孤立 CR / 纯 LF 三种输入 → 都归一成 LF；连续空行保留；空串与 null → 空串；纯 LF 文本 `Assert.Same` 原样返回；出厂快照不含 `\r` 且确实含 `>=` 连字样本 —— 最后这条同时防止「样本被删了用例却还是绿」）。`FactoryDefaultsTests` 增 `EmbeddedDefaults_PinUserProfile_ForTreeAutoExpand`。
  - **验证**：`-Task build -Target avalonia` 35.4s 0 警告；`-Task test -Target ui-tests` 全绿（62.5s）；`-Task test -Target tests` 全绿（16.3s）；`-Task i18n` 1507 key 三语一致；`-Task check` 全绿（0.5.7 六处 / 12 条守卫）。
  - **坑（探针阶段）**：`HarfBuzzSharp.Buffer` 与 `System.Buffer` 同名，`using HarfBuzzSharp;` 后必须写全限定名（CS0104）；`SKCanvas.DrawText(ushort[] glyphs, ...)` 的重载在本项目的 SkiaSharp 版本里不存在可用签名，验字形可见性要走 `font.GetGlyphPath(glyph)` 看 `Bounds`，或直接数渲染后的不透明像素。

**2026-11-25** — 修复：面包屑段名里的下划线不再被当作助记符吃掉
  - **用户反馈**：「发现个小问题，面包屑里面会自动去除下划线"_"，你看看怎么回事。」
  - **根因**：`src/MantisZip.UI.Avalonia/Controls/PathBreadcrumb.axaml.cs` 的祖先段与末段都用 `new Button { Content = seg.Label, Classes = { "crumb" } }` 把**字符串**塞进 `Content`，而 `Button` 模板里的 `ContentPresenter` 默认 `RecognizesAccessKey = true`，会自动套一层 `AccessText` 解析菜单助记符 —— 第一个 `_` 被当作助记符前缀剥掉，后面那个字符还被提升为 Alt 快捷键。
  - **无头探针实测**（`Button.Content = "my_folder_name"`，取 `AccessText.TextLayout` 的实际 run）：`AccessText.Text` 仍是 `my_folder_name`，`AccessText.AccessKey` 却是 `f`，**实际渲染 run 为 `myfolder_name`**；把 Content 换成 `TextBlock` 则根本不生成 `AccessText`，run 文本原样。
  - **改法**：段按钮的 `Content` 一律包成 `TextBlock`（`var segmentLabel = new TextBlock { Text = seg.Label, VerticalAlignment = VerticalAlignment.Center }; var button = new Button { Content = segmentLabel, Classes = { "crumb" } };`），与已有的末段分支同形态，顺带让所有段共用同一套 `TextTrimming` 与量宽口径。不可点段本来就是裸 `TextBlock`，不受影响。
  - **回归绊线**：`tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbTests.cs` 新增 `SegmentLabel_WithUnderscores_IsRenderedVerbatim`。**断言不能看 `TextBlock.Text`** —— 它无论有没有被 `AccessText` 处理都原样，测不出缺陷；改为拼 `TextLayout` 实际渲染的 run 文本逐字比对（`TextLayout!.TextLines.SelectMany(l => l.TextRuns).OfType<TextRun>()` 拼串，需 `#pragma warning disable CS0618`）。顺带把两处按 `Content` 字符串取按钮的旧断言改成取 `TextBlock.Text`。
  - **范围排查**：全仓 i18n 里带下划线的 5 条文案（`Compress_RootName_Markdown` / `Compress_FileNameTemplate_Token_DateTime` / `Compress_FileNameTemplate_Placeholder` / `Compress_FileNameTemplate_Markdown` / `LogPrivacyHelp_Markdown`）都不走 `Button.Content` 的字符串路径（模板占位符示例在 `Watermark`、`datetime` 提示在 `MenuFlyout` 的 `Header` 里包 `TextBlock`），故只有面包屑这一处受影响。
  - **验证**：`avalonia -c Release --no-incremental` 0 警告；`PathBreadcrumbTests` 17 例全绿；全量 `ui-tests` **1009 通过 / 3 跳过 / 0 失败**；`-Task check` 0.5.8 六处 + 1532 key + 12 守卫全绿；`RELEASE_NOTES.md` v0.5.8「修复 / Fixes」补中英两条（83 条图片引用 0 断链）。

**2026-11-25** — 修复：面包屑按「实际宽度」折叠，不再按段数硬折（`PathBreadcrumb`）
  - **用户反馈**：「面包屑导航的长路径截断，现在似乎是按照层数而非长度截短的，导致会把层数较多但是较短的路径截短，而层数较少但是较长的却不会截短。你先看看，然后跟我讨论。」
  - **根因一（主因）**：`src/MantisZip.UI.Avalonia/Controls/PathBreadcrumb.axaml.cs` 里的 `public int MaxSegments { get; set; } = 6;` 只在**数段数**，与可用宽度毫无关系；5 个宿主（解压/压缩设置窗、文件选择器、`QuickPathPicker`、`ArchiveContentView`）没有一个改过它。
  - **根因二（取证新发现）**：不折叠时也**没有任何溢出保护** —— `SegmentsPanel` 是横向 `StackPanel`，测量拿无限宽、子项永不自缩，外层 `UserControl ClipToBounds="True"` 直接硬切，用户看到的是**残缺的真实段名**（比折叠更误导）。
  - **真机取证四用例**（解压设置窗，面包屑可用宽度约 730px）：A `E:\mzbcA\a\b\c\d\e\f`（8 段 20 字符）被白折成 6 段、白扔约 520px；B/C（5 段 90/103 字符）不折叠正常；D（5 段 101 字符全大写）**溢出被硬切**成 `GGGG…HHHH` 缺尾无省略号 —— D 的字符数比 C 少却溢出，证明**连字符数都不可靠，只有实测像素才准**。
  - **改法**：①删掉 `MaxSegments` 属性与 `Fold(...)`，改为 `FitToWidth(segments, available)`：`Shell.Bounds.Width` 减内边距当可用宽度，逐段 `Measure` 量宽（**必须先把视图挂进 `SegmentsPanel` 再量** —— 脱树的 `Button` 还没应用控件模板，`Measure` 恒得 0，会全部算成放得下），放得下全显示、放不下则留首段 + `…` + 末尾能塞下的若干段；②`Shell.SizeChanged`（宽度真的变了才重排）接上重算，窗口缩放跟着变；③末段（当前目录）自己都超宽时改 `TextTrimming.CharacterEllipsis` 自省略，不再靠 `ClipToBounds` 硬切；④`…` 的 ToolTip 从「复述第一个被隐藏段的路径」改为「已隐藏 N 个路径段」（新增 i18n key `Breadcrumb_HiddenSegments`，三语 1531 → **1532 key**）。
  - **用户三点拍板**（回答「1，不留。2，你决定。3，修」）：`MaxSegments` 不留；末段省略方式由我定（选 `CharacterEllipsis`，保留开头最符合直觉）；`…` 的 ToolTip 顺手修。
  - **回归绊线**（`tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbTests.cs`，删掉按段数折叠的旧用例，改为 6 条）：深而短不折叠 / 宽而浅必折叠 / 折叠后 ToolTip 报隐藏段数 / 末段超宽自省略 / 拉宽后重新放开 / 拉窄后重新折叠；后两条专钉「只在 `Path` 变化时重算」这个旧缺口。ToolTip 用例的期望隐藏数**由「总段数 - 可见段数」推出**而不是写死，避免字体或紧凑度档位变化时假红。
  - **验证**：`avalonia -c Release --no-incremental` 0 警告；`PathBreadcrumbTests` 16 例全绿；全量 `ui-tests` **1008 通过 / 3 跳过 / 0 失败**；`-Task check` 版本 0.5.8 六处 + **1532 key** 三语一致 + 12 条守卫全绿。
  - **真机复验**：A 现在完整显示 `E: › mzbcA › a › b › c › d › e › f` 且只用约 300px；B 不再被截；D 折成 `E: › … › GGGG…HHHH…`（末段自省略、不再硬切）；窗口拉宽到 1546px 后 D 自动展开、拉窄回 1226px 再折。
  - **踩坑**：①无头测试里**宽度依赖实测 Bounds**，`Show()` 之后必须 `Dispatcher.UIThread.RunJobs()` + 再 `UpdateLayout()`，否则断言看到的是「还没折」的中间态；②`SetWindowPos` 给小于窗口最小宽度的尺寸会被忽略（`MinWidth` 生效），想验「拉窄后重新折叠」只能靠无头测试或拉宽方向；③`-Task build -Json` 的 JSON **没有** `diagnostics` 字段且 `tail` 可能为空，定位编译错误要直接 `dotnet build <csproj>` 再 `Select-String "error "`。

**2026-11-24** — 内置过滤预设名改为 i18n 键（`NameKey` + `Key`）
  - **起因**：用户在自适应规则名改完后追问「自带的『文件过滤规则』是否需要做同样的修正」。查证：`src/MantisZip.Core/FileFilter/FileFilterPreset.GetBuiltInPresets()` 的 8 条内置预设名是中文硬编码，`src/MantisZip.UI.Avalonia/Controls/FileFilterEditor.axaml.cs` 的 `RebuildDisplayItems()` 直接 `DisplayName = p.Name` ⇒ 英文/繁中界面下预设下拉仍是「📷 仅图片」等中文。
  - **为什么不能照抄自适应规则那套**：`AdaptiveOverrideRule` 的做法是「`Name` 清空、只留 `NameKey`」，但 `FileFilterPreset.Name` 在本类型里**兼任运行期标识** —— `FileFilterEditor` 用 `Preset?.Name == autoSelectName` 回找选中项、用 `Name` 判基底预设是否还在、把 `preset.Name` 存进 `_basePresetName` 作为「当前基底」。若把 8 条内置预设的 `Name` 全部清成空串，这些比对会全部命中空串 ⇒ 下拉永远停在第 1 条（「— 无 —」），且不报错、构建与门禁都发现不了。
  - **做法**：① Core 的 `FileFilterPreset` 新增 `NameKey`（i18n 键，用户预设恒 null），`GetBuiltInPresets()` 8 条改成 `new(string.Empty, criteria, isBuiltIn: true) { NameKey = "FileFilter_BuiltInPreset_XXX" }`；② 新增 `[JsonIgnore] public string Key => NameKey ?? Name;` 承担标识职责（**不序列化**：它是计算值，写进 settings.json 只会在改名后变成过期快照）—— 凡是「这是哪一个预设」的判定一律改用它；③ 显示名在 UI 层算，`FileFilterEditor.DisplayNameOf(preset) => string.IsNullOrEmpty(preset.NameKey) ? preset.Name : LocalizationManager.T(preset.NameKey)`，用户输入的名字是**数据**不翻译；④ `ToString()` 也改成 `NameKey ?? Name`（Core 不引用 UI 的 `LocalizationManager`，解析交给调用方）。
  - **临时预设名的坑**：原先 `var tempName = _basePresetName + modifier;` 拼的是名字；换成 Key 之后会拼出 `FileFilter_BuiltInPreset_Image（已修改）` 这种 i18n 键，所以改成 `DisplayNameOf(basePreset) + modifier`。同时补了更新分支的 `_tempPresetItem.DisplayName = tempName;`（原先只更新 `TempCriteria`，切语言后临时名会停留在旧语言）。
  - **不需要的两件事**：① **不用迁移/版本号** —— 内置预设从不落盘（`AppSettings.FilterPresets` 只存用户预设，两处构造点都走 `new FileFilterPreset(name, filter)` 默认 `isBuiltIn: false`）；② **不用 `OnCultureChanged` 钩子** —— `FileFilterEditor` 的固定文案在构造函数里一次性赋值、本就没有语言切换处理，内置名在每次 `RebuildDisplayItems()` 现算，而对话框每次打开都新建控件。
  - **三语新增 8 个 key**（`FileFilter_BuiltInPreset_{Image,Audio,Video,Document,Archive,LargeFile,ThisMonth,ExcludeTemp}`），emoji 留在值里（与 `Preview_EntryNeedsPassword = 🔒 …` 先例一致）；繁中术语对齐既有 `FileFilter_Audio=音訊`、`FileFilter_Video=視訊`、`FileFilter_Document=文件`、`FileFilter_Archive=壓縮檔`。key 数 1499 → 1507。
  - **测试（此前 `FileFilterPreset` / `FileFilterEditor` 一条用例都没有）**：Core 侧新增 `tests/MantisZip.Tests/Utils/FileFilterPresetNamingTests.cs` 6 例（内置必带 `NameKey` 且 `Name` 空串 / 8 个键互不重复 / 用户预设 `Key` 回落 `Name` / 内置 `Key` 取 `NameKey` / `ToString()` 不泄漏中文 / 8 条过滤语义未变）；UI 侧新增 `tests/MantisZip.UI.Avalonia.Tests/FileFilterPresetNamingUiTests.cs` 6 例（下拉显示本地化名 / 条目带 Key 而非显示名 / 选内置预设后按 Key 回找得到同一条 / 内置之间来回切换选中不丢 / 用户预设原样显示并按名字识别 / 改过滤条件派生的临时预设名用本地化名前缀且 `SourcePresetName` 是键）。
  - **测试写法教训**：选中内置预设后 `FileFilterEditor` 会在 `PresetCombo_SelectionChanged` 里调 `RebuildDisplayItems(autoSelectName: preset.Key)` **重建整个列表**，`combo.SelectedItem` 换成新实例（内容是同一份，`Assert.Same` 却会失败，且失败信息里两者 `ToString()` 一模一样、极难看出原因）⇒ 断言一律比较 `Preset?.Key`，也不能复用选中前抓的 `PresetItem` 列表；每次都要从 `combo.ItemsSource` 重新取条目按 `Key` 挑。
  - **验证**：`-Task build -Target core` / `-Target avalonia` 0 警告；`-Task test -Target tests` / `-Target ui-tests` 全绿；`-Task i18n` 1507 key 三语一致；`-Task check` 全绿。

**2026-11-24** — 交互：解压窗去掉重复的整条路径框，面包屑支持「不存在则建目录」，KI-022 落点统一
  - **用户指令**：「你看解压窗口上面还有一个完整的路径，它跟面包屑导航重复。之前保留他的目的现在应该已经被包内根目录覆盖了，你看它是不是可以去掉了？跟我讨论。」随后三问确认：「不存在的目标目录」→ 让面包屑支持输入不存在路径并询问是否创建；KI-022 两个入口 → 同批改成传父目录；`CurrentPathText` 灰色全路径 → 一起删。
  - **为什么删**：同一页里同一条路径有三个显示面（整条文本框 / 面包屑地址栏 / 选择器列表上方的灰色全路径）。`git log -S DestinationPathBox` 只有 `f82852de` 一笔，是内嵌改造时新写的，不是从旧 `QuickPathPicker` 继承；压缩窗**从来没有**整条输出目录文本框，解压窗这一行属不对称遗留。`docs/progress-avalonia-detail.md:13` 当年写的理由是「这三样回答的都是『解压到哪』」，只说同属一页、未要求两条编辑入口。
  - **改动**：①`src/MantisZip.UI.Avalonia/Dialogs/ExtractSettingsWindow.axaml` 输出页 `RowDefinitions="Auto,Auto,*"` → `"Auto,*"`，删 `TextBox x:Name="DestinationPathBox"` 与灰字 `Extract_OutputPickerHint`，选择器 `Border` 上移一行并加 `Margin="0,6,0,0"`，`DestinationPicker` 加 `AllowCreateMissingFolder="True"`；②`src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml` 的 `OutputPicker` 同样打开该开关；③`Controls/CustomFilePickerControl.axaml(.cs)` 删 `CurrentPathText` 与 3 处赋值（`NavigateTo` / `Back_Click` / `Forward_Click`），外层 `Grid RowDefinitions="Auto,*"` 改 `<Grid>`；④`PathCrumbs.NavigateRequested` 处理从两分支扩成三分支（已存在→导航 / 是文件→确认 / 否则按开关询问建目录），新增 `RequestCreateMissingFolder` / `CreateMissingFolderAsync` / **`public bool TryCreateDirectory(string path, out string? error)`**（抽成公开方法的理由：让「询问→建目录」链里唯一有副作用的一步能脱离弹窗被测试）；⑤面包屑输入不存在的路径**不做「像不像目录」的猜测** —— 带点的文件夹名很常见，猜错会拦掉合法输入。
  - **KI-022 收口**：`src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.Extract.cs` 的 `var defaultDest = Path.Combine(parentDir, Path.GetFileNameWithoutExtension(CurrentArchivePath));` → `var defaultDest = parentDir;`；`src/MantisZip.UI.Avalonia/Services/DragDropService.cs` 的 `var initialPath = Path.Combine(...)` → `var initialPath = parentDir;`。两处都留注释说明「那一层由 RootMode（默认 SMART_WRAP）负责，再拼一次就解出两层」。`docs/KNOWN_ISSUES.md` 的 KI-022 移到档案区并标「已修复（2026-11-24）」。
  - **i18n**：新增 `Picker_CreateMissingFolderTitle` / `Picker_CreateMissingFolder` / `Picker_CreateMissingFolderFailed`（三语），删除已退休的 `Extract_DestinationPlaceholder` / `Extract_OutputPickerHint`，`ExtractSettingsViewModel.LocalizedStrings` 白名单同步 → 净 **1531 key**（三语一致、`issueCount: 0`）。
  - **回归绊线**：`ExtractSettingsTabLayoutTests.OutputTab_GridRowsMatchHighestRowIndex` 的 `expectedRowCount` 3 → **2**；新增 `OutputTab_HasNoExtraPathTextBox`（页内不含 `DestinationPathBox`，且 `<TabItem>` 内 `CustomFilePickerControl` 之前不含 `<TextBox`）；`CustomFilePickerNewFolderTests` 新增 4 例（多层一次建出 / 已存在幂等 / 空白路径报 `Picker_NewFolderNoPath` / `AllowCreateMissingFolder` 默认 false）；新建 `ExtractDefaultDestWiringTests` 5 例（源码文本级守卫，正则禁止 `Path.Combine(parentDir, Path.GetFileNameWithoutExtension` 在两个入口复现）。**红绿验证**：把 `initialPath` 临时改回 `Path.Combine(...)` ⇒ 立即 2 例失败，还原后 5 例全绿。
  - **验证**：`avalonia -c Release --no-incremental` 32.3s 0 警告；`tests` 13.0s 通过；`ui-tests` 全量 **1004 通过 / 3 跳过 / 0 失败（49s）**；`-Task check` = 0.5.8 六处 / 1531 key / 12 守卫 `failedCount: 0`。
  - **真机核对**（`--extract shots.zip`，pid 29708）：输出页只剩标题 + 面包屑 + 选择器（列表上方灰色全路径消失，选择器占满剩余高度）；面包屑末段点击进编辑态 → 粘贴 `…\newtarget\deep` → 回车 → 弹「文件夹不存在 / 该文件夹尚不存在：… / 是否现在创建？」，点「是」后 `Test-Path …\newtarget\deep` = True 且面包屑与预览根节点同步到 `deep`；点「否」则目录未创建、界面无变化；「添加压缩包」页同样输入不存在路径**不弹询问**、目录未创建（开关未开）。
  - **踩坑**：①`-like `"Preview…"*`` 之类匹配要带前后通配（行首有缩进）；②模态框是**独立 hwnd**，`CopyFromScreen` 前必须 `SetWindowPos(HWND_TOPMOST)` + `BringWindowToTop` + `SetForegroundWindow`，只调 `SetForegroundWindow` 会截到被主窗盖住的空白；③按钮按下不能靠猜比例两次——脚本里先 `DwmGetWindowAttribute` 取实时框再按 (0.368w / 0.559w, 0.815h) 定位；④`SendKeys` 逐字符打长路径会丢字，改用 `Set-Clipboard` + `^a` + `^v` 才稳。

**2026-11-23** — 交互：解压设置窗新增「解压设置」页，行为类选项从「输出设置」搬出
  - **用户指令**：「解压窗口加一个"解压设置"tab，把"输出设置"里面文件冲突等移动到这个新tab里面，跟压缩端一致。你看看有哪些应该移进去，哪些不应该」
  - **为什么搬**：输出设置页塞了四张常驻卡（目标目录 / 冲突策略 / 完成后行为 / 压缩包顶层目录），第 2 行是弹性的目录选择器 —— 与压缩端 2026-11-17（冲突策略 + 完成后行为）和 11-18（包内根目录）是同一个病：常驻卡吃满高度后选择器只剩几十像素。新页是 `ScrollViewer`，窗口再矮也只是滚动，不挤压任何控件。
  - **搬进「解压设置」页**（`ExtractSettingsWindow.axaml` 新增 `TabItem x:Name="ExtractOptionsTab"`，插在第 3 位）：① 文件冲突策略下拉（6 档：询问 / 覆盖 / 仅更旧时覆盖 / 仅更小时覆盖 / 重命名 / 跳过，`x:Name="ConflictActionCombo"`）；② 「解压后打开文件夹」（`OpenFolderAfterCheck`）；③ 「解压后将原压缩包移入回收站」（`DeleteArchiveAfterCheck`）；④ 「压缩包顶层目录」四态下拉（`ExtractRootModeCombo`，含裁剪说明灰字）。前两项 + 第三项合成一张卡（与压缩端「冲突策略 + 完成后行为」同构），顶层目录单独一张卡。
  - **留在「输出设置」页**：目标目录标题、可直接编辑的路径框（`DestinationPathBox`）、内嵌 `CustomFilePickerControl`（`DestinationPicker`）。理由：这三样回答的是「解压到哪」，是本页唯一职责；且选择器是唯一需要弹性的行。输出页 `Grid.RowDefinitions` 从 4 行收回 **3 行**。
  - **为什么不并「加速」页**：并行度是性能选项而非解压行为；压缩端对话框没有对应页，两边本来就不对称，硬并在一个页里会让「解压设置」变得很长、需要滚动。
  - **页签次序为什么是第 3 位**：镜像压缩端「输出设置 → 添加文件 → 压缩设置 → 密码 → 注释 → 文件过滤」的「先定产物、再定输入、再定行为」次序 —— 解压端就是「输出设置 → 添加压缩包 → 解压设置 → 文件过滤 → 加速」。
  - **i18n**：新增 `Extract_TabOptions`（解压设置 / Extraction / 解壓設定），插在 `Extract_TabAddArchives` 之后，三份 json ⇒ **1530 key**；`ExtractSettingsViewModel` 的 `LocalizedStrings` 白名单同步登记（漏登记会让页签只剩图标没有文字）。
  - **回归绊线**：新建 `tests/MantisZip.UI.Avalonia.Tests/ExtractSettingsTabLayoutTests.cs`（6 例，与 `CompressSettingsTabLayoutTests` 同构）—— 页签可解析且两页都在、四张行为卡都在新页、输出页只剩目标目录、四个 `x:Name` 全文件唯一、输出页 Grid 行数 = 3 且 `Grid.Row` 最大值不越界。`ExtractSettingsWindowEmbeddedPickerTests` 的页签计数从 4 改 5。
  - **测试踩的两个坑**：① 首版行数断言只认 `<RowDefinition Height="…" />` 元素写法，而解压窗用的是简写 `RowDefinitions="Auto,Auto,*"` ⇒ 数到 0 条直接红；改成两种写法都支持的 `CountRowDefinitions` 辅助方法。② `CompressSettingsViewModelRootNameTests.ExampleText_EmptyInputFallsBackToArchiveName` 是**本机配置依赖的偶发失败** —— 它读真实 `settings.json`，出厂默认把 `FileNameTemplateDialog` 设成 `{name:auto}` 后包名来自模板渲染（`report`）而不是落点目录名，断言写死目录名就会飘。改用 `AppSettingsTestSandbox` 并把断言换成「根名 == `vm.OutputFileName`」这条不变量，另补一条「文件名模板留空时回落到落点目录名」的用例把两条路径都钉住（13 例全绿）。
  - **验证**：`avalonia -c Release --no-incremental` ✅ 70.3s 0 警告；`ui-tests` 全量 **997 例（994 通过 / 3 跳过 / 0 失败）41s**；`tests` 全绿；`i18n` 1530 key 三语一致；`check` 12 条守卫 `failedCount: 0`；`RELEASE_NOTES` 未动（本轮不属用户可见的发布级差异，待 v0.5.8 章节统一维护）。
  - **真机核对**：`--extract %TEMP%\mz-tabqa\shots.zip` 打开对话框，输出页只剩目标目录 + 选择器（选择器明显变高）；点「解压设置」页签可见两张卡（冲突策略 6 档下拉 + 两个勾选框；压缩包顶层目录下拉 + 说明灰字），布局与压缩端「压缩设置」页同构。截图存 `%TEMP%\tab-out-1.png`、`%TEMP%\tab-opts.png`。现场已 `Stop-Process` 并从 `%TEMP%\settings.bak-tab.json` 还原 settings.json。

**2026-11-23** — 自适应规则名改为 i18n 键（`NameKey`）+ 三处同屏缺陷
  - **起因**：用户问「`Resources/Defaults/settings.json` 里 `AdaptiveOverrides` 的 `name` 字段是中文，切到英文时也显示中文吗？」—— 是，会。`Views/SettingsWindow.axaml:369` 直接 `{Binding Name}`，名字来源（`AppSettings.GetDefaultAdaptiveOverrides()` 与内嵌 json）都是中文硬编码，三语里没有任何对应的翻译键。对照：同一份出厂快照里命名预设名反而是英文（`Auto Name` / `Name & Date`），两套相反策略。
  - **方案（用户提出）**：`AdaptiveOverrideRule` 新增 `NameKey`（内置名的 i18n 键）。非空时界面显示该键的本地化文本并忽略 `Name`；为空则显示用户自己写的 `Name`。字段名用 `NameKey` 而不是 `NameIn`，后缀表明要往 `LocalizationManager.T()` 里传。
  - **显示层放在 VM 而不是 XAML 转换器**：`AdaptiveOverrideRuleViewModel.DisplayName => string.IsNullOrEmpty(NameKey) ? Name : LocalizationManager.T(NameKey)`，`OnCultureChanged` 里 `foreach (var rule in AdaptiveOverrides) rule.NotifyDisplayName();`。转换器每次求值都要重建，且拿不到切语言的时机。
  - **改名的判定是「比一下」而不是「有输入就清」**：`Dialogs/EditAdaptiveRuleDialog` 新增 `NameChanged` 属性，`Ok_Click` 里 `!string.Equals(name, _originalName, Ordinal)`。用户打开编辑框什么都没改就点确定 ⇒ `NameChanged = false` ⇒ 调用方保留原 `NameKey`，出厂规则继续跟随界面语言；只有真的改了名才 `NameKey = null; Name = 用户输入`。另一种实现（只要文本框有内容就清 `NameKey`）会把出厂规则悄悄固化成当时语言下的那个名字。
  - **迁移必须按格式 ID 判，不能按名字**：`IsLegacyDefaultOverrides` 原先用 `rules.FirstOrDefault(r => r.Name == name)` 比对中文名，用户改一个名就再也识别不出「这还是旧默认集」，永远失去升级。改成按格式 ID 集合匹配（用 `remaining` 列表依次摘除，不依赖顺序与名称）。新增 v1 → v2 迁移 `ConvertDefaultRuleNamesToKeys`：把名称仍是六个出厂中文名的规则换成对应 `NameKey`（用 `LegacyDefaultRuleNameToKey` 映射，含「仅存储格式（迁移）」），已有 `NameKey` 的跳过、用户自建名不受影响；`AdaptiveOverridesDefaultsVersion` 1 → 2。为什么要升版本号：11-22 之前已经升过一次 v1 的用户，硬盘上是「v1 六类 + 中文名」，只有新版本号能让迁移为他们再跑一次。
  - **同屏缺陷 ①「恢复默认」名不副实**：`SettingsWindowViewModel.ResetDefaults`（`61bc1bab` 引入）只是 `foreach (var rule in AdaptiveOverrides) rule.Enabled = false;` —— 按钮叫「恢复默认」，实际把规则全禁掉。改为 `RestoreFactoryRules()`（`internal`，便于单测直接验证）重建 `AppSettings.GetDefaultAdaptiveOverrides()`，并加确认框 `Settings_AdaptiveOverrides_ResetDefaultsConfirm`（会清掉用户自建规则）。
  - **同屏缺陷 ② 编辑标题永远是「添加规则」**：`EditAdaptiveRuleDialog` 的 `DialogTitle` / `PromptText` 都取 `Settings_AdaptiveRules_AddTitle`，三语里 `Settings_AdaptiveRules_EditTitle`（「编辑规则」）全仓零引用。改为构造时写「添加规则」、`SetExistingValues` 里写「编辑规则」；因 `AvaloniaObject.OnPropertyChanged(string)` 不是公开 API、`INotifyPropertyChanged` 显式实现也不可直调，标题与说明行直接写入 `Title` 与 `PromptBlock.Text`（`x:Name` 出来），其余静态文案仍走绑定。
  - **同屏缺陷 ③ 深色主题黑字 + 硬编码 tooltip**：`PopulateFormats` 里 `Foreground = Brushes.Black` 在深色主题下不可读（规则 4），改用 `ResolveThemeBrush("ThemeTextPrimaryBrush")`（`TryFindResource`，缺失返回 null 走继承色）；`Views/SettingsWindow.axaml` 四处 `ToolTip.Tip="编辑"/"删除"` 硬编码中文（规则 13），改为绑 VM 属性（`EditTooltipText` / `DeleteTooltipText` / `FormatEditTooltipText` / `FormatDeleteTooltipText`），并纳入切语言刷新。
  - **三语新增 13 个 key**（1486 → 1499）：`Settings_AdaptiveRuleName_{Image,Video,Audio,Archive,Font,Document,MigratedStoreOnly}`（繁中按 zh-TW 既有术语：圖片/視訊/音訊/壓縮檔/字型/文件）、`Settings_AdaptiveRules_{EditTooltip,DeleteTooltip}`、`Settings_FormatCatalog_{EditTooltip,DeleteTooltip}`、`Settings_AdaptiveOverrides_ResetDefaultsConfirm`、`Settings_AdaptiveRules_NamePlaceholder`。
  - **顺带修日志里的空名字**：`src/MantisZip.Core/Utils/AdaptiveRuleMatcher.cs` 的两处 `CoreLog.Trace` 原先直接打印 `rule.Name`，出厂规则改成 `Name` 留空后日志会打出 `rule ''`（匹配到哪条规则再也看不出来）。改成 `string.IsNullOrEmpty(rule.Name) ? rule.NameKey ?? "?" : rule.Name`，诊断日志保持可读。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/AdaptiveRuleNamingTests.cs` 新增 5 例（新增模式标题「添加规则」/ 编辑模式「编辑规则」/ 没改名不算改名 / 改名算改名 / 首尾空白不算改名）；`AdaptiveSettingsUiTests` 增 4 例（默认集只用 NameKey 且顺序固定、改名不影响旧默认集识别、v1 中文名迁移成键名、规则显示名走 NameKey 或用户 Name），并把三处 `AdaptiveOverridesDefaultsVersion` 断言从 1 改 2、迁移规则断言从中文名改 `NameKey`；`AppSettingsJsonContextTests` 的往返用例改用 `NameKey` 并断言 `Name` 为空。
  - **测试教训**：`RuleDisplayName_FollowsLanguageSwitch` 一开始真的去切 `LocalizationManager.CurrentLanguage`，全量跑时炸在 `PathBreadcrumb.OnCultureChanged`（全局事件会触到别的用例挂接的控件）。改为只断言 `NotifyDisplayName()` 发出 `DisplayName` 的变更通知，文案解析另由独立用例覆盖 —— **全局单例不改状态**这条同样适用于语言，和规则 24 的沙箱思路一致。
  - **验证**：`-Task build -Target core` / `-Target avalonia` 0 警告，`-Task test -Target tests` 1214 例、`-Task test -Target ui-tests` 944 例全绿，`-Task i18n` 1499 key 三语一致，`-Task check` 全绿。

**2026-11-23** — 合并 beta 到 alpha（出厂默认模板与设置 + 预设气泡/向导首启/测试隔离 + 预览与多选修复 + 两守卫）
  - **用户指令**：「我在beta分支做了很多修复，在远程端没有拉取下来，请你拉取beta分支并合并到alpha分支，并帮我处理冲突。」
  - **拉取先踩了一脚（必留）**：`git fetch origin` 报 `Failed to connect to github.com port 443 via 127.0.0.1 after 2052 ms`。根因不是网络，而是仓库 `.git/config` 里 `http.proxy` / `https.proxy` 都指着 `socks5://127.0.0.1:10090`，而该端口没有监听（`Test-NetConnection` False、`Get-NetTCPConnection -State Listen` 无匹配）。解法是**单次命令内清空代理**：`git -c http.proxy= -c https.proxy= fetch origin beta alpha`，不要去改 `.git/config`。直连可达（`Resolve-DnsName github.com` → `20.247.166.64`）。
  - **beta 侧 11 笔**（merge-base `13b581ce`）：`b1bb5635` 已选源文件显示文件名 + 复制路径、`33840af7` 设置读写改测试沙箱、`70655700` 命名预设并进模板行、`6be66f87` 补齐两个从未定义的主题画刷 + `resourcekeys` 守卫、`9f7b215b` AGENTS.md 修 4 处过期表述 + 规则 24/25、`bf7e35e2` 门面文档时效性守卫 `agentsdoc`、`b7d168f4` 预设结果改锚定气泡、`87f7d0a9` 出厂默认命名模板 + 删「保留源扩展名」开关、`be7eac09` 发布说明、`4e32f2e2` 修设置、`4cce044e` 气泡常驻 + 向导首启落盘 + 测试数据目录隔离。
  - **6 个文件冲突的解法**：
    - `docs/PLAN.md`：「最后更新」取 beta 的 2026-11-23，**版本号仍取 alpha 的 0.5.8**（beta 侧写的是 0.5.7，它落后）；「进行中」章节标题按两侧行数合并成「7 条计划（4 条已排入 v0.5.x，3 条待排 / 已在做）」。
    - `docs/PROGRESS.md` / `docs/progress-avalonia-detail.md`：两侧全留、按「同月从新到旧、同日按提交时间从晚到早」重排 —— beta 的 11-23 / 11-22×2 / 11-21 / 11-19×2 / 11-18 在前，alpha 的 11-18（包内根目录卡 / 合并 beta / 根名模板）在后；用 `List[string]` 按「已知行区间 + 逐条 Add」重组，比逐段文本替换可靠（本轮第一次用数组切片拼接时把索引算错，得多补了两次修单字符行）。
    - `Services/CompressSession.cs`、`Services/ResultPreviewService.cs`（2 处）、`ViewModels/CompressSettingsViewModel.cs`：**统一采用 beta 的删除**。`87f7d0a9` 把「保留源扩展名」开关连根拔掉 —— `CompressRequest.KeepOriginalExtension`、`CompressEngineOptions` 位置参数 record 的对应项、`CompressPathPlanner.ComputeArchiveName/ComputeOutputPath/PlanSeparate` 的 `bool keepOriginalExt` 形参全已不存在；alpha 侧的冲突行里还带着 `KeepOriginalExtension = settings.EngineOptions.KeepOriginalExtension` 与 `keepOriginalExtension` 实参，一并抹掉，**只保留 alpha 的 `RootMode` / `WrapRoot` 值语义**（`CompressSession.BuildRequest` 现为 `RootMode` / `WrapRoot` 紧跟 `PreserveDirectoryRoot`，`FileNameTemplate` / `TemplateTimestamp` 在其后）。
  - **自动合并成功但需要留意**：beta 的出厂默认（`Resources/Defaults/settings.json` 117 键，内含 `{name:auto}` 与两条预设）与 alpha 的根目录三键（`CompressRootMode` / `CompressRootName` / `ExtractRootMode` / `SmartExtractRootMode`）**共存无冲突** —— 内嵌快照缺这些键时自动保留 C# 字段初值，不需要 merge 逻辑；`AppSettingsJsonContext` 只为 `AppSettings` 与 `FileNameTemplatePreset` 登记源生成，`RootDirectoryMode` 枚举无需单独登记。
  - **验证**：`core` 8.7s / `avalonia --no-incremental` 19.6s / `tests` 8.2s / `ui-tests` 构建 0 警告（测试项目只有存量 32 条 xUnit 告警）；`-Task test -Target tests` 11.1s、`-Target ui-tests` 51.4s **全绿**；`-Task i18n` **1529 key** 三语一致（`Settings_Compress_KeepExt` 随开关删除而消失）；`-Task check` 版本 0.5.8 六处 + **12 条守卫** `failedCount: 0`（新增 `resourcekeys` / `agentsdoc` 两条）。
  - **教训**：`git config --get-regexp proxy` 应该成为拉取失败时的第一反应 —— 代理配在仓库里时，「网络不通」的报错和真实网络问题长得一模一样。

**2026-11-23** — 预设气泡失败提示常驻（计时器重同步）+ 安装向导选择首启落盘 + 测试数据目录彻底隔离
  - **起因**：用户「按你的建议来吧」—— 我在 11-22 那批提交（`6be66f87`…`4e32f2e2`）里审出三处问题，按严重度排了这个顺序。
  - **① 失败气泡 1.6 秒就消失**：`Controls/TemplatePresetPicker.axaml.cs` 的 `SyncMessagePopup`（消息变化时调）内部按 `IsMessageError` 决定「常驻还是起 `DispatcherTimer` 自动收起」，而两个宿主（`CompressSettingsViewModel.SaveTemplatePreset`、`SettingsWindowViewModel.SetPresetMessage`）的赋值顺序都是**先** `Message` **再** `IsMessageError` ⇒ 设消息那一刻标志还是上一次的 `false`，失败消息被当成功消息起了计时器；标志随后到位只走到 `IsMessageErrorProperty` 分支的 `UpdateMessageIcon()`，没有任何人停表。修法是让该分支也调一次 `SyncMessagePopup(Message)`（内部先 `StopMessageTimer()` 再按新标志决定）。探针复现：先 flag 后 message ⇒ 2.2s 后仍开；先 message 后 flag（真实顺序）⇒ 已收起。既有 `ErrorMessage_StaysUntilHostClearsIt` 只 `Wait(120)`，远小于 1600ms 所以一直绿。
  - **② 气泡用例改成真等待**：`tests/MantisZip.UI.Avalonia.Tests/TemplatePresetPickerTests.cs` 给 `Show(...)` 加 `TimeSpan? successDuration`，失败态用 150ms + `Task.Delay(600)` + `Pump()` 断言仍开；新增 `SuccessMessage_AfterErrorMessage_StillClosesItself` 钉住「错误之后来成功消息，计时器必须重启」（原来错误消息起表后立即 `StopMessageTimer` 只在消息变化时才发生，同一条成功消息值不变会一直开着）。无头宿主里 `DispatcherTimer` 不自行到期，`Task.Delay` + `Dispatcher.UIThread.RunJobs()` 能驱动它 —— 这条经验修正了 11-21 写的「无头里计时器无法验证、只能直接调 `DismissMessageNow()`」。
  - **③ 向导选择第二次启动丢失**：`Models/AppSettings.cs` 的 `CreateWithDefaults()` 现在 `ApplyInstallChoices` 返回 choices 路径 → `ApplyMigrations` → `if (choicesFile is not null && settings.SaveTo(EffectiveSettingsFile)) TryDeleteInstallChoices(choicesFile)`。`ApplyInstallChoices` 自己不再删文件（签名 `void` → `string?`）。为什么必须落盘：启动路径只 `Load()` 不 `Save()`（全仓无退出保存，唯一的自动写盘是 `TryScheduleStartupUpdateCheck` 里联网成功那次），所以「读完即删」等于把唯一的来源丢掉 —— 离线 / `UpdateCheckFrequency = Never` / 装完立刻关掉的用户第二次启动就退回 `zh` + `System`。
  - **④ 数据目录隔离（Core + UI 双侧）**：新增 `src/MantisZip.Core/Utils/AppDataPaths.cs`（`internal static string Dir => _override ?? DefaultDir` + `UseIsolatedDirForTests`），`PathHistoryManager` / `FavoritePathManager` / `CoreLog` 的四个路径从 `static readonly` 改成经它现取；UI 侧 `AppSettings.DataDir` 从 `{ get; private set; }` 改成 `=> _dataDirOverride ?? _dataDir`，`UseIsolatedSettingsFileForTests` 顺带把 `_dataDirOverride` 指到设置文件所在目录，`SettingsFileScope` 改双参还原；`WindowStateManager` / `LayoutStateManager` / `RecentFilesManager` / `MetadataSettingsManager` 四个管理器的 `static readonly string ... = AppSettings.DataDir` 全改成每次现取的属性（静态字段在类型初始化那一刻就固化了真实目录，之后重定向再也管不到）。Core 测试新增 `tests/MantisZip.Tests/TestAppDataRedirect.cs`（`[ModuleInitializer]`），UI 侧 `AppSettingsTestRedirect` 追加 `AppDataPaths.UseIsolatedDirForTests(dir)`。
  - **为什么静态字段是陷阱**：`private static readonly string BaseDir = AppSettings.DataDir;` 在 `WindowStateManager` 首次被访问时求值 —— 那一刻可能早于测试设置沙箱，取到的是真实 `%LOCALAPPDATA%\MantisZip`，之后无论怎么重定向都写真实文件。这类「初始化顺序依赖」不可能靠断言兜住，只能靠写法约束（已写进 `AGENTS.md` 规则 24）。
  - **实测验证**：跑 `PathHistoryManagerTests`（11 例）前后真实 `path-history.json` 的 mtime 与 MD5 **完全不变**（修前会变）；全量 ui-tests（937 例 / 934 passed + 3 skipped）前后 `settings.json`/`settings.json.bak`/`window.json`/`recent.json`/`layout.json`/`metadata-panel.json`/`lifecycle.log`/`favorites.json`/`path-history.json`/`conflict.log`/`debug.log` **11 个文件 MD5 与 mtime 全部未变**。
  - **未重定向的留白（已核查风险低）**：`%APPDATA%\MantisZip\.masterkey` 与 `passwords.json`（`AesGcmDataProtector` / `PasswordManager`，`rg "PasswordManager\.(Save|Add|Remove|Clear)" tests` 零命中 ⇒ 测试不写）、`Services/StartupTimer.cs:80-84` 的 `startup-trace.log`（自己拼 `LocalApplicationData`，不在 `AppDataPaths` 链上）。
  - **文档同步**：`AGENTS.md` 规则 24 补「数据目录也要一起重定向」整段（含禁用 `static readonly` 固化路径的硬性要求）并把事故数字统一成 80；`docs/PROGRESS.md` / `docs/progress-avalonia-detail.md` 同日条目；`docs/ARCHITECTURE.md` 与 `.omo/plans/已完成/embedded-default-settings.md` 的「读一次即删」措辞改「落盘后才删」；`RELEASE_NOTES.md` v0.5.7 「修复」节补「安装时选的语言和主题现在真的生效了」，同时把 `installer/prebuilt/settings.json` 的「5 个已删键」订正为 3（`PickItemsPanelWidth`/`ExtractFolderPanelWidth` 仍在用）。
  - **验证**：`-Task build -Target core` / `-Target avalonia` 0 警告，`-Task test -Target tests` / `-Target ui-tests` 全绿，`-Task check` 版本 0.5.7 六处 + 三语 1486 key + 12 条守卫全绿。

**2026-11-22** — 出厂默认设置改为内嵌 JSON 快照 + 安装器只写一次性向导选择 + 测试程序集级设置沙箱
  - **起因**：用户「我希望新用户能默认就加载我刚刚修改的状态」，而光在 `CreateWithDefaults()` 里写死模板不够 —— 安装版新用户的默认值其实来自 `installer/prebuilt/settings.json`，那份文件早已腐朽；更要命的是用户自己的 `settings.json` 被跑测试冲掉过一次（「我保存的预设什么的怎么没了？」）。
  - **默认值唯一事实源改为内嵌快照**：新增 `src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json`（117 键、UTF-8 无 BOM + CRLF、2 空格缩进），csproj 里 `EmbeddedResource` + 固定 `LogicalName="MantisZip.UI.Avalonia.Resources.Defaults.settings.json"`（照 `metadata-panel.json` 先例，并从 `Resources\**` 通配里排除）。`AppSettings.CreateWithDefaults()` 现在是 `LoadDefaultSettingsTemplate() ?? CreateBuiltInDefaults()` → `ApplyInstallChoices()` → `ApplyMigrations()`：优先反序列化内嵌快照，读不出（资源缺失/JSON 损坏）才回落代码里写的最小默认值（两者核心语义必须一致：默认自适应规则 + `{name:auto}` + 两条预设）。缺键自动保留 C# 字段初值，所以**不需要任何 merge 逻辑**，维护方式就是直接改那个 json。
  - **快照内容怎么来的**：以用户当时真实的 142 键 `settings.json` 为底，删掉 25 个「机器/会话相关 + 已被取代」的键 —— 窗口几何与面板宽度（`CompressWindow*`/`ExtractWindow*`/`SettingsWindow*`/`PickerDialogWidth`/`ProgressWindowWidth`/`PickItemsPanelWidth`/`ExtractFolderPanelWidth`）、`PickerSourceTab`、`LastUpdateCheckTime`/`LastSkippedVersion`、已由 `AssocExtensions` 取代的 7 个 `AssocXxx` 与 `OpenDialogExtensions`、`AdaptiveCompressionMode`/`MultiThreadedStoreFormatIds`；模板四键写成出厂值。校验：117 键**全部**能对上真实属性（0 个未知键）。
  - **为什么删 `installer/prebuilt/settings.json`**：它与 C# 属性比对后有 3 个键已不存在（`CloseAfterCompress`/`KeepOriginalExtension`/`UseColorEmoji`）、**缺 `FileNameTemplate*` 四键**（安装版新用户根本拿不到出厂模板），另有十余处与代码初值不同的旧值（`Theme="Light"` vs `"System"`、`CompactnessMode="Compact"` vs `"Normal"`、`TextPreviewFontSize=21` vs 18、`MaxTextPreviewBytes=5242880` vs 1048576、`MaxPreviewFileSize=15728640` vs 20971520、`TextEncodingPreference=""` vs `"auto"`、`ExtractPreserveFullPath=true` vs false、`SeparateDirBaseline=true` vs false、`AutoExpandTreeToCurrent=true` vs false、`EnableDynamicMenu=true` vs false…）。两份事实源必然漂移，而这份的漂移代价是「新装用户拿到一套旧默认值」。
  - **向导语言/主题顺带修好**：`__LANG__`/`__THEME__` 占位符在 `8ea6bdb2`（2026-08-08）被换成字面量 `"zh"`/`"Light"`，可两份 iss 的 `PatchSettingsThemeAndLanguage` 仍在 `StringChange` 找占位符 ⇒ 空转两个月，用户选深色/英文安装、实际落盘浅色中文。现在两份 iss 的 `CurStepChanged` 改为「首次安装时把 `Language`/`Theme` 写成 `%LOCALAPPDATA%\MantisZip\install-choices.json`」，应用 `CreateWithDefaults()` 里 `ApplyInstallChoices()` 读一次覆盖 `settings.Language`/`Theme`，**落盘成功之后**才删除该文件（2026-11-23 修正：原先「套用完即删、但不落盘」，而启动路径从不写 settings.json，离线用户第二次启动就退回出厂默认）；有 `settings.json` 时不读（老用户机器上残留的文件不能覆盖已有设置）；解析失败静默忽略（向导选择只是锦上添花，绝不能让首启失败）。同时删掉 `PatchSettingsThemeAndLanguage` 过程（死代码）与 `[Files]` 里 prebuilt settings 那一行，`prebuilt/window.json` 保留（走 `WindowStateManager` 另一条线）。
  - **测试写真实设置这个根因**：在 `SaveTo` 临时插探针跑全量 ui-tests，80 次调用里 42 次 target 是真实 `%LOCALAPPDATA%\MantisZip\settings.json`、`_settingsFileOverride` 为 null，其中 35 次写的是「模板空、预设空」实例。来源是十几处「只 new 一个窗口/VM，`OnClosed` 就落盘」的用例（`CompressSettingsWindow.PersistGeometry` / `ExtractSettingsWindow.PersistGeometry` / `ProgressWindow.OnClosed` / `CustomFilePickerDialog.OnClosing` / `MainWindowViewModel.SaveSetting` / `SettingsWindow.OnClosed` / `AboutWindow.OnCheckClick`），全都没用 `AppSettingsTestSandbox`。不是一两个测试漏了，而是基础设施缺一层 —— 于是新增 `tests/MantisZip.UI.Avalonia.Tests/AppSettingsTestRedirect.cs`：`[ModuleInitializer]` 在程序集加载期 `AppSettings.UseIsolatedSettingsFileForTests(临时目录)`、句柄刻意不释放、`ProcessExit` 时删目录。修完再跑全量，80 次 SaveTo **全部**落在临时目录（42 次落在程序集级目录，其余是各用例自己沙箱的目录），真实文件 md5 与 mtime 都不再变。
  - **新增回归测试** `tests/MantisZip.UI.Avalonia.Tests/AppSettingsDefaultSettingsJsonTests.cs`（9 例）：内嵌资源存在且可反序列化；**每个键都必须对得上真实 `AppSettings` 属性**（删属性后忘改 json 会当场红）；出厂模板/预设值；不含机器相关键；不含已废弃键；`AppSettings.Load()`（沙箱、无设置文件）拿到的模板与预设正确且两条预设本身是合法模板；`install-choices.json` 被套用后即删；已有 `settings.json` 时不被残留的 `install-choices.json` 覆盖；坏 JSON 不炸首启。
  - **踩坑（勿重试）**：① `installer-selfcontained.iss` 里那段代码的注释是 **em dash（—）**，我用普通 `-` 写 `old_string` 导致两次 `old_string was not found`，改用 python 按行定位替换；② python 改文件必须先把 `\r\n` 归一成 `\n`、写完再拼回去，否则 `.cs` 文件会混入 lone-LF；③ 探针插入用 python 时也要走同一套归一流程，否则第一次插入静默失败（日志文件根本没生成，白跑一次全量测试）。
  - **验证**：`-Task build -Target solution` 0 错误；`-Task test -Target tests` / `-Task test -Target ui-tests` 全绿（ui-tests 918 例）；`-Task check` 版本 0.5.7 六处 + 三语 1486 key + 12 条守卫全绿。

**2026-11-22** — 出厂默认命名模板（`{name:auto}` + 两条预设）+ 删除「保留源扩展名」开关
  - **起因**：用户「我希望新用户能默认就加载我刚刚修改的状态而不是什么都是空的状态」。此前 `AppSettings.CreateWithDefaults()` 只注入自适应规则，`FileNameTemplateDialog/Quick/Separate` 全是字段初值 `""`、`FileNameTemplatePresets = new()`，新装用户第一次打开压缩对话框看到的是空白模板 + 空预设下拉。
  - **出厂默认落在 `CreateWithDefaults()`**（只在设置文件**不存在**时执行；`LoadCore` 在 `!File.Exists` 分支返回它，已有 `settings.json` 的用户逐字节不受影响，也**不会**覆盖用户主动清空的模板）：`FileNameTemplateDialog = "{name:auto}"`，并 `Add` 两条预设 `("Auto Name", "{name:auto}")` / `("Name & Date", "{name:auto}-{date}")`。Quick / Separate 故意留空 —— 它们只服务 CLI 的 `--compress-quick` / `--compress-separate`，出厂就接管会静默改变命令行产物的名字。预设名是**用户可编辑的数据**不是界面文案，故硬编码英文不走 i18n（规则 13 内容数据豁免）。
  - **为什么顺手删 `KeepOriginalExtension`**：它名义是「压缩选项」里的全局开关，实际只有 `CompressOutputMode.Separate` 会消费（单包模式的名字来自 `OutputFileName` 或模板、合并预览 `ResultPreviewService` 硬编码 `false`、`--compress-quick` 也硬编码 `false`）；而模板非空时它被完全忽略（要保留扩展名写 `{ext}`）。一旦 `{name:auto}` 成为出厂默认，新用户勾上它毫无效果 —— 出厂即死开关，违反规则 23。行业惯例（WinRAR / 7-Zip 的「每个文件单独归档」）也是默认去扩展名。
  - **改动落点**：Core `CompressPathPlanner.ComputeArchiveName` / `ComputeOutputPath` / `PlanSeparate` 三处去掉 `bool keepOriginalExt` 形参，legacy 分支只留 `Path.GetFileNameWithoutExtension`（目录源本来就忽略它）；`CompressRequest.KeepOriginalExtension` 删除；`CompressEngineOptions`（位置参数 record）少一项，两个构造点同步；`ResultPreviewService` 四处形参、`CompressSession.BuildRequest`、`App.CliCompress.RunCompressSeparate`、两个 VM（各 5~7 处）、`Views/SettingsWindow.axaml` 的 CheckBox 全部移除。
  - **不迁移老用户**（已定决策）：最直接的做法是「勾过的老用户自动写 `{name}{ext}`」，但模板是**按入口**配置的、不是按模式 —— 写进 `FileNameTemplateDialog` 会把行为扩散到**单包模式**（模板会接管命名、把「输出文件名」变只读），比「行为不变」更糟。所以直接删，行为变化写进发行说明。
  - **i18n（三语同步）**：三份都删 `Settings_Compress_KeepExt`；`Compress_FileNameTemplate_Markdown` 里那条「模板非空时保留源文件扩展名失效」改写为「需要保留源的原始扩展名，请在模板里写 {ext}」；`-Task i18n` 1486 key 三语一致。
  - **测试**：`CompressPathPlannerTemplateTests` 去掉 `keepOriginalExt` 维度（`[InlineData]` 从 4 行减到 3 行），`ComputeArchiveName_Template_IgnoresKeepOriginalExt` 换成 `NoTemplate_FileSourceAlwaysDropsExtension`；`CompressServiceTests` 的 `KeepOriginalExtension_True/_False` 合并成 `Separate_SingleFile_DropsSourceExtension` 并新增 `Separate_Template_CanKeepSourceExtension`（走无 Plan 路径，验证 `{name}{ext}` → `hello.txt.zip`）；UI 侧三个测试的实参同步。新增 `AppSettingsDefaultTemplateTests` 4 例：出厂注入两条预设且 Quick/Separate 仍空、已有设置文件不被覆盖、内置预设本身通过语法校验、`KeepOriginalExtension` 属性已不存在（反射绊线，防止顺手加回来）。
  - **顺带修掉的一致性缺口**：`LoadCore` 在「主文件坏 + 备份也读不出来」时原本回落**裸 `new AppSettings()`**，而首装走 `CreateWithDefaults()` —— 于是「设置文件损坏」的用户会看到模板与预设全空白，与全新安装不一致。改成回落 `CreateWithDefaults()`（改名留证 / 读备份 / 不缓存这三条行为不变），`AppSettingsResilienceTests.LoadCore_BrokenMainWithoutBackup_FallsBackToDefaults` 补两条断言钉住。
  - **验证**：solution 构建 0 错误；`tests` 24.1s 通过；`ui-tests` 48.3s 通过；`check` 12 条守卫全绿。

**2026-11-21** — 保存预设的结果提示改成锚定气泡（Popup，不占布局）
  - **背景**：用户反馈「保存预设成功的提示文本很破坏 ui 的感觉」，且明确要求「不希望这个消息出现的时候『挤出』一行空间来」。原实现是每处两条 `TextBlock`（失败红 / 成功次要色，共 8 个：压缩对话框 2 个 + 设置页三行各 2 个），常驻到下次操作；设置页任一行出提示会把下面两行整体下推，卡片高度跳动。用户在同轮讨论里否掉了「三态三色图标」方案（黄色 `#FFE082` 对白底对比度仅约 1.4:1、深色主题 `#5C4A1E` 对 `#252525` 约 2:1，图标需 ≥3:1；且红色在项目里专表失败/危险，压在「覆盖预设」这种主动正常操作上语义错位），选定「锚定气泡」：成功 1.6s 自动收起、失败常驻。
  - **改动落点（气泡做进控件本身，两个宿主自动共享）**：`Controls/TemplatePresetPicker.axaml` 外层加一层 `<Grid>` 包住原来的三列 `Grid`，兄弟节点新增 `<Popup x:Name="MessagePopup" PlacementTarget="{Binding #NameBox}" Placement="Bottom" VerticalOffset="4" IsLightDismissEnabled="False" IsHitTestVisible="False">`；气泡体是 `Border`（`MaxWidth=320`、`Padding=8,5`、`CornerRadius={DynamicResource BorderRadius}`、`ThemeHeaderBgBrush` 底 + `ThemeBorderBrush` 描边）+ 横向 `StackPanel` = 状态图标 + `TextBlock`（FontSize 12 / Wrap / MaxWidth 280）。`Popup` 脱离布局流 —— 出现与消失都不改变控件高度，这就是「不挤出空间」的实现根据。`IsHitTestVisible=False` 让提示点击穿透，不挡下方的文件名 / 模板输入框。
  - **控件新增四个可绑定面 + 一个回调事件**：`Message`（`string?`）、`IsMessageError`（`bool`）、`SuccessMessageDuration`（`TimeSpan`，默认 1600ms）、只读 `IsMessagePopupOpen`，以及 `event EventHandler? MessageDismissed`。`SyncMessagePopup` 在消息变化时收起旧计时器 → 空白则清文本关气泡 → 否则填文本、切图标、`IsOpen=true`，失败消息**直接 return**（常驻，用户必须读到「为什么存不上」），成功才起 `DispatcherTimer`。图标按 `IsMessageError` 互斥显示：失败 = `IconWarning` + `ThemeStatusErrorBrush`，成功 = `IconCheckmark` + `ThemeStatusSuccessBrush`（形状区分，不只靠颜色）。
  - **为什么由宿主清消息而不是控件写回**：`Message` 是单向绑定的目标，控件自己 `SetCurrentValue` 会打断绑定链。所以到期收起后只发 `MessageDismissed`，两个宿主分别在 `OnTemplatePresetMessageDismissed`（压缩对话框）/ `OnPresetMessageDismissed`（设置页，按 `Tag` 分派到 `Dialog`/`Quick`/`Separate`）里调 VM 的 `DismissTemplatePresetMessage()` / `DismissFileNameTemplatePresetMessage(row)` 把消息置 null。**清空是功能性的**：宿主下次设同一个字符串时值没变、`PropertyChanged` 不发，气泡就再也不出来了。
  - **顺带删掉的旧机制**：`CompressSettingsViewModel` 的 `IsTemplatePresetMessageVisible` / `IsTemplatePresetMessageSuccessVisible` 与 `SettingsWindowViewModel` 的同名三组计算属性、以及它们的 `On…Changed` 通知全部删除（气泡只认 `Message` + `IsMessageError`，不再需要「可见性」派生属性）；压缩对话框的 `OnFileNameTemplateChanged` 新增 `TemplatePresetMessage = null`（上一条消息是旧模板的结果，模板一变就作废，失败消息尤其不能留着误导）。
  - **测试侧踩坑：无头宿主里 `DispatcherTimer` 不自行到期**。先试 `SuccessMessageDuration=60ms` + `Thread.Sleep(300)`，断言气泡已关 → 实际仍开；改成「`Sleep(10)` 循环 + `RunJobs()`」仍不开。最终把到期后的动作抽成 `internal void DismissMessageNow()`（生产路径由 `Tick` 调，测试直接调），回归测试验证「收气泡 + 回调宿主」这半个行为，1.6s 的计时本身留给人工验证。
  - **新增用例**：`TemplatePresetPickerTests` 3 例 —— `Message_ShowsInPopup_WithoutTakingLayoutSpace`（设 Message 后 `IsMessagePopupOpen` 真且 `picker.Bounds.Height` 逐值不变）、`SuccessMessage_ClosesItself_AndAsksHostToClearIt`（`DismissMessageNow()` 后气泡关 + `MessageDismissed` 计 1）、`ErrorMessage_StaysUntilHostClearsIt`（失败态等 120ms 仍开着、计数 0，`Message=null` 才关）；`CompressSettingsViewModelTemplateTests` 三处断言从已删的可见性属性改成 `IsTemplatePresetMessageError`，并在成功用例末尾补 `DismissTemplatePresetMessage()` + 断言 null。
  - **验证**：avalonia Release `--no-incremental` 构建 35.1s 0 警告；ui-tests 构建 32 条存量警告；`TemplatePresetPickerTests` 12/12；全量 ui-tests ✅ 63.1s 0 警告；`-Task check` 全绿（版本 0.5.7 六处 / 三语 key / 12 条守卫）。

**2026-11-21** — 门面文档时效性守卫 `agentsdoc`：让 AGENTS.md 的过期表述自己报错
  - **背景**：上一轮体检修了 4 处过期表述，但那 4 处**全是靠人眼一条条读出来的**——AGENTS.md 上次改动到这次之间隔了 16 个 commit，此后又加了 `resourcekeys` 守卫，条数直接又漂了一格。规则 23 的口径是「守卫只增有事故的」，而文档过期这次是真踩到了（`CLAUDE.md` 幽灵文件、守卫数写「五条」实际 10 条、`UpdateLocalizedStrings()` 行号漂 56 行），够格立守卫。
  - **新守卫 `agentsdoc`（第 12 条，规则 3）**：`scripts/verify-repo.ps1` 的 `Test-GuardAgentsDoc`，查 `AGENTS.md` + `docs/MAINTENANCE.md` 三件事：① **幽灵文件**——反引号里形如 `a/b/c.ext` 的 token（`$RE_DOC_PATH_TOKEN`，扩展名白名单 axaml/cs/ps1/md/json/yml/iss/props/csproj/sln/txt）按 `src/MantisZip.UI.Avalonia/` 等 9 个前缀依次展开，全都 `Test-Path` 失败即报；② **行号硬引用**——`$RE_DOC_LINE_REF` 命中「line + 数字」「第 + 数字 + 行」即报；③ **条数漂移**——正文里的「N 条守卫」必须等于实际注册数（`GuardCount` 由 `Test-Guards` 传入，传的是**含本项在内**的 `$guards.Count + 1`，所以新增守卫而不改文档立刻失败），「共 N 步 / CI N 步」必须等于 `ci.yml` 的 `run:` 行数。中文数字靠 `ConvertFrom-ChineseNumeral` 转（覆盖一~二十）。
  - **误报率实测**：拿全仓跑一遍，28 个路径 token 全部解析成功、0 误报；`%LOCALAPPDATA%\…\settings.json`（环境变量）与带通配符的 token 由正则结构天然排除，`Controls/CustomFilePickerControl`（无扩展名）同理。
  - **负向验证**：临时往 `AGENTS.md` 插一行「参考 `src/MantisZip.UI.Avalonia/Views/GhostFile.axaml` 与 `line 42`」并把「十二条守卫」改回「五条」，守卫准确报出 3 条 issue（幽灵文件、行号硬引用、守卫条数 5≠12），恢复后 `ok=True`。这条守卫自身也当场抓到自己：写文档时把「`line 123`」当示例写进 MAINTENANCE 的覆盖边界说明里，第一次跑就被自己的规则拦下，改成「line + 数字」的描述性写法才过——说明它不是空转。
  - **规则 3 补一条**：正文加「**顺手体检 AGENTS.md**」——一次计划做完或做过架构级改动后，回头扫一眼本文件；`agentsdoc` 能拦幽灵文件/行号/条数，但「表述是否还成立」（删了资源键、换了做法、守卫覆盖边界变了）只能靠人看。
  - **已知边界**（已写进 `docs/MAINTENANCE.md` §4）：只认反引号里且带分隔符 + 已知扩展名的路径；查不出「文件还在但内容已过时」；中文数字超二十静默跳过，需扩表。
  - **验证**：`-Task guards` 12 项全绿；`-Task check` 全绿；脚本 1970 → 2094 行。

**2026-11-21** — 未定义主题画刷导致边框/分隔线静默消失（含新增 `resourcekeys` 守卫）
  - **背景**：审查 AGENTS.md 时效性时顺手做了一次资源键全量审计——把全仓 `{DynamicResource X}` / `{StaticResource X}` 的引用键与「`x:Key` 定义 ∪ `Resources["…"]` 运行时注入」做差集，差集里出现 `ThemeBorderLightBrush`（5 处引用）和 `ThemeTextDisabledBrush`（1 处引用）。`git log --all -S 'x:Key="ThemeBorderLightBrush"'` 零命中 ⇒ **这两个键全历史从未定义过**。
  - **用户可见后果**：画刷解析不到 = null，`Border.BorderBrush = null` 时该边**不绘制**。具体是 `Controls/ArchiveContentView.axaml:647` 与 `:933` 两处表头下沿 1px 分隔线消失、`Dialogs/AboutWindow.axaml:517` 的「贡献者」列表框外框消失、`Dialogs/ProgressWindow.axaml:472` 的压缩通道提示行上边框消失、`Views/SettingsWindow.axaml:1120` 的 `<Border Height="1" Background=…>` 分隔线**变成一条隐形占位**（高度占着、什么都不画）；`Dialogs/ArchiveCommentDialog.axaml:38` 的「仅 ZIP 支持注释」提示文字回落到继承色（应该是更浅的次要色）。构建、分析器、918 例测试**全部长期全绿**——这是典型的「接线错了不响」。
  - **修法**：按规则 4「无对应资源就成对添加」，在 `Themes/ThemeLight.axaml` 与 `Themes/ThemeDark.axaml` 各加 2 个 `Color` + 2 个 `SolidColorBrush`：`ThemeBorderLight`（Light `#FFEDEDED` / Dark `#FF2F2F2F`，比 `ThemeBorder` 弱一档）与 `ThemeTextDisabled`（Light `#FFA0A0A0` / Dark `#FF6E6E6E`，比 `ThemeTextSecondary` 更弱）。两个主题的 `x:Key` 集合从 138 各增至 142，`Compare-Object` 复核**完全一致**；未改动任何引用点（6 处引用本来是对的，缺的是定义）。
  - **新增守卫 `resourcekeys`（第 11 条，规则 4）**：`scripts/verify-repo.ps1` 的 `Test-GuardResourceKeys`——扫 `src/MantisZip.UI.Avalonia` 下全部 `.axaml`（先用 `$RE_XAML_COMMENT` 剔除 `<!-- -->` 块，避免把注释里的示例当定义），收集 `$RE_RESOURCE_REF` 命中的引用键，与「`.axaml` 的 `x:Key` ∪ `.cs` 的 `Resources["X"]`」比对；`Resources[k + "Thk"]` 这类拼接注入用「后缀表 + 前缀字面量」反推（`SpacingXsThk` 靠 `"SpacingXs"` + 后缀 `Thk` 放行）。
  - **为什么不扫 C# 侧**：首版把 `.cs` 里的 `DynamicResource` 也纳入引用集合，立刻在 `Converters/BoolToIconConverter.cs:12` 的 XML 文档注释上误报（`ConverterParameter=IconEye|IconEyeOff` 那段）。C# 查资源走 `TryFindResource("…")` / `Resources.TryGetResource("…")`，键是运行时参数、字符串随处可见，文本级静态判断误报率过高 ⇒ 决定**只在 `.axaml` 上做门禁**，C# 侧继续靠评审。这条已写进 `docs/MAINTENANCE.md` §4 的「已知覆盖边界」。
  - **负向验证**：临时造一个只含 `HEAD` 版主题文件 + `SettingsWindow.axaml` + 空 `MantisZip.sln` 的目录当 `-Root`，守卫按预期报出 `ThemeBorderLightBrush` 与 6 个未定义的 `Icon*`（因为只放了主题文件、没放 `AppIcons.axaml`），`ok=False`；恢复完整树后 `ok=True`。说明守卫确实能拦住，不是空转。
  - **验证**：`-Task guards` 11 项全绿；`-Task check` 全绿。

**2026-11-21** — AGENTS.md 时效性体检：修 4 处过期表述 + 新增规则 24/25
  - **背景**：AGENTS.md 上次改动是 commit `4acd2a56`，其后 16 个 commit（含 `4ad9130c` ComboBox 边框、`33840af7` 设置沙箱、`70655700` 预设并进模板行）都没回头更新它，逐条核对发现 4 处已与仓库不符。
  - **修正项**：① 「五条守卫的覆盖边界」→「十一条」（`AGENTS.md:57`，实际早已是 10 条、本次加第 11 条）；② 删掉 `plans` 分支可改文档清单里的 `CLAUDE.md`（`AGENTS.md:379`）——`git ls-files | Select-String CLAUDE` 零命中，仓库从来没有这个文件；③ 规则 13 的「keys 数组（约 line 203 起）」改成「搜 `UpdateLocalizedStrings` 找 `var keys = new[] { … }`，别记死行号」——实际在 `ViewModels/MainWindowViewModel.cs:249`（数组 :259-261），行号已漂移 56 行；④ `docs/MAINTENANCE.md` 的 guards 函数清单从 6 个补到 11 个、章节标题与 CI 表里的「十条」改「十一条」、脚本规模「约 1300 行」改「约 2000 行」（实测 1970）。
  - **新增规则 24「测试不得读写真实用户设置文件」**：把 `33840af7` 的事故沉淀成规则——`AppSettings._cached` 是进程级、`SettingsFile` 指向真实用户目录，老写法「读真实文件 → 改 → 写回 → finally 还原」中途抛异常就带走本机设置，且中间态会被后续用例读到（症状「单跑绿、全量偶尔红」）。规则里显式点明**别拿 `DisableTestParallelization` 当解药**（它治的是 `LocalizationManager.CurrentLanguage` 竞态），正确写法是 `using var sandbox = new AppSettingsTestSandbox();`。
  - **新增规则 25「无头测试宿主的样式前提」**：`tests/MantisZip.UI.Avalonia.Tests/TestAppBuilder.cs` 用 `AppBuilder.Configure<Application>()`，**不跑 `App.Initialize()`、没有任何全局样式**，所以依赖 `Style` / `ControlTheme` 才成立的缺陷在无头测试里复现不出来（`4ad9130c` 的 ComboBox 可编辑态边框事故即此类）。规则给出四步：自建 `App` 并 `Initialize()` → 补 `FluentTheme` + `ThemeLight.axaml` + `AppIcons.axaml` → 样式挂**本用例自己的 `Window.Styles`**（禁止塞 `Application.Current.Styles`，那是进程级单例会污染同批次用例）→ 断言用像素/布局实测而非「属性被设置了」。
  - **未纳入**：审查中提到的「结构性问题（AGENTS.md 42.5 KB / 450 行偏胖，规则 4 单条 38 行）」按用户选择**本轮不处理**——瘦身会让 AGENTS.md 从自足速查变成需要翻文档，改动面过大，留待以后单独讨论。

**2026-11-19** — 压缩设置窗「文件名」卡：命名预设并进模板输入行（与设置页同形态）
  - **背景**：用户反馈「压缩窗口里面预设那行跟模板输入合并为一行，就跟设置里一样」—— 原来「命名预设」是卡片里的独立一行，还带 `Margin="80,0,0,0"` 左缩进，视觉上像模板输入框的附属说明，实际却占掉一整行高度。
  - **改动**：`Dialogs/CompressSettingsWindow.axaml` 的模板输入行 `<Grid ColumnDefinitions="80,*,Auto">` 扩成 `"80,*,Auto,Auto"`，`TemplatePresetPicker` 从独立行移入第 3 列（`Grid.Column="3"` + `MinWidth="150"`，与设置页同值），插到「插入占位符」按钮右侧。形态与设置页三行模板输入（`Views/SettingsWindow.axaml:103/140/188` 的 `150,*,Auto,Auto`）对齐：一行解决「写模板 / 插占位符 / 选存预设」。标签列仍 80（对话框左列 620 比设置窗 900 窄，沿用原有窄标签），预设提示两行的 `Margin="80,0,0,0"` 保留，仍与输入框左缘对齐。
  - **零后端改动**：`PresetSelected` / `SaveRequested` / `DeleteRequested` 三个 code-behind 处理器、VM 的 `TemplatePresetOptions` / `TemplatePresetName` / `SaveTemplatePresetCommand` / `DeleteTemplatePresetCommand` 全部原地不动 —— 这个控件本来就按「宿主给属性 + 接事件」设计，搬家只动列。
  - **为什么必须物化窗口才测得出来**：把控件放进同一个 Grid 只是「看起来在同一行」，真正决定同行的是 `ColumnDefinitions` 的列数与各自的 `Grid.Column`。列写少一列、或者预设忘了写 `Grid.Column`（默认 0）就会跟标签列重叠，编译期与纯源码文本断言都看不出来。新增 `tests/MantisZip.UI.Avalonia.Tests/CompressTemplateRowLayoutTests.cs` 2 例：① 三者是同一 `Grid` 的直接子级、列号依次 1/2/3、后两列宽度为 `Auto`；② 用 `TranslatePoint` 量「预设左缘在模板框右缘右侧」且两者中心 Y 相差不超过半个控件高度（分处两行时会差一整行）。
  - **测试侧踩坑**：无头宿主只配了裸 `Application`，不加 `FluentTheme` 时 `TemplatePresetPicker` 在视觉树里根本找不到（`Single()` 抛 `Sequence contains no matching element`），照 `SettingsWindowTemplateInsertTests` 的做法补 `EnsureTheme()`。
  - **验证**：`-Task build -Target avalonia` 0 警告；全量 ui-tests 918 例（915 passed / 0 failed / 3 skipped）；新增 2 例单跑通过；`-Task check` 全绿（0.5.7 六处 / 1487 key / 10 守卫）。

**2026-11-19** — 设置文件的测试沙箱：UI 测试不再读写真实 `settings.json`
  - **背景**：2026-11-11 归档「文件名模板」时留下一条口径 —— `CompressSettingsViewModelTemplateTests` 的 vstest 路径偶发失败，怀疑是测试并行竞态。复查后推翻了这个判断：`tests/MantisZip.UI.Avalonia.Tests/TestParallelization.cs:8` 早有 `[assembly: CollectionBehavior(DisableTestParallelization = true)]`（为保护 `LocalizationManager.CurrentLanguage`），所以**不是并行**。真正的问题是「测试直接读写用户真实设置文件」：3 个类（`CompressSettingsViewModelTemplateTests`、`CardRowSettingsTests`、`CardRowHeaderMenuTests`）都是 `AppSettings.Load()` → 改 → `Save()` 写到 `%LOCALAPPDATA%\MantisZip\settings.json`，再靠 `finally` / `Dispose` 按快照还原。中途抛异常就把本机设置带走，而且 `_cached` 是进程级的，一个用例留下的中间态会被后续用例读到 —— 这解释了「单独跑永远绿、全量跑偶尔红」。
  - **修法**：`src/MantisZip.UI.Avalonia/Models/AppSettings.cs` 新增 `internal static IDisposable UseIsolatedSettingsFileForTests(string settingsFile)`，把 `Load()` / `Save()` 的落点从静态只读的 `SettingsFile` 改到传入路径（`EffectiveSettingsFile => _settingsFileOverride ?? SettingsFile`），进入与退出时都清 `_cached` 和 `_unreadableSettingsFile`。沿 `ResetCacheForTests()` 的既有先例，走 `InternalsVisibleTo`；**生产路径从不设置它，行为逐字节不变**。测试侧新增 `tests/MantisZip.UI.Avalonia.Tests/AppSettingsTestSandbox.cs`（`using var sandbox = new AppSettingsTestSandbox();` 一句话接管，目录用 `mz-settings-{guid}`，Dispose 时恢复并递归删除）。
  - **改写范围**：3 个脏类全部改用沙箱，删掉全部快照/还原代码（`CardRowSettingsTests` 与 `CardRowHeaderMenuTests` 里那 8 行 `ApplyCardRow` 还原循环整段消失，`CompressSettingsViewModelTemplateTests` 的 `_dialog` / `_quick` / `_separate` / `_presets` 四个快照字段与 `Dispose` 里的还原一并删除）。因为沙箱里必然是**默认值**，断言从「与快照不等」改成「原本是 true、翻一次变 false」，读起来反而更直白。`AppSettingsCacheTests` 也套上沙箱（顺带修掉类注释里「SettingsFile 不可注入」这句已过时的说法）。
  - **新钉的不变量** `tests/MantisZip.UI.Avalonia.Tests/AppSettingsTestSandboxTests.cs`（2 例）：① 沙箱内 `Save()` 落到沙箱文件、清缓存后从沙箱读回；② Dispose 后沙箱文件消失，且**真实 `settings.json` 的存在性与 `LastWriteTimeUtc` 都没有变化**。少了这两条，沙箱本身坏掉（比如忘了清缓存）时所有依赖它的用例会静默回到「写真实文件」，而用例照样绿。
  - **验证**：`-Task build -Target avalonia` 0 警告；`-Task build -Target ui-tests` 通过；全量 `dotnet test` 连跑 2 次（916 总 / 913 passed、912 passed + 1 条**与本改动无关**的既有 flake，见下）；相关 5 个类单跑全绿 10.0s。
  - **顺带确认的一件旧账**：第 2 次全量跑撞到一条 `[Test Case Cleanup Failure]`（`CustomFilePickerNewFolderTests.PickFolder_CreateFolder_NavigatesIntoItAndNotifiesHost`，栈是 `HeadlessUnitTestSession.EnsureIsolatedApplication → AppBuilder.SetupUnsafe → AvaloniaHeadlessPlatform.Initialize → ServerCompositor..ctor → Dispatcher.VerifyAccess`）—— 这正是 **KI-001** 记录的上游缺陷（Avalonia `#22021`），受害用例随机，单独重跑该类的 3 轮（每轮 6 例）全部通过。不是本次改动引入的，按 KI-001 的临时处置「重跑该 run」处理。

**2026-11-18** — 压缩设置窗「已选源文件」看不见文件名：裁剪策略换 PathSegmentEllipsis + 右键复制完整路径
  - **背景**：用户报「压缩窗口『添加文件』页签的已选源文件列表显示完整路径，路径一深就看不见文件名」，要求先一起想方案再动手。给过三个方案（A 换裁剪策略 / B 文件名前置 + 灰色目录 / C 目录列 + 文件名列两栏），用户选定「只上 A，并且加上复制路径」。
  - **根因**：`Dialogs/CompressSettingsWindow.axaml` 的 `SourceFilesList` 用 `TextTrimming="CharacterEllipsis"` 显示**整条路径**。CharacterEllipsis 从尾部裁，而文件名恰好在路径尾部 ⇒ 路径越深，最先消失的正是用户要认的那个名字。全仓只有这一处裸显示全路径：内嵌选择器（`Controls/CustomFilePickerControl.axaml:175-219`）与解压窗（`Dialogs/ExtractSettingsWindow.axaml:154-181` + `ViewModels/SourceArchiveItem.cs:33-42`）都是「DisplayName + tooltip 给全路径」。左列固定 `Width="620"`、`MinWidth=520`，可用文本宽度约 600px 减 `ListBoxItemPadding`（12,9,12,12）与滚动条，长路径必然截断。
  - **方案 A 的选型依据**：Avalonia 12.1.2 的 `TextTrimming.Parse` 认 `PathSegmentEllipsis`（**不认** `LeadingCharacterEllipsis`，会抛 `FormatException("Invalid text trimming string: '…'.")`）。`TextPathSegmentEllipsis.Collapse` 以 `/ \ Path.DirectorySeparatorChar AltDirectorySeparatorChar` 切段、基于**实测像素宽度**从中间挖段（左右各留至少一字符），因此天然保住尾部文件名；一段都挖不动时回退为前缀省略（保住尾巴），整串放得下则不裁剪。是**纯 XAML 一行**改动：`TextTrimming="CharacterEllipsis"` → `"PathSegmentEllipsis"`，`ToolTip.Tip="{Binding}"` 保留。没选 B/C 的理由：都要把 `SelectedPaths` 从 `ObservableCollection<string>` 换成行模型，会牵动 `RemoveSelected_Click` 的 `Cast<string>()`、选择器双向同步与 `CompressSettingsWindowEmbeddedPickerTests` 里「断言等于原始路径字符串」的既有用例；C 还要在 600px 里再切两栏，目录列只会更短。
  - **顺带补的正式出口**：列表里永远是裁剪过的，tooltip 也可能被屏幕边缘切掉 ⇒ 给 `SourceFilesList` 挂 `<ListBox.ContextMenu>`（`MenuItem x:Name="CopyPathMenuItem"`，`Header="{Binding LocalizedStrings[Ctx_CopyPath]}"`，`Click="OnSourceFileCopyPathClick"`），多选即多行（`string.Join(Environment.NewLine, …)`）。`ContextRequested="OnSourceFilesListContextRequested"` 里按 `SelectedItems?.Count > 0` 设 `IsEnabled`（Avalonia 12 的 `ListBoxItem.UpdateSelectionFromEvent` 对右键传 `rightButton: true`，语义是「该行未选中时才改成只选它」，所以右键不会清掉已有的多选）。剪贴板走 Avalonia 12 的 `DataTransfer` / `DataTransferItem.SetText` + `Clipboard.SetDataAsync`（老的 `SetTextAsync` 已移除），参照 `AppMessageBox.axaml.cs:272-282` 与 `Dialogs/ProgressWindow.axaml.cs:896-902`，失败只 `App.DebugLog` 不打断用户。复制成功后浮一个 `CopyPathToast`（`IsHitTestVisible=False`、1.6s `DispatcherTimer` 自动隐藏，与进度窗 Toast 同长），`OnClosed` 里停表置空防泄漏。
  - **零新增 i18n**：复用既有 `Ctx_CopyPath`（复制路径）与 `Progress_Toast_Copied`（已复制），只在 `CompressSettingsViewModel` 里补两行 `LocalizedStrings[...]` 登记（XAML 绑的是字典索引器，漏登记会显示空白且构建不报错），三语仍 1487 key。
  - **回归测试** `tests/MantisZip.UI.Avalonia.Tests/CompressSourceListPathDisplayTests.cs`（4 例，源码文本级）：① 切出 `SourceFilesList` 段断言 `TextTrimming="PathSegmentEllipsis"` 且**不含** `CharacterEllipsis`（回退即复现原 bug）；② 右键菜单存在、绑 `LocalizedStrings[Ctx_CopyPath]`、`Click` 指向真实处理函数、`ContextRequested` 已接；③ code-behind 里两个处理函数与 `clipboard.SetDataAsync(transfer)` 真的存在（XAML 写了名字却没实现运行期才炸）；④ `TextTrimming.Parse("PathSegmentEllipsis")` 返回 `TextTrimming.PathSegmentEllipsis` 同一实例（拼错会抛 `FormatException`，单测先把这条路封住）。选源码级而非渲染级：要钉的正是「XAML 里那个字面量是什么」，裁剪后的观感依赖真实字体与像素宽度，无头宿主拿不到稳定判据。
  - **验证**：`-Task build -Target avalonia` 0 警告 0 错误（仓库既有 4 条 AVLN5001 `Watermark` 警告与本次无关）；`-Task i18n` 三语 1487 key 一致；`LocalizedStringsWiringTests` + `CompressSettingsTabLayoutTests` + `CompressSettingsWindowEmbeddedPickerTests` + 新用例共 16 例全绿。

**2026-11-18** — 交互：「包内根目录」卡也搬到「压缩设置」页

- **用户指令**：「『包内根目录』也移动到『压缩设置』页里」。
- **动机**：与 11-17 搬冲突策略 / 完成后行为同一个理由 —— 输出设置页的第 2 行是弹性行（内嵌目录选择器），每多一张 Auto 卡就少给它一份高度。搬完后输出页只剩「产物放在哪、叫什么」三张卡（输出方式 / 目录选择器 / 文件名），「怎么产出」的四项（格式与级别 / 分卷 / 包内根目录 / 冲突与完成后行为）全在「压缩设置」页，该页是 ScrollViewer，窗口再矮也只是滚动。
- **改动（只碰 XAML 与测试，VM 零改动）**：`src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml` 把「包内根目录」整张 `Border`（含四态下拉 / 根名输入框 / 插入占位符按钮 / 示例与错误行 / 裁剪说明灰字）从输出页 `Grid.Row="3"` 整块搬到压缩设置页的分卷卡与冲突策略卡之间；输出页删掉为此准备的 `<RowDefinition Height="Auto" />`，行数 4 → 3；两张卡的注释同步改成「本页只剩三张卡 / 本卡于 2026-11-18 从输出设置页搬来」。代码里没有任何 `FindControl("WrapRootBox")` 之类的命令式引用（只有 `PlaceholderInsertButton.TargetTextBox="{Binding #WrapRootBox}"` 这条 XAML 内引用），所以搬迁不需要改 CS。
- **回归绊线同步扩到三项**：`tests/MantisZip.UI.Avalonia.Tests/CompressSettingsTabLayoutTests.cs` 新增 `WrapRootBoxName = "WrapRootBox"` 常量，`ConflictAndOpenFolder_LiveInCompressTab` 与 `OutputTab_NoLongerHostsConflictOrOpenFolder` 各加一条断言，`MovedControls_AreUniqueInWholeXaml` 的检查数组从 2 个名字扩到 3 个；`OutputTab_GridRowsMatchHighestRowIndex` 的 `expectedRowCount` 从 4 改回 **3**（合并 beta 当天先是 3→4，因为两卡去一卡来，现在再去一卡）。
- **验证**：`avalonia -c Release --no-incremental` 35.9s 0 警告；`CompressSettingsTabLayoutTests` + `CompressSettingsViewModelRootNameTests` 共 17 例全绿；真机 1082×892 与 760px 窄窗两档都核对过 —— 窄窗下「始终加根 ▾ │ 根目录名 [留空则用压缩包文件名] [插入占位符]」整行仍读得通、示例行与帮助按钮都在、预览树根同步变成 `Temp`。
- **踩坑**：`$env:TEMP\mz-click-title.ps1` 每次点击前会先点一下空白处激活窗口，这一击会把**已展开的 ComboBox 下拉菜单收起来**，导致紧接着的选项点击落到下层控件上（本轮因此误勾了「压缩完成后打开输出目录」两次、根目录模式还停在「保持原样」）。改用 `$env:TEMP\mz-click-nofocus.ps1`（只 `SetForegroundWindow` + 直接点，不做激活预点击）后一次成功。另外窗口滚动后控件 y 坐标会变，每次点击前应重新截一张定位，不要沿用上一张的坐标。

**2026-11-18** — 合并 beta 到 alpha（issue #89 预览修复 + 输出设置页瘦身）

- **用户指令**：「beta分支又做了一些修正，合并到alpha分支来吧。」
- **beta 侧 3 笔提交**：`7054e97e` fix(avalonia) issue #89（`IcoParser.DecodeBmpFrame` 补调色板长度；`GifDecoder` 链式增量解码 + 帧内存闸门 600 帧 / 192MB；`PreviewViewModel.IsAnimationFrameLimited`）；`529e41c2` refactor 压缩设置窗输出页瘦身（输出页 5→3 行，冲突策略 + 完成后行为搬进「压缩设置」页，新增 `CompressSettingsTabLayoutTests`）；`13b581ce` docs 发布说明。
- **冲突 1（三份 strings.json）**：beta 在文件头插了 `Preview_AnimationFrameLimited`，alpha 没有 ⇒ 保留 beta 那行。merge 写出的冲突块两个 `{` 里第二个带 BOM；`HEAD` 侧 json blob 本身无 BOM（`git show HEAD:…` 首字节 123,10），而 `.editorconfig` 要求 `utf-8-bom` ⇒ 写回时显式用 `New-Object System.Text.UTF8Encoding($true)`。修完三份各 1530 key。
- **冲突 2（CompressSettingsWindow.axaml 两处）**：①`Grid.RowDefinitions` 保留 alpha 的 4 条（输出方式 / 输出路径 / 文件名 / 包内根目录），beta 的 3 条是它删掉两张卡后的版本；②输出页底部只留「包内根目录」卡，beta 搬走的「文件冲突策略」与「完成后行为」已在其「压缩设置」页（现 `:504-530`，`x:Name="ConflictActionCombo"` / `OpenFolderAfterCheck`），无重名无重复。
- **冲突 3-4（docs/PROGRESS.md 与 docs/progress-avalonia-detail.md）**：HEAD 侧（11-18 根名模板 / 11-16 合并记录）与 beta 侧（11-17 输出页瘦身 / 11-16 issue #89）同月撞同一插入点 ⇒ 两侧全留、按「同日按提交时间从晚到早」重排：11-18 根名 → 11-17 瘦身(20:20) → 11-16 issue#89(19:39) → 11-16 合并(11:42)。
- **合并后修的 3 处**：
  - `tests/MantisZip.UI.Avalonia.Tests/CompressSettingsTabLayoutTests.cs:OutputTab_GridRowsMatchHighestRowIndex` 期望 3 → **4**：beta 删两张卡、alpha 同期加「包内根目录」卡，合并后的真实布局是 4 行；断言跟着**合并结果**走而非任一侧原始期望。
  - `tests/MantisZip.UI.Avalonia.Tests/CompressSettingsViewModelRootNameTests.cs:ExampleText_EmptyInputFallsBackToArchiveName` 期望 `"report"` → `Path.GetFileName(_root)` 且追加 `Assert.Equal(vm.OutputFileName, vm.RootNameExampleText)`。**这条在合并前的 `6e8ea385` 上就已失败**（用 `git worktree add` 在临时目录验过），不是合并回归：根名留空回落的是「压缩包主名」，而 beta 的「输出路径单一变量」重构后默认包名 = 落点目录名，不再等于源文件名。补的等值断言比写死字符串更能防止两侧漂移。
  - `RELEASE_NOTES.md` 删掉指向 `docs/images/version/v0.5.7/Issue89Preview.png` 的图片引用 —— 该文件在 beta 与 alpha 两侧都不存在（`git ls-tree` 确认），是 beta 文档自带的断链；删后 81 条图片引用 0 断链。
- **验证**：`core` 7.3s、`avalonia --no-incremental` 28.5s、`tests` 6.5s、`ui-tests` 2.9s 构建全 0 警告；`-Task test -Target tests` 13.0s 全绿；`-Task test -Target ui-tests` **964 例全绿（959+2 修复后 961 通过 / 3 跳过）**；`-Task i18n` 1530 key 三语一致；`-Task check` 10 条守卫 `failedCount: 0`、version 六处 0.5.8。
- **教训**：`git worktree add` 是判定「这个失败是不是本次合并引入」的最快手段（在临时目录 checkout 合并前的 commit 直接跑同一用例）；只改工作区 json 而不注意 BOM 会让下次 diff 出现整文件重写。

**2026-11-18** — 功能：根目录名模板（包内根目录的加根名支持占位符，v0.5.8 第三项）
  - **需求**：用户问「这个『默认根目录名』能不能用跟文件名模板一样或者类似的占位符？」压缩端加根时根名只能留空（回落压缩包名）或填字面量，想按日期/源目录名命名只能手工改。
  - **用户拍板三问**：①占位符只暴露对目录名有意义的 5 个（`{name}` / `{parent}` / `{date}` / `{datetime}` / `{archive}`，去掉 `{ext}` / `{seq}`，补一个现在只能靠留空实现的 `{archive}`）②多源时 `{name}` 取公共父目录名、取不到才回落首源主名（与 `CompressPathPlanner.ResolveAutoName` 一致）③渲染失败在对话框拦下、引擎侧静默回落压缩包名。
  - **Core 词法抽取**：新建 `src/MantisZip.Core/Utils/TemplateLexing.cs`（`internal static`）—— `Segment` / `TryTokenize(template, Func<string,bool> isKnownToken, out List<Segment>?, out FileNameTemplateError?)` / `TryValidateResult(rendered, maxLength, out error)` / `HasInvalidChar` / `IsReservedDeviceName`；`src/MantisZip.Core/Utils/FileNameTemplate.cs` 删掉自己那 5 份副本改为委托（`IsKnownToken` 保留作 `Func` 实参），**零行为变更**。注释写明「各写一份必然漂移成『文件名允许、根目录名不允许』这种难以解释的差异」。
  - **Core 根名模板**：新建 `src/MantisZip.Core/Utils/RootNameTemplate.cs` —— `RootNameTemplateContext(IReadOnlyList<string> SourcePaths, DateTime Timestamp, string? ArchiveName)`、`Placeholders` 5 项、`MaxNameLength = 200`、`DefaultExample = "{name}_{date}"`、`TryValidateSyntax` / `TryRender`。`{name}` 单源走 `FileNameTemplate.GetPrimaryName`、多源走 `ResolveAutoName`。
  - **策略接入**：`ArchiveRootPolicy.ResolveWrapName(templateOrName, sourcePaths, fallbackArchivePath, timestamp)` 三分支 —— 空白 → `GetWrapName(null, …)`；**不含 `{` 的字面名** → `GetWrapName(raw, …)`（保留「非法字符净化成 `_`」老语义，否则老配置会静默变名）；**含 `{` 的模板** → 渲染成功则 `SanitizeDirectorySegment` 后返回，失败则回落压缩包名 + `CoreLog.Info`。`GetWrapName` 本体一行未改，解压端 `ExtractRootPlan.cs:52` 的调用点保持原样。
  - **时间戳同源**：`FileScanner.CollectFiles` 新增第 8 个可选参数 `DateTime? wrapTimestamp`；`ArchiveOptions.CompressWrapRootTimestamp`；`CompressService.BuildOptions` 取 `request.TemplateTimestamp`；`ZipEngine.Compress.cs` / `TarGzEngine.cs` / `SevenZipEngine.cs` 三处透传；`SourceEntryEnumerator.Enumerate` 同步（否则播种 Key 与引擎上报的条目名对不上，进度窗 Pending 行永远等不到终态）。
  - **预览 = 实际**：`ResultPreviewService.AssembleCompressPreview` 的 `wrapName` 改走同一个 `ResolveWrapName(wrapRoot, sourcePaths, effectiveOutputPath, templateTimestamp)`，复用已有的第 9 个形参，无需新增。
  - **UI**：`CompressSettingsViewModel` 新增 `RootNameError` / `IsRootNameTemplateActive`（只对含 `{` 的输入算模板）/ `IsRootNameErrorVisible` / `RootNameExampleText` / `IsRootNameExampleError` / `ValidateRootNameNow()` / `DescribeRootNameError()` / `ShowRootNameHelpCommand`；`ValidateForExecution` 新增第 ⑦ 步；`OnRootModeChanged` / `OnWrapRootChanged` / `NotifyRootModeAvailability` 全部触发重算（切走加根档要清掉无主红字）。
  - **UI 控件**：新建 `Controls/PlaceholderSet.cs`（`FileName` / `RootName`）；`PlaceholderInsertButton` 新增 `Placeholders` 属性，按集合取 token（根名框因此不出现 `{ext}` / `{seq}`），`"{archive}"` 映射到 `Compress_RootName_Token_Archive`。
  - **XAML**：`Dialogs/CompressSettingsWindow.axaml` 根名行 `ColumnDefinitions="Auto,*,Auto"` + `x:Name="WrapRootBox"` + 插入按钮；新增示例/错误**同格互斥**行（反相 `IsVisible`，出错只换字色不额外长高）+ 帮助按钮 `Classes="ToolbarIcon"`（先写成 `ToolbarButton ToolbarIcon` 被规则 4 守卫拦下，已改）。解压端与智能解压不接模板（范围外）。
  - **设置页**：`Views/SettingsWindow.axaml` 默认根名下方加一行说明（`Settings_Compress_RootName_Hint`），不做实时校验 —— 那里没有本批源上下文，渲染不了 `{name}`。
  - **i18n**：13 个 `Compress_RootName_*` + 1 个 `Settings_Compress_RootName_Hint`，三语 1516 → **1529 key**。踩坑：`LocalizationManager.T(key, args)` 走 `string.Format`，`_UnknownPlaceholder` 里的占位符示例必须写成 `{{name}}` / `{{seq}}` 双花括号，否则 `FormatException`（v0.5.7 踩过同款）。
  - **测试 90 例**：`tests/MantisZip.Tests/Utils/RootNameTemplateTests.cs`（58）、`ArchiveRootPolicyWrapNameTests.cs`（19，含 `NonTemplateInput_MatchesGetWrapNameExactly` 四组逐字相等）、`tests/MantisZip.UI.Avalonia.Tests/CompressSettingsViewModelRootNameTests.cs`（13，`IDisposable` 备份还原设置 + `ResetCacheForTests`）。测试自己写错两处已修：`archive.tar.gz` 的 `{name}` 只掉一层扩展名（期望 `archive.tar`）；`{parent}` 取紧邻上一层（`D:\工作\报告\a.txt` → `报告`）。
  - **真机三场景**：`CompressRootMode=3` + `CompressRootName={name}_{date}` ⇒ 对话框示例行 `7zip_2026-11-18`、预览树根节点同值、产出包内实测 `7zip_2026-11-18/7zip/a.txt` + `…/inner/b.txt`（**预览 = 实际**）；`{foo}` ⇒ 示例行转红、点「开始压缩」弹同文案且不产出包、按钮置灰；插入菜单只列 5 项。
  - **验证**：`core` / `avalonia --no-incremental`（46.0s）0 警告；`tests` 17.7s；`ui-tests` 全绿；`i18n` 1529 key 三语一致；`check` version 六处 0.5.8 + 10 条守卫 `failedCount: 0`。
  - **留白**：CLI（`--compress` 系列）仍无 RootMode / WrapRoot 参数 ⇒ 根名模板在 CLI 侧不可达；解压端根名只从包名推导不接模板；设置页默认根名粘贴非法模板要到对话框才报。

**2026-11-17** — 压缩设置窗「输出设置」页瘦身：冲突策略 + 完成后打开目录搬进「压缩设置」页
  - **背景**：用户报「压缩窗口的输出路径 tab 内容太多、太挤，考虑把下面的『文件冲突选项』和『压缩完成打开目录选项』移到别处」，给了两个候选（放进「压缩设置」页 / 移到右侧预览树下方）。先给了建议（选前者，且两张卡合成一张），用户回「开工吧」。
  - **「挤」的真实机理**：`Dialogs/CompressSettingsWindow.axaml` 输出设置页的行定义是 `Auto / {Binding OutputPickerRowHeight} / Auto / Auto / Auto`，第 2 行是**弹性行**——内嵌 `CustomFilePickerControl` 吃掉剩余高度，其余四张 `Auto` 常驻卡按内容高度贴顶。窗口偏矮时四张卡吃满，目录选择器被压到几十像素。所以搬走两张 `Auto` 卡（冲突策略、完成后行为）换回的是**约两行高度**，这才是真正的收益；不是「卡片太多」的观感问题。
  - **为什么否方案二（预览树下方）**：右列是 `Width="*"`，窗口 `MinWidth=900` 而左列固定 `Width="620"`，右栏最窄约 240px，而冲突下拉当时写死 `Width="240"`，塞进去必溢出（还得改 Stretch 并重验最窄态）；右栏整块是 `ResultTreeView`，压缩对话框里用户最想看的正是这棵树，加常驻条等于永久扣高度；且预览下面是跨三列的「开始压缩 / 取消」栏，再叠一条配置条就变成「两条底栏」，内容还与预览无关。
  - **改动**：输出设置页行定义 5 → **3**（输出方式 / 弹性目录行 / 文件名卡），删掉 `Grid.Row="3"`（冲突）与 `Grid.Row="4"`（完成后行为）两张 `Border`；两项**合成一张卡**追加到「压缩设置」页末尾（分卷卡之后），内容顺序 = `Compress_WhenFileExists` 标题 → 冲突 `ComboBox` → 打开目录 `CheckBox`。先例是解压窗把「冲突 + 打开目录 + 删源包」放同一张卡（`Dialogs/ExtractSettingsWindow.axaml:71-100`），两个对话框形态对齐。冲突下拉去掉写死的 `Width="240" HorizontalAlignment="Left"` 改撑满；给勾选框加 `x:Name="OpenFolderAfterCheck"`（原来无名，无头用例无法寻址）。
  - **零 VM 改动**：两个控件绑的还是 `ConflictActionOptions` / `SelectedConflictActionOption` / `OpenFolderAfterCompress`，`CompressSettingsViewModel` / `CompressSettings` / `CompressSession` 一行未动。i18n 复用 `Compress_WhenFileExists` / `Compress_OpenFolderAfter`，**1487 key 不变**。运行时调整入口仍在进度窗（「冲突时:」实时下拉 `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml:672-696` + 底部 📁 开关），对话框给的是本次压缩的初值。
  - **顺手清理**：输出页顶部注释块（`:34-41` 的 ①②③④）去掉了已删的「合并」态与两个已搬走的项，改为三项；`Grid.RowDefinitions` 内联注释同步。
  - **施工中真踩到的坑**：第一版把新卡插进「压缩设置」页时忘了删输出页原卡（当时只是把 `Grid.Row="3"` 改成 `"2"`），文件里出现两个 `x:Name="ConflictActionCombo"`。构建 0 警告、`ui-tests` 全绿——`FindControl` 只返回第一个、不报错，`CompressConflictComboProbeTests` 命中的是残留的那个，两个卡的绑定各自都能工作，所以「界面正常」而冗余卡仍压在输出页上。这正是新用例要钉的失败模式。
  - **新增回归** `tests/MantisZip.UI.Avalonia.Tests/CompressSettingsTabLayoutTests.cs`（5 例，源码文本级）：① 页签切分前置条件（≥6 个页签且含 `Compress_TabOutput` / `Compress_TabCompress`，防正则失效后空集合假绿）；② 两个控件在「压缩设置」页；③ 「输出设置」页**不得**再出现它们；④ 两个 `x:Name` 全文件唯一（含本次踩坑的注释）；⑤ 输出页 `RowDefinition` 数 = 3 且最大 `Grid.Row` 小于行数。选源码文本级而非无头渲染，是因为要钉的正是「XAML 里住哪一行/哪一个页签」，这件事在视觉树上早已不可见（无头窗口也拿不到页签归属的稳定判据）。
  - **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests` 全绿；`-Task i18n` 1487 key；`-Task guards` 10 项全绿。

**2026-11-16** — issue #89：带调色板的 ICO 解不出 + 动画 WebP 预览慢（链式增量解码 + 帧内存闸门）
  - **症状**：报告者附 `Sample_ICO_WEBP.zip`（Test_01/02.ico 766B、Test_03.webp 14 帧、Test_04.webp 26 帧）。ICO 选中后右侧面板显示「不支持的格式」；WebP 选中后要等 3.5~7.9 秒才出画面。
  - **ICO 根因**：`IcoParser.DecodeBmpFrame` 把 ICO 里的裸 DIB 重新包一层 BMP 文件头再交 SkiaSharp，`bfOffBits` 写成 `14 + headerSize`（=54）**漏了调色板长度**，BMP 解码器把调色板前 64 字节当像素数据读 ⇒ `SKBitmap.Decode` 返回畸形位图或 null ⇒ `ExtractFrames` 空 ⇒ `ShowIcoGallery` 走 `ShowUnsupported`。样本目录项 32×32、`biHeight=64`、`biBitCount=4`、`clrUsed=0`（实为 16 色 × 4 字节 = 64B 调色板），布局 40(头)+64(调色板)+512(XOR)+128(AND)=744，≤8bpp 的帧 100% 命中。**修法**：`writer.Write(14 + headerSize + paletteSize);`（一处）。顺带验证：手工 AND 掩码的透明结果与 Skia 原生 ICO 解码**逐像素一致**（Test_01 alpha0=543、Test_02=480），`IcoIconHelper` 的重打包路径本来就好（所以列表缩略图此前正常，只有预览画廊坏）。
  - **WebP 根因**：动画 WebP 走 `.webp → PreviewType.Image → ShowImageCore 里 codec.FrameCount>1 → ShowGif → GifDecoder.DecodeFrames`，旧实现每帧新建全尺寸 `SKBitmap`、`SKCodecOptions(i)` **逐帧独立解码**，再用 `SKImage.FromBitmap + Encode(Png,100) + new Bitmap(ms)` 走 PNG 往返。探针实测（SkiaSharp 4.152.0）：Test_03 解码 1344ms + PNG 2184ms（≈3.5s）、Test_04 4042ms + 3873ms（≈7.9s）；首帧只要 7/9ms；单帧 BGRA memcpy（1280×531 ≈2598KB）3 次仅 2ms/1ms ⇒ PNG 往返是纯浪费，降采样收益有限（@0.5 = 243ms / @0.25 = 140ms）。
  - **修法一（链式增量解码）**：第 0 帧 `new SKCodecOptions(0)`、第 i 帧 `new SKCodecOptions(i, i - 1)` 以第 i-1 帧为 priorFrame，复用单个 `SKBitmap canvasBitmap`（`SKImageInfo(width, height, Bgra8888, Premul)`）+ 一个 `byte[] pixelBuffer`；每帧 `new WriteableBitmap(new PixelSize(w,h), new Vector(96,96), PixelFormat.Bgra8888, AlphaFormat.Premul)` + `using (var locked = frameBitmap.Lock()) Marshal.Copy(...)`（**彻底去掉 PNG 往返**，与 `PreviewViewModel.FlattenAlphaSkia`、字体预览两处既有直拷范式一致）。`CopyPixels` 在 `RowBytes != width*4` 时逐行拷，避免把行填充字节当像素。实测 Test_03 1092→**182ms**、Test_04 4314→**361ms**（≈12×），且与独立解码**逐字节一致**（mismatchFrames=0、diffPx=0，scale 1/0.5/0.25 三档全 0 差异）。
  - **修法二（帧内存闸门）**：`GifDecoder.MaxAnimationFrames = 600`、`MaxAnimationBytes = 192MB`，`internal static bool ExceedsFrameBudget(int frameCount, long frameBytes)` 判「帧数超限 或 总像素内存超限」⇒ 只解首帧并把 `TotalFrameCount`（真实帧数）与 `IsFrameLimitApplied` 带出；单帧本身即超 192MB 时返回 null（避免一次分配出几百 MB）。返回类型 `List<GifFrameData>?` → `GifDecodeResult?`（`Frames` / `TotalFrameCount` / `IsFrameLimitApplied`）。
  - **UI 接线**：`PreviewViewModel` 新增 `IsAnimationFrameLimited`（派生通知 `HasAnimationControls`，限制生效时隐藏上一帧/播放/下一帧三键，而不是留一排点了没反应的键）+ `AnimationFrameLimitNotice`（三语 `Preview_AnimationFrameLimited`，`{0}` = 真实帧数）+ `_limitedTotalFrameCount`；`ShowGif` 开头复位、成功路径按 `limitedTotalFrames` 赋值、元数据 `FrameCount` 改用**真实帧数**（不是已解码的 1）、`OnCultureChanged` 按当前语言重算提示、`Clear()` 复位三者。`PreviewPanel.axaml` 的 `GifPreviewScrollViewer` 外包 `Grid RowDefinitions="Auto,*"`，提示行在 `Row=0`（空串时随 `IsVisible` 折起）。
  - **不动**：APNG（`ApngDecoder` 同样 PNG 往返，用户明确要求本轮只覆盖 GIF/WebP）。
  - **测试**：新增 `IcoParserPaletteTests`（5 例：4bpp/8bpp/1bpp 调色板 DIB 必须解出、4bpp 像素颜色必须命中调色板登记值、垃圾数据仍返回空）与 `GifDecoderTests`（5 例：链式解码与独立解码逐像素一致、预算内返回全部帧且位图是 `WriteableBitmap` 且时延 ≥50ms、`ExceedsFrameBudget` 帧数/内存/边界三档、坏文件返回 null、`GetFrameCount` 与 `TotalFrameCount` 一致）。素材用仓库自带 `docs/images/**.gif`，无外部依赖。真实样本另行一次性验过（ICO 两帧解出 32×32 且有透明像素、WebP 14/26 帧全解且解码 <1.2s），验完即删。
  - **验证**：`build -Target avalonia` 0 警告（Release `--no-incremental` 亦 0）、`i18n` 1487 key、`guards` 10 项、`test -Target ui-tests` 全绿（32 条存量警告，无新增）。
  - **踩坑**：`Bitmap.Save(Stream)` 无参重载已废弃（CS0618），测试里转 SkiaSharp 须写 `bitmap.Save(ms, new PngBitmapEncoderOptions())`。
  - **发布说明（规则 18）**：v0.5.7 尚未发布（最新 tag 仍是 v0.5.6），而报告者用的是已发布的 V0.5.6 ⇒ 属「上一版本已发布、用户实际可能遇到」，在 `RELEASE_NOTES.md` 的 `## v0.5.7` → `**修复 / Fixes**` 节顶部补一条中英文「修复」条目（含两条子项 ①②，中英镜像同长），截图占位 `docs/images/version/v0.5.7/Issue89Preview.png`（图待补）。
**2026-11-16** — 合并 beta 到 alpha：右键菜单心跳修复 / 压缩输出路径与输出方式重构 / 模板复查 / 命名预设单控件
  - **用户指令**：beta 分支上修了一批问题，要求合并进 alpha 并处理冲突。`git merge-base` = `4acd2a56`，beta 独有 9 笔（issue #80 心跳自愈 → 两次 alpha 合入 → 输出路径单一变量 → 输出方式三态收敛 → 模板复查修复 → 命名预设单控件 → 可编辑下拉边框），alpha 独有 6 笔（v0.5.8 的唯根处理 / 智能解压两档 / 发布说明 / 版本号 / 标签精简）。
  - **冲突 1（`src/MantisZip.UI.Avalonia/Models/CompressSettings.cs`）**：两侧都在位置记录末尾追加字段，解法 = 两侧全留，顺序为 beta 的 `DateTime? TemplateTimestamp = null` 在前、alpha 的 `RootMode` / `WrapRoot` 在后 —— 保持既有的位置参数前缀不变，`<param>` 文档同样两侧全留。
  - **冲突 2（`ViewModels/CompressSettingsViewModel.cs`，两处）**：`OnOutputModeChanged` 里 alpha 侧是 `NotifyRootModeAvailability(); RefreshOutputPathState();`，beta 侧重构成 `RecomputeOutputPath();`，且 beta 已删掉 `RefreshOutputPathState` / `TryAutoFillOutputPath` / `RefreshCombinedPath` / `ResolveCombinedArchiveName` / `ComposeManualOutputPath` / `IsOutputPathReadOnly` / `RefreshTemplatedOutputFileName` —— 解法 = 保留 `NotifyRootModeAvailability();` 并改接 `RecomputeOutputPath();`；`CaptureSettings()` 里两侧追加的 builder 字段合并成四行（`FileNameTemplate` / `TemplateTimestamp` / `RootMode` / `WrapRoot`）。
  - **冲突 3（`docs/KNOWN_ISSUES.md`，两处）**：KI 撞号 —— beta 的 KI-018（动态右键菜单自愈延迟）/ KI-019（`--compress-combined` 不接模板）/ KI-020（`{ext}` 目录源空串）/ KI-021（帮助示例固定 `.zip`）与 alpha 的 KI-018（两个入口初始目录 `父目录\包名`）冲突。**裁决依据 = 登记先后**：beta 那批「发现」于 2026-11-11 / 11-14，alpha 那条为 11-13 ⇒ beta 占 KI-018..021，alpha 那条重编号为 **KI-022**（标题与正文内容不动，只改编号），正文移到 KI-021 之后。连带改两处引用（`docs/PROGRESS.md` 的 11-13 智能解压条目、本文档 11-13 智能解压条目）里的 KI-018 → KI-022。
  - **冲突 4（`docs/PROGRESS.md`，两处）**：`#### 2026-11` 段落两侧各自追加了条目，解法 = 两侧全留并按「同月从新到旧、同日按提交时间从晚到早」重排（11-15 ×2 → 11-14 → 11-13 三态收敛 18:34 → 11-13 版本号 16:17 → 11-13 智能解压 15:34 → 11-12 唯根处理）；历史设计方案索引表保留 HEAD 的两行（智能解压两档 / 唯一根目录处理），其下紧跟自动合入的「压缩文件名模板」行。
  - **冲突 5（`docs/progress-avalonia-detail.md`，最大一处，跨约 128 行）**：两侧共 12 条条目撞在同一插入点，解法 = beta 块整体在前（最晚），alpha 的 11-13 各条按提交时间从晚到早，再接 11-12 两条；重排产生的 4 处三连空行已收成双空行。
  - **自动合并但需记住的两点**：①`RELEASE_NOTES.md` 把 issue #80 的「修复」两条塞进了 `## v0.5.7` 的「修复 / Fixes」之后，并新增「**变更 / Changes**」节（动态右键菜单改实验开关、默认关闭、设置页「安装/应用」不再重启资源管理器）—— v0.5.7 未发版，落在这里成立；②`docs/PLAN.md` 自动保留 beta 的「缺陷修复 —— 右键菜单用一次就消失（issue #80）」独立小节（`:90`，链接 `进行中/shell-menu-disappear.md`），位置在 v0.5.7 之前。
  - **共存核实**：`src/MantisZip.Core/Abstractions/CompressEnums.cs` 的 `CompressOutputMode` 现只有 `Manual` / `Separate`（`Combined` 已删），全仓无 `.Combined` 枚举用法残留（CLI 的 `--compress-combined` 走独立 `HandleCompressCombined` / `RunCompressCombined`）；`CompressSession` 里 `RootMode`/`WrapRoot` 与 `FileNameTemplate`/`TemplateTimestamp` 两批字段并存；`ResultPreviewService.AssembleCompressPreview` 尾参为 `fileNameTemplate, templateTimestamp, rootMode, wrapRoot`；`AppSettings` 七项（`CompressRootMode` / `CompressRootName` / `ExtractRootMode` / `SmartExtractRootMode` / `FileNameTemplateDialog` / `Quick` / `Separate`）与 `SettingsWindowViewModel` 四个 Options 集合全在。
  - **验证**：`-Task build` 的 `core`（7.3s）/ `avalonia --no-incremental`（40.3s）/ `tests`（7.7s）/ `ui-tests`（8.5s）全部 0 警告；`-Task test` 的 `tests`（11.1s）与 `ui-tests`（52.5s）全绿；`-Task check` 版本 0.5.8 六处、i18n **1516 key**（1513 + beta 新增 3 条）、10 条守卫全绿。

**2026-11-15** — 可编辑下拉外框缺一块：全局 TextBox 样式盖住 ComboBox 边框
  - **症状**：用户报「预设行那个下拉控件外面边框缺一块，鼠标划过时又正常」。截图与像素扫描一致：外框只剩右侧一段弧线，上边左半段、左边上半段整段纯白；100% 缩放下必现，125% 及以上消失，hover 后恢复正常。
  - **根因**：`App.axaml` 的「非热态 TextBox」样式（`TextBox:not(:pointerover):not(:focus-within):not(:disabled) /template/ Border#PART_BorderElement`，给普通输入框铺 `ThemeSurfaceBgBrush` 底）**同时命中了 Fluent ComboBox 可编辑模式内嵌的 `PART_EditableTextBox`**。ComboBox 自己画一圈 1px 边框，而这个内嵌 TextBox 占满左侧 68%，它的模板 Border 被涂成不透明纯白（`#FFFFFFFF`）后正好压在边框上 ⇒ 左半截边框消失。hover 时内嵌 TextBox 进入 `:pointerover`，选择器的 `:not(:pointerover)` 不再命中、白底让位，边框才露出来 —— 所以「划上去就正常」。二分定位：单独加 Fluent+主题 = 0/100 缺失；只加 TextBox 那条 `/template/ Border#PART_BorderElement` = 97/100 缺失；全量 App 样式 = 100/100。
  - **修法**：在选择器末尾追加 `:not(#PART_EditableTextBox)`，把可编辑下拉的内嵌 TextBox 排除在这条样式之外，并就地写注释说明为什么不能删（含上面这条 hover 机理）。内层 Border 是 TextBox 的**模板子级**，正常写法需要 `/template/`；而它已经在一条带 `/template/` 的选择器尾巴上，Avalonia 不支持双层 `/template/` 穿透（实测各种 `ComboBox /template/ TextBox#...` 写法都改不动它），只能按名字在源头排除。
  - **试过但无效（不要再走一遍）**：`ComboBox /template/ TextBox#PART_EditableTextBox` 设 `Background=Transparent`（画底的是 TextBox 自己的模板 Border，不是 TextBox 本体）；给它设 `Margin=1` 内缩（确实能把缺口从 99/100 降到 5/100，但属于绕过 —— 白底仍在、换个内边距就会复发）；设 `CornerRadius`（该 Border `BorderThickness=0,0,0,0` 不描边，形状无关）。
  - **回归测试** `tests/MantisZip.UI.Avalonia.Tests/ComboEditableBorderTests.cs`（2 例）：① 源码级 —— 读 `App.axaml` 定位那条选择器，断言含 `PART_BorderElement` 与 `:not(#PART_EditableTextBox)`；② 运行期 —— 并入真实 `App.axaml` 样式后物化 `TemplatePresetPicker`，断言内嵌 Border 的 `Background` 不是不透明实色画刷、ComboBox 外框 `BorderThickness.Left > 0`，并在 96 DPI 下渲染扫像素核对「上边左半段 / 左边上半段」缺失像素 ≤ 各段 1/4（缺陷复现时缺 98%/100%）。反向验证：把选择器里的 `:not(#PART_EditableTextBox)` 删掉，两例都红。
  - **测试环境要点（否则这条用例永远「单跑绿、全量红」或反过来）**：无头宿主 `TestAppBuilder` 用 `AppBuilder.Configure<Application>()`，**不跑 `App.Initialize()`、默认没有任何全局样式**，所以普通控件测试渲染出来一律「正常」，真机缺陷被完全掩盖；要复现必须先 `new MantisZip.UI.Avalonia.App(); app.Initialize();`，把拿到的 `Style` 逐个 `Remove` 掉 owner 再挂到**本用例自己的 `Window.Styles`**（不能直接塞 `Application.Current.Styles`：同进程里 `AboutWindowUpdateTabTests` / `PathBreadcrumbSuggestionClickTests` 等会往全局表里加 `FluentTheme` 与局部 `Style`，共用一张表结果随执行顺序漂移），另外还得补 `FluentTheme` 与 `ThemeLight.axaml` / `AppIcons.axaml` 两个资源字典，否则控件没模板、边框刷为空。
  - **验证**：`build -Target avalonia`（Release）0 警告；`test -Target ui-tests` 全绿（891 通过 / 3 跳过）。

**2026-11-15** — 命名预设改「可编辑下拉 + 图标按钮」单控件，压缩对话框与设置页三行共用
  - **起因**：用户提出「预设那行是下拉框 + 名字输入框 + 保存按钮，我记得有能同时充当框和输入框的控件，希望替换成它」。讨论后四项拍板：① 可编辑框里装**预设名**（不是模板文本）；② 选中已有预设要把它模板填进上方模板框；③「保存」「删除」都做纯图标按钮、紧挨下拉；④ 做成可复用控件，压缩对话框与设置页三行**一起替换**。追加三问：设置页也要能增删（原先计划写的是「增删只在对话框」）、改模板后预设名要保留（名字 = 要覆盖/要删除的那条）、存成功也要有提示。
  - **控件选型**：用 `ComboBox IsEditable="True"` 而非 `AutoCompleteBox`。`AutoCompleteBox` 打字时会把首个候选自动设成 `SelectedItem`（`Controls/PathBreadcrumb.axaml.cs:603` 有踩坑注释），而 `ComboBox.TextChanged` 只在**完全同名**（`CurrentCultureIgnoreCase` 精确比对）时才联动 `SelectedItem`，行为可预期。
  - **新控件** `src/MantisZip.UI.Avalonia/Controls/TemplatePresetPicker.axaml(.cs)`：`Grid ColumnDefinitions="*,Auto,Auto"` = 可编辑下拉 + 两个 `ToolbarIcon` 图标按钮（`IconSave` / `IconDelete`）。属性 `Presets` / `PresetName`(TwoWay) / `WatermarkKey` / `SaveToolTipKey` / `DeleteToolTipKey`，事件 `PresetSelected` / `SaveRequested` / `DeleteRequested`。**控件不碰 `AppSettings`、不回写模板文本** —— 存哪份设置、填哪个模板全由宿主决定。「选了预设 → 回填模板」只在**下拉打开期间选中项真的换了一条**时通知（`DropDownOpened` 记快照、`DropDownClosed` 比对引用），避免用户打字打出一个与已有预设全名相同的名字时被精确匹配、把正在编辑的模板顶成旧内容。名字对不上任何预设时「删除」自动禁用（点了没反馈的键看起来像坏键）。水印与按钮提示走 `LocalizationManager.T()`，订阅 `CultureChanged` 实时刷新。
  - **压缩对话框**（`Dialogs/CompressSettingsWindow.axaml:155-197`）：原「下拉 + 名字输入框 + 两个文字按钮」四件套换成单个 `TemplatePresetPicker`；提示行拆成两条 `TextBlock`（失败红 `ThemeStatusErrorBrush` / 成功次要色 `ThemeTextSecondaryBrush`），对应 VM 新增的 `TemplatePresetMessage` 双态。
  - **压缩 VM**（`ViewModels/CompressSettingsViewModel.cs`）：删 `SelectedTemplatePreset` / `NewPresetName` 与其回调，新增 `TemplatePresetName`、`IsTemplatePresetMessageError`、`IsTemplatePresetMessageSuccessVisible`、`ApplyTemplatePreset(preset)`；`SaveTemplatePreset()` 先判同名（覆盖 vs 新增）再给「已更新预设 X / 已保存预设 X」，失败仍是上限提示；`DeleteTemplatePreset()` 改按名字删。`OnFileNameTemplateChanged` **不再清空预设名**（早先那行会让「改完模板再存同名」变成新起一条）。
  - **设置页**（`Views/SettingsWindow.axaml:93-190`）：三行第 4 列换成同一个控件（`Tag="Dialog|Quick|Separate"` 分派），每行下方各挂错误/成功两条提示。`SettingsWindowViewModel` 删三个 `SelectedFileNameTemplatePreset*` + `HasFileNameTemplatePresets`，改为三组 `FileNameTemplatePresetName*` / `Message*` / `IsError*` 与 `ApplyFileNameTemplatePreset(row, preset)` / `SaveFileNameTemplatePreset(row)` / `DeleteFileNameTemplatePreset(row)`（直接改共享的 `AppSettings.Load()` 实例并 `Save()`，即时持久化）；新增 `Models/FileNameTemplateRow.cs` 枚举给 code-behind 的 `Tag` 分派用。
  - **i18n**：三语各新增 `Compress_FileNameTemplate_PresetSaved` / `_PresetUpdated`（`{0}` = 预设名）⇒ 1484 → **1486** key。
  - **测试**：`CompressSettingsViewModelTemplateTests` 按新语义改写（`PresetSelection_FillsTemplateAndKeepsName`、`EditingTemplateAwayFromPreset_KeepsPresetName`、`SavePreset_Success_ShowsSavedMessage`，超限用例补「错误色 / 成功色互斥」断言）；`SettingsWindowTemplateInsertTests` 的几何断言改量 `TemplatePresetPicker` 本体（内部 `ComboBox` 已不是网格直接子级，`Grid.GetColumn` 找不到它）；新增 `TemplatePresetPickerTests`（9 例：保存/删除事件带名字、名字对不上或为空时删除禁用、**宿主删预设后按钮跟着变灰**、`PresetName` 双向、水印本地化、图标按钮 `ToolbarIcon` + 提示、**打字撞名不回填 / 真从下拉换条才回填**）。
  - **验证**：`-Task build -Target avalonia` 0 警告、`-Task test -Target ui-tests` 全绿（889 通过 / 3 跳过）、`-Task test -Target tests` 全绿（1215 通过 / 3 跳过）、`-Task i18n` 1486 key、`-Task check` 10 条守卫全绿。
  - **踩坑记录**：`Avalonia.Controls.Primitives` 在本项目命名空间下需显式 `using`（否则 `TemplateAppliedEventArgs` 找不到）；`ComboBox` 没有 `DropDownOpenedEvent` / `DropDownClosedEvent` 静态 RoutedEvent 常量，只能用 `+=`/`-=`；自定义控件里定义名为 `Template` 的属性会隐藏 `TemplatedControl.TemplateProperty`（CS0108），因此控件根本不暴露模板文本属性。
  - **生命周期两个静默失效点（第二轮补）**：① 控件早先在构造函数里订阅 `CultureChanged` 与下拉事件、在 `OnDetachedFromVisualTree` 退订 —— 而设置页三行在 `TabItem` 里，切标签页就会「分离 → 重新附着」，退订后永不重挂，此后选中预设不再回填模板；改为 `OnAttachedToVisualTree` 幂等 `Subscribe()`（`_subscribed` 守卫）+ 分离时 `Unsubscribe()`。② 「删除」按钮的可点状态依赖「框里的名字现在还存不存在」，但宿主删预设是就地把项移出 `ObservableCollection`（`Presets` 属性引用不变，`OnPropertyChanged` 不会再来），不听集合事件按钮会一直亮着、点下去宿主找不到同名项默默返回；补 `INotifyCollectionChanged` 订阅（切换集合时迁移、分离时拆掉、重挂时按当前值补回）。

**2026-11-14** — 复查 v0.5.7 文件名模板实现：修 5 处接缝缺陷 + 清技术债（P3–P8）
  - **起因**：用户要求复查已归档的 `filename-template` 计划（`.omo/plans/已完成/filename-template.md`）。逐条核对代码后，计划声称的接缝（Core 渲染与校验、`CompressPathPlanner` 三入口、`ValidateForExecution` 第 ⑥ 步、窗口 `Rejected` 留窗、预设上限 20、CLI quick/separate 接模板）**全部真实存在**，但查出 7 项偏差；用户拍板「配图先不修，最终定稿再补文案和图，其他都修」⇒ 本轮修 P2–P8，P1（`RELEASE_NOTES.md` 文案与配图）留待定稿。
  - **P3 时间戳未冻结（数据可见缺陷）**：`{date}` / `{datetime}` 的时间戳此前只在预览侧定住（`CompressSettingsViewModel._templateTimestamp`，对话框打开时取），执行侧 `CompressSession.BuildRequest` 现取 `DateTime.Now` ⇒ 对话框跨午夜压缩时**预览显示 11-14、落盘 11-15**，违反计划「批开始时取一次，整批共用」。修法：`Models/CompressSettings.cs` 记录末尾新增 `DateTime? TemplateTimestamp = null`，`CaptureSettings()` 随载荷冻结 `_templateTimestamp`，`CompressSession` 改读 `settings.TemplateTimestamp ?? DateTime.Now`（`null` = CLI 无预览阶段，行为不变）。
  - **P4 预设上限提示占用错误槽**：`SaveTemplatePreset()` 超 20 条时把提示塞进 `TemplateError`，而 `IsTemplateErrorVisible = IsTemplateActive && TemplateError != null` ⇒ 模板本身合法时「文件名」格被顶成红框、可读的渲染结果被吞掉。修法：新增独立 `TemplatePresetMessage` + `IsTemplatePresetMessageVisible`，预设行下方一条独立 `TextBlock`（红字、单行省略 + ToolTip），存成功时清空；`TemplateError` 只留给模板自身的问题。
  - **P5 错误分类不可操作 + 帮助缺三条规则**：`DescribeTemplateError` 把 Core 的 `EmptyResult` / `InvalidChar` / `InvalidName` / `TooLong` 四类全归成一句「不是合法文件名」，用户不知道要改哪里。修法：三语新增 `Compress_FileNameTemplate_EmptyResult` / `_InvalidChar` / `_InvalidName`（写明设备名与尾点尾空格）/ `_TooLong`（`{0}` = 200）四个 key 并按 `FileNameTemplateErrorKind` 全分支；`Compress_FileNameTemplate_Markdown` 的「规则」段补三条：目录源 `{ext}` 渲染成空串、分别压缩时 `{name:auto}` 退化成 `{name}`、渲染结果校验（非法字符 / 尾点尾空格 / 设备名 / 200 上限，违反即确认被拦）⇒ i18n 1480 → **1484** key。
  - **P6 设置页空下拉**：`Views/SettingsWindow.axaml` 三行预设 `ComboBox` 缺 `IsVisible`（压缩对话框那两处早绑了 `HasTemplatePresets`）⇒ 无预设时设置页显示三个永远点不开的空下拉。修法：`SettingsWindowViewModel` 新增 `HasFileNameTemplatePresets` 并在 `ReloadFileNameTemplatePresets()` 里通知，三处补绑定。
  - **P7 技术债**：删 VM 私有 `GetFormatExtension()`（与 `CompressPathPlanner.GetFormatExtension` 重复一份，类内两处调用分别走两版），`OutputExtensionLabel` 改走 Core 唯一实现；`ResultPreviewService` 的 `switch` 删掉 `default:` 空分支改 `throw new ArgumentOutOfRangeException`（`CompressOutputMode` 只剩两值后它不可达，而旧实现在「新增模式忘了接线」时返回空预览树，界面表现为「没有内容可压缩」比异常更难查；编译器在删分支后报 `CS0165`，正是这条守卫起作用的证明）；四处陈旧注释里的 `Combined` 措辞改回「单包 / 合并模式」。
  - **P8 ZIP32 边界用例依赖磁盘**：`tests/MantisZip.Tests/Engines/ZipEngineTests.cs` 的 `IsMultiThreadedEligible_Zip32Limits_GuardBoundaries` 断言整条准入链，而它包含「临时盘剩余 ≥ 2× 总量」的实盘检查 ⇒ 本机可用空间 7.27GB 时，`totalSize=4294967293` 那条稳定判 `False` 使 `tests` 红（与模板无关的既有隐患：预检由 `0fd2e84c`（2026-10-23）引入，用例由 `4046b6ca`（2026-10-05）先写）。修法：从 `ZipEngine.CompressGroup.cs` 的 `IsMultiThreadedEligible` 抽出三个纯函数 `DescribeZip32LimitViolation` / `RequiredTempBytes` / `HasEnoughTempSpaceFor`（准入逻辑改为调用它们，日志串保留原文），用例改名 `DescribeZip32LimitViolation_GuardBoundaries` 并新增 `HasEnoughTempSpaceFor_RequiresTwiceTheInput`、`RequiredTempBytes_SaturatesInsteadOfOverflowing` 钉住「恰好够 / 差 1 字节 / long 饱和」三个边界，只断言纯策略、不碰磁盘。
  - **P2 留白登记**：计划自认的三条留白（`--compress-combined` 不接模板 / `{ext}` 对目录源为空 / 帮助示例固定 `.zip`）此前只在计划文档里，属规则 21 要求登记的「这次不修」。`docs/KNOWN_ISSUES.md` 新增 KI-019 / KI-020 / KI-021（现象 + `文件:行` 证据 + 阻塞类型 + 可判定复评条件），`docs/MAINTENANCE.md §9` 补一条留白索引链回三条 KI。
  - **测试**：`SavePreset_OverLimit_ReportsFriendlyError` 改按新语义断言（`TemplatePresetMessage` 非空、`TemplateError` 为空），新增 `SavePreset_OverLimit_DoesNotHideRenderedFileName`（模板合法时文件名仍显示 `report_bak`，正是 P4 的真机表现）与 `SavePreset_Success_ClearsPresetMessage`；`SettingsWindowTemplateInsertTests` 的几何断言只对**有效可见**的预设下拉比较（隐藏后 `Bounds` 恒 0，列序断言仍全量）。
  - **验证**：`build -Target core` 0 警告、`build -Target avalonia` 0 警告、`test -Target tests` 全绿（原磁盘依赖失败消失）、`test -Target ui-tests` 59.5s 全绿、`i18n` 1484 key、`guards` 10 项全绿。
  - **边界**：P1（`RELEASE_NOTES.md:16/:17` 仍写「模板下面还有一行实时示例」与「在『输出模式』下面新增『文件名模板』一栏」，而示例行已于 2026-11-12 卡片合并时删除；配图 `docs/images/version/v0.5.7/FileNameTemplate.png` 是合并前的三卡片界面）按用户决定留到最终定稿再修。

**2026-11-13** — 输出方式三态收敛为单开关（删除 `CompressOutputMode.Combined`）
  - **背景**：用户提出「输出方式的三态切换里，『自动父目录名』已被新增的文件名模板覆盖，等于是多余的，想把它去掉」。核对确认：`Combined` 在**引擎层**（`CompressService.CompressAsync` 的 `Manual` / `Combined` 两个 case 都是 `await CompressSingleAsync(...)`、`GetOutputPaths` 的 `Manual or Combined` 同一分支）、**预览装配层**（`ResultPreviewService.AssembleCompressPreview` 的 `case Manual: case Combined:` 落到同一块）、**路径推导层**（VM 的 `ComputeOutputPathForCurrentInputs` 两个分支都是 `ResolveOutputRoot` + `ResolveSingleBaseName`）与 `Manual` **逐行等价**；新开对话框时两者算出的路径逐字符相同。真正的差别只有三条：隐藏目录选择器、文件名框只读、跨盘时偷改 `OutputMode = Manual` 并弹 `Compress_CombinedUnavailable`。而它的命名效果 = 公共父目录名，正是模板里 `{name:auto}` 干的事。
  - **用户拍板三点**：① 枚举值不留（而不是只删 UI）；② 跨盘按「静默留空」处理（不弹提示）；③ 两态改成一个开关，「类似 Bandizip 里『把每个文件/文件夹添加到独立压缩包』，文本要好好斟酌」。
  - **Core 两态化**：`src/MantisZip.Core/Abstractions/CompressEnums.cs` 收成 `Manual`（单个压缩包）+ `Separate`（逐项压缩）并补 XML 注释；`CompressService` 删 `Combined` case、两处 `Manual or Combined` 收成 `Manual`、四处注释与 `CompressSingleAsync` 的异常文案（`"OutputPath is required for Manual mode."`）同步；`CompressPlan` 两条 `<param>` 注释同步；`CompressPathPlanner` 的 `OutputRootKind.CrossDrive` / `ResolveOutputRoot` / `ComputeSingleArchiveName` / `PlanSingle` 摘要改为「单包模式（Manual / --compress-quick / CLI 合并压缩）」。
  - **UI 两态化**：VM 删 `IsManualMode` / `IsSeparateMode` / `IsCombinedMode` 三属性，新增 `public bool IsPerItemArchive { get => OutputMode == Separate; set => OutputMode = value ? Separate : Manual; }`；`IsFileNameSectionVisible` / `IsQuickPathVisible` / `IsOutputFileNameReadOnly` / `IsOutputPathValid` 全改读它；`ComputeOutputPathForCurrentInputs` 删掉整段 `Combined` 分支（含 `AppMessageBox.Show(T("Compress_CombinedUnavailable")...)` 与偷改模式的写法）；`RefreshAutoRules` 删 `Combined` case、`Manual` 分支改读 `OutputPath` 主名；`LocalizedStrings` 注册去掉两个已删 key。XAML 把 `WrapPanel` 里三个 `RadioButton` 换成单个 `CheckBox`（`IsChecked="{Binding IsPerItemArchive}"`，文案复用 `Compress_OutputMode_Separate`）。
  - **跨盘新行为**：`ResolveOutputRoot` 返回 `CrossDrive` ⇒ 落点取不到 ⇒ `SeedManualOutputInputs` 不动两个输入面、`ComputeManualOutputPath` 返回 `null` ⇒ `OutputPath` 为 `null`、`IsOutputPathValid` 为 false、「开始」按钮禁用，用户自己选目录。不再有「偷偷切换模式 + 弹一个提示」的路径（那条路径依赖 `OnOutputModeChanged` 的重入守卫，是缺陷温床）。
  - **CLI / Shell 不受影响**：`App.CliCompress.cs` 的 `RunCompressCombined` 只把 `Mode` 从 `Combined` 换成 `Manual`（引擎路径本来就相同），`--compress-combined`、右键「压缩到（父目录名）」、`AppSettings.EnableCompressCombined` 全部保留。
  - **i18n**：三语删 `Compress_CombinedUnavailable` / `Compress_OutputMode_Combined` / `Compress_OutputMode_Manual`，`Compress_OutputMode_Separate` 改成开关文案（zh-CN「每个文件/文件夹各自成一个压缩包」/ zh-TW「每個檔案/資料夾各自成一個壓縮包」/ en「Each file/folder gets its own archive」）⇒ 1483 → **1480** key（三份文件保持 UTF-8 BOM + CRLF）。
  - **测试**：`CombinedMode_TemplateName_IsUsedInOutputPath` → `SingleArchiveMode_TemplateName_IsUsedInOutputPath`（去掉 `vm.OutputMode = Combined` 那行，断言不变）；新增 `PerItemArchiveSwitch_TogglesBetweenSingleAndSeparate`（不勾 ⇒ Manual + 路径非空 → 勾 ⇒ Separate + 路径 null → 取消 ⇒ 路径回到 `Path.Combine(dir, "switch.zip")`）。
  - **验证**：`-Task build -Target core` 0 警告、`-Task build -Target avalonia` 0 警告、`-Task test -Target tests` 与 `ui-tests` 全绿、`-Task i18n` 1480 key、`-Task guards` 10 项全绿。

**2026-11-13** — 重构：压缩输出路径「单一变量」+ 修三处命名缺陷（G / A / B）
  - **背景**：用户报「模板启用后改输出路径，预览树的输出路径不更新」，并进一步提出「能不能只建一个输出路径变量，所有显示与最终压缩都读它、所有修改都改它」。核对后确认后者的描述正是问题根源：读侧早就只有一个 `OutputPath`（执行载荷、预览树、`IsOutputPathValid` 全读它），坏在**写侧**有五个各自带守卫的入口（`ComposeManualOutputPath` / `RefreshTemplatedOutputFileName` / `SplitOutputPath` / `TryAutoFillOutputPath` / `RefreshCombinedPath`），彼此靠 `_isSyncingOutputPath` 防重入、靠 `_cachedManualPath` 存旧值，任一守卫写错就出现「显示与产物不一致」。
  - **缺陷 G（路径不跟随）**：`ComposeManualOutputPath` 早退于 `if (IsTemplateActive) return;`（注释说「由 `RefreshTemplatedOutputFileName` 负责」），但后者**没有任何从「目录变了」进来的调用点** —— 它只被「改模板 / 加源 / 改格式 / 构造」触发。于是改目录时 `OutputFileName` 跟着重渲染、`OutputPath` 原封不动，预览树停在旧目录，**实际压缩也写进旧目录**（`CaptureSettings` 与 `Plan` 读的是同一个旧值）。
  - **重构方案（用户拍板三点：`_cachedManualPath` 删、死属性删、先重构再修 A）**：`OutputPath` 从 `[ObservableProperty]` 改为**手写只读属性**（`private set`，setter 里只做 `NotifyCanExecuteChanged` + 条件刷新规则）；新增唯一入口 `private void RecomputeOutputPath()`，所有输入面（模式 / 目录 / 文件名 / 模板 / 格式 / 源列表 / 构造）变化后都只调它；`ComputeOutputPathForCurrentInputs()` 按模式分派到 Core 单实现；**每次调用都重建预览树**（路径相同不等于树相同，例如只新增源时路径不变但树要长出新子树），重入用 `_isRecomputingOutputPath` 挡。
  - **算法下沉 Core（消灭两套同名实现）**：`CompressPathPlanner` 新增 `OutputRootKind`（`NoSources` / `CommonParent` / `DriveRoot` / `CrossDrive` / `Unresolved`）、`OutputRootResolution`、`ResolveOutputRoot(...)`、`AllPathsSameDrive(...)`、`ResolveSingleBaseName(...)`、`ComputeManualOutputPath(...)`。VM 里原先 `TryAutoFillOutputPath` / `RefreshCombinedPath` / `RefreshAutoRules` 各写一遍 `Path.Combine(commonParent, archiveName + ext)`，现在 Manual 与 Combined 走同一份实现；`RefreshAutoRules` 的 Combined 分支改为直接读 `OutputPath` 的主名（规则文字与实际路径不可能再分叉）。跨盘**当时**仍保持历史行为：回退 Manual + 弹 `Compress_CombinedUnavailable` —— 同日后一笔「输出方式三态收敛为单开关」改掉了它（`Combined` 连同这个弹窗一起删除，跨盘改为静默留空、按钮禁用），见上方条目。
  - **顺带修掉的同类缺陷**：①Combined 模式下模板渲染出的主名**进不了输出路径**（旧代码 `RefreshCombinedPath` 只在个别时机跑，多数时候沿用 Manual 早前填的字符串）；②`Separate` 模式把中文提示串「自动：每个文件分别压缩到各自目录…」塞进 `OutputPath`（字段有时是路径有时是文案），现在一律 `null`，执行侧本来就由 `PlanSeparate` 决定；③`Manual→Separate→Manual` 往返不再恢复旧缓存字符串，按当前目录 + 文件名重算（旧缓存值可能在往返期间已过期，例如中途换过格式）。
  - **缺陷 A（分别压缩重名误报）**：`ValidateTemplateNow` 的 Separate 分支按**文件名**去重，但 `PlanSeparate` 让每个源落在**各自的父目录** —— `A/report.txt` 与 `B/report.txt` + 模板 `{name}` 会误报「会生成重名包」，而预览树按输出父目录分组显示两个 `report.zip` 完全合法。去重键改为 `OutputArchivePath` 全路径（`OrdinalIgnoreCase`），同目录同名仍会被拦下。
  - **缺陷 B（公共父目录前缀误判）**：`PathCommonality.FindCommonParent` 的 `StartsWith` 比较缺目录边界，`D:\a\b\x.txt` 与 `D:\ab\y.txt` 会返回 `D:\a`（应为 `D:\`），`ResolveAutoName` 因此拿到非盘符根、`{name:auto}` 渲染成 `a` 而非按设计回退。新增私有 `IsWithin(ancestor, candidate)`：`StartsWith` 命中后要求下一字符是 `\` / `/` 或长度相等。该算法自 `App.FindCommonParent` 下沉，旧合并命名同病。
  - **删掉的死代码**：`IsOutputPathReadOnly` / `OutputPathLabel` / `IsBrowseButtonVisible`（XAML 零消费者）、`_isSyncingOutputPath` / `_cachedManualPath`、`SplitOutputPath` / `ComposeManualOutputPath` / `RefreshTemplatedOutputFileName` / `RefreshOutputPathState` / `TryAutoFillOutputPath` / `RefreshCombinedPath` / `ResolveCombinedArchiveName`、私有 `AllPathsSameDrive` / `GetDefaultFileName`（全仓零调用者），以及孤儿 i18n key `Compress_SeparateSummary`（三语）⇒ `-Task i18n` 从 1484 回到 **1483** key。
  - **测试**：`PathCommonalityTests` 加 3 例「目录名互为前缀」（含「确实同属一个真祖先时仍要返回该祖先」的防过度修正用例）；`CompressSettingsViewModelTemplateTests` 从 14 例增到 20 例，覆盖 G 的两种表现（模板态改目录 / 非模板态改目录）、A 的正反两面（不同目录同名不报 / 同目录同名仍报）、Combined 模板名进路径、Separate `OutputPath` 为 `null`。
  - **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target tests` 与 `ui-tests` 全绿；`-Task check` 0.5.7 六处 / 1483 key / 10 条守卫全绿。

**2026-11-12** — 合并：`alpha` → `beta`（v0.5.7 发版前回流，冲突仅在三份文档）
  - **方式**：`git merge alpha`（带入 alpha 侧 11-12 三笔提交 —— 压缩设置窗「文件名」卡片合并 + 按钮样式归位、文件名模板三处交互缺陷、按钮样式选型规则与第 10 条守卫 `buttonstyle`）；产品代码与测试代码零冲突，冲突文件全部是 `docs/PLAN.md`、`docs/PROGRESS.md`、`docs/progress-avalonia-detail.md`。
  - **冲突根因**：beta 侧 11-11 的 issue #80（右键菜单「用一次就消失」）整节插在 v0.5.7 阶段小节之前，alpha 侧同时改写了同一处「v0.5.7 阶段头」（标题变「数据安全收尾与压缩文件名模板（✅ 已完成）」并把 Office 预览切片 3 移进 v0.5.10）—— 两侧在同一位置各自插入，形成搬运冲突。
  - **解法**：三份文件统一按「两侧全留 + 同月从新到旧重排」处理 —— `PLAN.md` 的 #80 小节保留在 v0.5.7 **之前**（用户拍板，最小改动且与当时实际顺序一致），beta 侧那行已过期的「🚧 进行中：对话策略 + KI-012 已完成，剩 Office 预览切片 3」标题删除、由 alpha 的 ✅ 标题接管；`PROGRESS.md` 与本文档里 #80 的条目排在 11-12 三条之后、11-11 文件名模板之前；行尾保持 CRLF、UTF-8 无 BOM。
  - **验证**：解完与 alpha 侧逐行比对只剩「#80 相关新增」（`PLAN.md` +8 行、`PROGRESS.md` +2 行、本文档 +15 行），抹去冲突区后与 alpha 逐字节一致；与 beta 侧比对只剩 alpha 的新增 + 有意删除的过期标题；无冲突标记残留；`-Task check` 版本 0.5.7 六处一致 / 三语 1484 key / 10 条守卫全绿，`-Task build -Target avalonia` 37.7s 0 警告，`tests` 22.4s 与 `ui-tests` 62.7s 全绿。
  - **边界**：`issue #80` 的计划文件已归档到 `.omo/plans/已完成/shell-menu-disappear.md`（2026-11-26 随计划台账审计归档），`RELEASE_NOTES.md` 的 v0.5.7 已含 #80 与文件名模板两条，本次合并不再改动。

**2026-11-13** — 交互：包内根目录四档标签精简 + 根目录名与下拉同行
  - **用户反馈（原文）**：「包内根目录四档 有几个文本太长，后面都是"唯一根目录"字样，可以去掉或适当精简。相应 ui 宽度也可以缩短。」「后面"根目录名"的控件应该跟下拉选框放在一行，以节省空间。」
  - **标签精简**（只改值、key 不变，三语 key 数仍 1513）：`保持原样` / `智能去根` / `智能加根` / `始终加根`（zh-TW：保持原樣 / 智慧去根 / 智慧加根 / 始終加根；en：Leave as is / Smart strip / Smart wrap / Always wrap）。原先四档都把「唯一根目录」这个**前提条件**写进名字里，而它本就缩在「包内根目录」标题下 —— 前提条件交给 ToolTip（`*_Tip` 一字未改）与那行灰字说明承载。
  - **连带改文案**：两条灰字说明里写死了旧长名，会自相矛盾 ⇒ `Compress_RootMode_Hint_StripUnavailable` 与 `Extract_RootMode_Hint_StripUnavailable` 改为「智能去根」。
  - **压缩对话框**（`Dialogs/CompressSettingsWindow.axaml`）：原「下拉一行 / 灰字一行 / 根名一行」三行改成「下拉 + 根名同一行」——`Grid ColumnDefinitions="150,*"`，下拉定宽 150 靠左、根名组（`Grid ColumnDefinitions="Auto,*"`，标签 + 输入框）吃掉剩余宽度并挂 `IsVisible="{Binding IsWrapRootVisible}"`，不套根时整组隐藏、下拉原位不跳动。**内层必须用 Grid 而不是横向 StackPanel**：StackPanel 里子控件只拿到自身想要的宽度，输入框会被 watermark 字数决定宽窄、撑不满剩余空间（首版写成 StackPanel，截图里输入框只有半截）。
  - **解压对话框** 与 **设置页三处**：`MinWidth="240"` → `Width="150"`（解压端 + 压缩默认值 + 解压默认值 + 智能解压两档）；设置页「包内根目录 + 默认根目录名」改成 `Grid ColumnDefinitions="*,*"` 各占一半。
  - **发布说明与配图同步**：`RELEASE_NOTES.md` 的 v0.5.8 章节里 13/17/19 行的旧长名全部改短（含「原样（不调整）」→「保持原样」、英文 "keep as-is" → "Leave as is"），两张配图重拍 —— `CompressRootFolder.png`（1082×873，两个散装文件 + 始终加根，下拉「始终加根」与「根目录名」同行，下方灰字「当前源不满足「智能去根」的条件（需只选中一个目录），该选项已隐藏。」）、`ExtractRootFolder.png`（1198×832，解压设置窗「压缩包顶层目录」下拉「智能加根」）。
  - **验证**：`-Task i18n` 1513 key 三语一致；`-Task build -Target avalonia -ExtraArgsJson '["-c","Release","--no-incremental"]'` ✅ 18.4s / 18.9s **0 警告**；真机逐屏核对（压缩窗四档下拉、解压窗、设置页压缩/解压两个页签）。
  - **踩坑**：①真机截图不能用 `GetWindowRect`（含 DWM 阴影，右侧会带上一条别的窗口残影）⇒ 改用 `DwmGetWindowAttribute(hwnd, 9 /*DWMWA_EXTENDED_FRAME_BOUNDS*/)`；②`SetWindowPos` 同时给 `SWP_NOSIZE` 与尺寸会静默忽略尺寸，想按指定尺寸取景必须只传 `SWP_NOACTIVATE|SWP_FRAMECHANGED`；③设置窗没有 CLI 参数（`--settings` 不被识别），得先开主窗口再点 Tools → 设置；④主窗口工具栏「工具」菜单在图像 x≈168（不是 x≈192），点偏了会落到「视图」菜单。

**2026-11-13** — 版本号升级 v0.5.8（6 处同步）
  - 按 Version bump checklist 从 0.5.7 改到 0.5.8：`src/MantisZip.UI.Avalonia/AppConstants.cs` 的 `Version`、`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj` 的 `<Version>`、`installer.iss` 与 `installer-selfcontained.iss` 的 `#define MyAppVersion` 兜底值、`docs/PLAN.md` 与 `docs/PROGRESS.md` 的当前版本。
  - **没动 `RELEASE_NOTES.md`**：v0.5.8 章节已在 `b88cace8` 里按 0.5.8 的四个安装包名写好，六处此前反而停 0.5.7，本次是把两边对齐。
  - 校验：`-Task version` 六处全为 0.5.8；`-Task check` 三项全绿（三语 1513 key、10 条守卫 `failedCount: 0`）；`-Task build -Target avalonia -ExtraArgsJson '["-c","Release"]'` ✅ 34.3s **0 警告**。
  - 编码：两份 `.iss` 保持无 BOM + CRLF（首字节 59,32,77，`loneLF=0` / `loneCR=0`），改动仅 `#define` 一行。

**2026-11-13** — 文档：v0.5.8 发布说明章节 + 回补 v0.5.7「插入占位符」+ 修 v0.5.6 重复小标题
  - **背景**：v0.5.8 两项（唯一根目录四态、智能解压两档）都已提交（`5f2ed247` / `70ac43d8`），用户要求现在就把发布说明写完，避免像 v0.5.7 那次攒到最后才发现内容放错节又返工。
  - **v0.5.8 章节**（`RELEASE_NOTES.md` 顶部，`## v0.5.8`）：文件说明中英各一段（四个安装包名按 0.5.8 命名）；「界面 / UI」三条 —— 压缩/解压两侧的「包内根目录」四档下拉（含根目录名、不适用档位从下拉拿掉 + 说明、预览树与实际输出共用判定）、智能解压两档（加根默认与旧行为逐型等价、去根去掉唯一顶层目录、三个入口共用设置）、解压设置窗默认目标目录改压缩包所在目录（两处可见差异：单根包少一层、散装包多一层）+ 两条配图；「修复 / Fixes」一条 —— 智能解压状态栏文案与代码不符（v0.5.6 已发布版本即存在）。
  - **配图**：新建 `docs/images/version/v0.5.8/`，`CompressRootFolder.png`（1096×899，压缩设置窗选「始终添加唯一根目录」后出现「根目录名」输入框、右侧预览树显示 `mz-shot.zip / 7zip`）、`ExtractRootFolder.png`（1196×799，解压设置窗四档 + 目标目录已是父目录 + 预览树 `photos 2 项`）。
  - **回补 v0.5.7**：`c202a208`（文件名模板一键插入占位符）此前只在模板那条里隐含，未独立成条 ⇒ 在 v0.5.7「界面 / UI」的模板配图之后新增一条中英 + 配图 `docs/images/version/v0.5.7/InsertPlaceholder.png`（740×320，点开「插入占位符」列出 8 个占位符及说明）。
  - **顺带修**：v0.5.6 段落里「**性能 / Performance**」小标题重复出现两次（`ce a346d6` 归位时留下的），合并为一节；条目之间空行不统一（部分中英之间连排）已补齐。
  - **校验**：`loneLF=0` / `loneCR=0`；图片引用 80 条全部存在（0 断链）；`## v0.5.8`(1) / `## v0.5.7`(27) / `## v0.5.6`(53) 顺序正确；无连续空行。
  - **未做**：`AppConstants.Version` 等 6 处仍是 0.5.7 —— 按规则 2，版本号只在用户明确要求时才改，本次只写文档不动版本。

**2026-11-13** — 功能：智能解压两档（加根 / 去根）+ 解压落点统一（v0.5.8 第二项）
  - **背景**：v0.5.8 第一期做完「包内根目录」四态后，用户发现「智能解压」仍走老逻辑（单根 → 父目录、散装 → 父目录\包名），而解压设置对话框默认又是 `父目录\包名`，三处语义并存，判定这属于**半成品**：「要不然现在的 v0.5.8 里面是个半成品的计划，用户体验反而下降」。遂并入本阶段做第二项。
  - **需求边界（用户逐轮拍板）**：不是三档/四档，只两档「智能加根 / 智能去根」；加根语义 = 今天的行为；去根按 `ArchiveRootPolicy.Resolve(SmartStrip, hasSingleRoot)` 原义——**没有唯一根就不剥不加**（散装/多根包原地平铺），不是仍建包名子目录；最终统一成「两档 dest 都是父目录，只换根策略」。
  - **核心设计**：`backup.zip` 在 `D:\dl\` 时，加根档 = `dest=parentDir` + `SmartWrap`（单根 → 不叠层 = `D:\dl\photos\a.jpg`；散装 → 加包名根 = `D:\dl\backup\x.txt`），**逐型等价于改动前**（原来 dest 里隐含的 `\包名` 那层改由 `SmartWrap` 显式补回）；去根档 = `dest=parentDir` + `SmartStrip`。不变量：每个包解压后必然落在一个文件夹里，那个文件夹要么是包自带的根名、要么是包名。
  - **设置项**：`AppSettings.SmartExtractRootMode`（默认 `SmartWrap`，新增）；`ExtractRootMode` 默认值 `Original` → **`SmartWrap`**（否则对话框默认父目录后，散装包会直接平铺到包所在目录）。新增 `ArchiveRootPolicy.NormalizeSmartExtractMode(mode)`，非 `SmartStrip` 一律回落 `SmartWrap`——**不回落 `Original`**：那会让「散装包建包名目录」彻底消失，手滑改个数字就静默退化成平铺，比报错更难排查。
  - **GUI**（`ViewModels/MainWindowViewModel.Extract.cs`）：`SmartExtract()` 的 `dest` 改恒为 `parentDir`，`ExtractRootPlan.Resolve(mode, _allRawItems, CurrentArchivePath)` 一次算出 `(stripRoot, addRoot)`；`LegacyExtractOptions` / `CreateLegacyExtractOptions` 加两个可选形参透传给 `SelectedItemsExtractService.CreateExtractOptions`；状态文案改按**实际动作**三选一（`SmartExtractSummaryKey`：有 addRoot → `Status_SmartExtractAddedRoot`、有 stripRoot → `Status_SmartExtractStrippedRoot`、都没动 → `Status_SmartExtractUnchanged`）——旧实现按 `hasSingleRoot` 二分、给单根包配「已剥离根文件夹」，但那段代码从没剥过任何东西。
  - **CLI**（`App.CliExtract.cs`）：`ResolveSmartDestCliAsync` 返回 `(TargetDir, StripRoot, AddRoot)` 三元组（落点与根策略同源，一次列包），`ResolveSmartDestWithPasswordAsync` 返回四元组并在 `PasswordRetryLoop` 内一次取全；单文件叶子 `RunCliExtractWithProgressAsync` 加两尾参透传；多文件批处理 `RunCliDirectExtractBatchAsync` 的冲突 options 从**循环外挪进循环内逐包重建**（否则上一包的剥根/加根会串到下一包，多选混解时落点错乱）。
  - **对话框默认落点**（`ViewModels/ExtractSettingsViewModel.cs:385`）：`DestinationPath = Path.Combine(dir, name)` → `Path.GetDirectoryName(archivePaths[0])`。两处有意偏差（用户明确认可、且被称为「开发这个功能的原因之一」）：单根包默认少一层（`SmartWrap` 遇已有唯一根故意不动）；自定义目标目录下散装包多一层（根策略默认值变成智能加根影响所有目标目录）。
  - **解压后打开目录**（`Services/SmartOpenPathResolver.cs`）：新增纯函数 `ResolveOpenPath(dest, stripRoot, addRoot, commonRoot)`（加根 → `dest\加的那层`、剥根 → `dest`、未动 → 回落 `commonRoot`）+ 已知计划重载，**不再二次列包**（源包可能已被「完成后删除压缩包」删掉）。`OpenExtractedFolderAsync` 加两参。
  - **设置页**（`Views/SettingsWindow.axaml` + `SettingsWindowViewModel`）：解压页签「压缩包顶层目录」之后、双击行为之前，新增「智能解压」卡片（两档 `ComboBox`，选项文案复用解压端四态的 `Extract_RootMode_SmartWrap` / `_SmartStrip`，不新增两档标题 key）；`Values` 存 `nameof(...)` 而非数值，将来加减枚举值不会让旧配置错位。
  - **i18n**：1510 → **1513 key**。替换 `Status_SmartExtractNamed` / `Status_SmartExtractSingleRoot` 为三条新文案，`MainWindowViewModel.cs:293` 登记数组同步；新增 `Settings_SmartExtract` / `_Desc`。
  - **测试**：新增 `SmartExtractSummaryKeyTests`（4 例：加根 / 剥根 / 未动 / 两者都给时以加根为准）、`SmartOpenPathResolverTests` 补 6 例 `ResolveOpenPath`；`ArchiveRootPolicyTests` 补 10 例（`NormalizeSmartExtractMode` 六值 + 两档 × 单根/散装指令表）；`SmartExtractTests` 里两个**自证式假用例**（把 dest 公式抄一遍再断言，等于测测试自己的算术）改成断言 `ArchiveRootPolicy.Resolve` 的指令；`SmartExtractPasswordTests` 3 处解构适配四元组；`ExtractSettingsViewModelTests` 默认落点断言按新语义更新（`C:\archives\test` → `C:\archives`）。
  - **真机验证**（CLI 六格 + GUI 三格 + 对话框两格，夹具 `single-root.zip` / `loose.zip` / `multi-root.zip`）：加根档单根 `photos\a.jpg` 不叠层、散装 `loose\x.txt`、多根 `multi-root\a\p.txt`；去根档单根 `a.jpg`、散装 `x.txt`、多根 `a\p.txt`；状态栏三条文案与动作一一对应（「已添加顶层文件夹」/「已去除顶层文件夹」/「目录结构未改动」）；对话框打开时目标目录就是父目录、预览树根节点 = 父目录、散装包选「智能去除」时置灰并提示「该压缩包没有唯一顶层目录，『智能去除』选项已隐藏」。
  - **验证**：`core` 17.1s / `avalonia` 24.8s（Release，含 `--no-incremental`）0 警告；`tests` 11.9s；`ui-tests` 82.6s 全绿（914 passed / 0 failed / 3 skipped）；`i18n` 1513 key 三语一致；`check` 10 条守卫全绿。
  - **踩坑**：①`SmartExtractPasswordTests` 解构从 2 元组改 4 元组后报 `CS8132: Cannot deconstruct a tuple of '4' elements into '2' variables`；②三份 json 不能用整文件 `Replace`——一次正则批量替换把 `"Settings_Extract_RootMode":` 误改成 `"Settings_SmartExtract_":`，另一次把两条 key 挤进同一行导致 `ConvertFrom-Json` 报 `After parsing a value an unexpected character was encountered: S`，还有一次 en 那份顶掉了下一行 `Compress_FileNameTemplate_Token_Name`；**教训 = 改三份 json 一律「按行号定位 + 逐条 edit」**；③真机抓图必须先把窗口 `SetWindowPos` 到固定位置并置顶，否则 `CopyFromScreen` 截到的是压在上面的别的窗口（本轮因此白跑两次）；④`GetWindowRect` 返回含标题栏的整个窗口矩形，图像坐标 ≠ 屏幕坐标，点击位置必须用 `rect.Left/Top + 图像偏移`。
  - **留白**：`ExtractDestination` 设置项与对话框默认落点仍无关联（既有债务）；右键「解压选中项到…」与拖拽兜底仍用 `父目录\包名`（用户另有计划，已登记 **KI-022**）；CLI 解压后打开文件夹（`cli-extract-open-folder.md`，v0.5.9）；三个 CLI 根策略参数未加。

**2026-11-12** — 功能：唯一根目录处理（v0.5.8 唯一一项，压缩/解压两侧各四态）
  - **背景**：GitHub issue #35 的线 1（线 2 的选择器手势吐槽已由 v0.5.6 的 `checkbox-mode-consistency` 解决）。压缩时源目录本身那一层要不要带进包里、解压时包里那层唯一根要不要剥掉，此前只有右键「智能解压」一个自动判定入口，设置窗里没有任何手动选项。
  - **决策层（Core 新增 `src/MantisZip.Core/Utils/ArchiveRootPolicy.cs`，192 行）**：`enum RootDirectoryMode { Original = 0, SmartStrip = 1, SmartWrap = 2, AlwaysWrap = 3 }`（**数值即持久化契约**）、`readonly record struct RootAdjustment(bool Strip, bool Wrap)` + `None` + `IsActive`、`Resolve(mode, hasSingleRoot)`、`HasSingleSourceDirectory`、`GetSourceStripName`、`GetWrapName(preferredName, fallbackArchivePath)`、`Apply(relativePath, stripRoot, wrapRoot)` → `string?`（剥→加，目录条目剥空返回 null）、`Apply(..., adjustment, ...)`、`SanitizeDirectorySegment`（非法字符 `< > : " / \ | ? *` + 控制字符 → `_`）。②③ 各自只在条件成立时动手且**永不叠加**（一个输入要么是唯一根要么不是），④ 是无条件强制版。
  - **压缩端落点**：`FileScanner.CollectFiles` 接 `rootMode`/`wrapRoot`/`archivePath`（第 7 个可选参数，XML 注释写明引擎侧**必须**传，否则根名回落成 `archive`）；`SourceEntryEnumerator.Enumerate` 同步透传（进度窗「列表」模式的 Pending 行靠它拿 Key）；`SevenZipEngine` 的 `CompressFileDictionary` 走同一条策略；`CompressRequest` 加 `RootMode`/`WrapRoot`。`CompressSettings` record 末尾追加两个位置参数（带默认值，避免破坏既有 21 参构造调用），`CompressSession.BuildRequest` 映射，`CompressSettingsViewModel.CaptureSettings` 回填。
  - **解压端落点**：`ExtractPathResolver` 的 `ResolveRelativePath(entryKey, currentFolder, preserveFullPath, stripRoot, addRoot)` 与 `ResolveAll` 加两个可选参数，**叠序不可换**（先 `ArchiveRootPolicy.Apply` 剥/加根，再 `TrimCurrentFolderPrefix` 裁浏览前缀，最后 `SanitizeEntryPath`）；新增 `EntryOutputPath.ResolveRelative`/`EffectiveStripRoot`/`EffectiveAddRoot` 提供执行侧同一份解析。`ExtractSettings` 加 `RootMode`，三条执行链（`ExtractFlow.ExtractAsync` 第 11 个可选参数、`ExtractSession` 的三处、`SelectedItemsExtractService.ExtractEntriesAsync` 末尾两参）全部接上。
  - **「预览 = 实际」的接缝**：新增 `src/MantisZip.UI.Avalonia/Services/ExtractRootPlan.cs`（83 行）—— `Resolve(mode, entries, archivePath)` 与 `ResolveAsync(engine, archivePath, password, ct, nameEncoding, mode)`，原样模式零额外开销；`adjustment.Strip && stripRoot == null` 时返回 `(null,null)`（宁可不动，不要「剥了但没名字」的半生效）。`ExtractSettingsViewModel` 的预览与执行都从这一个入口取，多包批处理逐包解析（不能用勾选子集判定，勾了一半的唯一根包子集里可能没有根）。压缩侧 `ResultPreviewService.AssembleCompressPreview` 接 `rootMode`/`wrapRoot`，用 `ProjectForRootMode` 把源目录那一层投影掉。
  - **UI 形态（用户 2026-11-12 拍板改过一次）**：初版是竖排四颗 `RadioButton`，用户说「做成 radiobox 太浪费空间了」，改为**四态 `ComboBox`**，且不可用档位**从选项里直接拿掉**（不是置灰）—— 下拉里剩几项一目了然，配一行灰字说明「为什么少了几项」，既省 3 行高度，也不留「选了却什么都不发生」的死选项。压缩端条件：② 仅当 `SelectedPaths.Count == 1 && Directory.Exists(SelectedPaths[0])`，③④ 需 `OutputMode != Separate`；解压端：② 仅当 `ArchiveStructureAnalyzer.HasSingleRootDirectory(_firstArchiveEntries)`，③④ 恒在。默认档位落在不可用档位时**静默退回 `原样`**（`NotifyRootModeAvailability` 里做，否则用户会看到一个选项消失但选中值仍挂在上面）。选项 `Value` 存**枚举名**而非数值（`nameof(RootDirectoryMode.X)`），将来加减枚举值不会让旧配置错位。
  - **设置与持久化**：`AppSettings` 新增 `CompressRootMode`/`CompressRootName`/`ExtractRootMode` 三项；设置窗「压缩 → 包内根目录」与「解压 → 压缩包顶层目录」两组默认值（下拉 + 默认根名），对话框每次按设置里的值载入、单次选择**不回写**（与文件冲突策略一致）。`SelectedCompressRootModeOption` 找不到匹配值时回落到第一项，`Save()` 里 `ParseRootMode(value, fallback)` 用 `Enum.TryParse` + `Enum.IsDefined` 双保险。
  - **两个真缺陷（过程中抓出并修掉）**：
    1. `ArchiveRootPolicy.Apply` 无条件走 `ArchivePath.Normalize`，把分隔符统一成 `/`，破坏了「原样模式逐字节不变」的承诺 —— 表现为 `SourceEntryEnumeratorTests.Enumerate_DirectorySource_UsesDirNamePrefixAndLeafName` 断言 `data\a.txt` 时失败，真机上则是进度窗「列表」模式的 Pending 行永远等不到终态。修法：两个根段都没给时**原样返回、不做归一化**（`if (string.IsNullOrEmpty(stripRoot) && string.IsNullOrEmpty(wrapRoot)) return relativePath;`），并补三个用例钉住。
    2. `FileScanner.CollectFiles` 调 `GetWrapName(wrapRoot)` 时没传 `fallbackArchivePath` ⇒ 根名恒回落成字面量 `archive`，而预览侧 `ResultPreviewService` 传了 `effectiveOutputPath`，于是「预览显示 `mz-rootqa/`、实压出来 `archive/`」（只有 ZIP/TarGz 有此问题，7z 那条路径本来就传了 `outputPath`）。修法：`CollectFiles` 加 `archivePath` 参数，`ZipEngine.Compress.cs` 与 `TarGzEngine` 各自传 `outputPath`，`CompressFlow.SeedEntryItemsAsync` 改为接整个 `CompressRequest`。
  - **测试（107 例）**：Core 75 —— `ArchiveRootPolicyTests` 39（四态 × 单根/散装/多根/空/纯目录条目、`Apply` 的三种空路径与「无根段不归一化」、根名净化、`Resolve` 不叠加）、`ExtractPathResolverRootModeTests` 14（剥根/加根/剥+加/叠序/根目录条目被丢弃/`ResolveAll` 一致）、`FileScannerRootModeTests` 13（四态 entry 名 + 根名缺省 + 非法根名净化 + 文件数与字节数不变）、`CompressRootModeTests` 9（端到端读回 ZIP 中央目录与 TAR.GZ 条目名）；UI 32 —— `ExtractRootPlanTests` 19、`RootModeDropdownTests` 13（不可用档位不出现 + 默认档位失效退回原样 + 提示文案随可用性变化 + 选项写回枚举名）。
  - **验证**：`-Task build -Target core` 与 `-Target avalonia` Release `--no-incremental` 均 **0 警告**；`tests` 15.9s 全绿、`ui-tests` 57.1s 全绿；`-Task i18n` **1510 key** 三语一致；`-Task check` **10 条守卫**全绿。
  - **真机矩阵（全过）**：夹具 `%TEMP%\mz-rootqa\`（`7zip/a.txt` + `7zip/inner/b.txt`、`other/c.txt`）与 `%TEMP%\mz-rootqa2\`（`single-root.zip` 含 `photos/a.jpg`+`photos/b.jpg`、`loose.zip` 含 `x.txt`+`y.txt`）。压缩端 ①原样保留 `7zip/` 层、②单目录源去掉该层、③单目录源结构不变而多源变 `<根名>/7zip、other`、④变两层 `<根名>/7zip/`；多源时②正确消失。解压端唯一根包②预览与实解都少一层（`a.jpg` 直接在目标目录）、③不动、④多得 `<包名>/photos/`；散装包②消失并显示说明。
  - **踩到的环境坑**：`--open <包>` 才是「打开主窗口」；**单给路径当参数只会弹「压缩设置」窗**。`GetWindowRect` 含标题栏 ⇒ 截图图像坐标 ≠ 屏幕坐标，点击前要 `SetForegroundWindow` 且用 handle 相对坐标。改动 XAML 后必须 `--no-incremental` 构建；旧进程锁着 dll 时会一次性报 43 条 `MSB3061`，`Stop-Process` 后即过。

**2026-11-12** — 计划调整：单开 v0.5.8 做「唯一根目录处理」，原 v0.5.8–v0.5.10 依次顺延
  - **背景**：v0.5.7 三项（冲突策略 / KI-012 / 文件名模板）已全部完成，版本号六处仍是 0.5.7；用户指派下一个计划为 `compress-extract-root-mode.md`（GitHub issue #35 线 1，10-16h），而它此前只登记在 B 档、没有排进任何阶段。
  - **归属裁决（用户拍板）**：**单开 v0.5.8 只做这一项**，原 `v0.5.8 拖拽收尾与碎片清仓` 顺延为 **v0.5.9**、`压缩任务队列` → **v0.5.10**、`新功能与债务` → **v0.5.11**。版本号暂保持 0.5.7，不在本轮升版本（规则 2）。
  - **`docs/PLAN.md` 改动**：`:6` 最后更新 → 2026-11-12；新增 `### 阶段 v0.5.8 —— 唯一根目录处理（压缩去目录 / 套根 + 解压剥根，约 10-16h）` 小节（2026-11-12 新增说明 + 功能表一行 + 验收口径）；三个旧阶段标题与两处验收口径按「从高到低」改号；正文引用同步（B 档队列行「已排入 v0.5.10」、进行中表「已排入 v0.5.9」、依赖链 `progress-bar-segments → v0.5.9`、v0.5.11 的「v0.5.10 队列窗强制开编译绑定」、B 档头部「后移到 v0.5.11」）；`## 进行中` 5 条 → **6 条**（标题改「2 条已排入 v0.5.x，4 条待排 / 已在做」），表首插入本计划行。
  - **计划文件**：`.omo/plans/未开始/compress-extract-root-mode.md` → `git mv` 到 `进行中/`；头部状态改「🚧 进行中（2026-11-12 开工，v0.5.8 唯一一项）」并加一行阶段归属说明。
  - **验证**：`-Task check` 全绿（0.5.7 六处 / 1483 key / 10 条守卫）。

**2026-11-12** — 规则：按钮样式选型写进 AGENTS.md 规则 4，并新增第 10 条守卫 `buttonstyle`
  - **背景**：同一天压缩设置窗 4 个按钮 + 设置页 3 个按钮误挂 `ToolbarButton`，表现为比同排输入框高半头、底色与卡片不一致。用户要求先把这条写进 `AGENTS.md`，避免后续新增按钮重复同一错误。
  - **判据**：`ToolbarButton` / `ToolbarIcon` 只属于「贴在窗口头部条上的工具栏」（主窗口工具栏、内容区工具条、结果树工具条、进度窗底部开关行），判断依据是**容器底色**而非按钮形态 —— `ThemeHeaderBgBrush` 头部条才挂；`ThemeSurfaceBgBrush` 卡片（设置窗/对话框）里，有文字的按钮不挂 class 用全局 `Button` 默认样式，纯图标按钮只挂 `ToolbarIcon`。
  - **同批补的一条**：自定义 `Button` / `ToggleButton` 子类必须覆盖 `protected override Type StyleKeyOverride => typeof(Button);`，否则 Avalonia 按子类类型找不到 `ControlTheme`，控件没有模板、`Click` 永不触发（`Controls/PlaceholderInsertButton.cs` 实测 `clicks=0`，补上即好）。
  - **守卫 `buttonstyle`**（`scripts/verify-repo.ps1` 的 `Test-GuardButtonStyle`）：① 扫 `src/MantisZip.UI.Avalonia/Dialogs/*.axaml` + `Views/SettingsWindow.axaml`（共 31 个 XAML），`Classes` 按空白切 token 后含 `ToolbarButton` 即失败（避免误伤 `ToolbarButtonIcon` / `ToolbarButtonLabel`）；② 扫 `src/` 全部 `.cs`，`class X : Button/ToggleButton` 同文件无 `StyleKeyOverride` 即失败。
  - **红绿验证**：绿 = 10 条守卫全过（`xamlFiles: 31`、`buttonTypes: 1`）；红①临时在 `Dialogs/HelpDialog.axaml` 插 `<Button Classes="ToolbarButton" Content="probe" />` → 3 处命中、`failedCount: 1`；红②临时删掉 `PlaceholderInsertButton.cs` 的 `StyleKeyOverride` → 1 处命中、`failedCount: 1`。两次都从原文还原。
  - **同步**：`docs/MAINTENANCE.md` 的「九条规则守卫」改十条、加 `buttonstyle` 行与覆盖边界说明；`AGENTS.md` 维护脚本文具表的 `-Task guards` 行补「按钮样式选型（规则 4）」。
  - **验证**：`-Task check` 全绿（0.5.7 六处 / 1483 key / 10 条守卫）。

**2026-11-12** — 界面：压缩设置窗「文件名」卡片合并 + 按钮样式归位
  - **背景**：用户报三个问题 —— ①新增的几个按钮误用了 `ToolbarButton`；②文件名模板应放到输出路径下面并与原有文件名显示合并；③原有文件名显示与新增提示文本内容重复。先讨论后动手，四项拍板：合成一张「文件名」卡片、普通按钮回归全局默认样式、删示例行及其属性与两个 key、帮助按钮留在标题行右侧。
  - **根因**：`ToolbarButton` 是主窗口工具栏专用样式（`App.axaml:181`，`Height=ControlHeightLg` + `Background=ThemeHeaderBgBrush`），贴在卡片里比同排 `TextBox`（`MinHeight=ControlHeightSm`）高且底色像补丁；受影响的 7 个按钮是压缩窗「插入占位符 / 存为预设 / 删除 / 帮助」与设置页三行「插入占位符」。重复则是两处都渲染同一个 `ComputeSingleArchiveName` 结果（示例行与文件名框），未启用模板时连「留空则按原规则命名」都和 watermark 一字不差。
  - **改动**（`src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml`）：行定义 6 → 5（`输出模式 / 输出路径 / 文件名 / 文件冲突策略 / 完成后行为`），删掉独立的「文件名模板」卡片，把「输出路径」上移一行；新卡片 `Grid.Row="2"` 自上而下是标题行（`Compress_FileNameSection` + 帮助按钮 `Classes="ToolbarIcon"`）、模板行（80px 标签列 `Compress_FileNameTemplate_RowLabel` + `FileNameTemplateBox` + 插入按钮在第 3 列）、预设行（`Margin="80,0,0,0"` 与上行对齐）、最终文件名行（`OutputFileName` + `OutputExtensionLabel`）、错误行（`TemplateError` + `IsTemplateErrorVisible`）。三个普通按钮去掉 `Classes="ToolbarButton"` 回归全局样式，帮助图标钮只留 `ToolbarIcon`；`Views/SettingsWindow.axaml` 三处同样去 class。
  - **VM 清理**（`ViewModels/CompressSettingsViewModel.cs`）：删 `TemplateExampleText` 与 `IsTemplateExampleError`、删已无引用的私有 `RenderTemplateForDisplay()`（`BuildTemplateContext` 保留，`ValidateTemplateNow` 仍在用），新增 `IsTemplateErrorVisible => IsTemplateActive && TemplateError != null`；`OnOutputModeChanged` 里重复的两条通知去重；三份 json 删 `Compress_FileNameTemplate_Inactive` / `_NoSource`，新增 `Compress_FileNameSection`（文件名 / File name / 檔案名）与 `Compress_FileNameTemplate_RowLabel`（模板 / Template / 範本）并在 `LocalizedStrings` 登记 ⇒ `-Task i18n` 回到 **1483** key。
  - **为什么这两行要挤进一张卡**：模板与最终文件名是「输入 → 输出」的因果对，分两张卡放时用户要在两处之间来回看；合成一张后左侧标签统一 80px、模板框结果与文件名框结果上下对齐，改模板能直接看到下面那行跟着变。
  - **验证**：avalonia Release `--no-incremental` 13.5s / 22.6s **0 警告**；`ui-tests` 45.8s 全绿、`tests` 11.1s 全绿；`-Task check` 0.5.7 六处 / 1483 key / 9 条守卫；`CompressSettingsViewModelTemplateTests` 里两处 `IsTemplateExampleError` 断言同步改为 `IsTemplateErrorVisible`。真机（`--compress %TEMP%\mz-ph\report.txt`，窗口 1096×899）：卡片标题「文件名」、内层「模板」「文件名」两行左对齐、按钮与输入框齐高。

**2026-11-12** — 修复：文件名模板三处交互缺陷（加源不重算 / 错误提示顶版 / 删除预设无效）
  - **背景**：用户报三个问题 —— ①压缩设置里添加新文件时 `{name:auto}` 不刷新（单文件应等于该文件名，加第二个源应变成父目录名）；②模板非法时提示文本单独一行出现，把下面内容顶下去，应该原位替换文件名框里的文字并变红；③删除预设的按钮无效。
  - **根因 1（加源不重算）**：`SelectedPaths.CollectionChanged` 只在 Manual 模式下调 `TryAutoFillOutputPath()`，而该函数开头就是 `if (!string.IsNullOrEmpty(OutputPath)) return;` —— 打开对话框时路径已填好，之后加文件全部早退，模板渲染根本没被触发。修法：集合变化后**无条件**重算一次（`TemplateError = ValidateTemplateNow(); RefreshTemplatedOutputFileName();`），`{name:auto}` 的语义本来就在 `CompressPathPlanner.ResolveAutoName` 里按源数决定（1 源 → null → 回退源主名；≥2 源 → 公共父目录名），只要重渲染结果自然就对。
  - **根因 2（提示顶版）**：错误提示是一行独立的 `TextBlock`，出现时给卡片加了一行。修法（XAML）：文件名框与错误提示**叠在同一格**（同一个 `Grid.Column="1"`，`IsVisible` 互斥），错误态换成红边框 `Border` + 红色 `TextBlock`，最小高度同为 `ControlHeightSm`，所以位置和高度都不变；文案改 `TextWrapping="NoWrap"` + `TextTrimming="CharacterEllipsis"`，完整文本挂 `ToolTip` —— 未知占位符那条会把 8 个可用 token 全列出来，一旦允许换行这一行仍会被撑高（第一版就是这样，真机截图才看出来）。另加 `IsFileNameRowVisible => IsFileNameSectionVisible || IsTemplateErrorVisible`：分别压缩模式下文件名行本来是隐藏的，不这样处理会把错误提示一起吞掉。
  - **根因 3（删除预设无效）**：`OnSelectedTemplatePresetChanged` 填完模板后立刻 `SelectedTemplatePreset = null`（当初是为了能重复选同一项），而 `DeleteTemplatePreset` 第一句就是 `if (SelectedTemplatePreset is null) return;` ⇒ 永远拿到 null。修法：保留选中态，改由 `OnFileNameTemplateChanged` 在「模板内容与选中预设不一致」时清空选中 —— 既保留了删除目标，也不会让下拉长期显示一个已不匹配的预设名。
  - **测试**：`CompressSettingsViewModelTemplateTests` 从 11 例增到 14 例，其中 `PresetSelection_FillsTemplateAndClearsSelection` 按新语义改名为 `PresetSelection_FillsTemplateAndKeepsSelection` 并断言 `Assert.Same`；新增 `EditingTemplateAwayFromPreset_ClearsSelection`、`DeletePreset_RemovesSelectedPresetFromSettings`（断言 settings 里真的没了）、`AddingSource_ReRendersNameAuto`（单源 `{name:auto}` = `alpha`，加第二个源后变成父目录名）。
  - **验证**：avalonia Release `--no-incremental` 21.8s / 13.1s **0 警告**；14 例模板用例全绿；`ui-tests` 46.0s 全绿、`tests` 11.1s 全绿；`-Task check` 0.5.7 六处 / 1483 key / 9 条守卫。真机（`--compress %TEMP%\mz-ph\report.txt`）：模板填 `{foo}` 时文件名框原位显示红框 + 红字「未知占位符 foo，可用：…」（单行省略，鼠标悬停看全文）、卡片高度不变；下拉选「日期」后模板变为 `{name}_{date}`、文件名变 `report_2026-11-12`、右侧预览树同步；点「删除」后 `settings.json` 里只剩「序号」、下拉同步。

**2026-11-12** — 功能：「插入占位符」下拉菜单（文件名模板）
  - **需求**：用户希望像常见软件那样，点一下弹出全部占位符的菜单，选一个就插到输入框光标处，不用手敲 `{name:auto}` 这种记不住的 token。
  - **纯函数层**：新建 `src/MantisZip.UI.Avalonia/Models/PlaceholderInsertion.cs`（`Insert(text, selectionStart, selectionEnd, token, out caretIndex)` 处理选区替换 / 反向选区交换 / 越界 clamp / 空文本；`ResolveInsertIndex(text, caretIndex)` 在光标无效时兜底到文本末尾）。
  - **控件**：新建 `src/MantisZip.UI.Avalonia/Controls/PlaceholderInsertButton.cs`（`Button` 子类，`TargetTextBox` 样式属性 + `MenuFlyout`；`OnAttachedToVisualTree` 里建 flyout，`OnClick` 里**先** `RebuildItems()` **再** `base.OnClick()`；菜单项按 `FileNameTemplate.Placeholders` 生成、文案 = token + 本地化说明；`OnPreviewPointerPressed` 走 Tunnel 抢在菜单弹出前记下光标/选区）。
  - **接线**：压缩对话框「文件名模板」输入框右侧、设置页「压缩 → 常规」三行模板输入框右侧各加一个按钮（设置页行定义 `150,*,Auto` → `150,*,Auto,Auto`，预设 `ComboBox` 移到第 3 列）。
  - **三个真缺陷（教训必留）**：
    - **派生 `Button` 必须重写 `StyleKeyOverride => typeof(Button)`**：不给时 Avalonia 按自身类型找 `ControlTheme`，找不到就**没有模板** —— 按钮既没有内边距也不可点击（实测 `Click` 完全不触发），外观还剩一个空框。
    - **菜单项必须在 `OnClick` 里、`base.OnClick()` 之前建好**：放 `MenuFlyout.Opening` 里太晚，弹层已按空 `Items` 测过尺寸，真机上弹出来是 **2×32 的空条**（`EnumWindows` 量到的窗口尺寸）。
    - **不要覆盖 `OnClick` 后再自己 `ShowAt`**：基类内建逻辑已会 `OpenFlyout`，再 `ShowAt` 一次会「开了又关」；也不要 `Dispatcher.Post` 延迟打开 —— 基类路径已避开 Popup 的光照判定。
  - **未聚焦时的插入点**：`TextBox` 从未获得焦点时 `CaretIndex` 恒为 0，照它插会插到最前面。`OnPreviewPointerPressed` 里先看 `textBox.IsFocused`，未聚焦就记 `-1` 交 `ResolveInsertIndex` 兜底到末尾。
  - **i18n**：三份 json 各 +10 key（`Compress_FileNameTemplate_Insert` / `_InsertTip` + 8 个 `_Token_*`）⇒ `-Task i18n` **1483** key；压缩对话框 2 个 key 走 `LocalizedStrings` 登记（规则 13），设置页 2 个走普通 VM 属性（`FileNameTemplateInsertText`/`...TipText`，在 `UpdateLocalizedTexts` 里通知）。
  - **验证**：`PlaceholderInsertionTests` 11 例 + `PlaceholderInsertButtonTests` 3 例（点按钮 → 弹层 8 项；有焦点时插到光标；未聚焦时追加到末尾）+ `SettingsWindowTemplateInsertTests` 3 例（设置页三行各有且仅有一个按钮、`TargetTextBox` 指向本行输入框；按钮在四列网格里落在第 2 列且整体在预设下拉左侧；按钮文案取自 `Compress_FileNameTemplate_Insert`）全绿；avalonia Release `--no-incremental` 0 警告；`ui-tests` 44.1s、`tests` 13.8s 全绿；`-Task check` 版本 0.5.7 六处 / 1483 key / 9 条守卫。真机：点「插入占位符」弹层 346×250 列出 8 项（`{name}` … `{seq:0000}`，各带中文说明），点 `{date}` 后输入框内容变为 `{date}` 且光标在其后。
  - **为什么设置页单独要一组无头测试**：四列网格的列号、`TargetTextBox="{Binding #<name>}"` 指向哪一行，这两类接线错误编译期完全看不出来（XAML 里写错列号只是显示错位，指向错行则用户会插到别的输入框），必须物化 XAML 才能断言。

**2026-11-11** — 右键菜单「用一次就消失」修复（issue #80，计划 `shell-menu-disappear`）
  - **现象与证据**：报告者启用动态菜单后右键压缩一次，菜单从此永久消失。回填 `DynamicMenuStatus=active`、`HKCU\Software\Classes\*\shell\MantisZip` 不存在（静态级联被删）、`...\shellex\ContextMenuHandlers\MantisZip` 仍在（COM 注册还在）；`lifecycle.log` 显示右键拉起 5 个实例并发跑启动逻辑（196–1206ms），`Init.ShellFirstRun` 翻转后降到 3–4.6ms。
  - **根因 1（假健康信号）**：旧 `ShellIntegration.CheckComStatus` 用 `Process.Modules` 枚举 Explorer 里有没有 `MantisZip.ShellExt.comhost.dll` 当「COM 可用」判据。Explorer 的加载顺序是 `LoadLibrary(comhost.dll)` → `DllGetClassObject`，**激活失败时 DLL 仍留在模块列表**，于是「注册成功但激活失败」被误判成可用 → 状态推进 `active` → `UninstallStaticMenus()` 把静态级联删掉，而 COM 又画不出菜单，两头空。
  - **根因 2（`active` 是终态）**：旧实现 `if (status != DynamicMenuStatus_Pending) return;`，进入 `active` 后永不复查；`DynamicMenuStatus_Fallback` 常量虽然定义了却从未被赋值，等于没有回退路径。用户升级/换版本后 comhost 与 DLL 版本不匹配也不会被发现。
  - **A 换判据（handler 自报心跳）**：`ContextMenuHandler.QueryContextMenu` 在**真正插入菜单项之后**（`itemsAdded > 0`）调新增的 `WriteRenderHeartbeat()`，向 `HKCU\Software\MantisZip\ContextMenu` 写 `LastRenderUtc`（ISO8601 UTC）+ `LastRenderExplorerPid`（handler 跑在 explorer.exe 内，`Environment.ProcessId` 即 Explorer PID）；写失败静默（不影响菜单显示）。
  - **B 状态机重写**：`ReadHeartbeatHealth()` 折算四档 —— `Fresh`（≤30 分钟且 PID 指向存活 Explorer）/ `Recent`（≤7 天）/ `Stale` / `Never`（无键、坏时间戳、异常一律算 Never，宁可回退级联）；`DecideComAction(status, health, probeExpired)` 是**纯函数决策表**：`pending`+Fresh→`PromoteToActive`（撤级联）、`pending`+试用期（`ComProbeStartUtc` 起 2 天）过期→`DemoteToFallback`、`pending`+其余→`EnsureCascade`、`active`+`Stale|Never`→`DemoteToFallback`+装回级联、`active`+`Fresh|Recent`→`None`、`fallback`→`EnsureCascade`、`disabled`/`not_installed`/未知→`None`。`EnsureCascade` 先 `IsCascadeInstalled()`（入口 + 子命令根两处都在位）判断，稳态下每次右键启动不再重写 ~60 个注册表键。
  - **C 出厂默认回静态级联**：`AppSettings.EnableDynamicMenu` 默认 `true`→**`false`**（注释说明理由）；设置页文案改「启用动态菜单（实验）」+ 新增三语 key `Settings_ContextMenu_EnableDynamicMenu_Hint` 作 ToolTip（失败自动回退、菜单不会消失）。`pending` 期间 COM 与级联**同时在位**（宁可短暂出现两个入口，也不让用户两头空），`ContextMenuHandler` 删掉「插一条禁用分隔线占位」的旧逻辑，只按 `pending`/`active` 出真菜单、其余状态返回 0。
  - **D 拆掉借道卸载 + 并发互斥 + 幂等写**：`Install()` 不再调 `Uninstall()`（后者会 `proc.Kill()` explorer.exe 再重启，设置页点「应用」就闪桌面），改为内部 `CleanupRegistrations()`（只删级联 + COM + 状态键，不重启不发通知）；新增 `RemoveMenus()` 给设置页「卸载右键菜单」用；`Uninstall()` 仅保留给 `--uninstall-shell`（Inno `[UninstallRun]` 需要释放 comhost.dll 句柄才能删文件）。`Install` / `Uninstall` / `RemoveMenus` / `CheckComStatus` 全部包进 `RunExclusive()`（命名互斥 `Local\MantisZip.ShellReg`，15s 超时，`AbandonedMutexException` 视为拿到），解决多选右键 5 实例并发「A 装级联、B 删级联」的交叉覆盖；`SetRegistryValue` / `SetRegistryDword` 改为幂等（值相同不写）。
  - **接线修正**：`SettingsWindowViewModel.InstallShell` / `ApplyShellChanges` 去掉 `Uninstall()` 调用（`Install()` 自带清理），`UninstallShell` 改调 `RemoveMenus()` —— 设置页任何操作都不再重启资源管理器。
  - **测试**：新增 `tests/MantisZip.Tests/ShellMenuStatusMachineTests.cs` —— 决策表 17 组 `[InlineData]`、`DecideComAction_ActiveIsNotTerminal`（钉死「active 必须能降级」）、时间窗口序关系、`DefaultSettings_DynamicMenuIsOff`（默认值回归钉子）；`ShellMenuHeartbeatTests` 走 `RegistryHost` 沙箱（`MantisZip\MenuStatusSandbox`）覆盖无键 / 坏时间戳 / 死 PID→`Recent` / 过期→`Stale` / 活 Explorer PID→`Fresh`（无 Explorer 会话时跳过）。⚠ 沙箱态下写注册表必须传**生产路径**，`RegistryHost` 会自动重定向（首次写错路径导致 3 例读不到值）。
  - **验证**：avalonia 构建 0 错误、`-Task test -Target tests` 1058 全绿（新增 20 例）、`-Task test -Target ui-tests` 全绿、`-Task check` / `-Task guards`（9 项）/ `-Task i18n` 全绿；随后合并 `alpha`（版本 0.5.7）解掉两处文档冲突，构建 / `tests` / `ui-tests` / `check`（0.5.7 六处一致）/ `guards` / `i18n`（1452 key）全部复跑仍全绿。
  - **发布说明**：`RELEASE_NOTES.md` 的 v0.5.7 加两条 —— 「修复」节的右键菜单消失（issue #80）+ 新增「变更」节的「动态右键菜单改为实验开关，默认关闭」（用户确认按两条写）。
  - **C 档结论（用户 2026-11-11 回填）**：`New-Object -ComObject MantisZip.ContextMenu` 无任何报错、返回 `System.__ComObject` ⇒ **激活成功**，「`DllGetClassObject` 失败」假设被推翻；重装后 `%LOCALAPPDATA%\MantisZip\ShellExt\log.txt` 显示 `QueryContextMenu` 正常插入 8 项、图标预加载成功。真实成因是**「模块已加载」≠「handler 被调用」**：升级前该日志文件根本不存在（handler 从未被实例化），但 Explorer 模块列表里已有 `comhost.dll` —— 11-03 升级时旧 comhost 模块仍挂在当时的 explorer.exe 进程里，磁盘文件被替换后该进程内不再调用 handler；旧代码把「模块在」当「能用」⇒ 判 `active` 并删掉级联。用户重装会走 `--uninstall-shell`（内含 explorer.exe 重启），进程一换、模块重载即恢复。**结论：无需再追激活失败根因，本计划的「换判据 + `active` 可回退」正是对症修法。**
  - **未修（登记 KI-018）**：`active` 状态下若 handler 再次静默失效，自愈要等下一次 MantisZip 启动 —— 菜单不出现时没有任何进程被拉起，缺少「常驻探针」这类成本不划算的手段。

**2026-11-11** — 功能：压缩文件名模板（v0.5.7 第二项）
  - **需求**：用户希望压缩包主名能按规则自动生成（例：`{name}_{date}`），解决「同日期同名的压缩包互相覆盖」；此前只有「保留/去掉源扩展名」一个开关，重名时靠手动改名。
  - **交付**：核心是新的 Core 纯函数 `src/MantisZip.Core/Utils/FileNameTemplate.cs`——tokenizer 支持 `{name}` / `{name:auto}` / `{ext}` / `{parent}` / `{date}` / `{datetime}` / `{seq}` / `{seq:0000}`（大小写不敏感、`{{`/`}}` 转义），并做三层校验（语法 → 渲染 → 结果）；结果层拦空结果、`Path.GetInvalidFileNameChars()` + 控制字符、结尾 `.` 或空格、Windows 保留设备名（`CON`/`PRN`/`AUX`/`NUL`/`COM1-9`/`LPT1-9`）与超长 200。附 `FileNameTemplatePreset`（命名预设）与 `PathCommonality`（`FindCommonParent`/`IsDriveRoot` 从 `App.CliCompress.cs` 下沉，避免第 4 份拷贝）。
  - **命名管线**：`CompressPathPlanner` 的 `ComputeArchiveName` / `ComputeOutputPath` / `PlanSeparate` 三个方法各加可选模板参数（默认 `null` = 旧行为逐字节不变），新增 `ComputeSingleArchiveName`（多源单包：`{name}` 取首源、`{name:auto}` 取公共父目录名、跨盘回退首源名）、`ResolveAutoName` 与 `GetFormatExtension`（`.tar.gz` 双段）。**渲染失败静默回退旧命名是刻意的**：预览树不能因为用户正在敲半截 `{na` 就崩或空，错误改由对话框示例行与确认时提示。
  - **执行侧透传**：`CompressRequest.FileNameTemplate` + `TemplateTimestamp`（批开始时取一次，跨午夜不半新半旧）；`GetOutputPaths` 与 `CompressSeparateAsync` 传 1-based 序号；`CompressSettings` record 末尾追加 `string? FileNameTemplate = null`（必须带默认值，否则 18 个位置参数的既有构造全炸）；`CompressSession.BuildRequest` 映射。
  - **预览透传**：`ResultPreviewService.AssembleCompressPreview` 加两个参数，Separate 走 `PlanSeparate`、Manual / Combined 走 `ComputeSingleArchiveName` 兜底 —— 保证「预览树里看到的就是最终输出名」。
  - **对话框**：`CompressSettingsWindow.axaml` 在「输出模式」与「输出目录」之间插入「文件名模板」分组（输入框 + `?` 帮助 + 预设 `ComboBox`/存为预设/删除 + 示例行 / 错误行），后续四个 `Grid.Row` 顺延；`CompressSettingsViewModel` 加 `FileNameTemplate` / `IsTemplateActive` / `IsOutputFileNameReadOnly`（手动与合并模式下自动只读并显示渲染结果）/ `TemplateExampleText` / `IsTemplateExampleError` / 预设增删命令，`ValidateForExecution` 新增第 ⑥ 步（模板非空时校验语法 + Separate 重名），帮助走 `HelpDialog` + `MarkdownHelpContent`（规则 17）。
  - **三档默认值**：`AppSettings` 加 `FileNameTemplateDialog/Quick/Separate` 三个字段 + `FileNameTemplatePresets` 列表 + `AddFileNameTemplatePreset`（同名覆盖、上限 20）/ `RemoveFileNameTemplatePreset`，并在 `AppSettingsJsonContext` 注册 `FileNameTemplatePreset`（源生成上下文，缺了列表反序列化会失败）；设置页「压缩 → 常规」新增三行（各带预设下拉，选中即填入）。
  - **CLI**：`--compress-quick` 改用 `ComputeSingleArchiveName`（模板为空时回退原手算）、`--compress-separate` 传模板与时间戳。
  - **踩坑与缺陷（教训必留）**：
    - `{seq:0000}` 的宽度**必须按位数本身**（`digits.Length`）；首版把 `0000` 当整数解析得到 0，直接判非法 —— 测试先行救回。
    - 模板渲染的是**主名**不是路径：`{parent}\{name}` 里的分隔符按非法字符拒绝（不猜用户想建子目录），已加用例固化该语义。
    - 真机发现 `TryAutoFillOutputPath()` 会先用「公共父目录名」写文件名、把模板结果盖掉 ⇒ 末尾补一次 `RefreshTemplatedOutputFileName()`；合并模式 `RefreshCombinedPath()` 完全忽略模板 ⇒ 抽出 `ResolveCombinedArchiveName` 并让两个调用点共用。
    - `{date}` / `{datetime}` 实现是 `yyyy-MM-dd` / `yyyy-MM-dd_HHmmss`，帮助 Markdown 原写 `20261111`，三份 json 各改 4 处对齐实现。
    - `Compress_FileNameTemplate_UnknownPlaceholder` / `_Duplicate` 走 `LocalizationManager.T(key, args)` → `string.Format`，文案里的 `{name}`/`{seq}` 会被当格式项抛 `FormatException`（catch 后回落原文，测试断言因此失败）⇒ 文案内示例改写成 `{{name}}`/`{{seq}}`。
    - 用 PowerShell 拼接 i18n key 块时，最后一行必须显式补逗号（漏了会让 `ConvertFrom-Json` 报 "unexpected character"）；含中文弯引号的长 Markdown 不要直接写进 PowerShell 命令（会被当引号边界，整条命令语法错）——改为先写临时文件再按锚点行拼接。
  - **验证**：新增 135 例测试（`FileNameTemplateTests` 76 / `CompressPathPlannerTemplateTests` 30 / `PathCommonalityTests` 18 / `CompressSettingsViewModelTemplateTests` 11）全绿；core 与 avalonia Release `--no-incremental` 0 警告；`tests` 10.6s、`ui-tests` 40.3～44.7s 全绿；`-Task i18n` 1473 key、`-Task check` 9 条守卫全绿。真机：`--compress-quick` + `{name}_{date}` → `report_2026-11-11.zip`；`--compress-separate` + `{name}_{seq:0000}` → `report_0001.zip` / `notes_0002.zip`；对话框截图确认分组布局与只读文件名。
**2026-11-11** — 计划调整：`filename-template` 升入 v0.5.7，Office 预览切片 3 后移 v0.5.10
  - **背景**：v0.5.7 原定「冲突策略（已完成）+ KI-012（已完成）+ Office 预览切片 3（5-7h）」，用户要求把 Office 切片 3 推后，改为先做**压缩文件名模板**。
  - **归属裁决（用户拍板）**：文件名模板**并入 v0.5.7 作为第二项**（不单开阶段，版本号保持 0.5.7，做完即可发版）；Office 切片 3 **并进 v0.5.10 新功能与债务**（与卡片元数据、AXAML 编译绑定同属预览/质量提升类，不挤占 v0.5.8 拖拽收尾的窗口）。
  - **`docs/PLAN.md` 改动**：v0.5.7 标题改为「数据安全收尾与压缩文件名模板（约 20-26h）」；表格里 Office 行换成文件名模板行（8-10h）；验收口径去掉「Office 三族预览不再先落盘」、补文件名模板四条（留空逐字节一致 / `{name}_{date}` 三源分别产出 / 只读框 = 预览 = 最终名 / `{foo}` 确认时拦截）；`最后更新` → 2026-11-11；v0.5.10 表首行插入 Office 行（注明 11-11 从 v0.5.7 后移）；v0.5.10 尾部缓冲从 3 项减为 2 项（文件名模板已升档）；`## 进行中` 5 条 → 6 条并加本计划行；依赖链补 `filename-template ── 命名收敛在 CompressPathPlanner ──▶ 预览树 / 三入口 / CLI 共用同一渲染结果`。
  - **计划文件**：`.omo/plans/未开始/filename-template.md` → `git mv` 到 `进行中/`；头部状态改「🚧 进行中（2026-11-11 开工，v0.5.7 第二项）」、目标版本改「v0.5.7（2026-11-11 由 v0.5.10 尾部缓冲移入）」。本文档 `:73` 的旧路径引用同步改 `进行中/`。
  - **验证**：三份文档 `bom=False` / `loneLF=0` / `loneCR=0`；`-Task check` exit 0（版本 0.5.7 六处一致、三语 1451 key、9 条守卫全绿）；纯文档调整，未构建 / 未跑测试。
**2026-11-10** — 合并：`plans` → `alpha`（唯一根目录计划与原型回流；冲突解法与前次 beta→plans 同规）
  - **方式**：`git merge plans`；产品代码零改动，只带入 `.omo/plans/未开始/{compress-extract-root-mode,nested-archive-extract}.md`、`docs/prototypes/compress-extract-root-mode.html` 与 `docs/PLAN.md` 两行；冲突只在 `docs/PROGRESS.md` 与本文档两处。
  - **冲突根因（均为「同一内容在两侧位置不同」的搬运冲突）**：两侧各自合过 beta，11-04「冲突时: 实时策略」条目内容逐字相同但排序位置不同（alpha 放在 11-04 段首、plans 放在段尾）；plans 侧另有 11-10（唯一根目录计划）、11-09（beta→plans 合并）、11-05（嵌套解压计划）三条 alpha 没有的新记录。
  - **解法**：新记录全留（11-10 / 11-09 / 11-05）；重复的 11-04 条目只留 alpha 位置的一份，删掉 plans 侧重复块。`PROGRESS.md` 解完与 alpha 原样一致（不产生里程碑变更）。
  - **验证**：无冲突标记残留；`-Task check` 通过（版本 0.5.7 六处一致、三语 1451 key、9 条守卫全绿；纯文档合并，未构建/未跑测试）。

**2026-11-10** — 计划：唯一根目录处理立计划 + HTML 原型（GitHub issue #35）
  - **issue 梳理**：报告人吐槽的「选择器 Ctrl+A 后还要点添加所选」一线已由 2026-11-03 `checkbox-mode-consistency`（36da1ca）解决（Ctrl+A 全选后点组内任一行复选框整组打勾、右键「勾选所有可见项」），issue 回复闭环由 maintainer 自行处理；残留的是「唯一根目录」功能本体。
  - **计划落地**：`.omo/plans/未开始/compress-extract-root-mode.md`（10–16h，B 档），用户逐项定稿 7 条决策：压缩设置窗三态选项（原样 / 去目录本身[仅单目录源，否则置灰] / 套唯一根目录[Separate 置灰，根名输入框默认包文件名可改]）+ 解压设置窗「去掉压缩包顶层目录」开关（无唯一根置灰、判定复用智能解压、策略挂 `ExtractPathResolver` 单一事实源）；默认值与其它压缩/解压设置一致——设置窗载入默认不回写、设置窗口改默认；先结构调整后 Filter/Plan 白名单的叠序硬约束；首版仅 GUI（CLI 后补）。`docs/PLAN.md` B 档表同步加行。
  - **原型**：`docs/prototypes/compress-extract-root-mode.html`——控制台（源场景 / 输出模式 / 示例包 / 保留完整路径开关）+ 压缩解压两窗口 mock（三态组 + 根名字段 + 两条置灰门 + 包内/目标目录实时预览树）+ 主设置窗口默认值落点 mock + 决策对照表；headless 浏览器跑通全部场景（置灰门、散装自动回关、包名联动根名、三态预览计算）无 JS 报错。

**2026-11-13** — 计划：输入控件可编辑态视觉区分（issue #86）
  - **新计划**：`.omo/plans/未开始/input-control-surface.md`（6-9h 主体 + 2-4h 守卫与死代码清理），已按规则 1 登记进 `docs/PLAN.md`（A 档「阶段（待定版本号）」小节，排在 v0.5.8 之前）。产品代码落 `alpha`。
  - **实测推翻 issue 措辞**：issue 说「颜色接近」，本机像素实测是**五态同一值**——TextBox 可编辑 / 禁用 / 只读 / 悬停 / 焦点在浅色全为 `#F5F5F5`、深色全为 `#1E1E1E`，NumericUpDown 同样。故验收口径按「四态须一眼可辨」定，而非「拉开一点色差」。
  - **根因（视觉树 + 像素双证）**：`src/MantisZip.UI.Avalonia/App.axaml:353` 的全局 `Style Selector="ScrollViewer"` 把 `Background` 设成 `ThemeWindowBgBrush`，命中 TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox 模板内部的 `ScrollViewer#PART_ScrollViewer`，涂在真正画底色的 `Border#PART_BorderElement` 之上；Fluent 的 `TextControlBackgroundDisabled` 又涂在更内层的无名 `Border`，同样被盖住。连带后果：`App.axaml:67-70` 那条本意给输入框设底色的样式**从上线起就没生效过**。
  - **修法（配方逐项实测）**：一条 `TextBox /template/ ScrollViewer { Background=Transparent }` 同时修好五类输入控件（含 `PasswordChar` 密码框）；新增 4 个主题键 `ThemeInputBgBrush` / `ThemeInputBorderBrush` / `ThemeInputHoverBgBrush` / `ThemeInputDisabledBgBrush`；浅色阶梯整体压暗一档（窗 `#F5F5F5→#EFEFEF`、头 `#F0F0F0→#EAEAEA`、卡 `#FFFFFF→#F7F7F7`），使「输入 vs 卡片」由 1.00 提到 1.07、输入边框对比度达 WCAG 1.4.11 的 3:1（`#8C8C8C` vs `#F7F7F7` = 3.14）。深色阶梯**不动**（现状 1.13 / 3.57 已达标，只把输入底 `#2A2A2A→#2E2E2E`）。
  - **三条被实测否掉的弯路**（记入计划 §2.4 以免重走）：删全局 ScrollViewer 样式不可行（37 处容器靠它上色）；逐控件设 `Background` 对 TextBox / NumericUpDown **完全无效**（模板不读该属性）；`:readonly` 伪类在 Avalonia 12 **不设置**（`Classes` 为空数组），故内联只读框只能显式挂新增的 `Classes="flush"`（已定位 9 处）。
  - **CI 边界（实测）**：测试工程的 `TestAppBuilder` 用 `AppBuilder.Configure<Application>()`，加载不到产品 `App.axaml` 的 `Styles`（`AvaloniaXamlLoader.Load(App.axaml)` 返回 `Styles.Count = 0`；`new App()` + `Load(instance)` 抛 `XamlLoadException: No precompiled XAML`）⇒ **像素断言进不了 CI**，改为「主题字典契约测试」（可直接 `AvaloniaXamlLoader.Load` 两份主题，138 键，`TryGetResource` 可读）+ 静态守卫 `inputbg`，像素核对走探针手跑留档。
  - **存量债**：全仓给输入控件显式设 `Background` 共 62 处（TextBox 37 / ComboBox 17 / NumericUpDown 7 / AutoCompleteBox 1）；其中 TextBox 与 NumericUpDown 的 44 处是上面那条实测结论下的**死代码**，守卫上线前须先删或进豁免表。
  - **关联**：`ThemeSurfaceBgBrush` 200 处引用、`ThemeWindowBgBrush` 104 处、`ThemeHeaderBgBrush` 23 处——改这三个键即全应用一起变，正是 issue 要的「一处修改」。硬编码白 27 处中唯一会被压梯伤到的是 `Views/PreviewPanel.axaml:589` 的 PPTX 幻灯片画布，**保持纯白不动**（纸面语义）。

**2026-11-09** — 合并：`beta` → `plans`（v0.5.6 显示层改进与除错工作回流）
  - **方式**：`git merge beta`；冲突 3 个文件且全为文档（`RELEASE_NOTES.md` / `docs/PROGRESS.md` / `docs/progress-avalonia-detail.md`），产品代码与三份 `strings.*.json` 自动合并、无冲突。
  - **冲突解法**：三处都按「两侧全留 + 按日期重排」处理 —— 里程碑与历史设计方案索引各保留 beta 的 11-08 / 11-07 / 11-05 / 11-04 行与本分支的 11-04 冲突时策略行（同日条目把 v0.5.7 那条排在 v0.5.6 之后）；详细记录把「嵌套解压计划」（11-05）与「冲突时: 实时策略」（11-04）分别插回对应日期段；`RELEASE_NOTES.md` 的「压缩设置窗的预览树显示实时计数」取 beta 版措辞（多出「树一边扫描一边长出条目」半句，与本分支代码行为一致）。
  - **验证**：无冲突标记残留；`-Task check` 通过 —— 版本 0.5.7 六处一致、三语 1451 key 一致、9 条守卫全绿（未构建、未跑测试，纯合并文档解冲突）。

**2026-11-08** — 压缩默认配置随出厂固化（默认等级 5 + 自适应压缩默认开启）
  - **默认值**：`DefaultLevel` 本来就是 `5`（用户真机也是 5），本次补断言钉住、不改代码；`AdaptiveCompression` 默认 `false`→**`true`**。配套默认规则集 `GetDefaultAdaptiveOverrides()`（图片/视频/音频/压缩包/字体/文档六类 → Store）已由 `CreateWithDefaults` / `ApplyMigrations` 填充，开启后即按规则跳过已压缩格式，不依赖用户先配规则。
  - **按用户意见不固化**：`Theme`（本机 `System`→`Dark` 非故意改动，不改出厂默认）、`ParallelExtractDegree`（保持 `Environment.ProcessorCount` 自适应，本机 20 核、临时值 16 不写死）。
  - **回归钉子**：`FactoryDefaultsTests` 增加 `DefaultLevel == 5` 与 `AdaptiveCompression == true` 两条断言。
  - **验证**：先补断言看 1 例变红（`AdaptiveCompression` 仍为 false）→ 改默认值转绿；avalonia 构建 0 错误、`ui-tests` 全绿、`-Task check` / `guards`（9 项）全绿。

**2026-11-08** — 进度窗口「信息量 = 完整」随出厂默认固化（同日默认值固化的追加项）
  - **默认值**：`AppSettings.ProgressInfoDensity` `"medium"`→`"full"`（用户把进度窗口信息量调到完整后要求一并固化）。同步三处「默认」语义：`ProgressDisplayModeParser.ParseDensity` 未知/空值回退由 Medium 改 Full、`ProgressViewModel._infoDensity` 初值改 Full，以及 `ProgressWindow` 构造/`ApplyInfoDensity` 两处注释。
  - **顺带修掉一个隐性坑**：`ToSetting` 原先靠 `_ => "medium"` 兜住 Medium 分支，回退档改成 Full 后 `ParseDensity("medium")` 会落进回退档 → 往返测试当场变红；改为显式 `ProgressInfoDensity.Medium => "medium"` + `_ => "full"`，两侧 switch 对称。
  - **回归钉子**：`FactoryDefaultsTests` 增加 `"full"` 断言；`ProgressDisplayModeParserTests` 两个用例改名改期望（`AppSettings_DisplayPreferenceDefaults_AreDetailedAndFull` / `ParseDensity_UnknownOrNull_FallsBackToFull`）；`ProgressViewModelTests.InfoDensity_ChangesVisibleDetailLevel` 初值断言改 Full，并把三档设置顺序重排为 Full→Minimal→Medium，保持「三种组合互不相同」的原意。
  - **验证**：avalonia 构建 0 错误、`ui-tests` 全绿、`-Task check` / `guards`（9 项）/ `i18n`（1448 key）全绿。先写测试并确认 6 例变红（默认值/回退/VM 初值），再改实现转绿。

**2026-11-08** — 出厂默认设置按用户真机配置固化（用户要求「把默认设置改成我刚刚这些」）
  - **背景**：用户在日常使用中把设置调成了自己习惯的一套，希望新装用户也拿到这套默认值。做法是逐项比对本机 `settings.json` / `window.json` / `layout.json` / `metadata-panel.json` 与代码默认值，只把**用户可改的默认值**固化，运行期状态（窗口位置、上次更新检查时间、选择器上次停留标签、收藏/最近、自适应规则迁移版本号）一律不动。
  - **`settings.json` 7 项**（`Models/AppSettings.cs`）：`AutoCloseDelaySeconds` 3→5、`TextPreviewFontSize` 13→18、`MaxPreviewFileSize` 15→20MB、`FontPreviewFontSize` 12→24、`ThumbnailShowBorder` false→true、`ThumbnailUseTransparency` true→false、`ThumbnailBackdropColor` `#FFFFFF`→`#7C818A`；同步 `PreviewService.MaxPreviewFileSize` 静态默认与 `SettingsWindowViewModel` 的字段初值（避免「设置窗默认」与「首次运行默认」两套值），并更新相关注释（含 `MainWindowViewModel.Preview.cs` 的 15MB 说明、`docs/KNOWN_ISSUES.md` KI-007 的 20MB 表述）。`ParallelExtractDegree` **保持 `Environment.ProcessorCount`**（用户本机 20 核、手动压到 16，写死会压低高核机器的默认值；用户确认）。
  - **主窗口/列表布局**（`Controls/ArchiveContentView.axaml`）：三栏 `ColumnDefinitions` 由 `1*,5,2.5*,5,3*` 改为 `275*,5,769*,5,727*` —— 用户 `layout.json` 记录的是 1781 宽窗口下的像素值（树 275 / 列表 769 / 预览 727），折算成同比例星号权重后换任何窗口尺寸都等比缩放，不写死像素；详情列默认宽 名称 250→374、大小 80→116、压缩后大小 70→113、压缩率 70→73、修改日期 100→149；「压缩后大小」列加 `IsVisible="False"` 默认隐藏（列头右键菜单 `ColumnHeaderContextMenu_Opening` 遍历**全部**列，含隐藏列，故可随时打开）。窗口初始尺寸按用户决定**保持 1200×800**（1781×976 会在 1366×768 小屏上超出屏幕），窗口位置不写死（依赖显示器）。
  - **默认排序 = 名称升序**（`Views/MainWindow.axaml.cs` + `Models/WindowStateManager.cs`）：原实现无排序（= 压缩包原始顺序）。`WindowStateManager.Load` 新增 `out bool hadSnapshot`——首次运行（无 `window.json`）时 `_lastSortMemberPath = "Name"`；已有快照但 `SortColumnPath` 为空表示用户点列头第三下**主动清除排序**，必须保持不排序（两者输出都是 null，只看 `sortColumnPath` 会把「清除排序」误判成「首次运行」）。
  - **元数据面板默认模板**（`Services/MetadataSettingsManager.cs` + `Resources/Defaults/metadata-panel.json`）：用户配置与代码生成的默认值差别实质（`FieldLayoutMode=horizontal`、多类型字段 `contentTop`、自定义 Order/Row），无法用几行代码表达 ⇒ 把当前 `metadata-panel.json` 固化为**内置模板**：csproj 用 `EmbeddedResource` + 固定 `LogicalName`（不依赖 Avalonia 资源系统，纯 JSON 反序列化路径也能取到；同时从 `AvaloniaResource Resources\**` 通配里 `Remove` 掉，避免重复嵌入），`MetadataSettingsManager.CreateDefault()` 读模板后仍跑 `InitializeDefaultConfig` 补齐注册表新增字段；文件缺失/反序列化失败时才回落模板，已有用户配置完全不受影响。
  - **回归钉子**（`FactoryDefaultsTests` 3 例）：7 项默认值逐一断言、`ParallelExtractDegree` 仍等于 `Environment.ProcessorCount`、`MetadataSettingsManager.CreateDefault()` 必须读出模板特征（`horizontal` + `pe/ProductName` 在 `contentTop`/Row=1），防止后续有人按旧印象改回历史默认值。
  - **验证**：avalonia Debug 0 错误 + Release `--no-incremental` 0 错误、`ui-tests` 825 全绿（822→825）、`tests` 全绿、`-Task check` / `guards`（9 项）/ `i18n` 全绿。全量 `ui-tests` 与 `tests` 首轮各出现 1 例 cleanup/加密条目 flake（单独复跑即过、与本轮改动无关），复跑全绿。

**2026-11-07** — 缩略图卡片格式角标 + 信息行数据条 + 假列头（行显隐右键菜单与列排序）落地（计划 `thumbnail-card-badge-and-row-bars`，v0.5.6 缩略图显示层改进，T1–T5 全部完成）
  - **T1 格式角标**（`04438adf`）：`ThumbnailContentCard` 三态卡模板 Panel 内追加 chip 层（右上角、`ThemeSurfaceBgBrush` + `Opacity=0.9`），绑定既有 `HasThumbnailContent` / `IconSource`——仅缩略图/文字卡态显示，兜底图标态与目录条目天然不显示；`Margin="0,0,2,2"` 为 chip 定位常量（注释注明豁免间距资源体系原因）。
  - **T2 设置持久化与资源注入**（`d17e2842`）：`AppSettings` 新增 8 个 bool（Tile 默认 大小+日期、Content 四行全开）+ `CardRowKind` 枚举；`App.ApplyThumbnailStyle` 启动时内联注入 8 个行可见性资源（settings 已在手不二次读盘），新增 `App.RefreshThumbnailRowResources()` 独立刷新入口（**不触发** `ThumbnailStyleChanged`——行显隐与解码无关，避免整包缩略图重解码）；VM 侧 `ToggleTileRow` / `ToggleContentRow` 单参命令（CommunityToolkit 不生成多参命令，计划里 `ToggleCardRow(bool, CardRowKind)` 签名实现时修正）+ `ToggleCardRowCore` 双写（启动内存副本 + `SaveSetting` 合并落盘）+ `GetCardRowValue` / `ApplyCardRow` internal 纯静态映射（零反射，可测）。
  - **T3 假列头 + 列排序**（`beea0d04`）：Tile / Content 滚动区外包 Grid（Row="Auto,*"），假列头 Border（`ThemeHeaderBgBrush` 底 + 下边框、右键菜单挂整条 Border）+ 5 单元（恒显「名称」+ 四信息行单元，Tile 单元宽 = `ThumbnailTileCellWidth`、Content 用定宽标签列，`IsVisible` 绑同一行资源 ⇒ 隐藏行连列头一起消失）；菜单 Opening 动态构建（仿 Details 列头菜单，新建固定清单映射类 `CardRowCatalog`：TitleKey / IconKey / ResourceKey 全复用既有 key，i18n 零新增）；左键排序经 `CardHeaderSortRequested` 事件转 `MainWindow.OnCardHeaderSortTapped` 三态循环（新列升序 → 同列降序 → 恢复原序），与 Details 共用窗口级 `_lastSortMemberPath` / `_lastSortDescending`，`ApplyCurrentSort` 复用（压缩率走 `RatioSort`），零新增排序实现与持久化；`UpdateSortArrows` 内同步 `_archiveContent?.UpdateCardSortArrows`（两模式共 10 个箭头），内容区创建后即对齐 window.json 恢复的排序状态。
  - **T4 信息行数据条底纹**（`e465ae70`）：Tile 名称行下插 4 条迷你行（大小/压缩后/压缩率/日期），Content 四元数据行从水平 StackPanel 改为「定宽标签列 + 数据条 + 文字」Grid；条结构复用 Details 列 CellTemplate 同款（文件/目录双 Rectangle 按 `UseDirProgressColor` 切换 + `RatioToWidthConverter` 宽度 + 文字覆盖），画刷 / 比例 / 数据条开关全走既有资源 ⇒ `ShowProgressBars` 关闭即整体消失、零额外接线；模型新属性 `ArchiveItemModel.LastModifiedShortDisplay`（yyyy-MM-dd 截片，注释钉住对 `LastModifiedDisplay` 格式前缀的依赖）。
  - **前置 spike 结论**：Avalonia 12 `ColumnDefinition.SharedSizeGroup` **不跨 Grid 共享列宽**（实测同容器两 Grid 长标签 51px vs 短标签 27px），`GridSharedSizeGroupSpikeTests` 钉住现状防未来升级行为变化；Content 标签列对齐走计划兜底方案定宽常量 `ContentRowLabelColumnWidth=76px`（假列头单元与元数据行同键）。
  - **测试**：新增 14 用例（`CardRowSettingsTests` 7 / `CardRowCatalogTests` 5 / `LastModifiedShortDisplayTests` 2 / spike 对照 1…）；`SaveSetting` 会写本机 settings.json，相关用例采用「快照 → 切两次还原 → finally 兜底还原」模式防污染，**后续同类测试沿用此模式**。
  - **验证**：avalonia Debug 0 错误 + Release `--no-incremental` 终验 0 错误、`ui-tests` 811 全绿（795→811）、`tests` 全绿、`-Task check` / `guards`（9 项含 settingswiring）/ `i18n`（1448 key，0 新增）全绿；提交序列 `8b175d89`(docs) → `04438adf` → `d17e2842` → `beea0d04` → `e465ae70` → `f0d62063`(test)。
  - **同日崩溃修复**（fix `87f77f6d`，用户真机发现）：打开压缩包切「内容」模式即崩、带 Content 布局状态再开包即崩（lifecycle.log 三条 `DOMAIN EXCEPTION terminating=True InvalidCastException: Unable to cast 'System.Double' to 'Avalonia.Controls.GridLength'`，栈在 `Grid.MeasureCell` / `DynamicResourceExpression.ActualThemeVariantChanged` 重求值）。**根因**：T4 元数据行把 `ColumnDefinition.Width="{DynamicResource ContentRowLabelColumnWidth}"` 绑到 `sys:Double` 资源——`ColumnDefinition.Width` 是 GridLength 类型，行挂树（`ContentPresenter.ApplyTemplate` → `SetInheritanceParent` → 主题变体继承传播）时同一绑定重推值，属性系统里 double 强转 GridLength 抛异常、渲染线程终止、整进程退出；构建/编译期无任何报警（DynamicResource 延迟求值 + 属性系统深处的 cast），测试也全绿（headless 项模板不物化，路径未踩到）。**修法**：4 处 `<ColumnDefinition Width="76">` 字面常量（与 double 资源值双向注释钉同步）——与规则 5「double/Thickness 不互认」同理，GridLength 是第三组不互认类型；资源本体保留供假列头 Border.Width（Double 型）继续用。**回归钉子**（`ContentLayoutRenderTests` 2 例）：①真实 XAML 路径渲染——从真实 view 取 Content 布局 ItemTemplate 物化、宿主窗口逐键拷贝 view 级资源（ResourceDictionary 不可多 owner）、泵布局 + 翻转主题变体触发同一继承传播，修复前满幅复现同栈崩溃，修复后完整布局无异常（headless 里 ItemsControl 项不自动物化，走 MainArchiveContentLazyLoadTests 的「直接构建物化」惯例）；②全仓 `.axaml` 源码守卫——RowDefinition/ColumnDefinition 的 Width/Height 禁绑 DynamicResource（正则须限定单行 `[^>\r\n]`，曾误跨行命中）。**验证**：修复前红灯=同栈 InvalidCastException；修复后 ui-tests 813 全绿（811→813）、guards 9 项/check/Release `--no-incremental` 0 错误全绿。**教训**：headless 测试不物化列表项模板 ⇒ XAML 里新类型组合（GridLength×DynamicResource）零门禁，容易静默上线；后续同类绑定新增时先看本守卫。
  - **同日菜单判别修复**（fix `35015329`，用户真机发现）：Tile 列头右键开关行显隐**无效**、改变的是 Content 模式的行。**根因**：T3 判别式 `menu.PlacementTarget is Border { Tag: "TileRowHeader" }` 依赖 WPF 的「Control.ContextMenu 打开时自动回填 PlacementTarget」语义；Avalonia 该属性打开时**不自动回填**（恒 null）⇒ `isTile` 恒 false ⇒ Tile/Content 两个菜单全走 `ToggleContentRowCommand`。**修法**：XAML 给 Tile/Content 两个 `ContextMenu` 分别挂 `Tag="Tile"` / `Tag="Content"`（菜单自带标识，不依赖宿主回填），handler 判别改 `var isTile = menu.Tag as string == "Tile"`；`ContentRowHeaderBorder` 顺带补 `x:Name`（测试定位用）。**回归钉子**：`CardRowHeaderMenuTests` 2 例——headless 里 `ContextMenu.Open` 不触发 XAML 注册的 Opening（实测），以「真实菜单对象 + 反射直调 `CardRowHeaderContextMenu_Opening`」复现生产输入（PlacementTarget=null），红灯形态与真机报告一致（Tile 例失败：Tile 字段不动、Content 被翻转；Content 例碰巧通过），修复后双向全绿；AppSettings 8 字段快照净零落盘（惯例同 CardRowSettingsTests）。**验证**：ui-tests 815 全绿（813→815）、guards 9 项 / check / i18n / Release `--no-incremental` 0 错误全绿。**教训**：MenuItem.InputGesture 之外又一根深蒂固的 WPF 语义——PlacementTarget 自动回填；Avalonia 的判别要用**元素自身携带的标识**（Tag / Classes），不要赌运行时回填。
  - **同日缩略图大小上限提升**（用户真机反馈：>10MB 左右的 JPG 不产生缩略图）：**根因** = 设计性上限非缺陷——`ThumbnailService.MaxThumbnailEntrySize` 原为 8MB（8,388,608 字节，用户口径的「10MB 左右」全部超限），`RunBatchAsync` 对 `kind == Image && item.Size > 上限` 的条目**直接 `continue` 跳过**（原意：图像条目要整份解压到字节缓冲，`SKBitmap.Decode` 还会物化全分辨率位图，并发 4 是内存风险）。**实证**：18MB 噪声 JPG 截断到 8MB 交给 SkiaSharp 解码**能成功**（返回部分像素，`IncompleteInput`），所以瓶颈是「超限跳过」策略而非解码失败。**修法**：①上限 8MB → **32MB**（并发 4 ⇒ 字节缓冲最坏 128MB 瞬时；覆盖绝大多数相机照片）；②`DecodeImage` 位图分支改 `SKCodec.Create` + `GetScaledDimensions` + `GetPixels` **降采样解码**——大图直接解到接近目标尺寸的小位图，不再物化全分辨率位图（旧路径 4200×3200 单张 ≈54MB × 并发 4 才是真正风险）；解码尺寸选取要防「档位回退」：Skia 缩放档位离散，300px 源请求 128 只给 113（会让缩略图比以前小），故若档位结果低于目标尺寸就请求上一档（`scale * 2`）再画布缩到目标；`IncompleteInput` 视为可用（大小上限截断的条目也能出图）；`SVG`/`ICO` 分支不变。**回归钉子**（`ThumbnailTests` +2）：①端到端——压缩包内 10MB+ 噪声 JPG 必须产出 `ThumbnailSource`（修复前红灯：60s 轮询超时仍为 null）；②`DecodeImage_DownscalesLargeJpegToRequestedSize`——1600×1200 JPEG 解码后最长边 == 128（`DecodeImage` 改 `internal` 测试钩子，经 InternalsVisibleTo）。**验证**：ui-tests 817 全绿、`tests` 全绿、guards 9 项 / check / i18n / Release `--no-incremental` 0 错误全绿。**留白**：7z 固实包大图仍按原设计跳过（读一条 = 整包解压）；PNG 等格式 Skia 不支持缩放解码，仍按原尺寸解码（上限 32MB 内的极端大尺寸 PNG 位图内存未额外收敛）。
  - **同日追加大尺寸内存守卫（`MaxDecodePixels = 50MP`）**：逐格式实测 SkiaSharp 4.152 的能力差异——**JPEG/WebP 支持降采样档位**（2000×1500 → 250×188 / 128×96），**PNG/BMP 忽略缩放请求**（GetScaledDimensions 返回原尺寸，仍整幅解码）；且截断数据的 `GetPixels` 结果：JPEG/PNG/BMP = `IncompleteInput`（可用）、WebP = `InvalidInput`（不可用，但 >32MB 条目本就被跳过，实际影响仅「大小未知」条目）。因此 PNG/BMP 在 32MB 字节上限内仍可能解出巨幅位图（纯色 7200×7100 PNG 压缩后 <1MB，解码 ≈200MB；并发 4 ⇒ OOM）。**修法**：`DecodeImage` 在分配位图前按**解码尺寸**（不是源尺寸）判 `width * height > MaxDecodePixels(50MP)` → 返回 null 不出图——JPEG/WebP 降采样后解码尺寸远低于阈值，**不受影响**（专项用例：7200×7100 JPEG 仍正常输出 128px）。**回归钉子**（`ThumbnailTests` +2）：①51MP 纯色 PNG（<1MB）→ `DecodeImage` 返回 null（修复前会解出 128×126 图，红灯实证）；②7200px JPEG 仍出 128px 图（证明守卫按解码尺寸判定、不误伤可降采样格式）。**另实测**：TGA/AVIF 在 SkiaSharp 4.152 `SKCodec.Create` 返回 null（任何大小都无缩略图；`PreviewService` 注释「AVIF 当前解码器不支持」一致），属既有现状、本次不动。**验证**：ui-tests 819 全绿、`tests` 全绿、guards 9 项 / check / i18n / Release `--no-incremental` 全绿。
  - **同日数据条溢出修复**（用户真机反馈：缩略图下方信息行的数据条在 100% 时超出卡片边框）：**根因** = 数据条宽度基准取错了容器——`RatioToWidthConverter(比例, ContentPresenter.Bounds.Width)` 里 `ContentPresenter` 是列表项格子：Tile 布局格子宽 = `ThumbnailTileCellWidth`（缩略图 +16 = 144），而卡片边框 `ThumbnailTileItemWidth`（缩略图 +8 = 136）、卡片内宽仅 128 ⇒ 100% 的条 144px 比卡片宽 8px；Content 布局格子宽 = 整行（含左侧缩略图卡），而条画在右侧元数据栏（≈448）里 ⇒ 100% 的条 600px 伸出 152px。Details 表格用同一基准但单元格宽即条宽，无此问题。**修法**：Tile 6 处 + Content 6 处数据条改绑 `AncestorType=Grid`（所在行 Grid 自身 `Bounds.Width`），Details 6 处不动；两处布局的注释钉住「基准必须是行 Grid，不是 ContentPresenter」及回归用例名。**回归钉子**（`CardRowDataBarLayoutTests` 2 例）：headless 里 ItemsControl 项不物化 ⇒ 取真实 view 的 ItemTemplate 放入**手工 ContentPresenter**（宽度 = 旧实现会取到的容器宽），补齐 App 运行时注入的布局资源后真实 Measure/Arrange；断言每根数据条宽度 ≤ 最近祖先 Grid 宽度。反向验证：临时回退 XAML 后两例都红（Tile `条宽 144 > 行宽 128`、Content `600 > 448`），恢复后全绿。**验证**：ui-tests 821 全绿、guards 9 项 / check、Release `--no-incremental` 0 错误全绿。
  - **11-08 内容行左右错位修复**（用户真机反馈：Content 行缩略图右侧的「名称 + 元数据」块比缩略图低一块）：**根因** = 竖直对齐不一致——左侧缩略图 `VerticalAlignment="Top"`，右侧信息 StackPanel `VerticalAlignment="Center"`；行高由较高的缩略图（128px 级）决定，信息块约 107px，居中后顶边下沉约 10px（隐藏部分行后信息块更矮、偏移更大）。**修法**：右侧改 `VerticalAlignment="Top"`，同时去掉 `Margin="{DynamicResource SpacingSmThk}"` 的竖直分量（保留会让顶边仍差 8px），水平间距改由 Grid 的 `ColumnSpacing="{DynamicResource SpacingSm}"` 提供（紧凑度资源，规则 5）。**回归钉子**：`CardRowContentAlignmentTests`（真实 Content 行 ItemTemplate + 手工 ContentPresenter，`VerticalAlignment=Top` 让行高按内容决定——否则 presenter 撑满宿主高度会把偏移放大成半行高、失真；断言缩略图与信息块 `TranslatePoint` 顶边差 ≤1px）。反向验证：修复前实测 `缩略图 Top=4 / 信息块 Top=14`（差 10px）红灯，修复后顶边一致绿灯。**验证**：ui-tests 822 全绿、guards 9 项 / check、Release `--no-incremental` 0 错误全绿。
  - **RELEASE_NOTES（规则 18 确认）**：用户选择「更新（推荐）」口径——合并为 1 条带 ①②③ 的**功能增强**条目入 v0.5.6「界面 / UI」节（紧跟卡片查看方式条目之后，中英镜像、每条不超过两句）；**不写「修复」条目**（v0.5.6 未打 tag，格式角标缺失等属同周期内引入并修掉、从未有用户拿到带该问题的正式版，符合规则 18 核心判据）。不设截图占位（无对应素材，发版截图流程另行处理）。

**2026-11-06** — 计划：缩略图/图标缓存与列表惰性分批（v0.5.6 缩略图功能性能债）
  - **起因**：`file-list-thumbnails.md`（v0.5.6 已完成）实施记录里登记的三条「已知改进口子」——①VM 每包 `new ThumbnailService(cache: null)` 自建缓存，切包/切目录丢缓存；②Tile/Content 无 UI 虚拟化（Avalonia 12 无 ItemsRepeater），超大目录一次性铺死；③`IcoIconLoader` 无缓存，筛选输入每敲一个字重读最多 20 个 ico。
  - **访谈结论**：#1 与 #3 立即纳入；#2 采「A+B 两步走」——方案 A（分批惰性铺条，每批 200 滚动到底追加）为必做，方案 B（自写 VirtualizingPanel）留档，Phase 1 真机 QA 后由用户单独决策（Avalonia 12.1.2 渲染深水区，风险最高）。
  - **新计划**（`.omo/plans/未开始/thumbnail-list-cache-virtualization.md`，Phase 1 预估 2-3 天）：T1 共享 `ThumbnailCache` 注入（构造参数已具备、`Dispose` 不碰注入缓存，纯接线）；T2 新 `IcoIconCache`（LRU 128）+ `IcoIconLoader` 命中短路（命中判定提前到 `Task.Run` 之外，UI 线程同步回填；命中路径禁止 Dispose 共享位图——现有取消路径会 `icon.Dispose()`，是需要分开标记的语义红线）；T3–T5 新 `VisibleChunkSource`（纯逻辑可单测）+ `VisibleEntries` 前缀集合 + 批次只处理已铺条目 + `CheckAllVisible` 等语义保持全列表；T6 文档双轨 + 11 条 QA。Phase 2 进入前置半天 spike 实测 `VirtualizingPanel` API 面，不可行直接闭案，无降级路径。
  - **立项阶段自查修正**：写计划时发现候选循环初稿把 `maxIcons` 口径从「考虑过的 .ico 条目」漂移成「未命中的 .ico 条目」（二次筛选会悄悄回填超过 20 个），已改为 `seen` 计数命中与否都计——行为一致性钉子写进计划代码块。
  - **排期**：`docs/PLAN.md` v0.5.10「新功能与债务」表新增一行；不触发版本号变更（规则 2）；执行分支 `beta`。计划暂缓——用户提出两项更紧急的缩略图显示改进（卡片格式指示 + 文件大小/数据条），随后另行立项讨论。
  - **验证**：纯文档改动（1 个新计划文件 + PLAN.md 一行 + 本条目），未构建。

**2026-11-06** — 计划：压缩文件名模板（由「后缀模板」改写为「文件名模板」）
  - **起因**：原计划 `.omo/plans/未开始/filename-suffix-template.md` 只描述「在原名后加日期/时间/序号后缀」，用户要求改成「整个文件名由模板决定」——后缀模板无法表达原名从哪来、原扩展名怎么办，也无法覆盖手动/合并模式的命名。
  - **核对现状后发现旧计划 8 处已脱节**：`CompressService.ComputeSeparateOutputPath` 现在只是 `CompressPathPlanner` 的薄包装（`CompressService.cs:429`）；预览与实际共用 B 数据集 `CompressPlan`（`GetOutputPaths` 有 Plan 就不重算，`:162-175`）⇒ 模板必须在**建 plan 时**生效而不是执行时拼；规则 20 禁止窗口关掉后回读属性；`AppSettings` 在 `Models/` 下；`HandleCompressQuick` 在 `App.CliCompress.cs:147`（名字计算 `:164-166`）；对话框已是 VM + `LocalizedStrings[...]` 绑定；`KeepOriginalExtension` 是设置窗的全局开关、压缩对话框里没有；占位符缺 `{name}`。
  - **新计划**（`.omo/plans/进行中/filename-template.md`，旧文件 `git mv` 改名保留历史）：模板渲染**主名**、格式扩展名自动补；占位符 `{name}` `{ext}` `{parent}` `{date}` `{datetime}` `{seq}` `{seq:0000}` + `{{`/`}}` 转义；模板非空即接管命名并忽略 `KeepOriginalExtension`；手动/合并模式的「输出文件名」框变只读预览；三档默认模板（对话框 / `--compress-quick` / `--compress-separate`，设置页配置）；对话框内命名预设（名字 + 模板，上限 20，仅预设增删落盘，不写回默认值以沿用 `CompressSettingsViewModel.cs:192-193` 的既有约定）；确认时校验未知占位符 / 非法字符 / 空结果 / 多源重名 → `Rejected<CompressSettings>` 窗口内提示。
  - **命名管线**：Core 新增 `FileNameTemplate`（`TryValidateSyntax` / `TryRender`）与 `FileNameTemplatePreset`；`CompressPathPlanner` 三个方法加可选模板参数（默认值保持旧行为，渲染失败静默回退旧命名，避免打字中途把预览树打空）；`CompressRequest` 增 `FileNameTemplate` + `TemplateTimestamp`，`CompressService` 在无 Plan 时用 `PlanSeparate` 统一解析。
  - **2026-11-08 追加**：新增 `{name:auto}`（该包只含 1 个源 → 等于 `{name}`；≥2 个源 → 公共父目录名，跨盘/盘符根回退第一个源名），并把 `{name}` 的语义统一为「源主名，多源取第一个源」（取消 Combined 特判为公共父目录名）；公共父目录算法从 `App.CliCompress.cs:494` 下沉到 Core `Utils/PathCommonality.cs`，避免第 4 份拷贝。
  - **工时**：原 2-3h → 8-10h（新增三入口默认值、预设、三模式接管、校验），`docs/PLAN.md:137` 已同步。
  - **验证**：`-Task check` 版本 0.5.6 六处一致 / 三语 1448 key / 9 条守卫全绿（纯文档改动，未构建）。

**2026-11-06** — 修复：`.reg` 文件预览提示「暂不支持预览此文件格式」（UTF-16 文本被当成二进制）
  - **现象**（用户实测）：同一压缩包里 `.txt` 能正常预览，regedit 导出的 `.reg` 双击却显示「暂不支持预览此文件格式」。
  - **根因**：两层都拦住了 `.reg`。① `PreviewService.TextExtensions` 白名单没有 `.reg`；② 更关键的是内容启发式 —— regedit 导出的是 **UTF-16 LE + BOM**，每个 ASCII 字符后跟一个 0x00，NUL 比例约 50%，而 `FileFormatDetector.LooksLikeText` 的判定是「NUL ≤ 1%」⇒ 直接判成二进制，魔数检测返回 `Unknown`，扩展名兜底也认不出，最终落到 `PreviewType.Unsupported`。解码侧同样缺失：`TextEncodingDetector.DecodeText` 只处理 UTF-8 BOM / 严格 UTF-8 / ANSI，UTF-16LE 的 ASCII 字节序列本身是合法 UTF-8（会解出 `R\0E\0G\0…`），带 BOM 时 `FF FE` 又不是合法 UTF-8（会落到 ANSI 解出 `ÿþ`）。
  - **改法**：① 新增 `src/MantisZip.Core/Utils/Utf16TextHeuristic.cs`（`internal static`，检测与解码共用同一套阈值）：先认 BOM（`FF FE` / `FE FF`，权威零误判），无 BOM 时只接受「隔字节 NUL」形态（零字节位 ≥95% 全 0 且字符位 ≥85% 可打印 ASCII / 空白），不认无 BOM 的中日韩 UTF-16（两侧都非 0，任何阈值都可能把二进制误判成文本）。② `LooksLikeText` 在 NUL 比例判定**之前**先走该启发式。③ `DetectTextSubtype` 先按 UTF-16 解码（跳过 BOM）再做 SVG/HTML/XML/INI/JSON 判定；并新增 regedit 头识别（`Windows Registry Editor Version` / `REGEDIT4` → `FileFormat.Text`），避免 `.reg` 因「`[HKEY_…]` 段头 + 值行」被判成 `Ini` 后状态栏报「格式冲突」。④ `TextEncodingDetector.DecodeText` 在 UTF-8 BOM 之后、严格 UTF-8 之前插入 UTF-16 分支（去 BOM）；`DetectAndDecodeText` 在 Ude 之前判定 UTF-16 并返回 `utf-16` / `utf-16BE`（Ude 对 UTF-16 判定不稳定）。`DecodeComment` 不动。⑤ `DetectByExtension` 的 `.txt`/`.log` 行加上 `.reg`；`PreviewService.TextExtensions` 补 `.reg`。
  - **覆盖面**：不只修 `.reg` —— 记事本「Unicode」保存的 `.txt`、PowerShell `Out-File -Encoding Unicode` 的日志等 UTF-16 文本同样恢复预览；编码下拉里原本就有 `UTF-16 LE` 选项，检测成功后状态栏会显示「检测到: utf-16」。
  - **测试**：新增 `tests/MantisZip.Tests/Utils/FileFormatDetectorUtf16Tests.cs` 8 例（LE/BE BOM 的 reg 内容、无 BOM LE、无 BOM JSON 子类型、ANSI `REGEDIT4`、全零 / NUL 块+ASCII 反例、`.reg` 扩展名大小写）；`TextEncodingDetectorTests` 增 7 例（LE/BE BOM 解码去 BOM、无 BOM、显式 `utf-16`、`DetectAndDecodeText` 返回编码名、全零不抛）；`PreviewServiceContentTests` 增 1 例端到端 `ClassifyPreviewByMagicAsync_Utf16RegEntry_ReturnsText`。
  - **验证**：`build -Target core` / `-Target avalonia` 0 警告；新增/相关 27 例 Core 测试全绿；`test -Target ui-tests` 796 例 0 失败（3 例既有跳过）；`-Task check` 版本 0.5.6 六处一致 / 三语 1448 key / 9 条守卫全绿。
  - **环境说明**：本机 `dotnet test` 仍因 testhost 无法打开父进程句柄而中止（AGENTS.md 已记录的受限环境问题）；Core 测试改用 `xunit.runner.console 2.9.3`（临时目录内，runtimeconfig 指向 net10.0）跑通，全量 1034 例中 25 例失败均为缺 `7z.dll` 的既有环境失败（CI 同样过滤 7z 用例）。

**2026-11-05** — 计划：解压时递归解开内层压缩包（Nested Archive Extraction）设计定稿
  - **需求**（用户 m00001）：下载/备份常是「套娃」压缩包，外层解完还要手动进目录逐个再解，次数一多就漏。全仓勘察确认此前**没有任何嵌套解压实现**，属全新功能。
  - **定稿的 9 项决策**（逐项与用户确认）：内层包解到 `<所在目录>\<包名去扩展名>\` 且原包保留；递归可配深度默认 3（1-10）；只认 `.zip/.7z/.rar/.tar/.gz/.tgz/.tar.gz` 扩展名白名单、**不做魔数**（`.docx/.xlsx/.pptx/.epub` 文件头即 ZIP，魔数会把 Office 文档解开铺一地）；内层密码 = 外层密码 → 密码库 → 仍有失败弹一次窗（应用到剩余全部）→ 再失败跳过标记，CLI 不弹窗；内层冲突**沿用本次策略**（`ask` 也弹，不静默降级）；失败跳过但整体仍算成功并在结果里列原因；入口全覆盖（对话框 / 三条原地解压 / 拖拽含「解压选中项到」/ CLI）；开关 = 全局设置（默认关）+ 对话框复选框（本次可改）；深度 + 500 包 / 100GB 双硬上限。
  - **方案**：不改引擎契约、不塞进 `ExtractService`（拿不到冲突弹窗与密码端口）。新增 Core 纯逻辑 `NestedArchivePolicy`（白名单 / `GetNestedDestination` / `ClampDepth` / 三个常量）与 `NestedArchiveScanner`（`mtime ≥ runStart-2s` + 白名单、排除源包、20 万文件上限），UI 新增独立 `Services/NestedExtractRunner`（复用 `ExtractFlow.ExtractAsync`，端口注入与 `ExtractSession` 同款）。接线 5 处：`ExtractSession.cs:296`（对话框 / CLI `--extract` / 拖拽兜底 / 双击）、`ExtractFlow.cs:73`（拖拽直投 + 右键选中项）、`MainWindowViewModel.Extract.cs:61/108/342`（三条 legacy）、`App.CliExtract.cs:639/859`（CLI 直解）。
  - **计划文档**：[nested-archive-extract.md](.omo/plans/未开始/nested-archive-extract.md)（16-22h，三阶段交付）；已按规则 1 登记进 `docs/PLAN.md` B 档。**未排期**（A 档 v0.5.5–v0.5.10 已满编），产品代码落 `alpha`。
  - **本次未改产品代码**（`plans` 分支，规则 19）。

**2026-11-05** — 修复：应用内添加 / 删除条目、编辑注释后被误判成「磁盘上的压缩包已被替换」（只读横幅回归）
  - **现象**：对打开中的压缩包执行「添加文件」「删除条目」「编辑注释」后，界面立刻弹出只读横幅「磁盘上的压缩包已被替换」+「当前列表来自旧文件，编辑或解压前请重新打开」，列表停在操作前的内容；随后手动 F5 也被同一条守卫拦下，只能点「重新打开」才恢复。
  - **根因**：`ArchiveFileGuard` 的基线只在打开时抓一次（`MainWindowViewModel.cs:1835` → 构造函数 `CaptureSnapshot`），判定依据是「长度 + 最后写入时间 + 卷数」。而这三个操作都是**整包重写**（ZIP 复制模式重写 / 7z 解出再压缩 / 注释原地改 EOCD），长度与 mtime 必然变化 ⇒ `Check()` 报 `Replaced`；`RefreshArchive()` 又调 `EnsureArchiveAvailable()`，同一份旧快照把自己拦下，于是「刷新」这个恢复动作永远失败。自写与外部替换在快照层面完全同形，靠阈值或时间窗猜测都不成立。
  - **改法**：`ArchiveFileGuard` 新增显式自写协议 —— `BeginSelfWrite()` 返回 `IDisposable` 作用域，作用域内 `Check()` 直接返回当前状态（`_selfWriteDepth > 0` 早退），watcher 事件合并后的核对同样不再判定；作用域释放时 `Rebase()` 以磁盘现状重抓快照，把「自己刚写出的版本」作为新基线，文件真被删掉才报 `Missing`。支持嵌套（添加/删除内部若再套一层），只有最外层释放才重设基线，内层不会把写到一半的中间态当基线。三个自写入口全部包进去：`MainWindowViewModel.Compress.cs` 的 `AddFilesToArchiveAsync`、`DeleteFiles` 的引擎调用，以及 `MainWindowViewModel.cs` 的 `EditComment`。
  - **状态提示**：守卫写进 `StatusMessage` 的那句话单独记在 `_guardStatusMessage`，`ApplyArchiveAvailability()` 在恢复 `Available` 时只清它（内容相等才清），不会顺手抹掉别的操作提示；新增 `internal` 可见性供测试直接驱动。
  - **F5 放开 `Replaced`**：新增 `EnsureArchiveRefreshable()`，只拦 `Missing`；`RefreshArchive()` 改用它 —— 刷新本身就是从磁盘重读，是替换态最安全的恢复动作，重载成功后守卫重新挂载、基线是替换后的文件、横幅自动消失。写操作（添加 / 删除 / 解压）仍走 `EnsureArchiveAvailable()`，替换态一律拦下，避免拿旧列表往新文件里写。
  - **删光所有条目**：ZIP 复制模式与 7z 在 `keepEntries.Count == 0` 时会 `File.Delete(archivePath)` 把整包移除（`ZipEngine.CompressGroup.cs:961` / `SevenZipEngine.cs:2270`），此时刷新无从谈起，原先会停在「压缩包已不在磁盘上」横幅。`DeleteFiles` 的完成回调现在先判 `!File.Exists(CurrentArchivePath)`：直接 `ClearArchiveInternal()` + 标题复位 + 提示「全部条目已删除，压缩包已移除」（新 key `Status_ArchiveRemovedAfterDeleteAll`），进度窗完成态用同一句。
  - **横幅文案**：`Main_ArchiveReplaced_Detail` 与 `Status_ArchiveReplaced` 三语改为直接给出恢复动作 ——「按 F5 刷新可从磁盘重读（也可点「重新打开」）」，不再只说「请重新打开」。`Missing` 态的两条文案**不提 F5**（文件真没了时刷新仍被拦，只保留「重新打开 / 关闭压缩包」）。
  - **编辑注释的连带修正**：`_archiveComment` 只在打开时读一次，写完注释后根目录预览仍显示旧注释；现在写成功后同步 `_archiveComment` 并在根目录且无选中项时调 `UpdatePreviewForFolder()`。
  - **测试**（`tests/MantisZip.UI.Avalonia.Tests/ArchiveFileGuardTests.cs`，均 `[AvaloniaFact]`）：新增 6 例 —— 自写作用域内重写文件不报 `Replaced` 且释放后基线已重设、之后外部再改仍能正常报 `Replaced`（抑制没有把监视器弄哑）；自写删包后重设基线报 `Missing`；嵌套作用域内层释放不判定、不重设基线；`ViewModel_RefreshAllowsReplacedButStillBlocksMissing`（替换态写操作仍拦、刷新放行、删除后缺失态刷新也拦）；状态恢复清掉守卫提示；恢复时不误清无关状态提示。
  - **验证**：`build -Target avalonia` 0 警告；`test -Target ui-tests` 795 用例全绿（3 例既有跳过）；`-Task check` 0.5.6 六处一致 / 三语 1448 key / 9 条守卫全绿；`dotnet format analyzers --verify-no-changes` 通过。

**2026-11-05** — 修复：分卷包 / 自解压 exe 的预览、双击打开、缩略图全部报「Zip Header 找不到」（KI-017）
  - **起因**：用户修完加密分卷解压后追问「别处会有类似问题吗」，审计「格式判定」这条线时发现同一根因的第二个受害者 —— 引擎路由正确、**格式身份错误**。
  - **现象与证据**（`E:\share\2026\zp\ttt\b\1.7z.001`，探针 `C:\Users\Admin\AppData\Local\Temp\mzprobe` mode `prev`）：`ArchiveEntryExtractor.ExtractHeadAsync(..., ArchiveFormat.Zip, "xxxx")` → `ArchiveException: Failed to locate the Zip Header`（64ms）；`ExtractEntryAsync` 同一异常（3ms）；同一入口改传 `ArchiveFormat.SevenZip` → head 103B / entry 103B 均成功。即**预览、双击打开（`OpenEntryWithDefaultAppAsync`）、内容缩略图（`ThumbnailService`）对分卷包是坏的**，用户只测了解压所以没踩到。
  - **根因**：`MainWindowViewModel.cs:1715` 的 `_currentFormat = ArchiveFormatHelper.GetFormat(path)` → `ArchiveEngineFactory.GetFormatByExtension(path)` 纯按 `Path.GetExtension` 查表，`.001` / `.z01` / `.r00` / `.part1.rar` 这类**不是格式名**的扩展名落到 `_ => ArchiveFormat.Zip` 默认分支（该默认是「载荷兜底」，对 `.exe` 之外的写法没有意义），而 `GetEngineByExtension` 另有分卷特判、`ResolveDispatchFormat` 另有 SFX 特判 ⇒ 全仓**三套事实源**。连带失效：`IsCurrentSevenZipSolid`（固实包本该跳过缩略图）、`EditComment`（对 7z 分卷调 `ZipCommentHelper.WriteComment` 抛 `ZIP EOCD signature not found`）、`CanChangeNameEncoding` / `EncodingInfo`（7z.dll 读的条目名不走代码页）、`GetCompressedSizeAvailable`（显示恒 0 的列）、会话密码缓存键。
  - **改法**：① Core 新增 `ArchiveEngineFactory.ResolveReaderFormat(filePath)`（`src/MantisZip.Core/Abstractions/ArchiveEngine.cs`，语义 =「谁能读这个路径」而不是「里面装的是什么」）：分卷先 `ArchiveVolumeSet.TryGetVolumeBase` 取基名，基名是 Zip / 7z / Rar ⇒ `SevenZip`（7z.dll 是唯一能读多卷的），基名是别的（如 `pack.tar.001`）⇒ 按基名返回；然后只对**目录里没有的扩展名**探 `SfxProbe.TryGetPayloadFormat`（`.exe` 等 SFX ⇒ `SevenZip`），末行回落 `GetFormatByExtension`。② `ArchiveFormatHelper.GetFormat` 改为委派它 ⇒ 一次修好 `_currentFormat` 的全部下游。③ 分卷改成 `SevenZip` 后 `CanAdd` / `CanDelete` 会返回 true，新增 `MainWindowViewModel.IsCurrentVolumeSet`（`ArchiveVolumeSet.HasVolumeSuffix`）拦住「添加文件」/「删除条目」/ 拖入添加覆层（`MainWindow.axaml` 的按钮 `IsEnabled` 改绑 `CanAddEntries`），避免把「只读」变成「可写」的新入口。④ `ExtractFlow.CanSeedEntries` 与 `SevenZipEngine.ListEntriesAsync` 的直判点同步改走分卷基名（后者修 ISO 加密误标、前者修 `pack.tar.001` 绕过「TAR 不播种」）。
  - **测试**：新增 `tests/MantisZip.Tests/Utils/ReaderFormatResolutionTests.cs` 20 例（8 种分卷命名 → `SevenZip`、`pack.tar.001` → `Tar`、普通 `.zip/.jar/.7z/.rar/.iso/.tar/.tar.gz/.tgz`、PKZIP 跨卷末卷 `.zip`、`setup.exe`（MZ + 7z 签名）、`mystery.dat` 载荷兜底、分卷「引擎路由 ↔ 格式身份」一致性；不依赖 7z.dll，CI 会跑）；新增 `tests/MantisZip.Tests/Engines/SplitVolumeSevenZipEnginePreviewTests.cs` 3 例（`vol-01-7z-split.001` 的 `note1.txt` 头部预览、`payload.bin` 整条提取 262144B、`vol-03.zip.001` 单条提取；无 7z.dll 跳过）。
  - **防复发**：`-Task guards` 新增 `formatidentity`（UI 目录里 `GetFormatByExtension(` 只许出现在 `ArchiveFormatHelper.cs`、该文件必须委派 `ResolveReaderFormat`、`ResolveReaderFormat` 必须同时含 `TryGetVolumeBase` 与 `SfxProbe`、`CanAddEntries` / `CanDeleteEntries` 必须含 `IsCurrentVolumeSet`），`docs/MAINTENANCE.md` §3/§4/§5 同步为九条。
  - **验证**：`build -Target avalonia` 0 警告；`test -Target tests` 全绿（新增 23 例真跑通过）；`test -Target ui-tests` 45.2s 0 警告；`-Task guards` 9 项全绿。

**2026-11-05** — 功能：密码默认显示设置扩展到所有密码输入框
  - **起因**：用户希望所有密码输入框的「明文显示」初始状态都能在设置里切换。设置页已有「默认显示密码」（`AppSettings.PasswordRevealByDefault`，默认 `false`），但只接了密码库列表（`PasswordManagerWindow.axaml.cs` 的 `LoadPasswords(showPasswords:)`）与进度窗密码徽标 Flyout 两处查看场景，打开/解压密码框、压缩设置密码框、密码库编辑框、已匹配密码提示都还是固定掩码。
  - **方案取舍**：复用同一个 `PasswordRevealByDefault`，不新增第二个开关 —— 语义都是「密码默认给不给看明文」，两个近义开关会造成「明明开了默认显示、这个框还是掩码」的困惑，也避免新增 `AppSettings` 字段触发设置项接线守卫。
  - **改法**：① `Views/PasswordDialog.axaml.cs` 构造时按设置初始化 `_isRevealed` 并调 `ApplyRevealState()`（同时切 `PasswordChar` 与 `RevealEyeIcon.Data`），删掉选中已保存密码 / 切「输入新密码」时强制回 `'●'` 的两行；② `Dialogs/CompressSettingsWindow.axaml.cs` 新增 `ApplyPasswordRevealDefault()`，确认密码框补 `x:Name="ConfirmPasswordTextBox"`，`TogglePasswordReveal` 改为按 `PasswordTextBox.PasswordChar == '\0'` 判定并同步两个框及按钮文案；③ `Dialogs/PasswordManagerWindow.axaml.cs` 的 `ResetEditPanel()` 末尾按设置复位 `EditPasswordBox`，新增/编辑/删除共用；④ `Dialogs/MatchedPasswordDialog.axaml.cs` 抽出 `ApplyRevealState()` 控制明暗两段文本与两个眼睛图标；⑤ `Views/SettingsWindow.axaml` 开关下补说明文案，VM 新增 `PwdRevealDefaultHintText` 并在 `OnPropertyChanged` 列表登记；⑥ 清掉 `CompressSettingsViewModel` 中无绑定的 `_isPasswordRevealed` 与 `TogglePasswordReveal` 死代码。
  - **行为边界**：各窗口在打开时 `AppSettings.Load()`，设置改动对已打开窗口不生效、下次打开生效；👁 仍可临时切换，复制按钮仍始终复制明文；出厂默认保持掩码优先。
  - **i18n**：新增 `Settings_Pwd_RevealDefault_Hint`（zh-CN / en / zh-TW），1447 key；三份 json 的 UTF-8 BOM 在编辑后曾被剥掉，已用 `UTF8Encoding(true)` 重写恢复（CRLF 不变）。
  - **验证**：`build -Target avalonia` 0 警告；`-Task i18n` 1447 一致；`-Task guards` 8 项全绿；`ui-tests` 52.0s 全绿（31 条警告为测试项目既有 xUnit 提示）。

**2026-11-05** — 修复：`--extract-smart` 遇到加密文件名压缩包不弹密码框（静默退出）
  - **现象**（用户实测，Directory Opus 按钮 `--extract-smart {allfilepath$}`）：用 `7zG a ... -p"…" -mhe` 生成的包（`-mhe` 不带 `=off` 即加密文件名），右键/第三方文件管理器智能解压**什么都不发生** —— 没有进度窗、没有密码框，进程 1 秒内退出。同一命令对普通 ZIP AES / 仅加密数据的 7z 是正常的（会弹「需要密码」）。
  - **根因**：智能解压要先算目标目录（单根 → 包所在目录；散列 → 包名子目录），这一步在 `TryExtractSmartAsync` 里**先于取密码**执行，且 `ResolveSmartDestCliAsync` 调 `engine.ListEntriesAsync(archivePath)` **没传密码**。加密头的包在列条目时就抛 `SharpSevenZipArchiveException: Invalid archive: open/read error! Is it encrypted and a wrong password was provided?`，被外层 `catch (Exception)` 吞成一行 stderr 后 `return false` —— `PasswordRetryLoop`（真正弹密码框的那段）根本没机会执行。副作用：密码库里已保存的密码也救不了（`ResolveCliPassword` 同样排在结构分析之后）。
  - **修法**：`TryExtractSmartAsync` 改为**先** `ResolveCliPassword`（密码库匹配），再走新增的 `App.ResolveSmartDestWithPasswordAsync` —— 复用 `PasswordRetryLoop.RunAsync`（`attempt` = 带密码重新列条目算目标目录），密码类异常 → 弹密码框 → `QuickVerifyPasswordEx` 判错则重弹 → 输对后用新密码重试；最终密码回传给解压阶段（否则 `RunCliExtractWithProgressAsync` 会再弹一次）。`ResolveSmartDestCliAsync` 增加 `password` / `ct` 形参并透传给 `ListEntriesAsync`。取消（关窗/取消按钮）→ `PasswordRetryCancelledException` → 静默退出；损坏包仍由 `ArchiveHeaderProbe` 判为非密码类，不弹框。多文件批处理 `RunCliDirectExtractBatchAsync` 同序修正（smart 分支共用新方法，弹窗 owner 解析为当前进度窗）。
  - **接缝**：`PasswordRetryLoop.RunAsync` 新增可选 `promptPassword`（`Func<string, Task<string?>>`），生产为 null 时仍弹 `PasswordDialog`，测试注入回调即可在无 UI 环境验证「异常 → 取密码 → 重试」整条链路。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/SmartExtractPasswordTests.cs` 5 例（`enc-04-7z-encrypt-headers` / `enc-06-rar-headers-encrypted` 输对密码后成功且只问一次、取消抛 `PasswordRetryCancelledException`、输错一次后重弹且最终密码正确、普通包不弹、`corrupt-08-7z-bad-header` 判损坏不弹）。语料先复制到临时目录再跑（散列结构会创建子目录，避免污染 `tests/corpus`）。
  - **真机端到端**：`--extract-smart` 跑 `enc-04` / `enc-06` → 出现「需要密码」窗 → 输入 `mantis` → 各解出 14 个文件、进程正常退出；关窗取消 → 静默退出、无残留文件；`valid.7z` → 无弹窗、正常解压。
  - **splash 遮挡修复（同日追加，用户实测）**：密码框弹在结构分析阶段、早于进度窗，此时进程里没有任何 Avalonia 窗口；原生 splash 是 `WS_EX_TOPMOST`，只在 `NativeSplash.Hook(window)` 的 `Opened` 里才 `Hide()` —— 密码框没登记，于是 splash 一直压在它上方。修法：`PasswordRetryLoop.ShowPasswordDialogAsync` 创建密码框后先 `NativeSplash.Hook(dialog)`（与其他终端窗口同一条收尾：置前 + Hide），再显式 `NativeSplash.Hide()` 消掉弹窗首帧重叠；进度窗已存在的场景 Hide 是幂等 no-op。真机复验：`enc-04` 弹框时 `FindWindow("MantisZipNativeSplash")` 返回 0、截图密码框完整可见，输入 `mantis` 后解出 14 个文件正常退出。
  - **文档**：`docs/ARCHITECTURE.md` 的 Smart Extract 段补「反直觉实现」说明（结构分析必须带密码），并修掉已失效的 `ArchiveEngineFactory.SmartExtractEntriesAsync` 引用。
  - **验证**：`build -Target avalonia` 0 警告；`test -Target ui-tests` 全绿（含新增 5 例）；`-Task check`（0.5.6 / 三语 1446 key / 8 条守卫）全绿。

**2026-11-05** — 体验：文件选择器地址区拆两行（按钮行 + 面包屑整宽行）
  - **起因**：11-04 新增「新建文件夹」后地址行有 6 个方形按钮（`ControlHeightMd` 见方 + 2px 间距），面包屑在内嵌 620px 列里只剩 **392px（63%）**（headless 实测 `PathCrumbs.Bounds.Width`），窗口拉到 `MinWidth 900`（左列 520px）时更窄，路径被折成 `E:\ … \Controls`。
  - **改法**：`Controls/CustomFilePickerControl.axaml` 的 Row 0 从「一行 Grid」改成「外层 `StackPanel`（`Spacing=SpacingXxs`）→ 按钮行 `Grid`（`Classes="addrRow"`，列 `Auto,Auto,Auto,Auto,*,Auto,Auto`）→ `PathBreadcrumb` 独占下一行」。按钮行左：后退 / 前进 / 向上 / 系统浏览；右：**新建文件夹 / 添加收藏**（`*` 弹性空列推到行尾，用户指定的位置）。**行索引不动**（`BrowserGrid` / `FileNameArea` / `OptionsRow` 仍是 1/2/3），避免三处 `Grid.Row` 迁移带来的错位风险。
  - **代价与收益**：垂直多占 36–46px（三档紧凑度的按钮行高 28/32/38 + 行距 2/4/6）；面包屑 392 → **≈610px**，路径基本能整条显示。
  - **回归锁**：新增 `tests/MantisZip.UI.Avalonia.Tests/CustomFilePickerAddressLayoutTests.cs` 2 例 —— ①面包屑宽度 ≥ 控件宽度 80%（旧布局 63%，先红后绿）；②整行按钮都在面包屑**上方**，且「新建文件夹」「添加收藏」在行尾（`TranslatePoint` 比坐标，不依赖像素值）。
  - **文档同步**：`App.axaml` 的 `Grid.addrRow` 注释与 `AGENTS.md` 规则 4 的 `addrRow` 两行说明（去掉「与 `PathBreadcrumb` 同高齐平」——拆行后不再同行，避免下次照旧描述理解）。
  - **未覆盖**：`MinHeight 560` 时文件列表变矮的体感只能真机目视，headless 测不出。
  - **验证**：`build -Target avalonia` 0 警告；`test -Target ui-tests` 46.8s 全绿；`-Task check`（0.5.6 / 三语 1446 key）、`-Task guards`（8 条）全绿。

**2026-11-04** — 功能：进度窗口「冲突时:」实时策略 + 原地解压修复（v0.5.7 第一项）
  - **需求**：跑批时才发现「文件已存在」弹窗一个接一个，或选错了「跳过 / 覆盖」，只能取消重来。目标是把冲突策略做成**运行中可改**的控件，改完对之后的冲突立即生效。
  - **Core（唯一改动）**：`ArchiveOptions.ConflictActionProvider`（`Func<FileConflictAction>?`）。优先级：provider → 静态 `ConflictAction` → `Overwrite`；`FileConflictHelper.ResolvePath` / `ResolvePathAsync` 每个冲突都重新调用 provider，因此运行期改值立刻可见。provider 为 null 时与引入前逐字节一致。
  - **进度窗口**：信息区首行改 `Grid(Auto,*,Auto)` —— 左「少/中/完整」密度、右「冲突时:」下拉，**不新增行**（`ProgressWindowXamlTests` 的 7 行断言与 Toast `RowSpan` 都不受影响）。下拉选项复用设置页既有文案 key：解压 6 档（询问 / 覆盖 / 覆盖较旧 / 覆盖较小 / 重命名 / 跳过）、压缩 5 档（询问 / 覆盖 / 添加 / 重命名 / 跳过）。选择项下标用 `Volatile.Read/Write`，因为引擎后台线程会读。
  - **解压接线**：`CreateExtractOptions` 增第四参 `livePolicy`；`ExtractFlow.ExtractAsync` 与 `RunSelectedItemsExtractionAsync` 透传；`ExtractSession` 三条分支（选中 / 多包 / 单包）都传 `() => context.Presenter.ActiveWindow?.ConflictPolicy ?? Ask`；`ConfigureWindow` 里顺带置能力位（能力位与接线同一处，杜绝死开关）。三条 legacy 路径改走 `CreateLegacyExtractOptions`（internal static，供测试）。
  - **压缩接线**：`CompressFlow.CreateResolver` 增 `livePolicy` + `syncPolicy`；`CompressSession` 与 CLI 压缩都接上；新增 `ToPolicyCode`（`Cancel → skip`）。弹窗勾「应用到全部」时同步下拉，之后同一策略走记忆分支不再弹。
  - **KI-012 关闭**：`ExtractArchiveHere` / `ExtractArchiveToName` / `SmartExtract` 三条路径此前**不传 `ArchiveOptions`**，引擎对 null options 回落到 `Overwrite` ⇒ 用户设成「询问」也静默覆盖。现在三条都带默认策略 + 弹窗 + 实时源。
  - **测试**：`ProgressWindowConflictPolicyTests`（6 例：默认隐藏 / None 隐藏 / 解压 6 档 / 压缩 5 档 / 弹窗同步 / 特殊动作映射）、`CompressFlowConflictResolverTests`（9 例：实时值压过请求值、Ask 回退弹窗、无实时值回退请求值、ApplyToAll 同步并记忆、`add` 无支持时回退弹窗、码表映射）、`LegacyExtractConflictOptionsTests`（3 例：装配、跟随可见窗口、保留 `ReadEncoding`）。
  - **验证**：core / avalonia Release 0 警告；`tests`、`ui-tests`（42.9s）全绿；`-Task check` 0.5.7 / 1440 key / 8 条守卫。真机：CLI `--extract-here` 遇冲突弹出「解压冲突」询问框，进度窗口同屏可见「冲突时:」下拉。
  - **未做**：GUI 三条 legacy 路径的点击矩阵（本机合成键未触发 `ExtractArchiveHereCommand`，未查明是焦点还是 `CanExecute`），改由 `LegacyExtractConflictOptionsTests` 覆盖装配与实时源读取，待用户真机点一次确认。
  - **再改（同日）：固实解压开始后锁定「冲突时:」下拉**（用户 m14206：「固实在开始解压就应该不允许用户修改了吧？」核实成立）。7z 固实包的批量计划只在 `IsSolid` 时构建，冲突在「阶段 2a：冲突预解析」一次性写进 `BulkEntryPlan`（跳过 / 重命名 / 直接写 / 大文件），之后解码与搬运都不再读策略 ⇒ 运行中改下拉对固实包**完全无效**，等于留了个改了没反应的开关。修法：`ArchiveProgress` 新增 `bool? ConflictPolicyLocked`（null = 未携带，保持可改），`SevenZipEngine` 两条批量路径在真正开始批量时上报 `true`（非固实、以及大文件 / 不安全路径 / 包内重名退回逐条目的情况都不锁，那些写盘时逐条判定，实时值仍有效）；`ProgressViewModel` 用**黏滞**锁接收（收到一次 true 就一直锁到下一次 `SetConflictPolicyControl`，而那是新一轮运行的起点），暴露 `IsConflictPolicyEnabled` 绑到下拉的 `IsEnabled`，tooltip 同时切成 `Progress_ConflictPolicy_Locked`（「本次解压的冲突处理已在开始时一次性确定，运行中不可修改」）。测试：`ProgressWindowConflictPolicyTests` 新增 `ConflictPolicy_EngineLocked_DisablesDropdownUntilNextRun`（初始可改 → 收到锁定 → 禁用且 tooltip 换文案 → 后续不带标记的上报仍锁定 → 新一轮解锁），`SevenZipEngineSelectedBulkProgressTests` 追加 `Assert.Contains(reports, r => r.ConflictPolicyLocked == true)`。i18n 1441 key；core / avalonia Release 0 警告、tests 9.7s 与 ui-tests 39.6s 全绿、check 8 守卫。

**2026-11-04** — 功能：文件选择器「新建文件夹」（所有模式，`Ctrl+Shift+N`）
  - **起因**：讨论「解压设置窗的目标路径输入框与面包屑是否重复」时确认两者不等价（输入框装**结果**、可指向不存在的目录；面包屑是**浏览游标**、只能停在已存在目录），但发现真问题 —— 解压默认目标是 `包所在目录\包名`（`ExtractSettingsViewModel.cs:270-276`），这个目录几乎一定还不存在，而选择器**没有任何建目录的路**：`NavigateTo` 遇 `!Directory.Exists` 直接 return，唯一的逃生口「系统浏览」只有 `CustomFilePickerDialog.axaml.cs:225` 订阅了 `SystemBrowseRequested`，压缩窗 / 解压窗的内嵌实例点了没反应。
  - **实现（唯一实现点 `Controls/CustomFilePickerControl`）**：地址行在「系统浏览」之后加 `NewFolderButton`（`IconFolderAdd`，列定义 `Auto,Auto,Auto,Auto,Auto,*,Auto`）；构造里加 `AddHandler(KeyDownEvent, OnPickerKeyDown, RoutingStrategies.Tunnel)` 兜 `Ctrl+Shift+N`（不是任何子控件的默认手势，焦点在面包屑输入框 / 文件名框里也生效）。公开三个接缝供弹窗与测试用：`TryCreateFolder(name, out error)`（唯一落盘点）、`ValidateNewFolderName`（只校验不落盘，给输入框的 validator）、`SuggestNewFolderName()`（默认名 + 重名自动 `(2)`、`(3)`…）。
  - **建完分流**（用户定的范围：所有模式都给）：`PickFolder` / `ExtractFolder` 导航进新目录（「当前目录即结果」，经 `PathChanged` 通知宿主，解压窗据此重建预览）；`SaveFile` 进目录后焦点落文件名框；`PickItems` / `OpenFile` **只刷新列表、不导航** —— 简单模式下切目录会清空累积选择（`NavigateTo`），OpenFile 进空目录等于把用户关进空房间，且 PickItems 里选中的目录会被当结果累加。
  - **命名交互**：`InputDialog` 从 `Controls/FileFilterEditor.axaml.cs` 末尾的纯代码窗口抽成 `Dialogs/InputDialog.axaml(.cs)`（旧版是默认色，违反规则 4），新增 `Func<string,string?>? validator` + 错误行：校验失败**留窗**显示原因（空白 / 非法字符 / 同名已存在），关窗即放弃；构造后全选初值。`FileFilterEditor` 的「预设重命名 / 另存预设」两处调用改用它，行为不变。三语各加 8 个 `Picker_NewFolder*` key（i18n 1438 → 1446）。
  - **踩到的坑（不要复发）**：`LoadDirectory` 会先 `FileList.SelectedItem = null`（`:1089`），那一瞬触发的 `SelectionChanged → SyncAccumulatedFromListSelection` 会把 `_accumulatedPaths` 清空 —— 于是「新建文件夹」这个纯浏览动作会**悄悄抹掉用户已选好的结果**（测试 `PickItems_SimpleMode_CreateFolder_KeepsSelectionAndStaysPut` 抓到的正是这个）。修法：`PickItems` / `OpenFile` 分支的 `LoadDirectory` + 回填选中态整段跑在 `_syncingSelection` 闸门内，刷新后按既有累积回填 `SelectedItems`（含目录），再 `UpdatePickPanel()`。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/CustomFilePickerNewFolderTests.cs` 6 例（PickFolder 建完真的导航并抛 `PathChanged`、PickItems 简单模式建完不清已选也不挪位置、重名拒绝且不落盘、空名/非法字符拒绝、建议名去重到 `(2)`/`(3)`、OpenFile 建完不导航）。
  - **验证**：`build -Target avalonia` 0 错误；`test -Target ui-tests` 60.3s 全绿（31 条存量分析器警告，无新增失败）；`-Task check` 0.5.6 / 三语 1446 key / 8 条守卫全绿。**未做**：内嵌选择器的「系统浏览」死按钮（另记 KI-014）、`ShowExtractFolderAsync` 无调用方（KI-015）。

**2026-11-04** — 修复：骨架进度的「加载中 N 个文件」看不见 + 新增快照式渐进上屏（预览树一边加载一边长出条目）
  - **现象**（用户 m08704）：`.omo/plans/已完成/skeleton-progress-counter.md` 标记 5/5 完成，但实测预览树没有任何「加载中 N 个文件，X」效果。
  - **根因**：进度由 `CompressSettingsViewModel.OnSkeletonProgressTick`（500ms）写到 `_skeletonProgressTargets` 登记的**原始节点**上，而屏幕显示的是 `ResultTreeView.RebuildDisplayTree()` → `DeepCloneNode(_originalRoot)` 的**深拷贝克隆体**；`ShallowClone` 把 `CurrentSkeletonProgress` 当值拷贝，克隆体只保留克隆那一刻的快照，之后所有赋值都落在原始节点上、永远上不了屏。原计划 Task 4 的验收只写「字段/方法存在 + 构建成功 + 既有测试绿」，单测又都是手动给节点赋值，**「定时器 → 屏幕」这一层没有任何覆盖**。
  - **修法 A（让数字动起来）**：`PreviewTreeNode` 新增 `Origin`（克隆体回指原始节点，`ShallowClone` 里 `Origin = Origin ?? this`）与 `IsSkeletonPartial`（快照树不挂占位子节点，不能再用 `HasLoadingPlaceholderChild` 判断「还在加载」）；`DirectoryInfoText` 条件改成 `IsSkeletonPartial || HasLoadingPlaceholderChild`。新增 `internal static SyncSkeletonProgressFromOrigins(IEnumerable<PreviewTreeNode>)`：按 `Origin` 把 `CurrentSkeletonProgress` 抄到克隆体（`Equals` 比较、无变化不写），`ResultTreeView.SyncSkeletonProgress()` 转发它；`CompressSettingsViewModel` 新增 `public event Action? SkeletonProgressUpdated`，定时器刷完原始节点后触发，压缩设置窗口在 `SubscribeViewModel` 里订阅、`OnClosed` 里在 `StopSkeletonProgress()` 之前解绑（handler 只做 `PreviewTree?.SyncSkeletonProgress()`）。
  - **修法 B（让树长出来，用户 m08749 要求「每隔一段看树长一点」）**：`ResultPreviewService` 新增 `SnapshotInterval = 800ms` / `SnapshotMinNewFiles = 300`，`BuildSourceSubtree` 增加 `snapshotSink / snapshotInterval / snapshotMinNewFiles` 三个可选参数（默认走常量，测试可传小阈值）；`SkeletonCounter` 增加 `AttachRoot`（`BuildDirectoryNode` 在 `depth == 0` 时登记树根）与双阈值判定 —— 文件数与时间都满足才 `CloneForSnapshot(_root, new SkeletonProgress(FileCount, TotalSize))`，深拷贝在构建线程完成，UI 之后只读这份快照。`CompressSettingsViewModel` 侧：Phase B 每源传 `snapshotSink`，收到后经 `Dispatcher.UIThread.Post` 做版本校验、把快照同时写进 `_skeletonSnapshots` 与 `_skeletonProgressTargets`（后续数字要刷在这份快照上）、再触发 250ms 节流的 `AssembleProgressiveAsync()`；`AssembleAsync` 的子项来源改为 `ResolveSubtreeForDisplay`（全量缓存 → 快照 → 浅层缓存）；`StopSkeletonProgress` 清空 `_skeletonSnapshots`，源构建完成即 `ForgetSkeletonSnapshot`。
  - **不要复发的坑**：① 预览树里任何「改节点属性期望上屏」的功能都必须走 `Origin` 回指，或重建显示树 —— 直接改原始节点不会有任何视觉变化；② `SkeletonCounter` 的快照必须在构建线程深拷贝，不能在 UI 线程遍历还在生长的 `Children`；③ 快照树不挂占位子节点，所以「是否还在加载」的判定必须包含 `IsSkeletonPartial`。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/SkeletonSnapshotProgressTests.cs` 6 例 —— 阈值调到零后至少 3 份快照且 `FileCount` 严格递增、子节点数不减少、快照与活树不是同一实例；无 `snapshotSink` 时不给树打骨架标记；`CloneForSnapshot` 只给根带进度、子目录仍带 `IsSkeletonPartial`、文件节点两者皆无；`DirectoryInfoText` 在 `IsSkeletonPartial` 且无占位子节点时仍显示计数；`SyncSkeletonProgressFromOrigins` 把最新值抄进克隆体、无 `Origin` 节点零副作用。（子节点统计由装配阶段 `CalculateDescendantStats` 填充，单测里显式调 `RecalculateDescendantStats`。）
  - **验证**：`build -Target avalonia -c Release` 0 警告；`tests` 25.1s（2 条存量警告）；`ui-tests` 48.1s 全绿；`-Task i18n` 1438；`-Task check` 与 8 条守卫全绿。

**2026-11-04** — 修复：7z 两段式解压的进度与统计（用户实测「第一阶段就走完 100%」）
  - **现象**（用户 m12926）：选中项批量解压分为三段，第一段进度条就走完 100%，第二段进度条与统计卡都不更新，第三段才更新卡片；解压耗时本身正常。全量解压也有类似问题：文件多时进度条在解压开始前就冲到 100%。
  - **根因（三处，全在 Core 的进度上报口径）**：①解码段的 `FileExtractionFinished` 处理没有按选中集合过滤 —— solid 块会把整块条目都解码出来（含未选中的），而分母 `totalTarget` 只数选中条数，于是第 N 个选中条目解码完进度就满格，其余条目在满格下静默解码；②解码段没有文件内连续推进，只按「文件个数」跳格；③冲突预解析用「已扫描数 / 目标数」当主进度上报（每 200 个文件一次），文件多时解压还没开始进度条就到 100%。附带问题：解码期 `ProcessedFiles` 恒为 0，统计卡整排不动 —— 用户建议补一张「暂存」卡。
  - **修法**：`ArchiveProgress` 新增 `StagedFiles` / `StagedBytes`（可空，未携带时 UI 隐藏该卡）；选中路径的进度单位改成**半格制**（解码 +0.5、落地 +0.5，逐条目路径仍 +1），解码段因此只走到 50%、移动段走完剩下 50%；`OnStarted` / `OnExtracting` / `OnFinished` 一律用 `indexMap` 过滤，未选中条目不再参与计数也不再出现在「当前文件」里；解码段按「已解码 + 当前文件内进度 × 0.5」连续推进，并对主进度加**高水位钳位**（换文件时文件内进度归零会让主进度回落 15%→12.5%）；扫描阶段不再改写主进度（扫描比改放 `FilePercentComplete`）；全量路径同样把扫描上报从「假满格」改成按已处理文件数计算，并在暂存段回填「暂存」统计。
  - **UI**：「进度窗口 → 完整档」统计卡新增「暂存 📥」（`HasStatsStaged`，显示已解码待落地的条目数与大小，减到 0 时不再携带、卡片自动隐藏；不带该字段的旧上报保持上次值，避免数字闪烁）；i18n 三语新增 `Progress_Stats_Staged`（暂存 / Staged / 暫存），总 key 1438。
  - **验证**：新增 `tests/MantisZip.Tests/Engines/SevenZipEngineSelectedBulkProgressTests.cs` 三例（解码段主进度 ≤55% 且全序列单调不减、暂存数升到峰值后回落且收尾不再携带、未选中条目不得出现在「当前文件」）与 `tests/MantisZip.UI.Avalonia.Tests/ProgressStagedStatCardTests.cs` 三例（暂存上报翻出卡片并显示数量/大小、不带字段的上报不清零不隐藏、逐条目路径保持隐藏）；`core` / `avalonia` Release 构建 0 警告，`tests` 9.0s 全绿，`ui-tests` 37.9s 全绿，`-Task i18n` 1438、`-Task check` 全绿。
  - **留白**：真机目视（HDD 上的实际体感）仍待用户复测；「进度条分段着色」（解码/落地两段用不同颜色）已登记在 v0.5.8 计划里，本次未做。
  - **发布说明**：按规则 18 判为「同版本内引入并修掉」⇒ 不单列「修复」条目，并入 v0.5.6「性能 / Performance」里 7z 那条（中英各补一句「两段式进度 + 暂存卡」）。
  - **再改（同日）：进度推进从「按条目数」改成「按文件大小加权」**（用户 m13373：「小文件涨得快、大文件涨得慢，能改成根据文件大小更新吗？」）。口径经用户拍板（m13376/m13377）为：**解码段 = 0.9 ×(条目字节 / 总字节) + 0.1 ×(1 / 条目数)**（每条留一份固定份额，否则 0 字节条目权重为 0、永远推不动；全为 0 字节时退回按条数均分），**落地段仍按条数均分**（同盘改名耗时只与条目数有关）。Core 两条路径同步改：`handledFiles` / `unitsDone` 从「计条数」改成「0..1 的加权累计」（`EntryWeight(size)` 局部函数 + `LandWeight()` 落地份额），文件内推进改成 `EntryWeight(当前条目) × 文件内百分比`；选中路径的解码半格改成 `0.5 × EntryWeight(条目)`、落地补 `0.5 / 选中条数`，跳过条目按整份权重补上。回归测试新增 `ExtractEntriesAsync_SolidBulk_ProgressWeightedBySize`（3×64KB + 1×4MB，断言「小文件全解完时主进度 < 15%」而不是按条数均分的 37.5%，并校验 4 个文件按原始大小落盘）。真机取证（`--extract-here` 跑 2400×256KB / 600MB 的 solid 7z，从头到尾抓 7317 条进度上报）：全量解压主进度 **0 → 100 单调升、0 次回退**，冲突扫描期间稳定报 0（不再「解压没开始就 100%」），耗时 4.6s。
**2026-11-04** — 计划调整：按「风险优先」重排 v0.5.7–v0.5.10 并清账
  - **背景**：v0.5.6 内容全部交付后，用户要求「看看剩余计划，重新排期」。
  - **排期结论**（判据第 3 条：削减「点了没反应」类失信 bug 优先于增加功能面）：v0.5.7 = 数据安全（冲突策略 TeraCopy 式控件 12-16h + 顺带修 KI-012 + Office 预览切片 3 5-7h，约 17-23h）；v0.5.8 = 拖拽收尾（文件树预览弹窗 + 双投放区 + 落点冲突预览 10-14h）+ 碎片清仓（进度条分段着色、CLI 解压开文件夹、Core 临时目录注入，约 17-24h）；v0.5.9 = 压缩任务队列 P0–P2（18-26h，维持原计划）；v0.5.10 = 卡片元数据（12-16h）+ AXAML 编译绑定（10-14h），尾部缓冲放剩余 3 项小活。
  - **为什么动 v0.5.7**：原排法是「Office 切片 3 + 卡片元数据 + AXAML 编译绑定」= 27-37h，全是做加法；而 KI-012（「解压到此处 / 同名目录 / 智能解压」三条路径完全不读冲突设置、恒静默覆盖）是**数据丢失级**失信 bug，其阻塞条件 progress-window-conflict-policy 已定稿无设计风险，不该继续挂 B 档。
  - **清账**（用户一次批准）：①3 条「代码与实测已完成」计划归档进 已完成/（7z solid 批量解压、选中条目批量解压、文件名代码页；HDD 真机复测列为 v0.5.6 发布前手工项）；②3 条半途转「已冻结」（预览扩展剩余、浮动面板、注释编码 Phase 2），可插拔预览模块转「已归档」；③6 项「候选删除」按用户确认移到 .omo/plans/已归档/ 并进「已归档方案」表，PLAN.md 的「候选删除」整节删除。
  - **同步**：docs/PLAN.md 重写 v0.5.7–v0.5.10 四个阶段小节、「进行中」表 10 条 → 3 条、「已冻结」表 +3 行、「依赖链与联动」补 progress-window-conflict-policy → KI-012 与 progress-bar-segments（已排 v0.5.8）；docs/PROGRESS.md 历史索引 +3 行；所有 .omo/plans/ 链接校验 0 断链。
**2026-11-03** — 功能：复选框模式一致性（文件列表 ⇄ 压缩/解压选择器，v0.5.6 收尾追加）
  - **背景**：用户提了两件事 —— ①文件列表切换复选框模式时要把当前选择状态转换成对应的目标状态；②压缩/解压里用复选框选文件的交互要跟文件列表一致。
  - **第一件（文件列表）**：`OnIsCheckboxModeChanged` 原来只保存设置、关闭时清空勾选，没有任何转换。现在打开时把蓝底选区并入勾选（`SetChecked(SelectedEntries.ToList(), true)`），关闭时把当前目录内的勾选退回成选区（`CheckedEntries.Where(CurrentEntries.Contains)` → `ApplySelection`），跨目录的勾选按用户拍板丢弃。
  - **关键顺序缺陷**：`ApplySelection` 里 `SelectedEntry` 必须先赋值、再填 `SelectedEntries`。反过来写时 `SelectedItem` 的双向绑定会立刻触发一次单选回写，把三行选区压成一行（真机现象：关掉复选框模式后只剩第一行选中）。视图侧同类问题：`OnCheckboxVmPropertyChanged` 的闸门必须罩住「列显隐 + 选区回填」整段，`ApplyVmSelectionToGrid` 因此拆出 `ApplyVmSelectionToGridCore`。
  - **第二件（选择器）**：`Controls/CustomFilePickerControl.axaml.cs` 的 `IsSimpleMode`（简单=true）改名为 `IsCheckboxMode`（默认 false），语义逐处反写；`FileList_SelectionChanged` 在复选框模式下不再自动勾选；新增 Tunnel 的 `FileList_PointerPressed` —— 点行只高亮、点复选框才切换，Shift 从锚点连勾（只加不减）、Ctrl 逐项增减、选区多项时点任一复选框整组切换；右键补「全选可见 / 反选 / 清空勾选」三项（标题由 `LocalizationManager.T` 填，菜单只在复选框模式下挂到 `FileList.ContextMenu`）。
  - **顺带修的第二个真缺陷**：`IsCheckboxMode` setter 原来「同值早退」，而初始值就是 false ⇒ 非复选框模式下 XAML 里静态挂上的右键菜单会残留（标题空白、点了没反应）。改为总是同步一次。
  - **宿主与文案**：压缩窗、解压窗的模式开关改名 `CheckboxModeCheck` / `Picker_CheckboxMode` / `OnCheckboxModeChanged`；独立模态选择器保持「一直有复选框」的行为（`IsCheckboxMode = true`）。三份 json 删 `Extract_PickerAdvancedMode`、`Compress_PickerAdvancedMode`，加 `Picker_CheckboxMode` ⇒ i18n 1437 key。
  - **测试**：新增 `CustomFilePickerCheckboxModeTests` 6 例真实指针用例（关掉时点行即结果、打开后点行只高亮、点复选框才累积、Shift 连勾整段、右键菜单只在复选框模式下有且三项有文字）。两个坑记在这里：无头宿主只配了裸 `Application`，ListBox 模板来自主题 ⇒ 必须先挂 `FluentTheme` + `ThemeLight`，否则一个 `ListBoxItem` 都不生成；`Initialize(initialPath:)` 的落点由 `AppSettings.DefaultPathOrder` 决定，测试里要再 `TryNavigate(dir)` 一次。
  - **验证**：avalonia Release `--no-incremental` 0 警告；`ui-tests` 全绿；`tests` 15.1s 全绿；`i18n` 1437；`check` 8 条守卫全绿。真机：Ctrl 选 3 行 → 开复选框模式 → 三行勾上、蓝底保留、状态栏「已选 3 项 · 共 33 B」；切回普通模式 → 三行恢复蓝底选中。
**2026-11-03** — 计划：撤回「卡片元数据文字（选中项）」，改为独立的「全卡头部窗口」计划
  - **为什么撤回**：v0.5.6 里做的版本只在**选中**那一张卡上显示元数据，每换一次选中就要读一遍条目；用户评估后认为「所有候选卡都能显示」才是真正有价值的形态，两者取数模型不同（前者按选中触发、后者要批量预取 + 缓存），塞在同一版里会互相将就。
  - **处理**：整个功能从 v0.5.6 撤回 —— 删掉 `Services/MetadataCardFormatter.cs`、`Services/MetadataCardService.cs`、`ViewModels/MainWindowViewModel.MetadataCard.cs`、`MetadataCardFormatterTests` 与模型上的 `MetadataCardLines`/`ShowMetadataCard`、卡片里的 ②b 文字块、三份 json 的 5 个 `MetadataCard_*` key（i18n 1443 → 1438），`ArchiveItemModelCardIconTests` 里为元数据卡加的 3 个用例一并删除；`RELEASE_NOTES.md` 对应中英两条、`docs/PLAN.md` 的 v0.5.6 表格行与该阶段验收口径里的那句话、`docs/PROGRESS.md` 的里程碑与历史索引行同步移除。
  - **新计划**：`.omo/plans/未开始/card-metadata-head-window.md`（v0.5.7，12-16h）。要点：取数不再落临时文件，改「`ExtractHeadAsync` 读条目头部 256 KB」（zip 真流式）→ 解析器改吃 `Stream`/`byte[]`；小文件（≤2 MB）整条兜底、PDF/Office/字体名/PE 版本资源落在这一档；视频 moov 在尾的走 ≤10 MB 尾段；固实 7z 整批跳过（`ExtractHeadViaFullExtractAsync` 会退化成整条解压）。覆盖从原先四族扩到音频 / 视频 / 字体 / 可执行 / PDF / Office / BT 种子 / SQLite / ISO，`AppSettings` 加 6 组开关（默认全开），UI 放「设置 → 外观 → 缩略图」第 4 张卡片；批量预取仿 `ThumbnailService`（并发 2 + 取消 + 结果缓存）。
  - **验证**：`rg MetadataCard src tests` 无残留；构建 / 测试 / `i18n`（1438）/ `check` 全绿后与撤回一起提交。
**2026-11-03** — 合并：`beta` → `alpha`（代码页切换 / 7z 批量解压 / PE 元数据 / RAR4 校验）
  - **为什么合并**：`beta` 上积了 31 个提交（v0.5.5 的除错与性能工作），`alpha` 在 v0.5.6 期间又改了同一批文件 ⇒ 越晚合并越痛，故按用户要求先合。
  - **方式**：`git merge --no-ff origin/beta`，冲突 8 个文件全部手工解决；`plans` 分支那种 cherry-pick 不适用于这里（beta 带的是产品代码，必须保留历史）。
  - **冲突解法**：`ViewModels/MainWindowViewModel.Compress.cs` 取并集（保留 alpha 的批量删除目标数组，同时采用 beta 的 `ArchiveOptions { FileNameEncoding = NameEncodingRequestKey ?? 设置值, ReadEncoding = NameEncodingRequestKey }`）；三份 `strings.*.json` 以 alpha 为底、按行级并集追加 beta 的 13 个 key（共 1443 key），并采纳 beta 的两处繁体用词修正（「驗證透過」→「通過」）；四份文档两侧全留并按日期重排。
  - **KI 撞号处理**：beta 的 `KI-010`（RAR4 分卷不做块链校验，2026-10-31 登记，本次已修复）与 alpha 的 `KI-010`（三条原地解压路径不读冲突设置，2026-11-01 登记）撞号 ⇒ 保留 beta 的编号（发布说明与进度文档都在引用），alpha 那条改号 **KI-012**，同步改 `docs/PLAN.md:145` 与本文件、`.omo/plans/已完成/progress-window-conflict-policy.md` 的引用；`docs/KNOWN_ISSUES.md` 该条补「编号说明」。**同日再合并 `main`** 时又撞一次：`main` 的 `KI-012`（安装包确认框按钮文案不可自定义，2026-11-03 登记）也在抢这个号 ⇒ 按登记先后保留 alpha 的 KI-012、把安装包那条改为 **KI-013**（只改 `docs/KNOWN_ISSUES.md`，其它文件无引用）。**后续新登记从 KI-014 起。**
  - **顺带删掉**：beta 提交 `b06ba4f6` 误带的仓库根 **0 字节 `Program.cs`**（无 `Main`、不属任何项目，删掉不影响构建）。
  - **验证**：avalonia（Release，`--no-incremental`）✅ 93.8s / 0 警告；`tests` ✅ 28.0s；`ui-tests` ✅（31 条既有 xUnit 警告）；`i18n` ✅ 1443 key；`check` ✅ 8 条守卫（含 `dialog-seam`）。
**2026-11-03** — 修复：issue #68 评论三件（RAR4 块链校验 / PKZIP 跨卷 `.z01` / 繁体用词）
  - 起因（issue #68 报告者第三轮回复）：附了真实夹具并逐张截图说明 —— ① `RAR_V4_NO_Split.rar` 末尾 ENDARC 块的 `HEAD_SIZE` 由 7 改成 6 时「WinRAR 报错 / MantisZip 不报错」；② 分卷末卷尾部字节改坏时「WinRAR 也不报错」（说明 RAR4 分卷尾部本就不校验，不能算我们的失分项）；③ `ZIP_Split` 跨卷「只列出 `.zip` 一个文件、测试不通过、不能解压」；④ 繁体「壓縮檔完整性驗證透過」应为「通過」。
  - RAR4 块链校验（`src/MantisZip.Core/Utils/RarHeaderValidator.cs`）：`ValidateVolume` 的签名分支从「RAR4 → `Unknown`」改为走 `ValidateRar4Volume`。块结构：固定头 7 字节（`HEAD_CRC(2) HEAD_TYPE(1) HEAD_FLAGS(2) HEAD_SIZE(2)`）；`HEAD_FLAGS & 0x8000` 时固定头后跟 `ADD_SIZE(4)` 数据区，`HEAD_FLAGS & 0x0100`（LHD_LARGE）时头部偏移 30 处另有 8 字节高位 `PACK_SIZE`；`HEAD_CRC` = CRC32（覆盖 `HEAD_TYPE` 起 `HEAD_SIZE-2` 字节）的低 16 位。校验项：`HEAD_SIZE >= 7`、块与数据区不越界、块头 CRC 相符、出现 `MAIN_HEAD(0x73)`、末块必须是 `ENDARC_HEAD(0x7B)`、多卷时 `MAIN_HEAD` 首卷位与 `ENDARC` 的「还有下一卷」位首尾自洽。
  - **不要复发的反直觉点**：RAR4 的 `LHD_LARGE` 是 **`0x0100`** 而不是 `0x8000`（`0x8000` 是「块后带数据区」）。最初写错，`PACK_SIZE` 被拼成天文数字，块链第一步就越界。
  - PKZIP 跨卷（`src/MantisZip.Core/Utils/ArchiveVolumeSet.cs`）：`VolumeSetKind` 新增 `ZipSpanned`；`ZipSpannedPartRegex = ^(?<root>.+)\.z(?<num>\d{2})$`；`IsZipSpanned` 要求 `.zNN` 与同名 `.zip` **互为条件**（只认一侧会把普通 zip 全当成第 1 张盘）；`TryGetVolumeBase` 让两者都指向末卷 `.zip`；新增 `EnumerateZipSpanned`（`.z01 → … → .zip`，遇缺号即停）；`FindFirstVolume` 对 `ZipSpanned` 返回末卷；`GetVolumeWatchFilter` → `<root>.*`；`VolumeFilterPatterns` 增补 `*.z01`。
  - **不要复发的反直觉点**：跨卷 ZIP 的锚点必须是**末卷 `.zip`** —— 7z.dll 收到 `.z01` 会直接报 `Extension "z01" is not a supported archive file name extension`，而中央目录与 EOCD 只存在于末卷。把四卷按顺序拼成一个大文件也不行（EOCD 里的中央目录偏移是「卷内偏移」，拼接后不重定位，SharpCompress 只能列出 0 项）。
  - 繁体用词（`src/MantisZip.UI.Avalonia/Localization/strings.zh-TW.json`）：`Status_TestOK` →「壓縮檔完整性驗證通過」、`Progress_PwdVerifying` →「密碼驗證通過，正在解壓...」；`Settings_AdaptiveMode_MultiThreaded_Hint` 的「並透過多執行緒加速」是 through 义，**保留**（文件里 `透過` 由 3 处降到 1 处）。
  - 测试：`tests/MantisZip.Tests/Utils/RarHeaderValidatorTests.cs` 新增 `Validate_Rar4SingleVolumeCorpus_IsIntact`（仓库语料 `valid-rar4.rar`）、`Validate_Rar4TruncatedCorpus_IsBroken`（`corrupt-25-rar-truncated.rar`）、`Validate_Rar4TamperedEndOfArchiveSize_IsBroken`（现场把 ENDARC 的 `HEAD_SIZE` 改 6，用测试内的 `FindRar4EndOfArchiveOffset` 走块链定位）；`ArchiveVolumeSetTests` 新增 6 例（互认条件、基名指向末卷、枚举顺序、锚点、监视过滤器、`VolumeFilterPatterns`）；`SplitArchiveTests` 新增 `Factory_RoutesZipSpannedVolumesToSevenZipEngine`（路由 + `ResolveVolumeAnchor` 落到末卷）；`ArchiveOpenDialogPatternTests` 按 `*.z01` 更新两处期望。
  - 验证：`build -Target core/-avalonia -c Release` 0 警告；`tests` 13.2s、`ui-tests` 47.8s 全绿；`i18n` 1406 key、`check` 0.5.5、`guards` 8/8。
  - 真机证据（探针工程，不入仓库）：RAR4 五份样本 `Intact`；改坏 `RAR_V4_NO_Split.rar` 的 ENDARC 头长度后 `Broken // 第 1/1 卷 块头长度非法（偏移 3434693，长度 6）`，`TestArchiveAsync` True → False；篡改分卷 part04 后从任意一卷校验都报「第 4/4 卷」；`ZIP_Split` 从 `.z01` 或 `.zip` 打开都列 1 项、`TestArchive` False → True、两侧各解出 9,388,032 字节。
  - 边界：RAR4 的**数据区内容**仍归 7z.dll 的 `Check()`（块链只看头）；跨卷 ZIP 只读（`HasVolumeSuffix` 使增删条目直接报「分卷压缩包不支持增删文件」）；`.partN.rar` 形态但其实是单卷的归档仍会被当分卷。

**2026-11-03** — 功能：卡片视图复选框 + 快捷多选 + 视图菜单布局子菜单（v0.5.6 收尾追加）
  - **背景**：v0.5.6 的复选框多选只在详情（表格）视图提供；切到平铺 / 内容行后勾选集合虽然还在，但没法继续勾；而且只能逐条点复选框，没有 Shift / Ctrl 这类快捷多选。布局切换也只有工具栏一个循环按钮，菜单里没有直达入口。
  - **勾选算法**：`Services/ThumbnailSelectionController.cs` 新增 `CheckResult(Primary, ToCheck, ToUncheck, Anchor)` 与 `HandleCheckPointerPressed(pressedItem, shift, orderedItems, anchor)` —— Shift = 锚点到该行**只加不减**地全勾（锚点不变，连续 Shift 以首次点击为起点扩缩；锚点失效则退化为只勾这一行），无修饰键 / Ctrl = 切换该行。纯函数、不改模型不碰 UI，三种布局共用。
  - **卡片视图**：`Controls/ArchiveContentView.axaml` 的平铺项与内容行左列各加一个 `CheckBox`（`IsHitTestVisible="False"`，点击交给整卡热区，否则会与卡片各切换一次互相抵消；可见性绑 `IsCheckboxMode`）；`Views/MainWindow.Thumbnails.cs` 的 `PointerPressed` 在复选框模式下改为「整卡即勾选」，用**独立锚点** `_thumbnailCheckAnchor`（与选区锚点分开，否则 Shift 连勾会把选区一起扩出去），勾完按 `SelectedEntries` 回填 `IsSelected` 同步卡片高亮。
  - **表格视图 Shift 连勾**：DataGrid 自带的 Shift 只扩行选区、不扩勾选，所以在拖拽接线的 Tunnel `PointerPressed` 里拦截。判断是否命中复选框列改为视觉树上溯（先遇 `DataGridRow` = 别的列，先遇 `CheckBox` 且 `DataContext` 是 `ArchiveItemModel` = 复选框列），因为 Avalonia 的 `DataGridCell` **不公开** `OwningColumn`（初版按列标记判断编译报 `CS1061`）。
  - **视图菜单**：`Controls/Menus/ViewMenuItems.axaml` 顶部加「列表布局」子菜单（详情 / 平铺 / 内容，当前项用 `ToggleIconBox` 打勾）与「复选框多选」开关；对应命令 `SetDetailsLayout` / `SetTileLayout` / `SetContentLayout` / `ToggleCheckboxMode` 加在 `MainWindowViewModel`，`LocalizedStrings[...]` 的 key 登记进 `UpdateLocalizedStrings` 的 keys 数组。
  - **验证**：Release `--no-incremental` 0 警告；`-Task i18n` 1430 key；`-Task check` 8 条守卫全绿；`-Task test -Target ui-tests` 45.3s 全绿（含新增 7 例）。真机（平铺布局 8 条目）：点第 1 张卡勾上、Shift 点第 4 张 → 1–4 全勾（「已选 4 项 · 共 44 B」）；切详情布局后 4 行仍勾选；详情里点 file5 再 Shift 点 file8 → 8 项全勾（「已选 8 项 · 共 88 B」）；「视图」菜单可见「列表布局 ›」与「复选框多选 ✓」。
  - **再改（同日，用户追加）：选区与勾选彻底解耦** —— 用户要「先 Ctrl/Shift 选好几行，再点其中任意一行的复选框，这几行一起变」。此前勾选是选区的镜像（勾选驱动行高亮、选区又反向回写勾选），做不到。改成两套独立状态：`SelectedEntries` 只管「复制 / 解压 / 拖拽 / 右键作用对象」，新增 `CheckedEntries`（`List<ArchiveItemModel>`，跨目录累积）作为勾选投影；`OnEntryPropertyChanged` 只维护 `CheckedEntries`，不再动选区。删掉 `CheckedSelectionChanged` 事件、`SyncCheckedFromSelection()`、`_isApplyingCheckboxSelection` 闸门，以及 `FileListGrid_SelectionChanged` 里「复选框模式直接 return」那段——选区在两种模式下都老实跟随 DataGrid。新增 `SetChecked(items, value)` 与 `ToggleCheckedForGroup(clicked, group)`（选区 ≥ 2 且包含被点项时整组设为与被点项**相反**的状态，返回 true 表示已按组处理）。表格在拖拽接线的 Tunnel 里对「无修饰键 + 命中复选框 + 成组成功」直接 `Handled`（否则 DataGrid 会把选区折叠成单选，第 12 行的 `SelectedGridItems()` 就是为这次拦截取当前行选区）；卡片视图 `ApplyCheckPointer(pressedItem, shift, ctrl, vm)` 三条路径 —— Shift 区间连勾、Ctrl 切换该卡并入 / 出选区、无修饰键先试成组切换否则单选。批量删除的 `targets` 改读 `CheckedEntries`。
  - **解耦验证（真机）**：详情视图 Ctrl 点 file2 / file3 / file4 → 点 file3 的复选框 → 三行一起打勾、「已选 3 项 · 共 33 B」，再点一次 → 三行一起取消；平铺视图 Ctrl 点三张卡 → 点第二张 → 三卡一起勾，再点一次 → 三卡一起取消而**蓝框仍在**（选区没被吞掉，`%TEMP%\g6-3cards.png` / `g7-groupuncheck.png` / `g8-groupcheck.png`）。Release `--no-incremental` 0 警告；`ui-tests` 39.8s 全绿、`tests` 17.1s 全绿；`-Task check` 全绿。
**2026-11-03** — 修复：设置窗口「默认读取代码页」下拉空白 + 压缩级别兜底
  - 现象（用户实测）：「设置里面 zip 的默认『压缩级别』和『默认读取代码页』成了空白」。
  - 根因 1（已确证，`src/MantisZip.UI.Avalonia/ViewModels/SettingsWindowViewModel.cs`）：`ReadNameEncodingOptions` 当时是计算属性 `=> NameEncodingOption.BuildDefault()`，每次读都返回**新列表、新实例**；而 `NameEncodingOption` 是 **class**（引用相等），`Option` 是 **record**（值相等）。ComboBox 的 `SelectedItem` 是用 `Equals` 在 `ItemsSource` 里找项的 ⇒ class 型的选中项永远找不到实例，被清成 null ⇒ 空白。
  - 修法 1：`ReadNameEncodingOptions` 改成稳定的 `ObservableCollection<NameEncodingOption>`，在 `PopulateComboOptions()` 里 `Clear()` 后填充、在 `SetSelectedOptions()` 里按「当前选中项的键 → 设置里的键」重选（切换语言会重建集合，不重选同样空白；也不能直接用设置值覆盖，否则会丢掉用户尚未保存的选择）；删掉 `OnCultureChanged` 里已无意义的 `OnPropertyChanged(nameof(ReadNameEncodingOptions))`。
  - 根因 2（压缩级别，防御性修复）：`SelectedDefaultLevelOption = DefaultLevelOptions.FirstOrDefault(o => o.Value == DefaultLevel.ToString())` —— 设置里若存着不在预设档位（0/3/5/9）里的旧值，`FirstOrDefault` 返回 null ⇒ 同样空白。
  - 修法 2：新增 `internal static Option? FindClosestLevelOption(IReadOnlyList<Option> options, int level)`，找不到精确档位时退到数值最接近的档位，保证永远有选中项。
  - 回归测试 `tests/MantisZip.UI.Avalonia.Tests/SettingsOptionWiringTests.cs`：① `EverySelectedOption_IsContainedInItsOptionsCollection` —— 反射遍历所有 `Selected*Option` ↔ 对应 `*Options`，用 `Equals` 判断包含、一次列出全部违规项（该判据等价于「ComboBox 会不会显示空白」）；② `LevelFallback_PicksClosestOption`（4→3、8→9、12→9、-5→0、5→5）与 `LevelFallback_WithoutNumericOptions_ReturnsNull`。
  - 验证：avalonia（Release）0 警告；`ui-tests`（全量、`--no-build`）42.1s 0 警告；`tests` 17.7s（2 条存量警告）；`check` 0.5.5、`guards` 8/8。
  - 排查记录：headless 里 `SettingsWindow` 的页签内容不会被实例化到可视树（`Measure`/`Arrange` + `RunJobs` 后 `GetVisualDescendants().OfType<ComboBox>()` 仍为 0），所以「绑对了但界面看不见」这类问题只能用 VM 层合同断言兜住。
**2026-11-03** — 功能：手动代码页改为「真强制读取」，写回仍按包声明编码
  - 起因（用户实测提问）：「打开一个有中文的压缩包，如果我故意切换到错误的代码页，是不是应该显示乱码？」实测确认此前不会 —— `SharpCompress` 只要条目名带 bit 11（UTF-8 标志位）就一律按 UTF-8 解，`ArchiveEncoding.Default` 被忽略，所以手动选的编码对「新式包」完全无效。
  - 根因与关键事实：`SharpCompress.Common.ArchiveEncoding` 除 `Default` 外还有 **`Forced`**（反射确认成员：`Default`/`Password`/`UTF8`/`Forced`/`CustomDecoder`）。实测 `new ReaderOptions { ArchiveEncoding = new ArchiveEncoding { Default = gbk, Forced = gbk } }`：UTF-8 标志位的包 → `涓枃鏂囦欢.txt`（乱码），GBK 老包 → 正确 ⇒ 只有 `Forced` 能盖过 bit 11。
  - 修法 1（`src/MantisZip.Core/Engines/ZipEngine.Open.cs`）：显式编码分支里同时设 `Default` 与 `Forced`，注释写明「选错就该看到乱码 —— 那正是让人确认『这个包不是这个编码』的依据」。
  - 修法 2（`src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs`，用户拍板「强制生效，但写操作仍用真实编码」）：删除条目的 copy-mode 快路径改为「双列目录」—— `displayNames`（按用户手选编码，用来判断用户点的是哪一条）与 `realNames`（按包声明编码，用来重写中央目录），keep 集按**序号**对应，避免在两种解码结果间做字符串映射（手选错编码时映射会丢信息）；抽出私有 `ListEntryNamesForDelete(archivePath, password, fileNameEncoding)`。
  - **不要复发的反直觉点**：`encoding` 只作用于**新增条目**的名字；已有条目的名字是从中央目录原样拷贝的原始字节（`src/MantisZip.Core/Utils/ZipBinaryRewriter.cs:40-42` 的 `CdEntry.RawFileNameBytes` 注释）。所以 add 路径不需要也不应该按 `declaresUtf8` 改编码 —— 一度这么改，被 D 编码锁测试 `ZipEngineTests.AddToArchiveAsync_ExplicitGbk_WritesCjkNameAsGbk_WithoutUtf8Flag`（`tests/MantisZip.Tests/Engines/ZipEngineTests.cs:520`）挡住：显式 `FileNameEncoding="gbk"` 时新条目必须以 GBK 字节写入且不置 bit 11。同理删掉了「把乱码目录名翻回真实目录名」的 `TranslateEntryBasePath` —— 新增条目的目录前缀必须和写入编码自洽。
  - 修法 3（预览走同一编码）：`src/MantisZip.UI.Avalonia/Services/PreviewService.cs` 的 `ClassifyPreviewByMagicAsync` / `ClassifyPreviewByMagicWithHeadAsync` / `LoadPreviewContentAsync` / `ExtractToTempAsync` 与私有 `LoadTextHeadAsync` 各加 `string? fileNameEncoding = null` 并透传给 `ArchiveEntryExtractor`；`MainWindowViewModel.Preview.cs` 三处调用补 `NameEncodingRequestKey`，否则手选代码页下预览会「条目找不到」。
  - 测试：`tests/MantisZip.Tests/ZipNameEncodingTests.cs` 新增 2 例 —— `ListEntriesAsync_Utf8FlaggedArchive_ForcedWrongCodePage_ShowsMojibake`（`CreateUtf8FlaggedZip` 用 `ZipFile.Open(Create)` 造带 bit 11 的包，断言 auto 得原名、`gbk` 时名单不同且不含原名）与 `DeleteEntries_Utf8FlaggedArchive_WithForcedWrongCodePage_KeepsSurvivingNamesIntact`（按乱码名删一条，再用 auto 列，断言存活名字仍是原文且无 U+FFFD）。
  - 验证：core（`-t:Rebuild`）与 avalonia（Release）0 警告；`tests` 10.4s、`ui-tests` 42.2s 全绿；`i18n` 1406 key、`check` 0.5.5、`guards` 8/8。
  - 边界：7z/RAR 的条目名是 UTF-16 / 固定编码，本机制只对 ZIP / TAR / GZ 生效（控件在这两种格式上置灰）。

**2026-11-02** — 功能：缩略图卡片外观设置 + 清晰度修正（v0.5.6 收尾追加）
  - **背景**：平铺/内容布局的卡片外观是写死的（128 px、无边框、透明区域露出列表底色）。用户提出：能否加外边框（白底图贴在浅色背景上分不清边界）、带透明通道的图能否改垫纯色底；追加要求是垫色要能自选、外边框默认关、尺寸也要可调。随后又报 `.ico` / `.svg` 的缩略图「用最低分辨率放大，很模糊」。
  - **设置项（资源注入，不碰解码与模型）**：`AppSettings` 四个字段 `ThumbnailShowBorder`(false) / `ThumbnailUseTransparency`(true) / `ThumbnailBackdropColor`("#FFFFFF") / `ThumbnailSize`(128)；`App.Theming.ApplyThumbnailStyle()` 把它们翻成五个资源键（`ThumbnailCardBorderThickness` / `ThumbnailCardBackdropBrush` / `ThumbnailCardSize` / `ThumbnailTileItemWidth` / `ThumbnailTileCellWidth`），`ArchiveContentView.axaml` 的卡片改 `Border` 包 `Panel`、宽高边框背景全 `DynamicResource`，平铺 `WrapPanel ItemWidth` 与项宽、内容行首列 `Auto` 一并资源化。设置保存后 `App.RefreshThumbnailStyle()` → `ThumbnailStyleChanged` 事件 → 主窗 `ReloadThumbnailsForStyleChange()`，即时生效不重启。
  - **尺寸参数化**：`ThumbnailService` 加 `DefaultThumbnailSize` 常量与构造器 `thumbnailSize` 形参，解码 / SVG 渲染 / 缩放 / 缓存键全链路带尺寸（键 `archivePath|entryPath|size`，来回切档不重复解码）；主窗口按 `_thumbnailServiceSize` 比较重建服务。
  - **设置窗**：「外观」下新增「缩略图」子页签三张卡片（外边框开关 / 垫纯色底开关 + 取色 / 尺寸三档 ComboBox），保存写回四个字段；11 个三语 key（总数 1423）。
  - **清晰度修正 1（`.ico`）**：原先卡片的 `.ico` 走 `IcoIconHelper.ExtractIcon(bytes)`——那是为列表行图标设计的「挑最接近 16×16 的帧」，16px 帧铺满 128px 卡片必然糊。改为 `ExtractIcon(bytes, preferredSize)` 并把挑帧判据从**面积差**改成**边长差**、目标 **160**：帧集合只有 {16,256} 时，按面积差对 128 会挑到 16（16128 vs 49152），按边长差对 160 才会挑 256（96 vs 144）。用户对这条的判断是对的，但只改数字不改判据没用——临界点要 `T > 181`。
  - **清晰度修正 2（`.svg`）**：`RenderSvg` 原先复用了位图规则「小图不放大」，而 SVG 的 `CullRect` 是自身坐标系（`viewBox="0 0 24 24"`）⇒ 按 24px 渲染再拉伸。改用 `ScaleToSize(w, h, longestSide)`，矢量一律重绘到最长边 128。
  - **清晰度修正 3（兜底图标）**：不支持缩略图的类型（目录、视频等）卡片里是 16px 系统小图标放大。新增 `Win32IconProvider.GetLargeFileIcon/GetLargeFolderIcon`，走 `SHGetImageList` 的 Jumbo(256) → ExtraLarge(96) → Large(48) 依次尝试，卡片按 96px 显示；`ArchiveItemModel` 加 `LargeIconSource` + `ShowLargeIcon`/`ShowSmallIcon`（缩略图或文字卡晚到时自动让位）。非 Windows 返回 null 保持原样（SkiaSharp 图标按 16px 绘制，拉伸更糊）。
  - **踩坑**：①`SHGFI_SYSICONINDEX` 是 `0x4000`，第一版写成 `0x40000`（未定义位被 Shell 静默忽略）⇒ 所有类型都返回索引 0 = 通用白页图标，真机截图六张卡全是空白页。②Avalonia 12 的 `Avalonia.Controls.ColorPicker` **没有 `ColorPickerButton`**（只有 `ColorView`/`ColorSpectrum`/`ColorSlider`/`ColorPreviewer`/`ColorPicker` flyout），取色改为 `Button` + `Button.Flyout` 内嵌 `cp:ColorView`，按钮内容显示当前色值。③用 `git cat-file -p HEAD:<path>` 取原始 json 内容时它已带 U+FEFF，再用 `UTF8Encoding($true)` 写回会变成**双 BOM**（`EF BB BF EF BB BF`），`LocalizationManager` 静态构造直接 `JsonException: '0xEF' is an invalid start of a value`，4 个用例连带失败。
  - **验证**：Release `--no-incremental` 0 警告；`ui-tests` 38.9s 全绿、`tests` 全绿；`-Task i18n` 1423 key、`-Task check` 版本 0.5.6 六处 / 1423 key / 8 守卫全绿。真机（`settings.json` 置 `FileListLayoutMode=1`、边框开、垫色 `#FFF2D5`、尺寸 160）：卡片 160px + 1px 边框 + 透明图周围米色垫底 + 文字卡同底色，四项全生效；`.ico` 与 `.svg` 卡片清晰度前后对比（4× 放大：糊边光晕 → 锐利），兜底大图标（文件夹/PDF/视频/音频/exe）96px 清晰。
  - **设置窗实图（2026-11-02 补）**：`docs/images/version/v0.5.6/ThumbnailCardSettings.png` — 左侧「外观」、顶部三个子页签（常规 / 缩略图 / 进度窗口），缩略图页三张卡片（外边框开关、透明背景图垫底色 + 色块、尺寸下拉）排版正常，默认值「外边框关 / 不垫底色 / 中（128 px，默认）」与设计一致。拍摄办法：临时 `MZ_SHOT_THUMBNAIL_TAB=1` 钩子自动打开设置窗并预选页签，截完 `git checkout` 撤销。

**2026-11-02** — 功能：主窗口列表复选框多选（v0.5.6 最后一项）
  - **背景**：#37 的第三件事「与主窗口文件列表统一」此前只统一了交互范式，主窗口列表本身没有复选框列。DataGrid 默认 `SelectionMode=Extended`，Ctrl/Shift 本来能多选，但那是「临时选区」——滚动、切目录、点别处就丢；用户要的是「持久累积」的勾选语义，且批量删除当时只支持单条（`DeleteFiles` 只看 `SelectedEntry`）。
  - **状态归属**：`SelectedEntries`（`List<ArchiveItemModel>`）仍是唯一事实源，`ArchiveItemModel.IsChecked` 是它的镜像。`OnEntryPropertyChanged` 只认 `IsChecked`，在 `_syncingSelection` 闸门外增删 `SelectedEntries` 并触发 `CheckedSelectionChanged`；`SyncCheckedFromSelection()` 反向把 Ctrl/Shift 选区写回勾选；`RestoreCheckedState()` 在 `PopulateEntries()` 重建实例后按 `FullPath` 还原（跨目录/跨筛选保持的唯一办法，因为条目模型不是常驻对象）。
  - **复选框列**：`ArchiveContentView.axaml` 的 `DataGrid.Columns` 首列插 `DataGridTemplateColumn Width="30" Tag="Checkbox"`；工具条加 `ToggleButton`（`IconCheckmark`）绑 `IsCheckboxMode`，右键菜单加「全选可见 / 反选 / 清空勾选」（均 `IsVisible="{Binding IsCheckboxMode}"`），状态栏右侧加 `CheckedSummary`（「已选 N 项 · 共 X」）。
  - **批量删除**：`DeleteFiles()` 的 `targets` = 复选框模式且勾选非空时取 `SelectedEntries`，否则退回单条 `SelectedEntry`；路径去重后一次 `DeleteEntriesAsync`，`deletePaths.Count > 1` 用新 key `Confirm_DeleteMultipleFmt(count, size)` 弹一次确认，完成回调里先 `ClearCheckedCore()` 再刷新列表。
  - **三个真 bug（都是静默/崩溃级）**：①`DataGridColumn` 不是 `Control`、不在视觉树上、不继承 DataContext ⇒ 列上的 `IsVisible="{Binding IsCheckboxMode}"` 永远不解析，列一直显示；改 code-behind `ApplyCheckboxColumnVisibility()` 按 `Tag` 匹配切 `IsVisible` 与 `DisplayIndex`。②`ApplyColumnStates` 回放会把新列顶到末尾并置隐藏（日志实测 `visible=True columns=7` → 回放后 `vis=False idx=6`）；修法是在回放字典构建时 `continue` 跳过 `Tag == "Checkbox"` 的列，并把首次显隐调用移到 `ApplySavedLayout()` 之后。③勾选集合可跨目录，而 DataGrid 只装当前目录条目 ⇒ `OnCheckedSelectionChanged` 把外部条目塞进 `SelectedItems` 直接抛 `ArgumentException: The item is not contained in the ItemsSource`（.NET Runtime 事件日志 12:52:03，`0xe0434352`，进程终止）；修法是先 `new HashSet<ArchiveItemModel>(vm.CurrentEntries)` 再只回填可见项。同时 `FileListGrid_SelectionChanged` 在复选框模式下**直接 return**（否则按选区重建集合会清掉跨目录勾选），`RestoreCheckedState()` 末尾主动触发 `CheckedSelectionChanged` 让新目录的 DataGrid 选区跟上。
  - **偏差**：计划 T5 原要求设置页也给开关，实际**跳过**——工具条开关即入口，`AppSettings.FileListCheckboxMode` 已有运行时消费者，规则 23 的 `settingswiring` 守卫可过。
  - **验证**：Release `--no-incremental` 0 警告；`ui-tests` 41.1s 全绿、`tests` 10.3s 全绿；i18n 1412 key；真机（`mz-cb.zip`：`sub/c.txt`、`sub/d.txt`、`a.txt`、`b.txt`）勾 a+b → 进 sub 勾 c → 回根仍「已选 3 项 · 共 14 B」且不崩；点删除**只弹一次**「将删除选中的 3 个条目（共 14 B）」，确认后包内只剩 `sub/`、勾选态清空、状态栏摘要消失。
**2026-11-02** — 功能：文件列表缩略图查看方式（v0.5.6 第一项）
  - **背景**：列表只有 DataGrid 一种形态，图片、文本、可执行文件全是一行文字 + 16px 图标，「看得见内容」这件事只发生在右侧预览面板。
  - **三态布局**：`Models/FileListLayoutMode.cs`（`Details = 0 / Tile = 1 / Content = 2`）+ `AppSettings.FileListLayoutMode` 持久化；工具栏一个按钮（`CycleLayoutModeCommand`，图标 `IconThumbnails`）循环切换，`LayoutModeLabel` 随语言刷新；Details → 原 `FileListGrid` 加 `IsVisible`，Tile/Content → 两个 `ScrollViewer`（`TileLayoutScrollViewer` / `ContentLayoutScrollViewer`）互斥显示，三者都挂在 `Controls/ArchiveContentView.axaml` 的 `Grid.Row="2"`。
  - **内容卡三档**：`StaticResource ThumbnailContentCard` 一个 128×128 `Panel` 三态叠放 —— ①`ThumbnailSource` 非空 → 真缩略图（`Stretch="Uniform"`，不放大）；②`TextSnippet` 非空 → 文字卡（`FontSize 11` + `CharacterEllipsis`，最多 150 个文本元素）；③`!HasThumbnailContent` → `IconSource` 32×32 居中（16px 图标放到 48 会发虚）。
  - **服务层**：`Services/ThumbnailCache.cs`（LRU 300；`ThumbnailResult(Bitmap?, string?)`；并发去重用 `ConcurrentDictionary<string, Lazy<Task<...>>>` —— `GetOrAdd` 的 valueFactory 在竞争下可能被调两次；缓存 key = `archivePath + "|" + FullPath`，否则不同包同名条目会串图）+ `Services/ThumbnailService.cs`（128px / 8MB 上限 / 并发 4 / 固实 7z 跳过 / 会话密码；`.ico` 走 `IcoIconHelper`、`.svg` 走 Svg.Skia；`ClassifyKind` 与 `TruncateTextSnippet` 为纯静态便于单测）+ `Services/ThumbnailSelectionController.cs`（单选 / Ctrl 增删 / Shift 范围；Shift 优先；Ctrl 移除时 Primary 落到剩余首项）。
  - **交互接线**：新建 `Views/MainWindow.Thumbnails.cs`（`partial class MainWindow`，563 行）—— 按 `x:Name` 找到两个 ScrollViewer 后程序化订阅（Tunnel 的 Pressed/Moved/Released + KeyDown/ContextRequested/DoubleTapped）；`HitTestArchiveItem` 沿视觉树找 `Control { DataContext: ArchiveItemModel }`；拖拽管线（覆层 / 状态光标 / OLE 拖拽 / 落点解压）从 DataGrid 抽成 `StartFileDragAsync(...)` 供两模式共用；`Views/MainWindow.axaml.cs` 1707 → 1548 行。
  - **选择同步**：控制器结果写回前先置 `_isApplyingThumbnailSelection`，再写 `SelectedEntry` / `SelectedEntries`，最后**遍历 `CurrentEntries` 全量**置 `IsSelected` —— 否则隐藏的 DataGrid 会用单选回写盖掉多选，且残留高亮会留在切走的项上。
  - **为什么不用 `ItemsRepeater`**：Avalonia 12.1.2 的 `Avalonia.Controls.dll` 里 `ItemsRepeater` / `UniformGridLayout` / `StackLayout` 三个类型都不存在（XAML 报 `AVLN2000`），NuGet 的 `Avalonia.Controls.ItemsRepeater` 最高只到 12.0.0 ⇒ 不加包，Tile 用 `ItemsControl` + `WrapPanel`（`ItemWidth="144"`）、Content 用 `ItemsControl` + `Vertical StackPanel`。代价是无 UI 虚拟化（超大目录一次性实例化全部项容器），缩略图靠服务侧并发 4 限流兜底。
  - **行为变化**：Details 里 Enter 现在与双击一致（文件也提取并打开），因为任务书要求「Enter = 双击行为」。
  - **i18n**：`Toolbar_LayoutMode` / `LayoutMode_Details` / `LayoutMode_Tile` / `LayoutMode_Content` / `LayoutMode_CycleTip`（i18n 1406 key）；Content 行的元数据标签复用既有 `DataGrid_Size/Compressed/Ratio/Modified`（计划里说的 `Metadata_Key_*` 三份 json 都不存在）。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/ThumbnailTests.cs` 47 例（分类映射 23 / 文本截断 7 / 缓存 7 / 选择控制器 10）。
  - **真机验收**：`%TEMP%\mz-thumb.zip`（png / jpg / ico / txt / md / csv / svg / exe 各一）—— Tile 卡片显示真缩略图 + 文字卡 + 图标兜底；Content 行显示 128px 卡 + 名称 + 大小/压缩后/压缩率/修改日期；Details 与改动前一致；点布局按钮循环并落盘（重启保持）。
  - **追加修复（同日）：缩略图卡里 `.ico` / `.svg` 糊成一片** —— 卡片里的 ico 看着像 16px 小图放大、svg 边缘发毛。两个独立根因：①`ThumbnailService.DecodeImage` 对 `.ico` 直接调 `IcoIconHelper.ExtractIcon(bytes)`，而那个重载是为列表行图标写的「挑最接近 16×16 的帧」，128 的卡片拿 16 帧铺满必然糊；②`RenderSvg` 用 `ScaleToThumbnail`（位图规则：小图不放大），而 SVG 的 `CullRect` 是它自己的坐标系（`viewBox="0 0 24 24"`），于是按 24px 渲染再显示到 128 —— 等于低分辨率放大。修法：`IcoIconHelper.ExtractIcon` 增加 `preferredSize` 参数（默认 16 保持列表行为，兜底的 `DecodeViaIcoParser` 也一并透传目标值），缩略图不再传 128 而是传 `ThumbnailService.IcoThumbnailPreferredSide = 160`；`RenderSvg` 改用新的 `ScaleToSize`，矢量**一律重绘到最长边 128**（矢量放大无损失，所以这里反过来允许放大），位图仍走「小图不放大」。
  - **同处再修：ico 挑帧从「面积差」改成「边长差」，目标从 128 提到 160** —— 第一版按面积差找最接近 128 的帧，遇到老图标「只有 256 与 16 两帧」时反而选中 16（面积差 16128 vs 49152），放大到 128 更糊。改成按**边长差**（`Math.Abs(Math.Max(width, height) - preferredSide)`）并把目标提到 160 后，256 差 96、16 差 144 ⇒ 选中 256 帧缩到 128，清晰。原则：**宁可拿大帧缩小，也不要拿小帧放大**。新增 3 条用例（160 选 128 帧、只有 {16,256} 时选 256、只有 {16,48} 时取 48）。
  - **再修：卡片兜底图标改用系统大图标（96px）** —— 目录 / 视频 / 音频 / exe 等没有缩略图的条目，卡片里显示的是 16px 图标拉伸到 32px，又小又糊。根因是 `Win32IconProvider.GetIconFromShell` 一直用 `SHGFI_SMALLICON`（16px，列表行够用，卡片不够）。修法：新增 `Win32IconProvider.GetLargeFileIcon/GetLargeFolderIcon`，走 `SHGetFileInfo(SHGFI_SYSICONINDEX)` + `SHGetImageList` 依次取 Jumbo(256) → ExtraLarge(48) → Large(32) 档，`IImageList.GetIcon` 拿 HICON 转位图并缓存；`IconService` 与 `ArchiveItemModel.LargeIconSource` 透传；卡片新增 `ShowLargeIcon`（96px）/`ShowSmallIcon`（16px 原尺寸，仅非 Windows 或取不到大图标时）两态。踩坑：`SHGFI_SYSICONINDEX` 是 `0x4000`，我第一版写成 `0x40000`（未定义位，被 Shell 忽略 ⇒ 所有类型都返回索引 0 = 通用白页图标），真机一眼看出「全是空白页」才定位到。
  - **已知改进口子**：VM 每包 `new ThumbnailService` 且不传共享 `ThumbnailCache`（切目录丢缓存）；Tile/Content 无虚拟化；ICO 无缓存（筛选输入每敲一个字会重读最多 20 个 ico）。
**2026-11-02** — 功能：压缩包内 `.ico` 显示自身图标（v0.5.6 第三项）
  - **背景**：包内 `.ico` 一直是通用图标。原因有两条：引擎的「图片」扩展名白名单只有系统已注册的位图格式；`ArchiveItemModel.IconSource` 由 `ArchiveFormatHelper` 按扩展名决定，`.ico` 落到通用文件图标。
  - **实现**：新增 `src/MantisZip.UI.Avalonia/Services/IcoIconHelper.cs`（`ExtractIcon(byte[])`：校验 ICONDIR（reserved=0 / type=1 / count>0 / 目录完整）→ 按 `Math.Abs(w*h - 256)` 选最接近 16×16 的帧（宽高字节 0 视作 256）→ 把该帧重打包成 `6+16+frameLen` 单帧 ico 交 `new Bitmap(stream)`；失败回退 `IcoParser.ExtractFrames(byte[])` 逐帧解码挑面积最接近 16×16；非法输入一律 `null` + 一行 `App.DebugLog`，不抛异常）+ `Services/IcoIconLoader.cs`（`Task.Run` 内逐条 `ArchiveEntryExtractor.ExtractEntryToMemoryAsync(..., maxBytes: 2MB, ...)` → `ExtractIcon` → `Dispatcher.UIThread.Post` 赋 `IconSource`；`MaxIcons = 20`；取消静默返回）。
  - **接线**：`MainWindowViewModel.Navigation.cs` 的 `PopulateEntries()` 在 `EntriesRefreshed` 之后调 `ReloadOwnIcoIcons()`（列表先显示通用图标、首帧不阻塞），每次先 Cancel/Dispose 旧 `CancellationTokenSource`；`ClearArchiveInternal()` 里取消并释放。`IcoParser.ExtractFrames(string)` 拆成「读文件 → 委托」，新增 `ExtractFrames(byte[])` 重载（纯加法）。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/IcoIconHelperTests.cs` 6 例（单帧 16×16 PNG-ICO、多帧选 16×16、目录项宽高 0 → 256、空/4 字节/裸 PNG 全 `null`、count=0、偏移越界）。
  - **真机验收**：`%TEMP%\mz-ico.zip`（`App.ico` 64.64 KB + `zip.ico` 67.94 KB + `readme.txt`）打开后两个 ico 显示各自图标、txt 仍为通用图标。
  - **已知风险**：无缓存，`PopulateEntries()` 在筛选输入时也会跑 ⇒ 每敲一个字会取消上一批并重读最多 20 个 ico（后续可按包内条目集合缓存）。

**2026-11-02** — 功能：骨架态实时进度计数（v0.5.6 第二项）
  - **背景**：压缩设置窗右侧预览树在后台扫描大目录时，根节点只有静态「加载中…」，用户看不到任何进展。
  - **实现**：`Services/ResultPreviewService.cs` 的 `BuildSourceSubtree` 增加可选 `IProgress<SkeletonProgress>?`；`SkeletonCounter` 按引用共享（`AddFile(long size)` → `FileCount++ / TotalSize += size / Report`），`BuildDirectoryNode` 递归透传，被过滤的文件不计数。`Models/PreviewTreeNode.cs` 新增 `CurrentSkeletonProgress`（Equals 去抖，同时通知 `CurrentSkeletonProgress` 与 `DirectoryInfoText`），`DirectoryInfoText` 在有进度且 `FileCount > 0` 时显示 `Preview_Result_SkeletonProgress`。
  - **为什么三处偏离计划**：①累计器必须按引用共享 —— 计划写的「按值传累计器」会让兄弟目录各自重数、数字来回跳；②不能用 `Progress<T>` —— 它每次 `Report` 都 Post 到 UI 线程，几万文件会把队列塞满，改为同步写字典的 `SkeletonProgressSink` + `DispatcherTimer`（500 ms）拉取；③必须多一张「源路径 → 屏上节点」表 —— 浅层子树的节点是直接 `Children.Add` 挂进树的，不缓存实例就找不到要更新的对象。
  - **接线**：`ViewModels/CompressSettingsViewModel.cs` 维护 `_skeletonProgressTrackers` / `_skeletonProgressTargets` / `_skeletonProgressLock` / `_skeletonProgressOwnerVersion`（版本守卫，预览重建后旧扫描的进度不会写进新树）；Phase B 前 `StartSkeletonProgress(version)`，外层 `finally` 里按版本 `StopSkeletonProgress()`；`Dialogs/CompressSettingsWindow.axaml.cs` 的 `OnClosed` 也停一次。
  - **i18n**：`Preview_Result_SkeletonProgress`（三语：「加载中 {0} 个文件，{1}」/ "Loading {0} files, {1}" /「載入中 {0} 個檔案，{1}」），并在 `MainWindowViewModel` 的 keys 数组登记。
  - **测试**：`CompressPreviewProgressiveTests` 5 例（跨兄弟目录累计单调不减、过滤文件不计、无 sink 行为不变、有/无进度文案、`(0,0)` 回退静态文案）。
**2026-11-02** — 计划：进度窗口「文件冲突自动处理」控件（TeraCopy 式）设计立项 + 可交互原型
  - **需求**：用户提出「模仿 TeraCopy，在 `ProgressWindow.axaml` 里加一个设置文件冲突自动处理的控件」，先讨论再动手。定口径：① 运行中随时切换、立即生效；② 解压 + 压缩都要；③ 保留现有 `ConflictDialog`（默认「询问」仍弹窗）；④ 实例级不回写全局设置；⑤ 布局 = 信息区首行与「少 / 中 / 完整」同排。
  - **勘察结论**（决定可行性的两条）：① 引擎**每个冲突都重读**一次策略（`Utils/FileConflictHelper.cs:24,72`），所以「运行中改策略、对之后的冲突立即生效」引擎侧天然成立、不用动引擎；② 但策略在进引擎前被 `SelectedItemsExtractService.CreateExtractOptions`（`:127`）烤成 `ArchiveOptions` 快照，进度窗口拿不到引用 —— 只在 XAML 加控件会变成「点了没反应」的死开关（规则 23 事故原型）。解压三引擎全部经 `FileConflictHelper` 这一个决策点；压缩是另一条链（`Core/Services/CompressService.cs:453` 按**输出包**判定一次，枚举是 `Overwrite/Add/Rename/Cancel`），`CompressFlow.CreateResolver`（`:123`）前端可直接挂实时源。
  - **设计**：Core 只加一个可选 `ArchiveOptions.ConflictActionProvider`（默认 `null`，不传与旧行为逐字节一致）——不用「恒 Ask + resolver 自行决定」，否则每个冲突都要构建 `FileConflictInfo`（含 `GetUniquePath` 目录探测）。解压侧 live 模式 = `Ask` + provider + resolver，**下拉成为唯一事实源**：勾「应用到全部」时把下拉同步成该动作（用户可见可改回），闭包记忆降级为退路。压缩侧 `CreateResolver` 加可选 `livePolicy`，不改 Core。两侧暂停恢复后先查下拉，避免「暂停后改策略再继续又重弹」。能力位与接线同源（不接线就传 `None` 隐藏），杜绝死开关。
  - **布局定稿（2026-11-02）**：信息区 `Border` 内首行改 `Grid(Auto,*,Auto)`——左「少 / 中 / 完整」、右「冲突时: 下拉」。**不新增 `RowDefinition`**，`RootGrid` 保持 7 行、Toast `RowSpan` 不变（比独立行少改两处、省约 28px 高度）；500px 最小宽度下允许折成两行。信息区底色是 `ThemeSplitterBgBrush`，ComboBox 需显式 `ThemeSurfaceBgBrush` 背景。
  - **附带发现 → KI-012**：`ExtractArchiveHere` / `ExtractArchiveToName` / `SmartExtract` 三条「原地解压」路径调用 `ExtractService.ExtractAsync` 时不传 `ArchiveOptions`（`ViewModels/MainWindowViewModel.Extract.cs:59,104,325`），引擎回落默认 `Overwrite` —— 即使设置成「询问」也恒静默覆盖，从不读 `AppSettings.FileConflictAction`。已按规则 21 登记 KI-012（阻塞类型「等计划」，复评条件 = 本计划 Phase 3 落地），并由 Phase 3 顺带修复。
  - **产出**：`.omo/plans/已完成/progress-window-conflict-policy.md`（现状坐标 / 4 条口径 / 数据流 / Core 改动 / 解压+压缩接线 / 入口矩阵 / 12 条手工验收 / 风险表 / 5 阶段任务 / 待确认项）、`docs/prototypes/progress-window-conflict-policy.html`（可交互原型：三种布局可切换、解压 6 档 / 压缩 5 档、弹窗与「应用到全部」联动、运行中切换、暂停改策略、800/500px 宽度对照）、`docs/PLAN.md` B 档登记、`docs/KNOWN_ISSUES.md` KI-012。
  - **状态**：仅设计阶段，**未改任何产品代码**（在 `plans` 分支完成，遵守规则 19）；开工时切 `alpha`，从 Phase 1（Core `ConflictActionProvider`，约 1h）开始。
**2026-11-02** — 修复：代码页按钮恒灰 + TAR/GZ 的 auto 检测补 ANSI 回退
  - 现象：用户实测「不论我打开什么文件，那个按钮都是禁用的」。
  - 根因：`CanChangeNameEncoding` 依赖 `IsArchiveLoaded`，但唯一一处 `OnPropertyChanged(nameof(CanChangeNameEncoding))` 在载入成功分支里、位于 `IsArchiveLoaded = true` **之前**（`src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:1289` 通知，`:1327` 才置 true）。XAML 绑定第一次取到 false，此后再没有通知 ⇒ 按钮永久置灰。单元测试直接读属性，所以看不见这个缺陷。
  - 修法：`partial void OnIsArchiveLoadedChanged(bool value)` 里补 `OnPropertyChanged(nameof(CanChangeNameEncoding))`（与原有的 `CanDeleteEntries` 通知同处）；新增回归用例 `LoadingArchive_NotifiesCanChangeAfterIsArchiveLoaded` —— 订阅 `PropertyChanged`，断言通知到达那一刻 `IsArchiveLoaded` 已经是 true（这条才能挡住同类回归）。
  - TAR/GZ 的 auto（用户把决定权交给我）：此前 auto 一律按 UTF-8 解，GBK 命名的 tar 必然乱码。改为「先按 UTF-8 解一遍 → 条目名里出现替换字符 U+FFFD → 用系统 ANSI 再解一遍 → 重试干净才采用并把该编码回传」；`onEncodingResolved` 的调用挪到解完之后，否则回传不到重试后的实际编码。抽出 `CreateTarReaderOptions` / `ReadTarItems` / `HasReplacementCharacter` 三个私有静态方法，解析异常仍然向上抛（损坏包不能被静默当成空包）。
  - 为什么只做一次 ANSI 重试、不做多编码打分：TAR 没有 ZIP 的 bit 11 可依据，唯一信号就是「解出来是不是合法 Unicode」。一次重试足以覆盖中文 Windows 上的老包；再猜更多编码反而可能拿错的编码去写（读写共用同一个键），把包改坏。
  - 测试：新增 `tests/MantisZip.Tests/TarNameEncodingAutoTests.cs` 2 例（GBK 命名 tar 的 auto 回退到 ANSI 且回传键正确 / UTF-8 命名的 tar 保持 UTF-8）。
  - 验证：core 与 avalonia（Release，`-t:Rebuild`）0 警告；`tests` 13.8s、`ui-tests` 40.8s 全绿。
**2026-11-02** — 样式：主工具栏代码页控件改为「地球图标 + 文字按钮 + 检测徽章」（按用户实测反馈）
  - 起因：首版做成工具栏 `ComboBox`，用户实测提三点 —— ① 与工具栏其它「图标 + 文字」按钮不一致；② 打开 7z 时整个控件消失，工具栏随之抖动；③ 看不到本次实际生效的编码。
  - 改动：`src/MantisZip.UI.Avalonia/Views/MainWindow.axaml` 的 `ComboBox` 换成 `Button Classes="ToolbarButton"`（`x:Name="NameEncodingButton"`）+ `MenuFlyout`，内容为 `Grid 22×22` 的地球图标（`IconGlobe`）+ 右下角徽章 `Border`（`Background=ThemeAccentBrush`、`TextBlock FontSize=8`、`Foreground=ThemeTextOnAccentBrush`）+ 文字行（`Classes="ToolbarButtonLabel"` 绑 `NameEncodingDisplay`）；`IsEnabled="{Binding CanChangeNameEncoding}"` 取代原来的 `IsVisible`，7z/RAR 等不适用格式**置灰而不隐藏**。
  - 菜单为什么在 code-behind 现建：选项文案要随语言变、当前项要打勾、「其他代码页…」要传命令参数 —— `RebuildNameEncodingMenu()` 每次 `flyout.Items.Clear()` 后按 `vm.NameEncodingOptions` 逐个建 `MenuItem`（`ToggleType=Radio`、`GroupName="NameEncoding"`、`Command=ChangeNameEncodingCommand`）。
  - 两个 Avalonia 12 的坑：① `FlyoutBase` 只有 `Opened`/`Closed`，没有 `Opening`；② `MenuFlyout` 不在可视树里，`x:Name` **不生成字段**（`CS0103 The name 'NameEncodingFlyout' does not exist`）⇒ 必须命名 Button、从 `Button.Flyout` 取。`Button.OnClick` 先冒泡 Click 再弹 Flyout，故 Click 里重建能赶上本次弹出，`Opened` 再重建一次兜底（幂等）。
  - 新增 `NameEncodingOption.ShortLabel()`（`auto`→空、`system`→`ANSI`、`other:<n>`→数字、`gbk`→`GBK`、`big5`→`BIG5`、`shift-jis`→`JIS`、`euc-kr`→`KR`、`gb18030`→`GB18`）与 VM 派生属性 `NameEncodingDisplay`/`NameEncodingBadgeText`/`HasNameEncodingBadge`/`NameEncodingToolTip`/`NameEncodingSelectedOption`（`other:<n>` 归到「其他代码页…」那项打勾），通知集中在 `partial void OnArchiveNameEncodingChanged` / `OnResolvedNameEncodingKeyChanged`。
  - 主题：`ThemeLight.axaml` / `ThemeDark.axaml` 成对新增 `ThemeTextOnAccent`（Light `#FF0A2A45` / Dark `#FFFFFFFF`）与 `ThemeTextOnAccentBrush`，强调色底上的小徽章文字才可读。
  - 顺带的语义修正（写测试时发现）：`LoadArchiveAsync` 开头会走 `ClearArchiveInternal()`，原实现无条件把代码页复位成默认值 ⇒ **手选编码刚生效就被自己触发的重载抹掉**。改为 `ClearArchiveInternal(bool resetNameEncoding = true)`，载入前判断 `reloadingSameArchive`（`CurrentArchivePath` 与待载入路径相同）取反传入；同时 `CanChangeNameEncoding` 补 `IsArchiveLoaded`，未开包时按钮置灰。
  - i18n：新增 `Toolbar_NameEncoding_Detected`（zh-CN「检测到 {0}」/ en `Detected {0}` / zh-TW「偵測到 {0}」），key 数 1405 → **1406**。
  - 测试：新增 `tests/MantisZip.UI.Avalonia.Tests/NameEncodingToolbarTests.cs` 15 例（`ShortLabel` 11 条 `[Theory]` + 未开包置灰无徽章 + GBK 包徽章/Tooltip + 切 Big5 后文字与徽章同步 + `other:950` 归到「其他代码页…」）。
  - 验证：`build -Target avalonia -c Release` 0 警告；`ui-tests -c Release` 44.3s 全绿。
**2026-11-02** — 样式：压缩设置窗口「输出方式」改为「左标签 + 三项横排」
  - 起因：用户反馈三项单选竖排占高太多（约 132px），希望改横排或换布局。
  - 改动：`src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml` 第 0 行分组（输出方式）由「标题 + `StackPanel Spacing` 竖排三项」改成 `Grid ColumnDefinitions="Auto,*"`：左列标题 `Compress_OutputMode`（`VerticalAlignment="Center"`、右侧 `Margin="0,0,12,0"`），右列 `WrapPanel Orientation="Horizontal"` 横排三个 `RadioButton`（每项 `Margin="0,0,12,0"`，最后一项无右边距）。
  - 为什么用 `WrapPanel` 而不是 `StackPanel`：对话框左侧栏 `MinWidth="520"`，三项文案加起来约 430px，窄到这个宽度时 `StackPanel` 会溢出裁切（`WrapPanel` 会自动折成两行）。间距用逐项 `Margin` 而非 `Spacing` —— Avalonia 的 `WrapPanel` 没有 `Spacing` 属性，仓库里 `Controls/FileFilterEditor.axaml:72-93` 同为此写法。
  - 效果：该分组高度从约 132px 降到约 40px，省出的空间让下方的输出目录选择器（`*` 行）更高。
  - 验证：`build -Target avalonia -c Release` 0 警告；`ui-tests` 全绿（无布局断言依赖该分组）。

**2026-11-02** — 功能：文件名代码页检测与切换（Bandizip 式工具栏下拉，支持 ZIP / TAR / GZ）
  - 起因：用户反馈希望有 Bandizip 那样的代码页检测与切换。现状只有内部启发式（UTF-8 能解 → 含 >127 字节 → bit 11 → CJK 占比判定 → GBK 重试），用户无法手动指定，Big5 / Shift-JIS / EUC-KR 命名的包必然乱码。
  - 键表：新增 `src/MantisZip.Core/Utils/NameEncodingCatalog.cs` —— `auto` / `system` / `utf-8` / `gbk` / `gb18030` / `big5` / `shift-jis` / `euc-kr` / `other:<代码页>`；`TryResolve` 认不出时返回 false（**不静默换编码**），`Describe` 把 `Encoding` 回显成键（未知码页回 `other:<cp>`，null 回 `auto`）。
  - 读路径：`IArchiveEngine.ListEntriesAsync` 与 `ZipEngine.OpenArchiveWithEncodingFallback` 末尾各加可选参数 `fileNameEncoding` + `onEncodingResolved`（新参数追加在 `CancellationToken` 之后，既有按位置传参的调用点零改动）；显式指定时跳过 bit 11 / CJK 启发式 / GBK 重试，直接按该编码打开。TAR/GZ 用 `ReaderOptions.ArchiveEncoding`；7z 条目名是 UTF-16，参数被忽略并回传 `utf-16`。
  - 提取路径：`src/MantisZip.Core/Utils/ArchiveEntryExtractor.cs` 四个公开方法（`ExtractEntryAsync` / `ExtractHeadAsync` / `ExtractEntryToMemoryAsync` / `ExtractHeadTailAsync`）与非公开链路全部加同一参数并透传，保证「列表里看到的文件名 = 解出来的文件名」。
  - 写路径（顺带修的既有缺陷）：`ResolveFileNameEncoding` 改为走 `NameEncodingCatalog`（此前只认 `gbk` / `default` / 其它一律 UTF-8），删除条目 / 添加文件时读与写使用同一个键。此前对 Big5 包做「删除条目」会按 GBK 重写中央目录，把存活条目的名字真正改坏。
  - 会话与 UI：`MainWindowViewModel.ArchiveNameEncoding`（关包时取设置里的默认值）+ `ResolvedNameEncodingKey`（回显本次实际编码）+ `ChangeNameEncodingAsync` 命令（同值 / 不可用直接返回，选「其他代码页…」弹 `Dialogs/CodePageInputDialog`）+ `CanChangeNameEncoding`（仅 ZIP / TAR / GZ）。工具栏下拉按 Bandizip 位置放在主窗口顶层工具栏末尾（`Views/MainWindow.axaml`，密码按钮之前），选中即 `RefreshArchive()` 重载并尽量回到原目录。
  - 设置：`AppSettings.ReadNameEncoding`（默认 `auto`）+ 设置页压缩页签的「默认读取代码页」下拉（`NameEncodingOption.BuildDefault()` 与工具栏共用一份键表），`ClearArchiveInternal` 时作为新开包初值。
  - 编码键传参注意：`await Task.Run(async () => …)` 捕获上下文里对非空参数写 `options?.ReadEncoding` 会让编译器在后续代码把参数判成可能为 null（`CS8602` 打到同方法后段的 `options.Encrypt`），捕获变量里不要用 `?.` 试空。
  - 测试：`tests/MantisZip.Tests/NameEncodingCatalogTests.cs` 6 例 + `tests/MantisZip.Tests/ZipNameEncodingTests.cs` 3 例（清单里造 Big5 命名 ZIP：指定 `big5` 能解出原名、指定 `gbk` 不会蒙对、删一条后存活条目名保持原名）。
  - 验证：core / avalonia（Release）0 警告，`tests` 与 `ui-tests` 全绿（仅存量警告），`i18n` 1405 key 三语一致，`check` / `guards` 通过。
  - 边界：7z / RAR 不显示下拉（条目名没有代码页问题）；加密包的密码流程与校验（`TestArchiveAsync`）仍走自动检测；CLI 无下拉入口，编码保持 `auto`。
**2026-11-02** — 性能：选中条目 / 拖拽解压改走批量接口（issue #75 的第二个入口，800×64KB 只解选中项 10.0s → 2.3s，约 4.4×）
  - **触发**：全量解压走批量后用户实测通过，随即要求「把勾选那个也做了吧」。「勾选解压」与「拖到资源管理器」两条路径共用 `src/MantisZip.UI.Avalonia/Services/SelectedItemsExtractService.cs`，一直落到 `SevenZipEngine.ExtractEntriesAsync` 的逐条目 `Extractor.ExtractFile`。
  - **两处与全量解压的关键差异**：① 落点不是「目标目录 + 归档内相对路径」，而是调用方 `:42-53` 用 `ExtractPathResolver.ResolveRelativePath` 算好的 `outputPathOverrides`（扁平化 / 保留完整路径 / 重命名都可能让多个条目落到同一路径）⇒ 批量段必须先把整批按归档布局解码到目标目录内的暂存目录，再按 override 逐条移动，不能直接落地；② 只解一部分条目时「建暂存 + 移动」本身有成本，因此要求选中非目录条目 ≥ 2 才批量。
  - **分流闸门**（`CanUseBulk()`）：`EnableBulkSolidExtract && extractor.IsSolid && password == null && options?.ErrorResolver == null && selectedFiles.Count >= 2 && !任何选中条目 Encrypted`；任一不满足直接走改造前的逐条目路径。
  - **冲突预解析**（`BuildBulkPlanAsync`，复用全量那套语义）：报 `ArchivePhase.CheckingConflicts`；目录条目进 `Directories`；`outputPathOverrides` 落点越出目标目录、或归档相对路径不安全 → `Unsafe`；`FileConflictHelper.ResolvePathAsync` 返回 `null` → `conflictStats.RecordSkipped()` + 只上报 `Skipped`、不移动；同一落点被第二条目认领 → `Duplicate`；≥ `BigFileThresholdBytes`（64MB）→ `BigFile`；其余进 `Direct`。
  - **执行**（`RunSelectedBulkAsync`）：先按 override 补建选中的空目录 → 上报跳过项 → `extractor.ExtractFiles(stagingRoot, indexes)` 一次性解码到 `.mantiszip-staging-<guid>`（进入前先清扫同名残留）→ 逐条 `File.Move(stagedPath, finalPath, overwrite: true)` + `File.SetLastWriteTime`，**移动成功才** `processed++/handled++/processedBytes+=` 并上报 `Completed` 或 `Overwritten`；移动抛 `IOException` / `UnauthorizedAccessException` 按 `IoFailed` / `PermissionDenied` 记失败；暂存文件不存在（7z 静默跳过）→ 退回逐条目拿准确原因；`finally` 删暂存目录；最后 `BigFile ∪ Unsafe ∪ Duplicate ∪ manualFallback` 走逐条目。
  - **顺带修的既有缺陷**：逐条目路径的目录分支原本只 `FileConflictHelper.GetSafePath(destinationPath, fileName)`，完全不看 `outputPathOverrides` ⇒ 扁平化 / 保留完整路径对「选中的空目录」不生效。现在目录也走统一的 `ResolveTarget(entry, fileName)`。
  - **进度口径**：新增 `unitsDone` 统一单位（跳过 / 失败 / 已解码待移动 / 已移动 / 逐条目各计 1），`PercentComplete = unitsDone / totalTarget`；否则「整批解码到暂存」这段时间百分比完全不动。`ProcessedFiles` / `ExtractResult.SucceededEntries` 仍只统计真正移动到最终路径的文件。
  - **踩坑**：① `SharpSevenZip` 的事件参数类型在 `SharpSevenZip.EventArguments` 命名空间，写 `SharpSevenZip.FileInfoEventArgs` 会 `CS0234`，文件顶部已有 `using` ⇒ 直接用 `FileInfoEventArgs` / `ProgressEventArgs`；② 计划里「跳过项的 `unitsDone++`」只能放在预解析里算一次，若在「能批量的不足 2 条」分支再调一次 `ReportSkippedEntries`，同一条目会被上报两次 ⇒ 该分支直接整体退回逐条目；③ 目录条目的归档键名带尾分隔符（`emptydir\`），测试里必须用 `ArchivePath.Normalize(entry.FileName)` 的结果当 key，猜 `"emptydir/"` 会静默不命中。
  - **测试**：新增 `tests/MantisZip.Tests/Engines/SevenZipEngineSelectedBulkExtractTests.cs` 10 例 —— 只解选中项（未选中不落地）、扁平化 override 落点正确且不建原目录、逐条目状态齐全、`Skip` 不动已有文件、`Overwrite` 替换、`Rename` 写改名副本且暂存清理干净、取消不留残留、目录条目遵守 override（D7）、单条目走逐条目、未知键不抛异常。
  - **实测**（临时基准，跑完即删）：800×64KB（52MB）solid 7z，全选解压 —— 批量 2250ms / 逐条目 9957ms，约 **4.4×**。
  - **验证**：`build -Target core/avalonia -c Release` 均 0 警告；`tests`、`ui-tests`、`i18n`（1398 key）、`check`、`guards`（8 项）全绿。
  - **边界**：只对未加密的 solid 7z 生效；ZIP / RAR / 加密 7z / 单条解压行为与耗时不变；`EnableBulkSolidExtract = false` 可整体回退到逐条目。
**2026-11-02** — 性能：7z solid 全量解压改走批量接口（issue #75，800×64KB 从 19.3s → 1.67s）
  - **触发**：issue #75 报告「解压海量小文件到机械硬盘时速度极慢」。用本机 7z.dll 造 800×64KB（52MB）solid 包实测：改造前 19.3s、同机 `7z.exe x` 0.56s、裸 `ExtractFiles` 0.86s ⇒ 差距全在逐条目 `ExtractFile`（solid 包每解一个条目都要重新定位解码块）。
  - **分流**：`SevenZipEngine.ExtractAsync` 新增 `BuildBulkPlanAsync()` 闸门 —— `format == SevenZip`（`SfxProbe.TryGetPayloadFormat` 优先，回落 `GetFormatByExtension`）+ `extractor.IsSolid` + 无密码且无加密条目 + `options.ErrorResolver == null` + 可批量条目数 > 0；任一不满足即退回原逐条目路径。回退开关是 `private static readonly bool EnableBulkSolidExtract = true;`（写成 `const` 会让「关闭」分支被判死代码 CS0162）。
  - **冲突预解析**：批量拿不到逐条 stat，于是把冲突判定提前到解压前一次分桶 —— 无冲突全进 `Direct`；`Overwrite` 且无 resolver 走零 stat 快路径（只留一次 `File.Exists` 供覆盖计数）；`Skip` 不进批量但照旧上报 `Skipped`；`Rename` / `OverwriteIfOlder` / `OverwriteIfSmaller` 进改名桶；`Ask`（出厂默认）在预解析阶段逐条问完、勾「应用到全部」后定型；归档内重名条目（`HashSet<string>` 认领落点，OrdinalIgnoreCase）与 `GetSafePath` 越界条目退逐条目。预解析开始报新阶段 `ArchivePhase.CheckingConflicts`，每 200 条刷一次进度。
  - **执行**：`Direct` 桶一次 `extractor.ExtractFiles(destinationPath, indexes)`；改名桶先批量到目标目录内 `.mantiszip-staging-<guid>` 再逐条 `File.Move` 到预解析缓存的目标名（移动成功才计数，`IOException`/`UnauthorizedAccessException` 退回逐条目，`try/finally` 删暂存目录并清扫历史残留）；`BigFile`（≥64MB）/ `Unsafe` / `Duplicate` 桶最后逐条跑。三段共用同一批计数器，进度不跳变。
  - **语义保持**：逐条目状态（Completed / Skipped / Overwritten / PermissionDenied / IoFailed）与 `ExtractResult` 计数不变；主进度百分比取「字节比 vs 文件计数比」最大值防倒退；`FileExtractionStarted` 里查取消标记并 `e.Cancel = true`（实测第 50 条即停、已落盘保留）；批量段抛异常时只对未完成条目逐条重试。
  - **踩坑**：① `BulkEntryPlan` / `BulkExtractPlan` 必须同为 `internal`（private 嵌套在 internal 类里触发 CS0053）；② 零 stat 快路径让 `OverwrittenEntries` 归零（原逐条目路径靠 `ResolvePathAsync` 顺手 `RecordOverwritten`），改为预解析统一 `File.Exists` 存 `WasExisting`、批量回调里按「已存在且落点未改名」补记，语义与逐条目逐字对齐；③ `tests/MantisZip.Tests` 是 xUnit v2、没有 `TestContext`，不能用 `TestContext.Current.CancellationToken`。
  - **测试**：新增 `tests/MantisZip.Tests/Engines/SevenZipEngineBulkExtractTests.cs` 5 例 —— 内容正确、80 条逐条目状态齐全（D11）、Skip 保留原文件、Rename 生成副本并清空暂存目录、Overwrite 计数与内容替换。语料现场造 80 条 solid 7z（40 顶层 + 40 子目录），找不到 7z.dll 时跳过。
  - **验证**：core / avalonia（Release）0 警告；`tests` 全绿（2 条存量警告）；`ui-tests` 63.2s 全绿（28 条存量警告）；`i18n` 1398 key 三语一致；真机基准 `bulkMs=1673`。
  - **边界**：只覆盖全量解压；勾选条目 / 拖拽解压仍走逐条目，另立计划 `.omo/plans/未开始/selected-items-bulk-extract.md`（用户 2026-11-02 定「先只做全量、看实测再决定」）；非 solid 包与加密包不受影响。
**2026-10-31** — 增强：exe 预览的「程序信息」补四个字段（issue #74 后续）
  - **触发**：修完标题与 64 位元数据后，用户问「内容面板里东西几乎都清空了，补完后能回来吗」。结论是搬家不算丢失 —— 原 `PreviewPanel.axaml` 里硬编码的 5 行 legacy 键值块已并入右侧元数据面板；用户决定「保持现状，四个都加」。
  - **新增字段**：文件描述（复用 `AdditionalInfo`）/ 著作权（`LegalCopyright`）/ 原始文件名（`OriginalFilename`）/ 语言（`Language`）。
  - **Core**：`Core/Utils/FileFormatInfo` 加 `LegalCopyright` / `OriginalFilename` / `Language`；`Core/Utils/PeParser` 的 `FindVersionResourceData` 追加 `out ushort languageId`（资源目录叶子条目的 name/id 即语言 ID），`ParseVersionInfo` 追加 `out originalFilename`（`case "OriginalFilename"`），新增 `ResolveLanguageName(ushort)`（`CultureInfo.GetCultureInfo(id).DisplayName`，未知语言回落 `0x0409` 形式）。
  - **UI**：`MetadataRegistry` 的 `MetadataKeys` 与 PE 注册表各加三项（原始文件名 / 语言 / 著作权）；`PreviewViewModel.ShowPe` 的 `formatValues` 补三个键。
  - **i18n**：`Metadata_Key_OriginalFilename` / `Metadata_Key_Language` / `Metadata_Key_LegalCopyright` 三语各加，1396 → **1399** key。
  - **顺带去重**：正文原本还有一行「架构: x64 | 子系统: GUI」副标题，与面板里的同名两项重复，用户反馈后删掉 —— 正文只剩条目名标题，`PeSubtitle` 属性、`Preview_Pe_Subtitle` / `Preview_Pe_Unknown` 两个 key（三语各删）一并清除，`PePreviewPanelTests` 改为断言正文不再有副标题、架构仍出现在面板。
  - **验证**：探针复测 `7z.exe` / `notepad.exe` / `CalcXP.exe` / `MantisZip.UI.Avalonia.exe`，四个新字段与 `System.Diagnostics.FileVersionInfo` 一致（差异：语言按资源目录原始 lang id 显示为「英语（美国）」，Windows 会按 MUI 显示系统语言；中立资源显示空）；`PeParserTests` 增至 8 例（新增扩展字段与语言派生两例）；core / avalonia（Release）0 警告，`tests` 20.9s 2 条存量警告，`ui-tests` 34.6s 0 警告。
**2026-10-31** — 修复：exe 预览标题显示临时文件名 + 64 位 exe 元数据全空（issue #74）
  - **症状**：报告者用 `BCompare.exe` 截图：预览面板标题是 `preview_19bc1690cf247236.exe`，与左侧列表的文件名不一致，批注要求「显示相同的名字」或「不要显示 preview_19bcxxxxx」；同时正文只有 公司 / 檔案版本 / 產品版本 三行，Windows 属性面板里的檔案描述、產品名稱、著作權、原始檔名都没有。
  - **根因①（标题）**：`Services/PreviewService` 把预览内容抽取到临时文件 `preview_{StableHash(entry.FullPath)}{ext}`，`MainWindowViewModel.Preview.cs` 的 PE 分支只把**临时路径**传给 `Preview.ShowPe`，而 `ShowPe` 的标题回退顺序是 `ProductName ?? AdditionalInfo ?? Path.GetFileName(filePath)` ⇒ 元数据解析失败时就落到临时文件名上。
  - **根因②（64 位 exe 信息全空）**：`Core/Utils/PeParser` 的 PE32+ 分支偏移错 4 字节 —— `Subsystem` 读 `opt+72`（应 `+68`）、`NumberOfRvaAndSizes` 读 `opt+112`（应 `+108`）、DataDirectory 基址用 `+116`（应 `+112`），PE32 分支是对的。后果：资源目录 RVA 恒为 0 ⇒ 版本资源读不到（探针里 x64 文件 `rsrcRVA=0`），子系统读到 `SizeOfStackReserve` 低字节（界面显示「Other」）。
  - **根因③（产品名等键丢失）**：修好偏移后 x64 exe 仍缺 ProductName。用临时 dump 工具逐条打印版本资源发现：`ParseVersionInfo` 用 `start + wLength` 跳块，而 String 条目的 `wLength` 不保证 4 的倍数（`7z.exe` 的 CompanyName 报 50 字节、实际占 52），少跳 2 字节后落在填充区，后续条目全部读成 0 并提前 `break` ⇒ 「产品名称 / 原始文件名 / 著作权」整体丢失，与报告截图缺 產品名稱 完全吻合。改为 `AlignUp(start + length)`（`(pos + 3) & ~3`，String 条目 / StringTable / `StringFileInfo` 三处）。
  - **根因④（pe 元数据面板从不渲染）**：`ShowPe` 走的是 legacy 通道（`PeMetadata` 集合 + `Preview_Pe_*` 标签），PE 是唯一不调 `MetadataHelper.RenderFormatToViewModel` 的格式 ⇒ 元数据设置里 PE 组的开关是死配置，「程序信息」分区永不出现，`IsFormatPending` 永远停在 true（这也是用户实测「exe 文件不显示元数据面板」的直接原因）。
  - **修法**：`PeParser` 修两处偏移 + 三处对齐；`ShowPe(string filePath, string displayTitle)` 接收条目名（调用方传 `entry.NameDisplay`），填 `Dictionary<MetadataKeys…>`（ProductName / CompanyName / FileVersion / ProductVersion / Description / Architecture / Subsystem）后走 `RenderFormatToViewModel(this, values, "pe")`；删掉 `PeMetadata` 集合、`AddPeMeta`、`PeMetadataItem` 与 `Views/PreviewPanel.axaml` 里的行列表（正文只剩标题 + 「架构 / 子系统」副标题）；同时清掉 5 个变成死引用的 `Preview_Pe_ProductName/Company/FileVersion/ProductVersion/Description`（三语各删 5 行，1396 key）。
  - **验证**：修后探针 `CalcXP.exe`（x86）、`7z.exe` / `notepad.exe` / `MantisZip.UI.Avalonia.exe`（x64）五字段与 `System.Diagnostics.FileVersionInfo` 全一致（差异仅 notepad 的 WinBuild 后缀与 7z 的展示串）；无头探针确认 `FormatSections=1`（标题「程序信息」）、`IsFormatPending=false`、标题为条目名。新增 `PeParserTests` 6 例、`PePreviewPanelTests` 2 例；`check`（i18n 1396）/ `guards` 8/8 / core+avalonia（Release）0 警告 / `tests` 7.0s / `ui-tests` 41.0s 全绿。
  - **已知边界**：语言、著作權、原始檔名、法律商標等 Windows 属性字段尚未纳入（`FileFormatInfo` 无对应字段），需另立一轮决定是否加 `MetadataRegistry` 注册项与三语 key；本机元数据配置若把某字段设成 `contentTop` / `hidden`，用户看到的行数会不同（属既有行为）。
**2026-10-31** — 修复：分卷文件在「打开压缩包」对话框里显示不全（issue #68 评论 ③ = #70 遗留）
  - **症状**：报告者列表里 `TEST.7z.001` / `TEST_RAR.part1.rar` / `TEST_RAR.part2.rar` 都在，唯独 `TEST.7z.002` 不显示，建议「全部显示完整」。
  - **根因**：`Controls/CustomFilePickerControl.axaml.cs` 的 `MatchesFileFilter` 只把 `Path.GetExtension(filePath)` 与筛选模式的扩展名做**相等**比较；分卷集在筛选模式里只有 `*.001`（`ArchiveVolumeSet.VolumeFilterPatterns`）⇒ `.002` 无任何模式匹配被隐藏。而 `part2.rar` 的扩展名恰好是 `.rar`，撞进 `*.rar` 所以能看见 —— 同一套分卷，两种命名一个只显示首卷、一个全显示。
  - **修法**：扩展名相等失败后再用 `ArchiveVolumeSet.MatchesArchiveExtension(filePath, normalized)` 判断一次（Core 里分卷命名的单一事实源，能把 `xxx.7z.002` / `xxx.rar.r01` / `xxx.part3.rar` 都归一回 `xxx.7z` / `xxx.rar`）。策略取「同一套分卷全部显示」（报告者建议、用户拍板），不改「只显示首卷」。
  - **同时**：`Services/ArchiveFileGuard` 的 `FileSystemWatcher` 过滤器改由新增的 `ArchiveVolumeSet.GetVolumeWatchFilter` 给出，`.partN.rar` 分卷被外部删除/替换后能正常报警（此前它自己拼 `<base>.*`，对 `part2` 之后的卷完全漏看）。
  - **验证**：`build -Target avalonia`（Release）0 警告、`guards` 8/8、`ui-tests` 全绿；分卷行为在 Core 侧由 `ArchiveVolumeSetTests` 的正反例与真分卷端到端验证兜底。
**2026-10-31** — 修复：打开对话框「文件类型」下拉文字被裁（issue #68）
  - **症状**：用户（繁体界面）反馈 `#68`——打开压缩包对话框里「文件类型」下拉最后一字「案」被吃掉，即 `Picker_FileTypeArchive` 的 zh-TW 文案「壓縮檔檔案」。
  - **根因**：`Controls/CustomFilePickerControl.axaml:373` 把文件名那一行的 Grid 列宽写死成 `ColumnDefinitions="60,*,60,110"`，ComboBox 自己只有 `MinHeight` 没有宽度约束 ⇒ 下拉框恒为 110px。实测（无头渲染 + System.Drawing 字体度量）：「压缩包文件」在 13px 下宽 109px，**只差 1px** 就放不下；「自解压程序 (*.exe)」要 152px、「Self-extracting programs (*.exe)」要 263px ⇒ 字体稍宽（繁体正黑 / 用户字号）或标签变长必然裁字。
  - **修法**：列宽改为 `Auto`，ComboBox 补 `MinWidth="110"` 保底（避免保存模式里列宽塌到很窄）。两处都在 XAML，未加运行期测量代码。
  - **验证**：`build -Target avalonia`（Release）0 警告、`guards` 8/8、`ui-tests` 全绿。无头渲染同构布局对照：改前选中「自解压程序 (*.exe)」时 `(*.exe)` 整段被裁，改后宽度 152px 完整显示；改前「压缩包文件」109/110 属临界。
  - **已知副作用**：`Auto` 只按当前选中项测宽，切换下拉项时该列会轻微横向跳动（110 → 152）；若要彻底平稳需运行期按「最宽项」预置 `MinWidth`，本轮为最小改动未做。
  - **范围**：issue #68 里同一条评论还报了另外两项 —— ②「WinRAR 分割包被改坏后 `TestArchive` 仍报完好」（`SevenZipEngine.TestArchiveAsync` 走 7z.dll 整包 `Check()`，需 RAR 分卷夹具复现，仓库暂无）；③「打开对话框只显示 `TEST.7z.001`、不显示 `TEST.7z.002`」（`BuildOpenDialogPatterns` 只有 `*.001` 分卷模式，而 `part1.rar`/`part2.rar` 都以 `.rar` 命中）—— 两项本轮按用户意见未动，另行排期。
**2026-10-31** — 修复：自解压 exe 仍打不开（issue #36 回归，用户实测）
  - **症状**：v0.5.4 已宣称支持自解压 exe，但用户实测 `TestPreview/Test_SFX/Test_7Z_SFX.exe`（138808B）与 `TestPreview/Test_SFX/Test_Rar_SFX.exe`（371187B）都提示「不支持的文件格式: .exe」。
  - **判定**：不是「不支持」，是两个确定性缺陷叠加。夹具事实：7z SFX 的归档签名在偏移 **102075**（PE 各节 raw end = 101888，间隙 187B）；RAR SFX 的 `Rar!` 在偏移 **329216**（正好等于 PE 镜像末尾，间隙 0B，7z CLI 报 `Type = Rar5`）。归档本身完好 —— `7z.exe` 26.02 能正常 `l` 两个文件。
  - **根因①（探测盲区）**：`SfxProbe` 只扫「调用方已读的 4KB 头 + 文件尾 8KB」，102075 / 329216 两处都落在两个窗口之间 ⇒ `TryDetectEmbeddedContainer` 返回 false ⇒ `GetEngineByExtension` 返回 null ⇒ 命中 `Status_UnsupportedFormat`。当初计划特意「不做 PE 段解析、只读尾窗」，是因为样本桩只有几百字节；真实安装器（7z SFX / WinRAR SFX）的桩通常几十到几百 KB，尾窗永远够不着。
  - **根因②（打开失败）**：把文件直接交给 `new SevenZipEngine().ListEntriesAsync(...)`，7z SFX 能列 2 条，RAR SFX 抛 `SharpSevenZipArchiveException: Invalid archive: open/read error! Is it encrypted and a wrong password was provided? If your archive is an exotic one, it is possible that SharpSevenZipSharp has no signature for its format and thus decided it is TAR by mistake.`。对照实验（临时探针工程）：同一 RAR5 载荷单独成文件 ✅、加 16B `MZ` 前缀 ✅、加 64KB 桩 ✅、加 329216B 真 PE 桩 ❌；零字节前缀 8MB ✅ / 16MB ❌ ⇒ 失败与「前置数据像不像一个 PE / 有多大」相关，SharpSevenZip 打开时对格式的逐项试探在这个形态上失效。
  - **根因②的解法（实测确认）**：显式传 `InArchiveFormat` 就全部恢复 —— `new SharpSevenZipExtractor(path, InArchiveFormat.SevenZip)` 对 7z SFX 列 2 条并解出 2 文件；`InArchiveFormat.Rar` 对 RAR5 SFX 同样；**RAR4 必须用 `Rar4`、RAR5 必须用 `Rar`**（交叉传参报上面同一个错）。RAR4/RAR5 由签名第 7 字节区分（`52 61 72 21 1A 07 00` = RAR4，`... 07 01` = RAR5）。
  - **修法（Core）**：① `src/MantisZip.Core/Utils/SfxProbe.cs` 重写 —— 新增 `SfxPayloadKind`，检测顺序改为「PE 镜像末尾起 1MB 有界前向扫描 → 头 16KB → 尾 8KB」：`TryGetImageEnd` 解析 DOS 头 `e_lfanew`(0x3C)、`PE\0\0`、COFF 节表，取 `max(PointerToRawData + SizeOfRawData)` 作镜像末尾，`ScanForPayload` 用 64KB 分块 + 8 字节 carry 重叠扫描，命中第一个签名即返回（RAR 顺带读版本字节）。PE 解析失败（纯 `MZ` 小桩）自动退回头/尾窗口，旧行为不变。② 新增 `src/MantisZip.Core/Utils/SevenZipExtractorFactory.cs` —— `Create(path, password)` 内部先 `SevenZipEngine.EnsureLibraryPath()`，探测到 SFX 就用 `(path, format)` / `(path, password, format)` 重载，否则保持原有自动探测；`TryResolveFormatHint` 把 `SfxPayloadKind` 映射为 `InArchiveFormat.Zip/.SevenZip/.Rar4/.Rar`。③ 12 处 `new SharpSevenZipExtractor(...)` 全部改为工厂：`SevenZipEngine`（Extract / ListEntries / TestArchive / ExtractEntries）、`ArchiveEntryExtractor`（4 处）、`ArchiveCommentReader`、`PasswordService`（2 处）。
  - **`.exe` 的格式判定问题（顺带纠正）**：`ArchiveEngineFactory.GetFormatByExtension(".exe")` 落到默认分支返回 `Zip`（注释明确「默认分支是载荷、不要改成 null」），所以条目预览 / 尾部提取会把 SFX 送进 SharpCompress 的 Zip 分支（对 SFX zip 静默返回 0 条）。修法：`ArchiveEntryExtractor` 新增 `ResolveDispatchFormat`，四个 public 入口先把格式归一成 `ArchiveFormat.SevenZip`（SFX 一律交 7z.dll），`ArchiveCommentReader.ReadComment` 同样在入口归一再决定读 ZIP 还是 RAR 注释 —— 后者让 RAR SFX 的注释（WinRAR 的 `Setup=…` 段）第一次能读出来。
  - **打开对话框**：新增 `ArchiveFormatHelper.BuildOpenDialogFileTypes(AppSettings)`，给「打开压缩包」三组筛选 —— 压缩包（既有 `BuildOpenDialogPatterns` 结果）/ 「自解压程序 (*.exe)」/ 所有文件；`MainWindow.OpenFileDialogAsync` 由 `fileExtensions:` 改为 `fileTypes:`。`.exe` 单独成组、**默认不选中**（`CustomFilePickerDialog` 在打开模式默认选 index 0），也不塞进压缩包那组的模式串，避免平时选文件时被 `.exe` 淹没。三语新增 `Picker_FileTypeSfxExe`（1388 → 1389 key）。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/FormatDetectionContainerTests.cs` 新增 6 条（含 1 条 2 例 Theory）—— 128KB **真 PE 节表桩**（`BuildPeStub`：`e_lfanew`=0x80、`PE\0\0`、`NumberOfSections`=1、`SizeOfOptionalHeader`=0xE0、节表在 0x178，`PointerToRawData`=0x400）+ 间隙 + 载荷，断言归档起点确实在头 16KB 与尾 8KB 之外（否则用例守不住任何东西），覆盖 zip / 7z / RAR4 / RAR5 四种载荷、无载荷负样本、引擎路由到 `SevenZipEngine`、以及 `InArchiveFormat` 映射（含「普通 7z 文件返回 null、仍走自动探测」）。旧的 `BuildSfx` 只有 `MZ` 头，测不出这条回归，故新增独立 helper。注意：zip 载荷用随机内容，否则全零会被 deflate 压到几十字节、归档起点反而落回尾窗内。
  - **验证**：真夹具探针（临时工程，`ProjectReference` 指向 Core）输出——7z SFX：`kind=SevenZip`、`hint=SevenZip`、`engine=SevenZipEngine`、2 条目、预览首部 4096B、解出 2 文件、`TestArchive=True`；RAR SFX：`kind=Rar5`、`hint=Rar`、2 条目、解出 2 文件、`TestArchive=True`、注释 `Setup=CalcXP.exe\r\nTempMode\r\nSilent=1\r\nOverwrite=1`。Core / Avalonia（Release）构建 0 警告；`tests` 与 `ui-tests` 全绿；`i18n` 1389 key 三语一致；`guards` 8/8。
  - **边界**：`.exe` 仍不参与文件关联（不抢默认程序），只能拖拽 / 命令行 / 对话框里切到「自解压程序」打开；前向扫描上限 1MB，归档起点距镜像末尾超过 1MB 的异形 SFX 仍可能漏检（属有意取舍，避免全文件扫描）。
**2026-10-30** — 计划：主窗口列表复选框多选（v0.5.6，`file-list-checkbox-selection.md`）
  - **背景**：#37 的三点诉求里「与主窗口文件列表统一」只做了一半 —— v0.5.5 统一了交互范式，但主窗口列表本身没有复选框列。现状盘点：`Controls/ArchiveContentView.axaml:251` 的 `DataGrid` 没显式 `SelectionMode`（Avalonia DataGrid 默认 `Extended`，Ctrl/Shift 本来可用），`Views/MainWindow.axaml.cs:1448-1457` 的 `SelectionChanged` 把 `SelectedItems` 灌进 `MainWindowViewModel.SelectedEntries`（`MainWindowViewModel.cs:560`）；复制名称/路径（`:1348`/`:1369`）与「解压选中项到」（`MainWindowViewModel.Extract.cs:225`）已吃多选，**只有 `DeleteFiles`（`MainWindowViewModel.Compress.cs:104-122`）仍看 `SelectedEntry` 单条**。
  - **为什么值得做**：Ctrl/Shift 需要按键盘，且滚动、切目录、点别处后选择就丢；复选框是「持久累积」语义，这正是 #37 想要的。
  - **计划要点**：唯一事实源仍是 `SelectedEntries`（勾选只是另一个入口，不新开集合）；`Models/ArchiveItemModel.cs` 加 `[ObservableProperty] bool IsChecked`（现 16 个通知属性里没有它）；`ArchiveContentView.axaml` 在 22px 图标列之前插 30px `DataGridTemplateColumn`，显隐先核实 `DataGridColumn.IsVisible` 是否可绑定、不可绑定就 code-behind 切宽度；勾选与 `SelectedItems` 双向同步走 `_syncingSelection` 闸门（选择器已踩过死循环）；补批量删除（确认框按条数切文案）+ 全选可见/清空/反选 + 状态栏「已选 N 项」；`AppSettings.FileListCheckboxMode` 持久化，**默认关闭**（关闭时行为与今天完全一致）。
  - **同步**：`docs/PLAN.md` 的 v0.5.6 加一行、阶段工时 9-13h → 17-25h、验收口径补「勾选 3 项删除只弹一次确认」一条。
**2026-10-30** — 改进：对话框几何记忆（窗口尺寸 + 设置窗分栏宽度）
  - **背景**：用户问「这几个窗口布局现在是持久化的吗？」。盘点结果：主窗口尺寸/位置/列宽已由 `Models/WindowStateManager` 持久化到 `window.json`，进度窗宽度、选择器右栏宽度、选择器左侧标签也已存进 `AppSettings`；但**压缩设置窗 / 解压设置窗 / 模态选择器 / 设置窗**的尺寸与两个设置窗的左右分栏宽度全是 XAML 常量，拖过即丢。
  - **范围（用户拍板）**：只记尺寸（含分栏宽度），**不做位置记忆**（多显示器拔插后位置还原容易把窗口放到屏幕外）。
  - **修法**：新增 `Services/WindowPlacement.cs`（`Apply` / `ApplyLeftColumn` / `Capture` / `CaptureLeftColumn` / `IsUsable`）—— 非法值（0、负数、NaN、∞）一律回落 XAML 默认，合法值不小于 `MinWidth` / `MinHeight`；`AppSettings` 加 9 个几何字段（默认值与 XAML 一致：压缩窗 1080×860/620、解压窗 1180×760/620、选择器宽 1100、设置窗 900×640），并在注释里写明「主窗口不在此列，避免两个事实源」；四个窗口在构造器里恢复、关闭时写回（`CompressSettingsWindow` / `ExtractSettingsWindow` 的 `OnClosed`、`SettingsWindow` 的 `Closed`、`CustomFilePickerDialog` 的 `OnClosing`，选择器高度按模式固定故不存）。
  - **验证**：真机把压缩窗拖到 950×700 关闭 → `settings.json` 写入 `CompressWindowWidth=934`（客户区）/`Height=661` → 重新打开窗口回到 950×700；新增 `tests/MantisZip.UI.Avalonia.Tests/WindowPlacementTests.cs` 15 例（非法值回落、`MinWidth` 夹取、分栏宽度往返、星号列回落、传错控件安静降级）。
  - **状态**：已完成并提交。
**2026-10-30** — 功能：解压「解压选中项到 / 拖拽兜底」改用解压设置窗（v0.5.5 第三步后半）
  - **背景**：右键「解压到…」与拖拽兜底原来弹 `CustomFilePickerDialog` 的 ExtractFolder 模式，只能选目标目录，不能改勾选条目。
  - **关键发现**：执行链本来就支持「只解压指定条目」——`Models/ExtractSettings.cs` 早有 `SelectedEntries`，`Services/ExtractSession.cs` 的 `useSelectedEntries` 分支直接调 `SelectedItemsExtractService`，所以只缺「把触发条目带进载荷」这一层，不必动 Core/服务层。
  - **先做过又砍掉的一版**：曾加过「选择要解压的文件」条目页（`EntrySelectionTab` + `ExtractSettingsViewModel.EntrySelection.cs` + `ExtractEntrySelectionRow`），用户问「有必要加这个面板吗」后定案砍掉 —— 该页独有能力只有「在这一次里还能改勾选」，而目标目录/冲突/并行/过滤普通解压窗就有，且它引入一个模式（`IsEntrySelectionMode`），每个改动都要考虑两种形态（上一轮两个 bug 即由此而来）。最终只保留「预置选中集」这一层。
  - **窗口**：`Dialogs/ExtractSettingsWindow` 页签仍是 4 个；新增静态入口 `ShowWithPresetSelectionAsync(owner, session, context, archivePaths, entries, presetSelectedEntries, initialDestination, currentFolder, password)` —— 建窗（`hideAddArchivesTab: true`）→ 设目标目录/已知口令 → 写 `ViewModel.PresetSelectedEntries` / `PresetCurrentFolder` → `SetEntries(整包条目)` → `ShowDialog<ConfirmOutcome<ExtractSettings>>` → 确认后由窗口 `RunConfirmedAsync` 自己执行（规则 20「确认即载荷 + 唯一执行器」），返回「是否跑完」。
  - **VM**：`ViewModels/ExtractSettingsViewModel.cs` 加 `PresetSelectedEntries` / `PresetCurrentFolder` 两个入口预置属性，载荷里 `SelectedEntries` / `CurrentFolder` 取它们、`PreserveFullPath` 仍取全局设置。
  - **两个入口**：右键「解压到」走 `ShowExtractEntryPicker` 回调（整包条目给预览/过滤统计，触发条目写进载荷；带回话密码）；拖拽兜底就地建 `ExtractSession(postActions: DragDropExtractPostActions)` + `MainWindowProgressPresenter` + `ExtractRunContext`；`DragDropExtractPostActions.DeleteArchive` 有意留空 = 拖拽解压不删原包。
  - **守卫**：`dialog-seam` 第 4 类把窗口自身的工厂方法也当「建窗点」，已按口径登记 `Dialogs/ExtractSettingsWindow.axaml.cs = 1`。
  - **验证**：Release `--no-incremental` 0 警告；ui-tests 41.6s、tests 13.3s 全绿；`-Task check` 0.5.5 / 1400 key / 8 守卫。真机（`smoke.zip` 4 条目，右键 `root.txt` →「解压选中项到…」）：弹窗 3 页签（输出设置/文件过滤/加速）、预览树列出全部 4 项、目标默认 `…\smoke`；点「解压」后**只解出 `root.txt`**、状态栏「解压完成」、进程存活。
  - **修掉的一个真缺陷**：第一版静态入口只 `return outcome is Confirmed<…>` 而**没有执行会话**，导致「点解压后什么都不发生、目标目录不生成」（当时误判为崩溃，查事件日志无记录才发现是漏了 `RunConfirmedAsync`）。
  - **状态**：代码、自动化验证与「解压到」真机路径均已通过；拖拽兜底与后置动作待用户冒烟。
    - 「已选压缩包」框 180 → 240、「已选源文件」框 180 → 240（用户反馈"只能看见一行""有点矮"）。
    - 解压窗「移除所选」「手动解锁」两个按钮去掉 `Classes="ToolbarButton"`（高 `ControlHeightLg`，与标题行不齐），改显式 `MinHeight="{DynamicResource ControlHeightSm}"` + `Padding="8,0"` + 三色；解锁按钮补 `IsVisible="{Binding CanUnlockSelected}"` —— 它原来没有可见性绑定，在固定高度框里始终占一行，是列表被挤扁的主因。
    - 顺带修 `ExtractSettingsWindow.axaml` 里插入条目页时造成的 `</TabItem>` 与 `<TabItem x:Name="AddArchivesTab"` 同行粘连、以及「选项卡 2」注释错位。
**2026-10-30** — 功能：设置窗内嵌文件选择器（v0.5.5 第二项）
  - **背景**：压缩设置窗的「添加文件」与解压设置窗的「添加压缩包」原先弹 `CustomFilePickerDialog` 模态窗，选完再返回设置窗；用户希望「去弹窗化」，把选择器直接嵌进设置窗页签（`docs/prototypes/embedded-file-picker.html` 原型已定交互）。
  - **第一步（纯重构，`cf4b159a`）**：`Dialogs/CustomFilePickerDialog.axaml` 的 Row 0~3 全部视觉内容抽成 `Controls/CustomFilePickerControl.axaml`（459 行）+ `.axaml.cs`（1280 行）；模态壳只剩标题栏 / 确定取消 / 系统浏览豁免（56+329 行），5 个静态入口与 `PickerMode` / `ExtractPickResult` / `PickerOptionItem` 契约不变。49 个方法体里 30 个逐字相同，其余 13 条非机械改动逐项登记在计划「实施记录」。
  - **控件能力（`3a730678` / `5a427311` / 本轮）**：`IsSimpleMode`（简单模式：当前目录选中即结果、切目录清空、无复选框；高级模式：跨目录累积 + 复选框）、`SetSelectedPaths()` 宿主回填、`PathChanged` 事件、`HideAccumulatedPanel`（宿主自己有「已选」清单时收起控件内累积面板，否则文件列表被挤成几十像素）、PickItems 扩展名白名单（宿主传 `fileExtensions`，解压窗传 `ArchiveExtensionCatalog.EngineExtensions`，只列压缩包）。
  - **第二步（压缩窗）**：`CompressSettingsWindow.axaml` 整文件重写为 6 页签（输出设置 / 添加文件 / 压缩设置 / 密码 / 注释 / 文件过滤），内嵌 `OutputPicker`(PickFolder) 与 `SourcePicker`(PickItems)；删掉 `BrowseOutput` / `PickFiles` 两个回调与 `BrowseOutputPath` / `AddFiles` 两个命令；`_syncingSelection` 单闸门（初始化也在闸门内，否则 `Initialize(preselected:)` 抛的 `SelectionChanged` 会把 VM 清空重建）。窗口 950→1080、左列 500→620（六页签单行需要）。
  - **第三步·前一半（解压窗）**：`ExtractSettingsWindow.axaml` 重写为 4 页签（输出设置 / 添加压缩包 / 文件过滤 / 加速），内嵌 `DestinationPicker` 与 `ArchivePicker`；VM 新增 `AddSourceArchives` / `RemoveSourceArchives` / `RemoveSelectedSourceArchiveCommand` 与 `HasNoSourceArchives` / `HasMultipleArchives`，只增删不重建 `SourceArchiveItem`。
  - **顺带修的三个真 bug**：①`CompressSettingsWindow.axaml` 用了 WPF 的 `Checked`/`Unchecked`（Avalonia 无此事件）⇒ `AVLN2000`，而**增量构建把它吞成「0 警告」**，只有 `--no-incremental` 重建或跑测试（`XamlLoadException: No precompiled XAML found`）才暴露；改 `IsCheckedChanged`。②`CustomFilePickerControl.Initialize` 先写预选路径再 `NavigateTo`，而简单模式的 `NavigateTo` 会清空累积选择 ⇒ 构造时传入的源文件被抹掉；加 `_initializing` 闸。③`FileBrowserItem.CanCheck` 是普通自动属性（类继承 `ObservableObject` 却没走 `SetProperty`），行模板 `IsVisible="{Binding CanCheck}"` 不重算 ⇒ 勾了「高级模式」看不到复选框；改成会通知的属性。
  - **验证**：Release 构建 0 警告（`--no-incremental` 也验过）；`-Task test -Target ui-tests` 41.5s / `tests` 12.7s 全绿；新增 `CompressSettingsWindowEmbeddedPickerTests`（4 例：六页签、两个 picker 模式与高级模式开关、预选源文件同时到达 picker 与 VM、PickItems 扩展名白名单只列压缩包）；`-Task check` = 0.5.5 六处 / 三语 1388 key / 8 守卫。真机（`--compress` / `--extract`）逐页签截图确认：压缩窗六页签单行、添加文件页全宽列表 + 高级模式复选框 + 已选同步；解压窗四页签、添加压缩包页只列 `.zip`。
  - **状态**：压缩窗与解压窗主体已可用；**第三步后半（「选择要解压的文件」条目页 + `SelectedEntryKeys` + 拖拽/「解压到」场景接线）未做**，计划仍在 `.omo/plans/进行中/`。
  - **实施后追加 6（同日，输出页高度）**：压缩窗「输出设置」页原来把整页塞进 `ScrollViewer`+`StackPanel`，目录选择器写死 `Height="260"` ⇒ 窗口拉高只有空白变多、浏览区不动。改为 `Auto / Auto / Auto / Auto` 网格，其中「输出目录」行高度绑定 VM 新增的 `OutputPickerRowHeight`（手动模式 = `*` 让选择器吃掉剩余高度，分别/合并模式 = `0` 避免分组隐藏后留空洞），选择器只留 `MinHeight="200"` 下限；同时去掉 `SizeToContent="Height"` 改 `Height="860"`（`MinHeight` 500 → 600）——**`SizeToContent` 会让 `*` 行永远拿不到剩余高度**，弹性布局必须配固定/可缩放高度。真机实测：窗口 899 高时浏览区约 350，975 高时约 430，文件名与冲突策略始终紧贴其下。
  - **实施后追加 5（同日，三点真机反馈）**：①**添加目录不该只在高级模式可用** —— 交互统一成「单击条目＝选中（文件/目录都算）、双击目录＝进入」：`SyncAccumulatedFromListSelection` 去掉 `!i.IsDirectory` 过滤；高级模式单击行改走新的 `MarkListSelectionAsChecked()`（只加不取消，取消仍靠复选框）；双击/Enter 在简单模式不再切勾选（避免「点两下反而取消」）。②**解压窗补「高级模式」开关**（与压缩窗对称，`Extract_PickerAdvancedMode` 三语 + `OnAdvancedModeChanged`）。③**列表弹性撑满**：压缩窗「添加文件」与解压窗「添加压缩包」页改成 `*,Auto,Auto` 网格 —— 选择器吃掉剩余高度、已选清单固定 180px 贴底（原来选择器写死 300/无高度、已选 `MinHeight/MaxHeight` 抖动），窗口变高只有文件列表变高。
  - **实施后追加 5 顺带修的两个真 bug**：①`FileList_DoubleTapped` / `FileList_KeyDown` 用 `FileList.SelectedItem` 取行，但列表是 `SelectionMode="Multiple"`，多选下 `SelectedItem` 可能为空 ⇒ 双击目录不进入（真机日志证实事件确实触发、`SelectedItem` 为 null）；改为优先从 `e.Source` 向上找 `ListBoxItem`、退回新增的 `GetCurrentItem()`（`SelectedItem` → `SelectedItems.First`）。②解压窗新 key 漏登记 VM 白名单 ⇒ 复选框**只剩空框没有文字**（`ExtractSettingsViewModel` 的 `LocalizedStrings` 是按 keys 数组构建的字典，不是全量加载）；补 `"Extract_PickerAdvancedMode"` 并新增用例断言「复选框 Content 等于 `T(key)` 且字典含该 key」。

**2026-10-30** — 计划调整：压缩任务队列进 v0.5.8，小活清仓后移 v0.5.9
  - **背景**：合并 `beta` 后带进新计划 `compress-job-queue.md`（压缩任务队列，46-66h）。用户拍板把它拆开占 v0.5.8，原 v0.5.8 的「小活清仓」后移一版。
  - **为什么这个顺序**：①v0.5.7 要做 AXAML 编译绑定迁移（现状 51 个 `.axaml` 里 0 个开 `x:CompileBindings`），队列窗是**新增**窗口，排在它之后就能一开始就写 `x:CompileBindings="True"`，不添新债；②v0.5.5 的 picker 改压缩设置窗**内部**，队列 P0 改 `Views/MainWindow.axaml.cs:295` 的**调用点**（`await dialog.RunConfirmedAsync(...)` → 入队即返回），隔两个版本做不会互相干扰。
  - **口径**：v0.5.8 只做 **P0+P1+P2（18-26h，单进程队列）**——串行队列 + 常驻队列窗 + 失败隔离/重试 + 弹窗归属。**跨进程并入同一队列属 P3**（GUI 单实例互斥 + 队列管道协议 + 引擎移出 UI 线程，16-24h），与 P4（持久化）一起留在 B 档。工时紧可把 P2 裁成「只显示失败原因、不做重试」（总 16-22h）。
  - **P0-a 已无活可干**：计划里「顺带修 `WaitForManualCloseAsync` 竞态」已由 beta `ee7b05ad` 完成（先订阅 + 复查 + `ManualWaitHeartbeatMs = 250` 定时兜底 + `lifecycle.log`），issue #66 因此关闭；队列的动机从「根治按钮灰化」改写为「排队 / 不阻塞 / 失败隔离」。
  - **同步范围**：`docs/PLAN.md`（v0.5.8 换内容、新建 v0.5.9、B 档队列行改为只剩 P3+P4）、`.omo/plans/未开始/compress-job-queue.md`（档位、工时口径、P0-a 标已完成、Problem 段改写、新增两条硬约束：队列窗必须编译绑定 + 入队只许用 `ConfirmOutcome` 载荷）。
  - **状态**：仅文档调整，未改代码；v0.5.8 开工前按规则 1 核对 `AppConstants.Version`（届时需先升到 0.5.8）。

**2026-10-29** — 功能：面包屑地址栏（PathBreadcrumb，v0.5.5 第一项）
  - **背景**：三处路径输入框各自实现（主窗口 `AddressBar` 与 QuickPathPicker / CustomFilePickerDialog 的 `AutoCompleteBox`），行为不一致：主窗口按 Enter 才跳转、编辑器里看不见层级、长路径整串显示、`Ctrl+L` 无处可挂。
  - **控件**：新建 `src/MantisZip.UI.Avalonia/Controls/PathBreadcrumb.axaml(.cs)`（95 + 496 行）。单行 Grid 四层：全宽透明 `BlankClickTarget`（承接末尾空白点击，段按钮在其上层优先命中）、`SegmentsPanel`（段按钮 / 末段加粗 / `›` 分隔 / `…` 折叠）、`EmptyHint`（磁盘空路径占位，整行可点进编辑）、`EditBox`（`AutoCompleteBox`，`MinimumPrefixLength=0`，补全源由宿主注入）。浏览/编辑双态互斥，`ClipToBounds` 裁剪超长段，每段 ToolTip 保完整路径。
  - **契约**：`Path` 是 `StyledProperty` 且**默认 OneWay**（控件从不回写，跳转只经 `NavigateRequested`，避免绑定环）；`PathKind`（Virtual / Disk）、`FilterMode`、`MaxSegments=6`、`ArchiveRootTooltipKey`、`EditPlaceholderKey`、`EditCompletionProvider` 由宿主注入；`Text` 复刻旧 `AutoCompleteBox.Text` 语义（编辑态取编辑框文本），供「保存」模式取文件名回落。
  - **路径解析**：Virtual 以 `/` 切段、根段为 📦 且可点回根；Disk 首段（盘符 / UNC 根）不可点，其余段可点；UNC 前两段合为整体根；非绝对路径退化为首段不可点 + 其余可点；段数 > `MaxSegments` 时保留首段与末尾 `MaxSegments-2` 段、中间折成一个 `…`（点击忽略）。
  - **三处接入**：①主窗口 `ArchiveContentView`（Virtual + `CurrentFolder` 单向绑定 + `NavigateToFolderPath` + `FolderPaths` 补全），删除 `AddressBar_KeyDown`；②`QuickPathPicker`（Disk + `#RootControl.Path` 单向绑定 + 历史/父目录前缀补全 + `CoerceToDirectory` + `PathHistoryManager.Record`），删除 `InitAutoComplete`/`PathInput_TextChanged`/`PathInput_KeyDown` 与全部 `PathInput.Text` 赋值，4 处浮层入口前 `CloseEdit()`；③`CustomFilePickerDialog`（Disk），`NavigateRequested` **逐字照抄**原 `PathAutoComplete_KeyDown` 分支（`Directory.Exists`→`NavigateTo` / `File.Exists`→`TryConfirmFile`，**无模式门**），并把 `GetSaveFileName()` 的回落也改成 `PathCrumbs.Text`（计划漏列的第 4 处）。
  - **Ctrl+L**：控件在 `OnAttachedToVisualTree` 时挂到 TopLevel 的**隧道**阶段监听 `KeyDown`，因此窗口内任意焦点位置都能直达地址栏，宿主无需逐个窗口接线；`DetachedFromVisualTree` 退订（含 `LocalizationManager.CultureChanged`）。
  - **i18n**：新增 `Breadcrumb_ArchiveRoot`（虚拟根 ToolTip）/ `Breadcrumb_EditPlaceholder`（编辑态与空磁盘占位）三语；删除 `Nav_AddressBar` / `Picker_AddressPlaceholder` / `QuickPath_SelectFolder`；`MainWindowViewModel.UpdateLocalizedStrings()` 的 keys 数组同步移除 `Nav_AddressBar`（否则规则 13 守卫报「登记了但三语缺 key」）。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbTests.cs` 6 个 `[AvaloniaFact]`（Virtual 分段与末段加粗、Disk 盘符不可点、空 Disk 显示占位、点中间段上抛 `NavigateRequested("C:\Users")`、9 段折叠为 6 段、编辑态 Enter 上抛 / Esc 不上抛）。踩坑两处：取末段要排除 `crumbSep` 分隔符；虚拟根图标/前景色必须用 `TryFindResource`（`FindResource` 在资源未加载时返回 `UnsetValueType`，强转抛 `InvalidCastException`）。
  - **验证**：Release 构建 0 警告；ui-tests 全绿；`-Task check` 版本 0.5.5 六处 / 三语 1364 key / 8 项守卫全绿；真机打开 `CustomFilePickerDialog` 取证显示 `E: › AI › IndexTTS2-SonicVale` 三段。
  - **状态**：代码与自动化验证完成；段点击导航一致性、`TryConfirmFile` 回车直确认、QuickPathPicker 四宿主、亮暗主题 × 三档紧凑度、切语言刷新等**真机冒烟项**列在计划末「未做」。
  - **实施后追加（同日，按真机反馈修正五点）**：
    - **末段改为可点进编辑**：原来只有「点末尾空白 / `Ctrl+L`」能进编辑态，路径一长末尾就没有空白，等于没有入口；现在末段（当前目录，加粗）是按钮，单击进编辑态并全选文本，且**不再上抛 `NavigateRequested`**（不导航到自己）。
    - **盘符段改为可点**：上抛 `C:\`（带尾分隔符）而不是 `C:`——后者是「驱动器相对路径」，下游 `CoerceToDirectory` 会解析成该盘当前目录，这才是当初判它「不可点」的真正原因。UNC 根仍不可点。
    - **外壳可见**：加 `Border.crumbShell`（`ThemeSurfaceBgBrush` 底 + `ThemeBorderLightBrush` 边框 + `BorderRadius` + `SpacingXxsThk` 内边距），hover 边框升 `ThemeBorderBrush`，编辑态经 `:editing` 伪类换 `ThemeAccentBrush`——此前透明底与窗口背景融为一体，用户看不出这里是导航栏。
    - **分隔符换真图标**：`TextBlock "›"` → `PathIcon`（`IconChevronRight`，12×12，`ThemeTextSecondaryBrush`），资源未加载时退化回字形；段按钮内边距 `4` → `2,0`。
    - **修掉「编辑态打字没反应」真 bug**：`AutoCompleteBox` 自身不接收文本，`EditBox.Focus()` 只把焦点交给容器，模板里的 `TextBox` 从未聚焦（无头诊断 `focusedElement=AutoCompleteBox`、真机输入 `zzz` 文本不变）。改为 `ApplyTemplate()` 后取内部 `TextBox` `Focus() + SelectAll()`（模板未就绪时 `Dispatcher.Post` 重试）；Enter/Esc 改挂内部 `TextBox` 的 `KeyDown`，因为 `AutoCompleteBox` 会吞掉 Esc。
    - **回归**：`PathBreadcrumbTests` 扩到 7 例（末段可点进编辑、盘符上抛 `C:\`），新增 `PathBreadcrumbHitTestTests` 2 例（用真实指针坐标点段按钮，防被 `BlankClickTarget` 抢走）；真机取证 4 张（默认外壳 / 编辑态打字替换 / Esc 还原 / 点盘符到 `E:\` 与点中间段到 `E:\AI`）。
    - **教训**：无头 `CaptureRenderedFrame()` 不渲染几何图形（`PathIcon`、`Shapes.Path` 都不出现），面包屑图标「缺失」曾因此误判；视觉取证一律走真机 `CopyFromScreen`。
  - **实施后追加 2（同日，两处真机反馈）**：
    - **编辑态高度跳动**：浏览态段按钮 `MinHeight=20`（外壳 = 20 + `SpacingXxsThk` 上下 8 + 边框 2 ≈ 30），编辑态 `AutoCompleteBox` 带 Fluent 主题默认最小高度（约 32）⇒ 进出编辑态整行高度变化、下方内容跳动。修法：`EditBox` 固定 `Height="20"` `MinHeight="0"` `Padding="0"`，并加样式 `AutoCompleteBox /template/ TextBox`（透明底、无边框、`Padding=0`、`MinHeight=0`），否则外壳里会再套一个圆角输入框。真机取色实测两态外壳都占 y=47..76（30px）。
    - **候选下拉点击无效（三个叠加原因）**：①候选项在 `Popup` 里，不在窗口可视树内；②`AutoCompleteBox` 在**按下**瞬间就关闭下拉并把内容摘出可视树，提交挂 `PointerReleased` 永远收不到；③打字时它会把首个候选自动设为 `SelectedItem`，因此在 `SelectionChanged` 里提交会导致「输到一半就自动导航」（实测输入 `E:` 即跳走）。修法：`DropDownOpened` 时把 `PointerPressed` 挂到 `Popup.Child`（实测类型是 `Border`，不是 `ListBox`），从 `e.Source` 向上找 `ListBoxItem` 取其 `DataContext` 提交；同时 `EditBox.IsTextCompletionEnabled = false`（默认开启会把候选剩余部分直接写进 `Text`，与本控件每次 `TextChanged` 重建 `ItemsSource` 叠加后把输入串写成 `E:E:\AEW\` 这种鬼样子）；`EditBox_LostFocus` 的延后判断里把「焦点在 `PopupRoot` 里」也算作仍在本控件内。
    - **回归**：新增 `tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbSuggestionClickTests.cs`（挂 Fluent 主题 + `ThemeLight.axaml` 后打开下拉，从 `Popup.Child` 子树取 `ListBoxItem` 直接 `RaiseEvent(PointerPressed)`，断言上抛选中路径且退出编辑态；无头下不挂主题则 Popup 根本不实例化）。
    - **真机证据**：`%TEMP%\m1-drop.png`（输入 `E:\A` 出现 8 条候选、文本不再被写乱）、`%TEMP%\m2-after.png`（点第 2 行 `E:\AI` 后地址栏变 `E: › AI`、列表切到 `E:\AI`）。
    - **崩溃修复（同日，真机反馈「测候选下拉时崩了」）**：事件日志抓到 `System.ArgumentOutOfRangeException: Index was out of range` at `Avalonia.Controls.ItemsSourceView\`1.GetAt` ← `SelectedItems.GetEnumerator` ← `InternalSelectionModel.OnSelectionChanged` ← `SelectionModel.CommitOperation` ← `set_SelectedIndex` ← `SelectingItemsControl.set_SelectedItem` ← `AutoCompleteBox.CloseDropDown` ← `PopulateComplete` ← `PopulateDropDown` ← `TextUpdated`。根因：我们在 `TextChanged` 里**同步**替换 `ItemsSource`，而 AutoCompleteBox 正在同一次 `TextUpdated` 内部关下拉并把 `SelectedItem` 写回选择模型，索引对不上就崩。修法：`ScheduleSuggestionUpdate()` 把候选刷新 `Dispatcher.Post` 到 `Background` 优先级（带代次号丢弃过期请求），并在换 `ItemsSource` 前先 `SelectedItem = null`。验证：真机压测连续三轮「快速输入 8 字符 + Esc」再点候选，进程不退出、事件日志无新条目；无头用例 `TypingWhileDropDownOpen_DoesNotThrow` 只是冒烟，**改回同步也照样绿**（无头没有真实选择适配器路径），已在该用例注释里写明。
    - **实施后追加 3（同日，真机反馈三点）**：①**候选下拉在延后刷新后不再自动打开** —— 修崩溃把候选刷新挪到 `DispatcherPriority.Background`，控件自己那次 `TextUpdated` 早已走完并关掉下拉，于是「打字有候选」只在第一下有效；修法是刷新完显式 `EditBox.IsDropDownOpen = _isEditing && list.Count > 0 && !string.IsNullOrEmpty(Text)`。②**主窗口地址栏偏窄** —— `ArchiveContentView.axaml` 的 `PathBreadcrumb` 由 `Height="ControlHeightSm"`（Normal 26）改 `ControlHeightMd`（Normal 32）；对话框里那两处保持 `ControlHeightSm`。③**编辑态预填末尾分隔符** —— `EnterEditMode()` 走新增的 `BuildEditInitialText(Path)`：非空路径且末尾没有分隔符时补一个（Disk 补 `\`、Virtual 补 `/`），同时 `TryFocusInnerTextBox()` 从 `SelectAll()` 改成 `CaretIndex = Text.Length`，直接敲子目录名就能接着输入（要整条替换按 Ctrl+A）。配套补 3 个用例（Disk 三组 InlineData、Virtual 补 `/`、空路径不补）。
    - **实施后追加 4（同日，设置页对比度）**：设置 → 路径面板里地址栏「跟背景区分不开」—— 外壳原来用 `ThemeSurfaceBgBrush`（#FFFFFF），与设置卡片底色同色；改成 `ThemeHeaderBgBrush`（Light #F0F0F0 / Dark #2A2A2A）+ `ThemeBorderBrush` 边框，hover 再深一档（`ThemeButtonBgBrush`），编辑态换回 surface 底 + 强调色边框。实测采样：浅色卡片上 #F0F0F0 对 #FFFFFF、深色卡片上 #2A2A2A 对 #252525，两种主题下都能看出是输入区。
    - **实施后追加 6（同日，高度收进控件）**：原来高度档位散在宿主（主窗口 `Height=ControlHeightMd`、对话框 `MinHeight=ControlHeightSm`、`QuickPathPicker` `MinHeight=ControlHeightMd`、`UiTestWindow` 三张演示卡 `Height=ControlHeightSm`），控件内部还写着 `MinHeight=ControlHeightSm` —— 四处不一致，「调一次高度要改五处」。改为控件自带 `MinHeight={DynamicResource ControlHeightMd}`（32），**全部宿主与演示卡一律不写 Height / MinHeight**；回归用例断言默认高度 = 32。副作用：对话框地址栏由 26 变 32；同行的 5 个方形按钮（← → ↑ 系统浏览 添加收藏）也一并由 `ControlHeightSm` 提到 `ControlHeightMd`，整行 32px 齐平（`Dialogs/CustomFilePickerDialog.axaml` Row 0 段内 5 处）。
    - **实施后追加 5（同日，真机反馈：编辑态高度跳动）**：进编辑态整行变矮 13px、下方内容跟着位移。根因是外壳高度由内容决定 —— 段按钮 20px、空路径占位文案 17px + 上下各 8px Margin = 33px、编辑框 20px，三种内容三种高度（实测设置页浏览态 43 / 编辑态 30）。修法：内层 `Grid` 钉 `MinHeight=20`、占位文案去掉上下 Margin；三处宿主（主窗口 / 文件对话框 / 设置页）实测浏览态与编辑态均为 30px。回归用例 `tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbLayoutTests.cs`（3 例：有分段 / 空路径 / 虚拟路径），把修复退回会报 `Expected 42 / Actual 30`。排错经验记入 `docs/MAINTENANCE.md` §8。
  - **实施后追加 4（同日，样式抽取）**：地址行按钮（后退 / 前进 / 向上一级 / 系统浏览 / 收藏）的尺寸与配色原本逐个写在 `Dialogs/CustomFilePickerDialog.axaml`（5 个按钮各写 `Width="32"` + `MinHeight` + 三色，共 25 行）→ 抽成 `App.axaml` 的全局样式 `Grid.addrRow > Button`（`ControlHeightMd` 方块、`Padding=0`、内容居中、`ThemeButtonBgBrush` / `ThemeTextPrimaryBrush` / `ThemeBorderBrush`），容器只需 `Classes="addrRow"`，按钮只剩 `x:Name` / `Grid.Column` / `Click` / `ToolTip.Tip`。Avalonia 的 `Style` 作用域是「命中选择器的元素」，所以「自动」只发生在标了 `addrRow` 的容器内部；用法与两个坑（只匹配直接子级、按钮不要包进 `StackPanel`）已写进 `AGENTS.md` 规则 4。验证：Release 构建 0 警告、真机截图与抽取前逐像素相同（sha256 一致）、ui-tests 全绿、`-Task check` 8 项守卫全绿。
**2026-10-29** — 原型：文件选择器去弹窗化（内嵌 CustomFilePickerControl）交互原型
  - **产物**：`docs/prototypes/embedded-file-picker.html`（1383 行 / 约 65 KB，单文件、无依赖、纯静态）。三个入口可切换：压缩设置 / 解压设置 / 选择要解压的文件；深浅双主题；URL 参数可钉死任意状态（`?scenario=…&tab=…&mode=…&nav=…&pickdir=…&qptab=…&qpq=…&preserve=0&theme=…`）。
  - **覆盖的计划点**：①选择器内嵌进设置窗口（不再弹第二个窗）②去掉右侧累积面板、改为下方「已选」列表双向同步 ③左侧 QuickPathControl（收藏/历史/窗口/目录树 + 搜索）④压缩窗 Tab 顺序「输出设置 → 添加文件 → 压缩设置 → 文件过滤」⑤解压窗「添加压缩包 / 输出设置 / 解压设置」⑥解压对象 = 压缩包，`选择要解压的文件` 页按条目解压 ⑦输出设置页内嵌目录浏览。
  - **本轮定下的交互（已写进计划）**：输出目录**单击目录行＝选中为目标、双击＝进入**；↑ / 面包屑 / 收藏只换浏览位置；**删除「使用当前目录」按钮**（`AppSettings.ExtractDestination` 的 `last` 会记住上次目标，跟随浏览会冲掉记忆）；文件夹模式**只列目录**，底部留一行「本目录下另有 N 个文件」；目标目录不存在时提示「（尚不存在，确定时新建）」；输出设置页同样带左侧 QuickPathControl。
  - **QuickPathControl 1:1 还原**：4 个方形 ToggleButton（书签/历史/窗口/文件夹，图标直接取 `AppIcons.axaml` 的 geometry 内联成 SVG）+ 搜索框（目录树 Tab 下隐藏）；两行式条目（名称 + 灰色完整路径，`MaxWidth` 截断）；搜索时跨收藏/历史/窗口聚合并在行尾显示来源标签（⭐/🕐/🪟）；目录树根为「本地磁盘 (C:)」+ 惰性展开。
  - **验证**：`node --check` 抽取脚本通过；Edge headless 截图逐状态目视（收藏 / 目录树 / 搜索 / 输出设置 / 解压到 / 浅色主题），并用「已选项大小 vs 预览树大小」两个数字交叉校验（曾借此抓到 `dirOf()` 少切一个字符导致大小全 0 的缺陷）。
  - **状态**：计划 `.omo/plans/未开始/embedded-file-picker.md` 的「原型」行已指向本文件，并补了「输出目录手势」「QuickPath 1:1 还原」两段约定；实现（v0.5.5 第二项）尚未开工。
**2026-10-29** — 计划调整：A 档改为「按版本阶段交付」并重排 A/B 档归属
  - **背景**：原来的 A 档是「A1 / A2」两个大阶段，每阶段 40-60h、一批做完才发版；实际执行时「做完全部才发」让反馈周期太长，且阶段内部条目优先级差异很大（有的 4h 有的 14h），中途来不及调整。
  - **变更 1（阶段 = 版本号）**：A 档改写成四个发布阶段 —— `v0.5.5` 文件选择与导航（约 14-24h：面包屑地址栏 + 文件选择器去弹窗化）、`v0.5.6` 文件列表体验（约 9-13h：列表缩略图三布局 + 骨架态实时计数 + ICO 自身图标）、`v0.5.7` 预览与接线质量（约 15-21h：Office 预览切片 3 + AXAML 编译绑定）、`v0.5.8` 小活清仓（约 14-20h，6 项 2-4h 碎片，作缓冲池可裁剪）。每阶段自带验收口径。
  - **版本核对约定**：开工某阶段前先看 `src/MantisZip.UI.Avalonia/AppConstants.cs` 的 `Version` 是否等于该阶段版本号，**不一致就停下来问用户**是否先升版本（不擅自改，规则 2）；阶段完成 = 发版打 tag → 计划归档 → 与用户讨论从 B 档择优补下一阶段。该约定写进 `AGENTS.md` 规则 1。
  - **变更 2（升降档）**：**降 B 档** —— 压缩包内重命名（8-10h）、编辑操作序列含 P2/P3（P1 12-16h + 8-12h）、自包含体积优化（4-6h）：前两项是引擎级改造（复用频率低、整包重写回归风险大），体积优化目标已改写为「先测基线」、与现有依赖的兼容成本高于收益。**升 A 档** —— 文件列表缩略图（4-6h，v0.5.6）、文件选择器内嵌（8-16h，v0.5.5）、骨架态实时进度计数器（3-4h，v0.5.6），另把 ICO 自身图标提到 v0.5.6。理由：用户调研显示「看得见的现代感 / 少一次弹窗 / 打开大包有反馈」的收益高于引擎内部重构。
  - **变更 3（滚动管道）**：A 档不再是一次排死的清单——每完成一版与用户讨论一次、从 B 档择优补入后续阶段，工时超了直接砍尾部或退回 B 档。同时把「实现阶段时尽量拆多个子代理并行」写成执行约定（按任务边界分派、每个子代理只碰约定文件、构建与测试由父 agent 统一跑，避免 `obj/bin` 互锁）。
  - **同步范围**：`docs/PLAN.md` 改动五处（`最后更新` 日期、`这份文档怎么读` 的档位表 A 行、A 档整段重写、B 档整段重写 + 三行降级项置顶、`依赖链与联动` 里重命名/暂存区改 B 档与缩略图标 v0.5.6）；`AGENTS.md` 规则 1 增「阶段开工前核对版本号」；9 个计划文件头部档位行同步（`archive-rename-entry` / `archive-edit-operation-sequence` / `selfcontained-size-optimization` 改 B 档，`path-breadcrumb` 标 v0.5.5 第一项，`embedded-file-picker` 标 v0.5.5，`file-list-thumbnails` / `skeleton-progress-counter` / `ico-file-icon-extract` 标 v0.5.6，`axaml-compiled-bindings` 标 v0.5.7）。
  - **验证**：`-Task check` —— 版本号 0.5.4 六处一致、三语 1365 key、8 条守卫全绿。

**2026-11-02** — 计划：进度窗口「文件冲突自动处理」控件（TeraCopy 式）设计立项 + 可交互原型
  - **需求**：用户提出「模仿 TeraCopy，在 `ProgressWindow.axaml` 里加一个设置文件冲突自动处理的控件」，先讨论再动手。定口径：① 运行中随时切换、立即生效；② 解压 + 压缩都要；③ 保留现有 `ConflictDialog`（默认「询问」仍弹窗）；④ 实例级不回写全局设置；⑤ 布局 = 信息区首行与「少 / 中 / 完整」同排。
  - **勘察结论**（决定可行性的两条）：① 引擎**每个冲突都重读**一次策略（`Utils/FileConflictHelper.cs:24,72`），所以「运行中改策略、对之后的冲突立即生效」引擎侧天然成立、不用动引擎；② 但策略在进引擎前被 `SelectedItemsExtractService.CreateExtractOptions`（`:127`）烤成 `ArchiveOptions` 快照，进度窗口拿不到引用 —— 只在 XAML 加控件会变成「点了没反应」的死开关（规则 23 事故原型）。解压三引擎全部经 `FileConflictHelper` 这一个决策点；压缩是另一条链（`Core/Services/CompressService.cs:453` 按**输出包**判定一次，枚举是 `Overwrite/Add/Rename/Cancel`），`CompressFlow.CreateResolver`（`:123`）前端可直接挂实时源。
  - **设计**：Core 只加一个可选 `ArchiveOptions.ConflictActionProvider`（默认 `null`，不传与旧行为逐字节一致）——不用「恒 Ask + resolver 自行决定」，否则每个冲突都要构建 `FileConflictInfo`（含 `GetUniquePath` 目录探测）。解压侧 live 模式 = `Ask` + provider + resolver，**下拉成为唯一事实源**：勾「应用到全部」时把下拉同步成该动作（用户可见可改回），闭包记忆降级为退路。压缩侧 `CreateResolver` 加可选 `livePolicy`，不改 Core。两侧暂停恢复后先查下拉，避免「暂停后改策略再继续又重弹」。能力位与接线同源（不接线就传 `None` 隐藏），杜绝死开关。
  - **布局定稿（2026-11-02）**：信息区 `Border` 内首行改 `Grid(Auto,*,Auto)`——左「少 / 中 / 完整」、右「冲突时: 下拉」。**不新增 `RowDefinition`**，`RootGrid` 保持 7 行、Toast `RowSpan` 不变（比独立行少改两处、省约 28px 高度）；500px 最小宽度下允许折成两行。信息区底色是 `ThemeSplitterBgBrush`，ComboBox 需显式 `ThemeSurfaceBgBrush` 背景。
  - **附带发现 → KI-010**：`ExtractArchiveHere` / `ExtractArchiveToName` / `SmartExtract` 三条「原地解压」路径调用 `ExtractService.ExtractAsync` 时不传 `ArchiveOptions`（`ViewModels/MainWindowViewModel.Extract.cs:59,104,325`），引擎回落默认 `Overwrite` —— 即使设置成「询问」也恒静默覆盖，从不读 `AppSettings.FileConflictAction`。已按规则 21 登记 KI-010（阻塞类型「等计划」，复评条件 = 本计划 Phase 3 落地），并由 Phase 3 顺带修复。
  - **产出**：`.omo/plans/已完成/progress-window-conflict-policy.md`（现状坐标 / 4 条口径 / 数据流 / Core 改动 / 解压+压缩接线 / 入口矩阵 / 12 条手工验收 / 风险表 / 5 阶段任务 / 待确认项）、`docs/prototypes/progress-window-conflict-policy.html`（可交互原型：三种布局可切换、解压 6 档 / 压缩 5 档、弹窗与「应用到全部」联动、运行中切换、暂停改策略、800/500px 宽度对照）、`docs/PLAN.md` B 档登记、`docs/KNOWN_ISSUES.md` KI-010。
  - **状态**：仅设计阶段，**未改任何产品代码**（在 `plans` 分支完成，遵守规则 19）；开工时切 `alpha`，从 Phase 1（Core `ConflictActionProvider`，约 1h）开始。

**2026-10-30** — 新增：压缩端「完成后打开输出目录」（与解压端对称，三层入口）
  - **需求**：解压端早就有「解压完成后打开目标目录」，压缩端一直没有。用户要求补齐，并拍板三点 —— 打开时**顺带选中刚压出来的包**、多包（`CompressOutputMode.Separate`）模式**只开一次**（用第一个输出）、进度窗口底部**也要有**实时开关。
  - **结构差异（为什么不是照抄解压端）**：解压有「无对话框直达」的入口，所以解压端要在会话里补一次无对话框开关；压缩的所有 GUI 入口都先弹 `CompressSettingsWindow`，不需要那半层。真正要补的是三层入口 —— 设置页默认值、对话框每-run 初值、进度窗口实时开关 —— 加上成功后的收尾动作。
  - **修法**：① `AppSettings.OpenFolderAfterCompress`（默认 `false`）+ 设置页「压缩 → 常规 → 压缩选项」复选框，`SettingsWindowViewModel` 按同型补齐属性 / ctor 镜像 / `Save()` 落盘 / 文化切换通知四处。② `CompressSettings` 记录末尾追加 `bool OpenFolderAfterCompress = false`（带默认值，既有构造点零改动）+ 压缩设置对话框独立分组 + `CompressSettingsViewModel` 镜像与 `BuildSettings()` 透传（不回写设置）。③ 进度窗口底部复用解压端同一个开关：`ProgressViewModel` 新增 `OpenFolderToggleTipText`（按流程取 `Compress_OpenFolderAfter` / `Settings_Extract_OpenFolderAfter`）、`SetCompressPostActions(openFolder, openFolderSeed)` 与私有的 `SetOpenFolderToggleFlow`（解压侧 `SetExtractPostActions` 开头先复位流程标记），`ProgressWindow` 转发 `SetCompressPostActions` / `OpenFolderAfterCompressValue`，XAML tooltip 改绑 `OpenFolderToggleTipText`。④ 收尾：`CompressSession(..., Func<IReadOnlyList<string>, Task>? openOutputFolder = null)` 构造注入能力（null = 该宿主没有这个能力），`ConfigureWindow` 只在有能力的宿主上显示开关并把设置值作为种子，`Operation` 结束时捕获 `OpenFolderAfterCompressValue`（presenter 随后关窗就读不到），成功后 `await _openOutputFolder(displayPaths)`，位置在 `_recordOutputHistory` 与 `WritePasswordToLibrary` 之后。GUI 注入 `CompressFlow.OpenOutputFolderAsync`（Windows 走 `explorer.exe /select,"<产物>"`，其它平台打开目录，异常只记 `App.DebugLog`）；CLI 右键弹窗（`App.CliCompress.cs:107`）与测试流程（`Controls/Menus/TestMenuView.axaml.cs:129`）保持 `new CompressSession()` ⇒ 开关不显示、也不会弹资源管理器。遵守 `CompressRunContext` 的三条禁令：不加「是不是 CLI」这类宿主身份布尔、不塞业务数据、不加可变回传通道。
  - **本地化**：新增 `Settings_Compress_OpenFolderAfter` / `Compress_OpenFolderAfter` 两个 key，三份 `strings.*.json` 插在 `"Settings_Compress_PreserveRoot"` 之后并保持 UTF-8 with BOM。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/CompressOpenFolderAfterTests.cs` 8 例 —— 设置记录默认不开、压缩流程显示压缩文案、解压流程切回解压文案、无能力位隐藏开关、会话按开关调用打开端口（拿到 `displayPaths`）、关闭时不调用、无能力时即使开着也不调用、空路径不抛。
  - **验证**：avalonia（Release）0 警告；`tests`（2 条存量警告）与 `ui-tests`（0 警告）全绿；`i18n` 1388 key 三语一致；`check` 0.5.4 六处；`guards` 8/8。
  - **边界**：多包模式只开一次（第一个输出）；`Separate` 产物分散在不同目录时也只开第一个；打开失败只写日志不弹错。
  - **同日实测反馈（两处缺陷）**：① 勾选被放进压缩对话框的「密码设置」页签，而该页签里的加密内容随 `Encrypt` 隐藏，用户按常规页签翻找不到 —— 移到「常规」页签、「输出模式与路径」分组正下方的独立分组，与输出相关的选项放在一起。② 移好之后勾选框只有一个方框没有文字：`CompressSettingsWindow.axaml` 绑定 `LocalizedStrings[Compress_OpenFolderAfter]`，但 `CompressSettingsViewModel` 构造函数里的本地化注册块（`LocalizedStrings["Key"] = LocalizationManager.T("Key")` 一长串）漏了这一行，字典取不到 key 就渲染空白，构建与测试都不会报错 —— 补上注册行后恢复正常。
  - **同类既有缺陷（顺带修）**：按同一判据扫全仓 XAML，发现解压对话框「加速」页签底部的提示 `Extract_ParallelNotSavedHint`（「以上选项仅对本次解压生效，不会修改默认设置」）自该页签加入起就没有登记进 `ExtractSettingsViewModel` 的 `keys` 数组，一直显示空白；补登记。
  - **守卫**：新增 `tests/MantisZip.UI.Avalonia.Tests/LocalizedStringsWiringTests.cs` 3 例 —— ① 前置自检（能从测试输出目录找到仓库根且扫到 >100 条引用，防止扫空集合假通过）；② src 下每个 `.axaml` 里 `LocalizedStrings[Key]` 引用的 key 必须在某个 `.cs` 中以 `"Key"` 字面量出现（即真的被某个 ViewModel 登记进字典）；③ 该 key 必须在三份 `strings.*.json` 里都存在。局限写在文件头：只证明「某处登记过」，不证明登记的正是该 XAML 的 DataContext，也不校验空串（后者归 `-Task i18n`）。

**2026-10-30** — 约定：RELEASE_NOTES 条目统一精简到「一到两句」（`AGENTS.md` 规则 18 补充）
  - **起因**：v0.5.4 发布说明初稿沿用旧写法，单条 200–400 字、三到五个分句，把根因推演、实现取舍、旁支细节一并写进发布说明；用户反馈「你这个介绍的文本，有的太长了，尽量每行控制在一两句就行」。
  - **已做**：v0.5.4 三节（界面 / UI、修复 / Fixes、安装包 / Installers）26 条中文条目全部重写为一至两句（平均 120 字、最长 168 字），英文镜像同步压缩；顺带清掉节内多余空行（条目之间统一一个空行）。提交 `3ab79d7d`。
  - **只改 v0.5.4**：历史章节（v0.5.3 及更早）保持原样 —— 用户明确「只改 v0.5.4」，新约定只约束今后写的条目。
  - **规则同步**：`AGENTS.md` 规则 18 补两条 —— ① **篇幅：每条只写一到两句**，只留「用户看到的变化 + 关键数字 / 开关位置」，根因、实现细节、架构选择归 `docs/progress-avalonia-detail.md`；判断标准是不超过两个句号 / 句点，超了就删「此前为什么这样」那半句，不要靠加括号往里塞。② **每条独立成行**，条目之间一个空行，截图占位紧跟在对应条目之后。

**2026-10-30** — 修复：打开中的压缩包被删除 / 被替换后状态残留（解压删源包、外部删除、同名替换）
  - **症状**：打开一个压缩包 → 解压并勾选「解压完成后删除压缩包」→ 解压完成后包被送进回收站，主窗口仍显示「已打开这个包」，条目树、预览、标题全在；此后解压 / 添加文件 / 删除条目 / 刷新都作用在一个不存在的路径上（`ExtractService` 抛「Archive file not found」，部分入口的 catch 只写 `App.DebugLog` 后静默返回 false）。用户补充：包被别的软件删除 / 杀毒隔离 / 网盘同步搬走时同样会停在这个状态。
  - **根因**：删除是「解压收尾动作」——`App.TryDeleteArchiveAfterExtract`（`App.CliExtract.cs`）只把文件送回收站，不通知任何 UI；全仓没有 `FileSystemWatcher`；于是 `CurrentArchivePath` / `Entries` / `IsArchiveLoaded` 全留在内存里，界面在说谎。而且判定只靠「路径存在」不够：同名文件被换成另一个包时路径依旧存在，继续编辑会写坏别人或静默失效。
  - **修法**：① 新增 `src/MantisZip.UI.Avalonia/Services/ArchiveFileGuard.cs` —— `ArchiveAvailability { Unknown, Available, Missing, Replaced }`；`TryCreate` 取「压缩包 + 分卷集（`ArchiveVolumeSet.EnumerateVolumes`）」快照（长度 + `LastWriteTimeUtc` + 卷数），`FileSystemWatcher` 监听所在目录并按本包文件名 / 分卷前缀过滤，事件去抖 250 ms 后复查；UNC、目录不存在或 watcher 创建失败降级为 2 秒 `DispatcherTimer` 轮询；`Check()` 三态判定 —— 卷数变少或文件消失 = `Missing`，卷数变多、长度或修改时间变化 = `Replaced`；状态变化写 `lifecycle.log`（`archive-guard changed state=…`）。② `MainWindowViewModel` 新增 `ArchiveAvailability` + `AttachArchiveGuard`（`LoadArchiveAsync` 成功后）/ `DetachArchiveGuard`（`ClearArchiveInternal`，换包与关包都走）/ `EnsureArchiveAvailable()` / `SyncArchiveStateAfterExtract()` / `CloseArchiveAfterRemoval()` + 两个 `RelayCommand`（`ReopenUnavailableArchive` / `DismissUnavailableArchive`）；`CanDeleteEntries` 追加 `!IsArchiveUnavailable`。③ `Views/MainWindow.axaml` 内容区顶部新增只读横幅（`IsArchiveUnavailable` 时显示，警告图标 + `Main_ArchiveMissing_*` / `Main_ArchiveReplaced_*` 文案 + 重新打开 / 关闭两个按钮），条目树仍可滚动查看。④ 入口守卫：解压族 4 个命令、选中项 2 个、测试 2 个、`AddFiles` / `DeleteFiles` / `RefreshArchive` 开头统一 `if (!EnsureArchiveAvailable()) return;`。⑤ 自己删包：`MainWindowViewModel.Extract.cs` 四处 `TryDeleteArchiveAfterExtract` 之后、以及 `Views/MainWindow.axaml.cs` 的 `ShowExtractSettingsDialog` 闭包 `outcome.IsCompleted` 分支，都调 `SyncArchiveStateAfterExtract()` —— 源包不在了就关包并写状态「压缩包已移入回收站，已关闭」。
  - **i18n**：新增 9 个 key（`Main_ArchiveMissing_Title` / `_Detail`、`Main_ArchiveReplaced_Title` / `_Detail`、`Main_ArchiveUnavailable_Reload` / `_Close`、`Status_ArchiveMissing` / `Status_ArchiveReplaced` / `Status_ArchiveMovedToRecycleBin`），三语同步，1377 → 1386；`Main_ArchiveUnavailable_*` 两个按钮文案登记进 `UpdateLocalizedStrings()` 的 keys 数组。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/ArchiveFileGuardTests.cs` 10 例 —— 不存在路径返回 null、完好文件 Available、删除后 Missing 且只通知一次、同名重写变 Replaced、分卷缺卷 Missing、Dispose 后不再上报、VM 横幅属性与文案、`EnsureArchiveAvailable` 拦截、`SyncArchiveStateAfterExtract` 源包消失时自动关包。
  - **验证**：`build -Target avalonia -c Release` 0 警告；`tests`（2 条存量警告）与 `ui-tests`（0 警告）全绿；`i18n` 1386 key 三语一致；`check` 0.5.4 六处；`guards` 8/8。
  - **边界**：分卷包按「整套卷」判定（缺任一卷即 Missing）；网络路径用轮询，最坏 2 秒才更新；改名 / 移动到同目录外按 Missing 处理（重新打开即可）。

**2026-10-29** — 改进：文件关联 / 「打开压缩包」筛选改为两列勾选，格式清单收敛到单一事实源，自定义扩展名关联后用专属图标
  - **需求**：用户先问「设置里默认扩展名加上 001，是不是就能跟打开对话框过滤完全一致」，随后选定方案 B（单一事实源）并追加「每个扩展名前面两个勾：一个文件类型关联、一个对话框筛选」，另报「自定义扩展名关联后显示空图标，改用 `Resources/Icons/custom.ico`」。
  - **问题**：两份清单各自维护 —— 打开对话框筛选 = `ArchiveEngineFactory.SupportedExtensions`（13 项硬编码）+ `*.001` + `AppSettings.CustomAssocExtensions`；设置页关联列表 = `ShellIntegration.ArchiveExtensions`（8 项硬编码）+ 7 个 `Assoc*` 布尔开关（`IsAssocEnabledInSettings` 的 switch，默认分支 false）。结果是 `.jar/.war/.ear/.apk` 能打开却不在关联清单（KI-006）、`.iso` 有勾选项、`.001` 只在筛选里、自定义扩展名关联后 `GetIconPath` 命中 `_ => null` 回落到 exe 图标位（视觉上是空白图标）。
  - **修法（Core）**：新增 `src/MantisZip.Core/Utils/ArchiveExtensionCatalog.cs` —— `ArchiveExtensionInfo(Extension, Format, IsSplitVolume, ListedInSettings, AssociateByDefault, ShowInDialogByDefault)` 逐条声明，`All` 的顺序即设置页显示顺序（`.tar.gz` 与 `.tgz` 同义只列一行；`.001` 为 `IsSplitVolume: true` 的分卷占位；`.jar/.war/.ear/.apk/.iso/.001` 均 `AssociateByDefault: false`）；派生 `EngineExtensions`（去掉分卷占位）/ `Listed` / `DefaultAssocExtensions` / `DefaultOpenDialogExtensions`，并提供 `NormalizeExtension` / `TryGet` / `Contains`。`ArchiveEngineFactory.SupportedExtensions` 改为 `[.. ArchiveExtensionCatalog.EngineExtensions]`。
  - **修法（设置与偏好）**：`src/MantisZip.UI.Avalonia/Models/AssocPreferences.cs` 新增 —— `Normalize`（去空白、小写、补前导点、去重保序）、`GetAssocExtensions` / `GetOpenDialogExtensions`（`AppSettings` 里为 `null` 时回落「目录默认值 + 自定义扩展名」，保证老配置行为不变）、`IsAssocEnabled` / `IsOpenDialogVisible` / `SetAssocEnabled` / `SetOpenDialogVisible`（`.tgz` 与 `.tar.gz` 互认）、`MigrateLegacyFlags`（7 个布尔 + `CustomAssocExtensions` → 集合）。`AppSettings` 新增 `AssocExtensions` / `OpenDialogExtensions` 两个可空集合，旧的 7 个布尔保留但只用于迁移（`ApplyMigrations` 里一次性转换并归一化）。`ShellIntegration.ArchiveExtensions` 改由目录派生，`IsAssocEnabledInSettings` 直接转 `AssocPreferences.IsAssocEnabled`。
  - **修法（设置页）**：`FormatAssocItemModel` 新增 `IsOpenDialogVisible`；`SettingsWindowViewModel` 的 `PopulateAssocItems` 改为遍历 `ArchiveExtensionCatalog.Listed`（不再手写 8 项数组），`CreateAssocItem` 从两个集合读初始态，勾选变化即时 `PersistAssocCollections()` 落盘（避免「取消关联后自愈又装回来」），批量按钮（关联全选/全不选、筛选全选/全不选）用 `_suppressAssocPersist` 抑制逐项写入后统一落盘。`SettingsWindow.axaml` 的行模板从 `Auto,Auto,*,Auto` 扩成 `Auto,Auto,Auto,*,Auto`（左勾=文件关联、右勾=打开展示），列表改成**真正的表格**：`Border` 内「表头 + 可滚动数据行」，表头是一条带底色的 `Border`（下边框 + `FontSize 11 SemiBold`），四列各带标题「关联 / 筛选 / 格式 / 当前处理程序」（前两列 ToolTip 复用已有 key，第三列用 `IconImage` 表示格式图标列）；列宽固定 `40,40,24,*,Auto` 让表头与每行严格对齐，两列勾选说明退到表格上方单独一行。
  - **修法（筛选与图标）**：`ArchiveFormatHelper.BuildOpenDialogPatterns(AppSettings)` 由右列勾选派生（自定义扩展名归一化去重、`*.001` 恒补上、全空时回落内置扩展名），`MainWindow.axaml.cs` 的打开对话框改调它；`ShellIntegration.Assoc.GetIconFileName` 抽出 switch，默认分支由 `null` 改为 `custom.ico`（文件缺失时仍回落 exe 图标）。
  - **i18n**：三语各新增 8 个 key（`Settings_Assoc_ColumnsHint` / `_AssocCheckTooltip` / `_OpenDialogCheckTooltip` / `_OpenDialogSelectAll` / `_OpenDialogDeselectAll` / `_FormatDesc_Jar` / `_FormatDesc_Apk` / `_FormatDesc_Volume`），1365 → **1373**。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/AssocPreferencesTests.cs` 9 例（目录默认值不抢 jar/apk/分卷、两个集合互不影响、`.tgz`/`.tar.gz` 互认、老布尔迁移、归一化去空白保序等）+ `ArchiveOpenDialogPatternTests` 新增 `SettingsDrivenPatterns_FollowOpenDialogColumn`（右列未勾的格式不进筛选、`*.001` 恒在）与 `AssocIconFileName_UnknownFormatsUseCustomIcon`（未知格式 → `custom.ico`）；`tests/MantisZip.Tests/ShellIntegrationAssocTests.cs` 的关联断言按集合语义重写（默认值下 jar/apk/分卷不抢、显式勾选后生效），新增 `AssocSettingsWithout(...)` 辅助。
  - **文档**：`docs/KNOWN_ISSUES.md` 的 KI-006 关闭（表格状态改「已修复（关联格式可勾选，2026-10-29）」并写入复评依据与回归测试名）。
  - **验证**：avalonia（Release）构建 0 警告；`tests` 与 `ui-tests` 全绿；`i18n` 1373 key 三语一致；`check` 版本 0.5.4 六处；`guards` 8/8。
  - **边界**：分卷占位 `.001` 只出现在「打开压缩包」筛选与列表里，不进 `SupportedExtensions`（否则会被当成独立引擎格式）；设置页仍不显示 `.tar.gz` 单独一行（与 `.tgz` 合并为一行，勾选互认）。

**2026-10-29** — 修复：分卷压缩包支持（分卷 zip 打不开 / 删源包只删首卷 / 选择器不含 .001 / 末卷损坏被当成加密）
  - **症状**：issue #70 三条 —— ① 自己压出来的 zip 分卷「用别的解压软件能打开、自己不认」；② 勾了「解压后删除压缩包」，结果只删掉 `.001`，`.002/.003` 还留在原地；③ 打开压缩包的对话框里过滤不到分卷（没有 `*.001`）。issue #69：7z 分卷包损坏时被当成「加密包」弹密码框（正确行为应是提示损坏）。
  - **根因**：① 分卷命名（`.NNN`）不在 `ArchiveEngineFactory.SupportedExtensions` 里，`GetEngineByExtension` 匹配不到扩展名 → 魔数兜底把首卷判成 ZIP → 交给 `ZipEngine`，而 SharpCompress 不支持多卷，抛 `Failed to locate the Zip Header`；7z.dll 原生支持多卷（实测同一语料 15 条目、解出 14 个文件、0 失败）。② `App.CliExtract.TryDeleteArchiveAfterExtract` 只对传入的单个路径调 `FileSystem.DeleteFile`。③ 选择器模式由 `SupportedExtensions.Select(e => "*" + e)` 派生，没有分卷形式。④ 末卷（存放 7z next-header）被改动而**长度不变**时，`ArchiveHeaderProbe.Inspect7z` 只校验了 32 字节 StartHeader 的 CRC 与「next-header 是否越界」，仍判 `Intact`；而 7z.dll 对这种包抛的异常与「无密码打开加密包」完全相同（`Invalid archive: open/read error! Is it encrypted and a wrong password was provided?`），`IsPasswordRelatedError` 于是走了密码流程。
  - **修法**：新增 `src/MantisZip.Core/Utils/ArchiveVolumeSet.cs` 作为分卷命名的**单一事实源**（`TryGetVolumeBase` / `HasVolumeSuffix` / `EnumerateVolumes`（连续编号，遇缺号即停）/ `FindFirstVolume` / `VolumeFilterPatterns`），`ArchiveHeaderProbe` 的分卷长度估算改为复用、不再自带一份正则；`ArchiveEngineFactory.GetEngineByExtension` 先识别分卷命名，基名格式为 zip/7z/rar 时一律路由 `SevenZipEngine`，并新增 `public static string ResolveVolumeAnchor(string)`（`.002` 起回退 `.001`，首卷缺失原样返回交给上游报错）；`SevenZipEngine` 的读路径（`ExtractAsync` / `ListEntriesAsync` / `ExtractEntriesAsync` / `TestArchiveAsync`）入口统一锚定首卷，写路径（`DeleteEntriesAsync` / `AddToArchiveAsync`）对分卷包直接抛 `NotSupportedException("分卷压缩包不支持增删文件，请解压后重新压缩")`（重建全部卷超出增删范围，宁可明确报错也不写坏分卷）；UI 侧 `MainWindowViewModel.LoadArchiveAsync` 先锚定首卷、`App.CliExtract.TryDeleteArchiveAfterExtract` 按兄弟卷整组送回收站、`Views/MainWindow.axaml.cs` 的打开对话框过滤补 `ArchiveVolumeSet.VolumeFilterPatterns`；`ArchiveHeaderProbe.Inspect7z` 增加 next-header 自身 CRC（字节 28..31）的**跨卷**校验（`TryReadVirtualRange` 按虚拟偏移跨卷读取，覆盖上限 4 MB），不符即 `Broken` —— CRC 覆盖存储态字节，故加密头仍能通过。
  - **测试**：新增 `tests/MantisZip.Tests/Utils/ArchiveVolumeSetTests.cs` 8 例（基名/卷号拆分、拒绝 `.000` 与短号、连续枚举、遇缺号即停、非分卷返回自身、任意卷回退首卷、首卷缺失返回 null）；新增 `tests/MantisZip.Tests/Engines/SplitArchiveTests.cs` 6 例（分卷 zip 经 7z 引擎列 15 条目 + 解出 14 文件 + 0 失败、工厂把 `.zip/.7z/.rar` 分卷路由到 `SevenZipEngine`、锚点回退与首卷缺失、末卷尾部损坏判 `Broken`、中间数据卷损坏仍 `Intact`、完好分卷 `Intact`）。原有 `ArchiveHeaderProbeTests` 的加密头用例（`enc-04-7z-encrypt-headers.7z` → `Intact`）保持通过，证明 CRC 校验不会误伤加密包。
  - **验证**：`build -Target avalonia -c Release` 0 警告；`tests` 与 `ui-tests` 全绿；`i18n` 1365 key 三语一致、`check` 0.5.4 六处一致、`guards` 8 项全过。端到端用 CLI `--extract-here` 分别对副本 `vol-03.zip.001` 与 `vol-03.zip.002` 各跑一次，两次都解出 14 个文件（`.002` 正确回退到首卷）。
  - **边界**：分卷包**只读** —— 7z 引擎对 zip/rar 格式不支持增删条目（`CanAdd/CanDelete` 仅 SevenZip），分卷 7z 走写路径会得到上面那条 `NotSupportedException`；格式列与图标仍按扩展名显示（`.zip.001` 显示为 ZIP）。
  - **复现脚本**：排查阶段用临时探针 `tests/MantisZip.Tests/ZzSplitProbe.cs` 一次性取证（列条目 / 解压 / 三种损坏方式的探针结论），跑完后已删除，正式断言落在上面的两个测试文件里。
  - **追加（用户追问，2026-10-29 同日）**：打开压缩包的筛选模式此前只由 `ArchiveEngineFactory.SupportedExtensions` 派生。现在统一走 `Models/ArchiveFormatHelper.BuildOpenDialogPatterns(AppSettings.Load().CustomAssocExtensions)` —— 内置扩展名 + `*.001`（分卷首卷）+ 设置 →「文件类型关联」里自定义的扩展名；自定义项经 `NormalizeCustomExtension` 归一化（去空白、转小写、补前导点，拒绝空值 / 只有点号 / 含通配符或路径分隔符），与内置项重复时大小写不敏感去重。`scripts/verify-repo.ps1` 的 `SETTINGS_WIRING_EXEMPT` 因此删掉 `CustomAssocExtensions`（它不再是「只有设置窗口自己读写」的死开关，`settingswiring` 守卫会双向核对）。测试：`tests/MantisZip.UI.Avalonia.Tests/ArchiveOpenDialogPatternTests.cs` 5 例（默认含 `*.zip` 与 `*.001`、自定义归一化与去重、非法项忽略、`NormalizeCustomExtension` 参数化）。

**2026-10-29** — 修复：工具栏「新建压缩包」用一次后永久灰化（issue #66，进度窗口收尾等待的竞态）
  - **症状**：压缩跑过一轮之后，主工具栏「新建压缩包」按钮变灰、点了没反应，只有关掉应用重开才恢复；用户报告「不是每次都出现」。
  - **根因**：按钮本身没有 `IsEnabled` 绑定（`Views/MainWindow.axaml:97` 只绑 `Command="{Binding NewArchiveCommand}"`），灰度完全来自 `[RelayCommand]` 生成的 `AsyncRelayCommand` —— CommunityToolkit.Mvvm 默认 `AllowConcurrentExecutions = false`，委托执行期间 `CanExecute` 恒为 false。所以「永久灰」等价于「某一轮压缩的 `Task` 永远没有完成」。用探针排除两种可能：委托抛异常时 `CanExecute` 会复位（命令不会卡灰），窗口模态也不会让命令卡灰；只有「任务永不完成」才会。顺着链路（命令 → `ShowCompressSettingsDialog` → `CompressSession.RunAsync` → `MainWindowProgressPresenter.RunAsync` → `ProgressWindow.AutoCloseOrWaitAsync`）定位到 `Dialogs/ProgressWindow.axaml.cs` 的 `WaitForManualCloseAsync()`：旧实现是「先查 `IsVisible` → 再订阅 `Closed` → `await Task.Run(() => gate.Wait())`」，检查与订阅之间存在窗口期 —— 取消收尾、密码取消、自动关窗都可能在同一条链上把窗口关掉，`Closed` 事件一旦在订阅前发过，`gate` 就永不被 Set，线程池线程永久阻塞 ⇒ 呈现器拿到 `false` 之前先卡死 ⇒ 会话 → 命令整条链停住 ⇒ 按钮永久灰。
  - **修法**（`Dialogs/ProgressWindow.axaml.cs`）：改成 `TaskCompletionSource<ManualWaitExit>` + `Task.WhenAny`，**先订阅事件、再复查状态**，并加 250 ms 心跳兜底（`ManualWaitHeartbeatMs`）—— 每拍复查 `IsVisible` 与 `KeepOpenOnComplete`，把「事件已错过」「窗口被宿主收起」两类丢失唤醒都兜住；不再占用线程池线程阻塞等待。退出原因区分 `Closed` / `Unpinned` / `invisible` / `unpinned-heartbeat`。
  - **诊断**：同一条链补 `lifecycle.log` 打点 —— `progress-wait-manual begin/exit reason=…`（`ProgressWindow`）与 `progress-run begin title=… paths=…` / `progress-run end result=completed|cancelled|password-cancelled|failed title=…`（`Services/MainWindowProgressPresenter.cs`）。下次再卡，日志里只有 `begin` 没有 `end` 即可直接判定「卡在收尾等待」，不必再靠猜。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/ProgressWindowPinTests.cs` 新增 `ManualWait_ReturnsWhenWindowBecomesInvisible` —— 钉住等待开始后把窗口 `Hide()`（不发 `Closed`），断言 4 秒内完成收尾；旧实现必然超时。
  - **验证**：`-Task build -Target avalonia -c Release` 0 警告；`-Task test -Target tests`（Release）通过、2 条存量警告；`-Task test -Target ui-tests`（Release）通过。Debug 构建因资源管理器 / Adobe Substance 3D Painter 占用 `bin\Debug\net10.0\MantisZip.ShellExt.dll`（MSB3027/MSB3021）无法进行，按既有做法改用 Release。
  - **顺带**：同日的「压缩任务队列」计划 `.omo/plans/未开始/compress-job-queue.md`（46-66h，P0 串行队列 4-6h 能彻底消灭这条路径）已登记进 `docs/PLAN.md` B 档；按用户意见本轮不做队列，只修竞态。

**2026-10-28** — 计划立项：AXAML 编译绑定（A 档 10-14h）+ 登记 5 个死开关（KI-009）
  - **触发**：同一天处理「数字输入框乱敲字符弹红字」时发现，这类问题的共同点是**绑定只在运行时校验**——写错属性名、类型不匹配、构造函数换了名字，构建与 CI 全绿，只在用户面前炸。
  - **实测现状**：`src/MantisZip.UI.Avalonia` 共 50 个 `.axaml`，显式 `x:CompileBindings="True"` 仅 1 个、显式 `False` 1 个、声明 `x:DataType` 仅 13 个 ⇒ 绝大多数是反射绑定。
  - **新增计划** `.omo/plans/未开始/axaml-compiled-bindings.md`：渐进式三批推进（B1 先把已有 `x:DataType` 的 13 个文件打开编译绑定；B2 逐页补类型；B3 主力窗口 + 门禁），守住「行为零变化、每文件实机验证、不追求 100%」三条口径；四类难点逐条给对策（`LocalizedStrings[Key]` 字典索引器改用 `ReflectionBinding` 或整文件显式 `False` 并注释原因、`DataTemplate` 补 `x:DataType`、`$parent`/`RelativeSource`/`ElementName` 保留反射、`DataContext = this` 自绑定如 `HelpDialog` 单独处理）；并规划第 9 条守卫 `compilebindings`——**只约束新增与已迁移文件**，存量只统计不判红。
  - **`docs/PLAN.md`**：A 档工时 `约 61-74h` → `约 71-88h`，A2 阶段 `约 40-46h` → `约 50-60h`，A2 主线由三条改四条、`约 15-21h` → `约 25-35h`，并在 A2 主线表插入指向该计划的行（10-14h）。
  - **`docs/KNOWN_ISSUES.md`**：新增 **KI-009**，登记 `AppSettings` 里 5 个有持久化、有设置窗口读写、但 `src/` 下零运行时消费者的死开关（`ExtractDestination`、`EnableExtractMenu`、`EnableQuickCompress`、`ShowPasswordMatchNotification`、`FavoritePaths`），阻塞类型「缺决策」，复评条件与守卫豁免表挂钩（决定去留时；修一个就删一行豁免）。
  - **RELEASE_NOTES**：v0.5.4「修复 / Fixes」段补登 4 条用户可见修复（数字输入框受控 / 删除「压缩完成后关闭对话框」无效开关 / 新增「外观 → 进度窗口」页签与默认钉住 / 语言页翻译贡献者不再为空、语言名统一「简体中文」）；规则 22/23 与三条守卫属内部加固，按用户口径**不写进发布说明**，只记开发文档。
**2026-10-28** — 加固：新增「数字输入受控」与「反序列化 / 设置项接线」三条规则守卫（规则 22 / 23）
  - **触发**：用户问「Avalonia 有没有自带能限制的数字输入框？没有的话能不能做一个可复用的，并写进 AGENTS.md，避免同样问题再发生」，随后又追问「你觉得是否需要再往某个方面扩展一下」。核对后确认同一个失败模式已经三次咬人：`TextBox` 直绑 `int` 敲字母出红字、`languages.json` 大小写不匹配导致字段全空、`AppSettings` 存了值却无消费者（死开关）——三者**构建、CI、测试全绿，只有用户看得见**。
  - **量化现状**（2026-10-28 实测）：`src/MantisZip.UI.Avalonia` 共 **50** 个 `.axaml`，显式 `x:CompileBindings="True"` 仅 **1** 个、显式 `False` 1 个、声明 `x:DataType` 仅 **13** 个；`src/` 下 `JsonSerializer.Deserialize` 约 **15** 处（多为裸默认 options）；`AppSettings` 有 **112** 个 public 属性，按「排除自身与设置窗口 VM 后 `src/` 零引用」扫出 5 个真死开关。
  - **新增可复用行为** `src/MantisZip.UI.Avalonia/Behaviors/NumericInput.cs`：附加属性 `Enabled` / `Minimum` / `Maximum`，四项保证 —— `TextInput` 阶段拒绝非数字（`Minimum < 0` 时允许开头一个 `-`）、`TextChanged` 清洗粘贴进来的非法字符、`LostFocus` 按边界 clamp 且空串时还原上一个合法值、控件回收时靠 `ConditionalWeakTable` 自动释放状态。选型因此变成三选一：需要箭头用 `NumericUpDown Classes="intOnly"`、要普通输入框外观用 `TextBox + behaviors:NumericInput`、纯展示用 `TextBlock`。
  - **首个使用者**：`Views/SettingsWindow.axaml` 元数据面板的 `Row` / `Order` 从 `NumericUpDown`（64px 单元格里塞上下箭头挤）改回 `TextBox + behaviors:NumericInput`，列宽 `*,90,90,110` → `*,80,80,130`；`Views/UiTestWindow.axaml(.cs)` 的演示顺带改用该行为，删掉当年「业务代码如需复用建议抽成附加行为」的临时代码 —— 那条注释里的建议正是本次落地的东西。
  - **新增三条守卫**（`scripts/verify-repo.ps1`，守卫总数 5 → **8**）：`numericbinding`（扫全部 `.axaml`：数字属性若用 `Text="{Binding X}"` 必须挂 `NumericInput.Enabled="True"` 且非只读/无转换器；整数型 `NumericUpDown` 必须挂 `intOnly`）、`jsonoptions`（`src/` 下单参数 `JsonSerializer.Deserialize` 即失败）、`settingswiring`（`AppSettings` 每个 public 属性必须在 `src/` 有消费者，未接上的必须落在带原因的豁免表里，且豁免表**反向核对**）。
  - **规则同步**：`AGENTS.md` 新增规则 22（数字输入三选一）与规则 23（总纲：绑定优先编译期校验、反序列化禁止裸 `Deserialize`、新设置项必须同提交内接消费者；守卫只增「有真实事故的」）；`docs/MAINTENANCE.md` §4 由「五条规则守卫」改为「八条」并逐条记事故，「已知覆盖边界」补三条（属性重名误判、显式传默认 options 抓不到、消费者只看文本出现次数）。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/NumericInputBehaviorTests.cs` 6 例（挂接即清洗非法字符、失焦 clamp 上界/下界、空串还原上一合法值、负号仅在 `Minimum < 0` 时保留、关闭后不再干预）；`SettingsNumericInputTests` 更新为按两类受控写法分别断言（`Row`/`Order` 走行为、其余走 `NumericUpDown`）。
  - **验证**：`-Task check` 8 条守卫全绿；`-Task build -Target avalonia` 0 警告 0 错误、`-Target core` 0 警告 0 错误；UI 测试程序集 **566 例全绿**（3 Skip）。
**2026-10-28** — 修复：设置窗口数字输入框可敲任意字符并弹红色校验文本
  - **症状**（用户实测）：「外观 → 进度窗口 → 完成后自动关闭延时」是个普通输入框，可以输入任意字符，敲进去之后控件下方出现一条红色报错文本。
  - **根因**：这些输入框都是普通 `TextBox` 直绑 `int` / `long` 属性（`AutoCloseDelaySeconds`、`MaxRecentFiles`、`MaxTablePreviewRows`、`MaxTablePreviewCols`、`DoubleClickOpenThresholdMB`、元数据面板的 `Row` / `Order`）。用户输入非数字时绑定转换失败，Avalonia 默认 `DataValidationErrors` 模板就在控件下方渲染转换异常文本（红色）。同一个坑在设置窗口有 7 处，只是延时那格最容易被随手乱敲。
  - **修法**：数字项统一改用 `NumericUpDown Classes="intOnly"`（该样式早已在 `App.axaml` 里定义：`ParsingNumberStyle=Integer` + `FormatString={}{0:0}`，用于并行线程数），并补上各自合理区间 —— 延时 `0..60`（与保存时的 `Math.Clamp(…, 0, 60)` 对齐）、最近文件数 `1..100`、表格预览行 `1..5000` / 列 `1..500`、双击阈值 MB `0..102400`、元数据 `Row`/`Order` 只限 `≥0`。元数据行因为多了微调按钮，列宽 80 → 90。非法输入从此进不了绑定，红色文本不再出现。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/SettingsNumericInputTests.cs` 3 例 —— ① 源码守卫：`SettingsWindow.axaml` 里这 7 个属性**只能**用 `Value="{Binding X"`（禁止退回 `Text="{Binding X}"`），且必须挂 `.intOnly`；② 行为：`NumericUpDown` 被塞进 `"abc"` 时 `DataValidationErrors.GetHasErrors` 为 false、值仍落在合法区间，塞 `"15"` 能正常解析回 15；③ `decimal?` 与 `long` 双向绑定可用（双击阈值走的是 `long`，靠 Avalonia 隐式数值转换）。
  - **验证**：avalonia Release 构建 0 警告 0 错误；UI 测试程序集 **557 例全绿**（3 Skip，新增 3 例）；`-Task check` 五条守卫全绿。

**2026-10-28** — 修复：设置窗口语言页「翻译贡献者」恒为空（`languages.json` 大小写），语言名统一为「简体中文」
  - **症状**（用户实测）：设置窗口「语言」页切换语言时，下拉框下方那条「翻译贡献者: …」只显示冒号，后面什么都没有。
  - **根因**：`LocalizationManager.LoadLanguageMetadata()` 用 `JsonSerializer.Deserialize<Dictionary<string, LanguageMetadata>>(json)` **默认选项**反序列化 `Resources/languages.json`。json 的键名是全小写（`name` / `translator`），目标属性是 PascalCase，而 `System.Text.Json` 默认**区分大小写** ⇒ 解析不抛异常、`Count > 0` 也成立（于是走了「读成功了」分支），但 `Name` / `Translator` 全是空串。另外 `LanguageTranslatorText` 取的是**已生效语言**（`CurrentLanguageCode`）的译者，而 `OnCultureChanged` 才刷新 ⇒ 切换下拉时那一行也不跟着变。
  - **修法（四项）**：① 抽出 `LocalizationManager.ParseLanguageMetadata(string json)`（`internal`，便于单测），显式 `PropertyNameCaseInsensitive = true`，并在 XML 注释里写明这类「反序列化成功但字段全空」的静默坑；② 语言下拉改由 `languages.json` 驱动（`DisplayName` + `ToSettingsCode(FromSettingsCode(code))`），删掉 VM 里硬编码的「中文 / 繁體中文 / English」三条，语言名从此只有一处事实源；③ `LanguageTranslatorText` 改为取**当前所选**语言的译者（`SelectedSelectedLanguageOption`，未选时回落 `SelectedLanguage`），并新增 `OnSelectedSelectedLanguageOptionChanged` 通知 ⇒ 换下拉即见「要换成谁翻的版本」；④ `languages.json` 的 `zh.name` 与三语 `Menu_LangChinese` 统一改为「简体中文」（菜单里仍显示「中文」而设置里显示「简体中文」的割裂一并消掉）。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/LanguageMetadataTests.cs` 6 例 —— 小写键能绑定出非空 name/translator、`zh` 映射成 `zh-CN`、仓库 `languages.json` 三语 translator 非空且中文名为「简体中文」、输出目录加载后 `AvailableLanguages` 无空串（这条在修复前必红）、下拉选项来自 json 且 Value 是持久化代码、**翻译贡献者文案跟随所选语言且三档互不相同**。
  - **验证**：avalonia Release 构建 0 警告 0 错误；UI 测试程序集 **554 例全绿**（3 Skip，新增 6 例）；`-Task i18n` 1365 key 三语一致；`-Task check` 五条守卫全绿。

**2026-10-28** — 修复：删除「压缩完成后关闭对话框」死开关，新增「外观 → 进度窗口」子页签（默认钉住 📌）
  - **症状**：设置窗口「压缩 → 通用 → 压缩选项」里的「压缩完成后关闭对话框」勾选框，勾不勾都没反应 —— 压缩完成后进度窗口该怎么关还怎么关。
  - **根因**：`AppSettings.CloseAfterCompress` 从 v0.2.0（`4d43cb9c`）引入起就没接过线：全仓仅 5 处引用（XAML 2 + VM 3 + 设置模型 1），**运行时零消费者**。真正决定关窗的是 `AutoCloseDelaySeconds`（完成后自动关闭延时）+ 📌 `KeepOpenOnComplete`（失败 / 测试流 / 批处理行失败会自动压钉）。两个选项外观相同、一个生效一个不生效，用户无从分辨。
  - **修法（五项）**：① 删掉该勾选框及全部绑定（`SettingsWindow.axaml` 控件、VM 的 `CloseAfterCompressText` / 载入 / 通知 / 保存四处、`AppSettings.CloseAfterCompress`、三语 key `Settings_Compress_CloseAfterDone`、`docs/ARCHITECTURE.md` 设置清单里那一项）；② 「外观」页改两层子页签：`外观`（主题 / 紧凑度 / 最近文件数 / 应用字体）+ 新增 `进度窗口`（自动关闭延时 + 默认钉住），延时只挪位置，存储与 VM 不动；③ 新增 `AppSettings.ProgressPinByDefault`（默认 false），由 `ProgressWindow` 构造函数写入 `_vm.KeepOpenOnComplete` 初始值 —— VM 自身仍不读 `AppSettings`（保持 `new ProgressViewModel()` 单测确定性），7 个 `new ProgressWindow(...)` 创建点一处都不用改；④ 钉住状态下延时框仍可编辑，只加一行说明「仅未钉住且未出错时生效」；⑤ **顺手修行为了缺口**：`WaitForManualCloseAsync` 原本只等 `Closed` 事件，导致「手动等待中解钉」不会恢复倒计时（D11：按钮状态 ≠ 实际行为），现改为同时等 `Closed` 与 `KeepOpenOnComplete` 变 false，`AutoCloseOrWaitAsync` 相应改成「钉住 ⇄ 倒计时」可来回切换的循环。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/ProgressWindowPinTests.cs` 8 例 —— 死字段反射确认消失、新字段默认 false、VM 默认不钉住、压钉隐藏倒计时、窗口按设置应用初始钉住、**解钉后恢复倒计时并关窗**（把 `_countdownRemainingMs` 压到 300ms 的端到端回归）、设置窗口源码守卫（无 `CloseAfterCompress`、有双子页签与三个新绑定）、三语 key 存在性。
  - **验证**：avalonia Release 构建 0 警告 0 错误；UI 测试程序集 548 例全绿（3 Skip）；`-Task check` 0.5.4 六处一致 + 三语 1365 key + 五条守卫全绿；`-Task i18n` 通过。

**2026-10-28** — 修复：便携版升级后设置丢失（便携包预置 settings.json + 读坏静默回落）
  - **症状**（issue #64 报告者）：把 `Data\*` 从 0.5.2 复制到 0.5.3 后设置全没了；报告者补充「印像中 0.5.1 到 0.5.2 也是，每次升级都要重设设置」。维护者本地反复测试无法复现（自己的 settings.json 由 0.5.3 自己写出，不触发下述两条）。
  - **根因（两条，第一条是主因、第二条是放大器）**：① `.github/workflows/release.yml` 的 `New-PortableZip([string]$Src, ...)` 每次都把 `installer/prebuilt/settings.json` 复制成 `$Src\Data\settings.json`（并做 `__LANG__`/`__THEME__` 替换 —— 占位符早就不存在，属死代码）⇒ 用户按「解压到同一目录覆盖」升级时，包里那份默认设置把用户设置冲掉；安装版由 `installer.iss` 的 `if not FileExists(SettingsFile) then ... else 记日志保留用户设置` 保护，所以只有便携 zip 受影响。② `AppSettings.Load()` 的 `catch { return new AppSettings(); }` 把任何反序列化/迁移异常静默吞成「全部默认值」，不留日志、不留备份，随后任一次 `Save()` 的 `File.WriteAllText` 直接覆盖原文件 ⇒ 用户侧不可逆，且事后没有任何证据。
  - **修法（四项）**：① `release.yml` 删掉预置 settings.json 那段，只保留 `Portable.txt` 与 `x64\7z.dll`（应用首次运行自动生成默认设置）；② `AppSettings` 拆出 `LoadCore(string)` / `TryReadSettings(...)` / `ApplyMigrations(...)`：读失败时把坏文件 `File.Move` 成 `settings.json.bad-yyyyMMddHHmmss` 留证，再尝试 `settings.json.bak`，仍失败才回落默认值，并把「便携/安装 + 留证文件名 + 是否从备份恢复 + 异常信息」写进 `lifecycle.log`（`services/LifetimeDiagnostics`，失败不影响回落）；③ `Save()` 改为 `SaveTo(file)`：「先写 `.tmp` → 把上一版 `File.Copy` 成 `.bak` → `File.Move(temp, file, overwrite)`」，失败清理临时文件；④ 新增 `IsUnreadableFile(file)` 守卫，避免把「刚判定为损坏、改名留证又失败」的文件当作上一版复制成 `.bak`，把唯一可用备份冲掉。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/AppSettingsResilienceTests.cs` 8 例（旧 `AdaptiveCompressionMode=3` 迁移成三开关并归零旧枚举、坏 JSON 返回错误、留证改名保留内容、坏主文件 + 好备份恢复且不缓存、无备份回落默认、缺失文件可缓存、原子写并保留上一版 `.bak`、坏文件不当备份）。
  - **验证**：avalonia Release 构建 0 警告；`-Task test -Target tests`（2 条存量警告）与 `-Task test -Target ui-tests` 全绿；`i18n` 1316 key、`check` 0.5.3 六处、`guards` 4/4。
  - **备注**：便携版首启主题由预置文件的 `Light` 改为代码默认的跟随系统（用户拍板接受，不再引入 `settings.default.json` 机制）；安装版行为未改。
**2026-10-28** — 修复：多选压缩包右键「解压到……」为每个包各开一个窗口
  - **症状**（用户实测）：资源管理器多选 4 个压缩包 → 右键「解压到……」→ 弹出 4 个「解压设置」窗，每个窗一个包；同一台机器稍后再测却只弹一个窗。
  - **根因（两套右键菜单）**：项目同时有动态 COM 菜单（`*\shellex\ContextMenuHandlers\MantisZip` → comhost.dll，多选时一次把全部路径交给一个进程）与静态层叠菜单（`ExtendedSubCommandsKey`，动词命令只带 `%1`，Explorer 会为每个选中项各启动一个进程）。`ShellIntegration.Install` 启用动态菜单时只写 `DynamicMenuStatus=pending`、**不装**层叠菜单；随后 `CheckComStatus()` 在 Explorer 尚未加载 comhost.dll 时**装层叠菜单兜底**，状态仍停在 `pending`。而 `pending` 下 COM 处理器只插一条灰色占位分隔符（`src/MantisZip.ShellExt/ContextMenuHandler.cs` 的 `QueryContextMenu`），用户实际点到的是层叠菜单 ⇒ 逐项 `%1` ⇒ N 进程 / N 窗。等 Explorer 真正加载 comhost.dll、`CheckComStatus()` 把状态提升为 `active` 并卸载层叠菜单后，多选恢复正常，所以「无法复现」。现场证据：`%LOCALAPPDATA%\MantisZip\ShellExt\log.txt` 里 `10:06:31 status=pending, inserting separator as placeholder` 之后是 4 个单包进程（且**没有** `InvokeCommand: starting process:` 行 —— 不是 ShellExt 启动的），而 `10:22` 的三条 `starting process` 每条都带 4 个路径。
  - **修法（应用侧兜底）**：静态菜单的动词永远只能带一个 `%1`，改不了，只能在 App 侧合并多实例。新增 `App.CliInfra.RunWithPathCollector(...)`（互斥量 + 命名管道 + 可选收集期窗口），把「首实例收路径 / 后到实例塞路径后退出」抽成一份；解压族四个动词全部接入 —— `--extract`（`HandleExtract`，800 ms 静默窗 + 「正在收集文件…」提示窗，收集完弹**一个**设置窗加载全部包）、`--extract-here` / `--extract-to-name` / `--extract-smart`（`HandleDirectExtract`，400 ms 静默窗、不显示提示窗，按最终数量走单文件流程或批处理）。收集采用**静默窗口 + 有上限续期**（每收到新路径再等 400/800 ms，总上限 +600 ms）：单文件时不会明显变慢，后到的进程也不会被丢掉（否则那个包会静默消失）。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/PathCollectorPipeTests.cs`（进程内起 `StartPipeServer`，两次 `SendPathsThroughPipe` 验证合并、去重、丢弃不存在的路径）。
  - **验证**：avalonia Release 构建 0 警告；`test -Target tests`（2 条存量警告）与 `test -Target ui-tests`（28 条存量警告）全绿。
  - **追加（用户实测）**：多选解压合并成功后，splash 显示的仍是「其中一个压缩包的名字」——启动期文案由 `Program.SplashTextSpec` 按本进程命令行决定，而静态层叠菜单是逐项启动进程的，首实例只有 1 个路径、并不知道后面还有几个；现改为启动期中性文案（复用 `Status_Extracting`「正在解压...」），收集结束后由新增的 `App.CollectedSplashTextSpec` + `NativeSplash.UpdateText`（改 `_text` 后 `InvalidateRect` 重绘，跨线程安全）更新为「正在解压 N 个压缩包…」，只收到 1 个则补回文件名（`Status_ExtractingFmt`）。测试：`SplashTextSpecTests` 覆盖启动期中性文案 + 收集后 1 个 / N 个两种 spec。
  - **追加（用户实测）**：文件名较长时文本会顶到 splash 左右边缘（「挤满整个宽度」）→ 布局加左右最小留白 `padX = 16 × DPI`；绘制里的算术抽成纯函数 `NativeSplash.ComputeHorizontalLayout(clientW, iconSize, gap, measuredTextW, padX)`（文本宽度上限 = 客户区 − 两侧留白 − 图标 − 间隔，超出由 `DT_END_ELLIPSIS` 截断，整体仍居中但绝不越过留白），无头环境可测。测试：`NativeSplashLayoutTests` 5 例（短文本居中、长文本两侧留白、无图标退化、过窄夹到 0、三条不变量 Theory）。
  - **未做**：`CheckComStatus` 的兜底策略未改（兜底时状态仍是 `pending`，两套菜单外观仍不一致）；真实桌面右键多选回归需手工验证。

**2026-10-28** — 修复：更新检查无法区分「无更新 / 失败」（KI-008 关闭）
  - **现象**：「关于 → 更新」页签点「检查更新」，断网 / DNS 失败 / 超时时显示「已是最新版本」——在最该报警的时候给了最误导的答案（用户 m03285 要求「至少要拆成无更新 / 失败两种」）。
  - **根因**：`UpdateService.CheckForUpdateAsync` 契约是 `Task<UpdateInfo?>`，「已是最新」「HTTP 非 2xx」「网络异常」「5s 超时」四种结局全部塌缩成 `null`，调用方无从区分；`AboutWindow` 只能把 `null` 映射成 `Update_UpToDate`。
  - **修法**：`src/MantisZip.Core/Services/UpdateCheckResult.cs` 新增三态（`UpdateCheckStatus.UpToDate / UpdateAvailable / Failed`）+ `UpdateInfo? Update` + 必非空 `Reason`，构造器私有、静态工厂 `UpToDate()/Available(update)/Failed(reason)` 守住不变量（空原因直接抛 `ArgumentException`）。`CheckForUpdateAsync` 改返回 `Task<UpdateCheckResult>`：**HTTP 404 单独归「暂无正式发布 = 已是最新」**，其余非 2xx / 超时 / 取消 / 响应格式异常一律 `Failed` 并带上原因。
  - **UI 分支**：`Dialogs/AboutWindow.axaml.cs` 按 `result.Status` 三分支——有新版填详情；`Failed` 显示「检查更新失败」并只写 debug.log；`UpToDate` 显示「已是最新」。**失败时不再写 `LastUpdateCheckTime`**，用户再点一次就是真重试（否则会被节流挡住、看起来像按钮没反应）。`App.axaml.cs` 启动检查仍静默，但失败写 debug.log、同样不写检查时间（下次启动重试）。
  - **回归测试**：`tests/MantisZip.Tests/Services/UpdateServiceTests.cs` 新增 7 例（5xx→Failed、404→UpToDate、坏 JSON、缺 `tag_name`、取消、`Failed("")` 抛异常、工厂不变量），并把旧的三处 `Assert.False(info.HasValue)` 按语义拆成 UpToDate / Failed；`tests/MantisZip.UI.Avalonia.Tests/AboutWindowUpdateTabTests.cs` 新增 `UpdateTab_WhenCheckFails_ShowsFailureInsteadOfUpToDate`（用 `UpdateService.SetTestHandler` 注入必失败的 `DelegatingHandler`）。
  - **红绿验证**：把 `AboutWindow` 的 `Failed` 分支临时改成 `when false`（落到「已是最新」）⇒ 该测试变红；恢复后转绿。
  - **顺带**：`src/MantisZip.Core/MantisZip.Core.csproj` 补 `InternalsVisibleTo("MantisZip.UI.Avalonia.Tests")`，让 UI 测试能替身化网络层（此前只对 `MantisZip.Tests` 开放）。
  - **状态**：✅ KI-008 已关闭（`docs/KNOWN_ISSUES.md` 索引行 + 正文回填 + 档案区条目）。

**2026-10-28** — 更新机制按用户反馈改四处：文案去重、检查频率可配、更新说明走 Markdown、关于窗按钮修复
  - **背景**：自动更新检测上线当天用户真机验收，提出四点——①「发现新版本」和「最新版本」是不是重复了；②设置里能不能关闭自动检查或配置检查周期；③更新说明能不能抓 GitHub 发布说明并用 Markdown 展示；④关于窗口的「检查更新」按钮也没有文字。
  - **①文案去重**：原来窗口标题、正文大标题、`SummaryText`（"发现新版本 v{0}"）、`NewVersionText`（"最新版本 …"）**四层都在说同一件事**。改为一行 `Update_VersionCompare`（"当前版本 X → 最新版本 Y"），Debug 夹具生效时追加 `Update_DebugFakeVersionFmt`（"（调试：真实版本 X）"），避免测试时把 `0.0.1` 误读成版本号坏了。
  - **②检查频率可配**：Core 新增 `src/MantisZip.Core/Services/UpdateCheckFrequency.cs`（`Never` / `EveryStartup` / `Daily` / `Weekly`），`UpdateService.ShouldCheck(frequency, lastCheckTime, nowUtc)` 取代原来写死的 24h（越界枚举按 `Daily` 兜底、`Never` 恒 false）。设置项原先藏在**「调试」页签**里，现提升为独立的「更新」页签 + 下拉（关闭 / 每次启动 / 每天 / 每周）。`AppSettings.EnableAutoUpdateCheck`（bool）换成 `UpdateCheckFrequency`（字符串存枚举名：设置文件可读可手改、改枚举顺序也不会读歪；v0.5.4 未发布故不留迁移）。选 `Never` 时**连 `LastUpdateCheckTime` 都不写**，用户重新打开后能立刻检查。
  - **③更新说明走 Markdown**：`UpdateInfo` 追加 `ReleaseNotes`，`UpdateService.ParseLatestRelease` 解析 release `body`（Trim 后截断 20000 字符）；对话框内嵌 `MarkdownHelpContent`（外包 `Border MaxHeight=220`，可滚动），接口没给 body 时回退显示发布页地址。安全点：`MarkdownPreviewBuilder` 对图片/链接只渲染 URL 文本、**不联网、无点击跳转**，外部内容进对话框不会拉远程资源。
  - **④关于窗按钮**：「检查更新」「打开发布页」两个按钮本地写了 `Padding="{DynamicResource SpacingXsThk}"`（8,8,8,8）而高度只有 `ControlHeight`=28 ⇒ 只剩 12px 文字区，与前一版提示框按钮同一缺陷。删掉本地 `Padding`，回到全局 `Button` 样式的 `8,4`。
  - **⑤（同日追加）「关于 → 更新」也显示更新说明**：用户看过提示框后要求「关于窗口那个检查更新也希望能显示更新内容」。手动检查成功后，详情区在「最新版本 / 发布日期」与「下载」按钮之间插入「更新说明」小标题 + `Border MaxHeight="260"` 内的 `MarkdownHelpContent`（与提示对话框同源、同渲染方式），body 缺失时整块隐藏（这一页本来就有「打开发布页」按钮，不必回退显示 URL）。实现上新增 `AboutWindow.axaml.cs` 的 `ShowReleaseNotes` / `ReleaseNotesLabelText` 与 `ShowReleaseNotesNow(markdown)` / `ClearReleaseNotes()`：**每次检查前先清空 `NotesHost.Content` 再隐藏**，否则会闪一下上一个版本的说明；失败 / 已是最新 / 异常三条路径都清空。复用既有 `Update_ReleaseNotes` 文案，无需新增 key。  - **⑤续（同日，用户追加第二条反馈）**：「下载」按钮原本排在详情区最底部（更新说明之后），用户指出「更新说明很长，得滚到底才看得见」。改为把「最新版本」与「下载」放进同一行 `Grid ColumnDefinitions="*,Auto"`（版本号在左可换行、按钮在右垂直居中、按钮仍是 `ThemeAccentBrush` 强调色），发布日期与更新说明依次排在下面 ⇒ 一发现新版本就能看到唯一操作按钮。回归用例补两条几何断言：`下载.Y < 更新说明.Y`（在说明上方）、与「最新版本」文字垂直中心对齐（±2px）。  - **⑤续之二（同日，用户追加第三条反馈）**：「发现新版本」提示对话框也照同样思路改版式——按钮行（下载 / 稍后提醒 / 不再提示此版本）从正文底部移到「发布日期」与「更新说明」之间，形成「标题 → 版本对比 → 发布日期 → 按钮 → 可滚动正文」；说明区仍是 `Border MaxHeight=220` 内部滚动、窗口本身不滚动。回归用例 `ReleaseNotes_AreRenderedAsMarkdown_WhenBodyPresent` 补一条几何断言：`下载.Y < NotesHost.Y`，把「主操作不能压在长正文下面」锁进测试。  - **顺带修（同型资源缺陷）**：`ThemeLight.axaml` / `ThemeDark.axaml` 的 `BorderRadius` 也声明成 `<sys:Double>`，改为 `<CornerRadius>`。这两处此前只因 `App.Theming.ApplyCompactness()` 运行时覆盖同键才没炸；测试并入主题资源后立刻抛 `InvalidCastException`。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/UpdateAvailableDialogTests.cs` 扩到 4 例（版本对比行同时含当前与最新、Markdown 正文渲染出标题与列表项、无 body 回退 URL、按钮几何）；新增 `tests/MantisZip.UI.Avalonia.Tests/AboutWindowUpdateTabTests.cs`（关于窗 5 个页签、切到更新页后可见按钮文字非空且「高度 − 上下内边距 ≥ 8px」）。踩坑三条已写进用例注释：①测试命名空间 `MantisZip.UI.Avalonia.Tests` 让 `Avalonia.` 前缀先命中 `MantisZip.UI.Avalonia`，新增 using 必须写 `global::Avalonia.…`；②切页签后内容控件下一轮布局才排布，要跑几轮 `Measure`/`Arrange`/`UpdateLayout`/`RunJobs`，否则拿到 `Bounds=0`；③隐藏详情块里的按钮 `Bounds` 恒为 0，几何断言必须按 `IsEffectivelyVisible` 过滤。
  - **验证**：Release 构建 0 警告；Core tests **893 通过 / 3 跳过**；ui-tests Release 全绿；`-Task check` = 0.5.4 六处 + 三语 **1361** key + 守卫 **5/5**。真机截图确认提示框为「当前版本 0.0.1 → 最新版本 0.5.3（调试：真实版本 0.5.4）/ 发布于 2026-10-28 / 更新说明（Markdown 正文可滚动）/ 下载 · 稍后提醒 · 不再提示此版本」。

**2026-10-28** — 调试夹具：Debug 版可用「假当前版本」验证更新提示链路；修复提示框按钮无文字
  - **背景**：开发者本地的版本号永远高于线上最新版，`UpdateService` 的「发现新版本」这条链路在开发机上永远走不到，只能靠改 `AppConstants.Version`（会弄红 `-Task version` 的六处校验）或伪造远端响应。用户要求「Debug 加一个假版本开关，检测更新时用手动设置的假版本号覆盖本地真实版本」，于是做成开关文件而不是改版本号。
  - **修法（调试夹具）**：新增 `src/MantisZip.UI.Avalonia/Services/DebugUpdateVersion.cs`（`internal static`）：`Effective` 在 Debug 下读 `Path.Combine(AppSettings.DataDir, "fake-current-version.txt")`，内容经 `Version.TryParse` 通过才采用（非法内容只记日志、回退真实版本）；Release 分支整段编译掉、恒返回 `AppConstants.Version`。`IsOverridden` 供「关于」窗口显示「（调试：真实版本 0.5.4）」提示，避免把「0.0.1 发现新版 v0.5.3」误读成版本号坏了。两处检查调用点（`App.axaml.cs` 启动检查、`AboutWindow.axaml.cs` 手动检查）都改用 `Effective`，仍走真实 GitHub API。文件位置随便携模式变（普通模式 `%LOCALAPPDATA%\MantisZip\`，便携模式 `exe 旁 Data\`）。
  - **缺陷（真机验收发现）**：用户按夹具验证时弹窗正常出现，但**三个按钮只有色块、没有文字**。根因不是绑定断了——探针显示 `Button.Content` 与内部 `TextBlock.Text` 都是「下载 / 稍后提醒 / 不再提示此版本」，而是按钮本地写了 `Padding="{DynamicResource SpacingSmThk}"`（`12,12,12,12`），而 `Height="{DynamicResource ControlHeight}"` 只有 28——文字区被压到 4px，视觉上等同于无文字。
  - **修法（缺陷）**：三个按钮去掉本地 `Padding`，回到全局 `Button` 样式的 `8,4`；`Height`/`MinWidth` 保持不变。顺带修正两处资源类型问题（都由测试暴露）：①`Themes/ThemeLight.axaml` / `ThemeDark.axaml` 的 `DialogPadding` 原本声明为 `sys:Double`，而消费方全部绑到 `Padding`（需要 `Thickness`）——生产环境靠 `App.Theming.ApplyCompactness` 启动时覆盖成 `Thickness` 才没炸，任何「主题已加载但紧凑度还没注入」的路径都会 `InvalidCastException`；已改为 `<Thickness x:Key="DialogPadding">16</Thickness>`；②两份主题补上 `SpacingXxsThk … SpacingXlThk` 的 `Thickness` 变体（此前只在运行时由 `App.Theming` 注入，静态资源字典里缺，规则 5 却按「已存在」引用）。
  - **回归测试**：新建 `tests/MantisZip.UI.Avalonia.Tests/UpdateAvailableDialogTests.cs`，两例——①`Buttons_HaveVisibleText_WithEnoughVerticalRoom`：并入 `ThemeLight.axaml`（否则 `ControlHeight`/`SpacingSmThk` 都解析不到、按钮靠 auto 高撑开，断言永远绿——第一版就踩了这个坑），断言每个按钮 `Content` 非空、内部 `TextBlock` 有文字、且 `Bounds.Height - Padding.Top - Padding.Bottom >= 8`；②`Completion_ReturnsRemindLater_WhenClosedWithoutClickingButtons`：关窗（X/Esc）时 `Completion` 必须完成且为 `RemindLater`，否则调用方永久挂起。红绿验证：把旧的 `Padding="{DynamicResource SpacingSmThk}"` 加回三个按钮 → 测试报「按钮「下载」可用高度只有 4.0px（Bounds=28.0，Padding 上下=12.0+12.0）」，移除后转绿。
  - **验证**：Debug 构建 0 警告、Release 构建 0 警告、`-Task test -Target ui-tests` 全绿、`-Task test -Target tests` 全绿、`-Task check` 0.5.4 六处 + 三语 1356 key + 五项守卫；真机截图确认三按钮文字恢复。
  - **状态**：✅ 已落地（调试夹具 + 缺陷修复 + 回归测试）。RELEASE_NOTES 不改：提示对话框本身是本版本新增，其 bug 也在本版本内修掉，按规则 18 判据不进发布说明。
  - **备注（构建坑）**：用备份文件还原源码后 `LastWriteTime` 会被还原成旧值，MSBuild 判定无需重编，测试会拿旧程序集跑出「假绿/假红」——还原后必须 touch 文件再构建（本次踩过，全量跑才暴露）。

**2026-10-28** — 计划：自动更新检测（S 档收尾）
  - **背景**：此前应用完全不知道自己是不是最新版，用户只能定期去 Releases 页看。S 档计划 `auto-update`（4-6h）要求「发现新版本 → 提示 → 交系统浏览器下载」，明确**不做**应用内下载安装、不做 Gitee 镜像、不引入 DI / `IHttpClientFactory`、不处理 pre-release。
  - **根因（为什么以前不做）**：三条约束卡着——① 仓库开了裁剪/AOT 分析器门禁，反射式 `JsonSerializer.Deserialize<T>` 会报 IL2026/IL3050，必须先有手写解析方案；② 网络请求必须全程可失败静默，不能拖慢启动（曾经有过「启动时同步等网络」类问题）；③ 弹窗必须能被 X/Esc 关掉且不留下挂起的 `await`。
  - **修法（Core）**：`Services/UpdateInfo.cs`（`readonly record struct` + `PublishDateDisplay`）；`Services/UpdateService.cs` 用**静态共享 `HttpClient`**（5 秒超时）+ `JsonDocument` 手写解析 GitHub `releases/latest`，`System.Version` 只比前三段（`1.2 == 1.2.0`、`0.5.10 > 0.5.3`），`ShouldCheck` 做 24 小时节流，`internal SetTestHandler` 供测试注入 `HttpMessageHandler`；任何异常 `CoreLog.Info` 后返回 null。
  - **修法（设置）**：`AppSettings` 加 `EnableAutoUpdateCheck`（默认 true）/ `LastUpdateCheckTime` / `LastSkippedVersion`（`AppSettingsJsonContext` 是源生成，无需改）；SettingsWindow 的 Debug 页签加开关，走 `{DynamicResource}` 与规则 4/14。
  - **修法（启动路径）**：`App.TryScheduleStartupUpdateCheck` 只在显示主窗口的 5 个 GUI 分支调用（CLI 不调度），`Task.Run` + 2 秒延迟 → `AppSettings.Load()` → 开关/节流判断 → `CheckForUpdateAsync` → 命中新版本才 `Dispatcher.UIThread.Post` 弹 `UpdateAvailableDialog`。**三种不弹的情况（无更新 / 网络失败 / 命中跳过版本）都要写 `LastUpdateCheckTime`**，否则 24h 节流永不生效、每次启动都重复请求（计划未写，实现时补）。
  - **修法（UI）**：`AboutWindow` 新增第 5 个「更新」页签（当前版本 / 上次检查 / 检查按钮 / 状态文本 / 新版本详情 + 打开发布页）；窗口类改为 `INotifyPropertyChanged` 驱动动态文本（事件声明为 `public new event`，基类 `AvaloniaObject.PropertyChanged` 是另一套事件，直接覆盖会 CS0108）；`UpdateAvailableDialog` 用 `TaskCompletionSource<UpdatePromptChoice>` + `OnClosed` 兜底 `RemindLater` + 公共无参构造（AVLN3000）。
  - **与计划的偏差**：①补了 2 个计划外的三语 key（`Update_NeverChecked` / `Update_PublishDate`）；②处理器名 `OnCheckUpdatesClick` → `OnCheckUpdateClick`；③`CheckForUpdateAsync` 三态塌缩导致断网时关于窗显示「已是最新版本」，按规则 21 登记 **KI-008** 而没在本计划内解决（要先定交互决策）；④启动检查补了「失败也记时间」这一节流细节。
  - **验证**：Core `-Task test` **882 通过 / 3 跳过**（基线 874，+8 例）；Release 构建 **0 警告**；`ui-tests` **38.7s 全绿**（28 条警告与基线一致）；`-Task check` 版本 0.5.4 六处 / 三语 **1355** key / 守卫 **5/5**（dialog-seam 确认新对话框未用 `DialogResult`/`CloseAction`）；新增 `UpdateUiTests` 3 例（关于窗 5 页签 / 关窗即 RemindLater / 无参构造可用）单独跑 3/3。
  - **状态**：✅ 已完成并归档（随 v0.5.4）。真机目视（有新版弹窗、四种状态文案）留待用户；`KI-008` 待决策。

**2026-10-28** — 计划调整：压缩包内重命名从 S 档移回 A 档，A 档拆为两个交付阶段
  - **背景**：S 档最后一项「压缩包内重命名（引擎级）」原计划紧邻 A 档开工，2026-10-28 讨论后改为**直接并入 A 档**——它是 A 档「暂存区」的地基，两者改的是同一批引擎文件（`ZipBinaryRewriter.cs` / `ArchiveEngine.cs` / `ZipEngine.*` / `SevenZipEngine.cs`），分两次做等于同一批代码开两次刀、跑两轮全量回归，且 API 边界（单次 rename vs 批量原子提交）容易先定错再返工。
  - **调整**：`docs/PLAN.md` 删掉 S 档该行（S 档剩「自动更新检测」4-6h，验收口径从两件事改一件事），A 档在「面包屑」行后新增该行。A 档按「同源引擎改动」切成两个阶段——**阶段 A1 压缩包内编辑**（重命名 8-10h + 暂存区 12-16h + Winget 1-2h ≈ 21-28h，可独立发版）与**阶段 A2 导航、瘦身与小活**（面包屑 6-8h + 预览切片 3 Office 5-7h + 自包含体积第一步 4-6h ≈ 15-21h 主线，末尾 25h「小活清仓」批次当缓冲池，进度紧可裁尾部）。A 档总工时按项目重算为 **61-74h**（原标题 74-76h 只加了重命名的 8-10h、未减掉已被 S 档吃掉的项，偏高）。
  - **连带修正**：`archive-rename-entry.md` 档位行改 A 档、范围边界去掉「S 档不扩散」措辞；`archive-edit-operation-sequence.md` 的 P2 表不再称重命名为「S 档」；本文档 2026-10-27 那条立项标题补注「2026-10-28 已移回 A 档」。
  - **状态**：📋 计划文档已调整，未开工。执行顺序不变：先做完 S 档「自动更新检测」，再进 A1。

**2026-10-28** — 计划：预览取数层内存优先（批次 A = 切片 1+2+4）
  - **背景**：预览一次就把整个条目解到 `%TEMP%\MantisZip\Preview\preview{ext}` 再读回，临时文件名固定、且**每次预览前清空整个 Preview 目录**（两个预览互相踩）；文本 >1MB 直接「文件过大」、非文本 >15MB 也直接拒绝，用户看不到内容只能先解压。目标是「能进内存的进内存、进不了的才落盘」，并把大文本从「拒绝」改成「部分预览」。
  - **根因（三处结构性浪费）**：① `ArchiveEntryExtractor.ExtractZipHeadToMemory` 用 `entry.WriteTo(ms)` 把**整条**解到内存再截断 —— 取 4KB 魔数等于把 2GB 条目读进内存；② 取数在 `Switch previewType` **之前**执行，任何类型都先落盘，图片/PDF 本来只吃内存里的流；③ 临时文件名 `preview{ext}` 固定 + 每次清空目录 ⇒ 同时看两个文件必然互相删除。
  - **修法（Core）**：zip head 改 `entry.OpenEntryStream()` + 新增 `ReadHeadFromStream`（不依赖 `Length`、循环 `Read` 读满即停；32MB 条目取 64KB 的分配增量断言 < 条目 1/4）；新增 `ExtractEntryToMemoryAsync(...)` 整条目 API（zip 流式读满即停、7z/RAR/ISO 按 `entry.Size` 预判 + 截断流事后校验、TarGz/固实 7z 沿用 `ExtractHeadViaFullExtractAsync` 的落盘兜底），超限抛新增 `EntryTooLargeException`；新增 `TruncatingWriteStream`（7z head 截断，写满静默丢弃）；`PdfParser.Parse(byte[], extension)` 重载（主体抽 `ParseFromSeekable`，解析规则一行未改）。**踩坑**：纯 `.gz` 超限提前停读时 SharpCompress `GZipStream.Dispose()` 抛 `ZlibException: Protocol error`，会在异常展开中盖掉真正的 `EntryTooLargeException` ⇒ 任何「提前停止读取的 SharpCompress 流」都不许裸 `using`，Dispose 必须包住特定异常。
  - **修法（UI）**：`PreviewService` 新增 `PreviewContent(Bytes, TempPath, IsPartial, TotalSize)` + `LoadPreviewContentAsync` 按类型分流（文本类 head + LRU 容量 6、key 含包修改时间；图片/PDF 走内存；`.ico/.gif/.apng/.svg/.tga/.avif` 因解码器只有 path 版而强制落盘）；临时文件改 `preview_{fnv1a64}{ext}`（自写 FNV-1a，不用 `string.GetHashCode()`，跨会话稳定）并取消「每次清空目录」。`PreviewViewModel` 新增 `ShowText/ShowCsv/ShowMarkdownPreview(byte[], …)`、`ShowImage(byte[], entryName)`（抽 `ShowImageCore(Stream)`，三处 `Position = 0` 一处未省）、`ShowPdfAsync(byte[], …)`（`PdfDocument.Open(byte[], …)` 字节重载 —— 用 `using MemoryStream` + `Open(Stream)` 会在离开 using 后翻页抛 `ObjectDisposedException`）；路由改为「已知 previewType 后才取数」，版本守卫只删 `TempPath`（内存字节随 GC）。
  - **切片 4（部分预览）**：文本 / CSV / Markdown 不再因 >1MB 拒绝，改为取前 1MB 显示 + 状态栏「仅显示前 0.9 MB（全文 20.0 MB）」（新 key `Preview_PartialText`）；新增 `MaxPartialPreviewBytes = 256MB` 硬上限（TarGz / 固实 7z 的 head 本质是整条目落盘，不设上限会写满用户磁盘）与 `PreviewContent.ExceedsPartialLimit` 信号；15MB 闸门加 `!CanPreviewPartially(previewType)`，否则大文本到不了部分预览。**PDF 放弃部分预览**：xref/trailer 在文件末尾，head-only 交给 `PdfDocument.Open` 只会失败或 0 页，且 PDF 本就属 `MetadataOnlyExtensions`、`ShowPdfAsync` 只渲染首页 ⇒ 加拒绝反而是回归，按规则 21 登记 **KI-007**（大 PDF 必须整条目落盘）。
  - **顺带**：清掉 `PreviewViewModel` 的 `SKTypeface.GetGlyphs` CS0618（KI-003 复评条件①「下次改这三处时顺带清」）；`ArchiveFixtures.CreateTarGzArchive()` 用固定 `%TEMP%\MantisZipTest\temp.tar`、与 `TarGzEngineTests` 并行互删的既有 flake，改用 Guid 路径。
  - **验证**：Release 构建 0 警告；Core **874 通过 / 3 跳过**（新增 `ArchiveEntryExtractorTests` / `TruncatingWriteStreamTests` / `ArchiveEntryToMemoryTests` 共 20+ 例，含固实 7z、纯 gz、加密、目录、缺失、`maxBytes<=0`）；UI 新增 29 例（`PreviewServiceContentTests` 6 / `PreviewMemoryWiringTests` 6 / `PreviewPartialContentTests` 17）；`-Task check` 三语 **1337 key** + 守卫 5/5。
  - **状态**：✅ 已实现并全绿。**未做**：九宫格回归矩阵（文本/CSV/Markdown/图片/PDF/Office/字体/HTML × Zip/7z/TarGz）需真机目视；切片 3（Office 部分预览接口位）不在本批次。

**2026-10-27** — 压缩包识别分层（容器 / 子类型）+ 自解压 exe 支持（issue #54 / #36）
  - **背景**：#54「不支持 .jar 文件解压」（war/ear/apk 同理）、#36「自解压 exe 不能打开」。两者根因完全不同。
  - **jar 链路实证**（一次性探针，修前）：`FileFormatDetector.Detect(app.jar)` = **`Odt`**；`ArchiveEngineFactory.GetEngineByExtension(app.jar)` = **null** ⇒ UI 走 `Status_UnsupportedFormat`（「不支持的文件格式: .jar」）。误判源在 `DetectZipSubtype`：凡见 `META-INF/` 条目就无条件 `return FileFormat.Odt`，而 jar 规范首条目正是 `META-INF/MANIFEST.MF`；第 3 层 `MapFileFormatToArchiveFormat` 只认 5 种 zip 子类型，`Odt` 落 `_ => null` ⇒「识别得越细越打不开」。
  - **重构**：新增 `Utils/FormatDetection.cs`（`ContainerFormat` + `FormatDetection(Container, Subtype)`）与 `FileFormatDetector.DetectContainer`（只跑魔数 if 链，`PK` 立即返回）/ `DetectFormat`；`ArchiveEngineFactory` 新增 `MapContainerToArchiveFormat`（恒等映射 7→6）并让 `GetEngineByMagic` 只读容器。选引擎只看容器，预览器与「内容已压缩」判定才看子类型。
  - **收紧 `META-INF/`**：只有 `META-INF/manifest.xml` 才进 ODF 细分（读不出 mime 仍兜底 Odt），其余 `META-INF/` 条目继续扫下一个；真 ODF 有 `Detect_RealOpenDocumentText_StillReportsOdt` 回归。
  - **顺带修掉死代码**：`DetectZipSubtype` 的推进 `pos += 头部 + 名字 + extra` 漏掉压缩数据区，实际只能看见**第一个**条目 —— ODF 的 `manifest.xml` 排在 `mimetype` 之后 ⇒ `Odt/Ods/Odp` 对真实文件一直是死的。改为按 `compressedSize` 精确跳过 + 失配时向前搜索下一个 `PK\x03\x04`。
  - **SFX（#36）**：新增 `Utils/SfxProbe.cs` —— 仅「扩展名未命中 + 头 `MZ`」时，先扫已读的 4KB 头部（小 SFX 整个落在头窗内）、再读尾部 8KB 找 zip/7z/RAR 签名（**不认** 2 字节的 `1F 8B`），命中即路由 `SevenZipEngine`（7z.dll 按签名搜索内嵌包；实测 `ExtractAsync → Succeeded=3, Failed=0`）。**不能**路由 `ZipEngine`：SharpCompress 对 SFX zip 静默返回 0 条。`.exe` 绝不登记关联。
  - **范围控制（不抢用户默认程序）**：`SupportedExtensions` 加 `.jar/.war/.ear/.apk`（能打开），但 `ShellIntegration.ArchiveExtensions` 改为**显式 8 项常量**，关联 / 右键菜单 / 设置页三者行为零变化；守卫测试改名 `IsAssocEnabledInSettings_CoversAssociatedExtensions` 并加反向断言。留给将来：**KI-006**。
  - **测试**：新增 `tests\MantisZip.UI.Avalonia.Tests\FormatDetectionContainerTests.cs`（27 例：容器识别、jar/war/ear/apk 引擎路由、真 ODF 不误伤、SFX 三夹具、`.exe` 路由 7z、未知扩展名负样本、关联负向守卫）。放 UI 测试项目而非 Core 测试项目的理由：Core 是 xUnit v2 本机跑不了（KI-002）。
  - **验证**：Core / Avalonia 构建 0 警告 0 错误；UI 全量 478 例全绿（3 既有 skip）；`-Task check` exit 0；真夹具 `app.jar` → `Zip/Zip` + `ZipEngine`、`real-pe-sfx.exe` → `Unknown/Pe` + `SevenZipEngine`。
  - **收尾**：CI run `40543162892` 全绿（4m11s）；`gh` 在 #54 / #36 留言说明根因与改法并按 `stateReason=completed` 关闭；**RELEASE_NOTES**：用户确认写入 v0.5.4「修复 / Fixes」段（jar/war/ear/apk 与自解压 exe 各一条中英对照，注明未注册关联），beta 那三条修复按用户决定留在 v0.5.3 段不动。

**2026-10-27** — 合并：beta 的缺陷修复并入 alpha（11 处冲突按「留 alpha 契约 + 拿 beta 诊断与收尾」取舍）
  - **背景**（用户指派的合并请求）：beta 是调试除错分支，攒了 10 条提交（#52 的 7z.dll 加载顺序、进度窗口完成后界面不更新、冲突提示链路加固 + `conflict.log`、压缩流程并行度、扫描统计卡、压缩包 N/M 卡、「真暂停」评估结论、探针测试清理、v0.5.3 发布说明等）；alpha 同期前进了 25 条提交（意图-执行接缝收口、图标归一化、删除目录修复等）。两边都改过的文件 18 个，git 报冲突 11 个。
  - **取舍原则**：alpha 已按规则 20 把「开窗 + 回读」换成载荷化契约（`ConfirmOutcome` / `RunOutcome` / 单一进度 presenter），因此冲突处**一律保留 alpha 的结构**，把 beta 的诊断插桩与批次收尾行为移植进去，避免把已被删除的回传后门（`ResultAction` / `ApplyToAll` / `CloseAction` / `DialogResult`）复活。
  - **资源**：三份 `strings.{zh-CN,en,zh-TW}.json` 两边都在 `{` 后插了新 key（alpha 20 条 + beta 的 `Error_Whole_SevenZipLibrary`），两句都留 ⇒ 三份各 1336 key、BOM 与 CRLF 不变。
  - **`Services/CompressFlow.cs` / `Services/ExtractFlow.cs`**：保留 alpha 的契约版（`CompressConflictDialogOutcome(Action, CustomName, ApplyToAll, IsPaused, IsCancelled)` / `FileConflictDialogOutcome` + `await dlg.Completion`），把 beta 的 `CoreLog.ConflictTrace("compress-dialog-open" / "dialog-returned" / "pause-wait-begin|exit")` 逐点移植；保留 beta 的「拿不到进度窗口就别 `continue`」防死循环分支（解压按覆盖、压缩按跳过）；过时的「try/finally 保证」注释改成「每个出口显式 `EndModalFreeze`」。
  - **`Dialogs/ConflictDialog.axaml.cs` / `Dialogs/CompressConflictDialog.axaml.cs`**：取 beta 的 `ConflictTrace` 调用 + alpha 的 `_outcome = new XxxOutcome(...)`；beta 侧 `_capturedAction` / `_capturedApplyToAll` / `_capturedCustomName` / `_resultCaptured` 字段在合并后已不存在，保留会编译失败。
  - **`Views/MainWindow.axaml.cs`**：保留 alpha 的 `progressPresenter.RunAsync(new ProgressRunRequest{...})` 单一路径，删掉 beta 的内联窗口生命周期（那段引用 `pw` 变量，alpha 里已无该变量）；异常分支同样保留 alpha（空），因为收尾已下沉到 presenter。文件 1753 → 1702 行。
  - **`Services/MainWindowProgressPresenter.cs`（本次唯一需要「双写」的地方）**：把 beta 的批次收尾修复下沉进 presenter —— 成功路径 `UpdateBatchItemStatus(0, Completed)` → `window.FinalizeBatch()`（多包批处理逐行收尾，不再只收第 0 行）；密码取消路径 `UpdateBatchItemStatus(0, Failed, msg)` → `window.FailCurrentBatchItem(msg)`（标在真正出错的那行）；异常路径 `UpdateBatchItemStatus(0, Failed)` → `window.FailCurrentBatchItem()`（异常仍 rethrow，保持 alpha 契约）。同时删掉已无用的 `using MantisZip.UI.Avalonia.Models;`。
  - **三份文档冲突**：`RELEASE_NOTES.md` 保留两边条目（beta 的统计卡两条、#52 两条、冲突链路与「完成后不再像没跑完」两条），不重复第二个 `**修复 / Fixes**` 标题；`docs/PROGRESS.md` 保留两边 10-26 里程碑；本文件按日期重排（10-27 → 10-26 → 10-24）。
  - **验证**：`$env:AVALONIA_TELEMETRY_OPTOUT='1'` + `-c Release --no-restore -m:1 -nodeReuse:false` 构建 `src/MantisZip.Core`（0 警告）与 `src/MantisZip.UI.Avalonia`（0 警告 0 错误）；UI 测试程序集 `dotnet exec` 全绿；Core 测试项目是 xUnit v2，本机 VSTest 不可用，只能编译通过 + 等 CI。

**2026-10-27** — 修复：issue #52 右键「原地解压 / 解压到目录」报 7z.dll 无法加载（库路径被默认探测路径抢先占用）
  - **症状**（用户报告 + 本机 `debug.log` 取证一致）：未手动指定 7z.dll 路径时，资源管理器右键「原地解压」「解压到目录」弹「操作失败：Can not load 7-zip library or internal COM error! Message: can not change the library path while the library "C:\Program Files\MantisZip\x64\7z.dll" is being used.」，而「智能原地解压」正常。
  - **根因**：SharpSevenZipLibraryManager 是**进程级单例** —— 库一旦被 `LoadLibrary` 加载，`SetLibraryPath` 只接受「与已加载路径相同」的值，否则抛 `SharpSevenZipLibraryException`。`App.CliExtract.cs:142` 的 `ResolveCliPassword` → `PasswordService.HasEncryptedEntries` 直接 `new SharpSevenZipExtractor`（**不经过** `SevenZipEngine.EnsureLibraryPath`），先把默认探测路径 `<exe>\x64\7z.dll` 的库加载了；随后 `ExtractAsync` 入口的 `EnsureLibraryPath` 才去设用户路径 ⇒ 路径不同 ⇒ 抛错。智能解压先走 `ListEntriesAsync`（入口即 `EnsureLibraryPath`），路径在首次加载前就设好，故不报错。
  - **修法（三层）**：① `SevenZipEngine.ConfigureLibraryPathEarly()` —— 进程启动即把用户路径交给 SharpSevenZip（`App.axaml.cs` 在注册 `SevenZipDllResolveCallback` 之前调用；只在该文件存在时设置，不弹回调框）；② 抽出 `SetLibraryPathSafe()`，`EnsureLibraryPath` 的两处 `SetLibraryPath` 均经它并捕获 `SharpSevenZipLibraryException`（`CoreLog` 记「already in use, keep loaded library」并置位，避免每次操作重抛、整会话失效）；③ `PasswordService`（`QuickVerifyPassword` / `HasEncryptedEntries`）与 `ArchiveEntryExtractor`（三处直连构造）前补 `EnsureLibraryPath()`，不再依赖启动时序。
  - **文案**：新增 i18n key `Error_Whole_SevenZipLibrary`（三语），`WholeArchiveErrorLocalizer` 增加 `SharpSevenZipLibraryException` 分支，不再把英文 COM 原文直出给用户。
  - **验证**：库级 before/after harness（`.buildout/mz52-harness`，`AssemblyName=MantisZip.Tests` 借 Core 的 IVT 访问 internal）四组对照 —— 修复前 Core + 原始时序 ⇒ 抛 issue 原文那条 `SharpSevenZipLibraryException`、解出 0 文件；修复后 + 同序 ⇒ 静默沿用已加载库、解出 18/18；修复后 + 启动序 ⇒ 模块路径证据显示加载的正是自定义 `7z.dll`（默认位置放伪 dll 时**同样**成功，证明 early 配置真正生效）。`build -Target avalonia` / `-Target core` 0 警告；`test -Target tests` / `-Target ui-tests` 全绿（449 passed / 0 failed / 3 skipped）；`i18n` 1316 key 三语一致。
  - **未做（已记录）**：GUI 右键全流程需在真实桌面手工回归（agent shell 无法建窗）；「设置里改 7z.dll 路径需重启生效」本轮只写 `debug.log`，未加 UI 提示；`ResetLibraryPath()` 仍是死代码（库已加载后改路径本质无效），留给以后做「免重启换库」。

**2026-10-26** — 架构：意图-执行接缝收口（确认即载荷 + 不可变载荷 + 四态结局 + 单一进度 presenter）
  - **背景**：`docs/PLAN.md` S 档第二项 [intent-execution-seam.md](.omo/plans/已完成/intent-execution-seam.md)（三波 18 任务）。要消灭的缺陷类型是「设置窗口点了确认、世界却没反应」——编译器不管、运行时不报、测试不覆盖，症状恒定是界面一切正常、点下去什么也没发生。同族事故本仓已发生七次（详见计划 §2）。
  - **诊断**：全仓 60 处「开窗 + 回读」接缝（`ShowDialog` 41 / `.Show()` 19，剔除 9 行注释；已无 WinForms `MessageBox.Show`），逐点判定为 A 2 / B 16 / C 15 / D 8 / E 3 / F 4 = 48 条，另 12 条属「非模态辅助窗」不计入守卫基线。C 类基线收敛为 15 条 / 4 文件。
  - **契约层**：新增 `Models/ConfirmOutcome.cs`（`Confirmed<T>` / `Rejected<T>`（原因非空，`OutcomeReasonGuard`）/ `Cancelled<T>`）、`Models/RunOutcome.cs`（`RunOutcomeState` 四态 + `CompressOutcome` / `ExtractOutcome` 静态工厂，`Failed` / `NotStarted` 共用非空守卫）、`Models/CompressRunContext.cs`（含 `ExitPolicy{None,ShutdownAfterRun}`，**刻意无默认值**）、`Models/ExtractRunContext.cs`（无 `IsCompressFlow` / `IsTestFlow`，让「解压没有压缩流程开关」成为编译期事实）、`Services/IProgressPresenter.cs`（`ActiveWindow` + `Task<bool> RunAsync(ProgressRunRequest)`；返回 bool 只表达「跑完 / 被取消」，失败原因归调用方）。
  - **执行层**：新增唯一执行器 `Services/CompressSession.cs`（吸收 `ExecuteCompressFromSettings`）与 `Services/ExtractSession.cs`；`CompressSettingsViewModel.TryConfirmAsync()` / `ExtractSettingsViewModel.TryConfirmAsync()` 在确认事务内一次产出不可变载荷。压缩 6 条拒绝条件全部本地化（Deflate64+分卷、加密无密码、两次密码不一致、无源、输出路径非法、计划准备失败），解压 4 条（目标目录空白、无条目、过滤预览未就绪 10s 超时、等待中取消）。原先「两次密码不一致」与「无源」是静默 `return`。
  - **进度呈现**：`Services/MainWindowProgressPresenter.cs` + `Services/CliProgressPresenter.cs` 接管窗口生命周期（建窗 → 配置 → 显示 → 收尾 → 自动关闭），压缩四入口（新建 / 拖入 / CLI `--compress` / 诊断菜单）与解压五入口全部改接；删除 `CloseAction`、`PendingCompressFlow`、`PendingCompressRequest`、`ExecuteCompressFromSettings`、`CopyExecutionSettingsFrom`、`GetFilter`、`GetFilteredEntryKeys`、`GetPlanForExecution`、`AdoptPlan` 九条回传后门（含 `CompressSettingsWindow` 的公开 `ViewModel`）。
  - **顺带修的真缺陷**：`Services/CompressFlow.cs` 的 `CreateErrorResolver` 原先在**引擎后台线程** `.GetAwaiter().GetResult()` 同步等 UI 对话框（`ZipEngine` 并行 worker、`TarGzEngine` 也会调），`ShowConflictDialogAsync` 与 `Services/ExtractFlow.cs` 的暂停点同样同步等待 ⇒ 压缩进度链上游就是 UI 线程时暂停后「继续」按钮点不动（真死锁）。三处统一 `Dispatcher.UIThread.InvokeAsync` + 新增 `Services/ProgressPauseGate.cs`（桥接 `ManualResetEventSlim`，彻底改为 TCS 信号留作后续小计划）。另把 `ExtractSession` 里条件恒真的 `catch ... when (archivePaths.Count > 1)` 与其后不可达的 `throw` 合并为无条件 catch，用户可见行为零变化。
  - **防复发**：`scripts/verify-repo.ps1` 新增第 5 条守卫 `dialog-seam` —— ① `new (Compress|Extract)SettingsWindow(` 必须与登记表双向一致 ② 非注释行的 `CloseAction` / `DialogResult` 命中即失败 ③ `new (Compress|Extract)Request` 只许 `Services/` 与 `App.CliCompress.cs` / `App.CliExtract.cs` ④ 两个设置窗口构造函数必须含 session 形参；`AGENTS.md` 新增规则 20（含 ❌/✅ 代码对照），`docs/MAINTENANCE.md` §4 扩为五条守卫并补三条覆盖边界。
  - **验证**：`-Task build -Target avalonia -c Release` 0 警告；`-Task test -Target tests` 825 通过；`-Task test -Target ui-tests` 430 通过；`-Task check` 1329 key 三语一致 + 守卫 5/5；守卫做了红绿验证（临时探针文件 `__guard_probe.cs` 触发 3 条精准失败，删除后复原）。
  - **状态**：✅ 已完成（T14「C 类只登记只禁新增」按 T13 裁定留待后续波次，计划中保持 `[ ]` 并注明原因）。

**2026-10-26** — 计划：意图-执行接缝开工（契约层落地 + 全仓 ShowDialog 审计定稿）
  - **背景**：`docs/PLAN.md` S 档第二项 [intent-execution-seam.md](.omo/plans/已完成/intent-execution-seam.md)（三波 18 任务）。核心缺陷是「设置窗口把用户意图回传给调用方」：调用方 `ShowDialog` 后要用 `CopyExecutionSettingsFrom` / `GetFilter` / `GetFilteredEntryKeys` / `GetPlanForExecution` 四个方法**回读**窗口里的可变状态，其中 `AdoptPlan` 还带「必须最后执行」的时序约束（Connascence of Execution），忘记执行就读到过期的计划。同类事故已在本仓发生七次（详见计划 §2）。
  - **分支调整**：计划 §11 决策 1 原定在 `beta` 做，因 `beta` 已落后 `alpha` 大量提交（图标归一化、删除目录修复、选中态修复均只在 `alpha`），改在 `alpha` 上执行，已写进计划头部。
  - **契约层（T1 + T4）**：新增 5 个文件、零改既有文件 —— `Models/ConfirmOutcome.cs`（`Confirmed<T>` / `Rejected<T>(Reason)` / `Cancelled<T>`，Reason 由 `OutcomeReasonGuard` 保证非空）、`Models/RunOutcome.cs`（`RunOutcomeState` 四态 + `CompressOutcome` / `ExtractOutcome`，`Failed` / `NotStarted` 走同一非空守卫，造不出「失败没原因」）、`Models/CompressRunContext.cs`（含 `ExitPolicy{None,ShutdownAfterRun}`，**刻意无默认值**让 CLI 必须显式声明退出策略）、`Models/ExtractRunContext.cs`（比压缩侧少 `IsCompressFlow` / `IsTestFlow`，让「解压没有压缩流程开关」成为编译期事实）、`Services/IProgressPresenter.cs`（`ActiveWindow` + `Task<bool> RunAsync(ProgressRunRequest)`；返回 bool 只表达「跑完 / 被取消」，失败原因归调用方，避免 presenter 自造文案或挂异常供回读）。
  - **审计（T13）**：全仓 60 处 `ShowDialog` / `.Show()` 命中（41 + 19，已剔除注释与 `NativeSplash.Show` 这类静态辅助调用），分级 **A 2 / B 16 / C 15 / D 8 / E 3 / F 4 = 48**，另 12 条非模态辅助窗登记为「守卫范围外」；C 类基线收敛到 **15 条 / 4 文件**，守卫只检查 `ShowDialog`。附录 A 由「初版」改写为「逐点判定」，计划 410 → 510 行。审计同时核实：`TestMenuView.axaml:116/123` 的「压缩设置 / 解压设置」与其余 26 个诊断窗同挂 `TestWindow_Click` 单点分发，属 **A 类入口**，接线时须一并改。
  - **状态**：🚧 进行中（波 1 压缩侧、波 2 解压侧核心层并行进行中）

**2026-10-26** — 修复：切换按钮选中态背景改用主题强调色（含 QuickPathControl / ProgressWindow 同型问题）
  - **背景**：`docs/PLAN.md` B 档计划 [toggle-selected-contrast.md](.omo/plans/已完成/toggle-selected-contrast.md)（1-2h，🟢低）。图标归一化验收时在真机发现 `ResultTreeView` 的「紧凑模式」「显示筛选条件」两个 ToggleButton 选中时背景不变色、图标却被置白，浅色主题下呈浅灰底 + 白图标。**改动前就存在**，不是图标归一化引入的。
  - **根因**：`Controls/ResultTreeView.axaml` 的 `CompactToggle`（:27-36）与 `FilterToggle`（:60-68）本地写死 `Background="{DynamicResource ThemeButtonBgBrush}"` + `BorderBrush`；Avalonia 属性优先级是**局部值 > 样式 setter** ⇒ 压掉 `App.axaml:131-134` 的 `ToggleButton:checked`（`ThemeAccentBrush`），而 `App.axaml:146-148` 的 `ToggleButton:checked PathIcon` 把图标置白 ⇒ 对比度不足。
  - **修法**：删掉本地 `Background` / `BorderBrush`（不改成别的颜色 —— 同样会压掉强调色），让 `:checked` 生效；未选中态观感不变（基础样式 `App.axaml:107-122` 本身就用 `ThemeButtonBgBrush`）。全仓同型排查把另外 3 处一并修掉：`Dialogs/ProgressWindow.axaml` 的 `KeepOpenToggle` / `OpenFolderToggle` / `DeleteArchiveToggle`（保留 `BorderThickness="1"`）、`Controls/QuickPathControl.axaml` 四个路径标签（另把内部 `PathIcon` 的本地 `Foreground` 换成 `Classes="ToolbarButtonIcon"`，否则同样压掉选中态白色）、`Controls/ArchiveContentView.axaml` 的 `AutoExpandTree` 图标同改。`App.axaml:135-145` 两段过时注释同步成新规则 4 口径。改后全仓「`ToggleButton` 带本地 `ThemeButtonBgBrush` 背景」与「`ToggleButton` 内 `PathIcon` 带本地 `Foreground`」两类命中均为 **0**。
  - **验证**：`-Task build -Target avalonia`（Release）✅ 20.2s / 0 警告；`-Task test -Target ui-tests`（Release）✅ 34.4s（28 条既有 xUnit1051 / xUnit2012 警告，无新增）。真机双主题目视（Release 版 + GDI 截屏）：浅色 `crop-tabs.png`（QuickPathControl「收藏」= 强调蓝底 + 白图标，其余中性底 + 深图标）、`crop-rtv2.png`（`CompactToggle` 默认选中 = 强调蓝底 + 白菱形）；深色 `dark-tabs.png`、`dark-rtv-toggles.png`、`dark-progress-toggles2.png`（进度窗「打开目录」= 强调蓝底 + 白文件夹，另两个深灰底 + 亮图标）。临时改过 `settings.json` 的 `Theme=Dark` / `AutoCloseDelaySeconds=60`，拍完已还原为 `System` / `3`。
  - **RELEASE_NOTES**：按规则 18 先向用户确认，确认后写入 v0.5.4「界面 / UI」一条（中英各一段，覆盖结果树 / 路径标签 / 进度窗三类开关）。
  - **状态**：✅

**2026-10-26** — 文档：规则 4 修订、删除目录计划 T5 闭环、新计划「树视图切换按钮选中态背景」
  - **规则 4 修订（`AGENTS.md`）**：原话「`PathIcon` 不继承父控件 Foreground」与 Avalonia 12.1.2 的实际元数据不符（反射显示 `IconElement.ForegroundProperty.Inherits = true`），但实测工具栏/小按钮里的 `PathIcon` 仍取不到父控件的语义画刷（深色主题下呈默认黑、几乎不可见）。故改写为「元数据虽 `Inherits = true`，仍一律按**显式设置**执行」，并写清统一入口：工具栏类图标挂 `Classes="ToolbarButtonIcon"` → 命中 `App.axaml` 的 `PathIcon.ToolbarButtonIcon` 样式，该样式**必须写在 `ToggleButton:checked PathIcon` 之前**（否则会覆盖选中态白图标）。
  - **`RELEASE_NOTES.md`**：v0.5.4 新增 **界面 / UI** 节 4 条（117 图标统一 Fluent 24 网格、尺寸与前景色统一、图标测试窗尺寸矩阵页），按规则 18 经用户确认范围后写入（同日晚些时候再补「切换按钮选中态」一条，该节共 5 条）。
  - **删除目录计划 T5 闭环**：依据用户 2026-10-26 真机验证（「测试基本成功」，以及由真机删除流程才暴露的「刷新慢 1-2 秒」反馈）把 T5 标 `[x]` 并注明依据，该计划全部任务关闭。
  - **新计划**：[toggle-selected-contrast.md](.omo/plans/已完成/toggle-selected-contrast.md)（1-2h，🟢低）登记进 `docs/PLAN.md` B 档 —— `ResultTreeView` 的「紧凑」「筛选」两个 ToggleButton 本地写死 `Background`/`BorderBrush`，局部值优先级高于样式 setter ⇒ 压掉 `ToggleButton:checked` 的强调色背景，选中时变成浅灰底 + 白图标；修法为删掉本地覆盖（与 `MainFilterBar`、`ArchiveContentView` 的同类按钮对齐）。
  - **状态**：✅

**2026-10-26** — 修复：「测试」菜单的诊断窗口全部打不开（owner 取不到主窗口）
  - **背景**：用户实测 Debug 构建里「测试」菜单 28 个诊断窗口点了没有任何反应。该菜单只在 Debug 出现（`AppConstants.ShowTestMenu` 仅 `#if DEBUG` 为 true），Release/发布版不受影响，故不进 `RELEASE_NOTES.md`（规则 18：同周期内引入并修复、从未发布给用户的问题只记细节文档）。
  - **根因**：`TestMenuView.CreateMenuItem()` 用 `Content = null` 把根 `MenuItem` 从视图上摘下，而视图自身从不进可视树（`MainWindow.axaml.cs` 只把 `CreateMenuItem()` 的结果塞进 `MainMenu.Items`，`testMenuView` 是局部变量）。2026-10-22 启动优化阶段 3（提交 `86e5139a`）把点击处理从 `MainWindow` 迁进该视图时，owner 写成 `TopLevel.GetTopLevel(this) as Window` ⇒ 恒为 `null`，而结尾是 `if (window != null && owner != null)` ⇒ 28 项全部静默跳过。`git log -S "Content = null"` / `-S "TopLevel.GetTopLevel(this)"` / `--diff-filter=A` 三方确认引入点就是 `86e5139a`（此前处理器在 `MainWindow` 里，`this` 就是主窗口）。
  - **修法**：抽出 `internal static Window? ResolveOwner(MenuItem, Control)`，解析顺序 = 菜单项的 `TopLevel` → 沿**逻辑父级**回溯找 `Window`（子项真机点击时身处弹出层，可视父级不是 `Window`，只查 `TopLevel` 会漏）→ 本视图的 `TopLevel` → 本视图逻辑父级；结尾改为「无 window 直接 return / 无 owner 降级 `Show()` / 否则 `ShowDialog(owner)`」，不再静默丢弃 —— 诊断菜单的意义就是点了必须有反应。
  - **回归测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/TestMenuViewClickTests.cs` 两例：① 复刻真实结构（`MenuItem` 挂在窗口里的 `Menu` 上、视图已分离）断言 `ResolveOwner` 返回承载窗口，并先断言「视图自身取不到 `TopLevel`」以锁住陷阱，子菜单展开后再断言一次；② 菜单尚未挂进窗口时返回 `null`（保证处理器走 `Show()` 降级）。**红绿都验过**：把 `ResolveOwner` 临时改回只看 `view` ⇒ 用例立刻变红，恢复后转绿。
  - **状态**：✅ 修复 + 回归守卫完成。

**2026-10-26** — 计划：图标统一到 Fluent 24 Regular 网格（50 条重画 + 尺寸/前景色收敛 + 测试窗矩阵页）
  - **背景**：`docs/PLAN.md` 的 S 档计划项 `icon-normalization`。审计脚本 `scripts/render-icon-montage.ps1 -Check` 当时报「117 个图标里 49 个不在 24 网格」。设计、映射表与实施记录见 [icon-normalization.md](.omo/plans/已完成/icon-normalization.md)。
  - **根因**：38 个图标来自别的坐标系（字体字形 1000/2048 em，渲染出来比邻座明显更粗更黑）、11 个是手绘杂线；`IconOrientation` 几何虽在网格但语义错（画成「图裂/禁用」样）；显示尺寸混用 14/15/16px；`PathIcon` 缺统一前景色来源。
  - **修法（数据）**：从 npm `@fluentui/svg-icons@1.1.344` 取 24/Regular（本机 `raw.githubusercontent.com`／`github.com` 不可达、`registry.npmjs.org` 可达，一次性提取与转换脚本放 `$env:TEMP` 未入库），用 WPF `Geometry.Parse` + `PathGeometry` 把上游压缩相对坐标转成绝对命令，转换前后包围盒差 ≤0.02 才采用；**整行替换 50 条 `<Geometry>`，键名/顺序/分区注释全不动**（`IconTestViewModel.LoadAllIcons()` 与 224 处 `PathIcon` 引用零改动）。语义修正：`IconOrientation`→`arrow_bidirectional_left_right`、`IconMagnet`→`link`（上游无 magnet，该键服务「种子 Torrent」Tab）、`IconHtml`→`code`、`IconArrowEnter`→`arrow_enter_left`、`IconChevronDownUp` 与 `IconChevronUpDown` 保留双键指向同一路径（不动调用点）。
  - **修法（尺寸/前景）**：21 个 axaml 的 14/15px 图标统一 16px（**109 处**，含跨行标签；`UiTestWindow` 演示档位、受父容器物理限制的 10/11/12/13px 站点刻意保留并注明理由）；`App.axaml:135-140` 新增 `PathIcon.ToolbarButtonIcon` 样式，**必须写在 `ToggleButton:checked PathIcon` 之前**（Avalonia 无 CSS specificity，同名属性按定义顺序后者覆盖，放后面会把选中态白图标覆盖成 Primary）；三个 Toggle 图标改挂该 class（不写本地色，否则同样压掉选中态）；`CustomFilePickerDialog` 3 处、`SettingsWindow` 2 处按上下文显式补 `Foreground`。
  - **矩阵页 + 审计脚本**：`IconTestWindow` 加 `TabControl` 第二页 —— 117 个图标 × 16/22/28 三档 × 浅/深**背景块**（每块用嵌套 `ResourceInclude` 合并 `ThemeLight.axaml` / `ThemeDark.axaml`，块内一律 `DynamicResource`，零硬编码颜色），8 个三语 key；`scripts/render-icon-montage.ps1` 的分类判据由「路径里最大数字 > 26 即 B + 长小数指纹」重写为**真实渲染包围盒**（`Geometry.Parse(...).Bounds` 落在 `[-2,26]` 即 A），因为旧判据对压缩相对坐标必然误判（`.86` 拼成 86、`1.65.5` 拼成 65.5），还把上游合法圆弧半径 `A59` 当越界。
  - **与计划的偏差**：49 → **50** 条（`IconOrientation` 语义修正）；尺寸实际还含 15px 两处；矩阵页是「浅/深背景块」而非计划写的「两种前景」；审计脚本判据被重写（不重写则新数据永远过不了 `-Check`）。
  - **验证**：`render-icon-montage.ps1 -Check` = 117 A / 0 B / 0 C、退出码 0，拼版 PNG 目视 117 个粗细一致；`-Task build -Target avalonia -c Release` 0 警告；`-Task test` Core / ui-tests 全绿（新增 `IconTestWindowMatrixTests`：矩阵页浅深两块都在 + 可见图标尺寸恰为 `{16,22,28}`）；`-Task check` = 1321 key 三语一致 + 守卫 4/4；浅色/深色真机截图工具栏图标均清晰、选中态仍为白图标。
  - **状态**：T0–T6 完成，计划已归档；`RELEASE_NOTES.md` 的写入范围待确认（规则 18）。附注：反射发现 Avalonia 12.1.2 `IconElement.ForegroundProperty.Inherits = true`，与 AGENTS.md 规则 4「`PathIcon` 不继承父控件 `Foreground`」表述不符，建议复核后修订。

**2026-10-26** — 修复：压缩包内删除目录静默无效（递归匹配 + 零命中报错 + 二次确认 + 格式能力门禁）
  - **背景**：用户实测「压缩包里删单个文件有效、删目录没反应」——点确定后进度条走满并显示「删除完成」，刷新一看目录和子文件全都还在。按 `docs/PLAN.md` 的 ⚡ 插队项立项，设计与评审记录见 [delete-directory-entries.md](.omo/plans/已完成/delete-directory-entries.md)。
  - **根因（三层，缺一都修不好）**：① 名称对不上 —— 列表里目录行的 `FullPath` **不带尾斜杠**（`ArchiveEntryLister` 生成 `sub`），而包内条目是 `sub/`，`ArchivePath.Normalize` 只把 `\` 换成 `/`、不去尾斜杠，精确相等匹配**一条都不中**；② 无递归语义 —— 即便传 `sub/`，逐条目精确比较也只删掉目录条目本身（实测 4 条→3 条，子文件全留）；③ copy-mode 快路径不校验存在性（legacy 路径有 `FileNotFoundException` 校验），零命中照样走到收尾、按 100% 报成功。同族问题：7z 用大小写敏感 `HashSet` 且不校验，零命中不是删包而是**整包解压 + 原样重打包**（只在新包条目为 0 时才删包）——用户侧表现为耗时陡增 + 属性/时间戳丢失风险；TAR/GZ 走默认 `CanDelete => false` 抛 `NotSupportedException`，但 UI 三处删除入口一处都没用 `CanDelete`。
  - **修法（Core）**：`ArchivePath` 新增 `MatchesEntryOrDescendant(entryName, target)`，语义「精确条目 或 该目录下所有条目」。内部**自写去尾斜杠循环**而不复用 `TrimEndSeparator`——后者有 `path.Length > 3` 守卫，`"a/"`、`"ab/"` 根本不会被去斜杠（原验收只测 `"a"` 才漏掉）。比较忽略大小写，并检查 `entry[target.Length] == '/'`，避免 `ab/` 被当成 `a/` 的后代。`ZipEngine` copy-mode 改为先收集 `allEntryNames` → 校验零命中（删掉临时包 + 抛错）→ 再按谓词过滤保留集；legacy 路径的校验集合也归一化后走同一谓词；`SevenZipEngine` 先取 `ArchiveFileData` 校验，零命中在**建临时目录之前**就抛，不再白跑一遍重打包。新增 `ArchiveEntryNotFoundException : FileNotFoundException`（带 `EntryPath`），`ArchiveEngine.DeleteEntriesAsync` 的契约文档同步改指它。
  - **修法（UI）**：① `WholeArchiveErrorLocalizer` 在 `case FileNotFoundException` **之前**插专属 case —— 否则「压缩包中不存在条目：xxx」会被统一吞成「找不到文件：{0}」，新文案到不了用户眼前；② 新增 `CanDeleteEntries`（`IsArchiveLoaded && 当前包路径 != null && 引擎支持删除`），三处删除入口全部改绑（工具栏、编辑菜单、右键菜单——右键项原先**完全没有门禁**），TAR/GZ 等只读格式直接禁用而不是点了报错；`DeleteFiles` 里再加一道 `CanDelete` 兜底，防快捷键/自动化绕过；③ 删除前二次确认：目录显示「其下 N 个文件（共 x MB）」，文件显示大小；文件数/大小取 `ComputeDirectoryStats(_allRawItems)` 的**未过滤**口径——确认框承诺的是「这个目录里到底有多少东西」，不能因为用户开了搜索过滤就少算；④ 进度窗状态行下方加「正在删除 N 个文件（共 x）」说明行，`ProgressViewModel.OperationNoteText` + `PendingOperationNote`（读出即复位，沿用 `PendingCompressFlow` 同一范式）。新增 4 个三语 key（`Confirm_DeleteDirectoryFmt` / `Confirm_DeleteFileFmt` / `Error_Delete_EntryNotFound` / `Progress_DeleteNoteFmt`）。
  - **与计划的偏差**：① 说明行没放进 `DetailedPanel`（原计划的仿照点）——那里 `IsVisible="{Binding IsDetailedMode}"` 只在详细模式可见，改放 Row 4 状态行正下方（状态区包成竖向 `StackPanel`），两种模式都能看到；② `GetDeleteTargetStats` 的未过滤口径与 VM 里目录行 `Size`（过滤后）故意不同，已在代码注释与计划里写明理由。
  - **验证**：`-Task build -Target core` / `-Task build -Target avalonia -c Release` 均 0 警告（Debug 下 Explorer 锁定 `MantisZip.ShellExt.dll` 是既有环境问题）；`-Task test -Target tests` 与 `-Target ui-tests` 全绿，新增/相关用例单独跑 **25 通过 0 失败**（谓词 14 条边界含 `("a/","a")`、`("ab/","ab")`、`("ab/a.txt","a")`；zip 9 例：显式目录条目/带尾斜杠/隐式目录/目录+文件混合/大小写/前缀相似不误删/不存在(包不变)/部分不存在/加密包；7z 2 例）；`-Task i18n` 1313 key 三语一致。
  - **实施后追加（同日，用户真机验收反馈）**：删除完成到列表刷新之间有 1-2 秒空窗。定位为**链路顺序**而非缺陷——`DeleteFiles` 的刷新写在 `await RunWithProgress(...)` 之后，而 `RunWithProgress` 要等「完成态 → 自动关闭倒计时（`AutoCloseDelaySeconds` 默认 3 秒）→ 关窗」才返回，`RefreshArchive` 又是一次全量重列条目。改为占用现成的 `PendingCompletedCallback`：完成回调里 `pw.SetComplete(删除完成)` + 置状态栏 + `_ = RefreshArchiveAfterDeleteAsync()`，进度窗读秒时列表已刷新；异常在 `RefreshArchiveAfterDeleteAsync` 内吞掉写 `App.DebugLog`（无 await 的 Task 抛异常会变成未观察异常）。验证：avalonia Release 构建 0 警告、ui-tests 全绿。
  - **实施后追加（同日，T5 自动化替身）**：T5 的九个手工场景里有七个不依赖点击，用一次性探针测试（Release，8 例，**596ms 全过**）跑完并留结论：①多层级嵌套（`docs/a.txt`+`docs/x/b.txt`+`docs/x/y/c.txt`）删 `docs` 只剩 `keep.txt`；③加密包（`test123`）目录删除通过；④7z 多层目录删除通过；⑤7z 删不存在条目 —— 抛 `ArchiveEntryNotFoundException("src/nope")`、包**字节不变**、`%TEMP%\MantisZip\DeleteTemp` 目录数不变、耗时 < 2s（证明没整包解压重打包）；⑥能力位 `zip`/`7z` 为 `true`，`tar`/`tar.gz`/`tgz`/`gz`/`rar`/`iso` 全为 `false`（按钮绑的就是这个位）；⑦`ComputeDirectoryStats` 对含嵌套与空文件的目录算出「3 个文件 / 共 7 字节」，只计文件不含目录条目本身；⑧删除后 `TestArchiveAsync` 加密 ZIP 与 7z 均返回 `true`；⑨删空即删包，ZIP copy-mode（`ZipEngine.CompressGroup.cs:933-938`）与 7z（`SevenZipEngine.cs:1273-1276`）行为一致。其中 ⑧⑨ 原本**零测试覆盖**，已固化为正式用例（`DirectoryDelete_ThenArchiveStillPassesSelfTest` / `SevenZip_DirectoryDelete_ThenArchiveStillPassesSelfTest` / `DeletingLastEntry_RemovesArchive` 的 zip+7z 两分支，共 4 例，落在 `tests/MantisZip.Tests/Engines/ZipEngineDeleteDirectoryTests.cs`）。剩余两项只能人眼：tar 包上删除入口是否置灰、开启过滤器后确认框数字是否为全量（逻辑层已由 ⑥⑦ 覆盖，差的是绑定与视觉）。
  - **状态**：✅ 代码 + 自动化测试完成，随 v0.5.4 发布（原计划随 0.5.3，因 0.5.3 已从 `main` 分支发布、不含本改动，故整批 10-26 工作改归 0.5.4）；T5 七个场景已由自动化替身覆盖、⑧⑨ 补成正式回归，剩 ⑥⑦ 的视觉确认待用户真机点一遍；发布说明按规则 18 写入 v0.5.4「修复」节两条。

**2026-10-26** — 计划：删除压缩包内目录缺陷（插队项）复审定案，补 6 处缺口、6 项决策、工时重估 6-8h
  - **背景**：`docs/PLAN.md` 的 ⚡ 插队项 [delete-directory-entries.md](.omo/plans/已完成/delete-directory-entries.md) 首版定于 2026-10-25（用户实测「删单个文件有效、删目录没反应」）。本轮逐条比对源码复审，三层根因（列表目录行不带尾斜杠 / 匹配无递归语义 / copy-mode 不校验存在性）与同族问题清单全部成立，但挖出 6 处落地缺口。
  - **6 处缺口**：① 零命中报错文案到不了 UI —— `WholeArchiveErrorLocalizer.cs:38-39` 把 `FileNotFoundException` 统一吞成「找不到文件：{0}」，异常自带消息被丢弃；② `ArchivePath.TrimEndSeparator` 有 `path.Length > 3` 守卫（`ArchivePathExtensions.cs:23`），`"a/"`、`"ab/"` 不会被去尾斜杠，而原验收只测 `"a"`；③ 确认框控件未点名，且「显示条目数」无数据来源（`ArchiveItem` 无子项计数）；④ 7z 用例进不了 CI 门禁（`.github/workflows/ci.yml` 的 `--filter "FullyQualifiedName!~SevenZipEngine"`）；⑤ T4 缺 7z「不存在条目」用例；⑥ 漏了规则 1 的「开工前移入 `.omo/plans/进行中`」。
  - **补充实证**：7z 零命中不是「删包」而是**整包解压 + 原样重打包**（`SevenZipEngine.cs:1250-1256` 仅 `keepEntries.Count == 0` 才删包文件）⇒ 用户侧可感知为耗时陡增 + 属性/时间戳丢失风险，必须进发布说明。
  - **6 项决策**（2026-10-26 与用户确认）：① 只做本条插队项；② 在 `alpha` 上改、随 0.5.3 发（不走 `beta`：beta 落后 alpha 9 个源文件）—— 后因 0.5.3 已从 `main` 分支发布、不含本改动，实际随 **0.5.4** 发布；③ 零命中用新三语 key「压缩包中不存在条目：{0}」，不复用「找不到文件」；④ 确认框 `AppMessageBox` 显示「N 个文件 + 总大小」，数据取**未过滤**的 `_allRawItems`；⑤ 进度窗只加一行说明、**不做 N 行假进度**（引擎是整包重写、无逐条目回调）；⑥ 7z 整包重打写进 v0.5.3 修复节。另定三件：零命中采用**方案 A**（新增 `ArchiveEntryNotFoundException : FileNotFoundException` + localizer 前置专属 case，否决「嗅探异常消息前缀」）；「N 个文件」**只计文件**、不含空目录条目；大小用 `FormatUtil.FormatSize` 自动单位，文案不带死单位。
  - **工时与路径**：4-6h → **6-8h**；Critical Path `T1→T2→T4→T5→T6`，T3 建议排在 T2 之后（确认文案要承诺「连同子条目一起删」，语义须先定死）。
  - **状态**：📋 计划已订正（仍在 `.omo/plans/未开始`），先 commit 本轮文档改动，再移入 `进行中` 按 T1–T6 实施。

**2026-10-26** — 修复：进度窗口「完成后界面不更新」（通道行停在 98% / 最后一个文件名；批次列表只收尾 0 号行）
  - **症状**（用户实测，压缩单个目录基本每次必现）：「完整」档详细面板的并行通道行，完成后右侧百分比停在 98% 左右、底纹没铺满，左区仍显示最后一个文件名。
  - **根因**：通道行的 `Percent` 来自引擎的「组」上报（`UpsertParallelBatch` 里 `p.BatchPercentComplete ?? p.PercentComplete`），而每组结束时引擎会连发若干 `PercentComplete = 0` 的收尾帧且**不带 `BatchIndex`**（进不了 `UpsertParallelBatch`）⇒ 最后一组的最后一条组上报往往停在 98.x%；同时 `SetComplete` 完全不碰 `_parallelBatchItems`（只改主进度与 `FileName`）⇒ 通道行既不置 100% 也不清文件名。
  - **修法**：`UpsertParallelBatch` 记下每组最近一次的 `BatchProcessedFiles` / `BatchTotalFiles`（`Models/ParallelBatchProgressItem.cs` 新增两个普通属性，不参与绑定）；新增 `ProgressViewModel.FinalizeChannelRows()` —— 逐行 `Percent = 100` / `BatchRatio = 1` / `FileRatio = 1` / `StatusBrushName = ThemeStatusSuccessBrush`，并行行按记录的计数把右区重建成 `100% (n/n)`，清空 `CurrentFile` / `DirectoryText` / `FileNameText` / `FileSizeText`，并隐藏「存储文件」分区标题；由 `SetComplete` 在**成功终态**调用（失败 / 取消保留各行停住的位置，便于判断卡在哪一组）。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/ProgressViewModelTests.cs` +3 例 —— 两组停在 98% / 97% 且带文件名 → `SetComplete` 后逐行 100%、右区 `100% (12/12)` / `100% (8/9)`、文件名清空、`ShowStoreSectionHeader` 关闭；失败终态保留 42% 与文件名；非并行合成单行只清文件名、右区仍为空。
  - **验证**：avalonia Release 构建 0 警告；`test -Target tests`（2 条存量警告）与 `test -Target ui-tests` 全绿；`i18n` 1314 key、`check` 0.5.3 六处、`guards` 4/4。
  - **批次列表侧的同类缺口**：GUI 的 `RunWithProgress` **从不调用** `FinalizeBatch()`（只有 CLI 的 `App.CliCompress` / `App.CliExtract` 调），成功收尾只硬编码 `UpdateBatchItemStatus(0, BatchItemStatus.Completed)` ⇒ 多包批处理里末包行停在 `InProgress` + 97%；失败 / 密码取消分支同样只动 0 号行，会把第一个包误标失败。
  - **修法（批次列表）**：成功收尾改调 `pw.FinalizeBatch()`（整批 `InProgress` → `Completed` + 100%，并刷新「成功 n / 共 m」）；失败 / 密码取消改调新增的 `ProgressWindow.FailCurrentBatchItem(...)`（VM 侧按 `_currentBatchIndex` 定位，无批次行静默返回）；`SetProgress` 的批次行写入去掉 `PercentComplete <= 0` 的无条件分支 —— 引擎每包结束会连发 0% 收尾帧，原逻辑把行拉回 0% 再补 100%，视觉上就是「完成后先退再补」。
  - **测试（批次列表）**：再 +3 例 —— `FinalizeBatch` 整批置完成、0% 收尾帧不回退行百分比、`FailCurrentBatchItem` 标当前行而非 0 号行。
  - **追加（用户第二轮实测反馈「所有通道一起完成，还是像卡住」）**：统一收尾仍然要等整包结束才发生，逐组完成时看不出进展。改为**每组完成即各自收尾** —— `src/MantisZip.Core/Engines/ZipEngine.Compress.cs` 的 N 组路径在该组 `CompressGroupWithSevenZip` 返回后补一条 `PercentComplete = 100` 的组帧（7z 的 `FileCompressionFinished` 上报有 100 ms 节流，最后一两个文件的完成事件会被丢掉，通道行因此停在 98.x%）；UI 侧抽出 `MarkChannelRowComplete(row)`（`Percent = 100` / 底纹铺满 / 成功色 / 右区重建 `100% (n/n)` / 左区改显示「通道已完成」），由 `UpsertParallelBatch` 在本组到 100% 时**就地**调用，`FinalizeChannelRows` 只在整包结束时兜底；已完成的行加不回退守卫（迟到的低百分比帧不会把「通道已完成」改回文件名）。
  - **新增 i18n key**：`Progress_Channel_Done`（通道已完成 / Channel done / 通道已完成），1314 → 1315。
  - **测试（逐组收尾）**：`tests/MantisZip.Tests/Engines/ParallelCompressTests.cs` +1 例（degree=3 时**每个**出现的 `BatchIndex` 都收到过 `BatchPercentComplete == 100` 帧）；`ProgressViewModelTests` +1 例（第 0 组到 100% 时只有该行收尾、另一组仍 40% 与文件名；随后喂 50% 帧不回退）。

**2026-10-26** — 记录：评估后放弃「真暂停」（需要先改引擎线程模型）
  - **需求**：用户指出「暂停就是要暂停整个压缩或者解压动作」，而当时的暂停按钮只冻结「已用时间」显示，进度条与文件处理都继续（Core 里 `rg "Pause"` 零命中，`ProgressViewModel.PauseEvent` 只被冲突框暂停分支等待）。
  - **曾实现并已回滚的方案**（完整备份：`%TEMP%\mantiszip-pause-revert-20261026\`，含 `tracked-changes.patch` 与 4 个新文件）：`ArchiveOptions.PauseEvent` / `CompressRequest.PauseEvent`（`ManualResetEventSlim?`）+ `PauseGate.WaitIfPaused`（统一阻塞点）+ `PauseAwareStream`（写流装饰器，按 4 MB 块暂停）；安全点覆盖 ZIP 解压 4 条条目循环与 4 处写文件、ZIP 压缩串行主循环 / 两个 store 组循环 / 7z 组调用 / 逐文件循环、TAR.GZ 8 处、7z 3 处；UI 侧暂停期间速度与剩余时间显示「—」、`PauseFromConflict` 补 `StatusKind = Paused`、冲突框暂停后取消最小化并 `Activate()` 进度窗口。当时 core / avalonia 构建 0 警告、新增 11 例测试全绿。
  - **为什么回滚**（用户实测：按暂停后「像卡死、不能恢复」，连「继续」都点不了）：暂停闸门是**同步阻塞**的，而串行解压 / 压缩的 `await` 续体跑在 **UI 线程**上 —— Core 几乎没有 `ConfigureAwait(false)`，`ExtractFlow` / `AvaloniaCompressService` 也是直接 `await` 引擎 ⇒ 按暂停等于阻塞 UI 线程，窗口不重绘、按钮点不动。
  - **结论**：保持现有行为（暂停只冻结「已用时间」，不做真暂停）。真暂停的前置条件是把引擎移出 UI 线程（在 `ExtractService` / `AvaloniaCompressService` 里用 `Task.Run` 包一层，并复核进度上报、`onItemStatus` / `onItemOutputPath`、冲突与密码弹窗回调的线程封送），属独立一轮改造，不放进 0.5.3 收尾。
  - **未改动**：`RELEASE_NOTES.md` 未写入（功能未落地，不进发布说明）；`docs/PROGRESS.md` 未加条目（无上线内容）。

**2026-10-26** — 修复：冲突提示链路的卡死风险 + 新增出厂即开的冲突证据链日志（`conflict.log`）
  - **问题**（用户报告，无法复现）：多线程解压时出现「文件已存在」冲突提示，关掉一个后整个解压卡住不动 —— 进度不前进、也没有新提示。用户怀疑还有第二个冲突框没显示出来（可能被进度窗口挡住）。
  - **排查结论**（4 个并行 subagent + 本机日志取证）：
    - 「第二个框被进度窗口挡住」在架构上**不成立**：并行解压的冲突决策由 `SemaphoreSlim(1,1)` 全局串行（`ZipEngine.Extract` 的 `conflictGate`），同一时刻只可能有一个冲突框；且 Avalonia 模态子窗会把落在 owner 上的点击转发给子窗。
    - 唯一能让整包「永久冻结」的分支是冲突框里的**「暂停」**：worker 在 `PauseEvent.Wait(CancellationToken)` 无超时阻塞，且**仍持有冲突闸门** ⇒ 其余 worker 全堵在 `WaitAsync`、进度冻结、无新提示、无报错。用户拍板**本轮不改暂停**（保留现状，后续单独讨论）。
    - 另查出两处真缺陷：`ExtractFlow` / `CompressFlow` 的模态冻结计数没有 `try/finally`（取消 / 异常路径漏 `EndModalFreeze` ⇒ `_modalFreezeCount` 泄漏、计时永久冻结）；`CompressFlow.CreateErrorResolver` 在 UI 线程 `ShowDialog(owner).GetAwaiter().GetResult()` 再套外层 `.Result` ⇒ 真死锁。
    - 还有一处死循环：`pw == null` 时暂停分支 `continue` 且无延迟 ⇒ 同一对话框无限重弹（看起来像「框关不掉 / 一直闪」）。
  - **修复**：
    1. 冻结计数改 `try/finally`：`ExtractFlow.ShowConflictDialogAsync` / `CompressFlow.ShowConflictDialogAsync` 的循环体包进 `try`，`finally` 统一 `EndModalFreeze()`；暂停分支在等待前先显式结算并把局部变量置空，`finally` 不重复扣减。
    2. `CompressFlow.CreateErrorResolver` 改为 `Dispatcher.UIThread.InvokeAsync(async () => await dlg.ShowDialog(owner))`，只在后台线程 `GetAwaiter().GetResult()`，UI 线程全程 `await`。
    3. 新增 `CoreLog.ConflictTrace`：写 `%LOCALAPPDATA%\MantisZip\conflict.log`（2 MB 轮转、**不受 `DiagnosticsEnabled` 门控**、RELEASE 也写、复用 `RedactOverride` 脱敏）。插桩点：`ZipEngine.Extract.ResolveConflictWithGateAsync`（`gate-wait` / `gate-acquired waitMs` / `decision result elapsedMs` / `gate-released`）、两条并行路径收尾、`SelectedItemsExtractService` 的 resolver（`resolver-enter` / `resolver-returned` / `resolver-memo`）、`ExtractFlow` / `CompressFlow` 的弹窗前后与暂停等待、`ConflictDialog` / `CompressConflictDialog` 的 `dialog-created` / `dialog-shown`（含 `active` / `bounds` / `owner` / `topmost` / `taskbar`）/ `dialog-result` / `dialog-closing-without-button`。
    4. `pw == null` 不再 `continue`：解压回退「覆盖」、压缩回退「跳过」（`CompressConflictAction.Cancel` 在压缩侧 = 单项跳过），并记一条 trace。
  - **测试**：新增 `tests/MantisZip.Tests/Utils/CoreLogConflictTraceTests.cs` 3 例 —— `DiagnosticsEnabled = false` 时仍写入、格式化重载参数替换、`RedactOverride` 生效；日志路径指向临时目录并在 `Dispose` 恢复进程级静态状态。
  - **验证**：`build -Target avalonia -c Release` 0 警告；`test -Target tests` 全绿（2 条存量警告）；`test -Target ui-tests` 全绿（28 条存量警告）；`i18n` 1314 key 三语一致；`check` / `guards` 通过。
  - **发布说明**：写入 `RELEASE_NOTES.md` v0.5.3「修复 / Fixes」中英各一条（冲突提示不再可能卡住 + 新增 `conflict.log`）。
  - **未列入本轮**（已记录，待排期）：暂停加固（置前激活 / 醒目状态行 / 释放闸门 / 有界等待）；4 个主窗口解压入口未传 `options` 导致冲突一律静默覆盖；`applyToAll` / `chosenAction` 写入顺序竞态；取消只抛异常、不 `cts.Cancel()`。

**2026-10-26** — 清理：删除遗留的按钮对齐探针测试（main 的 `ui-tests` 自 2026-10-24 起无法编译）
  - **问题**：`tests/MantisZip.UI.Avalonia.Tests/ZzProbeButtonAlignTests.cs` 由 main 上的 `e45c3a71`（2026-10-24 23:08「fix Detail Padding And Button」）带入，文件里写的是 xUnit **v2** 的 `using Xunit.Abstractions;` + `ITestOutputHelper`，而测试项目是 xUnit **v3**（`Xunit.Abstractions` 已移除，`ITestOutputHelper` 位于 `Xunit` 命名空间）⇒ `CS0234` / `CS0246`，整个 `tests/MantisZip.UI.Avalonia.Tests` 直接编译不过。该文件只存在于 main，`beta` 侧一直没有它，所以 `beta` 的 `ui-tests` 始终正常；把 beta 合并回 main（`b380dc53`）后跑验证才暴露出来 —— 属于 main 上**既有的**断点，不是合并引入的。
  - **处理**（用户选 A：删除）：整文件删除。它是纯诊断探针 —— 只有若干 `_out.WriteLine` 打印按钮 / `ContentPresenter` / `TextBlock` 的 `Bounds` 与对齐属性，**没有任何断言**（永远「通过」），而它当年要定位的按钮高度问题已在 `e45c3a71` 修掉（见下方 2026-10-24 那条记录）。
  - **验证**：删除后 `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests` 全绿（28 条存量警告）；`-Task test -Target tests`（Core）全绿；`build -Target avalonia` 0 警告。

**2026-10-26** — 修复：压缩流程不显示「并行度」
  - **症状**（用户）：「压缩的时候开启并行也不显示『并行度』卡片」。
  - **根因**：`ProgressViewModel.ParallelDegree` 只有两个写入点 —— 解压流程 `ExtractFlow` → `ProgressWindow.SetParallelDegree`（`Dialogs/ProgressWindow.axaml.cs` 的 `DispatchIfNeeded(() => _vm.ParallelDegree = degree, DispatcherPriority.Background)`），压缩路径从未赋值；`HasParallelDegree => _parallelDegree is >= 2`，于是「完整」档段 2 与「标准」档单行里的并行度恒隐藏（该项在 0.5.2 起就只服务并行解压）。
  - **修法**：`UpsertParallelBatch`（并行批次上报入口）在记录组数后追加：`if (IsCompressFlow && _channelGroupCount >= 2 && ParallelDegree != _channelGroupCount) ParallelDegree = _channelGroupCount;` —— 压缩的并行度取**实际并行分组数**（`BatchIndex` 最大值 +1，与详细面板「压缩通道 · N 组并行」同一口径；引擎按 CPU 核数决定组数，可能与设置值不同）。用 `IsCompressFlow` 守卫，解压流程的并行度仍由 `ExtractFlow` 显式设置、不被批次上报覆盖。
  - **测试**：`ProgressViewModelTests` 2 例 —— `CompressFlow_ParallelGroups_SetParallelDegree`（压缩流程先 1 组时 `HasParallelDegree == false`，出现第 3 组后 `ParallelDegree == 3`）；`ExtractFlow_ParallelDegree_IsNotOverwrittenByBatchReports`（解压流程显式设 4，收到 2 个批次上报后仍为 4）。
  - **验证**：avalonia 构建 0 警告（`-c Release`，Debug 产物被运行中的 exe 占用）；`ui-tests` 全绿；`i18n` 1314 key 三语一致；`guards` 通过。

**2026-10-26** — 改进：进度窗口新增「扫描」统计卡
  - **需求**（用户）：「扫描阶段 在 「完整」档 里面没有了是吗？要不也加入状态卡片里呢？你觉得跟并行度他们放在一行是否合适？」——核查后确认扫描文案没丢（`ScanCountText`「已发现 N 个文件」在合并后位于百分比行左侧、三档都显示），真正的问题是扫描阶段**所有**统计卡都还没有数据，`StatsCardsPanel` 只剩一块空底色。
  - **方案（用户拍板）**：① 做成「扫描」卡放卡片行最左（不塞进段 2 的单行指标：那里是总大小 / 速度 / 并行度，与卡片行语义不同，且扫描文案较长）；② 第三行显示**已扫描大小**，由 Core 新增可空字段提供。
  - **数据源（Core）**：`ArchiveProgress` 新增 `public long? ScannedBytes { get; set; }`（null = 引擎未上报，UI 第三行显示「—」）；`FileScanner.ReportScanProgress` 签名加 `long scannedBytes`，调用处传累计 `totalBytes`，上报体带 `ScannedBytes`——数量与字节同一帧，避免卡片两行不同步。
  - **UI**：`ProgressViewModel` 新增 `ScanCardLabel`（`Progress_Stats_Scanning`）、`ScanCardCount`（已发现文件数，未上报时为空串）、`ScanCardSize`（`FormatUtil.FormatSize`，无字节时 "—"）、`ShowScanCountInLabelRow => HasScanCount && !IsFullDensity`；`SetProgress` 的 `Scanning` 分支改为块（写 `_scanFoundFiles` / `_scanScannedBytes`，数量不变时 `ScanCountText` 不会变化、故显式通知两个卡属性）；`ApplyPhase` 离开扫描阶段时把两个字段归零（否则下一个档案会先闪旧值）；`OnScanCountTextChanged` 通知三个卡片属性。`ProgressWindow.axaml` 段 1 最左插入「卡 -1 扫描」（🔍 `ThemeProgressFillBrush` + 三行同构：图标+标题 / 已发现文件数 / 已扫描大小走 `DashBrush`，`IsVisible="{Binding HasScanCount}"`，`MinWidth="80"`），标签行 `ScanCountText` 的 `IsVisible` 由 `HasScanCount` 改为 `ShowScanCountInLabelRow`（完整档由卡片承担、不再重复）。
  - **i18n**：新增 `Progress_Stats_Scanning`（扫描中 / Scanning / 掃描中），1313 → 1314 key，插在 `Progress_Stats_Archive` 之前；三份文件 BOM + CRLF 保持。
  - **测试**：`tests/MantisZip.Tests/Utils/FileScannerScanProgressTests.cs` 3 例（`ReportScanProgress` 上报 `Phase=Scanning` + `TotalFiles` + `ScannedBytes` 且刷新节流基准；100ms 内第二次调用被节流；`CollectFiles` 累计字节等于文件尺寸之和）——小目录真实扫描常常不足 100ms、拿不到任何扫描帧，故对上报方法用反射做确定性测试；`ProgressViewModelTests` 3 例（数量与字节、未上报字节回落 "—"、少 / 中档走标签行且离开扫描阶段清空）+ 属性名锁例补 `ScanCardLabel` / `ScanCardCount` / `ScanCardSize` / `ShowScanCountInLabelRow`。
  - **验证**：avalonia 构建 0 警告（Debug 产物被运行中的 exe 占用，改用 `-c Release`）；`tests` / `ui-tests` 全绿；`i18n` 1314 key 三语一致；`check` / `guards` 通过。
  - **发布说明**：按规则 18 并入 `RELEASE_NOTES.md` v0.5.3「交互」既有「统计卡新增已压缩 / 仅存储」条目（中英各补一句）。

**2026-10-26** — 改进：进度窗口「压缩包 N/M」并入统计卡行
  - **需求**（用户）：「左下角有个『压缩包 1/1』的独占一行，它应该跟 已处理 那些放在一起」；实测后又追加两点：「状态卡片是三行的，正好是用来显示当前处理数量和总数的，所以你那个显示成 1/1 是不对的」以及「标准和精简里面，这个『压缩包 1/1』和百分比各占一行，两者又一左一右，合并成一行是不是更好？」
  - **方案（「完整」档）**：做成与既有卡同构的三行卡（📦 压缩包 / **当前序号** / **共 N 个**），放在「已处理」卡左边 —— 行 2 是数量行（与其它卡同构），行 3 在其它卡放文件大小，压缩包无尺寸可报，改放总数。第一版把 "1/1" 挤在行 2、行 3 放破折号，被用户驳回后改为当前数 / 总数分两行。
  - **方案（「标准」/「精简」档）**：「压缩包 N/M」原在总进度条下方独占一行，百分比又在上方一行右对齐，两行一左一右；现合并为同一行（左计数 / 右百分比），扫描阶段左侧同格位改显示「已发现 N 个文件」（互斥显隐）。`ShowFileCountInLabelRow => !IsFullDensity && !HasScanCount`：完整档由统计卡承担，行内计数隐藏，避免同一信息出现两次。
  - **去重复**：总体进度标签行左侧原有 `BatchArchiveIndexText`（`Progress_Batch_ArchiveOf` = "{0} / {1}"）与卡片是同一件事，XAML 元素 / VM 属性 / 两处赋值 / `LocalizedStrings` 登记一并删除（JSON key 保留，暂无绑定）。
  - **实现**：`ProgressViewModel` 新增 `StatsArchiveLabel`、`StatsArchiveCurrent`（`_lastFileCountCurrent`，未上报时为空）、`StatsArchiveTotal`（`Progress_Stats_ArchiveTotal` 带总数）、`HasStatsArchive`（卡片显隐）与 `ShowFileCountInLabelRow`；`UpdateFileCountText(current, total, isBatch)` 一处赋值同时刷新 `FileCountText` 与三个卡片属性（语言切换路径同样复用，避免两条文案不同步）。`ProgressWindow.axaml` 卡 0 的行 2 / 行 3 改绑新属性、`IsVisible` 改绑 `HasStatsArchive`；`FileCountText` / `ScanCountText` 移进总体进度标签行 `Grid` 第 0 列，原独立计数行整块删除。
  - **i18n**：`Progress_Stats_Archive` 由「压缩包 {0}」改为纯标题「压缩包」/「Archive」/「壓縮包」，新增 `Progress_Stats_ArchiveTotal`（共 {0} 个 / of {0} / 共 {0} 個），1311 → 1313 key，三份文件 BOM + CRLF 保持。
  - **测试**：`ProgressViewModelTests` 3 例（完整档：`StatsArchiveCurrent == "2"`、`StatsArchiveTotal` 含总数、标签行计数隐藏；少 / 中档：标签行显示 "2/2"、卡片隐藏；首个文件计数上报前 `HasStatsArchive == false` 且两属性为空；扫描阶段隐藏标签行计数）+ 属性名锁例改为锁 `StatsArchiveLabel` / `StatsArchiveCurrent` / `StatsArchiveTotal` / `HasStatsArchive` / `ShowFileCountInLabelRow`（`ProgressWindow` 用 `x:CompileBindings=False`，属性名写错不会构建失败）。
  - **验证**：avalonia 构建 0 警告（Debug 产物被运行中的 exe 占用，改用 `-c Release` 验证）；`ui-tests` 全绿（28 条存量警告）；`i18n` 1313 key 三语一致；`check` / `guards` 通过。
  - **发布说明**：按规则 18 并入 `RELEASE_NOTES.md` v0.5.3「交互」既有「统计卡新增已压缩 / 仅存储」条目（中英各补一句）。

**2026-10-24** — 计划：计划库按「面向公开用户 + 少而稳」重排，新增图标归一化与预览取数层两份计划
  - **背景**：`docs/PLAN.md` 沿用 P1–P4 优先级，但四个档位的判据（重要性 / 依赖 / 实施难度）混在一起，且数量的 55 行里有 4 行是已废弃方案、2 行是已完成计划的遗留子项、「进行中」6 条有 3 条实为半途（`preview-modular-providers` 接口零消费者）。用户给出四条约束（面向公开用户 / 跨平台只是「想想」/ 图标不是卖点但用户反馈太丑要折中 / 策略「少而稳」）后按新判据整表重写。
  - **重排结论**：`S 档`（本轮必做，约 38-51h）= 图标归一化 10-14h → 意图-执行接缝波次 1+2 12-14h → 预览取数层内存优先（切片 1+2+4）12-17h → auto-update 4-6h；`A 档`（约 60h，两轮的量）收接缝波次 3、path-breadcrumb、archive-rename-entry（工时按实测重估 6-8h）、预览切片 3（Office）、selfcontained 体积（目标由「20-25MB」改写为现实区间 60-90MB）、winget 与小活清仓 8 项（约 25h）；`B 档` 排队不排期；`冻结`与`候选删除`单列，删除项按用户要求**不归档**、只从表里移走。
  - **图标审计**（新增只读脚本 [scripts/render-icon-montage.ps1](scripts/render-icon-montage.ps1)）：`AppIcons.axaml` 的 117 个 `Geometry` 按坐标网格可机器分成三族 —— A=68（24 网格 Fluent 系）、B=38（图标字体字形，坐标最大值 755–976）、C=11（低精度手绘）。拼版目视确认 B/C 组笔画明显更粗更黑，与 A 组细线并排即用户说的「丑」。另实测 `<PathIcon` **224** 处、**32 处未设 Foreground**（MainWindow 10 / UiTestWindow 9 / ProgressWindow 5 / CustomFilePickerDialog 3 / ResultTreeView 2 / SettingsWindow 2 / ArchiveContentView 1）；`App.axaml:173` 的 `TextBlock.ToolbarButtonIcon` 只设字号与 Foreground、不匹配 `PathIcon`，而 `MainWindow.axaml:91` 挂的是 `PathIcon` ⇒ 该类名空挂。脚本 `-Check` 模式只打印分组、B/C 非空即退出码 1，可作整改的机器判据。
  - **新增计划**：[icon-normalization.md](.omo/plans/未开始/icon-normalization.md)（10-14h，6 任务：取 Fluent 24 Regular 源 → 49 条映射表 → 替换资源 → 尺寸 14px→16px 与 3 处语义修正 → 修 32 处无色与空挂类名 → IconTestWindow 三档尺寸×双主题矩阵页；键名全不变、不迁 DrawingImage、不 vendor 仓库）、[preview-memory-first.md](.omo/plans/未开始/preview-memory-first.md)（批次 A=切片 1+2+4 → 12-17h 进 S 档、批次 B=切片 3 Office 5-7h 进 A 档）。
  - **预览内存化的预期被修正**：查证后确认 `MaxPreviewFileSize`（默认 15MB）是设置里可调的用户项（[AppSettings.cs:150](src/MantisZip.UI.Avalonia/Models/AppSettings.cs#L150) → `App.axaml.cs:124`），且超限有明确 `Preview_TooLarge` 提示而非「点了没反应」；写 15MB 到 SSD 是几十毫秒、解码一张 15MB JPEG 是几百毫秒 ⇒ 内存化**不省用户可感时间**，省的是 `%TEMP%` 残留、便携模式写 U 盘、`preview<ext>` 固定文件名竞态。故切片 1/2 定位为「更干净」，唯一有直接体感的切片 4（>15MB 部分预览）提前进 S 档且范围收窄为文本/PDF/Office。
  - **AGENTS 新规则**：[AGENTS.md:349](AGENTS.md#L349) 新增 **规则 19：`plans` 分支只制定计划、不改产品代码**——默认禁止改 `src/`、`tests/`；允许 `docs/`、`.omo/plans/`、`AGENTS.md`、`RELEASE_NOTES.md` 与不参与构建门禁的只读勘察脚本；用户要求改产品代码时必须先停下来确认「忘记切分支 / 确实要在 plans 改」。`AGENTS.md:35` 分支角色补 `plans`，`.github/workflows/ci.yml:5-11` 注释说明它不在触发列表内。编号冲突处理：规则 19 被本规则占用，`intent-execution-seam.md` 的 5 处引用与 `docs/PLAN.md` 同步顺延为**规则 20**。
  - **状态**：📋 全部为计划/文档改动，无产品代码变更；`verify-repo check` 三项全绿（版本 0.5.3 六处 / 三语 1309 key / 守卫 4 项），`docs/PLAN.md` 57 处链接 0 失效，`.omo/plans/未开始` 共 41 份计划。开工顺序将在切到 `alpha` 后从「图标归一化」开始。

**2026-10-24** — 计划：图标主题系统三份计划按重普查结果订正（①基础设施 / ②导入包 / ③C–G 内容生产）
  - **背景**：三份计划定稿于 2026-10-21，此后 10-21~23 的四次启动优化重构（`804889db` / `ed082c4b` / `86e5139a` / `1000367a` 等）把 MainWindow 拆成 `Controls/Menus/*MenuItems.axaml`、`ArchiveContentView`（+`.Events.cs`）、`MainFilterBar`、`TestMenuView` 等独立视图，计划里的普查表与源码行号大面积失效；三份计划又统一按「116 键」估算，与实测 117 不符。
  - **评审发现**：① 数值全部作废重测 —— `<PathIcon` **224** 个（25 文件，全部自闭合且全部显式 Width+Height）而非 215、`Data="{StaticResource Icon…}"` **213** 处（23 文件）而非 206、converter **8 处使用 / 6 处声明** 而非 6、缺 `xmlns:controls` **18** 文件而非 11、`AppIcons.axaml` **117** 键而非 116；C# 动态创建点已从 `MainWindow.axaml.cs` 搬到 `Controls/ArchiveContentView.Events.cs:53,91`（`GetColumnHeaderIcon` 签名 `Geometry?` → 需改 `string?`）；VM 绑定漂到 `MainWindow.axaml:207,263`（原记 640/1344）。② 计划 1 存在**首帧硬伤**：`App.axaml.cs:50` 的 `_loadedThemeUri` 初值即 Light，`App.Theming.cs:64-70` 同主题直接早退 —— 若再给新哨兵初值 `"A"`，默认「浅色 + A 套」首次 `ApplyTheme` 会被整个吞掉、三层字典一次都不装配；现在不炸只因 `App.axaml:12` 静态合并了 AppIcons，按计划 §4.7(a) 去掉静态合并后首帧图标全空。③ 计划 1 的 T2/T4 测试在裸 `Application` 宿主（`TestAppBuilder` 不加载 App.axaml，无 ControlTheme/ThemeLight/Fluent 资源）下必然失败，`ApplyTheme` 又是 private 实例方法、`AppSettings.Save()` 会污染开发者真实配置。④ 计划 2 的 `ParsedPart` 只有 `Fill`，而 Lucide/Feather/Tabler 全是 `fill="none" + stroke`，导入会成功但渲染成错误实心图形（比报错更糟）；`FileConflictHelper.SanitizeEntryPath` 只净化不拒绝，与 T3「Zip Slip 拒绝」断言自相矛盾；`IconCatalog` 抽到新文件会让规则 8 守卫（`verify-repo.ps1` 只扫 `IconTestViewModel.cs`）117 条全红。⑤ 计划 3 的 G 套首选 `{DynamicResource ThemeAccentBrush}` 写在 `GeometryDrawing`（非 `IResourceHost`）载入期不解析，且 provider 按 id 缓存会把强调色**冻结**在首次主题；AboutWindow「致谢」内容是绑定属性，只改 axaml 不生效。
  - **订正落点**：[icon-theme-infra.md](.omo/plans/未开始/icon-theme-infra.md) 22-28h（新增 T0 重普查、T9b `verify-repo.ps1` 第五条图标引用守卫、`IconThemeAssembler` 纯函数装配 + 首帧断言、`MeasureOverride` 尺寸兜底 + 等比缩放、ControlTheme 外置 `IconViewStyles.axaml`）；[icon-theme-packs.md](.omo/plans/未开始/icon-theme-packs.md) 26-34h（新增偏差 D-E：`stroke` → `GeometryDrawing.Pen`，并要求计划 1 的 `Render` 透传 Pen 与 `DrawingGroup.Opacity/Transform/ClipGeometry`；Zip Slip 改「净化后 `GetSafePath` 复核，逃逸即整包拒绝」；UI 不新增 SharpCompress，解 ZIP 用 in-box `ZipFile`；`IconCatalog` 提前到 T2 且同 commit 改 `GUARD_FILES`；启动预算实测）；[icon-theme-sets.md](.omo/plans/未开始/icon-theme-sets.md) 24-34h（G 改运行时烘焙 + 缓存键含主题变体、D 部件数放宽为 ≥1、`mapping.json` 改 `{"icons":{…}}` 包裹、署名须同步 `AboutWindowViewModel` + 三语 key、T5 排在 `IconCatalog` 之后、归一化下沉 Core 并断言逐字符相等、新增 §10 决策记录）。三份计划 DoD 均补规则 18 与守卫项，`docs/PLAN.md` P2①/P2②/P3③ 三行同步。
  - **状态**：📋 计划文档已订正（仍在 `.omo/plans/未开始`）；实施前先跑计划 1 的 T0 重普查，再按「① → ②parser/IconCatalog/守卫 → ③ 与 ② 剩余并行」顺序推进。

**2026-10-24** — 发布说明：v0.5.3 `RELEASE_NOTES.md` 补 3 条条目 + 7 处截图占位，并删除 v0.5.2 节误插入的重复段
  - **补录范围**（经用户确认，m00266）：A-1「自适应规则编辑 / 删除图标不可见 + 压缩级别名称未本地化」（`2760f245`，2026-10-21）、A-2「视图 → 进度条改称数据条」（`81d86ba2`，2026-10-22）、A-3「压缩设置说明为什么不生效 + Deflate64 分卷前置拦截」（`0fd2e84c`，2026-10-23）。PPTX / PDF 预览翻页按钮改矢量图标（`2d4ebfb1`）经用户定为**不写入**。
  - **删除重复段**：v0.5.2 节原 103–108 行的「**交互 / Interactions**」+ 菜单快捷键 4 条，是 `cd1d4444`（2026-10-21）误插入已发布章节的内容（与 v0.5.3 节 24–27 行完全重复），已整段删除；顺带补上 v0.5.3「性能 / Performance」小节标题前缺失的空行 —— 否则 markdown 会把该标题当成上一条列表项的续行。
  - **截图占位**：按 v0.5.2 既有写法先把 7 行 `- ![说明](docs/images/version/v0.5.3/xxx.png)` 写进正文（`SplashScreen` / `ProgressFinalStats` / `ProgressPhaseStatus` / `QuickPathDriveLabels` / `CompressSpeedUpSetting` / `DirectoryBaselineBars` / `ProgressDetailSections`），用户截好图按同名放入目录即可直接显示；该目录当前只有 `.gitkeep` 占位文件。
  - **文本精简**（2026-10-25，用户要求「能合并的尽量合并，一条一两句话」）：v0.5.3 节 44 组中英条目合并为 20 组 —— 启动画面 3→1（合入图标 / 动态文案 / Win11 圆角）、交互 7→6（终态统计 + 状态行合成「进度窗口」一条、两图并列）、性能 3→1（①②③④）、压缩加速 5→3（自适应规则生效 + 界面收敛 + 默认规则集合成「规则体系收敛」）、修复 12→9（数据条开关 + 目录底色合并、设置页两处合并）；截图行随合并重新归位，用户补的 `DataBarName.png` 挂在「进度条 → 数据条」改名条目下。
  - **截图补齐**（2026-10-25）：8 张图全部到位并逐一核对引用与文件名一致 —— `SplashScreen` / `ProgressFinalStats` / `ProgressPhaseStatus` / `QuickPathDriveLabels` / `CompressSpeedUpSetting` / `DirectoryBaselineBars` / `ProgressDetailSections` + 用户补的 `DataBarName`；临时占位文件 `.gitkeep` 已由用户删除。
  - **未做**：构建验证 —— 当前 shell 仍无 `src` / `.git` 写权限（`Access to the path ... is denied`），`dotnet build` 与 `git commit` 需在权限恢复后补；本次改动为纯文档，不涉及代码。

**2026-10-24** — 修复：设置页三个单行文字按钮误用 `ToolbarButton`，高度翻倍且文字顶在上半部
  - **症状**（用户 m00071）：设置 →「加速」页的「添加自定义格式」，以及「自适应规则」区的「添加规则」「恢复默认」，按钮高度约等于两行文字，但文字只有一行且贴着按钮顶部，下半部整块空白。
  - **根因**：这三处都写了 `Classes="ToolbarButton"`。该类定义于 `src/MantisZip.UI.Avalonia/App.axaml:155`，是给工具栏「图标 + 文字」两行内容准备的：`Height = ControlHeightLg`（紧凑 / 标准 / 宽松 = 42 / 48 / 54，见 `src/MantisZip.UI.Avalonia/App.Theming.cs:202-204`）+ `Padding="8,2"`，内容按 `StackPanel` 纵向堆叠图标与标签。单个字符串 `Content` 撑不满这个固定高度，于是只占上半部、下半部留白 —— 看上去就是「文字顶端对齐的空胖按钮」。
  - **修法**：`src/MantisZip.UI.Avalonia/Views/SettingsWindow.axaml` 去掉这三处 `Classes="ToolbarButton"`，改为普通 `Button` + `Padding="12,4"`（与同页「文件关联」的「添加」按钮一致），并按规则 14 补中文注释说明「ToolbarButton 是两行工具栏按钮，单行文字勿用」。
  - **排查范围**：`SettingsWindow.axaml` 内已无 `Classes="ToolbarButton"`；`Dialogs/ExtractSettingsWindow.axaml:86` 的同类用法是图标 + 文字横排、文字显式 `VerticalAlignment="Center"`，显示正常，不动；`Views/UiTestWindow.axaml:63` 是样式演示窗口，保留。
  - **验证**：⏳ 待补 —— 当前会话 shell 只有仓库根目录可写（`src` / `tests` / `docs` / `.git` 均 Access denied），`dotnet build` 报 `MSB4018 ... Access to the path ... is denied`，构建验证需在写权限恢复后补跑 `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia`。
  - **发布说明**：该高度问题自 2026-09-17（`61bc1bab`）起就存在，v0.5.2 用户可见，按规则 18 经用户确认后写入 `RELEASE_NOTES.md` v0.5.3「修复 / Fixes」节（中英各一条）。

**2026-10-24** — 计划：计划库按「面向公开用户 + 少而稳」重排，新增图标归一化与预览取数层两份计划
  - **背景**：`docs/PLAN.md` 沿用 P1–P4 优先级，但四个档位的判据（重要性 / 依赖 / 实施难度）混在一起，且数量的 55 行里有 4 行是已废弃方案、2 行是已完成计划的遗留子项、「进行中」6 条有 3 条实为半途（`preview-modular-providers` 接口零消费者）。用户给出四条约束（面向公开用户 / 跨平台只是「想想」/ 图标不是卖点但用户反馈太丑要折中 / 策略「少而稳」）后按新判据整表重写。
  - **重排结论**：`S 档`（本轮必做，约 38-51h）= 图标归一化 10-14h → 意图-执行接缝波次 1+2 12-14h → 预览取数层内存优先（切片 1+2+4）12-17h → auto-update 4-6h；`A 档`（约 60h，两轮的量）收接缝波次 3、path-breadcrumb、archive-rename-entry（工时按实测重估 6-8h）、预览切片 3（Office）、selfcontained 体积（目标由「20-25MB」改写为现实区间 60-90MB）、winget 与小活清仓 8 项（约 25h）；`B 档` 排队不排期；`冻结`与`候选删除`单列，删除项按用户要求**不归档**、只从表里移走。
  - **图标审计**（新增只读脚本 [scripts/render-icon-montage.ps1](scripts/render-icon-montage.ps1)）：`AppIcons.axaml` 的 117 个 `Geometry` 按坐标网格可机器分成三族 —— A=68（24 网格 Fluent 系）、B=38（图标字体字形，坐标最大值 755–976）、C=11（低精度手绘）。拼版目视确认 B/C 组笔画明显更粗更黑，与 A 组细线并排即用户说的「丑」。另实测 `<PathIcon` **224** 处、**32 处未设 Foreground**（MainWindow 10 / UiTestWindow 9 / ProgressWindow 5 / CustomFilePickerDialog 3 / ResultTreeView 2 / SettingsWindow 2 / ArchiveContentView 1）；`App.axaml:173` 的 `TextBlock.ToolbarButtonIcon` 只设字号与 Foreground、不匹配 `PathIcon`，而 `MainWindow.axaml:91` 挂的是 `PathIcon` ⇒ 该类名空挂。脚本 `-Check` 模式只打印分组、B/C 非空即退出码 1，可作整改的机器判据。
  - **新增计划**：[icon-normalization.md](.omo/plans/未开始/icon-normalization.md)（10-14h，6 任务：取 Fluent 24 Regular 源 → 49 条映射表 → 替换资源 → 尺寸 14px→16px 与 3 处语义修正 → 修 32 处无色与空挂类名 → IconTestWindow 三档尺寸×双主题矩阵页；键名全不变、不迁 DrawingImage、不 vendor 仓库）、[preview-memory-first.md](.omo/plans/未开始/preview-memory-first.md)（批次 A=切片 1+2+4 → 12-17h 进 S 档、批次 B=切片 3 Office 5-7h 进 A 档）。
  - **预览内存化的预期被修正**：查证后确认 `MaxPreviewFileSize`（默认 15MB）是设置里可调的用户项（[AppSettings.cs:150](src/MantisZip.UI.Avalonia/Models/AppSettings.cs#L150) → `App.axaml.cs:124`），且超限有明确 `Preview_TooLarge` 提示而非「点了没反应」；写 15MB 到 SSD 是几十毫秒、解码一张 15MB JPEG 是几百毫秒 ⇒ 内存化**不省用户可感时间**，省的是 `%TEMP%` 残留、便携模式写 U 盘、`preview<ext>` 固定文件名竞态。故切片 1/2 定位为「更干净」，唯一有直接体感的切片 4（>15MB 部分预览）提前进 S 档且范围收窄为文本/PDF/Office。
  - **AGENTS 新规则**：[AGENTS.md:349](AGENTS.md#L349) 新增 **规则 19：`plans` 分支只制定计划、不改产品代码**——默认禁止改 `src/`、`tests/`；允许 `docs/`、`.omo/plans/`、`AGENTS.md`、`RELEASE_NOTES.md` 与不参与构建门禁的只读勘察脚本；用户要求改产品代码时必须先停下来确认「忘记切分支 / 确实要在 plans 改」。`AGENTS.md:35` 分支角色补 `plans`，`.github/workflows/ci.yml:5-11` 注释说明它不在触发列表内。编号冲突处理：规则 19 被本规则占用，`intent-execution-seam.md` 的 5 处引用与 `docs/PLAN.md` 同步顺延为**规则 20**。
  - **状态**：📋 全部为计划/文档改动，无产品代码变更；`verify-repo check` 三项全绿（版本 0.5.3 六处 / 三语 1309 key / 守卫 4 项），`docs/PLAN.md` 57 处链接 0 失效，`.omo/plans/未开始` 共 41 份计划。开工顺序将在切到 `alpha` 后从「图标归一化」开始。

**2026-10-24** — 计划：图标主题系统三份计划按重普查结果订正（①基础设施 / ②导入包 / ③C–G 内容生产）
  - **背景**：三份计划定稿于 2026-10-21，此后 10-21~23 的四次启动优化重构（`804889db` / `ed082c4b` / `86e5139a` / `1000367a` 等）把 MainWindow 拆成 `Controls/Menus/*MenuItems.axaml`、`ArchiveContentView`（+`.Events.cs`）、`MainFilterBar`、`TestMenuView` 等独立视图，计划里的普查表与源码行号大面积失效；三份计划又统一按「116 键」估算，与实测 117 不符。
  - **评审发现**：① 数值全部作废重测 —— `<PathIcon` **224** 个（25 文件，全部自闭合且全部显式 Width+Height）而非 215、`Data="{StaticResource Icon…}"` **213** 处（23 文件）而非 206、converter **8 处使用 / 6 处声明** 而非 6、缺 `xmlns:controls` **18** 文件而非 11、`AppIcons.axaml` **117** 键而非 116；C# 动态创建点已从 `MainWindow.axaml.cs` 搬到 `Controls/ArchiveContentView.Events.cs:53,91`（`GetColumnHeaderIcon` 签名 `Geometry?` → 需改 `string?`）；VM 绑定漂到 `MainWindow.axaml:207,263`（原记 640/1344）。② 计划 1 存在**首帧硬伤**：`App.axaml.cs:50` 的 `_loadedThemeUri` 初值即 Light，`App.Theming.cs:64-70` 同主题直接早退 —— 若再给新哨兵初值 `"A"`，默认「浅色 + A 套」首次 `ApplyTheme` 会被整个吞掉、三层字典一次都不装配；现在不炸只因 `App.axaml:12` 静态合并了 AppIcons，按计划 §4.7(a) 去掉静态合并后首帧图标全空。③ 计划 1 的 T2/T4 测试在裸 `Application` 宿主（`TestAppBuilder` 不加载 App.axaml，无 ControlTheme/ThemeLight/Fluent 资源）下必然失败，`ApplyTheme` 又是 private 实例方法、`AppSettings.Save()` 会污染开发者真实配置。④ 计划 2 的 `ParsedPart` 只有 `Fill`，而 Lucide/Feather/Tabler 全是 `fill="none" + stroke`，导入会成功但渲染成错误实心图形（比报错更糟）；`FileConflictHelper.SanitizeEntryPath` 只净化不拒绝，与 T3「Zip Slip 拒绝」断言自相矛盾；`IconCatalog` 抽到新文件会让规则 8 守卫（`verify-repo.ps1` 只扫 `IconTestViewModel.cs`）117 条全红。⑤ 计划 3 的 G 套首选 `{DynamicResource ThemeAccentBrush}` 写在 `GeometryDrawing`（非 `IResourceHost`）载入期不解析，且 provider 按 id 缓存会把强调色**冻结**在首次主题；AboutWindow「致谢」内容是绑定属性，只改 axaml 不生效。
  - **订正落点**：[icon-theme-infra.md](.omo/plans/未开始/icon-theme-infra.md) 22-28h（新增 T0 重普查、T9b `verify-repo.ps1` 第五条图标引用守卫、`IconThemeAssembler` 纯函数装配 + 首帧断言、`MeasureOverride` 尺寸兜底 + 等比缩放、ControlTheme 外置 `IconViewStyles.axaml`）；[icon-theme-packs.md](.omo/plans/未开始/icon-theme-packs.md) 26-34h（新增偏差 D-E：`stroke` → `GeometryDrawing.Pen`，并要求计划 1 的 `Render` 透传 Pen 与 `DrawingGroup.Opacity/Transform/ClipGeometry`；Zip Slip 改「净化后 `GetSafePath` 复核，逃逸即整包拒绝」；UI 不新增 SharpCompress，解 ZIP 用 in-box `ZipFile`；`IconCatalog` 提前到 T2 且同 commit 改 `GUARD_FILES`；启动预算实测）；[icon-theme-sets.md](.omo/plans/未开始/icon-theme-sets.md) 24-34h（G 改运行时烘焙 + 缓存键含主题变体、D 部件数放宽为 ≥1、`mapping.json` 改 `{"icons":{…}}` 包裹、署名须同步 `AboutWindowViewModel` + 三语 key、T5 排在 `IconCatalog` 之后、归一化下沉 Core 并断言逐字符相等、新增 §10 决策记录）。三份计划 DoD 均补规则 18 与守卫项，`docs/PLAN.md` P2①/P2②/P3③ 三行同步。
  - **状态**：📋 计划文档已订正（仍在 `.omo/plans/未开始`）；实施前先跑计划 1 的 T0 重普查，再按「① → ②parser/IconCatalog/守卫 → ③ 与 ② 剩余并行」顺序推进。

**2026-10-24** — 计划：新增「意图-执行接缝收口」设计文档（对话框接缝类缺陷根治，待实施）
  - **背景**：压缩设置窗口 4 个入口（主窗口「新建压缩包」/ 拖入非压缩包 / Explorer 右键 CLI / 测试菜单）弹出后外观一致但行为不同，点「压缩」后静默关窗、无进度无提示。同类缺陷自 `285b586` 起已发生 **7 次**：压缩侧逐属性手抄漏 3 次（多线程/并行度恒 `false`、分卷大小恒 `0`、冲突策略恒「每次询问」）、拖入分支无人接续（修于 `eaebcf60`）、CLI `request == null` 时 `desktop.Shutdown()` 静默退出（修于 `c76c3af9`）、解压 CLI 多包 `FilteredEntryKeys` 恒 `null` 致过滤静默失效、密码库「保存到密码库」仅在主窗口入口生效（右键菜单勾了不保存，仍未修）。两次逐点修复均未拦住下一次。
  - **根因**：窗口对外契约只有 `ShowDialog<bool>` 的一个 bool，执行载荷（路径集合 / 格式 / 压缩级别 / 分卷 / 密码 / 冲突策略 / 过滤条件，以及必须与当前输入同版本的 `CompressPlan`）走公开可变 `ViewModel` 旁路，调用方需按固定顺序搬运 14 段属性；漏搬运、换顺序、覆盖 `CloseAction` 三者均不报错。结论：**只要执行侧参数还需要沿接缝"搬运"一次，就一定会漏**。
  - **方案**（设计文档：`.omo/plans/已完成/intent-execution-seam.md`）：① 设置窗口注入唯一执行器 `ICompressSession`，漏接续从"静默失效"变**编译错误**；② 确认动作返回 `ConfirmOutcome<CompressSettings>`（`Confirmed` / `Rejected(reason)` / `Cancelled`），静默 `return` 变"必须给非空理由"；③ 不可变 DTO 取代属性补读，`AdoptPlan` 的顺序契约消失；④ `IProgressPresenter` 收口压缩/解压两套进度实现；⑤ `CopyExecutionSettingsFrom` 及其两份反射守卫测试**退休**（反射只能事后兜底，漏了第七次 `FilteredEntryKeys`）。
  - **范围与决策**：全仓 68 处 `ShowDialog` / `Show()` 分级清账（A 类设置窗口族 9 入口为核心，B 类静态工厂 DTO 为形态参照），分三波 T1–T18；同步新增 AGENTS.md 规则 19 与 `guards` 第 5 条 `dialog-seam`（4 条源码检查）。三条决策已定：走 **`beta`** 分支、`CompressSettings` **不**与 Core `CompressRequest` 合并、C 类纯提示窗口**仅登记不强制改** API。
  - **状态**：📋 待实施（18-24h），设计提案已同步 GitHub issue [#47](https://github.com/mantis3d/MantisZip/issues/47)。

**2026-10-23** — 新增：统计卡增加「已压缩 / 仅存储」（自适应分类构成）
  - **需求**（用户）：统计卡一行原本只有「已处理」「总大小」，自适应压缩时看不出多少文件真的被压缩、多少只是存储。
  - **口径（用户拍板）**：**构成口径**（本次有多少文件需要压缩 / 仅存储），不随进度变化；进度仍由「已处理」卡承担。显示条件：只有引擎真的上报了分类结果才出现（即 ZIP + 自适应）；7z / TAR.GZ / 加密 ZIP / 关闭自适应时两张卡整卡隐藏（规则 6）。布局按用户选择保持**单行**（7 张卡在 800 宽下可容纳，窄窗会横向裁剪，用户已知悉）。
  - **数据源（Core）**：`ArchiveProgress` 新增 4 个可空字段 `CompressedFiles` / `CompressedBytes` / `StoreOnlyFiles` / `StoreOnlyBytes`（null = 未上报）。① ZIP 多线程路径（`ZipEngine.Compress.cs`）在扫描后完成 `storeGroup` / `compressGroup` 分类，进入 MT 分支时一次性上报两组文件数与输入字节；② ZIP 串行路径逐文件调用 `AdaptiveRuleMatcher.ResolveLevel`，`ReadFileWithRetry` 新增 `out bool storeOnly`（`entryLevel == 0`）回传判定，边跑边累计并在 100ms 节流上报里携带，循环结束后再补一次收尾上报（少量文件可能从未触发节流）——该收尾上报**必须同时带进度字段**，否则 0% 会把已到 100% 的进度条拉回。
  - **UI**：`ProgressViewModel` 新增 `StatsCompressedText/Label/Count/Size` 与 `StatsStoreOnlyText/Label/Count/Size`（三行同构：图标+标题 / 文件数量 / 文件大小），`ApplyCompositionStats` 统一写入；新增 `IsCompositionOnlyReport` 早返回分支（纯构成上报只刷新统计卡，不参与主进度/速度/ETA）；`BeginPreparing` 调 `ResetCompositionStats` 清空（构成属于「当前档案」）。`ProgressWindow.axaml` 在「已处理」卡后插入「卡 1b 已压缩 🗜」「卡 1c 仅存储 📄」，三行结构与既有卡一致，大小行同样用 `DashBrush`（"—" 灰显）。新增三语 key `Progress_Stats_CompressedFiles` / `Progress_Stats_StoreOnlyFiles`（1309 → 1311；注意 `Progress_Stats_Compressed` 已被「整体压缩汇总」占用，不能复用）。
  - **测试**：`tests/MantisZip.Tests/Engines/CompressCompositionStatsTests.cs` 2 例（自适应 + 多线程压 2 txt + 3 png → 上报 2/3 且字节之和等于输入总量；关闭自适应 → 完全不上报）；`ProgressViewModelTests` 3 例（两卡显示与数值、非自适应保持隐藏、`BeginPreparing` 复位）。
  - **验证**：core / avalonia 构建 0 警告；`tests` / `ui-tests` 全绿；`i18n` 1311 key 三语一致；`check` 版本六处一致；`guards` 4/4。
  - **发布说明**：已按规则 18 经用户确认写入 `RELEASE_NOTES.md` v0.5.3「交互 / Interactions」节（中英各一条）。
  - **实测返工（同日，用户反馈两处）**：① **「仅存储」卡出现太晚** —— 多线程路径扫描后即上报（探针确认早于第一帧进度），但**串行回落路径**（临时空间不足 / 重复相对路径等）是逐文件累计、要等第一个 100ms 节流才带构成，看起来「存储开始才出现」。改为串行路径**先整体预分类一遍并立刻上报**（与 MT 同口径），并把 `ReadFileWithRetry` 的 `out bool storeOnly` 去掉（预分类后不再逐文件累计）。② **「存储文件」行的底纹不随存储增长** —— 该底纹此前绑 `CurrentFileRatio`（单个文件的进度），而存储拷贝几乎一次读完，底纹只会在 0→100 之间跳。新增 `DetailRowRatio`：写出阶段（`ShowStoreSectionHeader`）用**整个阶段**的字节进度（`BatchProcessedBytes / BatchTotalBytes`，写入 `_storePhaseDoneBytes/_storePhaseTotalBytes`，`ResetChannelSectionState` 归零），其余阶段仍用当前文件进度；XAML 底纹改绑该属性。
  - **测试（返工后）**：`CompressCompositionTimingTests` 2 例（Theory：多线程 / 串行均断言「构成上报早于第一帧压缩进度」且首帧值已是 2/6）；`ProgressViewModelTests` 再补 2 例（写出阶段 `DetailRowRatio` = 阶段字节进度 0.25 而非单文件 0.05；压缩阶段跟随文件进度）。

**2026-10-23** — 改进：自适应 + 多线程压缩时，「仅存储」文件在合并阶段也上报文件名与进度
  - **症状**（用户实测）：「少量普通文件 + 大量 jpg」开自适应与多线程压缩时，普通文件阶段进度与文件名都正常；进入 jpg 的仅存储阶段后进度条几乎不动、文件名停在最后一个普通文件、统计卡「已处理 N/M」也冻住。
  - **根因（三处）**：① `src/MantisZip.Core/Engines/ZipEngine.Compress.cs` 合并阶段的两个 `mergeAdapter`（N 组路径与单组 7z 路径）都写死 `CurrentFile = string.Empty`，而 UI 的 `SetProgress` 只在 `CurrentFile` 非空时更新文件名 ⇒ 名字停在上一个文件；② 同一 adapter 只透传百分比/`EntryKey`，**不报 `ProcessedFiles`/`TotalFiles`**，重写器也不报 ⇒ 计数冻结；③ `src/MantisZip.Core/Utils/ZipBinaryRewriter.cs` 其实逐条目在上报，但条目名带硬编码中文前缀（`"复制: "` / `"压缩: "`，违反规则 13），且百分比按**条目数**加权（`entryWeight = 90/totalEntries`）而非按字节 ⇒ 大文件时进度条只能「按文件跳」。
  - **修法**：① 重写器新增私有 `MergeProgressState`（跨条目累计 `BytesDone`，`TotalBytes` = 保留条目压缩后大小 + 新增条目原始大小），`CopyEntryAsync`/`CopyStreamRangeAsync`/`CompressNewEntry` 全部改为上报**裸条目名** + `ProcessedBytes/TotalBytes`；新增条目写完立刻补报 `EntryStatus = Completed`（条目行实时变绿）；三处收尾阶段的伪文件名（「正在写入中央目录…」等）改为空串（收尾没有「当前文件」，文案本该由 UI 阶段显示）。② `src/MantisZip.Core/Engines/ZipEngine.cs` 新增 `CreateMergeProgressAdapter(...)`：按 `ProcessedBytes/TotalBytes` 把合并阶段映射到 `[组阶段终点, 100]`（单调不回退；无字节的收尾上报沿用上次进度），**透传文件名**（无文件名的上报沿用上一个名字），并用「重写器对 Store 条目报的 Completed」推进 `ProcessedFiles`。③ 四处合并点（`ZipEngine.Compress.cs` N 组与单组、`ZipEngine.CompressGroup.cs` 追加文件的 N 组与单组）统一改用该适配器；追加流程没有整体文件计数，`totalFiles` 传 0 即不报计数。
  - **详细面板「当前文件」行（同日追加，两轮返工后的最终方案）**：数据链修好后**详细**面板仍不动 —— 它绑 `ParallelBatchItems`（并行通道行），合并阶段上报不带 `BatchIndex` 走不进 `UpsertParallelBatch`。第一版试图在集合里补一条「非并行行」，放行条件是「所有通道 Percent ≥ 100」，但真机最后一组常停在 99.x%（7z 事件的字节换算），条件永不成立 ⇒ 用户实测看不到任何变化（我的小样本测试却通过，属典型的「按百分比猜阶段」脆弱实现）。最终按用户建议改为**独立控件**：`ProgressWindow.axaml` 详细面板在通道行列表**下方**新增固定一行 `DetailedCurrentFileRow`（上方细分割线、无序号/无批次底纹，与通道行刻意区分），绑定 `FileName` + `CurrentFileRatio`（文件底纹）+ `DetailFileInfoText`（右端字节），**从开始就存在**、不依赖任何阶段推断；`ProgressViewModel` 新增 `CurrentFileRatio`（`FilePercentComplete/100`）与 `DetailFileInfoText`（`_activePhase == Finalizing` 时显示合并字节「已写 / 总量」，其余阶段显示当前文件大小），并**撤回**集合内单行的防御条件改动（恢复原状）。`CreateMergeProgressAdapter` 仍然填 `BatchProcessedBytes/BatchTotalBytes`（合并字节口径，供该行与单通道行使用）。**分区标题（同日二次调整，用户建议）**：把「上面一堆通道 + 下面孤零零一行」的割裂感改成两个明确分区 —— 顶部标题「压缩通道 · N 组并行」（`CompressChannelsHeaderText`，组数取 `BatchIndex` 最大值 +1，因为引擎只报索引；原那句长解释改挂 `ToolTip.Tip`，省一行高度），底部写出阶段出现标题「存储文件」（`ShowStoreSectionHeader`，条件 = `_activePhase == Finalizing && BatchTotalBytes > 0`，即真正开始合并写入时），该标题出现时下面那行隐藏「当前文件」标签、只留文件名 + 字节；新批次/新档案经 `ResetChannelSectionState()` 复位组数与标题。新增三语 key `Progress_Section_CompressChannels` / `Progress_Section_CompressChannelsGroups` / `Progress_Section_StoreFiles`（1305 → 1308 key）。`BoolInvertConverter` 需在 `ProgressWindow.axaml` 的 `Window.Resources` 局部声明（该键此前只在 MainWindow / CompressSettingsWindow 定义，窗口作用域引用不到会在运行期解析失败 —— 与 `RatioToWidthConverter` 同类坑）。
  - **顺带修正 `IsPhaseOnlyReport`**：原先只看 `PercentComplete/ProcessedFiles/ProcessedBytes/EntryStatus/BatchIndex/EntryKey`，于是「0% 但已带文件名 / 文件大小 / 文件进度」的首个上报被当成纯阶段上报丢弃（`FileName` 一直是 null）。现追加「`CurrentFile` 为空 + `FileTotalBytes == 0` + `FilePercentComplete == null`」三个条件，保证首个能显示文件名的上报走常规处理。
  - **原型**：新增 `docs/prototypes/progress-window-detail-current-file.html`（可播放「分组压缩 → 写出仅存储文件」两阶段，附新旧版对照；通道行故意停在 47%/52%/46%，用于复现「收尾不足 100%」的真实情况）。

  - **测试**：新增 `tests/MantisZip.Tests/Utils/ZipBinaryRewriterProgressTests.cs` 4 例 —— 重写器上报裸条目名（不含 `复制:`/`压缩:`）且字节进度单调、末条覆盖全部字节、Store 条目有 Completed 事件；合并适配器按字节映射百分比（20% + 80×0.5 = 60%）并透传文件名/计数；非 Store 条目的 Completed 不计入文件数；**端到端**（2 个 txt + 6 个 jpg，自适应+多线程）断言合并阶段出现 jpg 文件名且 `ProcessedFiles > 2`、产物 8 条目齐全；另有 `ProgressViewModelTests` 3 例（合并阶段填当前文件行、压缩阶段显示文件大小、终态保留最后文件名）与 `MergeWriteRowIntegrationTests` 1 例（真实引擎跑 2 txt + 6 jpg，把上报序列回放到 VM，断言「当前文件」行有文件名且字节信息非空 —— 不依赖通道百分比）。
  - **验证**：`-Task build -Target core` / `-Target avalonia` 均 0 警告；`-Task test -Target tests` 与 `-Target ui-tests` 全绿；`-Task check` 版本 0.5.3 六处一致；`-Task guards` 4/4。
  - **发布说明**：属 0.5.3 未发布期间的自包含改进（同周期引入、同周期修掉），已按规则 18 经用户确认写入 `RELEASE_NOTES.md` v0.5.3「修复 / Fixes」节（中英各一条，同日追加的「详细面板写入行」按用户要求并入同一条，不另立条目）。

**2026-10-23** — 修复：主窗口目录树根节点（压缩包本身）误用文件夹图标
  - **症状**（用户）：「主窗口目录树那里，根节点是压缩包本身，但是图标是文件夹图标」。
  - **根因**：`src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml` 的 `TreeDataTemplate` 把 `PathIcon` 的 `Data` 写死为 `{StaticResource IconFolder}`，不看节点类型 ⇒ 根节点（`ArchiveTreeBuilder.BuildTree` 返回的 `FolderNode`，`FullPath` 为空、Name 为压缩包名）与所有子目录共用文件夹图标。节点模型 `src/MantisZip.Core/Services/ArchiveTreeBuilder.cs` 的 `FolderNode.Icon` 其实早已区分（根 = 📦 / 目录 = 📁），只是没被绑定。
  - **修法**：① `FolderNode` 新增 `public virtual string? IconKey => string.IsNullOrEmpty(FullPath) ? "IconArchive" : "IconFolder";`（与既有 `Icon` emoji 语义一致，供 `GeometryResourceConverter` 绑定）；② `PreviewTreeNode.IconKey`（原本隐藏基类同名成员）改为 `override`，避免 CS0108；③ `ArchiveContentView.axaml` 的目录树图标改为 `{Binding IconKey, Converter={StaticResource GeometryResourceConverter}}`，图标复用预览树压缩包节点用的 `IconArchive` 资源。
  - **测试**：新增 `tests/MantisZip.Tests/ArchiveTreeBuilderIconTests.cs`（3 例：根节点 `IconKey`=IconArchive 且 `FullPath` 为空、目录子节点=IconFolder、多层推断目录仍为 IconFolder）。
  - **验证**：`-Task build -Target core` / `-Target avalonia` 均 0 警告；`-Task test -Target tests` / `-Target ui-tests` 全绿；`-Task check` 版本六处一致；`-Task guards` 4/4。
  - **发布说明**：图标错误在 0.5.2 已发布版本中同样存在（属用户可见差异），已按规则 18 询问用户后写入 `RELEASE_NOTES.md` v0.5.3「修复 / Fixes」节。

**2026-10-23** — 改进：文件选择器目录树的盘符改用系统真实图标，并显示卷标
  - **需求**（用户 m01438）：「目录树的磁盘显示为磁盘的图标……目录树的磁盘显示卷标（如果存在）」。
  - **现状问题**：`src/MantisZip.UI.Avalonia/Controls/QuickPathControl.axaml.cs` 的 `LoadTreeRoots()` 给每个盘符节点套的是**文件夹图标**（`IconService.GetFolderIcon()`），名字是裸盘符 `C:`，既不体现驱动器类型、也拿不到卷标。
  - **修法**：① `src/MantisZip.UI.Avalonia/Models/Win32IconProvider.cs` 的 `GetIconFromShell` 增加 `bool useFileAttributes = true` 参数，并新增 `GetDriveIcon(string rootPath)` —— 取盘符图标**必须去掉** `SHGFI_USEFILEATTRIBUTES`（带该 flag 时 Shell 只按文件属性蒙版返回通用图标，磁盘无扩展名会退化成文件夹图标），结果按 `__drive__{root}` 缓存；② `src/MantisZip.UI.Avalonia/Services/IconService.cs` 新增 `GetDriveIcon` 封装，非 Windows 平台返回 null；③ `QuickPathControl.LoadTreeRoots` 重写：新增 `EnumerateReadyDrives`（`IsReady` 抛异常的盘跳过）、`GetDriveLetter`、`GetVolumeLabelSafe`（空卡槽 / 无权限 / BitLocker 锁定 / 网络盘掉线一律按无卷标）、`FormatDriveName`、`DriveTypeNameKey`、`BuildDriveSignature`，显示名统一为「卷标 (X:)」，无卷标时按驱动器类型兜底「本地磁盘 / 可移动磁盘 / 网络驱动器 / 光盘 / RAM 磁盘 / 磁盘」；④ `Controls/QuickPathControl.axaml` 的 `TreeDataTemplate` 改为「真实图标优先 + `IconKey` 矢量兜底」（与列表模板同构），`DirectoryTreeNode` 新增 `IconKey` / `IsNullIcon`，子目录节点补 `IconKey = "IconFolder"`；⑤ 切到「目录树」标签时重扫盘符（U 盘热插拔无需重开选择器），但 `BuildDriveSignature()` 与上次相同则**跳过重建**，避免把用户已展开的层级折叠回去；⑥ 手写 `IconDrive` 几何（`Resources/Icons/AppIcons.axaml`）作非 Windows 兜底，并按规则 8 在 `ViewModels/IconTestViewModel.cs` 注册；⑦ 三语各新增 6 个 `QuickPath_Drive_*` key（规则 13）。
  - **遗留**：网络驱动器若在枚举后掉线，`SHGetFileInfo` 取图标可能阻塞 UI 线程（只对 `IsReady` 为 true 的盘取，且结果缓存，未做异步化）。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/QuickPathDriveLabelTests.cs`（6 例：有卷标拼接、卷标去空白、无卷标按类型兜底、盘符去尾分隔符、六种驱动器类型映射到六个不同 key、系统盘卷标读取不抛异常）。断言不锁具体文案（无头环境 `LocalizationManager` 可能未初始化）。
  - **验证**：`-Task i18n` 1300 key 三语一致；`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests` 全绿；`-Task guards` 4/4；`-Task check` 版本 0.5.3 六处一致。
  - **发布说明**：属 0.5.3 未发布期间的用户可见改进，已按用户确认写入 `RELEASE_NOTES.md` v0.5.3「交互 / Interactions」节（中英各一条，位于繁中分卷术语条目之后）。

**2026-10-23** — 改进：自动重命名后，进度窗口「压缩包列表」显示实际的包名
  - **症状**（用户 m01097 / m01171）：「选择自动重命名的话，压缩包列表还是显示的重命名之前的压缩包名」，指进度窗口顶部「压缩包列表」里那一行（不是底部信息区的文件名）。
  - **根因**：重命名发生在 Core（`src/MantisZip.Core/Services/CompressService.cs` 里 `CompressOutputMode.Separate` 逐项与 `CompressSingleAsync` 单包两条路径各自算 `ComputeRenamedPath`），算完只写日志 `renamed to: …`，**没有把最终路径回传给 UI**；而 `BatchItem.Name` 是 `ProgressViewModel.InitBatchMode` 用计划路径的 `Path.GetFileName` 一次性填的、且属性无变更通知 ⇒ 列表永远停在计划名。
  - **修法（路径回传链）**：① `src/MantisZip.Core/Models/ProgressBatchItem.cs` 的 `BatchItem.Name` 改为带通知属性（`private string _name` + `Set(ref _name, value)`）；② `src/MantisZip.Core/Services/CompressService.cs` 的 `CompressAsync` 增加末位可选回调 `Action<int, string>? onItemOutputPath`，`CompressSeparateAsync` 在 `onItemStatus?.Invoke(i, BatchItemStatus.InProgress)` 之后、`CompressSingleAsync` 在冲突解决算出 `resolvedOutputPath` 之后各回报一次（覆盖/追加时回报路径与计划一致，仍照发）；③ `src/MantisZip.UI.Avalonia/Services/CompressService.cs` 透传该参数；④ `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs` 新增 `public Action<int, string>? BatchOutputPathReporter { get; set; }`，`MainWindowViewModel.Compress.cs` 传给 Core；⑤ `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs` 的 `RunWithProgress` 里把它接到 `pw.UpdateBatchItemName`，`finally` 中置 null（与既有 `BatchStatusReporter` 同一生命周期）；⑥ `src/MantisZip.UI.Avalonia/ViewModels/ProgressViewModel.cs` 新增 `UpdateBatchItemName(int index, string outputPath)`：只换 `Name` / `FullPath`，不动状态与统计；当该索引正是 `_currentBatchIndex` 时同步 `FileName`；⑦ `src/MantisZip.UI.Avalonia/Dialogs/ProgressWindow.axaml.cs` 新增同名转发方法，经 `DispatcherPriority.Background` 回到 UI 线程；⑧ `src/MantisZip.UI.Avalonia/App.CliCompress.cs` 的批处理 CLI 路径同样接上，避免两条入口行为分叉。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/CompressConflictDefaultActionTests.cs` 新增 `Rename_ReportsResolvedOutputPath`（rename 后回调路径 ≠ 计划路径且文件确实落在回调路径上）、`Overwrite_ReportsUnchangedOutputPath`（覆盖时两者一致）；`tests/MantisZip.UI.Avalonia.Tests/ProgressViewModelTests.cs` 新增三例（改写行名与完整路径、当前行同步信息区 `FileName`、越界索引与空路径被忽略）。
  - **验证**：`-Task build -Target core` 0 警告；`-Task build -Target avalonia` 0 警告；`-Task test -Target tests` 与 `-Task test -Target ui-tests` 全绿；`-Task check` 版本 0.5.3 六处一致、三语 1294 key、规则守卫 4/4（本轮无新增文案）。
  - **发布说明**：属 0.5.3 未发布期间的自包含改进，按规则 18 经用户确认后并入 `RELEASE_NOTES.md` v0.5.3「交互」节既有「文件冲突选项现在真正生效」的中英条目（追加一句「列表跟随实际包名」），不另立独立条目。

**2026-10-23** — 计划归档同步：PLAN 已完成条目移出 + 索引补齐 + 两份计划归位（纯 `.md`，无代码变更）
  - **触发**（用户 m00001）：「看看 PLAN.md 里面提到的计划，完成情况与文档记录是否符合，已完成的按规则处理」。逐条核对 PLAN.md 的 21 行条目 → 6 行已完成的仍留在「待实现设计方案」、1 行文档链接指向 `未开始/`（死链）、1 行计划已完成但仍挂在「进行中」。
  - **PLAN.md**：删除 6 行已完成条目（Avalonia UI 功能补齐、进度窗口状态行、启动优化二期 theme trace、启动优化三期 AppSettings 缓存、原生 Win32 Splash、原生图标 DLL）；Office 图片预览 / result-preview-panel ①② 三行改写为「已完成计划内的遗留子项」；文本预览语法高亮行的 `✅` 改为「计划文档已重写，代码尚未实施」（实测 csproj 无 AvaloniaEdit/TextMate）；新增 P2 行指向移回未开始的 unify-file-filter-data。
  - **PROGRESS.md【历史设计方案索引】**：补 8 行（startup-ui-lazy-loading / startup-native-splash / startup-theme-dedup-trace / startup-appsettings-cache / avalonia-ui-feature-parity / html-preview-webview-fallback / Avalonia 移植 Phase 0–9 合并行 / Office 行补「图片预览子项未实施」），并修复两条失效相对路径（`../.omo/...`、`../进行中/...`）→ 索引 101 行 0 死链。
  - **计划文件归位**：`startup-ui-lazy-loading.md` 进行中 → 已完成（头部改 ✅ 并补「完成结论」：三阶段累计 XamlSpan −155~−195 ms，产物 MainFilterBar / ArchiveContentView / Menus/*MenuItems / Menus/TestMenuView）；`unify-file-filter-data.md` 已完成 → 未开始（头部仍是「📋 新计划｜设计中」，实际 `SearchFilters` 仍在用 → 属 WPF 期产物，按规则 11 需转 Avalonia 后实施）。
  - **核实口径**：完成度判断不采信计划文档自述，一律「PLAN.md 说明列 + PROGRESS 里程碑 + 代码实证」三源交叉（计划正文头部普遍没有可机读的状态字段）。
  - **第二轮：进行中计划核查**（用户 m00178）：6 份全部核对，无一份完全完成——`adaptive-compress-ui-convergence` 11/14（剩 Task 12/13 系用户 10-21 拍板暂缓）、`floating-preview-panel` 4/13（Phase 1/3 未做，全仓无 Floating/Docking 文件）、`new-format-support` 仅 tar.gz 可压缩（`ArchiveFormatValues = ["zip","7z","tar.gz"]`，Phase 2–6 未做）、`preview-extended-formats` 3.5/6、`preview-modular-providers` 1/4（`ITableDataProvider` 零消费者且计划仍是 WPF 架构）、`text-fallback-encoding-policy` Phase 1 完成 / Phase 2 待决策。结论：进行中状态与实际一致，无虚报完成；仅 PLAN.md 对 new-format-support 的措辞偏乐观（待后续修正）。
  - **验证**：`pwsh -File scripts\verify-repo.ps1 -Task check` 全过（版本 6 处 0.5.3 / 三语 1294 key / 4 项规则守卫）。
  - **发布说明**：纯文档归档，无用户可见变化 → `RELEASE_NOTES.md` 不更新（规则 18）。

**2026-10-22** — 修复：压缩设置对话框的「文件冲突策略」等执行侧设置不生效（拷贝清单漂移）
  - **症状**（用户 m00576）：「压缩窗口的文件冲突选项似乎不起作用」。复现形态：在对话框里选「自动重命名 / 覆盖 / 跳过」，点开始后仍然弹「目标文件 xxx.zip 已存在」，必须再选一次。
  - **排查与被排除的假设**：① 下拉→VM 绑定（无头 `[AvaloniaFact]` 实测 `SelectedIndex=skip` 后 `vm.ConflictAction=="skip"`，正常）；② `CompressSettingsViewModel.ConflictAction` ↔ `SelectedConflictActionOption` 双向同步（`partial void OnXxxChanged`，正常）；③ `CompressFlow.MapDefaultConflictAction` 的四种映射（overwrite/rename/skip/add，正常）；④ `CompressService` 的 ResolveConflict / CanAdd 分支（`CanAdd` 决定 add 是否可用，正常）；⑤ 用户日志 `%LOCALAPPDATA%\MantisZip\debug.log` 里同一路径出现过 `conflict resolution for …: Overwrite` / `Rename` —— 说明 Core 侧映射本身没问题，问题只可能出在「对话框 VM → 执行 VM」之间。
  - **根因**：`Views/MainWindow.axaml.cs` 的 `ShowCompressSettingsDialog` 里，对话框是**另一个全新的 `CompressSettingsViewModel`**，关窗后靠手写逐属性清单拷回执行侧 VM，**这份清单里没有 `ConflictAction`** ⇒ `cvm.ConflictAction` 仍是设置里的默认值 `"ask"` ⇒ 永远弹询问框。同一份清单还漏了 `SaveToLibrary` / `RulesText` / `PasswordDescription`（密码库勾选与规则一起丢）。这是该清单第三次漏项（前两次：`MultiThreadedCompression`/`AdaptiveSmartDetect`/`ParallelCompressDegree` 恒 false、分卷大小恒 0），代码里已有两处注释承认过同类问题。
  - **修法（用户拍板方案 B：收敛拷贝 + 守卫）**：① `ViewModels/CompressSettingsViewModel.cs` 新增 `public void CopyExecutionSettingsFrom(CompressSettingsViewModel source)`，把七组执行侧设置（源路径 / 输出 / 密码加密含保存到库 / 注释 / 冲突策略 / 格式与引擎选项 / 分卷）集中到一处，XML 注释记录三次漏拷历史与「`FileFilter` 由 View 读、`AdoptPlan` 必须最后调用」的留白；② `MainWindow.axaml.cs` 的 30 行手抄清单整体换成 `cvm.CopyExecutionSettingsFrom(dialog.ViewModel)` + `cvm.FileFilter = dialog.GetFilter()` + `cvm.AdoptPlan(...)`；③ 新增 `tests/…/CompressSettingsDialogCopyTests.cs` 反射式漂移守卫：枚举 VM 全部可写属性，必须落在 `Covered`（逐个赋特定值，拷贝后断言相等）或 `Excluded`（必须写理由）之一，新增可写属性两处都没登记即红。
  - **解压侧同步收敛**（用户拍板「现在一并收敛」）：「解压设置对话框（`MainWindow.axaml.cs:225-253`）→ 执行 VM」是同一结构，清单目前完整但同样无守卫 → 照本方案加 `ExtractSettingsViewModel.CopyExecutionSettingsFrom`（目标目录 / 冲突策略 / 完成后动作 / 并行快照共 10 个执行侧字段），`MainWindow` 侧 12 行手抄清单换成一行拷贝 + `FilteredEntryKeys`，并新增 `ExtractSettingsDialogCopyTests`（同样的分类守卫 + 逐属性拷贝断言）。解压侧**无用户可见行为变化**，故 `RELEASE_NOTES.md` 不另立条目（规则 18）。
  - **测试**：`CompressSettingsDialogCopyTests` 两例（分类守卫 + 逐属性拷贝断言，后者要求至少 20 个属性得到有效验证，避免测试值与默认值撞车后形同虚设）；既有 `CompressConflictDefaultActionTests`（skip/rename/overwrite/add + 弹窗选择 + 计划路径）继续覆盖 Core 侧映射。
  - **验证**：`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests` 全绿；`-Task i18n` / `-Task guards` 无新增问题（本轮无文案变更）。
  - **发布说明**：`ConflictAction` 漏拷在 0.5.2 已发布版本里存在，按规则 18 属于「上一版本已发布、用户实际可能遇到」→ 已在 `RELEASE_NOTES.md` v0.5.3 补「修复」条目。

**2026-10-22** — 修复：完成后计时仍被重置（迟到批次回调）；终态隐藏瞬时速度；新增「压缩后大小」
  - **症状**（用户第二轮实测）：① 压缩完成后「已用时间」不是停住，而是又归零重算（上一轮修好的是 `SetProgress` 迟到上报那条路径，还有第二条）；② 完成后瞬时速度僵在最后一帧；③ 希望补上「压缩后大小」。
  - **根因（竞态，非漏写）**：批处理回调 `SetCurrentBatchItem` 经 `Dispatcher.UIThread.Post(..., DispatcherPriority.Background)` 投递，而终态 `SetComplete` 由操作闭包在 UI 线程**直接**执行（Normal 优先级）⇒ 队尾那条 `SetCurrentBatchItem` 一定排在冻结之后才跑。它会调用 `BeginPreparing()`，而上一轮我把「新操作」语义放在这里（`if (_finalElapsed != null) RestartClock()`），于是刚冻结的耗时被打回 0、终态统计被清空。**任何「以 BeginPreparing 当新操作信号」的写法都不成立**：这条路径在终态之后本来就会到达。
  - **修法**：① `BeginPreparing()` 删掉重置，并在终态后直接 `return`（既不解冻，也不把状态行拉回「正在准备…」）；② 「新操作」重置只保留 `ctor` / `InitBatchMode`（并注释说明为什么不能挂在 `BeginPreparing` 上）；③ `SetCurrentBatchItem` 终态后整体丢弃；④ `SetProgress` 的终态分支只吸收 `TotalCompressedBytes`（ZIP 的「后置回填」也在末尾几帧上报，全丢就拿不到压缩后大小），其余照旧丢弃；⑤ `FreezeCompletion()` 清空 `SpeedText` —— 瞬时速度只在运行期有意义，终态由平均速度接管（段 2 的 ⚡ 与中档单行的速度随之隐藏）；⑥ 新增 `CompletionCompressedText` + 三语 key `Progress_Summary_CompressedSize`（解压与非 ZIP 压缩不上报该字节 → 整项隐藏），段 3 统计卡与中档单行各显示一项，状态行复制按钮一并复制；⑦ 顺带删掉因此不再使用的 6 个旧摘要 key（`Progress_Summary_Files/Sep/Elapsed/Ratio/Original/Output`）。
  - **测试**：`NewOperation_ClearsFrozenTerminalState` 改名 `NewBatch_ResetsFrozenTerminalState`（改用 `InitBatchMode` 宣告新操作）；新增 `BeginPreparing_AfterCompletion_KeepsFrozenClockAndStatus`、`SetCurrentBatchItem_AfterCompletion_IsIgnored`、`SetComplete_HidesLiveSpeed`（速度采样器 100ms 节流，需跨窗口两帧才有速度）、`SetComplete_ShowsCompressedSize_WhenEngineReportsIt`、`SetComplete_HidesCompressedSize_WhenNoEngineBytes`、`LateProgress_WithCompressedBytes_StillFillsCompletionStats`。
  - **验证**：`-Task i18n` 1294 key 三语一致；`-Task build -Target avalonia` 0 警告；`-Task test -Target ui-tests` 全绿（394 例）。
  - **发布说明**：并入 v0.5.3 既有条目措辞（「瞬时速度让位于平均速度」「ZIP 压缩显示压缩后大小」），不另立「修复」条目（功能与本轮修复同属未发布的 0.5.3）。

**2026-10-22** — 修复：进度窗口完成后计时器「从 0 重置」且终态统计摘要消失
  - **症状**（用户实测 0.5.3 beta 构建）：操作完成后「已用时间」不是停表，而是归零重新计时；状态行下方的完成摘要也不出现。用户怀疑是 alpha→beta 合并导致。
  - **合并无辜**：`ProgressWindow.axaml` 的终态统计块与 `ProgressWindow.axaml.cs` 的复制拼接都完好，`FreezeCompletion()` / `RefreshTimeDisplay()` 冻结分支也在。问题出在**我自己**写的守卫条件上。
  - **根因**：`ProgressViewModel.SetProgress` 的「计时基线兜底」写成了 `if (_opStartUtc == default || _finalElapsed != null) RestartClock();`，而 `RestartClock()` 一次做三件事：`_opStartUtc = DateTime.UtcNow`、`_finalElapsed = null`、清空终态统计文本。`SetProgress` 是「Safe to call from any thread」→ 内部切回 UI 线程，worker 线程最后几帧上报会排在 `SetComplete` / `SetErrorSummary` / `Cancel` **之后**执行 ⇒ 终态刚冻结就被这条迟到上报解开：耗时归零重算 + 统计清空。两个症状同源。
  - **修法**：① `SetProgress` 开头加终态守卫 `if (_finalElapsed != null) return;` —— 终态黏滞，迟到上报整体丢弃（也不再回写 100% 的主进度）；② 兜底条件回归 `if (_opStartUtc == default) RestartClock();`，并注释「绝不能带 `_finalElapsed != null`」防止下次被当成冗余加回去；③ 「新操作」改由 `BeginPreparing()` 宣告：仅当上一轮已终结（`_finalElapsed != null`）才 `RestartClock()`，批处理中途切换档案时 `_finalElapsed` 为 null 故不重置，整批仍共用一个计时基线。
  - **测试**：`NewOperation_ClearsFrozenTerminalState` 改用 `BeginPreparing()` 当新操作信号（原用例把错误语义写死了）；新增 `SetProgress_AfterCompletion_KeepsFrozenElapsedAndSummary`（模拟迟到上报后断言冻结值、终态统计、已用时间三者都不变）。红绿实证：只 stash 掉 ViewModel 修复重跑，两条用例 2/2 失败；恢复后 2/2 通过。
  - **验证**：`-Task build -Target avalonia` 0 警告；`-Task i18n` 1299 key 三语一致；`-Task test -Target ui-tests` 全绿。
  - **发布说明**：停表与终态摘要是本版本（0.5.3）新增能力、缺陷也在本版本内修掉，按规则 18 不进 `RELEASE_NOTES.md`（没有用户拿到过带该缺陷的发布版）。

**2026-10-22** — CI 门禁覆盖 beta + 明确三分支角色（用户拍板）
  - **背景**：本轮全部工作（启动优化三阶段 / 打开压缩包闪退修复 / 进度条与目录条修复 / 「数据条」改名）都在 `beta` 上，而 `ci.yml` 的触发分支只有 `[main, alpha]` → 推送 beta 根本不跑门禁（alpha 上一批加 `alpha` 时就是因为同一类问题被补上的）。
  - **改动**：`.github/workflows/ci.yml` 的 `push` / `pull_request` 触发分支改为 `[main, alpha, beta]`。
  - **分支角色（2026-10-22 明确）**：`alpha` = **新功能分支**（日常新功能开发）；`beta` = **调试除错分支**（缺陷复现 / 修错 / 验证）；`main` = **发版分支**（只在发版合并时前进）。三条都要过门禁。
  - **同步三处**（CI 配置与文档必须一致）：`.github/workflows/ci.yml`、`AGENTS.md`「Quick start」新增「分支角色」条目并改写「CI 触发分支」、`docs/MAINTENANCE.md` 第 5 节「CI 门禁」的触发说明。
  - **验证**：YAML 结构检查通过（无 TAB、两条 branches 行就位）；`verify-repo -Task check` 全过。

**2026-10-22** — 上一批守卫/CI 提交的收尾修补：门禁补 alpha 分支、兜底按配置取程序集、行尾统一
  - **动机**：评审同步过来的 `4d2b641`（规则守卫 + CI 静态门禁）时实测发现四处会被真实踩到的问题，逐条修掉。
  - **CI 触发分支**：`.github/workflows/ci.yml` 原来只 `on.push/pull_request.branches: [main]`，而日常开发在 `alpha`（`main` 只在发版合并时前进）⇒ 新门禁在 alpha 推送时根本不跑。两条都加上 `alpha`。
  - **MTP 兜底按配置取程序集**：`scripts/verify-repo.ps1` 新增 `Get-ConfigurationFromArgs`（识别 `-c X` / `--configuration X` / `-c:X` / `--configuration=X` / `-p:Configuration=X`），`Get-TestAssemblyPath` 加 `-Configuration`：传了配置就只在 `bin/<配置>/**` 里找，找不到返回 `$null` 让调用方先按同样参数构建 —— 原实现按 `LastWriteTime` 取最新程序集，`-c Release` 时可能拿旧 Debug 产物直接 `dotnet exec`。
  - **`target` 不再依赖动态作用域**：`Invoke-VerifyDotnet` 新增 `-TargetName` 参数，结果字段 `target = $TargetName`；原实现读脚本级 `$Target`，靠 PowerShell 动态作用域「碰巧」能拿到，函数一旦被挪动或加 `param($Target)` 就会静默变成空串。4 处调用点（build / test / 兜底 build / 兜底 exec）全部显式传名，兜底前的预构建补 `-AdditionalArgs $ExtraArgs`。
  - **行尾统一**：新增根目录 `.gitattributes`（`* text=auto eol=crlf`，二进制扩展名列表 `binary`，`*.sh/*.patch/*.diff` 为 `text eol=lf`）。此前 `.editorconfig` 要求 `end_of_line = crlf` 但没有任何执行者，`core.autocrlf=true` 只在本机生效、换人即漂。索引里 732 个文本文件已全是 LF、170 个二进制已标记 `-text`，故加完 `git status` 无大规模重排。
  - **文档契约漂移**：计划文档里 `-Task check` 的 JSON 形状仍写 `{ok, checks:[{task, ok, …}]}`，实现早已是 `{ok, checks:[{task, result:{…}}]}`（加 guards 后每项结果本身是完整对象，平铺会与 `task` 抢名字）—— 计划文档 `107` / `188` 行同步修正。
  - **插件文档补第 4 个工具**：`tools/dsh-plugin-mantiszip/README.md` 补 `mantiszip_guards`（对应规则 8 / 10.1 / 13 / 16）、`-Task guards` 用法、`-Root`、`-Task test` 的 MTP 兜底说明（含「传 `-c Release` 时只认该配置产物」），自检段改「5 段」。
  - **AGENTS.md**：Quick start 补 `.gitattributes` 行尾说明与「CI 触发分支：`main` + `alpha`」。
  - **自测同步**：`tools/dsh-plugin-mantiszip/test/self-test.mjs` 原来硬断言「注册了 3 个工具」，加 `mantiszip_guards` 后必挂；改为 4 个工具 + guards 段（断言 4 项守卫的 `ok`）。
  - **验证**：`-Task check` exit 0（版本 6/6 = 0.5.3、三语 1276 key、守卫 4/4）；`-Task build -Target core` exit 0 / 0 错误；`node tools … self-test.mjs` 五段全绿。
  - **跨机器衔接**：新增 `docs/MAINTENANCE.md`（组成图 / 命令速查 / 脚本七段结构 / 四条守卫的覆盖边界 / CI 五段门禁 / 插件装卸 / 反直觉实现 / 环境坑 / 有意留白），`AGENTS.md` 维护脚本段加一行指针——此前「为什么这么写」只散在 2900 行按日期排的本文里。
  - **注释纠错**：「找出测试工程生成的可执行程序集」那段注释原本压在 `Get-ConfigurationFromArgs` 头上（实际属于 `Get-TestAssemblyPath`），已归位；`scripts/verify-repo.ps1` 的 `.NOTES` 补 3 条「看起来多余、删掉就复发」的坑（`$p.ExitCode` 恒 `$null` / 兜底按配置取程序集 / `-TargetName` 不用动态作用域），防止下一个 agent 当成冗余重构掉。
  - **AGENTS.md 规则 13 表述纠错**：原文要求三语 JSON「UTF-8 无 BOM」，但三份文件实测均带 BOM（`EF BB BF`）、`.editorconfig` 也是 `charset = utf-8-bom`；改为「UTF-8 with BOM」并以 `.editorconfig` 为准。
**2026-10-22** — CI 再补两道门禁：依赖漏洞审计 + 产品代码分析器校验（whitespace/style/覆盖率暂缓）
  - **动机**：v0.5.3 的 CI 只有「静态自检 + build + test」，依赖漏洞与代码分析器没有任何拦截。上一轮因缺 pwsh 7、网络不可达而搁置的三项门禁，环境恢复后逐项实测，能过才接、过不了就说明原因。
  - **依赖漏洞审计**：新增根目录 `Directory.Build.props`，开 `NuGetAudit=true` / `NuGetAuditMode=all`（连传递依赖一起审计）/ `NuGetAuditLevel=low`，本地 `dotnet build` 只告警；CI 的 restore 步骤追加 `-p:WarningsAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904` 把漏洞类警告升为错误（**分号必须写 `%3B`**，直接写 `"NU1901;NU1902"` 会被 MSBuild 当成多个开关并报 `MSB1006: 属性无效`）。实测 `dotnet list package --vulnerable --include-transitive`：五个项目 0 漏洞。
  - **分析器门禁**：CI 新增 `dotnet format MantisZip.sln analyzers --verify-no-changes --no-restore --severity warn --include src\MantisZip.Core src\MantisZip.UI.Avalonia src\MantisZip.ShellExt`，实测 exit 0（产品代码 0 发现）。只圈 `src/` 是因为 `tests/` 存量有 25 条 xUnit 分析器告警（xUnit1051 ×21、xUnit2012 ×2、xUnit2013、xUnit2031），属测试可读性问题，单独处理更划算。
  - **暂不设门禁的三项（均有实测数字）**：① whitespace —— 存量 **704 处 / 90 个文件**，主要是单行 XML 文档注释被格式化器要求拆成多行（如 `ArchiveEngine.cs` 的 `/// <summary>异常信息</summary>`），需要一次性全仓重排；② style —— 存量 **40 处 IMPORTS**（`SharpSevenZip` 排在 `MantisZip.Core` 之前，与 `dotnet_sort_system_directives_first` 期望的顺序冲突）；③ 覆盖率 —— 本机 `dotnet test` 的 VSTest testhost 在 `DefaultEngineInvoker.SetParentProcessExitCallback` 抛 `Win32Exception (5): 拒绝访问`（**非沙箱专属，用户本机同样复现**，故 `-Task test` 的 MTP 兜底实际已是主路径），`--collect:"XPlat Code Coverage"` 走不通；MTP 覆盖率要给测试项目加 `Microsoft.Testing.Extensions.CodeCoverage`，涉及测试项目依赖，留待单独决策。
  - **环境排障记录**：`dotnet restore` 报「无法获取 NuGetScratch 锁定文件访问权限 → 无法对 NuGet.Config 进行操作」时，不是 ACL 问题（文件可独占打开、目录可写），而是 IDE/MSBuild 常驻节点持有锁：`dotnet build-server shutdown` 后 restore 立刻恢复；`NUGET_SCRATCH` 环境变量对 SDK 10.0.400 无效，别指望换目录绕开。
  - **验证**（pwsh 7.6.7）：`-Task version`（6/6 = 0.5.3）、`-Task i18n`（1276 key）、`-Task guards`（4/4）全部 exit 0；`-Task test -Target ui-tests` 经 MTP 兜底 **Total 347 / Failed 0 / Skipped 3**；`dotnet build -c Release` 全解决方案 **0 错误 / 26 警告（全部 xUnit 分析器，tests 内）**；新增的两条 CI 命令本地逐条复跑 exit 0。
**2026-10-21** — 工程化自检：AGENTS 规则守卫 + CI 静态门禁 + 测试 MTP 兜底
  - **动机**：AGENTS.md 的 18 条规则里有 4 条本可机器校验（10.1 快捷键登记 / 13 XAML 本地化 key 登记 / 16 禁用原生 StorageProvider / 8 图标注册），此前只靠人肉评审；CI 也只跑 build + test，版本号与三语 key 漂移要等发版才暴露。
  - **`-Task guards`（scripts/verify-repo.ps1）**：四项守卫，`-Json` 输出 `checks[]`，并入 `-Task check`（version + i18n + guards，仍是毫秒级纯文件校验）。
    - 规则 10.1 三方比对：`MainWindow.axaml` 的 `InputGesture` 清单 ↔ `MainWindow.axaml.cs` 的 `RegisterKeyBindings` 登记 ↔ `MainWindowKeyBindingsTests` 期望清单（`Ctrl+,` 与 `Ctrl+OemComma`、大小写做归一化后比较）。
    - 规则 13 双向校验：XAML 里 `LocalizedStrings[Key]` 的 key 必须在 `MainWindowViewModel.UpdateLocalizedStrings()` 的 keys 数组登记；keys 数组里的 key 又必须出现在三语 JSON。**各对话框/面板自持字典的 key 不在比对范围** —— MainWindowViewModel 的字典不是全量加载 JSON，误报 103 条已排除。
    - 规则 16：`OpenFilePickerAsync` / `SaveFilePickerAsync` / `OpenFolderPickerAsync` 只允许命中 `CustomFilePickerDialog.SystemBrowse_Click`（唯一豁免点）。
    - 规则 8：`AppIcons.axaml` 的 `x:Key` 必须在 `IconTestViewModel.LoadAllIcons()` 有对应 `Add()`。
  - **顺带修掉两处存量违规**：`Status_ArchiveStats`（keys 数组登记了、三语都没有 → 死 key，删除）；`IconHtml`（图标资源存在、图标测试窗口漏注册 → 补 `Add`）。
  - **诊断解析补上项目级形状**：`<path>.csproj : error NU1301: …`（restore / NuGet 失败）以前落不进任何规则，构建实际失败却报「0 错误 / 0 警告」；新增 `$RE_PROJ_DIAG` 正则，输出位置分「(项目级) / 文件 / 文件(行,列)」三档，插件 `renderVerify` 同步用 `whereOf()` 保持一致。
  - **CI（.github/workflows/ci.yml）**：新增「静态自检」步骤，依次跑 `-Task version` / `i18n` / `guards`，任一非 0 即红；build / test 两步逻辑不动。
  - **测试 MTP 兜底**：`-Task test` 仅在「失败 + 0 条编译诊断 + 输出里没有 `Passed!`/`Failed!`/`Total: N` 汇总行」三者同时成立时才回退 —— 这三条同时成立 = 用例一条都没跑起来（VSTest testhost 崩溃 / 宿主进程被受限环境拒绝 / 输出整段为空）。兜底用 `dotnet exec <测试程序集>` 直跑 xunit v3 自带的 MTP 入口，完全不经过 testhost；命中时 JSON `runner: mtp` + `fallbackFrom: vstest`，人类可读输出加一行说明并附「输出尾部」自证跑了多少用例。编译错误（`errorCount > 0`）与真实用例失败（有汇总行）不触发兜底，不会掩盖失败。
  - **插件**：`tools/dsh-plugin-mantiszip/index.mjs` 新增 `mantiszip_guards`（薄壳，参数 `root` / `localizationDir`）；`mantiszip_verify` 的 `output.schema` 补上 `runner` / `hostCrashed` / `testsReported` / `tail` 等新字段（schema 是 `additionalProperties: false`），`renderVerify` 同步渲染兜底说明与输出尾部；`node --check` 通过。
  - **未落地（环境所限，非缺陷）**：本机只有 Windows PowerShell 5.1（无 pwsh 7），且 HTTPS 被掐断（`api.nuget.org` / `aka.ms` / `github.com` 的 TLS 握手全部失败、winget 源不可用、`dotnet tool install` 装不上），因此 `dotnet format` 门禁、coverlet 覆盖率、NuGet 漏洞扫描三项未接入。`.editorconfig` 已按既有风格加入，供后续有 SDK 与网络的环境直接启用。
  - **验证**：`-Task guards` 4/4 通过；`-Task check` exit 0（版本 6/6 = 0.5.3、三语 1276 key）；`-Task test -Target ui-tests` 由 MTP 兜底跑出 **Total 347 / Failed 0 / Skipped 3**（直接 `dotnet exec` 复核同值）。
**2026-10-20** — 计划文档校准：winget-publishing / preview-quick-modes / auto-update 三份计划按 v0.5.3 现状修正
  - **winget-publishing**：删除 WebView2 过时引用（WebSetup 风险改为 .NET 10 运行时下载提示）；CI 片段改用 `WINGET_CREATE_GITHUB_TOKEN` 环境变量防 token 泄露；Task 1 补 `delete_repo` 可选权限说明与 fine-grained PAT 限制（winget-create#595）；版本示例 0.4.4 → 0.5.3
  - **preview-quick-modes**：关联计划状态定稿（html-preview-webview-fallback 已完成 / preview-extended-formats 进行中）；GIF 统一为 AnimatedImage 命名（GIF/Animated WebP/APNG）；字幕格式标注「未支持待补」；HTML 双轨已落地说明（NativeWebView 主轨 + ReverseMarkdown 降级）；`AppSettings.Instance` → `AppSettings.Load()`；缩略图冗余章节收敛为指向三个独立计划的引用；PLAN.md 对应登记说明同步
  - **auto-update**：i18n 要求升级为三语（zh-CN / en / zh-TW，规则 13 + `AboutWindowTests` 把关 + `mantiszip_i18n` 校验）；`AppSettings.Instance` → `Load()`+`Save()`（现无 Instance 属性）；便携模式 guardrail 反转（`Portable.txt` 已实现，两形态行为一致）；AboutWindow Tab 头改属性绑定模式（勿用 x:Name）；SettingsWindow Debug Tab 位置修正（第 9 个，非 last）；版本示例全量 0.5.x
**2026-10-21** — 维护工具下沉：新增 `scripts/verify-repo.ps1`，DSH 插件退化为薄壳
  - **动机**：`tools/dsh-plugin-mantiszip/index.mjs`（739 行）把「实现」与「DSH 工具声明」焊死 —— 换 harness（opencode / Reasonix）或让 CI 复用都拿不到能力；而 `AGENTS.md` 规则 12 / 13 与 Version bump checklist 把 `mantiszip_*` 写成强制路径，非 DSH 环境下等于规则断档。
  - **脚本**：新增 `scripts/verify-repo.ps1`（`#Requires -Version 7.0`，约 780 行），5 个 task：`build` / `test` / `i18n` / `version` / `check`（`check` = version + i18n，纯文件校验、秒级）；参数 `-Target`（6 个项目别名）/ `-ExtraArgs` / `-ExtraArgsJson` / `-TimeoutMs` / `-Root` / `-LocalizationDir` / `-Json`；**退出码 0 = 通过、1 = 有问题**，CI 可直接消费。
  - **子进程坑**：`Start-Process -PassThru -RedirectStandardOutput` 的 `$p.ExitCode` **恒为 `$null`**（`WaitForExit($ms)` / `WaitForExit()` / `Refresh()` 均取不到；实测 `cmd /c exit 3` 打印空）⇒ 改用 `System.Diagnostics.Process` + `ArgumentList` + 双流重定向 + 异步读取 + `WaitForExit($BudgetMs)`；超时 `Kill($true)` 后记 `exitCode=-1`。没有退出码就无法判定 `ok`。
  - **插件**：`index.mjs` 739 → 约 640 行，只剩参数校验 / `pwsh -File … -Json` 进程编排 / JSON 解析 / `render`；三个工具的 `parameters`、`output.schema`、`description`、`timeoutMs` 与渲染文案**逐字不变**，JSON 边界也全部保留（`version.versions` 只装命中的来源、缺失只进 `missingSources`；`i18n.duplicates`/`emptyValues` 用 `zhCN`/`en`/`zhTW` 原始 key；空值不计入 `issueCount`）。`package.json` 0.1.0 → 0.2.0。
  - **文档**：`AGENTS.md` Quick start 增加「一键自检」，新增「维护脚本（唯一实现）」段落，规则 12 / 规则 13 / Version bump checklist 三处改为「首选脚本，`mantiszip_*` 为 DSH 内等价工具」；顺带修正「无 CI、无 pre-commit、无 linter」的过期表述（CI 自提交 b06087d 起就存在）。插件 README 重写：分层图（agent → 工具 → 薄壳 → 脚本）、「不经 DSH 直接跑」用法表、沙箱两条限制。
  - **验证**（真实仓库）：`-Task version` 0.5.3 六处一致；`-Task i18n` 三语 1276 key、0 问题；`-Task check` exit 0；`-Task build -Target avalonia` exit 0 / 0 错误 / 0 警告；`node tools/dsh-plugin-mantiszip/test/self-test.mjs` 四段全绿（含 23.2s 真实构建）。
  - **负向验证**：临时夹具（假 `MantisZip.sln` + 两份不同版本号 + 缺文件 + 缺/多/重复 key + 占位符错位）跑 `-Task check` 返回 exit 1 并逐条报出，排除「永远绿」的假门禁。
  - **环境限制（非缺陷）**：DSH workspace-write 沙箱下 `dotnet build` 写 `obj/` 报 `MSB3491 … Access to the path … is denied`，Node 起带管道的子进程报 `spawn EPERM`；脚本/插件在完全权限或 CI 上正常，README 已记录两种现象与绕过方式。
  - **后续**：CI 接线（`-Task check` + 装 7-Zip 放开 `SevenZipEngine` 过滤）与第 4 层工具（`hygiene` / `docs` / `installer`）不在本期。
**2026-10-22** — issue #46 反馈处理：文件选择器面板标签可记忆/可固定 + 进度窗口完成后停表并给出终态统计
  - **来源**：GitHub issue #46（用户把意见写在截图里）。截图无法直接读取 → `web_fetch` 抓页面 HTML、正则提取 `private-user-images` 链接后下载 6 张图再逐张读。
  - **「面板标签」与「默认路径优先级」是两套东西**（此前的混淆点）：`Controls/QuickPathControl` 的四个标签是**来源切换**（收藏/历史/窗口/目录树）；`AppSettings.DefaultPathOrder` + `ResolveInitialPath()` 的优先级链只决定**初始目录**，与面板停在哪个标签无关。
  - **面板标签记忆**：`AppSettings.PickerSourceTab`（存 `PathTab` 名称，空串=默认）+ `PickerRememberTab`（默认 `true`）；`Controls/QuickPathControl.axaml.cs` 增 `public static PathTab ParseTabOrDefault(string? value)`（空/未知/越界 → `PathTab.Favorites`，与旧行为一致）；`Dialogs/CustomFilePickerDialog` 打开时还原、关闭时**仅在「记住」模式**回写标签（固定模式下不回写，否则策略会被静默降级成记住）。
  - **设置页新增「路径」tab**：`Settings_Tab_Path`；把「默认路径优先级」整块从「高级」搬入，并在下方加「文件选择器面板标签」块（勾选框 `PickerRememberTab` + 仅在未勾选时可见的 `PickerTabOptions` 下拉，按规则 6 用 `IsVisible` 而非 `IsEnabled`）。ComboBox 沿用 `Option` + `ItemTemplate{Display}` 范式。
  - **完成后不再计时**：`ProgressViewModel` 增 `_finalElapsed`；`SetComplete` / `SetErrorSummary` / `Cancel` 三条终态路径统一调 `FreezeCompletion()`（幂等，多次调用只认首次），`RefreshTimeDisplay()` 命中冻结值后直接返回 → code-behind 的每秒 tick 不再让「已用时间」增长。
  - **终态统计并入信息区**（用户实测后改版）：最初是状态行下方另起一块多行摘要（`CompletionSummaryText`），用户实测反馈「跟 StatsCardsPanel 里显示的内容有重叠」，改为不再另立区块、直接扩展现有信息区——完整密度档在 `StatsCardsPanel` 末尾新增「压缩包数量 / 平均速度」两张卡（段 3，`IsVisible="{Binding HasCompletionStats}"`），中档在单行末尾追加同两项（中档没有卡片），段 2 的通道元信息同时补上实时速度块（`HasLiveSpeed`）。只补统计卡、时间行、通道元信息拿不到的维度——文件数、用时、体积/压缩率已被它们覆盖，终态不再复写。VM 侧 `HasCompletionSummary`/`CompletionSummaryText` 随之更名为 `HasCompletionStats`/`CompletionArchivesText` + `CompletionSpeedText`，`BuildCompletionSummary()` 收窄为 `BuildCompletionArchivesText()`（非批次恒 1；批次部分失败显示「成功 n / 共 m」）；Row 4 恢复为单行状态行，窗口不再因终态额外长高。批量字节累计靠 `SetCurrentBatchItem` 在切换档案时把 `_currentArchiveBytes` 结算进 `_finishedArchiveBytes`（放在 Pending 守卫之后，避免同一档案重复计入）；状态行复制按钮改为「状态文案 + 终态统计」一并复制，便于抓日志。
  - **i18n**：终态只保留 5 个 `Progress_Summary_*`（`_ArchivesCreated` / `_ArchivesCreatedPartial` / `_ArchivesExtracted` / `_ArchivesExtractedPartial` / `_AvgSpeed`），原 `_Files` / `_Sep` / `_Elapsed` / `_Ratio` / `_Original` / `_Output` 随多行摘要一起删除（避免死键）；另有 5 个 `Settings_Tab_Path` / `Settings_PickerTab_*`。
  - **测试**：`ProgressViewModelTests.cs` 新增 6 例（完成后冻结 + 终态统计非空、耗时 >0.5s 时出现平均速度、失败同样冻结、新操作清空终态、迟到上报不覆盖冻结值与统计、批量部分失败统计出现比例）；XAML 级 `ProgressWindow_TerminalStats_AppearInInfoArea` 断言中档两项初始隐藏、终态可见，且旧的多行摘要块已移除；另有 `QuickPathTabPersistenceTests.cs`（`ParseTabOrDefault` 12 例）与 `SettingsPickerTabOptionsTests.cs`（下拉 4 项与默认值）。
  - **验证**：`-Task i18n`（1292 key 一致）、`-Task build -Target avalonia`（0 警告）、`-Task test -Target ui-tests` 全绿。
  - **发布说明**：按用户要求写入 `RELEASE_NOTES.md` 的 v0.5.3「交互」节，两条（面板标签可记住/可固定、进度窗口停表 + 终态统计），措辞按「本版本改进」而非「修复」——这两项都是本周期新增能力，上一版本用户拿不到带缺陷的版本。
  - **zh-TW 分卷术语修正**：`strings.zh-TW.json:373-374` 原「分磁碟區大小」/「不分磁碟區」属概念错位——「磁碟區」是硬碟分割（disk volume），压缩档的 volume 是「卷／分割檔」。按用户选定改为「分割檔大小」/「不分割」（对齐 WinRAR 繁中「切成分割檔，大小」），并同步统一 `Settings_AdaptiveOverrides_MtWarning`（:29）与 `AdaptiveHelp_Markdown`（:1307）说明文字里的「分卷」→「分割檔」。简中/英文不动。
  - **进度窗口状态行按阶段显示**（同一窗口的第二轮要求：状态行太粗）：Core 新增 `ArchivePhase`（`Scanning` / `ReadingArchive` / `Compressing` / `Extracting` / `Finalizing` / `Testing`，见 `src/MantisZip.Core/Abstractions/ArchiveEngine.cs`）+ `ArchiveProgress.Phase`（可空，null = 旧行为，旧调用方不受影响）+ 扩展方法 `ReportPhase()`。三引擎在阶段边界各报一次：ZIP 压缩覆盖 扫描 / 加密原生 / mt=on 并行 / 逐条目 / 合并 / 后置回填，ZIP 解压覆盖串行与并行两条路径，7z 覆盖压缩/解压/测试，tar.gz 覆盖三条路径（`AddToArchiveAsync` 追加操作暂未上报）。UI 侧 `ProgressViewModel.ApplyPhase()` 把阶段映射成状态行文案（三语 6 个 `Progress_Phase_*`），扫描阶段切不定进度条并在「文件计数」行显示「已发现 N 个文件」（`Progress_FileCount_Scanning`，与 `FileCountText` 互斥显隐）；`BeginPreparing` / `SetComplete` 清空阶段与扫描计数，`StatusKind` 为 `Paused` / `Failed` / `Cancelled` 时阶段文案不覆盖人为状态。
  - **FileScanner 去硬编码中文**（规则 13）：原先把 `正在扫描: xxx (N 个文件)` 拼进 `CurrentFile`，现改为 `CurrentFile`=相对路径 + `TotalFiles`=已发现数 + `Phase=Scanning`，文案统一由 UI 层本地化。
  - **测试**：`ProgressViewModelTests.cs` 新增 5 例（阶段改状态行 / 扫描期不定进度条 + 计数 / 离开扫描清计数 / 暂停态不被覆盖 / 终态清扫描计数）。
  - **未上报阶段的流程（已知留白）**：`CompressService` 的批量/单档分派与 `AddToArchiveAsync` 追加操作不上报阶段，窗口在这些时点仍显示窗口标题文案（不会错，只是不够细）。
  - **遗留**：「最愛」的 ❤ 图标随后续「更换图标库」计划一并处理。

**2026-10-22** — 「进度条」菜单项改称「数据条 / Data Bars」（术语纠正，用户拍板）
  - **动机**：文件列表里那两条「每行文字后表示相对占比的彩色横条」此前叫「进度条」，但它表达的是**数据相对占比**、不是任务进度，且与解压/压缩窗口里的真·进度条（`ProgressWindow`）混淆 → 改称「数据条 / 資料條 / Data Bars」。
  - **改动范围**（用户拍板：只改可见文案 + i18n key 名）：
    - 三语文案：`Menu_ProgressBars` → `Menu_DataBars`；zh-CN「进度条」→「数据条」、zh-TW「進度列」→「資料條」、en「Progress Bars」→「Data Bars」（三语 key 集一致）
    - 视图绑定 `Controls/Menus/ViewMenuItems.axaml` + `MainWindowViewModel.UpdateLocalizedStrings()` 的 key 登记数组同步改名（规则 13）
    - **内部标识符保留旧名 + 加注记**：`AppSettings.ShowProgressBars`（settings.json 持久化键，改名会丢老用户设置）、`MainWindowViewModel.ShowProgressBars`、`ArchiveItemModel.ProgressBarEnabled`、13×2 个 `ProgressBar*` 主题资源键（改名漏一个即运行时报 KeyNotFoundException，阶段 2 已踩过同类坑）
    - 注释/文档术语：src 内涉及该横条的注释、RELEASE_NOTES 的两条修复说明、ARCHITECTURE 现状描述 → 改为「数据条」；**真·进度条**（解压/压缩窗口、批进度条、轨道对比度等）表述保持不变
  - **术语对照**：ARCHITECTURE 新增「术语：数据条（Data Bars）≠ 进度条（Progress Bar）」小节（含为何代码名不改的理由表）
  - **验证**：`-Task i18n` 三语 key 集一致；UI 全量测试通过；构建 0 错 0 警
**2026-10-22** — 修复「目录基线」目录条着色未生效（迁移遗留 bug）
  - **根因**：模型算出的 `UseDirProgressColor`（`item.IsDirectory && SeparateDirBaseline`）与 4 个 `*BarBrushKey`（`SizeBarBrushKey` / `CompressedSizeBarBrushKey` / `RatioBarBrushKey` / `DateBarBrushKey`）**无人使用** → 视图里 4 个数据条 Rectangle 的 `Fill` 是硬编码的单一 `DynamicResource` → **目录的条与文件的条同色**，「目录基线」开关只影响长度基准、不影响颜色。
  - **WPF 参考实现**（`git show 98ca7d42^:src/MantisZip.UI/MainWindow/MainWindow.xaml` 501-560 行）：大小 / 压缩后大小两列的 Rectangle 挂 `Style` + `DataTrigger`（`UseDirProgressColor == True` → 换 `ProgressBarSizeDirBg` / `ProgressBarCompressedSizeDirBg`）；压缩率 / 时间两列是单色硬编码（无 DataTrigger）。
  - **修复**（`ArchiveContentView.axaml`）：两列各改为**双 Rectangle 叠加**（文件色 + 目录色），用 `IsVisible="{Binding !UseDirProgressColor}"` / `IsVisible="{Binding UseDirProgressColor}"` 切换 → 保留 `DynamicResource` 随主题联动（不引入 key→brush 转换器，也避免主题切换后颜色过期）。
  - **测试**（`ProgressBarDirColorTests` 2 条）：
    ① 运行时级 —— 构建「大小」列的 `CellTemplate` → 两条 Rectangle 的 `IsVisible` 随 `UseDirProgressColor` 互斥；
    ② 纯文本守卫 —— 两列必须分别用 `ProgressBarSizeBrush`/`ProgressBarSizeDirBrush`、`ProgressBarCompressedSizeBrush`/`ProgressBarCompressedSizeDirBrush` 两个**不同**键（运行时无法断言颜色值：`DynamicResource` 需控件在视觉树内才能解析到 Application 资源，离游离控件拿不到）。
    - 已红/绿实证：删掉第二个 Rectangle → 运行时用例失败（count 1 ≠ 2）。
  - **踩坑记录**：
    - `IDataTemplate.Build(param)` **不会**把 param 设为 DataContext → 必须手动 `root.DataContext = item`，否则模板内绑定不求值（`IsVisible` 恒为默认 true）。
    - `Avalonia.Controls.Shapes` 与 `System.IO.Path` 同名冲突 → 测试里用 `using IOPath = System.IO.Path;` 别名。
  - **模型注记**：`ArchiveItemModel` 的 4 个 `*BarBrushKey` 加注记 —— 当前视图未使用（换色走双 Rectangle + IsVisible），勿误以为改这里就能换色。
  - **RELEASE_NOTES**：经用户拍板，按规则 18 口径（属「上一版本已发布、用户可遇到」的问题）写入 `RELEASE_NOTES.md` 的 v0.5.3 新增「修复 / Fixes」节 —— 含「进度条开关失效」与「目录条底色不可区分」两条（中英各一）。
**2026-10-22** — 修复「视图 → 数据条」开关按下不刷新（迁移遗留 bug）
  - **现象**：用户实测发现「视图」菜单下「进度条」开关按下后界面不刷新（进度条不出现/不消失）。
  - **根因调查**：
    - `ToggleProgressBars()` 只做三件事：翻转 `ShowProgressBars`、写设置、给 `CurrentEntries` 逐条设 `item.ProgressBarEnabled`。
    - 但 `ProgressBarEnabled` 在 Avalonia 视图里**无人绑定**（死属性）→ 写了没人读。
    - 进度条的实际显示由**比例值**决定：4 个列的 `Rectangle.Width` 绑定 `MultiBinding(SizeRatio/CompressedSizeRatio/DateRatio/RatioBarValue × 列宽)`。
    - 比例值只在 `PopulateEntries` 里、且 `ShowProgressBars == true` 时经 `ComputeProgressBarRatios()` 计算 → **切换开关不重算、也不清零** → 显示不变（关闭后旧比例仍在，条依旧显示；开启后比例为 0，条不出现）。
  - **WPF 参考实现**（`git show 98ca7d42^:src/MantisZip.UI/MainWindow/MainWindow.xaml` / `MainWindow.Menu.cs`）：`ToggleProgressBars_Click` 在保存设置后调用 `FilterFiles(_currentFolder)` **重填当前目录** → 条目重建、比例按新状态归零/重算；WPF 模板本身也**没有** `ProgressBarEnabled` 的显隐绑定（条靠比例值 0 隐藏）→ Avalonia 版缺的是「重填/重算」这一步。
  - **修复**（`MainWindowViewModel` + `MainWindowViewModel.Navigation.cs`）：
    - 新增 `ClearProgressBarRatios()`：把 `SizeRatio` / `CompressedSizeRatio` / `DateRatio` / `RatioBarValue` 全清零（→ Rectangle 宽度 0 → 条隐藏）
    - `ToggleProgressBars()`：开启 → `ComputeProgressBarRatios()`（重算 → 条显示）；关闭 → `ClearProgressBarRatios()`；并同步每条的 `ProgressBarEnabled`
    - **保留当前条目与选中项**（不重建集合）—— 比 WPF 的重填体验更好，且避免闪烁
  - **测试**：`ProgressBarToggleTests` 1 条（真实临时 zip：开启时比例 > 0 → 关闭时四项比例全为 0 → 再开启时比例重算 > 0），已红/绿实证。
  - **顺带发现（同族遗留，暂未修）**：模型里 `SizeBarBrushKey` / `CompressedSizeBarBrushKey` / `RatioBarBrushKey` / `DateBarBrushKey` 四个属性**同样无人使用** → 「目录基线」开关的**目录条着色**在 Avalonia 版未生效（WPF 用 `Style`+`DataTrigger` 按 `UseDirProgressColor` 切 `ProgressBarSizeDirBg` 等，迁移时丢成硬编码 `Fill="{DynamicResource ProgressBarSizeBrush}"`）。
**2026-10-22** — 启动优化阶段 3：菜单子项延迟加载（XamlSpan −40ms，另有 TestMenu 分离 −18.7ms）
  - **先实测**：临时把 `<Menu>` 子项全删（只留 5 个空顶级菜单）发布对比 → 菜单子项总成本 **≈44ms**（XamlSpan 239.7→195.9ms，6 轮交错）。
  - **3a TestMenu 分离（−18.7ms）**：原先内联在 `MainWindow.axaml` 的 28 个诊断子项，Release 构建虽 `IsVisible=false`（`AppConstants.ShowTestMenu` 是**编译期常量** false）但**仍被实例化** → 抽出 `Controls/Menus/TestMenuView.axaml`（UserControl，Content = 该 MenuItem），`TestWindow_Click` 随之迁入（dialog owner 改用 `TopLevel.GetTopLevel(this)`），`MainWindow` 仅在 `#if DEBUG` 创建并挂入（同时消除 CS0162 不可达告警）。测量：XamlSpan **238.4 → 219.7ms（−18.7ms，6/6 轮胜）**。
  - **3b 四个顶级菜单子项懒加载（−40ms）**：
    - 文件/编辑/视图/工具共 25 项各自抽出 `Controls/Menus/{File,Edit,View,Tools}MenuItems.axaml`（根 `StackPanel` + `x:Class` → 可枚举 `Children` 便于搬运）
    - `MainWindow` 里对应顶级 `MenuItem` 变空壳（`x:Name`）+ `HookLazyMenu(menuItem, ensure)`：挂 `PointerEnteredItem`（鼠标悬停预构建，点击展开时已就绪、无空白帧）+ `SubmenuOpened`（键盘展开兜底）
    - `AttachMenuItems()` 把视图 `Children` 搬进 `MenuItem.Items`，并**显式设 `DataContext`**（脱离原父级后继承链断裂，否则菜单项绑定全失效）
    - `RecentFileMenuItem_Click` 随文件菜单视图迁入（XAML 事件处理器必须在声明它的类中）
    - **局部资源随迁**：`ViewMenuItems` 用到的 `BoolToToggleBgBrushConverter` 原声明在 `MainWindow.Window.Resources` → 搬进该视图 `<StackPanel.Resources>`，并从 `MainWindow.Resources` 移除（阶段 2 教训的直接应用）
    - 测量：XamlSpan **276.5 → 236.5ms（−40ms，6/6 轮胜；该轮机器整体变慢，InitDone 537→680，用同轮相对值比较）**
  - **测试**：`MainMenuLazyLoadTests` 3 条（默认不创建 / 幂等 / 搬运后 DataContext 仍是 VM）；守卫测试扩展 `MenuViews_ReferencedStaticResources_AreResolvable`（4 个菜单视图的 StaticResource 可解析性，已红/绿实证：移除 `BoolToToggleBgBrushConverter` → 守卫报错）。
  - **GUI 冒烟**：`--open <zip>` 启动 → GBK 文件名包 / AES 加密包均进程存活、标题正确、事件日志无 `.NET Runtime 1026`。
  - **累计（相对计划起点 `4d2b6417`）**：XamlSpan 约 **−155 ~ −195ms**（阶段 1 −27 / 阶段 2 −68~−108 / 3a −18.7 / 3b −40）。
**2026-10-22** — 修复「打开压缩包即闪退」：拆出内容区漏搬窗口局部静态资源
  - **现象**：用户反馈打开压缩包瞬间闪退；应用无异常日志（GUI 子系统无 stderr）→ 查 **Windows 事件日志** `.NET Runtime / 1026`（未处理异常）拿到完整堆栈。
  - **堆栈**：`KeyNotFoundException: Static resource 'RatioToWidthConverter' not found` → `StaticResourceExtension.ProvideValue` → `ArchiveContentView.XamlClosure_2.Build_3`（ArchiveContentView.axaml:327）→ `DataGridTemplateColumn.GenerateElement` → `DataGrid.PopulateCellContent` → `DataGrid.GenerateRow`（**渲染首行**时才构建 CellTemplate）。
  - **根因**：`RatioToWidthConverter` 原声明在 `MainWindow.axaml` 的 `<Window.Resources>`（**窗口局部资源**）；内容区拆成 `UserControl` 后静态资源查找作用域只到本视图 → 宽度/压缩率/压缩后大小等 4 列的 CellTemplate 全部取不到该转换器。空集合时 CellTemplate 永不构建 → **只在真实打开压缩包时崩**，测试环境全绿。
  - **修复**：`RatioToWidthConverter` 随视图迁入 `ArchiveContentView.axaml` 的 `<UserControl.Resources>`（与阶段 1 把 `NullableLongConverter` 迁入 `MainFilterBar` 同法）；同时清掉 `MainWindow.Resources` 里已无人引用的 `NullableLongConverter` / `RatioToWidthConverter`（`FileSizeConverter` / `BoolInvertConverter` / `BoolToToggleBgBrushConverter` 仍被 MainWindow 自身引用 → 保留）。
  - **新增守卫 2 条**（`MainArchiveContentLazyLoadTests`）：
    ① `ArchiveContentView_ColumnTemplates_Build_WithoutMissingStaticResource` —— **运行时级**：遍历各列 `CellTemplate` 逐个 `Build(item)`；headless 下 DataGrid 因测试宿主未加载主题而无模板、不生成行，直接构建模板可复现**同一条 XAML 构建路径**（已红/绿实证：缺资源 → 4 列抛同一 `KeyNotFoundException`）。
    ② `ArchiveContentView_ReferencedStaticResources_AreResolvable` / `MainWindow_ReferencedStaticResources_AreResolvable` —— **纯文本**：XAML 引用的每个 `{StaticResource key}` 必须在【本文件局部资源】或【应用级资源（App.axaml + ThemeLight/ThemeDark + AppIcons）】中；缺任一即失败（覆盖非模板引用的 key）。
  - **教训**：① 拆 UserControl 时**凡被搬走的 XAML 引用到的局部资源必须一并搬走**；② 「只测创建视图」抓不到只在渲染期暴露的缺失资源 → 需要能触发模板构建的用例；③ headless 测试宿主未加载任何主题（`TestAppBuilder` 只 `UseSkia` + `UseHeadless`）→ DataGrid 无模板、不生成行，测试里不要指望虚拟化行生成。
  - **验证**：Release 构建 0 错 0 警；UI 全量 + Core 全量测试通过；`dotnet format analyzers` 与 `-Task check` 全过。
**2026-10-21** — 启动优化阶段 2：压缩包内容区延迟加载（XamlSpan −108ms）
  - **范围**：MainWindow.axaml 的压缩包内容区（ArchiveContentGrid：目录树 / 文件列表 DataGrid / 地址栏 / 3 个 Splitter / 预览面板宿主 / 拖拽添加覆层，~153 元素）——压缩包未打开时不可见，启动路径不需实例化。
  - **切割**：用 `git show HEAD:...MainWindow.axaml` + XDocument（`SetLineInfo`）取精确行号，搬走 **671..1158** 行（**勿用肉眼下标**：文件每改一次行号就漂移；PowerShell 5.1 读行号用 `([System.Xml.IXmlLineInfo]$x).LineNumber`，需 `Add-Type -AssemblyName System.Xml.Linq`）。视图根 Grid **即原 ArchiveContentGrid**（ColumnDefinitions="1*,5,2.5*,5,3*" / RowDefinitions="*,0,0" 与子元素坐标原样保留）→ 布局零变化。
  - **新文件**：Controls/ArchiveContentView.axaml（499 行，根节点 `x:DataType="vm:MainWindowViewModel"`）+ ArchiveContentView.axaml.cs（公开具名控件，属性名统一加 `Control` 后缀——**与 XAML 编译器为 x:Name 生成的字段同名会 CS0102**）+ ArchiveContentView.Events.cs（随迁 ColumnHeaderContextMenu_Opening + 4 个辅助方法、AddressBar_KeyDown）。
  - **宿主与触发**：MainWindow.axaml Row3 = 空态 Border（`BoolInvertConverter`）+ `<ContentControl x:Name="ArchiveContentHost" />`；`MainWindow.EnsureArchiveContent()` 在 `IsArchiveLoaded` 首次为 true 时创建（vm.PropertyChanged 钩子）；视图根 Grid 保留 `IsVisible="{Binding IsArchiveLoaded}"` → 与空态互斥。
  - **启动期恢复动作延后**：ApplyColumnStates / UpdateSortArrows / ApplySavedLayout / ApplyPreviewLayout 从构造期挪进 EnsureArchiveContent()（构造期只保留 `WindowStateManager.Load` 读盘 → `_pendingColumnStates`）。
  - **事件归属**：4 个 DataGrid 事件（SelectionChanged / DoubleTapped / KeyDown / Sorting）**留在 MainWindow**，由 EnsureArchiveContent() 手动订阅；列头右键菜单与地址栏回车依赖视图内部几何 → 随视图迁入。
  - **两个必踩的坑**：① 拆出后 `this.FindControl<DataGrid>("FileListGrid")` 取不到（namescope 变更）→ 拖拽接线抽成 `SetupFileListDragDrop()`，在内容区创建时调用；② 内容区未创建时 `CaptureColumnStates()` 必须**原样回写**启动时读到的快照，否则空列表会覆盖用户已保存的列宽/显隐（`WindowStateManager.Save` 把 null 归一化成空表）。
  - **测试**：新增 MainArchiveContentLazyLoadTests 3 条（默认不创建 / 加载后创建且只创建一次 / 视图含 FileListGrid+PreviewPanelHost+FolderTreeBorder+DragAddOverlay）。
  - **测量**（A/B 交错 8 轮 × 3 次，基线 = HEAD `4d2b6417` 的 worktree 发布）：**XamlSpan −68 ~ −108ms**（338.7→230.7 / 300.4→232.6 / 335.4→258.9ms）；末次 CtorSpan 419.5→323.9ms（−95.6ms）、WinSpan 860.8→795.5ms（−65.3ms）；InitDone 持平（收益全部来自内容区不再膨胀）。TOTAL 噪声大（1450–1900ms 波动）→ 以 XamlSpan 为准。
  - **验证**：Release 构建 0 警告 0 错误；UI 全量通过（verify-repo -Task test -Target ui-tests ok=true）；`dotnet format analyzers --verify-no-changes --severity warn` exit 0；`-Task check` 全过（版本 6 处 0.5.3 / 三语 1276 key / 4 项规则守卫）。
  - **后续**：阶段 3（菜单子项 ~170 元素）待做；**每阶段完成后停下由用户手动验证**（目录树 / 文件列表 / 列头菜单 / 排序 / 预览面板位置 / 拖拽添加覆层 / 分栏拖拽 / 列宽持久化）；计划 .omo/plans/已完成/startup-ui-lazy-loading.md（已归档）。
**2026-10-21** — 启动优化阶段 1：过滤栏延迟加载（XamlSpan −27ms）
  - **依据**：MainWindow.axaml 1393 行 / 485 元素，启动时**默认隐藏**的过滤栏（50 元素）与内容区（171 元素）合计 46% 白白膨胀；校准：预览面板延迟（297 元素）历史上整体启动 −9% ⇒ ≈0.4–0.5ms/元素。
  - **实现**：过滤栏抽出为 Controls/MainFilterBar.axaml + MainFilterBar.axaml.cs（搬入 4 个 picker 处理器与 WritePickerTrace）；NullableLongConverter 局部资源随之迁入；MainWindow.axaml Row2 改为 <ContentControl x:Name="FilterBarHost" />，由 MainWindow.EnsureFilterBar() 在 IsFilterBarVisible 首次为 true 时创建（参照 EnsurePreviewPanel 先例）；新文件根节点显式 x:CompileBindings="False"（Avalonia 12 默认编译绑定，抽出后必须显式声明）。
  - **测量**：Win.Xaml 段 **363.2 → 335.8ms（−27ms，8 轮中位）**；TOTAL 1653.7 → 1533.2ms（本机噪声较大，以 XamlSpan 为准）。
  - **测试**：新增 MainFilterBarLazyLoadTests 2 条（默认不创建 / 显示时创建且只创建一次）；UI 全量 **344 通过 / 3 跳过 / 0 失败**。
  - **后续**：内容区（171 元素，16 个 x:Name）与菜单子项（~170 元素）分阶段推进，**每阶段完成后停下由用户手动验证**；计划 .omo/plans/已完成/startup-ui-lazy-loading.md（已归档）。
**2026-10-21** — 修复菜单快捷键失效 + 新增常用快捷键（用户要求）
  - **根因（Avalonia 官方文档实证）**：MenuItem.InputGesture **只显示**快捷键文字、**不处理按键**（"Setting this property does not cause the input gesture to be handled by the menu item, it simply displays the gesture text in the menu"，Avalonia 12.1.2 Avalonia.Controls.xml）。项目此前**全仓无** KeyBindings/InputBindings → 菜单上标注的 5 个快捷键（Ctrl+O / Ctrl+N / Ctrl+W / Ctrl+E / F5）**一直是只显示不生效**。
  - **实现**：Views/MainWindow.axaml.cs 新增 RegisterKeyBindings(MainWindowViewModel vm) —— 命令实例直绑到 MainWindow.KeyBindings（Avalonia 12 的 API 名是 KeyBindings，11 版的 InputBindings 已移除；KeyBinding 非 Control，无 DataContext，故不能用 {Binding}）。headless 探针实证 KeyBindings **确实处理按键**（executed=1）。
  - **快捷键清单（15 个）**：Ctrl+O 打开 / Ctrl+N 新建 / Ctrl+W 关闭 / F5 刷新 / Ctrl+Shift+L 打开所在目录 / Ctrl+E 解压对话框 / Ctrl+Shift+E 原地解压 / Ctrl+Shift+T 解压到同名文件夹 / Ctrl+T 测试压缩包 / Ctrl+Shift+A 添加文件 / Ctrl+P 预览面板 / Ctrl+Shift+V 切换视图 / Ctrl+Shift+I 信息面板 / Ctrl+Shift+C 复制完整路径 / Ctrl+, 设置。菜单项同步补 InputGesture 文字（仅显示）。
  - **测试**：新增 MainWindowKeyBindingsTests 2 条（15 个手势全部登记且各挂真实命令 / 无重复登记）。
  - **约定入 AGENTS**：新增「规则 10.1：菜单快捷键的唯一事实源是 MainWindow.KeyBindings」，三步走（登记 → 菜单显示 → 更新测试期望）。
  - **顺带结论**：菜单**子项**延迟加载（startup 优化线）在快捷键迁到 KeyBindings 后**彻底无风险**（KeyBindings 属窗口，与子项创建时机无关）。
  - **验证**：UI 构建 0 警告 0 错误；UI 测试 339 通过 / 3 跳过 / 0 失败。
**2026-10-21** — 全项目按钮图标审计：字符图标全部替换为矢量资源
  - **审计范围**：src 下全部 .axaml，扫描 Button/ToggleButton 的 Content="字面量" 与 TextBlock 的符号字符。
  - **A 类（按钮用字符当图标，全部修正）**：Views/PreviewPanel.axaml 的 PPTX 翻页（◀/▶）与 PDF 翻页（◀/▶）共 4 个按钮 → 改 PathIcon + 既有矢量资源 IconChevronLeft / IconChevronRight（14×14，Foreground 显式设 ThemeTextPrimaryBrush，规则 4）。复查：全项目按钮内已无字符图标（0 命中）。
  - **B 类（保留）**：ProgressWindow 的统计 emoji（✅/⏭/❌/⚙）、MatchedPasswordDialog/ProgressWindow 的密码遮罩 ●●●、SettingsWindow 规则行的 → 分隔符、UiTestWindow 的测试窗图标 —— 均为**非按钮**场景；AGENTS 规则 4 明确「全局 TextBlock 样式故意不设 Foreground（避免 emoji 压成单色）」，即彩色 emoji 是刻意选择，本次不动（已列出供复核）。
  - **验证**：UI 构建 0 警告 0 错误；UI 测试 **340 通过 / 3 跳过 / 0 失败**。
**2026-10-21** — 设置页图标与本地化修正（用户反馈「规则编辑/删除按钮看不见图标」）
  - **根因**：规则列表与格式目录列表的编辑/删除按钮用的是 **字符图标**（U+270F 铅笔 / U+2715 叉），不是矢量资源 —— 在当前字体/主题下渲染不出来（其它用 PathIcon 的按钮正常）。
  - **修正**：4 个按钮全部改为 PathIcon + 既有矢量资源（IconEdit / IconDelete），Foreground 显式设 ThemeTextPrimaryBrush（规则 4：PathIcon 不继承父 Foreground）；尺寸 15×15，沿用 ToolbarIcon 类与原 ToolTip/Click/Tag 绑定。
  - **顺带修规则 13 违规**：压缩级别名称（存储/快速/正常/最大/跟随全局/全局±1/自定义/未知）原为**硬编码中文**（规则列表 LevelDisplay + 规则编辑对话框 LevelDisplayMap），现全部走三语 key Settings_AdaptiveRuleLevel_*（10 个 key × 3 语，key 集 1276 三语一致）；对话框的级别映射由 static 字典改为**按调用时解析**的方法（避免运行期切语言后显示旧文案）；自定义 下拉项用无占位符的 Settings_AdaptiveRuleLevel_CustomName，列表显示用带 {0} 的 Settings_AdaptiveRuleLevel_Custom。
  - **验证**：UI 构建 0 警告 0 错误；全量 Core **766/0 失败**、UI **340/0 失败**。
**2026-10-23** — 压缩加速执行链二轮复核：Deflate64 串行必失败 / MT 中文名编码 / 被占用文件硬失败
  - **Deflate64**：实测 `ZipCompressionMethod="deflate64"` + `MultiThreadedCompression=false` 必然抛 `InvalidFormatException: Invalid compression method: Deflate64`（SharpCompress ZipWriter 无 method 9 映射）。修复：`IsMultiThreadedEligible` 对 Deflate64 放行（即使 MT 关闭），`CompressGroupWithSevenZip` 新增 `mtOverride`，强制 `mt=1`；全部条目 Store 时回落串行但改用 `CompressionType.None` writer（无 Deflate64 数据）。
  - **文件名编码**：实测 MT 路径 7z 按系统 ANSI 写名（中文 Windows：GBK/bit0），默认 UTF-8 选项被忽略；混合包中 7z 条目 GBK 与 Store 条目 UTF-8 并存。修复：MT/加密 7z 压缩器统一 `CustomParameters["cu"]="on"`（UTF-8/bit11）；`FileNameEncoding="gbk"` 时 MT 回落串行（7z 无法可靠写 GBK）。
  - **不可读源文件**：实测 MT 遇到被独占的文件整次失败，而串行可通过 `ErrorResolver` 跳过。修复：MT 入口用 `ReadErrorHandler.FilterUnreadableFiles`（SharedReadStream + ErrorResolver）预检并上报 Skipped；镜像/Store 合并改用 `SharedReadStream.OpenRead`。
  - **性能**：`FormatCatalog.GetById/GetByExtension` 改用内置格式字典索引，避免自适应规则逐文件调用时 `GetAll()` 反复复制内置列表。
  - **追加路径（同日第二轮）**：加密 Add 曾硬编码 `Aes256 + Deflate` → 改为与 CompressAsync 同源 `MapZipEncryptionMethod` / `MapZipMethodToS7Z`；新文件被占用时按 `ErrorResolver` 跳过（`ReadErrorHandler.FilterUnreadableFiles`），不再让 `File.Copy` 整次失败。
  - **Deflate64 + 分卷**：UI 在 `StartCompress` 拦截并三语提示（`Compress_Deflate64Split_Unsupported`），避免落到必失败的串行 writer。
  - **单组 MT 混合进度**：`CompressAsync` / `AddToArchiveAsync` 的合并阶段改为与 N 组一致，把 `RewriteAsync` 固定百分比映射到 `[组阶段终点, 100]`。
  - **UI 动态提示**：`DynamicFormatOptionsPanel` 新增 `ZipAvailabilityHint`，加密 / 分卷 / 非 Deflate / GBK 时显示「自适应/多线程不生效」原因（三语 4 个 key），由 `CompressSettingsWindow` 注入上下文。
  - **健壮性**：`IsMultiThreadedEligible` 增加系统临时盘 ≥2× 输入预检；`CompressAsync` 检测重复相对路径时回落串行（避免 MT 镜像覆盖丢文件）。
  - **空密码缺陷**：加密压缩时密码/确认均为空（或密码库未选中）会继续压缩，实际写出**未加密** ZIP。`CompressSettingsViewModel.StartCompress` 现校验 `GetActivePassword()`，为空则弹三语 `Compress_PasswordRequired` 并阻止；`docs/manual-test-checklist.md` 同步把该项从「已知缺陷」改为必测验收项，并补入本轮压缩加速手工测试清单。
  - **测试**：新增 Deflate64 串行/全 Store、MT/加密中文名编码、MT/Add 不可读文件、加密 Add 方法、单组 MT 进度、重复相对路径等 10 条；Core **790/793（3 跳过）**、UI **403/406（3 跳过）** 全绿。
  - **未修待决定**：Deflate64 + 分卷直接走 Core API、单组 MT 条目状态 FIFO、ZIP32 头开销、自定义格式 ID 秒级冲突、临时盘不可指定（详见计划 2026-10-23 二轮节）。
**2026-10-23** — 压缩加速计划复核补漏：自定义魔数接线 + ZIP 面板联动 + MT 提示实时刷新 + CLI 自适应开关
  - **背景**：逐条核对 `adaptive-compress-ui-convergence` 完成度，发现 2 处计划内收尾遗漏（死字段、默认组数单测）与 4 处「标记完成但实际不生效」的缺口。
  - **自定义 MagicHex 接线（问题 #5）**：此前 `FormatDefinition.MagicHex` 只有 UI 读写、引擎从不消费，Phase 2 恢复输入框后成为「可见的骗人 UI」。现 `ZipEntryClassifier` 新增 `TryReadHead` / `MatchCustomFormatByMagic` / `HeadStartsWithMagic`（支持空格/中划线/冒号/`0x` 前缀，非法值按未命中）；`AdaptiveRuleMatcher.ResolveLevel` 在魔数阶段先匹配自定义格式魔数并查引用该 FormatId 的用户规则，未命中再走内置「已压缩」判定；读头只做一次（原路径会重复读）。
  - **ZIP 面板魔数联动**：`SmartDetectCheck` 随 `AdaptiveCompressionCheck` 整块显隐（规则 6），`AdaptiveSmartDetect` getter 在自适应关闭时恒 false；避免「勾了却没效果」。
  - **MT 提示实时刷新**：`NotifyAdaptiveProperties()` 补 `IsAdaptiveOverridesMtWarningVisible`；`AdaptiveOverrideRuleViewModel.IsMultiThreadedEnabled` 改 `[ObservableProperty]` 并通知 `ShowMtIneffectiveBadge`；MT 开关变更刷新全部规则行，新增规则带当前 MT 状态。
  - **CLI 生效**：`App.CliCompress` 3 处 `CompressRequest` 补 `AdaptiveCompression`/`AdaptiveSmartDetect`/`MultiThreadedCompression`——此前只传规则而开关默认 false，CLI 实际不应用规则。
  - **收尾**：删 `CompressSettingsViewModel._parallelCompressDegree` 死字段（并清理 `CompressSettingsDialogCopyTests` 的 Excluded 残留项）；补 `ResolveParallelCompressDegreeTests`（0/负数 → `clamp(ProcessorCount,4,16)`、显式 1..16、>16 钳制）。
  - **文案/注释**：三语帮助「两个开关」→「三个开关」；`RELEASE_NOTES.md` v0.5.3 补「移除并行压缩组数」「仅存储格式并入规则」；`ARCHITECTURE.md` ZIP 压缩加速节按 Phase 2 重写；清理 `ZipEngine.CompressGroup` 旧 3/4 参注释、`AdaptiveRuleMatcher` 摘要、`CompressService.ParallelCompressDegree` 注释、`SettingsWindowViewModel` 重复 summary、`AddCustomFormatDialog` 占位注释、`ZipEntryClassifierTests`/`ZipEngineTests` 旧概念命名。
  - **例外记录**：默认「图片类」规则仍含 `Bmp`（2026-10-21 拍板保留旧默认行为），与 SSOT「BMP 未压缩」判定不一致 → 不改默认输出，已在 `ZipEntryClassifier` 注释与本计划「已知边界」记录。
  - **验证**：Core/Avalonia 构建通过（仅 NuGet 网络警告）；Core **780 通过 / 3 跳过 / 0 失败**（总 783）、UI **403 通过 / 3 跳过 / 0 失败**（总 406）；新增用例见计划 2026-10-23 节。
**2026-10-21** — 压缩加速 Phase 2 追加：「仅存储格式」并入自适应规则 + 多线程生效提示
  - **背景**：MT 路径由 7z 原生整组单次调用、组内统一用全局级别（ZipEngine.CompressGroup.cs:1589-1592）→ 规则「指定压缩级别」在 MT 路径不生效；「仅存储」判定在 MT 分拣阶段即生效（storeGroup → copy-mode 原样写入）。且 MT 准入有条件（IsMultiThreadedEligible：未加密 / 未分卷 / 条目数 ≤65535 / 体积 <4GB / deflate·deflate64）→ 小目录、加密包、分卷等走串行路径时规则全部生效，故**不按开关禁用编辑**，改为提示 + 行内标记。
  - **引擎简化**：AdaptiveRuleMatcher.ResolveLevel 去掉 customStoreFormatIds 分支；ArchiveOptions/CompressRequest 移除 MultiThreadedStoreFormatIds；ZipEntryClassifier.IsCustomStoreFormat 删除；GUI/CLI 传参清理。
  - **UI 合并**：设置页「仅存储格式」卡片删除（IsStoreFormatSectionVisible / MultiThreadedStoreFormats / StoreFormatItemViewModel 一并移除）；AppSettings.MultiThreadedStoreFormatIds 保留为只读迁移字段（迁移后清空）。
  - **迁移**：AdaptiveOverridesDefaultsVersion 迁移两件事 —— 旧版默认规则集（未改过）→ 新 **6 类**默认规则集（图片/视频/音频/压缩包/**字体**/**文档**，后两类来自旧「仅存储格式」默认列表，默认行为不变）；旧「仅存储格式」列表中**用户额外添加**的 ID → 一条「仅存储格式（迁移）」Store 规则。
  - **提示**：规则卡片顶部多线程警示（多线程开启时显示）+ 行内「多线程下不生效」标记（级别 ≠ 仅存储 时）。
  - **文案修正**：三语帮助与 RELEASE_NOTES.md v0.5.3 的「自定义规则始终生效」过时表述 → 「Store 类始终生效；指定压缩级别类在多线程路径不生效，串行路径全部生效」。
  - **测试**：UI 新增 3 条（仅存储 ID 迁移为规则 / 默认规则集 6 类且不含未压缩格式 / 行内标记条件）；Core ZipEntryClassifierTests 改规则等价用例、ZipEngineTests C3 改 Store 规则用例。全量 Core **766/0 失败**、UI **340/0 失败**。
**2026-10-21** — 压缩加速 Phase 2（Task 9-11）：魔数检测 + 自适应规则引擎 + 恢复隐藏 UI
  - **三项前置拍板（用户）**：SSOT 统一到 ZipEntryClassifier；默认规则集与 SSOT 对齐后激活；魔数阈值取常量 64KB（不加设置项）。
  - **SSOT 重写**（Core/Utils/ZipEntryClassifier.cs）：IsCompressed(ext) / IsCompressedFormat(FileFormat) / IsCompressedByMagic(path) / IsCustomStoreFormat(...)；扩展名集合修正（svg/tar 移出——未压缩内容 Deflate 仍有收益）；CompressionCoefficients 退化为仅供压缩率预估。**（同日追加节已删除 `IsCustomStoreFormat` 与 `customStoreFormatIds`；2026-10-23 又补 `TryReadHead` / `MatchCustomFormatByMagic` 接自定义 MagicHex。）**
  - **魔数检测**：仅文件 ≥64KB（MagicDetectMinBytes）才读前 4KB → FileFormatDetector.Detect → 命中压缩格式集合则 Store；IO 异常（占用/权限/已删除）回落扩展名规则、不中断压缩。
  - **唯一决策入口**（AdaptiveRuleMatcher.ResolveLevel，新增 customStoreFormatIds）：用户规则 > 自定义仅存储 > SSOT 扩展名 > 魔数；ZipEntryClassifier.GetAdaptiveLevel 两个重载删除（4 个引擎调用点全改走新入口）。链路：ArchiveOptions/CompressRequest += AdaptiveOverrides/CustomFormats，CompressService 映射，GUI（CompressFlow.BuildRequest）与 CLI（App.CliCompress 3 处）均传参；引擎 4 条路径（MT 分拣 / MT 组内 7z / 串行写入 ReadFileWithRetry / AddToArchiveAsync）同口径。**（同日追加节把优先级改为「规则 > SSOT 扩展名 > 魔数」；2026-10-23 起 CLI 同时传三开关，规则在 CLI 才真正生效。）**
  - **默认规则集迁移**：AppSettings.AdaptiveOverridesDefaultsVersion；旧持久化的 4 条默认规则（用户未改过）整体替换为对齐版（svg/tar/wav/tga/hdr/exr 移出），用户自改规则集原样保留。
  - **恢复 UI（Task 11）**：设置页魔数检测/自适应规则/格式目录区块随 AdaptiveCompression 显示；ZIP 面板「魔数检测」复选框恢复可见且值贯通到 ArchiveOptions；格式目录魔数 hex 输入框 + [hex] 显示恢复；AdaptiveHelp_Markdown 三语新增「魔数检测」段，并修正「自适应+多线程同开时用户规则不生效」的过时提示（规则现已全路径生效）。**（2026-10-23 补：ZIP 面板魔数随自适应显隐、帮助改「三个开关」、MagicHex 真正接入引擎。）**
  - **测试**：Core 新增 AdaptiveCompressionClassificationTests（8 条：SSOT 边界/魔数命中·文本·阈值·读不到/规则优先·禁用·自定义仅存储·魔数开关）；UI 新增 AdaptiveSettingsUiTests（5 条：区块联动/魔数 hex/规则集迁移·保留）。当时全量 Core **766 通过 / 3 跳过 / 0 失败**、UI **337 通过 / 3 跳过 / 0 失败**（2026-10-23 复核：UI 406 总 / 403 过 / 3 跳过 / 0 失败）；既有 ZipEntryClassifierTests 改指新入口，ZipEngineTests 3 处改用生产同参调用。
  - **已知边界**：自适应与规则目前**仅 ZIP 路径**生效（7z/TAR.GZ 无逐条目级别接口；ZIP 加密子路径不降级）。
  - **未做**：Task 12 本机基准测试 UI（含 E4 播种标记）、Task 13 post-C 组数定标（噪声 27% 不足以定标）。`RELEASE_NOTES.md` v0.5.3 新增「压缩加速 / Compression Speed-ups」节（魔数检测 / 自定义规则生效 / 默认规则集调整，中英成对）。
**2026-10-20** — 启动优化：仅应用程序集 ReadyToRun（R2R）
  - **背景**：启动余量实测发现 `new MainWindow()` 构造体执行前 ~80ms JIT、`Win.Xaml` 含 `XamlIlPopulate` JIT；全量 R2R 实测 TOTAL **1470→820ms（−650ms）** 但发布体积 **+138MB**（188.6→326.6MB），不可接受。
  - **实现**：`MantisZip.UI.Avalonia.csproj` 新增 target `ExcludeNonAppAssembliesFromReadyToRun`（`BeforeTargets="_PrepareForReadyToRunCompilation"`），把 `@(ReferenceCopyLocalPaths)` 中除应用集外的程序集加入 `PublishReadyToRunExclude`。**关键坑**：ExcludeList 按**文件名**（`%(Filename)%(Extension)`）匹配，传 `%(FullPath)` 完全无效。
  - **体积**：FD 188.6→**192.9MB**、self-contained 265.3→**269.6MB**（均 **+4.3MB**）；`Avalonia.Base.dll` / `System.Private.CoreLib.dll` 保持 IL（268 个程序集被排除）。
  - **A/B（交错 n=10）**：TOTAL **1473.6→1352.2ms（−126.8ms，10/10 胜）**；`Win.Xaml` 332.6→283.6ms（−50.2ms，10/10 胜）；`Win.Visible` 持平；构造前 JIT 81.2→78.5ms（属 Avalonia `Window` 基类链，应用集 R2R 无法覆盖）。
  - **发布链路**：`.github/workflows/release.yml` 两个 publish 步骤均新增 `-p:PublishReadyToRun=true`；日常 `dotnet build` 不受影响；self-contained R2R 冒烟启动正常。
  - **回归**：`dotnet build` 0 警告 0 错误；UI 测试 335/332 通过。`RELEASE_NOTES.md` v0.5.3「性能 / Performance」已补「启动速度再优化（ReadyToRun）」中英条目（−0.1s / 安装包 +4MB）。

**2026-10-20** — 启动打点补充（App.axaml 加载 / 生命周期诊断 / 主窗构造前 JIT 归因）
  - `App.Initialize` 增加 `App.Initialize.Enter/Exit`：测得 **App.axaml 解析（主题字典 + 85KB AppIcons + Fluent/DataGrid 样式）≈77–81ms**。
  - `OnFrameworkInitializationCompleted` 增加 `Init.LifetimeDiag.Enter/Exit`：`LifetimeDiagnostics.Install`（含同步写 lifecycle.log）仅 **~4ms**，可排除。
  - 各 `new MainWindow()` 前增加 `Init.MainWindow.New`：测得 **构造体执行前 ≈80ms（JIT）**——`XamlIlPopulate` 在应用程序集内，为 R2R 提供直接证据。
  - 打点均为 `StartupTimer` 纯内存 mark（无 I/O），用于后续启动优化测量；常驻保留。

**2026-10-20** — AppSettings 序列化改用 STJ 源生成（source-gen）
  - **实现**：新增 `Models/AppSettingsJsonContext.cs`（`[JsonSourceGenerationOptions(WriteIndented = true)]` + `[JsonSerializable(typeof(AppSettings))]`）；`Load()`/`Save()` 改用 context 重载（顺带去掉 `Save()` 每次新建 `JsonSerializerOptions`）。零语义变化，旧 int 字典大小转换器继续生效（`[JsonConverter]` 特性被源生成器支持）。
  - **测试**：新增 `AppSettingsJsonContextTests` 4 条（嵌套集合/枚举往返、旧 int → `"256m"`、与反射路径输出逐字一致、未知字段忽略）；UI 全量 **335 总 / 332 过 / 3 跳过 / 0 失败**。
  - **A/B（交错 n=10，基线 = HEAD 独立 worktree Release 构建）**：`Init.Settings` 段中位 **1.7ms → 1.7ms**（无差异）；TOTAL 1420.1 → 1413.5ms（−6.6ms，噪声级）。**门控（≥15ms）未达**——本机 settings.json 体积小，反射元数据构建本就只占 ~1.7ms；立项引用的 60–77ms 混有 IO/环境因素，不能归因于元数据。
  - **决策**：按计划边界**保留改动**（零风险、为 `selfcontained-size-optimization` 的 Trim/AOT 铺路），**不宣称启动收益**；计划归档。**RELEASE_NOTES 不写入**（用户确认：内部实现变化、settings.json 格式不变、无可测量用户可见收益）。

**2026-10-20** — error-info-enhancement 归档（GUI 验收通过）
  - 用户完成 GUI 人工验收（红段 + 黄段场景），未发现问题；黄段按计划内「黄段验收方法」复现通过。
  - **验证证据**：Core 测试 747/744、Avalonia 331/328 全绿；硬编码扫描 `未能写入到` 0 命中；33 处 `ArchiveEntryStatus.Failed` 逐处核对 `FileTotalBytes`（唯一例外为整包级上报，设计如此）。
  - **行为决策**：黄段不自动钉住窗口（D4）保持现状。
  - **归档**：计划移入 `.omo/plans/已完成/error-info-enhancement.md`；PLAN.md 移除任务行；PROGRESS 历史设计方案索引新增一行。`进行中` 剩余 6 份。

**2026-10-20** — error-info-enhancement 黄段触发条件核查（无代码改动，验收记录补充）
  - **背景**：用户反馈 GUI 验收时只见到红段、未遇到黄段 → 代码核查「黄段何时出现」。
  - **结论**：`ProgressViewModel.CollectEntryOutcome` 仅收集 `Skipped` **且带 `EntryFailureReason`** 的条目进黄段。该组合只由**压缩侧**产生——① ZIP/7z 前置读权限预检 `ReadErrorHandler.FilterUnreadableFiles`（源文件被独占占用/权限不足）；② ZIP `ReadFileWithRetry`、TAR.GZ `TarWriteFileWithRetry` 写入中途读失败。且必须在「处理文件时出错」对话框选**跳过**（重试成功无摘要、中止走红段）。
  - **解压为何永远无黄段**：解压侧所有 `Skipped` 上报均不带原因（冲突跳过/过滤跳过属正常操作），真正失败走 `Failed` → 红段。属设计行为（D5），非缺陷。
  - **观感限制**：黄段不触发自动钉住（D4，只有红段会 📌）；用户决定保持现状，不改为「黄段也钉住」。
  - **记录**：计划 Task 9 验收清单第 9 项补充触发条件与复现步骤（PowerShell `FileShare.None` 独占锁定文件 → 压缩该目录 → 弹窗选跳过 → 预期黄段 + 原因分布 + tooltip 原文）。

**2026-10-20** — 进行中计划收尾核对（无代码改动，验收 + 归档 + 状态修正）
  - **zip-crc-validation → 已完成归档**：`-t:Rebuild` 全量重建后 UI 测试 **331 总 / 328 过 / 3 跳过 / 0 失败**（原计划"待复验"的 30 条 XAML 毒化失败确为增量构建问题）；用户用真实损坏样本手测「测试压缩包」+ 解压**通过**；代码 commit `85668486`，计划文档中"未提交/待复验"已过时并修正。
  - **settings-unwired-keys → 已完成归档**：10 项排查全部有结论（7 项接线修复、1 项文档修正、2 项经用户决策暂缓且方案/工时已记录），无遗留待实现代码。
  - **adaptive-compress-ui-convergence Phase 1 验收收尾**：逐项核对通过——`ZipMultiThreadCheck_IsCheckedChanged` 0 命中；`MultiThreadedCompression && AdaptiveCompression` 0 命中（三开关独立）；魔数检测（设置侧 `IsSmartDetectVisible=false` + ZIP 面板 `SmartDetectCheck IsVisible=False`）与自适应规则卡片（`IsUserRulesSectionVisible=false`）均隐藏；自定义格式 magic hex 隐藏且 `MagicHexDisplay=>""`；超 4GB 恢复勾选逻辑在位（`_mtCheckedBeforeLimit`）。状态改为「Phase 1 ✅ / Phase 2 待实施」，仅纯 2–4 物理核机 bench 待测。
  - **error-info-enhancement**：Task 10 勾选确认（文档 + commit `7799e56a` 已完成）；计划留「进行中」等待任务 9 GUI 人工验收。
  - **text-fallback-encoding-policy**：Phase 1 自动化验证已全绿（en-US culture pin），仅真机 en-US 人工验证待用户环境；Phase 2 待决策。
  - **同步**：PLAN.md 移除两份已完成计划行；PROGRESS 历史设计方案索引新增 2 行。

**2026-10-21** — 计划文档复核与拆分（纯 `.md`，无代码变更）
  - **图标主题三计划**：`icon-theme-infra.md`（工时 14-18h→16-20h；`ResolveIconThemeUri` 澄清「导入包不产生 URI」；缓存失效入口归计划 2）、`icon-theme-packs.md`（工时 20-26h；现状表重写、偏差 D-D 解析产物缓存、保留字 id `A`–`G` 拒绝、删当前包立即回退 A、`GetIconThemeProvider` 双来源、`RefreshIconTheme()` 两步缓存失效、新增 `Services/IconThemeBuilder.cs` 与 `Models/IconCatalog.cs` 去重、T2–T8/风险表更新）、`icon-theme-sets.md`（工时 22-32h；E 套彩色源决策门、D 套底块 `#40808080`、Lucide ISC + ~120 Feather 衍生 MIT 双声明、`sources/` vendored 离线、关于页改 `Dialogs/AboutWindow.axaml`、幂等 `git diff` 为空校验）。
  - **规格同步**：`docs/superpowers/specs/2026-10-15-icon-theme-system-design.md` 订正 Lucide 许可与规则编号（文件选择器 15→16，CoreLog 才是 15），新增 §13 复核订正（13.1 事实订正 4 项 / 13.2 决策 S1–S9）。
  - **`path-breadcrumb.md`**：评审修订并同步 PLAN.md。
  - **`compression-estimator.md` 拆分**（原 1299 行混三件事）：该计划文档保留压缩前预估（320 行，工时 4-5h→14-18h）、新建 `runtime-eta.md`（172 行，ETA 增强 5-7h）、自适应部分归档为 `.omo/plans/已完成/adaptive-compression-level.md`（v0.5.2，含订正后的引擎能力矩阵与遗留缺口）。
  - **事实订正**：删除 WPF 时代行号（`:2002/:1502/:1906`）与伪 API（`RuntimeEstimator`、`Dictionary<(ArchiveFormat,string),double>`、`TarGz` 枚举、`FileFormat.Dic`）；新增耗时模型（`CompressionSpeedModel`）与条目开销模型；采样加 64MB/200 文件硬预算；明确「学习型历史库 / 熵过滤 / 分卷建模」不做；本地化机制订正为构造函数内填 `LocalizedStrings`（该 VM 无 `UpdateLocalizedStrings()`、无 `CultureChanged`）；ETA 部分改为扩展既有 `ProgressSpeedTracker`（`SeedPrior` 融合），而非新建平行类。
  - **索引同步**：`docs/PLAN.md` 预估行重写 + 新增 ETA 行 + 执行顺序依赖链改指 `runtime-eta`；`docs/PROGRESS.md` 历史设计方案索引新增自适应归档行；`preview-magic-detection.md` 交叉引用改指归档文档。
  - **验证**：三份文档代码围栏均偶数；旧矛盾表述（`0/5`、`13 个文件`、旧行号）grep 零命中；引用代码行号逐个实测（`_rates:135`、`_sevenZipRates:197`、`GetRate:260`、`GetStoreRate:280`、`ClassifyByExtension:246`、`FormatCatalog:103/115/125`、`DataDir:232`、`UpdateClockFreezeState:1311`）。

**2026-10-20** — 大文件拆分阶段 3（完成）：`MainWindowViewModel.cs`（3201 行）→ 主干 1352 行 + 5 个 partial
  - **切分**（纯移动，零行为变化）：`MainWindowViewModel.Password.cs`（326 行，会话密码字段/`GetSessionPassword` 周边 + `UpdatePasswordStatus`/`EnterPasswordAsync`/`TryEnsureArchivePasswordAsync`）、`.Preview.cs`（463 行，`OpenEntryWithDefaultAppAsync`/`TryDeleteTempDir` + `ShowPreviewAsync`）、`.Navigation.cs`（495 行，导航历史/树过滤/`GoUp`/`PopulateEntries`/`FindNode`）、`.Extract.cs`（452 行，`ExtractArchive`/`ExtractSelected*`/`OpenExtractedFolderAsync` + `TestEntry`/`ExtractTo`/`SmartExtract`/`TestArchive`）、`.Compress.cs`（243 行，`NewArchive`/`DragInCompressAsync`/`ExecuteCompressFromSettings` + `AddFiles`/`AddFilesToArchiveAsync`/`DeleteFiles`）；主干保留字段/属性/本地化/`LoadArchiveAsync`/设置与杂项命令/`FilterMatchModeInfo` 类。
  - **完整性校验**：新旧非空行逐行排序比对，除 5 个 partial 类的闭合括号外**完全一致**（零内容丢失）。
  - **守卫测试适配**：`ExtractPreserveFullPathWiringTests`、`ExtractParallelDegreeWiringTests` 新增 `MainViewModelRelPaths` 数组并改为拼接全部 partial 扫描（否则解压族方法被移出主干后断言找不到）；新增 partial 时须同步数组。
  - **验证**：UI 构建 0 警告 0 错误；Avalonia 测试 **331 总 / 328 过 / 3 跳过 / 0 失败**。

**2026-10-20** — 大文件拆分阶段 2：`ZipEngine.cs`（4428 行）→ 主干 193 行 + 4 个 partial
  - **切分**（纯移动，零行为变化）：`ZipEngine.Open.cs`（238 行，`OpenArchiveWithEncodingFallback` + 编码探测 `ResolveFileNameEncoding`/`ZipHasUtf8Flag`/`LooksLikeValidCjk`）、`ZipEngine.Extract.cs`（1494 行，`ExtractAsync` 串行/并行 + `ExtractEntriesAsync` 串行/并行 + `MonotonicProgress`）、`ZipEngine.Compress.cs`（676 行，`CompressAsync` + `CleanupSplitFiles` + `MapCompressionLevelToS7Z`/`MapZipMethodToS7Z`）、`ZipEngine.CompressGroup.cs`（1923 行，`AddToArchiveAsync`/`DeleteEntriesAsync`/`ReadFileWithRetry`/`SplitCompressGroup`/多线程资格判定/`CompressGroupWithSevenZip`/`ResolveParallelCompressDegree`/CRC 校验辅助）；主干保留类声明/`CopyBufferSize`/`CanHandle`/`CanAdd`/`CanDelete`/`SupportsParallelExtract`/`ListEntriesAsync`/`TestArchiveAsync`。
  - **行数守恒**：4428 旧行 = 4524 新行 − 4×24 行 partial 头部，零内容丢失；`public class ZipEngine` 改 `public partial class ZipEngine`。
  - **并行解压锁竞争雷区**（曾有 25x 退化事故）原样搬动，未触碰内部逻辑。
  - **验证**：Core 构建 0 警告 0 错误、UI 构建 0 警告 0 错误；Core 测试 **747 总 / 744 过 / 3 跳过 / 0 失败**。

**2026-10-20** — 大文件拆分阶段 1：`App.axaml.cs`（2507 行）→ 主干 600 行 + 4 个 partial
  - **切分**（纯移动，零行为变化）：`App.Theming.cs`（263 行，Theme/Font/Compactness 的 Apply/Refresh）、`App.CliExtract.cs`（937 行，`ResolveCliPassword` → `RunCliDirectExtractBatchAsync` 解压族）、`App.CliInfra.cs`（286 行，`HandleShellCommand`/`IsDirectoryWritable`/`IsElevated`/`RestartAsAdmin`/`HandleElevationAsync`/`StartPipeServer`/`SendPathsThroughPipe`）、`App.CliCompress.cs`（565 行，`HandleCompress*` → `CompressWithProgress` → `FindCommonParent`/`IsDriveRoot`）；主干保留字段/`Initialize`/`OnFrameworkInitializationCompleted`/CLI 帮助与 `--test`/7z.dll 解析/DebugLog。
  - **行数守恒**：2507 旧行 = 2651 新行 − 4×36 行 partial 头部（using 块 + namespace + 类声明），零内容丢失。
  - **守卫测试适配**：`AppShutdownWiringTests` 新增 `AppRelPaths` 数组（主干 + 4 partial），测试 1/2/4 遍历全部文件（否则测试 4 的 `AppShutdown.Request(` ≥30 下限因只扫主干而失败），测试 3（状态位翻转点晚于 base 调用）仍锁主干；新增 partial 时须同步该数组。
  - **验证**：`dotnet build -c Release` 0 警告 0 错误；Avalonia 测试 **331 总 / 328 过 / 3 跳过 / 0 失败**。

**2026-10-20** — AGENTS.md 瘦身（800 → 305 行 / 62.4KB → 21.5KB，架构细节迁入 ARCHITECTURE.md）
  - **动因**：AGENTS.md 已达 **62,367 字节 = 64KB 工作区指令预算的 95%**（ARCHITECTURE.md 早已有「自 AGENTS.md 迁出（2026-10-18）」节，但当时只加新文未删原文，两边重复）；且最重要的规则 0–18 排在文件后半段，长文档存在注意力稀释 / lost-in-the-middle 风险。
  - **迁出**（→ `docs/ARCHITECTURE.md` 新增「实现细节补充（自 AGENTS.md 迁出，2026-10-20）」）：依赖流向、Engine pattern、进度上报契约、ZIP 压缩加速、ArchiveItem duality、ComputeDirectoryStats、ExtractPathResolver、SmartOpenPathResolver、MVVM + 派生属性集中通知、设置系统分类清单、预览子系统开发约定、CLI entry points 路由表、System icon helper、开发约束与历史踩坑（13 小节）、拖拽（drag-out / drag-in）、日志隐私脱敏、UI 样式与注释细节（ToggleIconBox 用法 / DataGrid·TreeView 行高示例 / AXAML 注释示例 / Shell 菜单项同步清单）、历史归档（迁移阶段状态表 + 已修复问题）。
  - **删除重复**：AGENTS 中与 ARCHITECTURE 已存在且更详细的并行解压 / 7z MT / 预览 / Shell 四段原文。
  - **规则区压缩**：规则 4/5/7/14/16/17 去掉示例与历史案例（示例移 ARCHITECTURE），**18 条规则全部保留、语义不变**。
  - **保留**：Project overview、Quick start（并入 Build output + 无 CI / COM 锁提示）、Architecture 速查（约 10 行）、Version bump checklist、规则 0–18、未来工作。
  - **验证**：AGENTS.md **305 行 / 21,461 字节（预算 32.7%）**；逐一核对 32 个关键标识符（ComputeDirectoryStats / ExtractPathResolver / SmartOpenPathResolver / LogRedactor / CommandFlags=8 / NamedPipeServerStream 等）均已存在于 ARCHITECTURE.md，无内容丢失；纯文档改动，无需构建。

**2026-10-20** — 版本号升级 v0.5.3（6 处同步）+ RELEASE_NOTES 新建 v0.5.3 章节
  - **6 处版本同步**（AGENTS「Version bump checklist」）：`AppConstants.Version`、`MantisZip.UI.Avalonia.csproj <Version>`、`installer.iss` 与 `installer-selfcontained.iss` 的 `#define MyAppVersion` 兜底值、`docs/PLAN.md` 与 `docs/PROGRESS.md` 当前版本，全部 `0.5.2` → `0.5.3`。`docs/PROGRESS.md` 的「发布日期」字段自 0.5.1 起一直为占位值（历次升级均未改动，不在 checklist 内），本次保持不动。
  - **RELEASE_NOTES.md**：文件顶部新建 `## v0.5.3` 章节（与既有版本同构：文件说明中英 / 更新内容），两节内容——「启动画面 / Splash Screen」（原生启动画面、图标与动态文案、Win11 圆角）、「性能 / Performance」（主题重复加载消除 ~100ms、AppSettings 进程级缓存，合并为一条带 ①② 的启动速度优化）；文件名全部换成 0.5.3。
  - **发布说明口径修正（按用户指正 + 新增 AGENTS 规则 18）**：初稿曾含「修复 / Fixes」节记录「splash 后主窗口被既有窗口遮挡」——该 bug 属 v0.5.3 同周期引入并修复，从未随 v0.5.2 发布，用户不可能感知到，**不属于版本间差异** → 整节删除，仅保留在 detail 与计划归档。规则 18 固化：计划完成时必须向用户确认 RELEASE_NOTES 更新范围；同周期内引入并修复的问题不进发布说明；性能类改动归入「性能 / Performance」按收益描述。

**2026-10-20** — Splash 修复：主窗口启动后被既有窗口糊住（前台激活时序）
  - **现象（用户报告）**：splash 消失后主窗留在 z-order 后层，被启动前最大化的其他应用完全遮挡；所有启动方式（双击 exe / CLI / 右键）均复现，splash 之前无此问题，任务栏可拉起。
  - **根因链**：Windows 把「进程启动后第一个可见窗口」的前台激活机会给了 splash，但 splash 是 `WS_EX_NOACTIVATE`（不抢键盘焦点的设计初衷）不接激活；splash 销毁时系统把前台回落给既有前台窗口；Avalonia `Window.Show()` 只显示不 `SetForegroundWindow`——主窗因此无前台。**探针取证**：启动后前台窗口仍是环境窗口（pid=36400），`MantisZip` 主窗 `isfg=False`、可见、未最小化，与假设完全吻合。
  - **修复（方案 A，用户选定）**：`NativeSplash.Hook` 的 `Opened` 钩子先 `EnsureForeground(window)` 再 `Hide()`——`GetForegroundWindow()` 不是自己时，`AttachThreadInput(前台线程, 自己, true)` 解锁前台转换权限 → `BringWindowToTop` + `SetForegroundWindow` → finally 解挂；`fg==hwnd` no-op，headless 无真实 hwnd 静默降级，失败不影响启动。`NativeMethods` +5 P/Invoke（GetForegroundWindow/GetWindowThreadProcessId/GetCurrentThreadId/AttachThreadInput/SetForegroundWindow/BringWindowToTop）。
  - **验证**：无参与 `--open <真实 zip>` 两场景探针 `isfg=True`（前台 hwnd 即 MantisZip 主窗）；headless 单测 `NativeSplashForegroundTests` 1 条（Hook 链路不抛异常）；Release 构建 0 错误。

**2026-10-20** — Splash 动态文案（单文件带文件名 / 多文件带数量）+ 超长名截断
  - **分发重构**（`Program.cs`）：`SplashTextKey` 改为 `SplashTextSpec` 纯函数返回 `(Key, Args)`（internal，InternalsVisibleTo 直测），`T()` 格式化统一收口在 `Main` 处——测试与语言解耦。按启动方式选择：`--open`/`--open-dispatch` 单文件带名；`--extract*` 四命令单文件带名、多文件带数量；`--compress-quick` 多文件带数量、单文件静态（用户拍板不带名）；`--compress`/`--compress-separate`/`--compress-combined` 保持静态「正在收集文件」（IPC 收集期总数未知）；路径过滤与 CLI 路由同逻辑（`File.Exists`），无效路径回退静态 key。
  - **三语 +4 key**（文件头插入，`Status_Starting` 之后）：`Status_OpeningArchiveFmt` / `Status_ExtractingFmt` / `Status_ExtractingBatchFmt` / `Status_CompressingBatchFmt`；手工三语校验 1267/1267/1267 key 全集一致；`SplashTextSpecTests` 19 条全过（含 nonexistent 路径回退 / 全 --extract* 命令分支 / 数量插值 int 型 args[0]），全量 327 总 / 321 过 / 3 跳过 / 3 失败（3 失败同前 = 预存 corpus 缺失，新增失败 0）。
  - **`DT_END_ELLIPSIS`**（`NativeSplash.cs`）：量宽/绘制两处 `DrawText` fmt 都加（0x8000），draw rc.Right 收束到允许文本宽（居中内容右界）——超长文件名截淡出「…」不溢出 360dp 窗口。
  - **图标时序修复并入本笔提交**（上轮仅工作区改动未 commit）：`ExtractIconEx` 从运行中 exe 提取 `<ApplicationIcon>` 的调用点前移至 `CreateWindowEx(WS_VISIBLE)` **之前**——首帧 `WM_PAINT` 随 `UpdateWindow` 同步发出、之后无重绘机会，后置提取永远拿到纯文本首帧；附带 `SendSplashLog` 诊断埋点。
  - **冒烟**：`--open <真实 zip>` 与 `--extract-here <真实 zip>` 两场景探针（`MantisZipNativeSplash` 全枚举）各采得 4/3 个 ~250ms 样本 splash 可见后消失，进程全周期存活；`--extract-here` 实际解压落地成功。动态文案实际渲染内容待 GUI 人工验收（与 splash 视觉清单合并）。

**2026-10-20** — 修复并行解压进度窗口「第一批次进度条恒为 0」（预测试单通道行占用批次索引 0）
  - **症状**：多线程解压（ZIP ≥1GiB + 智能并行 + 大包预测试开启）时，进度窗口详细面板第一行**没有批次底纹进度条、没有批次序号、没有 `N% (x/y)`**，看起来像「第一批次始终 0%」；其余行序号从 **2** 起
  - **根因（UI 侧，非引擎）**：解压前 `ParallelDegreeResolver.ResolveAsync` 发出一条无 `BatchIndex`/`EntryKey` 的状态上报（占位文案 `STATUS_TESTING_PARALLEL_DEGREE`），`ProgressViewModel.SetProgress` 走 `UpsertSingleChannelRow` 在集合**索引 0** 合成一条 `IsParallel=false` 的单通道行；随后真正的并行上报带 `BatchIndex=0`，`UpsertParallelBatch` 直接 `_parallelBatchItems[0]` → batch 0 写进这条单通道行。`ParallelBatchProgressItem.IsParallel` 是 `init` 只读，而 `ProgressWindow.axaml` 的批次底纹矩形（右区 `BatchRatio`）、序号 `Index`、`PctDetailText` 全部绑 `IsVisible="{Binding IsParallel}"` → 三者永久隐藏；补洞创建又使后续行序号变为 2..N
  - **修复**：`UpsertParallelBatch` 入口先调新增的 `RemoveSingleChannelRows()`（倒序移除 `IsParallel=false` 行），再按 `BatchIndex` 补洞建行 → 批次索引与行索引严格对齐（序号 1..N）。`UpsertSingleChannelRow` 仅在「集合内无任何并行行」时创建单行，故清空幂等、不会打乱已建批次行；纯串行流程（无 `BatchIndex` 上报）不受影响
  - **同源覆盖**：并行压缩的 `FileScanner` 收集阶段同样先发非批次上报 → 首次 N 组并行 batch 0 落在单通道行，本次一并修复
  - **测试**：新增 `ProgressViewModelTests.SetProgress_PreTestSingleRow_ThenParallel_BatchZeroGetsParallelRow`（预测试上报 → batch 1 → batch 0；断言集合 2 行全为并行行、`Index` 1/2、`rows[0].Percent=25`、`PctDetailText="25%"`）；`ProgressViewModelTests` 单类 75 通过；Avalonia 全量 **306 通过 / 3 跳过 / 0 失败**；`dotnet build src\MantisZip.UI.Avalonia` **0 警告 0 错误**
  - **引擎侧复核（无改动）**：2026-10-14 `03ea955` 的修复（`BatchProcessedBytes += entryProcessed`）已在 HEAD；用 SharpCompress 0.50.4 探针实测 `entry.WriteToAsync` 对 96MB 条目每 4MB 回调一次、`BytesTransferred` 递增，确认 `entryProcessed` 会正常推进
  - **GUI 人工验收待做**：≥1GiB ZIP 并行解压，详细面板第 1 行应有底纹进度条 + 序号 1 + 百分比（不再从 2 起）

**2026-10-20** — Splash 样式升级：图标左 + 文字右 + Win11 圆角（commit `1c4e214`，用户确认方案）
  - `Paint` 重排：`DT_CALCRECT` 先量文本宽 →（图标 32dp + 间隔 16dp + 文本宽）整体水平/垂直居中，图标 `DrawIconEx` 左置、文字 `DT_LEFT|DT_VCENTER` 右置，缺图标时布局自动退化为纯文本
  - 图标零资产工作：`ExtractIconExW` 直接提取运行中 exe 的 `<ApplicationIcon>` 内嵌资源为 HICON，ThreadProc 一次性缓存 / `DestroyIcon` 释放
  - Win11 圆角：`DwmSetWindowAttribute(DWMWA_WINDOW_CORNER_PREFERENCE=33, DWMWCP_ROUND=2)`；Win10 无此属性静默回退直角
  - 字号 22dp→18dp 适配横向布局；冒烟通过（splash 出现、进程稳定）

**2026-10-20** — 原生 Win32 启动 Splash 实施完成（`startup-native-splash.md` 归档，commit `c5fd2df`）
  - **新增** `Services/NativeSplash.cs`：独立后台线程（`IsBackground = true` 保进程可退出）+ 全独立消息泵（`GetMessage` 阻塞泵、0 CPU 待机）+ GDI 文本绘制（灰度配色规避 BGR 序歧义、Microsoft YaHei UI 22dp、DPI 缩放）+ `MinShowMs=300` 最短显示防闪烁（等待在 splash 泵线程，不阻塞 UI）+ `OperatingSystem.IsWindows()` 跨平台护栏 + 全 try-catch 静默降级；WS_EX_TOOLWINDOW/TOPMOST/NOACTIVATE——不抢焦点、不进任务栏。
  - **服务**（`Program.Main`）：非 UI 命令秒退（`--install-shell`/`--uninstall-shell`/`--install-assoc`/`--uninstall-assoc`/`--help`/`-h`/`--test`）不显示；其 余（无参 + 全 CLI 慢路径）显示——文案按 `AppSettings.Language` 重载 `LocalizationManager` + 启动方式映射 key（`Status_Starting` 新增三语「正在启动…」/深色据 `Theme`）。
  - **接线**（`App.axaml.cs`）：8 类终端窗口统一 `NativeSplash.Hook(window)` → `Opened` 时 `Hide()`（无参/`--open`/`--open-dispatch` open+fallback/default 三分支/`--extract` ExtractSettingsWindow/`ProgressWindow` ×3/`--compress` CompressSettingsWindow/`Progress_Batch_Title`/`CompressProgress`）；`CollectingWindow` 保留为降级兜底（无删除）。
  - **P/Invoke 增量**（`Services/NativeMethods.cs`）：PostMessageW/GetMessage/PostQuitMessage/GetClientRect/FillRect/SetProcessDpiAwarenessContext/GetDpiForSystem/SetTextColor/CreateFontW + 若干常量；`WNDCLASSEX` 两 string 字段改 `nint` 并删 `CharSet.Unicode`（见教训）。
  - **调试踩坑实录**（对后续任何 Win32 窗口类实现都适用）：① `RegisterClassEx` 默认解析为 ANSI 版 → 用 Unicode 名称查找失败 `1407 ERROR_CANNOT_FIND_WND_CLASS`；② 给 `WNDCLASSEX` struct 加 `CharSet.Unicode` + `GetClassInfoEx`（string 字段 ref-marshaling 指针被 native 填写后 CLR 以垃圾指针释放）→ **`ntdll 0xC0000374 HEAP_CORRUPTION` 静默退进程（无 debug.log 无 lifecycle，靠 Windows Application Error 事件 1026 定位）**；③ **终版方案**：类名 `Marshal.StringToHGlobalUni` → nint 指针传入 `WNDCLASSEX.lpszClassName` / `CreateWindowEx.lpClassName`（创建后即可 Free），彻底绕开壳 marshaling 不确定性——**一次通过且稳定**。
  - **冒烟实测**：splash 窗口 `MantisZipNativeSplash` 全枚举可见（~196ms 出现）；无参冷启动 splash → 主窗 Opened → splash ~1.2s 自动消失；`--test` 路径确认无 splash（skip 生效）；进程 4s 存活 + debug.log 无 ERROR 行。
  - **文档同步**：计划归档；GUI 手动验收清单（焦点/任务栏/DPI/CLI `--compress`/`--open` 全链路/语言切换）已列出待人工。

**2026-10-20** — 修复「未打开压缩包时拖入文件/目录 → 点压缩无反应」+ RELEASE_NOTES 0.5.2 补录
  - **拖入压缩修复（用户确认的方案 A 最小改动）**：`MainWindow.axaml.cs` `OnWindowDrop` 分支 3b（未打开压缩包 + 拖入非压缩包）只 `new CompressSettingsWindow(paths) → ShowDialog` 即返回、**无任何执行代码**（`2026-08-19 285b586` 引入即如此；对话框内 `StartCompress` 的契约是「Plan 就绪 → CloseAction(true) 关窗」，执行由调用方负责）。修复：`MainWindowViewModel` 新增公开 `DragInCompressAsync(IReadOnlyList<string> droppedPaths)`——复用 `ShowCompressSettingsDialog` 回调与 `ExecuteCompressFromSettings` 私有链路（选项拷贝回传 + `AdoptPlan` → `CompressFlow.BuildRequest` → `RunWithProgress` + 冲突/错误弹窗 + 密码库保存），与 `NewArchive`「新建压缩包」完全同链；分支 3b 改 `await vm.DragInCompressAsync(paths)`。新增回归测试 `DragInCompressWiringTests` 2 条（确认 → 桩 `RunWithProgress` 被调 + `PendingCompressRequest` 非空；取消 → 不执行）。构建 0 错误；`--filter ~DragInCompress` 2 通过；Avalonia 全量 308 总 / 305 过 / 3 跳过 / 3 失败（预存语料缺口）。GUI 人工验收待做：拖文件/拖目录实证压缩包落盘
  - **RELEASE_NOTES.md 0.5.2 补录**（`v0.5.1..HEAD` 比对漏记内容，用户拍板六组）：① 新增「自适应压缩体系」一步（压缩对话框与设置「加速」选项卡、**多线程压缩**与**自适应压缩**两独立开关、仅存储格式列表可维护）+ 改写「ZIP N 组并行压缩」组数句为**自动按 CPU 核数决策（clamp 4–16，无需手动设置）**（依 `adaptive-compress-ui-convergence.md` Phase 1 文案；该体系从未进过任何 release changelog，为本版最大遗漏）；② 压缩/解压出错信息本地化与分层（含状态行两处卡「正在准备…」修复）；③ 损坏 7z/RAR 误判加密修复；④ 文件关联失效修复系列（RegistryHost/UserChoice/DefaultIcon/自愈/SHChangeNotify/RunOnce）；⑤ CLI 退出路径收口 `AppShutdown`；⑥ 拖入压缩无反应修复（本次）。alpha 分支的 10-19 两条启动优化（ApplyTheme 缓存 / AppSettings 进程级缓存）按拍板**不写入**。小项（i18n 补齐/图标刷新/CoreLog 脱敏等）不写。**自适应条目文案基于 Phase 1 计划、待用户对照另一台机器实际实现核对**

**2026-10-19** — 启动优化三期完成：AppSettings 进程级缓存（`startup-appsettings-cache.md` 归档）
  - **实现**（`Models/AppSettings.cs:271+`，commit `a96db21`）：`Load()`/`Save()` 静态缓存（lock + `_cached`，72 处调用点零改造）——cache 每进程只读盘一次；`Save()` 落盘成功后把被保存实例写回缓存（外部可见值与内存一致）；损坏文件异常分支不缓存（下次重试）、文件不存在缓存默认值、Save 失败不动缓存；`ResetCacheForTests()` internal 测试钩子（沿 `StartupTimer.ResetForTest` 的 InternalsVisibleTo 惯例）。
  - **TDD**：新增 `AppSettingsCacheTests` 2 条（Load 同实例 / Reset 后新实例+镜像值）先败后成；全量 `-c Release` **308 总 / 301 过 / 3 跳过 / 4 失败**（4 失败全部为预存 corpus 语料缺失的 `WholeArchiveErrorLocalizerTests`，**新增失败 = 0**）；`--test` 冒烟无 ERROR。
  - **A/B 实测（安静环境）**：TOTAL 1396.6→1387.8ms（−8.8ms）、ThemeSpan 72.6→72.6ms 险同、Init.Settings 1.5→1.5ms——**启动端收益虽小但极稳定**（两轮 n=5 中位差 <1ms 波动）；主要价值在**运行期交互**：72 处调用点重开窗口/打开对话框从每次 2-16ms 读盘+反序列化 → 0，未来新增调用点零成本。
  - **门控如实记录**：两项立项门控均未达——ThemeSpan<10ms **立项时即逻辑不可达**（ApplyTheme 内 Load 是全进程首调，缓存必须先付一次冷读，设计错误已记入归档计划）；TOTAL≥50ms 差值实测 −8.8ms（暖态 Load 基数比预想小）。首次测量被 UnrealEditor/Baidu/EpicGamesLauncher 重负载污染（TOTAL 出现 4-25s 样本作废），用户关闭后干净重测取数。
  - **文档同步**：计划 `.omo/plans/已完成/` 归档；行为变化（外部编辑 settings.json 不再有运行期热拾取）已在计划「行为变化说明」登记；STJ source-gen（可压 ApplyTheme 内首调 73ms）保留为后续评估候选。

**2026-10-19** — 启动优化三期立项：AppSettings 进程级缓存（`startup-appsettings-cache.md`）
  - **立项依据**（二期定罪直接产出，用户授权继续）：`AppSettings.Load()`（`Models/AppSettings.cs:271-305`）无缓存，72 个调用点（20+ 文件）每次全量读盘 + STJ 反序列化——冷启动首调 ~60-77ms（STJ 反射元数据 + 磁盘 IO）、暖调 2-16ms/次，启动路径至少 4 次串行调用；且每次运行再触碰的调用点（如重开设置窗）也重复支付。即二期 ThemeSpan 余量 76.8ms 的归属。
  - **方案**：`Load()`/`Save()` 静态缓存（lock + `_cached`，冷 60-77ms 只付一次、暖调用归零）+ `Save()` 落盘成功后把被保存实例写回缓存（零调用点改造，72 处全走同一静态方法）+ `ResetCacheForTests()` internal 测试钩子（沿 `StartupTimer.ResetForTest` 的 InternalsVisibleTo 惯例）。
  - **边界/行为变化如实登记**：损坏文件异常分支不缓存（下次重试）、文件不存在时缓存默认值、Save 失败不动缓存；外部编辑器改 settings.json 不再有运行期热拾取（旧行为也仅在再次 Load 时读取，未受支持场景，接受）。
  - **范围豁免**：STJ source-gen（可压首调冷成本但 AppSettings 387 行 + `LegacyIntToSizeStringConverter` 迁移风险高，另行评估）、后台预加载线程、FileSystemWatcher 热更均明确不做；Save→缓存同步语义不写单测（`SettingsFile` static readonly 不可沙箱注入，测试写真实用户文件违禁——测试侧零 `Save()` 调用已核实），改由 GUI 验收覆盖（沿用二期 Task 3 TDD 例外先例）。
  - **门控**：A/B 后 ThemeSpan < 10ms（ApplyTheme 内 Load 走缓存命中）；TOTAL 预期 −10~40ms 只记录不作门控。

**2026-10-19** — 启动优化二期完成（`startup-theme-dedup-trace.md` 归档）
  - **ApplyTheme 双重加载修复**（`App.axaml.cs`，commit `b7ec7b7`）：新增 `_loadedThemeUri`（初值 = App.axaml 静态合并的 LightThemeUri**契约**：改默认主题/字典顺序需同步）与 `_cachedIconProvider`（85KB AppIcons 图标字典跨主题复用）；同主题直接跳过 Clear+重解析、换肤改为**先 Load 新字典成功再替换**（顺带修复旧实现 `Clear()` 先于 `Load`、失败即清空整树的缺陷）。临时 marks 实测 skip 路径仅 0.3ms（Uri 相等判断 0.0ms），`--test`/GUI 冒烟无 ERROR。
  - **ThemeSpan 指标**（`tools/measure-startup.ps1`，commit `f08d414`）：新增 `ThemeSpan` = `cum(Init.Theme) − cum(Init.EncodingOle)`（round 行 + 聚合中位数行）。
  - **A/B 实测与黑盒定性**：交错 ×5 中位 ThemeSpan baseline 89.8ms → fixed 76.8ms（−13ms，XAML 重载的真实成本，远小于立项估算 ~100ms）；TOTAL 差 +43ms 属环境噪声。prewarm/X.Theme 四 mark 实验定性：段内余量 = `AppSettings.Load()` 反复全量读盘 + STJ 反序列化（冷 ~60-77ms/次、暖 ~2-16ms/次），singleton 化为后续立项候选。
  - **trace 定罪**（dotnet-trace 10.0，`--profile dotnet-sampled-thread-time,dotnet-common` ×3 共识样本，计划内 `cpu-sampling` profile 不存在已作修正记录）：**R2R 门控不命中**（无单函数 ≥1% 的 JIT 顶层热点，不立项三期）；挑战热点为 `MainWindow.!XamlIlPopulate` 家族（预生成装配，Win.Xaml ~340ms wall 段）与 `App.OnFrameworkInitializationCompleted`（~137ms，编排层）；`Avalonia.InitDone` 属框架铁板（splash 覆盖域）；`Kernel32.WriteFile`（日志/trace 写盘 ~0.6%）为次要新发现。
  - **文档同步**：`startup-preview-defer.md` 待定后续候选表回填三期定罪结论（InitDone=铁板/Win.Visible=低-中/Init.Theme=高可优化性归 AppSettings.Load）；计划 `.omo/plans/已完成/` 归档。

**2026-10-19** — 启动优化二期计划立项（`startup-theme-dedup-trace.md`）
  - **背景结论**：前置 `startup-preview-defer`（已完成，首帧 −207ms）交付后剩余黑盒段定罪推进——①`Init.Theme` 116ms 从黑盒转为**确定有肉**：通读代码发现 `ApplyTheme`（`App.axaml.cs:516-550`）双重加载——`App.axaml:10-12` 已静态合并 ThemeLight(13KB)+AppIcons(85KB)，ApplyTheme 又无条件 Clear 后运行时重新解析两份字典（亮色用户两份各解析两遍、暗色用户额外浪费一份 Light、System 模式系统联动同样重解析）；顺带核实现有实现 `Clear()` 先于 `Load`，Load 失败会清空字典（新方案「先 Load 成功再替换」捎带修复）。②WebView2 已排除：`NativeWebView` 不在 XAML 声明、惰性创建（`EnsureWebViewForHtml`）且 PreviewPanel 本身首帧后 0.5s 才建，启动关键路径零触碰。
  - **方案（用户确认 A+B）**：方案一 ApplyTheme 同主题跳过（`_loadedThemeUri` 初值=LightThemeUri 契约）+ 换肤单 Load + 图标字典缓存复用（`_cachedIconProvider`，`MergedDictionaries[1]` 取法），预期 `Init.Theme` 116ms→个位数 ms、合计 −100ms 量级；方案二 `dotnet-trace` launch 模式 3 次采样定罪 `Avalonia.InitDone` 597ms / `Win.Visible` 316ms 内部构成（JIT/XAML/布局/铁板四分类），R2R 门控预先锁定（JIT 相关 ≥300ms → 登记三期 R2R 试点条目）。任务级 Task 1–6 已写入计划文档；`measure-startup.ps1` 现行聚合约缺 `Init.Theme` 指标，Task 2 补 `ThemeSpan`。
  - **顺序衔接**：与 `large-file-split` 计划任一先行均可行，两序衔接注记已写入计划文档（本计划先行时行号锚点有效，拆分先行时按 `App.Theming.cs` 方法名定位）。
  - **计划库同步**：新建 `.omo/plans/未开始/startup-theme-dedup-trace.md`（设计+任务 2.5-3.5h）；PLAN.md P2 区登记（与 splash 相邻）。

**2026-10-19** — 大文件 partial 拆分计划立项（core + avalonia 第一梯队 3 文件）
  - **large-file-split.md 新建**（`.omo/plans/未开始/`）：`ZipEngine.cs` 4422 行 / `MainWindowViewModel.cs` 3185 行 / `App.axaml.cs` 2455 行多职责堆叠。形态 A（partial class 分文件，与 `ShellIntegration.*` 惯例一致）纯移动零行为变化：App → 主干 + `App.Theming`/`CliExtract`/`CliCompress`/`CliInfra`，ZipEngine → 主干 + `Open`/`Extract`/`Compress`/`CompressGroup`，MainWindowViewModel → 主干 + `Password`/`Preview`/`Navigation`/`Extract`/`Compress`。设计中已获用户三节批准；不抽服务类（YAGNI）。排除：`PreviewViewModel`（3752 行，等预览 WebView 重构）、第二梯队（SettingsWindowViewModel/ProgressViewModel/MainWindow.axaml.cs）、`SevenZipEngine`/`ContextMenuHandler`。行数统计方法修正：`Measure-Object -Line` 忽略空行少算 ~10%，以 `[IO.File]::ReadAllLines().Count` 为准。
  - **交叉影响核验**（会话讨论）：startup-preview-defer「待定后续候选」`Init.Theme`（116ms，ApplyTheme 黑盒）若后续立项将落在拆分后的 `App.Theming.cs`——顺序建议先拆分后 trace，避免 diff 混叠；splash 计划衔接契约「代码重叠仅 App.axaml.cs 少量行」在拆分后需按新布局解读（打点插点全在主干 `OnFrameworkInitializationCompleted` 内，`Program.cs` flush 兜底不受影响，trace 格式与 measure-startup.ps1 兼容）；启动速度预期中性（partial 编译期合并、IL 与调用图不变，唯一理论风险字段初始化顺序已被「字段留主干」纪律覆盖）。
  - **PLAN.md 同步**：P2 区首行登记 + 最后更新日期 2026-10-19。

**2026-10-19** — 图标主题系统①计划修订（普查复核）+ `PLAN.md` 说明字段瘦身（计划文档维护）
  - **icon-theme-infra.md 修订**：§3 现状核实按 2026-10-19 全仓 grep 重测——`PathIcon` 总量 182→**215**（补普查遗漏的 `UiTestWindow` 26 处；ProgressWindow 6→11、SettingsWindow 5→7 等逐文件校正）；`GeometryResourceConverter` 真用 5→6 处（补 `ProgressWindow.axaml:888`）+ 声明清单 2→6 处（补 ResultTreeView:8/QuickPathControl:9/ExtractSettingsWindow:17/ProgressWindow:29，漏删即编译错）；`BoolToIconConverter` 确认已零引用，T5 由「新增 BoolToIconKeyConverter」改为直接删除；补 2 处 VM 直接绑定（`MainWindow.axaml:640/1344`）与 ProgressWindow C# 站点最新锚点（238/415/564/723-752/838-849/885/891，含 `Content: PathIcon` 模式匹配与 `FindControl<PathIcon>` 类型联动）；xmlns:controls 缺失清单 10→11（补 IconTestWindow）。
  - **方案对齐**：`IconView` Foreground 回退由 `ThemeTextPrimaryBrush` 改为 **`TextControlForeground`**（实测与 Fluent PathIcon ControlTheme 默认同 key；`ThemeLight/Dark` 中两者同源色）；核实 `IconElementThemeWidth/Height` 在 Avalonia 12.1.2 Fluent `BaseResources`（20/20）存在；全部 215 处 `PathIcon` 显式带 `Width`（原「27 处依赖默认尺寸」表述作废）；4.4 补删旧常量 `IconResourcesUri`；选中态 3 个选择器逐条并列 Style（不依赖逗号分组）；预估工时 12-16h → 14-18h。
  - **PLAN.md 同步**：P2 图标主题①行（215 处 / 14-18h / 修订普查注记）。
  - **PLAN.md 说明字段瘦身**：16+ 行「说明」由详细实施记录精简为 1-3 句功能简介 + 状态标记（重灾：progress-window-status-line / error-info-enhancement / startup-native-splash / settings-unwired-keys / file-assoc-persistence-fix / embedded-file-picker；轻量：new-format-support / zip-crc-validation / preview-quick-modes / preview-extended-formats / floating-preview-panel / cli-extract-open-folder 等）；实现细节统一指向各计划文档，表格 6 列完整性已验证。

**2026-10-18** — 压缩加速计划双机复测改判：改动 B「取消」→「暂缓」+ 新增 Task 12 本机基准测试（计划类）
  - **双机复测对照（20 逻辑核机 + 8 逻辑核机 i7-3770 4C/8T，报告 `.buildout\bench-retest-8lp-*.txt|json`）**：deg=2 性能陷阱与「仅多线程」压缩率优势（text +15% / mixed +2.1%）**双机复现**；但「默认组数下仅多线程更快」在 8 逻辑核机**方向反转**（text B 2.66s vs D 1.87s 慢 42%、mixed B 3.90s vs A 2.85s 慢 37%），2026-10-16 用户原始观察在弱 CPU 上复现 → **改动 B 同日由「取消」改判「暂缓」**：Phase 1 维持三开关独立（无门控代码），评审 A1/A2/A3/C3/C4 关闭理由改为「Phase 1 无门控」，最终策略待 Phase 2
  - **计划修订**：新增 **Task 12 本机基准测试**（~5MB 语料 <20s、串行/MT 比值持久化 `MultiThreadedBenchRatio`、比值 <0.95 播种为默认不勾选）+ 三语 key（`Compress_MT_BenefitHint` 等 6 个）与 MT 静态科普提示「收益与 CPU 配置相关：多核高配置提升明显；核心数较少时收益有限，甚至可能变慢。」；Phase 2 工时 **3-4h → 5-7h**；拍板记录整节按双机数据重写、修订记录标题标注「2026-10-18 评审 + 同日双机复测修订」
  - 同步 `docs/PLAN.md` 第 24 行并**精简说明列**（原 3000+ 字详细拍板记录 → 两句要点，详细内容留在计划「拍板记录」「修订记录」）；**未改动任何代码**（Phase 1 实施尚未开始）

**2026-10-18** — DSH 维护插件落地 + AGENTS.md 瘦身 + zh-TW 重复 key 清理（工具/文档类）
  - **i18n 修复**：`strings.zh-TW.json` 删除重复定义的 `Extract_ParallelDegree`（`平行解压執行緒數…` 被后一条 `並行解壓執行緒數…` 覆盖，属死条目、用户可见文案不变）。现有 `AboutWindowTests.AllThreeLanguages_HaveSameKeySet` 对重复 key **无效**——JSON 解析会折叠同名 key，两份文件 key 集合仍相等；该问题由新插件的 `mantiszip_i18n` 首次运行发现，修复后三语一致（1262 key）
  - **AGENTS.md 瘦身**：70,016 → 59,092 字节，解决工作区指令 65,536 预算截断（此前规则 15/16/17 尾部在新会话里读不到）。并行解压架构（2,552B）、7z 多线程压缩（1,108B）、预览子系统（5,473B）、Shell integration（4,798B）四段**整段迁入** `docs/ARCHITECTURE.md` 新增「实现细节（自 AGENTS.md 迁出，2026-10-18）」章节（原文一字未丢），原位保留「摘要 + 链接」——摘要只留不可违反的约束（每批次独占 archive、禁止锁内 `Report`、`PreviewCapabilities` 能力查表、级联动词禁用 `CommandFlags=8` 等）；顺带修正两处因迁出失效的「见下方信息面板小节」引用
  - **插件**：新增 `tools/dsh-plugin-mantiszip`（本地 DSH 插件，零第三方依赖纯 ESM、无构建步骤）：`mantiszip_verify`（`dotnet build/test` → 「文件:行:列 + 错误码」紧凑诊断）、`mantiszip_i18n`（三语 key / `{0}` 占位符 / 重复 key / 空值）、`mantiszip_version`（版本号 6 处一致性），三者均只读。附 `install.ps1` / `uninstall.ps1`（profile 目录联接 + `cordis.patch.yml` 标记段，幂等、不改 package.json）与 `test/self-test.mjs`（模块契约 + JSON Schema 子集 + 返回值字段对齐 + 真实构建）；安装后已在 desktop profile 生效，规则 12/13 与 Version bump checklist 已接线

**2026-10-18** — 压缩加速三开关计划完成「Task 0 基线复测 + 三项拍板」修订（计划类）
  - `.omo/plans/未开始/adaptive-compress-ui-convergence.md`：**Task 0 基线复测实跑完成**（`dotnet run scripts\bench-zip-mt.cs -- --profile text|media|mixed --degrees 0,1,2,4,8,16 --reps 3`，本机 **20 逻辑核** / `dotnet 10.0.13` / 合成语料 text 54MB·200 文件 + media 49MB·100 文件 + mixed 103MB·300 文件；报告 `.buildout\bench-before-{text,media,mixed}.txt|json`，已 gitignore）。结果表与 5 条观测已写入 Task 0
  - **实测结论（最小耗时，B=仅多线程 / C=自适应+多线程 / A=仅自适应 / D=全关）**：text — B 0.88s(deg0) / 3.07s(deg2 最差) / 0.79s(deg16 最优)，A 0.94–0.97s、D 0.91–0.95s；media — A/C 0.22–0.23s、B 0.24–0.56s、D 1.22s（全 Store）；mixed — B 0.81s(deg1) / 3.59s(deg2 最差) / 0.97s(deg16)，A 1.18s、D 2.13s。压缩率：B/C 在 text 上 7.15x（比 A/D 的 6.21x 高 15%）、mixed 1.823x（+2.1%）、media 1.000x
  - **三项拍板（用户 2026-10-18 决策）**：① **改动 B（多线程依赖自适应）取消** —— 默认组数下「仅多线程」并不慢于「全关/仅自适应」（text 0.88 vs 0.95/0.97 且压缩率 +15%；mixed 0.98 vs 2.13/1.18），原「慢 1.5–1.8x」只在 deg≤4（旋钮可设的陷阱档）复现 → 评审项 A1/A2/C3/C4 随之关闭；② **引擎默认组数 = `clamp(核数,4,16)`** —— 否决 `clamp(核数,2,8)`（deg=8 比 deg=16 慢 21–30%）与「默认 = 1」（text 慢 ~1.8x），本机 = 16 组与现默认一致 → 删旋钮本身即纯收益，评审 B1 闭环；③ **方案 C（`mt = 核数/组数`）保留但标注「未验证」** —— 默认路径下为 no-op（`mt=max(1,20/16)=1`），仅「核数 > 16」或「文件数 < 组数」时生效，收益需大文件语料验证（计划内给出 `--corpus` 命令），**不得**写入文档当性能依据
  - **计划同步修订**：Task 1（`ZipMultiThreadCheck_IsCheckedChanged` 处理器与 axaml 事件属性**同时删除**，故评审 A3 再修订）、Task 2（默认规则 + 方案 C 未验证 + 大文件验证命令 + `ResolveParallelCompressDegree_Zero_UsesEngineDefault` 单测）、Task 3（整段改为「已取消 + 证据表 + 关闭的评审项 + 4 条回归护栏」，删除原 3.2–3.4 共 47 行状态机方案）、Task 7（**不新增三语 key**；AGENTS.md 小节改「三开关互相独立」并点明 ZIP MT 路径 ≠ 7z `mt=on`；RELEASE_NOTES 明确「不要写依赖」）、Task 8 验收（after bench 预期 `deg=0` 与 before 的 `deg=16` 重合；新增三开关独立 / 遗留 `settings.json` 仍生效 / 超 4GB 恢复勾选 / `rg` 自查 4 条）、风险表（新增方案 C 未验证、删处理器风险、低核未闭环、用户原始观察被推翻 4 条并改 3 条）、文末新增「拍板记录（2026-10-18 实测后）」。Phase 1 工时 **6-8h → 4-5h**
  - **仍未闭环（已留痕）**：① 低核（≤4 核）默认组数未实测（Task 0 Step 3 未做，本机无低核环境；若回退则退化为 `min(核数,16)`）；② text 的 deg=1 批次疑有环境噪声（该批里与组数无关的 A/D 也 +80%，如需引用绝对秒数须 `--degrees 1 --reps 5` 复测）；③ 方案 C 的大文件语料收益未验证
  - 同步更新 `docs/PLAN.md` 第 24 行（工时 + 拍板要点段 + A1/A2/A3/B1/B2/C3 状态逐条标注，规则 1）；**未改动任何代码**（Phase 1 实施尚未开始）

**2026-10-18** — 修复 CLI 退出路径在主循环启动前 `Shutdown()` 导致的未处理异常（`--help` 等 12 条路径收口至 `AppShutdown`）
  - **现象与根因**：控制台跑 `MantisZip.UI.Avalonia.exe --help` 时帮助文本打印完成后抛 `Unhandled exception. System.InvalidOperationException: Cannot perform requested operation because the Dispatcher shut down`（栈：`Dispatcher.PushFrame` ← `MainLoop` ← `ClassicDesktopStyleApplicationLifetime.StartCore` ← `Program.Main:15`），退出码 **-532462766**（`0xE0434352`）。根因：CLI 分发整段跑在 `App.OnFrameworkInitializationCompleted()` 内（Avalonia 主循环尚未启动），命中「提前退出」分支时**同步**调用 `desktop.Shutdown()` → 先拆掉 UI Dispatcher → 回调返回后 `StartCore()→MainLoop()→PushFrame()` 立即抛异常 → 主线程未处理异常终止进程。同文件 `HandleShellCommand` 的注释早已记录同一机制并因此改用 `Environment.Exit`，但它只覆盖 headless shell 命令，其余退出分支全部中招
  - **影响面**：实测 4 条（`--help`、`--extract-here` / `--compress` / `--compress-quick` 路径失效）+ 同构推导 8 条（`--extract-to-name`、`--extract-smart`、`--extract` 路径失效；三个 `--compress-*` 的**非首实例**分支 —— 资源管理器多选 N 个文件右键压缩即 N-1 次崩溃，属日常路径；`--compress-separate`/`--compress-combined` 路径失效）。`lifecycle.log` 记录该异常自 2026-10-04 起 ≥5 次
  - **修复（方案 A：统一漏斗）**：新增 `Services/AppShutdown.cs`——全仓唯一退出通道，判据为「`OnFrameworkInitializationCompleted` 是否已返回」（Avalonia 未公开「主循环是否已启动」的查询 API）：未返回 → `Dispatcher.UIThread.Post` 延后到主循环首轮泵消息执行；已返回 → 与直接 `Shutdown()` **逐字相同**（零语义变更）。`App.axaml.cs` **39 处** `desktop.Shutdown()` 收口为 `AppShutdown.Request(desktop.Shutdown)`、末尾 `base.OnFrameworkInitializationCompleted()` 之后加 `AppShutdown.MarkFrameworkInitCompleted()`；`MainWindowViewModel.Exit` **1 处**同步收口（全仓裸 `desktop.Shutdown(` 归零）；`HandleShellCommand` 的 `Environment.Exit(exitCode)` 保持不动
  - **设计偏差（如实记录）**：原计划漏斗形参用 `IControlledApplicationLifetime`（以便用 fake lifetime 写单测），编译实测 Avalonia 12.1.2 的 `IApplicationLifetime` 被显式标注「This interface or abstract class is **-not- implementable by user code**」（CS0535/CS0738），fake 不可行 → 改为接收**退出委托** `Action<int>`（调用点写 `AppShutdown.Request(desktop.Shutdown)`，方法组），既保留单一漏斗又让两条分支可被单测精确分离
  - **测试**：新增 `AppShutdownWiringTests`（4 条源码文本级守卫：两个文件的裸 `desktop.Shutdown(` 计数为 0 / `MarkFrameworkInitCompleted()` 文本位置**晚于** base 调用（防翻转点被提前 → 整个 CLI 段退回崩溃）/ `AppShutdown.Request(` 出现次数 ≥30 防批量改回；扫描跳过注释与字符串字面量）+ `AppShutdownTests`（3 条行为：主循环前调用立即不退出、泵一轮消息后恰好退出 1 次且退出码 0；主循环后立即退出；退出码透传两条分支）。`--filter FullyQualifiedName~AppShutdown` **7 通过 / 0 失败**；`dotnet build` 主项目 0 警告 0 错误；Avalonia 测试项目全量 **306 总 / 300 过 / 3 跳过 / 3 失败** —— 3 条失败全在 `WholeArchiveErrorLocalizerTests`，原因是仓库**从未跟踪** `corrupt-01-truncated-tail.zip` / `enc-01-zip-aes.zip` / `edge-02-zip-slip.zip` 三个语料（失败信息即「找不到文件：…\tests\corpus\corrupt-archives\…」），属**预存环境缺口**、与本改动无关
  - **端到端取证（退出码矩阵）**：9 条命令（`--help` + `--extract-here`/`--extract-to-name`/`--extract-smart`/`--extract`/`--compress`/`--compress-quick`/`--compress-separate`/`--compress-combined` 全部传失效路径）**全部 `ExitCode=0`、stderr 0 字节**（569–1557ms）；`lifecycle.log` 的 `DOMAIN EXCEPTION` 计数 **14 → 14**（无新增）；`startup-trace.log` 该时段恰好 **9 条 `reason=app-exit`**（= `Program.Main` 第 17 行 flush，证明走的是「MainLoop 正常返回 → Main 收尾」而非硬杀）。**成功路径抽样**：临时目录 `Compress-Archive` 造包 → `--extract-here` → `ExitCode=0`、文件解压落地、stdout `Extracted: …`；stderr 仅 10 行既有 libpng `iCCP: known incorrect sRGB profile` 告警（Skia 渲染既有噪声，与本次改动无关）
  - **边界与遗留**：退出码语义保持现状（全部 0，不引入错误码）；三个 `--compress-*` 的**非首实例分支**未做自动化验证（触发会弹首实例的 `CollectingWindow`/压缩设置窗口），列入 GUI 人工验收（多选 2-3 个文件右键三条压缩命令 + 压缩包删除后右键「原地解压」+ 控制台 `--help` 无堆栈）；GUI 会闪进度窗

**2026-10-18** — 文件关联失效修复：Task E（启动自愈）落地 + 设置页关联开关立即持久化
  - 文件关联失效修复：**Task G（`1.7`）落地**——新增 `ShellIntegration.NotifyAssocChanged()` 收口全部 `SHChangeNotify(SHCNE_ASSOCCHANGED)` 调用（此前**只有菜单路径**在通知，关联路径全部漏通知，用户侧表现为装/卸关联后图标与"打开方式"列表不刷新、需 F5 或重启资源管理器）：4 处关联写入点补通知——`InstallAssociationForExtension`（写完 ProgId/OpenWithProgids/DefaultIcon 后）、`UninstallAssociationForExtension`、`SelfHealAssociations` 重建分支、`CleanupOldProgId`；菜单侧 4 处内联 `SHChangeNotify` 改为调用该 helper（全仓 `SHChangeNotify` 现仅剩 **P/Invoke 声明 + helper 内部**两个出现点 = 单一漏斗）。为让"确实通知了"可断言，新增测试注入缝 `internal static Action? NotifyAssocChangedForTesting`（非 null 时 helper 先调用它；生产恒为 null；沿用 `RegistryHost.DeleteInterceptionForTesting` 既有约定，属**设计外新增**——漏通知正是本任务唯一风险且静默无报错，如需可去除）。测试 +4：安装关联 / 卸载关联 / 自愈重建 / 迁移清理四条路径各断言通知已发出。验证：**行为级 fail-first**——注入缝 + helper 就位但**未加调用点**时 **4/4 失败**（`n==0`，是断言失败而非编译错，证明用例真测行为），补齐调用点后转绿；`dotnet build src\\MantisZip.UI.Avalonia\\MantisZip.UI.Avalonia.csproj` **0 警告 0 错误**；`--filter FullyQualifiedName~NotifyAssocChanged` **4 通过**；`~ShellIntegrationAssocTests` **37 通过 / 0 失败**（33 + 4）；无 filter 全量 **740 总 / 737 过 / 3 跳过 / 0 失败**（基线 736 + 4）；沙箱键 `HKCU\\Software\\MantisZip\\AssocTestSandbox` **无残留**；跑测前后真实 HKCU 四项 `reg query /s` **IDENTICAL**；真机复跑端到端（删 `Software\\Classes\\MantisZip.Zip`、保留 `UserChoice` → 启动 → 重建）：`rebuilt=True`、与备份**逐字一致**、`.zip` 与 `.7z` 的 `UserChoice` 均未被改、进程自行退出。Explorer 侧"无需 F5 即刷新"属**人工可见验收**（计划 §验证 第 4 条），代码侧只能到"通知已发出"这一层
  - 安装包卸载钩子硬化：**Task F（`1.6`）落地**——`installer.iss` / `installer-selfcontained.iss` 的 `[UninstallRun]` 两条（`--uninstall-shell` / `--uninstall-assoc`）各追加 `RunOnceId`（`"MnzUninstallShell"` / `"MnzUninstallAssoc"`），防重复卸载条目；仅追加 `; RunOnceId: "..."`，**未改动** `Filename` / `Parameters` / `Flags` / `WorkingDir`，未增删条目，保持原有换行与风格。验证：本机 ISCC 实测**两个脚本均编译成功**（`installer.iss` → WebSetup 15.97s、`installer-selfcontained.iss` → Offline 25.83s，均 exit=0；产物用 `/O` 重定向到临时目录，未污染仓库）。防御性硬化，不参与功能验收
  - 文件关联失效修复：**Task D（`1.5`）落地**——扩展 `CleanupOldProgId`：除删除旧版 `MantisZip.Archive` 单 ProgId 键外，**同时清理各扩展名 `OpenWithProgids` 下遗留的该旧 ProgId 值**（只删键不删值会永久残留，且该值指向已删除的 ProgId，会让"打开方式"里出现一个打不开的条目）；逐扩展名 `try/catch`，失败只记 `App.DebugLog`、不中断清理。测试 +1（构造残留：同一键写入 `MantisZip.Archive` + `MantisZip.Zip` 两个值 → 调用清理 → 断言旧值被清、**现值保留**）。验证：**fail-first 是真实断言级 RED**（`Assert.Null() Failure: Value is not null / Actual: []`，失败信息直接把沙箱里未清理的旧值打出来，证明用例真在测行为）；`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` **0 警告 0 错误**；`--filter FullyQualifiedName~CleanupOldProgId` **1 通过**；`~ShellIntegrationAssocTests` **33 通过 / 0 失败**（32 + 1）；无 filter 全量 **736 总 / 733 过 / 3 跳过 / 0 失败**（基线 735 + 1）；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` **无残留**；跑测前后真实 HKCU 四项 `reg query /s` **IDENTICAL**。落地方式同 `1.4`（架构师会话直接改）
  - 文件关联失效修复：**Task E（`1.4`）落地**——新增 `ShellIntegration.SelfHealAssociations(AppSettings)`：对 8 个内置格式逐个判断，**仅当三条 AND 同时成立**才重建缺失的 per-format ProgId（① `FileExts\{ext}\UserChoice\Progid` 以 `MantisZip` 开头 ∧ ② `Software\Classes\{ProgId}` 键缺失 ∧ ③ 该格式未被用户在设置里显式禁用）——**不是 OR**：只满足"设置里启用"而**无注册表痕迹**时不自愈，否则会凭空给从未关联过的格式写注册表；只重建 ProgId + OpenWithProgids + DefaultIcon，**从不写 `UserChoice`**（哈希保护，不覆盖用户对其它程序的选择）。新增 `internal static bool IsAssocEnabledInSettings(AppSettings, string ext)`（ext→开关映射，覆盖 `ArchiveEngineFactory.SupportedExtensions` 全部 8 项）；`App.axaml.cs` 在非便携分支内、`CheckComStatus()` 之前接线自愈（异常只记日志，不打断启动）。设置页 `UninstallAllAssoc`/`DeselectAllAssoc` 改为**立即持久化**关联开关（新增 `SetBuiltInAssocFlags`/`PersistAssocFlagsNow`，不等"保存"按钮），`InstallSelectedAssoc` 对称落盘——否则用户取消关联后重启会被自愈重新装回来；`SelectAllAssoc` 不动（它本身不删任何注册表项）。测试 +5：悬空 UserChoice→重建 ProgId、无注册表痕迹→不自愈、显式禁用+ProgId 缺失→不自愈、`.zip`+`.7z` 双格式统一重建（防"只救 zip"）、`IsAssocEnabledInSettings` 覆盖全部支持扩展名 + 2 条反向哨兵（防实现恒真而假通过）。验证：`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` **0 警告 0 错误**；fail-first = 先 RED（7 处引用报 CS0117「不包含定义」，无其它报错，证明临时补的 2 条 using 正确）；`--filter FullyQualifiedName~SelfHeal` **4 通过**、`~IsAssocEnabledInSettings` **1 通过**、`~ShellIntegrationAssocTests` **32 通过 / 0 失败**（27 原有 + 5 新增）；无 filter 全量 **735 总 / 732 过 / 3 跳过 / 0 失败**（基线 730 + 5）；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` **无残留**；跑测前后真实 HKCU 四项 `reg query /s` **IDENTICAL**；**真机端到端**：备份 →`reg delete "HKCU\Software\Classes\MantisZip.Zip" /f`（**保留 `UserChoice`**，它是唯一验证前提）→ 启动 `MantisZip.UI.Avalonia.exe --help`（走 `OnFrameworkInitializationCompleted`，非便携分支）→ 轮询确认 ProgId 已重建、与备份**逐字一致**，且 `UserChoice\Progid=MantisZip.Zip` / `Hash=7fm20Z9+Yno=` **全程未被动过**；日志证据 `ShellIntegration.SelfHealAssociations: rebuilding missing ProgId for .zip (userChoseUs=True)` → `EnsureApplicationsRegistered: starting/done`（本机 `EnableDebugLogging=false` 时 `App.DebugLog` 被门控，为取此证据临时开启、取完已还原）。`.7z` 回归：`FileExts\.7z\UserChoice\ProgId=MantisZip.7z` + `.7z\OpenWithProgids=MantisZip.7z` 未被破坏。落地方式变更（如实记录）：本任务由**架构师会话直接改**（宿主原生 edit 通道经实测可用），不再经外部 agent / 交单执行；验证证据 = 上述实测命令输出 + 逐行只读复核

**2026-10-17** — 文件关联失效修复（`.omo/plans/进行中/file-assoc-persistence-fix.md`）完成设计修订并从 `未开始` 移入 `进行中`（计划类）
  - 文件关联失效修复：**Task C（`1.3`）落地**——修正卸载时 `DefaultIcon` 清理的**两处缺陷**：① **读错子键**（原打开 `Software\Classes\{ext}` 读其默认值，应为 `\{ext}\DefaultIcon` 的默认值，即安装时写入的位置）→ 清理实际是空操作；② **判据过严**（原为与现值 / 快照 `"exe",0` 严格相等）→ 指向 `tests\MantisZip.Tests\bin\...\Resources\Icons\zip.ico` 的现场残留**永远清不掉**（用户可见症状）。改为读对子键 + **4 条判据任一命中即删**：① 与安装现值相等；② 与快照 `"exe",0` 相等；③ 指向的文件不存在（安装目录变更 / 测试输出目录被 clean 掉）；④ 值含 `\Resources\Icons\` **且** basename ∈ `{zip,sevenz,rar,tar,targz,gz,iso}.ico`（白名单为防误删第三方图标而收窄）；新增 `private static string TrimIconIndex`（去引号与 `,0`/`,1` 索引后缀，置于 `GetIconPath` 之后）。测试 +2：正常清理、构造现场残留清理。验证：`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` 0 警告 0 错误；`--filter FullyQualifiedName~ShellIntegrationAssocTests` **27 通过 / 0 失败**；无 filter 全量 **730 总 / 727 过 / 3 跳过 / 0 失败**；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` 无残留；跑测前后真实 HKCU 四项逐项一致（`UserChoice\Progid=MantisZip.Zip`、`Hash=7fm20Z9+Yno=` 一并复核）。已知低风险（critic 已接受）：判据③ 可能清掉第三方遗留的失效条目。半条证据缺口（如实记录）：fail-first 输出未留档，代码层可解释必然失败（旧实现读 `.zip` 默认值，沙箱内为空 → 不删任何东西）。落地方式同 Task B：工作区派发通道缺陷 → 按 handoff 清单在 swarm 外执行，验证证据 = 外部会话输出 + 架构师逐行只读复核
  - 文件关联失效修复：**Task B（`1.2`）落地**——卸载时清理"悬空默认"：`UninstallAssociationForExtension` 在删除独立 ProgId 之后新增一段，读 `Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\UserChoice` 的 `Progid`，**仅当非空且 `StartsWith("MantisZip", OrdinalIgnoreCase)`** 时 `RegistryHost.Delete` 该键；删除失败只写 `App.DebugLog` 并继续（**best-effort，不中断卸载**），外层 `try` 兜住读取阶段异常；**指向别家的默认一律不动**。路径用方法参数 `ext` 拼接，全格式统一、无 `.zip` 特例。测试新增 3 例：指向我们→清除；指向别家（`CompressedFolder`）→保留且值不变；注入 `DeleteInterceptionForTesting` 模拟 UCPD 拒绝→整体不抛异常、`UserChoice` 保留、其余卸载步骤（ProgId 键 + `OpenWithProgids` 值）仍完成，`finally` 复位注入缝（该类 `DisableParallelization = true`，无串扰）。验证：`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` 0 错误 0 警告；**fail-first 先失败**（失败信息可直接看到沙箱 `…\FileExts\.zip\UserChoice` 仍在，证明用例真在测行为）；`--filter FullyQualifiedName~ShellIntegrationAssocTests` **25 通过 / 0 失败**（22 原有 + 3 新增）；无 filter 全量 **728 总 / 725 过 / 3 跳过 / 0 失败**；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` 无残留；跑测前后真实 HKCU 四项逐项一致。Stage A `pre_check_batch` `gates_passed=true`（唯一告警：新增 `try/catch` 使 `complexity_delta 7 > 5`，warning 级、总判 pass）；**Stage B 不可达**——`reviewer`/`test_engineer` 派发均被 `TASK_WORKFLOW_STAGE_A_REQUIRED` 拒绝（搭建证据需"一次**被接受的** swarm 内 coder 变更"，外部落地天然不满足）。落地方式：工作区 coder 派发通道缺陷 → 按计划 handoff 清单（`.swarm/handoffs/1.2-outside-swarm-handoff.md`）在 swarm 外执行，故本任务无 Stage A/B 门禁记录，验证证据 = 外部会话验收命令输出 + 架构师逐行只读复核
  - 文件关联失效修复：**Task A-2 落地**——把全部 **20 处** HKCU 文件关联键调用点收口到 `RegistryHost`（`ShellIntegration.cs` 4 处、`ShellIntegration.Assoc.cs` 8 处、`ShellIntegration.Menu.cs` 7 处、`App.axaml.cs` 1 处）：仅将 `Registry.CurrentUser.OpenSubKey` / `CreateSubKey` / `DeleteSubKeyTree(subKey, throwOnMissingSubKey: false)` 换成 `RegistryHost.Open` / `Create` / `Delete(subKey)`，路径字符串原样、`writable: true` 原样保留，`RegistryHost.Delete` 内部即 `throwOnMissingSubKey: false`（语义等价、无行为变更）；`ShellIntegration.Assoc.cs` 中 `Registry.ClassesRoot.OpenSubKey` 的 HKCR 只读查询明确排除并加中文注释（HKCR 只读、不在 HKCU 写收口范围、沙箱不适用）。收口后全仓 `Registry.CurrentUser` 仅存在于 `RegistryHost.cs` 内部（`rg` 自检确认）。**关联测试不再污染真实文件关联**：`ShellIntegrationAssocTests` 全面沙箱化，读写只落 `HKCU\Software\MantisZip\AssocTestSandbox`（ctor 四步：`Reset()` → 注册表原语幂等清残留 → `UseSandbox("MantisZip\AssocTestSandbox")` → `DeleteInterceptionForTesting = null`；`Dispose`：先 `Reset()` 再用**原语**删沙箱键——复位后 `RegistryHost.Delete` 会落到生产路径，故必须用原语）。验证：`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` 0 错误 0 警告；`dotnet test tests\MantisZip.Tests\MantisZip.Tests.csproj --filter FullyQualifiedName~ShellIntegrationAssocTests` **22 通过 / 0 失败**（仅匹配 1 个测试文件）；跑测前后 `reg query /s` 实测真实 HKCU 四项（`Software\Classes\MantisZip.Zip`、`Software\Classes\.zip\OpenWithProgids`、`Software\Classes\.zip\DefaultIcon`、`Explorer\FileExts\.zip\UserChoice`）**逐项字节一致**（含 `UserChoice\Hash=7fm20Z9+Yno=`，即「跑测试毁关联」病灶所在值）；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` 无残留。（落地方式：工作区 coder/reviewer 派发通道缺陷 → 经用户授权按计划 handoff 清单在 swarm 外执行，故本任务无 Stage A/B 门禁记录）
  - 文件关联失效修复：**Task A-1 落地**（`.omo/plans/进行中/file-assoc-persistence-fix.md` 计划 Task A 拆分后的第一步）——新增 `src/MantisZip.UI.Avalonia/Services/RegistryHost.cs`（HKCU 访问收口层：`UseSandbox` 沙箱重定向 + **分隔符级 fail-closed** 路径映射，沙箱态下非 `Software\` 前缀路径一律抛异常、绝不放行真实 HKCU；`DeleteInterceptionForTesting` 注入缝）+ 新增 `tests/MantisZip.Tests/RegistryHostTests.cs`（13 用例：沙箱写读删、5 种非 `Software\` 形态抛异常、`Software` 精确映射、大小写不敏感、注入缝抛出/置空、`Reset()` 后只读探测；构造先 `UseSandbox`、`Dispose` 中 `Reset` 并幂等复位注入缝、挂 `[Collection("RegistryTests")]`）。**本任务不迁移任何既有调用点**（A-2 才做）。验证：`dotnet build src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj` 0 错误 0 警告；`dotnet test tests\MantisZip.Tests\MantisZip.Tests.csproj --filter FullyQualifiedName~RegistryHostTests` 13/13 通过且只匹配 1 个测试文件；跑测前后真实 HKCU 四项（`Software\Classes\MantisZip.Zip`、`Software\Classes\.zip\OpenWithProgids`、`Software\Classes\.zip\DefaultIcon`、`Explorer\FileExts\.zip\UserChoice`）逐项一致；沙箱键 `HKCU\Software\MantisZip\AssocTestSandbox` 无残留。Stage A `gates_passed=true` + Stage B（reviewer APPROVED / test_engineer PASS）双门禁通过
  - 新增 Task G（统一调用 `SHChangeNotify(SHCNE_ASSOCCHANGED)` 刷新 Explorer 关联缓存）；Task C 由「只修 DefaultIcon 键位」升级为「读对 `{ext}\DefaultIcon` + 放宽清理判据（含 `\Resources\Icons\` 残留路径特征）」双修；Task A 新增 `DeleteInterceptionForTesting` 测试注入缝并把全部 HKCU 关联键访问收口到 `RegistryHost` + 测试沙箱 `Software\MantisZip\AssocTestSandbox`；Task E 自愈判据定为三条 AND（UserChoice 指向我们 ∧ ProgId 键缺失 ∧ 该格式未被用户显式禁用）并修 `UninstallAllAssoc`/`DeselectAllAssoc` 立即持久化；执行序定为 A→B→C→E→D→F→G 严格串行。同步更新 `docs/PLAN.md` 条目（规则 1）
  - 文件关联修复计划的执行拆分与设计正文补录：Task A 拆为 `1.1.1`（`RegistryHost` + `DeleteInterceptionForTesting` 注入缝 + 新增 `tests/MantisZip.Tests/RegistryHostTests.cs`）/ `1.1.2`（全部 HKCU 调用点收口 + `ShellIntegrationAssocTests` 迁入沙箱）；设计正文 Task A 的文件清单与 §验证 同步补录新增测试文件与「A-1 阶段禁止跑整项目」约束；设计与验收基线不变
  - 文件关联修复计划：critic 三轮复审后定稿（第 3 轮 APPROVED）——Map 沙箱 fail-closed 精确到分隔符级（`Software\` 前缀才重定向，`SoftwareX\Foo` 类路径必须抛异常，已纳入单测）、Task C 第 ④ 条清理判据收窄为「含 \Resources\Icons\ 且 basename ∈ {zip,sevenz,rar,tar,targz,gz,iso}.ico」、串行顺序统一订正为 A→B→C→E→D→F→G、Task A 提交改为 1.1.1/1.1.2 按任务分别提交

**2026-10-16** — 压缩加速三开关：两阶段计划立项 + 交互原型（Phase 1 UI 收敛 / Phase 2 实现）
  - **背景**：用户实测「不启用自适应的情况下开启多线程反而起到了反作用」→ 展开为实测 + 全仓代码审计，查出 4 个问题：① **「并行压缩组数」是性能陷阱**（16 核设 2 组只用 **1.95 个核**，5.47s vs 设 16 组的 1.64s，3.3x；根因 `ZipEngine.cs:4103` N 组路径每组强制 `mt=off` → **并行度 = 组数**，实测 `avgCores ≈ degree`）；② **多线程压缩在自适应关闭时是负收益**（可压缩数据上比完全不开多线程慢 **1.5–1.8x**，根因 MT 路径改用 7z 的 Deflate：压缩率 +15.2% 但更慢）；③ **`AdaptiveSmartDetect`（魔数检测）空转**——全仓无引擎消费者，只有 UI 绑定 + `AppSettings` 持久化 + 参数透传，`AdaptiveRuleMatcher.ResolveLevel(..., adaptiveSmartDetect:)` 形参只写日志不参与分支，而 `ArchiveEngine.cs:183` 注释却写「自适应关闭时无效」；④ **`AdaptiveOverrides`（自适应规则）同样空转**——`AdaptiveRuleMatcher.ResolveLevel` 无生产调用点（仅测试引用），`CompressRequest`/`ArchiveOptions` 根本没有规则字段；另发现自定义格式的 `MagicHex` 也不被 `ZipEntryClassifier.GetAdaptiveLevel` 读取（只读 `Extensions`）
  - **实测数据**（16 核 / level 5 / 关调试日志 / reps=3–5）：2×2 矩阵（全关 / 仅自适应 / 仅多线程 / 自适应+多线程）× text/media/mixed 三语料；**SSD(C:,NVMe) 与 HDD(E:,SATA) 两盘复测结论一致**（语料 50–100MB 全落在 32GB 页缓存内 → 负载是 CPU-bound 不是 I/O-bound，据此推翻「MT 的临时文件+合并 I/O 吃掉收益」的旧判断）；组数扫描 deg=1/2/4/8/16；**方案 C 端到端验证**（`mt=N` 经 `CustomParameters` 被 7z 接受即 `-mmt=N`，avgCores ≈ N；`G 组 × mt=核数/G` 时 **avgCores 恒 ≈12 与 G 无关**，deg=2 从 5.47s → 1.32s）
  - **产出计划**：`.omo/plans/未开始/adaptive-compress-ui-convergence.md`（Phase 1 = 删「并行压缩组数」控件 + 引擎 `mt` 解耦（默认组数 `clamp(核数,2,8)`）+ 多线程依赖自适应 + 隐藏三个空转控件；Phase 2 = 实现魔数检测（复用现成 `Core/Utils/FileFormatDetector`）与自适应规则 + 接回隐藏 UI；含「Phase 2 恢复清单」兜住隐藏门控）；`docs/PLAN.md` P1 行同步
  - **交互原型**：`docs/prototypes/compress-format-options-panel.html`（单文件离线，覆盖「压缩设置 → 高级 → 格式选项面板」与「设置 → 加速」两处受影响界面；控制条含格式/主题/改动前后/超 4GB 四组开关，主题色逐值取自 `Themes/ThemeLight.axaml`、`ThemeDark.axaml`）
  - **验证**：原型经 Edge 无头截图逐态核对（默认 / 自适应关闭 / 深色+改动前视图 / 超 4GB），无 JS 报错；`git status` 仅文档与原型变更，未触碰源码

**2026-10-16** — 计划库 / 进度文档一致性审计与修正（P0–P4：去重 + 死链 + 排序 + 归类 + 内容校正）
  - **P0 去重**：`PROGRESS.md` 删除 3 条重复里程碑（10-04~10-06「测试压缩包静默失败」/「7z mt=on」/「进度窗口原型对齐」，merge 残留、逐字节相同）；`progress-avalonia-detail.md` 删除 5 条重复条目块（09-15/09-16 块 14 行逐字节相同 + Avalonia 升级/NuGet 升级/计划维护/Office 图片各 1 条）。
  - **P1 死链**：`PLAN.md` 删重复死链行（`extract-preserve-full-path-toggle` 旧行指向 `未开始/`）、修正 `compression-performance-optimization`/`nuget-dependency-upgrade` 链接目录（`未开始/`→`已完成/`）；`PROGRESS.md` 修正 `settings-unwired-keys` 链接（`未开始/`→`进行中/`）；detail 文档 `drag-extract-unify.md` 补 `已完成/` 前缀。
  - **P2 目录提升**：3 个已实现计划移入 `已完成/`（`progress-window-prototype-alignment`、`progress-window-status-line`←未开始，`extract-preserve-full-path-toggle`←进行中）；目录计数 未开始 40→38、进行中 7→6、已完成 86→89；`PLAN.md` 移除对应 3 行、`PROGRESS.md` 历史索引新增 3 条（含 ⏳ GUI 验收注记）。
  - **C2 排序**：`progress-avalonia-detail.md` Avalonia 段 304 条按日期**稳定排序**（同日保序、行数守恒 2558）；`PROGRESS.md` 各 `####` 分节条目稳定排序（16 行位移）。
  - **C3 链接**：detail 文档 6 处 Markdown 链接目录修正（status-line / smart-parallel-extract / progress-file-compression-ratio / progress-window-channel-info×2 / progress-window-bytes-i18n）；8 处反引号历史记录（描述当时状态）保留不改。
  - **A5 出表**：`PLAN.md`「待实现」表移出 6 行已完成计划（`compression-performance-optimization`/`encrypted-filename-magic-detection`/`apng-preview-support`/`office-content-preview-avalonia`/`password-error-classification`/`nuget-dependency-upgrade`）→ `PROGRESS.md` 历史索引补 3 条（nuget / encrypted / apng）；保留 4 行遗留待办（Office 图片预览 / `avalonia-ui-feature-parity` / `result-preview-panel` 遗留①②）。
  - **P3 计划内容修正（12 文件）**：`ico-file-icon-extract`（`SystemIconHelper`→`IconService`/`IconProvider`）、`msi-packaging-wix`（0.2.7→0.5.2 + 补 `installer-selfcontained.iss`）、`compression-estimator`（Task 12-14 标已完成）、`filename-suffix-template`（`AppPartials/App.Open.cs`→`App.axaml.cs` 等 3 处）、`custom-columns`（WPF 路径/API→Avalonia：`Models/ArchiveItemModel.cs`/`Views/MainWindow.axaml.cs`/`ColumnHeaderContextMenu_Opening`）、`parallel-compress-plan-a`/`-d`（标注架构已被三独立开关取代）、`preview-extended-formats`（行号 213→221/257→270/323→336 + `SvgParser.cs` 不存在 + `MainWindow.Preview.cs`→`PreviewViewModel.cs` + 5 处 office 链接）、`floating-preview-panel`（`PreviewDockPosition`→`PreviewPosition` 默认 4 + `AppSettings.Instance`→`Load()`）、`zip-crc-validation`（SharpCompress 0.48.1→0.50.4 注记）、`extract-preserve-full-path-toggle`（「已核实无误」行号失效更正）、`frozen-column`（**更正审计误判**：Avalonia `DataGrid` 原生支持 `FrozenColumnCount`，仅需 WPF 命名空间/API→Avalonia）、`embedded-thumbnail-preview`（WPF 成像 API→SkiaSharp/`WriteableBitmap` + 路径/方法名更正）。
  - **P4 归档归类**：`PLAN.md`「已废弃方案」表补 4 行（`preview-format-detection.old`/`office-content-preview`/`explorer-path-switcher`/`quick-path-control`）；`PROGRESS.md` 历史索引补 4 条（`cross-platform-port-research`/`icon-dll`/`quickpath-control-redesign`/`preview-avalonia-opportunities`）；`archive-manager.md` 登记进 `PLAN.md`；`.omo/plans` 孤儿文件清零。
  - **结果**：三份 docs 零链接目录错位、零日期逆序、零重复条目；未开始/进行中/已归档 计划文件全量有引用。

**2026-10-16** — 合并 main → beta（4 处冲突全部解决）
  - **背景**：`git merge main`（base `68ef1ad`）——main 带来「计划库审计与重新归类」，beta 有较新计划/进度条目，4 处冲突全为文档：`.omo/plans/未开始/progress-window-enhancement.md`（deleted by us）+ `docs/PLAN.md`（3 块）+ `docs/PROGRESS.md`（历史索引表）+ `docs/progress-avalonia-detail.md`（同日条目块）
  - **解决**：① `progress-window-enhancement.md` 接受 beta 的 `已完成/` v2 全量重写（main 对 v1 的路径修正已被 v2 覆盖），删除 `未开始/` 副本；② `PLAN.md`——日期取 2026-10-16、保留 beta 新增 3 行（zip-crc-validation / parallel-compress-plan-d / parallel-compress-plan-a）、删除 compression-performance-optimization 行（main 审计已把该计划移入 `已完成`，保留会造成 `未开始/` 死链，其剩余工作由 D/A 两方案承接）、执行顺序段落按两分支事实合并为「3 项依赖链」；③ `PROGRESS.md` 历史索引取并集（beta 7 条「未发布」在前 + main 2 条 v0.5.1/v0.5.0 在后）；④ 本文件取并集（main 的 10-16 审计条目置顶 + beta 的 10-15…10-10 块）
  - **验证**：`git ls-files -u` 为空、全仓无冲突标记、编码/换行保持（PLAN 无 BOM，PROGRESS/本文件保留 BOM，均 CRLF）

**2026-10-16** — 计划库审计与重新归类（全量核查 `.omo/plans/未开始/` 38 个设计文档）
  - **背景**：对照代码库逐条验证 38 个「未开始」计划的真实完成度，纠正文本与实际不符者，并按完成度重新归档（规则 1）
  - **移入 `已完成/`（2）**：`compression-performance-optimization.md`（ZIP 并行解压 + 7z 多线程 `mt=on` + 4MB 缓冲区全部落地，随 v0.5.0 发布；Task 7 分组并行压缩移交 custom-zip-engine）；`clean-temp-on-startup-avalonia.md`（Avalonia 启动清理消费方，2026-09-27 落地）
  - **移入 `进行中/`（4）**：`preview-modular-providers.md`（Task 1/4——`Core/Abstractions/ITableDataProvider.cs` + `SqliteDataReader` 已实现但 UI 仍直连 `Microsoft.Data.Sqlite`、接口零消费者）；`floating-preview-panel.md`（Phase 2 四位置停靠切换已实现，Phase 1/3 未做；计划文本原写 0/13 已修正）；`extract-preserve-full-path-toggle.md`（实现随 v0.5.1 发布，残留 3 项人工 GUI 验收 + §10 spec 回写）；`settings-unwired-keys.md`（第 10 项 EnableCascadingMenu 文档闭环，第 5/9 项评估后由用户决策暂缓实施）
  - **保留 `未开始/`（32）**：文本声称与实际一致；顺带清理多个计划内过时的 WPF 时代文件路径（`src/MantisZip.UI/`→`src/MantisZip.UI.Avalonia/`、`.xaml`→`.axaml`、`L.cs`→`LocalizationManager`、`strings.zh.json`→`strings.zh-CN.json` 等），并为 `startup-native-splash.md` 补状态行
  - **同步**：本文件 + `PROGRESS.md` 历史设计方案索引（新增 2 条已完成）+ `PLAN.md`（移除 2 条已完成条目、4 条进行中条目路径与说明更新、修正 5 项计划依赖链执行顺序说明）

**2026-10-15** — 图标主题系统：实施计划编写完成（3 份串行计划 + PLAN.md 登记）（📋 计划阶段）
  - 依规格 §12 拆 **3 份串行计划**落 `.omo/plans/未开始/`：① `icon-theme-infra.md`（IconView + Geometry→DrawingImage 契约迁移 + 三层字典骨架 + 182 处 `PathIcon` 迁移，交付标准 = **A 套零视觉差异**）② `icon-theme-packs.md`（SVG 包导入 + 覆盖率校验 + 原子拒绝 + 单图标覆盖 + 外观 Tab 图标风格分区 + `IconManagerWindow`）③ `icon-theme-sets.md`（IconGen 多套 + C/D/E/F/G 内容生产 + 6×116 覆盖率契约）
  - **两处实施偏差**（规格 §12 允许的计划阶段细节，理由已记入计划 1 头部）：**D-A** 以 `IconView.SourceKey`（内部 `GetResourceObservable` 订阅）取代规格 §4.4 的 `GeometryResourceConverter` 改名——converter 输出为一次性求值，字典②层被替换后 binding 源不变 → 不重算，违反 §4.2「切主题自动刷新」；**D-B** `IconView.Foreground` **复用** `TextElement.ForegroundProperty`（`AddOwner<IconView>(new StyledPropertyMetadata<IBrush?>(null))`）而非自注册新属性——Avalonia 继承按 **property 实例**解析，只有复用同一实例才能真正继承父级文字色（源码核实：`TextElement.cs:68` 默认 `Brushes.Black` + `inherits:true`；`StyledProperty.AddOwner` 返回 `this`；值优先级 `Inherited(4)` 被 `Style(3)` 压过，故显式选择器仍生效）
  - **第三处规格偏差 D-C（渐变降级，2026-10-15 决策）**：规格 §6.4 原「任一 SVG 不兼容 → 整包原子拒绝」调整为——**渐变/图案填充**（`linearGradient`/`radialGradient`/`pattern`）→ **跳过该图标 + 计入警告清单（非静默），不阻断整包**；结构性不兼容（`clipPath`/`mask`/`filter`/`text`/`use`/嵌套 `svg`/外链）、解析损坏、XXE/DTD、Zip Slip 仍**原子拒绝**。理由：真实图标包常用渐变，整包拒绝体验过差。已同步规格 §6.4 决策补充 + 计划 2 偏差表/§3.2/§3.3/§4/§7/§8 + `docs/PLAN.md` 描述；渐变解析支持留作后续小计划
  - `docs/PLAN.md` 登记 3 行（P2 / P2 / P3）
  - **下一步**：待确认执行方式（inline，因子任务不可用）；本立项不涉及版本号变更

**2026-10-15** — 立项「图标主题系统」：可切换图标风格 + 用户可导入图标库（📋 设计阶段，brainstorming 规格已批准）
  - **决策**：内置 6 套风格（A 现状默认 / C 粗圆角 / D 双色 / E 彩彩色 / F 渐变 / G 强调色）；范围**仅应用内矢量图标**（`AppIcons.axaml` 实测 116 键），文件类型系统图标 / Shell 右键 .ico / 文件关联注册表图标**全部排除、机制分离**；导入粒度 = 整套导入 + 单图标覆盖
  - **架构**：资源契约 Geometry → `DrawingImage`（多部件，吸收彩色/渐变/双色）；三层字典层叠（默认 A 垫底 → 当前主题 → 单图标覆盖）+ 自定义 `IconView` 薄控件（`Source` 走 DynamicResource 换主题自动刷新，`Foreground` 语义保留「选中变白」上下文着色——证据：Fluent 模板 PathIcon 靠 Foreground 上色，纯 `Image` 方案会丢该语义）
  - **迁移**：~175 处 `PathIcon Data={StaticResource}` → `IconView Source={DynamicResource}`、11 处 converter、2 处 BoolToIconConverter、1 处 C# 动态设置
  - **导入**：文件夹/ZIP（manifest 全可选 + `IconXxx.svg` 键名约定）→ SVG 仅提取几何+填充色（禁 DTD/实体防 XXE）→ 覆盖率对照 116 键清单（缺键只警告，层叠兜底）→ `%LOCALAPPDATA%\MantisZip\icon-packs\`；错误处理以「原子拒绝 / 静默回退」为原则
  - **产物**：规格 `docs/superpowers/specs/2026-10-15-icon-theme-system-design.md`（含 5 轮决策记录 + 3 方案权衡）；视觉对比稿存 `.superpowers/brainstorm/`（未入库）
  - **下一步**：writing-plans 生成实施计划；本立项不涉及版本号变更
  - **审阅补充（同日）**：规格审阅通过；**D7 决策**——主题色×图标 = 选择各自 + 渲染层自动配套（两正交开关、不成套绑定，成套预设留规格 §11）；`.gitignore` 忽略 `.superpowers/`（本次视觉伴侣产物目录）

**2026-10-15** — 压缩/解压出错信息增强 Task 1–8（`error-info-enhancement` 计划）
  - **Task 1（规则 13）**：`App.axaml.cs` 两处硬编码 `"{N} 个文件未能写入到 {dir}（可能权限不足）"` → `LocalizationManager.T("Progress_WriteFailed_Fmt", n, dir)`；三语新增该 key，去掉猜测措辞。
  - **Task 3（i18n）**：三语各补 9 组 key（`Progress_FailedBreakdown_Fmt`/`Progress_SkippedBreakdown_Fmt`/`Error_Whole_*`4/`Error_Hint_*`3），三语 **1259 key 一致**。
  - **Task 4**：新增 `Services/WholeArchiveErrorLocalizer`（FileNotFound/DirectoryNotFound/UnauthorizedAccess 各有专属文案；`InvalidDataException` 透传防双重本地化；其余回退）+ 附加 `IoErrorHintResolver` 提示；6 个 `SetErrorSummary(ex.Message)` 直传点改本地化并传 detail。`WholeArchiveErrorLocalizerTests` 6 例。
  - **Task 5**：`ProgressViewModel` 失败原因分布行（`BuildBreakdownLine`：按数量降序、同数量按枚举序，格式 `共 N 个失败：权限不足 2 · 数据损坏 1`，占 `SummaryMaxLines` 一行配额）；`ProgressViewModelTests` +4，同步更新 2 个受分布行影响的行数断言（去重行数 1→2、More 计数 6→7）。
  - **Task 6**：Core `ArchiveProgress.EntryErrorDetail`（异常原文）；三引擎约 30 处 Failed/带原因 Skipped 埋点填充（异常在作用域处；条目丢失 `entry==null` 分支留 null 并修正误导注释）；`FailureReasonMapper` 注释更新（D2 修订说明）；`ZipEngineCrcValidationTests` +1（详情非空含 "CRC" + 字节）。
  - **Task 8**：Core `ArchiveProgress.EntryErrorHResult` + UI `Services/IoErrorHintResolver`（HResult 低 16 位 → `Error_Hint_DiskFull`(112/39) / `Error_Hint_FileInUse`(32/33) / `Error_Hint_PathTooLong`(206)）；`IoErrorHintResolverTests` 10 例。
  - **Task 7**：`ProgressViewModel.CollectEntryOutcome` 增 detail/hresult；`EntryProgressItem` 加 `FailureReasonText`/`FailureHint`/`FailureDetail`/`FailureTooltip`；摘要框 `ErrorSummaryTooltip`/`SkippedSummaryTooltip`；`SetErrorSummary(message, detail)` 增参（VM + `ProgressWindow`）；`ProgressWindow.axaml` 红/黄摘要框 + 条目行 `ToolTip.Tip` 绑定；`ProgressViewModelTests` +3。
  - **测试基建**：`tests/MantisZip.UI.Avalonia.Tests/TestParallelization.cs` 关闭 xUnit 并行——`LocalizationManager.CurrentLanguage` 为全局静态、语言即时刷新用例切换它，与其它类读取 `T()` 竞态致偶发假失败。
  - **接线守卫**：`ProgressWindowXamlTests.ErrorInfoEnhancement_TooltipAndSummaryWiring_IsPresent`——断言 `ProgressWindow.axaml` 三处 `ToolTip.Tip` 绑定与 `SetErrorSummary(message, detail)` 增参存在（AXAML 绑定拼写错误编译期不报错）。
  - **缺口修复（打开路径 + 引擎异常本地化）**：① `ArchiveService.LoadArchiveAsync` 打开失败路径改走 `WholeArchiveErrorLocalizer`（头部结构 `Broken` → 直接「文件损坏或格式无效」，其余走映射），不再裸露 `无法打开压缩包: {英文}`；② `WholeArchiveErrorLocalizer` 补映射引擎异常——`SharpCompress.Common.{InvalidFormatException,IncompleteArchiveException,ArchiveException}` 与 `SharpSevenZip.Exceptions.ExtractionFailedException` → `Error_Whole_Corrupted`（「文件损坏或格式无效」），`SharpSevenZipArchiveException` → `Error_Whole_CorruptedOrPassword`（「无法读取压缩包：文件可能已损坏，或需要密码」，因加密头/损坏抛同消息）；③ `InvalidOperationException` 消息含「加密」/encrypted（Core「加密包无密码」4 处抛点）→ `Error_ArchiveEncrypted`（干净中文，去掉「操作失败：」前缀与英文注解）；**不改 Core 双语消息**——`PasswordService.ClassifyGenericException` 的密码分类启发式依赖其中的 "password"/"encrypted"；④ 含 CJK 的 `InvalidOperationException`（Core 已给出用户可读中文，如 Zip Slip「压缩条目包含非法路径」）→ 透传、不加「操作失败：」前缀。三语 +2 key。`WholeArchiveErrorLocalizerTests`+7（2 语料引擎异常 + 2 个 7z 异常直构 + 加密消息直构 + enc-01 真实提取 + edge-02 Zip Slip 真实提取）。
  - **失败状态行修复**：`ProgressViewModel.SetErrorSummary` 现在同步把进度窗口状态行从「正在准备…」切到失败文案（新增三语 `Status_OperationFailed`「操作失败」）。此前引擎在「准备静默期」（首次进度上报前）抛错时，状态行会**永久停在** `BeginPreparing` 写入的「正在准备…」（`EndPreparing` 只在首个 `SetProgress` 调用），只留一个红叉——`edge-02-zip-slip.zip` 经「解压设置窗口→解压」时即如此（CLI 路径因先解压后弹窗/应用层处理正常报错）。
  - **密码取消状态行**：`RunWithProgress` 的 `PasswordRetryCancelledException` 分支新增 `ProgressWindow.SetStatusMessage`（直接写状态行）→ 显示 `Status_PasswordCancelled`（「已取消 - 需要密码」），不再停在「正在准备…」；`ProgressWindowXamlTests.SetStatusMessage_UpdatesStatusLine` 回归。
  - **测试线程亲和性修复**：`ProgressViewModelTests` 的 `CultureChanged_RefreshesLocalizedStrings` / `DetachLocalization_PreventsCultureChangedRefresh` 改 `[AvaloniaFact]`——改全局 `LocalizationManager.CurrentLanguage` 会触发泄漏 Avalonia 绑定的 `ExpressionNode` 更新，非 UI 线程发出即抛「The calling thread cannot access this object」。
  - **验证**：Core **709** / UI **296** 全绿（`-p:SkipShellExtCopy=true`，连续复跑稳定）。**GUI 人工验收待做**（清单见计划任务 9）。

**2026-10-15** — 修复损坏 7z/RAR 被误判为加密包（打开时误弹密码框）
  - **问题**：`ArchiveService.IsPasswordRelatedError` 纯关键词启发式（消息含 "password"/"encrypted" 即判密码相关）。经损坏语料实测（`tests/corpus/corrupt-archives/`）：SharpSevenZip 对「7z/RAR 加密头无密码」与「7z/RAR 头部损坏」抛**完全相同**的异常（同类型 `SharpSevenZipArchiveException`、同 HRESULT `0x80131500`、同消息 "Invalid archive: open/read error! Is it encrypted and a wrong password was provided?..."）——损坏包被误判 `PasswordRequired` → 弹密码框；进框后 `ClassifySharpSevenZipException` 对此消息仍返回 `WrongPassword` → 输入任何密码都提示「密码错误」，永远到不了「损坏」。
  - **修复（方案 B：字节级结构探测）**：新增 `Core/Utils/ArchiveHeaderProbe`（`HeaderStructure{Unknown,Intact,Broken}`）——魔数分派（不依赖扩展名）+ 7z StartHeader 校验（签名 / 版本主号 / StartHeaderCRC / next-header 越界，分卷按兄弟卷求和）+ RAR 签名（RAR4/RAR5）；魔数不符但扩展名声称 7z/RAR → `Broken`。`IsPasswordRelatedError(ex, archivePath = null)` 改三段式：损坏关键词 → false；无密码关键词 → false；歧义 → 结构探测 `Broken` → false，否则 true。三处消费方传 path（`ArchiveService.LoadArchiveAsync` / `ExtractSettingsViewModel` / `PasswordRetryLoop`）。
  - **实测**：corrupt-08/14（7z 损坏）、corrupt-24（RAR 签名损坏）、vol-02（分卷缺卷）→ `Broken`（不弹密码框）；enc-04/06（加密头）、valid.7z/rar、vol-01（完整分卷）→ `Intact`（走密码流程）。
  - **语料入库**：`tests/corpus/corrupt-archives/`（53 样本：损坏/加密/边缘/分卷/有效对照）+ `tools/CorruptProbe/`（诊断 harness，独立于 `MantisZip.sln`）。
  - **测试**：`ArchiveHeaderProbeTests` 24/24（`tests/MantisZip.Tests/Utils`）；`SourceArchiveValidationTests` 增 path-aware 用例，**UI 263✓ / Core 708✓**。
  - **更正**：此前一轮以 `-p:BaseOutputPath=temp` 跑出的「16 既有失败」实为输出移到仓库外导致 `GetRepoRoot` 找不到 `src` 的假失败；改用 `-p:SkipShellExtCopy=true`（默认仓库内输出）后两测试项目全绿。
  - **备注**：损坏包对话框文案仍裸露 SharpSevenZip 英文原文（`ArchiveService` 失败路径 `Status_OpenArchiveFailed` 拼 `ex.Message`），未在本轮改；留给 `error-info-enhancement` 计划 Task 4（整包错误本地化）统一处理。

**2026-10-15** — 修复 PROGRESS.md merge 双重编码乱码（19feaee 引入）
  - **问题**：merge commit `19feaee`（Merge branch 'beta' into alpha）将 UTF-8 中文按 GBK（CP936）误读后重新存为 UTF-8（双重编码），导致 PROGRESS.md 约 135 行乱码（典型标记 € / 寮 / 鈥）。两个父版本 `13cde41`（alpha）/ `8328178`（beta）内容均完好。
  - **修复**：方案 2 —— 以 `13cde41` 为基底重建，叠加 beta 独有 2 行（10-13 帮助窗 Markdown 化 / 10-13 根治帮助弹窗空白，插入 2026-10 区对应位置）+ merge 后新增 3 条未受损行（10-15 CRC / 10-15 ZIP / 10-14 PercentComplete），保持原文件 BOM + CRLF 格式写回。
  - **验证**：重建后 294 行与 HEAD 结构签名 0 diff、乱码标记 0 行、3+2 条关键行全部存在；`git status` 仅 `docs/PROGRESS.md` 变更。

**2026-10-15** — 进度窗口失败原因新增「数据损坏（CRC 校验失败）」
  - **改动**：`ProgressViewModel.ReasonText`（失败根因 → 本地化文案）新增 `EntryFailureReason.CrcMismatch => LocalizationManager.T("Error_Reason_CrcMismatch")` 分支；`Localization/strings.{zh-CN,en,zh-TW}.json` 成对新增 `Error_Reason_CrcMismatch`（「数据损坏（CRC 校验失败）」/ "Data corruption (CRC check failed)" / 「資料損壞（CRC 校驗失敗）」），插于 `Error_Reason_IoFailed` 之后，维持 UTF-8 BOM + CRLF + 2 空格缩进。
  - **背景**：Core 侧 ZIP 损坏检测（见共享层 2026-10-15 条目）现会产出 `EntryFailureReason.CrcMismatch`，UI 据此在错误摘要显示可读原因而非「未知错误」。

**2026-10-14** — 修复 `HasEncryptedEntries` 7z 分支 null 密码直传 `SharpSevenZipExtractor` 的 CS8604 警告
  - **问题**：`PasswordService.HasEncryptedEntries(archivePath, engine, string? password = null)` 的 7z 分支把可空 `password` 直接传给非空注解的 `SharpSevenZipExtractor(archivePath, password)` 构造函数 → CS8604。生产调用点 `App.axaml.cs` 的 `ResolveCliPassword` 不传密码 → `null` 真实可达，非误报。
  - **修复**：沿用全库既有三元模式（`string.IsNullOrEmpty(password) ? new SharpSevenZipExtractor(archivePath) : new SharpSevenZipExtractor(archivePath, password)`，与 `SevenZipEngine`/`ArchiveEntryExtractor`/`ArchiveCommentReader` 共 11 处一致）——无密码走无密码构造函数，语义明确；加密头 7z 无密码抛异常仍由 `catch` 保守返回 `true`，行为不变。
  - **测试**：`PasswordServiceEncryptionTests` 新增 `HasEncryptedEntries_NonEncryptedSevenZip_ReturnsFalse`（非加密 7z 不传密码 → `false`，锁定无密码构造分支；7z.dll 不可用时跳过）。主项目全量构建 **0 警告 0 错误**；过滤测试 2/2 通过。

**2026-10-14** — 详细面板通道行高贴合小号字体并随紧凑度呼吸
  - **问题**：详细面板并行批次通道行（`ItemsControl` DataTemplate 根 Grid）固定 `MinHeight="{DynamicResource ControlHeightSm}"`（22/26/30），且右区 Grid `Margin="{DynamicResource SpacingXsThk}"`（四边 4/8/12，纵向上下各加一份）→ 行高被撑到约 30–40px，而行内信息文字仅 10–11px，观感「行高像是按大号字体设置的」。
  - **修复**：去掉根 Grid 的固定 `MinHeight`（不再按大号高度撑高）与右区 Grid 的 `Margin`（左右间距已由行 Grid 的 `ColumnSpacing` 承担，纵向 Margin 属有害冗余）；改为行外包一层 `Border Padding="{DynamicResource SpacingXxsThk}"` → 行高 = 信息文字 + 紧凑度内边距（Compact/Normal/Loose = 2/4/6），既贴身又随三档呼吸。
  - **坑**：Avalonia 的 `Grid` **没有 `Padding` 属性**（直接加 `Padding` 报 `AVLN2000: Unable to resolve suitable ... Padding on type Grid`）；该错误曾被 `-p:BaseOutputPath=obj\altout\` 增量构建**掩盖**（复用旧已编译 XAML → 跑出 28 个假「No precompiled XAML found」失败），常规构建才暴露真正错误 → 最终改用 `Border` 承载内边距。
  - **验证**：常规构建 0 错误（资源管理器占用 `MantisZip.ShellExt.dll` 已解除）；UI **248 通过**/3 跳过、Core **680 通过**/3 跳过。

**2026-10-14** — 修复并行解压「详细面板」批次进度条首行恒 0（漏计当前文件已拷字节）
  - **根因**：`ZipEngine` 两条并行路径（`ExtractAsyncParallel` / `ExtractEntriesAsyncParallel`）的每文件进度上报里，批次字节字段写的是裸 `batchProcessedBytes`（仅含**已完成**条目），漏了当前正在复制文件的 `entryProcessed`（对比同报告 `ProcessedBytes = localProcessedBytes + entryProcessed` 本就含当前文件）。Round-Robin 按大小降序把**最大文件**放进 batch 0 且为其首文件 → 详细面板第一行在整个大文件拷贝期间恒 0；末文件完成也永远进不了该行（到不了 100%）。
  - **修复**：两处上报改为 `BatchProcessedBytes = batchProcessedBytes + entryProcessed`、`BatchPercentComplete = (batchProcessedBytes + entryProcessed) / batchTotalBytes * 100`。
  - **验证**：新增 `ZipEngineParallelBatchProgressTests`（2 文件 + 并行度 2 → batch0 恰含 1 文件，断言其最终上报 `BatchPercentComplete=100`）；**负向对照**回退修复该用例失败、恢复通过。Core **680 通过**/3 跳过、UI **248 通过**/3 跳过。

**2026-10-14** — 进度窗口计时器冻结 + 倒计时盒常显 + 暂停按钮完成态隐藏 + 状态行/宽度/间距修复（含用户手动 AGENTS.md 规则补充）
  - **计时器冻结**：`ProgressViewModel` 新增模态冻结——`BeginModalFreeze`/`EndModalFreeze` 引用计数（`_modalFreezeCount`）+ `_clockFrozenSinceUtc`/`_clockFrozenTotal`，已用/剩余时间在弹窗期间停走；与用户暂停共用 `OnIsPausedChanged` 统一钩子（冲突弹窗先 `PauseFromConflict()` 再 `EndModalFreeze()`，IsPaused 已 true → 冻结无缝续接为用户暂停）。接线：`ExtractFlow`/`CompressFlow` 冲突弹窗、`PasswordRetryLoop` 密码重试循环；所有冻结/解冻经 `DispatchIfNeeded` 或 UI dispatch 内调用。
  - **倒计时盒常显**：`ProgressWindow.OnOpened` 初始化倒计时（此前等首条进度报告才显示）；用户手动调整样式——`CountdownBox` Width 44→14、FontSize 13→18，后缀 `Progress_AutoCloseSuffix` FontSize 12→13。
  - **暂停按钮完成态隐藏**：`IsPauseButtonVisible` 在完成/失败/取消等终态为 false。
  - **状态行与布局修复**：① `EndPreparing` 回填 `WindowTitle`（修「准备中」阶段标题为空）；② 暂停前保存 `_statusBeforePause`、恢复时还原（修恢复后状态行卡「正在恢复」，删除原「正在恢复」硬赋值）；③ 删 `Width = 560` 硬编码（修窗口被压到过窄，恢复 XAML 声明宽度 800）；④ `CancelButton` 补 `Margin="8,0,0,0"`。
  - **AGENTS.md（用户手动）**：规则 0 补「回复用户的文本必须是中文，除非是引用的其他语言」；规则 1 补计划目录流转——执行计划前移入 `.omo/plans/进行中`，计划完成时移入 `.omo/plans/已完成`。
  - **测试**：Core **679 通过**/0 失败、Avalonia **248 通过**/0 失败（各 3 跳过）。

**2026-10-13** — 「测试压缩包」逐条目失败定位 + 测试/解压全流程列表播种 + 状态行去状态 emoji（实现 spec §12 Follow-up #6）
  - **引擎逐条目测试定位**：`ZipEngine.TestArchiveAsync` 逐条目 try/catch，成功报 `EntryStatus=Completed`、失败报 `Failed`+`EntryFailureReason`（`FailureReasonMapper`）并带 `EntryKey`、继续校验其余条目，整体返回有无失败；`TarGzEngine.TestArchiveAsync` TAR 循环 + GZ 单条目同构；`SevenZipEngine.TestArchiveAsync` 快路径 `Check()` 通过后逐条报 `Completed`（不再 O(n²)），**仅在校验失败时**逐条 `ExtractFile` 定位坏条目、无逐条失败时补一条整包失败。
  - **列表播种补全**：`MainWindowViewModel` 的 `TestArchive` 与 `ExtractArchiveHere`/`ExtractArchiveToName`/`ExtractTo`/`SmartExtract`（此前 `new ExtractService().ExtractAsync(...)` 直连、不播种）在操作内先 `ExtractFlow.TrySeedEntryItemsInBackground(ProgressWindow.CurrentVisible, ...)` 列出全部条目——修复这些入口「列表」模式全空（测试引擎此前也不上报逐条状态，故连渐进都无）。
  - **状态行去 emoji**：状态行左侧已有状态图标表意，去掉文案重复 emoji——`Status_TestOK`（✅）、`Status_TestFailed`（❌）、`Progress_Paused`（⏸），zh-CN/en/zh-TW 三语成对。
  - **测试**：新增 `Engines/ZipEngineTestArchiveLocalizationTests`（损坏 deflate 条目 → `False` + 单条 `Failed 'damaged.bin'` + 原因；健康包 → `True` + 逐条 `Completed`）。Core **670 通过**/3 跳过、UI **232 通过**/3 跳过。
  - **环境说明**：默认 `bin` 下 `MantisZip.ShellExt.dll` 被资源管理器加载占用，导致常规构建文件锁；本次以 `-p:BaseOutputPath=obj\altout\` 验证（编译/测试均通过），重启资源管理器即恢复。

**2026-10-13** — 进度窗口状态行下移可复制 + 失败明细红/黄分层 + 关闭链统一（自动按下 📌）+ 自动关闭倒计时 + 解压后置开关（实现 `progress-window-status-line` 计划 Task 1–11，Avalonia+Core）
  - **Core 失败原因通道**（Task 1/3/4）：`Abstractions/ArchiveEngine.cs` 新增 `EntryFailureReason` 枚举（`PermissionDenied`/`IoFailed`/`Other`，Core 只产事实类别，禁中文文案）+ `ArchiveProgress.EntryFailureReason?`；新增 `Utils/FailureReasonMapper.FromException`（异常→类别）；Zip/TarGz/SevenZip 三引擎 **24 处** `ArchiveEntryStatus.Failed` 埋点在同一 `ArchiveProgress` 初始化器内携带原因（`entry==null` 两处归 `Other` 并注记）；压缩端 `ZipEngine.ReadFileWithRetry`/`TarGzEngine.TarWriteFileWithRetry` 加 `out EntryFailureReason? skipReason`、跳过上报带原因；`ReadErrorHandler.FilterUnreadableFiles` 加 `onSkipped` 回调 + `CreateSkippedReporter`，补齐 7z/加密 ZIP 预检静默剔除缺口。
  - **失败明细红/黄分层**（Task 2/5）：新增 `Error_Reason_*`/`Progress_Failed_EntryFmt`/`Progress_Skipped_EntryFmt`/`Progress_ErrorSummary_More`/`Progress_AutoCloseSuffix`/`Settings_ProgressAutoCloseDelay` 等 **8 组三语 key**；`ProgressViewModel` 新增 `SkippedSummaryText`/`HasSkippedEntries`/`CombinedSummaryText`/`HasAnySummary`/`IsTestFlow` + 私有 `_failedEntries`/`_skippedEntries`/`_wholeArchiveError`，`CollectEntryOutcome`/`RebuildSummaryTexts`/`BuildSummaryText`（20 行上限 + `EntryKey` 去重 first-wins + 溢出行）——红段收 `Failed`、黄段只收带原因的 `Skipped`（不触发 `HasErrors`，D4/D5），`SetErrorSummary` 改写为整包头 + 重算。
  - **关闭链统一 + 自动按下 📌**（Task 6/7）：`ProgressWindow.AutoCloseOrWaitAsync(Action)` 删 `delayMs` 参数改读 `AppSettings.AutoCloseDelaySeconds`（收口 CLI 4 处 `2500`、主窗口/ExtractFlow `0`）；删除 `WaitForWindowCloseAsync`；`MainWindow.axaml.cs` `RunWithProgress` 闭包三段 catch（取消即时关窗、密码取消/异常写摘要并进等待）、删 `finally` 无条件关窗，`MainWindowViewModel` 新增 `PendingTestFlow`/`PendingCompletedCallback`/`LastProgressWindow`/`PendingExtractPostActions`；`TestArchive` 结果经完成回调写进窗口状态行/错误摘要并**移除测试失败模态框**；`ExtractFlow` 失败分支时序前移到等待之前、删 `finally` 关窗。
  - **XAML 重排**（Task 8/10）：`ProgressWindow.axaml` 行序互换（信息区上移 Row3、状态行下移 Row4、错误摘要 Row5 红/黄双框 + 复制按钮，7 行不变）；状态行左侧新增**状态图标**（`ProgressStatusKind` 六态 → `StatusIconKey`/`StatusBrushKey`，`GeometryResourceConverter`/`BrushResourceConverter`）；按钮行 Column1 增倒计时控件（`CountdownBox` + `Progress_AutoCloseSuffix`）；code-behind 加状态行/摘要复制处理器 + 倒计时编辑态状态机（聚焦冻结/Enter 提交/Esc 回退/失焦提交）。
  - **设置 + 后置开关**（Task 9/11）：`AppSettings.AutoCloseDelaySeconds`（默认 3、0–60 clamp）+ 设置窗口外观页小节；`ProgressViewModel.SetExtractPostActions`（能力位 + 初值镜像/种子）+ `ProgressWindow.SetExtractPostActions`/`OpenFolderAfterExtractValue`/`DeleteArchiveAfterExtractValue`；六个主窗口解压流程设置 `PendingExtractPostActions` 并回读窗口最终值（回退弹窗选择/设置）；`ExtractFlow` 结果记录加 `OpenFolderAfterExtract`/`DeleteArchiveAfterExtract` + `allowDeleteArchive` 参数（拖拽藏🗑）；CLI 解压只显示🗑、删包时序挪到关窗后（`succeededArchives` + close 回调内删包）。
  - **顺带修复既有崩溃**：`Core/Utils/ProgressDisplayCalculator.MiddleEllipsis` 在「首段短于 `maxLength/4` 且骨架超长」时 `first[..maxLength/4]` Substring 越界抛 `ArgumentOutOfRangeException`，于解压含超长路径条目（`UpsertParallelBatch` 渲染并行行）时 UI 线程未捕获异常 → **进程退出**；两处取子串夹紧到实际长度。
  - **验证**：`dotnet build` 0 错误；Core **668 通过**/3 跳过（+`FailureReasonMapperTests` 3 / `ReadErrorHandlerSkipReasonTests` 2 / `MiddleEllipsis` 回归 2）；UI **231 通过**/3 跳过（+`ProgressViewModelTests` 聚合/状态机/后置开关 21、`ProgressWindowXamlTests` +2、`CountdownParserTests` 10）；静态门禁：24/24 `Failed` 埋点带原因、`AutoCloseOrWaitAsync((2500|0),` 0 命中、`WaitForWindowCloseAsync` 0 命中、原生 picker 未新增。**GUI 人工验收（12 条）待做**。
  - **修复既有 bug（方案 A）**：CLI/右键解压对**非加密包**误报「密码匹配」——`PasswordService.QuickVerifyPassword` 在包无加密条目时对任意密码返回 `true`，`ResolveCliPassword` 据此返回密码 → 批处理行点亮只应在加密包出现的 🔑 徽标。新增 `PasswordService.HasEncryptedEntries(archivePath, engine, password?)`（ZIP 查 `IsEncrypted`、7z 查 `Encrypted`，检测异常保守视为加密），`ResolveCliPassword` 先判是否含加密条目、非加密直接返回 `null`；新增回归测试 `PasswordServiceEncryptionTests`。主窗口密码流程不受影响（未改 `QuickVerifyPassword` 语义/`TryMatchPasswordEx`）。
**2026-10-13** — 帮助窗全面 Markdown 化 + 问号图标 + 章节留白（Avalonia）
  - **背景**：上一步已把 4 个帮助弹窗统一迁移到可复用外壳 `HelpDialog`，但正文仍是手写卡片 `UserControl`（改文案要动 XAML），且压缩加速帮助的正文内容仍描述已废弃的四模式。
  - **Markdown 驱动**：新增可复用 `Dialogs/MarkdownHelpContent.axaml(.cs)` —— `new MarkdownHelpContent(LocalizationManager.T("Xxx_Markdown"))`，把本地化 Markdown 交给既有 `Services/MarkdownPreviewBuilder.Build()`（Markdig AST → 原生控件树）渲染（标题/列表/表格/代码块/引用块/粗斜体；段落为 `SelectableTextBlock`，文本可选中复制）；含 `x:Class` 必要的公共无参构造。4 个帮助全部改用之：
    - **压缩加速帮助**（`AdaptiveHelp_Markdown`）：重写为当前三开关模型（自适应压缩 / 魔数检测 / 多线程压缩）+ 组合提示引用块——**替换**旧四模式文案（`Adaptive_Help_Disabled_*`/`Basic_*`/`Smart_*`/`MultiThreaded_*`/`Intro`/`Title` 共 11 键）；窗口标题 `AdaptiveHelp_Title` = 压缩加速说明。
    - **并行解压帮助**（`ParallelHelp_Markdown`）：3 章节（并行解压 / 智能并行度 / 大包预测试），替换 `HelpSection_*` + `ParallelHelp_*Section`。
    - **密码管理器帮助**（`PasswordHelp_Markdown`）：Glob/Regex **表格** + 示例列表 + 匹配执行逻辑有序列表（`|` 符号用 `\|` 转义；正则示例用行内代码避免转义问题），替换 `PwdHelp_Glob_*`/`Regex_*`/`Match_*`/`Intro`/`Section_Title` 约 40 键。
    - **日志隐私帮助**（`LogPrivacyHelp_Markdown`）：列表（4 模式）+ 前后段落，替换 `_Intro`/`_Mode_*`/`_What`/`_WhatNot`。
    - 删除 4 个旧卡片 `UserControl`（各 `.axaml` + `.axaml.cs`）；调用点（`SettingsWindow`×2 / `PasswordManagerWindow` / `SettingsWindowViewModel` / `MainWindow` 调试菜单）全部改 `MarkdownHelpContent`；保留各窗标题/关闭文案/尺寸。翻译**逐字沿用**现有三语文案。
  - **问号图标**：压缩加速 + 并行解压帮助按钮的纯文本 `Content="?"` 改为 `<PathIcon Data="{StaticResource IconQuestion}"/>`（`IconQuestion` 已存在于 `AppIcons.axaml`；密码管理器按钮早已在用）；同时移除密码帮助按钮内**历史遗留的重复 `TextBlock Text="?"`**（图标 + 文本 = 双问号）。压缩加速帮助按钮的**硬编码中文 `ToolTip.Tip`** 改为绑定 VM 新属性 `AdaptiveHelpButtonText`（复用 `AdaptiveHelp_Title`，随语言刷新，遵守规则 13）。
  - **章节留白**：`MarkdownPreviewBuilder.Build` 原先所有块统一 4px 间距导致正文与下一标题粘连；现对**非首个块的 `HeadingBlock`** 加 `Margin(0,14,0,0)`（首块标题不留白）——帮助窗与 Markdown 文件预览共享该 builder，故预览一并改善。
  - **AGENTS.md**：规则 17 更新（Markdown 驱动为当前唯一在用内容方式、`AVLN3000` 公共无参构造注意、`x:Class` 类型必须有无参构造）；日志隐私段落 Key files 引用由已删的 `LogPrivacyHelpContent` 改为 `MarkdownHelpContent` + `LogPrivacyHelp_Markdown`。
  - **测试**：`HelpDialogRenderTests` 更新为断言 3 个 Markdown key 存在且真实渲染 + 注入引用相等；新增 `MarkdownPreviewBuilderTests`（非首块标题有顶部留白、首块无）。**验证**：`--no-incremental` 干净重建 0 错误；Avalonia 218 / 0 / 3；Core 670 / 0 / 3；三语 JSON 合法、key 集一致、无残留旧引用。
  - **过程记录**：中途用 PowerShell `[regex]::Replace` 改 JSON 时，替换串里的 `$`（Markdown 含 `^...$`）被当成正则组引用，写坏 `strings.zh-CN.json`（行数翻倍）；`git checkout` 恢复后用 `edit` 工具重做，三语均合法。

**2026-10-13** — 根治可复用帮助弹窗空白 + 全部帮助弹窗迁移到 `HelpDialog` 外壳（Avalonia）
  - **现象**：设置窗口「压缩 → 加速」页的 `[?]`「自适应压缩级别介绍」弹窗**整窗空白**（只剩「关闭」按钮）。
  - **根因（无头测试复现确认）**：通用外壳 `Dialogs/HelpDialog.axaml(.cs)` 把内容绑到 `<ContentPresenter Content="{Binding HelpContent}"/>`、标题绑到 `Title="{Binding HelpTitle}"`，但 `HelpTitle`/`HelpContent` 是**普通自动属性**，`HelpDialog` 在**构造函数内**就 `DataContext = this`（此刻二者为 null）；调用方随后用对象初始化器赋值，因**无 `INotifyPropertyChanged`** 绑定不重算 → 内容/标题恒空。解压端 `ParallelExtractHelpDialog` 正常，是因为它是**自包含 Window**、在构造函数内 `DataContext = this` **之前**就给所有文案属性赋了值。
  - **根治外壳**：`HelpDialog` 改为构造函数注入 `public HelpDialog(string title, object? content, string? closeText = null)`，在 `InitializeComponent()`/`DataContext = this` **之前**赋值，三个属性改**只读**（`{ get; }`）——从构造上杜绝时序坑；`CloseText` 缺省取 `MsgBox_Close`。消费者用对象初始化器覆盖 `Width`/`Height` 保持各自尺寸。
  - **隐藏坑 `AVLN3000`**：Avalonia XAML 编译器要求带 `x:Class` 的类型必须具备**公共无参构造**，否则 `AVLN3000: Unable to find public constructor`（增量构建会**掩盖**它——XAML 未重编，运行期改为大面积 `XamlLoadException: No precompiled XAML found for …`，实测一次 28 个不相关用例连锁失败）。故补 `public HelpDialog() : this(string.Empty, null) { }` 并注释说明（仅供编译期/设计器）。
  - **统一迁移到外壳**（内容原样搬进 `UserControl`）：新建 `ParallelExtractHelpContent`（3 章节卡，绑定 WinTitle/EnableSection*/SmartSection*/PreTestSection*）、`PasswordHelpContent`（Glob/Regex/Match 全部绑定）、`LogPrivacyHelpContent`（WinTitle/Intro/Mode*/What*），均镜像 `AdaptiveHelpContent` 模式（`x:CompileBindings="False"` + `ScrollViewer` + 只读 `=> LocalizationManager.T()` 属性 + `DataContext = this`）；`AdaptiveHelpContent` 直接复用。**删除** 3 个一次性 Window（`ParallelExtractHelpDialog`/`PasswordHelpDialog`/`LogPrivacyHelpDialog` 各 .axaml + .axaml.cs）。**调用点改写** 5 处：`SettingsWindow`（并行解压帮助 `ShowParallelHelpRequested` + `OnAdaptiveHelpClick`）、`PasswordManagerWindow.OnHelpClick`、`SettingsWindowViewModel.OpenLogPrivacyHelp`、`MainWindow.TestWindow_Click` 调试菜单两 arm —— 关闭文案（`MsgBox_Close`/`PwdHelp_Close`/`Settings_Debug_LogPrivacyHelp_Close`）与窗口尺寸（520×460 / 560×500 / 520×500）逐一保留。
  - **AGENTS.md**：新增**规则 17「帮助/介绍弹窗必须复用 HelpDialog 外壳」**（含禁令、用法、根因防护说明、已迁移消费者、回归测试指引）；更新日志隐私的 Key files 引用（`LogPrivacyHelpDialog` → `LogPrivacyHelpContent` + `HelpDialog`）。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/HelpDialogRenderTests.cs`（无头 `[AvaloniaFact]`）：断言注入的 content 对象**引用相等**地进入 `ContentPresenter`，且本地化标题文本真实渲染（`Adaptive_Help_Title` / `ParallelHelp_Title`）。
  - **验证**：`dotnet build --no-incremental`（UI + 测试工程）0 错误；Avalonia **216 通过 / 0 失败 / 3 跳过**（基线 214 + 新 2）；Core **670 通过 / 0 失败 / 3 跳过**；本地化三语文件零改动；无遗留被删类型引用。**未改自适应帮助正文**（旧四模式文案 → 三开关，另立后续任务）。

**2026-10-13** — 进度窗口显示偏好持久化 + 移除内容模式自动切换（Avalonia）
  - **背景**：进度窗口有两组三选 RadioButton——**内容模式**（简约/详细/列表，`ProgressContentMode`）与**信息量分级**（少/中/完整，`ProgressInfoDensity`）。两者原本每次都重置为硬编码默认（Simple / Medium），用户无法「记住上次选择」；且内容模式存在一处自动切换。
  - **移除自动切换**：`ProgressViewModel.UpsertParallelBatch` 末尾原先在「首个并行批次行出现且当前为简约」时自动切到「详细」；按用户要求**删除**该逻辑，内容模式此后**仅**由用户点选切换（处于简约时并行批次不再自动展示详细通道行）。
  - **持久化**：`AppSettings` 新增 `ProgressContentMode`（`"simple"/"detailed"/"list"`，默认 `"detailed"`）与 `ProgressInfoDensity`（`"minimal"/"medium"/"full"`，默认 `"medium"`）；`ProgressWindow` 构造函数 `AppSettings.Load()` 后写入 `_vm.ContentMode`/`_vm.InfoDensity`（在 `ApplyInfoDensity()` 之前，保证批列表高度按持久化分级计算），6 个 RadioButton 的 Click 处理器内 `SaveDisplayPreferences()` 只改这两个字段再 `Save()`（不触碰其它设置）。新增 `ProgressDisplayModeParser`（`Models/ProgressDisplayMode.cs`，静态）承载枚举 ↔ 字符串的双向映射与未知/空值回退默认，便于单测。**刻意的边界**：VM 自身不读写 AppSettings，保持 `new ProgressViewModel()` 的单测确定性（读写只在窗口 code-behind）。
  - **默认值变更**：内容模式默认 `Simple → Detailed`（信息量仍 `Medium`），即首次运行/未设置时打开即「详细 / 中」。
  - **XAML**：信息量三选去掉硬编码 `IsChecked="True"`（中档），改为单向绑定 `IsMinimalDensity`/`IsMediumDensity`/`IsFullDensity`（与内容模式组 `IsSimpleMode`/… 写法一致），使持久化值与程序化切换时单选项正确高亮。
  - **未加设置窗口 UI 项**（按用户要求：只「记住上次选择」）。
  - **测试**：新增 `ProgressDisplayModeParserTests`（+14：三枚举往返 + 未知/空值回退 + AppSettings 默认值）；`ProgressViewModelTests.ContentMode_ExposesThreeModes` 默认断言改 Detailed；`ProgressWindowBatchLogicTests.FirstBatchArrival_AutoSwitchesToDetailedOnlyFromSimple` 改写为 `FirstBatchArrival_DoesNotAutoSwitchContentMode`。**验证**：Core 670 通过 / 0 失败 / 3 跳过；Avalonia 214 通过 / 0 失败 / 3 跳过；UI.Avalonia 构建 0 错误。

**2026-10-13** — 修复进度窗口在连续跳过/失败时冻结（Avalonia + Core）
  - **现象**：解压/压缩时若连续出现大量「跳过」条目（如解压到已存在目录且冲突策略=跳过），进度条与文本长时间不更新，窗口看似卡死（「已用时间」仍每秒走字，其余全部冻结）。
  - **根因**：跳过/失败条目**只**上报逐条目终态报告（`new ArchiveProgress { EntryKey, EntryStatus = Skipped/Failed, FileTotalBytes }`，不带 `PercentComplete`/`CurrentFile`/字节等字段），而 `ProgressViewModel.SetProgress`（`ProgressViewModel.cs` 早返回分支）对 `EntryStatus && EntryKey` 的报告直接 `UpdateEntryStatus(...)` 后 `return`——设计上为「逐条目终态独立通道，不参与百分比/速度/ETA/字节/计数计算」。于是连续跳过/失败期间主进度一次都不刷新。
  - **修复（方案 A：引擎侧补发常规报告）**：在每个跳过/失败站点于原有终态报告之后**再补发一条常规进度报告**（无 `EntryStatus`），驱动主进度分支。
    - `ZipEngine`（字节基准百分比）：跳过/失败均把该条目字节计入 `processedBytes`（跳过原本已计入；失败本次新增）后上报 `PercentComplete = processedBytes/totalBytes*100`；顺序解压 `TotalFiles = entries.Count`、过滤解压 `TotalFiles = filteredEntries.Count`、压缩跳过用独立 `skippedBytes` 累计（**压缩率仍按实际压缩字节计算，不被跳过污染**）。共 5 跳过 + 12 失败站点（`ExtractAsyncSequential`/`ExtractAsyncParallel`/`ExtractEntriesAsyncSequential`/`ExtractEntriesAsyncParallel` + `CompressAsync`）。
    - `SevenZipEngine`（文件计数基准百分比）：新增 `handledFiles`（`ExtractAsync`）/`handled`（`ExtractEntriesAsync`）计数「成功+跳过+失败」，百分比分子改用它（`ProcessedFiles` 仍只计成功）；跳过/失败分支 `handled*++` + `processedBytes += entrySize` + 补发报告。共 2 跳过 + 4 失败站点。
    - 并行路径：在 `lock (syncLock)` 内累加共享 `processedBytes` 并读取快照，报告镜像现有批次字段（`BatchIndex`/`BatchCount`/`BatchProcessedBytes`/`BatchTotalBytes`/`BatchPercentComplete`/`BatchProcessedFiles`/`BatchTotalFiles`）。
    - **口径**：跳过/失败**计入进度分子**（推动进度条）但**不计入「已处理」（`ProcessedFiles`）**——符合用户确认口径。`TarGzEngine` 无需改动（其逐文件百分比报告在冲突判定之前发出，跳过/失败均已刷新）。
  - **测试**：Core +4——`ZipEngineTests.ExtractAsync_ConsecutiveSkips_EmitsMainProgressPerFile`、`ZipEngineTests.ExtractAsync_AllFailures_EmitsMainProgressPerFile`（目标目录预建同名**目录**使 `File.Create` 确定性抛 IO 异常）、`SevenZipEngineTests.ExtractAsync_ConsecutiveSkips_EmitsMainProgressPerFile`（+ 复用的有序进度收集器）。断言：每个跳过/失败条目产生一条非终态主进度报告、`PercentComplete` 单调不减、收尾 100、`ProcessedFiles` 恒 0。**验证**：Core 670 通过 / 0 失败 / 3 跳过；Avalonia 200 通过 / 0 失败 / 3 跳过；Core + UI.Avalonia 构建 0 错误。

**2026-10-13** — UI 控件测试窗口补充缺失控件变体 + 修复 AVLN5001 弃用警告（开发者诊断工具，规则 13 豁免本地化）
  - **补充 7 区块**（`Views/UiTestWindow.axaml`）：① PathIcon 尺寸矩阵（同一 Geometry 在 10/11/12/13/14/16/22/24/64px 下的渲染，左组显式 `Foreground` vs 右组不设的继承陷阱对比）；② 图标+文字组合按钮（Button Content 嵌套 StackPanel + 14px PathIcon，含禁用态）；③ 带 Command 按钮（`RelayCommand` 绑定 + 快捷键提示）；④ ComboBox ItemTemplate（自定义项模板 PathIcon + TextBlock）；⑤ ToggleIconBox（规则 4 类样式，开/开硬编码/关硬编码/隐藏 4 态 + `BoolToToggleBgBrushConverter`）；⑥ TabItemExtensions.TabIcon（附加属性页签头图标）；⑦ Image Stretch 模式对比（Uniform/Fill/None，120×120 容器）。DataGrid 增图标列（`DataGridTemplateColumn`）+ `SortMemberPath` + `CanUserSortColumns="True"`。
  - **ViewModel**（`ViewModels/UiTestViewModel.cs`）：新增 `CommandButtonText`/`ToggleIconBool` 属性 + `TestCommand` RelayCommand（执行后回填当前时间戳验证命令绑定）。
  - **警告修复**：`NumericUpDown.Watermark`（Avalonia 12 弃用）→ `PlaceholderText`，消除 AVLN5001。
  - **验证**：构建 0 错误 0 警告；新增区块均带中文注释（规则 14）+ 全主题资源键无硬编码色（规则 4）；窗口级 `BoolToToggleBgBrushConverter` 资源声明与 `MainWindow.axaml` 同模式。

**2026-10-13** — SixLabors.ImageSharp 社区许可证配置（依赖/许可管理）
  - **背景**：ImageSharp 4.1.3 起构建期强制校验许可证，无 key 时 Debug 降级为警告、Release 直接失败（`.targets` 的 `ContinueOnError="$(Configuration.StartsWith('Debug'))"`）。曾评估三方案——降级 3.2.0（无效，v3 线自 3.2.0 起同样强制）、替换 SkiaSharp（TGA 无 codec + APNG 帧延迟元数据不覆盖）、社区许可证（改动最小、免费、保留 4.1.3 漏洞全清）。
  - **实施**：`licensing.sixlabors.com` 以 OpenSource 类别申请（assembly-scoped key，绑定 `MantisZip.UI.Avalonia`）；`sixlabors.lic` 置于 `src/MantisZip.UI.Avalonia/` 并随仓库提交（2026-10-09 官方新政策明确允许 assembly-scoped 社区 key 公开提交）；`MantisZip.UI.Avalonia.csproj` 新增 `<SixLaborsLicenseFile>` 显式指向该文件（默认递归搜索在部分场景未命中）。
  - **验证**：`dotnet build` 0 错误，4 条 ImageSharp 许可证警告全部消除。

**2026-10-13** — 进度窗口字节埋点全格式生效 + 语言即时刷新（Avalonia + Core，[progress-window-bytes-i18n.md](../.omo/plans/已完成/progress-window-bytes-i18n.md) 任务 1–7）
  - **字节埋点全格式（Core）**：`SevenZipEngine` 全路径填充 `ArchiveProgress.ProcessedBytes`/`TotalBytes`——`ExtractAsync`/`ExtractEntriesAsync` 用真实写入字节（跳过条目 `processedBytes += entry.Size` 计入，回调值 `processedBytes + Math.Min(bytesWritten, entrySize)` 钳制防回退，最终报告强制 `Processed == Total`）；`CompressAsync`/`AddToArchiveAsync` 用百分比推算 `totalSourceBytes × accumulatedPercent / 100`（新增 `SumSourceFileSizes`，`totalSourceBytes` 声明提前出 `using` 作用域供最终报告用）；`DeleteEntriesAsync` 三段单调映射（提取段 `extractPct = pct × 0.5`、重打包段 `50 + 0.5p`，字节从映射后 percent 重算）。`TarGzEngine` 解压以压缩流 `Position` 为字节进度（tar 分支 `TotalBytes = inputStream.Length`）、gz 分支两处 `CopyTo` 改手动缓冲循环按 `Position / gzLen` 报告；压缩侧新增 `Core/Utils/ReadProgressStream.cs`（`WriteProgressStream` 镜像，`Read`/`ReadAsync` 累加已读字节回调；**保持可寻**（`CanSeek`/`Seek`/`Position`/`Length` 代理内层）以规避 `TarWriter.Write` 无显式 size 时的 "Seekable stream is required" 异常），经 `TarWriteFileWithRetry` 新增 `onRead` 形参接入 tar 多文件循环（tar percent 仍为文件计数基准，字节独立上报），gz 单文件分支按 byte 基准报 percent（新增 `SafeFileSize` 辅助）。
  - **同步报告根治字节回退**：`AttachCompressorProgress` 由事件内 `System.Progress<T>` 异步派发改**同步 `progress.Report`**（异步派发使低百分比回调晚于最终 100% 报告到达，实测 `ProcessedBytes` 回退 `98304 → 81592`），并新增 `percentBase`/`percentScale` 形参承载删除重打包段的 `50 + 0.5p` 映射（替代原 `new Progress<>` 包装）。
  - **语言即时刷新（Avalonia）**：`ProgressViewModel` ctor 抽取 `FillLocalizedStrings()`（49 键）并订阅 `LocalizationManager.CultureChanged`（`EventHandler`，处理器 `OnCultureChanged(object? sender, EventArgs e)`，不 dispatch，参照 `PreviewViewModel`）；`OnCultureChanged` 重灌静态文案 + `OnPropertyChanged(nameof(LocalizedStrings))`，并按缓存字段（`_lastSpeedBytesPerSec`/`_lastEtaSeconds`/`_lastFileCountCurrent·Total·IsBatch`）重渲速度/剩余时间/文件计数/批次序号/统计栏/统计卡短标签（空值守卫不把未上报项填成 0）。新增 `public void DetachLocalization()` 退订；`ProgressWindow.OnClosed` 在 `_vm.PauseEvent.Set()` 后调用（修复全仓首个 `CultureChanged -=` 泄漏闭环）。
  - **计划/文档回写**：`progress-window-prototype-alignment.md` Deferred #2/#3 由「已转入」改「已实施」；`docs/PLAN.md` 本计划行状态 → ✅已完 + 交付说明。
  - **验证**：`lsp_diagnostics` 不可用（本机未装 C# LSP，`csharp: missing`），以 `dotnet build` 0 错误为等价门控；Core **667 通过 / 0 失败 / 3 跳过**（+6 字节单调断言：7z ExtractAsync/CompressAsync/DeleteEntriesAsync + TarGz ExtractAsync/CompressAsync/gz roundtrip），Avalonia **200 通过 / 0 失败 / 3 跳过**（+2：`CultureChanged_RefreshesLocalizedStrings`/`DetachLocalization_PreventsCultureChangedRefresh`）；两处测试均改为同步 `IProgress`（刻意不用 `System.Progress<T>`，其线程池异步派发会打乱字节单调性断言顺序）。

**2026-10-12** — 计划文档状态整理：2 个已实施计划移入「已完成」（计划类，规则 1 同步）
  - **移目录**：`progress-stats-cards-three-row.md`（2026-10-09 已实施：VM 5 新字段 + 3 累加器 + `DashBrushConverter` 动态格 5 处 + 5 卡三行 XAML + 7 单测）、`progress-window-enhancement.md`（T1–T9 已实施：路径/文件名分离、实时统计栏、时间/ETA、ZIP 并行批次详细行、批处理密码徽标、`PasswordRetryLoop` 兜底，计算逻辑抽 Core `ProgressDisplayCalculator`；UI 部分已被 prototype-alignment 推翻重做，F3 并入对齐计划收口，本计划无剩余独立任务）由 `.omo/plans/未开始/` 移至 `.omo/plans/已完成/`，头部补/改 ✅ 已实施状态行（enhancement 为新增效力状态块）。
  - **状态行修正（2 个既有已完成计划此前误留「待实施」）**：`progress-window-channel-info.md`、`progress-file-compression-ratio.md` 头部状态改 ✅ 已实施（2026-10-10 落地）。
  - **docs/PLAN.md 同步**：删除 enhancement / stats-cards 两行 P2 登记；执行顺序注记改 4 项依赖链（enhancement 标注已完成、时间估算已按简单实时速度方案落地，`progress-bar-segments` 直接在现有布局上做）；最后更新日期 → 2026-10-12。
  - **docs/PROGRESS.md 同步**：【历史设计方案索引】按从新到旧新增 2 行（stats-cards、enhancement，实现版本均「未发布」）。
  - **断链修复（仅本次移动产生）**：本文档 2 处 stats-cards 计划链接、`docs/prototypes/progress-stats-cards-three-row.html` 归属路径、`progress-window-prototype-alignment.md` 内 2 处对 enhancement 的相对链接、enhancement 计划内 2 处对 alignment 的相对链接；正文历史条目中的路径提及（release 纪律/勾选状态/v2 重写记录等 enhancement、smart-parallel）按惯例不追改——历史移动造成的旧断链（smart-parallel/channel-info/compression-ratio 等）同样不回改。
  - **边界（保持「未开始」不动）**：`progress-window-prototype-alignment.md`（T1–T11 完成但 F3 余 6 项人眼验收）、`progress-window-status-line.md`/`progress-bar-segments.md`/`progress-window-bytes-i18n.md`（代码核实未实施）、`skeleton-progress-counter.md`（预览骨架屏子系统，非 ProgressWindow 范畴）。

**2026-10-12** — 依赖安全升级（ImageSharp 3.1.5 → 4.1.3 + SQLitePCLRaw 原生库覆盖）
  - **ImageSharp 3.1.5 → 4.1.3**（直接依赖，用于 TGA/APNG 预览解码不可信内容）：3.1.5 命中 **4 High + 3 Moderate**（含 `GHSA-2cmq-823j-5qj8` GIF 越界写 CVE-2025-27598、`j3p4`/`j9gm`/`jjfr` High、`rxmq`/`gwg2`/`wmxv` Moderate）。实测（NuGet 审计 DB）：3.1.12 / 3.2.0 仅清 High、仍留 `gwg2`（Moderate）；唯 **4.1.3 全清**。4.1.3 编译通过（现有 APNG/TGA 用法兼容）；许可证不变（Six Labors Split License）。
  - **`SQLitePCLRaw.lib.e_sqlite3` 2.1.11 → 3.53.3**（`MantisZip.Core` / UI 经 Microsoft.Data.Sqlite 传递）：2.1.11 捆绑 SQLite < 3.50.2（CVE-2025-6965 内存损坏，`GHSA-2m69-gcr7-jv3q`）。Microsoft.Data.Sqlite 10.0.8 仍钉 2.1.11，故在 Core/UI 显式覆盖**仅原生库包**（e_sqlite3 ABI 稳定；managed `provider`/`core`/`bundle` 维持 2.1.11 不动）。运行时冒烟：新原生库可加载、`sqlite_version ≥ 3.50.2`、建表/查询正常。
  - **验证**：`dotnet list package --vulnerable` 两项目均**清零**；Core 构建 0 错、全量 **655 通过**；UI 构建 0 错、Avalonia **182 通过**（5 既有 `PreviewWebViewLazyInitTests` 缺夹具失败）。

**2026-10-12** — 修复整数型 NumericUpDown 可输入小数（全局 `.intOnly` 类样式）
  - **缺陷**：所有「线程数 / 并行压缩组数」数字框（设置窗口 SSD/HDD/手动线程数 ×3、解压对话框 ×3、压缩对话框并行组数 ×1，共 7 处）均可输入小数（如 8.5）——Avalonia `NumericUpDown` 默认 `ParsingNumberStyle=NumberStyles.Any`，绑定到 `int` 属性也拦不住（UI 显示 8.5、写回 `int` 才截断，具误导；压缩组数 code-behind 为 `(int)v` 截断）。
  - **修复**：`App.axaml` 新增 `Style Selector="NumericUpDown.intOnly"`（`ParsingNumberStyle=Integer` + `FormatString="{}{0:0}"`），7 处挂 `Classes="intOnly"`。边界：整数样式阻止小数被解析/提交为值，但输入过程中 "." 字符仍可能瞬时可见（Avalonia 对 NumericUpDown 输入框不做按键级过滤；如要彻底拒收字符需额外输入拦截，本次不做）。
  - **验证**：构建 0 错误。

**2026-10-12** — 智能并行解压（全局开关 + SSD/HDD 智能度 + 大包预测试，Avalonia + Core）
  - **计划迁移**：[smart-parallel-extract.md](../.omo/plans/已完成/smart-parallel-extract.md) 由「未开始」移至「已完成」（11 Task 全部落地）。
  - **Core 决策链**：`ParallelDegreeResolver.ResolveAsync` 5 步——①调用方覆盖（clamp 1-16）②全局关→1 ③智能关→`ManualDegree`/ProcessorCount ④智能开+≥1GB+预测试开→`ParallelDegreeOptimizer.FindOptimalDegreeAsync` ⑤磁盘默认 SSD 12/HDD 8/Unknown→min(CPU,12)；`ParallelExtractSettings` record 快照由调用方注入（Core 不依赖 UI AppSettings）。
  - **UI 接线**：`ExtractFlow.ExtractAsync` 把对话框值作 `callerDegree`（不再直读 AppSettings），解析结果写 `ArchiveOptions.ParallelExtractDegree` 与进度窗口显示（`ResolveDisplayParallelDegree` 二参改为「resolver 结果」语义，CLI 无 resolver 路径仍回落 AppSettings）；`SelectedItemsExtractService.ExtractEntriesAsync` 同接线（callerDegree=null）。预测试状态占位 `STATUS_TESTING_PARALLEL_DEGREE` 经新增 `PreTestStatusLocalizingProgress`（同步转发 `IProgress`，不引入 SynchronizationContext 调度）替换为本地化文案 `Status_TestingParallelDegree`。
  - **设置 UI**：`SettingsWindow` 解压 Tab 新增并行解压卡片（`EnableParallelExtract`/`SmartParallelDegree`/`SmartSsdDegree`/`SmartHddDegree`/`LargeArchivePreTest` 五开关，SSD/HDD NumericUpDown 显式 `Mode=TwoWay`，预测试随智能隐藏——规则 6，`IsPreTestVisible` 集中通知）+ `[?]` → `ParallelExtractHelpDialog`（3 章节，标题本地化）；`SettingsWindowViewModel` 新增 5 属性 + `ShowParallelHelpCommand`/`ShowParallelHelpRequested` + 6 文本属性 + `OnCultureChanged` 通知。
  - **解压对话框**：`ExtractSettingsViewModel._parallelExtractDegree` 默认 `Environment.ProcessorCount` → `0`（=自动），不再从 `AppSettings.ParallelExtractDegree` 读取（该值仅作 resolver 步骤 3 的 `ManualDegree` 回退）；`ExtractSettingsWindow.axaml` NumericUpDown `Minimum=0` + 提示改绑 `Extract_ParallelDegreeAutoHint`。
  - **本地化**：三语新增 `Settings_EnableParallelExtract` 等 15 key + `HelpSection_*` 3 + `Settings_ParallelExtractTitle` + `Status_TestingParallelDegree` + `Extract_ParallelDegreeAutoHint`（三语 key 集一致 1288/1288/1288）；zh-TW 术语对齐（智慧/序列/壓縮檔/最佳）。
  - **验证**：构建 0 错误（UI 输出目录被 Explorer 锁 `MantisZip.ShellExt.dll`，改用隔离输出目录验证）；`ExtractParallelDegreeWiringTests` 7/7（6 源码守卫 + 1 行为）；Core 655 通过/3 跳过；Avalonia 181 通过/5 预存失败（`PreviewWebViewLazyInitTests` 缺夹具 `/TestPreview/*.zip`）/3 跳过。**GUI 手测待实机**（卡片交互 / ≥1GB 触发预测试 / 临时目录清理）。
  - **UI 迭代（同日）**：① 设置窗口解压主 Tab 拆为「通用 / 并行解压」两个子 Tab（仿压缩主 Tab）；② 并行卡片新增「手动线程数」（智能关闭时显示，读写 `AppSettings.ParallelExtractDegree`），SSD/HDD 输入框加宽 80→120 防数字不可见；③ 解压对话框新增「并行解压」子 Tab（与设置对称），`ExtractSettingsViewModel` 新增 6 个并行属性（初值读设置、**不回写**）+ `BuildParallelSettings()` 快照；④ `ExtractFlow.ExtractAsync` 末参由 `int? parallelExtractDegree` 升级为 `ParallelExtractSettings? parallelOverride`（快照优先，null → AppSettings；`callerDegree` 不再使用），`MainWindow.axaml.cs` 回调与 `MainWindowViewModel.ExtractArchive` 传递快照；⑤ 三语新增 `Settings_ExtractTab_General`/`Settings_ExtractTab_Parallel`/`Extract_ParallelNotSavedHint`，设置/对话框手动线程数复用既有 `Settings_ManualDegreeLabel`/`Hint`。守卫测试重构为 7 源码守卫 + 1 行为（含对话框镜像不回写断言）；Avalonia 182 通过 / Core 655 通过。⑥ 两个「并行解压」子 Tab（设置窗口 + 解压对话框）改名「加速」（共享 key `Settings_ExtractTab_Parallel` 值改，三语：加速 / Speed Up / 加速），图标统一为 `IconLightning`（现有图标无火箭/速度表，闪电为最贴切的加速语义）。⑦ 压缩端「自适应」子 Tab 也统一为「加速」+ `IconLightning`（key `Settings_Compress_Tab_Adaptive` 值改，三语：加速 / Speed Up / 加速）。
  - **开发者诊断（同日）**：`UiTestWindow` 新增「NumericUpDown 样式大全」区块（18 变体：滚轮左/右、隐藏滚轮、小数步进、禁用滚轮、整控件禁用、水印、文本左/右/居中、越界钳制、千分位/两位小数/带单位格式串、步进 5、窄 80/宽 200、显式主题色）供统一风格选型。背景：Avalonia 的 `NumericUpDown` 是自带 Fluent 滚轮的独立模板控件，不继承本项目对 `TextBox` 的全局样式，外观需单独定调（`ShowUpDown` 为 WPF 专有属性，Avalonia 无）。同页另新增「数字输入替代方案」区块（`MaskedTextBox` 数字掩码 / `ButtonSpinner`+`TextBox` 自组 / `TextBox`+`TextInput` 数字过滤（code-behind）/ `ComboBox` 预设值 / `Slider`+回显）横向对比；`RangeSlider`（Avalonia.Labs）与 FluentAvalonia `NumberBox` 均未引入。

**2026-10-12** — ZIP 总大小超 4GB 自动禁用多线程压缩（Avalonia）
  - **背景**：ZIP32 格式上限 ~4GB，`ZipEngine.IsMultiThreadedEligible` 在总量超 `uint.MaxValue-1` 时整体回退串行，但压缩对话框 UI 不知情——用户勾选「多线程」实际无效。
  - **实现**：`DynamicFormatOptionsPanel` 新增 `MaxZip32Size` 阈值 + `UpdateTotalSourceSize(long)`（进入超限：记住勾选态 → 取消勾选 → 禁用复选框 → 显示提示 → 隐藏组数面板；退出恢复），`MultiThreadedCompression` getter 超限恒 false，`ZipMtOverLimitHint` 提示文案（`FormatOptions_ZIP_MultiThreadOver4Gb`，三语文件头插入）。
  - **接线**：`CompressSettingsWindow.OnViewModelPropertyChanged` 监听 `PreviewRoot`/`OutputMode` → `UpdateZipMultiThreadAvailability()`；Manual/Combined 用根 `TotalDescendantSize`，Separate 遍历 `EnumerateArchiveNodes` 取最大单包（引擎按单包判定）。
  - **验证**：构建 0 错误；Avalonia 180 通过 / 5 预存失败（`PreviewWebViewLazyInitTests` 缺夹具）/ 3 跳过。

**2026-10-12** — 进度窗口通道行右区显隐修订 + 内容区空白修复（Avalonia，部分完成）
  - **右区显隐**（2026-10-10 决策 D2/D8/D10 落地）：右区 `MinWidth=180` → 固定 `Width=256` 防数字位宽变化导致边界跳动；`ParallelBatchProgressItem` 新增 `ShowRightRegion => IsParallel || InfoText 非空`——并行行恒显（序号/底纹/百分比有效），非并行单行仅信息列非空时显示（7z/解压无字节无压缩率 → 整右区隐藏，左区占满）；VM 单行不再填充 `BatchRatio`/`PctDetailText`（与底部总进度重复）；批次底纹 `IsVisible` 改绑 `IsParallel`，序号/合并百分比加 `IsVisible=IsParallel`，文字层加 `FontFeatures=+tnum` 等宽数字防跳动。测试 +3（`ShowRightRegion` 三态）。
  - **布局行结构调整**（问题 1：简约/少线程模式内容区下方大块空白）：内容区 Row 2 `Height="*" MinHeight="120"` → `Auto`（旧 `*` 行吃掉全部手动拉高富余 + MinHeight 垫高 70px 内容到 120 → 双重空白根因）；错误摘要 Row 5 `Auto` → `*` 成全窗唯一弹性行——手动拉高时富余归错误区（无错误即空白）、按钮行恒贴底边，自然高度（`SizeToContent=Height` 无限高测量 `treatStarAsAuto`）下按子内容测量不产生空白；`RootGrid` 加 `ClipToBounds=True` 兜底；XAML 顶注释说明 MinHeight 双机制。
  - **动态 MinHeight（问题 2 已实施）**：code-behind `UpdateDynamicMinHeight()` 挂 `RootGrid.LayoutUpdated`——`MinHeight = RootGrid.DesiredSize.Height + max(0, Height − ClientSize.Height)`（DesiredSize 已含 Grid Margin；chrome 项通常为 0，留作平台差异兜底），0.5px 节流防布局循环；XAML 静态 `MinHeight=100` 仅作首帧兜底，模式/密度切换、错误摘要出现等任何内容变化后窗口下限自动跟随，无法再缩到裁切 UI。
  - **验证**：构建 0 错误；Avalonia 180 通过 / 5 预存失败 / 3 跳过（`ProgressWindowXamlTests` 行数断言 7 行仍通过）。

**2026-10-12** — 7z 固实块大小支持自定义 MB 输入（对齐字典方案）
  - **背景**：字典大小支持自定义后，固实块大小（`s` 参数）结构上完全同构（同为走 `CustomParameters` 的 7z 大小字符串），`SevenZipSolidBlockSize` 全链路本就是 `string` → Core 零改动，仅补 UI
  - **预设**：`CompressionOptionData.SevenZipSolidBlockSizes` 尾部加 `new("-1", "")`（自定义），原 10 项 `""`/16m…4g 保持
  - **UI（压缩对话框 `DynamicFormatOptionsPanel` + 设置窗口 `SettingsWindow`）**：固实块下拉旁新增「自定义」MB 输入框（选 `-1` 且固实开关开启才显示，规则 6 隐藏而非禁用）；加载时非预设值自动回退选「自定义」并回填 MB 数字；保存时拼 `"{mb}m"`；**不加内存警告**（固实块大主要是压缩率↑ / 随机访问↓，内存影响远小于字典）
  - **隐患修正**：固实块 getter 在固实复选框未勾选时恒返回 `""`（引擎据此走 `s=off`）——修复此前「取消勾选固实但块大小非空仍被强制开启固实」的行为
  - **i18n**：新增 `FormatOptions_7z_SolidBlockSize_Custom` / `_CustomHint` 三语成对
  - **验证**：`dotnet build -c Release` 0 错误（3 warning 既有）；UI 全量 147 通过 / 0 失败 / 3 跳过

**2026-10-12** — `PreviewWebViewLazyInitTests` 自包含化（去除 gitignore 夹具依赖）
  - **根因**：该回归测试类依赖 `TestPreview/attachment-management-0.12.1.zip`，而 `TestPreview/` 在 `.gitignore`（第 36 行）中从未入库 → 换机 / CI 必缺，5 个用例 fail 在 `Assert.True(File.Exists(...))`
  - **修复**：删除 `ReproZipName` 常量与 `RepoFile()`（原向上找仓库根定位 `TestPreview/`），改为运行时合成最小结构 `CreateSyntheticReproZip()`（`%TEMP%\MantisZip\Tests\repro_webview_{guid}.zip`：`attachment-management/` 目录 + `styles.css` + `page.html`）；测试类实现 `IDisposable`，构造建包、`Dispose` 删包；`LoadReproArchive()` 改实例方法
  - **语义不变**：仍锁定「点目录 / 非 HTML 条目不得初始化 WebView2」；6/6 通过，任何机器 / CI 可跑

**2026-10-12** — 7z 字典大小支持自定义 MB 输入（预设扩至 8GB，突破 2GB 上限）
  - **Core**：`ArchiveOptions` / `CompressRequest.SevenZipDictionarySize` 由 `int?` 改 `string?`；`SevenZipEngine.ConfigureCompressor` 弃用 `SharpSevenZipCompressor.LzmaDictionarySize`（静态 int 属性上限约 2GB + 并发隐患），改走 `CustomParameters["d"]` 直传 7z.dll（与固实块 `["s"]` 同路径，字符串格式支持 >2GB）
  - **持久化**：`AppSettings.SevenZipDictionarySize` 由 `int` 改 `string`，新增 `LegacyIntToSizeStringConverter`（`[JsonConverter]`）兼容旧 settings.json 的裸字节值，旧配置无损迁移
  - **预设**：`CompressionOptionData.SevenZipDictionarySizes` 由 6 项裸字节数改为 11 项 `""`/16m/32m/…/8g + `"-1"` 自定义（Tag 为 7z 大小字符串）；`SevenZipNumFastBytes` 补 `273`（LZMA/LZMA2 硬上限）
  - **UI（压缩对话框 `DynamicFormatOptionsPanel` + 设置窗口 `SettingsWindow`）**：字典下拉旁新增「自定义」MB 输入框（选 `-1` 才显示，规则 6 隐藏而非禁用）；输入 ≥1024MB 时压缩对话框显示「大字典解压需同等可用内存」提示；加载时非预设值自动回退选「自定义」并回填 MB 数字；保存时拼 `"{mb}m"`（裸数字会被 7z 解释为 2^N 幂次，必须带单位）
  - **i18n**：新增 `FormatOptions_7z_DictSize_Custom` / `_CustomHint` / `_MemoryHint` 三语成对
  - **测试**：`CompressSettingsViewModelTests` 适配 string

**2026-10-12** — startup-native-splash 计划修订（📋 计划文档，未实施）
  - **覆盖范围扩大（选B）**：splash 从 CLI 慢路径扩大到**所有启动路径**（含无参普通启动）——实测无参启动到主窗口可见 TOTAL≈2160ms（`Avalonia.InitDone` ~950ms + MainWindow 构造+首帧 ~1070ms），原「普通启动约 1s 不值得闪」排除理由不成立
  - **实现要点补全**：splash 线程标注 `IsBackground=true`（防 desktop.Shutdown 后前台消息泵阻止进程退出）；终端窗口枚举表加无参行（`MainWindow` 即终端）；无参启动用**新增 key** `Status_Starting`（「正在启动…」，三语成对）；排除条件改为非 UI 命令（`--install-shell`/`--help` 等秒退命令）
  - **审阅补全**（同批）：终端窗口枚举表（`--compress` 终端为 `CompressSettingsWindow` 而非首个 `CollectingWindow`）、splash 文案按命令选择现有 key、`CollectingWindow` 保留决定（降级兜底/时序无冲突/零维护成本）
  - **平台范围（Windows-only）**：纯 Win32 P/Invoke，跨平台移植时归入「砍掉」类（与 OverlayController / ShellExt COM 同列）；`Show()` 首行 `OperatingSystem.IsWindows()` 护栏使挂接点移植时零改动
  - **同步**：`docs/PLAN.md` splash 条目说明已同步；实施需新增 `Status_Starting` 三语 key

**2026-10-11** — 新增计划：进度窗口状态行 + 失败原因明细 + 关闭链统一 + 自动关闭倒计时 + 解压后置开关（计划类）
  - **新计划**：[progress-window-status-line.md](../.omo/plans/已完成/progress-window-status-line.md)（P2 / 12-16h / 13 任务 5 波次），配套设计规格 [2026-10-11-progress-window-status-line-design.md](superpowers/specs/2026-10-11-progress-window-status-line-design.md)（12 节、决策 D1–D19 用户逐项拍板）。五大改造：① **状态行**下移到信息区与按钮行之间 + 可复制（只读 TextBox 14px + 复制按钮），错误摘要加复制按钮（复用既有 `ShowCopyFeedback` toast）；② **失败原因枚举通道**——Core 新增 `EntryFailureReason`（`PermissionDenied`/`IoFailed`/`Other`）+ `ArchiveProgress.EntryFailureReason` + `FailureReasonMapper`，三引擎 24 处失败埋点带原因、压缩端 `ReadFileWithRetry`/`TarWriteFileWithRetry` 带 `out` 原因、`ReadErrorHandler.FilterUnreadableFiles` 加预检回调补 7z/加密 ZIP 静默剔除缺口，UI 侧三语映射（Core 禁中文文案、不透传 `ex.Message`）；③ **错误摘要红/黄分层**——红段=整包异常头+逐条目失败、黄段=压缩端带原因跳过（不触发 `HasErrors`），按 EntryKey 去重 + 每段 20 行上限溢出提示，复制=红段+单换行+黄段；④ **三条件不自动关闭统一走「自动按下 📌」**（D10）——红段写入/批行置 Failed/测试流标志三个触发点，无独立 `ShouldAutoClose` 判定；`RunWithProgress` 增 pending 完成回调（15 调用点零改动）把测试结果写进窗口状态行/错误摘要、**移除测试失败模态框**（`ExtractFlow` 失败模态框保留且时序前移到等待之前），泛型 catch 补吞异常缺口（写摘要+落日志），`AutoCloseOrWaitAsync` 删 `delayMs` 参数收口 4 处 CLI 魔法数字 2500、删 `WaitForWindowCloseAsync`；⑤ **自动关闭延时进设置**（`AutoCloseDelaySeconds` 默认 3s、0–60 clamp、外观页）+ 按钮行左侧倒计时（复用 100ms 轮询，无新计时器）+ 行内可改（聚焦冻结/离开以最终有效值重置/`CountdownParser` 纯函数夹紧 0–60，**仅本次生效不回写设置**，否决 NumericUpDown 与 `{0}` 包数字）；⑥ **解压后置开关**「打开目录」「移入回收站」进按钮行——能力位显隐（压缩/测试/CLI 打开目录全藏，D18）、初值镜像设置/对话框选择、**实例级不回写设置**（D17 选项 A），`TryDeleteArchiveAfterExtract` 改签名传 `enabled`、CLI 两处删包挪到关窗后（D19）。Follow-ups（黄段扩解压冲突跳过、读/写权限细分、测试逐条目定位等 6 项）见 spec §12。
  - **原型**：[progress-window-status-line.html](prototypes/progress-window-status-line.html)（4 场景：状态行 14px、摘要复制按钮、倒计时、解压后置开关）。
  - **同步**：`docs/PLAN.md` P2 区登记行（规则 1）。设计 + 13 任务分解已落盘，未实施。

**2026-10-10** — 新增计划：智能并行解压（全局开关 + SSD/HDD 智能度 + 大包预测试）+ 交互原型（计划类）
  - **新计划**：[smart-parallel-extract.md](../.omo/plans/已完成/smart-parallel-extract.md)（P2 / 6-8h / 11 Task）。5 步决策链：①调用方覆盖（解压对话框单次指定 >0）②全局关→串行 ③智能关→手动值/ProcessorCount ④智能开+≥1GB+预测试开→`ParallelDegreeOptimizer` 样本解压计时选优（临时目录测完即删）⑤磁盘类型默认值（SSD→12 / HDD→8 / Unknown→min(CPU,12)）。Core 新增 `DiskTypeDetector`（DeviceIoControl SeekPenalty + 盘符缓存）/`ParallelDegreeOptimizer`/`ParallelDegreeResolver`（纯函数+异步封装，`ParallelExtractSettings` record 隔离 UI AppSettings 依赖）；UI 设置窗口解压 Tab 新增并行解压卡片（全局开关+智能开关+SSD/HDD 双输入+预测试开关随智能隐藏 Rule 6+帮助弹窗 `ParallelExtractHelpDialog`）；解压对话框线程数默认 0=自动；`ExtractFlow`/`SelectedItemsExtractService` 接线 resolver 经 `ArchiveOptions.ParallelExtractDegree` 传入（`ZipEngine` 无需改动）。磁盘基准测试功能（方案 A 分层整合）留待下期。
  - **原型**：[smart-parallel-extract-settings.html](prototypes/smart-parallel-extract-settings.html)（单文件 HTML），5 步决策条 s1-s5、SSD/HDD 双输入切换、预测试随智能隐藏、帮助弹窗 3 章节（预测试标注「仅智能并行度开启时可用」）。
  - **同步**：`docs/PLAN.md` P2 区登记行（规则 1）。设计与 11 Task 实施计划已落盘，未实施。

**2026-10-10** — 进度窗口两份计划实施 + 两处缺陷修复（Avalonia + Core）
  - **channel-info 计划**（[progress-window-channel-info.md](../.omo/plans/已完成/progress-window-channel-info.md) Task 1–7）：通道行改**左右分组**（左=目录中间省略 + 文件名恒完整 + 文件底纹 + 文件大小；右=批次序号 + 批次底纹 `ThemeProgressBatchBrush` + 合并百分比 `45% (12/40)` + 信息列字节·压缩率 + ToolTip），删旧批进度条/百分比/明细三列，右区 `MinWidth=180`；详细门禁移除 + `UpsertSingleChannelRow` 非并行单行合成（`IsParallel=false`，不伪装并行）；`ProgressDisplayCalculator.MiddleEllipsis` 中间省略；`ParallelBatchProgressItem` 8 新字段；VM `HasParallelChannel`/`ShowCompressChannelHint`/`NotifyChannelProperties` 集中通知；底纹几何修复（`AncestorType=Grid` + `ClipToBounds`）；N 组 adapter ×2 漏拷 `FilePercentComplete` 修复；`ArchiveProgress` +4 字段并在串行/并行/过滤解压、批次完成、串行 ZipWriter、`ReadFileWithRetry`（加 `fsOut` 参数）、`CompressGroupWithSevenZip` 全站点填充 + `TryStreamOutputRatio`/`TryFileOutputRatio` helper；逐条目终态报告补 `FileTotalBytes`（前向兼容 stats-cards 字节累加器）。
  - **compression-ratio 计划**（[progress-file-compression-ratio.md](../.omo/plans/已完成/progress-file-compression-ratio.md) Task 1–5）：`ArchiveProgress` +`EntryCompressedBytes`/`TotalCompressedBytes`；`EntryProgressItem` +`CompressedSize`/`CompressedText`；`UpdateEntryStatus` +`long? compressedBytes`；`ZipEngine.CompressAsync` 末尾后置回填成品 ZIP 中央目录（分卷跳过、异常吞掉）；列表行新增列「压缩后大小 (率%)」；统计卡段 2 整体汇总 `🗜 300 MB (60%)` + 条件分隔符 + `ShowChannelMetaSeparator`/`ShowChannelMetaRow`；三语 +`Progress_Stats_Compressed` + 3 ToolTip key。
  - **缺陷修复**：① 压缩侧播种/实时上报 `EntryKey` 用反斜杠（`FileScanner`）而后置回填/解压用正斜杠，不匹配致回填新建 `Size=0` 重复行 → VM 索引边界统一 `ArchivePath.Normalize`（`SeedEntryItems`+`UpdateEntryStatus`）；② MT 压缩镜像阶段进度冻结 → `CompressGroupWithSevenZip` 两阶段进度区间（镜像前半段按已拷贝字节映射、7z 后半段衔接）+ N 组 adapter 改用组 `PercentComplete` 推导（原按字节重算丢弃镜像进度），`localRealDone` 保留真实字节供压缩率。
  - **测试**：`ProgressViewModelTests` +7、`ProgressWindowXamlTests` 2 改、`ProgressDisplayCalculatorTests` +3 `MiddleEllipsis`、`ZipEngineTests` +`CompressAsync_MultiThreaded_MirrorPhase_AdvancesOverallProgress`（+`SyncProgress` 辅助类）。
  - **验证**：`dotnet build` 0 错 0 警；Core **619 通过 / 0 失败** / 3 跳过；Avalonia **178 通过 / 5 预存失败**（`PreviewWebViewLazyInitTests` 缺夹具 `TestPreview\*.zip`）/ 3 跳过。两份计划文档移至 `.omo/plans/已完成/`。

**2026-10-10** — 新增计划：逐文件压缩后大小 + 压缩率 + 整体压缩汇总（+ 整合原型 v3）（计划类）
  - **新计划**：[progress-file-compression-ratio.md](../.omo/plans/已完成/progress-file-compression-ratio.md)（P2 / 1-1.5天 / 独立计划）。用户讨论定稿：ZIP 压缩**完成后后置回填**每条目压缩后大小（读成品 ZIP 中央目录，`OpenArchiveWithEncodingFallback` → `entry.CompressedSize`，**非实时**；`CompressAsync` 末尾，`ListEntriesAsync:1808` 同模式）；**仅 ZIP**（解压/7z 固实/TAR/GZ/分卷不显示，Rule 6 隐藏）；两处展示——① 「列表」模式每行新增一列「压缩后大小 (率%)」（`EntryProgressItem.CompressedText`）；② 「完整」档统计卡**段 2 后置单行**（并行度旁）新增整体压缩汇总（格式 A：`🗜 300 MB (60%)`，不重复 📏 总大小卡的输入量）；契约：`ArchiveProgress` +`EntryCompressedBytes`/`TotalCompressedBytes`，`UpdateEntryStatus` +`compressedBytes` 参数（前向兼容）；D-decisions D1–D6（范围/回填机制/逐文件列/整体汇总/显隐/字段契约）。**已核实**：串行 `ZipWriter`（`:1746`）与 MT/N 组 FIFO（`:3572-3610`）均逐条目上报 Completed → 回填幂等补 `EntryCompressedBytes`；`SplitOutputStream` 分卷须跳过。与 channel-info 计划同改 3 文件（`ArchiveEngine.cs`/`ProgressViewModel.cs`/`ProgressWindow.axaml`）→ 计划内建议后者先行。
  - **整合原型**：[progress-window-compression-ratio.html](prototypes/progress-window-compression-ratio.html)（单文件暗色 HTML，窗口宽 560px = 真机）；整合两计划全部改进——通道行左右分组/批底纹/合并百分比/ToolTip（channel-info v2）+ **逐文件压缩率列 + 段 2 整体汇总**（新）；4 场景（ZIP 并行压缩 / ZIP 串行压缩 / ZIP 并行解压 / 7z 压缩）× 3 模式 × 3 密度；压缩率列/汇总「审阅便利」直接显示最终态（caption 注明真机为完成时回填）；回填时青色闪烁高亮。校验：JS 语法 OK、48 元素 ID 全对应、HTML 闭合、CRLF + noBOM。**未改动**已确认的 channel-info v2 原型。
  - **同步**：`docs/PLAN.md` P2 区新增登记行（规则 1）。设计 + 任务分解已落盘，未实施。

**2026-10-10** — 启动优化（✅ 已完成，`feat/startup-preview-defer` 分支，计划 [startup-preview-defer.md](../.omo/plans/已完成/startup-preview-defer.md)）
  - **Task 1 ✅**：新增 `Services/StartupTimer.cs`（internal static）——零分配内存打点（`MarkInfo` record struct 预分配 List、收集期零 I/O），`Begin()` 记录 `Process.StartTime` 墒的 pre-Main 基线，`Flush(reason)` 幂等一次性写 `%LOCALAPPDATA%\MantisZip\startup-trace.log`（保留 20 条、命令行走 `LogRedactor`）；`preview-eager total` 行直接服务阶段二门控；测试钩子经 `InternalsVisibleTo`
  - **测试**：新增 `StartupTimerTests` 7 条（TDD 红绿：Begin/Mark 记录、增量非负、Begin 前 Mark 忽略、Flush 后 Mark 忽略、Begin 幂等、异常降级不抛、进程基线存在），7/7 通过
  - **Task 2 ✅**：`Program.Main` 首行 `Begin()` + `AppBuilder.Ready` + 阻塞启动后 `Flush("app-exit")` 兜底；`App.OnFrameworkInitializationCompleted` 子段打点——`Avalonia.InitDone`/`Init.EncodingOle`/`Init.Theme`/`Init.Font`/`Init.Settings`/`Init.PreviewCfgLocale`/`Init.SevenZip`/`Init.ShellFirstRun`/`Init.Done`（CLI 分发前），构建 0 错误
  - **Task 3 ✅**：`MainWindow` ctor 子段（`Win.Ctor.Enter`/`Win.Xaml`/`Win.State`/`Win.Layout`/`Win.VM`/`Win.Ctor.Exit`）+ `Opened` 首帧打点（`Win.Visible` → Dispatcher Render 优先级 `Win.FirstFrame` → `Flush("first-frame")`）；专项打点 `PreviewPanel` ctor（`Preview.Panel.Ctor.Enter/Exit`，隔离 855 行控件树）与 `PreviewViewModel` ctor（`Preview.VM.Ctor.Enter/Exit`）。构建 0 错误；测试 142 通过 / 5 失败（全部为预存 `PreviewWebViewLazyInitTests` 样本缺失，与基线一致）；冒烟运行 trace 文件正常落盘，Debug 冷启动首帧 2752ms、`preview-eager total = 712.2ms (25.9%)`，门控信号（≥10% 且 ≥300ms）已明确命中
  - **Task 4 ✅**：新增 `tools/measure-startup.ps1`（GUI 进程不自退 → 轮询 trace 首帧 Flush 后 Stop-Process；解析逐段 delta/cumulative + 中位数聚合）。Release 基线 ×5：median TOTAL = **2061ms**（样本极差 <2%），Top3 = Avalonia.InitDone 597ms / 预览面板 XAML+ctor 段 504ms / Win.Visible 316ms；`preview-eager total = 514.8ms (25.0%)` → **门控命中，阶段二做**；`Preview.VM.Ctor = 8ms < 100ms` → Task A1 不做。结果写入计划文件「阶段一测量结果」章节
  - **Task 5 ✅（阶段二）**：`MainWindow.axaml` 预览区改为 `ContentControl` 占位 host（`PreviewPanelHost` 保留原名，移除 `views:` xmlns 与面板内联声明）；`MainWindow.axaml.cs` 新增 `EnsurePreviewPanel()`（幂等、构造异常清半成品 Content 且 flag 不置位允许重试）+ ctor 末尾 Opened 后 0.5s `DispatcherTimer.RunOnce` 到 Background 优先级预取 + `vm.PreviewPanelNeeded += EnsurePreviewPanel`；`MainWindowViewModel` 新增 `PreviewPanelNeeded` 事件声明。Release 构建 0 错误（Debug 构建暂被 Explorer 锁定 ShellExt.dll 阻塞，仅复制步骤失败，无编译错误）
  - **Task 6 ✅（阶段二）**：`MainWindowViewModel.ShowPreviewAsync` 预览链入口（Phase 1 加载状态前）插入 `PreviewPanelNeeded?.Invoke()` 兜底——0.5s 定时器未到即发起预览时同步创建面板（幂等，重复触发直接返回）。Release 构建 0 错误；Core 429 通过 / Avalonia 142 通过 + 5 预存失败（`PreviewWebViewLazyInitTests` 样本缺失，与基线一致）；冒烟验证 trace 已无 `Preview.Panel.Ctor` 段（`preview-eager total` 514.8ms → 7.9ms / 0.4%），debug.log 出现 `EnsurePreviewPanel: preview panel created (lazy)`（Opened+0.6s，即 0.5s 定时预取路径）
  - **Task 7 ✅（阶段二验收）**：交错 A/B ×7（基线 worktree `1220d1d` vs 阶段二，`measure-startup.ps1` 多 exe 模式，轮次配对抵消漂移，同轮差值全部为正无反转）——TOTAL 中位数 **2368.6 → 2161.2ms（−207.4ms / −8.8%）**、XamlSpan 572.7→448.8（−21.6%）、CtorSpan 762.9→569.7（−25.3%）、WinSpan 1332.1→1139.9（−14.4%）、`preview-eager` 544.8→7.5ms（−98.6%）、trace 面板段 7/7→0/7；XamlSpan 降幅与基线面板本体 ctor（≈104ms）吻合（400ms 前段 XAML 解析延迟后仍在 Win.Xaml 内，属预期）；回归清单冷启动无面板段 + `--open smoke.zip` 冒烟（debug.log 定时预取创建）通过，GUI 手动项（位置切换/设置/拖拽）待人工过一遍；计划文件回填「阶段二验证结果」章节
  - **measure-startup.ps1 升级**：trace 检测由长度比较改为 `LastWriteTime`（修复达 20 段保留上限后长度近似恒定导致的 NO TRACE 误判）；新增多 exe 交错 A/B 模式（`-ExePath` 接数组、每轮对每 exe 各启动一次、按 exe 分组中位数聚合 XamlSpan/CtorSpan/WinSpan/InitDone/Eager/HasPanel）
  - **待定后续候选（仅记录，未立项）**：剩余 Top 段 `Avalonia.InitDone` 597ms / `Win.Visible` 316ms / `Init.Theme` 116ms——打点仅到段级、段内黑盒（JIT vs 资源解析 vs 固定成本占比未知），可优化性**未证实**；判定路径为一次 `dotnet-trace` 冷启动采样拆段内热点（约半小时），JIT 大头 → R2R/NativeAOT 另立项、资源大头 → 裁剪 App.axaml、固定成本 → 靠 splash 覆盖；已写入计划文件「待定后续候选」章节，建议 splash 先行、按需 trace 再定

**2026-10-10** — 音频预览新增 MP3 + FLAC 内嵌封面显示（✅ 已完成，对齐 WPF 版行为）
  - **Core `FlacParser.cs`**：由只读 STREAMINFO 重构为遍历全部元数据块——`ExtractStreamInfo` 保留「首个块载荷 <34 → null」语义，新增 `ExtractPictureBlock`/`TryParsePicturePayload` 提取 PICTURE（type 6）图片数据填入 `CoverArtData`；封面块损坏 → cover 为 null 但解析仍成功；`FileFormatInfo.CoverArtData` 注释补充 FLAC PICTURE 说明
  - **`MetadataRegistry.cs`**：`audio` 类型注册表首项加 `MetadataKeys.Title`（`Metadata_Key_Title` 三语已存在 → 零新增 i18n key）
  - **`PreviewViewModel.cs`**：新增 `AudioCoverImage`(Bitmap?)/`AudioFallbackText` + `HasAudioCover`/`HasAudioFallback`（**不复用 `PreviewImage`**，避免与图片预览状态互相污染）；`ShowAudio` 先清状态再解码（`Length > 8` 门槛 + try/catch + `App.DebugLog`），无封面回退 Title/Artist 大字；`OnPreviewTypeChanged` 离开音频（value != Audio）时释放位图防泄漏；信息面板渲染 Title
  - **`PreviewPanel.axaml`**：音频区改 ScrollViewer + 封面 `Image`（Stretch Uniform、MaxWidth/MaxHeight 400 居中）+ 回退 `TextBlock`（FontSize 24 居中）；间距用 `SpacingXxx` DynamicResource（规则 5）、不显式设 Foreground（规则 4）、全中文注释（规则 14）
  - **范围决定**：VORBIS_COMMENT 解析（FLAC 无封面时的标题回退文字）**不在本次范围**——FLAC 无封面时回退文字为空（与现状一致）；MP3 无封面走 ID3 Title/Artist 回退
  - **测试（TDD 严格红绿）**：Core 新增 `FlacParserTests` 5 条（封面字节精确断言 + 时长采样率 / 无封面 null / 超长声明长度容错 / magic + 首块有效性锁定）+ `Id3v2ParserTests` 1 条（APIC 回归锁定）；Avalonia 新增 `PreviewAudioPreviewTests` 4 条（无封面回退文字 / 有封面解码 / 离开音频清理 / 切换文件不残留）
  - **验证**：`dotnet build` 0 错误（3 warning 既有 `TextEncodingDetector` CS8604 + `PreviewViewModel` 2× CS0618）；Core **429 通过 / 0 失败 / 2 跳过**（基线 423 + 新增 6）、Avalonia **135 通过 / 5 失败 / 3 跳过**（基线 131 + 新增 4；5 失败全部为预存 `PreviewWebViewLazyInitTests` TestPreview 样本缺失）；验证时 Everything.exe 锁 `bin\...\MantisZip.ShellExt.dll` 致 post-build 拷贝失败（MSB3027），用 csproj 自带 `-p:SkipShellExtCopy=true` 逃生开关绕过（未改仓库文件，编译本身始终成功）

**2026-10-09** — 通道信息计划 v2 设计修订（左右分组 + 批进度底纹化 + 合并百分比 + ToolTip）+ 原型重绘（计划类）
  - **计划修订**：[progress-window-channel-info.md](../.omo/plans/已完成/progress-window-channel-info.md)——用户讨论定稿通道行由「6 列平铺」改为**左右分组**：左=单文件域（目录中间省略 + 文件名恒完整 + 文件底纹 + 文件大小），右=批次域（批次序号 + 批次底纹 + 合并百分比 + 字节进度/压缩率 + ToolTip）。决策表重排为 D1–D11：D1 左右分组与信息列口径（信息列只留字节+压缩率，文件大小移至左区）、D2 详细门禁移除（澄清「推翻的是旧计划门禁，非本文件 D6」避免编号撞车）、D5 **批级进度底纹化**（取代原「缩窄」，删独立 ProgressBar 改右区背景底纹、新增 `ThemeProgressBatchBrush` 色相区分）、D6 **合并百分比+明细**为 `45% (12/40)` 且**不加列标题**、D7 **ToolTip**（豁免 i18n 护栏，新增 `Progress_Tooltip_Progress`/`Bytes`/`Ratio` 三 key）、D8 单行隐藏规则 + `HasParallelChannel` 派生属性、D9 双底纹机制（`FileRatio` vs `BatchRatio`）、D10 右区 `MinWidth=180` 防跳动、D11 变更清单（5→7 条）。行模型扩展为 `IsParallel`/`DirectoryText`/`FileNameText`/`FileSizeText`/`PctDetailText`/`InfoText`/`BatchRatio`/`TooltipText`；任务 4 门禁移除 + 单行合成、任务 5 左区、任务 6 右区（+主题+i18n）、任务 7 GUI **五场景**（补分卷 ZIP 压缩）。
  - **原型**：[progress-window-channel-info.html](prototypes/progress-window-channel-info.html) 重绘为 v2（左右分组布局、右区紫色批次底纹色相区分、合并百分比 `45% (12/40)`、ToolTip 悬停浮层、右区 `MinWidth` 锁底线）；修复 CSS 特异性 bug——`.ch-right > *`（`position:relative`）覆盖了 `.ch-batch-fill`（`position:absolute`）导致批次底纹塌陷不可见，改 `.ch-right > .ch-batch-fill` 提高特异性 + `:not()` 排除。
  - **同步**：`docs/PLAN.md` P2 区登记行更新（规则 1）。设计与任务分解已修订落盘，未实施。

**2026-10-09** — 进度窗口统计卡三行结构实施（方案 A 去分母 + 终态字节累加器 + 并行度后置，Avalonia）
  - **VM 层**（`ProgressViewModel.cs`）：新增 5 个 `[ObservableProperty]` 字段——`StatsProcessedSize`（已处理字节，`SetProgress` TotalBytes 块写入）、`StatsTotalCount`（文件总数，TotalFiles 块写入）、`StatsSkippedSize`/`StatsFailedSize`/`StatsOverwrittenSize`（三终态字节累加器，`UpdateEntryStatus` 加 `long? fileSize = null` 参数 + `_statsSkippedKeys`/`_statsFailedKeys`/`_statsOverwrittenKeys` 去重守卫 + `AccumulateTerminalBytes` 方法）；`StatsProcessedCount` 由 `_statsProcessed/_statsTotalFiles` 分数改纯计数 `_statsProcessed.ToString()`（方案 A，分母与总大小卡行 2 同源重复）；`ClearEntryItems` 重置累加器与三字符串。
  - **转换器**（`Converters/DashBrushConverter.cs` 新建）：输入字符串为 `—` 时返回 `ThemeTextSecondaryBrush`（灰显），否则按 `ConverterParameter`（Brush key）返回对应主题色；`ProgressWindow.axaml` Window.Resources 注册 `x:Key="DashBrush"`。
  - **XAML**（`ProgressWindow.axaml` 统计卡区）：6 张竖排卡替换为 5 张三行卡（水平 StackPanel，`SpacingLg`，`HorizontalAlignment=Center`）+ 并行度后置单行（⚙ 14px + 标题 11px + 值 13px，`IsVisible=HasParallelDegree`，`Margin=0,8,0,0`）；卡 1 行 2 绑 `StatsProcessedCount`（纯计数）、行 3 绑 `StatsProcessedSize` + DashBrush/`ThemeStatusSuccessBrush`；卡 2/3/4 行 3 分别绑 `StatsSkippedSize`/`StatsFailedSize`/`StatsOverwrittenSize` + DashBrush Warning/Error/Primary；卡 5 行 2 绑 `StatsTotalCount` + DashBrush Primary、行 3 绑 `StatsTotalSizeValue`（静态 Primary）；5 卡均加 `MinWidth="80"` 防文字长度变化导致相邻卡跳动；卡级 `IsVisible` 与中/精简两档零改动（D5/Rule 6）。
  - **测试**（`ProgressViewModelTests.cs`）：+7 新测试（`SetProgress_WithTotalBytes_PopulatesProcessedSize`/`SetProgress_WithoutTotalBytes_ProcessedSizeStaysDash`/`SetProgress_WithTotalFiles_PopulatesTotalCount`/`UpdateEntryStatus_SkippedWithSeededSize_AccumulatesSkippedSize`/`UpdateEntryStatus_FailedWithSeededSize_AccumulatesFailedSize`/`UpdateEntryStatus_OverwrittenWithSeededSize_AccumulatesOverwrittenSize`/`UpdateEntryStatus_DuplicateKey_DoesNotDoubleCount`）+ 1 改名（`StatsProcessedCount_ShowsFractionString`→`ShowsPureCount` 断言 `"60"`）；`StatsProcessedText` 分数文案测试 :491/:516 不动。
  - **验证**：`dotnet build` 0 错 0 警；Avalonia 170 通过 / 5 预存败（PreviewWebViewLazyInitTests）/ 3 跳过；Core 615 通过 / 0 败 / 3 跳过。

**2026-10-09** — 统计卡三行计划修订（方案 A 去分母 + 终态完备性核查）+ 交互原型（计划类）
  - **计划修订**：[progress-stats-cards-three-row.md](../.omo/plans/已完成/progress-stats-cards-three-row.md)——用户拍板方案 A：已处理卡行 2 由 `N/M` 分数改纯计数（分母与总大小卡行 2 文件总数同源重复，比例由总进度条承担；中等档 `StatsProcessedText` 一句话文案保留 `N/M` 分数不受影响）；条目终态完备性核查结论：`ArchiveEntryStatus` 4 终态（Completed/Skipped/Failed/Overwritten）完备，6 种 `FileConflictAction` 映射清晰（Ask 中间态、条件覆盖未命中归 Skipped），目录条目 `IsDirectory` continue 与取消/暂停（操作级）均不进统计卡；重命名可见性缺口（`resolvedPath != outputPath` 上报 `Completed`）记入边界备忘并加守卫条款「不得为重命名新增条目终态」；既有测试 `StatsProcessedCount_ShowsFractionString`（:534）改名改断言为 `ShowsPureCount`（断言 `"60"` 而非 `"60/100"`），中等档分数测试 :491/:516 不动。
  - **原型**：[progress-stats-cards-three-row.html](prototypes/progress-stats-cards-three-row.html)（单文件 HTML，5 场景：ZIP 完整数据 / ZIP 无冲突 / 7z 固实 / TAR 渐进 / 串行解压；新旧对比视图经 `oldR2` 字段实现——左栏还原现状分数 `60/100`、右栏新设计纯计数 `60`；演示数据 bug 修复：场景 1/3/4 的 `c5.r2` 由错误的 `'150'` 改为与 TotalFiles=100 一致的 `'100'`）。
  - **前向兼容契约**：`progress-window-channel-info.md` 补记——该计划任务 3 落地 `ArchiveProgress.FileTotalBytes` 后，逐条目终态报告（EntryStatus != null）必须携带该字段，使统计卡跳过/出错/已覆盖累加器在渐进模式（TAR/GZ、>5000 条目未播种）下自动升级为 100% 覆盖；stats-cards 侧接线只需把 `SetProgress` 的 `EntryStatus` 块调用末参从 `null` 改传 `p.FileTotalBytes`（计划已预留参数，零结构改动）。
  - **同步**：`docs/PLAN.md` P2 区统计卡登记行更新（规则 1）。设计与修订已落盘，未实施。

**2026-10-09** — 进度窗口通道信息增强交互原型（docs/prototypes）
  - **原型**：[progress-window-channel-info.html](prototypes/progress-window-channel-info.html)（单文件暗色 HTML，与 progress-window-enhancement / channel-demo 两既有原型调色板一致，窗口宽 560px = 真机 `ProgressWindow` 宽度），浏览器直接打开即可审阅，供实施前对齐设计。
  - **交互**：控制条四场景切换（ZIP 并行解压 / ZIP 并行压缩 / 7z 压缩·单行 / ZIP 串行·单行）对应四条验收；底纹「修复后/修复前」对照（bug 态红虚线演示整行宽溢出）；窗口内密度（少/中/完整）与模式（简约/详细/列表）双单选实时切换，「详细」恒可用标注 D6 已推翻；通道行 = 序号 | 目录(中间省略)+文件名(底纹) | 批进度条 100px | 百分比 | 批明细 | 信息列，单行变体隐藏前四项；信息列缺段连分隔符隐藏（规则 6）；完整档 6 卡三行统计卡（7z 总大小卡隐藏、已处理行 3 显 `—`）；底部 legend 映射改动点 ①–④ → 计划任务 6/4/5/1-2。
  - **验证**：`node --check` JS 语法通过；JS 引用 41 个元素 ID 与 HTML 定义全部对应；`</body></html>` 闭合完整。

**2026-10-09** — 新增计划：进度窗口通道信息增强（计划类）
  - **计划**：[progress-window-channel-info.md](../.omo/plans/已完成/progress-window-channel-info.md)（P2 / 1.5-2.5天 / 8 任务 4 波次 TDD 分解）
  - **内容**：四项改造——① 通道行新增信息列（文件大小 · 已处理/总量 · 实时压缩率，方案 A `ArchiveProgress` 新增 `FileTotalBytes`/`BatchProcessedBytes`/`BatchTotalBytes`/`CompressionRatio` 四字段，7z/解压/分卷按规则 6 隐藏压缩率段）；② 「详细」模式推翻 D6 恒可用 + 非并行合成单条通道行（隐藏批次序号/批进度条/百分比/批明细/压缩说明，不污染 `ParallelBatchItems`）；③ 路径拆目录（`MiddleEllipsis` 中间省略）+ 文件名两列，根文件无目录列；④ 底纹双缺陷修复（几何基准 ContentPresenter→文件格 Grid + ClipToBounds；N 组并行压缩 adapter 漏拷 `FilePercentComplete`）；批级进度条列缩至 ~100px 固定。
  - **同步**：`docs/PLAN.md` P2 区新增登记行（规则 1）。依赖 stats-cards 计划先行；无新增本地化 key。设计+任务分解已落盘，未实施。

**2026-10-09** — 四项修复/功能一次性实施（✅ 已完成：预览窗格宽度 bug、解压窗口回收站选项、宽度 bug 回归修复、压缩端文件冲突默认选项）
  - **① 预览窗格宽度 bug（Star 布局尺寸丢失）**：`MainWindow.SaveCurrentPreviewSize` 原实现只记录 `GridUnitType.Pixel`，未保存过布局时拖分隔条产生的是 Star 尺寸（Avalonia Split 行为保持 Star）→ 不记录 → 位置重应用回退默认（3* / 200px）→ 面板缩到最小。修复：新增 `RecordPreviewSize` 对 Pixel/Star 且值 >0 均记录（Auto 与面板隐藏压缩 0 跳过），`ApplyPreviewPosition` 四个 case 由 `new GridLength(h1, Pixel)` 改为直接用存储的 `GridLength`
  - **② 回归修复（单元类型持久化）**：`_previewSizeByPosition` 由 `Dictionary<int, double>` 升级 `Dictionary<int, GridLength>`；`LayoutStateManager.LayoutSnapshot.PreviewSizeByPosition` 同步改型，新增 `GridLengthJsonConverter`（写对象形态 `{"value":N,"unit":N}`，unit 0=Auto/1=Pixel/2=Star；**读兼容旧版裸数字=Pixel**，旧 layout.json 无需迁移），`JsonOptions` 注册转换器后 Load/Save 共用；`ApplySavedLayout` 回填校验 `GridUnitType is Pixel or Star && Value>0`
  - **③ 解压窗口「解压后将原压缩包移到回收站」勾选项**：`ExtractSettingsViewModel` 新增 `DeleteArchiveAfterExtract`（默认读 `AppSettings.DeleteArchiveAfterExtract`，**勾选仅本次生效不写回**）+ `ExtractSettingsWindow.axaml` 冲突选项下方新增 CheckBox（复用既有三语 key `Settings_Extract_DeleteArchiveAfterExtract`，加入 LocalizedStrings 刷新数组）；`App.TryDeleteArchiveAfterExtract(string, bool? enabledOverride = null)`（override 非 null 优先于全局设置，内部仍 `RecycleOption.SendToRecycleBin`）；`MainWindow.axaml.cs` 解压对话框完成回调拷回 `evm.DeleteArchiveAfterExtract`；`MainWindowViewModel` 各解压路径（主对话框/右键解压/拖拽/CLI）透传
  - **④ 压缩端「文件冲突默认策略」（参照解压端 FileConflictAction）**：
    - **Core**：`AppSettings.CompressFileConflictAction`（默认 `"ask"`）；`CompressService.CompressRequest` 新增 `ConflictAction` init 属性（null/"ask"=弹窗，兼容 tests 16 处不传）
    - **CompressFlow**：`BuildRequest` 透传 `vm.ConflictAction`；`CreateResolver(showDialog, defaultAction = null)` 非 ask 时经 `MapDefaultConflictAction` 直接映射免弹窗——`overwrite`→Overwrite、`rename`→Rename（CustomName=null 走 `ComputeRenamedPath` 自动唯一名）、`skip`→Core `Cancel`（单条跳过，非终止）、`add`→Add（`!info.CanAdd` 如 tar.gz 回退弹窗）、未知值回退弹窗
    - **接线**：`MainWindowViewModel.ExecuteCompressFromSettings` CreateResolver 传 `request.ConflictAction`；`App.axaml.cs` CreateResolver 同 + `--compress-quick/separate/combined` 三处 request 构造传 `settings.CompressFileConflictAction`
    - **设置窗口**：`SettingsWindowViewModel` 8 处（字段 `_compressFileConflictAction="ask"`/选项对 `CompressFileConflictActionOptions`/label `CompressConflictActionText`/ctor 加载/`PopulateComboOptions` 5 选项（复用 `CompressConflict_Overwrite/Add/AutoRename/Skip` + 新 `Compress_Conflict_Ask`）/`SetSelectedOptions`（含 FirstOrDefault 回退）/Save/`OnCultureChanged` 刷新）+ `SettingsWindow.axaml` 压缩通用页新增 Border+ComboBox（`DisplayMemberBinding` 模板）
    - **压缩对话框**：`CompressSettingsViewModel` `ConflictAction` 属性 + `ConflictActionOptions`（ComboOption 5 项）+ `SelectedConflictActionOption` 双向同步 partial + ctor 从设置加载（非法值回退首项）+ LocalizedStrings 补 `Compress_WhenFileExists`；`CompressSettingsWindow.axaml` 输出模式组后新增「文件存在时：」Border+ComboBox
    - **i18n**：三语头部 `{` 后成对插入 3 key：`Settings_Compress_ConflictAction`（文件冲突处理/File conflict action/檔案衝突處理）、`Compress_WhenFileExists`（文件存在时：/When file exists:/檔案存在時：）、`Compress_Conflict_Ask`（每次询问/Ask each time/每次詢問）
  - **验证**：`dotnet build -t:Compile` 0 错误（3 warning 既有）；Core **423 通过 / 0 失败**、Avalonia **131 通过 / 5 失败（预存 TestPreview 样本缺失）/ 3 跳过**——与基线完全一致

**2026-10-08** — 立项「文件选择器去弹窗化」：CustomFilePickerControl 内嵌方案（📋 计划阶段，含交互原型）
  - **交互决策**：压缩/解压设置窗的文件/目录选择器全部内嵌，不再弹独立窗口；Tab 结构调整——压缩端输出设置（最前）/ 添加文件 / 压缩设置（原「高级」改名并吸收原「常规」）/ 文件过滤，解压端对称
  - **简单选择模式**：PickItems 默认简单模式——隐藏复选框、单击即选、Shift 范围多选、覆盖语义、双击目录进入并清空选择；高级开关（复选框 + 跨目录记忆）切回累积形态
  - **累积面板去除**：不再有独立累积面板/折叠式已选栏，「已选源文件」ListBox 置于内嵌 picker 下方并与选择实时双向同步；内嵌 picker 左栏放 QuickPathControl 左右布局
  - **解压端**：「解压到」/拖拽兜底场景第二个 Tab 按场景形态替换（「添加压缩包」或「选择要解压的文件」），保留指定条目语义
  - **实施分三步**：①抽取 CustomFilePickerControl 纯重构（窗口薄壳化、零行为变更）②压缩窗接入 ③解压窗接入
  - **产物**：原型 `docs/prototypes/compress-embedded-picker.html` + `docs/prototypes/extract-settings-embedded.html`；计划 `.omo/plans/未开始/embedded-file-picker.md`；PLAN.md 已登记
**2026-10-08** — 新增计划：进度窗口统计卡三行结构（计划类）
  - **计划**：[progress-stats-cards-three-row.md](../.omo/plans/已完成/progress-stats-cards-three-row.md)（P2 / 2-3h / 6 任务 3 波次 TDD 分解）
  - **内容**：「完整」档 6 张统计卡改三行表格——行 1 图标+标题横排、行 2 文件数量、行 3 文件大小；行级缺数据灰显 `—`（卡级显隐与中/精简两档零改动，规则 6 维持）；VM 新增 `StatsProcessedSize`/`StatsTotalCount` 只写不清字段（`SetProgress` 的 `TotalBytes`/`TotalFiles` 块写入）+ 新建 `DashBrushConverter`（`—`→`ThemeTextSecondaryBrush`、真实值→强调色）；D6 固定恰 3 条 VM 测试；无新本地化 key；方案 A 逐卡 XAML（模板化已否决）。
  - **同步**：`docs/PLAN.md` P2 区新增登记行（规则 1）。设计与任务分解已落盘，未实施。

**2026-10-08** — 手工测试三问题修复（进度条可见性 / 进度统计缺项 / 解压线程数接线，Avalonia）
  - **问题 ① 进度条 0% 不可见**（`Themes/ThemeLight.axaml`、`Themes/ThemeDark.axaml`）：进度条轨道 `ThemeProgressBgBrush` 与所在面板背景 `ThemeSplitterBg` 色差为 0（Light 均为 `#E0E0E0`）/ 仅 4（Dark `#424242` vs `#3E3E3E`），0% 时进度条与背景融为一体不可辨认。拉开对比至单通道差 ≥16：Light `#E0E0E0→#C8C8C8`（差 24）、Dark `#424242→#555555`（差 23），两处资源均加注释写明对比度依据。新增守卫 `ProgressTrackContrastTests`：正则解析两主题 hex 色值、计算 RGB 三通道最大差，<16 即失败（解析不到资源同样失败，不静默通过）。
  - **问题 ② 进度窗口缺「文件总数 / 总大小」**（`ViewModels/ProgressViewModel.cs`、`Dialogs/ProgressWindow.axaml`、三语 `strings.*.json`）：新增私有 `_statsTotalFiles`（引擎 `TotalFiles > 0` 时更新、0 不清零）与 `[ObservableProperty]` `_statsTotalSizeText`/`_statsTotalSizeValue`（仅 `TotalBytes > 0` 写入，未上报引擎保持空串走 Rule 6 隐藏）；`StatsProcessedCount` 由 `long` 改 `string`（`_statsTotalFiles > 0` 时 `"60/100"` 分数、否则回退纯计数），格式化参数同步带分子分母；新增 `StatsTotalSizeLabel`（从 `Progress_Stats_TotalSize` 剥离占位符，与其余短标签同模式）。XAML：「完整」档统计卡区新增第 6 卡 📏 总大小（`StringNotEmpty` 控显隐），中等档单行补总大小项（同守卫）；三语新增 `Progress_Stats_TotalSize`（zh-CN "总大小 {0}" / en "Total size {0}" / zh-TW "總大小 {0}"，插入文件头，key 集同步）。
  - **问题 ③ 解压对话框线程数选择无效**（`Dialogs/ExtractSettingsWindow.axaml`、`Views/MainWindow.axaml.cs`、`Services/ExtractFlow.cs`、`ViewModels/MainWindowViewModel.cs`）：断链共三处——`NumericUpDown` 默认单向绑定（`Value="{Binding ParallelExtractDegree}"` 补 `Mode=TwoWay`）、确认回调拷贝清单漏回传（补 `evm.ParallelExtractDegree = dialog.ViewModel.ParallelExtractDegree`）、`ExtractFlow.ExtractAsync` 只读 `AppSettings`（增 `int? parallelExtractDegree = null` 参数，对话框值优先、AppSettings 兜底；`MainWindowViewModel` 解压执行入口透传 `vm.ParallelExtractDegree`）；`ResolveDisplayParallelDegree` 同步增 `int? parallelDegree = null` 参数（进度窗口「并行」卡显示值与实际选项一致），CLI 等无对话框路径默认 null 行为不变。
  - **测试**（3 个测试文件）：`ProgressViewModelTests` +6 条（N/M 分数、占位符不泄漏、`TotalFiles=0` 不清零分数、`StatsProcessedCount` 分数串、总大小三成员填充、未上报留空）；新增 `ExtractParallelDegreeWiringTests`（5 条源码文本守卫锁接线链路 + 2 条 `ResolveDisplayParallelDegree` 行为重载，文件头注明「守卫只证明接线在位、不证明值流到引擎」的诚实局限）；新增 `ProgressTrackContrastTests`（双主题轨道对比度）。
  - **验证**：Avalonia 构建 0 错误 0 警告；测试 163 通过 / 5 失败（均为预存 `PreviewWebViewLazyInitTests` 环境问题，与本次无关）；Core 615 通过 / 0 失败。

**2026-10-08** — 合并 origin/main（ffac140）→ alpha（10 处冲突全部解决）：① `AGENTS.md` 两侧新增规则并入并重编号——规则 0–16 连续唯一（alpha 的 `CoreLog.Initialize` 保持规则 15，main 的 `CustomFilePickerDialog` 选择器禁令顺延为规则 16）；② 进度文档双向归并——`docs/PROGRESS.md` 与本文档按日期从新到旧交错合并（双方 10-06～10-08 条目齐全），共享层 `####` 组序为 main v0.5.2 → alpha v0.5.1 → 共有 v0.5.0，版本号四处一致 0.5.2（AppConstants.cs / csproj / PLAN.md / PROGRESS.md）；③ `ZipBinaryRewriter.cs` 三处 hunk 语义合成——alpha 的 `Store` 条目追加 × main 的 UTF-8 bit-11 标志，LFH 取 `generalFlags` + `Store ? 0 : 8`；④ `MainWindowViewModel.cs` 取 main 的 `settings` 局部变量并删除死代码 `?? new ArchiveOptions()`（`CreateExtractOptions` 返回非空）。其余 5 文件（`App.axaml.cs`、三语 `strings.*.json`、`MantisZip.UI.Avalonia.Tests.csproj`）逐一核验无残留标记（含缩进标记）、JSON 解析通过。验证：全仓冲突标记为零；Core 构建 0 警告 0 错误 + 测试 615 通过 / 3 跳过（含三语 key 集同步校验 `AllThreeLanguages_HaveSameKeySet`）；Avalonia 临时输出路径构建 0/0 + 测试 149 通过 / 5 失败（TestPreview 夹具缺失为预存环境问题，main 10-06 条目已记载；常规路径构建因运行中实例文件锁未执行）

**2026-10-08** — 版本号更新到 0.5.2（AppConstants.cs + csproj，docs/PLAN.md、docs/PROGRESS.md 顶部当前版本同步）

**2026-10-07** — 进度窗口三计划文档整理标注 + PLAN.md 登记行瘦身（计划类）
  - **背景**：`progress-window-enhancement`（v2）的「原型对应表」误读 v6 原型两组切换器，是返工根因；由此衍生的 `progress-window-prototype-alignment`（纠偏）与 `progress-window-bytes-i18n`（后续）三份文档存在过时/错误描述（已删枚举仍在宣扬、已实施的 Deferred 仍标「明确不做」、登记行超长不可读）。执行后续计划前先做文档整理，避免再被误导。
  - **`progress-window-enhancement.md`（只标注不重写）**：顶部新增「效力状态」表（T1–T4/T8/T9 ✅ 有效；原型对应表 ❌ 作废；`TopDisplayMode`/`DensityMode` ❌ 已删除；统计/ETA/布局 ✅ 框架有效但已重排；F3 归并）；原型对应表整表打作废戳、前两行划掉并写明返工代价；TL;DR 双开关措辞就地加注；**12 个未勾 Acceptance 实测处置**——10 项勾选并附证据（`RecordSkipped` 引擎 10 处 = Zip4+TarGz4+SevenZip2、`BatchIndex` 6 处赋值、三引擎 `ExtractResult` 均由 `ConflictStatsCounter` 快照回填、`ThemeLight/Dark:147-148` 主题键成对、`OnArchiveSwitch` `ProgressViewModel:902`、终值兜底 `:636`、`HasParallelBatches` `:138/:240`、key 集测试保证三语一致），2 项标 `[~]` 作废/部分作废；F3 拆分为 `[~]`（UI 结构类归 alignment F3，密码循环/ETA 归零/统计抽样等 5 条有效条目并入收口清单）。
  - **`progress-window-prototype-alignment.md`**：头部新增「当前状态」块（T1–T11 全部完成、F1/F2/F4 ✅、F3 自动化 8✅/4◐/0✗，**F3 余项 6 条清单**含从 v2 并入的 4 条）；Deferred **#7 回写为已实施**（commit `7505952`，落点 `SourceEntryEnumerator`/`CompressFlow.TrySeedEntryItemsInBackground:332` + 主窗/CLI 两接线，保留历史延期理由），**#2/#3 划掉标注「已转入 bytes-i18n」**，节首加整理注。
  - **`progress-window-bytes-i18n.md`**：任务 6 范围缩窄——原 Step 1（#7 回写）与 Step 2（PLAN.md 行 33 追注）已随本次整理提前完成，改为「Deferred #2/#3 回写（须任务 1–5 完成后）+ 行 34 状态更新」；TL;DR 第 3 点、锚点表、File Structure 同步。
  - **`docs/PLAN.md`（规则 1）**：行 33（原型对齐）由 **3510 字瘦身至 751 字**——收敛为纠偏内容 + F1/F2/F4/F3 进度 + 缺口补齐 + Deferred 去向，执行细节/探针坑/基准陷阱留计划文件；行 32（增强）同步纠偏与标注状态；行 34（字节埋点）回写口径改为「#2/#3（#7 已提前回写）」。校验：仅 3 行变更、UTF-8 无 BOM、CRLF 完整、4 个改动文件均无裸 LF。
  - **未做**：alignment 两项 F3 未勾（真实未完成）、三计划归档迁移（待 F3 收口）。

**2026-10-07** — 新增计划：进度窗口字节埋点 + 语言即时刷新（计划类）
  - **计划**：[progress-window-bytes-i18n.md](../.omo/plans/已完成/progress-window-bytes-i18n.md)（P2，4-6h，7 任务 TDD 分解），配套设计规格 [2026-10-06-progress-bytes-i18n-design.md](superpowers/specs/2026-10-06-progress-bytes-i18n-design.md)。
  - **内容**：① `SevenZipEngine`/`TarGzEngine` 全路径填充 `ArchiveProgress.ProcessedBytes/TotalBytes`（速度/ETA 全格式生效；7z percent 推算、TAR 经新增 `ReadProgressStream` 真实读取字节、跳过条目计字节、跨阶段单调钳制）；② `ProgressViewModel` 订阅 `CultureChanged` 运行中语言即时重灌 + `ProgressWindow.OnClosed` 退订防静态事件泄漏；③ prototype-alignment Deferred #7（通用压缩播种，commit `7505952`）回写。
  - **同步**：`docs/PLAN.md` P2 区新增计划行（规则 1）。仅落盘计划与规格，未实施。

**2026-10-06** — N 组并行压缩联调修复 + 组数 UI 补齐 + 压缩侧列表播种（Avalonia+Core）
  - **修复① 开关传递断链**（`Views/MainWindow.axaml.cs`）：`ShowCompressSettingsDialog` 的「对话框 VM → 执行 VM」拷贝清单漏拷 `MultiThreadedCompression` / `AdaptiveSmartDetect` / `ParallelCompressDegree` → 执行侧 MT 恒 `false` → `IsMultiThreadedEligible` 首条即 false → 引擎恒走串行、从不上报 `BatchIndex` → 进度窗口「详细」被 D6 隐藏（用户现象：只有简约/列表）。补 3 行拷贝。
  - **补齐 Task 5 Step 3 缺失 UI**（`Controls/DynamicFormatOptionsPanel.axaml[.cs]`、`Dialogs/CompressSettingsWindow.axaml.cs`、`ViewModels/CompressSettingsViewModel.cs`）：ZIP 面板多线程开关旁新增「并行压缩组数」`NumericUpDown`（1..16），多线程关闭时整块隐藏（规则 6）；`SnapshotFormatOptionsToViewModel` 快照进 VM；VM 构造自 `AppSettings` 播种。（计划原写放在 `CompressSettingsWindow.axaml`，实测多线程开关在 `DynamicFormatOptionsPanel`，按对称位置落地。）
  - **修复② 点「详细」卡死**（`Dialogs/ProgressWindow.axaml`）：详细行模板用 `{StaticResource RatioToWidthConverter}`，该键仅 `MainWindow.axaml:25` 局部定义（App 级与本窗口均无）→ `x:CompileBindings=False` 下编译期不报、模板**首次实例化**时解析失败。补本窗口资源；两处 `StringNotEmptyConverter` 统一为本窗口 `StringNotEmpty`。
  - **修复③ 单选项不同步**（`Dialogs/ProgressWindow.axaml`）：三模式单选项 `IsChecked` 单向绑 `IsSimpleMode`/`IsDetailedMode`/`IsListMode`，程序化自动切「详细」时按钮同步高亮。
  - **准备态 + 不定进度条**（`ViewModels/ProgressViewModel.cs`、`Dialogs/ProgressWindow.axaml[.cs]`）：`BeginPreparing()`/`EndPreparing()` + 复用既有 `IsIndeterminate`；窗口构造即准备态、首个 `SetProgress` 结束、切换批次档案重入（`SetCurrentBatchItem`）；三语新增 `Progress_Preparing`。
  - **MT 路径进度可见**（`ProgressViewModel` + `Core/Engines/ZipEngine.cs`）：简约面板条新增 `SimpleFileBarValue`（无逐文件百分比时**回退总进度**，`_hasFilePercent` 随每次上报更新）；配合 Core 侧镜像拷贝上报（见共享层）。
  - **压缩侧「列表」播种**（原「经用户决定正式延期」项）：
    - 新增 `Services/CompressFlow.cs` `TrySeedEntryItemsInBackground(pw, request, ct)`：后台枚举、阈值 `MaxSeedEntryCount=5000`、失败/取消放弃、`pw.SeedEntries`（引擎已有条目行时自行跳过，防清掉已上报终态行）；白名单与 `CompressService` 同源（Plan 非空 `IncludedFiles` 并集）。
    - 接线：`ViewModels/MainWindowViewModel.PendingCompressRequest`（`ExecuteCompressFromSettings` 置位）→ `Views/MainWindow.axaml.cs` `RunWithProgress`；CLI `App.axaml.cs` `CompressWithProgress`。
  - **G2 实测结论**：`scripts/bench-zip-mt.cs` 加 `--degrees` 后四轮（text / text-rev / media / mixed，degree 1/2/4/8）显示 **N 组无加速**（degree=1 全面最快或持平，degree=2 最差；倒序对照一致）→ **维持默认 `ParallelCompressDegree = Environment.ProcessorCount`**（全局 `MultiThreadedCompression` 默认关，N 组为 opt-in）。
  - **验证**：UI 构建 0 警告 0 错误；Core **608 通过 / 0 失败 / 3 跳过**（+3）；Avalonia **114 通过 / 0 失败 / 2 跳过**。
  - **i18n / 其他**：三语成对新增 `Progress_Preparing`；`.gitignore` 排除 `.buildout/`（验证用生成本地件，约 7.6GB）。
**2026-10-06** — 修复「测试压缩包」加密包静默失败 + 测试流程对齐解压（✅ 已修复，用户报告「加密 RAR 测试无密码时静默失败弹窗也不出」「rar 没有密码的压缩包测试时进度条也不动」）
  - **根因 1（加密包静默失败）**：`TestArchive` 只从 `_sessionPasswords` 取密码，无会话密码时 `engine.TestArchiveAsync` 以 null 密码快速失败 → 状态栏仅「压缩包测试失败 ❌」，无密码弹窗、无进度。与 `LoadArchiveAsync` 打开流程的密码解析（会话缓存→自动匹配→对话框循环）完全脱节
  - **根因 2（进度条不动，Core 层）**：`Check()`（=7z.dll TestArchive 语义，整包提取校验）阶段不触发 `Extracting` 事件、只触发 `FileExtractionFinished`（每条目 1 次，`e.PercentDone` 为 byte）；旧 `TestArchiveAsync` 在校验阶段无进度上报，且校验后还冗余逐条目 `ExtractFile` 二次解压（约 2 倍工作量，固实包 O(n²)）
  - **修复（Avalonia + Core 双轨）**
    - Core `SevenZipEngine.TestArchiveAsync`：`Check()` 前订阅 `FileExtractionFinished`，用 `e.PercentDone`（`Math.Clamp((double)e.PercentDone, 0, 100)`）+ `e.FileInfo.FileName` 上报 `ArchiveProgress{CurrentFile, PercentComplete, FilePercentComplete}`；**删除冗余逐条目 `ExtractFile` 循环**（编译期修正：`e.FileInfo` 为值类型 `ArchiveFileInfo` 不能用 `?.`、`PercentDone` 为 byte 需显式 double 转换）
    - Avalonia `MainWindowViewModel`：新增公共方法 `TryEnsureArchivePasswordAsync`（对齐解压/打开流程）——会话缓存 → `TryMatchPasswordEx` 密码库自动匹配（`CorruptedOrInvalid` 直接停）→ `ShowPasswordDialog` + `QuickVerifyPasswordEx` 快速验证循环（错密码重试直到正确或取消）；`TestArchive` 测试前先调用：无密码/取消 → `Status_PasswordCancelled` 中止、不再假失败；密码已验证正确但测试仍失败 → `AppMessageBox` 弹「文件损坏」窗（损坏与密码问题区分）
  - **实测（mztest，7z.dll v25.00）**：未加密 RAR `D:\soft\FiberShop v3.1.0 Win.rar` 130MB → True 795ms（旧约 1.4s）；未加密 7z `D:\soft\Chaos Player 2.10.00.7z` 105MB → True 776ms 5 次进度；加密 RAR `D:\soft\Phoenix.rar`（密码 aaa）三态：无密码 null→False 7ms、正确 aaa→True 631ms 89 个进度事件、错误 wrong→False 5ms
  - **验证**：`dotnet build` UI 0 error（3 warning 为既有）、Core 423 通过 / 2 跳过、Avalonia 131 通过 / 5 失败（失败全部为预存环境问题：`TestPreview/attachment-management-0.12.1.zip` 为 gitignore 的测试样本从未入库，与本次改动无关）

**2026-10-05** — N 组并行压缩 Task 3/8：`CompressGroupWithSevenZip` 参数化（Core）
  - **背景**：N 组并行需要每组能独立上报「我是第几组」，并按组身份决定7z 的 `mt` 取值。本 Task **只做参数化、不改行为**，尚无调用方使用批次参数，功能未启用。
  - **改动**：`Engines/ZipEngine.cs`
    - `CompressGroupWithSevenZip` 签名在 `storeProcessedFiles` 之后、`ref DateTime lastReportTime` 之前插入 `int? batchIndex, int? batchCount`（`null` = 旧单组路径）。两个既有调用点（`:1439` 旧单组路径、`:2206` `AddToArchiveAsync`）补 `null, null`，行为完全不变。
    - `mt` 由硬编码 `"on"` 改为 `batchIndex.HasValue ? "off" : "on"`——N 组并行时每组一个压缩器，组间并行度已是 N，组内再 `mt=on` 会造成 N × cores 过度订阅；旧单组路径保持 `mt=on` 不变。
    - 该方法内**每一处** `progress?.Report` 补 `BatchIndex` / `BatchCount`（`:3169` Started 节流上报、`:3219` Finished 逐条目上报），共 2 处，已逐处核查无遗漏。
  - **测试**：`ParallelCompressTests.cs` 新增 `CompressGroupBatchIdentityTests` 3 个用例（累计 8 个）：
    - `CompressGroup_ReportsBatchIndexAndCount`——组身份原样透传到进度上报
    - `CompressGroup_LegacySingleGroupPath_ReportsNoBatchIdentity`——传 `null, null` 时批次字段必须**缺席**（调用方据此回落单通道进度）
    - `CompressGroup_MtSetting_TracksBatchIdentity`——两条路径均产出结构完整的合法 ZIP
    - 夹具用 `InlineProgress<T>` 同步上报（`Progress<T>` 会投递到同步上下文，断言会跑在回调之前）；语料用随机字节确保走满压缩路径而非被 Store 短路。
  - **验证（红→绿）**：签名重构后先跑既有 `ZipEngineTests` **80 通过 / 2 跳过**（证明重构等价）→ 写新测试，`CompressGroup_ReportsBatchIndexAndCount` **失败**（`Collection: []`，批次字段未上报）→ 补 `mt` 分流与两处批次字段后 **3/3 通过**；Task 1 的 `SplitCompressGroupTests` 5/5 不受影响；Core 全量 **591 通过 / 0 失败 / 3 跳过**（588 + 新增 3），Core 构建 0 错误 0 警告。
  - **mt 分流实测（临时探针，已删除）**：4 × 128KB 重复文本语料，`mt=on`（旧路径）938 字节 / 170ms，`mt=off`（组路径）938 字节 / 10ms。**压缩比无差异而耗时 17x**，印证组内 `mt=off` 的必要性。测试中**刻意不断言**两条路径压缩比不等——deflate 分片并行在某些数据分布下压缩比可能持平甚至更优，那是 7z 实现细节而非本引擎契约；并行度收益曲线由 Task 7 的 `bench --degrees` 实测给出。
  - **顺带修正**：`ZipEngineTests.cs` 4 处 `CompressGroupWithSevenZip` 调用点补 `null, null`（签名变更导致的编译错误）；`ParallelCompressTests.cs` 换行归一化为仓库既有的 CRLF + UTF-8 无 BOM。

**2026-10-05** — N 组并行压缩 Task 2 补测：失败路径覆盖 + 修复临时文件清理失效（Core）
  - **背景**：Task 2 完成后自查出 5 个覆盖缺口（见下方「已知覆盖缺口」），其中**失败路径完全没测**最危险——Task 4 会真正调用多源重载去合并各组 ZIP，若失败时有半成品残留或覆盖既有产物，会静默产出损坏压缩包，而 Task 4 的测试只验证「合并成功」、抓不到这类回归。经确认后先补此项再进Task 3。
  - **测试**：`ZipBinaryRewriterMultiSourceTests.cs` 从 5 个增至 **11 个**，新增 6 个：
    - `EmptySourceList_ThrowsArgumentException`——空源列表抛 `ArgumentException`
    - `SfxSource_Throws_AndLeavesNoHalfProduct`——伪 SFX（前置 `MZ`）被拒
    - `EncryptedEntry_Throws_AndLeavesNoHalfProduct`——GPBF bit 0 加密条目被拒
    - `UnsupportedCompressionMethod_Throws_AndLeavesNoHalfProduct`——方法 12 被拒（copy-mode 只接受 0/8/9）
    - `Zip64Source_Throws_AndLeavesNoHalfProduct`——ZIP64 被拒
    - `FailureMidway_LeavesDestinationUntouched`——源 1 已成功复制（临时文件已含真实字节）、源 2 才触发守卫，断言**既有目标文件字节不变**且半成品 `.tmp` 被丢弃
  - **夹具**：合法源沿用既有 `MakeZip`；畸形源新增手写字节的 `MakeRawZip`（含 `Crc32`）——加密标志、奇异压缩方法、ZIP64 结构都是 `System.IO.Compression` 永远不会产出的东西，只能逐字节伪造。ZIP64 需同时伪造 **ZIP64 EOCD record（`0x06064b50`）+ locator（`0x07064b50`，固定 20 字节）**：代码在 EOCD 前 20 字节嗅探locator 签名，仅把 `entryCount` 改成 `0xFFFF` 会落空穿过守卫。
  - **🐛 修复真实缺陷（红→绿）**：新测试暴露出 `ZipBinaryRewriter` 的**临时文件清理在失败时完全失效**。原代码在 `catch` 里调 `CleanupFile(tempDestPath)`，而 `output?.Dispose()` 在其后的 `finally` 里——catch 执行时输出流句柄仍开着，Windows 上 `File.Delete` 对已开句柄的文件失败，而 `CleanupFile` 是 best-effort 吞异常，于是**半成品 `.tmp` 静默残留**。「不产出半成品」这条保证实际并不成立。
    - 修法：新增 `committed` 标志，仅成功原子替换后置 `true`；`CleanupFile` 移入 `finally` 且置于 `output?.Dispose()` **之后**，`catch` 只负责记日志并 `throw`。
    - **单源与多源两个重载同病**，单源路径已在生产启用（方案 A 的 7z+Store 混合组），一并修复。
  - **验证**：以 HEAD（含 bug）版本跑新测试得 **8 通过 / 3 失败**（正是 3 个写流之后才抛守卫的用例；SFX / ZIP64 / 空列表因在**解析阶段**就抛、输出流尚未创建而本就通过），换修复版后 **11 通过 / 0 失败**；Core 全量 **588 通过 / 0 失败 / 3 跳过**（582 + 新增 6），Core 构建 0 错误 0 警告。
  - **遗留的机制疑问（如实记录）**：曾试图把清理挪到 `Dispose` **之前**做反向验证，结果 11 个测试**依然全过**——说明「句柄未释放导致 Windows 拒绝删除」这一推断在本环境下不成立，失败的真实机制尚未查明。已知的可靠事实只有「HEAD 3 失败 / 修复后全过」这一对照实验结论，故保留 `Dispose` 之后再清理的稳妥顺序。
  - **仍未覆盖的缺口（本次未做，非阻塞）**：多源 + `keepEntryNames` 跨源过滤；多源 + `addEntries`（N 组场景下实际是死代码——Task 4 只合并各组 ZIP、不追加条目，此段仅为API 对称而存在，属未测的活代码）；注释继承规则；跨源同名条目去重（ZIP 允许重复条目，当前会静默产生两个同名项）。

**2026-10-05** — N 组并行压缩 Task 2/8：`ZipBinaryRewriter` 多源 copy-mode 重写（Core）
  - **背景**：Task 3/4 中 N 组各自产出一个 ZIP 后，需要把这些 ZIP 字节级拼成最终包。7z 的 `MergeTempZipToWriter` 是「解压再重压」，会丢弃 7z `mt=on` 的并行压缩成果（`4046b6c` 已改为方案 A）。故需要一条**不解压、不重压**的拼接路径。设计见 `docs/superpowers/specs/2026-10-05-mt-progress-display-design.md`，实施计划见 `docs/superpowers/plans/2026-10-05-n-group-parallel-compress.md`（共 8 个 Task，本次为 Task 2）。
  - **改动**：`Core/Utils/ZipBinaryRewriter.cs`
    - 抽出私有 `CopyEntryAsync(...)`，把原单源 Phase 1 的「校验 → 重写 LFH → 原样复制压缩字节 → 收集 CDFH」整段收敛为单一实现，单源路径改为调用它。copy-mode 的字节保真逻辑因此只有一份，多源不会与单源产生行为分叉。
    - 新增重载 `RewriteAsync(IReadOnlyList<string> sourcePaths, string destPath, ...)`：先逐源打开并解析 EOCD + 中央目录（SFX 检出 `MZ` 即拒绝），再按 `sourcePaths` 顺序逐条目复制，**条目顺序即源顺序**；各源压缩方法码无需统一（原样复制，不经解压）。`sourcePaths` 为空抛 `ArgumentException`。
    - 输出先写 `destPath + ".tmp"`，全部条目与中央目录、EOCD 写完后再 `File.Move` 原子替换目标；解析失败、copy-mode 不支持或取消时删除临时文件，**不产出半成品**。
    - 注释规则：显式 `comment` 优先，否则沿用第一个非空源注释，都没有则空串。
    - 单源（`sourcePaths.Count == 1`）直接委托既有单源实现，避免 copy-mode 逻辑出现第二份副本。
    - 源流以 `FileShare.Read | FileShare.Delete` 打开，且在 Phase 1 结束即全部释放（嵌套 `try/finally`），不让 N 个句柄跨越 Phase 2/3。
  - **测试**：新建 `tests/MantisZip.Tests/Utils/ZipBinaryRewriterMultiSourceTests.cs`，5 个用例——两源合并条目齐全、条目内容逐字节可读回、三源条目数为源之和、单源重载等价于多源、成功后临时文件被清理。
  - **⚠ 实施中发现并修正的计划缺陷**：计划 Step 5 的多源实现草稿引用了 `output` / `entriesToWrite` / `existingComment` / `bytesCopied` / `bytesAdded` / `processedEntries` 六个**未声明变量**，且**从未创建输出流**，照抄无法编译。已补全为完整实现。计划给的测试代码亦漏了 `using Xunit;`（既有测试文件为显式引入），已补。
  - **实施判断（与计划草稿的偏离，留档）**：
    - `totalEntries` 权重改按「实际要写出的条目数」计（含 `addEntries`），而非草稿的「跨源条目总数」——与单源路径语义一致，否则 `keepEntryNames` 过滤掉大半条目时进度会提前触顶。
    - 进度分段沿用单源语义：条目复制阶段占 0–90%，中央目录 92%、EOCD 94%、落盘 97%、完成 100%。
  - **⚠ 既有测试的潜伏缺陷被本改动暴露**：`tests/MantisZip.Tests/Utils/ZipBinaryRewriterTests.cs` 的反射辅助方法原先用**不带类型过滤**的 `GetMethod("RewriteAsync", BindingFlags.Public | BindingFlags.Static)` 取方法。新增同名重载后必然抛 `AmbiguousMatchException`，第一次跑全量即出现 12 个失败。已改为传入精确参数类型消歧。编译期调用不受影响（`string` 不会隐式转 `IReadOnlyList<string>`），全仓库仅此一处反射调用 `RewriteAsync`。
  - **顺带修正**：（1）第 353 行 `if (entry.CompressionMethod ...)` 顶格缩进（正好落在抽取出的代码块内）；（2）编辑引入的 1 处孤立 LF，三个受影响文件统一归一化为仓库既有的 CRLF + UTF-8 无 BOM。
  - **验证（红→绿）**：红——`CS1503: 参数 1: 无法从"string[]"转换为"string"` ×5（符合预期）；重构后先确认既有 `ZipBinaryRewriter` 测试 **28/28 仍绿**（证明 `CopyEntryAsync` 抽取行为等价）；绿——新测试 **5 通过 / 0 失败**；Core 全量 **582 通过 / 0 失败 / 3 跳过**（基线 572 + Task 1 的 5 + 本次 5），Core 构建 0 错误 0 警告。
  - **⚠ 已知覆盖缺口（供后续补测）**：计划仅指定 5 个用例，以下均未覆盖——(1) **失败路径**（SFX / 加密 / ZIP64 / 非 0·8·9 压缩方法应抛 `ZipCopyModeException` 且不产出半成品）；(2) 多源 + `keepEntryNames` 跨源过滤；(3) 多源 + `addEntries`（N 组场景下实际是死代码——Task 4 只合并各组 ZIP、不追加条目，此段仅为 API 对称而存在，属未测的活代码）；(4) 注释继承规则；(5) 跨源同名条目未做去重或报错（ZIP 允许重复条目，此处会静默产生两个同名项）。
  - **环境注记**：同 Task 1，本机 Explorer 锁定 `MantisZip.ShellExt.dll` 导致默认输出路径构建报 MSB3021/MSB3027，测试继续用 `-p:BaseOutputPath` 指向**仓库内** `.buildout\` 绕过（`AboutWindowTests.GetRepoRoot()` 要求输出目录位于仓库祖先路径内，不能指向仓库外）。

**2026-10-05** — 归档 ZIP 多线程压缩基准测试脚本 `scripts/bench-zip-mt.cs`（诊断工具）
  - **背景**：N 组并行压缩 Task 7 需要可复现的实测数据支撑「并行度默认值 / 是否推荐开启」的结论。此前 ZIP 多线程路径（`ArchiveOptions.MultiThreadedCompression`）**没有任何实测数据**——`AGENTS.md` 中记载的 4.63x 属于 `OutArchiveFormat.SevenZip` 的 `mt=on`，与本脚本测的 ZIP Store/CompressGroup 混合路径无关，不能直接引用。该脚本此前一直未纳入版本控制。
  - **新增**：`scripts/bench-zip-mt.cs`（872 行），.NET 10 file-based app（`#:project` 引用 `MantisZip.Core.csproj`），实验性诊断脚本、非应用代码，不参与主工程构建。
  - **测量设计**：
    - **2×2 配置矩阵**：D 传统默认（全关）/ A 仅自适应 / B 仅多线程 / C 自适应+多线程，2×2 全组合覆盖
    - **语料**：合成 text（模板拼装类 C# 源码，deflate 约 3-4x，逼近真实熵值）/ media（随机字节，模拟 JPEG·MP4·PNG 等不可压缩内容）/ mixed；`--corpus` 可指定真实文件夹
    - **抗测量偏差**：预热轮不计时（JIT + 7z.dll 加载 + 文件缓存），计时轮**轮换配置顺序**避免文件缓存偏袒先跑者，取最小值与中位数；报告「临时/输出同盘」状态（MT 路径的临时 zip 跨盘会显著改变 IO 成本）
  - **正确性门禁（不只比耗时）**：每个配置跑 `TestArchiveAsync` 做 CRC 校验，并把 `(条目数, 未压缩总字节)` 与基线 D 比对条目指纹——「更快但丢文件」的配置直接判负；任一配置失败即以**非零码退出**，可接入自动化。
  - **进度遥测分析**：统计上报进度相对墙钟的最大/平均领先百分点、是否倒退、末值、`FilePercentComplete` 为 null 的比例。注释中明确写出**领先指标的正确读法**：字节加权与墙钟只在各条目压缩速率一致时同速，语料异质时二者必然发散（实测 mixed 约 +20~22pt、小文本密集 Deflate 约 -31pt），正负**都不代表引擎缺陷**，不可为压低该值改成按时间伪造百分比。逐条目终态（`EntryStatus`）被识别为独立通道单独计数，不与百分比通道混算。
  - **回归哨兵**：脚本自动检测「双重压缩」签名——若 MT 产物与不开 MT 的 D/A **字节级完全一致**，即警告 7z `mt=on` 成果可能又被丢弃。注释中完整记录了 2026-10-04 实测发现、且现已修复的历史缺陷（`MergeTempZipToWriter` 解压重压），保留此检测作为字节保真的长期哨兵。
  - **顺带修正**：修正 `WriteJson` 中一处 `sb.AppendLine` 语句缩进错位（8 空格 → 16 空格，纯代码缩进，不影响字符串内容与 JSON 输出）。
  - **验证**：`dotnet run scripts/bench-zip-mt.cs -- --help` 退出码 0，file-based app 编译通过、帮助输出正常。
  - **⚠ 已知缺口（供 Task 7 处理）**：本脚本**尚无 `--degrees` 选项**，配置矩阵固定为 2×2（自适应 × 多线程）。实施计划 Task 7 步骤 2 写的是用 `--degrees 1,2,4,8` 扫并行度——Task 7 开工时需先给脚本补上按 `ParallelCompressDegree` 扫参的能力，再据此产出并行度收益曲线。
  - **位置说明**：`scripts/` 下已有 `scripts/copy-7z-dll.ps1`，本脚本与之同属开发期工具，不进入发布产物。

**2026-10-05** — N 组并行压缩 Task 1/8：LPT 贪心分组 `SplitCompressGroup`（Core）
  - **背景**：为 ZIP 压缩实现 MantisZip 自主 N 组并行（不再把并行下放给 7z `mt=on`），并展示真实的逐通道字节进度。设计见 `docs/superpowers/specs/2026-10-05-mt-progress-display-design.md`，实施计划见 `docs/superpowers/plans/2026-10-05-n-group-parallel-compress.md`（共 8 个 Task，本次为 Task 1）。
  - **改动**：`Engines/ZipEngine.cs` 新增 `internal static SplitCompressGroup(IReadOnlyList<(string FullPath, string RelativePath)> files, int degree)`，纯函数、无 IO 之外副作用：
    - 文件按大小**降序**排列，**同大小按路径序**，保证分组结果确定性（可复现、可测试）
    - 每轮取当前未分配最大者放入**累计字节最小**的组（LPT / longest-processing-time-first），使最重文件尽早开工、避免长尾残留
    - 返回前**剔除空组**，故实际返回组数可能小于 `degree`——调用方须以返回值为准，不得假定组数 == degree
    - `degree <= 1` 直接返回单组（串行退化）；`files` 为空返回空列表
    - 文件大小经本地函数 `SafeSize` 读 `FileInfo.Length`（包 try/catch），取不到时按 0 计而不抛出
  - **测试**：新建 `tests/MantisZip.Tests/Engines/ParallelCompressTests.cs`，5 个用例——串行退化单组、完整划分（无重复无遗漏）、空组剔除、组数随 degree 增长、LPT 最重文件独占一组。夹具按给定字节数**真实落盘**临时文件并在 `Dispose` 清理。
  - **⚠ 实施中发现并修正的计划缺陷**：计划 Step 1 的 `MakeFiles` 原用虚构路径 `/f{i}.bin`。因分组内部读 `FileInfo.Length`，虚构路径会让所有文件大小恒为 0、LPT 退化为「全进第 0 组」，使 `LargerDegreeYieldsMoreGroups`（断言 2 组 < 4 组）必然失败。已同步修正计划文档与实际测试，避免后续实施者照抄踩坑。
  - **验证（红→绿）**：红——`CS0117: "ZipEngine"未包含"SplitCompressGroup"的定义` ×6（符合预期）；绿——过滤运行 **5 通过 / 0 失败**；Core 全量 **577 通过 / 3 跳过**（基线 572 + 新增 5），无回归；Core 构建 0 错误 0 警告。
  - **环境注记（非代码缺陷）**：本机 Explorer 因 COM 外壳扩展已注册并加载而锁定 `MantisZip.ShellExt.dll`，使默认输出路径下 Avalonia 重建报 MSB3021/MSB3027。测试改用 `-p:BaseOutputPath` 指向仓库外临时目录绕过。

**2026-10-05** — 新增 N 组并行压缩设计规格与实施计划（docs）
  - **背景**：N 组并行压缩开工前先落设计与计划文档，供后续 Task 逐项对照实施与验收。
  - **新增**：
    - `docs/superpowers/specs/2026-10-05-mt-progress-display-design.md`（553 行）——设计规格。已确认的关键决策：
      - **方案 B**：进度窗口在首个有效 `BatchIndex` 到达时由「简约」自动切到「详细」
      - 通道行 **5 列**布局 + 文件名底纹；底纹宽度用 `RatioToWidthConverter`（真实双输入 `MultiBinding`，按 `FileRatio` 渲染）
      - **`ProgressViewModel.SetProgress` 早返回修复**：`UpsertParallelBatch` 须上移到早返回判断之前，否则批次行永不更新
      - 全局进度**按字节加权**；组阶段封顶 **95%**，合并完成后直报 100%；`_isBatchMode` 保持 `false`
      - 并行度：`AppSettings.ParallelCompressDegree` 默认 `Environment.ProcessorCount`、UI 限 1–16；`ArchiveOptions.ParallelCompressDegree` 默认 `0`（运行时取 CPU 数并封顶 16）；N < 2 走串行
      - 进度窗口行模型新增 `FileRatio`，以 `[ObservableProperty]` 承载，确保底纹随进度实时刷新
    - `docs/superpowers/plans/2026-10-05-n-group-parallel-compress.md`（1743 行）——实施计划，8 个 Task 步骤连续编号（Task1 1–4 / Task2 1–7 / Task3 1–8 / Task4 1–8 / Task5 1–5 / Task6 1–10 / Task7 1–3 / Task8 1–7）
  - **计划文档同步修正要点**：Task 7 基准改用 `--degrees 1,2,4,8`；Task 4 补齐 `AddToArchiveAsync` 的 N 组路径；`FileRatio` 改为 `[ObservableProperty]`；`RatioToWidthConverter` 改真实双输入 MultiBinding；XAML 文件名绑定改用 `CurrentFile`（移除不存在的 `FileName`/`IsActive`）；设置链改用 `CompressSettingsViewModel`（不再经 `SettingsWindowViewModel`）；`## Self-Review` 按实际源码重写。
  - **范围**：纯文档提交，不含代码改动。

**2026-10-05** — 修复 7z `mt=on` 并行压缩成果被 100% 丢弃（方案 A：删除 `MergeTempZipToWriter`）
  - **背景**：ZIP 自适应压缩的「多线程」模式（实验性）把纯压缩文件交给 SharpSevenZip 以 `mt=on` 并行压缩，得到 7z 临时产物后需要合并回 ZipWriter 以追加 Store 类条目。
  - **根因**：合并实现 `MergeTempZipToWriter` 的策略与「多线程压缩」的目的直接冲突——它把 7z 产物**解压回原始字节、再用 .NET Deflate 重压**。`mt=on` 的全部价值在于用 7z 高阶压缩器产出更小的字节，该方法把这份成果丢掉重压，后果有三：① 并行压缩成果 100% 作废（此前实测的 4.63x 加速全部浪费）；② 文件被压两遍，耗时反而高于串行；③ 最终压缩级别与用户在 UI 选择的设置脱钩（`options.CompressionLevel` 不再决定产物字节）。
  - **改动（方案 A：ZIP 内容以 7z 产物为准）**：
    - `Engines/ZipEngine.cs`：删除 `MergeTempZipToWriter`。纯压缩组（`storeGroup` 为空）直接 `File.Move` 7z 产物为最终 zip，字节零改写；混合组改走 `ZipBinaryRewriter` copy-mode 重写——原样复制 7z 已压缩条目 + 以 `Store` 追加其余条目。
    - `Utils/ZipBinaryRewriter.cs`：`NewEntry` 新增 `Store` 参数（默认 `false`）。`true` = 按压缩方法 0（Store）直写、字节透传不过 Deflate——已压缩载荷必须走此路径，否则会被二次压缩；`false` = Deflate at `Optimal`（原行为）。补齐 5 个 `<param>` 文档说明两种语义。
    - `Utils/ZipBinaryRewriter.cs`：copy-mode 校验由「仅接受方法 0/8」放宽为「接受 0 / 8 / **9**（Deflate64）」。混合场景下 7z 可能产出 Deflate64 条目，此前会被判为不支持而抛 `ZipCopyModeException`。
  - **回归测试**：`tests/MantisZip.Tests/Engines/ZipEngineTests.cs` 新增「MT 压缩字节保真」用例组（`CompressAsync_MultiThreaded_PreservesSevenZipCompressedBytes` / `AddToArchiveAsync_MultiThreaded_PreservesSevenZipCompressedBytes`），锁定 7z 压缩字节不被解压重压。语料用**纯可压缩内容**（仅 `.txt`，每份 3000 行重复文本）确保 `storeGroup` 为空、全部条目走 CompressGroup（7z `mt=on`），使断言有区分度。共 590 行新增测试。
  - **验证**：`dotnet build src/MantisZip.Core` 0 警告 0 错误；Core 全量 **577 通过 / 3 跳过**，等于基线 572 + 新增 5，无回归。
  - **注**：本条与下方 `2026-09-18` 条目内「⚠ 后续修正」小节为同一改动的两处记录——09-18 条目保留当时实现原貌并加注修正，本条按日期记录完整改动与验证。

**2026-10-04** — 修复 CLI 解压路径缺失列表模式播种与「并行」卡（缺口范围复核为两个叶子）
  - **背景**：上一条同日记录里「已记录功能缺口」指出 CLI 解压绕过 `ExtractFlow`，导致 ZIP 列表模式为空、「并行」卡恒不出现。用户当日确认补齐（`等下，我改主意了。还是补齐吧。不过请你先提交git`）。
  - **根因**：`ProgressWindow.SeedEntries` / `SetParallelDegree` 仅由 `ExtractFlow` 建立，而 CLI 解压叶子**直连 `engine.ExtractAsync`**、绕过 `ExtractFlow.ExtractAsync`（后者内部已调 `TrySeedEntryItemsInBackground` 与 `SetParallelDegree`）。`App.axaml.cs` 内共 3 处 `engine.ExtractAsync`：`:1322` 走 `ExtractFlow.ExtractAsync`（本就正常），另两处需补。
  - **⚠️ 范围修正（本次最大发现）**：缺口**不止多文件批处理叶子**。路由在 `App.axaml.cs:249-254` 分叉——`Count == 1` → `RunExtractCliAsync` → `RunCliExtractWithProgressAsync`（单文件叶子）；`Count > 1` → `RunCliDirectExtractBatchAsync`（多文件叶子）。**上一轮自动化取证用的正是单个压缩包，实际命中的一直是单文件叶子**，这解释了「只改批处理叶子后运行时毫无变化」的假象。两个叶子现已同时接线。
  - **改动**：
    - `Services/ExtractFlow.cs`：`ResolveDisplayParallelDegree`、`TrySeedEntryItemsInBackground` 由 `private` 放宽为 `internal` 供 CLI 复用（纯可见性放宽，行为不变；注释补明 CLI 绕过原因）。
    - `App.axaml.cs` 单文件叶子（`RunCliExtractWithProgressAsync`，`:1083`）：解压启动前 `TrySeedEntryItemsInBackground(...)` + `SetParallelDegree(...)`；无需 `ClearEntries`——`InitBatchMode`/`SetCurrentBatchItem` 已清空条目行并把并行度归零。
    - `App.axaml.cs` 多文件叶子（`RunCliDirectExtractBatchAsync`，`:1415`）：额外 `ClearEntries()`（`InitBatchMode` 每批只清一次，**逐包必须清**，否则第 2 包显示第 1 包的行）+ 并行度**逐包重算**（非 zip/7z 返回 1 → `HasParallelDegree=false`，该卡自动隐藏，符合规则 6）。
    - `tests/MantisZip.UI.Avalonia.Tests/ProgressViewModelTests.cs`：播种路径此前**零覆盖**（只覆盖了未播种的 upsert 兜底），新增 5 条——建行顺序与 Pending/本地化文案、二次播种清掉旧行、**播种→终态事件原地更新不重复行**、`ClearEntryItems` 同步重置 key 索引（同名 key 终态事件须新建行而非改废弃对象）、`HasEntryItems` 通知。
  - **验证**：构建 0 警告 0 错误；Avalonia 测试 **114/0/2**（109 → 114）、Core **549/0/3** 与基线一致，无回归。
  - **运行时复验（已执行，结论分项）**：
    - ✅ **「并行」卡 —— 决定性证据**。`--extract-here` 单文件（15,000 × 32KB ZIP，`ParallelExtractDegree=20`）切「完整」密度后，UIA 全量枚举文本元素得到 `⚙ / 并行 / 20`，数值 20 与设置值及 `Environment.ProcessorCount` 一致。修复前单文件叶子不调 `SetParallelDegree` → `HasParallelDegree=false` → 该卡**不可能渲染**，故此项证明该叶子的并行度接线确已生效（与播种同一叶子、同一段代码，互为支撑）。
    - ✅ **播种 —— 决定性证据（`SizeText` 判据，与视口/时序/串并行无关）**。判据链：行模板第 3 列绑 `EntryProgressItem.SizeText`（`ProgressWindow.axaml:458-461`，注释「SizeText 未知时为空串，不显示 "0 B"」）；`SizeText => _size > 0 ? FormatUtil.FormatSize(_size) : string.Empty`（`Core/Models/EntryProgressItem.cs:88`）；`SeedEntryItems` 建行时设 `Size = size`（`ProgressViewModel.cs:633-644`），而 `UpdateEntryStatus` 的 upsert 兜底建行**不设 `Size`**（`:661-670`）⇒ **兜底行的 `SizeText` 恒为空串**。实测 `--extract-here` 单文件 51 条目 ZIP（1×1000MB + 50×1MB，归档序 `big.bin` 首），列表模式行渲染为 `big.bin | 1000 MB | 40%`、`small_000.bin | 1 MB | 已完成` —— `SizeText` **非空** ⇒ `Size > 0` ⇒ 这些行只可能由 `SeedEntryItems` 建立，播种在 CLI 单文件叶子运行时**确已生效**。
    - **为何始终捕不到 `○等待`（Pending）行——结构性原因，勿再徒劳**：并行解压按**体积降序**启动条目，列表头部必然是已启动的条目（`⏳ Active` / `✅ 已完成`），`Pending` 行恒排在视口之外；且切「列表」需真实鼠标点击（≈0.5–0.7s），期间小文件早已终态。**UIA 对虚拟化 `ListBox` 只实体化约 7–8 行**，故按 UIA 元素总数反推行数无效（此前 `activeRowsVisible=47` 即由此误出）。结论：判播种应查 `SizeText` 是否非空，**不要**追逐 `○等待`。
  - **探针方法论修正（本轮踩坑，勿重蹈）**：
    - **输出目录必须每次唯一**：复用残留目录会触发模态冲突框把窗口冻在 0%，表现为「窗口瞬现即灭、轮询抓不到」，极易误判为「窗口没出现」。曾因此连续两轮 `FAIL_NO_WINDOW`。
    - **枚举顶层窗口不能用 `ControlType` 的 `PropertyCondition`**：对本应用 `ProgressWindow` 匹配不到（连抓两轮失败）。有效解法是 `TrueCondition` + `ProcessId`/`ClassName` 过滤。`x:Name` → `AutomationId` 的映射本身是可用的（`aid='ModeNameOnlyRadio'` 等均取到）。
    - **密度是统计卡的宿主**：XAML 注释 `完整：+ 统计卡` 说明统计卡行挂在「完整」档下，尽管卡自身 `IsVisible` 只绑 `HasParallelDegree`；只看卡自身绑定会漏判祖先密度门控。
    - **自造假象一例**：某版探针把 `activeRowsVisible` 报成 47，实际 dump 中 `⏳` 为 0 个——47 是元素总数漏进正则。该指标已作废。
    - **控制台 mojibake 不可用于判读 CJK**：PS 5.1 按 ANSI 解析无 BOM 输出，中文全变乱码；须写入 UTF-8 文件后再读。脚本内构造中文串用码点（`[char]0x5E76+[char]0x884C`）以规避。**且 dump 必须无条件落盘**——只在命中分支写文件，未命中时就没有任何可读产物，会被迫回头读控制台乱码并据此误判（本轮即因此差点误判播种失效）。
    - **启动期调 `FindAll` 会抛 `ElementNotAvailableException`**（内含 "Creating Event for process connection"）：进程刚启动、UIA 尚未建立连接时枚举桌面即抛。若脚本设了 `$ErrorActionPreference='Stop'`，**整个探针会被这一下直接掐死**，表现为「应用明明活着却报失败」。改法：设 `Continue` + `try/catch` 包住每次枚举。
    - **窗口类名/标题都不含 "Progress"**：实测类名为 `Avalonia-<guid>`、标题为 `正在解压...`，因此任何 `-match 'Progress|MantisZip'` 的名字过滤**永远匹配不到**。可靠定位：Win32 `EnumWindows` 取本 PID 下 `IsWindowVisible` 且类名以 `Avalonia-` 开头的 HWND（`IME` / `AvaloniaMessageWindow` / `AvaloniaSimpleWindow-<guid>` 类名均不同，可排除），再用 `AutomationElement.FromHandle($hwnd)` 包成 UIA 元素——**同时绕开桌面枚举的启动竞态与名字猜测**。
    - **`--help` 带 stdout 重定向会崩溃**（未处理异常 `Dispatcher shut down`，退出码 `0xE0434352`）——本轮顺带发现，**未调查**，是否必须重定向亦未验证；与本次播种/并行度改动无关，登记为待查项。
    - **待查项：串行度是否真的作用于引擎**。设 `ParallelExtractDegree=1` 后「并行」卡确实隐藏（显示层已生效），但同一样本中 `已处理 47` + `big.bin 40%` + `566 MB/s` + 总进度 `42%`，与「`big.bin` 与 50 个小文件**并发**推进」（≈400MB + 50MB ≈ 450MB ≈ 1050MB 的 42%）在算术上吻合。故**引擎实际并行度未验证**，不可拿本轮样本论证串行行为；本轮播种结论不依赖该点（`SizeText` 判据与串并行无关）。
  - **附带修正两处取证误差**（避免后续复现踩坑）：① 早期「TAR/GZ 无窗口」是 PowerShell `[int]($i/1000)` 舍入到尚未创建的 `g30` 加单实例残留造成的测试假象，实测窗口存在；② 「extracted 4000/4000」曾误数源目录而非解压输出目录（`extract-here` 落在压缩包同级），已改为统计真实输出目录。

**2026-10-04** — 进度窗口原型对齐改造 T1–T11 全部落地（纠偏 v2 计划的原型误读）
  - **背景**：`progress-window-enhancement.md` v2 的「原型对应表」误读了 v6 原型——把原型的「简约/详细/列表」当成「全路径/仅目录/仅文件名」，把「少/中/完整」当成「紧凑/标准/宽松」，导致 8 个点跑偏。新计划 `.omo/plans/未开始/progress-window-prototype-alignment.md` 纠偏，承接上一提交（`660fbf3` T1–T6）的数据层。
  - **T1–T4 Core 层（逐条目遥测，不改 `IArchiveEngine` 签名）**：
    - `Abstractions/ArchiveEngine.cs`：`ArchiveProgress` 新增 `EntryKey` + `EntryStatus`（nullable 可选，存量构造不受影响）
    - 新增 `Models/EntryProgressItem.cs`：UI 侧行模型（`EntryRowState` = Pending/Active/Completed/Failed/Skipped/Overwritten）
    - `Engines/ZipEngine.cs`（3 处）、`Engines/SevenZipEngine.cs`（4 处）、`Engines/TarGzEngine.cs`（2 处）：共 **9 处埋点**复用既有 `FileConflictHelper.ResolvePathAsync` / `ConflictStatsCounter` 站点，不新增计数路径
    - `Models/ProgressBatchItem.cs`：批次行统计字段扩展
    - **锁外 Report 硬约束**（AGENTS.md 记录过锁内 Report 致 25× 回退）：共享字段先在锁内拷贝、释放后再 `progress?.Report()`
  - **T5–T6 UI 模型/VM 层**：
    - `Models/ProgressDisplayMode.cs`：**删除** `TopDisplayMode` + `DensityMode`，替换为原型语义的 `ProgressContentMode`（Compact/Detailed/List）+ `ProgressDensityLevel`（Minimal/Standard/Full）
    - `Models/ParallelBatchProgressItem.cs`：批次行改用真实 `ParallelExtractDegree` 元数据（替换假「进程 N 线程」）
    - `ViewModels/ProgressViewModel.cs`：`SetProgress` 消费 `EntryKey`/`EntryStatus`，未播种时收到报告即 upsert 新行（兼容 TAR/GZ 渐进模式）；`RefreshTimeDisplay()` 时间/ETA；冲突统计组 `HasConflictStats`（压缩路径不上报保持隐藏，规则 6 统一隐藏而非禁用）；末档案 100% 终值兜底写行统计
  - **T7–T9 布局与面板**：
    - `Dialogs/ProgressWindow.axaml`：**10 行 → 7 行**网格重写，批处理列表上移至窗口顶部、整体信息区下沉加独立底色；5 张图标统计卡
    - 内容模式三 RadioButton + 信息量分级三档；详细模式面板**复用真实并行批次**（标签「批次」而非「线程」），无并行批次时整块隐藏（规则 6）
    - 列表模式 4 列（图标/文件名/大小/状态）逐文件 6 态 + 虚拟化；`ItemsControl` 行高走 `ControlHeightSm`、批次行走 `ControlHeightMd`（规则 7，三档实测 22/26/30 与 28/32/38）
  - **T10 补漏**：失败行**内错误消息**渲染（此前 `ErrorMessage` 只写不显示）+ 复制 toast + 密码徽标入场动画（`BatchPasswordState` Matching→Matched→None 时序）
  - **T11 测试与文案**：`ProgressViewModelTests.cs` 重写 + 新增 `ProgressWindowXamlTests.cs`（XAML 布局断言）；三语 `strings.*.json` **各 +32 key**（较基线 `9551e18` 净新增 32、净删除 0），`AboutWindowTests.AllThreeLanguages_HaveSameKeySet` 通过
  - **播种策略（D7 分档）**：`ExtractFlow` 新增 `TrySeedEntryItemsInBackground`——ZIP/7z 走 `ListEntriesAsync`（仅读头，廉价，含「○等待」行），TAR/GZ **不播种**（其 `ListEntriesAsync` 是全流扫描，成本≈解压一次），任意路径条目数 > 5000 转渐进；播种为 **fire-and-forget**（`_ = SeedEntryItemsAsync(...)` 不 await），与解压并发
  - **新增** `Services/PasswordRetryLoop.cs`：错密码循环重弹兜底（取消→行标 `Status_PasswordCancelled` 批继续）
  - **通用压缩路径播种经用户决定正式延期**：压缩侧要拿全量条目须先列目录再压缩，对 TAR/GZ 违反 D7、对 zip/7z 多一次 `ListEntriesAsync` I/O，收益不抵成本。恢复条件：压缩流程能零额外 I/O 获得源条目全集
  - **验证（F1–F4）**：
    - F1 `dotnet build`（`/p:SkipShellExtCopy=true` 规避 Explorer 占用 ShellExt.dll）**0 错误 0 警告**
    - F2 **Core 549 通过 / 0 失败 / 3 跳过**；**Avalonia 109 通过 / 0 失败 / 2 跳过**
    - F4 六场景基准**中位数回退均 ≤3%**：ZIP 串行 −0.5% / parallel `progress=null` +1.5%（最大回退）/ parallel `Interlocked` −2.2% / 7z −2.2% / 压缩 −1.2% / 列表模式并发播种 +0.7%
    - F3 自动化取证 **8✅ / 4◐ / 0✗**：UI Automation + 真实鼠标点击（`SendInput`——RadioButton 用 `Click=`，UIA `SelectionItemPattern.Select()` 只改选中态不触发处理器）+ 像素采样；实测内容模式双向切换、详细模式正/负向可见性、密度三档、明暗主题主色与声明调色板逐一吻合、Rule 7 行高三档、压缩+解压双路径真实进度；**批次级 `❌ 出错` + 行内 `Failed to locate the Zip Header` + `完成 0 项，失败 1 项`**（证明 `ErrorMessage` 只写不显示已修复）；TAR/GZ 进度窗口 t+1.7s 出现、300/300 解压成功退出码 0
    - 两处基准陷阱已记录：多线程共享字段消费者致伪回退 +10.1%（不可复现，真实 UI 消费者为 `Dispatcher.UIThread.Post` 入队）、列表模式须按 fire-and-forget 建模（同步 await 播种会假报 +7.3%）
  - **已记录功能缺口（用户已确认补齐，待实施）**：CLI 批处理解压（`--extract-here`/`--extract-to-name`/`--extract-smart`）的 `RunCliDirectExtractBatchAsync`（`App.axaml.cs:1415`）**直连 `engine.ExtractAsync` 绕过 `ExtractFlow`**，致 **ZIP** 列表模式为空且「并行」卡不出现；主窗口解压路径不受影响。取证注意：`--extract <path>` 遵循 `AppSettings.ExtractDestination`（默认 `ask`）会停在目录选择框，自动化须用 `--extract-here`
  - **非阻塞瑕疵**（已记录待后续）：内容模式/密度 RadioButton 的 `AutomationId` 仍用旧枚举语义命名（`ModeFullPathRadio`/`ModeDirOnlyRadio`/`ModeNameOnlyRadio`/`Density*Radio`）；`PauseButton`/`CancelButton` 可访问名取到 `Avalonia.Controls.StackPanel`
  - **未完成（F3 残余，均需人眼）**：纯观感（配色美观度/动画流畅度/裁切/失败行是否实际呈红）、条目级 6 态中 4 态（`⏳n%`/`○等待`/`⏭跳过`/`已覆盖`）、密码徽标 `🔑`/熄灭终态 + Flyout + 复制 toast、主窗口路径并行卡正向、TAR/GZ **列表模式**渐进建行、10 万条目 UI 流畅度

**2026-10-04** — 修复点击任意条目即崩溃（WebView2 初始化异常逃逸）（✅ 已修复，用户报告「点压缩包内条目后应用无提示退出」）
  - **根因（症状放大）**：`PreviewPanel.axaml` 把 `NativeWebView` **常驻在活动视觉树**中。Avalonia 的 `NativeWebView` 在 `OnAttached` 时初始化 WebView2，而**任何**预览都会走到 attach —— 包括点目录、点不支持预览的格式。于是「WebView2 初始化失败」这个本只该影响 HTML 预览的故障，被放大成**任何条目都崩溃**
  - **★ 异常为何会终止进程（两层）**：① WebView2 初始化是异步的，失败异常在 UI 线程 Dispatcher 上抛出时，栈上早已没有 `ShowPreviewAsync` 的 try/catch（已跨 await 边界）；② 应用**没有任何 Dispatcher 未处理异常订阅者** → 未捕获异常直接杀进程。故现象是「无提示直接退出」而非报错弹窗
  - **实测证据**：用户环境 ja-JP Win11 报 `E_ACCESSDENIED (0x80070005)`；headless 环境复现为 `RPC_E_CHANGED_MODE (0x80010106)`。二者同源于 `NativeWebView.OnAttached`，**与系统语言无关**（曾误判 locale，已排除）
  - **修复（三层 + 两个衍生缺陷）**
    - `PreviewPanel.axaml` 移除常驻 WebView，改为空 `WebViewHost` 容器 + `EnsureWebViewForHtml()` **仅在 HTML 预览时惰性创建**（惰性而非彻底移除，因 HTML 预览仍走 WebView 双轨 + ReverseMarkdown 降级）
    - `MainWindowViewModel.ShowPreviewAsync` 对 `entry.IsDirectory` **短路**到 `ShowUnsupported()` 并跳过提取 —— 目录本就没有可预览内容
    - `InstallWebViewGuard()` 订阅 `DispatcherUnhandledException`，命中 `LooksLikeWebViewFailure()` 时标记 `e.Handled=true` 并走 `HandleWebViewUnavailable()` → 自动降级 ReverseMarkdown
    - **衍生缺陷 1（竞态）**：attach 之后才抛的异常与 `NavigationCompleted` 失败几乎同时发生，原逻辑在导航失败时**提前关闭守卫窗口**，使异常重新无人接管。新增 `_liveWebView` 跟踪 attach 到的实例（attach 前登记、拆卸后清空），守卫条件改为「创建窗口存在 **或** 有存活 WebView」，且**仅 `e.IsSuccess` 时关窗**
    - **衍生缺陷 2（跨用例竞态）**：`_webViewGuardInstalled` 是静态 bool，只在**首个** Dispatcher 上订阅过；测试套件每个用例各自新建 Dispatcher，后续用例实际**根本没有守卫**，导致全量套件偶发失败。改为 `_guardedDispatcher` 记录已订阅的 Dispatcher 实例，配合静态 `OnWebViewGuardUnhandledException` 按实例幂等安装
  - **降级路径修正**：原降级方法按**压缩包内部路径** `File.ReadAllBytesAsync` 读 HTML —— 该路径在归档内并不存在，必然失败。改为新增同步 `PreviewViewModel.ShowHtmlFallbackFromSource(string? html)`，直接消费已在内存中的 `HtmlSourceContent`；确认全仓无引用后删除基于文件路径的死方法 `ShowHtmlFallback(string)`
  - **决策：按用户明确要求走方案 A+B** —— **不强制下载 WebView2**、不引入 `Microsoft.Web.WebView2.Core` 直接依赖；WebView2 缺失或初始化失败一律降级而非崩溃。守卫基于异常类型栈特征匹配，不依赖 SDK API
  - **测试**：新增 `PreviewWebViewLazyInitTests` **6 条**，替换探索性的 `DirectoryPreviewCrashReproTests`（已删除）。**关键修正**：初版两条用例在 `PreviewPanel` 挂载**前**就断言，属**空转测试**（等于没覆盖 attach 路径），现改为先建面板 + `window.Show()` + pump 再触发预览；目录用例补 `measure/arrange` 后断言 Bounds 有效，证明控件真实参与布局而非被短路跳过
  - **phase1 `IsPreviewVisible=True` 的解释（非缺陷）**：`window.Show()` 之后异步预览可能已完成，故「面板已可见」与「尚未点击任何条目」并存；真正的不变式是**点击前 `WebViewHost.Content == null`**，已由断言锁定。测试日志标签由 `[phase1] hidden` 改为 `[phase1] attached` 以如实描述
  - **验证**：Avalonia **136 通过 / 0 失败 / 3 跳过**（139）、Core **423 通过 / 0 失败 / 2 跳过**（425）、`dotnet build -c Release` exit 0（2 warning 为既有：`TextEncodingDetector.cs:121` CS8604、`PreviewViewModel.cs:1406,1442` CS0618 `Bitmap.Save` 已过时）
  - **⚠ LSP 环境问题（非本次改动引入）**：本机 Roslyn LSP 报约 900 个 CS0246/CS0103，连 `using Avalonia;`、`InitializeComponent`、所有 `x:Name` 字段、全部 `[ObservableProperty]` 生成成员都无法解析。**用 `git stash` 在 pristine HEAD 上复现完全相同的错误**（甚至报出 HEAD 才有的 `HtmlPreviewWebView`/`ShowHtmlFallback`，可证错误与本次改动无关），确认 LSP 未加载项目引用与 source generator 输出（`lsp_status` 显示 `Active LSP clients: 0`）。中途曾因未打开文件返回「No diagnostics found」误判为项目加载正常 —— 该结果只是**未被分析**的假阴性。**结论：本项目以编译器与测试为门禁，LSP 不可作门禁**（同一手法亦用于确认上述 2 个 build warning 为既有）
  - **未验证**：headless 环境只能模拟 WebView2 **失败**路径；真实**成功**渲染仍需用户实机确认

**2026-10-01** — ZIP 中文文件名编码修复（✅ 已修复，用户报告「拖拽添加中文文件到压缩包后乱码」）
  - **根因 1（用户可见症状）**：`ZipBinaryRewriter.CompressNewEntry` 构造 LFH/CDFH 时硬编码 `Flags: 0`，写 UTF-8 文件名时**从不置 bit 11**。APPNOTE 6.4.4 要求文件名含高位字符时必须置位，否则解码器回退 CP437 → 7-Zip/WinRAR/资源管理器/`unzip` 显示乱码。**为何应用内看不出来**：`OpenArchiveWithEncodingFallback` 的 `LooksLikeValidCjk` 启发式把 UTF-8 字节猜对了，故本应用内自测正常、外部工具才暴露 —— 这也是该缺陷长期潜伏的原因。压缩对话框走 SharpCompress `ZipWriter`（自动置位）故不受影响
  - **根因 2（更深层，删文件时损坏其它条目）**：`ReadCentralDirectory` 固定 `Encoding.UTF8.GetString(fileNameBytes)` 解码，`WriteCentralDirectory` 又用传入 `encoding` 重编码 → 「解码→重编码」往返对非 UTF-8 编码的条目必然损坏。`encoding` 参数只管输出、从不影响输入解码。**实测确认删除匹配逻辑本身无误**（keepSet 反向筛选 + OrdinalIgnoreCase 归一名，三种场景含修复前坏包均精确删除），坏的是重写环节把存活条目改成了乱码
  - **根因 3**：Add/Delete 路径的编码来源是 `ZipHasUtf8Flag(archivePath)` 启发式而非用户设置，`AppSettings.ZipEncoding` 在这两条路径上完全失效
  - **修复**：`CdEntry` 新增 `RawFileNameBytes`（既有条目文件名原始字节），`WriteCentralDirectory` 原样写回、不参与往返；解码改为按 bit 11 / fallback 判定；新增 `ResolveFileNameEncoding`（显式设置优先），`IArchiveEngine.DeleteEntriesAsync` 加 `ArchiveOptions?` 参数、`MainWindowViewModel.DeleteFiles` 透传 `settings.ZipEncoding`（与 `AddFilesToArchiveAsync` 同源）
  - **★ 方法论教训**：第一轮只修了根因 3 就以为完成，写完测试**注入旧代码测试照样通过** —— 空转测试差点交付。原因是 copy-mode 保留原始 bit 11，启发式与显式设置在 UTF-8 包上结果相同。改写为「GBK 包逐字节比对删除前后存活条目」才真正锁住根因 2，负控制验证旧行为立即 FAIL。**空转测试的特征：注入缺陷后仍然全绿**
  - **测试**：新增 7 条（`ZipEngineTests`），关键 2 条为 `DeleteEntriesAsync_NonUtf8Archive_SurvivingEntriesKeepOriginalBytes`（逐字节比对）与 `DeleteEntriesAsync_SameNameDifferentDirs_DeletesOnlyTarget`（同名不同目录不误删）。Core 423 通过 / UI 130 通过 / build 0 error
  - **对既有乱码包的效果**：文件名现在能正确读回（解码按 bit 11 判定），删除也不再损坏其它条目；但磁盘上的字节仍是坏的，**被外部工具打开仍会乱码**，需重新压缩一次才能彻底修正

**2026-10-01** — v0.5.1 版本发布准备（✅ 已完成）
  - **版本号 6 处同步升至 0.5.1**：`AppConstants.cs:11`（`Version = "0.5.1"`）、`MantisZip.UI.Avalonia.csproj:12`（`<Version>0.5.1</Version>`）、`installer.iss:6` 与 `installer-selfcontained.iss:8`（`#define MyAppVersion "0.5.1"`，原兜底值均停在 `0.4.4`）、`docs/PLAN.md:7` 与 `docs/PROGRESS.md:10`（当前版本）
  - **RELEASE_NOTES.md 新增 `## v0.5.1` 章节**：格式对齐 v0.4.5（段落式文件说明 + 中英对照成对条目），未设「版本介绍」小节（v0.5.0 大版本专属）；内容取自 `v0.5.0..HEAD` 的 59 条非合并提交，分 6 组：新预览格式 / 性能 / 交互 / 新增语言 / 修复 / 依赖升级
  - **截图**：`docs/images/version/v0.5.1/` 下 4 张（`ApngPreview` / `TgaPreview` / `ParallelExtract` / `PreserveFullPathToggle`），附 `README.md` 记录文件名与内容对照
  - **发布说明内容纪律**：条目须逐条核实「是否真落地」，不可仅凭提交信息转述。本次剔除 2 条未实施项 —— AVIF 预览（有 feat/fix 提交但条目已从发布说明移除）、进度窗口密度模式（**纯计划未实施**：`.omo/plans/未开始/progress-window-enhancement.md` 26 个任务零勾选，代码无密度模式实现，对应提交自述「中等已处理」即中途停止）
  - **⚠ 已知遗留**：`Preview_ImageLoadFailed` 本地化键已随 AVIF 提交引入，但当前 build 仍有 6 个既有 warning（`TextEncodingDetector.cs:121` CS8604、`PreviewViewModel.cs:1406,1442` CS0618），「修复编译警告」因无法验证清零而未写入发布说明

**2026-10-01** — 解压选择器「保留完整路径」开关 + 左下通用参数区实施完成（✅ 已实现）
  - **★ 核心缺陷修复**：`ShowExtractFolderAsync` 原返回 `Task<string?>`，**丢弃**用户在弹窗内表达的勾选意图，调用方拿到路径后**回头独立读** `settings.ExtractPreserveFullPath`（`MainWindowViewModel.cs:2375`、`DragDropService.cs:105`）——形成「预览所见 ≠ 实际落盘」。新增 `Dialogs/ExtractPickResult.cs`（`public sealed record ExtractPickResult(string DestPath, bool PreserveFullPath)`）作强类型返回通道，贯穿两个有对话框的消费点
  - **参数区通用宿主**（用户新增需求，取代原「预览面板标题行右侧复选框」方案）：`RootGrid` `RowDefinitions` 由 `Auto,*,Auto,Auto` 改为 `Auto,*,Auto,Auto,Auto`，新增第 3 行参数区（浏览器网格下方、确定/取消上方，左对齐），**确定/取消 `Grid.Row` 同步 3→4**（漏改会重叠且**不报编译错**）。实现为 `Dialogs/PickerOptionItem.cs`（`public sealed` + `ObservableObject`，含 `Key`/`Label`/`IsChecked`/`IsEnabled`/`DisabledHint`）+ 对话框内 `AddOption(key, labelKey, initial, onChanged, isEnabled, disabledHintKey)` 注册表；**渲染层只遍历注册表生成「标签 + 控件」，不认识任何具体 key** → 新增参数只扩展注册项，不改渲染层与布局；注册表为空则整区 `IsVisible=false`（规则 6）。`ExtractFolderPanel` **零改动**
  - **关键实现决策**
    - `ExtractPickResult` **刻意不泛化**为参数字典：类型系统必须保证值一定传到解压侧（正是本缺陷的根因），泛化会削弱它；未来真需动态参数时再扩展（YAGNI）。`CollectOptions()` 经评估为死代码并删除
    - 容器用 `Grid ColumnDefinitions="Auto,*"` 而非横向 `StackPanel` ——后者沿 orientation 给子项**无穷宽度**，`WrapPanel` 拿到 ∞ 就永不换行，整区溢出窗口
    - 禁用提示用 Avalonia 12.0.4 提供的 `ToolTip.ShowOnDisabled="True"` + `Tip="{Binding DisabledHint}"`（禁用控件不派发指针事件，ToolTip 默认永不弹出；`DisabledHint` 为 null 时提示服务不打开，天然满足「可用时不提示」）——比原设计的独立 `?` 触发器节点更简，一次性删掉 `?` 节点、派生属性、手动 `RaiseChanged` 三样机制
    - `MainWindowViewModel.ExtractSelectedEntriesCoreAsync` 用 `bool? preserveFullPath = null`：无对话框入口（`ExtractSelectedHere`）传 `null`，由唯一一处 `preserveFullPath ?? settings.ExtractPreserveFullPath`（`:2375`）兜底，**避免一次解压反序列化两次 `settings.json`**
  - **消费点四路取值**（三值来源不同，不可混用）：`ExtractSelectedTo`（有对话框）→ `pick.PreserveFullPath`；`DragDropService` 目标检测失败兜底（有对话框）→ `pick.PreserveFullPath`；`ExtractSelectedHere`（无对话框）→ 传 null 走设置兜底；`DragDropService` 已检测到目标（无对话框）→ 保留 `_settings` 初值。另**新发现并修复 `ExtractSettingsWindow.axaml.cs:61` / `:83-87` 两处遗漏调用点**（`BrowseFolder` 是 `Func<Task<string?>>` → CS0029；`BrowseAction` 三元失去公共类型 → CS0173），二者只取 `.DestPath`——整包解压链路 `currentFolder` 取默认 `""`，`TrimCurrentFolderPrefix` 直接早退，该值对其本就无影响
  - **本地化**：新增 3 key（`Picker_PreserveFullPath` / `Picker_PreserveFullPathDisabledHint` / `Picker_OptionsCaption`），三语成对、UTF-8 无 BOM、纯 CRLF、插入文件头；实测各 1180 key、零重复、key 集完全一致。**未重复添加已存在的 `Picker_ExtractPreviewTitle`**（三语文件第 1060 行）
  - **测试**：新增 5 个测试文件共 **25 条通过 + 1 条显式 Skip**，Avalonia **130 通过 / 0 失败 / 3 跳过**（基线 105 + 25）、Core 416 通过、`dotnet build` exit 0 / 0 error（6 warning 均为既有：`TextEncodingDetector.cs:121` CS8604、`PreviewViewModel.cs:1406,1442` CS0618 `Bitmap.Save` 已过时，不在本次改动文件内）
    - 落盘契约 3：真实解压断言 `preserveFullPath × currentFolder` 矩阵；第 3 条锁定「根目录两模式产出完全相同」（决策 a 的可执行证明）。夹具刻意用 `System.IO.Compression` 显式条目名而非 `ZipEngine.CompressAsync`（后者会加源目录前缀破坏断言）
    - 架构守卫 4：读取生产源码断言「坏接线没有回来」；仓库根发现照抄 `AboutWindowTests.cs:20-32`；匹配前**归一化空白**（否则换行格式化会造成假通过）；`DragDropService` 守卫用**括号配平截取实参列表**而非三元组子串（后者参数换序即假通过）
    - 参数区结构 5：含 **D1 回归锁**（初值必须播种到选项项）与决策 a 禁用锁
    - **预览↔落盘逐条对账 7**（核心验收点自动化）：4 个 theory 覆盖 `currentFolder × preserveFullPath` 全矩阵，对比 `ResultPreviewService.BuildExtractPreview` 的预览树路径与真实落盘文件集合——**替代原计划的人工比对，证据更强**
    - 布局与提示配置 3：**H1 用运行时布局测量**（`ItemsControl` 宽度必须有限且不溢出父容器）+ D3 锁 `ShowOnDisabled` 源码形态（属性名拼错会被 XAML 编译器静默忽略）
  - **负控制验证（证明非空测）**：注入 `initial: false` → D1 锁 FAIL；注入解压侧 `currentFolder` 与预览侧不一致 → 对账测试 FAIL。由此「预览所见 ≠ 实际落盘」若重现**必然被自动捕获**
  - **实施中发现的两个环境问题**：① 测试项目 `Avalonia.Headless.XUnit 12.0.4` 与 UI 项目 `Avalonia 12.1.2` **版本偏斜**，构造 Window 时抛 `TypeLoadException`（既有隐患，此前无测试构造 Window 故未暴露）→ 已对齐 12.1.2；② headless 下 `ItemsControl` 的 item 容器不物化（`Measure/Arrange` 与 `Show()` 均无效），故 D3 视觉树路线不可行，改用源码守卫
  - **⚠ 剩余 GUI 目视验收 3 项**（自动化无法覆盖渲染行为，headless 不派发 hover、不渲染像素）：DoD 12 悬停禁用态 CheckBox 提示是否真弹出 / DoD 20 多参数换行观感 / DoD 21 `ExtractSettingsWindow`「浏览」链路（该链路会显示**常驻禁用**项，属已知可接受副作用）
  - **规则 16 自查**：`git grep -E "OpenFilePickerAsync|SaveFilePickerAsync|OpenFolderPickerAsync"` 仅 3 处命中，全部位于 `CustomFilePickerDialog.SystemBrowse_Click`（L1275-1343，唯一有意保留的系统浏览逃生通道）
  - **范围**：预估 2-3h → 实际 3.5-4h；不改 `AppSettings` 字段、不改设置窗口、不改 `ExtractPathResolver`/`ResultPreviewService`/`SelectedItemsExtractService`、不改 WPF（规则 11）
  - **同步**：计划 §7 重构为「机器可验证 / 仍需 GUI」两部分（避免把可自动化项写成人工验收）；`docs/PLAN.md` P2 区已同步（规则 1）

**2026-10-01** — 解压选择器「保留完整路径」计划改用左下通用参数区 + 修正 18 项缺陷（📋 待实施）
  - **背景**：2026-09-30 立项的计划（323 行）经两轮审阅 —— 自查 7 项 + **Oracle 架构评审 11 项**，全部经源码逐条核实后修进计划；计划本身从 323 行扩至 785 行
  - **★ 决策 3（用户新增需求，取代原「标题行右侧复选框」方案）**：参数**独立成区域**放窗口左下（`RootGrid` 新增一行，浏览器网格下方、确定/取消上方，左对齐），供本次调用的参数集中承载；将来更多参数、别的调用情形需要的参数都放这里；没有参数则**整区隐藏**（`IsVisible=false`，规则 6）。实现为**参数注册表** `AddOption(key, labelKey, initial, onChanged, isEnabled, disabledHintKey)`，渲染层只遍历注册表生成「标签 + 控件」，**不认识任何具体 key** → 加参数不改布局与渲染层
  - **决策 3 的连带收益**：① 原 spec §11「260px 窄面板标题 + 复选框溢出」风险消失（`ExtractFolderPanel` 现零改动）；② 原 D3「禁用态 ToolTip 不显示」的 `?` 节点方案被更优解取代 —— 实测确认 **Avalonia 12.0.4 提供 `ToolTip.ShowOnDisabled`**（`Avalonia.Controls.xml` 中查得 `ShowOnDisabledProperty` / `SetShowOnDisabled(Control, bool)`），直接给 CheckBox 加该属性即可，一次性删掉 `?` 节点、`ShowDisabledHint` 派生属性、手动 `RaiseChanged` 三样机制
  - **⚠ Oracle 评审：5 项编译阻塞（全部会让 `dotnet build` 失败）**
    - **B1 返回类型改动波及 6 处调用，原方案只覆盖 4 处** —— `grep` 实测 `ExtractSettingsWindow.axaml.cs:61`（`ViewModel.BrowseFolder` 是 `Func<Task<string?>>`，lambda 返回 `ExtractPickResult?` → **CS0029**）与 `:83-87`（`DestinationPicker.BrowseAction` 三元表达式 `Task.FromResult<string?>` 与 `Task<ExtractPickResult?>` 失去公共类型 → **CS0173**）会编译失败。已补进 §1.3/§6 并给出改法（两条是整包解压链路，`currentFolder` 取默认 `""`，`PreserveFullPath` 对其本就无影响，只取 `.DestPath` 是正确的）
    - **B2 `item.RaiseChanged(...)` API 不存在** —— CommunityToolkit.Mvvm 8.4.2 的 `ObservableObject` 仅有 `SetProperty` 与 **protected** `OnPropertyChanged`（仓库内 0 处 `RaiseChanged` 用法，正确范式是类内 `OnPropertyChanged(nameof(X))`，见 `SourceArchiveItem.cs:68-69`）；且 protected 方法从对话框的 lambda 外部根本无法调用
    - **B3 `DisabledHint` 为 `init`-only 却在对话框构造函数赋值** —— **CS8852**，且 `_options[0]` 索引隐含「preserveFullPath 必须第一个注册」的脆弱假设；改为 `AddOption(disabledHintKey:)` 参数、对象初始化器内设置
    - **B4 `x:Name="OptionsCaptionText"` 与同名 `public` 属性并存** —— Avalonia name generator 在同一 partial 类生成同名 internal 成员 → **CS0102**；现有代码（属性 `ExtractPreviewTitle` vs `x:Name="ExtractPreviewTitleText"`）正是刻意避开此模式
    - **B5 参数区结构测试 5 条中 4 条编译不过** —— `OptionsRow` 是生成的 `internal` 成员、`InternalsVisibleTo` 仅授予 `MantisZip.Tests`、`AddOption` 是 private；补 `<InternalsVisibleTo Include="MantisZip.UI.Avalonia.Tests" />` 后只测公开面
  - **⚠ Oracle 评审：2 项高危布局缺陷**
    - **H1 参数永远不会换行且会溢出窗口** —— 原方案 `Border > StackPanel(Horizontal) > ItemsControl > WrapPanel`，Avalonia 横向 `StackPanel` 沿 orientation 给子项**无穷宽度**，`WrapPanel` 拿到 ∞ 就不换行，一行排到底溢出窗口（DoD 20 必失败）；改用 `Grid ColumnDefinitions="Auto,*"`（本文件 `.axaml:22` 已有 `ColumnSpacing` 先例）
    - **H2 确定/取消按钮行 `Grid.Row` 3→4 漏改** —— 原方案只是注释暗示、没进改动清单，照做会与参数区重叠且**不报编译错**；已显式列入 §3.3 + §6 + DoD 22
  - **D2 严重性实测更正（纠正本文档此前的误判）**：原判「阻塞」并称「重复 JSON key 使 `JsonSerializer.Deserialize<Dictionary<string,string>>` 抛 `ArgumentException` → 整张本地化表加载失败 → 波及全应用文案」。**实测为假**：本机 .NET 10 上 `JsonSerializer.Deserialize<Dictionary<string,string>>("{\"a\":\"1\",\"a\":\"2\"}")` 返回 `{"a":"2"}`（**后值覆盖、不抛异常**，count=1），而 `LocalizationManager.cs:85` 正是该调用 → 降级为整洁性问题，**不重复添加已存在的 `Picker_ExtractPreviewTitle` 这个行动不变**
  - **其他实质修正**：M4 强制要求的「先赋 `ItemsSource` 再 `AddOption`」顺序**无必要**（`ObservableCollection` 两种顺序渲染相同），且 code-behind 赋值会用本地值**覆盖掉 XAML 绑定**形成双数据源 → 删除该行；M3 那句「IsEnabled 由参数自身刷新（如 currentFolder 变化）」描述了**不存在的刷新路径**（`_extractCurrentFolder` 是 readonly）且 `IsPreserveFullPathToggleAvailable` 是死属性 → 让注册 lambda 真正使用它；`CollectOptions()` 裁定为**死代码并删除**（强类型返回使字典无消费者，且 `_options.ToDictionary` 对重复键抛异常；可扩展性由 `AddOption` 本身提供）；M5 守卫测试的仓库根定位照抄 `AboutWindowTests.cs:20-32` 现成模式，DragDrop 守卫改用括号配平截取实参列表（避免参数换序造成的假通过）；M2 契约测试补完整夹具代码（`new ZipEngine().CompressAsync` 建包 + `ListEntriesAsync` 取条目 + `conflictAction:"overwrite"` 绕开弹窗分支）；M7「唯一工厂方法是 `GetEngineByExtension(string, IArchiveEngine)`」不成立（还有单参重载 `:423` 与 `GetEngine(ArchiveFormat)` `:397`）；M6 记录 `ExtractSettingsWindow` 链路会显示**常驻禁用**项这一可接受副作用（`currentFolder` 为空 → `TrimCurrentFolderPrefix` 直接早退，该值在该链路确实无影响）
  - **交互原型**：`docs/prototypes/extract-preserve-full-path-toggle.html`（单文件，66KB，无外部依赖）—— 复刻对话框三栏布局 + 参数区，JS 移植 `ExtractPathResolver.ResolveRelativePath` 使**预览与落盘共用同一函数**（结构化保证「预览 = 实际」）；含调用情形切换（验证无参数时整区隐藏）、「＋ 添加示例参数」（验证多参数自动换行）、「对照模式」（可交互复现 D1 初值未回填与 D3 禁用态提示）；resolver 输出已用 Node 实测，与契约测试三条断言**逐字一致**
  - **验证**：计划 785 行 / 16 个代码块闭合 / 17 个表格列数全一致；已失效的 `CollectOptions`/`ShowDisabledHint`/`ItemsSource = _options` 零残留；测试基线 `dotnet test` 实测 **105 通过 / 0 失败 / 2 跳过**（Oracle 未复核此项）
  - **范围调整**：预估 2-3h → **3.5-4h**（参数区通用宿主 + B1 调用点适配 + B5 测试授权）；i18n 仍为 3 key（`Picker_PreserveFullPath` / `Picker_PreserveFullPathDisabledHint` / `Picker_OptionsCaption`，三语成对）；测试诚实降级为 3 条落盘契约 + 4 条架构守卫 + 5 条参数区结构测试 + **13 项人工验证**（基线 105 + 12 = 117 passed / 0 failed / 2 skipped）
  - **状态**：📋 待实施；计划头部已标注 spec **已过时**并列出需回写的 8 处差异；同步 `docs/PLAN.md` P2 区（规则 1）
  - **⚠ 原型未体现 B1/H1**：原型是浏览器模拟，用 `flex-wrap` 天然换行，故 H1 的 `StackPanel`+`WrapPanel` 问题在原型里不会出现；B1 属编译期问题，原型不涉及。**实现时以计划 §3.3 的 AXAML 为准，不要照抄原型的 CSS 结构**

**2026-09-30** — 进度窗口增强 T1-T6 执行完毕（Core 数据通道 + UI 行模型/VM；XAML 布局待 T7-T9）
  - **Core 层（T1-T4）**：
    - `Abstractions/ArchiveEngine.cs`：`ArchiveProgress` 新增 8 个 nullable 字段——冲突统计（`SkippedFiles`/`FailedFiles`/`OverwrittenFiles`）+ ZIP 并行批次（`BatchIndex`/`BatchCount`/`BatchPercentComplete`/`BatchProcessedFiles`/`BatchTotalFiles`），全部 `get; set;` 可选，存量 `new ArchiveProgress{...}` 构造不受影响；`ExtractResult` 新增 `SkippedEntries`/`OverwrittenEntries`（init-only）
    - 新增 `Utils/ConflictStatsCounter.cs`：`RecordSkipped`/`RecordOverwritten`/`RecordFailed`（`Interlocked.Increment`，多线程安全）+ `Reset`；三引擎 10 处 `FileConflictHelper.ResolvePathAsync` 调用点（ZipEngine×4、TarGzEngine×4、SevenZipEngine×2）`File.Exists` 预检埋点——`resolvedPath == null`→skip、已存在同路径→overwritten、per-entry 异常→failed，解压完成回填 `ExtractResult.SkippedEntries`/`OverwrittenEntries` 终值
    - `ZipEngine` 并行批次委托内上报 `BatchIndex`/`BatchCount` + 批级进度三字段（批次详细行数据源）；清除 9 处硬编码「正在压缩: 」前缀（`CurrentFile` 改存 raw 路径，`StripEnginePrefix` 防御兜底；grep 全 Core `正在压缩`/`正在解压` 0 残留）
    - 新增 `Utils/ProgressDisplayCalculator.cs`：`StripEnginePrefix`（前缀剥离）/`SplitFilePath`（路径/文件名分离）/`ComputeOverallPercent`（多档案总进度 + clamp）/`FormatDuration`（超 24h 走 `d.h:mm:ss`）+ `ProgressSpeedTracker`（EMA 平滑速度、100ms 节流、档案切换/字节回退重置基线、ETA 边界钳制）；新增 `ProgressDisplayCalculatorTests` 15 用例（11 Fact + 4 Theory）
    - `Models/ProgressBatchItem.cs`：新增统计字段（`ProcessedFiles`/`SkippedFiles`/`FailedFiles`/`OverwrittenFiles`，`NotifyBatchProperties` 集中通知）+ 密码态（`BatchPasswordState`/`PasswordState`/`SummaryText`/`HasPasswordBadge`）+ `StatusBrushName`（Status→主题画刷资源键，Status setter 联动通知）
  - **Avalonia 层（T5-T6）**：
    - 新增 `Models/ProgressDisplayMode.cs`（`TopDisplayMode`：FullName/DirOnly/NameOnly + `DensityMode`：Compact/Normal/Loose）与 `Models/ParallelBatchProgressItem.cs`（Index/Percent/StatusBrushName/DetailText）
    - `ThemeLight`/`ThemeDark` 成对新增 `ThemeStatusFailedBrush`(#F44336)/`ThemeStatusSkippedBrush`(#00BCD4)（承接 BatchStatusConverters 既有硬编码色）
    - 三语 `strings.*.json` 各 +20 key（`Progress_Mode_*`×3、`Progress_Density_*`×3、`Progress_Stats_*`×5、`Progress_Time_*`×2、`Progress_CurrentFileLabel`、`Progress_Batch_*`×6），`AboutWindowTests.AllThreeLanguages_HaveSameKeySet` 通过
    - `ProgressViewModel`：`TopDisplayMode`/`DensityMode` 属性 + `NotifyDisplayProperties()` 集中通知（`DirVisible`/`NameVisible`/`IsCompactDensity`/`IsLooseDensity`）；冲突统计属性组（`HasConflictStats`——压缩路径不上报保持隐藏，规则 6）；`RefreshTimeDisplay()` 已用/剩余时间（ETA）；`UpsertParallelBatch`/`SetCurrentBatchItem` 批次行模型（切档清空 + 末档案 100% 终值兜底写行统计）；`FileCountText`/`BatchArchiveIndexText`；`LocalizedStrings` 注册 20 个新 key
  - **验证**：`dotnet build` 0 错误（`/p:SkipShellExtCopy=true` 规避 Explorer 占用 ShellExt.dll）；Core 544 通过/3 跳过 + Avalonia 96 通过/2 跳过（含 ProgressDisplayCalculatorTests 15 用例）
  - 计划任务 1-6 已勾选（`.omo/plans/未开始/progress-window-enhancement.md`），T7（ProgressWindow.axaml 11 行布局 + code-behind）/T8（密码徽标 + Flyout）/T9（PasswordRetryLoop 5 叶子接线）待执行

**2026-09-30** — 解压选择器「保留完整路径」开关立项（设计与实现计划，📋 待实施）
  - **背景**：解压目标目录选择对话框（`CustomFilePickerDialog.ShowExtractFolderAsync`）已具备解压路径/冲突预览，但预览所用的「保留完整路径」状态只能在全局设置里改，对话框内无法调整
  - **★ 核心缺陷**（本次立项的真正动因）：对话框只返回目标路径字符串（`Task<string?>`），调用方拿到路径后**回头独立读** `settings.ExtractPreserveFullPath` 再传给 `ExtractFlow`（`MainWindowViewModel.cs:2375`、`DragDropService.cs:105`）——用户在预览阶段无法表达意图，形成「预览所见 ≠ 实际落盘」
  - **方案**：新增 `ExtractPickResult(DestPath, PreserveFullPath)` 作返回通道，贯穿两个有对话框的消费点（`ExtractSelectedTo` + 拖拽目标检测失败的兜底弹窗）；`ExtractSelectedHere`（`:2333`）与拖拽非兜底分支不弹对话框、无勾选值可用，**保持按设置值**；`MainWindow.axaml.cs:183-184` 表达式体闭包经逐行核实**零改动**（委托类型与被调方法返回类型同步变更，自然类型恒等匹配）
  - **决策**（brainstorming 确认）：**A** = 仅本次解压生效、不回写 `AppSettings`（设置窗口仍是唯一来源，作初始勾选值传入）；**a** = 压缩包根目录（`currentFolder` 为空）禁用开关 + ToolTip（此时前缀无可裁剪、两模式结果相同），该等价性由契约测试实测锁定而非文字论证
  - **⚠ 测试可行性纠正**：设计文档 §10.1 原承诺 3 条 mock 透传测试**不可写**——`ExtractFlow.RunSelectedItemsExtractionAsync` 是 `static` 且内部 `new ProgressWindow`（无 DI 缝隙无法拦截）、`DragDropService` 是 `internal class`（`Services/DragDropService.cs:20`）且 UI 项目 `InternalsVisibleTo` **仅授予 `MantisZip.Tests`**（`MantisZip.UI.Avalonia.csproj`），UI 测试项目编译期即不可引用；已诚实降级为 3 条真实落盘契约测试（`SelectedItemsExtractService` + `new ZipEngine()`，对 `preserveFullPath` × `currentFolder` 交叉断言）+ 3 条精确旧串架构守卫 + 9 项人工验证，差异表待实施后回写 spec
  - **计划自查**：① `ArchiveEngineFactory` 无 `GetEngine(string)`（唯一工厂方法是 `GetEngineByExtension(path, fallback)`），契约测试直接 `new ZipEngine()`（public）；② `ExtractSelectedHere`（`:2333`）与 `ExtractSelectedTo`（`:2357`）两个调用点都需补参数，只改 1 处会编译失败
  - **计划落地**：`.omo/plans/未开始/extract-preserve-full-path-toggle.md`（323 行，按 `.omo` 既有格式）+ 设计文档 `docs/superpowers/specs/2026-09-30-picker-preserve-full-path-toggle-design.md`（301 行）；**全案 25 处行号引用经源码逐条核实**，唯一未证实假设（`MainWindow.axaml.cs:183-184`）已关闭
  - **范围**：预估 2-3h，新增 i18n 3 key（`Picker_PreserveFullPath` / `Picker_PreserveFullPathDisabledHint` / `Picker_ExtractPreviewTitle`，三语成对）；不改 `AppSettings` 字段、不改 `ExtractSettingsWindow`、不改 WPF（规则 11）
  - **状态**：📋 待实施（用户定「后面有时间再执行」）；同步 `docs/PLAN.md` P2 区（规则 1）

**2026-09-30** — 文件选择入口统一到自定义选择器 + 拖拽解压兜底改用带解压预览的对话框
  - **背景**：`DropTargetDetector` 在松手位置检测不到 Explorer 窗口时会失败，兜底走 `StorageProvider.OpenFolderPickerAsync` 弹原生目录框——既无解压路径/冲突预览，也与右键「解压选中项到」的交互不一致；同时工具栏「添加文件」与密码管理器导入/导出各自使用原生对话框，与项目已自建的 `CustomFilePickerDialog` 体验割裂
  - **范围决策**：全仓盘点原生调用点后确认 4 处需迁移（拖拽兜底、添加文件、密码导出、密码导入），而 `CustomFilePickerDialog.SystemBrowse_Click` 内的原生调用是**有意保留**的用户逃生通道，不动
  - **拖拽兜底**（`DragDropService.cs`）：删除 `PickFolderAsync()`，检测失败时改调 `CustomFilePickerDialog.ShowExtractFolderAsync(_ownerWindow, itemsToExtract, initialPath, _currentFolder, _settings.ExtractPreserveFullPath)`；`initialPath` 取压缩包同级同名文件夹（`Path.Combine(parentDir, Path.GetFileNameWithoutExtension(_archivePath))`，目录尚不存在也无妨，选择器按 `ResolveInitialPath` 回退到最近的已存在父目录，真正创建仍由解压流程负责）；**条目展开提前到选路径之前**——ExtractFolder 模式的选择器需要条目才能渲染解压路径/冲突预览，同时顺带修掉旧顺序「无可解压内容也会先弹一次选择器」的毛病；自身窗口取消判断前移，避免白弹一次框
  - **添加文件**（`MainWindow.axaml.cs:390`）：`GetOpenFilePaths` 改调 `ShowOpenItemsAsync(this, initialPath: contextPath)`，`contextPath` 取当前压缩包所在目录；选择器放开文件夹选择，与拖拽添加及 `AddFilesToArchiveAsync` 的「文件+文件夹」语义对齐
  - **密码管理器**（`PasswordManagerWindow.axaml.cs`）：导出改 `ShowSaveFileAsync(defaultExtension: ".json", fileTypes: [JSON 类型], suggestedFileName: "passwords-export.json")`，导入改 `ShowOpenFileAsync(fileTypes: [JSON 类型, 所有文件])`（单选，与原 `AllowMultiple = false` 一致）；删除 `using Avalonia.Platform.Storage;`（`StorageProvider`/`TryGetLocalPath`/`TopLevel` 全部不再使用）
  - **选择器扩展**（`CustomFilePickerDialog.axaml.cs`）：新增 `public sealed record FileTypeOption(string Label, string[] Patterns)`（空 `Patterns` = 不过滤，仅 OpenFile 有意义）；`ShowSaveFileAsync`/`ShowOpenFileAsync` 增加可选尾参 `fileTypes`（保存侧另加 `suggestedFileName`），旧调用方位置参数不受影响；`BuildFileTypeOptions` 按模式生成默认值（SaveFile=zip/7z/tar.gz，OpenFile=「压缩文件/所有文件」两项）保持各调用方既有行为；`GetSelectedSaveExtension` 与 `MatchesFileFilter` 改为读 `GetSelectedFileTypeOption()?.Patterns` 并经 `NormalizeExtension` 归一化（`"*.json"`/`".json"`/`"json"` 等价，`"*"`/`"*.*"`/空 = 无约束），消除原 `SelectedIndex == 1` 硬编码魔法值；移除随之失效的 `DefaultArchiveExtensions` 常量与 `_fileExtensions` 字段
  - **本地化**：新增 `Picker_FileTypeJson`（JSON 文件/檔案/files (*.json)）；删除已无调用方的 `Main_SelectFilesTitle`、`Status_DragPickFolder`；三语文件均无 BOM、全 CRLF、key 集完全同步（各 1177 key）
  - **验证**：`dotnet build` EXIT=0 / 0 错误（仅剩既有 CS0618 `PreviewViewModel.Bitmap.Save` + NU1903/NU1902 依赖公告告警）；`dotnet test tests/MantisZip.UI.Avalonia.Tests` 105 通过 / 0 失败 / 2 跳过（既有 skip），含 `AboutWindowTests.AllThreeLanguages_HaveSameKeySet`；全仓 `PickerAsync` grep 仅剩 3 处且全在 `SystemBrowse_Click` 内；顺手修掉 `DragDropService.cs` 混入的 1 个裸 LF（CRLF=169 / bareLF=0）
  - **未覆盖**：拖拽兜底链路的 GUI 冒烟（检测失败 → 弹框 → 初始路径落点）需实机点验；C# LSP 此前已被拒绝安装，以 `dotnet build` 作编译级门禁

**2026-09-29** — progress-window-enhancement 计划 v2 全量修订 + 原型迭代至 v6
  - `.omo/plans/未开始/progress-window-enhancement.md` 全量重写为修订版 v2（WPF→Avalonia）：v1 全部文件路径/API/线程模型基于已删除的 WPF 语境（`MantisZip.UI\`、`ProgressWindow.xaml`、`Visibility.Visible`、`Theme_TextSecondary`），不可执行；v2 并入全部审查必改项——路径/`IsVisible`/`Theme*Brush` 迁移、MVVM 属性归位（`ProgressViewModel:24-27`）、多线程方案替换（`Parallel.ForEachAsync` 多实例分批取代 `Parallel.ForEach`+`ManagedThreadId`）、统计埋点改真（`ConflictActionCallback` 不存在 → 10 处 `FileConflictHelper.ResolvePathAsync` 调用点 `File.Exists` 预检计数 skip/overwritten）、`Brush?`/`StatusBrushName` 单一机制、行号全部 grep 刷新
  - 新增两项功能决策并入计划：密码徽标（D1-D4：`_matchedPasswords` 预匹配全亮 / `ResolveCliPassword` 轮到点亮、行内 🔑+●●●● Flyout 尊重 `PasswordRevealByDefault`、删死横幅 PasswordSection+死方法+包装前先 grep 守卫、不显示尝试规则 N/M）+ 密码弹窗兜底（D5-D8：`QuickVerifyPasswordEx` 错密码循环重弹对齐 Phase B `MainWindowViewModel:966-1027`、`PasswordRetryLoop` 共享层 4 叶子接线、取消→行标 `Status_PasswordCancelled` 批继续、不做跨包密码横幅）
  - 结构：9 任务 3 波次 + F1-F4 终验，估时 3-4h → 12-15h；含与 v6 原型对应关系表、决策锁定 5 条、任务行格式按执行器要求（裸 `- [ ] N.`，13/13 可解析）；`docs/PLAN.md:32` 登记行同步（规则 1）
  - `docs/prototypes/progress-window-enhancement.html` v3→v6：密码时序演示控制条（scenario-bar）等交互迭代，Playwright 13 断言 ALL PASS、零 JS 错误
  - 方案讨论结论：包内静态分批（降序 Round-Robin）保持不变，不做 `ConcurrentQueue` 队列领取改造（尾部收益边际、需重写有 ZlibException/进度锁事故史的代码、与计划 BatchIndex 批次行模型冲突）

**2026-09-27** — 修复 main→alpha 合并（`c677a65`）丢失 TGA/AVIF/APNG 预览 + zh-TW 补 55 key
  - **根因**：`c677a65` 合并时 `ViewModels/PreviewViewModel.cs` 整文件冲突按 ours 解决，丢弃 main 侧 `ShowTgaImage`（ImageSharp 解码 + RGBA→BGRA 交换 + SkiaSharp 位图管线）/`ShowAvifImage`/`ApngDecoder`/`ShowIcoGallery`（合计 +144/-16 行），合并后 `.tga`/`.avif`/`.apng` 预览失效
  - **修复**：三方合并安装 main 侧 4 个预览方法；3 处内容冲突保留 ours 行为（`MVVMTK0034` pragma + `_selectedEncoding` 字段直写、`SKSamplingOptions`）；核验 `IconProvider.cs`（两侧均 4 处 `SKPathBuilder`/0 处 `new SKPath`，仅 using 风格差异）、`ExtractSettingsWindow` 并行度宽度 120（alpha 侧 `e0a4960` 引入，非 main 丢失）、`ZipEngine`/`docs/PLAN.md`/`docs/PROGRESS.md`/`compression-estimator.md`/`AGENTS.md` 等 17 个 theirs-only 文件均为 HEAD 超集或被更强规则取代，无需恢复
  - **i18n**：`Localization/strings.zh-TW.json` 补 55 个缺失 key（三语 key 集一致，`AboutWindowTests.AllThreeLanguages_HaveSameKeySet` 通过），维持 UTF-8 无 BOM + CRLF + 2 空格缩进
  - **验证**：`dotnet build --no-incremental` 0 警告 0 错误；Core 511 通过/0 失败/3 跳过 + Avalonia 96 通过/0 失败/2 跳过；TGA 冒烟（ImageSharp 3.1.5 临时工程：无损 64×48 + 手写 RLE 40×40 双样例，完整复刻 `ShowTgaImage` 解码管线）10 项断言全 PASS，临时项目已清理；`TestTgaDirect.cs` 按约定保留
  - 合并策略：不撤销重合并（`origin/alpha` 已推送），保留 `c677a65` + 修复提交路线

**2026-09-27** — 设置项无消费者计划剩余 3 项评估完成（①② 记录结论、③ 修正 AGENTS.md）
  - **背景**：`.omo/plans/未开始/settings-unwired-keys.md` 剩余 3 项（`ShowPasswordMatchNotification`/`ExtractDestination`/`EnableCascadingMenu`）逐项评估并经用户决策
  - **① `ShowPasswordMatchNotification`（⏸️ 暂不动，仅记录）**：匹配时机已前移——GUI 打开/解压对话框已冗余，CLI `ResolveCliPassword` 静默是真实缺口；裁剪版移植约 1-2h 优于废弃（废弃需删 5+ 处 UI/方法/key 成本不低于接线）；启动时直接按裁剪版执行
  - **② `ExtractDestination`（⏸️ 暂不动，仅记录）**：WPF 终版 same-dir/desktop 本就跳过对话框、主路径已富对话框化；推荐 **b 方案**——三入口按设置预填目的地（`ExtractSettingsViewModel` ctor / `ExtractTo` / `ExtractSelectedTo` defaultDest，CLI `--extract` 自动生效），约 1-2h 含镜像测试；c 跳过对话框与「解压到此处」命令重复且丢失过滤/单次冲突覆盖；启动时直接按 b 执行
  - **③ `EnableCascadingMenu`（✅ 评估+修复闭环）**：核实该字段在 Avalonia/WPF 后期**均不存在**——WPF 已于 `5b431fb` 用已接线的 `EnableDynamicMenu` 替代（COM 动态菜单 / 静态级联回退），verb 模式作为死代码废弃；COM 版 `ContextMenuHandler` 仅支持级联形态；实际缺陷仅为 `AGENTS.md` 两处陈旧描述（设置清单误列 + 「Two modes」段落设置名/默认值/形态三处错误），已修正为 `EnableDynamicMenu` 双模式描述 + 历史注记；零代码，`rg -ni "EnableCascadingMenu" src tests` 零匹配
  - **同步**：计划文件头部状态/三项表格/评估结论小节/尾部验收标准全部更新；docs/PLAN.md P3 ①②③ 说明同步

**2026-09-27** — 设置项默认值批量修复（7 项「设置写了没人读」，源自「压缩对话框不读默认压缩级别」全量排查）
  - **背景**：全量对照 WPF 旧版 `LoadDefaults*` 逻辑与 `AppSettings` 引用，共发现 10 项设置无消费者；本批修复 7 项，剩余 3 项（`ShowPasswordMatchNotification`/`ExtractDestination`/`EnableCascadingMenu`）需产品决策，立计划 `.omo/plans/未开始/settings-unwired-keys.md` 并同步 PLAN.md P3
  - **压缩端**（`CompressSettingsViewModel.cs`）：构造函数补读 `DefaultFormat`/`DefaultLevel`——仅当值在合法选项域（`zip/7z/tar.gz`、`0/3/5/9`）内才赋值，否则保持默认并 `DebugLog`；修复压缩对话框格式恒 zip、级别恒 5
  - **解压端**（`ExtractSettingsViewModel.cs`）：构造函数补读 `OpenFolderAfterExtract`，解压对话框「解压后打开文件夹」不再恒不勾选
  - **解压后删原包**（`App.axaml.cs` + `MainWindowViewModel.cs`）：`TryDeleteArchiveAfterExtract` 改 `internal`，接入 GUI 全部 6 处解压成功路径（`ExtractArchive`/`ExtractArchiveHere`/`ExtractArchiveToName`/`ExtractSelectedEntriesCoreAsync`/`ExtractTo`/`SmartExtract`——后两处为审查阶段补漏），此前仅 CLI 解压生效
  - **最近文件上限**（`RecentFilesManager.cs`）：`MaxEntries=10` 硬编码改为 `ResolveMaxEntries(AppSettings.Load().MaxRecentFiles)` 纯函数（≤0 回退 10），`AddPath` 按设置截断
  - **启动临时清理**（`App.axaml.cs`）：新增 `CleanTempOnStartupCore()`（读开关 → 删除 `AppSettings.GetTempDir()`，失败仅 DebugLog），`OnFrameworkInitializationCompleted` 中 fire-and-forget 后台执行；落地既有计划 `clean-temp-on-startup-avalonia.md`（UI 侧，Core 层覆盖仍待 `core-temp-root-injectable`）
  - **提权开关**（`App.axaml.cs`）：`HandleElevationAsync` 在 `IsElevated()` 分支后读 `AllowElevation`——关闭时直接显示 `ElevationInfoDialog` 并返回 false，不再弹提权确认（对齐 WPF `App.Extract.cs:445-452` 等 3 处）
  - **测试**：`CompressSettingsViewModelTests` 硬断言 5/zip 改为 `AppSettings.Load()` 镜像断言 + 新增 `Constructor_MirrorsAppSettings_DefaultFormatAndLevel`；`ExtractSettingsViewModelTests` 移除写真实 settings.json 的测试与环境依赖断言（`DefaultsToFalse` 在设置为 true 的机器上必挂），合并为镜像断言；新增 `RecentFilesManagerTests`（`ResolveMaxEntries` 纯函数 8 例）
  - **验证**：`dotnet build` 0 错误；Avalonia 105 通过/2 跳过/0 失败；Core 415 通过（`AllThreeLanguages_HaveSameKeySet` 1 失败经 stash 在干净 HEAD 复现，为既有本地化三语 key 不同步问题，与本批改动无关）

**2026-09-26** — **APNG 动画预览支持正式上线**
  - **核心变更**：复用 `PreviewType.AnimatedImage` 统一管线（GIF + Animated WebP 已就绪），新增 `ApngDecoder`（`SixLabors.ImageSharp 3.1.5`）解决 SKCodec 原生 `FrameCount=0` 无法识别 APNG 动画的问题
  - **关键修复**：`FrameDelay` Rational 类型的 `Numerator`/`Denominator` 为 `uint`，修复强制转 `long` 抛异常的 bug（先转 `uint` 再转 `long`）
  - **集成点**：`ShowGif` 优先尝试 `ApngDecoder.DecodeFrames(filePath)`（按扩展名 `.apng`/`.png`），失败回退 `GifDecoder`；完整复用播放/暂停/逐帧/缩放/透明背景/信息面板帧数
  - **魔数检测**：`FileFormatDetector.ScanForActlChunk()` 扫描 PNG 后的 `acTL` chunk (0x6163544C) 区分 APNG/静态 PNG
  - **依赖新增**：`SixLabors.ImageSharp 3.1.5`（Core 无新依赖，仅 Avalonia UI 层）
  - **验收**：TestPreview/apng.zip (5帧 APNG) 正常预览播放；Core/Avalonia 单测 509/509 通过；零回归
  - **同步**：PLAN.md 已更新状态；.omo/plans/已完成/apng-preview-support.md 归档

**2026-09-24** — 修复 MT 自定义 Store 格式分拣/写入不一致 + 多线程/自适应压缩测试矩阵
  - **Core 层**：
    - `Engines/ZipEngine.cs`：`ReadFileWithRetry` 自适应入口改用 4 参 `GetAdaptiveLevel(fullPath, options.CompressionLevel, true, options.MultiThreadedStoreFormatIds)` —— 分拣阶段（`CompressAsync`/`AddToArchiveAsync` 的 StoreGroup/CompressGroup 分流）本就传 4 参，写入阶段此前用 3 参重算**忽略自定义列表**：自定义格式（如 `.wav`）被分入 StoreGroup（level=0）却在写入时退回 Deflate（自打脸 bug）。4 参在无自定义列表时行为与 3 参完全一致，统一无副作用
    - `Utils/ZipEntryClassifier.cs`：`IsCompressed(string)` → `IsCompressed(string? extension)`（消除测试侧 CS8625 可空传参警告，无行为变化）
    - `MantisZip.Core.csproj`：新增 `InternalsVisibleTo("MantisZip.Tests")`（测试直读 `FileScanner.CollectFiles` internal 方法）
  - **测试**（`tests/MantisZip.Tests`）：
    - 新增 `Utils/ZipEntryClassifierTests.cs`：A 组 13 个用例——3 参/4 参级别计算、内置已压缩扩展名分类、自定义 Store 格式列表命中、内置优先于自定义、`IsCompressed` 大小写/点号容错
    - `Engines/ZipEngineTests.cs` 新增 B/C/D 组：B1 MT+Adaptive 混合源端到端逐字节回环；C1 仅 MT 关 Adaptive（全 CompressGroup）；C2 MT+加密走标准 7z 加密路径（条目平铺无源目录前缀 + `TestArchiveAsync` 传密码校验）；C3 MT+自定义 Store 格式（`MultiThreadedStoreFormatIds={"Wav"}`，断言改为**体积未压缩特征** `CompressedSize >= Size` —— SharpCompress `CompressionLevel=0` 产生 Deflate stored-block 方法字段恒为 Deflated，不能断言 `CompressionMethod.Stored`，见 AdaptiveCompressionFeasibilityTests 探针 2；sound.wav/hello.txt 换大体积可压缩数据增强区分度）；D1 MT 进度回归（`FileCompressionStarted` 事件触发中间进度 + 最终 100%）
    - `AssertRoundTripAsync` 参数化 `rootPrefixInEntries`：true = FileScanner 无条件 `{源目录名}/` 根前缀（MT 非加密路径），false = `Path.GetRelativePath` 平铺预期（加密路径 7z 收绝对路径数组剥离最长公共前缀）；目录条目（`subdir` 占位）不计入文件键比对
  - 验证：0 errors / 1 既有 CS8602 警告（`AdaptiveCompressionFeasibilityTests.cs:604`，非本轮引入），505 测试通过

**2026-09-24** — 过滤/拖拽/右键解压统一并行化 + 并行冲突弹窗修复 + 构建零警告
  - **Core 层**：
    - `Engines/ZipEngine.cs`：`ExtractEntriesAsync` 改造为 dispatcher（梳理命中文件、fileCount ≥2 且 `ParallelExtractDegree` >1 自动切入并行，与全量 `ExtractAsync` 决策逻辑一致）；原串行逻辑整段迁入私有 `ExtractEntriesAsyncSequential` 保持不变，新增 `ExtractEntriesAsyncParallel`（多实例并行：Round-Robin 分批 + 每批次独占一个 archive 实例 + `outputPathOverrides` 权重预读 + 目录条目预创建；冲突处理走快速短路 + `conflictGate` 信号量串行化）
    - `Engines/ZipEngine.cs`：修复并行路径 Ask 冲突弹窗静默降级为覆盖的 bug——`ExtractAsyncParallel` 原用同步 `FileConflictHelper.ResolvePath`（只认同步回调，UI 仅注册 `ConflictResolverAsync` 时静默返回 overwrite），改为快速路径（`!File.Exists` 直通）+ 信号量 + `ResolvePathAsync`；`ExtractEntriesAsyncParallel` 同步对齐
    - `Utils/TextEncodingDetector.cs`：`CoreLog.Trace` 可空传参 `detected ?? "null"` 修复 CS8604
  - **UI 层**：
    - `Services/SelectedItemsExtractService.cs`：`CreateExtractOptions` 返回类型非 null + 去除 `!` 断言，消除 NRE 隐患
    - `Services/ExtractFlow.cs`：去除 `!` 断言
    - `ViewModels/MainWindowViewModel.cs`：移除死分支 `?? new ArchiveOptions()`
    - `Models/AppSettings.cs`：`AdaptiveCompressionMode` 旧枚举属性加 `#pragma warning disable CS0618`（刻意保留向后兼容反序列化）
    - `ViewModels/PreviewViewModel.cs`：`_selectedEncoding` 字段赋值处加 `#pragma warning disable MVVMTK0034`（刻意直接写字段绕过生成属性、避免触发解码副作用）
    - `Dialogs/ExtractSettingsWindow.axaml`：并行度 NumericUpDown 宽度 80→120（容纳 "16"）
  - **测试**：`tests/MantisZip.Tests/Engines/ParallelExtractTests.cs` 新增 4 个——串行 vs 并行逐字节等价、并行 + `pathOverrides` 正确性、冲突处理（Ask + `ConflictResolverAsync` → Rename）全量与过滤两条路径回归
  - 验证：0 errors / 0 warnings，458 Core + 96 Avalonia 测试全绿

**2026-09-23** — 修复 CompressGroupWithSevenZip 进度停滞（MultiThreaded 模式 UI 冻结 16 秒）
  - **Core 层**：
    - `Engines/ZipEngine.cs`：`CompressGroupWithSevenZip` 新增进度报告——挂接 `FileCompressionStarted` 事件，每 100ms 节流报告当前文件名 + 字节进度（基于已开始文件字节数近似已处理量，fileSizeMap 匹配失败退化为文件数比例）；mt=on 多线程事件并发触发，用 `lock` 保护计数与节流；`ref lastReportTime` 提取为局部变量供 lambda 捕获，调用后写回
  - 两处调用点（`CompressAsync` / `AddToArchiveAsync`）同步传入 progress、字节/文件数基线与 ref lastReportTime
  - 验证：0 errors / 1 expected Obsolete warning，424 测试通过
  - **Core 层**：
    - `Models/AdaptiveOverrideRule.cs`：`AdaptiveCompressionMode` 枚举标记 `[Obsolete]`，保留用于旧设置文件反序列化兼容
    - `Abstractions/ArchiveEngine.cs`：`ArchiveOptions` 移除 `AdaptiveCompressionMode` 和旧 `AdaptiveCompression` shim 属性，替换为 3 个独立 bool（`AdaptiveCompression` / `AdaptiveSmartDetect` / `MultiThreadedCompression`）
    - `Services/CompressService.cs`：`CompressRequest` 同步替换为 3 个 bool + `BuildOptions` 映射更新
    - `Utils/AdaptiveRuleMatcher.cs`：`ResolveLevel` 签名从 `AdaptiveCompressionMode` 枚举改为 3 个 bool 参数
    - `Engines/ZipEngine.cs`：5 处枚举引用全部替换为 bool 检查（`MultiThreadedCompression` / `AdaptiveCompression`），日志同步更新
    - `UI.Avalonia/Models/AppSettings.cs`：新增 `AdaptiveSmartDetect` / `MultiThreadedCompression` 两个 bool 属性 + `Load()` 中旧枚举值自动迁移逻辑
  - **UI 层**：
    - `ViewModels/SettingsWindowViewModel.cs`：移除 4 个 RadioButton 状态属性 + `UpdateAdaptiveModeButtons()`，替换为 3 个 `[ObservableProperty]` bool + 5 个计算可见性属性（`IsSmartDetectVisible` / `IsAdaptiveContentVisible` / `IsStoreFormatSectionVisible` / `IsUserRulesSectionVisible` / `IsFormatCatalogSectionVisible`）
    - `Views/SettingsWindow.axaml`：4 个 RadioButton 替换为 3 个 CheckBox 开关（自适应压缩 / 魔数检测 / 多线程压缩），魔数仅自适应开启时可见；格式目录/用户规则/仅存储格式区域 `IsVisible` 绑定更新
    - `Services/CompressFlow.cs`：`BuildRequest` 从读取 `AdaptiveCompressionMode` 枚举改为传递 3 个 bool
  - **i18n**：新增 6 个 key（`Settings_AdaptiveCompression` / `_Desc` / `Settings_AdaptiveSmartDetect` / `_Desc` / `Settings_MultiThreadedCompression` / `_Desc`），zh-CN + en 成对
  - **测试**：`AdaptiveCompressionTests` 6 处调用更新为新 API
  - 验证：0 errors / 0 warnings，424 测试通过

**2026-09-22** — 修正存量文档过时的技术事实（.NET 9→10、WPF 已删除、依赖表）

**2026-09-21** — 修复 HTML 预览安全设置回归三连（09-13 html-preview-webview-fallback 上线引入）
  - **PreviewViewModel.cs**：CSP meta 拼接两处（`RebuildHtmlAsync` / `ShowHtmlPreview`）补充 `style-src` 指令——外部资源开时 `style-src 'unsafe-inline' * data: blob:`，外部资源关时 `style-src 'unsafe-inline' 'self' data: blob:`。此前仅 `default-src` 回退时内联样式（`<style>` / `style=""`）被 CSP 拦截，开满所有安全选项的 HTML 预览样式全部丢失
  - **PreviewViewModel.cs**：新增 `InjectCspMeta(html, csp)` 私有静态方法，两处注入点改用它——文档以 `<!DOCTYPE` 开头时把 CSP meta 插入到 DOCTYPE 之后（`html.IndexOf('>')` + `Insert`），消除 meta 先于 DOCTYPE 导致的 Quirks Mode 布局异常；无 DOCTYPE 文档保持原有注入位置（meta 前置）
  - **PreviewPanel.axaml**：NativeWebView 与 HTML 源码视图从 `PreviewContentScroller`（ScrollViewer）内部移出，置于外层 `PreviewRootGrid` 的 `Grid.Row="1" Grid.Column="0"` 与滚动区平级——修复 WebView 页面顶部一小条被（滚出视口的）元数据横条裁切的布局回归
  - 回归：Build 0 错误

**2026-09-21** — 文本预览语法高亮计划重写为 Avalonia 方案（AvaloniaEdit + TextMate）
  - **背景**：原 `.omo/plans/未开始/text-preview-syntax-highlighting.md` 为 WPF 时代方案（AvalonEdit 控件 + 自研 XSHD），AvalonEdit 是 WPF-only，跨平台移植后不可用，条目位于 PLAN.md 已废弃表
  - **调研结论**（librarian）：`Avalonia.AvaloniaEdit` 12.0.0（MIT，AvaloniaUI 官方维护，要求 Avalonia ≥12.0.0，本项目 12.0.4 满足）+ `AvaloniaEdit.TextMate` 12.0.0——TextMate 方案用 VS Code 语法全集（`TextMateSharp.Grammars`），覆盖 `PreviewService.TextExtensions` 40+ 扩展名，**无需自研 XSHD**；内置 DarkPlus/LightPlus 主题，`Installation.SetTheme(RegistryOptions.LoadTheme(...))` 一行切换；rope-based TextDocument + 行虚拟化，大文件无压力
  - **架构确认**：PreviewType（查看器）与 Language（高亮）分离；语言识别优先级链 = 扩展名 `GetLanguageByExtension` → 魔数 `FileFormatDetector.Detect` → JSON/INI 结构特征（2026-09-21 已落地）→ 纯文本降级。Markdown 是纯文本超集无法内容识别、CSV 有独立查看器，均不需高亮
  - **实施路径**：Phase 1 NuGet+XAML（ScrollViewer+TextBox → TextEditor，去外层 ScrollViewer，caret 隐藏）→ Phase 2 语法分发（扩展名+结构特征兜底）→ Phase 3 主题联动（复用 `ActualThemeVariantChanged` 先例）→ Phase 4 回归（编码切换/字号/字体/降级/性能）→ Phase 5 可选增强（高亮开关、WordWrap、行号、结构 .txt 高亮）
  - **同步**：PLAN.md 条目从已废弃表移回正式 P2 区，预估 5-7h → 4-5h（免去自研 XSHD 的 ~2.5h）

**2026-09-21** — 文本格式内容识别扩展（B 保守版）：JSON/INI 内容启发式
  - **Core/Utils/FileFormatDetector.cs**：`DetectTextSubtype` 在 SVG/HTML/XML 之后新增 INI、JSON 两级内容识别
  - **INI 判定 `LooksLikeIni(content)`**（前 64 行逐行）：`[Section]` 段头 + 至少一行 key=value（或 ≥2 个段头）；key 不含空格/引号/方括号以排除 JSON 数组、Markdown 引用链接等误报；`;`/`#` 注释行、空行跳过
  - **JSON 判定 `LooksLikeJson(trimmed)`**（整体扫描）：首字符 `{`/`[`（计入括号配平基数）+ 括号不提前闭合（`}`/`]` 使深度为负即返回 false，容忍 head 截断未闭合）+ 对象要求含 `"key":` 引号键模式 + 数组要求含字符串或逗号分隔元素
  - 设计定位：为扩展名缺失/错误的格式识别提供内容兜底信号（层 2 结构特征，误报率≈0），为未来语法高亮 Language 识别铺路；Markdown/CSV 弱启发式不启用（Markdown 是纯文本超集无法可靠识别，CSV 由方案 A 扩展名兜底路径处理）
  - 预览链路验证：`ClassifyPreviewByMagicAsync` 扩展名兜底列表本已含 Json/Ini/Csv，`MapFileFormatToPreviewType` 将 Json/Xml/Ini 映射 `PreviewType.Text`（JSON/INI 按纯文本预览），Csv 已独立映射 `PreviewType.Csv`——内容识别与扩展名路径等效不冲突
  - 新增测试 `tests/MantisZip.Tests/Utils/FileFormatDetectorTextSubtypeTests.cs`（40 用例：JSON/INI 正反例 + XML/HTML/SVG/Text 回归）；修正 `LooksLikeJson` 首字符括号未计数导致闭合深度为负的 bug
  - 回归：Build 0 错误 0 警告，Core 403/403 通过，Avalonia 96/96 通过

**2026-09-21** — CSV 预览接入编码选择器 + 修复魔数路径 CSV 被误判为纯文本
  - **PreviewViewModel.cs**：`HasEncodingSelector`（预览面板编码选择是否显示）新增 `PreviewType.Csv`；`ShowCsv` 从 `File.ReadLines`（UTF-8 硬读 → GBK/Shift_JIS 中文 CSV 乱码）改为 `File.ReadAllBytes` + `DecodePreviewBytes()` 字节级解码，与 Text/Markdown/HTML 共享同一编码检测管线，并缓存 `_textPreviewBytes` 供编码切换复用
  - 新增 `RebuildCsv(string text)` 辅助方法（`text.Split('\n')` + `TrimEnd('\r')` + `Take(maxRows+1)` → `CsvData = table.DefaultView`），`ApplyEncodingRefresh()` 新增 `case PreviewType.Csv: RebuildCsv(text)`，编码切换即时重建 DataGrid
  - `ShowCsv` 补发 `CurrentDetectedEncodingName` / `HasDetectedEncoding` / `DetectedEncodingDisplay` 通知（与 ShowText 一致），编码选择器状态栏显示自动检测编码
  - **PreviewService.cs**：`MapFileFormatToPreviewType` 将 `FileFormat.Csv` 从 Text 分组独立出来映射到 `PreviewType.Csv`——修复魔数检测下 CSV 显示为纯文本的 bug（`ClassifyPreviewByMagicAsync` 扩展名兜底已正确识别 `FileFormat.Csv`，但最后映射被压回 `PreviewType.Text` 走 ShowText）
  - 回归：Build 0 错误，Tests 378/378 通过

**2026-09-20** — 文本预览编码选择器（Task 5 收尾）：进度文档双轨更新 + PLAN.md→PROGRESS.md 历史索引迁移 + 计划文件归档（`.omo/plans/未开始/text-preview-encoding-selector.md` → `已完成/`）

**2026-09-20** — 预览工具栏编码选择 ComboBox + 本地化（Task 4/5）
  - **PreviewPanel.axaml**：字体大小按钮之后插入编码选择 ComboBox（`ItemsSource=EncodingOptions` / `SelectedItem=SelectedEncoding` / `IsVisible=HasEncodingSelector`），带 `ItemContainerTheme`（`MinHeight=ControlHeightSm`）；紧随其后添加检测编码显示 TextBlock（`IsVisible=HasDetectedEncoding` / `Text=DetectedEncodingDisplay`）
  - **PreviewViewModel.cs**：`EncodingOptions` 改为 `private set` 支持语言切换重建；新增 `RefreshEncodingOptions()` 方法（重建整个列表 + `OnPropertyChanged` + 恢复当前选中项，直接赋值字段避免触发 `OnSelectedEncodingChanged` 副作用）；新增 `HasDetectedEncoding`（`bool`，null→Collapsed）和 `DetectedEncodingDisplay`（格式化字符串 `string.Format(T("Preview_Encoding_Detected"), name)`）；`OnCultureChanged` 调用 `RefreshEncodingOptions()`；`UpdateLocalizedStrings()` 新增 4 个 `Preview_Encoding_*` / `Preview_Tooltip_Encoding` 条目；`ApplyEncodingRefresh()` / `ShowText` 新增 `HasDetectedEncoding` / `DetectedEncodingDisplay` PropertyChanged 通知
  - **strings.zh-CN.json** + **strings.en.json**：新增 `Preview_Encoding_Auto`、`Preview_Encoding_SystemAnsi`（`{0}` 格式）、`Preview_Encoding_Detected`（`{0}` 格式）、`Preview_Tooltip_Encoding` 四个 key，zh/en 成对
  - **MainWindowViewModel.UpdateLocalizedStrings() keys 数组**：未添加（与现有 `Preview_*` 系列 key 不在此数组中的模式一致——预览绑定解析到 PreviewViewModel 自身的 `LocalizedStrings` 字典）
  - 检测编码 TextBlock 可见性方案：无现有 NullToVisibility 转换器，采用 `HasDetectedEncoding` bool 计算属性 + `IsVisible` 绑定（最简方案，无需新增转换器）
  - Patch: ComboBox 新增 `DisplayMemberBinding="{Binding DisplayName}"` 避免 record ToString 显示；ShowHtmlPreview/ShowHtmlFallback/ShowMarkdownPreview 补齐 `HasDetectedEncoding` + `DetectedEncodingDisplay` PropertyChanged 通知
  - 回归：Build 0 错误，Tests 378/378 通过

**2026-09-20** — 文本预览编码选择器：ViewModel 状态与解码管线（Task 2/5）
  - **PreviewViewModel.cs**：新增 `EncodingOption` 记录类型（Key/DisplayName）、`EncodingOptions` 下拉数据源（固定 9 项：auto + 7 种常用编码 + system ANSI）、`[ObservableProperty] SelectedEncoding`、`HasEncodingSelector`（Text/Markdown/Html 三类）、`CurrentDetectedEncodingName`
  - 新增解码管线：`DecodePreviewBytes()`（按 _currentEncodingKey 分发 auto→DetectAndDecodeText / system→DecodeText(null) / explicit→DecodeText(name)）、`OnSelectedEncodingChanged` partial method（切换+持久化+刷新）、`ApplyEncodingRefresh()`（按 PreviewType 刷新 TextContent/RebuildMarkdown/RebuildHtmlAsync）、`PersistEncodingPreference()`（写入 AppSettings.TextEncodingPreference）
  - `ShowText` 改为 `File.ReadAllBytes` + `DecodePreviewBytes()`，不再直接调用 `DetectAndReadText`
  - `RebuildMarkdown` / `RebuildHtmlAsync` 辅助方法（编码切换时重建控件树/WebView）
  - `OnPreviewTypeChanged` 新增 `HasEncodingSelector` 属性变更通知
  - Patch: 构造函数初始化 `SelectedEncoding`（从 `AppSettings.TextEncodingPreference` 恢复上次选择）；`PersistEncodingPreference` 跳过 "auto" 避免冗余写入；`RebuildHtmlAsync` 降级路径加 try/catch 防 fire-and-forget 未观察异常
  - 回归：Build 0 错误，Tests 378/378 通过

**2026-09-20** — Markdown/HTML 预览接入编码解码管线（Task 3/5）
  - **PreviewViewModel.cs**：`ShowMarkdownPreview` / `ShowHtmlPreview` / `ShowHtmlFallback` 三个入口方法从 `File.ReadAllText(Async)`（隐式 UTF-8）改为 `File.ReadAllBytes(Async)` + `DecodePreviewBytes()` 字节级解码，与 `ShowText` 共享同一编码检测管线
  - `ShowMarkdownPreview` 改为 `RebuildMarkdown()` 复用控件树重建，`IsToolbarVisible` 改为 `true`（显示编码选择器）；`ShowHtmlFallback` 同样改用 `RebuildMarkdown()`
  - 三个方法均调用 `OnPropertyChanged(nameof(CurrentDetectedEncodingName))` 通知 UI 刷新自动检测编码显示
  - 回归：Build 0 错误，Tests 378/378 通过

**2026-09-18** — 自适应压缩级别：多线程模式（第四选项）+ 统一帮助弹窗 + 仅存储格式自定义
  - **Core 层**：
    - `Models/AdaptiveOverrideRule.cs`：`AdaptiveCompressionMode` 新增 `MultiThreaded` 枚举值（基础模式 + 需压缩文件多线程加速）
    - `Abstractions/ArchiveEngine.cs`：`ArchiveOptions` 新增 `MultiThreadedStoreFormatIds`（HashSet&lt;string&gt;，多线程模式下用户自定义仅存储格式 ID 列表）
    - `Utils/ZipEntryClassifier.cs`：新增 `GetAdaptiveLevel` 重载（支持自定义 Store 格式列表），MultiThreaded 模式下内置已压缩扩展名 + 用户自定义格式 → Store
    - `Services/CompressService.cs`：`CompressRequest` 新增 `MultiThreadedStoreFormatIds` + `BuildOptions` 映射到 `ArchiveOptions`
    - `Engines/ZipEngine.cs`：`CompressAsync` + `AddToArchiveAsync` 非加密路径新增 MultiThreaded 分流 —— 文件按 `ZipEntryClassifier.GetAdaptiveLevel()` 分为 StoreGroup（level=0）和 CompressGroup（level>0），StoreGroup 走 ZipWriter Store，CompressGroup 走 `CompressGroupWithSevenZip`（SharpSevenZip `mt=on`）+ `MergeTempZipToWriter` 合并回 ZipWriter；两处调用均传入 `options.MultiThreadedStoreFormatIds`
    - ⚠ 后续修正（本条为 2026-09-18 当时的实现，保留原貌）：`MergeTempZipToWriter` 已删除。该方法把 7z mt=on 的产物解压回原始字节再用 .NET Deflate 重压，导致并行压缩成果 100% 被丢弃、文件被压两遍、最终压缩级别与用户设置脱钩。现改为「方案 A」：ZIP 内容以 7z 产物为准，纯压缩组直接 `File.Move`，混合组经 `ZipBinaryRewriter` 原样复制并追加 `Store` 条目；回归测试 `CompressAsync_MultiThreaded_PreservesSevenZipCompressedBytes` / `AddToArchiveAsync_MultiThreaded_PreservesSevenZipCompressedBytes` 锁定压缩字节不被重压。
  - **UI 层**：
    - `Models/AppSettings.cs`：新增 `MultiThreadedStoreFormatIds`（List&lt;string&gt;）+ `GetDefaultMultiThreadedStoreFormatIds()`（内置 37 个已压缩格式 ID）
    - `ViewModels/SettingsWindowViewModel.cs`：新增 `AdaptiveModeMultiThreaded` 属性 + `IsMultiThreadedMode` / `IsFormatCatalogVisible` / `IsUserRulesVisible` / `IsMultiThreadedHintVisible` 计算属性 + `MultiThreadedStoreFormats`（ObservableCollection&lt;StoreFormatItemViewModel&gt;）+ `PopulateMultiThreadedStoreFormats` / `SaveMultiThreadedStoreFormats` + `AdaptiveModeMultiThreadedText` 本地化文本
    - `ViewModels/SettingsWindowViewModel.cs`（新 VM）：`StoreFormatItemViewModel`（Id / DisplayName / Extensions / IsSelected）用于多线程模式下格式选择复选框
    - `Views/SettingsWindow.axaml`：自适应标题改为 Grid（文字 + 橙色「实验性」标签 + [?] 帮助按钮）+ 第四个 RadioButton（自适应 + 多线程）+ 多线程提示 TextBlock + 格式目录/用户规则 `IsVisible` 绑定；格式目录区域 SplitPanel 模式切换（StoreForCompressed/SmartDetect = 只读格式展示，MultiThreaded = 可交互 CheckBox 列表）
    - `Views/SettingsWindow.axaml.cs`：新增 `OnAdaptiveHelpClick` 事件处理
    - `Dialogs/HelpDialog.axaml(.cs)`（新文件）：统一帮助弹窗外壳（HelpTitle + HelpContent + 关闭按钮）
    - `Dialogs/AdaptiveHelpContent.axaml(.cs)`（新文件）：自适应压缩级别帮助内容（四个模式介绍 + 多线程警告）
    - `Services/CompressFlow.cs`：`BuildRequest` 传递 `MultiThreadedStoreFormatIds` 到 `CompressRequest`
  - **i18n**：新增 13 个 key（`Settings_AdaptiveMode_MultiThreaded` / `Settings_AdaptiveMode_MultiThreaded_Hint` / `MsgBox_Close` / `Adaptive_Help_*` / `Settings_StoreFormat_Section` / `Settings_StoreFormat_Desc`），zh-CN + en 成对
  - 验证：0 errors / 0 warnings，424 测试通过

**2026-09-18** — 拖拽目标路径检测：修复工具栏松手失败 + 抽取共享方法
  - **DropTargetDetector.cs**：`TryGetExplorerPath` default 分支原来返回 `(null, None)`，未处理 `ToolbarWindow32`、`SysListView32` 等 Explorer 子窗口；新增 `FindRecognizedAncestor(hWnd)` 共享方法，向上遍历父窗口链查找 `CabinetWClass` / `#32770` / `Progman` / `WorkerW`；`TryGetExplorerPath` 改为调用 `FindRecognizedAncestor` 后按类名分发；删除冗余 `TryGetDesktopPath`
  - **OverlayController.cs**：`ClassifyWindow` 改为调用 `DropTargetDetector.FindRecognizedAncestor`，拆分为 `ClassifyCabinetWindow` / `ClassifyDialogWindow` 辅助方法；与松手后检测共用同一套父窗口链遍历逻辑，杜绝 overlay 显示路径但松手后识别失败的不一致问题
  - 回归：Build 0 错误

**2026-09-18** — Win32 P/Invoke 辅助方法抽取：消除重复模式
  - **NativeMethods.cs**：新增 `GetWindowUnderCursor()`（封装 `GetCursorPos` + `WindowFromPoint`）、`GetWindowClassName(hWnd)`（封装 `GetClassName` + `StringBuilder`）
  - **DropTargetDetector.cs**：`DetectTargetDirectory` 改用 `GetWindowUnderCursor()`；`FindRecognizedAncestor` 改用 `GetWindowClassName()`；`TryGetDialogPathViaWin32` 回调内改用 `GetWindowClassName()`
  - **OverlayController.cs**：`UpdatePosition` 改用 `GetWindowUnderCursor()`
  - **DragDropService.cs**：`IsOverOwnWindow` 改用 `GetWindowUnderCursor()`
  - 消除 3 处 `GetCursorPos` + `WindowFromPoint` 重复、5+ 处 `GetClassName` + `StringBuilder` 重复
  - 回归：Build 0 错误

**2026-09-17** — ZIP 自适应压缩（per-entry Store 已压缩文件）
  - **Core 层**：
    - `Abstractions/ArchiveEngine.cs`：`ArchiveOptions` 新增 `AdaptiveCompression`（bool，默认 false）
    - `Utils/ZipEntryClassifier.cs`（新文件）：按扩展名分类已压缩文件（图片/音视频/字体/归档/已压缩文档等 60+ 扩展名），`GetAdaptiveLevel(filePath, userLevel, adaptive)` 返回实际压缩级别
    - `Engines/ZipEngine.cs`：`ReadFileWithRetry`（主压缩路径）和 `AddToArchiveAsync` 接入自适应级别 —— 仅 Deflate/Deflate64 归档 + 非加密时生效，自动为已压缩文件设置 `CompressionLevel = 0`（Store）
  - **UI 层**：
    - `Models/AppSettings.cs`：新增 `AdaptiveCompression`（默认 false）
    - `Controls/DynamicFormatOptionsPanel.axaml(.cs)`：ZIP 面板新增「自适应压缩」复选框 + `AdaptiveCompression` 只读属性 + `AdaptiveCompressionLabel` 本地化标签 + `LoadDefaults` 加载
    - `ViewModels/CompressSettingsViewModel.cs`：新增 `AdaptiveCompression` 属性 + 从 AppSettings 加载
    - `Dialogs/CompressSettingsWindow.axaml.cs`：`SnapshotFormatOptionsToViewModel` 快照面板值
    - `Services/CompressFlow.cs`：`BuildRequest` 映射到 `CompressRequest.AdaptiveCompression`
    - `Core/Services/CompressService.cs`：`CompressRequest` 新增 `AdaptiveCompression` + `BuildOptions` 映射到 `ArchiveOptions`
  - **i18n**：`FormatOptions_ZIP_AdaptiveCompression`（zh-CN + en）
  - 验证：18 项可行性探测全绿；Core 398 + Avalonia 96 测试通过

**2026-09-17** — 自适应压缩级别升级（三模式 + 格式目录 + 用户规则）
  - **Core 层**（5 新文件 + 1 修改）：
    - `Models/FormatDefinition.cs`（新）：格式定义模型（Id / DisplayName / Extensions / MagicHex / IsBuiltIn）
    - `Models/AdaptiveOverrideRule.cs`（新）：`AdaptiveLevel` 枚举（Store/Fast/Normal/Max/Global/GlobalPlusOne/GlobalMinusOne/Custom）、`AdaptiveCompressionMode` 枚举（Disabled/StoreForCompressed/SmartDetect）、`AdaptiveOverrideRule` 规则模型
    - `Utils/CompressionCoefficients.cs`（新）：经验系数表 — 7 分类（text/code/image_lossy/image_lossless/media/binary/archive）× 7 级别 × ZIP/7z 双表；`ClassifyByExtension`、`GetRate` 方法
    - `Services/FormatCatalog.cs`（新）：格式目录 — 内置 40+ 格式定义（从静态映射表初始化），`GetAll` / `GetById` / `GetByExtension` 查询接口
    - `Utils/AdaptiveRuleMatcher.cs`（新）：规则匹配器 — 优先级：用户自定义规则 → 内置分类；`ResolveLevel` / `ResolveAdaptiveLevel` / `ComputeMajorityLevel` 方法
    - `Abstractions/ArchiveEngine.cs`：`ArchiveOptions` 新增 `AdaptiveCompressionMode` 枚举属性 + `AdaptiveCompression` bool 向后兼容包装
  - **Engine 层**（3 文件修改）：
    - `Engines/ZipEngine.cs`：两处 `AdaptiveCompression == true` → `AdaptiveCompressionMode != Disabled`（null-safe）
    - `Services/CompressService.cs`：`CompressRequest.AdaptiveCompression`（bool）→ `AdaptiveCompressionMode`（enum）；`BuildOptions` 映射到 `ArchiveOptions.AdaptiveCompressionMode`
    - `UI/Services/CompressFlow.cs`：per-session bool + 全局 enum → 解析为 `AdaptiveCompressionMode` 传给 CompressRequest
  - **UI 层**（3 文件修改）：
    - `Views/SettingsWindow.axaml`：新增 3 个 Border 面板（自适应模式三选一 RadioButton + 格式目录 ItemsControl + 规则列表 ItemsControl）
    - `ViewModels/SettingsWindowViewModel.cs`：新增 `AdaptiveCompressionMode` / `AdaptiveOverrides` / `CustomFormats` / `BuiltInFormats` 属性 + 加载/保存/增删改逻辑 + `FormatDefinitionViewModel` / `AdaptiveOverrideRuleViewModel` 子 VM
    - `Models/AppSettings.cs`：新增 `AdaptiveCompressionMode`（默认 StoreForCompressed）、`CustomFormats`（List<FormatDefinition>）、`AdaptiveOverrides`（List<AdaptiveOverrideRule>）+ 默认规则初始化
  - **i18n**：32 个新增 key（zh-CN + en）— Settings_AdaptiveCompression_*, Settings_FormatCatalog_*, Settings_AdaptiveOverrides_*
  - **Tests**：`AdaptiveCompressionTests.cs` — 22 项单元测试（CompressionCoefficients 7 + FormatCatalog 6 + AdaptiveRuleMatcher 9）
  - 验证：Core 424 + Avalonia 96 测试通过；构建 0 warnings / 0 errors

**2026-09-17** — SettingsWindow 自适应压缩独立子 tab
  - `Views/SettingsWindow.axaml`：压缩选项卡内「自适应压缩」三面板（模式选择/格式目录/规则管理）从「通用」子 tab 移至独立「自适应」子 tab
  - `ViewModels/SettingsWindowViewModel.cs`：新增 `CompressTabAdaptiveHeader` 属性 + `OnPropertyChanged` 注册
  - i18n：新增 `Settings_Compress_Tab_Adaptive`（zh-CN: "自适应" / en: "Adaptive"）

**2026-09-17** — 自适应压缩调试日志
  - `Core/Utils/AdaptiveRuleMatcher.cs`：`ResolveLevel` 全路径日志（mode / file / category / rule match / final level）；`ComputeMajorityLevel` 统计日志
  - `Core/Engines/ZipEngine.cs`：两处 per-entry 自适应决策日志（`CompressAsync` + `AddToArchiveAsync`），含 entry level / global level / mode / skip reason
  - `UI/Services/CompressFlow.cs`：`BuildRequest` 模式解析日志（per-session bool + global enum → final mode）

**2026-09-17** — 自适应压缩设置交互完善（格式/规则 CRUD）
  - `Dialogs/AddCustomFormatDialog.axaml(.cs)`（新）：添加/编辑自定义格式对话框（名称 + 扩展名 + 魔数 hex），支持 `SetExistingValues` 编辑模式
  - `Dialogs/EditAdaptiveRuleDialog.axaml(.cs)`（新）：添加/编辑规则对话框（名称 + AdaptiveLevel 下拉），支持 `SetExistingValues` 编辑模式
  - `Views/SettingsWindow.axaml`：自定义格式行添加 ✏/✕ 编辑删除按钮；规则行添加 ✏/✕ 编辑删除按钮；Add/Reset 按钮接线 Command
  - `Views/SettingsWindow.axaml.cs`：4 个 click handler（EditCustomFormat / DeleteCustomFormat / EditRule / DeleteRule）
  - `ViewModels/SettingsWindowViewModel.cs`：AddCustomFormat 改为 async + 弹窗；新增 EditCustomFormat / DeleteCustomFormat / AddRule / EditRule / DeleteRule / ResetDefaults（禁用所有规则）
  - i18n：7 个新增 key（对话框标题/提示）

**2026-09-17** — EditAdaptiveRuleDialog 补充格式多选
  - `Dialogs/EditAdaptiveRuleDialog.axaml`：新增适用格式 CheckBox 多选列表区域
  - `Dialogs/EditAdaptiveRuleDialog.axaml.cs`：新增 `PopulateFormats(allFormats, selectedIds)` 方法（内置+自定义格式填充），`SetExistingValues` 扩展 `formatIds` 预选参数，`SelectedFormatIds` 属性输出选中结果
  - `ViewModels/SettingsWindowViewModel.cs`：AddRule/EditRule 传入 `FormatCatalog.GetAll() + CustomFormats`，编辑模式传入已有 FormatIds

**2026-09-17** — 构建警告清理（28 warnings → 0）
  - `Models/IconProvider.cs`：22 处 `SKPath.MoveTo/LineTo/Close` 弃用警告 → 迁移到 `SKPathBuilder` + `Detach()`（4 个路径：folder back、folder tab、music note、play triangle）
  - `ViewModels/PreviewViewModel.cs`：2 处 `Bitmap.Save(ms)` → `Bitmap.Save(ms, new PngBitmapEncoderOptions())`；1 处 `DrawBitmap(src, 0, 0)` → `DrawBitmap(src, 0, 0, new SKSamplingOptions())`
  - `Services/IcoParser.cs`：1 处 `DrawBitmap` 同上修复
  - `Services/ExtractFlow.cs`：1 处 CS8602 nullable 解引用 → `CreateExtractOptions(...)!`
  - `Services/SelectedItemsExtractService.cs`：1 处 CS8602 同上修复
  - 构建结果：0 warnings / 0 errors

**2026-09-17** — 自适应压缩可行性验证（18 条探针，全绿）
  - 新增 `AdaptiveCompressionFeasibilityTests.cs`：验证 per-entry 压缩级别、Store 配方、格式限制、7z.dll 互操作、内存压缩能力
  - 发现 3 个计划未覆盖的陷阱：
    1. `CompressionLevel = 0` 不是通用 Store — ZStandard level=0 抛异常（有效范围 1-22）
    2. per-entry `CompressionType = None` 单独设置会抛异常 — 必须配对 `CompressionLevel = 0`
    3. 不支持的级别是「抛异常」而非「静默忽略」— `canPerEntry` 门控是硬性要求
  - 意外收获：BZip2/LZMA/PPMd 归档**可逐条目 Store**（`type=None,lvl=0`），自适应在这些格式里仍然有效（跳过已压缩文件）
  - 验证 SharpSevenZip `CompressStream(in, out, pwd)` 纯内存压缩可用（预估器采样路径）
  - `SevenZipEngineTests.cs` 新增 ZIP mt=on 探针测试（Skip）
  - 全量：Core 398 通过 / 3 跳过，Avalonia 96 通过 / 2 跳过

**2026-09-17** — 修复文本预览 936 编码报错 + 种子文件 GBK 中文乱码
  - **App.axaml.cs**：`OnFrameworkInitializationCompleted` 开头注册 `CodePagesEncodingProvider`（此前 Avalonia 迁移遗漏，AGENTS.md 声称已注册但代码无）。未注册时 `Encoding.GetEncoding(936)` 抛 `NotSupportedException`，文本预览 fallback 到系统 ANSI 代码页（中文系统 936）时提示 "coding 936 无法预览"
  - **TorrentParser.cs**（共享层）：`DetectDecodingEncoding` 探测 root dict 的 `encoding` 字段（BitComet 1.x 老种子声明 `encoding=GBK`），普通字符串按声明编码解码而非硬编码 UTF-8；`ParseString`/`ParseDictionary`/`ParseList`/`ParseValue` 增加解码编码参数，`.utf-8` 后缀字段（`name.utf-8`/`path.utf-8`/`comment.utf-8`）值恒按 UTF-8 解码（BEP 惯例，不受 encoding 字段影响）；name/path/comment 读取优先 `.utf-8` 后缀字段
  - 实测验证：100DVD.rar 内 BitComet 1.15 种子（encoding=GBK + path.utf-8 并存），修复前 path 中文满屏 U+FFFD，修复后 0/9 乱码条目（`100部最新DVD大片种子…` 等全部正确）
  - 回归：Build 0 错误（6 条预存 NU1903 依赖审计警告）

**2026-09-17** — 文件列表列标题右键菜单空白修复
  - **MainWindow.axaml.cs**：`GetColumnHeaderText` 改取列头 StackPanel 中第一个 TextBlock（列标题文字）；原 `LastOrDefault` 误取到排序箭头 TextBlock（`NameHeaderArrow` 等，初始 `Text=""`），导致 `ColumnHeaderContextMenu_Opening` 对全部列判定为空跳过、菜单空白（排序箭头功能 ca67db5 在列选择菜单 d1c0537 之后引入，打破旧假设）
  - 回归：Build 0 错误（6 条预存 NU1903 依赖审计警告）

**2026-09-16** — 压缩/解压性能优化（解压并行调度 + 7z 多线程压缩 UI）
  - **7z 多线程压缩接线**：
    - `Controls/DynamicFormatOptionsPanel.axaml(.cs)`：7z 面板新增「多线程压缩」复选框（`MultiThreadCheck`）+ `SevenZipMultithreaded` 只读属性 + `MultiThreadCheck_IsCheckedChanged`
    - `ViewModels/CompressSettingsViewModel.cs`：新增 `SevenZipMultithreaded` 属性 + 从 AppSettings 加载初始值
    - `Dialogs/CompressSettingsWindow.axaml.cs`：`SnapshotFormatOptionsToViewModel` 快照面板值
    - `Services/CompressFlow.cs`：`BuildRequest` 映射到 `CompressRequest.SevenZipMultithreaded`
    - `Views/MainWindow.axaml.cs`：对话框 VM → 执行 VM 拷贝
    - `Views/SettingsWindow.axaml` + `ViewModels/SettingsWindowViewModel.cs`：设置窗口 7z 默认选项新增全局开关（`SevenZipMultithreaded` 字段/文本/加载/保存/OnPropertyChanged）
    - `Models/AppSettings.cs`：`SevenZipMultithreaded`（默认 true）
  - **解压并行调度**（`ParallelExtractDegree` 1-16，默认 CPU 核心数）：
    - `Dialogs/ExtractSettingsWindow.axaml` 解压标签页 NumericUpDown + `ViewModels/ExtractSettingsViewModel.cs` 绑定
    - `Services/ExtractFlow.cs` / `SelectedItemsExtractService.cs` 传递并行度到引擎
  - **i18n**：新增 `FormatOptions_7z_MultiThread`（压缩对话框）+ `Settings_SevenZip_MultiThread`（设置窗口），zh-CN/en 成对同步（1168 keys 对齐）
  - 验证：Core 380 + Avalonia 96 测试全绿，0 构建错误 0 警告

**2026-09-16** — Avalonia 12.0.4 → 12.1.2 全栈升级
  - **MantisZip.UI.Avalonia.csproj**：
    - Avalonia 12.0.4 → 12.1.2
    - Avalonia.Controls.DataGrid 12.0.0 → 12.1.2
    - Avalonia.Controls.WebView 12.0.1 → 12.1.0
    - Avalonia.Desktop 12.0.4 → 12.1.2
    - Avalonia.Themes.Fluent 12.0.4 → 12.1.2
  - 验证：96 Avalonia + 373 Core 测试全绿，0 构建错误
  - 新增 CS0618：`Bitmap.Save(Stream, int?)` → `BitmapEncoderOptions` 重载（PreviewViewModel.cs 2 处）

**2026-09-16** — NuGet 核心依赖全面升级
  - **MantisZip.UI.Avalonia.csproj**：
    - Markdig 0.40.0 → 1.3.2（大版本升级，API 全向兼容，无需代码改动）
    - SkiaSharp 3.119.4 → 4.152.0（大版本升级，24 项 CS0618 deprecation warning 为非阻塞技术债：`SKPath.MoveTo/LineTo/Close` → `SKPathBuilder`、`SKCanvas.DrawBitmap` → 新 `SKSamplingOptions` 重载）
    - Svg.Skia 2.0.0.5 → 5.2.1（大版本升级，依赖 SkiaSharp ≥4.148.0，SVG 渲染 API 无破坏性变更）
    - HarfBuzzSharp 14.2.0 → 14.2.1.3（次版本升级，与 SkiaSharp 无交叉依赖）
  - **MantisZip.Core.csproj**：
    - SharpCompress 0.48.1 → 0.50.4（次版本升级，ZipArchive.OpenArchive/TarReader/TarWriter/IEntry 属性全部兼容，无代码改动）
  - 验证：96 Avalonia + 373 Core 测试全绿，0 构建错误
  - 技术债：IconProvider.cs（18 项 SKPath）、IcoParser.cs（1 项 DrawBitmap）、PreviewViewModel.cs（1 项 DrawBitmap）的 deprecation warning 待后续清理

**2026-09-16** — 计划文档维护：清理过时 WPF 引用，核实当前状态
  - `selfcontained-size-optimization.md`：重写，移除所有 WPF 引用，.NET 9 → .NET 10，项目路径改为 MantisZip.UI.Avalonia，移除 WPF→Avalonia 迁移前置条件
  - `cross-platform-port.md`：移除 `nuget-dependency-upgrade` 前置依赖，更新已完成表格（WPF 版本已删除）
  - `cli-extract-open-folder.md`：补充当前核实结论（CLI 路径仍无打开文件夹逻辑）
  - `compression-performance-optimization.md`：补充当前状态（缓冲区仍为 256KB）

**2026-09-15** — Office 图片预览计划新增：三方案渐进式设计
  - `.omo/plans/已完成/office-content-preview-avalonia.md`：新增「Office 图片预览」章节（现状分析 + 方案 A/B/C + 推荐实施顺序）
    - 方案 A（PPTX 图片，~50 行）：复用 Canvas 坐标系统，`p:pic` → `a:xfrm` 定位 + `r:embed` 图片提取
    - 方案 B（+DOCX 行内图片，~150 行）：`w:drawing/wp:inline` 检测 + `word/media/` 提取
    - 方案 C（浮动定位，不推荐）：DOCX `w:anchor` / XLSX `xdr:twoCellAnchor`，需重构布局系统
  - `docs/PLAN.md`：待实现表格新增 P2 条目「Office 图片预览」

**2026-09-15** — 压缩预估计划文档更新：SharpCompress per-entry 级别分析与选项联动矩阵
  - `.omo/plans/未开始/compression-estimator.md`：引擎分析重写（SharpCompress 0.49.0+ per-entry 支持）、ZIP 库生态表更新、`CompressService` 路径移除、限制章节（压缩模式/加密/文件大小）、选项联动矩阵（5 种组合）、UI 提示建议、`canPerEntry` + `ComputeMajorityLevel` 实现伪代码、DoD 更新

**2026-09-13** — HTML 预览安全设置独立子标签页
  - **SettingsWindow.axaml**：预览 tab 新增「HTML」子标签页（`IconHtml` 图标），将 HTML 预览安全设置（3 个 CheckBox）从「通用」tab 迁移至独立子 tab；新增 `PreviewTabHtmlHeader` 属性 + `OnCultureChanged` 刷新
  - **AppIcons.axaml**：新增 `IconHtml` Geometry（`<>` 尖括号矢量图标）
  - 本地化：新增 `Settings_Preview_Tab_Html`（HTML / HTML），zh + en 成对
  - 回归：Build 0 警告 0 错误

**2026-09-13** — HTML 安全设置子面板美化
  - 安全设置 Border 新增标题栏（`HtmlSecuritySectionText`，SemiBold 14px）、描述文字（`ThemeTextSecondaryBrush`，12px Wrap）、分隔线 + 选项区域间距优化

**2026-09-13** — HTML 预览安全设置（JS/外部资源/导航三开关）
  - **AppSettings.cs**：新增 `AllowJavaScript`、`AllowExternalResources`、`AllowNavigation`（均默认 `false`）
  - **SettingsWindowViewModel.cs**：新增 `[ObservableProperty]` + load/save + `OnCultureChanged` 刷新（14 处匹配）
  - **PreviewViewModel.cs**：`ShowHtmlPreview` 注入 CSP `<meta>` 标签（按 3 个开关控制 `script-src`/`img-src`/`style-src`/`font-src`）
  - **PreviewPanel.axaml.cs**：`NavigationStarting` 事件拦截非 `file://` 导航
  - 本地化：新增 7 个安全设置 key（`Settings_Security_Title`/`Description`/`AllowJavaScript`/`AllowExternalResources`/`AllowNavigation`/`Warning_Text` + `Settings_Preview_SecuritySection`），zh + en 成对
  - 回归：Build 0 警告 0 错误

**2026-09-13** — Markdown 预览支持源码/渲染切换
  - **PreviewViewModel.cs**：新增 `IsMarkdownPreviewActive` 属性，`</>` 按钮绑定 `IsSourcePreviewActive`（HTML & Markdown 共用）；`OnPreviewTypeChanged` 中补充 `IsHtmlPreviewActive` 通知
  - **PreviewPanel.axaml**：Markdown 源码 TextBox 绑定 `IsMarkdownSourceVisible`
  - 本地化：无需新增 key（复用已有 `Preview_Source`/`Preview_Render`）
  - 回归：Build 0 警告 0 错误

**2026-09-12** — 报错信息一键复制
  - **AppMessageBox**：新增「复制错误信息」按钮（仅 Error/Warning 图标弹窗显示，一处改动覆盖全部 49 处弹窗调用点），点击经 `DataTransfer`/`SetDataAsync`（Avalonia 12 新剪贴板 API，`SetTextAsync` 已移除）复制「MantisZip {版本} + yyyy-MM-dd HH:mm:ss 时间戳 + 标题（如有）+ 完整消息」到剪贴板，按钮短暂显示「已复制 ✓」1.5s 反馈；剪贴板失败写 `App.DebugLog` 不静默
  - **主窗口状态栏**：`StatusMessage` 由 TextBlock 改为视觉一致的只读 TextBox（透明背景 / `BorderThickness=0` / `Padding=0` / `MinHeight=0` / 右对齐），支持鼠标选中 + Ctrl+C 复制错误文本
  - 本地化：新增 `MsgBox_Copy`（复制错误信息 / Copy error info）、`MsgBox_Copied`（已复制 ✓ / Copied ✓），zh + en 成对插入文件头（规则 13）
  - 回归：Build 0 警告 0 错误；96 通过 / 0 失败 / 2 跳过（既有 IconProvider）

**2026-09-12** — 损坏压缩包打开/测试静默通过修复（Avalonia 侧）
  - **MainWindowViewModel.TestArchive**：捕获 `TestArchiveAsync` 的 bool 结果——`RunWithProgress` 的 completed 仅表示「未取消/未抛异常」，此前损坏包也会显示「压缩包完整性验证通过 ✅」；现 `completed && testOk` 才显示通过，否则 `Status_TestFailed`（连带修复：TarGz 测试失败此前同样被吞）
  - **PasswordService.QuickVerifyPassword**：改用严格 `ZipArchive.OpenArchive`（与 ZipEngine 一致，避免损坏包被魔数误判为 Tar 后密码验证静默通过），同步补 `using SharpCompress.Archives.Zip`
  - 回归：Build 0 警告 0 错误；UI 测试 96 通过 / 0 失败 / 2 跳过
**2026-09-11** — 骨架目录图标根因修复 + 骨架态统计文本：`IconKey` getter 在 `IsArchiveNode` 之后新增 `HasLoadingPlaceholderChild` 检查，含占位子节点的目录节点返回 `IconFolderSync`（此前仅有 archive 节点走该分支，普通目录节点始终返回 `IconFolder`，根因：骨架占位节点是目录的子节点而非自身，`IsLoadingPlaceholder` 分支永远不会命中）；`DirectoryInfoText` 含占位子节点时显示「加载中」替代空白；骨架实时进度计数器方案已写入 `.omo/plans/未开始/skeleton-progress-counter.md`（P2，待实施）

**2026-09-10** — 骨架状态目录图标区分（FluentUI folder_sync）
  - **AppIcons.axaml**：新增 `IconFolderSync` Geometry 资源（FluentUI `folder_sync_20_regular` SVG 路径数据）
  - **PreviewTreeNode**：`IconKey` getter 在 `IsLoadingPlaceholder` 时返回 `"IconFolderSync"`（原返回 `null`），骨架状态目录节点显示同步图标而非空白
  - **IconTestViewModel**：`LoadAllIcons()` 注册 `IconFolderSync`（资源库→文件夹同步）

**2026-09-10** — 压缩预览渐进式加载（compress-preview-progressive-loading）
  - **PreviewTreeNode**：新增 `IsLoadingPlaceholder`/`IsTruncatedNode`/`DisplayLabel`（`IsLoadingPlaceholder` 时返回本地化「加载中」文案）/`ShallowClone`；`DirectoryInfoText` 增加 `HasLoadingPlaceholderChild` 判空保护（占位子节点时返回空，避免显示误导的文件计数）；`IsEmptyDirectory` 增加 `!HasLoadingPlaceholderChild` 条件（含占位视为非空）
  - **ResultPreviewService**：新增 `SourceSubtree` record（Node+IsFull）；`BuildSourceSubtree` 公开方法（maxDepth/maxWidthPerDir/CT）+ `AssembleCompressPreview` 装配方法；`BuildDirectoryNode` 重构（`depth>=maxDepth` 时子目录挂占位、文件仍枚举 + `HasAnyEntry` 语义不变）+ `CreateLoadingPlaceholder` 工厂；`BuildCompressPreview` 简化为调用 `BuildSourceSubtree` + `AssembleCompressPreview`；`BuildSeparateArchivesPreview` 改为消费 `BuildSourceSubtree` 结果
  - **CompressSettingsViewModel**：`BuildCompressPreviewCoreAsync` 改为两阶段——Phase A 浅层扫描所有源（maxDepth=1）→ Phase B 串行全量重建（每源 250ms 节流调用 `AssembleCompressPreview` 渐进替换子树）→ Phase C 最终装配（Plan 输出路径/模式）；新增 `_sourceCache`（Dictionary<path, SourceSubtree>）+ `FilterSignature` 签名失效检测 + `_previewCts` 异步取消 + `AdoptPlan` 时取消旧 CTS
  - **ResultTreeView.axaml/.axaml.cs**：ScrollViewer 添加 `x:Name="TreeScrollViewer"`；`RebuildDisplayTree` 在 `DispatcherPriority.Loaded` 保存/恢复滚动偏移
  - **CompressPreviewProgressiveTests**（9 个测试）：浅层深度截断、空目录无占位、宽度上限截断+目录优先、占位属性验证、父目录含占位不判空、全量无占位、取消穿透、过滤一致性浅层+全量、装配等价
  - 回归：96 通过 / 0 失败 / 2 跳过

**2026-09-10** — 解压预览冲突检测优化（extract-preview-conflict-detection-optimization）
  - **ResultPreviewService**：新增 `ApplyConflictMarkers` + `MarkConflicts` 静态方法，实现三项优化（① destDir 不存在整批跳过零 I/O、② 被过滤项不检查、③ 父目录不存在子树短路）；重构 `BuildExtractPreview` 删除内联冲突检测块，改用 `ApplyConflictMarkers(destNode, destDir)` 一次调用；废弃并删除 `MarkDirectoryConflicts` 私有方法
  - **ExtractSettingsViewModel**：单包路径 `BuildAndAssignSingleAsync` 改为两阶段冲突检测（depth 2 快速上屏 → 全量后台补全），新增 `_conflictCts` 取消令牌（新请求到达时终止前一轮），新增 `PreviewTreeInvalidated` 事件 + `CancelConflictScan()` 公开方法
  - **ExtractSettingsWindow**：`OnLoaded` 订阅 `PreviewTreeInvalidated` → `PreviewTree.RefreshDisplay()`，`Closed` 事件追加 `ViewModel.CancelConflictScan()`
  - **ExtractConflictMarkerTests**（8 个测试）：destDir 不存在/null 全 false、过滤文件/目录跳过检查、父目录不存在子树短路、depth 2/1/全量深度验证
  - 回归：86 通过 / 0 失败 / 2 跳过（原有 IconProvider），零回归

**2026-09-10** — 收藏相关 UI 图标统一 + 图标测试窗口资源键可复制
  - 新增 FluentUI Bookmark 图标系列（`Resources/Icons/AppIcons.axaml`）：
    - `IconBookmark`（收藏）、`IconBookmarkAdd`（添加到收藏）、`IconBookmarkMultiple`（收藏管理器）、`IconBookmarkOff`（取消收藏）
    - 路径数据取自 FluentUI System Icons 24×24 regular 变体
  - 应用图标（替换原 `IconStar`）：
    - `Dialogs/FavoriteManagerWindow.axaml`：添加/编辑/删除/上移/下移按钮改为图标+文字（BookmarkAdd / Bookmark / BookmarkOff / ArrowUp / ArrowDown）
    - `Views/MainWindow.axaml`：工具→收藏夹管理菜单 → `IconBookmarkMultiple`；测试→添加收藏对话框 → `IconBookmarkAdd`；工具→密码管理器菜单 `IconKey` → `IconKeyMultiple`
    - `Controls/QuickPathPicker.axaml` / `Controls/QuickPathControl.axaml`：收藏快捷按钮 / 收藏 Tab → `IconBookmark`
    - `Dialogs/CustomFilePickerDialog.axaml`：添加收藏按钮 → `IconBookmarkAdd`
  - `ViewModels/IconTestViewModel.cs`：`收藏夹管理` 条目改用 `IconBookmarkMultiple`；资源库新增 4 条 Bookmark 记录 + `IconStar` 备用记录（AGENTS.md 规则 8）
  - `Dialogs/IconTestWindow.axaml`：`PathIcon 资源键` 列由 `DataGridTextColumn` 改为 `DataGridTemplateColumn` + 只读 `TextBox`（`IsReadOnly=True`、无边框透明背景），支持选中复制资源键
  - 验证：`dotnet build` 0 警告 0 错误；运行时启动无 XAML 资源解析异常

**2026-09-10** — 文件过滤编辑器布局优化：文件大小和日期筛选条件改为水平排列
  - 修改文件：`FileFilterEditor.axaml`
  - 文件大小部分：将最小值和最大值从两行纵向排列改为一行水平排列
    - 布局：`最小值标签` + `最小值输入框` + `单位选择框` + `最大值标签` + `最大值输入框`
    - 使用6列Grid实现水平对齐，单位选择框占据剩余空间
  - 日期部分：将起始日期和截止日期从两行纵向排列改为一行水平排列
    - 布局：`起始日期标签` + `起始日期选择器` + `截止日期标签` + `截止日期选择器`
    - 使用6列Grid实现水平对齐
  - 效果：筛选面板更加紧凑，减少垂直空间占用

**2026-09-10** — 修复设置窗口语言面板「翻译贡献者{0}」占位符未被替换
  - 根因：`SettingsWindowViewModel.LanguageTranslatorText` 属性调用 `LocalizationManager.T("Settings_Language_Translator")` 时未传递翻译者名称参数，导致 `{0}` 占位符未被替换
  - 修复：将 `LanguageTranslatorText` 从表达式主体属性改为完整属性，从 `LocalizationManager.AvailableLanguages` 获取当前语言的 `TranslatorText`，并传递给 `T("Settings_Language_Translator", translator)` 进行格式化
  - 影响：设置窗口语言面板现在正确显示「翻译贡献者: 螳螂卜禅 & AI 助手 — 简体中文翻译」（中文）或「Translator: MantisZen & AI Assistant — English Translation」（英文）

**2026-09-09** — 修复设置窗口文件关联「全选」/「取消全选」按钮无效
  - 根因：`SelectAllAssoc`/`DeselectAllAssoc` 仅修改旧的 `AssocXxx` bool 属性，但 UI CheckBox 绑定的是 `AssocItems` 集合中 `FormatAssocItemModel.IsEnabled`，两者未同步
  - 修复：两个方法末尾追加 `RefreshAssocStatus()` 调用，将 `AssocXxx` 新值同步到 UI 模型

**2026-09-09** — 代码质量修复 + 补充 Core 层单元测试 69 个
  - **ZipEngine sync-over-async 修正**：`AddToArchiveAsync` 和 `DeleteEntriesAsync` 均为 `async Task` 方法，内部却用 `GetAwaiter().GetResult()` 调用 `ZipBinaryRewriter.RewriteAsync`；改为 `await` 并将 `DeleteEntriesAsync` 的 `Task.Run(() => ...)` 改为 `Task.Run(async () => ...)` 以支持 await
  - **空 catch 块补充异常日志**（4 处）：
    - `App.axaml.cs`：`DebugLog` 写入失败的空 catch → `Debug.WriteLine`
    - `MainWindow.axaml.cs`：日志写入失败的空 catch → `Debug.WriteLine`
    - `ArchiveEntryExtractor.cs`：`ParseMvhdBox`/`ParseTkhdBox` MP4 元数据解析失败的空 catch → `CoreLog.Info`
  - **新增测试文件 4 个，共 69 个测试**：
    - `FileConflictHelperTests.cs`（18 测试）：`GetSafePath` Zip Slip 防护 8 项 + `SanitizeEntryPath` 路径净化 9 项 + `ResolvePath` 冲突策略 1 项
    - `PathHelperTests.cs`（7 测试）：`GetUniquePath` 路径唯一性生成、双扩展名 `.tar.gz` 处理、999 溢出回退
    - `ArchivePathTests.cs`（21 测试）：`Normalize`/`TrimEndSeparator`/`GetFileName`/`GetDirectoryName`/`GetFileNameWithoutExtension` 共 5 个路径工具方法
    - `LogRedactorTests.cs`（23 测试）：`RedactPaths` 四种脱敏模式（Off/FilenameOnly/ExtensionOnly/Full）+ `ParseMode` 解析 + `Reset` 状态清理 + 混合内容/多次调用 ID 一致性
  - 总测试数从 301 → 370，全部通过
  - **PathHelper.GetUniquePath 999 溢出警告**：当所有 999 个候选名均被占用时，添加 `Debug.WriteLine` 警告日志（此前静默返回原路径将覆盖文件）

**2026-09-09** — 消除全部 39 项预存构建警告（AVLN5001/CS8602/CS8604/CS8620/CS8767/CS8826/CS0649/CS4014），dotnet build 达到 0 warnings 0 errors
  - **AVLN5001（15 项）**：Avalonia 12 废弃 API 迁移
    - UiTestWindow.axaml：`Watermark=` → `PlaceholderText=` ×5（含修复 replaceAll 误伤 `UseFloatingWatermark` → `UseFloatingPlaceholder`）
    - CollectingWindow.axaml：`SystemDecorations="None"` → `WindowDecorations="None"`
    - PreviewPanel.axaml：`FontFamily` 绑定错误（使用 `{Binding}` 而非 `{x:Static}` 传递 `FontFamily` 对象，改为直接绑定 ViewModel 属性）
    - CustomFilePickerDialog.axaml：`Background` → `BackgroundSaver`（Button 与 ComboBox 共用 `ButtonBackground` 导致逻辑 key 冲突）
    - MainWindow.axaml：`TreeView:Experimental Avalonia` → `TreeView`（`ExperimentalTabStripView` 和 `ExperimentalComboBox` 均已毕业）
  - **CS8602（5 项）**：可空引用解引用修复
    - MainWindow.axaml.cs：移除 trace interpolation 中冗余的 `, vm.IsNull={vm == null}`
    - SettingsWindowViewModel.cs：`_settings.CustomAssocExtensions` 添加 null 合并赋值（`??= new()`）
    - OverlayController.cs：添加 `hasPreview` 守卫（`if (hasPreview && preview != null)`）
    - SevenZipEngine.cs：字典声明 `Dictionary<int, string>` → `Dictionary<int, string?>`
  - **CS8604（12 项）**：可能空引用参数修复
    - MainWindowViewModel.cs：引擎空值守卫（`if (engine == null) return`）+ 密码空值守卫（`if (password != null)`）
    - SettingsWindowViewModel.cs：`ownerWindow` 空值守卫 + `App.DebugLog`
    - FileFilterEditor.axaml.cs：输入空值守卫（`Text ?? ""`）
    - CompressSettingsWindow.axaml.cs：`SelectedItems?.Cast<>()` 空值守卫
    - CompressFlow.cs：`owner` 空值守卫（CLI 边缘情况返回默认中止）
    - PreviewViewModel.cs：lambda 内 `ShowPasswordDialog`/`CurrentPreviewFilePath` 空值守卫
    - MarkdownPreviewBuilder.cs：`InlineCollection` null 合并初始化（`??= new()`）
  - **CS8620（2 项）**：类型可空性差异修复
    - MainWindowViewModel.cs：`DeleteFiles` 方法中 `deleteEntryPath` 局部变量显式类型声明，消除 `string?[]` → `string[]` 推断差异
  - **CS8767（8 项）**：IValueConverter 参数/返回值可空性修复
    - PreviewPanel.axaml.cs：两个 Converter 的 `Convert`/`ConvertBack` 签名统一为 `object?` 参数 + `object?` 返回值
  - **CS8826（1 项）**：参数可空性修复
    - MainWindowViewModel.cs：`OnFilterSizeUnitChanged(string?)` → `(string)`
  - **CS0649（2 项）**：字段未赋值警告修复
    - CustomFilePickerDialog.axaml.cs：`FileTypeSelector.SelectedIndex` 程序化赋值添加 `_isSyncingFileType` 重入守卫
  - **CS4014（2 项）**：async void → async Task 修复
    - SettingsWindowViewModel.cs：`InstallSelectedAssoc`/`UninstallAllAssoc` 签名改为 `async Task`，await `AppMessageBox.Show()`
  - 验证：`dotnet build --no-incremental` 0 warnings 0 errors，`dotnet test` 301/301 通过
  - **背景**：滚轮式 DatePicker 不好用，替换为文本框+弹出日历的 CalendarDatePicker（可在文本框直接键入或点日历选择）
  - **变更**（7 文件）：
    - `Views/MainWindow.axaml`：过滤栏起止日期 2 个替换，`SelectedDate` 直接绑 `DateTime?`（`CalendarDatePicker.SelectedDate` 为 `DateTime?`），移除 `DateTimeToOffsetConverter` converter 绑定与资源声明，宽度 105→110
    - `Controls/FileFilterEditor.axaml` + `.axaml.cs`：起止日期 2 个替换，`SelectedDate?.DateTime` 简化为 `SelectedDate`，删除 `new DateTimeOffset(...)` 包装，事件签名 `DatePickerSelectedValueChangedEventArgs` → `SelectionChangedEventArgs`
    - `App.axaml`：样式选择器合并为 `DatePicker, CalendarDatePicker`，复用主题三色
    - `Views/UiTestWindow.axaml` + `ViewModels/UiTestViewModel.cs`：删除 DatePicker 演示行与死代码 `_pickedDate`
    - `Converters/DateTimeConverter.cs`：删除废弃的 `DateTimeToOffsetConverter` 类
  - `MainWindow.axaml.cs` 零改动（吸管回填 `DateTime` → `DateTime?` 隐式转换天然匹配）
  - 验证：`dotnet build` 0 错误（38 预存 warning），`dotnet test` 78/78 通过

**2026-09-07** — README.md 全面更新，反映 Avalonia 迁移后现状
  - 项目定位从"Windows"改为"跨平台框架就绪，当前以 Windows 为主"
  - 新增 v0.5.0 功能板块（拖拽交互、自定义文件选择器、结果预览面板、紧凑度与主题）
  - 删除 WebView2 Runtime 系统要求（v0.5.0 已移除）
  - 已知问题更新（删除过时条目，新增右键菜单 COM 依赖说明）
  - 依赖表版本号与 csproj 核对一致
  - 修复孤立 `</p>` HTML 标签 bug

**2026-09-07** — 跨平台移植实施计划（Phase: 调研→实施）
  - 原 `.omo/plans/cross-platform-port.md`（2026-06-11 可行性研究）重命名为 `cross-platform-port-research.md`
  - 新建 `.omo/plans/cross-platform-port.md` 实施计划：4 阶段（基础设施→引擎适配→UI 适配→打磨发布），含 Windows 代码平台依赖清单（95 P/Invoke、注册表、System.Drawing 分布）、策略决策点（7z 压缩/拖拽解压/右键菜单）、工作量估算（单平台 4-6 周，双平台 6-8 周）
  - `docs/PLAN.md` 跨平台条目从 `🔍调研` 升级为 `P2` 实施计划，Avalonia 预览机会分析标记完成

**2026-09-07** — 操作期对话框 Topmost 补齐（ErrorDialog + Elevation 系列）
  - **根因**：操作过程中弹出的对话框若未设 `Topmost="True"`，会被 `ProgressWindow`（`Topmost="True"`）遮挡无法点击。逐项审计 Avalonia 全部窗口类并按 WPF 版（98ca7d4 删除前）Topmost 设置对照，发现 4 个在迁移时丢失 `Topmost`：
    - `ErrorDialog`（压缩文件读取错误重试/跳过/中止，在 ProgressWindow 存活期弹出）
    - `ElevationDialog` / `ElevationFailedDialog` / `ElevationInfoDialog`（写保护目录提权确认/失败/信息，CI 解压运行期可能弹出，WPF 均为 `Topmost="True"`）
  - 其余窗口（PasswordDialog / MatchedPasswordDialog / AppMessageBox / 各设置窗口等）WPF 与 Avalonia 均非 Topmost——它们在操作开始前/后弹出（无置顶窗口存活），保持不动，且全部经 `ShowDialog(owner)` 从属 owner 天然置于其上方
  - **变更**：`Dialogs/{ErrorDialog, ElevationDialog, ElevationFailedDialog, ElevationInfoDialog}.axaml` 各添加 `Topmost="True"`（对照 WPF 版与 `CompressConflictDialog`/`ConflictDialog`）
  - 涉及文件：`src/MantisZip.UI.Avalonia/Dialogs/{ErrorDialog, ElevationDialog, ElevationFailedDialog, ElevationInfoDialog}.axaml`
  - 验证：`dotnet build` 0 错误（39 预存 warning）

**2026-09-06** — 修复 AboutWindowTests 指向已废弃的 WPF 本地化路径
  - **根因**：`AboutWindowTests` 硬编码路径 `src\MantisZip.UI\Resources\strings.{zh,en}.json`（WPF 项目），迁移后源文件不存在；Avalonia 本地化位于 `src\MantisZip.UI.Avalonia\Localization\strings.{zh-CN,en}.json`
  - **变更**：
    - 修正 `ZhJsonPath`/`EnJsonPath` 指向 Avalonia `Localization/` 目录
    - `ExpectedAboutKeys` 中 WPF 时代的 `About_Author_*` 键改为 Avalonia 的 `About_Label_*`
    - 移除引用不存在的 `Main_About_Text`/`Main_About_Title` 向后兼容测试，改为 `About_Title`/`About_Description` 存在性测试
  - 验证：`dotnet test --filter AboutWindowTests` 13/13 通过

**2026-09-05** — 修复「保存到密码库」不生效
  - **根因**：
    1. `PreviewViewModel.EnterPasswordCommandExecuted`（预览面板「输入密码」按钮）：用户在密码对话框勾选「保存到密码库」后，`SavePermanently`/`Patterns`/`Description` 字段被完全忽略——密码仅缓存到会话内存（`SessionPasswordCache`），从未调用 `TrySavePassword` 写入密码库
    2. `PasswordService.TrySavePassword` 的 `catch` 块为裸 `catch`（无异常变量、无日志），静默吞掉所有异常（磁盘满、权限不足、AES-GCM 加密失败等），调用方亦不检查返回值
  - **变更**：
    - `PreviewViewModel.cs`：新增 `PasswordService` 属性（由 MainWindowViewModel 注入）；`EnterPasswordCommandExecuted` 在 `SavePermanently=true` 时调用 `TrySavePassword` 持久化
    - `MainWindowViewModel.cs`：新增 `public PasswordService PasswordService` 属性（暴露私有 `_passwordService` 给预览面板使用）
    - `MainWindow.axaml.cs`：在 `ShowPasswordDialog`/`PasswordEntered` 旁边新增 `vm.Preview.PasswordService = vm.PasswordService` 接线
    - `PasswordService.cs`：`TrySavePassword` 的裸 `catch` 改为 `catch (Exception ex)` + `Debug.WriteLine` 日志，成功/失败路径均输出诊断信息
  - **验证**：`dotnet build` 0 错误（39 预存 warning），`dotnet test` 301/301 通过

**2026-09-04** — 纯图标按钮补齐 ToolTip + 全局显示延迟 100ms
  - **背景**：UI 功能补齐 27/29 中 2 项待 GUI 验证的其中之一——纯图标按钮（无文字标签、仅图标）此前多缺 ToolTip，用户悬停无提示。全量审计 33 个含按钮文件，定位 31 个缺失 ToolTip 的纯图标按钮
  - **变更**：
    - **31 个按钮补 ToolTip**（全走本地化，规则 13）：
      - `Views/MainWindow.axaml` 4（日期/大小的拾色器按钮，`Filter_PickDateFrom/To`、`Filter_PickSizeMin/Max`）
      - `Views/PreviewPanel.axaml` 15（缩放/字体/GIF 翻页播放/透明棋盘格/FlattenAlpha/PPTX·PDF 翻页，`Preview_Tooltip_*` 共 15 个 key）
      - `Views/SettingsWindow.axaml` 5（元数据上下移/文件关联删除/路径上下移，经 `$parent[Window].((vm:SettingsWindowViewModel)DataContext).*`）
      - `Dialogs/CustomFilePickerDialog.axaml` 1（系统浏览，`Picker_BrowseSystemTooltip`）
      - `Dialogs/PasswordManagerWindow.axaml` 1（编辑区👁，`PasswordManager_EditRevealTooltip`）
      - `Views/PasswordDialog.axaml` 1（👁，`Password_RevealTooltip`）
      - `Dialogs/MatchedPasswordDialog.axaml` 2（👁/复制，`PwdMatched_RevealTooltip`/`PwdMatched_CopyTooltip`）
      - `Dialogs/ProgressWindow.axaml` 2（👁/复制，`Progress_RevealTooltip`/`Progress_CopyTooltip`）
    - 绑定方式两类：对话框 code-behind 本地化属性 + `ToolTip.Tip`；MVVM 页走 `LocalizedStrings[Key]` 字典索引器（MainWindow/PreviewPanel/ProgressWindow）
    - **ViewModel/注册**：`MainWindowViewModel.UpdateLocalizedStrings` 登记 4 个 `Filter_Pick*`、`PreviewViewModel.UpdateLocalizedStrings` 登记 15 个 `Preview_Tooltip_*`、`SettingsWindowViewModel` 新增 5 个 tooltip 属性、`ProgressViewModel.LocalizedStrings` 新增 2 个 `Progress_*` key
    - **本地化**：`strings.zh-CN.json` + `strings.en.json` 成对新增 27 个 key（zh/en 完全同步，各 1150 个）
    - **全局延迟**：`App.axaml` 全局样式区新增 `<Style Selector="Control">` 设 `ToolTip.ShowDelay=100`，覆盖所有控件（含将来新增），取代框架默认 400ms
  - 涉及文件：`App.axaml`、`Views/MainWindow.axaml`、`Views/PreviewPanel.axaml`、`Views/SettingsWindow.axaml`、`Views/PasswordDialog.axaml(.cs)`、`Dialogs/{CustomFilePickerDialog,PasswordManagerWindow,MatchedPasswordDialog,ProgressWindow}.axaml(.cs)`、`ViewModels/{MainWindowViewModel,PreviewViewModel,SettingsWindowViewModel,ProgressViewModel}.cs`、`Localization/strings.{zh-CN,en}.json`
  - 验证：`dotnet build` Avalonia 0 错误；zh/en key 集合完全一致无缺失

**2026-09-04** — 安装包缺失 `Resources\Icons` 格式图标修复
  - **背景**：`src/MantisZip.UI.Avalonia/Resources/Icons/` 下的文件关联格式图标（`zip.ico`/`sevenz.ico`/`rar.ico`/`tar.ico`/`tgz.ico`/`gz.ico`/`iso.ico`）由 csproj（`MantisZip.UI.Avalonia.csproj` line 62-64 `<None Include="Resources\Icons\*.ico" CopyToOutputDirectory>`）复制到发布目录 `publish_output\Resources\Icons\`，但两个 Inno Setup 脚本的 `[Files]` 段只打包了 `MenuIcons` 与 `Cursors`，漏掉 `Icons` 目录——安装后 `ShellIntegration.GetIconPath` 按输出目录相对路径引用这些图标时缺失，文件关联图标退化为应用通用图标
  - **变更**：`installer.iss`（line 97）与 `installer-selfcontained.iss`（line 87）`[Files]` 段各新增 `Source: "...\Resources\Icons\*.ico"; DestDir: "{app}\Resources\Icons"`，并将注释从「(context menu icons...)」统一为「(file type icons, context menu icons...)」
  - 涉及文件：`installer.iss`、`installer-selfcontained.iss`
  - 验证：逐项对照 csproj 全部 `CopyToOutputDirectory` 资源条目与两个 iss 打包项（Localization/MenuIcons/Icons/Cursors/contributors 全部对齐）；`publish_output` 与 `publish_output_selfcontained` 均确认含 `Resources\Icons` 7 个 ico，无其他遗漏（`Portable.txt`/`Data\settings.json` 仅属便携包由 release.yml `New-PortableZip` 显式生成，安装包本就不含；`*.pdb` 按设计排除）

**2026-09-02** — 修复 ShellExt 复制目标 RID 路径 bug（阻断发布构建）
  - **背景**：.NET 10 升级（69d1f66）后 ShellExt 项目声明 `RuntimeIdentifiers=win-x64;win-x86`，UI publish 时 `--runtime win-x64` 传播给 ShellExt，使其构建输出落到 RID 子目录 `net10.0-windows10.0.17763.0\win-x64\`；但 UI 的 `CopyShellExtComhost` / `CopyShellExtComhostToPublish` 两个目标写死的 `_ShellExtDir` 指向无 RID 的父目录，导致 publish 报 `MSB3030`（找不到 comhost.dll / dll / runtimeconfig.json），阻断 release 流水线（CI 尚未在 .NET 10 构建上跑过，首个 tag 即暴露）
  - **变更**：`UI.Avalonia/MantisZip.UI.Avalonia.csproj` 两个复制目标——向 ShellExt 显式传 `RuntimeIdentifier=$(RuntimeIdentifier)`，并在 `$(RuntimeIdentifier)` 非空时把 `_ShellExtDir` 追加 `\$(RuntimeIdentifier)`；用同一路径约定的 `CopyShellExtComhostToPublish`（Publish）同步修正
  - 涉及文件：`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj`
  - 验证：framework-dependent + self-contained 两个 `dotnet publish` 均成功，发布目录含 ShellExt comhost/dll/runtimeconfig 与 x64/x86 7z.dll；ISCC 两个安装器 + 7z 两个便携包全部生成

**2026-09-01** — 压缩源文件读取错误（被占用）接线 ErrorResolver 弹窗（补迁移遗漏）
  - **背景**：压缩侧遇正被 Word/Excel 等编辑器以写权限独占锁定的文件时，`SharedReadStream` 治本层打不开，引擎 3 次重试后只能直接抛异常终止整个压缩。Core 的 `ArchiveOptions.ErrorResolver`（重试/跳过/中止）机制在 WPF 有接线（`App.CreateCompressOptions`→`ErrorDialog`），Avalonia 迁移时遗漏——`ErrorDialog`/`FileErrorAction`/`FileErrorInfo` 类早已写好却从未被任何流程调用（仅一个测试命令引用）
  - **变更**：
    - **Core**：`CompressRequest` 新增 `ErrorResolver`（`Func<FileErrorInfo, FileErrorAction>?`）属性，`CompressService.BuildOptions` 透传到 `ArchiveOptions.ErrorResolver`——主窗口/CLI/添加文件三条 `new CompressRequest` 路径统一受益
    - **Avalonia**：`Services/CompressFlow.cs` 新增 `CreateErrorResolver()`（对齐 WPF `App.CreateCompressOptions` 语义：封送回 UI 线程弹 `ErrorDialog` 阻塞等待选择 + ApplyToAll 记忆；Owner 取当前活跃窗口回退主窗口）；接线到 `CompressFlow.BuildRequest`、`AddFilesToArchiveAsync`（拖拽添加）、CLI `--compress-quick`/`--compress-separate`/`--compress-combined` 三条 CompressRequest 构造
  - 涉及文件：`Core/Services/CompressService.cs`、`UI.Avalonia/Services/CompressFlow.cs`、`UI.Avalonia/ViewModels/MainWindowViewModel.cs`、`UI.Avalonia/App.axaml.cs`
  - 验证：`dotnet build` Core 0 错误 0 警告、Avalonia 0 错误（36 个警告均为 pre-existing）；`dotnet test` Core 301 passed + Avalonia 78 passed 全部通过

**2026-08-31** — .NET 9 → .NET 10 升级
  - **背景**：.NET 9 (STS) 将于 2026-11-10 停止支持，.NET 10 (LTS) 支持至 2028-11-14；Avalonia 12 官方推荐 .NET 10
  - **变更**：
    - 全部 7 个项目 `TargetFramework` 更新：`net9.0` → `net10.0`、`net9.0-windows10.0.17763.0` → `net10.0-windows10.0.17763.0`
    - Avalonia UI 项目移除废弃的 `Avalonia.Diagnostics` 11.3.18 包（Avalonia 12 已弃用旧 F12 DevTools，代码中无 `AttachDevTools` 调用，仅为无用引用）
    - `System.Drawing.Common` 从 9.0.4 升级至 10.0.8（对齐其他 Microsoft.Data.Sqlite 等 10.x 包）
    - Avalonia UI 项目 ShellExt 复制路径中硬编码的 `net9.0-windows10.0.17763.0` 同步更新为 `net10.0-windows10.0.17763.0`
  - 涉及文件：全部 7 个 `.csproj` 文件
  - 验证：`dotnet build` 全部 4 个主项目 0 错误；`dotnet test` Avalonia 测试 78 passed + WPF 测试 301 passed，全部通过
  - 注意：构建时出现 Avalonia 12 废弃警告（`SystemDecorations`→`WindowDecorations`、`Watermark`→`PlaceholderText`），属 Avalonia 12 迁移后续清理项，非本次升级引入

**2026-08-31** — 卸载/更新时文件被占用删除失败修复
  - **背景**：Inno Setup 卸载 `comhost.dll` 时因 Explorer 持有 COM in-process 句柄而删除失败，Everything 等第三方进程也可能锁定 DLL
  - **C# 侧**（`ShellIntegration.Uninstall`）：清完 COM 注册表后调用新增的 `RestartExplorerForUnload()` — Kill 所有 Explorer 进程 → `WaitForExit(3000)` + `Thread.Sleep(500)` 等句柄释放 → `Process.Start("explorer.exe")` 重启桌面；整个过程 try-catch 兜底，失败不影响卸载
  - **Installer 侧**：两个 `.iss` 文件（`installer.iss` + `installer-selfcontained.iss`）添加 `CloseApplications=yes`，启用 Windows Restart Manager 检测所有占用进程（Explorer / Everything / 杀软等），卸载/更新/安装三个阶段均生效——弹出对话框列出锁定进程让用户确认关闭
  - 涉及文件：`Services/ShellIntegration.Menu.cs`、`installer.iss`、`installer-selfcontained.iss`
  - 验证：`dotnet build` 0 错误

**2026-08-25** — 文件筛选栏交互重构（开关迁主工具栏 + 收起停用 + 清除全部 + 单位切换修复）
  - **开关搬家**：筛选栏 ToggleButton 从文件列表小工具栏移至主工具栏「测试」之后，与其他主工具栏按钮同款外观（22×22 `IconSearch` PathIcon + 「筛选」文字标签，选中态走全局样式）；小工具栏旧的小放大镜按钮删除
  - **收起即停用**（用户语义，与 WPF 清空式为有意的偏离）：`IsFilterBarVisible` 兼作筛选总开关——收起时 `GetFilteredSource()` 直接返回未过滤的 `_allRawItems`、`FilterStats` 计数隐藏，但全部条件保留在输入框中，重新展开立即按原条件恢复过滤；`OnIsFilterBarVisibleChanged → ApplyFilter()` 接线保证切换瞬间列表即时刷新
  - **清除全部按钮**：筛选栏大小区之后新增分隔线 + ✕ 按钮（24×24 矢量 `IconDismiss`，尺寸对齐 WPF `ClearFiltersBtn`），`ClearFiltersCommand` 清空搜索词/排除词/日期起止/大小上下限并把单位复位默认 KB、匹配模式复位子串——各属性 `OnXxxChanged` 自动链式触发恢复全量；新增 `Filter_ClearAll` 双语 key 并登记 keys 数组
  - **修复大小单位下拉无效**：`FilterSizeUnit` 缺少 `OnFilterSizeUnitChanged → ApplyFilter()` 接线（WPF `SizeMinUnit/SizeMaxUnit SelectionChanged → RefreshFilter` 移植时遗漏），切换单位后乘数要等再动其它条件才生效；补一行修复
  - **死代码清理**：删除无任何绑定的 `ToggleFilterBarCommand`；`Menu_FilterBar` 死 key 从 zh/en 语言文件与 keys 数组移除
  - 涉及文件：`Views/MainWindow.axaml`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误；全局搜索确认 `Menu_FilterBar` / `ToggleFilterBar` 无残留引用

**2026-08-25** — 压缩/解压成功后自动记录目标目录到路径历史
  - **背景**：WPF↔Avalonia 全面对比审计（对话框清单 / AppSettings 属性 / CLI 参数三轴）发现三处真实缺口：
    - **7z.dll 引导缺失**：Core 的 `SevenZipDllResolveCallback` 挂钩仍在（`SevenZipEngine.cs:122` 会调用），但 Avalonia 从未注册回调；更严重的是启动时从未把设置里的 `SevenZipPath` 灌入引擎（WPF `InitializeApp` 有对应逻辑）——设置窗口「浏览」选好的路径实际**从未生效**
    - **CLI 缺 `--help`/`-h`/`--test`**，且未知参数静默打开主窗口（WPF 有告警日志）
    - `UseColorEmoji` 仅 WPF 存在：确认废弃（Avalonia 走 emoji→PathIcon 替代方案），仅修文档
  - **实现**：
    - `App.axaml.cs` 启动早期对齐 WPF `InitializeApp`：加载设置 `SevenZipPath` → `SevenZipEngine.SevenZipDllPath` + 注册 `ResolveSevenZipDllViaDialog` 回调。线程编排：引擎在后台线程锁内同步调用回调 → `Dispatcher.UIThread.Post` + TaskCompletionSource 阻塞等待结果；若恰在 UI 线程触发则跳过弹窗退回设置值防死锁。弹窗流程 = 原因说明（OKCancel）→ `CustomFilePickerDialog.ShowOpenFileAsync(*.dll)` → 存回设置
    - CLI 新增 `ShowCliHelpThenShutdown`（`AttachConsole` 有父控制台走控制台输出、否则 AppMessageBox）与 `ShowStartupTestThenShutdown`（版本+安装目录自检）；default 分支补未知参数 DebugLog
    - 本地化：strings.zh-CN/en 头部各加 6 key（`SevenZipDll_Missing*` / `App_StartupTest*` / `App_CliHelp*`）；帮助文本修正 WPF 版错误（WPF 写了 `--open, -o` 但代码并无 `-o` 别名）
  - 涉及文件：`App.axaml.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`、AGENTS.md（UseColorEmoji 标注 WPF 专属废弃 + CLI 表格补两行）
  - 验证：`dotnet build` 0 错误（新增代码无警告）；双语言 JSON node 解析通过且 key 数完全一致（1119=1119）

**2026-08-25** — 压缩/解压成功后自动记录目标目录到路径历史
  - **背景**：路径历史（`PathHistoryManager`，持久化 `%LOCALAPPDATA%\MantisZip\path-history.json`，上限 50 条大小写不敏感去重）此前只由选择器交互写入——地址栏 Enter、📁 浏览按钮、CustomFilePickerDialog 导航（含构造即 Record 初始目录，取消也留痕）、QuickPathControl 条目点击。最常见场景「压缩/解压设置窗口手输路径 → 直接点确认」反而不入史，历史语义是「做过显式导航动作」而非「实际用过的目录」
  - **实现**（8 个成功点）：压缩侧新增 `CompressFlow.RecordOutputHistory(request)` 共享辅助——取 `AvaloniaCompressService.GetOutputPaths` 各输出文件的父目录去重后逐条 `Record`（Manual/Combined = 输出文件所在目录；Separate = 各源条目所在目录），自身 try-catch 仅记日志绝不影响压缩结果；主窗口 `ExecuteCompressFromSettings` completed 分支 + CLI `CompressWithProgress` 成功尾部接线（覆盖 `--compress` 对话框确认 / `--compress-quick` / `-separate` / `-combined` 全部 CLI 压缩模式）。解压侧：`ExtractFlow.ExtractAsync` 末尾（取消/异常向上抛时不执行）、`RunSelectedItemsExtractionAsync` 成功分支（拖拽解压 + 右键解压选中项共用入口）、主窗口 `ExtractArchiveHere`/`ExtractArchiveToName` completed 分支、CLI `RunCliExtractWithProgressAsync` 与 `RunCliDirectExtractBatchAsync` 逐项成功后（`--extract-here` / `--extract-to-name` / `--extract-smart` 单文件与多文件直解）
  - **语义约定**：只在操作成功后记录——用户取消、引擎抛异常零痕迹；CLI 部分条目失败但输出已落盘仍记录；重复路径由既有去重逻辑置顶刷新时间戳
  - 涉及文件：`Services/CompressFlow.cs`、`Services/ExtractFlow.cs`、`ViewModels/MainWindowViewModel.cs`、`App.axaml.cs`
  - 验证：`dotnet build` 0 错误（36 个警告均为改动前已存在）

**2026-08-24** — 进程退出诊断器：窗口生命周期与僵尸状态取证（lifecycle.log）
  - **背景**：用户反馈「点击关闭后界面消失但后台仍残留进程」，右键菜单操作后高发、间歇性出现。静态审计覆盖全部 `OnExplicitShutdown` 流程的显式 `Shutdown()` 配对、ProgressWindow X 取消链路、IPC 双实例与覆层后台线程均未发现确定性泄漏；11 个端到端自动化场景（CLI 全参数 × 正常启动/中途取消/对话框关闭/UIA 点击确认）全部干净退出——黑盒无法复现，转入现场取证路线
  - **实现**（纯观察、零行为变更）：新增 `LifetimeDiagnostics` 诊断器，DispatcherTimer 每 2s 做窗口列表差分（含不可见窗口，如拖拽覆层/提权 tempOwner）；订阅 `ShutdownRequested` 记录每次显式退出请求；僵尸状态检测——「无任何可见窗口 且 （OnExplicitShutdown 或 主窗口已关）」持续 ≥6s 时写入完整窗口转储并每 ~16s 重申；记录 UI 线程 / AppDomain / 未观察任务异常（不改 Handled/Observed）。日志无条件写入 `%LOCALAPPDATA%\MantisZip\lifecycle.log`（LogRedactor 脱敏 + 5MB 轮转），不受 EnableDebugLogging 门控
  - **ConflictDialog 取证**：构造器打开日志（文件名+大小对比）、七个按钮出口逐一留痕、非按钮关闭（Alt+F4/程序化 Close）附调用栈——验证期间已捕获真实输入指纹（ptrOver/focused）与非按钮关闭栈
  - 涉及文件：`Services/LifetimeDiagnostics.cs`（新增）、`App.axaml.cs`（desktop 分支一行接线）、`Dialogs/ConflictDialog.axaml.cs`
  - 验证：`dotnet build` 0 错误；正常启动→关闭、CLI 解压冒烟均干净退出且 lifecycle.log 完整留痕（app start/WINDOW OPEN-CLOSE/ShutdownRequested）
  - 配套文档：[zombie-process-troubleshooting.md](zombie-process-troubleshooting.md)（复发排查三步操作）

**2026-08-24** — 手动测试清单按 Avalonia 现状全面重写
  - **背景**：`manual-test-checklist.md` 为 WPF 时代产物——HTML/Markdown/PDF/SVG 仍描述 WebView2 渲染、「加密 7z 单项预览不支持」（现已全面支持）、指向 WPF exe 与 net9.0-windows 路径，且缺失大量新功能项、章节编号错乱、历史 ✅ 未清零
  - **重写要点**：以 v0.5.0 Avalonia 版为准重建 14 章——预览系统改原生渲染描述并补齐魔数检测（含扩展名误导用例）/ICO 画廊 FlattenAlpha/动画 WebP/字体连字检测/CSV 表格/可配置元数据面板（字段位置·显隐·持久化）；交互补齐拖拽直接解压全链路（四态覆层+四态光标+Esc 取消）、拖入添加覆层、收藏夹地址栏、目录树自动展开；解压补结果预览树/密码库徽标与手动解锁/提权流程/📌 图钉/删除原包选项；压缩补 7z 高级选项面板/ZIP 编码与加密方式/自定义分卷；新增「文件关联与打开分发」章（per-format 关联、自定义扩展名、DoubleClickAction 分发）；CLI 补 `--open-dispatch`、移除已不存在的 `--test`、新增「流程结束无残留进程」检查项（交叉引用 zombie-process-troubleshooting.md）；章节编号重排、标注约定扩充 `[drag-on]` `[assoc]` `[pwd-lib]` `[debug]`、历史 ✅ 清零作为全新回归基线
  - 涉及文件：`docs/manual-test-checklist.md`（重写）、`docs/zombie-process-troubleshooting.md`（新增）

**2026-08-23** — 文件关联图标修复：格式图标资源补齐 + ProgId 自愈刷新
  - **背景**：Avalonia 版安装文件关联后，Explorer 显示的是应用通用图标而非 zip/7z/rar 各自的专属图标。注册表写入逻辑（per-format ProgId + DefaultIcon + OpenWithProgids）与 WPF 逐行一致，差异在资源侧——WPF 的 `Resources\Icons\` 有 7 个格式 .ico 且 csproj 有输出复制规则；Avalonia 两边都缺（Icons 目录只有 .gitkeep 与 AppIcons.axaml），`GetIconPath()` 的 `File.Exists` 恒 false，全部退化为 `"exePath",0` 兜底
  - **修复一（资源补齐）**：从 WPF 复制 zip/sevenz/rar/tar/tgz/gz/iso 共 7 个 .ico 到 Avalonia `Resources\Icons\`；csproj 照 MenuIcons 同款模式补 `<None Include="Resources\Icons\*.ico">` 输出复制规则（精确 *.ico 不带出 .gitkeep/AppIcons.axaml）
  - **修复二（自愈刷新，与 WPF 有意的增强偏离）**：原 `EnsureProgIdRegistered` 对已存在的 ProgId 直接早退，导致已装机器的 `DefaultIcon`/`shell\open\command` 永不更新——重构为友好名称与动词标签仍仅首次创建写入，打开命令与图标**每次安装强制刷新**：旧安装的 exe 兜底图标重装一次关联即自愈；便携版换目录后 command 指向旧路径失效的问题同步受益
  - 涉及文件：`Resources/Icons/*.ico` ×7（新增）、`MantisZip.UI.Avalonia.csproj`、`Services/ShellIntegration.Assoc.cs`
  - 验证：`dotnet build` 0 错误；构建输出目录确认含全部 7 个 .ico；lsp 无诊断

**2026-08-23** — 预览加密条目改为明确提示需要密码
  - **背景**：取消密码进入浏览模式后点击加密文件，预览流程仍照常发起条目提取——魔数检测异常被吞掉后走扩展名分类，`ExtractToTempAsync` 抛出库级密码异常落到外层 catch，显示「预览失败: <SharpCompress/SharpSevenZip 原始消息>」，用户无法理解；WPF 版信息栏有「🔒 已加密」标记语义更清晰
  - **修复**：`ShowPreviewAsync` 入口处拦截——`entry.IsEncrypted && _currentPassword == null` 时跳过魔数检测与提取，直接 `ShowUnsupported(Preview_EntryNeedsPassword)`（"🔒 此文件已加密，请先输入密码再预览"）+ 状态栏"已加密"；按条目判断，混合压缩包中未加密文件照常预览
  - **顺带修复**：`ArchiveItemModel` 此前未携带 `IsEncrypted`（`FromCore` 漏拷、`ToCoreItem` 写死 false），补全字段透传
  - 涉及文件：`Models/ArchiveItemModel.cs`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误；lsp 无诊断

**2026-08-23** — 工具栏「密码」按钮三态化 + 可列出加密包取消密码后仍可浏览（全面对齐 WPF）
  - **背景一（按钮功能接错）**：Avalonia 工具栏密码按钮绑的是 `OpenPasswordManagerCommand`，与菜单「密码管理器」完全重复；WPF 的 `EnterPasswordBtn` 是针对当前压缩包的三态状态按钮
  - **背景二（打开流程偏差）**：`ArchiveService.LoadArchiveAsync` 在条目列出成功但含加密条目时人为转成 `PasswordRequired`，VM 对话框循环中用户取消即整体不打开；WPF 仅在 `ListEntriesAsync` 本身抛密码异常（7z 加密文件名）时才强制要密码，可列出的加密包（ZIP/RAR/EncryptHeaders=false 7z）取消密码后照常打开仅浏览
  - **按钮三态**（复刻 WPF `UpdateEnterPasswordBtnState`）：无包/无加密→禁用钥匙图标；已加密未匹配→红 `IconLockClosed`；已匹配→绿 `IconLockOpen` + 绿底高亮（新增 `ThemeStatusSuccessBgBrush` 资源，Light/Dark 成对）；tooltip 三态文案。点击：已匹配→`MatchedPasswordDialog` 查看/复制（会话级记录描述与规则，自动匹配场景回查密码库补齐）；未匹配→`PasswordDialog` 输入 → `QuickVerifyPassword` → 存入 `_currentPassword` + 会话缓存，可选保存到密码库。语言切换、开关包、加载完成后均刷新状态（`CurrentArchivePath` 在密码流程后才赋值，赋值点补一次刷新）
  - **打开流程重构**（对齐 WPF `ResolvePasswordAsync` 语义）：统一两场景——A. 条目无法列出→试密码库→对话框循环→取消不打开；B. 可列出但含加密条目→会话缓存有效直接视为已匹配（现状保留），否则静默试密码库→弹对话框循环验证，**取消则仅浏览打开**（底部"已加密"+ 工具栏红锁，可随时补输密码）；错密码提示后重试
  - 清理废弃 key：`Tooltip_Password`（zh/en + VM keys 数组），新增按钮三态 tooltip 与 `Preview_EntryNeedsPassword` 共 4 组双语 key
  - 涉及文件：`Themes/ThemeLight.axaml`、`Themes/ThemeDark.axaml`、`Views/MainWindow.axaml(.cs)`、`ViewModels/MainWindowViewModel.cs`、`Services/ArchiveService.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误（应用实例锁定 DLL，改用独立输出目录验证）；lsp 无诊断

**2026-08-23** — 解压设置窗口多压缩包损坏提示 + 合并预览树
  - **背景**：CLI `--extract` 多选压缩包弹出的 ExtractSettingsWindow，源列表为纯字符串无任何校验；预览树只绑定第一个包，且首包 ListEntriesAsync 失败被静默吞掉（仅 DebugLog）——损坏包在配置阶段零提示，直到解压阶段才在进度窗标红。顺带发现潜伏 bug：`ExtractSettingsViewModel.FilteredEntryKeys` 从未被赋值（恒 null），CLI 批量解压的文件过滤一直静默失效。
  - **修复**：
    - **逐包后台校验**：Loaded 后对全部源包并发跑 ListEntriesAsync（只读头部索引、SemaphoreSlim 限流 3、窗口关闭经 CTS 取消），行内徽标 ⏳→✅/🔒/⚠️ 实时回写；密码类异常归类「需密码」而非「损坏」（加密文件名的 7z 无密码列不出条目属正常现象），启发式抽取为 `ArchiveService.IsPasswordRelatedError` 公共方法与浏览加载共用
    - **预览树合并展示所有压缩包**：合并根=目标目录，健康包为归档节点（IsArchiveNode 归档图标+粗体）下挂条目子树，冲突高亮基于共享目标目录（Avalonia 版此窗口全部包解压到同一目录，语义正确）；损坏/需密码/未就绪为 emoji 占位节点（🔒/⚠️/⏳ + 原因副文本）；任一包校验完成即增量刷新（版本号守卫 + <250ms 防闪烁）；单包场景退化为原单树语义不多套层级
    - **ResultTreeView 三态能力**：新增 IsListingPending / LoadFailedTitle / LoadFailedDetail / LoadFailedNeedsPassword 四个 StyledProperty + 状态覆层，照既有 IsLoading/BuildProgress 模式
    - **FilteredEntryKeys 修复**：Extract 命令执行前基于首包条目计算回填（提取语义保持绑定首包，对齐 WPF「过滤仅对 i==0 生效」），CLI 批量解压过滤恢复生效
    - 多包场景列表下方提示「文件过滤仅对第一个压缩包生效」；点击列表行仅高亮不再切换树
    - **占位节点样式**（实测反馈）：与正常压缩包同款归档图标（IsArchiveNode）+ 状态色文字——损坏红（复用 ConflictRed）/ 加密蓝（NodeForegroundConverter 新增 Blue #2196F3 键），移除 emoji 前缀避免视觉重复；新增 `PreviewTreeNode.StatusForegroundKey` 并补进 ShallowClone（显示树为克隆体，漏拷会丢色）
    - **修复单加密包卡「正在读取」**：合并树就绪判断由「缓存为空」改为「全部仍在排队/校验中」——损坏/需密码的包永远不会入缓存，原条件恒真导致单加密包永远停在 ⏳；同族修复全坏包场景（现正确显示整列红色占位）
    - **密码库自动尝试**：校验阶段对加密包自动跑 `TryMatchPassword`（≤100 候选，ZIP 读首加密条目 1 字节 / 7z 提最小条目前 8KB 快速验证）。A 类（无法列条目）命中后用密码重列 → 🔓 完整子树；B 类（能列出但内容加密）命中转 🔓、未命中保持可浏览标 🔑。确定密码存入 `MatchedPasswords` 字典随窗口确认传出，CLI 批量解压循环优先复用（跳过重复扫描与弹窗）——库内有记录的包全程零弹窗
    - **手动解锁**：自动失败后的补救入口三个——选中锁定行的内联按钮「输入密码解锁…」/ 双击列表行 / 双击树占位节点（ResultTreeView 新增 NodeDoubleTapped 事件）；复用主流程 PasswordDialog 验证循环（错误弹提示继续输），可选保存到密码库（默认不勾，与主流程一致）；取消则解压阶段走现有 ResolveCliPassword 流程兜底
    - **矢量图标化 + 状态配色体系**：列表徽标/解锁按钮/树状态覆层的 emoji 全部换成 AppIcons 矢量图标（Timer/ArchiveClock/Checkmark/Key/LockOpen/LockClosed/Warning，零新增资源）；配色 损坏红/锁定红/未匹配蓝/解锁黄/正常绿（NodeForegroundConverter 新增 Blue/Green/Yellow 键）；`PreviewTreeNode` 新增 `IconKeyOverride` 图标覆盖键与 `StatusForegroundKey` 均补进 ShallowClone，合并树的压缩包节点与列表徽标同源驱动永不失同步
    - **骨架式增量预览**：树从首帧起全量展示骨架——所有压缩包以占位节点（未开始 IconTimer / 读取中）立即上屏，随校验与子树构建逐个「原位转正」，已显示部分零闪烁零重排；子树按包缓存复用（重建只处理增量），构建期间新请求不再作废当前工作而是标记 dirty 完成后补一轮；目标路径/过滤变化整体失效、手动解锁定点失效；多包增量子树构建阶段移除整树进度条覆层（占位节点即进度表达）；修复 DecorateSubTree 未回写 FullPath 导致子树缓存键全部互撞、所有包卡「正在读取」的问题；清理旧 VM 级 BuildExtractPreview/CoreAsync 死代码与版本号守卫
  - 涉及文件：`ViewModels/SourceArchiveItem.cs`（新增）、`Services/ArchiveService.cs`、`Services/ResultPreviewService.cs`、`Controls/ResultTreeView.axaml(.cs)`、`ViewModels/ExtractSettingsViewModel.cs`、`Dialogs/ExtractSettingsWindow.axaml(.cs)`、`App.axaml.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`、`tests/MantisZip.UI.Avalonia.Tests/SourceArchiveValidationTests.cs`（新增）
  - 验证：`dotnet build` 0 错误；Avalonia 测试 76 通过 / 0 失败 / 2 跳过（含新增分类器与行模型用例）；lsp 无诊断；双语 key 1101/1101 对齐

**2026-08-22** — 打开压缩包失败弹模态错误框 + 修复 Status_OpenArchiveFailed 重复 key
  - **背景**：Avalonia 版打开损坏压缩包时唯一反馈是底部状态栏一行字（`MainWindowViewModel.LoadArchiveAsync` 失败分支仅设 `StatusMessage`），而界面已被 `ClearArchiveInternal()` 清空，用户几乎无感知——WPF 版（`MainWindow.xaml.cs` catch 块）有模态 MessageBox，属迁移行为回退；且 `Status_OpenArchiveFailed` 在两个语言文件中各重复定义两次（:113 带 `{0}` 占位符、:828 无占位符），JSON 后者覆盖前者导致 `ArchiveService` 传入的异常详情被静默丢弃，用户连失败原因都看不到
  - **修复**：失败分支与外层 catch 各增加 `AppMessageBox.Show` 模态错误弹窗（❌ 图标 + `App_ErrorTitle` 标题 + 具体原因，状态栏文字保留），对齐 WPF 行为；外层 catch 补 `App.DebugLog`（原静默吞异常）；无参重复 key 改名为 `Status_OpenArchiveFailedGeneric`（zh/en 同步），带 `{0}` 的详细版保留原名供 `ArchiveService` 继续使用
  - 密码流程 / 用户取消不弹窗，不受影响；拖拽解压与 CLI `--open` 路径同样生效（共用 LoadArchiveAsync）
  - 涉及文件：`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误 0 警告（ShellExt.dll 被 Explorer 进程锁定，改用 bin\verify 输出目录验证）；lsp 无诊断；双语 JSON 合法且 key 集合一致（1097/1097）

**2026-08-21** — 文件菜单新增「打开压缩包所在目录」
  - 文件菜单中「关闭压缩包」前新增菜单项，点击后以 `explorer.exe /select` 打开资源管理器并选中当前压缩包文件
  - 仅当已打开压缩包时可用（`IsArchiveLoaded`）
  - 涉及文件：`Views/MainWindow.axaml`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误

**2026-08-21** — 合并重复菜单项「新建压缩包」与「压缩文件」
  - 编辑菜单中「新建压缩包」（NewArchive, Ctrl+N）和「压缩文件」（CompressSelected, Ctrl+C）功能完全一致（均打开压缩设置对话框，用户从文件系统选择文件），属 WPF 迁移遗留冗余
  - 删除「压缩文件」菜单项及工具栏已隐藏的「新建」按钮（`IsVisible="False"`），统一保留「新建压缩包」
  - 删除 `CompressSelected` 命令及方法，工具栏「压缩」按钮改绑 `NewArchiveCommand`
  - 清理废弃本地化 key：`Menu_Compress`、`Toolbar_New`、`Tooltip_New`、`Tooltip_Compress`，新增 `Tooltip_NewArchive`
  - 涉及文件：`Views/MainWindow.axaml`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
  - 验证：`dotnet build` 0 错误

**2026-08-21** — 文件列表列排序增强：三态切换 + 箭头显示 + 持久化 + 两处 bug 修复
  - **背景**：① 列头箭头从不显示——5 个可排序列头是 StackPanel（PathIcon+TextBlock），旧代码 `col.Header is string` 永不匹配，且 `e.Handled=true` 杀掉 Avalonia DataGrid 原生箭头（原生箭头依赖 DataConnection.SortDescriptions，手动排序时为空）；② 两态循环（升⇄降）无法回到未排序；③ 排序状态不持久化（WPF 版 window.json 有 SortColumnPath/SortDirection）；④ 列表重填（切目录/过滤/重新打开）后排序丢失；⑤ 压缩率列 `SortMemberPath="RatioSort"` 但 GetSortValue 只有 "CompressionRatio" 分支，实际按名称排序
  - **三态循环**：新列→升序；同列升→降；同列降→未排序（清空 `_lastSortMemberPath`，恢复压缩包原始顺序）
  - **ApplyCurrentSort 抽取**：`..` 导航行置顶（防御性保留）+ SeparateDirBaseline 开启时目录置顶分组（用 VM 缓存属性，避免 AppSettings.Load() 读盘）+ 已排序列按列值稳定排序；行为变化：SeparateDirBaseline 关闭时排序不再强制目录在前（对齐 WPF NavigationEntryFirstComparer 语义）
  - **重填后重排**：MainWindowViewModel 新增 `EntriesRefreshed` 事件（PopulateEntries 末尾触发），视图订阅后 ApplyCurrentSort + UpdateSortArrows
  - **持久化**：WindowStateManager Load/Save 增加 sortColumnPath/sortDirection 参数（0=无/1=升/2=降，与 WPF window.json 兼容），启动恢复 + 关闭保存
  - **箭头显示**：5 个列头 StackPanel 各加固定槽位 TextBlock（Width=12 防布局跳动），UpdateSortArrows/SetSortArrow 按 `_lastSortMemberPath` 显示 ▲/▼
  - **bug 修复**：GetSortValue 补 "RatioSort" 分支（映射 item.RatioSort，目录 -1）；图标列空 SortMemberPath 点击不再误触发名称排序
  - 涉及文件：`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`、`Models/WindowStateManager.cs`、`ViewModels/MainWindowViewModel.cs`
  - 验证：`dotnet build` 0 错误；Avalonia 测试 60 通过 / 2 跳过（既有）/ 0 失败

**2026-08-20** — AGENTS.md 同步 SmartOpenPathResolver + 3 个缺口立项
  - **AGENTS.md**：`Extract path resolution` 小节后新增 `Smart open path — SmartOpenPathResolver` 小节（100% 严格公共根语义、`ResolveSmartOpenPathAsync`、3 处接线、范围边界含 CLI 差异引用）
  - **缺口立项**（来自 diff-plan 待决策，均为非 diff 差异/既有缺口）：① `core-temp-root-injectable.md` — Core 层 6 处 `%TEMP%\MantisZip` 硬编码（ZipEngine×2、SevenZipEngine×2、ArchiveEntryExtractor、FontParser）便携模式可注入 `TempPaths.TempRootOverride`（方案 A，对齐 `CoreLog.RedactOverride`）；② `clean-temp-on-startup-avalonia.md` — `CleanTempOnStartup` 设置无消费方（WPF `App.xaml.cs:141-152` 有），方案为启动早期清理；③ `cli-extract-open-folder.md` — WPF CLI `--extract-here`/`--extract-to-name` 单文件模式 `OpenFolderAfterExtract` 时智能打开文件夹，Avalonia CLI 只解压不打开，方案为 `RunExtractCliAsync` 复用 `SmartOpenPathResolver`
  - **PLAN.md**：P2 区域登记 3 个新计划条目（规则 1 同步），P0 diff-plan 条目已移入 PROGRESS.md 历史设计方案索引
  - 涉及文件：`AGENTS.md`、`.omo/plans/core-temp-root-injectable.md`（新增）、`.omo/plans/clean-temp-on-startup-avalonia.md`（新增）、`.omo/plans/cli-extract-open-folder.md`（新增）、`docs/PLAN.md`

**2026-08-20** — WPF 差异补齐 P1-7 智能打开路径 + P1-2 便携 Temp 重定向（avalonia-wpf-diff-plan 清零）
  - **P1-7 智能打开路径**（方案 A）：新建 `Services/SmartOpenPathResolver.cs`（`GetCommonRootDirectory` 100% 严格公共根 + `ResolveSmartOpenPathAsync`，移植自 WPF `App.Extract.cs:662-701`，失败兜底 dest）；3 处接线——`OpenExtractedFolderAsync`（选中条目解压，签名含 archivePath/password）、`DragDropService`（拖拽解压）、`ExtractArchive` 死代码修复（`vm.OpenFolderAfterExtract` 读出后从未使用 → 解压后按设置智能打开）；`ExtractArchiveHere`/`ExtractArchiveToName` 核对 WPF 应用内流程不开文件夹，无需补齐（WPF CLI 批处理会打开，已记录待决策）；新增 `SmartOpenPathResolverTests.cs` 7 用例全过
  - **P1-2 便携 Temp 重定向**：`AppSettings.GetTempDir()`（便携 → `DataDir/Temp`，普通 → `%TEMP%\MantisZip`，普通模式路径逐字节不变），替换 4 处 `Path.GetTempPath()` 硬编码（PreviewService.cs:347、SettingsWindowViewModel.cs:1570/1585、MainWindowViewModel.cs:395）
  - 涉及文件：`Services/SmartOpenPathResolver.cs`（新增）、`tests/MantisZip.UI.Avalonia.Tests/SmartOpenPathResolverTests.cs`（新增）、`Models/AppSettings.cs`、`Services/DragDropService.cs`、`Services/PreviewService.cs`、`ViewModels/SettingsWindowViewModel.cs`、`ViewModels/MainWindowViewModel.cs`
  - 验证：`dotnet build` 0 错误 + Avalonia 测试 67 通过 / 2 跳过 / 0 失败 + lsp 无诊断

**2026-08-20** — PPTX 预览修复：幻灯片顺序错位 + 标题/章节页文字丢失 + 分组坐标变换
  - **根因**：① `ShowPptx` 用 `OrderBy(e => e.FullName)` 字符串字典序排列幻灯片——`slide10~15` 排在 `slide2~9` 前面，第 2 页起全部错位（15 页 deck 中 14 页页码不对）；② `if (xfrm == null) continue` 直接跳过无 xfrm 的占位符形状——PowerPoint 的标题/章节页占位符通常把几何放在 slideLayout 而 slide 只存 ph 引用，导致每页标题全丢、封面空白、章节页整页空白；③ 分组形状（grpSp）子形状坐标是相对坐标，未换算会整体偏移（本测试文件恰好恒等变换未暴露）
  - **修复**（新增 `PptxParser` 静态类，`ViewModels/PreviewViewModel.cs`）：
    - 幻灯片顺序：解析 `presentation.xml` 的 `sldIdLst`（r:id）→ `ppt/_rels/presentation.xml.rels`（Type 以 `/slide` 结尾）得到权威播放顺序；解析失败回退 `slide(\d+).xml` 文件名数值排序
    - 占位符几何：读 `ppt/slides/_rels/{slide}.xml.rels` 找 slideLayout Target（`ResolveRelative` 处理 `../` 相对路径），解析布局内 `p:ph`（type + idx 匹配键）的 xfrm/off 作为借用位置；布局中也无则按 ph 类型给默认位置（title 靠上、body 下移）——只借几何，不渲染布局提示文字
    - 分组变换：`WalkShapes` 递归遍历 `spTree`/`grpSp`，累积 `parent = base + (grpOff - chOff × scale) × baseScale`、`scale = grpExt/chExt`（chExt 为 0 时 scale=1），子形状坐标换算到幻灯片坐标
  - **验证**：探针工程复刻新逻辑实测「实习汇报表20250517.pptx」——15 页顺序 slide1→slide15 正确（UI 第 10 页 = 取得成果、第 15 页 = 谢谢观看）；每页标题恢复渲染（实习汇报表 54pt 粗体等）；章节页 slide3/6/9/12/15 各显示「大标题 36pt + 正文 20pt」两项；分组内容坐标正确（slide4「1」等）；`dotnet build` 0 错误（37 既有警告）
  - 涉及文件：`ViewModels/PreviewViewModel.cs`

**2026-08-20** — XLSX 预览改为纯表格还原（用户调整需求）：不提取列标题，所有行原样展示
  - **背景**：先前修复实现"表头行智能检测"——跳过合并大标题行、提取首个 ≥2 非空单元格的行作为 DataGrid 列标题。用户改主意：不要提取列标题，单纯还原表格内容
  - **调整**：`ShowXlsx` 删除表头智能检测与跳过逻辑——列名统一 `Column{i+1}`，所有行（含合并大标题行）按列位置 `row.Cell(i+1).GetFormattedString()` 原样还原；保留定位式列数（`range.ColumnCount()` 防稀疏集合吞列）与 `MaxTablePreviewRows/Cols` 上限
  - **验证**：ClosedXML 0.105.0 实测「书香强警阅见初心活动KV需求表.xlsx」——6 列（Column1..Column6）+ 11 行全部显示（第 1 行合并大标题仅 A 列有值，第 2 行 主题|时长|文案|要求|… 作为数据行，F 列"所有视频及动图尺寸"不再丢失）；`dotnet build` 0 错误
  - 涉及文件：`ViewModels/PreviewViewModel.cs`

**2026-08-20** — 拖拽/右键「解压选中项」流程完全统一：`ExtractFlow.RunSelectedItemsExtractionAsync` 共享方法
  - **背景**：拖拽解压进度窗口文件列表显示异常——列表项全部停留在 ⏳ Pending、进度条 0%、文件计数卡在「1 / N」。根因：拖拽路径 `DragDropService.ExecuteAfterDropAsync` 从不调用 `SetCurrentBatchItem`/`UpdateBatchItemStatus`（`_currentBatchIndex` 恒为 -1，`ProgressViewModel.SetProgress` 列表项进度分支永不执行），且 `FileCountText` 整数除法 `(int)p.PercentComplete / 100 * _batchItems.Count` 恒为 0 被钳到 1
  - **统一设计**（按用户要求）：拖拽解压与右键「解压选中项到」仅在目标路径获取方式上不同（拖拽 = `DropTargetDetector` + 选择器回退；右键 = `CustomFilePickerDialog` 预览选择器），拿到目标路径后必须完全走同一流程
  - **共享方法**：`ExtractFlow.RunSelectedItemsExtractionAsync(archivePath, password, entries, destinationPath, currentFolder, preserveFullPath, conflictAction, conflictDialog, progressTitle)` 统一——创建进度窗口、批处理列表 = 压缩包一行（`InitBatchMode(new[] { archivePath })`，对齐右键语义；预留未来「压缩包列表 + 包内文件列表」双列表扩展点）、`SetCurrentBatchItem(0)` + 状态驱动（成功 `Completed` / 失败 `Failed`）、冲突 Ask 弹窗、取消处理、成功 `SetComplete` + `AutoCloseOrWaitAsync`（尊重 KeepOpenOnComplete 图钉）、失败统一弹窗（拖拽与右键均无确认环节，必须弹窗）；返回 `SelectedItemsExtractResult(Status, ErrorMessage)`，调用方各自设置状态栏消息
  - **DragDropService 改造**：删除内联 `ProgressWindow`/`InitBatchMode`/状态驱动代码（第 92–127 行），改为调用共享方法；目标路径检测/选择器回退/打开文件夹逻辑保留；失败弹窗交由共享方法统一，本文件仅设置状态栏消息（`Status_DragDone`/`Status_DragFailed`/`Status_DragCancelled`）
  - **MainWindowViewModel 改造**：`ExtractSelectedEntriesCoreAsync` 从 `RunWithProgress` 改为调用共享方法（不再依赖 `RunWithProgress`）；右键失败新增弹窗（与拖拽一致）+ 状态栏 `Main_Status_ExtractFailed`，取消设置 `Status_Cancelled`，成功沿用 `Status_ExtractComplete` + `OpenExtractedFolderAsync`
  - 涉及文件：`Services/ExtractFlow.cs`（共享方法 + `SelectedItemsExtractStatus` 枚举 + `SelectedItemsExtractResult` record）、`Services/DragDropService.cs`、`ViewModels/MainWindowViewModel.cs`
  - 本地化：全部复用现有 key（`Status_Extracting`/`Status_ExtractComplete`/`Main_Status_ExtractFailed`/`Status_Cancelled`/`Cli_StatusDone`/`Status_Drag*`），无新增
  - 验证：`dotnet build` 0 错误（无新增警告）+ 用户 GUI 实测通过

**2026-08-20** — 计划/进度/AGENTS 文档交叉核对同步
  - **PLAN.md 完成标记**：交叉核对 `.omo/plans/` 与实际代码，3 项已完成但 PLAN.md 未更新的计划补标 ✅——`drag-add-overlay`（08-19 拖拽添加，L24）、`font-preview-ligature`（07-05 连字开关，v0.4.4，L35）、`image-preview-capabilities`（08-18 图片能力注册表，L40）；`new-format-support`（L20）补核实说明（Core 侧 TAR/GZ 已就绪 + 文件关联已放开，UI 压缩格式下拉未放开）；`icon-dll`（L42）标注部分实现（图标已嵌 ShellExt.dll 托管资源，原生 .rc 资源 DLL 未做）；头部最后更新日期 → 2026-08-20
  - **PROGRESS.md 索引补齐**：历史设计方案索引新增 3 行——drag-add-overlay / image-preview-capabilities（v0.5.0）、font-preview-ligature（v0.4.4）
  - **AGENTS.md 过时描述修正**：PreviewType 枚举对齐实际代码（AnimatedImage + Docx/Xlsx/Pptx，Gif 标注废弃）；补动画图像/预览能力注册表条目；Icon system Three→11 个 .ico + 11 缓存字段；Drag-drop 章节新增「拖拽添加（drag-in to archive）」小节
  - **checkbox 同步**：`.omo/plans/image-preview-capabilities.md` 29 个任务 checkbox 全部勾选（功能已实施）

**2026-08-19** — 拖拽添加到压缩包：WPF `Window_Drop` 三分支完整移植 + 覆层视觉对齐拖拽解压
  - **三分支移植**：已打开压缩包 + 拖入单个压缩包 → 切换打开；已打开 + 拖入文件/文件夹 → 确认框（`Main_DragAddConfirm`，复用 `CompressConflict_Add` 标题）→ `AddFilesToArchiveAsync`；未打开 + 压缩包 → 打开；未打开 + 非压缩包 → `CompressSettingsWindow` 预填源文件
  - **文件夹支持**：`GetDroppedLocalPaths` 用 `raw is IStorageItem`（`IStorageFile`/`IStorageFolder` 统一，`TryGetLocalPath` 取路径），文件夹与文件同路添加
  - **公共方法抽取**：`MainWindowViewModel.AddFiles` 拆出 `AddFilesToArchiveAsync(IReadOnlyList<string>)`（返回 bool，复用密码/冲突处理/`entryBasePath=CurrentFolder`/RefreshArchive），工具栏与拖拽共用
  - **DragAddOverlay 覆层（视觉对齐 OverlayController）**：覆盖文件列表列（`ArchiveContentGrid` col 2）；状态色背景呼吸（`DispatcherTimer` 100ms + 正弦 `80+40·sin(tick·π/10)`，alpha 40-120 约 2s 周期，与拖拽解压完全同参，仅背景层 Opacity 呼吸、边框/文字不透明）+ 8px 同色不透明边框 + 白色粗体文字（FontSize 24）+ `DropShadowEffect` 阴影 + ✓（`#90E060`）/ ⚠（`#FFE020`）状态图标；绿 `#6BD46B`=可添加、红 `#F43643`=格式不支持（`DragEffects.None`）；显示时启动 timer、隐藏时停止
  - **Avalonia 12 兼容**：`TextShadow` 简写属性已移除（AVLN2000），改用 `TextBlock.Effect` + `DropShadowEffect`
  - 涉及文件：`.omo/plans/drag-add-overlay.md`（新增）、`docs/PLAN.md`、`ViewModels/MainWindowViewModel.cs`、`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`、`Localization/strings.*.json`
  - 验证：`dotnet build` 0 错误、Avalonia 测试 60/2 跳过、Core 测试 299/299 全部通过
**2026-08-19** — 添加到压缩包复用解压冲突处理：同一 `AppSettings.FileConflictAction` 策略 + ConflictDialog 弹窗（新标题 key `AddConflict_Title`「添加冲突」），覆盖/跳过/重命名/覆盖旧文件/覆盖小文件/Ask 全动作集
  - **接线**：`ConflictDialog` ctor 新增 `titleKey` 参数（默认 `"Conflict_Title"` 向后兼容解压场景）；`ExtractFlow.ShowConflictDialogAsync` 透传 `titleKey`；`MainWindowViewModel` 新增 `ShowAddFileConflictDialogAsync` 委托，`AddFiles` 改用 `SelectedItemsExtractService.CreateExtractOptions(AppSettings.FileConflictAction, 委托)`（Ask 弹窗 + ApplyToAll 记忆复用）；`MainWindow.axaml.cs` 以 `"AddConflict_Title"` 接线
  - 涉及文件：`Dialogs/ConflictDialog.axaml.cs`、`Services/ExtractFlow.cs`、`Services/SelectedItemsExtractService.cs`（仅复用）、`ViewModels/MainWindowViewModel.cs`、`Views/MainWindow.axaml.cs`、`Localization/strings.*.json`
  - 验证：`dotnet build` 0 错误；Avalonia 测试 60/2 跳过全部通过
**2026-08-19** — 菜单项统一为 Icon 槽位标准写法 + 保存布局功能
  - **菜单项统一改写（方案 B）**：MainWindow.axaml 全部 72 个菜单项从 `Header 内 StackPanel + TextBlock` 旧模式改为 `MenuItem.Icon` 槽位 + `Header` 文本绑定标准写法——Fluent 主题 Icon 列 `SharedSizeGroup="MenuItemIcon"` + `Grid.IsSharedSizeScope` 自动共享列宽，文字天然对齐，删除所有手动对齐容器（含此前 SaveLayout 项的手动 20×20 容器）
  - **ToggleIconBox 16×16**：`FluentMenuItemIconTheme` 将 Icon 槽位内容限制在 16×16（Viewbox DownOnly），20×20 会被压缩变形，故全局样式改为 16×16（边框 1.5、圆角 3 不变），内部 PathIcon 12→10；主菜单 6 个 toggle 项 + 列标题右键动态菜单同步更新；AGENTS.md ToggleIconBox 规则更新（16×16、放 Icon 槽位，推翻原「不要放 Icon 槽位」）
  - **边界**：顶层菜单项（Menu_File/Edit/View/Tools/Help/Language/TestMenu）模板 `FluentTopLevelMenuItem` 无 Icon 槽位，保持 `Header` 文本绑定；TestMenu 顶层（带 IconEyedropper）保留 Header StackPanel（Debug 专用）
  - **动态菜单**：`ColumnHeaderContextMenu_Opening` 改为 `Icon = iconBox` + `Header` 字符串；删除无调用者的死代码 `GetSpacingXxs()`
  - **保存布局**：`Models/LayoutStateManager.cs`（新增）持久化目录树/文件列表列宽 + 预览面板四位置尺寸到独立 `layout.json`（仅手动写盘，关闭不自动写）；「查看」菜单新增「保存布局」项（`SaveLayoutCommand` + `IconSave`），启动 `ApplySavedLayout` 自动恢复；修复 XAML `LocalizedStrings[Key]` 绑定漏登记 `UpdateLocalizedStrings()` keys 数组导致菜单文字空白的 bug（构建不报错）
  - 涉及文件：`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`、`App.axaml`、`Models/LayoutStateManager.cs`（新增）、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.*.json`、`AGENTS.md`
  - 验证：`dotnet build` 0 错误（35 既有警告）
**2026-08-19** — Tab 标题图标化：统一 compactTab 附加属性渲染「图标 + 文字」，31 个 tab 全部迁移
  - **TabIcon 附加属性**：新增 `Controls/TabItemExtensions.cs`——`TabIcon`（Geometry 资源键，`RegisterAttached<TabItem, string?>` 以 `typeof(TabItemExtensions)` 声明 owner）；`TabItem.compactTab` 类样式增强 `HeaderTemplate`：PathIcon 绑定 `$parent[TabItem].(controls:TabItemExtensions.TabIcon)` 经 `GeometryResourceConverter` 取 Geometry、`StringNotEmptyConverter` 控制显隐（未设置时回退纯文字标题），TextBlock 绑定 `{Binding}` 渲染标题文本；`GeometryResourceConverter`/`StringNotEmptyConverter` 提升注册到 App 级全局资源
  - **新增 4 个图标**：`IconImage`（预览-图片）、`IconApps`（预览-可执行文件）、`IconPerson`（About-作者）、`IconMagnet`（预览-种子，自绘马蹄形磁铁），已同步注册到 `IconTestViewModel`（规则 8）
  - **31 个 tab 迁移**：SettingsWindow 外层 10 tab 删除手写 `Grid` Header 统一改用附加属性（压缩/解压/外观/预览/密码管理/语言/上下文菜单/文件关联/调试/高级）+ 内嵌 10 tab（压缩-通用/格式、预览-通用/图片/文本/字体/种子/可执行文件/表格/元数据面板）；CompressSettingsWindow 5 tab（常规/高级/密码/备注/文件过滤）；ExtractSettingsWindow 2 tab（常规/文件过滤）；AboutWindow 4 tab（关于/作者/依赖库/致谢）——后者的 code-behind `TabXxxHeader.Text` 手动赋值改为 `AboutTabHeader` 等属性绑定
  - 涉及文件：`Controls/TabItemExtensions.cs`（新增）、`App.axaml`、`Resources/Icons/AppIcons.axaml`、`ViewModels/IconTestViewModel.cs`、`Views/SettingsWindow.axaml`、`Dialogs/CompressSettingsWindow.axaml`、`Dialogs/ExtractSettingsWindow.axaml`、`Dialogs/AboutWindow.axaml`、`Dialogs/AboutWindow.axaml.cs`
  - 验证：`dotnet build` 0 错误（35 既有警告）
**2026-08-19** — v0.5.0 发布说明补写：RELEASE_NOTES 新功能章节 + 13 张发布截图
  - **RELEASE_NOTES.md v0.5.0 章节**：按用户确认的 20 项清单精简为 16 条中英成对条目，仅收录 WPF 版没有的新功能（框架迁移/移除 WebView2/自实现 GIF 解码器与字体引擎/Animated WebP/透明棋盘格/Office 内容预览/压缩包注释自动展示/紧凑度模式/全局字体/主题三态/结果预览面板/元数据面板可配置/自定义文件选择器/可排序路径优先级/拖拽直接解压/目录树自动展开）；每项均经 WPF 源码 grep 核实确为迁移新功能；用户手动删除次要条目（透明棋盘格截图、收集弹窗等）后由代理删除对应缺失图片引用行避免坏链
  - **发布截图**：`docs/images/version/v0.5.0/` 新增 13 张截图（主窗口/HTML/字体/Office 三件套/外观设置/结果预览/元数据面板/文件选择器/路径优先级/拖拽覆层/自动展开），经尺寸元数据核验与各自 UI 类型吻合，全部引用有效无坏链
  - 涉及文件：`RELEASE_NOTES.md`、`docs/images/version/v0.5.0/*.png`（13 张新增）
  - 验证：13 张图片引用全部指向存在文件；缺失图（AnimatedWebP/GifCheckerboard）引用行已删除保留文字条目
**2026-08-18** — 添加文件到压缩包时保留浏览目录前缀（entryBasePath），7z 改用 `CompressFileDictionary` 精确控制条目名
**2026-08-18** — 图片预览能力系统：透明/动画能力注册表 + GIF 透明 + Animated WebP 预览
  - **预览能力注册表**：新增 `PreviewCapabilities`（[Flags] `PreviewCapability`：Zoom/Transparency/FlattenAlpha/AnimationControls），按 PreviewType 声明能力，`HasZoomControls`/`HasTransparencyControls`/`HasFlattenAlphaControls`/`HasAnimationControls` 全部查表（对齐 MetadataRegistry 模式）；新增格式只注册能力即可获得工具栏控件
  - **GIF 透明支持**：`AnimatedImage` 注册 Transparency——工具栏 🏁 棋盘格出现（棋盘格矩形早已接好，此前仅按钮未暴露）；🎨 压平保持静态图专用（方案 A 决策：动画帧不做全帧压平）
  - **Animated WebP 预览**：`PreviewType.Gif` → `PreviewType.AnimatedImage`（GIF/WebP 动画共用）；`ShowImage` 内 SKCodec 检测 `FrameCount > 1` 分流到动画路径（解码复用 `GifDecoder` 的 SKCodec 通用帧 API，零解码改造，已源码级验证 Skia WebP 帧支持）；静态 WebP 保持 Image 预览
  - **本地化**：新增 `Preview_AnimatedImage`/`Preview_Header_AnimatedImage`，状态栏与标题按扩展名分流（.gif → GIF 文案，其余动画 → 动画文案）
  - 涉及文件：`Services/PreviewCapabilities.cs`（新增）、`Services/PreviewService.cs`、`ViewModels/PreviewViewModel.cs`、`ViewModels/MainWindowViewModel.cs`、`Views/PreviewPanel.axaml`、`Localization/strings.*.json`、`tests/MantisZip.UI.Avalonia.Tests/PreviewViewModelTests.cs`
  - 验证：`dotnet build` 0 错误 0 警告、Avalonia 测试全部通过（56 基线 + 4 新增）、lsp 无诊断
**2026-08-18** — 图片预览小图放大修复：SKCodec 尺寸门槛降采样 + 真实渲染后端回归测试
  - **修复 `DecodeToWidth` 无条件放大小图**：`ShowImage` 原用 `Bitmap.DecodeToWidth(fs, 1920)` 会把任意位图无条件缩放到目标宽度（200×150 的小图被放大成 1920×1440，且元数据面板显示错误尺寸）。改为先经 `SKCodec.Create` 读头部拿真实宽度——仅当宽 > 1920 时降采样，小图原生解码保持清晰度，与 WPF 版 `DecodePixelWidth` 门槛语义一致；codec 无法解析时回退原生解码路径
  - **顺带修复 debug log typo**：`w{ImageWidth}xh{ImageWidth}` → `h{ImageHeight}`
  - **测试基建升级**：`TestAppBuilder` 改用 `UseSkia()` + `UseHeadlessDrawing=false` 走真实 Skia 渲染后端（Headless stub 下 `LoadBitmap` 恒为 1×1、`Save` 为 no-op），使 `Bitmap` 解码返回真实像素尺寸
  - **新增 2 个回归测试**：小图（200×150）保持原生分辨率、大图（3000×2000）降采样到 1920 宽
  - 涉及文件：`ViewModels/PreviewViewModel.cs`、`tests/MantisZip.UI.Avalonia.Tests/PreviewViewModelTests.cs`、`tests/MantisZip.UI.Avalonia.Tests/TestAppBuilder.cs`
  - 验证：`dotnet build` 0 错误 0 警告、Avalonia 测试 56 通过 2 跳过 0 失败
**2026-08-17** — 本地化修复三连：JSON 非法转义崩溃、Metadata_Position key 大小写、Metadata_Key 字段名 i18n 补全
  - **SevenZipPath 占位符 JSON 非法转义崩溃修复**：新增的 `Settings_Advanced_SevenZipPathPlaceholder` 含原始路径 `C:\Program Files\7-Zip\7z.dll`（`\P`/`\7` 为非法 JSON 转义），启动即 `TypeInitializationException`。双文件（zh-CN/en）改为 `\\` 转义；`SettingsWindow.axaml` 的 TextBox `PlaceholderText` 由硬编码路径改为绑定 `SevenZipPathPlaceholder`（`SettingsWindowViewModel` 新增属性 + 刷新通知），顺带补上 `AppearanceAppFontFamilyText` 缺失的刷新通知
  - **Metadata_Position 下拉显示 key 原文修复**：JSON key 为 PascalCase（`Metadata_PositionInfoPanel` 等），代码却用 camelCase 原值拼接（`Metadata_PositioninfoPanel`），查不到 key 返原文。新增 `FieldEditItem.GetPositionDisplayName()`（首字母大写后查表），`PositionDisplay` 属性与 `PositionDisplayConverter` 统一走它
  - **Metadata_Key 字段名 i18n 补全（50 字段）**：`MetadataRenderEngine.GetFieldDisplayName` 拼接 `Metadata_Key_{fieldKey}` 查找，但 zh/en JSON 中该前缀 50 个字段 key 全部缺失 → 英文界面字段名 fallback 到 registry 硬编码中文。双文件补全 50 个 `Metadata_Key_*`（FileName/Title/Author/…）；`FieldEditItem.DisplayName` 改为 getter 内 i18n 优先（与渲染端逻辑一致），设置窗口字段列表随语言切换刷新
  - **元数据列宽微调**：设置窗口字段列表 Position 列宽 110→130、下拉宽度 100→120
  - 涉及文件：`Localization/strings.zh-CN.json`、`Localization/strings.en.json`、`ViewModels/MetadataPanelSettingsViewModel.cs`、`ViewModels/SettingsWindowViewModel.cs`、`Views/SettingsWindow.axaml(.cs)`
  - 验证：JSON 双文件解析合法且 key 集合对称（1086 = 1086）、`dotnet build` 0 错误
**2026-08-13** — 预览面板位置/显隐全面修复：四种布局移植 + 三入口统一 + 旧副本覆盖磁盘的架构 bug 修复
  - **「预览位置」四种布局实现（此前为死设置，WPF 迁移遗漏）**：`PreviewPosition`（1=底部/2=目录树下方/3=文件列表下方/4=右侧）现生效——单 Grid 附加属性切换（`ApplyPreviewPosition`，`PreviewPanel` 不搬移父容器，规避 WPF 双 Grid 搬移方案的状态残留 bug）；启动时 + 设置窗口保存后应用；各位置尺寸记忆（切换/隐藏时保存，恢复时还原）
  - **「显示预览面板」显隐生效 + 空间释放**：`ApplyPreviewLayout` 统一入口（启动/设置保存后）从磁盘重读 `ShowPreviewPanel` 并同步 `MainWindowViewModel.IsPreviewVisible`（菜单勾选一致）；面板隐藏时压缩预览行列 + 复位 RowSpan 让树/列表撑满；菜单切换（PropertyChanged 订阅）同步布局；隐藏前记录当前尺寸保证重新打开保留拖过的宽高
  - **修复旧内存副本整体保存覆盖用户设置（架构级）**：`MainWindowViewModel` 的 `_appSettings` 是启动时副本，`OnIsPreviewVisibleChanged` 等 6 处 `_appSettings.Save()` 会用过期值覆盖用户刚在设置窗口保存的 `PreviewPosition` 等（表现为关闭预览面板后位置被重置为右侧）；新增 `SaveSetting(Action<AppSettings>)` 磁盘合并写（Load→改单字段→Save），替换全部 6 处（ShowPreviewPanel/ShowProgressBars/SeparateDirBaseline/ShowPreviewInfoPanel/AutoExpandTreeToCurrent/Theme/Language）
  - **菜单新增「显示预览面板」项**：`TogglePreviewCommand` + ToggleIconBox/IconEye 指示（与信息面板项同样式），本地化 `Menu_ShowPreviewPanel`；与工具栏「预览」ToggleButton、设置窗口三入口行为一致
  - 涉及文件：`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`（新增 `ApplyPreviewPosition`/`ApplyPreviewLayout`/`SaveCurrentPreviewSize`）、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.*.json`
  - 验证：`dotnet build` 0 错误；已实际验证位置切换、显隐压缩/恢复
**2026-08-12** — 调试菜单新增 UI 控件测试窗口
  - **UiTestWindow**（`Views/` 新增）：6 页签控件陈列窗口，同功能变体并列展示——按钮与文本（按钮 6 变体/文本框 6 变体/进度条 4 变体含滑块联动）、选择与输入（DatePicker 5 变体/开关单选/下拉滑块 7 变体）、列表与数据（ListBox 选择模式 4 变体/目录树/DataGrid 含压缩比进度条列/ItemsControl）、菜单与导航（Menu/ContextMenu/Expander 四方向/三种 Split 按钮/嵌套 TabControl）、布局容器（Grid/StackPanel/DockPanel/WrapPanel/GridSplitter/ToolTip 四方向）、自定义控件（ResultTreeView/QuickPathPicker/FileFilterEditor/InfoPanel/DynamicFormatOptionsPanel）
  - **UiTestViewModel**（`ViewModels/` 新增）：模拟压缩包数据（文件条目/目录树/元数据面板），ResultTreeRoot 供 ResultTreeView 复用
  - **接线**：`MainWindow.axaml` 调试菜单新增「UI 控件测试」（IconGrid 图标 + `Main_UiTestTitle` key），`MainWindow.axaml.cs` switch 新增 `UiTestWindow` case
  - **排障记录（Avalonia 12 破坏性变更）**：① `SelectionMode.Extended` 已删除（11→12 中 `Toggle` 变为 0x02、新增 `AlwaysSelected=0x04`），改用 `Single/Multiple/Toggle/AlwaysSelected`；② `{DynamicResource}` 赋 `StackPanel.Padding` 触发 AVLN2000 编译错误（改 `Margin` 规避，项目惯例）；③ `Style x:Key` + `StaticResource` 引用同样触发 AVLN2000（改内联）；④ `x:DataType` 不能放 `DataGrid` 元素上（列绑定走运行时解析，模板内单独设置）
  - 涉及文件：`Views/UiTestWindow.axaml(.cs)`（新增）、`ViewModels/UiTestViewModel.cs`（新增）、`Views/MainWindow.axaml(.cs)`、`Localization/strings.*.json`
  - 验证：`dotnet build` 0 警告 0 错误
**2026-08-12** — 冲突对话框支持「暂停」按钮（对齐 WPF ConflictResolver 循环重入）
  - **解压/压缩冲突对话框「暂停」按钮可用**：`ExtractFlow.ShowConflictDialogAsync` 与 `CompressFlow.ShowConflictDialogAsync` 由一次性弹窗改造为 `while(true)` 循环重入——点击「暂停」收起冲突对话框 → 找到进度窗口 → UI 线程调用 `ProgressWindow.PauseFromConflict()` 进入暂停态 → 后台线程 `PauseEvent.Wait(ct)` 等待（不阻塞 UI）→ 用户点「继续」后重新弹窗处理同一个冲突。修复此前「暂停」被当作 Overwrite（解压静默覆盖）/ Cancel（压缩静默中止）的误判
  - **进度窗口定位**：Avalonia 无 WPF 的 `Application.Current.Windows` 全局窗口注册表，新增 `ProgressWindow.CurrentVisible` 静态入口（`OnOpened` 置位 / `OnClosed` 清除），等价替代 WPF 的 `Windows.OfType<ProgressWindow>().FirstOrDefault()` 查找；CLI 路径仍优先用 owner 直接转换
  - 涉及文件：`Dialogs/ProgressWindow.axaml.cs`、`Services/ExtractFlow.cs`、`Services/CompressFlow.cs`
  - 验证：`dotnet build` 0 错误 0 警告、Avalonia 测试 54 通过 2 跳过、lsp 无诊断
**2026-08-12** — 新增面包屑地址栏计划（PathBreadcrumb）
  - 新增 `.omo/plans/path-breadcrumb.md`（P2，预估 6-8h）：三处地址栏（主窗口虚拟路径 / QuickPathPicker / CustomFilePickerDialog）统一改造为资源管理器式面包屑导航——通用 `PathBreadcrumb` 控件（段点击直达 + 点末尾空白/Ctrl+L 进编辑态 + 段数阈值折叠 + 虚拟根段 📦 + 文本响应式补全 Provider），`NavigateRequested` 事件保持宿主导航单一事实来源，第一版不做分隔符同级目录下拉
  - **Momus 评审**：0 blocker；3 major 已修订（① 对话框保留「输入文件路径 Enter 直接确认选中」分支 ② 补全源改文本响应式 `Func<string?, IEnumerable<string>>` Provider ③ Ctrl+L 改为宿主窗口级接线 `EnterEditMode()`）+ 3 minor（折叠段行为统一忽略 / 补 `FilterMode` 属性 / 删除 3 个孤儿本地化 key）
  - `docs/PLAN.md` P2 区新增引用行并更新最后更新日期
**2026-08-12** — 预览设置全面修复：滑条联动、保存即生效、尺寸门槛补全、彩色 Emoji 移除
  - **三个预览滑条数值框拖动时实时更新**：`_maxTextPreviewBytes`/`_maxPreviewFileSize`/`_previewHeadSize` 补 `[NotifyPropertyChangedFor]`，计算显示属性（`MaxTextPreviewMBText`/`MaxPreviewFileSizeMBText`/`PreviewHeadSizeKBText`）随滑条联动（此前冻结不刷新）
  - **预览设置保存即生效（无需重启）**：`SettingsWindowViewModel.Save()` 同步 8 个 `PreviewService` 静态运行时配置（PreviewHeadSize/EnableFormatDetection/EnableImagePreview/EnableTextPreview/MaxPreviewFileSize/MaxTextPreviewBytes/MaxTablePreviewRows/MaxTablePreviewCols），与 `App.axaml.cs` 启动初始化同源；修复此前改设置必须重启才生效
  - **尺寸门槛补全（Avalonia 迁移丢失，对齐 WPF）**：`ShowPreviewAsync` 补 `MaxPreviewFileSize` 全局门槛（`MetadataOnlyExtensions` 只读头格式豁免）+ `MaxTextPreviewBytes`/`EnableTextPreview`（Text/Csv/Html/Markdown）+ `EnableImagePreview`（Image/Gif/Svg）；`PreviewService` 死代码 const（50MB/1MB）改为可同步静态；`ShowCsv` 硬编码 100 行列改为读 `MaxTablePreviewRows/Cols`。新增本地化 `Preview_TooLarge`/`Preview_TooLargeText`/`Preview_TextDisabled`/`Preview_ImageDisabled`
  - **预览面板显隐设置生效**：`ShowPreviewPanel` 从死设置变为读/写——主 VM 构造初始化 `IsPreviewVisible`、`OnIsPreviewVisibleChanged` 持久化、MainWindow 宿主 `IsVisible` 绑定
  - **移除彩色 Emoji 功能（Avalonia 已真图标化）**：删除 `UseColorEmoji`（AppSettings 字段 + 设置页复选框 + VM 属性 + 本地化 key）；密码区域 🔑/👁/🙈/📋 emoji 换 `IconKey`/`IconEye`/`IconEyeOff`/`IconCopy` PathIcon（新增 `BoolToIconConverter`）；新增文案去 emoji 前缀
  - **headSize 影响实证**：新增 `FileFormatDetectorHeadSizeTests`（15 用例）验证——绝大多数魔数在 2~12 字节内识别，headSize 仅影响 ZIP 子类型细分（DOCX/XLSX/PPTX）与 PE/文本启发式，1~64KB 范围属 IO 保护参数
  - 涉及文件：`ViewModels/SettingsWindowViewModel.cs`、`ViewModels/MainWindowViewModel.cs`、`ViewModels/PreviewViewModel.cs`、`ViewModels/ProgressViewModel.cs`、`Services/PreviewService.cs`、`Models/AppSettings.cs`、`Views/SettingsWindow.axaml`、`Views/MainWindow.axaml`、`Dialogs/ProgressWindow.axaml`、`Converters/BoolToIconConverter.cs`（新增）、`Localization/strings.*.json`、`tests/MantisZip.Tests/Utils/FileFormatDetectorHeadSizeTests.cs`（新增）
  - 验证：`dotnet build` 0 错误、Core 测试 268 通过、Avalonia 测试 54 通过 2 跳过、lsp 无诊断
**2026-08-11** — 压缩/解压启动即时反馈：收集弹窗、主窗口加载遮罩、解压设置弹窗秒现
  - **右键压缩 `--compress` IPC 收集期间显示纯文字弹窗**：新增 `CollectingWindow`（无边框、无按钮、单行文案「正在收集文件…」），消除多文件收集 800ms 空白期。不用 ProgressWindow（避免让用户误以为压缩已开始），按 AGENTS.md 规则 4 应用主题资源、规则 5 紧凑度资源键
  - **主窗口 `IsLoading` 加载遮罩接线**：`MainWindow.axaml` 增加「正在打开压缩包…」遮罩（绑定 `IsLoading`），`MainWindowViewModel` 补上打开大压缩包期间的反馈，新增 `Status_OpeningArchive` 本地化 key（中/英）
  - **右键「解压到……」`--extract` 弹窗秒现**：`RunExtractDialogCliAsync` 删除弹窗前最长 3s 的 `ListEntriesAsync` 预加载，改为立即 `Show()` + 后台 `LoadExtractDialogEntriesAsync` 加载条目后 `SetEntries`（预览树异步构建 + `IsBuildPending` 加载状态已覆盖加载期间），窗口已关闭不填充
  - **文档**：新增 `.omo/plans/startup-native-splash.md`（P2 计划：原生 Win32 splash 覆盖进程冷启动 ~1-2s），PLAN.md 对应条目更新为一期 A+B+C
  - 涉及文件：`Dialogs/CollectingWindow.axaml(.cs)`（新增）、`App.axaml.cs`、`Views/MainWindow.axaml`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.*.json`、`.omo/plans/startup-native-splash.md`（新增）、`docs/PLAN.md`
**2026-08-10** — 预览树（ResultTreeView）过滤统计修复 + 精简模式按过滤后数据工作
  - **目录统计不受过滤影响（修复 1）**：`ResultPreviewService.CalculateDescendantStats` 递归时跳过 `IsFilteredOut` 节点、文件计数只统计非目录节点（此前目录行统计把被过滤文件算进去）。同步更新 `PreviewTreeNode` 文档注释与 AGENTS.md 语义说明
  - **空目录语义（修复 2）**：`IsEmptyDirectory` 改为递归定义（子树无文件即空，含只含空目录/文件全被过滤）；新增 `IconEmptyFolder` 图标（AppIcons.axaml + IconTestViewModel 注册，规则 8）；可见度复用「显示过滤项」开关（`ShowFilteredGhosts`），关闭时递归裁剪空目录（`PruneEmptyDirectories`，bottom-up 传播），打开时连空目录一起显示
  - **精简模式管线重构（修复 3）**：原实现边截断边猜可见性，深度截断跑在空目录裁剪之前，子树全空目录的目录被截成「还有 0 层」幽灵占位符。重构为两阶段：数据层（`RemoveFilteredNodes` 全树移除过滤项 + `PruneEmptyDirectories` 空目录裁剪）彻底完成后，显示层（`ApplyCompactRules` 深度/数量截断）才作用其上——截断计数直接基于干净树，不会出现 0 层/虚高标签
  - **摘要文件总数不受过滤影响（修复 4）**：`CountTotalFiles` 旧实现只在递归入口查 `IsFilteredOut`，叶子文件在父层循环被无条件计入（大小统计 `CalculateTotalSize` 因逐节点检查一直正确）。改为子节点级跳过过滤项 + 空目录（`IsDirectory`）不计文件
  - **测试**：新增 `ResultTreeViewFilterTests.cs`（9 例无头测试）：精简模式移除过滤项/裁剪空目录/模式切换保持过滤/幽灵模式保留、深度截断标签只计可见、数量截断不计空目录、无「还有 0 层」幽灵标签、摘要文件总数排除过滤项与空目录
  - 涉及文件：`Controls/ResultTreeView.axaml.cs`、`Models/PreviewTreeNode.cs`、`Services/ResultPreviewService.cs`、`Resources/Icons/AppIcons.axaml`、`ViewModels/IconTestViewModel.cs`、`tests/MantisZip.UI.Avalonia.Tests/ResultTreeViewFilterTests.cs`、`AGENTS.md`
  - 验证：Avalonia 测试 9/9 通过、`dotnet build` 0 警告 0 错误、lsp 无诊断
**2026-08-10** — 帮助菜单新增捐赠入口 + 文件右键菜单新增复制路径
  - **捐赠入口**：帮助菜单新增「捐赠」项（IconHeart 图标）→ DonationDialog；`OpenDonate` 命令 + `ShowDonateDialog` 回调注入（MainWindow.axaml.cs），i18n 补充 `Menu_Donate`
  - **复制路径**：文件右键菜单新增「复制路径」，`CopyFilePath` 命令支持多选（换行分隔），与 `CopyFileName` 共用多选逻辑，i18n 补充 `Ctx_CopyPath`
  - **无文字 bug 修复**：新增 key 漏加 `UpdateLocalizedStrings()` 硬编码 key 列表导致 `LocalizedStrings[Key]` 绑定返回 null 菜单无文字；已补入 `Menu_Donate`/`Ctx_CopyPath`，并全量校验 119 个绑定 key 均在列表中
  - 涉及文件：`MainWindow.axaml`、`MainWindow.axaml.cs`、`MainWindowViewModel.cs`、`strings.zh-CN.json`、`strings.en.json`
**2026-08-09** — 修复右键原地解压/智能原地解压解压到桌面 + CLI 直接解压补齐冲突处理与多文件批处理
  - **问题 1（解压到桌面）**：ShellExt 启动子进程时固定 `WorkingDirectory = Desktop`，Avalonia `App.axaml.cs` 用 `Directory.GetCurrentDirectory()` 作为解压目标 → 右键「原地解压/智能原地解压」解压到桌面而非压缩包所在目录。修复：CLI 解压目标改为 `Path.GetDirectoryName(path) ?? "."`（`--open-dispatch` extract-here、`--extract-here` 两处），智能解压目标目录计算抽为 `ResolveSmartDestCliAsync`（单根→压缩包目录，散列→命名子目录）供单文件/批处理共用
  - **问题 2（无冲突处理）**：`--extract-here`/`--extract-smart`/`--extract-to-name` 直接 CLI 解压此前裸调 `engine.ExtractAsync` 无 options → `FileConflictHelper` 默认 Overwrite 静默覆盖。修复：经 `SelectedItemsExtractService.CreateExtractOptions(FileConflictAction, info => ExtractFlow.ShowConflictDialogAsync(...))` 传入，与 `--extract` 弹窗流程一致
  - **问题 3（多选只解压第一个）**：ShellExt 多选时一次传全部路径，Avalonia 原只取 `cmdPaths[0]`。修复：新增 `RunCliDirectExtractBatchAsync` 批处理入口（逐文件独立算目标目录 + 冲突处理 + `TryDeleteArchiveAfterExtract` 完成后删除压缩包 + 错误汇总/取消/自动关闭），三个 CLI case 单文件走原流程（保留提权预检）、多文件走批处理
  - 涉及文件：`App.axaml.cs`；ShellExt `WorkingDirectory = Desktop` 保持不动（多选跨目录无法取单一目录，handler 修正后已无影响）；WPF 版无此 bug 未改动
  - 验证：临时输出目录 build 0 错误、lsp 无诊断
**2026-08-09** — 压缩包注释展示修复：打开即显示 + ZIP 注释编码兼容
  - **问题 1（ZIP 注释乱码）**：EOCD 注释字段无编码标志，中文 Windows 旧工具多用本地代码页（GBK）写注释，此前固定 UTF-8 解码 → 乱码。`ZipCommentHelper.ReadComment` 改用 `TextEncodingDetector.DecodeText`（UTF-8 BOM → 严格 UTF-8 失败回退 → 系统 ANSI 代码页）。真实文件 `testPreview (2).zip`（GBK 注释）验证读出「这个压缩包用来测试 MantisZip。…」不再乱码
  - **问题 2（打开不显示注释）**：根因是 `LoadArchiveAsync` 中 `SelectedFolder = FolderTreeRoot`（触发 `UpdatePreviewForFolder`）**早于** `_archiveComment` 读取赋值 → 触发链执行时注释为 null，之后无导航事件不再刷新。修复：`CurrentArchivePath`/`_currentFormat`/`_archiveComment` 赋值提前到 `SelectedFolder` 赋值之前
  - **回归测试**：新增 `MainWindowViewModelCommentTests`（打开带注释 ZIP 即显示注释、GBK 注释不乱码两例），Avalonia 测试 45/45 通过（另 2 跳过为原有）
  - 涉及文件：`ViewModels/MainWindowViewModel.cs`、`tests/MantisZip.UI.Avalonia.Tests/MainWindowViewModelCommentTests.cs`；Core 侧变更见共享层条目
**2026-08-09** — 压缩包注释读取展示（ZIP + RAR5，根目录预览）
  - **背景**：此前注释仅 ZIP 可读写（编辑菜单），且 Avalonia 版无任何注释展示界面；RAR5 归档注释（7z.dll 的 kpidComment）完全未读取
  - **方案**：① Core 新增 `ArchiveCommentReader`（见共享层条目）② `PreviewViewModel` 新增 `ShowArchiveComment(comment, archiveName)`：以文本预览方式展示注释（字号/字体跟随文本预览设置），信息面板显示压缩包名，标题 `Preview_ArchiveCommentTitle` ③ `MainWindowViewModel` 加载归档成功后读取注释（`_archiveComment`，密码归档传会话密码），新增 `UpdatePreviewForFolder()` 挂到三个目录导航入口：根目录且有注释 → 预览面板展示注释；导航到子目录且列表无选中 → 清空预览防残留
  - **限制**：RAR4（旧格式）注释 7z.dll 不解析（CMT 块被跳过），无法读取；7z.dll 对 RAR 只读不写，注释不支持编辑（ZIP 不受影响）
  - 涉及文件：`Utils/ArchiveCommentReader.cs`（Core）、`ViewModels/PreviewViewModel.cs`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`；实测 RAR5（中文 GBK 注释）+ ZIP 注释读取正确，构建 0 错误
**2026-08-08** — 主菜单重构：新增「工具」菜单（密码管理器/收藏夹/设置迁移）
  - **背景**：设置、收藏夹、密码管理器散落在文件/编辑菜单，入口不集中
  - **方案**：新增 `Menu_Tools`（「工具」）菜单，密码管理器（IconKey）、收藏夹管理器（IconStar）、设置（IconSettings）迁入；从文件菜单移除设置/收藏夹项、从编辑菜单移除密码管理器项；localization 新增 `Menu_Tools`（zh/en），`MainWindowViewModel` 菜单 key 注册同步 `Menu_Tools`、`Nav_GoUp`
  - **文件关联提示**：localization 新增 `Settings_Assoc_InstallDone` / `Settings_Assoc_UninstallDone`
  - 涉及文件：`Views/MainWindow.axaml`、`ViewModels/MainWindowViewModel.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`
**2026-08-08** — 文件列表图标列位置修复 + 拖拽列标题误触发文件拖拽
  - **背景**：① 图标列被挤到中间：`ApplyColumnStates` 仅处理有 `SortMemberPath` 的列，图标列（无 SortMemberPath）被排除；旧版 `window.json` 的 DisplayIndex 序列缺失图标列位置，Name 列抢占 0 后图标列被挤到中间 ② 拖列标题调宽时误触发拖拽解压：Avalonia `PointerPressed`（Tunnel）无条件记录拖拽起点，列头按下也进入拖拽流程（WPF 版有 `FindVisualParent<DataGridRow>` 空检查保护，Avalonia 版缺失）
  - **方案**：`CanUserReorderColumns="True"` 开启列重排；图标列加 `Tag="Icon"`，新增 `GetColumnId()`（SortMemberPath 优先、Tag 兜底）使图标列纳入 `CaptureColumnStates`/`ApplyColumnStates` 持久化；`ApplyColumnStates` 双轨兼容——新版 JSON（含 Icon 状态）按 DisplayIndex 恢复全部列，旧版 JSON 强制图标列 `DisplayIndex=0` 其余顺延自愈
  - **拖拽检测**：`PointerPressed` 先 `HitTestPressedRowItem` 命中测试，列标题/空白/滚动条按下则清空 `_dragStartEvent` 并 return，不启动文件拖拽
  - 涉及文件：`Views/MainWindow.axaml`（L1022 `CanUserReorderColumns="True"`、L1061 图标列 `Tag="Icon"`）、`Views/MainWindow.axaml.cs`；构建 0 错误
**2026-08-08** — 目录树「自动展开」开关 + Avalonia 便携模式（Portable.txt → Data/）
  - **自动展开**：目录树工具栏 `ExpandToCurrent` 右侧新增 ToggleButton（IconLocationCheckmark，ToolTip 绑 `Tree_AutoExpand`），`MainWindowViewModel` 新增 `[ObservableProperty] AutoExpandTree`（构造读取 `AppSettings.AutoExpandTreeToCurrent`，`OnAutoExpandTreeChanged` 写回保存 + 开启时立即执行一次）；`OnCurrentFolderChanged` 钩子（仅 `value == null` 跳过）→ 抽出 `ExpandTreeToPath(path)` 共用方法（CollapseAll + 根展开 + 祖先链），`ExpandToCurrent()` 复用之；根目录（`CurrentFolder == ""`）同样执行收起，修复返回根目录不收起分支的 bug；localization 新增 `Tree_AutoExpand`（zh/en）
  - **便携模式**：此前 Avalonia 版缺失 WPF 版的 `IsPortableMode`（`Portable.txt` → exe 旁 `Data/` 目录重定向）。`AppSettings` 新增静态构造检测 + `IsPortableMode`/`DataDir` 静态属性，便携时 `PasswordManager.CustomDataDir = DataDir`；`RecentFilesManager`（recent.json）/`WindowStateManager`（window.json）/`MetadataSettingsManager`（metadata-panel.json）/debug.log×3（App.axaml.cs、SettingsWindowViewModel.LogFilePath、MainWindow.axaml.cs WritePickerTrace）统一改用 `AppSettings.DataDir`
  - **新用户默认激活（设置侧）**：`installer/prebuilt/settings.json` 加 `AutoExpandTreeToCurrent: true`，安装器全新安装自动带入；便携版打包侧见共享层线索条目
  - 涉及文件：`Models/AppSettings.cs`、`Models/RecentFilesManager.cs`、`Models/WindowStateManager.cs`、`Services/MetadataSettingsManager.cs`、`ViewModels/MainWindowViewModel.cs`、`ViewModels/SettingsWindowViewModel.cs`、`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`、`App.axaml.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`、`installer/prebuilt/settings.json`；构建 0 错误
**2026-08-08** — 修复压缩对话框「点击压缩窗口直接关闭却无压缩生成」的静默失败（B 数据集未就绪）
  - **背景**：右键 `--compress`（CLI）路径下 `CompressFlow.BuildRequest` 返回 null 时 `desktop.Shutdown()` 静默退出无提示；且构造时序缺陷（`BuildCompressPreview()` 先于 `TryAutoFillOutputPath()`）导致窗口打开时 B 数据集（Plan）为 null 而「开始压缩」按钮未禁用 → 用户点击后窗口关闭、无压缩包、无任何反馈（便携版新机首次运行偶发，JIT/初始化延迟放大竞态窗口）
  - **方案**：① `CompressSettingsViewModel`：初始 `BuildCompressPreview()` 移至 `TryAutoFillOutputPath()` 之后；`StartCompress` 点击后等待 B 数据集就绪（`EnsurePlanReadyAsync`：等在途构建/补建一次，就绪后才关闭窗口执行压缩），`IsPreparingCompress` 驱动按钮「正在准备…」文案与防重入，`Cancel` 等待期间设 `_compressCancelled` 标记防「已取消仍启动压缩」；构建失败置 `Plan=null`（失效旧输入 B）+ 记录 `LastBuildError` ② `CompressSettingsWindow`：`InitFileFilter()` 提前到构造函数（消除 OnLoaded 竞态：窗口刚弹出时操作过滤导致 FilterChanged 未订阅、Plan 不重建）+ 注入 `ShowMessage` 回调 ③ `App.axaml.cs` CLI：`BuildRequest==null` 时保持窗口打开并弹 `Compress_FilteredAllSkipped` 提示（对齐主窗口路径），不再静默 `Shutdown` ④ localization 新增 `Compress_Preparing`/`Compress_PrepareFailed`（zh/en 成对）
  - 涉及文件：`ViewModels/CompressSettingsViewModel.cs`、`Dialogs/CompressSettingsWindow.axaml(.cs)`、`App.axaml.cs`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`、`tests/MantisZip.UI.Avalonia.Tests/CompressSettingsViewModelTests.cs`（空源用例改为有源路径，适配新语义）；构建 0 错误，Avalonia 测试 43/43 通过
**2026-08-08** — CLI 压缩/解压取消链路修复（X 关闭不再产生损坏压缩包）
  - **背景**：CLI 模式（`--compress-quick` 等）进度窗口是唯一窗口，默认 `ShutdownMode.OnLastWindowClose` 导致用户点击 X 立即退出进程，后台压缩被强杀留下损坏的半成品压缩包
  - **方案**：① `ProgressWindow` 重写 `OnClosing`（`CloseReason == WindowClosing` 且 `IsCancelEnabled` 时调用新增的 `ProgressViewModel.CancelOperation()` 仅触发取消、不关窗口；程序化 `Close()`/`ApplicationShutdown` 不受影响）② 压缩三条 CLI 路径（Quick/Separate/Combined）与解压两条路径（`RunCliExtractWithProgressAsync`/`RunCliExtractBatchWithProgressAsync`）入口设 `ShutdownMode.OnExplicitShutdown`，退出时机改由 `desktop.Shutdown()` 显式控制
  - 涉及文件：`Dialogs/ProgressWindow.axaml.cs`、`ViewModels/ProgressViewModel.cs`、`App.axaml.cs`；Core 引擎取消清理见共享层条目；构建 0 错误（ShellExt.dll 被 Explorer 锁定的复制警告与本次改动无关）
**2026-08-08** — 设置窗口调试面板新增「打开日志文件」按钮（对齐 WPF）
  - **背景**：WPF 版设置窗口调试面板有 `Settings_Advanced_OpenLog` 按钮（`OpenLogFolder_Click` → `explorer.exe /select,"路径"`），Avalonia 版仅有日志路径显示无按钮
  - **方案**：`SettingsWindowViewModel` 新增 `[RelayCommand] OpenLogFolder`（`LogFilePath` → `explorer.exe /select,"<日志路径>"` 选中 debug.log，含目录存在性检查 + 异常 Debug.WriteLine 记录）+ `OpenLogFolderText` 属性；调试面板日志路径卡片（LogPath 区）路径文本下方新增按钮，主题资源键（ThemeButtonBgBrush/ThemeTextPrimaryBrush/ThemeBorderBrush）；localization 新增 `Settings_Advanced_OpenLog`（zh/en，与 WPF 同名同文案）
  - 涉及文件：`ViewModels/SettingsWindowViewModel.cs`、`Views/SettingsWindow.axaml`、`Localization/strings.zh-CN.json`、`Localization/strings.en.json`；构建 0 错误
**2026-08-07** — `path-manifest-unification.md` 方案重写为 A/B 数据集设计（预览=实际绝对一致）
  - **触发**：用户测试发现压缩 Separate 模式目录名含点（`project.v2`）生成 `project.zip`（预览 `project.v2.zip`）；讨论中进一步挖出过滤语义分裂根因——预览保留完整树标 `IsFilteredOut` 灰显，执行侧 `FileFilterHelper.ApplyFilter` 却把目录展开成匹配文件列表 → 10 目录/1 万文件/过滤剩 1000 时 Separate 实际生成 **1000 个压缩包**（预览显示 10 个）
  - **新设计**：A/B 数据集——A=过滤前路径数据集，B=过滤后压缩计划 `CompressPlanItem(SourcePath, OutputArchivePath, IncludedFiles)`；**过滤只算一次**，预览构建时从树派生 B 并缓存，执行只读 B（不重算输出路径、不重新过滤）；预览 A/B 切换复用现成 `ResultTreeView.ShowFilteredGhosts`（默认 false=只显示匹配，已核实）；按钮门禁 `IsBuildPending`（预览构建期间禁用确定按钮）保证 B 不过期；CLI 无 B → 同一 `CompressPathPlanner` 重算（公式同源无双轨）；输出包路径唯一实现收敛 Bug 2（目录源用完整目录名）；引擎加文件白名单（`ArchiveOptions.FileWhitelist` + `FileScanner` 透传 + SevenZip 过滤激活改走展开路径）修 Bug 3；解压侧 `FilteredEntryKeys` 即天然 B，仅修 Bug 1（ExtractFlow 空匹配降级全量 + ZipEngine key 未归一化三处，TarGz/SevenZip 已归一化）；包内条目路径=同公式保证（Phase 2 再闭环）
  - 涉及文件：`.omo/plans/path-manifest-unification.md`（重写）、`docs/PLAN.md`（P1 行同步，~2.5h→~4.5h）（仅文档，无代码变更）
**2026-08-07** — `preview-extended-formats.md` 完成度核实修正（多处文档与实际不符）
  - **Phase 3 修正**：文档原声称"SVG/字体/LNK/DBF/ICO/字幕/Office/EPUB/HDR 已完成"→ 实际 **LNK/DBF/EPUB/字幕 从未实现**（`FileFormat` 枚举含 `Lnk/Dbf/Epub/Subtitle` 且魔数可识别，但两项目均无对应 ShowXxx 方法，路由到 Unsupported）；**STL 也未实现**（无 `ShowStlPreview`）；HDR 依赖 Magick.NET 插件（未实施）；SVG/字体/ICO 画廊/Office(Docx/Xlsx/Pptx) 确认完成
  - **Phase 4 修正**：文档声称"0/8 均未开始"→ 实际 **4.3 MKV/WebM 元数据已实现**（`VideoParser.ParseMkv`，`VideoExtensions` 含 `.mkv/.webm`）；其余 4.1/4.2/4.4-4.9 未实施
  - **Phase 5 修正**：文档声称"0/5 均未开始"→ 实际 **5.1/5.3/5.5 已完成**（5.1 `ExtractHeadAsync`/`ExtractHeadTailAsync` + 7z 固实降级；5.3 Avalonia 两阶段加载 + `_previewLoadVersion` 版本守卫，独立子计划 `preview-two-phase-loading.md` 已完成；5.5 `IsSevenZipSolid`）；5.2 部分（MetadataHelper 模式）；5.4 未实施
  - **插件化确认**：Phase 2D（Magick.NET）/Phase M（MediaPlayer）均未实施（`src/` 仅 4 项目，sln 无插件项目）
  - **AGENTS.md 补充**：魔数检测条目后新增「部分提取（元数据优先）」描述（`ExtractHeadAsync`/`ExtractHeadTailAsync`/`IsSevenZipSolid` 一行）
  - 涉及文件：`.omo/plans/preview-extended-formats.md`、`AGENTS.md`（仅文档，无代码变更）
**2026-08-07** — XamlIl 预编译恢复（csproj AvaloniaXaml 声明）+ 解压冲突选项绑定修复
  - **构建修复（dotnet run 崩溃）**：csproj 缺 `<AvaloniaXaml>` 显式声明（Avalonia 12 包内默认 glob 在本项目构建中未生效），obj 无 XamlIl 产物，运行时 `AvaloniaXamlLoader.Load` 抛 "No precompiled XAML found for ...App"；修复为 `<AvaloniaXaml Remove="**\*.axaml" />` + `<AvaloniaXaml Include="**\*.axaml" Exclude="Resources\**\*.axaml" />`（先清默认 glob 避免 AVLN2002 duplicate x:Class；AppIcons.axaml 保留在 `AvaloniaResource` 供运行时 avares:// 加载），XamlIl 预编译恢复正常
  - **解压冲突选项绑定修复**：`ExtractSettingsWindow` 冲突 ComboBox 原 `SelectedItem="{Binding ConflictAction}"`（string ↔ ComboBoxItem 对象类型不匹配，选择永不生效恒为 "ask"）；初修误用 WPF 风格 `SelectedValuePath`（Avalonia ComboBox 无此属性，AVLN2000 编译失败，正是 XamlIl 恢复后暴露的连锁错误）；最终改为 Option 对象集合（`ConflictActionOptions` + `SelectedConflictActionOption`，partial 同步写回 `ConflictAction`）+ 补全 6 档选项（overwrite-if-older/overwrite-if-smaller，复用设置窗口文案 key 不新增翻译）+ 从 `AppSettings.FileConflictAction` 预选（对齐 WPF）
  - 涉及文件：`MantisZip.UI.Avalonia.csproj`、`Dialogs/ExtractSettingsWindow.axaml`、`ViewModels/ExtractSettingsViewModel.cs`；构建 0 错误，`dotnet run` 恢复
**2026-08-07** — CLI 解压"每次询问"不弹窗修复（ExtractFlow.ShowConflictDialogAsync 统一）
  - **根因**：CLI `RunCliExtractBatchWithProgressAsync` 调 `ExtractFlow.ExtractAsync` 时 `conflictDialog` 传 null → `Ask` 无 resolver → `FileConflictHelper.ResolveByAction` 落 `_ => outputPath`（Ask 被当作 Overwrite 直接覆盖）；主窗口路径有回调所以正常，CLI 从移植起缺这半截
  - **修复**：`ExtractFlow` 新增 `ShowConflictDialogAsync(owner, info)`（弹 ConflictDialog，含"取消整个操作"抛 OperationCanceledException、Rename 自定义名写回，与压缩侧 `CompressFlow.ShowConflictDialogAsync` 对称）；CLI 传 `info => ExtractFlow.ShowConflictDialogAsync(progressWindow, info)`；主窗口 `ShowExtractFileConflictDialogAsync` 回调简化为一行接线复用同一实现
  - 涉及文件：`Services/ExtractFlow.cs`、`App.axaml.cs`、`Views/MainWindow.axaml.cs`；构建 0 错误
**2026-08-07** — `path-manifest-unification.md` 实施（A/B 数据集全链路落地，预览=实际绝对一致）
  - **B 数据集产物**：`CompressPlan.cs`（`CompressPlanItem(SourcePath, OutputArchivePath, IncludedFiles)`）+ `CompressPathPlanner.cs`（Core 唯一路径公式，目录源完整目录名语义，收敛 Bug 2）；`ResultPreviewService.BuildCompressPreview` 返回 `(PreviewTreeNode Root, CompressPlan Plan)` 双产物——过滤激活时按源收集匹配文件绝对路径（collectors 预置每源空清单）→ 构建后回填 B（目录无匹配 → 空清单非 null）；Separate 预览输出路径改取 B 的 `OutputArchivePath`（不再本地重算）
  - **执行侧消费 B**：`CompressRequest.Plan`；`CompressService.GetOutputPaths` B 优先；`CompressSeparateAsync` 逐项消费 `OutputArchivePath` + `IncludedFiles`→白名单（无 B legacy 回退）；`CompressSingleAsync` 合并全部 IncludedFiles 为单一白名单；`ArchiveOptions.FileWhitelist` + `FileScanner.CollectFiles` whitelist 参数 + Zip/TarGz 透传 + SevenZip 过滤激活改走展开路径（单目录快路径仅 `whitelist==null` 时启用）；`AddToArchiveAsync`（Zip/SevenZip）同样按白名单过滤，堵住「添加至已有压缩包」路径的预览≠实际漏洞
  - **流程接线**：`CompressFlow.BuildRequest` 改消费 `vm.GetPlanForExecution()`（过滤激活丢弃空匹配项、全空 → null；SourcePaths 保持目录粒度；`KeepOriginalExtension` 改读 VM——主窗口拷贝块补此前漏拷 + 末尾 `cvm.AdoptPlan(...)` 接管 B）；CLI `--compress` 对话框 VM 自带 Plan 走同一 BuildRequest，quick/separate/combined 直构 request 无 B → 同一 planner 重算（无双轨）
  - **按钮门禁**：压缩/解压两侧 VM 加 `IsBuildPending`（快慢构建都置位，版本号守卫 finally 清除）→ `CanExecuteStartCompress` / `CanExecuteExtract` 首查，B 未就绪时确定按钮禁用
  - **解压侧 Bug 1 修复**：`ExtractFlow` 改 `filteredKeys != null`（空匹配列表 = 有意零解压，绝不回退全量）；`ZipEngine.ExtractEntriesAsync` 三处 key 匹配补 `ArchivePath.Normalize`（totalBytes/filteredEntries/outputPathOverrides，TarGz/SevenZip 已归一化）
  - 涉及文件：Core（CompressPlan/CompressPathPlanner 新增；ArchiveEngine/FileScanner/ZipEngine/TarGzEngine/SevenZipEngine/CompressService）+ Avalonia（ResultPreviewService/CompressFlow/ExtractFlow/CompressSettingsViewModel/ExtractSettingsViewModel/CompressSettingsWindow/MainWindow）；全解决方案 0 错误，测试 253/253 通过
**2026-08-07** — 压缩/解压 CLI 流程对齐主窗口 + 公共流程抽取统一（CompressFlow/ExtractFlow）
  - **`--extract` CLI 弹窗化**：右键「解压到……」由「直接解压到压缩包同目录」改为弹出 `ExtractSettingsWindow`（目标路径/冲突策略/过滤条件），确认后批处理进度窗口逐文件解压；CLI 无主窗口无法 `ShowDialog(owner)` → 非模态 `Show()` + Closed 事件 + `ExtractSettingsWindow.DialogResult` 记录结果
  - **生命周期竞态修复**：CLI 弹窗关闭瞬间 `OnLastWindowClose` 自动 Shutdown 抢先于解压 continuation → 弹窗前设 `ShutdownMode.OnExplicitShutdown`，退出时机由流程显式控制（取消立即退出、确认完成后退出）
  - **`--compress` CLI 对齐主窗口**：修复硬编码 `Mode=Manual`（对话框「单独压缩」模式无效）、未应用文件过滤、`PreserveDirectoryRoot` 硬编码、未接冲突处理（目标存在时静默覆盖）
  - **公共流程抽取（消除两套漂移）**：新建 `Services/CompressFlow.cs`（`BuildRequest`/`CreateResolver`/`ShowConflictDialogAsync`）与 `Services/ExtractFlow.cs`（`ExtractAsync`），主窗口 VM（`ExecuteCompressFromSettings`/`ExtractArchive`）与 App CLI 全部改用；删除主窗口重复的 `CreateExtractOptions`/`MapConflictActionString`、App 的 `CreateCliCompressConflictResolver`；`SelectedItemsExtractService` 冲突映射/选项构建改 `internal` 共享
  - **冲突「取消操作」修复（review 发现既有 bug）**：`CompressConflictDialog` 的「取消操作」按钮此前与「跳过」同映射为 Core `Cancel`（仅跳过当前项继续）→ 现 `CancelOperation=true` 时抛 `OperationCanceledException` 真正终止压缩（对齐解压 Ask 弹窗语义）
  - 涉及文件：`App.axaml.cs`、`ViewModels/MainWindowViewModel.cs`、`Views/MainWindow.axaml.cs`、`Dialogs/ExtractSettingsWindow.axaml.cs`、`Services/SelectedItemsExtractService.cs`，新增 `Services/CompressFlow.cs`/`ExtractFlow.cs`；构建 0 错误，`--compress`/`--extract` 冒烟测试弹窗正常
**2026-08-07** — 应用图标接入（exe + 主窗口 + 关于窗口，此前完全缺失）
  - **背景**：Avalonia 版从移植起未配置任何图标（csproj 无 `ApplicationIcon`、窗口未设 `Icon`），任务栏/标题栏一直用默认图标；WPF 版三处均有（csproj + MainWindow + AboutWindow）。两项目 `Resources\App.ico` 经 MD5 校验为同一文件，无需替换内容
  - **exe 图标**：csproj 新增 `<ApplicationIcon>Resources\App.ico</ApplicationIcon>`（已验证构建产物可提取出 32×32 图标资源）
  - **窗口图标**：`MainWindow.axaml.cs` / `AboutWindow.axaml.cs` 构造函数中经 `AssetLoader.Open` 加载 `avares://MantisZip.UI.Avalonia/Resources/App.ico` 设置 `Icon`（Avalonia `WindowIcon` 无无参构造函数不能走 XAML；Win32 `LoadIcon(string)` 只认文件路径，故用 stream 重载），异常时 `App.DebugLog` 记录不阻断启动
  - 涉及文件：`MantisZip.UI.Avalonia.csproj`、`Views/MainWindow.axaml.cs`、`Dialogs/AboutWindow.axaml.cs`；构建 0 错误
**2026-08-07** — csproj 新增 CopySevenZipDll target（publish 后自动复制 7z.dll 到 x64/x86）
  - 此前仅 WPF csproj 有该 target（publish 后调 `scripts/copy-7z-dll.ps1`）；Avalonia csproj 缺失导致发布产物无 7z.dll，安装包 7z 压缩不可用。已对齐（详见共享层「发布管线切 Avalonia」条目）
**2026-08-07** — 版本号更新到 0.5.0（AppConstants.cs + csproj，此前 csproj 落后为 0.4.4）
**2026-08-07** — 批处理压缩进度条停驻修复（压缩包完成时进度不到 100%）
  - **触发**：用户测试发现批量压缩多个压缩包时，一个压缩包完成时其文件进度条停留在最后一个文件完成前的进度，而不是 100%
  - **UI 层兜底**：`ProgressViewModel.UpdateBatchItemStatus` 在批处理项 Completed/Skipped 且为当前项时同步 `FilePercentComplete = 100`（此前只置列表行 `Progress = 100`，文件进度条从不补满）；`SetCurrentBatchItem` 切换压缩包时 `FilePercentComplete = 0` 重置，避免残留上一包的脏值
  - **引擎层补漏**（见共享层条目）：加密 ZIP / 7z 压缩完成后补发最终 `PercentComplete=100, FilePercentComplete=100` 报告
  - 涉及文件：`ViewModels/ProgressViewModel.cs`；构建 0 错误，测试 43/43 通过
**2026-08-07** — 测试菜单仅 Debug 构建显示（Release 自动隐藏）
  - **背景**：主菜单「测试」菜单（图标测试、各对话框预览入口）此前在所有构建中可见，正式发布不应暴露测试入口
  - **方案**：`AppConstants.ShowTestMenu` 常量（`#if DEBUG` → true/false）；`MainWindow.axaml` 测试菜单加 `x:Name="TestMenu"`；`MainWindow` 构造函数 `TestMenu.IsVisible = AppConstants.ShowTestMenu`
  - **效果**：本地开发（Debug 默认）显示，CI/发布（Release 配置，`ci.yml`/`release.yml` 均 `--configuration Release`）自动隐藏，编译期剔除
  - 涉及文件：`AppConstants.cs`、`Views/MainWindow.axaml`、`Views/MainWindow.axaml.cs`；Release 构建 0 错误
**2026-08-06** — 修复刷新/重新打开压缩包后文件列表为空（根目录必现）
  - **根因**：`ClearArchiveInternal` 清空压缩包状态时遗漏 `CurrentFolder`（残留上一浏览位置的 `""`）；`LoadArchiveAsync` 重建后依赖 `SelectedFolder = FolderTreeRoot` 触发 `OnSelectedFolderChanged → NavigateToFolder` 填充列表，而 `NavigateToFolder` 对 `CurrentFolder == node.FullPath` 短路返回（L1196 跳过 `PopulateEntries`）。根节点 `FullPath = ""`（`ArchiveTreeBuilder.BuildTree`）→ 根目录点刷新、或上个压缩包停在根目录后打开新包时，残留 `CurrentFolder` 恰好等于根路径 → 短路 → 列表空白，切换目录后 `PopulateEntries` 正常执行才恢复（与用户测试完全吻合）
  - **修复**：`ClearArchiveInternal()` 补 `CurrentFolder = null`，使所有重载路径（刷新/增删文件/打开）统一走正常填充路径
  - 验证：`dotnet build` 0 errors（29 个既有警告，与本次改动无关）
**2026-08-06** — 预览缩放修复：适应高度受 contentTop 横条影响 + SVG 预览接入缩放系统
  - **图像适应高度回归**：contentTop 横条（元数据面板可配置系统引入）位于内容区 ScrollViewer 内部、图像上方，其高度从未从可用视口高度中扣除 → 图像按完整视口缩放导致出现滚动条
  - **修复**：`PreviewPanel.axaml.cs` 抽出 `UpdateViewportSize()`，可用高度 = 外层 `PreviewContentScroller.Bounds.Height` − `ContentTopBorder.Bounds.Height`（`double.IsFinite` + `> 0` 防御未布局时 NaN/0）；横条加 `x:Name="ContentTopBorder"` 并订阅其 `SizeChanged`——横条高度变化（Phase 2 合并 format 行/字段换行）不触发外层 ScrollViewer SizeChanged，必须单独重算；`ZoomIn/ZoomOut` 置 `_isZoomFitActive = false` 后不再强制重算（手动缩放不回归）
  - **SVG 适应高度无效**：`ShowSvg` 从未设置 `ImageWidth/ImageHeight`、未调用 `ZoomFit()`，XAML 的 Image 无 `ScaledWidth/ScaledHeight` 绑定 → 完全未接入缩放系统
  - **修复**：`ShowSvg` 补 `ImageWidth/ImageHeight = 栅格化尺寸` + 末尾 `ZoomFit()`；SVG ScrollViewer 的 Image 加 `Width/Height="{Binding ScaledWidth/ScaledHeight}" Stretch="Uniform"`，ScrollViewer 加 Auto 滚动条（与 Image/GIF 对齐）
  - 影响面：Image/GIF/PDF 共用 `ViewportHeight`，一处修复三方受益（PDF 同类潜在滚动条一并解决）
  - 验证：`dotnet build` 0 errors（29 个既有警告，与本次改动无关）
**2026-08-06** — Office 预览后续增强：DOCX 表格提取 + Markdown 表格渲染 + PPTX Canvas 定位预览（含命名空间 bug 修复）
  - **DOCX 表格提取**：`ShowDocx` 从 `body.Elements<Paragraph>()` 改为按文档顺序遍历 `body.ChildElements`——表格（`Table`）内的文本此前被完全跳过（仅图片/SmartArt 形状会丢失，但表格是常见内容组织方式）；新增 `AppendDocxParagraph`（原大纲+全文逻辑）与 `AppendDocxTable`（`TableCell` 逐行提取 → `"| a | b |"` 分隔符追加到全文，与降级方案一致）
  - **Markdown 表格渲染**：`MarkdownPreviewBuilder.TryBuildBlock` 新增 `case Table` → `BuildTable`（此前被 `default: return null` 静默丢弃，`UsePipeTables` 已启用但表格不可见）；用 Avalonia Grid 构建——列宽按 `TableColumnDefinition.Width`（>0 → `GridUnitType.Star` 比率，0 → Auto），表头行 `ThemeHeaderBgBrush` / 正文行 `ThemeSurfaceBgBrush` / 周围 `ThemeBorderBrush` 边框，单元格经 `BuildInlines` 渲染；`TryFindResource` 用 `IResourceHost` 扩展方法 + `global::Avalonia.Controls` 限定（仓库自身 `MantisZip.UI.Avalonia.Controls` 命名空间遮蔽系统命名空间）
  - **PPTX Canvas 定位预览**：`ShowPptx` 从平铺 `a:t` 文本升级为按原始位置渲染——读取 `ppt/presentation.xml` 的 `p:sldSz`（EMU，默认 12192000×9144000），固定 Canvas 宽 960 等比缩放（高度按 slide 比例）；每个形状提取 `a:xfrm/a:off` 坐标 + 段落文本（`a:p` → `a:t` 拼接，保留段落间换行）+ 首个 run 的 `a:rPr`（`sz/100` 字号、`b="1"` 加粗），按 Y 再按 X 排序；`PreviewPanel.axaml` 新增翻页栏（◀ 页码/总页数 ▶，`PptxPrevious/NextSlideCommand`）+ 白色 Canvas 幻灯片面板，`BuildPptxSlide` 构建 TextBlock 子控件（`Canvas.SetLeft/SetTop` 定位、`MaxWidth=400` + `TextWrapping.Wrap` 防溢出、黑字）；空演示文稿（无 slide）显示 `Preview_PptxEmpty`、有幻灯片但当前张无文字显示 `Preview_PptxSlideEmpty`
  - **命名空间 bug（实测必现）**：`ShowPptx` 用 `slideDoc.Descendants(a + "sp")` 遍历形状——`a` 是 drawingml 命名空间，但 `<sp>` 元素属于 presentationml 命名空间（`p`），drawingml 无独立 `sp` 元素 → 永远匹配不到任何形状 → 所有幻灯片只显示"此幻灯片无文字"。修复为 `Descendants(p + "sp")`（形状内部 `a:xfrm`/`a:p`/`a:t`/`a:rPr` 仍属 drawingml，保持 `a`）；用真实结构测试 PPTX（标题+正文两形状、16:9）验证坐标缩放/字号/加粗/换行全部正确
  - 清理：删除死 key `Preview_ParseFailed`/`Preview_PptxSlideHeader`（zh/en 两文件，代码已无引用）
  - 计划同步：`.omo/plans/office-content-preview-avalonia.md` 状态更新为 ✅ 已完成（Tasks 1-6 + 三个增强项），`docs/PLAN.md` P3 条目同步
  - 验证：`dotnet build` 0 errors（29 个既有警告，与本次改动无关）；Avalonia 测试 43 通过 / 2 跳过（既有 IconProvider）
**2026-08-06** — DOCX 预览表格升级：全文区控件树化（段落 TextBlock + 表格真 Grid 网格）+ 大纲精确跳转
  - **背景**：DOCX 表格此前以 `"| a | b |"` 分隔符模拟（纯文本 fallback 形态），用户要求真表格显示
  - **改造**：`ShowDocx` 全文从单一 `DocxFullText`（string）升级为控件树 `DocxContentPanel`（`Panel?`，对齐 `MarkdownPreviewPanel` 先例）——按文档顺序遍历 `body.ChildElements`，段落 → `TextBlock`（`TextWrapping.Wrap`），表格 → 真 `Grid` 网格（列数取最宽行、列宽按内容自适应 `Auto` + 单元格 `MaxWidth=400` 防超长撑宽、每单元格 `Border` 带 `ThemeBorderBrush` 边框 + `ThemeSurfaceBgBrush` 底色，忽略合并单元格布局）；新增 `AppendDocxParagraph`（构建 TextBlock + 记录 `BlockIndex`）与 `AppendDocxTable`（构建 Grid）重构，`GetThemeBrush` helper 对齐 `MarkdownPreviewBuilder`
  - **大纲跳转精确化**：`DocxOutlineItem.CharOffset`（字符比例近似滚动）→ `BlockIndex`（控件树子元素索引）；`OnOutlineItemClicked` 用 `panel.Children[BlockIndex]` + `TranslatePoint` 相对 `DocxFullTextScroller` 定位，滚动到块顶部（-8px 留白）——块高度不均匀时不再有比例误差
  - **BlockIndex 语义**：在 `AppendDocxParagraph` 中于 `content.Children.Add` 前取 `Children.Count`，指向该块在控件树中的实际索引；空段落不产生块（跳过），索引自洽不错位
  - **XAML**：全文区 `TextBlock Text="{Binding DocxFullText}"` → `ContentControl Content="{Binding DocxContentPanel}"`（`HorizontalContentAlignment="Stretch"` 保证表格拉伸铺满）
  - 命名冲突：`Border` 与 `DocumentFormat.OpenXml.Wordprocessing.Border` 二义 → 用 `global::Avalonia.Controls.Border`；`PreviewViewModel` 补 `using Avalonia.Media`（`TextWrapping`/`IBrush`）
  - 验证：真实 DOCX（标题×2 + 表格 2×3 + 正文）解析验证——BlockIndex 0/3、表格块索引 2、单元格提取正确；`dotnet build` 0 errors（29 个既有警告）；Avalonia 测试 43 通过 / 2 跳过
**2026-08-06** — quickpath 系列计划归档：`quickpath-unified.md`（WPF 阶段完成、Avalonia 部分被 redesign 取代）移入 `.omo/plans/archived/` 并标注演进关系；`quickpath-control-redesign.md` / `file-picker-multi-select.md` / `path-priority-sortable.md` / `2026-08-03-quickpath-picker.md` 四份已实施计划从 PLAN.md 移除，统一登记到历史设计方案索引（QuickPathPicker 标记「⏳ 待用户 GUI 验证」）；PLAN.md 跨平台影响分析同步剔除已归档项
**2026-08-06** — 计划整理：`result-preview-panel.md` 归档修正 + `preview-show-content-toggle.md` 新计划
  - **result-preview-panel 归档修正**：文末注记「未合入 AvaloniaAlpha」→ 已合入（`04229be`/`31e041e` 为 HEAD 祖先）；§2a StyledProperties 实际 7 → 9 个（补 `IsLoading`/`BuildProgress`）；§2b 布局 ToolTip 硬编码中文 → i18n 键（6 个 `Preview_Result_*`，0 残留）；冲突 ToolTip 修正（不存在的 `Preview_Result_ConflictToolTip` → 节点属性 `ConflictToolTip` = `Preview_Result_FileExists`）；§2c 补加载覆层小节；§3 `BuildExtractPreview` 签名补 3 参（`IProgress<double>?`/`preserveFullPath`/`currentFolder`）+ ExtractPathResolver 统一路径 + 恶意条目逐条跳过；变更范围表 11 key（5 未用）→ 15 key（仅 `Title`/`ConflictSuffix` 未用）
  - **preview-show-content-toggle 新计划**：预览树「显示内容」开关（ResultTreeView 工具栏）——关闭后只显示压缩包/目标路径骨架、内容彻底隐藏不可展开、跳过 `BuildDirectoryNode` 磁盘递归扫描（大型源目录预览加速）；持久化 `AppSettings.PreviewShowContent`；压缩+解压都支持（共享控件）；摘要栏隐藏时显示输出路径；i18n 4 key + IconEye 图标（规则 8/13）；工时 2-3h
  - 涉及文件：`.omo/plans/result-preview-panel.md`、`.omo/plans/preview-show-content-toggle.md`、`docs/PLAN.md`（规则 1）
**2026-08-06** — 计划整理：`preview-quick-modes.md` 6 点修正 + `preview-two-phase-loading.md` 归档收尾
  - **preview-quick-modes 修正（Avalonia-first）**：①平台策略 WPF 先行 → Avalonia-only（规则 11，WPF 不做 UI 适配）；②HTML 假设校准（ReverseMarkdown→Markdig 控件树已实现，非纯文本）；③设置项整合——删除重复的 `QuickPreviewTextMaxBytes`/`QuickPreviewCsvMaxRows`，复用现有 `MaxTextPreviewBytes`/`MaxTablePreviewRows` + 快速档位（`Math.Min` 常量 2048/50）；④与已实施的两阶段加载对接（叠加在 Phase 2 内，`_progressiveCts` 效率取消 + `_previewLoadVersion` 版本守卫双机制）；⑤格式清单校准——DBF/LNK/STL/GZ/证书/VHD/VMDK/DICOM/MOBI/DXF 现状均为 `PreviewType.Unsupported`，降级为独立前置工作项；⑥缩略图 `DecodePixelWidth` → `SKBitmap` 降采样；总工时 27h → 25h（不含 🔴 前置）；DoD 同步
  - **preview-two-phase-loading 归档**：头部状态 ✅ 已完成（2026-07-16）、8 个 checkbox 勾选、修正三处与现实不符（`ShowLoading` 复用 `Clear()` 非复制重置逻辑、弹跳点动画替代 ProgressBar、`UpdateCommonMetadata` 5 参数含 `CompressedSizeDisplay`）、补 `OnPreviewTypeChanged` 自动关闭机制与对应自动化测试、文末【归档记录（2026-08-06）】差异汇总表
  - 涉及文件：`.omo/plans/preview-quick-modes.md`、`.omo/plans/preview-two-phase-loading.md`、`docs/PLAN.md`（规则 1）
**2026-08-06** — `avalonia-wpf-diff-plan.md` 现状核实修正 + 信息面板持久化全局显隐入口实施
  - **差异计划核实**：双击行为/删除原包（P1-1）、文件过滤控件（P1-3）、默认路径优先级（P1-4，已演进为 `DefaultPathOrder` 可排序 List）、Enable 设置（P2-3）、AllowElevation（P2-4，默认值文档误记 `true` → 实际 `false`）均已实现；P1-6 信息面板持久化被 `metadata-panel-configurable.md` 取代；剩余仅便携模式路径重定向（P1-2 部分）+ 智能打开路径（P1-7）
  - **全局显隐入口实施**：`AppSettings.ShowPreviewInfoPanel`（默认 true，与 WPF 同名）+ `PreviewViewModel.ShowInfoPanel` 用户偏好 + `IsInfoPanelEffectiveVisible`（内容驱动 `IsInfoPanelVisible` && 用户偏好）；启动初始化 + `ToggleInfoPanelVisibility` 菜单切换写回保存；`MainWindow.axaml` 预览菜单新增开关项（`Menu_ShowInfoPanel`，IconPanelRight）；PreviewPanel 绑定改合并可见性；设置窗口预览→通用 Tab 同步增加"显示信息面板"开关（`Settings_Preview_ShowInfoPanel`）
  - 涉及文件：`.omo/plans/avalonia-wpf-diff-plan.md`、`docs/PLAN.md`（规则 1）、Avalonia 5 个源文件 + 2 个 i18n 文件（规则 13）；构建通过（ShellExt.dll 被 WizTree64 锁定为环境问题）
**2026-08-06** — AGENTS.md 同步信息面板可配置系统 + 结果预览加载覆层描述
  - **信息面板描述升级**：L160 由过时的一句话（"托管在 PreviewPanel 右侧/下方"）改为可配置元数据系统完整描述（4 子要点）——`MetadataSettingsManager` 独立 `metadata-panel.json` 持久化、`MetadataRegistry`→`MetadataRenderEngine` 字段分发（infoPanel/contentTop/hidden + Order/Row + SectionOrder）、`MetadataHelper` 接线 + `FormatMetadata` 向后兼容、全局显隐 `IsInfoPanelEffectiveVisible`（内容 && 用户偏好）持久化 + 菜单/设置双入口
  - **Services 列表补充**：`MetadataSettingsManager`、`MetadataRenderEngine` 两个新服务
  - **预览设置分类补充**：`ShowPreviewInfoPanel` 字段
  - **结果预览面板描述补充**：加载覆层机制（`IsLoading`/`BuildProgress` StyledProperties + `IProgress<double>` 进度上报 + <250ms 闪覆层）
  - 涉及文件：`AGENTS.md`（仅文档，无代码变更）
**2026-08-06** — `avalonia-shell-com-integration.md` 完成状态核实 + AGENTS.md Shell 图标描述修正
  - **计划核实**：文档声明全部与现状一致——3 个 ShellIntegration 文件（`Services/ShellIntegration.cs`/`.Assoc.cs`/`.Menu.cs`）存在、10 个 MenuIcons .ico 存在、csproj `CopyShellExtComhost`/`CopyShellExtComhostToPublish` target 存在、4 个 CLI 命令（`--install-shell`/`--uninstall-shell`/`--install-assoc`/`--uninstall-assoc`）齐全；头部状态更新为 ✅ Completed（原"4/5 verified, 1/5 needs Explorer visual check"，图标渲染已在实际使用中验证）
  - **AGENTS.md 图标描述修正**：L242 原写"Icons via `shell32.dll,3`"→ 实际两项目 `ShellIntegration.Menu.cs` 均用 `GetMenuIconPath()` 从输出目录 `Resources\MenuIcons\*.ico` 读取（Open/ExtractHere/ExtractSmart/ExtractToNamed/ExtractTo/CompressSeparate/CompressCombined/CompressDialog 8 个映射，无 shell32.dll 引用）
  - 涉及文件：`.omo/plans/avalonia-shell-com-integration.md`、`AGENTS.md`
**2026-08-06** — 拖拽预览弹窗实施设计确认（独立 Win32 弹窗跟随鼠标 + 预取式渲染 + 双阈值降级）
  - **背景**：预览弹窗需求明确为「完整目录树 + 拖拽过程中持续可见」；现有 `DragPreviewBitmapBuilder`（预渲染 ResultTreeView 位图）与 `OverlayController.SetPreview` 两端代码已完成但 0 调用者，仅缺接线与形态决策
  - **决策**：排除三条候选路线——主窗口覆盖预览（`DoDragDrop` 阻塞 UI 线程期间不可见/不可更新）、合成进覆盖层（现有槽位是 60×60 缩略图级，装不下完整树且遮挡目标窗口）、文字摘要（信息量不足）；选定**独立 Win32 弹窗跟随鼠标**（复用 OverlayController 后台线程 + `UpdateLayeredWindow` 模式）
  - **关键约束**：`RenderTargetBitmap.Render` 必须在 UI 线程、`DoDragDrop` 同步阻塞 UI 线程 → 预览渲染必须在拖拽启动前完成，拖拽启动后无法补渲染；据此修正时序为「PointerPressed 预取渲染 → 超阈值检查 → 未完成等待至 250ms 上限（显示「构建中」占位）→ 超时强制降级纯摘要立即启动」
  - **规格**：460×680、鼠标右下 20px 偏移、出屏自动翻转、摘要栏；双阈值降级（≤300 文件完整树 <100ms；301–2000 前 2 层 + 摘要 <250ms；>2000 纯摘要即时）
  - **文档**：`drag-drop-direct-extract.md` 新增「预览弹窗实施补充（2026-08-06）」章节（决策背景/现状盘点/时序图/降级表/任务清单/DoD 补充）+ 头部状态与决策记录同步；`docs/PLAN.md` 拖拽条目追加 2026-08-06 说明（规则 1）
**2026-08-05** — 文件列表列宽可拖拽调整 + 列状态持久化（WPF 功能补齐）
  - **启用拖拽**：`FileListGrid` 加 `CanUserResizeColumns="True"`——Avalonia 12 DataGrid 该属性默认 `false`（源码核实 `Register<DataGrid, bool>` 未传默认值，`DATAGRID_defaultCanUserResizeColumns=true` 为移植遗留的未使用常量），与 WPF 默认 `true` 相反，必须显式开启
  - **名称列像素化**：`Width="*"` → `Width="250" MinWidth="120" MaxWidth="800"`——源码核实 Star sizing 下最后可见列不可拖（`CanResizeColumn` 对 `LastVisibleColumn` 返回 false），像素化后 6 列全部可拖；其余列补 `MinWidth/MaxWidth`（大小 60/400、压缩后 60/400、比率 60/300、日期 80/400），拖拽结果受列级 Min/Max 强制约束，均对齐 WPF
  - **持久化**：`WindowStateManager` 扩展 `ColumnStates`（`ColumnId=SortMemberPath`/`Width`/`Visible`/`DisplayIndex`），与 WPF window.json 的 ColumnStates 结构双向兼容（未知字段忽略、无匹配列跳过）；`MainWindow` 构造时 `ApplyColumnStates` 恢复、`Closing` 时 `CaptureColumnStates` 保存；名称列强制不可隐藏；图标列（无 SortMemberPath）不参与
  - **端到端验证**：写入 WPF 格式 window.json（含 TreeColumnWidth/Crc32/IsEncrypted 等 Avalonia 无字段）→ 启动恢复 5 列宽 → WM_CLOSE 正常关闭回写一致；Crc32/IsEncrypted 正确跳过；构建 0 errors
**2026-08-05** — 压缩设置对话框高级选项仅本次压缩生效（不再污染设置窗口默认值）
  - **根因**：`CompressSettingsWindow` 关闭时 `SaveFormatOptionsToSettings()` 将 12 项高级选项写回 `AppSettings` 并 `Save()`；设置窗口读取同一 AppSettings → 对话框修改泄漏为全局默认值（写回是为了让 request 构建点读到值，代价是被持久化）
  - **方案 A**：删除写回方法，改 `SnapshotFormatOptionsToViewModel()` 关闭时快照到对话框自己的 `CompressSettingsViewModel`（8 项面板选项 + 分卷）；`CompressSettingsViewModel` 新增 8 个高级选项属性（FileNameEncoding/ZipCompressionMethod/SevenZipCompressionMethod/SevenZipSolid/SevenZipSolidBlockSize/SevenZipDictionarySize/SevenZipNumFastBytes/SevenZipMatchFinder），构造函数从 AppSettings 读默认值——对话框下次打开仍预填设置窗口默认值
  - **request 构建改从 VM 读取**：`ExecuteCompressFromSettings`（应用内）与 `ShowCompressDialogAndRun`（CLI `--compress`）高级选项不再经 AppSettings 中转；`MainWindow` 对话框回调补复制全部高级选项 + 分卷字段（`SelectedSplitSizeOption`/`CustomSplitSizeText`）
  - **顺带修复**：① CLI `--compress` 入口 request 此前缺全部高级选项与分卷（对话框里改了不生效），现补齐并显式调用快照（该入口覆盖了窗口内部 CloseAction）；② 应用内路径分卷字段从不复制导致 `cvm.SplitSize` 恒为 0（对话框分卷选择丢失）；③ VM 构造器此前未从设置加载 `ZipEncryptionMethod`/`SevenZipEncryptHeaders`（对话框显示与设置窗口不一致）
  - **测试**：`CompressSettingsViewModelTests` 新增构造器镜像 AppSettings + 高级选项可写读回；构建 0 errors、41 通过（2 跳过为既有 IconProvider）
**2026-08-05** — 解压路径统一为单一事实源（`ExtractPathResolver`）+ ExtractSettings 文件过滤接入实际解压
  - **问题根因**：「解压选择文件到」实际解压按 `ExtractPreserveFullPath` 裁剪路径，但 `ResultPreviewService.BuildExtractPreview` 恒按「保留完整路径」建树 → 预览树与实际落盘不一致
  - **核心改造**：新增 Core `ExtractPathResolver`（`TrimCurrentFolderPrefix`/`ResolveRelativePath`/`ResolveAll`，语义与解压侧历史逻辑逐字一致），预览树与实际解压共用同一路径计算，从结构上杜绝不一致；`BuildExtractPreview` 新增 `preserveFullPath`（默认 `true`）/`currentFolder`（默认 `""`）参数，恶意路径条目逐条 try-catch 跳过（解压侧保持抛异常整批失败）
  - **Select 链路闭环**：`CustomFilePickerDialog.ShowExtractFolderAsync` 贯穿 `currentFolder`+`preserveFullPath`，`MainWindowViewModel.ExtractSelectedTo` 把 `CurrentFolder`+设置同时传给预览与实际解压，输入相同故结果必然一致
  - **文件过滤补全**：Avalonia 版 `ExtractSettingsWindow` 过滤后 `MainWindowViewModel.ExtractArchive` 在 `FilteredEntryKeys` 非空时改走 `engine.ExtractEntriesAsync` 只解压匹配项（此前预览灰显过滤项但实际全量解压——与 WPF 版行为对齐）
  - **测试**：新增 `tests/MantisZip.Tests/ExtractPathResolverTests.cs` 12 项全过；Avalonia 构建 0 errors；Avalonia 测试 41/41 通过（2 跳过）
  - **文档**：AGENTS.md 新增「Extract path resolution」契约小节 + Services 列表补 `SelectedItemsExtractService`；result-preview-panel.md 补「预览=实际一致性」说明
**2026-08-05** — 进度窗口全面对齐 WPF：批处理列表始终可见 + 暂停真实生效 + 完成态/钉住 + CLI 解压/压缩全程进度窗口 + `--compress` 对话框修复
  - **批处理文件列表始终可见**：`ProgressWindow.axaml` 移除 `IsVisible="False"`（单文件操作也显示列表）；`MainWindowViewModel.RunWithProgress` 签名扩展为 `(title, filePaths, operation)`，11 个调用点传入列表项（解压=压缩包路径、压缩=输出路径、测试=条目名）；新增 `BatchStatusReporter` 回调把引擎 `onItemStatus` 逐项状态接到 `SetCurrentBatchItem`/`UpdateBatchItemStatus`；`InitBatchMode` 不再覆盖 WindowTitle（标题由调用方传入）
  - **暂停真实生效**：`RunWithProgress`/拖拽解压/CLI 解压/压缩的进度经 `CreatePauseAwareProgress` 嵌套包装，暂停事件真实阻断操作（此前多路径直接 `CreateBackgroundProgress` 导致暂停键无效果）
  - **完成态与 📌 钉住**：`RunWithProgress` 成功路径 `SetComplete` + `AutoCloseOrWaitAsync(0, Close)`（尊重 KeepOpenOnComplete，对齐 WPF MainWindow.Menu.cs）；`CompressWithProgress` 重写结尾四分支——成功 `SetComplete` + `AutoCloseOrWaitAsync(2500, Shutdown)`、部分失败 `result.Failed>0` → `SetErrorSummary`+`CompleteWithErrors`+等待手动关闭、异常 → `UpdateBatchItemStatus(Failed)`+错误汇总+等待手动关闭、取消 → 关窗+退出；移除内部 `Task.Delay(1500)`
  - **CLI 解压进度窗口**：新增 `RunCliExtractWithProgressAsync`（对齐 WPF HandleExtractBatchCore）——CLI 解压（`--extract`/`--extract-smart` 等 5 个分发点）全程显示 ProgressWindow（列表+逐项状态+暂停/取消），成功 2.5s 自动关闭、`ExtractResult.HasFailures` 显示错误汇总等待手动关闭、`UnauthorizedAccessException` 关闭窗口后走提权流程；`WaitForWindowCloseAsync` helper 复用
  - **`--compress` 对话框修复（3 层 bug，实测暴露）**：① `ShowCompressDialogAndRun` 非阻塞 `dlg.Show()` + `finally { desktop.Shutdown(); }` 导致对话框出现即被杀死 → 改 `Closed` 事件 + `compressStarted` 标志（对齐 WPF `win.Closed += Shutdown`）；② `CompressSettingsViewModel` 构造函数在挂载 `CollectionChanged` 前添加路径，`TryAutoFillOutputPath()` 永不触发 → 构造函数末尾显式调用（对齐 WPF ShowCompressWindow 自动填充，CLI `--compress` 依赖此逻辑，此前 OutputPath 为空直接报错）；③ `HandleCompress` 设置 `ShutdownMode.OnExplicitShutdown`（对话框关闭触发默认 OnLastWindowClose 会在压缩开始前杀死进程——日志证实 ZipEngine 已进入但无完成记录）
  - **`--compress-separate` IPC 期间进度窗口**：管道收集期立即显示 ProgressWindow（`InitBatchMode` 预填首个实例路径 + `App_CompressCollecting` 收集提示），取消同步终止管道；`CompressWithProgress` 支持复用现有窗口
  - **实测验证**（UI Automation 驱动真实进程）：`--extract`/`--extract-smart`/`--compress-quick`/`--compress-separate`/`--compress-combined` 全部退出码 0、产物正确；失败路径（损坏 zip）不自动退出等待手动关闭；`--compress` 对话框→点击开始压缩→生成正确 zip→自动关闭→退出；取消路径正常退出
  - 本地化：新增 `App_CompressCollecting`（zh/en 成对）；构建 0 errors 0 warnings；Core 253 测试通过；Avalonia 41 通过（2 跳过）
**2026-08-05** — 文件选择器右栏面板宽度可拖拽调整 + 持久化（PickItems / ExtractFolder）
  - **根因**：`PickItemsPanel`/`ExtractFolderPanel` 显式 `Width="260"` + 所在列 `Auto`——显式 Width 覆盖 Stretch，面板不随 `RightSplitter` 拖拽变化（表现为"宽度固定拖不动"）
  - **修复**：面板去掉固定 `Width`，改 `MinWidth="200" MaxWidth="800"`（Stretch 填满列 → 拖拽实时跟随）；Row 1 Grid 命名 `BrowserGrid` 并把 `ColumnDefinitions` 拆为显式元素
  - **拖拽范围约束**：显示面板的模式（PickItems/ExtractFolder）在构造时给 `ColumnDefinition[4]` 设 `MinWidth=200 MaxWidth=800`（GridSplitter 尊重列级约束）；其余模式列保持 `Auto` 且列级 Min=0——避免 Avalonia issue #5323（列级 MinWidth 导致面板隐藏时列不塌缩，OpenFile/SaveFile 布局被挤）
  - **持久化**：`AppSettings` 新增 `PickItemsPanelWidth`/`ExtractFolderPanelWidth`（两模式各自记忆，0=默认 260）；构造恢复（[200,800] 外回退 260）、`OnClosing` 保存列实际像素宽（超界防御跳过）
  - **Avalonia 适配**：`ColumnDefinition` 的 `x:Name` 不生成字段（CS0103），改 `BrowserGrid.ColumnDefinitions[4]` 索引访问（对齐 `PreviewPanel` 先例）；`GridLength.IsPixel` 在 Avalonia 为 `IsAbsolute`
  - 验证：构建 0 errors、Avalonia 测试 43 通过 / 2 跳过（既有 IconProvider）
**2026-08-05** — 文件列表双击文件打开：提取临时目录 + 系统默认程序（WPF 功能补齐）
  - **根因**：`FileListGrid_DoubleTapped` 只处理目录导航（`NavigateToFolderPath`），文件双击分支缺失——双击文件"没效果"。功能未从 WPF 移植。
  - **移植**：`MainWindowViewModel` 新增 `OpenEntryWithDefaultAppAsync`，对齐 WPF `DoubleClickOpenFileAsync`：① 阈值 `DoubleClickOpenThreshold`（0=禁用，默认 10MB）；② 格式检查（Tar/GZip/ISO 不支持单项提取 → 提示）；③ 密码检查（`_hasEncryptedArchive` 且无密码 → 提示）；④ 超过阈值弹确认框；⑤ 提取到 `%TEMP%\MantisZip\OpenWith\{GUID}\`（独立于预览临时目录）；⑥ ≥1MB 走 `RunWithProgress` 进度窗口；⑦ `ArchiveEntryExtractor.ExtractEntryAsync` + `Process.Start(UseShellExecute)` 默认程序打开；⑧ 失败/取消清理临时目录
  - **View**：`FileListGrid_DoubleTapped` 改为 async void，文件分支调用 VM 方法
  - **本地化**：新增 `Main_DoubleClickFormatNotSupported`/`Main_DoubleClickOpenConfirm`/`Main_DoubleClickPasswordNeeded`/`Main_Status_DoubleClickOpened`/`Main_Status_ExtractFailed`/`App_ConfirmTitle`（zh/en，文案对齐 WPF）
  - **验证**：构建 0 errors、Avalonia 测试 43 通过 / 2 跳过（既有 IconProvider）
**2026-08-04** — 设置窗口「压缩」tab 拆分为「通用 / 格式」两个子 tab
  - **结构重构**：「压缩」tab 由单层 `ScrollViewer` 改为嵌套 `TabControl`（`TabStripPlacement="Top"`，样式对齐「预览」tab 子 tab）；「通用」子 tab 承载 默认格式/压缩级别/选项，「格式」子 tab 承载 ZIP 默认选项 + 7z 默认选项，各自独立滚动
  - **本地化补全**：压缩 tab 内 13 处硬编码中文全部替换为 i18n 绑定；新增 15 个 key（`Settings_Compress_Tab_General`/`Settings_Compress_Tab_Format` + `Settings_Compress_Options` + `Settings_Zip_*` ×4 + `Settings_SevenZip_*` ×8），zh/en 双语；`SettingsWindowViewModel` 新增 15 个本地化属性并注册语言切换通知
  - 构建 0 errors
**2026-08-04** — 硬编码文案本地化清扫（Avalonia 全项目）
  - **预览子系统**：`PreviewViewModel` 约 45 处硬编码中文全部替换为 i18n（PE 元数据 `Preview_Pe_Subtitle`/`Preview_Pe_*`、各格式 `PreviewHeaderText`（Image/Ico/Gif/Svg/Font/Audio/Sqlite/Iso/Torrent/Video）、`ShowUnsupported` 变体、doc 消息（DocxEmpty/NoOutline/TooLarge/Failed、XlsxEmpty/Protected/Failed、PptxSlideHeader/SlideEmpty/ParseFailed/Failed）、Pdf open/parse、Torrent「是」→`MsgBox_Yes`、Video parse）；新增 `LocalizedStrings` 字典 + `UpdateLocalizedStrings()` + `OnCultureChanged` 订阅，供 `Preview_Ligature`/`Preview_FileListLabel`/`Preview_OutlineLabel` 三项绑定；新增 `LoadingFileDisplay` 计算属性（`Preview_LoadingFile` 格式，含文件名，culture 变更时刷新）
  - **元数据渲染**：`MetadataRenderEngine`（`GetTypeDisplayName`）与 `MetadataPanelSettingsViewModel` 两处 13/14 分支的硬编码 fallback switch 删除，统一走 `Metadata_Type_*` key + `Metadata_FormatInfo` 兜底；补 `Metadata_Type_common`（文件信息/File Info）key
  - **打开/解压错误**：`ArchiveService` 3 处（`Status_UnsupportedFormat`/`Status_OpenArchiveFailed`/`Error_ArchiveEncrypted`）、`SelectedItemsExtractService` `Error_UnsupportedArchiveFormat`
  - **XAML 全窗本地化**：`SettingsWindow.axaml` 11 处（4 tab 头 + 4 节标题 + 2 coming-soon + 元数据面板 tab 头）绑定 + `SettingsWindowViewModel` 新增 11 属性并扩展 `OnCultureChanged`；`MainWindow.axaml` 收藏夹/图标测试标题；`AboutWindow.axaml` 10 个依赖库用途（`AboutDep*`）；`AddAssocDialog` 整窗（标题/提示/取消/确定）；`AppMessageBox` OK 按钮（新增 `OkText`）；`DonationDialog` 爱发电/Polar 两平台按钮（`Donate_Platform_*`）；`ResultTreeView` 加载文案（`LoadingText` 自绑定）；`PreviewPanel.axaml` 连字/文件列表/文档大纲 + 加载中
  - **杂项**：`ExtractSettingsWindow` 统计格式化 `Extract_FilterStatsFormat`、`DragPreviewBitmapBuilder` `Drag_FileCount`（改 `{0} — {1} 个文件`）、`ShellIntegration.Assoc` 无处理器 `Settings_Assoc_CurrentHandler_None`（2 处）、`MainWindow` 选择文件标题 `Main_SelectFilesTitle`、`CompressSettingsWindow` `Compress_HidePassword`、`App.axaml` CLI 标题/状态（`Cli_Compress`/`Cli_QuickCompress`/`Cli_BatchCompress`/`Cli_CombinedCompress`/`Cli_StatusFailed`/`Cli_StatusDone`）、格式冲突警告 `Preview_FormatConflictWarn`
  - **i18n key**：新增 key 计入后 zh/en 各 **1013 key、完全同步**（UTF-8 无 BOM、CRLF、未排序、文件头插入）
  - **防复发**：`AGENTS.md` 新增「规则 9：新增 UI 文案必须走本地化（禁止硬编码）」，列出三种本地化模式 + key 成对同步规范 + 自检要求 + 4 类豁免（开发诊断工具/启发式逻辑/内容数据/日志）
  - 构建 0 errors 0 warnings / Avalonia 测试 40 通过（2 skip）
**2026-08-04** — 主题三态化（跟随系统 / 亮色 / 暗色）+ 菜单显示当前主题
  - **问题根因**：Avalonia 版实际上「永远跟随系统」，设置里的亮/暗保存到 `AppSettings.Theme` 但从未被任何代码读取（死配置）；菜单「切换主题」只临时替换 `MergedDictionaries[0]`、不写回设置、未设 `RequestedThemeVariant`（Fluent 控件样式也不跟随切换）
  - **三态改造**：`AppSettings.Theme` 值域扩展为 `System`/`Light`/`Dark`（默认 `System`）；`App.axaml.cs` `ApplySystemTheme()` 重构为读设置的 `ApplyTheme()`（System 才查系统，Light/Dark 直接应用）+ 新增 `RefreshTheme()` 供设置窗口保存后立即生效；`ColorValuesChanged` 仅在 System 模式响应系统主题变化
  - **设置窗口**：`SettingsWindowViewModel` `ThemeOptions` 新增「跟随系统」项 + `AppearanceThemeSystemText` 本地化属性；`SettingsWindow.axaml.cs` 保存后调 `App.RefreshTheme()`（无需重启）
  - **菜单**：`MainWindowViewModel.ToggleTheme()` 改为三态循环 System→Light→Dark，写回设置并 `Save()`，补上漏设的 `RequestedThemeVariant`；菜单项文本动态显示当前主题（`Menu_ToggleThemeFormat`，如「切换颜色模式：跟随系统」），切换后与设置窗口关闭后均即时刷新
  - **暗色判定**：`MarkdownPreviewBuilder` 三处 `settings.Theme == "Dark"` 改为 `RequestedThemeVariant`（避免漏判 `"System"`）
  - **WPF 防御**：`MantisZip.UI/App.xaml.cs` `ApplyTheme()` 入口将 `"System"` 回退 `"Light"`——两版共享 `settings.json`，防止 Avalonia 写入 `"System"` 后 WPF 加载不存在的 `Themes/System.xaml` 崩溃（WPF 版未加跟随系统功能，按决策保留）
  - 本地化新增 key：`Settings_Appearance_Theme_System` + `Menu_ToggleThemeFormat`（zh/en 成对）；en 的 `Menu_ToggleTheme` 由 "Toggle Dark Theme" 改为通用 "Toggle Theme"
  - 构建 0 errors / Avalonia 测试通过 / 改动文件 lsp 无错误
**2026-08-04** — SVG 预览永久加载修复 + headless 回归测试（测试项目迁移 xunit v3）
  - **Bug 修复**：`PreviewViewModel.ShowSvg` 成功渲染后从未设置 `PreviewType = PreviewType.Svg`，导致加载遮罩永不关闭（`OnPreviewTypeChanged` 仅在 `PreviewType != None` 时清除 `IsLoadingPreview`）——预览 SVG 文件会一直显示加载动画
  - **同类问题审计**：逐一核对 Avalonia `PreviewViewModel` 全部 22 个 `Show*` 方法，唯一缺失 `PreviewType` 赋值的是 `ShowSvg`；分发路径（`MainWindowViewModel.ShowPreviewAsync` switch 全覆盖）与 WPF 遗留版（`finally { HidePreviewLoading(); }` 结构免疫）均无同类问题
  - **回归测试**：新增 `PreviewViewModelTests` + `TestAppBuilder`（headless `AppBuilder` + `[assembly: AvaloniaTestApplication]`），用例验证 `ShowSvg` 后 `PreviewType==Svg`、`!IsLoadingPreview`、`IsSvgVisible`、`PreviewImage!=null`
  - **测试项目迁移**：`Avalonia.Headless.XUnit` 12.0.4 仅支持 xunit v3，与既有 xunit 2.9.2 冲突（CS0433）→ 迁移 `xunit.v3` 3.2.2 + `xunit.runner.visualstudio` 3.1.0；v12 headless 用 `[AvaloniaFact]`（替代 8.x `[AvaloniaTest]`），既有测试代码零改动
  - 验证：Avalonia 构建 0 errors / Avalonia 测试 41 通过（2 skip，均为既有显式 Skip）
**2026-08-04** — 文件选择器地址栏新增「添加到收藏」入口
  - **入口**：`CustomFilePickerDialog` 地址栏输入框右侧新增 ⭐ 按钮（复用 `IconStar` 资源，主题样式对齐导航按钮），点击弹 `AddFavoriteDialog`（预填当前目录名+路径）确认后经 `FavoritePathManager.Add` 写入收藏
  - **联动**：收藏后速选面板 `RefreshSources()` 立即刷新并高亮当前目录；`UpdateFavoriteButtonState()` 随导航同步——当前目录已在收藏（含桌面/文档/下载系统路径）时按钮置灰 + ToolTip「已在收藏夹」
  - **本地化**：新增 `Picker_AddFavorite` / `Picker_AlreadyFavorite`（zh/en 双语）；`QuickPathControl` 保持纯速选职责未改动
  - 构建 0 errors
**2026-08-04** — 列选择菜单切换图标与主菜单 ToggleIconBox 样式对齐 + AGENTS.md 全局类样式约定补全
  - **切换图标对齐**：`ColumnHeaderContextMenu_Opening` 的列可见性菜单项图标由 `MenuItem.Icon` 槽位 CheckBox 改为与主菜单切换项同构的 `Border.ToggleIconBox`（继承 App.axaml 全局样式：20×20、圆角 3、边框 1.5、背景过渡动画）+ 12×12 `PathIcon`（几何取自列标题自身，保证与列头图标一致）；`Background` 用 `BoolToToggleBgBrushConverter`（可见 → `ThemeToggleBrush` 强调色底，隐藏 → 透明空心）
  - **放置位置对齐**：切换盒与文字改放 `MenuItem.Header` 的 `StackPanel`（`Spacing` 解析 `SpacingXxs` 紧凑度资源，新增 `GetSpacingXxs` helper），不再放 Icon 槽位——与主菜单 4 处切换项（MainWindow.axaml:217-269）逐项一致
  - **AGENTS.md 规则 4 补全**：新增「Avalonia 全局类样式」小节，文档化 App.axaml 定义的 6 个类（`ToolbarButton`/`ToolbarIcon`/`ToolbarButtonIcon`/`ToolbarButtonLabel`/`compactTab`/`ToggleIconBox`）+ 两条注意（PathIcon 不继承 Foreground、全局 TextBlock 不设 Foreground 以保护 emoji）
  - 构建 0 errors
**2026-08-04** — 字体预览空白修复（自定义样本文本含中文标签前缀时整行被 CJK 过滤删除）
  - **根因**：`RenderFontPreview` 对不支持 CJK 的字体按「整行」过滤——行内含任一汉字即整行删除。自定义样本文本每行带中文标签（英文：/数字：/汉字：…）时全部行被删 → 样本文本变空字符串
  - **连字路径异常**：空样本文本拆出的空行经 HarfBuzz shaping 得 `glyphCount=0`，`SKTextBlobBuilder.Build()` 返回 null → `SKCanvas.DrawText(null)` 抛 `ArgumentNullException("text")`（日志 `[FONT] SkiaSharp render failed: Value cannot be null. (Parameter 'text')`）
  - **无连字路径**：空字符串 `DrawText("")` 不抛异常，安静渲染空白位图（BitcountGridDouble 表现）
  - **A 根因修复**：CJK 过滤改按字符过滤（仅剔除 CJK Unified/Symbols/Fullwidth/Radicals，保留英文/数字/符号/emoji 含 surrogate pair）；过滤结果为空时回退默认英文样本文本
  - **B 防御修复**：HarfBuzz 路径 `glyphCount==0` 跳过绘制仅推进行距；`Build()` 返回 null 时同样跳过
  - **C 健壮性**：渲染失败回退的 `TextContent` 改用原始（未过滤）样本文本，不再显示空文本
  - 复现验证：用户真实样本文本 × 3 字体 × 2 路径全部正常渲染；构建 0 errors；核心测试 241/241 通过
**2026-08-03** — 默认路径优先级 context 补充 — 主窗口「打开/浏览」入口也传入场景路径（当前压缩包所在目录）
  - 修复上一轮遗漏：压缩设置入口已传 context，但主窗口 `OpenFileDialogAsync`（打开压缩包/浏览）仍传 null，导致经主窗口打开选择器时 context 来源恒为空。现改为将当前已打开压缩包的所在目录（`CurrentArchivePath` 的父目录）作为场景路径初值传入，无当前存档时退回优先级链其它来源
  - 构建 0 errors / Avalonia 测试 35 通过 / lsp 干净
**2026-08-03** — 默认路径优先级缺陷修复 — 「资源管理器路径」现返回最近打开窗口、「场景路径」现由第一源路径推导目录
  - **explorer 来源失效（Core）**：`ExplorerWindowTracker.GetActiveExplorerPath()` 原要求资源管理器窗口为前台活动窗口（`IsActive`），但 MantisZip 打开 picker 时前台是 MantisZip 自己 → 该来源永远返回 null。改为「优先活动窗口，否则返回枚举到的第一个资源管理器窗口」，使该来源在对话框场景下实际可用（WPF 复用同一函数同步受益）
  - **context 来源失效（Avalonia）**：压缩设置「添加文件/文件夹」原来 `ShowOpenItemsAsync(this)` 不传 `initialPath`，context 场景路径无源而跳过。改为从第一个源路径推导目录（文件→所在目录，目录→本身）作为 `initialPath` 传入
  - 构建 0 errors / Avalonia 测试 35 通过 / lsp 干净
**2026-08-03** — 默认路径优先级功能 — 文件选择器初始路径可自定义排序来源（context/explorer/recent/custom）+ 手动路径
  - **AppSettings（Task 1）**：新增 `DefaultPathOrder`（`List<string>`，默认 `["context","explorer","recent","custom"]`）+ `CustomDefaultPath`（手动路径值，留空跳过）
  - **CustomFilePickerDialog 解析链（Task 2）**：`ResolveInitialPath` 改从 `DefaultPathOrder` 顺序逐个尝试第一个可用来源（context→场景相关路径、explorer→当前资源管理器窗口、recent→最近使用路径、custom→`CustomDefaultPath`），全部不可用则桌面兜底；新增 `ResolveContextPath`/`ResolveCustomPath` 帮助函数
  - **设置 UI（Task 3–4）**：新增 `PathPriorityItemModel`（Kind/DisplayName/CanMoveUp/CanMoveDown）；`SettingsWindowViewModel` 增 `PathPriorityItems` 集合 + `MovePathUp/Down` RelayCommand + `CustomPath`（加载/保存/语言切换刷新）；设置窗口「高级」Tab 新增「默认路径优先级」分组（↑↓ 排序 ItemsControl + 桌面兜底说明 + 手动路径 TextBox + 提示文案）
  - **本地化（Task 5）**：新增 7 key（`Settings_DefaultPath_GroupHeader/Context/Explorer/Recent/Custom/DesktopRow/Hint`）zh/en 双语
  - 构建 0 errors / Avalonia 测试 35 通过（Core 测试受 Explorer.exe 锁定 ShellExt.dll 的既有环境阻塞，自身编译 0 错误）
  - ⏳ 手动验收待做：设置里 ↑↓ 重排并保存后重新打开校验持久化；语言切换后排序项名称刷新
**2026-08-03** — 设置窗口自定义路径 QuickPath — 「手动路径」输入框旁加快捷路径选择浮层
  - **QuickPath 浮层**：`SettingsWindow`「高级」Tab 默认路径优先级分组内，自定义路径 TextBox 右侧加文件夹图标按钮，点击弹出 `QuickPathControl`（全部来源：收藏/历史/窗口/目录树），选中路径写回 `CustomPath` 并关闭；复用 CompressSettings 的「PointerPressed tunnel 手动 light-dismiss」交互模式；ToolTip 本地化（`QuickPath_Title`）
  - 构建 0 errors / Avalonia 测试 35 通过 / lsp 干净
**2026-08-03** — 全新 QuickPathPicker 自包含可复用路径速选控件（已完成：控件 + 三宿主全部集成）
  - **QuickPathPicker 控件**（`Controls/QuickPathPicker.axaml`）：URL 路径输入框（AutoCompleteBox，复用 CustomFilePicker 补全逻辑：历史匹配 + 父目录枚举）+ ⭐🕐🪟 三单 Tab 快捷浮层（复用 `QuickPathControl.SingleTab`+`ApplySingleTabMode`，无目录树）+ 📁 浏览按钮；内置 PointerPressed tunnel light-dismiss；控件永远只收目录——浏览/输入选到文件自动收敛为父目录（`CoerceToDirectory` 纯函数，TDD 覆盖），文件名归其它控件职责
  - **公共 API**：`Path` StyledProperty（TwoWay 双向绑定）+ 可注入 `BrowseAction(Func<Window?, string?, Task<string?>>?)`（默认内置纯目录选择 `ShowFolderAsync`），浏览差异经注入委托解决
  - **本地化**：新增 1 key `QuickPath_Browse`（zh/en）；⭐🕐🪟 ToolTip 复用既有 `QuickPath_Tab*`
  - **宿主集成（全部完成）**：
    - `SettingsWindow`：替换手动 TextBox+📁 → `<QuickPathPicker Path="{Binding CustomPath}" />`，默认零配置
    - `CompressSettingsWindow`：替换 Output 区 StackPanel（输出目录 TextBox + 快捷按钮行）+ 3 个 Popup → `<QuickPathPicker Path="{Binding OutputDirectory}" />`；注入 `OutputPathPicker.BrowseAction`（保存对话框 + 格式联动，拆目录/文件名，文件名仍写回独立 `OutputFileName`）；删除全部旧处理器（Quick*_Click / OutputPathControl_PathSelected / CloseOutputPopups / SyncOutputPathControl）
    - `ExtractSettingsWindow`：替换目标路径 TextBox+Browse+快捷按钮行+3 个 Popup → `<QuickPathPicker Path="{Binding DestinationPath}" />`；注入 `DestinationPicker.BrowseAction`（解压模式文件夹对话框 `ShowExtractFolderAsync`）；删除旧处理器（Quick*_Click / DestPathControl_PathSelected / CloseDestPopups / BrowsePath_Click / QuickBrowseButton_Click）
  - **净删除**：Compress/Extract 两窗口 AXAML 大幅精简（各 -130 余行），code-behind 冗余处理器删除
  - 测试：新增 `QuickPathPickerDirectoryNormalizationTests`（5 归一化用例，纯 temp 目录不依赖真实文件）；Avalonia 测试 42 通过（40+2 skip）/ 构建 0 errors / lsp 干净
**2026-08-03** — 目录行聚合显示（大小=子树和 / 日期=最新文件 / 压缩后大小按格式可用性 / 压缩率方案 A）
  - **目录聚合**：`PopulateEntries` 基于过滤后 `filteredSource` 调用 Core `ComputeDirectoryStats`，目录行应用聚合——大小 = 子树所有文件之和、日期 = 子树最新文件时间、压缩后大小 = 子树和（zip 等可得格式）
  - **派生属性重构**（`ArchiveItemModel`）：`SizeDisplay`/`LastModifiedDisplay`/`CompressedSizeDisplay` 由一次性字符串字段改为派生计算属性 + `[NotifyPropertyChangedFor]` 联动，设置 `Size`/`LastModified` 即自动刷新；`CompressionRatio` 同样改派生属性（目录聚合后自动重算）
  - **压缩后大小可用性**：新增 `CompressedSizeAvailable` 标志（zip/iso/.tar 可用；7z/rar/.tgz/.gz 不可用），不可用时文件与目录的压缩后大小列显示空（对齐 WPF `CompressedDisplayMode.Unavailable`）
  - **压缩率列（方案 A）**：移除 `RatioDisplay` 的 `IsDirectory` 门控，目录显示聚合压缩率；不可用格式下目录/文件压缩率一律空；`RatioSort` 保留目录 → -1 排序
  - 行为变化：7z 等格式文件行的压缩后大小由 `0 B` → 空、压缩率由 `0.0%` → 空；`LastModified=MinValue` 文件日期列由 `0001-01-01` → 空
  - 验证：Avalonia 构建 0 errors / Avalonia 测试 40 通过（2 skip）/ Core 241 通过（含 5 个 `ComputeDirectoryStats` 新用例）
**2026-08-03** — 结果预览面板计划文档与实际实现对齐（`result-preview-panel.md` 重写为完成态）
  - **文档重写**：`.omo/plans/result-preview-panel.md` 由「待实现方案」改为「已完成」记录：实际布局（三列 Grid + 工具栏/摘要栏/树三行）、实际变更范围（复用 CustomFilePickerDialog、DragPreviewBitmapBuilder、PreviewTreeConverters、主题适配）、详细设计（PreviewTreeNode 实际属性、ResultTreeView 7 个 StyledProperty + 显示规则顺序、ResultPreviewService 无概念容器结构、窗口联动方式、3 处复用场景）
  - **PLAN.md 同步**：移除已完成任务行「解压/压缩结果预览面板」（原 6 项待做中 5 项已实现），三个未实现项保留为 P2 待实施行
  - **三个遗留项（后续可做）**：① 解压多压缩包按来源目录分组（当前 `GetAllRawItems()` 合并平铺）；② 截断占位符点击就地展开（当前静态"…"文本）；③ 快速/完整冲突检测双模式（当前固定全量 `checkExists`）
  - **i18n 清理**：`ResultTreeView` 5 处硬编码中文 ToolTip 全部本地化（复用 `Tree_ExpandAll`，新增 `Preview_Result_FileCount/DirInfo/ConflictCount/FileExists`，移除未用 `Preview_Result_Title`）；冲突计数/文件计数/目录统计文本改用 i18n key
  - 构建 0 errors
**2026-08-03** — 文件列表右键菜单「解压选中项」整合为「解压选中项到…」直接文件选择器
  - **行为变更**：右键菜单删除「解压选中项」（原弹 `ExtractSettingsWindow`）；「解压选中项到…」改为直接弹 `CustomFilePickerDialog.ShowExtractFolderAsync`（ExtractFolder 模式：选目录 + 底部实时解压冲突预览），初始路径预设为 `压缩包所在目录\压缩包同名文件夹`（同名文件夹不存在时由 `ResolveInitialPath` 自动降级到父目录）
  - **解压默认值**：选完路径直接解压，冲突策略用 `AppSettings.FileConflictAction`、打开文件夹用 `AppSettings.OpenFolderAfterExtract`（与 `--extract` CLI 一致）
  - **工具栏联动**：工具栏导出按钮由 `ExtractSelectedCommand` 改绑 `ExtractSelectedToCommand`（ToolTip 同步）；删除 `ExtractSelected` 命令及 `Ctx_ExtractSelected`/`Tooltip_ExtractSelected` key，新增 `Tooltip_ExtractSelectedTo`（zh/en 双语）
  - **解耦**：`MainWindowViewModel` 新增 `ShowExtractFolderPicker` 回调委托（`Func<IReadOnlyList<ArchiveItem>, string?, Task<string?>>`），由 `MainWindow.axaml.cs` 注入 `CustomFilePickerDialog.ShowExtractFolderAsync`
  - 构建 0 errors
**2026-08-03** — 拖拽解压与「解压选中项」流程统一（[drag-extract-unify.md](.omo/plans/已完成/drag-extract-unify.md)）
  - **统一解压流程**：新建 `SelectedItemsExtractService`（Services/）统一「拿到输出路径后」的解压动作；右键「解压选中项到…/到此处」与拖拽解压差异仅剩获取输出路径的方式（文件选择器 vs 目标检测）；统一引擎批量通道（一次开包）+ `pathOverrides` 路径计算 + 统一 `ArchiveOptions` 冲突处理
  - **拖拽路径语义改与右键一致**：删除 `DragDropItemExpander.GetExtractPath`（选中目录锚点），路径计算统一走 `ExtractPreserveFullPath` + 裁剪当前浏览层（`currentFolder` 由拖拽入口传入）；拖出单文件即为文件本身、不再带路径
  - **TarGzEngine 实现按条目提取**：`ExtractEntriesAsync` 从抛 `NotSupportedException` 改为实现（tar/tar.gz 单次扫描匹配 keySet + 纯 .gz 整流解压），推翻原「降级全量」决策；右键 tar/gz 不再降级全量（选中子目录文件按条目解压，语义修正）
  - **冲突统一走设置 6 策略**：拖拽删除手动 switch / 自建 `ShowConflictDialogAsync` / `_applyAllAction`，统一 `AppSettings.FileConflictAction` + VM `ShowExtractFileConflictDialogAsync`（补 `CancelOperation` → 抛 OCE，保留「取消整个操作」语义）；修 `MapConflictActionString` 连字符映射漏洞（`overwrite-if-older`/`overwrite-if-smaller` 此前被漏匹配落成 Overwrite）
  - **进度窗口统一模态**：拖拽删除自身非模态 `ProgressWindow` + 外层 `Task.Run`，改为模态阻塞（与右键同模式）；「解压选中项到此处」冲突策略由硬编码 `"overwrite"` 改用设置值，打开文件夹行为统一走 `settings.OpenFolderAfterExtract`
  - **保留差异**：拖拽失败仍弹 `AppMessageBox`（无确认环节）；状态消息 key 各自保留（`Status_DragXxx` / `Status_ExtractXxx`）
  - **展开逻辑统一 + 修复目录空解压 bug**：`GetSelectedEntriesForExtract` 数据源从 `CurrentEntries`（当前视图）改为 `GetAllRawItems()`（全量条目），内部复用 `DragDropItemExpander.ExpandItems`（与拖拽同一展开实现）；修复「浏览到某层选中目录右键解压只解压空目录」问题（目录内部文件不在当前视图中导致匹配不到）；返回类型改 `List<ArchiveItem>` 简化调用链（去掉 `ToCoreItem` 中间转换）
  - 构建 0 errors（Core/Avalonia/WPF）/ Avalonia 测试 40 通过（2 skip）
**2026-08-03** — 拖拽解压修复（P1/P2）：.gz/.iso 提取支持 + 状态消息 i18n + 失败弹窗
  - **Core 单条目提取（共享层）**：`ArchiveEntryExtractor` 支持纯 `.gz` 单文件（新增 `ExtractGZipEntry` + `IsPlainGZipFile` 判定，GZipStream 直解，修复拖拽解压 .gz 必然抛 `InvalidFormatException`）；`ArchiveFormat.Iso` 并入 SharpSevenZipExtractor 分支（`ExtractEntryAsync`/`ExtractHeadAsync`/`ExtractTailSync`，修复拖拽/预览 ISO 必然抛 `NotSupportedException`）
  - **i18n**：新增 9 key（`Status_DragHint/DetectingTarget/ExtractingTo/Done/Cancelled/DragCancelled/Failed/PickFolder` + `DragOverlay_OwnWindow`）zh/en 双语；`DragDropService`/`MainWindow`/`OverlayController` 的拖拽状态消息全部改走 `LocalizationManager`（原为硬编码中文）
  - **失败反馈**：`DragDropService` 失败分支追加 `AppMessageBox` 错误弹窗（带 owner 窗口，弹窗自身异常被包裹，不影响 finally 清理）
  - 验证：Avalonia 构建 0 errors / Avalonia 测试 40 通过（2 skip）/ 实测 .gz、.iso、tar.gz 对照组单条目提取全部成功（手工构造最小 ISO9660 镜像经 7z.dll 读取）
**2026-08-01** — 文件选择器多选（PickItems 模式）实施完成 — CompressSettingsWindow 合并「添加文件/文件夹」单按钮
  - **CustomFilePickerDialog PickItems 模式（Task 1–4）**：新增 `PickerMode.PickItems` 与静态入口 `ShowOpenItemsAsync`（返回 `IReadOnlyList<string>?`，取消返回 null）；文件+目录混合勾选累积，跨目录导航保留；`FileBrowserItem` 继承 `ObservableObject`（`IsSelected` TwoWay 绑定勾选框，`CanCheck` 控制勾选框显隐，订阅 PropertyChanged 统一走 `ToggleAccumulated` 单入口）；右侧面板（PickItems 累积列表 / ExtractFolder 原底部 PreviewArea 迁入）按模式切换；批量「＋添加所选 (N)/－移除所选 (M)」计数联动高亮、逐项 × 移除、清空、空态占位；双击/Enter 文件切换勾选不关闭、目录进入导航；系统浏览按钮 PickItems/ExtractFolder 隐藏；布局重构 `220,5,*,5,Auto` 三列 + 右栏、窗口 900×620、FileNameArea/OK 行顺移
  - **CompressSettingsWindow 合并按钮（Task 6）**：「添加文件」「添加文件夹」双按钮 → 单按钮「添加文件/文件夹」（`Compress_AddItems`）；`PickFiles` 回调改调 `ShowOpenItemsAsync`，`AddFiles` 命令体零改动；VM 删除 `PickFolder` 属性 + `AddFolder` 命令 + `Compress_AddFolder` 注册；原生 `StorageProvider` 依赖移除
  - **本地化（Task 5）**：新增 8 key（`Picker_PickItemsTitle`/`Picker_SelectedCount`/`Picker_AddSelected`/`Picker_RemoveSelected`/`Picker_ClearSelection`/`Picker_AccumulatedEmpty`/`Picker_ExtractPreviewTitle`/`Compress_AddItems`）zh/en 双语；修复 3 个死 key（标题 switch 补 PickItems case、清空按钮/空态占位补文案绑定）
  - **评审修复**：spec 评审 4 项（清空按钮无标签、空态占位空白、PickItems 窗口标题误导、死 key）+ 代码质量评审 4 项（非 PickItems 模式右栏 GridSplitter 可见回归、取消契约返回非 null、双路径冗余累积清理、Rule 7 行高/ToolTip）全部修复
  - 构建 0 errors（新增代码 0 warnings）/ Avalonia 测试 35 通过
  - ⏳ 手动验收待做：PickItems 勾选/批量/逐项/清空/跨目录/双击不关闭/OK 返回/取消 null；ExtractFolder 右栏预览回归；OpenFile/PickFolder/SaveFile 布局回归
**2026-08-01** — 列表/树控件整行命中测试修复 + 主题色/图标调整 + 文件选择器多选设计文档
  - **整行可点修复（8 处）**：Avalonia 命中测试规则是 `Background=null` 的控件不参与命中（透明区穿透），导致 ListBox/TreeView 项模板根元素无背景时「必须点击文字才能选中」。为 8 处项模板根元素补 `Background="Transparent"`：CustomFilePickerDialog.FileList、QuickPathControl.PathList/DirTree、ResultTreeView 预览树、CompressSettingsWindow 密码库、ProgressWindow 批量列表、MainWindow 目录树、PreviewPanel Torrent 树；hover/选中高亮同步铺满整行（也为后续 PickItems 勾选框方案铺路）
  - **主题色调整（ThemeLight）**：ThemeAccent `#0078D4→#60B8FC`、ThemeButtonHover `#D0D0D0→#AFC1FF`、ThemeListSelected `#E0F0FF→#81C6FF`、ThemeTabHover `#E4F0FF→#AAC2FF`（蓝色系）
  - **QuickPathControl 图标与格式**：收藏夹 Tab 图标 `IconHome→IconLightning`；多处缩进统一重排
  - **文件选择器多选设计文档**：新增 `.omo/plans/file-picker-multi-select.md`（PickItems 模式：勾选框累积 + 跨目录保留 + 右侧已选项目面板 + 批量添加/移除按钮，Task 1–7 全展开），同步 PLAN.md 新增 P2 条目
  - 构建 0 errors / 0 warnings
**2026-07-31** — 暗色模式预览树文件名黑色修复（NodeForegroundConverter 动态解析主题画刷）
  - **NodeForegroundConverter**：正常项不再返回 `UnsetValue`，改为从 `Application.Current.TryGetResource` 动态解析 `ThemeTextPrimaryBrush`
  - **ResultTreeView**：订阅 `ActualThemeVariantChanged`，主题切换时递归刷新所有节点 ForegroundKey 绑定
  - **PreviewTreeNode**：新增 `RaiseForegroundKeyChanged` / `RaiseForegroundKeyChangedRecursive`
  - 构建 0 errors
**2026-07-31** — QuickPathControl 重构为 Tab 式速选面板 + 新增 CustomFilePickerDialog 统一替换路径选择
  - **QuickPathControl 重构**：剥离地址栏/浏览按钮，改为 ⭐收藏/🕐历史/🪟窗口 三 Tab + 搜索框常驻（输入跨三来源聚合过滤，带来源标签）；新增 `PathSelected` 事件（选中即触发 + `PathHistoryManager.Record`）；`SetCurrentPath` 供宿主高亮；紧凑度感知行高
  - **CustomFilePickerDialog 新增**：自建文件/目录选择器（800×620 解压 / 800×420 其他）。四模式 `PickerMode`（PickFolder/SaveFile/OpenFile/ExtractFolder），静态入口 `ShowFolderAsync` / `ShowSaveFileAsync` / `ShowOpenFileAsync` / `ShowExtractFolderAsync`。布局：顶部地址栏（AutoCompleteBox 文件系统补全 + 历史建议 + ◀▶▲📁 导航）+ 左 QuickPathControl（220px）+ 右文件浏览（系统图标/大小/日期，双击进入，Enter/Backspace/Alt+←→ 键盘导航）+ 底部解压预览区（仅解压模式：GridSplitter + ResultTreeView 内建，路径变化防抖 ~300ms 重建，`checkExists:true` 实时冲突检测，MaxItemsPerDirectory=8/MaxDepth=4）
  - **宿主集成**：CompressSettingsWindow BrowseOutput→`ShowSaveFileAsync`（格式联动：按 DefaultFormat 计算默认扩展名）、PickFolder→`ShowFolderAsync`；ExtractSettingsWindow BrowseFolder→`ShowExtractFolderAsync(_entries)`；AddFavoriteDialog 浏览→`ShowFolderAsync`；MainWindow 打开压缩包→`ShowOpenFileAsync`（带压缩包扩展名筛选器）；Settings 7z.dll 路径→`ShowOpenFileAsync`（*.dll 筛选器，原 placeholder 实现补全）；保留 1 处系统对话框（添加文件到压缩包，多选）
  - **OpenFile 筛选器**：`ShowOpenFileAsync` 新增 `fileExtensions` 参数（支持 `*.zip`/`.zip`/`zip`/`*.*` 格式），OpenFile 模式按扩展名过滤文件列表
  - **体验修复**：① 地址栏新增盘符下拉 ComboBox（`DriveInfo.GetDrives()` 枚举可读盘，选择即跳转根目录，导航时自动同步选中）；② 列表选中高亮修复——QuickPathControl 与文件浏览 ListBox 的 ItemContainerTheme 补 `:selected`/`:pointerover` 伪类样式（`ThemeListSelectedBrush`/`ThemeTabHoverBrush`）；③ 图标真实化——QuickPathControl Tab 按钮 emoji → PathIcon（IconStar/IconHistory/IconHome），列表项 emoji → `IconService.GetFolderIcon()` 真实系统图标（Icon 为空回退 PathIcon + GeometryResourceConverter），📁 系统对话框按钮 → PathIcon IconFolder；④ 地址栏 ◀▶▲ 导航按钮 → PathIcon（IconChevronLeft/IconChevronRight/IconArrowUp）+ ToolTip；⑤ 底部新增「文件名」文本框 +「文件类型」下拉（SaveFile/OpenFile 模式显示）：SaveFile 类型=压缩格式（zip/7z/tar.gz）切换联动更新扩展名、双击/Enter 文件填入文件名框；OpenFile 类型=筛选器（压缩包/所有文件）切换重新过滤列表；⑥ 文件名框联动——选中文件自动同步文件名框（防重入标记避免清选中）；OpenFile 确定支持直接输入完整路径/相对当前目录文件名打开，不依赖列表选中；⑦ 目录树 Tab——QuickPathControl 新增 🌲 目录树（与 ⭐🕐🪟 并列）：平铺所有可读盘符为根（无「此电脑」虚拟根），节点展开惰性异步枚举子目录（`Task.Run` + `IsLoaded` 防重复，无权限目录静默为空），选中节点触发 PathSelected + 记历史，搜索框在树 Tab 下隐藏；CustomFilePickerDialog 地址栏盘符下拉移除（由目录树取代）；⑧ 目录树展开修复——Avalonia TreeView 无子节点不显示展开箭头，改为每个未加载目录预置占位子节点（`IsPlaceholder`）让箭头可见，展开事件时清占位并异步填充真实子目录（子目录同样预置占位）；⑨ 压缩窗口输出路径/文件名分离——Manual 模式下输出路径改为内嵌 QuickPathControl（⭐🕐🪟🌲 速选，PathSelected→OutputDirectory），文件名独立 TextBox（`OutputFileName` 不含扩展名）+ 扩展名标签（`OutputExtensionLabel` 跟随格式）；ViewModel 新增 OutputPath↔(OutputDirectory+OutputFileName) 双向拆分/合成（防重入），Separate/Combined 下 QuickPathControl 隐藏（`IsQuickPathVisible`）；`Compress_OutputFileName` i18n key；⑩ 下拉面板化——内嵌整块面板改回紧凑一行「路径 TextBox + 📂 ToggleButton」，点击弹出 Popup 浮层（320px 宽）内含 QuickPathControl，选中路径后自动收起（Avalonia 12 `IsLightDismissEnabled` 点击外部关闭）；⑪ 快捷按钮行——输出路径下 5 按钮一行：⭐收藏/🕐历史/🪟窗口/🌲目录树 各切换到 QuickPathControl 对应 Tab 并弹出复用面板（`PathTab` 提升为 public 枚举 + `SelectTab()`），📁浏览 打开保存文件对话框（ShowSaveFileAsync 格式联动）返回完整路径拆为目录+文件名；⑫ 解压窗口同步——DestinationPath 区域同样改「路径 TextBox + ⭐🕐🪟🌲 快捷按钮行 + QuickPathControl 复用面板」，📁浏览 保留解压模式对话框（ShowExtractFolderAsync 内建 ResultTreeView 冲突预览）；⑬ 快捷按钮切换修复——Popup `IsLightDismissEnabled` 会把点按钮当"点击外部"先关浮层导致要点两次，改为按钮 Click 后 `Dispatcher.UIThread.Post` 延迟到 light dismiss 完成再打开（压缩/解压窗口），点另一按钮=直接切面板；⑭ 独立浮层方案（弃用延迟重开）——每个快捷按钮对应独立 Popup，内含**单 Tab 模式 QuickPathControl**（新增 `SingleTab` 属性 + `ApplySingleTabMode()`：隐藏 Tab 行+搜索框只显示指定来源），各浮层开关互不干扰彻底规避 light dismiss 竞争；压缩/解压窗口各 4 个独立浮层，选中路径后全部关闭；⑮ 手动 light dismiss——Popup `IsLightDismissEnabled` 遮罩会拦截外部点击（按钮收不到 Click 导致点两次），改 `IsLightDismissEnabled=False` + 主窗口 `PointerPressed`（Tunnel）先关闭全部浮层、按钮 Click 再打开对应浮层，一次点击=关旧+开新；⑯ 目录树点击关闭修复——树节点单击触发 PathSelected 导致浮层立即关闭无法展开浏览，新增 `PathConfirmed` 事件（树节点双击触发）+ 公开 `CurrentTab` 属性：宿主对树 Tab 单击仅导航不关闭、双击才确认关闭；列表 Tab 单击即确认；⑰ 压缩/解压窗口移除 🌲 目录树快捷按钮（QuickPathControl 目录树功能保留，CustomFilePickerDialog 完整面板仍用），两窗口快捷行剩 ⭐🕐🪟 + 📁浏览
  - **清理**：删除 4 个测试菜单对话框（QuickPathDialog/QuickPathPreDialog/ArchiveSaveAsDialog/UnifiedExtractDialog）+ 4 个 VM 僵尸委托 + 测试菜单/switch 分支/测试 key/strings 翻译
  - i18n：新增 `QuickPath_Tab*`/`QuickPath_SearchPlaceholder`/`QuickPath_Empty*`/`Picker_*` 等 key（zh + en）
  - 构建 0 errors；测试 35 passed / 2 skipped
**2026-07-31** — 拖拽解压高危修复 + 拖拽光标方案（A 实施 / C 计划入库）
  - **Esc 取消**：`WH_KEYBOARD_LL` 钩子检测 Esc，拖拽中按 Esc 取消解压并提示（用户验证通过）
  - **ask 冲突**：拖拽解压遇到重名文件弹 `ConflictDialog`，支持"应用到全部"（用户验证通过）
  - **DataTransfer**：改用自定义格式 `MantisZipDragFormat`（Avalonia 12 新 API）；Explorer 不识别，光标仍为禁止
  - **DebugLog**：`EnableDebugLogging` 开关 + `LogRedactor` 脱敏 + 10MB 轮转；移除 overlay 每帧/每秒热路径日志
  - **光标方案 A**：`SetSystemCursor` 替换系统 OCR_NO + `DragCursor.cur` 支持；实测无效（替换后 `LoadCursor(OCR_NO)` 仍返回旧句柄，已用独立进程实证）
  - **光标方案 C**：自实现 OLE 拖拽 + 虚拟文件（根治光标 + 让 Explorer 接受拖放）已写入 `drag-drop-direct-extract.md` 计划文档，docs/PLAN.md 同步
  - 构建 0 errors
**2026-07-31** — 拖拽链路系统审查修复（8 问题全清：高危 3 + 中危 3 + 低危 2）
  - **高危#1 EnableDragExtract 开关失效**：Avalonia 拖拽块从未检查该设置（WPF 参考 `MainWindow.DragDrop.cs` 有检查），现于 PointerMoved 越过阈值后检查 `AppSettings.Load().EnableDragExtract`，关闭时不启动拖拽
  - **高危#2 多选拖拽拖错行**：PointerPressed 新增 `HitTestPressedRowItem`（`InputHitTest` + visual tree 找 `DataGridRow` 取 `DataContext`），仅当按下行已在当前选区时才保留旧多选区；按下未选中行时只拖新按下的行（镜像 WPF `InputHitTest` 语义）
  - **高危#3 右键取消拖拽仍解压**：`CustomDropSource.QueryContinueDrag` 的 `pressed >= 2`（左键拖拽中按下右键/中键 = 标准 OLE 取消手势）分支现在也触发取消回调；回调命名 `onEscPressed`→`onCancelled`（Esc + 右键取消统一语义）
  - **中危#5 自家窗口误判**：`DragDropService.IsOverOwnWindow` 弃用类名启发式（`Avalonia-` 前缀会误认其他 Avalonia 应用），改用 HWND 比较（`WindowFromPoint` → `GetAncestor(GA_ROOT)` → 与 `_ownerWindow` 句柄比较，同 OverlayController）
  - **中危#6 Sanitize 弱化**：`DragDropItemExpander` 删除本地弱 `SanitizeRelativePath`，复用 Core `FileConflictHelper.SanitizeEntryPath`（剔 `..`/`.`、剔非法字符、空结果抛异常）
  - **中危#7 拖拽阈值**：32px → 4px（镜像 WPF `MinimumHorizontalDragDistance`，消除"黏手"感）
  - **低危#8a GetUniquePath 重复**：删除 DragDropService 本地 99 次尝试版本，复用 Core `PathHelper.GetUniquePath`（支持 `.tar.gz` 双扩展名、1000 次尝试）
  - **低危#8b 盘根标题空**：目标为盘根（如 `C:\`）时 `folderName` 回退用完整路径
  - 构建 0 errors
**2026-07-31** — C 方案第一阶段落地（路线 2：自实现 OLE 拖拽）+ 拖拽光标按状态切换 + 光标文件入库
  - **C 方案第一阶段（路线 2）实施**：`CustomOleDragDrop.cs` 新建，自实现 `IOleDataObject`/`IOleDropSource`/`IOleEnumFormatEtc` + `CustomDataObject`（HGLOBAL UTF-16 延迟渲染）/`CustomDropSource`/`CustomEnumFormatEtc`；`GiveFeedback` 返回 S_OK + 直接 `SetCursor`，根治 Avalonia `OleDragSource` 固定返回 `USEDEFAULTCURSORS` 导致的禁止光标；Esc 检测改用 OLE `fEscapePressed`，`WH_KEYBOARD_LL` 钩子整体退役（用户验证：拖拽光标成功）
  - **拖拽光标按 overlay 状态切换（绿/红/金/灰 四状态）**：`OverlayController` 新增线程安全只读属性 `CurrentStatus` / `IsOverOwnWindow`（`_stateLock` 保护）；`CustomDropSource` 改收 `Func<nint>` 光标提供器，`GiveFeedback` 每次回调按当前状态动态取光标（与覆层颜色同一状态源）
  - **光标文件入库**：`.cur` 从 bin 移入 `Resources\Cursors\`，csproj 加 `<None Include="Resources\Cursors\**">` 复制规则（与 MenuIcons 同模式），运行时按 `Resources\Cursors\` 子目录读取；文件约定 `DragCursor.cur`（金色/默认）、`DragCursorOk.cur`（绿色/可放置）、`DragCursorWarn.cur`（红色/警告）、`DragCursorSelf.cur`（灰色/自家窗口）；缺失回退基础箭头 → 系统标准箭头；仅文件句柄 finally 中 `DestroyIcon`
  - 构建 0 errors
**2026-07-31** — 预览树异步加载 — 解压/压缩设置窗口大量文件时不再卡 UI
  - **原始树构建异步化**：`BuildExtractPreview`/`BuildCompressPreview` 移入后台线程（同步签名保留，所有调用点零改动），输入参数（SelectedPaths/OutputPath/DestinationPath 等）进后台前快照；`_previewBuildVersion` 版本号守卫丢弃过期异步结果，快速增删源/切换路径/过滤时不出现错乱
  - **进度上报**：`ResultPreviewService.BuildExtractPreview` 新增可选 `IProgress<double>` 参数逐文件上报（1% 节流避免高频投递），`Progress<T>` 捕获 UI 同步上下文自动封送回主线程
  - **加载覆层**：`ResultTreeView` 新增 `IsLoading`/`BuildProgress` StyledProperty，树区域覆盖半透明进度条 + 本地化文案（`Preview_Result_Building`，zh/en）；进度 <0 显示不定进度条（压缩树无法预估条目总数），≥0 显示确定进度（解压树按条目数）
  - **250ms 延迟阈值**：快速构建（<250ms）不显示覆层，避免输入时闪烁；早期返回路径（无文件/路径无效/路径为空）同步清除构建状态，防止上一个慢构建的覆层卡死
  - 构建 0 errors / Avalonia 测试 35 通过
**2026-07-30** — Toggle 图标方框风格（Total Commander 样式）+ ToggleButton checked 反白
  - **菜单 Toggle**：4 个 View 菜单切换项改用 `Border.ToggleIconBox`（20×20，3px 圆角，150ms 过渡动画），ON 态半透明强调色填充，OFF 态空心方框，替代原 CheckBox
  - **新增 ThemeToggleBrush**：Light `#400078D4` / Dark `#4D0078D4` 半透明强调色，专用 toggle 背景，避免直接使用 `ThemeAccentBrush` 导致图标看不清
  - **ToggleButton checked 反白**：全局 `ToggleButton:checked` Foreground 改 White + `ToggleButton:checked PathIcon Foreground="White"` 直接命中 PathIcon（不继承），移除 PathIcon 显式 Foreground，覆盖工具栏/ResultTreeView 共 4 处 ToggleButton
  - **新增 BoolToToggleBgBrushConverter**：`true` → `ThemeToggleBrush`，`false` → `Transparent`
  - 构建 0 errors
**2026-07-30** — 解压/压缩设置窗口布局统一 + ResultTreeView 冲突/过滤计数修复 + FilterToggle  TwoWay 修复
  - **解压窗口布局**：`ExtractSettingsWindow` 列定义 `450,Auto,*`，左栏 `MinWidth=400`，GridSplitter 加 `ResizeBehavior`，与压缩窗口一致
  - **压缩窗口布局**：`CompressSettingsWindow` 左栏加 `MinWidth=400` ColumnDefinition
  - **解压冲突检测**：`BuildExtractPreview` 启用 `checkExists`，新增 `MarkDirectoryConflicts` 递归检测目录是否存在
  - **摘要计数修复**：`UpdateSummary` 改用原始树 `_originalRoot` 统计，避免 CompactMode 截断导致计数值偏小；`CountTotalFiles`/`CalculateTotalSize` 跳过 `IsFilteredOut` 节点
  - **冲突计数修复**：`CountConflicts` 跳过 `IsFilteredOut` 节点
  - **FilterToggle 修复**：绑定加 `Mode=TwoWay`；过滤项移除逻辑提到 `CompactMode` 判断之前，Full 模式也能生效
  - 构建 0 errors
**2026-07-29** — 过滤全排除预览树紫色显示 + 压缩时弹提示 + Manual 模式自动填充默认路径
  - **紫色空存档**：`PreviewTreeNode` 新增 `IsArchiveEmpty` + `ForegroundKey`，全子节点被过滤时显示紫色，优先级高于冲突红色
  - **NodeForegroundConverter**：新转换器，根据 ForegroundKey 返回紫色(Purple)/红色(ConflictRed)/默认
  - **空存档检测**：`ResultPreviewService` 在构建完成后递归检查 `NodeHasVisibleContent`，无可见内容时标记
  - **压缩时提示**：`ExecuteCompressFromSettings` 过滤后 `sources.Count == 0` 时弹出 `AppMessageBox` 告知用户
  - **Manual 自动填充路径**：`TryAutoFillOutputPath()` 在添加源文件时自动生成默认输出路径
  - **i18n**：新增 `Compress_FilteredAllSkipped`
  - 构建 0 errors
**2026-07-29** — 输出路径无效检测 + 预览树显示"输出路径无效" + 窗口超出屏幕自动上移
  - **路径有效性检查**：新增 `IsOutputPathValid()` 公共方法（Manual 检查路径+父目录存在性、Combined 检查非空、Separate 始终有效）
  - **CanExecuteStartCompress**：改调用 `IsOutputPathValid()`，路径无效时按钮禁用
  - **预览树路径无效显示**：`BuildCompressPreview` 中路径不通过校验时，直接创建"输出路径无效"单节点，不调 ResultPreviewService
  - **实时更新**：`OnOutputPathChanged` 增加 `BuildCompressPreview()` 调用，打字时预览树即时反映路径有效性
  - **i18n**：新增 `Compress_OutputPathInvalid` → "输出路径无效" / "Output path invalid"
  - **窗口自动上移**：新增 `AdjustWindowPosition()`，在 Loaded / Tab 切换 / 加密开关切换时触发，超出屏幕底部则自动上移到可见位置
  - **修复**：`AppIcons.axaml` 重复 `IconArchive` 导致运行时崩溃
  - 构建 0 errors
**2026-07-28** — 压缩设置加密面板行为对齐 WPF + ResultTreeView 宽度可调
  - **密码面板行为对齐 WPF（7 项对齐）**：
    1. 保存复选框标签按模式切换："更新匹配规则"（库模式）/"保存到密码库"（新密码模式）
    2. 用户输入密码时清除密码库选中并自动切换到新密码模式
    3. 描述文本框在库模式下禁止焦点（`IsEnabled=false` + `IsReadOnly=true`）
    4. 匹配规则文本框在自动生成规则时只读（`IsReadOnly=true`）
    5. 自动生成规则切换时自动刷新规则
    6. `RefreshAutoRules` 改为基于输出模式生成规则（Manual→输出文件名，Separate→每文件一行，Combined→公共父目录名），而非基于源文件扩展名
    7. 选中库条目不再写入 `Password` 属性（避免触发自动切模式），压缩时库模式下取 `SelectedPasswordEntry.Password`
  - **ResultTreeView 宽度可调**：Grid `ColumnDefinitions` 改为三列显式布局（`*,Auto,280`），GridSplitter 添加 `ResizeBehavior="PreviousAndNext"`，拖动分割线可调整预览面板宽度
  - **设置窗口可调**：`SettingsWindow` 改为 `CanResize=True`，增大默认尺寸（820×640），添加 `MinWidth/MinHeight` 约束
  - 改动的文件：`CompressSettingsViewModel.cs`、`MainWindowViewModel.cs`、`CompressSettingsWindow.axaml`、`SettingsWindow.axaml`
  - 构建 0 errors
  - **自身窗口判定 Bug 修复**：之前用 `className.StartsWith("Avalonia-")` 检测自身窗口，但所有 Avalonia 应用共享 `Avalonia-` 前缀，导致其他 Avalonia 软件也被误识别为 MantisZip。改用 HWND 句柄比较（`target == _mainHwnd`）
  - **多行文本支持**：`GdiDrawText` 格式标志从 `DT_SINGLELINE | DT_VCENTER`（`0x0125`）改为 `DT_WORDBREAK`（`0x0111`）+ `DT_CALCRECT` 手动垂直居中，支持 `\n` 换行
  - **虚拟文件夹判定**：修正 `ClassifyWindow` 中丢弃 `TryGetExplorerPathFromShell` 返回状态的问题，"我的电脑"/"快速访问"等无合法路径的文件夹不再显示绿色（`Success`），改为 `Warning` 状态显示红色
  - 改动的文件：`OverlayController.cs`（HWND 判定 + 多行文本 + 虚拟文件夹）、`MainWindow.axaml.cs`（传递主窗口 HWND）、`strings.zh-CN.json`（多行文案）
  - 构建 0 errors
**2026-07-28** — 加密 ZIP 密码 bug 修复：会话缓存错误密码验证 + 预览提取不传密码
  - **Bug 2 修复：缓存错误密码仍显示"密码已匹配"**：`LoadArchiveAsync` 新增 QuickVerify 关卡，从会话缓存取得密码后，先调用 `QuickVerifyPassword` 验证是否正确才信任。验证失败则清缓存走密码解析流程。
  - **预览提取不传密码修复**：`PreviewService.ExtractToTempAsync` 签名增加 `password` 参数，`MainWindowViewModel.ShowPreviewAsync` 调用时传 `_currentPassword`。之前写死 `password: null`，导致加密 ZIP 预览提取永远用空密码解密，SHA 校验失败报 `InvalidFormatException`
  - **压缩设置密码库模式失灵修复**：`App.axaml.cs` 压缩流程和 `MainWindow.axaml.cs` 回调中改用 `GetActivePassword()` 获取密码（而非直接读 `Password` 属性），支持密码库模式下正确获得选中条目密码
  - 改动的文件：`MainWindowViewModel.cs`、`PreviewService.cs`、`CompressSettingsViewModel.cs`（新增 `GetActivePassword()`）、`App.axaml.cs`、`MainWindow.axaml.cs`
  - 构建 0 errors
**2026-07-28** — 压缩设置"自动生成规则"修复：OutputPath 变更时未刷新规则
  - **Root Cause**: WPF 有 `FileNameTextBox_TextChanged` 触发 `RefreshAutoRules()`，Avalonia 的 `OutputPath` 是 `[ObservableProperty]` 但缺少 `OnOutputPathChanged` 处理器
  - **修复**: 新增 `partial void OnOutputPathChanged(string? value)` → 用户输入/浏览输出路径时自动刷新密码规则
  - 构建 0 errors
**2026-07-28** — 压缩设置"更新匹配规则"修复：压缩完成后从未保存密码/规则
  - **Root Cause**: WPF 在三个完成路径后均调用 `SavePasswordAfterCompress()`，Avalonia 的 `ExecuteCompressFromSettings` 只设了 `StatusMessage`，完全没有密码持久化逻辑
  - **修复**: 在 `ExecuteCompressFromSettings` 压缩成功后添加密码保存：
    - 库模式：去重补充新规则到 `entry.Patterns` → `UpdatePassword` + `MarkUsed`
    - 新密码模式：`AddPassword(password, desc, rules)`
    - 空规则回退：自动生成 `*{ext}`
  - 构建 0 errors
**2026-07-28** — 字段布局方向切换 + 两端对齐面板 + 设置内实时预览 + 信息栏顺序调整
  - **FieldOrientation**：新增 `FieldLayoutMode`（vertical/horizontal），infoPanel + contentTop 字段名和值可切换左右并排显示，带冒号分隔
  - **JustifyWrapPanel**：自定义 Panel，同一行内字段均匀分布（两端对齐），替代 WrapPanel
  - **ContentTop 行分组**：contentTop 现在也按 Row 值分行，与 infoPanel 一致
  - **设置实时预览**：元数据面板子标签底部增加预览区，显示 infoPanel + contentTop 的字段排布，每个字段带 ˄/˅ 按钮实时调整 Row
  - **信息栏顺序**：格式信息在上、通用信息在下（对调），移除加载/空提示
  - **字段补全**：Torrent 增加 TorrentFileName/MagnetLink/TrackerUrl/TrackerCount/AdditionalInfo 等 10 个字段；新增 IconCount/Encrypted 键；ISO 补充 TotalSize
  - **显示名去重**：common 的 FileSize→"文件大小"、FileModifiedDate→"文件修改日期"
  - 改动的文件：`MetadataPanelSettings.cs`（+FieldLayoutMode）、`PreviewViewModel.cs`、`PreviewPanel.axaml`、`PreviewPanel.axaml.cs`、`SettingsWindow.axaml`、`SettingsWindow.axaml.cs`、`MetadataPanelSettingsViewModel.cs`、`MetadataRenderEngine.cs`、`MetadataHelper.cs`、`MetadataRegistry.cs`
  - 构建 0 errors
**2026-07-28** — 压缩按钮 Manual 模式输出路径为空时禁用
  - **Root Cause**: `CanExecuteStartCompress` 只检查 `SelectedPaths.Count > 0`，与 WPF `UpdateCompressButton` 的 Manual 模式检查（hasDir + hasName）不一致
  - **修复**: `CanExecuteStartCompress` 在 Manual 模式下增加 `string.IsNullOrEmpty(OutputPath)` 检查；`OnOutputPathChanged` 增加 `NotifyCanExecuteChanged()` 使用户输入路径时按钮状态即时更新
  - 构建 0 errors
**2026-07-27** — 元数据面板可配置系统：数据模型 + 渲染引擎 + 设置 UI 集成 + 内联迁移
  - **FieldConfig.Row**：还原行控制字段，同 Row 字段并排显示，不同 Row 换行
  - **MetadataRegistry**：新增 ico/pdf/xlsx/pptx 类型注册 + IconCount/Encrypted 键
  - **MetadataRenderEngine**：完全重写为 `RenderCommon`/`RenderFormat` 双轨，支持 `Row` 分组
  - **MetadataSettingsManager**：配置持久化到 `metadata-panel.json`，自动初始化默认字段
  - **PreviewPanel 布局**：信息栏分为 CommonSections + FormatSections 两区；移除所有内联 `FormatMetadata` 显示；新增 ContentTop 内容区顶部横条（始终可见）；工具栏始终可见
  - **设置 UI**：在预览标签页下新增「元数据面板」子标签，支持选择类型 + 编辑字段的 Row/Order/Position
  - **入口**：预览工具栏齿轮按钮改为打开设置窗口
  - **本地化**：所有字段键通过 `GetFieldDisplayName()` 三阶回退（i18n → registry DisplayName → raw key）；新增 Metadata_Type_ico/pdf 键
  - **向后兼容**：`FormatMetadata` 合并 infoPanel + contentTop 字段，内联预览不受影响
  - 改动的文件（新建）：`MetadataPanelSettings.cs`, `MetadataRegistry.cs`, `MetadataRenderEngine.cs`, `MetadataSettingsManager.cs`, `MetadataHelper.cs`, `MetadataPanelSettingsViewModel.cs`
  - 改动的文件（修改）：`FieldConfig.cs`（+Row）、`PreviewViewModel.cs`、`PreviewPanel.axaml`、`SettingsWindow.axaml`、`SettingsWindowViewModel.cs`、`MetadataRenderEngine.cs`、`strings.zh-CN.json`、`strings.en.json`、`MainWindow.axaml.cs`
  - 废弃/删除：`MetadataPanelSettingsDialog.axaml/.cs`
  - 构建 0 errors
**2026-07-27** — 密码子系统全面补齐：ZIP 加密检测/PasswordManager 集成/密码对话框升级
  - 根因：`ArchiveService.LoadArchiveAsync` 在 `ListEntriesAsync` 成功后从不检查 `items.Any(i => i.IsEncrypted)`，加密 ZIP 包直接返回 Success，不弹出密码窗
  - 修复：
    - `ArchiveService.LoadArchiveAsync` 添加 `IsEncrypted` 检测，无密码时返回 `PasswordRequired`
    - 创建 `PasswordService`（QuickVerifyPassword/TryMatchPassword/TrySavePassword/BoundedWriteStream）
    - `MainWindowViewModel` 集成完整密码流：PasswordManager 自动匹配 → 对话框循环 → QuickVerify 验证 → 永久保存
    - `PasswordDialog` 升级：已保存密码下拉列表、描述/匹配规则编辑、永久保存选项
    - CLI 解压（`TryExtractArchiveAsync`/`TryExtractSmartAsync`）自动读取已保存密码
    - 状态栏增加密码状态图标（🔒/🔓）+ 文字
    - 补充 8 条本地化字符串（中/英）
  - 涉及 11 个文件，Avalonia 构建 0 errors，Core 236/236 测试通过
**2026-07-27** — 压缩文件冲突对话框死锁修复：CompressConflictResolver async 化
  - 根因：Core 的 `ResolveConflict()` 在任何 `await` 之前同步执行 → 若从 UI 线程调用则死锁
  - 修复：`CompressConflictResolver` 从同步委托改为异步（返回 `Task<CompressConflictResolution>`）
  - `Core.CompressService.ResolveConflict` → `ResolveConflictAsync`，`await` 回调
  - Avalonia View：移除 `Dispatcher.UIThread.Post` + `TaskCompletionSource` + `.GetAwaiter().GetResult()` 死锁桥接，改用 `await Dispatcher.UIThread.InvokeAsync`
  - WPF 版同步 `Dispatcher.Invoke` 不变（已在 `Task.Run` 后台线程中运行）
  - 涉及 8 个文件，构建 0 errors，Core 236/236 测试通过
**2026-07-27** — 解压文件冲突对话框死锁修复：async 端到端管线
  - 根因：同步 `Post + GetAwaiter().GetResult()` 桥接在 Avalonia 异步 `ShowDialog` 下死锁（Avalonia 无 WPF 的嵌套消息泵）
  - 修复：`ArchiveOptions.ConflictResolverAsync` 异步回调 + `FileConflictHelper.ResolvePathAsync` + 引擎 `Task.Run(async () => ... await ResolvePathAsync(...)`
  - 所有三层引擎（Zip/SevenZip/TarGz）`ExtractAsync` 改为 `Task.Run(async () =>`，`ResolvePath` → `await ResolvePathAsync`
  - `MainWindowViewModel.ShowExtractFileConflictDialogAsync` 使用 `await Dispatcher.UIThread.InvokeAsync` 显示对话框
  - 构建 0 errors，Core 236/236 + Avalonia 35/37 测试通过
**2026-07-25** — 预览树工具栏扩展：过滤显示切换 + 定位选中 + 过滤连接解压预览
  - **ShowFilteredGhosts 切换按钮**：ResultTreeView 工具栏新增 ToggleButton，绑定 ShowFilteredGhosts，切换"全部显示（标灰）"/"仅显示匹配"
  - **定位到选中按钮**：工具栏新增 LocateButton，多选支持，点击后折叠全部并展开所有选中项路径
  - **TreeView 多选**：启用 `SelectionMode="Multiple"` + 选中状态同步控制按钮启用/禁用
  - **ExtractSettings 过滤→预览**：连接 `FileFilterControl.FilterChanged` → 重建预览树 + 更新过滤统计
  - **PreviewTreeNode 目录信息**：新增 `TotalDescendantSize`、`DirectoryInfoText`，目录节点显示"3 项 · 1.2 MB"
  - **ResultPreviewService**：提取 `BuildExtractPreview` 增加 `FileFilterCriteria? filter` 参数，过滤后标记 `IsFilteredOut`
  - **ExtractSettingsViewModel**：增加 `ShowFilteredGhosts`/`PreviewCompactMode` 属性
  - **定位图标**：新增 `IconLocate`（瞄准）和 `IconFilter`（漏斗）PathIcon Geometry
  - **本地化**：新增 `Preview_Result_Locate`、`Preview_Result_HideFiltered` keys
  - 改动的文件：`ResultTreeView.axaml/.cs`、`PreviewTreeNode.cs`、`AppIcons.axaml`、`ResultPreviewService.cs`、`ExtractSettingsWindow.axaml.cs`、`ExtractSettingsViewModel.cs`、`MainWindow.axaml.cs`、`strings.*.json`
  - 构建 0 errors, 12 pre-existing warnings
**2026-07-24** — 拖拽覆盖层视觉优化：颜色/呼吸/文案 + 完整路径显示 + 本地化
  - **颜色**：成功状态绿色调亮（RGB 76,175,80 → 107,212,107），无目标灰色改为暖金（RGB 255,215,0）
  - **呼吸速度**：周期 4s → 2s（`Math.PI/20` → `Math.PI/10`）
  - **Explorer 路径**：`ClassifyWindow` 改用 ShellWindows COM 获取完整路径（取代窗口标题短名称）
  - **对话框路径**：`TryGetDialogPath` 从子控件枚举到路径时返回 `Success`（绿）而非 `Warning`（红）
  - **文案新增**：对话框未知路径显示 `"识别不到此窗口路径\n{标题}"`，无目标显示 `"拖拽到文件夹以释放文件"`
  - **本地化**：新增 `DragOverlay_*` × 5 keys（zh-CN + en），覆盖层所有文案通过 `LocalizationManager.T()`
  - 改动的文件：`OverlayController.cs`、`DropTargetDetector.cs`、`strings.zh-CN.json`、`strings.en.json`
  - 构建 0 errors
**2026-07-23** — 拖拽系统重构：放弃 Win32 OLE/native CCW，改用 Avalonia DragDrop API + DragDropService 后置解压 + Avalonia Window 覆盖层
  - **架构变更**：彻底放弃手写 COM `IDataObject`/`IDropSource`，改为 Avalonia 内置 `DragDrop.DoDragDropAsync`
  - **移除**：`DragDataObject.cs`、`DropSource.cs`、`DragOverlayWindow.cs`、`DragPreviewPopup.cs`
  - **新增**：`OverlayController.cs` — Avalonia Window + `UpdateLayeredWindow` 实现后台线程覆盖层
  - **DropTargetDetector**：新增 `DirectUIHWND` → `CabinetWClass` 父链上溯 + `GetAncestor` 覆盖整个窗口
  - **DragDropService**：新增 `IsOverOwnWindow()`，在自己窗口上松手时静默取消
  - **MainWindow**：
    - `PointerPressed` 改用隧道策略解决 DataGrid 事件消费问题
    - 新增 `PointerReleased` 隧道监听清除拖拽状态
    - 拖拽阈值 10px → 32px
  - **NativeMethods**：新增 `GetParent`、`GetAncestor`、`UpdateLayeredWindow`、`SIZE`、`BLENDFUNCTION`
  - **OLE 初始化**：移除 `NativeMethods.OleInitialize`（Avalonia 内部处理）
  - DragDropService + DropTargetDetector + OverlayController 加 DebugLog
  - 构建 0 errors
**2026-07-23** — 覆盖层 Bug 修复：OLE 初始化恢复 + GDI P/Invoke 入口名修正 + UpdateLayeredWindow 位置参数修复 + 呼吸动画
  - **OleInitialize**：恢复 `NativeMethods.OleInitialize` 调用（Avalonia 内部不处理 OLE 初始化，移除后 `DoDragDropAsync` 失败）
  - **GDI P/Invoke 入口名**：`GdiCreateCompatibleDC` → `CreateCompatibleDC` 等（C# 方法有 Gdi 前缀但 Win32 DLL 导出名无前缀，导致 `EntryPointNotFoundException` → 后台线程未捕获 → 进程终止）
  - **UpdateLayeredWindow 位置**：`pptDst` 参数从 `{0,0}` 改为实际窗口坐标（`UpdateLayeredWindow` 同时设置位置和内容，`{0,0}` 将覆层重置到左上角，与 `SetWindowPos` 冲突导致位置跳动）
  - **覆盖层保护**：后台线程增加全域 catch-all，异常捕获并记录后继续运行而非崩溃
  - **Avalonia 窗口过滤**：`ClassifyWindow` 检测到自己的窗口时跳过渲染，避免覆层在 MantisZip 界面上闪烁
  - **窗口位置稳定**：移除 `_lastTargetHwnd` 后备机制，`WindowFromPoint` 返回覆层/空时直接跳过本帧
  - **呼吸动画**：`SourceConstantAlpha` 改为正弦波（40~120，周期 4s），覆层透明度缓慢脉动
  - 构建 0 errors
**2026-07-22** — P0 列表控件紧凑度联动 + AGENTS.md 规则 7
  - ExtractSettingsWindow FileListBox：`ItemContainerTheme` + `ControlHeightMd`
  - MainWindow FileListGrid：`RowHeight="{DynamicResource ControlHeightMd}"`
  - MainWindow Folder TreeView：`TreeViewItem` Style 加 `MinHeight="{DynamicResource ControlHeightSm}"`
  - PreviewPanel CsvDataGrid / SqliteDataGrid：`RowHeight="{DynamicResource ControlHeightMd}"`
  - PasswordManagerWindow PasswordGrid：`RowHeight="{DynamicResource ControlHeightMd}"`
  - FavoriteManagerWindow FavoritesGrid：`RowHeight="{DynamicResource ControlHeightMd}"`
  - AGENTS.md 新增 规则 7：列表/树形/表格控件必须使用紧凑度感知的行高（含对照表 + 三种控件示例）
  - Build 0 errors
**2026-07-22** — 文件列表多选 + 预设重命名 + CanExecute 守卫 + 紧凑度联动 + 开关行为统一
  - CompressSettingsWindow：源文件列表改为多选（`SelectionMode="Multiple"`），移除按钮改为 Click code-behind 批量删除
  - Preset rename：新增 Rename 按钮 + `RenamePresetRequested` 事件 + InputDialog 预填当前名 + 重名检查（Compress/Extract 两窗口）
  - CanExecuteStartCompress：`SelectedPaths.Count > 0` 守卫，`CollectionChanged` 时自动更新
  - FileFilterEditor 切换开关统一为 方案 A（隐藏内容而非禁用），`SyncControlStates()` 简化为 `FilterContentPanel.IsVisible`
  - AGENTS.md 新增 规则 6：开关控制面板区域时统一隐藏（方案 A）
  - SourceFilesList 支持紧凑度：`ItemContainerTheme` 用 `ControlHeightMd`（28/32/38 三档）
  - 本地化：新增 3 键（zh-CN + en）
  - Build 0 errors
**2026-07-22** — P1-3: FileFilterEditor 移植（文件过滤控件：三维过滤 + 预设管理 + 临时预设）
  - 新建 Controls/FileFilterEditor.axaml/.cs：完全移植 WPF 版文件过滤控件（扩展名/文件名/大小/日期四维过滤 + 预设管理 + ComboBox 临时预设机制）
  - 新建 Services/FileFilterHelper.cs：ApplyFilter + 递归目录枚举
  - CompressSettingsWindow/ExtractSettingsWindow 各加一个过滤 Tab，接入 GetFilter/GetFilteredEntryKeys
  - AppSettings.cs：FilterPresets 属性 + AddPreset 方法
  - 本地化：新增 28 条键（FileFilter_* + Common_OK/Cancel + Compress/Extract_TabFilter）
  - 主题绑定 + 紧凑度模式全量支持
  - Build 0 errors, Tests 35 passed
**2026-07-21** — Office 文档内容预览（DOCX/XLSX/PPTX 纯文本+表格+文本）
  - NuGet: 添加 DocumentFormat.OpenXml 3.5.1 + ClosedXML 0.105.0
  - DOCX: 左右分栏（GridSplitter + 大纲缩进 + 全文 TextBlock），点击大纲条目跳转到对应位置；大文件保护（>50MB）；无标题回退提示
  - XLSX: ClosedXML → DataTable → DataGrid（首工作表，100 行 × 100 列，首行为列名）；空/密码保护 gracefully handle
  - PPTX: 手动 ZipFile → XDocument → a:t 元素提取 → 幻灯片文本列表；纯图片幻灯片回退显示"（此幻灯片无文字）"
  - PreviewType 枚举拆分：Office → Docx/Xlsx/Pptx，扩展名→PreviewType 映射、魔数映射、ShowPreviewAsync 分发三路同步更新
  - 本地化: 添加 13 条 Preview_Docx/Preview_Xlsx/Preview_Pptx 键（zh-CN + en）
  - Build 0 errors, 0 warnings；Commit 4f02074
**2026-07-21** — 修复 DOCX 预览中文标题检测 + 计划补充表格渲染方案
  - 修复 `ShowDocx()` 标题检测仅匹配 `"Heading"`（大小写敏感）的问题：
    - StyleId 改为 `OrdinalIgnoreCase` 匹配（`"heading1"`/`"HEADING1"`）
    - 新增 StyleName 显示名称检测（`"标题 1"`、`"heading 1"`）
    - 新增 `OutlineLevel` 段落属性检测（跨语言区最可靠的方式）
    - 级别提取改为通用数字提取（`"Heading1"`→1、`"标题 1"`→1）
  - `.omo/plans/office-content-preview-avalonia.md` 补充两条路线：
    - DOCX 表格内容提取（纯文本分隔符 A / Mammoth→HtmlRenderer B）
    - Markdown 表格渲染补齐（原生 Grid B 路线 A / HtmlRenderer B）
  - 交叉引用 `html-preview-webview-fallback.md` Task 5（已有 BuildTable 方案）
  - Build 0 errors, 0 warnings
**2026-07-21** — 修复文件列表目录图标显示为未知文件图标
  - ArchiveService.cs: IsDirectory 分流调用 GetFolderIcon()（Entries 集合）
  - MainWindowViewModel.cs: PopulateEntries() 中 IsDirectory 分流调用 GetFolderIcon()（CurrentEntries 集合，原代码对所有条目无差别调用 GetFileIcon）
  - Build 0 errors
**2026-07-20** — WPF 差异补齐：SettingsWindow 缺失控件移植（DeleteArchiveAfterExtract + DoubleClickAction + AllowElevation + EnableExtractMenu/EnableQuickCompress）
  - AppSettings.cs：新增 6 属性（DeleteArchiveAfterExtract/DoubleClickAction/DoubleClickOpenThreshold/AllowElevation/EnableExtractMenu/EnableQuickCompress）
  - SettingsWindowViewModel.cs：6 个 ObservableProperty + DoubleClickActionOptions Combo + DoubleClickOpenThresholdMB 属性 + Load Save
  - SettingsWindow.axaml 解压 Tab：DeleteArchiveAfterExtract 复选框 + 双击行为区域（ComboBox + MB TextBox）
  - SettingsWindow.axaml 高级 Tab：AllowElevation 复选框
  - 本地化：新增 9 键（zh-CN + en）
  - Build 0 errors
**2026-07-20** — P1-1：双击行为 CLI 分发 + 解压后删除原包后端逻辑
  - App.axaml.cs：新增 `--open-dispatch` CLI handler，根据 DoubleClickAction 设置分发到 extract-here/smart-extract/extract-dialog/open
  - App.axaml.cs：新增 TryDeleteArchiveAfterExtract 方法（retry 3x+200ms 间隔，FileSystem.DeleteFile 移入回收站）
  - TryExtractArchiveAsync 和 TryExtractSmartAsync 解压成功后调用 TryDeleteArchiveAfterExtract
  - Build 0 errors
**2026-07-20** — Shell/COM 集成补齐：安装逻辑对齐 e41c45b + Settings 状态显示 + 首次运行注册
  - SettingsWindow 上下文菜单 tab 增加状态面板（ShellStatusText）和 Apply 按钮；ViewModel 新增 InstallShell/UninstallShell/ApplyShellCommands 真实实现（替换占位）
  - ShellIntegration.Install() 改为 COM-exclusive（仅在 COM 安装失败时安装级联菜单），对齐 WPF e41c45b 最终状态
  - CheckComStatus() 在 COM 未被 Explorer 加载时安装级联菜单作为兜底（而非仅 pending）
  - App.axaml.cs 新增首次运行处理（读取安装程序写入的 FirstRunShell/FirstRunAssoc 注册表标记，延迟到用户进程执行 Shell 注册）
  - 本地化：新增 12 条 Settings_ContextMenu_* 键（zh-CN + en）
  - Build 0 errors；Avalonia 测试 35 passed / 2 skipped
**2026-07-20** — Shell/COM 集成移植（ShellIntegration + 文件关联 + 右键菜单 + COM host）
  - 新建 3 个 Services 文件：ShellIntegration.cs（基类）、ShellIntegration.Assoc.cs（文件关联 per-extension）、ShellIntegration.Menu.cs（右键菜单 COM+cascade 注册）
  - CLI 全部原生化：--install-shell/--uninstall-shell/--install-assoc/--uninstall-assoc 直接调用 ShellIntegration，移除 WPF exe fallback
  - 文件关联 per-extension: 单个扩展名独立开关、MantisZip.{ext} 独立 ProgId、格式图标
  - COM host 部署：csproj 添加 CopyShellExtComhost MSBuild 目标，构建后自动复制 comhost.dll+ShellExt.dll+runtimeconfig.json
  - MenuIcons 10 个 .ico 从 WPF 复制到 Avalonia Resources/MenuIcons/
  - 本地化：Shell_* + ShellExt_* 19 条 key 添加（zh-CN + en）
  - 🐛 修复：HandleShellCommand 改用 Environment.Exit(0) 替代 desktop.Shutdown()，避免 Dispatcher 在 CLI-only 命令后 crash（InvalidOperationException）
  - 🐛 修复：MenuIcons .ico 文件未复制到输出目录（csproj 添加 None Include + CopyToOutputDirectory）
  - CLI 全部 4 个命令验证通过：注册表写入/清理完整（CLSID、shellex handlers、OpenWithProgids、ProgId、ContextMenu text）
  - Build 0 errors；Avalonia 测试 35 passed / 2 skipped；Core 测试 236 passed
**2026-07-20** — 窗口位置持久化（P2-1）：WindowStateManager + MainWindow 集成
  - 新建 Models/WindowStateManager.cs：将窗口 Width/Height/Position(PixelPoint)/WindowState 持久化到 %LOCALAPPDATA%\MantisZip\window.json
  - MainWindow.axaml.cs 构造函数调用 WindowStateManager.Load(this) 恢复上次位置
  - MainWindow.axaml.cs Closing 事件调用 WindowStateManager.Save(this) 关闭时保存
  - 最小化时不保存（避免 stale 位置），恢复时跳过 FullScreen
  - Build 0 errors
**2026-07-19** — PasswordManagerWindow 图标补全 + 搜索栏图标 + 布局调整
  - AppIcons.axaml 新增 IconImport（arrowImport 24 filled）几何图标
  - IconEye/IconEyeOff 从 Regular 路径替换为 Filled 路径，16px 下清晰可见
  - 密码管理器工具栏全部按钮（Add/Edit/Delete/Export/Import/TogglePwd/Help）添加 PathIcon
  - 显示/隐藏密码按钮支持图标切换（IconEye ↔ IconEyeOff）
  - 密码管理器搜索栏添加搜索图标（IconSearch 覆盖在输入框左侧）
  - 搜索栏与工具栏位置交换（工具栏在上，搜索栏在下）
**2026-07-19** — 冲突对话框 UI 补全 + 计划审计
  - ConflictDialog：补全 Topmost、"覆盖较旧"/"覆盖较小"条件覆盖按钮、暂停/取消操作按钮、分隔线；删除多余 Cancel 按钮
  - CompressConflictDialog：补全 Topmost、"添加到压缩包"按钮（CompressConflictAction.Add）、暂停/取消操作按钮、分隔线；删除多余 Cancel 按钮
  - 动作行底部样式统一：PauseBtn/CancelAllBtn 从 Horizontal 改为 Vertical 布局，图标 22×22、FontSize 11
  - AppIcons.axaml 新增 IconPause 几何图标
  - 本地化 keys 补充（9 条 EN/ZH），`dotnet build` 通过，0 错误
  - 审计 `.omo/plans/avalonia-wpf-diff-plan.md`：发现 P0-2（压缩选项 9 属性）、P0-3（魔数检测）已实现但未更新；更新汇总统计和已完成章节
**2026-07-18** — 分卷大小 + 密码模式 RadioButton 横向排列
  - Advanced Tab 新增 "分卷大小" 区域：ComboBox（不分卷/1MB/10MB/50MB/100MB/650MB/4GB/自定义）+ 自定义大小 TextBox（仅自定义时显示）
  - 分卷选择持久化到 AppSettings（SplitSizeTag + CustomSplitSizeMB），下次打开自动恢复
  - 密码模式 RadioButton（密码库/新密码）从上下排列改为左右排列
  - 修复 `TextBox.Watermark` 废弃警告 → 改为 `PlaceholderText`
**2026-07-18** — Phase 2 emoji→PathIcon 替换：预览按钮 + 对话框 + 文件树 + 过滤栏
  - 新增 11 个 Fluent UI 图标 Geometry：IconSubtract/Play/Pause/Previous/Next/ArrowRight/ArrowFitIn/EyeOff/Document/FontDecrease/FontIncrease
  - PreviewPanel.axaml：8 个预览工具栏按钮 emoji（− + ⟲ A− A+ ⏮ ⏯ ⏭）→ PathIcon
  - ConflictDialog + CompressConflictDialog：✏️ → IconEdit，⏭️ → IconArrowRight
  - PasswordDialog：👁 → IconEye；MatchedPasswordDialog：👁🔑🙈→IconEye/EyeOff/Key，✅→IconCheckmark
  - PreviewTreeNode.cs：📁→IconFolder，📄→IconDocument，📄⚠️→IconWarning（冲突节点改用标准警告图标）
  - ResultPreviewService.cs：📂 根节点名 → "解压预览"
  - ResultTreeView.axaml：📂→IconFolder，⚠️→IconWarning；改用 GeometryResourceConverter 动态绑定 PathIcon
  - MainWindow.axaml：⭐收藏夹标题去除 emoji，🔍搜索→IconSearch，⊘排除→IconProhibited
  - 至此 emoji→PathIcon 替换进度：50/75（已替换 66%）
**2026-07-18** — 图标测试窗口 + GIF 预览宽度 Bug 修复
  - 🐛 修复：GIF 预览 `ImageWidth` 缺失赋值（ShowGif 中只设了 ImageHeight 漏了 ImageWidth），导致显示为 `0 × height` 且 ZoomFit 异常
  - 新增 IconTestWindow（图标测试窗口）：列出程序所有图标的位置、名称、类型（emoji/PathIcon/PathIcon-待替换）、来源文件路径和状态
  - 新增 IconTestItem 模型、IconTestViewModel（含 70+ 条图标数据）、GeometryResourceConverter / StringNotEmptyConverter
  - 通过测试菜单可打开图标测试窗口，支持按名称筛选和分类统计
  - 为 .omo/plans/emoji-to-pathicon.md 计划提供实时验证和数据补充
**2026-07-18** — emoji 图标替换为 PathIcon + 文件列表行图标改用系统原生
  - Phase 1：32 个 Fluent UI System Icons 矢量路径批量提取，创建 AppIcons.axaml 资源字典
  - 菜单、工具栏、状态栏、列头、设置分类、对话框等 ~50 处 emoji TextBlock → PathIcon
  - 保留 ~15 个无直接 Fluent UI 对应的 emoji（🚪 ⚙ 🤖 💬 🕐 等）暂不替换
  - Phase 2：新建 Win32IconProvider.cs，通过 SHGetFileInfo+System.Drawing 获取 Windows 系统原生图标
  - IconService 改为 Win32 优先策略：系统图标 > SkiaSharp 自绘图标（非 Windows 回退）
  - 新增 System.Drawing.Common 依赖项（仅 Windows 生效，非 Windows 自动走回退路径）
  - 🐛 修复：ApplySystemTheme 的 MergedDictionaries.Clear() 会清掉 AppIcons.axaml，Clear() 后重载
**2026-07-18** — 压缩设置窗口增强：加密 Tab 整理 + 压缩级别 ComboBox + 加密方法
  - 修复输出模式 RadioButton 偶发不同步：`RefreshOutputPathState()` 进入 Manual 模式时始终还原缓存路径
  - 压缩级别从 Slider 改为 ComboBox，共享数据源 `CompressionOptionData.LevelOptions`
  - 新增 Advanced Tab（Tab 2）存放动态格式选项面板，原 Password/Comment Tab 后移
  - 新增 ZIP 加密方法 ComboBox（AES-256/192/128/ZipCrypto）和 7z 加密文件头 Checkbox
  - "加密压缩包" checkbox 移至 Tab 顶部，取消勾选时隐藏全部密码内容（方案A）
  - 加密方式区域根据格式切换：ZIP→显示 AES 选择，7z→显示加密文件头，tar.gz→禁用 Encrypt 并自动清理
  - 新增空键保护（所有加密相关 key 已注册到 ViewModel LocalizedStrings，消除空白 checkbox）
  - 消耗的加密 key：Compress_EncryptionMethod / Compress_ZipEncryption / Compress_EncryptHeaders
**2026-07-17** — 紧凑度模式 + 上下文工具栏 + 结果预览面板
  - 紧凑度模式：Compact/Normal/Loose 三档，资源框架 + ApplyCompactness 运行时切换
  - 间距资源双键约定：SpacingXxx（double 用于 Spacing）、SpacingXxxThk（Thickness 用于 Margin/Padding）
  - 32 个 .axaml 文件全部替换为 DynamicResource 引用，告别硬编码间距
  - 目录树工具栏：展开/折叠全部、过滤器、显示/隐藏分隔符
  - 文件列表工具栏：选择/反选/展平目录/列排序/地址栏导航
  - 3 列布局重构（树工具栏 ↔ 文件列表工具栏 ↔ 预览面板）
  - ResultTreeView 可复用控件 + 解压/压缩结果预览面板（冲突高亮/过滤器灰显）
  - 提取/压缩设置窗口改为 2 列布局带实时文件树预览
  - UI 调整（2026-07-17）：将目录树和文件列表工具栏的按钮设为紧凑正方形（ToolbarIcon），并把目录树工具栏的三颗按钮从 emoji 文本替换为纯 PathIcon（IconArrowUp / IconChevronLeft / IconPin），保留 ToolTip 以维持可访问性。
**2026-07-16** — 移除 WebView2 依赖：Markdown/HTML/PDF 预览改用纯 .NET 跨平台实现
  - Markdown: Markdig AST → `MarkdownPreviewBuilder` → Avalonia 原生控件树（替代 Markdig→HTML→WebView2）
  - HTML: `ReverseMarkdown` 转为 Markdown → 复用 MarkdownPreviewBuilder 控件树（替代 WebView2 直接渲染）
  - PDF: `UglyToad.PdfPig` + `SkiaSharp` 逐页位图渲染 + 翻页导航（替代 WebView2 加载 PDF）
  - 移除 `Avalonia.Controls.WebView` 包引用和所有 WebView2 相关代码（csproj/axaml/cs）
  - 新增依赖：ReverseMarkdown 4.7.0、PdfPig 0.1.15、PdfPig.Rendering.Skia 0.1.15.4
  - Build 0 errors 0 warnings
**2026-07-16** — 预览两阶段加载：立即信息栏 + 弹跳点加载页 → 异步内容
  - ShowPreviewAsync 拆分 Phase 1（同步显示加载状态+信息栏）与 Phase 2（异步提取后显示内容）
  - `_previewLoadVersion` 版本号守卫防止异步结果覆盖新选择文件
  - PreviewViewModel 新增 `IsLoadingPreview`/`LoadingFileName` 属性和 `ShowLoading()` 方法
  - `OnPreviewTypeChanged` 自动在内容就绪时关闭加载页
  - PreviewPanel.axaml 新增全页居中弹跳点动画加载页，替代旧的 ProgressBar
**2026-07-16** — 修正 ICO BMP 帧 biHeight 翻倍导致的小图标黑色方块
  - `IcoParser.DecodeBmpFrame` 在写入 BMP 文件前修正 DIB header 的 biHeight 为实际像素高度
  - SkiaSharp 多读 pixelHeight 行垃圾数据导致小图标上方渲染出黑色方块
**2026-07-16** — 修复 ICO BMP 帧透明度丢失
  - ICO BMP 帧透明度来自 AND 掩码（1 bit/pixel，位于 XOR 像素数据之后）
  - 解码 XOR 像素后解析 AND 掩码，对掩码位=1 的像素设置 alpha=0
  - AND 掩码在原始 DIB 中 bottom-up 存储，解码后位图 top-down，需 y-mirror
**2026-07-16** — 图片/ICO 预览透明棋盘格背景切换
  - ViewModel 新增 `IsTransparencyBgShown`/`ToggleTransparencyBgCommand`/`HasTransparencyControls`
  - PreviewPanel.axaml 新增 `DrawingBrush` 棋盘格画刷（8×8 平铺）
  - 工具栏新增 🏁 按钮（绑定 `ToggleTransparencyBgCommand`，图片和 ICO 画廊可见）
  - Image/GIF 预览 Image 控件用 Grid 叠加棋盘格 Rectangle，`IsVisible` 绑定 `IsTransparencyBgShown`
**2026-07-16** — PDF 预览性能优化：限制渲染分辨率 + 隐藏工具栏
  - `ShowPdfAsync` 中获取 PDF 页面原始尺寸（PdfPig GetPage），计算合适的缩放比例限制渲染最大宽度 1920/高度 1080
  - `LoadPdfPageAsync` 改用动态 `_pdfRenderScale` 替代硬编码 1.0f
  - 避免大页面 PDF（如键盘图海报）渲染出数百 MB 的超大位图
  - PDF 改为元数据格式 `IsToolbarVisible = false`，对齐其他元数据格式
**2026-07-16** — PDF 预览渲染完成前保留加载状态
  - 将 PreviewType/FormatMetadata/PreviewHeaderText 等 UI 设置移到渲染完成后设置
  - 避免 `OnPreviewTypeChanged` 提前关闭 `IsLoadingPreview` 导致渲染期间显示空白
**2026-07-15** — TabControl UI 细节修复 + 工具栏按钮背景统一
  - TabControl 模板 override 封装 ItemsPresenter 到 Border 设 tab strip 背景 `ThemeHeaderBgBrush` 消除 tab 标题间隙白色断层
  - `TabControl.Padding=0` 消除 ContentPresenter Margin 导致的内容区左右白边
  - 消除 `TabItem:selected` 双下划线；修复 `TabItem:pointerover` hover 色不生效
  - 新增 `ThemeTabHover` 浅蓝色资源
  - ToolbarButton 默认背景改 `ThemeHeaderBgBrush` 与工具栏底色融合
**2026-07-15** — P0-2 压缩选项 + P0-3 魔数检测预览集成
  - AppSettings 新增 10 个压缩属性（格式/压缩级别/编码/方法/固实选项等）
  - DynamicFormatOptionsPanel 从设置读取默认值
  - SettingsWindow 高级选项 UI（压缩选项分组面板）
  - PreviewService.ClassifyPreviewByMagicAsync：魔数优先的格式分类
  - App 启动时初始化魔数检测；ShowPreviewAsync 魔数优先路由 + 扩展名回退
  - FormatMetadata 信息面板显示格式检测结果（冲突时：警告图标 + 扩展名提示）
**2026-07-15** — P0-2 压缩选项统一 + SettingsWindow 分组 + 格式行修复
  - SettingsWindow 压缩选项拆分为 ZIP/7z 两组，与 WPF 布局对齐
  - DynamicFormatOptionsPanel 修复格式切换；补充 ZIP 压缩方法、7z 固实块大小/字典大小/单词大小/匹配器
  - 新增 `CompressionOptionData` 共享类：所有选项列表统一数据源，消除 ViewModel 间不一致
  - 本地化键全部与 WPF 对齐（`FormatOptions_*` ↔ `CompressOpt_*`）
  - CompressSettingsWindow 新增 7z 格式选项和 DynamicFormatOptionsPanel
  - MainWindowViewModel 修复预览信息面板格式行累加
**2026-07-15** — ICO 多帧画廊预览
  - 新增 `IcoParser`：解析 ICO 目录，提取所有帧（PNG 直接解码，BMP 经 SkiaSharp 带 AND 掩码剥离）
  - PreviewViewModel: ShowIcoGallery、IcoFrames 集合、FlattenAlpha 切换
  - PreviewPanel: ItemsControl + WrapPanel 画廊布局，每帧带尺寸标签
  - MainWindowViewModel: `.ico` 文件路由到 ICO 画廊而非 Image 预览
  - 工具栏新增 FlattenAlpha 切换（白色背景上渲染半透明像素）
**2026-07-15** — 预览图像行为一致性与 ZoomFit 自适应视口
  - GIF 魔数路由修复：`FileFormat.Gif` → `PreviewType.Gif`（而非错误地归入图片预览）
  - 9 个元数据格式隐藏空工具栏边框（PE/CSV/SQLite/ISO/Torrent/Office/Video/Audio/Font）
  - ZoomFit 改用实际视口尺寸（`PreviewContentScroller.SizeChanged`）替代固定 600×500
  - ShowImage/ShowGif 初始缩放统一调用 ZoomFit()
  - `_isZoomFitActive` 标记：ZoomFit 模式窗口缩放自动重适应，手动缩放后不覆盖
  - 图像改用 `Width/Height + Stretch=Uniform` 替代 ScaleTransform，修复滚动区空白
**2026-07-14** — TextBox Fluent 主题样式修复
  - Fluent Light 主题 `TextControlBorderBrush`/`TextControlBackground` 遮蔽 `Application.Resources` 覆盖值
  - 改用 `/template/` 选择器绕开限制，直接设置普通状态背景/边框
  - Light/Dark 新增 17 项 `TextControl*` 资源覆盖
**2026-07-13** — UI 功能补齐（对话框 + 控件 + 转换器）
  - 11 个对话框（Elevation×3/AddFavorite/FavoriteManager/ArchiveComment/AppMessageBox/QuickPath/QuickPathPre/ArchiveSaveAs/UnifiedExtract）完整移植
  - 2 个控件（QuickPathControl/DynamicFormatOptionsPanel）+ 1 个转换器（BatchStatusConverters）
  - MainWindowViewModel 5 个新对话框回调；MainWindow Favorites 子菜单
  - 20+ i18n 中英文键；可构建 0 错误
**2026-07-13** — i18n 缺失 key 补齐
  - 扫描代码中 427 个 `LocalizationManager.T()` 引用，补齐 42 个缺失 key
  - 从 WPF 复制 `languages.json`；创建 `Icons/.gitkeep` 保留空目录；复制 `DonateQr.jpg`
**2026-07-09** — 字体预览中文名称优先 + CSV/SQLite DataGrid 修复
  - FontParser name 表解析新增 `lid`（language ID）追踪；同平台下优先取简体中文（lid=0x0804）
  - Avalonia DataGrid `AutoGenerateColumns` 不兼容 `DataView`，改为手动 `SetupDataGridColumns`
  - 修复水平滚动条缺失、列标题不刷新、添加网格线
  - BT 种子文件列表改为目录树结构 (`TorrentTreeNode` + `TreeDataTemplate`)
  - 预览标题使用种子/字体内部名称
**2026-07-06** — 全局界面字体设置 + 文本预览字体隔离
  - 设置窗口外观 Tab 新增"全局界面字体" ComboBox（枚举系统字体）
  - `AppSettings.AppFontFamily` 持久化；`ApplyAppFontFamily()` 启动和保存设置后刷新
  - 文本预览 TextBox 改为绑定 `TextPreviewFontFamily`，避免被全局字体覆盖
  - 文本预览字号调节（A+/A−）即时持久化到 `AppSettings.TextPreviewFontSize`
  - 新增中英文键 `Settings_Preview_FontDefault` / `Settings_Appearance_AppFontFamily`
**2026-07-06** — 进度条 XAML 模板列补齐
  - Size/CompressedSize/Modified/CompressionRatio 四列从 DataGridTextColumn 改为 DataGridTemplateColumn
  - Rectangle 背景色条 + MultiBinding RatioToWidthConverter
  - 视图菜单添加进度条/目录独立基准/信息面板方向三项开关
  - `ArchiveItemModel` 新增 `RatioDisplay`/`RatioSort` 属性
**2026-07-05** — 字体预览自动换行 + 窗口缩放响应
  - `FontPreviewWrapWidth` 属性驱动 SkiaSharp 折行宽度
  - 绑定 `ScrollViewer.Bounds.Width`；`SizeChanged` 200ms 防抖 + 自动刷新位图
**2026-07-05** — PreviewPanel DataContextChanged 事件订阅泄漏修复
  - 解构匿名 lambda 为命名方法，DataContext 变更时先 `-=` 旧 VM 再 `+=` 新 VM
  - `SizeChanged` 提取为独立命名方法只订阅一次
**2026-07-05** — 字体预览性能优化
  - 合并折行和测量为一遍（`List<(string, float)>`，消除重复 `MeasureText`）
  - 缓存字体 bytes + 主题色到内存，避免每次重新读文件 + JSON I/O
  - SKBitmap → WriteableBitmap 直接 `Marshal.Copy` 像素内存，跳过 PNG 编解码往返
**2026-07-04** — 字体预览重构（Avalonia 端）
  - SkiaSharp 字体位图渲染 + CJK 检测自动过滤不支持的样本文字
  - 回退 TextBlock 兜底显示
**2026-07-04** — P0 元数据字段补齐
  - ShowImage 新增 DPI；ShowAudio 新增 BitDepth；ShowOffice 新增 ModifiedDate
  - ShowTorrent 新增 CreationDate/TrackerCount/IsPrivate/AdditionalInfo
**2026-07-02** — 信息面板修复
  - 默认方向改为 Vertical（下方）；"详细信息"移到上方、"基本信息"移到底部
  - 大小/压缩后/压缩率一行三列；底部加间距避免被状态栏遮挡
**2026-07-02** — Phase 10: WPF 功能补齐（进度条/信息面板/状态栏）
  - 状态栏增强：DirStats 目录文件计数 / FilterStats 过滤统计 / EncodingInfo 编码信息 → 6 列布局
  - 预览信息面板：文件元数据侧栏 + 横向/纵向位置切换 `AppSettings.InfoPanelOrientation`
  - 文件列表进度条 DataGridTemplateColumn：Size/CompressedSize/Modified 背景 Rectangle 色条
  - RatioToWidthConverter / BrushResourceConverter，8 色主题资源（亮/暗）
  - 视图菜单开关（进度条/目录独立基准），i18n 中英文键
**2026-07-01** — ExtractSettingsWindow + CompressSettingsWindow GroupBox 重构
  - ExtractSettingsWindow: Separator → 3 Border GroupBox（源文件/目标目录/文件冲突），窗口 530
  - CompressSettingsWindow: 3 TabItem 加 compactTab，General tab 顺序与 WPF 一致
  - 源文件列表带 AddFile/AddFolder/Remove 按钮
  - ViewModel SelectedPaths 改为 ObservableCollection 支持增删；新增 i18n 键
**2026-06-30** — SettingsWindow compactTab 样式 + DonationDialog 修复
  - Tab 标题改用全局 `TabItem.compactTab` class selector（FontSize=18, MinHeight=36）
  - 窗口 720×560；DonationDialog 修复 `avares://DonateQr.png` 崩溃
**2026-06-30** — 测试菜单（16 个窗口可独立打开）
  - 主菜单新增 🧪 测试菜单，内含 16 个可独立打开的对话框/窗口（含默认测试数据）
  - i18n 中英文键，构建零错误
**2026-06-22** — Bugfix: 筛选工具栏尺寸输入框白边 + 空值红框
  - 添加 `NullableLongConverter` 处理空字符串→null 绑定
  - 尺寸 TextBox 加 `Padding="2,0"` `BorderThickness="1"` 消除白边遮挡数字
**2026-06-21** — Phase 9: 文件列表交互补齐
  - DataGrid 添加双击目录进入、Enter/Backspace/Delete 键盘导航
  - 列排序（`..` 置顶 + 目录优先 + 箭头标记），与 WPF 行为保持一致
**2026-06-21** — Phase 8: 设置窗口 TabControl 重构 + i18n 补全 + ComboBox 修复
  - SettingsWindow 重构为完整 TabControl（压缩/解压/上下文菜单/高级/预览）
  - Preview 分 4 子标签页（文本/字体/表格/布局）；新增 70+ i18n 中英文键
  - 修复 Avalonia 12 不支持 `SelectedValuePath`，改用 `ItemsSource` + `SelectedItem` + `Option` 模式
**2026-06-19** — Phase 7: CLI 命令补齐 + IPC 多实例 + 10 个新对话框 + i18n
  - 9 个 CLI 命令 + IPC 多实例（compress/compress-separate/compress-combined）
  - 设置窗口 Extract/ContextMenu/Advanced 三标签页
  - 10 个新对话框：CompressConflictDialog/ConflictDialog/ErrorDialog/PasswordEditDialog/PasswordHelpDialog/LogPrivacyHelpDialog/MatchedPasswordDialog/DonationDialog
  - CompressSettingsWindow Password 标签增强（库模式/新密码模式/强度指示/自动规则）
  - i18n 中英文全键
**2026-06-18** — 暗色菜单弹出面板白色背景 + 前景色修复
  - 添加 `MenuFlyoutPresenterBackground` 修复菜单弹出面板背景
  - 覆盖 14+ Fluent 资源键：MenuFlyoutItem/Button/TabItem/ComboBox/CheckBox 前景色
**2026-06-18** — Bugfix: SQLite 预览文件锁定
  - SqliteConnection 加 `Pooling=False`，防止连接池在 Dispose 后仍持文件句柄
**2026-06-18** — Bugfix: 按钮悬停黑白色
  - FluentTheme 用黑白资源覆盖按钮 ContentPresenter 的 `:pointerover`/`:pressed` 背景
  - 添加 14 个 Fluent 资源覆盖至 ThemeLight/ThemeDark
**2026-06-17** — Phase 6: 样式统一与视觉打磨
  - 全局控件 CornerRadius 6px + Transitions (0.15s)
  - TextBox/ComboBox 焦点高亮 + Dialog Padding 统一 16
**2026-06-17** — Phase 5: 工具栏按钮样式重构
  - Button/ToggleButton 统一样式类，消除重复属性实例，按钮高度 42→54
**2026-06-15** — Phase 4: App.axaml 统一控件样式
  - 移除 WPF 风格样式，适配 Avalonia 原生样式系统
**2026-06-11** — Phase 0: 项目骨架（首次提交）
  - 新建 `src/MantisZip.UI.Avalonia/`（net9.0 + MVVM + Skia），目标跨平台
  - 文件浏览（ListBox + 列头）+ 文本预览（编码检测）+ CSV 预览（DataView）+ PE 元数据预览
  - DataGrid v12.0.0 主题资源为空，改 ListBox + ItemsControl 替代

---

## 共享层（Core / ShellExt / 构建）
这些变更影响两项目共用代码，按时间从新到旧排列。

#### v0.5.10 (2026-12-14) Core 临时目录根可注入：便携模式不再往系统 TEMP 写临时文件

  - **触发**：v0.5.10 阶段第五项，计划 `core-temp-root-injectable.md`（P2，2-3h）。开工前核 `AppConstants.Version` = `0.5.10`，与档位一致。
  - **缺口**：便携模式（`Portable.txt` → exe 旁 `Data/`）已把 UI 层全部路径重定向到 `DataDir`，但 Core 层十余处 `Path.Combine(Path.GetTempPath(), ...)` 写死了系统 TEMP ⇒ 「便携 = 不污染系统」在压缩/解压主路径上并不成立。用户拍板选「全量对齐：10 处 + 空间预检」。
  - **实测是 11 处落点 + 1 处预检（立项写的 6 处已过期）**：立项后新增了 5 处「无 `MantisZip` 子目录」的直接落点 —— `mz_ngroup_*`（N 组并行压缩分组目录，`ZipEngine.Compress.cs` 与 `ZipEngine.CompressGroup.cs` 各一处）、`mantiszip_mt_*`（多线程临时包，同样两处）、`mantiszip_mt_dir_*`（目录镜像，为让 7z 保留相对路径）。它们形状与 `%TEMP%\MantisZip\<sub>` 不同，只按立项表搜索会漏掉。
  - **第 12 处才是真正的坑：空间预检**。`IsMultiThreadedEligible` 里原本 `new DriveInfo(Path.GetPathRoot(Path.GetTempPath())).AvailableFreeSpace`，判断「临时盘放不放得下 2× 输入」，不足则回落串行。只改落点不改它，便携模式（exe 在 D:、`%TEMP%` 在 C:）会「往 D: 写、按 C: 判空间」——C: 宽裕就照走 MT，D: 写满时压缩中途失败，而报错指向的是输出盘或无盘符，排查成本极高。
  - **新增 `src/MantisZip.Core/Utils/TempPaths.cs`**（`internal static`）：`Dir`（当前生效根）、`GetTempDir(subDir)`、`DriveRoot`（`Path.GetPathRoot(Dir)`，给预检用）、`DirOverride`（`Func<string?>?`）、`UseIsolatedDirForTests`（测试钩子，句柄栈式恢复）。**惰性 `Func` 而非 `string`**：便携判定依赖 exe 旁 `Portable.txt`，属启动早期确定的进程级状态，惰性求值避免「注入早于判定完成」的顺序依赖。
  - **与立项方案的两处偏差**：① 立项写 `public static` + `Func<string>?`，落地是 `internal static` + `Func<string?>?` —— Core 的三处 `InternalsVisibleTo`（UI / `MantisZip.Tests` / `MantisZip.UI.Avalonia.Tests`）已覆盖，`internal` 足够且不扩大公开 API；用 `string?` 表达「未注入」比靠委托为 null 更贴近事实，两条通道收敛到同一回落分支。② 立项要求 WPF 同步注入 —— WPF 已删除。
  - **注入点**：`src/MantisZip.UI.Avalonia/App.axaml.cs` 的 `OnFrameworkInitializationCompleted`，紧跟 `CoreLog.Initialize` 之后、`CleanTempOnStartupCore` 与 CLI 分发之前 ⇒ 覆盖正常启动、CLI 压缩、CLI 解压、Shell 拉起全部路径。写的是 `TempPaths.DirOverride = AppSettings.GetTempDir;`（方法组，天然惰性），不复制 `GetTempDir()` 的实现。
  - **默认行为逐字节不变**：未注入时 `Dir` 恒为 `Path.Combine(Path.GetTempPath(), "MantisZip")`，与改造前完全相同 —— ShellExt 与 Core 测试这类不注入的宿主不受影响。空白串 / null 注入同样回落到默认值（否则临时根变成空路径，文件会写到当前工作目录）。
  - **测试**：新增 `tests/MantisZip.Tests/Utils/TempPathsTests.cs` 6 例（默认回落逐字节比对 / 注入跟随 / `DriveRoot` 跟随 / 嵌套句柄栈式恢复 / 空白与 null 注入回落）；新增 `TempPathsCollection.cs` 声明 `[CollectionDefinition("TempPaths", DisableParallelization = true)]` —— 本组用例改进程级静态，与「快照 `%TEMP%\MantisZip\HeadExtract`」那类用例并行交错会偶发红，且只在特定调度下出现、复现成本极高（与 `ArchiveHeadMemory` / `RegistryTests` 同一处置）。
  - **顺带修掉一个会让断言恒真通过的写法**：`ArchiveEntryToMemoryTests.SnapshotHeadExtractDir` 原本把根写死成 `Path.Combine(Path.GetTempPath(), "MantisZip", "HeadExtract")`，改成 `TempPaths.GetTempDir("HeadExtract")`。不修的话，一旦注入生效，这个快照会一直看着一个已经没人写的目录、`DoesNotContain` 永远成立 —— 测试还是绿的，但它已经不再检查任何东西。
  - **验证**：`-Task build -Target core/avalonia/tests` 全 0 错误；`-Task test -Target tests` 通过、`TempPathsTests` 单跑 6/6；`-Task test -Target ui-tests` 通过（65.4s）；`-Task guards` 14 项全通过。
  - **未做（明确留白）**：① 便携模式真机验收 —— 需在带 `Portable.txt` 的目录跑一次「压缩大目录 + 打开字体/元数据预览」确认 `Data/Temp` 下出现 `Rebuild` / `DeleteTemp` / `HeadExtract` / `Fonts` 子目录且系统 `%TEMP%\MantisZip` 不再新增文件，本机为无头会话做不了；② UI 层 `PreviewViewModel` 那两处 `%TEMP%\MantisZip\Preview` 硬编码未一并改（用户定的范围是 Core 层 10 处 + 预检），它们与 `AppSettings.GetTempDir()` 同值，但便携模式下会成为同一缺口的下一个来源。

#### v0.5.9 (2026-12-10) 修复：WinZip AES 密码校验写死 offset 0，首个加密条目在目录条目之后时正确密码被判错（issue #98）

  - **起因**：issue #98 报告「加密 ZIP 输入正确密码仍提示密码错误」，报告者的包是 7-Zip 打的。复核他的包字节布局后确认与密码编码（#91）无关——那批缺陷已在 v0.5.8 修完，这里的包用的是纯 ASCII 密码。
  - **根因**：`src/MantisZip.Core/Utils/ZipEntryAccess.cs` 的 `VerifyAesPassword` 调私有方法 `OpenArchiveFile(archivePath, out dataStart)`，后者内部写死 `ReadDataStart(fs, 0)`。ZIP 规范允许在首个加密条目之前放**未加密的目录条目**（7-Zip 收目录时会写 `folder/`，method=0、flags=0、compsize=0），此时加密条目的 `LocalHeaderOffset != 0`，从 offset 0 读出的「salt」其实是下一个 LFH 的签名 `50 4B 03 04`、verifier 读到 `0000` ⇒ PBKDF2 派生值与包里存的恒不相等，**正确密码 100% 被判错**。实测语料 `folder/sample.txt` 的真实数据区在 95，误读起点是 37，两处派生出的 verifier 分别是 `0e75`（匹配）与 `2bf3`（不匹配）。
  - **为什么症状极其误导**：解压路径 `OpenAesReadStream` 一直用的是 `ReadDataStart(fs, info.LocalHeaderOffset)`，从来没有这个缺陷。所以用户看到的是「包能打开、条目列得出来、拖去 7-Zip 也能解，只有本应用说密码错」。这也是同一类包在「纯文件、无目录条目」时不复现的原因——那种包第一个条目就在 offset 0，恰好被写死的 0 蒙对。
  - **影响面**：`VerifyAesPassword` 经 `QuickVerifyPassword` / `QuickVerifyPasswordEx` 扇出到 7 处 UI 与 CLI 调用点（打开包时的 Phase B 校验、会话缓存密码复核、解压窗手动解锁、`PasswordRetryLoop`、CLI `ResolveCliPassword`）——**任一路径遇到这种包都判错**，不是只在打开时错一次。修复后同时覆盖这 7 处，无需改调用方。
  - **改法**：`VerifyAesPassword` 内改为 `using var fs = File.Open(...); long dataStart = ReadDataStart(fs, info.Value.LocalHeaderOffset);`，删除 `OpenArchiveFile`（全仓唯一调用者就是它，`grep OpenArchiveFile` 归零）；`ReadDataStart` 的 XML 注释补一段 `<para>` 明确「调用方必须传当前条目自己的偏移，不能用 0 代替，因为第一个条目可能是未加密的目录条目」，让下一个人改代码时先看到这条约束。
  - **为什么顺手删而不保留重载**：`OpenArchiveFile` 的签名把「打开文件」和「定位到 offset 0」绑死，只要它还在，下一次复用就会复制同一个 bug。删掉后 `ReadDataStart` 成为唯一入口且必须显式传偏移，编译器替你记住这条契约。
  - **语料**：新增 `tests/corpus/winzip-aes/aes-after-folder.zip`（349 B，7-Zip 26.02 用 `7z a -tzip -mem=AES256 -poffset-test aes-after-folder.zip folder` 生成，SHA-256 `9a8642…4791`），布局 = LFH@0 `folder/`（Store、未加密、数据区 37）+ LFH@37 `folder/sample.txt`（AES-256/Deflate、数据区 95），只有一条真实文件。**必须传目录才能造出这个形状**：`7z a ... folder/sample.txt` 只写 1 个条目在 offset 0，MantisZip 自己的压缩路径（只收集文件路径、不写目录条目）同样造不出来，所以这个缺陷一直活到用户从外面拿包进来。README 里记了生成命令、字节布局表与「换 7-Zip 版本需重新核对偏移」的警告。
  - **回归测试**（`tests/MantisZip.Tests/ZipWinZipAesTests.cs` 新增 3 例）：① `VerifyAesPassword_FirstAesEntryAfterDirectory_ReturnsTrue` 用真实 7-Zip 语料，同时断言错密码仍为 `false`（防「恒返回 true」式假修复）② `OpenReadStream_FirstAesEntryAfterDirectory_DecryptsContent` 解出 `test\n`，把「解压路径本来就对」钉住，避免将来有人把两处逻辑合并成一处又搞错 ③ `VerifyAesPassword_AesEntryAfterDirectory_ReturnsTrue` 用 SharpZipLib 现场造包（先写 `folder/` 再写 AES 条目），做不依赖外部工具的等价覆盖。
  - **红绿验证**：把修复临时回退成 `ReadDataStart(fs, 0)` 后重跑，①③ 准确转红、② 仍绿，恢复后 21 例全绿；② 在修复前后都绿——这个「没变红」本身就是证据：缺陷只在校验路径，解压路径从未受影响。
  - **验证**：`-Task build -Target core` 0 警告；`-Task test -Target tests` 通过（23.9s，2 条存量警告）；`--filter FullyQualifiedName~ZipWinZipAesTests` 21 例全过。

#### v0.5.9 (2026-12-10) 修复：损坏的 AES 压缩包被报成「密码错误」（issue #98 同片代码）

  - **起因**：修 issue #98 时顺手看到 `VerifyAesPassword` 末尾的 `catch (InvalidFormatException) { return false; }` ——「读不到 verifier」和「密码不对」在返回值上是同一个 `false`，于是**包坏了也会被报成密码错**。用户于是对着一个永远打不开的包反复重输密码。
  - **为什么 AES 这一条能安全区分，而 7z 不能**：WinZip AES 条目带 2 字节 verifier，密码对不对是**确定性**判定——读到了 verifier，匹配与否就是结论；读不到（本地头签名缺失 / `0x9901` 扩展字段非法 / 密文长度算不出来），只能是包结构坏了。两者不重叠。7z 与 ZipCrypto 则相反：AES-CBC 下错密码本身就表现为 `data error`，与真损坏同信号，**分不出来**，那部分维持原样并留在 `docs/KNOWN_ISSUES.md` 的 KI-016。
  - **改法**：`ZipEntryAccess` 新增三态 `enum AesPasswordCheck { Match, Mismatch, ArchiveDamaged }` 与 `CheckAesPassword`；`VerifyAesPassword` 保留为 `CheckAesPassword(...) == Match` 的薄壳（既有 8 处调用方零改动、语义不变）。`PasswordService.QuickVerifyPasswordEx` 先做三态判定，命中 `ArchiveDamaged` 直接返回 `CorruptedOrInvalid`，不再落到「bool 为 false ⇒ 密码错」的死路。
  - **为什么只改 `QuickVerifyPasswordEx` 而不动 `QuickVerifyPassword`**：后者返回 `bool`，调用方（Phase B 会话密码复核等）只需要「这个密码能不能用」，损坏包最终仍会在后续加载里以真实错误暴露；要改它就得改签名并波及 8 处调用点，收益不抵风险。`QuickVerifyPasswordEx` 才是**面向用户报文案**的那一层，修在这里恰好覆盖全部 12 处「损坏 / 密码错」分支。
  - **回归测试**：Core 层 `CheckAesPassword_CorruptLocalHeader_ReturnsArchiveDamaged`（SharpZipLib 造包后抹掉加密条目的 LFH 签名，断言正确密码与错密码**都**是 `ArchiveDamaged`）；UI 层 `QuickVerifyPasswordEx_CorruptAesLocalHeader_ReturnsCorruptedOrInvalid`（同样手法走公开入口，断言 `CorruptedOrInvalid`）。两条都先断言完好包是 `Match`/`Mismatch` 再做破坏，避免把「恒返回损坏」当成修好。
  - **红绿验证**：把三态折回 `Mismatch` 后，Core 用例准确转红（`Expected: ArchiveDamaged / Actual: Mismatch`）；把 `QuickVerifyPasswordEx` 的三态分支摘掉后，UI 用例转红（`Expected: CorruptedOrInvalid / Actual: WrongPassword`）。恢复后两个套件全绿。
  - **验证**：`-Task build -Target core` 与 `-Target avalonia` 均 0 警告；`-Task test -Target tests`、`-Target ui-tests` 全量通过；`-Task check`、`-Task guards`、`-Task i18n` 全绿。

#### v0.5.9 (2026-12-03) 构建：`*.lscache` 停止入库，清掉误提交两年的 IDE 缓存

  - **起因**：`git status` 里长期挂着两个「改了但没人想提交」的文件——`src/MantisZip.Core/MantisZip.Core.csproj.lscache` 与 `tests/MantisZip.Tests/MantisZip.Tests.csproj.lscache`。用户问「这些文件有用吗」，核对后发现它们不是本项目产物，而是 **C# Dev Kit 的语言服务缓存**，文件头自己写着「It is not intended for manual editing. It can safely be deleted and will be regenerated automatically」。
  - **为什么一直在库里**：`64edbccc`（v0.2.5，2026-05-15）被 `git add` 一次性带进来，`.gitignore` 当时没有对应规则。此后每次打开 VS Code 都会重写这两个文件，于是谁都看到两个「莫名改动」、谁都不敢删。`git log --diff-filter=A -- "*.lscache"` 确认它们只在这一笔里新增过。
  - **改法**：`.gitignore` 的 `# .NET` 段加 `*.lscache`（附一行说明它是什么、为什么排除）；`git rm --cached` 两个文件（**不加 `--force` 之外任何参数、不动工作区副本**，本机文件仍在，只是不再被跟踪）。
  - **为什么不顺手清 `bin/` / `obj/` 的存量**：`git ls-files` 显示还有 37 个构建产物被跟踪，全部集中在 `test_encoding/`（6 个 `bin/Debug/net9.0/` + 31 个 `obj/`），合计 0.6MB。那是编码调试工具目录，与本次诉求无关，**另开一次清理**以免一个提交同时改两件事。已在下方「已知遗留」记一笔。
  - **验证**：`git status` 从「2 个 M」变成「`.gitignore` 的 M + 两个 D」，`git ls-files "*.lscache"` 返回空，工作区两个文件仍在（5455 / 11536 字节）。

#### v0.5.6 (2026-11-05) 修复：新增 `ArchiveEngineFactory.ResolveReaderFormat` —— 「格式身份」单一入口（KI-017）
  - **起因**：修完上一节「加密 solid 分卷进不了批量」后复查同一条线，发现分卷闸门是**两处**用了错的键：一处是批量计划里的 `GetFormatByExtension`（上一节已修），另一处是整个 UI 的 `_currentFormat`。
  - **根因**：`GetFormatByExtension` 纯按扩展名查表，`1.7z.001` 只认得到 `.001`，落到 `_ => ArchiveFormat.Zip`（注释明说这是「载荷兜底」，对 SFX 以外的写法没有意义）；而 `GetEngineByExtension` 有分卷特判、`ArchiveEntryExtractor.ResolveDispatchFormat` 有 SFX 特判 ⇒ **同一个路径有三种「格式」答案**。UI 拿错的答案去调 SharpCompress，分卷包/SFX 的预览与单条提取稳定报 `Failed to locate the Zip Header`。
  - **改法**：`src/MantisZip.Core/Abstractions/ArchiveEngine.cs` 新增 `public static ArchiveFormat ResolveReaderFormat(string filePath)`，语义 =「谁能读这个路径」：① 分卷（`ArchiveVolumeSet.TryGetVolumeBase` 命中基名）且基名是 Zip/7z/Rar ⇒ `SevenZip`（7z.dll 是唯一能读多卷的读取器），基名是别的（`pack.tar.001`）⇒ 按基名返回；② 扩展名**不在** `ArchiveExtensionCatalog` 里才探 `SfxProbe.TryGetPayloadFormat`（`MZ` + 内嵌 zip/7z/RAR ⇒ `SevenZip`），保证 `GetFormat` 这个高频调用不会每次都读盘；③ 末行回落 `GetFormatByExtension`。`ArchiveFormatHelper.GetFormat` 改为委派它（UI 侧因此只剩一个入口），`ExtractFlow.CanSeedEntries` 与 `SevenZipEngine.ListEntriesAsync` 的直判点同步改为「先取分卷基名」——后者顺带修掉 `IsEncrypted` 的 ISO 误标，前者修掉 `pack.tar.001` 绕过「TAR 不播种」的漏洞。
  - **回归测试**：`tests/MantisZip.Tests/Utils/ReaderFormatResolutionTests.cs` 20 例（8 种分卷命名、`pack.tar.001`、普通 `.zip/.jar/.7z/.rar/.iso/.tar/.tar.gz/.tgz`、PKZIP 跨卷末卷 `.zip`、SFX `.exe`、未知扩展名载荷兜底、分卷「引擎路由 ↔ 格式身份」一致性）；`tests/MantisZip.Tests/Engines/SplitVolumeSevenZipEnginePreviewTests.cs` 3 例用 `tests/corpus/corrupt-archives/` 的分卷语料真跑单条预览与单条提取（无 7z.dll 跳过）。
  - **防复发**：`-Task guards` 新增 `formatidentity`（禁止 UI 绕过 `ArchiveFormatHelper.GetFormat`、要求 `ResolveReaderFormat` 同时具备分卷锚定与 SFX 探测、分卷只读闸门必须存在），见 `docs/MAINTENANCE.md` §4。
  - **文档**：`docs/ARCHITECTURE.md` 的「`_currentFormat` classification」段改写为「格式身份 = 谁能读」，并在分卷章节点出新的消费者；`docs/KNOWN_ISSUES.md` 登记 KI-017 并归档。
  - **验证**：`build -Target core` / `-Target avalonia` 各 0 警告；`test -Target tests` 全绿（新增 23 例真跑通过）；`-Task guards` 9 项全绿。

#### v0.5.6 (2026-11-05) 性能：加密 solid 7z 解压改走批量接口（295s → 3.1s），顺带修掉分卷包进不了批量
  - **起因**（用户报障，`E:\share\2026\zp\ttt\b\1.7z.001`）：5 卷 48MB / 309 文件 / 13 blocks / `LZMA2:25 BCJ 7zAES` / `Solid = +` 的加密分卷包，Bandizip 原地解压约 5s，本应用「几十秒」以上。
  - **根因一：加密闸门**。`SevenZipEngine.BuildBulkPlanAsync` 有 `if (hasEncrypted || !string.IsNullOrEmpty(password)) return null;`（计划 §5.10 原文「批量接口在加密 solid 上的密码行为未验证，收益不确定、风险不对称」），加密包因此永远退回逐条目 `ExtractFile` —— solid 包每解一个条目都要重解整块，成本随条目在流中的位置线性增长：探针采样 24 条跨包均匀文件，平均 1109ms/条（103B 的小文件也要 47ms、包尾 15KB 的 1865ms），外推 309 条 **343s**；实跑逐条目 **295–400s**。
  - **根因二：分卷格式判定**。同方法的格式闸门用 `ArchiveEngineFactory.GetFormatByExtension(archivePath)`，`1.7z.001` 只认得到 `.001`，落到 `_ => ArchiveFormat.Zip` 默认分支 ⇒ **连非加密分卷包也走不进批量**（计划期夹具都是单卷 `.7z`，没人踩到）。只改加密闸门时实测仍 295s，正是被这一条拦住。
  - **改法**（`src/MantisZip.Core/Engines/SevenZipEngine.cs`）：① 删掉加密闸门，只保留 `options?.ErrorResolver != null` 与 `!extractor.IsSolid`；② 格式判定改为 `ArchiveVolumeSet.TryGetVolumeBase(archivePath, out var base, out _) ? base : archivePath` 再配 `SfxProbe.TryGetPayloadFormat` 优先；③ 选中解压 `CanUseBulk()` 同步删掉 `password == null` 与 `!selectedFiles.Any(e => e.Encrypted)`，现为 `EnableBulkSolidExtract && IsSolid && ErrorResolver == null && 选中非目录条目 ≥ 2`。
  - **放开前的三项验证**（同包探针）：① 批量**覆盖**目标已存在文件（6B 占位 → 9431B 归档大小）；② 同 solid 块的**未选中**条目也会触发 `FileExtractionFinished`（选中 10 条、finished 事件 24 个）⇒ 引擎 `indexMap.TryGetValue` 过滤必须保留（两个入口都已具备）；③ 错误密码时批量与逐条目抛**完全相同**的异常（`ExtractionFailedException: ... File is corrupted. Data error has occured.`，HResult 0x80131500）⇒ 用户体验不变。
  - **实测**（走产品代码 `SevenZipEngine.ExtractAsync` / `ExtractEntriesAsync`）：全量 309 文件 **3095ms**（succeeded=309、failed=0、缺失 0、大小不符 0、Completed 事件 309）；选中 60/309 条 **2210ms**（落盘 60、暂存目录已清）。同机 Bandizip ≈5s。
  - **回归测试**：新增 `tests/MantisZip.Tests/Engines/SevenZipEngineEncryptedBulkExtractTests.cs` 3 例（夹具现场用 7z.dll 造 30+30 条加密 solid 包，无 7z.dll 则跳过）—— 全量解出且逐条目状态一条不落、`Skip` 冲突策略保留既有文件、选中解压只落选中条目且暂存目录清空。类名带 `SevenZipEngine` 以沿用 CI 的 `FullyQualifiedName!~SevenZipEngine` 过滤。
  - **已知遗留（既有行为，未修）**：错误密码的异常消息含 `data error`，`src/MantisZip.UI.Avalonia/Services/ArchiveService.cs:29` 的 `IsPasswordRelatedError` 据此判成「文件损坏」而不走 `PasswordRetryLoop`——逐条目时代同样如此，与本次改动无关，已登记为 **KI-016**。
  - **文档**：`docs/ARCHITECTURE.md` §7z solid 批量解压分流 的分流条件表、覆盖范围表同步（删「无密码且无加密条目」，补分卷基名判定与加密放开的验证结论）；计划 `.omo/plans/已完成/sevenzip-solid-extract-batch.md` 的 §5.10 / §12 / §13 回填 + 新增「后续：加密 solid 放开（2026-11-05）」记录段。
  - **验证**：`build -Target core` / `build -Target avalonia` 各 0 警告；`test -Target tests` 全绿（仅 2 条存量警告）；`test -Target ui-tests` 42.5s 全绿；新增 3 例单独跑 `--filter` 全绿（239/382/411ms，确认真跑了而非跳过）。

#### v0.5.5 (2026-10-31) `PeParser` 修正 PE32+ 可选头偏移与版本资源块对齐
  - **触发**：issue #74（exe 预览标题是临时文件名 + 信息太少）排查中发现 64 位 exe 的版本资源整体读不到。
  - **PE32+ 偏移**：`Subsystem` `opt+72` → `+68`、`NumberOfRvaAndSizes` `opt+112` → `+108`、DataDirectory 基址 `+116` → `+112`（PE32 分支不变）。错误偏移让资源目录 RVA 恒为 0，版本资源无从读起，子系统还会读到 `SizeOfStackReserve` 低字节。
  - **版本资源块对齐**：`ParseVersionInfo` 三处 `Seek(start + length)` 改为 `Seek(AlignUp(start + length))`（`(pos + 3) & ~3`）。VS_VERSIONINFO 的 `wLength` 不保证 4 的倍数（真实样本 `7z.exe` 的 CompanyName 报 50、实际占 52），直跳会落在填充字节上，后续 String 条目全部解析失败。
  - **验证**：`PeParser` 对 `CalcXP.exe`（x86）/ `7z.exe` / `notepad.exe` / `MantisZip.UI.Avalonia.exe`（x64）的 ProductName、Company、FileVersion、ProductVersion、FileDescription 与 `System.Diagnostics.FileVersionInfo` 一致。新增 `tests/MantisZip.Tests/Utils/PeParserTests.cs` 6 例（PE32/PE32+ 子系统偏移、非 PE 返回 null、未对齐版本块后仍能读到后续键、架构字段）。
  - **补齐字段（同日后续）**：`FileFormatInfo` 新增 `LegalCopyright` / `OriginalFilename` / `Language`（FileDescription 复用 `AdditionalInfo`）；`FindVersionResourceData` 追加 `out ushort languageId`（资源叶子条目的 name/id），`ParseVersionInfo` 追加 `out originalFilename`，`ResolveLanguageName(ushort)` 用 `CultureInfo.GetCultureInfo(id).DisplayName` 取名、未知回落 `0x0409` 形式。`PeParserTests` 增至 8 例（扩展字段 + 语言派生）。
#### v0.5.5 (2026-10-31) 分卷集三种命名统一 + 新增 RAR5 块链结构校验
  - **触发**：issue #68 那条「测试 V0.5.4」评论里 ②③ 两项 —— ②「WinRAR 分割包故意改坏，测试压缩包仍报完好」，③「打开对话框只列 `TEST.7z.001`、不列 `TEST.7z.002`」。两项都是 #69 / #70 的既有修复只覆盖了 `.NNN` 命名的残留。
  - **复现夹具**：本机 WinRAR 7.00（`D:\Programmes\Total Commander\TOOLS\Archieve\WinRARx64\Rar.exe`）现造 `.partN.rar` 真分卷（`-v100k -ma5`，4 卷、末卷 94413B）与 5 个变体（中间卷数据翻反 / 末卷头部翻反 / 末卷**尾部**翻反 / 缺末卷 / 中间卷截断）。注意 RAR 7 已移除 `-ma4`、`-vn` 对 RAR5 无效 ⇒ 本机造不出旧式 `.rar/.r00` 与 RAR4 分卷。
  - **① 命名不在识别范围**：`ArchiveVolumeSet` 原本只认 `\.(\d{3})$`，`rar5set.part2.rar` 完全不被当分卷 ⇒ 引擎不回溯首卷（从 part2 打开 `TestArchive` 必失败，实测既使包完好也是 false）、删源包只删一卷、选择器里 `part2.rar` 因扩展名 `.rar` 撞进列表而 `.7z.002` 被隐藏（`MatchesFileFilter` 只做扩展名相等比较，分卷模式只有 `*.001`）。
  - **② 漏检根因**：末卷**尾部**（end-of-archive 块头）被翻反时，`7z.dll` 的整包 `Check()` 仍返回 true —— 同机 `7z.exe t` 报 `ERRORS: Headers Error`、`UnRAR.exe t` 报「检测到损坏的文件头」，说明该处 CRC 只由块头自证、7z.dll 不校验卷尾。中间卷数据区翻反、末卷头部翻反都能被 `Check()` 抓到，唯独这个位置漏。
  - **`src/MantisZip.Core/Utils/ArchiveVolumeSet.cs`（重写）**：新增 `public enum VolumeSetKind { None, Numeric, RarPart, RarOld }`，三种命名的解析由 `GetVolumeSetKind` / `TryGetVolumeBase` 统一（`name.001` 剥数字后缀；`name.partN.rar` → 基名 `name.rar` + 序号 N；`name.r00` → 基名 `name.rar` + 序号 N+2）。`EnumerateVolumes` 按形态枚举（`.r00` 旧式从 `name.rar` 首卷起、`partN` 保留卷号位宽），`FindFirstVolume` 取枚举首项，`HasVolumeSuffix` 同步覆盖三种。新增两个消费者入口：`GetVolumeWatchFilter(path)`（`ArchiveFileGuard` 的 `FileSystemWatcher` 过滤器统一由它给出 —— 数字后缀 `<base>.*`、partN `<root>.part*.rar`、旧式 `<root>.*`）与 `MatchesArchiveExtension(path, ext)`（要求基名以该扩展名结尾，文件选择器据此把同一套分卷全部列出）。`VolumeFilterPatterns` 仍是 `["*.001"]`（只做「让 `.001` 出现在筛选里」这一件事，真实过滤交给上面的匹配方法）。
  - **`src/MantisZip.Core/Utils/RarHeaderValidator.cs`（新增）**：`public enum RarStructureStatus { Unknown, Intact, Broken }`，`Validate(path)` / `Validate(path, out string? failureReason)` 对整套分卷逐卷走 RAR5 块链 —— 块结构 `CRC32(4B) + HeaderSize(vint) + 头部`，CRC 覆盖「`HeaderSize` 字段起至头部末尾」；按 `HeaderFlags` 的 `0x0001`（extras 区）/`0x0002`（数据区）读出对应变长整数并**按 `DataSize` 跳过数据区**（第一版原型漏跳，把数据当块头、在文件末尾误报 CRC 不符）；每个卷必须以 end-of-archive 块（type 5）收尾，非末卷的 `EndFlags` bit0 必须为 1、末卷必须为 0（不一致 = 缺卷或多卷），块越界/截断一律 `Broken`，≤1KB 的全零尾部算作对齐填充。块类型 4（头加密）直接返回 `Unknown`，非 RAR5 签名返回 `Unknown`，读文件异常也返回 `Unknown` —— 校验器只负责「确定坏」，不敢断定「好」的时候不吭声。
  - **挂载点**：`SevenZipEngine.TestArchiveAsync` 在 `extractor.Check()` 通过之后才跑结构校验；`Broken` 时置 `valid = false` 并把 `checkError` 设为带原因的 `InvalidDataException`，随后沿用既有失败路径（逐条目试提取 → 一条都没失败时用 `checkError` 报整包失败）。**打开路径刻意不挂**：`ArchiveHeaderProbe.Probe` 仍只看签名，避免把一个有效包在「打开」时误判「文件损坏」弹错。
  - **UI 侧**：`CustomFilePickerControl.MatchesFileFilter` 在扩展名相等失败后追加一遍 `ArchiveVolumeSet.MatchesArchiveExtension` 回退，`ArchiveFileGuard` 的过滤器改调 `GetVolumeWatchFilter` —— 后者原本自己拼 `Path.GetFileName(volumeBase) + ".*"`，对 `partN` 形态会漏掉后续卷。
  - **测试**：新建 `tests/MantisZip.Tests/Utils/RarHeaderValidatorTests.cs` 8 例（单卷 / 分卷 / 末卷尾部翻反 / 缺末卷 / 中间卷截断 / 中间卷数据翻反仍 Intact / RAR4 语料 Unknown / 非 RAR 与空串 Unknown）；`ArchiveVolumeSetTests` 追加 7 例（三种命名解析、partN 枚举连续、旧式带首卷、`FindFirstVolume` 从 part3 回 part1、`GetVolumeWatchFilter` 四种形态、`MatchesArchiveExtension` 正反例）；`SplitArchiveTests` 追加 4 例（RAR5 分卷列条目与解压、完好分卷 `TestArchive` 通过、末卷尾部翻反失败、缺末卷失败）。语料新增 `tests/corpus/rar5/`（`valid-rar5.rar` 61780B + `valid-rar5-split.part1..4.rar`，`-v16k`）。
  - **验证**：Core / Avalonia（Release）0 警告；`tests` 全绿（2 条存量警告）；`guards` 8/8；端到端对 7 个真分卷变体跑 `EnumerateVolumes` / `FindFirstVolume` / `GetEngineByExtension` / `ListEntriesAsync` / `TestArchiveAsync`，判定全部符合预期（完好包从任何一卷打开都能列出 3 条目；末卷尾部翻反、缺末卷、中间卷截断、末卷头部翻反、中间卷数据翻反全部 `TestArchive=False`）。
  - **边界**：RAR4 分卷不做块链校验（块结构与 RAR5 不同，本机也无 RAR4 分卷生成能力）→ 登记 `KI-010`；`.partN.rar` 形状但其实是单卷的归档会被认成分卷，从而禁止「增删条目」（极少见，暂不特殊处理）。

#### v0.5.5 (2026-10-31) 自解压 exe 探测重写（PE 感知有界扫描）+ 新增 `SevenZipExtractorFactory`
  - **触发**：用户实测两个真实 SFX（7z / WinRAR 制作）仍打不开，v0.5.4 的 SFX 支持在真实样本上等于无效。诊断见 Avalonia 区同日期条目（根因：8KB 尾窗够不着、SharpSevenZip 逐格式试探对大桩 SFX 失效）。
  - **`src/MantisZip.Core/Utils/SfxProbe.cs`（重写）**：新增 `public enum SfxPayloadKind { Unknown, Zip, SevenZip, Rar4, Rar5 }`；常量 `HeaderWindowBytes = 16KB` / `TailWindowBytes = 8KB` / `ForwardScanBytes = 1MB` / `ScanChunkBytes = 64KB`。`TryDetectPayload(path, out kind)` 的检测顺序：① `TryGetImageEnd` 解析 PE 镜像末尾（DOS `e_lfanew` → `PE\0\0` → COFF `NumberOfSections` / `SizeOfOptionalHeader` → 每节 `PointerToRawData + SizeOfRawData` 取最大，跳过全 0 节，且必须 ≤ 文件长度），成功则 `ScanForPayload(imageEnd, min(length, imageEnd + 1MB))`；② 头窗 `TryDetectKindInBuffer`；③ 尾窗扫描 —— 命中即停。`TryDetectKindInBuffer` 取缓冲区中**最先出现**的签名，RAR 再读签名后第 8 字节（`0x01` → Rar5，其余 → Rar4）。签名仍只认 `PK\x03\x04` / `37 7A BC AF 27 1C` / `52 61 72 21 1A 07`，**不认** 2 字节 gzip。旧的 `TryDetectEmbeddedContainer(path, head, headLength, out ContainerFormat)` 与 `TryDetectInBuffer(byte[], int, out ContainerFormat)` 保留为薄包装（既有调用点与测试零改动），新增 `TryGetPayloadFormat(path)` 供分发层归一。
  - **`src/MantisZip.Core/Utils/SevenZipExtractorFactory.cs`（新增）**：`Create(archivePath, password = null)` —— 参数校验 → `SevenZipEngine.EnsureLibraryPath()` → `TryResolveFormatHint` 命中时用 `(path, InArchiveFormat)` / `(path, password, InArchiveFormat)` 构造 `SharpSevenZipExtractor`，否则退回无 format 的重载（普通包行为不变）；`TryResolveFormatHint` 把 `SfxPayloadKind` 映射成 `Zip / SevenZip / Rar4 / Rar`，异常只写 `CoreLog.Trace` 并返回 null（探测失败绝不能挡住正常打开）。**为什么 RAR4/RAR5 必须分开**：实测交叉传参一律报 `Invalid archive: open/read error!`，和「密码错」「包损坏」是同一句文案，交给用户只会误导。
  - **构造点收敛**：`SevenZipEngine` 4 处（`ExtractAsync` / `ListEntriesAsync` / `TestArchiveAsync` / `ExtractEntriesAsync`）、`ArchiveEntryExtractor` 4 处、`ArchiveCommentReader` 1 处、`PasswordService` 2 处，全部由 `string.IsNullOrEmpty(password) ? new(archivePath) : new(archivePath, password)` 改为 `SevenZipExtractorFactory.Create(archivePath, password)`。
  - **分发归一**：`ArchiveEntryExtractor` 新增 `ResolveDispatchFormat(archivePath, format)`：探测到 SFX 就返回 `ArchiveFormat.SevenZip`，否则原样返回；四个 public 方法（`ExtractEntryAsync` / `ExtractHeadAsync` / `ExtractEntryToMemoryAsync` / `ExtractHeadTailAsync`）入口各调一次。原因：`.exe` 走 `GetFormatByExtension` 的默认分支恒得 `Zip`，而 SFX 的 zip 载荷一旦进 SharpCompress 的 Zip 分支会静默返回 0 条（v0.5.4 就踩过）。代价是 SFX 会走 `format == SevenZip` 的固实/加密头判断，实测 zip 与 RAR 载荷都不会误判。`ArchiveCommentReader.ReadComment` 同理在入口归一并改用工厂，RAR SFX 的注释（WinRAR `Setup=…`）因此可读。
  - **测试**：`tests/MantisZip.UI.Avalonia.Tests/FormatDetectionContainerTests.cs` 补 6 条（含 1 条 2 例 Theory），用自建真 PE 节表桩覆盖 zip / 7z / RAR4 / RAR5 与负样本、引擎路由、`InArchiveFormat` 映射。**真夹具**：`Test_7Z_SFX.exe` → `SevenZip` + `SevenZipEngine` + 2 条目 + 解出 2 文件 + `TestArchive=True`；`Test_Rar_SFX.exe` → `Rar5` + `Rar` + 2 条目 + 解出 2 文件 + 注释可读。
  - **验证**：Core / Avalonia（Release）0 警告；`tests` 与 `ui-tests` 全绿；`i18n` 1389 key 三语一致；`guards` 8/8。
  - **后续可评估**：前向扫描上限 1MB 是有意取舍（既覆盖真实安装器，又不做全文件扫描）；若日后出现间隙更大的异形 SFX，可考虑放宽上限或对「PE 镜像末尾到文件末尾」整段扫描。

#### v0.5.4 (2026-10-28) 反序列化统一传「大小写宽容」options（新增 `JsonDefaults`）
  - **触发**：2026-10-28 语言页「翻译贡献者」恒为空 ——— `LocalizationManager` 用单参数 `JsonSerializer.Deserialize` 读 `languages.json`，键名全小写、属性 PascalCase，`System.Text.Json` 默认区分大小写 ⇒ 反序列化「成功」但 `Name` / `Translator` 全空。同一类隐患在 `src/` 下约 15 处。
  - **修法**：新增 `src/MantisZip.Core/Utils/JsonDefaults.cs`（`public static readonly JsonSerializerOptions CaseInsensitive = new() { PropertyNameCaseInsensitive = true }`），XML 注释写清「为什么必须显式传」「为什么键名大小写要宽容」「边界（只解决大小写，不解决键名完全不同）」；把 10 处裸调用改为显式传入 —— `Core/Services/RecentFileManager.cs`、`Core/Utils/FavoritePathManager.cs`、`Core/Utils/PasswordManager.cs`（4 处）、`Core/Utils/PathHistoryManager.cs`、`UI.Avalonia/Models/RecentFilesManager.cs`、`UI.Avalonia/Models/WindowStateManager.cs`、`UI.Avalonia/Services/MetadataSettingsManager.cs`、`UI.Avalonia/Services/LocalizationManager.cs`（strings 与 languages 两处）、`UI.Avalonia/Dialogs/PasswordManagerWindow.axaml.cs`。源生成上下文（`AppSettingsJsonContext`）与已有显式 options 的位置（`LayoutStateManager`）保持不动。
  - **守卫**：`scripts/verify-repo.ps1` 的 `jsonoptions` —— `src/` 下（跳过 `tests/` 与注释行）出现单参数 `JsonSerializer.Deserialize` 即失败，参数个数由 `Get-JsonDeserializeArgCount` 数顶层逗号得出。
  - **测试**：新增 `tests/MantisZip.UI.Avalonia.Tests/JsonDefaultsTests.cs`（小写键能绑定出非空字段、单参数重载会丢字段的对照断言、仓库内不再有裸调用）。
  - **验证**：`-Task build -Target core` 与 `-Target avalonia` 各 0 警告 0 错误；UI 测试程序集 566 例全绿。
#### v0.5.4 (2026-10-27) 计划立项：压缩包内重命名推倒重写（S 档；2026-10-28 已移回 A 档）+ 编辑操作序列（A 档）
  - **触发**：用户问「为什么不能像文件管理器那样先改一堆、最后一起保存」。核对后发现现状是**每一次编辑都整包写盘**——ZIP 的添加与删除各自都是整包 copy-mode 复制（`src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs:136-222`、`:894-979`），7z 删除更是全量解压 + 重打包（`src/MantisZip.Core/Engines/SevenZipEngine.cs:1281-1345`，且固定 `CompressionLevel.Normal`）。
  - **`archive-rename-entry.md` 推倒重写（S 档 8-10h）**：旧方案「提取→删除→添加」有四条硬伤——改一个名字要重写三遍整包、7z 会静默把用户压缩等级重置成 `Normal`、加密包改名会变明文、三步之间没有原子性。新方案：给 `src/MantisZip.Core/Utils/ZipBinaryRewriter.cs:314` 的 `RewriteAsync` 加 `renameMap`，只改 LFH/CD 里的名字字节、压缩数据原样搬运（**零重压缩**）；新名不可被归档编码无损表示或遇 ZIP64 时抛 `ZipCopyModeException` 回退 legacy，**不静默降级成乱码**。7z 用 `ModifyArchive` 就地删 + 单条追加（`:1509-1511` 已验证 index 删除有效）；tar.gz 明确不支持。新增 `IArchiveEngine.CanRename` / `RenameEntriesAsync`（与 `CanAdd`/`CanDelete` 同型：`src/MantisZip.Core/Abstractions/ArchiveEngine.cs:540`/`:545`）。UI：右键菜单插在 `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml:293` 的「删除」之前，F2 走 `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs:1007` 的 `RegisterKeyBindings`，并按规则 10.1 同步菜单 `InputGesture` 与 `tests/MantisZip.UI.Avalonia.Tests/MainWindowKeyBindingsTests.cs`。
  - **新增 `archive-edit-operation-sequence.md`（A 档 12-16h）**：暂存区 = 内存 `PendingOp` 队列 + 对原始条目快照做**纯函数投影**得到虚拟视图（撤销/重做天然免费），提交时一次性下发 `ArchiveBatchPlan{Deletes,Renames,Adds}`（新接口 `ApplyBatchAsync`，默认抛，与 `CanAdd`/`CanDelete` 同型）：ZIP 一次 `RewriteAsync` 同时承载 keep + rename + add，7z 一次 `ModifyArchive` 删完再追加。口径（用户 2026-10-27 拍板）：只限当前打开的那个包、未提交切包/关窗三选（应用/丢弃/取消）、加密包新增条目沿用原包加密、可选提交前备份原包（默认关）。P2/P3（拖拽移动、逐步 undo/redo、另存为新包）进 B 档 8-12h。
  - **`docs/PLAN.md` 同步**：S 档工时 14-21h → 24-33h 并新增重命名行、执行顺序追加「重命名排最后（它就是 A 档暂存区的地基）」、验收口径由「两件事」改「三件事」；A 档 60h → 66h，旧 6-8h 重命名行原位替换为 12-16h 暂存区行；B 档新增增强行；依赖链新增 `archive-rename-entry（S）── renameMap / RenameEntriesAsync ──▶ archive-edit-operation-sequence（A）`，并修掉两处「重命名依赖进度窗口增强」的过时说法。
  - **状态**：📋 计划已落盘（未开始实施）。

#### v0.5.4 (2026-10-27) 安装包统一产品身份 + 旧版迁移桥（issue #45）
  - **背景**：issue #45 报「安装新版的时候，旧版卸载不干净导致出问题」，用户截图是 .NET apphost 的「You must install or update .NET to run this application」——说明 `{app}` 里的 `runtimeconfig.json` 与磁盘上实际存在的运行时文件不匹配。
  - **根因**：两个 Inno 变体（`installer.iss` 框架依赖 / `installer-selfcontained.iss` 自包含）各自声明**不同 AppId**（`{F7A3C8E1-…}` / `{963001F3-…}`），却共用 `DefaultDirName={autopf}\MantisZip`。Inno 按 AppId 判定产品身份 ⇒ 装另一变体时既不卸旧版，也不知道目录里还有另一个产品；两套 `unins000.*` 记录的删除清单指向同一批文件 ⇒ 卸载任一条都会删掉另一套正在使用的文件，`[UninstallRun]` 钩子（依赖 `MantisZip.UI.Avalonia.exe` 存在）也随之静默失败。旧脚本注释「different AppId … so both installers can coexist」的前提在「同名同目录同 exe」下根本不成立——当年 `.omo/plans/已完成/self-contained-installer.md:35` 的立项依据写反了。
  - **改动**（两个脚本对称）：① AppId 统一为 `{F7A3C8E1-2D4B-4A9F-9C6E-8B5D7A3F2E1C}`（保留主下载路径 WebSetup 的身份，存量用户升级零摩擦）；② 共用 `SetupMutex=MantisZipSetupMutex`；③ `PrepareToInstall` 迁移桥（`RemoveLegacyInstallation`：HKLM64/HKLM32/HKCU 三处查旧身份 `{963001F3-…}_is1` → 应用在跑先询问并 `taskkill /T /F` → 追加 `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` 执行 → `WaitForLegacyKeyGone(60000)` 每 500ms 轮询 → 成功后清 `FirstRunShell`/`FirstRunAssoc`；失败返回本地化错误文本中止安装）；④ `[InstallDelete]` 只清已知跨变体运行时残留（`hostfxr.dll`/`hostpolicy.dll`/`coreclr.dll`/`clrjit.dll`/`mscordaccore*.dll`/`System.Private.CoreLib.dll`/`createdump.exe`/`unins*`），不碰用户自建文件；⑤ `CurStepChanged` 写 `install-manifest.json`（`variant`/`version`/`installedAt`/`appId`）+ `HKLM\Software\MantisZip` 的 `InstalledVariant`/`InstalledVersion`；⑥ `CurUninstallStepChanged` 询问是否同时删 `%LOCALAPPDATA%\MantisZip`（默认「否」，`UninstallSilent` 时不询问）+ 无论选择都清 `HKCU\Software\MantisZip` 首次运行标记；⑦ WebSetup 的 `IDNO`（跳过运行时下载）改为二次确认 `SkipRuntimeConfirmMsg`（提示 `Setup-Offline.exe` 已自带运行时）。
  - **为什么不看卸载器退出码**：Inno 卸载器会先把自己复制到临时目录再退出，主进程退出码不可信，成功判据只能是「卸载注册表键消失」。
  - **未做的事**：没有把 `%LOCALAPPDATA%\MantisZip` 做成 `[UninstallDelete]` 静态项（那样卸载静默模式也会删设置），改为运行期 `MsgBox` 询问。
  - **验证**：`pwsh -File scripts\verify-repo.ps1 -Task check` → exit 0（版本 0.5.4 六处一致 / 1329 个三语 key / 守卫 5/5）；两脚本 `begin`/`end` 计数与基线逐块核对无缺口、无 U+FFFD 替换字符。本机无 ISCC（`release.yml:79` 用 `choco install innosetup`，`:108` 才编译）且 CI 不编译安装包 ⇒ `.iss` 语法只能等 release workflow 首次编译确认。
  - **代价**：两个变体不再（假）共存——换变体变成一次正常升级（Offline→WebSetup 会明确要求装 .NET）。
  - **RELEASE_NOTES**：`RELEASE_NOTES.md` 的 v0.5.4 新增「**安装包 / Installers**」节三条——两变体同一产品（换变体=正常升级、旧 Offline 条目自动收起）、卸载可选删个人设置（默认否）、WebSetup 跳过运行时二次确认（默认否）。面向从 v0.5.2 升级的用户交代行为变化，避免「怎么突然少了一条安装记录」的困惑。
  - **状态**：✅ 已完成（脚本语法待 release workflow 首次编译验证）。

#### v0.5.4 (2026-10-27) 新增「已知未修问题登记簿」`docs/KNOWN_ISSUES.md`（AGENTS.md 规则 21）
  - **动机**：这批 CI 排查里冒出好几条「已经查清、但这次不修」的问题——Avalonia 无头竞态在等上游 `#22021`、Core 测试本地跑不了、24 项 SkiaSharp 过时 API、29 条 7z 用例被过滤器吞掉。它们既不是计划（说不出方案与工时，也未必该做），又不能只在对话里说一句就算完——三个月后没人知道它存在，更没人知道当初为什么决定不动。
  - **新增 `docs/KNOWN_ISSUES.md`**：三条硬纪律（发现当天登记 / 修掉必须回填 commit 并移入文末档案区、**不删行** / 计划完成时扫一遍「等计划 X」条目）+ 登记三要素（现象与证据 / 阻塞类型五选一：等上游·等计划·缺决策·成本超阈值·无法复现 / **可判定**的复评条件）。种子条目 5 条：KI-001 Avalonia 无头跨线程竞态（等上游）、KI-002 Core 测试本地跑不了且 `-Task test -Target tests` 假绿（实测：`✅ 测试通过：tests（0.4s）` 而实际 0 条用例）、KI-003 SkiaSharp CS0618、KI-004 `PreviewWebViewLazyInitTests` 固定临时目录、KI-005 7z 用例被 `--filter` 永久过滤。
  - **边界（避免变成第二个 PLAN.md）**：说得出「做什么、多大、值不值得」的属于计划 → `docs/PLAN.md` / `.omo/plans/`；用户可感知的限制由发版时翻译进 `README.md` 的「已知问题」，README 只做出出口不做台账；`docs/MAINTENANCE.md` §9 的「有意留白」保持原样。
  - **入口**：`AGENTS.md` 新增规则 21（现有 0–20，挂在规则 20 之后）；`docs/PLAN.md` 的「补充约定」加一行指过去；`docs/MAINTENANCE.md` §10 相关文件表加一行。
  - **状态**：✅ 已完成（纯文档/流程，无产品代码改动）。

#### v0.5.4 (2026-10-27) 文档：CI 失败判定流程沉淀进 `docs/MAINTENANCE.md` §5.1
  - **动机**：这回定位 run #231 的成本几乎全花在「怎么把失败用例名拿到手」上——作业页详情与 annotations 只有构建告警、没有用例名，必须走 `gh run view --log-failed`；而 gh 未登录、GCM 里的 PAT 要用 `git credential-manager get`（且**必须带 username**，`git credential fill` 不带时返回空）才取得到、下载日志还会因 run-log 缓存目录被拒而失败。这些一次性摸索下次不该重来。
  - **新增 `docs/MAINTENANCE.md` §5.1「CI 红了怎么判」**：① 取 PAT + `$env:LocalAppData` 重定向 + `--log-failed` 的命令配方与日志前缀剥离方法；② 两类已见失败的判据表——A 用例顺序依赖（GBK 已收口到 `ZipEngine` 静态构造器，给出「新增走 `GetEncoding("gbk"/936)` 的 Core 路径必须自己注册」的防复发口径）、B Avalonia 无头竞态（`[Test Case Cleanup Failure]` + `The calling thread cannot access this object`，处置是 `gh run rerun <id> --failed`，**不要顺着随机受害用例名改被测代码**）；③ 重跑判定（还红在同一处才算回归）、一次红挂多条可能是连带污染、频率基线约 5 次 1 次与升级路径（等上游 `#22021` 补丁 / 评审 `AvaloniaTestIsolationLevel.PerAssembly`）；④ 新增 UI 测试不得扩大竞态窗口（`Task.Run` / `async void` / `DispatcherTimer` / `ConfigureAwait(false)` / 后台线程碰 `Dispatcher.UIThread`）；⑤ `main` / `alpha` 均无分支保护（无 required status checks）⇒ 红 CI 拦不住 push 与打 tag，发版前必须人工确认目标 commit 真绿。
  - **入口**：`AGENTS.md` 的 CI 条目补一句指向 §5.1，保证换 session / 换 agent 时先看到判定流程而不是从零摸索。
  - **状态**：✅ 已完成（纯文档，无产品代码改动）。

#### v0.5.4 (2026-10-27) GBK 代码页注册收口到 Core（`ZipEngine` 静态构造器 + UI 测试程序集 ModuleInitializer）
  - **现象**：CI run #231（alpha `173084c3`）UI 测试程序集 430 条里 2 条失败，其一为 `WholeArchiveErrorLocalizerTests.ToUserText_SharpCompressArchiveException_LocalizesToCorrupted`：`Expected: "文件损坏或格式无效"` / `Actual: "操作失败：'gbk' is not a supported encoding name…"`。同提交本机全量 430 条全绿 ⇒ CI 环境特有。
  - **根因**：`2026-10-20` 那次「gbk 编码注册的测试顺序依赖」只在 `tests/MantisZip.Tests/TestAssemblySetup.cs`（Core 测试程序集）补了 `[ModuleInitializer]`，**UI 测试程序集从未补**——它靠 `tests/MantisZip.UI.Avalonia.Tests/MainWindowViewModelCommentTests.cs` 构造函数与 `src/MantisZip.UI.Avalonia/App.axaml.cs` 的零散注册「顺带」生效。CI 上该用例在 4.53s 就被调度、此前无人注册 ⇒ `ZipEngine.Open.cs` 的 `Encoding.GetEncoding("gbk")` 抛 `ArgumentException`，`WholeArchiveErrorLocalizer` 把它归入「操作失败」，损坏包误报成工具故障。
  - **修复①（产品侧，Core 自注册）**：`src/MantisZip.Core/Engines/ZipEngine.Open.cs` 类顶部新增
    `static ZipEngine() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);`
    覆盖引擎内三处 GBK 使用（打开旧式中文 ZIP 的 `OpenWithGbk`、文件名编码推断 `ResolveFileNameEncoding`、经 `ZipBinaryRewriter` 的中央目录重写），并删除原本塞在 `OpenWithGbk()` 局部函数里的注册。口径与 `Core/Utils/TorrentParser.cs`、`Core/Utils/TextEncodingDetector.cs` 一致：**Core 自己负责，不依赖宿主（App / 测试宿主 / 未来的 CLI）先注册过**；注册幂等。
  - **修复②（测试侧，补齐缺口）**：新增 `tests/MantisZip.UI.Avalonia.Tests/TestAssemblySetup.cs`（`[ModuleInitializer]` 注册 `CodePagesEncodingProvider`），与 Core 测试程序集同构，把顺序依赖从整个 UI 程序集里彻底消除。
  - **验证**：隔离单跑该用例 `dotnet exec <测试 DLL> -method "*ToUserText_SharpCompressArchiveException_LocalizesToCorrupted"` → 修复前 `Failed: 1`（Actual 与 CI 逐字一致），修复后 `Total: 1, Failed: 0, Time: 0.439s`；UI 全量 430 通过 / 0 失败 / 3 跳过。
  - **同批 CI 失败另一条（未修，上游）**：`ResultTreeViewFilterTests.TogglingCompactMode_KeepsFilterApplied` 的 `[Test Case Cleanup Failure]`——`InvalidOperationException: The calling thread cannot access this object…` at `AvaloniaHeadlessPlatform.Initialize → AppBuilder.SetupUnsafe → HeadlessUnitTestSession.EnsureIsolatedApplication`，属 `AvaloniaUI/Avalonia#22021`（headless session 重建期 `s_uiThread` 认领竞态，仍 open）与 `#21467`（testhost 死锁）已知缺陷；`tests/MantisZip.UI.Avalonia.Tests/TestParallelization.cs` 已有 `DisableTestParallelization` 仍会触发，测试内无自有后台线程（`Task.Run`/`Timer`/`async void`/`ConfigureAwait(false)` 零命中）⇒ 只能等上游或改隔离级别，暂不改代码。

#### v0.5.4 (2026-10-27) Core 取消类测试改用事件驱动取消（消除墙钟竞速假红）
  - **现象**：CI run `40440152537`（`46b883a0`，**纯文档提交**）在 Core 测试程序集挂掉：`ParallelExtractTests.ExtractAsync_ParallelWithCancellation_ThrowsOperationCanceled` → `Assert.ThrowsAny() Failure: No exception was thrown`（`tests/MantisZip.Tests/Engines/ParallelExtractTests.cs:104`）。前一笔 `4f497e14` 与后一笔 `2e7d4d96` 同代码均绿，且两者只差两个 `.md` 文件 ⇒ 判定 flake 而非回归。
  - **根因**：用例用 `cts.CancelAfter(1)` 抢时间窗，而 Windows 定时器粒度约 15 ms；50 个小文件的并行解压在快机器上可能**先解压完**再收到取消请求，引擎正常返回、不抛异常 ⇒ 假红。
  - **修复**：`ExtractAsync_ParallelWithCancellation_ThrowsOperationCanceled` 改为进度驱动——新增私有 `CancelOnFirstCompletedProgress : IProgress<ArchiveProgress>`，收到首个 `EntryStatus == Completed` 时 `cts.Cancel()`（`Interlocked.Exchange` 保证并行 `Report` 下只取消一次）。此刻剩余 49 个条目尚未处理，引擎下一轮 `cancellationToken.ThrowIfCancellationRequested()`（`src/MantisZip.Core/Engines/ZipEngine.Extract.cs:91`）必然命中。另新增零时序依赖的兜底用例 `ExtractAsync_PreCancelledToken_ThrowsOperationCanceled`（进函数前就 `Cancel()`，锁住「循环体内必查 token」这一契约）。
  - **本地验证方式（Core 是 xUnit v2，本机 VSTest 起不来）**：先在同一 `ZipEngine` 上写一次性探针 `tests/MantisZip.UI.Avalonia.Tests/ProbeCancellationTests.cs`（xUnit v3，本机可跑），确认「入口预取消」与「首个 Completed 取消」两种场景确实抛 `OperationCanceledException`（`Total: 3, Errors: 0, Failed: 0, Time: 3.026s`），再据此改 Core 用例并删除探针；`dotnet build tests/MantisZip.Tests -c Release --no-restore -m:1 -nodeReuse:false` → `2 个警告 0 个错误`（均为改动前既有的 CS8602 / xUnit2031）。
  - **文档**：`docs/MAINTENANCE.md` §5.1 判据表补 **C 类「取消类用例靠墙钟竞速」**（判据 + 防复发口径：新增取消类用例的触发点必须由被测代码执行进度决定，不要用 `CancelAfter` / `Sleep` 抢时间窗）。
  - **状态**：✅ 已完成（仅测试与文档，无产品代码改动）。

#### v0.5.3 (2026-10-23) 合并阶段（copy-mode 重写）上报文件名 + 字节进度
  - **动机**：压缩「自适应 + 多线程」时，判为仅存储的文件在最终合并阶段没有任何进度上报（引擎侧详见 Avalonia 分区同日条目），根因之一是 `ZipBinaryRewriter` 的进度字段不完整/不可直接使用。
  - **`ZipBinaryRewriter.cs` 改动**：新增私有 `MergeProgressState`（`BytesDone` / `TotalBytes`），单源与多源两个 `RewriteAsync` 各自计算「待移动字节」= 保留条目 `CompressedSize` 之和 + 新增条目 `Size` 之和；`CopyEntryAsync` → `CopyStreamRangeAsync`、`CompressNewEntry` 全链路传入并逐 chunk 累加；进度上报从「`CurrentFile = "复制: " + name` / `"压缩: " + name`」改为**裸条目名**（规则 13），并带上 `ProcessedBytes` / `TotalBytes`；新增条目写完即补报 `EntryStatus = Completed`（供 UI 条目行实时更新）；三处收尾伪文件名（「正在写入中央目录…」/「正在写入目录结束标记…」/「正在保存到磁盘…」）改为空串 —— 收尾阶段没有「当前文件」，这类文案应属于 UI 的阶段显示（这些字符串此前只会出现在直接转发原始进度的调用方，且是硬编码中文/繁中/英文皆不适用）。
  - **兼容性**：`RewriteAsync` 的两个公开重载签名不变（`NewEntry`、`RewriteResult` 亦不变），故既有调用方（`AddToArchiveAsync` / `DeleteEntriesAsync` 的 copy-mode 快路径，及 `ZipBinaryRewriterTests` 的反射调用）零改动；`ZipEngine.cs` 新增的 `CreateMergeProgressAdapter` 为 private static，仅引擎内部使用。
  - **验证**：`-Task build -Target core` 0 警告；`-Task test -Target tests` 全绿（含新增 `ZipBinaryRewriterProgressTests` 4 例，其中端到端用例真实跑自适应+多线程压缩 2 txt + 6 jpg）。

#### v0.5.2 (2026-10-20) ZIP 注释解码不再依赖宿主 locale + copy-mode 注释字节透传
  - **缺陷 1（用户可见乱码）**：`ZipCommentHelper.ReadCommentFromStream`（`ZipCommentHelper.cs:148`）走 `TextEncodingDetector.DecodeText`，其回退代码页取自 `CultureInfo.CurrentCulture.TextInfo.ANSICodePage` —— 中文 Windows（936）正常，en-US（1252）把 GBK 注释解成 `»¶Ó­Ê¹ÓÃ±¾Ñ¹Ëõ°ü`。修复：新增 `TextEncodingDetector.DecodeComment(byte[])`，回退链 BOM → **严格 UTF-8** → **严格 GB18030** → 宿主 ANSI（最后兜底），注释改走它。
  - **关键坑（首版实测翻车）**：GB18030 的**默认**解码器把非法/截断序列静默替换成 `?`（**不是** U+FFFD），因此靠 `text.Contains('\uFFFD')` 判断「是否真的是 GB18030」失效 —— `café` 的 cp1252 字节 `63 61 66 E9` 会被解成 `caf?` 而非退回 ANSI。必须用 `Encoding.GetEncoding(54936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)` 严格解码，靠 `DecoderFallbackException` 判定。
  - **缺陷 2（注释数据损坏，比乱码严重）**：`ZipBinaryRewriter.ReadEocd` 用 `Encoding.UTF8.GetString`（静态实例是**替换回退、永不抛异常**）+ `Encoding.Default` 兜底（.NET Core 恒为 UTF-8，非系统 ANSI）→ 整个 `catch (DecoderFallbackException)` 是**死代码**，GBK 注释被解成 U+FFFD，再经 `WriteEocd` 以 UTF-8 重编码写回，**copy-mode 重写（删除/重命名/移动条目）后注释原始字节永久丢失**。修复：`ReadEocd` 返回 `byte[]? commentBytes` 原始字节、`WriteEocd` 改收字节（仅显式传入 `comment` 时才 UTF-8 编码），两条链路同步（单源 `:333/:455`、多源 `:607/:739`）。
  - **测试（+7 Core）**：`DecodeComment` 6 条 —— GBK 解中文、**en-US culture 下仍解中文**、UTF-8 BOM 去 BOM、纯 ASCII 不变、GB18030 四字节序列（`中文€𝄞`）、cp1252 西文不被误判为 GB18030（护栏）；`RewriteAsync_PreservesGbkCommentBytes_ByteExact` 用字节级相等锁定 copy-mode 注释透传。
  - **测试侧脚手架反转**：`MainWindowViewModelCommentTests.LoadArchive_WithGbkComment_DecodesCorrectly` 从「固定 `zh-CN`」（`9ac51c0` 的临时收口）改为**故意固定 `en-US`** —— 生产代码若回退到宿主 ANSI，该用例在任何机器上都会失败，不再依赖跑测机器是中文环境。
  - **验证（按 CI 原样三步、仓库根、整个 sln）**：restore / build / test 均 exit 0；Core **717 通过 / 1 跳过 / 718 总计**，Avalonia **306 通过 / 3 跳过 / 309 总计**，0 失败。
  - **未做（Phase 2，待定）**：`AppSettings.FallbackCodePage` + `TextEncodingDetector.Initialize()` 注入，让文本预览的「系统 ANSI」可配置（默认行为不变）；计划见 `.omo/plans/进行中/text-fallback-encoding-policy.md`。

#### v0.5.2 (2026-10-20) CI 补齐 Avalonia 测试项目，修复 gbk 编码注册的测试顺序依赖
  - **CI 缺口**：`MantisZip.sln` 只含 `tests/MantisZip.Tests`，而 `tests/MantisZip.UI.Avalonia.Tests`（xunit v3，309 条）只存在于磁盘 —— 查 `MantisZip.sln` 历史确认**从未被加入过**。CI 的 `dotnet restore/build/test` 均在仓库根目录执行，因此 Avalonia 测试**从未在 CI 上跑过**。修复：`dotnet sln add tests\MantisZip.UI.Avalonia.Tests\... --solution-folder tests`（复用已有 `tests` 解决方案文件夹），`ci.yml` 无需改动。
  - **补跑后暴露的语料缺失**：干净检出下 `MantisZip.UI.Avalonia.Tests.WholeArchiveErrorLocalizerTests` 3 条失败（`Actual: 找不到文件：...corrupt-01-truncated-tail.zip`）。根因是 `.gitignore` 的构建产物通配 `*.zip` 误吞了 `tests/corpus/corrupt-archives/` 下 **19 个 zip 语料**（同目录 48 个 `.7z/.tar.gz/.rar` 等均已入库，`README.txt` 明确该目录为入库测试语料）。修复：`.gitignore` 增加 `!tests/corpus/**/*.zip` 例外并补入 19 个语料（合计约 300 KB）。
  - **gbk 编码顺序依赖**：`ZipBinaryRewriterMultiSourceTests` 自身不注册 `CodePagesEncodingProvider`，依赖其它测试类构造函数里的零散注册「顺带」生效；而 `ZipBinaryRewriter.ReadCentralDirectory`（`ZipBinaryRewriter.cs:201`）直接 `Encoding.GetEncoding("gbk")` → xUnit 并行调度顺序一变即抛 `ArgumentException: 'gbk' is not a supported encoding name`（CI 上 6 条失败；单类隔离跑稳定复现 8 条）。修复：新增 `tests/MantisZip.Tests/TestAssemblySetup.cs`，用 `[ModuleInitializer]` 在程序集加载期注册，彻底消除顺序依赖。生产侧无改动（`App.axaml.cs:62` 本就在启动时注册）。
  - **验证（模拟 CI：干净 worktree + `ci.yml` 原命令 + `CI=true`）**：restore/build 0 错误；`dotnet test --no-restore -c Release --filter "FullyQualifiedName!~SevenZipEngine"` → **MantisZip.Tests 710 通过 / 1 跳过** + **UI.Avalonia.Tests 306 通过 / 3 跳过**，合计 **1016 通过 / 4 跳过 / 0 失败**，退出码 0；连跑 3 次全绿。
  - **注**：`MantisZip.UI.Avalonia.Tests` 的 `SourceArchiveValidationTests` / `WholeArchiveErrorLocalizerTests` 依赖 `tests/corpus` 真实语料，语料缺失时表现为**失败而非跳过**——本次通过补语料解决，未加 skip 分支。
  - **CI 首跑暴露的 locale 假设失败**：`MainWindowViewModelCommentTests.LoadArchive_WithGbkComment_DecodesCorrectly` 在 CI（en-US runner）报 `String: "»¶Ó­Ê¹ÓÃ±¾Ñ¹Ëõ°ü"` / `Not found: "欢迎使用本压缩包"`。根因：`ZipCommentHelper.ReadCommentFromStream`（`ZipCommentHelper.cs:148`）调用 `TextEncodingDetector.DecodeText(trimmed)` 时用默认 `systemFallbackCodePage = 0` → 回退代码页取自 `CultureInfo.CurrentCulture.TextInfo.ANSICodePage`（zh-CN=936 / en-US=1252），同一批 GBK 字节在 1252 下解成 cp1252 乱码；用例此前只在本机（zh-CN）跑过，从未在非中文 locale 验证。修复：用例内把 `CultureInfo.CurrentCulture` 固定为 `zh-CN`（`finally` 恢复），使「系统 ANSI 回退」契约在任何机器上确定性可测。生产侧逻辑未改。
  - **复现与验证**：本地把同一用例临时固定为 `en-US` 即得与 CI 完全一致的乱码字符串（证明失败仅源于宿主 ANSI 代码页，非逻辑错误）；改回 `zh-CN` 后该类 2/2 通过，`MantisZip.UI.Avalonia.Tests` 全量 **306 通过 / 3 跳过 / 0 失败**（exit 0）。
  - **已知产品限制（未修，待定）**：英文 locale 的 Windows 上打开 GBK 注释 ZIP 仍显示上述乱码（回退代码页 = 1252）。要做对需启发式代码页探测（试 GBK 并按 CJK 命中率择优）或固定 936 回退，两者都会改变生产解码语义，不在本次范围内。

#### v0.5.2 (2026-10-20) 修复 CI 上两处测试失败：MT 进度断言竞态 + 磁盘类型检测环境假设
  - **失败 1 `ZipEngineTests.CompressAsync_MultiThreaded_ReportsProgress`（期望 100，实际 99.599999999999994）**：根因在测试侧——用 `Progress<T>` 收集进度，无 `SynchronizationContext` 时回调投递到线程池，**既不保证顺序也不保证 `CompressAsync` 返回前全部送达**，「取最后一条」本身就是竞态。99.6 可精确反推：合并适配器 `groupEndPercent(95) + 5 × 0.92 = 99.6`，即 `ZipBinaryRewriter` 的 92% 中间报告（`ZipEngine.cs:2049-2053`）晚于终态 100（`ZipEngine.cs:2090`）到达。修复：改用同文件已有的 `SyncProgress<T>`（同步回调；兄弟测试 `CompressAsync_MultiThreaded_MirrorPhase_AdvancesOverallProgress` 早前即为此引入），断言不变。
  - **失败 2 `DiskTypeDetectorTests.GetDiskType_LocalFixedDrive_DetectsSsdOrHdd`（返回 Unknown）**：GitHub Actions 临时卷不支持 `IOCTL_STORAGE_QUERY_PROPERTY(SeekPenalty)`，`DiskTypeDetector.QuerySeekPenalty` 对此合法返回 `Unknown`（`ParallelDegreeResolver.cs:122-124` 已有保守兜底），测试却把「本机固定盘必检出」当硬约束。修复：Windows 上 `Unknown` 时直接返回并注明云 CI 属预期降级，否则断言 `Ssd/Hdd`。**生产代码未改**。
  - **验证**：`dotnet test tests\MantisZip.Tests --configuration Release --filter "FullyQualifiedName!~SevenZipEngine"`（与 CI 同参）→ **710 通过 / 0 失败 / 1 跳过**。本机磁盘检测走「成功」分支，CI 的 `Unknown` 分支无法本地复现（该分支为提前 return，不会产生失败断言）。
  - **同源隐患（未改）**：`ZipEngineTests.cs:727`、`SevenZipEngineTests.cs:585`、`TarGzEngineTests.cs:173` 仍用 `Progress<T>`，当前 CI 未失败；若日后出现「最后一条不是 100%」偶发失败，属同类问题。
  - **文档资源**：同步刷新 v0.5.2 截图 `docs/images/version/v0.5.2/CompressSpeedUpSetting.png`、`HelpDialog.png`（仅替换图片，无功能变更）。

#### v0.5.2 (2026-10-15) 修复损坏 ZIP 被静默通过——改用 SharpCompress 官方 CRC 校验路径（ZipEngine）
  - **根因**：`ZipEngine` 的测试与解压（串行/并行/过滤四处）均用 `IArchiveEntry.OpenEntryStream()` 读裸流。SharpCompress 的 `OpenEntryStream()` **不校验 CRC**（实测 0.48.1 / 0.50.4 行为一致，`ReaderFactory` 前向读同样不校验）；代码注释「SharpCompress 在读取完整流时内部会检测 CRC」的假设不成立 → 损坏仅在解码器自身报错（deflate 的 zlib 自检、头部解析）时偶然检出，而「数据被改动但仍可解码」的条目（stored 字节翻转、CRC 字段错）被静默解出且无任何报错。
  - **官方机制**：校验能力只挂在官方高层提取 API——`ZipEntry.Checksum` 返回 `ChecksumDescriptor(Crc32, IsAvailable: true)`，`ChecksumValidationStream` 仅在 `IArchiveEntryExtensions.WriteTo`/`WriteToAsync` 中按 `ExtractionOptions.CheckCrc`（默认 true）包裹；官方 `ZipCrcExtractionTests` 证明 `CheckCrc=true` 抛 `InvalidFormatException`。0.48.1 尚无 `ExtractionOptions.CheckCrc`（该机制为 0.48.1 之后新增）→ 非版本回归，换版本无解。
  - **修复**：新增 `CreateCrcExtractionOptions()`（`CheckCrc=true`，`BufferSize=CopyBufferSize` 保吞吐）；`TestArchiveAsync` 与四处解压循环由裸流改为 `entry.WriteTo`/`WriteToAsync(outputStream, CreateCrcExtractionOptions(), InlineProgress<ProgressReport>)`（进度经 `ProgressReport` 映射回 `ArchiveProgress`）；四处新增 `catch (InvalidFormatException)` → 逐条目 `Failed`（不中止整批）+ `TryDeleteCorruptOutput(resolvedPath)`（CRC 在读完时校验，此时文件已含错误数据，删除以免误导）。
  - **边界安全**：官方路径内部已正确处理目录条目、`IsCrcAvailable=false`、WinZip AES AE-2（CRC 字段按设计为 0，`IsReliableCrcMetadata` 跳过）→ 加密包不误报。
  - **新增**：`EntryFailureReason.CrcMismatch`（`ArchiveEngine.cs`）+ `FailureReasonMapper` 映射（`InvalidFormatException` 且消息含 "CRC"）；回归测试 `ZipEngineCrcValidationTests`（4 条：损坏检测 ×2 + 正常对照 ×2）。Core 全量 684 通过 / 0 失败 / 3 跳过；UI 全量（全量重建后）254 通过 / 0 失败 / 3 跳过。
  - **坑**：`dotnet test` 增量构建会毒化 Avalonia XAML（`No precompiled XAML found`，规则 17），须 `-t:Rebuild` 全量重建复验。

#### v0.5.2 (2026-10-14) 修复 ZIP 并行解压主进度 PercentComplete 回退（`MonotonicProgress` 包装器）
  - **根因（c6891d9 引入）**：`ExtractAsyncParallel`/`ExtractEntriesAsyncParallel` 的批次循环在 `lock (syncLock)` 内更新共享计数并取快照、释放锁后才 `progress.Report(...)` —— 多批次线程的「快照值」与「上报时刻」交错，消费端（进度窗口 / `OrderedProgressCollector` 单调断言）观察到 `PercentComplete` 先高后低（进度条回跳）；回归测试 `ExtractAsync_AllFailures_EmitsMainProgressPerFile` 因此间歇失败、阻塞发布打包验证。
  - **修复**：两条并行方法入口将参数 `progress` 重赋值为 `new MonotonicProgress(progress)`（包装器为 ZipEngine 私有嵌套类，**零调用点改动**）。`MonotonicProgress.Report` 分流：`EntryStatus != null` 的逐条终态报告**直通不上锁**（不携带全局百分比语义）；主进度报告在专用 `_reportLock` 内完成「钳位 + Report」原子操作——`value.PercentComplete < _lastPercent` 时抬升到 `_lastPercent`（过期低值被钳平），否则推进 `_lastPercent`。**只钳 `PercentComplete`**，`ProcessedFiles`/`ProcessedBytes`/`BatchPercentComplete`/`BatchProcessedBytes`/`FilePercentComplete` 等字段原样透传（避免破坏各消费端分母语义）。
  - **性能约束**：专用 `_reportLock` 与 `syncLock` 分离，Report 不进入字节计数热路径锁（AGENTS.md：syncLock 内 Report 曾致 8 线程 100×1MB 解压 0.3s→8.5s 的 25x 回退）；`MonotonicProgress` 仅挂在两条并行解压路径，串行/压缩路径不受影响。
  - **验证**：Core Release 构建 0 错误 0 警告；目标回归测试复跑 5 次全过；全量 `dotnet test`（MantisZip.Tests，含 SevenZip）**680 通过 / 0 失败 / 3 跳过**（跳过均为 benchmark/probe）。
  - **`SevenZipEngine`**：`ExtractAsync`/`ExtractEntriesAsync` 每份常规报告携带 `TotalBytes`（非目录条目 Size 和；过滤解压仅统计命中条目）+ 单调递增 `ProcessedBytes`（跳过累加、回调钳制 `processedBytes + Math.Min(bytesWritten, entrySize)`、最终 `Processed == Total`）；`CompressAsync`/`AddToArchiveAsync` 按 percent 推算（`SumSourceFileSizes` 求源文件未压缩总和，`totalSourceBytes` 声明提到 `using` 作用域外供最终报告）；`DeleteEntriesAsync` 提取 0-50% + 重打包 `50 + 0.5p` 三段单调（`keepEntries` 扩为三元组含 size）。`AttachCompressorProgress` 改同步 Report + `percentBase`/`percentScale` 形参。
  - **`TarGzEngine`**：解压 tar 分支 `TotalBytes = inputStream.Length`、`ProcessedBytes = inputStream.Position`，gz 分支 `CopyTo` 改手动缓冲循环；压缩侧新增 `SafeFileSize`，tar 多文件循环经 `TarWriteFileWithRetry` 新增 `onRead` 形参接入 `ReadProgressStream`（percent 保持文件计数基准，字节独立真实读取），gz 单文件分支按 byte 基准报 percent；最终报告 `Processed == Total`。
  - **`Core/Utils/ReadProgressStream.cs`（新增）**：`WriteProgressStream` 镜像包装只读流，`Read`/`ReadAsync` 累加已读字节回调 `onRead(totalRead)`；保持可寻（代理内层 `CanSeek`/`Seek`/`Position`/`Length`）以规避 `TarWriter.Write` 未显式传 size 时的 "Seekable stream is required if no size is given."。
  - **测试**：`SevenZipEngineTests` +3（ExtractAsync/CompressAsync/DeleteEntriesAsync 字节单调断言，`AssertByteProgressMonotonic` + 同步 `OrderedProgressCollector`）、`TarGzEngineTests` +3（ExtractAsync/CompressAsync/gz roundtrip）。Core 全量 667 通过 / 0 失败 / 3 跳过。

#### v0.5.2 (2026-10-12) 智能并行解压 Core 三组件（DiskTypeDetector / ParallelDegreeOptimizer / ParallelDegreeResolver）
  - **`Core/Utils/DiskTypeDetector.cs`（新增）**：`DeviceIoControl` 打开 `\\.\C:` 卷设备句柄（access=0）读 `SeekPenalty` 判 SSD/HDD，盘符缓存（`OrdinalIgnoreCase`，`Unknown` 不缓存），枚举 `DiskType{ Ssd, Hdd, Unknown }`。
  - **`Core/Services/ParallelDegreeOptimizer.cs`（新增）**：`ShouldPreTest(size, enabled, supportsParallel)`（≥1GB 且预测试开且引擎支持并行）；`GetTestConfigs(cpu)`（≥16 核 `[4,8,12,16]` / ≥8 核 `[2,4,8,N]` / <8 核 `[1,2,4,N]`，去重排序 ≤4）；`FindOptimalDegreeAsync` 在唯一 `__parallel_test_{GUID}` 运行根内逐配置解压 ~50MB 样本计时选优，样本 500MB 硬上限、失败/取消返回 -1（回退磁盘默认），`CleanupTempDir` 只删自建目录。
  - **`Core/Services/ParallelDegreeResolver.cs`（新增）**：5 步决策链；`Resolve`（同步，测试/非大包路径）与 `ResolveAsync`（异步，含预测试）共享 `TryResolveShortCircuit`（步骤 1-3 去重防漂移）；预测试状态经 `ArchiveProgress.CurrentFile = "STATUS_TESTING_PARALLEL_DEGREE"` 上报（调用方替换本地化）。
  - **测试**：`DiskTypeDetectorTests` 7、`ParallelDegreeOptimizerTests` 15、`ParallelDegreeResolverTests` 14（含短路不触 I/O、>16 核 clamp、异步短路）。Core 全量 655 通过/3 跳过，构建 0 错误。

#### v0.5.2 (2026-10-06) 修复「测试压缩包」进度条不动（SevenZipEngine.TestArchiveAsync）
  - **`Core/Engines/SevenZipEngine.cs`**：
    - 根因：`Check()`（=7z.dll TestArchive 语义，整包提取校验 CRC）阶段**不触发 `Extracting` 事件**、只触发 `FileExtractionFinished`（每条目 1 次，`e.PercentDone` 为 byte）—— 旧实现校验阶段零进度上报，且校验后还冗余逐条目 `ExtractFile` 二次解压（约 2 倍工作量，固实包 O(n²)）
    - 修复：`Check()` 前订阅 `FileExtractionFinished`，用 `Math.Clamp((double)e.PercentDone, 0, 100)` + `e.FileInfo.FileName` 上报 `ArchiveProgress{CurrentFile, PercentComplete, FilePercentComplete}`；**删除冗余逐条目 `ExtractFile` 循环**（返回值仍由 `Check()` 的 `valid` 决定，语义不变）
    - 编译期修正：`e.FileInfo` 为值类型 `ArchiveFileInfo` 不能用 `?.`；`PercentDone` 为 byte 需显式 double 转换
  - **实测（mztest，7z.dll v25.00）**：未加密 RAR 130MB 1.4s→0.8s；未加密 7z 105MB 776ms 5 次进度；加密 RAR 三态正确（无密码 7ms False / 正确密码 631ms True 89 进度事件 / 错误密码 5ms False）

#### v0.5.1 (2026-10-06) N 组并行压缩 Core 侧：N 组分支落地 + 镜像拷贝进度上报 + 源条目枚举器
  - **`Core/Engines/ZipEngine.cs`**：
    - **N 组并行分支**（计划 Task 4）：`CompressAsync` / `AddToArchiveAsync` 在既有 `IsMultiThreadedEligible` 之内追加「组数」维度——`SplitCompressGroup(compressGroup, degree)` 后有效组 ≥2 且方法可 copy-mode 承载才走 N 组（每组一个 tempZip、组内 `mt=off`、`Parallel.ForEachAsync` 组间并行；合并经 `ZipBinaryRewriter` copy-mode 原样复制），否则回落既有单组路径；`LogCopyModeUnsupported` 记录 PPMd/BZip2/LZMA 等回落原因（这些方法 copy-mode 重写器不承载，N 组下会抛 `ZipCopyModeException`）。
    - **镜像拷贝进度上报**（`CompressGroupWithSevenZip`）：把待压缩文件复制到临时镜像目录（供 7z 保留相对路径）的阶段由 `File.Copy` 改**分块拷贝（4MB 缓冲）+ 100ms 节流上报**——上报 `CurrentFile`（被拷贝文件名）与 `FilePercentComplete`（该文件已拷贝 %），但**不推进总进度 `PercentComplete`**（保持本调用基线，避免与随后 7z 的字节进度打架/回退；N 组适配层按 `ProcessedBytes` 映射，全局仍单调）；拷贝后 `File.SetLastWriteTime` 手动补回源时间戳（`File.Copy` 原保留、分块拷贝需显式补，否则归档条目时间戳变「拷贝时刻」）。1GB 语料该阶段约占单组路径 2/3 时长，此前完全静默 → 面板「卡住」。
    - `ResolveParallelCompressDegree`（≤0 取 CPU 数、上限 16、下限 1）；`CompressGroupWithSevenZip` 增加 `int? batchIndex, int? batchCount`（`null` = 单组路径）。
  - **`Core/Services/SourceEntryEnumerator.cs`（新增公开 API）**：`Enumerate(sourcePaths, whitelist, ct)` → `(Key, Name, Size)`；复用内部 `FileScanner.CollectFiles` 保证 Key 与引擎 `ArchiveProgress.EntryKey`（相对路径）同源，供 UI「列表」模式播种全量 Pending 行（压缩侧播种此前为延期项）。
  - **测试**：`tests/MantisZip.Tests/Services/SourceEntryEnumeratorTests.cs`（新增，+3）；`Engines/ParallelCompressTests.cs`（+3）、`ProgressWindowBatchLogicTests.cs`（+5）。Core 全量 **608 通过 / 0 失败 / 3 跳过**；构建 0 错误 0 警告。

#### v0.5.0 (2026-09-16) 压缩/解压性能优化 — 并行解压（批次复用）+ 7z 多线程压缩
  - **`Core/Engines/ZipEngine.cs`**：
    - `CopyBufferSize` 256KB → 4MB（`4194304`）
    - 新增 `ExtractAsyncParallel`：Round-Robin 分批（`i % N`，大文件降序后自动分散到不同批次）→ `Parallel.ForEachAsync` 每批次**复用 1 个 archive 实例**处理整批（减少 80-90% OpenArchive 开销）
    - 进度报告先在锁内拷贝共享变量（`processedFiles`/`processedBytes`），**释放锁后**再 `progress?.Report()` —— 修复锁内上报导致的 8 线程争用（100×1MB 解压 0.3s → 8.5s，25x 回退）
    - `ExtractAsync` 按文件数 + `ParallelExtractDegree` 自动选择串行（`ExtractAsyncSequential`）/并行
  - **`Core/Engines/TarGzEngine.cs`**、**`Core/Utils/ZipBinaryRewriter.cs`**：`CopyBufferSize` 256KB → 4MB
  - **`Core/Abstractions/ArchiveEngine.cs`**：`IArchiveEngine.SupportsParallelExtract`（仅 ZipEngine 返回 true）+ `ArchiveOptions.ParallelExtractDegree`（1=串行，0=默认 CPU 核心数）
  - **`Core/Engines/SevenZipEngine.cs`**：`ConfigureCompressor` 新增 `compr.CustomParameters["mt"] = options.SevenZipMultithreaded ? "on" : "off"`（7z.dll 原生多线程，`SharpSevenZipCompressor` 无 `mt` 属性只能走 CustomParameters）
  - **`Core/Abstractions/ArchiveEngine.cs`**：`ArchiveOptions.SevenZipMultithreaded`（默认 true）
  - **`Core/Services/CompressService.cs`**：`CompressRequest.SevenZipMultithreaded`（init 属性）+ `BuildOptions` 映射到 `ArchiveOptions`
  - **测试**：
    - `ParallelExtractTests`（5 用例：并行正确性/线程安全/度=1 退化串行/取消/单文件走串行）+ `Benchmark_ParallelVsSequential_Speedup`（Skip，环境依赖）
    - `SevenZipEngineTests.CompressAsync_MultiThreaded_CreatesValidArchive`：mt=on 压缩 → 解压**逐字节比对** → `TestArchiveAsync` 完整性校验（+`CompressAsync_SingleThreaded_CreatesValidArchive` 基线 + `Benchmark_CompressMTVsST`）
  - **实测**（100 × 1MB 随机数据，8 核）：7z 单线程 38745ms → 多线程 8370ms（**4.63x**）；ZIP 解压 100×1MB 小文件 1.04x（小文件开销占主导，大文件/NVMe 收益明显）
  - 验证：Core 380 通过 / 2 跳过，Avalonia 96 通过 / 2 跳过，0 构建错误

#### v0.5.0 (2026-09-22) 修复 GitHub Release 发版失败（release.yml 重复 Portable-Web 打包步骤）
  - **背景**：推 tag 触发 release 时在 "Package portable web zip (framework-dependent)" 步骤失败——`Compress-Archive ... MantisZip-{VERSION}-Portable-Web.zip already exists`，发版中断。根因是历史遗留双步骤产出同名文件：7-19（#29）新增独立 Compress-Archive 步骤产出 `Portable-Web.zip`（当时与自包含 zip 互不冲突）；8-07 "Package portable zips" 重构为 `New-PortableZip` 函数同时产出双变体（当时名 `Portable-FrameworkDependent.zip`）；8-07 `b0c6759` 将该名改为 `Portable-Web.zip` 后与新步骤撞名，此后每次发版必挂
  - **修复**：删除重复的 "Package portable web zip (framework-dependent)" 步骤（Compress-Archive 版且不含 PDB 排除、不含预置 settings.json 拷贝，保留反而会覆盖优质包）。Web 便携包统一由 "Package portable zips" 的 `New-PortableZip` 产出（7z `-xr!*.pdb` + Data/settings.json 预置 + x64/7z.dll 拷贝）
  - **验证**：js-yaml 解析 18 步骤、Web zip 仅一个产出者；本机全流程模拟（模拟 VERSION → restore → Publish x2 → 逐字运行修复后打包块）双 zip 正常产出、无 already exists；包内容核对 Portable.txt / Data/settings.json / x64\7z.dll 齐全、*.pdb=0、无 publish_output 前缀

#### v0.5.0 (2026-09-21) 文本格式内容识别扩展：JSON/INI 启发式（DetectTextSubtype）
  - **背景**：`DetectTextSubtype` 此前仅启用 SVG/HTML/XML 三种高精度文本子类型，JSON/INI/CSV/Markdown 仅靠扩展名兜底识别（`MAP FileFormatToPreviewType` 也把 Csv 归入 Text 组）；为扩展名缺失/错误的格式提供内容识别兜底（为未来语法高亮 Language 识别铺路，见 `.omo/plans/未开始/text-preview-syntax-highlighting.md`）
  - **FileFormatDetector.cs**：`DetectTextSubtype` 在 XML 之后新增 `LooksLikeIni`（前 64 行逐行：`[Section]` 段头 + key=value（≥2 段头也可），key 排除空格/引号/方括号防 JSON 数组、Markdown 引用链接误报）与 `LooksLikeJson`（首字符 `{`/`[` 计入括号配平基数 + `}`/`]` 提前闭合即拒（容忍 head 截断未闭合）+ 对象需 `"key":` 引号键模式 / 数组需字符串或逗号元素）；修正初版首字符未计数导致闭合深度为负的 bug
  - **设计约束**：Markdown 是纯文本超集无法可靠内容识别（结构性限制）；CSV 由方案 A（CSV 扩展名兜底 + PreviewType 独立映射）处理，不引入弱启发式
  - **预览链路**：`ClassifyPreviewByMagicAsync` 扩展名兜底列表本已含 Json/Ini/Csv；Json/Xml/Ini 映射 `PreviewType.Text`（JSON/INI 按纯文本预览，合理），Csv 已独立映射 `PreviewType.Csv`——内容识别与扩展名路径等效，无冲突
  - 涉及文件：`src/MantisZip.Core/Utils/FileFormatDetector.cs`、`tests/MantisZip.Tests/Utils/FileFormatDetectorTextSubtypeTests.cs`（新增 40 用例）
  - 验证：`dotnet build` Core 0 错误 0 警告；MantisZip.Tests 403/403 通过（含新增 40），Avalonia 96/96 通过

#### v0.5.0 (2026-09-12) 损坏压缩包打开静默无报错修复（ZipEngine 严格解析 + TarGzEngine 移除静默 catch）
  - **ZipEngine**：`OpenArchiveWithEncodingFallback` 主路径 + GBK 回退两处改用 `ZipArchive.OpenArchive`（严格 ZIP 解析）——原 `ArchiveFactory.OpenArchive` 魔数嗅探会把全零/垃圾文件误判为 Tar（0 条目，损坏信号被吞），TestPreview/testZip 的全零 zip1.zip 实测原行为「打开成功但 0 内容、测试 8ms 通过」；修复后抛 `ArchiveException: Failed to locate the Zip Header`
  - **TarGzEngine**：`ListEntriesAsync` 移除整段 try/catch 静默吞异常——随机垃圾 .tar 实测 TarReader 抛 `IncompleteArchiveException: Unexpected EOF`，此前被吞成「打开成功但空列表」；合法 tar 与空 tar（全部按块读入无异常）行为不变
  - **ZipEngineTests**：新增 3 个回归测试——全零 zip → ListEntries 抛 ArchiveException + TestArchive 返回 false；合法空 zip（仅 EOCD）→ 0 条目不误伤
  - 验证：MantisZip.Tests 373 通过 / 0 失败（含新增 3 个）

#### v0.5.0 (2026-09-04) 压缩/解压 文件读写错误处理补齐（对齐 ErrorResolver 语义）
  - **背景**：`SharedReadStream` 治本层修复后（2026-08-25），仍有两类文件读写失败缺口：
    - **压缩侧（7z / 加密 ZIP）**：走 SharpSevenZip 原生 `CompressFilesEncrypted` 一次性调用，遇被编辑器独占锁定的文件只能直接抛异常，整个压缩任务终止、不产出压缩包（Zip 明文/TarGz 走 `SharedReadStream` 已治本，故缺口仅在 7z 与加密 ZIP 路径）
    - **解压侧（全部三引擎）**：写目标文件时被占用/只读/AV 锁定抛 `IOException`（最常见「正由另一进程使用」），三引擎 currently 只捕获 `UnauthorizedAccessException` 不捕获 `IOException`；且 Zip/7z 的 `ExtractEntriesAsync` 完全无 per-entry 异常防护，单个条目写失败会中止整个解压
  - **方案**：
    - **压缩侧预检**：新增 `Utils/ReadErrorHandler.cs`——`FilterUnreadableFiles(IEnumerable<string>, ArchiveOptions?, CancellationToken) -> List<string>`，用 `SharedReadStream.OpenRead` 探测读权限；失败重试 3 次；有 `ErrorResolver` 时弹窗（Skip 剔除 / Abort 抛异常 / Retry 重探），无则重试 3 次后抛异常；目录条目（`File.Exists` false）跳过校验、原样保留。接线到 `SevenZipEngine.CompressAsync`（`ExpandSourcePaths` → 白名单 → 预检 → `singleDirClean` 走 `CompressDirectory` 保 `PreserveDirectoryRoot` 语义，否则 `CompressFilesEncrypted`；全部跳过时记日志不生成包）与 `ZipEngine` 加密路径
    - **解压侧 per-entry 兜底**：三引擎 `ExtractAsync` 的 catch 从仅 `UnauthorizedAccessException` 扩展为 `IOException or UnauthorizedAccessException`（TAR 循环 / `.gz` 单文件 / 7z 全量分别补齐）；`ExtractEntriesAsync` 新增 per-entry try/catch（`OperationCanceledException` 直抛，UA/IO 跳过该条目继续），`failedEntries` 计数并写入完成日志（Zip/7z/TarGz 全部对齐，`.gz` 单文件分支亦补 try/catch）
  - 涉及文件：`Utils/ReadErrorHandler.cs`（新增）、`Engines/ZipEngine.cs`、`Engines/SevenZipEngine.cs`、`Engines/TarGzEngine.cs`
  - 验证：`dotnet build` Core / Avalonia 均 0 错误；`dotnet test` Core 301 通过 + Avalonia 78 通过 / 2 既有 SKIP（两版 UI 同步受益）；解压 `ExtractAsync` 的 `FailedEntries` 经 `ExtractResult` 流向 CLI/全量解压摘要，`ExtractEntriesAsync` 受 `Task` 返回类型所限仅日志体现（不改共享接口签名）

#### v0.5.0 (2026-08-24) 发布脚本 copy-7z-dll 按 PE 头校验架构，x86 不再误拷 64 位 7z.dll
- **背景**：用户反馈安装包内 `x64\7z.dll` 与 `x86\7z.dll` 是相同文件——实证属实（两目录 SHA256 完全一致）。根因：`scripts/copy-7z-dll.ps1` 的 fallback 分支基于错误注释「现代 7-Zip 分发通用二进制」，在构建机只装 64 位 7-Zip 时把 64 位 dll 复制进 `x86\` 目录；GitHub Actions runner 同样只有 64 位，**历届官方发布包的 x86\7z.dll 全是假货**。附带反向 bug：只装 32 位 7-Zip 的构建机会把 32 位 dll 当 `$found64` 塞进 `x64\`
- **影响面**：官方包仅发 win-x64（`Is64BitProcess` 恒真）故无实际故障，仅 ~1.9MB 死重；自建 win-x86（csproj `RuntimeIdentifiers: win-x64;win-x86` 设计内场景）会加载假 dll 导致 7z/RAR/ISO 全部不可用
- **修复**：候选文件逐一读 PE 头 COFF Machine 字段判定真实架构（0x8664→x64 / 0x014C→x86 / 0xAA64→ARM64 跳过），每架构仅从真实匹配源复制；缺失架构警告跳过、不建目录（宁缺毋假）；删除错误 fallback
- **配套**：`installer.iss` + `installer-selfcontained.iss` 的 x86 行加 `skipifsourcedoesntexist`（脚本跳过复制时安装包照常编译）；x64 行保持必需，缺失时让打包大声失败
- 验证：AST 提取 `Get-PEMachine` 单测（真 dll→'x64'，垃圾文件→拒识）；本机完整跑脚本——x64 复制哈希一致、x86 警告跳过不建目录、ExitCode=0

#### v0.5.0 (2026-08-25) 压缩源文件共享读打开——修复被占用文件导致整个压缩终止
  - **背景**：压缩时遇到正被 Word/Excel 等编辑器打开的文件必失败——`File.OpenRead` 隐含 `FileShare.Read`（禁止他人写），在 Windows 内核双向共享契约下与编辑器已持有的 ReadWrite 权限冲突（新句柄的共享声明必须覆盖已有句柄的已授权限），抛 IOException「文件正由另一进程使用」；引擎的 3 次瞬时重试撞同一把锁全部无效，最终整个压缩任务终止。Core 的 ErrorResolver（重试/跳过/中止）机制仅 WPF 版接线（`App.CreateCompressOptions`），Avalonia 版迁移时遗漏
  - **方案**（治本层，零交互）：新增 `Utils/SharedReadStream.cs`——`OpenRead(path)` 以 `FileShare.ReadWrite | FileShare.Delete` 打开（7-Zip 同款语义：只读不排斥写入方），替换压缩侧 4 处用户源文件读取：`ZipEngine.ReadFileWithRetry`（ZIP 明文压缩主路径）、`ZipEngine.AddToArchiveAsync` copy-mode 源文件流、`TarGzEngine.TarWriteFileWithRetry`、TarGz `.gz` 单文件分支。读取压缩包本身与临时目录副本保持原行为；7z 与加密 ZIP 走 SharpSevenZip 原生一次性调用无法逐文件容错，另行规划；ErrorResolver 兜底层（真·独占锁场景）亦待后续
  - 涉及文件：`Utils/SharedReadStream.cs`（新增）、`Engines/ZipEngine.cs`、`Engines/TarGzEngine.cs`、`tests/MantisZip.Tests/SharedReadStreamTests.cs`（新增：模拟编辑器以 ReadWrite+ShareRead 持有源文件，同时锁定新旧行为防回退）；构建 0 错误，Core 测试 301/301 通过（两版 UI 同步受益）
#### v0.5.0 (2026-08-19)
- 添加到压缩包支持重名条目冲突处理：新增 `AddConflictHelper`（条目名级解析，语义方向与解压相反：新数据更新/更大→覆盖）；ZIP copy-mode `keepEntryNames` 排除被覆盖条目、legacy Phase 2 应用解析结果；7z 覆盖经 `ModifyArchive`(index→null) 删除 + `CompressFileDictionary` Append 重加
#### v0.5.0 (2026-08-18)
- 添加文件到压缩包时保留浏览目录前缀（entryBasePath）：7z 改用 `CompressFileDictionary` 精确控制条目名；ZIP 传入 entryBasePath
#### v0.5.0 (2026-08-12) 测试压缩包时文件进度条不再停滞（TestArchiveAsync 补 FilePercentComplete）
  - **背景**：点击「测试」时进度窗口的文件进度条（`FilePercentComplete`）从不更新——三个引擎的 `TestArchiveAsync` 上报的 `ArchiveProgress` 均未设置 `FilePercentComplete`，而 UI 侧（WPF `ProgressWindow.SetProgress` / Avalonia `ProgressViewModel.SetProgress`）只在 `HasValue` 时更新文件进度条，导致其恒为 0（总体进度条正常）。解压/压缩路径均有 per-file 上报，唯独测试路径遗漏
  - **方案**：`ZipEngine.TestArchiveAsync` 与 `TarGzEngine.TestArchiveAsync` 将 `CopyTo(Stream.Null)` 改为 buffered 复制循环（100ms 节流，复用解压模式），上报 `FilePercentComplete` 0 → 中间值 → 100；`TarGzEngine` `.gz` 单文件分支补 `=100`；`SevenZipEngine.TestArchiveAsync` 因 `ExtractFile` 为原子调用（内部校验 CRC）无法取中间进度，在提取前后各上报一次 `FilePercentComplete = 0`/`=100`
  - 涉及文件：`Engines/ZipEngine.cs`、`Engines/TarGzEngine.cs`、`Engines/SevenZipEngine.cs`；构建 0 错误，Core 测试 253/253 通过（WPF/Avalonia 两版同步受益）
#### v0.5.0 (2026-08-09) Core 新增 ArchiveCommentReader（ZIP + RAR5 注释统一读取）
  - **背景**：RAR 注释此前完全未读取（仅 ZIP 经 `ZipCommentHelper` 读写）；实测验证 7z.dll 26.00 的 RAR5 handler 通过 kpidComment 提供归档注释（UTF-8 → UTF-16 转换正确），RAR4（旧格式）CMT 注释块 7z.dll 不解析无法读取
  - **方案**：新增 `Utils/ArchiveCommentReader.cs`——`ReadComment(path, format, password?)`：ZIP → `ZipCommentHelper`（Trim）；RAR → `SevenZipEngine.EnsureLibraryPath()` + `SharpSevenZipExtractor.ArchiveProperties` 中 `Name=="Comment"` 项；其他格式/失败返回 null（容错不抛）
  - 涉及文件：`Utils/ArchiveCommentReader.cs`（新增）；构建 0 错误，实测 RAR5 中文注释/ZIP 注释/不支持格式/缺失文件四种场景正确
#### v0.5.0 (2026-08-09) ZIP 注释编码兼容（GBK 回退）+ TextEncodingDetector.DecodeText
  - **背景**：ZIP EOCD 注释字段无编码标志，中文 Windows 上旧工具（WinRAR 旧版、Windows 压缩文件夹等）多用本地代码页（GBK）写注释，`ZipCommentHelper.ReadComment` 固定 UTF-8 解码导致乱码（真实案例 `testPreview (2).zip` 注释「这个压缩包用来测试 MantisZip。…」）
  - **方案**：`TextEncodingDetector` 新增 `DecodeText(byte[], systemFallbackCodePage=0)`（探测顺序：UTF-8 BOM → 严格 UTF-8 解码（`UTF8Encoding(false,true)` 抛 `DecoderFallbackException` 则回退）→ 系统 ANSI 代码页，含 `RegisterProvider`）；`ZipCommentHelper.ReadCommentFromStream` 改用之。UTF-8 注释（现代工具）不受影响
  - 涉及文件：`Utils/TextEncodingDetector.cs`、`Utils/ZipCommentHelper.cs`；实测 GBK 注释 ZIP 读出正确中文、UTF-8 注释回归正常
#### v0.5.0 (2026-08-08) 引擎压缩取消时清理部分输出文件
  - **背景**：CLI 压缩被取消（用户点 X 或取消按钮）后，`TarGzEngine`/`SevenZipEngine` 的 `CompressAsync` 直接抛 `OperationCanceledException`，部分写入的输出文件残留在磁盘上，与 `ZipEngine` 既有取消清理（`CleanupSplitFiles`/`File.Delete`）行为不一致
  - **方案**：两引擎 `CompressAsync` 的 `Task.Run` lambda 外包 try-catch `OperationCanceledException` → 删除 `outputPath`（清理失败仅记 `CoreLog.Error` 不吞异常）→ rethrow；`ZipEngine` 加密分支（SharpSevenZip）确认已被既有 catch 覆盖无需改动
  - 涉及文件：`Engines/TarGzEngine.cs`、`Engines/SevenZipEngine.cs`；构建 0 错误
#### v0.5.0 (2026-08-08) 便携包预置默认设置（release.yml New-PortableZip）
  - **背景**：便携版此前不含任何默认设置（Avalonia 版 `AppSettings` 不写默认文件，缺失即全部默认值）；新增"自动展开"开关需新用户默认激活
  - **方案**：`New-PortableZip` 打包时复制 `installer\prebuilt\settings.json` 为 zip 内 `Data\settings.json`，并替换安装向导占位符 `__LANG__`→`zh`、`__THEME__`→`System`（UTF-8 无 BOM 写出，避免 PS5.1 编码问题）；prebuilt settings.json 同步加 `AutoExpandTreeToCurrent: true`。Avalonia 便携模式读取 exe 旁 `Data/settings.json`（见 Avalonia 线索条目）
  - 涉及文件：`.github/workflows/release.yml`、`installer/prebuilt/settings.json`
#### v0.4.5 (2026-08-07) ShellExt COM 右键菜单 exe 名修复（Avalonia 点击无效果）
  - `ContextMenuHandler.InvokeCommand` 硬编码查找 `MantisZip.UI.exe`（WPF 版 exe 名），而 ShellExt 为两 UI 项目共享 → Avalonia 部署目录下只有 `MantisZip.UI.Avalonia.exe`，Explorer 点击菜单时找不到 exe 返回 E_FAIL，表现为「菜单能显示但点击无反应」（WPF 正常）
  - 修复：优先探测 `MantisZip.UI.Avalonia.exe`、回退 `MantisZip.UI.exe`（部署目录只会存在其中一个，WPF 行为不变）
  - 涉及文件：`src/MantisZip.ShellExt/ContextMenuHandler.cs`；构建 0 错误
#### v0.4.5 (2026-08-07) 路径清单统一 Core 侧（A/B 数据集：压缩计划唯一事实来源 + 文件白名单）
  - 新增 `Core/Abstractions/CompressPlan.cs`（`CompressPlanItem(SourcePath, OutputArchivePath, IncludedFiles)`）与 `Core/Utils/CompressPathPlanner.cs`（输出包路径**唯一**公式：ComputeArchiveName/ComputeOutputPath/PlanSeparate/PlanSingle，目录源用完整目录名）
  - `ArchiveOptions.FileWhitelist`（文件白名单，过滤激活时只压匹配文件）；`FileScanner.CollectFiles` 加 whitelist 参数；ZipEngine/TarGzEngine 透传、SevenZipEngine 过滤激活改走展开路径（单目录快路径仅 whitelist==null 启用）；`AddToArchiveAsync`（Zip/SevenZip）同样按白名单过滤（堵「添加至已有压缩包」路径预览≠实际漏洞）
  - `CompressRequest.Plan`；`CompressService.GetOutputPaths` B 优先、`CompressSeparateAsync` 逐项消费 OutputArchivePath+IncludedFiles（无 B legacy 回退）、`CompressSingleAsync` 合并白名单、`ComputeSeparateOutputPath` 委托 planner
  - `ZipEngine.ExtractEntriesAsync` 三处 key 匹配补 `ArchivePath.Normalize`（totalBytes/filteredEntries/outputPathOverrides，TarGz/SevenZip 已归一化）修「解压过滤无效」Bug
  - 涉及文件：`src/MantisZip.Core/Abstractions/CompressPlan.cs`（新增）、`Utils/CompressPathPlanner.cs`（新增）、`Abstractions/ArchiveEngine.cs`、`Utils/FileScanner.cs`、`Engines/ZipEngine.cs`、`Engines/TarGzEngine.cs`、`Engines/SevenZipEngine.cs`、`Services/CompressService.cs`；Core 0 警告 0 错误
#### v0.4.5 (2026-08-07) 压缩引擎进度收尾报告补全（加密 ZIP / 7z 完成时进度不到 100%）
  - **加密 ZIP**：`ZipEngine.CompressAsync` 的 SharpSevenZip 分支在 `CompressFilesEncrypted` 后补发最终 `ArchiveProgress { PercentComplete=100, FilePercentComplete=100 }`——此前 `Compressing` 事件的 `s7zAccumPct` delta 累积通常到不了 100 且压缩后无收尾报告，进度条停在最后一个文件中间值
  - **7z**：`SevenZipEngine.CompressAsync` 最终报告（`PercentComplete=100`）补 `FilePercentComplete=100`，此前漏设导致文件进度条停在 accumulatedPercent
  - 涉及文件：`src/MantisZip.Core/Engines/ZipEngine.cs`、`src/MantisZip.Core/Engines/SevenZipEngine.cs`；Core 0 警告 0 错误，测试 253/253 通过
#### v0.4.5 (2026-08-07) 发布管线切 Avalonia（release.yml + 两个 installer + 7z.dll 打包）
  - **背景**：WPF 进入维护模式，发布产物改为 Avalonia 版（`MantisZip.UI.Avalonia.exe`）。release.yml 两个 publish 步骤切到 `src\MantisZip.UI.Avalonia\MantisZip.UI.Avalonia.csproj`
  - **installer.iss / installer-selfcontained.iss**：exe/pdb/deps/runtimeconfig 文件名切 Avalonia；语言文件路径 `Resources\strings.*.json` → `Localization\strings.{en,zh-CN}.json`（Avalonia 输出结构差异）；移除 WPF 专属 `Resources\App.ico`/`Resources\Icons\*.ico` 引用（App.ico 仅嵌入 avares），新增 `Resources\Cursors\*.cur`（拖拽光标运行时从磁盘加载）；SetupIconFile 指到 Avalonia 的 App.ico
  - **.NET 检测**：`Microsoft.WindowsDesktop.App` → `Microsoft.NETCore.App`，下载 URL 改 `dotnet-runtime`（Avalonia 是 `net9.0` 非 windows TFM，仅需 .NET Runtime）
  - **移除 WebView2**：Avalonia 当前 HTML/Markdown 走 ReverseMarkdown→原生控件树，不使用 WebView2 → 删除两个 installer 的 WebView2 检测/下载/离线捆绑逻辑（含 `installer\download-redist.ps1`）与 release.yml 对应步骤
  - **7z.dll 打包**：Avalonia csproj 新增 `CopySevenZipDll` target（publish 后调 `scripts/copy-7z-dll.ps1` 复制到 x64/x86，与 WPF csproj 对齐），installer 依赖该输出
  - **顺手修复既有 bug**：installer.iss 的 `MsgBox(..., MB_YESNOCANCEL + MB_ICONQUESTION)` 第二参数用 Win32 常量（Inno 6 期望 `TMsgBoxType` 枚举）→ 改 `mbConfirmation`，该错误此前一直被 WPF exe 缺失错误挡住，修复后 [Code] 段可正常编译
  - 涉及文件：`.github/workflows/release.yml`、`installer.iss`、`installer-selfcontained.iss`、`src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj`、`installer/download-redist.ps1`（删除）；本地验证：Avalonia Release publish + 两个 ISCC 编译均成功
#### v0.5.0 (2026-08-07) 版本号 0.5.0 + 安装包重新生成
  - 版本号同步更新到 0.5.0（两个 UI 项目 AppConstants.cs + csproj，Avalonia csproj 从落后的 0.4.4 对齐）；docs/PLAN.md、docs/PROGRESS.md 顶部当前版本同步
  - 重新生成 Avalonia 安装包：framework-dependent + self-contained publish（exe FileVersion 0.5.0.0）→ ISCC 编译 `MantisZip-0.5.0-Setup-WebSetup.exe` / `MantisZip-0.5.0-Setup-Offline.exe`，ProductVersion 验证 0.5.0
#### v0.5.0 (2026-08-07) 便携版双变体 + WebSetup native 库缺失修复
  - **双便携版**：release.yml 的 portable 打包步骤改为生成两个——自包含（`-Portable.zip`，捆绑 .NET 9 运行时，85MB）+ framework-dependent（`-Portable-FrameworkDependent.zip`，需系统预装 .NET 9，51MB）；Create Release 资产收集通配符改 `*-Portable*.zip`
  - **修复 WebSetup 缺 native 库（既有 bug）**：release.yml 的 framework-dependent publish 原本不带 RID（`net9.0` 跨平台 TFM）→ 输出全平台 runtimes（linux/osx/arm 等 632MB 垃圾），且 native 库（libSkiaSharp.dll 等）落在 `runtimes\win-x64\native\` 子目录，而 installer.iss 的 `publish_output\*.dll` 只匹配根目录 → **WebSetup 安装包缺 SkiaSharp/HarfBuzzSharp native，装上无法运行**（11.7MB 异常偏小）。改为 `--runtime win-x64` 后 native 进根目录，通配符覆盖，WebSetup 增至 17.9MB（已用 ISCC 日志确认 libSkiaSharp.dll/libHarfBuzzSharp.dll/av_libglesv2.dll/e_sqlite3.dll 均打包）
  - 涉及文件：`.github/workflows/release.yml`；本地验证两个便携版（自包含 292 条目含 hostfxr/coreclr；framework-dependent 108 条目 native 齐全、零全平台垃圾）+ WebSetup 重编译成功
#### v0.5.0 (2026-08-07) 发布物移除调试符号（PDB）
  - **背景**：便携包打包用 `Compress-Archive "$Src\*"` 全量打包，把 publish 生成的 PDB 全带上了（含第三方原生库 `libSkiaSharp.pdb` 80MB + `libHarfBuzzSharp.pdb` 22MB）；installer 也显式打包应用自身 `MantisZip.Core.pdb` + `MantisZip.UI.Avalonia.pdb`
  - **结论**：PDB 运行时完全不需要；第三方原生库符号在微软 symbol server 公开（用户无价值），应用自身符号也应按现代发行惯例由开发者自留（崩溃报告用版本号匹配）
  - **便携包**：`New-PortableZip` 改用 7z 打包（CI 已装 7-Zip）——`7z a -tzip -mx=9` + `-xr!*.pdb` 排除全部 PDB，且 `Push-Location $Src` 避免 zip 内出现 `publish_output` 前缀（解压即用）；压缩比更高（Compress-Archive Optimal → 7z -mx=9）。自包含 85.2→**53.8MB**、framework-dependent 51→**22MB**
  - **installer**：installer.iss / installer-selfcontained.iss 移除 Debug symbols 段（两个 PDB 引用）；WebSetup 17.9→17.5MB、Offline 41.3→41.1MB
  - 涉及文件：`.github/workflows/release.yml`、`installer.iss`、`installer-selfcontained.iss`；本地验证两便携包 PDB=0、无目录前缀、关键文件齐全；两 installer 编译成功
#### v0.4.5 (2026-08-06) new-format-support 计划扩展（方案 A+B 并入 + 外部库调研）
  - 计划重写为 9 阶段：P0 基础设施 → P1 UI 放开 TAR/GZIP → P2 BZip2 → P3 XZ → P4 Zstd（SharpCompress 0.48.1 内置）→ P5 Brotli（.NET 内置 BrotliStream，方案 B）→ P6 7z.dll 只读解锁（CAB/ARJ/LZH/CHM/CPIO/DEB/RPM/WIM/XAR/LZMA/MSI 共 11 种，纯映射零引擎改动，决策 8 已验证 6 处 extractor 构造均为自动检测）→ P7 文件关联独立开关 → P8 验证
  - 枚举扩展：`ArchiveFormat` 4→15 成员、`SevenZipEngine.CanHandle` 白名单 3→14、新增 `BrotliEngine.cs`
  - 外部库调研结论：libarchive（LibArchive.Net，重叠高）不引入、wimlib/SharpZipLib 冗余、LZH/LHA 7z.dll 已读、RAR 写入无解（保留外置 rar.exe）
  - 涉及文件：`.omo/plans/new-format-support.md`、`docs/PLAN.md`（规则 1，工时 12-20h → 11-16h）
#### v0.4.5 (2026-08-04) AGENTS.md 新增 session 自动执行规则 9–12
  - 规则 9：Windows 环境下禁止 Unix 风格 shell 命令（PowerShell 语法 + `rg`/内置工具优先）
  - 规则 10：提交信息必须使用 conventional commits 风格（`<type>(<scope>): 中文描述`）
  - 规则 11：新功能默认只改 Avalonia，WPF 仅在修复 bug 时动（共享层不受限但需评估兼容性）
  - 规则 12：修改后必须构建验证（对应项目 `dotnet build` + 测试，`lsp_diagnostics` 无错误）
  - 涉及文件：`AGENTS.md`（纯文档，无代码变更）
#### v0.4.5 (2026-08-03) AGENTS.md 新增 ComputeDirectoryStats 目录聚合契约说明
  - 新增「Directory aggregation — ComputeDirectoryStats」小节：`DirStats` 字段语义（递归子树和 / Count 仅文件 / NewestModified 忽略 MinValue）、消费者（Avalonia `PopulateEntries`）、与 ResultTreeView `CalculateDescendantStats` 的差异（`TotalDescendantCount` 含目录、无压缩后大小/日期）
  - 涉及文件：`AGENTS.md`（纯文档，无代码变更）
#### v0.4.5 (2026-08-03) 目录聚合统计 DirStats 增加 NewestModified
  - `DirStats` 记录新增 `DateTime NewestModified` 字段（Count/Size/CompressedSize/NewestModified）
  - `ComputeDirectoryStats` 同一趟遍历聚合子树最新文件修改时间（`Max`，`DateTime.MinValue` 文件不参与），递归累加语义不变
  - 涉及文件：`ArchiveEntryLister.cs`；新增 `FileListFilterTests.cs` 5 个用例（子树和 / 压缩和 / 最新日期忽略 MinValue / 文件计数 / 根文件与空目录无条目）
  - Core 241/241 测试通过，构建 0 errors
#### v0.4.5 (2026-08-03) ArchiveEntryExtractor 支持纯 GZip 单文件与 ISO 单条目提取
  - `ExtractEntryAsync`：新增 `.gz` 单文件分支（`ExtractGZipEntry`，GZipStream 直接解压；`IsPlainGZipFile` 判定 `.gz` 且非 `.tar.gz`），修复拖拽解压 .gz 抛 `InvalidFormatException`（TarReader 无法解析纯 gzip 流）
  - `ExtractEntryAsync`/`ExtractHeadAsync`/`ExtractTailSync`：`ArchiveFormat.Iso` 并入 SharpSevenZipExtractor 分支，修复 ISO 单条目提取/头部提取抛 `NotSupportedException`（7z.dll 原生支持 ISO9660，与 `SevenZipEngine.CanHandle(Iso)` 一致）
  - 涉及文件：`ArchiveEntryExtractor.cs`
  - 构建 0 errors；实测 .gz/.iso/tar.gz 提取成功（WPF 拖拽解压同源受益）
#### v0.4.5 (2026-07-31) FolderNode 新增 OnPropertyChanged 受保护方法
  - `FolderNode` 新增 `protected void OnPropertyChanged(string)`，供 PreviewTreeNode 继承使用
  - 涉及文件：`ArchiveTreeBuilder.cs`
  - 构建 0 errors
#### v0.4.5 (2026-07-27) 异步冲突解析 API — ConflictResolverAsync + ResolvePathAsync
  - `ArchiveOptions` 新增 `ConflictResolverAsync`（`Func<FileConflictInfo, Task<FileConflictAction>>?`）
  - `FileConflictHelper` 新增 `ResolvePathAsync`，优先使用异步回调，退回到同步 ResolvePath
  - 涉及文件：`ArchiveEngine.cs`、`FileConflictHelper.cs`
  - 构建 0 errors，Core 236/236 测试通过
#### v0.4.5 (2026-07-27) 引擎异步冲突解析 — Task.Run(async) + await ResolvePathAsync
  - ZipEngine/SevenZipEngine/TarGzEngine 的 ExtractAsync/ExtractEntriesAsync Task.Run 改为 async() => await ResolvePathAsync
  - 涉及文件：`ZipEngine.cs`、`SevenZipEngine.cs`、`TarGzEngine.cs`
  - 构建 0 errors，Core 236/236 测试通过
#### v0.4.5 (2026-07-27) CompressConflictResolver async 化 — ResolveConflictAsync
  - `CompressConflictResolver` 从同步委托改为异步（`Task<CompressConflictResolution>`）
  - `CompressService.ResolveConflict` → `ResolveConflictAsync`，所有调用处 `await`
  - 涉及文件：`CompressConflict.cs`、`CompressService.cs`
  - 构建 0 errors，Core 236/236 测试通过
#### v0.4.5 (2026-07-20) Avalonia Shell/COM 集成—CopyShellExtComhost MSBuild 目标
  - MantisZip.UI.Avalonia.csproj 添加 CopyShellExtComhost 构建目标（AfterTargets Build/Publish）
  - 使用硬编码路径引用 ShellExt 输出（避免跨 TFM ProjectReference 冲突：Avalonia net9.0 × ShellExt net9.0-windows10.0.17763.0）
  - 构建后自动复制 comhost.dll + MantisZip.ShellExt.dll + runtimeconfig.json 到 Avalonia 输出目录
#### v0.4.4 (2026-07-13) ZipEngine SharpCompress 迁移 Plan B 确认完成
  - SharpSevenZip `OutArchiveFormat.Zip`+`Aes256` 替代 SharpZipLib 加密回退
  - `MantisZip.Core.csproj` 已无 SharpZipLib 引用；Core 构建 0 错误 0 警告；236/236 测试通过
#### v0.4.4+ (2026-07-08) AddToArchiveAsync 加密条目预检
  - 新增显式预检：遍历加密条目但未提供密码 → 提前抛出 `InvalidOperationException`
  - 修复 CI 环境 `CryptographicException` 测试失败（改为确定性异常）
#### v0.4.4+ (2026-07-02) 压缩包路径处理一站式重构 — ArchivePath 统一入口
  - 新建 `ArchivePath` 类：`Normalize()` / `GetFileName()` / `GetDirectoryName()` / `GetFileNameWithoutExtension()` / `FindEntry()`
  - 消除 4 种遗留路径处理模式（29 处 `Replace` + 16 处 `TrimEnd`）
  - 11 个文件修改
#### v0.4.4 (2026-07-01) 安装包增强 — .NET 9 自动下载 + 离线包
  - installer.iss 新增 .NET 9 Desktop Runtime 自动检测 + 下载安装
  - 安装包文件名标准化：`NoDotNet` → `WebSetup`，`Setup` → `Offline`
  - 离线安装包捆绑 WebView2 Standalone Installer（`installer-selfcontained.iss`）
#### v0.4.4 (2026-06-30) 魔数检测预览系统 Phase 1 — Core 引擎
  - `FileFormatDetector`（35+ 魔数签名 + ZIP 子类型 + PE 双重验证）
  - `LooksLikeText()` 启发式检测纯文本文件
  - `ExtractHeadAsync`/`ExtractHeadTailAsync` 压缩包条目标头提取
  - `FileFormatHelper` 90+ 格式中文显示名
  - `ArchiveEngineFactory` 魔数兜底：扩展名未匹配时读取头部字节识别真实格式
#### v0.4.3+ (2026-06-29) 预览系统计划更新（Avalonia 方向 + 快速预览模式）
  - 分析 WPF→Avalonia 迁移对预览系统各格式的影响
  - 三级依赖隔离体系：Magick.NET/LibVLC 等拆分为可选插件
#### v0.4.3 (2026-06-22) DynamicFormatOptionsPanel 后端接线
  - `ArchiveOptions`/`CompressRequest` 新增 `FileNameEncoding`、`SevenZipCompressionMethod`、`SevenZipSolid`
  - ZipEngine 根据 `FileNameEncoding` 选择 ZIP 文件名编码
  - SevenZipEngine 根据选项选择压缩方法/固实模式
#### v0.4.2 (2026-06-20) ZIP copy-mode 优化 + UAC 提权
  - `ZipBinaryRewriter`：二进制级压缩流直拷（EOCD 扫描 + CDFH 解析 + LFH 读写 + 中央目录重建）
  - `AppSettings.AllowElevation` + `App.Elevation.cs` + 3 个提权对话框
  - 设计文档：`zip-copy-mode-optimization.md` / `uac-elevation-permission.md`
#### v0.4.1 (2026-06-18) 自包含安装包
  - `installer-selfcontained.iss` 完全离线安装包
  - 依赖下载脚本 `download-redist.ps1`
#### v0.4.0 (2026-06-15) 发布基础设施
  - `.github/workflows/release.yml` 自动化发布
  - 版本号从 git tag 派生，CI 自动写入
  - installer.iss：`#ifndef MyAppVersion` 支持 `/d` 命令行参数覆盖
#### v0.3.13 (2026-06-15) 完全移除 SharpZipLib 生产代码依赖
  - `MantisZip.Core.csproj` 移除 SharpZipLib 包引用（保留 test-only）
  - ZipEngine 加密路径 SharpZipLib → SharpSevenZip
#### v0.3.13 (2026-06-13) DPAPI → AES-GCM 跨平台加密
  - `IDataProtector` 接口 + `AesGcmDataProtector`（AES-256-GCM）
  - `PasswordManager` 移除 `[SupportedOSPlatform("windows")]`
  - 旧 DPAPI 格式自动迁移
#### v0.3.13 (2026-06-12) ZipEngine SharpZipLib → SharpCompress 迁移
  - `CompressAsync` / `AddToArchiveAsync` / `DeleteEntriesAsync` 全部迁移
  - 加密路径保留 SharpZipLib 回退（后由 v0.4.4 SharpSevenZip 替代）
#### v0.3.14-dev (2026-06-11) Avalonia Phase 0 — 共享层适配
  - `ArchiveTreeBuilder` + `ArchiveEntryLister` 从 WPF 提取到 Core/Services
  - `FolderNode` 类从 WPF 移到 Core
#### v0.3.13 (2026-06-11) RAR 提取进度条
  - `WriteProgressStream`（Core/Utils）支持 SharpSevenZip 同步 ExtractFile 进度回调
  - 100ms 节流，与 ZipEngine 每文件进度模式一致
#### v0.3.11 (2026-06-08) ZIP 编码兼容性
  - `ArchiveEntryExtractor` 统一提取，CP437/GBK 自动探测
#### v0.3.9 (2026-06-06→07) ShellIntegration 拆分 + ZipCommentHelper
  - ShellIntegration.cs 拆为 ShellIntegration.Menu.cs + ShellIntegration.Assoc.cs
  - `ZipCommentHelper` 直接操作 ZIP EOCD 字节，不依赖 SharpZipLib
#### v0.3.8 (2026-06-06) ShellExt COM 持续改进
  - 修复 ShellExt `_fullFileList` 跨右键调用批次污染（2 秒时间窗口检测）
  - 永久缓存图标 HBITMAP，消除每次右键 40-120ms 图标重载延迟
#### v0.3.7 (2026-05-31) ShellExt COM 组件创建
  - 新建 `MantisZip.ShellExt` 项目（.NET 9 类库，`<EnableComHosting>true</EnableComHosting>`）
  - `ContextMenuHandler.cs` + `NativeMethods.cs` Win32 互操作
  - COM 注册 + AppSettings 同步到注册表
#### v0.3.4 (2026-05-28~29) 引擎统一
  - SharpZipLib→SharpCompress（ZipEngine/TarGzEngine）
  - 7z.exe/SevenZipExtractor→SharpSevenZip 2.0.45
  - SevenZipExtractor NuGet 包移除
