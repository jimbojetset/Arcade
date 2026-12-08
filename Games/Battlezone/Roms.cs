namespace Arcade.Battlezone;

internal sealed partial class BattlezoneBoard
{
    public static readonly GameDefinition Game = new("bzone", "Battlezone", 1980, "Atari revision 2",
        Width, Height, 0, (double)CpuClock / FrameClocks,
        [
            new("036414-02.e1", 0x800, "40e356ddc5c042bc1ce0b71f51e8b6de72daf1e4", "maincpu", 0x5000),
            new("036413-01.h1", 0x800, "42638cff53a9791a0f18d316f62a0ea8eea4e194", "maincpu", 0x5800),
            new("036412-01.j1", 0x800, "6bbb8316d9f8588ea0893932f9174788292b8edc", "maincpu", 0x6000),
            new("036411-01.k1", 0x800, "54c5e06b2e69eb731a6c9b1704e4340f493e7ea5", "maincpu", 0x6800),
            new("036410-01.lm1", 0x800, "33ae0f68b4e2eae9f3aecbee2d0b29003ce460b2", "maincpu", 0x7000),
            new("036409-01.n1", 0x800, "448fab30535e6fad7e0ab4427bc06bbbe075e797", "maincpu", 0x7800),
            new("036422-01.bc3", 0x800, "147d97a3b475e738ce00b1a7909bbd787ad06eda", "maincpu", 0x3000),
            new("036421-01.a3", 0x800, "b71e0ab0e220c3e64dc2b094c701fb1a960b64e4", "maincpu", 0x3800,
                AlternateName: "036421-01e.a3"),
            new("036408-01.k7", 0x100, "24bc0366f394ad0ec486919212e38be0f08d0239", "avg:prom", 0),
        ], roms => new BattlezoneBoard(roms))
    {
        VectorDisplay = true,
        DefaultDips = 0x0315,
        DipSwitches =
        [
            new("Lives", 0x03, [(0, "2"), (1, "3"), (2, "4"), (3, "5")]),
            new("Missile Appears At", 0x0c, [(0, "5,000"), (4, "10,000"), (8, "20,000"), (0x0c, "30,000")]),
            new("Bonus Life", 0x30, [(0, "None"), (0x10, "15k and 100k"), (0x20, "25k and 100k"), (0x30, "50k and 100k")]),
            new("Language", 0xc0, [(0, "English"), (0x40, "German"), (0x80, "French"), (0xc0, "Spanish")]),
            new("Coinage", 0x0300, [(0, "Free Play"), (0x0100, "1 Coin / 2 Credits"),
                (0x0200, "1 Coin / 1 Credit"), (0x0300, "2 Coins / 1 Credit")]),
            new("Coin B Multiplier", 0x0c00, [(0, "x1"), (0x0400, "x4"), (0x0800, "x5"), (0x0c00, "x6")]),
            new("Coin A Multiplier", 0x1000, [(0, "x1"), (0x1000, "x2")]),
            new("Bonus Coins", 0xe000, [(0, "None"), (0x2000, "3 Credits / 2 Coins"), (0x4000, "5 Credits / 4 Coins"),
                (0x6000, "6 Credits / 4 Coins"), (0x8000, "6 Credits / 5 Coins")]),
            DipSwitch.Toggle("Service Mode", 0x10000),
        ]
    };
}
