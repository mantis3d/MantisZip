#Requires -Version 7.0
<#
.SYNOPSIS
    MantisZip repository self-check: build/test diagnostics, three-language i18n
    key parity, and version consistency across all 6 declared locations.

.DESCRIPTION
    Single source of truth for the checks that used to live inside
    tools/dsh-plugin-mantiszip/index.mjs. Any harness (DSH plugin, opencode,
    Reasonix, CI, a human shell) can call this script; the DSH plugin is now
    only a thin wrapper that spawns this file with -Json and renders the result.

    Tasks:
        build    dotnet build <target>, parse errors/warnings
        test     dotnet test  <target>, parse errors/warnings. When the VSTest
                 testhost process crashes (restricted environments where it may
                 not open a handle to its parent process), the script falls back
                 to `dotnet exec <test assembly>` and runs the xunit v3 MTP entry
                 point directly, which needs no testhost.
        i18n     compare strings.zh-CN / strings.en / strings.zh-TW
        version  compare the 6 version locations listed in AGENTS.md
        check    version + i18n (pure file checks, no build, ~instant)
        guards   machine-checkable AGENTS.md rules: keybinding registration
                 (rule 10.1), main-window localization keys (rule 13),
                 StorageProvider ban (rule 16), icon registry (rule 8)

    Output:
        default   human readable Chinese text (matches the old tool output)
        -Json     one JSON document on stdout (field names match the DSH tool
                  output schemas, so the plugin can return it unchanged)

    Exit code: 0 when ok, 1 otherwise. CI can gate on it directly.

.PARAMETER Task
    Which check to run. Defaults to 'check'.

.PARAMETER Target
    Build/test target key: avalonia (default), core, shell, tests, ui-tests,
    solution. Ignored by i18n / version / check.

.PARAMETER ExtraArgs
    Extra arguments appended to the dotnet command line (build/test only).

.PARAMETER TimeoutMs
    Wall-clock budget for the dotnet child process. On expiry the process tree
    is killed and timedOut = true is reported.

.PARAMETER Root
    Repository root. When omitted the script looks at its own parent directory
    first (scripts/..), then walks up from the current directory.

.PARAMETER LocalizationDir
    Directory containing the three strings.*.json files, relative to -Root.

.PARAMETER Json
    Emit machine readable JSON instead of human text.

.EXAMPLE
    pwsh scripts\verify-repo.ps1 -Task check

.EXAMPLE
    pwsh scripts\verify-repo.ps1 -Task build -Target avalonia -Json

.NOTES
    Windows + PowerShell 7 only (see AGENTS.md rule 9). No dependency beyond the
    .NET SDK; nothing here writes to the repository.

    Non-obvious traps (each one looks like dead weight until you remove it and the
    bug comes back -- docs/MAINTENANCE.md section 7 has the long version):

    1. The dotnet child process uses System.Diagnostics.Process, NOT
       Start-Process. With Start-Process -PassThru plus a redirected stdout or
       stderr, $p.ExitCode stays $null forever (WaitForExit($ms), WaitForExit(),
       Refresh() and Get-Process all fail to fill it; `cmd /c exit 3` prints
       nothing). Without an exit code there is no way to compute `ok`.

    2. Test fallback picks the assembly for the SAME configuration
       (Get-TestAssemblyPath -Configuration). Otherwise `-c Release` can exec a
       stale Debug build and report green while testing old binaries.

    3. Invoke-VerifyDotnet takes -TargetName explicitly instead of reading the
       script-scope $Target. That worked only by PowerShell dynamic scoping: move
       the function, or add a parameter of the same name, and `target` silently
       turns into an empty string.
#>

[CmdletBinding()]
param(
    [ValidateSet('build', 'test', 'i18n', 'version', 'check', 'guards')]
    [string]$Task = 'check',

    [ValidateSet('avalonia', 'core', 'shell', 'tests', 'ui-tests', 'solution')]
    [string]$Target = 'avalonia',

    [string[]]$ExtraArgs = @(),

    # Programmatic callers (the DSH plugin) pass extra dotnet arguments as a JSON
    # array in ONE token: the -File argument binder cannot carry values such as
    # "-c Release" or anything containing commas/quoting without re-parsing them.
    [string]$ExtraArgsJson,

    [int]$TimeoutMs = 600000,

    [string]$Root,

    [string]$LocalizationDir = 'src/MantisZip.UI.Avalonia/Localization',

    [switch]$Json
)

$ErrorActionPreference = 'Stop'

# Merge the JSON-encoded extra arguments (plugin path) into the native array.
if (-not [string]::IsNullOrWhiteSpace($ExtraArgsJson)) {
    $parsedExtra = @($ExtraArgsJson | ConvertFrom-Json)
    $ExtraArgs = @($ExtraArgs) + @($parsedExtra | ForEach-Object { [string]$_ })
}

# ---------------------------------------------------------------------------
# Constants (mirror of the previous DSH plugin implementation)
# ---------------------------------------------------------------------------

$MAX_ITEMS = 100
$MAX_RAW_BYTES = 256 * 1024

$TARGETS = [ordered]@{
    'avalonia' = 'src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj'
    'core'     = 'src/MantisZip.Core/MantisZip.Core.csproj'
    'shell'    = 'src/MantisZip.ShellExt/MantisZip.ShellExt.csproj'
    'tests'    = 'tests/MantisZip.Tests/MantisZip.Tests.csproj'
    'ui-tests' = 'tests/MantisZip.UI.Avalonia.Tests/MantisZip.UI.Avalonia.Tests.csproj'
    'solution' = 'MantisZip.sln'
}

# locale key -> file name. zh-CN is the baseline for key set and placeholders.
$I18N_FILES = [ordered]@{
    'zhCN' = 'strings.zh-CN.json'
    'en'   = 'strings.en.json'
    'zhTW' = 'strings.zh-TW.json'
}


# The 6 version locations from AGENTS.md "Version bump checklist".
# Keys are kept identical to the historical DSH tool output so consumers that
# already parse that JSON keep working unchanged.
# NOTE: the csproj pattern uses a lookbehind instead of a leading space so that
# <AssemblyVersion>/<FileVersion> never match but a line-start <Version> does.
$VERSION_SOURCES = @(
    @{ key = 'appConstants'; file = 'src/MantisZip.UI.Avalonia/AppConstants.cs'; pattern = 'public\s+const\s+string\s+Version\s*=\s*"([^"]+)"' }
    @{ key = 'csproj'; file = 'src/MantisZip.UI.Avalonia/MantisZip.UI.Avalonia.csproj'; pattern = '(?<![A-Za-z])<Version>([^<]+)</Version>' }
    @{ key = 'plan'; file = 'docs/PLAN.md'; pattern = '\*\*当前版本\*\*\s*[:：]\s*v?([0-9][0-9A-Za-z.+\-]*)' }
    @{ key = 'progress'; file = 'docs/PROGRESS.md'; pattern = '\*\*当前版本\*\*\s*[:：]\s*v?([0-9][0-9A-Za-z.+\-]*)' }
    @{ key = 'installer'; file = 'installer.iss'; pattern = '#define\s+MyAppVersion\s+"([^"]+)"' }
    @{ key = 'installerSelfContained'; file = 'installer-selfcontained.iss'; pattern = '#define\s+MyAppVersion\s+"([^"]+)"' }
)

$RE_FILE_DIAG = [regex]'^(?<file>.+?)\((?<line>\d+),(?<column>\d+)\):\s*(?<severity>error|warning)\s+(?<code>[A-Za-z]+[0-9]+)\s*:\s*(?<message>.*)$'
$RE_BARE_DIAG = [regex]'^(?<severity>error|warning)\s+(?<code>[A-Za-z]+[0-9]+)\s*:\s*(?<message>.*)$'
$RE_DOTNET_BARE = [regex]'^(?<severity>error|warning)\s*:\s*(?<message>.+)$'
$RE_PROJ_SUFFIX = [regex]'\s*\[[^\]]+\]\s*$'
# 项目级诊断（无行列号）：`C:\...\App.csproj : error NU1301: ...`；restore / NuGet 失败专属形状。
$RE_PROJ_DIAG = [regex]'^(?<file>.+?)\s*:\s+(?<severity>error|warning)\s+(?<code>[A-Za-z]+[0-9]+)\s*:\s*(?<message>.*)$'
$RE_JSON_KEY = [regex]'(?m)^\s*"((?:[^"\\]|\\.)*)"\s*:'

# VSTest testhost 进程崩溃的特征串。命中说明测试根本没跑起来（例如受限环境下
# testhost 无法 OpenProcess 打开父进程句柄 → Win32Exception 5 / 访问被拒绝），
# 此时才回退到 dotnet exec 直跑测试程序集。
$RE_TESTHOST_CRASH = [regex]'(?i)(testhost[^\r\n]{0,80}(crash|exited|exit code)|测试宿主[^\r\n]{0,40}(崩溃|退出)|Win32Exception|Failed to connect to the test host|无法创建测试宿主|Test Run Aborted)'

# VSTest 只会在测试真正跑起来后打印带计数的汇总行（Passed! / Failed! / Total: N）。
# 没有汇总行 ⇒ 用例一条都没执行，才值得用 MTP 兜底重跑；用例真的失败时必须保留原结果。
$RE_TEST_SUMMARY = [regex]'(?i)(Passed!\s+-|Failed!\s+-|测试运行成功|Total:\s*\d+,\s*(Errors|Failed)|总计:\s*\d+)'

# ---------------------------------------------------------------------------
# Small helpers
# ---------------------------------------------------------------------------

function Clip-Text {
    param([string]$Text, [int]$Max = 300)
    if ([string]::IsNullOrEmpty($Text)) { return '' }
    $value = $Text.Trim()
    if ($value.Length -le $Max) { return $value }
    return $value.Substring(0, $Max) + '…'
}

function Format-Seconds {
    param([int]$Milliseconds)
    return ('{0:0.0}' -f ($Milliseconds / 1000.0))
}

function Resolve-RepoRoot {
    param([string]$ExplicitRoot)

    $solution = 'MantisZip.sln'
    $tried = [System.Collections.Generic.List[string]]::new()

    if (-not [string]::IsNullOrWhiteSpace($ExplicitRoot)) {
        if (-not (Test-Path -LiteralPath $ExplicitRoot)) {
            throw "指定的 root 不存在：$ExplicitRoot"
        }
        $full = (Resolve-Path -LiteralPath $ExplicitRoot).ProviderPath
        if (-not (Test-Path -LiteralPath (Join-Path $full $solution))) {
            throw "指定的 root 不是 MantisZip 仓库（缺少 $solution）：$full"
        }
        return $full
    }

    $seeds = [System.Collections.Generic.List[string]]::new()
    # scripts.. is the strongest hint: this file lives in <repo>/scripts/.
    if (-not [string]::IsNullOrWhiteSpace($PSScriptRoot)) {
        $seeds.Add((Split-Path -Parent $PSScriptRoot))
    }
    $seeds.Add((Get-Location).ProviderPath)

    foreach ($seed in $seeds) {
        $cursor = $seed
        for ($depth = 0; $depth -lt 8 -and -not [string]::IsNullOrEmpty($cursor); $depth++) {
            if (-not $tried.Contains($cursor)) { $tried.Add($cursor) }
            if (Test-Path -LiteralPath (Join-Path $cursor $solution)) {
                return (Resolve-Path -LiteralPath $cursor).ProviderPath
            }
            $parent = Split-Path -Parent $cursor
            if ([string]::IsNullOrEmpty($parent) -or $parent -eq $cursor) { break }
            $cursor = $parent
        }
    }

    throw ("找不到 MantisZip 仓库根目录（缺少 $solution）。已尝试：`n" + ($tried -join "`n"))
}

function Read-TextFile {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return [System.IO.File]::ReadAllText($Path)
}

# ---------------------------------------------------------------------------
# build / test
# ---------------------------------------------------------------------------

function Read-AsyncText {
    param($Task)
    if ($null -eq $Task) { return '' }
    # A killed process tree can leave a pipe open; never block the report on it.
    if ($Task.Wait(15000)) { return [string]$Task.Result }
    return ''
}

function ConvertFrom-BuildOutput {
    param([string[]]$Lines)

    $errors = [System.Collections.Generic.List[object]]::new()
    $warnings = [System.Collections.Generic.List[object]]::new()
    $seen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

    foreach ($raw in $Lines) {
        if ($null -eq $raw) { continue }
        $line = $raw.Trim()
        if ($line.Length -eq 0) { continue }

        # MSBuild appends "[C:\...\Foo.csproj]" to diagnostics; drop the suffix.
        $line = $RE_PROJ_SUFFIX.Replace($line, '').Trim()
        if ($line.Length -eq 0) { continue }

        $severity = $null
        $code = ''
        $message = ''
        $file = $null
        $lineNumber = $null
        $column = $null

        $match = $RE_FILE_DIAG.Match($line)
        if ($match.Success) {
            $file = $match.Groups['file'].Value.Trim()
            $lineNumber = [int]$match.Groups['line'].Value
            $column = [int]$match.Groups['column'].Value
            $severity = $match.Groups['severity'].Value
            $code = $match.Groups['code'].Value
            $message = $match.Groups['message'].Value.Trim()
        }
        else {
            # 项目级诊断没有行列号：`<path>.csproj : error NU1301: ...`（restore / NuGet 失败
            # 都是这个形状）。以前这条落不到任何规则里，restore 失败会显示成「0 错误」。
            $match = $RE_PROJ_DIAG.Match($line)
            if ($match.Success) {
                $file = $match.Groups['file'].Value.Trim()
                $severity = $match.Groups['severity'].Value
                $code = $match.Groups['code'].Value
                $message = $match.Groups['message'].Value.Trim()
            }
        }

        if ([string]::IsNullOrEmpty($severity)) {
            $match = $RE_BARE_DIAG.Match($line)
            if ($match.Success) {
                $severity = $match.Groups['severity'].Value
                $code = $match.Groups['code'].Value
                $message = $match.Groups['message'].Value.Trim()
            }
            else {
                $match = $RE_DOTNET_BARE.Match($line)
                if ($match.Success) {
                    $severity = $match.Groups['severity'].Value
                    $code = 'DOTNET'
                    $message = $match.Groups['message'].Value.Trim()
                }
            }
        }

        if ([string]::IsNullOrEmpty($severity)) { continue }

        $signature = '{0}|{1}|{2}|{3}|{4}' -f $file, $lineNumber, $column, $code, $message
        if (-not $seen.Add($signature)) { continue }

        $item = [ordered]@{
            file    = $file
            line    = $lineNumber
            column  = $column
            code    = $code
            message = $message
        }

        if ($severity -eq 'error') { $errors.Add($item) } else { $warnings.Add($item) }
    }

    return @{ errors = $errors; warnings = $warnings }
}

# 从 -ExtraArgs 里认出目标配置（-c Release 等）。MTP 兜底要拿「同一配置」的产物，
# 否则可能 exec 到上一次 Debug 构建留下的旧 dll。
function Get-ConfigurationFromArgs {
    param([string[]]$Arguments)

    if (-not $Arguments) { return $null }

    for ($index = 0; $index -lt $Arguments.Count; $index++) {
        $argument = [string]$Arguments[$index]
        # 分开写：-c Release / --configuration Release
        if (($argument -eq '-c' -or $argument -eq '--configuration') -and ($index + 1) -lt $Arguments.Count) {
            return [string]$Arguments[$index + 1]
        }
        # 连写：-c:Release / --configuration=Release / -p:Configuration=Release
        if ($argument -match '^(?:-c|--configuration)[:=](?<value>.+)$') { return $Matches['value'] }
        if ($argument -match '^-p:Configuration=(?<value>.+)$') { return $Matches['value'] }
    }

    return $null
}

# 找出测试工程生成的可执行程序集（xunit v3 的 MTP 入口就在测试 dll 里）。
# bin/ 下的 ref/ 目录是引用程序集，不能 exec，必须排除。
function Get-TestAssemblyPath {
    param(
        [string]$RepoRoot,
        [string]$ProjectPath,
        [string]$Configuration
    )

    $projectFull = Join-Path $RepoRoot $ProjectPath
    $assemblyName = [System.IO.Path]::GetFileNameWithoutExtension($projectFull)
    $binDir = Join-Path (Split-Path -Parent $projectFull) 'bin'
    if (-not (Test-Path -LiteralPath $binDir)) { return $null }

    $candidates = @(
        Get-ChildItem -LiteralPath $binDir -Recurse -Filter "$assemblyName.dll" -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '[\\/]ref[\\/]' }
    )
    if ($candidates.Count -eq 0) { return $null }

    # 显式配置优先：传了 -c Release 时只认 bin/Release/**，否则 MTP 兜底可能跑到
    # 上一次 Debug 构建留下的旧程序集上——测试照样「通过」，测的却是旧二进制。
    # 目标配置还没有产物时返回 $null，让调用方先按同样参数构建再取一次。
    if (-not [string]::IsNullOrWhiteSpace($Configuration)) {
        $configurationSegment = "[\\/]$([regex]::Escape($Configuration))[\\/]"
        $scoped = @($candidates | Where-Object { $_.FullName -match $configurationSegment })
        if ($scoped.Count -eq 0) { return $null }
        $candidates = $scoped
    }

    $newest = $candidates | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    return $newest.FullName
}

function Invoke-VerifyDotnet {
    param(
        [string]$RepoRoot,
        [string]$Action,
        [string]$ProjectPath,
        [string[]]$AdditionalArgs,
        [int]$BudgetMs,
        [string[]]$ArgvOverride,
        # 结果里回显的 target 别名。显式传参而不是靠动态作用域捕获脚本级 $Target。
        [string]$TargetName
    )

    if ($ArgvOverride) {
        # MTP 兜底：dotnet exec <测试程序集> 直接把命令行交给测试程序集自己解析，
        # 因此不能追加 -nologo 之类的 MSBuild 参数，也不能追加 -c Release 之类的
        # dotnet 参数（会被 xunit 当成未知选项）；配置由程序集所在 bin 目录决定。
        $argv = @($ArgvOverride)
    }
    else {
        $argv = @($Action, $ProjectPath, '-nologo', '-nodeReuse:false', '-v:m')
        if ($Action -eq 'build') { $argv += '-clp:NoSummary' }
        if ($AdditionalArgs) { $argv += $AdditionalArgs }
    }

    $truncated = $false
    $stdoutText = ''
    $stderrText = ''

    $previousCulture = $env:DOTNET_CLI_UI_LANGUAGE
    $previousVsLang = $env:VSLANG
    $previousNoLogo = $env:DOTNET_NOLOGO
    $previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT

    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    $env:VSLANG = '1033'
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

    $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
    $timedOut = $false
    $exitCode = -1

    try {
        if (-not (Get-Command 'dotnet' -ErrorAction SilentlyContinue)) {
            throw '找不到 dotnet 命令，请确认已安装 .NET SDK 并在 PATH 中。'
        }

        # NOTE: Start-Process -PassThru never populates ExitCode when stdout/stderr
        # are redirected (verified on PowerShell 7 / Windows: ExitCode stays $null
        # even after WaitForExit). Driving System.Diagnostics.Process directly also
        # gives proper argv escaping via ArgumentList and lets us read both streams
        # asynchronously, so no temp files are needed.
        $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
        $startInfo.FileName = 'dotnet'
        $startInfo.WorkingDirectory = $RepoRoot
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.RedirectStandardOutput = $true
        $startInfo.RedirectStandardError = $true
        $startInfo.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $startInfo.StandardErrorEncoding = [System.Text.Encoding]::UTF8
        foreach ($argument in $argv) { $startInfo.ArgumentList.Add([string]$argument) }

        $process = [System.Diagnostics.Process]::new()
        $process.StartInfo = $startInfo
        try {
            [void]$process.Start()
            $stdoutTask = $process.StandardOutput.ReadToEndAsync()
            $stderrTask = $process.StandardError.ReadToEndAsync()

            if ($process.WaitForExit($BudgetMs)) {
                $exitCode = [int]$process.ExitCode
            }
            else {
                $timedOut = $true
                try { $process.Kill($true) } catch { }
                try { [void]$process.WaitForExit(10000) } catch { }
            }

            $stdoutText = Read-AsyncText -Task $stdoutTask
            $stderrText = Read-AsyncText -Task $stderrTask
        }
        finally {
            $process.Dispose()
        }
    }
    finally {
        $stopwatch.Stop()
        $env:DOTNET_CLI_UI_LANGUAGE = $previousCulture
        $env:VSLANG = $previousVsLang
        $env:DOTNET_NOLOGO = $previousNoLogo
        $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    }

    if ($stdoutText.Length -gt $MAX_RAW_BYTES) {
        $stdoutText = $stdoutText.Substring(0, $MAX_RAW_BYTES)
        $truncated = $true
    }

    $allLines = @(
        ($stdoutText -split "`r?`n")
        ($stderrText -split "`r?`n")
    ) | Where-Object { $_.Length -gt 0 }

    $parsed = ConvertFrom-BuildOutput -Lines @($allLines)
    $errors = $parsed.errors
    $warnings = $parsed.warnings

    $okValue = ($exitCode -eq 0 -and $errors.Count -eq 0)
    $runner = if ($ArgvOverride) { 'mtp' } else { 'vstest' }

    $hostCrashed = $false
    $testsReported = $false
    if ($Action -eq 'test' -and -not $ArgvOverride) {
        $probe = $stdoutText + "`n" + $stderrText
        $hostCrashed = $RE_TESTHOST_CRASH.IsMatch($probe)
        $testsReported = $RE_TEST_SUMMARY.IsMatch($probe)
    }

    # 测试失败时 dotnet test 往往不产生 file(line,col) 诊断，错误列表会是空的；
    # 保留输出尾部，让「哪些用例失败 / 为什么跑不起来」至少看得见。走 MTP 兜底时
    # 无论成败都保留尾部 —— 那一行 "Total: N, Failed: 0" 是唯一能自证跑过多少用例的东西。
    $tail = @()
    if ($Action -eq 'test' -and (-not $okValue -or $ArgvOverride)) {
        $tail = @($allLines | Select-Object -Last 20 | ForEach-Object { Clip-Text $_ 200 })
    }

    $payload = [ordered]@{
        ok           = $okValue
        target       = $TargetName
        action       = $Action
        runner       = $runner
        hostCrashed  = $hostCrashed
        testsReported = $testsReported
        exitCode     = $exitCode
        durationMs   = [int]$stopwatch.Elapsed.TotalMilliseconds
        command      = 'dotnet ' + ($argv -join ' ')
        errorCount   = $errors.Count
        warningCount = $warnings.Count
        truncated    = $truncated
        timedOut     = $timedOut
        aborted      = $false
        errors       = @($errors | Select-Object -First $MAX_ITEMS)
        warnings     = @($warnings | Select-Object -First $MAX_ITEMS)
        tail         = @($tail)
    }

    return $payload
}

function Format-BuildResult {
    param($Result)

    $lines = [System.Collections.Generic.List[string]]::new()
    $verb = if ($Result.action -eq 'build') { '构建' } else { '测试' }
    $seconds = Format-Seconds $Result.durationMs

    if ($Result.ok) {
        $lines.Add("✅ ${verb}通过：$($Result.target)（${seconds}s，$($Result.warningCount) 警告）")
    }
    else {
        $lines.Add("❌ ${verb}失败：$($Result.target)（${seconds}s，$($Result.errorCount) 错误 / $($Result.warningCount) 警告，exit $($Result.exitCode)）")
    }

    if ($Result.runner -eq 'mtp') {
        $lines.Add('ℹ️ VSTest testhost 不可用，已回退 dotnet exec 直跑测试程序集（xunit MTP）。')
    }

    if (@($Result.errors).Count -gt 0) {
        $lines.Add('')
        $lines.Add('错误：')
        foreach ($entry in $Result.errors) {
            $where = if (-not $entry.file) { '(项目级)' } elseif ($null -eq $entry.line) { $entry.file } else { "$($entry.file)($($entry.line),$($entry.column))" }
            $label = if ($entry.code) { "$($entry.code): " } else { '' }
            $lines.Add("- $where $label$(Clip-Text $entry.message 300)")
        }
        $hidden = [int]$Result.errorCount - @($Result.errors).Count
        if ($hidden -gt 0) { $lines.Add("- …已省略 $hidden 条") }
    }

    if (@($Result.warnings).Count -gt 0) {
        $lines.Add('')
        $lines.Add('警告：')
        $shown = 0
        foreach ($entry in $Result.warnings) {
            if ($shown -ge 10) { break }
            $where = if (-not $entry.file) { '(项目级)' } elseif ($null -eq $entry.line) { $entry.file } else { "$($entry.file)($($entry.line),$($entry.column))" }
            $label = if ($entry.code) { "$($entry.code): " } else { '' }
            $lines.Add("- $where $label$(Clip-Text $entry.message 300)")
            $shown++
        }
        if ([int]$Result.warningCount -gt $shown) {
            $lines.Add("- …共 $($Result.warningCount) 条警告")
        }
    }

    if (@($Result.tail).Count -gt 0) {
        $lines.Add('')
        $lines.Add('输出尾部：')
        foreach ($entry in $Result.tail) { $lines.Add("- $entry") }
    }

    if ($Result.timedOut) {
        $lines.Add('')
        $lines.Add("⚠️ ${verb}超时，已强制终止（可调大 timeoutMs 或减少项目范围）。")
    }
    if ($Result.aborted) {
        $lines.Add('')
        $lines.Add('⚠️ 调用被取消。')
    }
    if ($Result.truncated) {
        $lines.Add('')
        $lines.Add('⚠️ 输出过长已截断，诊断可能不完整。')
    }

    return ($lines -join "`n")
}

# ---------------------------------------------------------------------------
# i18n
# ---------------------------------------------------------------------------

function Get-PlaceholderIndexes {
    param([string]$Value)
    $set = [System.Collections.Generic.SortedSet[int]]::new()
    if ([string]::IsNullOrEmpty($Value)) { return $set }
    foreach ($match in [regex]::Matches($Value, '\{(\d+)')) {
        [void]$set.Add([int]$match.Groups[1].Value)
    }
    return $set
}

function Test-I18n {
    param([string]$RepoRoot, [string]$RelativeDir)

    $directory = if ([System.IO.Path]::IsPathRooted($RelativeDir)) { $RelativeDir } else { Join-Path $RepoRoot $RelativeDir }
    $documents = @{}
    $keyCounts = [ordered]@{}

    foreach ($locale in $I18N_FILES.Keys) {
        $path = Join-Path $directory $I18N_FILES[$locale]
        if (-not (Test-Path -LiteralPath $path)) {
            throw "读不到语言文件：$path"
        }
        $raw = [System.IO.File]::ReadAllText($path)
        if ($raw.Length -gt 0 -and $raw[0] -eq [char]0xFEFF) { $raw = $raw.Substring(1) }

        try {
            $data = $raw | ConvertFrom-Json -AsHashtable
        }
        catch {
            throw "解析失败：$path`n$($_.Exception.Message)"
        }

        $documents[$locale] = @{ raw = $raw; data = $data }
        $keyCounts[$locale] = $data.Count
    }

    $baseline = 'zhCN'
    $baselineKeys = @($documents[$baseline].data.Keys)

    $missing = [ordered]@{}
    $extra = [ordered]@{}
    foreach ($locale in @('en', 'zhTW')) {
        $keys = @($documents[$locale].data.Keys)
        $missing[$locale] = @($baselineKeys | Where-Object { -not $documents[$locale].data.Contains($_) })
        $extra[$locale] = @($keys | Where-Object { -not $documents[$baseline].data.Contains($_) })
    }

    $placeholderMismatch = [System.Collections.Generic.List[object]]::new()
    $duplicates = [System.Collections.Generic.List[object]]::new()
    $emptyValues = [System.Collections.Generic.List[object]]::new()

    foreach ($locale in $I18N_FILES.Keys) {
        $data = $documents[$locale].data

        # Duplicate keys can only be seen in the raw text: JSON parsing folds them.
        $seenKey = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        foreach ($match in $RE_JSON_KEY.Matches($documents[$locale].raw)) {
            $key = $match.Groups[1].Value
            if (-not $seenKey.Add($key)) {
                $duplicates.Add([ordered]@{ locale = $locale; key = $key })
            }
        }

        foreach ($key in $data.Keys) {
            $value = $data[$key]
            if ($value -is [string] -and $value.Trim().Length -eq 0) {
                $emptyValues.Add([ordered]@{ locale = $locale; key = $key })
            }
        }
    }

    # Placeholders are compared against the zh-CN baseline, in baseline key order.
    foreach ($locale in @('en', 'zhTW')) {
        foreach ($key in $baselineKeys) {
            $value = $documents[$locale].data[$key]
            if ($value -isnot [string]) { continue }

            $expectedSource = $documents[$baseline].data[$key]
            if ($expectedSource -isnot [string]) { continue }

            $expected = Get-PlaceholderIndexes $expectedSource
            $actual = Get-PlaceholderIndexes $value
            if ((@($expected) -join ',') -ne (@($actual) -join ',')) {
                $placeholderMismatch.Add([ordered]@{
                        key      = $key
                        locale   = $locale
                        expected = @($expected)
                        actual   = @($actual)
                    })
            }
        }
    }

    $issueCount = 0
    foreach ($locale in @('en', 'zhTW')) {
        $issueCount += @($missing[$locale]).Count
        $issueCount += @($extra[$locale]).Count
    }
    $issueCount += $placeholderMismatch.Count
    $issueCount += $duplicates.Count
    # emptyValues is informational only and intentionally NOT part of issueCount.

    $payload = [ordered]@{
        ok                  = ($issueCount -eq 0)
        keyCounts           = $keyCounts
        missing             = $missing
        extra               = $extra
        placeholderMismatch = @($placeholderMismatch)
        duplicates          = @($duplicates)
        emptyValues         = @($emptyValues)
        issueCount          = $issueCount
    }

    return $payload
}

function Format-I18nResult {
    param($Result)

    $lines = [System.Collections.Generic.List[string]]::new()
    $baselineCount = $Result.keyCounts['zhCN']

    if ($Result.ok) {
        $lines.Add("✅ 三语一致：$baselineCount 个 key（en / zh-TW 无缺失、无多余、占位符一致）")
    }
    else {
        $lines.Add("❌ 三语不一致：$($Result.issueCount) 个问题（基准 zh-CN 共 $baselineCount 个 key）")
    }

    foreach ($locale in @('en', 'zhTW')) {
        $label = $locale
        $items = @($Result.missing[$locale])
        if ($items.Count -gt 0) {
            $lines.Add('')
            $lines.Add("缺失（$label 少 $($items.Count) 个）：")
            $shown = 0
            foreach ($key in $items) {
                if ($shown -ge 20) { break }
                $lines.Add("- $key")
                $shown++
            }
            if ($items.Count -gt $shown) { $lines.Add("- …共 $($items.Count) 个") }
        }
    }

    foreach ($locale in @('en', 'zhTW')) {
        $label = $locale
        $items = @($Result.extra[$locale])
        if ($items.Count -gt 0) {
            $lines.Add('')
            $lines.Add("多余（$label 多 $($items.Count) 个）：")
            $shown = 0
            foreach ($key in $items) {
                if ($shown -ge 20) { break }
                $lines.Add("- $key")
                $shown++
            }
            if ($items.Count -gt $shown) { $lines.Add("- …共 $($items.Count) 个") }
        }
    }

    $mismatches = @($Result.placeholderMismatch)
    if ($mismatches.Count -gt 0) {
        $lines.Add('')
        $lines.Add("占位符不一致（$($mismatches.Count) 个）：")
        foreach ($entry in $mismatches) {
            $expected = @($entry.expected) -join '},{'
            $actual = @($entry.actual) -join '},{'
            $lines.Add("- $($entry.key): zh-CN {$expected} vs $($entry.locale) {$actual}")
        }
    }

    $duplicates = @($Result.duplicates)
    if ($duplicates.Count -gt 0) {
        $lines.Add('')
        $lines.Add("重复 key（$($duplicates.Count) 个）：")
        $shown = 0
        foreach ($entry in $duplicates) {
            if ($shown -ge 10) { break }
            $lines.Add("- $($entry.locale): $($entry.key)")
            $shown++
        }
        if ($duplicates.Count -gt $shown) { $lines.Add("- …共 $($duplicates.Count) 个") }
    }

    $empties = @($Result.emptyValues)
    if ($empties.Count -gt 0) {
        $lines.Add('')
        $lines.Add("空值（$($empties.Count) 个，仅提示）：")
        $shown = 0
        foreach ($entry in $empties) {
            if ($shown -ge 10) { break }
            $lines.Add("- $($entry.locale): $($entry.key)")
            $shown++
        }
        if ($empties.Count -gt $shown) { $lines.Add("- …共 $($empties.Count) 个") }
    }

    return ($lines -join "`n")
}

# ---------------------------------------------------------------------------
# version
# ---------------------------------------------------------------------------

function Test-VersionConsistency {
    param([string]$RepoRoot)

    $versions = [ordered]@{}
    $missingSources = [System.Collections.Generic.List[string]]::new()

    foreach ($source in $VERSION_SOURCES) {
        $path = Join-Path $RepoRoot $source.file
        $text = Read-TextFile $path

        if ($null -eq $text) {
            $missingSources.Add("$($source.key)（读不到 $($source.file)）")
            continue
        }

        $match = [regex]::Match($text, $source.pattern)
        if (-not $match.Success -or $match.Groups.Count -lt 2) {
            $missingSources.Add($source.key)
            continue
        }

        $value = $match.Groups[1].Value.Trim()
        $value = $value -replace '[.。,，]$', ''
        $versions[$source.key] = $value
    }

    $unique = [System.Collections.Generic.List[string]]::new()
    foreach ($value in $versions.Values) {
        if ([string]::IsNullOrEmpty($value)) { continue }
        if (-not $unique.Contains($value)) { $unique.Add($value) }
    }

    $payload = [ordered]@{
        ok             = ($missingSources.Count -eq 0 -and $unique.Count -eq 1)
        versions       = $versions
        unique         = @($unique)
        missingSources = @($missingSources)
    }

    return $payload
}

function Format-VersionResult {
    param($Result)

    $lines = [System.Collections.Generic.List[string]]::new()
    $unique = @($Result.unique)
    $missingSources = @($Result.missingSources)

    if ($Result.ok) {
        $lines.Add("✅ 版本号一致：$($unique[0])（6 处全部匹配）")
    }
    else {
        $lines.Add("❌ 版本号不一致：发现 $($unique.Count) 个不同取值 / $($missingSources.Count) 处缺失")
    }

    $lines.Add('')
    $lines.Add('| 位置 | 取值 |')
    $lines.Add('| --- | --- |')
    foreach ($key in $Result.versions.Keys) {
        $lines.Add("| $key | $($Result.versions[$key]) |")
    }

    if ($missingSources.Count -gt 0) {
        $lines.Add('')
        $lines.Add("未匹配到版本号：$($missingSources -join ', ')")
    }

    if (-not $Result.ok -and $unique.Count -gt 1) {
        $lines.Add('')
        $lines.Add("不同取值：$($unique -join ' / ')")
    }

    return ($lines -join "`n")
}

# ---------------------------------------------------------------------------
# guards: 可机器验证的 AGENTS.md 规则子集（规则 8 / 10.1 / 13 / 16 / 20 / 22 / 23）
#
# 这些规则此前只有「人肉自查」或「构建不报错」兜底，踩过坑：
#   - 规则 10.1：MenuItem.InputGesture 只显示不生效（2026-10-21 修复 5 个）
#   - 规则 13：keys 数组漏登记 → 菜单文字空白，构建不报错
#   - 规则 16：StorageProvider 原生对话框必须走 CustomFilePickerDialog
#   - 规则 8：新增 AppIcons.axaml 图标必须登记到 IconTestViewModel
#   - 规则 20：意图-执行只走契约（设置窗口构造点登记 / 双轨回传 / 执行器注入）
#   - 规则 22：数字输入不得裸绑（2026-10-28 TextBox 直绑 int → 红色校验文本）
#   - 规则 23：反序列化必须显式 options；AppSettings 不得有死开关
#   - 规则 23：格式身份必须走 ResolveReaderFormat（2026-11-05，KI-017：分卷 .001 被扩展名直判成 Zip，
#     预览 / 双击打开 / 缩略图全报 "Failed to locate the Zip Header"）
# ---------------------------------------------------------------------------

$GUARD_FILES = [ordered]@{
    keyBindingsCode = 'src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs'
    keyBindingsXaml = 'src/MantisZip.UI.Avalonia/Views/MainWindow.axaml'
    keyBindingsTest = 'tests/MantisZip.UI.Avalonia.Tests/MainWindowKeyBindingsTests.cs'
    mainWindowXaml  = 'src/MantisZip.UI.Avalonia/Views/MainWindow.axaml'
    filterBarXaml   = 'src/MantisZip.UI.Avalonia/Controls/MainFilterBar.axaml'
    mainViewModel   = 'src/MantisZip.UI.Avalonia/ViewModels/MainWindowViewModel.cs'
    appIcons        = 'src/MantisZip.UI.Avalonia/Resources/Icons/AppIcons.axaml'
    iconTestVm      = 'src/MantisZip.UI.Avalonia/ViewModels/IconTestViewModel.cs'
    filePicker      = 'src/MantisZip.UI.Avalonia/Dialogs/CustomFilePickerDialog.axaml.cs'
    sourceDir       = 'src'
}

# 登记形态两种都覆盖：KeyModifiers.Control 与 KeyModifiers.Control | KeyModifiers.Shift
$RE_KEYBINDING_ADD = [regex]::new('Add\(\s*Key\.(\w+)\s*,\s*(?<mods>[^,]+?)\s*,\s*[\w.()]+\s*\)')
$RE_INPUT_GESTURE = [regex]::new('InputGesture="([^"]+)"')
$RE_LOCALIZED_BINDING = [regex]::new('LocalizedStrings\[([^\]]+)\]')
$RE_QUOTED_STRING = [regex]::new('"((?:[^"\\]|\\.)+)"')
$RE_FILE_PICKER_API = [regex]::new('\b(OpenFilePickerAsync|SaveFilePickerAsync|OpenFolderPickerAsync)\s*\(')
$RE_APP_ICON_KEY = [regex]::new('x:Key="([^"]+)"')
$RE_ICON_RESOURCE_REF = [regex]::new('"Icon[A-Z][A-Za-z0-9]*"')
$RE_SIGNED_METHOD = [regex]::new('(?m)^[ \t]*(?:private|protected|public|internal)[^\r\n;=]*?\b([A-Za-z_]\w*)\s*\(')
# 规则 4：Classes="…" 的完整取值（用来按 token 判断，避免 ToolbarButtonIcon / ToolbarButtonLabel 误伤）
$RE_CLASSES_ATTR = [regex]::new('Classes="([^"]*)"')
# 规则 4：自定义 Button / ToggleButton 子类（含 partial / sealed / abstract / 泛型前的普通写法）
$RE_BUTTON_SUBCLASS = [regex]::new('class\s+(\w+)\s*:\s*(?:Button|ToggleButton)\b')
# 规则 4：资源键（x:Key 定义 / Resource= 引用 / 运行时 Resources["…"] 注入）
$RE_XAML_KEY = [regex]::new('x:Key="([^"]+)"')
$RE_XAML_COMMENT = [regex]::new('<!--.*?-->', [System.Text.RegularExpressions.RegexOptions]::Singleline)
$RE_RESOURCE_REF = [regex]::new('\b(?:Dynamic|Static)Resource\s+(?<key>[A-Za-z_][\w.]*)')
$RE_RESOURCES_INDEXER = [regex]::new('Resources\["([^"]+)"\]')
# 运行时拼接注入的键（如 Resources[k + "Thk"]）：后缀 → 前缀必须能在 .cs 里找到字面量
$RESOURCE_KEY_COMPOSED_SUFFIX = @('Thk')

# 规则 4：输入控件标签（含属性串）—— 用来查「本地 Background / BorderBrush 压住主题样式」
$RE_INPUT_ELEMENT = [regex]::new('<(?<tag>TextBox|NumericUpDown|ComboBox|AutoCompleteBox|MaskedTextBox)\b(?<attrs>(?:[^<>]|"[^"]*")*)>', [System.Text.RegularExpressions.RegexOptions]::Singleline)
# 输入控件上允许写本地 Background / BorderBrush 的文件 → 原因（双向核对：修掉就删行）
$INPUTBG_FILE_EXEMPT = [ordered]@{}

# 规则 26：文本文件里的控制字符 / 空文件（PowerShell 转义吞掉反引号、WriteAllText 被清空）
# 只扫 .md：反引号在 Markdown 里才是行内代码标记，被吞掉才会产生「文字少了一块」的用户可见损坏；
# .cs 里反引号本就非法，.ps1 里它是合法转义符（扫了必然误报）。
# tests/corpus 下的二进制语料天然含控制字符，靠扩展名白名单天然排除。
$CTRLCHAR_SCAN_FILES = @('AGENTS.md', 'CLAUDE.md', 'docs/MAINTENANCE.md')
$CTRLCHAR_SCAN_GLOBS = @('*.md')
$CTRLCHAR_SCAN_SKIP_DIRS = @('bin', 'obj', 'node_modules', '.git', '.codegraph')
$RE_CONTROL_CHAR = [regex]::new('[\x00-\x08\x0B\x0C\x0E-\x1F]')

# 文档时效性（规则 3）：AGENTS.md / MAINTENANCE.md 是「每次 session 必读」的门面，
# 写着已删除的文件、或把守卫条数写死在正文里，都会在无人察觉时变成误导。
$AGENTSDOC_FILES = @('AGENTS.md', 'docs/MAINTENANCE.md')
# 反引号里形如 a/b/c.ext 的 token 才当路径检查（排除 %ENV%、通配符、src/… 这类占位）
$RE_DOC_PATH_TOKEN = [regex]::new('`((?:[\w.\-]+[/\\])+[\w.\-]+\.(?:axaml|cs|ps1|md|json|yml|yaml|iss|props|csproj|xaml|sln|txt))`')
$RE_DOC_LINE_REF = [regex]::new('(?i)\bline\s+\d+|第\s*\d+\s*行')
$RE_DOC_GUARD_COUNT = [regex]::new('([一二三四五六七八九十]+)\s*条(?:规则)?守卫')
$RE_DOC_CI_STEP_COUNT = [regex]::new('(?:共\s*([0-9]+)\s*步|CI\s*([一二三四五六七八九十]+)\s*步)')
# 相对路径按这些前缀依次解析（文档里的短路径省略了 src/MantisZip.UI.Avalonia/ 之类）
$AGENTSDOC_PATH_ROOTS = @(
    ''
    'src/MantisZip.UI.Avalonia/'
    'src/MantisZip.Core/'
    'src/MantisZip.ShellExt/'
    'tests/MantisZip.UI.Avalonia.Tests/'
    'tests/MantisZip.Tests/'
    'scripts/'
    'docs/'
    'tools/dsh-plugin-mantiszip/'
)
# 允许文档提到尚不存在的文件（每项必须带原因）
$AGENTSDOC_PATH_ALLOW = @()

# ---------------------------------------------------------------------------
# 静默失败面三个守卫（2026-10-28 新增）：这三条对应三次真实事故
#   ① 规则 22：TextBox 直绑整数属性 → 敲字母后 Avalonia 渲染红色转换异常文本
#      （2026-10-28 设置窗口 7 处；2026-10-12 同类事故是 NumericUpDown 能输入小数）
#   ② 规则 23：JsonSerializer.Deserialize 用裸默认 options → 键名大小写不匹配时
#      「反序列化成功但字段全空」（2026-10-28 语言页翻译贡献者恒为空）
#   ③ 规则 23：AppSettings 写了属性但全仓无消费者 → 死开关
#      （CloseAfterCompress 从 v0.2.0 一直存着但没人读，2026-10-28 才发现）
# ---------------------------------------------------------------------------
$GUARD_UI_DIR = 'src/MantisZip.UI.Avalonia'
$GUARD_SETTINGS_FILE = 'src/MantisZip.UI.Avalonia/Models/AppSettings.cs'
$GUARD_SETTINGS_VM = 'src/MantisZip.UI.Avalonia/ViewModels/SettingsWindowViewModel.cs'

# 整数型属性 → 必须挂在受控控件上（NumericUpDown.intOnly 或 TextBox + NumericInput）
$NUMERIC_TYPES = @('int', 'long', 'short', 'byte', 'double', 'decimal', 'float')
# 这些类型可以小数，NumericUpDown 不强求 intOnly
$INTEGRAL_TYPES = @('int', 'long', 'short', 'byte')
$RE_NUMERIC_PROP = [regex]::new('(?m)^[ \t]*(?:public|internal|protected)\s+(?<type>int|long|short|byte|double|decimal|float)\??\s+(?<name>\w+)\s*(?:\{|=>)')
$RE_UI_ELEMENT = [regex]::new('<(?<tag>TextBox|NumericUpDown)\b(?<attrs>(?:[^<>]|"[^"]*")*)>', [System.Text.RegularExpressions.RegexOptions]::Singleline)
$RE_TEXT_BINDING = [regex]::new('Text\s*=\s*"\{Binding\s+(?:Path\s*=\s*)?(?<prop>\w+)')
$RE_VALUE_BINDING = [regex]::new('Value\s*=\s*"\{Binding\s+(?:Path\s*=\s*)?(?<prop>\w+)')
$RE_JSON_DESERIALIZE = [regex]::new('\bJsonSerializer\s*\.\s*Deserialize(?:<[^<>()]*>)?\s*\(')

# 已知死开关豁免表：属性名 → 原因（KI-009）。修掉一个就从这里删一行。
$SETTINGS_WIRING_EXEMPT = [ordered]@{
    ExtractDestination          = 'KI-009：只在设置窗口 VM 读写，解压目标实际由 CustomFilePickerDialog 的初始路径决定'
    EnableExtractMenu           = 'KI-009：src/ 里只有声明，疑似 WPF 时代菜单开关'
    EnableQuickCompress         = 'KI-009：src/ 里只有声明，疑似 WPF 时代菜单开关'
    ShowPasswordMatchNotification = 'KI-009：只有设置窗口 UI 与读写，无运行时消费者'
    FavoritePaths               = 'KI-009：只有声明与测试；收藏路径实际走 Core 的 FavoritePathManager'
}

# ---------------------------------------------------------------------------
# 规则 20：意图与执行之间只走契约（dialog-seam 守卫）
# 登记的是「文件 + 构造处数」而不是行号——行号每批改动都在漂，登记表要能活过重构。
# ---------------------------------------------------------------------------
$DIALOG_SEAM_REGISTRY = [ordered]@{
    'src/MantisZip.UI.Avalonia/Views/MainWindow.axaml.cs'             = 2
    'src/MantisZip.UI.Avalonia/App.CliCompress.cs'                    = 1
    'src/MantisZip.UI.Avalonia/App.CliExtract.cs'                     = 1
    'src/MantisZip.UI.Avalonia/Controls/Menus/TestMenuView.axaml.cs'  = 2
    # 窗口自身的静态入口 ShowWithPresetSelectionAsync 在类内部建窗（v0.5.5 第三步后半，2026-10-30）
    'src/MantisZip.UI.Avalonia/Dialogs/ExtractSettingsWindow.axaml.cs' = 1
}

# 设置窗口构造函数必须声明执行器形参（注入而非自己 new）
$DIALOG_SEAM_REQUIRED_WINDOWS = @(
    [ordered]@{
        file           = 'src/MantisZip.UI.Avalonia/Dialogs/CompressSettingsWindow.axaml.cs'
        sessionName    = 'ICompressSession'
        sessionPattern = [regex]::new('ICompressSession\s+\w+')
    }
    [ordered]@{
        file           = 'src/MantisZip.UI.Avalonia/Dialogs/ExtractSettingsWindow.axaml.cs'
        sessionName    = 'IExtractSession'
        sessionPattern = [regex]::new('IExtractSession\s+\w+')
    }
)

$RE_SETTING_WINDOW_CTOR = [regex]::new('\bnew\s+(?:Compress|Extract)SettingsWindow\s*\(')
$RE_LEGACY_SEAM = [regex]::new('\b(CloseAction|DialogResult)\b')
$RE_REQUEST_CTOR = [regex]::new('\bnew\s+(?:Compress|Extract)Request\b')
$DIALOG_SEAM_REQUEST_ALLOWED = @(
    'src/MantisZip.UI.Avalonia/Services/'
    'src/MantisZip.UI.Avalonia/App.CliCompress.cs'
    'src/MantisZip.UI.Avalonia/App.CliExtract.cs'
)

# 文件选择对话框的唯一豁免入口（规则 16）
$FILE_PICKER_WHITELIST_METHOD = 'SystemBrowse_Click'

function Get-LineNumber {
    param([string]$Text, [int]$Index)
    if ($Index -le 0) { return 1 }
    return ($Text.Substring(0, $Index) -split "`r?`n").Count
}

function ConvertTo-KeyGestureText {
    param([string]$KeyName, [string]$Modifiers)
    # 与 Avalonia KeyGesture.ToString() 的修饰键顺序一致：Ctrl+Shift+Alt+Win
    $parts = [System.Collections.Generic.List[string]]::new()
    if ($Modifiers -match '(?i)\bControl\b') { $parts.Add('Ctrl') }
    if ($Modifiers -match '(?i)\bShift\b') { $parts.Add('Shift') }
    if ($Modifiers -match '(?i)\bAlt\b') { $parts.Add('Alt') }
    if ($Modifiers -match '(?i)\b(?:Meta|Win)\b') { $parts.Add('Win') }
    $parts.Add($KeyName)
    return ($parts -join '+')
}

function ConvertTo-CanonicalGesture {
    param([string]$Raw)
    # 菜单里把逗号键写作 "Ctrl+,，KeyGesture.ToString() 是 "Ctrl+OemComma"
    $value = $Raw.Trim()
    if ($value.EndsWith(',')) {
        $value = $value.Substring(0, $value.Length - 1) + 'OemComma'
    }
    return $value
}

function Get-KeyBindingGestureList {
    param([string]$Code)
    $list = [System.Collections.Generic.List[string]]::new()
    foreach ($match in $RE_KEYBINDING_ADD.Matches($Code)) {
        $list.Add((ConvertTo-KeyGestureText -KeyName $match.Groups[1].Value -Modifiers $match.Groups[2].Value))
    }
    return @($list)
}

function Get-XamlInputGestureList {
    param([string]$Xaml)
    $list = [System.Collections.Generic.List[string]]::new()
    foreach ($match in $RE_INPUT_GESTURE.Matches($Xaml)) {
        $list.Add((ConvertTo-CanonicalGesture $match.Groups[1].Value))
    }
    return @($list)
}

function Get-ExpectedGestureList {
    param([string]$TestCode)
    $block = [regex]::Match($TestCode, 'string\[\] expected\s*=\s*\{(?<body>.*?)\}\s*;', 'Singleline')
    if (-not $block.Success) { return @() }
    $list = [System.Collections.Generic.List[string]]::new()
    foreach ($match in $RE_QUOTED_STRING.Matches($block.Groups['body'].Value)) {
        $value = $match.Groups[1].Value
        # 只收手势样式（英文/数字/+），中文注释或说明自然排除
        if ($value -notmatch '^[A-Za-z0-9+]+$') { continue }
        $list.Add($value)
    }
    return @($list)
}

function Get-RegisteredViewModelKeys {
    param([string]$Code)
    $block = [regex]::Match($Code, 'var keys = new\[\]\s*\{(?<body>.*?)\};', 'Singleline')
    if (-not $block.Success) { return @() }
    $list = [System.Collections.Generic.List[string]]::new()
    foreach ($match in $RE_QUOTED_STRING.Matches($block.Groups['body'].Value)) {
        $list.Add($match.Groups[1].Value)
    }
    return @($list)
}

function Get-JsonKeySet {
    param([string]$RepoRoot, [string]$RelativeDir)
    $directory = if ([System.IO.Path]::IsPathRooted($RelativeDir)) { $RelativeDir } else { Join-Path $RepoRoot $RelativeDir }
    $path = Join-Path $directory $I18N_FILES['zhCN']
    $raw = [System.IO.File]::ReadAllText($path)
    if ($raw.Length -gt 0 -and $raw[0] -eq [char]0xFEFF) { $raw = $raw.Substring(1) }
    $data = $raw | ConvertFrom-Json -AsHashtable
    return @($data.Keys)
}

function Get-EnclosingMethodName {
    param([string]$Text, [int]$TargetLine)
    $current = $null
    foreach ($match in $RE_SIGNED_METHOD.Matches($Text)) {
        $line = Get-LineNumber -Text $Text -Index $match.Index
        if ($line -gt $TargetLine) { break }
        $current = $match.Groups[1].Value
    }
    return $current
}

function New-GuardResult {
    param([string]$Id, [string]$Title, [bool]$Ok, $Issues, $Details)
    return [ordered]@{
        id      = $Id
        title   = $Title
        ok      = $Ok
        issues  = @($Issues)
        details = $Details
    }
}

# 规则 10.1：菜单显示的手势必须真的登记在 MainWindow.KeyBindings 上
function Test-GuardKeyBindings {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $code = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.keyBindingsCode)
    $xaml = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.keyBindingsXaml)
    $test = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.keyBindingsTest)

    if ($null -eq $code -or $null -eq $xaml -or $null -eq $test) {
        $issues.Add('读不到快捷键相关文件（MainWindow.axaml.cs / MainWindow.axaml / MainWindowKeyBindingsTests.cs）')
        return New-GuardResult -Id 'keybindings' -Title '快捷键登记（规则 10.1）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $registered = Get-KeyBindingGestureList $code
    $shown = Get-XamlInputGestureList $xaml
    $expected = Get-ExpectedGestureList $test

    foreach ($gesture in ($shown | Sort-Object -Unique)) {
        if ($registered -notcontains $gesture) {
            $issues.Add("菜单 InputGesture 显示 $gesture，但 MainWindow.KeyBindings 未登记 → 只显示不生效")
        }
    }
    foreach ($gesture in ($expected | Sort-Object -Unique)) {
        if ($registered -notcontains $gesture) {
            $issues.Add("测试期望 $gesture，但 MainWindow.KeyBindings 未登记")
        }
    }
    foreach ($gesture in ($registered | Sort-Object -Unique)) {
        if ($expected -notcontains $gesture) {
            $issues.Add("KeyBindings 已登记 $gesture，但 MainWindowKeyBindingsTests 期望清单未同步")
        }
    }
    if ($registered.Count -ne ($registered | Sort-Object -Unique).Count) {
        $issues.Add('KeyBindings 存在重复的手势登记')
    }

    return New-GuardResult -Id 'keybindings' -Title '快捷键登记（规则 10.1）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            registered    = @($registered | Sort-Object -Unique)
            shownInMenu   = @($shown | Sort-Object -Unique)
            expectedTests = @($expected | Sort-Object -Unique)
        })
}

# 规则 13：主窗口 XAML 绑定的 LocalizedStrings key 必须登记且三语有文案
function Test-GuardI18nBindings {
    param([string]$RepoRoot, [string]$RelativeLocalizationDir)

    $issues = [System.Collections.Generic.List[string]]::new()
    $bound = [System.Collections.Generic.List[string]]::new()

    foreach ($relative in @($GUARD_FILES.mainWindowXaml, $GUARD_FILES.filterBarXaml)) {
        $text = Read-TextFile (Join-Path $RepoRoot $relative)
        if ($null -eq $text) {
            $issues.Add("读不到 $relative")
            continue
        }
        foreach ($match in $RE_LOCALIZED_BINDING.Matches($text)) {
            $key = $match.Groups[1].Value.Trim()
            if (-not $bound.Contains($key)) { $bound.Add($key) }
        }
    }

    $viewModel = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.mainViewModel)
    if ($null -eq $viewModel) {
        $issues.Add("读不到 $($GUARD_FILES.mainViewModel)")
        return New-GuardResult -Id 'i18n-bindings' -Title '主窗口绑定 key 登记（规则 13）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $registered = Get-RegisteredViewModelKeys $viewModel
    $jsonKeys = Get-JsonKeySet -RepoRoot $RepoRoot -RelativeDir $RelativeLocalizationDir

    foreach ($key in ($bound | Sort-Object)) {
        if ($registered -notcontains $key) {
            $issues.Add("$GUARD_FILES.mainWindowXaml 绑定 $key，但 UpdateLocalizedStrings() keys 数组未登记 → 运行时文字空白且构建不报错")
        }
    }
    foreach ($key in ($registered | Sort-Object)) {
        if ($jsonKeys -notcontains $key) {
            $issues.Add("UpdateLocalizedStrings() 登记 $key，但三语 JSON 缺少该 key")
        }
    }

    return New-GuardResult -Id 'i18n-bindings' -Title '主窗口绑定 key 登记（规则 13）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            boundCount      = $bound.Count
            registeredCount = $registered.Count
            jsonKeyCount    = $jsonKeys.Count
        })
}

# 规则 16：禁止原生 StorageProvider，唯一豁免 CustomFilePickerDialog.SystemBrowse_Click
function Test-GuardFilePicker {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $sourceDir = Join-Path $RepoRoot $GUARD_FILES.sourceDir
    if (-not (Test-Path -LiteralPath $sourceDir)) {
        $issues.Add("读不到源码目录：$($GUARD_FILES.sourceDir)")
        return New-GuardResult -Id 'filepicker' -Title '文件选择器入口（规则 16）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $hitCount = 0
    $allowedCount = 0

    $files = Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

    foreach ($file in $files) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        if ($text.IndexOf('PickerAsync', [System.StringComparison]::Ordinal) -lt 0) { continue }

        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
        foreach ($match in $RE_FILE_PICKER_API.Matches($text)) {
            $hitCount++
            $api = $match.Groups[1].Value
            $line = Get-LineNumber -Text $text -Index $match.Index

            if ($relative -ne $GUARD_FILES.filePicker) {
                $issues.Add("$relative`:$line 调用 $api（原生 StorageProvider 已禁用，改用 CustomFilePickerDialog）")
                continue
            }

            $method = Get-EnclosingMethodName -Text $text -TargetLine $line
            if ($method -ne $FILE_PICKER_WHITELIST_METHOD) {
                $issues.Add("$relative`:$line 在 $method 中调用 $api（唯一豁免点是 $FILE_PICKER_WHITELIST_METHOD 的降级通道）")
                continue
            }
            $allowedCount++
        }
    }

    return New-GuardResult -Id 'filepicker' -Title '文件选择器入口（规则 16）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            hits    = $hitCount
            allowed = $allowedCount
        })
}

# 规则 8：AppIcons.axaml 定义的图标必须登记到 IconTestViewModel
function Test-GuardIcons {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $icons = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.appIcons)
    $testVm = Read-TextFile (Join-Path $RepoRoot $GUARD_FILES.iconTestVm)

    if ($null -eq $icons -or $null -eq $testVm) {
        $issues.Add('读不到图标文件（AppIcons.axaml / IconTestViewModel.cs）')
        return New-GuardResult -Id 'icons' -Title '图标登记（规则 8）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $defined = @($RE_APP_ICON_KEY.Matches($icons) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
    $registered = @($RE_ICON_RESOURCE_REF.Matches($testVm) | ForEach-Object { $_.Value.Trim('"') } | Sort-Object -Unique)

    foreach ($key in $defined) {
        if ($registered -notcontains $key) {
            $issues.Add("$key 在 AppIcons.axaml 定义，但 IconTestViewModel.LoadAllIcons() 未登记")
        }
    }
    foreach ($key in $registered) {
        if ($defined -notcontains $key) {
            $issues.Add("IconTestViewModel 引用 $key，但 AppIcons.axaml 未定义")
        }
    }

    return New-GuardResult -Id 'icons' -Title '图标登记（规则 8）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            definedCount    = $defined.Count
            registeredCount = $registered.Count
        })
}

# 规则 20：设置窗口 ↔ 执行器之间的接缝只许走契约（ConfirmOutcome / Settings 载荷 / RunContext）
# 四类检查对应 AGENTS.md 规则 20 的五条：构造点登记、双轨回传、请求构造、执行器注入。
function Test-GuardDialogSeam {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $sourceDir = Join-Path $RepoRoot $GUARD_FILES.sourceDir
    if (-not (Test-Path -LiteralPath $sourceDir)) {
        $issues.Add("读不到源码目录：$($GUARD_FILES.sourceDir)")
        return New-GuardResult -Id 'dialogseam' -Title '意图-执行接缝（规则 20）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $files = Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

    $ctorCounts = @{}
    $requestCount = 0
    $legacyCount = 0

    foreach ($file in $files) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')

        # ① 设置窗口构造点必须先登记（登记「文件 + 处数」，行号会漂移）
        $ctorHits = 0
        foreach ($match in $RE_SETTING_WINDOW_CTOR.Matches($text)) {
            $ctorHits++
            if (-not $DIALOG_SEAM_REGISTRY.Contains($relative)) {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relative`:$line 构造设置窗口，但该文件不在 dialog-seam 登记表（新入口请先确认它确实需要自己建窗，再登记）")
            }
            else {
                $ctorCounts[$relative] = $ctorHits
            }
        }

        # ② 双轨回传（CloseAction / DialogResult）禁止出现；注释里追述历史写法不算
        $offset = 0
        foreach ($raw in ($text -split "(?<=\n)")) {
            $lineText = $raw.TrimEnd("`r", "`n")
            $lineStart = $offset
            $offset += $raw.Length
            if ($lineText.TrimStart().StartsWith('//')) { continue }
            if ($lineText -match '^\s*\*') { continue }
            foreach ($match in $RE_LEGACY_SEAM.Matches($lineText)) {
                $legacyCount++
                if ($legacyCount -le 20) {
                    $line = Get-LineNumber -Text $text -Index ($lineStart + $match.Index)
                    $issues.Add("$relative`:$line 仍在用 $($match.Groups[1].Value)（双轨回传已废弃：确认请交出 ConfirmOutcome<T> 载荷）")
                }
            }
        }

        # ③ 归档请求只许在执行器与 CLI 直通路径里构造，界面层不许自己拼
        foreach ($match in $RE_REQUEST_CTOR.Matches($text)) {
            $requestCount++
            $allowed = $false
            foreach ($prefix in $DIALOG_SEAM_REQUEST_ALLOWED) {
                if ($relative -like "$prefix*") { $allowed = $true; break }
            }
            if (-not $allowed) {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relative`:$line 构造归档请求（只许出现在执行器与 CLI 直通路径：压缩/解压经 RunAsync 载荷）")
            }
        }
    }

    # 登记表反向核对：登记了却没找到对应处数 = 登记表过期，或入口被悄悄删掉
    foreach ($relative in $DIALOG_SEAM_REGISTRY.Keys) {
        $expected = $DIALOG_SEAM_REGISTRY[$relative]
        $actual = if ($ctorCounts.ContainsKey($relative)) { $ctorCounts[$relative] } else { 0 }
        if ($actual -ne $expected) {
            $issues.Add("$relative 登记 $expected 处设置窗口构造点，实际 $actual 处（改入口时同步更新登记表）")
        }
    }

    # ④ 两个设置窗口必须收执行器形参（注入，不许自己 new）
    foreach ($window in $DIALOG_SEAM_REQUIRED_WINDOWS) {
        $path = Join-Path $RepoRoot $window.file
        if (-not (Test-Path -LiteralPath $path)) {
            $issues.Add("读不到 $($window.file)")
            continue
        }
        $windowText = [System.IO.File]::ReadAllText($path)
        if (-not $window.sessionPattern.IsMatch($windowText)) {
            $issues.Add("$($window.file) 的构造函数缺少 $($window.sessionName) 形参（规则 20：设置窗口必须注入执行器）")
        }
    }

    return New-GuardResult -Id 'dialogseam' -Title '意图-执行接缝（规则 20）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            registeredWindows = $ctorCounts.Count
            requests          = $requestCount
            legacyUses        = $legacyCount
        })
}

# 规则 22：控件形态必须与绑定类型匹配（数字输入不得裸绑）
# 事故 1（2026-10-28）：设置窗口 7 个 TextBox 直绑 int/long → 敲字母后 Avalonia 渲染红色转换异常文本
# 事故 2（2026-10-12）：整数型 NumericUpDown 默认 ParsingNumberStyle=Any → 能输入 8.5，写回 int 才截断
function Test-GuardNumericBinding {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $uiDir = Join-Path $RepoRoot $GUARD_UI_DIR
    if (-not (Test-Path -LiteralPath $uiDir)) {
        $issues.Add("读不到 UI 目录：$GUARD_UI_DIR")
        return New-GuardResult -Id 'numericbinding' -Title '数字输入受控（规则 22）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $numeric = @{}
    $csFiles = Get-ChildItem -LiteralPath $uiDir -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
    foreach ($file in $csFiles) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        foreach ($match in $RE_NUMERIC_PROP.Matches($text)) {
            $numeric[$match.Groups['name'].Value] = $match.Groups['type'].Value
        }
    }

    $axamlFiles = Get-ChildItem -LiteralPath $uiDir -Recurse -Filter *.axaml -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
    $checked = 0

    foreach ($file in $axamlFiles) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')

        foreach ($match in $RE_UI_ELEMENT.Matches($text)) {
            $tag = $match.Groups['tag'].Value
            $attrs = $match.Groups['attrs'].Value
            $line = Get-LineNumber -Text $text -Index $match.Index

            if ($tag -eq 'TextBox') {
                $binding = $RE_TEXT_BINDING.Match($attrs)
                if (-not $binding.Success) { continue }
                $prop = $binding.Groups['prop'].Value
                if (-not $numeric.ContainsKey($prop)) { continue }
                $checked++

                # 受控形态：挂 NumericInput；或显示型（转换器）、只读展示
                if ($attrs -match 'NumericInput\.Enabled\s*=\s*"True"') { continue }
                if ($attrs -match 'Converter\s*=') { continue }
                if ($attrs -match 'IsReadOnly\s*=\s*"True"') { continue }
                if ($attrs -match 'IsEnabled\s*=\s*"False"') { continue }

                $issues.Add("$relative`:$line TextBox 直绑数字属性 $prop（$($numeric[$prop])）—— 敲非数字会渲染红色校验文本；改 NumericUpDown Classes='intOnly' 或挂 behaviors:NumericInput")
                continue
            }

            # NumericUpDown 绑整数属性必须挂 intOnly（否则能输入小数）
            $valueBinding = $RE_VALUE_BINDING.Match($attrs)
            if (-not $valueBinding.Success) { continue }
            $prop = $valueBinding.Groups['prop'].Value
            if (-not $numeric.ContainsKey($prop)) { continue }
            if ($INTEGRAL_TYPES -notcontains $numeric[$prop]) { continue }
            $checked++

            if ($attrs -match 'Classes\s*=\s*"[^"]*\bintOnly\b') { continue }
            $issues.Add("$relative`:$line NumericUpDown 绑整数属性 $prop 缺 Classes='intOnly'（默认 ParsingNumberStyle=Any 允许输入小数）")
        }
    }

    return New-GuardResult -Id 'numericbinding' -Title '数字输入受控（规则 22）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            numericProperties = $numeric.Count
            checkedBindings   = $checked
        })
}

# 规则 23：反序列化必须显式给 options（裸默认 options 在键名大小写不匹配时静默返回空对象）
function Get-JsonDeserializeArgCount {
    param([string]$Text, [int]$OpenParenIndex)

    $depth = 0
    $commas = 0
    for ($i = $OpenParenIndex; $i -lt $Text.Length; $i++) {
        $ch = $Text[$i]
        if ($ch -eq '(') { $depth++; continue }
        if ($ch -eq ')') {
            $depth--
            if ($depth -eq 0) { break }
            continue
        }
        if ($ch -eq ',' -and $depth -eq 1) { $commas++ }
    }
    return ($commas + 1)
}

function Test-GuardJsonOptions {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $files = Get-ChildItem -LiteralPath (Join-Path $RepoRoot $GUARD_FILES.sourceDir) -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

    $total = 0
    $offenders = 0

    foreach ($file in $files) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
        if ($relative.StartsWith('tests/')) { continue }

        foreach ($match in $RE_JSON_DESERIALIZE.Matches($text)) {
            $line = Get-LineNumber -Text $text -Index $match.Index
            $lineStart = $text.LastIndexOf("`n", [Math]::Max($match.Index - 1, 0))
            $prefix = if ($lineStart -ge 0) { $text.Substring($lineStart + 1, $match.Index - $lineStart - 1) } else { $text.Substring(0, $match.Index) }
            $trimmed = $prefix.TrimStart()
            if ($trimmed.StartsWith('//') -or $trimmed.StartsWith('*') -or $trimmed.StartsWith('///')) { continue }

            $total++
            $argCount = Get-JsonDeserializeArgCount -Text $text -OpenParenIndex ($match.Index + $match.Length - 1)
            if ($argCount -le 1) {
                $offenders++
                if ($offenders -le 20) {
                    $issues.Add("$relative`:$line JsonSerializer.Deserialize 用了裸默认 options（键名大小写不匹配时会静默返回空对象）→ 传 JsonDefaults.CaseInsensitive")
                }
            }
        }
    }

    return New-GuardResult -Id 'jsonoptions' -Title '反序列化显式 options（规则 23）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            deserializeCalls = $total
            bareOptionsCalls = $offenders
        })
}

# 规则 23：AppSettings 的每个属性都必须有运行时消费者，否则就是「死开关」
# 事故：CloseAfterCompress 从 v0.2.0 一直存着但全仓没人读，2026-10-28 才发现（已删）
function Test-GuardSettingsWiring {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $settingsPath = Join-Path $RepoRoot $GUARD_SETTINGS_FILE
    if (-not (Test-Path -LiteralPath $settingsPath)) {
        $issues.Add("读不到 $GUARD_SETTINGS_FILE")
        return New-GuardResult -Id 'settingswiring' -Title '设置项接线（规则 23）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $settingsText = [System.IO.File]::ReadAllText($settingsPath)
    $properties = @([regex]::Matches($settingsText, '(?m)^[ \t]*public\s+[\w\.\?<>\[\],\s]+\s+(\w+)\s*\{\s*get') |
            ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)

    # 「消费者」= 除 AppSettings.cs 自身声明行、除设置窗口 VM 之外，任何 src 代码里的引用；
    # AppSettings.cs 内部的迁移/归一化代码算消费者（否则 MultiThreadedStoreFormatIds 之类会误报）。
    $consumers = [System.Collections.Generic.List[string]]::new()
    $files = Get-ChildItem -LiteralPath (Join-Path $RepoRoot $GUARD_FILES.sourceDir) -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
    foreach ($file in $files) {
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
        if ($relative -eq $GUARD_SETTINGS_FILE) { continue }
        if ($relative -eq $GUARD_SETTINGS_VM) { continue }
        $consumers.Add([System.IO.File]::ReadAllText($file.FullName))
    }

    $dead = [System.Collections.Generic.List[string]]::new()
    foreach ($property in $properties) {
        $pattern = "\b$([regex]::Escape($property))\b"
        $wired = $false

        foreach ($text in $consumers) {
            if ($text -match $pattern) { $wired = $true; break }
        }
        # 自身文件里出现 2 次以上（声明 + 逻辑引用）也算接上了
        if (-not $wired) {
            $selfHits = ([regex]::Matches($settingsText, $pattern)).Count
            if ($selfHits -ge 2) { $wired = $true }
        }

        if (-not $wired) { $dead.Add($property) }
    }

    $unexpected = [System.Collections.Generic.List[string]]::new()
    foreach ($property in $dead) {
        if ($SETTINGS_WIRING_EXEMPT.Contains($property)) { continue }
        $unexpected.Add($property)
        $issues.Add("AppSettings.$property 有持久化与设置窗口读写，但 src/ 里没有任何运行时消费者（死开关）→ 删掉它，或先登记到 `$SETTINGS_WIRING_EXEMPT + docs/KNOWN_ISSUES.md 的 KI-009")
    }
    # 反向核对：豁免表里的属性如果已经接上或被删，就把豁免删掉（保持表诚实）
    foreach ($property in $SETTINGS_WIRING_EXEMPT.Keys) {
        if (-not ($properties -contains $property)) {
            $issues.Add("豁免表里的 AppSettings.$property 已不存在，请从 SETTINGS_WIRING_EXEMPT 删除（保持豁免表诚实）")
        }
        elseif ($dead -notcontains $property) {
            $issues.Add("豁免表里的 AppSettings.$property 现在已有运行时消费者，请从 SETTINGS_WIRING_EXEMPT 删除")
        }
    }

    return New-GuardResult -Id 'settingswiring' -Title '设置项接线（规则 23）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            settingsProperties = $properties.Count
            deadSwitches       = $dead.Count
            exempted           = $SETTINGS_WIRING_EXEMPT.Count
        })
}

function Test-GuardFormatIdentity {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $uiDir = Join-Path $RepoRoot $GUARD_UI_DIR
    if (-not (Test-Path -LiteralPath $uiDir)) {
        $issues.Add("读不到 UI 目录：$GUARD_UI_DIR")
        return New-GuardResult -Id 'formatidentity' -Title '格式身份单一入口（规则 23）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    # ① UI 侧唯一允许直接问「扩展名 → 格式」的位置（它自己应委派 ResolveReaderFormat）。
    #    其他调用点一律违规：分卷 / SFX 路径只看扩展名会被判成 Zip（KI-017 事故）。
    $allowedRelative = 'src/MantisZip.UI.Avalonia/Models/ArchiveFormatHelper.cs'
    $factoryCalls = 0
    $files = Get-ChildItem -LiteralPath $uiDir -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

    foreach ($file in $files) {
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
        $text = [System.IO.File]::ReadAllText($file.FullName)
        foreach ($match in [regex]::Matches($text, 'ArchiveEngineFactory\.GetFormatByExtension\s*\(')) {
            $factoryCalls++
            if ($relative -eq $allowedRelative) { continue }
            $line = Get-LineNumber -Text $text -Index $match.Index
            $issues.Add("$relative`:$line 直接调 GetFormatByExtension —— 分卷(.001/.z01/.r00)与 SFX 会被判成 Zip（KI-017：预览/双击/缩略图报 Failed to locate the Zip Header）→ 改 ArchiveFormatHelper.GetFormat")
        }
    }

    # ② 单一入口本身必须还在委派（拆掉它 = 全仓退回扩展名直判，且构建不报错）
    $helperPath = Join-Path $RepoRoot $allowedRelative
    if (Test-Path -LiteralPath $helperPath) {
        $helperText = [System.IO.File]::ReadAllText($helperPath)
        if ($helperText -notmatch 'ArchiveEngineFactory\.ResolveReaderFormat\s*\(') {
            $issues.Add("$allowedRelative 的 GetFormat 未委派 ArchiveEngineFactory.ResolveReaderFormat（格式身份单一入口被拆掉）")
        }
    }
    else {
        $issues.Add("读不到 $allowedRelative")
    }

    # ③ 解析器必须仍然处理分卷与 SFX 两条（少了任一条都会静默退回 Zip）
    $factoryPath = Join-Path $RepoRoot 'src/MantisZip.Core/Abstractions/ArchiveEngine.cs'
    if (Test-Path -LiteralPath $factoryPath) {
        $factoryText = [System.IO.File]::ReadAllText($factoryPath)
        if ($factoryText -notmatch 'public static ArchiveFormat ResolveReaderFormat\s*\(') {
            $issues.Add("src/MantisZip.Core/Abstractions/ArchiveEngine.cs 缺 ResolveReaderFormat（有效格式入口被删）")
        }
        else {
            if ($factoryText -notmatch 'TryGetVolumeBase') {
                $issues.Add("ResolveReaderFormat 未处理分卷（缺 TryGetVolumeBase 分支）→ 分卷会退回扩展名判成 Zip")
            }
            if ($factoryText -notmatch 'SfxProbe\.TryGetPayloadFormat') {
                $issues.Add("ResolveReaderFormat 未处理 SFX（缺 SfxProbe.TryGetPayloadFormat 分支）→ SFX 会退回扩展名判成 Zip")
            }
        }
    }
    else {
        $issues.Add("读不到 src/MantisZip.Core/Abstractions/ArchiveEngine.cs")
    }

    # ④ 分卷解析成 SevenZip 之后 CanAdd/CanDelete(SevenZip) 都是 true —— 增删入口必须另按分卷位拦一次，
    #    否则「打开分卷包」会变成「往多卷集里写」（7z.dll 不支持原地更新多卷集）。
    $vmPath = Join-Path $RepoRoot $GUARD_FILES.mainViewModel
    if (Test-Path -LiteralPath $vmPath) {
        $vmText = [System.IO.File]::ReadAllText($vmPath)
        $hasVolumeFlag = $vmText -match 'IsCurrentVolumeSet\s*=>'
        if (-not $hasVolumeFlag) {
            $issues.Add("$($GUARD_FILES.mainViewModel) 缺 IsCurrentVolumeSet —— 分卷集会被当成可写包")
        }
        else {
            $canDeleteBlock = [regex]::Match($vmText, '(?s)public bool CanDeleteEntries\s*=>.*?;')
            $canAddBlock = [regex]::Match($vmText, '(?s)public bool CanAddEntries\s*=>.*?;')
            if (-not ($canDeleteBlock.Success -and $canDeleteBlock.Value -match 'IsCurrentVolumeSet')) {
                $issues.Add("$($GUARD_FILES.mainViewModel) 的 CanDeleteEntries 未拦分卷集（IsCurrentVolumeSet）")
            }
            if (-not ($canAddBlock.Success -and $canAddBlock.Value -match 'IsCurrentVolumeSet')) {
                $issues.Add("$($GUARD_FILES.mainViewModel) 的 CanAddEntries 未拦分卷集（IsCurrentVolumeSet）")
            }
        }
    }
    else {
        $issues.Add("读不到 $($GUARD_FILES.mainViewModel)")
    }

    return New-GuardResult -Id 'formatidentity' -Title '格式身份单一入口（规则 23）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            formatByExtensionCalls = $factoryCalls
            allowedFile            = $allowedRelative
        })
}

# 规则 4：按钮样式选型 + 自定义按钮子类必须有模板
# 事故 1（2026-11-12）：压缩设置窗「插入占位符 / 存为预设 / 删除 / 帮助」+ 设置页三行「插入占位符」
#   共 7 处误挂主窗口工具栏专用的 ToolbarButton —— 比同排输入框高一档、底色是头部灰，
#   贴在设置窗/对话框的 ThemeSurfaceBgBrush 卡片里既不成组也像补丁。
# 事故 2（2026-11-12）：PlaceholderInsertButton 漏写 StyleKeyOverride 时 Avalonia 按子类类型
#   找不到 ControlTheme → 无模板 → 点了完全没反应（不报错、不抛异常，Click 永不触发）。
function Test-GuardButtonStyle {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $scannedXaml = 0
    $scannedTypes = 0

    # ① 设置窗 / 对话框（ThemeSurfaceBgBrush 卡片）里不许出现独立的 ToolbarButton token
    $uiRoot = Join-Path $RepoRoot 'src/MantisZip.UI.Avalonia'
    $targets = [System.Collections.Generic.List[string]]::new()
    $dialogsDir = Join-Path $uiRoot 'Dialogs'
    if (Test-Path -LiteralPath $dialogsDir) {
        foreach ($f in (Get-ChildItem -LiteralPath $dialogsDir -Filter *.axaml -File)) {
            $targets.Add($f.FullName)
        }
    }
    $settingsXaml = Join-Path $uiRoot 'Views/SettingsWindow.axaml'
    if (Test-Path -LiteralPath $settingsXaml) { $targets.Add($settingsXaml) }

    foreach ($path in $targets) {
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $path).Replace('\', '/')
        $text = [System.IO.File]::ReadAllText($path)
        $scannedXaml++
        foreach ($match in $RE_CLASSES_ATTR.Matches($text)) {
            $tokens = $match.Groups[1].Value -split '\s+'
            if ($tokens -contains 'ToolbarButton') {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relative`:$line 在设置窗/对话框里挂了 ToolbarButton（规则 4：卡片内用全局 Button 默认样式，纯图标按钮只挂 ToolbarIcon）")
            }
        }
    }

    # ② 自定义 Button / ToggleButton 子类必须覆盖 StyleKeyOverride，否则没有模板、点了没反应
    $sourceDir = Join-Path $RepoRoot $GUARD_FILES.sourceDir
    if (-not (Test-Path -LiteralPath $sourceDir)) {
        $issues.Add("读不到源码目录：$($GUARD_FILES.sourceDir)")
    }
    else {
        $files = Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter *.cs -File |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
        foreach ($file in $files) {
            $text = [System.IO.File]::ReadAllText($file.FullName)
            $classMatch = $RE_BUTTON_SUBCLASS.Match($text)
            if (-not $classMatch.Success) { continue }
            $scannedTypes++
            $name = $classMatch.Groups[1].Value
            $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
            if ($text -notmatch 'StyleKeyOverride') {
                $line = Get-LineNumber -Text $text -Index $classMatch.Index
                $issues.Add("$relative`:$line 的 $name 继承自 Button/ToggleButton 但没有 StyleKeyOverride（漏了会没有模板、点击无响应）")
            }
        }
    }

    return New-GuardResult -Id 'buttonstyle' -Title '按钮样式选型（规则 4）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            xamlFiles   = $scannedXaml
            buttonTypes = $scannedTypes
        })
}

function Test-GuardResourceKeys {
    param([string]$RepoRoot)

    # 规则 4：DynamicResource / StaticResource 引用的键必须有定义，否则静默取不到值
    # （画刷缺失 = 透明 → 边框/分隔线直接消失，构建与测试全绿，只有用户看得见）。
    # 定义来源三处：Theme*.axaml 的 x:Key、src 下任意 .axaml 的 x:Key、
    # 以及运行时 Resources["…"] = … 注入（紧凑度/缩略图参数）。
    $issues = [System.Collections.Generic.List[string]]::new()
    $uiRoot = Join-Path $RepoRoot $GUARD_FILES.sourceDir
    $scannedXaml = 0
    $scannedKeys = 0

    if (-not (Test-Path -LiteralPath $uiRoot)) {
        $issues.Add("读不到源码目录：$($GUARD_FILES.sourceDir)")
        return New-GuardResult -Id 'resourcekeys' -Title '资源键定义（规则 4）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    $xamlFiles = Get-ChildItem -LiteralPath $uiRoot -Recurse -Filter *.axaml -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
    $csFiles = Get-ChildItem -LiteralPath $uiRoot -Recurse -Filter *.cs -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

    # ① 定义集合：.axaml 的 x:Key（注释块先剔除，避免把注释里的示例当成定义）
    $defined = [System.Collections.Generic.HashSet[string]]::new()
    foreach ($file in $xamlFiles) {
        $text = $RE_XAML_COMMENT.Replace([System.IO.File]::ReadAllText($file.FullName), '')
        foreach ($match in $RE_XAML_KEY.Matches($text)) { [void]$defined.Add($match.Groups[1].Value) }
    }

    # ② 运行时注入：Resources["Key"] = …（含 Thk 这类拼接后缀，靠字面量前缀反推）
    $codeTexts = @{}
    foreach ($file in $csFiles) {
        $codeTexts[$file.FullName] = [System.IO.File]::ReadAllText($file.FullName)
    }
    foreach ($text in $codeTexts.Values) {
        foreach ($match in $RE_RESOURCES_INDEXER.Matches($text)) { [void]$defined.Add($match.Groups[1].Value) }
    }
    # Resources[k + "Thk"] 形态：把 .cs 里出现过的、以该后缀结尾的字面量前缀也视为可定义
    # （例：suffix Thk → "SpacingXsThk" 由 "SpacingXs" + "Thk" 生成，源码里没有 "SpacingXsThk" 字面量）
    $composedSuffixes = [System.Collections.Generic.HashSet[string]]::new()
    foreach ($text in $codeTexts.Values) {
        foreach ($match in [regex]::Matches($text, 'Resources\[\s*\w+\s*\+\s*"(?<suffix>[A-Za-z]+)"\s*\]')) {
            [void]$composedSuffixes.Add($match.Groups['suffix'].Value)
        }
        foreach ($suffix in $RESOURCE_KEY_COMPOSED_SUFFIX) { [void]$composedSuffixes.Add($suffix) }
    }

    # ③ 引用集合：只扫 .axaml（XAML 的 {DynamicResource X} / {StaticResource X}）。
    # C# 侧用字符串键查资源（TryFindResource / Resources.TryGetResource），键名是运行时参数，
    # 文本级静态判断误报率高（XML 文档注释里就有示例），不纳入本守卫范围。
    $refs = [ordered]@{}
    foreach ($file in $xamlFiles) {
        $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
        $text = $RE_XAML_COMMENT.Replace([System.IO.File]::ReadAllText($file.FullName), '')
        $scannedXaml++
        foreach ($match in $RE_RESOURCE_REF.Matches($text)) {
            $key = $match.Groups['key'].Value
            if (-not $refs.Contains($key)) { $refs[$key] = [System.Collections.Generic.List[string]]::new() }
            $line = Get-LineNumber -Text $text -Index $match.Index
            $refs[$key].Add("$relative`:$line")
        }
    }

    $scannedKeys = $refs.Count
    foreach ($key in $refs.Keys) {
        if ($defined.Contains($key)) { continue }
        # 拼接生成：去掉已知后缀后，前缀必须是 .cs 里的字面量
        $composed = $false
        foreach ($suffix in $composedSuffixes) {
            if ($key.EndsWith($suffix) -and $key.Length -gt $suffix.Length) {
                $prefix = $key.Substring(0, $key.Length - $suffix.Length)
                foreach ($text in $codeTexts.Values) {
                    if ($text.Contains('"' + $prefix + '"')) { $composed = $true; break }
                }
            }
            if ($composed) { break }
        }
        if ($composed) { continue }

        $where = ($refs[$key] | Select-Object -First 3) -join '、'
        $more = if ($refs[$key].Count -gt 3) { " 等 $($refs[$key].Count) 处" } else { '' }
        $issues.Add("资源键 '$key' 被引用但从未定义（$where$more）→ 运行时静默取不到值；规则 4 要求在 ThemeLight.axaml + ThemeDark.axaml 成对补 <SolidColorBrush> 或改引用已有键")
    }

    return New-GuardResult -Id 'resourcekeys' -Title '资源键定义（规则 4）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            xamlFiles = $scannedXaml
            keysUsed  = $scannedKeys
            keysDefined = $defined.Count
        })
}

# 规则 4：输入控件的底色/边框必须由主题键独占（issue #86）
# 事故（2026-12-05）：全仓 19 个文件 116 处给 TextBox / ComboBox 等写了本地
#   Background="{DynamicResource ThemeSurfaceBgBrush}"。本地值优先级高于 Style，
#   于是主题里新增的 ThemeInput*Brush / 态样式全部压不动它 —— 浅色主题下「可编辑」
#   与「禁用」背景同是 #FFFFFF（五态同像素），用户看不出哪个框能输入。
#   坏法没有任何症状：构建通过、测试通过、不报错、不警告，只有肉眼可见。
# 两查：
#   ① 正向：App.axaml 里那几条「让底色透出来」的样式必须还在（删掉就退回五态同色）；
#   ② 反向：src/ 下 .axaml 的输入控件标签上不许出现 Background= / BorderBrush=。
function Test-GuardInputBackground {
    param([string]$RepoRoot)

    $issues = [System.Collections.Generic.List[string]]::new()
    $appXaml = Join-Path $RepoRoot 'src/MantisZip.UI.Avalonia/App.axaml'
    if (-not (Test-Path -LiteralPath $appXaml)) {
        $issues.Add('读不到 src/MantisZip.UI.Avalonia/App.axaml')
        return New-GuardResult -Id 'inputbg' -Title '输入控件底色归主题（规则 4）' -Ok $false -Issues $issues -Details ([ordered]@{})
    }

    # ① 正向：四道「输入控件模板内 ScrollViewer 透明」+ 禁用态边框 + .flush 压平，缺任一即失败。
    #    必须按控件名逐条查：全局 ScrollViewer 样式会把模板内的滚动宿主涂在 Border 之上，
    #    少了任一条就有一类输入控件退回「看不出边界」。
    $appText = [System.IO.File]::ReadAllText($appXaml)
    $requiredStyles = [ordered]@{
        'TextBox /template/ ScrollViewer'         = 'TextBox'
        'NumericUpDown /template/ ScrollViewer'   = 'NumericUpDown'
        'AutoCompleteBox /template/ ScrollViewer' = 'AutoCompleteBox'
        'MaskedTextBox /template/ ScrollViewer'   = 'MaskedTextBox'
        'TextBox.flush /template/ Border#PART_BorderElement' = 'flush（无底无框内联框）'
    }
    foreach ($selector in $requiredStyles.Keys) {
        $pattern = 'Selector\s*=\s*"' + [regex]::Escape($selector) + '"'
        if ($appText -notmatch $pattern) {
            $issues.Add("App.axaml 缺样式 '$selector'（$($requiredStyles[$selector])）—— 全局 ScrollViewer 样式会盖住输入框底色与边框，退回五态同色（issue #86）")
        }
    }
    foreach ($stateSelector in @(
            'TextBox:disabled:not(#PART_EditableTextBox) /template/ Border#PART_BorderElement'
            'TextBox:not(:pointerover):not(:focus-within):not(:disabled):not(#PART_EditableTextBox) /template/ Border#PART_BorderElement'
        )) {
        if ($appText -notmatch ('Selector\s*=\s*"' + [regex]::Escape($stateSelector) + '"')) {
            $issues.Add("App.axaml 缺输入态样式 '$stateSelector'（可编辑 / 禁用态的底色与边框来源）")
        }
    }

    # ①b ComboBox 的状态色只能走主题字典（2026-12-08 事故）：Fluent 12 的 ComboBox 模板在
    #    :pointerover / :pressed / :disabled 里直接给 Border#Background 赋 Background / BorderBrush，
    #    绕过 TemplateBinding —— 控件级 Style 一定被盖掉，且不报错不警告。所以这里两头都查：
    #    反向禁止 App.axaml 再出现控件级状态样式，正向要求两份主题字典都定义那六个键。
    foreach ($comboSelector in @('ComboBox:pointerover', 'ComboBox:disabled', 'ComboBox:pressed')) {
        if ($appText -match ('Selector\s*=\s*"' + [regex]::Escape($comboSelector) + '(:|\s*")')) {
            $issues.Add("App.axaml 出现控件级样式 '$comboSelector' —— Fluent 12 的 ComboBox 模板状态样式会整条盖掉它（静默失效）；状态色请写进主题字典的 ComboBoxBackground* / ComboBoxBorderBrush* 键（issue #86）")
        }
    }
    $comboStateKeys = @(
        'ComboBoxBackgroundPointerOver'
        'ComboBoxBorderBrushPointerOver'
        'ComboBoxBackgroundPressed'
        'ComboBoxBorderBrushPressed'
        'ComboBoxBackgroundDisabled'
        'ComboBoxBorderBrushDisabled'
    )
    foreach ($themeFile in @('ThemeLight.axaml', 'ThemeDark.axaml')) {
        $themePath = Join-Path $RepoRoot "src/MantisZip.UI.Avalonia/Themes/$themeFile"
        if (-not (Test-Path -LiteralPath $themePath)) {
            $issues.Add("读不到 src/MantisZip.UI.Avalonia/Themes/$themeFile")
            continue
        }
        $themeText = [System.IO.File]::ReadAllText($themePath)
        foreach ($key in $comboStateKeys) {
            if ($themeText -notmatch ('x:Key\s*=\s*"' + [regex]::Escape($key) + '"')) {
                $issues.Add("$themeFile 缺主题键 '$key' —— ComboBox 的悬停 / 按下 / 禁用态会退回 Fluent 内置值，与同屏 TextBox 的输入态色对不上（issue #86）")
            }
        }
    }

    # ② 反向：输入控件标签上写死的 Background / BorderBrush 一律违规。
    $uiRoot = Join-Path $RepoRoot $GUARD_UI_DIR
    $scanned = 0
    $offenders = 0
    if (-not (Test-Path -LiteralPath $uiRoot)) {
        $issues.Add("读不到 UI 目录：$GUARD_UI_DIR")
    }
    else {
        $xamlFiles = Get-ChildItem -LiteralPath $uiRoot -Recurse -Filter *.axaml -File |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
        foreach ($file in $xamlFiles) {
            $relative = [System.IO.Path]::GetRelativePath($RepoRoot, $file.FullName).Replace('\', '/')
            if ($INPUTBG_FILE_EXEMPT.Contains($relative)) { continue }
            $text = [System.IO.File]::ReadAllText($file.FullName)
            $scanned++
            foreach ($match in $RE_INPUT_ELEMENT.Matches($text)) {
                $attrs = $match.Groups['attrs'].Value
                $bad = @()
                if ($attrs -match '\bBackground\s*=') { $bad += 'Background' }
                if ($attrs -match '\bBorderBrush\s*=') { $bad += 'BorderBrush' }
                if ($bad.Count -eq 0) { continue }
                $offenders++
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relative`:$line <$($match.Groups['tag'].Value)> 写了本地 $($bad -join ' / ') —— 本地值压过样式，主题改不动输入框且不报错；删掉它由 ThemeInput*Brush 接管（无底无框的内联框改用 Classes='flush'）")
            }
        }
    }

    return New-GuardResult -Id 'inputbg' -Title '输入控件底色归主题（规则 4）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            xamlFiles   = $scanned
            offenders   = $offenders
            exemptFiles = $INPUTBG_FILE_EXEMPT.Count
        })
}

function ConvertFrom-ChineseNumeral {
    param([string]$Text)

    # 只覆盖本仓库会写到的 1–20（守卫条数、CI 步数），足够；更多再说
    $table = [ordered]@{
        '一' = 1; '二' = 2; '三' = 3; '四' = 4; '五' = 5
        '六' = 6; '七' = 7; '八' = 8; '九' = 9; '十' = 10
        '十一' = 11; '十二' = 12; '十三' = 13; '十四' = 14; '十五' = 15
        '十六' = 16; '十七' = 17; '十八' = 18; '十九' = 19; '二十' = 20
    }
    if ($table.Contains($Text)) { return $table[$Text] }
    return $null
}

function Test-GuardAgentsDoc {
    param([string]$RepoRoot, [int]$GuardCount, [int]$CiStepCount)

    # 规则 3：AGENTS.md / docs/MAINTENANCE.md 是门面文档，写完就没人回头看。
    # 三查都是「零误报」的机械项：① 反引号路径必须真实存在 ② 不出现会漂移的行号硬引用
    # ③ 正文里写死的守卫条数必须等于实际注册数（GuardCount 由 Test-Guards 传进来，
    # 所以新增守卫而不改文档会立刻失败）。
    $issues = [System.Collections.Generic.List[string]]::new()
    $scannedFiles = 0
    $scannedPaths = 0

    foreach ($relativeDoc in $AGENTSDOC_FILES) {
        $docPath = Join-Path $RepoRoot $relativeDoc
        if (-not (Test-Path -LiteralPath $docPath)) {
            $issues.Add("读不到文档：$relativeDoc")
            continue
        }
        $scannedFiles++
        $text = [System.IO.File]::ReadAllText($docPath)

        # ① 反引号里的路径 token 必须真实存在
        foreach ($match in $RE_DOC_PATH_TOKEN.Matches($text)) {
            $token = $match.Groups[1].Value
            if ($AGENTSDOC_PATH_ALLOW -contains $token) { continue }
            $scannedPaths++
            $candidates = @()
            $normalized = $token -replace '\\', '/'
            foreach ($root in $AGENTSDOC_PATH_ROOTS) {
                $candidates += ((Join-Path $RepoRoot ($root + $normalized)) -replace '\\', '/')
            }
            $found = $false
            foreach ($candidate in $candidates) {
                if (Test-Path -LiteralPath $candidate) { $found = $true; break }
            }
            if (-not $found) {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relativeDoc`:$line 提到的文件不存在：$token（删掉这一项，或补上该文件）")
            }
        }

        # ② 行号一改就漂：改用「搜函数名 / 搜字符串」定位
        foreach ($match in $RE_DOC_LINE_REF.Matches($text)) {
            $line = Get-LineNumber -Text $text -Index $match.Index
            $issues.Add("$relativeDoc`:$line 写了行号硬引用「$($match.Value)」（行号会漂；改成搜函数名或搜唯一字符串定位）")
        }

        # ③ 写死的守卫条数必须等于实际注册数
        foreach ($match in $RE_DOC_GUARD_COUNT.Matches($text)) {
            $written = ConvertFrom-ChineseNumeral $match.Groups[1].Value
            if ($null -eq $written) { continue }
            if ($written -ne $GuardCount) {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relativeDoc`:$line 写「$($match.Value)」，实际注册 $GuardCount 条守卫（新增/删除守卫时同步改这里）")
            }
        }

        # ④ 写死的 CI 步数必须等于 workflows 里的 run 步数
        foreach ($match in $RE_DOC_CI_STEP_COUNT.Matches($text)) {
            $raw = if ($match.Groups[1].Success) { $match.Groups[1].Value } else { $match.Groups[2].Value }
            $written = if ($raw -match '^\d+$') { [int]$raw } else { ConvertFrom-ChineseNumeral $raw }
            if ($null -eq $written) { continue }
            if ($written -ne $CiStepCount) {
                $line = Get-LineNumber -Text $text -Index $match.Index
                $issues.Add("$relativeDoc`:$line 写「$($match.Value)」，工作流实际有 $CiStepCount 个 run 步骤（增删 CI 步骤时同步改这里）")
            }
        }
    }

    return New-GuardResult -Id 'agentsdoc' -Title '门面文档时效性（规则 3）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            docs       = $scannedFiles
            paths      = $scannedPaths
            guardCount = $GuardCount
            ciSteps    = $CiStepCount
        })
}

function Test-GuardTextIntegrity {
    param([string]$RepoRoot)

    # 规则 26：文本文件里的控制字符与空文件。
    # 事故：PowerShell 双引号 here-string 里反引号是转义符，写 Markdown 时 `alpha 变 BEL、
    # `beta 变退格、`0 变 NUL（git 直接拒绝提交），文字在界面上少一块而构建/测试全绿。
    # 另一类同源事故：`.Replace()` 参数类型错导致赋值失败，WriteAllText 把整份文档写成 0 字节。
    $issues = [System.Collections.Generic.List[string]]::new()
    $scanned = 0
    $scannedBytes = 0

    $roots = @()
    foreach ($entry in $CTRLCHAR_SCAN_FILES) {
        $p = Join-Path $RepoRoot $entry
        if (Test-Path -LiteralPath $p) { $roots += (Get-Item -LiteralPath $p) }
    }

    # 文档目录 + .omo 计划/笔记：这两处是踩坑记录本身，也是这类事故最多的地方
    foreach ($dir in @('docs', '.omo')) {
        $p = Join-Path $RepoRoot $dir
        if (-not (Test-Path -LiteralPath $p)) { continue }
        $roots += @(Get-ChildItem -LiteralPath $p -Recurse -File -Filter '*.md' -ErrorAction SilentlyContinue |
            Where-Object {
                $rel = $_.FullName.Substring($RepoRoot.Length).TrimStart('\', '/')
                $segments = $rel -split '[\\/]'
                -not ($segments | Where-Object { $CTRLCHAR_SCAN_SKIP_DIRS -contains $_ })
            })
    }

    foreach ($file in $roots) {
        $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
        $rel = $file.FullName.Substring($RepoRoot.Length).TrimStart('\', '/') -replace '\\', '/'

        if ($bytes.Length -eq 0) {
            $issues.Add("$rel 是 0 字节 —— 很可能是 WriteAllText 在替换表达式抛错后被调用，整份内容已丢失")
            continue
        }

        $scanned++
        $scannedBytes += $bytes.Length

        # 按行定位，报告能直接跳到出问题的那一行
        $text = [System.Text.Encoding]::UTF8.GetString($bytes)
        if (-not $RE_CONTROL_CHAR.IsMatch($text)) { continue }

        $line = 1
        foreach ($segment in ($text -split "`n")) {
            $hit = $RE_CONTROL_CHAR.Match($segment)
            if ($hit.Success) {
                $codes = ($RE_CONTROL_CHAR.Matches($segment) | ForEach-Object {
                        '0x{0:X2}' -f [int][char]$_.Value
                    }) -join ' '
                $issues.Add(("$rel`:$line 含控制字符 $codes —— PowerShell 双引号串/可扩展 here-string 会把反引号当转义符，写含反引号的文本请用单引号 here-string（@'…'@），改完用字节级复核"))
            }
            $line++
        }
    }

    return New-GuardResult -Id 'textintegrity' -Title '文本文件完整性（规则 26）' -Ok ($issues.Count -eq 0) -Issues $issues -Details ([ordered]@{
            files = $scanned
            bytes = $scannedBytes
        })
}

function Test-Guards {
    param([string]$RepoRoot, [string]$RelativeLocalizationDir)

    $guards = [System.Collections.Generic.List[object]]::new()
    $guards.Add((Test-GuardTextIntegrity -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardKeyBindings -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardI18nBindings -RepoRoot $RepoRoot -RelativeLocalizationDir $RelativeLocalizationDir))
    $guards.Add((Test-GuardFilePicker -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardIcons -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardDialogSeam -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardNumericBinding -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardJsonOptions -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardSettingsWiring -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardFormatIdentity -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardButtonStyle -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardResourceKeys -RepoRoot $RepoRoot))
    $guards.Add((Test-GuardInputBackground -RepoRoot $RepoRoot))

    # CI 的 run 步数（文档里写死「共 N 步」时用它核对）
    $ciStepCount = 0
    $ciPath = Join-Path $RepoRoot '.github/workflows/ci.yml'
    if (Test-Path -LiteralPath $ciPath) {
        $ciText = [System.IO.File]::ReadAllText($ciPath)
        $ciStepCount = [regex]::Matches($ciText, '(?m)^\s+run:').Count
    }

    # 放在最后：GuardCount 传的是「含本项在内」的总数，新增守卫不改文档即失败
    $guards.Add((Test-GuardAgentsDoc -RepoRoot $RepoRoot -GuardCount ($guards.Count + 1) -CiStepCount $ciStepCount))

    $failed = @($guards | Where-Object { -not $_.ok })
    return [ordered]@{
        ok          = ($failed.Count -eq 0)
        guards      = @($guards)
        failedCount = $failed.Count
    }
}

function Format-GuardsResult {
    param($Result)

    $lines = [System.Collections.Generic.List[string]]::new()
    $guards = @($Result.guards)
    $failed = @($guards | Where-Object { -not $_.ok })

    if ($Result.ok) {
        $lines.Add("✅ 规则守卫全部通过（$($guards.Count) 项）")
    }
    else {
        $lines.Add("❌ 规则守卫发现 $($Result.failedCount) 项失败（共 $($guards.Count) 项）")
    }

    foreach ($guard in $guards) {
        $lines.Add('')
        if ($guard.ok) {
            $lines.Add("### ✅ $($guard.title)")
        }
        else {
            $lines.Add("### ❌ $($guard.title)")
            foreach ($issue in $guard.issues) {
                $lines.Add("- $issue")
            }
        }
    }

    return ($lines -join "`n")
}

# ---------------------------------------------------------------------------
# main
# ---------------------------------------------------------------------------

$repoRoot = Resolve-RepoRoot -ExplicitRoot $Root

switch ($Task) {
    'build' {
        $projectPath = $TARGETS[$Target]
        $result = Invoke-VerifyDotnet -RepoRoot $repoRoot -Action 'build' -ProjectPath $projectPath -AdditionalArgs $ExtraArgs -BudgetMs $TimeoutMs -TargetName $Target
        if ($Json) { $result | ConvertTo-Json -Depth 8 } else { Format-BuildResult $result }
        exit ([int](-not $result.ok))
    }
    'test' {
        $projectPath = $TARGETS[$Target]
        $result = Invoke-VerifyDotnet -RepoRoot $repoRoot -Action 'test' -ProjectPath $projectPath -AdditionalArgs $ExtraArgs -BudgetMs $TimeoutMs -TargetName $Target

        # 只有当「dotnet test 失败、没有任何编译诊断、也没有打印过测试汇总行」时才回退：
        # 三者同时成立意味着用例一条都没跑起来（testhost 崩溃 / 宿主进程被受限环境拒绝 /
        # 输出整段为空），而不是源码编译错误（errorCount > 0）或用例真的失败（有汇总行）。
        # xunit v3 的测试程序集自带 MTP 入口，dotnet exec 直跑不经过 VSTest 宿主，
        # 因此能绕开这类环境限制；正常环境与 CI 上 dotnet test 直接通过，不会走到这里。
        if (-not $result.ok -and [int]$result.errorCount -eq 0 -and -not $result.testsReported) {
            # 配置取自 -ExtraArgs（-c Release 等）：程序集只认该配置的 bin 目录，
            # 避免在旧配置的产物上跑出「通过」。
            $configuration = Get-ConfigurationFromArgs -Arguments $ExtraArgs
            $assembly = Get-TestAssemblyPath -RepoRoot $repoRoot -ProjectPath $projectPath -Configuration $configuration
            if (-not $assembly) {
                $build = Invoke-VerifyDotnet -RepoRoot $repoRoot -Action 'build' -ProjectPath $projectPath -AdditionalArgs $ExtraArgs -BudgetMs $TimeoutMs -TargetName $Target
                if ($build.ok) {
                    $assembly = Get-TestAssemblyPath -RepoRoot $repoRoot -ProjectPath $projectPath -Configuration $configuration
                }
            }

            if ($assembly) {
                $fallback = Invoke-VerifyDotnet -RepoRoot $repoRoot -Action 'test' -ProjectPath $projectPath -ArgvOverride @('exec', $assembly) -BudgetMs $TimeoutMs -TargetName $Target
                if ($fallback.ok) {
                    $fallback.runner = 'mtp'
                    $fallback.fallbackFrom = 'vstest'
                    $fallback.primaryExitCode = $result.exitCode
                    $result = $fallback
                }
                else {
                    $result.mtpFallback = [ordered]@{
                        exitCode = $fallback.exitCode
                        tail     = @($fallback.tail)
                    }
                }
            }
        }

        if ($Json) { $result | ConvertTo-Json -Depth 8 } else { Format-BuildResult $result }
        exit ([int](-not $result.ok))
    }
    'i18n' {
        $result = Test-I18n -RepoRoot $repoRoot -RelativeDir $LocalizationDir
        if ($Json) { $result | ConvertTo-Json -Depth 8 } else { Format-I18nResult $result }
        exit ([int](-not $result.ok))
    }
    'version' {
        $result = Test-VersionConsistency -RepoRoot $repoRoot
        if ($Json) { $result | ConvertTo-Json -Depth 8 } else { Format-VersionResult $result }
        exit ([int](-not $result.ok))
    }
    'guards' {
        $result = Test-Guards -RepoRoot $repoRoot -RelativeLocalizationDir $LocalizationDir
        if ($Json) { $result | ConvertTo-Json -Depth 10 } else { Format-GuardsResult $result }
        exit ([int](-not $result.ok))
    }
    'check' {
        $versionResult = Test-VersionConsistency -RepoRoot $repoRoot
        $i18nResult = Test-I18n -RepoRoot $repoRoot -RelativeDir $LocalizationDir
        $guardsResult = Test-Guards -RepoRoot $repoRoot -RelativeLocalizationDir $LocalizationDir
        $ok = ($versionResult.ok -and $i18nResult.ok -and $guardsResult.ok)

        if ($Json) {
            [ordered]@{
                ok     = $ok
                checks = @(
                    [ordered]@{ task = 'version'; result = $versionResult }
                    [ordered]@{ task = 'i18n'; result = $i18nResult }
                    [ordered]@{ task = 'guards'; result = $guardsResult }
                )
            } | ConvertTo-Json -Depth 10
        }
        else {
            Format-VersionResult $versionResult
            ''
            Format-I18nResult $i18nResult
            ''
            Format-GuardsResult $guardsResult
        }

        exit ([int](-not $ok))
    }
}
