# Battlezone

Atari revision 2. Put `bzone.zip` or the unpacked files in this folder.

| File | Board function | Bytes |
| --- | --- | ---: |
| `036414-02.e1` | 6502 program | 2048 |
| `036413-01.h1` | 6502 program | 2048 |
| `036412-01.j1` | 6502 program | 2048 |
| `036411-01.k1` | 6502 program | 2048 |
| `036410-01.lm1` | 6502 program | 2048 |
| `036409-01.n1` | 6502 program | 2048 |
| `036422-01.bc3` | Vector data | 2048 |
| `036421-01.a3` or `036421-01e.a3` | Vector data | 2048 |
| `036408-01.k7` | Analog vector generator PROM | 256 |

Arcade emulates the mathbox commands directly. The mathbox PROMs `036174-01.b1`, `036175-01.m1`, `036176-01.l1`, `036177-01.k1`, `036178-01.j1`, `036179-01.h1` and `036180-01.f1` may be present in the ZIP.

Press **5** twice at the default coin setting, then **1** to start. **Up** and **Down** drive both tracks, **Left** and **Right** turn, and **Z** fires. Use diagonals to steer with a single track while driving.

Arcade saves the score table with initials. **F1** opens the switches for lives, bonus lives, the missile threshold, language, coinage and service mode.

[MAME hardware reference](https://github.com/mamedev/mame/blob/master/src/mame/atari/bzone.cpp) · [Score table layout](https://github.com/mamedev/mame/blob/master/plugins/hiscore/hiscore.dat)
