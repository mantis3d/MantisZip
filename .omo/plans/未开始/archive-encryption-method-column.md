# 详情列与卡片显示加密方式 / 压缩方法

> **状态**: 📋 待实施 | **创建日期**: 2026-11-27 | **优先级**: P2（用户直报功能建议）
> **预估工时**: 约 14–18h（Core 5.5h + UI 6h + 测试 3h + 手动验收与文档 2h）
> **分支**: 产品代码落 `alpha`；本文件与 `docs/PLAN.md` 的改动在 `plans`（规则 19）
> **issue**: [#90 【功能建议】希望包内元素列能够支持显示加密方式](https://github.com/mantis3d/MantisZip/issues/90)
> **目标**: 在详情列表与两种卡片布局中按**条目**显示加密方式（`ZipCrypto` / `AES-128` / `AES-192` / `AES-256`）与压缩方法（`Deflate` / `LZMA2:384k` …）

---

## TL;DR

issue #90 要求把「这条目到底用的什么加密」显示到包内元素列表上。**加密信息是条目级的，不是包级的**（已实测同包内可并存 AES-256 / ZipCrypto / 未加密三种条目）。

本次方案（用户选「完整」）：

1. `ArchiveItem` 新增 `EncryptionMethod`、`CompressionMethod` 两个**展示串**字段（不引入枚举、不改公共 API 形态）；
2. ZIP 侧复用已有的 `ZipBinaryRewriter.ReadEocd + ReadCentralDirectory` 自解析中央目录（`flags` bit0 + extra `0x9901`），不依赖 SharpCompress（它拿不到 AES 强度）；
3. 7z / RAR 侧用 `SharpSevenZip.ArchiveFileInfo.Method`（零额外开销），RAR 强度按包签名推版本（RAR4→AES-128、RAR5→AES-256）；
4. UI 侧新增两个详情列 + 两个卡片行（Tile / Content 双布局跟随），默认隐藏 / 关，用户自行开启；
5. Tar / GZip / ISO 无加密概念，留空；7z `-mhe=on` 与 RAR 加密文件头仍是既有行为（列不出条目），不在本次范围。

---

## 一、背景与用户诉求

issue #90 原文（作者 bylkuse，2026-11-25T07:53:06Z，无 label、无评论）：

> 【功能建议】希望包内元素列能够支持显示加密方式
>
> zipcrptyo或AES这些，挺重要的

（`zipcrptyo` 为 `zipcrypto` 笔误。）

动机成立：**ZipCrypto 已被破解**（已知明文攻击可分钟级还原），AES-128/192/256 才是强加密。用户拿到外部压缩包时，需要从条目列判断「这个包里的东西是不是用被攻破的老式加密封的」。

与用户讨论（2026-11-26 / 11-27）确认的两条边界：

- 用户问「这个信息是『每压缩包』的还是『每条目』的？」→ 实测回答：**条目级**（见 §四）。
- 我在三档方案（最小 / 推荐 / 完整）中给的建议与用户拍板见 §十一。

现状态：**列表里连「是否加密」都不显示**，加密方式只在压缩时可选择（`ArchiveOptions.ZipEncryptionMethod`）。`ArchiveItem.IsEncrypted` 只用于预览提示、密码询问、结果树图标。

---

## 二、已确认的产品定义

| 项 | 决定 | 说明 |
|---|---|---|
| 粒度 | **条目级** | 同包内不同条目可不同 |
| 位置 | 详情列表新增 2 列 + 卡片布局新增 2 行 | 「完整」方案要求 Tile / Content 双布局跟随 |
| 详情列默认 | **隐藏**（`IsVisible="False"`） | 与 `CompressedSize` 列 2026-11-08 的处理一致，不打扰存量用户；列头右键可开 |
| 卡片行默认 | **关**（`false`） | 避免卡片高度无条件增长 |
| 未加密条目显示 | **空** | 不写「未加密」——空白即「无需警惕」，也避免 i18n 噪音 |
| 加密但方法不可知 | **空** | 宁可空白也不猜 |
| 显示串语言 | **英文技术名**（`AES-256` / `ZipCrypto` / `Deflate`） | 与压缩对话框 `CompressionOptionData` 的既有显示名一致，不新增技术名词 i18n |
| 是否可排序 | **可排序** | 沿用 `GetSortValue` 字符串比较 |
| 是否写入 `RELEASE_NOTES` | 实施后按规则 18 单独确认 | 新功能、非修复 |

---

## 三、现状锚点

以下行号以 `plans` 分支 HEAD `37a0f3ec` 为准；`#90` 涉及的 15 个 `src` 文件在 `plans` 与 `alpha` 上逐字节相同（已 `git diff --numstat` 逐一确认），故行号对 `alpha` 同样成立。

### 3.1 数据模型

- `src/MantisZip.Core/Abstractions/ArchiveEngine.cs:9-23` — `public class ArchiveItem`：`Name` / `FullPath` / `DisplayName` / `Size` / `CompressedSize` / `LastModified` / `IsDirectory` / **`IsEncrypted`(:19)** / `Password` / `Crc32` / `Attributes`。无加密方式、无压缩方法。该类型是普通 class，**全仓无任何序列化 / JSON 使用点**（只以 `IReadOnlyList<ArchiveItem>` 传递），加字段无兼容风险。
- `src/MantisZip.Core/Abstractions/ArchiveEngine.cs` — `ArchiveFormat` 枚举 = `{ Zip, SevenZip, Tar, GZip, Rar, Iso }`；`ArchiveOptions.ZipEncryptionMethod`(:206)、`ZipCompressionMethod`(:200)、`SevenZipCompressionMethod`(:166)。
- `src/MantisZip.Core/Services/ArchiveEntryLister.cs:100`、`:128` — 合成隐式目录时 `new ArchiveItem{ Name, FullPath, Size = 0, IsDirectory = true }`，新字段默认 `null` 即可，无需改。

### 3.2 ZIP 数据源

- `src/MantisZip.Core/Engines/ZipEngine.cs:37-90` `ListEntriesAsync`：`:63` `IsEncrypted = entry.IsEncrypted`；`:72-83` 若任一条目加密则调 `VerifyZipEncryptionFlags(archivePath)`，返回 `false` 时**整体覆盖**为 `false`（防 SharpCompress 假阳性）。
- `src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs:2045-2062` `internal static bool VerifyZipEncryptionFlags(string archivePath)` — 用 `ZipBinaryRewriter.ReadEocd` + `ReadCentralDirectory`，`entries.Any(e => (e.Flags & 0x0001) != 0)`；异常时返回 `true` 保守信任。**全仓仅 `ZipEngine.cs:74` 一处调用**。
- `src/MantisZip.Core/Utils/ZipBinaryRewriter.cs`（`internal static partial class`，1361 行）：
  - `:23-43` `internal readonly record struct CdEntry(string FileName, uint Crc32, long CompressedSize, long UncompressedSize, ushort CompressionMethod, ushort Flags, ushort LastModifiedDate, ushort LastModifiedTime, uint LocalHeaderOffset, byte[] RawExtraField, byte[] RawFileExtra, int LfhFilenameLength, int LfhExtraLength, byte[]? RawFileNameBytes = null)`
  - `:107` `internal static (long cdOffset, int entryCount, byte[]? commentBytes) ReadEocd(Stream)`（含 ZIP64 locator 判定）
  - `:201` `internal static List<CdEntry> ReadCentralDirectory(Stream, long cdOffset, int entryCount, Encoding? fallbackEncoding = null)`
  - ⇒ 判定 AES 强度所需的原料（`Flags` / `CompressionMethod` / `RawExtraField`）**全部现成**，无需新解析骨架。
- `SharpCompress.Common.Zip.ZipEntry` 反射公开成员只有 `CompressionType` / `IsEncrypted` / `CompressedSize` / `Size` / 时间 / `Crc` / `Key` 等，**没有 AES 强度、没有 WinzipAes 数据**（`WinzipAesKeySize` 类型存在但拿不到实例）。⇒ ZIP 的 AES 档位只能自解析 CDFH extra `0x9901`。

### 3.3 7z / RAR 数据源

- `src/MantisZip.Core/Engines/SevenZipEngine.cs:1439-1507` `ListEntriesAsync`：`:1459` `EnsureLibraryPath()`；`:1468-1471` 按卷基名判 `ArchiveEngineFactory.GetFormatByExtension`；`:1473` `extractor.ArchiveFileData`；`:1485` `bool isEncrypted = isDir ? false : (entry.Encrypted && format != ArchiveFormat.Iso);`；`:1487-1497` 构造 `ArchiveItem`（`:1492` `CompressedSize = 0`，注释「SharpSevenZip 不提供逐项压缩后大小」）。**当前完全没有读 `entry.Method`** —— 这是零成本的现成数据源。
- `SharpSevenZip.ArchiveFileInfo.Method` 类型为 `string`，实测取值见 §四。
- `src/MantisZip.Core/Utils/RarHeaderValidator.cs`：`public static class RarHeaderValidator`(:47)、`Rar5Signature`(:50) = `52 61 72 21 1A 07 01 00`、`Rar4Signature`(:53) = `52 61 72 21 1A 07 00`、`public static RarStructureStatus Validate(string archivePath)`(:102)。**签名常量是 private/未公开**，需新增一个 `internal static bool IsRar5(string archivePath)` 探测（或把常量改 internal）。

### 3.4 UI 模型与列

- `src/MantisZip.UI.Avalonia/Models/ArchiveItemModel.cs`：`_isEncrypted`(:41)、`_compressedSizeAvailable = true`(:49，含 `[NotifyPropertyChangedFor(nameof(CompressedSizeDisplay))]`，是「某格式是否提供该数据」的既有先例)、`CompressedSizeDisplay => CompressedSizeAvailable ? FormatSize(CompressedSize) : ""`(:167)、`FromCore(ArchiveItem)`(:219-232，映射 `IsEncrypted`(:230))、`ToCoreItem()`(:237-249)。
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml:436-622` — 现有 7 列：Checkbox(:436, Tag="Checkbox", 30) / Icon(:444, Tag="Icon", 22) / Name(:452, `SortMemberPath="Name"`, 374, `DataGridTextColumn`) / Size(:467, 116) / CompressedSize(:516, 113, **`:520` `IsVisible="False"` 默认隐藏**) / RatioSort(:561, 73) / LastModified(:592, 149)。
  - 列头统一结构：`<StackPanel Orientation="Horizontal" Spacing="3">` + `<PathIcon Data="{StaticResource IconXxx}" Width="13" Height="13" Foreground="{DynamicResource ThemeTextPrimaryBrush}"/>` + `<TextBlock Text="{Binding LocalizedStrings[DataGrid_Xxx]}" />` + `<TextBlock x:Name="XxxHeaderArrow" Width="12" FontSize="10" VerticalAlignment="Center" Text="" />`
  - 数据格（Size/CompressedSize/Ratio/LastModified）：`<Grid>` + 双 Rectangle 数据条 + `<TextBlock Text="{Binding XxxDisplay}" VerticalAlignment="Center" Margin="4,0" />`
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.axaml.cs:75-90` — 排序箭头访问器：`NameHeaderArrowControl`(:78) / `SizeHeaderArrowControl`(:81) / `CompressedSizeHeaderArrowControl`(:84) / `RatioHeaderArrowControl`(:87) / `LastModifiedArrowControl`(:90)。新列箭头需在此加属性。
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.Events.cs:24` `ColumnHeaderContextMenu_Opening` — 遍历 `FileListGrid.Columns` 动态建菜单（`Tag=column`，Click 切 `column.IsVisible`）⇒ **新增列自动出现在「显示/隐藏列」菜单，无需改菜单代码**。⚠ `DataGridColumn` 不在视觉树上、不继承 `DataContext`，列上 `IsVisible` 绑定会静默失败，必须命令式。

### 3.5 UI 排序

- `src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs`：`GetColumnId`(:893-898，`SortMemberPath` 优先、否则 `Tag`)、`CaptureColumnStates`(:905-936)、`ApplyCurrentSort`(:1313-1336)、`UpdateSortArrows`(:1341-1353，五行 `SetSortArrow` + 末尾 `_archiveContent?.UpdateCardSortArrows(path, desc)`)、`GetSortValue(ArchiveItemModel, string)`(:1361-1372) switch：`"Name" or "NameDisplay"` / `"Size"` / `"CompressedSize"` / `"LastModified"` / `"RatioSort" or "CompressionRatio"` / `_ => item.NameDisplay`。
- ⚠ **新增可排序列必须同时改 `GetSortValue` 与 `UpdateSortArrows`**，否则点列头排序静默退化回 `NameDisplay`。

### 3.6 UI 卡片行机制

- `src/MantisZip.UI.Avalonia/Models/CardRowKind.cs` — `public enum CardRowKind { Size, CompressedSize, Ratio, Date }`
- `src/MantisZip.UI.Avalonia/Controls/CardRowCatalog.cs`（52 行）— `Kinds`(:15) 四行数组、`TitleKey`(:18-25)、`IconKey`(:28-35)、`ResourceKey(bool isTile, CardRowKind)`(:39-51)。类注释(:8-10)明确「**Must-NOT-Have：不新增 i18n key、不新增几何图标资源**」——本计划要打破该约束，**必须同时更新该注释并说明理由**。
- `src/MantisZip.UI.Avalonia/Models/AppSettings.cs:336-357` — 八个 bool：`TileRowShowSize=true`(:336) / `CompressedSize=false`(:339) / `Ratio=false`(:342) / `Date=true`(:345) / `ContentRowShowSize=true`(:348) / `CompressedSize=true`(:351) / `Ratio=true`(:354) / `Date=true`(:357)；`src/MantisZip.UI.Avalonia/Resources/Defaults/settings.json:192-199` 同八项。
- `src/MantisZip.UI.Avalonia/App.Theming.cs` — `InjectThumbnailRowResources(AppSettings)`(:304-314) 写 8 个 `Resources["ThumbnailRowXxxVisible"]` / `["ThumbnailContentRowXxxVisible"]`；调用点 `:300`（`ApplyThumbnailStyle` 内）与 `:350-357` `internal static void RefreshThumbnailRowResources()`。
- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs` — `ToggleCardRowCore(bool, CardRowKind)`(:2342-2351，双写 + 落盘 + `App.RefreshThumbnailRowResources()`)、`internal static bool GetCardRowValue(AppSettings, bool, CardRowKind)`(:2354)、`internal static void ApplyCardRow(...)`(:2368)、`[RelayCommand] ToggleTileRow`(:2384) / `ToggleContentRow`(:2387)。
- XAML 卡片锚点（`ArchiveContentView.axaml`）：
  - Tile 假列头 `:639-715`（`Border x:Name="TileRowHeaderBorder" Tag="TileRowHeader"` Height=ControlHeightMd + `<ContextMenu Opening="CardRowHeaderContextMenu_Opening" Tag="Tile"/>`；名称单元 `Tag="Tile:Name"`；四个信息单元 `Tag="Tile:Size"|"Tile:CompressedSize"|"Tile:RatioSort"|"Tile:LastModified"`，`Width="{DynamicResource ThumbnailTileCellWidth}"`，`IsVisible="{DynamicResource ThumbnailRowXxxVisible}"`，箭头 `TileSortArrow*`）
  - Tile 迷你行 `:794-901`（四段 `<Grid MinHeight="{DynamicResource ControlHeightSm}" IsVisible="{DynamicResource ThumbnailRowXxxVisible}">`，每段双 Rectangle 数据条 + `<TextBlock Text="{Binding XxxDisplay}" FontSize="11" Margin="4,0" />`；条宽基准 `RelativeSource={RelativeSource AncestorType=Grid}`，2026-11-07 卡片溢出回归的钉子）
  - Content 假列头 `:926-1001`（`Tag="ContentRowHeader"` + ContextMenu `Tag="Content"`；左垫位 `<Border Width="{DynamicResource ThumbnailTileCellWidth}" />`；单元 `Tag="Content:Name|Size|CompressedSize|RatioSort|LastModified"`，`Width="{DynamicResource ContentRowLabelColumnWidth}"`，箭头 `ContentSortArrow*`）
  - Content 元数据行 `:1090-1259`（五段，每段 `<Grid MinHeight="{DynamicResource ControlHeightSm}" IsVisible="{DynamicResource ThumbnailContentRowXxxVisible}">` + `<ColumnDefinition Width="76" />` + `<ColumnDefinition Width="*" />`）
  - ⚠ **`<ColumnDefinition Width="76" />` 必须是字面常量**：绑 `DynamicResource` 会在挂树重求值时 `double → GridLength` 强转抛 `InvalidCastException` 导致整进程终止（2026-11-07 崩溃回归，注释在 `:1101`/`:1149`/`:1197`/`:1233` 四处重复）。改动必须与 `ContentRowLabelColumnWidth`(:31) 同步。
- `src/MantisZip.UI.Avalonia/Controls/ArchiveContentView.Events.cs` — `CardRowHeaderContextMenu_Opening`(:123-174，遍历 `CardRowCatalog.Kinds`，`Tag=kind`，Click → `vm.ToggleTileRowCommand/ToggleContentRowCommand.Execute(kind)`；**用 `menu.Tag` 判 Tile/Content，禁用 `PlacementTarget`**，2026-11-07 回归)、`SetCardArrow`(:177-181)、`UpdateCardSortArrows(string?, bool)`(:188-200，**10 行** `SetCardArrow`，Tile 5 + Content 5)、`CardHeaderUnit_Tapped`(:109，从 `Tag` "Tile:Size" 切出排序路径)、`GetColumnHeaderText`(:202-215)。

### 3.7 i18n 与图标

- `src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs:249` `UpdateLocalizedStrings()`，keys 数组起 `:260`，`:279` 一行含 `"DataGrid_Name", "DataGrid_Size", "DataGrid_Compressed", "DataGrid_Modified", "DataGrid_Ratio"` ⇒ **新列 key 必须加进该数组**（漏登记 = 列头空白且构建不报错，规则 13）。
- 已存在可参考文案：`DataGrid_Name`(:610) / `DataGrid_Size`(:612) / `DataGrid_Compressed`(:608) / `DataGrid_Ratio`(:611) / `DataGrid_Modified`(:609) / `Compress_EncryptionMethod`(:511 "加密方式") / `FormatOptions_*_Method`(:692/:703 "压缩方法:")。**无** `DataGrid_Encryption*` / `DataGrid_CompressionMethod*`。
- i18n 基线：`pwsh -File scripts\verify-repo.ps1 -Task i18n` → `✅ 三语一致：1553 个 key`。新增 2 个 key 后应为 1555。
- `src/MantisZip.UI.Avalonia/Services/CompressionOptionData.cs` — `ZipCompressionMethods`(:37-45) = `deflate/Deflate`、`deflate64/Deflate64`、`bzip2/BZip2`、`lzma/LZMA`、`ppmd/PPMd`、`store/Store`；`ZipEncryptionMethods`(:47-55) = `aes256/AES-256`、`aes192/AES-192`、`aes128/AES-128`、`zipcrypto/ZipCrypto`。**显示串直接复用这套英文名，保持一致。**
- 图标（`src/MantisZip.UI.Avalonia/Resources/Icons/AppIcons.axaml`）：**本次复用现有图标，不新增 Geometry**（避免规则 8 的 `IconTestViewModel.LoadAllIcons()` 登记与守卫）：
  - 加密方式 → `IconShieldLock`(:24)
  - 压缩方法 → `IconSettings`（备选 `IconWand`，见 §十）

### 3.8 测试与 CI

- `tests/MantisZip.UI.Avalonia.Tests/MantisZip.UI.Avalonia.Tests.csproj` — `net10.0`、xunit.v3 3.2.2、`Avalonia.Headless.XUnit` **12.1.2**（须与 UI 的 Avalonia 主版本一致，否则构造 Window 抛 `TypeLoadException`）、ProjectReference 同时引 Core + UI。
- `tests/MantisZip.Tests/MantisZip.Tests.csproj` — `net10.0-windows10.0.17763.0`、xunit **2.9.2**、引 Core + UI。
- `src/MantisZip.Core/MantisZip.Core.csproj:10-21` — **IVT 三个**：`MantisZip.UI.Avalonia` / `MantisZip.Tests` / `MantisZip.UI.Avalonia.Tests` ⇒ UI 测试可直接断言 Core 的 `internal` 解析器。
- 必改的既有测试：`CardRowCatalogTests.cs`（精确断言四行顺序 / `TitleKey` / `IconKey` / 8 个 `ResourceKey`，另有 `ResourceKeys_MatchAppThemingInjectedKeys` 一致性钉子）、`CardRowSettingsTests.cs`、`CardRowHeaderMenuTests.cs`（菜单首项必须是 `CardRowKind.Size`）、`CardRowContentAlignmentTests.cs`、`CardRowDataBarLayoutTests.cs`、`LocalizedStringsWiringTests.cs`。
- `docs/KNOWN_ISSUES.md` — **KI-002**（Core 测试本地跑不了 + `-Task test -Target tests` 假绿）、**KI-005**（29 条 7z 用例被 CI `--filter "FullyQualifiedName!~SevenZipEngine"` 过滤）⇒ **7z / RAR 的识别逻辑自动化验证进不了 CI，必须列为手动验收项**。
- 语料：`tests/corpus/corrupt-archives/enc-01-zip-aes.zip`（AES-256 + Deflate）、`enc-03-7z-encrypted.7z`、`enc-05-rar-encrypted.rar`（RAR4）、`tests/corpus/rar5/valid-rar5.rar`；加密语料统一密码 **`mantis`**。

---

## 四、数据能力矩阵（已实测）

用 `.buildout/probe7z`（独立 harness，SharpSevenZip 2.0.45 + 包内 `x64\7z.dll`）与 `.buildout/probe-zip-enc.py`（自解析 EOCD→CD）对同一批现造包交叉验证：

| 来源 | 加密方式 | 密钥强度依据 | 压缩方法 | 限制 |
|---|---|---|---|---|
| **ZIP**（`ZipEngine`） | ✅ 条目级 | CDFH `flags` bit0 + extra `0x9901` `strength`（1/2/3 → AES-128/192/256） | ✅ CDFH `compressionMethod`；AES 条目取 `0x9901` 的 `realMethod` | 需读一次中央目录 |
| **7z**（`SevenZipEngine`） | ✅ 条目级 | `entry.Encrypted` + `Method` 含 `7zAES` ⇒ 恒 **AES-256** | ✅ `Method` 去掉 ` 7zAES:*` 段（如 `LZMA2:384k`） | `-mhe=on` 时条目列不出来 |
| **RAR**（`SevenZipEngine`） | ⚠️ 条目级，强度按包版本推 | `entry.Encrypted` + 包签名：RAR4→**AES-128**、RAR5→**AES-256** | ⚠️ 仅 `m0`→`Store`；`m1`–`m5` 与 RAR5 的 `v6:m3:128K` 留空 | 加密文件头时条目列不出来 |
| **Tar / GZip / ISO** | — 无加密概念 | — | — 留空 | `IsEncrypted` 恒 `false` |

实测样本（关键，实施时可直接照抄期望值）：

```
enc-01-zip-aes.zip        method=AES-256 Deflate    flags=0x0001 method=99 → strength=3 realMethod=8(Deflate)
aes128.zip（7za -mem=AES128）  method=AES-128 Store     strength=1 realMethod=0
aes192.zip（-mem=AES192）      method=AES-192 Store     strength=2 realMethod=0
aes256.zip（-mem=AES256）      method=AES-256 Store     strength=3 realMethod=0
zipcrypto.zip                 method=ZipCrypto Store   flags=0x0001 method=0（无 0x9901）
mix.zip（同包混合）        one.txt=AES-256 / two.txt=ZipCrypto / three.txt=未加密   ← 条目级铁证
enc-03-7z-encrypted.7z    method=LZMA2:384k 7zAES:19  （19 是 2^19 轮数，**不是**密钥长度）
plain.7z                  method=LZMA2:12            （无 7zAES 段）
enc-05-rar-encrypted.rar  method=m3:19               （RAR4，Method 串**不含**强度）
valid-rar5.rar            method=v6:m0:128K / v6:m3:128K（RAR5，同样不含强度）
```

两个易错点：

1. **`7zAES:19` 的 `19` 是轮数指数（2^19），不是密钥长度**。7z 的 AES 恒为 256 位，显示必须归一成 `AES-256`，不能把原始串直接丢给用户。
2. **RAR 的 `Method` 串既不含密钥长度、也不区分是否加密**（未加密的 `valid-rar4.rar` 也是 `m3:19`）。是否加密只能靠 `entry.Encrypted`，强度只能按包签名推版本。

---

## 五、方案

### 5.1 Core：`ArchiveItem` 新增两个展示串字段

```csharp
// src/MantisZip.Core/Abstractions/ArchiveEngine.cs（ArchiveItem 内）
/// <summary>加密方式展示串（如 "AES-256" / "ZipCrypto"）。未加密或格式不提供时为 null。</summary>
public string? EncryptionMethod { get; set; }

/// <summary>压缩方法展示串（如 "Deflate" / "LZMA2:384k"）。格式不提供时为 null。</summary>
public string? CompressionMethod { get; set; }
```

**设计取舍**：Core 直接产出**归一化后的展示串**，而不是枚举 + UI 映射表。理由：

- 技术名词是跨语言通用的（`AES-256` / `Deflate`），不需要 i18n，与 `CompressionOptionData` 的既有显示名一致；
- 避免 Core 定义一套枚举、UI 再定义一套映射，两处漂移；
- 字段可空天然表达「格式不提供」，UI 直接显示空白，不需要额外的 `XxxAvailable` 标志（比 `CompressedSizeAvailable` 更简单）。

### 5.2 Core：ZIP 中央目录事实读取器

新增 `src/MantisZip.Core/Utils/ZipEntryMethodReader.cs`：

```csharp
namespace MantisZip.Core.Utils;

/// <summary>逐条目读取 ZIP 中央目录里的加密标记、加密方式与压缩方法（展示串）。</summary>
internal static class ZipEntryMethodReader
{
    /// <param name="Encrypted">中央目录 flags bit0（与 VerifyZipEncryptionFlags 同源事实）。</param>
    internal readonly record struct EntryMethods(
        bool Encrypted,
        string? EncryptionMethod,
        string? CompressionMethod);

    /// <summary>按中央目录顺序返回每个条目的方法信息；解析失败时返回 null（调用方降级）。</summary>
    internal static List<EntryMethods>? TryRead(string archivePath);
}
```

解析规则（`TryRead` 内部）：

1. `using var fs = File.OpenRead(archivePath)`；`ReadEocd(fs)` 取 `(cdOffset, entryCount, _)`；`ReadCentralDirectory(fs, cdOffset, entryCount)` 取 `List<CdEntry>`；任何异常 → `catch` → `null`。
2. 逐条：
   - `bool encrypted = (e.Flags & 0x0001) != 0;`
   - 扫 `e.RawExtraField` 找 `headerId == 0x9901`（小端 `ushort`；`size == 7`；数据布局 `version(2) / vendorId(2) / strength(1) / realCompressionMethod(2)`）：
     - `strength` → `1 = AES-128`、`2 = AES-192`、`3 = AES-256`、其它 → `"AES"`（兜底不猜档位）
     - 记下 `realCompressionMethod`
   - `EncryptionMethod = !encrypted ? null : (e.CompressionMethod == 99 ? aesName : "ZipCrypto")`
   - `CompressionMethod = MapCompressionMethod(e.CompressionMethod == 99 ? realMethod : e.CompressionMethod)`
3. `MapCompressionMethod`（保守映射，未收录值 → `null`）：

| 编号 | 显示 | 编号 | 显示 |
|:--:|---|:--:|---|
| 0 | `Store` | 14 | `LZMA` |
| 1 | `Shrink` | 93 | `ZStandard` |
| 8 | `Deflate` | 95 | `XZ` |
| 9 | `Deflate64` | 98 | `PPMd` |
| 12 | `BZip2` | | |

> 编号 99（AES）在 `CompressionMethod` 一栏永远不是最终答案 —— 必须替换成 `0x9901.realCompressionMethod`。

### 5.3 Core：`ZipEngine.ListEntriesAsync` 接线

`src/MantisZip.Core/Engines/ZipEngine.cs:37-90`：

```csharp
// src/MantisZip.Core/Engines/ZipEngine.cs:52-66 —— 原 Select 改 for，便于按索引补两个字段
var entryMethods = ZipEntryMethodReader.TryRead(archivePath);
var entries = archive.Entries.ToList();
bool canMap = entryMethods is not null && entryMethods.Count == entries.Count;   // 严格等长才映射

var items = new List<ArchiveItem>(entries.Count);
for (var i = 0; i < entries.Count; i++)
{
    var entry = entries[i];
    var entryKey = ArchivePath.Normalize(entry.Key);
    var item = new ArchiveItem
    {
        Name = entryKey,
        FullPath = entry.IsDirectory ? entryKey.TrimEnd('/') : entryKey,
        Size = entry.Size,
        CompressedSize = entry.CompressedSize,
        LastModified = entry.LastModifiedTime ?? DateTime.MinValue,
        IsDirectory = entry.IsDirectory,
        IsEncrypted = entry.IsEncrypted,
        Crc32 = (int)(entry.Crc & 0xFFFFFFFF)
    };

    if (canMap)
    {
        var methods = entryMethods![i];
        item.EncryptionMethod = methods.EncryptionMethod;
        item.CompressionMethod = methods.CompressionMethod;

        // 顺带用同一份 CD 事实纠正 SharpCompress 的假阳性（替代下面独立的 VerifyZipEncryptionFlags 往返）
        item.IsEncrypted = methods.Encrypted;
    }

    items.Add(item);
}
```

**关键顺序**：`ReadCentralDirectory` 返回的是中央目录顺序，`ZipArchive.Entries` 也是中央目录顺序；为防万一，**要求 `methods.Count` 与条目总数严格相等，否则整批丢弃（全 null）**，不做「按名字猜」的映射（重名条目会串）。

`VerifyZipEncryptionFlags` 改为**复用同一个读取器**，不再自己解析一遍：

```csharp
// src/MantisZip.Core/Engines/ZipEngine.CompressGroup.cs:2045 —— 保留原签名（canMap == false 时的保守兜底）
internal static bool VerifyZipEncryptionFlags(string archivePath)
{
    var methods = ZipEntryMethodReader.TryRead(archivePath);
    return methods is null || methods.Any(e => e.Encrypted);   // 解析失败时保守信任
}
```

与上面内联映射的关系：

- `canMap == true`（正常包）：每个条目的 `IsEncrypted` 已由 CD 事实逐条覆盖，`ZipEngine.cs:70-83` 那段「整体覆盖为 false」的块可以删掉——它的本意就是纠正 SharpCompress 假阳性，而按条目纠正比整体覆盖更准确（不会把真正加密的条目误洗白）。
- `canMap == false`（畸形 / ZIP64 边界）：保留 `:70-83` 原逻辑作为兜底，此时 `VerifyZipEncryptionFlags` 走上面这条同一实现的解析（失败 → `true` 保守信任）。

> 注意：删掉 `:70-83` 的整体覆盖块属于行为变更（从「整包一刀切」变成「逐条精确」），实施时必须在 §七 验收里确认 `enc-01` 与混合包都能逐条正确标记，且未加密包不出现假阳性。

### 5.4 Core：`SevenZipEngine.ListEntriesAsync` 接线

`src/MantisZip.Core/Engines/SevenZipEngine.cs:1487-1497` 构造 `ArchiveItem` 处：

```csharp
var (encryptionMethod, compressionMethod) = ResolveEntryMethods(entry, format, isDir);
// ...
new ArchiveItem {
    // ... 既有字段
    EncryptionMethod = encryptionMethod,
    CompressionMethod = compressionMethod,
}
```

`ResolveEntryMethods(ArchiveFileInfo entry, ArchiveFormat format, bool isDir)`（private static，放在 `SevenZipEngine` 内）：

```text
if (isDir)                                        → (null, null)
if (format == Iso)                                → (null, "Store")        // ISO 无压缩
if (format == Zip)                                → 不使用（ZIP 走 ZipEngine）

// —— 加密方式 ——
encryption = !entry.Encrypted ? null
           : format == Rar    ? (_isRar5 ? "AES-256" : "AES-128")
           : ContainsAesSegment(entry.Method) ? "AES-256"   // 7zAES ⇒ 7z 恒 256
           : null;                                          // 未知不猜

// —— 压缩方法 ——
compression = format == Rar ? MapRarMethod(entry.Method)   // 仅 m0 → "Store"，其余 null
            : Clean7zMethod(entry.Method);                 // 去掉 7zAES 段；"Copy" → "Store"
```

- `ContainsAesSegment(method)`：`method.Contains("7zAES", StringComparison.OrdinalIgnoreCase)`
- `Clean7zMethod(method)`：按空格切分，丢弃含 `7zAES` 的 token，其余用空格拼回；空串 → `null`；`"Copy"` → `"Store"`
- `MapRarMethod(method)`：正则取 `m0` 前缀 → `"Store"`，`m1`–`m5` 与 `v6:m*` → `null`（理由见 §十）
- `_isRar5`：`ListEntriesAsync` 开头算一次 —— 新增 `internal static bool IsRar5Archive(string archivePath)` 到 `RarHeaderValidator`（读 8 字节比对 `Rar5Signature`），或把 `Rar5Signature` 常量改 `internal` 后在 `SevenZipEngine` 内比对。

### 5.5 UI：`ArchiveItemModel` 新属性

```csharp
// src/MantisZip.UI.Avalonia/Models/ArchiveItemModel.cs
[ObservableProperty] private string? _encryptionMethod;
[ObservableProperty] private string? _compressionMethod;

public string EncryptionMethodDisplay => EncryptionMethod ?? string.Empty;
public string CompressionMethodDisplay => CompressionMethod ?? string.Empty;
```

- 两个 `[ObservableProperty]` 配 `partial void OnEncryptionMethodChanged` → `OnPropertyChanged(nameof(EncryptionMethodDisplay))`（或直接 `[NotifyPropertyChangedFor(nameof(EncryptionMethodDisplay))]`；单依赖单属性，用 Notify 特性即可，不受 AGENTS「多属性禁逐字段 Notify」约束）。
- `FromCore(ArchiveItem)`(:219-232) 加两行映射；`ToCoreItem()`(:237-249) 同样回写（保持往返一致，供压缩/更新等回写路径使用）。

### 5.6 UI：详情两个新列

插在 `LastModified` 列（`:592-622`）**之后**：

```xml
<!-- 加密方式列：条目级加密算法（ZipCrypto / AES-128/192/256）。
     默认隐藏，列头右键「显示/隐藏列」可开；空 = 未加密或格式不提供 -->
<DataGridTemplateColumn SortMemberPath="EncryptionMethod"
                        Width="96"
                        MinWidth="60"
                        MaxWidth="300"
                        IsVisible="False">
  <DataGridTemplateColumn.Header>
    <StackPanel Orientation="Horizontal" Spacing="3">
      <PathIcon Data="{StaticResource IconShieldLock}" Width="13" Height="13" Foreground="{DynamicResource ThemeTextPrimaryBrush}" />
      <TextBlock Text="{Binding LocalizedStrings[DataGrid_Encryption]}" />
      <TextBlock x:Name="EncryptionHeaderArrow" Width="12" FontSize="10" VerticalAlignment="Center" Text="" />
    </StackPanel>
  </DataGridTemplateColumn.Header>
  <DataGridTemplateColumn.CellTemplate>
    <DataTemplate>
      <!-- 纯文本单元格，无数据条（加密方式没有可比大小的数值） -->
      <TextBlock Text="{Binding EncryptionMethodDisplay}"
                 VerticalAlignment="Center"
                 Margin="4,0"
                 TextTrimming="CharacterEllipsis" />
    </DataTemplate>
  </DataGridTemplateColumn.CellTemplate>
</DataGridTemplateColumn>
```

压缩方法列同构：`SortMemberPath="CompressionMethod"`、`IconSettings`、`XxxHeaderArrow` 名 `CompressionMethodHeaderArrow`、`LocalizedStrings[DataGrid_CompressionMethod]`、绑 `CompressionMethodDisplay`、`Width="110"`。

配套改动：

| 位置 | 改动 |
|---|---|
| `ArchiveContentView.axaml.cs:75-90` | 新增 `EncryptionHeaderArrowControl` / `CompressionMethodHeaderArrowControl` 访问器 |
| `MainWindow.axaml.cs:1341-1353` `UpdateSortArrows` | 新增两行 `SetSortArrow(..., path == "EncryptionMethod", desc)` / `(..., "CompressionMethod", ...)` |
| `MainWindow.axaml.cs:1361-1372` `GetSortValue` | 新增 `"EncryptionMethod" or "EncryptionMethodDisplay" => item.EncryptionMethodDisplay`、`"CompressionMethod" or "CompressionMethodDisplay" => item.CompressionMethodDisplay` |

> 不加这两处 = 点列头排序静默退化回 `NameDisplay`（既有陷阱，见 §三.5）。

### 5.7 UI：卡片两个新行

按现有「四行清单」的固定套路，逐处同步（**任何一处漏改 = 菜单项失效或行显隐失控**）：

| # | 位置 | 改动 |
|---|---|---|
| 1 | `Models/CardRowKind.cs` | 枚举加 `Encryption, Compression`（追加在 `Date` 之后，保持既有顺序不变） |
| 2 | `Controls/CardRowCatalog.cs:15` | `Kinds` → 六元数组 `[Size, CompressedSize, Ratio, Date, Encryption, Compression]` |
| 3 | `CardRowCatalog.cs:18-25` `TitleKey` | `Encryption → "DataGrid_Encryption"`、`Compression → "DataGrid_CompressionMethod"` |
| 4 | `CardRowCatalog.cs:28-35` `IconKey` | `Encryption → "IconShieldLock"`、`Compression → "IconSettings"` |
| 5 | `CardRowCatalog.cs:39-51` `ResourceKey` | `Encryption → ThumbnailRowEncryptionVisible / ThumbnailContentRowEncryptionVisible`；`Compression → …CompressionVisible` |
| 6 | `CardRowCatalog.cs:8-10` 类注释 | 更新「Must-NOT-Have」条款：允许新增 i18n key（复用图标仍不新增 Geometry） |
| 7 | `Models/AppSettings.cs:336-357` | 加 `TileRowShowEncryption` / `TileRowShowCompression` / `ContentRowShowEncryption` / `ContentRowShowCompression`，**默认全部 `false`** |
| 8 | `Resources/Defaults/settings.json:192-199` | 同上四键 `false` |
| 9 | `App.Theming.cs:304-314` `InjectThumbnailRowResources` | 加四行 `Resources["Thumbnail…Visible"] = …` |
| 10 | `MainWindowViewModel.cs:2354` `GetCardRowValue` + `:2368` `ApplyCardRow` | 各加两个 case（这也是 `settingswiring` 守卫要求的「消费者」） |
| 11 | `ArchiveContentView.axaml` Tile 假列头 `:639-715` | 加两个单元 `Tag="Tile:Encryption"` / `Tag="Tile:Compression"` + 箭头 `TileSortArrowEncryption/Compression`，`IsVisible="{DynamicResource ThumbnailRow…Visible}"` |
| 12 | `ArchiveContentView.axaml` Tile 迷你行 `:794-901` | 加两段 `<Grid MinHeight="{DynamicResource ControlHeightSm}" IsVisible="{DynamicResource ThumbnailRow…Visible}">` + `<TextBlock Text="{Binding EncryptionMethodDisplay}" FontSize="11" Margin="4,0" TextTrimming="CharacterEllipsis" />`（**无数据条**——加密方式没有可比大小的数值） |
| 13 | `ArchiveContentView.axaml` Content 假列头 `:926-1001` | 加两个单元 `Tag="Content:Encryption"` / `Tag="Content:Compression"` + 箭头 `ContentSortArrowEncryption/Compression` |
| 14 | `ArchiveContentView.axaml` Content 元数据行 `:1090-1259` | 加两段 `<Grid MinHeight=… IsVisible="{DynamicResource ThumbnailContentRow…Visible}">` + `<ColumnDefinition Width="76" />`（**字面常量**）+ `<ColumnDefinition Width="*" />` + 标签 `LocalizedStrings[DataGrid_…]` + 值 `EncryptionMethodDisplay` |
| 15 | `ArchiveContentView.Events.cs:188-200` `UpdateCardSortArrows` | 加四行 `SetCardArrow`（Tile+Content × 2） |

### 5.8 i18n

三语各加 **2 个 key**（插在文件头 `{` 之后，保持 UTF-8 BOM + CRLF + 2 空格缩进）：

| key | zh-CN | en | zh-TW |
|---|---|---|---|
| `DataGrid_Encryption` | 加密方式 | Encryption | 加密方式 |
| `DataGrid_CompressionMethod` | 压缩方法 | Compression | 壓縮方法 |

并登记进 `MainWindowViewModel.UpdateLocalizedStrings()` 的 keys 数组（`:279` 那一行）：

```csharp
"DataGrid_Name", "DataGrid_Size", "DataGrid_Compressed", "DataGrid_Modified", "DataGrid_Ratio",
"DataGrid_Encryption", "DataGrid_CompressionMethod",
```

---

## 六、实现清单

| # | 任务 | 落点 | 估时 |
|---|---|---|---|
| 1 | `ArchiveItem` 加两个字段 | `src/MantisZip.Core/Abstractions/ArchiveEngine.cs` | 0.3h |
| 2 | 新增 `ZipEntryMethodReader`（读 CD + 解析 `0x9901` + 方法映射） | `src/MantisZip.Core/Utils/ZipEntryMethodReader.cs`（新） | 2h |
| 3 | `ZipEngine.ListEntriesAsync` 接线（含 `VerifyZipEncryptionFlags` 收敛） | `src/MantisZip.Core/Engines/ZipEngine.cs`、`ZipEngine.CompressGroup.cs` | 1h |
| 4 | `SevenZipEngine` 接线 + `ResolveEntryMethods` + RAR 版本探测 | `src/MantisZip.Core/Engines/SevenZipEngine.cs`、`Utils/RarHeaderValidator.cs` | 2h |
| 5 | `ArchiveItemModel` 新属性 + `FromCore`/`ToCoreItem` 映射 | `src/MantisZip.UI.Avalonia/Models/ArchiveItemModel.cs` | 0.5h |
| 6 | 详情两列 XAML + 箭头访问器 + 排序三处 | `Controls/ArchiveContentView.axaml`、`.axaml.cs`、`Views/MainWindow.axaml.cs` | 2h |
| 7 | 卡片两行（15 处同步改动） | 见 §5.7 表 | 3h |
| 8 | i18n 两 key × 三语 + keys 数组登记 | 三个 `strings.*.json`、`MainWindowViewModel.cs` | 0.5h |
| 9 | Core 新单测（ZIP 档位/方法、RAR/7z 解析） | `tests/MantisZip.Tests/Utils/`、`Engines/` | 1.5h |
| 10 | 更新 6 个既有卡片/绑定测试 + 新增 UI 映射测试 | `tests/MantisZip.UI.Avalonia.Tests/` | 1.5h |
| 11 | 手动验收（7z / RAR / 加密文件头）+ 文档（progress-detail、PLAN.md） | — | 2h |

**合计约 16.3h**，按 14–18h 区间报。

---

## 七、验收口径

1. `pwsh -File scripts\verify-repo.ps1 -Task build -Target core` → 退出码 0、0 警告。
2. `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia` → 退出码 0、0 警告。
3. `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests` → 全绿（含更新后的卡片测试）。
4. `pwsh -File scripts\verify-repo.ps1 -Task i18n` → `✅ 三语一致：1555 个 key`。
5. `pwsh -File scripts\verify-repo.ps1 -Task check` → 全部守卫通过（重点 `settingswiring` / `resourcekeys` / `icons`）。
6. **手动**：打开 `tests/corpus/corrupt-archives/enc-01-zip-aes.zip`（密码 `mantis`）→ 列头右键开启「加密方式」「压缩方法」→ 每个条目显示 `AES-256` / `Deflate`。
7. **手动**：用 `.buildout/enc-strength/` 下现造的四个 ZIP（同密码 `SECRET`）分别打开 → 分别显示 `AES-128` / `AES-192` / `AES-256` / `ZipCrypto`，压缩方法均 `Store`。
8. **手动**：`enc-01` 与 `mix.zip`（同包混合 AES-256 + ZipCrypto + 明文）→ **三条目三行不同值**，明文条目为空。
9. **手动**：`enc-03-7z-encrypted.7z` → `AES-256` + `LZMA2:384k`；未加密 `.7z` → 加密列为空。
10. **手动**：`enc-05-rar-encrypted.rar`（RAR4）→ `AES-128`；`tests/corpus/rar5/valid-rar5.rar` 加密样本（若有）→ `AES-256`。
11. **手动**：`enc-04-7z-encrypt-headers.7z` / `enc-06-rar-headers-encrypted.rar` → 既有「列不出条目」行为不变（不回归、不崩）。
12. **手动**：卡片布局（Tile / Content）行右键菜单出现「加密方式」「压缩方法」两项，勾选后行出现、取消后消失；卡片不溢出、不重叠（回归 2026-11-07 布局钉子）。
13. **手动**：点两个新列头能排序（字符串序），排序箭头正确切换、切换其他列后箭头正确熄灭。
14. **手动**：关闭再打开应用，列显隐与卡片行开关被记住（走既有 `CaptureColumnStates` / `AppSettings`）。

---

## 八、范围外

1. **加密文件头的包**（7z `-mhe=on`、RAR「加密文件名」）：条目列不出来是 7z.dll 的既有行为，本次不做「包级加密提示」改造。
2. **包级加密摘要**（标题栏/状态栏显示「此包含 AES-256 加密」）：issue 只要求条目列，本次不做。
3. **密码正确性 / 加密强度风险提示**（如「检测到 ZipCrypto，建议重新打包为 AES」）：属于安全提示功能，另立计划。
4. **压缩端**：让用户在压缩时按条目选择不同加密方式 —— 引擎不支持，且非 issue 诉求。
5. **RAR 压缩方法代号反查**（`m1`–`m5` → `Best/Normal/…`）：见 §十，留空。
6. **修复 `enc-01` 错密码时 `ZipEngine` 返回 `0 files` 而非报错**（KI 类既有问题，PROBE.md 已记录）：不混入本计划。
7. **SharpCompress 升级**：升到能直接读 AES 强度的版本会牵动 `0.50.4` → 新版的全局回归，本计划不碰。

---

## 九、风险与对策

| 风险 | 影响 | 应对 |
|---|---|---|
| ZIP 每次列表都多读一次中央目录 | 超大包（10 万条目）列表变慢 | 单次顺序读 + 复用现有 EOCD/CD 解析；实测 `enc-01` 级别 < 1ms。若真成问题，改为按需读（开启列时） |
| 中央目录条目数与 `ZipArchive.Entries` 数不一致（畸形 ZIP） | 索引错位 → 显示错值 | 严格等长校验，不等则整批 `null` 降级，绝不按名字猜 |
| `ReadCentralDirectory` 对 ZIP64 / 分卷 zip 的兼容边界 | 解析失败 | `TryRead` 全 `try/catch` → `null`，回落到既有 SharpCompress 行为 |
| `CardRowCatalog` 的「Must-NOT-Have」注释被打破 | 后续维护者误以为仍禁止加 i18n key | 同提交更新注释并写明「本次因列头标题必须本地化而放开」 |
| `ColumnDefinition Width="76"` 被误改成资源绑定 | `InvalidCastException` 整进程终止（2026-11-07 回归） | 计划与代码注释双重强调；`CardRowContentAlignmentTests` 钉子 |
| 漏改 `GetSortValue` / `UpdateSortArrows` | 排序静默退化 | §七 验收 13 显式覆盖 |
| 7z / RAR 逻辑进不了 CI（KI-005） | 回归无人拦 | 列入手动验收 9/10/11；`ResolveEntryMethods` 是纯函数，Core 单测用 `ArchiveFileInfo` 难构造 ⇒ 改为把纯逻辑抽成 `internal static` 可直接测（输入 method 串 + format + encrypted） |
| 新增 4 个 `AppSettings` 属性若忘记接消费者 | `settingswiring` 守卫报「死开关」 | §5.7 第 10 项即消费者，同一提交 |
| `IconSettings` 语义偏「设置」而非「压缩方法」 | 图标不够直观 | 见 §十，可换 `IconWand`；两者都已存在，无需新增 Geometry |

---

## 十、待讨论

1. **压缩方法列的图标**：`IconSettings`（齿轮，表「方法/参数」）vs `IconWand`（表「算法」）。我倾向 `IconSettings`，实施前请拍板。
2. **RAR 压缩方法显示**：当前计划只映射 `m0 → Store`，`m1`–`m5` 与 RAR5 的 `v6:m3:128K` 一律留空。备选是**原样显示** `m3:19`（诚实但用户看不懂）。我倾向留空（宁可空白也不给无意义串），但如果你希望「有总比没有强」，改原样显示。
3. **详情列默认显隐**：我按「默认隐藏」写（对齐 `CompressedSize` 列）。若你希望新装即见，改成 `IsVisible="True"` 并在 `Resources/Defaults/settings.json` 视情况调整。
4. **未加密条目显示空白 vs 显示「未加密」**：我按空白写。若担心「空白到底是没加密还是读不到」，可以改成灰色「—」+ tooltip。

---

## 十一、决策记录

| 日期 | 用户/我 | 内容 |
|---|---|---|
| 2026-11-26 | 用户 | issue #90 是功能建议，希望条目列显示加密方式（`zipcrptyo` 或 `AES`） |
| 2026-11-26 | 我（实测） | 回答用户追问「pwsh 一条命令 + 7za 现造混合包」：**信息是条目级的**，同包可并存 AES-256 / ZipCrypto / 未加密 |
| 2026-11-26 | 用户（m00826，原文） | 「选完整，你切到 plan 分支出计划吧」→ 选「完整」方案：详情列 + 压缩方法列 + 卡片布局跟随；计划文档落 `plans` 分支（规则 19） |
| 2026-11-27 | 用户（m01052，原文） | 「先切到 plan 分支，然后出计划」→ 先 `git switch plans` 再撰本文件 |
| 2026-11-27 | 我 | 数据源取舍：ZIP 自解析 CD（SharpCompress 拿不到 AES 强度）；7z/RAR 用 `ArchiveFileInfo.Method`；不引入第三方解析库 |

---

## 十二、实施记录

> 开工后按实际回填：实际改动文件、与计划的偏差、踩到的坑、最终验证结果。

- [ ] Core 施工完成
- [ ] UI 施工完成
- [ ] 构建 + 测试 + 守卫全绿
- [ ] 手动验收 6–14 通过
- [ ] `docs/progress-avalonia-detail.md` 追加条目
- [ ] `docs/PLAN.md` 从 B 档移入对应版本阶段
- [ ] 与用户确认 `RELEASE_NOTES.md` 是否收录（规则 18）
