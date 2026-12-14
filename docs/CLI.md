# 命令行使用指南

MantisZip 支持丰富的命令行参数，主要用于 Shell 右键菜单集成和自动化脚本。

## 参数列表

| 参数 | 说明 |
|------|------|
| *(无参数)* | 正常启动主窗口 |
| `--open <路径>` | 启动主窗口并加载压缩包 |
| `--compress <路径1> <路径2> ...` | 显示压缩对话框（支持多实例 IPC 合并路径） |
| `--compress-quick <路径1> ...` | 使用默认设置直接压缩，显示进度窗口 |
| `--compress-separate <路径1> <路径2> ...` | 依次将每个选定项压缩到各自所在目录 |
| `--compress-combined <路径1> <路径2> ...` | 将所有选定项合并压缩到公共父目录（跨盘时弹窗输入名称） |
| `--extract <路径>` | 显示解压设置窗口（ExtractSettingsWindow），支持 4 种输出模式 + 冲突策略 + 打开文件夹选项 |
| `--extract-here <路径>` | 解压到当前目录 |
| `--extract-smart <路径>` | 智能解压（自动检测是否保留顶层文件夹） |
| `--extract-to-name <路径>` | 解压到以压缩包名命名的子目录 |
| `--install-shell` | 安装 Shell 右键菜单 |
| `--uninstall-shell` | 卸载 Shell 右键菜单 |
| `--install-assoc` | 安装文件关联（.zip/.7z/.rar 等默认用 MantisZip 打开） |
| `--uninstall-assoc` | 卸载文件关联 |
| `--test` | 启动测试模式（检查应用配置是否正确） |
| `--help`, `-h` | 显示帮助信息 |
| `--unattended` | 强制**无人值守**模式（无弹窗、确定性行为） |
| `--interactive` | 强制**交互**模式（该弹的窗照弹）；与 `--unattended` 同时给时本开关优先 |

> 两个宿主开关不参与路由：程序在解析参数前先把它们摘掉，所以放在任意位置都行（`MantisZip.exe --extract-here a.zip --unattended` 与 `MantisZip.exe --unattended --extract-here a.zip` 等价）。

## 示例

```powershell
# 打开压缩包浏览
MantisZip.UI.Avalonia.exe --open "D:\文档.zip"

# 快速压缩（默认设置）
MantisZip.UI.Avalonia.exe --compress-quick "D:\照片" -- "D:\备份.zip"

# 独立压缩多个项目
MantisZip.UI.Avalonia.exe --compress-separate "D:\照片" "D:\文档"

# 合并压缩到公共目录
MantisZip.UI.Avalonia.exe --compress-combined "D:\照片" "D:\文档"

# 快速解压
MantisZip.UI.Avalonia.exe --extract "D:\软件包.7z"

# 智能解压
MantisZip.UI.Avalonia.exe --extract-smart "D:\软件包.7z"

# 安装/卸载 Shell 右键菜单
MantisZip.UI.Avalonia.exe --install-shell
MantisZip.UI.Avalonia.exe --uninstall-shell

# 查看帮助
MantisZip.UI.Avalonia.exe --help
MantisZip.UI.Avalonia.exe -h
```

## IPC 多实例通信

`--compress`、`--compress-separate`、`--compress-combined` 三种模式使用 Mutex + NamedPipeServerStream 模式。Windows 为每个选定文件启动一个进程，第一个进程作为收集器，后续实例通过命名管道发送路径后退出。

- `--compress`: Mutex `MantisZipCompressMutex`, pipe `MantisZipCompressPipe`
- `--compress-separate`: Mutex `MantisZipCompressSeparateMutex`, pipe `MantisZipCompressSeparatePipe`
- `--compress-combined`: Mutex `MantisZipCompressCombinedMutex`, pipe `MantisZipCompressCombinedPipe`

## 退出码

本程序是 WinExe：脚本侧拿不到它的 stdout/stderr 重定向，**判定的唯一可靠信号是退出码**。

| 码 | 常量 | 含义 |
|---|---|---|
| `0` | `CliExitCode.Success` | 全部成功（含「没有需要做的事」的幂等路径） |
| `1` | `CliExitCode.Failure` | 执行失败：压缩包损坏/截断、部分条目失败、参数无效、目标不可写且无法提权、内部异常 |
| `2` | `CliExitCode.PasswordRequired` | 无人值守下遇到加密包但拿不到可用密码（可据此自动补密码重试） |
| `3` | `CliExitCode.Cancelled` | 用户主动取消（关进度窗、交互模式下拒绝提权）。CI 通常不该因此报红 |

**「部分成功」也算失败（`1`）**：这是 CLI 与 GUI 的**有意差异**。GUI 只在「一条都没解出来」时才报错，部分失败仍算完成（用户看得见界面上的红段）；而脚本把 `0` 当成功会拿到残缺结果，所以 CLI 严一档。

```powershell
$p = Start-Process MantisZip.UI.Avalonia.exe -ArgumentList '--extract-here','D:\a.zip' -PassThru -Wait
switch ($p.ExitCode) {
    0 { 'ok' }
    2 { '需要密码' }
    3 { '被取消' }
    default { "失败 (exit $($p.ExitCode))" }
}
```

## 无人值守行为

「有没有人在窗口前」是**本次调用的环境属性**，不是用户偏好，所以没有对应的设置项。判定两档：

1. 命令行显式开关（`--unattended` / `--interactive`，后者优先）；
2. 父控制台探测：`AttachConsole(ATTACH_PARENT_PROCESS)` 成功说明是被 pwsh / cmd / CI runner 拉起的（无人值守）；失败说明是 Explorer 双击/右键拉起的（交互）。

判定为无人值守后，四类交互退化成确定性行为：

| 场景 | 交互模式 | 无人值守 |
|---|---|---|
| 同名冲突且设置为「询问」 | 弹冲突对话框 | **自动改名**（`rename`；不覆盖、不丢数据） |
| 加密包但无可用密码 | 弹密码框，可重试 | **立即以 `2` 失败**，不等待 |
| 目标目录不可写 | 弹提权对话框 | **不提权**，以 `1` 失败并在 stderr 说明 |
| 失败后进度窗压钉 | 无限等用户点关闭 | **10 秒后自动关闭**（只在错误态；成功态仍按设置的倒计时） |

同时，一个有效路径都没给到时（`--extract-here` 之类）会在 stderr 写一行原因并以 `1` 退出，不再静默返回 `0`。

### 已知盲区

| 宿主 | 会被判成 | 说明 |
|---|---|---|
| pwsh / cmd / PowerShell ISE | 无人值守 | 正常 |
| CI runner（GitHub Actions 等） | 无人值守 | 有控制台 → 正确 |
| **Windows 任务计划程序**（无控制台会话） | **交互** | 探测不到父控制台 ⇒ 需要显式 `--unattended` |
| **部分 CI agent / 无 tty 的服务型 runner** | **交互** | 同上 |
| Explorer 双击 / 右键菜单 | 交互 | 正常（用户就在那儿） |

结论：**无人值守场景请显式写 `--unattended`**，不要依赖自动探测。
