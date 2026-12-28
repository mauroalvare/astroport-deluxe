# Measured performance

Everything on this page was measured on one PC: **Ryzen 7 9700X, GeForce RTX 5070 Ti (16 GB), driver 621.47, Windows 11**. Yours will
give other numbers. No AMD or Intel graphics card could be tested, and neither could cards with less than 16 GB.

## Against AstroHybrid 1.2.41

The same settings in both: 3440 × 1440, ray tracing, DLAA, no FPS limit, no frame generation, and the same save. Middle value of several
runs of each version, taken in turns.

**They do not draw the same.** Astroport Deluxe draws the 3440 × 1440 that was chosen. 1.2.41 lets the game change the resolution while you
play: it draws Sky Garden at 1920 × 1080, without DLAA, and enlarges it; Hoover and the map it draws larger than the screen, and shrinks them.
So in Sky Garden this version draws 2.4 times as many pixels, and in Hoover and the map between 20 and 40 % fewer.

The graphics card of this PC runs at 3.2 GHz on some occasions and at 2.6 GHz on others, by itself. The gain depends on it, so the runs are
not mixed.

With the card at 3.2 GHz (two runs of each version in Hoover and the map; "varies" is where those two were far apart in 1.2.41):

| Place | 1.2.41 draws it at | Average FPS, 1.2.41 → Deluxe | 1 % low, 1.2.41 → Deluxe |
|---|---|---|---|
| Sky Garden, the view on arrival | 1920 × 1080 | 53.5 → **60.5** (+13 %) | 41.3 → **43.2** |
| Sky Garden, a few steps ahead | 1920 × 1080 | 54.8 → **61.8** (+13 %) | 40.1 → **42.9** |
| Sky Garden, turning the camera | 1920 × 1080 | 62.8 → **77.5** (+23 %) | 35.3 → **43.0** |
| Hoover, the start | up to 3840 × 2160 | 63.2 → **89.4** (+41 %) | 43.4 → **59.5** |
| Hoover, turning the camera | up to 3840 × 2160 | 69.9 → **96.6** (+38 %) | varies |
| Galaxy map | up to 3840 × 2160 | 88.6 → **108.1** (+22 %) | varies |

With the card at 2.6 GHz:

| Place | 1.2.41 draws it at | Average FPS, 1.2.41 → Deluxe | 1 % low, 1.2.41 → Deluxe |
|---|---|---|---|
| Sky Garden, the view on arrival | 1920 × 1080 | 52.9 → **55.1** (+4 %) | 38.7 → **44.3** |
| Sky Garden, a few steps ahead | 1920 × 1080 | 54.8 → **56.0** (+2 %) | 37.2 → **46.0** |
| Sky Garden, turning the camera | 1920 × 1080 | 62.3 → **69.5** (+11 %) | 33.5 → **45.1** |
| Hoover, the start | 3328 × 1872 | 70.0 → **74.8** (+7 %) | 52.5 → **53.0** |
| Hoover, turning the camera | 3328 × 1872 | 70.2 → **83.6** (+19 %) | 36.2 → **52.9** |
| Galaxy map | 3328 × 1872 | 90.8 → **91.8** (+1 %) | 65.4 → **63.9** |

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
| Arriving at Sky Garden | stops for 1 s the first time and 0.4 s after that; in 1.2.41, from 2.6 to 3.0 s every time |
| First visit to a level without preparing them | stops of up to 8.3 s: do not skip the preparation |

## The launcher

| | Astroport Deluxe | AstroHybrid 1.2.41 |
|---|---|---|
| From opening it to being able to press Play | 0.49 s | 0.53 s |
| Longest the window did not answer while opening | 3 ms | 32 ms |
| Memory | 154 MB | 94 MB |

## Older measurements

innateessence measured the [FPS of each level](https://github.com/imnotsharingmyname/pcportastrobot/blob/0dc61690ac16a442ded0197dc68a3505ab847d0f/Docs/NATIVE_FPS_BY_LEVEL.md)
for [pull request 481](https://github.com/imnotsharingmyname/pcportastrobot/pull/481) of the original, with another version, a Core i9-14900K and an RTX 5080.
