#!/usr/bin/env bash
# Build the launcher (if needed) and start it on this source tree. It needs only the .NET 8 SDK.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
OUTPUT="$ROOT/dist/launcher-dev/AstroHybrid"

if [ ! -f "$OUTPUT" ]; then
  dotnet build "$ROOT/Launcher/Astroport.csproj" -c Release -r linux-x64 -p:PublishAot=false -o "$(dirname "$OUTPUT")"
fi
exec "$OUTPUT" "$@"
