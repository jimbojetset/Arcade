namespace Arcade.YieArKungFu;

internal sealed partial class YieArKungFuBoard
{
    private static readonly (uint Bits, string Label)[] Coinage =
    [
        (0x02, "4 Coins / 1 Credit"), (0x05, "3 Coins / 1 Credit"), (0x08, "2 Coins / 1 Credit"), (0x04, "3 Coins / 2 Credits"),
        (0x01, "4 Coins / 3 Credits"), (0x0f, "1 Coin / 1 Credit"), (0x03, "3 Coins / 4 Credits"), (0x07, "2 Coins / 3 Credits"),
        (0x0e, "1 Coin / 2 Credits"), (0x06, "2 Coins / 5 Credits"), (0x0d, "1 Coin / 3 Credits"), (0x0c, "1 Coin / 4 Credits"),
        (0x0b, "1 Coin / 5 Credits"), (0x0a, "1 Coin / 6 Credits"), (0x09, "1 Coin / 7 Credits"), (0, "Free Play")
    ];

    public static readonly GameDefinition Game = new("yiear", "Yie Ar Kung-Fu", 1985, "Konami version I",
        Width, Height, 0, (double)MainClock / FrameClocks,
        [
            new("407_i08.10d", 0x4000, "1b192130b5cd879ab686a21aa2b518c90edd89aa", "maincpu", 0x8000),
            new("407_i07.8d", 0x4000, "d604a995a5505251904447ad697fc9e7f94bf241", "maincpu", 0xc000),
            new("407_c01.6h", 0x2000, "c267931d69794c292b7ebae5bc35ad842194683a", "tiles", 0, AffectsHighScores: false),
            new("407_c02.7h", 0x2000, "a2fd10bddfa4e95e9d49892737ace146209bfa2b", "tiles", 0x2000, AffectsHighScores: false),
            new("407_d05.16h", 0x4000, "0794935b490497b21b99045c90231b7bac151d42", "sprites", 0, AffectsHighScores: false),
            new("407_d06.17h", 0x4000, "5f2a4983b20251c712358547a7c62c0331c6cb6f", "sprites", 0x4000, AffectsHighScores: false),
            new("407_d03.14h", 0x4000, "c5757d16c28f5966fd04675c0c640ef9b6b76ca5", "sprites", 0x8000, AffectsHighScores: false),
            new("407_d04.15h", 0x4000, "555ba18a9648681e5140b3fd84af16959ee5296d", "sprites", 0xc000, AffectsHighScores: false),
            new("407c10.1g", 0x20, "10cd39f4e951ba6ca5610081c8c1fcd9d68b34d2", "proms", 0, AffectsHighScores: false),
            new("407_c09.8b", 0x2000, "f139f6cb41351eb81ee47d777db03012aa5fadb1", "vlm", 0, AffectsHighScores: false)
        ], roms => new YieArKungFuBoard(roms))
    {
        DisplayAspect = 4f / 3,
        DefaultDips = 0xff5bff,
        DipSwitches =
        [
            new("Coin A", 0x0f, Coinage),
            new("Coin B", 0xf0, Coinage.Select(choice => (choice.Bits << 4, choice.Bits == 0 ? "Both Slots Disabled" : choice.Label)).ToArray()),
            new("Lives", 0x300, [(0x300, "1"), (0x200, "2"), (0x100, "3"), (0, "5")]),
            new("Cabinet", 0x400, [(0, "Upright"), (0x400, "Cocktail")]),
            new("Bonus Life", 0x800, [(0x800, "30,000 / 80,000"), (0, "40,000 / 90,000")]),
            new("Difficulty", 0x3000, [(0x3000, "Easy"), (0x1000, "Normal"), (0x2000, "Difficult"), (0, "Very Difficult")]),
            DipSwitch.Toggle("Demo Sounds", 0x8000, activeLow: true),
            DipSwitch.Toggle("Flip Screen", 0x10000, activeLow: true),
            new("Upright Controls", 0x20000, [(0x20000, "Single"), (0, "Dual")]),
            DipSwitch.Toggle("Service Mode", 0x40000, activeLow: true)
        ]
    };
}
