namespace Arcade.TimePilot;

internal sealed partial class TimePilotBoard
{
    private static readonly (uint Bits, string Label)[] Coinage =
    [
        (0x02, "4 Coins / 1 Credit"), (0x05, "3 Coins / 1 Credit"), (0x08, "2 Coins / 1 Credit"), (0x04, "3 Coins / 2 Credits"),
        (0x01, "4 Coins / 3 Credits"), (0x0f, "1 Coin / 1 Credit"), (0x03, "3 Coins / 4 Credits"), (0x07, "2 Coins / 3 Credits"),
        (0x0e, "1 Coin / 2 Credits"), (0x06, "2 Coins / 5 Credits"), (0x0d, "1 Coin / 3 Credits"), (0x0c, "1 Coin / 4 Credits"),
        (0x0b, "1 Coin / 5 Credits"), (0x0a, "1 Coin / 6 Credits"), (0x09, "1 Coin / 7 Credits"), (0, "Free Play")
    ];

    public static readonly GameDefinition Game = new("timeplt", "Time Pilot", 1982, "Konami original",
        Width, Height, 90, FrameRate,
        [
            new("tm1", 0x2000, "c72f30988ac00cbe6549b71c3bcb414511e8b997", "maincpu", 0),
            new("tm2", 0x2000, "ab517efa93ae7be780af55faea82a6e83edd828c", "maincpu", 0x2000),
            new("tm3", 0x2000, "ef98a1abb45b22d7498a0aca520f43bbee248b22", "maincpu", 0x4000),
            new("tm7", 0x1000, "408fca4515e8af84211df3e204c8776b2f8adb23", "soundcpu", 0, AffectsHighScores: false),
            new("tm6", 0x2000, "07221875e3f81d9def67c57a7ccd82d52ce65e01", "tiles", 0, AffectsHighScores: false),
            new("tm4", 0x2000, "cbe2ccd2cd503af62f009cd5aab73aa7366230b1", "sprites", 0, AffectsHighScores: false),
            new("tm5", 0x2000, "5dd30d3fb9fd8cf9e6a8e37e7ea858c7fd038a7e", "sprites", 0x2000, AffectsHighScores: false),
            new("timeplt.b4", 0x20, "f62e279e21fce171231d3139be7adabe1f4b8c2e", "proms", 0, AffectsHighScores: false),
            new("timeplt.b5", 0x20, "9ad275365eba4869f94749f39ff8705d92056a10", "proms", 0x20, AffectsHighScores: false),
            new("timeplt.e9", 0x100, "678433b21aae1daa938e32d3293eeed529a42ef9", "proms", 0x40, AffectsHighScores: false),
            new("timeplt.e12", 0x100, "151bd2dff4e4ef76d6438c1ab2cae71f987b9dad", "proms", 0x140, AffectsHighScores: false)
        ], roms => new TimePilotBoard(roms))
    {
        DisplayAspect = 3f / 4,
        DefaultDips = 0x4bff,
        DipSwitches =
        [
            new("Coin A", 0x0f, Coinage),
            new("Coin B", 0xf0, Coinage.Select(choice => (choice.Bits << 4, choice.Label)).ToArray()),
            new("Lives", 0x300, [(0x300, "3"), (0x200, "4"), (0x100, "5"), (0, "255")]),
            new("Cabinet", 0x400, [(0, "Upright"), (0x400, "Cocktail")]),
            new("Bonus Life", 0x800, [(0x800, "10,000 / 50,000"), (0, "20,000 / 60,000")]),
            new("Difficulty", 0x7000, [(0x7000, "1"), (0x6000, "2"), (0x5000, "3"), (0x4000, "4"),
                (0x3000, "5"), (0x2000, "6"), (0x1000, "7"), (0, "8")]),
            DipSwitch.Toggle("Demo Sounds", 0x8000, activeLow: true)
        ]
    };
}
