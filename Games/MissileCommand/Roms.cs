namespace Arcade.MissileCommand;

internal sealed partial class MissileCommandBoard
{
    private static readonly RomChip[] RevisionThree =
    [
        new("035820-02.h1", 0x800, "9a39978138dc28fdefe193bfae1b226391e471db", "maincpu", 0x5000, AlternateName: "035820.02"),
        new("035821-02.jk1", 0x800, "0916925d3c94d766d33f0e4badf6b0add835d748", "maincpu", 0x5800, AlternateName: "035821.02"),
        new("035822-03e.kl1", 0x800, "2deb1219223032a9c83114e4e8b2fc11a570754c", "maincpu", 0x6000, AlternateName: "035822.03e"),
        new("035823-02.lm1", 0x800, "d0f22894f779c74ceef644c9f03d840d9545efea", "maincpu", 0x6800, AlternateName: "035823.02"),
        new("035824-02.np1", 0x800, "9718f84a73c66b4e8ef7805a7ab638a7380624e1", "maincpu", 0x7000, AlternateName: "035824.02"),
        new("035825-02.r1", 0x800, "0339a6ce6744d2091cc7e07675e509b202b0f380", "maincpu", 0x7800, AlternateName: "035825.02"),
        new("035826-01.l6", 0x20, "2beebf7855e29849ada1823eae031fc98220bc43", "proms", 0, AlternateName: "035826.01"),
    ];

    private static readonly GameDefinition RevisionTwo = new("missile", "Missile Command", 1980, "Atari revision 2",
        Width, Height, 0, (double)PixelClock / FrameClocks,
        [
            ..RevisionThree[..2],
            new("035822-02.kl1", 0x800, "a1dd0953423750a0fbc6e3dccbf2ca64ef5a1f54", "maincpu", 0x6000, AlternateName: "035822.02"),
            ..RevisionThree[3..]
        ], roms => new MissileCommandBoard(roms))
    {
        DisplayAspect = 4f / 3,
        UsesMouse = true,
        RelativeMouse = true,
        RecommendedControls = ControlIcons.Button | ControlIcons.Mouse,
        DefaultDips = 0x7381,
        DipSwitches =
        [
            new("Coinage", 3, [(0, "1 Coin / 1 Credit"), (1, "2 Coins / 1 Credit"), (2, "Free Play"), (3, "1 Coin / 2 Credits")]),
            new("Right Coin Multiplier", 12, [(0, "x1"), (4, "x4"), (8, "x5"), (12, "x6")]),
            new("Center Coin Multiplier", 16, [(0, "x1"), (16, "x2")]),
            new("Language", 0x60, [(0, "English"), (0x20, "French"), (0x40, "German"), (0x60, "Spanish")]),
            new("Starting Cities", 0x300, [(0x200, "4"), (0x100, "5"), (0x300, "6"), (0, "7")]),
            new("Bonus Credit for 4 Coins", 0x400, [(0, "On"), (0x400, "Off")]),
            new("Trackball Size", 0x800, [(0, "Mini"), (0x800, "Large")]),
            new("Bonus City", 0x7000, [(0x1000, "8,000"), (0x7000, "10,000"), (0x6000, "12,000"), (0x5000, "14,000"),
                (0x4000, "15,000"), (0x3000, "18,000"), (0x2000, "20,000"), (0, "None")]),
            new("Cabinet", 0x8000, [(0, "Upright"), (0x8000, "Cocktail")]),
            DipSwitch.Toggle("Service Mode", 0x10000)
        ]
    };

    public static readonly GameDefinition Game = RevisionTwo with
    {
        Revision = "Atari revision 3",
        Chips = RevisionThree,
        AlternateRomSet = RevisionTwo
    };
}
