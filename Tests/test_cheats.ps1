$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$TestExe = $null
$GameExe = Join-Path $RepoRoot 'Build\RunHybrid\AstroBot.exe'
$CppTest = Join-Path $PSScriptRoot 'cheats_tests.cpp'
$CSharpProject = Join-Path $PSScriptRoot 'Cheats.Tests\Cheats.Tests.csproj'

# Everything this script builds, installs or locks lives in one fresh directory under the system temp
# directory, never in the repository; only that directory is ever removed.
$TempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/')
$TempDir = Join-Path $TempRoot ('astro-cheat-tests-' + [guid]::NewGuid().ToString('N'))
function Assert-TestPath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'empty test path' }
    $full = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $repo = [IO.Path]::GetFullPath($RepoRoot).TrimEnd('\', '/')
    if ($full -ne $TempDir -and -not $full.StartsWith($TempDir + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "refusing a test path outside $TempDir`: $full"
    }
    if ($full -eq $repo -or $full.StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $repo.StartsWith($full + '\', [StringComparison]::OrdinalIgnoreCase) -or $full -eq $TempRoot -or
        (Split-Path -Leaf $TempDir) -notmatch '^astro-cheat-tests-[0-9a-f]{32}$') {
        throw "refusing an unsafe test path: $full"
    }
    return $full
}
function Remove-TestDir {
    if ($TempDir -and (Test-Path -LiteralPath $TempDir)) { Remove-Item -LiteralPath (Assert-TestPath $TempDir) -Recurse -Force }
}
# A trap covers the whole script, including errors raised before Remove-TestDir is defined.
trap {
    if (Get-Command Remove-TestDir -CommandType Function -ErrorAction SilentlyContinue) { Remove-TestDir }
    break
}
New-Item -ItemType Directory (Assert-TestPath $TempDir) | Out-Null
$TestExe = Join-Path $TempDir 'cheats_tests.exe'

$gpp = $null
foreach ($candidate in @((Join-Path $RepoRoot 'Tools\winlibs\mingw64\bin\g++.exe'),
                         'C:\msys64\mingw64\bin\g++.exe')) {
    if (Test-Path -LiteralPath $candidate) {
        $gpp = $candidate
        break
    }
}
if (-not $gpp) {
    $command = Get-Command 'g++.exe' -ErrorAction SilentlyContinue
    if ($command) { $gpp = $command.Source }
}
if (-not $gpp) {
    throw 'g++ was not found; the native cheat tests need a C++20 compiler.'
}

# MinGW GCC 15.2 stops with an internal error (choose_baseaddr) after the runtime's sysv_abi handlers unless
# the x64 ABI's 16-byte entry alignment is stated.
$cxxFlags = @('-std=c++20', '-O2', '-Wall', '-Wextra', '-Werror', '-static', '-mincoming-stack-boundary=4',
              '-I', (Join-Path $RepoRoot 'Source'), '-I', $PSScriptRoot)
$runtimeCpp = Join-Path $RepoRoot 'Source\hybrid\cheats\astroCheatRuntime.cpp'
$builds = @('PPSA21567', 'PPSA21564')

function Invoke-HeadlessTest([string]$Exe, [string]$Build, [string]$Name, [string[]]$Extra = @()) {
    $label = (@($Build) + $Extra) -join '-'
    $log = Join-Path $TempDir "$Name-$label.log"
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'SilentlyContinue'
    try {
        & $Exe $Build @Extra 2>$log | ForEach-Object { Write-Host $_ }
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0) {
        Get-Content -LiteralPath $log -ErrorAction SilentlyContinue | Select-Object -Last 20 | ForEach-Object { Write-Host $_ }
        throw "$Name failed for $label"
    }
}

Write-Host '==> Runtime initialization tests'
$runtimeTest = Join-Path $TempDir 'runtime_tests.exe'
# vq_probe.h counts the runtime's memory queries from outside it, for the idle and active-cost checks.
& $gpp @cxxFlags -include (Join-Path $PSScriptRoot 'vq_probe.h') (Join-Path $PSScriptRoot 'runtime_tests.cpp') $runtimeCpp -o $runtimeTest
if ($LASTEXITCODE -ne 0) { throw 'runtime test compilation failed' }
foreach ($build in $builds) {
    Invoke-HeadlessTest $runtimeTest $build 'runtime tests'
    Invoke-HeadlessTest $runtimeTest $build 'runtime tests' @('idle')
}

Write-Host '==> Detour stubs under the host arena'
$hostTest = Join-Path $TempDir 'detour_host_tests.exe'
& $gpp @cxxFlags (Join-Path $PSScriptRoot 'detour_host_tests.cpp') $runtimeCpp -o $hostTest
if ($LASTEXITCODE -ne 0) { throw 'detour host test compilation failed' }
foreach ($build in $builds) { Invoke-HeadlessTest $hostTest $build 'detour host tests' }

Write-Host '==> Native cheat tests'
& $gpp @cxxFlags $CppTest -o $TestExe
if ($LASTEXITCODE -ne 0) { throw 'native cheat test compilation failed' }

# The executables to check: the installed ones, and any relinked fixtures (PE or ELF) named by
# ASTROHYBRID_CHEAT_FIXTURES, a directory outside the repository.
$nativeArgs = @()
if (Test-Path -LiteralPath $GameExe) {
    $nativeArgs = @(Get-ChildItem -LiteralPath (Split-Path -Parent $GameExe) -Filter 'AstroBot*.exe' -File |
        Sort-Object Name | ForEach-Object { $_.FullName })
}
if ($env:ASTROHYBRID_CHEAT_FIXTURES) {
    if (-not (Test-Path -LiteralPath $env:ASTROHYBRID_CHEAT_FIXTURES -PathType Container)) {
        throw "ASTROHYBRID_CHEAT_FIXTURES is not a directory: $env:ASTROHYBRID_CHEAT_FIXTURES"
    }
    $nativeArgs += @(Get-ChildItem -LiteralPath $env:ASTROHYBRID_CHEAT_FIXTURES -Recurse -File |
        Where-Object { $_.Name -eq 'AstroBot' -or $_.Name -like 'AstroBot*.exe' } | Sort-Object FullName | ForEach-Object { $_.FullName })
}
$nativeOutput = & $TestExe @nativeArgs 2>&1
$nativeOutput | Where-Object { $_ -notmatch '^PARITY\|' } | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) { throw 'native cheat tests failed' }

Write-Host '==> No temporary diagnostics'
$diagnosticFiles = @(Get-ChildItem -LiteralPath (Join-Path $RepoRoot 'Source\hybrid\cheats') -File) +
    @(Get-Item -LiteralPath (Join-Path $RepoRoot 'Source\kyty-hybrid\0101-feat-hybrid-gameplay-cheats-and-f10-menu.patch'),
        (Join-Path $RepoRoot 'Source\kyty-hybrid\0401-timer-and-one-hit-kill-cheats.patch'),
        (Join-Path $RepoRoot 'AstroHybrid.App\Services\LauncherService.cs'),
        (Join-Path $RepoRoot 'Docs\CHEATS.md'))
foreach ($file in $diagnosticFiles) {
    if (Select-String -LiteralPath $file.FullName -Pattern 'DEBUG_SAULO' -Quiet) { throw "$($file.Name) still has DEBUG_SAULO diagnostics" }
}
Write-Host '  [ok] no DEBUG_SAULO diagnostics in the runtime, menu, patch, launcher or docs'

$dotnet = Get-Command 'dotnet.exe' -ErrorAction SilentlyContinue
if (-not $dotnet) { throw 'dotnet was not found; the comparison with the launcher needs the .NET SDK.' }
$launcherOutput = & $dotnet run --project $CSharpProject -c Release 2>&1
if ($LASTEXITCODE -ne 0) { throw 'the list of the launcher could not be read' }

Write-Host '==> Launcher/native registry parity'
$nativeParity = @($nativeOutput | Where-Object { $_ -match '^PARITY\|' })
$launcherParity = @($launcherOutput | Where-Object { $_ -match '^PARITY\|' })
if ($nativeParity.Count -ne 12) { throw "expected 12 native PARITY rows, got $($nativeParity.Count)" }
if ($launcherParity.Count -ne 12) { throw "expected 12 launcher PARITY rows, got $($launcherParity.Count)" }
for ($i = 0; $i -lt 12; $i++) {
    if ($nativeParity[$i] -ne $launcherParity[$i]) {
        throw "registry mismatch at row $i`n  native:   $($nativeParity[$i])`n  launcher: $($launcherParity[$i])"
    }
}

Write-Host '==> Static build evidence'
if ($nativeArgs.Count -gt 0) {
    $validated = @($nativeOutput -match '^STATIC ').Count
    if ($validated -ne $nativeArgs.Count) { throw "the native test validated $validated of $($nativeArgs.Count) game images" }
    $nativeOutput -match '^MATRIX\|' | ForEach-Object { Write-Host "  $_" }
    Write-Host "  [ok] layout, signatures, globals, detour windows and vtables match their build's profile in $validated executable(s)"
} else {
    Write-Warning "no game image found: $GameExe, and ASTROHYBRID_CHEAT_FIXTURES is not set (static checks skipped)"
}

Remove-TestDir
Write-Host 'All cheat tests passed'
exit 0
