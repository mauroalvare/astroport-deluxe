#!/usr/bin/env bash
# Publish the launcher for Linux under dist/launcher: one native program and the two libraries that draw it.
# It needs the .NET 8 SDK, clang and the zlib headers (zlib1g-dev on Ubuntu, zlib on Arch, zlib-devel on Fedora).
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
OUT="${1:-$ROOT/dist/launcher}"

dotnet publish "$ROOT/Launcher/Astroport.csproj" -c Release -r linux-x64 -p:DebugSymbols=false -o "$OUT"
cp "$ROOT/Launcher/Assets/Logo/astroport.png" "$OUT/"
echo "published $OUT"
