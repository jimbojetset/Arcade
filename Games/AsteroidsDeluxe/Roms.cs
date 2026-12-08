namespace Arcade.AsteroidsDeluxe;

internal sealed partial class AsteroidsDeluxeBoard
{
    public static readonly GameDefinition Game = new("astdelux", "Asteroids Deluxe", 1981, "Atari revision 3",
        Width, Height, 0, (double)CpuClock / FrameClocks,
        [
            new("036430-02.d1", 0x800, "abe262193ec8e1981be36928e9a89a8ac95cd0ad", "maincpu", 0x6000),
            new("036431-02.ef1", 0x800, "aa2099b8fc62a79879efeea70ea1e9ed77e3e6f0", "maincpu", 0x6800),
            new("036432-02.fh1", 0x800, "198218cd2f43f8b83e4463b1f3a8aa49da5015e4", "maincpu", 0x7000),
            new("036433-03.j1", 0x800, "bf10ffb0c4870e777d6b509cbede35db8bb6b0b8", "maincpu", 0x7800),
            new("036800-02.r2", 0x800, "cebaa1b91b96e8b80f2b2c17c6fd31fa9f156386", "maincpu", 0x4800),
            new("036799-01.np2", 0x800, "1956a12bccb5d3a84ce0c1cc10c6ad7f64e30b40", "maincpu", 0x5000),
            new("034602-01.c8", 0x100, "8cbded64d1dd35b18c4d5cece00f77e7b2cab2ad", "dvg:prom", 0),
        ], roms => new AsteroidsDeluxeBoard(roms))
    {
        VectorDisplay = true,
        RecommendedControls = ControlIcons.Button,
        DefaultDips = 0xfd00,
        DipSwitches =
        [
            new("Language", 0x03, [(0, "English"), (1, "German"), (2, "French"), (3, "Spanish")]),
            new("Starting Lives", 0x0c, [(0, "2"), (4, "3"), (8, "4"), (12, "5")]),
            new("Minimum Plays", 0x10, [(0, "1"), (0x10, "2")]),
            new("Difficulty", 0x20, [(0, "Easy"), (0x20, "Hard")]),
            new("Bonus Life", 0xc0, [(0, "10000"), (0x40, "12000"), (0x80, "15000"), (0xc0, "None")]),
            new("Coinage", 0x0300, [(0, "2 Coins / 1 Credit"), (0x0100, "1 Coin / 1 Credit"),
                (0x0200, "1 Coin / 2 Credits"), (0x0300, "Free Play")]),
            new("Right Coin Multiplier", 0x0c00, [(0x0c00, "x1"), (0x0800, "x4"), (0x0400, "x5"), (0, "x6")]),
            new("Center Coin Multiplier", 0x1000, [(0x1000, "x1"), (0, "x2")]),
            new("Bonus Coins", 0xe000, [(0xe000, "None"), (0xc000, "1 each 2"), (0xa000, "1 each 4"),
                (0x8000, "2 each 4"), (0x6000, "1 each 5")]),
            DipSwitch.Toggle("Service Mode", 0x10000),
            new("Cabinet", 0x20000, [(0, "Upright"), (0x20000, "Cocktail")]),
        ]
    };
}
