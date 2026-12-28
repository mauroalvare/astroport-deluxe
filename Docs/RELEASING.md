# Publishing a version

Every installed launcher looks at the releases of `mauroalvare/astroport-deluxe` when it opens. A new version is downloaded in the
background, checked against its SHA-256 and put in place when the launcher closes. Nobody has to do anything, so a release reaches
players as soon as it is published: test the package first.

## What the launcher expects

- **Tag**: `v` and three numbers, `v1.0.1`. The same version as in `Launcher/Astroport.csproj`.
- **Windows package**: `Astroport-Deluxe-1.0.1-Windows-x64.zip`, under 2 GB, with the files at its root and `package.txt` among them.
- **Linux package**: `Astroport-Deluxe-1.0.1-Linux-x64.tar.gz`.
- **Checksums**: each package with its `.sha256` beside it. GitHub's own digest is used first; the file covers the case where its API is
  over the limit for a shared connection.
- **Pre-releases** reach only the players who already use one. Drafts are never seen.

`package.txt` has the version in the first line and then every file of the package. With it the next version takes away what it no longer
has. A package whose version is not the one of its release, or that brings a save, settings or game files, is refused.

## Making the Windows package

1. Raise `<Version>` in `Launcher/Astroport.csproj`, and write what is new in `CHANGELOG.md` and in the page About.
2. Build the renderer (`kyty_gpu.dll`) and the AnyPS5 modules, if they changed. See `Source/README.md`.
3. Publish the launcher, put the runtime together and pack:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\windows\build.ps1 -Step launcher
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\release\stage_runtime.ps1 -Official <1.2.41 zip> -Kyty <folder> -Prx <folder> -KytySource <folder> -MinGW <folder>
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\release\make_release.ps1
```

`make_release.ps1` refuses a `kyty_gpu.dll` built from another patch series, a launcher of another version, and anything that comes from
a game copy or from a play session. It leaves the zip and its `.sha256` in `Build\releases`.

## Making the Linux package

Run the workflow **Linux** by hand with "package" on. It builds the renderer, the modules, FSR 3.1 and the native launcher, puts them
together with `Tools/release/make_release_linux.sh`, tries the result on a clean folder, and attaches it to the release named in
`release_tag`.

## Before publishing

- Install the zip in an empty folder, prepare the game, play and close.
- Extract it over a copy of the version before: progress, settings and shaders have to stay.
- The workflows **Windows** and **Linux** have to pass. Here: `dotnet test Tests/AstroHybrid.App.Tests -c Release` and
  `dotnet test Tests/AstroHybrid.Linux.Tests -c Release`.

## Publishing

```powershell
gh release create v1.0.1 --repo mauroalvare/astroport-deluxe --title "Astroport Deluxe 1.0.1" --notes-file notes.md Build\releases\Astroport-Deluxe-1.0.1-Windows-x64.zip Build\releases\Astroport-Deluxe-1.0.1-Windows-x64.zip.sha256
```

Add `--prerelease` while there is something important left to try, and a `SHA256SUMS` with the line of every package: the README sends
people there.

The first lines of the notes are shown in the launcher, so start with what the player will notice.

If a version turns out to be bad, publish a higher one that fixes it: installed launchers never go back by themselves. Players can
choose an earlier version in Installation.
