# Arcade

Arcade is a desktop emulator for 40 games, built with .NET 10 and SDL 3 using shared Z80, 8085, 6502, 6809, 6808, 68000, 68010 and Ricoh RP2A03 CPU cores.

For the standalone Asteroids library and its regression checks, see [Arcade.Core](Core/README.md).

## Getting started

1. Install the .NET 10 SDK, SDL 3.4 or later, and a C++20 compiler for the 68000 core. On macOS with Homebrew, run `brew install sdl3`. [SDL 3 Homebrew formula](https://formulae.brew.sh/formula/sdl3)
2. Place your ROM files in the matching game folder under `ROMs/`. The linked game guides list the supported release, filenames, and ZIP name.
3. From the Arcade project folder, run `dotnet run` to open the cabinet menu.

Add `--windowed` to start in a resizable desktop window. It also works when launching a game directly.

```sh
dotnet run -- --windowed
dotnet run -- --windowed -g asteroids
```

If Arcade cannot find SDL, set `ARCADE_SDL3` to the full path to the SDL library. Run `dotnet run -- --list` to check which ROM sets are ready.

To launch a game directly, use its ID from `--list` or its menu title. Quote titles that contain spaces. The switch and game name are case-insensitive. Esc returns to the game menu.

```sh
dotnet run -- -g defender
dotnet run -- -G "Donkey Kong"
```

## Games

The menu scrolls through the games in original arcade release order. Five square banners sit along the bottom of the window, and the highlighted centre banner shows which game will launch. Press Ctrl+K to show or hide its controls above the carousel, including separate rows for multiplayer stations. The panel starts hidden. White icons above each banner show the recommended controls. The arcade release year appears below it. The list wraps at either end. The menu stretches `Assets/Banners/background.png` to fill the window.

After a minute of inactivity in the menu, attract mode shows the ready games in random order. Every ready game gets a turn before the next pass begins. Attract mode starts on the menu and takes the shortest route around the menu to the next demo at one banner per second. The menu holds on the centred banner for half a second before fading into the demo. Games warm up offscreen. After each demo, Arcade fades back to the menu with that game centred and scrolls to the next randomly chosen game. If only one game is ready, its demo keeps running. Press Ctrl+A in the menu to start attract mode immediately. Ctrl+Q mutes or unmutes demo audio while the demo runs. Press another key, move the mouse, or use the controller to return to the same game selection. Demo play uses the factory DIP switches and leaves saved settings and scores alone.

To add a game to the menu, set its `ReleaseYear`, put its definition in release order in `Cabinet.Games` and add a square `Assets/Banners/<game-id>.png` with the marquee above a gameplay screenshot. Add its bindings to `GameControlCard` and set `RecommendedControls` when it uses a different setup from joystick and buttons. For attract mode, check the game from a factory boot and record an emulated frame in its normal attract sequence in `AttractBoot`.

- [Space Invaders](ROMs/invaders/README.md)
- [Lunar Lander](ROMs/llander/README.md)
- [Galaxian](ROMs/galaxian/README.md)
- [Asteroids](ROMs/asteroid/README.md)
- [Pac-Man](ROMs/pacman/README.md)
- [Missile Command](ROMs/missile/README.md)
- [Moon Cresta](ROMs/mooncrst/README.md)
- [Battlezone](ROMs/bzone/README.md)
- [Phoenix](ROMs/phoenix/README.md)
- [Defender](ROMs/defender/README.md)
- [Scramble](ROMs/scramble/README.md)
- [Asteroids Deluxe](ROMs/astdelux/README.md)
- [Centipede](ROMs/centiped/README.md)
- [Frogger](ROMs/frogger/README.md)
- [Donkey Kong](ROMs/dkong/README.md)
- [Galaga](ROMs/galaga/README.md)
- [Tempest](ROMs/tempest/README.md)
- [Zaxxon](ROMs/zaxxon/README.md)
- [Ms. Pac-Man](ROMs/mspacman/README.md)
- [Robotron: 2084](ROMs/robotron/README.md)
- [Moon Patrol](ROMs/mpatrol/README.md)
- [Donkey Kong Jr.](ROMs/dkongjr/README.md)
- [Time Pilot](ROMs/timeplt/README.md)
- [Star Wars](ROMs/starwars/README.md)
- [Track & Field](ROMs/trackfld/README.md)
- [Bomb Jack](ROMs/bombjack/README.md)
- [Karate Champ](ROMs/kchamp/README.md)
- [1942](ROMs/1942/README.md)
- [Kung-Fu Master](ROMs/kungfum/README.md)
- [Yie Ar Kung-Fu](ROMs/yiear/README.md)
- [Commando](ROMs/commando/README.md)
- [Gauntlet](ROMs/gauntlet/README.md)
- [Vs. Super Mario Bros.](ROMs/suprmrio/README.md)
- [Arkanoid](ROMs/arkanoid/README.md)
- [Bubble Bobble](ROMs/bublbobl/README.md)
- [Rampage](ROMs/rampage/README.md)
- [Out Run](ROMs/outrun/README.md)
- [Rolling Thunder](ROMs/rthunder/README.md)
- [RoadBlasters](ROMs/roadblst/README.md)
- [Golden Axe](ROMs/goldnaxe/README.md)

Menu artwork uses arcade marquee scans and gameplay captures. [Arcade Database](https://adb.arcadeitalia.net/) · [Taito Space Invaders marquee reference](https://arcadewow.co.uk/products/space-invaders-arcade-machine-for-sale)

Zaxxon synthesizes its sound effects when [WAV sound samples](ROMs/zaxxon/README.md) are unavailable.

## High scores

Arcade saves each game's scores and ranking tables automatically. Names are saved once the game completes its name-entry screen. The saved records reappear on the game's own scoreboard after relaunch. Lunar Lander shows the saved best score during its opening attract display. Files are stored per ROM set under `Arcade/HighScores/` in your user application data directory.

## Controls

| Key | Action |
| --- | --- |
| Left / Right | Scroll through the menu |
| Return / Z | Launch the selected game |
| Ctrl+K | Show or hide the selected game's controls in the menu |
| Ctrl+A | Start attract mode from the menu |
| Arrow keys | Move in game |
| 5 | Insert coin |
| 1 / 2 | Start a one- or two-player game |
| Z / X / C | Game action buttons 1, 2 and 3 |
| Ctrl+P | Pause or resume the current game |
| Ctrl+Q | Mute or unmute audio in the menu, attract mode, or during play. The setting carries over between games. |
| Ctrl+S | Save a PNG screenshot of the game |
| Esc | Return to the menu or quit from the menu |
| F1 | Open or close the current game's DIP switches |
| F5 | Rescan ROMs from the menu |
| F6 | Toggle CRT scanlines |

Use a joystick's stick or directional hat to browse the menu and move in games. Press its first button to launch the highlighted game. Its first three buttons act as `Z`, `X`, and `C`.

An SDL-mapped gamepad can run the cabinet without a keyboard:

| Gamepad input | Action |
| --- | --- |
| Left stick / D-pad | Browse, move, or navigate DIP switches |
| Bottom, right, left face buttons | Launch with the bottom button. In games, these act as `Z`, `X`, and `C`. |
| Left shoulder | Insert coin |
| Start / Menu | Player 1 start |
| Right shoulder | Player 2 start |
| Left stick click | Pause or resume |
| Right stick click | Mute or unmute |
| Top face button | Open DIP switches or apply changes and restart |
| Back / View | Return to the menu or quit from the menu |

Arkanoid uses left and right to turn the spinner. The farther you tilt the analog stick, the faster the spinner turns. In Commando, use Z to fire and X to throw grenades. In Bomb Jack, use Z to jump. In Phoenix, use Z to fire and X to raise the shield. In Asteroids, use Left and Right to rotate, Z to fire, Up or X to thrust, and C for hyperspace.

In Asteroids Deluxe, use Left and Right to rotate, Z to fire, Up or X to thrust, and C for shields. In Tempest, move the mouse horizontally, use Left and Right, or tilt the analog stick to turn the spinner. Fire with Z or left click and use the Superzapper with X or right click.

In Lunar Lander, use Left and Right to rotate, Up or Z to thrust, X to abort, and C or 2 to select the mission. Pushing an analog stick up varies the thrust. In Battlezone, use Up and Down to drive, Left and Right to turn, and Z to fire. Both games use 1 to start after inserting the required coins.

Robotron: 2084 and Karate Champ use both gamepad sticks. On a keyboard, the arrow keys act as the left stick and WASD acts as the right stick. In Robotron, the left stick moves and the right stick fires. In Karate Champ, combine both sticks to perform moves.

Bubble Bobble and Rampage also take player-two input on **WASD** and **F/G**. In Rampage, player three uses **IJKL** and **U/O**. In Rampage, Player 1 punches with Z and jumps with X. After inserting a coin, press 1 or X to start as George. Other players join with their jump button. [Defender controls and ROM setup](ROMs/defender/README.md)

In Missile Command, use the mouse or joystick to aim and **Z/X/C** to fire from the left, centre, and right batteries. The left, middle, and right mouse buttons also fire the matching batteries. In Time Pilot, steer with the joystick or arrow keys and fire with **Z**.

In Centipede, the mouse acts as the trackball and left click or **Z** fires. In Star Wars, move the mouse to aim with inverted Y. Click either mouse button or press **Z** to fire, and use **X/C** or **1/2** for the thumb buttons. In Track & Field, **Z** is Left, **C** is Right, and **X** is Set. Alternate **Z/C** to run and press **X** to jump or throw. [Track & Field multiplayer controls](ROMs/trackfld/README.md)

F1 or the gamepad's top face button pauses the game and opens its DIP switches. Use the on-screen arrows, arrow keys, D-pad, or left stick to change a setting. Press F1 or the top face button again, or close the window, to apply the settings and restart the game.

Turn on **Remember for this game** before applying to keep those DIP settings when you return to the menu or restart Arcade. Each game saves its own settings under `Arcade/DipSwitches/` in your user application data directory. Turn the option off and apply to use the factory defaults the next time you launch that game.

Screenshots go into `Screenshots/` under the folder you ran Arcade from. They capture the game viewport at its displayed size, including any scanlines and cabinet artwork. You can also capture a paused game.
