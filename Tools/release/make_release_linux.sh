#!/usr/bin/env bash
# Makes the public download of Astroport Deluxe for Linux from a folder that already has what was built:
#
#   <stage>/AstroHybrid and its libraries            Tools/linux/publish-gui.sh <stage>
#   <stage>/Build/anyps5-hybrid/core/...             the relinker and the AnyPS5 modules
#   <stage>/Build/kyty-gpu/kyty_gpu.so               the renderer
#   <stage>/Build/fsr3/libamd_fidelityfx_fsr3_vk.so  FSR 3.1
#   <stage>/Tools/AnyPS5/{LICENSE,tools/unwrap_self.py}
#
# Usage: Tools/release/make_release_linux.sh <stage> [out]
# It leaves Astroport-Deluxe-<version>-Linux-x64.tar.gz and its .sha256 in <out> (Build/releases). Nothing of the game goes in.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
STAGE=$(cd "$1" && pwd)
OUT="${2:-$ROOT/Build/releases}"
VERSION=$(sed -n 's:.*<Version>\([0-9]*\.[0-9]*\.[0-9]*\)</Version>.*:\1:p' "$ROOT/Launcher/Astroport.csproj" | head -n 1)
test -n "$VERSION"
cd "$ROOT"

mkdir -p "$STAGE/Tools" "$STAGE/Docs" "$STAGE/licenses" "$STAGE/Build/RunHybrid/PipelineLists" "$OUT"
cp -a Tools/linux Tools/fsr3 Tools/fsr4 "$STAGE/Tools/"
cp -a Docs/LINUX.md "$STAGE/Docs/"
cp -a recomplauncher.json NOTICE "$STAGE/"
cp -a licenses/. "$STAGE/licenses/"
cp -a Launcher/Assets/Fonts/OFL-*.txt "$STAGE/licenses/"
cp -a Source/pipeline-lists/*.kyplst "$STAGE/Build/RunHybrid/PipelineLists/"
# The game writes prompts, notices and option labels in the console's system fonts (#507): the same 20 of Noto as on Windows.
bash Tools/linux/get-fonts.sh "$STAGE/Build/RunHybrid/anyps5-fonts" "$STAGE/licenses"
test "$(find "$STAGE/Build/RunHybrid/anyps5-fonts" -maxdepth 1 -type f \( -name '*.ttf' -o -name '*.ttc' \) | wc -l)" -ge 20

find "$STAGE" -name __pycache__ -type d -prune -exec rm -rf {} +
find "$STAGE/Tools" -type f \( -name '*.sh' -o -name '*.py' \) -exec chmod +x {} +
chmod +x "$STAGE/AstroHybrid" "$STAGE/Build/anyps5-hybrid/core/relinker/relinker"

for file in AstroHybrid astroport.png libSkiaSharp.so libHarfBuzzSharp.so \
            Build/kyty-gpu/kyty_gpu.so Build/fsr3/libamd_fidelityfx_fsr3_vk.so \
            Build/anyps5-hybrid/core/libs/libs/libkernel.prx Build/anyps5-hybrid/core/libs/libs/libc.prx \
            Build/anyps5-hybrid/core/libs/libs/libAstroHybridHost.prx \
            Tools/AnyPS5/LICENSE Tools/AnyPS5/tools/unwrap_self.py licenses/FidelityFX-SDK.license.txt; do
  test -s "$STAGE/$file" || { echo "missing in the package: $file" >&2; exit 1; }
done
if (cd "$STAGE" && find . -name eboot.bin -o -name 'AstroBot*' -o -name '_sd_mem' -o -name 'astrohybrid-settings.json') | grep .; then
  echo "game or session files found in the release" >&2
  exit 1
fi

# What the package has, so that the next version can take away what it no longer has (UpdateService.Apply).
rm -f "$STAGE/package.txt"
FILES=$(cd "$STAGE" && find . -type f | sed 's:^\./::' | LC_ALL=C sort)
printf 'Astroport Deluxe %s\n%s\npackage.txt\n' "$VERSION" "$FILES" > "$STAGE/package.txt"

NAME="Astroport-Deluxe-$VERSION-Linux-x64.tar.gz"
tail -n +2 "$STAGE/package.txt" | tar -C "$STAGE" --owner=0 --group=0 -czf "$OUT/$NAME" -T -
(cd "$OUT" && sha256sum "$NAME" > "$NAME.sha256")
ls -lh "$OUT/$NAME"
cat "$OUT/$NAME.sha256"
