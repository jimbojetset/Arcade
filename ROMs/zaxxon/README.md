# Zaxxon

**ROM set** `zaxxon` (Sega, set 1, rev D)

Place the files below directly in `ROMs/zaxxon/` or in `ROMs/zaxxon/zaxxon.zip`.

| Filename | Bytes | CRC-32 |
| --- | ---: | --- |
| `zaxxon_rom3d.u27` or `zaxxon.3` | 8192 | `6e2b4a30` |
| `zaxxon_rom2d.u28` or `zaxxon.2` | 8192 | `1c9ea398` |
| `zaxxon_rom1d.u29` or `zaxxon.1` | 4096 | `1c123ef9` |
| `zaxxon_rom14.u68` or `zaxxon.14` | 2048 | `07bf8c52` |
| `zaxxon_rom15.u69` or `zaxxon.15` | 2048 | `c215edcb` |
| `zaxxon_rom6.u113` or `zaxxon.6` | 8192 | `6e07bb68` |
| `zaxxon_rom5.u112` or `zaxxon.5` | 8192 | `0a5bce6a` |
| `zaxxon_rom4.u111` or `zaxxon.4` | 8192 | `a5bf1465` |
| `zaxxon_rom11.u77` or `zaxxon.11` | 8192 | `eaf0dd4b` |
| `zaxxon_rom12.u78` or `zaxxon.12` | 8192 | `1c5369c7` |
| `zaxxon_rom13.u79` or `zaxxon.13` | 8192 | `ab4e8a9a` |
| `zaxxon_rom8.u91` or `zaxxon.8` | 8192 | `28d65063` |
| `zaxxon_rom7.u90` or `zaxxon.7` | 8192 | `6284c200` |
| `zaxxon_rom10.u93` or `zaxxon.10` | 8192 | `a95e61fd` |
| `zaxxon_rom9.u92` or `zaxxon.9` | 8192 | `7e42691f` |
| `mro16.u76` or `zaxxon.u98` | 256 | `6cc6695b` |
| `zaxxon.u72` | 256 | `deaa21f7` |

Zaxxon models the shared noise generator, timer oscillators and filters of the 834-0214 sound circuit. PCM WAV recordings can replace the synthesized effects. Place `00.wav`, `01.wav`, `02.wav`, `03.wav`, `04.wav`, `05.wav`, `08.wav`, `10.wav`, `11.wav`, `20.wav`, `21.wav`, and `23.wav` in `ROMs/zaxxon/samples/`.

[Sega sound schematics, sheets 11 and 12](https://arcarc.xmission.com/PDF_Arcade_Manuals_and_Schematics/Zaxxon_Manual_(420-0724).pdf#page=123)

[MAME board reference](https://github.com/mamedev/mame/blob/master/src/mame/sega/zaxxon.cpp)
