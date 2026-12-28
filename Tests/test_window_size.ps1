# Focused, headless checks of the Window size setting. No game, launcher window or GPU is started.
# The windowed-mode arithmetic and the contract of Source/kyty-hybrid/0098 (g++ -Werror, run). The launcher's side is
# checked by AstroHybrid.App.Tests (WindowSizeTests).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Tests\test_window_size.ps1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$patch = Get-ChildItem -LiteralPath (Join-Path $root 'Source\kyty-hybrid') -Filter '*window-size*.patch' -File | Select-Object -First 1
if (-not $patch) { throw 'The window size patch is missing from Source\kyty-hybrid.' }

$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
$work = $temp + 'astrohybrid-window-size-' + [Guid]::NewGuid().ToString('N')
$failed = $false

function Remove-WorkFolder {
    # Only the folder created above, inside the temp folder, is ever removed.
    $full = [IO.Path]::GetFullPath($work)
    if ($full.StartsWith($temp, [StringComparison]::OrdinalIgnoreCase) -and ($full.Substring($temp.Length) -like 'astrohybrid-window-size-*')) {
        for ($try = 0; $try -lt 12 -and (Test-Path -LiteralPath $full); $try++) {
            Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction SilentlyContinue
            if (Test-Path -LiteralPath $full) { Start-Sleep -Seconds 3 }
        }
    }
}

function Get-AddedFile([string]$PatchPath, [string]$RelativePath) {
    $lines = [IO.File]::ReadAllText($PatchPath).Replace("`r`n", "`n").Split("`n")
    $start = [Array]::IndexOf($lines, "diff --git a/$RelativePath b/$RelativePath")
    if ($start -lt 0) { throw "$RelativePath is not in the patch." }
    $body = New-Object System.Collections.Generic.List[string]
    $inHunk = $false
    for ($i = $start + 1; $i -lt $lines.Length; $i++) {
        $line = $lines[$i]
        if ($line.StartsWith('diff --git ')) { break }
        if ($line.StartsWith('@@')) { $inHunk = $true; continue }
        if ($inHunk -and $line.StartsWith('+')) { $body.Add($line.Substring(1)) }
    }
    return ($body -join "`n") + "`n"
}

try {
    New-Item -ItemType Directory -Force $work | Out-Null

    Write-Host '== native: windowFit.h from the patch, g++ -Werror'
    $gxx = $env:GXX
    if (-not $gxx) { $gxx = (Get-Command g++.exe -ErrorAction SilentlyContinue).Source }
    if (-not $gxx -and (Test-Path 'C:\msys64\mingw64\bin\g++.exe')) { $gxx = 'C:\msys64\mingw64\bin\g++.exe' }
    if (-not $gxx) { throw 'g++ was not found (set GXX).' }
    $native = Join-Path $work 'native'
    New-Item -ItemType Directory -Force $native | Out-Null
    [IO.File]::WriteAllText((Join-Path $native 'windowFit.h'), (Get-AddedFile $patch.FullName 'src/graphics/presentation/window/windowFit.h'))
    $exe = Join-Path $native 'window_fit_tests.exe'
    $source = Join-Path $root 'Tests\window_size\window_fit_tests.cpp'
    $compile = & $gxx -std=c++20 -Wall -Wextra -Wpedantic -Werror "-I$native" $source -o $exe 2>&1
    if ($LASTEXITCODE -ne 0) { $compile; throw 'The native test did not compile cleanly.' }
    $run = & $exe $patch.FullName 2>&1
    $run
    if ($LASTEXITCODE -ne 0) { $failed = $true }
}
finally {
    Remove-WorkFolder
}

if ($failed) { Write-Host 'FAILED'; exit 1 }
Write-Host 'OK'
