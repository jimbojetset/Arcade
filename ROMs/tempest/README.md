# Tempest

Atari revision 3 for the revised vector board. Place `tempest.zip` or the unpacked files in this folder.

| File | Board function | Bytes |
| --- | --- | ---: |
| `136002-133.d1` | 6502 program | 4096 |
| `136002-134.f1` | 6502 program | 4096 |
| `136002-235.j1` | 6502 program | 4096 |
| `136002-136.lm1` | 6502 program | 4096 |
| `136002-237.p1` | 6502 program | 4096 |
| `136002-138.np3` | Vector data | 4096 |
| `136002-125.d7` | Analog vector generator PROM | 256 |

Optional mathbox PROMs are `136002-126.a1`, `136002-127.e1`, `136002-128.f1`, `136002-129.h1`, `136002-130.j1`, `136002-131.k1`, and `136002-132.l1`. Arcade also accepts the matching `136002.126` through `136002.132` filenames and emulates the mathbox commands directly.

Press **5** to insert a coin, then **1** or **2** to start. Move the mouse horizontally, use **Left/Right**, or tilt the analog stick to turn the spinner. Press **Z** or left-click to fire and **X** or right-click to use the Superzapper.

Arcade saves the game's nonvolatile score memory. Press **F1** for the DIP switches, including difficulty, starting level rating, lives, bonus lives, coinage, cabinet type, and service mode.

[MAME hardware reference](https://github.com/mamedev/mame/blob/master/src/mame/atari/tempest.cpp)
