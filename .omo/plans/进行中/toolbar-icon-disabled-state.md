# 工具栏图标禁用态：按钮变灰时图标必须一起变淡

> **状态**: 📋 未开始（代码已随 beta 分支提交，等发版归档）
> **优先级**: P2
> **预估工时**: 1-2h（已完成主体；剩余为回归与图标包对接）
> **来源**: issue #82 第 2 条「工具栏按钮禁用态只有文字变灰，图标仍是纯黑」
> **创建**: 2026-12-03
> **关联**: [icon-theme-infra.md](icon-theme-infra.md)（图标包体系，本计划是它的前置铺垫）

---

## 1. 问题

未打开压缩包时，工具栏 9 个按钮被硬禁用（`IsEnabled="{Binding IsArchiveLoaded}"`）。禁用后：

| 部位 | 禁用时的表现 | 用户感知 |
|---|---|---|
| 按钮文字 | Fluent `ButtonForegroundDisabled` → `ThemeTextSecondary`（#666） | ✅ 变灰了 |
| 按钮底色 | `ToolbarButton` 背景 `ThemeHeaderBgBrush`，**禁用态不变** | ❌ 没变 |
| 按钮图标 | `PathIcon.ToolbarButtonIcon` 钉死 `ThemeTextPrimaryBrush`（#1A1A1A） | ❌ 完全不变 |

视觉主体（22px 图标）纹丝不动，用户以为按钮还能点 —— 这是「点了没反应」类失信缺陷的变体。

## 2. 根因（两层，缺一不可）

### 2.1 缺少禁用态样式

`App.axaml` 全仓**没有任何 `PathIcon` 或 `Button` 的 `:disabled` 样式**（唯一的 `:disabled` 出现在 `TextBox` 选择器上）。`PathIcon.ToolbarButtonIcon` 把前景色钉成 `ThemeTextPrimaryBrush`。

### 2.2 内联 Foreground 压过一切 Style（关键）

全仓 **256 个 `PathIcon` 里有 226 个在元素上内联了 `Foreground`**（多为 `{DynamicResource ThemeTextPrimaryBrush}`，另有少量 `ThemeTextSecondaryBrush` 等）。

Avalonia 的优先级顺序里，**LocalValue（控件本身上设置的值）优先于 Style setter**。所以：

> 「再加一条 `Button:disabled PathIcon { Foreground: 灰色 }`」只能救顶部工具栏那 12 个挂着 `PathIcon.ToolbarButtonIcon` 样式上色的图标，其余一律不响应。

这是本计划最重要的一条约束 —— 它决定了修法不能走「改前景色」。

### 2.3 禁用背景本来就没有专门样式

`ToolbarButton` 的背景是 `ThemeHeaderBgBrush`，Fluent 的 `ButtonBackgroundDisabled` 被这个显式 setter 覆盖掉了。所以用户描述的「灰色背景标记禁用」也不成立。

## 3. 方案：用 Opacity，不用 Foreground

```xml
<Style Selector="Button:disabled PathIcon, ToggleButton:disabled PathIcon">
  <Setter Property="Opacity" Value="0.38" />
</Style>
```

三条理由：

1. **不被内联 Foreground 覆盖** —— `Opacity` 没有内联值，Style setter 生效；226 处内联 Foreground 一行都不用改。
2. **对图标包体系前向兼容** —— `icon-theme-infra.md` DoD #5 要求 A 套零视觉差异、`GeometryDrawing` 无 Brush 跟随 Foreground。一旦换成彩色描线图标，图标自带语义色，**统一前景色覆盖会把它涂平**，而 Opacity 对任何配色都成立。
3. **一处修改，全应用生效** —— 挂 `Button` / `ToggleButton` 两个选择器覆盖全部承载者。

### 3.1 `ToggleButton` 必须单独写

`ToggleButton` 不是 `Button` 的子类（都继承自 `ButtonBase`），选择器不会自动覆盖。`App.axaml` 里 `Button.ToolbarButton, ToggleButton.ToolbarButton` 分开写就是这个原因。

### 3.2 ⚠ 定义顺序陷阱

必须写在 `ToggleButton:checked PathIcon { Foreground: White }` **之后**。Avalonia 无 CSS specificity，同名属性按定义顺序后者覆盖前者 —— 写在前面的话，「禁用 + 选中」的 ToggleButton（例如压缩包关闭时仍处于选中的筛选开关）图标会被后面的 White 盖回来。

这条有源码级测试钉住：`ToolbarIconDisabledAppearanceTests.AppAxaml_DisabledIconStyle_IsDeclaredAfterCheckedStateStyle`。

### 3.3 文字也要同步降一档

```xml
<Style Selector="Button:disabled TextBlock.ToolbarButtonLabel, ToggleButton:disabled TextBlock.ToolbarButtonLabel">
  <Setter Property="Opacity" Value="0.38" />
</Style>
```

Fluent 的 `ButtonForegroundDisabled` 是 `ThemeTextSecondary`（#666，对比度约 4.6:1），已是可见的灰；但如果不加这条，同一排里「图标淡了、文字只是稍微变灰」看起来像两种禁用语言。统一 0.38 后两者视觉权重一致。

### 3.4 为什么是 0.38

浅色主题：`#1A1A1A` @38% on `#F0F0F0` → 约 `#A0A0A0`，恰好等于既有的 `ThemeTextDisabled`，与表单控件禁用色一致。深色主题：`#E0E0E0` @38% on `#2A2A2A` → 约 `#6E6E6E`，等于深色的 `ThemeTextDisabled`。**两档都自然对齐既有语义色**，不是拍脑袋的数字。

## 4. 未覆盖的边界（已知留白）

| 情况 | 现状 | 说明 |
|---|---|---|
| 非工具栏区域的图标（菜单项、对话框按钮） | 只有按钮文字走 Fluent 禁用色，图标不淡 | 菜单项的禁用由 `MenuItem` 模板处理（图标与文字在同一容器内），不在此样式作用域；对话框按钮的图标也是内联 Foreground，一并降透明度会与 `TextBlock` 图标混排不一致 —— 留到图标包体系统一处理 |
| `TextBlock.ToolbarButtonIcon`（emoji 图标） | 已一并降透明度 | 选择器 `TextBlock.ToolbarButtonIcon` 未按 case 覆盖，若有 emoji 图标按钮禁用后会一起变淡 |
| 图标包的主流色渲染 | 未验证 | 等 `icon-theme-infra.md` 落地后回归 |

## 5. 测试

`tests/MantisZip.UI.Avalonia.Tests/ToolbarIconDisabledAppearanceTests.cs`（3 例）：

| 用例 | 断言 |
|---|---|
| `AppAxaml_DisabledIconStyle_IsDeclaredAfterCheckedStateStyle` | 源码级：禁用态样式声明在 `ToggleButton:checked PathIcon` 之后，且用 `Opacity` 不是 `Foreground` |
| `DisabledToolbarButton_IconIsVisiblyDimmer_ThanEnabled` | 运行期：禁用图标 `Opacity < 1`，渲染后最暗像素亮度 ≥ 110（正常态 ≤ 80），两者亮度差 ≥ 50 |
| `DisabledToggleToolbarButton_IconIsVisiblyDimmer_ThanEnabled` | 运行期：`ToggleButton` 同样生效（漏写就会有一半工具栏图标不响应） |

**为什么必须写像素断言**：无头宿主默认不加载 `App.axaml` 的全局样式（规则 25），不把真实样式搬进来，测试一率绿。测试把 `App.axaml` 的样式从新建的 `App` 上摘下来挂到自己的 `Window.Styles`，不污染进程级单例。

## 6. DoD

- [x] `App.axaml` 补 `Button:disabled PathIcon` + `ToggleButton:disabled PathIcon`（Opacity 0.38）
- [x] 补文字同步降透明度
- [x] 源码级顺序守卫
- [x] 像素级回归测试（Button + ToggleButton 两种）
- [x] 全量 ui-tests 通过（1092 通过 / 0 失败）
- [x] `verify-repo.ps1 -Task check` 12 项守卫通过
- [ ] 实机 GUI 验收：未打开压缩包时工具栏图标明显变淡（无头测试不能替代肉眼看）
- [ ] `icon-theme-infra.md` 落地后回归
