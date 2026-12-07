namespace Arcade.Phoenix;

internal sealed partial class PhoenixBoard
{
    public static readonly GameDefinition Game = new("falconz", "Phoenix", 1980, "Digimatic Falcon (Z80)",
        256, 208, 90, 5_500_000.0 / (352 * 256),
        [
            new("f45.bin", 0x0800, "222cbcfb3f95d09bb90148813541c2613d8b7e1c", "maincpu", 0x0000),
            new("f46.bin", 0x0800, "9606d11722261990c34b788baae5dc7516ba52d6", "maincpu", 0x0800),
            new("f47.bin", 0x0800, "332e339475b17d17eeb43a524c5cb3bf9818837a", "maincpu", 0x1000),
            new("f48.bin", 0x0800, "d9d36495f0cb25c1648e0807c8d37daf49bbf0d4", "maincpu", 0x1800),
            new("f49.bin", 0x0800, "66fb39e7abdf7a9c6e2eb01d41cfe9429781d6aa", "maincpu", 0x2000),
            new("f50.bin", 0x0800, "3dfb090d7e3a9ae8da882b06e166c48555eaf77c", "maincpu", 0x2800),
            new("f51.bin", 0x0800, "7e56fc9990eb99512078e2b1e2874fb33b0aa05c", "maincpu", 0x3000),
            new("f52.bin", 0x0800, "f2e2ebdec205360a6fa8ce4bc8cdf15b82b02728", "maincpu", 0x3800),
            new("ic23.3d", 0x0800, "e7ff5fc371664af44785c079e92eeb2d8530187b", "bgtiles", 0x0000),
            new("ic24.4d", 0x0800, "71aec70a8e096ed1f0c2297b3ae7dca1b8ecc38d", "bgtiles", 0x0800),
            new("f39.bin", 0x0800, "19624ca359996b77d3c65ef78a7af90eeb092377", "fgtiles", 0x0000),
            new("f40.bin", 0x0800, "378282cb2c4e10c23179ae3c605ae7bf691150f6", "fgtiles", 0x0800),
            new("mmi6301.ic40", 0x0100, "57411be4c1d89677f7919ae295446da90612c8a8", "proms", 0x0000),
            new("mmi6301.ic41", 0x0100, "e2184dd495ed579f10b6da0b78379e02d7a6229f", "proms", 0x0100),
        ], roms => new PhoenixBoard(roms))
    {
        DefaultDips = 0x70,
        DipSwitches =
        [
            new("Cabinet", 0x100, [(0x0, "Upright"), (0x100, "Cocktail")]),
            new("Lives", 0x3, [(0x0, "2"), (0x1, "3"), (0x2, "4"), (0x3, "5")]),
            new("Bonus Life", 0xc, [(0x0, "3K 30K"), (0x4, "4K 40K"), (0x8, "5K 50K"), (0xc, "6K 60K")]),
            new("Unknown SW1-5", 0x10, [(0x10, "Off"), (0x0, "On")]),
            new("Unknown SW1-6", 0x20, [(0x20, "Off"), (0x0, "On")]),
            new("Coinage", 0x40, [(0x0, "2 Coins/1 Credit"), (0x40, "1 Coin/1 Credit")]),
        ]
    };
}
