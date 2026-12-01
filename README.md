# Arcade

Arcade is a desktop emulator for eight arcade games, built with .NET 10 and SDL 3 around a shared Z80 core.

## Getting started

1. Install the .NET 10 SDK and SDL 3.4 or later. On macOS with Homebrew, run `brew install sdl3`. [SDL 3 Homebrew formula](https://formulae.brew.sh/formula/sdl3)
2. Place your ROM files in the matching game folder under `ROMs/`. The linked game guides list the supported release, filenames, and ZIP name.
3. From the Arcade project folder, run `dotnet run` to open the cabinet menu.

If Arcade cannot find SDL, set `ARCADE_SDL3` to the full path to the SDL library. Run `dotnet run -- --list` to check which ROM sets are ready.

## Games

- [Space Invaders](ROMs/invaders/README.md)
- [Galaxian](ROMs/galaxian/README.md)
- [Pac-Man](ROMs/pacman/README.md)
- [Scramble](ROMs/scramble/README.md)
- [Frogger](ROMs/frogger/README.md)
- [Donkey Kong](ROMs/dkong/README.md)
- [Galaga](ROMs/galaga/README.md)
- [1942](ROMs/1942/README.md)

## High scores

Arcade saves each game's scores and ranking tables automatically. Names are saved once the game completes its name-entry screen. The saved records reappear on the game's own scoreboard after relaunch. Files are stored per ROM set under `Arcade/HighScores/` in your user application data directory.

## Controls

| Key | Action |
| --- | --- |
| Up / Down | Select a game in the menu |
| Return | Launch the selected game |
| Arrow keys | Move in game |
| C | Insert coin |
| 1 / 2 | Start a one- or two-player game |
| Z / X | Game action buttons |
| Ctrl+P | Pause or resume the current game |
| Ctrl+S | Save a PNG screenshot of the game |
| Esc | Return to the menu or quit from the menu |
| F1 | Open or close the current game's DIP switches |
| F5 | Rescan ROMs from the menu |
| F6 | Toggle CRT scanlines |

During gameplay, use a joystick's stick or directional hat to move. Its first two buttons act as `Z` and `X`. On an SDL-mapped gamepad, use the left stick or D-pad to move and the bottom and right face buttons for `Z` and `X` respectively. Use the keyboard for coin, player start, and menu controls.

F1 pauses the game and opens its DIP switches. Use the on-screen arrows to change a setting. Press F1 again or close that window to apply the settings and restart the game. Returning to the Arcade menu or quitting restores the default switch settings for the next launch.

Screenshots go into `Screenshots/` under the folder you ran Arcade from. They capture the game viewport at its displayed size, including any scanlines and cabinet artwork. You can also capture a paused game.
