<#
.SYNOPSIS
    Opsi 2: Ekstrak & pasang MyCodingPet.vsix secara manual (per-user, tanpa VSIXInstaller / tanpa Admin).
.DESCRIPTION
    1. Mencari file MyCodingPet.vsix hasil build (Release atau Debug).
    2. Mengekstrak isi .vsix (format ZIP) ke %LocalAppData%\Microsoft\VisualStudio\<ver>\Extensions\MyCodingPet\.
    3. Memverifikasi keberadaan extension.vsixmanifest tepat di root folder tujuan.
    4. Menjalankan devenv.exe /updateconfiguration tanpa hak Administrator.
#>
[CmdletBinding()]
param(
    [string]$VsixPath,
    [string]$VsProfileDir,
    [string]$DevenvPath
)

$ErrorActionPreference = 'Stop'

# 1. Cari file .vsix jika tidak diberikan lewat parameter
if (-not $VsixPath) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $candidates = @(
        (Join-Path $repoRoot 'release\MyCodingPet.vsix'),
        (Join-Path $repoRoot 'MyCodingPet\bin\Release\net472\MyCodingPet.vsix'),
        (Join-Path $repoRoot 'MyCodingPet\bin\Debug\net472\MyCodingPet.vsix')
    )
    $VsixPath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $VsixPath -or -not (Test-Path $VsixPath)) {
    throw "File MyCodingPet.vsix tidak ditemukan. Build dulu solution MyCodingPet.sln di Visual Studio (Release/Debug), atau kirim parameter -VsixPath."
}

Write-Host "[1/4] Menggunakan VSIX: $VsixPath" -ForegroundColor Cyan

# Pastikan Visual Studio di sesi user saat ini sedang tertutup sebelum update cache
$mySessionId = (Get-Process -Id $PID).SessionId
$myVsProcs = Get-Process -Name devenv -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $mySessionId }
if ($myVsProcs) {
    throw "Visual Studio (devenv.exe) di sesi Anda masih berjalan. Tutup semua jendela Visual Studio terlebih dahulu lalu jalankan ulang script ini."
}

# 2. Cari folder profil Visual Studio (contoh: 17.0_xxxxxxxx, bukan Exp)
if (-not $VsProfileDir) {
    $vsRoot = Join-Path $env:LOCALAPPDATA 'Microsoft\VisualStudio'
    if (-not (Test-Path $vsRoot)) {
        throw "Folder profil Visual Studio tidak ditemukan di $vsRoot"
    }

    $profiles = Get-ChildItem -Path $vsRoot -Directory |
        Where-Object { $_.Name -match '^(17|18)\.0_[0-9a-fA-F]+$' -and $_.Name -notlike '*Exp' } |
        Sort-Object LastWriteTime -Descending

    $selected = $profiles | Select-Object -First 1
    if (-not $selected) {
        throw "Tidak menemukan folder profil VS 2022/2026 (17.0_xxxxxxxx) di $vsRoot. Kirim parameter -VsProfileDir secara manual."
    }
    $VsProfileDir = $selected.FullName
}

$targetDir = Join-Path $VsProfileDir 'Extensions\MyCodingPet'
Write-Host "[2/4] Mengekstrak ke: $targetDir" -ForegroundColor Cyan

if (Test-Path $targetDir) {
    Remove-Item -Path $targetDir -Recurse -Force
}
New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

# Expand-Archive hanya menerima ekstensi .zip, jadi salin sementara ke .zip
$tempZip = Join-Path ([IO.Path]::GetTempPath()) ("MyCodingPet_" + [Guid]::NewGuid().ToString('N') + ".zip")
try {
    Copy-Item -Path $VsixPath -Destination $tempZip -Force
    Expand-Archive -Path $tempZip -DestinationPath $targetDir -Force
}
finally {
    if (Test-Path $tempZip) { Remove-Item $tempZip -Force }
}

# 3. Verifikasi manifest tepat di root folder MyCodingPet
$manifestPath = Join-Path $targetDir 'extension.vsixmanifest'
if (-not (Test-Path $manifestPath)) {
    throw "Verifikasi gagal: extension.vsixmanifest tidak ditemukan langsung di $targetDir"
}
Write-Host "[3/4] Verifikasi OK: extension.vsixmanifest ditemukan di root folder." -ForegroundColor Green

# 4. Cari devenv.exe (termasuk VS 2022 & VS 2026 / versi 18) dan jalankan /updateconfiguration tanpa Admin
if (-not $DevenvPath) {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $DevenvPath = & $vswhere -all -prerelease -latest -property productPath 2>$null | Select-Object -First 1
    }
}
if (-not $DevenvPath -or -not (Test-Path $DevenvPath)) {
    $fallbackPaths = @(
        'C:\Program Files\Microsoft Visual Studio\18\Professional\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\18\Enterprise\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\18\Insiders\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\Common7\IDE\devenv.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\devenv.exe'
    )
    $DevenvPath = $fallbackPaths | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $DevenvPath -or -not (Test-Path $DevenvPath)) {
    Write-Warning "devenv.exe tidak ditemukan otomatis. Jalankan manual: `"<path>\devenv.exe`" /updateconfiguration"
    exit 0
}

Write-Host "[4/4] Menjalankan: `"$DevenvPath`" /updateconfiguration (tanpa Admin)..." -ForegroundColor Cyan
$proc = Start-Process -FilePath $DevenvPath -ArgumentList '/updateconfiguration' -Wait -PassThru -NoNewWindow
if ($proc.ExitCode -ne 0) {
    throw "devenv.exe /updateconfiguration keluar dengan kode $($proc.ExitCode)"
}

Write-Host "`nSelesai! Buka Visual Studio -> Extensions > Manage Extensions > Installed untuk cek 'My Coding Pet'." -ForegroundColor Green
Write-Host "Untuk membuka pet: View > Other Windows > My Coding Pet." -ForegroundColor Green
