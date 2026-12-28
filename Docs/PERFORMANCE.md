# Measured performance

Everything on this page was measured on one PC: **Ryzen 7 9700X, GeForce RTX 5070 Ti (16 GB), driver 621.47, Windows 11**. Yours will
give other numbers. No AMD or Intel graphics card could be tested, and neither could cards with less than 16 GB.

## Against AstroHybrid 1.2.41

3440 × 1440, ray tracing, DLAA, no FPS limit, no frame generation, the same save in both. Middle value of three runs of each version.

| Place | Average FPS, 1.2.41 → Deluxe | 1 % low, 1.2.41 → Deluxe |
|---|---|---|
| Sky Garden, the view on arrival | 53.8 → **60.0** (+12 %) | 42.3 → **49.3** |
| Sky Garden, a few steps ahead | 55.2 → **62.6** (+13 %) | 39.3 → **46.3** |
| Sky Garden, turning the camera | 63.0 → **78.1** (+24 %) | 36.3 → **45.7** |
| Hoover, the start | 63.6 → **89.9** (+41 %) | 43.5 → **59.7** |
| Hoover, turning the camera | 70.4 → **98.6** (+40 %) | 38.3 → **59.9** |
| Galaxy map | 91.8 → **108.2** (+18 %) | 65.4 → **66.4** |

The 1 % low is how fast the slowest 1 % of the frames came: the higher, the smoother. An average of 60 is not a steady 60. Of these
places, only the map stays above 60 all the time.

## Why the limit starts at 30

With the limit at 30, a scripted two-minute walk held 30 FPS in **83 of the 85 levels** that could be measured this way. In 23 of them there
was at least one frame longer than 50 ms, usually where the level loads its next part.

The two exceptions:

- **Crash Site at night**, with the save almost complete: 27.8 to 29.7 FPS with DLAA, with stops of up to 1.2 s, because it fills the 16 GB of
  video memory. With DLSS Quality it holds 30.
- One of the last fights, where the physics of the game stopped it once in five tries.

A session of 21 minutes through three levels and the map held 30.0 FPS without compiling a single shader.

## Shaders

| | |
|---|---|
| Preparing them (Normal), once | 104 s, 1,242 combinations |
| First arrival at Sky Garden | stops for 1 s; in 1.2.41, from 2.6 to 3.0 s |
| First visit to a level without preparing them | stops of up to 8.3 s: do not skip the preparation |

## The launcher

| | Astroport Deluxe | AstroHybrid 1.2.41 |
|---|---|---|
| From opening it to being able to press Play | 0.49 s | 0.53 s |
| Longest the window did not answer while opening | 3 ms | 32 ms |
| Memory | 154 MB | 94 MB |

## Older measurements

The original repository has a [table of FPS by level](https://github.com/imnotsharingmyname/pcportastrobot/blob/913df04/Docs/NATIVE_FPS_BY_LEVEL.md)
by innateessence, made with another version, a Core i9-14900K and an RTX 5080.
