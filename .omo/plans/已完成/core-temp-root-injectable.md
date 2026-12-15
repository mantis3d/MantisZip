# Core 层临时目录根可注入（便携模式延伸）

> **状态**: ✅ 已完成（2026-12-14 实施并归档）| **创建**: 2026-08-20 | **优先级**: P2 | **预估工时**: 2-3h
> **来源**: [avalonia-wpf-diff-plan.md](avalonia-wpf-diff-plan.md) 待决策 #1

## 背景

便携模式（`Portable.txt` → exe 旁 `Data/`）已把 UI 层全部路径（settings/password/recent/window/metadata/log/temp）重定向到 `DataDir`。但 **Core 层仍有多处 `%TEMP%\MantisZip` 硬编码**，便携模式下共享层临时文件仍写系统 TEMP，与「便携 = 不污染系统」的目标不符。

WPF 已删除，本项只对 Avalonia 生效。

## 现状（实施时实测 11 处，非立项时写的 6 处）

立项到实施之间新增了 5 处「无 `MantisZip` 子目录」的直接 `%TEMP%` 落点（N 组并行压缩的 `mz_ngroup_*` / 多线程临时包 `mantiszip_mt_*` / 目录镜像 `mantiszip_mt_dir_*`），以及 1 处**空间预检**：

| # | 文件 | 用途 |
|---|------|------|
| 1 | `Core/Engines/ZipEngine.CompressGroup.cs` | `Rebuild` — 复制模式重建临时目录 |
| 2 | `Core/Engines/ZipEngine.CompressGroup.cs` | `DeleteTemp` — 删除条目前暂存 |
| 3 | `Core/Engines/ZipEngine.CompressGroup.cs` | `mz_ngroup_*` — N 组并行压缩分组目录 |
| 4 | `Core/Engines/ZipEngine.CompressGroup.cs` | `mantiszip_mt_*` — 多线程临时包 |
| 5 | `Core/Engines/ZipEngine.CompressGroup.cs` | `mantiszip_mt_dir_*` — 目录镜像（保留相对路径） |
| 6 | `Core/Engines/ZipEngine.CompressGroup.cs` | **空间预检** — `new DriveInfo(Path.GetPathRoot(Path.GetTempPath()))` |
| 7 | `Core/Engines/ZipEngine.Compress.cs` | `mz_ngroup_*` — 同上（另一入口） |
| 8 | `Core/Engines/ZipEngine.Compress.cs` | `mantiszip_mt_*` — 同上（另一入口） |
| 9 | `Core/Engines/SevenZipEngine.cs` | `DeleteTemp` — 删除条目前暂存 |
| 10 | `Core/Engines/SevenZipEngine.cs` | `DeleteTemp` — 删除条目暂存归档 |
| 11 | `Core/Utils/ArchiveEntryExtractor.cs` | `HeadExtract` — 元数据优先预览临时提取 |
| 12 | `Core/Utils/FontParser.cs` | `Fonts` — 字体预览临时目录 |

**第 6 项是本次最容易被漏掉的一项**：只改落点不改预检，便携模式下会出现「临时文件写 D:、却按 C: 剩余空间判定」——空间不足时不回落串行，压缩到一半写满盘，且没有任何报错指向这里。

## 方案

Core 是框架无关类库（WPF + Avalonia 共用），不能引用 UI 层 `AppSettings`。参考既有 `CoreLog.RedactOverride` 模式（`Core/Logging` 的 `internal Func<string,string>?` 由 UI 启动时注入），新增**可注入临时目录根**：

### 方案 A（推荐）：`TempPaths` 静态类 + 注入

```csharp
// Core/Utils/TempPaths.cs
namespace MantisZip.Core.Utils;

public static class TempPaths
{
    /// <summary>UI 层注入的临时目录根（便携模式 → DataDir/Temp；普通 → %TEMP%\MantisZip）。null = 默认 Path.GetTempPath()\MantisZip</summary>
    public static Func<string>? TempRootOverride { get; set; }

    public static string GetTempDir(string subDir) =>
        Path.Combine(TempRootOverride?.Invoke() ?? Path.Combine(Path.GetTempPath(), "MantisZip"), subDir);
}
```

- **6 处替换**：`Path.Combine(Path.GetTempPath(), "MantisZip", sub, ...)` → `Path.Combine(TempPaths.GetTempDir(sub), ...)`
- **UI 注入点**：
  - Avalonia：`App.OnFrameworkInitializationCompleted` → `TempPaths.TempRootOverride = () => AppSettings.GetTempDir()`（已有 `GetTempDir()`，2026-08-20 新增）
  - WPF：`App.OnStartup` → `TempPaths.TempRootOverride = () => GetTempDir()`（`MainWindow.Preview.cs:168` 已有，WPF 侧同步收益：修正 WPF 便携模式同样写系统 TEMP 的问题）
- **默认行为不变**：未注入时路径与现状逐字节一致（`%TEMP%\MantisZip\...`）
- 注意：`TempRootOverride` 是 `Func<string>` 而非 `string`，因为便携模式静态初始化时机在 UI 启动早期，惰性求值避免顺序依赖

### 方案 B（不推荐）：每引擎构造函数注入

给 `ZipEngine`/`SevenZipEngine`/`ArchiveEntryExtractor`/`FontParser` 加构造参数或属性。改动面大（工厂/调用链全要改），且静态注入已足够（临时目录是进程级概念，无多实例差异化需求）。

## 涉及文件

- `Core/Utils/TempPaths.cs`（**新增**）
- `Core/Engines/ZipEngine.cs`（2 处）
- `Core/Engines/SevenZipEngine.cs`（2 处）
- `Core/Utils/ArchiveEntryExtractor.cs`（1 处）
- `Core/Utils/FontParser.cs`（1 处）
- `MantisZip.UI.Avalonia/App.axaml.cs`（注入）
- `MantisZip.UI/App.OnStartup` 或 `MainWindow.Preview.cs`（注入，WPF 同步收益，可选）

## 验证

- Core 测试全过（`dotnet test tests\MantisZip.Tests`）
- Avalonia 构建 0 错误
- 便携模式实测：打开带字体/元数据预览的压缩包后，`Data/Temp` 出现 `HeadExtract`/`Fonts` 子目录而非系统 TEMP
- 普通模式实测：路径仍为 `%TEMP%\MantisZip\...`（与改动前逐字节一致）

## 边界

- 不动 `AppSettings` 本身（Core 不引用 UI 类型）
- 不动 `LogRedactor` 等其他已注入机制
- 临时目录**创建**逻辑（`Directory.CreateDirectory`）留在各调用点，不集中

---

## 实施结果（2026-12-14）

### 与立项方案的偏差

| 立项写法 | 实际落地 | 原因 |
|---|---|---|
| `public static class TempPaths` + `public static Func<string>? TempRootOverride` | `internal static class TempPaths` + `internal static Func<string?>? DirOverride` | Core 三处 `InternalsVisibleTo` 已覆盖（UI / 两个测试程序集），`internal` 足以对接且不扩大公开 API。返回值容许 null：用 `string?` 表达「未注入」比 `Func<string>?` 为 null 更贴近事实，两种通道都收敛到同一个回落分支 |
| 只有 `GetTempDir(subDir)` | 加 `Dir` 与 `DriveRoot` | `Dir` 给「无子目录」的 5 处直接用；`DriveRoot` 给空间预检——预检必须与真实落点同盘，否则便携模式下判错盘 |
| 6 处替换 | 11 处落点 + 1 处预检 | 立项后新增了 N 组并行压缩的直接 `%TEMP%` 落点（见上表） |
| WPF 同步注入 | 不涉及 | WPF 已删除 |

### 落地清单

- 新增 `src/MantisZip.Core/Utils/TempPaths.cs`（`Dir` / `GetTempDir(subDir)` / `DriveRoot` / `DirOverride` / `UseIsolatedDirForTests`）
- 替换 5 个文件的 11 处落点 + `ZipEngine.CompressGroup.cs` 空间预检改 `TempPaths.DriveRoot`
- `src/MantisZip.UI.Avalonia/App.axaml.cs` 在 `CoreLog.Initialize` 之后注入 `TempPaths.DirOverride = AppSettings.GetTempDir;`（在 CLI 分发之前，全部启动路径都覆盖）
- 新增 `tests/MantisZip.Tests/Utils/TempPathsTests.cs` 6 例（默认回落逐字节一致 / 注入跟随 / DriveRoot 跟随 / 嵌套句柄栈式 / 空白注入回落）
- 新增 `tests/MantisZip.Tests/Utils/TempPathsCollection.cs`：`[CollectionDefinition("TempPaths", DisableParallelization = true)]`——本组用例改进程级静态，与其他读临时根的集合交错会偶发红
- 修 `tests/MantisZip.Tests/Utils/ArchiveEntryToMemoryTests.cs` 的 `SnapshotHeadExtractDir`：根从 `TempPaths.GetTempDir("HeadExtract")` 取。**写死 `Path.GetTempPath()` 会让断言看着一个已经没人写的目录，恒真通过**

### 验证

- `-Task build -Target core` / `-Target avalonia` / `-Target tests`：全部 0 错误
- `-Task test -Target tests`：通过；`TempPathsTests` 单独跑 6/6 通过
- `-Task test -Target ui-tests`：通过（65.4s）
- `-Task guards`：14 项全通过
