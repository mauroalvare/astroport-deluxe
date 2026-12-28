# Building on Windows

One script does everything, from the sources to the zip that players download:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\windows\build.ps1
```

It takes about an hour the first time on an eight-core processor, and about 25 GB in `C:\src`. For Linux, see [LINUX.md](LINUX.md).

## What it needs

| Program | Version | Where |
|---|---|---|
| Visual Studio 2022 Build Tools, with "Desktop development with C++" | 17.x | [visualstudio.microsoft.com](https://visualstudio.microsoft.com/downloads/) |
| .NET SDK | 8.0 | [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/8.0) |
| Python | 3.12 | [python.org](https://www.python.org/downloads/) |
| CMake and Ninja | 3.28 or newer, 1.12 or newer | [cmake.org](https://cmake.org/download/), [ninja-build.org](https://ninja-build.org/) |
| Git | any recent one | [git-scm.com](https://git-scm.com/downloads) |
| Vulkan SDK | 1.4.363 | [vulkan.lunarg.com](https://vulkan.lunarg.com/sdk/home) |
| LLVM | **22.1.8**, the `x86_64-pc-windows-msvc` archive | [llvm-project](https://github.com/llvm/llvm-project/releases/tag/llvmorg-22.1.8) |
| WinLibs GCC | **15.2.0**, posix-seh, UCRT, r7 | [winlibs_mingw](https://github.com/brechtsanders/winlibs_mingw/releases/tag/15.2.0posix-14.0.0-ucrt-r7) |

Extract LLVM to `C:\src\tools\llvm` and WinLibs to `C:\src\tools\mingw64`, or pass their `bin` folders with `-LLVM` and `-MinGW`.
Those two versions matter: the renderer is optimised with a profile that only the same LLVM can read, and the modules are compiled for
the libraries of that GCC.

You do not need the game to build. You need it to play.

## One step at a time

| `-Step` | What it leaves |
|---|---|
| `sources` | `C:\src\kyty` and `C:\src\anyps5`, patched, and the NVIDIA and AMD headers in `C:\src\sdks` |
| `kyty` | `C:\src\out\kyty\kyty_gpu.dll`, the renderer |
| `anyps5` | `C:\src\out\prx`, the system modules and `relinker.exe` |
| `launcher` | `Build\launcher\AstroHybrid.exe` |
| `package` | `Build\releases\Astroport-Deluxe-<version>-Windows-x64.zip` |

To work only on the launcher, `-Step launcher` is enough, or simply `dotnet build Launcher\Astroport.csproj`. Copy `AstroHybrid.exe` over the
one of an installation, or start it with `ASTROPORT_ROOT` set to the folder of one.

`package` takes the files that this project does not compile (NVIDIA DLSS and Streamline, AMD FSR, Intel XeSS and the Noto fonts) from the
public AstroHybrid 1.2.41 download, which it fetches and checks.

The folder names in `C:\src` end up inside the compiled files. That is why the default is not a folder with your name in it.

## Tests

```powershell
dotnet test Tests\AstroHybrid.App.Tests -c Release        # the launcher
dotnet test Tests\AstroHybrid.Linux.Tests -c Release      # what only the Linux launcher has
python Tools\launcher\texts.py                            # the ten languages have every text
python -m unittest discover -s Tests -p "test_*.py"       # the tools; some need the right to make symbolic links
powershell -NoProfile -ExecutionPolicy Bypass -File Tests\test_release_runtime.ps1   # the packaging checks
```

KytyPS5 and AnyPS5 bring their own suites: configure them with `-DBUILD_TESTING=ON` and use `ctest`. Some of KytyPS5's tests take from 13 to
31 GB of memory each, so do not run it with `-j`.

## Changing the renderer or the modules

The changes live as patches in `Source\kyty-hybrid` and `Source\anyps5`, applied in the order of their names. To add one, commit in
`C:\src\kyty` or `C:\src\anyps5`, export it with `git format-patch -1`, give it the next number and put it in its folder. The build
refuses a renderer whose source is not exactly the base plus the patches of this repository, so that every release can be traced.

`Tools\windows\pgo` has the profile the renderer is optimised with. A new one is only worth recording after large changes: build with
`-DKYTY_PGO_GENERATE=ON`, play with `KYTY_PGO_FILE=C:\profiles\%p.profraw`, and merge the files with `llvm-profdata`.
