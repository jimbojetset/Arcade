# Rolling Thunder

Arcade uses the Namco revision 3 arcade set, `rthunder` in MAME. Place `rthunder.zip` or these loose files in `ROMs/rthunder/`.

| Function | Files |
| --- | --- |
| Main 6809 | `rt3_1b.9c`, `rt1_17.f1`, `rt1_18.h1`, `rt3_19.k1`, `rt3_20.m1` |
| Second 6809 | `rt3_2b.12c`, `rt3_3.12d` |
| I/O and sound MCU | `cus60-60a1.mcu`, `rt3_4.6b` |
| Tiles | `rt1_5.4r`, `rt1_6.4s`, `rt1_7.7r`, `rt1_8.7s` |
| Sprites | `rt1_9.12h`, `rt1_10.12k`, `rt1_11.12l`, `rt1_12.12m`, `rt1_13.12p`, `rt1_14.12r`, `rt1_15.12t`, `rt1_16.12u` |
| Palette and tile addressing | `rt1-1.3r`, `rt1-2.3s`, `rt1-3.4v`, `rt1-4.5v`, `rt1-5.6u` |
| PCM samples | `rt1_21.f3`, `rt2_22.h3` |

Arcade models the sample player's controls and plays the original PCM sample ROMs. MAME lists the sample player's internal `hd637a01x0p.e3` ROM as undumped.

Move with the joystick or arrow keys, shoot with **Z**, and jump with **X**. Press **5** for a coin and **1** to start. The factory cabinet setting is upright one-player. Press **F1** to change the DIP switches. In upright two-player mode, the second control panel uses **WASD** and **F/G**. Arcade saves high scores automatically.

Version 3 has an area-selection countdown before the first stage when Level Select is enabled. Press **F1** and set Level Select to **Off** to go directly to the first stage.

Launch directly with `-g rthunder`.
