<#
.SYNOPSIS
    Build MyCodingPet.vsix (Release, format VSIX v3 OPC) langsung dari CLI / VS Code tanpa perlu Visual Studio terpasang.
.DESCRIPTION
    Menggunakan dotnet build + VSCT.exe + CreatePkgDef.exe dari NuGet package Microsoft.VSSDK.BuildTools
    (versi dipin lewat obj\project.assets.json bila tersedia), menghasilkan extension.vsixmanifest (detokenized),
    manifest.json, dan catalog.json (VSIX v3), lalu mengemas MyCodingPet.dll + MyCodingPet.Core.dll dengan
    System.IO.Packaging.ZipPackage agar valid untuk VSIXInstaller.exe maupun Opsi 2 (ekstrak manual tanpa Admin).
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase
Add-Type -AssemblyName System.Drawing

$repoRoot = Split-Path -Parent $PSScriptRoot
$projDir = Join-Path $repoRoot 'MyCodingPet'
$csproj = Join-Path $projDir 'MyCodingPet.csproj'
$releaseDir = Join-Path $repoRoot 'release'
$stageDir = Join-Path $releaseDir 'stage'
$vsixOut = Join-Path $releaseDir 'MyCodingPet.vsix'

# 1. Restore & baca resolved NuGet versions dari project.assets.json
$assetsFile = Join-Path $projDir 'obj\project.assets.json'
if (Test-Path $assetsFile) {
    Write-Host "[1/5] Menggunakan NuGet restore cache yang sudah ada..." -ForegroundColor Cyan
} else {
    Write-Host "[1/5] Restore NuGet packages..." -ForegroundColor Cyan
    dotnet restore $csproj | Out-Null
}

$nugetPkgsRoot = Join-Path $env:USERPROFILE '.nuget\packages'
$assetsJson = $null
if (Test-Path $assetsFile) {
    $assetsJson = Get-Content $assetsFile -Raw -Encoding UTF8 | ConvertFrom-Json
}

function Resolve-NuGetPackageDir([string]$packageId) {
    $pkgBase = Join-Path $nugetPkgsRoot $packageId
    if ($assetsJson -and $assetsJson.libraries) {
        foreach ($prop in $assetsJson.libraries.PSObject.Properties) {
            $parts = $prop.Name -split '/'
            if ($parts.Length -eq 2 -and $parts[0].Equals($packageId, [StringComparison]::OrdinalIgnoreCase)) {
                $candidate = Join-Path $pkgBase $parts[1]
                if (Test-Path $candidate) {
                    return $candidate
                }
            }
        }
    }

    if (Test-Path $pkgBase) {
        $latest = Get-ChildItem -Path $pkgBase -Directory | Sort-Object Name -Descending | Select-Object -First 1
        if ($latest) {
            return $latest.FullName
        }
    }
    return $null
}

$vssdkPkgDir = Resolve-NuGetPackageDir 'microsoft.vssdk.buildtools'
if (-not $vssdkPkgDir) {
    throw "Package microsoft.vssdk.buildtools tidak ditemukan di $nugetPkgsRoot"
}
$vssdkBin = Join-Path $vssdkPkgDir 'tools\vssdk\bin'
$vssdkInc = Join-Path $vssdkPkgDir 'tools\vssdk\inc'
$vsctExe = Join-Path $vssdkBin 'VSCT.exe'
$createPkgDefExe = Join-Path $vssdkBin 'CreatePkgDef.exe'

# 2. Compile VSCommandTable.vsct -> obj\VSCommandTable.cto lalu bungkus ke obj\VSPackage.resources (key: Menus.ctmenu)
Write-Host "[2/5] Compile VSCommandTable.vsct -> VSPackage.resources (Menus.ctmenu)..." -ForegroundColor Cyan
$objDir = Join-Path $projDir 'obj'
New-Item -ItemType Directory -Path $objDir -Force | Out-Null
$ctoOut = Join-Path $objDir 'VSCommandTable.cto'
$vsPkgResOut = Join-Path $objDir 'VSPackage.resources'
$vsctSrc = Join-Path $projDir 'VSCommandTable.vsct'

& $vsctExe $vsctSrc $ctoOut "-I$vssdkInc"
if ($LASTEXITCODE -ne 0) {
    throw "VSCT.exe gagal dengan kode $LASTEXITCODE"
}

$ctoBytes = [IO.File]::ReadAllBytes($ctoOut)
$resWriter = New-Object System.Resources.ResourceWriter($vsPkgResOut)
try {
    $resWriter.AddResource('Menus.ctmenu', $ctoBytes)
    $resWriter.Generate()
}
finally {
    $resWriter.Close()
}

# 3. Build Release DLL + MyCodingPet.Core.dll (dengan Menus.ctmenu tertanam sebagai EmbeddedResource)
Write-Host "[3/5] Build MyCodingPet ($Configuration)..." -ForegroundColor Cyan
dotnet build $csproj -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build gagal dengan kode $LASTEXITCODE"
}

$outDir = Join-Path $projDir "bin\$Configuration\net472"
$dllPath = Join-Path $outDir 'MyCodingPet.dll'
$coreDllPath = Join-Path $outDir 'MyCodingPet.Core.dll'
if (-not (Test-Path $dllPath)) {
    throw "DLL hasil build tidak ditemukan: $dllPath"
}
if (-not (Test-Path $coreDllPath)) {
    throw "Core DLL hasil build tidak ditemukan: $coreDllPath"
}

# 4. Generate MyCodingPet.pkgdef
Write-Host "[4/5] Generate MyCodingPet.pkgdef & VSIX v3 metadata..." -ForegroundColor Cyan
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

$pkgdefPath = Join-Path $stageDir 'MyCodingPet.pkgdef'
$extraRefPkgs = @(
    'microsoft.visualstudio.text.ui.wpf',
    'microsoft.visualstudio.text.ui',
    'microsoft.visualstudio.text.data',
    'microsoft.visualstudio.text.logic',
    'microsoft.visualstudio.coreutility'
)
$includeDlls = @($coreDllPath)
foreach ($pkgName in $extraRefPkgs) {
    $pkgDir = Resolve-NuGetPackageDir $pkgName
    if ($pkgDir) {
        $found = Get-ChildItem -Path $pkgDir -Recurse -Filter '*.dll' |
            Where-Object { $_.FullName -match '\\lib\\net4' } |
            Select-Object -First 1
        if ($found) { $includeDlls += $found.FullName }
    }
}
$createPkgDefArgs = @("-out=$pkgdefPath", '-codebase')
if ($includeDlls.Count -gt 0) {
    $createPkgDefArgs += ("-i=" + ($includeDlls -join ';'))
}
$createPkgDefArgs += $dllPath

& $createPkgDefExe @createPkgDefArgs
if ($LASTEXITCODE -ne 0) {
    throw "CreatePkgDef.exe gagal dengan kode $LASTEXITCODE"
}

Copy-Item $dllPath (Join-Path $stageDir 'MyCodingPet.dll') -Force
Copy-Item $coreDllPath (Join-Path $stageDir 'MyCodingPet.Core.dll') -Force

# Gunakan icon.png dari project bila sudah ada, atau generate 128x128 pixel-art Clawd icon.png
$projIconPath = Join-Path $projDir 'icon.png'
$iconOutPath = Join-Path $stageDir 'icon.png'
if (Test-Path $projIconPath) {
    Copy-Item $projIconPath $iconOutPath -Force
} else {
    $bmp = New-Object System.Drawing.Bitmap 128, 128
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
        $g.Clear([System.Drawing.Color]::FromArgb(255, 30, 30, 46))

        $borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 217, 119, 87)), 4
        $g.DrawRectangle($borderPen, 2, 2, 123, 123)
        $borderPen.Dispose()

        $hlBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 234, 148, 118))
        $bodyBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 217, 119, 87))
        $shBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 184, 90, 58))
        $eyeBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 27, 25, 24))

        $clawdRows = @(
            '...HHHHHHHHHH...',
            '..HXXXXXXXXXXH..',
            '..XXXXXXXXXXXX..',
            'XXXXXXXXXXXXXXXX',
            'XXXXXXXXXXXXXXXX',
            '..XXXXXXXXXXXX..',
            '..SSSSSSSSSSSS..',
            '...S.S....S.S...',
            '...S.S....S.S...'
        )
        $pxSize = 6
        $offsetX = 16
        $offsetY = 37
        for ($r = 0; $r -lt $clawdRows.Length; $r++) {
            $rowStr = $clawdRows[$r]
            for ($c = 0; $c -lt $rowStr.Length; $c++) {
                $ch = $rowStr[$c]
                if ($ch -eq '.') { continue }
                $b = switch ($ch) {
                    'H' { $hlBrush }
                    'S' { $shBrush }
                    default { $bodyBrush }
                }
                $g.FillRectangle($b, $offsetX + $c * $pxSize, $offsetY + $r * $pxSize, $pxSize, $pxSize)
            }
        }
        $g.FillRectangle($eyeBrush, $offsetX + 5 * $pxSize, $offsetY + 2 * $pxSize, $pxSize, $pxSize * 2)
        $g.FillRectangle($eyeBrush, $offsetX + 10 * $pxSize, $offsetY + 2 * $pxSize, $pxSize, $pxSize * 2)

        $hlBrush.Dispose()
        $bodyBrush.Dispose()
        $shBrush.Dispose()
        $eyeBrush.Dispose()
        $bmp.Save($iconOutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
    }
    Copy-Item $iconOutPath $projIconPath -Force
}

# Detokenize extension.vsixmanifest: ganti placeholder & hapus atribut design-time (xmlns:d, d:*)
$manifestSrc = Get-Content (Join-Path $projDir 'source.extension.vsixmanifest') -Raw -Encoding UTF8
$manifestResolved = $manifestSrc `
    -replace 'Path="\|%CurrentProject%;PkgdefProjectOutputGroup\|"', 'Path="MyCodingPet.pkgdef"' `
    -replace '\s+xmlns:d="[^"]*"', '' `
    -replace '\s+d:[A-Za-z0-9_]+="[^"]*"', ''

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$manifestOutPath = Join-Path $stageDir 'extension.vsixmanifest'
[IO.File]::WriteAllText($manifestOutPath, $manifestResolved, $utf8NoBom)

# Baca metadata dari extension.vsixmanifest
[xml]$mXml = $manifestResolved
$identity = $mXml.PackageManifest.Metadata.Identity
$extId = [string]$identity.Id
$extVersion = [string]$identity.Version
$extPublisher = [string]$identity.Publisher
$extLang = [string]$identity.Language
$extTitle = [string]$mXml.PackageManifest.Metadata.DisplayName
$extDesc = [string]$mXml.PackageManifest.Metadata.Description.'#text'
if (-not $extDesc) { $extDesc = [string]$mXml.PackageManifest.Metadata.Description }

function Get-FileEntry([string]$fileName) {
    $full = Join-Path $stageDir $fileName
    $info = Get-Item $full
    $hash = (Get-FileHash -Path $full -Algorithm SHA256).Hash.ToUpperInvariant()
    return [ordered]@{
        fileName = "/$fileName"
        sha256   = $hash
        size     = [int64]$info.Length
    }
}

$filesList = @(
    (Get-FileEntry 'extension.vsixmanifest'),
    (Get-FileEntry 'icon.png'),
    (Get-FileEntry 'MyCodingPet.Core.dll'),
    (Get-FileEntry 'MyCodingPet.dll'),
    (Get-FileEntry 'MyCodingPet.pkgdef')
)

$vsixManifestJson = [ordered]@{
    id                      = $extId
    version                 = $extVersion
    type                    = 'Vsix'
    vsixId                  = $extId
    extensionDir            = '[installdir]\Common7\IDE\Extensions\MyCodingPet'
    files                   = $filesList
    dependencies            = [ordered]@{
        'Microsoft.VisualStudio.Component.CoreEditor' = '[17.0,19.0)'
    }
    localizedResources      = @(
        [ordered]@{
            language    = $extLang
            title       = $extTitle
            description = $extDesc
        }
    )
}

$manifestJsonPath = Join-Path $stageDir 'manifest.json'
[IO.File]::WriteAllText($manifestJsonPath, ($vsixManifestJson | ConvertTo-Json -Depth 10), $utf8NoBom)

$catalogJson = [ordered]@{
    manifestVersion = '1.1'
    info            = [ordered]@{
        id              = "$extId,version=$extVersion"
        manifestType    = 'Extension'
    }
    packages        = @(
        [ordered]@{
            id                 = "Component.$extId"
            version            = $extVersion
            type               = 'Component'
            extension          = $true
            dependencies       = [ordered]@{
                $extId                                        = $extVersion
                'Microsoft.VisualStudio.Component.CoreEditor' = '[17.0,19.0)'
            }
            localizedResources = @(
                [ordered]@{
                    language    = $extLang
                    title       = $extTitle
                    description = $extDesc
                }
            )
        },
        [ordered]@{
            id                 = $extId
            version            = $extVersion
            type               = 'Vsix'
            vsixId             = $extId
            extensionDir       = '[installdir]\Common7\IDE\Extensions\MyCodingPet'
            files              = $filesList
            localizedResources = @(
                [ordered]@{
                    language    = $extLang
                    title       = $extTitle
                    description = $extDesc
                }
            )
        }
    )
}

$catalogJsonPath = Join-Path $stageDir 'catalog.json'
[IO.File]::WriteAllText($catalogJsonPath, ($catalogJson | ConvertTo-Json -Depth 10), $utf8NoBom)

# 5. Kemas sebagai OPC ZipPackage resmi (System.IO.Packaging.Package)
Write-Host "[5/5] Packaging MyCodingPet.vsix (OPC ZipPackage)..." -ForegroundColor Cyan
if (Test-Path $vsixOut) { Remove-Item $vsixOut -Force }

$contentTypeMap = @{
    '.vsixmanifest' = 'text/xml'
    '.dll'          = 'application/octet-stream'
    '.pkgdef'       = 'text/plain'
    '.json'         = 'application/json'
    '.png'          = 'image/png'
}

$pkg = [System.IO.Packaging.Package]::Open($vsixOut, [System.IO.FileMode]::Create)
try {
    foreach ($file in (Get-ChildItem $stageDir -File)) {
        $ext = $file.Extension.ToLowerInvariant()
        $mime = if ($contentTypeMap.ContainsKey($ext)) { $contentTypeMap[$ext] } else { 'application/octet-stream' }
        $partUri = [System.IO.Packaging.PackUriHelper]::CreatePartUri((New-Object Uri($file.Name, [UriKind]::Relative)))
        $part = $pkg.CreatePart($partUri, $mime, [System.IO.Packaging.CompressionOption]::Maximum)
        $srcStream = [IO.File]::OpenRead($file.FullName)
        try {
            $destStream = $part.GetStream()
            try {
                $srcStream.CopyTo($destStream)
            }
            finally {
                $destStream.Dispose()
            }
        }
        finally {
            $srcStream.Dispose()
        }
    }
}
finally {
    $pkg.Close()
}

Write-Host "`nBERHASIL! File VSIX Release siap dipakai:" -ForegroundColor Green
$vsixInfo = Get-Item $vsixOut
$vsixKb = [Math]::Round($vsixInfo.Length / 1024.0, 2)
Write-Host "  $vsixOut ($vsixKb KB / $($vsixInfo.Length) bytes)" -ForegroundColor Yellow
Get-ChildItem $stageDir | Select-Object Name, Length | Format-Table -AutoSize
