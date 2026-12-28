# Builds Astroport Deluxe for Windows from source. Docs/BUILDING.md lists the programs it needs.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File Tools\windows\build.ps1 [-Step <name>] [-Work C:\src]
#
#   sources    downloads KytyPS5, AnyPS5 and the NVIDIA and AMD headers at their pinned versions, and applies the patches
#   kyty       the renderer, kyty_gpu.dll, optimised with the recorded profile
#   anyps5     the modules that stand in for the console's system (*.prx) and relinker.exe
#   launcher   AstroHybrid.exe
#   package    the zip that players download, in Build\releases
#   all        everything, in that order (the default)
#
# <Work> needs about 25 GB and a short path. Keep it out of your user folder: compilers write it into what they build.
param(
    [ValidateSet('all', 'sources', 'kyty', 'anyps5', 'launcher', 'package')][string]$Step = 'all',
    [string]$Work = 'C:\src',
    [string]$LLVM = '',      # bin folder of LLVM 22.1.8 (default: <Work>\tools\llvm\bin)
    [string]$MinGW = '',     # bin folder of WinLibs GCC 15.2.0 (default: <Work>\tools\mingw64\bin)
    [string]$Official = '',  # the AstroHybrid 1.2.41 zip, for the third-party files (default: downloaded to <Work>)
    [int]$Jobs = [Math]::Max(1, [Environment]::ProcessorCount - 2)
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$Work = [IO.Path]::GetFullPath($Work)
if (-not $LLVM) { $LLVM = Join-Path $Work 'tools\llvm\bin' }
if (-not $MinGW) { $MinGW = Join-Path $Work 'tools\mingw64\bin' }
$sdks = Join-Path $Work 'sdks'; $build = Join-Path $Work 'build'; $made = Join-Path $Work 'out'
$kyty = Join-Path $Work 'kyty'; $anyps5 = Join-Path $Work 'anyps5'

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    $previous = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    & $Program @Arguments 2>&1 | ForEach-Object { "$_" } | Out-Host
    $code = $LASTEXITCODE; $ErrorActionPreference = $previous
    if ($code) { throw "$Program stopped with code $code" }
}

function Find-Program([string]$Name, [string]$Hint) {
    $found = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $found) { throw "$Name was not found. $Hint" }
    return $found.Source
}

# Everything the chosen steps need, looked for before the downloads and all listed at once.
function Test-Needs([string[]]$Names) {
    $missing = @()
    if ($Names -contains 'sources' -and -not (Get-Command git.exe -ErrorAction SilentlyContinue)) { $missing += 'Git' }
    if ($Names -contains 'kyty') {
        foreach ($tool in 'clang-cl.exe', 'lld-link.exe', 'llvm-lib.exe', 'llvm-nm.exe', 'llvm-profdata.exe') {
            if (-not (Test-Path -LiteralPath (Join-Path $LLVM $tool))) { $missing += "$tool in $LLVM`: pass the bin folder of LLVM 22.1.8 with -LLVM" }
        }
        if (-not $env:VULKAN_SDK) { $missing += 'the Vulkan SDK (VULKAN_SDK is not set: open a new console after installing it)' }
    }
    if (($Names -contains 'kyty' -or $Names -contains 'launcher') -and
        -not (Test-Path -LiteralPath (Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'))) {
        $missing += 'Visual Studio 2022 Build Tools with the C++ workload'
    }
    if (($Names -contains 'anyps5' -or $Names -contains 'package') -and -not (Test-Path -LiteralPath (Join-Path $MinGW 'g++.exe'))) {
        $missing += "g++.exe in $MinGW`: pass the bin folder of WinLibs GCC 15.2.0 with -MinGW"
    }
    if ($Names -contains 'kyty' -or $Names -contains 'anyps5') {
        foreach ($tool in 'python.exe', 'cmake.exe', 'ninja.exe') { if (-not (Get-Command $tool -CommandType Application -ErrorAction SilentlyContinue)) { $missing += "$tool in the PATH" } }
    }
    if ($Names -contains 'launcher') {
        $dotnet = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $dotnet -or -not (& $dotnet.Source --list-sdks)) { $missing += 'the .NET 8 SDK (dotnet.exe in the PATH)' }
    }
    if ($missing) { throw "This is missing (Docs/BUILDING.md says where to get it):`n  - $($missing -join "`n  - ")" }
}

# A clean checkout of <Commit> with the patches of <Series> on top.
function Get-Patched([string]$Folder, [string]$Url, [string]$Commit, [string]$Series) {
    if (-not (Test-Path -LiteralPath (Join-Path $Folder '.git'))) { Invoke-Checked git @('-c', 'core.autocrlf=false', 'clone', $Url, $Folder) }
    $changes = & git -C $Folder status --porcelain --untracked-files=no
    if ($changes) { throw "$Folder has changes of yours: commit or discard them first" }
    Invoke-Checked git @('-C', $Folder, 'config', 'core.autocrlf', 'false')
    Invoke-Checked git @('-C', $Folder, 'checkout', '--quiet', '--detach', $Commit)
    $patches = @(Get-ChildItem -LiteralPath $Series -Filter *.patch -File | Sort-Object Name | ForEach-Object { $_.FullName })
    Write-Host "applying $($patches.Count) patches to $Folder"
    Invoke-Checked git (@('-C', $Folder, '-c', 'user.name=build', '-c', 'user.email=build@localhost', 'am', '--quiet', '--3way', '--keep-cr') + $patches)
    Invoke-Checked git @('-C', $Folder, 'submodule', 'update', '--init', '--recursive', '--depth', '1', '--jobs', '8')
}

# Only the folders that the build reads: the whole kits take several GB.
function Get-Kit([string]$Name, [string]$Url, [string]$Tag, [string[]]$Folders) {
    $folder = Join-Path $sdks $Name
    if (Test-Path -LiteralPath $folder) { return }
    Invoke-Checked git @('clone', '--quiet', '--depth', '1', '--filter=blob:none', '--sparse', '--branch', $Tag, $Url, $folder)
    Invoke-Checked git (@('-C', $folder, 'sparse-checkout', 'set') + $Folders)
}

function Get-Sources {
    New-Item -ItemType Directory -Force $sdks | Out-Null
    Get-Patched $kyty 'https://github.com/Jetsku/KytyPS5.git' '744705ee1df4b0acb1af382ff5c32ca4a20aa5f7' (Join-Path $root 'Source\kyty-hybrid')
    Get-Patched $anyps5 'https://github.com/boykopovar/AnyPS5.git' '319621ba2e578bd053b0baba2877fe70520e0737' (Join-Path $root 'Source\anyps5')
    Get-Kit 'dlss' 'https://github.com/NVIDIA/DLSS.git' 'v310.9.16' @('include', 'lib/Windows_x86_64/x64')
    # KytyPS5 looks for this one a folder above the place where NVIDIA keeps it.
    Copy-Item -Force -LiteralPath (Join-Path $sdks 'dlss\lib\Windows_x86_64\x64\nvsdk_ngx_d.lib') (Join-Path $sdks 'dlss\lib\Windows_x86_64')
    Get-Kit 'streamline' 'https://github.com/NVIDIA-RTX/Streamline.git' 'v2.14.16' @('include')
    Get-Kit 'ffx' 'https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK.git' 'v2.4.0' @('Kits/FidelityFX/api/include', 'Kits/FidelityFX/upscalers/include', 'Kits/FidelityFX/framegeneration/include')
}

# The environment of the Visual Studio x64 tools, which clang-cl takes its headers and libraries from.
function Enter-VisualStudio {
    if ($env:VSCMD_ARG_TGT_ARCH -eq 'x64') { return }
    $where = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $studio = & $where -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (-not $studio) { throw 'Visual Studio 2022 Build Tools were found without the C++ workload' }
    foreach ($line in & cmd.exe /d /c "`"$studio\VC\Auxiliary\Build\vcvars64.bat`" >nul && set") {
        if ($line -match '^([^=]+)=(.*)$') { Set-Item -LiteralPath "Env:$($Matches[1])" -Value $Matches[2] }
    }
}

function Set-KytyBuild([string]$Folder, [string]$ProfileData) {
    $clang = (Join-Path $LLVM 'clang-cl.exe').Replace('\', '/')
    Invoke-Checked cmake @('-S', $kyty, '-B', $Folder, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=Release',
        "-DCMAKE_C_COMPILER=$clang", "-DCMAKE_CXX_COMPILER=$clang", "-DPython3_EXECUTABLE=$($python.Replace('\', '/'))",
        "-DCMAKE_LINKER=$((Join-Path $LLVM 'lld-link.exe').Replace('\', '/'))", "-DCMAKE_AR=$((Join-Path $LLVM 'llvm-lib.exe').Replace('\', '/'))",
        '-DKYTY_BUILD_LAUNCHER=OFF', '-DKYTY_EMULATOR_IPO=ON', '-DKYTY_CP_DIAGNOSTICS=OFF', '-DBUILD_TESTING=OFF', '-DKYTY_BUILD_ORIGIN=Source', '-DKYTY_MARCH=',
        "-DKYTY_PGO_USE=$($ProfileData.Replace('\', '/'))", "-DKYTY_PGO_SOURCE_DIR=$($kyty.Replace('\', '/'))",
        "-DKYTY_NGX_SDK_DIR=$($sdks.Replace('\', '/'))/dlss", "-DKYTY_STREAMLINE_DIR=$($sdks.Replace('\', '/'))/streamline",
        "-DKYTY_FFX_SDK_DIR=$($sdks.Replace('\', '/'))/ffx/Kits/FidelityFX")
}

function Build-Kyty {
    $python = Find-Program 'python.exe' 'Install Python 3.12.'
    Enter-VisualStudio
    $env:PATH = "$LLVM;$env:PATH"
    $folder = Join-Path $build 'kyty'; $linked = Join-Path $build 'kyty-linked'; $out = Join-Path $made 'kyty'
    New-Item -ItemType Directory -Force $folder, $out | Out-Null

    # The profile was recorded from C:\src\kyty. Names of file-local functions depend on that path, so another one needs a translation.
    $data = Join-Path $out 'profile.profdata'
    $packed = [IO.File]::OpenRead((Join-Path $PSScriptRoot 'pgo\astroport-1.profdata.gz'))
    try {
        $plain = [IO.File]::Create($data)
        try { (New-Object IO.Compression.GZipStream $packed, ([IO.Compression.CompressionMode]::Decompress)).CopyTo($plain) } finally { $plain.Dispose() }
    } finally { $packed.Dispose() }
    if ($kyty -ne 'C:\src\kyty') {
        Set-KytyBuild $folder ''   # writes the list of sources that the translation reads
        $text = Join-Path $out 'profile.proftext'
        Invoke-Checked $python @('-I', (Join-Path $PSScriptRoot 'pgo\repath_profile.py'), $data, $text, '--from', 'C:\src\kyty', '--to', $kyty,
            '--ninja-root', $kyty, '--ninja', (Join-Path $folder 'build.ninja'), '--llvm', $LLVM, '--jobs', "$Jobs")
        Invoke-Checked (Join-Path $LLVM 'llvm-profdata.exe') @('merge', '-o', $data, $text)
        Remove-Item -LiteralPath $text
    }
    Set-KytyBuild $folder $data

    # The record says which source the DLL came from. make_release.ps1 does not pack one without it.
    $record = Join-Path $root 'Tools\hybrid\record_kyty_build.ps1'
    Invoke-Checked powershell.exe @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $record, '-Command', 'Begin', '-Source', $kyty, '-Out', $linked, '-Build', $folder)
    Invoke-Checked cmake @('--build', $folder, '--target', 'kyty_emulator', '--parallel', "$Jobs")
    Invoke-Checked $python @('-I', (Join-Path $kyty 'tools\hybrid\build_kyty_gpu.py'), $folder, $linked)
    Invoke-Checked powershell.exe @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $record, '-Command', 'Finish', '-Source', $kyty, '-Out', $linked, '-Build', $folder)
    foreach ($name in 'kyty_gpu.dll', 'kyty_gpu.pdb', '.astrobot-kyty.json') { Copy-Item -Force -LiteralPath (Join-Path $linked $name) $out }
}

function Build-AnyPS5 {
    $python = Find-Program 'python.exe' 'Install Python 3.12.'
    # WinLibs brings a CMake that cannot check the certificate of a download: the installed one is used.
    $cmake = Find-Program 'cmake.exe' 'Install CMake.'
    $env:PATH = "$MinGW;$env:PATH"
    $folder = Join-Path $build 'anyps5'; $out = Join-Path $made 'prx'
    Invoke-Checked $cmake @('-S', $anyps5, '-B', $folder, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=Release', '-DCMAKE_C_COMPILER=gcc', '-DCMAKE_CXX_COMPILER=g++',
        "-DPython3_EXECUTABLE=$($python.Replace('\', '/'))", '-DBUILD_TESTING=OFF')
    Invoke-Checked $cmake @('--build', $folder, '--target', 'libs', 'relinker', '--parallel', "$Jobs")
    New-Item -ItemType Directory -Force $out | Out-Null
    Get-ChildItem -LiteralPath $out -File | Remove-Item
    Get-ChildItem -LiteralPath (Join-Path $folder 'core\libs\libs') -File | Where-Object { $_.Extension -in '.prx', '.dll' } | Copy-Item -Destination $out
    Copy-Item -LiteralPath (Join-Path $folder 'core\relinker\relinker.exe') $out
}

function Build-Launcher {
    # The .NET compiler looks for the linker of Visual Studio with vswhere.exe, and expects it in the PATH.
    $env:PATH = "$(Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer');$env:PATH"
    Invoke-Checked (Find-Program 'dotnet.exe' 'Install the .NET 8 SDK.') @('publish', (Join-Path $root 'Launcher\Astroport.csproj'), '-c', 'Release', '-r', 'win-x64', '-o', (Join-Path $root 'Build\launcher'))
}

function New-Package {
    $zip = $Official
    if (-not $zip) {
        $zip = Join-Path $Work 'AstroBotPC-AstroHybrid-1.2.41-Windows-x64.zip'
        if (-not (Test-Path -LiteralPath $zip)) {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            (New-Object Net.WebClient).DownloadFile('https://github.com/imnotsharingmyname/pcportastrobot/releases/download/v1.2.41/AstroBotPC-AstroHybrid-1.2.41-Windows-x64.zip', $zip)
        }
    }
    & (Join-Path $root 'Tools\release\stage_runtime.ps1') -Official $zip -Kyty (Join-Path $made 'kyty') -Prx (Join-Path $made 'prx') -KytySource $kyty -MinGW $MinGW
    & (Join-Path $root 'Tools\release\make_release.ps1')
}

$steps = [ordered]@{ sources = { Get-Sources }; kyty = { Build-Kyty }; anyps5 = { Build-AnyPS5 }; launcher = { Build-Launcher }; package = { New-Package } }
$chosen = @($steps.Keys | Where-Object { $Step -eq 'all' -or $Step -eq $_ })
Test-Needs $chosen
foreach ($name in $chosen) {
    Write-Host "== $name"
    $path = $env:PATH
    try { & $steps[$name] } finally { $env:PATH = $path }
}
