namespace Arcade.Arkanoid;

internal sealed partial class ArkanoidBoard
{
    public static readonly GameDefinition Game = new("arkanoid", "Arkanoid", 1986, "Taito World, older",
        256, 224, 90, 59.185606,
        [
            new("a75__01-1.ic17", 0x8000, "52cadd38b5f8e8856f007a9c602d6b508f30be65", "maincpu", 0x0000, AlternateName: "a75-01-1.ic17"),
            new("a75__11.ic16", 0x8000, "d2f8843b716718b1de209e97a874e8ce600f3f87", "maincpu", 0x8000, AlternateName: "a75-11.ic16"),
            new("a75__06.ic14", 0x0800, "625fd1e6061123df612f115ef14a06cd6009f5d1", "mcu:mcu", 0x0000, AlternateName: "arkanoid_68705p5.ic14"),
            new("a75__03.ic64", 0x8000, "ac053cc4908b4075f918748b89570e07a0ba5116", "gfx1", 0x0000, AlternateName: "a75-03.ic64"),
            new("a75__04.ic63", 0x8000, "5d253c46ccf4cd2976a5fb8b8713f0f345443d06", "gfx1", 0x8000, AlternateName: "a75-04.ic63"),
            new("a75__05.ic62", 0x8000, "7520dd48de20db60a2038f134dcaa454988e7874", "gfx1", 0x10000, AlternateName: "a75-05.ic62"),
            new("a75-07.ic24", 0x0200, "6bc589e8a609b4cf450aebedc8ce02d5d45c970f", "proms", 0x0000),
            new("a75-08.ic23", 0x0200, "c14f56b8ef103600862e7930709d293b0aa97a73", "proms", 0x0200),
            new("a75-09.ic22", 0x0200, "adaa003dcd981576ea1cc5f697d709b2d6b2ea29", "proms", 0x0400),
        ], roms => new ArkanoidBoard(roms))
    {
        DefaultDips = 0xfe,
        DipSwitches =
        [
            new("Allow Continue", 0x01, [(0x01, "No"), (0x00, "Yes")]),
            new("Flip Screen", 0x02, [(0x02, "Off"), (0x00, "On")]),
            new("Service Mode", 0x04, [(0x04, "Off"), (0x00, "On")]),
            new("Difficulty", 0x08, [(0x08, "Easy"), (0x00, "Hard")]),
            new("Bonus Life", 0x10, [(0x10, "20K 60K 60K+"), (0x00, "20K")]),
            new("Lives", 0x20, [(0x20, "3"), (0x00, "5")]),
            new("Coinage", 0xc0, [(0x40, "2 coins / 1 Credit"), (0xc0, "1 coin / 1 Credit"), (0x80, "1 coin / 2 Credits"),
                (0x00, "1 coin / 6 Credits")]),
        ]
    };
}
