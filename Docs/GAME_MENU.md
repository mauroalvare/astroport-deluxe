# The menu inside the game

Press the **PS / Xbox / Home** button of the controller, or **F9**, while you play. Another key or button can be chosen in the launcher, in
**Controls**. Windows and Steam sometimes keep the PS or Xbox button for themselves; F9 always works.

**The game does not stop** while the menu is open: find a safe place first. It gets no input from you until you close it.

| What | How |
|---|---|
| Move along the bar | Left and right |
| Open a panel | Up, or the button that accepts |
| Choose and change | Up and down, then accept; the mouse works too |
| Go back, and back to the game | The button that goes back |
| Arrange the bar | Options / Start, or Tab |

## What it has

- Continue, and leave the game (it asks first).
- Controller: speaker, vibration, resistance of the triggers, battery, speed of the mouse.
- Performance on screen and FPS limit.
- Full screen or window.
- The cheats. **F10** goes straight to them.
- Time played and the clock.
- Windows: volume of the PC and of the game, and the microphone, with a level meter that neither records nor sends anything.

What you change here lasts until you close the game; what you choose in the launcher is what counts the next time. The volume of the PC and the
microphone are Windows settings, so those do stay. Resolution, lighting, upscaling and frame generation are changed in the launcher, before
starting.

The order of the bar, its size, its sounds and its animations are kept in `astrohybrid-control-centre.ini`, beside the game.

## Other keys

| Key | |
|---|---|
| F2 | Shows and hides performance; with Shift, summary or everything |
| F7 | Frees the mouse, or gives it back to the camera |
| F9 | This menu |
| F10 | Cheats |
| F11, Alt + Enter | Full screen or window |

## For developers

`ASTROHYBRID_CONTROL_CENTRE_START_OPEN=1` opens it when the game starts, and `ASTROHYBRID_CONTROL_CENTRE_START_PAGE` (`sound`, `microphone`,
`accessories`, `preferences`) chooses the panel. The code is in `Source/hybrid/cheats/astroControlCentre.cpp`. It draws its own shapes and
sounds; nothing was copied from a console.
