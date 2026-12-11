[CmdletBinding()]
param(
    [string]$Version = '',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$Runtime = 'win-x64',

    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$propsPath = Join-Path $root 'Directory.Build.props'

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$props = Get-Content -LiteralPath $propsPath
    $versionNode = $props.SelectSingleNode('/Project/PropertyGroup/Version')
    if ($null -eq $versionNode) {
        throw "No <Version> found in $propsPath."
    }
    $Version = $versionNode.InnerText.Trim()
}

$Version = $Version.Trim() -replace '^v', ''
if ($Version -notmatch '^\d+\.\d+\.\d+([-.+][0-9A-Za-z.\-]+)?$') {
    throw "Version '$Version' is not a valid semantic version. Update Directory.Build.props or pass -Version."
}

$numericVersion = ($Version -split '[-+]')[0]
if ($numericVersion -notmatch '^\d+\.\d+\.\d+$') {
    $numericVersion = '0.0.0'
}

$artifactsDir = Join-Path $root 'artifacts'
$publishRoot = Join-Path $artifactsDir "publish\$Runtime"
$mainDir = Join-Path $publishRoot 'main'
$installerDir = Join-Path $artifactsDir 'installer'

function Invoke-Step {
    param([string]$Name, [scriptblock]$Block)
    Write-Host "==> $Name"
    & $Block
}

function Invoke-External {
    param([string]$FilePath, [string[]]$Arguments)
    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$FilePath exited with code $LASTEXITCODE."
    }
}

function Invoke-Publish {
    param([string]$Name, [string[]]$Arguments)
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Write-Host "==> $Name (attempt $attempt)"
        & dotnet @Arguments
        if ($LASTEXITCODE -eq 0) {
            return
        }
        if ($attempt -lt 3) {
            Write-Host "Publish failed; retrying in 2 seconds (OneDrive/antivirus can briefly lock output files)."
            Start-Sleep -Seconds 2
        }
    }
    throw "dotnet publish failed after 3 attempts."
}

function Find-Iscc {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        return $command.Source
    }

    $candidates = @(
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe')
    )

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }

    return $null
}

foreach ($dir in @($mainDir)) {
    if (Test-Path -LiteralPath $dir) {
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
}

New-Item -ItemType Directory -Force -Path $installerDir | Out-Null

Write-Host "DBI Modbus Poll build version: $Version"

Invoke-Step "Reset .NET build servers" {
    Invoke-External 'dotnet' @('build-server', 'shutdown')
}

if (!$SkipTests) {
    Invoke-Step "Run tests" {
        Invoke-External 'dotnet' @(
            'test',
            (Join-Path $root 'src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj'),
            '--configuration', $Configuration,
            '--nologo')
    }
}

Invoke-Publish "Publish DBI Modbus Poll ($Runtime, self-contained)" @(
    'publish',
    (Join-Path $root 'src/DBI.ModbusPoll.App/DBI.ModbusPoll.App.csproj'),
    '--configuration', $Configuration,
    '--runtime', $Runtime,
    '--self-contained', 'true',
    '--nologo',
    '-m:1',
    '/nr:false',
    '-p:UseSharedCompilation=false',
    "-p:Version=$Version",
    "-p:InformationalVersion=$Version",
    '-p:IncludeSourceRevisionInInformationalVersion=false',
    '-p:SatelliteResourceLanguages=en',
    '-p:DebugType=None',
    '-p:DebugSymbols=false',
    '-o', $mainDir)

if ($SkipInstaller) {
    Write-Host "Publish output: $publishRoot"
    exit 0
}

$iscc = Find-Iscc
if ($null -eq $iscc) {
    throw "Inno Setup compiler (ISCC.exe) was not found. Install Inno Setup 6/7 or run with -SkipInstaller to publish files only."
}

Invoke-Step "Build Inno Setup installer" {
    Invoke-External $iscc @(
        "/DAppVersion=$Version",
        "/DAppVersionNumeric=$numericVersion",
        "/DPublishRoot=$publishRoot",
        "/DOutputDir=$installerDir",
        (Join-Path $root 'installer/DBI.ModbusPoll.iss'))
}

$setupPath = Join-Path $installerDir "DBI-ModbusPoll-Setup-$Version.exe"
if (!(Test-Path -LiteralPath $setupPath)) {
    throw "Installer was not created at $setupPath."
}

$setup = Get-Item -LiteralPath $setupPath
Write-Host ""
Write-Host "Installer: $($setup.FullName)"
Write-Host "Size     : $([Math]::Round($setup.Length / 1MB, 1)) MB"
Write-Host "Version  : $Version"
