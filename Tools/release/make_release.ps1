# Makes the public download of Astroport Deluxe for Windows: the launcher, AnyPS5's relinker, and the runtime that goes next
# to the game (AnyPS5 modules, kyty_gpu.dll, the host module, the NVIDIA, AMD and Intel files with their licences).
# Nothing of the game goes in: no executable, no game files, no saves, no pipeline cache. Each player prepares their own copy.
#
#   dotnet publish Launcher\Astroport.csproj -c Release -r win-x64 -o Build\launcher
#   powershell -NoProfile -ExecutionPolicy Bypass -File Tools\release\stage_runtime.ps1 ...   (see that file)
#   powershell -NoProfile -ExecutionPolicy Bypass -File Tools\release\make_release.ps1 [-Out <folder>]
#
# It leaves Astroport-Deluxe-<version>-Windows-x64.zip and its .sha256 in <Out> (Build\releases). Both go in the GitHub release:
# the launchers already installed look for that name (GitHubReleaseFeed.Fits) and update themselves with it.
# -AllowStaleRuntime <SHA-256> packs a kyty_gpu.dll that was not built from this source tree's patch series, only that one.
# -PackageReader adds tools\ps5pkgx.exe (third-party code from far-ps5pkg), which setup needs for .pkg and image files.
param(
    [string]$Out = '',
    [string]$Launcher = '',
    [string]$Version = '',
    [string]$AllowStaleRuntime = '',
    [switch]$PackageReader
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Out) { $Out = Join-Path $root 'Build\releases' }
if (-not $Launcher) { $Launcher = Join-Path $root 'Build\launcher' }
$inProject = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Launcher\Astroport.csproj'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $Version) { $Version = $inProject }
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "the version has to be like 1.0.0, not '$Version'" }
$name = "Astroport-Deluxe-$Version"
$stage = Join-Path $Out $name
if (Test-Path -LiteralPath $stage) { Remove-Item -Recurse -Force -LiteralPath $stage }
$run = Join-Path $stage 'Build\RunHybrid'
New-Item -ItemType Directory -Force $run, (Join-Path $stage 'tools'), (Join-Path $stage 'licenses') | Out-Null

# The launcher: one program and the three libraries that draw it.
foreach ($file in 'AstroHybrid.exe', 'av_libglesv2.dll', 'libHarfBuzzSharp.dll', 'libSkiaSharp.dll') { Copy-Item -LiteralPath (Join-Path $Launcher $file) $stage }
$inside = (Get-Item -LiteralPath (Join-Path $stage 'AstroHybrid.exe')).VersionInfo.FileVersion
if ($inside -ne "$Version.0") { throw "AstroHybrid.exe is version $inside, not $Version`: publish the launcher again" }

foreach ($file in 'Run-AstroHybrid.bat', 'Play-AstroBot.bat', 'Run-AstroHybrid-DLSS.bat', 'Run-AstroHybrid-FG.bat', 'recomplauncher.json', 'NOTICE') { Copy-Item -LiteralPath (Join-Path $root $file) $stage }
# The start script for Linux with Wine, with LF line endings: bash fails on CRLF, which a Windows checkout may have.
$text = [IO.File]::ReadAllText((Join-Path $root 'Run-AstroHybrid-Linux.sh')) -replace "`r`n", "`n"
[IO.File]::WriteAllText((Join-Path $stage 'Run-AstroHybrid-Linux.sh'), $text, (New-Object Text.UTF8Encoding $false))
$licences = 'ANGLE', 'Avalonia', 'SkiaSharp', 'ZstdSharp', 'dotnet' | ForEach-Object { "$_.license.txt" }
foreach ($file in $licences + 'SkiaSharp.third-party.txt', 'dotnet.third-party.txt', 'Selawik.OFL.txt') { Copy-Item -LiteralPath (Join-Path $root "licenses\$file") (Join-Path $stage 'licenses') }
Copy-Item (Join-Path $root 'Launcher\Assets\Fonts\OFL-*.txt') (Join-Path $stage 'licenses')

# AnyPS5's relinker needs only the Universal C runtime that comes with Windows.
Copy-Item (Join-Path $root 'Build\anyps5\core\relinker\relinker.exe') (Join-Path $stage 'tools')
if ($PackageReader) {
    Copy-Item (Join-Path $root 'Build\anyps5\3rdparty\ps5pkg\ps5pkgx.exe') (Join-Path $stage 'tools')
    Copy-Item (Join-Path $root 'licenses\ps5pkg.license.txt') (Join-Path $stage 'licenses')
}

# The runtime (stage_runtime.ps1).
$src = Join-Path $root 'Build\RunHybrid'
New-Item -ItemType Directory -Force (Join-Path $run 'libs') | Out-Null
foreach ($module in Get-ChildItem (Join-Path $src 'libs') -File) {
    $signature = [byte[]](0, 0)
    $stream = [IO.File]::OpenRead($module.FullName)
    try { [void]$stream.Read($signature, 0, 2) } finally { $stream.Dispose() }
    if ($signature[0] -ne 0x4D -or $signature[1] -ne 0x5A) { throw "not a Windows module: $($module.Name)" }
    Copy-Item -LiteralPath $module.FullName (Join-Path $run 'libs')
}
$runtime = 'kyty_gpu.dll', 'astrohybrid_host.dll', 'u59-preset.cmd', 'u59-preset.json',
           'nvngx_dlss.dll', 'nvngx_dlssg.dll', 'NvLowLatencyVk.dll',
           'sl.interposer.dll', 'sl.common.dll', 'sl.dlss_g.dll', 'sl.reflex.dll', 'sl.pcl.dll',
           'amd_fidelityfx_loader_vk.dll', 'amd_fidelityfx_upscaler_vk.dll', 'amd_fidelityfx_framegeneration_vk.dll', 'libxess.dll'
foreach ($file in $runtime) { Copy-Item -LiteralPath (Join-Path $src $file) $run }
. (Join-Path $PSScriptRoot 'kyty_runtime_check.ps1')
$kyty = Join-Path $run 'kyty_gpu.dll'
$problems = @(Get-KytyRuntimeProblems $kyty $root (Join-Path $src '.astrobot-kyty.json'))
if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "  $_" }
    $sha = Get-FileSha $kyty
    if ($AllowStaleRuntime.ToLowerInvariant() -ne $sha) { throw "Build\RunHybrid\kyty_gpu.dll ($sha) was not built from this source tree: rebuild it from Source\kyty-hybrid" }
    Write-Warning "packing kyty_gpu.dll $sha, which was not built from this source tree (-AllowStaleRuntime)"
}
foreach ($file in 'nvngx_dlss.license.txt', 'streamline.license.txt', 'reflex.license.txt', 'amd_fsr.license.txt', 'xess.license.txt') {
    Copy-Item -LiteralPath (Join-Path $src $file) $run
    Copy-Item -LiteralPath (Join-Path $src $file) (Join-Path $stage 'licenses')
}

# The lists the shader preparation works from: the original one and the ones recorded with this port. Keys only, no game code.
$lists = Join-Path $run 'PipelineLists'
New-Item -ItemType Directory -Force $lists | Out-Null
Copy-Item -LiteralPath (Join-Path $src 'PipelineLists\PPSA21567.kyplst') $lists
Get-ChildItem (Join-Path $root 'Source\pipeline-lists') -File | Where-Object { $_.Name -like '*.kyplst' -or $_.Name -like '*.advanced.txt' } | Copy-Item -Destination $lists

# Noto in the place of the console's system fonts: without them button prompts and settings have no text.
$fonts = Join-Path $root 'Build\fonts\noto'
$fontFiles = @(Get-ChildItem $fonts -File | Where-Object { $_.Extension -in '.ttf', '.ttc' })
if ($fontFiles.Count -lt 20) { throw "fonts missing in $fonts" }
New-Item -ItemType Directory -Force (Join-Path $run 'anyps5-fonts') | Out-Null
$fontFiles | Copy-Item -Destination (Join-Path $run 'anyps5-fonts')
Get-ChildItem $fonts -Filter 'OFL-*.txt' | Copy-Item -Destination (Join-Path $stage 'licenses')

@"
Astroport Deluxe $Version
=======================

An unofficial PC port of Astro Bot. You need your own decrypted PlayStation 5 copy of the game
(PPSA21567, version 01.019 if possible). No game files are included here.

1. Extract everything into a new folder in a short path, such as C:\Games\Astroport, with 5 GB free.
2. Open AstroHybrid.exe and choose the folder of your copy, the one that has eboot.bin, or a .zar file.
   The launcher only reads it. Preparing the game takes about three minutes, once.
3. Press Play.

To update, do nothing: new versions come down by themselves and are put in place when the launcher closes.
You can change that in Installation. If you come from AstroHybrid, extract this over its folder: your
progress and your settings stay.

In the game: F2 shows the performance overlay, F11 or Alt+Enter changes to full screen.
If something fails: Installation, Save a report, and attach the file at
https://github.com/mauroalvare/astroport-deluxe/issues

Based on AstroHybrid 1.2.41: https://github.com/imnotsharingmyname/pcportastrobot
Source of this version: https://github.com/mauroalvare/astroport-deluxe/tree/v$Version
Credits are in NOTICE and in About; the licences of each part are in the folder licenses.

Not affiliated with Sony Interactive Entertainment, Team ASOBI, NVIDIA, AMD or Intel.
"@ -replace "`r?`n", "`r`n" | Set-Content -Encoding UTF8 (Join-Path $stage 'README.txt')

# Nothing from a game copy or from a play session.
$bad = @(Get-ChildItem $stage -Recurse -File | Where-Object {
    $_.Name -match '^AstroBot.*\.exe$|\.elf$|\.guest\.prx$|eboot|param\.(json|sfo|sfx)$|slot\d+\.bin$|settings\.json$' -or
    $_.FullName -match '\\(app0|_sd_mem|_sd|_trophy|_PipelineCache|_HangTrace|Logs)\\'
})
if ($bad) { $bad.FullName; throw 'game or session files found in the release' }

# What the package has, so that the next version can take away what it no longer has (UpdateService.Apply).
$prefix = $stage.TrimEnd('\').Length + 1
$files = @(Get-ChildItem $stage -Recurse -File | ForEach-Object { $_.FullName.Substring($prefix).Replace('\', '/') } | Sort-Object) + 'package.txt'
[IO.File]::WriteAllText((Join-Path $stage 'package.txt'), ((@("Astroport Deluxe $Version") + $files) -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))

# Files at the zip's root, no wrapper folder.
$zip = Join-Path $Out "$name-Windows-x64.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try { foreach ($file in $files) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $stage $file), $file, [IO.Compression.CompressionLevel]::Optimal) } }
finally { $archive.Dispose() }
$sha = Get-FileSha $zip
[IO.File]::WriteAllText("$zip.sha256", "$sha  $(Split-Path $zip -Leaf)`n")
"{0}: {1:N0} files, {2:N1} MB; zip {3:N1} MB, SHA-256 {4}" -f $name, $files.Count, ((Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), ((Get-Item -LiteralPath $zip).Length / 1MB), $sha
