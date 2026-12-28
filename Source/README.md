# Where every program in the download comes from

Astroport Deluxe joins two GPL-2.0 projects with the code in this repository. For each program file of the download, this page says the
exact public source it starts from and the patches on top. [BUILDING.md](../Docs/BUILDING.md) builds all of it with one script.

| In the download | Made from |
|---|---|
| `AstroHybrid.exe` | `Launcher/` and `AstroHybrid.App/` in this repository |
| `Build\RunHybrid\kyty_gpu.dll` | [KytyPS5](https://github.com/Jetsku/KytyPS5), tag `u59-windows-20261024-int21` (`744705ee1df4b0acb1af382ff5c32ca4a20aa5f7`), with `Source/kyty-hybrid/*.patch` |
| `Build\RunHybrid\libs\*.prx`, `astrohybrid_host.dll`, `tools\relinker.exe` | [AnyPS5](https://github.com/boykopovar/AnyPS5), commit `319621ba2e578bd053b0baba2877fe70520e0737`, with `Source/anyps5/*.patch` |
| `libSceAgc.prx`, `libSceAgcDriver.prx`, `libSceVideoOut.prx` | Bridges without code that pass the game's graphics to `kyty_gpu.dll`. `Tools/hybrid/make_bridges.py` makes them; the ones in the download are those of AstroHybrid 1.2.41, with the same exports |
| `nvngx_dlss.dll`, `nvngx_dlssg.dll`, `sl.*.dll`, `NvLowLatencyVk.dll` | NVIDIA's own files, unmodified: DLSS 310.9.16 and Streamline 2.14.16 |
| `amd_fidelityfx_*_vk.dll` | AMD's own signed files, unmodified: FidelityFX SDK 2.4.0 |
| `libxess.dll` | Intel's own file, unmodified: XeSS SDK 3.0.2 |
| `Build\RunHybrid\anyps5-fonts\*` | Noto fonts, unmodified |
| `av_libglesv2.dll`, `libHarfBuzzSharp.dll`, `libSkiaSharp.dll` | From the NuGet packages of Avalonia and SkiaSharp, unmodified |

The licence of each one is in the folder `licenses` of the download. The game's own program is not there: setup makes it on your PC from
your copy.

## The two patched trees

After applying the patches, `git rev-parse HEAD^{tree}` has to give:

| Project | Patches | Tree |
|---|---|---|
| KytyPS5 | 213 | `2f644b5d73202381d4bbb790d9a56b421948bb90` |
| AnyPS5 | 154 | `e1cae11109e0d22e297f40a6bcb7eaf7a26a4b81` |

By hand, which is what the `sources` step of the build does:

```sh
git clone https://github.com/Jetsku/KytyPS5.git kyty && cd kyty
git checkout 744705ee1df4b0acb1af382ff5c32ca4a20aa5f7
git am --3way --keep-cr ../astroport-deluxe/Source/kyty-hybrid/*.patch
git submodule update --init --recursive
```

Linux adds `Source/kyty-hybrid-linux` and `Source/anyps5-linux` on top.

Every patch keeps its author and explains what it changes and why. The AnyPS5 ones from `0060` to `0129` and from `0150` to `0159` are
commits taken from AnyPS5 itself, newer than the base; each names the one it comes from. Build all the modules together: some share
structures whose layout the patches change, so a module from another version must not be mixed in.

A build of the renderer leaves a record beside it, `.astrobot-kyty.json`, with the base, the patches, the compiler and the SHA-256 of the
result. `make_release.ps1` does not pack a renderer without a record that matches this repository.

## The other folders

| Folder | What it has |
|---|---|
| `game-patches` | The byte changes that setup makes to the player's own copy of the program: faster lighting, fixed resolutions, light exposure |
| `hybrid/cheats` | A copy of the cheats and the in-game menu, which are also in the KytyPS5 patches, for their tests |
| `pipeline-lists` | The shader combinations that preparation compiles. Only identifiers and settings: no code or shaders from the game |
| `fsr4` | Optional FSR 4 for Linux |
