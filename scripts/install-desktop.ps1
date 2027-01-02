param(
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

$InstallRoot = Join-Path $env:LocalAppData 'MyCodingPet'
$AppDir = Join-Path $InstallRoot 'app'
$ExePath = Join-Path $AppDir 'MyCodingPet.Desktop.exe'
$StartMenuDir = Join-Path $env:AppData 'Microsoft\Windows\Start Menu\Programs'
$StartMenuLnk = Join-Path $StartMenuDir 'MyCodingPet Desktop.lnk'
$DesktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'MyCodingPet Desktop.lnk'

if ($Uninstall) {
    Write-Host "Menghapus MyCodingPet Desktop (per-user)..." -ForegroundColor Yellow
    if (Test-Path $StartMenuLnk) { Remove-Item $StartMenuLnk -Force }
    if (Test-Path $DesktopLnk) { Remove-Item $DesktopLnk -Force }
    if (Test-Path $AppDir) { Remove-Item $AppDir -Recurse -Force }
    Write-Host "Selesai! Data save kamu di $InstallRoot\pet-state.json tetap aman." -ForegroundColor Green
    exit 0
}

$RepoRoot = Split-Path -Parent $PSScriptRoot
$SourceDir = Join-Path $RepoRoot 'release\desktop'
if (-not (Test-Path (Join-Path $SourceDir 'MyCodingPet.Desktop.exe'))) {
    throw "Build belum ditemukan di '$SourceDir'. Jalankan scripts\build-desktop.ps1 terlebih dahulu."
}

New-Item -ItemType Directory -Path $AppDir -Force | Out-Null
Copy-Item -Path (Join-Path $SourceDir '*') -Destination $AppDir -Recurse -Force

$WshShell = New-Object -ComObject WScript.Shell
foreach ($lnkPath in @($StartMenuLnk, $DesktopLnk)) {
    $shortcut = $WshShell.CreateShortcut($lnkPath)
    $shortcut.TargetPath = $ExePath
    $shortcut.WorkingDirectory = $AppDir
    $shortcut.Description = 'MyCodingPet Desktop — Focus Studio & Living Desktop Companion'
    $shortcut.IconLocation = "$ExePath,0"
    $shortcut.Save()
}

Write-Host "MyCodingPet Desktop berhasil di-install ke: $AppDir" -ForegroundColor Green
Write-Host "Shortcut dibuat di Start Menu dan Desktop." -ForegroundColor Green
