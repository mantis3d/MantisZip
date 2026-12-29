# 第三方文件管理器目标路径识别 —— 内嵌配置适配器（Arke / Total Commander / Directory Opus）

> **状态**: 📋 待排（2026-12-29 从 [drag-drop-direct-extract.md](../进行中/drag-drop-direct-extract.md) 拆出；**不属于 v0.5.11 验收**；版本号待排期确认）
> **用户决策（2026-12-29）**: 拖入识别纳入 Arke（已真机只读验证）、Total Commander（待实机验证）、Directory Opus（已真机只读验证，2026-12-29，13.23.3）；实现形态为**通用适配器引擎 + 三份内嵌配置适配器**，不为每个软件写 C# 解析器（一期只做配置化，不引入脚本）。同日按讨论建议修订：**不做用户适配器**（无授权层、无能力组、无设置区），配置引擎结构保留、等有真实需求再加；**Arke 先用官方 `arke.exe --api` 子进程跑通**，`WM_COPYDATA` 原语暂缓；整个任务**分三期交付**（引擎 + Arke → Total Commander → Directory Opus）。同日再按讨论确认：**Arke 没有窗格几何/光标命中 API（主窗口为单 HWND 自绘），不按鼠标落点判栏，只认当前活动窗格**；拖到非活动窗格也解压到活动窗格，记为已知限制（KI-032）。拖入识别与 v0.5.13「拖出给第三方」是两件不同的事。
> **范围**: 只给现有「拖入直接解压」增加配置驱动的第三方目标路径适配：引擎提供与具体软件无关的通用原语，配置只声明匹配与查询步骤，目标仍是对方当前活动文件夹。不得写软件专用原语（不允许出现 `arke_query` / `total_commander_path` 之类的引擎操作）；不做拖出、不改变对方状态、不改变 Explorer/桌面/#32770 的既有路径与回退。通用 UIA 框架、脚本接口、在线下载/适配器市场、用户自定义适配器不在本期。
> **分支**: 产品代码落 `alpha`（规则 19）；计划文档在 `plans`
> **预估工时**: **26–41h**（A 期引擎 + Arke 14–20h / B 期 Total Commander 4–7h / C 期 Directory Opus 8–14h；C 期上调含真机验证后新增的通用子窗口几何/光标命中原语）
> **前置**: v0.5.11 拖拽收尾手工验收完成；当前排期里 v0.5.12 已被「启动性能二期」占用，本计划版本号待排期确认，开工前按规则 2 核对版本号。

---

## TL;DR

```
目标窗口 → 既有 Explorer/桌面/#32770 原生识别（优先且不变）
        → 内嵌配置适配器 registry 匹配（目标窗口及祖先链；固定顺序 Arke → TC → Opus）
        → 执行该配置的步骤流水线（通用原语，无软件专用操作）
        → 校验最终路径是已存在的本地盘符/UNC 目录
        → Success（走现有直接解压）/ Warning（红框，松手回退解压设置窗）/ None（无适配器命中）
```

- **三份配置全部内嵌只读**（编译进程序的只读资源），不存在用户可写目录、不扫描用户配置、**不提供启用/停用/确认界面**。
- **Arke 先用子进程**：`exec` 原语（加 stdin）跑 `arke.exe --api -`，只在目标窗口变化与松手时查。`copyDataRequest`（隐藏顶层接收窗 + 独占 STA 消息循环）**不在本期**；只有确认真机 90ms 子进程开销不可接受时才重新评估。
- **三期交付**：A 期（配置引擎 + Arke）独立可交付；B 期 TC、C 期 Opus 各自先真机验证假设再承诺；某项真机不可行时保留已完成项并按规则 21 登记 `docs/KNOWN_ISSUES.md`。

---

## 范围与明确不做

| 做什么 | 不做什么 |
|---|---|
| 配置模型 + schema 校验 + 通用原语 + 统一匹配门面 + TTL 缓存/松手强制重查 | **用户适配器**：不扫描 `AppSettings.DataDir/adapters/`，不做 SHA-256 授权记录、能力组（`windowQuery` / `programRun`）与强制检查 |
| 三份内嵌只读配置（随程序编译，不落可写目录） | 设置窗「适配器」管理区、启用确认框、重新扫描、打开适配器目录 |
| 既有 `DropTargetDetector` / `OverlayController` 共用一个门面 | 软件专用原语、循环/回跳/任意表达式/eval/脚本、在线下载或市场、热重载/文件监听 |
| 三个文件管理器的活动文件夹识别 | 拖出给第三方（v0.5.13）、UAC/提权、改变目标程序状态、改变 Explorer/桌面/#32770 行为 |

> **用户适配器留作后续扩展**：本计划保留「配置驱动」的引擎结构，未来若要支持用户自写适配器，再加默认禁用、逐个确认、绑定文件内容 SHA-256 与能力集合的授权层与最小设置区。那部分设计不丢，见文末「未来扩展（不在本期）」，本期不实现。

---

## 总体设计：通用适配器引擎 + 内嵌配置适配器

- **数据流**：目标窗口 → 既有 Explorer/桌面/#32770 原生识别（优先且不变）→ 配置适配器 registry 匹配（目标窗口及祖先链）→ 执行该配置的步骤流水线 → 校验最终路径是已存在的本地盘符/UNC 目录 → `Success` / `Warning` / `None`。成功走现有直接解压；命中适配器但查询/解析失败返回 `Warning`（红框，松手回退解压设置窗）；没有任何适配器命中才是 `None`。
- **配置模型**：每个适配器一个 JSON 配置文件，含 `schemaVersion`、`id`、可选 `name`、`match`、可选 `timeoutMs` / `cacheTtlMs`、`steps` 与 `output`。**不含 `capabilities` / `priority`**：三份内置配置按固定顺序（Arke → TC → Opus）匹配，全部受信、无需能力申请与授权。`match` 只做声明的匹配（窗口类、进程名等，目标窗口及祖先链）；上下文向步骤提供原始目标句柄、命中的顶层窗口句柄、进程信息、窗口类与祖先链。步骤按顺序执行，各有 `id`、`op` 与有类型的参数，可以引用上下文或前面步骤的输出。
- **表达力边界**：只做有限步骤 + 简单 `when`（比较/存在/非空）与 `select`/值映射，不做循环、回跳、任意表达式、eval 或动态代码；未知版本、未知 op、未知字段/参数错误都让该配置无效，不执行半截流程。DSL 不能膨胀成另一门编程语言；发现覆盖不了的软件时先评估能否补一个**通用**原语，不写软件专用操作。
- **加载与校验**：三份配置作为**程序内嵌只读资源**编译进程序，不放用户可写目录，也不存在用户配置覆盖。启动时一次性解析并做严格 schema 校验；因为配置随程序发布，**坏配置应在构建/单测阶段就失败**（契约测试加载真实配置文件）；运行期校验失败只记日志并跳过该适配器，不影响启动和既有拖拽。
- **唯一快照**：启动时把配置解析成不可变模型，**执行只吃这份内存快照**，执行前不再从磁盘/资源重读，避免校验后内容被替换的口径分叉。
- **匹配优先级**：Explorer/桌面/#32770（原生，最高）→ 内置三份配置（固定顺序 Arke → TC → Opus）→ 无。只执行第一个命中的适配器；命中后失败即 `Warning`，不静默改试其它适配器。未知窗口且无适配器命中才是 `None`。
- **统一结果**：`output` 取步骤输出的字符串；引擎不替配置猜路径，只做非空与现有 `Directory.Exists`/路径口径的最终校验。用户可见文案一律沿用本地化资源（如 `DragOverlay_NoPath` 或新的三语 key），配置不能提供 UI 文案；任何超时、异常、空/多结果、坏格式都收敛为 `Warning`，不抛到 UI 线程。

### 配置 schema 文档与示例（交付物之一）

随计划实现提供一份**配置格式说明 + 一份最小示例配置**（放仓库文档/测试夹具，供以后新增内置适配器的人照着写）：字段、各 op 的参数与返回类型、步骤引用写法、`when`/`select` 语义、错误码与超时规则。没有它，配置化只是引擎内部实现，未来维护者还得从 C# 反推。

---

## 通用原语集（按三份配置的实际需要收敛，不预造用不到的能力）

- **匹配/上下文**：窗口类、进程名、可执行文件路径/目录、祖先链；为命中窗口解析 helper 程序（`dopusrt.exe`）。
- **Win32（B 期）**：`sendMessage`（`SendMessageTimeout`，整数/句柄/文本返回，含 `WM_GETTEXT` 读取控件文本）与 `window.getText`。**不做 `copyDataRequest`**（隐藏顶层接收窗、独占 STA 消息循环、串行化/超时）——Arke 改走子进程；若以后确需实时候询再单独立项评估。
- **窗口几何/光标命中（C 期）**：枚举指定窗口的直接子窗口（句柄、类名、屏幕矩形、可见性）或等价的光标点命中步骤，以及当前光标屏幕坐标的获取；用于把光标位置映射到第三方文件管理器的分栏/窗格（Directory Opus 的 `dopus.filedisplaycontainer`）。只读查询，不向目标窗口发消息；纯通用原语，不写软件名或专用分支。光标坐标由调用上下文提供（覆盖层/松手入口已有），或由独立的 `cursor.getPos` 原语获取。
- **命令/临时文件（A / C 期）**：隐藏执行外部程序（`UseShellExecute=false`、参数数组不走 shell、工作目录限程序目录或引擎临时目录、超时、标准输出或临时文件、**stdin 输入**供 `arke.exe --api -` 使用）、每次查询唯一临时文件占位符与 `finally` 清理、`readTextFile` 仅读引擎为本次查询创建的临时文件（编码/大小上限）。
- **解析/变换**：JSON 字段选择与列表按字段过滤（布尔/等值）；XML XPath 与节点/属性筛选（C 期）；十六进制字符串规范化/数值比较、`trim`、简单映射/条件选择。

---

## 三个适配器

### Arke：官方 Integration API（已真机只读验证；A 期）

**验证方式**：Arke 0.15.2（2026-12-28 发布）已在本机运行；官方 `docs/integration.md`（v1）与实现已阅读，并用 PowerShell 探针只读查询了正在运行的 Arke 窗口，没有改动 Arke 的文件或界面。验证记录：

- `arke.exe --api -` 输入 `{"v":1,"cmd":"state","selection":false}` 可拿到窗口、标签、窗格与 `location`，一次约 90ms（子进程启动成本）。
- 直接向 Arke 主窗发 `WM_COPYDATA`（`dwData=0x454B5241`）同一请求，一次往返约 1ms；官方文档明确这是给对话框/热键用的快速通道。**本期不采用**，先用子进程跑通。
- 官方协议要点：
  - 主窗类名 `ArkeWindow`（菜单/提示是 `ArkeWindow.Popup`，查找主窗时不会误中）。
  - 请求：`arke.exe --api -` 从 stdin 读 UTF-8 JSON `{"v":1,"cmd":"state","selection":false}`（末尾 NUL 可选），stdout 返回同格式回复。
  - `state` 回复：`{"v":1,"windows":[{"hwnd":"0x...","active":true,"tabs":[{"active":true,"panes":[{"active":true,"location":{"kind":"folder","path":"E:\\"}}]}]}]}`。`windows` 按 Z 序前到后；每个窗口含全部 tabs，每个 tab 含全部 panes（`selection` 默认返回选中项，**请求时置 `false`**，避免选中几千项时回包到几 MB 并阻塞 Arke 窗口线程）。每个层级恰有一个 `active:true`；带上方面板时另一侧显示的标签为 `beside:true`（且非 active），跟随 active 即可。
  - `location.kind`：只有 `"folder"` 带可用的文件夹 `path`（含盘符、UNC 共享）；`remote`（url）、`search`（结果）、`archive`（内部文件夹无外部可打开路径）、`home`、`recycle_bin`、`other` 均**不是**可用文件夹，按无文件夹处理。官方明确「需要‘一个可用的文件夹路径’的工具，取 active pane 且 `kind == "folder"` 的 path，其余视为没有」。
  - 协议保证 v1 只增字段/命令/`location.kind` 不删改，未知字段应忽略；但未来新增的 kind 仍按「非 folder 即无文件夹」。
- **配置如何表达（只用通用原语）**：`match` = `ArkeWindow`；步骤 `exec` 运行 `arke.exe`（参数 `--api` `-`，stdin 写 `state` 请求）→ `json.select` 在 `windows` 中按 `hwnd` 与目标句柄数值相等找到对应窗口 → 选 `tabs` 中 `active==true` → 选其 `panes` 中 `active==true` → 要求 `location.kind=="folder"`、`path` 非空 → `output` 取 `path`。**不要**用「选中项」或鼠标下条目当目标。Arke 官方 API 没有窗格屏幕矩形或光标命中查询（主窗口为 GPUI 单 HWND 自绘，本机实测子窗口数为 0），**无法判断鼠标落在左/右哪一栏，只认当前活动窗格**：拖到 Arke 窗口任意位置（含非活动窗格）都以当前活动窗格目录为目标，与落点位置无关；这是有意降级，不推断左右/分隔线位置。
- **查询节奏（子进程版）**：`exec` 一次约 90ms，**不能**按覆盖层约 10Hz 的节奏每帧启动。只在目标窗口变化（防抖）、对应 TTL 到期、或**松手时强制重查**（绕过缓存）时启动；覆盖层显示用最近一次结果。切换 Arke 标签/窗格后，覆盖层最迟在下一次刷新/TTL 到期或松手时更新（可接受 ~100ms 级延迟；若实测不可接受，再评估 `WM_COPYDATA` 原语，不在本期）。
- **权限**：文档说明 Windows 的 UIPI 禁止非提权程序向提权程序发 `WM_COPYDATA`；子进程方式同样可能因提权/权限不一致失败，按 `Warning` 回退解压设置窗即可，不为本任务自动提权。
- **已知限制：只认活动窗格，不判鼠标落栏**：Arke Integration API（v1）只给出窗口/标签/窗格的 `active` 标记与 `location`，**没有窗格屏幕矩形、分隔线位置或光标命中查询**；本机实测 Arke 主窗口为 GPUI 单 HWND 自绘（枚举子窗口数 0），无法复用 Directory Opus 的「子窗口矩形命中」。按用户 2026-12-29 决策：**只取活动窗格**，拖到 Arke 窗口任意位置（包括非活动窗格）都以活动窗格目录为目标，不猜左右/分隔线。该限制登记为 `docs/KNOWN_ISSUES.md` 的 KI-032；若上游未来在 v1 增量字段中提供窗格几何或光标命中，再评估按落点判栏。
- **解析/判定归通用能力**：JSON 解析、`active`/`folder` 筛选、十六进制数值比较是实现给 `json.select`/比较步骤的纯函数，用官方文档样例和自造样例单测；配置不含代码。

### Total Commander：窗口消息（B 期；仅文档核实，未本机实测）

- 本机未安装 TC，以下来自社区 Wiki 的 [WM_USER](https://www.ghisler.ch/wiki/index.php?title=WM_USER) 与 [读取活动路径示例](https://www.ghisler.ch/wiki/index.php?title=AutoHotkey:_Paste_TC%27s_active_path_anywhere)，**实施前必须在真机 TC 上验证**（最新 11.58，页面显示 2026-12-28 发布，安装包已确认可下载但未执行安装）。
- 主窗口类名 `TTOTAL_CMD`；TC 9.0（2016-06-08）起支持向主窗发私有消息 `WM_USER+50`（十进制 `1074`）查询：
  - `wParam=1000`：返回活动面板（`1`=左、`2`=右）。
  - `wParam=9/10`：返回左/右路径显示控件的窗口句柄（`lParam=0`，用 `SendMessage` 类调用）；对返回的控件句柄 `WM_GETTEXT` 读出路径文本，再按活动面板取左/右。界面上「当前路径」控件是否随标签页切换自动显示活动标签页当前目录、`WM_GETTEXT` 是否得到未截断的完整路径，是首个实机验证点。
  - `WM_USER+51`（`1075`）+ `wParam=2029`（`cm_CopySrcPathToClip`）可把活动路径复制到剪贴板，但会改写用户剪贴板且依赖消息时序，**不作为首选/默认回退**；只有实机证明路径控件方案不可行且用户明确接受剪贴板副作用时才评估。
- **配置如何表达（只用通用原语）**：`match` = `TTOTAL_CMD`；`sendMessage` 发 `1074`/`wParam=1000` 取活动侧 → `sendMessage` 取左/右控件句柄（`9`/`10`）→ `select` 按活动侧（1→左、2→右）选句柄 → `window.getText`（`WM_GETTEXT`）读路径 → `trim` → `output` 取路径。活动侧为 0/未知、句柄为 0、文本为空或不是目录都经步骤校验/引擎最终校验转为 `Warning`。
- **能力边界**：只能拿「活动面板的当前标签页」的当前目录；TC 的隐藏标签页/另一面板的其他标签没有对应查询消息（通过切换标签去读会造成界面闪动并破坏用户状态，不做）。这已足够作为拖拽落点。
- **失败/降级**：同一套 `Success` / `Warning` 语义。消息返回 0/无效句柄、窗口/控件不存在、`WM_GETTEXT` 为空、不是现有本地文件系统目录（如归档/插件虚拟路径、FTP 等特殊面板）→ `Warning`；仍走解压设置窗。不要把解析窗口标题当主路径（用户可关/改标题，虚拟目录和标签会误判）。
- 社区 Wiki 明说 TC 本身不提供脚本，外部程序靠这些私有消息控制；这不是像 Arke 那样有版本化契约的正式 API，需把对 TC 版本变化的兼容失败收敛到 Warning。

### Directory Opus：DOpusRT `/info ...,paths`（C 期；已真机只读验证 2026-12-29，13.23.3）

- **真机验证环境与记录（2026-12-29）**：本机已安装 Directory Opus **13.23.3**，安装在 `D:\Program Files\GPSoftware\Directory Opus\`（非默认盘符）；运行中的进程为 `dopus.exe`，Lister 顶层窗口类为 `dopus.lister`；helper `dopusrt.exe` 与主程序同目录（后台另有一个 dopusrt 崩溃处理进程，helper 路径必须从命中 `dopus.exe` 的进程目录/安装位置解析，不能写死 `C:\Program Files\...`）。查询入口为 `dopusrt.exe /info <唯一临时XML>,paths`（官方语法 `/info <输出文件>,<命令>[,参数]`；`paths` 无参数，列出所有 Lister 的所有标签路径），隐藏子进程（`UseShellExecute=false`、`CreateNoWindow=true`），等进程退出后再读 XML；每次唯一临时文件、超时上限、`finally` 删除、查询串行化。实测退出码 0，输出为 `UTF-8` XML（`<?xml version="1.0" encoding="UTF-8"?>`）且 `result="1"`；10 次耗时 57–583ms（多数 57–125ms，1 次 583ms）。官方参考：[DOpusRT 参考](https://docs.dopus.com/doku.php?id=reference:dopusrt_reference)、[Retrieving File and Folder Information](https://docs.dopus.com/doku.php?id=reference:dopusrt_reference:retrieving_file_and_folder_information)；XML 属性依据官方论坛 [XML 字段示例](https://resource.dopus.com/t/how-to-get-the-current-destination-path-selected-item-via-dopusrt/44561)（第 4 帖确认字段含义）。
- **实测 XML 属性语义**（单/双窗格、多标签、多 Lister 对照验证）：

| 属性 | 实测含义 |
|---|---|
| `lister` | 该 Lister 的 **HWND 十六进制**（实测 `0x61d2a` = 十进制 400682），按数值比较目标窗口句柄 |
| `active_lister` | 最近活动 Lister 标记（0/1）；非活动 Lister 仍会列出（`active_lister="0"`），**不用于筛选**（拖拽目标可以是非前台 Lister） |
| `active_tab` | 只出现在当前可见/活动的标签上；**值是窗格号：1 = 左/上窗格，2 = 右/下窗格**（不是布尔标记）；用于选目标窗格的当前活动标签 |
| `tab_state` | **1 = 源窗格，2 = 目标窗格**；非活动/隐藏标签没有该属性。它只表示源/目标角色，与“是否活动/可见”无关（`Set SOURCE=right` 后左右值互换为 1/2 对调，已验证），**不用于选目标窗格** |
| `side` | 标签所在文件窗格：1 左/上、2 右/下 |
| `tab` | 标签句柄（`list`/`listsel`/`open` 等命令可用） |
| `display_path` | 可能是本地化显示路径（实测变成 `C:\用户\Admin\...`），**不要用于文件 API 或 `Directory.Exists`** |
| `path` 元素文本 | 真实路径，**优先取它**；XML 正确转义 `&`→`&amp;`，中文/空格正常（实测路径 `C:\Users\Admin\AppData\Local\Temp\opus 验证 & 空格 ...`） |

  - 实测多标签：非活动/隐藏标签无 `active_tab`/`tab_state`；活动源标签为 `active_tab="1" tab_state="1"`，活动目标标签为 `active_tab="2" tab_state="2"`；同一 Lister 的每个窗格当前活动标签带 `active_tab`。原计划按 `tab_state="1"` 筛选只会取到源窗格，拖到右侧窗格会误用左侧目录，必须按 `active_tab` 选目标窗格。
- **目标窗格如何确定（鼠标命中）**：`/info` 只给出每个窗格当前活动标签的路径，不提供光标落在哪一栏；目标窗格由我们自己的窗口几何判定。实测每个 Lister 的直接子窗口 `dopus.filedisplaycontainer` 与文件窗格一一对应、屏幕矩形互不重叠（原 Lister 左栏 `525,321–1063,943`、右栏 `1063,321–1602,943`；新 Lister 左栏 `842,393–1380,1015`、右栏 `1380,393–1919,1015`），内部嵌套 `dopus.filedisplay` / `dopus.tabctrl`；文件夹树是独立子窗口 `dopus folder tree`（原 Lister `167,321–525,967`）。用保存的光标屏幕坐标对这些容器矩形做点命中：双窗格左容器 = 窗格 1、右容器 = 窗格 2；单窗格只有一个容器，取该 Lister 唯一带 `active_tab` 的路径（单窗格/单容器模式本次未实测，按此设计，列入真机手工验收）。**不要用 `WindowFromPoint`**：拖拽时我们自己的全屏覆盖层和其他窗口会遮挡，实测会返回别的窗口；直接枚举目标 Lister 的子窗口矩形比较即可。
- **配置如何表达（只用通用原语）**：`match` = 窗口类 `dopus.lister`（通过祖先链命中，匹配到顶层 Lister 窗口）/ 进程 `dopus.exe`，引擎不硬编码软件名。步骤：从命中 `dopus.exe` 进程目录解析 `dopusrt.exe` → `exec`（隐藏进程 + 临时文件占位符，参数 `/info` 与 `<临时文件>,paths`，设超时）→ `readTextFile` 读 XML（UTF-8）→ 子窗口几何/光标命中步骤（C 期新增通用原语，见「通用原语集」：枚举目标 Lister 的可见 `dopus.filedisplaycontainer` 子窗口矩形，找包含光标坐标的窗格并得出窗格号 1/2；单窗格取唯一活动窗格）→ `xml.select` 筛 `lister` 与目标 Lister HWND 数值相等且 `active_tab` 等于窗格号的 `<path>` → 要求恰好 1 条 → `output` 取元素文本。**不按 `active_lister` 或 `tab_state` 筛选**。
- **能力边界与降级**：只取「目标 Lister 中光标所在文件窗格的活动标签」的目录（不再限定最近活动 Lister 或源窗格）；目标窗格的隐藏标签/另一窗格不用。**非文件窗格区域（工具栏、状态栏、文件夹树、分隔处）不命中任何 `dopus.filedisplaycontainer` → 不判定窗格 → `Warning`（建议口径，待用户确认；确认前按此记录）**。集合（`coll://`，实测返回 `coll://MantisZipVerify` 文本但 `Directory.Exists=false`）、FTP/网络虚拟目录、搜索、压缩包/插件虚拟路径等即使有文本也不当作本地目录（按现有 `Directory.Exists`/路径判定口径）→ `Warning` → 红框 → 松手回退解压设置窗。调用者与 Opus 提权状态不一致时可能查询失败（官方论坛 54131），同样按 `Warning`，不自动提权；本次实测两端均为非提权（elevation 0），提权不一致未实测。`dopusrt` 不在、进程超时/非零退出、临时文件缺失/坏 XML、`result!="1"`、找不到对应 `lister`、光标不在文件窗格、目标窗格无 `active_tab` 或有多个匹配 → `Warning`。不解析窗口标题，不把内部 `.oll` 状态文件当 API。
- **性能边界**：`dopusrt.exe` 子进程 + 临时 XML 实测 57–583ms（典型 57–125ms，偶发 583ms），明显高于窗口内存查询；**不要**按覆盖层约 10Hz 的节奏每帧启动。只在目标窗口/窗格变化或短 TTL 到期时重查，松手时强制重查，覆盖层显示用最近一次结果；进程超时不能卡住 OLE 拖拽/UI 线程。窗格命中是纯矩形计算，可在追踪线程内完成。

---

## 公共接线与一致性

- **统一门面**：`DropTargetDetector.FindRecognizedAncestor` / `TryGetExplorerPath` 的既有类名硬编码只保留 Explorer/桌面/#32770；之后调用新的统一适配器门面（如 `Services/ExternalTargetResolver`，名字实现时定）匹配并执行配置。`OverlayController.ClassifyWindow` 的既有分派也走同一个门面，**禁止**在覆盖层与松手入口各写一份解析/判定，也不把 `ArkeWindow` / `TTOTAL_CMD` / Opus 类名加进 switch。成功路径用于 `OverlayController` 的 `displayPath` 与 `DragDropService` 的 `targetDir`。
- **查询节奏与缓存**：覆盖层追踪线程约 10Hz 调 `ClassifyWindow`；Arke 要启动子进程、Directory Opus 还要写临时 XML（Opus 实测 57–583ms，典型 57–125ms）。引擎按目标窗口 + 适配器做 TTL 缓存（默认 TTL 短、配置可设且封顶；Arke 等子进程查询按实测耗时定，**禁止 10Hz 启动**），覆盖层只读最近一次缓存结果；**松手时强制绕过缓存重查**，避免用过期的标签/面板路径解压。切换 Arke 标签、TC 面板或 Opus 窗格/标签后，覆盖层应在下一个刷新点/不超过对应 TTL 更新。
- **查询不得阻塞追踪线程**：适配器查询（窗口消息、子进程、临时文件）一律在独立后台工作线程/队列执行，追踪线程只读缓存、只做 GDI/内存运算；同一适配器查询单飞串行化，超时不能堆积；用代次/序号丢弃过期结果，**旧请求结果不得覆盖更新的强制重查结果**；松手时等待强制重查完成但受 `timeoutMs` 上限约束，超时/异常 → `Warning`。
- **结果语义**：识别到匹配适配器但取不到合法文件夹时返回 `Warning` 而不是 `None`，保持「识别到但无法取得路径 → 红框 → 松手回退设置窗」的现有可解释行为，不静默丢。网络路径可能暂时不可达：沿用现有 `Directory.Exists` / 路径判定口径（与 Explorer 分支一致）；不要把不可验证的路径当 Success 直接解压失败。若因网络慢误判为 Warning，回退设置窗由用户处理，可接受。
- **不改的范围**：不改变 `OverlayController` 的交互模型（整窗框 + 主从式投放区 + 遮挡避让）；不增加 UAC/提权或放宽系统权限；不弹启动期提示框；不主动启动目标文件管理器，只在目标窗口命中已匹配适配器时才发查询/启动 helper；不加任何设置项与设置页。

---

## 测试与验收

- **引擎单测（无头；窗口/进程/时钟用可注入 fake）**：
  - 配置/加载：三份内嵌配置全部通过严格 schema 校验；合法与非法 JSON、未知 `schemaVersion`/op/字段、参数类型错误、坏配置跳过不影响其它配置、步骤顺序/引用/`when`/`select` 语义、超时/异常一律落到 Warning、临时文件 `finally` 清理、查询串行化与旧结果不覆盖强制重查、执行只用已校验快照。
  - 原语：`exec` 参数数组不走 shell、stdin 写入、隐藏/超时/退出码、工作目录限制、从进程目录定位 helper、`readTextFile` 编码/大小上限；`sendMessage` 参数传递与 timeout、`window.getText`；子窗口几何枚举与光标点命中（类名/屏幕矩形/可见性筛选、包含判断、目标无子窗口/坐标在容器外/单容器）；JSON 列表按字段等值/布尔过滤、XML XPath/属性筛选、十六进制规范化/数值比较、`trim`/映射/条件。
  - **不写**用户适配器授权/能力检查/设置区相关测试（本期无此功能）。
- **三份内置配置的契约测试（加载真实配置文件 + fake 传输/输出）**：
  - Arke：官方样例（活动 tab 的 active pane 为 `folder`）；多个窗口时按目标 `hwnd` 命中而非取第一条；`tabs`/`panes` 中非 active 项被忽略、`beside:true` 的非 active 标签不选中；**双栏下活动 tab 含两个 panes 时只取 `active:true` 的路径，不取另一侧；不读取/推断任何窗格几何或鼠标位置**；`remote` / `search` / `archive`（即使带 `path`）/ `home` / `recycle_bin` / `other`、未知 kind、未知字段、缺失 `panes`/`active`、空 path、非 1 版本/坏 JSON/截断回复 → Warning；带盘符/UNC/中文/空格路径的 JSON 转义；`selection:false` 请求字段正确；stdin 构造正确。
  - TC：活动侧 1/2 映射到左/右控件句柄；0/未知侧、无效句柄、空文本、非目录路径映射为 Warning；`WM_GETTEXT` 通过 fake 注入。
  - Directory Opus：多 Lister / 多标签 XML 中按目标 `lister`（HWND 十六进制数值比较）匹配而非取 `active_lister` 或第一条；目标窗格按光标命中 `dopus.filedisplaycontainer` 容器矩形得出（双栏左=1/右=2；单栏取唯一活动标签），只选 `active_tab` 等于窗格号的标签，**不按 `tab_state` 选目标窗格**；忽略隐藏标签与另一窗格；找不到窗格/多个匹配/缺失 → Warning；元素文本优先于 `display_path`（含 `display_path` 本地化 `C:\用户\...` 而文本 `C:\Users\...` 的样例）；`coll://`、FTP、搜索、压缩包虚拟路径、空路径、非目录 → Warning；XML 转义（`&amp;`、盘符、UNC、中文、空格）、坏/截断 XML、`result!="1"`、空输出、`lister` 十六进制大小写 → 正确失败或匹配；光标在工具栏/文件夹树/分隔处 → 无窗格 → Warning。
  - **接线**：用 fake 门面结果验证 `DropTargetDetector` 与 `OverlayController` 对三个适配器与未知窗口的 Success/Warning/None 输出一致；既有 Explorer/桌面/#32770 用例继续全绿；查询不在追踪线程同步执行的结构绊线（或线程测试）。
- **真机手工验收（需用户环境；TC 待安装后实测，Directory Opus 已装 13.23.3）**：
  - Arke（已确认路径可用；**只认活动窗格**）：分别在两个 Arke 窗口、多标签、双窗格（标签在侧边与在顶部两种布局）下把压缩包拖到窗口——**无论停在活动侧还是非活动侧，覆盖层都应显示当前活动窗格目录，松手后解压到该目录**（不按落点左右判定，作为已知限制记录）；切换活动标签/窗格后覆盖层随 TTL/下次刷新更新；切到 Home/搜索/压缩包内部/回收站时只红框、松手进解压设置窗；最终解压到覆盖层显示的目录且无重复/遗漏；Esc/取消不落盘；Arke 以管理员运行、MantisZip 非管理员时降级不崩；记录子进程查询实际耗时与拖拽体感。
  - TC（待安装后实测）：左右面板各多标签，切换活动面板与标签，确认路径显示控件文本与覆盖层/实际解压目录一致；对归档/插件/FTP/虚拟面板、空路径、无活动窗口等降级；关闭 TC 或忙时不得卡住拖拽超过超时。
  - Directory Opus（已装 13.23.3；2026-12-29 已完成只读验证：`dopusrt.exe` 路径/自定义安装位置与耗时、`lister`=HWND、`active_tab`/`tab_state` 语义、双栏窗格子窗口矩形、多标签（含隐藏标签）、多 Lister 与非活动 Lister、`coll://` 虚拟路径、XML 转义/中文/空格、`display_path` 本地化、两端均非提权）：剩余手工验收 单窗格/单容器、FTP/搜索/压缩包内部等虚拟目录、关闭 Lister、查询超时、提权状态不一致、UNC 路径，以及覆盖层显示与实际解压目录一致（含非前台 Lister、左右窗格、悬停切换窗格/标签）、拖拽过程不得因启动 `dopusrt` 卡顿。
  - 三个程序都测浅/深主题、100%/150% DPI（覆盖层只读通知，不改变布局，但需冒烟确认无标题/路径裁切异常）；对 Explorer/桌面回归一次。
- **构建/自检**：实现阶段按规则 12 跑 `-Task build -Target avalonia` 与 `-Task test -Target ui-tests`；若新增 i18n key 跑 `-Task i18n`；文档阶段只跑 `-Task check` 与文本完整性。

---

## 分期、工时与顺序

| 期 | 范围 | 粗估 | 说明 |
|---|---|---|---|
| **A** | 配置模型 + schema 校验 + 内嵌加载/固定顺序匹配；`exec`（含 stdin）/临时文件/`readTextFile`/JSON 解析原语；统一门面、TTL 缓存与松手强制重查、后台查询队列、两入口接线；Arke 配置；单测/回归/真机验收；schema 文档 + 示例 | **14–20h** | 独立可交付：拖入 Arke 窗口直接解压可用。 |
| **B** | `sendMessage` + `window.getText` 原语；TC 配置；契约测试 + 真机验收（需安装 TC） | **4–7h** | 前置：真机确认路径控件方案（`WM_GETTEXT` 不被截断、随活动标签刷新）。 |
| **C** | 通用子窗口几何/光标命中原语（类名/屏幕矩形/可见性 + 光标点命中）；`xml.select`/属性筛选原语；helper 定位（`dopusrt.exe`）；Opus 配置（目标 Lister + 光标所在窗格的 `active_tab`）；契约测试 + 真机验收（已装 13.23.3） | **8–14h** | 前置已完成（2026-12-29 真机只读验证）：窗口类/进程、`lister`=HWND、`active_tab`/`tab_state` 语义、窗格子窗口矩形与耗时；剩余真机验收见「测试与验收」。 |

- **合计 26–41h**（A 14–20h / B 4–7h / C 8–14h；C 期因真机验证发现需要新增通用子窗口几何/光标命中原语，较原 6–11h 上调 2–3h；原含用户适配器与授权层的 32–48h 方案减少约 6–7h）。
- **顺序与检查点**：A 收尾后发版/单独验收一次（版本号按规则 2 届时确认）；B 先安装真机、验证假设再开工；C 已安装并完成只读验证，开工前复核剩余手工验收项；发现消息/字段不可行时保留已完成项，并按规则 21 在 `docs/KNOWN_ISSUES.md` 登记阻塞类型与可判定的复评条件；需要当前原语表达不了的交互时另议**通用**原语（或将来脚本逃生口），不退回软件专用代码。

---

## 未来扩展（不在本期）：用户适配器与授权层

若以后确需「用户不更新程序也能加适配器」，在此引擎之上再加：

- 用户配置目录 `AppSettings.DataDir/adapters/`（路径运行期现取），默认禁用、逐个在最小设置区确认启用；授权记录绑定 `id` + 配置文件 SHA-256 + 能力集合，配置修改/替换/能力变化后失效须重新确认，禁用/删除后立即不匹配。
- 配置 `capabilities` 只是申请，执行器逐 op 强制检查：`windowQuery`（向命中窗口及同进程窗口/查询返回句柄发消息或读文本，不能向任意进程/HWND 发送）、`programRun`（只隐藏运行已批准 helper、参数数组不走 shell、工作目录限制、`readTextFile` 仅读引擎临时文件；无任意文件读写/网络/注册表写入）；纯内存解析不需授权。
- 优先级：原生 → 内置固定顺序 → 已授权用户适配器（`priority` 降序、`id` 升序）；用户适配器不能越过或覆盖内置匹配，`id` 与内置或其它用户冲突一律拒绝加载。
- 最小设置区：列出内置只读与用户配置（状态、声明能力与程序），查看详情/启用/停用/打开目录/重新扫描，启用须确认框明示能力与风险；不做在线下载/市场/热重载/文件监听。

---

## 修订记录

- **2026-12-29（Arke 双栏口径确认）**：按用户确认，Arke 适配器**只认当前活动窗格**（官方 Integration API 无窗格屏幕矩形/光标命中查询；Arke 主窗口为 GPUI 单 HWND 自绘、枚举子窗口数 0，无法复用 Opus 的「子窗口矩形命中」）；拖到非活动窗格同样解压到活动窗格，不猜左右/分隔线。更新 §Arke 配置说明、契约测试、手工验收与已知限制，登记 `docs/KNOWN_ISSUES.md` KI-032，并同步 `docs/PLAN.md`。
- **2026-12-29（Directory Opus 真机验证后修订）**：本机已安装 Directory Opus 13.23.3（`D:\Program Files\GPSoftware\Directory Opus\`），实测 `dopusrt.exe /info <临时XML>,paths`（退出 0、UTF-8 XML、`result="1"`、10 次 57–583ms）；修正属性语义并写入实测证据——`lister` 是 Lister HWND 十六进制（数值匹配）、`active_tab` 仅活动可见标签且值 1/2 为左/右窗格号、`tab_state` 1/2 是源/目标角色与可见无关、`active_lister` 不用于筛选、`display_path` 可能本地化（取 `path` 元素文本）；目标目录改为「目标 Lister（lister HWND）+ 光标所在文件窗格（子窗口 `dopus.filedisplaycontainer` 屏幕矩形命中 → 窗格号 1/2）→ 取 `active_tab` 等于窗格号的路径」，不再按 `tab_state="1"` 选源窗格；新增通用原语需求「窗口几何/光标命中（C 期）」，C 期粗估 6–11h → 8–14h、合计 24–38h → 26–41h；记录 `coll://` 虚拟路径实测、XML 转义/中文/空格、提权两端均非提权未测；非文件窗格区域（工具栏/状态栏/文件夹树/分隔处）建议按「不命中文件窗格 → Warning」写在计划中，**仍待用户确认**。
- **2026-12-29（拆出 + 收敛）**：从 `drag-drop-direct-extract.md` 的「后续任务」拆为独立计划（规则 1）；按用户确认的建议修订——①不做用户适配器，删除 SHA-256 授权记录、能力组与强制检查、设置窗「适配器」区与对应测试，保留配置引擎结构并在文末留「未来扩展」；②Arke 先用 `exec` + stdin 跑 `arke.exe --api -`，只在目标变化/TTL/松手时查，`copyDataRequest`（隐藏接收窗 + STA 消息循环）暂缓；③分 A/B/C 三期交付，TC 与 Opus 先真机验证再承诺；④执行只用启动时校验好的不可变配置快照；⑤适配器查询在独立后台线程单飞执行，不阻塞约 10Hz 的覆盖层追踪线程，代次丢弃过期结果；⑥附配置 schema 文档与示例；⑦粗估从 32–48h 调整为 24–38h。
