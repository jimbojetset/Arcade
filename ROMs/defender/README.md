# Defender

Williams Red Label arcade release. Put `defender.zip` or its unpacked files in this folder and launch with `dotnet run -- -g defender`.

| File | Bytes | Function |
| --- | ---: | --- |
| `defend.1` | 2048 | Main program |
| `defend.4` | 2048 | Main program |
| `defend.2` | 4096 | Main program |
| `defend.3` | 4096 | Main program |
| `defend.9` | 2048 | Banked program |
| `defend.12` | 2048 | Banked program |
| `defend.8` | 2048 | Banked program |
| `defend.11` | 2048 | Banked program |
| `defend.7` | 2048 | Banked program |
| `defend.10` | 2048 | Banked program |
| `defend.6` | 2048 | Banked program |
| `video_sound_rom_1.ic12` or `defend.snd` | 2048 | Sound program |

The main 6809 runs the game program. The 6808 runs the original Williams sound program and drives the DAC through a 6821 PIA.

Insert a coin with **5**. Press **1** or **2** to start. **Up** and **Down** move the ship, and **Left** and **Right** turn and thrust in the direction you press. The ship keeps its momentum when you turn. **Z** fires, **X** drops a smart bomb, and **C** enters hyperspace.

If the first boot displays **Factory Settings Restored**, press **F2** to advance. **F3** toggles the coin-door Auto Up / Manual Down switch, and **F4** operates the original High Score Reset button. The F1 switch window sets the initial direction of the Advance button. Arcade saves the cabinet's battery-backed RAM, including the high-score table and operator settings.

[Williams board reference](https://github.com/mamedev/mame/blob/master/src/mame/williams/williams.cpp)
