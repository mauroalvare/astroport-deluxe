# Writes what an earlier launcher gives the game for many different settings. The tests compare the new launcher with it.
#   powershell -File Tools/launcher/old-variables.ps1 -Launcher <AstroHybrid.exe of that version> -Out <file.json>
param([Parameter(Mandatory)][string]$Launcher, [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = 'Stop'
$base = $null
$any = [Reflection.BindingFlags]'Instance,Static,Public,NonPublic'
Get-ChildItem Env: | Where-Object Name -match '^(ASTROHYBRID|KYTY|ANYPS5|DLSS)' | ForEach-Object { Remove-Item "Env:$($_.Name)" }
# The program's own libraries, whatever version each one asks for: PowerShell does not read its .config.
Add-Type 'using System; using System.IO; using System.Reflection; public static class Beside { public static void Use(string folder) { AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var name = new AssemblyName(e.Name).Name; foreach (var place in new[] { folder, Path.Combine(folder, "lib") }) { var file = Path.Combine(place, name + ".dll"); if (File.Exists(file)) return Assembly.LoadFrom(file); } return null; }; } }'
[Beside]::Use((Split-Path $Launcher))
$app = [Reflection.Assembly]::LoadFrom($Launcher)
$settingsType = $app.GetType('AstroHybrid.App.Models.AppSettings'); $managerType = $app.GetType('AstroHybrid.App.Services.SettingsManager'); $serviceType = $app.GetType('AstroHybrid.App.Services.LauncherService')
$build = $serviceType.GetMethods($any) | Where-Object Name -eq 'BuildEnvironmentVariables' | Select-Object -First 1
$probe = $serviceType.GetProperty('HdrDisplayProbe', $any)

function New-Of([Type]$type, [string]$root) { [Activator]::CreateInstance($type, [object[]]@($root.ToString())) }

function Read-Case([hashtable]$change, [string]$card, [string]$maker) {
    $root = Join-Path ([IO.Path]::GetTempPath()) ('astroport-old-' + [guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory((Join-Path $root 'Build\RunHybrid'))
    # The game's executables, only by name: the launcher chooses among the ones it finds.
    foreach ($light in '', '-NonRT') { foreach ($wide in '', '-Ultrawide', '-SuperUltrawide') { foreach ($soft in '', '-SoftAssert') { if ($light -or -not $soft) { [IO.File]::WriteAllBytes((Join-Path $root "Build\RunHybrid\AstroBot$light$wide$soft.exe"), [byte[]]@(0xC3)) } } } }
    try {
        $settings = [Activator]::CreateInstance($settingsType)
        foreach ($name in $change.Keys) { $p = $settingsType.GetProperty($name); if (-not $p) { continue }; $p.SetValue($settings, $(if ($p.PropertyType -eq [Nullable[bool]]) { [bool]$change[$name] } else { $change[$name] -as $p.PropertyType })) }
        [void]$managerType.GetMethod('Save').Invoke((New-Of $managerType $root), @($settings))
        $saved = [IO.File]::ReadAllText((Join-Path $root 'Build\astrohybrid-settings.json'))
        $settings = $managerType.GetMethod('Load').Invoke((New-Of $managerType $root), @())
        [void]$managerType.GetMethod('Save').Invoke((New-Of $managerType $root), @($settings))
        $kept = [IO.File]::ReadAllText((Join-Path $root 'Build\astrohybrid-settings.json'))
        $service = New-Of $serviceType $root
        if ($probe) { $probe.SetValue($service, ({ $null } -as $probe.PropertyType)) }
        $all = [ordered]@{}
        try { $variables = $build.Invoke($service, @($settings, $card, $maker)) }
        catch { $all['error'] = $_.Exception.GetBaseException().Message.Replace($root, '{root}'); $variables = @{} }
        foreach ($key in ($variables.Keys | Sort-Object { $_ } -CaseSensitive)) { $all[$key] = ([string]$variables[$key]).Replace($root, '{root}') }
        [pscustomobject]@{ saved = $saved; kept = $kept; variables = $all }
    } finally { [IO.Directory]::Delete($root, $true) }
}

$cards = @(@('NVIDIA GeForce RTX 5070 Ti', 'NVIDIA'), @('AMD Radeon RX 7800 XT', 'AMD'), @('Intel(R) Arc(TM) B580 Graphics', 'Intel'))
$changes = [Collections.Generic.List[hashtable]]::new(); $changes.Add(@{})
$default = [Activator]::CreateInstance($settingsType)
$ranges = @{ Lighting = 0..6; Fps = 0..12; Size = 0..12; WindowSize = 0..6; PresentFilter = 0..3; UltrawideSideFill = 0..2; Speed = 0..6; Overlay = 0..4; Upscale = 0..4; FrameGenMode = 0..5; RenderScalePercent = 50, 67, 75, 100, 150; FrameGenTarget = 0..6; DlssQuality = 0..6; DlssPreset = 0..7; FsrVersion = 0..3; FsrSharpnessPercent = 0, 40, 100; Controller = 0..4; ControllerPrompts = 0..1; Rumble = 0..4; RumblePercent = -1, 0, 35, 70, 150; TiltStrength = 0, 50, 150; DualSenseSpeakerVolume = 0, 45; TriggerStrength = 0, 33, 66; Language = -1..30; HdrMode = 0..3; HdrPeak = 0, 600, 1300; HdrFullFrame = 0, 250; HdrPaperWhite = 120, 300; Gpu = -1..2; ShaderPrepMode = 0..3; CpPriority = 0..2; TrophyNotificationDuration = 0..12; TrophyNotificationSize = 0..4; TrophyNotificationVolume = 0, 40, 100 }
foreach ($p in $settingsType.GetProperties()) {
    if (-not $p.CanWrite -or $p.Name -in 'FpsVersion', 'FirstRunComplete', 'AutoCheckUpdates', 'ApplyBestOnStart') { continue }
    $values = if ($p.PropertyType -eq [bool]) { -not $p.GetValue($default) } elseif ($p.PropertyType -eq [Nullable[bool]]) { $true, $false } elseif ($ranges.ContainsKey($p.Name)) { $ranges[$p.Name] } elseif ($p.Name -like 'Cheat*') { 0..4 } else { switch ($p.Name) {
        MouseSensitivity { 0.5, 2.5 } HdrBlack { 0.0, 0.005 } Priority { 'normal', 'abovenormal', 'high' } ControlCentreKey { 'Home', 'F12', 'Insert' } ControlCentreButton { 'touchpad', 'back', 'start' } TrophyNotificationPosition { 'top_left', 'top_center', 'bottom_left', 'bottom_right' } } }
    foreach ($v in $values) { $changes.Add(@{ $p.Name = $v }) }
}
# What people really combine.
$changes.Add(@{ Upscale = 1; DlssQuality = 0; FrameGenMode = 2; LowLatency = $true; Fps = 5; Size = 9; Ultrawide = $true }); $changes.Add(@{ Upscale = 1; DlssQuality = 3; DlssPreset = 4; Lighting = 1; VSync = $false; Fps = 6 })
$changes.Add(@{ Upscale = 2; FsrFrameGen = $true; FsrSharpnessPercent = 60; Fps = 4 }); $changes.Add(@{ Upscale = 3; Lighting = 2; Size = 4; Fps = 3 }); $changes.Add(@{ Fixed1080p = $true; Lighting = 2; Upscale = 1 })
$changes.Add(@{ Fixed4K = $true; Size = 4; Upscale = 1 }); $changes.Add(@{ FrameGenMode = 3; FsrFrameGen = $true; Upscale = 1; VSync = $true; StrictVSync = $true }); $changes.Add(@{ Fullscreen = $false; WindowSize = 3; Size = 2 }); $changes.Add(@{ SkipIntro = $true; SkipToTitle = $true }); $changes.Add(@{ UpscaleAuto = $true; FrameGenAuto = $true })

# The first case is written whole, and the others only where they differ from it.
function Difference($from, $to) {
    $other = [ordered]@{}
    foreach ($k in $to.Keys) { if (-not $from.Contains($k) -or ($from[$k] | ConvertTo-Json -Compress) -cne ($to[$k] | ConvertTo-Json -Compress)) { $other[$k] = $to[$k] } }
    foreach ($k in $from.Keys) { if (-not $to.Contains($k)) { $other[$k] = $null } }
    $other
}
function Read-Saved([string]$json) { $all = [ordered]@{}; ($json | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $all[$_.Name] = $_.Value }; $all }

$cases = foreach ($card in 0..2) {
    foreach ($change in $changes) {
        if ($card -gt 0 -and $change.Count -eq 1 -and @($change.Keys)[0] -notmatch 'Upscale|FrameGen|Dlss|Fsr|LowLatency|Lighting|Fixed|Render|Shader|Staging') { continue }
        $one = Read-Case $change $cards[$card][0] $cards[$card][1]
        $saved = Read-Saved $one.saved
        $kept = Difference $saved (Read-Saved $one.kept)
        if ($null -eq $base) { $base = $one.variables; $plain = $saved; $variables = $base; $settings = $plain }
        elseif ($one.variables.Contains('error')) { $variables = @{ error = $one.variables['error'] }; $settings = Difference $plain $saved }
        else { $variables = Difference $base $one.variables; $settings = Difference $plain $saved }
        [pscustomobject]@{ card = $cards[$card][0]; maker = $cards[$card][1]; settings = $settings; kept = $kept; variables = $variables }
    }
}
[IO.File]::WriteAllText($Out, "[`n" + (($cases | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 6 }) -join ",`n") + "`n]`n", [Text.UTF8Encoding]::new($false))
"$(@($cases).Count) cases"
