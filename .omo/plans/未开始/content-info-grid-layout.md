# 内容视图信息区多列化（槽位网格 + 逐槽位开关）

> **状态**: 📋 待实施 | **创建日期**: 2026-12-07 | **优先级**: P2（呈现层基础设施，为后续所有「条目信息」类字段打底）
> **预估工时**: 约 9–12h（Core 0h + UI 7.5h + 测试 2.5h + 手动验收与文档 1h）
> **分支**: 产品代码落 `alpha`；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **关联计划**: [archive-encryption-method-column.md](archive-encryption-method-column.md)（#90 的「卡片两行」在本计划之后变成「两个新槽位」）、[card-metadata-head-window.md](card-metadata-head-window.md)（格式元数据 2–3 行同为本网格的消费者）、[format-aware-column-visibility.md](format-aware-column-visibility.md)（按格式隐藏列/槽位）
> **前置**: 无（可独立实施；建议先于 #90 落地）
> **决策来源**: 2026-12-07 与用户讨论（见 §十 决策记录）

---

## TL;DR

内容视图（Content）右侧信息区现在是「名称 + 纵向四行标签:值」，实测单行占 **155px**，而缩略图只有 128px —— **行高由文字驱动，不是图片**。再加两行（#90 的加密方式 / 压缩方法）就变 **215px（+39%）**。

本计划把它换成**槽位网格**：

1. 信息区改「横向 1–3 列自适应、纵向自动换行」的 `UniformGrid`，每个槽位 = 标签 + 值 + 数据条；隐藏的槽位不占位（其余槽位自动回流）。
2. 四行改**六槽位**（本轮先落 4 个，目录预留扩展位），**逐个槽位一个开关**，取代现在的 4 个 `ContentRowShowXxx` bool。
3. 顺带把重复了 4 遍（将来 6 遍）的「标签列 + 双数据条 + 值」XAML 抽成一个 `CardInfoSlot` 控件，`76px` 字面常量只留一处。

**收益**：容量 4 → 6（三列时），行高 155 → **144px（−7%）**，且此后每加一个信息字段都不再长高。

**不做**：平铺（Tile）布局本轮不动（用户 2026-12-07 拍板）；不改详情列；不做「按格式隐藏槽位」（那是 format-aware 计划）；不引入图片像素尺寸 / 音频时长等新字段的数据层（只把位置腾出来）。

---

## 一、背景

### 1.1 问题来源

2026-12-07 用户在讨论 issue #90 时提出：

> 我刚想到一个问题，如果增加信息列，文件列表的"内容视图"就会因为信息列太多而导致每个条目占用空间太高，你看看，然后跟我讨论。

随后拍板：

> 按D推进，我本来就有计划让内容视图显示更多的数据，比如图片的像素尺寸或者音频的时长，所以改成双列甚至是三列是必须要做的。

即：**这不是为了给 #90 的两行找地方，而是内容视图本来就该走多列**，否则以后每加一个字段都得再挤一次。

### 1.2 实测数据（2026-12-07，headless 真实模板物化测量）

| 形态 | 信息块高 | 行高（含 8px×2 padding） | 可放字段 |
|---|:--:|:--:|:--:|
| **现状**：4 行纵向 | 139px（名称 19 + 4×26 + 3×4 spacing） | **155px** | 4 |
| 现状 + #90 两行 | 199px | **215px（+39%）** | 6 |
| **本计划**：2 列 × 2 行 | 75px（19 + 2×26 + 4） | **144px**（缩略图 128 撑高） | 4 |
| **本计划**：3 列 × 2 行 | 75px | **144px** | 6 |
| 本计划：3 列 × 3 行 | 105px（19 + 3×26 + 2×4） | **144px** | 8 |

关键结论：**只要信息块高于 128px，行高就由缩略图决定**。三列三行（8 个槽位）都还在 144px —— 也就是说这个容器能白拿 8 个字段，而现在只有 4 个。

> 测量方法：临时 `[AvaloniaFact]` 用例真实物化 `ArchiveContentView` 的 Content `ItemTemplate`、泵布局后读 `Border.Bounds.Height`；用例用完即删，不进仓库。

### 1.3 为什么是「槽位」而不是「行」

现在的实现是「一行 = 一个字段」，行与字段一一绑定，所以：

- 开关粒度被锁死在「行」（4 个 bool，字段名硬编码在 `AppSettings`）。
- 加字段 = 加一个 60 行的 XAML 块 + 加一个 bool + 加一个 i18n 标题 + 加一个图标 + 改 `CardRowCatalog` / VM / 资源注入 / 测试，**六处**。

改成「槽位」后，加字段 = 在目录表里加一条 + 在模板里加一个实例（或者将来做成数据驱动），开关自动可见、自动持久化。

---

## 二、已确认的产品定义

| # | 定义 | 来源 |
|---|---|---|
| 1 | 内容视图信息区**支持多列**，横向自适应 1 / 2 / 3 列 | 用户 2026-12-07「改成双列甚至是三列是必须要做的」 |
| 2 | **每个槽位一个开关**，取代现有「每行一个 bool」，**直接换**（不做新旧并存） | 用户 2026-12-07「直接换成"每个槽位一个开关"」 |
| 3 | **平铺（Tile）布局本轮不改** —— 卡片宽度只有 128+16，双列塞不下 | 用户 2026-12-07「1，先不改」 |
| 4 | 隐藏的槽位**不占位**：其余槽位自动填满，不留空洞 | 本计划推导（与现有「关行即消失」一致，规则 6） |
| 5 | 槽位固定顺序（不提供拖拽重排）：大小 → 压缩后大小 → 压缩率 → 修改日期 →（预留）加密方式 → 压缩方法 | 沿用现有 `CardRowCatalog.Kinds` 顺序 |
| 6 | 数据条（每槽位背后的彩色横条）**保留**，宽度基准改为「本槽位容器宽度」（不是整行） | 沿用 2026-11-07 溢出修复的结论 |
| 7 | 列数下限按**可用宽度**算，不低于 190px/槽位；低于就降列，不等拥挤 | 本计划推导（值待实机校准，见 §九） |

### 槽位清单（本轮）

| 序 | id（持久化用） | 标题 key（复用） | 图标（复用） | 值属性 | 数据条画刷 |
|:--:|---|---|---|---|---|
| 1 | `size` | `DataGrid_Size` | `IconRuler` | `SizeDisplay` | `ProgressBarSizeBrush` / `…DirBrush` |
| 2 | `compressedSize` | `DataGrid_Compressed` | `IconCompress` | `CompressedSizeDisplay` | `ProgressBarCompressedBrush` / `…DirBrush` |
| 3 | `ratio` | `DataGrid_Ratio` | `IconDataBarVertical` | `RatioDisplay` | `ProgressBarRatioBrush` / `…DirBrush` |
| 4 | `date` | `DataGrid_Modified` | `IconCalendar` | `LastModifiedDisplay` | `ProgressBarDateBrush`（单画刷） |

**不新增任何 i18n key、不新增任何几何图标**（沿用 `CardRowCatalog` 的 Must-NOT-Have 约定）。槽位 5 / 6 由 #90 追加（`encryption` / `compressionMethod`），届时只需目录加两行 + 模板加两个实例 + 两个新标题 key。

---

## 三、现状锚点（2026-12-07，`plans` HEAD `b7d0decf`）

### 3.1 XAML（`src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml`）

| 位置 | 内容 |
|---|---|
| `:31` | `<sys:Double x:Key="ContentRowLabelColumnWidth">76</sys:Double>` —— 假列头单元宽度 |
| `:926` | `ContentRowHeaderBorder`：Content 假列头整条（`Tag="ContentRowHeader"`、`Height=ControlHeightMd`、`ContextMenu Tag="Content"`） |
| `:942` | 假列头左侧垫位 `<Border Width="{DynamicResource ThumbnailTileCellWidth}" />` |
| `:945` `:957` `:968` `:979` `:990` | 五个列头单元：`Tag="Content:Name|Size|CompressedSize|RatioSort|LastModified"`、`Width=ContentRowLabelColumnWidth`、`IsVisible=ThumbnailContentRow*Visible`、`Tapped=CardHeaderUnit_Tapped` |
| `:951` `:964` `:975` `:986` `:997` | 五个排序箭头 `ContentSortArrow*` |
| `:1047` | `<ItemsControl ItemsSource="{Binding CurrentEntries}">`（**无 `x:Name`**，本计划需要加一个以便挂 `SizeChanged`） |
| `:1058` | 单行外壳 `Border MinHeight=ControlHeightXxl Padding=SpacingXsThk` |
| `:1062` | `<Grid ColumnDefinitions="Auto,*" ColumnSpacing="{DynamicResource SpacingSm}">` |
| `:1081` | 右列 `<StackPanel Grid.Column="1" Spacing="{DynamicResource SpacingXxs}" VerticalAlignment="Top">`（**必须 Top**，见 `CardRowContentAlignmentTests`） |
| `:1084` | 名称 `TextBlock`（FontSize 14 / SemiBold / 省略号） |
| `:1097` `:1145` `:1194` `:1229` | 四个元数据 `Grid MinHeight=ControlHeightSm IsVisible=ThumbnailContentRow*Visible`，各含 76px 字面列 + `*` 列 + 双 `Rectangle` 数据条 + 标签 `StackPanel` + 值 `TextBlock` |

> ⚠ `:1100` / `:1148` / `:1196` / `:1232` 四段注释在说同一件事：**`ColumnDefinition.Width` 绝不能绑 `DynamicResource`**（2026-11-07 的 `double → GridLength` 强转崩溃，整进程终止）。抽控件后这段坑位只剩一处。

### 3.2 目录与开关

| 位置 | 内容 |
|---|---|
| `Models/CardRowKind.cs` | `enum CardRowKind { Size, CompressedSize, Ratio, Date }` |
| `Controls/CardRowCatalog.cs` | `Kinds`（四行顺序）/ `TitleKey` / `IconKey` / `ResourceKey(bool isTile, kind)` |
| `Models/AppSettings.cs:404-425` | 8 个 bool：`TileRowShow{Size,CompressedSize,Ratio,Date}`、`ContentRowShow{…}` |
| `Resources/Defaults/settings.json:209-216` | 同 8 项的出厂值（Tile：size/date 开；Content：四项全开） |
| `App.Theming.cs:304` `InjectThumbnailRowResources` | 把 8 个 bool 写成 8 个 `Thumbnail{Tile|Content}Row*Visible` 资源 |
| `App.Theming.cs:300` / `:350` | 注入点（`ApplyThumbnailStyle` 内）与 `RefreshThumbnailRowResources()`（菜单点击路径） |

### 3.3 交互链路

| 位置 | 内容 |
|---|---|
| `Controls/ArchiveContentView.Events.cs:123` | `CardRowHeaderContextMenu_Opening` —— 假列头右键菜单动态构建，`foreach (var kind in CardRowCatalog.Kinds)`，**用 `menu.Tag` 判 Tile/Content（禁止 `PlacementTarget`）** |
| `…Events.cs:167` | `vm.ToggleTileRowCommand.Execute(kind)` / `ToggleContentRowCommand` |
| `…Events.cs:177` `SetCardArrow`；`:188-200` `UpdateCardSortArrows` | 10 行箭头状态机（Tile 5 + Content 5） |
| `Controls/ArchiveContentView.axaml.cs:78-90` | 五个 `*HeaderArrowControl` 访问器（`MainWindow.UpdateSortArrows` 用） |
| `Views/MainWindow.axaml.cs:1040` | `OnCardHeaderSortTapped` —— 三态排序循环（新列升序 → 同列降序 → 清除） |
| `Views/MainWindow.axaml.cs:1361` | `GetSortValue(item, memberPath)` —— 排序取值的 switch |
| `ViewModels/MainWindowViewModel.cs:2342` | `ToggleCardRowCore(bool isTileLayout, CardRowKind kind)` |
| `…:2354` `:2368` | `GetCardRowValue` / `ApplyCardRow`（枚举 ↔ 字段的唯一映射处） |
| `…:2384` `:2387` | `[RelayCommand] ToggleTileRow(CardRowKind)` / `ToggleContentRow(CardRowKind)` |

### 3.4 测试（改动面）

`tests/MantisZip.UI.Avalonia.Tests/` 下：`CardRowCatalogTests`（四行顺序 / TitleKey / IconKey / 8 个 ResourceKey 断言 + 资源键一致性钉子）、`CardRowSettingsTests`（8 个 bool 默认值 / 读写 / 命令翻转净零落盘）、`CardRowHeaderMenuTests`（菜单首项必须是 `Size`、反射直调 Opening handler）、`CardRowContentAlignmentTests`（信息块与缩略图顶边 ≤1px）、`CardRowDataBarLayoutTests`（数据条 100% 不超出所在容器）、`ContentLayoutRenderTests`（真实模板物化渲染 + `.axaml` 源码守卫禁 `GridLength × DynamicResource`）。

### 3.5 环境事实

- Avalonia 12.1.2；`UniformGrid` 在 `Avalonia.Controls.Primitives`，**已在本仓库使用**（`Dialogs/ProgressWindow.axaml:850` 轻量档卡片行），并已确认「跳过 `IsVisible=false` 的子项、不占列位」（`:830-834` 注释，反编译验证过）—— 这正是本计划需要的回流语义。
- 出厂默认布局就是 **Content**（`Resources/Defaults/settings.json` 的 `"FileListLayoutMode": 2`），所以这条路径是默认路径，不是小众路径。
- 本机 `dotnet test` 起不来 testhost（`Win32Exception (5)` @ `ProcessManager.OpenProcess`），要跑 UI 测试用 `dotnet exec tests\MantisZip.UI.Avalonia.Tests\bin\Debug\net10.0\MantisZip.UI.Avalonia.Tests.dll -class "…" -noColor`。

---

## 四、方案

### 4.1 抽出槽位控件 `Controls/CardInfoSlot.axaml(.cs)`

`UserControl`（不是 `TemplatedControl`：要的只是「一组属性 → 一段固定排版」，不需要换模板）。

| StyledProperty | 类型 | 用途 |
|---|---|---|
| `LabelText` | `string` | 标签（调用方传 `LocalizedStrings[…]`） |
| `ValueText` | `string` | 值 |
| `Ratio` | `double` | 数据条比例（0–1） |
| `FileBarBrush` | `IBrush` | 文件态条色 |
| `DirBarBrush` | `IBrush?` | 目录态条色（`null` = 单画刷，如日期槽位） |
| `UseDirBarBrush` | `bool` | 当前是否目录（绑 `UseDirProgressColor`） |
| `ShowBar` | `bool` | 是否画条（绑 `ShowProgressBars`） |

内部结构 = 现在每行那套原样搬进来：`Grid ColumnDefinitions="76,*"`（**76 为字面常量**，保留原有崩溃告警注释）+ 双 `Rectangle`（`IsVisible` 按 `UseDirBarBrush` 与 `DirBarBrush is not null` 切换）+ 标签 `StackPanel`（SecondaryBrush 11px）+ 值 `TextBlock`（PrimaryBrush 11px、省略号）。条宽用 `RatioToWidthConverter(Ratio, 本 Grid 的 Bounds.Width)`。

- 单槽位外观与今天**逐像素一致**（这是回归断言之一）。
- `x:CompileBindings="False"` + `{Binding $parent[local:CardInfoSlot].Xxx}`（DataContext 是条目模型，控件属性在祖先上，见规则 13 对 code-behind 绑定类型的说明）。
- 每个实例在模板里 7 行左右：

```xml
<local:CardInfoSlot LabelText="{Binding $parent[ItemsControl].((vm:MainWindowViewModel)DataContext).LocalizedStrings[DataGrid_Size]}"
                    ValueText="{Binding SizeDisplay}"
                    Ratio="{Binding SizeRatio}"
                    FileBarBrush="{DynamicResource ProgressBarSizeBrush}"
                    DirBarBrush="{DynamicResource ProgressBarSizeDirBrush}"
                    UseDirBarBrush="{Binding UseDirProgressColor}"
                    ShowBar="{Binding $parent[ItemsControl].((vm:MainWindowViewModel)DataContext).ShowProgressBars}" />
```

### 4.2 自适应列数：`UniformGrid` + 一个 int 资源

信息区容器从 `StackPanel(纵向四行)` 换成：

```xml
<UniformGrid Columns="{DynamicResource ContentInfoColumns}"
             RowSpacing="{DynamicResource SpacingXxs}"
             ColumnSpacing="{DynamicResource SpacingXxs}" />
```

- `Visibility` 仍由每个实例上的 `IsVisible="{DynamicResource ThumbnailContentRow*Visible}"` 控制（资源键不变），隐藏即回流。
- 列数由 `ArchiveContentView` 在 **ItemsControl 的 `SizeChanged`** 里算：`columns = clamp(floor((width − 缩略图列 − 内边距 − 间距) / 190), 1, 3)`，结果写入 **view 级 `Resources["ContentInfoColumns"]`**（int）。启动首帧、切布局、拖分隔条、开关预览都会改宽度 → 触发重算，无需额外接线。
- 为什么不用「固定的 2 列」：窄窗（开预览 + 1200px 窗口时信息区只有 ~300px）硬塞两列会把每格压到 150px，值全被省略号吃掉。自适应下限 190px 保证「标签 76 + 值约 100」读得出来。

**风险与退路**：若 `DynamicResource` 写 int 到 `UniformGrid.Columns` 在 headless 里不生效（延迟求值时机不确定），退化为 code-behind 直接 `grid.Columns = n`（view 持一个 `ContentInfoGrid` 的 `x:Name` 引用，N 个条目共享同一个 Columns 值，不是每项各设）。

### 4.3 设置模型：8 个 bool → 2 个槽位列表

```csharp
/// <summary>平铺布局启用的信息槽位（有序 id，见 CardRowCatalog；null = 尚未迁移）。</summary>
public List<string>? TileInfoSlots { get; set; }

/// <summary>内容布局启用的信息槽位（有序 id）。</summary>
public List<string>? ContentInfoSlots { get; set; }
```

- **出厂默认**：`TileInfoSlots = ["size","date"]`（与今天一致）、`ContentInfoSlots = ["size","compressedSize","ratio","date"]`（与今天全开一致）。
- **持久化格式**：`settings.json` 里是 id 字符串数组，顺序无关（读取时按目录顺序规范化），未知 id 丢弃（手改坏了不炸）。
- **一次性迁移**（`AppSettings.ApplyMigrations`）：当列表为 `null` 时，从旧 bool 推导 —— 旧属性保留为 **`bool?` + `[JsonIgnore(WhenWritingNull)]`** 的 `Legacy*` 过渡属性（迁移后置 `null`，下次保存就不再写回），**下一版删除**这四个属性与这段迁移。
  - 为什么不是「读原始 JSON 文本」：`ApplyMigrations` 拿不到原始文本，改签名会把 `.bak` 兜底路径一起牵进来；过渡属性最省事且可双向核对。
  - `settingswiring` 守卫：`Legacy*` 是 `public`，但在 `ApplyMigrations` 里被引用（自身文件命中 ≥2 次即算接上），不会报死开关。
- `Resources/Defaults/settings.json` 同步改成两个数组；旧的 8 个键删除（未知键 STJ 默认忽略，老用户文件不会报错）。

### 4.4 目录与开关链路改造

`CardRowCatalog` 保持「一张表」，只把「顺序」拆成两份视图 + 增加 id 映射：

```csharp
internal static class CardRowCatalog
{
    public static readonly CardRowKind[] TileKinds   = [Size, CompressedSize, Ratio, Date];  // 本轮与 Content 同集
    public static readonly CardRowKind[] ContentKinds = [Size, CompressedSize, Ratio, Date]; // #90 追加两项
    public static string Id(CardRowKind kind);                    // "size" / "compressedSize" / …
    public static CardRowKind? FromId(string id);
    public static string TitleKey(CardRowKind kind);              // 不变
    public static string IconKey(CardRowKind kind);               // 不变
    public static string ResourceKey(bool isTile, CardRowKind kind); // 不变（资源键名不改）
}
```

- `App.Theming.InjectThumbnailRowResources` 改为「按列表注入」：`Resources["ThumbnailContentRowSizeVisible"] = set.Contains("size")` 这样按 `ContentKinds` 循环写 4（将来 6）个资源 + Tile 侧 4 个。**资源键名不变** ⇒ Tile 的 XAML 一行都不用改。
- `MainWindowViewModel.GetCardRowValue / ApplyCardRow` 改为读写 `List<string>`：`value = list.Contains(id)`；`ApplyCardRow` 按 `value` 增删 id 并保持目录顺序。`ToggleCardRowCore` 逻辑不变（取反 → 应用到内存 → `SaveSetting` → `App.RefreshThumbnailRowResources()`）。
- 菜单（`CardRowHeaderContextMenu_Opening`）按 `CardRowCatalog.TileKinds` / `ContentKinds` 取数列出；Tile 菜单仍只列 4 项（本轮与 Content 相同，将来会分叉）。

### 4.5 假列头

- 容器从横向 `StackPanel` 改 `WrapPanel`（窄窗不再被裁掉；#90 加到 6 个单元后需要）。
- 单元顺序、`Tag`、`Tapped`、箭头 `x:Name` 全部不变（排序与箭头状态机零改动）。
- 可选增强（不在验收口径内）：让假列头用同一个 `ContentInfoColumns` 排成与正文同构的网格，从而真正变成「列头」。**本轮不做** —— 会牵动 `Name` 单元的位置语义与 5 个箭头访问器，收益小于风险。

### 4.6 平铺（Tile）侧

- 布局、模板、视觉**完全不动**（仍是一条一行文字的迷你行）。
- 只承接存储形态变化：`TileInfoSlots` 列表 + 迁移 + 注入（资源键不变）。
- 效果：Tile 的 4 个开关从「4 个 bool」变成「同一个列表」，行为与今天一致。

---

## 五、实现清单

| # | 任务 | 涉及文件 | 估时 |
|:--:|---|---|:--:|
| T1 | 抽 `CardInfoSlot` 控件（7 个 StyledProperty + 内部 76 字面列 + 双条），先只给 Content 用，Tile 不动 | `Controls/CardInfoSlot.axaml` / `.axaml.cs`（新） | 2h |
| T2 | Content 信息区改 `UniformGrid`（`RowSpacing/ColumnSpacing` 走紧凑度），4 个槽位换成控件实例 | `Controls/ArchiveContentView.axaml` | 1.5h |
| T3 | ItemsControl 加 `x:Name` + `SizeChanged` 计算列数写入 `Resources["ContentInfoColumns"]`（含首帧与预览开关时机） | `Controls/ArchiveContentView.axaml.cs` | 1h |
| T4 | 设置模型：2 个 `List<string>?` + 4 个 `Legacy*` 过渡属性 + `ApplyMigrations` 迁移；`Resources/Defaults/settings.json` 同步 | `Models/AppSettings.cs`、`Resources/Defaults/settings.json` | 1.5h |
| T5 | 目录与链路：`CardRowCatalog` 双顺序 + `Id/FromId`；`InjectThumbnailRowResources` 按列表注入；VM `GetCardRowValue/ApplyCardRow` 改列表 | `Controls/CardRowCatalog.cs`、`App.Theming.cs`、`ViewModels/MainWindowViewModel.cs` | 1.5h |
| T6 | 假列头容器改 `WrapPanel`；菜单按两套顺序取数 | `Controls/ArchiveContentView.axaml` / `.Events.cs` | 0.5h |
| T7 | 测试：改 5 个既有用例 + 新增 4 类（见 §六） | `tests/MantisZip.UI.Avalonia.Tests/` | 2.5h |
| T8 | 手动验收（真机四档窗口宽度 × 三档缩略图 × 三档紧凑度）+ 文档与进度 | `docs/progress-avalonia-detail.md`、`docs/PLAN.md` | 1h |
| | **合计** | | **≈ 11.5h** |

依赖顺序：T1 → T2 → T3；T4 与 T5 可并行（但 T5 依赖 T4 的属性名）；T6、T7 在 T5 之后。

---

## 六、验收口径

### 自动化

| 用例 | 断言 |
|---|---|
| `CardRowCatalogTests`（改） | `TileKinds` / `ContentKinds` 顺序；`Id` ↔ `FromId` 双射；未知 id 返回 `null`；`ResourceKey` 8 个既有键名**逐字不变** |
| `CardRowSettingsTests`（改） | 默认值 = `["size","date"]` / `["size","compressedSize","ratio","date"]`；`ApplyCardRow` 增删后顺序规范化；未知 id 被丢弃；**迁移用例**：旧 JSON 的 4 个 bool（含全关、部分关）→ 正确列表；迁移后保存不再写回旧键 |
| `CardRowHeaderMenuTests`（改） | Content 菜单项数 = `ContentKinds.Length`；首项仍是 `Size`；Tile 菜单只改 Tile 列表（`menu.Tag` 语义回归钉子保留） |
| `CardInfoSlotTests`（新） | 单槽位渲染：标签/值/条宽比例正确；`DirBarBrush=null` 时只画一条；`ShowBar=false` 时两条都不画 |
| `ContentInfoGridLayoutTests`（新） | ①宽 1200 → `Columns=3`；②宽 700 → `Columns=2`；③宽 420 → `Columns=1`；④关掉两个槽位后行数减少、无空洞；⑤信息区高度 ≤ 160px（4/6/8 槽位三种配置下都成立） |
| `ContentLayoutRenderTests`（保留） | 真实模板物化渲染不抛（`double→GridLength` 钉子）；`.axaml` 源码守卫仍通过（76 只剩控件内一处） |
| `CardRowDataBarLayoutTests`（改） | 条宽 100% 时不超过**槽位容器**宽度（不是整行） |
| `CardRowContentAlignmentTests`（保留） | 信息块与缩略图顶边仍 ≤1px（`VerticalAlignment=Top` 不得被改掉） |

### 手动（真机）

1. 打开含多类型条目的包，Content 布局：默认看到 大小 / 压缩后 / 压缩率 / 修改日期 四项，**2 列或 3 列**（按窗口宽度）。
2. 窗口从最大化拖到 900px → 列数下降、文字不被截断成「…」；再拖回去列数恢复。
3. 打开/关闭预览面板 → 列数跟随，无错位。
4. 假列头右键逐个关槽位：关到只剩 1 个时仍正常渲染；全关时信息区只剩名称（不塌陷、不留空白条）。
5. 关掉「显示数据条」（视图菜单）→ 条消失、文字位置不变。
6. 切换紧凑度三档 → 槽位间距与 `MinHeight` 跟随，行高不跳变。
7. 重开应用 → 槽位开关状态保持（`settings.json` 里是 `ContentInfoSlots` 数组，旧的 `ContentRowShow*` 键已消失）。
8. 老配置（手工把 `ContentRowShowSize=false` 写进 settings.json）→ 启动后 `size` 槽位确实是关的（迁移生效）。

---

## 七、范围外

- **平铺（Tile）布局的多列化**：卡片宽 128+16，没有横向空间（用户 2026-12-07 明确本轮不改）。
- **按格式隐藏槽位**（Tar/GZip 没有「压缩后大小」等）→ `format-aware-column-visibility.md`。
- **槽位拖拽重排 / 自定义顺序**：固定顺序，`List<string>` 的结构留了扩展余地但不做 UI。
- **新的信息字段本身**（加密方式、压缩方法、CRC、像素尺寸、音频时长）→ #90 与 `card-metadata-head-window.md`。本计划只腾位置。
- **详情（DataGrid）列**的任何改动。
- **假列头与正文列对齐**（见 §4.5 的可选增强）。
- 虚拟化：Content 布局至今无 UI 虚拟化（缩略图由 VM 侧限流），本计划不改变这一点。

---

## 八、风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| `UniformGrid` 在 headless 里对 `IsVisible=false` 子项的回流行为不一致 | 布局测试假绿 | 以 `ProgressWindow` 已反编译确认的行为为准，另在 `ContentInfoGridLayoutTests` 用真实模板断言「行数/无空洞」，不依赖内部实现 |
| `DynamicResource` 写 int 到 `UniformGrid.Columns` 首帧不生效 | 首帧出现 1 列然后跳变 | 退路：code-behind 直接设 `Columns`（view 持有 `x:Name` 引用），见 §4.2 |
| `SizeChanged` 在 DataTemplate 内逐项触发 | 大包（万级条目）滚动卡顿 | 只挂 **ItemsControl**（单实例）的 `SizeChanged`，列数是 view 级资源，不在每项里算 |
| 抽控件后单槽位外观漂移 | 用户感知「变丑了」 | 控件内部结构、字号（11px）、画刷、条宽基准逐项照搬；`CardInfoSlotTests` 断言视觉参数，手动验收第 1 条对比截图 |
| 迁移写错（旧 bool 读不出、全部变默认） | 老用户自定义被静默重置 | 迁移用例覆盖「全关 / 部分关 / 全开 / 键不存在」四种；迁移后旧键自动不再写出，可反复验证 |
| `ColumnDefinition.Width` 再次绑 `DynamicResource` | **整进程崩溃**（2026-11-07 事故） | 76 只留在 `CardInfoSlot` 内部一处字面常量；`ContentLayoutRenderTests` 的 `.axaml` 源码守卫保留 |
| `settingswiring` 守卫把 `Legacy*` 判成死开关 | 门禁红 | `Legacy*` 在 `ApplyMigrations` 内被引用（自身文件命中 ≥2 次即算接上）；若守卫口径变化，按规则改守卫需同步 `docs/MAINTENANCE.md` |

---

## 九、待确认（实施前逐条拍板，不阻塞立项）

1. **每槽位最小宽度 190px 是否合适**？决定「多宽开始 2 列 / 3 列」。可实机三档窗口拖一遍再定（也可做成 `190 / 220` 两档常量对比）。
2. **列数上限**：本轮封顶 3 列，还是允许 4 列（超宽屏 + 8 个槽位时）？默认建议 3。
3. **名称是否进网格**：现在名称独占一行（FontSize 14 加粗）。若将来槽位超过 6 个，可以把名称也做成一个跨列槽位，行高再降一档。本轮不动。
4. **槽位顺序**：是否确认「大小 → 压缩后 → 压缩率 → 日期 → 加密方式 → 压缩方法」？（#90 的两个排在最后）
5. **`settings.json` 键名**：`ContentInfoSlots` / `TileInfoSlots` 是否够清楚（备选 `ContentCardSlots` / `TileCardSlots`）。

---

## 十、决策记录

| 日期 | 决策 | 依据 |
|---|---|---|
| 2026-12-07 | 采纳「方案 D：内容视图元数据区改多列网格」 | 实测：四行 155px 由文字驱动；改 2–3 列后 144px（−7%）且容量翻倍。用户在四个方案（A 徽标 / B 并联一行 / C 保持 / D 双列）中选 D |
| 2026-12-07 | 平铺（Tile）本轮不改 | 用户：「1，先不改」。卡片 128+16 宽无横向空间 |
| 2026-12-07 | 开关模型**直接换成**「每个槽位一个开关」，不做新旧并存 | 用户：「2，直接换成"每个槽位一个开关"」 |
| 2026-12-07 | 单独立项，不并入 #90 | #90 是「数据从哪来」（62KB，Core 自解析 + 五列），本计划是「容器怎么排」；并入会让 #90 涨到 23–31h，并让 card-metadata / format-aware 被迫依赖 #90 的卡片那半部分 |
| 2026-12-07 | 抽 `CardInfoSlot` 控件而不是复制 4→6 段 XAML | 现在 4 段重复已带 4 份崩溃告警注释；#90 再加两段会变 6 段。抽出来后 76px 坑位只剩一处 |
| 2026-12-07 | 列数自适应 1–3，不做固定 2 列 | 开预览 + 窄窗时信息区约 300px，固定两列会把值全部省略 |
