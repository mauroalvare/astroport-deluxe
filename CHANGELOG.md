# Changelog

Versions of Astroport Deluxe. What came before is in the
[releases of AstroHybrid](https://github.com/imnotsharingmyname/pcportastrobot/releases).

## 1.0.0

Everything here is compared with AstroHybrid 1.2.41, the version this one starts from. The measurements are from a Ryzen 7 9700X with a
GeForce RTX 5070 Ti at 3440 × 1440, with ray tracing, DLAA and no FPS limit; the [whole table](Docs/PERFORMANCE.md) has the rest.

### Faster
- Sky Garden goes from 54 to 60 FPS, Hoover from 64 to 90 and the galaxy map from 92 to 108, on average.
- The slowest moments improve too: from 42 to 49 FPS in Sky Garden and from 44 to 60 in Hoover.
- Arriving at Sky Garden for the first time stops the game for 1 second, not 3.
- The shaders are prepared once, in about two minutes, and stay when the launcher is updated. (With work by LLMLevi and ODevStudio.)

### New launcher
- Made from scratch: one program for Windows and Linux, in ten languages, starting in the one of your PC.
- Every option says what it does, what it costs and what is recommended for your PC.
- It can be used with the mouse, the keyboard or a controller.
- It tells what went wrong when the game closes, and prepares a report without personal data.
- It updates itself: it downloads the new version while you use it, checks it and puts it in place when you close it. Your progress, settings and
  shaders stay.
- Repair, start from scratch, uninstall and go back to an earlier version, each saying first what it will touch.

### Picture
- HDR with its own calibration.
- 21:9 and 32:9 drawn for real, also in the scenes that had black sides.
- Twelve settings for the detail of the scenery. (By Randomgamerw.)
- No more lines near the right and bottom edges, black reflections, or burnt light with the fast lighting.
- Arabic text is joined and goes from right to left. (By Majed-allababedi.)
- More options for FSR and for the internal resolution. (With work by LLMLevi.)

### Playing
- The physics keep their step at any number of FPS: the volcano, the cannons, the jump pads, the ball and the ship work at 30, at 60 and above.
  (With work by Randomgamerw.)
- A menu inside the game, with the controller, the FPS limit, the performance and the cheats.
- Four more cheats. (By saulob.)
- Trophies with their card on screen and a page in the launcher.
- The volume of the DualSense speaker can be changed. (With work by ODevStudio.)

### Steadier
- A save in progress no longer shows as empty on the title screen.
- The game no longer closes in Mana Tree with the fixed 1080p, nor with many characters on screen. (The second, by xXJSONDeruloXx.)
- Losing the sound output, or changing it, no longer leaves the game silent.
- Two launchers cannot touch the same installation at once.

### Known problems
See the [list in the README](README.md#known-problems).
