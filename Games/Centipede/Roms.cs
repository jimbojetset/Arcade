namespace Arcade.Centipede;

internal sealed partial class CentipedeBoard
{
    public static readonly GameDefinition Game = new("centiped", "Centipede", 1981, "Atari revision 4",
        Width, Height, 270, 60,
        [
            new("136001-407.d1", 0x800, "d0b2f0461cfa35842045d40ffb65e777703b773e", "maincpu", 0x2000),
            new("136001-408.e1", 0x800, "53f3bf88a79ce40661c0a9381928e55d8c61777a", "maincpu", 0x2800),
            new("136001-409.fh1", 0x800, "8fa758095b618085090491dfb5ea114cdc87f9df", "maincpu", 0x3000),
            new("136001-410.j1", 0x800, "780c2eb320f64fad6b265c0dada961646ed30174", "maincpu", 0x3800),
            new("136001-211.f7", 0x800, "6c862352c329776f2f9974a0df9dbe41f9dbc361", "gfx1", 0x0),
            new("136001-212.hj7", 0x800, "974c03d29aeca672fffa4dfc00a06be6a851aacb", "gfx1", 0x800),
            new("136001-213.p4", 0x100, "2b7aeca74c1ae4156bf1878453a047330f96f0a8", "proms", 0x0),
        ], roms => new CentipedeBoard(roms))
    {
        UsesMouse = true,
        DisplayAspect = 3f / 4,
        RecommendedControls = ControlIcons.Button | ControlIcons.Mouse,
        DefaultDips = 0x0254,
        DipSwitches =
        [
            new("Language", 3, [(0, "English"), (1, "German"), (2, "French"), (3, "Spanish")]),
            new("Lives", 0x0c, [(0, "2"), (4, "3"), (8, "4"), (12, "5")]),
            new("Bonus Life", 0x30, [(0, "10,000"), (0x10, "12,000"), (0x20, "15,000"), (0x30, "20,000")]),
            new("Difficulty", 0x40, [(0x40, "Easy"), (0, "Hard")]),
            new("Credit Minimum", 0x80, [(0, "1"), (0x80, "2")]),
            new("Coinage", 0x300, [(0, "Free Play"), (0x100, "1 Coin / 2 Credits"), (0x200, "1 Coin / 1 Credit"), (0x300, "2 Coins / 1 Credit")]),
            new("Right Coin Multiplier", 0xc00, [(0, "x1"), (0x400, "x4"), (0x800, "x5"), (0xc00, "x6")]),
            new("Left Coin Multiplier", 0x1000, [(0, "x1"), (0x1000, "x2")]),
            new("Bonus Credits", 0xe000, [(0, "None"), (0x2000, "3 for 2"), (0x4000, "5 for 4"), (0x6000, "6 for 4"), (0x8000, "6 for 5"), (0xa000, "4 for 3")]),
            new("Cabinet", 0x20000, [(0, "Upright"), (0x20000, "Cocktail")]),
            new("Self Test", 0x10000, [(0, "Off"), (0x10000, "On")]),
        ]
    };
}
