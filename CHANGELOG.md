# Changelog

Versions of Astroport Deluxe. What came before is in the
[releases of AstroHybrid](https://github.com/imnotsharingmyname/pcportastrobot/releases).

## Next version

- The notes of a new version are shown without links and marks.

## 1.0.1

- When a file of the launcher is missing, for example because an antivirus took it, it says which one and downloads it again. Before, it
  blamed Windows.
- The launcher says how much its folder takes also before the game is prepared, instead of 0 B.
- No extra space at the start of some explanations.
- The FPS in "What is new" are the ones of the [measurements](Docs/PERFORMANCE.md); some came from an earlier round.

## 1.0.0

Everything here is compared with AstroHybrid 1.2.41, the version this one starts from. The measurements are from a Ryzen 7 9700X with a
GeForce RTX 5070 Ti at 3.2 GHz, at 3440 × 1440, with ray tracing, DLAA and no FPS limit. The [whole table](Docs/PERFORMANCE.md) has the rest,
also where the gain is smaller.

### Faster
- Sky Garden goes from 53 to 61 FPS and Hoover from 63 to 89, on average.
- The game is always drawn at the resolution you choose. 1.2.41 changed it by itself: it drew Sky Garden at 1920 × 1080, without DLAA, and enlarged it.
- The slowest moments improve too: from 35 to 43 FPS turning the camera in Sky Garden.
- Arriving at Sky Garden stops the game for 1 second the first time and for less than half after that, not for almost 3 every time.
- The shaders are prepared once, in about two minutes, and stay when the launcher is updated. (With work by LLMLevi and ODevStudio.)

### New launcher
- Made from scratch: one program for Windows and Linux, in ten languages, starting in the one of your PC.
- Every option says what it does, what it costs and what is recommended for your PC.
- It can be used with the mouse, the keyboard or a controller.
- It tells what went wrong when the game closes, and prepares a report to attach when you ask for help.
- It updates itself: it downloads the new version while you use it, checks it and puts it in place when you close it. Your progress, settings and
  shaders stay.
- Repair, start from scratch, uninstall and go back to an earlier version, each saying first what it will touch.

### Picture
- HDR with its own calibration.
- In 21:9 and 32:9, the scenes that had black sides now fill the screen.
- Twelve settings for the detail of the scenery. (By Randomgamerw.)
- No more lines near the right and bottom edges, black reflections, or burnt light with the fast lighting.
- Arabic text is joined and goes from right to left. (By Majed-allababedi.)
- More options for FSR and for the internal resolution. (With work by LLMLevi.)

### Playing
- The physics keep their step at any number of FPS: the volcano, the cannons, the jump pads, the ball and the ship work at 30, at 60 and above.
  (With work by Randomgamerw.)
- The performance panel (F2) is new: easier to read, with a summary and a full view, in the language of the game.
- Four more cheats. (By saulob.)
- The volume of the DualSense speaker also works with the controller connected by cable. (With work by ODevStudio.)
- The tilt with the right stick can be reversed.

### Steadier
- A save in progress no longer shows as empty on the title screen.
- The game no longer closes in Mana Tree with the fixed 1080p, nor with many characters on screen. (The second, by xXJSONDeruloXx.)
- Losing the sound output, or changing it, no longer leaves the game silent.
- Two launchers cannot touch the same installation at once.

### Known problems
See the [list in the README](README.md#known-problems).
