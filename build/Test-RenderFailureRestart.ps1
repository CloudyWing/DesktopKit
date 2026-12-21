#Requires -Version 7.0
<#
.SYNOPSIS
以實機重現繪圖執行緒失效後的換手：凍結範例的 UI 執行緒或讓範例擲出繪圖失效例外，確認舊程序結束且恰好有一個後繼程序。

.DESCRIPTION
啟動 DesktopKit 範例，依 -Mode 重現失效：
- Freeze：等待 -WarmupSeconds 後，以 SuspendThread 凍結 UI 執行緒，驗證卡死偵測路徑，後繼程序命令列須含 --desktopkit-restart-trigger=unresponsive。
- Exception：以 --simulate-render-failure 啟動，範例在啟動完成 20 秒後擲出 HResult 0x88980406 的 COMException，驗證例外路徑，後繼程序命令列須含 --desktopkit-restart-trigger=exception。
指定 -Minimize 時在失效前先最小化主視窗，後繼程序命令列須含 --start-minimized；未指定時不得含。
以環境變數 DESKTOPKIT_USER_DATA_DIRECTORY 把範例的使用者資料導向 <WorkDirectory>\data，使重啟紀錄與設定不影響其他執行個體。
舊程序已結束且同路徑的後繼程序恰好一個時，再等 10 秒確認仍恰好一個，才判定通過。
輸出 OK: 並以結束碼 0 結束；判定不成立輸出 FAIL: 並以結束碼 1 結束；逾時輸出 HANG: 並以結束碼 1 結束；已有同名程序在執行時輸出 SETUP: 並以結束碼 2 結束。
結束時只結束與 -ExePath 同路徑的程序，不刪除 WorkDirectory。

.PARAMETER ExePath
範例的執行檔路徑，通常是 CloudyWing.DesktopKit.Sample.exe。

.PARAMETER Mode
失效的重現方式，Freeze 或 Exception，預設為 Freeze。

.PARAMETER Minimize
在失效前先最小化主視窗，驗證後繼程序以最小化啟動。

.PARAMETER TimeoutSeconds
等待換手完成的秒數上限，預設為 180。

.PARAMETER WarmupSeconds
Freeze 模式在找到主視窗後等待的秒數，預設為 15。

.PARAMETER WorkDirectory
存放使用者資料的工作目錄，預設為系統暫存目錄下的 DesktopKitRenderFailure-<時間戳>。

.EXAMPLE
pwsh build/Test-RenderFailureRestart.ps1 -ExePath samples/DesktopKit.Sample/bin/Release/net10.0-windows10.0.17763.0/CloudyWing.DesktopKit.Sample.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Leaf })]
    [string]$ExePath,

    [ValidateSet('Freeze', 'Exception')]
    [string]$Mode = 'Freeze',

    [switch]$Minimize,

    [ValidateRange(30, 3600)]
    [int]$TimeoutSeconds = 180,

    [ValidateRange(0, 600)]
    [int]$WarmupSeconds = 15,

    [string]$WorkDirectory = (Join-Path ([System.IO.Path]::GetTempPath()) ('DesktopKitRenderFailure-' + (Get-Date -Format 'yyyyMMddHHmmss')))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -Namespace DesktopKitNative -Name Threads -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(System.IntPtr hWnd, out uint processId);

[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool ShowWindow(System.IntPtr hWnd, int nCmdShow);

[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
public static extern System.IntPtr OpenThread(uint desiredAccess, bool inheritHandle, uint threadId);

[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
public static extern uint SuspendThread(System.IntPtr thread);

[System.Runtime.InteropServices.DllImport("kernel32.dll")]
public static extern bool CloseHandle(System.IntPtr handle);
'@

$SwMinimize = 6
$ThreadSuspendResume = 0x0002
$FreezeLimitSeconds = 120
$ConfirmSeconds = 10
$PollSeconds = 2

function Get-SamePathProcess {
    param([string]$Path)

    $name = [System.IO.Path]::GetFileName($Path)
    @(Get-CimInstance -ClassName Win32_Process -Filter "Name = '$name'" |
            Where-Object { $_.ExecutablePath -and ([string]::Equals($_.ExecutablePath, $Path, [System.StringComparison]::OrdinalIgnoreCase)) })
}

function Get-MainWindowHandle {
    param([int]$ProcessId, [int]$WaitSeconds)

    $deadline = [DateTime]::UtcNow.AddSeconds($WaitSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        $process = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
        if ($null -eq $process) {
            throw "範例程序 $ProcessId 在建立主視窗之前已結束。"
        }

        $process.Refresh()
        if ($process.MainWindowHandle -ne [System.IntPtr]::Zero) {
            return $process.MainWindowHandle
        }

        Start-Sleep -Seconds 1
    }

    throw "$WaitSeconds 秒內沒有找到範例的主視窗。"
}

function Suspend-UiThread {
    param([System.IntPtr]$WindowHandle)

    $processId = [uint32]0
    $threadId = [DesktopKitNative.Threads]::GetWindowThreadProcessId($WindowHandle, [ref]$processId)
    if ($threadId -eq 0) {
        throw '無法取得主視窗的 UI 執行緒識別碼。'
    }

    $handle = [DesktopKitNative.Threads]::OpenThread($ThreadSuspendResume, $false, $threadId)
    if ($handle -eq [System.IntPtr]::Zero) {
        throw "OpenThread 失敗，錯誤碼 $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error())。"
    }

    try {
        $previous = [DesktopKitNative.Threads]::SuspendThread($handle)
        if ($previous -eq [uint32]::MaxValue) {
            throw "SuspendThread 失敗，錯誤碼 $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error())。"
        }
    } finally {
        [void][DesktopKitNative.Threads]::CloseHandle($handle)
    }
}

$resolvedExe = (Resolve-Path -LiteralPath $ExePath).ProviderPath
$existing = @(Get-SamePathProcess -Path $resolvedExe)
$sameName = @(Get-Process -Name ([System.IO.Path]::GetFileNameWithoutExtension($resolvedExe)) -ErrorAction SilentlyContinue)
if ($existing.Count -gt 0 -or $sameName.Count -gt 0) {
    Write-Host "SETUP: 已有同名程序在執行，請先關閉：$([string]::Join(', ', ($sameName | ForEach-Object { $_.Id })))"
    exit 2
}

$dataDirectory = Join-Path $WorkDirectory 'data'
New-Item -ItemType Directory -Path $dataDirectory -Force | Out-Null
Write-Host "工作目錄：$WorkDirectory"

$expectedTrigger = if ($Mode -eq 'Freeze') { 'unresponsive' } else { 'exception' }

try {
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($resolvedExe)
    $startInfo.UseShellExecute = $false
    $startInfo.WorkingDirectory = Split-Path -Parent $resolvedExe
    $startInfo.Environment['DESKTOPKIT_USER_DATA_DIRECTORY'] = $dataDirectory
    if ($Mode -eq 'Exception') {
        $startInfo.ArgumentList.Add('--simulate-render-failure')
    }

    $started = [System.Diagnostics.Process]::Start($startInfo)
    $originalId = $started.Id
    $startedAt = [DateTime]::UtcNow
    Write-Host "已啟動範例，程序 $originalId，模式 $Mode$(if ($Minimize) { '，最小化' })。"

    $window = Get-MainWindowHandle -ProcessId $originalId -WaitSeconds 60
    $failureAt = $null

    if ($Mode -eq 'Freeze') {
        Write-Host "已找到主視窗，等待 $WarmupSeconds 秒後凍結 UI 執行緒。"
        Start-Sleep -Seconds $WarmupSeconds
        if ($Minimize) {
            [void][DesktopKitNative.Threads]::ShowWindow($window, $SwMinimize)

            # 讓視窗狀態變更先被 UI 執行緒處理，凍結之前追蹤器才讀得到最小化。
            Start-Sleep -Seconds 2
        }

        Suspend-UiThread -WindowHandle $window
        $failureAt = [DateTime]::UtcNow
        Write-Host '已凍結 UI 執行緒。'
    } else {
        if ($Minimize) {
            [void][DesktopKitNative.Threads]::ShowWindow($window, $SwMinimize)
            Write-Host '已最小化主視窗，等待範例擲出繪圖失效例外。'
        } else {
            Write-Host '等待範例擲出繪圖失效例外。'
        }

        $failureAt = $startedAt
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $successor = $null
    $confirmedAt = $null
    while ([DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Seconds $PollSeconds
        $oldAlive = $null -ne (Get-Process -Id $originalId -ErrorAction SilentlyContinue)
        $successors = @(Get-SamePathProcess -Path $resolvedExe | Where-Object { $_.ProcessId -ne $originalId })
        if ($oldAlive -or $successors.Count -ne 1) {
            $confirmedAt = $null
            continue
        }

        if ($null -eq $confirmedAt) {
            $confirmedAt = [DateTime]::UtcNow
            $successor = $successors[0]
            Write-Host "舊程序已結束，後繼程序 $($successor.ProcessId)，確認 $ConfirmSeconds 秒內仍只有一個。"
        }

        if (([DateTime]::UtcNow - $confirmedAt).TotalSeconds -ge $ConfirmSeconds) {
            break
        }
    }

    if ($null -eq $confirmedAt -or ([DateTime]::UtcNow - $confirmedAt).TotalSeconds -lt $ConfirmSeconds) {
        $current = @(Get-SamePathProcess -Path $resolvedExe | ForEach-Object { $_.ProcessId })
        Write-Host "HANG: 在 $TimeoutSeconds 秒內沒有看到舊程序結束且恰好一個後繼程序，目前同路徑程序：$([string]::Join(', ', $current))。"
        exit 1
    }

    $elapsed = [int]($confirmedAt - $failureAt).TotalSeconds
    $commandLine = [string]$successor.CommandLine
    Write-Host "後繼程序命令列：$commandLine"

    $problems = [System.Collections.Generic.List[string]]::new()
    if (-not $commandLine.Contains("--desktopkit-restart-trigger=$expectedTrigger", [System.StringComparison]::Ordinal)) {
        $problems.Add("後繼程序命令列沒有 --desktopkit-restart-trigger=$expectedTrigger。")
    }

    if (-not $commandLine.Contains("--desktopkit-restart-after=$originalId", [System.StringComparison]::Ordinal)) {
        $problems.Add("後繼程序命令列沒有 --desktopkit-restart-after=$originalId。")
    }

    $hasStartMinimized = $commandLine.Contains('--start-minimized', [System.StringComparison]::Ordinal)
    if ($Minimize -and -not $hasStartMinimized) {
        $problems.Add('指定 -Minimize 時，後繼程序命令列應含 --start-minimized。')
    }

    if (-not $Minimize -and $hasStartMinimized) {
        $problems.Add('未指定 -Minimize 時，後繼程序命令列不得含 --start-minimized。')
    }

    if ($Mode -eq 'Freeze' -and ($confirmedAt - $failureAt).TotalSeconds -ge $FreezeLimitSeconds) {
        $problems.Add("凍結後經過 $elapsed 秒才換手，超過 $FreezeLimitSeconds 秒。")
    }

    if ($problems.Count -gt 0) {
        foreach ($problem in $problems) {
            Write-Host "FAIL: $problem"
        }

        exit 1
    }

    $elapsedLabel = if ($Mode -eq 'Freeze') { '凍結後' } else { '程序啟動後' }
    Write-Host "OK: $elapsedLabel $elapsed 秒首次確認換手完成（之後另確認 $ConfirmSeconds 秒內仍只有一個後繼程序），舊程序 $originalId 已結束，後繼程序 $($successor.ProcessId) 命令列符合預期。"
    exit 0
} catch {
    Write-Host "FAIL: $($_.Exception.Message)"
    exit 1
} finally {
    foreach ($process in (Get-SamePathProcess -Path $resolvedExe)) {
        Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
    }

    Write-Host "工作目錄保留：$WorkDirectory"
}
