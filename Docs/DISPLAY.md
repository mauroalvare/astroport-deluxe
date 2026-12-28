# Resolution, upscaling and VSync

The game draws the scene at one size, a technique turns it into another, and the result is fitted to your screen. Each step has its own option in
**Graphics**.

| Step | Option | What it decides |
|---|---|---|
| The scene | Internal resolution | How many pixels the game draws |
| Rebuilding | Upscaling, DLSS quality, FSR version | How the full picture is made from them |
| The game's picture | (always 3840 × 2160 inside the game) | Here the game adds its menus and signs |
| Your screen | Resolution, Full screen | The size of the window. In full screen, the picture follows the mode of the desktop |

**Shift + F2** while you play shows the size of every step. It is the only way to be sure of what is running: a menu or a loading screen has no
scene, so look at it during a level.

## Internal resolution

| Choice | Scene | After rebuilding |
|---|---|---|
| Automatic | Changes with the load | Chosen by the game |
| My own scale | 50 to 100 % of 3840 × 2160 | 3840 × 2160 |
| Fixed 1368p | 2432 × 1368 | 2432 × 1368 |
| Fixed 1080p | 1920 × 1080 | 2432 × 1368 |

In 21:9 and 32:9, Fixed 1080p draws 2432 × 1016 and 2304 × 648. The fixed sizes are steps the game already has, so its lights, puddles and textures
fit them. Fixed 1368p needs clearly less video memory than Automatic: 1.1 GB less in Crash Site on a 10 GB RTX 3080, measured by Hakirus.

DLSS does not accept DLAA together with Fixed 1080p, and the game's own smoothing is used there. DLSS Quality does work.

For a picture where nothing is resized on a 4K screen: My own scale at 100 %, 3840 × 2160 and a desktop at that size.

On a 16:10 screen the game keeps its 16:9 shape, with a thin bar above and below.

## VSync

| Choice | What it asks for | Can the picture break? |
|---|---|---|
| Off | Immediate | Yes |
| On | Mailbox: the newest frame replaces the one that waits | No |
| Strict | FIFO: every frame waits for its refresh | No |

If the driver does not offer the mode, FIFO is used.

**NVIDIA's frame generation ignores VSync here.** NVIDIA joins both only on Direct3D 12, and this port draws with Vulkan
([#628](https://github.com/imnotsharingmyname/pcportastrobot/issues/628)). If the picture breaks, turn frame generation off before looking
anywhere else. Keep its target at or below the refresh rate of the screen: at 4x with no target on a 120 Hz screen, one real frame in five came
late.

## What is really running

The log of the game, `Logs/hybrid-run.out.log`, has a line like this one when the first picture appears and every time something changes:

```
Present status: FIFO, offered FIFO, Mailbox, Immediate | 1920x1080 fullscreen (desktop mode), display 119.98 Hz, game vblank 60 Hz, FPS limit 30 FPS | ...
```

`requested, not running` beside frame generation means that it was chosen and did not start. `ASTROHYBRID_RESOLUTION_STATS=1` adds the sizes of the
scene every ten seconds. G-Sync and FreeSync are not visible from here: look in the panel of your driver.
