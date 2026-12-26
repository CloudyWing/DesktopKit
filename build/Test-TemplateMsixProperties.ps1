#Requires -Version 7.0
<#
.SYNOPSIS
檢查由專案範本產生的 App，修改專案檔的 MSIX 身分屬性後會生效。

.DESCRIPTION
以隔離的範本目錄安裝 repo 內的範本，產生「未指定 MSIX 參數」與「指定 MSIX 參數」兩個專案，逐一檢查：
- 產出的 Packaging/Msix.targets 與範本來源的位元組相同。
- 專案檔的 MsixIdentityName、MsixPublisher 與 MsixPublisherDisplayName 在原值、改值與清空三種狀態下，
  dotnet msbuild -getProperty 取得的值符合預期。清空時為依組件名稱推得的預設值。
任一項不符時以結束碼 1 結束。腳本不還原套件，暫存目錄在結束時刪除。

.EXAMPLE
pwsh build/Test-TemplateMsixProperties.ps1
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$templateDirectory = Join-Path $PSScriptRoot '..' 'templates' 'DesktopKit.Templates' 'content' 'DesktopKitApp'
$sourceTargets = Join-Path $templateDirectory 'Packaging' 'Msix.targets'
$propertyNames = @('MsixIdentityName', 'MsixPublisher', 'MsixPublisherDisplayName')
$workingRoot = Join-Path ([System.IO.Path]::GetTempPath()) "DesktopKit.TemplateCheck.$([System.Guid]::NewGuid().ToString('N'))"
$hive = Join-Path $workingRoot 'hive'
$failures = [System.Collections.Generic.List[string]]::new()

function Invoke-Dotnet {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string[]]$ArgumentList
    )

    $output = & dotnet @ArgumentList 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($ArgumentList -join ' ') 失敗，結束碼 $LASTEXITCODE。`n$output"
    }

    return $output
}

function Get-MsixProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$ProjectPath
    )

    $output = Invoke-Dotnet -ArgumentList @('msbuild', $ProjectPath, "-getProperty:$($propertyNames -join ',')")
    return ($output | ConvertFrom-Json).Properties
}

function Set-ProjectProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$ProjectPath,

        [Parameter(Mandatory)]
        [hashtable]$Value
    )

    $text = Get-Content -LiteralPath $ProjectPath -Raw
    foreach ($name in $Value.Keys) {
        $pattern = "<$name>[^<]*</$name>|<$name\s*/>"
        if ($text -notmatch $pattern) {
            throw "專案檔沒有 $name 元素：$ProjectPath"
        }

        $text = [regex]::Replace($text, $pattern, "<$name>$($Value[$name])</$name>")
    }

    Set-Content -LiteralPath $ProjectPath -Value $text -Encoding utf8NoBOM -NoNewline
}

function Test-ExpectedProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$ProjectPath,

        [Parameter(Mandatory)]
        [hashtable]$Expected,

        [Parameter(Mandatory)]
        [string]$State
    )

    $actual = Get-MsixProperty -ProjectPath $ProjectPath
    foreach ($name in $propertyNames) {
        if ($actual.$name -cne $Expected[$name]) {
            $failures.Add("$State：$name 應為 '$($Expected[$name])'，實際為 '$($actual.$name)'。")
        }
        else {
            Write-Host "OK  $State $name = $($actual.$name)"
        }
    }
}

try {
    $null = New-Item -ItemType Directory -Path $workingRoot
    # 暫存目錄位於 repo 內時，避免產生的專案匯入上層的 Directory.Build 檔案。
    Set-Content -LiteralPath (Join-Path $workingRoot 'Directory.Build.props') -Value '<Project />'
    Set-Content -LiteralPath (Join-Path $workingRoot 'Directory.Build.targets') -Value '<Project />'

    $null = Invoke-Dotnet -ArgumentList @('new', 'install', (Resolve-Path -LiteralPath $templateDirectory).Path, '--debug:custom-hive', $hive)

    $projectName = 'MsixCheck'
    $defaults = @{
        MsixIdentityName         = $projectName
        MsixPublisher            = "CN=$projectName"
        MsixPublisherDisplayName = $projectName
    }
    $cases = @(
        @{ Name = '未指定參數'; Directory = 'plain'; Arguments = @(); Original = $defaults },
        @{
            Name      = '指定參數'
            Directory = 'given'
            Arguments = @('--MsixIdentityName', 'Contoso.App', '--MsixPublisher', 'CN=Contoso', '--MsixPublisherDisplayName', 'Contoso')
            Original  = @{ MsixIdentityName = 'Contoso.App'; MsixPublisher = 'CN=Contoso'; MsixPublisherDisplayName = 'Contoso' }
        }
    )
    $changed = @{ MsixIdentityName = 'Fabrikam.Changed'; MsixPublisher = 'CN=Fabrikam'; MsixPublisherDisplayName = 'Fabrikam' }
    $cleared = @{ MsixIdentityName = ''; MsixPublisher = ''; MsixPublisherDisplayName = '' }

    foreach ($case in $cases) {
        $output = Join-Path $workingRoot $case.Directory
        $null = Invoke-Dotnet -ArgumentList (@('new', 'desktopkit-wpf', '-n', $projectName, '-o', $output, '--debug:custom-hive', $hive) + $case.Arguments)

        $targets = Join-Path $output 'Packaging' 'Msix.targets'
        if ((Get-FileHash -LiteralPath $targets).Hash -ne (Get-FileHash -LiteralPath $sourceTargets).Hash) {
            $failures.Add("$($case.Name)：產出的 Msix.targets 與範本來源不同。")
        }

        $project = Join-Path $output "$projectName.csproj"
        Test-ExpectedProperty -ProjectPath $project -Expected $case.Original -State "$($case.Name)、原值"
        Set-ProjectProperty -ProjectPath $project -Value $changed
        Test-ExpectedProperty -ProjectPath $project -Expected $changed -State "$($case.Name)、改值"
        Set-ProjectProperty -ProjectPath $project -Value $cleared
        Test-ExpectedProperty -ProjectPath $project -Expected $defaults -State "$($case.Name)、清空"
    }
}
finally {
    if (Test-Path -LiteralPath $workingRoot) {
        Remove-Item -LiteralPath $workingRoot -Recurse -Force
    }
}

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Host "FAIL $failure"
    }

    exit 1
}

Write-Host '範本產生的 MSIX 身分屬性符合預期。'
exit 0
