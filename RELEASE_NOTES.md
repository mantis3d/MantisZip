## v0.5.11

### 文件说明 / File Description

MantisZip-0.5.11-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.11-Setup-Offline.exe 是离线安装包。MantisZip-0.5.11-Portable.zip 是便携版，解压即用。MantisZip-0.5.11-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.11-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.11-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.11-Portable.zip is the portable version, extract and run. MantisZip-0.5.11-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**新增 / Features**

- **拖拽解压覆盖层支持多投放区与冲突预览** — 拖压缩包到窗口时，覆盖层主区域会显示目标目录与预览树，参数条带提供「保留完整路径」「扁平解压」「始终加根」「打开解压窗口…」等投放格，悬停某格即可预览对应落点。拖拽压缩包内单个目录时还提供「去根」格，直接把该目录里的内容放到目标位置。
- **Drag-to-extract overlay with multiple drop zones and conflict preview** — while dragging an archive over a window, the main area shows the target folder and a preview tree, while a strip offers "Preserve full path", "Flat", "Always wrap" and "Open Extract dialog…" zones; hovering a zone previews its result, and dragging a single directory also gets a "Strip root" zone that places its contents directly at the destination.

- **拖拽覆盖层可换样式，设置里新增「拖拽」子页签** — 在「设置 → 解压 → 拖拽」里可选择「半透明底板（推荐）」或「加深蒙层」，并集中管理开启拖拽解压与默认保留完整路径。
- **Selectable drag overlay style and a dedicated Drag & Drop settings tab** — under Settings → Extract → Drag & Drop you can choose "Translucent panel (recommended)" or "Darker tint", plus toggle drag extraction and the default Preserve full path.

- **解压设置窗新增「保留完整路径」勾选，子集解压不再提供删原包** — 解压设置页可直接勾选本次解压是否保留完整路径（默认取全局设置、仅本次生效）；拖拽或右键选中条目解压时不再显示「解压后移入回收站」，也不会删除原压缩包。
- **Extract dialog adds Preserve full path and hides archive deletion for subset extracts** — the Extract settings tab now lets you choose whether to keep the full in-archive path for this run (seeded from settings, not written back); extracting selected entries or a drag-and-drop subset no longer offers "move original archive to Recycle Bin" and never deletes the source archive.

- **选中单个目录可在解压窗口按该目录去根** — 拖拽或右键「解压选中项到」选中压缩包内一个目录时，解压窗口的包内根目录下拉会多出「去根（目录名）」一档，效果与拖拽覆盖层的「去根」格一致。
- **Strip a selected directory from the Extract dialog** — when a single in-archive folder is dragged or extracted via "Extract selected items to", the root-folder dropdown gains a "Strip root (folder name)" option that matches the overlay's "Strip root" zone.

**界面 / UI**

- **拖拽覆盖层显示更干净** — 覆盖层文字改用 Skia 抗锯齿绘制，边缘更平滑；遮挡区域改为直接透出上层窗口，不再压暗标注；无效落点隐藏整块面板；参数条带自动贴向距离目标较远的一边。
- **Cleaner drag overlay rendering** — overlay text is now drawn with Skia anti-aliasing, occluded areas become fully transparent holes instead of dark blocks, invalid drop targets hide the whole panel, and the parameter strip snaps to the farther edge of the target window.

**修复 / Fixes**

- **输入框下拉菜单状态色补齐** — 下拉框在悬停、按下与禁用状态下改用与输入框一致的主题底色和边框，深色与浅色主题下都能分辨当前状态。
- **ComboBox state colors now follow the input theme** — hover, pressed and disabled states of combo boxes use the same theme colors and borders as input fields in both light and dark themes.

- **解压设置窗的预设目标路径与面包屑同步** — 拖拽兜底或右键选中项打开解压窗口时，面包屑与目录列表会跟随预设的目标路径，目标尚不存在时回退到最近存在的上级目录。
- **Preset destination stays in sync with the breadcrumb in the Extract dialog** — when the Extract dialog opens from a drag-and-drop fallback or "Extract selected items to", the breadcrumb and folder list follow the preset destination, and a destination that does not exist yet falls back to its nearest existing parent folder.

## v0.5.10

### 文件说明 / File Description

MantisZip-0.5.10-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.10-Setup-Offline.exe 是离线安装包。MantisZip-0.5.10-Portable.zip 是便携版，解压即用。MantisZip-0.5.10-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.10-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.10-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.10-Portable.zip is the portable version, extract and run. MantisZip-0.5.10-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**新增 / Features**

- **目录树新增「注释」节点，7z 自解压包配置也能看** — 带注释的压缩包在目录树根节点上方显示「注释」，点文件后随时可以点回来再看；7z 自解压包（SFX）里的安装配置文本也会一并显示在这里。
- **New "Comment" node in the folder tree, with 7z SFX configs too** — archives with a comment show a "Comment" entry above the root folder so you can return to it after selecting files, and the install config text inside 7z self-extracting (SFX) archives is shown there as well.
- ![打开带注释的 ZIP：左侧目录树根节点上方出现「注释」节点并处于选中态，右侧预览区显示完整注释文本](docs/images/version/v0.5.10/TreeCommentNode.png)

- **命令行新增 `--unattended` 与 `--interactive` 开关** — 任务计划程序与没有控制台的 CI 环境会被判成交互式，显式写 `--unattended` 才保证全程不弹窗；在终端里想逐个确认时反过来写 `--interactive`。
- **New `--unattended` and `--interactive` switches on the command line** — task scheduler and console-less CI environments are treated as interactive, so pass `--unattended` to keep every dialog away; use `--interactive` when you do want to confirm each step in a terminal.

**修复 / Fixes**

- **输入框终于能看出能不能改** — 可编辑、悬停、聚焦、禁用四种状态现在都有肉眼可辨的底色与边框差异，浅色与深色主题都是如此；状态行、地址栏编辑态、侧栏搜索框这类内联输入仍保持无底无框。
- **You can finally tell an input box is editable** — editable, hover, focus and disabled states now differ visibly in both light and dark themes, while inline fields such as status lines, the address-bar editor and the sidebar search keep their borderless look.
- ![UI 测试窗口的输入控件状态矩阵（TextBox 列）：可编辑为近白底加深边框，点入聚焦后边框变为强调色，禁用明显变灰，只读保持无底无框（悬停需鼠标移入查看）](docs/images/version/v0.5.10/InputControlStateMatrix.png)

- **「跳过」数字和提示黄字看得清了** — 进度窗完整档「跳过」卡片的数字与副标题改用深色/高对比的警告文字色（浅色深琥珀、深色亮琥珀），不再和卡片底纹融在一起；批次密码匹配提示与底部跳过摘要同步修正，图标仍保留原黄色。
- **Skipped counts and warning hints are now legible** — in the full progress layout, the skipped card's value and subtitle use a dedicated high-contrast amber text color (dark amber in light theme, bright amber in dark theme) instead of blending into the card fill; the password-matching label and bottom skipped summary are fixed too, while icons keep their original yellow.

- **进度窗完成时「跳过 / 出错 / 覆盖」的统计不再少算** — 逐条目的计数、字节与红黄警告摘要在完成定稿前会全部刷进窗口，不再出现明明跳过了很多文件却显示「跳过 0」，也不会漏掉出错或跳过提示。
- **Progress window counts no longer come up short at completion** — per-entry counts, bytes and error/skip summaries are now all flushed before the completion state freezes, so a run that skipped many files no longer reports "0 skipped" and error or skip warnings are no longer dropped.
- ![完整档完成态：15 个同名文件全部选择「跳过」，跳过卡显示 15 个 / 180 MB，出错与已覆盖均为 0](docs/images/version/v0.5.10/ProgressWindowCompletedSkipped.png)

- **命令行解压后会打开真正装着文件的那一层** — `--extract-here` / `--extract-to-name` / `--extract-smart` / `--extract` 四条路径在勾选「完成后打开文件夹」后生效，`--extract` 弹窗里的这个开关此前勾了没反应；多包批处理仍不打开。
- **The command line opens the layer that actually holds the files** — the four single-archive paths (`--extract-here`, `--extract-to-name`, `--extract-smart`, `--extract`) now honour "open folder when finished", and that switch in the `--extract` dialog used to do nothing; batch runs over several archives still open nothing.

- **无人值守下四种情形不再挂死，脚本能拿到真实退出码** — 损坏包、截断包、加密包缺密码、同名冲突原本都会让命令行永久停住，现在都会自行收尾并返回 0 成功 / 1 失败 / 2 缺密码 / 3 取消，冲突自动改名而不覆盖旧文件。
- **Unattended runs no longer hang on four cases, and scripts get real exit codes** — damaged archives, truncated archives, encrypted archives without a password and name clashes used to hang the command line forever; each now finishes on its own and returns 0 success / 1 failure / 2 password required / 3 cancelled, with clashes renamed instead of overwritten.

- **便携版不再往系统盘写临时文件** — 便携模式下压缩/解压用的临时镜像、删条目暂存、字体与元数据预览过去一律落在系统 `%TEMP%\MantisZip`，现在改到程序目录旁的 `Data\Temp`；临时盘空间预检也跟着看同一个盘，不会再出现「按 C: 判空间、往 D: 写」。
- **The portable build no longer writes temp files to the system drive** — temporary mirrors for compression, staging for deleted entries, and font/metadata preview files used to land in the system `%TEMP%\MantisZip`; in portable mode they now go to `Data\Temp` beside the program, and the free-space check looks at that same drive instead of judging by `C:`.

## v0.5.9

### 文件说明 / File Description

MantisZip-0.5.9-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.9-Setup-Offline.exe 是离线安装包。MantisZip-0.5.9-Portable.zip 是便携版，解压即用。MantisZip-0.5.9-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.9-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.9-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.9-Portable.zip is the portable version, extract and run. MantisZip-0.5.9-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **进度窗口五档全部改成卡片行底纹进度** — 「极简 / 标准 / 详细 / 完整 / 列表」五个档位都用卡片本身的底纹表示进度，不再另设一根独立总进度条；窗口变窄时卡片自动切窄度量（只留标题、字号降一档），不会折行。
- **All five progress layouts now fill the stat cards themselves** — the five layouts (minimal / standard / detailed / full / list) show progress as a fill inside each card instead of a separate overall bar, and cards switch to a narrower metric when the window gets small rather than wrapping.
- ![进度窗口](docs/images/version/v0.5.9/ProgressWindowsNewLayoutDetail.png)
- **列表档的卡片可以直接点了过滤** — 列表档顶部是「已完成 / 跳过 / 出错 / 已覆盖 / 全部」五张可点卡，点「出错」列表只剩失败条目、再点一次回到全部；没有匹配条目时给出空状态提示，而不是一片空白。
- **The cards in list mode are now filters** — the list layout puts five clickable cards (done / skipped / failed / overwritten / all) along the top; clicking "failed" narrows the list to failures and clicking again restores everything, with an empty state when nothing matches.
- ![过滤](docs/images/version/v0.5.9/ProgressWindowsFilter.png)
- **底部信息合并成一条窄条** — 百分比、已用时间、剩余时间与结束后的汇总（生成了几个包、压缩后多大）收进底部同一条里，进度窗口整体少一行。
- **The footer is now a single bar** — percentage, elapsed time, remaining time and the end-of-run summary (how many archives were made and their size) share one narrow bar, so the window is one row shorter.

**修复 / Fixes**

- **压缩时被跳过的文件现在会出现在统计里** — 遇到文件被占用、选择「跳过后继续」时，摘要里列出了被跳过的文件，统计区却完全没有这一项；现在有真实的跳过条数。
- **Files skipped during compression now show up in the stats** — after choosing "skip and continue" for a locked file, the summary listed it but the stats area had no such figure; the real skipped count is now shown.
- **切换档位后窗口会自己长高** — 手动把进度窗口拖小过之后，再切到卡片更多的档位时窗口高度会跟不上、底部按钮被裁掉；现在高度会跟随内容。
- **The progress window grows with its content again** — after manually shrinking the window, switching to a layout with more cards used to clip the bottom buttons; the height now follows the content.
- **工具栏图标在禁用时也会变淡** — 没有打开压缩包时，工具栏按钮的文字会变淡但图标仍是正常颜色，现在两者一起变淡。
- **Disabled toolbar icons now fade with their labels** — with no archive open the button labels dimmed while the icons stayed at full colour; both now fade together.
- **加密包缺密码或密码错误时提示更稳定** — 以前偶发把一句底层解压错误直接抛给用户，现在统一提示「密码错误」。
- **A missing or wrong password on an encrypted archive reports consistently** — a low-level decompression error occasionally surfaced instead; it now always says the password is wrong.
- **AES 加密包的密码校验不再误判** — 压缩包第一个条目是文件夹时，之前的版本会始终提示密码错误；损坏的包现在提示「压缩包损坏」而不是反复要求重输密码。
- **Password checks on AES archives are no longer wrong** — archives whose first entry is a folder used to always report a wrong password, and damaged archives now say the archive is damaged instead of asking for the password again.

## v0.5.8

### 文件说明 / File Description

MantisZip-0.5.8-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.8-Setup-Offline.exe 是离线安装包。MantisZip-0.5.8-Portable.zip 是便携版，解压即用。MantisZip-0.5.8-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.8-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.8-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.8-Portable.zip is the portable version, extract and run. MantisZip-0.5.8-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **压缩与解压都能指定「包内根目录」了** — 两个设置窗都提供「保持原样 / 智能去根 / 智能加根 / 始终加根」四档，当前不适用的档位会从下拉里移除并说明原因，右侧预览树实时显示最终结构。根目录名默认 `{parent}`，支持 `{name}` `{parent}` `{date}` `{datetime}` `{archive}` 五个占位符并可存为预设，留空则沿用压缩包文件名。
- **A root folder policy for both compression and extraction** — both windows offer four choices (leave as is / smart strip / smart wrap / always wrap), an inapplicable choice is removed from the list with a note, and the preview tree shows the resulting structure. Root names default to `{parent}`, accept the `{name}` `{parent}` `{date}` `{datetime}` `{archive}` placeholders, can be saved as presets, and fall back to the archive name when empty.
- ![压缩设置窗「压缩设置」页的「包内根目录」卡：选「始终加根」时同一行出现「根目录名」输入框，右侧预览树显示最终结构](docs/images/version/v0.5.8/CompressRootFolder.png)
- ![解压设置窗「压缩包顶层目录」：四档与压缩端一致，右侧预览树显示解压后的层级](docs/images/version/v0.5.8/ExtractRootFolder.png)
- ![根目录名填 `{name}_{date}` 时，示例行与预览树根节点同步显示本批会用的根名](docs/images/version/v0.5.8/RootNameTemplate.png)

- **「智能解压」可以选择加根还是去根了** — 设置 → 解压 新增两档：「智能加根」（默认，与以前逐型一致）与「智能去根」（去掉包内唯一顶层目录，散装与多根包原地平铺），工具栏、右键菜单与双击关联共用这一项。完成后的状态栏文案也按实际动作显示「已添加 / 已去除 / 未改动」。
- **Smart extract can add or strip the top folder** — Settings → Extraction gains two choices: the default "smart-add" behaves exactly as before, while "smart-remove" drops the lone top folder (loose and multi-root archives land where they are); the toolbar, context menu and double-click association all share the setting. The status message now reports the real outcome: added, removed or unchanged.

- **解压设置窗重新分了工** — 默认目标目录改为压缩包所在目录，包名那一层交给「压缩包顶层目录」；冲突策略、完成后行为与顶层目录搬到新的「解压设置」页，「输出设置」页只剩「解压到哪」。与面包屑重复的整条路径输入框已去掉，右键「解压选中项到…」与拖拽解压也统一传父目录，不再多套一层包名。
- **The extraction window now splits its options across two pages** — it defaults to the folder the archive sits in, with the archive-name level handled by the top-folder policy, and the conflict policy, after-extraction behaviour and top folder moved to a new "Extraction" tab. The duplicated full-path box is gone, and right-click "Extract selected to…" plus drag-and-drop now pass the parent folder instead of adding an extra layer.
- ![解压设置窗「解压设置」页：文件冲突策略、完成后行为与「压缩包顶层目录」都搬到了这里，与压缩端「压缩设置」页同构](docs/images/version/v0.5.8/ExtractOptionsPage.png)

- **面包屑地址栏多项增强** — 长路径改为按可用宽度自适应折叠（不再硬限 6 段），带下划线的文件夹名不再被当成菜单助记符吞掉，输入尚不存在的目录会询问是否现在创建。
- **Address bar improvements** — long paths now fold by available width instead of a fixed segment cap, folder names with underscores show verbatim, and typing a folder that does not exist yet asks whether to create it.
- ![面包屑询问框：该文件夹尚不存在，是否现在创建](docs/images/version/v0.5.8/BreadcrumbCreateFolder.png)

**新增 / Features**

- **四项密码默认值都能记住并改动了** — 设置 → 密码 新增「密码默认值」卡片，可设定默认密码模式、是否默认勾选「自动生成规则」与「更新匹配规则」、密码对话框是否默认勾选「永久保存到密码库」。默认值与改动前完全一致，窗内临时改动只对本次生效。
- **Four password defaults are now configurable** — Settings → Password gains a "Password Defaults" card covering the default password mode, whether the auto-generate and update-rules options start checked, and whether the password dialog pre-checks "save permanently". Defaults match the previous behaviour, and in-window changes apply only to that run.
- ![设置 → 密码 的「密码默认值」卡片：密码模式下拉与三个默认勾选项](docs/images/version/v0.5.8/PasswordDefaults.png)

**修复 / Fixes**

- **AES 加密现在支持中文等非 ASCII 密码** — 压缩 ZIP + AES 时先用占位密码压出包、再在字节层换成真实密钥；解压会依次尝试 UTF-8、系统 ANSI、GBK、GB18030 四种编码，GBK 中文密码的 WinZip AES 包不再被判「密码错误」。传统 ZipCrypto 与分卷压缩无法这样替换密钥，会给出明确提示。
- **AES encryption now supports non-ASCII passwords** — ZIP + AES archives are created with a placeholder password whose key is then swapped at the byte level, and extraction tries UTF-8, the system ANSI code page, GBK and GB18030 in turn, so WinZip AES archives made with a GBK Chinese password no longer report a wrong password. Legacy ZipCrypto and split volumes cannot be re-keyed this way and show a clear message instead.

## v0.5.7

### 文件说明 / File Description

MantisZip-0.5.7-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.7-Setup-Offline.exe 是离线安装包。MantisZip-0.5.7-Portable.zip 是便携版，解压即用。MantisZip-0.5.7-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.7-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.7-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.7-Portable.zip is the portable version, extract and run. MantisZip-0.5.7-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **进度窗口的「冲突时:」下拉，运行中改了就生效** — 解压 / 压缩运行时，进度窗口信息区首行右侧出现「冲突时:」下拉：解压 6 档（每次询问 / 覆盖 / 覆盖较旧 / 覆盖较小 / 重命名 / 跳过）、压缩 5 档（每次询问 / 覆盖 / 添加 / 重命名 / 跳过）。改动只影响之后遇到的冲突，不必取消重来；冲突弹窗里勾「应用到全部」会反向刷新下拉，两边始终一致。7z 固实包例外：落点在开始解压前就已定案，进入解码阶段后下拉变灰并说明原因。
- **A conflict policy you can change mid-run** — the progress window shows an "On conflict:" dropdown while extracting or compressing: six options for extraction (ask / overwrite / overwrite if older / overwrite if smaller / rename / skip) and five for compression (ask / overwrite / add / rename / skip). A change affects only the conflicts after it, so there is no need to cancel and restart. Solid 7z archives are the exception: their plan is fixed before decoding starts, so the dropdown greys out with a note saying why.
- ![进度窗口信息区首行右侧的「冲突时:」下拉，与「精简 / 标准 / 完整」密度选择同排](docs/images/version/v0.5.7/ProgressConflictPolicy.png)
- **压缩包名可以按模板自动生成了** — 压缩设置里新增「文件名模板」，用占位符拼包名：`{name}` 源文件名、`{ext}` 源扩展名、`{parent}` 上级目录名、`{date}` / `{datetime}` 日期时间、`{seq}` 序号（`{seq:0000}` 补四位）、`{name:auto}` 按源数量自动取名。格式扩展名自动补，预览树里看到的包名就是最终包名；模板留空则行为与之前完全一致。右侧 `?` 有完整说明，常用模板可「存为预设」，设置页还能为三种入口分别设默认值。
- **Name your archives with a template** — compose the archive name from placeholders: `{name}` source file name, `{ext}` source extension, `{parent}` parent folder name, `{date}` / `{datetime}` date and time, `{seq}` a sequence number (`{seq:0000}` zero-padded), and `{name:auto}` which picks a name based on how many sources there are. The format extension is appended automatically, the preview tree shows the final name, and an empty template keeps the previous behaviour. The `?` button opens the reference, and templates can be saved as presets.
- ![压缩设置「文件名模板」：占位符按钮与预设下拉都在模板输入行里，下方是输出文件名，扩展名由格式自动补](docs/images/version/v0.5.7/FileNameTemplate.png)
- **文件名模板可以一键插入占位符** — 模板输入框右侧新增「插入占位符」按钮，点开列出全部 8 个占位符及各自一句说明（`{name}` / `{name:auto}` / `{ext}` / `{parent}` / `{date}` / `{datetime}` / `{seq}` / `{seq:0000}`），点其中一项即插到光标处（有选区则替换选区、输入框还没聚焦过就接着末尾写）。压缩设置窗的模板框与设置页的三行默认值各有一个，不必再手敲占位符。
- **Insert placeholders into a file name template with one click** — a "Insert placeholder" button sits beside the template field: it lists all eight placeholders with a one-line description each (`{name}`, `{name:auto}`, `{ext}`, `{parent}`, `{date}`, `{datetime}`, `{seq}`, `{seq:0000}`), and picking one inserts it at the caret (replacing the selection if there is one, or appending when the field has never been focused). The compression window's template field and the three defaults on the settings page each have their own button, so there is no need to type the placeholders by hand.
- ![压缩设置「插入占位符」：点开列出 8 个占位符，点选即插到光标处](docs/images/version/v0.5.7/InsertPlaceholder.png)

**修复 / Fixes**

- **安装时选的语言和主题现在真的生效了** — 安装向导里选的语言与深浅色主题此前根本没有落到程序里，无论选什么都按浅色中文启动（装好后再去设置里改才会记住）。现在向导的选择会在首次启动时应用并保存下来。
- **The language and theme you pick in the installer now actually apply** — the choices made in the setup wizard never made it into the app, so it always started in light theme and Chinese no matter what was selected (changing them in settings afterwards did work). The wizard's choices are now applied on first launch and saved.
- **带调色板的 ICO 打不开、动画 WebP 预览卡顿（issue #89）** — ① 低色深（1 / 4 / 8 位）ICO 的像素起始偏移漏算了调色板长度，整帧解不出来、预览直接报不支持；② 动画 WebP 改为链式增量解码并直写位图，26 帧的文件从 7.9 秒降到 0.4 秒左右，帧数超过 600 或像素总量超过 192 MB 时只显示首帧并在画面上说明原因。
- **Palette ICOs failed to open and animated WebP previews crawled (issue #89)** — palette-based ICO frames (1 / 4 / 8-bit) computed the pixel offset without the palette size, so the frame never decoded and the preview reported the file as unsupported; animated WebP now decodes frames incrementally straight into bitmaps, cutting a 26-frame file from 7.9 s to about 0.4 s, and files over 600 frames or 192 MB of pixels show only the first frame with an on-screen explanation.
- ![带调色板的 ICO 帧已能正常预览：选中 Test_02.ico，右侧元数据与图标都显示出来了](docs/images/version/v0.5.7/Issue89Preview.png)
- **「解压到此处」「解压到同一文件夹」「智能解压」不再无视冲突设置** — 这三条原地解压路径此前调用引擎时不传任何选项，引擎一律按覆盖处理，用户选了「每次询问」或「跳过」也照旧静默覆盖同名文件（KI-012，数据丢失级）。现在三条路径都带上默认策略与询问弹窗，进度窗口里也有「冲突时:」下拉，与其他解压入口完全一致。
- **"Extract here", "extract to folder" and smart extract no longer ignore your conflict settings** — those three in-place paths called the engine without any options, and the engine treats "no settings" as overwrite, silently replacing files of the same name even when "ask every time" or "skip" was configured (tracked as KI-012, a data-loss class issue). All three now pass the default policy and the ask dialog, and their progress window shows the same "On conflict:" dropdown as every other extraction entry point.
- **右键菜单用一次就消失（issue #80）** — 启用「动态菜单」后右键压缩或解压一次，MantisZip 菜单项会永久消失。现在菜单组件自己上报「菜单确实画出来了」的心跳，一旦失效就自动回退到静态菜单，不会再出现「既没有动态菜单、也没有兜底」的两头空。
- **The context menu no longer disappears after one use (issue #80)** — with the dynamic menu enabled, using MantisZip once from the right-click menu made the entry vanish for good. The menu component now reports its own "menu was drawn" heartbeat and falls back to the static menu when it stops, so the two can no longer cancel each other out.
- **规则名与内置过滤预设名现在跟随界面语言** — 「设置 → 加速」的自适应规则名，以及压缩 / 解压设置里「文件过滤」内置预设的名字（仅图片、大文件、本月修改等），此前都写死成中文，切到英文或繁中界面仍是中文。现在两处都随界面语言切换；你自己改过名的规则、自己存的预设照原样显示，不会被翻译。
- **Rule names and built-in filter presets now follow the interface language** — the adaptive rule names under Settings → Speed, and the built-in file-filter presets in the compression / extraction windows (Images only, Large files, Modified this month, …) were hard-coded Chinese and stayed Chinese on the English and Traditional Chinese interface. Both now follow the interface language; rules you renamed yourself and presets you saved keep exactly the text you typed.
- **「恢复默认」现在真的恢复出厂规则** — 自适应规则的「恢复默认」按钮此前只是把现有规则全部禁用，点完拿到一片空列表。现在会重建出厂六类规则（你自己添加的规则会被清掉，所以先弹确认框）。
- **"Restore defaults" now actually restores the factory rules** — the button used to just disable every existing adaptive rule, leaving an empty list. It now rebuilds the six factory rules, asking for confirmation first because the rules you added yourself are cleared.

**变更 / Changes**

- **压缩窗口的「输出方式」从三个选项简化成一个开关** — 「合并（按公共父目录名）」算出的包名与模板的 `{name:auto}` 完全相同，于是只保留一个「每个文件/文件夹各自成一个压缩包」开关：不勾压成一个包，勾上则每个源各自出包。跨盘符多选时不再弹提示，输出目录留空由你自己选。
- **The output mode in the compression window is now a single switch** — the combined option only re-derived a name that the file name template's `{name:auto}` produces anyway, so it is gone; a single "each file/folder gets its own archive" checkbox now covers both cases (off = one archive, on = one archive per source). Multi-source selections that span drives simply leave the output folder empty for you to pick, with no separate notice.
- **压缩窗口「输出设置」页不再拥挤** — 该页的目录选择器是唯一能伸缩的控件，却被四张常驻卡挤到只剩几十像素。现在把「文件冲突策略」和「压缩完成后打开输出目录」移入「压缩设置」页合成一张卡，两项取值与行为都不变（运行中仍可在进度窗口临时改），输出页只留「放在哪、叫什么」。
- **The output tab of the compression window is no longer cramped** — the folder picker on that tab was the only control that could give up height, so four fixed cards squeezed it down to a few dozen pixels. The conflict policy and "open the output folder when done" now live together on the compression tab; both keep the same values and behaviour (still adjustable mid-run), and the output tab is left with just "where the archive goes and what it is called".
- **动态右键菜单改为实验开关，默认关闭** — 默认使用静态级联菜单，不依赖资源管理器加载 .NET 组件。想用带文件名标签的动态菜单可在「设置 → 右键菜单」打开，失败会自动回退；同一页的「安装 / 应用」也不再重启资源管理器。
- **The dynamic context menu is now an experimental opt-in, off by default** — the default is the static cascade menu, which doesn't rely on Explorer loading a .NET component. The dynamic menu with file-name labels can be enabled in Settings → Context menu and falls back automatically if it fails; "Install / Apply" on that page no longer restarts Explorer either.
- **新装自带默认命名模板与两条预设** — 全新安装（或设置文件缺失、损坏读不出来）时，压缩对话框的模板框预填 `{name:auto}`，预设下拉自带「Auto Name」与「Name & Date」两条，不再是一片空。已有 `settings.json` 的用户不受影响。
- **New installs start with a default file name template and two presets** — on a fresh install (or when the settings file is missing or unreadable) the compression dialog's template field already holds `{name:auto}` and the preset dropdown carries "Auto Name" and "Name & Date" instead of being empty. Existing settings files are left untouched.
- **「保留源文件扩展名」开关移除** — 它只对分别压缩生效，模板非空时更是被完全忽略。现在分别压缩一律去掉源扩展名（`hello.txt` → `hello.zip`），要保留就在模板里写 `{ext}`。
- **The "keep source file extension" switch is gone** — it only applied to separate compression and was ignored outright whenever a template was set. Separate compression now always drops the source extension (`hello.txt` → `hello.zip`); write `{ext}` in the template to keep it.

## v0.5.6

### 文件说明 / File Description

MantisZip-0.5.6-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.6-Setup-Offline.exe 是离线安装包。MantisZip-0.5.6-Portable.zip 是便携版，解压即用。MantisZip-0.5.6-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.6-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.6-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.6-Portable.zip is the portable version, extract and run. MantisZip-0.5.6-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **文件列表三种查看方式** — 列表工具栏新增布局切换按钮，在「详情（原来的表格）/ 平铺（卡片流）/ 内容行（大卡片 + 名称与大小、压缩率、修改日期）」之间循环，选择记进设置、下次打开保持。平铺与内容行模式下，图片显示真实缩略图（不放大、不拉伸）、`.ico` 取图标里最清晰的那一帧（宁可缩小不放大：有 256 帧就用 256）、`.svg` 按卡片尺寸重新渲染（矢量重绘，不是小图放大）、文本类显示前 150 个字符的文字卡、其余文件显示系统大图标（Windows 取 256px 档，按 96px 显示）兜底；右键菜单、拖拽到资源管理器、双击进入目录、`Enter` 打开都与表格模式一致
- **Three ways to view the file list** — a new toolbar button cycles the list between details (the original grid), tiles (a card flow) and content rows (large card plus name, sizes, ratio and modified date); the choice is saved and restored. In tile and content modes, images show a real thumbnail (never upscaled or stretched), `.ico` uses the sharpest frame available (downscale a big frame rather than upscale a small one: a 256 px frame wins over a 16 px one), `.svg` is re-rendered at card size (a vector redraw, not an upscaled small bitmap), text files show a card with their first 150 characters, and everything else falls back to its system icon at large size (the 256 px shell frame, drawn at 96 px); the context menu, dragging to Explorer, double-click to enter a folder and `Enter` to open all behave exactly as in the grid
- ![平铺布局：图片显示缩略图、文本显示文字卡](docs/images/version/v0.5.6/ListTileLayout.png)
- ![内容行布局：大卡片 + 名称与元数据](docs/images/version/v0.5.6/ListContentLayout.png)
- **压缩包里的 .ico 显示自己的图标** — 此前列表里所有 `.ico` 都是通用图标，现在会从包里读出该文件、挑最接近 16×16 的那一帧显示（列表先显示通用图标、随后异步替换，不拖慢打开速度，单个包最多处理 20 个）
- **.ico files show their own icon** — previously every `.ico` in the list used the generic icon; now the file is read from the archive and its frame closest to 16×16 is displayed (the list shows the generic icon first and swaps asynchronously, so opening stays fast, at most 20 per archive)
- **复选框多选与批量删除** — 列表工具栏可切到复选框模式（默认关闭，开关记进设置）：每行前面出现复选框，勾选状态跨滚动、跨切目录保持，状态栏右侧显示「已选 N 项 · 共 X」；右键菜单补「全选可见 / 反选 / 清空勾选」。勾选多项后删除**只弹一次确认**（文案带条目数与总大小），删完列表刷新、勾选态自动清空。选区（蓝底高亮）与勾选是两套独立状态：先用 Ctrl/Shift 选好几行，再点其中任意一行的复选框，这几行会一起勾上 / 一起取消。关闭复选框模式时行为与以前完全一致（仍是 Ctrl/Shift 多选）
- **Checkbox selection and batch delete** — the list toolbar can switch to checkbox mode (off by default, the choice is saved): every row gets a checkbox, checked state survives scrolling and folder changes, and the status bar shows "N selected · X total"; the context menu gains select-all-visible, invert and clear. Deleting several checked entries asks for confirmation **once** (with the count and total size), then refreshes the list and clears the checkboxes. Row selection (the blue highlight) and the checkboxes are independent: highlight several rows with Ctrl/Shift, then click the checkbox of any one of them and the whole group is checked or cleared together. With checkbox mode off, everything works exactly as before (Ctrl/Shift multi-select)
- ![勾选跨目录保持：根目录勾 2 项、子目录勾 1 项后回到根目录仍显示「已选 3 项」](docs/images/version/v0.5.6/CheckboxCrossFolder.png)
- ![批量删除：勾选 3 项只弹一次确认](docs/images/version/v0.5.6/CheckboxBatchDelete.png)
- **卡片视图也能勾选，Shift 连选 / Ctrl 增减** — 平铺与内容行两种布局同样显示复选框（跟随工具栏的复选框模式开关），点整张卡片即勾选 / 取消，勾选跨布局、跨目录保持；新增快捷多选：**Shift + 点击**从上次点击的行连选到当前行（只加不减），**Ctrl + 点击**逐项增减
- **Checkboxes in card views, with Shift range and Ctrl toggle** — tile and content layouts now show the same checkboxes (following the toolbar's checkbox-mode switch); clicking anywhere on a card toggles it, and checked state survives layout and folder changes. Two new shortcuts: **Shift + click** checks everything from the previously clicked row up to the current one (never unchecks), **Ctrl + click** toggles a single row
- ![卡片视图的复选框与 Shift 连选：勾选 4 项后状态栏显示「已选 4 项 · 共 44 B」](docs/images/version/v0.5.6/CardViewCheckbox.png)
- **「视图」菜单可直接指定列表布局** — 新增「列表布局」子菜单（详情 / 平铺 / 内容行三选一，当前布局打勾）与「复选框多选」开关，不必再用工具栏按钮循环切换
- **The View menu can pick a list layout directly** — a new "List Layout" submenu (details, tiles or content rows, with the current one ticked) plus a "Checkbox Selection" switch, so you no longer have to cycle through the toolbar button
- **压缩设置窗的预览树显示实时计数** — 后台扫描目录期间，树会一边扫描一边长出条目（约每 0.8 秒上新一批），根节点标题从静态的「加载中…」变成「加载中 N 个文件，X」并每半秒刷新，扫完自动切到真实统计；被文件过滤排除的条目不计数、也不会出现在渐进的树里
- **The compression window's preview tree counts as it scans** — while the folder scan runs in the background, the tree now fills itself in as it goes (a fresh batch roughly every 0.8 s) and the root node reads "Loading N files, X", refreshing twice a second instead of showing a static "Loading…", then switching to the real totals when the scan finishes; entries excluded by the file filter are neither counted nor drawn
- **缩略图卡片可调外观** — 「设置 → 外观 → 缩略图」可调三项，改完立刻生效不用重启：卡片外边框（默认关闭，白底图贴在浅色背景上时用来看清边界）、透明图是否垫一层纯色底（默认保留透明，垫色可自选）、缩略图尺寸三档 96 / 128 / 160 px
- **Adjustable thumbnail cards** — Settings → Appearance → Thumbnails exposes three options that apply immediately: a card border (off by default, handy for white-background images on light surfaces), whether transparent images get a solid backdrop (transparency is kept by default; the backdrop colour is pickable), and the thumbnail size in three steps (96 / 128 / 160 px)
- ![设置 → 外观 → 缩略图：外边框 / 垫底色 / 尺寸三档](docs/images/version/v0.5.6/ThumbnailCardSettings.png)
- **「默认显示密码」覆盖所有密码框** — 设置里的这个开关现在也决定打开/解压密码对话框、压缩设置的密码与确认密码框、密码库编辑框和已匹配密码提示的初始状态；仍可用 👁 按钮临时切换，出厂默认关闭
- **"Reveal password by default" now covers every password field** — the switch in Settings also sets the initial state of the open/extract password dialog, both password fields in the compress window, the vault editor and the matched-password hint; the 👁 button still toggles it and it stays off by default

**修复 / Fixes**

- **加密文件名的压缩包智能解压不再静默失败** — 用 `7z -mhe`（加密文件名）生成的 7z 或 RAR，右键「智能解压到此处」或命令行 `--extract-smart` 此前什么都不发生：没有进度窗、也没有密码框，进程直接退出。现在会正常弹出密码框，输对后继续解压；密码库里已保存的密码同样生效。

- **Smart extract no longer fails silently on archives with encrypted file names** — a 7z created with `7z -mhe` (encrypted file names) or a RAR with encrypted names used to do nothing at all from the "Smart extract here" context menu or `--extract-smart`: no progress window, no password prompt, the process just exited. It now asks for the password and carries on; passwords already saved in the password manager work too.

- **分卷包与自解压 exe 的预览恢复正常** — `.001` / `.z01` / `.r00` / `.part1.rar` 分卷包和自解压 exe 里的文件，此前双击只会报「找不到 Zip 头」，也不出内容缩略图；现在预览、双击打开都正常。分卷包仍不能在应用内增删文件。

- **Split sets and self-extracting exes preview correctly again** — files inside `.001` / `.z01` / `.r00` / `.part1.rar` sets and self-extracting exes used to fail with a "Zip header not found" error instead of opening, and showed no content thumbnails; both work now. Split sets remain read-only for adding or removing files.

- **应用内添加 / 删除条目、编辑注释后不再弹出「已被替换」横幅** — 此前这些操作会把应用自己刚写出的压缩包误判成外部替换，列表停在旧内容、只能重新打开；现在会自动刷新，删光所有条目则直接关闭压缩包并提示。压缩包真被外部替换时横幅照旧出现，并且可以直接按 F5 从磁盘重读。

- **Adding or removing entries and editing the comment no longer trips the "replaced" banner** — the app used to mistake its own freshly written archive for an outside replacement, leaving the list stale until you reopened it; it now refreshes automatically, and deleting every entry closes the archive with a note. The banner still appears when another program really replaces the file, and F5 now reloads it from disk.

- **`.reg` 与 UTF-16 文本文件恢复预览** — regedit 导出的 `.reg`、记事本「Unicode」保存的文本此前一律显示「暂不支持预览此文件格式」，现在按文本正常显示，状态栏与编码菜单会标出「检测到: utf-16」。

- **`.reg` and UTF-16 text files preview again** — regedit exports and text saved as "Unicode" in Notepad used to show "preview is not supported for this file format"; they now display as text, with the detected `utf-16` shown in the status bar and encoding menu.

**性能 / Performance**

- **加密 7z 解压快了几十倍** — 带密码的 7z（含 `.001` 分卷包）此前逐个文件解、每个文件都要重新解一遍整块数据，48 MB / 309 个文件要跑几分钟；现在整包一次解码，同样的包约 3 秒，与 Bandizip 同量级。选中部分文件解压同样受益。

- **Password-protected 7z extraction is now many times faster** — a password-protected 7z (including `.001` split sets) used to be unpacked one file at a time, re-decoding the whole solid block for every file, so 48 MB across 309 files took minutes; the archive is now decoded in one pass, about 3 seconds for the same set — on par with Bandizip. Extracting only selected files benefits as well.

- **7z 两段式解压的进度不再先走满** — 固实包会把整块条目一次性解码到暂存、再从暂存逐条搬到最终位置；进度条现在分成两段：解码期间只走到一半，新增的「暂存」统计卡显示已解码、还没落地的条目数与大小，搬运时该卡递减、「已处理」递增，不会再出现进度条先满、状态卡片长时间不动。进度推进也从「按条目数均分」改成按文件大小加权（小文件不再嗖嗖涨、大文件不会解到 99% 还只挪一格），落地阶段仍按条目数推进（同盘改名只与条目数有关）。只影响未加密 7z 的批量解压，ZIP / RAR / 单条目解压不变

- **Two-step 7z extraction no longer shows a bar that jumps to 100 %** — a solid archive decodes all its entries into staging in one go and then moves them into place one by one; the bar now fills only to the halfway point while decoding, a new "staged" stat card reports how many entries are decoded but not yet moved (and counts down as they land) while "processed" grows on every move, so the bar no longer hits 100 % while the cards sit still. Progress also advances in proportion to file size instead of merely counting entries — small files no longer race ahead while a big one barely moves — with the staging-to-destination step still advancing per entry (a same-volume rename costs one operation per entry). Only affects bulk extraction from unencrypted 7z archives; ZIP, RAR and single-entry extraction are unchanged

## v0.5.5

### 文件说明 / File Description

MantisZip-0.5.5-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.5-Setup-Offline.exe 是离线安装包。MantisZip-0.5.5-Portable.zip 是便携版，解压即用。MantisZip-0.5.5-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.5-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.5-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.5-Portable.zip is the portable version, extract and run. MantisZip-0.5.5-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **地址栏改成资源管理器式面包屑** — 主窗口压缩包内的路径栏、文件选择器的地址栏、快速路径栏三处现在统一为分段面包屑（`E: › AI › IndexTTS2-SonicVale`），点任意祖先段直接跳转；点当前段或末尾空白进入编辑（`Ctrl+L` 也可以），`Enter` 提交、`Esc` 或点别处还原。盘符段可点回盘根 `E:\`；分隔符换成箭头图标；进入编辑时自动在末尾补上 `\`（压缩包内路径补 `/`），直接敲子目录名就行，不用先自己打分隔符；输入时弹出的候选路径点一下即跳转。编辑态与浏览态高度一致（此前进出编辑态整行会跳 13px），地址栏也有了底色与边框，浅色/深色主题下都能看出这是一块可输入的导航区
- **Address bars became Explorer-style breadcrumbs** — the in-archive path bar, the file picker's address bar and the quick-path bar are now one segmented breadcrumb (`E: › AI › IndexTTS2-SonicVale`); click any ancestor segment to jump, click the current segment or the empty space after it to edit (`Ctrl+L` works too), with `Enter` to submit and `Esc` or clicking elsewhere to revert. The drive segment now jumps back to the drive root `E:\`, separators are arrow icons, entering edit mode pre-fills the trailing `\` (or `/` inside an archive) so you can type a subfolder name straight away, and clicking a path suggestion navigates immediately. Edit and browse modes are exactly the same height now (previously the whole row jumped 13 px), and the bar has its own background and border so it reads as an input field in both themes

- ![资源管理器式面包屑：主窗口压缩包内路径栏与文件选择器地址栏的分段显示](docs/images/version/v0.5.5/BreadcrumbAddressBar.png)
- **设置窗口里选文件/目录不再弹窗** — 压缩设置窗改为六个页签（输出设置 / 添加文件 / 压缩设置 / 密码 / 注释 / 文件过滤），解压设置窗改为四个页签（输出设置 / 添加压缩包 / 文件过滤 / 加速）；「添加文件」「输出目录」「添加压缩包」「解压到」都直接内嵌选择器，不再弹一个模态窗口选完再回来。单击条目＝选中（文件和文件夹都可以），双击文件夹＝进入，两侧的已选清单与选择器实时同步；「高级模式」开关可切成跨目录累积勾选，切回简单模式则只保留当前目录的选中项。文件列表会随窗口高度弹性撑满，已选清单固定高度贴在下方
- **No more modal pickers inside the settings windows** — the compression window now has six tabs (output, add files, compression, password, comment, file filter) and the extraction window four (output, add archives, file filter, speed-up); adding files, choosing the output folder, adding archives and choosing the extraction folder all use an embedded picker instead of a modal dialog you had to dismiss first. A single click selects an entry (files and folders alike), double-clicking a folder enters it, and the "selected" list on either side stays in sync with the picker; an "advanced mode" switch turns selection into a cross-folder accumulation, and switching back keeps only what is selected in the current folder. The file list stretches with the window height while the selected list keeps a fixed height at the bottom

- ![压缩设置窗的六个页签与内嵌的「添加文件」「输出目录」选择器](docs/images/version/v0.5.5/InlinePickerCompress.png)
- ![解压设置窗的四个页签与内嵌的「添加压缩包」「解压到」选择器](docs/images/version/v0.5.5/InlinePickerExtract.png)
- **记住窗口尺寸** — 压缩设置窗、解压设置窗、文件选择器和设置窗口的尺寸现在会被记住（含两个设置窗的左右分栏宽度），下次打开回到上次拖动后的大小。只记尺寸不记位置：笔记本拔掉外接屏后把窗口还原到已不存在的坐标，很容易整窗跑到屏幕外；保存的尺寸不合法（0、负数、异常值）时一律回落到默认大小
- **Window sizes are remembered** — the compression window, the extraction window, the file picker and the settings window now remember their size (including the left/right split width of the two settings windows), so they reopen at the size you last dragged them to. Size only, not position: after unplugging an external monitor, restoring a window to coordinates that no longer exist easily pushes it off-screen; and invalid saved sizes (zero, negative, garbage) always fall back to the default

- **压缩设置窗的「输出方式」改成横排** — 三个选项从竖排换成一行，这一组从约 132px 降到约 40px，省出的高度留给输出目录选择器。

- **The output-mode choices in the compression window now sit in one row** — the three options went from a stacked column to a single line, shrinking that group from about 132 px to about 40 px and giving the height back to the output-folder picker.

- **文件名代码页可以手动切换了** — 打开 Big5、Shift-JIS 等旧编码命名的压缩包不再乱码：主工具栏的地球图标按钮里选编码，列表立即重载，图标角上的小徽章显示当前生效的编码；「其他代码页…」可以填自定义数字，设置页可设「默认读取代码页」。手动选错代码页会真的看到乱码 —— 这正是确认「这个包不是这个编码」的办法。

- **File-name code pages can now be switched manually** — archives whose names use Big5, Shift-JIS or another legacy code page no longer show garbled names: pick a code page from the globe button on the main toolbar and the list reloads at once, with a small badge on the icon showing the code page actually in effect; "Other code page..." takes a custom number and the settings window holds the default. Picking the wrong code page now really shows garbled names — which is how you can tell it is not that encoding.

- ![主工具栏代码页按钮：地球图标 + 右下角徽章显示当前生效编码（如 GBK）](docs/images/version/v0.5.5/NameEncodingBadge.png)
- ![点开代码页按钮后的编码菜单：自动检测 / 系统默认 / 各编码 / 其他代码页…](docs/images/version/v0.5.5/NameEncodingMenu.png)

**性能 / Performance**

- **7z 大包里的小文件解压快了一个数量级** — 同一批 800 个 64KB 文件（共 52MB）整包解压从 19 秒降到 1.7 秒，只解其中选中的条目也有 4 倍以上的提升（10 秒 → 2.3 秒）。只对未加密的 7z 生效：ZIP/RAR 与单文件解压不受影响，条目很多的包会先短暂显示「正在检查冲突…」再开始解压

- **Extracting many small files from a 7z archive is now about ten times faster** — the same 800 files of 64 KB (52 MB in total) finish in 1.7 s instead of 19 s for whole-archive extraction, and extracting only the selected entries is over four times faster as well (10 s → 2.3 s). This applies to unencrypted 7z only: ZIP/RAR and single-entry extraction are unchanged, and archives with many entries briefly show "Checking for conflicts…" before extraction starts.

**修复 / Fixes**

- **自解压 exe 现在能真正打开了** — 修正 v0.5.4 的自解压支持：不再只看文件末尾 8KB，改为按 PE 结构定位内嵌压缩包，7-Zip 与 WinRAR 制作的安装包都能列出、预览、解压，RAR 自解压包的注释也能读到了

- **Self-extracting exes now open for real** — this corrects the self-extracting support added in v0.5.4: instead of only scanning the last 8 KB, the app locates the embedded archive through the PE layout, so installers made by 7-Zip or WinRAR list, preview and extract correctly, and RAR self-extractors finally show their comment

- **打开对话框的「文件类型」不再裁掉文字** — 「文件类型」下拉原来固定 110px 宽，繁体界面「壓縮檔檔案」的最后一个字会被吃掉；现在宽度跟随内容，各语言都能完整显示

- **The "file type" dropdown in the open dialog no longer clips its text** — the dropdown had a hard-coded 110 px width, so the last character of the Traditional Chinese label was cut off; it now sizes to its content and shows every label in full

- ![打开对话框的「文件类型」下拉在繁体界面下完整显示，不再裁字](docs/images/version/v0.5.5/FileTypeDropdown.png)

- **WinRAR 制作的分卷包能识别了** — WinRAR 7 默认用 `xxx.part1.rar` 命名分卷，此前只认 `xxx.001`，这类包从任意一卷打开都会提示损坏、删除源包也只删一卷；现在三种命名都能识别，任意一卷都能打开整包，测试压缩包也会读完全部卷并报出卷尾被改坏的情况

- **RAR volume sets made by WinRAR are now recognised** — WinRAR 7 defaults to the `xxx.part1.rar` naming, which the app did not understand: opening from any volume reported the set as damaged, and deleting the source removed only one volume. All three naming schemes are recognised now, any volume opens the whole set, and the integrity test reads every volume and reports a damaged tail

- **分卷包的文件列表显示完整了** — 打开对话框里此前会出现 `xxx.7z.001` 有、`xxx.7z.002` 没有的情况；现在同一套分卷的每一卷都会列出

- **Every volume of a set is now listed in the open dialog** — previously `xxx.7z.001` was listed while `xxx.7z.002` was not; now all volumes of the same set show up

- ![打开对话框里同一套分卷的每一卷都列出（.7z.001 / .7z.002 …）](docs/images/version/v0.5.5/VolumeListComplete.png)

- **exe 预览的标题现在用文件名，64 位程序的元数据也回来了** — 此前标题显示的是内部临时文件名（`preview_19bc1690cf247236.exe`），而且 64 位 exe 的「程序信息」整片空白；现在标题就是文件列表里的名字，产品名称、公司、版本等信息统一进右侧元数据面板（可在设置里开关与排序），x86 与 x64 都能读到，「程序信息」还多了原始文件名、语言、著作权与文件描述

- **The exe preview title is now the file name, and 64-bit metadata is back** — the title used to show an internal temp name (`preview_19bc1690cf247236.exe`), and 64-bit executables had a completely empty "program info" panel; now the title is the name from the file list, and product name, company and version go into the right-hand metadata panel (configurable in settings) for both x86 and x64, and "program info" now also lists the original file name, language, copyright and description

- ![exe 预览：标题用文件列表里的名字，右侧元数据面板显示产品/公司/版本](docs/images/version/v0.5.5/ExePreviewMetadata.png)

- **RAR4 分卷包的损坏现在能测出来了** — 旧版 RAR3/RAR4 格式此前整条跳过结构校验，末卷尾部或块头被改坏也报「完整性验证通过」；现在按块链逐块核对头 CRC 与结束块，改坏一处即判损坏（顺带把繁体界面里两处「驗證透過」改成「驗證通過」）

- **Damaged RAR4 volume sets are now detected** — the older RAR3/RAR4 format used to skip the structural check entirely, so a tampered block header or tail still reported "integrity verified"; the app now walks the RAR4 block chain and verifies every header CRC plus the end-of-archive block

- **PKZIP 跨卷包（.z01/.z02 + .zip）能打开了** — 此前列表里只看到末卷 `.zip`，测试不通过、也解不开；现在按 `.z01 → … → .zip` 的顺序读整组，列条目、测试压缩包与解压都正常，打开对话框里也能选到 `.z01`

- **Spanned PKZIP archives (.z01/.z02 + .zip) now open** — previously only the last `.zip` was listed, and the archive failed both the integrity test and extraction; the whole set is now read in `.z01 → … → .zip` order for listing, testing and extracting, and `.z01` is selectable in the open dialog

## v0.5.4

### 文件说明 / File Description

MantisZip-0.5.4-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.4-Setup-Offline.exe 是离线安装包。MantisZip-0.5.4-Portable.zip 是便携版，解压即用。MantisZip-0.5.4-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.4-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.4-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.4-Portable.zip is the portable version, extract and run. MantisZip-0.5.4-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**界面 / UI**

- **图标显示尺寸与前景色统一** — 图标尺寸此前 14/15/16px 混用，现在统一为 16px；工具栏与小按钮里缺少前景色的图标现在跟随主题文字色，深色主题下不再出现看不见的黑图标。
- **Icon sizes and foregrounds unified** — icon sizes are now uniformly 16 px instead of mixing 14/15/16 px, and icons that had no foreground color follow the theme's text color, so dark themes no longer show invisible black icons.
- **切换按钮选中态改用主题强调色** — 结果树的「紧凑模式」「显示筛选条件」、路径栏四个标签、进度窗口底部三个开关，选中时改为强调色背景 + 白色图标，浅色主题下不再看不清。
- **Toggle buttons use the accent color when checked** — the result tree toggles, the four path bar tabs and the three progress window switches now use an accent background with a white icon, staying legible on light themes.
- ![切换按钮选中态：结果树「紧凑模式 / 显示筛选条件」、路径栏四个标签、进度窗口底部三个开关](docs/images/version/v0.5.4/ToggleAccentStates.png)
- **预览不再先写临时文件** — 文本、代码、日志、CSV、Markdown、图片与 PDF 预览改为在内存里取数解码，不再把条目解到 `%TEMP%` 再读回来；顺带修掉「同时预览两个文件会互相删掉临时文件」，敏感文件也不再往 TEMP 留明文。
- **Preview no longer writes a temporary file first** — text, code, log, CSV, Markdown, image and PDF previews now decode in memory instead of extracting each entry to `%TEMP%` and reading it back; this also fixes two previews at once deleting each other's temp file, and sensitive files leave no plaintext behind.
- **大文本不再一律被拒** — 超过 1MB 的文本、CSV、Markdown 改为显示前 1MB，并在状态栏标注「仅显示前 0.9 MB（全文 20.0 MB）」，超过 256MB 才整体拒绝。
- **Large text files are no longer rejected outright** — text, CSV and Markdown files over 1MB now show the first 1MB with a hint like "showing the first 0.9 MB of 20.0 MB", and are only refused above 256MB.
- ![大文本部分预览：状态栏标注「仅显示前 0.9 MB（全文 20.0 MB）」](docs/images/version/v0.5.4/PreviewPartialText.png)
- **自动更新检测** — 启动后延迟 2 秒在后台静默检查新版本，频率可在「设置 → 更新」选「关闭 / 每次启动 / 每天 / 每周」（默认每天）；只有发现新版本才提示，可下载（交给浏览器打开发布页）、稍后提醒或跳过此版本。
- **Automatic update checks** — a background check runs 2 seconds after startup; the frequency is set under Settings → Updates (off / every startup / daily / weekly, default daily), and only a newer release prompts you to download, be reminded later or skip that version.
- ![发现新版本时的提示窗口（下载 / 稍后提醒 / 不再提示此版本）](docs/images/version/v0.5.4/UpdateAvailableDialog.png)
- **「关于」窗口新增「更新」页签** — 显示当前版本、上次检查时间与「检查更新」按钮；发现新版本时在同一页显示版本号、发布日期、更新说明（Markdown 渲染）和「打开发布页」。
- **New "Updates" tab in the About window** — shows the current version, the last check time and a "Check for updates" button; when a newer release exists, its version, publish date, release notes (rendered as Markdown) and an "Open release page" button appear right there.
- ![「关于」窗口的「更新」页签（当前版本、上次检查时间、检查更新按钮）](docs/images/version/v0.5.4/AboutUpdatesTab.png)
- **文件关联与「打开压缩包」筛选分两列勾选** — 「设置 → 文件类型关联」里每个格式前面有两个互不影响的勾选：左边是文件关联，右边是打开对话框的筛选。清单补全到全部可识别格式（含 `.jar` `.war` `.ear` `.apk` 与 `.001`），新增项默认不勾关联，自定义扩展名也有了图标（`custom.ico`）。
- **File associations and the "open archive" filter are now two separate columns** — each format has an independent file-association checkbox on the left and an open-dialog filter checkbox on the right. The list now covers every recognizable format (`.jar`, `.war`, `.ear`, `.apk`, `.001` included), new entries stay unassociated by default, and custom extensions get an icon (`custom.ico`).
- ![设置 → 文件类型关联：两列勾选 + 完整表头 + 自定义扩展名图标](docs/images/version/v0.5.4/FileAssocTwoColumns.png)
- **压缩完成后可自动打开输出目录** — 可在压缩设置对话框、进度窗口底部或「设置 → 压缩 → 压缩选项」（默认值，默认关闭）里开启；压缩成功后打开输出目录并选中新压缩包，一次压出多个包时只打开第一个。
- **Open the output folder automatically after compressing** — enable it in the compress settings dialog, at the bottom of the progress window, or as a default under Settings → Compression → Compress options (off by default). A successful run then opens the output folder with the new archive selected — only the first output when several are produced.
- ![压缩设置对话框「常规」页签的「压缩完成后打开输出目录」勾选（进度窗口底部也有同名开关）](docs/images/version/v0.5.4/CompressOpenFolderAfter.png)

**修复 / Fixes**

- **打开中的压缩包被删掉 / 被替换后不再「假装还打开着」** — 解压删源包、被别的软件删除或被同名文件替换后，主窗口此前仍显示已打开，后续操作全落到不存在的路径。现在会盯着压缩包状态（分卷按整套看），发现异常时在内容区顶部显示只读提示（可重新打开或关闭），这期间的读写操作会先被拦下并说明原因。
- **An open archive that gets deleted or replaced no longer stays "open"** — after a delete-after-extraction, an external delete or a same-name replacement, the main window kept showing it as open and later operations hit a dead path. It is now watched on disk (the whole volume set for split archives): a read-only banner appears at the top with reopen/close, and reads or writes are blocked with an explanation.
- ![压缩包在磁盘上消失 / 被替换后，内容区顶部的只读提示横幅](docs/images/version/v0.5.4/ArchiveUnavailableBanner.png)
- **压缩包内删除目录现在真的会删掉** — 此前选中文件夹删除会静默「成功」却一条都没删（列表路径不带结尾 `/`、条目带 `/`，逐条精确比较全不匹配）；现在按「该条目或该文件夹下全部条目」匹配，未命中时报「压缩包中不存在条目」，只读格式禁用删除入口，删除后立即刷新列表。
- **Deleting a folder inside an archive now really deletes it** — deleting a selected folder used to report success while nothing was removed, because listed paths have no trailing `/` but entries do. It now matches "this entry or anything under it", reports "Entry not found in archive" when nothing matches, disables read-only formats and refreshes the list immediately.
- **7z 包删除不存在的条目不再白跑一遍** — 此前会把整个包解压到临时目录再原样重新打包（大包要等几十秒到几分钟）；现在动手之前就报错。
- **Deleting a missing entry from a 7z archive no longer rewrites the whole archive** — it used to extract the entire archive and repack it unchanged (tens of seconds to minutes on large archives); it now fails fast before doing any work.
- **`.jar`、`.war`、`.ear`、`.apk` 现在能当压缩包打开** — 此前这些文件被误判成 OpenDocument 而报「不支持的文件格式」，现在识别分「容器 / 子类型」两层，打开时只读容器。这几种格式不注册文件关联，拖进窗口或在「打开方式」里选 MantisZip 即可。
- **`.jar`, `.war`, `.ear` and `.apk` can now be opened as archives** — they used to be detected as OpenDocument and rejected as an unsupported format; detection now has a container layer and a subtype layer, and opening reads only the container. These formats get no file association — drag them in, or pick MantisZip under "Open with".
- **自解压 exe 现在能打开** — 显式打开 `.exe` 时会先看文件头、再在尾部 8 KB 里找 zip / 7z / RAR 签名，命中就交给 7z 引擎；`.exe` 不注册文件关联，资源管理器里双击可执行文件的语义不变。
- **Self-extracting executables can now be opened** — an explicitly opened `.exe` has its head checked and the last 8 KB searched for a zip / 7z / RAR signature, and a hit goes to the 7z engine. `.exe` gets no file association, so double-clicking an executable in Explorer behaves exactly as before.
- **进度窗口暂停后「继续」按钮点不动** — 这几处对话框曾在引擎线程上同步等待界面线程，而进度链本身就在界面线程上跑，两边互相等成死锁；现在统一投递到界面线程异步等待，暂停/继续、冲突选择、错误重试都能正常收尾。
- **Paused progress window could not be resumed** — those dialogs waited synchronously on the UI thread from an engine thread while the progress chain already ran on the UI thread, deadlocking both sides. They now post to the UI thread and await asynchronously, so pause/resume, conflict choices and retries all finish cleanly.
- **压缩 / 解压设置窗口点「确认」后可能毫无反应** — 原因是窗口把状态放在公开属性上、由调用方关窗后逐项补读，漏一项就静默失效；现在「确认」时一次性交出完整设置，校验不通过会把原因直接显示在窗口里。
- **Confirming the compress / extract dialog could silently do nothing** — the caller had to copy the dialog's state item by item after it closed, so any missed item failed silently. Confirming now hands over the complete settings in one transaction, and a failed validation shows its reason in the dialog.
- **便携版升级不再丢设置** — 便携包不再预置设置文件（首次运行生成），解压覆盖旧目录升级不会再冲成默认值；设置文件读坏时先改名 `settings.json.bad-<时间>` 留证、再尝试从 `.bak` 恢复，保存时也保留上一版备份，全过程记入 `lifecycle.log`。
- **Portable upgrades keep your settings** — the portable zip no longer pre-seeds a settings file, so extracting it over an old folder no longer wipes your settings. A broken file is renamed to `settings.json.bad-<time>` for evidence, `.bak` is tried, saving keeps the previous copy, and it is all recorded in `lifecycle.log`.
- **数字输入框不再被乱敲出红字** — 自动关闭延时、最近文件数、表格预览行列数、双击打开阈值改为受控输入：只接受整数、拒收非数字与脏粘贴、失焦按上下限纠正，非法内容根本进不去。
- **Numeric fields no longer accept arbitrary text** — the auto-close delay, recent-file count, table preview rows/columns and double-click threshold now use controlled inputs that accept integers only, reject non-digits and dirty pastes, and clamp to the allowed range on blur.
- **「压缩完成后关闭对话框」这个无效开关已删除** — 它自 v0.2.0 起只把值存进设置文件、没有任何代码读取；真正决定自动关窗的是「设置 → 外观 → 进度窗口」的延时和进度窗口右上角的图钉。
- **Removed the no-op "Close dialog after compress" switch** — since v0.2.0 it only stored a value that nothing read; what actually decides the auto-close is the delay under Settings → Appearance → Progress window plus the pin button in the progress window.
- **新增「外观 → 进度窗口」页签，可设默认钉住** — 外观页拆出子页签，放自动关闭默认时长和新选项「进度窗口默认钉住」（默认关）；开启后每个进度窗口一打开就处于钉住状态、等你手动关，出错时仍然自动钉住。
- **New "Appearance → Progress window" tab with default pinning** — the Appearance page gains a sub-tab holding the default auto-close delay and a "pin progress windows by default" option (off). When enabled every progress window starts pinned and waits for you, while failures still pin automatically.
- ![设置 → 外观 → 进度窗口：自动关闭时长与「默认钉住」开关](docs/images/version/v0.5.4/ProgressWindowPinnedSetting.png)
- **设置窗口语言页的「翻译贡献者」不再是空的** — 语言元数据改用大小写宽容读取，并显示**当前所选**语言的译者（切换下拉立即跟着变）；语言名统一为「简体中文」。
- **The translator line on the language page is no longer empty** — language metadata is now read case-insensitively and shows the contributor of the **selected** language (updating as you change the dropdown); the Chinese language name is consistently "简体中文".
- **压缩跑完后「新建压缩包」按钮不再可能变灰不动** — 等待手动关窗时，若窗口正好在「检查是否已关」与「订阅关闭事件」之间被关掉，等待就永不返回、整条调用链卡住；现在先订阅再复查并加定时兜底，链路也写入 `lifecycle.log`。
- **The "New archive" button can no longer stay greyed out after a run** — the wait for a manual close could miss the close event and never return, leaving the whole call chain stalled. It now subscribes first, re-checks afterwards and has a periodic fallback, and the chain is written to `lifecycle.log`.
- **分卷压缩包能用了** — `.zip.001` / `.7z.001` / `.rar.001` 现在能直接打开、列目录、解压，点任意一卷都从 `.001` 读起，勾选删源包时整套一起删，筛选里也能选到 `*.001`。末卷损坏不再被误判成「加密包」，打开对话框的筛选还会带上自定义扩展名。
- **Split archives now work** — `.zip.001` / `.7z.001` / `.rar.001` sets open, list and extract, any volume starts from `.001`, delete-after-extraction removes the whole set, and the filter offers `*.001`. A damaged last volume is no longer mistaken for an encrypted archive, and the filter includes your custom extensions.

**安装包 / Installers**

- **两个安装包现在是同一个产品，换变体变成一次正常升级** — 此前两个变体身份不同却写进同一目录，会留下两条「应用和功能」条目、两个卸载程序互删正在使用的文件、卸载后外壳扩展与关联残留；现在统一为一个产品身份，安装前静默卸载旧版，旧 Offline 条目首次安装新版时自动收起。注意两个变体现在不能再同时安装。
- **Both installers are now one product, so switching variants is a normal upgrade** — the variants had different installer identities while writing to the same folder, leaving duplicate "Apps & features" entries, uninstallers deleting each other's files and leftover registry keys. They now share one identity, the previous version is silently uninstalled first, and the variants can no longer be installed side by side.
- **卸载时可以选择同时删除个人设置** — 存在个人设置目录时卸载会询问一次（默认「否」）；无论是否删除，注册表里的首次运行标记都会清理，下次安装是干净状态。
- **Uninstall can optionally remove your personal settings** — if a settings folder exists, uninstall asks once (default "No"); the first-run markers in the registry are cleared either way, so the next install starts clean.
- **WebSetup 里跳过运行时下载要再确认一次** — 选择不下载 .NET 10 运行时会二次确认（默认「否」）并提示离线安装包已自带运行时，避免装完双击打不开。
- **Skipping the runtime download in WebSetup now asks again** — choosing not to download the .NET 10 runtime triggers a second confirmation (defaulting to "No") pointing out that the offline package bundles it, so an install cannot silently end up unable to start.

## v0.5.3

### 文件说明 / File Description

MantisZip-0.5.3-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.3-Setup-Offline.exe 是离线安装包。MantisZip-0.5.3-Portable.zip 是便携版，解压即用。MantisZip-0.5.3-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.3-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.3-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.3-Portable.zip is the portable version, extract and run. MantisZip-0.5.3-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**启动画面 / Splash Screen**

- **原生启动画面** — 冷启动时在主窗口出现前显示品牌启动画面，填补此前「双击后毫无反馈」的空窗；系统原生窗口绘制、不依赖 Avalonia 初始化，最短显示 300ms，不抢焦点、不进任务栏，关闭后焦点直达主窗口。图标取自程序内嵌图标，右侧文案随启动方式变化（单个包显示文件名、批量显示数量），超长省略并支持高 DPI，Win11 自动使用系统圆角
- **Native startup splash** — a branded splash now fills the "no feedback after double-click" gap before the main window is ready; it is a native window independent of Avalonia initialization, shown for at least 300 ms, without stealing focus or entering the taskbar. The icon comes from the embedded app icon, the text follows the startup mode (file name for one archive, a count for batches), long names are ellipsized, high-DPI aware, with system-rounded corners on Windows 11
- ![原生启动画面（右侧动态文件名文案）](docs/images/version/v0.5.3/SplashScreen.png)

**交互 / Interactions**

- **菜单快捷键真正生效** — 此前 Ctrl+O / Ctrl+N / Ctrl+W / Ctrl+E / F5 只在菜单里显示文字、按下无反应（`InputGesture` 只负责显示），现已全部注册为全局快捷键；另新增 10 个常用快捷键：Ctrl+Shift+L 打开所在目录、Ctrl+Shift+E 原地解压、Ctrl+Shift+T 解压到同名文件夹、Ctrl+T 测试完整性、Ctrl+Shift+A 添加文件、Ctrl+P 预览面板、Ctrl+Shift+V 切换视图、Ctrl+Shift+I 信息面板、Ctrl+Shift+C 复制路径、Ctrl+, 设置
- **Menu shortcuts now work** — Ctrl+O / Ctrl+N / Ctrl+W / Ctrl+E / F5 used to display their key text only and do nothing (`InputGesture` is display-only); all are real global shortcuts now, plus ten new ones: Ctrl+Shift+L (open location), Ctrl+Shift+E (extract here), Ctrl+Shift+T (extract to same-name folder), Ctrl+T (test), Ctrl+Shift+A (add files), Ctrl+P (preview panel), Ctrl+Shift+V (cycle view), Ctrl+Shift+I (info panel), Ctrl+Shift+C (copy path), Ctrl+, (settings)
- **文件选择器标签可记住或固定** — 「路径来源」面板不再每次都回到「收藏」，默认记住上次使用的标签，也可在 设置 → 路径 中固定一个标签（「默认路径优先级」一并移到同一页）
- **File picker tab can be remembered or pinned** — the source panel no longer resets to Favorites; it remembers the last tab by default and can be pinned under Settings → Paths, where "default path priority" now lives too
- **目录树显示真实盘符图标与卷标** — 磁盘不再一律用文件夹图标和裸盘符，改为资源管理器里的真实驱动器图标（硬盘 / 可移动 / 光驱 / 网络各不相同），名称显示「卷标 (X:)」，无卷标按类型兜底；U 盘插拔后切回「目录树」即可看到
- **Tree shows real drive icons and volume labels** — drives now use the real Explorer icons (hard disk / removable / optical / network) and read "Volume Label (X:)", falling back to the drive type; a plugged-in USB stick appears when you switch back to the Folders tab
- ![文件选择器目录树显示真实盘符图标与卷标](docs/images/version/v0.5.3/QuickPathDriveLabels.png)
- **进度窗口** — 结束后计时冻结为最终耗时，瞬时速度换成平均速度，并把压缩包数量（批量有失败时显示「成功 n / 共 m」）、平均速度、ZIP 压缩后大小并入信息区；状态行改按引擎阶段显示（扫描 / 读取 / 压缩 / 解压 / 收尾 / 校验），扫描阶段进度条滚动并显示「已发现 N 个文件」
- **Progress window** — the timer freezes at the final duration, live speed gives way to the average, and the archive count ("n of m" when a batch has failures), average speed and compressed size join the info area; the status line follows the engine phase (scan / read / compress / extract / finalize / verify), with a scrolling bar and "N files found" while scanning
- ![进度窗口完成后的终态统计（冻结耗时 + 平均速度 + 压缩包数量）](docs/images/version/v0.5.3/ProgressFinalStats.png)
- ![进度窗口状态行按阶段显示（扫描阶段显示已发现文件数）](docs/images/version/v0.5.3/ProgressPhaseStatus.png)
- **进度窗口统计卡新增「已压缩 / 仅存储」** — 开启自适应压缩时，此前只能看到「已处理 / 总大小」，看不出多少文件真的被压缩、多少只是按原样存储；现在多出两张卡，分别显示这次有多少文件需要压缩、多少是仅存储，各带文件数量与文件大小合计（按扫描后的分类结果统计，不随进度变化；未开启自适应或 7z / TAR.GZ 等不做分类的格式不会出现这两张卡）；「压缩包 N/M」也并入统计卡行 ——「完整」档显示为一张「压缩包」卡（当前序号 / 共 N 个），「标准」和「精简」档则与百分比合并到同一行（此前该计数与百分比一左一右各占一行）；扫描阶段新增一张「扫描」卡，显示已发现文件数与已扫描大小（此前扫描时整排卡片都是空的，只剩一块底色）；压缩时也会显示「并行度」，按实际并行分组数计（此前该值只有解压流程会填，压缩开了多线程也看不到）
- **Progress window stats now split compressed vs stored-as-is** — with adaptive compression on, the stats area used to show only "processed / total size", hiding how many files were actually compressed and how many were merely stored; two new cards now report the count and total size of each group (based on the classification result after scanning, so they do not change with progress; they stay hidden when adaptive compression is off or for formats that do not classify, such as 7z / TAR.GZ); the "archive n of m" counter joins the stat cards as well — in the detailed layout it becomes an "archive" card (current index over the total), while the standard and compact layouts merge it onto the same line as the percentage (previously the counter and the percentage each had a line of their own); a "scanning" card now reports the files found so far and their total size while the archive is still being scanned (that card row used to be blank at this stage); the parallel-degree readout now also appears for compression, based on the actual number of parallel groups (previously only the extraction flow filled it in, so enabling multithreaded compression showed no degree at all)
- **繁体中文「分卷大小」术语修正** — 「分磁碟區大小」把压缩包分卷误译成磁盘区，改为繁中常用的「分割檔大小 / 不分割」
- **Traditional Chinese split-size wording** — "磁碟區" (disk volume) is now "分割檔大小 / 不分割", matching common Taiwan usage
- **「视图 → 进度条」改称「数据条」** — 该开关画的是按大小 / 压缩后大小生成的条形，旧名容易被当成操作进度；仅改名，功能与已保存的开关状态不变
- **View → "Progress bars" is now "Data Bars"** — the switch draws size / compressed-size bars, so the old name suggested operation progress; only the name changed, behavior and saved state are untouched
- ![「视图 → 进度条」改称「数据条」](docs/images/version/v0.5.3/DataBarName.png)

**性能 / Performance**

- **启动与界面构建更快** — ① 同主题不再重复解析、图标字典跨主题复用，启动约 −100ms（并修掉旧实现加载失败时界面无样式）；② 设置进程级缓存，冷启动只读盘一次，72 处调用点受益；③ 发布版启用 ReadyToRun（仅预编译主程序集），冷启动约 −0.1s，安装包 +4MB；④ 过滤栏、内容区（目录树 / 文件列表 / 预览 / 拖放覆层）与菜单子项改为首次使用时创建，界面构建约 −0.15s
- **Faster startup and UI construction** — ① no duplicate theme parsing and the icon dictionary is reused across themes (~100 ms faster, also fixing the unstyled UI when theme loading failed); ② process-level settings cache, one disk read per cold start, benefiting 72 call sites; ③ ReadyToRun precompiling the main assembly only (~0.1 s faster, installer +4 MB); ④ the filter bar, content area (tree / list / preview / drop overlay) and menu items are created on first use (~0.15 s faster)

**压缩加速 / Compression Speed-ups**

- **魔数检测** — 自适应压缩读取文件头识别真实格式，改名、无扩展名或扩展名与内容不符的文件（如 `.dat` 实为 JPEG）同样按「仅存储」处理；自定义格式的「魔数 hex」也参与识别，仅对 64KB 以上文件生效，会略增耗时
- **Magic-number detection** — adaptive compression reads file headers to identify the real format, so renamed, extension-less or mislabeled files (e.g. a `.dat` that is really a JPEG) are stored as-is too; custom "magic hex" values count as well; files of 64 KB and above only, with a slight time cost
- **规则体系收敛** — 「并行压缩组数」旋钮移除（按 CPU 核数自动取 4–16 组）；「仅存储格式」并入「自适应规则」并自动迁移；自定义规则现在对所有格式生效、优先于内置判定，可按格式指定级别（多线程按组统一级别，故「指定级别」类规则仅在串行路径生效，「仅存储」始终生效）；默认规则集不再包含 SVG / TAR / WAV 等仍可压缩的格式
- **Rule system consolidated** — the parallel-group knob is gone (4–16 groups picked from the core count); "store-only formats" merged into "Adaptive Rules" with automatic migration; custom rules apply to every format and take priority, with a per-format level (multithreading uses one level per group, so level rules apply on the serial path only while "Store" always applies); defaults no longer list compressible formats such as SVG / TAR / WAV
- ![设置 → 加速：自适应规则与魔数检测](docs/images/version/v0.5.3/CompressSpeedUpSetting.png)
- **会说明「为什么不生效」** — ZIP 面板下方新增动态原因：加密、分卷、GBK 编码或非 Deflate / Deflate64 方法导致自适应 / 多线程失效时直接写明原因；Deflate64 + 分卷此前会跑到中途失败，现在开始前就拦下并提示改用 Deflate 或关闭分卷
- **The dialog explains when an option has no effect** — a note under the ZIP options names the reason when encryption, splitting, GBK encoding or a non-Deflate / Deflate64 method turns adaptive or multithreaded compression off; Deflate64 with splitting, which used to fail mid-run, is now blocked up front with a clear message

**界面 / UI**

- **图标统一到 Fluent 24 网格** — 界面上的 117 个图标里有 49 个是从别的图标体系带过来的（字体字形坐标系，渲染出来比旁边明显更粗更黑）或手绘杂线；现已按 **Fluent 24 Regular** 统一重画这 50 个（连同 `IconOrientation` 的语义修正：原来画成「图像裂开/禁用」样，现在是表示面板方向的双向箭头；磁力链改为链环、HTML 预览改为代码括号），其余图标不动、资源键名一个没改，界面上的引用零改动
- **Icons unified to the Fluent 24 grid** — of the 117 UI icons, 49 came from other icon systems (font-glyph coordinates, rendering visibly bolder and darker than their neighbours) or were hand-drawn scribbles; 50 of them are now redrawn from **Fluent 24 Regular** (including a semantic fix for `IconOrientation`, which used to look like a broken/disabled image and is now a two-way arrow for panel direction, the magnet link becoming a chain link, and the HTML preview a code bracket), with the rest untouched and not a single resource key renamed, so no call site changed
- **图标显示尺寸与前景色统一** — 图标尺寸此前 14/15/16px 混用，现在统一 16px（21 个界面文件共 109 处）；工具栏与小按钮里缺少前景色的图标现在跟随主题文字色（深色主题下不再出现看不见的黑图标），选中态仍为白色
- **Icon sizes and foregrounds unified** — icon sizes used to mix 14/15/16 px and are now uniformly 16 px (109 sites across 21 files); icons in toolbars and small buttons that had no foreground color now follow the theme's text color (no more invisible black icons on dark themes), while the checked state stays white
- **图标测试窗口新增尺寸矩阵页** — 「测试 → 图标测试」多了第二页：117 个图标 × 16/22/28 三档尺寸 × 浅色/深色背景块并排对照，一屏就能看出每个图标在两种主题、三种显示尺寸下是否协调
- **Icon test window gains a size matrix page** — Test → Icon Test now has a second tab: all 117 icons × three sizes (16/22/28) × light and dark background blocks side by side, so one screen shows whether every icon holds up across both themes and all display sizes
- **切换按钮选中态改用主题强调色** — 结果树视图的「紧凑模式」「显示筛选条件」、路径栏的四个路径标签、进度窗口底部的三个开关，选中时背景此前不变色（是浅灰底 + 白图标，浅色主题下几乎看不清）；现在统一使用主题强调色背景 + 白色图标，未选中态观感不变，浅色/深色主题都清晰
- **Toggle buttons now show the accent color when checked** — the result tree's compact-mode and filter toggles, the four path tabs in the path bar, and the three toggles at the bottom of the progress window used to keep their neutral background when checked (light grey with a white icon, barely legible on light themes); they now use the theme's accent background with a white icon, with the unchecked look unchanged and both themes rendering clearly

**修复 / Fixes**

- **压缩包内删除目录现在真的会删掉** — 在压缩包里选中一个文件夹删除时，此前会静默「成功」：进度条走到 100%、状态显示「删除完成」，刷新后发现文件夹和里面的文件一个都没少。原因是列表里文件夹的路径不带结尾的 `/`、而压缩包内的条目带 `/`，逐条精确比较一条都对不上，快路径又不校验命中。现在删除按「该条目 或 该文件夹下的全部条目」匹配（结尾有没有 `/` 都行、不区分大小写，`a` 也不会误伤 `ab` 文件夹），一个都没命中时明确报「压缩包中不存在条目」而不再假装成功；只读格式（如 tar.gz）直接禁用删除入口，删除前还会先确认「其下 N 个文件（共 x MB）」；删除一完成文件列表就刷新，不用等进度窗口自动关闭的读秒走完
- **Deleting a folder inside an archive now really deletes it** — deleting a selected folder used to silently "succeed": the progress bar reached 100% and the status line said "Delete complete", yet after refreshing the folder and every file inside were still there. The listed folder path has no trailing `/` while archive entries do, so the entry-by-entry exact comparison matched nothing, and the fast path never validated a hit. Deletion now matches "this entry or anything under that folder" (trailing `/` optional, case-insensitive, and `a` no longer touches an `ab` folder), reports "Entry not found in archive" when nothing matches instead of pretending success, disables the delete entry points for read-only formats (e.g. tar.gz), and asks for confirmation showing "the N file(s) inside it (x MB)" first; the file list now refreshes the moment the deletion finishes instead of waiting for the progress window's auto-close countdown
- **7z 包删除不存在的条目不再白跑一遍** — 在 7z 压缩包里删除一个不存在的条目时，此前会把整个包解压到临时目录再原样重新打包（大包上白等几十秒到几分钟，还有条目属性与时间戳丢失的风险）；现在在动手之前就报错
- **Deleting a missing entry from a 7z archive no longer rewrites the whole archive** — it used to extract the entire archive to a temp folder and repack it unchanged (tens of seconds to minutes on large archives, with a risk of losing entry attributes and timestamps); it now fails fast before doing any work

- **右键「原地解压 / 解压到目录」不再报 7z.dll 无法加载**（#52）— 指定过 7z.dll 路径、或安装目录与默认探测位置不同时，这两个入口会弹「Can not load 7-zip library … can not change the library path while the library "…\x64\7z.dll" is being used.」，而「智能原地解压」却正常；现在启动时就把 7z.dll 路径交给解压库，库已被占用时静默沿用已加载的库（仅在 `debug.log` 留一行记录），三个入口均可正常解压
- **Right-click "Extract here / Extract to folder" no longer fails to load 7z.dll** (#52) — with a configured 7z.dll path, or when the install directory differs from the default probe location, these two entries raised "Can not load 7-zip library … can not change the library path while the library … is being used" while "Smart extract here" worked; the path is now handed to the extraction library at startup and an already-loaded library is reused silently (logged once in `debug.log`), so all three entries extract normally
- **压缩对话框的执行设置现在真正生效** — 选「自动重命名 / 覆盖 / 跳过」后不再重复追问，密码库选项与规则也不再关窗后丢失；自动重命名时进度窗口的包名与最终文件一致
- **Compress dialog settings now really apply** — "Auto-rename / Overwrite / Skip" is no longer asked twice, password-library options and rules survive the dialog, and the progress window shows the actual renamed archive
- **Deflate64 关闭多线程时失败** — 此前必然报「Invalid compression method: Deflate64」，现自动改走 7z 写入；所有文件本就无需压缩时直接以「存储」写出
- **Deflate64 failed with multithreading off** — it used to fail with "Invalid compression method: Deflate64"; it now goes through the 7z writer, storing everything as-is when nothing needs compressing
- **加密 ZIP 的文件名编码与追加设置** — 多线程与加密路径统一写 UTF-8（此前按系统 ANSI，与仅存储条目混在同一包里），显式选 GBK 时回落串行；向加密包追加文件也按所选方法与加密方式生效，不再一律 Deflate + AES-256
- **Encrypted ZIP encoding and appending** — multithreaded and encrypted paths now write UTF-8 (they used the system ANSI code page, mixing encodings in one archive), falling back to serial when GBK is chosen explicitly; appending honors the chosen method and encryption instead of always rewriting Deflate + AES-256
- **加密压缩空密码不再静默生成未加密包** — 勾了加密但没有密码（或未选密码库条目）时会提示并阻止压缩
- **Empty password no longer yields an unencrypted archive** — with encryption checked but no password it now asks for one and refuses to start
- **多线程压缩更稳** — 源文件被占用时按「重试 / 跳过 / 中止」预检，不再整次失败；重名条目与临时盘空间不足自动回落串行，不再丢文件或中途失败；单组混合路径的进度不再跳到 92%
- **Multithreaded compression is sturdier** — locked source files go through the Retry / Skip / Abort pre-check instead of aborting the run; duplicate entry names and a low temp drive fall back to serial instead of losing files or failing midway; the single-group path no longer jumps to 92%
- **大量「仅存储」文件不再看起来卡死** — 收尾阶段逐个显示文件名、按实际写入字节平滑推进、计数同步增长；「详细」模式分成「压缩通道 · N 组并行」与下方固定一行当前文件（写仅存储文件时标题变「存储文件」）
- **Mass store-only files no longer look stuck** — write-out now reports them one by one, advancing the bar by actual bytes with a live counter; the detailed view splits into "Compress channels · N in parallel" plus a fixed current-file row (titled "Stored files" while writing store-only entries)
- ![进度窗口「详细」模式的两个分区（压缩通道 + 当前文件行）](docs/images/version/v0.5.3/ProgressDetailSections.png)
- **「数据条」开关与目录底色** — 视图菜单的开关此前按下毫无变化（只翻转状态、未重算比例），现在开启重算、关闭清零且不重建列表；开启「目录基线」时目录行底色恢复为比文件行更饱和，随浅深主题适配
- **The "Data bars" switch and directory shading** — the View switch used to do nothing (it flipped a flag without recomputing ratios); it now recomputes when on and clears when off without rebuilding the list, and with "Separate directory baseline" directory rows again use a more saturated bar shade than file rows, in both themes
- ![目录基线：目录行与文件行的数据条底色区分](docs/images/version/v0.5.3/DirectoryBaselineBars.png)
- **目录树根节点改用压缩包图标** — 最顶层显示与预览树一致的压缩包图标，子目录仍是文件夹图标
- **Archive root node icon in the tree** — the top node now shows the archive icon (matching the preview tree) while subdirectories keep the folder icon
- **设置页两处显示问题** — 「添加自定义格式」「添加规则」「恢复默认」误用工具栏按钮样式，单行文字顶在上半部，已改回普通按钮；自适应规则的编辑 / 删除按钮此前是渲染不出的字符图标（空白方块），已换成矢量图标，硬编码中文的压缩级别名称也已三语本地化
- **Two display issues in Settings** — "Add custom format", "Add rule" and "Restore defaults" mistakenly used the toolbar button style (tall, text stuck at the top) and are ordinary buttons now; the adaptive-rule edit / delete buttons were glyphs the font cannot render (blank squares) and are now vector icons, with the hard-coded Chinese level names localized in all three languages
- **冲突提示不再可能把解压 / 压缩卡住** — 取消或异常关闭冲突框后，进度窗口的计时不会再永久停走；压缩时「文件无法打开」的错误弹窗不再因 UI 线程互相等待而死锁；找不到进度窗口时不再无延迟重复弹出同一个冲突框（解压按覆盖、压缩按跳过继续）。同时新增 `conflict.log` 诊断日志（默认开启、路径已脱敏），万一再遇到卡死可直接看出是卡在冲突闸门、弹窗还是等待暂停
- **进度窗口完成后不再「看起来没跑完」** — 多线程压缩的并行通道行**每组跑完就各自收尾**（不必等整包结束）：到 100%、底纹铺满、左区把文件名换成「通道已完成」；压缩包列表也不再只收尾第一行，整批逐行置完成，失败时标在真正出错的那一行。顺带修掉引擎每包结束时 0% 收尾帧把行百分比短暂拉回 0 的抖动
- **Finished runs no longer look unfinished** — the per-channel rows of a multithreaded compression now finish **as soon as their own group is done** rather than all at once at the end: each reaches 100%, fills its bar and replaces the file name with "Channel done". The archive list now completes every row instead of only the first one, and marks the row that actually failed. Also fixes a flicker where the engine's trailing 0% frames briefly pulled a row's percentage back to zero
- **Conflict prompts can no longer hang a run** — cancelling or erroring out of a conflict dialog no longer leaves the progress timer frozen; the compress-side "file could not be opened" dialog no longer deadlocks by waiting on the UI thread; and when no progress window is available the same dialog is no longer re-shown in a tight loop (extraction continues with overwrite, compression with skip). A new `conflict.log` diagnostic (on by default, paths redacted) makes any future hang immediately attributable to the conflict gate, the dialog or the pause wait

## v0.5.2

### 文件说明 / File Description

MantisZip-0.5.2-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.2-Setup-Offline.exe 是离线安装包。MantisZip-0.5.2-Portable.zip 是便携版，解压即用。MantisZip-0.5.2-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.2-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.2-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.2-Portable.zip is the portable version, extract and run. MantisZip-0.5.2-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**新预览格式 / New Preview Formats**

- 音频预览新增 **MP3 / FLAC 内嵌封面显示** — 直接读取 ID3 标签（MP3）与 PICTURE 块（FLAC）中的内嵌封面图并居中展示；无封面时回退显示标题/艺术家大字
- Added **embedded cover art display for MP3 / FLAC audio preview** — reads the embedded cover image from the ID3 tag (MP3) and the PICTURE block (FLAC) and shows it centered; falls back to a large title/artist text when no cover is present

**性能 / Performance**

- **自适应压缩体系** — 压缩对话框与设置新增「加速」选项卡，压缩策略收敛为两个独立开关：**多线程压缩**（可压缩文件走 7z 多线程并发压缩；ZIP 场景由 N 组并行管线承接）与**自适应压缩**（已压缩内容自动转为仅存储、不再重复压缩，仅存储作用范围的格式列表可自定义维护）；两个开关可任意组合独立生效
- **Adaptive compression system** — the compress dialog and Settings gain a "speed-up" tab; the compression strategy converges into two independent switches: **multithreaded compression** (compressible files are compressed concurrently via 7z multithreading, with ZIP routed through the N-group parallel pipeline) and **adaptive compression** (already-compressed content is automatically stored without re-compression, over a customizable store-format list); the two switches combine freely and each works on its own
- **ZIP N 组并行压缩** — 开启「多线程压缩」后 ZIP 经 N 组并行管线压缩：文件按 LPT 贪心算法分组，各组 7z 多线程并发压缩，最后 copy-mode 合并进最终 ZIP（不重压缩）；并行组数**自动按 CPU 核数决策**（约取核数值并限制在 4–16 区间），无需手动设置；总大小超过 ZIP32 上限（约 4GB）时自动禁用并提示
- **ZIP N-group parallel compression** — with "multithreaded compression" enabled, ZIP compression runs through an N-group parallel pipeline: files are split by LPT greedy grouping, each group is compressed concurrently via 7z multithreading, then merged into the final ZIP via copy mode (no re-compression); the group count is **resolved automatically from the CPU core count** (roughly the core count, clamped to 4–16) and needs no manual setting; automatically disabled with a notice when the total size exceeds the ZIP32 limit (~4GB)
- ![压缩加速设置](docs/images/version/v0.5.2/CompressSpeedUpSetting.png)
- **智能并行解压** — 解压线程数改为自动决策：智能模式按磁盘类型给出默认值（SSD / HDD 不同），≥1GB 的大包先用小样本预测试选优；解压对话框线程数默认 0=自动；设置窗口解压页新增并行解压卡片（全局开关 / 智能并行 / SSD·HDD 线程数 / 大包预测试）
- **Smart parallel extraction** — the extraction thread count is now resolved automatically: smart mode picks disk-type-aware defaults (different for SSD vs HDD), and archives ≥1GB run a small-sample pre-test to pick the optimal degree; the extract dialog defaults to thread count 0 = auto; Settings gains a parallel-extraction card (global toggle / smart mode / SSD & HDD thread counts / large-archive pre-test)
- ![解压加速设置](docs/images/version/v0.5.2/ExtractSpeedUpSetting.png)
- **启动速度优化** — 预览面板控件树改为延迟实例化（首帧后空闲预取 + 首次预览兜底），实测整体启动耗时降低约 9%，预览面板构造开销降低约 98%
- **Faster startup** — the preview panel's control tree is now instantiated lazily (idle-time prefetch after the first frame, with a fallback on first preview); measured overall startup time down ~9% and preview-panel construction cost down ~98%

**进度窗口 / Progress Window**

- **统计卡三行结构** — 「完整」信息量下 6 张统计卡重构为三行（图标+标题 / 文件数量 / 文件大小）；已处理卡改纯计数（去掉与总大小卡重复的 N/M 分母）；新增跳过 / 失败 / 已覆盖的终态字节累加统计；缺数据显示「—」
- **Three-row statistics cards** — at "full" info density the six statistics cards are restructured into three rows (icon+title / file count / file size); the processed card shows a pure count (dropping the N/M denominator that duplicated the total-size card); new terminal byte accumulators for skipped / failed / overwritten entries; missing data shows a dash
- ![进度窗口统计卡](docs/images/version/v0.5.2/ProgressCompress.png)
- **通道行左右分组 + 实时压缩率** — 通道行重构为左右两区：左=单文件域（路径中间省略两列 + 文件名恒完整显示 + 文件大小），右=批次域（批序号 / 批进度底纹线 / 合并百分比），批进度底纹替代独立进度条；列表模式新增「压缩后大小 (率)」列（如 `600 KB (50%)`），ZIP 压缩时统计卡区还显示整体压缩汇总
- **Channel rows regrouped with live compression ratios** — each channel row is split into a file area on the left (two middle-ellipsized path columns + always-complete file name + file size) and a batch area on the right (batch index / batch progress underline / merged percentage), replacing separate batch progress bars; list mode gains a "compressed size (ratio)" column (e.g. `600 KB (50%)`), and ZIP compression also shows an overall compression summary
- ![进度窗口通道行](docs/images/version/v0.5.2/ProgressExtract.png)
- **速度与剩余时间全格式可用** — 7z / TAR / GZ 的解压、压缩、删除全路径按真实字节上报进度（此前仅 ZIP），所有格式的速度（B/s）与 ETA 一致生效
- **Speed and ETA now work for every format** — 7z / TAR / GZ extraction, compression and deletion now report true byte-level progress (previously ZIP-only), so speed (B/s) and ETA are consistent across all formats
- **状态行 + 失败明细分层 + 自动关闭倒计时** — 状态行下移到信息区下方（可复制）并带六态状态图标；错误摘要红（整包异常）/ 黄（逐条目跳过）分层显示；关闭逻辑统一（出现错误时自动「钉住」不自动关）；自动关闭延迟可配置（3–60 秒）且倒计时盒常显；「测试压缩包」结果写入窗口状态行与错误摘要；解压完成后可在按钮行直接选择「移入回收站」/「打开文件夹」
- **Status line, layered errors and auto-close countdown** — the status line moved below the info section (copyable) with a six-state icon; error summaries are layered red (archive-level) / yellow (per-entry skips); the close chain is unified (errors auto-pin the window); the auto-close delay is configurable (3–60s) with an always-visible countdown box; "test archive" results are written into the status line and error summary; after extraction you can choose "recycle bin" / "open folder" directly from the button row
- ![状态行 + 失败明细红/黄分层 + 自动关闭倒计时](docs/images/version/v0.5.2/TestErrorStatus.png)
- **显示偏好持久化 + 语言即时刷新** — 内容模式（简洁 / 详细 / 列表）、信息量分级与窗口宽度均记住选择（默认「详细 / 中」）；任务运行中切换语言即时刷新全部文案
- **Persisted display preferences + instant language switch** — content mode (simple / detailed / list), info density and window width are remembered (default: detailed / medium); switching language mid-operation refreshes all texts instantly

**交互 / Interactions**

- 压缩端新增**「文件冲突默认策略」**（对齐解压端）— 可选每次询问 / 覆盖 / 追加 / 自动重命名 / 跳过，设置窗口与压缩对话框均可配置；非「每次询问」时直接按策略执行、不再弹窗
- Added a **default file-conflict strategy for compression** (matching the extract side) — choose ask-each-time / overwrite / add / auto-rename / skip, configurable in both Settings and the compress dialog; anything other than "ask each time" is applied directly without a prompt
- 解压设置窗口新增**「解压后将原压缩包移到回收站」勾选项** — 默认读取全局设置，勾选仅本次解压生效、不写回设置
- The extract settings dialog gained a **"move the original archive to the Recycle Bin after extraction" checkbox** — defaults to the global setting; the choice applies to this extraction only and is not written back
- 7z **字典大小 / 固实块大小支持自定义 MB 输入** — 字典预设从 6 项扩至 11 项（最大 8GB，突破此前 2GB 上限），并支持手动输入任意 MB 值；固实块大小同步支持自定义
- 7z **dictionary size and solid block size now accept custom MB input** — dictionary presets extended from 6 to 11 (up to 8GB, breaking the previous 2GB cap) with free-form MB entry; solid block size supports custom input as well
- ![7z 字典大小/固实块自定义 MB 输入](docs/images/version/v0.5.2/7ZdictSetting.png)
- **帮助弹窗全面 Markdown 化** — 压缩加速 / 并行解压 / 密码管理器 / 日志隐私四处帮助统一改为 Markdown 驱动渲染（支持表格、文本可选中复制），帮助按钮统一为问号图标
- **Help dialogs fully Markdown-driven** — the four help windows (compression speed-up / parallel extraction / password manager / log privacy) now render from localized Markdown (tables supported, text selectable and copyable); help buttons unified as a question-mark icon
- ![帮助弹窗 Markdown 渲染效果](docs/images/version/v0.5.2/HelpDialog.png)

**界面 / UI**

- **图标统一到 Fluent 24 网格** — 界面上的 117 个图标里有 49 个是从别的图标体系带过来的（字体字形坐标系，渲染出来比旁边明显更粗更黑）或手绘杂线；现已按 **Fluent 24 Regular** 统一重画这 50 个（连同 `IconOrientation` 的语义修正：原来画成「图像裂开/禁用」样，现在是表示面板方向的双向箭头；磁力链改为链环、HTML 预览改为代码括号），其余图标不动、资源键名一个没改，界面上的引用零改动
- **Icons unified to the Fluent 24 grid** — of the 117 UI icons, 49 came from other icon systems (font-glyph coordinates, rendering visibly bolder and darker than their neighbours) or were hand-drawn scribbles; 50 of them are now redrawn from **Fluent 24 Regular** (including a semantic fix for `IconOrientation`, which used to look like a broken/disabled image and is now a two-way arrow for panel direction, the magnet link becoming a chain link, and the HTML preview a code bracket), with the rest untouched and not a single resource key renamed, so no call site changed
- **图标显示尺寸与前景色统一** — 图标尺寸此前 14/15/16px 混用，现在统一 16px（21 个界面文件共 109 处）；工具栏与小按钮里缺少前景色的图标现在跟随主题文字色（深色主题下不再出现看不见的黑图标），选中态仍为白色
- **Icon sizes and foregrounds unified** — icon sizes used to mix 14/15/16 px and are now uniformly 16 px (109 sites across 21 files); icons in toolbars and small buttons that had no foreground color now follow the theme's text color (no more invisible black icons on dark themes), while the checked state stays white
- **图标测试窗口新增尺寸矩阵页** — 「测试 → 图标测试」多了第二页：117 个图标 × 16/22/28 三档尺寸 × 浅色/深色背景块并排对照，一屏就能看出每个图标在两种主题、三种显示尺寸下是否协调
- **Icon test window gains a size matrix page** — Test → Icon Test now has a second tab: all 117 icons × three sizes (16/22/28) × light and dark background blocks side by side, so one screen shows whether every icon holds up across both themes and all display sizes
- **切换按钮选中态改用主题强调色** — 结果树视图的「紧凑模式」「显示筛选条件」、路径栏的四个路径标签、进度窗口底部的三个开关，选中时背景此前不变色（是浅灰底 + 白图标，浅色主题下几乎看不清）；现在统一使用主题强调色背景 + 白色图标，未选中态观感不变，浅色/深色主题都清晰
- **Toggle buttons now show the accent color when checked** — the result tree's compact-mode and filter toggles, the four path tabs in the path bar, and the three toggles at the bottom of the progress window used to keep their neutral background when checked (light grey with a white icon, barely legible on light themes); they now use the theme's accent background with a white icon, with the unchecked look unchanged and both themes rendering clearly

**修复 / Fixes**

- **压缩包内删除目录现在真的会删掉** — 在压缩包里选中一个文件夹删除时，此前会静默「成功」：进度条走到 100%、状态显示「删除完成」，刷新后发现文件夹和里面的文件一个都没少。原因是列表里文件夹的路径不带结尾的 `/`、而压缩包内的条目带 `/`，逐条精确比较一条都对不上，快路径又不校验命中。现在删除按「该条目 或 该文件夹下的全部条目」匹配（结尾有没有 `/` 都行、不区分大小写，`a` 也不会误伤 `ab` 文件夹），一个都没命中时明确报「压缩包中不存在条目」而不再假装成功；只读格式（如 tar.gz）直接禁用删除入口，删除前还会先确认「其下 N 个文件（共 x MB）」；删除一完成文件列表就刷新，不用等进度窗口自动关闭的读秒走完
- **Deleting a folder inside an archive now really deletes it** — deleting a selected folder used to silently "succeed": the progress bar reached 100% and the status line said "Delete complete", yet after refreshing the folder and every file inside were still there. The listed folder path has no trailing `/` while archive entries do, so the entry-by-entry exact comparison matched nothing, and the fast path never validated a hit. Deletion now matches "this entry or anything under that folder" (trailing `/` optional, case-insensitive, and `a` no longer touches an `ab` folder), reports "Entry not found in archive" when nothing matches instead of pretending success, disables the delete entry points for read-only formats (e.g. tar.gz), and asks for confirmation showing "the N file(s) inside it (x MB)" first; the file list now refreshes the moment the deletion finishes instead of waiting for the progress window's auto-close countdown
- **7z 包删除不存在的条目不再白跑一遍** — 在 7z 压缩包里删除一个不存在的条目时，此前会把整个包解压到临时目录再原样重新打包（大包上白等几十秒到几分钟，还有条目属性与时间戳丢失的风险）；现在在动手之前就报错
- **Deleting a missing entry from a 7z archive no longer rewrites the whole archive** — it used to extract the entire archive to a temp folder and repack it unchanged (tens of seconds to minutes on large archives, with a risk of losing entry attributes and timestamps); it now fails fast before doing any work

- 修复**预览窗格宽度缩水** — 拖动分隔条调整预览面板尺寸后，重新打开应用时面板会缩回最小；原因是尺寸记忆只记录了固定像素值，未保存过布局时拖出的是比例（Star）尺寸而被丢弃。现同时记录像素与比例两种尺寸并持久化，恢复后比例尺寸随窗口缩放、像素尺寸保持固定
- Fixed **the preview pane shrinking to its minimum width** — after resizing the preview panel by dragging the splitter, reopening the app collapsed it back to the minimum; the cause was that the size memory only stored fixed pixel values and discarded the proportional (Star) size produced when no layout had been saved yet. It now records and persists both pixel and proportional sizes; on restore, proportional sizes scale with the window while pixel sizes stay fixed
- 修复**加密压缩包（RAR/7z）「测试压缩包」静默失败** — 此前加密包测试只从会话缓存读密码，无会话密码时测试接口快速返回失败，状态栏仅显示「测试失败」且无任何提示。现测试前先对齐解压/打开流程解析密码：会话缓存 → 密码库自动匹配 → 密码对话框（含快速验证，错密码循环重试）；取消时提示「已取消 - 需要密码」并中止，不再假失败
- Fixed **silent "Test archive" failure on encrypted RAR/7z archives** — the test previously read the password only from the session cache; with no session password the test API quickly returned false and the status bar showed only "test failed" with no prompt. The test now resolves the password exactly like open/extract first: session cache → password library auto-match → password dialog (with quick verification and retry on wrong password); cancelling shows "Cancelled - password required" and aborts instead of falsely failing
- 修复**测试压缩包时进度条不动** — 底层 `TestArchiveAsync` 此前在 `Check()`（=7z.dll 整包提取校验语义）阶段不订阅任何进度事件，同时校验完后还冗余地对每个条目再解压一次（约 2 倍工作量）。现改为消费校验阶段的 `FileExtractionFinished` 事件逐条目上报进度，并删除冗余的逐条目二次解压；实测 130MB 未加密 RAR 测试由约 1.4s 降至约 0.8s，且加密/未加密 RAR、7z 测试均实时显示进度
- Fixed **the progress bar not moving during "Test archive"** — `TestArchiveAsync` previously subscribed to no progress events during `Check()` (the 7z.dll full-extraction verify), and afterwards redundantly extracted every entry again (~2x the work). It now reports per-entry progress from the `FileExtractionFinished` events raised during verification and drops the redundant per-entry re-extraction; measured 130MB unencrypted RAR test dropped from ~1.4s to ~0.8s, and both encrypted and unencrypted RAR and 7z tests now show live progress
- 修复**非加密压缩包误报「密码匹配」** — 密码快速验证在压缩包不含加密条目时对任意密码都返回成功，导致非加密包被误判为已匹配密码；现无加密条目时直接短路返回，不再误报
- Fixed **false "password matched" reports on non-encrypted archives** — quick password verification returned success for any password when the archive had no encrypted entries, misclassifying non-encrypted archives; it now short-circuits when there are no encrypted entries
- 修复**损坏 ZIP 被静默通过** — 引擎此前用 SharpCompress 的裸流读取条目（不校验 CRC），导致「数据被改动但仍可解码」的损坏条目（如 stored 条目字节翻转、CRC 字段错）在「测试压缩包」与解压时均不报错、静默解出错误内容。现改走官方 CRC 校验路径：损坏条目在测试中判为失败，解压时逐条目报告**「数据损坏（CRC 校验失败）」**并删除已写出的损坏文件、不再中止整批；加密包（含 WinZip AES AE-2）、CRC 不可用等边界由官方路径自动跳过，不会误报
- Fixed **corrupted ZIPs passing silently** — the engine previously read entries through SharpCompress's raw stream (which does not verify CRC), so damaged-but-decodable entries (e.g. a bit-flipped stored entry, or a wrong CRC field) passed both "test archive" and extraction with no error and silently produced wrong output. It now uses the official CRC-validating path: damaged entries fail the test and, on extraction, are reported per-entry as **"Data corruption (CRC check failed)"** with the corrupt output deleted and the rest of the batch continuing; edge cases such as encrypted archives (incl. WinZip AES AE-2) and unavailable CRC are skipped automatically by the official path, so there are no false positives
- 压缩/解压**出错信息全面本地化与分层** — 整包级错误（文件未找到 / 无权限 / 目录不存在 / 压缩包损坏 / 已加密）不再直接弹原始异常文本，改为映射到本地化文案，原始异常信息保留在可展开的详情中；逐条目失败原因（损坏 / 加密 / 读取失败等）会同时写入状态行与失败明细；弹窗与状态行不再出现「操作失败：」等冗余前缀。含两个状态行修复：测试校验完成后状态行不再一直卡在「正在准备…」，出错后状态行不再被反复覆盖刷新
- **Localized and layered error messages for compression / extraction** — archive-level errors (file not found / access denied / directory missing / corrupted archive / encrypted) no longer surface as raw exception text: they are mapped to localized messages, with the original exception kept in an expandable detail; per-entry failure reasons (corrupted / encrypted / read failure, etc.) are written to both the status line and the failure list; redundant prefixes such as "Operation failed:" are gone from prompts and status lines. Includes two status-line fixes: it no longer stays stuck at "preparing…" after verification completes, and error states are no longer overwritten by repeated refreshes
- 修复**损坏的 7z / RAR 压缩包被误判为「已加密」** — 此前损坏包（头部结构异常）会触发「请输入密码」提示，输入正确密码也无济于事；现按头部结构区分「损坏」与「加密」，损坏包给出正确的损坏提示
- Fixed **corrupted 7z / RAR archives being misclassified as encrypted** — damaged archives (with a broken header structure) used to trigger the "enter password" prompt, which never succeeded even with the correct password; header-structure inspection now distinguishes "corrupted" from "encrypted" and reports the actual damage
- 修复**Windows 文件关联失效系列问题** — 关联注册统一收口到 RegistryHost（不再散落多处直连注册表导致部分写字段丢失）；修复升级安装后残留悬空的 UserChoice 选择导致关联被系统拒绝；修复关联后文件图标缺失（补 DefaultIcon）；卸载/重装时清理旧版本遗留的 ProgId；启动时自动检测并修复被第三方软件篡改的关联项；写注册表后广播 SHChangeNotify， Explorer 图标与关联即时刷新、无需重启或重启 Explorer；卸载时通过 RunOnce 钩子清理注销后残留的注册数据
- Fixed **a series of Windows file-association failures** — association registry writes are now funneled through a single RegistryHost (previously scattered direct writes could drop sub-keys); dangling UserChoice entries left behind by upgrades no longer make the system reject the association; a missing DefaultIcon is now supplied so associated files keep their icon; legacy ProgIds from old installs are cleaned up on uninstall/reinstall; associations tampered with by third-party tools are auto-detected and repaired at startup; SHChangeNotify is broadcast after registry writes so Explorer refreshes icons and associations immediately, without restarting the app or Explorer; a RunOnce hook cleans up leftover registry data after uninstall
- CLI 压缩/解压命令**退出路径统一收口 AppShutdown** — 此前 12 条直接退出路径各自收尾，可能出现日志未落盘或进程驻留；现统一走关停流程后再退出
- CLI compress/extract commands now **exit through the unified AppShutdown path** — 12 direct-exit paths previously did their own teardown, which could leave logs unflushed or the process lingering; all exits now go through the unified shutdown flow
- 修复**未打开压缩包时拖入文件/目录后点「压缩」无反应** — 拖入路径能预填进压缩对话框，但点「压缩」关闭对话框后没有接上执行管道，压缩静默不执行；现拖入压缩与「新建压缩包」走同一执行链（选项拷贝回传 → 构建压缩请求 → 进度窗口 → 冲突/错误弹窗），行为完全一致
- Fixed **clicking "Compress" after dropping files/folders into the main window doing nothing** — dropped paths did pre-fill the compress dialog, but nothing was wired up after clicking "Compress" and closing it, so the compression silently never ran; drag-in compression now goes through the exact same execution chain as "New Archive" (dialog options copied back → request built → progress window → conflict/error prompts)

**依赖升级 / Dependency Upgrades**

- SixLabors.ImageSharp 安全升级 3.1.5 → 4.1.3，并覆盖 SQLitePCLRaw 原生库至 3.53.3
- Security-upgraded SixLabors.ImageSharp from 3.1.5 to 4.1.3 and overlaid SQLitePCLRaw native binaries at 3.53.3

## v0.5.1

### 文件说明 / File Description

MantisZip-0.5.1-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.5.1-Setup-Offline.exe 是离线安装包。MantisZip-0.5.1-Portable.zip 是便携版，解压即用。MantisZip-0.5.1-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

MantisZip-0.5.1-Setup-WebSetup.exe requires internet during installation. MantisZip-0.5.1-Setup-Offline.exe is a fully offline installer. MantisZip-0.5.1-Portable.zip is the portable version, extract and run. MantisZip-0.5.1-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

**新预览格式 / New Preview Formats**

- 新增 **APNG 动画预览** — 通过 `acTL` 块魔数检测识别，与 GIF 统一走动画通道，支持逐帧播放与透明背景棋盘格
- Added **APNG animated preview** — detected via the `acTL` chunk magic number, handled uniformly with GIF in the animation path; supports frame-by-frame playback and the transparency checkerboard
- ![APNG 动画预览](docs/images/version/v0.5.1/ApngPreview.png)
- 新增 **TGA 预览** — 使用 ImageSharp 解码，并修复了红蓝通道交换导致颜色错误的问题
- Added **TGA preview** — decoded via ImageSharp, with a fix for swapped red/blue channels that caused incorrect colors
- ![TGA 预览](docs/images/version/v0.5.1/TgaPreview.png)

**交互 / Interactions**

- **菜单快捷键真正生效** — 此前菜单上标注的快捷键（Ctrl+O / Ctrl+N / Ctrl+W / Ctrl+E / F5）**只显示文字、按下无反应**（Avalonia 的 `MenuItem.InputGesture` 仅负责显示，不处理按键）；现已全部注册为全局快捷键
- **Menu shortcuts now actually work** — the shortcuts shown in the menus (Ctrl+O / Ctrl+N / Ctrl+W / Ctrl+E / F5) previously only *displayed* their key text and did nothing when pressed (in Avalonia, `MenuItem.InputGesture` is display-only); they are now registered as real global shortcuts
- **新增常用快捷键** — Ctrl+Shift+L（打开压缩包所在目录）、Ctrl+Shift+E（原地解压）、Ctrl+Shift+T（解压到同名文件夹）、Ctrl+T（测试压缩包完整性）、Ctrl+Shift+A（向压缩包添加文件）、Ctrl+P（显示/隐藏预览面板）、Ctrl+Shift+V（切换文件列表视图）、Ctrl+Shift+I（显示/隐藏信息面板）、Ctrl+Shift+C（复制条目完整路径）、Ctrl+,（设置）
- **New common shortcuts** — Ctrl+Shift+L (open archive location), Ctrl+Shift+E (extract here), Ctrl+Shift+T (extract to folder of the same name), Ctrl+T (test archive integrity), Ctrl+Shift+A (add files to archive), Ctrl+P (toggle preview panel), Ctrl+Shift+V (cycle file list view), Ctrl+Shift+I (toggle info panel), Ctrl+Shift+C (copy full path of the selected entry), Ctrl+, (settings)
**性能 / Performance**

- **ZIP 并行解压** — 多实例并行 + 批次复用（Round-Robin 分批 + 实例复用），解压缓冲区 256KB → 4MB
- **Parallel ZIP extraction** — multi-instance parallelism with batch reuse (Round-Robin batching + instance reuse); extraction buffer raised from 256KB to 4MB
- ![并行解压](docs/images/version/v0.5.1/ParallelExtract.png)
- **7z 多线程压缩（`mt=on`）** — 实测 100 × 1MB 随机数据加速 **4.63x**，压缩对话框与设置窗口双入口开关
- **7z multithreaded compression (`mt=on`)** — measured 4.63x speedup on 100 × 1MB random data; toggles available in both the compress dialog and Settings
- 新增**并行解压线程数**设置项（1–16，默认随 CPU 核数，`1` 为串行回退）
- Added a **parallel extraction thread count** setting (1–16, defaults to CPU core count; `1` falls back to serial)

**交互 / Interactions**

- 解压目标目录选择器新增**左下通用参数区**，首个参数项为**「保留完整路径」**开关 — 修复「预览所见 ≠ 实际落盘」：此前对话框只返回路径，调用方拿到路径后回头独立读设置，用户在预览阶段无法表达意图；现改为强类型 `ExtractPickResult` 贯穿两个有对话框的消费点
- The extract folder picker gained a **generic options region** at the bottom left, whose first option is a **"Preserve full path"** toggle — fixing the "preview ≠ actual extraction" mismatch: the dialog previously returned only a path and callers re-read the setting afterwards, so the user could not express intent while previewing; a strongly-typed `ExtractPickResult` now carries it through both dialog-driven call sites
- ![保留完整路径](docs/images/version/v0.5.1/PreserveFullPathToggle.png)
- 自定义文件选择器新增**自定义文件类型**与**建议文件名**，添加文件支持选择文件夹，密码管理器导入导出改用自定义选择器
- The custom file picker now supports **custom file types** and **suggested file names**; adding files accepts folders, and password manager import/export moved to the custom picker
- 拖拽解压目标检测失败时改用带解压预览的自定义对话框兜底
- Drag extraction now falls back to the custom dialog with extraction preview when target detection fails

**新增语言 / New Language**

- 新增**繁体中文（zh-TW）** 语言支持
- Added **Traditional Chinese (zh-TW)** language support

**界面 / UI**

- **图标统一到 Fluent 24 网格** — 界面上的 117 个图标里有 49 个是从别的图标体系带过来的（字体字形坐标系，渲染出来比旁边明显更粗更黑）或手绘杂线；现已按 **Fluent 24 Regular** 统一重画这 50 个（连同 `IconOrientation` 的语义修正：原来画成「图像裂开/禁用」样，现在是表示面板方向的双向箭头；磁力链改为链环、HTML 预览改为代码括号），其余图标不动、资源键名一个没改，界面上的引用零改动
- **Icons unified to the Fluent 24 grid** — of the 117 UI icons, 49 came from other icon systems (font-glyph coordinates, rendering visibly bolder and darker than their neighbours) or were hand-drawn scribbles; 50 of them are now redrawn from **Fluent 24 Regular** (including a semantic fix for `IconOrientation`, which used to look like a broken/disabled image and is now a two-way arrow for panel direction, the magnet link becoming a chain link, and the HTML preview a code bracket), with the rest untouched and not a single resource key renamed, so no call site changed
- **图标显示尺寸与前景色统一** — 图标尺寸此前 14/15/16px 混用，现在统一 16px（21 个界面文件共 109 处）；工具栏与小按钮里缺少前景色的图标现在跟随主题文字色（深色主题下不再出现看不见的黑图标），选中态仍为白色
- **Icon sizes and foregrounds unified** — icon sizes used to mix 14/15/16 px and are now uniformly 16 px (109 sites across 21 files); icons in toolbars and small buttons that had no foreground color now follow the theme's text color (no more invisible black icons on dark themes), while the checked state stays white
- **图标测试窗口新增尺寸矩阵页** — 「测试 → 图标测试」多了第二页：117 个图标 × 16/22/28 三档尺寸 × 浅色/深色背景块并排对照，一屏就能看出每个图标在两种主题、三种显示尺寸下是否协调
- **Icon test window gains a size matrix page** — Test → Icon Test now has a second tab: all 117 icons × three sizes (16/22/28) × light and dark background blocks side by side, so one screen shows whether every icon holds up across both themes and all display sizes
- **切换按钮选中态改用主题强调色** — 结果树视图的「紧凑模式」「显示筛选条件」、路径栏的四个路径标签、进度窗口底部的三个开关，选中时背景此前不变色（是浅灰底 + 白图标，浅色主题下几乎看不清）；现在统一使用主题强调色背景 + 白色图标，未选中态观感不变，浅色/深色主题都清晰
- **Toggle buttons now show the accent color when checked** — the result tree's compact-mode and filter toggles, the four path tabs in the path bar, and the three toggles at the bottom of the progress window used to keep their neutral background when checked (light grey with a white icon, barely legible on light themes); they now use the theme's accent background with a white icon, with the unchecked look unchanged and both themes rendering clearly

**修复 / Fixes**

- **压缩包内删除目录现在真的会删掉** — 在压缩包里选中一个文件夹删除时，此前会静默「成功」：进度条走到 100%、状态显示「删除完成」，刷新后发现文件夹和里面的文件一个都没少。原因是列表里文件夹的路径不带结尾的 `/`、而压缩包内的条目带 `/`，逐条精确比较一条都对不上，快路径又不校验命中。现在删除按「该条目 或 该文件夹下的全部条目」匹配（结尾有没有 `/` 都行、不区分大小写，`a` 也不会误伤 `ab` 文件夹），一个都没命中时明确报「压缩包中不存在条目」而不再假装成功；只读格式（如 tar.gz）直接禁用删除入口，删除前还会先确认「其下 N 个文件（共 x MB）」；删除一完成文件列表就刷新，不用等进度窗口自动关闭的读秒走完
- **Deleting a folder inside an archive now really deletes it** — deleting a selected folder used to silently "succeed": the progress bar reached 100% and the status line said "Delete complete", yet after refreshing the folder and every file inside were still there. The listed folder path has no trailing `/` while archive entries do, so the entry-by-entry exact comparison matched nothing, and the fast path never validated a hit. Deletion now matches "this entry or anything under that folder" (trailing `/` optional, case-insensitive, and `a` no longer touches an `ab` folder), reports "Entry not found in archive" when nothing matches instead of pretending success, disables the delete entry points for read-only formats (e.g. tar.gz), and asks for confirmation showing "the N file(s) inside it (x MB)" first; the file list now refreshes the moment the deletion finishes instead of waiting for the progress window's auto-close countdown
- **7z 包删除不存在的条目不再白跑一遍** — 在 7z 压缩包里删除一个不存在的条目时，此前会把整个包解压到临时目录再原样重新打包（大包上白等几十秒到几分钟，还有条目属性与时间戳丢失的风险）；现在在动手之前就报错
- **Deleting a missing entry from a 7z archive no longer rewrites the whole archive** — it used to extract the entire archive to a temp folder and repack it unchanged (tens of seconds to minutes on large archives, with a risk of losing entry attributes and timestamps); it now fails fast before doing any work

- 修复**拖拽添加中文文件到压缩包后文件名乱码** — 底层 ZIP 重写器写入 UTF-8 文件名时未置 UTF-8 标志（bit 11），违反 ZIP 规范（APPNOTE 6.4.4），导致 7-Zip / WinRAR / 资源管理器 / unzip 等外部工具按 CP437 解码显示乱码。因应用内读取有编码回退启发式兜底，故仅在外部工具中显现
- Fixed **garbled file names when drag-and-dropping Chinese-named files into an archive** — the ZIP rewriter wrote UTF-8 file names without the UTF-8 flag (bit 11), violating the ZIP spec (APPNOTE 6.4.4), so external tools (7-Zip / WinRAR / Explorer / unzip) decoded them as CP437 and showed mojibake. The bug stayed invisible inside the app because its reader falls back with an encoding heuristic
- 修复**删除压缩包内文件时损坏其它条目** — 重写器此前固定按 UTF-8 解码文件名、再用另一种编码写回，「解码→重编码」往返会破坏非 UTF-8 编码的条目；现在既有条目的文件名原始字节被原样保留，删除某个文件不再影响无关文件
- Fixed **deleting one file could corrupt unrelated entries** — the rewriter previously decoded every file name as UTF-8 and re-encoded it with a different encoding; that decode→re-encode round trip mangled non-UTF-8 entries. Original file name bytes are now preserved verbatim, so deleting a file never touches the others
- 修复**添加/删除文件时忽略「ZIP 文件名编码」设置** — 引擎此前靠包内标志位猜测编码，用户设置不生效；现与压缩对话框一致，按设置写入
- Fixed **the "ZIP file name encoding" setting being ignored when adding or deleting files** — the engine used to guess the encoding from archive flags instead of the user's setting; it now honours the setting, matching the compress dialog
- 批量修复 7 项设置读取失效 — 压缩默认值、解压后删包、启动清理临时目录、提权开关等设置项改动后不生效
- Fixed 7 settings that failed to take effect — compression defaults, delete-archive-after-extract, clean-temp-on-startup, elevation toggle, and others
- 修复**点击压缩包内任意条目（含目录）后应用无提示直接退出** — 预览面板把 WebView 常驻在活动视觉树里，导致**任何**预览（目录、不支持预览的格式等）都会去初始化 WebView2；而 WebView2 初始化失败的异步异常是在 UI 线程上抛出的，栈上早已跳出预览调用，程序又没有订阅未处理异常，于是直接终止进程（表现为 `E_ACCESSDENIED` 或 `RPC_E_CHANGED_MODE`）。现改为**仅预览 HTML 时才惰性创建** WebView，目录条目直接提示「不支持预览」，并加入未处理异常守卫 —— WebView2 不可用时自动降级为原生控件渲染，而不是崩溃。**无需安装或下载任何额外组件**
- Fixed **the app exiting silently when clicking any entry in an archive (including folders)** — the preview panel kept a WebView permanently in the live visual tree, so *any* preview (folders, unsupported formats, etc.) tried to initialize WebView2; that initialization failure raises an asynchronous exception on the UI thread, by which point the stack has already unwound past the preview call and nothing was subscribed to unhandled exceptions, so the process was terminated (surfacing as `E_ACCESSDENIED` or `RPC_E_CHANGED_MODE`). The WebView is now created **lazily, only for HTML previews**, folder entries short-circuit to an "unsupported preview" notice, and an unhandled-exception guard makes an unavailable WebView2 fall back to native control rendering instead of crashing. **No extra component needs to be installed or downloaded**

**依赖升级 / Dependency Upgrades**

- Avalonia 12.0.4 → 12.1.2 全栈升级，NuGet 核心依赖全面升级
- Upgraded Avalonia from 12.0.4 to 12.1.2 across the stack, plus a broad upgrade of core NuGet dependencies

## v0.5.0

### 版本介绍 / Version Introduction

这是 MantisZip 的一次**大版本更新**，核心框架从 WPF 完全迁移到 Avalonia，界面全面重构，安装包大幅精简。主要更新内容：

This is a **major version update** of MantisZip: the core framework has fully migrated from WPF to Avalonia, the UI has been completely rebuilt, and the installer has been significantly slimmed down. Key highlights:

**框架与架构 / Framework & Architecture**
- **核心框架从 WPF 迁移到 Avalonia**（.NET 10），界面全面重构，WPF 版已完全删除
- **Core framework migrated from WPF to Avalonia** (.NET 10), UI completely rebuilt; the WPF version has been fully removed
- **去除 WebView2 依赖** — HTML/Markdown/PDF/SVG 全部改为原生渲染，安装包大幅精简，安装不再需要额外运行时
- **WebView2 dependency removed** — HTML/Markdown/PDF/SVG all rendered natively, installer significantly slimmed down, no extra runtime needed during installation
- **自实现 GIF 解码器与字体预览引擎** — GIF 动画不再依赖 WpfAnimatedGif；字体预览改用 HarfBuzzSharp+SkiaSharp，支持自动连字检测
- **Self-implemented GIF decoder and font preview engine** — GIF animation no longer relies on WpfAnimatedGif; font preview uses HarfBuzzSharp+SkiaSharp rendering with automatic ligature detection
- 新增 **Animated WebP** 动画预览，与 GIF 统一处理
- Added **Animated WebP** preview, handled uniformly with GIF

**预览能力 / Preview Capabilities**
- 新增 **Office 文档内容预览** — DOCX 大纲导航+全文+表格、XLSX DataGrid 表格、PPTX 原始坐标定位预览（WPF 版仅显示元数据）
- Added **Office document content preview** — DOCX outline navigation + full text + tables, XLSX DataGrid tables, PPTX original-coordinate positioned preview (WPF version only showed metadata)
- **元数据信息面板可配置** — 字段排布自定义，独立配置文件持久化
- **Configurable metadata info panel** — custom field layout, persisted in a separate config file
- 新增 **目标目录树预览** 控件，在压缩与解压窗口可查看将要生成的文件结构，如果有文件冲突会高亮提示。
- Added **result preview tree** control — the compress/extract dialogs show the file structure that will be produced, with conflicts highlighted.

**交互 / Interactions**
- **拖拽双向** — 从窗口拖文件到资源管理器**实时解压**（Win32 覆层三色指示+动态光标+Esc 取消）；从资源管理器拖文件**添加到压缩包**（绿色覆层即时提示）
- **Bidirectional drag & drop** — drag files from the window to Explorer for **real-time extraction** (Win32 overlay three-color indicator + dynamic cursor + Esc cancel); drag files from Explorer to **add them to the archive** (green overlay instant feedback)
- **自定义文件选择器** — 多选累积、目录树、收藏/历史/窗口速选、盘符下拉、文件类型筛选，替代系统对话框
- **Custom file picker** — multi-select accumulation, directory tree, favorites/history/windows quick-pick, drive dropdown, file type filter; replaces system dialogs

**外观 / Appearance**
- **紧凑度模式** — Compact/Normal/Loose 三档间距与控件高度，运行时切换无需重启
- **Compactness mode** — Compact/Normal/Loose spacing and control heights, switchable at runtime without restart
- **主题三态化** — 跟随系统 / 亮色 / 暗色（WPF 版仅亮/暗），新增全局界面字体设置
- **Theme tri-state** — System / Light / Dark (WPF version only had Light/Dark); new global UI font setting
- 新增**目录树自动展开**开关 — 自动展开到当前浏览位置
- Added **auto-expand directory tree** toggle — automatically expands to the currently browsed location

### 文件说明 / File Description

- MantisZip-0.5.0-Setup-WebSetup.exe 是需要联网才能安装的。
- MantisZip-0.5.0-Setup-Offline.exe 是离线安装包。
- MantisZip-0.5.0-Portable.zip 是便携版，解压即用。
- MantisZip-0.5.0-Portable-Web.zip 是无依赖便携版，需要电脑安装有 .NET 10 运行时才能正常使用。

- MantisZip-0.5.0-Setup-WebSetup.exe requires internet during installation. 
- MantisZip-0.5.0-Setup-Offline.exe is a fully offline installer. 
- MantisZip-0.5.0-Portable.zip is the portable version, extract and run. 
- MantisZip-0.5.0-Portable-Web.zip is a dependency-free portable version that requires the .NET 10 runtime to be installed on your computer.

### 更新内容 / Changelog

- 核心框架从 WPF 迁移到 Avalonia（.NET 10 跨平台就绪，MVVM 架构重构），WPF 版已完全删除
- Core framework migrated from WPF to Avalonia (.NET 10, cross-platform ready, MVVM architecture); the WPF version has been fully removed
- ![主窗口](docs/images/version/v0.5.0/MainWindow.png)
- 移除 WebView2 依赖 — HTML/Markdown 改为原生控件树渲染（ReverseMarkdown→Markdig），PDF 改为 PdfPig+SkiaSharp 逐页位图，SVG 改为 Svg.Skia 栅格化；安装不再需要 WebView2 Runtime
- Removed WebView2 dependency — HTML/Markdown rendered as native control trees (ReverseMarkdown→Markdig), PDF rendered page-by-page via PdfPig+SkiaSharp, SVG rasterized via Svg.Skia; no WebView2 Runtime required
- ![HTML 预览](docs/images/version/v0.5.0/HtmlPreview.png)
- 自实现 GIF 解码器与字体预览引擎 — GIF 动画不再依赖 WpfAnimatedGif；字体预览改用 HarfBuzzSharp+SkiaSharp 位图渲染（含自动连字检测）
- Self-implemented GIF decoder and font preview engine — GIF animation no longer relies on WpfAnimatedGif; font preview uses HarfBuzzSharp+SkiaSharp bitmap rendering (with automatic ligature detection)
- ![字体预览](docs/images/version/v0.5.0/FontPreview.png)
- 新增 Animated WebP 动画预览 — 与 GIF 动画统一处理，静态 WebP 保持图片预览
- Added Animated WebP preview — unified with GIF animation handling; static WebP stays as image preview
- GIF/动画透明棋盘格切换 — 🏁 按钮切换透明背景显示
- GIF/animated transparency checkerboard toggle — 🏁 button switches transparent background display
- 新增 Office 文档内容预览 — DOCX 大纲导航+全文+真 Grid 表格、XLSX DataGrid 表格、PPTX 原始坐标定位预览（WPF 版仅显示元数据）
- Added Office document content preview — DOCX outline navigation + full text + real Grid tables, XLSX DataGrid tables, PPTX original-coordinate positioned preview (WPF version only showed metadata)
- ![DOCX 预览](docs/images/version/v0.5.0/OfficeDocx.png)
- ![XLSX 预览](docs/images/version/v0.5.0/OfficeXlsx.png)
- ![PPTX 预览](docs/images/version/v0.5.0/OfficePptx.png)
- 打开压缩包自动展示注释 — 支持 ZIP 注释（GBK/UTF-8 编码兼容）与 RAR5 注释读取
- Archive comments shown automatically on open — supports ZIP comments (GBK/UTF-8 compatible) and RAR5 comment reading
- 新增紧凑度模式 — Compact/Normal/Loose 三档间距与控件高度，运行时切换无需重启
- Added compactness mode — Compact/Normal/Loose spacing and control heights, switchable at runtime without restart
- 新增全局界面字体设置
- Added global UI font setting
- 主题三态化 — 跟随系统 / 亮色 / 暗色（WPF 版仅亮/暗）
- Theme tri-state — System / Light / Dark (WPF version only had Light/Dark)
- ![外观设置](docs/images/version/v0.5.0/AppView.png)
- 新增结果预览面板 — 压缩/解压设置窗口实时文件树预览，冲突高亮、过滤灰显、精简模式、异步加载
- Added result preview panel — real-time file tree preview in compress/extract dialogs with conflict highlighting, filtered ghosting, compact mode, async loading
- ![结果预览面板](docs/images/version/v0.5.0/ResultPreviewPanel.png)
- 元数据信息面板可配置 — 字段排布自定义（信息栏/内容区顶部/隐藏+行+顺序），独立配置文件持久化
- Configurable metadata info panel — custom field layout (info panel / content top / hidden + row + order), persisted in a separate config file
- ![元数据面板设置](docs/images/version/v0.5.0/MetadataPanelSettings.png)
- 自定义文件选择器 — 多选累积、目录树、收藏/历史/窗口速选、盘符下拉、文件类型筛选，替代系统对话框
- Custom file picker — multi-select accumulation, directory tree, favorites/history/windows quick-pick, drive dropdown, file type filter; replaces system dialogs
- ![自定义文件选择器](docs/images/version/v0.5.0/CustomFilePicker.png)
- 可排序默认路径优先级 — context/explorer/recent/custom 四来源可排序，支持手动路径与桌面兜底
- Sortable default path priority — context/explorer/recent/custom sources sortable, with manual path and desktop fallback
- ![路径优先级设置](docs/images/version/v0.5.0/PathPriority.png)
- 拖拽直接解压新模型 — 拖出压缩包到 Explorer 目标目录实时解压，Win32 覆层三色状态指示 + 动态光标 + Esc 取消
- New drag-to-extract model — drag archive onto an Explorer target directory to extract in real time; Win32 overlay three-color state indicator + dynamic cursor + Esc cancel
- ![拖拽直接解压](docs/images/version/v0.5.0/DragExtract.gif)
- 新增目录树自动展开开关 — 自动展开到当前浏览位置
- Added auto-expand directory tree toggle — automatically expands to the currently browsed location
- ![目录树自动展开](docs/images/version/v0.5.0/AutoExpandTree.png)
- 拖拽添加到压缩包 — 从资源管理器拖文件/文件夹到 MantisZip 窗口即可添加到当前目录，拖入压缩包一键切换打开，窗口内绿色覆层即时提示可添加状态
- Added drag-to-add — drag files/folders from Explorer onto the MantisZip window to add them to the current folder; dropping an archive switches to it; a green in-window overlay instantly shows addable state
![拖拽添加到压缩包](docs/images/version/v0.5.0/DragAdd.gif)
- 文件列表列排序增强 — 点击列头三态循环（升序→降序→恢复原始顺序）+ 列头箭头指示 + 排序状态跨会话持久化
- Enhanced file list column sorting — clicking a column header cycles ascending → descending → original order, with header arrow indicator and cross-session sort persistence
- ![列排序增强](docs/images/version/v0.5.0/ColumnSort.png)
- 目录行聚合显示 — 目录行大小/日期/压缩后大小由子树聚合得出（大小=子树文件之和、日期=最新文件时间），一眼看清目录内容规模
- Directory row aggregation — directory rows show aggregated size/date/compressed size from their subtree (size = sum of contained files, date = newest file), so folder sizes are visible at a glance
- 保存布局 — 拖动列宽/预览面板调整后可一键保存，「查看」菜单保留布局项，下次启动自动恢复
- Save layout — after resizing columns or the preview panel, save once and it restores automatically on next launch (View menu → "Save Layout")

## v0.4.5

### 文件说明 / File Description

MantisZip-0.4.5-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.4.5-Setup-Offline.exe 是离线安装包。MantisZip-0.4.5-Portable.zip 是便携版，解压即用。

MantisZip-0.4.5-Setup-WebSetup.exe requires internet during installation. MantisZip-0.4.5-Setup-Offline.exe is a fully offline installer. MantisZip-0.4.5-Portable.zip is the portable version, extract and run.

### 更新内容 / Changelog

- 完成 [压缩选项增强](.omo/plans/已完成/compression-options-enhancement.md) 计划 — 7z 字典大小、固实块、Word Size、匹配器可配置；ZIP 压缩方法（Deflate/Deflate64/BZip2/LZMA/PPMd/Store）可配置；ZIP/7z 加密方式可配置，7z 支持加密文件名开关
- Completed [Compression Options Enhancement](.omo/plans/已完成/compression-options-enhancement.md) plan — configurable 7z dictionary size, solid block, word size, match finder; configurable ZIP compression method (Deflate/Deflate64/BZip2/LZMA/PPMd/Store); configurable ZIP/7z encryption method, 7z encrypt headers toggle
- ![压缩选项增强](docs/images/version/v0.4.5/CompressionOptions.png)
- 完成 [文件过滤功能](.omo/plans/已完成/file-filter-feature.md) 计划 — 支持按扩展名、文件名、尺寸、日期过滤，可保存为命名预设
- Completed [File Filter](.omo/plans/已完成/file-filter-feature.md) plan — filter by extension, filename, size, or date range; supports named presets persisted in settings
- ![文件过滤](docs/images/version/v0.4.5/FileFilter.png)
- 新增便携模式，CI 自动生成 Portable 压缩包
- Added portable mode; CI automatically generates Portable zip
- 解压路径统一 — `ExtractSelectedAsync` 改为调用引擎 `ExtractEntriesAsync`
- Unified extract path — `ExtractSelectedAsync` now delegates to engine `ExtractEntriesAsync`
- 视图菜单新增"隐藏预览信息"开关，预览信息面板可独立显隐控制
- Added "Hide Preview Info" toggle in View menu for independent control of preview info panel visibility
- ![隐藏预览信息](docs/images/version/v0.4.5/PreviewInfoToggle.png)
- 可配置双击行为 — 设置窗口新增"双击压缩包"选项（打开/原地解压/智能原地解压/打开解压窗口），`--open` CLI 按配置路由 (#16)
- Configurable double-click behavior — new "double-click archive" option in Settings (open/extract-here/smart-extract/extract-dialog); `--open` CLI routes accordingly
- ![可配置双击行为](docs/images/version/v0.4.5/DoubleClickAction.png)
- 解压后自动删除原压缩包 — 新增"解压完成后将原压缩包移到回收站"选项，(#16)
- Auto-delete archive after extraction — new option to move original archive to Recycle Bin
- ![删除原压缩包](docs/images/version/v0.4.5/DeleteAfterExtract.png)
- 文件冲突窗口增加“暂停”和“取消”按钮。(#25)
- Add ‘Pause’ and ‘Cancel’ buttons to the file conflict window.
- ![解压文件冲突](docs\images\version\v0.4.5\CancelOnConflictCompress.png)
- 修复安装后会导致别的软件安装完启动时错误本软件的问题。
- Fixed issue where installing other software could incorrectly route their startup to MantisZip.

## v0.4.4

### 文件说明 / File Description

MantisZip-0.4.4-Setup-WebSetup.exe 是需要联网才能安装的。MantisZip-0.4.4-Setup-Offline.exe 是离线安装包。

MantisZip-0.4.4-Setup-WebSetup.exe requires internet during installation. MantisZip-0.4.4-Setup-Offline.exe is a fully offline installer.

### 更新内容 / Changelog

- 完成 [魔数检测预览系统](.omo/plans/已完成/preview-magic-detection.md) 计划 — 通过文件内容（魔数）识别真实格式预览，不再依赖扩展名
- Completed [Magic Detection Preview System](.omo/plans/已完成/preview-magic-detection.md) plan — identifies file formats by content (magic bytes) for preview, no longer relies on file extensions
- ![魔数检测](docs/images/version/v0.4.4/MagicNumber.gif)
- 魔数检测结果与扩展名不一致时，可在工具栏切换"按扩展名/按魔数"预览
- When magic detection conflicts with the file extension, toggle between "by extension / by magic number" preview in the toolbar
- ![检测真实格式](docs/images/version/v0.4.4/DetectRealFormat.png)
- 完成压缩包路径处理一站式重构 `ArchivePath`，统一了散落在各处的路径处理代码，并修复了加密压缩解压的多处 bug
- Completed one-stop archive path refactoring (`ArchivePath`), unified scattered path handling code, and fixed multiple encryption-related compression/extraction bugs
- 密码流程统一重构 — 统一密码入口 `ResolvePasswordAsync`，调用方大幅简化
- Unified password flow refactoring — centralized password entry via `ResolvePasswordAsync`, significantly simplified callers
- 双击文件用系统默认程序打开（可在设置中调整阈值）
- Double-click files to open with system default program (threshold configurable in settings)
- 安装包增强，文件名重命名：`WebSetup`（联网）/ `Offline`（离线），联网安装包可自动下载所需依赖
- Installer improvements: renamed to `WebSetup` (online) / `Offline` (offline); online installer automatically downloads required dependencies
- 离线安装包新增自包含模式，无需安装 .NET Runtime
- Offline installer now includes self-contained mode, no .NET Runtime installation required

## v0.4.3

### 文件说明 / File Description

MantisZip-0.4.3-Setup-NoDotNet.exe 是需要安装 dotnet runtime 才能运行的。MantisZip-0.4.3-Setup.exe 是自包含 dotnet runtime 的。

MantisZip-0.4.3-Setup-NoDotNet.exe requires the .NET runtime to be installed. MantisZip-0.4.3-Setup.exe is self-contained with the .NET runtime.

**如果你不明白上面那句话是什么意思，请下载 MantisZip-0.4.3-Setup.exe。**

**If you don't understand what the above means, please download MantisZip-0.4.3-Setup.exe.**

### 更新内容 / Changelog

- 完成 [快速路径选择](.omo/plans/已归档/quickpath-unified.md) 计划。
- Completed [Quick Path Selection](.omo/plans/已归档/quickpath-unified.md) plan.
- 快速路径选择，在"浏览"按钮旁边加上三个用于切换路径的按钮。（灵感来自软件 Listary）
- Quick Path Selection: added three buttons next to the "Browse" button for switching paths. (Inspired by Listary)
- ![快速路径选择](docs/images/version/v0.4.3/QuickPath.png)
- 可以把常用路径加入书签，在"书签"按钮弹出菜单里面选择并切换。
- Frequently used paths can be bookmarked and selected via the "Bookmark" button popup menu for quick switching.
- ![快速路径书签](docs/images/version/v0.4.3/QuickPathBookmark.png)
- 可以在书签管理器里面管理书签。
- Bookmarks can be managed in the Bookmark Manager.
- ![书签管理器](docs/images/version/v0.4.3/BookmarkManager.png)
- "历史"按钮，弹出菜单里面会显示最近的用到的目录并切换。
- The "History" button shows recently used directories in a popup menu for quick switching.
- ![快速路径历史](docs/images/version/v0.4.3/QuickPathHistory.png)
- "切换"按钮，弹出菜单里面会显示此时打开的资源管理器目录并切换。
- The "Switch" button shows currently open Explorer directories in a popup menu for quick switching.
- ![快速路径切换](docs/images/version/v0.4.3/QuickPathQuickSwitch.png)

## v0.4.2

### 文件说明 / File Description

MantisZip-0.4.2-Setup-NoDotNet.exe 是需要安装 dotnet runtime 才能运行的。MantisZip-0.4.2-Setup.exe 是自包含 dotnet runtime 的。

MantisZip-0.4.2-Setup-NoDotNet.exe requires the .NET runtime to be installed. MantisZip-0.4.2-Setup.exe is self-contained with the .NET runtime.

**如果你不明白上面那句话是什么意思，请下载 MantisZip-0.4.2-Setup.exe。**

**If you don't understand what the above means, please download MantisZip-0.4.2-Setup.exe.**

### 更新内容 / Changelog

- 修复上下文动态菜单有时会闪烁的问题。
- Fixed issue where dynamic context menus sometimes flickered.
- 修复安装时选择语言和外观无效的问题（感谢 Peiming_The_Blank）。
- Fixed issue where language and appearance selection during installation was ineffective (thanks to Peiming_The_Blank).
- 完成计划 [zip 复制模式](.omo/plans/已完成/zipengine-sharpcompress-migration.md)，添加删除文件不再是"解压缩→重新压缩"，而改成了"复制模式"。速度极大提升。
- Completed plan: [ZIP copy mode](.omo/plans/已完成/zipengine-sharpcompress-migration.md). Adding/deleting files now uses "copy mode" instead of "decompress → recompress". Significantly faster.
- 完成计划 [权限提升](.omo/plans/已完成/uac-elevation-permission.md)，当压缩解压到无权限的目录时，会有正确的处理（感谢 xieyilin.main）。
- Completed plan: [UAC elevation](.omo/plans/已完成/uac-elevation-permission.md). Proper handling when compressing/extracting to directories without permission (thanks to xieyilin.main).
- ![无权限](docs/images/version/v0.4.2/NoPermission.png)
- ![设置提升](docs/images/version/v0.4.2/SettingPermission.png)
- ![提升权限](docs/images/version/v0.4.2/ElevationPermission.png)

## v0.4.1

### 文件说明 / File Description

MantisZip-0.4.1-Setup-NoDotNet.exe 是需要安装 dotnet runtime 才能运行的。MantisZip-0.4.1-Setup.exe 是自包含 dotnet runtime 的。

MantisZip-0.4.1-Setup-NoDotNet.exe requires the .NET runtime to be installed. MantisZip-0.4.1-Setup.exe is self-contained with the .NET runtime.

**如果你不明白上面那句话是什么意思，请下载 MantisZip-0.4.0-Setup.exe。**

**If you don't understand what the above means, please download MantisZip-0.4.0-Setup.exe.**

### 更新内容 / Changelog

- 修复上下文动态菜单有时不能起效的问题，并增加了不使用动态菜单的选项
- Fixed issue where dynamic context menus sometimes didn't work, and added an option to disable dynamic menus
- ![DynamicMenu](docs/images/version/v0.4.1/DynamicMenu.png)
- 文件列表增加回到父目录的行
- Added a "go to parent directory" row in the file list
- ![ParentEntry](docs/images/version/v0.4.1/ParentDirectoryEntry.png)
- 文件列表目录回车改成进入该目录
- Changed Enter key on directories in the file list to navigate into that directory

## v0.4.0

### 文件说明 / File Description

MantisZip-0.4.0-Setup.exe 是需要安装 dotnet runtime 才能运行的。MantisZip-0.4.0-Setup-SelfContained.exe 是自包含 dotnet runtime 的。

MantisZip-0.4.0-Setup.exe requires the .NET runtime to be installed. MantisZip-0.4.0-Setup-SelfContained.exe is self-contained with the .NET runtime.

**如果你不明白上面那句话是什么意思，请下载 MantisZip-0.4.0-Setup-SelfContained.exe。**
**If you don't understand what the above means, please download MantisZip-0.4.0-Setup-SelfContained.exe.**

### 软件第一个版本 / First Release

- 软件功能基本完整，测试基本完成。
- Core features are complete and testing is largely finalized.
- ![MantisZip 极速预览总览](docs/images/preview-overview.gif)
- ![压缩密码设置](docs/images/PasswordManager.png)

## v0.0.0

# Release Notes / 发布说明

> **每次发布前在此文件顶部写入本次更新的内容，CI 会自动将其作为 GitHub Release 的说明文字。**
> **Write the update notes at the top of this file before each release. CI will automatically use them as the GitHub Release description.**
>
> 保留之前版本的记录在下面供参考，上面最新内容会被 CI 读取。
> Keep records of previous versions below for reference. The latest content at the top will be read by CI.
