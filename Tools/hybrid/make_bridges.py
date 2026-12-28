"""Makes libSceAgc.prx, libSceAgcDriver.prx and libSceVideoOut.prx: the bridges that hand the game's graphics to kyty_gpu.dll.

They have no code. Every export is forwarded by name to kyty_gpu.dll, and two HDR calls to astrohybrid_host.dll. AnyPS5 builds
modules with the same names; with those the game opens no window.

The bridges in the download are the ones of AstroHybrid 1.2.41 (Tools/release/stage_runtime.ps1). This script makes the same
ones from the patched KytyPS5 source.

Usage: python -I Tools/hybrid/make_bridges.py KYTY_SOURCE OUT [--llvm BIN]
"""

import argparse
import pathlib
import re
import subprocess
import tempfile

LIBRARIES = ("libSceAgc.prx", "libSceAgcDriver.prx", "libSceVideoOut.prx")
HOST_FORWARDS = {
    "libSceAgcDriver.prx": {
        "doCCHPPfxkI": "astrohybrid_host.AstroHybridHostHdr_nid_no_patch",
        "KMphJjTcNgk": "astrohybrid_host.AstroHybridNoteReportedToneMapPeak_nid_no_patch",
    },
}


def make_bridge(library, nids, out, llvm, work):
    empty, obj = work / "empty.c", work / "empty.obj"
    empty.write_text("int astrohybrid_shim;\n", encoding="ascii")
    subprocess.run([str(llvm / "clang-cl.exe"), "/nologo", "/c", f"/Fo{obj}", str(empty)], check=True)
    exports = [f'    "{nid}" = kyty_gpu.{nid}' for nid in nids]
    exports += [f'    "{nid}" = {target}' for nid, target in HOST_FORWARDS.get(library, {}).items()]
    definition = work / (library + ".def")
    definition.write_text("\n".join([f"LIBRARY {library}", "EXPORTS", *exports]) + "\n", encoding="ascii")
    subprocess.run([str(llvm / "lld-link.exe"), "/NOLOGO", "/DLL", "/NOENTRY", "/MACHINE:X64", f"/DEF:{definition}",
                    f"/OUT:{out / library}", f"/IMPLIB:{work / (library + '.lib')}", str(obj)], check=True)
    return len(exports)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("source", type=pathlib.Path)
    parser.add_argument("out", type=pathlib.Path)
    parser.add_argument("--llvm", type=pathlib.Path, default=pathlib.Path("C:/src/tools/llvm/bin"))
    args = parser.parse_args()
    text = (args.source / "src/hybrid/kytyGpuNids.inc").read_text(encoding="utf-8")
    rows = re.findall(r'^KYTY_GPU_NID\(\d+, "([^"]+)", "([^"]+)"', text, re.M)
    args.out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        for library in LIBRARIES:
            count = make_bridge(library, [nid for nid, owner in rows if owner == library], args.out, args.llvm, pathlib.Path(folder))
            print(f"{library}: {count} exports")
