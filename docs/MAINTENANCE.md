# MantisZip 工程化维护手册

> 本文件回答「这套门禁是谁、为什么这么写、要怎么改、改完怎么验证」。
> **规则**看 [AGENTS.md](../AGENTS.md)，**应用架构**看 [ARCHITECTURE.md](ARCHITECTURE.md)，**逐日变更史**看 [progress-avalonia-detail.md](progress-avalonia-detail.md)。
> 换机器 / 换 agent 接手时，先读这里，再读 AGENTS.md。

---

## 1. 一张图看清组成部分

```
              ┌──────────────────────────────────────────────┐
   agent ────▶│ DSH 插件 tools/dsh-plugin-mantiszip/index.mjs│  薄壳：校验参数→起进程→解析 JSON→渲染
              └───────────────────┬──────────────────────────┘
                                  │ pwsh -File … -Json
   人 / CI ───────────────────────▼──────────────────────────┐
                                  │                          │
                    ┌─────────────┴─────────────┐            │
                    │ scripts/verify-repo.ps1  │◀── 唯一实现 │
                    └─────────────┬─────────────┘            │
                                  │ dotnet build / test      │
                                  ▼                          │
                        MSBuild / 测试宿主 / 仓库文件          │
```

- **唯一实现**：`scripts/verify-repo.ps1`。所有校验逻辑只能写在这里，插件与 CI 都是调用方。
- **DSH 插件**：`tools/dsh-plugin-mantiszip/`，把脚本包成 `mantiszip_verify` / `mantiszip_i18n` / `mantiszip_version` / `mantiszip_guards` 四个工具。
- **CI**：`.github/workflows/ci.yml`，同样是调脚本（外加 NuGet 审计、分析器、build、test）。
- 结论：**换 harness 只丢插件层**（4 个工具名），脚本与 CI 不动；人类只需要 `pwsh`。

## 2. 我要做什么 → 跑哪条命令

| 场景 | 命令 |
|------|------|
| 提交前快速自检（不构建，毫秒级） | `pwsh -File scripts\verify-repo.ps1 -Task check` |
| 改完代码构建验证（规则 12） | `pwsh -File scripts\verify-repo.ps1 -Task build -Target avalonia` |
| 跑测试 | `pwsh -File scripts\verify-repo.ps1 -Task test -Target ui-tests` |
| 改了 UI 文案（规则 13） | `pwsh -File scripts\verify-repo.ps1 -Task i18n` |
| 发版改版本号（6 处） | `pwsh -File scripts\verify-repo.ps1 -Task version` |
| 改了快捷键 / 图标 / 文件选择器 | `pwsh -File scripts\verify-repo.ps1 -Task guards` |
| 要机器可读结果 | 任意命令追加 `-Json` |
| 改了脚本本身 | `node tools\dsh-plugin-mantiszip\test\self-test.mjs` |

退出码 **0 = 通过，1 = 有问题**，CI 直接消费。

## 3. `scripts/verify-repo.ps1` 结构

约 2000 行，分七段（每段以 `# ---` 横幅分隔）：

| 段 | 内容 |
|----|------|
| 参数与常量 | `-Task` / `-Target` / `-ExtraArgs(Json)` / `-TimeoutMs` / `-Root` / `-LocalizationDir` / `-Json`；`$TARGETS` 6 个别名、`$I18N_FILES`、`$VERSION_SOURCES` 6 处、诊断正则 |
| 通用工具 | `Clip-Text`、`Format-Seconds`、`Resolve-RepoRoot`、`Read-TextFile`、`Read-AsyncText` |
| build / test | `ConvertFrom-BuildOutput`（解析诊断）、`Get-ConfigurationFromArgs`、`Get-TestAssemblyPath`、`Invoke-VerifyDotnet`（起子进程）、`Format-BuildResult` |
| i18n | `Get-PlaceholderIndexes`、`Test-I18n`、`Format-I18nResult` |
| version | `Test-VersionConsistency`、`Format-VersionResult` |
| guards | `Test-GuardKeyBindings` / `Test-GuardI18nBindings` / `Test-GuardFilePicker` / `Test-GuardIcons` / `Test-GuardDialogSeam` / `Test-GuardNumericBinding` / `Test-GuardJsonOptions` / `Test-GuardSettingsWiring` / `Test-GuardFormatIdentity` / `Test-GuardButtonStyle` / `Test-GuardResourceKeys`、`Test-Guards`、`Format-GuardsResult` |
| 入口 | `switch ($Task)`，每支 `exit ([int](-not $ok))` |

`-Task check` = `version` + `i18n` + `guards`，纯文件校验，不构建。JSON 形状是
`{ ok, checks: [ { task, result: {…} } ] }` —— 每项结果是完整对象，不平铺（避免与 `task` 字段抢名字）。

## 4. 十四条规则守卫（`-Task guards`）

把 AGENTS.md 里本可机器校验的人工自查变成门禁：

| 守卫 | 规则 | 校验内容 |
|------|------|---------|
| textintegrity | 26 | 扫 `AGENTS.md` / `CLAUDE.md` / `docs/MAINTENANCE.md` + `docs/` 与 `.omo/` 下全部 `.md`：**含控制字符**（`\x00-\x08` / `\x0B` / `\x0C` / `\x0E-\x1F`）或**是 0 字节**即失败，报 `文件:行` + 具体码位。**事故**：PowerShell 双引号 here-string 把反引号当转义符 —— `docs/PLAN.md` 混进 ESC(0x1B) 显示成「mbedded-default-settings」、`docs/PROGRESS.md` 10-22 那行 5 个字符（`\x08` 退格 / `\x07` 响铃）在 HEAD 里躺了一个多月、`.omo/` 归档笔记 15 处；另有一类同源：`WriteAllText` 在替换表达式抛错后仍执行，把 `docs/PROGRESS.md` 清空过两次、`ThemeLight.axaml` + `ThemeDark.axaml` 各一次。**同一个坑曾在 `docs/progress-avalonia-detail.md` 里被文字记录过两次后仍第三次复现**，故从「写文档提醒」升级为机器检查 |
| keybindings | 10.1 | `MainWindow.axaml` 的 `InputGesture` ↔ `MainWindow.axaml.cs` 的 `RegisterKeyBindings` ↔ `MainWindowKeyBindingsTests` 期望清单，三方一致（`Ctrl+,` 与 `Ctrl+OemComma` 归一化） |
| i18n-bindings | 13 | XAML `LocalizedStrings[Key]` 的 key 必须登记在 `MainWindowViewModel.UpdateLocalizedStrings()` 的 keys 数组，且该 key 必须存在于三语 JSON（**双向**） |
| filepicker | 16 | `OpenFilePickerAsync` / `SaveFilePickerAsync` / `OpenFolderPickerAsync` 只允许命中 `CustomFilePickerDialog.SystemBrowse_Click` |
| icons | 8 | `AppIcons.axaml` 的 `x:Key` 必须在 `IconTestViewModel.LoadAllIcons()` 有对应 `Add()` |
| dialog-seam | 20 | ① `new (Compress\|Extract)SettingsWindow(` 的文件与处数必须与 `$DIALOG_SEAM_REGISTRY` 一致（**正反双向**：没登记即失败，登记了却找不到也失败）② 非注释行出现 `CloseAction` / `DialogResult` 即失败 ③ `new (Compress\|Extract)Request` 只允许在 `src/MantisZip.UI.Avalonia/Services/`、`App.CliCompress.cs`、`App.CliExtract.cs` ④ 两个设置窗口构造函数必须含 `ICompressSession` / `IExtractSession` 形参 |
| numericbinding | 22 | 扫全部 `.axaml`：`TextBox` 的 `Text` 绑到数字型属性却没挂 `behaviors:NumericInput.Enabled="True"`（且非只读、无 `Converter`、非禁用）即失败；整数型 `NumericUpDown` 绑 `int/long/short/byte` 却缺 `Classes="intOnly"` 也失败。**事故**：2026-10-28 设置窗口 7 处 `TextBox` 直绑 `int` → 敲字母渲染红色转换异常文本；2026-10-12 同类事故是 `NumericUpDown` 能输入小数 |
| jsonoptions | 23 | `src/` 下（不含 `tests/`）单参数 `JsonSerializer.Deserialize<T>(json)` 即失败 —— 默认 options 区分大小写，键名不匹配时**反序列化「成功」但字段全空**。**事故**：2026-10-28 语言页「翻译贡献者」恒为空（`languages.json` 小写键） |
| settingswiring | 23 | `AppSettings` 每个 public 属性必须在 `src/` 里有运行时消费者（排除设置窗口 VM 自身的读写、允许自身文件内的迁移逻辑）；否则视为**死开关**。豁免表 `$SETTINGS_WIRING_EXEMPT` 每项带原因并**双向核对**（属性删了/接上了都必须从表里删行）。**事故**：`CloseAfterCompress` 从 v0.2.0 存到 2026-10-28，全仓没人读 |
| formatidentity | 23 | ① `src/MantisZip.UI.Avalonia` 里 `ArchiveEngineFactory.GetFormatByExtension(` 只允许出现在 `Models/ArchiveFormatHelper.cs`（其余必须走 `GetFormat` → `ResolveReaderFormat`）；② 该文件必须委派 `ResolveReaderFormat(`；③ `ArchiveEngine.cs` 的 `ResolveReaderFormat` 必须同时含分卷锚定（`TryGetVolumeBase`）与 SFX 探测（`SfxProbe.TryGetPayloadFormat`）；④ `MainWindowViewModel` 必须有 `IsCurrentVolumeSet`，且 `CanAddEntries` / `CanDeleteEntries` 都用它拦截。**事故**：分卷包与 SFX 的格式身份被 `Path.GetExtension` 直判成 `Zip`（默认分支兜底），预览/双击打开/缩略图全报 `Failed to locate the Zip Header`，而引擎路由本身是对的 → 两套事实源（KI-017，2026-11-05 修） |
| buttonstyle | 4 | ① `Dialogs/*.axaml` 与 `Views/SettingsWindow.axaml`（= `ThemeSurfaceBgBrush` 卡片语境）里 `Classes="…"` 按空白切 token 后**含 `ToolbarButton`** 即失败（`ToolbarButtonIcon` / `ToolbarButtonLabel` 不算）；② `src/` 下 `class X : Button` / `class X : ToggleButton` 的文件里找不到 `StyleKeyOverride` 即失败。**事故**：2026-11-12 压缩设置窗 + 设置页共 7 处把工具栏专用的 `ToolbarButton` 挂到卡片里（比输入框高一档、底色是头部灰）；同日 `PlaceholderInsertButton` 漏 `StyleKeyOverride` → 无模板 → 点击完全无响应（`clicks=0`） |
| resourcekeys | 4 | 扫 `src/MantisZip.UI.Avalonia` 下全部 `.axaml`（跳过注释块）里的 `{DynamicResource X}` / `{StaticResource X}`：**X 必须能在 `.axaml` 的 `x:Key` 或 `.cs` 的 `Resources["X"]` / `Resources[k + "Thk"]` 里找到定义**，否则运行时静默取不到值。**事故**：`ThemeBorderLightBrush`（5 处）与 `ThemeTextDisabledBrush`（1 处）**全历史从未定义**——画刷为 null 后边框/分隔线直接消失、提示文字回落默认色，而构建与全部测试长期全绿 |
| inputbg | 4 | ① **正向**：`App.axaml` 必须仍有 `TextBox` / `NumericUpDown` / `AutoCompleteBox` / `MaskedTextBox` 四条 `/template/ ScrollViewer` 透明样式、`TextBox.flush` 压平样式，以及 `TextBox:disabled` 与 `TextBox:not(:pointerover):not(:focus-within):not(:disabled)…` 两条态样式——缺任一即失败（全局 `ScrollViewer` 样式会把模板内滚动宿主涂在 `Border#PART_BorderElement` 之上，盖住输入框底色）。①b **ComboBox 状态色**：`App.axaml` 不得再出现 `ComboBox:pointerover` / `:pressed` / `:disabled` 控件级样式（被 Fluent 模板状态赋值整条盖掉，静默失效），且两份主题字典都必须定义 `ComboBoxBackgroundPointerOver` / `ComboBoxBorderBrushPointerOver` / `ComboBoxBackgroundPressed` / `ComboBoxBorderBrushPressed` / `ComboBoxBackgroundDisabled` / `ComboBoxBorderBrushDisabled` 六个键。② **反向**：`src/` 下 `.axaml` 的 `<TextBox\|NumericUpDown\|ComboBox\|AutoCompleteBox\|MaskedTextBox>` 标签上出现 `Background=` 或 `BorderBrush=` 即失败。豁免表 `$INPUTBG_FILE_EXEMPT` 每项带原因并**双向核对**。**事故**：2026-12-05 issue #86——19 个文件 116 处本地 `Background="{DynamicResource ThemeSurfaceBgBrush}"` 压过样式，浅色主题「可编辑」与「禁用」背景同是 `#FFFFFF`，用户看不出哪个框能输入；坏法零症状（构建/测试/警告全绿），只有肉眼可见。2026-12-08 补 ①b：ComboBox 悬停 / 禁用态一直是 Fluent 内置值，控件级 Style 写了却没生效（同样是零症状） |`AGENTS.md` + `docs/MAINTENANCE.md` 三件事：① 反引号里的路径 token（`a/b/c.ext` 形态，按 `src/MantisZip.UI.Avalonia/` 等前缀展开）必须真实存在 ② 不出现「line + 数字」「第 + 数字 + 行」这类行号硬引用 ③ 正文里的守卫条数与 CI 步数必须等于实际值（GuardCount 由 `Test-Guards` 传入，含本项）。**事故**：AGENTS.md 里写着早已不存在的 `CLAUDE.md`（`git ls-files` 零命中）、守卫条数写「五条」实际 10 条、`UpdateLocalizedStrings()` 的行号漂了 56 行，都没人发现 |

**已知覆盖边界**（别误以为全查了）：

- filepicker 守卫只认上述 3 个 API，规则 16 还禁 `FilePickerFileType` / `IStorageFile` / `TryGetLocalPath()`，这些目前靠人工评审。
- i18n-bindings 只比 `MainWindowViewModel` 的字典（它不是全量加载 JSON），各对话框/面板自持字典的 key 不在范围内。
- dialog-seam 是**文本级**检查：注释按行首 `//` 或 ` *` 放行（追述历史写法可以，真用不行）；`CloseAction` 出现在字符串字面量里会被判失败；它查不出「确认了但载荷少一个字段」这种语义缺口（那要靠载荷测试，见 `ExtractSettingsSeamTests`）。
- dialog-seam 的白名单把 CLI 直通路径（`--compress-quick/-separate/-combined`）算作合法请求构造点：那三条**没有确认对话框**，本来就该直接驱动执行器；改它们时要同步改 `$DIALOG_SEAM_REQUEST_ALLOWED` 与 AGENTS.md 规则 20。
- guards 是文本级扫描，**跨文件重命名、条件编译、多行拼接**都可能漏。
- numericbinding 靠「属性名在 UI 项目里声明为数字类型」推断：属性名重名（不同 VM 各有一个 `Size`）时会按最后一个声明算；`TextBox` 绑的是 `string` 而 VM 内部再 parse 的写法它看不见（那类写法本身也该改）。
- jsonoptions 只查单参数形态；`JsonSerializer.Deserialize(json, new JsonSerializerOptions())` 这种「显式传了个默认 options」它抓不到（靠评审：要传 `JsonDefaults.CaseInsensitive`）。
- settingswiring 的「消费者」是文本出现次数：只要属性名在别的文件里出现过就算接上，所以「读了但读了不用」查不出来；豁免表 `$SETTINGS_WIRING_EXEMPT` 是唯一的人工闸口，新增豁免必须在 reason 里写清原因并同步 `docs/KNOWN_ISSUES.md`。
- formatidentity 只管「UI 有没有绕过单一入口」，查不出 `ResolveReaderFormat` 自己判错（那要靠 `ReaderFormatResolutionTests` 的用例）；也查不出 Core 里新写的直判点（如 `ListEntriesAsync` 的 ISO 判定）——新增格式时仍需补对应 InlineData。
- buttonstyle 是**文本级**检查：① 只看 `Dialogs/` 与 `Views/SettingsWindow.axaml` 两个位置，其它「卡片语境」的新窗口（若将来出现）需要手动加进 `Test-GuardButtonStyle` 的目标表；② 它只判「有没有覆盖 `StyleKeyOverride`」，查不出覆盖成了别的类型（应当 `typeof(Button)`）；③ `Classes` 值用空格切 token，`Classes="{Binding …}"` 这种动态绑定不受检查（本来也不该给按钮挂动态 class）。
- resourcekeys 只查**键有没有定义**，查不出「定义成别的类型」（把 `Thickness` 键用在 `Foreground` 上它看不见）；它也**不扫 C# 侧**的字符串键查找（`TryFindResource("…")` / `Resources.TryGetResource("…")`）——键名是运行时参数，XML 注释里就有示例，文本级静态判断误报率过高，那部分仍靠评审。拼接注入只认 `Resources[k + "后缀"]` 这一形态且后缀表写死（`$RESOURCE_KEY_COMPOSED_SUFFIX`），新增别的拼接方式要同步加后缀。
- inputbg 是**文本级**检查：① 正向只认 `App.axaml` 里那五个选择器字符串存在，查不出「样式写在错误位置」——Avalonia 无 CSS specificity，四条 `/template/ ScrollViewer` 透明样式与 `.flush` 压平样式**必须写在全局 ScrollViewer 样式之后**，顺序错了守卫仍绿、界面退回五态同色；①b 只查键名在不在，查不出「键定义在别的字典 / 被窗口级资源遮蔽」这类解析期问题（那由 `ComboBoxStateSurfaceTests` 的渲染断言兜）；② 反向只扫 `Background=` / `BorderBrush=` 两个属性名，`.cs` 里 `SetValue(BackgroundProperty, …)` 或改模板的写法它看不见；③ 把违规属性写到外层容器（`<Border><TextBox …>`）绕过本守卫——那类写法通常是刻意为之（给整块区域上底色），评审时区分。豁免表 `$INPUTBG_FILE_EXEMPT` 当前为空，别为了过门禁往里加。
- agentsdoc 只认**反引号里**且形如 `a/b/c.ext`（含分隔符 + 已知扩展名）的路径 token：正文里裸写的路径不查；`%LOCALAPPDATA%\…\settings.json` 这类环境变量路径与带通配符的跳过。它查不出「文件还在但内容已过时」（只在 `scripts/verify-repo.ps1` 加的 resourcekeys 守卫这件事，得靠人写进文档）、也查不出「规则描述与实际代码语义不符」。守卫条数只认中文数字一到二十与阿拉伯数字两种写法，超范围会静默跳过（`ConvertFrom-ChineseNumeral` 返回 $null），那时要扩表。

## 5. CI 门禁（`.github/workflows/ci.yml`，共 7 步）

触发：`push` / `pull_request` 到 **`main`、`alpha`、`beta`** 三条分支。
分支角色（2026-10-22 明确）：`alpha` = **新功能分支**（日常新功能开发）；`beta` = **调试除错分支**（缺陷复现 / 修错 / 验证）；`main` = **发版分支**（只在发版合并时前进）。三条都要过门禁 —— 改 CI 配置时记得与 `AGENTS.md`「分支角色」一节同步。

| 步骤 | 防什么 |
|------|--------|
| `-Task version` | 版本号 6 处漂移（AppConstants / csproj / PLAN / PROGRESS / 两个 .iss） |
| `-Task i18n` | 三语 key 缺失/多余/占位符不一致/重复 key |
| `-Task guards` | 上面十二条规则 |
| `dotnet restore -p:WarningsAsErrors=NU1901%3B…` | 已知漏洞依赖（`Directory.Build.props` 开 `NuGetAuditMode=all`，本地只告警） |
| `dotnet format … analyzers --verify-no-changes --severity warn --include src\…` | 产品代码分析器告警（**只圈 `src/`**，tests 存量 xUnit 告警另议） |
| `dotnet build --no-restore -c Release` + `dotnet test …` | 真正编译与用例 |

**已知缺口**：test 带 `--filter "FullyQualifiedName!~SevenZipEngine"`，29 条 7z 用例在 CI 里永不运行（CI 没装 7-Zip）。要补的话：加 choco/7-Zip 安装步骤再删过滤器。

### 5.1 CI 红了怎么判（2026-10-27 定）

**先看栈，再决定「改代码」还是「重跑」。** 拉失败作业日志：

```powershell
# PAT 在 GCM 凭据里（注意必须带 username，`git credential fill` 不带时返回空）
$cred = ("protocol=https`nhost=github.com`nusername=mantis3d`n`n" | git credential-manager get)
$env:GH_TOKEN = (($cred | Select-String '^password=') -replace '^password=','')
$env:LocalAppData = 'F:\Github\MantisZip\.buildout\ghcache'   # 必须：否则 gh 写 run-log 缓存目录被拒
gh run list --repo mantis3d/MantisZip --branch alpha --limit 5
gh run view <run-id> --repo mantis3d/MantisZip --log-failed *> .buildout\logs\ci.log
Get-Content .buildout\logs\ci.log | Select-String '  Failed MantisZip|Test Run Failed|Total tests:'
```

日志行前缀是 `build` + `UNKNOWN STEP` + ISO 时间戳，用 `-replace '^build\tUNKNOWN STEP\t\S+Z '` 剥掉即成人话。作业页详情与 annotations **不含**用例名（只有构建告警），必须走上面这条日志路径。

> 顺带（本沙箱专属，非仓库问题）：`git push` 会因 GCM 的 prompt 脚本起 `sh.exe` 失败而崩成 `couldn't create signal pipe, Win32 error 5` → `fatal: could not read Username for 'https://github.com'`。绕过写法：取到 PAT 后用一次性 header 推 ——
> `git -c "http.https://github.com/.extraheader=AUTHORIZATION: basic <base64('x-access-token:'+PAT)>" push origin <branch>`（base64 由 `[Convert]::ToBase64String` 现算，PAT 不落盘、不写进仓库配置）。

已知三类失败，判据不同，处置也不同：

| 类型 | 判据 | 处置 |
|------|------|------|
| **A. 用例顺序依赖（已根治，防复发）** | 断言失败，`Actual` 里出现 `'gbk' is not a supported encoding name` | 结构上已不可能复发：`ZipEngine` 静态构造器自注册 GBK（`src/MantisZip.Core/Engines/ZipEngine.Open.cs` 类顶部）+ 两个测试程序集各一个 `TestAssemblySetup.cs`（`[ModuleInitializer]`）。**新增任何走 `Encoding.GetEncoding("gbk"/936)` 的 Core 路径，要么复用已注册的类，要么在该类静态构造器里注册**，不要再依赖「谁先跑谁注册」 |
| **B. Avalonia 无头测试竞态（上游缺陷，决定「不动」）** | `[Test Case Cleanup Failure]` + `InvalidOperationException: The calling thread cannot access this object`，栈在 `AvaloniaHeadlessPlatform.Initialize → AppBuilder.SetupUnsafe → HeadlessUnitTestSession.EnsureIsolatedApplication` | **重跑**：`gh run rerun <run-id> --failed`（不要用空提交触发重跑，会污染提交历史）。受害用例是随机的（2026-10-26 挑中 `ResultTreeViewFilterTests.TogglingCompactMode_KeepsFilterApplied`），别顺着用例名去改被测代码 |
| **C. 取消类用例靠墙钟竞速（已根治，防复发）** | 断言失败，`Assert.ThrowsAny() Failure: No exception was thrown`，且被测用例里用 `CancelAfter(<毫秒>)` 或 `Thread.Sleep` 来制造「取消 / 超时」 | 已改成事件驱动（`tests/MantisZip.Tests/Engines/ParallelExtractTests.cs`：等首个条目 `Completed` 再取消，另加一条「token 预先 Cancel」兜底）。**新增取消类用例不要用 `CancelAfter` / `Sleep` 抢时间窗**：Windows 定时器精度约 15 ms，快机器上任务可能先跑完再收到取消请求；触发点必须由被测代码的执行进度决定 |

- B 的上游：`AvaloniaUI/Avalonia#22021`（session 重建期 `s_uiThread` 认领竞态，仍 open）、`#21467`（testhost 死锁）。本仓库 `tests/MantisZip.UI.Avalonia.Tests/TestParallelization.cs` 已有 `DisableTestParallelization = true` 仍会触发，测试内也无自有后台线程 —— 属 session 重建内部竞态。
- **重跑后还红在同一处**（尤其是断言失败）→ 才当回归查。
- **一次红里挂多条**、其中一条是 B 的栈 → 整批可能是连带污染，先整批重跑，别逐条查。
- **频率基线**：2026-10 约 5 次 run 出现 1 次。若变成每 2~3 次必红，改走 ② 等上游补丁后升级 Avalonia（`Avalonia.Headless.XUnit` 须与 UI 项目主版本一致），或 ③ 评估 `AvaloniaTestIsolationLevel.PerAssembly`（整程序集共用一个 `Application`，会漏状态、有假绿风险，需单独评审）。
- **新增 UI 测试不要扩大 B 的窗口**：`Task.Run` / `async void` / `DispatcherTimer` / `ConfigureAwait(false)` / 从后台线程碰 `Dispatcher.UIThread`，都会让竞态更容易命中。
- **发版前必须真绿**：`main` / `alpha` 都没有分支保护（无 required status checks），红 CI 拦不住 push 也拦不住打 tag —— 「红着发版」全靠自觉，发版前确认目标 commit 结论为 success。

## 6. DSH 插件（`tools/dsh-plugin-mantiszip/`）

```powershell
pwsh -File tools\dsh-plugin-mantiszip\install.ps1              # 装到 desktop profile
pwsh -File tools\dsh-plugin-mantiszip\install.ps1 -Profile web # 或指定 profile
pwsh -File tools\dsh-plugin-mantiszip\uninstall.ps1            # 卸载（只移除自己的联接与 patch 段）
node tools\dsh-plugin-mantiszip\test\self-test.mjs             # 五段自检（含一次真实构建）
node tools\dsh-plugin-mantiszip\test\self-test.mjs --skip-build
```

- **改校验逻辑**：只改 `scripts/verify-repo.ps1`，插件不用动。
- **改工具声明**（参数、schema、渲染文案）：改 `index.mjs`，**装完/改完要完全退出并重开 DSH**（profile 只在启动时组合；`cordis.patch.yml` 没变就不用重装）。
- 新增工具时记得同步 `test/self-test.mjs` 里「注册了 N 个工具」的断言——它硬编码数量，加工具不更新会直接挂（2026-10-22 踩过）。
- 插件是零依赖纯 ESM（理由见插件 README），工具定义只能写 dsh-tools 接受的 JSON Schema 子集。

## 7. 反直觉实现（改动前务必先读）

这几处写法**看起来多余，删掉就会复发**，注释也写在代码里：

1. **子进程用 `System.Diagnostics.Process`，不用 `Start-Process`**：`Start-Process -PassThru -RedirectStandardOutput/-RedirectStandardError` 时 `$p.ExitCode` **恒为 `$null`**（`WaitForExit($ms)` / `WaitForExit()` / `Refresh()` / `Get-Process` 都取不到；实测 `cmd /c exit 3` 打印空）。没有退出码就无法判定 `ok`，所以走 `ProcessStartInfo` + `ArgumentList` + 异步读流 + `WaitForExit($BudgetMs)`。
2. **MTP 兜底按配置取程序集**：`Get-TestAssemblyPath -Configuration` 只认 `bin/<配置>/**`，找不到返回 `$null` 让调用方先构建。否则 `-c Release` 时会拿旧 Debug 产物去 `dotnet exec`，测试照样「通过」，测的却是旧二进制。
3. **`target` 字段显式传参（`-TargetName`）**：旧实现靠 PowerShell 动态作用域捕获脚本级 `$Target`，函数一挪或加同名 `param` 就静默变空串。
4. **MTP 兜底不追加任何 dotnet/MSBuild 参数**：`dotnet exec <assembly>` 之后的参数交给测试程序集自己解析，`-nologo` / `-c Release` 会被 xunit 当未知选项。
5. **兜底的触发条件必须三条同时成立**：失败 + 0 条编译诊断 + 输出里没有 `Passed!`/`Failed!`/`Total: N` 汇总行。少任何一条都会掩盖真实失败（编译错误或用例失败不触发）。
6. **主题资源里的 `Thickness` / `CornerRadius` 必须声明成对应类型，不能图省事写成 `<sys:Double>`**：`ThemeLight.axaml` / `ThemeDark.axaml` 里 `DialogPadding`、`BorderRadius` 都曾声明为 `sys:Double`，生产环境只因 `App.Theming.ApplyCompactness()` 启动时用 `Resources["DialogPadding"] = new Thickness(...)`、`Resources["BorderRadius"] = new CornerRadius(...)` 覆盖同键才没炸。任何在 `ApplyCompactness()` **之前**用这两个键的地方（典型是无头测试手工并入主题字典）会直接抛 `InvalidCastException: Unable to cast object of type 'System.Double' to type 'Avalonia.Thickness'`。同理 `SpacingXxsThk`…`SpacingXlThk` 六个变体必须真的以 `<Thickness>` 存在于静态字典（运行时注入只覆盖启动之后）。

## 8. 环境坑（跨机器复现过的）

| 现象 | 原因 / 解法 |
|------|------------|
| `dotnet restore` 报「无法获取 NuGetScratch 锁定文件访问权限 → 无法对 NuGet.Config 进行操作」 | 不是 ACL，是 IDE/MSBuild 常驻节点持锁：`dotnet build-server shutdown` 后立刻恢复。`NUGET_SCRATCH` 对 SDK 10.0.400 无效 |
| `dotnet test` 抛 `Win32Exception (5): 拒绝访问`（`DefaultEngineInvoker.SetParentProcessExitCallback`） | VSTest testhost 打不开父进程句柄 → 走 `-Task test` 的 MTP 兜底（`dotnet exec`）。**不是沙箱专属，用户本机同样复现** |
| CI 里写 `WarningsAsErrors=NU1901;NU1902` 报 `MSB1006: 属性无效` | 分号会被 MSBuild 当多开关，必须写 `%3B` |
| `MSB4018/MSB3491 ... Access to the path 'obj\…' is denied` | DSH workspace-write 沙箱不给子目录写权限，只影响当前 shell；用 `danger-full-access` 或让用户提权 |
| node 子进程 `spawn EPERM` | 沙箱禁止具名管道；同样只在受限沙箱里出现 |
| git 报 `LF will be replaced by CRLF` | 仓库统一 CRLF：索引 LF / 工作区 CRLF（`.gitattributes` + `.editorconfig`）。新增二进制记得加进 `.gitattributes` 的 `binary` 组 |
| 三份 `strings.*.json` 带 BOM | 与 `.editorconfig` 的 `[*.json] charset = utf-8-bom` 一致，**不要**改成无 BOM（规则 13 已在 2026-10-22 改为「UTF-8 with BOM」，此前写的「无 BOM」是过期表述） |
| 改了 `installer*.iss` 本机却没法验证 | 本机没有 ISCC（Inno Setup 编译器），`ci.yml` 也**不编译**安装包——只有 `release.yml` 打 tag 时才 `choco install innosetup` 后编译。所以 `.iss` 的语法/API 错误只能等首次发版暴露；改完至少要人工核对结构（`[Code]` 的 `begin`/`end` 计数、`[CustomMessages]` 中英成对、两个脚本的 AppId 保持一致），必要时在 beta 上推一个测试 tag 验证 |
| 测试里写 `Avalonia.Themes.Fluent.FluentTheme` 报 `CS0234: 命名空间"MantisZip.UI.Avalonia"中不存在类型或命名空间名"Themes"` | 命名空间遮蔽：测试命名空间是 `MantisZip.UI.Avalonia.Tests`，简单名 `Avalonia` 会先解析成 `MantisZip.UI.Avalonia`。新增 `using` 必须写成 `global::Avalonia.Themes.Fluent;`（`Avalonia.Controls.Documents.Run` 同理） |
| 无头测试里改 `TabControl.SelectedIndex` 后拿到的控件 `Bounds` 全是 0 | 页签内容控件在下一轮布局/调度才生成并排布：要循环 `Measure` → `Arrange` → `UpdateLayout()` → `Dispatcher.UIThread.RunJobs()` 数轮。另外被隐藏的分区（`IsEffectivelyVisible == false`，例如「还没有检查结果」时的详情块）里的按钮 `Bounds` 恒为 0，几何断言必须按**有效可见性**过滤，不能用 `IsVisible` |
| `AutoCompleteBox` 里打字没反应（`IsFocused=true` 却收不到字符） | `AutoCompleteBox` 自身不处理文本输入：`Focus()` 它只会把焦点给容器，模板里的 `TextBox` 从未聚焦。必须 `ApplyTemplate()` 后取内部 `TextBox` 再 `Focus()`。另外 **Esc 会被 `AutoCompleteBox` 吞掉**（关自己的下拉），Enter/Esc 处理要挂到内部 `TextBox` 的 `KeyDown`，挂在容器上收不到 |
| 无头截图里 `PathIcon` / `Shapes.Path` 不出现，但 `Border`、`TextBlock` 正常 | 本仓库无头环境 `window.CaptureRenderedFrame()` **不渲染几何图形**（用同屏红块 + ABC + 蓝路径验证过）。面包屑根图标「缺失」曾因此被误判为缺陷；图标/图形类视觉取证必须用真机 `CopyFromScreen` |
| `AutoCompleteBox` 打字时自动选中首个候选，`SelectedItem` 在输入过程中就被设上 | 「选中即提交」不能写 `SelectionChanged`（会输到一半自动导航）；提交挂 `Popup.Child` 的 `PointerPressed`（下拉在按下瞬间就关，`PointerReleased` 收不到）；并关掉 `IsTextCompletionEnabled`（默认 `true`，会把候选剩余部分写进 `Text`，与「每次 `TextChanged` 重建 `ItemsSource`」叠加会写乱输入串） |
| `AutoCompleteBox` 相关界面偶发 `ArgumentOutOfRangeException: Index was out of range`（`ItemsSourceView.GetAt` ← `SelectedItems.GetEnumerator`） | 在 `TextChanged` 里同步替换 `ItemsSource`，与 AutoCompleteBox 自己「关下拉 + 写回 `SelectedItem`」撞车。修法：候选刷新延后到 `DispatcherPriority.Background`（带代次号），换 `ItemsSource` 前先 `SelectedItem = null` |
| `AutoCompleteBox` 打字后下拉不再弹出（延后刷新 `ItemsSource` 之后） | 候选刷新被 `Dispatcher.Post` 到 `Background`，控件自己那次 `TextUpdated` 已经关掉下拉。修法：刷新完显式 `IsDropDownOpen = 有候选 && 仍在编辑 && 文本非空` |
| 地址栏（`PathBreadcrumb`）进出编辑态时整行高度跳变、下方内容跟着位移 | 外壳高度原本由内容决定：段按钮 20px、空路径占位文案 17px + 上下各 8px Margin = 33px、编辑框 20px ⇒ 三种内容三种高度（实测设置页浏览态 43 / 编辑态 30）。修法：内层 `Grid` 钉 `MinHeight=20`（与段按钮、编辑框同高），占位文案去掉上下 Margin；回归用例 `tests/MantisZip.UI.Avalonia.Tests/PathBreadcrumbLayoutTests.cs`（把修复退回会报 `Expected 42 / Actual 30`） |

## 9. 还没做的（有意留白，不是忘了）

- **7-Zip 用例**：CI 装 7-Zip 后去掉 `SevenZipEngine` 过滤。
- **whitespace / style 门禁**：存量约 704 处 / 90 文件（单行 XML 注释被要求拆行）、40 处 IMPORTS 顺序，需要一次性全仓重排的独立提交。
- **覆盖率**：VSTest 走 `--collect` 不通，MTP 要给测试项目加 `Microsoft.Testing.Extensions.CodeCoverage`，涉及测试依赖决策。
- **Dependabot**：`NuGet` + `github-actions` 两条生态。
- **ISCC 干跑**：PR 上编译安装脚本，防 `installer.iss` 语法错误到发版才暴露。
- **文件名模板三处留白**（v0.5.7 计划自认的边界，已登记为 [KI-019 / KI-020 / KI-021](KNOWN_ISSUES.md)）：① `--compress-combined` 不接模板（CLI 合并路径自算名字）；② `{ext}` 对目录源渲染成空串；③ 帮助示例固定写 `.zip`。前两条改行为、第三条改文案，三条都等真实需求或下次重写模板帮助时一并处理。

## 10. 相关文件

| 文件 | 作用 |
|------|------|
| [AGENTS.md](../AGENTS.md) | 每次 session 必读的硬性规则与速查 |
| [scripts/verify-repo.ps1](../scripts/verify-repo.ps1) | 自检逻辑唯一实现 |
| [tools/dsh-plugin-mantiszip/README.md](../tools/dsh-plugin-mantiszip/README.md) | 插件安装、工具 schema、沙箱限制 |
| [.github/workflows/ci.yml](../.github/workflows/ci.yml) | CI 门禁 |
| [.editorconfig](../.editorconfig) / [.gitattributes](../.gitattributes) / [Directory.Build.props](../Directory.Build.props) | 风格基线 / 行尾 / NuGet 审计 |
| [progress-avalonia-detail.md](progress-avalonia-detail.md) | 逐日变更与当时的排障记录（找「为什么」的第二落点） |
| [KNOWN_ISSUES.md](KNOWN_ISSUES.md) | 已知未修问题登记簿（规则 21）：等上游 / 等计划 / 缺决策的条目与复评条件；发版前扫一遍 |