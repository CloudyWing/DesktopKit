#Requires -Version 7.0
<#
.SYNOPSIS
發佈 DesktopKit 範例，產生 Velopack 安裝程式或 MSIX 套件。

.DESCRIPTION
-Kind Velopack：先以 dotnet publish 產生自含的發佈輸出，再以 PATH 上的 vpk 執行 vpk pack。
vpk 的版本與專案參考的 Velopack 版本不同時輸出警告，不中止。vpk 是全域工具，此腳本不安裝它。
-Kind Msix：以 dotnet publish 加上 GenerateMsix=true 產生 MSIX，輸出位置為專案的 bin 目錄下 win-x64\msix。
未指定憑證時 MSIX 不簽章，無法直接安裝。

.PARAMETER Kind
發佈類型，Velopack 或 Msix。

.PARAMETER Version
套件版本，必須是最多四段的數字（例如 1.2.3），不接受預發行尾碼。

.PARAMETER OutputDirectory
Velopack 的 vpk pack 輸出目錄。預設為專案的 bin\velopack-releases。

.PARAMETER CertificatePath
簽署 MSIX 用的 pfx 路徑；未指定時不簽章。

.PARAMETER CertificatePassword
pfx 的密碼；未指定憑證時忽略。密碼以環境變數 MsixCertificatePassword 傳給 dotnet publish，不放在命令列，也不寫入輸出；
不可含雙引號，也不可以反斜線結尾。

.EXAMPLE
pwsh samples/DesktopKit.Sample/Packaging/Publish-Sample.ps1 -Kind Msix -Version 1.0.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Velopack', 'Msix')]
    [string]$Kind,

    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+(\.[0-9]+){0,3}$')]
    [string]$Version,

    [string]$OutputDirectory,

    [string]$CertificatePath,

    [string]$CertificatePassword
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$projectDirectory = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectDirectory 'DesktopKit.Sample.csproj'
$assemblyName = 'CloudyWing.DesktopKit.Sample'
$publishArguments = @(
    'publish', $projectFile,
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained',
    "-p:Version=$Version"
)

if ($Kind -eq 'Msix') {
    $publishArguments += '-p:GenerateMsix=true'
    if ($CertificatePath) {
        $publishArguments += "-p:MsixCertificatePath=$CertificatePath"
    }

    # MSBuild 把環境變數讀成屬性。密碼放在環境變數而不是 -p: 引數，命令列與處理序清單看不到它；只在這個處理序與子處理序有效。
    $previousPassword = $env:MsixCertificatePassword
    try {
        if ($CertificatePath -and $CertificatePassword) {
            $env:MsixCertificatePassword = $CertificatePassword
        }

        & dotnet @publishArguments
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish 失敗，結束碼 $LASTEXITCODE。"
        }
    } finally {
        $env:MsixCertificatePassword = $previousPassword
    }

    $msix = Get-ChildItem -LiteralPath (Join-Path $projectDirectory 'bin') -Recurse -Filter "${assemblyName}_*_x64.msix" |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -eq $msix) {
        throw '找不到產生的 MSIX 套件。'
    }

    Write-Host "MSIX：$($msix.FullName)"
    exit 0
}

$vpk = Get-Command vpk -ErrorAction SilentlyContinue
if ($null -eq $vpk) {
    throw '找不到 vpk。請先安裝 Velopack 的命令列工具（dotnet tool install -g vpk），此腳本不代為安裝。'
}

$projectText = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\..\..\src\DesktopKit.Updates\DesktopKit.Updates.csproj') -Raw
$expected = [regex]::Match($projectText, 'PackageReference Include="Velopack" Version="([^"]+)"').Groups[1].Value
# vpk 沒有 --version 選項，版本取自說明文字的「Velopack CLI <版本>」。
$installed = [regex]::Match((& vpk -h 2>&1 | Out-String), 'Velopack CLI ([^\s,]+)').Groups[1].Value
if (-not $installed) {
    Write-Warning '無法從 vpk -h 取得 vpk 的版本，略過版本比對。'
}
elseif ($expected -and $installed -ne $expected) {
    Write-Warning "vpk 的版本是 $installed，專案參考的 Velopack 是 $expected。版本不同可能造成更新套件不相容。"
}

& dotnet @publishArguments
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失敗，結束碼 $LASTEXITCODE。"
}

$publishDirectory = Join-Path $projectDirectory 'bin\Release\net10.0-windows10.0.17763.0\win-x64\publish'
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $projectDirectory 'bin\velopack-releases'
}

# VelopackApp 由 DesktopKit.Hosting 在 DesktopApp.Attach 內呼叫，不在入口組件，vpk 的靜態檢查找不到呼叫，因此略過該檢查。
& vpk pack --packId $assemblyName --packVersion $Version --packDir $publishDirectory --mainExe "$assemblyName.exe" --outputDir $OutputDirectory --runtime win-x64 --skipVeloAppCheck
if ($LASTEXITCODE -ne 0) {
    throw "vpk pack 失敗，結束碼 $LASTEXITCODE。"
}

Write-Host "Velopack 輸出：$OutputDirectory"
exit 0
