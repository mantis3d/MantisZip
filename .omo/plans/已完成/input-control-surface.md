# 输入控件可编辑态与禁用态视觉区分（issue #86）

> **状态**: ✅ 已完成（**2026-12-05 全部落地**：主体视觉修复 + 116 处死代码清理 + 守卫 `inputbg`（含红绿验证）+ 文档回填；真机双主题取证见 `.omo/tmp/i86/`） | **创建**: 2026-11-13 | **优先级**: A 档 | **排期**: **v0.5.10 阶段首项**（2026-12-04 用户指令并入）
> **预估工时**: 8-13h（主体 6-9h；含剔死代码与守卫 8-13h）
> **分支**: 产品代码落 `alpha`（新功能/样式改造，非缺陷复现）。本文件与 `docs/PLAN.md` 的改动按规则 1 直接在 `alpha` 上随计划台账提交（此前写的「在 `plans` 分支完成」已不适用——`plans` 自 2026-11-26 起已并入 alpha 的全部代码，双分支维护文档不再必要）
> **issue**: [mantis3d/MantisZip#86](https://github.com/mantis3d/MantisZip/issues/86)——`可编辑输入框使用区别于禁用态的底色（全应用）`
> **目标**: 全应用的「可输入」控件有一眼可辨的底色与边框，禁用态仍然是灰；深浅主题都成立

---

## TL;DR

issue 说的是「颜色接近」，**实测是像素完全相同**——比 issue 描述的更严重：

| 状态 | 浅色（今天） | 深色（今天） |
|---|---|---|
| TextBox 可编辑 | `#F5F5F5` | `#1E1E1E` |
| TextBox 禁用 | `#F5F5F5` | `#1E1E1E` |
| TextBox 只读 | `#F5F5F5` | `#1E1E1E` |
| TextBox 悬停 | `#F5F5F5` | `#1E1E1E` |
| TextBox 焦点 | `#F5F5F5` | `#1E1E1E` |

五态一色，NumericUpDown 同样如此。用户「把可编辑框当成禁用」不是错觉，是必然。

**根因是两层叠加**（视觉树 + 像素双重证实）：

1. `src/MantisZip.UI.Avalonia/App.axaml:353` 的全局 `Style Selector="ScrollViewer"` 把 `Background` 设成 `ThemeWindowBgBrush`，它**命中了 TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox 模板内部的 `ScrollViewer#PART_ScrollViewer`**，涂在真正画底色的 `Border#PART_BorderElement` 之上；
2. Fluent 的禁用色 `TextControlBackgroundDisabled` 涂在更内层的**无名 `Border`**，同样被那层 ScrollViewer 盖住。

而 `App.axaml:67-70` 那条本想给输入框设底色的样式，设的正好是被盖住的那层 —— 它从上线起**就没生效过**。

**修法**：一条作用域样式让输入控件内部的 ScrollViewer 透明 + 一处主题阶梯压暗 + 一组新主题键。实测这一条同时修好五类输入控件，且 hover/focus 的 Fluent 语义未被破坏。

---

## 1. 决策

### 1.1 2026-11-13 与用户敲定的（已定）

| # | 问题 | 决定 |
|---|------|------|
| 1 | 方案选型 | **方案 1（近白底 + 强边框）**，不用灰填充方案 |
| 2 | 亮色「太白」 | **整梯压暗一档**（对称阶梯 S），不是只把输入框刷白 |
| 3 | `UiTestWindow.axaml` 加示例区 | **要加**，做「输入控件状态矩阵」 |
| 4 | 是否加 AGENTS.md 规则 | 加，落点规则 4；守卫是否同时上，待定（见 §9） |
| 5 | 密码框（`PasswordChar`） | 跟普通输入框同底色，不做特殊处理 |

### 1.2 待用户拍板（见 §9）

分支与守卫是否与文档规则同批上（**版本号归属已于 2026-12-04 解决：并入 v0.5.10，阶段首项**）。

---

## 2. 实测依据（全部本机实跑，非推测）

### 2.1 候选配方的像素结果

采样点 = 控件左边缘 + 0.60 宽、垂直居中（NumericUpDown 采 0.30，采 0.70 会落到 spinner 按钮区）；容器是 `ThemeSurfaceBgBrush` 卡片。

| 控件 | 今天浅 | 提议浅 | 今天深 | 提议深 |
|---|---|---|---|---|
| TextBox 可编辑 | `#F5F5F5` | `#FFFFFF` | `#1E1E1E` | `#2E2E2E` |
| TextBox 禁用 | `#F5F5F5` | `#E0E0E0` | `#1E1E1E` | `#3E3E3E` |
| TextBox 悬停 | `#F5F5F5` | `#EDEDED` | `#1E1E1E` | `#383838` |
| TextBox 焦点 | `#F5F5F5` | `#EDEDED` | `#1E1E1E` | `#2A2A2A` |
| NumericUpDown 可编辑 | `#F5F5F5` | `#FFFFFF` | `#1E1E1E` | `#2E2E2E` |
| ComboBox 可编辑 | `#FFFFFF` | `#FFFFFF` | `#252525` | `#2E2E2E` |
| ComboBox 禁用 | `#CCCCCC` | `#CCCCCC` | `#505050` | `#505050` |
| 悬浮/焦点是否被破坏 | — | **否**（走 Fluent `TextControlBackgroundPointerOver`） | — | 否 |

### 2.2 对比度（WCAG 2.x 公式，已算）

**提议阶梯 S（浅）**：窗 `#EFEFEF` / 头 `#EAEAEA` / 卡 `#F7F7F7` / 输入 `#FFFFFF` / 边框 `#8C8C8C`

| 配对 | 比值 | 判据 |
|---|---|---|
| 卡 vs 窗 | **1.07** | 可辨 |
| 输入 vs 卡 | **1.07** | 可辨（今天 1.00） |
| 输入边框 vs 卡 | **3.14** | ✅ 达 WCAG 1.4.11 的 3:1 |
| 禁用 vs 输入 | **1.32** | 明确「不可输入」 |
| 禁用 vs 卡 | 1.23 | |
| 悬停 vs 输入 | 1.17 | 有反馈 |
| 正文 `#1A1A1A` vs 卡 | 16.25 | ✅ |
| 次要文字 `#666666` vs 卡 | 5.36 | ✅ |

**提议（深）**：窗 `#1E1E1E` / 头 `#2A2A2A` / 卡 `#252525` / 输入 `#2E2E2E` / 边框 `#7A7A7A`
输入 vs 卡 **1.13**、边框 vs 卡 **3.57** ✅、禁用 `#3E3E3E` vs 输入 **1.27**、悬停 `#383838` vs 输入 **1.16**。

> **为什么输入底要从 `#2A2A2A` 提到 `#2E2E2E`**：`#2A2A2A` 与卡片仅 **1.07**，靠边框硬撑；深色现状 `#2E2E2E`（1.13）本来是对的，**深色阶梯可作为浅色的参照基准**，不回退。

### 2.3 边框阈值

卡片底色为 `#FFFFFF` / `#FAFAFA` / `#F7F7F7` 时，达 3:1 的**最小灰都是 `#808080`**；选 `#8C8C8C` 得 3.36 / 3.22 / 3.14。今天用的 `ThemeBorder` `#E0E0E0` vs 白只有 **1.32**，未达标。

### 2.4 关键否定结论（避免重走弯路）

| 尝试 | 结果 |
|---|---|
| 删掉全局 `Style Selector="ScrollViewer"` | ❌ **不可行**：全仓 69 处显式 ScrollViewer 容器里 32 处自设底色，其余 **37 处靠这条全局样式上色**，删了会变透明 |
| 给控件逐个设 `Background` | ❌ 实测 `TextBox Background=Red` 完全不生效（模板不读该属性，走 `TemplateBinding` 到 Fluent 主题键） |
| 用 `:readonly` 伪类自动处理只读框 | ❌ **Avalonia 12 不设置该伪类**（实测 `TextBox(IsReadOnly=true).Classes` 是空数组） |
| 在窗口级/低特异性样式里改输入框底色 | ❌ 被 `App.axaml:67-70` 那条更高特异性样式压住 |
| 仅在 `Application.Resources` 里覆盖 `TextControlBackground*` | ❌ Light 方向被 Fluent 字典遮蔽（`App.axaml:46-51` 的既有注释已记录该现象） |

**唯一有效形态**：构造**与 `App.axaml:67-70` 等价特异性**的选择器（3 个 `:not` 伪类 + `.Template().Name("PART_BorderElement")`），并**定义在其之后**；`Application.Styles` 按定义顺序后者胜、无 CSS specificity。

---

## 3. 设计

### 3.1 主题键（新增 4 个，全部以 `Brush` 结尾，成对进 Light/Dark）

| 键 | 浅 | 深 | 说明 |
|---|---|---|---|
| `ThemeInputBgBrush` | `#FFFFFF` | `#2E2E2E` | 可编辑底色 |
| `ThemeInputBorderBrush` | `#8C8C8C` | `#7A7A7A` | 可编辑边框（**3:1 的主力**） |
| `ThemeInputHoverBgBrush` | `#EDEDED` | `#383838` | 悬停 |
| `ThemeInputDisabledBgBrush` | `#E0E0E0` | `#3E3E3E` | 禁用 |

### 3.2 既有阶梯键的调整（浅色整梯压暗一档）

| 键 | 今天 | 提议 |
|---|---|---|
| `ThemeWindowBg` | `#FFF5F5F5` | **`#FFEFEFEF`** |
| `ThemeHeaderBg` | `#FFF0F0F0` | **`#FFEAEAEA`** |
| `ThemeTabHeaderBg` | `#FFF0F0F0` | **`#FFEAEAEA`**（跟随头部条，否则页签条与头部条脱节） |
| `ThemeSurfaceBg` | `#FFFFFFFF` | **`#FFF7F7F7`** |
| `ThemeListBg` | `#FFFFFFFF` | **`#FFF7F7F7`**（跟随卡片，否则列表与卡片脱节） |
| `ThemeBorder` | `#FFE0E0E0` | 不动 |
| `ThemeComboBoxBg` | `#FFFFFFFF` | **`#FFFFFFFF`** — 统一到输入底色（见 §3.4） |
| `ThemeComboBoxBorder` | `#FFE0E0E0` | **`#FF8C8C8C`** — 统一到输入边框 |

深色侧只改 `ThemeComboBoxBg`→`#FF2E2E2E`、`ThemeComboBoxBorder`→`#FF7A7A7A`，阶梯其余值**不动**（深色现状已达标）。

### 3.3 `App.axaml` 样式（三组，顺序敏感）

```xml
<!-- ① 剥掉全局 ScrollViewer 涂色对输入控件模板的污染。
     这一条同时修好 TextBox / NumericUpDown / AutoCompleteBox / MaskedTextBox /
     PasswordChar 密码框（后四者模板内部都宿主一个 TextBox）。 -->
<Style Selector="TextBox /template/ ScrollViewer">
  <Setter Property="Background" Value="Transparent" />
</Style>

<!-- ② 可编辑态：特异性必须与下方既有的 :not(:pointerover)(:focus-within)(:disabled)
     那条等价，且定义在它之后 —— Application.Styles 后定义者胜。 -->
<Style Selector="TextBox:not(:pointerover):not(:focus-within):not(:disabled) /template/ Border#PART_BorderElement">
  <Setter Property="Background" Value="{DynamicResource ThemeInputBgBrush}" />
  <Setter Property="BorderBrush" Value="{DynamicResource ThemeInputBorderBrush}" />
</Style>
<Style Selector="TextBox:pointerover:not(:focus-within):not(:disabled) /template/ Border#PART_BorderElement">
  <Setter Property="Background" Value="{DynamicResource ThemeInputHoverBgBrush}" />
</Style>
<Style Selector="TextBox:disabled /template/ Border#PART_BorderElement">
  <Setter Property="Background" Value="{DynamicResource ThemeInputDisabledBgBrush}" />
</Style>

<!-- ③ 内联无边框只读框：显式挂类压回透明（见 §3.5） -->
<Style Selector="TextBox.flush /template/ Border#PART_BorderElement">
  <Setter Property="Background" Value="Transparent" />
  <Setter Property="BorderBrush" Value="Transparent" />
</Style>
<Style Selector="TextBox.flush /template/ ScrollViewer">
  <Setter Property="Background" Value="Transparent" />
</Style>
```

**做法**：不新增一组平行样式，而是**重写 `App.axaml:67-70` 那条既有样式**（它从来没生效过，就地改成对的），再补 hover / disabled / flush 三条。这样不产生「同选择器两条定义」的歧义。

### 3.4 ComboBox 统一

ComboBox 模板没有 ScrollViewer，它的底色走 `Style Selector="ComboBox"` → `ThemeComboBoxBgBrush`（本地 `Background` **真生效**）。把 `ThemeComboBoxBg`/`ThemeComboBoxBorder` 对齐到输入底色/边框即完成统一，无需新选择器。`ComboBoxItem` 的底色与选中色一并核对。

### 3.5 `flush` 类（9 处）

修复后下列「内联无边框只读框」会被刷成白块，必须挂 `Classes="flush"`：

| 文件:行 | 控件 | 现状 |
|---|---|---|
| `Views/MainWindow.axaml:365` | TextBox | 只读状态栏，`Background="Transparent"` |
| `Dialogs/ProgressWindow.axaml:1225` | `StatusLineBox` | 只读状态行 |
| `Dialogs/ProgressWindow.axaml:1265` | `ErrorSummaryRedBox` | 只读错误摘要 |
| `Dialogs/ProgressWindow.axaml:1279` | `ErrorSummaryYellowBox` | 只读错误摘要 |
| `Dialogs/IconTestWindow.axaml:114` | TextBox | 只读资源键 |
| `Views/PreviewPanel.axaml:282` | TextBox | 只读正文源码 |
| `Views/PreviewPanel.axaml:783` | TextBox | 只读 HTML 源码 |
| `Controls/PathBreadcrumb.axaml:152` | `EditBox`（AutoCompleteBox） | 可编辑但 `Background="Transparent"` + `BorderThickness="0"`（地址栏编辑态，20px 高） |
| `Controls/ArchiveContentView.axaml:168` | `TreeSearchBox` | 可编辑但显式设了 `ThemeWindowBgBrush` + `ThemeBorderBrush`（今天被 ScrollViewer 盖住所以形同虚设） |

最后两处特殊：`EditBox` 属编辑态真可输入，但必须维持 20px 高度与透明观感（否则整行跳动）；`TreeSearchBox` 的面包屑侧栏语境要的是「融入侧栏」而不是「浮起」。**验收时必须逐处实机看**，不能只看像素值。

### 3.6 不改的

- `ThemeButtonBg` / `ThemeBorder` / 强调色不动。
- `Views/PreviewPanel.axaml:589` `Background="White"`（PPTX 幻灯片画布）**保持纯白** —— 文档纸面语义，不该跟主题走。这是全仓 27 处硬编码白里**唯一**会被压梯伤到的一处。

---

## 4. 影响面（已核，非估算）

| 资源键 | 全仓引用数 | 含义 |
|---|---|---|
| `ThemeSurfaceBgBrush` | **200** | 卡片 / 列表 / 面板底 |
| `ThemeWindowBgBrush` | **104** | 窗口 / 内联容器底 |
| `ThemeHeaderBgBrush` | **23** | 头部条 / 页签条 |

改这三个键 = **全应用一起变**，正是 issue 要的「一处修改全应用生效」。

**显式设过 `Background` 的输入控件共 62 处**：TextBox 37 / ComboBox 17 / NumericUpDown 7 / AutoCompleteBox 1。

- **TextBox 与 NumericUpDown 的 44 处是死代码**（实测本地 `Background` 到不了 `PART_BorderElement`），改了也不影响渲染 → 可以安全删除（建议顺带清理，见 §9 待定项）。
- **ComboBox 的 17 处真生效**，会覆盖新主题色 → 必须逐处核对（`DynamicFormatOptionsPanel.axaml` 6、`MainFilterBar.axaml` 2、`SettingsWindow.axaml` 3、`PreviewPanel.axaml:81`、`CustomFilePickerControl.axaml:430`、`FileFilterEditor.axaml:28/152`、`ProgressWindow.axaml:686` 等）。

---

## 5. 实施步骤

> PLAN.md A 档执行约定第 4 条：**尽量拆子代理并行**，按任务边界分派、每个子代理只碰约定文件，构建与测试由父 agent 统一跑。

| # | 任务 | 文件 | 工时 |
|---|---|---|---|
| 1 | 主题键新增 + 阶梯调整 | `Themes/ThemeLight.axaml`、`Themes/ThemeDark.axaml` | 1h |
| 2 | `App.axaml` 样式重写（§3.3 三组） | `App.axaml` 输入控件样式区 | 1-2h |
| 3 | `flush` 类 9 处挂载 + 逐处实机确认 | §3.5 表内 8 个文件 | 1-2h |
| 4 | ComboBox 17 处显式底色核对 | 见 §4 清单 | 1-2h |
| 5 | `UiTestWindow.axaml` 输入控件状态矩阵 | `Views/UiTestWindow.axaml`（页签 2「选择与输入」末尾，即 `:634` Block D 之前） | 1-2h |
| 6 | 测试与守卫 | 见 §6 | 2-3h |
| 7 | 文档：AGENTS.md 规则 4 新增子条款 + `docs/MAINTENANCE.md` §4 守卫表 | 2 个 md | 1h |

**UiTestWindow 示例区形态**（已与用户对齐）：一块卡片，标题「输入控件状态矩阵」，行 = 状态（可编辑 / 悬停 / 焦点 / 禁用 / 只读-flush），列 = 控件（TextBox / NumericUpDown / ComboBox / AutoCompleteBox）。文案按规则 13 豁免（该窗口自述「开发者诊断工具，文案豁免本地化」，`:1` 头部注释），但仍需按规则 14 写中文注释。

---

## 6. 测试与验证

### 6.1 CI 能跑什么（已实测边界）

| 做法 | 结果 |
|---|---|
| `AvaloniaXamlLoader.Load(new Uri("avares://MantisZip.UI.Avalonia/App.axaml"))` | 返回 `Application`，但 **`Styles.Count = 0`** ⇒ 拿不到产品全局样式 |
| `new App()` + `AvaloniaXamlLoader.Load(instance)` | **`XamlLoadException: No precompiled XAML found for MantisZip.UI.Avalonia.App`** |
| `AvaloniaXamlLoader.Load(new Uri(".../Themes/ThemeLight.axaml"))` | ✅ 返回 `ResourceDictionary`，**138 个键**，`TryGetResource` 可读到 `ThemeSurfaceBg=White`、`TextControlBackgroundDisabled=#ffe0e0e0` |
| 窗口级 `ResourceInclude` + `TryFindResource("ThemeSurfaceBgBrush")` | ✅ 解析到位（`ThemeDark` → `#ff252525`） |

⇒ **像素级断言进不了 CI**（测试工程的 `TestAppBuilder` 用 `AppBuilder.Configure<Application>()`，不加载产品 App）。所以：

1. **主题契约测试**（可进 CI，确定性强）：加载两份主题字典，断言 ① 4 个新键存在且非空 ② 禁用底色 ≠ 可编辑底色 ③ 用 WCAG 公式算出的对比度满足阈值（输入 vs 卡 ≥ 1.05、输入边框 vs 卡 ≥ 3.0、禁用 vs 输入 ≥ 1.2）。
   命名：`tests/MantisZip.UI.Avalonia.Tests/InputControlContrastTests.cs`（避开 CI 的 `--filter "FullyQualifiedName!~SevenZipEngine"` 陷阱）。
2. **静态守卫**（见 §6.2）。
3. **像素核对不进 CI**，走 `pwsh` 探针手跑 + 截图留档（`TestPreview/` 已 gitignore）。

### 6.2 守卫 `inputbg`（规则 4）

两道检查：

- ① **正向**：`App.axaml` 必须含 `TextBox /template/ ScrollViewer` 的 `Background=Transparent`，且含 `TextBox:disabled /template/ Border#PART_BorderElement`（当日后被误删就立刻失败 —— 参照 `formatidentity` ②的「单一入口还在」写法）；
- ② **反向**：`src/` 下 `.axaml` 里 `<TextBox|ComboBox|NumericUpDown|AutoCompleteBox|MaskedTextBox>` 标签上出现 `Background=` / `BorderBrush=`，且文件不在豁免表 → 失败。豁免表每项带原因、**双向核对**（删了/改了都得动表）。

> 存量 62 处 ⇒ 守卫必须先清死代码或先建豁免表，否则一上线就红。

### 6.3 验证命令

```powershell
pwsh -File scripts\verify-repo.ps1 -Task check                      # 版本 + 三语 + 守卫
pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia
pwsh -File scripts\verify-repo.ps1 -Task test  -Target ui-tests
pwsh -File scripts\verify-repo.ps1 -Task guards
```

**人工验收清单**（像素测不出「该不该浮起」）：

1. 压缩设置窗「输出路径」「档案名」：可编辑/悬停/焦点/禁用四态在浅深两主题下都能一眼分辨；
2. 进度窗状态行、错误摘要仍是「隐形文字」而不是白块；
3. 地址栏 Ctrl+L 进编辑态：高度不跳动、无白块；
4. 侧栏目录树搜索框仍融入侧栏；
5. PPTX 预览画布仍是纯白；
6. 主窗口列表/预览面板/设置页在压暗后的阶梯没有出现「两块同色拼在一起」的断层。

---

## 7. 风险

| 风险 | 说明 | 处置 |
|---|---|---|
| **整梯压暗的连带观感** | `ThemeSurfaceBg` 200 处、`ThemeWindowBg` 104 处一起变 | 已核：硬编码白仅 27 处，唯一受影响的是 PPTX 画布（不动）。但「卡片 vs 窗口」1.07 的层次很浅，需实机过一遍所有窗口 |
| **特异性依赖定义顺序** | `Application.Styles` 无 CSS specificity，靠先后 | 新样式**必须**写在既有 `:not...PART_BorderElement` 那条之后；守卫 ① 只查存在性，查不出顺序 → 靠注释 + 计划记录 |
| **`flush` 漏挂** | 修复后白块很显眼，但 CI 测不出 | 9 处已在 §3.5 列表内逐个列出；验收清单第 2/3/4 条专查 |
| **`ScrollViewer` 全局样式不能动** | 37 处容器靠它上色 | §3.3 只加「输入控件模板内部」的作用域样式，**不改** `App.axaml:353` |
| **ComboBox 17 处覆盖新色** | 本地 `Background` 真生效 | §5 步骤 4 逐处核对 |
| **深色回退风险** | 深色今天已达标（1.09/3.57） | 深色阶梯**不动**，只改输入底/悬停/ComboBox |

---

## 8. 明确不做

1. **不为输入控件新增「灰填充 vs 白填充」开关或主题预设** —— 一套阶梯，不做设置项。
2. **不改 `ThemeButtonBg` / `ThemeBorder` / 强调色**。
3. **不动 PPTX 画布的纯白**。
4. **不做「禁用态整块隐藏」（规则 6）的改造** —— 禁用态本就是「存在但不可用」，与规则 6 的「开关控制整块区域」不是同一件事。
5. **不重构 `App.axaml` 的样式组织**（不拆文件、不加样式分层）。

---

## 9. 待用户拍板

| # | 问题 | 选项 |
|---|---|---|
| 1 | ~~**版本号**~~ | ✅ **2026-12-04 已定**：并入 **v0.5.10** 并作为该阶段**首项**，版本号已按 Version bump checklist 六处升到 0.5.10（规则 2 用户明确许可）。~~原选项：(a) 并入当时进行中的 v0.5.7；(b) 单开新阶段号。~~ |
| 2 | **分支** | 建议整批走 `alpha`（本文件按此写）。若认为属于「修错」，可先单独在 `beta` 修 ①（App.axaml 样式 + 主题键），`flush` 与守卫随后进 `alpha` |
| 3 | **守卫是否同批上** | (a) 文档规则 + 守卫 + 剔死代码一次做完（8-13h）；(b) 先只做视觉修复与文档规则，守卫与死代码清理留 B 档（6-9h，但与规则 23「守卫只增有事故的」相符） |
| 4 | **44 处死代码 `Background` 是否顺带删** | 建议删（TextBox 37 + NumericUpDown 7），纯删行、零渲染变化；但会动 20+ 文件，可独立成一个提交 |

---

## 10. 关联

- 规则 4（新 UI 控件必须应用主题样式）、规则 13（文案本地化，UiTestWindow 豁免）、规则 14（AXAML 中文注释）、规则 19（plans 分支只写文档）
- 规则 23（守卫只增有事故的；本次事故 = issue #86）
- `docs/MAINTENANCE.md` §4 九条守卫表需同步加 `inputbg` 一行（若 §9 第 3 项选 (a)）
- 相关既有计划：`docs/PLAN.md` 的 **v0.5.13**「AXAML 编译期绑定」（同为样式/绑定体系清理，但两者无依赖；原写作 v0.5.10 是 2026-11-27 顺延前的旧编号）
