#Requires -Version 7.0
<#
.SYNOPSIS
檢查 DesktopKit 的 nupkg 相依清單是否符合套件邊界。

.DESCRIPTION
讀取目錄內的十一個 nupkg，解析 nuspec 的 dependency 與 frameworkReference：
- CloudyWing.DesktopKit.Core 只能相依兩個 Microsoft.Extensions 抽象套件與 Microsoft.Extensions.Localization.Abstractions，且不得有 frameworkReference。
- CloudyWing.DesktopKit.Store 只能相依 CloudyWing.DesktopKit.Core 與兩個 Microsoft.Extensions 抽象套件，不得有 frameworkReference。
- CloudyWing.DesktopKit.Security 只能相依 System.Security.Cryptography.ProtectedData，且不得有 frameworkReference。
- CloudyWing.DesktopKit.Updates 只能相依 Velopack、兩個 Microsoft.Extensions 抽象套件與 CloudyWing.DesktopKit.Core，且不得有 frameworkReference。
- CloudyWing.DesktopKit.MudBlazor 只能相依 MudBlazor 套件、Microsoft.Extensions.Validation 與 CloudyWing.DesktopKit.Core，不得相依 Velopack、CloudyWing.DesktopKit.Updates 或 CloudyWing.DesktopKit.Security。
- CloudyWing.DesktopKit.Updates.MudBlazor 只能相依 CloudyWing.DesktopKit.MudBlazor 與 CloudyWing.DesktopKit.Updates，不得直接相依 Velopack 或 MudBlazor 套件。
- CloudyWing.DesktopKit.Wpf 只能相依 CloudyWing.DesktopKit.Core、CloudyWing.DesktopKit.Store、Microsoft.AspNetCore.Components.WebView.Wpf、Microsoft.Web.WebView2、Microsoft.Extensions.Validation 與兩個 Microsoft.Extensions 抽象套件，不得相依 MudBlazor、Velopack、CloudyWing.DesktopKit.Security 或 CloudyWing.DesktopKit.Updates。
- CloudyWing.DesktopKit.Hosting 只能相依 CloudyWing.DesktopKit.MudBlazor、CloudyWing.DesktopKit.Updates、CloudyWing.DesktopKit.Wpf 與 Microsoft.Extensions.Hosting。
- CloudyWing.DesktopKit.Testing.Components 只能相依 bunit、MudBlazor 與 Microsoft.Extensions.Validation，不得相依任何測試框架。
- CloudyWing.DesktopKit.Testing.Desktop 只能相依 CloudyWing.DesktopKit.Core 與 FlaUI.UIA3，不得相依任何測試框架、Hosting、Wpf 或 MudBlazor。
- CloudyWing.DesktopKit.Templates 不得有任何相依與 frameworkReference。
Razor 套件允許 Microsoft.AspNetCore.App 的 frameworkReference，Wpf 套件允許 Microsoft.WindowsDesktop.App 的 frameworkReference，Hosting 套件允許 Microsoft.WindowsDesktop.App.WPF 的 frameworkReference。
另外檢查附屬組件：Core、Updates、MudBlazor、Updates.MudBlazor 與 Wpf 的 nupkg 必須含 zh-Hant 文化的附屬組件（lib/<TFM>/zh-Hant/<套件識別碼>.resources.dll）。違反任一規則時以結束碼 1 結束。

.PARAMETER PackageDirectory
存放 nupkg 的目錄。

.EXAMPLE
pwsh build/Test-PackageDependencies.ps1 -PackageDirectory ./artifacts
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Container })]
    [string]$PackageDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem

$rules = @(
    @{
        Id                 = 'CloudyWing.DesktopKit.Core'
        Dependencies       = @('Microsoft.Extensions.DependencyInjection.Abstractions', 'Microsoft.Extensions.Localization.Abstractions', 'Microsoft.Extensions.Logging.Abstractions')
        FrameworkReference = @()
        SatelliteCultures  = @('zh-Hant')
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Store'
        Dependencies       = @('CloudyWing.DesktopKit.Core', 'Microsoft.Extensions.DependencyInjection.Abstractions', 'Microsoft.Extensions.Logging.Abstractions')
        FrameworkReference = @()
        SatelliteCultures  = @()
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Security'
        Dependencies       = @('System.Security.Cryptography.ProtectedData')
        FrameworkReference = @()
        SatelliteCultures  = @()
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Updates'
        Dependencies       = @('CloudyWing.DesktopKit.Core', 'Microsoft.Extensions.DependencyInjection.Abstractions', 'Microsoft.Extensions.Logging.Abstractions', 'Velopack')
        FrameworkReference = @()
        SatelliteCultures  = @('zh-Hant')
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.MudBlazor'
        Dependencies       = @('CloudyWing.DesktopKit.Core', 'Microsoft.Extensions.Validation', 'MudBlazor')
        FrameworkReference = @('Microsoft.AspNetCore.App')
        SatelliteCultures  = @('zh-Hant')
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Updates.MudBlazor'
        Dependencies       = @('CloudyWing.DesktopKit.MudBlazor', 'CloudyWing.DesktopKit.Updates')
        FrameworkReference = @('Microsoft.AspNetCore.App')
        SatelliteCultures  = @('zh-Hant')
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Wpf'
        Dependencies       = @('CloudyWing.DesktopKit.Core', 'CloudyWing.DesktopKit.Store', 'Microsoft.AspNetCore.Components.WebView.Wpf', 'Microsoft.Extensions.DependencyInjection.Abstractions', 'Microsoft.Extensions.Logging.Abstractions', 'Microsoft.Extensions.Validation', 'Microsoft.Web.WebView2')
        FrameworkReference = @('Microsoft.WindowsDesktop.App')
        SatelliteCultures  = @('zh-Hant')
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Hosting'
        Dependencies       = @('CloudyWing.DesktopKit.MudBlazor', 'CloudyWing.DesktopKit.Updates', 'CloudyWing.DesktopKit.Wpf', 'Microsoft.Extensions.Hosting')
        FrameworkReference = @('Microsoft.WindowsDesktop.App.WPF')
        SatelliteCultures  = @()
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Testing.Components'
        Dependencies       = @('bunit', 'Microsoft.Extensions.Validation', 'MudBlazor')
        FrameworkReference = @()
        SatelliteCultures  = @()
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Testing.Desktop'
        Dependencies       = @('CloudyWing.DesktopKit.Core', 'FlaUI.UIA3')
        FrameworkReference = @()
        SatelliteCultures  = @()
    },
    @{
        Id                 = 'CloudyWing.DesktopKit.Templates'
        Dependencies       = @()
        FrameworkReference = @()
        SatelliteCultures  = @()
    }
)

function Get-NuspecXml {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$PackagePath
    )

    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $entry = $archive.Entries | Where-Object { $_.FullName -notmatch '/' -and $_.Name -like '*.nuspec' } | Select-Object -First 1
        if ($null -eq $entry) {
            throw "找不到 nuspec：$PackagePath"
        }

        $reader = [System.IO.StreamReader]::new($entry.Open())
        try {
            $document = [System.Xml.XmlDocument]::new()
            $document.LoadXml($reader.ReadToEnd())
            return $document
        }
        finally {
            $reader.Dispose()
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Get-PackageEntryName {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$PackagePath
    )

    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        return @($archive.Entries | ForEach-Object { $_.FullName })
    }
    finally {
        $archive.Dispose()
    }
}

function Find-MissingSatellite {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [hashtable]$Rule,

        [Parameter(Mandatory)]
        [AllowEmptyCollection()]
        [string[]]$EntryName
    )

    foreach ($culture in $Rule.SatelliteCultures) {
        $expected = '^lib/[^/]+/' + [regex]::Escape($culture) + '/' + [regex]::Escape($Rule.Id) + '\.resources\.dll$'
        if (-not ($EntryName | Where-Object { $_ -match $expected })) {
            "缺少附屬組件：$($Rule.Id) $culture"
        }
    }
}

function Find-RuleViolation {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [hashtable]$Rule,

        [Parameter(Mandatory)]
        [xml]$Nuspec
    )

    $actualDependencies = @($Nuspec.SelectNodes("//*[local-name()='dependency']") | ForEach-Object { $_.GetAttribute('id') } | Sort-Object -Unique)
    $actualFrameworks = @($Nuspec.SelectNodes("//*[local-name()='frameworkReference']") | ForEach-Object { $_.GetAttribute('name') } | Sort-Object -Unique)

    foreach ($dependency in $actualDependencies) {
        if ($Rule.Dependencies -notcontains $dependency) {
            "不允許的相依：$dependency"
        }
    }

    foreach ($dependency in $Rule.Dependencies) {
        if ($actualDependencies -notcontains $dependency) {
            "缺少必要的相依：$dependency"
        }
    }

    foreach ($framework in $actualFrameworks) {
        if ($Rule.FrameworkReference -notcontains $framework) {
            "不允許的 frameworkReference：$framework"
        }
    }
}

$violations = [System.Collections.Generic.List[string]]::new()

foreach ($rule in $rules) {
    $package = Get-ChildItem -LiteralPath $PackageDirectory -Filter "$($rule.Id).*.nupkg" |
        Where-Object { $_.Name -match ('^' + [regex]::Escape($rule.Id) + '\.\d') } |
        Select-Object -First 1

    if ($null -eq $package) {
        $violations.Add("$($rule.Id)：在 $PackageDirectory 找不到 nupkg")
        continue
    }

    $found = @(Find-RuleViolation -Rule $rule -Nuspec (Get-NuspecXml -PackagePath $package.FullName))
    foreach ($message in $found) {
        $violations.Add("$($rule.Id)：$message")
    }

    $missingSatellites = @(Find-MissingSatellite -Rule $rule -EntryName (Get-PackageEntryName -PackagePath $package.FullName))
    foreach ($message in $missingSatellites) {
        $violations.Add($message)
    }

    if ($found.Count -eq 0 -and $missingSatellites.Count -eq 0) {
        Write-Host "OK  $($package.Name)"
    }
}

if ($violations.Count -gt 0) {
    foreach ($violation in $violations) {
        Write-Host "FAIL $violation"
    }

    exit 1
}

Write-Host '所有套件的相依清單與附屬組件符合規範。'
exit 0
