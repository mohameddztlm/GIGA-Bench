# GIGA Bench build script
# 1) Makes sure the .NET 10 SDK is installed (installs it automatically if missing)
# 2) Builds GIGA_Bench.exe as one file that runs without installing anything
# 3) Starts the tool

$ErrorActionPreference = 'Stop'
$appRoot  = Split-Path -Parent $PSScriptRoot
$project  = Join-Path $appRoot 'GigaBench\GigaBench.csproj'
$distDir  = Join-Path $appRoot 'dist'
$localDotnetDir = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'

function Write-Step($text) { Write-Host ""; Write-Host "==> $text" -ForegroundColor Cyan }

function Find-Dotnet {
    $candidates = @()
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    $candidates += (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe')
    $candidates += (Join-Path $localDotnetDir 'dotnet.exe')
    foreach ($c in $candidates | Select-Object -Unique) {
        if ($c -and (Test-Path $c)) {
            $sdks = & $c --list-sdks 2>$null
            if ($sdks | Where-Object { $_ -match '^(1[0-9]|[2-9][0-9])\.' }) { return $c }
        }
    }
    return $null
}

Write-Step 'Checking for .NET SDK 10 or newer...'
$dotnet = Find-Dotnet

if (-not $dotnet) {
    Write-Host '.NET 10 SDK not found. Installing it now (one time only)...' -ForegroundColor Yellow
    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if ($winget) {
        try {
            & winget install --id Microsoft.DotNet.SDK.10 -e --silent --accept-source-agreements --accept-package-agreements
        } catch { Write-Host 'winget failed, trying the official Microsoft script...' -ForegroundColor Yellow }
        $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
        $dotnet = Find-Dotnet
    }
    if (-not $dotnet) {
        $installer = Join-Path $env:TEMP 'dotnet-install.ps1'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer -UseBasicParsing
        & $installer -Channel 10.0 -InstallDir $localDotnetDir
        $dotnet = Find-Dotnet
    }
    if (-not $dotnet) {
        Write-Host 'Could not install .NET 10 SDK. Install it from https://dotnet.microsoft.com/download/dotnet/10.0 and run build.bat again.' -ForegroundColor Red
        exit 1
    }
}
Write-Host "Using: $dotnet" -ForegroundColor Green

Write-Step 'Building GIGA_Bench.exe (first build downloads a few files, please wait)...'
if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
& $dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -o $distDir
if ($LASTEXITCODE -ne 0) {
    Write-Host ''
    Write-Host 'BUILD FAILED. Copy the red errors above and send them.' -ForegroundColor Red
    exit 1
}

$exe = Join-Path $distDir 'GIGA_Bench.exe'
Write-Step "Done: $exe"
Start-Process $exe
