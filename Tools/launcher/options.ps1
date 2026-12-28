# Writes Docs/OPTIONS.md with the words of the launcher (Launcher/Ui/Reference.cs). Run it after changing an option.
# -Install: a folder with the whole download, because the launcher only offers what is there (Intel XeSS, for one).
param([Parameter(Mandatory)][string]$Install)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$out = Join-Path $root 'Build\options'
dotnet build (Join-Path $root 'Launcher\Astroport.csproj') -c Release -p:Shots=true -v q -o $out
if ($LASTEXITCODE) { throw 'the launcher did not build' }
New-Item -ItemType Directory -Force "$out\shots" | Out-Null
$env:ASTROPORT_ROOT = $Install; $env:ASTROPORT_SHOTS = "$out\shots"
$env:ASTROPORT_SCRIPT = "wait 1500; lang en; wait 300; options $(Join-Path $root 'Docs\OPTIONS.md'); quit"
Start-Process -Wait (Join-Path $out 'AstroHybrid.exe')
Get-Content (Join-Path $out 'shots\log.txt')
