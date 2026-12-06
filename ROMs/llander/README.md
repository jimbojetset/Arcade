# Lunar Lander

Atari revision 2. Put `llander.zip` or the unpacked files in this folder.

| File | Board function | Bytes |
| --- | --- | ---: |
| `034572-02.f1` | 6502 program | 2048 |
| `034571-02.de1` | 6502 program | 2048 |
| `034570-01.c1` | 6502 program | 2048 |
| `034569-02.b1` | 6502 program | 2048 |
| `034599-01.r3` | Vector data | 2048 |
| `034598-01.np3` | Vector data | 2048 |
| `034597-01.m3` | Language vector data | 2048 |
| `034602-01.c8` | Digital vector generator PROM | 256 |

Arcade accepts both the current MAME language ROM and the older reconstruction with CRC `503f992e`.

Insert a coin with **5**, select a mission with **C** or **2**, and start with **1**. Use **Left** and **Right** to rotate, **Up** or **Z** to apply thrust, and **X** to abort. Move an analog stick up for proportional thrust.

Arcade keeps your best score and displays it on the opening attract screen. **F1** opens the switches for language, coinage, fuel allowance, the right coin multiplier and service mode.

[MAME hardware reference](https://github.com/mamedev/mame/blob/master/src/mame/atari/asteroid.cpp)
