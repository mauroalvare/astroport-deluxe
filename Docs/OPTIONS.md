# Every option of the launcher

The words here are the launcher's own: this page is written by the launcher (`Tools/launcher/options.ps1`), not by hand.
What it recommends depends on your PC, and it marks it.

## Graphics

### Picture

- **Resolution**. The size of the picture sent to the screen. The one of your screen looks best. If you need more frames, lower the DLSS or FSR quality first: it costs less sharpness than a smaller resolution.
  - 3840 × 2160: 16:9
  - 2560 × 1440: 16:9
  - 1920 × 1080: 16:9
  - 1600 × 900: 16:9
  - 1280 × 720: 16:9
  - 960 × 540: 16:9
  - 5120 × 2160: 21:9 ultrawide
  - 3440 × 1440: 21:9 ultrawide
  - 2560 × 1080: 21:9 ultrawide
  - 5120 × 1440: 32:9 ultrawide
  - 3840 × 1080: 32:9 ultrawide
  - 1920 × 1200: 16:10, with a thin bar above and below
- **Full screen**. Off, the game opens in a window. Full screen gives the most even frames. In a window it is easier to switch to other programs. Alt + Enter changes it while you play.
- **Window size**. The picture keeps its shape and fits inside.
- **Upscaling**. Who turns the game's picture into your resolution. The game draws fewer pixels and a technique rebuilds the rest. DLSS gives the best result on GeForce RTX cards; FSR works on all of them, and XeSS is made for Intel Arc.
  - Automatic: The best for your card.
  - NVIDIA DLSS: The sharpest on GeForce RTX.
  - AMD FSR: Works on every card.
  - Intel XeSS: Its general version, for any brand.
  - The game's own: The softest picture.
- **DLSS quality** *(Windows)*. How much of the picture is drawn and how much is rebuilt. The first thing to lower when you need more frames: from DLAA to Quality the difference is hard to see while playing.
  - DLAA: Full resolution, nothing is enlarged. The sharpest and the heaviest.
  - Quality: Very close to DLAA and noticeably lighter.
  - Balanced: Some softness in motion, more frames.
  - Performance: For 4K screens or cards with little headroom.
- **DLSS model** *(Windows)*. The neural network that rebuilds the picture. NVIDIA ships several and Automatic already uses the right one for each quality. Try another only if something bothers you, such as a trail behind what moves. The times are from an RTX 5070 Ti at 3440 × 1440 and change with the card.
  - Automatic: DLSS picks by quality: K in DLAA, Quality and Balanced, M in Performance.
  - K: The best picture according to NVIDIA. It takes 1.0 ms of each frame.
  - J: Close to K. May leave less trail behind moving things, with more flicker. It takes 1.0 ms of each frame.
  - M: The one DLSS uses in Performance. It takes 3.1 ms of each frame.
  - L: The one DLSS uses in Ultra Performance. It takes 3.9 ms of each frame.
- **FSR version**. Automatic uses the newest your card can run.
  - Automatic
  - FSR 4: Radeon RX 6000 or newer.
  - FSR 3.1: Any card.
  - FSR 2.3: Any card. The oldest.
- **FSR sharpness** *(Windows)*. Emphasises edges. Too much leaves halos.
- **Internal resolution**. The size the scene is drawn at before it is enlarged. Automatic lets the game raise and lower it by itself. A fixed size avoids those changes; a lower one helps cards that struggle.
  - Automatic: The game adjusts it.
  - My own scale: A share of the full size, chosen below.
  - Fixed 1368p: A step lower, always the same.
  - Fixed 1080p: The lightest.
- **Scale**. Share of the full size that is drawn.
- **Sides of 16:9 scenes**. Some scenes were made for a narrower screen. Automatic fills the sides when the scene allows it. Black always leaves the two bars.
  Choices: Automatic, Black.
- **HDR** *(Windows)*. Brighter lights and deeper darks on HDR screens. Automatic turns it on when Windows is showing HDR on the game's screen. Calibrate it once so the game knows how bright your screen gets. RTX HDR of the NVIDIA App has to stay off for this game: it would convert the picture twice.
  Choices: Off, Automatic, On.
- **Calibrate HDR** *(Windows)*. Three quick screens to find how bright yours gets.
- **Brightness of menus** *(Windows)*. Also of mid-tones. 300 is the game's own.
- **Graphics card**. Which one draws the game. Automatic takes the most powerful one. Choose by hand only if the game starts on the wrong card.

### Lighting

- **Type of lighting**. The original one uses ray tracing. Ray tracing is the lighting the game was made with: softer shadows and light that bounces. The fast one looks very similar in most levels and leaves much more room for frames.
  Choices: Fast, Ray tracing.

### Smoothness

- **FPS limit**. It starts at 30 and can be raised. 30 is not the most the game can do: it is what stays steady in 83 of the 85 levels measured. With an RTX 5070 Ti, ray tracing and DLAA at 3440 × 1440, 60 also holds in Hoover, Icebergs, Enemy Bird, Rotating and the map. Above 85, some jumps fall short.
  Choices: 30 FPS, 35 FPS, 45 FPS, 50 FPS, 55 FPS, 60 FPS, No limit.
- **Frame generation** *(Windows)*. Adds invented frames between the real ones. Motion looks smoother, but the controls do not answer any faster and the score can shimmer in quick movements. It helps on 120 Hz screens or faster, with at least 45 real frames.
  - Off: Every frame is drawn by the game.
  - NVIDIA, dynamic: From 2x to 4x, as needed to reach the target.
  - NVIDIA, fixed 2x: 1 added for each real frame, always.
  - NVIDIA, fixed 3x: 2 added for each real frame, always.
  - NVIDIA, fixed 4x: 3 added for each real frame, always.
  - AMD FSR 2x: Works on any card and with any upscaler.
- **Target on screen** *(Windows)*. Counting real and added frames. Keep it at or below the refresh rate of your screen: above it, motion gets uneven.
  - 60 FPS
  - 90 FPS
  - 120 FPS
  - 144 FPS
  - 165 FPS
  - 50 FPS
  - No target: As fast as it can.
- **VSync**. Avoids the picture breaking in horizontal strips. On keeps the picture whole without slowing the game. Strict waits for every refresh of the screen: the most even, with a little more delay. NVIDIA frame generation ignores it.
  Choices: Off, On, Strict.
- **NVIDIA Reflex**. The controls answer sooner. It shortens the time between pressing a button and seeing it on the screen. NVIDIA frame generation always turns it on; with AMD's it does not run.
- **Performance on screen**. F2 shows and hides it while you play.
  - Off
  - Only FPS
  - Summary: FPS, processor, card and memory.
  - Everything: With graphs and the time of each part.

### Scenery detail

- **Shadows** *(Windows)*. From the Sun and the spotlights.
  - Original
  - Medium: Seen up to half the distance.
  - Low: Also less defined.
  - Off: The Sun casts none.
- **View distance** *(Windows)*. Farther things are not drawn and may appear suddenly.
  Choices: Original, 75 %, 50 %, 25 %, 10 %.
- **Detail of the models** *(Windows)*. How soon they change to simpler versions.
  - Original
  - Lower: They change at half the distance.
  - Lowest: They change at a quarter.
  - One step less everywhere
- **Textures** *(Windows)*. The lower ones take less video memory.
  - Original
  - Slightly softer
  - 4K ones at half size: For cards with 8 GB.
  - Low: Blurrier.
  - Lowest: The two previous ones together.
- **Shade in corners** *(Windows)*. Soft darkening where two things meet.
- **Reflections** *(Windows)*. On shiny floors and water.
- **Contact shadows** *(Windows)*. The small ones under each object.
- **Blurred background** *(Windows)*. Like in a photograph.
- **Haze and light beams** *(Windows)*. Air that can be seen.
- **Edge smoothing** *(Windows)*. Off leaves jagged edges and some grain.
- **Clouds** *(Windows)*. How finely they are drawn.
  Choices: Original, Low.
- **Water** *(Windows)*. Relief of seas, lakes and rivers.
  Choices: Original, Low.

## Controls

### Controller

- **Play with**. Automatic recognises the controller you connect. The game was made for the PlayStation 5 controller: with a DualSense, by cable or Bluetooth, it has everything, including the speaker, the triggers and the motion. Any other controller works too, and so do the keyboard and the mouse.
  - Automatic
  - PlayStation
  - Xbox: And controllers that behave like one.
  - Switch Pro
  - Another controller
  - Keyboard and mouse
- **Buttons shown in the game**. The ones drawn in menus and signs. With Xbox, the menus, the tutorials and the signs of the levels show A, B, X and Y instead of the PlayStation shapes. The game files are not touched: the drawings are swapped while it runs.
  Choices: PlayStation, Xbox.
- **Button for the game menu**. Vibration, FPS and cheats without leaving the game, and the way out.
  Choices: PS / Xbox button, Touchpad, Share / View, Options / Menu.

### Keyboard and mouse

- **Key for the game menu**. Vibration, FPS and cheats without leaving the game, and the way out.
  Choices: F9, Home, F12, Insert.
- **Keys** *(Windows)*. Choose the key or mouse button for each action. The keyboard always works, even with a controller connected. While you play, F7 frees the mouse.
- **Mouse speed** *(Windows)*. How fast the camera turns.

### Vibration and triggers

- **Vibration**. 0 % turns it off. The game vibrates with every step, every surface and every blow. 70 % feels like the console on most controllers; above 100 % it is stronger than the original.
- **Stronger vibration on Switch Pro**. Its motors are weaker than those of the others.
- **Trigger resistance** *(Windows)*. How hard L2 and R2 push back on a DualSense. The game stiffens the triggers when you squeeze a sponge or pull a lever. It only changes how they feel: everything works the same with the resistance off.
  Choices: Off, Light, Medium, Full.
- **Controller speaker**. Some sounds come out of the DualSense. Turn it off to play in silence with headphones. The vibration stays on.
- **Speaker volume**. Only the one in the controller.
- **Fine vibration over Bluetooth** *(Linux)*. The DualSense vibrates in detail also without a cable.

### Motion and tilt

- **Motion sensors**. Tilting the controller moves things in the game. The ship and parts of some levels are steered by tilting the controller. With one that has no sensors, the right stick does it.
- **Tilt with the right stick**. The View button changes the stick from camera to tilt.
  Choices: While held, Press to change.
- **Strength of the tilt**. How far the stick tilts.
  Choices: 25 %, 50 %, 75 %, 100 %, 150 %, 200 %.
- **Reverse left and right**. Only for the tilt.
- **Reverse up and down**. Only for the tilt.

## Game

### When it starts

- **Go to**. Where the game opens. From the beginning shows the logos and the opening. Title goes straight to the menu where the save is chosen. Map skips both and continues the last save in the galaxy map.
  Choices: Beginning, Title, Map.
- **Speed of the game**. Slower gives more time to react. Everything in the level slows down together: Astro, the enemies and the platforms. It does not change the frames per second.
  Choices: 100 %, 95 %, 90 %, 85 %, 80 %, 75 %.

### Language

- **Language of the game**. Texts and voices, if your copy has them.
  - Automatic: The language of the PC.
  - Arabic
  - Chinese (simplified)
  - Chinese (traditional)
  - Czech
  - Danish
  - Dutch
  - English (United Kingdom)
  - English (United States)
  - Finnish
  - French
  - French (Canada)
  - German
  - Greek
  - Hungarian
  - Indonesian
  - Italian
  - Japanese
  - Korean
  - Norwegian
  - Polish
  - Portuguese (Brazil)
  - Portuguese (Portugal)
  - Romanian
  - Russian
  - Spanish (Latin America)
  - Spanish (Spain)
  - Swedish
  - Thai
  - Turkish
  - Ukrainian
  - Vietnamese
- **Language of the launcher**. It changes at once.

### Your progress

- **Saved game**. The game saves by itself. The launcher keeps the last five copies. A copy is made every time you press Play, before the game opens. From here you can go back to any of them, or keep one apart.
- **Trophies**. The ones you have and the ones left. They are earned while you play and stay on this PC. They have nothing to do with a PlayStation account.

### Trophy notices

- **Tell me when I earn one**. A card slides in over the game.
- **Place**. In which corner it appears.
  Choices: Top right, Top left, Top centre, Bottom right, Bottom left, Bottom centre.
- **Size**. 150 % reads well from a sofa.
  Choices: 75 %, 100 %, 125 %, 150 %.
- **Time on screen**. Then it leaves by itself.
- **Chime**. 0 % leaves it silent.
- **See one now**. With the place, size, time and chime chosen above.

### Cheats

- **Invincible**. Enemies cannot hurt you. Falls still count. F10 also changes it while you play, only for that session.
- **One hit is enough**. Enemies fall at once. Bosses keep their stages. F10 also changes it while you play, only for that session.
- **Endless hover**. Astro stays in the air while the button is held. F10 also changes it while you play, only for that session.
- **Jump in mid-air**. Every press jumps again. F10 also changes it while you play, only for that session.
- **Higher jumps**. Gravity stays the same. F10 also changes it while you play, only for that session.
  Choices: Off, 1.5×, 2×, 3×, 4×, 6×, 10×.
- **Run faster**. On the ground and in the air. Enemies do not change. F10 also changes it while you play, only for that session.
  Choices: Off, 1.5×, 2×, 3×, 4×.
- **Walk through walls**. Doors and obstacles too. The floor still holds. F10 also changes it while you play, only for that session.
- **Coin magnet**. Nearby coins come to you, each counted once. F10 also changes it while you play, only for that session.
- **More coins**. Multiplies the ones you pick up from now on. F10 also changes it while you play, only for that session.
  Choices: Off, 2×, 5×, 10×, 50×, 100×.
- **No clock**. The timer of the time trials stops. F10 also changes it while you play, only for that session.
- **Extra time**. For the time trials. F10 also changes it while you play, only for that session.
  Choices: Normal, 2×, 5×, 10×.
- **Every level open**. Only while it is on; your progress is not changed. Needs a restart of the game.
- **Play clean**. Turns every cheat off at once.

## Installation

### Your copy of the game

- **Where it is**. The launcher reads the game from here and never writes in it. If the folder changes its place or its name, choose it again: your progress is kept elsewhere.
- **Folder of the launcher**. Your progress, the shaders and the prepared game. To move it to another place, close the launcher, move the whole folder and press Repair here once.

### Shaders

- **Preparation** *(Windows)*. Done once, so the game does not stutter while you play. Normal takes about two minutes and covers almost everything you will see. Advanced adds the rest of the levels: it takes longer, uses more disk and is worth it on a slow processor.
  Choices: Normal, Advanced.
- **Prepare now** *(Windows)*. Otherwise it is done the next time you press Play.

### If something fails

- **Repair**. Prepares the game again from your copy, in about a minute. The first thing to try if the game does not open. It keeps your progress, your settings and the shaders.
- **Start from scratch**. Also deletes the shaders, which are prepared again. For when Repair was not enough. It keeps your progress and your settings.
- **Save a report**. One file to attach when you ask for help. It gathers what the launcher and the game wrote the last time. It has no game files, and your user name is taken out of the paths.
- **Remove the prepared game**. Your copy and your progress are not touched.

### Versions of Astroport Deluxe

- **Update**. Looks for a newer version now.
- **New versions**. They are looked for when the launcher opens. Installed by themselves, they come down while you do something else and are put in place when the launcher closes. They never interrupt the game, and your progress, your settings and the shaders stay.
  Choices: Do not look, Tell me, Install.
- **Earlier versions**. Go back to another one if this fails.

## Advanced

### Picture

- **Old DLSS models** *(Windows)*. NVIDIA no longer recommends E and F. They belong to the previous generation of DLSS: lighter, softer and with more trail behind moving things. The current ones are chosen in Graphics.
  Choices: Not used, E, F.
- **When the picture is shrunk**. Only counts if the game draws larger than the screen.
  - Smooth: The usual one.
  - Average by area: Steadier fine lines.
  - Simple average: Between the other two.
- **Rest FSR at full size** *(Windows)*. When there is nothing to enlarge, the game's own filter is used.
- **Reuse DLSS and XeSS images** *(Windows)*. Experimental. Saves a little work on each frame.

### Frame generation

- **Try NVIDIA's on older cards** *(Windows)*. Needs an extra program made by others. NVIDIA does not support it.
- **Fit to the screen** *(Windows)*. Experimental. Uses the largest multiple the screen can show.
- **Stay under the screen's Hz** *(Windows)*. Experimental. Avoids uneven motion on G-Sync screens.

### HDR by hand

- **Brightest point** *(Windows)*. In small areas, such as the Sun. The calibration sets it.
- **Brightness of a white screen** *(Windows)*. Lower than the previous one on OLED screens.
- **Darkest point** *(Windows)*. Automatic asks the screen.
  Choices: Automatic, 0, pure black, 0.005 nits, 0.01 nits, 0.02 nits, 0.05 nits, 0.1 nits, 0.2 nits, 0.5 nits.

### Sound

- **Straight to the output** *(Linux)*. Skips the programs that change the sound, such as JamesDSP, and their delay.
- **Output** *(Linux)*. The speakers or headphones of the game.

### Processor and shaders

- **Priority over other programs**. High can slow down everything else.
  Choices: Normal, Above, High.
- **Priority of the thread that feeds the card**. It is the busiest of the game.
  Choices: Normal, Above, Highest.
- **Even out the threads that draw** *(Windows)*. Saves around 1.2 ms per frame when other programs are running.
- **Prepare the drawing in parallel** *(Linux)*. Turn it off only to find where a fault comes from.
- **Send data ahead of time** *(Windows)*. On can freeze the game on RTX 50 cards.
  Choices: Automatic, Off, On.
- **Keep the shaders on disk**. Without it, the game stutters every time something new appears.

### Rules of the game

- **Physics fixes** *(Windows)*. Everything behaves the same at any number of FPS. The game was made to run at 60 FPS. Without these fixes, at 30 some objects do not move as they should and a few places cannot be passed. The scenery detail in Graphics also needs them.
- **Keep the real speed**. Off, the game slows down when the FPS drop.

### Diagnosis

- **Look for causes of stutter** *(Windows)*. Checks whether another open program could be getting in the way.
- **Record freezes**. Turn it on only to report one: it takes around 1.8 ms per frame.
- **Variables of your own** *(Linux)*. A file with one per line, to try what has no option.
- **Record files**. What the launcher and the game write down while they work.
