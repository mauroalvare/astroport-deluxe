# Puts together Build\RunHybrid, the runtime make_release.ps1 packs, from what was compiled and from the third-party files.
# The third-party files (NVIDIA DLSS and Streamline, AMD FSR, Intel XeSS, the Noto fonts, their licences, the three Kyty
# bridges and the original shader list) come from the public AstroHybrid 1.2.41 package, which redistributes them unchanged:
#   https://github.com/imnotsharingmyname/pcportastrobot/releases/tag/v1.2.41
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Tools\release\stage_runtime.ps1 -Official <1.2.41 zip>
#          -Kyty <folder with kyty_gpu.dll and .astrobot-kyty.json> -Prx <folder with the AnyPS5 modules and relinker.exe>
#          -KytySource <patched KytyPS5 checkout> -MinGW <bin folder of the compiler that built the modules>
param(
    [Parameter(Mandatory)][string]$Official,
    [Parameter(Mandatory)][string]$Kyty,
    [Parameter(Mandatory)][string]$Prx,
    [Parameter(Mandatory)][string]$KytySource,
    [Parameter(Mandatory)][string]$MinGW
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
. (Join-Path $PSScriptRoot '..\hybrid\kyty_build_record.ps1')
if ((Get-FileSha $Official) -ne '7436ab255fae53d564ec3be2eaf9796e40fbf4c50e7a9c5912464326f40ec914') { throw 'this is not the published 1.2.41 package' }

$run = Join-Path $root 'Build\RunHybrid'; $libs = Join-Path $run 'libs'; $fonts = Join-Path $root 'Build\fonts\noto'
foreach ($folder in $libs, $fonts) { if (Test-Path -LiteralPath $folder) { Remove-Item -Recurse -Force -LiteralPath $folder } }
New-Item -ItemType Directory -Force $libs, $fonts | Out-Null

$compiled = '^(kyty_gpu\.dll|astrohybrid_host\.dll|u59-preset\.(cmd|json))$'
# Kyty's bridges to the renderer. AnyPS5 builds modules with the same names, and with those the game opens no window.
$bridges = 'libSceAgc.prx', 'libSceAgcDriver.prx', 'libSceVideoOut.prx'
Get-ChildItem -LiteralPath $Prx -File | Where-Object { $_.Extension -in '.prx', '.dll' -and $_.Name -notin $bridges } | Copy-Item -Destination $libs
foreach ($name in 'libgcc_s_seh-1.dll', 'libstdc++-6.dll', 'libwinpthread-1.dll') { Copy-Item -Force -LiteralPath (Join-Path $MinGW $name) $libs }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected = @()
$zip = [IO.Compression.ZipFile]::OpenRead($Official)
try {
    foreach ($entry in $zip.Entries) {
        $full = $entry.FullName.Replace('\', '/')
        if ($full.EndsWith('/') -or $full.Split('/') -contains '..') { continue }
        $name = $full.Split('/')[-1]
        $target = switch -Regex ($full) {
            '^licenses/OFL-[^/]+\.txt$' { Join-Path $fonts $name; break }
            '^Build/RunHybrid/anyps5-fonts/' { Join-Path $fonts $name; break }
            '^Build/RunHybrid/libs/' { $expected += $name; if ($name -in $bridges) { Join-Path $libs $name }; break }
            '^Build/RunHybrid/PipelineLists/PPSA21567\.kyplst$' { Join-Path $run "PipelineLists\$name"; break }
            '^Build/RunHybrid/[^/]+$' { if ($name -notmatch $compiled) { Join-Path $run $name }; break }
        }
        if (-not $target) { continue }
        New-Item -ItemType Directory -Force (Split-Path $target -Parent) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
    }
} finally { $zip.Dispose() }
$missing = @($expected | Where-Object { -not (Test-Path -LiteralPath (Join-Path $libs $_)) })
if ($missing) { throw "modules of 1.2.41 that were not compiled: $($missing -join ', ')" }

Copy-Item -Force -LiteralPath (Join-Path $Kyty 'kyty_gpu.dll'), (Join-Path $Kyty '.astrobot-kyty.json') $run
Copy-Item -Force -LiteralPath (Join-Path $Prx 'libAstroHybridHost.prx') (Join-Path $run 'astrohybrid_host.dll')
$relinker = Join-Path $root 'Build\anyps5\core\relinker'
New-Item -ItemType Directory -Force $relinker | Out-Null
Copy-Item -Force -LiteralPath (Join-Path $Prx 'relinker.exe') $relinker
$preset = Join-Path $KytySource 'tools\u59-preset.json'
Copy-Item -Force -LiteralPath $preset $run
@('@rem Kyty engine preset (generated from u59-preset.json)') + @((Get-Content -Raw -LiteralPath $preset | ConvertFrom-Json).PSObject.Properties | ForEach-Object { 'if not defined {0} set "{0}={1}"' -f $_.Name, $_.Value }) |
    Set-Content -LiteralPath (Join-Path $run 'u59-preset.cmd') -Encoding ascii
"runtime ready in $run`: $(@(Get-ChildItem -LiteralPath $libs).Count) modules"
