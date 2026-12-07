namespace Arcade.Robotron;

internal sealed partial class RobotronBoard
{
    public static readonly GameDefinition Game = new("robotron", "Robotron: 2084", 1982, "Williams Blue Label (Release 5)",
        Width, Height, 0, (double)MainClock / FrameClocks,
        [
            new("robotron.sb1", 0x1000, "f6d60e26c209c1df2cc01ac07ad5559daa1b7118", "maincpu", 0x0000, AlternateName: "2084_rom_1b_3005-13.e4"),
            new("robotron.sb2", 0x1000, "4d6e82bc29f49100f7751ccfc6a9ff35695b84b3", "maincpu", 0x1000, AlternateName: "2084_rom_2b_3005-14.c4"),
            new("robotron.sb3", 0x1000, "06a8c8dd0b4726eb7f0bb0e89c8533931d75fc1c", "maincpu", 0x2000, AlternateName: "2084_rom_3b_3005-15.a4"),
            new("robotron.sb4", 0x1000, "aaf89c19fd8f4e8750717169eb1af476aef38a5e", "maincpu", 0x3000, AlternateName: "2084_rom_4b_3005-16.e5"),
            new("robotron.sb5", 0x1000, "79b4680ce19bd28882ae823f0e7b293af17cbb91", "maincpu", 0x4000, AlternateName: "2084_rom_5b_3005-17.c5"),
            new("robotron.sb6", 0x1000, "f76ec5432a7939b33a27be1c6855e2dbe6d9fdc8", "maincpu", 0x5000, AlternateName: "2084_rom_6b_3005-18.a5"),
            new("robotron.sb7", 0x1000, "06eae5138254723819a5e93cfd9e9f3285fcddf5", "maincpu", 0x6000, AlternateName: "2084_rom_7b_3005-19.e6"),
            new("robotron.sb8", 0x1000, "7ae38a609ed9a6f62ca003cab719740ed7651b7c", "maincpu", 0x7000, AlternateName: "2084_rom_8b_3005-20.c6"),
            new("robotron.sb9", 0x1000, "fd9d75b866f0ebbb723f84889337e6814496a103", "maincpu", 0x8000, AlternateName: "2084_rom_9b_3005-21.a6"),
            new("robotron.sba", 0x1000, "d426a50e75dabe936de643c83a548da5e399331c", "maincpu", 0xd000, AlternateName: "2084_rom_10b_3005-22.a7"),
            new("robotron.sbb", 0x1000, "f8c6cbe3688f256f41a121255fc08f575f6a4b4f", "maincpu", 0xe000, AlternateName: "2084_rom_11b_3005-23.c7"),
            new("robotron.sbc", 0x1000, "fad7cea868ebf17347c4bc5193d647bbd8f9517b", "maincpu", 0xf000, AlternateName: "2084_rom_12b_3005-24.e7"),
            new("robotron.snd", 0x1000, "15afefef11bfc3ab78f61ab046701db78d160ec3", "soundcpu", 0x0000, AlternateName: "video_sound_rom_3_std_767.ic12", AffectsHighScores: false),
            new("decoder.4", 0x0200, "9988723269367fb44ef83f627186a1c88cf7877e", "proms", 0x0000, AlternateName: "decoder_rom_4.3g", AffectsHighScores: false),
            new("decoder.6", 0x0200, "30002643d08ed983a6701a7c4b5ee74a2f4a1adb", "proms", 0x0200, AlternateName: "decoder_rom_6.3c", AffectsHighScores: false),
        ], roms => new RobotronBoard(roms))
    {
        DisplayAspect = 4f / 3,
        UsesTwinSticks = true,
        RecommendedControls = ControlIcons.DualStick,
        DipSwitches =
        [
            new("Coin Door Advance", 1, [(0, "Auto Up"), (1, "Manual Down")])
        ]
    };
}
