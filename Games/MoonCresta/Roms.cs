namespace Arcade.MoonCresta;

internal sealed partial class MoonCrestaBoard
{
    public static readonly GameDefinition Game = new("mooncrst", "Moon Cresta", 1980, "Nichibutsu",
        256, 224, 90, 3_072_000.0 / (192 * 264),
        [
            new("mc1", 0x0800, "a93ee403cfd7887538ad12d33f6dd6c71bea2a32", "maincpu", 0x0000),
            new("mc2", 0x0800, "349c2e23a9fce73f95bb8168d369082fa129fe3d", "maincpu", 0x0800),
            new("mc3", 0x0800, "1b40054ebb1ace965a8522119bb23f09797bc5f6", "maincpu", 0x1000),
            new("mc4", 0x0800, "435f603c0c3e788a509dd144a7916a34e791ae44", "maincpu", 0x1800),
            new("mc5.7r", 0x0800, "3b48050411f65f9d3fb41ff22901e22d82bf1cf6", "maincpu", 0x2000),
            new("mc6.8d", 0x0800, "939c8c6ed1cd4660a3d99b8f17ed99cbd7e1352a", "maincpu", 0x2800),
            new("mc7.8e", 0x0800, "4fa084fd1ba5f78e7703e684c57af15ca7a844e4", "maincpu", 0x3000),
            new("mc8", 0x0800, "39219059003b949e38305553fea2d33071062c64", "maincpu", 0x3800),
            new("mcs_b", 0x0800, "38a6679a8b69bc1870a0e67e692131c42f9535c8", "gfx1", 0x0000),
            new("mcs_d", 0x0800, "b8885c555c6ad7021be55c6925a0a0872c1b6abd", "gfx1", 0x0800),
            new("mcs_a", 0x0800, "5bc9493afa76c55858b8c8849524cbc77dc838fc", "gfx1", 0x1000),
            new("mcs_c", 0x0800, "08c6599db170dd6ee364c44f70a0f5c0f881b6ef", "gfx1", 0x1800),
            new("mmi6331.6l", 0x0020, "140335d85c67c75b65689d4e76d29863c209cf32", "proms", 0x0000),
        ], roms => new MoonCrestaBoard(roms))
    {
        DefaultDips = 0x008000,
        DipSwitches =
        [
            new("Cabinet", 0x20, [(0x00, "Upright"), (0x20, "Cocktail")]),
            new("Bonus Life", 0x4000, [(0x00, "30000"), (0x4000, "50000")]),
            new("Language", 0x8000, [(0x8000, "English"), (0x00, "Japanese")]),
            new("Coin A", 0x30000, [(0x30000, "4 coins / 1 Credit"), (0x20000, "3 coins / 1 Credit"),
                (0x10000, "2 coins / 1 Credit"), (0x00, "1 coin / 1 Credit")]),
            new("Coin B", 0xc0000, [(0x00, "1 coin / 1 Credit"), (0x40000, "1 coin / 2 Credits"),
                (0x80000, "1 coin / 3 Credits"), (0xc0000, "Free Play")]),
        ]
    };
}
