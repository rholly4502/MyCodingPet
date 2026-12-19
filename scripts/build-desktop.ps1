<#
.SYNOPSIS
    Build & package MyCodingPet.Desktop (Release standalone Windows companion app).
.DESCRIPTION
    Windows PowerShell 5.1 compatible script that builds MyCodingPet.Desktop in Release mode
    (zero extra NuGet packages, 100% offline friendly) and packages the output executable into
    release\desktop\MyCodingPet.Desktop.exe.
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [switch]$SingleFile
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projDir = Join-Path $repoRoot 'MyCodingPet.Desktop'
$csproj = Join-Path $projDir 'MyCodingPet.Desktop.csproj'
$appIcon = Join-Path $projDir 'Assets\app.ico'
$releaseDesktopDir = Join-Path $repoRoot 'release\desktop'
$exeOut = Join-Path $releaseDesktopDir 'MyCodingPet.Desktop.exe'

if (-not (Test-Path $csproj)) {
    throw "Project tidak ditemukan: $csproj"
}
if (-not (Test-Path $appIcon)) {
    throw "Application icon tidak ditemukan: $appIcon"
}

if (Test-Path $releaseDesktopDir) {
    Remove-Item -Path $releaseDesktopDir -Recurse -Force
}
New-Item -ItemType Directory -Path $releaseDesktopDir -Force | Out-Null

if ($SingleFile) {
    Write-Host "[1/2] Publishing single-file MyCodingPet.Desktop ($Configuration, win-x64)..." -ForegroundColor Cyan
    dotnet publish $csproj -c $Configuration -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $releaseDesktopDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish gagal dengan kode $LASTEXITCODE"
    }
} else {
    Write-Host "[1/2] Building MyCodingPet.Desktop ($Configuration)..." -ForegroundColor Cyan
    dotnet build $csproj -c $Configuration -p:DebugType=none -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build gagal dengan kode $LASTEXITCODE"
    }

    Write-Host "[2/2] Packaging ke $releaseDesktopDir..." -ForegroundColor Cyan
    $binDir = Join-Path $projDir "bin\$Configuration\net10.0-windows"
    if (-not (Test-Path $binDir)) {
        throw "Folder output build tidak ditemukan: $binDir"
    }

    $filesToCopy = Get-ChildItem -Path $binDir -File | Where-Object {
        $_.Extension -notin @('.pdb')
    }
    foreach ($file in $filesToCopy) {
        Copy-Item -Path $file.FullName -Destination (Join-Path $releaseDesktopDir $file.Name) -Force
    }
}

if (-not (Test-Path $exeOut)) {
    throw "Executable hasil package tidak ditemukan: $exeOut"
}

Write-Host ""
Write-Host "BERHASIL! MyCodingPet Desktop siap dijalankan:" -ForegroundColor Green
$exeInfo = Get-Item $exeOut
$exeKb = [Math]::Round($exeInfo.Length / 1024.0, 2)
Write-Host "  $exeOut ($exeKb KB / $($exeInfo.Length) bytes)" -ForegroundColor Yellow
Get-ChildItem -Path $releaseDesktopDir -File | Select-Object Name, Length | Format-Table -AutoSize
