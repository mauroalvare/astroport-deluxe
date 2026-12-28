<p align="center"><img src="Launcher/Assets/Logo/astroport.svg" width="112" alt=""></p>
<h1 align="center">Astroport Deluxe</h1>
<p align="center">An unofficial PC port of <b>Astro Bot</b>, for Windows and Linux. You need your own copy of the game.</p>
<p align="center"><b><a href="https://github.com/mauroalvare/astroport-deluxe/releases">Download</a></b> &nbsp;·&nbsp; <a href="https://mauroalvare.github.io/astroport-deluxe/">Web page</a> &nbsp;·&nbsp; <a href="Docs/README.md">Guides</a> &nbsp;·&nbsp; <a href="CHANGELOG.md">Changes</a></p>

![Astro running through Sky Garden, played with this version](Docs/images/sky-garden.webp)

The program of the game runs directly on your processor. What it asks of the console (graphics, sound, controller, files) is translated for
the PC. Astroport Deluxe starts from [AstroHybrid 1.2.41](https://github.com/imnotsharingmyname/pcportastrobot) and adds speed, fixes, HDR
and a launcher made from scratch. It is an independent project: it has no relation with Sony, Team ASOBI or the original repository.

## Compared with AstroHybrid 1.2.41

| | AstroHybrid 1.2.41 | Astroport Deluxe |
|---|---|---|
| Sky Garden, average | 53 FPS, drawn at 1920 × 1080 | **61 FPS**, drawn at 3440 × 1440 |
| Hoover, average | 63 FPS, drawn at up to 3840 × 2160 | **89 FPS**, drawn at 3440 × 1440 |
| Turning the camera in Sky Garden, slowest moments (1 % low) | 35 FPS | **43 FPS** |
| Arriving at Sky Garden | stops for almost 3 seconds | stops for 1 second the first time, for less than half after that |
| The volcano at 30 FPS | throws Astro too short to get across | works at any number of FPS |
| HDR | no | with its own calibration |
| Scenes with black sides in 21:9 and 32:9 | yes | they fill the screen |
| Settings for the detail of the scenery | none | twelve |
| Launcher | in English | in ten languages, also with a controller |
| New versions | you press a button | they install themselves |

Measured on a Ryzen 7 9700X with a GeForce RTX 5070 Ti at 3.2 GHz, set to 3440 × 1440 in both, with ray tracing, DLAA and no FPS limit:
1.2.41 changes the resolution by itself. With the card at 2.6 GHz the gain is smaller, from 53 to 55 FPS in Sky Garden and from 70 to 75 in
Hoover. An average of 60 is not a steady 60: the FPS limit starts at 30, which is what held in 83 of the 85 levels measured.
[All the numbers](Docs/PERFORMANCE.md).

## Pictures

| ![Hoover](Docs/images/hoover.webp) | ![The galaxy map](Docs/images/galaxy.webp) |
|---|---|
| ![Az-Tech Trail](Docs/images/az-tech.webp) | ![Creamy Canyon](Docs/images/creamy-canyon.webp) |

The launcher says what each option does, what it costs and which one suits your PC. While it prepares the shaders, the eclipse is the
progress bar.

| ![The Graphics page](Docs/images/launcher-graphics.webp) | ![Preparing the shaders](Docs/images/launcher-shaders.webp) |
|---|---|

## Installing

1. **[Download](https://github.com/mauroalvare/astroport-deluxe/releases) the .zip and extract it** in a folder of your own, not inside
   Program Files. It needs 5 GB free.
2. **Open `AstroHybrid.exe`.** Windows may warn that it does not know the program, because it is not signed: choose **More info**, then
   **Run anyway**. You can compare the file you downloaded with `SHA256SUMS`, next to it.
3. **Choose your copy of the game**: the folder that has `eboot.bin`, or a `.zar` file. The launcher checks it and prepares the game in about
   two minutes. It never changes your copy.
4. **Press Play.** The first time, the shaders are prepared: two minutes more. After that, the game opens in a few seconds.

**If you have AstroHybrid**, extract this version over its folder and accept replacing the files. Your progress, settings and shaders stay.

**On Linux**, extract the `.tar.gz` and open `AstroHybrid`. The [Linux guide](Docs/LINUX.md) has what each distribution needs.

**Updates** are downloaded while you use the launcher, checked, and installed when you close it. In **Installation** you can choose to only be
told, or go back to an earlier version.

## Requirements

| | Minimum | Recommended |
|---|---|---|
| System | Windows 10 or Linux, 64-bit | Windows 11 |
| Processor | 6 cores: Ryzen 5 5600, Core i5-12400 | 8 cores: Ryzen 7 7700X, Core i7-13700K |
| Graphics | 8 GB with Vulkan 1.3: RTX 3060, RX 6600 XT | GeForce RTX with 12 GB or more |
| Memory | 16 GB | 32 GB |
| Disk | 5 GB, besides your copy | the same, on an SSD |

The game has to be **PPSA21567, version 01.019**. Others are accepted, but they were not tested. The minimum comes from the original project:
here it could only be measured on one PC.

DLSS works on every GeForce RTX, and its frame generation from the RTX 40 on. FSR works on any card, and XeSS on the Intel ones.

## Known problems

- **Crash Site at night**, with a nearly complete save, does not hold 30 FPS with DLAA at 3440 × 1440 on a 16 GB card, and stops for up to
  1.2 seconds. With DLSS Quality it holds.
- **AMD and Intel cards, cards with less than 16 GB and playing on Linux** could not be tested. If you try them,
  [tell how it went](https://github.com/mauroalvare/astroport-deluxe/issues/new/choose).
- With NVIDIA's frame generation, VSync does nothing and the picture may break in horizontal strips. Rarely, turning it on closes the game.
- Without preparing the shaders, the first visit to each level stops for several seconds.
- One of the last fights closed the game once in five tries.
- On 32:9 screens, three scenes are cut at the sides, and a thin line may show at the edges.
- DLAA does nothing with the internal resolution fixed at 1080p.
- The game in a `.pkg` cannot be read: use the folder or a `.zar`.

If something else fails, open **Installation** in the launcher, choose **Save a report** and attach it to an
[issue](https://github.com/mauroalvare/astroport-deluxe/issues/new/choose). It has no personal data.

## Building

[Docs/BUILDING.md](Docs/BUILDING.md) goes from a clean clone to the package. The launcher alone only needs the .NET 8 SDK and the
Visual Studio 2022 Build Tools with C++:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\windows\build.ps1 launcher
```

[Source/README.md](Source/README.md) has the exact source of every program in the download: the commits of KytyPS5 and AnyPS5 and the patches
applied to them. [CONTRIBUTING.md](CONTRIBUTING.md) tells how to propose a change.

## Credits

Astroport Deluxe is based on **[AstroHybrid](https://github.com/imnotsharingmyname/pcportastrobot)**, by imnotsharingmyname and its
contributors. If this is useful to you, [support its author](https://ko-fi.com/justhappyguy).

The engines are **[KytyPS5](https://github.com/Jetsku/KytyPS5)**, which draws, and **[AnyPS5](https://github.com/boykopovar/AnyPS5)**, which
stands in for the console's system. Both are under the GPL-2.0.

This version adds work by:

| | |
|---|---|
| [LLMLevi](https://github.com/LLMLevi) | FSR options, AMD frame generation, keeping the shaders |
| [ODevStudio](https://github.com/ODevStudio) | keeping the shaders across driver updates, volume of the DualSense speaker |
| [Randomgamerw](https://github.com/Randomgamerw) | physics fixes, the twelve settings for the scenery |
| [saulob](https://github.com/saulob) | four cheats |
| [Majed-allababedi](https://github.com/Majed-allababedi) | Arabic text |
| [xXJSONDeruloXx](https://github.com/xXJSONDeruloXx) | a crash with many characters on screen |
| [innateessence](https://github.com/innateessence) | tools for testing levels |
| [GrimacingSoftly](https://github.com/GrimacingSoftly) | fewer stutters |
| [Xarishark](https://github.com/Xarishark) | RecompLauncher support |

[NOTICE](NOTICE) has the rest, and the history of the repository keeps the author of every change.

## Legal

The repository and the downloads contain no files of the game. Not affiliated with or endorsed by Sony Interactive Entertainment, Team ASOBI,
NVIDIA, AMD, Intel or the original project. Astro Bot and PlayStation are trademarks of Sony Interactive Entertainment.

KytyPS5 and AnyPS5 are under the GPL-2.0. The code that comes from AstroHybrid has no licence of its own: its [notice](NOTICE) asks to be kept
and credited. Third-party components have theirs in [licenses](licenses).
