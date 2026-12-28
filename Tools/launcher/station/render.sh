#!/bin/bash
# render.sh <out dir> "w=1300&h=700&spp=24&..." : path traces the station and saves body.webp and lights.webp.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"
edge="${BROWSER_EXE:-/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe}"
profile="$(cygpath -w "$1")\\profile"
"$edge" --headless=new --use-angle=d3d11 --ignore-gpu-blocklist --disable-gpu-watchdog --user-data-dir="$profile" --virtual-time-budget=60000 --timeout=170000 --dump-dom "file:///$(cygpath -m "$here/station.html")#$2" 2>/dev/null > "$1/dom.html"
python - "$1" <<'PY'
import base64, re, sys
d = sys.argv[1]; s = open(d + "/dom.html", encoding="utf-8").read()
info = re.search(r'<pre id="info">(.*?)</pre>', s, re.S); print(info.group(1)[:1500] if info else "no result")
for k in ("body", "lights"):
    m = re.search(r'<pre id="%s">data:image/webp;base64,(.*?)</pre>' % k, s, re.S)
    if m: open(f"{d}/{k}.webp", "wb").write(base64.b64decode(m.group(1)))
PY
rm -rf "$1/dom.html" "$1/profile"
