namespace Arcade.GoldenAxe;

internal sealed partial class GoldenAxeBoard
{
    private static readonly RomChip[] Chips =
    [
        new("epr-12545.ic2", 0x40000, "41cda15ae56185725233db669d9f8c4a8c1eb1c3", "maincpu", 0),
        new("epr-12544.ic1", 0x40000, "3b15a9a30adde6e852c439c8e6e45875b66252cb", "maincpu", 0x40000),
        new("epr-12385.ic19", 0x20000, "9b36f50209d45a835ded53eb045f63c649b02fc9", "tiles", 0, AffectsHighScores: false),
        new("epr-12386.ic20", 0x20000, "2de14a76a5176d5abc7e7f7f723146c620927610", "tiles", 0x20000, AffectsHighScores: false),
        new("epr-12387.ic21", 0x20000, "5f0fd600a75a02749935af21e1e0d2c714c6417e", "tiles", 0x40000, AffectsHighScores: false),
        new("mpr-12378.ic9", 0x40000, "261ed2bc4ebac7142e2ecca9f03c91242e792a98", "sprites", 0, AffectsHighScores: false),
        new("mpr-12379.ic12", 0x40000, "674f1ae7db632876fff346e76786801ae19d9799", "sprites", 0x40000, AffectsHighScores: false),
        new("mpr-12380.ic10", 0x40000, "3f3b546d078f22d787c93ee74d9ad3a6e84383ac", "sprites", 0x80000, AffectsHighScores: false),
        new("mpr-12381.ic13", 0x40000, "7f59e4d86a192b97e92729371b78c3f1c784a0b5", "sprites", 0xc0000, AffectsHighScores: false),
        new("mpr-12382.ic11", 0x40000, "604bc5613c6c734a06860303ba36d61bb54508a0", "sprites", 0x100000, AffectsHighScores: false),
        new("mpr-12383.ic14", 0x40000, "236866fb94672b13cbb2cb479324e61de87eeb34", "sprites", 0x140000, AffectsHighScores: false),
        new("epr-12390.ic8", 0x8000, "6f290b36dc71ff4759598e2a9c185a8945a3c9e7", "soundcpu", 0, AffectsHighScores: false),
        new("mpr-12384.ic6", 0x20000, "5a745c750efb4a61716f99befb7ed14cc84e9973", "samples", 0, AffectsHighScores: false)
    ];

    public static readonly GameDefinition Game = new("goldnaxe", "Golden Axe", 1989, "Sega US set 6",
        Width, Height, 0, (double)PixelClock / FrameClocks, Chips, roms => new GoldenAxeBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xfdff,
        DipSwitches =
        [
            new("Coin A", 0x0f, Coinage(0)),
            new("Coin B", 0xf0, Coinage(4)),
            new("Credits to Start", 0x0100, [(0x0100, "1"), (0, "2")]),
            DipSwitch.Toggle("Demo Sounds", 0x0200, activeLow: true),
            new("Difficulty", 0x3c00, [(0, "Special"), (0x1400, "Easiest"), (0x3400, "Easier"), (0x1c00, "Easy"),
                (0x3c00, "Normal"), (0x3800, "Hard"), (0x2c00, "Harder"), (0x2800, "Hardest")])
        ]
    };

    private static (uint Bits, string Label)[] Coinage(int shift) =>
        new (uint Bits, string Label)[]
        {
            (0xf, "1 Coin / 1 Credit"), (0x7, "4 Coins / 1 Credit"), (0x8, "3 Coins / 1 Credit"),
            (0x9, "2 Coins / 1 Credit"), (0x5, "2/1, 5/3, 6/4"), (0x4, "2/1, 4/3"),
            (0x3, "1/1, 5/6"), (0x2, "1/1, 4/5"), (0x1, "1/1, 2/3"),
            (0x6, "2 Coins / 3 Credits"), (0xe, "1 Coin / 2 Credits"), (0xd, "1 Coin / 3 Credits"),
            (0xc, "1 Coin / 4 Credits"), (0xb, "1 Coin / 5 Credits"), (0xa, "1 Coin / 6 Credits"),
            (0, "Free Play if both banks match")
        }.Select(choice => (choice.Bits << shift, choice.Label)).ToArray();
}
